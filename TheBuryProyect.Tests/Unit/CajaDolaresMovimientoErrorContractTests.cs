namespace TheBuryProject.Tests.Unit;

/// <summary>
/// B7 R10: en «Movimiento en dólares billete» (CajaDolares/RegistrarMovimiento), cuando el servidor rechaza el movimiento
/// (p. ej. un egreso mayor que el saldo), el aviso quedaba arriba de todo y, a 390 px, «Registrar» 194 px debajo de la
/// primera pantalla; además nada tomaba el foco, así que no se anunciaba. Contrato: un solo aviso, dentro del formulario y
/// justo antes de las acciones, que toma el foco al cargar (mismo patrón que Moneda: role="alert" tabindex="-1" autofocus).
/// </summary>
public class CajaDolaresMovimientoErrorContractTests
{
    private const string Resumen = "asp-validation-summary=\"ModelOnly\"";

    [Fact]
    public void ErrorDelServidor_VaJuntoARegistrar_YTomaElFoco()
    {
        var vista = Leer("Views", "CajaDolares", "RegistrarMovimiento_tw.cshtml");

        var resumen = vista.IndexOf(Resumen, StringComparison.Ordinal);
        Assert.True(resumen >= 0, "falta el resumen de errores del servidor");
        Assert.Equal(resumen, vista.LastIndexOf(Resumen, StringComparison.Ordinal)); // un solo aviso

        var formulario = vista.IndexOf("<form asp-action=\"RegistrarMovimiento\"", StringComparison.Ordinal);
        var referencia = vista.IndexOf("asp-for=\"Referencia\" class=\"field\"", StringComparison.Ordinal);
        var registrar = vista.IndexOf(">Registrar</button>", StringComparison.Ordinal);
        var cierreFormulario = vista.IndexOf("</form>", StringComparison.Ordinal);
        Assert.True(formulario >= 0 && referencia > formulario && registrar > referencia && cierreFormulario > registrar);
        Assert.True(resumen > referencia && resumen < registrar, "el aviso tiene que quedar dentro del formulario, justo antes de las acciones");

        var etiqueta = vista[vista.LastIndexOf('<', resumen)..(vista.IndexOf('>', resumen) + 1)];
        Assert.Contains("role=\"alert\"", etiqueta);
        Assert.Contains("tabindex=\"-1\"", etiqueta);
        Assert.Contains("autofocus", etiqueta);
    }

    [Fact]
    public void ErrorDelServidor_SoloSeRenderizaConErroresGenerales()
    {
        var vista = Leer("Views", "CajaDolares", "RegistrarMovimiento_tw.cshtml");

        // autofocus en un aviso vacío movería el foco sin motivo al abrir el formulario.
        Assert.Contains("ViewData.ModelState.TryGetValue(string.Empty, out var errorGeneral) && errorGeneral.Errors.Count > 0", vista);
        var condicion = vista.IndexOf("@if (hayErrorGeneral)", StringComparison.Ordinal);
        Assert.True(condicion >= 0 && condicion < vista.IndexOf(Resumen, StringComparison.Ordinal));
    }

    private static string Leer(params string[] partes)
    {
        var current = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (current != null && !File.Exists(Path.Combine(current.FullName, "TheBuryProyect.csproj")))
            current = current.Parent;
        Assert.NotNull(current);
        return File.ReadAllText(Path.Combine(new[] { current!.FullName }.Concat(partes).ToArray()));
    }
}
