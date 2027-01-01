using System.Security.Claims;
using Microsoft.AspNetCore.WebUtilities;
using TheBuryProject.Models.Enums;
using TheBuryProject.ViewModels;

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
    /// Lo que vale lo que ya llegó, al precio de la orden y con su descuento prorrateado (el mismo factor que
    /// OrdenCompraService.CalcularTotalesAsync). Solo se usa para comparar con la factura (RecorridoOrdenCompra.AvisoComparacion): no cambia
    /// ningún importe guardado.
    /// </summary>
    public static decimal ImporteRecibido(IEnumerable<ViewModels.OrdenCompraDetalleViewModel> detalles, decimal subtotal, decimal total)
    {
        var factor = subtotal > 0 ? total / subtotal : 0m;
        var recibido = detalles.Sum(d => Math.Min(d.CantidadRecibida, d.Cantidad) * d.PrecioUnitario);
        return Math.Round(recibido * factor, 2, MidpointRounding.AwayFromZero);
    }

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
    Eliminar,
    /// <summary>Pagar el saldo de su factura (Cuentas por pagar, Pagar).</summary>
    Pagar
}

/// <summary>
/// Permisos del usuario sobre las órdenes de compra, ya resueltos. Cada uno es todo lo que pide el servidor para esa acción: el permiso
/// del controlador más el de la acción (<c>PermisoRequerido</c> se exige en los dos). Registrar la factura abre Cuentas por pagar, que
/// pide <c>cuentasporpagar.view</c> además de <c>createinvoice</c>; pagar, además de <c>pay</c>. <see cref="VerFacturas"/>: la ficha y
/// el listado muestran lo que la orden tiene en Cuentas por pagar (S-05); sin él, «Lo carga Administración».
/// </summary>
public sealed record PermisosOrdenCompraUi(bool Actualizar, bool Recepcionar, bool Cancelar, bool RegistrarFactura,
    bool VerFacturas = false, bool Pagar = false, bool VerCosto = false)
{
    public static PermisosOrdenCompraUi De(ClaimsPrincipal user) => new(
        Actualizar: user.TienePermiso("ordenescompra", "update"),
        Recepcionar: user.TienePermiso("ordenescompra", "receive"),
        Cancelar: user.TienePermiso("ordenescompra", "cancel"),
        RegistrarFactura: user.TienePermiso("cuentasporpagar", "view") && user.TienePermiso("cuentasporpagar", "createinvoice"),
        VerFacturas: user.TienePermiso("cuentasporpagar", "view"),
        Pagar: user.TienePermiso("cuentasporpagar", "view") && user.TienePermiso("cuentasporpagar", "pay"),
        VerCosto: PuedeVerCosto(user));

    /// <summary>
    /// A-4 de Proveedores (aprobada), excepción acotada a D7 y a la regla del 20/12 («el costo de compra se ve solo con
    /// productos.update», Catálogo A-3): en las órdenes de compra, el costo (el precio de compra de cada línea, los subtotales y los
    /// importes de la orden) se ve con <c>productos.update</c> O con <c>ordenescompra.create</c>, porque quien arma la orden necesita esa
    /// referencia para pedir. Quien solo ve órdenes no lo ve, y el servidor no lo manda: la ficha (y su impresión) no lo dibuja.
    /// </summary>
    public static bool PuedeVerCosto(ClaimsPrincipal user) =>
        user.TienePermiso("productos", "update") || user.TienePermiso("ordenescompra", "create");
}

/// <summary>
/// Única definición de las acciones que se OFRECEN sobre una orden de compra según su estado y el usuario, a partir de
/// <see cref="OrdenCompraTransiciones"/>. La usan el listado, la ficha y el controlador (CambiarEstado desde el listado), para que
/// no difieran. No autoriza nada: cada acción conserva su permiso y sus reglas en el servidor.
/// </summary>
public sealed class OrdenCompraAccionesUi
{
    // Una acción principal por paso (S-06): mandarla, recibirla, y después su factura y su pago. Sin permiso de recibir, el avance del
    // circuito queda como principal (Q-42); «Marcar como confirmada» y «Marcar en tránsito», si no, van en «Más».
    private static readonly AccionOrdenCompra[] Prioridad =
    [
        AccionOrdenCompra.MarcarEnviada, AccionOrdenCompra.Recibir, AccionOrdenCompra.MarcarConfirmada,
        AccionOrdenCompra.MarcarEnTransito
    ];

