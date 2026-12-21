using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Models;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Textos y acciones que confundían al operador o al cliente: estado de la venta en Comisiones (H-3), restricción de cuotas y baja
/// de un crédito (H-5, H-6) y ajuste del plan en la cotización (H-8). Nada de esto cambia importes, permisos ni lo guardado.
/// </summary>
[Collection("HttpIntegration.4")]
public class CierreIntegridadPresentacionHttpTests(CustomWebApplicationFactory factory) : IClassFixture<CustomWebApplicationFactory>
{
    private static int _contador;

    private async Task<T> ConContextoAsync<T>(Func<AppDbContext, Task<T>> accion)
    {
        using var scope = factory.Services.CreateScope();
        return await accion(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    private static async Task<string> HtmlAsync(HttpClient client, string url)
    {
        var respuesta = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        return WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());
    }

    /// <summary>Crédito solicitado, con una venta de un producto que limitó las cuotas.</summary>
    private Task<(int CreditoId, int ProductoId, string Producto)> SembrarCreditoAsync(bool conVenta) => ConContextoAsync(async ctx =>
    {
        var n = Interlocked.Increment(ref _contador);
        var cliente = new Cliente { TipoDocumento = "DNI", NumeroDocumento = $"8812{n:D4}", Nombre = "Cierre", Apellido = $"QA{n}", Telefono = "0", Domicilio = "QA" };
        var producto = new Producto
        {
            Codigo = $"CIERRE-{n}", Nombre = $"Heladera {n}", PrecioCompra = 10m, PrecioVenta = 20m, Activo = true,
            Categoria = new Categoria { Codigo = $"CI{n}", Nombre = $"Cierre {n}" }, Marca = new Marca { Codigo = $"CI{n}", Nombre = $"Cierre {n}" }
        };
        ctx.AddRange(cliente, producto);
        await ctx.SaveChangesAsync();
        var credito = new Credito
        {
            ClienteId = cliente.Id, Numero = $"CRCI{n}", Estado = EstadoCredito.Solicitado, MontoSolicitado = 900m, SaldoPendiente = 900m,
            CantidadCuotas = 3, FechaSolicitud = DateTime.UtcNow, FuenteRestriccionCuotasSnap = "Producto", ProductoIdRestrictivoSnap = producto.Id,
            MaxCuotasBaseSnap = 12, CuotasMaximasPermitidas = 6
        };
        ctx.Creditos.Add(credito);
        await ctx.SaveChangesAsync();
        if (conVenta)
        {
            ctx.Ventas.Add(new Venta
            {
                Numero = $"VTCI{n}", ClienteId = cliente.Id, CreditoId = credito.Id, Estado = EstadoVenta.PendienteRequisitos, TipoPago = TipoPago.CreditoPersonal,
                FechaVenta = DateTime.UtcNow, Subtotal = 900m, Total = 900m, VendedorNombre = "Vendedor QA",
                Detalles = [new VentaDetalle { ProductoId = producto.Id, Cantidad = 1, PrecioUnitario = 900m, Subtotal = 900m, SubtotalFinal = 900m }]
            });
            await ctx.SaveChangesAsync();
        }
        return (credito.Id, producto.Id, producto.Nombre);
    });

    [Fact]
    public async Task Comisiones_ElEstadoDeLaVenta_SeLeeEnElFiltroYEnLaTabla()
    {
        await factory.SeedTestUserAsync();
        await SembrarCreditoAsync(conVenta: true);
        using var client = factory.CreateAuthenticatedClient();

        var html = await HtmlAsync(client, $"/Reporte/ComisionesVendedores?EstadoVenta={(int)EstadoVenta.PendienteRequisitos}");

        // El valor que viaja en el filtro no cambia; sí su texto.
        Assert.Matches("<option[^>]*value=\"6\"[^>]*>Faltan requisitos</option>", html);
        Assert.Matches("<option[^>]*value=\"7\"[^>]*>Falta el plan de crédito</option>", html);
        Assert.Matches("<option[^>]*value=\"0\"[^>]*>Por confirmar</option>", html);
        Assert.Matches("badge-erp-warning\">Faltan requisitos</span>", html);
        Assert.DoesNotContain(">PendienteRequisitos<", html);
        Assert.DoesNotContain(">PendienteFinanciacion<", html);
    }

    [Fact]
    public async Task DetalleDeCredito_LaRestriccionDeCuotas_NombraElProducto()
    {
        await factory.SeedTestUserAsync();
        var conVenta = await SembrarCreditoAsync(conVenta: true);
        var sinVenta = await SembrarCreditoAsync(conVenta: false);
        using var client = factory.CreateAuthenticatedClient();

        var html = await HtmlAsync(client, $"/Credito/Details/{conVenta.CreditoId}");
        Assert.Contains($"<dt>Producto que fijó el límite</dt><dd>{conVenta.Producto}</dd>", html);
        Assert.Contains("el producto vendido", html);
        Assert.DoesNotContain("ProductoIdRestrictivoSnap", html);
        Assert.DoesNotContain("snapshot", html);

        // Sin la venta asociada no hay nombre: queda el número, nunca el rótulo interno.
        Assert.Contains($"<dd>Producto n.º {sinVenta.ProductoId}</dd>", await HtmlAsync(client, $"/Credito/Details/{sinVenta.CreditoId}"));
    }

    [Fact]
    public async Task BajaDeCredito_SinPermiso_NoOfreceEliminar_YElServidorLaSigueNegando()
    {
        await factory.SeedTestUserAsync();
        await factory.SeedUserWithCreditoViewPermissionAsync();
        var (creditoId, _, _) = await SembrarCreditoAsync(conVenta: false);
        using var admin = factory.CreateAuthenticatedClient();
        using var soloVer = factory.CreateClientWithUserId(CustomWebApplicationFactory.CreditoViewPermsUserId);

        var conPermiso = await HtmlAsync(admin, $"/Credito/Delete/{creditoId}");
        var sinPermiso = await HtmlAsync(soloVer, $"/Credito/Delete/{creditoId}");

        Assert.Contains("Eliminar definitivamente", conPermiso);
        Assert.DoesNotContain("Eliminar definitivamente", sinPermiso);
        Assert.DoesNotContain($"action=\"/Credito/Delete/{creditoId}", sinPermiso);
        Assert.Contains("No tenés permiso para eliminar créditos.", sinPermiso);
        Assert.Contains("Volver al detalle", sinPermiso);

        var token = Regex.Match(conPermiso, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
        await soloVer.PostAsync($"/Credito/Delete/{creditoId}", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token, ["id"] = creditoId.ToString()
        }));
        Assert.True(await ConContextoAsync(ctx => ctx.Creditos.AnyAsync(c => c.Id == creditoId && !c.IsDeleted)));
    }

