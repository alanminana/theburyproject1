using TheBuryProject.Helpers;
using TheBuryProject.Models.Enums;
using TheBuryProject.ViewModels;
using Xunit;

namespace TheBuryProject.Tests.Unit;

/// <summary>Qué acciones ofrecen el listado y el detalle de una venta según estado, permisos y caja.</summary>
public class VentaAccionesUiTests
{
    private static readonly PermisosVentaUi Todo = new(true, true, true, true, true, true, true, true, true, true, true, true, true);
    private static readonly PermisosVentaUi Nada = new(false, false, false, false, false, false, false, false, false, false, false, false, false);

    private static VentaViewModel Venta(EstadoVenta estado, Action<VentaViewModel>? ajustar = null)
    {
        var venta = new VentaViewModel { Estado = estado };
        ajustar?.Invoke(venta);
        return venta;
    }

    private static VentaViewModel ConFactura(EstadoVenta estado, bool anulada = false) =>
        Venta(estado, v => v.Facturas.Add(new FacturaViewModel { Id = 1, Anulada = anulada }));

    private static VentaAccionesUi Detalle(VentaViewModel venta, PermisosVentaUi permisos, bool tieneContrato = false) =>
        VentaAccionesUi.EnDetalle(venta, permisos, tieneContrato, puedeRecibirDolares: false);

    [Theory]
    [InlineData(EstadoVenta.Cotizacion, AccionVenta.Completar)]
    [InlineData(EstadoVenta.Presupuesto, AccionVenta.Completar)]
    [InlineData(EstadoVenta.PendienteRequisitos, AccionVenta.Completar)]
    [InlineData(EstadoVenta.PendienteFinanciacion, AccionVenta.Completar)]
    [InlineData(EstadoVenta.Confirmada, AccionVenta.Facturar)]
    public void Principal_EsLaQueHaceAvanzarLaVenta(EstadoVenta estado, AccionVenta esperada) =>
        Assert.Equal(esperada, Detalle(Venta(estado), Todo).Principal);

    [Fact]
    public void Principal_Facturada_EsImprimir_YCanceladaNoTiene()
    {
        Assert.Equal(AccionVenta.ImprimirFactura, Detalle(ConFactura(EstadoVenta.Facturada), Todo).Principal);
        Assert.Null(Detalle(Venta(EstadoVenta.Cancelada), Todo).Principal);
        Assert.False(Detalle(Venta(EstadoVenta.Cancelada), Todo).Hay);
    }

    [Fact]
    public void FaltaAutorizar_NoExigeCaja_YRechazarVaPorSuPropioPermiso()
    {
        var venta = Venta(EstadoVenta.Presupuesto, v => { v.RequiereAutorizacion = true; v.EstadoAutorizacion = EstadoAutorizacionVenta.PendienteAutorizacion; });

        var autoriza = Detalle(venta, Nada with { Autorizar = true });
        Assert.Equal(AccionVenta.Autorizar, autoriza.Principal);
        Assert.False(autoriza.Ofrece(AccionVenta.Rechazar));

        var rechaza = Detalle(venta, Nada with { Rechazar = true });
        Assert.True(rechaza.Ofrece(AccionVenta.Rechazar));
        Assert.False(rechaza.Ofrece(AccionVenta.Autorizar));
    }

    [Fact]
    public void SinTurnoPropio_SePreparaPeroNoSeOpera()
    {
        var vendedor = Todo with { Operar = false };

        Assert.Equal(AccionVenta.Completar, Detalle(Venta(EstadoVenta.Presupuesto), vendedor).Principal);
        var confirmada = Detalle(Venta(EstadoVenta.Confirmada), vendedor);
        Assert.False(confirmada.Ofrece(AccionVenta.Facturar));
        Assert.False(confirmada.Ofrece(AccionVenta.Devolver));
        Assert.False(confirmada.Ofrece(AccionVenta.Cancelar));
    }

