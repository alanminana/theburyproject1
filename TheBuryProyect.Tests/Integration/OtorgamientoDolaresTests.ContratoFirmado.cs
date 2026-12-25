using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Documentos;
using TheBuryProject.Services.Exceptions;
using TheBuryProject.Services.Moneda;
using TheBuryProject.Tests.Helpers;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// SEG-002 / N-01: invalidar el contrato de una venta a crédito (reconfigurar el crédito, regenerar un contrato al que le falta un
/// documento) cancela sus documentos vigentes. Si alguno está Firmado, hace falta «Regenerar firmados» (documentos.regeneratesigned);
/// sin el permiso la operación se rechaza sin cambiar nada. Cada documento cancelado queda en la auditoría, firmado o no.
/// </summary>
public sealed partial class OtorgamientoDolaresTests
{
    private const string PermisoRegenerarFirmados = "documentos.regeneratesigned";

    private ContratoVentaCreditoService ServicioContratosConUsuario(ICriteriosDolares instalacion, Microsoft.AspNetCore.Hosting.IWebHostEnvironment entorno) =>
        new(_ctx, new FinancialCalculationService(), new StubConfiguracionPagoServiceVenta(), entorno, NullLogger<ContratoVentaCreditoService>.Instance,
            MotorDocumental(instalacion), new DocumentoNumeracionService(_ctx, NullLogger<DocumentoNumeracionService>.Instance), RelojComercial.Sistema,
            null, instalacion, usuarioActual: _usuario, auditoria: _auditoria);

    /// <summary>Venta en pesos configurada con su contrato y su pagaré emitidos; <paramref name="firmarPagare"/> deja el pagaré Firmado.</summary>
    private async Task<(int VentaId, int CreditoId, decimal Total)> ConContratoEmitidoAsync(DirectoryInfo dir, bool firmarPagare)
    {
        await SembrarAsync();
        var v = await NuevaVentaAsync();
        await _creditos.ConfigurarCreditoAsync(Comando(v.VentaId, v.CreditoId, v.Total, ModalidadCredito.PesosFijos, 1_000m, 3));
        _ctx.ChangeTracker.Clear();
        await SembrarDocumentosAsync();
        await ServicioContratos(new CriteriosDolaresDePrueba(laboratorio: true), new EntornoTemporal(dir.FullName)).GenerarPdfAsync(v.VentaId, "lab");
        if (firmarPagare)
            await _ctx.DocumentosGenerados.Where(d => d.VentaId == v.VentaId && d.TipoDocumento.Codigo == "PAGARE")
                .ExecuteUpdateAsync(s => s.SetProperty(d => d.Estado, EstadoDocumentoGenerado.Firmado));
        _ctx.ChangeTracker.Clear();
        _auditoria.Eventos.Clear();
        return v;
    }

    private async Task<Dictionary<string, EstadoDocumentoGenerado>> EstadosContratoAsync(int ventaId) =>
        await _ctx.DocumentosGenerados.AsNoTracking()
            .Where(d => d.VentaId == ventaId && d.EventoOrigen == EventosDocumentales.ContratoCreditoSolicitado)
            .ToDictionaryAsync(d => d.Numero, d => d.Estado);

    private List<(string Modulo, string Accion, string Entidad, string? Detalle)> EventosDeCancelacion() =>
        _auditoria.Eventos.Where(e => e.Accion == ContratoVentaCreditoInvalidacion.AccionAuditoria).ToList();

