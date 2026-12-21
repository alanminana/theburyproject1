using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Moneda;

namespace TheBuryProject.Helpers;

/// <summary>Lo que falta hacer con una devolución. Sale de los estados guardados: no agrega ninguno.</summary>
public enum PasoDevolucion
{
    Aprobar,
    /// <summary>Aprobada, con un producto que va al proveedor y sin reclamo. El reclamo se puede crear solo antes de completarla.</summary>
    CrearReclamo,
    /// <summary>Aprobada y con reembolso: al completarla el dinero sale de la caja.</summary>
    Reembolsar,
    Completar,
    /// <summary>Terminada, rechazada o cancelada.</summary>
    Ninguno
}

/// <summary>Cómo se muestra una garantía: el vencimiento manda sobre el estado guardado, que no cambia solo.</summary>
public enum SituacionGarantia
{
    Vigente,
    PorVencer,
    EnUso,
    Vencida,
    Utilizada,
    Cancelada
}

/// <summary>
/// Una devolución, una garantía o un reclamo al proveedor dichos en palabras: el próximo paso en una sola pastilla, cómo se
/// resuelve, por qué volvió y a dónde va cada producto. Solo presentación.
/// </summary>
public static class DevolucionEstadoUi
{
    public const int DiasPorVencer = 30;

    // ---------------------------------------------------------------- Cliente
    /// <summary>Mismo criterio que Ventas: el nombre solo; el documento va aparte donde hace falta.</summary>
    public static string Cliente(Cliente? cliente) => cliente is null ? "" : $"{cliente.Apellido}, {cliente.Nombre}";

    public static string Documento(Cliente? cliente) => cliente is null ? "" : $"{cliente.TipoDocumento} {cliente.NumeroDocumento}";

    // ---------------------------------------------------------------- Devolución
    public static PasoDevolucion Paso(Devolucion devolucion) => devolucion switch
    {
        { Estado: EstadoDevolucion.Pendiente or EstadoDevolucion.EnRevision } => PasoDevolucion.Aprobar,
        { Estado: EstadoDevolucion.Aprobada } when FaltaReclamo(devolucion) => PasoDevolucion.CrearReclamo,
        { Estado: EstadoDevolucion.Aprobada, TipoResolucion: TipoResolucionDevolucion.ReembolsoDinero } => PasoDevolucion.Reembolsar,
        { Estado: EstadoDevolucion.Aprobada } => PasoDevolucion.Completar,
        _ => PasoDevolucion.Ninguno
    };

    public static bool FaltaReclamo(Devolucion devolucion) =>
        !devolucion.RequiereRMA && devolucion.RMAId is null && devolucion.RMA is null
        && devolucion.Detalles.Any(d => !d.IsDeleted && d.AccionRecomendada == AccionProducto.DevolverProveedor);

    /// <summary>El próximo paso (o cómo terminó) en pocas palabras.</summary>
    /// <param name="enDolares">Parte del reembolso que sale en dólares billete, si la venta se cobró así.</param>
    public static string Texto(Devolucion devolucion, ReembolsoEnDolares? enDolares = null) => Paso(devolucion) switch
    {
        PasoDevolucion.Aprobar => devolucion.Estado == EstadoDevolucion.EnRevision ? "En revisión: falta aprobar" : "Falta aprobar",
        PasoDevolucion.CrearReclamo => "Falta el reclamo al proveedor",
        PasoDevolucion.Reembolsar => $"Falta que caja devuelva {Reembolso(devolucion, enDolares)}",
        PasoDevolucion.Completar => "Falta completarla",
        _ => devolucion.Estado switch
        {
            EstadoDevolucion.Completada => "Terminada",
            EstadoDevolucion.Rechazada => "Rechazada",
            _ => "Cancelada"
        }
    };

    /// <summary>Lo que sale de la caja: los dólares billete con que se pagó y, si queda una parte, los pesos.</summary>
    public static string Reembolso(Devolucion devolucion, ReembolsoEnDolares? enDolares)
    {
        var pesos = devolucion.TotalDevolucion - (enDolares?.EquivalentePesos ?? 0m);
        static string EnUnRenglon(string importe) => importe.Replace(' ', '\u00a0');
        if (enDolares is null) return EnUnRenglon($"{pesos:C2}");
        return EnUnRenglon(FormatoUsd.Texto(enDolares.MontoUsd)) + (pesos > 0m ? $" y {EnUnRenglon($"{pesos:C2}")}" : "");
    }

