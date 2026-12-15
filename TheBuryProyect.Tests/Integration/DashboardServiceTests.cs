using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Tests de integración para DashboardService.
/// Cubren GetDashboardDataAsync: base vacía (todos los KPIs en cero), conteo de clientes,
/// KPIs de ventas (hoy/mes/año/ticket promedio), KPIs de créditos, cuotas vencidas,
/// KPIs de productos (total, stock bajo, valor stock), y listas de detalle.
/// </summary>
public class DashboardServiceTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly AppDbContext _context;
    private readonly DashboardService _service;

    /// <summary>
    /// Fecha comercial (Argentina) real, compartida por <see cref="_service"/> y los helpers de seed
    /// de este archivo. Antes los helpers sembraban con <c>TheBuryProject.Services.RelojComercial.Sistema.InicioDiaComercial</c> (calendario local del
    /// proceso) mientras DashboardService compara contra <c>IRelojComercial.InicioDiaComercial</c>
    /// (día comercial de Argentina, UTC-3 real, resuelto por defecto vía RelojComercial.Sistema): en
    /// un runner Linux en UTC, entre las 00:00 y las 03:00 UTC ambas fechas difieren en un día,
    /// produciendo fallos intermitentes en los KPIs de "hoy"/"mes"/"año". Inyectar el mismo reloj en
    /// ambos lados elimina la dependencia de la zona horaria del host.
    /// </summary>
    private readonly IRelojComercial _reloj = RelojComercial.Sistema;

    public DashboardServiceTests()
    {
        _connection = new SqliteConnection($"DataSource={Guid.NewGuid():N};Mode=Memory;Cache=Shared");
        _connection.Open();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;

        _context = new AppDbContext(options);
        _context.Database.EnsureCreated();

        _service = new DashboardService(_context, NullLogger<DashboardService>.Instance, _reloj);
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    // -------------------------------------------------------------------------
    // Helpers
    // -------------------------------------------------------------------------

    private async Task<Cliente> SeedClienteAsync(bool activo = true)
    {
        var doc = Guid.NewGuid().ToString("N")[..8];
        var cliente = new Cliente
        {
            Nombre = "Test", Apellido = "Cliente",
            TipoDocumento = "DNI", NumeroDocumento = doc,
            Email = $"{doc}@test.com", Activo = activo
        };
        _context.Clientes.Add(cliente);
        await _context.SaveChangesAsync();
        return cliente;
    }

    private async Task<(Categoria, Marca)> SeedCategoriaYMarcaAsync()
    {
        var code = Guid.NewGuid().ToString("N")[..8];
        var cat = new Categoria { Codigo = code, Nombre = "Cat-" + code, Activo = true };
        var marca = new Marca { Codigo = code, Nombre = "Marca-" + code, Activo = true };
        _context.Categorias.Add(cat);
        _context.Marcas.Add(marca);
        await _context.SaveChangesAsync();
        return (cat, marca);
    }

    private async Task<Producto> SeedProductoAsync(
        decimal precioCompra = 10m, decimal precioVenta = 50m,
        decimal stockActual = 5m, decimal stockMinimo = 3m)
    {
        var (cat, marca) = await SeedCategoriaYMarcaAsync();
        var code = Guid.NewGuid().ToString("N")[..8];
        var prod = new Producto
        {
            Codigo = code, Nombre = "Prod-" + code,
            CategoriaId = cat.Id, MarcaId = marca.Id,
            PrecioCompra = precioCompra, PrecioVenta = precioVenta,
            PorcentajeIVA = 21m, StockActual = stockActual,
            StockMinimo = stockMinimo, Activo = true
        };
        _context.Productos.Add(prod);
        await _context.SaveChangesAsync();
        return prod;
    }

    private async Task<Venta> SeedVentaAsync(int clienteId, decimal total = 100m, DateTime? fecha = null)
    {
        var venta = new Venta
        {
            Numero = Guid.NewGuid().ToString("N")[..8],
            ClienteId = clienteId,
            Estado = EstadoVenta.Confirmada,
            TipoPago = TipoPago.Efectivo,
            FechaVenta = TheBuryProject.Services.FechaComercial.AUtc(fecha ?? _reloj.InicioDiaComercial),
            Subtotal = total, Total = total
        };
        _context.Ventas.Add(venta);
        await _context.SaveChangesAsync();
        return venta;
    }

    private async Task<Credito> SeedCreditoActivoAsync(int clienteId,
        decimal totalAPagar = 1000m, decimal saldoPendiente = 500m)
    {
        var credito = new Credito
        {
            Numero = Guid.NewGuid().ToString("N")[..8],
            ClienteId = clienteId,
            Estado = EstadoCredito.Activo,
            TotalAPagar = totalAPagar,
            SaldoPendiente = saldoPendiente,
            CantidadCuotas = 12,
            MontoCuota = totalAPagar / 12
        };
        _context.Creditos.Add(credito);
        await _context.SaveChangesAsync();
        return credito;
    }

    private async Task<VentaDetalle> SeedVentaConDetalleAsync(
        int clienteId, int productoId, int cantidad,
        decimal subtotal, decimal subtotalFinal = 0m,
        DateTime? fechaVenta = null)
    {
        var fecha = fechaVenta ?? _reloj.InicioDiaComercial;
        var venta = new Venta
        {
            Numero = Guid.NewGuid().ToString("N")[..8],
            ClienteId = clienteId,
            Estado = EstadoVenta.Confirmada,
            TipoPago = TipoPago.Efectivo,
            FechaVenta = TheBuryProject.Services.FechaComercial.AUtc(fecha),
            Subtotal = subtotal,
            Total = subtotalFinal > 0m ? subtotalFinal : subtotal,
            Detalles = new List<VentaDetalle>
            {
                new()
                {
                    ProductoId = productoId,
                    Cantidad = cantidad,
                    PrecioUnitario = subtotal / cantidad,
                    Subtotal = subtotal,
                    SubtotalFinal = subtotalFinal
                }
            }
        };
        _context.Ventas.Add(venta);
        await _context.SaveChangesAsync();
        return venta.Detalles.First();
    }

    private int _cuotaCounter = 1;
    private async Task<Cuota> SeedCuotaAsync(int creditoId, EstadoCuota estado,
        DateTime fechaVencimiento, decimal montoTotal = 100m,
        decimal montoPagado = 0m, DateTime? fechaPago = null)
    {
        var cuota = new Cuota
        {
            CreditoId = creditoId,
            NumeroCuota = _cuotaCounter++,
            Estado = estado,
            FechaVencimiento = fechaVencimiento,
            MontoTotal = montoTotal,
            MontoPagado = montoPagado,
            FechaPago = fechaPago
        };
        _context.Cuotas.Add(cuota);
        await _context.SaveChangesAsync();
        return cuota;
    }

    // -------------------------------------------------------------------------
    // Base vacía — todos los KPIs en cero
    // -------------------------------------------------------------------------

    [Fact]
    public async Task GetDashboard_BaseVacia_TodosKPIsEnCero()
    {
        var resultado = await _service.GetDashboardDataAsync();

        Assert.Equal(0, resultado.TotalClientes);
        Assert.Equal(0, resultado.ClientesActivos);
        Assert.Equal(0, resultado.ClientesNuevosMes);
        Assert.Equal(0m, resultado.VentasTotalesHoy);
        Assert.Equal(0m, resultado.VentasTotalesMes);
        Assert.Equal(0, resultado.CantidadVentasMes);
        Assert.Equal(0m, resultado.VentasTotalesAnio);
        Assert.Equal(0m, resultado.TicketPromedio);
        Assert.Equal(0, resultado.CreditosActivos);
        Assert.Equal(0m, resultado.MontoTotalCreditos);
        Assert.Equal(0m, resultado.SaldoPendienteTotal);
        Assert.Equal(0, resultado.CuotasVencidasTotal);
        Assert.Equal(0m, resultado.MontoVencidoTotal);
        Assert.Equal(0, resultado.ProductosTotales);
        Assert.Equal(0, resultado.ProductosStockBajo);
        Assert.Equal(0m, resultado.ValorStockPrecioVenta);
        Assert.Equal(0m, resultado.ValorStockCostoActual);
        Assert.Equal(0m, resultado.ValorTotalStock);
    }

    // -------------------------------------------------------------------------
    // KPIs de clientes
    // -------------------------------------------------------------------------

    [Fact]
    public async Task GetDashboard_ConClientes_KPIsClientes()
    {
        await SeedClienteAsync(activo: true);
        await SeedClienteAsync(activo: true);
        await SeedClienteAsync(activo: false);

        var resultado = await _service.GetDashboardDataAsync();

        Assert.Equal(3, resultado.TotalClientes);
        Assert.Equal(2, resultado.ClientesActivos);
        Assert.Equal(3, resultado.ClientesNuevosMes); // todos creados este mes
    }

    // -------------------------------------------------------------------------
    // KPIs de ventas
    // -------------------------------------------------------------------------

    [Fact]
    public async Task GetDashboard_ConVentasHoy_SumaVentasHoy()
    {
        var cliente = await SeedClienteAsync();

        await SeedVentaAsync(cliente.Id, total: 150m, fecha: _reloj.InicioDiaComercial);
        await SeedVentaAsync(cliente.Id, total: 200m, fecha: _reloj.InicioDiaComercial.AddDays(-1));

        var resultado = await _service.GetDashboardDataAsync();

        Assert.Equal(150m, resultado.VentasTotalesHoy);
    }

    [Fact]
    public async Task GetDashboard_ConVentasMes_SumaVentasMes()
    {
        var cliente = await SeedClienteAsync();
        var inicioMes = new DateTime(_reloj.InicioDiaComercial.Year, _reloj.InicioDiaComercial.Month, 1);

        await SeedVentaAsync(cliente.Id, total: 100m, fecha: inicioMes);
        await SeedVentaAsync(cliente.Id, total: 200m, fecha: _reloj.InicioDiaComercial);

        var resultado = await _service.GetDashboardDataAsync();

        Assert.Equal(300m, resultado.VentasTotalesMes);
        Assert.Equal(2, resultado.CantidadVentasMes);
    }

    [Fact]
    public async Task GetDashboard_TicketPromedio_CalculaCorrectamente()
    {
        var cliente = await SeedClienteAsync();
        var inicioMes = new DateTime(_reloj.InicioDiaComercial.Year, _reloj.InicioDiaComercial.Month, 1);

        await SeedVentaAsync(cliente.Id, total: 100m, fecha: inicioMes);
        await SeedVentaAsync(cliente.Id, total: 200m, fecha: inicioMes.AddDays(1));

        var resultado = await _service.GetDashboardDataAsync();

        Assert.Equal(150m, resultado.TicketPromedio); // (100 + 200) / 2
    }

    [Fact]
    public async Task GetDashboard_VentasFueraDelAnio_NoSeIncluyen()
    {
        var cliente = await SeedClienteAsync();

        await SeedVentaAsync(cliente.Id, total: 999m, fecha: new DateTime(_reloj.InicioDiaComercial.Year - 1, 12, 31));

        var resultado = await _service.GetDashboardDataAsync();

        Assert.Equal(0m, resultado.VentasTotalesAnio);
    }

    // -------------------------------------------------------------------------
    // KPIs de créditos
    // -------------------------------------------------------------------------

    [Fact]
    public async Task GetDashboard_ConCreditosActivos_KPIsCreditos()
    {
        var cliente = await SeedClienteAsync();
        await SeedCreditoActivoAsync(cliente.Id, totalAPagar: 1000m, saldoPendiente: 600m);
        await SeedCreditoActivoAsync(cliente.Id, totalAPagar: 2000m, saldoPendiente: 1500m);

        var resultado = await _service.GetDashboardDataAsync();

        Assert.Equal(2, resultado.CreditosActivos);
        Assert.Equal(3000m, resultado.MontoTotalCreditos);
        Assert.Equal(2100m, resultado.SaldoPendienteTotal);
    }

    // -------------------------------------------------------------------------
    // KPIs de cuotas vencidas
    // -------------------------------------------------------------------------

    [Fact]
    public async Task GetDashboard_ConCuotasVencidas_KPIsCuotasVencidas()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoActivoAsync(cliente.Id);

        // Cuota vencida (pendiente + vencimiento pasado)
        await SeedCuotaAsync(credito.Id, EstadoCuota.Pendiente,
            fechaVencimiento: _reloj.InicioDiaComercial.AddDays(-5), montoTotal: 200m);
        // Cuota no vencida
        await SeedCuotaAsync(credito.Id, EstadoCuota.Pendiente,
            fechaVencimiento: _reloj.InicioDiaComercial.AddDays(5), montoTotal: 200m);

        var resultado = await _service.GetDashboardDataAsync();

        Assert.Equal(1, resultado.CuotasVencidasTotal);
        Assert.Equal(200m, resultado.MontoVencidoTotal);
    }

    // -------------------------------------------------------------------------
    // KPIs de productos
    // -------------------------------------------------------------------------

    [Fact]
    public async Task GetDashboard_ConProductos_KPIsProductos()
    {
        // stock > minimo → no bajo
        await SeedProductoAsync(precioCompra: 40m, precioVenta: 100m, stockActual: 10m, stockMinimo: 5m);
        // stock < minimo → stock bajo
        await SeedProductoAsync(precioCompra: 120m, precioVenta: 200m, stockActual: 2m, stockMinimo: 5m);

        var resultado = await _service.GetDashboardDataAsync();

        Assert.Equal(2, resultado.ProductosTotales);
        Assert.Equal(1, resultado.ProductosStockBajo);
        // ValorStockPrecioVenta = (100 * 10) + (200 * 2) = 1000 + 400 = 1400
        Assert.Equal(1400m, resultado.ValorStockPrecioVenta);
        // ValorStockCostoActual = (40 * 10) + (120 * 2) = 400 + 240 = 640
        Assert.Equal(640m, resultado.ValorStockCostoActual);
        // Alias temporal para compatibilidad: mantiene la semantica previa de precio de venta.
        Assert.Equal(1400m, resultado.ValorTotalStock);
    }

    // -------------------------------------------------------------------------
    // Listas de detalle — solo verifican que no lanzan excepción y retornan listas
    // -------------------------------------------------------------------------

    [Fact]
    public async Task GetDashboard_ListasDetalle_NoLanzanExcepcion()
    {
        var resultado = await _service.GetDashboardDataAsync();

        Assert.NotNull(resultado.VentasUltimos7Dias);
        Assert.NotNull(resultado.VentasUltimos12Meses);
        Assert.NotNull(resultado.ProductosMasVendidos);
        Assert.NotNull(resultado.CreditosPorEstado);
        Assert.NotNull(resultado.CobranzaUltimos6Meses);
        Assert.NotNull(resultado.CuotasProximasVencer);
        Assert.NotNull(resultado.CuotasVencidasLista);
        Assert.NotNull(resultado.OrdenesCompraPendientes);
    }

    [Fact]
    public async Task GetDashboard_VentasUltimos7Dias_ContieneEntradaParaCadaDia()
    {
        var cliente = await SeedClienteAsync();
        await SeedVentaAsync(cliente.Id, total: 50m, fecha: _reloj.InicioDiaComercial);

        var resultado = await _service.GetDashboardDataAsync();

        // Debe haber 8 entradas (hace7Dias..hoy inclusive)
        Assert.Equal(8, resultado.VentasUltimos7Dias.Count);
        // El día de hoy debe sumar 50
        var hoy = resultado.VentasUltimos7Dias.FirstOrDefault(v => v.Fecha == _reloj.InicioDiaComercial);
        Assert.NotNull(hoy);
        Assert.Equal(50m, hoy!.Total);
    }

    // -------------------------------------------------------------------------
    // ProductosMasVendidos — SubtotalFinal con fallback
    // -------------------------------------------------------------------------

    [Fact]
    public async Task GetDashboard_ProductosMasVendidos_UsaSubtotalFinalCuandoExiste()
    {
        var cliente = await SeedClienteAsync();
        var producto = await SeedProductoAsync();
        // Subtotal=200, SubtotalFinal=180 → TotalVendido debe ser 180
        await SeedVentaConDetalleAsync(cliente.Id, producto.Id, cantidad: 2, subtotal: 200m, subtotalFinal: 180m);

        var resultado = await _service.GetDashboardDataAsync();

        Assert.Single(resultado.ProductosMasVendidos);
        Assert.Equal(180m, resultado.ProductosMasVendidos[0].TotalVendido);
    }

    [Fact]
    public async Task GetDashboard_ProductosMasVendidos_FallbackASubtotalSiSubtotalFinalEsCero()
    {
        var cliente = await SeedClienteAsync();
        var producto = await SeedProductoAsync();
        // Subtotal=200, SubtotalFinal=0 → TotalVendido debe caer en Subtotal=200
        await SeedVentaConDetalleAsync(cliente.Id, producto.Id, cantidad: 2, subtotal: 200m, subtotalFinal: 0m);

        var resultado = await _service.GetDashboardDataAsync();

        Assert.Single(resultado.ProductosMasVendidos);
        Assert.Equal(200m, resultado.ProductosMasVendidos[0].TotalVendido);
    }

    // -------------------------------------------------------------------------
    // H4-F1: el dashboard solo cuenta ventas concretadas (mismo criterio que ReporteService)
    // y las cuotas vencidas incluyen los estados que fija el job diario (Vencida/Parcial).
    // -------------------------------------------------------------------------

    [Theory]
    [InlineData(EstadoVenta.Cotizacion)]
    [InlineData(EstadoVenta.Presupuesto)]
    [InlineData(EstadoVenta.Cancelada)]
    [InlineData(EstadoVenta.PendienteRequisitos)]
    [InlineData(EstadoVenta.PendienteFinanciacion)]
    public async Task GetDashboard_VentaNoConcretada_NoSumaEnKpisNiGraficos(EstadoVenta estado)
    {
        var cliente = await SeedClienteAsync();
        var producto = await SeedProductoAsync();
        var concretada = await SeedVentaConDetalleAsync(cliente.Id, producto.Id, cantidad: 1, subtotal: 100m);
        var otra = await SeedVentaConDetalleAsync(cliente.Id, producto.Id, cantidad: 5, subtotal: 900m);
        var venta = await _context.Ventas.FindAsync(otra.VentaId);
        venta!.Estado = estado;
        await _context.SaveChangesAsync();

        var r = await _service.GetDashboardDataAsync();

        Assert.Equal(100m, r.VentasTotalesHoy);
        Assert.Equal(100m, r.VentasTotalesMes);
        Assert.Equal(100m, r.VentasTotalesAnio);
        Assert.Equal(1, r.CantidadVentasMes);
        Assert.Equal(100m, r.TicketPromedio);
        Assert.Equal(100m, r.VentasUltimos7Dias.Sum(d => d.Total));
        Assert.Equal(100m, r.VentasUltimos12Meses.Sum(m => m.Total));
        Assert.Equal(1, r.ProductosMasVendidos.Sum(p => p.Cantidad));
    }

    [Theory]
    [InlineData(EstadoVenta.Facturada)]
    [InlineData(EstadoVenta.Entregada)]
    public async Task GetDashboard_VentaFacturadaOEntregada_SiSuma(EstadoVenta estado)
    {
        var cliente = await SeedClienteAsync();
        var venta = await SeedVentaAsync(cliente.Id, total: 250m);
        venta.Estado = estado;
        await _context.SaveChangesAsync();

        var r = await _service.GetDashboardDataAsync();

        Assert.Equal(250m, r.VentasTotalesHoy);
        Assert.Equal(1, r.CantidadVentasMes);
    }

    [Fact]
    public async Task GetDashboard_CuotasVencidasYParciales_CuentanEnKpiYTasaDeMorosidad()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoActivoAsync(cliente.Id);
        var hoy = _reloj.InicioDiaComercial;

        // Estado que deja el job diario (ActualizarEstadoCuotasAsync) y cuota con pago parcial vencida.
        await SeedCuotaAsync(credito.Id, EstadoCuota.Vencida, hoy.AddDays(-10), montoTotal: 200m);
        await SeedCuotaAsync(credito.Id, EstadoCuota.Parcial, hoy.AddDays(-3), montoTotal: 300m, montoPagado: 100m);
        await SeedCuotaAsync(credito.Id, EstadoCuota.Pendiente, hoy.AddDays(5), montoTotal: 400m);
        // Pagada y cancelada no son deuda.
        await SeedCuotaAsync(credito.Id, EstadoCuota.Pagada, hoy.AddDays(-20), montoTotal: 500m, montoPagado: 500m, fechaPago: hoy.AddDays(-19));
        await SeedCuotaAsync(credito.Id, EstadoCuota.Cancelada, hoy.AddDays(-20), montoTotal: 600m);

        var r = await _service.GetDashboardDataAsync();

        Assert.Equal(2, r.CuotasVencidasTotal);
        Assert.Equal(400m, r.MontoVencidoTotal); // 200 + (300 - 100 ya pagado)
        Assert.Equal(2, r.CuotasVencidasLista.Count);
        Assert.Equal(2m / 3m * 100m, r.TasaMorosidad, 6);
    }

    [Fact]
    public async Task GetDashboard_ActividadReciente_NoMuestraCotizacionesNiCanceladasComoVentaRegistrada()
    {
        var cliente = await SeedClienteAsync();
        var concretada = await SeedVentaAsync(cliente.Id, total: 100m);
        var cotizacion = await SeedVentaAsync(cliente.Id, total: 200m);
        var cancelada = await SeedVentaAsync(cliente.Id, total: 300m);
        (await _context.Ventas.FindAsync(cotizacion.Id))!.Estado = EstadoVenta.Cotizacion;
        (await _context.Ventas.FindAsync(cancelada.Id))!.Estado = EstadoVenta.Cancelada;
        await _context.SaveChangesAsync();

        var r = await _service.GetDashboardDataAsync();

        var ventas = r.ActividadReciente.Where(a => a.Tipo == "venta").ToList();
        Assert.Single(ventas);
        Assert.Contains(concretada.Numero, ventas[0].Detalle);
    }

    // B1: FechaVenta es el instante UTC de la venta. Pasarla a hora comercial antes de compararla con el reloj UTC la atrasaba
    // tres horas («Hace 3 h» para una venta recién hecha) y la ordenaba detrás de clientes y alertas más viejos.
    [Fact]
    public async Task GetDashboard_ActividadReciente_VentaRecienHechaEsLaMasNuevaYNoAtrasaTresHoras()
    {
        var ahora = DateTime.UtcNow;
        var cliente = await SeedClienteCreadoAsync(ahora.AddMinutes(-30));
        var producto = await SeedProductoAsync();
        _context.AlertasStock.Add(new AlertaStock
        {
            ProductoId = producto.Id, Tipo = TipoAlertaStock.StockBajo, Prioridad = PrioridadAlerta.Media, Estado = EstadoAlerta.Pendiente,
            Mensaje = "Stock bajo", StockActual = 1m, StockMinimo = 5m, FechaAlerta = ahora.AddHours(-2)
        });
        var venta = new Venta
        {
            Numero = "V-RECIEN", ClienteId = cliente.Id, Estado = EstadoVenta.Confirmada, TipoPago = TipoPago.Efectivo,
            FechaVenta = ahora.AddSeconds(-90), Subtotal = 100m, Total = 100m
        };
        _context.Ventas.Add(venta);
        await _context.SaveChangesAsync();

        var r = await _service.GetDashboardDataAsync();

        Assert.Equal(
            new[] { ("venta", "Hace 1 min"), ("cliente", "Hace 30 min"), ("stock", "Hace 2 h") },
            r.ActividadReciente.Select(a => (a.Tipo, a.TiempoRelativo)).ToArray());
        Assert.Equal(venta.FechaVenta, r.ActividadReciente[0].Fecha); // instante UTC, como se guarda
    }

    [Fact]
    public async Task GetDashboard_ActividadReciente_VentaDeHaceMasDeUnMesMuestraSuDiaComercial()
    {
        // 04:30 UTC es la 01:30 del mismo día en Argentina. Convertida dos veces (a hora comercial y otra vez al mostrarla) caía en el
        // día anterior.
        var instante = DateTime.SpecifyKind(DateTime.UtcNow.Date.AddDays(-45).AddHours(4).AddMinutes(30), DateTimeKind.Utc);
        var cliente = await SeedClienteCreadoAsync(instante.AddDays(-1));
        _context.Ventas.Add(new Venta
        {
            Numero = "V-VIEJA", ClienteId = cliente.Id, Estado = EstadoVenta.Confirmada, TipoPago = TipoPago.Efectivo,
            FechaVenta = instante, Subtotal = 100m, Total = 100m
        });
        await _context.SaveChangesAsync();

        var r = await _service.GetDashboardDataAsync();

        var esperado = TheBuryProject.Services.FechaComercial.AComercial(instante)
            .ToString("dd MMM", System.Globalization.CultureInfo.GetCultureInfo("es-AR"));
        Assert.Equal(esperado, Assert.Single(r.ActividadReciente, a => a.Tipo == "venta").TiempoRelativo);
    }

    /// <summary>Alta de cliente con un instante de creación dado (al modificarla después, la auditoría no deja cambiar CreatedAt).</summary>
    private async Task<Cliente> SeedClienteCreadoAsync(DateTime creadoUtc)
    {
        var doc = Guid.NewGuid().ToString("N")[..8];
        var cliente = new Cliente
        {
            Nombre = "Test", Apellido = "Cliente", TipoDocumento = "DNI", NumeroDocumento = doc,
            Email = $"{doc}@test.com", Activo = true, CreatedAt = creadoUtc
        };
        _context.Clientes.Add(cliente);
        await _context.SaveChangesAsync();
        return cliente;
    }
}
