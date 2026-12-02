using System.Text.RegularExpressions;

namespace TheBuryProject.Tests.Architecture;

/// <summary>
/// Dolarización fase 4 (4.1): ningún código nuevo puede tocar deuda de créditos en dólares ni leer cuotas/saldos sin que
/// alguien lo clasifique. Ver docs/dolarizacion/fase-4-diseno.md §5 y fase-4-consumidores.md.
/// </summary>
public class CreditosDolarizadosArquitecturaTests
{
    private static readonly string[] CarpetasDeCodigo =
        { "Services", "Controllers", "Areas", "Helpers", "ViewComponents", "Hubs", "Middleware", "Filters", "Extensions", "Views", "ViewModels", "Data", "Models" };

    private static readonly Regex ColumnasUsd = new(
        @"\b(MontoCapitalUsd|MontoInteresUsd|MontoTotalUsd|MontoPagadoUsd|MontoPunitorioUsd|MontoFinanciadoUsd|SaldoPendienteUsd|TipoCambioOrigen|TipoCambioCobro|ImporteUsdAcreditado|ImporteAplicadoCuotaUsd|ImporteAplicadoPunitorioUsd|ModalidadCredito)\b",
        RegexOptions.Compiled);

    /// <summary>Únicos archivos que definen, mapean o calculan con las columnas de dólares. Un lector nuevo se agrega acá a propósito, con revisión.</summary>
    private static readonly HashSet<string> AutorizadosParaColumnasUsd = new(StringComparer.OrdinalIgnoreCase)
    {
        "Models/Entities/Credito.cs",
        "Models/Entities/Cuota.cs",
        "Models/Entities/PagoCuota.cs",
        "Models/Enums/ModalidadCredito.cs",
        "Data/AppDbContext.cs",
        "Services/Moneda/CreditoDolaresCalculador.cs",
        "Data/CreditosDolaresSaveGuard.cs",
    };

    /// <summary>
    /// Lectores existentes de cuotas, pagos o <c>Credito.SaldoPendiente</c> (instantánea del 2026-12-02). Hoy no existe ningún
    /// crédito en dólares, así que son correctos; **antes** de poder otorgar el primero, cada uno debe adaptarse a
    /// <c>DeudaCreditoCalculador</c> o rechazar por modalidad (fase-4-consumidores.md). Incluye falsos positivos de otros módulos
    /// (cuentas por pagar, proveedores) para que el inventario sea explícito.
    /// </summary>
    private static readonly HashSet<string> LectoresClasificados = new(StringComparer.OrdinalIgnoreCase)
    {
        "Controllers/CajaController.cs", "Controllers/ConfiguracionPagoController.cs", "Controllers/CreditoController.cs",
        "Controllers/CuentaPorPagarController.cs", "Controllers/ProductoController.cs", "Controllers/VentaController.cs",
        "Data/AppDbContext.cs", "Helpers/AutoMapperProfile.cs", "Helpers/VentaViewBagBuilder.cs",
        "Services/ClienteAptitudService.cs", "Services/ClienteScoringCalculator.cs", "Services/ClienteScoringService.cs",
        "Services/ClienteService.cs", "Services/ContratoVentaCreditoService.cs", "Services/CreditoDisponibleService.cs",
        "Services/CreditoService.cs", "Services/CreditoSimulacionVentaService.cs", "Services/CreditoUiQueryService.cs",
        "Services/CuentaPorPagarService.cs", "Services/DashboardService.cs", "Services/Documentos/DocumentoConfiguracionService.cs",
        "Services/Documentos/DocumentoContextoBuilder.cs", "Services/Documentos/DocumentoService.cs",
        "Services/Interfaces/IFinancialCalculationService.cs", "Services/MoraService.cs", "Services/PagoCuotaBackfillService.cs",
        "Services/PlanCuotasProyector.cs", "Services/ProductoCreditoPersonalConfigService.cs", "Services/ProveedorService.cs",
        "Services/PunitorioService.cs", "Services/ReporteService.cs", "Services/ValidacionVentaService.cs", "Services/VentaService.cs",
    };

