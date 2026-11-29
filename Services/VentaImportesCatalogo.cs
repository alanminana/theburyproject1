using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Services;

/// <summary>
/// D-06: distingue, al editar una venta pendiente, un importe que cambió porque cambió el catálogo (hay que
/// confirmarlo) de uno que cambió porque el usuario cambió la venta (no hace falta).
/// <para>
/// Se compara por producto y por servicio, nunca por identificador de línea: la edición borra y recrea todas las líneas,
/// así que quitar y volver a agregar un producto no puede saltear la confirmación.
/// </para>
/// </summary>
internal sealed class VentaImportesCatalogo
{
    private readonly decimal _total;
    private readonly Dictionary<int, (string Nombre, decimal[] Precios)> _productos;
    private readonly Dictionary<(int ProductoId, TipoServicioVenta Tipo), (string Nombre, decimal[] Precios)> _armados;
    private readonly (TipoServicioVenta Tipo, decimal Precio)? _envio;

    private VentaImportesCatalogo(Venta venta)
    {
        _total = venta.Total;
        var lineas = Activas(venta).ToList();
        _productos = lineas
            .GroupBy(d => d.ProductoId)
            .ToDictionary(g => g.Key, g => (Nombre(g.First()), g.Select(d => Redondear(d.PrecioUnitario)).ToArray()));
        _armados = lineas
            .Where(d => d.TipoArmado.HasValue)
            .GroupBy(d => (d.ProductoId, d.TipoArmado!.Value))
            .ToDictionary(g => g.Key, g => (Nombre(g.First()), g.Select(d => Redondear(d.ArmadoPrecioUnitario)).ToArray()));
        // Los envíos anteriores al modelo con tipo tenían importe libre: no salen del catálogo.
        _envio = venta.Envio is { TipoEnvio: { } tipo, IncluidoEnTotal: true, CostoEnvio: { } costo }
            ? (tipo, Redondear(costo))
            : null;
    }

    /// <summary>Se llama con la venta tal como está guardada, antes de tocar sus líneas.</summary>
    public static VentaImportesCatalogo Capturar(Venta venta) => new(venta);

    /// <summary>
    /// Compara con la venta ya recalculada. Devuelve null si ningún precio del catálogo cambió.
    /// La huella cubre todo lo que se está por guardar: confirmar vale para ese resultado y para ningún otro.
    /// </summary>
    public ComparacionImportesViewModel? Comparar(Venta venta, VentaViewModel pedido, decimal importeEnvio)
    {
        var lineas = Activas(venta).ToList();
        var cambios = new List<CambioImporteViewModel>();

        foreach (var linea in lineas.GroupBy(d => d.ProductoId).Select(g => g.First()))
        {
            var nuevo = Redondear(linea.PrecioUnitario);
            if (_productos.TryGetValue(linea.ProductoId, out var previo) && previo.Precios.Any(p => p != nuevo))
                cambios.Add(new("Precio del producto", previo.Nombre, previo.Precios.First(p => p != nuevo), nuevo));
        }

        foreach (var linea in lineas.Where(d => d.TipoArmado.HasValue)
                     .GroupBy(d => (d.ProductoId, d.TipoArmado!.Value)).Select(g => g.First()))
        {
            var nuevo = Redondear(linea.ArmadoPrecioUnitario);
            if (_armados.TryGetValue((linea.ProductoId, linea.TipoArmado!.Value), out var previo)
                && previo.Precios.Any(p => p != nuevo))
                cambios.Add(new("Precio del armado",
                    $"{linea.TipoArmado.Value.NombreVisible()} · {previo.Nombre}",
                    previo.Precios.First(p => p != nuevo), nuevo));
        }

        var tipoEnvio = pedido.TieneEnvio ? pedido.Envio?.TipoEnvio : null;
        if (_envio is { } envio && tipoEnvio == envio.Tipo && envio.Precio != Redondear(importeEnvio))
            cambios.Add(new("Precio del envío", envio.Tipo.NombreVisible(), envio.Precio, Redondear(importeEnvio)));

        return cambios.Count == 0
            ? null
            : new ComparacionImportesViewModel(Huella(venta, pedido, lineas, tipoEnvio, importeEnvio), _total, venta.Total, cambios);
    }

    private static string Huella(
        Venta venta, VentaViewModel pedido, List<VentaDetalle> lineas, TipoServicioVenta? tipoEnvio, decimal importeEnvio)
    {
        var texto = new StringBuilder();
        var tarjeta = venta.DatosTarjeta;
        texto.Append(CultureInfo.InvariantCulture,
            $"{venta.Id}|{Convert.ToBase64String(pedido.RowVersion ?? [])}|{venta.ClienteId}|{(int)pedido.TipoPago}|{venta.Subtotal:0.00}|{venta.IVA:0.00}|{venta.Descuento:0.00}|{venta.AjusteMedioPagoMonto:0.00}|{venta.Total:0.00}|{(int?)tipoEnvio}|{importeEnvio:0.00}");
        texto.Append(CultureInfo.InvariantCulture,
            $"|{(int?)tarjeta?.TipoTarjeta},{tarjeta?.CantidadCuotas},{tarjeta?.RecargoAplicado:0.00}");
        foreach (var linea in lineas
                     .Select(d => string.Create(CultureInfo.InvariantCulture,
                         $"{d.ProductoId},{d.Cantidad},{d.PrecioUnitario:0.00},{d.Descuento:0.00},{d.SubtotalFinal:0.00},{d.PorcentajeIVA:0.00},{d.SubtotalFinalNeto:0.00},{d.SubtotalFinalIVA:0.00},{(int?)d.TipoArmado},{d.ArmadoPrecioUnitario:0.00}"))
                     .Order(StringComparer.Ordinal))
            texto.Append('|').Append(linea);

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(texto.ToString())));
    }

    private static IEnumerable<VentaDetalle> Activas(Venta venta) => venta.Detalles.Where(d => !d.IsDeleted);

    private static string Nombre(VentaDetalle linea) =>
        string.IsNullOrWhiteSpace(linea.ProductoNombreAlMomento) ? $"Producto {linea.ProductoId}" : linea.ProductoNombreAlMomento;

    private static decimal Redondear(decimal importe) => Math.Round(importe, 2, MidpointRounding.AwayFromZero);
}
