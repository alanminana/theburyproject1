using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Documentos;
using TheBuryProject.Services.Interfaces;

namespace TheBuryProject.Tests.Integration;

/// <summary>Usuario con todos los permisos documentales salvo los indicados.</summary>
internal sealed class DocUserSinPermisosStub(params string[] negados) : ICurrentUserService
{
    public string GetUsername() => "tester";
    public string GetUserId() => "tester-id";
    public bool IsAuthenticated() => true;
    public string? GetEmail() => "tester@test.local";
    public bool IsInRole(string role) => false;
    public bool HasPermission(string modulo, string accion) => !negados.Contains($"{modulo}.{accion}", StringComparer.OrdinalIgnoreCase);
    public string? GetIpAddress() => "127.0.0.1";
}

/// <summary>
/// DEF-01 (A6): el control de «Regenerar firmados» vive en el motor documental, no solo en la vista. Sin
/// documentos.regeneratesigned un documento Firmado no se reemplaza ni con la confirmación explícita; uno no firmado se regenera igual
/// que antes.
/// </summary>
public class DocumentoRegenerarFirmadoPermisoTests : DocumentoTestBase
{
    private DocumentoService MotorSinRegenerarFirmados() => new(
        Context, new DocumentoContextoBuilder(Context), new DocumentoNumeracionService(Context, NullLogger<DocumentoNumeracionService>.Instance),
        new DocumentoPdfService(), new DocUserSinPermisosStub("documentos.regeneratesigned"), Auditoria, RelojComercial.Sistema,
        NullLogger<DocumentoService>.Instance);

    private async Task<(int Contrato, int Pagare)> EmitirYFirmarPagareAsync()
    {
        await SembrarConfiguracionInicialAsync();
        var venta = await SembrarVentaAsync();
        var generados = (await EmitirVentaAsync(venta.Id)).Generados;
        var contrato = generados.First(d => d.TipoDocumentoId == Context.TiposDocumento.First(t => t.Codigo == "CONTRATO").Id);
        var pagare = generados.First(d => d.TipoDocumentoId == Context.TiposDocumento.First(t => t.Codigo == "PAGARE").Id);
        await Motor.FirmarAsync(pagare.Id, "firmante", "Juan Perez");
        Assert.Equal(EstadoDocumentoGenerado.Firmado, (await Motor.ObtenerAsync(pagare.Id))!.Estado);
        return (contrato.Id, pagare.Id);
    }

    [Fact]
    public async Task SinRegenerarFirmados_UnFirmadoNoSeReemplaza_NiConConfirmacion()
    {
        var (_, pagare) = await EmitirYFirmarPagareAsync();

        var ex = await Assert.ThrowsAsync<DocumentoException>(() =>
            MotorSinRegenerarFirmados().RegenerarAsync(pagare, "Reemplazo pedido", confirmarSobreFirmado: true));

        Assert.Equal(DocumentoErrores.Operacion, ex.Codigo);
        Assert.Contains("requiere el permiso «Regenerar firmados»", ex.Message);
        Context.ChangeTracker.Clear();
        Assert.Equal(EstadoDocumentoGenerado.Firmado, (await Context.DocumentosGenerados.AsNoTracking().SingleAsync(d => d.Id == pagare)).Estado);
        Assert.False(await Context.DocumentosGenerados.AnyAsync(d => d.ReemplazaADocumentoId == pagare));
        Assert.DoesNotContain(Auditoria.Eventos, e => e.Accion == "regenerar");
    }

    [Fact]
    public async Task SinRegenerarFirmados_UnNoFirmadoSeRegeneraComoAntes()
    {
        var (contrato, _) = await EmitirYFirmarPagareAsync();

        var nuevo = await MotorSinRegenerarFirmados().RegenerarAsync(contrato, "Corrección de domicilio");

        Assert.Equal(contrato, nuevo.ReemplazaADocumentoId);
        Context.ChangeTracker.Clear();
        Assert.Equal(EstadoDocumentoGenerado.Reemplazado, (await Context.DocumentosGenerados.AsNoTracking().SingleAsync(d => d.Id == contrato)).Estado);
    }

    [Fact]
    public async Task SinRegenerarFirmados_UnFirmadoNoSeCancela_YUnNoFirmadoSi()
    {
        // SEG-002: cancelar a mano un firmado no saltea «Regenerar firmados» (la invalidación excluye los cancelados).
        var (contrato, pagare) = await EmitirYFirmarPagareAsync();

        var ex = await Assert.ThrowsAsync<DocumentoException>(() => MotorSinRegenerarFirmados().CancelarAsync(pagare, "Firmado con un error"));
        await MotorSinRegenerarFirmados().CancelarAsync(contrato, "Datos del cliente incorrectos");

        Assert.Contains("requiere el permiso «Regenerar firmados»", ex.Message);
        Context.ChangeTracker.Clear();
        Assert.Equal(EstadoDocumentoGenerado.Firmado, (await Context.DocumentosGenerados.AsNoTracking().SingleAsync(d => d.Id == pagare)).Estado);
        Assert.Equal(EstadoDocumentoGenerado.Cancelado, (await Context.DocumentosGenerados.AsNoTracking().SingleAsync(d => d.Id == contrato)).Estado);
        await Motor.CancelarAsync(pagare, "Firmado con un error");                     // con el permiso, como antes
        Context.ChangeTracker.Clear();
        Assert.Equal(EstadoDocumentoGenerado.Cancelado, (await Context.DocumentosGenerados.AsNoTracking().SingleAsync(d => d.Id == pagare)).Estado);
    }

    [Fact]
    public async Task ConRegenerarFirmados_UnFirmadoSeReemplazaConLaConfirmacion()
    {
        var (_, pagare) = await EmitirYFirmarPagareAsync();

        // Sin la confirmación explícita sigue sin reemplazarse, aun con el permiso.
        await Assert.ThrowsAsync<DocumentoException>(() => Motor.RegenerarAsync(pagare, "Reemplazo pedido"));
        var nuevo = await Motor.RegenerarAsync(pagare, "Reemplazo pedido", confirmarSobreFirmado: true);

        Assert.Equal(pagare, nuevo.ReemplazaADocumentoId);
        Assert.Equal(EstadoDocumentoGenerado.PendienteFirma, nuevo.Estado);
    }
}
