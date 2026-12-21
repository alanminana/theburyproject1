using System.Globalization;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Models;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Lo que se lleva el cliente, en la hoja que se imprime y en el PDF: las dos dicen lo mismo. Una cotización en dólares muestra los dólares
/// pactados, con el total en pesos aparte; una en pesos sigue como siempre.
/// </summary>
[Collection("HttpIntegration.4")]
public sealed class CotizacionImpresaHttpTests(CustomWebApplicationFactory factory) : IClassFixture<CustomWebApplicationFactory>
{
    [Fact]
    public async Task EnDolares_MuestraLosDolaresPactados_YElTotalEnPesosAparte()
    {
        var id = await SembrarAsync(Completa("COT-IMP-USD", CodigoMoneda.USD));

        await EnLaHojaYEnElPdfAsync(id, texto =>
        {
            Contiene(texto, "US$ 95,50", "US$ 120,00", "US$ 171,90", "Armado N.º 1: US$ 15,09", "Valor cuota US$ 114,76 aprox.");
            // Los cinco importes redondeados suman US$ 344,26: se juntan en dos renglones que sí dan el total pactado.
            Contiene(texto, "Subtotal US$ 311,00 Descuento, armados, envío y recargo US$ 33,27 Total US$ 344,27");
            Contiene(texto, "Total en pesos $ 547.383,10", "$ 1.590,00", "DolarApi, 20/12/2026 10:30", "La factura se emite en pesos con esa cotización.");
            NoContiene(texto, "$ 151.845,00", "$ 494.490,00", "$ 273.321,00", "$ 182.461,03", "Referencia informativa");
            Assert.Equal(1, Regex.Count(texto, Regex.Escape("$547.383,10")));
        });
    }

    [Fact]
    public async Task EnDolares_SiElDetalleSumaElTotal_VaCompleto()
    {
        var cotizacion = Base("COT-IMP-USD-ENVIO", CodigoMoneda.USD);
        (cotizacion.Subtotal, cotizacion.TotalBase, cotizacion.TotalPactadoUsd) = (190_800m, 200_300m, 125.97m);
        (cotizacion.TieneEnvio, cotizacion.CostoEnvio, cotizacion.TipoEnvio) = (true, 9_500m, TipoServicioVenta.EnvioCiudad);
        cotizacion.Detalles.Add(Renglon(1, 190_800m, 120m, 190_800m));
        var id = await SembrarAsync(cotizacion);

        await EnLaHojaYEnElPdfAsync(id, texto =>
        {
            Contiene(texto, "Subtotal US$ 120,00 Envío Ciudad US$ 5,97 Total US$ 125,97", "Total en pesos $ 200.300,00");
            NoContiene(texto, "Total base", "Valor cuota");
        });
    }

    [Fact]
    public async Task EnPesos_SigueIgual()
    {
        var id = await SembrarAsync(Completa("COT-IMP-ARS", CodigoMoneda.ARS));

        await EnLaHojaYEnElPdfAsync(id, texto =>
        {
            Contiene(texto, "$ 151.845,00", "$ 273.321,00", "× $ 12.000,00 = $ 24.000,00", "Valor cuota $ 182.461,03", "Referencia informativa");
            Contiene(texto, "Subtotal $ 494.490,00 Descuento total $ 30.369,00 Armados $ 24.000,00 Envío",
                "$ 9.500,00 Total base $ 497.621,00 Total c/ plan $ 547.383,10 Total $ 547.383,10");
            NoContiene(texto, "US$", "Total en pesos", "La factura se emite");
        });
    }

    // ── Apoyo ─────────────────────────────────────────────────────────────

    private static void Contiene(string texto, params string[] partes) => Assert.All(partes, p => Assert.Contains(Pegado(p), texto));

    private static void NoContiene(string texto, params string[] partes) => Assert.All(partes, p => Assert.DoesNotContain(Pegado(p), texto));

    /// <summary>Sin espacios, porque el PDF parte las palabras para ajustar las letras, y con «Total» igual en los dos.</summary>
    internal static string Pegado(string texto) => Regex.Replace(texto, @"\s+", "").Replace("TOTAL", "Total", StringComparison.Ordinal);

