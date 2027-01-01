using System.Security.Claims;
using Microsoft.AspNetCore.WebUtilities;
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

    /// <summary>
    /// Entró una parte de lo pedido y la orden espera el resto. No es un estado (OrdenCompraService.RecepcionarAsync la deja En
    /// tránsito): es cómo se lee una orden En tránsito, o Confirmada, que ya recibió unidades.
    /// </summary>
    public static bool RecibidaEnParte(EstadoOrdenCompra estado, int recibidas, int pedidas) =>
        estado is not (EstadoOrdenCompra.Recibida or EstadoOrdenCompra.Cancelada) && recibidas > 0 && recibidas < pedidas;

    /// <summary>
    /// El estado como se lee en la ficha, la fila del listado y la impresión: «Recibida en parte (10 de 20)» cuando ya entró
    /// mercadería y falta el resto; si no, el nombre del estado. <paramref name="recibidas"/> y <paramref name="pedidas"/> son unidades.
    /// </summary>
    public static string EstadoTexto(EstadoOrdenCompra estado, int recibidas, int pedidas) =>
        RecibidaEnParte(estado, recibidas, pedidas)
            ? $"Recibida en parte ({recibidas} de {pedidas})"
            : EstadoNombre(estado);

    /// <summary>
    /// «Fecha de recepción» de una orden que todavía no la tiene: el servidor la pone solo cuando llegó todo
    /// (OrdenCompraService.RecepcionarAsync), así que una parte recibida no es «todavía no se recibió».
    /// </summary>
    public static string SinFechaDeRecepcion(EstadoOrdenCompra estado, int recibidas, int pedidas) => estado switch
    {
        EstadoOrdenCompra.Cancelada => recibidas > 0 ? "Se canceló sin recibir todo" : "No se recibió",
        _ when RecibidaEnParte(estado, recibidas, pedidas) => "Falta recibir el resto",
        _ => "Todavía no se recibió"
    };

    /// <summary>Primer día que acepta la fecha de emisión de una orden (OrdenCompraViewModel.Validate).</summary>
    public static readonly DateTime FechaEmisionMinima = new(2000, 1, 1);

    /// <summary>
    /// Último día que acepta la fecha de emisión: mañana en UTC, el mismo tope que OrdenCompraViewModel.Validate (deja margen por
    /// la diferencia horaria). OrdenCompraUiContractTests comprueba que los dos límites coinciden con la validación.
    /// </summary>
    public static DateTime FechaEmisionMaxima(DateTime ahoraUtc) => ahoraUtc.Date.AddDays(1);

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

    // ── Volver al mismo lugar (S-11 de Proveedores) ─────────────────────────────────────────────────────────────────────────────

    private static readonly HashSet<string> PantallasDeUnaOrden = new(StringComparer.OrdinalIgnoreCase) { "Details", "Edit", "Delete", "Recepcionar" };

    /// <summary>Los segmentos de la ruta (sin codificar) y la consulta de una dirección local.</summary>
    private static (string[] Segmentos, Dictionary<string, Microsoft.Extensions.Primitives.StringValues> Consulta) Partes(string url)
    {
        var partes = url.Split('#')[0].Split('?', 2);
        var segmentos = Uri.UnescapeDataString(partes[0]).Split('/', StringSplitOptions.RemoveEmptyEntries);
        return (segmentos, QueryHelpers.ParseQuery(partes.Length > 1 ? partes[1] : null));
    }

    /// <summary>
    /// La dirección es una pantalla de la orden <paramref name="id"/>: su ficha, su edición o su página de eliminar. Después de
    /// eliminarla no se vuelve ahí, y su ficha no ofrece «‹ Volver» a sí misma.
    /// </summary>
    public static bool EsDeLaOrden(string? url, int id)
    {
        if (string.IsNullOrEmpty(url)) return false;
        var (segmentos, consulta) = Partes(url);
        if (segmentos.Length < 2 || !segmentos[0].Equals("OrdenCompra", StringComparison.OrdinalIgnoreCase)
            || !PantallasDeUnaOrden.Contains(segmentos[1])) return false;
        var textoId = segmentos.Length > 2 ? segmentos[2] : consulta.TryGetValue("id", out var valor) ? valor.ToString() : null;
        return int.TryParse(textoId, out var numero) && numero == id;
    }

    /// <summary>La vuelta que lleva <paramref name="url"/> en su propio <c>returnUrl</c> (adónde volvía esa pantalla), o null.</summary>
    public static string? VueltaDe(string? url) =>
        !string.IsNullOrEmpty(url) && Partes(url).Consulta.TryGetValue(VueltaAlLugar.Parametro, out var valor) && valor.Count > 0
            ? valor.ToString()
            : null;

    /// <summary>
    /// El texto de «‹ Volver a …» cuando sabe más que el de <see cref="VueltaAlLugar.Texto"/>: la pestaña «Órdenes de compra» de la
    /// ficha de un proveedor, con su nombre si se conoce («Volver a las órdenes de Abastecedora Demo Norte S.A.»). Null en los demás
    /// destinos (vale el texto por destino).
    /// </summary>
    public static string? TextoVuelta(string? url, string? proveedorNombre = null)
    {
        if (string.IsNullOrEmpty(url)) return null;
        var (segmentos, consulta) = Partes(url);
        var esListado = segmentos.Length >= 1 && segmentos[0].Equals("OrdenCompra", StringComparison.OrdinalIgnoreCase)
            && (segmentos.Length == 1 || segmentos[1].Equals("Index", StringComparison.OrdinalIgnoreCase));
        var enFicha = esListado
            && consulta.TryGetValue(nameof(ViewModels.OrdenCompraFilterViewModel.FichaProveedor), out var ficha)
            && bool.TryParse(ficha.ToString(), out var valor) && valor;
        if (!enFicha) return null;
        return string.IsNullOrWhiteSpace(proveedorNombre) ? "Volver a las órdenes del proveedor" : $"Volver a las órdenes de {proveedorNombre}";
    }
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

