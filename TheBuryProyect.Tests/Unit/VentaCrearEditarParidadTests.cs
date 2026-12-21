namespace TheBuryProject.Tests.Unit;

/// <summary>
/// Micro-lote 7 — Paridad Crear/Editar Venta.
/// Garantiza que ambas pantallas comparten una única composición central
/// (parcial <c>_VentaWizardForm</c>), el mismo módulo JavaScript, el mismo orden
/// de pasos y el mismo contrato de resumen, para eliminar el riesgo de divergencia
/// futura entre Create_tw y Edit_tw. Las diferencias permitidas son solo las
/// inherentes al modo (seed de edición, id, breadcrumb, copy de botones).
/// </summary>
public class VentaCrearEditarParidadTests
{
    private const string Partial = "_VentaWizardForm.cshtml";

    // ── Composición compartida ──────────────────────────────────────────

    [Fact]
    public void AmbasVistas_RenderizanElMismoParcialCentral()
    {
        var create = ReadView("Create_tw.cshtml");
        var edit = ReadView("Edit_tw.cshtml");

        Assert.Contains("<partial name=\"_VentaWizardForm\" model=\"Model\" />", create);
        Assert.Contains("<partial name=\"_VentaWizardForm\" model=\"Model\" />", edit);
    }

    [Fact]
    public void VistasFinas_NoDuplicanElCuerpoDelWizard()
    {
        // El cuerpo del wizard (pasos, paneles, form) vive solo en el parcial.
        // Las vistas finas no deben contener markup del wizard duplicado.
        var create = ReadView("Create_tw.cshtml");
        var edit = ReadView("Edit_tw.cshtml");

        foreach (var body in new[] { create, edit })
        {
            Assert.DoesNotContain("id=\"step-panel-cliente\"", body);
            Assert.DoesNotContain("id=\"tbody-detalles\"", body);
            Assert.DoesNotContain("id=\"btn-confirmar\"", body);
            Assert.DoesNotContain("<form id=\"venta-form\"", body);
        }
    }

    [Fact]
    public void AmbasVistas_CarganElMismoModuloJsEnElMismoOrden()
    {
        var create = ReadView("Create_tw.cshtml");
        var edit = ReadView("Edit_tw.cshtml");

        // El wizard va ANTES que venta-create.js: parsea el seed
        // #venta-inicial-json a window.ventaInicial antes de que venta-create.js
        // hidrate la edición. Si se invierte, Editar no precarga (Micro-lote 7).
        var scripts = new[]
        {
            "~/js/horizontal-scroll-affordance.js",
            "~/js/venta-module.js",
            "~/js/venta-page-wizard.js",
            "~/js/venta-create.js"
        };

        Assert.Equal(ScriptOrden(create, scripts), scripts);
        Assert.Equal(ScriptOrden(edit, scripts), scripts);
    }

    [Fact]
    public void NingunaVista_CargaUnModuloJsExclusivoDeEdicion()
    {
        // No debe existir un venta-edit.js paralelo: el cálculo/render es compartido.
        var create = ReadView("Create_tw.cshtml");
        var edit = ReadView("Edit_tw.cshtml");

        foreach (var body in new[] { create, edit })
        {
            Assert.DoesNotContain("venta-edit.js", body);
            Assert.DoesNotContain("venta-edit-form.js", body);
            Assert.DoesNotContain("venta-modal-rework.js", body);
            Assert.DoesNotContain("venta-crear-modal.js", body);
        }

        Assert.Contains("~/js/venta-create.js", create);
        Assert.Contains("~/js/venta-create.js", edit);
    }

    // ── Cuatro pasos y sus bloques, en el mismo orden ───────────────────

    [Fact]
    public void ParcialCompartido_TieneLosBloquesDeCadaPasoEnOrden()
    {
        var partial = ReadPartial();

        // Paso → bloques que contiene. El crédito personal se resuelve dentro de «Forma de pago».
        var orden = new[]
        {
            "id=\"paso-productos\"", "id=\"step-panel-cliente\"", "id=\"step-panel-productos\"",
            "id=\"paso-pago\"", "id=\"step-panel-pago\"", "id=\"step-panel-credito\"", "id=\"panel-verificacion-crediticia\"",
            "id=\"paso-entrega\"", "id=\"step-panel-envio\"",
            "id=\"paso-revisar\"", "id=\"step-panel-revision\""
        };

        var anterior = -1;
        foreach (var marca in orden)
        {
            var posicion = partial.IndexOf(marca, StringComparison.Ordinal);
            Assert.True(posicion >= 0, $"Falta {marca} en el parcial compartido.");
            Assert.True(posicion > anterior, $"{marca} está fuera de orden.");
            anterior = posicion;
        }
    }

