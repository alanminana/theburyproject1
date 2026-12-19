using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Documentos;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Moneda;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Fase 4.5: permiso específico (C-15), habilitación global y por plan, continuidad de los cobros al deshabilitar, documentos de prueba (C-12) y la
/// identificación de la cotización de los equivalentes. Con los servicios reales sobre SQLite; solo la compuerta es un doble.
/// </summary>
public sealed partial class OtorgamientoDolaresTests
{
    // ---------------------------------------------------------------- permiso específico

    [Fact]
    public async Task Permiso_SinCreditosOtorgarDolarizado_NoSeOtorga_YConElPermisoSi_AunqueNoSeaSuperAdmin()
    {
        await SembrarAsync();
        var v = await NuevaVentaAsync();
        ComoUsuario("vendedor", superAdmin: false);

        var ex = await Assert.ThrowsAsync<CreditoDolarizadoNoHabilitadoException>(() =>
            _creditos.ConfigurarCreditoAsync(Comando(v.VentaId, v.CreditoId, v.Total, ModalidadCredito.Dolares)));
        Assert.Equal(PermisoCreditosDolares.MotivoSinPermiso, ex.Message);
        Assert.Equal(ModalidadCredito.PesosFijos, (await CreditoAsync(v.CreditoId)).Modalidad);

        _usuario.Permisos.Add("creditos.otorgardolarizado");
        await _creditos.ConfigurarCreditoAsync(Comando(v.VentaId, v.CreditoId, v.Total, ModalidadCredito.Dolares));
        Assert.Equal(ModalidadCredito.Dolares, (await CreditoAsync(v.CreditoId)).Modalidad);
    }

    // Fase 4.9 (C-15 ajustada): solo un crédito SIN autorización registrada (configurado antes de la regla) sigue exigiendo el permiso a quien
    // confirma. Con la autorización registrada, ver OtorgamientoDolaresTests.Fase49Permisos.
    [Fact]
    public async Task Permiso_SinAutorizacionRegistrada_ConfirmarElOtorgamientoTambienLoExige()
    {
        var v = await ConfiguradaEnDolaresAsync();
        await BorrarAutorizacionRegistradaAsync(v.CreditoId);
        ComoUsuario("cajero", superAdmin: false);

        await Assert.ThrowsAsync<CreditoDolarizadoNoHabilitadoException>(() => _ventas.ConfirmarVentaCreditoAsync(v.VentaId));

        _ctx.ChangeTracker.Clear();
        Assert.Empty(await _ctx.Cuotas.ConCreditosEnDolares().AsNoTracking().Where(c => c.CreditoId == v.CreditoId).ToListAsync());
    }

    // ---------------------------------------------------------------- habilitación global y por plan

    [Fact]
    public async Task Plan_SinDolaresHabilitados_NoSeOtorgaConEseNumeroDeCuotas_ConOtroSi()
    {
        await SembrarAsync();
        var plan6 = _ctx.ConfiguracionCreditoPersonalCuotas.Single(p => p.CantidadCuotas == 6);
        plan6.PermiteDolares = false;
        _ctx.SaveChanges();
        _ctx.ChangeTracker.Clear();
        var v = await NuevaVentaAsync();

        var ex = await Assert.ThrowsAsync<CreditoDolarizadoNoHabilitadoException>(() =>
            _creditos.ConfigurarCreditoAsync(Comando(v.VentaId, v.CreditoId, v.Total, ModalidadCredito.Dolares, cuotas: 6)));
        Assert.Equal(PermisoCreditosDolares.MotivoPlanNoHabilitado(6), ex.Message);

        await _creditos.ConfigurarCreditoAsync(Comando(v.VentaId, v.CreditoId, v.Total, ModalidadCredito.Dolares, cuotas: 4));
        Assert.Equal(ModalidadCredito.Dolares, (await CreditoAsync(v.CreditoId)).Modalidad);
    }

