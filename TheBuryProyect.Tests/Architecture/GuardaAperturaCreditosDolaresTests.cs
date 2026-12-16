using System.Text.RegularExpressions;

namespace TheBuryProject.Tests.Architecture;

/// <summary>
/// E-04 / E-05: marcar C-12 como resuelto abre el otorgamiento de créditos en dólares fuera del laboratorio. Hasta la etapa 2 eso los habría
/// confirmado y facturado sin contrato ni pagaré, y permitido devolver la venta con la deuda en dólares intacta. La etapa 2 quitó esas excepciones
/// (contrato y pagaré en dólares con el motor documental; DevolucionCreditoVigenteTests para E-05): esta guarda impide que vuelvan.
/// </summary>
public class GuardaAperturaCreditosDolaresTests
{
    /// <summary>Excepciones que existieron y no deben volver.</summary>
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
        ("Controllers/VentaController.cs",
            new Regex(@"if\s*\(\s*!credito\.EnDolares\s*&&\s*!credito\.ContratoGenerado\s*\)"),
            "la lista de bloqueos de la confirmación no pide el contrato de un crédito en dólares"),
        ("Services/ContratoVentaCreditoService.cs",
            new Regex(@"if\s*\(\s*venta\.CreditoId\s+is\s+int\s+creditoIdVenta\s*&&.*?ModalidadCredito\.Dolares\)\)\s*\{\s*result\.Errores\.Add\(MotivoContratoDolares\)", RegexOptions.Singleline),
            "el contrato y el pagaré en dólares no se pueden emitir ni con C-12 abierto")
    ];

    private static IReadOnlyList<string> ExcepcionesVigentes() =>
        Excepciones.Where(e => e.Excepcion.IsMatch(File.ReadAllText(Path.Combine(RepoRoot(), e.Archivo))))
            .Select(e => $"{e.Archivo}: {e.Motivo}")
            .ToList();

    [Fact]
    public void CreditosEnDolares_NoVuelvenAConfirmarseNiFacturarseSinContrato()
    {
        var vigentes = ExcepcionesVigentes();

        Assert.True(vigentes.Count == 0,
            "Volvió una excepción incompatible con otorgar créditos en dólares:\n - " + string.Join("\n - ", vigentes) +
            "\nVer docs/dolarizacion/activacion-comercial-a10.md §3.");
    }

    /// <summary>Control: cada patrón reconoce la forma que tenía la excepción (si no, la guarda de arriba pasaría siempre).</summary>
    [Theory]
    [InlineData(0, "if (!esCreditoEnDolares)\n    await ValidarContratoCreditoPersonalGeneradoAsync(venta);")]
    [InlineData(1, "Task ValidarContratoCreditoPersonalGeneradoAsync(Venta venta) { if (x && c.Modalidad == ModalidadCredito.Dolares)) return;")]
    [InlineData(2, "if (!contratoGenerado && credito?.Modalidad == ModalidadCredito.Dolares)")]
    [InlineData(3, "if (!credito.EnDolares && !credito.ContratoGenerado)")]
    [InlineData(4, "if (venta.CreditoId is int creditoIdVenta && await q.AnyAsync(c => c.Modalidad == ModalidadCredito.Dolares))\n{\n result.Errores.Add(MotivoContratoDolares);")]
    public void Control_CadaPatronReconoceLaExcepcionQueExistio(int indice, string codigo)
        => Assert.Matches(Excepciones[indice].Excepcion, codigo);

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "TheBuryProyect.csproj")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("No se encontró la raíz del repositorio.");
    }
}
