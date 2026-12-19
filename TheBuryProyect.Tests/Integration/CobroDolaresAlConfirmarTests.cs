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
using TheBuryProject.Services.Models;
using TheBuryProject.Services.Moneda;
using TheBuryProject.Services.Validators;
using TheBuryProject.Tests.Helpers;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Fase 4.8: «Moneda de cobro» elegida ANTES de confirmar una venta en efectivo. Con dólares billete, la confirmación y la recepción
/// de los dólares ocurren en la misma transacción: no queda un ingreso en pesos ficticio ni una venta confirmada sin su cambio.
/// VentaService, CajaService y CajaDolaresService reales sobre SQLite.
/// </summary>
public sealed partial class CobroDolaresAlConfirmarTests : IDisposable
{
    private const decimal Cotizacion = 1_000m;
    private const int CotizacionId = 77;
    private const string Cajero = "cajero";

    private readonly SqliteConnection _connection;
    private readonly AppDbContext _context;
    private readonly CajaService _caja;
    private readonly UsuarioCobro _usuario = new();
    private readonly CompuertaCobro _compuerta = new();

    public CobroDolaresAlConfirmarTests()
    {
        _connection = new SqliteConnection($"DataSource={Guid.NewGuid():N};Mode=Memory;Cache=Shared");
        _connection.Open();
        _context = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options);
        _context.Database.EnsureCreated();
        var mapper = new MapperConfiguration(cfg => cfg.AddProfile<MappingProfile>(), NullLoggerFactory.Instance).CreateMapper();
        _caja = new CajaService(_context, mapper, NullLogger<CajaService>.Instance, new StubNotificacionService());
        Mapper = mapper;
    }

    private IMapper Mapper { get; }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    // ------------------------------------------------------------------ dobles

    private sealed class CompuertaCobro : IPermisosDolares
    {
        public bool Abierta { get; set; } = true;
        public string? MotivoSinCajaDolares() => Abierta ? null : "cerrada por la prueba";
        public string? MotivoSinPactarDolares() => Abierta ? null : "cerrada por la prueba";
    }

    private sealed class CotizacionFija : ICotizacionDeudaProvider
    {
        public Task<CotizacionDeuda?> ObtenerAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<CotizacionDeuda?>(new CotizacionDeuda(Cotizacion, CotizacionId, DateTime.UtcNow, EstadoCotizacionDolar.Vigente));
    }

    private sealed class UsuarioCobro : ICurrentUserService
    {
        public bool PermisoMovimientos { get; set; } = true;
        /// <summary>Tanda de permisos de dólares: elegir la moneda comercial en dólares (ventas.pactardolares).</summary>
        public bool PermisoPactar { get; set; } = true;
        /// <summary>Fase 4.9: las altas por CreateAsync exigen el padrón de la caja salvo a los supervisores.</summary>
        public bool Supervisor { get; set; }
        /// <summary>Fase 4.9 (circuito vendedor / cajero): la prueba puede actuar como otro usuario.</summary>
        public string Nombre { get; set; } = Cajero;
        public string Id { get; set; } = "u-cajero";
        public string GetUsername() => Nombre;
        public string GetUserId() => Id;
        public bool IsAuthenticated() => true;
        public string? GetEmail() => null;
        public bool IsInRole(string role) => Supervisor && role == TheBuryProject.Models.Constants.Roles.Administrador;
        public bool HasPermission(string modulo, string accion) =>
            (PermisoMovimientos && modulo == "caja" && accion == "movements")
            || (PermisoPactar && modulo == PermisosDolares.ModuloVentas && accion == PermisosDolares.AccionPactarDolares);
        public string? GetIpAddress() => "127.0.0.1";
    }

    private sealed class ValidacionOk : IValidacionVentaService
    {
        public Task<ValidacionVentaResult> ValidarVentaCreditoPersonalAsync(int clienteId, decimal montoVenta, int? creditoId = null) =>
            Task.FromResult(new ValidacionVentaResult { NoViable = false });
        public Task<ValidacionVentaResult> ValidarConfirmacionVentaAsync(int ventaId) => Task.FromResult(new ValidacionVentaResult());
        public Task<PrevalidacionResultViewModel> PrevalidarAsync(int clienteId, decimal monto) => throw new NotImplementedException();
    }

    private sealed class AlertaStockNula : IAlertaStockService
    {
        public Task<int> VerificarYGenerarAlertasAsync(IEnumerable<int> productoIds) => Task.FromResult(0);
        public Task<int> GenerarAlertasStockBajoAsync(CancellationToken ct = default) => Task.FromResult(0);
        public Task<List<AlertaStock>> GetAlertasPendientesAsync() => throw new NotImplementedException();
        public Task<PaginatedResult<AlertaStockViewModel>> BuscarAsync(AlertaStockFiltroViewModel filtro) => throw new NotImplementedException();
        public Task<(int Pendientes, int Criticas)> ContarPorEstadoAsync(AlertaStockFiltroViewModel filtro) => throw new NotImplementedException();
        public Task<AlertaStockViewModel?> GetByIdAsync(int id) => throw new NotImplementedException();
        public Task<bool> ResolverAlertaAsync(int id, string usuarioResolucion, string? observaciones = null, byte[]? rowVersion = null) => throw new NotImplementedException();
        public Task<bool> IgnorarAlertaAsync(int id, string usuarioResolucion, string? observaciones = null, byte[]? rowVersion = null) => throw new NotImplementedException();
        public Task<bool> MarcarEnProcesoAsync(int id, string usuario, string? observaciones = null, byte[]? rowVersion = null) => throw new NotImplementedException();
        public Task<AlertaStockEstadisticasViewModel> GetEstadisticasAsync() => throw new NotImplementedException();
        public Task<List<AlertaStockViewModel>> GetAlertasByProductoIdAsync(int productoId) => throw new NotImplementedException();
        public Task<AlertaStock?> VerificarYGenerarAlertaAsync(int productoId) => throw new NotImplementedException();
        public Task<int> LimpiarAlertasAntiguasAsync(int diasAntiguedad = 30, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<List<ProductoCriticoViewModel>> GetProductosCriticosAsync() => throw new NotImplementedException();
    }

    private sealed class CreditoDisponibleNulo : ICreditoDisponibleService
    {
        public Task<decimal> ObtenerLimitePorPuntajeAsync(int puntaje, CancellationToken cancellationToken = default) => Task.FromResult(0m);
        public Task<decimal> CalcularSaldoVigenteAsync(int clienteId, CancellationToken cancellationToken = default) => Task.FromResult(0m);
        public Task<CreditoDisponibleResultado> CalcularDisponibleAsync(int clienteId, CancellationToken cancellationToken = default) =>
            Task.FromResult(new CreditoDisponibleResultado { Limite = 0m, Disponible = 0m });
        public Task<(bool Ok, List<string> Errores)> GuardarLimitesPorPuntajeAsync(IReadOnlyList<(int Puntaje, decimal LimiteMonto, bool Activo)> items, string usuario) => throw new NotImplementedException();
        public Task<List<PuntajeCreditoLimite>> GetAllLimitesPorPuntajeAsync() => throw new NotImplementedException();
    }

    private CajaDolaresService Dolares() =>
        new(_context, _compuerta, new RelojComercialFake(), NullLogger<CajaDolaresService>.Instance, new CotizacionFija());

    private VentaService Ventas(bool conCajaDolares = true) =>
        new(_context, Mapper, NullLogger<VentaService>.Instance, new AlertaStockNula(), new StubMovimientoStockEfectivo(),
            new FinancialCalculationService(), new VentaValidator(),
            new VentaNumberGenerator(_context, NullLogger<VentaNumberGenerator>.Instance), new PrecioVigenteResolver(_context),
            _usuario, new ValidacionOk(), _caja, new CreditoDisponibleNulo(), new StubContratoVentaCreditoService(),
            new StubConfiguracionPagoServiceVenta(), cajaDolares: conCajaDolares ? Dolares() : null, criteriosDolares: new TheBuryProject.Tests.Helpers.CriteriosDolaresDePrueba());

    // ------------------------------------------------------------------ datos

    private async Task<AperturaCaja> AbrirAsync(decimal pesos = 10_000m)
    {
        var caja = new Caja { Codigo = "C" + Guid.NewGuid().ToString("N")[..6], Nombre = "Caja", Activa = true };
        _context.Cajas.Add(caja);
        await _context.SaveChangesAsync();
        return await _caja.AbrirCajaAsync(new AbrirCajaViewModel { CajaId = caja.Id, MontoInicial = pesos }, Cajero);
    }

    private async Task<Venta> PresupuestoAsync(decimal total = 145_500m, TipoPago tipoPago = TipoPago.Efectivo)
    {
        var sufijo = Guid.NewGuid().ToString("N")[..6];
        var categoria = new Categoria { Codigo = "C" + sufijo, Nombre = "Cat" + sufijo };
        var marca = new Marca { Codigo = "M" + sufijo, Nombre = "Marca" + sufijo };
        var cliente = new Cliente { Nombre = "Cliente", Apellido = sufijo, NumeroDocumento = "D" + sufijo, NivelRiesgo = NivelRiesgoCredito.AprobadoTotal };
        _context.AddRange(categoria, marca, cliente);
        await _context.SaveChangesAsync();
        var producto = new Producto { Codigo = "P" + sufijo, Nombre = "Producto " + sufijo, PrecioVenta = total, StockActual = 10, CategoriaId = categoria.Id, MarcaId = marca.Id };
        _context.Productos.Add(producto);
        await _context.SaveChangesAsync();
        var venta = new Venta
        {
            ClienteId = cliente.Id, Numero = "V" + sufijo, Estado = EstadoVenta.Presupuesto, TipoPago = tipoPago, Total = total,
            RequiereAutorizacion = false, EstadoAutorizacion = EstadoAutorizacionVenta.NoRequiere
        };
        _context.Ventas.Add(venta);
        await _context.SaveChangesAsync();
        _context.VentaDetalles.Add(new VentaDetalle { VentaId = venta.Id, ProductoId = producto.Id, Cantidad = 1, PrecioUnitario = total, Subtotal = total });
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();
        return venta;
    }

    private static CobroDolaresConfirmacion Cobro(decimal usd, int cotizacionId = CotizacionId, Guid? clave = null) =>
        new(usd, cotizacionId, clave ?? Guid.NewGuid());

    private async Task<EstadoVenta> EstadoAsync(int ventaId) =>
        (await _context.Ventas.AsNoTracking().SingleAsync(v => v.Id == ventaId)).Estado;

    /// <summary>Tras un rechazo: la venta sigue sin confirmar y la caja no registró nada (ni pesos de la venta ni dólares).</summary>
    private async Task AsertarSinEfectosAsync(int ventaId, int aperturaId, decimal fondo)
    {
        _context.ChangeTracker.Clear();
        Assert.Equal(EstadoVenta.Presupuesto, await EstadoAsync(ventaId));
        Assert.False(await _context.MovimientosCaja.AsNoTracking().AnyAsync(m => m.VentaId == ventaId));
        Assert.False(await _context.MovimientosCaja.AsNoTracking().AnyAsync(m => m.Concepto == ConceptoMovimientoCaja.CambioMoneda));
        Assert.False(await _context.MovimientosCajaDolares.AsNoTracking().AnyAsync());
        Assert.Equal(fondo, await _caja.CalcularSaldoActualAsync(aperturaId));
    }

    // ------------------------------------------------------------------ pruebas

    [Fact]
    public async Task ConDolaresQueCubrenElTotal_ConfirmaYRecibeEnLaMismaOperacion_VueltoEnPesos()
    {
        var apertura = await AbrirAsync(pesos: 10_000m);
        var venta = await PresupuestoAsync(145_500m);

        Assert.True(await Ventas().ConfirmarVentaAsync(venta.Id, Cobro(150m)));

        _context.ChangeTracker.Clear();
        Assert.Equal(EstadoVenta.Confirmada, await EstadoAsync(venta.Id));
        // Pesos: fondo + venta 145.500 − cambio 150.000 = fondo − vuelto 4.500. Nunca entraron los pesos de la venta.
        Assert.Equal(10_000m - 4_500m, await _caja.CalcularSaldoActualAsync(apertura.Id));
        Assert.Equal(150m, (await Dolares().ObtenerResumenAsync(apertura.Id)).Esperado);
        var ingreso = await _context.MovimientosCajaDolares.AsNoTracking().SingleAsync();
        Assert.Equal(((int?)venta.Id, (decimal?)Cotizacion, (int?)CotizacionId), (ingreso.VentaId, ingreso.TipoCambio, ingreso.TipoCambioCotizacionId));
        // La venta no cambia de moneda: total y medio en pesos.
        var guardada = await _context.Ventas.AsNoTracking().SingleAsync(v => v.Id == venta.Id);
        Assert.Equal((145_500m, TipoPago.Efectivo), (guardada.Total, guardada.TipoPago));
    }

    [Fact]
    public async Task ConDolaresExactos_ElCierreConciliaPesosYDolares()
    {
        var apertura = await AbrirAsync(pesos: 10_000m);
        var venta = await PresupuestoAsync(150_000m);

        Assert.True(await Ventas().ConfirmarVentaAsync(venta.Id, Cobro(150m)));

        _context.ChangeTracker.Clear();
        var cierre = await _caja.CerrarCajaAsync(new CerrarCajaViewModel { AperturaCajaId = apertura.Id, EfectivoContado = 10_000m, DolaresContados = 150m }, Cajero);
        Assert.False(cierre.TieneDiferencia);
        Assert.Equal((0m, (decimal?)0m), (cierre.Diferencia, cierre.ArqueoDolaresDiferencia));
    }

    [Fact]
    public async Task DolaresQueNoCubrenElTotal_NoConfirmaNada()
    {
        var apertura = await AbrirAsync();
        var venta = await PresupuestoAsync(145_500m);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => Ventas().ConfirmarVentaAsync(venta.Id, Cobro(140m)));
        Assert.Contains("no cubren el total", ex.Message);
        await AsertarSinEfectosAsync(venta.Id, apertura.Id, 10_000m);
    }

    [Fact]
    public async Task VueltoSobreElTope_NoConfirmaNada()
    {
        var apertura = await AbrirAsync(pesos: 100_000m);
        var venta = await PresupuestoAsync(145_500m);
        var config = await _context.ConfiguracionesMoneda.SingleAsync();
        config.VueltoMaximoUsd = 10m;
        await _context.SaveChangesAsync();

        // US$ 160 = $ 160.000: vuelto $ 14.500, mayor que el tope (US$ 10 = $ 10.000).
        await Assert.ThrowsAsync<InvalidOperationException>(() => Ventas().ConfirmarVentaAsync(venta.Id, Cobro(160m)));
        await AsertarSinEfectosAsync(venta.Id, apertura.Id, 100_000m);
    }

    [Fact]
    public async Task CotizacionCambiadaDesdeQueSeMostro_NoConfirmaNada()
    {
        var apertura = await AbrirAsync();
        var venta = await PresupuestoAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() => Ventas().ConfirmarVentaAsync(venta.Id, Cobro(150m, cotizacionId: CotizacionId - 1)));
        await AsertarSinEfectosAsync(venta.Id, apertura.Id, 10_000m);
    }

    [Fact]
    public async Task SinPesosParaElVuelto_NoConfirmaNada()
    {
        var apertura = await AbrirAsync(pesos: 0m);
        var venta = await PresupuestoAsync(145_500m);

        await Assert.ThrowsAsync<InvalidOperationException>(() => Ventas().ConfirmarVentaAsync(venta.Id, Cobro(150m)));
        await AsertarSinEfectosAsync(venta.Id, apertura.Id, 0m);
    }

    [Fact]
    public async Task SinPermisoDeMovimientosDeCaja_RechazaAntesDeTocarNada()
    {
        var apertura = await AbrirAsync();
        var venta = await PresupuestoAsync();
        _usuario.PermisoMovimientos = false;

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => Ventas().ConfirmarVentaAsync(venta.Id, Cobro(150m)));
        Assert.Contains("caja.movements", ex.Message);
        await AsertarSinEfectosAsync(venta.Id, apertura.Id, 10_000m);
    }

    [Fact]
    public async Task CompuertaCerrada_RechazaAntesDeTocarNada()
    {
        var apertura = await AbrirAsync();
        var venta = await PresupuestoAsync();
        _compuerta.Abierta = false;

        await Assert.ThrowsAsync<InvalidOperationException>(() => Ventas().ConfirmarVentaAsync(venta.Id, Cobro(150m)));
        await AsertarSinEfectosAsync(venta.Id, apertura.Id, 10_000m);
    }

    [Fact]
    public async Task SinCajaEnDolaresEnLaInstalacion_Rechaza()
    {
        var apertura = await AbrirAsync();
        var venta = await PresupuestoAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() => Ventas(conCajaDolares: false).ConfirmarVentaAsync(venta.Id, Cobro(150m)));
        await AsertarSinEfectosAsync(venta.Id, apertura.Id, 10_000m);
    }

    [Fact]
    public async Task MedioDistintoDeEfectivo_NoSeCobraEnDolares()
    {
        var apertura = await AbrirAsync();
        var venta = await PresupuestoAsync(tipoPago: TipoPago.Transferencia);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => Ventas().ConfirmarVentaAsync(venta.Id, Cobro(150m)));
        Assert.Contains("efectivo", ex.Message);
        _context.ChangeTracker.Clear();
        Assert.Equal(EstadoVenta.Presupuesto, await EstadoAsync(venta.Id));
        Assert.False(await _context.MovimientosCajaDolares.AsNoTracking().AnyAsync());
        Assert.False(await _context.MovimientosCaja.AsNoTracking().AnyAsync(m => m.VentaId == venta.Id));
    }

    [Fact]
    public async Task EnPesos_SinPermisoNiCajaEnDolares_ConfirmaComoSiempre()
    {
        var apertura = await AbrirAsync();
        var venta = await PresupuestoAsync(145_500m);
        _usuario.PermisoMovimientos = false;
        _compuerta.Abierta = false;

        Assert.True(await Ventas(conCajaDolares: false).ConfirmarVentaAsync(venta.Id, null));

        _context.ChangeTracker.Clear();
        Assert.Equal(EstadoVenta.Confirmada, await EstadoAsync(venta.Id));
        Assert.Equal(10_000m + 145_500m, await _caja.CalcularSaldoActualAsync(apertura.Id));
        Assert.False(await _context.MovimientosCajaDolares.AsNoTracking().AnyAsync());
    }

    [Fact]
    public async Task CondicionesDeVenta_SoloConCompuertaYCotizacion()
    {
        var condiciones = await Dolares().ObtenerCondicionesVentaAsync();
        Assert.NotNull(condiciones);
        Assert.Equal((CotizacionId, Cotizacion), (condiciones!.CotizacionId, condiciones.TipoCambio));

        _compuerta.Abierta = false;
        Assert.Null(await Dolares().ObtenerCondicionesVentaAsync());
    }
}
