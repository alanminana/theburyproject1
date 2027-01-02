using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Models;
using TheBuryProject.Tests.Helpers;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Tanda 7 de Proveedores (S-12): la cuenta corriente con período y páginas. Servicio real sobre SQLite en memoria, con un proveedor de
/// 120 movimientos (100 comprobantes y 20 pagos):
/// - cada página empieza con el saldo en que terminó la anterior, y la última fila de la última página (la de entrada, con lo más
///   reciente) es el saldo de hoy y «Le debés»;
/// - el saldo anterior más los movimientos del período da el saldo final;
/// - sin período, la lista es la de siempre: todos los movimientos en una página.
/// </summary>
public class CuentaPorPagarCuentaCorrienteServiceTests : IDisposable
{
    private static readonly DateOnly Hoy = new(2026, 11, 14);
    private static readonly DateTime Inicio = new(2026, 1, 1);

    private readonly SqliteConnection _connection;
    private readonly AppDbContext _context;
    private readonly CuentaPorPagarService _service;
    private static long _seq = 21_000_000_000;

    public CuentaPorPagarCuentaCorrienteServiceTests()
    {
        _connection = new SqliteConnection($"DataSource={Guid.NewGuid():N};Mode=Memory;Cache=Shared");
        _connection.Open();
        _context = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options);
        _context.Database.EnsureCreated();
        _service = new CuentaPorPagarService(_context, new RelojComercialFake(Hoy), NullLogger<CuentaPorPagarService>.Instance);
        _context.OrigenesFondos.Add(new OrigenFondos { Codigo = "EFE", Nombre = "Efectivo administrativo", Tipo = TipoOrigenFondos.Efectivo });
        _context.SaveChanges();
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    // ── datos ───────────────────────────────────────────────────────────

    /// <summary>
    /// 100 comprobantes de 1.000 cada 3 días desde el 1 de enero (uno de cada diez es una nota de crédito de 100) y 20 pagos de 500,
    /// cada uno al día siguiente de la factura que paga: 120 movimientos; le debés 90.000 − 1.000 − 10.000 = 79.000.
    /// </summary>
    private async Task<int> SembrarProveedorCon120MovimientosAsync()
    {
        var prov = new Proveedor { Cuit = Interlocked.Increment(ref _seq).ToString(), RazonSocial = "Proveedor con historia", Activo = true };
        _context.Proveedores.Add(prov);
        await _context.SaveChangesAsync();

        var facturas = new Dictionary<int, int>();
        for (var i = 0; i < 100; i++)
        {
            var esNota = i % 10 == 9;
            var total = esNota ? 100m : 1000m;
            var neto = Math.Round(total / 1.21m, 2);
            var r = await _service.RegistrarComprobanteAsync(new ComprobanteProveedorRequest
            {
                ProveedorId = prov.Id,
                Tipo = esNota ? TipoComprobanteProveedor.NotaCredito : TipoComprobanteProveedor.Factura,
                NumeroComprobante = $"A-0001-{i + 1:D8}",
                FechaEmision = Inicio.AddDays(3 * i),
                ImporteNeto = neto, ImporteIva = total - neto, ImporteTotal = total
            }, "tester");
            Assert.True(r.Ok, r.Error);
            facturas[i] = r.Id!.Value;
        }

        for (var j = 0; j < 20; j++)
        {
            var r = await _service.RegistrarPagoAsync(new PagoProveedorRequest
            {
                ProveedorId = prov.Id, Fecha = Inicio.AddDays(15 * j + 1), Medio = MedioPagoProveedor.Transferencia, Monto = 500m,
                Referencia = "TRF-" + j, OrigenFondosId = 1,
                Imputaciones = [new ImputacionRequest { ComprobanteId = facturas[5 * j], Monto = 500m }]
            }, "tester");
            Assert.True(r.Ok, r.Error);
        }

        return prov.Id;
    }

    private static decimal Neto(IEnumerable<MovimientoCuentaPorPagar> movimientos) => movimientos.Sum(m => m.Debe - m.Haber);

    // ── páginas ─────────────────────────────────────────────────────────

