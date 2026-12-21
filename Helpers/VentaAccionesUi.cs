using System.Security.Claims;
using TheBuryProject.Models.Enums;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Helpers;

/// <summary>Lo que el listado y el detalle de una venta pueden ofrecer.</summary>
public enum AccionVenta
{
    Autorizar,
    Rechazar,
    ConfigurarCredito,
    GenerarContrato,
    PrepararVenta,
    Completar,
    Confirmar,
    Facturar,
    ImprimirFactura,
    VerContrato,
    Devolver,
    ActualizarEnvio,
    RecibirDolares,
    AnularFactura,
    Cancelar
}

/// <summary>Permisos y caja del usuario, ya resueltos.</summary>
/// <param name="Operar">Tiene su turno de caja abierto: confirmar, cobrar, facturar, devolver, cancelar.</param>
/// <param name="Preparar">Puede preparar ventas (su turno, o la caja del padrón abierta por el cajero).</param>
/// <param name="EditarEsta">Puede editar ESTA venta; lo decide el servidor (IVentaEdicionAutorizacion).</param>
public sealed record PermisosVentaUi(
    bool Operar,
    bool Preparar,
    bool EditarEsta,
    bool Actualizar,
    bool Confirmar,
    bool Autorizar,
    bool Rechazar,
    bool Facturar,
    bool Cancelar,
    bool Devolver,
    bool VerCreditos,
    bool ConfigurarCreditos,
    bool Descuentos)
{
    public static PermisosVentaUi De(ClaimsPrincipal user, bool operar, bool preparar, bool editarEsta) => new(
        operar, preparar, editarEsta,
        Actualizar: user.TienePermiso("ventas", "update"),
        Confirmar: user.TienePermiso("ventas", "confirm"),
        Autorizar: user.TienePermiso("ventas", "authorize"),
        Rechazar: user.TienePermiso("ventas", "reject"),
        Facturar: user.TienePermiso("ventas", "invoice"),
        Cancelar: user.TienePermiso("ventas", "cancel"),
        Devolver: user.TienePermiso("devoluciones", "create"),
        VerCreditos: user.TienePermiso("creditos", "view"),
        ConfigurarCreditos: user.TienePermiso("creditos", "configure"),
        Descuentos: user.PuedeAplicarDescuentos());
}

/// <summary>
/// Única definición de las acciones que se OFRECEN sobre una venta, según su estado, el usuario y su caja. La usan el listado y
/// el detalle, para que no difieran. No autoriza nada: cada acción conserva su permiso y sus reglas en el servidor.
/// </summary>
public sealed class VentaAccionesUi
{
    // La primera disponible es la acción principal. «Completar» va antes que el crédito y el contrato porque los resuelve adentro;
    // esos quedan como principales solo cuando la venta ya no se edita.
    private static readonly AccionVenta[] Prioridad =
    [
        AccionVenta.Autorizar, AccionVenta.Completar, AccionVenta.ConfigurarCredito, AccionVenta.GenerarContrato,
        AccionVenta.Confirmar, AccionVenta.Facturar, AccionVenta.ImprimirFactura
    ];

    private readonly HashSet<AccionVenta> _acciones;

    private VentaAccionesUi(HashSet<AccionVenta> acciones, bool avisarContratoPendiente)
    {
        _acciones = acciones;
        AvisarContratoPendiente = avisarContratoPendiente;
        Principal = Prioridad.Where(acciones.Contains).Select(a => (AccionVenta?)a).FirstOrDefault();
    }

    /// <summary>La acción que hace avanzar la venta; null si no queda ninguna.</summary>
    public AccionVenta? Principal { get; }

    /// <summary>El contrato falta y este usuario no puede generarlo: hay que decir quién puede.</summary>
    public bool AvisarContratoPendiente { get; }

    public bool Hay => _acciones.Count > 0;

    public bool Ofrece(AccionVenta accion) => _acciones.Contains(accion);

    /// <summary>Se ofrece, pero no es la principal: va en «Más acciones».</summary>
    public bool EsSecundaria(AccionVenta accion) => Ofrece(accion) && Principal != accion;

    /// <summary>Listado: solo lo que se resuelve sin abrir el detalle. Los datos de factura y contrato no se cargan en el listado.</summary>
    public static VentaAccionesUi EnListado(VentaViewModel venta, PermisosVentaUi permisos)
    {
        var acciones = new HashSet<AccionVenta>();
        Agregar(acciones, AccionVenta.Devolver, PuedeDevolver(venta, permisos));
        Agregar(acciones, AccionVenta.AnularFactura, permisos.Operar && permisos.Facturar && venta.Estado == EstadoVenta.Facturada);
        Agregar(acciones, AccionVenta.Cancelar, PuedeCancelar(venta, permisos));
        return new VentaAccionesUi(acciones, avisarContratoPendiente: false);
    }

