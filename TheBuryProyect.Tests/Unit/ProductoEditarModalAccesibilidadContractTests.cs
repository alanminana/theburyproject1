using System.Text.RegularExpressions;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// Accesibilidad de las superficies tocadas en los tickets QA 27 y 29 (críticas A y B de Impeccable):
/// el modal "Editar producto" asocia cada etiqueta con su control, el modal de confirmación compartido
/// retiene y devuelve el foco, y el buscador de productos del proveedor se expone como combobox.
/// </summary>
public class ProductoEditarModalAccesibilidadContractTests
{
    // Desde el rediseño de Inventario (2026-12-27, A-8) el alta y la edición son un solo formulario
    // (_ProductoFormulario.cshtml) que se dibuja con el juego de ids de cada modo: las etiquetas apuntan a @ids.X, y
    // ProductoFormularioIdsContractTests fija que esos ids siguen siendo los de siempre.
    [Fact]
    public void ElFormularioDeProductoAsociaCadaEtiquetaConSuControl()
    {
        var vista = File.ReadAllText(Path.Combine(Raiz(), "Views", "Catalogo", "_ProductoFormulario.cshtml"));

        var conFor = Regex.Matches(vista, "<label for=\"@ids\\.[A-Za-z]+\"").Count;
        Assert.True(conFor >= 20, $"Se esperaban al menos 20 etiquetas asociadas con for=, hay {conFor}.");
        foreach (Match etiqueta in Regex.Matches(vista, "<label for=\"@ids\\.([A-Za-z]+)\""))
            Assert.Contains($"id=\"@ids.{etiqueta.Groups[1].Value}\"", vista);

        // «Activo» es una casilla con su etiqueta visible (antes, un interruptor sin nombre en el alta: P-27).
        Assert.Contains("<label for=\"@ids.Activo\" class=\"inv-opcion\">", vista);
        Assert.Contains("<input id=\"@ids.Activo\" name=\"Activo\" type=\"checkbox\" value=\"true\"", vista);
        // Las características nuevas se escriben en campos con etiqueta visible.
        Assert.Contains("<label for=\"@ids.CaracteristicaNombre\"", vista);
        Assert.Contains("<label for=\"@ids.CaracteristicaValor\"", vista);
    }

    private static string Raiz()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "TheBuryProyect.csproj"))) dir = dir.Parent;
        return dir?.FullName ?? throw new DirectoryNotFoundException("No se encontró la raíz del repositorio.");
    }

    [Fact]
    public void ElModalDeConfirmacionCompartidoRetieneYDevuelveElFoco()
    {
        var js = Leer("wwwroot", "js", "shared-ui.js");

        // <dialog> modal: el navegador retiene el foco y lo devuelve al cerrar (e2e-js/confirm-modal-dialog.spec.js).
        Assert.Contains("modal.showModal()", js);
        Assert.Contains("e.key === 'Tab'", js);      // Tab no llega a los modales que están debajo
        Assert.Contains("options.tone === 'primary'", js); // confirmaciones que no son de peligro
        Assert.Contains("options.confirmLabel", js);
    }

    [Fact]
    public void ElBuscadorDeProductosDelProveedorEsUnComboboxConTeclado()
    {
        var js = Leer("wwwroot", "js", "proveedor-product-picker.js");

        Assert.Contains("'role', 'combobox'", js);
        Assert.Contains("'role', 'listbox'", js);
        Assert.Contains("'role', 'option'", js);
        Assert.Contains("aria-activedescendant", js);
        Assert.Contains("e.key === 'ArrowDown'", js);
        Assert.Contains("e.key === 'Enter'", js);
    }

    [Fact]
    public void LosImportesVisiblesDeLaOrdenYDelDesgloseUsanFormatoArgentino()
    {
        var orden = Leer("wwwroot", "js", "ordencompra-form.js");
        var desglose = Leer("wwwroot", "js", "producto-precio-calculo.js");

        Assert.Contains("toLocaleString('es-AR'", orden);
        Assert.Contains("toLocaleString('es-AR'", desglose);
        // Lo que viaja al servidor sigue con punto decimal.
        Assert.Contains("function numForPost", orden);
        Assert.Contains("function setHidden", desglose);
    }

    private static string Leer(params string[] segmentos)
    {
        var ruta = Path.Combine(new[] { FindRepoRoot() }.Concat(segmentos).ToArray());
        return File.ReadAllText(ruta);
    }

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
