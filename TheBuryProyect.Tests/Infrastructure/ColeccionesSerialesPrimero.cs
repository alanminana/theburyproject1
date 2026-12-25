using Xunit;
using Xunit.Abstractions;

[assembly: TestCollectionOrderer(
    TheBuryProject.Tests.Infrastructure.ColeccionesSerialesPrimero.Tipo,
    TheBuryProject.Tests.Infrastructure.ColeccionesSerialesPrimero.Ensamblado)]

namespace TheBuryProject.Tests.Infrastructure;

/// <summary>
/// Orden de arranque de las colecciones: primero los grupos seriales de pruebas HTTP (<c>HttpIntegration</c> y sus particiones), después el
/// resto por nombre. Las colecciones corren en paralelo, pero arrancan en este orden a medida que se liberan hilos (en el runner del CI hay
/// 4). Con el orden por defecto, la particion más cargada arrancaba recién en el minuto 8 y era lo último en terminar: corría sola los
/// últimos 7 de los 21 minutos de la suite (CI de la PR #445, 2026-12-25). Arrancar primero las cadenas seriales largas deja que las
/// clases cortas llenen los huecos. No cambia qué corre en paralelo con qué, ni el límite de hosts web simultáneos.
/// </summary>
public sealed class ColeccionesSerialesPrimero : ITestCollectionOrderer
{
    internal const string Tipo = "TheBuryProject.Tests.Infrastructure.ColeccionesSerialesPrimero";
    internal const string Ensamblado = "TheBuryProyect.Tests";
    internal const string PrefijoSerialHttp = "HttpIntegration";

    public IEnumerable<ITestCollection> OrderTestCollections(IEnumerable<ITestCollection> testCollections) =>
        testCollections
            .OrderBy(c => c.DisplayName.StartsWith(PrefijoSerialHttp, StringComparison.Ordinal) ? 0 : 1)
            .ThenBy(c => c.DisplayName, StringComparer.Ordinal)
            .ThenBy(c => c.UniqueID);
}
