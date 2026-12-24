using System.Globalization;
using System.IO.Compression;
using System.Text;
using ClosedXML.Excel;
using TheBuryProject.Helpers;

namespace TheBuryProject.Services.Planillas
{
    /// <summary>Un renglón de la planilla: su número (el que se ve en Excel o la línea del CSV) y sus celdas como texto.</summary>
    public sealed record FilaPlanilla(int Numero, string[] Celdas);

    /// <summary>
    /// Turnos para abrir o armar un libro de Excel: ClosedXML lo tiene entero en memoria (una lista de 50.000 filas ronda los
    /// 600 MB mientras se arma), así que el servidor trabaja con pocos a la vez, al leer y al escribir. El CSV no lo necesita.
    /// </summary>
    internal static class TurnoExcel
    {
        private static readonly SemaphoreSlim Libros = new(2, 2);

        public static Task<bool> EsperarAsync(TimeSpan espera, CancellationToken ct) => Libros.WaitAsync(espera, ct);

        public static void Liberar() => Libros.Release();
    }

    /// <summary>
    /// Planilla leída: las filas con contenido (la primera es el encabezado). <see cref="Ansi"/> indica un CSV guardado en
    /// Windows-1252, donde una celda que nadie tocó puede volver con «?» en lugar de lo que no entra en esa página de códigos.
    /// </summary>
    public sealed record HojaLeida(IReadOnlyList<FilaPlanilla> Filas, bool EsExcel, bool Ansi);

    /// <summary>
    /// Lee una planilla subida: reconoce por el contenido (no por el nombre) un libro de Excel (.xlsx) o un CSV del ERP, y
    /// devuelve las celdas como texto. Las dos lecturas terminan en la misma interpretación de celdas (<c>PlantillaCorreccion</c>).
    /// <list type="bullet">
    /// <item>CSV: «;», UTF-8 con o sin BOM y, si no es UTF-8 válido, Windows-1252 (lo que guarda Excel en español).</item>
    /// <item>Excel: la hoja «Datos» (o la primera visible). Una fórmula vale por el resultado que guardó Excel; una celda con
    /// error (#N/A, #¡VALOR!) o una fórmula sin resultado guardado rechazan el archivo indicando la celda.</item>
    /// <item>No se aceptan libros con macros ni el formato .xls, y el contenido descomprimido tiene un tope (un .xlsx es un
    /// .zip: un archivo chico puede descomprimirse en uno enorme).</item>
    /// </list>
    /// </summary>
    public static class LectorPlanilla
    {
        public const string HojaDatos = "Datos";

        /// <summary>
        /// Tope del contenido descomprimido de un .xlsx. Una planilla del ERP de 5.000 filas ronda los 10 MB descomprimidos; el
        /// libro abierto ocupa en memoria varias veces eso, por eso el tope es bajo y se leen pocos libros a la vez.
        /// </summary>
        public const long MaximoDescomprimido = 16L * 1024 * 1024;
        private const int MaximoEntradasZip = 2000;
        /// <summary>Ninguna planilla del ERP tiene tantas columnas: un dato perdido más allá no se procesa.</summary>
        public const int MaximoColumnas = 200;

        private static readonly CultureInfo EsAr = CultureInfo.GetCultureInfo("es-AR");

        /// <summary>Espera corta: un pedido que no consigue turno (<see cref="TurnoExcel"/>) responde enseguida en lugar de retener al servidor.</summary>
        private static readonly TimeSpan EsperaLibro = TimeSpan.FromSeconds(5);

        /// <summary>Windows-1252: la página de códigos con que Excel en español guarda «CSV (delimitado por comas)».</summary>
        private static readonly Encoding Ansi = CodePagesEncodingProvider.Instance.GetEncoding(1252)!;

        /// <summary>Lee la planilla. Con más de <paramref name="maximoFilas"/> filas de datos, la lectura se corta con un error.</summary>
        public static async Task<(HojaLeida? Hoja, string? Error)> LeerAsync(
            byte[] bytes, int maximoFilas = PlanillaService.MaximoFilas, CancellationToken ct = default)
        {
            if (bytes.Length == 0)
                return (null, "El archivo está vacío.");
            if (EsZip(bytes))
                return await LeerExcelAsync(bytes, maximoFilas, ct);
            if (EsLibroAntiguo(bytes))
                return (null, "Es un archivo de Excel 97-2003 (.xls). Abrilo en Excel y guardalo como «Libro de Excel (.xlsx)» o como CSV.");
            return LeerCsv(bytes, maximoFilas);
        }

        /// <summary>El texto como lo guardaría Excel en Windows-1252 (lo que no entra queda como «?»).</summary>
        public static string ComoAnsi(string texto) => Ansi.GetString(Ansi.GetBytes(texto));

        // ---- CSV ----------------------------------------------------------------------------------------------------------

