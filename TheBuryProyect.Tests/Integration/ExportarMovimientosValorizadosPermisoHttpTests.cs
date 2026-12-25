using System.Net;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// SEG-003: el Excel de Movimientos valorizados exigía solo <c>reportes.export</c> mientras su pantalla exige <c>reportes.stock</c>:
/// quien no podía ver el reporte lo bajaba igual. Ahora exige los dos (y <c>reportes.view</c>, el de todo el controlador).
/// </summary>
[Collection("HttpIntegration.1")]
public class ExportarMovimientosValorizadosPermisoHttpTests(CustomWebApplicationFactory factory)
    : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    private const string Url = "/Reporte/ExportarMovimientosValorizadosExcel";

    public Task InitializeAsync() => factory.SembrarPermisosAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task ConExportarSinStock_Devuelve403()
    {
        using var client = await factory.ClienteConPermisosAsync("reportes.view", "reportes.export");

        var respuesta = await client.GetAsync(Url);

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
    }

    [Fact]
    public async Task ConStockSinExportar_Devuelve403()
    {
        using var client = await factory.ClienteConPermisosAsync("reportes.view", "reportes.stock");

        var respuesta = await client.GetAsync(Url);

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
    }

    [Fact]
    public async Task ConExportarYStock_DevuelveElExcel()
    {
        using var client = await factory.ClienteConPermisosAsync("reportes.view", "reportes.export", "reportes.stock");

        var respuesta = await client.GetAsync(Url);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", respuesta.Content.Headers.ContentType?.MediaType);
    }
}
