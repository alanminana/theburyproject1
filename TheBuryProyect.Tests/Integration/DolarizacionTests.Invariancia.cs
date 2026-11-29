using Microsoft.EntityFrameworkCore;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Tests.Integration;

public sealed partial class DolarizacionTests
{
    /// <summary>
    /// Lo único que una conversión puede escribir: precios y referencias, su estado y su rastro. Todo lo demás (ventas,
    /// líneas, facturas, notas de crédito, devoluciones, caja, créditos, cotizaciones, stock...) queda byte por byte
    /// (D-14 y consistencia fiscal). Una tabla nueva queda protegida sin tocar esta prueba.
    /// </summary>
    private static readonly HashSet<string> TablasDeLaConversion = new(StringComparer.OrdinalIgnoreCase)
    {
        "Productos", "ProductosPrecios", "ServiciosVentaPrecios", "ConfiguracionesMoneda", "CotizacionesDolar",
        "ConversionesMonetarias", "ConversionesMonetariasItems", "SeguridadEventosAuditoria", "Notificaciones"
    };

    [Fact]
    public async Task Conversiones_NoModificanOperacionesNiComprobantes()
    {
        var detalleId = await SembrarVentaAsync(costo: 70_000m);
        var ventaId = (await _context.VentaDetalles.AsNoTracking().SingleAsync(d => d.Id == detalleId)).VentaId;
        _context.Facturas.Add(new Factura
        {
            VentaId = ventaId, Numero = "B-0001-00000001", Tipo = TipoFactura.B, Subtotal = 82_644.63m,
            IVA = 17_355.37m, Total = 100_000m
        });
        await _context.SaveChangesAsync();
        await SembrarOperacionesFinancierasAsync(ventaId);
        _context.ChangeTracker.Clear();
        var antes = await FotoDeOperacionesAsync();
        // Una tabla vacía no demostraría nada: cada tipo de operación tiene que tener filas.
        Assert.All(
            new[] { "Ventas", "VentaDetalles", "Facturas", "Creditos", "Cuotas", "Cotizaciones", "CotizacionDetalles",
                "Devoluciones", "DevolucionDetalles", "MovimientosStock" },
            tabla => Assert.Contains(antes, fila => fila.StartsWith(tabla + "|", StringComparison.Ordinal)));

        await ActivarAsync(1000m);
        Assert.Equal(antes, await FotoDeOperacionesAsync());
        await RevaluarAsync(1100m);
        Assert.Equal(antes, await FotoDeOperacionesAsync());
        await CotizarAsync(1150m);
        Assert.True((await ConfirmarAsync(
            await Conversiones().PrevisualizarAsync(TipoConversionMonetaria.Reversion))).Exitoso);

        Assert.Equal(antes, await FotoDeOperacionesAsync());
    }

    /// <summary>Crédito con cuotas fijas en pesos, cotización, devolución y movimiento de stock anteriores.</summary>
    private async Task SembrarOperacionesFinancierasAsync(int ventaId)
    {
        var clienteId = (await _context.Ventas.AsNoTracking().SingleAsync(v => v.Id == ventaId)).ClienteId!.Value;
        var credito = new Credito
        {
            ClienteId = clienteId, Numero = "CRE-1", MontoSolicitado = 90_000m, MontoAprobado = 90_000m,
            TasaInteres = 5m, CantidadCuotas = 3, MontoCuota = 33_000m, TotalAPagar = 99_000m, SaldoPendiente = 99_000m
        };
        credito.Cuotas = Enumerable.Range(1, 3).Select(n => new Cuota
        {
            NumeroCuota = n, MontoCapital = 30_000m, MontoInteres = 3_000m, MontoTotal = 33_000m,
            FechaVencimiento = DateTime.UtcNow.AddMonths(n)
        }).ToList();
        _context.Creditos.Add(credito);
        _context.Cotizaciones.Add(new Cotizacion
        {
            Numero = "COT-1", Fecha = DateTime.UtcNow, ClienteId = clienteId, Subtotal = 100_000m, TotalBase = 100_000m,
            Detalles =
            {
                new CotizacionDetalle
                {
                    ProductoId = _productoId, CodigoProductoSnapshot = "A1", NombreProductoSnapshot = "Producto uno",
                    Cantidad = 1, PrecioUnitarioSnapshot = 100_000m, Subtotal = 100_000m
                }
            }
        });
        _context.Devoluciones.Add(new Devolucion
        {
            VentaId = ventaId, ClienteId = clienteId, NumeroDevolucion = "DEV-1", Descripcion = "prueba",
            TotalDevolucion = 100_000m, Estado = EstadoDevolucion.Completada,
            Detalles = { new DevolucionDetalle { ProductoId = _productoId, Cantidad = 1, PrecioUnitario = 100_000m, Subtotal = 100_000m } }
        });
        _context.MovimientosStock.Add(new MovimientoStock
        {
            ProductoId = _productoId, Tipo = TipoMovimiento.Salida, Cantidad = 1, StockAnterior = 1, StockNuevo = 0,
            CostoUnitarioAlMomento = 70_000m, CostoTotalAlMomento = 70_000m, FuenteCosto = "VentaDetalleSnapshot"
        });
        await _context.SaveChangesAsync();
    }

    private async Task<List<string>> FotoDeOperacionesAsync()
    {
        var tablas = new List<string>();
        await using (var consulta = _connection.CreateCommand())
        {
            consulta.CommandText = "SELECT name FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%'";
            await using var lector = await consulta.ExecuteReaderAsync();
            while (await lector.ReadAsync())
                tablas.Add(lector.GetString(0));
        }

        var filas = new List<string>();
        foreach (var tabla in tablas.Where(t => !TablasDeLaConversion.Contains(t)).Order(StringComparer.Ordinal))
        {
            await using var consulta = _connection.CreateCommand();
            consulta.CommandText = $"SELECT * FROM \"{tabla}\" ORDER BY 1";
            await using var lector = await consulta.ExecuteReaderAsync();
            while (await lector.ReadAsync())
            {
                var valores = Enumerable.Range(0, lector.FieldCount)
                    .Select(i => lector.GetValue(i) is byte[] bytes ? Convert.ToHexString(bytes) : $"{lector.GetValue(i)}");
                filas.Add(tabla + "|" + string.Join('|', valores));
            }
        }

        return filas;
    }
}
