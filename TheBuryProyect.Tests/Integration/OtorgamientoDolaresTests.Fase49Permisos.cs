using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Moneda;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Fase 4.9 (C-15 ajustada): quien configura un crédito en dólares (con creditos.otorgardolarizado) autoriza sus condiciones; quien confirma
/// (el cajero) ya no necesita el permiso mientras la huella de las condiciones siga siendo la autorizada. Cualquier cambio posterior de importes,
/// cantidades, plan o cotización invalida la autorización; un registro incompleto no se acepta; sin registro rige la regla anterior.
/// </summary>
public sealed partial class OtorgamientoDolaresTests
{
    [Fact]
    public async Task C15_ConfigurarEnDolares_RegistraQuienAutorizo_YLaHuellaDeLasCondiciones()
    {
        var v = await ConfiguradaEnDolaresAsync();

        var credito = await CreditoAsync(v.CreditoId);
        Assert.Equal("super.admin", credito.AutorizacionDolaresPor);
        Assert.False(string.IsNullOrWhiteSpace(credito.AutorizacionDolaresUserId));
        Assert.NotNull(credito.AutorizacionDolaresUtc);
        Assert.Matches("^[0-9a-f]{64}$", credito.AutorizacionDolaresHuella!);
    }

    [Fact]
    public async Task C15_ConAutorizacionRegistrada_ElCajeroSinElPermisoConfirma_YSeGeneranLasCuotas()
    {
        var v = await ConfiguradaEnDolaresAsync();
        ComoUsuario("cajero", superAdmin: false);
        Assert.DoesNotContain("creditos.otorgardolarizado", _usuario.Permisos);

        Assert.True(await _ventas.ConfirmarVentaCreditoAsync(v.VentaId));

        var credito = await CreditoAsync(v.CreditoId);
        Assert.Equal(EstadoCredito.Generado, credito.Estado);
        Assert.NotEmpty(credito.Cuotas);
        Assert.Equal(EstadoVenta.Confirmada, (await VentaAsync(v.VentaId)).Estado);
    }