    private readonly HashSet<AccionOrdenCompra> _acciones;
    private readonly bool _conFacturacion;

    private OrdenCompraAccionesUi(HashSet<AccionOrdenCompra> acciones, FacturacionOrdenCompra? facturacion)
    {
        _acciones = acciones;
        _conFacturacion = facturacion is not null;
        Principal = Prioridad.Where(acciones.Contains).Select(a => (AccionOrdenCompra?)a).FirstOrDefault()
            ?? DeLaFactura(acciones, facturacion);
    }

    // Cuando no queda nada que mover: cargar la factura si no tiene ninguna; pagar si se debe algo; pagada, ninguna. Sin saber qué tiene
    // en Cuentas por pagar (facturacion null), como antes: cargar la factura.
    private static AccionOrdenCompra? DeLaFactura(HashSet<AccionOrdenCompra> acciones, FacturacionOrdenCompra? facturacion)
    {
        if (facturacion is null)
            return acciones.Contains(AccionOrdenCompra.RegistrarFactura) ? AccionOrdenCompra.RegistrarFactura : null;
        if (!facturacion.TieneComprobante)
            return acciones.Contains(AccionOrdenCompra.RegistrarFactura) ? AccionOrdenCompra.RegistrarFactura : null;
        return acciones.Contains(AccionOrdenCompra.Pagar) ? AccionOrdenCompra.Pagar : null;
    }

    /// <summary>La acción del paso en que está la orden; null si no queda ninguna para este usuario (o ya está pagada).</summary>
    public AccionOrdenCompra? Principal { get; }

    /// <summary>
    /// La de la fila del listado: la misma que la de la ficha. Sin saber si la orden ya tiene factura (no se leyó Cuentas por pagar), la
    /// fila no ofrece cargarla como principal: queda en «Más».
    /// </summary>
    public AccionOrdenCompra? PrincipalEnListado => Principal == AccionOrdenCompra.RegistrarFactura && !_conFacturacion ? null : Principal;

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

    /// <param name="facturacion">Lo que la orden tiene en Cuentas por pagar; null si no se leyó (quien no lo ve, o el controlador, que solo
    /// pregunta por los cambios de estado).</param>
    public static OrdenCompraAccionesUi Para(EstadoOrdenCompra estado, PermisosOrdenCompraUi permisos, FacturacionOrdenCompra? facturacion = null)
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
        // Pagar: el saldo de la factura de la orden (Cuentas por pagar lo registra y lo imputa).
        Agregar(acciones, AccionOrdenCompra.Pagar, permisos.Pagar && facturacion?.APagar is not null);

        return new OrdenCompraAccionesUi(acciones, facturacion);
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
        AccionOrdenCompra.MarcarEnviada => "Mandar al proveedor",
        AccionOrdenCompra.MarcarConfirmada => "Marcar como confirmada",
        AccionOrdenCompra.MarcarEnTransito => "Marcar en tránsito",
        AccionOrdenCompra.Recibir => "Recibir mercadería",
        AccionOrdenCompra.RegistrarFactura => "Cargar la factura",
        AccionOrdenCompra.Editar => "Editar",
        AccionOrdenCompra.Cancelar => "Cancelar la orden",
        AccionOrdenCompra.Pagar => "Pagar",
        _ => "Eliminar"
    };

    /// <summary>El texto en la fila del listado, donde el lugar es poco: «Cargar factura».</summary>
    public static string TextoEnFila(AccionOrdenCompra accion) => accion switch
    {
        AccionOrdenCompra.RegistrarFactura => "Cargar factura",
        _ => Texto(accion)
    };

    private static void Agregar(HashSet<AccionOrdenCompra> acciones, AccionOrdenCompra accion, bool condicion)
    {
        if (condicion) acciones.Add(accion);
    }
}