    /// <summary>El nombre de un estado guardado (filtros).</summary>
    public static string Texto(EstadoDevolucion estado) => estado switch
    {
        EstadoDevolucion.Pendiente => "Sin revisar",
        EstadoDevolucion.EnRevision => "En revisión",
        EstadoDevolucion.Aprobada => "Aprobada, sin completar",
        EstadoDevolucion.Completada => "Terminada",
        EstadoDevolucion.Rechazada => "Rechazada",
        _ => "Cancelada"
    };

    /// <summary>Clases del componente canónico badge-erp.</summary>
    public static string Clase(Devolucion devolucion) => "badge-erp " + (Paso(devolucion) switch
    {
        PasoDevolucion.Completar => "badge-erp-info",
        not PasoDevolucion.Ninguno => "badge-erp-warning",
        _ => devolucion.Estado switch
        {
            EstadoDevolucion.Completada => "badge-erp-success",
            EstadoDevolucion.Rechazada => "badge-erp-danger",
            _ => "badge-erp-neutral"
        }
    });

    public static string Resolucion(TipoResolucionDevolucion tipo) => tipo switch
    {
        TipoResolucionDevolucion.NotaCredito => "Nota de crédito",
        TipoResolucionDevolucion.ReembolsoDinero => "Reembolso en efectivo",
        TipoResolucionDevolucion.CambioMismoProducto => "Cambio por el mismo producto",
        _ => "Cambio por otro producto"
    };

    /// <summary>El cliente se lleva un producto en lugar del que devuelve.</summary>
    public static bool EsCambio(TipoResolucionDevolucion tipo) =>
        tipo is TipoResolucionDevolucion.CambioMismoProducto or TipoResolucionDevolucion.CambioOtroProducto;

    public static string Motivo(MotivoDevolucion motivo) => motivo switch
    {
        MotivoDevolucion.DefectoFabrica => "Vino fallado de fábrica",
        MotivoDevolucion.ProductoDanado => "Llegó dañado",
        MotivoDevolucion.NoCumpleExpectativas => "No es lo que esperaba",
        MotivoDevolucion.ProductoIncorrecto => "Se entregó otro producto",
        MotivoDevolucion.Garantia => "Por garantía",
        MotivoDevolucion.Arrepentimiento => "Se arrepintió de la compra",
        MotivoDevolucion.Faltante => "Faltaban partes",
        MotivoDevolucion.ErrorDespacho => "Error al despachar",
        _ => "Otro motivo"
    };

    /// <summary>Motivos en el orden en que se ofrecen: los más comunes primero.</summary>
    public static readonly IReadOnlyList<MotivoDevolucion> Motivos =
    [
        MotivoDevolucion.DefectoFabrica, MotivoDevolucion.ProductoDanado, MotivoDevolucion.Garantia, MotivoDevolucion.Arrepentimiento,
        MotivoDevolucion.NoCumpleExpectativas, MotivoDevolucion.ProductoIncorrecto, MotivoDevolucion.ErrorDespacho,
        MotivoDevolucion.Faltante, MotivoDevolucion.Otro
    ];

    // ---------------------------------------------------------------- Producto devuelto
    public static string Producto(EstadoProductoDevuelto estado) => estado switch
    {
        EstadoProductoDevuelto.NuevoSellado => "Nuevo, sin abrir",
        EstadoProductoDevuelto.Nuevo => "Nuevo",
        EstadoProductoDevuelto.AbiertoSinUso => "Abierto, sin usar",
        EstadoProductoDevuelto.UsadoBuenEstado => "Usado, en buen estado",
        EstadoProductoDevuelto.UsadoConDetalles => "Usado, con detalles",
        EstadoProductoDevuelto.Marcado => "Marcado o rayado",
        EstadoProductoDevuelto.Incompleto => "Incompleto",
        EstadoProductoDevuelto.Defectuoso => "Fallado",
        _ => "Dañado"
    };