    [Fact]
    public async Task Global_Deshabilitado_NoSeOtorganNuevos_PeroLosYaOtorgadosSeSiguenCobrando()
    {
        _cotizaciones.Publicar(1_600m);
        var (_, cuotas) = await CreditoOtorgadoAsync(100m, cuotas: 2);
        HabilitarDolares(planes: Array.Empty<int>(), global: false);

        // Cobrar el crédito ya otorgado sigue funcionando.
        var cobro = await PagarIndividualAsync(cuotas[0], 80_000m);
        Assert.Equal(50m, cobro!.Dolares!.UsdAcreditados);

        // Otorgar uno nuevo no (el rechazo dentro de ConfigurarCreditoAsync lo cubren las pruebas de permiso y de plan).
        Assert.Equal(PermisoCreditosDolares.MotivoGlobalDeshabilitado, await _habilitacion.MotivoParaOtorgarAsync(2));
    }

    [Fact]
    public async Task Global_Deshabilitado_ConfigurarUnCreditoNuevoEnDolaresSeRechaza()
    {
        await SembrarAsync();
        var v = await NuevaVentaAsync();
        HabilitarDolares(planes: Array.Empty<int>(), global: false);

        var ex = await Assert.ThrowsAsync<CreditoDolarizadoNoHabilitadoException>(() =>
            _creditos.ConfigurarCreditoAsync(Comando(v.VentaId, v.CreditoId, v.Total, ModalidadCredito.Dolares)));
        Assert.Equal(PermisoCreditosDolares.MotivoGlobalDeshabilitado, ex.Message);
    }

