using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Services.Documentos;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Configuración → Documentos por el pipeline HTTP real: un rechazo del servicio vuelve con lo escrito y el motivo junto a su campo,
/// guardar sin tocar no cambia lo guardado, y las listas hablan de documentos y momentos, no de códigos internos.
/// </summary>
[Collection("HttpIntegration.1")]
public class DocumentosConfigPantallasHttpTests : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    private readonly CustomWebApplicationFactory _factory;
    private HttpClient _cliente = null!;

    public DocumentosConfigPantallasHttpTests(CustomWebApplicationFactory factory) => _factory = factory;

    public async Task InitializeAsync()
    {
        await _factory.SeedTestUserAsync();
        await using var ctx = await ContextoAsync();
        await DocumentoSeeder.EnsureAsync(ctx, NullLogger.Instance);
        _cliente = _factory.CreateAuthenticatedClient();
    }

    public Task DisposeAsync()
    {
        _cliente.Dispose();
        return Task.CompletedTask;
    }

    private async Task<AppDbContext> ContextoAsync()
        => await _factory.Services.CreateScope().ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContextAsync();

    private async Task<T> LeerAsync<T>(Func<AppDbContext, Task<T>> consulta)
    {
        await using var ctx = await ContextoAsync();
        return await consulta(ctx);
    }

    private async Task<string> HtmlAsync(string ruta)
    {
        using var resp = await _cliente.GetAsync(ruta);
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        return await resp.Content.ReadAsStringAsync();
    }

    /// <summary>Los campos del formulario de la pantalla, como los mandaría el navegador sin tocar nada.</summary>
    private static List<KeyValuePair<string, string>> Campos(string html)
    {
        var form = Regex.Match(html, "<form[^>]*data-cfg-form.*?</form>", RegexOptions.Singleline).Value;
        Assert.NotEmpty(form);
        form = Regex.Replace(form, "<template.*?</template>", "", RegexOptions.Singleline);
        var campos = new List<KeyValuePair<string, string>>();
        foreach (Match m in Regex.Matches(form, "<(input|select|textarea)\\b[^>]*>", RegexOptions.Singleline))
        {
            var nombre = Atributo(m.Value, "name");
            if (nombre is null || Regex.IsMatch(m.Value, "\\sdisabled\\b")) continue;
            if (m.Groups[1].Value == "select")
            {
                var opciones = Regex.Matches(form[m.Index..form.IndexOf("</select>", m.Index, StringComparison.Ordinal)], "<option[^>]*>");
                var elegida = opciones.FirstOrDefault(o => Regex.IsMatch(o.Value, "\\sselected\\b")) ?? opciones.First();
                campos.Add(new(nombre, Atributo(elegida.Value, "value") ?? ""));
            }
            else if (m.Groups[1].Value == "textarea")
            {
                var desde = m.Index + m.Length;
                var texto = WebUtility.HtmlDecode(form[desde..form.IndexOf("</textarea>", desde, StringComparison.Ordinal)]);
                campos.Add(new(nombre, Regex.Replace(texto, "^\r?\n", "")));
            }
            else if (Atributo(m.Value, "type") is not ("checkbox" or "radio") || Regex.IsMatch(m.Value, "\\schecked\\b"))
            {
                campos.Add(new(nombre, Atributo(m.Value, "value") ?? ""));
            }
        }

        return campos;
    }

    private static string? Atributo(string etiqueta, string nombre)
        => Regex.Match(etiqueta, $"\\s{nombre}=\"([^\"]*)\"") is { Success: true } m ? WebUtility.HtmlDecode(m.Groups[1].Value) : null;

    private async Task<HttpResponseMessage> GuardarAsync(string ruta, params (string Campo, string Valor)[] cambios)
    {
        var campos = Campos(await HtmlAsync(ruta));
        foreach (var (campo, valor) in cambios)
        {
            campos.RemoveAll(c => c.Key == campo);
            campos.Add(new(campo, valor));
        }

        return await _cliente.PostAsync(ruta, new FormUrlEncodedContent(campos));
    }

    private static string ErrorDe(string html, string id)
        => WebUtility.HtmlDecode(Regex.Match(html, $"<span[^>]*id=\"{id}\"[^>]*>(.*?)</span>", RegexOptions.Singleline).Groups[1].Value).Trim();

    private Task<PlantillaDocumento> PlantillaAsync(string codigo)
        => LeerAsync(ctx => ctx.PlantillasDocumento.AsNoTracking().Include(p => p.Versiones).SingleAsync(p => p.Codigo == codigo));

    // ------------------------------------------------------------------ Rechazos

    [Fact]
    public async Task Plantilla_Rechazada_VuelveConLoEscritoYElMotivoEnElTexto()
    {
        var plantilla = await LeerAsync(ctx => ctx.PlantillasDocumento.AsNoTracking().OrderBy(p => p.Id).FirstAsync());

        using var resp = await GuardarAsync($"/DocumentosConfig/PlantillaEdit/{plantilla.Id}",
            ("Contenido", "Hola {{cliente.noExiste}} de prueba"), ("Nombre", "Nombre a medio cambiar"));

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var html = await resp.Content.ReadAsStringAsync();
        Assert.Contains("data-cfg-rechazado=\"si\"", html);
        Assert.Contains("cliente.noExiste", ErrorDe(html, "doc-contenido-error"));
        var campos = Campos(html).ToLookup(c => c.Key, c => c.Value);
        Assert.Equal("Hola {{cliente.noExiste}} de prueba", campos["Contenido"].Single());
        Assert.Equal("Nombre a medio cambiar", campos["Nombre"].Single());
        Assert.Equal(plantilla.Nombre, (await PlantillaAsync(plantilla.Codigo)).Nombre);
    }

    [Theory]
    [InlineData("Prefijo", "QA-1", "Prefijo-error")]
    [InlineData("Nombre", "   ", "Nombre-error")]
    public async Task Tipo_Rechazado_MuestraElMotivoJuntoAlCampo(string campo, string valor, string error)
    {
        var id = await LeerAsync(ctx => ctx.TiposDocumento.OrderBy(t => t.Id).Select(t => t.Id).FirstAsync());

        using var resp = await GuardarAsync($"/DocumentosConfig/TipoEdit/{id}", (campo, valor), ("Descripcion", "Descripción a medio escribir"));

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var html = await resp.Content.ReadAsStringAsync();
        Assert.NotEmpty(ErrorDe(html, error));
        Assert.Contains(Campos(html), c => c is { Key: "Descripcion", Value: "Descripción a medio escribir" });
    }

    // DF-10: un prefijo que ya usa otro tipo vuelve junto a su campo y dice qué tipo lo usa.
    [Fact]
    public async Task Tipo_ConElPrefijoDeOtroTipo_DiceQuienLoUsaJuntoAlCampo()
    {
        var tipos = await LeerAsync(ctx => ctx.TiposDocumento.OrderBy(t => t.Id)
            .Select(t => new { t.Id, t.Nombre, t.Prefijo }).Take(2).ToListAsync());
        Assert.Equal(2, tipos.Count);
        Assert.NotEqual(tipos[0].Prefijo, tipos[1].Prefijo);

        using var resp = await GuardarAsync($"/DocumentosConfig/TipoEdit/{tipos[0].Id}", ("Prefijo", tipos[1].Prefijo));

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var error = ErrorDe(await resp.Content.ReadAsStringAsync(), "Prefijo-error");
        Assert.StartsWith($"El prefijo {tipos[1].Prefijo}", error);
        Assert.Contains($"«{tipos[1].Nombre}»", error);
        Assert.Equal(tipos[0].Prefijo,
            await LeerAsync(ctx => ctx.TiposDocumento.Where(t => t.Id == tipos[0].Id).Select(t => t.Prefijo).SingleAsync()));
    }

    // B-3: dos tipos que ya tenían el mismo prefijo (de antes de DF-10) se avisan en la lista, con sus nombres; sin repetidos, no hay aviso.
    [Fact]
    public async Task Tipos_ConUnPrefijoYaRepetido_LoAvisaConLosDosNombres()
    {
        Assert.DoesNotContain("data-doc-prefijos-repetidos", await HtmlAsync("/DocumentosConfig/Tipos"));

        var tipos = await LeerAsync(ctx => ctx.TiposDocumento.OrderBy(t => t.Id)
            .Select(t => new { t.Id, t.Nombre, t.Prefijo }).Take(2).ToListAsync());
        using (var ctx = await ContextoAsync())
        {
            var segundo = await ctx.TiposDocumento.SingleAsync(t => t.Id == tipos[1].Id);
            segundo.Prefijo = tipos[0].Prefijo.ToLowerInvariant();
            await ctx.SaveChangesAsync();
        }
        try
        {
            var html = WebUtility.HtmlDecode(await HtmlAsync("/DocumentosConfig/Tipos"));
            Assert.Contains("data-doc-prefijos-repetidos", html);
            var nombres = new[] { tipos[0].Nombre, tipos[1].Nombre }.OrderBy(n => n, StringComparer.CurrentCulture).ToArray();
            Assert.Contains($"{tipos[0].Prefijo.ToUpperInvariant()}: «{nombres[0]}» y «{nombres[1]}».", html);
        }
        finally
        {
            using var ctx = await ContextoAsync();
            var segundo = await ctx.TiposDocumento.SingleAsync(t => t.Id == tipos[1].Id);
            segundo.Prefijo = tipos[1].Prefijo;
            await ctx.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task Paquete_SinDocumentos_LoPideJuntoALaLista()
    {
        var id = await LeerAsync(ctx => ctx.PaquetesDocumentales.OrderBy(p => p.Id).Select(p => p.Id).FirstAsync());

        using var resp = await GuardarAsync($"/DocumentosConfig/PaqueteEdit/{id}", ("PlantillaIds", ""));

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        Assert.Contains("Elegí al menos un documento.", WebUtility.HtmlDecode(await resp.Content.ReadAsStringAsync()));
        Assert.NotEqual(0, await LeerAsync(ctx => ctx.Set<PaqueteDocumentalItem>().CountAsync(i => i.PaqueteDocumentalId == id)));
    }

    // ------------------------------------------------------------------ Guardar sin tocar

    [Fact]
    public async Task Plantillas_GuardadasSinTocar_NoCambianNiSumanVersion()
    {
        foreach (var antes in await LeerAsync(ctx => ctx.PlantillasDocumento.AsNoTracking().Include(p => p.Versiones).ToListAsync()))
        {
            using var resp = await GuardarAsync($"/DocumentosConfig/PlantillaEdit/{antes.Id}");
            Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);

            var despues = await PlantillaAsync(antes.Codigo);
            Assert.Equal(Foto(antes), Foto(despues));
        }

        static string Foto(PlantillaDocumento p) => string.Join("|", p.Nombre, p.TipoDocumentoId, p.Descripcion, p.Activa, p.VigenteDesde, p.VigenteHasta,
            p.VersionActual, p.RequiereFirma, p.FirmantesRequeridos, p.Copias, p.Versiones.Count);
    }

    [Fact]
    public async Task Reglas_GuardadasSinTocar_ConservanSuCondicionExacta()
    {
        foreach (var antes in await LeerAsync(ctx => ctx.ReglasDocumento.AsNoTracking().ToListAsync()))
        {
            using var resp = await GuardarAsync($"/DocumentosConfig/ReglaEdit/{antes.Id}");
            Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);

            var despues = await LeerAsync(ctx => ctx.ReglasDocumento.AsNoTracking().SingleAsync(r => r.Id == antes.Id));
            Assert.Equal(Foto(antes), Foto(despues));
        }

        static string Foto(ReglaDocumento r) => string.Join("|", r.Nombre, r.EventoCodigo, r.CondicionJson, r.PlantillaDocumentoId, r.PaqueteDocumentalId,
            r.Prioridad, r.Activa, r.Obligatoria, r.GrupoExclusion, r.ExigeFirmaParaContinuar);
    }

    // ------------------------------------------------------------------ Listas

    [Theory]
    [InlineData("/DocumentosConfig/Plantillas")]
    [InlineData("/DocumentosConfig/Reglas")]
    [InlineData("/DocumentosConfig/Paquetes")]
    [InlineData("/DocumentosConfig/Tipos")]
    public async Task Listas_NoMuestranCodigosInternos(string ruta)
    {
        var codigos = EventosDocumentales.Todos.Select(e => e.Codigo)
            .Concat(await LeerAsync(ctx => ctx.PlantillasDocumento.Select(p => p.Codigo).ToListAsync()))
            .Concat(await LeerAsync(ctx => ctx.PaquetesDocumentales.Select(p => p.Codigo).ToListAsync()))
            .Where(c => c.Contains('_'));

        var html = await HtmlAsync(ruta);
        var contenido = html[html.IndexOf("id=\"main-content\"", StringComparison.Ordinal)..];
        var visible = Regex.Replace(Regex.Replace(contenido, "<script.*?</script>", " ", RegexOptions.Singleline), "<[^>]+>", " ");

        Assert.All(codigos, c => Assert.DoesNotContain(c, visible));
    }

    [Fact]
    public async Task PlantillaInactiva_NoDiceQueSeGenera()
    {
        var regla = await LeerAsync(ctx => ctx.ReglasDocumento.AsNoTracking().Include(r => r.PlantillaDocumento)
            .FirstAsync(r => r.Activa && r.PlantillaDocumentoId != null));
        await ActivaAsync(regla.PlantillaDocumentoId!.Value, false);
        try
        {
            Assert.Contains("No se genera mientras esté inactiva", WebUtility.HtmlDecode(await HtmlAsync("/DocumentosConfig/Plantillas")));
            Assert.Contains("Hoy no se genera: la plantilla está inactiva.", WebUtility.HtmlDecode(await HtmlAsync("/DocumentosConfig/Reglas")));
        }
        finally
        {
            await ActivaAsync(regla.PlantillaDocumentoId.Value, true);
        }
    }

    private Task<int> ActivaAsync(int plantillaId, bool activa)
        => LeerAsync(ctx => ctx.PlantillasDocumento.Where(p => p.Id == plantillaId).ExecuteUpdateAsync(s => s.SetProperty(p => p.Activa, activa)));
}
