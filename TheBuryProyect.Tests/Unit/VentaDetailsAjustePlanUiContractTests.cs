using AutoMapper;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// Fase 15.8.C + Fase 16.5 — Desglose visual del ajuste por plan aplicado.
///
/// Verifica:
/// - Details_tw y ComprobanteFactura_tw leen snapshots sin recalcular.
/// - FacturaComprobanteBuilder propaga los snapshots de DatosTarjeta al ViewModel.
/// - Ventas sin plan no muestran bloque de ajuste.
/// - Total final no cambia.
/// </summary>
public class VentaDetailsAjustePlanUiContractTests
{
    // ── UI contract: Details_tw.cshtml ──────────────────────────────────

    [Fact]
    public void DetailsView_LeeMontoPlanDesdeSnapshot_NoRecalcula()
    {
        var view = File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Venta", "Details_tw.cshtml"));

        Assert.Contains("ajustePlanMonto", view);
        Assert.Contains("ajustePlanMonto.HasValue", view);
        Assert.Contains("MontoAjustePlanAplicado", view);
    }

    [Fact]
    public void DetailsView_MuestraLabelRecargoCuandoMontoPositivo()
    {
        var view = File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Venta", "Details_tw.cshtml"));

        Assert.Contains("Recargo por plan", view);
    }

    [Fact]
    public void DetailsView_MuestraLabelDescuentoCuandoMontoNegativo()
    {
        var view = File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Venta", "Details_tw.cshtml"));

        Assert.Contains("Descuento por plan", view);
    }

    [Fact]
    public void DetailsView_MuestraPorcentajeSiEstaPresente()
    {
        var view = File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Venta", "Details_tw.cshtml"));

        Assert.Contains("ajustePlanPct", view);
        Assert.Contains("PorcentajeAjustePlanAplicado", view);
    }

    [Fact]
    public void DetailsView_BloqueAjusteCondicionalNoRompeVentasSinPlan()
    {
        var view = File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Venta", "Details_tw.cshtml"));

        // El bloque solo se renderiza si HasValue — ventas sin plan (null) no lo muestran
        Assert.Contains("@if (ajustePlanMonto.HasValue)", view);
        Assert.DoesNotContain("ajustePlan", File.ReadAllText(Path.Combine(FindRepoRoot(), "wwwroot", "js", "details-venta.js"))); // lógica en Razor, no en JS
    }

    [Fact]
    public void DetailsView_TotalNoEsModificadoEnRazor()
    {
        var view = File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Venta", "Details_tw.cshtml"));

        // El total se lee de Model.Total que ya incluye el ajuste persistido — no se suma nada en Razor
        Assert.Contains("Model.Total.ToString(\"C2\")", view);
        Assert.DoesNotContain("ajustePlanMonto.Value + Model.Total", view);
        Assert.DoesNotContain("Total + ajuste", view);
    }

    [Fact]
    public void DetailsView_AjustePlanApareceUnaSolaVezEnDesgloseDeTotales()
    {
        var view = File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Venta", "Details_tw.cshtml"));

        // VENTA-DETAILS-01B (H1): la card lateral duplicada de Totales se eliminó — el
        // desglose completo (incluido el sufijo de porcentaje del ajuste por plan) vive
        // una sola vez, al pie de "Detalle de productos". No debe reaparecer un segundo
        // bloque de totales (antes identificado por "sufijoPctC").
        Assert.Contains("sufijoPct", view);
        Assert.DoesNotContain("sufijoPctC", view);
    }

    // ── UI contract: ComprobanteFactura_tw.cshtml ───────────────────────

