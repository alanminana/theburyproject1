using AutoMapper;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;
using TheBuryProject.Services.Validators;
using TheBuryProject.Tests.Helpers;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Integration;

// ---------------------------------------------------------------------------
// Stubs mínimos — accesibles solo en este archivo
// ---------------------------------------------------------------------------

file sealed class StubCajaServiceCancelaCredito : ICajaService
{
    private readonly AperturaCaja _apertura;
    public StubCajaServiceCancelaCredito(AperturaCaja apertura) => _apertura = apertura;

    public Task<decimal?> ObtenerUltimoEfectivoCierreAsync(int cajaId) => Task.FromResult<decimal?>(null);
    public Task<AperturaCaja?> ObtenerAperturaActivaParaUsuarioAsync(string usuario) => Task.FromResult<AperturaCaja?>(_apertura);
    public Task<MovimientoCaja?> RegistrarContramovimientoVentaAsync(int ventaId, string ventaNumero, string motivo, string usuario)
        => Task.FromResult<MovimientoCaja?>(null);
    public Task<MovimientoCaja?> RegistrarMovimientoAnticipoAsync(int creditoId, string creditoNumero, decimal montoAnticipo, string usuario, int? ventaId = null)
        => Task.FromResult<MovimientoCaja?>(null);

    public Task<List<Caja>> ObtenerTodasCajasAsync() => throw new NotImplementedException();
    public Task<Caja?> ObtenerCajaPorIdAsync(int id) => throw new NotImplementedException();
    public Task<Caja> CrearCajaAsync(CajaViewModel model) => throw new NotImplementedException();
    public Task<Caja> ActualizarCajaAsync(int id, CajaViewModel model) => throw new NotImplementedException();
    public Task EliminarCajaAsync(int id, byte[]? rowVersion = null) => throw new NotImplementedException();
    public Task<bool> ExisteCodigoCajaAsync(string codigo, int? cajaIdExcluir = null) => throw new NotImplementedException();
    public Task<AperturaCaja> AbrirCajaAsync(AbrirCajaViewModel model, string usuario) => throw new NotImplementedException();
    public Task<AperturaCaja?> ObtenerAperturaActivaAsync(int cajaId) => throw new NotImplementedException();
    public Task<AperturaCaja?> ObtenerAperturaPorIdAsync(int id) => throw new NotImplementedException();
    public Task<List<AperturaCaja>> ObtenerAperturasAbiertasAsync() => throw new NotImplementedException();
    public Task<bool> TieneCajaAbiertaAsync(int cajaId) => throw new NotImplementedException();
    public Task<bool> ExisteAlgunaCajaAbiertaAsync() => throw new NotImplementedException();
    public Task<MovimientoCaja> RegistrarMovimientoAsync(MovimientoCajaViewModel model, string usuario) => throw new NotImplementedException();
    public Task<List<MovimientoCaja>> ObtenerMovimientosDeAperturaAsync(int aperturaId) => throw new NotImplementedException();
    public Task<decimal> CalcularSaldoActualAsync(int aperturaId) => throw new NotImplementedException();
    public Task<decimal> CalcularSaldoRealAsync(int aperturaId) => throw new NotImplementedException();
    public Task<MovimientoCaja> AcreditarMovimientoAsync(int movimientoId, string usuario) => throw new NotImplementedException();
    public Task<MovimientoCaja?> RegistrarMovimientoVentaAsync(int ventaId, string ventaNumero, decimal monto, TipoPago tipoPago, string usuario) => throw new NotImplementedException();
    public Task<AperturaCaja?> ObtenerAperturaActivaParaVentaAsync() => throw new NotImplementedException();
    public Task<MovimientoCaja?> RegistrarMovimientoCuotaAsync(int cuotaId, string creditoNumero, int numeroCuota, decimal monto, string medioPago, string usuario) => throw new NotImplementedException();
    public Task<MovimientoCaja> RegistrarMovimientoDevolucionAsync(int devolucionId, int ventaId, string ventaNumero, string devolucionNumero, decimal monto, string usuario) => throw new NotImplementedException();
    public Task<CierreCaja> CerrarCajaAsync(CerrarCajaViewModel model, string usuario) => throw new NotImplementedException();
    public Task<CierreCaja?> ObtenerCierrePorIdAsync(int id) => throw new NotImplementedException();
    public Task<List<CierreCaja>> ObtenerHistorialCierresAsync(int? cajaId = null, DateTime? fechaDesde = null, DateTime? fechaHasta = null) => throw new NotImplementedException();
    public Task<Dictionary<int, DateTime>> ObtenerUltimosCierresPorCajaAsync() => throw new NotImplementedException();
    public Task<DetallesAperturaViewModel> ObtenerDetallesAperturaAsync(int aperturaId) => throw new NotImplementedException();
    public Task<ReporteCajaViewModel> GenerarReporteCajaAsync(DateTime fechaDesde, DateTime fechaHasta, int? cajaId = null) => throw new NotImplementedException();
    public Task<HistorialCierresViewModel> ObtenerEstadisticasCierresAsync(int? cajaId = null, DateTime? fechaDesde = null, DateTime? fechaHasta = null) => throw new NotImplementedException();
}

file sealed class StubMovimientoStockServiceCancelaCredito : IMovimientoStockService
{
    public Task<List<MovimientoStock>> RegistrarSalidasAsync(
        List<(int productoId, decimal cantidad, string? referencia)> salidas,
        string motivo,
        string? usuarioActual = null,
        IReadOnlyList<MovimientoStockCostoLinea>? costos = null)
        => Task.FromResult(new List<MovimientoStock>());

    public Task<List<MovimientoStock>> RegistrarEntradasAsync(
        List<(int productoId, decimal cantidad, string? referencia)> entradas,
        string motivo,
        string? usuarioActual = null,
        int? ordenCompraId = null,
        IReadOnlyList<MovimientoStockCostoLinea>? costos = null)
        => Task.FromResult(new List<MovimientoStock>());

    public Task<IEnumerable<MovimientoStock>> GetAllAsync() => throw new NotImplementedException();
    public Task<MovimientoStock?> GetByIdAsync(int id) => throw new NotImplementedException();
    public Task<IEnumerable<MovimientoStock>> GetByProductoIdAsync(int productoId) => throw new NotImplementedException();
    public Task<IEnumerable<MovimientoStock>> GetByOrdenCompraIdAsync(int ordenCompraId) => throw new NotImplementedException();
    public Task<IEnumerable<MovimientoStock>> GetByTipoAsync(TipoMovimiento tipo) => throw new NotImplementedException();
    public Task<IEnumerable<MovimientoStock>> GetByFechaRangoAsync(DateTime fechaDesde, DateTime fechaHasta) => throw new NotImplementedException();
    public Task<IEnumerable<MovimientoStock>> SearchAsync(int? productoId = null, TipoMovimiento? tipo = null, DateTime? fechaDesde = null, DateTime? fechaHasta = null, string? orderBy = null, string? orderDirection = "desc") => throw new NotImplementedException();
    public Task<(IEnumerable<MovimientoStock> Items, int Total, decimal TotalEntradas, decimal TotalSalidas, int TotalAjustes)> SearchPaginadoAsync(int? productoId = null, TipoMovimiento? tipo = null, DateTime? fechaDesde = null, DateTime? fechaHasta = null, string? orderBy = null, string? orderDirection = "desc", int pageNumber = 1, int pageSize = 20) => throw new NotImplementedException();
    public Task<MovimientoStock> CreateAsync(MovimientoStock movimiento) => throw new NotImplementedException();
    public Task<MovimientoStock> RegistrarAjusteAsync(int productoId, TipoMovimiento tipo, decimal cantidad, string? referencia, string motivo, string? usuarioActual = null, int? ordenCompraId = null, Guid? requestId = null) => throw new NotImplementedException();
    public Task<bool> HayStockDisponibleAsync(int productoId, decimal cantidad) => throw new NotImplementedException();
    public Task<(bool Valido, string Mensaje)> ValidarCantidadAsync(decimal cantidad) => throw new NotImplementedException();
}

file sealed class StubValidacionVentaCancelaCredito : IValidacionVentaService
{
    public Task<ValidacionVentaResult> ValidarVentaCreditoPersonalAsync(int clienteId, decimal montoVenta, int? creditoId = null)
        => Task.FromResult(new ValidacionVentaResult { NoViable = false });
    public Task<ValidacionVentaResult> ValidarConfirmacionVentaAsync(int ventaId) => Task.FromResult(new ValidacionVentaResult());
    public Task<PrevalidacionResultViewModel> PrevalidarAsync(int clienteId, decimal monto) => throw new NotImplementedException();
}

file sealed class StubCurrentUserCancelaCredito : ICurrentUserService
{
    public string GetUsername() => "testuser";
    public string GetUserId() => "system";
    public bool IsAuthenticated() => true;
    public string? GetEmail() => "test@test.com";
    public bool IsInRole(string role) => false;
    public bool HasPermission(string modulo, string accion) => false;
    public string? GetIpAddress() => "127.0.0.1";
}

// ---------------------------------------------------------------------------