    // ── Contrato de resumen y campos críticos: fuente única ─────────────

    [Fact]
    public void ContratoDeResumen_ProvieneDelParcialCompartido()
    {
        var partial = ReadPartial();

        foreach (var hook in new[]
        {
            "data-side-cliente", "data-side-pago", "data-side-entrega",
            "data-side-subtotal", "data-side-descuento", "data-side-iva", "data-side-total",
            "data-rev-cliente", "data-rev-fecha", "data-rev-pago", "data-rev-items",
            "data-rev-subtotal", "data-rev-descuento", "data-rev-iva", "data-rev-total",
            "data-mobile-total"
        })
        {
            Assert.Contains(hook, partial);
        }
    }

    [Fact]
    public void FuentesDeResumen_HeroPresentesEnElParcial()
    {
        // Regresión Micro-lote 7: al extraer el cuerpo del wizard al parcial
        // compartido se perdieron los elementos fuente hero-* que Edit_tw tenía.
        // venta-create.js (actualizarResumenOperacion) ESCRIBE en estos ids y
        // venta-page-wizard.js (refreshSummary + MutationObserver) los LEE para
        // espejar cliente y forma de pago hacia data-rev-*/data-side-*. Sin ellos el
        // resumen queda clavado en «Falta elegirlo» en Crear y Editar por igual.
        var partial = ReadPartial();

        foreach (var id in new[]
        {
            "hero-cliente", "hero-tipo-pago", "total-final"
        })
        {
            Assert.Contains($"id=\"{id}\"", partial);
        }

        // El JS canónico (no modificado) sigue dependiendo de estos ids como fuente.
        var root = FindRepoRoot();
        var create = File.ReadAllText(Path.Combine(root, "wwwroot", "js", "venta-create.js"));
        Assert.Contains("'#hero-cliente'", create);
        Assert.Contains("'#hero-tipo-pago'", create);

        var wizard = File.ReadAllText(Path.Combine(root, "wwwroot", "js", "venta-page-wizard.js"));
        Assert.Contains("'hero-cliente'", wizard);
        Assert.Contains("'hero-tipo-pago'", wizard);
    }

    [Fact]
    public void CamposCriticos_MantienenLosMismosNombresEnElParcial()
    {
        var partial = ReadPartial();

        foreach (var id in new[]
        {
            "venta-form", "btn-confirmar", "input-buscar-cliente", "hdn-cliente-id",
            "input-buscar-producto", "hdn-producto-id", "txt-cantidad", "txt-descuento-item",
            "btn-agregar-producto", "tbody-detalles", "detalles-hidden-inputs",
            "select-tipo-pago", "total-subtotal", "total-descuento", "total-iva",
            "total-final", "hdn-subtotal", "hdn-descuento", "hdn-iva", "hdn-total",
            "panel-tarjeta", "panel-cheque", "step-panel-credito", "panel-planes-pago",
            "panel-verificacion-crediticia", "panel-documentacion-faltante", "modal-documentacion"
        })
        {
            Assert.Contains($"id=\"{id}\"", partial);
        }

        Assert.Contains("name=\"DatosTarjeta.ConfiguracionTarjetaId\"", partial);
        Assert.Contains("name=\"DatosCheque.NumeroCheque\"", partial);
        Assert.Contains("asp-for=\"AplicarExcepcionDocumental\"", partial);
        Assert.Contains("asp-for=\"MotivoExcepcionDocumentalCreate\"", partial);
    }

    [Fact]
    public void CalculoCliente_NoReapareceDuplicadoFueraDeVentaCreateJs()
    {
        // El preview de totales lo hace solo venta-create.js contra el endpoint
        // CalcularTotalesVenta. No debe haber un segundo módulo recalculando.
        var root = FindRepoRoot();
        var wizard = File.ReadAllText(Path.Combine(root, "wwwroot", "js", "venta-page-wizard.js"));

        Assert.DoesNotContain("CalcularTotalesVenta", wizard);
        Assert.DoesNotContain("recalcularTotales", wizard);

        var create = File.ReadAllText(Path.Combine(root, "wwwroot", "js", "venta-create.js"));
        Assert.Contains("/api/ventas/CalcularTotalesVenta", create);
    }

    // ── Diferencias permitidas: solo las inherentes al modo ─────────────

