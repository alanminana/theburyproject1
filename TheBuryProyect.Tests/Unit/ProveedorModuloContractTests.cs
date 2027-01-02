using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using TheBuryProject.Controllers;
using TheBuryProject.Filters;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// Contratos del módulo Proveedor (Index, Details y drawers de alta/edición). Protegen defectos reales
/// encontrados en el cierre del módulo: acciones de escritura sin permiso propio, y edición que borraba
/// categorías, marcas o productos del proveedor porque el formulario no los enviaba.
/// </summary>
public class ProveedorModuloContractTests
{
    [Theory]
    [InlineData(nameof(ProveedorController.CreateAjax), "create")]
    [InlineData(nameof(ProveedorController.EditAjax), "update")]
    [InlineData(nameof(ProveedorController.GetEditData), "update")]
    [InlineData(nameof(ProveedorController.DeleteConfirmed), "delete")]
    [InlineData(nameof(ProveedorController.CambiarActividad), "update")]
    public void AccionesDeEscrituraExigenSuPermisoPropio(string accion, string permisoEsperado)
    {
        var metodo = typeof(ProveedorController).GetMethod(accion);
        Assert.NotNull(metodo);

        var permisos = metodo!.GetCustomAttributes<PermisoRequeridoAttribute>()
            .Where(a => a.Modulo == "proveedores")
            .Select(a => a.Accion)
            .ToList();

        Assert.Contains(permisoEsperado, permisos);
    }

    [Fact]
    public void ElPermisoDeClaseSigueSiendoView()
    {
        var permisosClase = typeof(ProveedorController).GetCustomAttributes<PermisoRequeridoAttribute>()
            .Select(a => (a.Modulo, a.Accion))
            .ToList();

        Assert.Contains(("proveedores", "view"), permisosClase);
    }

    [Fact]
    public void ElDrawerEnviaProductosCategoriasYMarcas()
    {
        // ProveedorService.UpdateAsync reemplaza TODAS las asociaciones con lo que llega: si el formulario no
        // envía alguna de las tres, se borra al guardar (antes pasaba con categorías y marcas en el Index).
        var campos = Leer("Views", "Proveedor", "_ProveedorFormFields.cshtml");

        Assert.Contains("data-form-name=\"ProductosSeleccionados\"", campos);
        Assert.Contains("name=\"CategoriasSeleccionadas\"", campos);
        Assert.Contains("name=\"MarcasSeleccionadas\"", campos);

        var editarJs = Leer("wwwroot", "js", "proveedor-editar-modal.js");
        Assert.Contains("checkGroup('CategoriasSeleccionadas'", editarJs);
        Assert.Contains("checkGroup('MarcasSeleccionadas'", editarJs);
        Assert.Contains("_picker.preload(", editarJs);
    }

    [Fact]
    public void IndexYDetailsUsanElMismoDrawerDeEdicion()
    {
        // Details tenía una copia propia del modal (sin el picker de productos): editar desde ahí dejaba al
        // proveedor sin productos. Un único markup evita que vuelvan a divergir.
        var index = Leer("Views", "Proveedor", "Index_tw.cshtml");
        var details = Leer("Views", "Proveedor", "Details_tw.cshtml");

        Assert.Contains("<partial name=\"_ProveedorModales\"", index);
        Assert.Contains("<partial name=\"_ProveedorModales\"", details);
        Assert.DoesNotContain("id=\"modal-editar-proveedor\"", details);
        Assert.DoesNotContain("id=\"modal-editar-proveedor\"", index);

        // Details inicializa el picker; sin él el drawer no puede precargar los productos.
        var modulo = Leer("wwwroot", "js", "proveedor-module.js");
        var initDetails = modulo[modulo.IndexOf("function initDetails", StringComparison.Ordinal)..];
        Assert.Contains("ProveedorProductPicker.init()", initDetails[..initDetails.IndexOf("window.TheBury.ProveedorModule", StringComparison.Ordinal)]);
    }