    private static readonly Regex LecturaDeCuotas = new(
        @"\.Cuotas\b|\bPagosCuota\b|\.SaldoPendiente\b|DbSet<Cuota>|DbSet<PagoCuota>|Set<Cuota>\(\)|Set<PagoCuota>\(\)", RegexOptions.Compiled);

    // Límites conocidos: es una búsqueda de texto (puede marcar comentarios y no ve lectores que solo usan cuota.MontoTotal sobre
    // una cuota recibida por parámetro) y no recorre Views/ViewModels en el inventario de lectores. Es una red de seguridad, no
    // reemplaza adaptar cada lector (fase-4-consumidores.md).
    [Fact]
    public void ColumnasEnDolares_SoloLasUsanLosArchivosAutorizados()
    {
        var infractores = ArchivosCs()
            .Where(a => ColumnasUsd.IsMatch(File.ReadAllText(a.Ruta)) && !AutorizadosParaColumnasUsd.Contains(a.Relativa))
            .Select(a => a.Relativa)
            .ToList();

        Assert.True(infractores.Count == 0,
            "Leen o escriben columnas de créditos en dólares sin estar autorizados (agregarlos a la lista solo tras adaptarlos a " +
            "DeudaCreditoCalculador y revisarlos): " + string.Join(", ", infractores));
    }

    [Fact]
    public void LectoresDeCuotasYSaldos_ConocidosYClasificados()
    {
        var sinClasificar = ArchivosCs()
            .Where(a => a.Relativa.Split('/')[0] is not ("Views" or "ViewModels" or "Models"))
            .Where(a => LecturaDeCuotas.IsMatch(File.ReadAllText(a.Ruta)))
            .Select(a => a.Relativa)
            .Where(r => !LectoresClasificados.Contains(r))
            .ToList();

        Assert.True(sinClasificar.Count == 0,
            "Archivos nuevos que leen cuotas, pagos o Credito.SaldoPendiente sin clasificar en fase-4-consumidores.md: " +
            string.Join(", ", sinClasificar));
    }

    [Fact]
    public void LaAutorizacionDelContexto_SoloLaFijaLaCompuerta()
    {
        var permitidos = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Data/AppDbContext.cs", "Data/CreditosDolaresSaveGuard.cs", "Services/Moneda/CompuertaCreditosDolarizados.cs",
        };
        var infractores = ArchivosCs()
            .Where(a => File.ReadAllText(a.Ruta).Contains("CreditosEnDolaresAutorizados", StringComparison.Ordinal) && !permitidos.Contains(a.Relativa))
            .Select(a => a.Relativa).ToList();

        Assert.True(infractores.Count == 0,
            "Solo ICompuertaCreditosDolarizados puede autorizar el guardado de créditos en dólares: " + string.Join(", ", infractores));
    }

    [Fact]
    public void LectoresClasificados_NoSeAcumulanArchivosInexistentes()
    {
        var raiz = RepoRoot();
        var inexistentes = LectoresClasificados.Where(r => !File.Exists(Path.Combine(raiz, r))).ToList();
        Assert.True(inexistentes.Count == 0, "Entradas del inventario sin archivo (actualizar la lista): " + string.Join(", ", inexistentes));
    }

    private static IEnumerable<(string Ruta, string Relativa)> ArchivosCs()
    {
        var raiz = RepoRoot();
        foreach (var carpeta in CarpetasDeCodigo)
        {
            var dir = Path.Combine(raiz, carpeta);
            if (!Directory.Exists(dir)) continue;
            foreach (var ruta in Directory.EnumerateFiles(dir, "*.*", SearchOption.AllDirectories)
                         .Where(f => f.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".cshtml", StringComparison.OrdinalIgnoreCase)))
            {
                var relativa = Path.GetRelativePath(raiz, ruta).Replace('\\', '/');
                if (relativa.StartsWith("Data/Migrations/", StringComparison.OrdinalIgnoreCase)) continue;
                yield return (ruta, relativa);
            }
        }
    }

    private static string RepoRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current != null)
        {
            if (File.Exists(Path.Combine(current.FullName, "TheBuryProyect.csproj"))) return current.FullName;
            current = current.Parent;
        }
        throw new DirectoryNotFoundException("No se encontró la raíz del repositorio.");
    }
}