    [Theory]
    [InlineData("Venta", "Details_tw.cshtml", "sin el recargo ni el descuento del medio de pago")]
    [InlineData("Shared", "_FacturaCamposEmision.cshtml", "sin el recargo ni el descuento del medio de pago")]
    public void ResumenPorAlicuota_AclaraQueNoIncluyeElAjusteDelMedioDePago(string carpeta, string vista, string aclaracion)
    {
        // E-03: el resumen por alícuota de Details, «Facturar» y el modal «Emitir factura» sale de FacturaAlicuotaResumenBuilder, sin el
        // recargo ni el descuento del medio de pago; el modal no lo aclaraba y «Facturar» decía «sólo de productos».
        var view = File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", carpeta, vista));

        Assert.Contains(aclaracion, view);
        Assert.DoesNotContain("s&oacute;lo de productos", view);

        // «Facturar» no tiene un resumen propio: muestra los campos del parcial, con su aclaración.
        var facturar = File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Venta", "Facturar_tw.cshtml"));
        Assert.Contains("<partial name=\"_FacturaCamposEmision\"", facturar);
        Assert.DoesNotContain("ResumenAlicuotas", facturar);
    }

    [Fact]
    public void ComprobanteView_LasNotasDeMonedaDespuesDelTotal_NoLeQuitanElResaltado()
    {
        // QA del laboratorio (etapa 2): con la nota «Recibido en dólares billete» después del Total, «.total-row:last-child» dejaba de
        // coincidir y el Total perdía el fondo oscuro (y el filete al imprimir).
        var view = File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Venta", "ComprobanteFactura_tw.cshtml"));

        Assert.DoesNotContain(".total-row:last-child", view);
        Assert.Equal(2, System.Text.RegularExpressions.Regex.Matches(view, @"\.total-row:last-of-type").Count);   // pantalla e impresión
        Assert.Contains(".referencia-moneda {", view);
        Assert.Contains("SinCortarImportes(Model.CobroEnDolares)", view);
    }

    [Fact]
    public void ComprobanteView_LosImportesNoSeCortanEntreElSignoYElNumero()
    {
        // QA-02 (cierre funcional, 2026-12-16): Firefox y WebKit parten «-$ 1.234,56» después del signo aun con espacio duro, así que
        // los importes del cuadro de totales van sin corte de línea; el nombre del plan aplicado sí puede pasar de línea.
        var view = File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Venta", "ComprobanteFactura_tw.cshtml"));

        Assert.Matches(@"\.total-row > strong,\s*\.importe \{\s*white-space: nowrap;", view);
        Assert.Contains(".total-row[data-plan-aplicado] > strong {", view);
        Assert.Contains("neto <span class=\"importe\">@Model.Totales.RecargoIncluidoNeto.ToString(\"C2\")</span>", view);
        Assert.Contains("+ IVA <span class=\"importe\">@Model.Totales.RecargoIncluidoIVA.ToString(\"C2\")</span>", view);
        Assert.Contains("<div class=\"total-row\" data-plan-aplicado><span>Plan aplicado</span>", view);
    }


    [Fact]
    public void ComprobanteView_LeeMontoPlanDesdeSnapshot()
    {
        var view = File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Venta", "ComprobanteFactura_tw.cshtml"));

        Assert.Contains("Model.Totales.MontoAjustePlanAplicado", view);
        Assert.Contains("HasValue", view);
    }

    [Fact]
    public void ComprobanteView_MuestraLabelRecargoyDescuentoSegunSigno()
    {
        var view = File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Venta", "ComprobanteFactura_tw.cshtml"));

        Assert.Contains("Recargo por plan", view);
        Assert.Contains("Descuento por plan", view);
    }

    [Fact]
    public void ComprobanteView_TotalNoCambiaPorAjustePlan()
    {
        var view = File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Venta", "ComprobanteFactura_tw.cshtml"));

        Assert.Contains("Model.Totales.Total.ToString(\"C2\")", view);
        Assert.DoesNotContain("montoAjuste + Model.Totales.Total", view);
    }

    // ── Builder: FacturaComprobanteBuilder ─────────────────────────────