    [Fact]
    public async Task Paginas_CadaUnaSigueDeLaAnterior_YLaUltimaFilaEsElSaldoDeHoyYLeDebes()
    {
        var prov = await SembrarProveedorCon120MovimientosAsync();

        var p1 = await _service.ObtenerEstadoCuentaAsync(prov, new ConsultaEstadoCuenta(Pagina: 1, TamanoPagina: 50));
        var p2 = await _service.ObtenerEstadoCuentaAsync(prov, new ConsultaEstadoCuenta(Pagina: 2, TamanoPagina: 50));
        var p3 = await _service.ObtenerEstadoCuentaAsync(prov, new ConsultaEstadoCuenta(Pagina: 3, TamanoPagina: 50));
        Assert.NotNull(p1);
        Assert.NotNull(p2);
        Assert.NotNull(p3);

        Assert.Equal(120, p1!.MovimientosEnPeriodo);
        Assert.Equal(3, p1.TotalPaginas);
        // Las páginas se cortan desde el final: la última (la de entrada) tiene los 50 más recientes y la primera, lo que sobra.
        Assert.Equal([20, 50, 50], new[] { p1.Movimientos.Count, p2!.Movimientos.Count, p3!.Movimientos.Count });
        Assert.Equal([1, 21, 71], new[] { p1.PrimerMovimientoPagina, p2.PrimerMovimientoPagina, p3.PrimerMovimientoPagina });

        // La página 2 empieza donde terminó la 1, y la 3 donde terminó la 2.
        Assert.Equal(0m, p1.SaldoInicialPagina);
        Assert.Equal(p1.Movimientos[^1].SaldoCorrido, p2.SaldoInicialPagina);
        Assert.Equal(p2.Movimientos[^1].SaldoCorrido, p3.SaldoInicialPagina);
        foreach (var pagina in new[] { p1, p2, p3 })
            Assert.Equal(pagina.Movimientos[^1].SaldoCorrido, pagina.SaldoInicialPagina + Neto(pagina.Movimientos));

        // La última fila de la última página es el saldo de hoy, igual a «Le debés».
        var deuda = await _service.ObtenerDeudaAsync(prov);
        Assert.Equal(79_000m, p3.Movimientos[^1].SaldoCorrido);
        Assert.Equal(p3.SaldoNeto, p3.Movimientos[^1].SaldoCorrido);
        Assert.Equal(deuda.LeDebes, p3.Movimientos[^1].SaldoCorrido);
        Assert.All(new[] { p1, p2, p3 }, p => Assert.Equal(79_000m, p.SaldoFinalPeriodo));
    }

    [Fact]
    public async Task SinPagina_EsLaUltima_LaDeLoMasReciente()
    {
        var prov = await SembrarProveedorCon120MovimientosAsync();

        var entrada = await _service.ObtenerEstadoCuentaAsync(prov, new ConsultaEstadoCuenta(TamanoPagina: 50));
        var ultima = await _service.ObtenerEstadoCuentaAsync(prov, new ConsultaEstadoCuenta(Pagina: 3, TamanoPagina: 50));

        Assert.Equal(3, entrada!.Pagina);
        Assert.Equal(ultima!.Movimientos.Select(m => (m.Fecha, m.Descripcion)), entrada.Movimientos.Select(m => (m.Fecha, m.Descripcion)));
        Assert.Equal(79_000m, entrada.Movimientos[^1].SaldoCorrido);
    }

    [Fact]
    public async Task SinConsulta_DevuelveTodosLosMovimientosEnUnaPagina_ComoAntes()
    {
        var prov = await SembrarProveedorCon120MovimientosAsync();

        var estado = await _service.ObtenerEstadoCuentaAsync(prov);

        Assert.NotNull(estado);
        Assert.Equal(120, estado!.Movimientos.Count);
        Assert.Equal(1, estado.Pagina);
        Assert.Equal(1, estado.TotalPaginas);
        Assert.Null(estado.Desde);
        Assert.Null(estado.Hasta);
        Assert.Equal(0m, estado.SaldoAnterior);
        Assert.Equal(79_000m, estado.SaldoNeto);
        Assert.Equal(estado.SaldoNeto, estado.SaldoFinalPeriodo);
        Assert.Equal(estado.SaldoNeto, estado.Movimientos[^1].SaldoCorrido);
        Assert.Equal(estado.Movimientos.OrderBy(m => m.Fecha).Select(m => m.Fecha), estado.Movimientos.Select(m => m.Fecha));
    }