        private static (HojaLeida? Hoja, string? Error) LeerCsv(byte[] bytes, int maximoFilas)
        {
            var (texto, esAnsi) = Decodificar(bytes);
            try
            {
                // La neutralización de fórmulas es propia del CSV (Excel guarda el texto como texto): se deshace acá, así las
                // celdas son las mismas que las de Excel. El encabezado más las filas de datos, y una de más para saber que se
                // pasa: el resto no se lee.
                var filas = CsvErp.Leer(new StringReader(texto))
                    .Select((celdas, i) => new FilaPlanilla(i + 1, RecortarVacias(celdas).Select(c => CsvErp.QuitarNeutralizacion(c) ?? string.Empty).ToArray()))
                    .Where(f => f.Celdas.Length > 0)
                    .Take(maximoFilas + 2)
                    .ToList();
                if (filas.Count > maximoFilas + 1)
                    return (null, $"La planilla tiene más de {maximoFilas:N0} filas; el máximo es {maximoFilas:N0}. Filtrá antes de descargarla.");
                return filas.Count == 0 ? (null, "El archivo está vacío.") : (new HojaLeida(filas, false, esAnsi), null);
            }
            catch (FormatException)
            {
                return (null, "El archivo no se pudo leer: tiene una celda con comillas sin cerrar. Guardalo de nuevo como CSV.");
            }
        }

        /// <summary>
        /// UTF-8 (con o sin BOM); si no es UTF-8 válido, Windows-1252 (no Latin-1: en Latin-1 las comillas tipográficas, la
        /// raya o el «…» de Excel serían caracteres de control invisibles y contarían como un cambio).
        /// </summary>
        private static (string Texto, bool Ansi) Decodificar(byte[] bytes)
        {
            var inicio = bytes.AsSpan().StartsWith(Encoding.UTF8.Preamble) ? Encoding.UTF8.Preamble.Length : 0;
            try
            {
                return (new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes, inicio, bytes.Length - inicio), false);
            }
            catch (DecoderFallbackException)
            {
                return (Ansi.GetString(bytes), true);
            }
        }

        // ---- Excel --------------------------------------------------------------------------------------------------------

