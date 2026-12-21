namespace TheBuryProject.Tests.Unit;

// -------------------------------------------------------------------------
// PUN-ML8: UI administrativa de ConfiguracionPunitorio, sección «Recargo por atraso» (#s7) de Crédito personal:
// _CreditoAtraso.cshtml (qué rige e historial) y _CreditoAtrasoCambiar.cshtml (diálogo con su propio formulario).
//
// Contrato congelado del spec: la UI administra versiones, no parámetros mutables. Ninguna versión existente se edita,
// ninguna autorización se confía al navegador y ninguna fórmula financiera se duplica en JavaScript.
// -------------------------------------------------------------------------

public class ConfiguracionPunitorioUiContractTests
{
    private static string Leer(params string[] partes) =>
        File.ReadAllText(Path.Combine(new[] { FindRepoRoot() }.Concat(partes).ToArray())).ReplaceLineEndings("\n");

    private static string LeerSeccion() => Leer("Views", "ConfiguracionPago", "_CreditoAtraso.cshtml");

    private static string LeerDialogo() => Leer("Views", "ConfiguracionPago", "_CreditoAtrasoCambiar.cshtml");

    private static string LeerPantalla() => Leer("Views", "ConfiguracionPago", "CreditoPersonal_tw.cshtml") + LeerSeccion() + LeerDialogo();

    private static string LeerScript() => Leer("wwwroot", "js", "credito-personal-config.js");

    [Fact]
    public void Vista_ExponeLaSeccionDelRecargoPorAtraso()
    {
        var view = LeerSeccion();

        Assert.Contains("<details class=\"erp-seccion\" id=\"s7\">", view);
        Assert.Contains("Recargo por atraso", view);
    }

    // H-03 (auditoria funcional): la confirmación de una fecha pasada no puede saltear la validacion del formulario.
    [Fact]
    public void Vista_ConfirmacionRetroactivaNoSalteaLaValidacion()
    {
        var script = LeerScript();

        var inicio = script.IndexOf("atraso.addEventListener('submit'", StringComparison.Ordinal);
        Assert.True(inicio > 0);
        var bloque = script[inicio..script.IndexOf("revisarMotivo();\n        ejemploAtraso();", inicio, StringComparison.Ordinal)];

        // Valida antes de pedir la confirmación y confirma con requestSubmit (que valida), nunca con form.submit() a secas.
        var valida = bloque.IndexOf("if (!atraso.checkValidity()) return;", StringComparison.Ordinal);
        var confirma = bloque.IndexOf("TheBury.confirmAction(", StringComparison.Ordinal);
        Assert.True(valida > 0 && confirma > valida);
        Assert.Contains("atraso.requestSubmit()", bloque);
        Assert.DoesNotContain("atraso.submit()", script);
        // El motivo es obligatorio con una fecha pasada.
        Assert.Contains("fechaPasada() && motivo.value.trim() === ''", script);
        // La vigencia retroactiva es legítima: el campo no puede imponer min = hoy (volvería inválido el formulario antes de confirmar).
        Assert.Contains("data-fecha=\"hoy-libre\" id=\"pun-vigente-desde\"", LeerDialogo());
    }

    [Fact]
    public void Vista_LaSeccionYElDialogoEstanGateadosPorSuPermiso()
    {
        var principal = Leer("Views", "ConfiguracionPago", "CreditoPersonal_tw.cshtml");

        Assert.Contains("var puedeVerPunitorio = User.TienePermiso(\"configuracion\", \"viewpunitorio\");", principal);
        Assert.Contains("var puedeGestionarPunitorio = puedeVerPunitorio && User.TienePermiso(\"configuracion\", \"managepunitorio\");", principal);
        Assert.Matches(@"@if \(puedeVerPunitorio\)\s*\{\s*<partial name=""_CreditoAtraso"" />", principal);
        Assert.Matches(@"@if \(puedeGestionarPunitorio\)\s*\{\s*<partial name=""_CreditoAtrasoCambiar"" />", principal);
        // El botón que abre el diálogo, también.
        Assert.Matches(@"@if \(puedeCambiar\)\s*\{\s*<button type=""button""[^>]*data-dialogo-abrir=""m-punitorio""", LeerSeccion());
    }

    [Fact]
    public void Vista_NoExponeCredito_TasaInteresParaPunitorios()
    {
        var view = LeerPantalla();

        Assert.DoesNotContain("Credito.TasaInteres", view);
        Assert.DoesNotContain("Credito!.TasaInteres", view);
    }

