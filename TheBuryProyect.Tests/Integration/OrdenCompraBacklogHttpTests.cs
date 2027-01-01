using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// COM-S-007 (backlog de la auditoría QA): marcar una orden de compra como Recibida desde CambiarEstado alcanzaba con
/// ordenescompra.update, saltándose el permiso de recepción (ordenescompra.receive) que sí exige Recepcionar.
/// </summary>
[Collection("HttpIntegration.3")]
public class OrdenCompraBacklogHttpTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public OrdenCompraBacklogHttpTests(CustomWebApplicationFactory factory) => _factory = factory;

    private async Task<int> SeedOrdenConfirmadaAsync(EstadoOrdenCompra estado = EstadoOrdenCompra.Confirmada, int recibidas = 0)
    {
        using var scope = _factory.Services.CreateScope();
        var contextFactory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>();
        await using var context = await contextFactory.CreateDbContextAsync();

        var sufijo = Guid.NewGuid().ToString("N")[..8];
        var proveedor = new Proveedor { Cuit = sufijo + "123", RazonSocial = "Proveedor-" + sufijo, Activo = true };
        var categoria = new Categoria { Codigo = sufijo, Nombre = "Cat-" + sufijo, Activo = true };
        var marca = new Marca { Codigo = sufijo, Nombre = "Marca-" + sufijo, Activo = true };
        context.AddRange(proveedor, categoria, marca);
        await context.SaveChangesAsync();

        var producto = new Producto
        {
            Codigo = sufijo, Nombre = "Prod-" + sufijo, CategoriaId = categoria.Id, MarcaId = marca.Id,
            PrecioCompra = 10m, PrecioVenta = 15m, PorcentajeIVA = 21m, Activo = true
        };
        context.Productos.Add(producto);
        await context.SaveChangesAsync();

        var orden = new OrdenCompra
        {
            Numero = $"OC-{DateTime.UtcNow.Year}-{sufijo}", ProveedorId = proveedor.Id, Estado = estado,
            FechaEmision = DateTime.UtcNow, RowVersion = new byte[8],
            Detalles = new List<OrdenCompraDetalle>
            {
                new() { ProductoId = producto.Id, Cantidad = 5, PrecioUnitario = 100m, Subtotal = 500m, CantidadRecibida = recibidas }
            }
        };
        context.OrdenesCompra.Add(orden);
        await context.SaveChangesAsync();
        return orden.Id;
    }

    private async Task<(EstadoOrdenCompra Estado, DateTime? Recepcion)> LeerAsync(int id)
    {
        using var scope = _factory.Services.CreateScope();
        var contextFactory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>();
        await using var context = await contextFactory.CreateDbContextAsync();
        var o = await context.OrdenesCompra.AsNoTracking().SingleAsync(x => x.Id == id);
        return (o.Estado, o.FechaRecepcion);
    }

    private static async Task<(string Html, string Token)> DetailsAsync(HttpClient client, int id)
    {
        var response = await client.GetAsync($"/OrdenCompra/Details/{id}");
        var html = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var m = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Assert.True(m.Success, "No se encontró el token antiforgery.");
        return (html, WebUtility.HtmlDecode(m.Groups[1].Value));
    }

    // Los cambios de estado que ofrece la ficha: un formulario por acción (H-06), cada uno con su nuevoEstado oculto.
    private static List<int> EstadosOfrecidos(string html) =>
        Regex.Matches(html, "name=\"nuevoEstado\" value=\"(\\d+)\"").Select(m => int.Parse(m.Groups[1].Value)).ToList();

    private static Task<HttpResponseMessage> CambiarEstadoAsync(HttpClient client, string token, int id, EstadoOrdenCompra nuevo) =>
        client.PostAsync("/OrdenCompra/CambiarEstado", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["id"] = id.ToString(),
            ["nuevoEstado"] = ((int)nuevo).ToString()
        }));

    [Fact]
    public async Task Details_SoloConsulta_NoOfreceCambiarEstadoNiRecepcionarYElPostSigueBloqueado()
    {
        await _factory.SeedUserWithOrdenCompraSoloVerAsync();
        await _factory.SeedUserWithOrdenCompraSinRecepcionAsync();
        var id = await SeedOrdenConfirmadaAsync();

        // Con view + update (editor) el detalle sí ofrece cambiar estado: el control no oculta de más.
        using (var editor = _factory.CreateClientWithUserId(CustomWebApplicationFactory.OrdenCompraSinRecepcionUserId))
        {
            var (htmlEditor, _) = await DetailsAsync(editor, id);
            Assert.Contains("id=\"form-cambiar-estado\"", htmlEditor);
        }

        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.OrdenCompraSoloVerUserId);
        var response = await client.GetAsync($"/OrdenCompra/Details/{id}");
        var html = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        Assert.DoesNotContain("id=\"form-cambiar-estado\"", html);
        Assert.DoesNotContain("id=\"form-recepcionar\"", html);
        Assert.DoesNotContain("id=\"btn-recibir\"", html);
        Assert.Empty(EstadosOfrecidos(html));
        Assert.Contains("no tiene permiso para cambiar el estado", html);

        var post = await client.PostAsync("/OrdenCompra/CambiarEstado", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["id"] = id.ToString(),
            ["nuevoEstado"] = ((int)EstadoOrdenCompra.EnTransito).ToString()
        }));
        Assert.NotEqual(HttpStatusCode.OK, post.StatusCode);
        var (estado, _) = await LeerAsync(id);
        Assert.Equal(EstadoOrdenCompra.Confirmada, estado);
    }

    [Fact]
    public async Task CambiarEstado_ARecibida_SinPermisoDeRecepcion_NoCambiaYLaVistaNoLoOfrece()
    {
        await _factory.SeedUserWithOrdenCompraSinRecepcionAsync();
        var id = await SeedOrdenConfirmadaAsync();
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.OrdenCompraSinRecepcionUserId);
        var (html, token) = await DetailsAsync(client, id);

        // Sin recepción, lo siguiente de una orden confirmada es ponerla en tránsito; Recibida no se ofrece.
        Assert.Contains("id=\"form-cambiar-estado\"", html);
        Assert.Equal([(int)EstadoOrdenCompra.EnTransito], EstadosOfrecidos(html));
        Assert.DoesNotContain("id=\"form-recepcionar\"", html);

        var response = await CambiarEstadoAsync(client, token, id, EstadoOrdenCompra.Recibida);

        Assert.True(response.StatusCode is HttpStatusCode.Redirect or HttpStatusCode.Found, $"Esperaba redirect y fue {(int)response.StatusCode}.");
        var (estado, recepcion) = await LeerAsync(id);
        Assert.Equal(EstadoOrdenCompra.Confirmada, estado);
        Assert.Null(recepcion);
    }

    [Fact]
    public async Task CambiarEstado_AEnTransito_SinPermisoDeRecepcion_SigueFuncionando()
    {
        await _factory.SeedUserWithOrdenCompraSinRecepcionAsync();
        var id = await SeedOrdenConfirmadaAsync();
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.OrdenCompraSinRecepcionUserId);
        var (_, token) = await DetailsAsync(client, id);

        await CambiarEstadoAsync(client, token, id, EstadoOrdenCompra.EnTransito);

        Assert.Equal(EstadoOrdenCompra.EnTransito, (await LeerAsync(id)).Estado);
    }

    [Fact]
    public async Task CambiarEstado_ARecibida_AunConPermisoDeRecepcion_NoSeOfreceNiSeAplica()
    {
        // Recibida se alcanza registrando la recepcion (Recepcionar), que es lo que ingresa el stock; CambiarEstado solo
        // la daba por recibida sin stock. El selector no la ofrece y un POST manual tampoco la aplica.
        await _factory.SeedUserWithOrdenCompraConRecepcionAsync();
        var id = await SeedOrdenConfirmadaAsync();
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.OrdenCompraConRecepcionUserId);
        var (html, token) = await DetailsAsync(client, id);
        // Lo principal es recibir la mercadería (Recepcionar); poner la orden en tránsito queda en «Más».
        Assert.Contains("id=\"btn-recibir\"", html);
        Assert.Contains("id=\"form-recepcionar\"", html);
        Assert.DoesNotContain((int)EstadoOrdenCompra.Recibida, EstadosOfrecidos(html));
        Assert.Contains((int)EstadoOrdenCompra.EnTransito, EstadosOfrecidos(html));

        await CambiarEstadoAsync(client, token, id, EstadoOrdenCompra.Recibida);

        var (estado, recepcion) = await LeerAsync(id);
        Assert.Equal(EstadoOrdenCompra.Confirmada, estado);
        Assert.Null(recepcion);
    }

    [Fact]
    public async Task CambiarEstado_ACancelada_SinPermisoDeCancelacion_NoCambiaYLaVistaNoLoOfrece()
    {
        // H9-M6: cancelar exige ordenescompra.cancel (como Delete); con solo update alcanzaba.
        await _factory.SeedUserWithOrdenCompraSinRecepcionAsync();
        var id = await SeedOrdenConfirmadaAsync();
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.OrdenCompraSinRecepcionUserId);
        var (html, token) = await DetailsAsync(client, id);
        Assert.NotEmpty(EstadosOfrecidos(html));
        Assert.DoesNotContain((int)EstadoOrdenCompra.Cancelada, EstadosOfrecidos(html));
        Assert.DoesNotContain("id=\"form-cancelar-orden\"", html);

        await CambiarEstadoAsync(client, token, id, EstadoOrdenCompra.Cancelada);

        Assert.Equal(EstadoOrdenCompra.Confirmada, (await LeerAsync(id)).Estado);
    }

    [Fact]
    public async Task Cancelar_OrdenParcialmenteRecibida_ConservaRecepcionYDejaAuditoria_YNoSePuedeEliminar()
    {
        await _factory.SeedUserWithOrdenCompraCancelaAsync();
        var id = await SeedOrdenConfirmadaAsync(EstadoOrdenCompra.EnTransito, recibidas: 2);
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.OrdenCompraCancelaUserId);
        var (_, token) = await DetailsAsync(client, id);

        await CambiarEstadoAsync(client, token, id, EstadoOrdenCompra.Cancelada);

        using (var scope = _factory.Services.CreateScope())
        {
            var contextFactory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>();
            await using var context = await contextFactory.CreateDbContextAsync();
            var orden = await context.OrdenesCompra.Include(o => o.Detalles).AsNoTracking().SingleAsync(o => o.Id == id);
            Assert.Equal(EstadoOrdenCompra.Cancelada, orden.Estado);
            Assert.Equal(2, orden.Detalles.Single().CantidadRecibida);
            var evento = await context.Set<SeguridadEventoAuditoria>().AsNoTracking()
                .SingleAsync(e => e.Accion == "CancelarOrdenCompra" && e.Entidad == $"OrdenCompra:{id}");
            Assert.Equal("Compras", evento.Modulo);
            Assert.Contains("Recibido=2/5", evento.Detalle);
            Assert.Contains("sin reversión", evento.Detalle);
        }

        // Eliminarla liberaría su número (índice único filtrado) y el Kardex ("Orden de Compra OC-...") quedaría ambiguo.
        var (_, token2) = await DetailsAsync(client, id);
        var delete = await client.PostAsync($"/OrdenCompra/Delete/{id}", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token2
        }));
        Assert.True(delete.StatusCode is HttpStatusCode.Redirect or HttpStatusCode.Found);
        using var scope2 = _factory.Services.CreateScope();
        var cf = scope2.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>();
        await using var ctx = await cf.CreateDbContextAsync();
        Assert.False((await ctx.OrdenesCompra.IgnoreQueryFilters().AsNoTracking().SingleAsync(o => o.Id == id)).IsDeleted);
    }

    // ---- Tanda 4 de Proveedores: el recorrido de la ficha (S-05) y el costo (A-4) -------------------------------------------------

    private const string VerYCrearUserId = "test-oc-ver-crear-id";
    private const string ContadorUserId = "test-oc-contador-id";

    private sealed record FichaSemilla(int OrdenId, int ProveedorId, string Cuit);

    /// <summary>Una orden de 5 unidades a $ 100 (subtotal $ 500, total $ 605) con proveedor con CUIT y dirección, y su factura si se pide.</summary>
    private async Task<FichaSemilla> SeedFichaAsync(EstadoOrdenCompra estado, int recibidas, decimal? factura = null, decimal saldo = 0m)
    {
        using var scope = _factory.Services.CreateScope();
        var contextFactory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>();
        await using var context = await contextFactory.CreateDbContextAsync();

        var sufijo = Guid.NewGuid().ToString("N")[..8];
        var cuit = "30" + Random.Shared.NextInt64(100_000_000L, 999_999_999L);
        var proveedor = new Proveedor
        {
            Cuit = cuit, RazonSocial = "Proveedor-" + sufijo, Activo = true,
            Direccion = "Av. Siempre Viva 742", Ciudad = "Rosario", Provincia = "Santa Fe", CodigoPostal = "2000"
        };
        var categoria = new Categoria { Codigo = sufijo, Nombre = "Cat-" + sufijo, Activo = true };
        var marca = new Marca { Codigo = sufijo, Nombre = "Marca-" + sufijo, Activo = true };
        context.AddRange(proveedor, categoria, marca);
        await context.SaveChangesAsync();

        var producto = new Producto
        {
            Codigo = sufijo, Nombre = "Prod-" + sufijo, CategoriaId = categoria.Id, MarcaId = marca.Id,
            PrecioCompra = 10m, PrecioVenta = 15m, PorcentajeIVA = 21m, Activo = true
        };
        context.Productos.Add(producto);
        await context.SaveChangesAsync();

        var orden = new OrdenCompra
        {
            Numero = $"OC-{DateTime.UtcNow.Year}-{sufijo}", ProveedorId = proveedor.Id, Estado = estado,
            FechaEmision = DateTime.UtcNow, RowVersion = new byte[8], Subtotal = 500m, Iva = 105m, Total = 605m,
            FechaRecepcion = estado == EstadoOrdenCompra.Recibida ? DateTime.UtcNow : null,
            Detalles = new List<OrdenCompraDetalle>
            {
                new() { ProductoId = producto.Id, Cantidad = 5, PrecioUnitario = 100m, Subtotal = 500m, CantidadRecibida = recibidas }
            }
        };
        context.OrdenesCompra.Add(orden);
        await context.SaveChangesAsync();

        if (factura is { } total)
        {
            context.ComprobantesProveedor.Add(new ComprobanteProveedor
            {
                ProveedorId = proveedor.Id, OrdenCompraId = orden.Id, Tipo = TipoComprobanteProveedor.Factura,
                NumeroComprobante = "0001-" + sufijo, FechaEmision = DateTime.UtcNow.Date, ImporteNeto = total, ImporteTotal = total,
                SaldoPendiente = saldo, Estado = saldo == 0m ? EstadoComprobanteProveedor.Pagado : EstadoComprobanteProveedor.Pendiente,
                RowVersion = new byte[8]
            });
            await context.SaveChangesAsync();
        }
        return new FichaSemilla(orden.Id, proveedor.Id, cuit);
    }

    /// <summary>Un usuario con exactamente estos permisos (sin SuperAdmin), para la ficha con y sin el costo o Cuentas por pagar.</summary>
    private async Task SeedUsuarioAsync(string userId, int moduloId, params string[] permisos)
    {
        using var scope = _factory.Services.CreateScope();
        var contextFactory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>();
        await using var db = await contextFactory.CreateDbContextAsync();
        if (await db.Users.AnyAsync(u => u.Id == userId))
            return;

        var roleId = userId + "-role";
        db.Roles.Add(new IdentityRole { Id = roleId, Name = roleId, NormalizedName = roleId.ToUpperInvariant() });
        db.Users.Add(new ApplicationUser
        {
            Id = userId, UserName = userId, NormalizedUserName = userId.ToUpperInvariant(),
            Email = $"{userId}@test.local", NormalizedEmail = $"{userId}@test.local".ToUpperInvariant(),
            Activo = true, RowVersion = new byte[8]
        });
        db.UserRoles.Add(new IdentityUserRole<string> { UserId = userId, RoleId = roleId });
        db.ModulosSistema.Add(new ModuloSistema { Id = moduloId, Nombre = roleId, Clave = $"{roleId}-test", Orden = 0, RowVersion = new byte[8] });
        for (var i = 0; i < permisos.Length; i++)
        {
            db.AccionesModulo.Add(new AccionModulo
            {
                Id = moduloId - i, ModuloId = moduloId, Nombre = permisos[i], Clave = $"permission-{i}", Orden = i, RowVersion = new byte[8]
            });
            db.RolPermisos.Add(new RolPermiso
            {
                RoleId = roleId, ModuloId = moduloId, AccionId = moduloId - i, ClaimValue = permisos[i], IsDeleted = false, RowVersion = new byte[8]
            });
        }
        await db.SaveChangesAsync();
    }

    private static void SinCosto(string html)
    {
        Assert.DoesNotContain("data-col=\"precio\"", html);
        Assert.DoesNotContain("data-col=\"total\"", html);
        Assert.DoesNotContain("oc-importes-titulo", html);
        Assert.DoesNotContain("$ 100,00", html);
        Assert.DoesNotContain("$ 500,00", html);
        Assert.DoesNotContain("$ 605,00", html);
    }

    [Fact]
    public async Task Ficha_SoloVer_NoMandaElCostoYElRecorridoDiceQueLaFacturaLaCargaAdministracion()
    {
        await _factory.SeedUserWithOrdenCompraSoloVerAsync();
        var s = await SeedFichaAsync(EstadoOrdenCompra.EnTransito, recibidas: 2);
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.OrdenCompraSoloVerUserId);

        var html = WebUtility.HtmlDecode(await client.GetStringAsync($"/OrdenCompra/Details/{s.OrdenId}"));

        // A-4: sin productos.update ni ordenescompra.create el servidor no manda el costo (tampoco a la impresión).
        SinCosto(html);
        // S-05 / OC-15: el recorrido dice lo que llegó; la factura y el pago, «Lo carga Administración».
        Assert.Contains("class=\"oc-recorrido\"", html);
        Assert.Contains("aria-current=\"step\"", html);
        Assert.Contains("Llegaron 2 de 5; faltan 3.", html);
        Assert.Equal(2, Regex.Matches(html, "Lo carga Administración\\.").Count);
        Assert.DoesNotContain("Todavía no se recibió", html);
        Assert.DoesNotContain("Fecha de recepción", html);
        Assert.DoesNotContain("/CuentaPorPagar/", html);
        // OC-19: el CUIT y la dirección van a la impresión.
        Assert.Contains($"CUIT {ValoresProvisionalesCuit(s.Cuit)}", html);
        Assert.Contains("Av. Siempre Viva 742, Rosario, Santa Fe, 2000", html);
    }

    [Fact]
    public async Task Ficha_QuienCreaOrdenes_VeElCosto()
    {
        await SeedUsuarioAsync(VerYCrearUserId, 1700, "ordenescompra.view", "ordenescompra.create");
        var s = await SeedFichaAsync(EstadoOrdenCompra.Confirmada, recibidas: 0);
        using var client = _factory.CreateClientWithUserId(VerYCrearUserId);

        var html = WebUtility.HtmlDecode(await client.GetStringAsync($"/OrdenCompra/Details/{s.OrdenId}"));

        Assert.Contains("data-col=\"precio\"", html);
        Assert.Contains("$ 100,00", html);
        Assert.Contains("oc-importes-titulo", html);
        Assert.Contains("$ 605,00", html);
    }

    [Fact]
    public async Task Ficha_Contador_VeLaFacturaLoQueSeDebeYElAvisoSinElCosto()
    {
        await SeedUsuarioAsync(ContadorUserId, 1720, "ordenescompra.view", "cuentasporpagar.view");
        var s = await SeedFichaAsync(EstadoOrdenCompra.Recibida, recibidas: 5, factura: 1000m, saldo: 400m);
        using var client = _factory.CreateClientWithUserId(ContadorUserId);

        var html = WebUtility.HtmlDecode(await client.GetStringAsync($"/OrdenCompra/Details/{s.OrdenId}"));

        SinCosto(html);
        Assert.Contains("Se deben $ 400,00.", html);
        Assert.Matches($"href=\"/CuentaPorPagar/Detalle/\\d+\\?returnUrl=[^\"]+\"", html);
        Assert.Contains(">Ver</a>", html);
        // Sin ver el costo, el aviso no dice el total de la orden; sin pay, no ofrece pagar.
        Assert.Contains("La factura suma $ 1.000,00 y no coincide con el total de la orden. Revisá si corresponde a esta orden.", html);
        Assert.DoesNotContain("/CuentaPorPagar/Pagar", html);
        Assert.DoesNotContain("/CuentaPorPagar/Crear", html);
    }

    [Fact]
    public async Task Ficha_Administrador_RecibidaSinFactura_LaAccionEsCargarLaFacturaYConFacturaPagarla()
    {
        await _factory.SeedTestUserAsync();
        var sinFactura = await SeedFichaAsync(EstadoOrdenCompra.Recibida, recibidas: 5);
        var conSaldo = await SeedFichaAsync(EstadoOrdenCompra.Recibida, recibidas: 5, factura: 605m, saldo: 605m);
        var pagada = await SeedFichaAsync(EstadoOrdenCompra.Recibida, recibidas: 5, factura: 605m, saldo: 0m);
        using var client = _factory.CreateAuthenticatedClient();

        var html = WebUtility.HtmlDecode(await client.GetStringAsync($"/OrdenCompra/Details/{sinFactura.OrdenId}"));
        Assert.Contains($"/CuentaPorPagar/Crear?ordenCompraId={sinFactura.OrdenId}&returnUrl=", Principales(html).Single());
        Assert.Contains("$ 605,00", html);

        html = WebUtility.HtmlDecode(await client.GetStringAsync($"/OrdenCompra/Details/{conSaldo.OrdenId}"));
        Assert.Matches($"/CuentaPorPagar/Pagar\\?proveedorId={conSaldo.ProveedorId}&comprobanteId=\\d+&returnUrl=", Principales(html).Single());
        Assert.Contains("Pagar $ 605,00", html);
        // La factura coincide con la orden: sin aviso.
        Assert.DoesNotContain("oc-ficha__comparacion", html);

        html = WebUtility.HtmlDecode(await client.GetStringAsync($"/OrdenCompra/Details/{pagada.OrdenId}"));
        Assert.Contains("Pagada: no se debe nada.", html);
        // Pagada: no queda acción principal (ni cargar la factura ni pagar).
        Assert.Empty(Principales(html));
        Assert.DoesNotContain("/CuentaPorPagar/Pagar", html);
    }

    [Fact]
    public async Task Listado_ParaFacturar_FiltraPorDireccionYOfreceCargarLaFactura()
    {
        await _factory.SeedTestUserAsync();
        var sinFactura = await SeedFichaAsync(EstadoOrdenCompra.Recibida, recibidas: 5);
        var conFactura = await SeedFichaAsync(EstadoOrdenCompra.Recibida, recibidas: 5, factura: 605m, saldo: 605m);
        using var client = _factory.CreateAuthenticatedClient();

        var html = WebUtility.HtmlDecode(await client.GetStringAsync($"/OrdenCompra?Vista=ParaFacturar&ProveedorId={sinFactura.ProveedorId}"));

        Assert.Contains("data-ayuda-ancla=\"compras-para-facturar\"", html);
        Assert.Contains("aria-label=\"Cargar factura de la orden", html);
        Assert.Matches($"href=\"/CuentaPorPagar/Crear\\?ordenCompraId={sinFactura.OrdenId}&returnUrl=", html);
        // El filtro del proveedor es el buscador, con el nombre ya escrito.
        Assert.Contains("id=\"oc-filtro-proveedor-buscar\"", html);
        Assert.Contains($"Proveedor: Proveedor-", html);

        // La que ya tiene factura no está «Para facturar».
        html = WebUtility.HtmlDecode(await client.GetStringAsync($"/OrdenCompra?Vista=ParaFacturar&ProveedorId={conFactura.ProveedorId}"));
        Assert.DoesNotContain($"/OrdenCompra/Details/{conFactura.OrdenId}", html);
    }

    [Fact]
    public async Task Listado_SinCuentasPorPagar_NoOfreceParaFacturar()
    {
        await _factory.SeedUserWithOrdenCompraSoloVerAsync();
        var s = await SeedFichaAsync(EstadoOrdenCompra.Recibida, recibidas: 5);
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.OrdenCompraSoloVerUserId);

        var html = WebUtility.HtmlDecode(await client.GetStringAsync($"/OrdenCompra?Vista=ParaFacturar&ProveedorId={s.ProveedorId}"));

        Assert.DoesNotContain("compras-para-facturar", html);
        // La vista vuelve a «Todas»: la orden se ve igual.
        Assert.Contains($"/OrdenCompra/Details/{s.OrdenId}", html);
    }

    private static string ValoresProvisionalesCuit(string cuit) => $"{cuit[..2]}-{cuit[2..10]}-{cuit[10]}";

    /// <summary>Los enlaces a Cuentas por pagar con el estilo de la acción principal (el orden de los atributos lo pone Razor).</summary>
    private static List<string> Principales(string html) =>
        Regex.Matches(html, "<a\\b[^>]*>").Select(m => m.Value)
            .Where(a => a.Contains("class=\"btn-erp-primary\"") && a.Contains("href=\"/CuentaPorPagar/"))
            .ToList();
}
