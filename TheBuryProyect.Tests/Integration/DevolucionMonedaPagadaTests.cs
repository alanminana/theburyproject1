using AutoMapper;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Moneda;
using TheBuryProject.Tests.Helpers;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Etapa 2 de dolarización, decisión 5 del propietario (2026-12-14): «devolución en la moneda pagada». El reembolso en dinero de una venta cobrada
/// en dólares billete devuelve esos dólares (a la cotización con que entraron) y el resto en pesos; sin dólares recibidos, todo sigue en pesos.
/// Caja real en pesos y libro de dólares real, sobre SQLite.
/// </summary>
public sealed class DevolucionMonedaPagadaTests : IDisposable
{
    private const decimal Cotizacion = 1_500m;
    private const int CotizacionId = 91;
    private const string Cajero = "cajero";

    private readonly SqliteConnection _connection;
    private readonly AppDbContext _context;
    private readonly CajaService _caja;
    private readonly CajaDolaresService _dolares;
    private readonly DevolucionService _devoluciones;

    public DevolucionMonedaPagadaTests()
    {
        _connection = new SqliteConnection($"DataSource={Guid.NewGuid():N};Mode=Memory;Cache=Shared");
        _connection.Open();
        _context = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options);
        _context.Database.EnsureCreated();
        var mapper = new MapperConfiguration(cfg => cfg.AddProfile<MappingProfile>(), NullLoggerFactory.Instance).CreateMapper();
        _caja = new CajaService(_context, mapper, NullLogger<CajaService>.Instance, new StubNotificacionService());
        _dolares = new CajaDolaresService(_context, _permisos, new RelojComercialFake(), NullLogger<CajaDolaresService>.Instance,
            new CotizacionFija());
        _devoluciones = new DevolucionService(_context, new MovimientoStockService(_context, NullLogger<MovimientoStockService>.Instance),
            new UsuarioCajero(), NullLogger<DevolucionService>.Instance, _caja, null, _dolares);
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    // ---------------------------------------------------------------- casos

    [Fact]
    public async Task VentaCobradaTodaEnDolares_SeReembolsaEnDolares_SinTocarLosPesos()
    {
        var apertura = await AbrirAsync(pesos: 200_000m);
        var venta = await VentaCobradaAsync(apertura.Id, 150_000m);
        await RecibirAsync(apertura.Id, venta.Id, 100m);                              // US$ 100 a 1.500 = $ 150.000, sin vuelto
        var pesosAntes = await _caja.CalcularSaldoActualAsync(apertura.Id);

        var devolucion = await CompletarAsync(venta, 150_000m);

        Assert.Equal(EstadoDevolucion.Completada, devolucion.Estado);
        Assert.Equal(pesosAntes, await _caja.CalcularSaldoActualAsync(apertura.Id));   // ningún egreso en pesos
        Assert.Equal(0, await EgresosPesosDevolucionAsync());
        var egreso = Assert.Single(await EgresosDolaresAsync());
        Assert.Equal(100m, egreso.MontoUsd);
        Assert.Equal(150_000m, egreso.EquivalentePesos);
        Assert.Equal(Cotizacion, egreso.TipoCambio);
        Assert.Equal(venta.Id, egreso.VentaId);
        Assert.Equal(devolucion.NumeroDevolucion, egreso.Referencia);
        Assert.Equal(ReembolsoDolares.Clave(devolucion.Id), egreso.IdempotencyKey);
        Assert.Equal(0m, (await _dolares.ObtenerResumenAsync(apertura.Id)).Esperado);
    }

    [Fact]
    public async Task ReembolsoEnDolares_NoExigeElPermisoDeOperarDolaresBillete()
    {
        // V-2: devolver es la consecuencia de una venta ya cobrada; lo gobierna devoluciones.complete, no caja.dolares.
        var apertura = await AbrirAsync(pesos: 200_000m);
        var venta = await VentaCobradaAsync(apertura.Id, 150_000m);
        await RecibirAsync(apertura.Id, venta.Id, 100m);
        _permisos.CajaDolares = false;

        var devolucion = await CompletarAsync(venta, 150_000m);

        Assert.Equal(EstadoDevolucion.Completada, devolucion.Estado);
        Assert.Equal(100m, Assert.Single(await EgresosDolaresAsync()).MontoUsd);
        Assert.Equal(0m, (await _dolares.ObtenerResumenAsync(apertura.Id)).Esperado);
    }

