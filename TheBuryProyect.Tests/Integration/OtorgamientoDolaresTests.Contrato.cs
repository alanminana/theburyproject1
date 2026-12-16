using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Documentos;
using TheBuryProject.Services.Exceptions;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Moneda;
using TheBuryProject.Tests.Helpers;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Etapa 2 (C-12, E-04): donde el criterio está abierto (laboratorio, o resuelto) el contrato, el pagaré y el recibo de un crédito en dólares se emiten
/// con la deuda en dólares, la cotización y fecha de origen y el equivalente informativo; mientras C-12 no esté resuelto, con la leyenda provisoria.
/// Fuera de ahí, el rechazo de siempre. Una plantilla sin sección en dólares nunca imprime la deuda en pesos.
/// </summary>
public sealed partial class OtorgamientoDolaresTests
{
    private DocumentoService MotorDocumental(IInstalacionDolares instalacion) =>
        new(_ctx, new DocumentoContextoBuilder(_ctx, null, null, instalacion),
            new DocumentoNumeracionService(_ctx, NullLogger<DocumentoNumeracionService>.Instance),
            new DocumentoPdfService(), _usuario, _auditoria, RelojComercial.Sistema, NullLogger<DocumentoService>.Instance, null, instalacion);

    private ContratoVentaCreditoService ServicioContratos(IInstalacionDolares instalacion, Microsoft.AspNetCore.Hosting.IWebHostEnvironment? entorno = null) =>
        new(_ctx, new FinancialCalculationService(), new StubConfiguracionPagoServiceVenta(), entorno!, NullLogger<ContratoVentaCreditoService>.Instance,
            MotorDocumental(instalacion), new DocumentoNumeracionService(_ctx, NullLogger<DocumentoNumeracionService>.Instance), RelojComercial.Sistema,
            null, instalacion);