    [Fact]
    public async Task Periodo_SaldoAnteriorMasLosMovimientosDelPeriodoDaElSaldoFinal()
    {
        var prov = await SembrarProveedorCon120MovimientosAsync();
        var todos = (await _service.ObtenerEstadoCuentaAsync(prov))!.Movimientos;
        var desde = new DateTime(2026, 4, 1);
        var hasta = new DateTime(2026, 6, 30);

        var estado = await _service.ObtenerEstadoCuentaAsync(prov, new ConsultaEstadoCuenta(desde, hasta, 1, 0));

        Assert.NotNull(estado);
        var antes = todos.Where(m => m.Fecha < desde).ToList();
        var delPeriodo = todos.Where(m => m.Fecha >= desde && m.Fecha <= hasta).ToList();
        Assert.NotEmpty(antes);
        Assert.Equal(delPeriodo.Count, estado!.MovimientosEnPeriodo);
        Assert.Equal(delPeriodo.Count, estado.Movimientos.Count);
        Assert.All(estado.Movimientos, m => Assert.InRange(m.Fecha, desde, hasta));
        Assert.Equal(antes[^1].SaldoCorrido, estado.SaldoAnterior);
        Assert.Equal(Neto(antes), estado.SaldoAnterior);
        Assert.Equal(estado.SaldoAnterior + Neto(estado.Movimientos), estado.SaldoFinalPeriodo);
        Assert.Equal(delPeriodo[^1].SaldoCorrido, estado.SaldoFinalPeriodo);
        Assert.Equal(estado.SaldoAnterior, estado.SaldoInicialPagina);
        // «Le debés» sigue siendo el de hoy, aunque el período termine antes.
        Assert.Equal(79_000m, estado.SaldoNeto);
    }

    [Fact]
    public async Task Periodo_EnPaginasDe50_LaSumaDeLasPaginasEsElPeriodo()
    {
        var prov = await SembrarProveedorCon120MovimientosAsync();
        var desde = new DateTime(2026, 2, 1);

        var primera = await _service.ObtenerEstadoCuentaAsync(prov, new ConsultaEstadoCuenta(desde, null, 1, 50));
        Assert.NotNull(primera);
        var paginas = new List<EstadoCuentaProveedor> { primera! };
        for (var n = 2; n <= primera!.TotalPaginas; n++)
            paginas.Add((await _service.ObtenerEstadoCuentaAsync(prov, new ConsultaEstadoCuenta(desde, null, n, 50)))!);

        Assert.True(primera.TotalPaginas > 1);
        Assert.Equal(primera.MovimientosEnPeriodo, paginas.Sum(p => p.Movimientos.Count));
        for (var n = 1; n < paginas.Count; n++)
            Assert.Equal(paginas[n - 1].Movimientos[^1].SaldoCorrido, paginas[n].SaldoInicialPagina);
        Assert.Equal(primera.SaldoAnterior + paginas.Sum(p => Neto(p.Movimientos)), primera.SaldoFinalPeriodo);
        Assert.Equal(79_000m, paginas[^1].Movimientos[^1].SaldoCorrido);
    }

    [Fact]
    public async Task PaginaFueraDeRango_SeLlevaALaUltimaOALaPrimera()
    {
        var prov = await SembrarProveedorCon120MovimientosAsync();

        var despues = await _service.ObtenerEstadoCuentaAsync(prov, new ConsultaEstadoCuenta(Pagina: 99, TamanoPagina: 50));
        var antes = await _service.ObtenerEstadoCuentaAsync(prov, new ConsultaEstadoCuenta(Pagina: -3, TamanoPagina: 50));

        Assert.Equal(3, despues!.Pagina);
        Assert.Equal(50, despues.Movimientos.Count);
        Assert.Equal(1, antes!.Pagina);
        Assert.Equal(20, antes.Movimientos.Count);
    }

    [Fact]
    public async Task PeriodoSinMovimientos_NoTieneFilas_YElSaldoSigueSiendoElAnterior()
    {
        var prov = await SembrarProveedorCon120MovimientosAsync();
        var todos = (await _service.ObtenerEstadoCuentaAsync(prov))!.Movimientos;
        // Después del último movimiento (el 25/10/2026) y hasta hoy.
        var desde = new DateTime(2026, 11, 1);

        var estado = await _service.ObtenerEstadoCuentaAsync(prov, new ConsultaEstadoCuenta(desde, new DateTime(2026, 11, 14), 1, 50));

        Assert.NotNull(estado);
        Assert.Empty(estado!.Movimientos);
        Assert.Equal(0, estado.MovimientosEnPeriodo);
        Assert.Equal(0, estado.PrimerMovimientoPagina);
        Assert.Equal(1, estado.TotalPaginas);
        Assert.True(estado.TieneMovimientos);
        Assert.Equal(todos[^1].SaldoCorrido, estado.SaldoAnterior);
        Assert.Equal(estado.SaldoAnterior, estado.SaldoFinalPeriodo);
    }