    [Fact]
    public void QuienConfirmaSinPoderEditar_ConfirmaDesdeSuPantalla_YQuienEditaNoVeLasDos()
    {
        var cajero = Nada with { Operar = true, Preparar = true, Confirmar = true };

        var delCajero = Detalle(Venta(EstadoVenta.Presupuesto), cajero);
        Assert.Equal(AccionVenta.Confirmar, delCajero.Principal);
        Assert.False(delCajero.Ofrece(AccionVenta.Completar));
        Assert.False(Detalle(Venta(EstadoVenta.Presupuesto), Todo).Ofrece(AccionVenta.Confirmar));

        // Falta autorizar: confirmarla fallaría, así que no se ofrece.
        var sinAutorizar = Venta(EstadoVenta.Presupuesto);
        sinAutorizar.RequiereAutorizacion = true;
        sinAutorizar.EstadoAutorizacion = EstadoAutorizacionVenta.PendienteAutorizacion;
        Assert.Null(Detalle(sinAutorizar, cajero).Principal);

        // Falta el plan de crédito: tampoco, aunque la forma de pago ya no sea crédito personal.
        Assert.False(Detalle(Venta(EstadoVenta.PendienteFinanciacion), cajero).Ofrece(AccionVenta.Confirmar));
        Assert.False(Detalle(Venta(EstadoVenta.Presupuesto, v => v.TipoPago = TipoPago.CreditoPersonal), cajero).Ofrece(AccionVenta.Confirmar));
    }

    [Theory]
    [InlineData(EstadoVenta.Facturada)]
    [InlineData(EstadoVenta.Entregada)]
    public void ConFacturaVigente_SeAnulaLaFactura_NoLaVenta(EstadoVenta estado)
    {
        var detalle = Detalle(ConFactura(estado), Todo);

        Assert.True(detalle.Ofrece(AccionVenta.AnularFactura));
        Assert.True(detalle.Ofrece(AccionVenta.Devolver));
        Assert.False(detalle.Ofrece(AccionVenta.Cancelar));
        Assert.False(VentaAccionesUi.EnListado(Venta(estado), Todo).Ofrece(AccionVenta.Cancelar));
    }

    [Fact]
    public void AnuladaLaFactura_LaVentaConfirmadaSePuedeCancelar()
    {
        var detalle = Detalle(ConFactura(EstadoVenta.Confirmada, anulada: true), Todo);

        Assert.True(detalle.Ofrece(AccionVenta.Cancelar));
        Assert.False(detalle.Ofrece(AccionVenta.AnularFactura));
        Assert.True(VentaAccionesUi.EnListado(Venta(EstadoVenta.Confirmada), Todo).Ofrece(AccionVenta.Cancelar));
    }

    [Theory]
    [InlineData(EstadoVenta.Cotizacion)]
    [InlineData(EstadoVenta.Confirmada)]
    [InlineData(EstadoVenta.Facturada)]
    [InlineData(EstadoVenta.Cancelada)]
    public void ListadoYDetalle_CoincidenEnLoQueLosDosOfrecen(EstadoVenta estado)
    {
        var venta = estado == EstadoVenta.Facturada ? ConFactura(estado) : Venta(estado);

        foreach (var accion in new[] { AccionVenta.Devolver, AccionVenta.AnularFactura, AccionVenta.Cancelar })
            Assert.Equal(Detalle(venta, Todo).Ofrece(accion), VentaAccionesUi.EnListado(venta, Todo).Ofrece(accion));
    }

    [Fact]
    public void SinPermisoDeDescuentos_NoSeEntreganDocumentosConDescuento()
    {
        var venta = ConFactura(EstadoVenta.Facturada);
        venta.Descuento = 100m;

        var sinPermiso = Detalle(venta, Todo with { Descuentos = false }, tieneContrato: true);
        Assert.False(sinPermiso.Ofrece(AccionVenta.ImprimirFactura));
        Assert.False(sinPermiso.Ofrece(AccionVenta.VerContrato));
        Assert.True(Detalle(venta, Todo, tieneContrato: true).Ofrece(AccionVenta.ImprimirFactura));
    }

