using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// VENTA-CREATE-ACCESIBILIDAD — HTML REAL del formulario de la venta (/Venta/Edit: pipeline HTTP + Razor + diálogos). Verifica que
/// cada control tenga un nombre accesible por un mecanismo estable (<c>&lt;label for&gt;</c> que apunta al control o
/// <c>aria-label</c>), que no haya ids duplicados, que ningún <c>&lt;label for&gt;</c> apunte al vacío y que los <c>name</c> que
/// viajan en el POST no hayan cambiado.
/// El nombre calculado por el navegador (lo que lee un lector de pantalla) lo cubre el E2E
/// <c>e2e/venta-create-nombres-accesibles.spec.js</c>.
/// </summary>
[Collection("HttpIntegration.3")]
public class VentaCreateNombresAccesiblesHttpTests : IClassFixture<CustomWebApplicationFactory>
{
    private const string TestUser = "testuser";
    private readonly CustomWebApplicationFactory _factory;

    public VentaCreateNombresAccesiblesHttpTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    /// <summary>Controles con etiqueta visible: deben quedar asociados con <c>label for</c> al propio control.</summary>
    private static readonly string[] ConEtiquetaVisible =
    {
        "input-buscar-cliente", "FechaVenta", "input-buscar-producto",
        "filtro-categoria", "filtro-marca", "filtro-precio-min", "filtro-precio-max",
        "txt-producto-seleccionado", "txt-cantidad", "select-producto-unidad", "txt-descuento-item",
        "select-tipo-pago", "select-tarjeta", "select-cuotas-tarjeta", "txt-num-autorizacion-tarjeta", "select-nota-credito",
        "txt-num-cheque", "txt-banco-cheque", "txt-titular-cheque", "txt-cuit-cheque",
        "txt-fecha-emision-cheque", "txt-fecha-vencimiento-cheque", "txt-monto-cheque",
        "txt-excepcion-documental", "envio-tipo", "envio-destinatario", "envio-domicilio", "envio-telefono", "envio-fecha",
        "select-tipo-factura", "select-tipo-documento", "input-doc-archivo"
    };

    /// <summary>Controles sin etiqueta visible (observaciones, bajo su propio título; nota del modal): nombre por aria-label.</summary>
    private static readonly string[] ConAriaLabel = { "Observaciones", "confirmModalNote" };

    [Fact]
    public async Task Formulario_ControlesConEtiquetaVisible_TienenLabelForQueApuntaAlPropioControl()
    {
        var html = await GetFormularioHtmlAsync();

        foreach (var id in ConEtiquetaVisible)
        {
            Assert.True(ExisteControl(html, id), $"El control #{id} debe existir en el formulario.");

            var etiquetas = EtiquetasPara(html, id);
            Assert.True(etiquetas.Count == 1,
                $"#{id} debe tener exactamente un <label for=\"{id}\"> (hay {etiquetas.Count}).");

            var texto = TextoVisible(etiquetas[0]);
            Assert.False(string.IsNullOrWhiteSpace(texto),
                $"El <label for=\"{id}\"> de #{id} no puede estar vacío.");
        }
    }

    [Fact]
    public async Task Formulario_ControlesSinEtiquetaVisible_TienenAriaLabelDescriptivo()
    {
        var html = await GetFormularioHtmlAsync();

        foreach (var id in ConAriaLabel)
        {
            var tag = TagDelControl(html, id);
            Assert.False(tag is null, $"El control #{id} debe existir en el formulario.");

            var ariaLabel = Atributo(tag!, "aria-label");
            Assert.False(string.IsNullOrWhiteSpace(ariaLabel), $"#{id} debe declarar aria-label.");
            // Un nombre útil tiene más de una palabra suelta y no repite solo el placeholder genérico.
            Assert.True(ariaLabel!.Trim().Length >= 6, $"El aria-label de #{id} es demasiado corto: '{ariaLabel}'.");
        }
    }

