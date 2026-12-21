using TheBuryProject.Helpers;
using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;

namespace TheBuryProject.Services;

public sealed class CotizacionPdfService : ICotizacionPdfService
{
    private static readonly CultureInfo CulturaMonetaria = CultureInfo.GetCultureInfo("es-AR");
    private static readonly string ColorNegro = "#111827";
    private static readonly string ColorGrisOscuro = "#4B5563";
    private static readonly string ColorGrisBorde = "#D1D5DB";
    private static readonly string ColorGrisFondo = "#F3F4F6";
    private static readonly string ColorVerde = "#059669";
    private static readonly string ColorAmbar = "#D97706";
    private static readonly string ColorRojo = "#DC2626";
    private static readonly string ColorGrisMedio = "#6B7280";

    public byte[] Generar(CotizacionResultado cotizacion) => Generar(cotizacion, incluirDescuentos: true);

    public byte[] Generar(CotizacionResultado cotizacion, bool incluirDescuentos)
    {
        QuestPDF.Settings.License = LicenseType.Community;
        var usd = CotizacionImpresaUsd.De(cotizacion, incluirDescuentos); // null: en pesos, como siempre

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(1.8f, Unit.Centimetre);
                page.PageColor(Colors.White);
                page.DefaultTextStyle(x => x.FontSize(10).FontFamily(Fonts.Arial));

                page.Header().Element(c => RenderHeader(c, cotizacion));
                page.Content().PaddingTop(16).Column(col =>
                {
                    col.Spacing(12);
                    col.Item().Element(c => RenderSectionGrid(c, cotizacion, usd));
                    col.Item().Element(c => RenderTablaProductos(c, cotizacion, incluirDescuentos, usd));
                    RenderAjustePago(col, cotizacion, usd);
                    if (usd is null)
                        col.Item().Element(c => RenderTotales(c, cotizacion, incluirDescuentos));
                    else
                        RenderTotalesUsd(col, usd);
                    if (!string.IsNullOrWhiteSpace(cotizacion.Observaciones))
                        col.Item().Element(c => RenderObservaciones(c, cotizacion.Observaciones!));
                    if (usd is null && cotizacion.CotizacionAplicada is { } dolar)
                        col.Item().Text(NotaDolar(dolar)).FontSize(8).FontColor(ColorGrisOscuro);
                    col.Item().Element(RenderDisclaimer);
                });
                page.Footer().Element(RenderFooter);
            });
        }).GeneratePdf();
    }

    /// <summary>Referencia informativa: los importes comerciales son en pesos y la vigencia no cambia.</summary>
    internal static string NotaDolar(decimal pesosPorDolar) =>
        $"Referencia informativa: cotización del dólar aplicada al emitir, {pesosPorDolar.ToString("C2", CulturaMonetaria)} " +
        "por dólar. Todos los importes de este presupuesto están en pesos; la referencia no modifica su vigencia.";

    private static void RenderHeader(IContainer container, CotizacionResultado cotizacion)
    {
        container.BorderBottom(2).BorderColor(ColorNegro).PaddingBottom(12).Row(row =>
        {
            row.RelativeItem().Column(col =>
            {
                col.Item().Text("The Bury Project").FontSize(20).Bold().FontColor(ColorNegro);
                col.Item().Text("Cotización de venta").FontSize(9).FontColor(ColorGrisOscuro);
                col.Item().PaddingTop(6).Text(EstadoTexto(cotizacion.Estado))
                    .FontSize(9).Bold().FontColor(EstadoColor(cotizacion.Estado));
            });

            row.ConstantItem(180).Border(2).BorderColor(ColorNegro).Column(col =>
            {
                col.Item()
                    .BorderBottom(2).BorderColor(ColorNegro)
                    .Padding(8)
                    .AlignCenter()
                    .Text("COTIZACIÓN").FontSize(14).Bold().FontColor(ColorNegro);

                col.Item().Padding(10).Column(inner =>
                {
                    inner.Spacing(3);
                    inner.Item().Row(r =>
                    {
                        r.ConstantItem(55).Text("Nro.").Bold().FontSize(9).FontColor(ColorGrisOscuro);
                        r.RelativeItem().Text(cotizacion.Numero).FontSize(9).Bold();
                    });
                    inner.Item().Row(r =>
                    {
                        r.ConstantItem(55).Text("Fecha").Bold().FontSize(9).FontColor(ColorGrisOscuro);
                        r.RelativeItem().Text(cotizacion.Fecha.AHoraComercial().ToString("dd/MM/yyyy")).FontSize(9);
                    });
                    if (cotizacion.FechaVencimiento.HasValue)
                    {
                        inner.Item().Row(r =>
                        {
                            r.ConstantItem(55).Text("Vence").Bold().FontSize(9).FontColor(ColorGrisOscuro);
                            r.RelativeItem().Text(cotizacion.FechaVencimiento.Value.ToString("dd/MM/yyyy")).FontSize(9);
                        });
                    }
                });
            });
        });
    }

    private static void RenderSectionGrid(IContainer container, CotizacionResultado cotizacion, CotizacionImpresaUsd? usd)
    {
        var cliente = cotizacion.ClienteNombre ?? cotizacion.NombreClienteLibre ?? "Cliente mostrador";

        container.Row(row =>
        {
            row.RelativeItem().Border(1).BorderColor(ColorGrisBorde).Padding(12).Column(col =>
            {
                col.Item().Text("CLIENTE").FontSize(9).Bold().FontColor(ColorNegro);
                col.Item().PaddingTop(6).Row(r =>
                {
                    r.ConstantItem(70).Text("Nombre").FontSize(9).FontColor(ColorGrisOscuro).Bold();
                    r.RelativeItem().Text(cliente).FontSize(9);
                });
                if (!string.IsNullOrWhiteSpace(cotizacion.TelefonoClienteLibre))
                {
                    col.Item().Row(r =>
                    {
                        r.ConstantItem(70).Text("Teléfono").FontSize(9).FontColor(ColorGrisOscuro).Bold();
                        r.RelativeItem().Text(cotizacion.TelefonoClienteLibre).FontSize(9);
                    });
                }
            });

            row.ConstantItem(10);

            row.RelativeItem().Border(1).BorderColor(ColorGrisBorde).Padding(12).Column(col =>
            {
                col.Item().Text("PAGO SELECCIONADO").FontSize(9).Bold().FontColor(ColorNegro);
                if (cotizacion.MedioPagoSeleccionado.HasValue)
                {
                    col.Item().PaddingTop(6).Row(r =>
                    {
                        r.ConstantItem(70).Text("Medio").FontSize(9).FontColor(ColorGrisOscuro).Bold();
                        r.RelativeItem().Text(CotizacionPagoUi.Nombre(cotizacion.MedioPagoSeleccionado.Value)).FontSize(9);
                    });
                    if (!string.IsNullOrWhiteSpace(cotizacion.PlanSeleccionado))
                    {
                        col.Item().Row(r =>
                        {
                            r.ConstantItem(70).Text("Plan").FontSize(9).FontColor(ColorGrisOscuro).Bold();
                            r.RelativeItem().Text(cotizacion.PlanSeleccionado).FontSize(9);
                        });
                    }
                    if (cotizacion.CantidadCuotasSeleccionada.HasValue)
                    {
                        col.Item().Row(r =>
                        {
                            r.ConstantItem(70).Text("Cuotas").FontSize(9).FontColor(ColorGrisOscuro).Bold();
                            r.RelativeItem().Text(cotizacion.CantidadCuotasSeleccionada.Value.ToString()).FontSize(9);
                        });
                    }
                    if (cotizacion.ValorCuotaSeleccionada.HasValue)
                    {
                        col.Item().Row(r =>
                        {
                            r.ConstantItem(70).Text("Valor cuota").FontSize(9).FontColor(ColorGrisOscuro).Bold();
                            r.RelativeItem().Text(usd?.ValorCuota ?? cotizacion.ValorCuotaSeleccionada.Value.ToString("C2", CulturaMonetaria)).FontSize(9);
                        });
                    }
                }
                else
                {
                    col.Item().PaddingTop(6).Text("Sin opción de pago seleccionada.").FontSize(9).FontColor(ColorGrisOscuro).Italic();
                }
            });
        });
    }

    private static void RenderTablaProductos(
        IContainer container, CotizacionResultado cotizacion, bool incluirDescuentos, CotizacionImpresaUsd? usd)
    {
        var tieneDescuento = incluirDescuentos && cotizacion.Detalles.Any(d =>
            d.DescuentoPorcentajeSnapshot.HasValue || d.DescuentoImporteSnapshot.HasValue);

        var conSubtotales = usd?.ConSubtotales ?? true;

        var anchoPrecio = usd is null
            ? AnchoImporte(70, 12, cotizacion.Detalles.Select(d => d.PrecioUnitarioSnapshot))
            : AnchoTexto(70, 12, usd.Renglones.Select(r => r.Precio));
        var anchoDescuento = usd is null
            ? AnchoImporte(65, 12, cotizacion.Detalles.Select(d => d.DescuentoImporteSnapshot ?? 0m))
            : AnchoTexto(65, 12, usd.Renglones.Select(r => r.Descuento));
        var anchoSubtotal = usd is null
            ? AnchoImporte(70, 12, cotizacion.Detalles.Select(d => d.Subtotal))
            : AnchoTexto(70, 12, usd.Renglones.Select(r => r.Subtotal));

        container.Table(table =>
        {
            table.ColumnsDefinition(cols =>
            {
                cols.RelativeColumn(3);
                cols.RelativeColumn(1.5f);
                cols.ConstantColumn(55);
                cols.ConstantColumn(anchoPrecio);
                if (tieneDescuento) cols.ConstantColumn(anchoDescuento);
                if (conSubtotales) cols.ConstantColumn(anchoSubtotal);
            });

            table.Header(header =>
            {
                void Th(string texto, bool right = false)
                {
                    header.Cell()
                        .Background(ColorGrisFondo)
                        .Border(1).BorderColor(ColorGrisBorde)
                        .Padding(6)
                        .AlignLeft()
                        .Text(texto).FontSize(8).Bold().FontColor(ColorNegro);
                }

                void ThRight(string texto)
                {
                    header.Cell()
                        .Background(ColorGrisFondo)
                        .Border(1).BorderColor(ColorGrisBorde)
                        .Padding(6)
                        .AlignRight()
                        .Text(texto).FontSize(8).Bold().FontColor(ColorNegro);
                }

                Th("PRODUCTO");
                Th("CÓDIGO");
                ThRight("CANTIDAD");
                ThRight("PRECIO UNIT.");
                if (tieneDescuento) ThRight("DESCUENTO");
                if (conSubtotales) ThRight("SUBTOTAL");
            });

            foreach (var (i, item) in cotizacion.Detalles.Index())
            {
                var renglon = usd?.Renglones[i];

                void Td(IContainer c, string texto) =>
                    c.Border(1).BorderColor(ColorGrisBorde).Padding(6).Text(texto).FontSize(9);

                void TdRight(IContainer c, string texto) =>
                    c.Border(1).BorderColor(ColorGrisBorde).Padding(6).AlignRight().Text(texto).FontSize(9);

                table.Cell().Border(1).BorderColor(ColorGrisBorde).Padding(6).Column(producto =>
                {
                    producto.Item().Text(item.NombreProductoSnapshot).FontSize(9);
                    if ((renglon is null ? ArmadoTexto(item) : renglon.Armado) is { } armado)
                        producto.Item().PaddingTop(2).Text(armado).FontSize(8).FontColor(ColorGrisOscuro);
                });
                table.Cell().Element(c => Td(c, item.CodigoProductoSnapshot));
                table.Cell().Element(c => TdRight(c, item.Cantidad.ToString("G29")));
                table.Cell().Element(c => TdRight(c, renglon?.Precio ?? item.PrecioUnitarioSnapshot.ToString("C2", CulturaMonetaria)));

                if (tieneDescuento)
                {
                    table.Cell().Element(c =>
                    {
                        var texto = item.DescuentoPorcentajeSnapshot.HasValue
                            ? $"{item.DescuentoPorcentajeSnapshot.Value:0.##}%"
                            : item.DescuentoImporteSnapshot.HasValue
                                ? item.DescuentoImporteSnapshot.Value.ToString("C2", CulturaMonetaria)
                                : "-";
                        TdRight(c, renglon?.Descuento ?? texto);
                    });
                }

                if (conSubtotales)
                    table.Cell().Element(c => TdRight(c, renglon?.Subtotal ?? item.Subtotal.ToString("C2", CulturaMonetaria)));
            }
        });
    }

    /// <summary>
    /// El armado de la línea, con los mismos datos que en «Imprimir»: su importe ya está en «Armados» y en el total. La cuenta va en su
    /// propio renglón para que el importe no se parta.
    /// </summary>
    internal static string? ArmadoTexto(CotizacionDetalleResultado item) =>
        item.EntregaCajaCerrada ? "Caja cerrada (sin armado)"
        : item.TipoArmado is { } tipo
            ? $"{tipo.NombreVisible()}\n{item.Cantidad:G29} × {item.ArmadoPrecioUnitario.ToString("C2", CulturaMonetaria)} = {item.ArmadoSubtotal.ToString("C2", CulturaMonetaria)}"
            : null;

    /// <summary>
    /// Ancho en puntos de una columna de importes a 9 pt: el de siempre, o el que pida el importe más largo, para que no se parta en dos
    /// renglones (en Arial una cifra mide 0,556 del cuerpo, y el punto, la coma y el espacio, 0,278). El 1,06 es margen por si el equipo
    /// no tiene Arial. Con el tope entra cualquier importe de hasta doce cifras y siempre queda lugar para el producto y el código.
    /// </summary>
    internal static float AnchoImporte(float minimo, float relleno, IEnumerable<decimal> importes) =>
        AnchoTexto(minimo, relleno, importes.Select(i => i.ToString("C2", CulturaMonetaria)));

    /// <summary>Lo mismo con los importes ya escritos: las letras de «US$» miden 0,722.</summary>
    private static float AnchoTexto(float minimo, float relleno, IEnumerable<string> importes) =>
        importes.Select(i => i.Sum(c => c is '.' or ',' || char.IsWhiteSpace(c) ? 0.278f : char.IsLetter(c) ? 0.722f : 0.556f) * 9 * 1.06f + relleno)
            .Append(minimo)
            .Max() is var ancho && ancho > 110 ? 110 : ancho;

    private static void RenderAjustePago(ColumnDescriptor col, CotizacionResultado cotizacion, CotizacionImpresaUsd? usd)
    {
        var seleccionada = cotizacion.OpcionesPago.FirstOrDefault(o => o.Seleccionado);
        if (seleccionada is null) return;
        var interes = CotizacionPagoUi.InteresAparte(seleccionada);
        if (seleccionada.RecargoPorcentaje == 0 && seleccionada.DescuentoPorcentaje == 0 && interes == 0)
            return;

        var total = usd?.TotalFormaDePago ?? seleccionada.Total.ToString("C2", CulturaMonetaria);

        col.Item().Border(1).BorderColor(ColorGrisBorde).Padding(12).Column(inner =>
        {
            inner.Item().Text("AJUSTE POR PLAN DE PAGO").FontSize(9).Bold().FontColor(ColorNegro);
            inner.Item().PaddingTop(8).Table(table =>
            {
                table.ColumnsDefinition(cols =>
                {
                    cols.RelativeColumn(3);
                    if (seleccionada.RecargoPorcentaje != 0) cols.ConstantColumn(70);
                    if (seleccionada.DescuentoPorcentaje != 0) cols.ConstantColumn(70);
                    if (interes != 0) cols.ConstantColumn(70);
                    cols.ConstantColumn(AnchoTexto(80, 10, [total]));
                });

                table.Header(header =>
                {
                    header.Cell().Background(ColorGrisFondo).Border(1).BorderColor(ColorGrisBorde).Padding(5)
                        .Text("MEDIO / PLAN").FontSize(8).Bold();
                    if (seleccionada.RecargoPorcentaje != 0)
                        header.Cell().Background(ColorGrisFondo).Border(1).BorderColor(ColorGrisBorde).Padding(5).AlignRight()
                            .Text("RECARGO").FontSize(8).Bold();
                    if (seleccionada.DescuentoPorcentaje != 0)
                        header.Cell().Background(ColorGrisFondo).Border(1).BorderColor(ColorGrisBorde).Padding(5).AlignRight()
                            .Text("DESCUENTO").FontSize(8).Bold();
                    if (interes != 0)
                        header.Cell().Background(ColorGrisFondo).Border(1).BorderColor(ColorGrisBorde).Padding(5).AlignRight()
                            .Text("INTERÉS").FontSize(8).Bold();
                    header.Cell().Background(ColorGrisFondo).Border(1).BorderColor(ColorGrisBorde).Padding(5).AlignRight()
                        .Text("TOTAL").FontSize(8).Bold();
                });

                var descripcion = string.IsNullOrWhiteSpace(seleccionada.Plan)
                    ? CotizacionPagoUi.Nombre(seleccionada.MedioPago, seleccionada.NombreMedioPago)
                    : $"{CotizacionPagoUi.Nombre(seleccionada.MedioPago, seleccionada.NombreMedioPago)} / {seleccionada.Plan}";

                table.Cell().Border(1).BorderColor(ColorGrisBorde).Padding(5).Text(descripcion).FontSize(9);
                if (seleccionada.RecargoPorcentaje != 0)
                    table.Cell().Border(1).BorderColor(ColorGrisBorde).Padding(5).AlignRight()
                        .Text($"{seleccionada.RecargoPorcentaje:0.##}%").FontSize(9);
                if (seleccionada.DescuentoPorcentaje != 0)
                    table.Cell().Border(1).BorderColor(ColorGrisBorde).Padding(5).AlignRight()
                        .Text($"{seleccionada.DescuentoPorcentaje:0.##}%").FontSize(9);
                if (interes != 0)
                    table.Cell().Border(1).BorderColor(ColorGrisBorde).Padding(5).AlignRight()
                        .Text($"{interes:0.##}%").FontSize(9);
                table.Cell().Border(1).BorderColor(ColorGrisBorde).Padding(5).AlignRight()
                    .Text(total).FontSize(9);
            });
        });
    }

    private static void RenderTotales(IContainer container, CotizacionResultado cotizacion, bool incluirDescuentos)
    {
        container.AlignRight().Border(1).BorderColor(ColorNegro).Width(220).Column(col =>
        {
            // Sin ventas.discount el subtotal va neto del descuento manual: el documento concilia sin exponerlo.
            var subtotalMostrado = incluirDescuentos ? cotizacion.Subtotal : cotizacion.Subtotal - cotizacion.DescuentoTotal;
            FilaTotales(col, "Subtotal", subtotalMostrado.ToString("C2", CulturaMonetaria), false);

            if (incluirDescuentos && cotizacion.DescuentoTotal != 0)
                FilaTotales(col, "Descuento total", cotizacion.DescuentoTotal.ToString("C2", CulturaMonetaria), false);

            // Modelo nuevo: armados y envío están dentro del total base (y del recargo del plan).
            if (cotizacion.EnvioIncluidoEnTotal && cotizacion.ImporteArmados > 0m)
                FilaTotales(col, "Armados", cotizacion.ImporteArmados.ToString("C2", CulturaMonetaria), false);

            if (cotizacion.EnvioIncluidoEnTotal && cotizacion.TieneEnvio)
                FilaTotales(col, "Envío", cotizacion.ImporteEnvio.ToString("C2", CulturaMonetaria), false);

            FilaTotales(col, "Total base", cotizacion.TotalBase.ToString("C2", CulturaMonetaria), false);

            if (cotizacion.TotalSeleccionado.HasValue && cotizacion.TotalSeleccionado != cotizacion.TotalBase)
                FilaTotales(col, "Total c/ plan", cotizacion.TotalSeleccionado.Value.ToString("C2", CulturaMonetaria), false);

            if (cotizacion.TieneEnvio && !cotizacion.EnvioIncluidoEnTotal)
                FilaTotales(col, "Envío", cotizacion.ImporteEnvio.ToString("C2", CulturaMonetaria), false);

            FilaTotales(col, "TOTAL", cotizacion.TotalACobrar.ToString("C2", CulturaMonetaria), true);
        });
    }

    /// <summary>Total en dólares y, en un recuadro aparte, los pesos con los que se factura.</summary>
    private static void RenderTotalesUsd(ColumnDescriptor col, CotizacionImpresaUsd usd)
    {
        col.Item().AlignRight().Border(1).BorderColor(ColorNegro).Width(260).Column(totales =>
        {
            foreach (var concepto in usd.Conceptos)
                FilaTotales(totales, concepto.Nombre, concepto.Importe, false);
            if (usd.Incluye is { } incluye)
                FilaTotales(totales, incluye, "", false);
            FilaTotales(totales, "TOTAL", usd.Total, true);
        });

        col.Item().Border(1).BorderColor(ColorGrisBorde).Padding(12).Column(pesos =>
        {
            void Dato(string nombre, string valor, float arriba) => pesos.Item().PaddingTop(arriba).Row(r =>
            {
                r.ConstantItem(90).Text(nombre).FontSize(9).FontColor(ColorGrisOscuro).Bold();
                r.RelativeItem().Text(valor).FontSize(9);
            });

            pesos.Item().Text("EN PESOS").FontSize(9).Bold().FontColor(ColorNegro);
            Dato("Total en pesos", usd.TotalEnPesos, 6);
            Dato("Dólar", $"{usd.Dolar} ({usd.FuenteDelDolar})", 0);
            pesos.Item().PaddingTop(6).Text(CotizacionImpresaUsd.NotaFactura).FontSize(9).FontColor(ColorGrisOscuro);
        });
    }

    private static void FilaTotales(ColumnDescriptor col, string etiqueta, string valor, bool esTotal)
    {
        col.Item()
            .Background(esTotal ? ColorNegro : Colors.White)
            .BorderBottom(esTotal ? 0 : 1).BorderColor(ColorGrisBorde)
            .Padding(8)
            .Row(row =>
            {
                if (esTotal)
                {
                    row.RelativeItem().Text(etiqueta).FontSize(12).FontColor(Colors.White).Bold();
                    row.AutoItem().Text(valor).FontSize(12).FontColor(Colors.White).Bold();
                }
                else
                {
                    row.RelativeItem().Text(etiqueta).FontSize(10).FontColor(ColorNegro);
                    row.AutoItem().Text(valor).FontSize(10).FontColor(ColorNegro);
                }
            });
    }

    private static void RenderObservaciones(IContainer container, string observaciones)
    {
        container.BorderTop(1).BorderColor(ColorGrisBorde).PaddingTop(10).Column(col =>
        {
            col.Item().Text(t =>
            {
                t.Span("Observaciones: ").Bold().FontSize(9).FontColor(ColorNegro);
                t.Span(observaciones).FontSize(9).FontColor(ColorGrisOscuro);
            });
        });
    }

    private static void RenderDisclaimer(IContainer container)
    {
        container.Border(1).BorderColor(ColorGrisBorde).Padding(10).AlignCenter()
            .Text("Cotización sujeta a disponibilidad y vigencia de precios. Documento generado automáticamente.")
            .FontSize(8).FontColor(ColorGrisMedio).Italic();
    }

    private static void RenderFooter(IContainer container)
    {
        container.AlignRight().Text(t =>
        {
            t.Span("Página ").FontSize(8).FontColor(ColorGrisOscuro);
            t.CurrentPageNumber().FontSize(8).FontColor(ColorGrisOscuro);
            t.Span(" de ").FontSize(8).FontColor(ColorGrisOscuro);
            t.TotalPages().FontSize(8).FontColor(ColorGrisOscuro);
        });
    }

    private static string EstadoTexto(EstadoCotizacion estado) => estado switch
    {
        EstadoCotizacion.Emitida => "Emitida",
        EstadoCotizacion.Vencida => "Vencida",
        EstadoCotizacion.ConvertidaAVenta => "Convertida a venta",
        EstadoCotizacion.Cancelada => "Cancelada",
        _ => estado.ToString()
    };

    private static string EstadoColor(EstadoCotizacion estado) => estado switch
    {
        EstadoCotizacion.Emitida => ColorAmbar,
        EstadoCotizacion.Vencida => ColorRojo,
        EstadoCotizacion.ConvertidaAVenta => ColorVerde,
        EstadoCotizacion.Cancelada => ColorGrisMedio,
        _ => ColorNegro
    };
}
