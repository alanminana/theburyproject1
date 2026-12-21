using TheBuryProject.Models.Enums;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Helpers;

/// <summary>Cuántas ventas hay en cada filtro rápido, con los demás filtros aplicados.</summary>
public sealed record ConteosVentas(int Todas, int PorAutorizar, int PorConfirmar, int PorEntregar);

/// <summary>
/// Filtros rápidos y orden del listado de ventas, sobre el conjunto que ya devolvió el servicio. Solo lectura.
/// </summary>
public static class ListadoVentas
{
    public static bool Pertenece(VentaViewModel venta, VistaVentas vista) => vista switch
    {
        VistaVentas.PorAutorizar => venta.EstadoAutorizacion == EstadoAutorizacionVenta.PendienteAutorizacion,
        // Todo lo empezado y sin confirmar, también lo que espera el plan de crédito o un requisito: nada a medio hacer queda sin filtro.
        VistaVentas.PorConfirmar => venta.Estado is EstadoVenta.Cotizacion or EstadoVenta.Presupuesto
            or EstadoVenta.PendienteRequisitos or EstadoVenta.PendienteFinanciacion,
        VistaVentas.PorEntregar => venta.Envio is { EsTerminal: false } && venta.Estado != EstadoVenta.Cancelada,
        _ => true
    };

    public static ConteosVentas Contar(IReadOnlyCollection<VentaViewModel> ventas) => new(
        ventas.Count,
        ventas.Count(v => Pertenece(v, VistaVentas.PorAutorizar)),
        ventas.Count(v => Pertenece(v, VistaVentas.PorConfirmar)),
        ventas.Count(v => Pertenece(v, VistaVentas.PorEntregar)));

    /// <summary>
    /// Ordena por una columna de <see cref="ColumnasVentas"/>. Sin clave, o con una que no existe, conserva el orden del servicio
    /// (lo más nuevo primero); «Por entregar» va por fecha de entrega.
    /// </summary>
    public static List<VentaViewModel> Preparar(IEnumerable<VentaViewModel> ventas, VentaFilterViewModel filtro)
    {
        var visibles = ventas.Where(v => Pertenece(v, filtro.Vista));
        var descendente = string.Equals(filtro.OrderDirection, "desc", StringComparison.OrdinalIgnoreCase);

        List<VentaViewModel> Por<T>(Func<VentaViewModel, T> clave, IComparer<T>? comparador = null) =>
            (descendente ? visibles.OrderByDescending(clave, comparador) : visibles.OrderBy(clave, comparador)).ToList();

        return filtro.OrderBy?.ToLowerInvariant() switch
        {
            ColumnasVentas.Numero => Por(v => v.Numero, StringComparer.OrdinalIgnoreCase),
            ColumnasVentas.Fecha => Por(v => v.FechaVenta),
            ColumnasVentas.Cliente => Por(v => v.ClienteNombre ?? "", StringComparer.CurrentCultureIgnoreCase),
            ColumnasVentas.Estado => Por(VentaEstadoUi.Texto, StringComparer.CurrentCultureIgnoreCase),
            ColumnasVentas.Pago => Por(v => VentaEstadoUi.FormaDePago(v.TipoPago), StringComparer.CurrentCultureIgnoreCase),
            ColumnasVentas.Entrega => Por(v => v.Envio?.FechaProgramada ?? DateTime.MaxValue),
            ColumnasVentas.Vendedor => Por(v => v.VendedorNombre ?? "", StringComparer.CurrentCultureIgnoreCase),
            ColumnasVentas.Total => Por(v => v.TotalACobrar),
            _ when filtro.Vista == VistaVentas.PorEntregar => visibles.OrderBy(v => v.Envio!.FechaProgramada ?? v.FechaVenta).ToList(),
            _ => visibles.ToList()
        };
    }
}