    [Fact]
    public async Task PagoMixto_DosDevolucionesParciales_RepartenProporcional_YCierranExacto()
    {
        var apertura = await AbrirAsync(pesos: 200_000m);
        var venta = await VentaCobradaAsync(apertura.Id, 150_000m);
        await RecibirAsync(apertura.Id, venta.Id, 60m);                               // $ 90.000 en dólares, $ 60.000 en pesos

        await CompletarAsync(venta, 75_000m);
        await CompletarAsync(venta, 75_000m);

        var egresosUsd = await EgresosDolaresAsync();
        Assert.Equal(new[] { 30m, 30m }, egresosUsd.Select(e => e.MontoUsd));
        Assert.Equal(new decimal?[] { 45_000m, 45_000m }, egresosUsd.Select(e => e.EquivalentePesos));
        Assert.Equal(new[] { 30_000m, 30_000m }, await MontosEgresosPesosDevolucionAsync());
        Assert.Equal(0m, (await _dolares.ObtenerResumenAsync(apertura.Id)).Esperado);
        // Pesos: 200.000 + 150.000 (venta) − 90.000 (cambio) − 60.000 (reembolsos en pesos) = 200.000.
        Assert.Equal(200_000m, await _caja.CalcularSaldoActualAsync(apertura.Id));
    }

    [Fact]
    public async Task ConVuelto_DevuelveLosDolaresAplicados_NoLosBilletesEntregados()
    {
        var apertura = await AbrirAsync(pesos: 200_000m);
        var venta = await VentaCobradaAsync(apertura.Id, 145_500m);
        await RecibirAsync(apertura.Id, venta.Id, 100m);                              // $ 150.000: vuelto $ 4.500 (US$ 3) en pesos

        await CompletarAsync(venta, 145_500m);

        var egreso = Assert.Single(await EgresosDolaresAsync());
        Assert.Equal(97m, egreso.MontoUsd);
        Assert.Equal(145_500m, egreso.EquivalentePesos);
        Assert.Equal(0, await EgresosPesosDevolucionAsync());
        Assert.Equal(3m, (await _dolares.ObtenerResumenAsync(apertura.Id)).Esperado);
    }

    [Fact]
    public async Task DetalleDeLaDevolucion_LoEstimadoAntesEsLoQueSeRegistraAlCompletar()
    {
        var apertura = await AbrirAsync(pesos: 200_000m);
        var venta = await VentaCobradaAsync(apertura.Id, 150_000m);
        await RecibirAsync(apertura.Id, venta.Id, 60m);
        var aprobada = await AprobadaAsync(venta, 75_000m);

        var estimado = await _devoluciones.ObtenerReembolsoEnDolaresAsync(aprobada);
        var completada = await _devoluciones.CompletarDevolucionAsync(aprobada.Id, aprobada.RowVersion);
        var registrado = await _devoluciones.ObtenerReembolsoEnDolaresAsync(completada);

        Assert.Equal(new ReembolsoEnDolares(30m, 45_000m, Cotizacion), estimado);
        Assert.Equal(estimado, registrado);
    }

    [Fact]
    public async Task DetalleDeLaDevolucion_SinDolares_OSinReembolso_NoInformaParteEnDolares()
    {
        var apertura = await AbrirAsync(pesos: 200_000m);
        var enPesos = await VentaCobradaAsync(apertura.Id, 150_000m);
        var enDolares = await VentaCobradaAsync(apertura.Id, 150_000m);
        await RecibirAsync(apertura.Id, enDolares.Id, 100m);
        var cambio = await AprobadaAsync(enDolares, 150_000m);
        cambio.TipoResolucion = TipoResolucionDevolucion.CambioMismoProducto;

        Assert.Null(await _devoluciones.ObtenerReembolsoEnDolaresAsync(await AprobadaAsync(enPesos, 50_000m)));
        Assert.Null(await _devoluciones.ObtenerReembolsoEnDolaresAsync(cambio));
    }

