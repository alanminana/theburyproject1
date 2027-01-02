using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// «Pagos hechos» (Tesoreria/Index, tanda 7 de Proveedores) por el pipeline HTTP real y Razor real: la lista de pagos y adelantos del
/// período con los totales de siempre, el filtro por cuenta, el estado vacío, la búsqueda en vivo (?parcial=true), los permisos que decide
/// el servidor (la lista con cuentasporpagar.view, como dice el diagnóstico; el proveedor con proveedores.view), las páginas de antes (Crear y Editar) que
/// ahora abren la ventana, y la ventana de una cuenta que el servidor reabre con el error. Los datos son de marzo de 2003, un mes que
/// ninguna otra prueba de esta clase usa.
/// </summary>
[Collection("HttpIntegration")]
public class TesoreriaPagosHechosHttpTests : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    private const string ConDetalleUserId = "test-tes-pagos-con-detalle-id";
    private const string PagaSinVerUserId = "test-tes-pagos-paga-sin-ver-id";
    private const string Periodo = "/Tesoreria?desde=2003-03-01&hasta=2003-03-31";
    private static int _seq;
    private readonly CustomWebApplicationFactory _factory;
    private Datos _datos = null!;

    private sealed record Datos(int Banco, int Efectivo, int ProveedorId, int PagoId, int AnuladoId, int AdelantoId);

    public TesoreriaPagosHechosHttpTests(CustomWebApplicationFactory factory) => _factory = factory;

    public async Task InitializeAsync()
    {
        await _factory.SeedTestUserAsync();
        await _factory.SeedUserWithTesoreriaSoloVerAsync();
        await _factory.SeedUserWithTesoreriaConfiguradorAsync();
        await SembrarUsuarioAsync(ConDetalleUserId, 8970, "tesoreria.view", "cuentasporpagar.view", "proveedores.view");
        await SembrarUsuarioAsync(PagaSinVerUserId, 8960, "tesoreria.view", "cuentasporpagar.pay");
        _datos = await SembrarMarzo2003Async();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    // ── la lista y los totales ──────────────────────────────────────────────────

    [Fact]
    public async Task SoloConTesoreria_VeLoQueSalioDeCadaCuenta_SinLaListaDePagosNiLaBusqueda()
    {
        using var soloVer = _factory.CreateClientWithUserId(CustomWebApplicationFactory.TesoreriaSoloVerUserId);

        var html = await HtmlAsync(soloVer, Periodo);

        // Lo de Tesorería de siempre: lo que salió y lo de cada cuenta, para leer (no filtra: no hay lista).
        Assert.Contains("Salió en marzo de 2003", html);
        Assert.Contains($"<span class=\"erp-total__importe\" data-tes-total>{CuentaPorPagarUiHelper.Moneda(1334.50m)}</span>", html);
        Assert.Contains("<dl class=\"tes-resumen__cuentas\">", html);
        Assert.Contains($"<dd class=\"tes-resumen__importe\">{CuentaPorPagarUiHelper.Moneda(1234.50m)}</dd>", html);
        Assert.Contains("<dt>Efectivo pagos hechos (inactiva)</dt>", html);
        Assert.DoesNotContain("data-tes-cuenta", html);
        Assert.Contains("Registro administrativo: no mueve la Caja de ventas.", html);
        Assert.DoesNotContain("data-dialogo-al-cargar", html); // la ventana de las cuentas se abre solo si se pide
        Assert.Contains("data-dialogo-abrir=\"tes-cuentas\"", html); // «Más › Cuentas de pago» sigue
        // Sin cuentasporpagar.view, cada pago y adelanto no se manda (son datos de Cuentas por pagar): ni su número, ni el proveedor,
        // ni la búsqueda, ni el conteo con lo que suma.
        Assert.Contains("tu usuario necesita poder ver «Cuentas por Pagar».", html);
        Assert.DoesNotContain($"Pago n.º {_datos.PagoId}", html);
        Assert.DoesNotContain($"Adelanto n.º {_datos.AdelantoId}", html);
        Assert.DoesNotContain("Proveedor Pagos Hechos SRL", html);
        Assert.DoesNotContain("PH-REF", html);
        Assert.DoesNotContain("tes-buscar-form", html);
        Assert.DoesNotContain("tes-conteo", html);
        Assert.DoesNotContain("/CuentaPorPagar/Pago/", html);
        Assert.DoesNotContain("/CuentaPorPagar/Anticipo/", html);
        Assert.DoesNotContain("/Proveedor/Details/", html);
        // Sin tesoreria.configure: ni crear ni editar ni eliminar cuentas.
        Assert.DoesNotContain("data-tes-nueva-cuenta", html);
        Assert.DoesNotContain("/Tesoreria/Eliminar/", html);
    }

    [Fact]
    public async Task ConCuentasPorPagarYProveedores_ElNumeroYVerAbrenElPago_YElProveedorSuFicha_ConLaVuelta()
    {
        using var client = _factory.CreateClientWithUserId(ConDetalleUserId);

        var html = await HtmlAsync(client, Periodo);

        var vuelta = Uri.EscapeDataString(Periodo);
        Assert.Contains($"<a class=\"erp-listado__numero\" data-ayuda-ancla=\"tesoreria-numero\" href=\"/CuentaPorPagar/Pago/{_datos.PagoId}?returnUrl={vuelta}\">Pago n.º {_datos.PagoId}</a>", html);
        Assert.Contains($"href=\"/CuentaPorPagar/Anticipo/{_datos.AdelantoId}?returnUrl={vuelta}\"", html);
        Assert.Contains($"href=\"/Proveedor/Details/{_datos.ProveedorId}\">Proveedor Pagos Hechos SRL</a>", html);
        Assert.Contains($">Ver<span class=\"sr-only\"> el pago n.º {_datos.PagoId}</span></a>", html);
        Assert.Contains($">Ver<span class=\"sr-only\"> el adelanto n.º {_datos.AdelantoId}</span></a>", html);
    }

    [Fact]
    public async Task CadaCuenta_FiltraLaLista_QueSumaLoMismoQueSuTotal_YElFiltroSeQuita()
    {
        using var client = _factory.CreateClientWithUserId(ConDetalleUserId);
        var todo = await HtmlAsync(client, Periodo);
        // El total de cada cuenta es un enlace que filtra la lista; la cuenta desactivada lo dice.
        Assert.Contains($"<a href=\"/Tesoreria?desde=2003-03-01&hasta=2003-03-31&cuenta={_datos.Banco}\" data-tes-cuenta=\"{_datos.Banco}\" data-tes-busqueda>", todo);
        Assert.Contains($"<span class=\"tes-resumen__importe\">{CuentaPorPagarUiHelper.Moneda(1234.50m)}</span>", todo);
        Assert.Contains("<span>Efectivo pagos hechos (inactiva)</span>", todo);
        Assert.Contains(" · suman <strong data-tes-suma>" + CuentaPorPagarUiHelper.Moneda(1334.50m) + "</strong>", todo);

        var banco = await HtmlAsync(client, $"{Periodo}&cuenta={_datos.Banco}");

        Assert.Contains(" · suman <strong data-tes-suma>" + CuentaPorPagarUiHelper.Moneda(1234.50m) + "</strong>", banco);
        Assert.Contains($"Pago n.º {_datos.PagoId}", banco);
        Assert.DoesNotContain($"Adelanto n.º {_datos.AdelantoId}", banco);
        Assert.Contains($"aria-current=\"true\" data-tes-cuenta=\"{_datos.Banco}\"", banco);
        // El filtro a la vista y un botón que lo quita, con el período.
        Assert.Contains("<a href=\"/Tesoreria?desde=2003-03-01&hasta=2003-03-31\" class=\"erp-listado__quitar\" aria-label=\"Quitar el filtro de la cuenta Banco pagos hechos\">", banco);

        var efectivo = await HtmlAsync(client, $"{Periodo}&cuenta={_datos.Efectivo}");
        Assert.Contains(" · suman <strong data-tes-suma>" + CuentaPorPagarUiHelper.Moneda(100m) + "</strong>", efectivo);
        Assert.Contains($"Adelanto n.º {_datos.AdelantoId}", efectivo);
    }

    [Fact]
    public async Task UnMesSinPagosNiAdelantos_MuestraElEstadoVacio_EnLugarDeUnaTablaEnCero()
    {
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.TesoreriaSoloVerUserId);

        var html = await HtmlAsync(client, "/Tesoreria?desde=2001-01-01&hasta=2001-01-31");

        Assert.Contains("<p class=\"erp-vacio__titulo\">No hubo pagos ni adelantos en enero de 2001</p>", html);
        Assert.Contains("Ver el mes pasado", html);
        Assert.DoesNotContain("data-tes-total", html);
        Assert.DoesNotContain("data-tes-cuenta", html);
        Assert.DoesNotContain("Pagos y adelantos a proveedores en enero de 2001", html); // el título de la tabla
        Assert.DoesNotContain("/CuentaPorPagar/Pagar", html); // sin cuentasporpagar.pay no se ofrece «Registrar pago»

        // CuentaPorPagar/Pagar pide también cuentasporpagar.view: con pay solo, tampoco se ofrece.
        using var pagaSinVer = _factory.CreateClientWithUserId(PagaSinVerUserId);
        var sinVer = await HtmlAsync(pagaSinVer, "/Tesoreria?desde=2001-01-01&hasta=2001-01-31");
        Assert.Contains("<p class=\"erp-vacio__titulo\">No hubo pagos ni adelantos en enero de 2001</p>", sinVer);
        Assert.DoesNotContain("/CuentaPorPagar/Pagar", sinVer);
    }

    [Fact]
    public async Task LaBusquedaEnVivo_DevuelveSoloLaRegion_PorProveedorOReferencia()
    {
        using var client = _factory.CreateClientWithUserId(ConDetalleUserId);

        var parcial = (await HtmlAsync(client, $"{Periodo}&busqueda=PH-REF&parcial=true")).Trim();

        Assert.StartsWith("<div id=\"tes-resultados\"", parcial);
        Assert.DoesNotContain("<html", parcial);
        Assert.Contains($"Pago n.º {_datos.PagoId}", parcial);
        Assert.DoesNotContain($"Adelanto n.º {_datos.AdelantoId}", parcial);
        Assert.Contains("aria-label=\"Quitar la búsqueda «PH-REF»\"", parcial);

        var porProveedor = await HtmlAsync(client, $"{Periodo}&busqueda=Pagos%20Hechos&parcial=true");
        Assert.Contains($"Adelanto n.º {_datos.AdelantoId}", porProveedor);
        Assert.Contains($"Pago n.º {_datos.PagoId}", porProveedor);

        var nada = await HtmlAsync(client, $"{Periodo}&busqueda=nadie-se-llama-asi&parcial=true");
        Assert.Contains("Ningún pago ni adelanto coincide en marzo de 2003", nada);

        // Sin resultados, la cuenta elegida sigue con su nombre (la búsqueda en vivo no trae el resumen).
        var cuentaSinNada = await HtmlAsync(client, $"{Periodo}&cuenta={_datos.Banco}&busqueda=nadie-se-llama-asi&parcial=true");
        Assert.Contains("aria-label=\"Quitar el filtro de la cuenta Banco pagos hechos\"", cuentaSinNada);
    }

    [Fact]
    public async Task SinCuentasPorPagar_LaBusquedaYLaCuentaNoFiltran_NiDicenAQuienSeLePago()
    {
        using var soloVer = _factory.CreateClientWithUserId(CustomWebApplicationFactory.TesoreriaSoloVerUserId);

        var parcial = await HtmlAsync(soloVer, $"{Periodo}&busqueda=PH-REF&cuenta={_datos.Banco}&parcial=true");

        Assert.Contains("tu usuario necesita poder ver «Cuentas por Pagar».", parcial);
        Assert.DoesNotContain("PH-REF", parcial);
        Assert.DoesNotContain("suman", parcial);
        Assert.DoesNotContain($"Pago n.º {_datos.PagoId}", parcial);
    }

    // ── las cuentas de pago ─────────────────────────────────────────────────────

    [Fact]
    public async Task CrearYEditar_DeAntes_VanAPagosHechosConLaVentanaAbierta_YConservanElPeriodo()
    {
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.TesoreriaConfiguradorUserId);

        Assert.Equal("/Tesoreria?cuentas=nueva", DestinoRedireccion(await client.GetAsync("/Tesoreria/Crear")));
        Assert.Equal("/Tesoreria?desde=2003-03-01&hasta=2003-03-31&cuentas=nueva",
            DestinoRedireccion(await client.GetAsync("/Tesoreria/Crear?returnUrl=" + Uri.EscapeDataString(Periodo))));
        Assert.Equal("/Tesoreria?cuentas=nueva",
            DestinoRedireccion(await client.GetAsync("/Tesoreria/Crear?returnUrl=" + Uri.EscapeDataString("https://otro.sitio/Tesoreria?desde=2003-03-01"))));
        var editar = DestinoRedireccion(await client.GetAsync($"/Tesoreria/Editar/{_datos.Banco}"));
        Assert.Equal($"/Tesoreria?cuentas=editar&id={_datos.Banco}", editar);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/Tesoreria/Editar/987654")).StatusCode);

        var nueva = await HtmlAsync(client, "/Tesoreria?cuentas=nueva");
        Assert.Matches(@"<dialog id=""tes-cuentas"" class=""erp-dialogo erp-legible tes-cuentas"" aria-labelledby=""tes-cuentas-titulo"" data-dialogo-volver=""tes-mas-boton"" data-dialogo-al-cargar>", nueva);
        Assert.Contains("<dialog id=\"tes-nueva-cuenta\" class=\"erp-dialogo erp-legible\" aria-labelledby=\"tes-nueva-cuenta-titulo\" data-tes-nueva-cuenta-pagina data-tes-nueva-cuenta-al-cargar>", nueva);
        Assert.Single(Regex.Matches(nueva, "data-tes-nueva-cuenta-al-cargar"));

        var edicion = await HtmlAsync(client, editar);
        Assert.Contains($"<dialog id=\"tes-editar-cuenta-{_datos.Banco}\" class=\"erp-dialogo erp-legible\" aria-labelledby=\"tes-editar-cuenta-{_datos.Banco}-titulo\" data-tes-nueva-cuenta-pagina data-tes-nueva-cuenta-al-cargar>", edicion);
        Assert.Single(Regex.Matches(edicion, "data-tes-nueva-cuenta-al-cargar"));
        // B-10: la cuenta con movimientos avisa que cambiar el nombre o el tipo cambia cómo se ven sus pagos.
        Assert.Contains("Esta cuenta ya se usó en 2 pagos o adelantos.", Regex.Replace(edicion, @"\s+", " "));
        // La página de antes ya no se dibuja: el GET de Guardar no existe y el formulario de la ventana es el único.
        Assert.DoesNotContain("Nuevo origen de fondos", edicion);
    }

    [Fact]
    public async Task SoloConTesoreria_LaVentanaDeCuentasEsDeLectura_YCrearOEditarNoSeAbren()
    {
        using var soloVer = _factory.CreateClientWithUserId(CustomWebApplicationFactory.TesoreriaSoloVerUserId);

        var html = await HtmlAsync(soloVer, $"/Tesoreria?cuentas=editar&id={_datos.Banco}");

        Assert.Matches(@"<dialog id=""tes-cuentas""[^>]*data-dialogo-al-cargar[\s>]", html);
        Assert.Contains("<span class=\"erp-listado__cliente\">Banco pagos hechos</span>", html);
        Assert.Contains("<span class=\"badge-erp badge-erp-neutral\">Inactiva</span>", html);
        Assert.DoesNotContain("data-tes-nueva-cuenta", html);
        Assert.DoesNotContain("/Tesoreria/Eliminar/", html);
        Assert.DoesNotContain("/Tesoreria/Guardar", html);
        AssertDenegado(await soloVer.GetAsync("/Tesoreria/Crear"));
        AssertDenegado(await soloVer.GetAsync($"/Tesoreria/Editar/{_datos.Banco}"));
    }

    [Fact]
    public async Task UnRechazoComoPagina_ReabreLaVentanaConLoEscritoYElErrorJuntoAlCodigo_EnElMismoPeriodo()
    {
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.TesoreriaConfiguradorUserId);
        var vuelta = Periodo + "&cuentas=lista";

        var resp = await PostFormAsync(client, "/Tesoreria/Guardar", ("Codigo", "PH-BCO"), ("Nombre", "Repetida a propósito"), ("Tipo", "2"),
            ("Orden", "0"), ("Activo", "true"), ("returnUrl", vuelta));

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var html = WebUtility.HtmlDecode(await resp.Content.ReadAsStringAsync());
        Assert.Contains("Salió en marzo de 2003", html);
        Assert.Matches(@"<dialog id=""tes-cuentas""[^>]*data-dialogo-al-cargar[\s>]", html);
        Assert.Contains("<dialog id=\"tes-nueva-cuenta\" class=\"erp-dialogo erp-legible\" aria-labelledby=\"tes-nueva-cuenta-titulo\" data-tes-nueva-cuenta-pagina data-tes-nueva-cuenta-al-cargar>", html);
        Assert.Contains("value=\"Repetida a propósito\"", html);
        Assert.Contains("<p id=\"tes-nueva-cuenta-codigo-error\" class=\"erp-campo__error\">Ya existe una cuenta de pago con el código PH-BCO.</p>", html);
        Assert.Contains("<a class=\"erp-enlace\" href=\"#tes-nueva-cuenta-codigo\">Ya existe una cuenta de pago con el código PH-BCO.</a>", html);
        Assert.Contains($"<input type=\"hidden\" name=\"returnUrl\" value=\"{vuelta}\" data-tes-busqueda />", html);
        await using var ctx = await NuevoContextoAsync();
        Assert.False(await ctx.OrigenesFondos.AnyAsync(o => o.Nombre == "Repetida a propósito"));
    }

    [Fact]
    public async Task GuardarYEliminar_DesdeLaVentana_VuelvenALaListaDeCuentasConElAviso()
    {
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.TesoreriaConfiguradorUserId);
        var vuelta = Periodo + "&cuentas=lista";
        var codigo = "PH-NUEVA-" + Interlocked.Increment(ref _seq);

        var crear = await PostFormAsync(client, "/Tesoreria/Guardar", ("Codigo", codigo), ("Nombre", "Cuenta para borrar"), ("Tipo", "3"),
            ("Activo", "true"), ("returnUrl", vuelta));
        Assert.Equal(vuelta, DestinoRedireccion(crear));
        var lista = await HtmlAsync(client, vuelta);
        Assert.Matches(@"<dialog id=""tes-cuentas""[^>]*data-dialogo-al-cargar[\s>][\s\S]*Cuenta de pago creada\.[\s\S]*</dialog>", lista);

        int id;
        await using (var ctx = await NuevoContextoAsync())
            id = (await ctx.OrigenesFondos.AsNoTracking().SingleAsync(o => o.Codigo == codigo)).Id;
        var eliminar = await PostFormAsync(client, $"/Tesoreria/Eliminar/{id}", ("returnUrl", vuelta));
        Assert.Equal(vuelta, DestinoRedireccion(eliminar));
        Assert.Matches(@"<dialog id=""tes-cuentas""[\s\S]*Cuenta de pago eliminada\.[\s\S]*</dialog>", await HtmlAsync(client, vuelta));
        await using (var ctx = await NuevoContextoAsync())
            Assert.True((await ctx.OrigenesFondos.AsNoTracking().SingleAsync(o => o.Id == id)).IsDeleted);
    }

    // ── helpers ────────────────────────────────────────────────────────────────

    // Marzo de 2003: un banco con un pago vigente (con referencia) y uno anulado, y un efectivo (inactivo) con un adelanto.
    private async Task<Datos> SembrarMarzo2003Async()
    {
        await using var ctx = await NuevoContextoAsync();
        var banco = await ctx.OrigenesFondos.FirstOrDefaultAsync(o => o.Codigo == "PH-BCO");
        if (banco is not null)
        {
            var efectivoId = await ctx.OrigenesFondos.Where(o => o.Codigo == "PH-EFE").Select(o => o.Id).SingleAsync();
            var pagos = await ctx.PagosProveedor.Where(p => p.OrigenFondosId == banco.Id).OrderBy(p => p.Id).ToListAsync();
            var adelanto = await ctx.AnticiposProveedor.SingleAsync(a => a.OrigenFondosId == efectivoId);
            return new Datos(banco.Id, efectivoId, adelanto.ProveedorId, pagos[0].Id, pagos[1].Id, adelanto.Id);
        }

        var proveedor = new Proveedor { Cuit = "20300300301", RazonSocial = "Proveedor Pagos Hechos SRL", Activo = true };
        banco = new OrigenFondos { Codigo = "PH-BCO", Nombre = "Banco pagos hechos", Tipo = TipoOrigenFondos.CuentaBancaria, Activo = true };
        var efectivo = new OrigenFondos { Codigo = "PH-EFE", Nombre = "Efectivo pagos hechos", Tipo = TipoOrigenFondos.Efectivo, Activo = false };
        ctx.AddRange(proveedor, banco, efectivo);
        await ctx.SaveChangesAsync();
        var pago = new PagoProveedor
        {
            ProveedorId = proveedor.Id, Fecha = new DateTime(2003, 3, 10), Monto = 1234.50m, Medio = MedioPagoProveedor.Transferencia,
            Referencia = "PH-REF-1", OrigenFondosId = banco.Id
        };
        var anulado = new PagoProveedor
        {
            ProveedorId = proveedor.Id, Fecha = new DateTime(2003, 3, 11), Monto = 999m, Medio = MedioPagoProveedor.Efectivo,
            OrigenFondosId = banco.Id, Anulado = true, MotivoAnulacion = "error", AnuladoPor = "qa"
        };
        ctx.PagosProveedor.AddRange(pago, anulado);
        var anticipo = new AnticipoProveedor
        {
            ProveedorId = proveedor.Id, Fecha = new DateTime(2003, 3, 12), Monto = 100m, Medio = MedioPagoProveedor.Efectivo,
            OrigenFondosId = efectivo.Id
        };
        ctx.AnticiposProveedor.Add(anticipo);
        await ctx.SaveChangesAsync();
        return new Datos(banco.Id, efectivo.Id, proveedor.Id, pago.Id, anulado.Id, anticipo.Id);
    }

    private async Task<AppDbContext> NuevoContextoAsync()
    {
        var scope = _factory.Services.CreateScope();
        var contextFactory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>();
        return await contextFactory.CreateDbContextAsync();
    }

    // El HTML de la página, decodificado (Razor codifica «º», «ó» y «&»). El cliente guarda las cookies: el aviso de TempData viaja en una.
    private static async Task<string> HtmlAsync(HttpClient client, string url)
    {
        var resp = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        return WebUtility.HtmlDecode(await resp.Content.ReadAsStringAsync());
    }

    private static async Task<string> TokenAsync(HttpClient client)
    {
        var login = await client.GetAsync("/Identity/Account/Login");
        var match = Regex.Match(await login.Content.ReadAsStringAsync(), "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Assert.True(match.Success, "Sin token antiforgery.");
        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }

    private static async Task<HttpResponseMessage> PostFormAsync(HttpClient client, string url, params (string, string)[] campos)
    {
        var req = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new FormUrlEncodedContent(campos.Select(c => new KeyValuePair<string, string>(c.Item1, c.Item2)))
        };
        req.Headers.Add("RequestVerificationToken", await TokenAsync(client));
        return await client.SendAsync(req);
    }

    private static void AssertDenegado(HttpResponseMessage resp) =>
        Assert.True(resp.StatusCode == HttpStatusCode.Forbidden
                    || (resp.StatusCode == HttpStatusCode.Redirect && !resp.Headers.Location!.OriginalString.StartsWith("/Tesoreria", StringComparison.Ordinal)),
            $"Se esperaba 403 o la redirección a acceso denegado, llegó {(int)resp.StatusCode} {resp.Headers.Location}.");

    private static string DestinoRedireccion(HttpResponseMessage resp)
    {
        Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        return resp.Headers.Location!.OriginalString;
    }

    private async Task SembrarUsuarioAsync(string userId, int moduloId, params string[] permisos)
    {
        await using var db = await NuevoContextoAsync();
        if (await db.Users.AnyAsync(u => u.Id == userId))
            return;

        var roleId = userId + "-role";
        db.Roles.Add(new IdentityRole { Id = roleId, Name = roleId, NormalizedName = roleId.ToUpperInvariant() });
        db.Users.Add(new ApplicationUser
        {
            Id = userId, UserName = userId, NormalizedUserName = userId.ToUpperInvariant(),
            Email = $"{userId}@test.local", NormalizedEmail = $"{userId}@test.local".ToUpperInvariant(),
            Activo = true, RowVersion = new byte[8],
        });
        db.UserRoles.Add(new IdentityUserRole<string> { UserId = userId, RoleId = roleId });
        db.ModulosSistema.Add(new ModuloSistema { Id = moduloId, Nombre = roleId, Clave = $"{roleId}-test", Orden = 0, RowVersion = new byte[8] });
        for (var i = 0; i < permisos.Length; i++)
        {
            db.AccionesModulo.Add(new AccionModulo
            {
                Id = moduloId - i, ModuloId = moduloId, Nombre = permisos[i], Clave = $"permission-{i}", Orden = i, RowVersion = new byte[8],
            });
            db.RolPermisos.Add(new RolPermiso
            {
                RoleId = roleId, ModuloId = moduloId, AccionId = moduloId - i, ClaimValue = permisos[i], IsDeleted = false, RowVersion = new byte[8],
            });
        }
        await db.SaveChangesAsync();
    }
}
