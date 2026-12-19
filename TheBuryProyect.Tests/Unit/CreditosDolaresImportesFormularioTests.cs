using TheBuryProject.Controllers;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// Tanda de permisos de dólares (L2): la tasa y los gastos en dólares de un plan llegan como texto desde la sección s8 de Crédito personal y se
/// interpretan con el contrato de separadores del ERP, sin depender de la cultura del pedido. Vacío = sin configurar.
/// </summary>
public class CreditosDolaresImportesFormularioTests
{
    [Theory]
    [InlineData("12,5", 12.5)]
    [InlineData("12.5", 12.5)]
    [InlineData("1.234,56", 1234.56)]
    [InlineData("1,234.56", 1234.56)]
    [InlineData(" 7,25 ", 7.25)]
    [InlineData("0", 0)]
    public void ImporteValido_SeLeeSinDependerDeLaCultura(string texto, double esperado)
    {
        Assert.True(ConfiguracionPagoController.IntentarLeerImporte(texto, out var valor));
        Assert.Equal((decimal)esperado, valor);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Vacio_EsSinConfigurar(string? texto)
    {
        Assert.True(ConfiguracionPagoController.IntentarLeerImporte(texto, out var valor));
        Assert.Null(valor);
    }

    [Theory]
    [InlineData("doce")]
    [InlineData("12%")]
    public void Invalido_SeRechaza(string texto) =>
        Assert.False(ConfiguracionPagoController.IntentarLeerImporte(texto, out _));
}
