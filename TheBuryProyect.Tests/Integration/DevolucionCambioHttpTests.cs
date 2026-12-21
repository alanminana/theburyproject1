using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Data.Seeds;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Tests.Integration;

/// <summary>La pantalla de un cambio de producto: qué pregunta al completarlo, cómo vuelve de un rechazo y qué muestra terminado.</summary>
[Collection("HttpIntegration.1")]
public sealed class DevolucionCambioHttpTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public DevolucionCambioHttpTests(CustomWebApplicationFactory factory) => _factory = factory;

    private sealed record Cambio(int Id, string Numero, Producto Devuelto, Producto Otro, ProductoUnidad? Unidad);

    /// <summary>Un cambio ya aprobado por una unidad; <c>Otro</c> es un producto distinto, para llevarse. La unidad en stock es de lo que se va a llevar.</summary>
    private async Task<Cambio> SembrarAsync(TipoResolucionDevolucion tipo, decimal stockDevuelto = 5m, bool conUnidad = false)
    {
        using var scope = _factory.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var x = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        var (categoria, marca) = (new Categoria { Codigo = x, Nombre = x }, new Marca { Codigo = x, Nombre = x });
        Producto Nuevo(string prefijo, decimal stock) => new()
        {
            Codigo = prefijo + x, Nombre = $"{prefijo} {x}", Categoria = categoria, Marca = marca, PrecioCompra = 10m, PrecioVenta = 50m,
            PorcentajeIVA = 21m, StockActual = stock, Activo = true, RequiereNumeroSerie = conUnidad
        };
        var (devuelto, otro) = (Nuevo("DEVUELTO", stockDevuelto), Nuevo("OTRO", 5m));
        var cliente = new Cliente { Nombre = "QA", Apellido = x, TipoDocumento = "DNI", NumeroDocumento = x, Telefono = "0", Domicilio = "QA" };
        ctx.AddRange(devuelto, otro, cliente);
        await ctx.SaveChangesAsync();

        var venta = new Venta { Numero = "VC" + x, ClienteId = cliente.Id, Estado = EstadoVenta.Confirmada, TipoPago = TipoPago.Efectivo, FechaVenta = DateTime.UtcNow, Total = 50m };
        venta.Detalles.Add(new VentaDetalle { ProductoId = devuelto.Id, Cantidad = 1, PrecioUnitario = 50m, Subtotal = 50m });
        var unidad = conUnidad
            ? new ProductoUnidad
            {
                ProductoId = tipo == TipoResolucionDevolucion.CambioMismoProducto ? devuelto.Id : otro.Id, CodigoInternoUnidad = "U-" + x, NumeroSerie = "S-" + x
            }
            : null;
        ctx.Add(venta);
        if (unidad != null) { ctx.Add(unidad); }
        await ctx.SaveChangesAsync();

        var dev = new Devolucion
        {
            NumeroDevolucion = "DEV-" + x, VentaId = venta.Id, ClienteId = cliente.Id, Motivo = MotivoDevolucion.DefectoFabrica, Descripcion = "QA",
            Estado = EstadoDevolucion.Aprobada, TipoResolucion = tipo, FechaDevolucion = DateTime.UtcNow, TotalDevolucion = 50m
        };
        dev.Detalles.Add(new DevolucionDetalle
        {
            ProductoId = devuelto.Id, Cantidad = 1, PrecioUnitario = 50m, Subtotal = 50m, AccionRecomendada = AccionProducto.ReintegrarStock
        });
        ctx.Add(dev);
        await ctx.SaveChangesAsync();
        return new Cambio(dev.Id, dev.NumeroDevolucion, devuelto, otro, unidad);
    }

    private async Task<T> LeerAsync<T>(Func<AppDbContext, Task<T>> leer)
    {
        using var scope = _factory.Services.CreateScope();
        return await leer(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    private Task<decimal> StockAsync(Producto producto) =>
        LeerAsync(ctx => ctx.Productos.Where(p => p.Id == producto.Id).Select(p => p.StockActual).SingleAsync());

    private async Task<HttpClient> ClienteAsync()
    {
        await _factory.SeedTestUserAsync();
        return _factory.CreateAuthenticatedClient();
    }

    private static async Task<string> DetalleAsync(HttpClient client, Cambio cambio) =>
        WebUtility.HtmlDecode(await client.GetStringAsync($"/Devolucion/Detalles/{cambio.Id}"));

    private static string Dialogo(string html) => Regex.Match(html, "<dialog id=\"devolucion-completar\"[\\s\\S]*?</dialog>").Value;

    /// <summary>Envía el formulario de completar como lo haría la pantalla y devuelve el detalle al que vuelve.</summary>
    private static async Task<string> CompletarAsync(HttpClient client, string html, Cambio cambio, params (string Campo, string Valor)[] campos)
    {
        string Oculto(string nombre) => Regex.Match(Dialogo(html), $"name=\"{nombre}\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
        var datos = campos.Select(c => KeyValuePair.Create(c.Campo, c.Valor)).ToList();
        datos.AddRange(new[] { "__RequestVerificationToken", "id", "rowVersion" }.Select(n => KeyValuePair.Create(n, Oculto(n))));

        var respuesta = await client.PostAsync("/Devolucion/Completar", new FormUrlEncodedContent(datos));

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        return await DetalleAsync(client, cambio);
    }

    [Fact]
    public async Task OtroProducto_UnRechazoVuelveConLoEscrito_YAlCorregirloSeCompletaYDiceQueSeLlevo()
    {
        var cambio = await SembrarAsync(TipoResolucionDevolucion.CambioOtroProducto, conUnidad: true);
        using var client = await ClienteAsync();

        var html = await DetalleAsync(client, cambio);
        Assert.Contains("ahí elegís cuál se lleva y sale del stock", html);
        Assert.Contains("La diferencia de precio, si hay, no se registra acá.", Dialogo(html));
        Assert.Contains("/js/devolucion-cambio.js", html);

        // Con serie y sin elegir la unidad: vuelve el diálogo abierto, con lo escrito y las unidades para elegir.
        html = await CompletarAsync(client, html, cambio,
            ("seLleva[0].Codigo", cambio.Otro.Codigo), ("seLleva[0].Cantidad", "1"), ("seLleva[1].Codigo", ""), ("seLleva[1].Cantidad", ""));
        var dialogo = Dialogo(html);
        Assert.Contains("data-dialogo-al-cargar", dialogo);
        Assert.Contains($"Elegí qué unidad de {cambio.Otro.Nombre} se lleva.", dialogo);
        Assert.Contains($"value=\"{cambio.Otro.Codigo}\"", dialogo);
        Assert.Contains("aria-describedby=\"devolucion-error cambio-0-ayuda\"", dialogo);
        Assert.Contains($"<option value=\"{cambio.Unidad!.Id}\">Unidad {cambio.Unidad.CodigoInternoUnidad} · Serie {cambio.Unidad.NumeroSerie}</option>", dialogo);
        Assert.Equal(5m, await StockAsync(cambio.Otro));

        html = await CompletarAsync(client, html, cambio,
            ("seLleva[0].Codigo", cambio.Otro.Codigo), ("seLleva[0].Cantidad", "1"), ("seLleva[0].Unidades", cambio.Unidad.Id.ToString()));

        Assert.Contains("Lo que se llevó el cliente ya salió del stock.", html);
        var seLlevo = Regex.Match(html, "data-testid=\"devolucion-se-llevo\"[\\s\\S]*?</div>").Value;
        Assert.Contains($"1 × {cambio.Otro.Nombre}", seLlevo);
        Assert.Contains($"Unidad {cambio.Unidad.CodigoInternoUnidad} · Serie {cambio.Unidad.NumeroSerie}", seLlevo);
        Assert.Equal((4m, 6m), (await StockAsync(cambio.Otro), await StockAsync(cambio.Devuelto)));
        Assert.Equal(EstadoUnidad.Vendida, await LeerAsync(ctx => ctx.ProductoUnidades.Where(u => u.Id == cambio.Unidad.Id).Select(u => u.Estado).SingleAsync()));
    }

    [Fact]
    public async Task MismoProducto_SoloPreguntaLaUnidad()
    {
        var cambio = await SembrarAsync(TipoResolucionDevolucion.CambioMismoProducto, conUnidad: true);
        using var client = await ClienteAsync();

        var html = await DetalleAsync(client, cambio);
        var dialogo = Dialogo(html);
        Assert.Contains($"El cliente se lleva 1 × {cambio.Devuelto.Nombre}: <strong>sale del stock</strong>", dialogo);
        Assert.Contains("name=\"seLleva[0].Unidades\" required", dialogo);
        Assert.DoesNotContain("Cantidad\"", dialogo);

        // El código que viaja solo dice de qué producto es la unidad: no permite llevarse otra cosa.
        html = await CompletarAsync(client, html, cambio, ("seLleva[0].Codigo", cambio.Devuelto.Codigo), ("seLleva[0].Unidades", cambio.Unidad!.Id.ToString()));

        Assert.Contains($"Unidad {cambio.Unidad.CodigoInternoUnidad}", html);
        Assert.Equal(5m, await StockAsync(cambio.Devuelto));
    }

    [Fact]
    public async Task MismoProducto_SinStock_LoAvisaAntesYOfreceRechazarla()
    {
        var cambio = await SembrarAsync(TipoResolucionDevolucion.CambioMismoProducto, stockDevuelto: 0m);
        using var client = await ClienteAsync();

        var html = await DetalleAsync(client, cambio);

        Assert.Contains($"No hay stock de {cambio.Devuelto.Nombre} para el cambio: hay 0 y se necesita 1.", html);
        Assert.Empty(Dialogo(html));
        Assert.Contains("<dialog id=\"devolucion-rechazar\"", html);
    }

    [Fact]
    public async Task TerminadoAntesDeEsteArreglo_DiceQueNoQuedoRegistradoQueSeLlevo()
    {
        var cambio = await SembrarAsync(TipoResolucionDevolucion.CambioMismoProducto);
        await LeerAsync(ctx => ctx.Devoluciones.Where(d => d.Id == cambio.Id).ExecuteUpdateAsync(d => d.SetProperty(x => x.Estado, EstadoDevolucion.Completada)));
        using var client = await ClienteAsync();

        Assert.Contains("No quedó registrado en esta devolución", await DetalleAsync(client, cambio));
        Assert.Equal(5m, await StockAsync(cambio.Devuelto));
    }

    /// <summary>El rol Técnico completa devoluciones y no tiene el buscador de Nueva venta: escribe el código, sin permisos nuevos.</summary>
    [Fact]
    public async Task SinPermisoDeVentas_ElCodigoSeEscribe()
    {
        var cambio = await SembrarAsync(TipoResolucionDevolucion.CambioOtroProducto);
        await _factory.SeedTestUserAsync();
        string tecnico;
        using (var scope = _factory.Services.CreateScope())
        {
            await RolesPermisosSeeder.SeedAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>(), scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>());
            var usuarios = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var usuario = new ApplicationUser { UserName = "tecnico-" + cambio.Id, Email = $"tecnico-{cambio.Id}@test.com", EmailConfirmed = true, Activo = true };
            Assert.True((await usuarios.CreateAsync(usuario, "Test123!")).Succeeded);
            Assert.True((await usuarios.AddToRoleAsync(usuario, "Tecnico")).Succeeded);
            tecnico = usuario.Id;
        }
        using var client = _factory.CreateClientWithUserId(tecnico);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/ventas/BuscarProductos?term=OTRO")).StatusCode);

        var html = await DetalleAsync(client, cambio);
        Assert.Contains("Escribí el código como figura en el catálogo.", Dialogo(html));
        Assert.DoesNotContain("role=\"combobox\"", html);
        html = await CompletarAsync(client, html, cambio, ("seLleva[0].Codigo", cambio.Otro.Codigo), ("seLleva[0].Cantidad", "2"));

        Assert.Contains($"2 × {cambio.Otro.Nombre}", html);
        Assert.Equal(3m, await StockAsync(cambio.Otro));
    }
}