/// <summary>
/// FASE 3C — Cubre el bug de "Credito zombie": al cancelar/rechazar una venta a crédito
/// personal, el Credito asociado debe cancelarse (Estado fuera de EstadosVigentes,
/// SaldoPendiente = 0) para que CreditoDisponibleService libere el cupo. Usa una
/// instancia real de CreditoDisponibleService sobre el mismo DbContext, sin stubs
/// para las assertions de cupo.
/// </summary>
public class VentaServiceCancelarCreditoLiberaCupoTests : IDisposable
{
    private const string TestUser = "testuser";
    private const decimal LimitePuntaje5 = 100_000m;

    private readonly SqliteConnection _connection;
    private readonly AppDbContext _context;
    private readonly VentaService _service;
    private readonly CreditoDisponibleService _disponibleService;
    private readonly AperturaCaja _apertura;

    private static int _counter = 400;

    public VentaServiceCancelarCreditoLiberaCupoTests()
    {
        _connection = new SqliteConnection($"DataSource={Guid.NewGuid():N};Mode=Memory;Cache=Shared");
        _connection.Open();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;

        _context = new AppDbContext(options);
        _context.Database.EnsureCreated();

        _apertura = SeedCajaSinc();

        _disponibleService = new CreditoDisponibleService(_context, NullLogger<CreditoDisponibleService>.Instance);

        var mapper = new MapperConfiguration(
                cfg => cfg.AddProfile<MappingProfile>(),
                NullLoggerFactory.Instance)
            .CreateMapper();

        _service = new VentaService(
            _context,
            mapper,
            NullLogger<VentaService>.Instance,
            new StubAlertaStockServiceCancelaCredito(),
            new StubMovimientoStockServiceCancelaCredito(),
            new FinancialCalculationService(),
            new VentaValidator(),
            new VentaNumberGenerator(_context, NullLogger<VentaNumberGenerator>.Instance),
            new PrecioVigenteResolver(_context),
            new StubCurrentUserCancelaCredito(),
            new StubValidacionVentaCancelaCredito(),
            new StubCajaServiceCancelaCredito(_apertura),
            _disponibleService,
            new StubContratoVentaCreditoService(existeContratoGenerado: true),
            new StubConfiguracionPagoServiceVenta());
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    // -------------------------------------------------------------------------
    // Seed helpers
    // -------------------------------------------------------------------------

    private AperturaCaja SeedCajaSinc()
    {
        var caja = new Caja { Codigo = "C01", Nombre = "Caja Test", IsDeleted = false, RowVersion = new byte[8] };
        _context.Cajas.Add(caja);
        _context.SaveChanges();

        var apertura = new AperturaCaja
        {
            CajaId = caja.Id,
            UsuarioApertura = TestUser,
            MontoInicial = 0m,
            Cerrada = false,
            IsDeleted = false,
            RowVersion = new byte[8]
        };
        _context.AperturasCaja.Add(apertura);
        _context.SaveChanges();
        return apertura;
    }

    private async Task SetLimitePuntaje5Async(decimal monto)
    {
        var preset = await _context.PuntajesCreditoLimite.FirstAsync(p => p.Puntaje == 5);
        preset.LimiteMonto = monto;
        await _context.SaveChangesAsync();
    }

    private async Task<Cliente> SeedClienteAsync(int puntaje = 5)
    {
        var suffix = Interlocked.Increment(ref _counter).ToString();
        var cliente = new Cliente
        {
            Nombre = "Test",
            Apellido = "Cupo",
            TipoDocumento = "DNI",
            NumeroDocumento = suffix,
            PuntajeCliente = puntaje,
            NivelRiesgo = NivelRiesgoCredito.AprobadoTotal,
            IsDeleted = false
        };
        _context.Clientes.Add(cliente);
        await _context.SaveChangesAsync();
        return cliente;
    }

    /// <summary>
    /// Siembra una venta a crédito personal PENDIENTE (no confirmada) con su Credito en
    /// PendienteConfiguracion, tal como lo deja CrearCreditoPendienteParaVentaAsync al crear
    /// la venta real. Sin Detalles: no se ejercitan DevolverStock/DescontarStock.
    /// </summary>
    private async Task<(Venta venta, Credito credito)> SeedVentaCreditoPendienteAsync(decimal total = 1_000m)
    {
        var suffix = Interlocked.Increment(ref _counter).ToString();
        var cliente = await SeedClienteAsync();

        var credito = new Credito
        {
            ClienteId = cliente.Id,
            Numero = $"CRED{suffix}",
            Estado = EstadoCredito.PendienteConfiguracion,
            MontoSolicitado = total,
            MontoAprobado = total,
            SaldoPendiente = total,
            TasaInteres = 0,
            CantidadCuotas = 0,
            FechaSolicitud = DateTime.UtcNow,
            IsDeleted = false
        };
        _context.Creditos.Add(credito);
        await _context.SaveChangesAsync();

        var venta = new Venta
        {
            ClienteId = cliente.Id,
            CreditoId = credito.Id,
            Numero = $"VTA{suffix}",
            Estado = EstadoVenta.PendienteFinanciacion,
            TipoPago = TipoPago.CreditoPersonal,
            Total = total,
            IsDeleted = false
        };
        _context.Ventas.Add(venta);
        await _context.SaveChangesAsync();

        return (venta, credito);
    }

    /// <summary>
    /// Siembra una venta a crédito personal lista para CONFIRMAR (Credito en Configurado),
    /// igual que VentaServiceConfirmarCreditoTests.SeedVentaConfirmable pero sin Detalles.
    /// Total == MontoAprobado ⇒ anticipo = 0 (evita depender de RegistrarMovimientoAnticipoAsync).
    /// </summary>
    private async Task<(Venta venta, Credito credito, Cliente cliente)> SeedVentaCreditoConfigurableAsync(
        decimal total = 1_000m,
        int cantidadCuotas = 3,
        decimal tasaInteres = 3m)
    {
        var suffix = Interlocked.Increment(ref _counter).ToString();
        var cliente = await SeedClienteAsync();

        var credito = new Credito
        {
            ClienteId = cliente.Id,
            Numero = $"CRED{suffix}",
            Estado = EstadoCredito.Configurado,
            TasaInteres = tasaInteres,
            MontoSolicitado = total,
            MontoAprobado = total,
            SaldoPendiente = total,
            CantidadCuotas = cantidadCuotas,
            MontoCuota = 0m,
            TotalAPagar = 0m,
            FechaPrimeraCuota = DateTime.UtcNow.AddMonths(1),
            IsDeleted = false
        };
        _context.Creditos.Add(credito);
        await _context.SaveChangesAsync();

        var venta = new Venta
        {
            ClienteId = cliente.Id,
            CreditoId = credito.Id,
            Numero = $"VTA{suffix}",
            Estado = EstadoVenta.Presupuesto,
            TipoPago = TipoPago.CreditoPersonal,
            Total = total,
            FechaConfiguracionCredito = DateTime.UtcNow,
            IsDeleted = false
        };
        _context.Ventas.Add(venta);
        await _context.SaveChangesAsync();

        return (venta, credito, cliente);
    }

    // -------------------------------------------------------------------------
    // Test 1 — Cancelar venta crédito pendiente libera cupo
    // -------------------------------------------------------------------------

    [Fact]
    public async Task CancelarVentaCreditoPendiente_LiberaCupo()
    {
        await SetLimitePuntaje5Async(LimitePuntaje5);

        var (venta, credito) = await SeedVentaCreditoPendienteAsync(total: 1_000m);

        var disponibleAntes = await _disponibleService.CalcularDisponibleAsync(venta.ClienteId!.Value);
        Assert.Equal(1_000m, disponibleAntes.SaldoVigente);
        Assert.Equal(LimitePuntaje5 - 1_000m, disponibleAntes.Disponible);

        var resultado = await _service.CancelarVentaAsync(venta.Id, "Cancelada por el cliente");

        Assert.True(resultado);

        _context.ChangeTracker.Clear();
        var ventaBd = await _context.Ventas.FirstAsync(v => v.Id == venta.Id);
        Assert.Equal(EstadoVenta.Cancelada, ventaBd.Estado);

        var creditoBd = await _context.Creditos.FirstAsync(c => c.Id == credito.Id);
        Assert.Equal(EstadoCredito.Cancelado, creditoBd.Estado);
        Assert.Equal(0m, creditoBd.SaldoPendiente);

        var saldoVigente = await _disponibleService.CalcularSaldoVigenteAsync(venta.ClienteId!.Value);
        Assert.Equal(0m, saldoVigente);

        var disponibleDespues = await _disponibleService.CalcularDisponibleAsync(venta.ClienteId!.Value);
        Assert.Equal(LimitePuntaje5, disponibleDespues.Disponible);
    }

    // -------------------------------------------------------------------------
    // Test 2 — Rechazar venta crédito pendiente libera cupo
    // -------------------------------------------------------------------------

    [Fact]
    public async Task RechazarVentaCreditoPendiente_LiberaCupo()
    {
        await SetLimitePuntaje5Async(LimitePuntaje5);

        var (venta, credito) = await SeedVentaCreditoPendienteAsync(total: 1_500m);
        venta.EstadoAutorizacion = EstadoAutorizacionVenta.PendienteAutorizacion;
        await _context.SaveChangesAsync();

        var disponibleAntes = await _disponibleService.CalcularDisponibleAsync(venta.ClienteId!.Value);
        Assert.Equal(1_500m, disponibleAntes.SaldoVigente);

        var resultado = await _service.RechazarVentaAsync(venta.Id, "supervisor", "No cumple requisitos");

        Assert.True(resultado);

        _context.ChangeTracker.Clear();
        var ventaBd = await _context.Ventas.FirstAsync(v => v.Id == venta.Id);
        Assert.Equal(EstadoAutorizacionVenta.Rechazada, ventaBd.EstadoAutorizacion);
        Assert.Null(ventaBd.CreditoId);

        var creditoBd = await _context.Creditos.FirstAsync(c => c.Id == credito.Id);
        Assert.Equal(EstadoCredito.Cancelado, creditoBd.Estado);
        Assert.Equal(0m, creditoBd.SaldoPendiente);

        var saldoVigente = await _disponibleService.CalcularSaldoVigenteAsync(venta.ClienteId!.Value);
        Assert.Equal(0m, saldoVigente);

        var disponibleDespues = await _disponibleService.CalcularDisponibleAsync(venta.ClienteId!.Value);
        Assert.Equal(LimitePuntaje5, disponibleDespues.Disponible);
    }

    // -------------------------------------------------------------------------
    // Test 3 — Cancelar venta crédito generada (Credito.Cuotas reales) libera cupo
    // -------------------------------------------------------------------------

    [Fact]
    public async Task ConfirmarVentaCredito_H24_ClienteDadoDeBaja_NoGeneraFinanciacionNueva()
    {
        await SetLimitePuntaje5Async(LimitePuntaje5);
        var (venta, credito, cliente) = await SeedVentaCreditoConfigurableAsync(total: 2_000m, cantidadCuotas: 4);
        cliente.IsDeleted = true;
        await _context.SaveChangesAsync();

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.ConfirmarVentaCreditoAsync(venta.Id));

        Assert.Contains("dado de baja", error.Message);
        _context.ChangeTracker.Clear();
        Assert.Empty(await _context.Cuotas.Where(c => c.CreditoId == credito.Id).ToListAsync());
        Assert.NotEqual(EstadoCredito.Generado, (await _context.Creditos.FirstAsync(c => c.Id == credito.Id)).Estado);
    }

