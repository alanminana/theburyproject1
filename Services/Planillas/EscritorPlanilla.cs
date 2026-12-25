using System.Globalization;
using System.Text;
using ClosedXML.Excel;
using TheBuryProject.Helpers;
using TheBuryProject.Services.CalidadDatos;

namespace TheBuryProject.Services.Planillas
{
    public enum FormatoPlanilla
    {
        Excel = 1,
        Csv = 2,
    }

    /// <summary>Cómo se escribe una columna en Excel (en CSV todo es texto).</summary>
    public enum TipoColumnaPlanilla
    {
        /// <summary>Texto, con formato de texto en Excel (no pierde ceros adelante ni pasa a notación científica).</summary>
        Texto,
        /// <summary>Número entero de referencia (el Id).</summary>
        Entero,
        /// <summary>Importe o cantidad: número, así se puede calcular con una fórmula.</summary>
        Numero,
        Fecha,
        /// <summary>La firma de la fila: texto, oculta y bloqueada.</summary>
        Control,
    }

    /// <summary>Una columna de la planilla: su encabezado, cómo se escribe y lo que dice la hoja «Instrucciones».</summary>
    public sealed record ColumnaPlanilla(
        string Encabezado,
        TipoColumnaPlanilla Tipo = TipoColumnaPlanilla.Texto,
        bool Editable = false,
        string? Lista = null,
        string? Ayuda = null);

    /// <summary>Lo que lleva una planilla: columnas, filas (texto, como en el CSV), instrucciones y listas de valores válidos.</summary>
    public sealed record ContenidoPlanilla(
        string Titulo,
        IReadOnlyList<ColumnaPlanilla> Columnas,
        IReadOnlyList<IReadOnlyList<string>> Filas,
        IReadOnlyList<string> Pasos,
        IReadOnlyDictionary<string, IReadOnlyList<ValorLista>> Listas,
        bool Proteger)
    {
        /// <summary>
        /// En Excel, hasta qué fila de datos llegan los desplegables y el filtro aunque la planilla venga con menos filas: la planilla
        /// de altas se baja vacía y se completa hacia abajo.
        /// </summary>
        public int FilasParaCompletar { get; init; }
    }

    public sealed record ArchivoPlanilla(byte[] Contenido, string Nombre, string TipoContenido);

    /// <summary>
    /// Escribe una planilla en Excel (.xlsx) o en el CSV del ERP, siempre desde la misma definición de columnas.
    /// <list type="bullet">
    /// <item>Excel: hoja «Datos» con el encabezado fijo y filtro; las columnas que se pueden cambiar tienen el título amarillo y,
    /// en una planilla para volver a subir, el resto queda bloqueado y la firma, oculta. Los textos van con formato de texto;
    /// los importes, como número. Nunca se escribe una fórmula: un texto que empieza con «=» queda como texto.</item>
    /// <item>Hojas «Instrucciones» (qué hacer y qué escribir en cada columna) y «Listas válidas» (con desplegables en Datos).</item>
    /// <item>CSV: «;», UTF-8 con BOM y fórmulas neutralizadas (<see cref="CsvErp"/>).</item>
    /// </list>
    /// </summary>
    public static class EscritorPlanilla
    {
        public const string HojaInstrucciones = "Instrucciones";
        public const string HojaListas = "Listas válidas";
        public const string TipoExcel = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
        public const string TipoCsv = "text/csv; charset=utf-8";

        private static readonly XLColor TituloEditable = XLColor.FromHtml("#FDE68A");
        private static readonly XLColor TituloReferencia = XLColor.FromHtml("#E5E7EB");
        private static readonly CultureInfo EsAr = CultureInfo.GetCultureInfo("es-AR");

        /// <summary>Lo que se le dice a quien descarga cuando no hubo turno para armar el Excel.</summary>
        public const string SinTurno = "Se están armando otras planillas de Excel en este momento. Probá de nuevo en un minuto o bajala en CSV.";