    [Fact]
    public async Task SinDolaresRecibidos_ElReembolsoSigueTodoEnPesos()
    {
        var apertura = await AbrirAsync(pesos: 200_000m);
        var venta = await VentaCobradaAsync(apertura.Id, 150_000m);

        await CompletarAsync(venta, 50_000m);

        Assert.Equal(new[] { 50_000m }, await MontosEgresosPesosDevolucionAsync());
        Assert.Empty(await EgresosDolaresAsync());
    }

    [Fact]
    public async Task SinBilletesSuficientes_NoSeCompletaNiSeReembolsaNada()
    {
        var apertura = await AbrirAsync(pesos: 200_000m);
        var venta = await VentaCobradaAsync(apertura.Id, 150_000m);
        await RecibirAsync(apertura.Id, venta.Id, 100m);
        await _dolares.RegistrarManualAsync(new MovimientoDolaresManual(apertura.Id, TipoMovimientoCaja.Egreso,
            ConceptoMovimientoCaja.ExtraccionEfectivo, 80m, "Depósito en el banco", null, null, Guid.NewGuid()), Cajero);
        var pesosAntes = await _caja.CalcularSaldoActualAsync(apertura.Id);
        var devolucion = await AprobadaAsync(venta, 150_000m);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _devoluciones.CompletarDevolucionAsync(devolucion.Id, devolucion.RowVersion));

