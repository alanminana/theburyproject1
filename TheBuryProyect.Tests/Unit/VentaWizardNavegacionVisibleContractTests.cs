using System.Text.RegularExpressions;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// Navegación de «Completar o editar una venta»: indicador de cuatro pasos a la vista, «Volver» y «Continuar» siempre en el mismo
/// lugar y con el mismo significado, foco en el título del paso y avisos sobre los botones.
/// </summary>
public class VentaWizardNavegacionVisibleContractTests
{
    [Fact]
    public void IndicadorDePasos_EstaALaVista_YNoQuedaNadaDeLaBarraVieja()
    {
        var parcial = Read("Views", "Venta", "_VentaWizardForm.cshtml");
        var css = Read("wwwroot", "css", "venta-page-wizard.css");
        var js = Read("wwwroot", "js", "venta-page-wizard.js");

        Assert.Contains("<nav class=\"venta-pasos\" aria-label=\"Pasos de la venta\">", parcial);
        Assert.DoesNotMatch(@"\.venta-pasos\s*\{[^}]*display:\s*none", css);
        foreach (var archivo in new[] { parcial, css, js })
        {
            Assert.DoesNotContain("vm-hero__steps", archivo);
            Assert.DoesNotContain("step-btn-", archivo);
            Assert.DoesNotContain("role=\"tab", archivo);
        }
    }

    [Fact]
    public void Volver_TieneSuBotonEnLaBarra_YSeApagaEnElPrimerPaso()
    {
        var parcial = Read("Views", "Venta", "_VentaWizardForm.cshtml");
        var js = Read("wwwroot", "js", "venta-page-wizard.js");

        Assert.Matches(@"<button type=""button""[^>]*data-wizard-back>Volver</button>", parcial);
        Assert.Contains("btnVolver.hidden = pasoActivo === PASOS[0];", js);
        Assert.Contains("const anterior = PASOS[PASOS.indexOf(pasoActivo) - 1];", js);
    }

    [Fact]
    public void Continuar_NoCambiaDeTexto_YEnRevisarDejaSuLugarALaAccionFinal()
    {
        var parcial = Read("Views", "Venta", "_VentaWizardForm.cshtml");
        var js = Read("wwwroot", "js", "venta-page-wizard.js");

        Assert.Matches(@"<button type=""button""[^>]*data-wizard-next[^>]*>Continuar</button>", parcial);
        Assert.Single(Regex.Matches(parcial, "data-wizard-next"));
        Assert.DoesNotContain("btnContinuar.textContent", js);
        Assert.Contains("btnContinuar.hidden = enRevisar;", js);
        // Con un crédito reservado y otra forma de pago se puede confirmar igual: el servidor lo libera al guardar, y se avisa.
        Assert.Contains("btnConfirmar.hidden = !enRevisar;", js);
        Assert.Contains("id=\"venta-credito-reservado\"", parcial);
    }

    [Fact]
    public void ElFoco_VaAlTituloDelPaso_AlCambiar_YNoAlCargar()
    {
        var js = Read("wwwroot", "js", "venta-page-wizard.js");

        Assert.Contains("document.getElementById(`paso-${paso}-titulo`)?.focus({ preventScroll: true });", js);
        // El paso inicial se anuncia sin mover el foco ni el desplazamiento.
        Assert.Matches(@"if \(inicial\) return;\s*const enfocar", js);
        Assert.Contains("setActiveStep(pasoActivo, { inicial: true });", js);
    }

    [Fact]
    public void Continuar_ConDatosPendientes_NoAvanza_LosMarcaYLlevaElFoco()
    {
        var js = Read("wwwroot", "js", "venta-page-wizard.js");

        Assert.Contains("if (llevarALoQueFalta(PASOS.slice(0, indice + 1).reverse()) || !PASOS[indice + 1]) return;", js);
        Assert.Contains("lista.filter((f) => !f.suelto).forEach((f) => marcarCampo(f.campo, f.mensaje));", js);
        Assert.Contains("irAlCampo(lista[0].campo);", js);
        // El mensaje del campo queda enlazado para lectores de pantalla.
        Assert.Contains("campo.setAttribute('aria-invalid', 'true');", js);
        Assert.Contains("aria-describedby", js);
    }

    [Fact]
    public void UnPasoSoloSeAbreSiLosAnterioresEstanCompletos_YVolverSiempreSePuede()
    {
        var js = Read("wwwroot", "js", "venta-page-wizard.js");

        Assert.Contains("boton.disabled = i > indiceActivo && !anterioresCompletos;", js);
        Assert.Contains("boton.setAttribute('aria-current', 'step');", js);
        Assert.Contains("boton.toggleAttribute('data-completo', hecho);", js);
    }

    [Fact]
    public void RechazoDelServidor_LlevaCadaMensajeAlCampoConElQueSeCorrige()
    {
        var parcial = Read("Views", "Venta", "_VentaWizardForm.cshtml");
        var js = Read("wwwroot", "js", "venta-page-wizard.js");

        Assert.Matches(@"id=""banner-errores""[^>]*role=""alert"" tabindex=""-1""", parcial);
        Assert.Contains("<li data-campo=\"@error.Campo\">@error.Mensaje</li>", parcial);
        Assert.Contains("function enlazarErroresDelServidor()", js);
        Assert.Contains("ClienteId: 'input-buscar-cliente'", js);
        Assert.Contains("banner.focus();", js);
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