        /// <summary>El pedido ya está descargando: espera su turno más que una lectura antes de avisar.</summary>
        private static readonly TimeSpan EsperaEscritura = TimeSpan.FromSeconds(20);

        /// <summary>
        /// La planilla en el formato pedido. Null si no hubo turno para armar el Excel (<see cref="TurnoExcel"/>; el CSV no lo
        /// necesita): avisar con <see cref="SinTurno"/>.
        /// </summary>
        public static async Task<ArchivoPlanilla?> EscribirAsync(
            FormatoPlanilla formato, string nombreBase, ContenidoPlanilla contenido, CancellationToken ct = default)
        {
            if (formato == FormatoPlanilla.Csv)
                return new ArchivoPlanilla(Csv(contenido), $"{nombreBase}-{Sello()}.csv", TipoCsv);
            if (!await TurnoExcel.EsperarAsync(EsperaEscritura, ct))
                return null;
            try
            {
                return new ArchivoPlanilla(Excel(contenido, ct), $"{nombreBase}-{Sello()}.xlsx", TipoExcel);
            }
            finally
            {
                TurnoExcel.Liberar();
            }
        }

        public static byte[] Csv(ContenidoPlanilla contenido)
        {
            var sb = new StringBuilder();
            Linea(sb, contenido.Columnas.Select(c => c.Encabezado));
            foreach (var fila in contenido.Filas)
                Linea(sb, fila);
            return CsvErp.ConBom(sb.ToString());
        }

        /// <summary>El libro de Excel. Armarlo ocupa mucha memoria: fuera de las pruebas, por <see cref="EscribirAsync"/>, que toma turno.</summary>
        public static byte[] Excel(ContenidoPlanilla contenido, CancellationToken ct = default)
        {
            using var libro = new XLWorkbook();
            var datos = libro.AddWorksheet(LectorPlanilla.HojaDatos);
            var columnas = contenido.Columnas;
            var ultimaFila = Math.Max(2, Math.Max(contenido.Filas.Count, contenido.FilasParaCompletar) + 1);

            for (var c = 0; c < columnas.Count; c++)
            {
                var columna = columnas[c];
                var titulo = datos.Cell(1, c + 1);
                titulo.Value = columna.Encabezado;
                titulo.Style.Font.Bold = true;
                titulo.Style.Alignment.WrapText = true;
                titulo.Style.Alignment.Vertical = XLAlignmentVerticalValues.Top;
                titulo.Style.Fill.BackgroundColor = columna.Editable ? TituloEditable : TituloReferencia;

                var columnaHoja = datos.Column(c + 1);
                columnaHoja.Style.NumberFormat.Format = columna.Tipo switch
                {
                    TipoColumnaPlanilla.Numero => "#,##0.00",
                    TipoColumnaPlanilla.Entero => "0",
                    TipoColumnaPlanilla.Fecha => "dd/mm/yyyy",
                    _ => "@",
                };
                if (contenido.Proteger && columna.Editable)
                    columnaHoja.Style.Protection.Locked = false;
            }

            for (var f = 0; f < contenido.Filas.Count; f++)
            {
                // Si quien descarga se fue, no se sigue armando un libro que nadie va a recibir.
                if (f % 1000 == 0)
                    ct.ThrowIfCancellationRequested();
                var fila = contenido.Filas[f];
                for (var c = 0; c < columnas.Count && c < fila.Count; c++)
                    Poner(datos.Cell(f + 2, c + 1), columnas[c].Tipo, fila[c]);
            }

            datos.SheetView.FreezeRows(1);
            datos.Range(1, 1, ultimaFila, columnas.Count).SetAutoFilter();
            for (var c = 0; c < columnas.Count; c++)
            {
                var columnaHoja = datos.Column(c + 1);
                if (columnas[c].Tipo == TipoColumnaPlanilla.Control)
                {
                    columnaHoja.Width = 12;
                    columnaHoja.Hide();
                    continue;
                }
                var largo = contenido.Filas.Take(200).Select(f => c < f.Count ? f[c].Length : 0).DefaultIfEmpty(0).Max();
                columnaHoja.Width = Math.Clamp(Math.Max(largo, Math.Min(columnas[c].Encabezado.Length, 24)) + 2, 10, 60);
            }

            var listas = libro.AddWorksheet(HojaListas);
            var posiciones = EscribirListas(listas, contenido.Listas);
            AgregarDesplegables(datos, listas, columnas, contenido.Listas, posiciones, ultimaFila);

            var instrucciones = libro.AddWorksheet(HojaInstrucciones);
            EscribirInstrucciones(instrucciones, contenido);

            if (contenido.Proteger)
            {
                // Contra un cambio por error, no contra alguien decidido (Excel deja desproteger la hoja): lo que garantiza
                // que una fila alterada no se aplique es la firma de cada fila.
                datos.Protect(allowedElements:
                    XLSheetProtectionElements.SelectEverything | XLSheetProtectionElements.FormatColumns
                    | XLSheetProtectionElements.FormatRows | XLSheetProtectionElements.AutoFilter);
            }

            datos.SetTabActive();
            using var salida = new MemoryStream();
            libro.SaveAs(salida);
            return salida.ToArray();
        }

