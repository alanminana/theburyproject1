using System.Text.RegularExpressions;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// Hito 7 K-UX: contratos de las correcciones de accesibilidad/operación de baja complejidad
/// (h1 de pantalla, labels asociados, teclado de los buscadores, error visible del modal de devolución).
/// </summary>
public class OperacionUiAccesibilidadContractTests
{
    [Theory]
    [InlineData("Cliente", "Index_tw.cshtml")]
    [InlineData("OrdenCompra", "Index_tw.cshtml")]
    [InlineData("Proveedor", "Index_tw.cshtml")]
    public void IndexView_TieneUnH1(string carpeta, string archivo)
    {
        var view = Leer("Views", carpeta, archivo);

        Assert.Single(Regex.Matches(view, "<h1\\b"));
    }

    [Fact]
    public void CajaRegistrarMovimiento_LabelsAsociadosAlControl()
    {
        var view = Leer("Views", "Caja", "RegistrarMovimiento_tw.cshtml");

        // El select tiene id propio (select-concepto): el label no puede apuntar a "Concepto".
        Assert.Contains("<label for=\"select-concepto\"", view);
        Assert.Contains("id=\"select-concepto\"", view);
        // El grupo de botones se nombra con aria-labelledby, no con un <label> sin control.
        Assert.Contains("aria-labelledby=\"tipo-toggle-label\"", view);
    }

    // El alta y la edición comparten _ProductoFormulario.cshtml (A-8, 2026-12-27): la etiqueta y el control usan el mismo
    // @ids.X, y ProductoFormularioIdsContractTests fija que en el alta son prod-create-Codigo y modal-precioCompra.
    [Fact]
    public void CatalogoCrearProducto_LabelsConFor()
    {
        var view = TheBuryProject.Tests.Infrastructure.CatalogoVista.Leer();

        Assert.Contains("<label for=\"@ids.Codigo\"", view);
        Assert.Contains("id=\"@ids.Codigo\"", view);
        Assert.Contains("<label for=\"@ids.CompraConIva\"", view);
    }

    [Fact]
    public void CotizadorBuscadores_EnterNoDisparaElSubmitDelWizard()
    {
        var cotizador = Leer("wwwroot", "js", "cotizacion-simulador.js");
        var wizard = Leer("wwwroot", "js", "venta-page-wizard.js");

        Assert.Contains("bindTecladoBuscador(els.productoBuscar, els.productosDropdown)", cotizador);
        Assert.Contains("bindTecladoBuscador(els.clienteBuscar, els.clientesDropdown)", cotizador);
        // Enter sobre un <input> del cotizador embebido se neutraliza en el handler del wizard.
        Assert.Contains("if (event.target instanceof HTMLInputElement) event.preventDefault();", wizard);
    }

    [Fact]
    public void VentaCreateBuscadores_TienenTeclado()
    {
        var js = Leer("wwwroot", "js", "venta-create.js");

        Assert.Contains("bindTecladoBuscador(inputBuscarCliente, dropdownClientes)", js);
        Assert.Contains("bindTecladoBuscador(inputBuscarProducto, dropdownProductos)", js);
    }

    [Fact]
    public void DevolucionModal_ErrorVisibleYControlesEtiquetados()
    {
        var js = Leer("wwwroot", "js", "venta-devolucion-modal.js");
        var view = Leer("Views", "Shared", "_VentaDevolucionModal.cshtml");

        Assert.Contains("errorBox.scrollIntoView", js);
        Assert.Contains("aria-label=\"Cantidad a devolver de", js);
        Assert.Contains("id=\"devolucion-modal-error\" role=\"alert\"", view);
    }

    [Theory]
    [InlineData("@ids.CompraSinIva")]
    [InlineData("@ids.IvaCompraImporte")]
    [InlineData("@ids.CostoReal")]
    [InlineData("@ids.PrecioFinal")]
    [InlineData("@ids.VentaSinIva")]
    [InlineData("@ids.IvaVenta")]
    [InlineData("@ids.CaracteristicaNombre")]
    [InlineData("@ids.CaracteristicaValor")]
    [InlineData("precio-valor")]
    // «Aumentar precios» (S-10): la categoría y la marca se eligen con etiqueta visible, ya no solo con aria-label. Los
    // filtros del diálogo «Movimientos y costos» (mov-fecha-*, mov-page-size) se fueron con el diálogo (S-02).
    [InlineData("precio-categoria-id")]
    [InlineData("precio-marca-id")]
    public void Catalogo_CamposCalculadosYFiltroDePrecios_TienenLabelConFor(string id)
    {
        var view = TheBuryProject.Tests.Infrastructure.CatalogoVista.Leer();

        Assert.Contains($"<label for=\"{id}\"", view);
    }