    private async Task EnLaHojaYEnElPdfAsync(int id, Action<string> comprobar)
    {
        using var client = factory.CreateAuthenticatedClient();
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("es-AR");

        var hoja = await client.GetAsync($"/Cotizacion/Imprimir/{id}");
        Assert.Equal(HttpStatusCode.OK, hoja.StatusCode);
        var cuerpo = Regex.Match(await hoja.Content.ReadAsStringAsync(), "<main.*</main>", RegexOptions.Singleline).Value;
        comprobar(Pegado(WebUtility.HtmlDecode(Regex.Replace(cuerpo, "<[^>]*>", ""))));

        var pdf = await client.GetAsync($"/Cotizacion/DescargarPdf/{id}");
        Assert.Equal("application/pdf", pdf.Content.Headers.ContentType?.MediaType);
        comprobar(Pegado(TextoDelPdf(await pdf.Content.ReadAsByteArrayAsync())));
    }

    /// <summary>El texto del PDF en el orden en que se dibuja: cada fuente trae la tabla de sus glifos (ToUnicode).</summary>
    internal static string TextoDelPdf(byte[] pdf)
    {
        var crudo = Encoding.Latin1.GetString(pdf);
        var objetos = Regex.Matches(crudo, @"(\d+) 0 obj\s*(<<.*?)endobj", RegexOptions.Singleline).ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value);

        string Contenido(string objeto)
        {
            var inicio = objeto.IndexOf("stream", StringComparison.Ordinal) + "stream".Length;
            var datos = Encoding.Latin1.GetBytes(objeto[inicio..].TrimStart('\r', '\n'));
            using var zlib = new ZLibStream(new MemoryStream(datos), CompressionMode.Decompress);
            using var lector = new StreamReader(zlib, Encoding.Latin1);
            return lector.ReadToEnd();
        }

        static int Hex(string valor) => int.Parse(valor, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        Dictionary<int, char> Glifos(string cmap)
        {
            var glifos = new Dictionary<int, char>();
            foreach (Match m in Regex.Matches(cmap, @"<(\w{4})> <(\w{4})>(?: <(\w{4})>)?\n"))
            {
                var (desde, hasta) = (Hex(m.Groups[1].Value), Hex(m.Groups[m.Groups[3].Success ? 2 : 1].Value));
                var letra = Hex(m.Groups[m.Groups[3].Success ? 3 : 2].Value);
                for (var g = desde; g <= hasta && m.Value != "<0000> <FFFF>\n"; g++)
                    glifos[g] = (char)(letra + g - desde);
            }
            return glifos;
        }

        var texto = new StringBuilder();
        foreach (var pagina in objetos.Values.Where(o => Regex.IsMatch(o, @"/Type /Page\s")))
        {
            var fuentes = Regex.Matches(pagina, @"/(F\d+) (\d+) 0 R").ToDictionary(
                m => m.Groups[1].Value,
                m => Glifos(Contenido(objetos[Regex.Match(objetos[m.Groups[2].Value], @"/ToUnicode (\d+) 0 R").Groups[1].Value])));
            var actual = new Dictionary<int, char>();
            foreach (Match m in Regex.Matches(Contenido(objetos[Regex.Match(pagina, @"/Contents (\d+) 0 R").Groups[1].Value]), @"/(F\d+) [\d.]+ Tf|<([0-9A-F]+)>"))
            {
                if (m.Groups[1].Success)
                    actual = fuentes[m.Groups[1].Value];
                else
                    texto.Append(string.Concat(m.Groups[2].Value.Chunk(4).Select(g => actual.GetValueOrDefault(Hex(new string(g)), '?'))));
            }
        }
        return texto.ToString();
    }