/// <summary>
/// Permisos del usuario sobre las órdenes de compra, ya resueltos. Cada uno es todo lo que pide el servidor para esa acción: el permiso
/// del controlador más el de la acción (<c>PermisoRequerido</c> se exige en los dos). Registrar la factura abre Cuentas por pagar, que
/// pide <c>cuentasporpagar.view</c> además de <c>createinvoice</c>.
/// </summary>
public sealed record PermisosOrdenCompraUi(bool Actualizar, bool Recepcionar, bool Cancelar, bool RegistrarFactura)
{
    public static PermisosOrdenCompraUi De(ClaimsPrincipal user) => new(
        Actualizar: user.TienePermiso("ordenescompra", "update"),
        Recepcionar: user.TienePermiso("ordenescompra", "receive"),
        Cancelar: user.TienePermiso("ordenescompra", "cancel"),
        RegistrarFactura: user.TienePermiso("cuentasporpagar", "view") && user.TienePermiso("cuentasporpagar", "createinvoice"));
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

    /// <summary>
    /// P-32: cuando un borrador ofrece «Cancelar orden» y «Eliminar» juntos, lo que diferencia a cada uno (cancelar deja constancia;
    /// eliminar, no: D6 A). Null si no se ofrecen las dos o si <paramref name="accion"/> no es ninguna de ellas.
    /// </summary>
    public string? Diferencia(AccionOrdenCompra accion) =>
        Ofrece(AccionOrdenCompra.Cancelar) && Ofrece(AccionOrdenCompra.Eliminar)
            ? accion switch
            {
                AccionOrdenCompra.Cancelar => "Queda en el historial como cancelada",
                AccionOrdenCompra.Eliminar => "Se borra sin dejar registro",
                _ => null
            }
            : null;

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
        // S-13: cancelar va por CambiarEstado, que exige ordenescompra.update además de cancel; con cancel solo, el servidor lo rechazaba.
        Agregar(acciones, AccionOrdenCompra.Cancelar,
            permisos.Actualizar && permisos.Cancelar && siguientes.Contains(EstadoOrdenCompra.Cancelada));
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