        Assert.Contains("se devuelve en dólares", ex.Message);
        _context.ChangeTracker.Clear();
        Assert.Equal(EstadoDevolucion.Aprobada, (await _context.Devoluciones.SingleAsync(d => d.Id == devolucion.Id)).Estado);
        Assert.Equal(pesosAntes, await _caja.CalcularSaldoActualAsync(apertura.Id));
        Assert.Empty(await EgresosDolaresAsync());
        Assert.Equal(20m, (await _dolares.ObtenerResumenAsync(apertura.Id)).Esperado);
    }

    [Fact]
    public async Task DevolucionAnteriorPagadaEnPesos_NoSeRecuperaDespues()
    {
        var apertura = await AbrirAsync(pesos: 200_000m);
        var venta = await VentaCobradaAsync(apertura.Id, 150_000m);
        await RecibirAsync(apertura.Id, venta.Id, 60m);
        // Devolución completada antes de esta regla: se reembolsó toda en pesos y no tiene asiento en dólares.
        var historica = await AprobadaAsync(venta, 75_000m);
        historica.Estado = EstadoDevolucion.Completada;
        await _context.SaveChangesAsync();

        await CompletarAsync(venta, 75_000m);

        // Solo la parte que corresponde a esta devolución (la mitad de los US$ 60), no la de la anterior.
        var egreso = Assert.Single(await EgresosDolaresAsync());
        Assert.Equal(30m, egreso.MontoUsd);
        Assert.Equal(45_000m, egreso.EquivalentePesos);
        Assert.Equal(new[] { 30_000m }, await MontosEgresosPesosDevolucionAsync());
    }

    [Fact]
    public async Task VentaPactadaEnDolares_SeDevuelve_YReembolsaEnLaMonedaPagada()
    {
        var apertura = await AbrirAsync(pesos: 200_000m);
        var venta = await VentaCobradaAsync(apertura.Id, 150_000m, pactadaEnDolares: true);
        await _dolares.RecibirAsync(new RecepcionDolares(apertura.Id, 100m, venta.Id, null, CotizacionId, Guid.NewGuid(),
            ExigeCubrirTodo: true, TotalPactadoUsd: 100m), Cajero);
        var cliente = await _context.Clientes.SingleAsync();
        var producto = await _context.Productos.SingleAsync();

        // VP-07: antes se rechazaba toda devolución de una venta en dólares.
        var creada = await _devoluciones.CrearDevolucionAsync(
            new Devolucion { VentaId = venta.Id, ClienteId = cliente.Id, Motivo = MotivoDevolucion.DefectoFabrica, Descripcion = "Prueba",
                TipoResolucion = TipoResolucionDevolucion.ReembolsoDinero },
            new List<DevolucionDetalle> { new() { ProductoId = producto.Id, Cantidad = 1 } });
        Assert.Equal(150_000m, creada.TotalDevolucion);
        var aprobada = await _devoluciones.AprobarDevolucionAsync(creada.Id, "gerente",
            (await _context.Devoluciones.AsNoTracking().SingleAsync(d => d.Id == creada.Id)).RowVersion);
        await _devoluciones.CompletarDevolucionAsync(aprobada.Id,
            (await _context.Devoluciones.AsNoTracking().SingleAsync(d => d.Id == creada.Id)).RowVersion);

        var egreso = Assert.Single(await EgresosDolaresAsync());
        Assert.Equal(100m, egreso.MontoUsd);
        Assert.Equal(0, await EgresosPesosDevolucionAsync());
    }

    [Theory]
    [InlineData("1000", "1", "0", "1", null, null)]                        // menos de medio centavo de dólar: sale en pesos
    [InlineData("150000", "100", "0", "150000", "100", "150000")]
    [InlineData("150000", "100", "149000", "1000", "0.66", "990")]          // US$ 0,67 valdrían $ 1.005: se devuelven 0,66 y $ 10 en pesos
    [InlineData("1500", "1", "0", "1", null, null)]                         // Codex: $ 1 primero, en pesos…
    [InlineData("1500", "1", "1", "1499", "0.99", "1485")]                  // …y los $ 1.499 restantes no devuelven US$ 1 entero ($ 1.500)
    [InlineData("1500", "1", "7", "1", null, null)]                         // tramo de US$ 0,01 que vale más que el reembolso: en pesos
    [InlineData("150000", "100", "149999", "1", null, null)]               // el tramo final ya no tiene centavos de dólar
    [InlineData("150000", "100", "200000", "1", null, null)]               // ya se reembolsó todo lo cobrado
    public void Repartir_EsFuncionDelAcumulado(string cobrado, string usd, string antes, string reembolso, string? esperadoUsd, string? esperadoPesos)
    {
        static decimal D(string s) => decimal.Parse(s, System.Globalization.CultureInfo.InvariantCulture);
        var r = ReembolsoDolares.Repartir(
            [new ReembolsoDolares.Recepcion(D(usd), D(cobrado), 0m, D(cobrado) / D(usd))], D(cobrado), D(antes), D(reembolso));
        Assert.Equal(esperadoUsd is null ? null : D(esperadoUsd), r?.MontoUsd);
        Assert.Equal(esperadoPesos is null ? null : D(esperadoPesos), r?.EquivalentePesos);
    }

    [Fact]
    public async Task DevolucionesSucesivas_ElClienteRecibeExactoLoReembolsado_NiUnPesoDeMas()
    {
        // Revisión de Codex: venta de $ 1.500 cobrada con US$ 1; se devuelve $ 1 y después $ 1.499.
        var apertura = await AbrirAsync(pesos: 10_000m);
        var venta = await VentaCobradaAsync(apertura.Id, 1_500m);
        await RecibirAsync(apertura.Id, venta.Id, 1m);

        await CompletarAsync(venta, 1m);
        await CompletarAsync(venta, 1_499m);

        var usd = Assert.Single(await EgresosDolaresAsync());
        var pesos = await MontosEgresosPesosDevolucionAsync();
        Assert.Equal((0.99m, (decimal?)1_485m), (usd.MontoUsd, usd.EquivalentePesos));
        Assert.Equal(new[] { 1m, 14m }, pesos);
        // Valor entregado = lo reembolsado: $ 1 + $ 14 + US$ 0,99 a $ 1.500.
        Assert.Equal(1_500m, pesos.Sum() + usd.MontoUsd * Cotizacion);
        Assert.Equal(0.01m, (await _dolares.ObtenerResumenAsync(apertura.Id)).Esperado);
    }

    [Fact]
    public void Repartir_ReembolsoTotal_ConVuelto_DevuelveEnterosLosDolaresAplicados()
    {
        // QA del laboratorio: US$ 10 a $ 1.590 por una venta de $ 12.114,40 con $ 3.785,60 de vuelto (quedan aplicados US$ 7,62). Con la
        // cotización redondeada a 4 decimales antes de dividir, el reembolso total devolvía US$ 7,61 y $ 15,90 en pesos.
        var r = ReembolsoDolares.Repartir([new ReembolsoDolares.Recepcion(10m, 15_900m, 3_785.60m, 1_590m)], 12_114.40m, 0m, 12_114.40m);

        Assert.Equal(7.62m, r?.MontoUsd);
        Assert.Equal(12_114.40m, r?.EquivalentePesos);
    }

    [Fact]
    public void Repartir_RecepcionHistoricaSinVuelto_SeDevuelveEnPesos()
    {
        Assert.Null(ReembolsoDolares.Repartir([new ReembolsoDolares.Recepcion(100m, 150_000m, null, Cotizacion)], 150_000m, 0m, 150_000m));
    }

    // ---------------------------------------------------------------- datos

    private async Task<AperturaCaja> AbrirAsync(decimal pesos)
    {
        var caja = new Caja { Codigo = "C" + Guid.NewGuid().ToString("N")[..6], Nombre = "Caja", Activa = true };
        _context.Cajas.Add(caja);
        await _context.SaveChangesAsync();
        return await _caja.AbrirCajaAsync(new AbrirCajaViewModel { CajaId = caja.Id, MontoInicial = pesos }, Cajero);
    }

    private async Task<Venta> VentaCobradaAsync(int aperturaId, decimal total, bool pactadaEnDolares = false)
    {
        var doc = Guid.NewGuid().ToString("N")[..8];
        var cliente = new Cliente { Nombre = "Cli", Apellido = "Dev", TipoDocumento = "DNI", NumeroDocumento = doc, Email = $"{doc}@t.com", Activo = true };
        var cat = new Categoria { Codigo = doc, Nombre = "Cat-" + doc, Activo = true };
        var marca = new Marca { Codigo = doc, Nombre = "Marca-" + doc, Activo = true };
        _context.AddRange(cliente, cat, marca);
        await _context.SaveChangesAsync();
        var producto = new Producto { Codigo = doc, Nombre = "Prod-" + doc, CategoriaId = cat.Id, MarcaId = marca.Id, PrecioCompra = 10m,
            PrecioVenta = total, PorcentajeIVA = 21m, StockActual = 10m, Activo = true };
        _context.Productos.Add(producto);
        if (pactadaEnDolares && !await _context.CotizacionesDolar.AnyAsync(c => c.Id == CotizacionId))
            _context.CotizacionesDolar.Add(new DolarCotizacion
            {
                Id = CotizacionId, Tipo = TipoDolar.Oficial, Fuente = FuenteCotizacionDolar.DolarApi, Origen = OrigenCotizacionDolar.Automatica,
                Compra = Cotizacion, Venta = Cotizacion + 40m, FechaDatoUtc = DateTime.UtcNow, RegistradaUtc = DateTime.UtcNow,
                UltimaVerificacionUtc = DateTime.UtcNow
            });
        await _context.SaveChangesAsync();
        var venta = new Venta
        {
            Numero = "V-" + doc, ClienteId = cliente.Id, Estado = EstadoVenta.Facturada, TipoPago = TipoPago.Efectivo, FechaVenta = DateTime.UtcNow,
            Total = total, MonedaComercial = pactadaEnDolares ? CodigoMoneda.USD : CodigoMoneda.ARS,
            CotizacionPactada = pactadaEnDolares ? Cotizacion : null, CotizacionPactadaId = pactadaEnDolares ? CotizacionId : null, TotalPactadoUsd = pactadaEnDolares ? total / Cotizacion : null,
            Detalles = { new VentaDetalle { ProductoId = producto.Id, Cantidad = 1, PrecioUnitario = total, Subtotal = total, PorcentajeIVA = 21m,
                SubtotalFinal = total } }
        };
        _context.Ventas.Add(venta);
        await _context.SaveChangesAsync();
        _context.MovimientosCaja.Add(new MovimientoCaja
        {
            AperturaCajaId = aperturaId, Tipo = TipoMovimientoCaja.Ingreso, Concepto = ConceptoMovimientoCaja.VentaEfectivo, Monto = total,
            Descripcion = "Venta", Referencia = venta.Numero, VentaId = venta.Id, TipoPago = TipoPago.Efectivo, Usuario = Cajero,
            FechaMovimiento = DateTime.UtcNow
        });
        await _context.SaveChangesAsync();
        return venta;
    }

    private Task<ResultadoRecepcionDolares> RecibirAsync(int aperturaId, int ventaId, decimal usd) =>
        _dolares.RecibirAsync(new RecepcionDolares(aperturaId, usd, ventaId, null, CotizacionId, Guid.NewGuid()), Cajero);

    private async Task<Devolucion> AprobadaAsync(Venta venta, decimal total)
    {
        var devolucion = new Devolucion
        {
            NumeroDevolucion = "DEV-" + Guid.NewGuid().ToString("N")[..6], VentaId = venta.Id, ClienteId = venta.ClienteId!.Value,
            Motivo = MotivoDevolucion.DefectoFabrica, Descripcion = "Prueba", Estado = EstadoDevolucion.Aprobada,
            TipoResolucion = TipoResolucionDevolucion.ReembolsoDinero, FechaDevolucion = DateTime.UtcNow, TotalDevolucion = total
        };
        _context.Devoluciones.Add(devolucion);
        await _context.SaveChangesAsync();
        await _context.Entry(devolucion).ReloadAsync();
        return devolucion;
    }

    private async Task<Devolucion> CompletarAsync(Venta venta, decimal total)
    {
        var devolucion = await AprobadaAsync(venta, total);
        return await _devoluciones.CompletarDevolucionAsync(devolucion.Id, devolucion.RowVersion);
    }

    private Task<List<MovimientoCajaDolares>> EgresosDolaresAsync() =>
        _context.MovimientosCajaDolares.AsNoTracking()
            .Where(m => m.Tipo == TipoMovimientoCaja.Egreso && m.Concepto == ConceptoMovimientoCaja.DevolucionCliente)
            .OrderBy(m => m.Id).ToListAsync();

    private Task<List<decimal>> MontosEgresosPesosDevolucionAsync() =>
        _context.MovimientosCaja.AsNoTracking()
            .Where(m => m.Concepto == ConceptoMovimientoCaja.DevolucionCliente)
            .OrderBy(m => m.Id).Select(m => m.Monto).ToListAsync();

    private Task<int> EgresosPesosDevolucionAsync() =>
        _context.MovimientosCaja.AsNoTracking().CountAsync(m => m.Concepto == ConceptoMovimientoCaja.DevolucionCliente);

    // ---------------------------------------------------------------- dobles

    private readonly PermisosVariables _permisos = new();

    /// <summary>Permiso de operar dólares billete del usuario actual; la prueba lo retira para comprobar que el reembolso no lo exige.</summary>
    private sealed class PermisosVariables : IPermisosDolares
    {
        public bool CajaDolares { get; set; } = true;
        public string? MotivoSinCajaDolares() => CajaDolares ? null : PermisosDolares.MotivoSinCajaDolares;
        public string? MotivoSinPactarDolares() => null;
    }

    private sealed class CotizacionFija : ICotizacionDeudaProvider
    {
        public Task<CotizacionDeuda?> ObtenerAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<CotizacionDeuda?>(new CotizacionDeuda(Cotizacion, CotizacionId, DateTime.UtcNow, EstadoCotizacionDolar.Vigente));
    }

    private sealed class UsuarioCajero : ICurrentUserService
    {
        public string GetUsername() => Cajero;
        public string GetUserId() => "user-cajero";
        public string GetEmail() => "cajero@test.com";
        public bool IsAuthenticated() => true;
        public bool IsInRole(string role) => false;
        public bool HasPermission(string modulo, string accion) => true;
        public string GetIpAddress() => "127.0.0.1";
    }
}
