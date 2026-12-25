using System.Security.Claims;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Helpers;

public static class OrdenCompraUiHelper
{
    /// <summary>Pastilla del estado (badge-erp de shared-components.css).</summary>
    public static string EstadoBadgeClass(EstadoOrdenCompra estado) => estado switch
    {
        EstadoOrdenCompra.Borrador   => "badge-erp badge-erp-neutral",
        EstadoOrdenCompra.Enviada    => "badge-erp badge-erp-info",
        EstadoOrdenCompra.Confirmada => "badge-erp badge-erp-primary",
        EstadoOrdenCompra.EnTransito => "badge-erp badge-erp-warning",
        EstadoOrdenCompra.Recibida   => "badge-erp badge-erp-success",
        EstadoOrdenCompra.Cancelada  => "badge-erp badge-erp-danger",
        _                            => "badge-erp badge-erp-neutral"
    };

    public static string EstadoNombre(EstadoOrdenCompra estado) => estado switch
    {
        EstadoOrdenCompra.Borrador   => "Borrador",
        EstadoOrdenCompra.Enviada    => "Enviada",
        EstadoOrdenCompra.Confirmada => "Confirmada",
        EstadoOrdenCompra.EnTransito => "En tránsito",
        EstadoOrdenCompra.Recibida   => "Recibida",
        EstadoOrdenCompra.Cancelada  => "Cancelada",
        _                            => estado.ToString()
    };

    /// <summary>Espera la mercadería y ya pasó su fecha de entrega (la marca «Entrega vencida» y su filtro).</summary>
    public static bool EntregaVencida(EstadoOrdenCompra estado, DateTime? entregaEstimada, DateTime hoy) =>
        estado is (EstadoOrdenCompra.Enviada or EstadoOrdenCompra.Confirmada or EstadoOrdenCompra.EnTransito)
        && entregaEstimada is { } entrega && entrega.Date < hoy;

    /// <summary>
    /// Lo que dice la confirmación de un cambio de estado: el circuito solo avanza (OrdenCompraTransiciones) y cancelar no
    /// revierte lo ya recibido (OrdenCompraService.CambiarEstadoAsync).
    /// </summary>
    public static string AvisoCambio(string numero, EstadoOrdenCompra destino, bool puedeCancelar) => destino == EstadoOrdenCompra.Cancelada
        ? $"La orden {numero} queda cancelada y no se puede volver atrás. Lo que falta recibir ya no se recibe; lo ya recibido queda en stock."
        : $"La orden {numero} pasa a {EstadoNombre(destino)}. Esto no se puede volver atrás"
          + (puedeCancelar ? "; si te equivocaste, podés cancelarla." : ".");
}

/// <summary>Lo que el listado y la ficha de una orden de compra pueden ofrecer.</summary>
public enum AccionOrdenCompra
{
    MarcarEnviada,
    MarcarConfirmada,
    MarcarEnTransito,
    Recibir,
    RegistrarFactura,
    Editar,
    Cancelar,
    Eliminar
}

/// <summary>Permisos del usuario sobre las órdenes de compra, ya resueltos.</summary>
public sealed record PermisosOrdenCompraUi(bool Actualizar, bool Recepcionar, bool Cancelar, bool RegistrarFactura)
{
    public static PermisosOrdenCompraUi De(ClaimsPrincipal user) => new(
        Actualizar: user.TienePermiso("ordenescompra", "update"),
        Recepcionar: user.TienePermiso("ordenescompra", "receive"),
        Cancelar: user.TienePermiso("ordenescompra", "cancel"),
        RegistrarFactura: user.TienePermiso("cuentasporpagar", "createinvoice"));
}

/// <summary>
/// Única definición de las acciones que se OFRECEN sobre una orden de compra según su estado y el usuario, a partir de
/// <see cref="OrdenCompraTransiciones"/>. La usan el listado, la ficha y el controlador (CambiarEstado desde el listado), para que
/// no difieran. No autoriza nada: cada acción conserva su permiso y sus reglas en el servidor.
/// </summary>
public sealed class OrdenCompraAccionesUi
{
    // La primera disponible es la principal: lo que hace avanzar la orden. Registrar la factura queda primera cuando ya no hay
    // nada que mover (recibida).
    private static readonly AccionOrdenCompra[] Prioridad =
    [
        AccionOrdenCompra.MarcarEnviada, AccionOrdenCompra.MarcarConfirmada, AccionOrdenCompra.Recibir,
        AccionOrdenCompra.MarcarEnTransito, AccionOrdenCompra.RegistrarFactura
    ];

    private readonly HashSet<AccionOrdenCompra> _acciones;

    private OrdenCompraAccionesUi(HashSet<AccionOrdenCompra> acciones)
    {
        _acciones = acciones;
        Principal = Prioridad.Where(acciones.Contains).Select(a => (AccionOrdenCompra?)a).FirstOrDefault();
    }

