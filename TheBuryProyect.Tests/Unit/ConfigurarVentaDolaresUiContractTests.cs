using System.Text.RegularExpressions;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// Fase 4.2: contrato de la interfaz del crédito en dólares en el asistente de ventas. Es solo presentación (el servidor revalida rol,
/// compuerta, aceptación y cotización): estas pruebas fijan la accesibilidad del selector, que la vista de pesos no cambia y que el
/// formulario envía lo que el servidor exige.
/// </summary>
public class ConfigurarVentaDolaresUiContractTests
{
    private static string Raiz()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "TheBuryProyect.csproj"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("No se encontró la raíz del repositorio.");
    }

    private static string Leer(params string[] partes) => File.ReadAllText(Path.Combine(new[] { Raiz() }.Concat(partes).ToArray()));

    [Fact]
    public void Selector_EsUnGrupoDeRadiosConFieldsetLegendYEtiquetasAsociadas()
    {
        var parcial = Leer("Views", "Credito", "_ConfigurarVentaModalidad.cshtml");

        Assert.Matches(new Regex(@"<fieldset[^>]*>\s*<legend", RegexOptions.Singleline), parcial);
        Assert.Contains("for=\"rad-modalidad-pesos\"", parcial);
        Assert.Contains("for=\"rad-modalidad-dolares\"", parcial);
        Assert.Contains("id=\"rad-modalidad-pesos\"", parcial);
        Assert.Contains("id=\"rad-modalidad-dolares\"", parcial);
        Assert.Contains("type=\"radio\"", parcial);
    }

    [Fact]
    public void Aceptacion_EsUnCheckboxNativoConEtiquetaYLosAvisosSeAnuncianComoEstado()
    {
        var parcial = Leer("Views", "Credito", "_ConfigurarVentaModalidad.cshtml");

        Assert.Contains("type=\"checkbox\" name=\"AceptaDolares\" id=\"chk-acepta-dolares\"", parcial);
        Assert.Contains("for=\"chk-acepta-dolares\"", parcial);
        Assert.Contains("role=\"status\"", parcial);
    }

    [Fact]
    public void Selector_NoSeDibujaSiLaCompuertaEstaCerradaNiElCreditoEsEnPesos()
    {
        var parcial = Leer("Views", "Credito", "_ConfigurarVentaModalidad.cshtml");

        // Todo el contenido cuelga de esta condición: con la compuerta cerrada la vista de un crédito en pesos queda idéntica a siempre.
        Assert.Contains("@if (Model.DolaresDisponibles || Model.Modalidad == ModalidadCredito.Dolares)", parcial);
        Assert.DoesNotContain("<script", parcial);
    }

    [Theory]
    [InlineData("_ConfigurarVentaEmbebida.cshtml")]
    [InlineData("ConfigurarVenta_tw.cshtml")]
    public void LasDosVistasIncluyenElSelectorAntesDelResumenDelPlan(string vista)
    {
        var html = Leer("Views", "Credito", vista);

        var parcial = html.IndexOf("<partial name=\"_ConfigurarVentaModalidad\"", StringComparison.Ordinal);
        var simulando = html.IndexOf("id=\"plan-simulando\"", StringComparison.Ordinal);
        Assert.True(parcial > 0, "La vista no incluye el selector de moneda.");
        Assert.True(parcial < simulando, "El selector debe ir antes del estado de la simulación.");
    }

    [Fact]
    public void Js_SimulaConLaModalidad_PintaDolaresConSuPropiaUnidad_YSinAceptacionNoConfirma()
    {
        var js = Leer("wwwroot", "js", "configurar-venta-credito.js");

        Assert.Contains("params.set('modalidad', 'Dolares')", js);
        Assert.Contains("data.moneda === 'USD'", js);
        Assert.Contains("formatUsd", js);
        Assert.Contains("faltaAceptacion", js);
        Assert.Contains("credito:cotizacion-cambio", js);
        // Los importes de venta y anticipo siguen siendo pesos aunque el plan sea en dólares.
        Assert.Contains("formatCurrency(data.totalVenta", js);
        Assert.Contains("formatCurrency(data.anticipo", js);
    }

    [Fact]
    public void Js_Embebido_EnviaModalidadAceptacionYCotizacionVista_YReaccionaAlCambioDeCotizacion()
    {
        var js = Leer("wwwroot", "js", "venta-credito-embebido.js");

        Assert.Contains("params.append('Modalidad'", js);
        Assert.Contains("params.append('AceptaDolares'", js);
        Assert.Contains("params.append('TipoCambioAceptadoId'", js);
        Assert.Contains("data?.cotizacionCambio", js);
    }
}
