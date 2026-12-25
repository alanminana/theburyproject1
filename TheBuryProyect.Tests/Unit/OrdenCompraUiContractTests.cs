using System.Reflection;
using TheBuryProject.Controllers;
using TheBuryProject.Filters;
using TheBuryProject.Helpers;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// Contratos de la UI de Órdenes de compra (tickets QA 27 y 29): el avance de estado desde el listado
/// pide confirmación y exige su permiso en el servidor, y el formulario explica por qué el buscador
/// no ofrece un producto en vez de quedar vacío.
/// </summary>
public class OrdenCompraUiContractTests
{
    [Theory]
    [InlineData(nameof(OrdenCompraController.CambiarEstado), "update")]
    [InlineData(nameof(OrdenCompraController.Create), "create")]
    public void LasAccionesQueEscribenExigenSuPermisoEnElServidor(string accion, string permisoEsperado)
    {
        var metodos = typeof(OrdenCompraController).GetMethods().Where(m => m.Name == accion);

        var permisos = metodos
            .SelectMany(m => m.GetCustomAttributes<PermisoRequeridoAttribute>())
            .Where(a => a.Modulo == "ordenescompra")
            .Select(a => a.Accion)
            .ToList();

        Assert.Contains(permisoEsperado, permisos);
    }

    [Fact]
    public void AvanzarElEnvioDesdeElListadoPideConfirmacion()
    {
        var vista = Leer("Views", "OrdenCompra", "Index_tw.cshtml");

        Assert.Contains("data-confirm-message", vista);
        // No destruye nada: confirmación en tono primario, con título y rótulo propios y el cambio de estado dicho.
        Assert.Contains("data-confirm-tone=\"primary\"", vista);
        Assert.Contains("data-confirm-title", vista);
        Assert.Contains("data-confirm-label", vista);
        Assert.Contains("pasa de @OrdenCompraUiHelper.EstadoNombre(o.Estado) a @OrdenCompraUiHelper.EstadoNombre(sig)", vista);
        // H-01 (D5-A): el circuito solo avanza (OrdenCompraTransiciones); el aviso no promete volver a cambiar el estado.
        Assert.Contains("Los estados solo avanzan: después no se puede volver al anterior.", vista);
        Assert.DoesNotContain("podés cambiar el estado de nuevo", vista);
        // Cancelar es la salida real, y solo se ofrece a quien tiene el permiso de cancelar.
        Assert.Contains("permCancelarOC ? \"Si te equivocaste, podés cancelarla desde el detalle de la orden.\"", vista);
    }

    [Fact]
    public void LaFichaYElListadoDicenLoQueElSistemaHace()
    {
        var ficha = Leer("Views", "OrdenCompra", "Details_tw.cshtml");
        var js = Leer("wwwroot", "js", "ordencompra-details.js");

        // F5: no hay notificación al proveedor en el circuito de compras.
        Assert.DoesNotContain("notifica al proveedor", ficha);
        // H-20: tilde, miga con nombre accesible, mayúscula inicial y plurales sin «(s)».
        Assert.Contains("aria-label=\"Ruta de navegación\"", ficha);
        Assert.Contains(">Órdenes de compra</a>", ficha);
        Assert.DoesNotContain("Ordenes de Compra", ficha);
        Assert.DoesNotContain("Actualizar Estado", ficha);
        foreach (var texto in new[] { "unidad(es)", "producto(s)", "pendiente(s)", "cancelado(s)", "solicitada(s)" })
        {
            Assert.DoesNotContain(texto, ficha);
            Assert.DoesNotContain(texto, js);
        }
        Assert.Equal("En tránsito", OrdenCompraUiHelper.EstadoNombre(TheBuryProject.Models.Enums.EstadoOrdenCompra.EnTransito));
        // F7: la recepción dice que mueve stock y los diálogos llevan título propio.
        Assert.Contains("al stock de", js);
        Assert.Contains("title: 'Recibir mercadería'", js);
        Assert.Contains("title: 'Cancelar la orden'", js);
        Assert.Contains("Los estados solo avanzan", js);
    }

    [Fact]
    public void ElFormularioExplicaLosBloqueosEntreProveedorYProducto()
    {
        var js = Leer("wwwroot", "js", "ordencompra-form.js");

        // Aviso fijo cuando ningún proveedor tiene el producto, y detalle de los no asociados en el buscador.
        Assert.Contains("sticky: true", js);
        Assert.Contains("Asociarlos desde el proveedor", js);
        Assert.Contains("noAsociados", js);
        // El aviso fijo ofrece un enlace para resolver el bloqueo y elegir el producto lleva a Cantidad.
        Assert.Contains("hrefLabel: 'Ir a Proveedores'", js);
        Assert.Contains("inpCantidad.focus()", js);
    }

    [Fact]
    public void AgregarProductoSeBloqueaCuandoNingunProveedorLoTieneYElListadoMarcaEntregasVencidas()
    {
        var js = Leer("wwwroot", "js", "ordencompra-form.js");
        var vista = Leer("Views", "OrdenCompra", "Index_tw.cshtml");

        Assert.Contains("sinProveedorParaProducto", js);
        Assert.Contains("aria-disabled", js);
        Assert.Contains("entregaVencida", vista);
        Assert.Contains("Vencida", vista);
    }

    [Fact]
    public void ElNombreAccesibleDeLasAccionesDelListadoContieneSuTextoVisible()
    {
        // WCAG 2.5.3 (axe label-content-name-mismatch): quien dicta por voz dice lo que ve. Se vio en el navegador:
        // «0 de 7 recib.» frente a «… recibidos», y «Recibir» (la etiqueta visible a 390 px) frente a «Recepcionar mercadería».
        var vista = Leer("Views", "OrdenCompra", "Index_tw.cshtml");

        Assert.Contains("<span>@o.TotalRecibido de @o.TotalItems recibidos</span>", vista);
        Assert.Contains("aria-label=\"Ver productos solicitados: @o.TotalRecibido de @o.TotalItems recibidos\"", vista);
        Assert.DoesNotContain("recib.<", vista);
        Assert.Contains("aria-label=\"Recibir mercadería\"", vista);
        Assert.Contains("<span class=\"row-action__label\">Recibir</span>", vista);
        Assert.DoesNotContain("aria-label=\"Recepcionar mercadería\"", vista);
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
