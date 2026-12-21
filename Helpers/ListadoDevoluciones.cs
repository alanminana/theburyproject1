using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Helpers;

/// <summary>
/// Filtros rápidos y orden de las dos tablas de Devoluciones, sobre lo que ya devolvió el servicio. Solo lectura. El contador y el
/// filtro usan la misma condición, y la de las garantías es la misma que su pastilla.
/// </summary>
public static class ListadoDevoluciones
{
    // ---------------------------------------------------------------- Devoluciones
    public static bool Pertenece(Devolucion devolucion, VistaDevoluciones vista) => vista switch
    {
        VistaDevoluciones.PorAprobar => devolucion.Estado is EstadoDevolucion.Pendiente or EstadoDevolucion.EnRevision,
        VistaDevoluciones.PorCompletar => devolucion.Estado == EstadoDevolucion.Aprobada,
        VistaDevoluciones.Terminadas => devolucion.Estado == EstadoDevolucion.Completada,
        _ => true
    };

    /// <summary>Sin una columna conocida conserva el orden del servicio: lo más nuevo primero.</summary>
    public static List<Devolucion> Ordenar(IEnumerable<Devolucion> devoluciones, string? columna, bool descendente)
    {
        List<Devolucion> Por<T>(Func<Devolucion, T> clave, IComparer<T>? comparador = null) => Aplicar(devoluciones, clave, descendente, comparador);

        return columna switch
        {
            ColumnasDevoluciones.Numero => Por(d => d.NumeroDevolucion, StringComparer.OrdinalIgnoreCase),
            ColumnasDevoluciones.Fecha => Por(d => d.FechaDevolucion),
            ColumnasDevoluciones.Cliente => Por(d => d.Cliente?.ToDisplayName() ?? "", StringComparer.CurrentCultureIgnoreCase),
            ColumnasDevoluciones.Venta => Por(d => d.Venta?.Numero ?? "", StringComparer.OrdinalIgnoreCase),
            ColumnasDevoluciones.Motivo => Por(d => DevolucionEstadoUi.Motivo(d.Motivo), StringComparer.CurrentCultureIgnoreCase),
            ColumnasDevoluciones.Resolucion => Por(d => DevolucionEstadoUi.Resolucion(d.TipoResolucion), StringComparer.CurrentCultureIgnoreCase),
            // De lo que falta más a lo terminado, no alfabético.
            ColumnasDevoluciones.Estado => Por(d => ((int)DevolucionEstadoUi.Paso(d), (int)d.Estado)),
            ColumnasDevoluciones.Total => Por(d => d.TotalDevolucion),
            _ => devoluciones.ToList()
        };
    }

    // ---------------------------------------------------------------- Garantías
    public static bool Pertenece(Garantia garantia, VistaGarantias vista, DateTime hoy) => vista switch
    {
        VistaGarantias.Proximas => DevolucionEstadoUi.Situacion(garantia, hoy) == SituacionGarantia.PorVencer,
        VistaGarantias.EnUso => DevolucionEstadoUi.Situacion(garantia, hoy) == SituacionGarantia.EnUso,
        VistaGarantias.Vencidas => DevolucionEstadoUi.Situacion(garantia, hoy) == SituacionGarantia.Vencida,
        VistaGarantias.Extendidas => garantia.GarantiaExtendida,
        _ => true
    };

    /// <summary>Filtro «Estado» de garantías por lo que muestra la pastilla: una guardada como vigente que ya venció es «Vencida».</summary>
    public static bool Pertenece(Garantia garantia, EstadoGarantia? estado, DateTime hoy) => estado switch
    {
        null => true,
        EstadoGarantia.Vigente => DevolucionEstadoUi.Situacion(garantia, hoy) is SituacionGarantia.Vigente or SituacionGarantia.PorVencer,
        EstadoGarantia.Vencida => DevolucionEstadoUi.Situacion(garantia, hoy) == SituacionGarantia.Vencida,
        _ => garantia.Estado == estado
    };

    /// <summary>Sin una columna conocida conserva el orden del servicio: lo que vence antes, primero.</summary>
    public static List<Garantia> Ordenar(IEnumerable<Garantia> garantias, string? columna, bool descendente, DateTime hoy)
    {
        List<Garantia> Por<T>(Func<Garantia, T> clave, IComparer<T>? comparador = null) => Aplicar(garantias, clave, descendente, comparador);

        return columna switch
        {
            ColumnasDevoluciones.Numero => Por(g => g.NumeroGarantia, StringComparer.OrdinalIgnoreCase),
            ColumnasDevoluciones.Cliente => Por(g => g.Cliente?.ToDisplayName() ?? "", StringComparer.CurrentCultureIgnoreCase),
            ColumnasDevoluciones.Producto => Por(g => g.Producto?.Nombre ?? "", StringComparer.CurrentCultureIgnoreCase),
            ColumnasDevoluciones.Inicio => Por(g => g.FechaInicio),
            ColumnasDevoluciones.Vence => Por(g => g.FechaVencimiento),
            ColumnasDevoluciones.Estado => Por(g => (int)DevolucionEstadoUi.Situacion(g, hoy)),
            _ => garantias.ToList()
        };
    }

    private static List<TItem> Aplicar<TItem, TClave>(IEnumerable<TItem> items, Func<TItem, TClave> clave, bool descendente, IComparer<TClave>? comparador) =>
        (descendente ? items.OrderByDescending(clave, comparador) : items.OrderBy(clave, comparador)).ToList();
}