    /// <summary>La acción que hace avanzar la orden; null si no queda ninguna para este usuario.</summary>
    public AccionOrdenCompra? Principal { get; }

    /// <summary>La de la fila del listado: la factura se registra desde la ficha, donde se ve qué se recibió.</summary>
    public AccionOrdenCompra? PrincipalEnListado => Principal == AccionOrdenCompra.RegistrarFactura ? null : Principal;

    public bool Ofrece(AccionOrdenCompra accion) => _acciones.Contains(accion);

    /// <summary>Se ofrece, pero no es la principal: va en «Más».</summary>
    public bool EsSecundaria(AccionOrdenCompra accion) => Ofrece(accion) && Principal != accion;

    /// <summary>Se ofrece algún cambio de estado que lleva a <paramref name="destino"/>.</summary>
    public bool OfreceCambioA(EstadoOrdenCompra destino) => _acciones.Any(a => Destino(a) == destino);

    public static OrdenCompraAccionesUi Para(EstadoOrdenCompra estado, PermisosOrdenCompraUi permisos)
    {
        var siguientes = OrdenCompraTransiciones.Siguientes(estado);
        var acciones = new HashSet<AccionOrdenCompra>();

        if (permisos.Actualizar && Avance(estado) is { } avance)
        {
            acciones.Add(avance switch
            {
                EstadoOrdenCompra.Enviada => AccionOrdenCompra.MarcarEnviada,
                EstadoOrdenCompra.Confirmada => AccionOrdenCompra.MarcarConfirmada,
                _ => AccionOrdenCompra.MarcarEnTransito
            });
        }

        // Recibida se alcanza registrando la recepción, que es lo que ingresa el stock (CambiarEstado no la aplica).
        Agregar(acciones, AccionOrdenCompra.Recibir, permisos.Recepcionar && siguientes.Contains(EstadoOrdenCompra.Recibida));
        Agregar(acciones, AccionOrdenCompra.RegistrarFactura,
            permisos.RegistrarFactura && estado is not (EstadoOrdenCompra.Borrador or EstadoOrdenCompra.Cancelada));
        Agregar(acciones, AccionOrdenCompra.Editar, permisos.Actualizar && estado is (EstadoOrdenCompra.Borrador or EstadoOrdenCompra.Enviada));
        Agregar(acciones, AccionOrdenCompra.Cancelar, permisos.Cancelar && siguientes.Contains(EstadoOrdenCompra.Cancelada));
        // D6: eliminar solo se ofrece en Borrador; en los demás estados, para dejar constancia, se cancela. El servidor no cambia.
        Agregar(acciones, AccionOrdenCompra.Eliminar, permisos.Cancelar && estado == EstadoOrdenCompra.Borrador);

        return new OrdenCompraAccionesUi(acciones);
    }

    /// <summary>
    /// El paso siguiente del circuito de envío (Borrador → Enviada → Confirmada → En tránsito), o null si no queda: el primero de
    /// <see cref="OrdenCompraTransiciones.Siguientes"/> que no es recibirla ni cancelarla.
    /// </summary>
    public static EstadoOrdenCompra? Avance(EstadoOrdenCompra actual) =>
        OrdenCompraTransiciones.Siguientes(actual)
            .Where(e => e is not (EstadoOrdenCompra.Recibida or EstadoOrdenCompra.Cancelada))
            .Select(e => (EstadoOrdenCompra?)e)
            .FirstOrDefault();

    /// <summary>El estado al que lleva la acción, si es un cambio de estado (POST CambiarEstado).</summary>
    public static EstadoOrdenCompra? Destino(AccionOrdenCompra accion) => accion switch
    {
        AccionOrdenCompra.MarcarEnviada => EstadoOrdenCompra.Enviada,
        AccionOrdenCompra.MarcarConfirmada => EstadoOrdenCompra.Confirmada,
        AccionOrdenCompra.MarcarEnTransito => EstadoOrdenCompra.EnTransito,
        AccionOrdenCompra.Cancelar => EstadoOrdenCompra.Cancelada,
        _ => null
    };

    public static string Texto(AccionOrdenCompra accion) => accion switch
    {
        AccionOrdenCompra.MarcarEnviada => "Marcar como enviada",
        AccionOrdenCompra.MarcarConfirmada => "Marcar como confirmada",
        AccionOrdenCompra.MarcarEnTransito => "Marcar en tránsito",
        AccionOrdenCompra.Recibir => "Recibir mercadería",
        AccionOrdenCompra.RegistrarFactura => "Registrar factura",
        AccionOrdenCompra.Editar => "Editar",
        AccionOrdenCompra.Cancelar => "Cancelar orden",
        _ => "Eliminar"
    };

    private static void Agregar(HashSet<AccionOrdenCompra> acciones, AccionOrdenCompra accion, bool condicion)
    {
        if (condicion) acciones.Add(accion);
    }
}
