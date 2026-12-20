using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Routing;
using TheBuryProject.ViewComponents;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// Tanda de permisos de dólares: el selector de moneda de visualización ya no depende de la autorización de la instalación y aparece en todas las
/// pantallas. Vuelve a la misma pantalla con su consulta (filtros, categoría, paginado) pero nunca refleja un returnUrl externo de la consulta.
/// </summary>
public class MonedaVisualizacionVolverTests
{
    private static string Volver(string path, string query)
    {
        var contexto = new DefaultHttpContext();
        contexto.Request.Path = path;
        contexto.Request.QueryString = new QueryString(query);
        var url = new UrlHelper(new ActionContext(contexto, new RouteData(), new ActionDescriptor()));
        return MonedaVisualizacionViewComponent.Volver(contexto.Request, url);
    }

    [Fact]
    public void ConservaLaConsulta_DeLaPantalla()
    {
        var volver = Volver("/Catalogo", "?categoriaId=3&pagina=2");

        Assert.StartsWith("/Catalogo?", volver);
        Assert.Contains("categoriaId=3", volver);
        Assert.Contains("pagina=2", volver);
    }

    [Theory]
    [InlineData("https://evil.example.com/robar")]
    [InlineData("//evil.example.com")]
    [InlineData("/\\evil.example.com")]
    public void DescartaElReturnUrlExterno_YConservaElResto(string externa)
    {
        var volver = Volver("/Credito/PagarCuota/7", "?returnUrl=" + Uri.EscapeDataString(externa) + "&x=1");

        Assert.DoesNotContain("evil", volver);
        Assert.Equal("/Credito/PagarCuota/7?x=1", volver);
    }

    [Fact]
    public void ConservaElReturnUrlLocal()
    {
        var volver = Volver("/Credito/PagarCuota/7", "?returnUrl=" + Uri.EscapeDataString("/Credito/Details/5"));

        Assert.Equal("/Credito/PagarCuota/7?returnUrl=%2FCredito%2FDetails%2F5", volver);
    }
}
