using System.Text.RegularExpressions;
using TheBuryProject.Data;
using Xunit;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// La proyección ARS/USD vive en SaveChanges. Una actualización masiva o SQL directo sobre columnas de precio la
/// saltearía y podría dejar pesos que no corresponden a la referencia en dólares.
/// </summary>
public class EscrituraDePreciosArquitecturaTests
{
    private static readonly string[] Carpetas = ["Controllers", "Services", "Helpers", "Data", "Extensions", "ViewComponents"];

    [Fact]
    public void NingunaActualizacionMasivaTocaColumnasDePrecio()
    {
        var columnas = ProyeccionPrecios.Pares.Values.SelectMany(p => p)
            .SelectMany(p => new[] { p.Pesos, p.Usd }).Distinct().ToList();
        // SetProperty(x => x.Columna, …) sobre las entidades de precio.
        var masiva = new Regex(
            @"\.(Productos|ProductosPrecios|ServiciosVentaPrecios)\b[^;]*?ExecuteUpdate(Async)?\s*\([^;]*?SetProperty\s*\(\s*\w+\s*=>\s*\w+\.("
            + string.Join('|', columnas) + @")\b", RegexOptions.Singleline);
        var sqlDirecto = new Regex(
            @"(UPDATE|INSERT\s+INTO|MERGE)\s+(\[?dbo\]?\.)?\[?(Productos|ProductosPrecios|ServiciosVentaPrecios)\]?\b",
            RegexOptions.IgnoreCase);

        var infracciones = Fuentes()
            .Where(f => masiva.IsMatch(f.Texto) || sqlDirecto.IsMatch(f.Texto))
            .Select(f => f.Ruta)
            .ToList();

        Assert.Empty(infracciones);
    }

    [Fact]
    public void SoloElMotorDeConversionSuspendeLaProyeccion()
    {
        var quienes = Fuentes()
            .Where(f => f.Texto.Contains("ProyeccionSuspendida = true"))
            .Select(f => Path.GetFileName(f.Ruta));

        // Las dos partes de la misma clase: conversión y recuperación.
        Assert.Equal(["ConversionMonetariaService.Recuperacion.cs", "ConversionMonetariaService.cs"],
            quienes.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void LaDeclaracionDeCotizacionPorCodigoNoSeUsaEnProduccion()
    {
        // En producción la declaración llega solo en la petición del usuario: ningún servicio puede autodeclararla.
        Assert.DoesNotContain(Fuentes(), f => Regex.IsMatch(f.Texto, @"\.IngresoEnPesosDeclarado\s*=[^=]"));
    }

    /// <summary>
    /// Quien mueve stock cambia la versión de fila del producto y congela su costo: tiene que tomar el bloqueo de precios
    /// como primera instrucción, para no intercalarse con una conversión. Una ruta nueva rompe esta prueba.
    /// </summary>
    [Fact]
    public void QuienMueveStock_AseguraLosPreciosDuranteTodaLaOperacion()
    {
        var mueve = new Regex(@"\.Registrar(Entradas|Salidas|Ajuste)Async\(|\.StockActual\s*(\+=|-=|=(?!=)\s*(nuevoStock|cantidad))");

        var sinAsegurar = Fuentes()
            .Where(f => f.Ruta.Contains($"{Path.DirectorySeparatorChar}Services{Path.DirectorySeparatorChar}")
                        && mueve.IsMatch(f.Texto) && !f.Texto.Contains("MonedaBloqueo.AsegurarPreciosAsync("))
            .Select(f => Path.GetFileName(f.Ruta));

        Assert.Empty(sinAsegurar);
    }

    private static IEnumerable<(string Ruta, string Texto)> Fuentes()
    {
        var raiz = new DirectoryInfo(AppContext.BaseDirectory);
        while (raiz != null && !File.Exists(Path.Combine(raiz.FullName, "TheBuryProyect.csproj")))
            raiz = raiz.Parent;
        Assert.NotNull(raiz);

        return Carpetas
            .Select(c => Path.Combine(raiz.FullName, c))
            .Where(Directory.Exists)
            .SelectMany(c => Directory.EnumerateFiles(c, "*.cs", SearchOption.AllDirectories))
            .Select(ruta => (ruta, File.ReadAllText(ruta)));
    }
}
