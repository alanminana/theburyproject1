using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Unit;

// El texto de la mora en la ficha del cliente (solapa Crédito): en palabras, sin «umbral» ni nombres internos,
// y con singular real. Los cortes son «>=», por eso dice «o más».
public class AptitudMoraDetalleTextosTests
{
    [Theory]
    [InlineData(40, 30, 10, "Tiene una cuota con 40 días de atraso; con 30 días o más no puede sacar crédito.")]
    [InlineData(15, 30, 10, "Tiene una cuota con 15 días de atraso; con 10 días o más necesita autorización para sacar crédito.")]
    [InlineData(1, 30, 10, "Tiene una cuota con 1 día de atraso; con 10 días o más va a necesitar autorización para sacar crédito.")]
    [InlineData(5, null, null, "Tiene una cuota con 5 días de atraso.")]
    public void MensajeUmbralDias_EnPalabras(int dias, int? noApto, int? autorizacion, string esperado)
    {
        var mora = new AptitudMoraDetalle
        {
            TieneMora = true,
            DiasMaximoMora = dias,
            DiasParaNoApto = noApto,
            DiasParaRequerirAutorizacion = autorizacion
        };

        Assert.Equal(esperado, mora.MensajeUmbralDias);
    }

    [Fact]
    public void MensajeUmbralDias_SinMora_NoHayTexto()
    {
        Assert.Null(new AptitudMoraDetalle { TieneMora = false, DiasMaximoMora = 0 }.MensajeUmbralDias);
    }
}
