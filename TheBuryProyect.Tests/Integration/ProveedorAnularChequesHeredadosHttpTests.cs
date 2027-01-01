using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// B-6 (P-44), por HTTP real: la ficha del proveedor ofrece «Anular los cheques» solo con cheques emitidos vigentes y con
/// <c>cheques.cancel</c>. El POST <c>Proveedor/AnularChequesHeredados</c> exige ese permiso y antiforgery, pide el motivo, anula los
/// vigentes que no respaldan un pago, deja la auditoría y vuelve a la ficha con el aviso. Después, la baja del proveedor procede.
/// </summary>
[Collection("HttpIntegration.1")]
public class ProveedorAnularChequesHeredadosHttpTests(CustomWebApplicationFactory factory)
    : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    private static long _cuit = 30_730_000_000;

    private static readonly string[] VerCheques = ["proveedores.view", "cheques.view"];

    public Task InitializeAsync() => factory.SembrarPermisosAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<(int Id, string Nombre)> ProveedorConChequesAsync(params (string Numero, EstadoCheque Estado)[] cheques)
    {
        using var scope = factory.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var cuit = Interlocked.Increment(ref _cuit).ToString();
        var proveedor = new Proveedor { Cuit = cuit, RazonSocial = $"Proveedor Cheques {cuit}", Activo = true };
        ctx.Proveedores.Add(proveedor);
        await ctx.SaveChangesAsync();
        foreach (var (numero, estado) in cheques)
            ctx.Cheques.Add(new Cheque
            {
                ProveedorId = proveedor.Id, Numero = $"{numero}-{cuit}", Banco = "Banco QA", Monto = 100m, Estado = estado,
                FechaEmision = DateTime.UtcNow.Date
            });
        await ctx.SaveChangesAsync();
        return (proveedor.Id, proveedor.RazonSocial);
    }

    private async Task<List<(string Numero, EstadoCheque Estado, string? Observaciones)>> ChequesAsync(int proveedorId)
    {
        using var scope = factory.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return (await ctx.Cheques.AsNoTracking().Where(c => c.ProveedorId == proveedorId).OrderBy(c => c.Id)
                .Select(c => new { c.Numero, c.Estado, c.Observaciones }).ToListAsync())
            .Select(c => (c.Numero, c.Estado, c.Observaciones)).ToList();
    }

    private async Task<int> EventosAsync(int proveedorId)
    {
        using var scope = factory.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var entidades = await ctx.Cheques.AsNoTracking().Where(c => c.ProveedorId == proveedorId).Select(c => "Cheque:" + c.Id).ToListAsync();
        return await ctx.Set<SeguridadEventoAuditoria>().AsNoTracking()
            .CountAsync(e => e.Accion == "AnularChequeHeredado" && entidades.Contains(e.Entidad));
    }

    private static async Task<string> PaginaAsync(HttpClient client, string ruta)
    {
        var respuesta = await client.GetAsync(ruta);
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        return WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());
    }

    private static string? Formulario(string html)
    {
        var m = Regex.Match(html, "<form[^>]*action=\"/Proveedor/AnularChequesHeredados/\\d+\".*?</form>", RegexOptions.Singleline);
        return m.Success ? m.Value : null;
    }

    private static Task<HttpResponseMessage> AnularAsync(HttpClient client, int id, string motivo) =>
        client.PostFormularioAsync($"/Proveedor/AnularChequesHeredados/{id}", ("motivo", motivo));

    [Fact]
    public async Task ConPermiso_AnulaLosVigentesDesdeLaFicha_YLaBajaProcedeDespues()
    {
        var (id, nombre) = await ProveedorConChequesAsync(("H1", EstadoCheque.Emitido), ("H2", EstadoCheque.Entregado), ("H3", EstadoCheque.Cobrado));
        using var client = await factory.ClienteConPermisosAsync([.. VerCheques, "cheques.cancel", "proveedores.delete"]);

        var ficha = await PaginaAsync(client, $"/Proveedor/Details/{id}");
        var formulario = Formulario(ficha);
        Assert.NotNull(formulario);
        Assert.Contains("Tiene 2 cheques emitidos vigentes", ficha);
        Assert.Contains("name=\"motivo\"", formulario);
        Assert.Contains("required", formulario);
        Assert.Contains("data-confirm-tone=\"danger\"", formulario);
        Assert.Contains($"data-confirm-message=\"Se anulan los cheques vigentes de {nombre} que no respaldan un pago. No se puede deshacer.\"", formulario);

        var respuesta = await AnularAsync(client, id, "cheques del sistema anterior");

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.Equal($"/Proveedor/Details/{id}", respuesta.Headers.Location!.OriginalString);
        ficha = await PaginaAsync(client, respuesta.Headers.Location!.OriginalString);
        Assert.Contains("Anulaste 2 cheques: n.º H1-", ficha);
        Assert.Null(Formulario(ficha)); // sin cheques vigentes, el bloque ya no se dibuja

        var cheques = await ChequesAsync(id);
        Assert.Equal([EstadoCheque.Anulado, EstadoCheque.Anulado, EstadoCheque.Cobrado], cheques.Select(c => c.Estado));
        Assert.EndsWith(": cheques del sistema anterior", cheques[0].Observaciones);
        Assert.Equal(2, await EventosAsync(id));

        // Con los cheques anulados, nada más impide la baja.
        respuesta = await client.PostFormularioAsync($"/Proveedor/Delete/{id}");
        using var scope = factory.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.True(await ctx.Proveedores.IgnoreQueryFilters().Where(p => p.Id == id).Select(p => p.IsDeleted).SingleAsync());
    }

    [Fact]
    public async Task SinElPermisoDeAnularCheques_NoSeOfrece_YElPostDa403()
    {
        var (id, _) = await ProveedorConChequesAsync(("S1", EstadoCheque.Emitido));
        using var client = await factory.ClienteConPermisosAsync(VerCheques);

        var ficha = await PaginaAsync(client, $"/Proveedor/Details/{id}");
        Assert.Null(Formulario(ficha));
        Assert.Contains("Cheques vigentes", ficha); // el dato se sigue viendo con cheques.view

        var respuesta = await AnularAsync(client, id, "limpieza");

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
        Assert.Equal(EstadoCheque.Emitido, (await ChequesAsync(id)).Single().Estado);
    }

    [Fact]
    public async Task SinMotivo_VuelveALaFichaConElMensaje_YNoAnulaNada()
    {
        var (id, _) = await ProveedorConChequesAsync(("M1", EstadoCheque.Emitido));
        using var client = await factory.ClienteConPermisosAsync([.. VerCheques, "cheques.cancel"]);

        var respuesta = await AnularAsync(client, id, "   ");

        Assert.Equal($"/Proveedor/Details/{id}", respuesta.Headers.Location!.OriginalString);
        Assert.Contains("Escribí el motivo por el que anulás los cheques.", await PaginaAsync(client, respuesta.Headers.Location!.OriginalString));
        Assert.Equal(EstadoCheque.Emitido, (await ChequesAsync(id)).Single().Estado);
        Assert.Equal(0, await EventosAsync(id));
    }

    [Fact]
    public async Task SinAntiforgery_SeRechaza_YNoAnulaNada()
    {
        var (id, _) = await ProveedorConChequesAsync(("A1", EstadoCheque.Emitido));
        using var client = await factory.ClienteConPermisosAsync([.. VerCheques, "cheques.cancel"]);

        var respuesta = await client.PostAsync($"/Proveedor/AnularChequesHeredados/{id}",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["motivo"] = "limpieza" }));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Equal(EstadoCheque.Emitido, (await ChequesAsync(id)).Single().Estado);
    }
}
