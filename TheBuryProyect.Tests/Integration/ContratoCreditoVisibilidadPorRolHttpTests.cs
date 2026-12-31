using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Data.Seeds;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Constants;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Lo que ofrecen las pantallas de contratos coincide con lo que el servidor autoriza, para cada rol sembrado
/// (<see cref="RolesPermisosSeeder"/>) y para roles a medida con permisos parciales. La autorización no se supone: se mide con el POST real
/// (403 = no autorizado) sobre una venta a la que le falta la localidad del cliente, así que ningún caso llega a emitir un contrato.
/// </summary>
[Collection("HttpIntegration.3")]
public class ContratoCreditoVisibilidadPorRolHttpTests : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    private const string VentasSinCredito = "CtrVentasSinCredito";
    private const string CreditoSinEditar = "CtrCreditoSinEditar";
    private const string ConfiguraSinVerVentas = "CtrConfiguraSinVerVentas";
    private const string EditaConfiguracion = "CtrEditaConfiguracion";

    private static readonly Dictionary<string, string[]> RolesAMedida = new()
    {
        [VentasSinCredito] = ["ventas.view", "ventas.create", "ventas.update", "creditos.view", "cotizaciones.view", "cotizaciones.create", "cotizaciones.convert"],
        [CreditoSinEditar] = ["ventas.view", "creditos.view", "creditos.configure"],
        [ConfiguraSinVerVentas] = ["ventas.update", "creditos.view", "creditos.configure"],
        [EditaConfiguracion] = ["configuracion.view", "configuracion.update"],
    };

    private static int _counter = 81300;
    private readonly CustomWebApplicationFactory _factory;
    private readonly string _sfx = Guid.NewGuid().ToString("N")[..8];

    public ContratoCreditoVisibilidadPorRolHttpTests(CustomWebApplicationFactory factory) => _factory = factory;

    public static TheoryData<string> TodosLosRoles() => new()
    {
        Roles.SuperAdmin, Roles.Administrador, Roles.Gerente, Roles.Vendedor, Roles.Cajero, Roles.Repositor, Roles.Tecnico, Roles.Contador,
        VentasSinCredito, CreditoSinEditar, ConfiguraSinVerVentas, EditaConfiguracion
    };

    public async Task InitializeAsync()
    {
        await _factory.SeedTestUserAsync();
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        await RolesPermisosSeeder.SeedAsync(context, roles);

        var catalogo = await context.AccionesModulo.Include(a => a.Modulo).ToListAsync();
        foreach (var (rol, permisos) in RolesAMedida)
        {
            if (await roles.RoleExistsAsync(rol)) continue;
            Assert.True((await roles.CreateAsync(new IdentityRole(rol))).Succeeded);
            var roleId = (await roles.FindByNameAsync(rol))!.Id;
            foreach (var permiso in permisos)
            {
                var accion = catalogo.Single(a => $"{a.Modulo.Clave}.{a.Clave}" == permiso);
                context.RolPermisos.Add(new RolPermiso
                {
                    RoleId = roleId, ModuloId = accion.ModuloId, AccionId = accion.Id, ClaimValue = permiso, RowVersion = new byte[8]
                });
            }
            await context.SaveChangesAsync();
        }

        if (!await context.PlantillasContratoCredito.AnyAsync(p => p.Activa))
        {
            context.PlantillasContratoCredito.Add(new PlantillaContratoCredito
            {
                Nombre = "Plantilla prueba", Activa = true, NombreVendedor = "Vendedor prueba", DomicilioVendedor = "Calle 1", CiudadFirma = "Ciudad",
                Jurisdiccion = "Jurisdicción", TextoContrato = "contrato {{COMPRADOR_NOMBRE}}", TextoPagare = "pagaré {{PRECIO_TOTAL}}",
                VigenteDesde = DateTime.UtcNow.Date.AddDays(-5)
            });
        }
        if (!await context.ConfiguracionesPunitorio.AnyAsync())
        {
            context.ConfiguracionesPunitorio.Add(new ConfiguracionPunitorio
            {
                Porcentaje = 0m, PeriodoDias = 30, DiasGracia = 12, ProrrateoDiario = true, Activa = true, VigenteDesde = new DateOnly(2020, 1, 1)
            });
        }
        var medio = await context.ConfiguracionesPago.FirstOrDefaultAsync(c => c.TipoPago == TipoPago.CreditoPersonal);
        if (medio is null)
        {
            medio = new ConfiguracionPago { TipoPago = TipoPago.CreditoPersonal, Nombre = "Crédito personal" };
            context.ConfiguracionesPago.Add(medio);
        }
        medio.Activo = true;
        medio.TasaInteresMensualCreditoPersonal = 5m;
        // Sin referencias mínimas: acá se prueba quién puede, no el resto de los requisitos del crédito.
        var politica = await context.ConfiguracionesCredito.FirstOrDefaultAsync();
        if (politica is null)
            context.ConfiguracionesCredito.Add(politica = new ConfiguracionCredito());
        politica.ReferenciasVerificadasMinimas = 0;
        await context.SaveChangesAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory]
    [MemberData(nameof(TodosLosRoles))]
    public async Task GenerarContrato_SeOfreceExactamenteAQuienElServidorAutoriza(string rol)
    {
        var userId = await CrearUsuarioAsync(rol);
        var otroVendedor = await CrearUsuarioAsync(Roles.Vendedor);
        using var client = _factory.CreateClientWithUserId(userId);

        foreach (var propia in new[] { true, false })
        {
            var asignada = propia ? userId : otroVendedor;
            var autorizado = await GenerarAutorizadoAsync(client, (await SeedVentaAsync(asignada, completa: false)).VentaId);
            Assert.Equal(AutorizacionEsperada(rol, propia), autorizado);

            // Venta con todos los datos. Generar no exige caja: el detalle la ofrece igual con la caja cerrada o abierta.
            var venta = await SeedVentaAsync(asignada, completa: true);
            var enlace = $"/ContratoVentaCredito/Preparar?ventaId={venta.VentaId}";
            await AsegurarOfertaAsync(client, enlace, "data-contrato-generar-btn", autorizado);
            foreach (var abierta in new[] { false, true })
            {
                await CajaAbiertaAsync(abierta);
                await AsegurarOfertaAsync(client, $"/Venta/Details/{venta.VentaId}", $"href=\"{enlace}\"", autorizado);
            }

            var configurar = $"/Credito/ConfigurarVenta/{venta.CreditoId}?ventaId={venta.VentaId}";
            await AsegurarOfertaAsync(client, configurar + "&embedded=true", "id=\"btn-generar-contrato\"", autorizado);
            await AsegurarOfertaAsync(client, configurar, "id=\"btn-generar-contrato\"", autorizado);
        }

        Assert.False(await ConContextoAsync(c => c.ContratosVentaCredito.AnyAsync()));
    }

    [Theory]
    [MemberData(nameof(TodosLosRoles))]
    public async Task Cotizador_OfreceGenerarElContrato_SoloAQuienPuedeCompletarTodaLaCadena(string rol)
    {
        var userId = await CrearUsuarioAsync(rol);
        using var client = _factory.CreateClientWithUserId(userId);
        var pantalla = await client.GetAsync("/Cotizacion");
        if (pantalla.StatusCode != HttpStatusCode.OK)
            return;

        // Los mismos pasos que encadena el botón. Sin token antiforgery: con permiso el servidor responde 400, sin permiso 403.
        var venta = await SeedVentaAsync(userId, completa: false);
        var autorizado = await PermiteAsync(client, "/api/cotizacion/guardar")
            && await PermiteAsync(client, "/api/cotizacion/999999/conversion/convertir")
            && (await client.GetAsync($"/Credito/ConfigurarVenta/{venta.CreditoId}?ventaId={venta.VentaId}&embedded=true")).StatusCode == HttpStatusCode.OK
            && await GenerarAutorizadoAsync(client, venta.VentaId);

        var html = await HtmlAsync(pantalla);
        Assert.Equal(autorizado, Regex.IsMatch(html, "<button[^>]*id=\"cotizacion-credito-generar\""));
        Assert.Equal(!autorizado, html.Contains("data-contrato-sin-permiso", StringComparison.Ordinal));
        // cotizacion-simulador.js alterna clases de este id sin comprobar que exista.
        Assert.Contains("id=\"cotizacion-credito-generar\"", html);
    }

    [Theory]
    [MemberData(nameof(TodosLosRoles))]
    public async Task PlantillaDeContrato_EsEditableExactamenteParaQuienPuedeGuardarla(string rol)
    {
        using var client = _factory.CreateClientWithUserId(await CrearUsuarioAsync(rol));
        var puedeGuardar = await PermiteAsync(client, "/ConfiguracionContratoCredito");
        Assert.Equal(rol is Roles.SuperAdmin or EditaConfiguracion, puedeGuardar);

        var pantalla = await client.GetAsync("/ConfiguracionContratoCredito");
        if (pantalla.StatusCode != HttpStatusCode.OK)
        {
            Assert.False(puedeGuardar);
            return;
        }

        var html = await HtmlAsync(pantalla);
        Assert.Equal(puedeGuardar, html.Contains("Guardar plantilla", StringComparison.Ordinal));
        Assert.Equal(!puedeGuardar, html.Contains("Solo lectura: tu rol no permite cambiar esta configuración", StringComparison.Ordinal));
        Assert.Equal(!puedeGuardar, Regex.IsMatch(html, "<textarea[^>]*readonly[^>]*id=\"TextoContrato\"|<textarea[^>]*id=\"TextoContrato\"[^>]*readonly"));
    }

    [Theory]
    [MemberData(nameof(TodosLosRoles))]
    public async Task ConfigurarVenta_EnlazaLaConfiguracionGlobal_SoloSiElUsuarioPuedeAbrirla(string rol)
    {
        var userId = await CrearUsuarioAsync(rol);
        using var client = _factory.CreateClientWithUserId(userId);
        var venta = await SeedVentaAsync(userId, completa: true);
        var pantalla = await client.GetAsync($"/Credito/ConfigurarVenta/{venta.CreditoId}?ventaId={venta.VentaId}");
        if (pantalla.StatusCode != HttpStatusCode.OK)
            return;

        var puedeAbrir = (await client.GetAsync("/ConfiguracionPago/CreditoPersonal")).StatusCode == HttpStatusCode.OK;

        Assert.Equal(puedeAbrir, (await HtmlAsync(pantalla)).Contains("Ajustes del crédito personal", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ListadoDePlantillas_ConDosActivasDeIgualVigencia_AnunciaLaQueUsaElContrato()
    {
        var venta = await SeedVentaAsync(await CrearUsuarioAsync(Roles.Vendedor), completa: true);
        var (primera, segunda) = await ConContextoAsync(async context =>
        {
            PlantillaContratoCredito Nueva(string nombre) => new()
            {
                Nombre = nombre, Activa = true, NombreVendedor = "Vendedor prueba", DomicilioVendedor = "Calle 1", CiudadFirma = "Ciudad",
                Jurisdiccion = "Jurisdicción", TextoContrato = "contrato {{COMPRADOR_NOMBRE}}", TextoPagare = "pagaré {{PRECIO_TOTAL}}",
                VigenteDesde = DateTime.UtcNow.Date.AddDays(-1)
            };
            var a = Nueva("Empate primera");
            context.PlantillasContratoCredito.Add(a);
            await context.SaveChangesAsync();
            var b = Nueva("Empate segunda");
            context.PlantillasContratoCredito.Add(b);
            await context.SaveChangesAsync();
            // El listado ordena solo por vigencia: ante el empate el orden lo decide el motor. Sin estos índices SQLite devuelve primero
            // la de menor Id, como se observó en SQL Server.
            await context.Database.ExecuteSqlRawAsync(
                "DROP INDEX IF EXISTS IX_PlantillasContratoCredito_Activa; DROP INDEX IF EXISTS IX_PlantillasContratoCredito_VigenteDesde");
            return (a, b);
        });

        using var scope = _factory.Services.CreateScope();
        var contrato = await scope.ServiceProvider.GetRequiredService<IContratoVentaCreditoService>().GenerarAsync(venta.VentaId, "prueba");
        using var client = _factory.CreateClientWithUserId(await CrearUsuarioAsync(EditaConfiguracion));
        var html = await HtmlAsync(await client.GetAsync("/PlantillaContratoCredito"));

        var enUso = contrato.PlantillaContratoCreditoId == segunda.Id ? segunda : primera;
        Assert.Contains($"«{enUso.Nombre}» es la plantilla en uso", html);
        await ConContextoAsync(context => context.Database.ExecuteSqlRawAsync("DELETE FROM ContratosVentaCredito"));
    }

    [Theory]
    [InlineData(EstadoVenta.Presupuesto, true)]
    [InlineData(EstadoVenta.PendienteFinanciacion, true)]
    [InlineData(EstadoVenta.Cancelada, false)]
    [InlineData(EstadoVenta.Confirmada, false)]
    [InlineData(EstadoVenta.Facturada, false)]
    [InlineData(EstadoVenta.Entregada, false)]
    public async Task ConContrato_PrepararOfreceConfirmar_SoloSiLaVentaTodaviaSePuedeConfirmar(EstadoVenta estado, bool ofrece)
    {
        var userId = await CrearUsuarioAsync(Roles.Gerente);
        var venta = await SeedVentaAsync(userId, completa: true);
        using (var scope = _factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<IContratoVentaCreditoService>().GenerarAsync(venta.VentaId, "prueba");
        // El archivo solo tiene que existir: se usa uno de la aplicación para no escribir un PDF.
        await ConContextoAsync(c => c.ContratosVentaCredito.Where(x => x.VentaId == venta.VentaId).ExecuteUpdateAsync(x => x
            .SetProperty(p => p.EstadoDocumento, EstadoDocumento.Verificado).SetProperty(p => p.RutaArchivo, "appsettings.json")));
        await ConContextoAsync(c => c.Ventas.Where(v => v.Id == venta.VentaId).ExecuteUpdateAsync(v => v.SetProperty(p => p.Estado, estado)));
        using var client = _factory.CreateClientWithUserId(userId);

        var html = await HtmlAsync(await client.GetAsync($"/ContratoVentaCredito/Preparar?ventaId={venta.VentaId}"));

        Assert.Contains("Ver / imprimir contrato", html);
        Assert.Equal(ofrece, html.Contains("data-contrato-confirmar-form", StringComparison.Ordinal));
        Assert.Equal(!ofrece, html.Contains("no hay nada que confirmar", StringComparison.Ordinal));
        await ConContextoAsync(c => c.Database.ExecuteSqlRawAsync("DELETE FROM ContratosVentaCredito"));
    }

    [Fact]
    public async Task LasVistas_SoloConsultanPermisosDelCatalogo()
    {
        // «configuraciones.*» no existe en el catálogo: la comprobación daba siempre falso, salvo para SuperAdmin.
        var catalogo = await ConContextoAsync(c => c.AccionesModulo.Select(a => a.Modulo.Clave + "." + a.Clave).ToListAsync());
        var vistas = Path.Combine(RaizDelRepositorio(), "Views");

        var inexistentes = Directory.EnumerateFiles(vistas, "*.cshtml", SearchOption.AllDirectories)
            .SelectMany(archivo => Regex.Matches(File.ReadAllText(archivo), "TienePermiso\\(\\s*\"([^\"]+)\"\\s*,\\s*\"([^\"]+)\"")
                .Select(m => (Archivo: Path.GetRelativePath(vistas, archivo), Modulo: m.Groups[1].Value, Accion: m.Groups[2].Value)))
            .Where(p => !catalogo.Any(claim => PermissionAliasHelper.MatchesPermissionClaim(claim, p.Modulo, p.Accion)))
            .Select(p => $"{p.Archivo}: {p.Modulo}.{p.Accion}")
            .ToList();

        Assert.True(inexistentes.Count == 0, "Permisos fuera del catálogo: " + string.Join("; ", inexistentes));
    }

    // ---------------------------------------------------------------- helpers

    /// <summary>Matriz aprobada: un cambio de permisos efectivos tiene que verse acá, no pasar inadvertido.</summary>
    private static bool AutorizacionEsperada(string rol, bool propia) => rol switch
    {
        Roles.SuperAdmin or Roles.Administrador or Roles.Gerente => true,
        Roles.Vendedor => propia,
        _ => false
    };

    private static async Task AsegurarOfertaAsync(HttpClient client, string url, string accion, bool autorizado)
    {
        var respuesta = await client.GetAsync(url);
        if (respuesta.StatusCode != HttpStatusCode.OK)
        {
            Assert.False(autorizado, $"{url} respondió {respuesta.StatusCode} a quien puede generar el contrato: {await respuesta.Content.ReadAsStringAsync()}");
            return;
        }

        var html = await HtmlAsync(respuesta);
        Assert.True(autorizado == html.Contains(accion, StringComparison.Ordinal),
            $"{url}: el servidor {(autorizado ? "autoriza" : "deniega")} y la pantalla {(autorizado ? "no ofrece" : "ofrece")} «Generar contrato».");
        Assert.Equal(!autorizado, html.Contains("data-contrato-sin-permiso", StringComparison.Ordinal));
    }

    private static async Task<bool> GenerarAutorizadoAsync(HttpClient client, int ventaId)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/ContratoVentaCredito/Generar")
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = await TokenAsync(client), ["ventaId"] = ventaId.ToString()
            })
        };
        request.Headers.Add("X-Requested-With", "XMLHttpRequest");
        var respuesta = await client.SendAsync(request);
        if (respuesta.StatusCode == HttpStatusCode.Forbidden)
            return false;

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Contains("localidad", await respuesta.Content.ReadAsStringAsync());
        return true;
    }

    private static async Task<bool> PermiteAsync(HttpClient client, string url) =>
        (await client.PostAsync(url, new FormUrlEncodedContent([]))).StatusCode != HttpStatusCode.Forbidden;

    private static async Task<string> HtmlAsync(HttpResponseMessage respuesta) =>
        WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());

    private static async Task<string> TokenAsync(HttpClient client)
    {
        var login = await client.GetAsync("/Identity/Account/Login");
        var match = Regex.Match(await login.Content.ReadAsStringAsync(), "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Assert.True(match.Success, "Sin token antiforgery.");
        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }

    /// <summary>Turno del nombre de usuario que <c>TestAuthHandler</c> emite para todos.</summary>
    private Task<int> CajaAbiertaAsync(bool abierta) => ConContextoAsync(async context =>
    {
        const string usuario = "testuser";
        var turno = await context.AperturasCaja.SingleOrDefaultAsync(a => a.UsuarioApertura == usuario);
        if (turno is null)
        {
            turno = new AperturaCaja { Caja = new Caja { Codigo = "CAJA-CTR", Nombre = "Caja contratos" }, UsuarioApertura = usuario, FechaApertura = DateTime.UtcNow };
            context.AperturasCaja.Add(turno);
        }
        turno.Cerrada = !abierta;
        return await context.SaveChangesAsync();
    });

    private async Task<string> CrearUsuarioAsync(string rol)
    {
        using var scope = _factory.Services.CreateScope();
        var usuarios = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var nombre = $"ctr{Interlocked.Increment(ref _counter)}{_sfx}";
        var usuario = new ApplicationUser { UserName = nombre, Email = $"{nombre}@test.com", EmailConfirmed = true, Activo = true };
        Assert.True((await usuarios.CreateAsync(usuario, "Test123!")).Succeeded);
        Assert.True((await usuarios.AddToRoleAsync(usuario, rol)).Succeeded);
        return usuario.Id;
    }

    /// <summary>Borrador a crédito ya configurado y sin contrato; <paramref name="completa"/> = false deja sin localidad al cliente.</summary>
    private Task<(int VentaId, int CreditoId)> SeedVentaAsync(string vendedorUserId, bool completa) => ConContextoAsync(async context =>
    {
        var n = Interlocked.Increment(ref _counter);
        var cliente = new Cliente
        {
            Nombre = $"Cliente{n}", Apellido = "CONTRATO", TipoDocumento = "DNI", NumeroDocumento = $"30{n}", Domicilio = "Calle 1",
            Telefono = "1122334455", Localidad = completa ? "Ciudad" : null
        };
        var producto = new Producto
        {
            Codigo = $"PCV{n}", Nombre = $"Producto {n}", Categoria = new Categoria { Codigo = $"CCV{n}", Nombre = $"Categoría {n}", Activo = true },
            Marca = new Marca { Codigo = $"MCV{n}", Nombre = $"Marca {n}", Activo = true }, PrecioCompra = 600m, PrecioVenta = 1000m,
            StockActual = 10, Activo = true
        };
        var credito = new Credito
        {
            Cliente = cliente, Numero = $"CRE-CV-{n}", MontoSolicitado = 1000m, MontoAprobado = 1000m, SaldoPendiente = 1000m, TasaInteres = 0m,
            CantidadCuotas = 1, MontoCuota = 1000m, TotalAPagar = 1000m, FechaPrimeraCuota = DateTime.UtcNow.Date.AddMonths(1),
            Estado = EstadoCredito.Configurado
        };
        credito.Cuotas.Add(new Cuota { NumeroCuota = 1, MontoCapital = 1000m, MontoTotal = 1000m, FechaVencimiento = credito.FechaPrimeraCuota.Value });
        var venta = new Venta
        {
            Cliente = cliente, Credito = credito, Numero = $"VCV-{n}", FechaVenta = DateTime.UtcNow, Estado = EstadoVenta.Presupuesto,
            TipoPago = TipoPago.CreditoPersonal, Subtotal = 1000m, Total = 1000m, EstadoAutorizacion = EstadoAutorizacionVenta.NoRequiere,
            FechaConfiguracionCredito = DateTime.UtcNow, VendedorUserId = vendedorUserId, VendedorNombre = "vendedor"
        };
        venta.Detalles.Add(new VentaDetalle
        {
            Producto = producto, Cantidad = 1, PrecioUnitario = 1000m, Subtotal = 1000m, SubtotalFinalNeto = 1000m, SubtotalFinal = 1000m
        });
        context.Ventas.Add(venta);
        await context.SaveChangesAsync();
        return (venta.Id, credito.Id);
    });

    private async Task<T> ConContextoAsync<T>(Func<AppDbContext, Task<T>> accion)
    {
        using var scope = _factory.Services.CreateScope();
        await using var context = await scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContextAsync();
        return await accion(context);
    }

    private static string RaizDelRepositorio()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "TheBuryProyect.csproj")))
                return dir.FullName;
        }
        throw new DirectoryNotFoundException("No se encontró la raíz del repositorio.");
    }
}
