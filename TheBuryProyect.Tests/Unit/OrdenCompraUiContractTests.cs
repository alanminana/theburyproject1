using System.Reflection;
using TheBuryProject.Controllers;
using TheBuryProject.Filters;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// Contratos de la UI de Órdenes de compra (tickets QA 27 y 29, y el rediseño T9-L4/L5): el cambio de estado pide
/// confirmación y exige su permiso en el servidor, la acción siguiente sale de un solo cálculo (OrdenCompraAccionesUi),
/// y el formulario explica por qué el buscador no ofrece un producto en vez de quedar vacío.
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
    public void CambiarElEstadoDesdeElListadoPideConfirmacion()
    {
        var fila = Leer("Views", "OrdenCompra", "_OrdenCompraFila.cshtml");

        Assert.Contains("data-confirm-message", fila);
        // Avanzar no destruye nada: confirmación en tono primario, con título y rótulo propios; cancelar va en rojo.
        Assert.Contains("data-confirm-tone=\"primary\" data-confirm-title=\"@texto\" data-confirm-label=\"@texto\"", fila);
        Assert.Contains("data-confirm-tone=\"danger\" data-confirm-title=\"Cancelar la orden\" data-confirm-label=\"Sí, cancelar la orden\"", fila);
        Assert.Contains("OrdenCompraUiHelper.AvisoCambio(", fila);
    }

    [Fact]
    public void ElAvisoDelCambioDiceQueNoHayVueltaAtrasYCancelarSoloAQuienPuede()
    {
        var conCancelar = OrdenCompraUiHelper.AvisoCambio("OC-1", EstadoOrdenCompra.Enviada, puedeCancelar: true);
        var sinCancelar = OrdenCompraUiHelper.AvisoCambio("OC-1", EstadoOrdenCompra.Enviada, puedeCancelar: false);
        var cancelar = OrdenCompraUiHelper.AvisoCambio("OC-1", EstadoOrdenCompra.Cancelada, puedeCancelar: true);

        // H-01 (D5-A): el circuito solo avanza (OrdenCompraTransiciones); el aviso no promete volver a cambiar el estado.
        Assert.Contains("La orden OC-1 pasa a Enviada. Esto no se puede volver atrás", conCancelar);
        Assert.Contains("podés cancelarla", conCancelar);
        Assert.DoesNotContain("cancelarla", sinCancelar);
        Assert.DoesNotContain("podés cambiar el estado de nuevo", conCancelar);
        Assert.Contains("queda cancelada y no se puede volver atrás", cancelar);
        Assert.Contains("lo ya recibido queda en stock", cancelar);
    }

    // H-19: una sola cuenta de «qué sigue» para el listado, la ficha y el controlador.
    [Theory]
    [InlineData(EstadoOrdenCompra.Borrador, AccionOrdenCompra.MarcarEnviada)]
    [InlineData(EstadoOrdenCompra.Enviada, AccionOrdenCompra.MarcarConfirmada)]
    [InlineData(EstadoOrdenCompra.Confirmada, AccionOrdenCompra.Recibir)]
    [InlineData(EstadoOrdenCompra.EnTransito, AccionOrdenCompra.Recibir)]
    [InlineData(EstadoOrdenCompra.Recibida, AccionOrdenCompra.RegistrarFactura)]
    [InlineData(EstadoOrdenCompra.Cancelada, null)]
    public void LaAccionSiguienteSaleDelEstadoYLosPermisos(EstadoOrdenCompra estado, AccionOrdenCompra? esperada)
    {
        var acciones = OrdenCompraAccionesUi.Para(estado, Todos);

        Assert.Equal(esperada, acciones.Principal);
        // Recibida solo se alcanza registrando la recepción: ningún estado la ofrece como cambio directo.
        Assert.False(acciones.OfreceCambioA(EstadoOrdenCompra.Recibida));
        // D6: Cancelar mientras la orden siga abierta; Eliminar solo en Borrador.
        Assert.Equal(estado is not (EstadoOrdenCompra.Recibida or EstadoOrdenCompra.Cancelada), acciones.Ofrece(AccionOrdenCompra.Cancelar));
        Assert.Equal(estado == EstadoOrdenCompra.Borrador, acciones.Ofrece(AccionOrdenCompra.Eliminar));
        Assert.Equal(estado is EstadoOrdenCompra.Borrador or EstadoOrdenCompra.Enviada, acciones.Ofrece(AccionOrdenCompra.Editar));
    }

    [Fact]
    public void SinPermisosLaAccionSiguienteNoSeOfrece()
    {
        var sinRecepcion = OrdenCompraAccionesUi.Para(EstadoOrdenCompra.Confirmada, new PermisosOrdenCompraUi(true, false, false, false));
        var soloRecepcion = OrdenCompraAccionesUi.Para(EstadoOrdenCompra.Confirmada, new PermisosOrdenCompraUi(false, true, false, false));
        var soloVer = OrdenCompraAccionesUi.Para(EstadoOrdenCompra.Enviada, new PermisosOrdenCompraUi(false, false, false, false));
        var recibida = OrdenCompraAccionesUi.Para(EstadoOrdenCompra.Recibida, Todos);

        Assert.Equal(AccionOrdenCompra.MarcarEnTransito, sinRecepcion.Principal);
        Assert.False(sinRecepcion.Ofrece(AccionOrdenCompra.Cancelar));
        Assert.Equal(AccionOrdenCompra.Recibir, soloRecepcion.Principal);
        Assert.False(soloRecepcion.Ofrece(AccionOrdenCompra.MarcarEnTransito));
        Assert.Null(soloVer.Principal);
        Assert.False(soloVer.OfreceCambioA(EstadoOrdenCompra.Confirmada));
        // En el listado, registrar la factura va en «Más»: la acción con texto es la del circuito de la orden.
        Assert.Null(recibida.PrincipalEnListado);
        Assert.True(recibida.Ofrece(AccionOrdenCompra.RegistrarFactura));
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
        // H-06: sin el panel «Cambiar estado» con su selector; cada cambio es un botón con su nombre.
        Assert.DoesNotContain("select-estado", ficha);
        Assert.DoesNotContain("Cambiar estado", ficha);
        Assert.Equal("En tránsito", OrdenCompraUiHelper.EstadoNombre(EstadoOrdenCompra.EnTransito));
        // F7: la recepción dice que mueve stock y los diálogos llevan título propio.
        Assert.Contains("al stock de", js);
        Assert.Contains("title: 'Recibir mercadería'", js);
        Assert.Contains("title: 'Cancelar la orden'", js);
        Assert.Contains("Los estados solo avanzan", js);
        // F2: «Recibir todo lo que falta» y el número de unidades pendientes en cada campo.
        Assert.Contains("id=\"btn-recibir-todo\"", ficha);
        Assert.Contains("data-pendiente=\"@pendiente\"", ficha);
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
        // H-23: los importes con el formato de todo el sistema.
        Assert.Contains("TheBury.formatCurrency", js);
        Assert.DoesNotContain("function fmt(", js);
    }

    [Fact]
    public void ElAltaNaceEnBorradorOEnviadaSegunLaCasilla()
    {
        var vista = Leer("Views", "OrdenCompra", "Create_tw.cshtml");

        // D3: la casilla va antes del campo oculto con Borrador (sin marcarla, llega solo Borrador).
        var casilla = vista.IndexOf("name=\"Estado\" value=\"@EstadoOrdenCompra.Enviada\"", StringComparison.Ordinal);
        var oculto = vista.IndexOf("<input type=\"hidden\" name=\"Estado\" value=\"@EstadoOrdenCompra.Borrador\" />", StringComparison.Ordinal);
        Assert.True(casilla > 0 && oculto > casilla, "La casilla «Ya se la mandé al proveedor» debe ir antes del oculto con Borrador.");
        Assert.Contains("Ya se la mandé al proveedor", vista);
        Assert.DoesNotContain("asp-items=\"ViewBag.Estados\"", vista);
        Assert.Contains("Elegí un proveedor", vista);
    }

    [Fact]
    public void AgregarProductoSeBloqueaCuandoNingunProveedorLoTieneYElListadoMarcaEntregasVencidas()
    {
        var js = Leer("wwwroot", "js", "ordencompra-form.js");
        var fila = Leer("Views", "OrdenCompra", "_OrdenCompraFila.cshtml");

        Assert.Contains("sinProveedorParaProducto", js);
        Assert.Contains("aria-disabled", js);
        Assert.Contains("OrdenCompraUiHelper.EntregaVencida(", fila);
        Assert.Contains(">Entrega vencida</span>", fila);
    }

    [Fact]
    public void ElNombreAccesibleDeLasAccionesDelListadoContieneSuTextoVisible()
    {
        // WCAG 2.5.3 (axe label-content-name-mismatch): quien dicta por voz dice lo que ve.
        var fila = Leer("Views", "OrdenCompra", "_OrdenCompraFila.cshtml");

        Assert.Contains("aria-label=\"Recibir mercadería de la orden @Model.Numero\">Recibir mercadería</a>", fila);
        Assert.Contains("aria-label=\"@texto: orden @Model.Numero\">@texto</button>", fila);
        Assert.Contains("aria-label=\"Ver orden @Model.Numero\">Ver</a>", fila);
        Assert.Contains("@Model.TotalRecibido de @Model.TotalItems unidades recibidas", fila);
        Assert.DoesNotContain("recib.<", fila);
    }

    private static readonly PermisosOrdenCompraUi Todos = new(Actualizar: true, Recepcionar: true, Cancelar: true, RegistrarFactura: true);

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
