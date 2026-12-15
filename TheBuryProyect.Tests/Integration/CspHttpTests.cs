using System.Net;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using TheBuryProject.Security;

namespace TheBuryProject.Tests.Integration;

/// <summary>D-05: la CSP es opt-in (Off por defecto); en ReportOnly emite cabecera con nonce y las vistas lo propagan a sus scripts en línea.</summary>
[Collection("HttpIntegration.4")]
public sealed class CspHttpTests : IClassFixture<CustomWebApplicationFactory>, IDisposable
{
    private readonly CustomWebApplicationFactory _factory;
    public CspHttpTests(CustomWebApplicationFactory factory) => _factory = factory;

    // Cada prueba levanta su propio host: se libera al terminarla, no al final de la clase.
    private readonly List<WebApplicationFactory<Program>> _derivadas = [];

    private WebApplicationFactory<Program> Derivar(Action<IWebHostBuilder> configurar)
    {
        var derivada = _factory.WithWebHostBuilder(configurar);
        _derivadas.Add(derivada);
        return derivada;
    }

    public void Dispose() => _derivadas.ForEach(d => d.Dispose());

    private HttpClient Cliente(string? modo) =>
        Derivar(b => { if (modo != null) b.UseSetting("Csp:Mode", modo); })
            .CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    [Fact]
    public async Task PorDefecto_NoEmiteCabeceraCsp()
    {
        var r = await Cliente(null).GetAsync("/Identity/Account/Login");
        Assert.False(r.Headers.Contains("Content-Security-Policy"));
        Assert.False(r.Headers.Contains("Content-Security-Policy-Report-Only"));
    }

    [Fact]
    public async Task ReportOnly_EmiteCabeceraSinUnsafeInlineNiEval_YNonceEnScriptsInline()
    {
        // Login ya no tiene scripts en línea; la propagación del nonce se prueba con el layout del sistema.
        var r = await Cliente("ReportOnly").GetAsync("/Home/Privacy");
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.False(r.Headers.Contains("Content-Security-Policy"));
        var csp = r.Headers.GetValues("Content-Security-Policy-Report-Only").Single();
        Assert.DoesNotContain("unsafe-eval", csp);
        Assert.DoesNotContain("script-src 'self' 'unsafe-inline'", csp);
        Assert.Contains("object-src 'none'", csp);
        var nonce = System.Text.RegularExpressions.Regex.Match(csp, "'nonce-([^']+)'").Groups[1].Value;
        Assert.NotEmpty(nonce);
        var html = System.Net.WebUtility.HtmlDecode(await r.Content.ReadAsStringAsync()); // el nonce base64 puede traer + o / (codificados en el atributo)
        Assert.Contains($"nonce=\"{nonce}\"", html);
    }

    [Fact]
    public async Task Enforce_UsaCabeceraDefinitiva()
    {
        var r = await Cliente("Enforce").GetAsync("/Identity/Account/Login");
        Assert.True(r.Headers.Contains("Content-Security-Policy"));
    }

