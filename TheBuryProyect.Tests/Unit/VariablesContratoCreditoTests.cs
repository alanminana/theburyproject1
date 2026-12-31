using TheBuryProject.Helpers;
using TheBuryProject.Services.Documentos;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// La lista de variables del contrato de crédito personal es la misma en la plantilla en uso y en el editor: cada una la
/// reconoce el servidor y tiene ejemplo para la vista previa.
/// </summary>
public class VariablesContratoCreditoTests
{
    [Fact]
    public void CadaVariable_LaReconoceElServidor_YTieneEjemplo()
    {
        foreach (var variable in VariablesContratoCredito.Grupos.SelectMany(g => g.Variables))
        {
            Assert.True(CatalogoDocumento.EsTokenConocido(variable.Clave), $"{variable.Clave} no es una variable del contrato");
            Assert.False(string.IsNullOrWhiteSpace(variable.Ejemplo), $"{variable.Clave} sin ejemplo");
            Assert.Equal(variable.Ejemplo, VariablesContratoCredito.Ejemplos[variable.Clave]);
        }
    }

    [Fact]
    public void ElRecargoSeOfreceEnPalabras_YElPorcentajeDiarioSoloSeMuestraEnPlantillasViejas()
    {
        var claves = VariablesContratoCredito.Grupos.SelectMany(g => g.Variables).Select(v => v.Clave).ToList();

        Assert.Contains("INTERES_MORA_TEXTO", claves);
        Assert.DoesNotContain("INTERES_MORA", claves);
        Assert.True(VariablesContratoCredito.Ejemplos.ContainsKey("INTERES_MORA"));
        Assert.Equal(claves.Count, claves.Distinct().Count());
        Assert.Equal(claves.Count, VariablesContratoCredito.Total);
    }
}
