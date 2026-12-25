using TheBuryProject.Tests.Infrastructure;
using Xunit.Sdk;

namespace TheBuryProject.Tests.Architecture;

public sealed class ColeccionesSerialesPrimeroTests
{
    // Si el tipo o el ensamblado del atributo no coinciden, xUnit vuelve sin avisar al orden por defecto.
    [Fact]
    public void ElEnsambladoRegistraElOrdenador_ConSuNombreReal()
    {
        var tipo = typeof(ColeccionesSerialesPrimero);
        var atributo = Assert.Single(tipo.Assembly.GetCustomAttributesData(),
            a => a.AttributeType == typeof(TestCollectionOrdererAttribute));

        Assert.Equal(tipo.FullName, atributo.ConstructorArguments[0].Value);
        Assert.Equal(tipo.Assembly.GetName().Name, atributo.ConstructorArguments[1].Value);
    }

    [Fact]
    public void LosGruposSerialesHttpArrancanPrimero_YNoSePierdeNingunaColeccion()
    {
        var ensamblado = new TestAssembly(Reflector.Wrap(typeof(ColeccionesSerialesPrimero).Assembly));
        var entrada = new[]
        {
            "Test collection for TheBuryProject.Tests.Unit.B",
            "HttpIntegration.4",
            "Test collection for TheBuryProject.Tests.Integration.A",
            "HttpIntegration",
            "HttpIntegration.1",
        }.Select(nombre => new TestCollection(ensamblado, null, nombre)).ToList();

        var orden = new ColeccionesSerialesPrimero().OrderTestCollections(entrada).Select(c => c.DisplayName).ToList();

        Assert.Equal(
            [
                "HttpIntegration",
                "HttpIntegration.1",
                "HttpIntegration.4",
                "Test collection for TheBuryProject.Tests.Integration.A",
                "Test collection for TheBuryProject.Tests.Unit.B",
            ],
            orden);
    }
}