    [Fact]
    public void Builder_ConPlanPositivo_PropagaSnapshotRecargo()
    {
        var factura = BuildFacturaConTarjeta(
            tipoTarjeta: TipoTarjeta.Credito,
            montoAjuste: 150m,
            porcentajeAjuste: 5m);

        var vm = FacturaComprobanteBuilder.Build(factura);

        Assert.Equal(150m, vm.Totales.MontoAjustePlanAplicado);
        Assert.Equal(5m, vm.Totales.PorcentajeAjustePlanAplicado);
    }

    [Fact]
    public void Builder_ConPlanNegativo_PropagaSnapshotDescuento()
    {
        var factura = BuildFacturaConTarjeta(
            tipoTarjeta: TipoTarjeta.Credito,
            montoAjuste: -80m,
            porcentajeAjuste: -3m);

        var vm = FacturaComprobanteBuilder.Build(factura);

        Assert.Equal(-80m, vm.Totales.MontoAjustePlanAplicado);
        Assert.Equal(-3m, vm.Totales.PorcentajeAjustePlanAplicado);
    }

    [Fact]
    public void Builder_ConPlanCeroPorciento_PropagaSnapshotCero()
    {
        var factura = BuildFacturaConTarjeta(
            tipoTarjeta: TipoTarjeta.Debito,
            montoAjuste: 0m,
            porcentajeAjuste: 0m);

        var vm = FacturaComprobanteBuilder.Build(factura);

        Assert.Equal(0m, vm.Totales.MontoAjustePlanAplicado);
        Assert.Equal(0m, vm.Totales.PorcentajeAjustePlanAplicado);
    }

    [Fact]
    public void Builder_SinPlan_TotalesMontoAjusteEsNull()
    {
        var factura = BuildFacturaConTarjeta(
            tipoTarjeta: TipoTarjeta.Credito,
            montoAjuste: null,
            porcentajeAjuste: null);

        var vm = FacturaComprobanteBuilder.Build(factura);

        Assert.Null(vm.Totales.MontoAjustePlanAplicado);
        Assert.Null(vm.Totales.PorcentajeAjustePlanAplicado);
    }

    [Fact]
    public void Builder_SinDatosTarjeta_TotalesMontoAjusteEsNull()
    {
        var factura = new Factura
        {
            Numero = "FC-001",
            Tipo = TipoFactura.B,
            FechaEmision = new DateTime(2026, 5, 8),
            Total = 500m,
            Venta = new Venta
            {
                Numero = "V-001",
                Total = 500m,
                Cliente = BuildCliente(),
                DatosTarjeta = null
            }
        };

        var vm = FacturaComprobanteBuilder.Build(factura);

        Assert.Null(vm.Totales.MontoAjustePlanAplicado);
    }

    [Fact]
    public void Builder_ConPlanPositivo_TotalPersistidoNoSeCambia()
    {
        var factura = BuildFacturaConTarjeta(
            tipoTarjeta: TipoTarjeta.Credito,
            montoAjuste: 200m,
            porcentajeAjuste: 10m,
            totalFactura: 2200m);

        var vm = FacturaComprobanteBuilder.Build(factura);

        // El total viene del snapshot de factura/venta, no de productos + ajuste recalculado
        Assert.Equal(2200m, vm.Totales.Total);
    }

    [Fact]
    public void Builder_TarjetaDebito_PropagaAjustePlan()
    {
        var factura = BuildFacturaConTarjeta(
            tipoTarjeta: TipoTarjeta.Debito,
            montoAjuste: 50m,
            porcentajeAjuste: 2m);

        var vm = FacturaComprobanteBuilder.Build(factura);

        Assert.Equal(50m, vm.Totales.MontoAjustePlanAplicado);
    }

