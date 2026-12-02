using ClosedXML.Excel;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Services
{
    /// <summary>§19: la referencia en USD en las exportaciones del reporte de ventas. Lo histórico no cambia de lugar.</summary>
    public partial class ReporteService
    {
        private const string SinCotizacionRegistrada = "Sin cotización registrada";

        private static string NotaReferenciaUsd(ResumenReferenciaUsdViewModel u) =>
            "Referencia en US$: importe histórico dividido por la cotización guardada con la operación; las operaciones " +
            "sin cotización no se completan. " +
            (u.CotizacionActual is { } actual
                ? $"Rentabilidad estimada actual (ganancia histórica revaluada): la ganancia en US$ a la cotización aplicada hoy (${actual:N2}); " +
                  "no usa costos ni precios actuales."
                : "En modo pesos no hay cotización aplicada: no se calculan equivalentes actuales.");

        private static string CoberturaReferenciaUsd(ResumenReferenciaUsdViewModel u) =>
            $"Con cotización: {u.VentasConCotizacion} venta(s). Sin cotización (fuera de los totales en US$): " +
            $"{u.VentasSinCotizacion} venta(s) y {u.DevolucionesSinCotizacion} devolución(es).";

        private static void AgregarHojaReferenciaUsd(XLWorkbook libro, ReporteVentasResultadoViewModel reporte)
        {
            var u = reporte.ReferenciaUsd!;
            var hoja = libro.Worksheets.Add("Referencia USD");
            hoja.Cell(1, 1).Value = NotaReferenciaUsd(u);
            hoja.Cell(2, 1).Value = CoberturaReferenciaUsd(u);

            string[] encabezados =
            {
                "Nº Venta", "Fecha", "Cotización de la operación ($ por US$)", "Total histórico ($)", "Total (US$)",
                "Total, equivalente actual ($)", "Costo histórico ($)", "Costo (US$)", "Ganancia histórica ($)",
                "Ganancia (US$)", "Ganancia estimada actual ($)"
            };
            for (var i = 0; i < encabezados.Length; i++)
                hoja.Cell(4, i + 1).Value = encabezados[i];
            var cabecera = hoja.Range(4, 1, 4, encabezados.Length);
            cabecera.Style.Font.Bold = true;
            cabecera.Style.Fill.BackgroundColor = XLColor.LightBlue;

            // Sin dato la celda queda vacía: no se escribe un cero inventado.
            void Poner(int fila, int columna, decimal? valor, int decimales = 2)
            {
                if (valor.HasValue)
                    hoja.Cell(fila, columna).Value = Math.Round(valor.Value, decimales, MidpointRounding.AwayFromZero);
            }

            var fila = 5;
            foreach (var v in reporte.Ventas)
            {
                hoja.Cell(fila, 1).Value = v.NumeroVenta;
                hoja.Cell(fila, 2).Value = v.FechaVenta;
                if (v.CotizacionAplicada.HasValue)
                    Poner(fila, 3, v.CotizacionAplicada, 4);
                else
                    hoja.Cell(fila, 3).Value = SinCotizacionRegistrada;
                var sinGanancia = v.SinCostoRegistrado && v.IngresoNetoSinCosto == v.IngresoNeto;
                Poner(fila, 4, v.Total);
                Poner(fila, 5, v.TotalUsd, 4);
                Poner(fila, 6, v.TotalEquivalenteActual);
                Poner(fila, 7, sinGanancia ? null : v.Costo);
                Poner(fila, 8, v.CostoUsd, 4);
                Poner(fila, 9, sinGanancia ? null : v.Ganancia);
                Poner(fila, 10, v.GananciaUsd, 4);
                Poner(fila, 11, v.GananciaEstimadaActual);
                fila++;
            }

            hoja.Cell(fila, 1).Value = "Operaciones con cotización (ventas brutas; ganancias netas de devoluciones):";
            hoja.Cell(fila, 1).Style.Font.Bold = true;
            if (u.HayReferencia)
            {
                Poner(fila, 5, u.TotalVentasUsd, 4);
                Poner(fila, 4, u.TotalVentasHistorico);
                Poner(fila, 6, u.TotalVentasEquivalenteActual);
                Poner(fila, 9, u.GananciaHistorica);
                Poner(fila, 10, u.GananciaUsd, 4);
                Poner(fila, 11, u.GananciaEstimadaActual);
            }

            hoja.Range(5, 2, fila, 2).Style.DateFormat.Format = "dd/mm/yyyy";
            foreach (var columna in new[] { 4, 6, 7, 9, 11 })
                hoja.Range(5, columna, fila, columna).Style.NumberFormat.Format = "$#,##0.00";
            foreach (var columna in new[] { 5, 8, 10 })
                hoja.Range(5, columna, fila, columna).Style.NumberFormat.Format = "\"US$ \"#,##0.00##";
            hoja.Range(5, 3, fila, 3).Style.NumberFormat.Format = "#,##0.00##";
            // Las dos notas de arriba no deben fijar el ancho de la primera columna.
            hoja.Columns().AdjustToContents(4, fila);
        }

        private static void ComponerReferenciaUsdPdf(IContainer contenedor, ReporteVentasResultadoViewModel reporte)
        {
            var u = reporte.ReferenciaUsd!;
            var hayActual = u.CotizacionActual.HasValue;
            static string Ars(decimal? v) => v.HasValue ? $"${v.Value:N2}" : "—";
            static string Usd(decimal? v) => TheBuryProject.Helpers.FormatoUsd.TextoOGuion(v);

            contenedor.Column(columna =>
            {
                columna.Spacing(4);
                columna.Item().Text("Referencia en dólares").SemiBold().FontSize(13);
                columna.Item().Text(NotaReferenciaUsd(u)).FontSize(8);
                columna.Item().Text(CoberturaReferenciaUsd(u)).FontSize(8);
                if (u.HayReferencia)
                    columna.Item().Text(
                        $"Ganancia neta de devoluciones (ventas brutas): rentabilidad histórica {Ars(u.GananciaHistorica)} · {Usd(u.GananciaUsd)}" +
                        (hayActual ? $" · estimada actual {Ars(u.GananciaEstimadaActual)}" : "")).FontSize(9).Bold();

                columna.Item().Table(tabla =>
                {
                    var titulos = new List<string> { "Nº Venta", "Cotización operación", "Total histórico", "Total US$" };
                    if (hayActual) titulos.Add("Total equiv. actual");
                    titulos.AddRange(new[] { "Ganancia histórica", "Ganancia US$" });
                    if (hayActual) titulos.Add("Ganancia estimada actual");

                    tabla.ColumnsDefinition(c =>
                    {
                        for (var i = 0; i < titulos.Count; i++)
                            c.RelativeColumn();
                    });
                    tabla.Header(h =>
                    {
                        foreach (var titulo in titulos)
                            h.Cell().Background(Colors.Grey.Lighten2).Padding(3).Text(titulo).FontSize(8).Bold();
                    });

                    foreach (var v in FilasDelPdfDeVentas(reporte))
                    {
                        void Celda(string texto) => tabla.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2)
                            .Padding(3).Text(texto).FontSize(8);

                        Celda(v.NumeroVenta);
                        Celda(v.CotizacionAplicada.HasValue ? Ars(v.CotizacionAplicada) : "Sin cotización");
                        Celda(Ars(v.Total));
                        Celda(Usd(v.TotalUsd));
                        if (hayActual) Celda(Ars(v.TotalEquivalenteActual));
                        Celda(v.CotizacionAplicada.HasValue && v.GananciaUsd.HasValue ? Ars(v.Ganancia) : "—");
                        Celda(Usd(v.GananciaUsd));
                        if (hayActual) Celda(Ars(v.GananciaEstimadaActual));
                    }
                });
            });
        }
    }
}
