using System.Text.RegularExpressions;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// Crédito personal (Configuración): una sola página con secciones plegables. La vista y sus parciales solo presentan; los ejemplos
/// de cada plan los calcula el servidor y el guion (credito-personal-config.js) los lee.
/// </summary>
public class CreditoPersonalConfigUiContractTests
{
    private static string Leer(params string[] partes) =>
        File.ReadAllText(Path.Combine(new[] { FindRepoRoot() }.Concat(partes).ToArray())).ReplaceLineEndings("\n");

    private static string LeerVista() => Leer("Views", "ConfiguracionPago", "CreditoPersonal_tw.cshtml");

    private static string LeerScript() => Leer("wwwroot", "js", "credito-personal-config.js");

    /// <summary>La vista con todos sus parciales (Views/ConfiguracionPago/_Credito*.cshtml).</summary>
    private static string LeerPantalla() => LeerVista() + string.Concat(
        Directory.GetFiles(Path.Combine(FindRepoRoot(), "Views", "ConfiguracionPago"), "_Credito*.cshtml").Order().Select(File.ReadAllText));

    [Fact]
    public void Vista_ExponeLimitesCanonicosPorPuntaje()
    {
        var view = LeerVista();

        Assert.Contains("LimitesPorPuntaje", view);
        // El cupo sale del puntaje 0-5 del cliente; la UI lo dice en lenguaje llano (sin nombres de
        // clases/tablas internas como PuntajeCliente/PuntajesCreditoLimite/ClienteAptitudService).
        Assert.Contains("Límite de crédito por puntaje", view);
        Assert.Contains("según su puntaje, de 0 a 5", view);
        Assert.DoesNotContain("PuntajesCreditoLimite", view);
        Assert.DoesNotContain("ClienteAptitudService", view);
    }

    [Fact]
    public void Vista_NoExponeConfiguracionLegacyDeMontos0A10()
    {
        var view = LeerPantalla();

        Assert.DoesNotContain("MontosPorPuntaje", view);
        Assert.DoesNotContain("MontoPorPuntajeCreditoViewModel", view);
        Assert.DoesNotContain("0-10", view);
        Assert.DoesNotContain("Monto disponible por puntaje", view);
    }

    [Fact]
    public void Vista_NoExponeScoringLegacyDeAprobacion()
    {
        var view = LeerPantalla();

        Assert.DoesNotContain("ScoringThresholds", view);
        Assert.DoesNotContain("PuntajeMinimoParaAprobacion", view);
        Assert.DoesNotContain("PuntajeMinimoParaAnalisis", view);
        Assert.DoesNotContain("MontoRequiereGarante", view);
        Assert.DoesNotContain("Configuracion avanzada del motor de scoring", view);
    }

    // La CSP no admite código ni estilos en línea: todo vive en credito-personal-config.js y configuracion-creditos.css.
    [Fact]
    public void Pantalla_SinCodigoNiEstilosEnLinea()
    {
        var view = LeerPantalla();

        Assert.DoesNotContain("onclick=", view);
        Assert.DoesNotContain("<style", view);
        Assert.DoesNotContain(" style=", view);
        Assert.DoesNotMatch(new Regex(@"<script(?![^>]*\ssrc=)"), view);
        Assert.DoesNotContain("openCreditoModal", view);
        Assert.DoesNotContain("m-historial", view);
    }

    // Sin «Resumen» ni pestañas internas: el valor guardado se lee en el renglón de cada sección, sin abrirla.
    [Fact]
    public void CadaSeccionDiceSuValorEnElRenglon_YSeAbreEnPlanesDeCuotas()
    {
        var view = LeerPantalla();

        Assert.DoesNotContain("data-target=", view);
        Assert.DoesNotContain("id=\"s1\"", view);
        var secciones = Regex.Matches(view, @"<details class=""erp-seccion""[^>]*>.*?</summary>", RegexOptions.Singleline);
        Assert.Equal(8, secciones.Count);
        Assert.All(secciones, s => Assert.Contains("erp-seccion__resumen", s.Value));
        Assert.Equal("s2", Regex.Match(Assert.Single(secciones, s => Regex.IsMatch(s.Value, @"^<details[^>]* open>")).Value, "id=\"([^\"]+)\"").Groups[1].Value);
        // Anclas que usan otras pantallas y las redirecciones del servidor.
        foreach (var ancla in new[] { "s2", "s3", "s4", "s7", "s8" })
            Assert.Contains($"id=\"{ancla}\"", view);
    }