    [Fact]
    public void Builder_MercadoPago_PropagaAjustePlan()
    {
        // MercadoPago persiste DatosTarjeta con TipoTarjeta.Credito — el builder propaga el snapshot igual
        var factura = BuildFacturaConTarjeta(
            tipoTarjeta: TipoTarjeta.Credito,
            montoAjuste: -30m,
            porcentajeAjuste: -1.5m);

        var vm = FacturaComprobanteBuilder.Build(factura);

        Assert.Equal(-30m, vm.Totales.MontoAjustePlanAplicado);
    }

    // ── Fase 16.5: desglose por ítem y resumen agrupado ────────────────

    [Fact]
    public void DetailsView_MuestraFormaPagoPorItem()
    {
        var view = File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Venta", "Details_tw.cshtml"));

        Assert.Contains("forma-pago-item", view);
        Assert.Contains("item.TipoPago", view);
        Assert.Contains("item.ProductoCondicionPagoPlanId.HasValue", view);
    }

    [Fact]
    public void DetailsView_MuestraPlanSinAjusteCuandoSnapshotCero()
    {
        var view = File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Venta", "Details_tw.cshtml"));

        Assert.Contains("Plan sin ajuste", view);
    }

    [Fact]
    public void DetailsView_OcultaBloqueAjusteSiItemSinPlan()
    {
        var view = File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Venta", "Details_tw.cshtml"));

        // El bloque por ítem solo se renderiza si hay plan y monto snapshot
        Assert.Contains("tieneAjustePlanItem", view);
        Assert.Contains("item.ProductoCondicionPagoPlanId.HasValue", view);
    }

    [Fact]
    public void DetailsView_UsaMontoAjustePlanAplicadoPorItem_NoRecalcula()
    {
        var view = File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Venta", "Details_tw.cshtml"));

        Assert.Contains("item.MontoAjustePlanAplicado", view);
        // Razor no recalcula: no hay producto de SubtotalFinal * Porcentaje
        Assert.DoesNotContain("SubtotalFinal * item.Porcentaje", view);
        Assert.DoesNotContain("item.SubtotalFinal * item.PorcentajeAjuste", view);
    }

    [Fact]
    public void DetailsView_MuestraResumenAgrupadoPorGrupo()
    {
        var view = File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Venta", "Details_tw.cshtml"));

        Assert.Contains("resumen-ajuste-por-grupo", view);
        Assert.Contains("Sum(d => d.MontoAjustePlanAplicado", view);
        Assert.Contains("gruposAjustePlan", view);
    }

    [Fact]
    public void DetailsView_TotalFinalEsModelTotal_NoSumaGrupos()
    {
        var view = File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Venta", "Details_tw.cshtml"));

        Assert.Contains("Model.Total.ToString(\"C2\")", view);
        // El total no se recalcula sumando grupos sobre Model.Total
        Assert.DoesNotContain("gruposAjustePlan.Sum", view);
    }

    [Fact]
    public void DetailsView_CreditoPersonalNoMuestraAjustePorPlan()
    {
        var view = File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Venta", "Details_tw.cshtml"));

        // La condición de ajuste por ítem excluye CreditoPersonal
        Assert.Contains("TipoPago.CreditoPersonal", view);
        Assert.Contains("!= TipoPago.CreditoPersonal", view);
    }

    [Fact]
    public void DetailsView_ItemSinExcepcion_MuestraUsaPagoPrincipal()
    {
        var view = File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Venta", "Details_tw.cshtml"));

        Assert.Contains("Usa pago principal", view);
        Assert.Contains("hereda-pago-principal", view);
    }

    [Fact]
    public void DetailsView_ItemConExcepcion_MuestraPrefijoExcepcion()
    {
        var view = File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Venta", "Details_tw.cshtml"));

        Assert.Contains("Excepción:", view);
    }

    [Fact]
    public void DetailsView_TodosLosItemsTienenBadgeDePago_SinCondicionExterna()
    {
        var view = File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Venta", "Details_tw.cshtml"));

        // La condición externa fue eliminada — todos los ítems siempre muestran badge
        Assert.DoesNotContain("item.TipoPago.HasValue || item.ProductoCondicionPagoPlanId.HasValue", view);
    }

