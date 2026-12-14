using System.Text.RegularExpressions;
using TheBuryProject.Services.Moneda;

namespace TheBuryProject.Tests.Architecture;

/// <summary>
/// E-04 / E-05: marcar C-12 como resuelto abre el otorgamiento de créditos en dólares fuera del laboratorio. Hoy eso los confirmaría y facturaría sin
/// contrato ni pagaré, y permitiría devolver la venta con la deuda en dólares intacta. Esta guarda no decide ningún criterio: solo impide que el
/// indicador cambie mientras el código conserve esas excepciones.
/// </summary>
public class GuardaAperturaCreditosDolaresTests
{
    /// <summary>Excepciones vigentes que tienen que desaparecer del código ANTES de resolver C-12.</summary>
    private static readonly (string Archivo, Regex Excepcion, string Motivo)[] Excepciones =
    [
        ("Services/VentaService.cs",
            new Regex(@"if\s*\(\s*!esCreditoEnDolares\s*\)\s*await\s+ValidarContratoCreditoPersonalGeneradoAsync", RegexOptions.Singleline),
            "confirmar una venta con crédito en dólares no exige el contrato"),
        ("Services/VentaService.cs",
            new Regex(@"task\s+ValidarContratoCreditoPersonalGeneradoAsync\(.*?ModalidadCredito\.Dolares\)\)\s*return;", RegexOptions.Singleline | RegexOptions.IgnoreCase),
            "facturar una venta con crédito en dólares no exige el contrato"),
        ("Controllers/VentaController.cs",
            new Regex(@"if\s*\(\s*!contratoGenerado\s*&&\s*credito\?\.Modalidad\s*==\s*ModalidadCredito\.Dolares\s*\)"),
            "la pantalla de confirmación deja pasar el crédito en dólares sin contrato"),
        ("Services/ContratoVentaCreditoService.cs",
            new Regex(@"result\.Errores\.Add\(MotivoContratoDolares\)"),
            "el contrato y el pagaré en dólares no se pueden emitir"),
        ("Services/DevolucionService.cs",
            new Regex(@"Task\s+ValidarCreditoNoVigenteAsync\((?:(?!ConCreditosEnDolares).)*?FirstOrDefaultAsync\(\)", RegexOptions.Singleline),
            "una venta con crédito en dólares vigente se puede devolver (la consulta no ve créditos en dólares)")
    ];

    private static IReadOnlyList<string> ExcepcionesVigentes() =>
        Excepciones.Where(e => e.Excepcion.IsMatch(File.ReadAllText(Path.Combine(RepoRoot(), e.Archivo))))
            .Select(e => $"{e.Archivo}: {e.Motivo}")
            .ToList();

    private static IReadOnlyList<string> Impedimentos(bool c12Resuelto, IReadOnlyList<string> vigentes) => c12Resuelto ? vigentes : [];

    [Fact]
    public void C12_NoSePuedeResolver_MientrasElCodigoPermitaCreditosEnDolaresSinContratoODevolucionesConDeudaViva()
    {
        var impedimentos = Impedimentos(
            CriteriosPendientesDolares.Registro[CriterioPendienteDolares.ContratosYPagares].Resuelto, ExcepcionesVigentes());

        Assert.True(impedimentos.Count == 0,
            "C-12 figura como resuelto, pero el código todavía conserva excepciones incompatibles con otorgar créditos en dólares:\n - " +
            string.Join("\n - ", impedimentos) +
            "\nVer docs/dolarizacion/activacion-comercial-a10.md §3.");
    }

    /// <summary>
    /// Control: la guarda reconoce hoy cada excepción. Si falla, o se reescribió ese código (actualizar el patrón) o la excepción se eliminó de verdad
    /// (quitarla de la lista, con la prueba del comportamiento nuevo).
    /// </summary>
    [Fact]
    public void Control_LaGuardaReconoceLasExcepcionesVigentes_YLasDenunciaSiElIndicadorCambiara()
    {
        var vigentes = ExcepcionesVigentes();

        Assert.Equal(Excepciones.Length, vigentes.Count);
        Assert.Equal(vigentes, Impedimentos(c12Resuelto: true, vigentes));
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "TheBuryProyect.csproj")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("No se encontró la raíz del repositorio.");
    }
}