    // -------------------------------------------------------------------------
    // Los planes hablan de un recargo sobre el TOTAL, nunca de tasa mensual / TEA / interés compuesto / sistema francés.
    // El perfil queda afuera a propósito: PerfilCredito.TasaMensual es otro dato (nunca aporta el recargo) y se llama así.
    // -------------------------------------------------------------------------

    [Fact]
    public void Planes_NoMencionanSemanticaMensualOCompuesta()
    {
        var seccion = LeerPlanesYRecargoGeneral();

        Assert.DoesNotContain("tasa mensual", seccion, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("TEA", seccion);
        Assert.DoesNotContain("interés compuesto", seccion, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("interes compuesto", seccion, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("sistema francés", seccion, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("sistema frances", seccion, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Planes_DicenQueElRecargoEsSobreElTotal()
    {
        Assert.Contains("El recargo se cobra una sola vez, sobre el total de la compra.", LeerPlanesYRecargoGeneral());
    }

    [Fact]
    public void Planes_ElEjemploUsaElEndpointCanonico_NoFormulaPropia()
    {
        var script = LeerScript();

        Assert.Contains("data-url-recargo=\"@Url.Action(\"PreviewRecargoCreditoPersonal\", \"ConfiguracionPago\")\"", LeerVista());
        Assert.Contains("getAttribute('data-url-recargo')", script);
        Assert.DoesNotContain("Math.pow", script, StringComparison.OrdinalIgnoreCase);
    }

    // -------------------------------------------------------------------------
    // El ejemplo lee el vector exacto que devuelve el endpoint (misma fuente que persiste el guardado real), nunca
    // reconstruye la última cuota multiplicando o restando en JavaScript: esa reconstrucción puede no cerrar contra el
    // total financiado cuando el residuo de redondeo cae en la última cuota (caso reportado: 100.000/12/0%).
    // -------------------------------------------------------------------------

    [Fact]
    public void Planes_ElEjemploConsumeElVectorDeCuotas_SinReconstruirElResiduo()
    {
        var script = LeerScript();

        Assert.Contains("data.cuotas", script);
        Assert.Contains("vector[0].total", script);
        Assert.Contains("vector[vector.length - 1].total", script);
        Assert.DoesNotContain("Math.floor", script);
        Assert.DoesNotContain("Math.ceil", script);
        Assert.DoesNotContain("% cuotas", script);
        Assert.DoesNotContain("totalFinanciado -", script);
        Assert.DoesNotContain("totalFinanciado /", script);
    }

    // -------------------------------------------------------------------------
    // Un plan activo sin recargo propio usa el recargo general al vender: la pantalla lo anuncia y no lo presenta como un
    // dato que falta ni como algo que el guardado vaya a rechazar.
    // -------------------------------------------------------------------------

    [Fact]
    public void Planes_SinRecargoPropio_AnuncianQueUsanElGeneral_NoUnRechazo()
    {
        var seccion = LeerPlanesYRecargoGeneral();

        Assert.Contains("Un plan sin recargo propio usa el recargo general.", seccion);
        Assert.Contains("Vacío usa el recargo general.", seccion);
        Assert.Contains("Con 0 no tiene recargo.", seccion);
        var campo = Regex.Match(seccion, @"<input asp-for=""CuotasCreditoPersonal\[i\]\.TasaMensual""[^@]*").Value;
        Assert.Contains("placeholder=\"General\"", campo);
        Assert.DoesNotContain("required", campo);
        Assert.DoesNotContain("el guardado lo va a rechazar", seccion, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void RecargoGeneral_DiceQueLoUsanLosPlanesSinRecargoPropio()
    {
        Assert.Contains("Lo usan los planes que no tienen un recargo propio.", LeerPlanesYRecargoGeneral());
        // El ejemplo de un plan vacío se calcula con el recargo general, igual que al vender.
        Assert.Contains("data-recargo-general", LeerVista());
        Assert.Contains("[data-recargo-general]", LeerScript());
    }

    // -------------------------------------------------------------------------
    // «Cuotas sin recargo» por plan: exclusivamente un checkbox por número de cuota, nunca texto libre. El binding es
    // directo a CuotaCreditoPersonalViewModel.CuotasSinRecargo.
    // -------------------------------------------------------------------------

    [Fact]
    public void CuotasSinRecargo_UsaCheckboxPorNumeroDeCuota()
    {
        var seccion = LeerPlanesYRecargoGeneral();

        Assert.Contains("<input type=\"checkbox\" name=\"CuotasCreditoPersonal[@i].CuotasSinRecargo\" value=\"@n\"", seccion);
        Assert.Contains("Cuotas sin recargo", seccion);
    }

    [Fact]
    public void CuotasSinRecargo_NoUsaTextoLibreNiCsv()
    {
        var seccion = LeerPlanesYRecargoGeneral();

        Assert.DoesNotContain("<textarea", seccion, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("type=\"text\" name=\"CuotasCreditoPersonal", seccion, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("CuotasSinRecargoCsv", seccion, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void CuotasSinRecargo_AvisaQueTieneQueQuedarUnaConRecargo_SoloSiElPlanTieneRecargo()
    {
        // Con 0 % todas pueden estar marcadas. El guion solo avisa: decide ConfiguracionCreditoPersonalCuotaSinRecargoRules.
        var script = LeerScript();

        Assert.Contains("al menos una cuota con recargo", script);
        Assert.Contains("parseFloat(recargo.value) > 0", script);
    }

    [Fact]
    public void CuotasSinRecargo_SoloParaPlanesYaGuardados()
    {
        // Un plan sin Id todavía (agregado en el mismo envío) no muestra sus cuotas sin recargo: el controller no tiene a
        // qué plan atar la selección hasta el próximo GET.
        Assert.Contains("cuota.Id > 0", LeerPlanesYRecargoGeneral());
    }

    // La cantidad del alta nace vacía y no es obligatoria en el HTML: «Guardar cambios» no agrega un plan ni queda trabado.
    [Fact]
    public void AltaDePlan_NoSeEnviaNiTrabaElGuardadoSiNadieLaPidio()
    {
        var campo = Regex.Match(LeerPlanesYRecargoGeneral(), @"<input id=""nuevaCuotaCantidad"".*?/>", RegexOptions.Singleline).Value;

        Assert.Contains("value=\"@Escrito(\"nuevaCuotaCantidad\")\"", campo);
        Assert.Contains("data-obligatorio", campo);
        Assert.DoesNotContain(" required", campo);
    }

    /// <summary>Planes de cuotas (#s2), Recargo general y el diálogo «Agregar un plan».</summary>
    private static string LeerPlanesYRecargoGeneral()
    {
        var view = LeerVista();
        return Tramo(view, "<details class=\"erp-seccion\" id=\"s2\"", "<partial name=\"_CreditoAtraso\"")
            + Tramo(view, "<dialog id=\"m-cuota\"", "<dialog id=\"m-perfil\"");
    }

    private static string Tramo(string texto, string desde, string hasta)
    {
        var inicio = texto.IndexOf(desde, StringComparison.Ordinal);
        var fin = inicio < 0 ? -1 : texto.IndexOf(hasta, inicio, StringComparison.Ordinal);
        Assert.True(fin > inicio, $"No se encontró el tramo que empieza en {desde}.");
        return texto[inicio..fin];
    }

    private static string FindRepoRoot()
    {
        var current = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (current != null)
        {
            if (File.Exists(Path.Combine(current.FullName, "TheBuryProyect.csproj")))
                return current.FullName;
            current = current.Parent;
        }

        throw new DirectoryNotFoundException("No se encontro la raiz del repositorio.");
    }
}