    [Fact]
    public async Task Habilitacion_LaCambiaQuienTieneConfiguracionUpdate_ConMotivo_YQuedaAuditada()
    {
        var config = _ctx.ConfiguracionesMoneda.Single(c => c.Id == ConfiguracionMoneda.IdUnico);
        config.CreditosEnDolaresHabilitados = false;
        _ctx.SaveChanges();
        _ctx.ChangeTracker.Clear();
        var planId = _ctx.ConfiguracionCreditoPersonalCuotas.Single(p => p.CantidadCuotas == 12).Id;

        ComoUsuario("gerente", superAdmin: false);
        _usuario.Permisos.Add("creditos.otorgardolarizado");                  // ni siquiera con el permiso de otorgar
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _habilitacion.CambiarGlobalAsync(true, "Prueba de laboratorio"));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _habilitacion.CambiarPlanAsync(planId, false, "Prueba de laboratorio"));

        // D-2 (tanda de permisos de dólares): la gobierna configuracion.update, el mismo permiso de Crédito personal; no hace falta el rol SuperAdmin.
        ComoUsuario("gerente", superAdmin: false);
        _usuario.Permisos.Add("configuracion.update");
        await Assert.ThrowsAsync<ArgumentException>(() => _habilitacion.CambiarGlobalAsync(true, "  "));
        await _habilitacion.CambiarGlobalAsync(true, "Habilitación del laboratorio 4.6");
        await _habilitacion.CambiarPlanAsync(planId, false, "Plan de 12 cuotas fuera de la prueba");

        _ctx.ChangeTracker.Clear();
        Assert.True(_ctx.ConfiguracionesMoneda.Single(c => c.Id == ConfiguracionMoneda.IdUnico).CreditosEnDolaresHabilitados);
        Assert.False(_ctx.ConfiguracionCreditoPersonalCuotas.Single(p => p.Id == planId).PermiteDolares);
        Assert.Contains(_auditoria.Eventos, e => e.Accion == HabilitacionCreditosDolares.AccionGlobal && e.Detalle!.Contains("Habilitación del laboratorio 4.6"));
        Assert.Contains(_auditoria.Eventos, e => e.Accion == HabilitacionCreditosDolares.AccionPlan && e.Detalle!.Contains("12 cuotas"));
    }

    // ---------------------------------------------------------------- documentos (C-12)

    [Fact]
    public async Task Documentos_DeUnCreditoEnDolares_NoSeEmitenDefinitivos_NiSiquieraConUnaReglaObligatoria()
    {
        var v = await ConfiguradaEnDolaresAsync();
        var builder = new DocumentoContextoBuilder(_ctx);

        var ex = await Assert.ThrowsAsync<DocumentoException>(() =>
            builder.ConstruirAsync(EventosDocumentales.ContratoCreditoSolicitado, new DocumentoOrigen { VentaId = v.VentaId }));
        Assert.Equal(DocumentoErrores.CreditoEnDolares, ex.Codigo);

        var motor = new DocumentoService(_ctx, builder, new DocumentoNumeracionService(_ctx, NullLogger<DocumentoNumeracionService>.Instance),
            new DocumentoPdfService(), _usuario, _auditoria, RelojComercial.Sistema, NullLogger<DocumentoService>.Instance);
        _ctx.PlantillasContratoCredito.Add(new PlantillaContratoCredito
        {
            Nombre = "Plantilla base", Activa = true, NombreVendedor = "Lab", DomicilioVendedor = "Lab 1", CuitVendedor = "30-12345678-9",
            CiudadFirma = "Rosario", Jurisdiccion = "Santa Fe", TextoContrato = "CONTRATO {{documento.numero}}", TextoPagare = "PAGARE {{documento.numero}}",
            VigenteDesde = DateTime.UtcNow.Date.AddDays(-1)
        });
        await _ctx.SaveChangesAsync();
        await DocumentoSeeder.EnsureAsync(_ctx, NullLogger.Instance);
        var reglas = await _ctx.ReglasDocumento.Where(r => r.EventoCodigo == EventosDocumentales.ContratoCreditoSolicitado).ToListAsync();
        Assert.NotEmpty(reglas);
        reglas.ForEach(r => { r.Activa = true; r.Obligatoria = true; });   // aun una regla OBLIGATORIA no revierte el flujo
        await _ctx.SaveChangesAsync();

        var resultado = await motor.ProcesarEventoAsync(new DocumentoEventoRequest
        {
            Evento = EventosDocumentales.ContratoCreditoSolicitado, Origen = new DocumentoOrigen { VentaId = v.VentaId }
        });

        Assert.Empty(resultado.Generados);
        var error = Assert.Single(resultado.Errores);
        Assert.Equal(DocumentoErrores.CreditoEnDolares, error.Codigo);
        Assert.False(error.Obligatoria);                                          // no revierte el flujo que disparó el evento
        Assert.Empty(await _ctx.DocumentosGenerados.AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task DocumentoDePrueba_TraeCapitalYPlanEnDolares_AnticipoEnPesos_CotizacionDeOrigen_YCadaCobroConSuCotizacion()
    {
        _cotizaciones.Publicar(1_600m);
        var (creditoId, cuotas) = await CreditoOtorgadoAsync(100m, cuotas: 2);
        await PagarIndividualAsync(cuotas[0], 80_000m);                            // US$ 50 a 1.600
        _cotizaciones.Publicar(1_700m);
        await PagarIndividualAsync(cuotas[0], 85_000m);                            // US$ 50 a 1.700

        var ctx = await new DocumentoContextoBuilder(_ctx).ConstruirPruebaDolaresDeCreditoAsync(creditoId);

        Assert.NotNull(ctx);
        Assert.Equal(true, ctx!.Valores["documento.esPrueba"]);
        Assert.Contains("DOCUMENTO DE PRUEBA", (string)ctx.Valores["documento.leyendaPrueba"]!);
        Assert.Equal("Dólares", ctx.Valores["credito.modalidad"]);
        Assert.Equal(1_600m, ctx.Valores["credito.cotizacionOrigen"]);
        Assert.NotNull(ctx.Valores["credito.equivalenteInformativoPesos"]);
        Assert.Contains("no es una deuda en pesos", (string)ctx.Valores["credito.equivalenteInformativoLeyenda"]!);
        Assert.Null(ctx.Valores["credito.total"]);                                // el equivalente congelado en pesos no se ofrece como deuda
        Assert.Equal(2, ctx.Colecciones["cuotasUsd"].Count);
        Assert.Empty(ctx.Colecciones["cuotas"]);
        var cobros = ctx.Colecciones["cobrosDolares"];
        Assert.Equal(2, cobros.Count);
        Assert.Equal(new[] { 80_000m, 85_000m }, cobros.Select(c => (decimal)c["pesosCobrados"]!));
        Assert.Equal(new[] { 50m, 50m }, cobros.Select(c => (decimal)c["usdCancelados"]!));
        Assert.Equal(new decimal?[] { 1_600m, 1_700m }, cobros.Select(c => (decimal?)c["cotizacion"]));
        Assert.Equal(165_000m, ctx.Valores["credito.pesosCobradosTotal"]);
        Assert.True(ctx.Valores.ContainsKey("credito.entregaInicial"));          // el anticipo, en pesos
    }

    private static ICriteriosDolares Laboratorio(bool es) => new TheBuryProject.Tests.Helpers.CriteriosDolaresDePrueba(es);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task VistaPrevia_DeUnaOperacionEnDolares_EsDocumentoDePruebaEnElLaboratorio_YFueraNoMuestraDatos(bool laboratorio)
    {
        var v = await ConfiguradaEnDolaresAsync();
        var builder = new DocumentoContextoBuilder(_ctx);
        var config = new DocumentoConfiguracionService(_ctx, builder, _auditoria, NullLogger<DocumentoConfiguracionService>.Instance,
            builder, Laboratorio(laboratorio));

        var preview = await config.PrevisualizarAsync("Capital {{credito.capitalUsdFormato}}", null, EventosDocumentales.ContratoCreditoSolicitado, ventaId: v.VentaId);

        if (laboratorio)
        {
            Assert.True(preview.EsDocumentoDePrueba);
            Assert.False(preview.EsGenerable);
            Assert.StartsWith(DocumentoContextoBuilder.LeyendaPrueba, preview.Texto);
            Assert.Contains("US$", preview.Texto);
        }
        else
        {
            Assert.False(preview.EsDocumentoDePrueba);
            Assert.False(preview.UsaDatosReales);
            Assert.Contains(DocumentoContextoBuilder.MotivoC12, preview.ErroresPlantilla);
            Assert.DoesNotContain("US$", preview.Texto);
        }
    }

    [Fact]
    public async Task Contrato_DeUnCreditoEnDolares_SeRechazaConElMotivoC12_NoComoVentaSinCredito()
    {
        var v = await ConfiguradaEnDolaresAsync();
        var servicio = new ContratoVentaCreditoService(_ctx, new FinancialCalculationService(), new StubConfiguracionPagoServiceVenta(),
            null!, NullLogger<ContratoVentaCreditoService>.Instance);

        var validacion = await servicio.ValidarDatosParaGenerarAsync(v.VentaId);

        Assert.Contains(ContratoVentaCreditoService.MotivoContratoDolares, validacion.Errores);
        Assert.DoesNotContain("La venta no tiene crédito asociado.", validacion.Errores);
        Assert.Equal(v.CreditoId, validacion.CreditoEnDolaresId);                 // 4.6: Preparar ofrece la vista de prueba (solo laboratorio) con este id
    }

    // ---------------------------------------------------------------- 4.6: fecha comercial de la cotización

    [Fact]
    public void FechaDeLaCotizacion_SeMuestraEnElDiaComercialDeArgentina_NoEnElDiaUtc()
    {
        // Laboratorio 4.6: una cotización cargada el 02/12 a las 22:15 (01:15 UTC del 03/12) se mostraba «del 03/12».
        var utc = new DateTime(2026, 12, 3, 1, 15, 0, DateTimeKind.Unspecified);

        Assert.Equal("02/12/2026", ReferenciaCotizacion.FechaComercial(utc));
        Assert.Contains("dato del 02/12/2026", ReferenciaCotizacion.Etiqueta(OrigenCotizacionEquivalente.Vencida, 1_950m, utc));
    }

    // ---------------------------------------------------------------- 4.6: numeración

    [Fact]
    public async Task Numeracion_UnaVentaNuevaDespuesDeUnCreditoEnDolares_NoRepiteElNumeroDeCredito()
    {
        // Falla real del laboratorio 4.6: el número salía del último Id VISIBLE y el filtro SoloPesosFijos ocultaba el crédito en dólares,
        // de modo que la venta siguiente repetía su número y chocaba con IX_Creditos_Numero.
        var usd = await ConfiguradaEnDolaresAsync();
        var siguiente = await NuevaVentaAsync();

        _ctx.ChangeTracker.Clear();
        var numeros = await _ctx.Creditos.ConEliminadosYCreditosEnDolares().AsNoTracking()
            .Where(c => c.Id == usd.CreditoId || c.Id == siguiente.CreditoId).Select(c => c.Numero).ToListAsync();
        Assert.Equal(2, numeros.Distinct().Count());
    }

    // ---------------------------------------------------------------- cotización de los equivalentes

    [Fact]
    public async Task Equivalente_IdentificaSiLaCotizacionEsVigenteVencidaODeOrigen_YSoloLaVigenteEsActual()
    {
        _cotizaciones.Publicar(1_600m);
        var (creditoId, _) = await CreditoOtorgadoAsync(100m);

        var vigente = await _creditos.GetByIdAsync(creditoId);
        Assert.Equal(OrigenCotizacionEquivalente.Vigente, vigente!.OrigenEquivalente);
        Assert.Contains("vigente", vigente.EtiquetaEquivalente);

        VencerCotizacion();
        var vencida = await _creditos.GetByIdAsync(creditoId);
        Assert.Equal(OrigenCotizacionEquivalente.Vencida, vencida!.OrigenEquivalente);
        Assert.Contains("VENCIDA", vencida.EtiquetaEquivalente);
        Assert.False(ReferenciaCotizacion.EsActual(vencida.OrigenEquivalente));

        _cotizaciones.Actual = null;
        var origen = await _creditos.GetByIdAsync(creditoId);
        Assert.Equal(OrigenCotizacionEquivalente.Origen, origen!.OrigenEquivalente);
        Assert.Contains("valor histórico", origen.EtiquetaEquivalente);
        Assert.All(origen.Cuotas, c => Assert.Equal(OrigenCotizacionEquivalente.Origen, c.OrigenEquivalente));
    }

    // ---------------------------------------------------------------- revisión de Codex

    [Fact]
    public async Task Plan_SiSeCambiaSuCantidadDeCuotas_LaHabilitacionParaDolaresNoSeTraslada()
    {
        var plan6 = _ctx.ConfiguracionCreditoPersonalCuotas.Single(p => p.CantidadCuotas == 6);
        var plan7 = _ctx.ConfiguracionCreditoPersonalCuotas.Single(p => p.CantidadCuotas == 7);
        _ctx.ConfiguracionCreditoPersonalCuotas.Remove(plan7);                    // la cantidad 7 queda libre
        _ctx.SaveChanges();
        _ctx.ChangeTracker.Clear();
        var servicio = new ConfiguracionPagoService(_ctx, new AutoMapper.MapperConfiguration(c => { }, Microsoft.Extensions.Logging.Abstractions.NullLoggerFactory.Instance).CreateMapper(),
            NullLogger<ConfiguracionPagoService>.Instance);

        var (ok, errores) = await servicio.GuardarCuotasCreditoPersonalAsync(
            new List<TheBuryProject.ViewModels.CuotaCreditoPersonalViewModel> { new() { Id = plan6.Id, CantidadCuotas = 7, Activo = true, Orden = 7 } }, "admin");

        Assert.True(ok, string.Join(", ", errores));
        _ctx.ChangeTracker.Clear();
        var cambiado = _ctx.ConfiguracionCreditoPersonalCuotas.Single(p => p.Id == plan6.Id);
        Assert.Equal(7, cambiado.CantidadCuotas);
        Assert.False(cambiado.PermiteDolares);                                    // hay que volver a habilitarlo (SuperAdmin, auditado)
        Assert.Equal(PermisoCreditosDolares.MotivoPlanNoHabilitado(7), await _habilitacion.MotivoParaOtorgarAsync(7));
    }

    [Fact]
    public async Task VistaPrevia_FueraDelLaboratorio_ElSelectorNoListaOperacionesDeCreditosEnDolares()
    {
        var v = await ConfiguradaEnDolaresAsync();
        var builder = new DocumentoContextoBuilder(_ctx);
        DocumentoConfiguracionService Config(bool lab) => new(_ctx, builder, _auditoria, NullLogger<DocumentoConfiguracionService>.Instance, builder, Laboratorio(lab));

        var fuera = await Config(false).ListarOperacionesRecientesAsync();
        var dentro = await Config(true).ListarOperacionesRecientesAsync();

        Assert.DoesNotContain(fuera.Ventas, o => o.Id == v.VentaId);
        Assert.Contains(dentro.Ventas, o => o.Id == v.VentaId && o.Descripcion.Contains("dólares"));
    }
}
