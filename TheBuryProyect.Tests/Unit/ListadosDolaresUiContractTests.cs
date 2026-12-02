namespace TheBuryProject.Tests.Unit;

/// <summary>
/// Fase 4.4: contrato de las vistas de mora, listado de créditos, clientes y dashboard con créditos en dólares. Es solo presentación (el servidor calcula):
/// fija que pesos y dólares se muestran por separado, con su moneda explícita, y que el pago múltiple no ofrece cuotas en dólares.
/// </summary>
public class ListadosDolaresUiContractTests
{
    private static string Raiz()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "TheBuryProyect.csproj"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("No se encontró la raíz del repositorio.");
    }

    private static string Leer(params string[] partes) => File.ReadAllText(Path.Combine(new[] { Raiz() }.Concat(partes).ToArray()));

    [Fact]
    public void Mora_LasTresVistasMuestranLosDolaresAparte_ConSuMonedaExplicita()
    {
        var ficha = Leer("Views", "Mora", "FichaCliente.cshtml");
        var bandeja = Leer("Views", "Mora", "ClientesMora.cshtml");
        var tablero = Leer("Views", "Mora", "Index.cshtml");

        Assert.Contains("data-kpi=\"capital-vencido-usd\"", ficha);
        Assert.Contains("data-punitorio-dolares=\"no-calculable\"", ficha);       // no calculable ≠ cero
        Assert.Contains("US$ ", ficha);
        Assert.Contains("data-kpi=\"capital-vencido-usd\"", bandeja);
        Assert.Contains("data-monto-usd", bandeja);
        Assert.Contains("data-kpi=\"monto-vencido-usd\"", tablero);
    }

    [Fact]
    public void ListadoDeCreditos_SeparaLaMoraEnPesosDeLaMoraEnDolares_YNoOfreceElPagoMultipleParaDolares()
    {
        var index = Leer("Views", "Credito", "Index_tw.cshtml");
        var panel = Leer("Views", "Credito", "_PanelClientePartial.cshtml");

        Assert.Contains("Where(cu => !cu.EsEnDolares).Sum(cu => cu.SaldoPendiente)", index);
        Assert.Contains("SaldoPendienteUsd", index);
        Assert.Contains("data-mora-usd", index);
        Assert.Contains("&& !cuota.EsEnDolares;", panel);                           // la casilla de pago múltiple queda deshabilitada
        Assert.Contains("US$ ", panel);
    }

    [Fact]
    public void Clientes_MuestranElMontoAdeudadoEnDolaresAparte()
    {
        Assert.Contains("data-monto-adeudado-usd", Leer("Views", "Cliente", "Edit_tw.cshtml"));
        Assert.Contains("data-monto-adeudado-usd", Leer("Views", "Cliente", "Delete_tw.cshtml"));
    }

    [Fact]
    public void ElResultadoDeUnCobroReintentadoAvisaQueNoSeCobroDeNuevo()
    {
        var parcial = Leer("Views", "Credito", "_PagoCuotaDolaresResultado.cshtml");

        Assert.Contains("data-dolares-reintento", parcial);
        Assert.Contains("role=\"status\"", parcial);
    }
}