    [Fact]
    public void VentaDetalleViewModel_ExponeResumenFormaPago()
    {
        var vm = new VentaDetalleViewModel();
        // La propiedad existe y por defecto es null (sin tipo de pago ni plan)
        Assert.Null(vm.ResumenFormaPago);
    }

    [Fact]
    public void AutoMapper_VentaDetalle_ConPlanPositivo_PopulaResumenFormaPago()
    {
        var mapper = new MapperConfiguration(
            cfg => cfg.AddProfile<MappingProfile>(),
            NullLoggerFactory.Instance)
            .CreateMapper();

        var detalle = new VentaDetalle
        {
            TipoPago = TipoPago.TarjetaCredito,
            ProductoCondicionPagoPlanId = 1,
            PorcentajeAjustePlanAplicado = 10m,
            MontoAjustePlanAplicado = 50m,
            Producto = new Producto { Nombre = "Test", Codigo = "T1", RowVersion = new byte[8] }
        };

        var vm = mapper.Map<VentaDetalleViewModel>(detalle);

        Assert.NotNull(vm.ResumenFormaPago);
        Assert.Contains("Tarjeta Crédito", vm.ResumenFormaPago);
        Assert.Contains("Recargo", vm.ResumenFormaPago);
    }

    [Fact]
    public void AutoMapper_VentaDetalle_ConPlanNegativo_PopulaDescuentoEnResumen()
    {
        var mapper = new MapperConfiguration(
            cfg => cfg.AddProfile<MappingProfile>(),
            NullLoggerFactory.Instance)
            .CreateMapper();

        var detalle = new VentaDetalle
        {
            TipoPago = TipoPago.TarjetaDebito,
            ProductoCondicionPagoPlanId = 2,
            PorcentajeAjustePlanAplicado = -5m,
            MontoAjustePlanAplicado = -25m,
            Producto = new Producto { Nombre = "Test", Codigo = "T2", RowVersion = new byte[8] }
        };

        var vm = mapper.Map<VentaDetalleViewModel>(detalle);

        Assert.NotNull(vm.ResumenFormaPago);
        Assert.Contains("Descuento", vm.ResumenFormaPago);
    }

    [Fact]
    public void AutoMapper_VentaDetalle_SinPlanNiTipoPago_ResumenEsNull()
    {
        var mapper = new MapperConfiguration(
            cfg => cfg.AddProfile<MappingProfile>(),
            NullLoggerFactory.Instance)
            .CreateMapper();

        var detalle = new VentaDetalle
        {
            TipoPago = null,
            ProductoCondicionPagoPlanId = null,
            Producto = new Producto { Nombre = "Test", Codigo = "T3", RowVersion = new byte[8] }
        };

        var vm = mapper.Map<VentaDetalleViewModel>(detalle);

        Assert.Null(vm.ResumenFormaPago);
    }

    // ── Fase 16.6: comprobante con pagos por ítem ───────────────────────

    [Fact]
    public void ComprobanteView_ConPagosPorItem_MuestraSeccionDesgloseGrupo()
    {
        var view = File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Venta", "ComprobanteFactura_tw.cshtml"));

        Assert.Contains("desglose-pago-por-item", view);
        Assert.Contains("GruposPagoPorItem", view);
        Assert.Contains("GruposPagoPorItem.Any()", view);
    }

    [Fact]
    public void ComprobanteView_ConPagosPorItem_IteraGruposYMuestraLabelsDeAjuste()
    {
        var view = File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Venta", "ComprobanteFactura_tw.cshtml"));

        Assert.Contains("grupo.TipoPagoLabel", view);
        Assert.Contains("grupo.Subtotal", view);
        Assert.Contains("grupo.AjusteMonto", view);
        Assert.Contains("grupo.Total", view);
        Assert.Contains("Recargo por plan", view);
        Assert.Contains("Descuento por plan", view);
    }

