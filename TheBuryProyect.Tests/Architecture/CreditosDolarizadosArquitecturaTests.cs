using System.Text.RegularExpressions;

using TheBuryProject.Services.Moneda;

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
        "Services/Moneda/SaldoCuotaDolares.cs", // lectura común de la deuda de una cuota en su moneda (mora, scoring, aptitud, dashboard)
        "Services/Moneda/PunitorioDolares.cs", // soporte técnico del punitorio en dólares (C-07 pendiente: no habilita nada)
        "Models/DTOs/DashboardDtos.cs", // transporta los importes en dólares del dashboard, aparte de los pesos (C-14)
        "Views/Credito/Index_tw.cshtml", // listado: pesos y dólares por separado
        "Views/Credito/_PanelClientePartial.cshtml", // panel por cliente: saldo y cuotas en su moneda
        "Views/Credito/DocumentoPruebaDolares_tw.cshtml", // documento de PRUEBA del laboratorio (C-12): solo muestra los datos del contexto
        "Services/Moneda/ReferenciaCotizacion.cs", // identifica la cotización de un equivalente (vigente, vencida u origen)
        "Views/Dashboard/Index.cshtml", // créditos en dólares aparte, en su moneda (C-14)
        "Data/CreditosDolaresSaveGuard.cs",
        "Data/CreditosDolaresModelConfiguration.cs",
        "Data/MigracionesGuard.cs", // nombra las columnas de la fase 4 para bloquear su DDL
        "Services/CreditoService.cs", // rechazo explícito del cobro de créditos en dólares (hasta 4.3) y otorgamiento en dólares (4.2)
        "Services/CreditoConfiguracionVentaService.cs", // traslada la modalidad elegida al comando de configuración; los gastos en dólares se rechazan
        "Views/Credito/Details_tw.cshtml", // detalle del crédito: deuda en dólares y equivalente aparte
        "Views/Credito/CuotasVencidas_tw.cshtml", // totales en pesos y en dólares separados (C-14)
        "Views/Credito/ReciboDolares_tw.cshtml", // comprobante informativo de laboratorio
        "Views/Credito/_PagoCuotaDolaresContexto.cshtml", // cuota en dólares: se muestra lo que calcula el servidor
        "Models/DTOs/ConfiguracionCreditoComando.cs", // transporta la modalidad y la cotización aceptada
        "Views/Credito/_ConfigurarVentaModalidad.cshtml", // selector de moneda del asistente (solo laboratorio, el servidor revalida)
        "Views/Venta/Details_tw.cshtml", // muestra los datos del crédito en dólares de la venta
        "Views/Venta/Confirmacion_tw.cshtml", // confirmación de solo lectura (4.9): muestra el crédito en dólares configurado, sin modificarlo
        "Services/VentaHuellaCondiciones.cs", // huella de las condiciones autorizadas (C-15 ajustada): solo lee los campos para compararlos
        // 4.7: punitorios por moneda (configuraciones independientes, ninguna predeterminada)
        "Models/Entities/ConfiguracionPunitorio.cs",
        "Models/Entities/PunitorioAplicado.cs",
        "Models/DTOs/ConfiguracionPunitorioComando.cs",
        "Services/ConfiguracionPunitorioService.cs",
        "Services/Interfaces/IConfiguracionPunitorioService.cs",
        "Views/ConfiguracionPago/_CreditoAtrasoCambiar.cshtml", // sección de punitorios: versión en dólares solo en el laboratorio
        // 4.7: reporte de diferencias de cambio (C-13 B): muestra y exporta lo registrado en cada cobro; no calcula deuda
        "Controllers/DiferenciasCambioController.cs",
        "Views/DiferenciasCambio/Index_tw.cshtml",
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
            .Where(a => ColumnasUsd.IsMatch(File.ReadAllText(a.Ruta))
                         && !AutorizadosParaColumnasUsd.Contains(a.Relativa)
                         && !Registrados().Contains(a.Relativa)                       // lectores del inventario (adaptados, rechazan o pendientes con su nota)
                         && !a.Relativa.StartsWith("ViewModels/", StringComparison.Ordinal)  // transportan datos, no deciden
                         && !a.Relativa.StartsWith("Services/Models/", StringComparison.Ordinal))
            .Select(a => a.Relativa)
            .ToList();

        Assert.True(infractores.Count == 0,
            "Leen o escriben columnas de créditos en dólares sin estar autorizados (agregarlos a la lista solo tras adaptarlos a " +
            "DeudaCreditoCalculador y revisarlos): " + string.Join(", ", infractores));
    }

    private static HashSet<string> Registrados() =>
        LectoresDeDeudaEnDolares.Todos.Select(l => l.Archivo).ToHashSet(StringComparer.OrdinalIgnoreCase);

    // E-06 (cierre integral 2026-12-13): el crédito también se lee navegando desde otra entidad (venta.Credito, v.Credito!.Estado). El filtro
    // SoloPesosFijos lo deja en null para un crédito en dólares sin que nada falle: así pasó E-05 (devoluciones) sin que esta prueba avisara.
    // Receptor en minúscula (variable o parámetro de lambda) para no confundirlo con un valor de enum como TipoTarjeta.Credito.
    private static readonly Regex LecturaDelCreditoPorNavegacion = new(@"\b[a-z_]\w*[!?]?\.Credito\b", RegexOptions.Compiled);

    [Fact]
    public void LectoresDeCuotasYSaldos_TodosEstanEnElInventarioEjecutable()
    {
        var registrados = Registrados();
        var sinClasificar = ArchivosCs()
            .Where(a => a.Relativa.Split('/')[0] is not ("Views" or "ViewModels" or "Models"))
            .Where(a => File.ReadAllText(a.Ruta) is var texto
                        && (LecturaDeCuotas.IsMatch(texto) || LecturaDelCreditoPorNavegacion.IsMatch(texto)))
            .Select(a => a.Relativa)
            .Where(r => !registrados.Contains(r))
            .ToList();

        Assert.True(sinClasificar.Count == 0,
            "Archivos que leen cuotas, pagos, Credito.SaldoPendiente o el crédito de otra entidad (venta.Credito) y no están en " +
            "LectoresDeDeudaEnDolares: " + string.Join(", ", sinClasificar));
    }

    [Fact]
    public void InventarioDeLectores_NoTieneEntradasSinArchivoNiDuplicadas()
    {
        var raiz = RepoRoot();
        var inexistentes = LectoresDeDeudaEnDolares.Todos.Where(l => !File.Exists(Path.Combine(raiz, l.Archivo))).Select(l => l.Archivo).ToList();
        Assert.True(inexistentes.Count == 0, "Entradas del inventario sin archivo: " + string.Join(", ", inexistentes));

        var duplicadas = LectoresDeDeudaEnDolares.Todos.GroupBy(l => l.Archivo, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        Assert.True(duplicadas.Count == 0, "Entradas duplicadas: " + string.Join(", ", duplicadas));
    }

    private static readonly Regex DeclaraManejoDeDolares = new(
        @"ConCreditosEnDolares|ValuacionDeuda|CreditoDolaresCalculador|ModalidadCredito", RegexOptions.Compiled);

    [Fact]
    public void UnLectorAdaptadoORechazante_RealmenteDeclaraComoManejaLosDolares()
    {
        var raiz = RepoRoot();
        var sinDeclarar = LectoresDeDeudaEnDolares.Todos
            .Where(l => l.Estado is EstadoLectorDeuda.Adaptado or EstadoLectorDeuda.RechazaExpresamente)
            .Where(l => !DeclaraManejoDeDolares.IsMatch(File.ReadAllText(Path.Combine(raiz, l.Archivo))))
            .Select(l => l.Archivo).ToList();
        Assert.True(sinDeclarar.Count == 0,
            "Marcados como Adaptado/RechazaExpresamente sin ninguna referencia a los créditos en dólares: " + string.Join(", ", sinDeclarar));
    }

    [Fact]
    public void LosLectoresAdaptadosOPendientes_TienenUnaNotaConLoQueFalta()
    {
        var sinNota = LectoresDeDeudaEnDolares.Todos
            .Where(l => l.Estado is EstadoLectorDeuda.PendienteUsd or EstadoLectorDeuda.Adaptado or EstadoLectorDeuda.RechazaExpresamente)
            .Where(l => string.IsNullOrWhiteSpace(l.Nota) || string.IsNullOrWhiteSpace(l.Etapa))
            .Select(l => l.Archivo).ToList();
        Assert.True(sinNota.Count == 0, "Sin etapa o nota: " + string.Join(", ", sinNota));
    }

    [Fact]
    public void ElOptInAlosCreditosEnDolares_SoloLoUsanLosArchivosDelInventario()
    {
        var declaran = LectoresDeDeudaEnDolares.Todos.Select(l => l.Archivo).ToHashSet(StringComparer.OrdinalIgnoreCase);
        declaran.UnionWith(new[] { "Data/CreditosDolaresModelConfiguration.cs", "Services/Moneda/LectoresDeDeudaEnDolares.cs", "Data/CreditosDolaresSaveGuard.cs" });

        var infractores = ArchivosCs()
            .Where(a =>
            {
                var t = File.ReadAllText(a.Ruta);
                return (t.Contains("ConCreditosEnDolares", StringComparison.Ordinal) || t.Contains("ConEliminadosYCreditosEnDolares", StringComparison.Ordinal))
                       && !declaran.Contains(a.Relativa);
            })
            .Select(a => a.Relativa).ToList();
        Assert.True(infractores.Count == 0, "Usan el opt-in a créditos en dólares sin estar en el inventario de lectores: " + string.Join(", ", infractores));
    }

    private static readonly Regex IgnoraTodosLosFiltros = new(
        @"(Cuotas|PagosCuota|Creditos|PunitoriosAplicados|AcuerdosPago|AlertasCobranza|ContratosVentaCredito|AcuerdoPagoCuotasCubiertas)[^;]{0,160}?\.IgnoreQueryFilters\(\)",
        RegexOptions.Compiled | RegexOptions.Singleline);

    [Fact]
    public void IgnoreQueryFilters_PeladoNoSeUsaSobreLasEntidadesProtegidas()
    {
        var infractores = ArchivosCs()
            .Where(a => a.Relativa.StartsWith("Services/") || a.Relativa.StartsWith("Controllers/") || a.Relativa.StartsWith("Helpers/") || a.Relativa.StartsWith("Areas/") || a.Relativa.StartsWith("Data/"))
            .Where(a => a.Relativa != "Data/CreditosDolaresModelConfiguration.cs")
            .Where(a => IgnoraTodosLosFiltros.IsMatch(File.ReadAllText(a.Ruta)))
            .Select(a => a.Relativa).ToList();

        Assert.True(infractores.Count == 0,
            "IgnoreQueryFilters() sin argumentos sobre entidades protegidas (usar ConCreditosEnDolares / ConEliminadosYCreditosEnDolares según lo que se necesite): " +
            string.Join(", ", infractores));
    }

    [Fact]
    public void LaAutorizacionDelContexto_SoloLaFijaLaCompuerta()
    {
        var permitidos = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Data/AppDbContext.cs", "Data/CreditosDolaresSaveGuard.cs", "Services/Moneda/CompuertaCreditosDolarizados.cs",
        };
        var infractores = ArchivosCs()
            .Where(a =>
            {
                var t = File.ReadAllText(a.Ruta);
                return (t.Contains("CreditosEnDolaresAutorizados", StringComparison.Ordinal) || t.Contains("OperacionAutorizada", StringComparison.Ordinal))
                       && !permitidos.Contains(a.Relativa);
            })
            .Select(a => a.Relativa).ToList();

        Assert.True(infractores.Count == 0,
            "Solo ICompuertaCreditosDolarizados puede autorizar el guardado de créditos en dólares: " + string.Join(", ", infractores));
    }

    [Fact]
    public void LaAutorizacionGeneralDeLaInstalacion_YaNoLaLeeNiLaEscribeNadie()
    {
        // Tanda de permisos de dólares (2026-12-19): las cuatro columnas A10 quedan como legado (sin migración). Solo las declaran la entidad, su
        // configuración de modelo y las migraciones; ningún servicio, controlador ni vista las lee o escribe (las operaciones las gobiernan permisos).
        var permitidos = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Data/MonedaModelConfiguration.cs", "Models/Entities/ConfiguracionMoneda.cs"
        };
        var uso = new Regex(@"InstalacionDolares(Autorizada|CambiadaPor|CambiadaUtc|PrimeraAutorizacionUtc)|CambioAutorizacionInstalacionDolaresPermitido",
            RegexOptions.Compiled);
        var infractores = ArchivosCs()
            .Where(a => !a.Relativa.StartsWith("Migrations/") && !permitidos.Contains(a.Relativa))
            .Where(a => uso.IsMatch(File.ReadAllText(a.Ruta)))
            .Select(a => a.Relativa).ToList();

        Assert.True(infractores.Count == 0,
            "Nadie lee ni escribe la autorización general de la instalación (legado A10): " + string.Join(", ", infractores));
    }

    [Fact]
    public void LasCompuertasDeDolarizacion_NoDecidenPorElEntornoSoloEnProduccion()
    {
        // A10 (T2): la regla de la instalación vive en un solo lugar. Ningún servicio, controlador ni vista consulta el laboratorio por su cuenta.
        var infractores = ArchivosCs()
            .Where(a => a.Relativa.StartsWith("Services/") || a.Relativa.StartsWith("Controllers/") || a.Relativa.StartsWith("ViewComponents/"))
            .Where(a => !a.Relativa.StartsWith("Services/Moneda/"))
            .Where(a =>
            {
                var t = File.ReadAllText(a.Ruta);
                return t.Contains("EsLaboratorioFase4", StringComparison.Ordinal) || t.Contains("BasesLaboratorioDolares", StringComparison.Ordinal)
                       || t.Contains("ILaboratorioDolares", StringComparison.Ordinal);
            })
            .Select(a => a.Relativa).ToList();

        Assert.True(infractores.Count == 0,
            "Usan el laboratorio directamente en vez de ICriteriosDolares/CriteriosPendientesDolares: " + string.Join(", ", infractores));
    }

    [Fact]
    public void Etapa45_NoQuedaNingunLectorPendiente_PeroSinAutorizacionDeLaInstalacionLaCompuertaSigueCerrada()
    {
        // El contador real es el único que vale: ningún lector de deuda queda sin saber manejar dólares.
        Assert.Equal(0, LectoresDeDeudaEnDolares.Pendientes);
        Assert.DoesNotContain(LectoresDeDeudaEnDolares.Todos, l => l.Estado == EstadoLectorDeuda.PendienteUsd);

        // Aun sin lectores pendientes, con la habilitación y con cotización vigente, fuera del laboratorio no se OTORGA: el criterio C-12 sigue
        // pendiente y ningún permiso lo abre. Cobrar lo ya otorgado no depende de ese criterio.
        var c12 = CriteriosPendientesDolares.Motivo(CriterioPendienteDolares.ContratosYPagares, laboratorio: false);
        Assert.NotNull(c12);
        Assert.Equal(c12, CompuertaCreditosDolarizados.Evaluar(true, TheBuryProject.Models.Enums.EstadoCotizacionDolar.Vigente, 0,
            OperacionCreditoDolares.Otorgar, true, c12));
        Assert.Null(CompuertaCreditosDolarizados.Evaluar(true, TheBuryProject.Models.Enums.EstadoCotizacionDolar.Vigente, 0,
            OperacionCreditoDolares.Cobrar, true, c12));
        Assert.False(CompuertaCreditosDolarizados.EsLaboratorioFase4("Production", true,
            @"Server=(localdb)\MSSQLLocalDB;Database=" + TheBuryProject.Data.LaboratorioGuard.BaseFase4 + ";Trusted_Connection=True"));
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
