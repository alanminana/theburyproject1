using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data;
using TheBuryProject.Data.Seeds;
using TheBuryProject.Models.Entities;
using TheBuryProject.Services.Documentos;
using Xunit.Abstractions;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Cierre final, B7 R2: la configuración documental con cada combinación de sus tres permisos (managetemplates, managerules, managetypes),
/// sin documentos.view. Cada área abre solo con su permiso, la entrada lleva a la primera que el usuario puede administrar y ninguna
/// pantalla que abre ofrece un enlace o una vista previa que después le responda «acceso denegado».
/// </summary>
[Collection("HttpIntegration.1")]
public class DocumentosConfigCombinacionesPermisosHttpTests : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    private const string Plantillas = "documentos.managetemplates";
    private const string Reglas = "documentos.managerules";
    private const string Tipos = "documentos.managetypes";

    // Pantalla → permiso que exige (el atributo [PermisoRequerido] del controlador).
    private static readonly (string Ruta, string Permiso)[] Areas =
    {
        ("/DocumentosConfig/Plantillas", Plantillas), ("/DocumentosConfig/PlantillaEdit", Plantillas),
        ("/DocumentosConfig/Empresa", Plantillas), ("/DocumentosConfig/Variables", Plantillas),
        ("/DocumentosConfig/Reglas", Reglas), ("/DocumentosConfig/ReglaEdit", Reglas),
        ("/DocumentosConfig/Paquetes", Reglas), ("/DocumentosConfig/PaqueteEdit", Reglas),
        ("/DocumentosConfig/Tipos", Tipos), ("/DocumentosConfig/TipoEdit", Tipos),
    };

    private readonly CustomWebApplicationFactory _factory;
    private readonly ITestOutputHelper _out;
    private readonly string _sfx = Guid.NewGuid().ToString("N")[..8];

    public DocumentosConfigCombinacionesPermisosHttpTests(CustomWebApplicationFactory factory, ITestOutputHelper output)
    {
        _factory = factory;
        _out = output;
    }

    public async Task InitializeAsync()
    {
        await _factory.SeedTestUserAsync();
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await RolesPermisosSeeder.SeedAsync(context, scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>());
        // Plantillas, reglas, paquetes con documentos y tipos de ejemplo: cada pantalla muestra sus filas, sus «Editar» y sus vistas previas.
        await DocumentoSeeder.EnsureAsync(context, NullLogger.Instance);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    public static IEnumerable<object[]> Combinaciones() => new[]
    {
        new object[] { new[] { Plantillas } },
        new object[] { new[] { Reglas } },
        new object[] { new[] { Tipos } },
        new object[] { new[] { Plantillas, Reglas } },
        new object[] { new[] { Plantillas, Tipos } },
        new object[] { new[] { Reglas, Tipos } },
        new object[] { new[] { Plantillas, Reglas, Tipos } },
    };

    [Theory]
    [MemberData(nameof(Combinaciones))]
    public async Task CadaCombinacion_AbreSusAreas_YNoOfreceNadaQueLeNieguen(string[] permisos)
    {
        using var client = await ClienteConPermisosAsync(permisos);

        // La entrada lleva a la primera área administrable, en el orden Plantillas, Reglas, Tipos.
        var esperada = permisos.Contains(Plantillas) ? "Plantillas" : permisos.Contains(Reglas) ? "Reglas" : "Tipos";
        using (var entrada = await client.GetAsync("/DocumentosConfig"))
        {
            Assert.Equal(HttpStatusCode.Redirect, entrada.StatusCode);
            Assert.EndsWith($"/DocumentosConfig/{esperada}", entrada.Headers.Location?.ToString());
        }

        foreach (var (ruta, permiso) in Areas)
        {
            using var resp = await client.GetAsync(ruta);
            if (permisos.Contains(permiso))
                Assert.True(resp.StatusCode == HttpStatusCode.OK, $"{string.Join("+", permisos)}: {ruta} debía abrir y fue HTTP {(int)resp.StatusCode}.");
            else
                Assert.True(Denegado(resp), $"{string.Join("+", permisos)}: {ruta} NO debía abrir y fue HTTP {(int)resp.StatusCode}.");
        }

        // Recorre lo que ofrecen las pantallas que abre (enlaces y botones de vista previa dentro del contenido): nada puede negarse.
        var pendientes = new Queue<string>(Areas.Where(a => permisos.Contains(a.Permiso)).Select(a => a.Ruta));
        var vistas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var negados = new List<string>();
        var revisados = 0;
        while (pendientes.Count > 0 && revisados < 80)
        {
            var ruta = pendientes.Dequeue();
            if (!vistas.Add(Clave(ruta))) continue;
            revisados++;
            using var resp = await client.GetAsync(ruta);
            if (Denegado(resp))
            {
                negados.Add($"GET {ruta} -> {(int)resp.StatusCode}");
                continue;
            }
            var tipo = resp.Content.Headers.ContentType?.MediaType;
            if (tipo != "text/html" || !ruta.StartsWith("/DocumentosConfig", StringComparison.OrdinalIgnoreCase)) continue;
            foreach (var destino in Ofrecidos(await resp.Content.ReadAsStringAsync()))
                pendientes.Enqueue(destino);
        }

        _out.WriteLine($"{string.Join("+", permisos)}: {revisados} destinos revisados, {negados.Count} negados.");
        Assert.True(negados.Count == 0,
            $"{string.Join("+", permisos)}: la pantalla ofrece destinos que después niega:\n" + string.Join("\n", negados));
    }

    /// <summary>Enlaces y vistas previas del contenido de la página (no del menú lateral) que van a la configuración o a los documentos.</summary>
    private static IEnumerable<string> Ofrecidos(string html)
    {
        var inicio = html.IndexOf("id=\"main-content\"", StringComparison.Ordinal);
        var fin = html.IndexOf("</main>", Math.Max(inicio, 0), StringComparison.Ordinal);
        var contenido = inicio >= 0 && fin > inicio ? html[inicio..fin] : html;
        foreach (Match m in Regex.Matches(contenido, "(?:href|data-doc-preview-url)=\"(/Documento[^\"#]*)\""))
            yield return WebUtility.HtmlDecode(m.Groups[1].Value);
    }

    // Una sola visita por acción: /PlantillaEdit/3 y /PlantillaEdit/7 exigen lo mismo.
    private static string Clave(string ruta) => Regex.Replace(ruta.Split('?')[0], @"/\d+$", "");

    private static bool Denegado(HttpResponseMessage r) =>
        r.StatusCode == HttpStatusCode.Forbidden
        || r.StatusCode == HttpStatusCode.Unauthorized
        || ((int)r.StatusCode is >= 300 and < 400
            && (r.Headers.Location?.ToString().Contains("AccessDenied", StringComparison.OrdinalIgnoreCase) ?? false));

    private async Task<HttpClient> ClienteConPermisosAsync(string[] permisos)
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var nombre = $"DocCfg_{string.Join("_", permisos.Select(p => p.Split('.')[1]))}_{_sfx}";
        var roleId = Guid.NewGuid().ToString();
        context.Roles.Add(new IdentityRole { Id = roleId, Name = nombre, NormalizedName = nombre.ToUpperInvariant() });
        await context.SaveChangesAsync();
        foreach (var claim in permisos)
        {
            var partes = claim.Split('.', 2);
            var accion = await context.AccionesModulo.Include(a => a.Modulo)
                .SingleAsync(a => a.Modulo.Clave == partes[0] && a.Clave == partes[1]);
            context.RolPermisos.Add(new RolPermiso
            {
                RoleId = roleId, ModuloId = accion.ModuloId, AccionId = accion.Id,
                ClaimValue = claim, IsDeleted = false, RowVersion = new byte[8]
            });
        }
        await context.SaveChangesAsync();

        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser { UserName = $"u_{nombre}", Email = $"u_{nombre}@test.com", EmailConfirmed = true, Activo = true };
        Assert.True((await userManager.CreateAsync(user, "Test123!")).Succeeded);
        Assert.True((await userManager.AddToRoleAsync(user, nombre)).Succeeded);
        return _factory.CreateClientWithUserId(user.Id);
    }
}