    /// <summary>Estados del producto en el orden en que se ofrecen: de mejor a peor.</summary>
    public static readonly IReadOnlyList<EstadoProductoDevuelto> EstadosDeProducto =
    [
        EstadoProductoDevuelto.Nuevo, EstadoProductoDevuelto.NuevoSellado, EstadoProductoDevuelto.AbiertoSinUso,
        EstadoProductoDevuelto.UsadoBuenEstado, EstadoProductoDevuelto.UsadoConDetalles, EstadoProductoDevuelto.Marcado,
        EstadoProductoDevuelto.Incompleto, EstadoProductoDevuelto.Defectuoso, EstadoProductoDevuelto.Danado
    ];

    /// <summary>A dónde va el producto al completar la devolución.</summary>
    public static string Destino(AccionProducto accion) => accion switch
    {
        AccionProducto.ReintegrarStock => "Vuelve al stock",
        AccionProducto.Cuarentena => "Vuelve al stock, para revisar",
        AccionProducto.Reparacion => "Va a reparación",
        AccionProducto.DevolverProveedor => "Va al proveedor",
        _ => "Se descarta"
    };

    public static bool VuelveAlStock(AccionProducto accion) => accion is AccionProducto.ReintegrarStock or AccionProducto.Cuarentena;

    public static string Unidad(string codigo, string? numeroSerie) =>
        $"Unidad {codigo}" + (string.IsNullOrWhiteSpace(numeroSerie) ? "" : $" · Serie {numeroSerie}");

    /// <summary>Dónde está hoy la unidad con número propio.</summary>
    public static string Unidad(EstadoUnidad estado) => estado switch
    {
        EstadoUnidad.EnStock => "en stock",
        EstadoUnidad.EnReparacion => "en reparación",
        EstadoUnidad.Baja => "dada de baja",
        _ => estado.ToString().ToLowerInvariant()
    };

    // ---------------------------------------------------------------- Reclamo al proveedor
    public static string Reclamo(EstadoRMA estado) => estado switch
    {
        EstadoRMA.Pendiente => "Esperando al proveedor",
        EstadoRMA.AprobadoProveedor => "Aceptado por el proveedor",
        EstadoRMA.EnTransito => "En camino al proveedor",
        EstadoRMA.RecibidoProveedor => "Lo tiene el proveedor",
        EstadoRMA.EnEvaluacion => "El proveedor lo está revisando",
        EstadoRMA.Resuelto => "Resuelto",
        _ => "Rechazado por el proveedor"
    };

    // ---------------------------------------------------------------- Garantía
    public static SituacionGarantia Situacion(Garantia garantia, DateTime hoy) => garantia.Estado switch
    {
        EstadoGarantia.Cancelada => SituacionGarantia.Cancelada,
        EstadoGarantia.Utilizada => SituacionGarantia.Utilizada,
        EstadoGarantia.EnUso => SituacionGarantia.EnUso,
        EstadoGarantia.Vencida => SituacionGarantia.Vencida,
        _ when garantia.FechaVencimiento.Date < hoy.Date => SituacionGarantia.Vencida,
        _ when garantia.FechaVencimiento.Date <= hoy.Date.AddDays(DiasPorVencer) => SituacionGarantia.PorVencer,
        _ => SituacionGarantia.Vigente
    };

    public static string Texto(Garantia garantia, DateTime hoy) => Situacion(garantia, hoy) switch
    {
        SituacionGarantia.PorVencer => (garantia.FechaVencimiento.Date - hoy.Date).Days switch
        {
            0 => "Vence hoy",
            1 => "Vence mañana",
            var dias => $"Vence en {dias} días"
        },
        var situacion => Texto(situacion)
    };

    public static string Texto(SituacionGarantia situacion) => situacion switch
    {
        SituacionGarantia.PorVencer => "Por vencer",
        SituacionGarantia.EnUso => "En uso",
        _ => situacion.ToString()
    };

    public static string Clase(Garantia garantia, DateTime hoy) => "badge-erp " + (Situacion(garantia, hoy) switch
    {
        SituacionGarantia.Vigente => "badge-erp-success",
        SituacionGarantia.PorVencer => "badge-erp-warning",
        SituacionGarantia.EnUso => "badge-erp-info",
        SituacionGarantia.Vencida => "badge-erp-danger",
        _ => "badge-erp-neutral"
    });
}
