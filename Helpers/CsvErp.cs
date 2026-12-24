using System.Globalization;
using System.Text;

namespace TheBuryProject.Helpers
{
    /// <summary>
    /// CSV del ERP: separador «;», UTF-8 con BOM (Excel rompe tildes sin él), comillas dobles con "" de escape y
    /// neutralización de fórmulas (CWE-1236). Lo usan las exportaciones y la lectura del paquete de importación y de los
    /// archivos de corrección de Calidad de datos.
    /// </summary>
    public static class CsvErp
    {
        public const char Separador = ';';

        /// <summary>
        /// Celda entre comillas. Excel y LibreOffice evalúan una celda que empieza con = + - @ (o tab/CR) aunque vaya entre
        /// comillas: al texto se le antepone un apóstrofo; un número legítimo (p. ej. "-15.50") no se altera.
        /// </summary>
        public static string Celda(string? valor)
        {
            var texto = valor ?? string.Empty;
            if (Neutralizable(texto))
                texto = "'" + texto;
            return "\"" + texto.Replace("\"", "\"\"") + "\"";
        }

        /// <summary>Quita el apóstrofo que <see cref="Celda"/> antepuso al exportar (solo ese, no cualquier apóstrofo inicial).</summary>
        public static string? QuitarNeutralizacion(string? valor) =>
            valor is { Length: > 1 } && valor[0] == '\'' && Neutralizable(valor[1..]) ? valor[1..] : valor;

        /// <summary>
        /// Lo que <see cref="Celda"/> neutraliza: una fórmula, o apóstrofos seguidos de una fórmula (así un «'=x» propio vuelve
        /// igual después de exportarlo e importarlo).
        /// </summary>
        private static bool Neutralizable(string texto)
        {
            // Iterativo (no recursivo): una celda con miles de apóstrofos no puede agotar la pila. Equivale a saltear los
            // apóstrofos iniciales y mirar el resto, porque nada que empiece con apóstrofo requiere neutralizarse.
            var inicio = 0;
            while (inicio < texto.Length && texto[inicio] == '\'')
                inicio++;
            return RequiereNeutralizar(texto.AsSpan(inicio));
        }

        public static bool RequiereNeutralizar(string texto) => RequiereNeutralizar(texto.AsSpan());

        private static bool RequiereNeutralizar(ReadOnlySpan<char> texto) =>
            texto.Length > 0
            && texto[0] is '=' or '+' or '-' or '@' or '\t' or '\r'
            && !decimal.TryParse(texto, NumberStyles.Number, CultureInfo.InvariantCulture, out _);

        public static byte[] ConBom(string contenido)
        {
            var utf8ConBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);
            return utf8ConBom.GetPreamble().Concat(utf8ConBom.GetBytes(contenido)).ToArray();
        }

        /// <summary>
        /// Lee registros CSV (RFC 4180 con «;»): comillas opcionales, "" dentro de comillas, saltos de línea dentro de una
        /// celda entre comillas. El BOM lo descarta el StreamReader. Lanza <see cref="FormatException"/> ante comillas sin
        /// cerrar.
        /// </summary>
        public static IEnumerable<string[]> Leer(TextReader lector)
        {
            var celdas = new List<string>();
            var celda = new StringBuilder();
            var entreComillas = false;
            var registroIniciado = false;
            int c;
            while ((c = lector.Read()) != -1)
            {
                var ch = (char)c;
                registroIniciado = true;
                if (entreComillas)
                {
                    if (ch == '"')
                    {
                        if (lector.Peek() == '"')
                        {
                            lector.Read();
                            celda.Append('"');
                        }
                        else
                        {
                            entreComillas = false;
                        }
                    }
                    else
                    {
                        celda.Append(ch);
                    }
                    continue;
                }

                switch (ch)
                {
                    case '"' when celda.Length == 0:
                        entreComillas = true;
                        break;
                    case Separador:
                        celdas.Add(celda.ToString());
                        celda.Clear();
                        break;
                    case '\r':
                        break;
                    case '\n':
                        celdas.Add(celda.ToString());
                        celda.Clear();
                        yield return celdas.ToArray();
                        celdas.Clear();
                        registroIniciado = false;
                        break;
                    default:
                        celda.Append(ch);
                        break;
                }
            }

            if (entreComillas)
                throw new FormatException("El archivo tiene una celda entre comillas sin cerrar.");
            if (registroIniciado)
            {
                celdas.Add(celda.ToString());
                yield return celdas.ToArray();
            }
        }
    }
}