        private static void Poner(IXLCell celda, TipoColumnaPlanilla tipo, string? texto)
        {
            var valor = texto ?? string.Empty;
            if (valor.Length == 0)
                return;
            switch (tipo)
            {
                case TipoColumnaPlanilla.Entero when long.TryParse(valor, NumberStyles.Integer, CultureInfo.InvariantCulture, out var entero):
                    celda.Value = entero;
                    return;
                case TipoColumnaPlanilla.Numero when PlantillaCorreccion.LeerImporte(valor, out var numero) == null:
                    celda.Value = (double)numero;
                    return;
                case TipoColumnaPlanilla.Fecha when DateTime.TryParseExact(valor, "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var fecha):
                    celda.Value = fecha;
                    return;
                default:
                    // Un texto que empieza con «=» queda como texto: ClosedXML solo escribe fórmulas con FormulaA1. Uno que empieza
                    // con apóstrofo lo perdería: ClosedXML toma el primero como el prefijo de texto de Excel y lo saca del valor,
                    // así que se duplica y el dato vuelve igual al subir la planilla.
                    celda.Value = valor.StartsWith('\'') ? "'" + valor : valor;
                    return;
            }
        }

        /// <summary>Una columna por lista (y otra con el nombre de cada valor, si lo tiene). Devuelve la columna de cada lista.</summary>
        private static Dictionary<string, int> EscribirListas(IXLWorksheet hoja, IReadOnlyDictionary<string, IReadOnlyList<ValorLista>> listas)
        {
            var posiciones = new Dictionary<string, int>(StringComparer.Ordinal);
            var c = 1;
            foreach (var (nombre, valores) in listas)
            {
                posiciones[nombre] = c;
                Titulo(hoja.Cell(1, c), nombre);
                hoja.Column(c).Style.NumberFormat.Format = "@";
                for (var i = 0; i < valores.Count; i++)
                    hoja.Cell(i + 2, c).Value = valores[i].Valor;
                hoja.Column(c).Width = Ancho(nombre, valores.Select(v => v.Valor));
                c++;
                if (valores.Any(v => v.Detalle != null))
                {
                    Titulo(hoja.Cell(1, c), $"{nombre}: nombre");
                    for (var i = 0; i < valores.Count; i++)
                        hoja.Cell(i + 2, c).Value = valores[i].Detalle ?? string.Empty;
                    hoja.Column(c).Width = Ancho(nombre, valores.Select(v => v.Detalle ?? string.Empty));
                    c++;
                }
                c++; // una columna vacía entre listas
            }
            if (listas.Count == 0)
                hoja.Cell(1, 1).Value = "Esta planilla no tiene listas de valores.";
            hoja.SheetView.FreezeRows(1);
            return posiciones;

            static void Titulo(IXLCell celda, string texto)
            {
                celda.Value = texto;
                celda.Style.Font.Bold = true;
                celda.Style.Fill.BackgroundColor = TituloReferencia;
            }

            static double Ancho(string titulo, IEnumerable<string> valores) =>
                Math.Clamp(Math.Max(titulo.Length, valores.Select(v => v.Length).DefaultIfEmpty(0).Max()) + 2, 12, 60);
        }

        private static void AgregarDesplegables(
            IXLWorksheet datos, IXLWorksheet listas, IReadOnlyList<ColumnaPlanilla> columnas,
            IReadOnlyDictionary<string, IReadOnlyList<ValorLista>> valores, IReadOnlyDictionary<string, int> posiciones, int ultimaFila)
        {
            for (var c = 0; c < columnas.Count; c++)
            {
                var columna = columnas[c];
                if (!columna.Editable || columna.Lista is not { } lista || !posiciones.TryGetValue(lista, out var columnaLista)
                    || valores[lista].Count == 0)
                    continue;
                var validacion = datos.Range(2, c + 1, ultimaFila, c + 1).CreateDataValidation();
                validacion.List(listas.Range(2, columnaLista, valores[lista].Count + 1, columnaLista), true);
                validacion.IgnoreBlanks = true;
                validacion.ShowErrorMessage = true;
                validacion.ErrorStyle = XLErrorStyle.Stop;
                validacion.ErrorTitle = "Valor no válido";
                validacion.ErrorMessage = $"Elegí un valor de la lista. Los valores válidos están en la hoja «{HojaListas}», columna «{lista}».";
            }
        }

        private static void EscribirInstrucciones(IXLWorksheet hoja, ContenidoPlanilla contenido)
        {
            hoja.Column(1).Width = 34;
            hoja.Column(2).Width = 16;
            hoja.Column(3).Width = 90;
            hoja.Style.Alignment.WrapText = true;
            hoja.Style.Alignment.Vertical = XLAlignmentVerticalValues.Top;

            var titulo = hoja.Cell(1, 1);
            titulo.Value = contenido.Titulo;
            titulo.Style.Font.Bold = true;
            titulo.Style.Font.FontSize = 14;
            hoja.Range(1, 1, 1, 3).Merge();

            var fila = 3;
            foreach (var paso in contenido.Pasos)
            {
                hoja.Cell(fila, 1).Value = paso;
                hoja.Range(fila, 1, fila, 3).Merge();
                hoja.Row(fila).Height = 30;
                fila++;
            }

            fila++;
            string[] encabezado = ["Columna", "¿Se puede cambiar?", "Qué escribir"];
            for (var c = 0; c < encabezado.Length; c++)
            {
                var celda = hoja.Cell(fila, c + 1);
                celda.Value = encabezado[c];
                celda.Style.Font.Bold = true;
                celda.Style.Fill.BackgroundColor = TituloReferencia;
            }
            fila++;
            foreach (var columna in contenido.Columnas.Where(c => c.Tipo != TipoColumnaPlanilla.Control))
            {
                hoja.Cell(fila, 1).Value = columna.Encabezado;
                hoja.Cell(fila, 2).Value = columna.Editable ? "Sí" : "No";
                if (columna.Editable)
                    hoja.Cell(fila, 1).Style.Fill.BackgroundColor = TituloEditable;
                hoja.Cell(fila, 3).Value = columna.Ayuda ?? (columna.Editable ? string.Empty : "De referencia: no la cambies.");
                fila++;
            }
        }

        private static void Linea(StringBuilder sb, IEnumerable<string> celdas) =>
            sb.Append(string.Join(CsvErp.Separador, celdas.Select(CsvErp.Celda))).Append("\r\n");

        private static string Sello() => DateTime.UtcNow.AHoraComercial().ToString("yyyyMMdd-HHmm", EsAr);
    }
}
