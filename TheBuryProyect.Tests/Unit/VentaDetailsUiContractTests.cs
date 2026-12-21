using TheBuryProject.Models.Enums;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Unit;

public sealed class VentaDetailsUiContractTests
{
    [Fact]
    public void DetailsView_MantieneAccionPrepararVentaParaCreditoPersonal()
    {
        var view = File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Venta", "Details_tw.cshtml"));

        Assert.Contains("case AccionVenta.PrepararVenta:", view);
        Assert.Contains("asp-action=\"PrepararVenta\"", view);
        Assert.Contains("Preparar venta", view);
    }

    [Fact]
    public void DetailsView_NoDuplicaConfirmarVentaDelWizardDeEdicion()
    {
        // Reapertura (reporte directo del usuario): "Confirmar Venta" (+ "Facturar al
        // confirmar") quedaba ofrecido en 2 pantallas para la misma venta — este mismo
        // botón/modal ya vive en el paso Revisión de Venta/Edit. Details conserva
        // "Editar Venta" como única vía hacia esa acción; no debe volver a declarar su
        // propio form-confirmar/modal-confirmar-facturar.
        var view = File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Venta", "Details_tw.cshtml"));

        Assert.DoesNotContain("id=\"form-confirmar\"", view);
        Assert.DoesNotContain("asp-action=\"ConfirmarYFacturar\"", view);
        Assert.DoesNotContain("chk-facturar-details", view);
    }

    [Fact]
    public void VentaViewModel_CotizacionSinCreditoConfirmaDirectoSinPreparar()
    {
        var venta = new VentaViewModel { Estado = EstadoVenta.Cotizacion, TipoPago = TipoPago.Efectivo };

        Assert.False(venta.PuedePrepararVenta);
        Assert.True(venta.PuedeConfirmar);
        Assert.True(venta.PuedeConfirmarYFacturar);
        Assert.False(venta.PuedeFacturar);
    }

    [Fact]
    public void VentaViewModel_CotizacionCreditoPersonalConservaPrepararVenta()
    {
        var venta = new VentaViewModel { Estado = EstadoVenta.Cotizacion, TipoPago = TipoPago.CreditoPersonal };

        Assert.True(venta.PuedePrepararVenta);
        Assert.False(venta.PuedeConfirmar);
        Assert.False(venta.PuedeConfirmarYFacturar);
    }

    [Fact]
    public void VentaViewModel_PresupuestoPuedeConfirmarPeroNoPreparar()
    {
        var venta = new VentaViewModel { Estado = EstadoVenta.Presupuesto, TipoPago = TipoPago.Efectivo };

        Assert.False(venta.PuedePrepararVenta);
        Assert.True(venta.PuedeConfirmar);
        Assert.True(venta.PuedeConfirmarYFacturar);
        Assert.False(venta.PuedeFacturar);
    }

    [Fact]
    public void DetailsView_ModalAnularFactura_MarcaElTextareaMotivoComoFocoInicial()
    {
        // VENTA-DETAILS-01B (H3): el usuario aterriza en el motivo al abrir el diálogo, no en un botón. En un <dialog> nativo lo
        // resuelve autofocus.
        var view = File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Venta", "Details_tw.cshtml"));

        Assert.Matches("<textarea id=\"anular-factura-motivo\"[^>]*\\sautofocus\\s", view);
    }

    [Fact]
    public void DetailsView_ModalAnularFactura_NoDuplicaElFocoConUnAfterOpenLocal()
    {
        // Un foco puesto por script compite con el del diálogo — ese era el bug original de H3.
        var script = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "details-venta.js"));

        Assert.DoesNotContain(".focus(", script);
    }

    [Fact]
    public void DetailsView_SinAccionesDisponibles_NoDibujaUnMenuVacio()
    {
        // VENTA-DETAILS-01C (H6): sin acciones para el estado actual no queda un «Más acciones» vacío; se ofrece imprimir.
        var view = File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Venta", "Details_tw.cshtml"));

        Assert.Contains("@if (secundarias.Count + destructivas.Count > 0)", view);
        Assert.Equal(2, System.Text.RegularExpressions.Regex.Count(view, "data-action=\"print\""));
    }

    [Fact]
    public void DetailsView_AccionesDestructivas_DividerSoloApareceSiHayAlgunaAccionDestructiva()
    {
        // El grupo de Cancelar/Anular factura no debe dejar un separador suelto cuando ninguna de las dos está disponible.
        var view = File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Venta", "Details_tw.cshtml"));

        Assert.Matches(@"@if \(destructivas\.Count > 0\)\s*\{\s*<hr />", view);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(view, "<hr"));
    }

    [Fact]
    public void DetailsView_LasAccionesSalenDeUnaSolaDefinicion()
    {
        // Qué se ofrece lo decide VentaAccionesUi (la misma del listado, con VentaAccionesUiTests): la vista no vuelve a combinar
        // permisos y estados por su cuenta.
        var view = File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Venta", "Details_tw.cshtml"));

        Assert.Contains("var acciones = VentaAccionesUi.EnDetalle(Model, permisos,", view);
        Assert.DoesNotContain("Model.PuedeConfigurarCredito", view);
        Assert.DoesNotContain("Model.PuedeCancelar", view);
        Assert.DoesNotContain("Model.PuedeCambiarEstadoEnvio", view);
        Assert.DoesNotContain("TienePermiso(\"ventas\", \"cancel\")", view);
    }

    [Fact]
    public void DetailsView_BotonContrato_UsaCopyCortoSinBarraDeImprimir()
    {
        // VENTA-DETAILS-01C (H4): "Ver / imprimir contrato" se partía en 3 líneas
        // en el sidebar de Acciones a ~1024px. El botón solo navega a la vista del
        // contrato (ContratoVentaCredito/Ver sirve el PDF inline); la impresión la
        // hace el usuario desde ahí, no el botón — el copy corto es más preciso y
        // elimina el wrap de raíz sin tocar el sistema de botones.
        var view = File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Venta", "Details_tw.cshtml"));

        Assert.Contains("Ver contrato", view);
        Assert.DoesNotContain("Ver / imprimir contrato", view);
    }

    [Fact]
    public void DetailsCss_PorDebajoDe1200_LosDatosVanDebajoParaDarleElAnchoCompletoALaTabla()
    {
        // H9-M2: con la columna de datos al costado, en una ventana angosta la tabla de productos quedaba con los encabezados
        // recortados. Las dos columnas son solo para 1200px o más.
        var css = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "css", "venta-detalle.css"));

        Assert.Matches(
            @"@media \(width >= 1200px\) \{\s*\.venta-detalle__cuerpo \{\s*grid-template-columns: minmax\(0, 1\.9fr\) minmax\(20rem, 1fr\);",
            css);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(css, @"\.venta-detalle__cuerpo \{\s*grid-template-columns"));
    }

    private static string FindRepoRoot()
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "TheBuryProyect.slnx")))
        {
            dir = Directory.GetParent(dir)?.FullName;
        }

        return dir ?? throw new InvalidOperationException("No se encontro raiz del repo.");
    }
}
