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
        _context.ChangeTracker.Clear();
        var antes = await FotoDeOperacionesAsync();
        Assert.Contains(antes, fila => fila.StartsWith("Facturas|", StringComparison.Ordinal));

        await ActivarAsync(1000m);
        Assert.Equal(antes, await FotoDeOperacionesAsync());
        await RevaluarAsync(1100m);
        Assert.Equal(antes, await FotoDeOperacionesAsync());
        await CotizarAsync(1150m);
        Assert.True((await ConfirmarAsync(
            await Conversiones().PrevisualizarAsync(TipoConversionMonetaria.Reversion))).Exitoso);

        Assert.Equal(antes, await FotoDeOperacionesAsync());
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