    [Fact]
    public async Task CancelarVentaCreditoGenerada_LiberaCupo()
    {
        await SetLimitePuntaje5Async(LimitePuntaje5);

        var (venta, credito, cliente) = await SeedVentaCreditoConfigurableAsync(total: 2_000m, cantidadCuotas: 4);

        var confirmada = await _service.ConfirmarVentaCreditoAsync(venta.Id);
        Assert.True(confirmada);

        _context.ChangeTracker.Clear();

        // Precondición: el crédito quedó Generado con cuotas reales en Credito.Cuotas
        var creditoGenerado = await _context.Creditos.FirstAsync(c => c.Id == credito.Id);
        Assert.Equal(EstadoCredito.Generado, creditoGenerado.Estado);
        var cuotasReales = await _context.Cuotas.Where(c => c.CreditoId == credito.Id).ToListAsync();
        Assert.Equal(4, cuotasReales.Count);

        var disponibleAntes = await _disponibleService.CalcularDisponibleAsync(cliente.Id);
        Assert.Equal(2_000m, disponibleAntes.SaldoVigente);
        Assert.Equal(LimitePuntaje5 - 2_000m, disponibleAntes.Disponible);

        // Act — cancelar la venta ya confirmada/generada
        var resultado = await _service.CancelarVentaAsync(venta.Id, "Cliente desiste tras confirmar");

        Assert.True(resultado);

        _context.ChangeTracker.Clear();
        var ventaBd = await _context.Ventas.FirstAsync(v => v.Id == venta.Id);
        Assert.Equal(EstadoVenta.Cancelada, ventaBd.Estado);

        var creditoBd = await _context.Creditos.FirstAsync(c => c.Id == credito.Id);
        Assert.Equal(EstadoCredito.Cancelado, creditoBd.Estado);
        Assert.Equal(0m, creditoBd.SaldoPendiente);

        var cuotasBd = await _context.Cuotas.Where(c => c.CreditoId == credito.Id).ToListAsync();
        Assert.All(cuotasBd, c => Assert.Equal(EstadoCuota.Cancelada, c.Estado));

        var saldoVigente = await _disponibleService.CalcularSaldoVigenteAsync(cliente.Id);
        Assert.Equal(0m, saldoVigente);

        var disponibleDespues = await _disponibleService.CalcularDisponibleAsync(cliente.Id);
        Assert.Equal(LimitePuntaje5, disponibleDespues.Disponible);
    }

    // -------------------------------------------------------------------------
    // QA-FIN-P0 — Una venta financiada con pagos aplicados NO se cancela
    // mientras no exista una reversión auditada. El rechazo no escribe nada.
    // -------------------------------------------------------------------------

    private sealed record EstadoFinanciero(
        EstadoVenta VentaEstado,
        string? VentaMotivo,
        EstadoCredito CreditoEstado,
        decimal CreditoSaldo,
        string CuotasEstado,
        int Pagos,
        string PagosEstado,
        int Movimientos,
        string MovimientosFirma);

    private async Task<EstadoFinanciero> CapturarEstadoAsync(int ventaId, int creditoId)
    {
        _context.ChangeTracker.Clear();
        var v = await _context.Ventas.AsNoTracking().FirstAsync(x => x.Id == ventaId);
        var c = await _context.Creditos.AsNoTracking().FirstAsync(x => x.Id == creditoId);
        var cuotas = await _context.Cuotas.AsNoTracking().Where(x => x.CreditoId == creditoId)
            .OrderBy(x => x.Id).ToListAsync();
        var pagos = await _context.Set<PagoCuota>().AsNoTracking().OrderBy(x => x.Id).ToListAsync();
        var movs = await _context.MovimientosCaja.AsNoTracking().OrderBy(x => x.Id).ToListAsync();
        return new EstadoFinanciero(
            v.Estado, v.MotivoCancelacion, c.Estado, c.SaldoPendiente,
            string.Join(",", cuotas.Select(x => $"{x.Id}:{(int)x.Estado}:{x.MontoPagado}")),
            pagos.Count,
            string.Join(",", pagos.Select(x => $"{x.Id}:{(int)x.Estado}")),
            movs.Count,
            string.Join(",", movs.Select(x => $"{x.Id}:{(int)x.Tipo}:{(int)x.Concepto}:{x.Monto}:{x.IsDeleted}")));
    }

    private async Task<(Venta venta, Credito credito, List<Cuota> cuotas)> SeedVentaFinanciadaConfirmadaAsync()
    {
        await SetLimitePuntaje5Async(LimitePuntaje5);
        var (venta, credito, _) = await SeedVentaCreditoConfigurableAsync(total: 2_000m, cantidadCuotas: 4);
        Assert.True(await _service.ConfirmarVentaCreditoAsync(venta.Id));
        _context.ChangeTracker.Clear();
        var cuotas = await _context.Cuotas.Where(c => c.CreditoId == credito.Id).OrderBy(c => c.NumeroCuota).ToListAsync();
        Assert.Equal(4, cuotas.Count);
        return (venta, credito, cuotas);
    }

    [Fact]
    public async Task CancelarVenta_ConCuotaPagadaEnLedger_RechazaSinModificarNada()
    {
        var (venta, credito, cuotas) = await SeedVentaFinanciadaConfirmadaAsync();
        var cuota = cuotas[0];
        var mov = new MovimientoCaja
        {
            AperturaCajaId = _apertura.Id, Tipo = TipoMovimientoCaja.Ingreso,
            Concepto = ConceptoMovimientoCaja.CobroCuota, Monto = cuota.MontoTotal,
            Descripcion = "Cobro cuota", ReferenciaId = cuota.Id, Usuario = TestUser
        };
        _context.MovimientosCaja.Add(mov);
        await _context.SaveChangesAsync();
        cuota.Estado = EstadoCuota.Pagada;
        cuota.MontoPagado = cuota.MontoTotal;
        _context.Set<PagoCuota>().Add(new PagoCuota
        {
            CuotaId = cuota.Id, FechaPagoComercial = DateOnly.FromDateTime(DateTime.UtcNow),
            ImporteTotal = cuota.MontoTotal, ImporteAplicadoCuota = cuota.MontoTotal,
            MovimientoCajaId = mov.Id, Origen = OrigenPagoCuota.RegistradoPorSistema,
            Estado = EstadoPagoCuota.Aplicado
        });
        await _context.SaveChangesAsync();

        var antes = await CapturarEstadoAsync(venta.Id, credito.Id);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.CancelarVentaAsync(venta.Id, "Intento con cuota pagada"));
        Assert.Contains("pagos", ex.Message, StringComparison.OrdinalIgnoreCase);

