using System.Text.RegularExpressions;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// Decisión del dueño (PR #73): la barra superior de pasos del wizard de Venta permanece OCULTA y el usuario
/// navega con controles visibles. Estos contratos fijan las dos mitades: la barra sigue oculta (el DOM se conserva
/// porque el JS sincroniza estado sobre los tabs) y existen los controles que la reemplazan, sin los cuales
/// Cotizar -> Cliente (Create) y volver a un paso completado quedaban inaccesibles.
/// </summary>
public class VentaWizardNavegacionVisibleContractTests
{
    [Fact]
    public void BarraDePasos_PermaneceOcultaPorCss_PeroConservaSuDom()
    {
        var css = Read("wwwroot", "css", "venta-page-wizard.css");
        Assert.Matches(
            new Regex(@":is\(#venta-create-page, #venta-edit-page\) \.vm-hero__steps \{\s*display: none !important;\s*\}", RegexOptions.CultureInvariant),
            css);

        var parcial = Read("Views", "Venta", "_VentaWizardForm.cshtml");
        Assert.Contains("class=\"vm-hero__steps", parcial);
        Assert.Contains("role=\"tablist\"", parcial);
        Assert.Contains("id=\"step-btn-cliente\"", parcial);
    }

    [Fact]
    public void PasoAnterior_ExisteEnElHero_ComienzaOcultoYSeApagaEnElPrimerPaso()
    {
        var parcial = Read("Views", "Venta", "_VentaWizardForm.cshtml");
        var boton = Regex.Match(parcial, @"<button[^>]*data-wizard-back[^>]*>", RegexOptions.Singleline);
        Assert.True(boton.Success, "Falta el botón 'Paso anterior' (data-wizard-back).");
        Assert.Contains("hidden", boton.Value);
        Assert.Contains("Paso anterior", parcial);

        var css = Read("wwwroot", "css", "venta-page-wizard.css");
        Assert.Contains("[data-wizard-back][hidden]", css);

        var js = Read("wwwroot", "js", "venta-page-wizard.js");
        Assert.Contains("function retroceder()", js);
        Assert.Contains("querySelectorAll('[data-wizard-back]')", js);
        // El primer paso visible (Cotizar en Create, Cliente en Edit) no tiene "anterior".
        Assert.Contains("const esPrimerPaso = pasosVisibles()[0]?.getAttribute('data-step') === step;", js);
        // El hero no es sticky: el botón se coloca al comienzo del panel activo para que quede a la vista.
        Assert.Contains("panelActivo.prepend(button);", js);
        Assert.DoesNotContain("vm-hero__back", parcial);
    }

    [Fact]
    public void SiguienteDeCotizar_SoloExisteEnCreate_JuntoAlPanelCotizar()
    {
        // Ajuste del 2026-12-20: la barra va después del panel (no adentro, porque el panel es contenedor de consultas y la
        // anclaría a sí mismo), pero sigue dentro del mismo @if (pasoCotizar): solo existe en Create.
        var parcial = Read("Views", "Venta", "_VentaWizardForm.cshtml");
        var bloqueCotizar = Regex.Match(
            parcial,
            @"@if \(pasoCotizar\)\s*\{\s*<section id=""step-panel-cotizar"".*?</section>(?<despues>.*?)\n\s*\}",
            RegexOptions.Singleline);
        Assert.True(bloqueCotizar.Success, "No se encontró el panel Cotizar condicionado a Create.");
        var despues = bloqueCotizar.Groups["despues"].Value;
        Assert.Contains("class=\"vm-cotizar-nav", despues);
        Assert.Contains("data-wizard-next", despues);
        Assert.Contains("Siguiente: Cliente", despues);
        Assert.Single(Regex.Matches(parcial, "data-wizard-next"));

        // Franja fija al pie de la columna solo en Cotizar, con su alto reservado para no tapar el contenido.
        var css = Read("wwwroot", "css", "venta-page-wizard.css");
        Assert.Matches(new Regex(@"#main-content:has\(#venta-create-page\[data-paso-activo=""cotizar""\]\) \{\s*margin-bottom: var\(--vm-cotizar-nav-alto\);\s*\}", RegexOptions.CultureInvariant), css);
        Assert.Matches(new Regex(@"#venta-create-page:not\(\[data-paso-activo=""cotizar""\]\) \.vm-cotizar-nav \{\s*display: none;\s*\}", RegexOptions.CultureInvariant), css);
    }

    [Fact]
    public void ElFoco_AcompañaAlPanel_PorqueLosTabsOcultosNoPuedenRecibirlo()
    {
        var js = Read("wwwroot", "js", "venta-page-wizard.js");
        Assert.Contains("function enfocarPaso(step)", js);
        Assert.Contains("tab.offsetParent !== null", js);
        Assert.Contains("setAttribute('tabindex', '-1')", js);
        // avanzar() y retroceder() pasan por enfocarPaso en lugar de enfocar el tab oculto.
        Assert.DoesNotContain("siguiente.focus({ preventScroll: true })", js);
        Assert.Equal(2, Regex.Matches(js, @"enfocarPaso\(step\);").Count);
    }

    [Fact]
    public void EnterSobreLosControlesDePaso_NoLoCapturaElAtajoGlobalDeAvance()
    {
        // Sin esta exclusión, Enter sobre "Paso anterior" ejecutaba avanzar() (el atajo global del formulario).
        var js = Read("wwwroot", "js", "venta-page-wizard.js");
        Assert.Contains("closest('[data-wizard-back], [data-wizard-next]')", js);
        var atajo = js.IndexOf("ventaForm?.addEventListener('keydown'", StringComparison.Ordinal);
        var exclusion = js.IndexOf("closest('[data-wizard-back], [data-wizard-next]')", StringComparison.Ordinal);
        var avance = js.IndexOf("avanzar();", atajo, StringComparison.Ordinal);
        Assert.True(atajo >= 0 && exclusion > atajo && exclusion < avance, "La exclusión debe estar dentro del atajo, antes de avanzar().");
    }

    [Fact]
    public void AvanceBloqueadoSinCampoDestino_TraeElAvisoALaVista()
    {
        var js = Read("wwwroot", "js", "venta-page-wizard.js");
        Assert.Contains("if (!requisito) alerta?.scrollIntoView({ behavior: 'smooth', block: 'center' });", js);
    }

    private static string Read(params string[] parts) =>
        File.ReadAllText(Path.Combine(new[] { FindRepoRoot() }.Concat(parts).ToArray()));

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
