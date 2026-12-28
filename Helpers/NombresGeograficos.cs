using System.Globalization;
using System.Text;

namespace TheBuryProject.Helpers
{
    /// <summary>
    /// Clave para comparar nombres de lugares: sin tildes, en mayúsculas, sin signos y con las abreviaturas comunes escritas
    /// completas. Se aplica igual al dato cargado y al nombre oficial: «GRAL. BELGRANO» y «General Belgrano» dan la misma clave.
    /// </summary>
    public static class NombresGeograficos
    {
        private static readonly Dictionary<string, string> Abreviaturas = new(StringComparer.Ordinal)
        {
            ["GRAL"] = "GENERAL",
            ["CNEL"] = "CORONEL",
            ["TTE"] = "TENIENTE",
            ["PTE"] = "PRESIDENTE",
            ["DR"] = "DOCTOR",
            ["STA"] = "SANTA",
            ["STO"] = "SANTO",
            ["PBRO"] = "PRESBITERO",
            ["PQUE"] = "PARQUE",
        };

        public static string Comparable(string? texto)
        {
            if (string.IsNullOrWhiteSpace(texto))
                return string.Empty;

            var sb = new StringBuilder(texto.Length);
            foreach (var ch in texto.Trim().Normalize(NormalizationForm.FormD))
            {
                var categoria = CharUnicodeInfo.GetUnicodeCategory(ch);
                if (categoria is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark)
                    continue;
                // «º» y «ª» son letras para Unicode, pero acá son el signo de «1º de Mayo», igual que «°».
                sb.Append(char.IsLetterOrDigit(ch) && ch is not ('º' or 'ª') ? char.ToUpperInvariant(ch) : ' ');
            }

            var palabras = sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            for (var i = 0; i < palabras.Length; i++)
                if (Abreviaturas.TryGetValue(palabras[i], out var completa))
                    palabras[i] = completa;
            return string.Join(' ', palabras);
        }
    }
}