        private static async Task<(HojaLeida? Hoja, string? Error)> LeerExcelAsync(byte[] bytes, int maximoFilas, CancellationToken ct)
        {
            if (RevisarZip(bytes) is { } invalido)
                return (null, invalido);

            if (!await TurnoExcel.EsperarAsync(EsperaLibro, ct))
                return (null, "Se están leyendo otras planillas en este momento. Probá de nuevo en un minuto.");
            try
            {
                using var libro = new XLWorkbook(new MemoryStream(bytes, writable: false));
                return LeerLibro(libro, maximoFilas);
            }
            // El archivo viene de afuera: cualquier falla al abrirlo o recorrerlo es un libro que no se puede leer.
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                return (null, "El archivo no se pudo abrir como libro de Excel. Abrilo en Excel y guardalo de nuevo como «Libro de Excel (.xlsx)».");
            }
            finally
            {
                TurnoExcel.Liberar();
            }
        }

        private static (HojaLeida? Hoja, string? Error) LeerLibro(XLWorkbook libro, int maximoFilas)
        {
            var hoja = libro.Worksheets.FirstOrDefault(h => string.Equals(h.Name, HojaDatos, StringComparison.OrdinalIgnoreCase))
                       ?? libro.Worksheets.FirstOrDefault(h => h.Visibility == XLWorksheetVisibility.Visible)
                       ?? libro.Worksheets.FirstOrDefault();
            if (hoja == null)
                return (null, "El libro de Excel no tiene hojas.");

            var porFila = new SortedDictionary<int, SortedDictionary<int, string>>();
            foreach (var celda in hoja.CellsUsed(XLCellsUsedOptions.Contents))
            {
                var (fila, columna) = (celda.Address.RowNumber, celda.Address.ColumnNumber);
                var (texto, error) = Texto(celda);
                if (error != null)
                    return (null, error);
                if (string.IsNullOrEmpty(texto))
                    continue;
                if (columna > MaximoColumnas)
                    return (null, $"La celda {celda.Address} tiene un dato fuera de las columnas de la planilla: borralo y volvé a subirla.");
                if (!porFila.TryGetValue(fila, out var celdas))
                {
                    // El encabezado más las filas de datos.
                    if (porFila.Count > maximoFilas)
                        return (null, $"La planilla tiene más de {maximoFilas:N0} filas; el máximo es {maximoFilas:N0}. Filtrá antes de descargarla.");
                    porFila[fila] = celdas = new SortedDictionary<int, string>();
                }
                celdas[columna] = texto;
            }

            var filas = porFila
                .Select(p =>
                {
                    var celdas = new string[p.Value.Keys.Max()];
                    Array.Fill(celdas, string.Empty);
                    foreach (var (columna, texto) in p.Value)
                        celdas[columna - 1] = texto;
                    return new FilaPlanilla(p.Key, RecortarVacias(celdas));
                })
                .Where(f => f.Celdas.Length > 0)
                .ToList();
            return filas.Count == 0 ? (null, "El archivo está vacío.") : (new HojaLeida(filas, true, false), null);
        }

        /// <summary>
        /// Texto de una celda de Excel. Una fórmula vale por el resultado que guardó Excel (sirve para calcular en la planilla).
        /// Los números se escriben con coma decimal y sin separador de miles, sin quedar ambiguos para la lectura de importes.
        /// </summary>
        private static (string? Texto, string? Error) Texto(IXLCell celda)
        {
            var valor = celda.CachedValue;
            if (celda.HasFormula && valor.IsBlank)
                return (null, $"La celda {celda.Address} tiene una fórmula sin resultado guardado. Abrí la planilla en Excel, guardala y volvé a subirla.");
            return valor.Type switch
            {
                XLDataType.Blank => (string.Empty, null),
                XLDataType.Text => (valor.GetText(), null),
                XLDataType.Boolean => (valor.GetBoolean() ? "SI" : "NO", null),
                XLDataType.Number => (Numero(valor.GetNumber()), null),
                XLDataType.DateTime => (Fecha(valor.GetDateTime()), null),
                XLDataType.TimeSpan => (valor.GetTimeSpan().ToString("c", CultureInfo.InvariantCulture), null),
                XLDataType.Error => (null, $"La celda {celda.Address} tiene un error de Excel ({valor}). Corregila y volvé a subir la planilla."),
                _ => (valor.ToString(), null),
            };
        }

        /// <summary>
        /// Un número de Excel como texto: entero sin decimales; con decimales, coma decimal y nunca exactamente tres decimales
        /// (en «1,500» no se sabría si es mil quinientos o uno y medio).
        /// </summary>
        public static string Numero(double numero)
        {
            if (double.IsNaN(numero) || double.IsInfinity(numero))
                return string.Empty;
            if (Math.Abs(numero) < 1e15 && numero == Math.Floor(numero))
                return numero.ToString("0", CultureInfo.InvariantCulture);
            var exacto = Math.Round((decimal)numero, 10, MidpointRounding.AwayFromZero);
            var texto = exacto.ToString("0.##########", EsAr);
            var coma = texto.IndexOf(',');
            return coma >= 0 && texto.Length - coma - 1 == 3 ? texto + "0" : texto;
        }

        private static string Fecha(DateTime fecha) =>
            fecha.TimeOfDay == TimeSpan.Zero
                ? fecha.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)
                : fecha.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture);

        /// <summary>
        /// Controla el .zip antes de abrirlo: ni macros ni un contenido descomprimido desmedido. Se cuenta lo que realmente sale
        /// al descomprimir (el tamaño declarado en el .zip puede mentir), con un corte apenas se pasa del tope.
        /// </summary>
        private static string? RevisarZip(byte[] bytes)
        {
            const string NoEsLibro = "El archivo no es un libro de Excel válido. Abrilo en Excel y guardalo como «Libro de Excel (.xlsx)».";
            try
            {
                using var zip = new ZipArchive(new MemoryStream(bytes, writable: false), ZipArchiveMode.Read);
                if (zip.Entries.Count > MaximoEntradasZip)
                    return NoEsLibro;
                if (zip.Entries.Any(e => e.FullName.EndsWith("vbaProject.bin", StringComparison.OrdinalIgnoreCase)))
                    return "El libro tiene macros. Guardalo como «Libro de Excel (.xlsx)», sin macros, y volvé a subirlo.";
                if (!zip.Entries.Any(e => e.FullName.Equals("xl/workbook.xml", StringComparison.OrdinalIgnoreCase)))
                    return NoEsLibro;

                var total = 0L;
                var buffer = new byte[81920];
                foreach (var entrada in zip.Entries)
                {
                    using var contenido = entrada.Open();
                    int leidos;
                    while ((leidos = contenido.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        total += leidos;
                        if (total > MaximoDescomprimido)
                            return "El libro de Excel es demasiado grande. Descargá una planilla más chica (filtrá antes) y volvé a subirla.";
                    }
                }
                return null;
            }
            catch (InvalidDataException)
            {
                return NoEsLibro;
            }
        }

        private static bool EsZip(byte[] bytes) =>
            bytes.Length >= 4 && bytes[0] == 0x50 && bytes[1] == 0x4B && bytes[2] == 0x03 && bytes[3] == 0x04;

        /// <summary>Firma de los documentos OLE (Excel 97-2003 .xls).</summary>
        private static bool EsLibroAntiguo(byte[] bytes) =>
            bytes.Length >= 8 && bytes.AsSpan(0, 8).SequenceEqual(new byte[] { 0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1 });

        private static string[] RecortarVacias(string[] celdas)
        {
            var fin = celdas.Length;
            while (fin > 0 && string.IsNullOrWhiteSpace(celdas[fin - 1]))
                fin--;
            return fin == celdas.Length ? celdas : celdas[..fin];
        }
    }
}
