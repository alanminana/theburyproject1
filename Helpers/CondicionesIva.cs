using System.Globalization;
using System.Text;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Helpers
{
    /// <summary>
    /// Textos y equivalencias de la condición del cliente frente al IVA (<see cref="CondicionIvaCliente"/>).
    /// </summary>
    public static class CondicionesIva
    {
        /// <summary>Condiciones que se ofrecen al cargar un cliente, en el orden del formulario.</summary>
        public static readonly IReadOnlyList<CondicionIvaCliente> Elegibles = new[]
        {
            CondicionIvaCliente.ConsumidorFinal,
            CondicionIvaCliente.ResponsableInscripto,
            CondicionIvaCliente.Monotributista,
            CondicionIvaCliente.Exento,
        };

        public static string Texto(CondicionIvaCliente condicion) => condicion switch
        {
            CondicionIvaCliente.ConsumidorFinal => "Consumidor Final",
            CondicionIvaCliente.ResponsableInscripto => "Responsable Inscripto",
            CondicionIvaCliente.Monotributista => "Responsable Monotributo",
            CondicionIvaCliente.Exento => "IVA Exento",
            CondicionIvaCliente.PendienteDeterminar => "Pendiente de determinar",
            _ => string.Empty
        };

        /// <summary>
        /// Texto que se imprime en los documentos. La condición pendiente no se imprime: un documento no afirma una
        /// condición que no se conoce (y nunca se la presenta como consumidor final).
        /// </summary>
        public static string? TextoParaDocumento(CondicionIvaCliente condicion) =>
            EsDeterminada(condicion) ? Texto(condicion) : null;

        public static bool EsDeterminada(CondicionIvaCliente condicion) =>
            condicion != CondicionIvaCliente.PendienteDeterminar && Enum.IsDefined(condicion);

        /// <summary>
        /// Traduce un texto libre (la condición por defecto de la empresa, por ejemplo) a la condición. Devuelve null si
        /// el texto no coincide con ninguna: no se adivina.
        /// </summary>
        public static CondicionIvaCliente? DesdeTexto(string? texto)
        {
            var normalizado = Normalizar(texto);
            if (normalizado.Length == 0)
                return null;

            return normalizado switch
            {
                "CF" or "CONSUMIDOR FINAL" => CondicionIvaCliente.ConsumidorFinal,
                "RI" or "RESPONSABLE INSCRIPTO" or "IVA RESPONSABLE INSCRIPTO" => CondicionIvaCliente.ResponsableInscripto,
                "MONOTRIBUTISTA" or "MONOTRIBUTO" or "RESPONSABLE MONOTRIBUTO" => CondicionIvaCliente.Monotributista,
                "EXENTO" or "IVA EXENTO" => CondicionIvaCliente.Exento,
                _ => null
            };
        }

        private static string Normalizar(string? texto)
        {
            if (string.IsNullOrWhiteSpace(texto))
                return string.Empty;

            var sinTildes = new StringBuilder();
            foreach (var c in texto.Trim().Normalize(NormalizationForm.FormD))
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                    sinTildes.Append(char.ToUpperInvariant(c));
            }
            return string.Join(' ', sinTildes.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
        }
    }
}
