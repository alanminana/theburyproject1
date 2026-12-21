namespace TheBuryProject.Tests.Unit;

/// <summary>
/// Fase 4.4: contrato de las vistas de mora, listado de créditos, clientes y dashboard con créditos en dólares. Es solo presentación (el servidor calcula):
/// fija que pesos y dólares se muestran por separado, con su moneda explícita, y que el pago múltiple no ofrece cuotas en dólares.
/// </summary>
public class ListadosDolaresUiContractTests
{
    private static string Raiz()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "TheBuryProyect.csproj"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("No se encontró la raíz del repositorio.");
    }

    private static string Leer(params string[] partes) => File.ReadAllText(Path.Combine(new[] { Raiz() }.Concat(partes).ToArray()));

    [Fact]
    public void Mora_LasTresVistasMuestranLosDolaresAparte_ConSuMonedaExplicita()
    {
        var ficha = Leer("Views", "Mora", "FichaCliente.cshtml");
        var bandeja = Leer("Views", "Mora", "ClientesMora.cshtml");
        var tablero = Leer("Views", "Mora", "Index.cshtml");

        Assert.Contains("data-kpi=\"capital-vencido-usd\"", ficha);
        Assert.Contains("data-punitorio-dolares=\"no-calculable\"", ficha);       // no calculable ≠ cero
        Assert.Contains("US$ ", ficha);
        Assert.Contains("data-kpi=\"capital-vencido-usd\"", bandeja);
        Assert.Contains("data-monto-usd", bandeja);
        Assert.Contains("data-kpi=\"monto-vencido-usd\"", tablero);
    }

    [Fact]
    public void ListadoDeCreditos_SeparaLaMoraEnPesosDeLaMoraEnDolares_YNoOfreceElPagoMultipleParaDolares()
    {
        var index = Leer("Views", "Credito", "Index_tw.cshtml");
        var panel = Leer("Views", "Credito", "_PanelClientePartial.cshtml");

        Assert.Contains("Where(cu => !cu.EsEnDolares).Sum(cu => cu.SaldoPendiente)", index);
        Assert.Contains("SaldoPendienteUsd", index);
        Assert.Contains("data-mora-usd", index);
        Assert.Contains("&& !cuota.EsEnDolares;", panel);                           // la casilla de pago múltiple queda deshabilitada
        Assert.Contains("US$ ", panel);
    }

    [Fact]
    public void Clientes_MuestranElMontoAdeudadoEnDolaresAparte()
    {
        Assert.Contains("data-monto-adeudado-usd", Leer("Views", "Cliente", "Edit_tw.cshtml"));
        Assert.Contains("data-monto-adeudado-usd", Leer("Views", "Cliente", "Delete_tw.cshtml"));
    }

    [Fact]
    public void ElResultadoDeUnCobroReintentadoAvisaQueNoSeCobroDeNuevo()
    {
        var parcial = Leer("Views", "Credito", "_PagoCuotaDolaresResultado.cshtml");

        Assert.Contains("data-dolares-reintento", parcial);
        Assert.Contains("role=\"status\"", parcial);
    }

    // ----- Fase 4.5

    [Fact]
    public void DocumentoDePrueba_SeIdentificaComoTal_YNoTieneAccionesDeEmision()
    {
        var vista = Leer("Views", "Credito", "DocumentoPruebaDolares_tw.cshtml");

        Assert.Contains("DocumentoContextoBuilder.LeyendaPrueba", vista);
        Assert.Contains("data-leyenda-prueba", vista);
        Assert.Contains("<caption class=\"sr-only\">", vista);
        Assert.DoesNotContain("<form", vista);                                  // no emite, numera ni guarda nada
        Assert.DoesNotContain("Imprimir", vista);
    }

    // ----- Fase 4.6

    [Fact]
    public void PrepararContrato_CreditoEnDolares_SeGeneraComoCualquierContrato_SinAtajoDeConfirmarSinContrato()
    {
        // Etapa 2 (E-04): el contrato de un crédito en dólares se genera (C-12 abierto) y se exige; el atajo del laboratorio ya no existe.
        var vista = Leer("Views", "ContratoVentaCredito", "Preparar.cshtml");
        var servicio = Leer("Services", "ContratoVentaCreditoService.cs");

        Assert.DoesNotContain("data-contrato-dolares-laboratorio", vista);
        Assert.DoesNotContain("creditoDolaresLab", vista);
        Assert.Contains("@(contratoGenerado ? \"\" : \"hidden\")\" data-contrato-confirmar-form", vista);   // Confirmar solo con el contrato generado
        Assert.Contains("DocumentosEnDolaresHabilitados(_criterios)", servicio);   // fuera del laboratorio queda el motivo C-12 hasta que se resuelva
    }

    [Fact]
    public void SimulacionEnDolares_UsaFilasConFormato_YLaCuotaEsLaPrimeraDelPlanReal()
    {
        var parcial = Leer("Views", "Credito", "_ConfigurarVentaModalidad.cshtml");
        var js = Leer("wwwroot", "js", "configurar-venta-credito.js");

        Assert.Contains("<dl class=\"kv mt-3\" data-usd-resumen>", parcial);
        Assert.Contains("Primera cuota", parcial);
        Assert.Contains("data.cuotas?.[0]?.total", js);
        Assert.Contains("'US$\\u00a0'", js);
    }

    [Fact]
    public void CreditosEnDolares_ViveEnCreditoPersonal_ConEtiquetasMotivoObligatorioYElPermisoDeConfiguracion()
    {
        // Tanda de permisos de dólares (D-2): la sección s8 de Crédito personal reemplaza a la página retirada; sin autorización de instalación.
        var parcial = Leer("Views", "ConfiguracionPago", "_CreditosDolares.cshtml");
        var vista = Leer("Views", "ConfiguracionPago", "CreditoPersonal_tw.cshtml");
        var controlador = Leer("Controllers", "ConfiguracionPagoController.cs");

        Assert.Contains("<partial name=\"_CreditosDolares\"", vista);
        var seccion = Leer("Views", "ConfiguracionPago", "_CreditoDolares.cshtml");
        Assert.Contains("id=\"s8\"", seccion);
        Assert.Contains("data-creditos-dolares", seccion);
        Assert.Contains("for=\"usd-motivo-global\"", parcial);
        Assert.Contains("for=\"usd-motivo-plan-@plan.Id\"", parcial);
        Assert.Contains("for=\"usd-motivo-cond-@plan.Id\"", parcial);
        Assert.Equal(3, System.Text.RegularExpressions.Regex.Matches(parcial, "name=\"motivo\" required minlength=\"5\" maxlength=\"300\"").Count);
        Assert.Contains("User.TienePermiso(\"configuracion\", \"update\")", parcial);
        Assert.DoesNotContain("AUTORIZAR", parcial);
        Assert.DoesNotContain("SuperAdmin", parcial);

        // Las tres acciones de escritura exigen configuracion.update en el atributo (el servicio lo vuelve a verificar) y antiforgery.
        foreach (var accion in new[] { "CreditosDolaresGlobal", "CreditosDolaresPlan", "CreditosDolaresCondiciones" })
        {
            var i = controlador.IndexOf($"public Task<IActionResult> {accion}(", StringComparison.Ordinal);
            Assert.True(i > 0, accion);
            var atributos = controlador[controlador.LastIndexOf("[HttpPost]", i, StringComparison.Ordinal)..i];
            Assert.Contains("[ValidateAntiForgeryToken]", atributos);
            Assert.Contains("[PermisoRequerido(Modulo = PermisoCreditosDolares.ModuloConfigurar, Accion = PermisoCreditosDolares.AccionConfigurar)]", atributos);
        }
    }

    [Fact]
    public void DashboardYMorosidad_MuestranLosImportesEnDolaresYDeQueCotizacionSaleElEquivalente()
    {
        var dashboard = Leer("Views", "Dashboard", "Index.cshtml");
        var morosidad = Leer("Views", "Reporte", "Morosidad_tw.cshtml");

        Assert.Contains("data-dashboard-dolares", dashboard);
        Assert.Contains("Model.EfectividadCobranzaUsd", dashboard);
        Assert.Contains("data-cobranza-usd", dashboard);
        Assert.Contains("EtiquetaCotizacionEquivalente", dashboard);
        Assert.Contains("data-monto-usd", dashboard);
        Assert.Contains("data-kpi=\"deuda-vencida-usd\"", morosidad);
        Assert.Contains("EtiquetaCotizacionEquivalente", morosidad);
    }

    [Fact]
    public void ElEquivalenteNoActualSeIdentifica_EnElDetalleYEnLasCuotasVencidas()
    {
        Assert.Contains("ReferenciaCotizacion.EsActual(cr.OrigenEquivalente)", Leer("Views", "Credito", "Details_tw.cshtml"));
        Assert.Contains("(no actual)", Leer("Views", "Credito", "CuotasVencidas_tw.cshtml"));
    }
}
