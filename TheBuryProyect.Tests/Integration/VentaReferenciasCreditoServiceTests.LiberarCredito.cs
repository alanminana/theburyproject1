using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Una venta que se cancela o cambia de forma de pago suelta el crédito reservado que todavía no se confirmó, y la autorización que
/// esperaba deja de estar pendiente. Antes el crédito quedaba vigente, ocupando cupo, y la venta no se podía cobrar.
/// </summary>
public partial class VentaReferenciasCreditoServiceTests
{
    private async Task<int> CrearVentaACreditoAsync(int minimoReferencias = 0)
    {
        await SembrarAsync(minimo: minimoReferencias);
        return (await _svc.CreateAsync(NuevaVenta())).Id;
    }

    private async Task<Venta> GuardarConAsync(int ventaId, TipoPago tipoPago)
    {
        var vm = (await _svc.GetByIdAsync(ventaId))!;
        vm.RowVersion = await FijarRowVersionAsync(ventaId);
        vm.TipoPago = tipoPago;
        await _svc.UpdateAsync(ventaId, vm);
        return await VentaAsync(ventaId);
    }

    private Task<Credito> CreditoAsync(int id) => _ctx.Creditos.AsNoTracking().FirstAsync(c => c.Id == id);

    private Task CambiarCreditoAsync(int id, EstadoCredito estado) =>
        _ctx.Creditos.Where(c => c.Id == id).ExecuteUpdateAsync(s => s.SetProperty(c => c.Estado, estado));

    private async Task<decimal> SaldoVigenteAsync() =>
        (await new CreditoDisponibleService(_ctx, NullLogger<CreditoDisponibleService>.Instance).CalcularDisponibleAsync(_cliente.Id)).SaldoVigente;

    // Cómo quedaban las ventas antes de esta corrección: otro medio de pago con el crédito todavía enlazado y vigente.
    private Task DejarTrabadaAsync(int ventaId) =>
        _ctx.Ventas.Where(v => v.Id == ventaId).ExecuteUpdateAsync(s => s.SetProperty(v => v.TipoPago, TipoPago.Efectivo));

    [Fact]
    public async Task CambiarDeMedio_LiberaElCreditoYSuCupo_YLaVentaSePuedeConfirmar()
    {
        var id = await CrearVentaACreditoAsync();
        var creditoId = (await VentaAsync(id)).CreditoId!.Value;
        Assert.Equal(1_000m, await SaldoVigenteAsync());

        var venta = await GuardarConAsync(id, TipoPago.Efectivo);

        Assert.Equal((TipoPago.Efectivo, EstadoVenta.Cotizacion, (int?)null), (venta.TipoPago, venta.Estado, venta.CreditoId));
        var credito = await CreditoAsync(creditoId);
        Assert.Equal((EstadoCredito.Cancelado, 0m), (credito.Estado, credito.SaldoPendiente));
        Assert.NotNull(credito.FechaFinalizacion);
        Assert.Contains("cambió de forma de pago", credito.Observaciones);
        Assert.Equal(0m, await SaldoVigenteAsync());
        var evento = Assert.Single(_auditoria.Eventos, e => e.Accion == "LiberarCredito");
        Assert.Equal($"Venta:{id}", evento.Entidad);
        Assert.Contains($"Credito={creditoId}; Resultado=liberado; EstadoPrevio=PendienteConfiguracion; Saldo=1000.00", evento.Detalle);

        // El validador real de la confirmación ya no la rechaza por el estado «esperando el crédito».
        new TheBuryProject.Services.Validators.VentaValidator().ValidarEstadoParaConfirmacion(venta);
    }