    [Fact]
    public async Task ProveedorSinMovimientos_NoTieneMovimientos_NiEnElPeriodo()
    {
        var prov = new Proveedor { Cuit = Interlocked.Increment(ref _seq).ToString(), RazonSocial = "Sin nada", Activo = true };
        _context.Proveedores.Add(prov);
        await _context.SaveChangesAsync();

        var estado = await _service.ObtenerEstadoCuentaAsync(prov.Id, new ConsultaEstadoCuenta(new DateTime(2026, 8, 14), null, 1, 50));

        Assert.NotNull(estado);
        Assert.False(estado!.TieneMovimientos);
        Assert.Empty(estado.Movimientos);
        Assert.Equal(0m, estado.SaldoAnterior);
        Assert.Equal(0m, estado.SaldoFinalPeriodo);
    }

    // ── la descripción de los pagos y adelantos ─────────────────────────

    [Fact]
    public async Task Movimientos_ElPagoYElAdelantoLlevanSuNumero_YElMedioAparte()
    {
        var prov = new Proveedor
        {
            Cuit = Interlocked.Increment(ref _seq).ToString(), RazonSocial = "Con dirección", Activo = true,
            Direccion = "Calle Falsa 123", Ciudad = "Ciudad de prueba", Provincia = "Provincia de prueba"
        };
        _context.Proveedores.Add(prov);
        await _context.SaveChangesAsync();
        var factura = await _service.RegistrarComprobanteAsync(new ComprobanteProveedorRequest
        {
            ProveedorId = prov.Id, Tipo = TipoComprobanteProveedor.Factura, NumeroComprobante = "A-0001-00000001",
            FechaEmision = new DateTime(2026, 11, 1), ImporteNeto = 1000m, ImporteIva = 0m, ImporteTotal = 1000m
        }, "tester");
        Assert.True(factura.Ok, factura.Error);
        var pago = await _service.RegistrarPagoAsync(new PagoProveedorRequest
        {
            ProveedorId = prov.Id, Fecha = new DateTime(2026, 11, 2), Medio = MedioPagoProveedor.Transferencia, Monto = 400m,
            Referencia = "TRF-9", OrigenFondosId = 1,
            Imputaciones = [new ImputacionRequest { ComprobanteId = factura.Id!.Value, Monto = 400m }]
        }, "tester");
        Assert.True(pago.Ok, pago.Error);
        var adelanto = await _service.RegistrarAnticipoAsync(new AnticipoProveedorRequest
        {
            ProveedorId = prov.Id, Fecha = new DateTime(2026, 11, 3), Medio = MedioPagoProveedor.Efectivo, Monto = 100m, OrigenFondosId = 1,
            ClaveIdempotencia = "adelanto-" + prov.Id
        }, "tester");
        Assert.True(adelanto.Ok, adelanto.Error);

        var estado = await _service.ObtenerEstadoCuentaAsync(prov.Id);
        var detallePago = await _service.ObtenerPagoAsync(pago.Id!.Value);

        var movPago = Assert.Single(estado!.Movimientos, m => m.Tipo == TipoMovimientoCuentaPorPagar.Pago);
        Assert.Equal($"Pago n.º {pago.Id}", movPago.Descripcion);
        Assert.Equal("por transferencia (TRF-9)", movPago.Detalle);
        var movAdelanto = Assert.Single(estado.Movimientos, m => m.Tipo == TipoMovimientoCuentaPorPagar.Anticipo);
        Assert.Equal($"Adelanto n.º {adelanto.Id}", movAdelanto.Descripcion);
        Assert.Equal("en efectivo", movAdelanto.Detalle);
        Assert.Equal("Calle Falsa 123, Ciudad de prueba, Provincia de prueba", estado.ProveedorDireccion);
        Assert.Equal(500m, estado.SaldoNeto);

        // La orden de pago impresa lleva el CUIT y la dirección del proveedor.
        Assert.NotNull(detallePago);
        Assert.Equal("Calle Falsa 123, Ciudad de prueba, Provincia de prueba", detallePago!.ProveedorDireccion);
        Assert.False(string.IsNullOrWhiteSpace(detallePago.ProveedorCuit));
    }

