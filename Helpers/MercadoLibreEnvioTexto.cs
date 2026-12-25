using TheBuryProject.Models.Entities;

namespace TheBuryProject.Helpers;

/// <summary>
/// DEF-010: mapa único de los textos del envío de Mercado Libre. El estado interno se muestra con su nombre en español; el estado y
/// el subestado que manda Mercado Libre, como «Etiqueta (código)», para no perder el código original. Un código que no está en el
/// mapa se muestra crudo, sin ocultarlo; sin valor, null (la pantalla pone «—»).
/// </summary>
public static class MercadoLibreEnvioTexto
{
    public static string Interno(MercadoLibreShipmentEstadoInterno estado) => estado switch
    {
        MercadoLibreShipmentEstadoInterno.Pendiente => "Pendiente",
        MercadoLibreShipmentEstadoInterno.ListoParaDespachar => "Listo para despachar",
        MercadoLibreShipmentEstadoInterno.Despachado => "Despachado",
        MercadoLibreShipmentEstadoInterno.EnCamino => "En camino",
        MercadoLibreShipmentEstadoInterno.Entregado => "Entregado",
        MercadoLibreShipmentEstadoInterno.Cancelado => "Cancelado",
        MercadoLibreShipmentEstadoInterno.Demorado => "Demorado",
        MercadoLibreShipmentEstadoInterno.Desconocido => "Desconocido",
        _ => estado.ToString()
    };

    // Los códigos que lee MercadoLibreOrderService.MapearEstadoEnvio, más los habituales de la API de envíos.
    private static readonly Dictionary<string, string> Estados = new(StringComparer.OrdinalIgnoreCase)
    {
        ["pending"] = "Pendiente",
        ["to_be_agreed"] = "A convenir",
        ["handling"] = "En preparación",
        ["ready_to_ship"] = "Listo para despachar",
        ["shipped"] = "Despachado",
        ["delivered"] = "Entregado",
        ["not_delivered"] = "No entregado",
        ["cancelled"] = "Cancelado",
        ["canceled"] = "Cancelado",
        ["closed"] = "Cerrado"
    };

    private static readonly Dictionary<string, string> Subestados = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ready_to_print"] = "Etiqueta lista para imprimir",
        ["printed"] = "Etiqueta impresa",
        ["picked_up"] = "Retirado por el correo",
        ["dropped_off"] = "Entregado en el correo",
        ["in_hub"] = "En el centro de distribución",
        ["in_transit"] = "En tránsito",
        ["out_for_delivery"] = "En reparto",
        ["waiting_for_withdrawal"] = "Esperando que lo retiren",
        ["receiver_absent"] = "Destinatario ausente",
        ["returning_to_sender"] = "Volviendo al vendedor",
        ["returned"] = "Devuelto",
        ["delayed"] = "Demorado",
        ["stale"] = "Sin novedades",
        ["lost"] = "Perdido",
        ["damaged"] = "Dañado"
    };

    /// <summary>Estado del envío en Mercado Libre: «Listo para despachar (ready_to_ship)»; desconocido, el código crudo.</summary>
    public static string? Estado(string? codigo) => ConCodigo(codigo, Estados);

    /// <summary>Subestado del envío en Mercado Libre: «Etiqueta impresa (printed)»; desconocido, el código crudo.</summary>
    public static string? Subestado(string? codigo) => ConCodigo(codigo, Subestados);

    private static string? ConCodigo(string? codigo, Dictionary<string, string> mapa)
    {
        if (string.IsNullOrWhiteSpace(codigo))
            return null;

        var limpio = codigo.Trim();
        return mapa.TryGetValue(limpio, out var etiqueta) ? $"{etiqueta} ({limpio})" : limpio;
    }
}