    [Fact]
    public async Task Cotizacion_ElRecargoDelPlan_SeMuestraUnaSolaVez_YLosNombresLlevanTilde()
    {
        await factory.SeedTestUserAsync();
        var id = await ConContextoAsync(async ctx =>
        {
            var producto = new Producto
            {
                Codigo = "CIERRE-COT", Nombre = "Placard", PrecioCompra = 10m, PrecioVenta = 20m, Activo = true,
                Categoria = new Categoria { Codigo = "CICOT", Nombre = "Cierre cot" }, Marca = new Marca { Codigo = "CICOT", Nombre = "Cierre cot" }
            };
            ctx.Productos.Add(producto);
            await ctx.SaveChangesAsync();
            var cotizacion = new Cotizacion
            {
                Numero = "COT-CIERRE-1", Fecha = DateTime.UtcNow, Estado = EstadoCotizacion.Emitida, NombreClienteLibre = "Cliente mostrador",
                Subtotal = 1000m, TotalBase = 1000m, TotalSeleccionado = 1125m, MedioPagoSeleccionado = CotizacionMedioPagoTipo.TarjetaDebito,
                Detalles = { new CotizacionDetalle { ProductoId = producto.Id, CodigoProductoSnapshot = "CIERRE-COT", NombreProductoSnapshot = "Placard", Cantidad = 1, PrecioUnitarioSnapshot = 1000m, Subtotal = 1000m } }
            };
            cotizacion.OpcionesPago.Add(new CotizacionPagoSimulado
            {
                MedioPago = CotizacionMedioPagoTipo.TarjetaDebito, NombreMedioPago = "Tarjeta debito", Estado = CotizacionOpcionPagoEstado.Disponible,
                Plan = "Visa", RecargoPorcentaje = 12.5m, InteresPorcentaje = 12.5m, Total = 1125m, Seleccionado = true
            });
            cotizacion.OpcionesPago.Add(new CotizacionPagoSimulado
            {
                MedioPago = CotizacionMedioPagoTipo.CreditoPersonal, NombreMedioPago = "Credito personal", Estado = CotizacionOpcionPagoEstado.Disponible,
                Plan = "3 cuotas", InteresPorcentaje = 10m, Total = 1100m
            });
            ctx.Cotizaciones.Add(cotizacion);
            await ctx.SaveChangesAsync();
            return cotizacion.Id;
        });
        using var client = factory.CreateAuthenticatedClient();

        var imprimir = await HtmlAsync(client, $"/Cotizacion/Imprimir/{id}");
        Assert.Single(Regex.Matches(imprimir, "12[.,]5%"));
        Assert.Contains(">Recargo</th>", imprimir);
        Assert.DoesNotContain(">Interés</th>", imprimir);
        Assert.Contains("<td>Tarjeta de débito Visa</td>", imprimir);
        Assert.Matches("1[.,]125[.,]00", imprimir);

        var detalle = await HtmlAsync(client, $"/Cotizacion/Detalles/{id}");
        Assert.Contains(">Precio unitario</th>", detalle);
        Assert.DoesNotContain("snapshot", detalle);
        Assert.Contains(">Tarjeta de débito</th>", detalle);
        Assert.Contains(">Crédito personal</th>", detalle);
        Assert.Single(Regex.Matches(detalle, "12[.,]5% de recargo"));
    }
}
