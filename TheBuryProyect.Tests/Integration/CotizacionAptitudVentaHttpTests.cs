using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Models;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Cierre residual (punto 2), por el pipeline HTTP real: lo que el Cotizador informa de Crédito personal
/// (<c>GET /api/cotizacion/aptitud-credito</c>) incluye la validación de venta que la conversión vuelve a correr
/// (<c>IValidacionVentaService.ValidarVentaCreditoPersonalAsync</c>). Caso del dataset E2E: con la validación de cupo de la
/// aptitud desactivada (<c>ValidarLimiteCredito = false</c>) el cliente sale «Apto», pero la conversión rechaza porque su
/// puntaje no tiene límite configurado. La aptitud del cliente no cambia (mismos campos y valores); el dato nuevo es <c>venta</c>.
/// </summary>
[Collection("HttpIntegration.2")]
public class CotizacionAptitudVentaHttpTests : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    private const string MotivoSinLimite = "No hay límite de crédito configurado para el puntaje del cliente.";
    private const int PuntajeSinLimite = 3;
    private const int PuntajeConLimite = 0;
    private static int _counter = 61000;
    private readonly CustomWebApplicationFactory _factory;

    public CotizacionAptitudVentaHttpTests(CustomWebApplicationFactory factory) => _factory = factory;

    public async Task InitializeAsync()
    {
        await _factory.SeedTestUserAsync();
        await using var ctx = await NuevoContextoAsync();
        var config = await ctx.ConfiguracionesCredito.OrderByDescending(c => c.Id).FirstOrDefaultAsync();
        if (config == null)
        {
            config = new ConfiguracionCredito();
            ctx.ConfiguracionesCredito.Add(config);
        }
        // Mismo escenario que el dataset E2E (ClienteAptitudPunitorioE2ESeeder): sin documentación, cupo, mora ni referencias.
        config.ValidarDocumentacion = false;
        config.ValidarLimiteCredito = false;
        config.ValidarMora = false;
        config.ReferenciasVerificadasMinimas = 0;
        foreach (var (puntaje, limite) in new[] { (PuntajeConLimite, 500_000m), (PuntajeSinLimite, 0m) })
        {
            var preset = await ctx.PuntajesCreditoLimite.FirstOrDefaultAsync(p => p.Puntaje == puntaje);
            if (preset == null)
            {
                preset = new PuntajeCreditoLimite { Puntaje = puntaje, Activo = true, FechaActualizacion = DateTime.UtcNow, UsuarioActualizacion = "seed" };
                ctx.PuntajesCreditoLimite.Add(preset);
            }
            preset.LimiteMonto = limite;
        }
        await ctx.SaveChangesAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<AppDbContext> NuevoContextoAsync()
    {
        var scope = _factory.Services.CreateScope();
        var factory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>();
        return await factory.CreateDbContextAsync();
    }

    private async Task<(int ClienteId, int ProductoId)> SeedClienteYProductoAsync(int puntaje)
    {
        var n = Interlocked.Increment(ref _counter);
        await using var ctx = await NuevoContextoAsync();
        var cat = new Categoria { Codigo = $"CAV{n}", Nombre = $"CatAV{n}" };
        var mar = new Marca { Codigo = $"MAV{n}", Nombre = $"MarAV{n}" };
        ctx.Categorias.Add(cat);
        ctx.Marcas.Add(mar);
        await ctx.SaveChangesAsync();
        var prod = new Producto
        {
            Codigo = $"AV{n}", Nombre = $"ProdAV{n}", PrecioVenta = 1_000m, StockActual = 50, CategoriaId = cat.Id, MarcaId = mar.Id
        };
        // BCRA consultado ayer con éxito: la evaluación usa la caché y no sale a la red.
        var cli = new Cliente
        {
            Nombre = "Aptitud", Apellido = $"Venta{n}", TipoDocumento = "DNI", NumeroDocumento = $"7{n}", Telefono = "3415552000",
            NivelRiesgo = NivelRiesgoCredito.AprobadoTotal, PuntajeCliente = puntaje, Activo = true, CuilCuit = "20123456786",
            SituacionCrediticiaBcra = 1, SituacionCrediticiaConsultaOk = true,
            SituacionCrediticiaUltimaConsultaUtc = DateTime.UtcNow.AddDays(-1),
            SituacionCrediticiaBcraUltimoExito = 1, SituacionCrediticiaUltimoExitoUtc = DateTime.UtcNow.AddDays(-1)
        };
        ctx.Productos.Add(prod);
        ctx.Clientes.Add(cli);
        await ctx.SaveChangesAsync();
        return (cli.Id, prod.Id);
    }

    private async Task<int> SeedCotizacionCreditoAsync(int clienteId, int productoId)
    {
        var n = Interlocked.Increment(ref _counter);
        await using var ctx = await NuevoContextoAsync();
        var cotizacion = new Cotizacion
        {
            Numero = $"COT-AV-{n}", Fecha = DateTime.UtcNow, Estado = EstadoCotizacion.Emitida, ClienteId = clienteId,
            Subtotal = 1_000m, TotalBase = 1_000m, MedioPagoSeleccionado = CotizacionMedioPagoTipo.CreditoPersonal,
            CantidadCuotasSeleccionada = 6,
            Detalles =
            {
                new CotizacionDetalle
                {
                    ProductoId = productoId, CodigoProductoSnapshot = $"AV{n}", NombreProductoSnapshot = $"ProdAV{n}",
                    Cantidad = 1, PrecioUnitarioSnapshot = 1_000m, Subtotal = 1_000m
                }
            }
        };
        ctx.Cotizaciones.Add(cotizacion);
        await ctx.SaveChangesAsync();
        return cotizacion.Id;
    }

    private static async Task<JsonElement> AptitudAsync(HttpClient client, int clienteId, decimal monto)
    {
        var resp = await client.GetAsync($"/api/cotizacion/aptitud-credito?clienteId={clienteId}&monto={monto.ToString(System.Globalization.CultureInfo.InvariantCulture)}");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        return JsonDocument.Parse(await resp.Content.ReadAsStringAsync()).RootElement.Clone();
    }

    [Fact]
    public async Task AptitudCredito_PuntajeSinLimite_InformaQueLaVentaNoEsViableConElMismoMotivoQueLaConversion()
    {
        var (clienteId, productoId) = await SeedClienteYProductoAsync(PuntajeSinLimite);
        var client = _factory.CreateAuthenticatedClient();

        var aptitud = await AptitudAsync(client, clienteId, 1_000m);

        // La aptitud del cliente queda como estaba (la validación de cupo está desactivada en la configuración)...
        Assert.True(aptitud.GetProperty("apto").GetBoolean());
        Assert.False(aptitud.GetProperty("cupoEvaluado").GetBoolean());
        // ...y además se informa lo que exige la venta: no viable, con el texto del servidor.
        var venta = aptitud.GetProperty("venta");
        Assert.True(venta.GetProperty("noViable").GetBoolean());
        var motivos = venta.GetProperty("motivos").EnumerateArray().Select(m => m.GetString()).ToList();
        Assert.Contains(MotivoSinLimite, motivos);

        // La conversión de esa misma situación rechaza con ese mismo texto.
        var cotizacionId = await SeedCotizacionCreditoAsync(clienteId, productoId);
        var conversion = await client.PostAsJsonAsync($"/api/cotizacion/{cotizacionId}/conversion/convertir",
            new { usarPrecioCotizado = true, confirmarAdvertencias = true, confirmarVenta = false, facturar = false });
        Assert.Equal(HttpStatusCode.BadRequest, conversion.StatusCode);
        var errores = JsonDocument.Parse(await conversion.Content.ReadAsStringAsync()).RootElement.GetProperty("errores")
            .EnumerateArray().Select(e => e.GetString() ?? string.Empty).ToList();
        Assert.Contains(errores, e => e.Contains(MotivoSinLimite, StringComparison.Ordinal));
    }

    [Fact]
    public async Task AptitudCredito_PuntajeConLimite_LaVentaSigueDisponible()
    {
        var (clienteId, _) = await SeedClienteYProductoAsync(PuntajeConLimite);
        var client = _factory.CreateAuthenticatedClient();

        var aptitud = await AptitudAsync(client, clienteId, 1_000m);

        Assert.True(aptitud.GetProperty("apto").GetBoolean());
        var venta = aptitud.GetProperty("venta");
        Assert.False(venta.GetProperty("noViable").GetBoolean());
        Assert.False(venta.GetProperty("requiereAutorizacion").GetBoolean());
        Assert.Empty(venta.GetProperty("motivos").EnumerateArray());
    }

    // Revisión de Codex (cierre residual): la vista previa es un GET con cotizaciones.view. La validación de venta que la
    // conversión corre refresca BCRA/Veraz y guarda la situación del cliente; esa actualización exige clientes.edit o
    // clientes.consultbcra por POST. Con la caché vencida, el GET no debe consultar afuera ni escribir en el cliente.
    [Fact]
    public async Task AptitudCredito_ConCacheBcraVencida_NoActualizaLaSituacionDelCliente()
    {
        var (clienteId, _) = await SeedClienteYProductoAsync(PuntajeSinLimite);
        await using (var ctx = await NuevoContextoAsync())
        {
            // Sin CUIL y sin consulta previa: un refresco guardaría «CUIL no cargado» con la fecha de consulta (sin red).
            var cli = await ctx.Clientes.SingleAsync(c => c.Id == clienteId);
            cli.CuilCuit = null;
            cli.SituacionCrediticiaBcra = null;
            cli.SituacionCrediticiaDescripcion = null;
            cli.SituacionCrediticiaConsultaOk = null;
            cli.SituacionCrediticiaUltimaConsultaUtc = null;
            await ctx.SaveChangesAsync();
        }
        var client = _factory.CreateAuthenticatedClient();

        var aptitud = await AptitudAsync(client, clienteId, 1_000m);

        Assert.Equal(JsonValueKind.Object, aptitud.GetProperty("venta").ValueKind);
        await using var verificar = await NuevoContextoAsync();
        var despues = await verificar.Clientes.AsNoTracking().SingleAsync(c => c.Id == clienteId);
        Assert.Null(despues.SituacionCrediticiaUltimaConsultaUtc);
        Assert.Null(despues.SituacionCrediticiaDescripcion);
        Assert.Null(despues.SituacionCrediticiaConsultaOk);
    }

    [Fact]
    public async Task AptitudCredito_SinMonto_NoEvaluaLaVenta()
    {
        var (clienteId, _) = await SeedClienteYProductoAsync(PuntajeSinLimite);
        var client = _factory.CreateAuthenticatedClient();

        var aptitud = await AptitudAsync(client, clienteId, 0m);

        Assert.True(aptitud.GetProperty("apto").GetBoolean());
        Assert.Equal(JsonValueKind.Null, aptitud.GetProperty("venta").ValueKind);
    }
}
