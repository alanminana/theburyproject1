namespace TheBuryProject.Helpers;

/// <summary>
/// Datos que el contrato y el pagaré de crédito personal completan solos: la misma lista en la plantilla en uso
/// (ConfiguracionContratoCredito) y en el editor (PlantillaContratoCredito), con el ejemplo de la vista previa.
/// Los nombres son alias de <c>CatalogoDocumento.AliasesLegados</c>. No se ofrece <c>INTERES_MORA</c> (porcentaje
/// diario): solo coincide con un recargo del 0 % y el servicio pide reemplazarlo por <c>INTERES_MORA_TEXTO</c>.
/// </summary>
public static class VariablesContratoCredito
{
    public sealed record Variable(string Clave, string Descripcion, string Ejemplo);

    public sealed record Grupo(string Titulo, string Icono, IReadOnlyList<Variable> Variables);

    public static IReadOnlyList<Grupo> Grupos { get; } =
    [
        new("Vendedor", "storefront",
        [
            new("VENDEDOR_NOMBRE", "Nombre del vendedor", "Bury Hogar S.R.L."),
            new("VENDEDOR_DOMICILIO", "Domicilio del vendedor", "Av. Belgrano 1234, S. S. de Jujuy"),
            new("VENDEDOR_DNI", "Documento del vendedor", "—"),
            new("VENDEDOR_CUIT", "CUIT del vendedor", "30-71234567-8"),
        ]),
        new("Comprador", "person",
        [
            new("COMPRADOR_NOMBRE", "Nombre completo del comprador", "Martín Alberto Gómez"),
            new("COMPRADOR_TIPO_DOCUMENTO", "Tipo de documento del comprador", "DNI"),
            new("COMPRADOR_DNI", "Documento del comprador", "28.456.789"),
            new("COMPRADOR_CUIL", "CUIL del comprador", "20-28456789-3"),
            new("COMPRADOR_DOMICILIO", "Domicilio del comprador", "Lavalle 567"),
            new("COMPRADOR_LOCALIDAD", "Localidad del comprador", "Palpalá"),
            new("COMPRADOR_TELEFONO", "Teléfono del comprador", "388-4-555123"),
        ]),
        new("Garante", "handshake",
        [
            new("GARANTE_NOMBRE", "Nombre completo del garante", "Mariana Soledad Gómez"),
            new("GARANTE_DNI", "Documento del garante", "30.991.220"),
            new("GARANTE_DOMICILIO", "Domicilio del garante", "Lavalle 567"),
            new("GARANTE_RELACION", "Relación del garante con el comprador", "Cónyuge"),
        ]),
        new("Operación", "receipt_long",
        [
            new("NUMERO_CONTRATO", "Número del contrato", "CR-001051"),
            new("NUMERO_PAGARE", "Número del pagaré", "PG-001051"),
            new("FECHA_OPERACION", "Fecha de la venta", "03/06/2026"),
            new("FECHA_HORA_EMISION", "Fecha y hora de emisión del contrato", "03/06/2026 11:42"),
            new("PRODUCTOS_DETALLE", "Lista de productos de la venta", "1× Heladera no frost · 1× Smart TV 50\""),
        ]),
        new("Montos y cuotas", "payments",
        [
            new("PRECIO_TOTAL", "Total de la venta", "$ 720.000"),
            new("SALDO_FINANCIADO", "Monto financiado / total a pagar", "$ 540.000"),
            new("CANTIDAD_CUOTAS", "Cantidad de cuotas", "12"),
            new("VALOR_CUOTA", "Valor de cada cuota", "$ 45.000"),
            new("PLAN_CUOTAS", "Plan completo de cuotas con vencimientos", "Cuota 1 — 10/07/2026 — $ 45.000 … Cuota 12 — 10/06/2027 — $ 45.000"),
            new("INTERES_MORA_TEXTO", "Recargo por atraso, en palabras (sale de Crédito personal)",
                "la falta de pago en término devengará un interés punitorio del 0,15 % cada 1 día(s), calculado día a día sobre el saldo impago de cada cuota vencida"),
        ]),
        new("Sistema", "settings",
        [
            new("USUARIO_GENERACION", "Usuario que generó el contrato", "lfernandez"),
            new("SUCURSAL", "Sucursal", "Casa Central"),
            new("CAJA", "Caja", "Caja 1"),
        ]),
    ];

    public static int Total => Grupos.Sum(g => g.Variables.Count);

    /// <summary>Ejemplos de la vista previa: los de la lista y el porcentaje diario de las plantillas viejas, que siguen mostrándose.</summary>
    public static IReadOnlyDictionary<string, string> Ejemplos { get; } =
        Grupos.SelectMany(g => g.Variables)
            .Select(v => KeyValuePair.Create(v.Clave, v.Ejemplo))
            .Append(KeyValuePair.Create("INTERES_MORA", "0,15"))
            .ToDictionary(StringComparer.Ordinal);
}