    [Fact]
    public async Task Formulario_LasEtiquetasNoSeRepiten()
    {
        var html = await GetFormularioHtmlAsync();

        // Precio desde/hasta, fechas del cheque, domicilio del cliente y de la entrega: dos campos no pueden llamarse igual.
        var nombres = ConEtiquetaVisible.Select(id => TextoVisible(EtiquetasPara(html, id).Single())).ToList();
        var repetidos = nombres.GroupBy(n => n, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        Assert.True(repetidos.Count == 0, $"Etiquetas repetidas: {string.Join(", ", repetidos)}");
    }

    [Fact]
    public async Task Formulario_NoHayIdsDuplicados_NiLabelForHuerfanos()
    {
        var html = await GetFormularioHtmlAsync();

        var ids = Regex.Matches(html, "<[a-zA-Z][^>]*?\\sid=\"([^\"]+)\"")
            .Select(m => m.Groups[1].Value)
            .Where(id => !id.Contains('@'))
            .ToList();
        var duplicados = ids.GroupBy(i => i).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        Assert.True(duplicados.Count == 0, $"IDs duplicados: {string.Join(", ", duplicados)}");

        var idSet = ids.ToHashSet();
        var huerfanos = Regex.Matches(html, "<label\\b[^>]*?\\sfor=\"([^\"]+)\"")
            .Select(m => m.Groups[1].Value)
            .Where(f => !idSet.Contains(f))
            .ToList();
        Assert.True(huerfanos.Count == 0, $"<label for> sin control: {string.Join(", ", huerfanos)}");
    }

    [Fact]
    public async Task Formulario_NombresDeCamposEnviadosNoCambian()
    {
        var html = await GetFormularioHtmlAsync();

        // Contrato de binding: los name que viajan en el POST son los de siempre.
        var esperados = new Dictionary<string, string>
        {
            ["txt-num-cheque"] = "DatosCheque.NumeroCheque",
            ["txt-banco-cheque"] = "DatosCheque.Banco",
            ["txt-titular-cheque"] = "DatosCheque.Titular",
            ["txt-cuit-cheque"] = "DatosCheque.CUIT",
            ["txt-fecha-emision-cheque"] = "DatosCheque.FechaEmision",
            ["txt-fecha-vencimiento-cheque"] = "DatosCheque.FechaVencimiento",
            ["txt-monto-cheque"] = "DatosCheque.Monto",
            ["txt-excepcion-documental"] = "MotivoExcepcionDocumentalCreate",
            ["select-tipo-factura"] = "tipoFactura",
            ["envio-domicilio"] = "Envio.Domicilio",
        };

        foreach (var (id, name) in esperados)
        {
            Assert.Equal(name, Atributo(TagDelControl(html, id)!, "name"));
        }

        // Los controles de la línea en edición (se leen por JS, nunca se envían) siguen sin `name`.
        foreach (var id in new[] { "txt-cantidad", "txt-descuento-item", "select-producto-unidad", "filtro-categoria", "filtro-marca" })
        {
            Assert.Null(Atributo(TagDelControl(html, id)!, "name"));
        }
    }

    // ───────────────────────── helpers ─────────────────────────

    private async Task<string> GetFormularioHtmlAsync()
    {
        await _factory.SeedTestUserAsync();
        await SeedCajaAbiertaAsync();
        var client = _factory.CreateAuthenticatedClient();

        var response = await client.GetAsync($"/Venta/Edit/{await SeedVentaAsync()}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("id=\"venta-form\"", html);
        return html;
    }

    private static string? TagDelControl(string html, string id)
    {
        var m = Regex.Match(html,
            "<(?:input|select|textarea|output)\\b[^>]*?\\sid=\"" + Regex.Escape(id) + "\"[^>]*>",
            RegexOptions.Singleline);
        return m.Success ? m.Value : null;
    }

    private static bool ExisteControl(string html, string id) => TagDelControl(html, id) is not null;

    private static string? Atributo(string tag, string atributo)
    {
        var m = Regex.Match(tag, "\\s" + Regex.Escape(atributo) + "=\"([^\"]*)\"", RegexOptions.Singleline);
        return m.Success ? m.Groups[1].Value : null;
    }

    /// <summary>HTML completo de cada &lt;label for="id"&gt;...&lt;/label&gt;.</summary>
    private static List<string> EtiquetasPara(string html, string id) =>
        Regex.Matches(html,
                "<label\\b[^>]*?\\sfor=\"" + Regex.Escape(id) + "\"[^>]*>.*?</label>",
                RegexOptions.Singleline)
            .Select(m => m.Value)
            .ToList();

    private static string TextoVisible(string labelHtml)
    {
        // Texto del label sin el contenido sr-only ni etiquetas: lo que ve la persona.
        var sinSrOnly = Regex.Replace(labelHtml, "<span[^>]*sr-only[^>]*>.*?</span>", string.Empty, RegexOptions.Singleline);
        var sinTags = Regex.Replace(sinSrOnly, "<[^>]+>", " ");
        return Regex.Replace(sinTags, "\\s+", " ").Trim();
    }

    private async Task<int> SeedVentaAsync()
    {
        using var scope = _factory.Services.CreateScope();
        await using var context = await scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContextAsync();
        var n = Guid.NewGuid().ToString("N")[..8];
        var producto = new Producto
        {
            Codigo = $"A11Y{n}", Nombre = "Producto accesible", PrecioVenta = 121m, StockActual = 5, PorcentajeIVA = 21m, Activo = true,
            Categoria = new Categoria { Codigo = $"CA{n}", Nombre = $"Categoría {n}", Activo = true },
            Marca = new Marca { Codigo = $"MA{n}", Nombre = $"Marca {n}", Activo = true }
        };
        var venta = new Venta
        {
            Cliente = new Cliente { Nombre = "Nombres", Apellido = "Accesibles", NumeroDocumento = $"9{Random.Shared.Next(1000000, 9999999)}" },
            Numero = $"VA-{n}", FechaVenta = DateTime.UtcNow, Estado = EstadoVenta.Presupuesto, TipoPago = TipoPago.Efectivo,
            Subtotal = 100m, IVA = 21m, Total = 121m, EstadoAutorizacion = EstadoAutorizacionVenta.NoRequiere
        };
        venta.Detalles.Add(new VentaDetalle { Producto = producto, Cantidad = 1, PrecioUnitario = 121m, Subtotal = 121m, PorcentajeIVA = 21m });
        context.Ventas.Add(venta);
        await context.SaveChangesAsync();
        return venta.Id;
    }

    private async Task SeedCajaAbiertaAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var contextFactory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>();
        await using var context = await contextFactory.CreateDbContextAsync();

        if (await context.AperturasCaja.AnyAsync(a => !a.Cerrada && a.UsuarioApertura == TestUser))
        {
            return;
        }

        var caja = new Caja
        {
            Codigo = "CAJA-A11Y",
            Nombre = "Caja Nombres Accesibles",
            IsDeleted = false,
            RowVersion = new byte[8]
        };
        context.Cajas.Add(caja);
        await context.SaveChangesAsync();

        context.AperturasCaja.Add(new AperturaCaja
        {
            CajaId = caja.Id,
            UsuarioApertura = TestUser,
            MontoInicial = 0m,
            Cerrada = false,
            IsDeleted = false,
            RowVersion = new byte[8]
        });
        await context.SaveChangesAsync();
    }
}