    [Fact]
    public void LasAccionesDeEscrituraDeLasVistasRespetanLosPermisos()
    {
        var index = Leer("Views", "Proveedor", "Index_tw.cshtml");
        // Las filas (con Editar y Eliminar en «Más») se dibujan en la parcial que también responde la búsqueda en vivo.
        var resultados = Leer("Views", "Proveedor", "_ProveedoresResultados.cshtml");
        var details = Leer("Views", "Proveedor", "Details_tw.cshtml");

        Assert.Contains("User.TienePermiso(\"proveedores\", \"create\")", index);
        foreach (var permiso in new[] { "update", "delete" })
        {
            Assert.Contains($"User.TienePermiso(\"proveedores\", \"{permiso}\")", resultados);
        }
        Assert.Contains("User.TienePermiso(\"proveedores\", \"update\")", details);

        Assert.True(index.IndexOf("@if (puedeCrear", StringComparison.Ordinal)
                    < index.IndexOf("data-proveedor-modal=\"create\"", StringComparison.Ordinal));
        Assert.True(resultados.IndexOf("@if (puedeEditar)", StringComparison.Ordinal)
                    < resultados.IndexOf("data-proveedor-modal=\"edit\"", StringComparison.Ordinal));
        // S-13: «Eliminar» exige el permiso y además que la baja lo acepte (lo calcula el listado); el formulario va dentro de esa condición.
        Assert.Contains("var eliminaFila = puedeEliminar && p.SePuedeEliminar;", resultados);
        Assert.True(resultados.IndexOf("@if (eliminaFila)", StringComparison.Ordinal) is var condicion && condicion >= 0
                    && condicion < resultados.IndexOf("data-proveedor-delete-form", StringComparison.Ordinal));
        // «Desactivar» y «Reactivar» de la fila, con el permiso de editar (el mismo de CambiarActividad) y la versión que se ve. Desde la
        // tanda 6 (S-15) «Desactivar» se ofrece también cuando se puede eliminar: el menú «Más» tiene las dos.
        Assert.Contains("var cambiaActividad = puedeEditar && p.RowVersion is { Length: > 0 };", resultados);
        Assert.Contains("var desactivaFila = cambiaActividad && p.Activo;", resultados);
        Assert.Contains("var reactivaFila = cambiaActividad && !p.Activo;", resultados);
        // El vacío ofrece el alta solo con el permiso.
        Assert.True(resultados.IndexOf("@if (User.TienePermiso(\"proveedores\", \"create\"))", StringComparison.Ordinal)
                    < resultados.IndexOf("data-proveedor-modal=\"create\"", StringComparison.Ordinal));
        // El botón Editar de la ficha vive en el encabezado común del proveedor, con el mismo permiso. En la ficha, solo «Agregar
        // productos» (S-01) abre el panel, en su sección, y también dentro de la condición del permiso.
        Assert.True(details.IndexOf("@if (puedeEditar)", StringComparison.Ordinal) is var editaFicha && editaFicha >= 0
                    && editaFicha < details.IndexOf("data-proveedor-modal=\"edit\"", StringComparison.Ordinal));
        Assert.Contains("data-proveedor-modal-seccion=\"productos\"", details);
        var contexto = Leer("Views", "Shared", "_ProveedorContexto.cshtml");
        Assert.Contains("Model.MostrarEditar && User.TienePermiso(\"proveedores\", \"update\")", contexto);
        Assert.True(contexto.IndexOf("@if (puedeEditar)", StringComparison.Ordinal)
                    < contexto.IndexOf("data-proveedor-modal=\"edit\"", StringComparison.Ordinal));
    }

    [Fact]
    public void LaBajaConfirmaDeclarativamenteYSinHandlerPropio()
    {
        var resultados = Leer("Views", "Proveedor", "_ProveedoresResultados.cshtml");
        var formulario = resultados.Split('\n').Single(linea => linea.Contains("data-proveedor-delete-form", StringComparison.Ordinal));

        Assert.Contains("data-confirm=\"", formulario);
        Assert.Contains("@p.RazonSocial", formulario);
        Assert.Contains("data-prevent-double-submit", formulario);
        // La confirmación nombra la consecuencia. Desde la tanda 2 «Eliminar» solo se ofrece si la baja lo acepta
        // (ProveedorService.MotivosParaNoEliminarAsync), así que ya no explica lo que lo impide: solo la consecuencia.
        Assert.Contains("data-confirm-title=\"Eliminar proveedor\"", formulario);
        Assert.Contains("deja de aparecer en la lista de proveedores.", formulario);
        Assert.DoesNotContain("No se puede si tiene", formulario);
        // Un handler propio volvería a preguntar o a enviar por fuera del confirmador global (csp-actions.js).
        Assert.DoesNotContain("data-proveedor-delete-form", Leer("wwwroot", "js", "proveedor-module.js"));
    }