    [Fact]
    public async Task C15_SiCambiaLaVentaDespuesDeAutorizar_LaAutorizacionQuedaInvalidada_YNoSeConfirmaNada()
    {
        var v = await ConfiguradaEnDolaresAsync();
        // Cambio posterior a la autorización: una unidad más en la línea (importes y cantidades).
        await _ctx.Database.ExecuteSqlRawAsync(
            "UPDATE VentaDetalles SET Cantidad = Cantidad + 1 WHERE VentaId = {0}", v.VentaId);
        ComoUsuario("cajero", superAdmin: false);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _ventas.ConfirmarVentaCreditoAsync(v.VentaId));
        Assert.Equal(VentaService.MensajeAutorizacionDolaresInvalidada, ex.Message);
        await AssertSinOtorgarAsync(v);
    }

    [Fact]
    public async Task C15_SiCambiaElTotalDeLaVenta_TampocoAlcanzaConTenerElPermiso()
    {
        var v = await ConfiguradaEnDolaresAsync();
        await _ctx.Database.ExecuteSqlRawAsync("UPDATE Ventas SET Total = Total + 1 WHERE Id = {0}", v.VentaId);
        ComoUsuario("gerente", superAdmin: false);
        _usuario.Permisos.Add("creditos.otorgardolarizado");

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _ventas.ConfirmarVentaCreditoAsync(v.VentaId));
        Assert.Equal(VentaService.MensajeAutorizacionDolaresInvalidada, ex.Message);
        await AssertSinOtorgarAsync(v);
    }

    [Fact]
    public async Task C15_SiCambianLasCondicionesDelPlanEnDolares_LaAutorizacionQuedaInvalidada()
    {
        var v = await ConfiguradaEnDolaresAsync(cuotas: 4);
        var plan = _ctx.ConfiguracionCreditoPersonalCuotas.Single(p => p.CantidadCuotas == 4);
        plan.TasaMensualUsd = 12m;
        _ctx.SaveChanges();
        _ctx.ChangeTracker.Clear();
        ComoUsuario("cajero", superAdmin: false);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _ventas.ConfirmarVentaCreditoAsync(v.VentaId));
        Assert.Equal(VentaService.MensajeAutorizacionDolaresInvalidada, ex.Message);
        await AssertSinOtorgarAsync(v);
    }

    [Fact]
    public async Task C15_RegistroDeAutorizacionIncompleto_SeRechaza_AunqueQuienConfirmaTengaElPermiso()
    {
        var v = await ConfiguradaEnDolaresAsync();
        await _ctx.Database.ExecuteSqlRawAsync("UPDATE Creditos SET AutorizacionDolaresHuella = NULL WHERE Id = {0}", v.CreditoId);
        ComoUsuario("super.admin", superAdmin: true);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _ventas.ConfirmarVentaCreditoAsync(v.VentaId));
        Assert.Equal(VentaService.MensajeAutorizacionDolaresInvalidada, ex.Message);
        await AssertSinOtorgarAsync(v);
    }

    [Fact]
    public async Task C15_SinAutorizacionRegistrada_RigeLaReglaAnterior_ConElPermisoSeConfirma()
    {
        var v = await ConfiguradaEnDolaresAsync();
        await BorrarAutorizacionRegistradaAsync(v.CreditoId);
        ComoUsuario("gerente", superAdmin: false);
        _usuario.Permisos.Add("creditos.otorgardolarizado");

        Assert.True(await _ventas.ConfirmarVentaCreditoAsync(v.VentaId));
        Assert.Equal(EstadoCredito.Generado, (await CreditoAsync(v.CreditoId)).Estado);
    }

    [Fact]
    public async Task C15_ConAutorizacionRegistrada_LaHabilitacionGlobalYLaCompuertaSeRevalidan()
    {
        var v = await ConfiguradaEnDolaresAsync();
        ComoUsuario("cajero", superAdmin: false);

        HabilitarDolares(planes: [], global: false);
        var global = await Assert.ThrowsAsync<CreditoDolarizadoNoHabilitadoException>(() => _ventas.ConfirmarVentaCreditoAsync(v.VentaId));
        Assert.Equal(PermisoCreditosDolares.MotivoGlobalDeshabilitado, global.Message);

        HabilitarDolares(planes: [], global: true);
        _compuerta.Abierta = false;
        await Assert.ThrowsAsync<CreditoDolarizadoNoHabilitadoException>(() => _ventas.ConfirmarVentaCreditoAsync(v.VentaId));
        await AssertSinOtorgarAsync(v);
    }

    [Fact]
    public async Task C15_ConAutorizacionRegistrada_SiLaCotizacionCambio_NoSeConfirma()
    {
        var v = await ConfiguradaEnDolaresAsync();
        ComoUsuario("cajero", superAdmin: false);
        _cotizaciones.Publicar(Cotizacion + 50m);

        await Assert.ThrowsAsync<CotizacionCambioDuranteOtorgamientoException>(() => _ventas.ConfirmarVentaCreditoAsync(v.VentaId));
        await AssertSinOtorgarAsync(v);
    }

    [Fact]
    public void Huella_EsEstable_YCambiaConElClienteLasLineasYElPlan_PeroNoConElEstadoNiLaCaja()
    {
        var venta = new TheBuryProject.Models.Entities.Venta
        {
            Id = 7, ClienteId = 3, TipoPago = TipoPago.CreditoPersonal, Subtotal = 100m, IVA = 21m, Total = 121m, CreditoId = 9
        };
        venta.Detalles.Add(new TheBuryProject.Models.Entities.VentaDetalle { ProductoId = 5, Cantidad = 1, PrecioUnitario = 100m, Subtotal = 100m });
        var credito = new TheBuryProject.Models.Entities.Credito { Id = 9, ClienteId = 3, CantidadCuotas = 3, TasaInteres = 6m, MontoAprobado = 121m };
        var plan = new CondicionesPlanDolares(1, 3, 6m, 10_000m, true);
        var base0 = VentaHuellaCondiciones.Calcular(venta, credito, plan);

        venta.Estado = EstadoVenta.Confirmada;
        venta.AperturaCajaId = 44;
        venta.UsuarioSolicita = "otro";
        credito.Estado = EstadoCredito.Generado;
        Assert.Equal(base0, VentaHuellaCondiciones.Calcular(venta, credito, plan));

        Assert.NotEqual(base0, VentaHuellaCondiciones.Calcular(venta, credito, plan with { TasaMensualUsd = 7m }));
        Assert.NotEqual(base0, VentaHuellaCondiciones.Calcular(venta, credito, null));
        venta.ClienteId = 4;
        Assert.NotEqual(base0, VentaHuellaCondiciones.Calcular(venta, credito, plan));
        venta.ClienteId = 3;
        venta.Detalles.First().Cantidad = 2;
        Assert.NotEqual(base0, VentaHuellaCondiciones.Calcular(venta, credito, plan));
    }

    // ---- aviso anticipado (pantalla de confirmación): solo lectura; la validación real sigue siendo la de ConfirmarVentaCreditoAsync ----

    [Fact]
    public async Task AvisoAnticipado_ConLaAutorizacionVigente_NoHayAviso()
    {
        var v = await ConfiguradaEnDolaresAsync();
        ComoUsuario("cajero", superAdmin: false);

        Assert.Null(await _ventas.MotivoAutorizacionDolaresInvalidadaAsync(v.VentaId));
        await AssertSinOtorgarAsync(v);   // consultar no otorga nada
    }

    [Fact]
    public async Task AvisoAnticipado_SiCambiaLaVenta_AvisaLoMismoQueRechazaLaConfirmacion_YSiVuelveAlOriginalDejaDeAvisar()
    {
        var v = await ConfiguradaEnDolaresAsync();
        await _ctx.Database.ExecuteSqlRawAsync("UPDATE Ventas SET Total = Total + 1 WHERE Id = {0}", v.VentaId);
        _ctx.ChangeTracker.Clear();
        ComoUsuario("cajero", superAdmin: false);

        var aviso = await _ventas.MotivoAutorizacionDolaresInvalidadaAsync(v.VentaId);
        Assert.Equal(VentaService.MensajeAutorizacionDolaresInvalidada, aviso);
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _ventas.ConfirmarVentaCreditoAsync(v.VentaId));
        Assert.Equal(aviso, ex.Message);

        // La huella es de contenido, no una versión: si las condiciones vuelven a las autorizadas, la autorización vuelve a valer.
        await _ctx.Database.ExecuteSqlRawAsync("UPDATE Ventas SET Total = Total - 1 WHERE Id = {0}", v.VentaId);
        _ctx.ChangeTracker.Clear();
        Assert.Null(await _ventas.MotivoAutorizacionDolaresInvalidadaAsync(v.VentaId));
    }

    [Fact]
    public async Task AvisoAnticipado_SiCambiaElPlanEnDolares_Avisa()
    {
        var v = await ConfiguradaEnDolaresAsync(cuotas: 4);
        var plan = _ctx.ConfiguracionCreditoPersonalCuotas.Single(p => p.CantidadCuotas == 4);
        plan.TasaMensualUsd = 12m;
        _ctx.SaveChanges();
        _ctx.ChangeTracker.Clear();

        Assert.Equal(VentaService.MensajeAutorizacionDolaresInvalidada, await _ventas.MotivoAutorizacionDolaresInvalidadaAsync(v.VentaId));
    }

    [Fact]
    public async Task AvisoAnticipado_RegistroIncompleto_Avisa_YSinRegistro_NoOpina()
    {
        var v = await ConfiguradaEnDolaresAsync();
        await _ctx.Database.ExecuteSqlRawAsync("UPDATE Creditos SET AutorizacionDolaresHuella = NULL WHERE Id = {0}", v.CreditoId);
        Assert.Equal(VentaService.MensajeAutorizacionDolaresInvalidada, await _ventas.MotivoAutorizacionDolaresInvalidadaAsync(v.VentaId));

        // Sin ningún registro (crédito anterior a la regla) no hay autorización que invalidar: rige la regla anterior al confirmar.
        await BorrarAutorizacionRegistradaAsync(v.CreditoId);
        Assert.Null(await _ventas.MotivoAutorizacionDolaresInvalidadaAsync(v.VentaId));
    }

    private async Task BorrarAutorizacionRegistradaAsync(int creditoId)
    {
        await _ctx.Database.ExecuteSqlRawAsync(
            "UPDATE Creditos SET AutorizacionDolaresPor = NULL, AutorizacionDolaresUserId = NULL, AutorizacionDolaresUtc = NULL, " +
            "AutorizacionDolaresHuella = NULL WHERE Id = {0}", creditoId);
        _ctx.ChangeTracker.Clear();
    }

    private async Task AssertSinOtorgarAsync((int VentaId, int CreditoId, decimal Total) v)
    {
        var credito = await CreditoAsync(v.CreditoId);
        Assert.Equal(EstadoCredito.Configurado, credito.Estado);
        Assert.Empty(credito.Cuotas);
        Assert.NotEqual(EstadoVenta.Confirmada, (await VentaAsync(v.VentaId)).Estado);
    }
}
