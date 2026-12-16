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
/// (<c>IValidacionVentaService.ValidarVentaCreditoPersonalAsync</c>). La aptitud del cliente no cambia (mismos campos y
/// valores); el dato nuevo es <c>venta</c>.
/// Última tanda (R-D1, decisión del propietario 2026-12-15): con la validación del límite desactivada
/// (<c>ValidarLimiteCredito = false</c>, como en el dataset E2E) se opera sin límite configurado, es decir, cuando el cupo del
/// puntaje está desactivado en la configuración. Un cupo explícito de $0 sigue cerrando el crédito (decisión 2026-11-22), un
/// límite mayor a $0 sigue controlándose, y BCRA y documentación siguen bloqueando.
/// </summary>
[Collection("HttpIntegration.2")]
public class CotizacionAptitudVentaHttpTests : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    private const string MotivoSinLimite = "No hay límite de crédito configurado para el puntaje del cliente.";
    private const string MotivoExcede = "Excede el crédito disponible por puntaje.";
    private const int PuntajeSinLimite = 3;          // cupo explícito de $0: crédito cerrado
    private const int PuntajeConLimite = 0;
    private const int PuntajeLimiteChico = 1;
    private const int PuntajeCupoDesactivado = 4;    // sin límite configurado (R-D1)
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
        foreach (var (puntaje, limite, activo) in new[]
                 {
                     (PuntajeConLimite, 500_000m, true), (PuntajeSinLimite, 0m, true), (PuntajeLimiteChico, 800m, true),
                     (PuntajeCupoDesactivado, 0m, false)
                 })
        {
            var preset = await ctx.PuntajesCreditoLimite.FirstOrDefaultAsync(p => p.Puntaje == puntaje);
            if (preset == null)
            {
                preset = new PuntajeCreditoLimite { Puntaje = puntaje, Activo = true, FechaActualizacion = DateTime.UtcNow, UsuarioActualizacion = "seed" };
                ctx.PuntajesCreditoLimite.Add(preset);
            }
            preset.LimiteMonto = limite;
            preset.Activo = activo;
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

    private static async Task<HttpResponseMessage> ConvertirSinConfirmarAsync(HttpClient client, int cotizacionId)
        => await client.PostAsJsonAsync($"/api/cotizacion/{cotizacionId}/conversion/convertir",
            new { usarPrecioCotizado = true, confirmarAdvertencias = true, confirmarVenta = false, facturar = false });

    private static async Task<List<string>> ErroresAsync(HttpResponseMessage resp)
        => JsonDocument.Parse(await resp.Content.ReadAsStringAsync()).RootElement.GetProperty("errores")
            .EnumerateArray().Select(e => e.GetString() ?? string.Empty).ToList();

    private static List<string?> MotivosVenta(JsonElement aptitud)
        => aptitud.GetProperty("venta").GetProperty("motivos").EnumerateArray().Select(m => m.GetString()).ToList();

    // Cupo explícito de $0 con la validación del límite desactivada: el crédito sigue cerrado (decisión 2026-11-22, que R-D1 no
    // cambia) y el Cotizador lo informa con el mismo motivo que da la conversión.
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

    // R-D1: sin límite configurado (el cupo del puntaje está desactivado) y con la validación del límite desactivada, la venta
    // se opera sin límite. Antes exigía un límite («No hay límite de crédito configurado...») y la conversión rechazaba.
    [Fact]
    public async Task AptitudCredito_ValidacionDeLimiteDesactivadaYCupoDelPuntajeDesactivado_LaVentaEsViableYLaConversionAvanza()
    {
        var (clienteId, productoId) = await SeedClienteYProductoAsync(PuntajeCupoDesactivado);
        var client = _factory.CreateAuthenticatedClient();

        var aptitud = await AptitudAsync(client, clienteId, 1_000m);

        Assert.True(aptitud.GetProperty("apto").GetBoolean());
        Assert.False(aptitud.GetProperty("cupoEvaluado").GetBoolean());
        var venta = aptitud.GetProperty("venta");
        Assert.False(venta.GetProperty("noViable").GetBoolean());
        Assert.DoesNotContain(MotivoSinLimite, MotivosVenta(aptitud));

        var cotizacionId = await SeedCotizacionCreditoAsync(clienteId, productoId);
        var conversion = await ConvertirSinConfirmarAsync(client, cotizacionId);
        var cuerpo = await conversion.Content.ReadAsStringAsync();
        Assert.True(conversion.StatusCode == HttpStatusCode.OK, cuerpo);
        Assert.DoesNotContain(MotivoSinLimite, cuerpo);
    }

    // R-D1 conserva el control de un límite configurado: agotado, la venta sigue rechazada, ahora con el motivo real
    // (antes, con la validación desactivada, el límite no se leía y salía «No hay límite de crédito configurado»).
    // Punto 2: el Cotizador informa lo mismo que exige la conversión.
    [Fact]
    public async Task AptitudCredito_ValidacionDesactivadaYLimiteConfiguradoAgotado_LaVentaSigueRechazadaConElMismoMotivoQueLaConversion()
    {
        var (clienteId, productoId) = await SeedClienteYProductoAsync(PuntajeLimiteChico);
        await SeedCreditoVigenteAsync(clienteId, 800m);
        var client = _factory.CreateAuthenticatedClient();

        var aptitud = await AptitudAsync(client, clienteId, 1_000m);

        Assert.True(aptitud.GetProperty("apto").GetBoolean());
        Assert.True(aptitud.GetProperty("venta").GetProperty("noViable").GetBoolean());
        var motivos = MotivosVenta(aptitud);
        Assert.Contains(motivos, m => m != null && m.StartsWith(MotivoExcede, StringComparison.Ordinal));
        Assert.DoesNotContain(MotivoSinLimite, motivos);

        var cotizacionId = await SeedCotizacionCreditoAsync(clienteId, productoId);
        var conversion = await ConvertirSinConfirmarAsync(client, cotizacionId);
        Assert.Equal(HttpStatusCode.BadRequest, conversion.StatusCode);
        Assert.Contains(await ErroresAsync(conversion), e => e.Contains(MotivoExcede, StringComparison.Ordinal));
    }

    // R-D1 conserva los demás controles crediticios: sin límite configurado y con la validación desactivada, una
    // situación BCRA desfavorable o la documentación incompleta siguen bloqueando la venta.
    [Fact]
    public async Task AptitudCredito_ValidacionDesactivadaYPuntajeSinLimite_BcraDesfavorableSigueBloqueando()
    {
        var (clienteId, _) = await SeedClienteYProductoAsync(PuntajeCupoDesactivado);
        await using (var ctx = await NuevoContextoAsync())
        {
            var cli = await ctx.Clientes.SingleAsync(c => c.Id == clienteId);
            cli.SituacionCrediticiaBcra = 5;
            cli.SituacionCrediticiaBcraUltimoExito = 5;
            await ctx.SaveChangesAsync();
        }
        var client = _factory.CreateAuthenticatedClient();

        var aptitud = await AptitudAsync(client, clienteId, 1_000m);

        Assert.False(aptitud.GetProperty("apto").GetBoolean());
        Assert.True(aptitud.GetProperty("venta").GetProperty("noViable").GetBoolean());
    }

    [Fact]
    public async Task AptitudCredito_ValidacionDesactivadaYPuntajeSinLimite_DocumentacionIncompletaSigueBloqueando()
    {
        await using (var ctx = await NuevoContextoAsync())
        {
            var config = await ctx.ConfiguracionesCredito.OrderByDescending(c => c.Id).FirstAsync();
            config.ValidarDocumentacion = true;
            await ctx.SaveChangesAsync();
        }
        var (clienteId, _) = await SeedClienteYProductoAsync(PuntajeCupoDesactivado);
        var client = _factory.CreateAuthenticatedClient();

        var aptitud = await AptitudAsync(client, clienteId, 1_000m);

        Assert.True(aptitud.GetProperty("venta").GetProperty("noViable").GetBoolean());
        Assert.DoesNotContain(MotivoSinLimite, MotivosVenta(aptitud));
    }

    private async Task SeedCreditoVigenteAsync(int clienteId, decimal saldo)
    {
        var n = Interlocked.Increment(ref _counter);
        await using var ctx = await NuevoContextoAsync();
        ctx.Creditos.Add(new Credito
        {
            ClienteId = clienteId, Numero = $"CRAV-{n}", Estado = EstadoCredito.Activo,
            MontoSolicitado = saldo, MontoAprobado = saldo, SaldoPendiente = saldo, CantidadCuotas = 1
        });
        await ctx.SaveChangesAsync();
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
