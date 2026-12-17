using System.Text.RegularExpressions;
using TheBuryProject.Services;

namespace TheBuryProject.Tests.Architecture;

/// <summary>
/// El simulador de la Central de Deudores (scripts/qa/bcra-sim) existe solo en las pilas descartables de QA. La instalación real no
/// puede recibirlo: docker-compose.yml no trae ajustes E2E__ ni el servicio, el despliegue usa solo docker-compose.yml, el preflight
/// lo rechaza y la app solo acepta la dirección exacta del simulador, que tiene que coincidir con la del overlay.
/// </summary>
public class BcraSimuladorAislamientoContractTests
{
    private const string Overlay = "scripts/qa/bcra-sim/docker-compose.bcra-sim.yml";

    [Fact]
    public void LaComposicionDeProduccion_NoTraeAjustesDePrueba_NiElSimulador()
    {
        var compose = Leer("docker-compose.yml");

        Assert.DoesNotContain("E2E__", compose);
        Assert.DoesNotContain("bcra-sim", compose);
        Assert.DoesNotContain("E2E_", Leer(".env.example"));
    }

    [Fact]
    public void ElDespliegue_UsaSoloLaComposicionDeProduccion()
    {
        var lib = Leer("scripts/deploy/lib.sh");

        Assert.Contains("DP_COMPOSE_FILES=(-f \"$REPO_DIR/docker-compose.yml\")", lib);
        Assert.DoesNotContain("bcra-sim", lib);
        Assert.DoesNotContain("docker-compose.ci.yml", lib);
    }

    [Fact]
    public void ElPreflight_RechazaAjustesYSimuladoresDePrueba()
    {
        var preflight = Leer("scripts/deploy/preflight.sh");

        Assert.Contains("define variables de prueba E2E_", preflight);
        Assert.Contains("grep -qE 'E2E__|bcra-sim'", preflight);
        Assert.Contains("bash scripts/deploy/test-preflight-simuladores.sh", Leer(".github/workflows/ci.yml"));
    }

    [Fact]
    public void ElOverlay_ApuntaALaDireccionQueLaAppAcepta_YCortaLaSalidaAlBcraReal()
    {
        var overlay = Leer(Overlay);

        Assert.Contains($"E2E__BcraBaseUrl: \"{BcraEndpoint.SimuladorRegresion.OriginalString}\"", overlay);
        Assert.Contains("\"api.bcra.gob.ar:127.0.0.1\"", overlay);
        Assert.Contains("condition: service_healthy", overlay);
        // Sin puertos publicados: solo lo alcanza la app por la red interna.
        Assert.DoesNotMatch(new Regex(@"^\s*ports:", RegexOptions.Multiline), overlay);
        Assert.Contains(":8080 {", Leer("scripts/qa/bcra-sim/Caddyfile"));
        Assert.Equal(8080, BcraEndpoint.SimuladorRegresion.Port);
        Assert.Equal("bcra-sim", BcraEndpoint.SimuladorRegresion.Host);
    }

    [Theory]
    [InlineData("scripts/qa/p07/run-p07.sh", 1)]
    [InlineData("scripts/qa/p07/run-dr-datos.sh", 4)]
    [InlineData("scripts/qa/ui-stack/run-ui-stack.sh", 2)]
    public void LasPilasDeRegresion_LevantanElSimulador(string runner, int composiciones)
    {
        var script = Leer(runner);

        Assert.Equal(composiciones, Regex.Matches(script, Regex.Escape(Overlay)).Count);
        Assert.Equal(composiciones, Regex.Matches(script, Regex.Escape("docker-compose.ci.yml")).Count
            - Regex.Matches(script, @"#.*docker-compose\.ci\.yml").Count);
    }

    private static string Leer(string relativo) =>
        File.ReadAllText(Path.Combine(FindRepoRoot(), relativo.Replace('/', Path.DirectorySeparatorChar)));

    private static string FindRepoRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current != null)
        {
            if (File.Exists(Path.Combine(current.FullName, "TheBuryProyect.csproj")))
                return current.FullName;
            current = current.Parent;
        }

        throw new DirectoryNotFoundException("No se encontró la raíz del repositorio a partir de AppContext.BaseDirectory.");
    }
}
