namespace TheBuryProject.Tests.Unit;

/// <summary>
/// Configuración › Envíos y armados: la tabla se anuncia con su leyenda, y «Envíos» y «Armados» encabezan su grupo de filas
/// (no una columna), para que un lector de pantalla diga a qué grupo pertenece cada servicio.
/// </summary>
public class ServiciosVentaUiContractTests
{
    private static string Vista()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "TheBuryProyect.csproj"))) dir = dir.Parent;
        return File.ReadAllText(Path.Combine(dir!.FullName, "Views", "ServiciosVenta", "Index_tw.cshtml"));
    }

    [Fact]
    public void Tabla_TieneLeyendaYEncabezadosDeGrupoDeFilas()
    {
        var vista = Vista();
        Assert.Contains("<caption class=\"sr-only\">", vista);
        Assert.Equal(2, vista.Split("scope=\"rowgroup\"").Length - 1);
        Assert.DoesNotContain("scope=\"colgroup\"", vista);
    }
}