        var despues = await CapturarEstadoAsync(venta.Id, credito.Id);
        Assert.Equal(antes, despues);
        Assert.Equal(EstadoVenta.Confirmada, despues.VentaEstado);
        Assert.Null(despues.VentaMotivo);
    }

    [Fact]
    public async Task CancelarVenta_ConCuotaPagadaSinLedger_LegacyMontoPagado_Rechaza()
    {
        var (venta, credito, cuotas) = await SeedVentaFinanciadaConfirmadaAsync();
        cuotas[1].Estado = EstadoCuota.Parcial;
        cuotas[1].MontoPagado = 10m;
        await _context.SaveChangesAsync();

        var antes = await CapturarEstadoAsync(venta.Id, credito.Id);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.CancelarVentaAsync(venta.Id, "Legacy sin ledger"));

        Assert.Equal(antes, await CapturarEstadoAsync(venta.Id, credito.Id));
    }

    [Fact]
    public async Task CancelarVenta_ConCobroCuotaEnCajaSinLedger_Rechaza()
    {
        var (venta, credito, cuotas) = await SeedVentaFinanciadaConfirmadaAsync();
        _context.MovimientosCaja.Add(new MovimientoCaja
        {
            AperturaCajaId = _apertura.Id, Tipo = TipoMovimientoCaja.Ingreso,
            Concepto = ConceptoMovimientoCaja.CobroCuota, Monto = 100m,
            Descripcion = "Cobro cuota huérfano", ReferenciaId = cuotas[2].Id, Usuario = TestUser
        });
        await _context.SaveChangesAsync();

        var antes = await CapturarEstadoAsync(venta.Id, credito.Id);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.CancelarVentaAsync(venta.Id, "Cobro en caja sin ledger"));

        Assert.Equal(antes, await CapturarEstadoAsync(venta.Id, credito.Id));
    }

    [Fact]
    public async Task CancelarVenta_PagoAnuladoEnLedger_NoBloquea()
    {
        var (venta, credito, cuotas) = await SeedVentaFinanciadaConfirmadaAsync();
        _context.Set<PagoCuota>().Add(new PagoCuota
        {
            CuotaId = cuotas[0].Id, FechaPagoComercial = DateOnly.FromDateTime(DateTime.UtcNow),
            ImporteTotal = 50m, Origen = OrigenPagoCuota.RegistradoPorSistema,
            Estado = EstadoPagoCuota.Anulado
        });
        await _context.SaveChangesAsync();

        Assert.True(await _service.CancelarVentaAsync(venta.Id, "Pago ya anulado"));
        Assert.Equal(EstadoVenta.Cancelada, (await CapturarEstadoAsync(venta.Id, credito.Id)).VentaEstado);
    }

    [Fact]
    public async Task CancelarVenta_DosSolicitudesSecuenciales_LaSegundaSeRechazaSinEfectos()
    {
        var (venta, credito, _) = await SeedVentaFinanciadaConfirmadaAsync();

        Assert.True(await _service.CancelarVentaAsync(venta.Id, "Primera"));
        var tras1 = await CapturarEstadoAsync(venta.Id, credito.Id);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.CancelarVentaAsync(venta.Id, "Segunda"));

        var tras2 = await CapturarEstadoAsync(venta.Id, credito.Id);
        Assert.Equal(tras1, tras2);
        Assert.Equal("Primera", tras2.VentaMotivo);
    }
}

file sealed class StubAlertaStockServiceCancelaCredito : IAlertaStockService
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

/// <summary>
/// H2-C2 / CRE-UX-01 - Vencimiento de las ventas a crédito sin confirmar: libera el cupo con la misma cancelación de venta (o la
/// misma liberación del crédito que ya no usa ninguna venta) y solo alcanza lo que no tiene ninguna operación real. Las semillas
/// imitan el camino real: la venta queda con la caja de la apertura en la que se preparó (lo que la guardia vieja excluía).
/// </summary>
public class BorradorCreditoVencimientoTests : IDisposable
{
    private const decimal LimitePuntaje5 = 100_000m;
    private static readonly DateTime Ahora = new(2026, 10, 28, 12, 0, 0, DateTimeKind.Utc);

    private readonly SqliteConnection _connection;
    private readonly AppDbContext _context;
    private readonly VentaService _ventaService;
    private readonly BorradorCreditoVencimientoService _service;
    private readonly CreditoDisponibleService _disponible;
    private readonly AperturaCaja _apertura;

    private static int _counter = 900;

