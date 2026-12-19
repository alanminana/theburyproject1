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
using TheBuryProject.Services.Validators;
using TheBuryProject.ViewModels;
using TheBuryProject.ViewModels.Requests;

namespace TheBuryProject.Tests.Integration;

// ---------------------------------------------------------------------------
// Stubs file-scoped para este test file
// ---------------------------------------------------------------------------

file sealed class StubCajaTrazab : ICajaService
{
    public Task<decimal?> ObtenerUltimoEfectivoCierreAsync(int cajaId) => Task.FromResult<decimal?>(null);
    private readonly AperturaCaja _apertura;
    public StubCajaTrazab(AperturaCaja apertura) => _apertura = apertura;

    public Task<AperturaCaja?> ObtenerAperturaActivaParaUsuarioAsync(string usuario)
        => Task.FromResult<AperturaCaja?>(_apertura);
    public Task<MovimientoCaja?> RegistrarMovimientoVentaAsync(int ventaId, string ventaNumero, decimal monto, TipoPago tipoPago, string usuario)
        => Task.FromResult<MovimientoCaja?>(new MovimientoCaja());
    public Task<MovimientoCaja?> RegistrarMovimientoAnticipoAsync(int creditoId, string creditoNumero, decimal montoAnticipo, string usuario, int? ventaId = null)
        => Task.FromResult<MovimientoCaja?>(new MovimientoCaja());
    public Task<MovimientoCaja?> RegistrarContramovimientoVentaAsync(int ventaId, string ventaNumero, string motivo, string usuario)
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

file sealed class StubAlertaStockTrazab : IAlertaStockService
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

file sealed class StubCreditoDisponibleTrazab : ICreditoDisponibleService
{
    public Task<decimal> ObtenerLimitePorPuntajeAsync(int puntaje, CancellationToken cancellationToken = default)
        => Task.FromResult(0m);
    public Task<decimal> CalcularSaldoVigenteAsync(int clienteId, CancellationToken cancellationToken = default)
        => Task.FromResult(0m);
    public Task<CreditoDisponibleResultado> CalcularDisponibleAsync(int clienteId, CancellationToken cancellationToken = default)
        => Task.FromResult(new CreditoDisponibleResultado { Limite = 0m, Disponible = 999_999m });
    public Task<(bool Ok, List<string> Errores)> GuardarLimitesPorPuntajeAsync(IReadOnlyList<(int Puntaje, decimal LimiteMonto, bool Activo)> items, string usuario) => throw new NotImplementedException();
    public Task<List<PuntajeCreditoLimite>> GetAllLimitesPorPuntajeAsync() => throw new NotImplementedException();
}

file sealed class StubCurrentUserTrazab : ICurrentUserService
{
    public string GetUsername() => "trazab-user";
    public string GetUserId() => "system";
    public bool IsAuthenticated() => true;
    public string? GetEmail() => null;
    public bool IsInRole(string role) => false;
    public bool HasPermission(string modulo, string accion) => false;
    public string? GetIpAddress() => null;
}

file sealed class StubValidacionVentaTrazab : IValidacionVentaService
{
    public Task<ValidacionVentaResult> ValidarVentaCreditoPersonalAsync(int clienteId, decimal montoVenta, int? creditoId = null)
        => Task.FromResult(new ValidacionVentaResult { NoViable = false });
    public Task<PrevalidacionResultViewModel> PrevalidarAsync(int clienteId, decimal monto) => throw new NotImplementedException();
    public Task<ValidacionVentaResult> ValidarConfirmacionVentaAsync(int ventaId) => Task.FromResult(new ValidacionVentaResult());
}

// ---------------------------------------------------------------------------

/// <summary>
/// Tests de integración: trazabilidad individual ProductoUnidad integrada con VentaService (Fase 8.2.E).
/// </summary>
public class VentaServiceProductoUnidadTrazabilidadTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly AppDbContext _context;
    private readonly VentaService _service;
    private readonly ProductoUnidadService _unidadService;
    private readonly AperturaCaja _apertura;
    private static int _counter = 8200;
    private static string G() => Guid.NewGuid().ToString("N")[..8];

    public VentaServiceProductoUnidadTrazabilidadTests()
    {
        _connection = new SqliteConnection($"DataSource={Guid.NewGuid():N};Mode=Memory;Cache=Shared");
        _connection.Open();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;

        _context = new AppDbContext(options);
        _context.Database.EnsureCreated();

        _apertura = SeedCajaSinc();

        var mapper = new MapperConfiguration(
                cfg => cfg.AddProfile<MappingProfile>(),
                NullLoggerFactory.Instance)
            .CreateMapper();

        _unidadService = new ProductoUnidadService(_context, NullLogger<ProductoUnidadService>.Instance);

        _service = new VentaService(
            _context,
            mapper,
            NullLogger<VentaService>.Instance,
            new StubAlertaStockTrazab(),
            new StubMovimientoStockEfectivo(),
            new FinancialCalculationService(),
            new VentaValidator(),
            new VentaNumberGenerator(_context, NullLogger<VentaNumberGenerator>.Instance),
            new PrecioVigenteResolver(_context),
            new StubCurrentUserTrazab(),
            new StubValidacionVentaTrazab(),
            new StubCajaTrazab(_apertura),
            new StubCreditoDisponibleTrazab(),
            new StubContratoVentaCreditoService(),
            new StubConfiguracionPagoServiceVenta(),
            productoUnidadService: _unidadService);
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    // -------------------------------------------------------------------------
    // Helpers
    // -------------------------------------------------------------------------

    private AperturaCaja SeedCajaSinc()
    {
        var caja = new Caja { Codigo = "CTR1", Nombre = "Caja Trazab", IsDeleted = false, RowVersion = new byte[8] };
        _context.Cajas.Add(caja);
        _context.SaveChanges();

        var apertura = new AperturaCaja
        {
            CajaId = caja.Id,
            UsuarioApertura = "trazab-user",
            MontoInicial = 0m,
            Cerrada = false,
            IsDeleted = false,
            RowVersion = new byte[8]
        };
        _context.AperturasCaja.Add(apertura);
        _context.SaveChanges();
        return apertura;
    }

    private async Task<(Producto producto, Cliente cliente)> SeedBaseAsync(bool requiereNumeroSerie = false, int stock = 10)
    {
        var g = G();

        var cat = new Categoria { Codigo = $"C{g}", Nombre = $"Cat{g}", IsDeleted = false };
        var marca = new Marca { Codigo = $"M{g}", Nombre = $"Mar{g}", IsDeleted = false };
        _context.Categorias.Add(cat);
        _context.Marcas.Add(marca);
        await _context.SaveChangesAsync();

        var cliente = new Cliente
        {
            Nombre = "Test", Apellido = $"T{g}",
            NumeroDocumento = g,
            NivelRiesgo = NivelRiesgoCredito.AprobadoTotal,
            IsDeleted = false
        };
        _context.Clientes.Add(cliente);
        await _context.SaveChangesAsync();

        var producto = new Producto
        {
            Codigo = $"TR{g}",
            Nombre = $"ProdTr{g}",
            CategoriaId = cat.Id,
            MarcaId = marca.Id,
            PrecioVenta = 500m,
            StockActual = stock,
            RequiereNumeroSerie = requiereNumeroSerie,
            IsDeleted = false
        };
        _context.Productos.Add(producto);
        await _context.SaveChangesAsync();

        return (producto, cliente);
    }

    private async Task<Venta> SeedVentaConDetalle(
        Producto producto,
        Cliente cliente,
        int cantidad = 1,
        int? productoUnidadId = null,
        EstadoVenta estado = EstadoVenta.Presupuesto)
    {
        var n = Interlocked.Increment(ref _counter).ToString();

        var venta = new Venta
        {
            ClienteId = cliente.Id,
            Numero = $"VTR{n}",
            Estado = estado,
            TipoPago = TipoPago.Efectivo,
            Total = 500m * cantidad,
            IsDeleted = false
        };
        _context.Ventas.Add(venta);
        await _context.SaveChangesAsync();

        var detalle = new VentaDetalle
        {
            VentaId = venta.Id,
            ProductoId = producto.Id,
            Cantidad = cantidad,
            PrecioUnitario = 500m,
            Subtotal = 500m * cantidad,
            ProductoUnidadId = productoUnidadId,
            IsDeleted = false
        };
        _context.VentaDetalles.Add(detalle);
        await _context.SaveChangesAsync();

        return venta;
    }

    private async Task<ProductoUnidad> SeedUnidadEnStockAsync(Producto producto, string? serie = null)
    {
        return await _unidadService.CrearUnidadAsync(producto.Id, serie, null, null, "seed");
    }

    // -------------------------------------------------------------------------
    // 1. EF: VentaDetalle con ProductoUnidadId persiste
    // -------------------------------------------------------------------------

    [Fact]
    public async Task VentaDetalle_ConProductoUnidadId_Persiste()
    {
        var (producto, cliente) = await SeedBaseAsync(requiereNumeroSerie: true);
        var unidad = await SeedUnidadEnStockAsync(producto, "SN-EF-001");

        var venta = await SeedVentaConDetalle(producto, cliente, productoUnidadId: unidad.Id);

        var detalleGuardado = await _context.VentaDetalles
            .AsNoTracking()
            .FirstAsync(d => d.VentaId == venta.Id);

        Assert.Equal(unidad.Id, detalleGuardado.ProductoUnidadId);
    }

    [Fact]
    public async Task VentaDetalle_SinProductoUnidadId_Persiste()
    {
        var (producto, cliente) = await SeedBaseAsync();

        var venta = await SeedVentaConDetalle(producto, cliente, productoUnidadId: null);

        var detalleGuardado = await _context.VentaDetalles
            .AsNoTracking()
            .FirstAsync(d => d.VentaId == venta.Id);

        Assert.Null(detalleGuardado.ProductoUnidadId);
    }

    // -------------------------------------------------------------------------
    // 2. Validación: producto trazable sin ProductoUnidadId rechaza
    // -------------------------------------------------------------------------

    [Fact]
    public async Task ConfirmarVenta_ProductoTrazable_SinUnidadId_LanzaExcepcion()
    {
        var (producto, cliente) = await SeedBaseAsync(requiereNumeroSerie: true, stock: 5);
        var venta = await SeedVentaConDetalle(producto, cliente, productoUnidadId: null);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.ConfirmarVentaAsync(venta.Id));

        Assert.Contains("requiere unidad física", ex.Message);
    }

    // -------------------------------------------------------------------------
    // 3. Validación: unidad de otro producto rechaza
    // -------------------------------------------------------------------------

    [Fact]
    public async Task ConfirmarVenta_ProductoTrazable_UnidadDeOtroProducto_LanzaExcepcion()
    {
        var (producto, cliente) = await SeedBaseAsync(requiereNumeroSerie: true, stock: 5);
        var (otroProducto, _) = await SeedBaseAsync(requiereNumeroSerie: true, stock: 5);

        var unidadOtro = await SeedUnidadEnStockAsync(otroProducto, "SN-OTRO-001");
        var venta = await SeedVentaConDetalle(producto, cliente, productoUnidadId: unidadOtro.Id);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.ConfirmarVentaAsync(venta.Id));

        Assert.Contains("no pertenece al producto", ex.Message);
    }

    // -------------------------------------------------------------------------
    // 4. Validación: unidad no EnStock rechaza
    // -------------------------------------------------------------------------

    [Fact]
    public async Task ConfirmarVenta_ProductoTrazable_UnidadNoEnStock_LanzaExcepcion()
    {
        var (producto, cliente) = await SeedBaseAsync(requiereNumeroSerie: true, stock: 5);
        var unidad = await SeedUnidadEnStockAsync(producto, "SN-NOSTOCK-001");

        // Simular que la unidad ya está vendida
        unidad.Estado = EstadoUnidad.Vendida;
        await _context.SaveChangesAsync();

        var venta = await SeedVentaConDetalle(producto, cliente, productoUnidadId: unidad.Id);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.ConfirmarVentaAsync(venta.Id));

        Assert.Contains("no está disponible", ex.Message);
    }

    // -------------------------------------------------------------------------
    // 5. Validación: cantidad > 1 en producto trazable rechaza
    // -------------------------------------------------------------------------

    [Fact]
    public async Task ConfirmarVenta_ProductoTrazable_CantidadMayorUno_LanzaExcepcion()
    {
        var (producto, cliente) = await SeedBaseAsync(requiereNumeroSerie: true, stock: 10);
        var unidad = await SeedUnidadEnStockAsync(producto, "SN-CANT-001");
        var venta = await SeedVentaConDetalle(producto, cliente, cantidad: 2, productoUnidadId: unidad.Id);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.ConfirmarVentaAsync(venta.Id));

        Assert.Contains("solo puede venderse con cantidad 1", ex.Message);
    }

    // -------------------------------------------------------------------------
    // 6. Validación: unidad duplicada en la misma venta rechaza
    // El índice único filtrado previene persistir duplicados activos, pero el
    // service los detecta primero con ValidarUnidadesTrazablesAsync.
    // Usamos SQL directo para simular el escenario (migración anterior sin índice).
    // -------------------------------------------------------------------------

    [Fact]
    public async Task ConfirmarVenta_ProductoTrazable_UnidadDuplicadaEnVenta_LanzaExcepcion()
    {
        var (producto, cliente) = await SeedBaseAsync(requiereNumeroSerie: true, stock: 10);
        var unidad = await SeedUnidadEnStockAsync(producto, "SN-DUP-001");

        var n = Interlocked.Increment(ref _counter).ToString();
        var venta = new Venta
        {
            ClienteId = cliente.Id,
            Numero = $"VDUP{n}",
            Estado = EstadoVenta.Presupuesto,
            TipoPago = TipoPago.Efectivo,
            Total = 1_000m,
            IsDeleted = false
        };
        _context.Ventas.Add(venta);
        await _context.SaveChangesAsync();

        var detalle1 = new VentaDetalle
        {
            VentaId = venta.Id, ProductoId = producto.Id,
            Cantidad = 1, PrecioUnitario = 500m, Subtotal = 500m,
            ProductoUnidadId = unidad.Id, IsDeleted = false
        };
        _context.VentaDetalles.Add(detalle1);
        await _context.SaveChangesAsync();

        // SQLite no soporta índices filtrados: lo crea como índice único completo.
        // Hay que quitarlo para poder insertar la segunda fila con el mismo ProductoUnidadId.
        await _context.Database.ExecuteSqlRawAsync("DROP INDEX IF EXISTS \"UX_VentaDetalles_ProductoUnidadId\"");

        // Segunda línea con la misma unidad: bypassear EF para simular escenario pre-índice
        var now = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss");
        await _context.Database.ExecuteSqlRawAsync(
            $"INSERT INTO VentaDetalles (VentaId, ProductoId, Cantidad, PrecioUnitario, Subtotal, ProductoUnidadId, IsDeleted, Descuento, CreatedAt, UpdatedAt) " +
            $"VALUES ({venta.Id}, {producto.Id}, 1, 500, 500, {unidad.Id}, 0, 0, '{now}', '{now}')");

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.ConfirmarVentaAsync(venta.Id));

        Assert.Contains("unidades duplicadas", ex.Message);
    }

    // -------------------------------------------------------------------------
    // 7. Validación: producto NO trazable con unidad informada rechaza
    // -------------------------------------------------------------------------

    [Fact]
    public async Task ConfirmarVenta_ProductoNoTrazable_ConUnidadId_LanzaExcepcion()
    {
        var (productoTrazable, _) = await SeedBaseAsync(requiereNumeroSerie: true, stock: 5);
        var (productoNormal, cliente) = await SeedBaseAsync(requiereNumeroSerie: false, stock: 5);

        var unidad = await SeedUnidadEnStockAsync(productoTrazable, "SN-NOTRAZ-001");
        var venta = await SeedVentaConDetalle(productoNormal, cliente, productoUnidadId: unidad.Id);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.ConfirmarVentaAsync(venta.Id));

        // La unidad pertenece a productoTrazable, no a productoNormal → falla por pertenencia
        Assert.Contains("no pertenece al producto", ex.Message);
    }

    // -------------------------------------------------------------------------
    // 8. ConfirmarVentaAsync marca unidad como Vendida
    // -------------------------------------------------------------------------

    [Fact]
    public async Task ConfirmarVenta_ProductoTrazable_MarcaUnidadVendida()
    {
        var (producto, cliente) = await SeedBaseAsync(requiereNumeroSerie: true, stock: 5);
        var unidad = await SeedUnidadEnStockAsync(producto, "SN-VEND-001");
        var venta = await SeedVentaConDetalle(producto, cliente, productoUnidadId: unidad.Id);

        await _service.ConfirmarVentaAsync(venta.Id);

        var unidadActualizada = await _context.ProductoUnidades.FindAsync(unidad.Id);
        Assert.NotNull(unidadActualizada);
        Assert.Equal(EstadoUnidad.Vendida, unidadActualizada!.Estado);
        Assert.NotNull(unidadActualizada.FechaVenta);
        Assert.Equal(cliente.Id, unidadActualizada.ClienteId);
    }

    // H-QA02-1: el detalle de la venta muestra la unidad física vendida (código y número de serie).
    [Fact]
    public async Task GetById_DetalleConUnidad_ExponeCodigoYNumeroDeSerie()
    {
        var (producto, cliente) = await SeedBaseAsync(requiereNumeroSerie: true, stock: 5);
        var unidad = await SeedUnidadEnStockAsync(producto, "SN-DET-001");
        var venta = await SeedVentaConDetalle(producto, cliente, productoUnidadId: unidad.Id);
        await _service.ConfirmarVentaAsync(venta.Id);

        var vm = await _service.GetByIdAsync(venta.Id);

        var detalle = Assert.Single(vm!.Detalles);
        Assert.Equal(unidad.Id, detalle.ProductoUnidadId);
        Assert.Equal(unidad.CodigoInternoUnidad, detalle.ProductoUnidadCodigoInterno);
        Assert.Equal("SN-DET-001", detalle.ProductoUnidadNumeroSerie);
    }

    // -------------------------------------------------------------------------
    // 9. ConfirmarVentaAsync crea historial EnStock → Vendida
    // -------------------------------------------------------------------------

    [Fact]
    public async Task ConfirmarVenta_ProductoTrazable_CreaHistorialEnStockAVendida()
    {
        var (producto, cliente) = await SeedBaseAsync(requiereNumeroSerie: true, stock: 5);
        var unidad = await SeedUnidadEnStockAsync(producto, "SN-HIST-001");
        var venta = await SeedVentaConDetalle(producto, cliente, productoUnidadId: unidad.Id);

        await _service.ConfirmarVentaAsync(venta.Id);

        var historial = await _context.ProductoUnidadMovimientos
            .Where(m => m.ProductoUnidadId == unidad.Id)
            .OrderBy(m => m.FechaCambio)
            .ToListAsync();

        // El último movimiento debe ser EnStock → Vendida
        var ultimoMovimiento = historial.Last();
        Assert.Equal(EstadoUnidad.EnStock, ultimoMovimiento.EstadoAnterior);
        Assert.Equal(EstadoUnidad.Vendida, ultimoMovimiento.EstadoNuevo);
        Assert.Contains("trazab-user", ultimoMovimiento.UsuarioResponsable ?? "");
    }

    // -------------------------------------------------------------------------
    // 10. CancelarVentaAsync de venta confirmada revierte unidad a EnStock
    // -------------------------------------------------------------------------

    [Fact]
    public async Task CancelarVenta_Confirmada_RevierteUnidadAEnStock()
    {
        var (producto, cliente) = await SeedBaseAsync(requiereNumeroSerie: true, stock: 5);
        var unidad = await SeedUnidadEnStockAsync(producto, "SN-CANC-001");
        var venta = await SeedVentaConDetalle(producto, cliente, productoUnidadId: unidad.Id);

        await _service.ConfirmarVentaAsync(venta.Id);

        // Verificar que quedó Vendida después de confirmar
        var unidadTrasConfirmar = await _context.ProductoUnidades.AsNoTracking().FirstAsync(u => u.Id == unidad.Id);
        Assert.Equal(EstadoUnidad.Vendida, unidadTrasConfirmar.Estado);

        await _service.CancelarVentaAsync(venta.Id, "Test cancelación");

        var unidadTrasCancel = await _context.ProductoUnidades.AsNoTracking().FirstAsync(u => u.Id == unidad.Id);
        Assert.Equal(EstadoUnidad.EnStock, unidadTrasCancel.Estado);
        Assert.Null(unidadTrasCancel.VentaDetalleId);
        Assert.Null(unidadTrasCancel.ClienteId);
        Assert.Null(unidadTrasCancel.FechaVenta);

        var detalleTrasCancel = await _context.VentaDetalles.AsNoTracking().FirstAsync(d => d.VentaId == venta.Id);
        Assert.Null(detalleTrasCancel.ProductoUnidadId);
    }

    // -------------------------------------------------------------------------
    // 11. CancelarVentaAsync de venta no confirmada no toca la unidad
    // -------------------------------------------------------------------------

    [Fact]
    public async Task CancelarVenta_NoConfirmada_NoTocaUnidad()
    {
        var (producto, cliente) = await SeedBaseAsync(requiereNumeroSerie: true, stock: 5);
        var unidad = await SeedUnidadEnStockAsync(producto, "SN-NOCONF-001");
        var venta = await SeedVentaConDetalle(producto, cliente, productoUnidadId: unidad.Id);

        // La venta está en Presupuesto (no confirmada)
        await _service.CancelarVentaAsync(venta.Id, "Test sin confirmar");

        var unidadTrasCancel = await _context.ProductoUnidades.AsNoTracking().FirstAsync(u => u.Id == unidad.Id);
        Assert.Equal(EstadoUnidad.EnStock, unidadTrasCancel.Estado);

        var detalleTrasCancel = await _context.VentaDetalles.AsNoTracking().FirstAsync(d => d.VentaId == venta.Id);
        Assert.Null(detalleTrasCancel.ProductoUnidadId);
    }

    // -------------------------------------------------------------------------
    // 13. RevertirVentaAsync: Vendida → EnStock limpia campos
    // -------------------------------------------------------------------------

    [Fact]
    public async Task RevertirVentaAsync_DeVendidaAEnStock_LimpiaVentaDetalleId()
    {
        var (producto, _) = await SeedBaseAsync(requiereNumeroSerie: true, stock: 5);
        var unidad = await SeedUnidadEnStockAsync(producto, "SN-REV-001");

        // Seed un VentaDetalle para poder llamar MarcarVendida
        var n = Interlocked.Increment(ref _counter).ToString();
        var cliente = new Cliente { Nombre = "R", Apellido = $"V{n}", NumeroDocumento = $"9{n}", IsDeleted = false };
        _context.Clientes.Add(cliente);
        await _context.SaveChangesAsync();

        var venta = new Venta { ClienteId = cliente.Id, Numero = $"VREV{n}", Estado = EstadoVenta.Confirmada, TipoPago = TipoPago.Efectivo, IsDeleted = false };
        _context.Ventas.Add(venta);
        await _context.SaveChangesAsync();

        var detalle = new VentaDetalle { VentaId = venta.Id, ProductoId = producto.Id, Cantidad = 1, PrecioUnitario = 500m, Subtotal = 500m, IsDeleted = false };
        _context.VentaDetalles.Add(detalle);
        await _context.SaveChangesAsync();

        await _unidadService.MarcarVendidaAsync(unidad.Id, detalle.Id, cliente.Id, "test");

        var unidadVendida = await _context.ProductoUnidades.AsNoTracking().FirstAsync(u => u.Id == unidad.Id);
        Assert.Equal(EstadoUnidad.Vendida, unidadVendida.Estado);

        await _unidadService.RevertirVentaAsync(unidad.Id, "Cancelacion test", "test");

        var unidadRevertida = await _context.ProductoUnidades.AsNoTracking().FirstAsync(u => u.Id == unidad.Id);
        Assert.Equal(EstadoUnidad.EnStock, unidadRevertida.Estado);
        Assert.Null(unidadRevertida.VentaDetalleId);
        Assert.Null(unidadRevertida.ClienteId);
        Assert.Null(unidadRevertida.FechaVenta);
    }

    // -------------------------------------------------------------------------
    // 14. MarcarDevueltaAsync: Vendida → Devuelta
    // -------------------------------------------------------------------------

    [Fact]
    public async Task MarcarDevueltaAsync_DeVendidaADevuelta_CreaHistorial()
    {
        var (producto, _) = await SeedBaseAsync(requiereNumeroSerie: true, stock: 5);
        var unidad = await SeedUnidadEnStockAsync(producto, "SN-DEV-001");

        var n = Interlocked.Increment(ref _counter).ToString();
        var cliente = new Cliente { Nombre = "D", Apellido = $"V{n}", NumeroDocumento = $"10{n}", IsDeleted = false };
        _context.Clientes.Add(cliente);
        await _context.SaveChangesAsync();

        var venta = new Venta { ClienteId = cliente.Id, Numero = $"VDEV{n}", Estado = EstadoVenta.Confirmada, TipoPago = TipoPago.Efectivo, IsDeleted = false };
        _context.Ventas.Add(venta);
        await _context.SaveChangesAsync();

        var detalle = new VentaDetalle { VentaId = venta.Id, ProductoId = producto.Id, Cantidad = 1, PrecioUnitario = 500m, Subtotal = 500m, IsDeleted = false };
        _context.VentaDetalles.Add(detalle);
        await _context.SaveChangesAsync();

        await _unidadService.MarcarVendidaAsync(unidad.Id, detalle.Id, cliente.Id, "test");
        await _unidadService.MarcarDevueltaAsync(unidad.Id, "Devolucion del cliente", "test");

        var unidadActualizada = await _context.ProductoUnidades.AsNoTracking().FirstAsync(u => u.Id == unidad.Id);
        Assert.Equal(EstadoUnidad.Devuelta, unidadActualizada.Estado);

        var ultimoMov = await _context.ProductoUnidadMovimientos
            .Where(m => m.ProductoUnidadId == unidad.Id)
            .OrderByDescending(m => m.FechaCambio)
            .FirstAsync();
        Assert.Equal(EstadoUnidad.Vendida, ultimoMov.EstadoAnterior);
        Assert.Equal(EstadoUnidad.Devuelta, ultimoMov.EstadoNuevo);
    }

    // -------------------------------------------------------------------------
    // 15. ObtenerDisponiblesPorProducto: devuelve solo EnStock
    // -------------------------------------------------------------------------

    [Fact]
    public async Task ObtenerDisponibles_DevuelveSoloUnidadesEnStock()
    {
        var (producto, _) = await SeedBaseAsync(requiereNumeroSerie: true, stock: 10);

        var u1 = await SeedUnidadEnStockAsync(producto, "SN-DISP-001");
        var u2 = await SeedUnidadEnStockAsync(producto, "SN-DISP-002");

        // Marcar u2 como Baja
        await _unidadService.MarcarBajaAsync(u2.Id, "Test baja", "test");

        var disponibles = (await _unidadService.ObtenerDisponiblesPorProductoAsync(producto.Id)).ToList();

        Assert.Single(disponibles);
        Assert.Equal(u1.Id, disponibles[0].Id);
    }

    // =========================================================================
    // Fase 8.2.S — UpdateAsync: validación trazabilidad en edición
    // =========================================================================

    private VentaViewModel BuildVentaVM(Venta venta, List<VentaDetalleViewModel> detalles)
        => new VentaViewModel
        {
            ClienteId = venta.ClienteId!.Value,
            Estado = venta.Estado,
            TipoPago = venta.TipoPago,
            RowVersion = venta.RowVersion ?? new byte[8],
            Detalles = detalles
        };

    // 16. UpdateAsync conserva ProductoUnidadId en venta no confirmada
    [Fact]
    public async Task UpdateAsync_ProductoTrazable_ConUnidad_Guarda()
    {
        var (producto, cliente) = await SeedBaseAsync(requiereNumeroSerie: true, stock: 5);
        var unidad = await SeedUnidadEnStockAsync(producto, "SN-UPD-OK");
        var venta = await SeedVentaConDetalle(producto, cliente, productoUnidadId: unidad.Id);
        var ventaDb = await _context.Ventas.AsNoTracking().FirstAsync(v => v.Id == venta.Id);

        var vm = BuildVentaVM(ventaDb, new List<VentaDetalleViewModel>
        {
            new VentaDetalleViewModel
            {
                ProductoId = producto.Id,
                Cantidad = 1,
                PrecioUnitario = 500m,
                Descuento = 0m,
                Subtotal = 500m,
                ProductoUnidadId = unidad.Id
            }
        });

        var result = await _service.UpdateAsync(venta.Id, vm);

        Assert.NotNull(result);
        var detalleGuardado = await _context.VentaDetalles.AsNoTracking()
            .FirstOrDefaultAsync(d => d.VentaId == venta.Id && !d.IsDeleted);
        Assert.NotNull(detalleGuardado);
        Assert.Equal(unidad.Id, detalleGuardado!.ProductoUnidadId);
    }

    // 17. UpdateAsync rechaza producto trazable sin unidad
    [Fact]
    public async Task UpdateAsync_ProductoTrazable_SinUnidad_LanzaExcepcion()
    {
        var (producto, cliente) = await SeedBaseAsync(requiereNumeroSerie: true, stock: 5);
        var unidad = await SeedUnidadEnStockAsync(producto, "SN-UPD-NOUNID");
        var venta = await SeedVentaConDetalle(producto, cliente, productoUnidadId: unidad.Id);
        var ventaDb = await _context.Ventas.AsNoTracking().FirstAsync(v => v.Id == venta.Id);

        var vm = BuildVentaVM(ventaDb, new List<VentaDetalleViewModel>
        {
            new VentaDetalleViewModel
            {
                ProductoId = producto.Id,
                Cantidad = 1,
                PrecioUnitario = 500m,
                Descuento = 0m,
                Subtotal = 500m,
                ProductoUnidadId = null  // sin unidad — inválido para trazable
            }
        });

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.UpdateAsync(venta.Id, vm));

        Assert.Contains("requiere unidad física", ex.Message);
    }

    // 18. UpdateAsync rechaza producto trazable con cantidad > 1
    [Fact]
    public async Task UpdateAsync_ProductoTrazable_CantidadMayorUno_LanzaExcepcion()
    {
        var (producto, cliente) = await SeedBaseAsync(requiereNumeroSerie: true, stock: 5);
        var unidad = await SeedUnidadEnStockAsync(producto, "SN-UPD-CANT");
        var venta = await SeedVentaConDetalle(producto, cliente, productoUnidadId: unidad.Id);
        var ventaDb = await _context.Ventas.AsNoTracking().FirstAsync(v => v.Id == venta.Id);

        var vm = BuildVentaVM(ventaDb, new List<VentaDetalleViewModel>
        {
            new VentaDetalleViewModel
            {
                ProductoId = producto.Id,
                Cantidad = 2,  // inválido para trazable
                PrecioUnitario = 500m,
                Descuento = 0m,
                Subtotal = 1000m,
                ProductoUnidadId = unidad.Id
            }
        });

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.UpdateAsync(venta.Id, vm));

        Assert.Contains("solo puede venderse con cantidad 1", ex.Message);
    }

    // 19. UpdateAsync rechaza unidad de otro producto
    [Fact]
    public async Task UpdateAsync_ProductoTrazable_UnidadDeOtroProducto_LanzaExcepcion()
    {
        var (producto, cliente) = await SeedBaseAsync(requiereNumeroSerie: true, stock: 5);
        var (otroProducto, _) = await SeedBaseAsync(requiereNumeroSerie: true, stock: 5);
        var unidadOtro = await SeedUnidadEnStockAsync(otroProducto, "SN-UPD-OTRO");
        var venta = await SeedVentaConDetalle(producto, cliente);
        var ventaDb = await _context.Ventas.AsNoTracking().FirstAsync(v => v.Id == venta.Id);

        var vm = BuildVentaVM(ventaDb, new List<VentaDetalleViewModel>
        {
            new VentaDetalleViewModel
            {
                ProductoId = producto.Id,
                Cantidad = 1,
                PrecioUnitario = 500m,
                Descuento = 0m,
                Subtotal = 500m,
                ProductoUnidadId = unidadOtro.Id  // unidad del producto incorrecto
            }
        });

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.UpdateAsync(venta.Id, vm));

        Assert.Contains("no pertenece al producto", ex.Message);
    }

    // 20. UpdateAsync rechaza unidad no EnStock
    [Fact]
    public async Task UpdateAsync_ProductoTrazable_UnidadNoEnStock_LanzaExcepcion()
    {
        var (producto, cliente) = await SeedBaseAsync(requiereNumeroSerie: true, stock: 5);
        var unidad = await SeedUnidadEnStockAsync(producto, "SN-UPD-NOSTOCK");
        // Marcar la unidad como Baja para que no esté EnStock
        await _unidadService.MarcarBajaAsync(unidad.Id, "test", "test");
        var venta = await SeedVentaConDetalle(producto, cliente);
        var ventaDb = await _context.Ventas.AsNoTracking().FirstAsync(v => v.Id == venta.Id);

        var vm = BuildVentaVM(ventaDb, new List<VentaDetalleViewModel>
        {
            new VentaDetalleViewModel
            {
                ProductoId = producto.Id,
                Cantidad = 1,
                PrecioUnitario = 500m,
                Descuento = 0m,
                Subtotal = 500m,
                ProductoUnidadId = unidad.Id
            }
        });

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.UpdateAsync(venta.Id, vm));

        Assert.Contains("no está disponible", ex.Message);
    }

    // 21. UpdateAsync rechaza duplicado de unidad en dos líneas
    [Fact]
    public async Task UpdateAsync_ProductoTrazable_UnidadDuplicada_LanzaExcepcion()
    {
        var (producto, cliente) = await SeedBaseAsync(requiereNumeroSerie: true, stock: 5);
        var unidad = await SeedUnidadEnStockAsync(producto, "SN-UPD-DUP");
        var venta = await SeedVentaConDetalle(producto, cliente);
        var ventaDb = await _context.Ventas.AsNoTracking().FirstAsync(v => v.Id == venta.Id);

        var vm = BuildVentaVM(ventaDb, new List<VentaDetalleViewModel>
        {
            new VentaDetalleViewModel
            {
                ProductoId = producto.Id,
                Cantidad = 1,
                PrecioUnitario = 500m,
                Subtotal = 500m,
                ProductoUnidadId = unidad.Id
            },
            new VentaDetalleViewModel
            {
                ProductoId = producto.Id,
                Cantidad = 1,
                PrecioUnitario = 500m,
                Subtotal = 500m,
                ProductoUnidadId = unidad.Id  // misma unidad — inválido
            }
        });

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.UpdateAsync(venta.Id, vm));

        Assert.Contains("unidades duplicadas", ex.Message);
    }

    // 22. UpdateAsync permite producto no trazable sin unidad
    [Fact]
    public async Task UpdateAsync_ProductoNoTrazable_SinUnidad_Guarda()
    {
        var (producto, cliente) = await SeedBaseAsync(requiereNumeroSerie: false, stock: 5);
        var venta = await SeedVentaConDetalle(producto, cliente);
        var ventaDb = await _context.Ventas.AsNoTracking().FirstAsync(v => v.Id == venta.Id);

        var vm = BuildVentaVM(ventaDb, new List<VentaDetalleViewModel>
        {
            new VentaDetalleViewModel
            {
                ProductoId = producto.Id,
                Cantidad = 2,
                PrecioUnitario = 500m,
                Descuento = 0m,
                Subtotal = 1000m,
                ProductoUnidadId = null
            }
        });

        var result = await _service.UpdateAsync(venta.Id, vm);

        Assert.NotNull(result);
    }

    // 23. UpdateAsync rechaza producto no trazable con unidad informada
    [Fact]
    public async Task UpdateAsync_ProductoNoTrazable_ConUnidad_LanzaExcepcion()
    {
        var (productoNormal, cliente) = await SeedBaseAsync(requiereNumeroSerie: false, stock: 5);
        var (productoTrazable, _) = await SeedBaseAsync(requiereNumeroSerie: true, stock: 5);
        var unidad = await SeedUnidadEnStockAsync(productoTrazable, "SN-UPD-NOTRAZ");
        var venta = await SeedVentaConDetalle(productoNormal, cliente);
        var ventaDb = await _context.Ventas.AsNoTracking().FirstAsync(v => v.Id == venta.Id);

        var vm = BuildVentaVM(ventaDb, new List<VentaDetalleViewModel>
        {
            new VentaDetalleViewModel
            {
                ProductoId = productoNormal.Id,
                Cantidad = 1,
                PrecioUnitario = 500m,
                Subtotal = 500m,
                ProductoUnidadId = unidad.Id  // no trazable no debe tener unidad
            }
        });

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.UpdateAsync(venta.Id, vm));

        // La unidad pertenece a productoTrazable, no a productoNormal → falla por pertenencia
        Assert.Contains("no pertenece al producto", ex.Message);
    }

    // =========================================================================
    // Fase 8.2.T — Auditoría cancelación con trazabilidad individual
    // =========================================================================

    // 25. Cancelar venta confirmada → historial tiene movimiento Vendida→EnStock
    //     con OrigenReferencia que contiene el ventaId
    [Fact]
    public async Task CancelarVenta_Confirmada_HistorialTieneMovimientoConVentaId()
    {
        var (producto, cliente) = await SeedBaseAsync(requiereNumeroSerie: true, stock: 5);
        var unidad = await SeedUnidadEnStockAsync(producto, "SN-HIST-CANC-001");
        var venta = await SeedVentaConDetalle(producto, cliente, productoUnidadId: unidad.Id);

        await _service.ConfirmarVentaAsync(venta.Id);
        await _service.CancelarVentaAsync(venta.Id, "Auditoria 8.2.T");

        var historial = await _context.ProductoUnidadMovimientos
            .Where(m => m.ProductoUnidadId == unidad.Id)
            .OrderBy(m => m.FechaCambio)
            .ToListAsync();

        var movCancelacion = historial.Last();
        Assert.Equal(EstadoUnidad.Vendida, movCancelacion.EstadoAnterior);
        Assert.Equal(EstadoUnidad.EnStock, movCancelacion.EstadoNuevo);
        Assert.NotNull(movCancelacion.OrigenReferencia);
        Assert.Contains($"CancelacionVenta:{venta.Id}", movCancelacion.OrigenReferencia);
        Assert.Equal("Auditoria 8.2.T", movCancelacion.Motivo);
    }

    // 26. Cancelar venta confirmada → unidad vuelve a aparecer en ObtenerDisponibles
    [Fact]
    public async Task CancelarVenta_Confirmada_UnidadVuelveADisponibles()
    {
        var (producto, cliente) = await SeedBaseAsync(requiereNumeroSerie: true, stock: 5);
        var unidad = await SeedUnidadEnStockAsync(producto, "SN-DISP-CANC-001");
        var venta = await SeedVentaConDetalle(producto, cliente, productoUnidadId: unidad.Id);

        await _service.ConfirmarVentaAsync(venta.Id);

        var disponiblesTrasfirmar = (await _unidadService.ObtenerDisponiblesPorProductoAsync(producto.Id)).ToList();
        Assert.Empty(disponiblesTrasfirmar);

        await _service.CancelarVentaAsync(venta.Id, "Auditoria disponibles");

        var disponiblesTrasCancel = (await _unidadService.ObtenerDisponiblesPorProductoAsync(producto.Id)).ToList();
        Assert.Single(disponiblesTrasCancel);
        Assert.Equal(unidad.Id, disponiblesTrasCancel[0].Id);
    }

    // 27. Cancelar venta confirmada con dos unidades trazables → ambas vuelven a EnStock
    [Fact]
    public async Task CancelarVenta_Confirmada_DosUnidadesTrazables_AmbasRevertidas()
    {
        var (productoA, cliente) = await SeedBaseAsync(requiereNumeroSerie: true, stock: 5);
        var (productoB, _) = await SeedBaseAsync(requiereNumeroSerie: true, stock: 5);
        var unidadA = await SeedUnidadEnStockAsync(productoA, "SN-MULTI-A");
        var unidadB = await SeedUnidadEnStockAsync(productoB, "SN-MULTI-B");

        var n = Interlocked.Increment(ref _counter).ToString();
        var venta = new Venta
        {
            ClienteId = cliente.Id,
            Numero = $"VMUL{n}",
            Estado = EstadoVenta.Presupuesto,
            TipoPago = TipoPago.Efectivo,
            Total = 1_000m,
            IsDeleted = false
        };
        _context.Ventas.Add(venta);
        await _context.SaveChangesAsync();

        var detalleA = new VentaDetalle
        {
            VentaId = venta.Id, ProductoId = productoA.Id,
            Cantidad = 1, PrecioUnitario = 500m, Subtotal = 500m,
            ProductoUnidadId = unidadA.Id, IsDeleted = false
        };
        var detalleB = new VentaDetalle
        {
            VentaId = venta.Id, ProductoId = productoB.Id,
            Cantidad = 1, PrecioUnitario = 500m, Subtotal = 500m,
            ProductoUnidadId = unidadB.Id, IsDeleted = false
        };
        _context.VentaDetalles.AddRange(detalleA, detalleB);
        await _context.SaveChangesAsync();

        await _service.ConfirmarVentaAsync(venta.Id);

        var uA = await _context.ProductoUnidades.AsNoTracking().FirstAsync(u => u.Id == unidadA.Id);
        var uB = await _context.ProductoUnidades.AsNoTracking().FirstAsync(u => u.Id == unidadB.Id);
        Assert.Equal(EstadoUnidad.Vendida, uA.Estado);
        Assert.Equal(EstadoUnidad.Vendida, uB.Estado);

        await _service.CancelarVentaAsync(venta.Id, "Multi cancelacion");

        uA = await _context.ProductoUnidades.AsNoTracking().FirstAsync(u => u.Id == unidadA.Id);
        uB = await _context.ProductoUnidades.AsNoTracking().FirstAsync(u => u.Id == unidadB.Id);
        Assert.Equal(EstadoUnidad.EnStock, uA.Estado);
        Assert.Equal(EstadoUnidad.EnStock, uB.Estado);
        Assert.Null(uA.VentaDetalleId);
        Assert.Null(uB.VentaDetalleId);
        Assert.Null(uA.ClienteId);
        Assert.Null(uB.ClienteId);
    }

    // 28. Cancelar venta con mix trazable / no trazable no rompe
    [Fact]
    public async Task CancelarVenta_Confirmada_MixTrazableNoTrazable_NoRompe()
    {
        var (productoTrazable, cliente) = await SeedBaseAsync(requiereNumeroSerie: true, stock: 5);
        var (productoNormal, _) = await SeedBaseAsync(requiereNumeroSerie: false, stock: 5);
        var unidad = await SeedUnidadEnStockAsync(productoTrazable, "SN-MIX-001");

        var n = Interlocked.Increment(ref _counter).ToString();
        var venta = new Venta
        {
            ClienteId = cliente.Id,
            Numero = $"VMIX{n}",
            Estado = EstadoVenta.Presupuesto,
            TipoPago = TipoPago.Efectivo,
            Total = 1_500m,
            IsDeleted = false
        };
        _context.Ventas.Add(venta);
        await _context.SaveChangesAsync();

        var detalleTrazable = new VentaDetalle
        {
            VentaId = venta.Id, ProductoId = productoTrazable.Id,
            Cantidad = 1, PrecioUnitario = 500m, Subtotal = 500m,
            ProductoUnidadId = unidad.Id, IsDeleted = false
        };
        var detalleNormal = new VentaDetalle
        {
            VentaId = venta.Id, ProductoId = productoNormal.Id,
            Cantidad = 2, PrecioUnitario = 500m, Subtotal = 1_000m,
            ProductoUnidadId = null, IsDeleted = false
        };
        _context.VentaDetalles.AddRange(detalleTrazable, detalleNormal);
        await _context.SaveChangesAsync();

        await _service.ConfirmarVentaAsync(venta.Id);

        var resultado = await _service.CancelarVentaAsync(venta.Id, "Mix cancelacion");

        Assert.True(resultado);
        var unidadTras = await _context.ProductoUnidades.AsNoTracking().FirstAsync(u => u.Id == unidad.Id);
        Assert.Equal(EstadoUnidad.EnStock, unidadTras.Estado);
        Assert.Null(unidadTras.VentaDetalleId);
    }

    // 29. Cancelar venta confirmada con unidad → exactamente un movimiento de reversión
    //     (anti-regresión: no se duplica el historial de la unidad)
    [Fact]
    public async Task CancelarVenta_Confirmada_CreaExactamenteUnMovimientoDeReversion()
    {
        var (producto, cliente) = await SeedBaseAsync(requiereNumeroSerie: true, stock: 5);
        var unidad = await SeedUnidadEnStockAsync(producto, "SN-NODUP-001");
        var venta = await SeedVentaConDetalle(producto, cliente, productoUnidadId: unidad.Id);

        await _service.ConfirmarVentaAsync(venta.Id);
        await _service.CancelarVentaAsync(venta.Id, "Anti-duplication test");

        var movimientosEnStock = await _context.ProductoUnidadMovimientos
            .Where(m => m.ProductoUnidadId == unidad.Id
                     && m.EstadoNuevo == EstadoUnidad.EnStock
                     && m.EstadoAnterior == EstadoUnidad.Vendida)
            .ToListAsync();

        Assert.Single(movimientosEnStock);
    }

    // 30. Cancelar venta sin unidades trazables (producto normal) funciona sin tocar unidades
    [Fact]
    public async Task CancelarVenta_Confirmada_SinUnidades_FuncionaSinError()
    {
        var (producto, cliente) = await SeedBaseAsync(requiereNumeroSerie: false, stock: 5);
        var venta = await SeedVentaConDetalle(producto, cliente, productoUnidadId: null);

        await _service.ConfirmarVentaAsync(venta.Id);

        var resultado = await _service.CancelarVentaAsync(venta.Id, "Sin unidades cancelacion");

        Assert.True(resultado);
        var ventaDb = await _context.Ventas.AsNoTracking().FirstAsync(v => v.Id == venta.Id);
        Assert.Equal(EstadoVenta.Cancelada, ventaDb.Estado);
        var unidadesProducto = await _context.ProductoUnidades
            .Where(u => u.ProductoId == producto.Id && !u.IsDeleted)
            .ToListAsync();
        Assert.Empty(unidadesProducto);
    }

    // =========================================================================
    // Fase 8.2.U — Auditoría venta facturada con trazabilidad individual
    // =========================================================================
    // Deuda documentada:
    //   - Cancelar venta Facturada revierte stock y unidades correctamente,
    //     pero la Factura queda sin anular (Anulada=false). La política de
    //     anulación de comprobantes es deuda para una fase de Comprobantes.
    //   - El MovimientoCaja de ingreso no se revierte al cancelar una venta
    //     Facturada. Es deuda para la fase de Caja real.
    // =========================================================================

    private static FacturaViewModel BuildFacturaVm() =>
        new FacturaViewModel { Tipo = TipoFactura.B, FechaEmision = DateTime.UtcNow };

    // 31. CancelarVenta Facturada con unidad → unidad vuelve a EnStock, vínculos limpios
    [Fact]
    public async Task CancelarVenta_Facturada_ConUnidad_RevierteUnidadAEnStock()
    {
        var (producto, cliente) = await SeedBaseAsync(requiereNumeroSerie: true, stock: 5);
        var unidad = await SeedUnidadEnStockAsync(producto, "SN-FACT-CANC-001");
        var venta = await SeedVentaConDetalle(producto, cliente, productoUnidadId: unidad.Id);

        await _service.ConfirmarVentaAsync(venta.Id);
        await _service.FacturarVentaAsync(venta.Id, BuildFacturaVm());

        var ventaFacturada = await _context.Ventas.AsNoTracking().FirstAsync(v => v.Id == venta.Id);
        Assert.Equal(EstadoVenta.Facturada, ventaFacturada.Estado);

        var unidadTrasFacturar = await _context.ProductoUnidades.AsNoTracking().FirstAsync(u => u.Id == unidad.Id);
        Assert.Equal(EstadoUnidad.Vendida, unidadTrasFacturar.Estado);

        var resultado = await _service.CancelarVentaAsync(venta.Id, "Cancelacion facturada 8.2.U");

        Assert.True(resultado);

        var unidadTrasCancel = await _context.ProductoUnidades.AsNoTracking().FirstAsync(u => u.Id == unidad.Id);
        Assert.Equal(EstadoUnidad.EnStock, unidadTrasCancel.Estado);
        Assert.Null(unidadTrasCancel.VentaDetalleId);
        Assert.Null(unidadTrasCancel.ClienteId);
        Assert.Null(unidadTrasCancel.FechaVenta);

        var detalleTrasCancel = await _context.VentaDetalles.AsNoTracking().FirstAsync(d => d.VentaId == venta.Id);
        Assert.Null(detalleTrasCancel.ProductoUnidadId);

        var ventaCancelada = await _context.Ventas.AsNoTracking().FirstAsync(v => v.Id == venta.Id);
        Assert.Equal(EstadoVenta.Cancelada, ventaCancelada.Estado);
    }

    // 32. CancelarVenta Facturada con unidad → historial tiene CancelacionVenta:{ventaId}
    [Fact]
    public async Task CancelarVenta_Facturada_ConUnidad_HistorialTieneMovimientoConVentaId()
    {
        var (producto, cliente) = await SeedBaseAsync(requiereNumeroSerie: true, stock: 5);
        var unidad = await SeedUnidadEnStockAsync(producto, "SN-FACT-HIST-001");
        var venta = await SeedVentaConDetalle(producto, cliente, productoUnidadId: unidad.Id);

        await _service.ConfirmarVentaAsync(venta.Id);
        await _service.FacturarVentaAsync(venta.Id, BuildFacturaVm());
        await _service.CancelarVentaAsync(venta.Id, "Auditoria 8.2.U historial");

        var historial = await _context.ProductoUnidadMovimientos
            .Where(m => m.ProductoUnidadId == unidad.Id)
            .OrderBy(m => m.FechaCambio)
            .ToListAsync();

        var movCancelacion = historial.Last();
        Assert.Equal(EstadoUnidad.Vendida, movCancelacion.EstadoAnterior);
        Assert.Equal(EstadoUnidad.EnStock, movCancelacion.EstadoNuevo);
        Assert.NotNull(movCancelacion.OrigenReferencia);
        Assert.Contains($"CancelacionVenta:{venta.Id}", movCancelacion.OrigenReferencia);
    }

    // 33. CancelarVenta Facturada con unidad → exactamente un movimiento de reversión (anti-dup)
    [Fact]
    public async Task CancelarVenta_Facturada_ConUnidad_ExactamenteUnMovimientoDeReversion()
    {
        var (producto, cliente) = await SeedBaseAsync(requiereNumeroSerie: true, stock: 5);
        var unidad = await SeedUnidadEnStockAsync(producto, "SN-FACT-NODUP-001");
        var venta = await SeedVentaConDetalle(producto, cliente, productoUnidadId: unidad.Id);

        await _service.ConfirmarVentaAsync(venta.Id);
        await _service.FacturarVentaAsync(venta.Id, BuildFacturaVm());
        await _service.CancelarVentaAsync(venta.Id, "Anti-dup facturada");

        var movimientosReversion = await _context.ProductoUnidadMovimientos
            .Where(m => m.ProductoUnidadId == unidad.Id
                     && m.EstadoNuevo == EstadoUnidad.EnStock
                     && m.EstadoAnterior == EstadoUnidad.Vendida)
            .ToListAsync();

        Assert.Single(movimientosReversion);
    }

    // 34. CancelarVenta Facturada con unidad → unidad vuelve a disponibles
    [Fact]
    public async Task CancelarVenta_Facturada_ConUnidad_UnidadVuelveADisponibles()
    {
        var (producto, cliente) = await SeedBaseAsync(requiereNumeroSerie: true, stock: 5);
        var unidad = await SeedUnidadEnStockAsync(producto, "SN-FACT-DISP-001");
        var venta = await SeedVentaConDetalle(producto, cliente, productoUnidadId: unidad.Id);

        await _service.ConfirmarVentaAsync(venta.Id);
        await _service.FacturarVentaAsync(venta.Id, BuildFacturaVm());

        var disponiblesTrasFact = (await _unidadService.ObtenerDisponiblesPorProductoAsync(producto.Id)).ToList();
        Assert.Empty(disponiblesTrasFact);

        await _service.CancelarVentaAsync(venta.Id, "Disp facturada");

        var disponiblesTrasCancel = (await _unidadService.ObtenerDisponiblesPorProductoAsync(producto.Id)).ToList();
        Assert.Single(disponiblesTrasCancel);
        Assert.Equal(unidad.Id, disponiblesTrasCancel[0].Id);
    }

    // 35. CancelarVenta Facturada sin unidad trazable → funciona sin error
    [Fact]
    public async Task CancelarVenta_Facturada_SinUnidad_FuncionaSinError()
    {
        var (producto, cliente) = await SeedBaseAsync(requiereNumeroSerie: false, stock: 5);
        var venta = await SeedVentaConDetalle(producto, cliente, productoUnidadId: null);

        await _service.ConfirmarVentaAsync(venta.Id);
        await _service.FacturarVentaAsync(venta.Id, BuildFacturaVm());

        var resultado = await _service.CancelarVentaAsync(venta.Id, "Sin unidad facturada");

        Assert.True(resultado);
        var ventaDb = await _context.Ventas.AsNoTracking().FirstAsync(v => v.Id == venta.Id);
        Assert.Equal(EstadoVenta.Cancelada, ventaDb.Estado);
    }

    // 36. CancelarVenta Facturada con mix trazable/no trazable → no rompe
    [Fact]
    public async Task CancelarVenta_Facturada_MixTrazableNoTrazable_NoRompe()
    {
        var (productoTrazable, cliente) = await SeedBaseAsync(requiereNumeroSerie: true, stock: 5);
        var (productoNormal, _) = await SeedBaseAsync(requiereNumeroSerie: false, stock: 5);
        var unidad = await SeedUnidadEnStockAsync(productoTrazable, "SN-FACT-MIX-001");

        var n = Interlocked.Increment(ref _counter).ToString();
        var venta = new Venta
        {
            ClienteId = cliente.Id,
            Numero = $"VFMIX{n}",
            Estado = EstadoVenta.Presupuesto,
            TipoPago = TipoPago.Efectivo,
            Total = 1_500m,
            IsDeleted = false
        };
        _context.Ventas.Add(venta);
        await _context.SaveChangesAsync();

        var detalleTrazable = new VentaDetalle
        {
            VentaId = venta.Id, ProductoId = productoTrazable.Id,
            Cantidad = 1, PrecioUnitario = 500m, Subtotal = 500m,
            ProductoUnidadId = unidad.Id, IsDeleted = false
        };
        var detalleNormal = new VentaDetalle
        {
            VentaId = venta.Id, ProductoId = productoNormal.Id,
            Cantidad = 2, PrecioUnitario = 500m, Subtotal = 1_000m,
            ProductoUnidadId = null, IsDeleted = false
        };
        _context.VentaDetalles.AddRange(detalleTrazable, detalleNormal);
        await _context.SaveChangesAsync();

        await _service.ConfirmarVentaAsync(venta.Id);
        await _service.FacturarVentaAsync(venta.Id, BuildFacturaVm());

        var resultado = await _service.CancelarVentaAsync(venta.Id, "Mix facturada");

        Assert.True(resultado);
        var unidadTras = await _context.ProductoUnidades.AsNoTracking().FirstAsync(u => u.Id == unidad.Id);
        Assert.Equal(EstadoUnidad.EnStock, unidadTras.Estado);
        Assert.Null(unidadTras.VentaDetalleId);
    }

    // 37. CancelarVenta Facturada → factura queda anulada (Fase 9.2)
    [Fact]
    public async Task CancelarVenta_Facturada_FacturaQuedaAnulada()
    {
        var (producto, cliente) = await SeedBaseAsync(requiereNumeroSerie: true, stock: 5);
        var unidad = await SeedUnidadEnStockAsync(producto, "SN-FACT-FAC-001");
        var venta = await SeedVentaConDetalle(producto, cliente, productoUnidadId: unidad.Id);

        await _service.ConfirmarVentaAsync(venta.Id);
        await _service.FacturarVentaAsync(venta.Id, BuildFacturaVm());

        await _service.CancelarVentaAsync(venta.Id, "Comprobante 9.2");

        var facturaTrasCancel = await _context.Facturas
            .AsNoTracking()
            .FirstOrDefaultAsync(f => f.VentaId == venta.Id && !f.IsDeleted);
        Assert.NotNull(facturaTrasCancel);
        Assert.True(facturaTrasCancel!.Anulada);

        // La unidad también se revirtió correctamente
        var unidadTras = await _context.ProductoUnidades.AsNoTracking().FirstAsync(u => u.Id == unidad.Id);
        Assert.Equal(EstadoUnidad.EnStock, unidadTras.Estado);
    }

    // 38. CancelarVenta Facturada → factura anulada tiene FechaAnulacion
    [Fact]
    public async Task CancelarVenta_Facturada_FacturaAnuladaTieneFechaAnulacion()
    {
        var (producto, cliente) = await SeedBaseAsync(requiereNumeroSerie: false, stock: 5);
        var venta = await SeedVentaConDetalle(producto, cliente, productoUnidadId: null);

        await _service.ConfirmarVentaAsync(venta.Id);
        await _service.FacturarVentaAsync(venta.Id, BuildFacturaVm());

        await _service.CancelarVentaAsync(venta.Id, "Test fecha anulacion");

        var factura = await _context.Facturas
            .AsNoTracking()
            .FirstOrDefaultAsync(f => f.VentaId == venta.Id && !f.IsDeleted);
        Assert.NotNull(factura);
        Assert.NotNull(factura!.FechaAnulacion);
    }

    // 39. CancelarVenta Facturada → factura anulada tiene MotivoAnulacion con "Venta cancelada: {motivo}"
    [Fact]
    public async Task CancelarVenta_Facturada_FacturaAnuladaTieneMotivoAnulacion()
    {
        var (producto, cliente) = await SeedBaseAsync(requiereNumeroSerie: false, stock: 5);
        var venta = await SeedVentaConDetalle(producto, cliente, productoUnidadId: null);

        await _service.ConfirmarVentaAsync(venta.Id);
        await _service.FacturarVentaAsync(venta.Id, BuildFacturaVm());

        const string motivoCancelacion = "Devolucion cliente";
        await _service.CancelarVentaAsync(venta.Id, motivoCancelacion);

        var factura = await _context.Facturas
            .AsNoTracking()
            .FirstOrDefaultAsync(f => f.VentaId == venta.Id && !f.IsDeleted);
        Assert.NotNull(factura);
        Assert.Equal($"Venta cancelada: {motivoCancelacion}", factura!.MotivoAnulacion);
    }

    // 40. CancelarVenta Facturada → venta termina en Cancelada, no en Confirmada
    [Fact]
    public async Task CancelarVenta_Facturada_VentaTerminaEnCancelada_NoEnConfirmada()
    {
        var (producto, cliente) = await SeedBaseAsync(requiereNumeroSerie: false, stock: 5);
        var venta = await SeedVentaConDetalle(producto, cliente, productoUnidadId: null);

        await _service.ConfirmarVentaAsync(venta.Id);
        await _service.FacturarVentaAsync(venta.Id, BuildFacturaVm());

        await _service.CancelarVentaAsync(venta.Id, "Verificar estado final");

        var ventaDb = await _context.Ventas.AsNoTracking().FirstAsync(v => v.Id == venta.Id);
        Assert.Equal(EstadoVenta.Cancelada, ventaDb.Estado);
        Assert.NotEqual(EstadoVenta.Confirmada, ventaDb.Estado);
    }

    // 41. CancelarVenta Confirmada (sin factura) → no intenta anular factura, no rompe
    [Fact]
    public async Task CancelarVenta_Confirmada_SinFactura_NoIntentaAnularNada()
    {
        var (producto, cliente) = await SeedBaseAsync(requiereNumeroSerie: false, stock: 5);
        var venta = await SeedVentaConDetalle(producto, cliente, productoUnidadId: null);

        await _service.ConfirmarVentaAsync(venta.Id);

        var resultado = await _service.CancelarVentaAsync(venta.Id, "Cancelar confirmada");

        Assert.True(resultado);
        var ventaDb = await _context.Ventas.AsNoTracking().FirstAsync(v => v.Id == venta.Id);
        Assert.Equal(EstadoVenta.Cancelada, ventaDb.Estado);
        var facturas = await _context.Facturas.AsNoTracking().Where(f => f.VentaId == venta.Id).ToListAsync();
        Assert.Empty(facturas);
    }

    // =========================================================================
    // Diagnóstico StockActual vs UnidadesEnStock
    // Escenario: StockActual > ProductoUnidades.EnStock para producto trazable.
    // Estos tests documentan que el sistema usa EnStock (unidades físicas), no
    // StockActual, como autoridad para ventas trazables.
    // =========================================================================

    // 42. StockActual mayor que EnStock: venta con unidad física válida es permitida.
    //     El stock agregado no bloquea ni habilita la venta — solo la unidad física cuenta.
    [Fact]
    public async Task ConfirmarVenta_ProductoTrazable_StockMayorAUnidades_PermiteVenderUnidadSeleccionada()
    {
        // Arrange: StockActual=5, pero solo 4 unidades físicas EnStock
        var (producto, cliente) = await SeedBaseAsync(requiereNumeroSerie: true, stock: 5);
        var unidadValida = await SeedUnidadEnStockAsync(producto, "SN-STOCKMAY-001");
        await SeedUnidadEnStockAsync(producto, "SN-STOCKMAY-002");
        await SeedUnidadEnStockAsync(producto, "SN-STOCKMAY-003");
        await SeedUnidadEnStockAsync(producto, "SN-STOCKMAY-004");
        // La diferencia StockActual(5) vs EnStock(4) no debe impedir vender una unidad física válida

        var venta = await SeedVentaConDetalle(producto, cliente, productoUnidadId: unidadValida.Id);

        // Act + Assert: debe confirmarse sin error
        await _service.ConfirmarVentaAsync(venta.Id);

        var unidadActualizada = await _context.ProductoUnidades.AsNoTracking().FirstAsync(u => u.Id == unidadValida.Id);
        Assert.Equal(EstadoUnidad.Vendida, unidadActualizada.Estado);
    }

    // 43. StockActual alto, sin unidades físicas: el stock agregado no habilita venta trazable.
    //     Aunque StockActual=5, sin ProductoUnidadId la venta es bloqueada.
    [Fact]
    public async Task ConfirmarVenta_ProductoTrazable_StockAltoSinUnidadFisica_BloqueaVenta()
    {
        // Arrange: StockActual=5, pero 0 ProductoUnidades creadas — no existe unidad física
        var (producto, cliente) = await SeedBaseAsync(requiereNumeroSerie: true, stock: 5);
        // No se crea ninguna ProductoUnidad — el StockActual no es sustituto de unidad física

        var venta = await SeedVentaConDetalle(producto, cliente, productoUnidadId: null);

        // Act + Assert: debe bloquearse; StockActual no autoriza la venta trazable
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.ConfirmarVentaAsync(venta.Id));

        Assert.Contains("requiere unidad física", ex.Message);
    }

    // =========================================================================
    // Fase 2A — Stock no trazado y venta flexible
    // =========================================================================

    // 44. Producto flexible sin unidades físicas: stockNoTrazado > 0 → permite venta
    [Fact]
    public async Task ConfirmarVenta_ProductoFlexible_SinUnidades_StockNoTrazadoPositivo_Permite()
    {
        // stock=5, 0 unidades físicas → stockNoTrazado=5
        var (producto, cliente) = await SeedBaseAsync(requiereNumeroSerie: false, stock: 5);
        var venta = await SeedVentaConDetalle(producto, cliente, cantidad: 1, productoUnidadId: null);

        await _service.ConfirmarVentaAsync(venta.Id);

        var ventaDb = await _context.Ventas.AsNoTracking().FirstAsync(v => v.Id == venta.Id);
        Assert.Equal(EstadoVenta.Confirmada, ventaDb.Estado);
    }

    // 45. Producto flexible con TODAS unidades físicas en EnStock: stockNoTrazado=0 → bloquea sin unidad
    [Fact]
    public async Task ConfirmarVenta_ProductoFlexible_TodasUnidadesFisicas_StockNoTrazadoCero_Bloquea()
    {
        // stock=2, 2 unidades físicas en EnStock → stockNoTrazado=0
        var (producto, cliente) = await SeedBaseAsync(requiereNumeroSerie: false, stock: 2);
        await SeedUnidadEnStockAsync(producto, "SN-NT-A");
        await SeedUnidadEnStockAsync(producto, "SN-NT-B");
        var venta = await SeedVentaConDetalle(producto, cliente, cantidad: 1, productoUnidadId: null);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.ConfirmarVentaAsync(venta.Id));

        Assert.Contains("No hay stock no trazado suficiente", ex.Message);
    }

    // 46. Producto flexible con unidad física propia → permite venta y marca unidad Vendida
    [Fact]
    public async Task ConfirmarVenta_ProductoFlexible_ConUnidadFisicaPropia_MarcaVendida()
    {
        var (producto, cliente) = await SeedBaseAsync(requiereNumeroSerie: false, stock: 5);
        var unidad = await SeedUnidadEnStockAsync(producto, "SN-FLEX-VEND");
        var venta = await SeedVentaConDetalle(producto, cliente, productoUnidadId: unidad.Id);

        await _service.ConfirmarVentaAsync(venta.Id);

        var unidadTras = await _context.ProductoUnidades.AsNoTracking().FirstAsync(u => u.Id == unidad.Id);
        Assert.Equal(EstadoUnidad.Vendida, unidadTras.Estado);
        Assert.NotNull(unidadTras.FechaVenta);
    }

    // 47. Venta desde stock no trazado: no toca ninguna ProductoUnidad existente
    [Fact]
    public async Task ConfirmarVenta_StockNoTrazado_NoMarcaUnidadFisicaExistente()
    {
        // stock=5, 1 unidad física en EnStock → stockNoTrazado=4
        var (producto, cliente) = await SeedBaseAsync(requiereNumeroSerie: false, stock: 5);
        var unidadFisica = await SeedUnidadEnStockAsync(producto, "SN-NT-NOTOCAR");
        // Venta desde stock no trazado (sin ProductoUnidadId)
        var venta = await SeedVentaConDetalle(producto, cliente, cantidad: 1, productoUnidadId: null);

        await _service.ConfirmarVentaAsync(venta.Id);

        var unidadTras = await _context.ProductoUnidades.AsNoTracking().FirstAsync(u => u.Id == unidadFisica.Id);
        Assert.Equal(EstadoUnidad.EnStock, unidadTras.Estado);
        Assert.Null(unidadTras.FechaVenta);
    }

    // 24. Edit (cambio de unidad) + ConfirmarVenta: la nueva unidad queda Vendida,
    //     la unidad anterior queda EnStock intacta (Fase 8.2.S Caso 2).
    [Fact]
    public async Task UpdateAsync_CambiaUnidad_LuegoConfirmar_NuevaUnidadVendidaViejaEnStock()
    {
        var (producto, cliente) = await SeedBaseAsync(requiereNumeroSerie: true, stock: 10);
        var unidadA = await SeedUnidadEnStockAsync(producto, "SN-CASO2-A");
        var unidadB = await SeedUnidadEnStockAsync(producto, "SN-CASO2-B");

        // Venta inicial con unidad A
        var venta = await SeedVentaConDetalle(producto, cliente, productoUnidadId: unidadA.Id);
        var ventaDb = await _context.Ventas.AsNoTracking().FirstAsync(v => v.Id == venta.Id);

        // Editar: cambiar a unidad B
        var vm = BuildVentaVM(ventaDb, new List<VentaDetalleViewModel>
        {
            new VentaDetalleViewModel
            {
                ProductoId = producto.Id,
                Cantidad = 1,
                PrecioUnitario = 500m,
                Descuento = 0m,
                Subtotal = 500m,
                ProductoUnidadId = unidadB.Id
            }
        });

        var resultado = await _service.UpdateAsync(venta.Id, vm);
        Assert.NotNull(resultado);

        // Confirmar la venta editada
        await _service.ConfirmarVentaAsync(venta.Id);

        // La unidad nueva (B) debe quedar Vendida
        var unidadBActualizada = await _context.ProductoUnidades.AsNoTracking().FirstAsync(u => u.Id == unidadB.Id);
        Assert.Equal(EstadoUnidad.Vendida, unidadBActualizada.Estado);

        // La unidad anterior (A) debe seguir EnStock (nunca fue marcada)
        var unidadAActualizada = await _context.ProductoUnidades.AsNoTracking().FirstAsync(u => u.Id == unidadA.Id);
        Assert.Equal(EstadoUnidad.EnStock, unidadAActualizada.Estado);
    }

    // 22. UpdateAsync con una unidad que ya está en otra venta: dice cuál es, no el error de la base
    [Fact]
    public async Task UpdateAsync_UnidadYaEnOtraVenta_DiceCualEs()
    {
        var (producto, cliente) = await SeedBaseAsync(requiereNumeroSerie: true, stock: 5);
        var ocupada = await SeedUnidadEnStockAsync(producto, "SN-UPD-OCUPADA");
        await SeedVentaConDetalle(producto, cliente, productoUnidadId: ocupada.Id);
        var propia = await SeedUnidadEnStockAsync(producto, "SN-UPD-PROPIA");
        var venta = await SeedVentaConDetalle(producto, cliente, productoUnidadId: propia.Id);
        var ventaDb = await _context.Ventas.AsNoTracking().FirstAsync(v => v.Id == venta.Id);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.UpdateAsync(venta.Id, BuildVentaVM(ventaDb,
        [
            new() { ProductoId = producto.Id, Cantidad = 1, PrecioUnitario = 500m, Subtotal = 500m, ProductoUnidadId = ocupada.Id }
        ])));

        Assert.Equal($"La unidad '{ocupada.CodigoInternoUnidad}' ya está en otra venta. Quitá la línea y elegí otra unidad.", ex.Message);
        Assert.Equal(propia.Id, await _context.VentaDetalles.AsNoTracking()
            .Where(d => d.VentaId == venta.Id && !d.IsDeleted).Select(d => d.ProductoUnidadId).SingleAsync());
    }

    // 23. Eliminar una venta sin confirmar suelta su unidad: antes quedaba ocupada para siempre y ninguna venta podía volver a llevarla.
    [Theory]
    [InlineData(EstadoVenta.Cotizacion)]
    [InlineData(EstadoVenta.Presupuesto)]
    public async Task Delete_VentaSinConfirmar_LiberaLaUnidad_YSePuedeVender(EstadoVenta estado)
    {
        var (producto, cliente) = await SeedBaseAsync(requiereNumeroSerie: true, stock: 5);
        var unidad = await SeedUnidadEnStockAsync(producto, "SN-DEL-" + estado);
        var movimientosDeUnidad = await _context.ProductoUnidadMovimientos.CountAsync(m => m.ProductoUnidadId == unidad.Id);
        var eliminada = await SeedVentaConDetalle(producto, cliente, productoUnidadId: unidad.Id, estado: estado);

        Assert.True(await _service.DeleteAsync(eliminada.Id));

        Assert.True((await _context.Ventas.AsNoTracking().FirstAsync(v => v.Id == eliminada.Id)).IsDeleted);
        Assert.False(await _context.VentaDetalles.AnyAsync(d => d.ProductoUnidadId == unidad.Id && !d.IsDeleted));
        // Nunca se había vendido: ni la unidad ni el stock tienen nada que revertir.
        Assert.Equal(EstadoUnidad.EnStock, (await _context.ProductoUnidades.AsNoTracking().FirstAsync(u => u.Id == unidad.Id)).Estado);
        Assert.Equal(movimientosDeUnidad, await _context.ProductoUnidadMovimientos.CountAsync(m => m.ProductoUnidadId == unidad.Id));
        Assert.Equal(5, (await _context.Productos.AsNoTracking().FirstAsync(p => p.Id == producto.Id)).StockActual);

        var nueva = await SeedVentaConDetalle(producto, cliente, productoUnidadId: unidad.Id);
        Assert.True(await _service.ConfirmarVentaAsync(nueva.Id));
        var vendida = await _context.ProductoUnidades.AsNoTracking().FirstAsync(u => u.Id == unidad.Id);
        Assert.Equal((EstadoUnidad.Vendida, nueva.Id), (vendida.Estado, await _context.VentaDetalles.Where(d => d.Id == vendida.VentaDetalleId).Select(d => d.VentaId).SingleAsync()));
    }

    // 23b. Venta convertida desde una cotización con la regla anterior al cierre 2026-12-15 (la conversión marcaba la unidad Vendida aunque la
    // venta quedara sin confirmar; hoy la marca la confirmación): eliminarla la devuelve a stock. El estado se siembra directamente.
    [Fact]
    public async Task Delete_VentaConUnidadYaMarcadaVendida_LaDevuelveAStock()
    {
        var (producto, cliente) = await SeedBaseAsync(requiereNumeroSerie: true, stock: 5);
        var unidad = await SeedUnidadEnStockAsync(producto, "SN-DEL-CONV");
        var convertida = await SeedVentaConDetalle(producto, cliente, productoUnidadId: unidad.Id, estado: EstadoVenta.Cotizacion);
        var detalleId = await _context.VentaDetalles.Where(d => d.VentaId == convertida.Id).Select(d => d.Id).SingleAsync();
        await _unidadService.MarcarVendidaAsync(unidad.Id, detalleId, cliente.Id);

        Assert.True(await _service.DeleteAsync(convertida.Id));

        var libre = await _context.ProductoUnidades.AsNoTracking().FirstAsync(u => u.Id == unidad.Id);
        Assert.Equal((EstadoUnidad.EnStock, null, null, null), (libre.Estado, libre.VentaDetalleId, libre.ClienteId, libre.FechaVenta));
        Assert.Equal(5, (await _context.Productos.AsNoTracking().FirstAsync(p => p.Id == producto.Id)).StockActual);

        var nueva = await SeedVentaConDetalle(producto, cliente, productoUnidadId: unidad.Id);
        Assert.True(await _service.ConfirmarVentaAsync(nueva.Id));
    }

    // 24. Una venta confirmada o cancelada no se elimina, y el intento no toca su unidad.
    [Fact]
    public async Task Delete_VentaConfirmadaOCancelada_SeRechaza_YNoTocaLaUnidad()
    {
        var (producto, cliente) = await SeedBaseAsync(requiereNumeroSerie: true, stock: 5);
        var unidad = await SeedUnidadEnStockAsync(producto, "SN-DEL-CONF");
        var venta = await SeedVentaConDetalle(producto, cliente, productoUnidadId: unidad.Id);
        await _service.ConfirmarVentaAsync(venta.Id);

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.DeleteAsync(venta.Id));

        var vendida = await _context.ProductoUnidades.AsNoTracking().FirstAsync(u => u.Id == unidad.Id);
        var detalle = await _context.VentaDetalles.AsNoTracking().SingleAsync(d => d.VentaId == venta.Id);
        Assert.Equal((EstadoUnidad.Vendida, (int?)detalle.Id, (int?)unidad.Id), (vendida.Estado, vendida.VentaDetalleId, detalle.ProductoUnidadId));
        Assert.False((await _context.Ventas.AsNoTracking().FirstAsync(v => v.Id == venta.Id)).IsDeleted);

        await _service.CancelarVentaAsync(venta.Id, "Test cancelación");
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.DeleteAsync(venta.Id));
        Assert.False((await _context.Ventas.AsNoTracking().FirstAsync(v => v.Id == venta.Id)).IsDeleted);
        Assert.Equal(EstadoUnidad.EnStock, (await _context.ProductoUnidades.AsNoTracking().FirstAsync(u => u.Id == unidad.Id)).Estado);
    }
}