    private async Task<int> SembrarAsync(Cotizacion cotizacion)
    {
        await factory.SeedTestUserAsync();
        using var scope = factory.Services.CreateScope();
        return await SembrarAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>(), cotizacion);
    }

    internal static async Task<int> SembrarAsync(AppDbContext context, Cotizacion cotizacion)
    {
        var producto = new Producto
        {
            Codigo = cotizacion.Numero, Nombre = "Calefactor", PrecioCompra = 10m, PrecioVenta = 20m, Activo = true,
            Categoria = new Categoria { Codigo = cotizacion.Numero[^10..], Nombre = "Impresión" }, Marca = new Marca { Codigo = cotizacion.Numero[^10..], Nombre = "Impresión" }
        };
        context.Productos.Add(producto);
        await context.SaveChangesAsync();
        foreach (var detalle in cotizacion.Detalles)
            detalle.ProductoId = producto.Id;
        if (cotizacion.CotizacionPactada is { } pactada)
        {
            var dolar = context.CotizacionesDolar.FirstOrDefault() ?? context.CotizacionesDolar.Add(new DolarCotizacion
            {
                Tipo = TipoDolar.Oficial, Fuente = FuenteCotizacionDolar.DolarApi, Origen = OrigenCotizacionDolar.Automatica, Compra = pactada, Venta = pactada + 40m,
                FechaDatoUtc = cotizacion.CotizacionPactadaFechaUtc!.Value, RegistradaUtc = DateTime.UtcNow, UltimaVerificacionUtc = DateTime.UtcNow
            }).Entity;
            await context.SaveChangesAsync();
            cotizacion.CotizacionPactadaId = dolar.Id;
        }
        context.Cotizaciones.Add(cotizacion);
        await context.SaveChangesAsync();
        return cotizacion.Id;
    }

    /// <summary>Descuento de un renglón, armado, envío y recargo de la tarjeta en tres cuotas: la misma operación en pesos o en dólares.</summary>
    internal static Cotizacion Completa(string numero, CodigoMoneda moneda)
    {
        var cotizacion = Base(numero, moneda);
        (cotizacion.Subtotal, cotizacion.DescuentoTotal, cotizacion.ImporteArmados) = (494_490m, 30_369m, 24_000m);
        (cotizacion.TieneEnvio, cotizacion.CostoEnvio, cotizacion.TipoEnvio) = (true, 9_500m, TipoServicioVenta.EnvioCiudad);
        (cotizacion.TotalBase, cotizacion.TotalSeleccionado, cotizacion.ValorCuotaSeleccionada) = (497_621m, 547_383.10m, 182_461.03m);
        (cotizacion.MedioPagoSeleccionado, cotizacion.PlanSeleccionado, cotizacion.CantidadCuotasSeleccionada) = (CotizacionMedioPagoTipo.TarjetaCredito, "Visa · 3 cuotas", 3);
        cotizacion.CotizacionAplicada = 1_590m;
        if (moneda == CodigoMoneda.USD)
            cotizacion.TotalPactadoUsd = 344.27m;

        var conArmado = Renglon(2, 151_845m, moneda == CodigoMoneda.USD ? 95.50m : null, 273_321m, descuento: 10m);
        (conArmado.TipoArmado, conArmado.ArmadoPrecioUnitario, conArmado.ArmadoSubtotal) = (TipoServicioVenta.Armado1, 12_000m, 24_000m);
        cotizacion.Detalles.Add(conArmado);
        cotizacion.Detalles.Add(Renglon(1, 190_800m, moneda == CodigoMoneda.USD ? 120m : null, 190_800m));
        cotizacion.OpcionesPago.Add(new CotizacionPagoSimulado
        {
            MedioPago = CotizacionMedioPagoTipo.TarjetaCredito, NombreMedioPago = "Tarjeta credito", Estado = CotizacionOpcionPagoEstado.Disponible, Plan = "Visa · 3 cuotas",
            CantidadCuotas = 3, RecargoPorcentaje = 10m, InteresPorcentaje = 10m, Total = 547_383.10m, ValorCuota = 182_461.03m, Seleccionado = true
        });
        return cotizacion;
    }

    internal static Cotizacion Base(string numero, CodigoMoneda moneda)
    {
        var cotizacion = new Cotizacion
        {
            Numero = numero, Fecha = new DateTime(2026, 12, 21, 14, 0, 0), Estado = EstadoCotizacion.Emitida, NombreClienteLibre = "Ana Martínez",
            EnvioIncluidoEnTotal = true, MonedaComercial = moneda
        };
        if (moneda == CodigoMoneda.USD)
            (cotizacion.CotizacionPactada, cotizacion.CotizacionPactadaFuente, cotizacion.CotizacionPactadaFechaUtc) =
                (1_590m, "Dólar oficial comprador · DolarApi", new DateTime(2026, 12, 20, 13, 30, 0));
        return cotizacion;
    }

    internal static CotizacionDetalle Renglon(int cantidad, decimal precio, decimal? precioUsd, decimal subtotal, decimal? descuento = null) => new()
    {
        CodigoProductoSnapshot = "CAL-1", NombreProductoSnapshot = "Calefactor", Cantidad = cantidad, PrecioUnitarioSnapshot = precio,
        PrecioUnitarioPactadoUsd = precioUsd, DescuentoPorcentajeSnapshot = descuento, Subtotal = subtotal
    };
}