    public BorradorCreditoVencimientoTests()
    {
        _connection = new SqliteConnection($"DataSource={Guid.NewGuid():N};Mode=Memory;Cache=Shared");
        _connection.Open();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options;
        _context = new AppDbContext(options);
        _context.Database.EnsureCreated();

        var caja = new Caja { Codigo = "C09", Nombre = "Caja Test", IsDeleted = false, RowVersion = new byte[8] };
        _context.Cajas.Add(caja);
        _context.SaveChanges();
        _apertura = new AperturaCaja { CajaId = caja.Id, UsuarioApertura = "u", MontoInicial = 0m, Cerrada = false, RowVersion = new byte[8] };
        _context.AperturasCaja.Add(_apertura);
        _context.SaveChanges();

        var preset = _context.PuntajesCreditoLimite.First(p => p.Puntaje == 5);
        preset.LimiteMonto = LimitePuntaje5;
        _context.SaveChanges();

        // Auditoría real: sus eventos se guardan con la misma transacción que el vencimiento (si uno falla, no queda el otro).
        var auditoria = new SeguridadAuditoriaService(
            _context, new StubCurrentUserCancelaCredito(), NullLogger<SeguridadAuditoriaService>.Instance);
        // «Anular» no consulta el entorno ni la cotización: solo exige que no queden lectores de deuda en dólares pendientes.
        var compuerta = new TheBuryProject.Services.Moneda.CompuertaCreditosDolarizados(null!, null!, _context);

        _disponible = new CreditoDisponibleService(_context, NullLogger<CreditoDisponibleService>.Instance);
        var mapper = new MapperConfiguration(cfg => cfg.AddProfile<MappingProfile>(), NullLoggerFactory.Instance).CreateMapper();
        _ventaService = new VentaService(
            _context, mapper, NullLogger<VentaService>.Instance,
            new StubAlertaStockServiceCancelaCredito(), new StubMovimientoStockServiceCancelaCredito(),
            new FinancialCalculationService(), new VentaValidator(),
            new VentaNumberGenerator(_context, NullLogger<VentaNumberGenerator>.Instance),
            new PrecioVigenteResolver(_context), new StubCurrentUserCancelaCredito(),
            new StubValidacionVentaCancelaCredito(), new StubCajaServiceCancelaCredito(_apertura),
            _disponible, new StubContratoVentaCreditoService(existeContratoGenerado: true),
            new StubConfiguracionPagoServiceVenta(),
            auditoria: auditoria, compuertaDolares: compuerta);
        _service = new BorradorCreditoVencimientoService(
            _context, _ventaService, NullLogger<BorradorCreditoVencimientoService>.Instance, auditoria);
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    private async Task<Cliente> SeedClienteAsync()
    {
        var suffix = Interlocked.Increment(ref _counter).ToString();
        var cliente = new Cliente
        {
            Nombre = "Test", Apellido = "Borrador", TipoDocumento = "DNI", NumeroDocumento = suffix,
            PuntajeCliente = 5, NivelRiesgo = NivelRiesgoCredito.AprobadoTotal, IsDeleted = false
        };
        _context.Clientes.Add(cliente);
        await _context.SaveChangesAsync();
        return cliente;
    }

    private async Task<Credito> SeedCreditoAsync(int clienteId, DateTime actividadUtc, decimal total, EstadoCredito estado, bool enDolares)
    {
        var suffix = Interlocked.Increment(ref _counter).ToString();
        // Un crédito en dólares solo se guarda con la operación autorizada (CreditosDolaresSaveGuard).
        _context.OperacionAutorizada = enDolares ? TheBuryProject.Services.Moneda.OperacionCreditoDolares.Otorgar : default;
        var credito = new Credito
        {
            ClienteId = clienteId, Numero = $"CRED{suffix}", Estado = estado,
            MontoSolicitado = total, MontoAprobado = total, SaldoPendiente = total,
            TasaInteres = 0, CantidadCuotas = 0, FechaSolicitud = actividadUtc, IsDeleted = false,
            Modalidad = enDolares ? ModalidadCredito.Dolares : ModalidadCredito.PesosFijos,
            MontoFinanciadoUsd = enDolares ? 100m : null, TipoCambioOrigen = enDolares ? 1_500m : null, SaldoPendienteUsd = enDolares ? 100m : null
        };
        _context.Creditos.Add(credito);
        await _context.SaveChangesAsync();
        _context.OperacionAutorizada = default;

        // SaveChanges sella CreatedAt/UpdatedAt con la hora actual: se fija la última actividad con ExecuteUpdate.
        await _context.Creditos.ConCreditosEnDolares().Where(c => c.Id == credito.Id).ExecuteUpdateAsync(s => s
            .SetProperty(c => c.CreatedAt, actividadUtc).SetProperty(c => c.UpdatedAt, (DateTime?)null));
        return credito;
    }

    private async Task<Venta> SeedVentaAsync(
        int clienteId, int? creditoId, DateTime actividadUtc, decimal total, EstadoVenta estado, TipoPago tipoPago, bool eliminada = false)
    {
        var suffix = Interlocked.Increment(ref _counter).ToString();
        var venta = new Venta
        {
            ClienteId = clienteId, CreditoId = creditoId, Numero = $"VTA{suffix}",
            Estado = estado, TipoPago = tipoPago, Total = total, IsDeleted = eliminada,
            // Como CreateAsync: la venta se prepara en una caja abierta.
            AperturaCajaId = _apertura.Id,
            CreatedAt = actividadUtc,
            FechaConfiguracionCredito = estado == EstadoVenta.Presupuesto && tipoPago == TipoPago.CreditoPersonal ? actividadUtc : null
        };
        _context.Ventas.Add(venta);
        await _context.SaveChangesAsync();
        await _context.Ventas.Where(v => v.Id == venta.Id).ExecuteUpdateAsync(s => s
            .SetProperty(v => v.CreatedAt, actividadUtc).SetProperty(v => v.UpdatedAt, (DateTime?)null));
        return venta;
    }

    private async Task<(Venta venta, Credito credito)> SeedBorradorAsync(
        DateTime actividadUtc,
        decimal total = 1_000m,
        EstadoVenta estadoVenta = EstadoVenta.PendienteFinanciacion,
        EstadoCredito estadoCredito = EstadoCredito.PendienteConfiguracion,
        TipoPago tipoPago = TipoPago.CreditoPersonal,
        bool enDolares = false,
        bool ventaEliminada = false)
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id, actividadUtc, total, estadoCredito, enDolares);
        var venta = await SeedVentaAsync(cliente.Id, credito.Id, actividadUtc, total, estadoVenta, tipoPago, ventaEliminada);
        _context.ChangeTracker.Clear();
        return (venta, credito);
    }

    private async Task SetPlazoAsync(int? dias)
    {
        _context.ConfiguracionesCredito.RemoveRange(_context.ConfiguracionesCredito);
        _context.ConfiguracionesCredito.Add(new ConfiguracionCredito { DiasVencimientoBorradorCredito = dias });
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();
    }

    private Task<Credito> CreditoAsync(int id) =>
        _context.Creditos.ConCreditosEnDolares().AsNoTracking().FirstAsync(x => x.Id == id);

    private Task<Venta> VentaAsync(int id) => _context.Ventas.AsNoTracking().FirstAsync(x => x.Id == id);

    private Task<List<SeguridadEventoAuditoria>> EventosAsync(string accion) =>
        _context.SeguridadEventosAuditoria.AsNoTracking().Where(e => e.Accion == accion).ToListAsync();

    private async Task AssertSinCambiosAsync(Venta venta, Credito credito, EstadoVenta estadoVenta, EstadoCredito estadoCredito)
    {
        _context.ChangeTracker.Clear();
        var v = await VentaAsync(venta.Id);
        var c = await CreditoAsync(credito.Id);
        Assert.Equal(estadoVenta, v.Estado);
        Assert.Equal(venta.CreditoId, v.CreditoId);
        Assert.Equal(estadoCredito, c.Estado);
        Assert.Equal(credito.SaldoPendiente, c.SaldoPendiente);
    }

    private async Task<EvaluacionVencimientoCredito> FilaAsync(int creditoId) =>
        Assert.Single((await _service.SimularAsync(Ahora)).Filas, f => f.CreditoId == creditoId);

    // Lo que la simulación no puede cambiar: ventas, créditos, cuotas, caja y auditoría.
    private async Task<string> HuellaAsync()
    {
        var ventas = await _context.Ventas.AsNoTracking().OrderBy(v => v.Id)
            .Select(v => $"{v.Id}:{v.Estado}:{v.CreditoId}:{v.UpdatedAt:O}:{v.MotivoCancelacion}:{v.EstadoAutorizacion}").ToListAsync();
        var creditos = await _context.Creditos.ConEliminadosYCreditosEnDolares().AsNoTracking().OrderBy(c => c.Id)
            .Select(c => $"{c.Id}:{c.Estado}:{c.SaldoPendiente}:{c.SaldoPendienteUsd}:{c.UpdatedAt:O}:{c.Observaciones}").ToListAsync();
        var auditoria = await _context.SeguridadEventosAuditoria.CountAsync();
        var caja = await _context.MovimientosCaja.IgnoreQueryFilters().CountAsync();
        return string.Join("|", ventas) + "#" + string.Join("|", creditos) + $"#{auditoria}#{caja}";
    }

    // ------------------------------------------------------------ la venta a crédito sin confirmar vence

    [Fact]
    public async Task BorradorVencido_SeCancelaYLiberaCupo()
    {
        var (venta, credito) = await SeedBorradorAsync(Ahora.AddDays(-8), total: 4_000m);
        Assert.NotNull(venta.AperturaCajaId);   // como queda toda venta real: la guardia vieja la excluía
        Assert.Equal(4_000m, (await _disponible.CalcularDisponibleAsync(venta.ClienteId!.Value)).SaldoVigente);

        var resultado = await _service.VencerBorradoresAsync(Ahora);

        Assert.True(resultado.Habilitado);
        Assert.Equal(7, resultado.PlazoDias);
        Assert.Equal(new[] { venta.Id }, resultado.VentasVencidasIds);
        Assert.Equal(new[] { credito.Id }, resultado.CreditosLiberadosIds);
        _context.ChangeTracker.Clear();
        var v = await VentaAsync(venta.Id);
        var c = await CreditoAsync(credito.Id);
        Assert.Equal(EstadoVenta.Cancelada, v.Estado);
        Assert.NotNull(v.FechaCancelacion);
        Assert.Equal(VencimientoSinActividadTexto.MotivoVenta(7), v.MotivoCancelacion);
        Assert.StartsWith("Venció sin actividad (7 días)", v.MotivoCancelacion);
        Assert.Null(v.CreditoId);
        Assert.Equal(EstadoCredito.Cancelado, c.Estado);
        Assert.Equal(0m, c.SaldoPendiente);
        Assert.Contains($"Venció sin actividad (7 días): venció la venta {venta.Numero}", c.Observaciones);
        var despues = await _disponible.CalcularDisponibleAsync(venta.ClienteId!.Value);
        Assert.Equal(0m, despues.SaldoVigente);
        Assert.Equal(LimitePuntaje5, despues.Disponible);
    }

    [Fact]
    public async Task BorradorVencido_DejaSusEventosDeAuditoria_ConPlazoYUltimaActividad()
    {
        var (venta, credito) = await SeedBorradorAsync(Ahora.AddDays(-8), total: 4_000m);

        await _service.VencerBorradoresAsync(Ahora);

        var vencimiento = Assert.Single(await EventosAsync("VencimientoSinActividad"));
        Assert.Equal($"Venta:{venta.Id}", vencimiento.Entidad);
        Assert.Contains("Caso=BorradorSinPlan", vencimiento.Detalle);
        Assert.Contains($"Credito={credito.Id}", vencimiento.Detalle);
        Assert.Contains("Plazo=7 días", vencimiento.Detalle);
        Assert.Contains("UltimaActividad=2026-10-20T12:00:00", vencimiento.Detalle);
        Assert.Contains("DiasSinActividad=8", vencimiento.Detalle);
        Assert.Contains("CupoLiberado=4000.00", vencimiento.Detalle);
        Assert.Single(await EventosAsync("CancelarVenta"));
        var corrida = Assert.Single(await EventosAsync("VencimientoSinActividadCorrida"));
        Assert.Contains("Plazo=7 días; ParaVencer=1; Vencidos=1; VentasCanceladas=1; Omitidos=0; ConError=0", corrida.Detalle);
    }

    [Fact]
    public async Task PlanElegidoSinContrato_Vence()
    {
        var (venta, credito) = await SeedBorradorAsync(
            Ahora.AddDays(-9), estadoVenta: EstadoVenta.Presupuesto, estadoCredito: EstadoCredito.Configurado);
        Assert.Equal(CasoVencimientoCredito.PlanSinContrato, (await FilaAsync(credito.Id)).Caso);

        var resultado = await _service.VencerBorradoresAsync(Ahora);

        Assert.Equal(new[] { venta.Id }, resultado.VentasVencidasIds);
        _context.ChangeTracker.Clear();
        Assert.Equal(EstadoVenta.Cancelada, (await VentaAsync(venta.Id)).Estado);
        Assert.Equal((EstadoCredito.Cancelado, 0m), ((await CreditoAsync(credito.Id)).Estado, (await CreditoAsync(credito.Id)).SaldoPendiente));
        Assert.Contains("Caso=PlanSinContrato", Assert.Single(await EventosAsync("VencimientoSinActividad")).Detalle);
    }

    [Fact]
    public async Task CreditoEnDolares_SinConfirmar_VenceConLaMismaCompuertaQueLaBajaManual()
    {
        var (venta, credito) = await SeedBorradorAsync(
            Ahora.AddDays(-9), estadoVenta: EstadoVenta.Presupuesto, estadoCredito: EstadoCredito.Configurado, enDolares: true);
        var fila = await FilaAsync(credito.Id);
        Assert.True(fila.EnDolares);
        Assert.Equal((0m, (decimal?)100m), (fila.CupoPesos, fila.CupoDolares));

        var resultado = await _service.VencerBorradoresAsync(Ahora);

        Assert.Equal(new[] { venta.Id }, resultado.VentasVencidasIds);
        _context.ChangeTracker.Clear();
        var c = await CreditoAsync(credito.Id);
        Assert.Equal((EstadoCredito.Cancelado, (decimal?)0m), (c.Estado, c.SaldoPendienteUsd));
        Assert.Equal(EstadoVenta.Cancelada, (await VentaAsync(venta.Id)).Estado);
        Assert.Contains("CupoLiberado=US$ 100.00", Assert.Single(await EventosAsync("VencimientoSinActividad")).Detalle);
    }

    [Fact]
    public async Task LimiteExactoDelPlazo_VenceUnSegundoAntesNo()
    {
        var (exacto, creditoExacto) = await SeedBorradorAsync(Ahora.AddDays(-7));
        var (casi, creditoCasi) = await SeedBorradorAsync(Ahora.AddDays(-7).AddSeconds(1));

        var resultado = await _service.VencerBorradoresAsync(Ahora);

        Assert.Equal(new[] { exacto.Id }, resultado.VentasVencidasIds);
        await AssertSinCambiosAsync(casi, creditoCasi, EstadoVenta.PendienteFinanciacion, EstadoCredito.PendienteConfiguracion);
        _context.ChangeTracker.Clear();
        Assert.Equal(EstadoVenta.Cancelada, (await VentaAsync(exacto.Id)).Estado);
        Assert.Equal(EstadoCredito.Cancelado, (await CreditoAsync(creditoExacto.Id)).Estado);
    }

    [Fact]
    public async Task Idempotente_SegundaCorridaNoHaceNada()
    {
        var (venta, credito) = await SeedBorradorAsync(Ahora.AddDays(-10));

        var primera = await _service.VencerBorradoresAsync(Ahora);
        _context.ChangeTracker.Clear();
        var tras1 = await CreditoAsync(credito.Id);
        var ventaTras1 = await VentaAsync(venta.Id);
        var segunda = await _service.VencerBorradoresAsync(Ahora);
        _context.ChangeTracker.Clear();
        var tras2 = await CreditoAsync(credito.Id);
        var ventaTras2 = await VentaAsync(venta.Id);

        Assert.Single(primera.VentasVencidasIds);
        Assert.Empty(segunda.VentasVencidasIds);
        Assert.Equal(0, segunda.Evaluados);
        Assert.Equal(tras1.Observaciones, tras2.Observaciones);
        Assert.Equal(ventaTras1.FechaCancelacion, ventaTras2.FechaCancelacion);
        Assert.Equal(ventaTras1.MotivoCancelacion, ventaTras2.MotivoCancelacion);
        Assert.Single(await EventosAsync("VencimientoSinActividadCorrida"));   // la corrida sin nada que vencer no deja evento
    }

    [Fact]
    public async Task SegundaInstanciaConCandidatoViejo_NoCancelaDosVeces()
    {
        // Simula dos instancias: la segunda eligió al candidato antes de que la primera lo venciera.
        var (venta, credito) = await SeedBorradorAsync(Ahora.AddDays(-10));

        var primera = await _ventaService.VencerCreditoSinActividadAsync(credito.Id, Ahora, 7);
        _context.ChangeTracker.Clear();
        var tras1 = await VentaAsync(venta.Id);
        var segunda = await _ventaService.VencerCreditoSinActividadAsync(credito.Id, Ahora, 7);

        Assert.True(primera.Vencido);
        Assert.False(segunda.Vencido);
        Assert.Equal("el crédito ya no reserva cupo sin confirmar", segunda.MotivoOmision);
        _context.ChangeTracker.Clear();
        var tras2 = await VentaAsync(venta.Id);
        Assert.Equal((tras1.MotivoCancelacion, tras1.FechaCancelacion), (tras2.MotivoCancelacion, tras2.FechaCancelacion));
        Assert.Single(await EventosAsync("VencimientoSinActividad"));
    }

    [Fact]
    public async Task ConMovimientoRecienteAlMomentoDeVencer_SeOmiteConMotivoYNoTocaNada()
    {
        // La corrida eligió el crédito, pero antes de vencerlo alguien editó la venta: se omite con motivo, sin efectos.
        var (venta, credito) = await SeedBorradorAsync(Ahora.AddDays(-10));
        await _context.Ventas.Where(v => v.Id == venta.Id).ExecuteUpdateAsync(s => s.SetProperty(v => v.UpdatedAt, Ahora.AddDays(-1)));

        var resultado = await _ventaService.VencerCreditoSinActividadAsync(credito.Id, Ahora, 7);

        Assert.False(resultado.Vencido);
        Assert.Contains("tuvo movimiento hace 1 día", resultado.MotivoOmision);
        await AssertSinCambiosAsync(venta, credito, EstadoVenta.PendienteFinanciacion, EstadoCredito.PendienteConfiguracion);
        Assert.Empty(await EventosAsync("VencimientoSinActividad"));
    }

    // ------------------------------------------------------------ créditos que ya no usa ninguna venta

    [Fact]
    public async Task CreditoDeUnaVentaCancelada_SeLibera_YLaVentaQuedaComoEstaba()
    {
        // Como quedaban antes de #431: la venta se canceló y su crédito siguió vigente, ocupando cupo.
        var (venta, credito) = await SeedBorradorAsync(Ahora.AddDays(-20), estadoVenta: EstadoVenta.Cancelada);

        var resultado = await _service.VencerBorradoresAsync(Ahora);

        Assert.Equal(new[] { credito.Id }, resultado.CreditosLiberadosIds);
        Assert.Empty(resultado.VentasVencidasIds);   // la venta ya estaba cancelada
        _context.ChangeTracker.Clear();
        var c = await CreditoAsync(credito.Id);
        Assert.Equal((EstadoCredito.Cancelado, 0m), (c.Estado, c.SaldoPendiente));
        Assert.Contains($"la venta {venta.Numero} ya estaba cancelada", c.Observaciones);
        var v = await VentaAsync(venta.Id);
        Assert.Equal((EstadoVenta.Cancelada, (int?)null), (v.Estado, v.CreditoId));
        Assert.Contains("Resultado=liberado", Assert.Single(await EventosAsync("LiberarCredito")).Detalle);
        Assert.Contains("Caso=VentaCancelada", Assert.Single(await EventosAsync("VencimientoSinActividad")).Detalle);
        Assert.Equal(0m, (await _disponible.CalcularDisponibleAsync(venta.ClienteId!.Value)).SaldoVigente);
    }

    [Fact]
    public async Task CreditoDeUnaVentaConOtraFormaDePago_SeLibera_YCierraSuAutorizacionPendiente()
    {
        var (venta, credito) = await SeedBorradorAsync(
            Ahora.AddDays(-20), estadoVenta: EstadoVenta.Cotizacion, tipoPago: TipoPago.Efectivo);
        await _context.Ventas.Where(v => v.Id == venta.Id).ExecuteUpdateAsync(s => s
            .SetProperty(v => v.RequiereAutorizacion, true)
            .SetProperty(v => v.EstadoAutorizacion, EstadoAutorizacionVenta.PendienteAutorizacion)
            .SetProperty(v => v.FechaSolicitudAutorizacion, Ahora.AddDays(-20)));
        var fila = await FilaAsync(credito.Id);
        Assert.Equal((CasoVencimientoCredito.VentaConOtroMedio, true), (fila.Caso, fila.CierraAutorizacion));

        await _service.VencerBorradoresAsync(Ahora);

        _context.ChangeTracker.Clear();
        var v = await VentaAsync(venta.Id);
        Assert.Equal((EstadoVenta.Cotizacion, TipoPago.Efectivo, (int?)null, EstadoAutorizacionVenta.NoRequiere),
            (v.Estado, v.TipoPago, v.CreditoId, v.EstadoAutorizacion));
        Assert.Equal(EstadoCredito.Cancelado, (await CreditoAsync(credito.Id)).Estado);
        Assert.Single(await EventosAsync("CerrarAutorizacionPendiente"));
        Assert.Contains("AutorizacionCerrada=si", Assert.Single(await EventosAsync("VencimientoSinActividad")).Detalle);
    }

    [Fact]
    public async Task CreditoDeUnaVentaQuePasoAOtroMedioSinCambiarDePaso_LaVentaVuelveASerComun()
    {
        // Como quedaban antes de #431: la venta pasó a efectivo y siguió en «Falta el plan de crédito» con el crédito enganchado.
        var (venta, credito) = await SeedBorradorAsync(
            Ahora.AddDays(-20), estadoVenta: EstadoVenta.PendienteFinanciacion, tipoPago: TipoPago.Efectivo);
        Assert.Equal(CasoVencimientoCredito.VentaConOtroMedio, (await FilaAsync(credito.Id)).Caso);

        var resultado = await _service.VencerBorradoresAsync(Ahora);

        Assert.Equal(new[] { credito.Id }, resultado.CreditosLiberadosIds);
        _context.ChangeTracker.Clear();
        var v = await VentaAsync(venta.Id);
        // Sin el crédito queda como una venta común: se puede confirmar, editar o eliminar.
        Assert.Equal((EstadoVenta.Cotizacion, TipoPago.Efectivo, (int?)null, (DateTime?)null),
            (v.Estado, v.TipoPago, v.CreditoId, v.FechaConfiguracionCredito));
        Assert.Equal(EstadoCredito.Cancelado, (await CreditoAsync(credito.Id)).Estado);
    }

    [Fact]
    public async Task CreditoDeUnaVentaEliminada_SeLiberaSoloElCredito()
    {
        var (venta, credito) = await SeedBorradorAsync(
            Ahora.AddDays(-20), estadoVenta: EstadoVenta.Presupuesto, estadoCredito: EstadoCredito.Configurado, ventaEliminada: true);

        var resultado = await _service.VencerBorradoresAsync(Ahora);

        Assert.Equal(new[] { credito.Id }, resultado.CreditosLiberadosIds);
        _context.ChangeTracker.Clear();
        var c = await CreditoAsync(credito.Id);
        Assert.Equal((EstadoCredito.Cancelado, 0m), (c.Estado, c.SaldoPendiente));
        Assert.Contains($"la venta {venta.Numero} se había eliminado", c.Observaciones);
        var v = await VentaAsync(venta.Id);
        Assert.Equal((true, EstadoVenta.Presupuesto, (int?)credito.Id), (v.IsDeleted, v.Estado, v.CreditoId));   // la venta borrada no se toca
        var liberar = Assert.Single(await EventosAsync("LiberarCredito"));
        Assert.Equal($"Credito:{credito.Id}", liberar.Entidad);
        Assert.Contains($"VentaEliminada={venta.Id}", liberar.Detalle);
        Assert.Equal($"Credito:{credito.Id}", Assert.Single(await EventosAsync("VencimientoSinActividad")).Entidad);
    }

    [Fact]
    public async Task CreditoQueNuncaTuvoVenta_NoSeToca_SeRevisaAMano()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id, Ahora.AddDays(-60), 2_000m, EstadoCredito.PendienteConfiguracion, enDolares: false);
        _context.ChangeTracker.Clear();

        var fila = await FilaAsync(credito.Id);
        var resultado = await _service.VencerBorradoresAsync(Ahora);

        Assert.Equal((ResultadoVencimientoCredito.RevisarAMano, "SIN_VENTA"), (fila.Resultado, fila.Codigo));
        Assert.Empty(resultado.CreditosLiberadosIds);
        _context.ChangeTracker.Clear();
        Assert.Equal((EstadoCredito.PendienteConfiguracion, 2_000m), ((await CreditoAsync(credito.Id)).Estado, (await CreditoAsync(credito.Id)).SaldoPendiente));
    }

    // ------------------------------------------------------------ lo que no vence

    [Fact]
    public async Task BorradorReciente_NoSeToca()
    {
        var (venta, credito) = await SeedBorradorAsync(Ahora.AddDays(-2));

        var resultado = await _service.VencerBorradoresAsync(Ahora);

        Assert.Empty(resultado.VentasVencidasIds);
        Assert.Equal((ResultadoVencimientoCredito.NoVence, "RECIENTE"), ((await FilaAsync(credito.Id)).Resultado, (await FilaAsync(credito.Id)).Codigo));
        await AssertSinCambiosAsync(venta, credito, EstadoVenta.PendienteFinanciacion, EstadoCredito.PendienteConfiguracion);
    }

    [Theory]
    [InlineData(EstadoVenta.Confirmada, EstadoCredito.Generado)]
    [InlineData(EstadoVenta.Facturada, EstadoCredito.Generado)]
    [InlineData(EstadoVenta.Entregada, EstadoCredito.Activo)]
    public async Task VentasConfirmadas_NuncaSeTocan(EstadoVenta estadoVenta, EstadoCredito estadoCredito)
    {
        var (venta, credito) = await SeedBorradorAsync(Ahora.AddDays(-90), estadoVenta: estadoVenta, estadoCredito: estadoCredito);

        var resultado = await _service.VencerBorradoresAsync(Ahora);

        Assert.Empty(resultado.VentasVencidasIds);
        await AssertSinCambiosAsync(venta, credito, estadoVenta, estadoCredito);
    }

    [Fact]
    public async Task VentaConfirmadaConElCreditoSinConfirmar_NoVence()
    {
        // Dato inconsistente: la venta ya se confirmó pero el crédito figura sin confirmar. Nunca se cancela solo.
        var (venta, credito) = await SeedBorradorAsync(
            Ahora.AddDays(-90), estadoVenta: EstadoVenta.Confirmada, estadoCredito: EstadoCredito.Configurado);

        var resultado = await _service.VencerBorradoresAsync(Ahora);

        Assert.Equal((ResultadoVencimientoCredito.NoVence, "CONFIRMADA"), ((await FilaAsync(credito.Id)).Resultado, (await FilaAsync(credito.Id)).Codigo));
        Assert.Empty(resultado.CreditosLiberadosIds);
        await AssertSinCambiosAsync(venta, credito, EstadoVenta.Confirmada, EstadoCredito.Configurado);
    }

    [Fact]
    public async Task BorradorConCuotasGeneradas_NoSeToca()
    {
        var (venta, credito) = await SeedBorradorAsync(Ahora.AddDays(-30));
        _context.Cuotas.Add(new Cuota
        {
            CreditoId = credito.Id, NumeroCuota = 1, MontoCapital = 100m, MontoInteres = 0m, MontoTotal = 100m,
            FechaVencimiento = Ahora.AddDays(30), Estado = EstadoCuota.Pendiente
        });
        await _context.SaveChangesAsync();

        var resultado = await _service.VencerBorradoresAsync(Ahora);

        Assert.Empty(resultado.VentasVencidasIds);
        Assert.Equal("CUOTAS", (await FilaAsync(credito.Id)).Codigo);
        await AssertSinCambiosAsync(venta, credito, EstadoVenta.PendienteFinanciacion, EstadoCredito.PendienteConfiguracion);
    }

    [Theory]
    [InlineData(true, ConceptoMovimientoCaja.AnticipoCredito, "ANTICIPO")]
    [InlineData(false, ConceptoMovimientoCaja.AnticipoCredito, "ANTICIPO")]
    [InlineData(false, ConceptoMovimientoCaja.CobroCuota, "CAJA")]
    public async Task BorradorConMovimientoDeCaja_NoSeToca(bool porCredito, ConceptoMovimientoCaja concepto, string codigo)
    {
        var (venta, credito) = await SeedBorradorAsync(Ahora.AddDays(-30));
        _context.MovimientosCaja.Add(new MovimientoCaja
        {
            AperturaCajaId = _apertura.Id, FechaMovimiento = Ahora.AddDays(-29), Tipo = TipoMovimientoCaja.Ingreso,
            Concepto = concepto, Monto = 100m, Descripcion = "Cobro",
            Usuario = "u",
            ReferenciaId = porCredito ? credito.Id : null,
            VentaId = porCredito ? null : venta.Id
        });
        await _context.SaveChangesAsync();

        var resultado = await _service.VencerBorradoresAsync(Ahora);

        Assert.Empty(resultado.VentasVencidasIds);
        Assert.Equal((ResultadoVencimientoCredito.NoVence, codigo), ((await FilaAsync(credito.Id)).Resultado, (await FilaAsync(credito.Id)).Codigo));
        await AssertSinCambiosAsync(venta, credito, EstadoVenta.PendienteFinanciacion, EstadoCredito.PendienteConfiguracion);
    }

    [Theory]
    [InlineData(false, "CONTRATO")]
    [InlineData(true, "CONTRATO_SIN_EFECTO")]
    public async Task PlanConContratoGenerado_NoVence_SeRevisaAMano(bool invalidado, string codigo)
    {
        var (venta, credito) = await SeedBorradorAsync(
            Ahora.AddDays(-30), estadoVenta: EstadoVenta.Presupuesto, estadoCredito: EstadoCredito.Configurado);
        var plantilla = new PlantillaContratoCredito
        {
            Nombre = "P", NombreVendedor = "V", DomicilioVendedor = "D", CuitVendedor = "1", CiudadFirma = "C", Jurisdiccion = "J",
            TextoContrato = "c", TextoPagare = "p"
        };
        _context.Add(plantilla);
        await _context.SaveChangesAsync();
        _context.ContratosVentaCredito.Add(new ContratoVentaCredito
        {
            VentaId = venta.Id, CreditoId = credito.Id, ClienteId = venta.ClienteId!.Value, PlantillaContratoCreditoId = plantilla.Id,
            NumeroContrato = "CT-1", NumeroPagare = "PG-1", UsuarioGeneracion = "x", TextoContratoSnapshot = "c", TextoPagareSnapshot = "p",
            DatosSnapshotJson = "{}", IsDeleted = invalidado
        });
        await _context.SaveChangesAsync();

        var resultado = await _service.VencerBorradoresAsync(Ahora);

        Assert.Equal((ResultadoVencimientoCredito.RevisarAMano, codigo), ((await FilaAsync(credito.Id)).Resultado, (await FilaAsync(credito.Id)).Codigo));
        Assert.Empty(resultado.CreditosLiberadosIds);
        await AssertSinCambiosAsync(venta, credito, EstadoVenta.Presupuesto, EstadoCredito.Configurado);
    }

    [Fact]
    public async Task BorradorConCreditoConfiguradoEnFecha_NoVence_SeRevisaAMano()
    {
        // La venta dice que se configuró el crédito pero sigue esperándolo: un paso que no vence solo.
        var (venta, credito) = await SeedBorradorAsync(Ahora.AddDays(-30));
        await _context.Ventas.Where(v => v.Id == venta.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(v => v.FechaConfiguracionCredito, Ahora.AddDays(-29)));

        var resultado = await _service.VencerBorradoresAsync(Ahora);

        Assert.Empty(resultado.VentasVencidasIds);
        Assert.Equal((ResultadoVencimientoCredito.RevisarAMano, "ESTADO"), ((await FilaAsync(credito.Id)).Resultado, (await FilaAsync(credito.Id)).Codigo));
        await AssertSinCambiosAsync(venta, credito, EstadoVenta.PendienteFinanciacion, EstadoCredito.PendienteConfiguracion);
    }

    [Fact]
    public async Task CreditoEnDosVentasVigentes_NoVence_SeRevisaAMano()
    {
        var (venta, credito) = await SeedBorradorAsync(Ahora.AddDays(-30));
        await SeedVentaAsync(venta.ClienteId!.Value, credito.Id, Ahora.AddDays(-30), 1_000m, EstadoVenta.PendienteFinanciacion, TipoPago.CreditoPersonal);
        _context.ChangeTracker.Clear();

        var resultado = await _service.VencerBorradoresAsync(Ahora);

        Assert.Equal("VARIAS_VENTAS", (await FilaAsync(credito.Id)).Codigo);
        Assert.Empty(resultado.CreditosLiberadosIds);
        await AssertSinCambiosAsync(venta, credito, EstadoVenta.PendienteFinanciacion, EstadoCredito.PendienteConfiguracion);
    }

    // ------------------------------------------------------------ plazo, simulación y corrida

    [Fact]
    public async Task PlazoConfigurable_RespetaLaConfiguracion()
    {
        await SetPlazoAsync(30);
        var (venta, credito) = await SeedBorradorAsync(Ahora.AddDays(-20));

        var con30 = await _service.VencerBorradoresAsync(Ahora);
        Assert.Equal(30, con30.PlazoDias);
        Assert.Empty(con30.VentasVencidasIds);
        await AssertSinCambiosAsync(venta, credito, EstadoVenta.PendienteFinanciacion, EstadoCredito.PendienteConfiguracion);

        await SetPlazoAsync(15);
        var con15 = await _service.VencerBorradoresAsync(Ahora);
        Assert.Equal(new[] { venta.Id }, con15.VentasVencidasIds);
        Assert.Equal(VencimientoSinActividadTexto.MotivoVenta(15), (await VentaAsync(venta.Id)).MotivoCancelacion);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    public async Task PlazoNuloOCero_DesactivaElVencimiento(int? dias)
    {
        await SetPlazoAsync(dias);
        var (venta, credito) = await SeedBorradorAsync(Ahora.AddDays(-365));

        var resultado = await _service.VencerBorradoresAsync(Ahora);
        var simulacion = await _service.SimularAsync(Ahora);

        Assert.False(resultado.Habilitado);
        Assert.Null(simulacion.PlazoDias);
        Assert.Empty(simulacion.Filas);
        await AssertSinCambiosAsync(venta, credito, EstadoVenta.PendienteFinanciacion, EstadoCredito.PendienteConfiguracion);
    }

    [Fact]
    public async Task Simulacion_NoEscribeNada_YCoincideConLaCorrida()
    {
        var (_, borrador) = await SeedBorradorAsync(Ahora.AddDays(-8));
        var (_, plan) = await SeedBorradorAsync(Ahora.AddDays(-9), estadoVenta: EstadoVenta.Presupuesto, estadoCredito: EstadoCredito.Configurado);
        var (_, cancelada) = await SeedBorradorAsync(Ahora.AddDays(-20), estadoVenta: EstadoVenta.Cancelada);
        await SeedBorradorAsync(Ahora.AddDays(-1));
        var (_, conCuotas) = await SeedBorradorAsync(Ahora.AddDays(-30));
        _context.Cuotas.Add(new Cuota
        {
            CreditoId = conCuotas.Id, NumeroCuota = 1, MontoCapital = 100m, MontoInteres = 0m, MontoTotal = 100m,
            FechaVencimiento = Ahora.AddDays(30), Estado = EstadoCuota.Pendiente
        });
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();

        var antes = await HuellaAsync();
        var simulacion = await _service.SimularAsync(Ahora);
        Assert.Equal(antes, await HuellaAsync());

        var vencerian = simulacion.Filas.Where(f => f.Resultado == ResultadoVencimientoCredito.Venceria).Select(f => f.CreditoId).Order().ToList();
        Assert.Equal(new[] { borrador.Id, plan.Id, cancelada.Id }.Order(), vencerian);
        Assert.Equal(5, simulacion.Filas.Count);

        var corrida = await _service.VencerBorradoresAsync(Ahora);

        Assert.Equal(vencerian, corrida.CreditosLiberadosIds.Order().ToList());
        Assert.Equal((0, 0), (corrida.Omitidos, corrida.Fallidos));
        Assert.DoesNotContain((await _service.SimularAsync(Ahora)).Filas, f => f.Resultado == ResultadoVencimientoCredito.Venceria);
    }

    [Fact]
    public async Task GuardarPlazo_GuardaYAuditaElCambio()
    {
        await SetPlazoAsync(7);

        await _service.GuardarPlazoAsync(30);
        Assert.Equal(30, await _service.ObtenerPlazoAsync());
        await _service.GuardarPlazoAsync(0);
        Assert.Null(await _service.ObtenerPlazoAsync());
        await _service.GuardarPlazoAsync(null);   // ya estaba desactivado: no cambia nada ni deja otro evento

        var eventos = (await EventosAsync("PlazoVencimientoCreditoSinConfirmar")).OrderBy(e => e.Id).ToList();
        Assert.Equal(2, eventos.Count);
        Assert.EndsWith("7 días -> 30 días", eventos[0].Detalle);
        Assert.EndsWith("30 días -> desactivado", eventos[1].Detalle);
    }

    [Fact]
    public async Task GuardarPlazo_SinFilaDeConfiguracion_LaCreaConElPlazo()
    {
        _context.ConfiguracionesCredito.RemoveRange(_context.ConfiguracionesCredito);
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();
        Assert.Equal(ConfiguracionCredito.DiasVencimientoBorradorCreditoPorDefecto, await _service.ObtenerPlazoAsync());

        await _service.GuardarPlazoAsync(12);

        Assert.Equal(12, await _service.ObtenerPlazoAsync());
        Assert.Equal(12, (await _context.ConfiguracionesCredito.AsNoTracking().SingleAsync()).DiasVencimientoBorradorCredito);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(91)]
    public async Task GuardarPlazo_FueraDeRango_SeRechazaSinTocarNada(int dias)
    {
        await SetPlazoAsync(7);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => _service.GuardarPlazoAsync(dias));

        Assert.Equal(7, await _service.ObtenerPlazoAsync());
        Assert.Empty(await EventosAsync("PlazoVencimientoCreditoSinConfirmar"));
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("false", false)]
    [InlineData("true", true)]
    public void Interruptor_SeLeeDeLaConfiguracionDeLaInstalacion(string? valor, bool encendido)
    {
        var datos = new Dictionary<string, string?>();
        if (valor != null) datos[BorradorCreditoVencimientoBackgroundService.ClaveHabilitado] = valor;
        var config = new Microsoft.Extensions.Configuration.ConfigurationBuilder().AddInMemoryCollection(datos).Build();

        var servicio = new BorradorCreditoVencimientoService(
            _context, _ventaService, NullLogger<BorradorCreditoVencimientoService>.Instance, configuration: config);

        Assert.Equal(encendido, servicio.VencimientoAutomaticoEncendido);
    }

    [Fact]
    public void ExclusionEsperada_EsLaGuardiaDeNegocio_NoLaCarreraNiElMotor()
    {
        Assert.True(BorradorCreditoVencimientoService.EsExclusionEsperada(
            new InvalidOperationException("No se puede cancelar la venta: tiene un anticipo cobrado.")));
        Assert.False(BorradorCreditoVencimientoService.EsExclusionEsperada(
            new InvalidOperationException(VentaConcurrencia.MensajeOperacionSimultanea)));
        Assert.False(BorradorCreditoVencimientoService.EsExclusionEsperada(
            new InvalidOperationException("Falló la base", new TimeoutException())));
        Assert.False(BorradorCreditoVencimientoService.EsExclusionEsperada(new DbUpdateConcurrencyException("otra operación")));
        Assert.False(BorradorCreditoVencimientoService.EsExclusionEsperada(new TimeoutException()));
    }
}
