using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Última tanda (R-D2, decisión del propietario 2026-12-15): el Vendedor no tiene <c>cotizaciones.cancel</c> y no se le da.
/// Cuando cambia algo entre dos intentos de pasar a venta, el Cotizador guarda otra cotización; antes pedía cancelar la
/// anterior con <c>/cancelar</c>, que al Vendedor le devolvía 403 y la dejaba «Emitida» (una por cada cambio). Ahora el
/// guardado recibe la cotización que reemplaza y, en la misma operación, la deja «Cancelada» con el número de la nueva como
/// motivo, solo si sigue emitida, la guardó el mismo usuario y es del mismo cliente (el mismo cliente registrado o, sin cliente
/// registrado, el mismo DNI). Ningún permiso cambia, nada se borra y una cotización ya convertida en venta, de otra persona o de
/// otro cliente no se toca. Si el reemplazo falla, tampoco queda la nueva.
/// </summary>
[Collection("HttpIntegration.2")]
public class CotizacionReintentoReemplazoHttpTests : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    private static int _counter = 62000;
    private const string Dni = "30111222";   // cliente sin registrar de las cotizaciones de prueba
    private readonly CustomWebApplicationFactory _factory;

    public CotizacionReintentoReemplazoHttpTests(CustomWebApplicationFactory factory) => _factory = factory;

    public async Task InitializeAsync()
    {
        await _factory.SeedTestUserAsync();
        await _factory.SeedUserWithVentaSinDescuentoAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<AppDbContext> NuevoContextoAsync()
    {
        var scope = _factory.Services.CreateScope();
        var factory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>();
        return await factory.CreateDbContextAsync();
    }

    /// <summary>Vendedor: ver, crear y convertir cotizaciones (y operar ventas), sin <c>cotizaciones.cancel</c>.</summary>
    private HttpClient ClienteVendedor() => _factory.CreateClientWithUserId(CustomWebApplicationFactory.VentaSinDescuentoUserId);

    private async Task<int> SeedProductoAsync()
    {
        var n = Interlocked.Increment(ref _counter);
        await using var ctx = await NuevoContextoAsync();
        var cat = new Categoria { Codigo = $"CRR{n}", Nombre = $"CatRR{n}" };
        var mar = new Marca { Codigo = $"MRR{n}", Nombre = $"MarRR{n}" };
        ctx.Categorias.Add(cat);
        ctx.Marcas.Add(mar);
        await ctx.SaveChangesAsync();
        var prod = new Producto
        {
            Codigo = $"RR{n}", Nombre = $"ProdRR{n}", PrecioVenta = 1_000m, StockActual = 50, CategoriaId = cat.Id, MarcaId = mar.Id
        };
        ctx.Productos.Add(prod);
        await ctx.SaveChangesAsync();
        return prod.Id;
    }

    private static async Task<(int Id, string Numero)> GuardarAsync(
        HttpClient client, int productoId, int cantidad, int? reemplaza, string? dni = Dni)
    {
        var resp = await client.PostAsJsonAsync("/api/cotizacion/guardar", new
        {
            simulacion = new { productos = new[] { new { productoId, cantidad } } },
            dniClienteLibre = dni,
            reemplazaCotizacionId = reemplaza
        });
        var cuerpo = await resp.Content.ReadAsStringAsync();
        Assert.True(resp.StatusCode == HttpStatusCode.OK, cuerpo);
        var json = JsonDocument.Parse(cuerpo).RootElement;
        return (json.GetProperty("id").GetInt32(), json.GetProperty("numero").GetString()!);
    }

    private async Task<Cotizacion> LeerAsync(int id)
    {
        await using var ctx = await NuevoContextoAsync();
        return await ctx.Cotizaciones.AsNoTracking().SingleAsync(c => c.Id == id);
    }

    private async Task<int> SeedCotizacionAsync(
        int productoId, EstadoCotizacion estado, string creadaPor, int? clienteId = null, string? dni = Dni)
    {
        var n = Interlocked.Increment(ref _counter);
        await using var ctx = await NuevoContextoAsync();
        var cotizacion = new Cotizacion
        {
            Numero = $"COT-RR-{n}", Fecha = DateTime.UtcNow, Estado = estado, Subtotal = 1_000m, TotalBase = 1_000m, CreatedBy = creadaPor,
            ClienteId = clienteId,
            DniClienteLibre = clienteId is null ? dni : null,
            Detalles =
            {
                new CotizacionDetalle
                {
                    ProductoId = productoId, CodigoProductoSnapshot = $"RR{n}", NombreProductoSnapshot = $"ProdRR{n}",
                    Cantidad = 1, PrecioUnitarioSnapshot = 1_000m, Subtotal = 1_000m
                }
            }
        };
        ctx.Cotizaciones.Add(cotizacion);
        await ctx.SaveChangesAsync();
        return cotizacion.Id;
    }

    [Fact]
    public async Task ReintentoConCambios_SinPermisoDeCancelar_LaAnteriorQuedaCanceladaConElNumeroDeLaNueva()
    {
        var productoId = await SeedProductoAsync();
        using var vendedor = ClienteVendedor();

        var primera = await GuardarAsync(vendedor, productoId, cantidad: 1, reemplaza: null);
        var segunda = await GuardarAsync(vendedor, productoId, cantidad: 2, reemplaza: primera.Id);

        var anterior = await LeerAsync(primera.Id);
        Assert.Equal(EstadoCotizacion.Cancelada, anterior.Estado);
        Assert.Contains(segunda.Numero, anterior.MotivoCancelacion);
        Assert.False(anterior.IsDeleted);
        // Mismo rastro que la cancelación manual: quién y cuándo, además del motivo.
        Assert.Equal("testuser", anterior.UpdatedBy);
        Assert.NotNull(anterior.UpdatedAt);
        // La anterior conserva su contenido (trazabilidad): no se reescribe, se marca reemplazada.
        await using (var ctx = await NuevoContextoAsync())
        {
            var detalle = await ctx.Set<CotizacionDetalle>().AsNoTracking().SingleAsync(d => d.CotizacionId == primera.Id);
            Assert.Equal(1, detalle.Cantidad);
        }
        Assert.Equal(EstadoCotizacion.Emitida, (await LeerAsync(segunda.Id)).Estado);

        // El permiso no cambió: el Vendedor sigue sin poder cancelar una cotización por su cuenta.
        var cancelar = await vendedor.PostAsJsonAsync($"/api/cotizacion/{segunda.Id}/cancelar", new { motivo = "prueba" });
        Assert.Equal(HttpStatusCode.Forbidden, cancelar.StatusCode);
        Assert.Equal(EstadoCotizacion.Emitida, (await LeerAsync(segunda.Id)).Estado);
    }

    [Fact]
    public async Task Reemplazo_DeUnaCotizacionDeOtraPersona_NoLaToca()
    {
        var productoId = await SeedProductoAsync();
        var ajena = await SeedCotizacionAsync(productoId, EstadoCotizacion.Emitida, creadaPor: "otra-persona");
        using var vendedor = ClienteVendedor();

        await GuardarAsync(vendedor, productoId, cantidad: 1, reemplaza: ajena);

        var despues = await LeerAsync(ajena);
        Assert.Equal(EstadoCotizacion.Emitida, despues.Estado);
        Assert.Null(despues.MotivoCancelacion);
    }

    [Theory]
    [InlineData(EstadoCotizacion.ConvertidaAVenta)]
    [InlineData(EstadoCotizacion.Vencida)]
    public async Task Reemplazo_DeUnaCotizacionPropiaQueYaNoEstaEmitida_NoLaToca(EstadoCotizacion estado)
    {
        var productoId = await SeedProductoAsync();
        // El usuario de prueba se identifica como «testuser» (TestAuthHandler), como el que guarda.
        var propia = await SeedCotizacionAsync(productoId, estado, creadaPor: "testuser");
        using var vendedor = ClienteVendedor();

        await GuardarAsync(vendedor, productoId, cantidad: 1, reemplaza: propia);

        var despues = await LeerAsync(propia);
        Assert.Equal(estado, despues.Estado);
        Assert.Null(despues.MotivoCancelacion);
    }

    // El reemplazo solo alcanza a la cotización del mismo cliente: con el id de una cotización propia de otro cliente no se
    // puede cancelar nada guardando una cotización cualquiera.
    [Fact]
    public async Task Reemplazo_DeUnaCotizacionPropiaDeOtroCliente_NoLaToca()
    {
        var productoId = await SeedProductoAsync();
        int clienteId;
        await using (var ctx = await NuevoContextoAsync())
        {
            var n = Interlocked.Increment(ref _counter);
            var cliente = new Cliente
            {
                Nombre = "Reemplazo", Apellido = $"Otro{n}", TipoDocumento = "DNI", NumeroDocumento = $"6{n}", Activo = true
            };
            ctx.Clientes.Add(cliente);
            await ctx.SaveChangesAsync();
            clienteId = cliente.Id;
        }
        var deOtroCliente = await SeedCotizacionAsync(productoId, EstadoCotizacion.Emitida, creadaPor: "testuser", clienteId: clienteId);
        using var vendedor = ClienteVendedor();

        await GuardarAsync(vendedor, productoId, cantidad: 1, reemplaza: deOtroCliente);

        var despues = await LeerAsync(deOtroCliente);
        Assert.Equal(EstadoCotizacion.Emitida, despues.Estado);
        Assert.Null(despues.MotivoCancelacion);
    }

    // Sin cliente registrado, el cliente es el DNI: dos personas distintas sin registrar no son «el mismo cliente», y sin DNI no
    // se puede saber quién es, así que no se reemplaza nada.
    [Theory]
    [InlineData("30111222", "30111222", true)]
    [InlineData("30111222", "30999888", false)]
    [InlineData(null, null, false)]
    public async Task Reemplazo_SinClienteRegistrado_SoloConElMismoDni(string? dniAnterior, string? dniNueva, bool seCancela)
    {
        var productoId = await SeedProductoAsync();
        var anterior = await SeedCotizacionAsync(productoId, EstadoCotizacion.Emitida, creadaPor: "testuser", dni: dniAnterior);
        using var vendedor = ClienteVendedor();

        await GuardarAsync(vendedor, productoId, cantidad: 1, reemplaza: anterior, dni: dniNueva);

        Assert.Equal(seCancela ? EstadoCotizacion.Cancelada : EstadoCotizacion.Emitida, (await LeerAsync(anterior)).Estado);
    }

    // Atomicidad: la nueva y la cancelación de la anterior van juntas. Si la cancelación falla (acá, un disparador de la base que
    // la rechaza), no queda guardada la nueva y la anterior sigue emitida.
    [Fact]
    public async Task Reemplazo_SiFallaLaCancelacionDeLaAnterior_NoQuedaGuardadaLaNueva()
    {
        var productoId = await SeedProductoAsync();
        using var vendedor = ClienteVendedor();
        var primera = await GuardarAsync(vendedor, productoId, cantidad: 1, reemplaza: null);
        int antes;
        await using (var ctx = await NuevoContextoAsync())
        {
            antes = await ctx.Cotizaciones.CountAsync();
            await ctx.Database.ExecuteSqlRawAsync(
                $"CREATE TRIGGER rd2_falla_reemplazo BEFORE UPDATE OF Estado ON Cotizaciones WHEN OLD.Id = {primera.Id} " +
                "BEGIN SELECT RAISE(ABORT, 'rd2: cancelacion rechazada'); END;");
        }
        try
        {
            var resp = await vendedor.PostAsJsonAsync("/api/cotizacion/guardar", new
            {
                simulacion = new { productos = new[] { new { productoId, cantidad = 2 } } },
                dniClienteLibre = Dni,
                reemplazaCotizacionId = primera.Id
            });
            Assert.NotEqual(HttpStatusCode.OK, resp.StatusCode);
        }
        finally
        {
            await using var ctx = await NuevoContextoAsync();
            await ctx.Database.ExecuteSqlRawAsync("DROP TRIGGER IF EXISTS rd2_falla_reemplazo;");
        }

        await using (var ctx = await NuevoContextoAsync())
            Assert.Equal(antes, await ctx.Cotizaciones.CountAsync());
        var anterior = await LeerAsync(primera.Id);
        Assert.Equal(EstadoCotizacion.Emitida, anterior.Estado);
        Assert.Null(anterior.MotivoCancelacion);
    }
}