    [Fact]
    public async Task CambiarDeMedio_ConElPlanConfigurado_LiberaElCreditoYInvalidaSuContrato()
    {
        var id = await CrearVentaACreditoAsync();
        var creditoId = (await VentaAsync(id)).CreditoId!.Value;
        await CambiarCreditoAsync(creditoId, EstadoCredito.Configurado);
        await _ctx.Ventas.Where(v => v.Id == id).ExecuteUpdateAsync(s => s
            .SetProperty(v => v.Estado, EstadoVenta.Presupuesto).SetProperty(v => v.FechaConfiguracionCredito, DateTime.UtcNow));
        var plantilla = new PlantillaContratoCredito
        {
            Nombre = "P", NombreVendedor = "V", DomicilioVendedor = "D", CuitVendedor = "1", CiudadFirma = "C", Jurisdiccion = "J",
            TextoContrato = "c", TextoPagare = "p"
        };
        _ctx.Add(plantilla);
        await _ctx.SaveChangesAsync();
        _ctx.ContratosVentaCredito.Add(new ContratoVentaCredito
        {
            VentaId = id, CreditoId = creditoId, ClienteId = _cliente.Id, PlantillaContratoCreditoId = plantilla.Id, NumeroContrato = "CT-1",
            NumeroPagare = "PG-1", UsuarioGeneracion = "x", TextoContratoSnapshot = "c", TextoPagareSnapshot = "p", DatosSnapshotJson = "{}"
        });
        await _ctx.SaveChangesAsync();

        var venta = await GuardarConAsync(id, TipoPago.Transferencia);

        Assert.Equal((EstadoVenta.Cotizacion, (int?)null, (DateTime?)null), (venta.Estado, venta.CreditoId, venta.FechaConfiguracionCredito));
        Assert.Equal(EstadoCredito.Cancelado, (await CreditoAsync(creditoId)).Estado);
        Assert.False(await _ctx.ContratosVentaCredito.AnyAsync(c => c.VentaId == id));   // si vuelve a crédito, se emite otro
        Assert.True(await _ctx.ContratosVentaCredito.IgnoreQueryFilters().AnyAsync(c => c.VentaId == id && c.IsDeleted));
    }

    [Fact]
    public async Task CambiarDeMedio_ConAutorizacionPendiente_LaCierraYConservaQuienCuandoYPorQue()
    {
        var id = await CrearVentaACreditoAsync(minimoReferencias: 1);
        var antes = await VentaAsync(id);
        Assert.Equal(EstadoAutorizacionVenta.PendienteAutorizacion, antes.EstadoAutorizacion);
        ComoUsuario("cajero.tres", autoriza: false);

        var venta = await GuardarConAsync(id, TipoPago.Efectivo);

        // Ni autorizada ni rechazada: nadie decidió nada, dejó de hacer falta.
        Assert.Equal((false, EstadoAutorizacionVenta.NoRequiere, (string?)null, (string?)null),
            (venta.RequiereAutorizacion, venta.EstadoAutorizacion, venta.UsuarioAutoriza, venta.MotivoRechazo));
        Assert.Equal((antes.RazonesAutorizacionJson, antes.FechaSolicitudAutorizacion), (venta.RazonesAutorizacionJson, venta.FechaSolicitudAutorizacion));
        var detalle = Assert.Single(_auditoria.Eventos, e => e.Accion == "CerrarAutorizacionPendiente").Detalle!;
        Assert.Contains("Causa=la venta cambió de forma de pago", detalle);
        Assert.Contains("Estado=PendienteAutorizacion", detalle);
        Assert.Contains($"Pidio={Creador}", detalle);   // quien la pidió, no quien guarda ahora
        Assert.Contains("Razones=ReferenciasInsuficientes", detalle);
    }

    [Fact]
    public async Task CambiarDeMedio_ConLaAutorizacionYaDada_NoLaBorra_PeroNoValeParaElCreditoSiguiente()
    {
        var id = await CrearVentaACreditoAsync(minimoReferencias: 1);
        ComoUsuario(Autorizador, autoriza: true);
        await _svc.AutorizarVentaAsync(id, Autorizador, "Lo conozco", Refs);
        ComoUsuario(Creador, autoriza: true);

        var enEfectivo = await GuardarConAsync(id, TipoPago.Efectivo);
        Assert.Equal((EstadoAutorizacionVenta.Autorizada, Autorizador), (enEfectivo.EstadoAutorizacion, enEfectivo.UsuarioAutoriza));
        Assert.DoesNotContain(_auditoria.Eventos, e => e.Accion == "CerrarAutorizacionPendiente");

        var otraVezACredito = await GuardarConAsync(id, TipoPago.CreditoPersonal);

        Assert.NotNull(otraVezACredito.CreditoId);
        Assert.Equal(EstadoVenta.PendienteFinanciacion, otraVezACredito.Estado);
        Assert.Equal((EstadoAutorizacionVenta.PendienteAutorizacion, (string?)null), (otraVezACredito.EstadoAutorizacion, otraVezACredito.UsuarioAutoriza));
        Assert.False(VentaAutorizacionReferencias.ReferenciasAutorizadas(otraVezACredito.RazonesAutorizacionJson));
        Assert.Contains($"autorizó {Autorizador}", Assert.Single(_auditoria.Eventos, e => e.Accion == "RetirarAutorizacionAnterior").Detalle);
    }

