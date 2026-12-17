using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Data.Seeds;
using TheBuryProject.Models.Constants;
using TheBuryProject.Models.Entities;
using TheBuryProject.Services.Moneda;
using TheBuryProject.Tests.Helpers;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// DEF-15 (C-13/VP-06): pipeline HTTP real del reporte de diferencias de cambio. Las pruebas de servicio (Fase47Cobros, Fase47Reporte, Fase47Codex)
/// ya cubren el cálculo; acá se prueba lo que solo existe en el controlador:
/// <list type="bullet">
/// <item>la compuerta: fuera del laboratorio las cuatro rutas dan 404 aun para SuperAdmin, sin consultar ni escribir nada;</item>
/// <item>los permisos con los roles reales del sembrador (ver, exportar y vincular);</item>
/// <item>el CSV: mismas filas que la pantalla, cada fila cuadra (cuota a origen + diferencia = pesos de la cuota; esos pesos + punitorio + ajuste =
/// cobrado) y el texto libre no se interpreta como fórmula (CWE-1236, la misma regla que el CSV de Devoluciones);</item>
/// <item>vincular y quitar: el importe con formato argentino llega exacto y el retorno solo vuelve al propio reporte.</item>
/// </list>
/// El servicio se reemplaza por uno con importes conocidos: una diferencia positiva y una negativa con punitorio y descuento del medio de pago.
/// </summary>
[Collection("HttpIntegration.1")]
public class DiferenciasCambioHttpTests :
    IClassFixture<DiferenciasCambioHttpTests.FabricaLaboratorio>,
    IClassFixture<DiferenciasCambioHttpTests.FabricaFueraDelLaboratorio>,
    IAsyncLifetime
{
    private const string Ruta = "/Reporte/DiferenciasCambio";
    private const string ClienteConFormula = "=HYPERLINK(\"http://ejemplo.invalid\",\"Cliente\")";

    private readonly FabricaLaboratorio _laboratorio;
    private readonly FabricaFueraDelLaboratorio _fuera;
    private readonly Dictionary<string, string> _usuarioPorRol = new();

    public DiferenciasCambioHttpTests(FabricaLaboratorio laboratorio, FabricaFueraDelLaboratorio fuera)
    {
        _laboratorio = laboratorio;
        _fuera = fuera;
    }

    // ------------------------------------------------------------------ fábricas y servicio con importes conocidos

    public sealed class FabricaLaboratorio : CustomWebApplicationFactory
    {
        public DiferenciasCambioFijas Servicio { get; } = new();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.ConfigureTestServices(s =>
            {
                s.AddSingleton<IInstalacionDolares>(new InstalacionDolaresDePrueba(laboratorio: true));
                s.AddSingleton<IDiferenciasCambioService>(Servicio);
            });
        }
    }

    /// <summary>Fuera del laboratorio y con el criterio C-13 sin resolver: es la situación de toda instalación real hoy.</summary>
    public sealed class FabricaFueraDelLaboratorio : CustomWebApplicationFactory
    {
        public DiferenciasCambioFijas Servicio { get; } = new();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.ConfigureTestServices(s =>
            {
                s.AddSingleton<IInstalacionDolares>(new InstalacionDolaresDePrueba(laboratorio: false));
                s.AddSingleton<IDiferenciasCambioService>(Servicio);
            });
        }
    }

    public sealed class DiferenciasCambioFijas : IDiferenciasCambioService
    {
        private int _consultas;
        public int Consultas => Volatile.Read(ref _consultas);
        public ConcurrentQueue<VinculacionComprobante> Vinculaciones { get; } = new();
        public ConcurrentQueue<(int Id, string Motivo)> Quitados { get; } = new();

        public static readonly FilaDiferenciaCambio Positiva = new(
            101, new DateOnly(2026, 12, 1), 1, "CRE-USD-0001", 7, ClienteConFormula, 1, "Tarjeta Débito",
            1_000m, 1_600m, 50m, 40_000m, 8_000m, 2_000m, 50_000m,
            80_000m, 30_000m, 0m, 0m, 8_000m, 88_000m,
            [new ComprobanteVinculado(5, TipoComprobanteDiferenciaCambio.NotaDebito, "0001-00000123", new DateOnly(2026, 12, 3), 30_000m, null, "contador", DateTime.UtcNow)]);

        // Dólar a la baja, con US$ 5 de punitorio a la cotización del cobro y 5 % de descuento del medio sobre lo cobrado en pesos.
        public static readonly FilaDiferenciaCambio Negativa = new(
            102, new DateOnly(2026, 12, 2), 1, "CRE-USD-0001", 7, ClienteConFormula, 2, "-2+3",
            1_000m, 800m, 50m, 40_000m, 8_000m, 2_000m, 50_000m,
            40_000m, -10_000m, 5m, 4_000m, -2_200m, 41_800m,
            []);

        public Task<ReporteDiferenciasCambio> ConsultarAsync(FiltroDiferenciasCambio filtro, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _consultas);
            var filas = new[] { Positiva, Negativa };
            var subtotal = new SubtotalDiferencia("7", ClienteConFormula, 2, 30_000m, -10_000m);
            return Task.FromResult(new ReporteDiferenciasCambio(filtro, filas, [subtotal],
                [new SubtotalDiferencia("1", "CRE-USD-0001", 2, 30_000m, -10_000m)],
                [new SubtotalDiferencia("2026-12", "12/2026", 2, 30_000m, -10_000m)]));
        }

        public Task<ComprobanteDiferenciaCambio> VincularComprobanteAsync(VinculacionComprobante datos, CancellationToken cancellationToken = default)
        {
            Vinculaciones.Enqueue(datos);
            return Task.FromResult(new ComprobanteDiferenciaCambio { Id = 900 + Vinculaciones.Count, PagoCuotaId = datos.PagoCuotaId, Numero = datos.Numero });
        }

        public Task QuitarComprobanteAsync(int comprobanteId, string motivo, CancellationToken cancellationToken = default)
        {
            Quitados.Enqueue((comprobanteId, motivo));
            return Task.CompletedTask;
        }
    }

    // ------------------------------------------------------------------ usuarios con los roles reales del sembrador

    public async Task InitializeAsync()
    {
        foreach (var fabrica in new CustomWebApplicationFactory[] { _laboratorio, _fuera })
            await fabrica.SeedTestUserAsync();

        using var scope = _laboratorio.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await RolesPermisosSeeder.SeedAsync(context, scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>());
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        foreach (var rol in new[] { Roles.Administrador, Roles.Gerente, Roles.Contador, Roles.Vendedor, Roles.Cajero, Roles.Repositor, Roles.Tecnico })
        {
            var nombre = $"def15-{rol.ToLowerInvariant()}";
            var existente = await userManager.FindByNameAsync(nombre);
            if (existente is null)
            {
                existente = new ApplicationUser { UserName = nombre, Email = $"{nombre}@test.local", EmailConfirmed = true, Activo = true };
                Assert.True((await userManager.CreateAsync(existente, "Test123!")).Succeeded);
                Assert.True((await userManager.AddToRoleAsync(existente, rol)).Succeeded);
            }
            _usuarioPorRol[rol] = existente.Id;
        }
    }

    public Task DisposeAsync() => Task.CompletedTask;

    // ------------------------------------------------------------------ compuerta C-13/VP-06

    [Fact]
    public async Task FueraDelLaboratorio_LasCuatroRutas_Dan404_AunParaSuperAdmin_SinConsultarNiEscribir()
    {
        using var client = _fuera.CreateAuthenticatedClient();
        var token = await ObtenerTokenAsync(client);

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(Ruta)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{Ruta}/Csv")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsync($"{Ruta}/Vincular", Formulario(token,
            ("pagoCuotaId", "101"), ("tipo", "NotaDebito"), ("numero", "ND-1"), ("fecha", "2026-12-03")))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsync($"{Ruta}/Quitar/5", Formulario(token, ("motivo", "Cargado por error")))).StatusCode);

        Assert.Equal(0, _fuera.Servicio.Consultas);
        Assert.Empty(_fuera.Servicio.Vinculaciones);
        Assert.Empty(_fuera.Servicio.Quitados);
    }

    [Fact]
    public async Task EnElLaboratorio_SuperAdmin_VeElReporte()
    {
        using var client = _laboratorio.CreateAuthenticatedClient();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(Ruta)).StatusCode);
    }

    // ------------------------------------------------------------------ permisos con los roles reales

    /// <summary>
    /// Ver exige reportes.view; exportar, además reportes.export; vincular o quitar, reportes.view (atributo de la clase) y creditos.configure.
    /// Contador ve y exporta pero no vincula (no tiene creditos.configure); Vendedor tiene creditos.configure pero no ve reportes, así que tampoco vincula.
    /// </summary>
    [Theory]
    [InlineData(Roles.Administrador, true, true, true)]
    [InlineData(Roles.Gerente, true, true, true)]
    [InlineData(Roles.Contador, true, true, false)]
    [InlineData(Roles.Vendedor, false, false, false)]
    [InlineData(Roles.Cajero, false, false, false)]
    [InlineData(Roles.Repositor, false, false, false)]
    [InlineData(Roles.Tecnico, false, false, false)]
    public async Task EnElLaboratorio_PermisosPorRolReal(string rol, bool ve, bool exporta, bool vincula)
    {
        using var client = _laboratorio.CreateClientWithUserId(_usuarioPorRol[rol]);

        var index = await client.GetAsync(Ruta);
        if (ve)
        {
            Assert.Equal(HttpStatusCode.OK, index.StatusCode);
            var html = await index.Content.ReadAsStringAsync();
            Assert.Equal(exporta, html.Contains("Exportar CSV", StringComparison.Ordinal));
            Assert.Equal(vincula, html.Contains("Vincular comprobante", StringComparison.Ordinal));
        }
        else
        {
            Assert.True(Denegado(index), $"{rol} no debería ver el reporte (HTTP {(int)index.StatusCode}).");
        }

        var csv = await client.GetAsync($"{Ruta}/Csv");
        if (exporta) Assert.Equal(HttpStatusCode.OK, csv.StatusCode);
        else Assert.True(Denegado(csv), $"{rol} no debería exportar (HTTP {(int)csv.StatusCode}).");

        var numero = $"ND-{rol}";
        var token = await ObtenerTokenAsync(client);
        var vincular = await client.PostAsync($"{Ruta}/Vincular", Formulario(token,
            ("pagoCuotaId", "101"), ("tipo", "NotaDebito"), ("numero", numero), ("fecha", "2026-12-03")));
        if (vincula)
        {
            Assert.Equal(HttpStatusCode.Redirect, vincular.StatusCode);
            Assert.Contains(_laboratorio.Servicio.Vinculaciones, v => v.Numero == numero);
        }
        else
        {
            Assert.True(Denegado(vincular), $"{rol} no debería vincular (HTTP {(int)vincular.StatusCode}).");
            Assert.DoesNotContain(_laboratorio.Servicio.Vinculaciones, v => v.Numero == numero);
        }
    }

    // ------------------------------------------------------------------ pantalla y CSV

    [Fact]
    public async Task EnElLaboratorio_ElCsvTieneLasMismasFilasQueLaPantalla_YCadaFilaCuadra()
    {
        using var client = _laboratorio.CreateClientWithUserId(_usuarioPorRol[Roles.Contador]);

        var html = WebUtility.HtmlDecode(await (await client.GetAsync(Ruta)).Content.ReadAsStringAsync());
        Assert.Equal("$ 30.000,00", Total(html, "positivas"));
        Assert.Equal("−$ 10.000,00", Total(html, "negativas"));
        Assert.Equal("$ 20.000,00", Total(html, "neto"));

        var respuesta = await client.GetAsync($"{Ruta}/Csv");
        Assert.Equal("text/csv", respuesta.Content.Headers.ContentType?.MediaType);
        Assert.Matches(@"^diferencias-de-cambio-\d{8}-\d{4}\.csv$", respuesta.Content.Headers.ContentDisposition?.FileNameStar
                                                                     ?? respuesta.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
        var bytes = await respuesta.Content.ReadAsByteArrayAsync();
        Assert.Equal(Encoding.UTF8.GetPreamble(), bytes.Take(3).ToArray());   // Excel en español abre los acentos bien

        var lineas = Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3).Split("\r\n", StringSplitOptions.RemoveEmptyEntries)
            .Select(l => l.Split('\n', StringSplitOptions.RemoveEmptyEntries)).SelectMany(l => l).ToList();
        var encabezado = Celdas(lineas[0]);
        Assert.Equal(20, encabezado.Count);
        var filas = lineas.Skip(1).Select(Celdas).ToList();
        Assert.Equal(new[] { "101", "102" }, filas.Select(f => f[4]));

        decimal N(IReadOnlyList<string> f, string columna) => decimal.Parse(f[encabezado.IndexOf(columna)], CultureInfo.InvariantCulture);
        foreach (var f in filas)
        {
            Assert.Equal(N(f, "Pesos cobrados por la cuota"), N(f, "Cuota a origen") + N(f, "Diferencia de cambio"));
            Assert.Equal(N(f, "Cuota a origen"), N(f, "Capital a origen") + N(f, "Interés a origen") + N(f, "Gastos a origen"));
            Assert.Equal(N(f, "Total cobrado"), N(f, "Pesos cobrados por la cuota") + N(f, "Pesos a punitorio") + N(f, "Ajuste medio de pago"));
        }
        // El neto de la pantalla es la suma de la columna; positivas y negativas no se compensan dentro de una fila.
        Assert.Equal(20_000m, filas.Sum(f => N(f, "Diferencia de cambio")));
        Assert.Equal(30_000m, filas.Where(f => N(f, "Diferencia de cambio") > 0m).Sum(f => N(f, "Diferencia de cambio")));
        Assert.Equal(-10_000m, filas.Where(f => N(f, "Diferencia de cambio") < 0m).Sum(f => N(f, "Diferencia de cambio")));
        Assert.Equal(129_800m, filas.Sum(f => N(f, "Total cobrado")));
        Assert.Equal("0001-00000123", Regex.Match(filas[0][encabezado.IndexOf("Comprobantes")], @"NotaDebito (\S+) 2026-12-03").Groups[1].Value);
    }

    [Fact]
    public async Task EnElLaboratorio_ElCsvNoDejaTextoQueUnaPlanillaEjecuteComoFormula()
    {
        using var client = _laboratorio.CreateClientWithUserId(_usuarioPorRol[Roles.Contador]);

        var texto = await (await client.GetAsync($"{Ruta}/Csv")).Content.ReadAsStringAsync();
        var filas = texto.TrimStart('\uFEFF').Split('\n', StringSplitOptions.RemoveEmptyEntries).Skip(1).Select(l => Celdas(l.TrimEnd('\r'))).ToList();

        Assert.All(filas, f => Assert.Equal("'" + ClienteConFormula, f[2]));   // el apóstrofo hace que Excel y LibreOffice lo muestren como texto
        Assert.Equal("Tarjeta Débito", filas[0][5]);
        Assert.Equal("'-2+3", filas[1][5]);                                     // un texto con forma de cuenta también
        Assert.Equal("-10000.00", filas[1][14]);                                // los importes negativos siguen siendo números
    }

    // ------------------------------------------------------------------ vincular y quitar

    [Fact]
    public async Task EnElLaboratorio_Vincular_LeeElImporteConFormatoArgentino_YVuelveSoloAlPropioReporte()
    {
        using var client = _laboratorio.CreateClientWithUserId(_usuarioPorRol[Roles.Gerente]);
        var token = await ObtenerTokenAsync(client);

        var conFiltro = await client.PostAsync($"{Ruta}/Vincular", Formulario(token,
            ("pagoCuotaId", "101"), ("tipo", "NotaDebito"), ("numero", "ND-IMPORTE"), ("fecha", "2026-12-03"), ("importe", "30.000,50"),
            ("volverA", $"{Ruta}?desde=2026-12-01&hasta=2026-12-31")));
        Assert.Equal(HttpStatusCode.Redirect, conFiltro.StatusCode);
        Assert.Equal($"{Ruta}?desde=2026-12-01&hasta=2026-12-31", conFiltro.Headers.Location?.OriginalString);
        var vinculada = Assert.Single(_laboratorio.Servicio.Vinculaciones, v => v.Numero == "ND-IMPORTE");
        Assert.Equal(30_000.50m, vinculada.Importe);
        Assert.Equal(new DateOnly(2026, 12, 3), vinculada.Fecha);

        foreach (var ajeno in new[] { "https://ejemplo.invalid/Reporte/DiferenciasCambio", "//ejemplo.invalid", "/Credito/Index" })
        {
            var respuesta = await client.PostAsync($"{Ruta}/Quitar/5", Formulario(token, ("motivo", "Cargado por error"), ("volverA", ajeno)));
            Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
            Assert.Equal(Ruta, respuesta.Headers.Location?.OriginalString.TrimEnd('/'));
        }
        Assert.Equal(3, _laboratorio.Servicio.Quitados.Count(q => q.Id == 5 && q.Motivo == "Cargado por error"));
    }

    [Fact]
    public async Task EnElLaboratorio_Vincular_UnImporteQueNoEsNumero_NoLlegaAlServicio()
    {
        using var client = _laboratorio.CreateClientWithUserId(_usuarioPorRol[Roles.Administrador]);
        var token = await ObtenerTokenAsync(client);

        var respuesta = await client.PostAsync($"{Ruta}/Vincular", Formulario(token,
            ("pagoCuotaId", "101"), ("tipo", "NotaDebito"), ("numero", "ND-INVALIDO"), ("fecha", "2026-12-03"), ("importe", "treinta mil")));

        Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
        Assert.DoesNotContain(_laboratorio.Servicio.Vinculaciones, v => v.Numero == "ND-INVALIDO");
    }

    // ------------------------------------------------------------------ utilidades

    private static FormUrlEncodedContent Formulario(string token, params (string Clave, string Valor)[] campos) =>
        new(campos.Select(c => new KeyValuePair<string, string>(c.Clave, c.Valor))
            .Prepend(new KeyValuePair<string, string>("__RequestVerificationToken", token)));

    private static string Total(string html, string cual)
    {
        var match = Regex.Match(html, $"data-total-{cual}>([^<]+)<");
        Assert.True(match.Success, $"No se renderizó el total «{cual}».");
        // El HTML puede llevar espacios no separables entre el signo y el importe: se comparan como espacios comunes.
        return Regex.Replace(match.Groups[1].Value, @"[\u00A0\u202F\s]+", " ").Trim();
    }

    /// <summary>Separa una línea del CSV por «;» respetando las comillas dobles («""» dentro de un campo es una comilla).</summary>
    private static List<string> Celdas(string linea)
    {
        var celdas = new List<string>();
        var actual = new StringBuilder();
        var entreComillas = false;
        for (var i = 0; i < linea.Length; i++)
        {
            var c = linea[i];
            if (entreComillas)
            {
                if (c == '"' && i + 1 < linea.Length && linea[i + 1] == '"') { actual.Append('"'); i++; }
                else if (c == '"') entreComillas = false;
                else actual.Append(c);
            }
            else if (c == '"') entreComillas = true;
            else if (c == ';') { celdas.Add(actual.ToString()); actual.Clear(); }
            else actual.Append(c);
        }
        celdas.Add(actual.ToString());
        return celdas;
    }

    private static bool Denegado(HttpResponseMessage r) =>
        r.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized
        || ((int)r.StatusCode is >= 300 and < 400
            && (r.Headers.Location?.ToString().Contains("AccessDenied", StringComparison.OrdinalIgnoreCase) ?? false));

    private static async Task<string> ObtenerTokenAsync(HttpClient client)
    {
        var login = await client.GetAsync("/Identity/Account/Login");
        var html = await login.Content.ReadAsStringAsync();
        var match = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Assert.True(match.Success, $"Sin token antiforgery (HTTP {(int)login.StatusCode}).");
        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }
}