    [Fact]
    public void EntidadDialogo_LabelsApuntanAlIdGeneradoPorElPartial()
    {
        var view = Leer("Views", "Catalogo", "_EntidadDialogo.cshtml");

        Assert.Contains("<label for=\"@(p)-codigo\"", view);
        Assert.Contains("id=\"@(p)-codigo\"", view);
        Assert.Contains("<label for=\"@(p)-nombre\"", view);
        Assert.Contains("id=\"@(p)-nombre\"", view);
    }

    [Fact]
    public void ClienteDetails_InputDeArchivoOcultoTieneNombreAccesible()
    {
        var view = Leer("Views", "Cliente", "Details_tw.cshtml");

        Assert.Contains("<label class=\"label\" for=\"modalArchivoInput\">", view);
        Assert.Matches("id=\"modalArchivoInput\" aria-label=\"[^\"]+\"", view);
    }

    [Fact]
    public void DevolucionIndex_EstadoYMontoNuncaSeOcultan_ColumnasSecundariasPorBreakpoint()
    {
        var view = Leer("Views", "Devolucion", "Index.cshtml");
        var css = Leer("wwwroot", "css", "devolucion-module.css");

        Assert.Contains("devolucion-module.css", view);
        // Sin lugar para todas se ocultan fecha, resolución y venta (van debajo de otra); Estado y Total no pueden quedar fuera de vista.
        Assert.Contains(".devoluciones-tabla :is([data-col=\"fecha\"], [data-col=\"resolucion\"], [data-col=\"venta\"])", css);
        foreach (Match regla in Regex.Matches(css, @"([^{}]+)\{\s*display: none;\s*\}"))
            Assert.DoesNotMatch("data-col=\"(estado|total)\"", regla.Groups[1].Value);
    }

    [Fact]
    public void MoraFichaCliente_OpcionDeAlertaMuestraElMontoPrimero()
    {
        var view = Leer("Views", "Mora", "FichaCliente.cshtml");

        // Un <option> nativo se trunca a la derecha en mobile: el monto va primero para que siempre se lea.
        Assert.DoesNotContain("@NombreTipo(a.Tipo) · @a.FechaAlerta.ToString(\"dd/MM/yyyy\") · @a.MontoVencido", view);
        Assert.Equal(2, Regex.Matches(view, @"<option value=""@a\.Id"">@a\.MontoVencido\.ToString\(""C2""\) · @NombreTipo").Count);
    }

    [Fact]
    public void VentaDetails_LosProductosPasanATarjetas_YLasTablasDeIvaSeRecorrenConTeclado()
    {
        var view = Leer("Views", "Venta", "Details_tw.cshtml");

        Assert.Contains("<table data-erp-cards data-moneda-fija class=\"erp-tabla venta-detalle__productos\">", view);
        Assert.Equal(2, System.Text.RegularExpressions.Regex.Count(view,
            "class=\"venta-detalle__tabla overflow-x-auto\" tabindex=\"0\" role=\"region\" aria-label="));
    }

    [Fact]
    public void DevolucionPanel_EsUnDialogoNativo_ConImporteYBotonesSiempreALaVista()
    {
        var view = Leer("Views", "Shared", "_VentaDevolucionModal.cshtml");
        var css = Leer("wwwroot", "css", "devolucion-module.css");

        Assert.Contains("<dialog id=\"modal-devolucion-venta\" class=\"erp-dialogo erp-legible devolucion-panel\"", view);
        Assert.Contains("<footer class=\"devolucion-panel__pie\">", view);
        Assert.Contains(".devolucion-panel__pie", css);
        Assert.Matches(@"\.devolucion-panel__contenido\s*\{[^}]*overflow-y: auto", css);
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
