namespace TheBuryProject.Tests.Unit;

/// <summary>
/// Contratos de los paneles «Nuevo proveedor» y «Editar proveedor» (tanda 6 de Proveedores: PRV-08 a PRV-12 y P-14). El
/// comportamiento lo prueba e2e-js/proveedor-panel.spec.js con los parciales reales; acá queda lo que no se ve en el navegador:
/// que los paneles sean <dialog> nativos sin la semántica armada a mano, que la casilla «Proveedor activo» no falte donde el
/// formulario la necesita y que los paneles de Cliente sigan con su capa propia.
/// </summary>
public class ProveedorPanelContractTests
{
    [Fact]
    public void LosPanelesSonDialogNativosSinRoleNiAriaModal()
    {
        var modales = Leer("Views", "Proveedor", "_ProveedorModales.cshtml");

        foreach (var id in new[] { "modal-crear-proveedor", "modal-editar-proveedor" })
        {
            var inicio = modales.IndexOf($"<dialog id=\"{id}\"", StringComparison.Ordinal);
            Assert.True(inicio >= 0, $"El panel {id} tiene que ser un <dialog>.");
            var etiqueta = modales[inicio..modales.IndexOf('>', inicio)];
            // El diálogo canónico (erp-legible.css §9) y el lateral propio (proveedor-panel.css).
            Assert.Contains("class=\"erp-dialogo erp-legible prov-drawer\"", etiqueta);
            Assert.Contains($"aria-labelledby=\"{id}-title\"", etiqueta);
        }

        // showModal() ya da la semántica modal, el foco contenido y el fondo inerte: no se arman a mano.
        Assert.DoesNotContain("role=\"dialog\"", modales);
        Assert.DoesNotContain("aria-modal", modales);
        Assert.Contains("id=\"edit-loading-overlay\"", modales);
        Assert.Contains("data-ayuda-ancla=\"proveedores-guardar-nuevo\"", modales);
        Assert.Contains("data-ayuda-ancla=\"proveedores-guardar-editar\"", modales);
    }

    [Fact]
    public void ElContactoQuedaALaVistaYCadaSeccionTieneSuClave()
    {
        var campos = Leer("Views", "Proveedor", "_ProveedorFormFields.cshtml");
        var primerPlegable = campos.IndexOf("<details", StringComparison.Ordinal);
        Assert.True(primerPlegable > 0);

        // P-14: persona, teléfono y correo junto a la razón social y el CUIT, fuera de los plegables.
        foreach (var campo in new[] { "RazonSocial", "Cuit", "Contacto", "Telefono", "Email" })
        {
            var posicion = campos.IndexOf($"name=\"{campo}\"", StringComparison.Ordinal);
            Assert.True(posicion > 0 && posicion < primerPlegable, $"{campo} tiene que estar a la vista, antes de los plegables.");
        }

        // Las claves de data-proveedor-modal-seccion (proveedor-module.js, abrirSeccion).
        Assert.Contains("data-prov-seccion=\"contacto\"", campos);
        Assert.Contains("<details data-prov-plegable=\"direccion\" data-prov-seccion=\"direccion\">", campos);
        Assert.Contains("<details data-prov-plegable=\"compra\" data-prov-seccion=\"productos\">", campos);
        var modulo = Leer("wwwroot", "js", "proveedor-module.js");
        Assert.Contains("getAttribute('data-proveedor-modal-seccion')", modulo);
        Assert.Contains("abrirSeccion,", modulo);

        // Las anclas de los recorridos de ayuda siguen en el formulario.
        foreach (var ancla in new[] { "proveedores-datos", "proveedores-mas-datos", "proveedores-activo" })
            Assert.Contains($"data-ayuda-ancla=\"{ancla}\"", campos);
    }

    [Fact]
    public void ElAltaMandaActivoSinLaCasillaYEditarLaConserva()
    {
        // createProveedorModal completa Activo=false si el formulario no lo manda: el alta sin casilla tiene que mandar true, y
        // Editar conserva la casilla (EditAjax guarda Activo con SetValues).
        var campos = Leer("Views", "Proveedor", "_ProveedorFormFields.cshtml");
        Assert.Contains("@if (Model.MostrarActivo)", campos);
        Assert.Contains("<input type=\"checkbox\" name=\"Activo\"", campos);
        Assert.Contains("<input type=\"hidden\" name=\"Activo\" id=\"@(p)-Activo\" value=\"true\" />", campos);

        var modales = Leer("Views", "Proveedor", "_ProveedorModales.cshtml");
        var crear = modales.Split('\n').Single(linea => linea.Contains("var camposCrear", StringComparison.Ordinal));
        var editar = modales.Split('\n').Single(linea => linea.Contains("var camposEditar", StringComparison.Ordinal));
        Assert.Contains("MostrarActivo = false", crear);
        Assert.DoesNotContain("MostrarActivo", editar);
        Assert.True(new TheBuryProject.ViewModels.ProveedorFormFieldsViewModel().MostrarActivo);

        Assert.Contains("if (!params.has('Activo')) params.append('Activo', 'false');", Leer("wwwroot", "js", "modal-form-base.js"));
    }

    [Fact]
    public void LaBaseAbreElDialogConShowModalYLosPanelesDeClienteSiguenConSuCapa()
    {
        var js = Leer("wwwroot", "js", "modal-form-base.js");

        Assert.Contains("modal() instanceof HTMLDialogElement", js);
        Assert.Contains("modal().showModal()", js);
        Assert.Contains("document.addEventListener('cancel'", js);
        // El camino de los div (Cliente) no cambia: la clase hidden, el scroll de <body> y capaModal.
        Assert.Contains("modal().classList.remove('hidden');", js);
        Assert.Contains("document.body.style.overflow = 'hidden';", js);
        Assert.Contains("capaModal(modal(), { excluir: config.excluir })", js);
        // PRV-12: verbos claros en la confirmación compartida.
        Assert.Contains("confirmLabel: 'Descartar los cambios'", js);
        Assert.Contains("cancelLabel: 'Seguir editando'", js);
    }

    [Fact]
    public void LaListaDelBuscadorDeProductosQuedaDentroDelPanel()
    {
        // PRV-11: mudada a <body> quedaba detrás del <dialog> modal e inerte.
        var picker = Leer("wwwroot", "js", "proveedor-product-picker.js");

        Assert.DoesNotContain("document.body.appendChild(dropdownEl)", picker);
        Assert.Contains("dropdownEl.setAttribute('popover', 'manual')", picker);
        Assert.Contains("dropdownEl.classList.add('erp-sugerencias')", picker);
        Assert.Contains("nombres()", picker);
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
