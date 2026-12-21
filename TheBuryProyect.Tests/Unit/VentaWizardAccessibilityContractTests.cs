namespace TheBuryProject.Tests.Unit;

public class VentaWizardAccessibilityContractTests
{
    [Fact]
    public void CreateRendersTheSharedWizardWithoutEmbeddingTheQuotationPage()
    {
        var view = ReadView("Create_tw.cshtml");

        Assert.Contains("<partial name=\"_VentaWizardForm\" model=\"Model\" />", view);
        // El cotizador entra como parcial reutilizable, nunca como vista completa.
        Assert.DoesNotContain("Index_tw", view);
        Assert.Contains("cotizacion-simulador.css", view);
        Assert.Contains("cotizacion-simulador-ui.js", view);
        Assert.Contains("cotizacion-simulador.js", view);
        // El enlace circular a Cotizacion/Index (que redirige a esta misma pantalla)
        // fue reemplazado por la pestaña Cotizar.
        Assert.DoesNotContain("asp-controller=\"Cotizacion\" asp-action=\"Index\"", view);
    }

    [Fact]
    public void ElFormularioDeLaVenta_NoTraeElCotizador()
    {
        // Nueva venta muestra el cotizador directamente (Create_tw); este formulario completa o corrige una venta que ya existe.
        var partial = ReadView("_VentaWizardForm.cshtml");

        Assert.DoesNotContain("_CotizadorForm", partial);
        Assert.DoesNotContain("step-panel-cotizar", partial);
    }

    [Fact]
    public void EditDoesNotLoadQuotationAssets()
    {
        var edit = ReadView("Edit_tw.cshtml");
        Assert.DoesNotContain("cotizacion-simulador", edit);
        Assert.DoesNotContain("_CotizadorForm", edit);
    }

    [Fact]
    public void SharedWizardDropsTheSelfReferencingQuotationLink()
    {
        var partial = ReadView("_VentaWizardForm.cshtml");

        Assert.DoesNotContain("Ir al cotizador", partial);
        Assert.DoesNotContain("<a asp-controller=\"Venta\" asp-action=\"Create\"", partial);
    }

    [Fact]
    public void ReusableQuotationPartialAvoidsFullViewArtifacts()
    {
        var partial = ReadCotizacionView("_CotizadorForm.cshtml");

        Assert.Contains("data-cotizacion-simulador", partial);
        // Sin layout ni secciones: es un parcial, no una vista completa.
        Assert.DoesNotContain("@section", partial);
        Assert.DoesNotContain("ViewData[\"Title\"]", partial);
        Assert.DoesNotContain("<html", partial);
        // Sin <form> propio (evita anidar dentro de #venta-form) ni antiforgery
        // duplicado: el host lo aporta y cotizacion-simulador.js lo resuelve.
        Assert.DoesNotContain("<form", partial);
        Assert.DoesNotContain("Html.AntiForgeryToken()", partial);
        // Los scripts los carga el host, no el parcial.
        Assert.DoesNotContain("<script", partial);
    }

    [Fact]
    public void StandaloneQuotationViewReusesTheSamePartial()
    {
        var view = ReadCotizacionView("Index_tw.cshtml");

        // Un único origen del markup del cotizador: la vista de pantalla completa
        // también consume el parcial en vez de duplicarlo.
        Assert.Contains("<partial name=\"_CotizadorForm\" />", view);
        Assert.Contains("Html.AntiForgeryToken()", view);
        Assert.Contains("@section Styles", view);
        Assert.Contains("@section Scripts", view);
        Assert.DoesNotContain("data-cotizacion-simulador", view);
    }

    [Fact]
    public void WizardScriptOnlyKnowsTheFourSteps()
    {
        var wizardScript = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "venta-page-wizard.js"));

        Assert.Contains("const PASOS = ['productos', 'pago', 'entrega', 'revisar'];", wizardScript);
        Assert.DoesNotContain("cotizar", wizardScript);
        Assert.DoesNotContain("cotizacion-simular", wizardScript);
    }

    [Fact]
    public void DocumentacionDelCredito_EsUnDialogoNativoConTituloEtiquetasYEstado()
    {
        var partial = ReadView("_VentaWizardForm.cshtml");

        Assert.Contains("<dialog id=\"modal-documentacion\"", partial);
        Assert.Contains("aria-labelledby=\"modal-documentacion-titulo\"", partial);
        Assert.Contains("id=\"modal-documentacion-titulo\"", partial);
        Assert.Contains("data-dialogo-abrir=\"modal-documentacion\"", partial);
        Assert.Contains("<label for=\"select-tipo-documento\">", partial);
        Assert.Contains("<label for=\"input-doc-archivo\">", partial);
        Assert.Matches("id=\"doc-upload-feedback\"[^>]*role=\"status\"", partial);
        // Se sube por separado: no puede quedar dentro del formulario de la venta.
        Assert.True(partial.IndexOf("</form>", StringComparison.Ordinal) < partial.IndexOf("<dialog id=\"modal-documentacion\"", StringComparison.Ordinal));
    }

    [Fact]
    public void SharedModalScriptReturnsFocusAndTrapsTab()
    {
        var modalScript = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "venta-module.js"));

        Assert.Contains("triggerElement.focus()", modalScript);
        Assert.Contains("event.key !== 'Tab'", modalScript);
    }

    [Fact]
    public void SharedModalFocusableSelectorExcludesHiddenInputs()
    {
        // VENTA-MODAL-FOCUS-TRAP-01: input[type="hidden"] (p.ej. el antiforgery
        // token que el FormTagHelper agrega al final del <form>) no debe contarse
        // como focusable. Si se cuela, el trap calcula un "last" invisible que el
        // navegador nunca enfoca y Tab escapa del modal en vez de volver al primero.
        var root = FindRepoRoot();
        var modalScript = File.ReadAllText(Path.Combine(root, "wwwroot", "js", "venta-module.js"));

        Assert.Contains("input:not([disabled]):not([type=\"hidden\"])", modalScript);
    }

    private static string ReadView(string name) => File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Venta", name));

    private static string ReadCotizacionView(string name) => File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Cotizacion", name));

    private static string FindRepoRoot()
    {
        var current = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "TheBuryProyect.csproj"))) return current.FullName;
            current = current.Parent;
        }

        throw new DirectoryNotFoundException("No se encontro la raiz del repositorio.");
    }
}