    [Fact]
    public void ComprobanteView_ConPagosPorItem_MuestraColumnasDeFormaSubtotalAjusteYTotal()
    {
        var view = File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Venta", "ComprobanteFactura_tw.cshtml"));

        Assert.Contains("<th>Forma de pago</th>", view);
        Assert.Contains("<th class=\"number\">Subtotal</th>", view);
        Assert.Contains("<th class=\"number\">Ajuste por plan</th>", view);
        Assert.Contains("<th class=\"number\">Total</th>", view);
        Assert.Contains("@grupo.TipoPagoLabel", view);
        Assert.Contains("@grupo.Subtotal.ToString(\"C2\")", view);
        Assert.Contains("@grupo.AjusteMonto.ToString(\"C2\")", view);
        Assert.Contains("@grupo.Total.ToString(\"C2\")", view);
    }

    [Fact]
    public void ComprobanteView_ConPagosPorItem_NoRecalculaAjustesEnRazor()
    {
        var view = File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Venta", "ComprobanteFactura_tw.cshtml"));

        Assert.Contains("grupo.PorcentajeAjuste", view);
        Assert.Contains("grupo.AjusteMonto", view);
        Assert.DoesNotContain("grupo.Subtotal * grupo.PorcentajeAjuste", view);
        Assert.DoesNotContain("grupo.SubtotalFinal * grupo.PorcentajeAjuste", view);
        Assert.DoesNotContain("/ 100", view);
    }

    [Fact]
    public void ComprobanteView_ConPagosPorItem_TotalFinalNoModificado()
    {
        var view = File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Venta", "ComprobanteFactura_tw.cshtml"));

        // El total del comprobante sigue siendo Model.Totales.Total (sin sumar grupos encima)
        Assert.Contains("Model.Totales.Total.ToString(\"C2\")", view);
        Assert.DoesNotContain("grupo.Total + Model.Totales", view);
    }

    [Fact]
    public void Builder_ConPagosPorItem_GeneraGruposYNulaAjusteTotalesLegacy()
    {
        // Un detalle con TipoPago por ítem + plan → builder debe generar grupos y nullificar ajuste legacy
        var factura = BuildFacturaConDetallesPorItem(new[]
        {
            (TipoPago.TarjetaCredito, planId: 1, pct: 10m, monto: 50m, subtotal: 500m)
        }, tipoPagoGlobal: TipoPago.TarjetaCredito);

        var vm = FacturaComprobanteBuilder.Build(factura);

        Assert.NotEmpty(vm.GruposPagoPorItem);
        // Cuando hay pagos por ítem, el ajuste legacy de Totales queda nulo
        Assert.Null(vm.Totales.MontoAjustePlanAplicado);
        Assert.Null(vm.Totales.PorcentajeAjustePlanAplicado);
    }

    [Fact]
    public void Builder_ConPagosPorItem_GrupoTieneSubtotalAjusteYTotalCorrectos()
    {
        var factura = BuildFacturaConDetallesPorItem(new[]
        {
            (TipoPago.TarjetaCredito, planId: 1, pct: 10m, monto: 50m, subtotal: 500m)
        }, tipoPagoGlobal: TipoPago.TarjetaCredito);

        var vm = FacturaComprobanteBuilder.Build(factura);

        var grupo = Assert.Single(vm.GruposPagoPorItem);
        Assert.Equal("Tarjeta Crédito", grupo.TipoPagoLabel);
        Assert.Equal(10m, grupo.PorcentajeAjuste);
        Assert.Equal(500m, grupo.Subtotal);
        Assert.Equal(50m, grupo.AjusteMonto);
        Assert.Equal(550m, grupo.Total);
    }