    /// <param name="tieneContrato">Ya se generó el contrato de la venta a crédito.</param>
    /// <param name="puedeRecibirDolares">Resultado de las condiciones de la caja en dólares para esta venta.</param>
    public static VentaAccionesUi EnDetalle(VentaViewModel venta, PermisosVentaUi permisos, bool tieneContrato, bool puedeRecibirDolares)
    {
        var facturaVigente = venta.Facturas.Any(f => !f.Anulada);
        // DESCUENTO-PERMISO-03: la factura y el contrato emitidos no se entregan sin ventas.discount si la venta tiene descuentos.
        var documentosRestringidos = !permisos.Descuentos
            && (venta.Descuento > 0 || venta.Detalles.Any(d => d.Descuento > 0 || d.DescuentoGeneralProrrateado > 0));
        // «Generar contrato» no exige caja (el servidor tampoco): creditos.configure y edición de esta venta.
        var contratoPendiente = venta.CreditoConfigurado && !tieneContrato;
        var generaContrato = contratoPendiente && permisos.ConfigurarCreditos && permisos.EditarEsta;
        var edita = permisos.Preparar && venta.PuedeEditar && permisos.EditarEsta;

        var acciones = new HashSet<AccionVenta>();
        Agregar(acciones, AccionVenta.Autorizar, venta.PuedeAutorizar && permisos.Autorizar);
        Agregar(acciones, AccionVenta.Rechazar, venta.PuedeAutorizar && permisos.Rechazar);
        // El servidor rechaza configurar el crédito mientras falte la autorización.
        Agregar(acciones, AccionVenta.ConfigurarCredito, permisos.Preparar && permisos.EditarEsta && venta.PuedeConfigurarCredito
            && permisos.VerCreditos && permisos.ConfigurarCreditos && !venta.PuedeAutorizar);
        Agregar(acciones, AccionVenta.GenerarContrato, generaContrato);
        Agregar(acciones, AccionVenta.PrepararVenta, permisos.Preparar && venta.PuedePrepararVenta && permisos.EditarEsta);
        Agregar(acciones, AccionVenta.Completar, edita);
        // Fase 4.9: quien confirma sin poder editar lo hace desde la pantalla de confirmación; quien edita, desde «Completar».
        // Sin la autorización el servidor no confirma: no se ofrece algo que va a fallar.
        Agregar(acciones, AccionVenta.Confirmar, permisos.Operar && permisos.Confirmar && !permisos.EditarEsta && venta.PuedeEditar
            && !FaltaAutorizacion(venta));
        Agregar(acciones, AccionVenta.Facturar, permisos.Operar && permisos.Facturar && venta.PuedeFacturar);
        Agregar(acciones, AccionVenta.ImprimirFactura, facturaVigente && !documentosRestringidos);
        Agregar(acciones, AccionVenta.VerContrato, tieneContrato && !documentosRestringidos);
        Agregar(acciones, AccionVenta.Devolver, PuedeDevolver(venta, permisos));
        Agregar(acciones, AccionVenta.ActualizarEnvio, permisos.Operar && permisos.Actualizar && venta.PuedeCambiarEstadoEnvio);
        Agregar(acciones, AccionVenta.RecibirDolares, puedeRecibirDolares);
        Agregar(acciones, AccionVenta.AnularFactura, permisos.Operar && permisos.Facturar && facturaVigente);
        Agregar(acciones, AccionVenta.Cancelar, PuedeCancelar(venta, permisos));

        return new VentaAccionesUi(acciones, contratoPendiente && !generaContrato && venta.PuedeEditar);
    }

    /// <summary>Requiere autorización y no la tiene (pendiente o rechazada): el servidor no la confirma ni la factura.</summary>
    public static bool FaltaAutorizacion(VentaViewModel venta) =>
        venta.RequiereAutorizacion && venta.EstadoAutorizacion != EstadoAutorizacionVenta.Autorizada;

    private static bool PuedeDevolver(VentaViewModel venta, PermisosVentaUi permisos) =>
        permisos.Operar && permisos.Devolver && venta.PuedeCrearDevolucion;

    // Con factura vigente primero se anula la factura: la venta vuelve a Confirmada y ahí se puede cancelar.
    private static bool PuedeCancelar(VentaViewModel venta, PermisosVentaUi permisos) =>
        permisos.Operar && permisos.Cancelar && venta.PuedeCancelar
        && venta.Estado is not (EstadoVenta.Facturada or EstadoVenta.Entregada);

    private static void Agregar(HashSet<AccionVenta> acciones, AccionVenta accion, bool condicion)
    {
        if (condicion) acciones.Add(accion);
    }
}