    [Fact]
    public void ContratoPendiente_QuienNoPuedeGenerarlo_RecibeElAviso()
    {
        var venta = Venta(EstadoVenta.Presupuesto, v =>
        {
            v.TipoPago = TipoPago.CreditoPersonal;
            v.CreditoId = 7;
            v.CreditoEstado = EstadoCredito.Configurado;
        });

        Assert.True(Detalle(venta, Todo).Ofrece(AccionVenta.GenerarContrato));
        Assert.False(Detalle(venta, Todo).AvisarContratoPendiente);
        Assert.True(Detalle(venta, Todo with { ConfigurarCreditos = false }).AvisarContratoPendiente);
        Assert.False(Detalle(venta, Todo, tieneContrato: true).Ofrece(AccionVenta.GenerarContrato));
    }

    [Fact]
    public void Estado_LoQueFaltaMandaSobreElEstadoGuardado()
    {
        Assert.Equal("Falta autorizar", VentaEstadoUi.Texto(Venta(EstadoVenta.Presupuesto, v => v.EstadoAutorizacion = EstadoAutorizacionVenta.PendienteAutorizacion)));
        Assert.Equal("Cancelada", VentaEstadoUi.Texto(Venta(EstadoVenta.Cancelada, v => v.EstadoAutorizacion = EstadoAutorizacionVenta.PendienteAutorizacion)));
        Assert.Equal("No autorizada", VentaEstadoUi.Texto(Venta(EstadoVenta.Presupuesto, v => v.EstadoAutorizacion = EstadoAutorizacionVenta.Rechazada)));
        Assert.Equal("Facturada", VentaEstadoUi.Texto(Venta(EstadoVenta.Facturada)));
        Assert.Equal("Por confirmar", VentaEstadoUi.Texto(Venta(EstadoVenta.Cotizacion)));
        Assert.Equal("Por confirmar", VentaEstadoUi.Texto(Venta(EstadoVenta.Presupuesto)));
    }

    [Fact]
    public void Estado_LaVentaQueVencioSola_DiceCuantosDiasEspero()
    {
        // DEF-007: la marca estructurada (evento de auditoría del vencimiento) decide; el motivo solo aporta el plazo.
        var vencida = Venta(EstadoVenta.Cancelada, v =>
        {
            v.MotivoCancelacion = VencimientoSinActividadTexto.MotivoVenta(7);
            v.VencidaSinActividad = true;
        });

        Assert.Equal("Venció sin actividad (7 días)", VentaEstadoUi.Texto(vencida));
        Assert.Equal("Venció sin actividad (7 días)", vencida.VencioSinActividad);
        Assert.Equal("Venció sin actividad (1 día)", VentaEstadoUi.Texto(Venta(EstadoVenta.Cancelada, v =>
        {
            v.MotivoCancelacion = VencimientoSinActividadTexto.MotivoVenta(1);
            v.VencidaSinActividad = true;
        })));
        // La que se canceló a mano sigue diciendo «Cancelada»; una venta vigente nunca dice que venció.
        Assert.Equal("Cancelada", VentaEstadoUi.Texto(Venta(EstadoVenta.Cancelada, v => v.MotivoCancelacion = "Se arrepintió")));
        Assert.Equal("Cancelada", VentaEstadoUi.Texto(Venta(EstadoVenta.Cancelada)));
        Assert.Null(Venta(EstadoVenta.Presupuesto, v =>
        {
            v.MotivoCancelacion = VencimientoSinActividadTexto.MotivoVenta(7);
            v.VencidaSinActividad = true;
        }).VencioSinActividad);
    }

    [Fact]
    public void Estado_UnMotivoManualConElTextoDelVencimiento_NoLaEtiquetaComoVencida()
    {
        // DEF-007: antes bastaba que el motivo empezara con «Venció sin actividad (»; un motivo escrito a mano la etiquetaba.
        var manual = Venta(EstadoVenta.Cancelada, v => v.MotivoCancelacion = VencimientoSinActividadTexto.MotivoVenta(7));

        Assert.Null(manual.VencioSinActividad);
        Assert.Equal("Cancelada", VentaEstadoUi.Texto(manual));
    }

    [Fact]
    public void Estado_VencidaConUnMotivoQueNoTraeElPlazo_DiceSoloQueVencio()
    {
        var vencida = Venta(EstadoVenta.Cancelada, v =>
        {
            v.MotivoCancelacion = "otro texto";
            v.VencidaSinActividad = true;
        });

        Assert.Equal(VencimientoSinActividadTexto.Prefijo, VentaEstadoUi.Texto(vencida));
    }
}