    [Fact]
    public void Builder_SinPagosPorItem_MantieneAjusteTotalesDesdesDatosTarjeta()
    {
        // Sin TipoPago por ítem → comportamiento anterior: ajuste viene de DatosTarjeta
        var factura = BuildFacturaConTarjeta(
            tipoTarjeta: TipoTarjeta.Credito,
            montoAjuste: 100m,
            porcentajeAjuste: 5m);

        var vm = FacturaComprobanteBuilder.Build(factura);

        Assert.Empty(vm.GruposPagoPorItem);
        Assert.Equal(100m, vm.Totales.MontoAjustePlanAplicado);
        Assert.Equal(5m, vm.Totales.PorcentajeAjustePlanAplicado);
    }

    [Fact]
    public void Builder_CreditoPersonalExcluidoDeGruposPagoPorItem()
    {
        // Detalle con TipoPago = CreditoPersonal → no entra en grupos
        var factura = BuildFacturaConDetallesPorItem(new[]
        {
            (TipoPago.CreditoPersonal, planId: 1, pct: 0m, monto: 0m, subtotal: 300m)
        }, tipoPagoGlobal: TipoPago.CreditoPersonal);

        var vm = FacturaComprobanteBuilder.Build(factura);

        Assert.Empty(vm.GruposPagoPorItem);
    }

    [Fact]
    public void Builder_DosGruposDistintosMedio_PropagaAmbosGrupos()
    {
        var factura = BuildFacturaConDetallesPorItem(new[]
        {
            (TipoPago.TarjetaCredito, planId: 1, pct: 10m, monto: 50m, subtotal: 500m),
            (TipoPago.TarjetaDebito,  planId: 2, pct: -5m, monto: -10m, subtotal: 200m)
        }, tipoPagoGlobal: TipoPago.TarjetaCredito);

        var vm = FacturaComprobanteBuilder.Build(factura);

        Assert.Equal(2, vm.GruposPagoPorItem.Count);
        Assert.Contains(vm.GruposPagoPorItem, g => g.TipoPagoLabel == "Tarjeta Crédito" && g.AjusteMonto == 50m);
        Assert.Contains(vm.GruposPagoPorItem, g => g.TipoPagoLabel == "Tarjeta Débito"  && g.AjusteMonto == -10m);
    }

    // ── Excepción documental: trazabilidad en Details ──────────────────

    [Fact]
    public void DetailsView_MuestraJustificacionExcepcionDocumental_ConPropiedadesParseadas()
    {
        var view = ReadAuthorizationPanelFromDetails();

        // La justificación de la excepción documental se muestra desde las propiedades
        // ya parseadas del ViewModel, no imprimiendo la traza cruda EXCEPCION_DOC|...
        Assert.Contains("Model.TieneExcepcionDocumentalRegistrada", view);
        Assert.Contains("Model.MotivoExcepcionDocumental", view);
        Assert.Contains("Model.UsuarioExcepcionDocumental", view);
        Assert.Contains("Excepción documental", view);
    }

    [Fact]
    public void DetailsView_RenderizaRazonesAutorizacionEstructuradas()
    {
        var view = ReadAuthorizationPanelFromDetails();

        // La justificación ingresada al crear la venta (RazonAutorizacion.DetalleAdicional,
        // persistida en RazonesAutorizacionJson) se refleja vía el partial compartido.
        Assert.Contains("_VentaRazonesAutorizacion", view);
        Assert.Contains("Model.RazonesAutorizacion", view);
    }

    [Fact]
    public void DetailsView_NoImprimeTrazaCrudaCuandoHayExcepcion()
    {
        var view = ReadAuthorizationPanelFromDetails();

        // El MotivoAutorizacion crudo solo se imprime en la rama else (sin excepción
        // registrada), evitando exponer la traza EXCEPCION_DOC|fecha|usuario|motivo.
        Assert.Contains("else if (!string.IsNullOrEmpty(Model.MotivoAutorizacion))", view);
        Assert.True(view.IndexOf("Model.TieneExcepcionDocumentalRegistrada", StringComparison.Ordinal)
            < view.IndexOf("else if (!string.IsNullOrEmpty(Model.MotivoAutorizacion))", StringComparison.Ordinal));
    }