    // Con las referencias ya cargadas el crédito nuevo no pide autorización: la vieja no puede quedar guardada por si vuelven a faltar.
    [Fact]
    public async Task VolverACredito_SinNecesitarAutorizacion_NoDejaGuardadaLaDelCreditoAnterior()
    {
        var id = await CrearVentaACreditoAsync(minimoReferencias: 1);
        ComoUsuario(Autorizador, autoriza: true);
        await _svc.AutorizarVentaAsync(id, Autorizador, "Lo conozco", Refs);
        ComoUsuario(Creador, autoriza: true);
        await GuardarConAsync(id, TipoPago.Efectivo);
        await AgregarReferenciaAsync(EstadoVerificacionReferencia.Verificada);

        var venta = await GuardarConAsync(id, TipoPago.CreditoPersonal);

        Assert.NotNull(venta.CreditoId);
        Assert.Equal((false, EstadoAutorizacionVenta.NoRequiere, (string?)null, (string?)null, (string?)null),
            (venta.RequiereAutorizacion, venta.EstadoAutorizacion, venta.RazonesAutorizacionJson, venta.UsuarioAutoriza, venta.MotivoAutorizacion));
    }

    [Theory]
    [InlineData(EstadoCredito.Aprobado)]
    [InlineData(EstadoCredito.Generado)]
    [InlineData(EstadoCredito.Activo)]
    [InlineData(EstadoCredito.Finalizado)]
    public async Task CambiarDeMedio_ConElCreditoYaConfirmado_SeRechazaSinTocarNada(EstadoCredito estado)
    {
        var id = await CrearVentaACreditoAsync();
        var creditoId = (await VentaAsync(id)).CreditoId!.Value;
        await CambiarCreditoAsync(creditoId, estado);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => GuardarConAsync(id, TipoPago.Efectivo));