    [Fact]
    public async Task ReporteCsp_AceptaPostAnonimoYResponde204()
    {
        var cliente = Cliente("ReportOnly");
        var r = await cliente.PostAsync("/csp-report",
            new StringContent("{\"csp-report\":{\"violated-directive\":\"script-src-attr\"}}", Encoding.UTF8, "application/csp-report"));
        Assert.Equal(HttpStatusCode.NoContent, r.StatusCode);
        var basura = await cliente.PostAsync("/csp-report", new StringContent("no es json", Encoding.UTF8, "application/csp-report"));
        Assert.Equal(HttpStatusCode.BadRequest, basura.StatusCode);
        var enorme = await cliente.PostAsync("/csp-report", new StringContent(new string('x', 20_000), Encoding.UTF8, "application/csp-report"));
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, enorme.StatusCode);
    }

    [Fact]
    public async Task ReporteCsp_ConCspApagada_Devuelve404()
    {
        var r = await Cliente(null).PostAsync("/csp-report",
            new StringContent("{\"csp-report\":{}}", Encoding.UTF8, "application/csp-report"));
        Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
    }

    // ---- F2.2 (2026-11-11): configuración que no puede debilitar la política en silencio, nonce por solicitud, errores/parciales y reportes ----

    [Theory]
    [InlineData("Enforced")]
    [InlineData("5")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("ReportOnly,Enforce")]
    [InlineData("true")]
    public void ModoInvalido_ImpideElArranque_NoDegradaEnSilencio(string valor)
    {
        // Sin validación, "5" caía en Report-Only y "" en Off sin avisar. Con ValidateOnStart el host no arranca.
        var factory = Derivar(b => b.UseSetting("Csp:Mode", valor));
        Assert.ThrowsAny<Exception>(() => factory.CreateClient());
    }

    [Theory]
    [InlineData("enforce")]
    [InlineData("ENFORCE")]
    [InlineData("Enforce")]
    public async Task Enforce_NoDependeDeMayusculas(string valor)
    {
        var r = await Cliente(valor).GetAsync("/Identity/Account/Login");
        Assert.True(r.Headers.Contains("Content-Security-Policy"));
        Assert.False(r.Headers.Contains("Content-Security-Policy-Report-Only"));
    }

    [Fact]
    public async Task Nonce_EsDistintoEnCadaSolicitud_YCoincideConElDeLosScripts()
    {
        var c = Cliente("Enforce");
        var nonces = new HashSet<string>();
        for (var i = 0; i < 5; i++)
        {
            var r = await c.GetAsync("/Identity/Account/Login");
            var csp = r.Headers.GetValues("Content-Security-Policy").Single();
            var nonce = System.Text.RegularExpressions.Regex.Match(csp, "script-src 'self' 'nonce-([^']+)'").Groups[1].Value;
            Assert.True(nonce.Length >= 16);
            Assert.True(nonces.Add(nonce), "el nonce se repitió entre solicitudes");
            // el nonce de style-src es el mismo de la solicitud (no uno global)
            Assert.Contains($"style-src 'self' 'nonce-{nonce}'", csp);
        }
    }

    [Theory]
    [InlineData("/ruta-que-no-existe", "text/html")]
    [InlineData("/ruta-que-no-existe", "application/json")]
    [InlineData("/api/ruta-que-no-existe", "application/json")]
    [InlineData("/Venta/Index", "text/html")]          // 302 a login (anónimo)
    [InlineData("/Home/Estado?code=404", "text/html")]
    public async Task Enforce_RespuestasDeErrorYRedireccionTambienLlevanLaCabecera(string ruta, string accept)
    {
        var c = Cliente("Enforce");
        using var req = new HttpRequestMessage(HttpMethod.Get, ruta);
        req.Headers.Accept.ParseAdd(accept);
        var r = await c.SendAsync(req);
        Assert.True(r.Headers.Contains("Content-Security-Policy"), $"{ruta} ({(int)r.StatusCode}) sin cabecera CSP");
    }

    [Fact]
    public async Task Enforce_ElEndpointDeReporteYLosPostRechazadosTambienLlevanLaCabecera()
    {
        var c = Cliente("Enforce");
        var r = await c.PostAsync("/csp-report", new StringContent("no es json", Encoding.UTF8, "application/csp-report"));
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.True(r.Headers.Contains("Content-Security-Policy"));
    }

    [Fact]
    public async Task ReporteCsp_SeLoguea_YElRateLimitCorta_DespuesDelLimite()
    {
        var logs = new CapturaLogs();
        var c = Derivar(b =>
        {
            b.UseSetting("Csp:Mode", "Enforce");
            b.ConfigureServices(sv => Microsoft.Extensions.DependencyInjection.ServiceCollectionServiceExtensions.AddSingleton<Microsoft.Extensions.Logging.ILoggerProvider>(sv, logs));
        }).CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var cuerpo = "{\"csp-report\":{\"document-uri\":\"http://x/\",\"violated-directive\":\"script-src-elem\",\"blocked-uri\":\"inline\"}}";
        HttpStatusCode? primero = null, ultimo = null;
        var aceptados = 0;
        for (var i = 0; i < 40; i++)
        {
            var r = await c.PostAsync("/csp-report", new StringContent(cuerpo, Encoding.UTF8, "application/csp-report"));
            primero ??= r.StatusCode;
            ultimo = r.StatusCode;
            if (r.StatusCode == HttpStatusCode.NoContent) aceptados++;
        }
        Assert.Equal(HttpStatusCode.NoContent, primero);
        Assert.Equal(HttpStatusCode.TooManyRequests, ultimo);
        Assert.Equal(30, aceptados); // PermitLimit por IP y minuto
        var avisos = logs.Mensajes.Where(m => m.Contains("CSP violation") && m.Contains("violated-directive=script-src-elem")).ToList();
        Assert.Equal(30, avisos.Count);
    }

    [Fact]
    public async Task ReporteCsp_NoLoguea_QueryNiFragmento_DeLasUrls()
    {
        // D-05: los logs de la ventana de observacion se archivan 90 dias; un reporte de /Identity/Account/ResetPassword?code=...
        // o de una busqueda ?q=<DNI> no puede dejar el token ni el dato personal en el log.
        var logs = new CapturaLogs();
        var c = Derivar(b =>
        {
            b.UseSetting("Csp:Mode", "ReportOnly");
            b.ConfigureServices(sv => Microsoft.Extensions.DependencyInjection.ServiceCollectionServiceExtensions.AddSingleton<Microsoft.Extensions.Logging.ILoggerProvider>(sv, logs));
        }).CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var cuerpo = "{\"csp-report\":{\"document-uri\":\"https://erp.local/Identity/Account/ResetPassword?code=TOKEN-SECRETO&email=a@b.c#frag-sec\"," +
                     "\"violated-directive\":\"img-src\",\"effective-directive\":\"img-src\"," +
                     "\"blocked-uri\":\"https://cdn.example/x.png?sig=FIRMA-SECRETA\"," +
                     "\"source-file\":\"https://erp.local/js/a.js?v=DNI-30123456\",\"line-number\":7,\"disposition\":\"report\"}}";
        var r = await c.PostAsync("/csp-report", new StringContent(cuerpo, Encoding.UTF8, "application/csp-report"));
        Assert.Equal(HttpStatusCode.NoContent, r.StatusCode);
        var aviso = Assert.Single(logs.Mensajes, m => m.Contains("CSP violation"));
        Assert.Contains("document-uri=https://erp.local/Identity/Account/ResetPassword |", aviso);
        Assert.Contains("blocked-uri=https://cdn.example/x.png |", aviso);
        Assert.Contains("source-file=https://erp.local/js/a.js |", aviso);
        Assert.Contains("line-number=7", aviso);
        foreach (var secreto in new[] { "TOKEN-SECRETO", "FIRMA-SECRETA", "DNI-30123456", "frag-sec", "a@b.c" })
            Assert.DoesNotContain(secreto, aviso);
    }

    [Fact]
    public async Task ReporteCsp_NoLoguea_NonceDeLaPolitica_NiContenidoData_NiCredencialesEnUrl()
    {
        var logs = new CapturaLogs();
        var c = Derivar(b =>
        {
            b.UseSetting("Csp:Mode", "ReportOnly");
            b.ConfigureServices(sv => Microsoft.Extensions.DependencyInjection.ServiceCollectionServiceExtensions.AddSingleton<Microsoft.Extensions.Logging.ILoggerProvider>(sv, logs));
        }).CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var cuerpo = "{\"csp-report\":{\"document-uri\":\"https://usr:PASS-SECRETA@erp.local/Cliente\"," +
                     "\"violated-directive\":\"script-src-elem 'self' 'nonce-NONCE-SECRETO'\",\"effective-directive\":\"script-src-elem 'nonce-NONCE-SECRETO'\"," +
                     "\"blocked-uri\":\"data:text/plain;base64,CONTENIDO-SECRETO\",\"disposition\":\"report\"}}";
        var r = await c.PostAsync("/csp-report", new StringContent(cuerpo, Encoding.UTF8, "application/csp-report"));
        Assert.Equal(HttpStatusCode.NoContent, r.StatusCode);
        var aviso = Assert.Single(logs.Mensajes, m => m.Contains("CSP violation"));
        foreach (var secreto in new[] { "NONCE-SECRETO", "CONTENIDO-SECRETO", "PASS-SECRETA", "usr:" })
            Assert.DoesNotContain(secreto, aviso);
        Assert.Contains("document-uri=https://erp.local/Cliente", aviso);
        Assert.Contains("blocked-uri=data:text/plain;base64,…", aviso);
        Assert.Contains("violated-directive=script-src-elem 'self' 'nonce-…'", aviso);
    }

    private sealed class CapturaLogs : Microsoft.Extensions.Logging.ILoggerProvider
    {
        public System.Collections.Concurrent.ConcurrentBag<string> Mensajes { get; } = new();
        public Microsoft.Extensions.Logging.ILogger CreateLogger(string categoria) => new L(categoria, Mensajes);
        public void Dispose() { }
        private sealed class L(string categoria, System.Collections.Concurrent.ConcurrentBag<string> m) : Microsoft.Extensions.Logging.ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel nivel) => true;
            public void Log<TState>(Microsoft.Extensions.Logging.LogLevel nivel, Microsoft.Extensions.Logging.EventId id, TState state, Exception? ex, Func<TState, Exception?, string> f)
            {
                if (categoria == "CspReport" && nivel == Microsoft.Extensions.Logging.LogLevel.Warning) m.Add(f(state, ex));
            }
        }
    }

    [Fact]
    public async Task Politica_FrameSrcPermiteBlobPorLaVistaPreviaPdf_SinAmpliarAOrigenesExternos()
    {
        // Regresion 2026-11-11: DocumentosConfig muestra el PDF en un iframe con URL blob:; frame-src 'self' lo bloqueaba bajo Enforce.
        var r = await Cliente("Enforce").GetAsync("/Identity/Account/Login");
        var csp = r.Headers.GetValues("Content-Security-Policy").Single();
        var frameSrc = csp.Split(';', StringSplitOptions.TrimEntries).Single(d => d.StartsWith("frame-src "));
        Assert.Equal("frame-src 'self' blob:", frameSrc);
        Assert.Contains("object-src 'none'", csp);
        Assert.DoesNotContain("unsafe-inline", csp.Split(';', StringSplitOptions.TrimEntries).Single(d => d.StartsWith("script-src ")));
    }

    [Fact]
    public async Task Politica_ImgSrcAdmiteSoloElHostExactoDeLasFotosDeMercadoLibre_PorHttps_YNoCambiaElResto()
    {
        // B2 (2026-12-15): las fotos de una publicación importada vienen de https://http2.mlstatic.com (pictures[].secure_url) y la CSP
        // las bloqueaba. Se admite ese host exacto, solo por https y solo en img-src: sin comodines, sin http y sin tocar otra directiva.
        var r = await Cliente("Enforce").GetAsync("/Identity/Account/Login");
        var csp = r.Headers.GetValues("Content-Security-Policy").Single();
        var directivas = csp.Split(';', StringSplitOptions.TrimEntries);

        Assert.Equal("img-src 'self' data: blob: https://http2.mlstatic.com", directivas.Single(d => d.StartsWith("img-src ")));
        Assert.DoesNotContain("*", csp);
        Assert.DoesNotContain("http:", csp);
        Assert.Single(directivas, d => d.Contains("mlstatic"));

        // El resto de la política queda exactamente como estaba (el nonce cambia por solicitud).
        var nonce = System.Text.RegularExpressions.Regex.Match(csp, "'nonce-([^']+)'").Groups[1].Value;
        Assert.Equal(
            "default-src 'self'; " +
            $"script-src 'self' 'nonce-{nonce}'; script-src-attr 'none'; style-src 'self' 'nonce-{nonce}'; style-src-attr 'unsafe-inline'; " +
            "font-src 'self' data:; img-src 'self' data: blob: https://http2.mlstatic.com; connect-src 'self'; frame-src 'self' blob:; " +
            "object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'self'; report-uri /csp-report",
            csp);
    }

    [Theory]
    [InlineData("http://http2.mlstatic.com/D_NQ_NP_1-O.jpg", "https://http2.mlstatic.com/D_NQ_NP_1-O.jpg")]
    [InlineData("HTTP://HTTP2.MLSTATIC.COM/D_2.jpg?x=1#f", "https://HTTP2.MLSTATIC.COM/D_2.jpg?x=1#f")]
    [InlineData("http://http2.mlstatic.com", "https://http2.mlstatic.com")]
    [InlineData("https://http2.mlstatic.com/D_3.jpg", "https://http2.mlstatic.com/D_3.jpg")]
    // Ningún otro host se toca: la CSP los sigue bloqueando y la miniatura dice «Sin vista previa».
    [InlineData("http://otro.example/x.jpg", "http://otro.example/x.jpg")]
    [InlineData("http://mla-s1-p.mlstatic.com/x.jpg", "http://mla-s1-p.mlstatic.com/x.jpg")]
    [InlineData("http://http2.mlstatic.com.evil.example/x.jpg", "http://http2.mlstatic.com.evil.example/x.jpg")]
    [InlineData("http://http2.mlstatic.com:8080/x.jpg", "http://http2.mlstatic.com:8080/x.jpg")]
    [InlineData("http://usr@http2.mlstatic.com/x.jpg", "http://usr@http2.mlstatic.com/x.jpg")]
    [InlineData("/uploads/mercadolibre/a.png", "/uploads/mercadolibre/a.png")]
    [InlineData("", "")]
    public void UrlImagenParaMostrar_PasaAHttpsSoloLasFotosDeMercadoLibre(string url, string esperada)
    {
        // B2: una foto de Mercado Libre que llega en http (sin secure_url) se muestra por https: la CSP no admite http.
        Assert.Equal(esperada, CspPolicy.UrlImagenParaMostrar(url));
    }
}