    private static string ReadAuthorizationPanelFromDetails()
    {
        var root = FindRepoRoot();
        var details = File.ReadAllText(Path.Combine(root, "Views", "Venta", "Details_tw.cshtml"));
        // Verificar también la conexión al parcial: leerlo aislado ocultaría una
        // regresión si Details dejara de renderizarlo o de pasarle el modelo.
        Assert.Contains("<partial name=\"_VentaAutorizacionPanel\" model=\"Model\" />", details);
        // Sin resolver va arriba, con la decisión; ya autorizada, abajo como una sección más. Los dos casos cubren todo lo que la requiere.
        Assert.Contains("@if (Model.RequiereAutorizacion && Model.EstadoAutorizacion != EstadoAutorizacionVenta.Autorizada)", details);
        Assert.Contains("@if (Model.RequiereAutorizacion && Model.EstadoAutorizacion == EstadoAutorizacionVenta.Autorizada)", details);
        return File.ReadAllText(Path.Combine(root, "Views", "Venta", "_VentaAutorizacionPanel.cshtml"));
    }

    // ── Helpers ─────────────────────────────────────────────────────────

    private static Factura BuildFacturaConDetallesPorItem(
        IEnumerable<(TipoPago TipoPago, int PlanId, decimal Pct, decimal Monto, decimal Subtotal)> items,
        TipoPago tipoPagoGlobal,
        decimal totalFactura = 1000m)
    {
        var detalles = items.Select(i => new VentaDetalle
        {
            TipoPago = i.TipoPago,
            ProductoCondicionPagoPlanId = i.PlanId,
            PorcentajeAjustePlanAplicado = i.Pct,
            MontoAjustePlanAplicado = i.Monto,
            SubtotalFinal = i.Subtotal,
            Producto = new Producto { Nombre = "Test", Codigo = "T", RowVersion = new byte[8] }
        }).ToList();

        return new Factura
        {
            Numero = "FC-ITEM",
            Tipo = TipoFactura.B,
            FechaEmision = new DateTime(2026, 5, 8),
            Total = totalFactura,
            Venta = new Venta
            {
                Numero = "V-ITEM",
                Total = totalFactura,
                TipoPago = tipoPagoGlobal,
                Cliente = BuildCliente(),
                DatosTarjeta = null,
                Detalles = detalles
            }
        };
    }

    private static Factura BuildFacturaConTarjeta(
        TipoTarjeta tipoTarjeta,
        decimal? montoAjuste,
        decimal? porcentajeAjuste,
        decimal totalFactura = 1000m)
    {
        return new Factura
        {
            Numero = "FC-TEST",
            Tipo = TipoFactura.B,
            FechaEmision = new DateTime(2026, 5, 8),
            Total = totalFactura,
            Venta = new Venta
            {
                Numero = "V-TEST",
                Total = totalFactura,
                Cliente = BuildCliente(),
                DatosTarjeta = new DatosTarjeta
                {
                    TipoTarjeta = tipoTarjeta,
                    NombreTarjeta = "Test",
                    MontoAjustePlanAplicado = montoAjuste,
                    PorcentajeAjustePlanAplicado = porcentajeAjuste
                }
            }
        };
    }

    private static Cliente BuildCliente() => new()
    {
        Nombre = "Test",
        Apellido = "Cliente",
        NumeroDocumento = "99999999",
        Telefono = "000",
        Domicilio = "Calle 0"
    };

    private static string FindRepoRoot()
    {
        var current = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (current != null)
        {
            if (File.Exists(Path.Combine(current.FullName, "TheBuryProyect.csproj")))
                return current.FullName;
            current = current.Parent;
        }
        throw new DirectoryNotFoundException("No se encontro la raiz del repositorio.");
    }
}
