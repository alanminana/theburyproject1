using Xunit;

namespace TheBuryProject.Tests.Unit;

/// <summary>Contratos de vista del cierre de las tandas modulares de Crédito, Venta y Cotización.</summary>
public class CierreTandasUiContractTests
{
    [Fact]
    public void Imprimir_MuestraServiciosYElTotalACobrarDelServidor()
    {
        var vista = Leer("Views", "Cotizacion", "Imprimir_tw.cshtml");

        Assert.Contains("Model.ImporteArmados.ToString(\"C2\")", vista);
        Assert.Contains("Model.ImporteEnvio.ToString(\"C2\")", vista);
        Assert.Contains("<span>Total</span><strong>@Model.TotalACobrar.ToString(\"C2\")</strong>", vista);
    }

    [Fact]
    public void BajaDeVenta_SoloOfreceElFormularioConPermisoDeEliminar()
    {
        var vista = Leer("Views", "Venta", "Delete_tw.cshtml");

        var gate = vista.IndexOf("User.TienePermiso(\"ventas\", \"delete\")", StringComparison.Ordinal);
        var formulario = vista.IndexOf("<form asp-action=\"Delete\"", StringComparison.Ordinal);
        Assert.True(gate >= 0 && gate < formulario);
    }

    [Fact]
    public void CuotasVencidas_UsaLaMismaReglaDeVencidaQueElDetalle()
    {
        var vista = Leer("Views", "Credito", "CuotasVencidas_tw.cshtml");

        Assert.Contains("cuota.EstaVencida && cuota.Estado == EstadoCuota.Pendiente", vista);
    }

    private static string Leer(params string[] partes)
    {
        var dir = AppContext.BaseDirectory;
        while (dir != null && !File.Exists(Path.Combine(dir, "TheBuryProyect.csproj")))
            dir = Directory.GetParent(dir)?.FullName;

        Assert.NotNull(dir);
        return File.ReadAllText(Path.Combine([dir, .. partes]));
    }
}