    [Fact]
    public void DesactivarYReactivar_VanPorSuPostPropio_ConConfirmacionDeclarativa()
    {
        // S-01: EditAjax (UpdateAsync) borra y vuelve a crear los productos, marcas y categorías: el estado se cambia solo con
        // CambiarActividad, que es un POST con antiforgery.
        var metodo = typeof(ProveedorController).GetMethod(nameof(ProveedorController.CambiarActividad));
        Assert.NotNull(metodo);
        Assert.NotNull(metodo!.GetCustomAttribute<HttpPostAttribute>());
        Assert.NotNull(metodo.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());

        var contexto = Leer("Views", "Shared", "_ProveedorContexto.cshtml");
        Assert.Contains("asp-action=\"CambiarActividad\"", contexto);
        Assert.Contains("name=\"rowVersion\"", contexto);
        Assert.DoesNotContain("asp-action=\"EditAjax\"", contexto);
        // Desactivar confirma con el diálogo global (csp-actions.js), en tono «primary» porque se puede deshacer; sin handler propio.
        Assert.Contains("data-confirm-title=\"Desactivar el proveedor\"", contexto);
        Assert.Contains("data-confirm-tone=\"primary\"", contexto);
        Assert.DoesNotContain("proveedor-actividad", Leer("wwwroot", "js", "proveedor-module.js"));
    }

    [Fact]
    public void LosCamposDelFormularioTienenLabelAsociadoPorFor()
    {
        var campos = Leer("Views", "Proveedor", "_ProveedorFormFields.cshtml");

        foreach (var campo in new[] { "Cuit", "RazonSocial", "NombreFantasia", "Contacto", "Email", "Telefono", "Direccion", "Ciudad", "Provincia", "CodigoPostal", "Aclaraciones" })
        {
            Assert.Contains($"<label for=\"@(p)-{campo}\"", campos);
        }
    }

    [Fact]
    public void ProductosAsociadosMuestraMarcaYCategoriaYElPickerLasMarcaAlElegirUnProducto()
    {
        var servicio = Leer("Services", "ProveedorService.cs");
        var details = Leer("Views", "Proveedor", "Details_tw.cshtml");
        var modulo = Leer("wwwroot", "js", "proveedor-module.js");
        var controller = Leer("Controllers", "ProveedorController.cs");
        var picker = Leer("wwwroot", "js", "proveedor-product-picker.js");

        Assert.Contains("Marca  = pp.Producto.Marca", servicio);
        Assert.Contains("Categoria = pp.Producto.Categoria", servicio);
        // La categoría va debajo del nombre, junto al código (columnas: Producto, Marca, Stock y Costo).
        Assert.Contains(">Marca</th>", details);
        Assert.Contains("producto.marca", modulo);
        Assert.Contains("producto.categoria", modulo);
        // Los importes con el formateador común (H-23), no con uno propio.
        Assert.Contains("ui.formatCurrency(costo)", modulo);

        // El picker recibe los ids para tildar marca y categoría del producto elegido.
        Assert.Contains("marcaId = p.MarcaId", controller);
        Assert.Contains("categoriaId = p.CategoriaId", controller);
        Assert.Contains("marcarAsociacionesDelProducto(product)", picker);
        // Los tildes automáticos se anuncian y el contador respeta el singular.
        Assert.Contains("picker-auto-note", picker);
        Assert.Contains("producto seleccionado", picker);
        // El corte a 25 resultados es visible ("Mostrando 25 de N").
        Assert.Contains("MAX_RESULTADOS", picker);
        Assert.Contains("Escribí más para acotar la búsqueda", picker);

        // Cada fila ofrece "Editar": abre el modal canónico del Catálogo con el producto cargado.
        Assert.Contains("data-puede-editar-productos", details);
        Assert.Contains("editarProducto=", modulo);
        Assert.Contains("editarProducto", Leer("wwwroot", "js", "producto-editar-modal.js"));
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