    [Fact]
    public void ModoCrear_UsaRootYCopyDeCreacion_SinSeedDeEdicion()
    {
        var create = ReadView("Create_tw.cshtml");

        Assert.Contains("id=\"venta-create-page\"", create);
        Assert.DoesNotContain("id=\"venta-edit-page\"", create);
        // El seed de edición no se renderiza en creación (lo controla el parcial por Model.Id).
        Assert.DoesNotContain("id=\"venta-inicial-json\"", create);
    }

    [Fact]
    public void ModoEditar_UsaRootDeEdicion_YActivaSeedDesdeElParcial()
    {
        var edit = ReadView("Edit_tw.cshtml");
        var partial = ReadPartial();

        Assert.Contains("id=\"venta-edit-page\"", edit);
        Assert.DoesNotContain("id=\"venta-create-page\"", edit);

        // El parcial contiene el seed y el hidden Id, activados por esEdicion.
        Assert.Contains("var esEdicion = Model.Id > 0", partial);
        Assert.Contains("id=\"venta-inicial-json\"", partial);
        Assert.Contains("data-seed-target=\"window.ventaInicial\"", partial);
        Assert.Contains("asp-for=\"Id\"", partial);
    }

    [Fact]
    public void ParcialCompartido_DiferenciaLosBotonesSoloPorModoYPermiso()
    {
        var partial = ReadPartial();

        // Completar una venta: si se puede cobrar se confirma (y además se puede guardar sin confirmar); si no, solo se guarda.
        Assert.Contains("var puedeCobrar = puedeConfirmarVentas && tieneTurnoDeCaja && !faltaAutorizar;", partial);
        Assert.Matches("@if \\(puedeCobrar\\)\\s*\\{\\s*<button type=\"submit\" id=\"btn-confirmar\" name=\"accionConfirmacion\" value=\"confirmar\"", partial);
        Assert.Matches("id=\"btn-guardar-sin-confirmar\" name=\"accionConfirmacion\" value=\"guardar\"[^>]*>Guardar sin confirmar</button>", partial);
        Assert.Matches("else if \\(esEdicion\\)\\s*\\{\\s*<button type=\"submit\" id=\"btn-confirmar\" name=\"accionConfirmacion\" value=\"guardar\"[^>]*>Guardar cambios</button>", partial);
        // Alta devuelta con errores.
        Assert.Matches("name=\"accionConfirmacion\" value=\"confirmar\"[^>]*>Guardar venta</button>", partial);
        // El estado Cotizacion se muestra «Por confirmar» (VentaEstadoUi) y «Cotizaciones» es otra pantalla: acá siempre es una venta.
        Assert.Contains("esEdicion ? \"Completar venta\" : \"Nueva venta\"", partial);
    }

    [Fact]
    public void FacturarAlConfirmar_VieneTildado_ElTipoSeEligeEnLaPagina_YSeRecuerdaLaEleccion()
    {
        var partial = ReadPartial();
        var js = File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "venta-page-wizard.js"));

        // Ticket 14: tildado por defecto. El tipo se elige al lado, sin otro diálogo; B sigue siendo el inicial.
        Assert.Matches(@"<input type=""checkbox"" id=""chk-facturar""[^>]*\schecked\s*/>", partial);
        Assert.Matches(@"<select id=""select-tipo-factura"" name=""tipoFactura""", partial);
        Assert.Contains("<option value=\"@TipoFactura.B\" selected>B</option>", partial);
        Assert.DoesNotContain("modal-confirmar-facturar", partial);

        // Crédito personal no factura al confirmar; al volver a otra forma de pago sigue lo que había elegido el operador.
        Assert.Contains("chkFacturar.checked = !credito && facturarPreferencia;", js);
        Assert.Contains("facturarPreferencia = chkFacturar.checked;", js);
        Assert.Contains("btnConfirmar.value = factura ? 'confirmar-facturar' : 'confirmar';", js);
    }

    // ── Helpers ─────────────────────────────────────────────────────────

    private static string[] ScriptOrden(string body, string[] known)
    {
        return known
            .Select(s => new { s, i = body.IndexOf(s, StringComparison.Ordinal) })
            .Where(x => x.i >= 0)
            .OrderBy(x => x.i)
            .Select(x => x.s)
            .ToArray();
    }

    private static string ReadView(string viewFile)
        => File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Venta", viewFile));

    private static string ReadPartial()
        => File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Venta", Partial));

    private static string FindRepoRoot()
    {
        var current = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (current != null)
        {
            if (File.Exists(Path.Combine(current.FullName, "TheBuryProyect.csproj")))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new DirectoryNotFoundException("No se encontro la raiz del repositorio.");
    }
}
