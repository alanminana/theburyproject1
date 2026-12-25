using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;

namespace TheBuryProject.Tests.Unit.MercadoLibre;

/// <summary>DEF-010: mapa único de estado y subestado del envío, con la etiqueta en español y el código original.</summary>
public class MercadoLibreEnvioTextoTests
{
    [Theory]
    [InlineData(MercadoLibreShipmentEstadoInterno.Pendiente, "Pendiente")]
    [InlineData(MercadoLibreShipmentEstadoInterno.ListoParaDespachar, "Listo para despachar")]
    [InlineData(MercadoLibreShipmentEstadoInterno.Despachado, "Despachado")]
    [InlineData(MercadoLibreShipmentEstadoInterno.EnCamino, "En camino")]
    [InlineData(MercadoLibreShipmentEstadoInterno.Entregado, "Entregado")]
    [InlineData(MercadoLibreShipmentEstadoInterno.Cancelado, "Cancelado")]
    [InlineData(MercadoLibreShipmentEstadoInterno.Demorado, "Demorado")]
    [InlineData(MercadoLibreShipmentEstadoInterno.Desconocido, "Desconocido")]
    public void Interno_DaElNombreEnEspanol(MercadoLibreShipmentEstadoInterno estado, string esperado) =>
        Assert.Equal(esperado, MercadoLibreEnvioTexto.Interno(estado));

    [Fact]
    public void Interno_NingunValorDelEnumSeMuestraConElNombreDeCodigoPegado()
    {
        // Un valor nuevo del enum sin texto caería en ToString() («ListoParaDespachar»): se nota por las palabras pegadas.
        foreach (var estado in Enum.GetValues<MercadoLibreShipmentEstadoInterno>())
        {
            var texto = MercadoLibreEnvioTexto.Interno(estado);
            Assert.False(string.IsNullOrWhiteSpace(texto));
            Assert.DoesNotMatch("[a-z][A-Z]", texto);
        }
    }

    [Theory]
    [InlineData("ready_to_ship", "Listo para despachar (ready_to_ship)")]
    [InlineData("pending", "Pendiente (pending)")]
    [InlineData("to_be_agreed", "A convenir (to_be_agreed)")]
    [InlineData("handling", "En preparación (handling)")]
    [InlineData("shipped", "Despachado (shipped)")]
    [InlineData("delivered", "Entregado (delivered)")]
    [InlineData("not_delivered", "No entregado (not_delivered)")]
    [InlineData("cancelled", "Cancelado (cancelled)")]
    [InlineData("canceled", "Cancelado (canceled)")]
    [InlineData(" READY_TO_SHIP ", "Listo para despachar (READY_TO_SHIP)")]
    public void Estado_EtiquetaYCodigo(string codigo, string esperado) =>
        Assert.Equal(esperado, MercadoLibreEnvioTexto.Estado(codigo));

    [Theory]
    [InlineData("printed", "Etiqueta impresa (printed)")]
    [InlineData("in_transit", "En tránsito (in_transit)")]
    [InlineData("out_for_delivery", "En reparto (out_for_delivery)")]
    [InlineData("returning_to_sender", "Volviendo al vendedor (returning_to_sender)")]
    [InlineData("delayed", "Demorado (delayed)")]
    public void Subestado_EtiquetaYCodigo(string codigo, string esperado) =>
        Assert.Equal(esperado, MercadoLibreEnvioTexto.Subestado(codigo));

    [Fact]
    public void UnCodigoDesconocido_SeMuestraCrudo()
    {
        Assert.Equal("unknown", MercadoLibreEnvioTexto.Estado("unknown"));
        Assert.Equal("nuevo_estado_ml", MercadoLibreEnvioTexto.Subestado("nuevo_estado_ml"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void SinValor_DevuelveNull(string? codigo)
    {
        Assert.Null(MercadoLibreEnvioTexto.Estado(codigo));
        Assert.Null(MercadoLibreEnvioTexto.Subestado(codigo));
    }

    [Fact]
    public void EstadoYSubestado_TienenMapasSeparados()
    {
        // «delayed» es subestado; como estado no está en el mapa y queda crudo.
        Assert.Equal("delayed", MercadoLibreEnvioTexto.Estado("delayed"));
        Assert.Equal("ready_to_ship", MercadoLibreEnvioTexto.Subestado("ready_to_ship"));
    }
}
