using System.Text.RegularExpressions;

namespace TheBuryProject.Services.Documentos
{
    /// <summary>
    /// Etapa 2 (C-12): reglas de los documentos de un crédito en dólares. El contexto marca <c>credito.enDolares</c>; los importes en pesos del
    /// crédito (un equivalente congelado) no se ofrecen como deuda, así que una plantilla escrita para pesos imprimiría blancos o, peor, una deuda en
    /// pesos que no existe. Por eso solo se emite una plantilla que trata la deuda si tiene su sección en dólares.
    /// </summary>
    public static class DocumentoDolares
    {
        public const string Marca = "credito.enDolares";
        public const string MarcaProvisoria = "documento.textoProvisorio";

        public const string LeyendaProvisoria =
            "TEXTO PROVISORIO — Las cláusulas de los créditos en dólares no están aprobadas por el asesor legal (C-12). Documento interno del laboratorio.";

        /// <summary>Datos del crédito que en un crédito en dólares quedan vacíos (equivalente en pesos congelado): no se exigen.</summary>
        public static readonly IReadOnlySet<string> VariablesSoloPesos = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "credito.total", "credito.saldo", "credito.montoFinanciado", "credito.importeCuota",
            "credito.saldoFinanciado", "credito.saldoFinanciadoFormato", "credito.saldoFinanciadoLetras", "cuotas"
        };

        private static readonly Regex SeccionDolares = new(@"\{\{\s*[#^]\s*credito\.enDolares\s*\}\}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex TrataDeuda = new(@"\{\{\s*[#^]?\s*(credito\.|cuotas|pagare\.|pago\.|imputaciones)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static bool EsContextoEnDolares(DocumentoContexto ctx) => ctx.TryResolver(Marca, out var v) && v is true;

        public static bool EsTextoProvisorio(DocumentoContexto ctx) => ctx.TryResolver(MarcaProvisoria, out var v) && v is true;

        /// <summary>La plantilla no usa datos de la deuda (crédito, cuotas, pagaré, pago) o tiene su sección <c>{{#credito.enDolares}}</c>.</summary>
        public static bool PlantillaAdmiteDolares(string? contenido)
            => string.IsNullOrEmpty(contenido) || !TrataDeuda.IsMatch(contenido) || SeccionDolares.IsMatch(contenido);

        public static string MotivoPlantillaSinDolares(string plantilla)
            => $"La plantilla «{plantilla}» no tiene la sección de créditos en dólares ({{{{#credito.enDolares}}}}): imprimiría la deuda en pesos. " +
               "Agregala desde Configuración → Documentos.";

        public static string? SinVariablesSoloPesos(string? requeridas)
            => requeridas is null ? null : string.Join(",", requeridas.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .Where(r => !VariablesSoloPesos.Contains(r)));

        /// <summary>El texto emitido lleva la leyenda provisoria al principio y al final mientras C-12 no esté resuelto.</summary>
        public static string ConLeyendaProvisoria(string texto)
            => LeyendaProvisoria + Environment.NewLine + Environment.NewLine + texto + Environment.NewLine + Environment.NewLine + LeyendaProvisoria;
    }
}
