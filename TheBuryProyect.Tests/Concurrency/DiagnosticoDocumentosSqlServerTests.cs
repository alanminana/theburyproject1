using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using Xunit;
using Xunit.Abstractions;

namespace TheBuryProject.Tests.Concurrency;

// ---------------------------------------------------------------------------------------------
// B4 / OP-06 (cierre integral final) — diagnóstico de referencias de documentos (scripts/sql/documentos-diagnostico-referencias.sql).
//
// Solo lectura, pensado para bases reales o copias. Esta prueba lo corre contra un catálogo SQL Server descartable: recién migrado
// (ninguna inconsistencia) y con un caso sintético por control más documentos sanos (de cliente pendiente, verificado y rechazado;
// emitidos generado y con reemplazo correcto) que no deben aparecer. También comprueba que no escribe.
//
// Mismo gate que las demás pruebas de SQL Server: QA_RELEASE_TURNO=1 + QA_FIN_CONC_SQL (catálogo "qa_fin_conc*").
// ---------------------------------------------------------------------------------------------

public sealed class DiagnosticoDocumentosSqlHostFixture : ConcSqlHostFixture
{
    protected override string SufijoCatalogo => "_diagdoc";
}

public class DiagnosticoDocumentosSqlServerTests : IClassFixture<DiagnosticoDocumentosSqlHostFixture>
{
    private const string Script = "documentos-diagnostico-referencias.sql";
    private static readonly string[] Tablas = { "DocumentosCliente", "DocumentosGenerados", "Clientes", "Ventas", "Creditos" };

    private readonly DiagnosticoDocumentosSqlHostFixture _fx;
    private readonly ITestOutputHelper _out;

    public DiagnosticoDocumentosSqlServerTests(DiagnosticoDocumentosSqlHostFixture fx, ITestOutputHelper output)
    {
        _fx = fx;
        _out = output;
    }

    [SqlServerConcFact(DisplayName = "B4 [DIAG-DOC-01] el diagnóstico de documentos marca cada caso sintético, no marca los sanos y no escribe")]
    public async Task Diagnostico_MarcaCadaCaso_NoMarcaLosSanos_NoEscribe()
    {
        var inicial = await ScriptDiagnosticoSql.EjecutarAsync(_fx.ConnectionString, Script);
        Assert.Equal(12, inicial.Resumen.Count);
        Assert.All(inicial.Resumen.Where(r => r.Tipo == "INCONSISTENCIA"), r => Assert.Equal(0, r.Hallazgos));
        Assert.Contains("RESULTADO: sin inconsistencias.", inicial.Mensajes);

        var (casos, sanos) = await SembrarAsync();
        var huella = await ScriptDiagnosticoSql.HuellaAsync(_fx.ConnectionString, Tablas);
        var r = await ScriptDiagnosticoSql.EjecutarAsync(_fx.ConnectionString, Script);
        Assert.Equal(huella, await ScriptDiagnosticoSql.HuellaAsync(_fx.ConnectionString, Tablas));

        foreach (var fila in r.Resumen)
            _out.WriteLine($"{fila.Control} {fila.Tipo} {fila.Hallazgos}");

        // Detalle: Control | DocumentoId | Referencia | Detalle. Los ids de cliente y de emitidos son de tablas distintas.
        bool Marca(string control, int id) => r.Detalle.Any(d => (string)d[0]! == control && d[1] is int x && x == id);
        foreach (var (control, id) in casos)
            Assert.True(Marca(control, id), $"{control} no marcó el documento {id}");

        foreach (var (prefijo, id) in sanos)
            Assert.DoesNotContain(r.Detalle, d => ((string)d[0]!).StartsWith(prefijo, StringComparison.Ordinal) && d[1] is int x && x == id);

        Assert.Contains("hallazgo(s) de tipo INCONSISTENCIA", r.Mensajes);
    }

