using System.Globalization;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Moneda;

namespace TheBuryProject.Services.Models;

/// <summary>
/// Una cotización en dólares lista para el cliente: el PDF, «Imprimir» y el presupuesto numerado muestran estos textos, así dicen lo mismo.
/// El total es el pactado que se guardó; lo demás, el precio pactado de cada producto o la conversión de <see cref="PactoVentaUsd"/>. Cada
/// importe se redondea al centavo: cuando un detalle no suma el total se muestra con menos renglones, nunca con un ajuste inventado.
/// </summary>
public sealed class CotizacionImpresaUsd
{
    private const char SinCorte = '\u00a0'; // el importe no se parte en dos renglones
    private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-AR");

    public sealed record Concepto(string Nombre, string Importe);

    /// <param name="Descuento">«10%», su importe o «-», como en pesos.</param>
    public sealed record Renglon(string Precio, string Descuento, string Subtotal, string? Armado);

    public required string Total { get; init; }

    /// <summary>Cómo se llega al total. Vacío si no hay forma de que sume exacto: ahí <see cref="Incluye"/> dice qué hay adentro.</summary>
    public required IReadOnlyList<Concepto> Conceptos { get; init; }
    public string? Incluye { get; init; }

    /// <summary>En el orden de <see cref="CotizacionResultado.Detalles"/>.</summary>
    public required IReadOnlyList<Renglon> Renglones { get; init; }
    /// <summary>false: los subtotales redondeados no suman lo mismo que los totales, y la columna no se muestra.</summary>
    public bool ConSubtotales { get; init; }

    public string? ValorCuota { get; init; }
    /// <summary>Total de la forma de pago elegida.</summary>
    public string? TotalFormaDePago { get; init; }

    public required string TotalEnPesos { get; init; }
    public required string Dolar { get; init; }
    public required string FuenteDelDolar { get; init; }

    public const string NotaFactura =
        "La factura se emite en pesos con esa cotización. Si el dólar cambia antes de la venta, se actualiza el importe en pesos.";

    /// <summary>El recuadro «En pesos» en renglones de texto, para el presupuesto numerado.</summary>
    public string EnPesos => string.Join(Environment.NewLine, "En pesos", $"Total en pesos: {TotalEnPesos}", $"Dólar: {Dolar} ({FuenteDelDolar})", NotaFactura);