    [Fact]
    public void Vista_NoExponeConfiguracionMora_TasaMoraBaseComoSiFueraPunitorio()
    {
        Assert.DoesNotContain("TasaMoraBase", LeerPantalla());
    }

    [Fact]
    public void Vista_NoLeeCuota_MontoPunitorioLegacy()
    {
        Assert.DoesNotContain("MontoPunitorio", LeerPantalla());
    }

    [Fact]
    public void Vista_NoExponeAutorizadoParaRetroactivoComoCampoDeFormulario()
    {
        var view = LeerPantalla();

        // No debe existir un input/campo bindable con ese nombre: lo resuelve el servidor con configuracion.retroactivepunitorio.
        Assert.DoesNotContain("AutorizadoParaRetroactivo", view);
        Assert.DoesNotContain("AplicacionRetroactiva", view);
    }

    [Fact]
    public void Vista_ProrrateoDiarioNoEsUnInputEditable()
    {
        var view = LeerPantalla();

        // Se cuenta en la frase («calculado día por día»), nunca como un campo.
        Assert.Contains("calculado día por día", view);
        Assert.DoesNotContain("ProrrateoDiario", view);
    }

    [Fact]
    public void Vista_HistorialDePunitorios_NoOfreceEditarNiEliminar()
    {
        var view = LeerPantalla();

        Assert.DoesNotContain("asp-action=\"EditarVersionPunitorio\"", view);
        Assert.DoesNotContain("asp-action=\"EliminarVersionPunitorio\"", view);
        Assert.DoesNotContain("EditarConfiguracionPunitorio", view);
        Assert.DoesNotContain("EliminarConfiguracionPunitorio", view);
        // Y lo dice antes de guardar.
        Assert.Contains("Un cambio guardado no se edita ni se borra", view);
    }

    [Fact]
    public void Vista_FormularioCrearVersionPosteaAUnaAccionDistintaDeCreditoPersonal()
    {
        var view = LeerDialogo();

        Assert.Contains("<form id=\"punitorio-form\" asp-action=\"CrearVersionPunitorio\"", view);
        // Fuera del formulario grande: un formulario no puede ir dentro de otro.
        var principal = Leer("Views", "ConfiguracionPago", "CreditoPersonal_tw.cshtml");
        Assert.True(principal.IndexOf("<partial name=\"_CreditoAtrasoCambiar\" />", StringComparison.Ordinal) > principal.IndexOf("</form>", StringComparison.Ordinal));
        Assert.DoesNotContain("<form", LeerSeccion());
    }

    [Fact]
    public void Vista_ElDialogoEsNativoYTieneNombre()
    {
        // <dialog> con showModal(): el rol, el foco contenido y Escape los da el navegador.
        var view = LeerDialogo();

        Assert.Contains("<dialog id=\"m-punitorio\"", view);
        Assert.Contains("aria-labelledby=\"m-punitorio-titulo\"", view);
        Assert.Contains("id=\"m-punitorio-titulo\"", view);
        Assert.Contains("data-dialogo-cerrar>Cancelar</button>", view);
    }

    [Fact]
    public void Vista_PreviewDePunitoriosUsaElEndpointServerSide_NoFormulaPropia()
    {
        var script = LeerScript();

        Assert.Contains("data-url-atraso=\"@Url.Action(\"PreviewPunitorio\", \"ConfiguracionPago\")\"", LeerDialogo());
        Assert.Contains("getAttribute('data-url-atraso')", script);
        Assert.Contains("p.importe", script);
        // La fórmula (saldoBase * porcentaje/100 * dias/periodoDias) no debe aparecer en JS.
        Assert.DoesNotContain("porcentaje / 100", script);
        Assert.DoesNotContain("porcentaje/100", script);
        Assert.DoesNotContain("porcentaje.value / 100", script);
    }

    [Fact]
    public void Vista_HistorialMarcaVigenteFuturaInactivaYRetroactiva()
    {
        var view = LeerSeccion();

        // El estado se lee: el color acompaña, no reemplaza.
        Assert.Matches(@"v\.EsVigenteHoy\)\s*\{[^}]*""Rige hoy"" : ""Rige hoy: no se cobra""", view);
        Assert.Matches(@"v\.EsFutura\)\s*\{[^}]*""Próximo"" : ""Próximo: no se cobra""", view);
        Assert.Contains("\"Anterior\" : \"Anterior: no se cobraba\"", view);
        Assert.Matches(@"v\.EsRetroactiva\)\s*\{[^}]*Con fecha pasada", view);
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
