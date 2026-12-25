namespace TheBuryProject.Tests.Unit.MercadoLibre;

/// <summary>
/// Contrato de las vistas de Mercado Libre tocadas en el cierre integral: el envío sale del mapa único (DEF-010) y el panel
/// muestra un contador por estado de webhook (DEF-009 / N-28).
/// </summary>
public class MercadoLibreVistasContratoTests
{
    private static string LeerVista(string archivo) =>
        File.ReadAllText(Path.Combine(BuscarRaiz(), "Views", "MercadoLibre1", archivo));

    [Theory]
    [InlineData("Orden.cshtml")]
    [InlineData("Ordenes.cshtml")]
    public void ElEnvio_SaleDelMapaUnico_SinPartirElNombreDelEnum(string vista)
    {
        var html = LeerVista(vista);
        Assert.Contains("MercadoLibreEnvioTexto.Interno(", html);
        Assert.DoesNotContain("EstadoEnvioInterno.ToString()", html);
    }

    [Fact]
    public void ElDetalle_MuestraElEstadoYElSubestadoDeMercadoLibreConSuCodigo()
    {
        var html = LeerVista("Orden.cshtml");
        Assert.Contains("Estado en Mercado Libre", html);
        Assert.Contains("MercadoLibreEnvioTexto.Estado(Model.ShipmentStatus)", html);
        Assert.Contains("MercadoLibreEnvioTexto.Subestado(Model.ShipmentSubStatus)", html);
    }

    [Fact]
    public void ElPanel_MuestraUnContadorPorEstadoDeWebhook()
    {
        var html = LeerVista("Dashboard.cshtml");
        foreach (var contador in new[]
                 {
                     "Model.Webhooks.Procesados", "Model.Webhooks.RetenidosSimulacion", "Model.Webhooks.Pendientes",
                     "Model.Webhooks.ConError", "Model.Webhooks.Informativos"
                 })
            Assert.Contains(contador, html);
        // Error = reintentos agotados (MercadoLibreWebhookClasificacion): un solo mosaico, sin contar dos veces la misma notificación.
        Assert.Contains("Webhooks con error (reintentos agotados)", html);
        Assert.DoesNotContain("Model.Webhooks.ReintentosAgotados", html);
    }

    private static string BuscarRaiz()
    {
        var actual = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (actual != null)
        {
            if (File.Exists(Path.Combine(actual.FullName, "TheBuryProyect.csproj")))
                return actual.FullName;
            actual = actual.Parent;
        }

        throw new DirectoryNotFoundException("No se encontró la raíz del repositorio.");
    }
}