    /// <summary>null si la cotización es en pesos: se imprime como siempre.</summary>
    /// <param name="incluirDescuentos">Sin permiso de descuentos, el subtotal va neto y no se nombran (igual que en pesos).</param>
    public static CotizacionImpresaUsd? De(CotizacionResultado cotizacion, bool incluirDescuentos)
    {
        if (cotizacion.MonedaComercial != CodigoMoneda.USD || cotizacion.CotizacionPactada is not { } dolar)
            return null;

        decimal Usd(decimal pesos) => PactoVentaUsd.TotalUsd(pesos, dolar);

        var total = cotizacion.TotalPactadoUsd ?? Usd(cotizacion.TotalACobrar);
        var subtotal = incluirDescuentos ? cotizacion.Subtotal : cotizacion.Subtotal - cotizacion.DescuentoTotal;
        var ajuste = (cotizacion.TotalSeleccionado ?? cotizacion.TotalBase) - cotizacion.TotalBase;

        // Lo que suma o resta a los productos: nombre del renglón, nombre corto para cuando van juntos, y pesos.
        var otros = new List<(string Nombre, string Corto, decimal Pesos)>();
        if (incluirDescuentos && cotizacion.DescuentoTotal != 0m)
            otros.Add(("Descuento total", "descuento", -cotizacion.DescuentoTotal));
        if (cotizacion.ImporteArmados > 0m)
            otros.Add(("Armados", "armados", cotizacion.ImporteArmados));
        if (cotizacion.TieneEnvio)
            otros.Add((cotizacion.TipoEnvio?.NombreVisible() ?? "Envío", "envío", cotizacion.ImporteEnvio));
        if (ajuste != 0m)
            otros.Add(ajuste > 0m ? ("Recargo por la forma de pago", "recargo", ajuste) : ("Descuento por la forma de pago", "descuento por la forma de pago", ajuste));

        List<(string Nombre, decimal Importe)> completo = [("Subtotal", Usd(subtotal)), .. otros.Select(o => (o.Nombre, Usd(o.Pesos)))];
        var juntos = Enumerar(otros.Select(o => o.Corto).ToList());
        List<(string Nombre, decimal Importe)> resumido = [("Subtotal", Usd(subtotal)), (Mayuscula(juntos), Usd(cotizacion.TotalACobrar - subtotal))];
        var cierraCompleto = completo.Sum(c => c.Importe) == total;
        var conceptos = cierraCompleto ? completo : otros.Count > 1 && resumido.Sum(c => c.Importe) == total ? resumido : [];

        // Los subtotales de los productos tienen que sumar lo que se lee abajo: subtotal menos descuento.
        var productos = cotizacion.Detalles.Sum(d => d.Subtotal);
        var productosUsd = cierraCompleto && incluirDescuentos && productos == cotizacion.Subtotal - cotizacion.DescuentoTotal
            ? Usd(cotizacion.Subtotal) - Usd(cotizacion.DescuentoTotal)
            : Usd(productos);
        var conArmados = cotizacion.Detalles.Sum(d => Usd(d.ArmadoSubtotal)) == Usd(cotizacion.ImporteArmados);

        var elegida = cotizacion.OpcionesPago.FirstOrDefault(o => o.Seleccionado);
        return new CotizacionImpresaUsd
        {
            Total = Texto(total),
            Conceptos = conceptos.Select(c => new Concepto(c.Nombre, Texto(c.Importe))).ToList(),
            Incluye = conceptos.Count == 0 && otros.Count > 0 ? $"Incluye {juntos}" : null,
            Renglones = cotizacion.Detalles.Select(d => new Renglon(
                Texto(d.PrecioUnitarioPactadoUsd ?? Usd(d.PrecioUnitarioSnapshot)),
                d.DescuentoPorcentajeSnapshot is { } porcentaje ? $"{porcentaje.ToString("0.##", Cultura)}%"
                    : d.DescuentoImporteSnapshot is { } importe ? Texto(Usd(importe)) : "-",
                Texto(Usd(d.Subtotal)),
                d.EntregaCajaCerrada ? "Caja cerrada (sin armado)"
                    : d.TipoArmado is { } tipo ? tipo.NombreVisible() + (conArmados ? $": {Texto(Usd(d.ArmadoSubtotal))}" : "") : null)).ToList(),
            ConSubtotales = cotizacion.Detalles.Sum(d => Usd(d.Subtotal)) == productosUsd,
            ValorCuota = cotizacion.ValorCuotaSeleccionada is { } cuota
                ? Texto(Usd(cuota)) + (Usd(cuota) * (cotizacion.CantidadCuotasSeleccionada ?? 1) == total ? "" : " aprox.") : null,
            TotalFormaDePago = elegida is null ? null : Texto(Usd(elegida.Total)),
            TotalEnPesos = cotizacion.TotalACobrar.ToString("C2", Cultura),
            Dolar = dolar.ToString("C2", Cultura),
            FuenteDelDolar = string.Join(", ", new[]
            {
                cotizacion.CotizacionPactadaFuente, cotizacion.CotizacionPactadaFechaUtc?.AHoraComercial().ToString("dd/MM/yyyy HH:mm", Cultura)
            }.Where(x => !string.IsNullOrWhiteSpace(x)))
        };
    }

    private static string Texto(decimal usd) => (usd < 0m ? $"−{SinCorte}" : "") + FormatoUsd.Texto(Math.Abs(usd)).Replace(' ', SinCorte);

    private static string Enumerar(IReadOnlyList<string> nombres) =>
        nombres.Count < 2 ? string.Concat(nombres) : $"{string.Join(", ", nombres.SkipLast(1))} y {nombres[^1]}";

    private static string Mayuscula(string texto) => texto.Length == 0 ? texto : char.ToUpper(texto[0], Cultura) + texto[1..];
}
