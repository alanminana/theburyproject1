using System.Text.RegularExpressions;
using TheBuryProject.Services.Models;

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

        /// <summary>Uso interno: no es una variable que pueda elegir una plantilla.</summary>
        private const string PesosDeLaCotizacion = "_cotizacionEnPesos";

        public static void AplicarCotizacion(DocumentoContexto ctx, CotizacionImpresaUsd usd) => ctx.Set(PesosDeLaCotizacion, usd.EnPesos);

        /// <summary>
        /// Una cotización pactada en dólares cierra con el total en pesos y el dólar usado, como en su hoja y su PDF. Va en el texto emitido y no
        /// en la plantilla: así lo lleva cualquiera, también las que cada negocio ya tiene escritas. Si el documento no muestra dólares, queda igual.
        /// </summary>
        public static string ConPesosDeLaCotizacion(string texto, DocumentoContexto ctx)
            => ctx.Valores.GetValueOrDefault(PesosDeLaCotizacion) is string pesos && texto.Contains("US$", StringComparison.OrdinalIgnoreCase)
                ? texto.TrimEnd() + Environment.NewLine + Environment.NewLine + pesos
                : texto;

        /// <summary>
        /// El texto emitido lleva la leyenda provisoria al principio y al final mientras C-12 no esté resuelto. En un documento administrativo la
        /// marca <c>@@admin</c> sigue siendo la primera línea (si no, se imprimiría con otro formato).
        /// </summary>
        public static string ConLeyendaProvisoria(string texto)
        {
            var nl = Environment.NewLine;
            var cola = nl + nl + LeyendaProvisoria;
            if (!DocumentoLayout.EsAdministrativo(texto))
                return LeyendaProvisoria + nl + nl + texto + cola;

            var marca = texto.IndexOf(DocumentoLayout.MarcaAdministrativo, StringComparison.OrdinalIgnoreCase);
            var finLinea = texto.IndexOf('\n', marca);
            var cabecera = finLinea < 0 ? texto : texto[..(finLinea + 1)];
            var resto = finLinea < 0 ? string.Empty : texto[(finLinea + 1)..];
            return cabecera.TrimEnd('\r', '\n') + nl + LeyendaProvisoria + nl + nl + resto + cola;
        }
    }
}
