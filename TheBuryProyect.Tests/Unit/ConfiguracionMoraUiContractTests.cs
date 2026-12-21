namespace TheBuryProject.Tests.Unit;

/// <summary>
/// FASE 12B: contrato de UI de la pantalla canónica de configuración de mora
/// (Views/Mora/ConfiguracionExpandida.cshtml). Verifica que el formulario exponga
/// el flag ImpactarScorePorMora con su copy y ayuda de auditoría, que no se mezcle
/// con CambiarEstadoCuotaAuto, que publique solo los datos con efecto y que envíe al action canónico.
/// </summary>
public class ConfiguracionMoraUiContractTests
{
    private static string LeerVista() =>
        File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Mora", "ConfiguracionExpandida.cshtml"));

    [Fact]
    public void Vista_ExisteYUsaViewModelExpandido()
    {
        var view = LeerVista();

        Assert.Contains("ConfiguracionMoraExpandidaViewModel", view);
        Assert.Contains("asp-action=\"GuardarConfiguracionExpandida\"", view);
    }

    [Fact]
    public void Vista_ExponeFlagImpactarScorePorMora_ConCopyYAyudaDeAuditoria()
    {
        var view = LeerVista();

        Assert.Contains("asp-for=\"ImpactarScorePorMora\"", view);
        Assert.Contains("Recalcular el puntaje de los clientes en mora", view);
        Assert.Contains("El cambio queda en el historial de puntaje del cliente.", view);
    }

    [Fact]
    public void Vista_NoMezclaScorePorMoraConCambiarEstadoCuotaAuto()
    {
        var view = LeerVista();

        // Ambos son controles distintos: el flag de score no debe reutilizar el
        // binding de CambiarEstadoCuotaAuto.
        Assert.Contains("asp-for=\"CambiarEstadoCuotaAuto\"", view);
        Assert.Contains("asp-for=\"ImpactarScorePorMora\"", view);
        Assert.NotEqual(
            view.IndexOf("asp-for=\"CambiarEstadoCuotaAuto\"", StringComparison.Ordinal),
            view.IndexOf("asp-for=\"ImpactarScorePorMora\"", StringComparison.Ordinal));
    }

    // El servicio aplica lo que publica el formulario: un campo sin efecto que se mandara oculto podría pisar su valor guardado.
    [Fact]
    public void Vista_PublicaSoloLosOchoDatosConEfecto()
    {
        var publicados = System.Text.RegularExpressions.Regex.Matches(LeerVista(), "<input[^>]*asp-for=\"(\\w+)\"")
            .Select(m => m.Groups[1].Value);

        Assert.Equal(
            ["ActualizarMoraAutomaticamente", "CambiarEstadoCuotaAuto", "DiasAntesAlertaPreventiva", "DiasGracia", "DiasGraciaIncumplimientoAcuerdo",
             "HoraEjecucionDiaria", "Id", "ImpactarScorePorMora", "ProcesoAutomaticoActivo", "RowVersion"],
            publicados.Order(StringComparer.Ordinal));
    }

    // Las dos acciones que cambian datos dependen de «actualizar cuotas y puntajes»; la hora, de la revisión diaria. La revisión se puede
    // ejecutar también a mano, así que lo que hace no depende de que la diaria esté encendida.
    [Fact]
    public void Vista_LoDependienteVaDebajoDeLoQueLoHabilita()
    {
        var view = LeerVista();
        var hora = view.IndexOf("data-cfg-depende=\"ProcesoAutomaticoActivo\"", StringComparison.Ordinal);
        var cambios = view.IndexOf("data-cfg-depende=\"ActualizarMoraAutomaticamente\"", StringComparison.Ordinal);

        Assert.InRange(view.IndexOf("asp-for=\"HoraEjecucionDiaria\" type", StringComparison.Ordinal), hora, cambios);
        Assert.True(view.IndexOf("asp-for=\"CambiarEstadoCuotaAuto\"", StringComparison.Ordinal) > cambios);
        Assert.True(view.IndexOf("asp-for=\"ImpactarScorePorMora\"", StringComparison.Ordinal) > cambios);
    }

    [Fact]
    public void Vista_AvisaDeCambiosSinGuardar_YConservaLoRechazado()
    {
        var view = LeerVista();

        Assert.Contains("data-cfg-form data-prevent-double-submit data-cfg-rechazado=", view);
        Assert.Contains("_RechazoConfiguracion.cshtml", view);
        Assert.Contains("_BarraGuardado.cshtml", view);
        Assert.Contains("js/configuracion-general.js", view);
        Assert.Contains("js/credito-personal-config.js", view); // dibuja lo dependiente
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
