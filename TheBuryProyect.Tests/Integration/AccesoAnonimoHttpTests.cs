using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ActionConstraints;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Xunit.Abstractions;

namespace TheBuryProject.Tests.Integration;

/// <summary>Cookie real de Identity (sin el esquema de prueba) y un testigo de las acciones MVC que llegan a ejecutarse.</summary>
public sealed class AccesoAnonimoFactory : CookieAuthWebApplicationFactory
{
    public TestigoDeAcciones Testigo { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureServices(services => services.Configure<MvcOptions>(o => o.Filters.Add(Testigo)));
    }

    public sealed class TestigoDeAcciones : IActionFilter
    {
        public ConcurrentQueue<string> Ejecutadas { get; } = new();

        public void OnActionExecuting(ActionExecutingContext context)
        {
            if (context.ActionDescriptor is ControllerActionDescriptor d)
                Ejecutadas.Enqueue($"{d.ControllerName}.{d.ActionName}");
        }

        public void OnActionExecuted(ActionExecutedContext context) { }
    }
}

/// <summary>
/// Columna «anónimo» de la matriz de autorización (A-07). <c>AutorizacionMatrizPorRolHttpTests</c> y
/// <c>AutorizacionMutantesSinEfectosHttpTests</c> recorren todas las acciones con usuarios autenticados, e
/// <c>IdentityListaBlancaHttpTests</c> las páginas de Identity: nada comprobaba que un controller, un hub o un endpoint
/// nuevo exija sesión. El inventario sale del runtime; lo público se declara acá de forma literal.
/// </summary>
[Collection("HttpIntegration.4")]
public class AccesoAnonimoHttpTests : IClassFixture<AccesoAnonimoFactory>
{
    private static readonly string[] ControllersPublicos = ["Home", "MercadoLibreWebhook"];
    private static readonly string[] EndpointsPublicos = ["/csp-report", "/health/live", "/health/ready"];

    private readonly AccesoAnonimoFactory _factory;
    private readonly ITestOutputHelper _out;

    public AccesoAnonimoHttpTests(AccesoAnonimoFactory factory, ITestOutputHelper output) => (_factory, _out) = (factory, output);

    [Fact]
    public async Task TodaAccionDeUnController_ExigeSesion_SalvoLasPublicasDeclaradas_YNingunaSeEjecuta()
    {
        var acciones = _factory.Services.GetRequiredService<IActionDescriptorCollectionProvider>().ActionDescriptors.Items
            .OfType<ControllerActionDescriptor>().ToList();
        Assert.Equal(ControllersPublicos, acciones.Where(a => a.EndpointMetadata.OfType<IAllowAnonymous>().Any())
            .Select(a => a.ControllerName).Distinct().Order());

        var cliente = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });
        var html = await (await cliente.GetAsync("/Identity/Account/Login")).Content.ReadAsStringAsync();
        var token = WebUtility.HtmlDecode(Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);
        Assert.NotEmpty(token);

        _factory.Testigo.Ejecutadas.Clear();
        var fallos = new List<string>();
        var objetivo = acciones.Where(a => !ControllersPublicos.Contains(a.ControllerName)).ToList();
        foreach (var accion in objetivo)
        {
            var ruta = "/" + Regex.Replace(accion.AttributeRouteInfo?.Template ?? $"{accion.ControllerName}/{accion.ActionName}", @"\{[^}]+\}", "1").TrimStart('/');
            var verbos = accion.ActionConstraints?.OfType<HttpMethodActionConstraint>().SelectMany(c => c.HttpMethods).ToArray() ?? ["GET", "POST"];
            foreach (var verbo in verbos)
            {
                using var respuesta = await EnviarAsync(cliente, verbo, ruta, token);
                if (!PideSesion(respuesta))
                    fallos.Add($"{verbo} {ruta} [{accion.ControllerName}.{accion.ActionName}] -> {(int)respuesta.StatusCode} {respuesta.Headers.Location}");
            }
        }

        _out.WriteLine($"{objetivo.Count} acciones como anónimo; fallos={fallos.Count}");
        Assert.True(objetivo.Count > 480, $"Inventario insuficiente: {objetivo.Count} acciones.");
        Assert.True(fallos.Count == 0, "Acciones que no exigieron sesión:\n" + string.Join("\n", fallos));
        Assert.Empty(_factory.Testigo.Ejecutadas);
    }

    [Fact]
    public async Task TodoEndpointQueNoEsMvcNiRazorPage_ExigeSesion_SalvoLosPublicosDeclarados()
    {
        var endpoints = _factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(e => e.Metadata.GetMetadata<ControllerActionDescriptor>() is null && e.Metadata.GetMetadata<PageActionDescriptor>() is null)
            .ToList();
        var publicos = endpoints.Where(e => e.Metadata.GetMetadata<IAllowAnonymous>() is not null).ToList();
        Assert.Equal(EndpointsPublicos, publicos.Select(Ruta).Distinct().Order());
        Assert.Contains(endpoints, e => Ruta(e) == "/hubs/notificaciones/negotiate");

        var cliente = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        foreach (var endpoint in endpoints.Except(publicos))
            foreach (var verbo in endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? ["GET", "POST"])
            {
                if (verbo is "OPTIONS") continue;
                using var respuesta = await cliente.SendAsync(new HttpRequestMessage(new HttpMethod(verbo), Ruta(endpoint)));
                Assert.True(PideSesion(respuesta), $"{verbo} {Ruta(endpoint)} -> {(int)respuesta.StatusCode}");
            }
    }

    private static string Ruta(RouteEndpoint e) => "/" + Regex.Replace(e.RoutePattern.RawText!, @"\{[^}]+\}", "1").TrimStart('/');

    private static bool PideSesion(HttpResponseMessage r) =>
        r.StatusCode == HttpStatusCode.Unauthorized
        || (r.StatusCode == HttpStatusCode.Redirect && r.Headers.Location!.OriginalString.Contains("/Identity/Account/Login", StringComparison.Ordinal));

    private static async Task<HttpResponseMessage> EnviarAsync(HttpClient cliente, string verbo, string ruta, string token)
    {
        HttpResponseMessage? respuesta = null;
        // Un [Consumes] distinto responde 415 desde el ruteo, antes de autorizar: se reintenta con cada tipo de contenido.
        foreach (var contenido in new Func<HttpContent>[]
                 {
                     () => new FormUrlEncodedContent([new("__RequestVerificationToken", token)]),
                     () => new StringContent("{}", Encoding.UTF8, "application/json"),
                     () => new MultipartFormDataContent { { new StringContent(token), "__RequestVerificationToken" } },
                 })
        {
            respuesta?.Dispose();
            using var pedido = new HttpRequestMessage(new HttpMethod(verbo), ruta);
            if (verbo != "GET")
            {
                pedido.Headers.Add("RequestVerificationToken", token);
                pedido.Content = contenido();
            }
            respuesta = await cliente.SendAsync(pedido);
            if (respuesta.StatusCode != HttpStatusCode.UnsupportedMediaType) break;
        }
        return respuesta!;
    }
}