    /// <summary>Sistema documental sembrado con sus textos por defecto (con secciones en dólares) y los datos del vendedor del contrato.</summary>
    private async Task SembrarDocumentosAsync(string? textoContratoLegado = null)
    {
        if (textoContratoLegado is not null)
            AgregarPlantillaLegada(textoContratoLegado);   // el sistema documental toma sus textos
        await _ctx.SaveChangesAsync();
        await DocumentoSeeder.EnsureAsync(_ctx, NullLogger.Instance);
        if (textoContratoLegado is null)
            AgregarPlantillaLegada("CONTRATO");             // solo los datos del vendedor; los textos ya son los por defecto
        if (!await _ctx.ConfiguracionesPunitorio.AnyAsync(c => c.Activa))
            _ctx.ConfiguracionesPunitorio.Add(new ConfiguracionPunitorio
            {
                Porcentaje = 0m, PeriodoDias = 30, DiasGracia = 12, ProrrateoDiario = true, Activa = true, VigenteDesde = new DateOnly(2020, 1, 1)
            });
        await _ctx.SaveChangesAsync();
        await _ctx.Clientes.ExecuteUpdateAsync(s => s   // datos que el contrato exige del comprador
            .SetProperty(c => c.Domicilio, "San Martín 100").SetProperty(c => c.Localidad, "Rosario")
            .SetProperty(c => c.Telefono, "341000000").SetProperty(c => c.TipoDocumento, "DNI"));
        await _ctx.ReglasDocumento.Where(r => r.EventoCodigo == EventosDocumentales.ContratoCreditoSolicitado || r.EventoCodigo == EventosDocumentales.PagoRegistrado)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.Activa, true));
        _ctx.ChangeTracker.Clear();
    }

    private void AgregarPlantillaLegada(string textoContrato) =>
        _ctx.PlantillasContratoCredito.Add(new PlantillaContratoCredito
        {
            Nombre = "Plantilla base", Activa = true, NombreVendedor = "Lab", DomicilioVendedor = "Lab 1", CuitVendedor = "30-12345678-9",
            CiudadFirma = "Rosario", Jurisdiccion = "Santa Fe", TextoContrato = textoContrato, TextoPagare = textoContrato,
            VigenteDesde = DateTime.UtcNow.Date.AddDays(-1)
        });

    [Fact]
    public async Task Contrato_EnElLaboratorio_SeEmiteEnDolares_ConTextoProvisorio_YEsElPlanQueLuegoSePersiste()
    {
        var v = await ConfiguradaEnDolaresAsync(anticipo: 1_000m, cuotas: 3);
        await SembrarDocumentosAsync();

        var contrato = await ServicioContratos(new InstalacionDolaresDePrueba(laboratorio: true)).GenerarAsync(v.VentaId, "lab");

        _ctx.ChangeTracker.Clear();
        var docs = await _ctx.DocumentosGenerados.AsNoTracking().Include(d => d.TipoDocumento).Where(d => d.VentaId == v.VentaId).ToListAsync();
        Assert.Equal(new[] { "CONTRATO", "PAGARE" }, docs.Select(d => d.TipoDocumento.Codigo).Order());
        var textoContrato = docs.Single(d => d.TipoDocumento.Codigo == "CONTRATO").ContenidoRenderizado;
        var textoPagare = docs.Single(d => d.TipoDocumento.Codigo == "PAGARE").ContenidoRenderizado;
        foreach (var texto in new[] { textoContrato, textoPagare })
        {
            Assert.StartsWith(DocumentoDolares.LeyendaProvisoria, texto);          // C-12 sin resolver: provisorio, al principio y al final
            Assert.EndsWith(DocumentoDolares.LeyendaProvisoria, texto);
            Assert.Contains("Dólares Estadounidenses", texto);
            Assert.Contains("dólar oficial comprador", texto);
        }
        Assert.Contains("Cotización de origen: $ " + Cotizacion.ToString("N4", System.Globalization.CultureInfo.GetCultureInfo("es-AR")), textoContrato);
        Assert.Contains("no es una deuda en pesos", textoContrato);
        Assert.Contains("Texto PROVISORIO", textoContrato);

        // El plan del contrato es el mismo que la confirmación persiste (con gastos financiados).
        Assert.True(await _ventas.ConfirmarVentaCreditoAsync(v.VentaId));
        _ctx.ChangeTracker.Clear();
        var cuotas = await _ctx.Cuotas.ConCreditosEnDolares().AsNoTracking().Where(c => c.CreditoId == v.CreditoId).OrderBy(c => c.NumeroCuota).ToListAsync();
        Assert.Equal(3, cuotas.Count);
        foreach (var cuota in cuotas)
            Assert.Contains($"Cuota {cuota.NumeroCuota}: vence {cuota.FechaVencimiento:dd/MM/yyyy} — {FormatoUsd.Texto(cuota.MontoTotalUsd!.Value)}", textoContrato);
        var totalUsd = cuotas.Sum(c => c.MontoTotalUsd!.Value);
        Assert.Contains(FormatoUsd.Texto(totalUsd), textoPagare);
        Assert.Contains(NumeroALetras.ImporteDolares(totalUsd), textoPagare);
        Assert.Contains("\"EnDolares\":true", contrato.DatosSnapshotJson);
    }

    [Fact]
    public async Task Contrato_EnDolares_SeEncuentraDespuesDeEmitido_HabilitaConfirmar_YReconfigurarElCreditoLoInvalida()
    {
        // QA del laboratorio: el filtro global también oculta el contrato de un crédito en dólares; sin leerlo con su opt-in, «Generar» fallaba al
        // releerlo, «¿existe?» daba siempre falso (la venta nunca se confirmaba) y reconfigurar el crédito dejaba vigente el contrato viejo.
        var v = await ConfiguradaEnDolaresAsync(anticipo: 1_000m, cuotas: 3);
        await SembrarDocumentosAsync();
        var dir = Directory.CreateTempSubdirectory("contrato-usd-");
        try
        {
            var servicio = ServicioContratos(new InstalacionDolaresDePrueba(laboratorio: true), new EntornoTemporal(dir.FullName));

            var contrato = await servicio.GenerarPdfAsync(v.VentaId, "lab");

            Assert.True(await servicio.ExisteContratoGeneradoAsync(v.VentaId));
            Assert.Equal(contrato.Id, (await servicio.ObtenerContratoPorVentaAsync(v.VentaId))?.Id);
            Assert.Equal(contrato.Id, (await servicio.ObtenerContratoPorCreditoAsync(v.CreditoId))?.Id);
            Assert.Equal(contrato.Id, (await servicio.GenerarAsync(v.VentaId, "lab")).Id);           // idempotente: no intenta otro
            Assert.Equal(1, await _ctx.ContratosVentaCredito.ConEliminadosYCreditosEnDolares().CountAsync(c => c.VentaId == v.VentaId));

            await _creditos.ConfigurarCreditoAsync(Comando(v.VentaId, v.CreditoId, v.Total, ModalidadCredito.Dolares, 2_000m, 3));
            _ctx.ChangeTracker.Clear();

            Assert.False(await servicio.ExisteContratoGeneradoAsync(v.VentaId));                       // los importes cambiaron: hay que volver a generarlo
            Assert.Null(await servicio.ObtenerContratoPorVentaAsync(v.VentaId));
        }
        finally
        {
            dir.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData(ModalidadCredito.Dolares)]
    [InlineData(ModalidadCredito.PesosFijos)]
    public async Task Contrato_RegeneradoDespuesDeReconfigurar_ImprimeLosImportesNuevos_NoLosDelContratoInvalidado(ModalidadCredito modalidad)
    {
        // QA del laboratorio: reconfigurar invalida el contrato, pero el contrato y el pagaré emitidos seguían vigentes; al regenerar, el motor los
        // tomaba como «ya existentes» y el contrato nuevo se imprimía con los importes del anterior.
        await SembrarAsync();
        var v = await NuevaVentaAsync();
        await _creditos.ConfigurarCreditoAsync(Comando(v.VentaId, v.CreditoId, v.Total, modalidad, 1_000m, 3));
        _ctx.ChangeTracker.Clear();
        await SembrarDocumentosAsync();
        var dir = Directory.CreateTempSubdirectory("contrato-reconf-");
        try
        {
            var servicio = ServicioContratos(new InstalacionDolaresDePrueba(laboratorio: true), new EntornoTemporal(dir.FullName));
            await servicio.GenerarPdfAsync(v.VentaId, "lab");
            var antes = await TextosVigentesAsync(v.VentaId);

            await _creditos.ConfigurarCreditoAsync(Comando(v.VentaId, v.CreditoId, v.Total, modalidad, 2_000m, 3));
            _ctx.ChangeTracker.Clear();
            Assert.Empty(await TextosVigentesAsync(v.VentaId));                                      // el contrato invalidado se lleva sus documentos

            await servicio.GenerarPdfAsync(v.VentaId, "lab");
            _ctx.ChangeTracker.Clear();
            var despues = await TextosVigentesAsync(v.VentaId);

            Assert.Equal(new[] { "CONTRATO", "PAGARE" }, despues.Select(d => d.Codigo).OrderBy(c => c));
            foreach (var d in despues)
                Assert.DoesNotContain(d.Texto, antes.Select(a => a.Texto));                          // otro anticipo, otros importes
            Assert.True(await servicio.ExisteContratoGeneradoAsync(v.VentaId));
        }
        finally
        {
            dir.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task Contrato_EnDolares_ConElPagareCancelado_NoHabilitaConfirmar_YAlRegenerarloSeEmitenLosDosDeNuevo()
    {
        // Revisión de Codex (etapa 2): cancelar el pagaré después de generar el contrato dejaba confirmar igual (solo se miraba el registro y su
        // PDF), y el contrato no se podía regenerar porque «ya existía».
        var v = await ConfiguradaEnDolaresAsync(anticipo: 1_000m, cuotas: 3);
        await SembrarDocumentosAsync();
        var dir = Directory.CreateTempSubdirectory("contrato-usd-cancelado-");
        try
        {
            var instalacion = new InstalacionDolaresDePrueba(laboratorio: true);
            var servicio = ServicioContratos(instalacion, new EntornoTemporal(dir.FullName));
            var anterior = await servicio.GenerarPdfAsync(v.VentaId, "lab");
            Assert.True(await servicio.ExisteContratoGeneradoAsync(v.VentaId));

            var pagare = await _ctx.DocumentosGenerados.AsNoTracking()
                .SingleAsync(d => d.VentaId == v.VentaId && d.TipoDocumento.Codigo == "PAGARE" && d.Estado != EstadoDocumentoGenerado.Cancelado);
            await MotorDocumental(instalacion).CancelarAsync(pagare.Id, "Pagaré firmado con un error");
            _ctx.ChangeTracker.Clear();

            Assert.False(await servicio.ExisteContratoGeneradoAsync(v.VentaId));                       // la confirmación lo exige: no confirma

            var nuevo = await servicio.GenerarPdfAsync(v.VentaId, "lab");
            _ctx.ChangeTracker.Clear();

            Assert.NotEqual(anterior.Id, nuevo.Id);
            Assert.True(await _ctx.ContratosVentaCredito.ConEliminadosYCreditosEnDolares().AnyAsync(c => c.Id == anterior.Id && c.IsDeleted));
            var vigentes = await TextosVigentesAsync(v.VentaId);
            Assert.Equal(new[] { "CONTRATO", "PAGARE" }, vigentes.Select(d => d.Codigo).OrderBy(c => c));
            var numeros = await _ctx.DocumentosGenerados.AsNoTracking()
                .Where(d => d.VentaId == v.VentaId && d.Estado != EstadoDocumentoGenerado.Cancelado && d.Estado != EstadoDocumentoGenerado.Reemplazado
                    && d.EventoOrigen == EventosDocumentales.ContratoCreditoSolicitado)
                .Select(d => new { d.TipoDocumento.Codigo, d.Numero })
                .ToDictionaryAsync(d => d.Codigo, d => d.Numero);
            Assert.Equal(nuevo.NumeroContrato, numeros["CONTRATO"]);                                    // los dos con los números del contrato nuevo
            Assert.Equal(nuevo.NumeroPagare, numeros["PAGARE"]);
            Assert.True(await servicio.ExisteContratoGeneradoAsync(v.VentaId));
        }
        finally
        {
            dir.Delete(recursive: true);
        }
    }

    private async Task<List<(string Codigo, string Texto)>> TextosVigentesAsync(int ventaId) =>
        (await _ctx.DocumentosGenerados.AsNoTracking().Include(d => d.TipoDocumento)
            .Where(d => d.VentaId == ventaId && d.EventoOrigen == EventosDocumentales.ContratoCreditoSolicitado
                && d.Estado != EstadoDocumentoGenerado.Cancelado && d.Estado != EstadoDocumentoGenerado.Reemplazado)
            .Select(d => new { d.TipoDocumento.Codigo, d.ContenidoRenderizado })
            .ToListAsync())
        .Select(d => (d.Codigo, d.ContenidoRenderizado)).ToList();

    private sealed class EntornoTemporal(string raiz) : Microsoft.AspNetCore.Hosting.IWebHostEnvironment
    {
        public string WebRootPath { get; set; } = raiz;
        public Microsoft.Extensions.FileProviders.IFileProvider WebRootFileProvider { get; set; } = new Microsoft.Extensions.FileProviders.NullFileProvider();
        public string ApplicationName { get; set; } = "TheBuryProyect";
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = new Microsoft.Extensions.FileProviders.NullFileProvider();
        public string ContentRootPath { get; set; } = raiz;
        public string EnvironmentName { get; set; } = "Testing";
    }

    [Fact]
    public async Task Contrato_EnDolares_ConUnaPlantillaSinSeccionEnDolares_NoSeGenera_NiImprimeLaDeudaEnPesos()
    {
        var v = await ConfiguradaEnDolaresAsync(anticipo: 1_000m, cuotas: 3);
        await SembrarDocumentosAsync(textoContratoLegado: "CONTRATO {{documento.numero}} por $ {{credito.saldoFinanciadoFormato}} del crédito {{credito.numero}}");

        var ex = await Assert.ThrowsAsync<ContratoVentaCreditoValidacionException>(() =>
            ServicioContratos(new InstalacionDolaresDePrueba(laboratorio: true)).GenerarAsync(v.VentaId, "lab"));

        Assert.Contains(ContratoVentaCreditoService.MotivoContratoDolaresSinDocumentos, ex.Errores);
        Assert.Contains(ex.Errores, e => e.Contains("no tiene la sección de créditos en dólares"));
        _ctx.ChangeTracker.Clear();
        Assert.Empty(await _ctx.DocumentosGenerados.AsNoTracking().Where(d => d.VentaId == v.VentaId).ToListAsync());
        Assert.False(await _ctx.ContratosVentaCredito.ConEliminadosYCreditosEnDolares().AnyAsync(c => c.VentaId == v.VentaId));   // nada a medias
    }

    [Fact]
    public async Task Contrato_EnDolares_SinLaReglaDelContrato_SoloConElPagare_NoQuedaUnContratoQueNoSePuedaImprimir()
    {
        var v = await ConfiguradaEnDolaresAsync(anticipo: 1_000m, cuotas: 3);
        await SembrarDocumentosAsync();
        // Solo se emite el pagaré: el paquete «contrato y pagaré» se apaga y una regla propia emite únicamente el pagaré.
        await _ctx.ReglasDocumento.Where(r => r.EventoCodigo == EventosDocumentales.ContratoCreditoSolicitado)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.Activa, false));
        var pagare = await _ctx.PlantillasDocumento.AsNoTracking().FirstAsync(p => p.TipoDocumento.Codigo == "PAGARE" && p.Activa);
        _ctx.ReglasDocumento.Add(new ReglaDocumento
        {
            Nombre = "Solo pagaré", EventoCodigo = EventosDocumentales.ContratoCreditoSolicitado, PlantillaDocumentoId = pagare.Id,
            Prioridad = 100, Obligatoria = true, Activa = true
        });
        await _ctx.SaveChangesAsync();
        _ctx.ChangeTracker.Clear();

        var ex = await Assert.ThrowsAsync<ContratoVentaCreditoValidacionException>(() =>
            ServicioContratos(new InstalacionDolaresDePrueba(laboratorio: true)).GenerarAsync(v.VentaId, "lab"));

        Assert.Contains(ContratoVentaCreditoService.MotivoContratoDolaresSinDocumentos, ex.Errores);
        _ctx.ChangeTracker.Clear();
        Assert.Empty(await _ctx.DocumentosGenerados.AsNoTracking().Where(d => d.VentaId == v.VentaId).ToListAsync());        // el pagaré se deshizo
        Assert.False(await _ctx.ContratosVentaCredito.ConEliminadosYCreditosEnDolares().AnyAsync(c => c.VentaId == v.VentaId));
    }

    [Fact]
    public async Task Contrato_EnDolares_ConC12CerradoFueraDelLaboratorio_SigueRechazadoConElMotivoC12()
    {
        var v = await ConfiguradaEnDolaresAsync();
        await SembrarDocumentosAsync();

        var validacion = await ServicioContratos(new InstalacionDolaresDePrueba(laboratorio: false)).ValidarDatosParaGenerarAsync(v.VentaId);

        Assert.Contains(ContratoVentaCreditoService.MotivoContratoDolares, validacion.Errores);
        var motor = MotorDocumental(new InstalacionDolaresDePrueba(laboratorio: false));
        var resultado = await motor.ProcesarEventoAsync(new DocumentoEventoRequest
        {
            Evento = EventosDocumentales.ContratoCreditoSolicitado, Origen = new DocumentoOrigen { VentaId = v.VentaId }
        });
        Assert.Empty(resultado.Generados);
        Assert.Equal(DocumentoErrores.CreditoEnDolares, Assert.Single(resultado.Errores).Codigo);
    }

    [Fact]
    public async Task Contrato_EnDolares_ConC12Resuelto_SeEmiteSinLeyendaProvisoria_SiElRegistroLoMarcaResuelto()
    {
        // El criterio resuelto lo abre fuera del laboratorio; la leyenda sale del registro (hoy sin resolver: sigue provisorio).
        var v = await ConfiguradaEnDolaresAsync(anticipo: 1_000m, cuotas: 2);
        await SembrarDocumentosAsync();

        await ServicioContratos(new InstalacionDolaresDePrueba(false, false, CriterioPendienteDolares.ContratosYPagares)).GenerarAsync(v.VentaId, "lab");

        var texto = (await _ctx.DocumentosGenerados.AsNoTracking().Include(d => d.TipoDocumento)
            .SingleAsync(d => d.VentaId == v.VentaId && d.TipoDocumento.Codigo == "CONTRATO")).ContenidoRenderizado;
        Assert.Equal(!CriteriosPendientesDolares.Registro[CriterioPendienteDolares.ContratosYPagares].Resuelto,
            texto.StartsWith(DocumentoDolares.LeyendaProvisoria, StringComparison.Ordinal));
        Assert.Contains("Dólares Estadounidenses", texto);
    }

    [Fact]
    public async Task Recibo_DeUnCobroEnDolares_EnElLaboratorio_DiceLaCotizacionYLosDolaresCancelados()
    {
        _cotizaciones.Publicar(1_600m);
        var (_, cuotas) = await CreditoOtorgadoAsync(100m, cuotas: 1);
        await PagarIndividualAsync(cuotas[0], 80_000m);                            // US$ 50 a 1.600
        await SembrarDocumentosAsync();
        var pagoId = await _ctx.PagosCuota.ConCreditosEnDolares().AsNoTracking().Where(p => p.CuotaId == cuotas[0]).Select(p => p.Id).SingleAsync();

        var resultado = await MotorDocumental(new InstalacionDolaresDePrueba(laboratorio: true)).ProcesarEventoAsync(new DocumentoEventoRequest
        {
            Evento = EventosDocumentales.PagoRegistrado, Origen = new DocumentoOrigen { PagoCuotaId = pagoId }
        });

        var recibo = Assert.Single(resultado.Generados).ContenidoRenderizado;
        Assert.Contains("Dólares cancelados: US$", recibo);
        Assert.Contains("50,00", recibo);
        Assert.Contains("Cotización del cobro (oficial comprador)", recibo);
        Assert.DoesNotContain("Saldo del crédito", recibo);                       // el saldo en pesos de un crédito en dólares no existe
        Assert.StartsWith(DocumentoDolares.LeyendaProvisoria, recibo);
    }

    [Fact]
    public void LeyendaProvisoria_EnUnDocumentoAdministrativo_VaDespuesDeLaMarca_QueSigueSiendoLaPrimeraLinea()
    {
        // QA del laboratorio: con la leyenda antes de @@admin el contrato y el pagaré de referencia se imprimían con el formato equivocado.
        var admin = DocumentoDolares.ConLeyendaProvisoria("@@admin\n** Contrato\nCuerpo");
        Assert.True(DocumentoLayout.EsAdministrativo(admin));
        Assert.StartsWith("@@admin" + Environment.NewLine + DocumentoDolares.LeyendaProvisoria, admin);
        Assert.EndsWith(DocumentoDolares.LeyendaProvisoria, admin);
        Assert.Contains("** Contrato\nCuerpo", admin);

        var comun = DocumentoDolares.ConLeyendaProvisoria("CONTRATO\nCuerpo");
        Assert.False(DocumentoLayout.EsAdministrativo(comun));
        Assert.StartsWith(DocumentoDolares.LeyendaProvisoria, comun);
    }

    [Theory]
    [InlineData("1", "Un Dólar Estadounidense")]
    [InlineData("120.5", "Ciento Veinte Dólares Estadounidenses con 50/100")]
    [InlineData("1000000", "Un Millón de Dólares Estadounidenses")]
    [InlineData("2001.07", "Dos Mil Un Dólares Estadounidenses con 07/100")]
    public void ImporteEnLetras_EnDolares(string importe, string esperado)
        => Assert.Equal(esperado, NumeroALetras.ImporteDolares(decimal.Parse(importe, System.Globalization.CultureInfo.InvariantCulture)));

    [Theory]
    [InlineData("Constancia de {{cliente.nombreCompleto}} por {{venta.numero}}", true)]              // no trata la deuda
    [InlineData("Pagaré por $ {{credito.saldoFinanciadoFormato}}", false)]
    [InlineData("{{#cuotas}}{{importe}}{{/cuotas}}", false)]
    [InlineData("Recibo {{pago.importe}}", false)]
    [InlineData("{{^credito.enDolares}}$ {{credito.total}}{{/credito.enDolares}}{{#credito.enDolares}}{{credito.totalUsdFormato}}{{/credito.enDolares}}", true)]
    [InlineData("{{ # credito.enDolares }}US${{/credito.enDolares}} {{credito.numero}}", true)]
    public void PlantillaAdmiteDolares_SoloSiNoTrataLaDeudaOTieneSuSeccion(string contenido, bool admite)
        => Assert.Equal(admite, DocumentoDolares.PlantillaAdmiteDolares(contenido));
}
