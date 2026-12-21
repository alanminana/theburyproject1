namespace TheBuryProject.Tests.Unit;

/// <summary>
/// Medios de pago: una pantalla con la lista y el medio elegido, y un diálogo por entidad (medio, tarjeta y plan).
/// Los textos y los datos con que se cargan los diálogos están en <c>MediosPagoUiTests</c>.
/// </summary>
public sealed class ConfiguracionPagoGlobalAdminViewTests
{
    private static string Leer(params string[] ruta) => File.ReadAllText(Path.Combine([Raiz(), .. ruta]));

    private static string Vista(string nombre) => Leer("Views", "ConfiguracionPago", nombre);

    [Fact]
    public void MediosPago_UsaLaNavegacionComunYNoMencionaElFlujoExcluido()
    {
        var pantalla = Vista("MediosPago_tw.cshtml");
        var todo = pantalla + Vista("_MediosPlanes.cshtml") + Vista("_MediosQuitados.cshtml") + Vista("_MediosDialogos.cshtml");

        Assert.Contains("_EncabezadoConfiguracion", pantalla);
        Assert.DoesNotContain("pago por producto", todo, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("condiciones por producto", todo, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ElDialogoDelPlan_DiceCuandoSeAplicaYPublicaUnSoloPorcentajeConSigno()
    {
        var dialogos = Vista("_MediosDialogos.cshtml");

        Assert.Contains("Se aplica una sola vez sobre el total de la venta, no por cada cuota.", dialogos);
        Assert.Contains("name=\"AjustePorcentaje\" data-medios-ajuste", dialogos);
        // El campo que se escribe no lleva nombre: el que viaja es el oculto, con el signo de «Recargo» o «Descuento».
        Assert.DoesNotMatch("<input id=\"medios-plan-porcentaje\"[^>]* name=", dialogos);
        foreach (var sentido in new[] { "recargo", "descuento", "ninguno" })
            Assert.Contains($"value=\"{sentido}\" data-medios-sentido", dialogos);
    }

    [Fact]
    public void QuitarYEliminar_PidenConfirmacion()
    {
        var dialogos = Vista("_MediosDialogos.cshtml");

        foreach (var accion in new[] { "CambiarEstadoPlanGlobal", "CambiarEstadoTarjetaGlobal", "EliminarMedioPagoGlobal" })
            Assert.Matches($"<form asp-action=\"{accion}\" method=\"post\"[^>]*data-confirm=\"[^\"]+\"", dialogos);
    }

    [Fact]
    public void LosDialogos_SoloSeEscribenParaQuienPuedeEditar()
    {
        var pantalla = Vista("MediosPago_tw.cshtml");

        Assert.Contains("var puedeEditar = User.TienePermiso(\"configuracion\", \"update\");", pantalla);
        Assert.Matches("@if \\(puedeEditar\\)\\s*\\{\\s*<partial name=\"_MediosDialogos\"", pantalla);
    }

    private static string Raiz()
    {
        for (var actual = new DirectoryInfo(AppContext.BaseDirectory); actual != null; actual = actual.Parent)
        {
            if (File.Exists(Path.Combine(actual.FullName, "TheBuryProyect.csproj")))
                return actual.FullName;
        }

        throw new DirectoryNotFoundException("No se encontró la raíz del repositorio.");
    }
}
