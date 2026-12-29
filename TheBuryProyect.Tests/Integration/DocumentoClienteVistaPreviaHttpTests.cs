using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Data.Seeds;
using TheBuryProject.Models.Constants;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// DEF-09: mostrar dentro del navegador un archivo que subió una persona es ejecutar su contenido en el origen del ERP si el tipo
/// se decide mal. El tipo lo decide el servidor por extensión y firma; el TipoMIME guardado no interviene.
/// </summary>
[Collection("HttpIntegration.2")]
public class DocumentoClienteVistaPreviaHttpTests(CustomWebApplicationFactory factory) : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    private const string Html = "<html><body><script>parent.ataque=1</script></body></html>";
    private static readonly byte[] Pdf = "%PDF-1.4\n% DEF-09 sintetico\n%%EOF\n"u8.ToArray();
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];
    private static readonly byte[] Jpg = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3];
    private static int _dni = 38_900_000;
    private readonly List<string> _archivos = [];

    public async Task InitializeAsync()
    {
        await factory.SeedTestUserAsync();
        using var scope = factory.Services.CreateScope();
        await RolesPermisosSeeder.SeedAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>(),
            scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>());
    }

    public Task DisposeAsync()
    {
        _archivos.ForEach(File.Delete);
        return Task.CompletedTask;
    }

    [Theory]
    [InlineData(".pdf", "application/pdf")]
    [InlineData(".PDF", "application/pdf")]
    [InlineData(".png", "image/png")]
    [InlineData(".jpg", "image/jpeg")]
    [InlineData(".jpeg", "image/jpeg")]
    public async Task VistaPrevia_DecideElTipoPorElArchivo_YNoPorElMimeGuardado(string extension, string tipo)
    {
        var contenido = tipo switch { "application/pdf" => Pdf, "image/png" => Png, _ => Jpg };
        var id = await CrearAsync(contenido, extension, mimeGuardado: "text/html", nombre: "dni.html");

        var r = await factory.CreateAuthenticatedClient().GetAsync($"/DocumentoCliente/VistaPrevia/{id}");

        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Equal(tipo, r.Content.Headers.ContentType!.ToString());
        Assert.Equal("inline", r.Content.Headers.ContentDisposition!.DispositionType);
        Assert.Equal(contenido, await r.Content.ReadAsByteArrayAsync());
        AssertSinCache(r);
    }

    [Theory]
    [InlineData(".pdf", Html)]
    [InlineData(".jpg", Html)]
    [InlineData(".png", "<svg xmlns=\"http://www.w3.org/2000/svg\"><script>parent.ataque=1</script></svg>")]
    [InlineData(".jpg", "%PDF-1.4\n%%EOF")] // formato válido, pero no el de su extensión
    [InlineData(".html", Html)]
    [InlineData(".svg", "<svg xmlns=\"http://www.w3.org/2000/svg\"></svg>")]
    [InlineData(".docx", "PK\u0003\u0004")]
    [InlineData("", "%PDF-1.4\n%%EOF")]
    [InlineData(".pdf", "")]
    public async Task VistaPrevia_ContenidoQueNoCorrespondeAUnFormatoAdmitido_415SinEntregarlo(string extension, string contenido)
    {
        // El MIME guardado dice que es un PDF: no alcanza.
        var id = await CrearAsync(Encoding.Latin1.GetBytes(contenido), extension, mimeGuardado: "application/pdf");

        var r = await factory.CreateAuthenticatedClient().GetAsync($"/DocumentoCliente/VistaPrevia/{id}");

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, r.StatusCode);
        Assert.Equal("text/plain", r.Content.Headers.ContentType!.MediaType);
        Assert.DoesNotContain("ataque", await r.Content.ReadAsStringAsync());
        AssertSinCache(r);
    }

    [Fact]
    public async Task VistaPrevia_PoliglotaPdfConHtml_SeEntregaSoloComoPdf()
    {
        var poliglota = Encoding.Latin1.GetBytes("%PDF-1.4\n%" + Html + "\n%%EOF\n");
        var id = await CrearAsync(poliglota, ".pdf", mimeGuardado: "text/html", nombre: "dni.html");

        var r = await factory.CreateAuthenticatedClient().GetAsync($"/DocumentoCliente/VistaPrevia/{id}");

        // Pasa la firma: lo que impide ejecutarlo es el tipo fijo del servidor más nosniff.
        Assert.Equal("application/pdf", r.Content.Headers.ContentType!.ToString());
        AssertSinCache(r);
    }

    [Fact]
    public async Task VistaPrevia_InexistenteEliminadoSinArchivoOFueraDeLaCarpeta_404()
    {
        var client = factory.CreateAuthenticatedClient();
        var eliminado = await CrearAsync(Pdf, ".pdf", eliminado: true);
        var sinArchivo = await CrearAsync(Pdf, ".pdf");
        File.Delete(_archivos[^1]);

        foreach (var id in new[] { int.MaxValue, eliminado, sinArchivo })
        {
            var r = await client.GetAsync($"/DocumentoCliente/VistaPrevia/{id}");
            Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
            AssertSinCache(r);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RutaGuardadaFueraDelSitio_NoSeLeeNiParaVerNiParaDescargar(bool absoluta)
    {
        // Archivo real fuera de wwwroot, con un valor de RutaArchivo manipulado en la base.
        var web = factory.Services.GetRequiredService<IWebHostEnvironment>().WebRootPath;
        var ajeno = Path.Combine(Path.GetDirectoryName(web)!, $"def09-{Guid.NewGuid():N}.pdf");
        _archivos.Add(ajeno);
        await File.WriteAllBytesAsync(ajeno, Pdf);
        var id = await CrearAsync(Pdf, ".pdf", ruta: absoluta ? ajeno : $"uploads/../../{Path.GetFileName(ajeno)}");
        var client = factory.CreateAuthenticatedClient();

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/DocumentoCliente/VistaPrevia/{id}")).StatusCode);
        var descarga = await client.GetAsync($"/DocumentoCliente/Descargar/{id}");
        Assert.NotEqual(HttpStatusCode.OK, descarga.StatusCode);
    }

    [Fact]
    public async Task VistaPrevia_ExigeVerDocumentos_YEstaDisponibleEnCualquierEstado()
    {
        var ids = new List<int>();
        foreach (var estado in Enum.GetValues<EstadoDocumento>())
            ids.Add(await CrearAsync(Pdf, ".pdf", estado: estado));
        using var contador = await ClienteHttpAsync(Roles.Contador); // sin clientes.viewdocs
        using var vendedor = await ClienteHttpAsync(Roles.Vendedor);

        foreach (var id in ids)
        {
            var denegada = await contador.GetAsync($"/DocumentoCliente/VistaPrevia/{id}");
            Assert.True(denegada.StatusCode == HttpStatusCode.Forbidden
                        || denegada.Headers.Location?.ToString().Contains("AccessDenied", StringComparison.OrdinalIgnoreCase) == true);
            Assert.NotEqual(Pdf, await denegada.Content.ReadAsByteArrayAsync());
            Assert.Equal(HttpStatusCode.OK, (await vendedor.GetAsync($"/DocumentoCliente/VistaPrevia/{id}")).StatusCode);
        }
    }

    [Theory]
    [InlineData("VistaPrevia", "inline")]
    [InlineData("Descargar", "attachment")]
    public async Task NombreConSaltosComillasYRutas_NoAgregaEncabezadosNiParametros(string accion, string disposicion)
    {
        var id = await CrearAsync(Pdf, ".pdf", nombre: "dni\"; filename=\"x.html\r\nSet-Cookie: a=1\r\n..\\..\\ñandú‮fdp.pdf");

        var r = await factory.CreateAuthenticatedClient().GetAsync($"/DocumentoCliente/{accion}/{id}");

        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.False(r.Headers.Contains("Set-Cookie"));
        var cd = r.Content.Headers.ContentDisposition!;
        Assert.Equal(disposicion, cd.DispositionType);
        Assert.Equal("dni; filename=x.htmlSet-Cookie: a=1....ñandúfdp.pdf", cd.FileNameStar);
        Assert.All(cd.Parameters, p => Assert.Contains(p.Name, new[] { "filename", "filename*" }));
    }

    [Theory]
    [InlineData("application/pdf", "application/pdf")]
    [InlineData("IMAGE/PNG; charset=x", "image/png")]
    [InlineData("text/html", "application/octet-stream")]
    [InlineData("image/svg+xml", "application/octet-stream")]
    [InlineData("application/xhtml+xml", "application/octet-stream")]
    [InlineData("esto no es un tipo", "application/octet-stream")]
    [InlineData(null, "application/octet-stream")]
    public async Task Descargar_SiempreAdjunto_SinCache_YSoloConTiposAdmitidos(string? guardado, string entregado)
    {
        var id = await CrearAsync(Pdf, ".pdf", mimeGuardado: guardado, nombre: "dni.pdf");

        var r = await factory.CreateAuthenticatedClient().GetAsync($"/DocumentoCliente/Descargar/{id}");

        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Equal(entregado, r.Content.Headers.ContentType!.ToString());
        Assert.Equal("attachment", r.Content.Headers.ContentDisposition!.DispositionType);
        Assert.Equal(Pdf, await r.Content.ReadAsByteArrayAsync());
        AssertSinCache(r);
    }

    [Fact]
    public async Task Details_OfreceVerElDocumentoSoloSiElFormatoSeMuestra_YSiempreLaDescarga()
    {
        var pdf = await CrearAsync(Pdf, ".pdf");
        var word = await CrearAsync([0x50, 0x4B, 3, 4], ".docx", mimeGuardado: "application/pdf");
        var client = factory.CreateAuthenticatedClient();

        var conVista = WebUtility.HtmlDecode(await client.GetStringAsync($"/DocumentoCliente/Details/{pdf}"));
        Assert.Contains($"data-documento-vista-previa=\"/DocumentoCliente/VistaPrevia/{pdf}\"", conVista);
        // Fuera y dentro del visor: la descarga es la alternativa cuando el navegador no muestra PDF.
        Assert.Equal(2, Regex.Matches(conVista, $"href=\"/DocumentoCliente/Descargar/{pdf}\"").Count);

        var sinVista = WebUtility.HtmlDecode(await client.GetStringAsync($"/DocumentoCliente/Details/{word}"));
        Assert.DoesNotContain("VistaPrevia", sinVista);
        Assert.Contains("Este formato no tiene vista previa", sinVista);
        Assert.Contains($"href=\"/DocumentoCliente/Descargar/{word}\"", sinVista);
    }

    // P-27 / DOC-11 (rediseño de Clientes, tanda 1): «Reemplazar» nunca es el botón principal; la principal depende del estado
    // (pendiente: «Verificar documento»; verificado: ninguna). Verificar y eliminar piden confirmación con título, consecuencia
    // y verbo (STANDARD §8 bis), en el detalle y en la fila del listado.
    [Fact]
    public async Task Details_LaAccionPrincipalDependeDelEstado_YVerificarYEliminarPidenConfirmacion()
    {
        var pendiente = await CrearAsync(Pdf, ".pdf");
        var clienteId = await ClienteDeAsync(pendiente);
        var verificado = await CrearAsync(Pdf, ".pdf", estado: EstadoDocumento.Verificado, clienteId: clienteId);
        var client = factory.CreateAuthenticatedClient();

        // Del encabezado al panel del cliente: fuera quedan el menú lateral y la ayuda del layout.
        static string Contenido(string html) =>
            html[html.IndexOf("class=\"card-erp-panel-padded\"", StringComparison.Ordinal)..html.IndexOf("Ver ficha del cliente", StringComparison.Ordinal)];
        static string Reemplazar(string html, int id) =>
            Regex.Match(html, $"<a\\b(?=[^>]*replaceId={id}(?!\\d))[^>]*>").Value;
        static string FormVerificar(string html, int id) =>
            Regex.Match(html, $"<form\\b(?=[^>]*action=\"/DocumentoCliente/Verificar/{id}(?!\\d))[^>]*>[\\s\\S]*?</form>").Value;

        var conPendiente = WebUtility.HtmlDecode(await client.GetStringAsync($"/DocumentoCliente/Details/{pendiente}"));
        Assert.Contains("btn-erp-secondary", Reemplazar(conPendiente, pendiente));
        Assert.DoesNotContain("btn-erp-primary", Reemplazar(conPendiente, pendiente));
        var verificar = FormVerificar(conPendiente, pendiente);
        Assert.Contains("class=\"btn-erp-primary btn-erp-block\"", verificar);
        Assert.Contains("data-confirm=\"Queda aprobado el documento «DNI» de Previa, Vista y cuenta para la documentación del crédito.", verificar);
        Assert.Contains("data-confirm-title=\"Verificar el documento\"", verificar);
        Assert.Contains("data-confirm-label=\"Sí, verificar el documento\"", verificar);
        Assert.Contains("data-confirm-tone=\"primary\"", verificar);
        Assert.Single(Regex.Matches(Contenido(conPendiente), "btn-erp-primary"));
        Assert.Contains("data-confirm-title=\"Eliminar el documento\"", conPendiente);
        Assert.Contains("data-confirm-label=\"Sí, eliminar el documento\"", conPendiente);
        Assert.Contains("con su archivo. No se puede deshacer: para recuperarlo hay que volver a subirlo.", conPendiente);
        Assert.DoesNotContain("¿Está seguro de eliminar", conPendiente);
        Assert.Contains("<dd class=\"text-sm font-medium text-white\">PDF</dd>", conPendiente);

        var conVerificado = WebUtility.HtmlDecode(await client.GetStringAsync($"/DocumentoCliente/Details/{verificado}"));
        Assert.Equal("", FormVerificar(conVerificado, verificado));
        Assert.Contains("btn-erp-secondary", Reemplazar(conVerificado, verificado));
        Assert.DoesNotContain("btn-erp-primary", Contenido(conVerificado));
        Assert.Contains("Deja de contar para la documentación del crédito.", conVerificado);

        // La fila del listado (y del diálogo por cliente, que usa la misma) también confirma antes de verificar.
        var listado = WebUtility.HtmlDecode(await client.GetStringAsync($"/DocumentoCliente?clienteId={clienteId}"));
        Assert.Contains("data-confirm-title=\"Verificar el documento\"", FormVerificar(listado, pendiente));
        Assert.Equal("", FormVerificar(listado, verificado));
        Assert.DoesNotContain("¿Está seguro de eliminar", listado);
    }

    [Fact]
    public async Task Listado_OfreceRechazarEnPendientesYVerificados_AQuienPuedeRechazar_YElRechazoQuedaConSuMotivo()
    {
        var pendiente = await CrearAsync(Pdf, ".pdf");
        var clienteId = await ClienteDeAsync(pendiente);
        // SEG-001 / Q-04 (2026-12-25): también se rechaza un documento verificado; uno rechazado o vencido no.
        var rechazables = new List<int>();
        var otros = new List<int>();
        foreach (var estado in Enum.GetValues<EstadoDocumento>().Where(e => e != EstadoDocumento.Pendiente))
            (TheBuryProject.Services.DocumentoClienteService.PuedeRechazarse(estado) ? rechazables : otros)
                .Add(await CrearAsync(Pdf, ".pdf", estado: estado, clienteId: clienteId));
        Assert.NotEmpty(rechazables);
        Assert.NotEmpty(otros);
        var soloVer = await SoloVerDocumentosAsync();
        // P6 (2026-12-25): el Vendedor ya no recibe «rechazar documentos» por tener «editar clientes»; el Gerente sí.
        using var vendedor = await ClienteHttpAsync(Roles.Gerente);

        var html = WebUtility.HtmlDecode(await vendedor.GetStringAsync($"/DocumentoCliente?clienteId={clienteId}"));
        var destino = Regex.Match(html, $"data-documento-rechazar=\"(/DocumentoCliente/Rechazar/{pendiente}[^\"]*)\"").Groups[1].Value;
        Assert.NotEmpty(destino);
        Assert.Contains("id=\"modal-rechazar-documento\"", html);
        Assert.All(rechazables, id => Assert.Contains($"data-documento-rechazar=\"/DocumentoCliente/Rechazar/{id}", html));
        Assert.All(otros, id => Assert.DoesNotContain($"/DocumentoCliente/Rechazar/{id}", html));

        var htmlSoloVer = WebUtility.HtmlDecode(await soloVer.GetStringAsync($"/DocumentoCliente?clienteId={clienteId}"));
        Assert.Contains($"/DocumentoCliente/Details/{pendiente}", htmlSoloVer);
        Assert.DoesNotContain("data-documento-rechazar", htmlSoloVer);
        Assert.DoesNotContain("modal-rechazar-documento", htmlSoloVer);

        // El envío real del diálogo: el destino que armó el servidor, con su documento y su regreso.
        var token = WebUtility.HtmlDecode(Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);
        var r = await vendedor.PostAsync(destino, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["motivo"] = "Foto ilegible", ["__RequestVerificationToken"] = token
        }));
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        Assert.Contains($"clienteId={clienteId}", r.Headers.Location!.ToString(), StringComparison.OrdinalIgnoreCase);
        Assert.Equal((EstadoDocumento.Rechazado, "Foto ilegible"), await ConContextoAsync(async ctx =>
        {
            var d = await ctx.Set<DocumentoCliente>().AsNoTracking().SingleAsync(x => x.Id == pendiente);
            return (d.Estado, d.MotivoRechazo!);
        }));
    }

    private static void AssertSinCache(HttpResponseMessage r)
    {
        var cache = r.Headers.CacheControl;
        Assert.True(cache is { NoStore: true, Private: true }, $"Cache-Control: {cache}");
        Assert.Equal("nosniff", string.Join(",", r.Headers.GetValues("X-Content-Type-Options")));
    }

    private async Task<int> CrearAsync(byte[] contenido, string extension, string? mimeGuardado = "application/pdf", string? nombre = null,
        EstadoDocumento estado = EstadoDocumento.Pendiente, bool eliminado = false, string? ruta = null, int? clienteId = null)
    {
        var fisico = $"def09_{Guid.NewGuid():N}{extension}";
        if (ruta == null)
        {
            var carpeta = Path.Combine(factory.Services.GetRequiredService<IWebHostEnvironment>().WebRootPath, "uploads", "documentos-clientes");
            Directory.CreateDirectory(carpeta);
            _archivos.Add(Path.Combine(carpeta, fisico));
            await File.WriteAllBytesAsync(_archivos[^1], contenido);
        }

        return await ConContextoAsync(async ctx =>
        {
            var documento = new DocumentoCliente
            {
                TipoDocumento = TipoDocumentoCliente.DNI, NombreArchivo = nombre ?? "dni" + extension,
                RutaArchivo = ruta ?? $"uploads/documentos-clientes/{fisico}", TipoMIME = mimeGuardado, TamanoBytes = contenido.Length,
                Estado = estado, IsDeleted = eliminado
            };
            if (clienteId is { } existente)
                documento.ClienteId = existente;
            else
                documento.Cliente = new Cliente
                {
                    Nombre = "Vista", Apellido = "Previa", TipoDocumento = "DNI", NumeroDocumento = Interlocked.Increment(ref _dni).ToString(),
                    Domicilio = "Calle 1", Telefono = "3415551000", NivelRiesgo = NivelRiesgoCredito.AprobadoCondicional, Activo = true
                };
            ctx.Add(documento);
            await ctx.SaveChangesAsync();
            return documento.Id;
        });
    }

    private Task<int> ClienteDeAsync(int documentoId) =>
        ConContextoAsync(ctx => ctx.Set<DocumentoCliente>().Where(d => d.Id == documentoId).Select(d => d.ClienteId).SingleAsync());

    private async Task<T> ConContextoAsync<T>(Func<AppDbContext, Task<T>> accion)
    {
        using var scope = factory.Services.CreateScope();
        return await accion(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    /// <summary>Usuario con un rol propio que solo tiene clientes.view y clientes.viewdocs.</summary>
    private async Task<HttpClient> SoloVerDocumentosAsync()
    {
        using var scope = factory.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rol = new IdentityRole($"VeDocs{Guid.NewGuid():N}");
        Assert.True((await scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>().CreateAsync(rol)).Succeeded);
        var acciones = await ctx.Set<AccionModulo>().Include(a => a.Modulo)
            .Where(a => a.Modulo.Clave == "clientes" && (a.Clave == "view" || a.Clave == "viewdocs")).ToListAsync();
        Assert.Equal(2, acciones.Count);
        ctx.AddRange(acciones.Select(a => new RolPermiso
        {
            RoleId = rol.Id, ModuloId = a.ModuloId, AccionId = a.Id, ClaimValue = $"clientes.{a.Clave}"
        }));
        await ctx.SaveChangesAsync();
        return await ClienteHttpAsync(rol.Name!);
    }

    private async Task<HttpClient> ClienteHttpAsync(string rol)
    {
        using var scope = factory.Services.CreateScope();
        var um = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var nombre = $"vp_{Guid.NewGuid().ToString("N")[..16]}";
        var usuario = new ApplicationUser { UserName = nombre, Email = $"{nombre}@example.invalid", EmailConfirmed = true, Activo = true };
        Assert.True((await um.CreateAsync(usuario, "Test123!")).Succeeded);
        Assert.True((await um.AddToRoleAsync(usuario, rol)).Succeeded);
        return factory.CreateClientWithUserId(usuario.Id);
    }
}