        Assert.Contains("ya está confirmado", error.Message);
        await AsegurarSinCambiosAsync(id, creditoId, estado);
    }

    [Fact]
    public async Task CambiarDeMedio_ConUnAnticipoCobrado_SeRechazaSinTocarNada()
    {
        var id = await CrearVentaACreditoAsync();
        var creditoId = (await VentaAsync(id)).CreditoId!.Value;
        await CobrarAnticipoAsync(id, creditoId);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => GuardarConAsync(id, TipoPago.Efectivo));

        Assert.Contains("No se puede cambiar la forma de pago de la venta", error.Message);
        Assert.Contains("anticipo cobrado", error.Message);
        await AsegurarSinCambiosAsync(id, creditoId, EstadoCredito.PendienteConfiguracion);
    }

    private async Task CobrarAnticipoAsync(int ventaId, int creditoId)
    {
        _ctx.MovimientosCaja.Add(new MovimientoCaja
        {
            AperturaCajaId = await _ctx.AperturasCaja.Select(a => a.Id).FirstAsync(), Tipo = TipoMovimientoCaja.Ingreso,
            Concepto = ConceptoMovimientoCaja.AnticipoCredito, Monto = 200m, VentaId = ventaId, ReferenciaId = creditoId, Descripcion = "Anticipo", Usuario = "x"
        });
        await _ctx.SaveChangesAsync();
    }

    private async Task AsegurarSinCambiosAsync(int ventaId, int creditoId, EstadoCredito estadoCredito)
    {
        _ctx.ChangeTracker.Clear();
        var venta = await VentaAsync(ventaId);
        Assert.Equal((TipoPago.CreditoPersonal, EstadoVenta.PendienteFinanciacion, (int?)creditoId), (venta.TipoPago, venta.Estado, venta.CreditoId));
        Assert.Equal((estadoCredito, 1_000m), ((await CreditoAsync(creditoId)).Estado, (await CreditoAsync(creditoId)).SaldoPendiente));
    }

    [Fact]
    public async Task CambiarDeMedio_SiOtraVentaVigenteUsaElMismoCredito_SoloLoDesvincula()
    {
        var id = await CrearVentaACreditoAsync();
        var creditoId = (await VentaAsync(id)).CreditoId!.Value;
        var otra = await _svc.CreateAsync(NuevaVenta());
        await _ctx.Ventas.Where(v => v.Id == otra.Id).ExecuteUpdateAsync(s => s.SetProperty(v => v.CreditoId, creditoId));

        var venta = await GuardarConAsync(id, TipoPago.Efectivo);

        Assert.Null(venta.CreditoId);
        Assert.Equal((EstadoCredito.PendienteConfiguracion, 1_000m), ((await CreditoAsync(creditoId)).Estado, (await CreditoAsync(creditoId)).SaldoPendiente));
        Assert.Equal(creditoId, (await VentaAsync(otra.Id)).CreditoId);
        Assert.Contains("lo usa otra venta", Assert.Single(_auditoria.Eventos, e => e.Accion == "LiberarCredito").Detalle);
    }

    [Fact]
    public async Task GuardarSinCambiarDeMedio_NoTocaElCredito()
    {
        var id = await CrearVentaACreditoAsync();
        var creditoId = (await VentaAsync(id)).CreditoId!.Value;

        await GuardarConAsync(id, TipoPago.CreditoPersonal);

        await AsegurarSinCambiosAsync(id, creditoId, EstadoCredito.PendienteConfiguracion);
        Assert.DoesNotContain(_auditoria.Eventos, e => e.Accion is "LiberarCredito" or "RetirarAutorizacionAnterior");
    }

    // La autorización de una venta sin crédito no la abrió un crédito: guardarla o cambiarla entre otros medios no la resuelve.
    [Fact]
    public async Task CambiarEntreOtrosMedios_NoCierraUnaAutorizacionAjenaAlCredito()
    {
        await SembrarAsync(minimo: 0);
        var vm = NuevaVenta();
        vm.TipoPago = TipoPago.Efectivo;
        var id = (await _svc.CreateAsync(vm)).Id;
        await _ctx.Ventas.Where(v => v.Id == id).ExecuteUpdateAsync(s => s
            .SetProperty(v => v.RequiereAutorizacion, true).SetProperty(v => v.EstadoAutorizacion, EstadoAutorizacionVenta.PendienteAutorizacion));

        var venta = await GuardarConAsync(id, TipoPago.Transferencia);

        Assert.Equal((true, EstadoAutorizacionVenta.PendienteAutorizacion), (venta.RequiereAutorizacion, venta.EstadoAutorizacion));
    }

    // La forma de pago no cambia: un crédito que no se puede liberar no se toca ni impide guardar la venta.
    [Theory]
    [InlineData(EstadoCredito.Activo, false)]
    [InlineData(EstadoCredito.Generado, false)]
    [InlineData(EstadoCredito.PendienteConfiguracion, true)]
    public async Task VentaTrabada_ConElCreditoConfirmadoOConAnticipo_SeGuardaSinTocarlo(EstadoCredito estado, bool conAnticipo)
    {
        var id = await CrearVentaACreditoAsync();
        var creditoId = (await VentaAsync(id)).CreditoId!.Value;
        await DejarTrabadaAsync(id);
        await CambiarCreditoAsync(creditoId, estado);
        if (conAnticipo)
            await CobrarAnticipoAsync(id, creditoId);

        var venta = await GuardarConAsync(id, TipoPago.Efectivo);

        Assert.Equal((TipoPago.Efectivo, (int?)creditoId), (venta.TipoPago, venta.CreditoId));
        Assert.Equal((estado, 1_000m), ((await CreditoAsync(creditoId)).Estado, (await CreditoAsync(creditoId)).SaldoPendiente));
        Assert.DoesNotContain(_auditoria.Eventos, e => e.Accion == "LiberarCredito");
    }

    [Fact]
    public async Task VentaTrabada_AlGuardarlaDeNuevo_SueltaSuCredito()
    {
        var id = await CrearVentaACreditoAsync();
        var creditoId = (await VentaAsync(id)).CreditoId!.Value;
        await DejarTrabadaAsync(id);

        var venta = await GuardarConAsync(id, TipoPago.Efectivo);

        Assert.Equal((EstadoVenta.Cotizacion, (int?)null), (venta.Estado, venta.CreditoId));
        Assert.Equal(EstadoCredito.Cancelado, (await CreditoAsync(creditoId)).Estado);
    }

    [Theory]
    [InlineData(EstadoCredito.PendienteConfiguracion, true)]
    [InlineData(EstadoCredito.Configurado, true)]
    [InlineData(EstadoCredito.Activo, false)]   // ya desembolsado: no se toca
    public async Task Cancelar_UnaVentaConOtroMedio_LiberaElCreditoSoloSiNoEstabaConfirmado(EstadoCredito estado, bool seLibera)
    {
        var id = await CrearVentaACreditoAsync();
        var creditoId = (await VentaAsync(id)).CreditoId!.Value;
        await DejarTrabadaAsync(id);
        await CambiarCreditoAsync(creditoId, estado);
        _ctx.ChangeTracker.Clear();

        await _svc.CancelarVentaAsync(id, "Se arrepintió");

        _ctx.ChangeTracker.Clear();
        var venta = await VentaAsync(id);
        Assert.Equal(EstadoVenta.Cancelada, venta.Estado);
        Assert.Equal(seLibera ? null : creditoId, venta.CreditoId);
        Assert.Equal(seLibera ? EstadoCredito.Cancelado : estado, (await CreditoAsync(creditoId)).Estado);
        Assert.Equal(seLibera ? 0m : 1_000m, await SaldoVigenteAsync());
    }

    [Fact]
    public async Task Cancelar_ConAutorizacionPendiente_LaCierraConSuRegistro()
    {
        var id = await CrearVentaACreditoAsync(minimoReferencias: 1);
        var razones = (await VentaAsync(id)).RazonesAutorizacionJson;
        _ctx.ChangeTracker.Clear();

        await _svc.CancelarVentaAsync(id, "Se arrepintió");

        _ctx.ChangeTracker.Clear();
        var venta = await VentaAsync(id);
        Assert.Equal((EstadoVenta.Cancelada, false, EstadoAutorizacionVenta.NoRequiere), (venta.Estado, venta.RequiereAutorizacion, venta.EstadoAutorizacion));
        Assert.Equal(razones, venta.RazonesAutorizacionJson);
        Assert.Contains("Causa=se canceló la venta", Assert.Single(_auditoria.Eventos, e => e.Accion == "CerrarAutorizacionPendiente").Detalle);
    }

    // ============================================================================================
    // Vencimiento sin actividad (CRE-UX-01) sobre ventas creadas por el camino real, con la caja abierta. La guardia vieja
    // (AperturaCajaId nulo) dejaba afuera justamente a estas: si vuelve, estas pruebas fallan.
    // ============================================================================================

    private BorradorCreditoVencimientoService Vencimiento() =>
        new(_ctx, _svc, NullLogger<BorradorCreditoVencimientoService>.Instance, _auditoria);

    // El camino real sella la venta y su crédito con la hora de ahora: se los envejece con ExecuteUpdate.
    private async Task EnvejecerAsync(int ventaId, int creditoId, DateTime cuando)
    {
        await _ctx.Ventas.Where(v => v.Id == ventaId).ExecuteUpdateAsync(s => s
            .SetProperty(v => v.CreatedAt, cuando).SetProperty(v => v.UpdatedAt, (DateTime?)null));
        await _ctx.Ventas.Where(v => v.Id == ventaId && v.FechaSolicitudAutorizacion != null)
            .ExecuteUpdateAsync(s => s.SetProperty(v => v.FechaSolicitudAutorizacion, cuando));
        await _ctx.Creditos.Where(c => c.Id == creditoId).ExecuteUpdateAsync(s => s
            .SetProperty(c => c.CreatedAt, cuando).SetProperty(c => c.UpdatedAt, (DateTime?)null));
        _ctx.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Vencimiento_VentaCreadaConLaCajaAbierta_VenceYLiberaElCupo()
    {
        var id = await CrearVentaACreditoAsync();
        var creada = await VentaAsync(id);
        Assert.NotNull(creada.AperturaCajaId);
        var creditoId = creada.CreditoId!.Value;
        await EnvejecerAsync(id, creditoId, DateTime.UtcNow.AddDays(-8));
        Assert.Equal(1_000m, await SaldoVigenteAsync());

        var resultado = await Vencimiento().VencerBorradoresAsync(DateTime.UtcNow);

        Assert.Equal(new[] { id }, resultado.VentasVencidasIds);
        _ctx.ChangeTracker.Clear();
        var venta = await VentaAsync(id);
        Assert.Equal((EstadoVenta.Cancelada, (int?)null), (venta.Estado, venta.CreditoId));
        Assert.StartsWith("Venció sin actividad (7 días)", venta.MotivoCancelacion);
        var credito = await CreditoAsync(creditoId);
        Assert.Equal((EstadoCredito.Cancelado, 0m), (credito.Estado, credito.SaldoPendiente));
        Assert.Equal(0m, await SaldoVigenteAsync());
        var evento = Assert.Single(_auditoria.Eventos, e => e.Accion == "VencimientoSinActividad");
        Assert.Equal($"Venta:{id}", evento.Entidad);
        Assert.Contains("Caso=BorradorSinPlan", evento.Detalle);
        Assert.Contains("AutorizacionCerrada=no", evento.Detalle);
    }

    [Fact]
    public async Task Vencimiento_ConLaAutorizacionPendiente_LaCierraYLoDejaAuditado()
    {
        var id = await CrearVentaACreditoAsync(minimoReferencias: 1);
        var creada = await VentaAsync(id);
        Assert.Equal(EstadoAutorizacionVenta.PendienteAutorizacion, creada.EstadoAutorizacion);
        await EnvejecerAsync(id, creada.CreditoId!.Value, DateTime.UtcNow.AddDays(-10));
        var fila = Assert.Single((await Vencimiento().SimularAsync(DateTime.UtcNow)).Filas);
        Assert.Equal((ResultadoVencimientoCredito.Venceria, true), (fila.Resultado, fila.CierraAutorizacion));

        await Vencimiento().VencerBorradoresAsync(DateTime.UtcNow);

        _ctx.ChangeTracker.Clear();
        var venta = await VentaAsync(id);
        Assert.Equal((EstadoVenta.Cancelada, false, EstadoAutorizacionVenta.NoRequiere),
            (venta.Estado, venta.RequiereAutorizacion, venta.EstadoAutorizacion));
        Assert.Contains("Causa=se canceló la venta", Assert.Single(_auditoria.Eventos, e => e.Accion == "CerrarAutorizacionPendiente").Detalle);
        Assert.Contains("AutorizacionCerrada=si", Assert.Single(_auditoria.Eventos, e => e.Accion == "VencimientoSinActividad").Detalle);
    }

    [Fact]
    public async Task Vencimiento_AutorizacionPedidaHacePoco_CuentaComoMovimiento()
    {
        var id = await CrearVentaACreditoAsync(minimoReferencias: 1);
        var creditoId = (await VentaAsync(id)).CreditoId!.Value;
        await EnvejecerAsync(id, creditoId, DateTime.UtcNow.AddDays(-10));
        await _ctx.Ventas.Where(v => v.Id == id).ExecuteUpdateAsync(s => s.SetProperty(v => v.FechaSolicitudAutorizacion, DateTime.UtcNow.AddDays(-2)));

        var fila = Assert.Single((await Vencimiento().SimularAsync(DateTime.UtcNow)).Filas);
        var resultado = await Vencimiento().VencerBorradoresAsync(DateTime.UtcNow);

        Assert.Equal((ResultadoVencimientoCredito.NoVence, "RECIENTE", 2), (fila.Resultado, fila.Codigo, fila.DiasSinActividad));
        Assert.Empty(resultado.CreditosLiberadosIds);
        await AsegurarSinCambiosAsync(id, creditoId, EstadoCredito.PendienteConfiguracion);
    }

    // ============================================================================================
    // Eliminar una venta sin confirmar suelta su crédito con la misma regla que cancelarla (#431).
    // ============================================================================================

    private async Task<(int VentaId, int CreditoId)> VentaConPlanSinConfirmarAsync(int minimoReferencias = 0, EstadoCredito estado = EstadoCredito.Configurado)
    {
        var id = await CrearVentaACreditoAsync(minimoReferencias);
        var creditoId = (await VentaAsync(id)).CreditoId!.Value;
        await CambiarCreditoAsync(creditoId, estado);
        await _ctx.Ventas.Where(v => v.Id == id).ExecuteUpdateAsync(s => s
            .SetProperty(v => v.Estado, EstadoVenta.Presupuesto).SetProperty(v => v.FechaConfiguracionCredito, DateTime.UtcNow));
        _ctx.ChangeTracker.Clear();
        return (id, creditoId);
    }

    [Fact]
    public async Task Eliminar_VentaConElPlanSinConfirmar_LiberaElCreditoSuCupoYLaAutorizacion()
    {
        var (id, creditoId) = await VentaConPlanSinConfirmarAsync(minimoReferencias: 1);
        Assert.Equal(1_000m, await SaldoVigenteAsync());

        Assert.True(await _svc.DeleteAsync(id));

        _ctx.ChangeTracker.Clear();
        var venta = await VentaAsync(id);
        Assert.Equal((true, (int?)null, EstadoAutorizacionVenta.NoRequiere), (venta.IsDeleted, venta.CreditoId, venta.EstadoAutorizacion));
        var credito = await CreditoAsync(creditoId);
        Assert.Equal((EstadoCredito.Cancelado, 0m), (credito.Estado, credito.SaldoPendiente));
        Assert.Contains($"se eliminó la venta {venta.Numero}", credito.Observaciones);
        Assert.Equal(0m, await SaldoVigenteAsync());
        var liberar = Assert.Single(_auditoria.Eventos, e => e.Accion == "LiberarCredito");
        Assert.Equal($"Venta:{id}", liberar.Entidad);
        Assert.Contains($"Credito={creditoId}; Resultado=liberado; EstadoPrevio=Configurado", liberar.Detalle);
        Assert.Contains("Causa=se eliminó la venta", Assert.Single(_auditoria.Eventos, e => e.Accion == "CerrarAutorizacionPendiente").Detalle);
    }

    [Fact]
    public async Task Eliminar_VentaTrabadaConOtroMedio_SueltaSuCredito()
    {
        var id = await CrearVentaACreditoAsync();
        var creditoId = (await VentaAsync(id)).CreditoId!.Value;
        await _ctx.Ventas.Where(v => v.Id == id).ExecuteUpdateAsync(s => s
            .SetProperty(v => v.TipoPago, TipoPago.Efectivo).SetProperty(v => v.Estado, EstadoVenta.Cotizacion));
        _ctx.ChangeTracker.Clear();

        Assert.True(await _svc.DeleteAsync(id));

        _ctx.ChangeTracker.Clear();
        Assert.Equal(EstadoCredito.Cancelado, (await CreditoAsync(creditoId)).Estado);
        Assert.Equal(0m, await SaldoVigenteAsync());
    }

    [Theory]
    [InlineData(EstadoCredito.Generado)]
    [InlineData(EstadoCredito.Activo)]
    public async Task Eliminar_ConElCreditoYaConfirmado_SeRechazaSinTocarNada(EstadoCredito estado)
    {
        var (id, creditoId) = await VentaConPlanSinConfirmarAsync(estado: estado);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => _svc.DeleteAsync(id));

        Assert.Contains("ya está confirmado", error.Message);
        _ctx.ChangeTracker.Clear();
        var venta = await VentaAsync(id);
        Assert.Equal((false, (int?)creditoId), (venta.IsDeleted, venta.CreditoId));
        Assert.Equal((estado, 1_000m), ((await CreditoAsync(creditoId)).Estado, (await CreditoAsync(creditoId)).SaldoPendiente));
        Assert.DoesNotContain(_auditoria.Eventos, e => e.Accion == "LiberarCredito");
    }

    [Fact]
    public async Task Eliminar_ConUnAnticipoCobrado_SeRechazaSinTocarNada()
    {
        var (id, creditoId) = await VentaConPlanSinConfirmarAsync();
        await CobrarAnticipoAsync(id, creditoId);
        _ctx.ChangeTracker.Clear();

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => _svc.DeleteAsync(id));

        Assert.Contains("No se puede eliminar la venta", error.Message);
        _ctx.ChangeTracker.Clear();
        Assert.False((await VentaAsync(id)).IsDeleted);
        Assert.Equal(EstadoCredito.Configurado, (await CreditoAsync(creditoId)).Estado);
    }
}
