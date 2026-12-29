using TheBuryProject.Helpers;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Tests.Unit;

public class CreditoEstadoUiTests
{
    // Cada estado tiene un nombre en palabras: ninguno sale como el identificador del código («PendienteConfiguracion»).
    [Fact]
    public void Nombre_TodosLosEstados_EnPalabras()
    {
        foreach (var estado in Enum.GetValues<EstadoCredito>())
        {
            var nombre = CreditoEstadoUi.Nombre(estado);
            Assert.False(string.IsNullOrWhiteSpace(nombre));
            Assert.DoesNotMatch("[a-zá-ú][A-Z]", nombre);
        }
    }

    [Fact]
    public void Nombre_PendienteConfiguracion_FaltaConfigurar()
    {
        Assert.Equal("Falta configurar", CreditoEstadoUi.Nombre(EstadoCredito.PendienteConfiguracion));
    }
}