    // ── la anulación, en el día comercial ──────────────────────────────

    [Fact]
    public async Task Anulacion_ALas22DelUltimoDia_QuedaEnEsePeriodoYNoEnElSiguiente()
    {
        // 31/12/2026 a las 22 en Argentina es el 01/01/2027 a la 01 en UTC. La anulación se guarda en UTC.
        var reloj = RelojComercialFijo.EnUtc(new DateTimeOffset(2027, 1, 1, 1, 0, 0, TimeSpan.Zero));
        var service = new CuentaPorPagarService(_context, reloj, NullLogger<CuentaPorPagarService>.Instance);
        var prov = new Proveedor { Cuit = Interlocked.Increment(ref _seq).ToString(), RazonSocial = "Proveedor del fin de año", Activo = true };
        _context.Proveedores.Add(prov);
        await _context.SaveChangesAsync();
        var factura = await service.RegistrarComprobanteAsync(new ComprobanteProveedorRequest
        {
            ProveedorId = prov.Id, Tipo = TipoComprobanteProveedor.Factura, NumeroComprobante = "A-0001-00009999",
            FechaEmision = new DateTime(2026, 12, 15), ImporteNeto = 1000m, ImporteIva = 210m, ImporteTotal = 1210m
        }, "tester");
        Assert.True(factura.Ok, factura.Error);
        var anulada = await service.AnularComprobanteAsync(factura.Id!.Value, "Cargada dos veces", "tester");
        Assert.True(anulada.Ok, anulada.Error);

        var diciembre = await service.ObtenerEstadoCuentaAsync(prov.Id,
            new ConsultaEstadoCuenta(Desde: new DateTime(2026, 12, 1), Hasta: new DateTime(2026, 12, 31)));

        Assert.NotNull(diciembre);
        var anulacion = Assert.Single(diciembre!.Movimientos, m => m.Tipo == TipoMovimientoCuentaPorPagar.AnulacionComprobante);
        Assert.Equal(new DateTime(2026, 12, 31), anulacion.Fecha);
        Assert.Equal(0m, diciembre.SaldoAnterior);
        Assert.Equal(0m, diciembre.SaldoFinalPeriodo);
    }

    // ── el período pedido en la dirección ──────────────────────────────

    [Fact]
    public void ResolverPeriodo_SinNadaSonLosUltimos3Meses_YLasFechasEscritasValenMasQueUnBoton()
    {
        var hoy = new DateTime(2026, 11, 14);
        static (PeriodoCuentaCorriente, DateTime?, DateTime?) Esperado(PeriodoCuentaCorriente p, DateTime? d, DateTime? h) => (p, d, h);

        Assert.Equal(Esperado(PeriodoCuentaCorriente.TresMeses, new DateTime(2026, 8, 14), null),
            EstadoCuentaViewModel.ResolverPeriodo(null, null, null, hoy));
        Assert.Equal(Esperado(PeriodoCuentaCorriente.EsteAnio, new DateTime(2026, 1, 1), null),
            EstadoCuentaViewModel.ResolverPeriodo("anio", null, null, hoy));
        Assert.Equal(Esperado(PeriodoCuentaCorriente.Todo, null, null),
            EstadoCuentaViewModel.ResolverPeriodo("todo", null, null, hoy));
        Assert.Equal(Esperado(PeriodoCuentaCorriente.Otro, new DateTime(2026, 3, 1), new DateTime(2026, 5, 31)),
            EstadoCuentaViewModel.ResolverPeriodo("todo", new DateTime(2026, 3, 1), new DateTime(2026, 5, 31), hoy));
        // Al revés, se dan vuelta.
        Assert.Equal(Esperado(PeriodoCuentaCorriente.Otro, new DateTime(2026, 3, 1), new DateTime(2026, 5, 31)),
            EstadoCuentaViewModel.ResolverPeriodo(null, new DateTime(2026, 5, 31), new DateTime(2026, 3, 1), hoy));
        Assert.Equal(Esperado(PeriodoCuentaCorriente.Otro, null, new DateTime(2026, 5, 31)),
            EstadoCuentaViewModel.ResolverPeriodo(null, null, new DateTime(2026, 5, 31), hoy));
    }
}