    private async Task<(List<(string Control, int Id)> Casos, List<(string Prefijo, int Id)> Sanos)> SembrarAsync()
    {
        using var scope = _fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var s = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();

        Cliente NuevoCliente(string sufijo) => new()
        {
            TipoDocumento = "DNI",
            NumeroDocumento = "DD" + s + sufijo,
            Nombre = "Diag",
            Apellido = "Documentos" + s + sufijo,
            Telefono = "0000000000",
            Domicilio = "QA 123",
            PuntajeCliente = 5,
            NivelRiesgo = NivelRiesgoCredito.AprobadoTotal
        };
        var cliente = NuevoCliente("A");
        var clienteBaja = NuevoCliente("B");
        var tipo = new TipoDocumento { Codigo = "DIAG" + s, Nombre = "Diag " + s, Categoria = CategoriaDocumento.Comercial, Prefijo = "DG" };
        ctx.AddRange(cliente, clienteBaja, tipo);
        await ctx.SaveChangesAsync();
        var plantilla = new PlantillaDocumento { TipoDocumentoId = tipo.Id, Codigo = "DIAG" + s, Nombre = "Diag " + s, VersionActual = 1 };
        ctx.Add(plantilla);
        await ctx.SaveChangesAsync();
        var version = new PlantillaDocumentoVersion { PlantillaDocumentoId = plantilla.Id, Numero = 1, Contenido = "<p>diag</p>" };
        ctx.Add(version);
        await ctx.SaveChangesAsync();

        var nc = 0;
        DocumentoCliente DocCliente(int clienteId, EstadoDocumento estado, string? ruta = null, long tamano = 10) => new()
        {
            ClienteId = clienteId,
            TipoDocumento = TipoDocumentoCliente.DNI,
            NombreArchivo = $"diag-{++nc}.pdf",
            RutaArchivo = ruta ?? $"uploads/documentos-clientes/diag-{s}-{nc}.pdf",
            TipoMIME = "application/pdf",
            TamanoBytes = tamano,
            Estado = estado
        };
        var ng = 0;
        DocumentoGenerado Emitido(EstadoDocumentoGenerado estado, int? clienteId = null) => new()
        {
            TipoDocumentoId = tipo.Id,
            PlantillaDocumentoId = plantilla.Id,
            PlantillaDocumentoVersionId = version.Id,
            Numero = $"DG-{s}-{++ng:00}",
            ClienteId = clienteId,
            EventoOrigen = "QA:B4",
            ClaveIdempotencia = $"qa-b4-{s}-{ng}",
            Estado = estado,
            UsuarioGeneracion = ConcCurrentUser.Usuario,
            ContenidoRenderizado = "<p>contenido</p>",
            DatosSnapshotJson = "{}",
            ContentHash = "hash-" + ng
        };

        var rutaCompartida = $"uploads/documentos-clientes/compartido-{s}.pdf";
        var cSano = DocCliente(cliente.Id, EstadoDocumento.Pendiente);
        var cSanoVerificado = DocCliente(cliente.Id, EstadoDocumento.Verificado);
        cSanoVerificado.FechaVerificacion = DateTime.UtcNow;
        cSanoVerificado.VerificadoPor = "qa";
        var cSanoRechazado = DocCliente(cliente.Id, EstadoDocumento.Rechazado);
        cSanoRechazado.MotivoRechazo = "ilegible";
        var cDeBaja = DocCliente(clienteBaja.Id, EstadoDocumento.Pendiente);
        var cTamanoCero = DocCliente(cliente.Id, EstadoDocumento.Pendiente, tamano: 0);
        var cCompartidoActivo = DocCliente(cliente.Id, EstadoDocumento.Pendiente, rutaCompartida);
        var cCompartidoBorrado = DocCliente(cliente.Id, EstadoDocumento.Pendiente, rutaCompartida.ToUpperInvariant().Replace('/', '\\'));
        var cVerificadoIncompleto = DocCliente(cliente.Id, EstadoDocumento.Verificado);
        var cRechazadoSinMotivo = DocCliente(cliente.Id, EstadoDocumento.Rechazado);
        ctx.AddRange(cSano, cSanoVerificado, cSanoRechazado, cDeBaja, cTamanoCero, cCompartidoActivo, cCompartidoBorrado,
            cVerificadoIncompleto, cRechazadoSinMotivo);

        var gSano = Emitido(EstadoDocumentoGenerado.Generado, cliente.Id);
        var gOriginal = Emitido(EstadoDocumentoGenerado.Reemplazado);
        var gNuevo = Emitido(EstadoDocumentoGenerado.Firmado);
        gNuevo.FirmasJson = "[{\"rol\":\"cliente\"}]";
        var gReemplazadoSinReemplazo = Emitido(EstadoDocumentoGenerado.Reemplazado);
        var gVigenteReemplazado = Emitido(EstadoDocumentoGenerado.Generado);
        var gNoReciproco = Emitido(EstadoDocumentoGenerado.Reemplazado);
        var gNuevoSinVuelta = Emitido(EstadoDocumentoGenerado.Generado);
        var gCanceladoSinMotivo = Emitido(EstadoDocumentoGenerado.Cancelado);
        var gFirmadoSinFirmas = Emitido(EstadoDocumentoGenerado.Firmado);
        var gSinHuella = Emitido(EstadoDocumentoGenerado.Generado);
        gSinHuella.ContentHash = null;
        var gDeClienteDeBaja = Emitido(EstadoDocumentoGenerado.Generado, clienteBaja.Id);
        ctx.AddRange(gSano, gOriginal, gNuevo, gReemplazadoSinReemplazo, gVigenteReemplazado, gNoReciproco, gNuevoSinVuelta,
            gCanceladoSinMotivo, gFirmadoSinFirmas, gSinHuella, gDeClienteDeBaja);
        await ctx.SaveChangesAsync();

        // Vínculos y bajas lógicas con SQL directo: son estados que ningún flujo vigente produce.
        await ctx.Database.ExecuteSqlInterpolatedAsync($"UPDATE DocumentosGenerados SET ReemplazadoPorDocumentoId = {gNuevo.Id} WHERE Id = {gOriginal.Id}");
        await ctx.Database.ExecuteSqlInterpolatedAsync($"UPDATE DocumentosGenerados SET ReemplazaADocumentoId = {gOriginal.Id} WHERE Id = {gNuevo.Id}");
        await ctx.Database.ExecuteSqlInterpolatedAsync($"UPDATE DocumentosGenerados SET ReemplazadoPorDocumentoId = {gSano.Id} WHERE Id = {gVigenteReemplazado.Id}");
        await ctx.Database.ExecuteSqlInterpolatedAsync($"UPDATE DocumentosGenerados SET ReemplazadoPorDocumentoId = {gNuevoSinVuelta.Id} WHERE Id = {gNoReciproco.Id}");
        await ctx.Database.ExecuteSqlInterpolatedAsync($"UPDATE DocumentosCliente SET IsDeleted = 1 WHERE Id = {cCompartidoBorrado.Id}");
        await ctx.Database.ExecuteSqlInterpolatedAsync($"UPDATE Clientes SET IsDeleted = 1 WHERE Id = {clienteBaja.Id}");

        var casos = new List<(string, int)>
        {
            ("DOC-C1", cDeBaja.Id),
            ("DOC-C2", cTamanoCero.Id),
            ("DOC-C3", cCompartidoActivo.Id),
            ("DOC-C3", cCompartidoBorrado.Id),
            ("DOC-C4", cVerificadoIncompleto.Id),
            ("DOC-C5", cRechazadoSinMotivo.Id),
            ("DOC-E1", gReemplazadoSinReemplazo.Id),
            ("DOC-E2", gVigenteReemplazado.Id),
            ("DOC-E3", gNoReciproco.Id),
            ("DOC-E4", gCanceladoSinMotivo.Id),
            ("DOC-E5", gFirmadoSinFirmas.Id),
            ("DOC-E6", gSinHuella.Id),
            ("DOC-E7", gDeClienteDeBaja.Id)
        };
        var sanos = new List<(string, int)>
        {
            ("DOC-C", cSano.Id), ("DOC-C", cSanoVerificado.Id), ("DOC-C", cSanoRechazado.Id),
            ("DOC-E", gSano.Id), ("DOC-E", gOriginal.Id), ("DOC-E", gNuevo.Id)
        };
        return (casos, sanos);
    }
}
