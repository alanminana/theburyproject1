using System.Linq.Expressions;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Models;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Helpers;

/// <summary>Columnas configurables del listado de cotizaciones. Las acciones no están en la lista: son fijas.</summary>
public static class ColumnasCotizaciones
{
    public const string Numero = "numero";
    public const string Fecha = "fecha";
    public const string Cliente = "cliente";
    public const string Estado = "estado";
    public const string Vence = "vence";
    public const string Pago = "pago";
    public const string Total = "total";

    public static readonly IReadOnlyList<ColumnaTabla> Todas =
    [
        new(Numero, "Cotización", Numero, Numerica: false, VisiblePorDefecto: true, EnTarjeta: true, Protegida: true),
        new(Fecha, "Fecha", Fecha, Numerica: false, VisiblePorDefecto: true, EnTarjeta: true),
        new(Cliente, "Cliente", Cliente, Numerica: false, VisiblePorDefecto: true, EnTarjeta: true, Protegida: true),
        new(Estado, "Estado", Orden: null, Numerica: false, VisiblePorDefecto: true, EnTarjeta: true, Protegida: true),
        new(Vence, "Vence", Vence, Numerica: false, VisiblePorDefecto: true, EnTarjeta: true),
        new(Pago, "Forma de pago", Orden: null, Numerica: false, VisiblePorDefecto: true, EnTarjeta: true),
        new(Total, "Total", Total, Numerica: true, VisiblePorDefecto: true, EnTarjeta: true, Protegida: true)
    ];
}

/// <summary>Filtros rápidos y orden del listado de cotizaciones, para la consulta del servicio. Solo lectura.</summary>
public static class ListadoCotizaciones
{
    /// <summary>
    /// Condición de cada filtro rápido. «Vigentes» y «Vencidas» usan la regla de vencimiento existente (ver
    /// <see cref="CotizacionEstadoUi"/>); «Por vencer» es una parte de las vigentes. <paramref name="hoy"/> es el inicio del día en Argentina.
    /// </summary>
    public static Expression<Func<Cotizacion, bool>> EnVista(VistaCotizaciones vista, DateTime hoy)
    {
        var limite = CotizacionEstadoUi.LimitePorVencer(hoy);
        return vista switch
        {
            VistaCotizaciones.Vigentes => c => c.Estado == EstadoCotizacion.Emitida
                && (c.FechaVencimiento == null || c.FechaVencimiento >= hoy),
            VistaCotizaciones.PorVencer => c => c.Estado == EstadoCotizacion.Emitida
                && c.FechaVencimiento >= hoy && c.FechaVencimiento < limite,
            VistaCotizaciones.Vencidas => c => c.Estado == EstadoCotizacion.Vencida
                || (c.Estado == EstadoCotizacion.Emitida && c.FechaVencimiento < hoy),
            VistaCotizaciones.PasadasAVenta => c => c.Estado == EstadoCotizacion.ConvertidaAVenta,
            VistaCotizaciones.Canceladas => c => c.Estado == EstadoCotizacion.Cancelada,
            _ => c => true
        };
    }

    /// <summary>
    /// Ordena por una columna de <see cref="ColumnasCotizaciones"/>. Sin clave, o con una que no existe, lo más nuevo primero; «Por
    /// vencer» empieza por la que vence antes. En «Vence», las que no muestran fecha (sin vencimiento, pasadas a venta o canceladas)
    /// van siempre al final.
    /// </summary>
    public static IQueryable<Cotizacion> Ordenar(IQueryable<Cotizacion> cotizaciones, CotizacionFiltros filtros)
    {
        IOrderedQueryable<Cotizacion> Por<T>(Expression<Func<Cotizacion, T>> clave) =>
            filtros.Descendente ? cotizaciones.OrderByDescending(clave) : cotizaciones.OrderBy(clave);

        Expression<Func<Cotizacion, bool>> sinFecha = c => c.FechaVencimiento == null
            || c.Estado == EstadoCotizacion.ConvertidaAVenta || c.Estado == EstadoCotizacion.Cancelada;

        var orden = filtros.Orden?.ToLowerInvariant() switch
        {
            ColumnasCotizaciones.Numero => Por(c => c.Numero),
            ColumnasCotizaciones.Fecha => Por(c => c.Fecha),
            ColumnasCotizaciones.Cliente => Por(c => c.Cliente != null
                ? c.Cliente.Apellido + ", " + c.Cliente.Nombre
                : c.NombreClienteLibre ?? ""),
            ColumnasCotizaciones.Vence when filtros.Descendente => cotizaciones.OrderBy(sinFecha).ThenByDescending(c => c.FechaVencimiento),
            ColumnasCotizaciones.Vence => cotizaciones.OrderBy(sinFecha).ThenBy(c => c.FechaVencimiento),
            // Mismo importe que Cotizacion.TotalACobrar (el envío anterior se cobra aparte).
            ColumnasCotizaciones.Total => Por(c => (c.TotalSeleccionado ?? c.TotalBase)
                + (c.TieneEnvio && !c.EnvioIncluidoEnTotal && c.CostoEnvio > 0 ? c.CostoEnvio.Value : 0m)),
            _ when filtros.Vista == VistaCotizaciones.PorVencer => cotizaciones.OrderBy(c => c.FechaVencimiento),
            _ => cotizaciones.OrderByDescending(c => c.Fecha)
        };
        return orden.ThenByDescending(c => c.Id);
    }
}