    [Fact]
    public async Task Reconfigurar_ConElPagareFirmado_SinRegenerarFirmados_SeRechazaSinCambiarNada()
    {
        var dir = Directory.CreateTempSubdirectory("seg002-reconf-");
        try
        {
            var v = await ConContratoEmitidoAsync(dir, firmarPagare: true);
            var antes = await EstadosContratoAsync(v.VentaId);
            var creditoAntes = await _ctx.Creditos.AsNoTracking().SingleAsync(c => c.Id == v.CreditoId);
            ComoUsuario("vendedor", superAdmin: false);

            var error = await Assert.ThrowsAsync<ConfiguracionCreditoRechazadaException>(() =>
                _creditos.ConfigurarCreditoAsync(Comando(v.VentaId, v.CreditoId, v.Total, ModalidadCredito.PesosFijos, 2_000m, 3)));
            _ctx.ChangeTracker.Clear();

            Assert.Equal(MotivoRechazoConfiguracionCreditoServicio.SinPermiso, error.Motivo);
            Assert.Contains("Regenerar firmados", error.Message);
            Assert.Equal(antes, await EstadosContratoAsync(v.VentaId));                                  // ni el firmado ni el otro
            Assert.True(await _ctx.ContratosVentaCredito.AnyAsync(c => c.VentaId == v.VentaId));      // el contrato sigue vigente
            var creditoDespues = await _ctx.Creditos.AsNoTracking().SingleAsync(c => c.Id == v.CreditoId);
            Assert.Equal(creditoAntes.MontoAprobado, creditoDespues.MontoAprobado);                    // el plan no cambió
            Assert.Empty(EventosDeCancelacion());
        }
        finally
        {
            dir.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task Reconfigurar_ConElPagareFirmado_ConRegenerarFirmados_CancelaLosDosYAuditaCadaUno()
    {
        var dir = Directory.CreateTempSubdirectory("seg002-reconf-ok-");
        try
        {
            var v = await ConContratoEmitidoAsync(dir, firmarPagare: true);
            var antes = await EstadosContratoAsync(v.VentaId);
            ComoUsuario("gerente", superAdmin: false);
            _usuario.Permisos.Add(PermisoRegenerarFirmados);

            await _creditos.ConfigurarCreditoAsync(Comando(v.VentaId, v.CreditoId, v.Total, ModalidadCredito.PesosFijos, 2_000m, 3));
            _ctx.ChangeTracker.Clear();

            Assert.All((await EstadosContratoAsync(v.VentaId)).Values, e => Assert.Equal(EstadoDocumentoGenerado.Cancelado, e));
            Assert.False(await _ctx.ContratosVentaCredito.AnyAsync(c => c.VentaId == v.VentaId));
            var eventos = EventosDeCancelacion();
            Assert.Equal(antes.Count, eventos.Count);
            foreach (var (numero, estadoPrevio) in antes)
            {
                var evento = Assert.Single(eventos, e => e.Detalle!.Contains($"Numero={numero};"));
                Assert.Equal(ContratoVentaCreditoInvalidacion.ModuloAuditoria, evento.Modulo);
                Assert.StartsWith("DocumentoGenerado:", evento.Entidad);
                Assert.Contains($"EstadoPrevio={estadoPrevio};", evento.Detalle);
                Assert.Contains("Actor=gerente;", evento.Detalle);
                Assert.Contains("Motivo=Crédito reconfigurado", evento.Detalle);
            }
            Assert.Contains(eventos, e => e.Detalle!.Contains("EstadoPrevio=Firmado;"));
        }
        finally
        {
            dir.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task Reconfigurar_SinDocumentosFirmados_SinElPermiso_CancelaComoAntesYAudita()
    {
        var dir = Directory.CreateTempSubdirectory("seg002-reconf-sinfirma-");
        try
        {
            var v = await ConContratoEmitidoAsync(dir, firmarPagare: false);
            ComoUsuario("vendedor", superAdmin: false);

            await _creditos.ConfigurarCreditoAsync(Comando(v.VentaId, v.CreditoId, v.Total, ModalidadCredito.PesosFijos, 2_000m, 3));
            _ctx.ChangeTracker.Clear();

            Assert.All((await EstadosContratoAsync(v.VentaId)).Values, e => Assert.Equal(EstadoDocumentoGenerado.Cancelado, e));
            var eventos = EventosDeCancelacion();
            Assert.Equal(2, eventos.Count);
            // El motor emite el contrato y el pagaré «pendientes de firma»: ese es el estado previo que queda auditado.
            Assert.All(eventos, e => Assert.Contains($"EstadoPrevio={EstadoDocumentoGenerado.PendienteFirma};", e.Detalle));
        }
        finally
        {
            dir.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task RegenerarContrato_ConElContratoFirmadoYElPagareCancelado_ExigeRegenerarFirmados()
    {
        // La regeneración por un documento faltante (ContratoVentaCreditoService.GenerarAsync) es otra vía que invalida el contrato.
        var dir = Directory.CreateTempSubdirectory("seg002-regenerar-");
        try
        {
            var v = await ConfiguradaEnDolaresAsync(anticipo: 1_000m, cuotas: 3);
            await SembrarDocumentosAsync();
            var instalacion = new CriteriosDolaresDePrueba(laboratorio: true);
            await ServicioContratos(instalacion, new EntornoTemporal(dir.FullName)).GenerarPdfAsync(v.VentaId, "lab");
            await _ctx.DocumentosGenerados.Where(d => d.VentaId == v.VentaId && d.TipoDocumento.Codigo == "CONTRATO")
                .ExecuteUpdateAsync(s => s.SetProperty(d => d.Estado, EstadoDocumentoGenerado.Firmado));
            await _ctx.DocumentosGenerados.Where(d => d.VentaId == v.VentaId && d.TipoDocumento.Codigo == "PAGARE")
                .ExecuteUpdateAsync(s => s.SetProperty(d => d.Estado, EstadoDocumentoGenerado.Cancelado));
            _ctx.ChangeTracker.Clear();
            _auditoria.Eventos.Clear();
            var antes = await EstadosContratoAsync(v.VentaId);
            ComoUsuario("vendedor", superAdmin: false);
            var servicio = ServicioContratosConUsuario(instalacion, new EntornoTemporal(dir.FullName));

            await Assert.ThrowsAsync<ContratoConDocumentosFirmadosException>(() => servicio.GenerarAsync(v.VentaId, "vendedor"));
            _ctx.ChangeTracker.Clear();

            Assert.Equal(antes, await EstadosContratoAsync(v.VentaId));
            Assert.Equal(1, await _ctx.ContratosVentaCredito.ConEliminadosYCreditosEnDolares().CountAsync(c => c.VentaId == v.VentaId));
            Assert.Empty(EventosDeCancelacion());

            // Sin usuario identificado (doble de prueba sin servicio de usuario) tampoco se cancela un firmado.
            await Assert.ThrowsAsync<ContratoConDocumentosFirmadosException>(() =>
                ServicioContratos(instalacion, new EntornoTemporal(dir.FullName)).GenerarAsync(v.VentaId, "lab"));
            _ctx.ChangeTracker.Clear();

            // Con el permiso (SuperAdmin lo tiene todo) se regenera: el firmado se cancela y queda auditado.
            ComoUsuario("super.admin", superAdmin: true);
            var nuevo = await servicio.GenerarAsync(v.VentaId, "super.admin");
            _ctx.ChangeTracker.Clear();

            Assert.True(await _ctx.ContratosVentaCredito.ConEliminadosYCreditosEnDolares().AnyAsync(c => c.VentaId == v.VentaId && c.IsDeleted));
            Assert.NotEqual(EstadoDocumentoGenerado.Firmado, (await EstadosContratoAsync(v.VentaId))[antes.Single(a => a.Value == EstadoDocumentoGenerado.Firmado).Key]);
            var evento = Assert.Single(EventosDeCancelacion());
            Assert.Contains("EstadoPrevio=Firmado;", evento.Detalle);
            Assert.Contains("Actor=super.admin;", evento.Detalle);
            Assert.Contains("regenerado", evento.Detalle);
            Assert.NotNull(nuevo);
        }
        finally
        {
            dir.Delete(recursive: true);
        }
    }
}
