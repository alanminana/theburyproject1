using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Data.Seeds;
using TheBuryProject.Models.Constants;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Documentos;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// DEF-01 (A6): verificar, rechazar y eliminar documentos de cliente exigen cada uno su permiso propio (clientes.verifydocs,
/// clientes.rejectdocs, clientes.deletedocs) en lugar de clientes.edit, y regenerar un documento emitido Firmado exige además
/// documentos.regeneratesigned. Se prueba en el servidor (403 sin efecto) y en las pantallas (cada botón solo con su permiso), con
/// roles propios armados sobre las acciones sembradas. Los roles sembrados conservan el acceso efectivo que tenían antes del cambio.
/// </summary>
[Collection("HttpIntegration.3")]
public class PermisosDocumentalesHttpTests(CustomWebApplicationFactory factory) : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    private const string AvisoSinRegenerarFirmados = "requiere el permiso «Regenerar firmados»";
    private static readonly string[] Operaciones = ["Verificar", "VerificarTodos", "VerificarBatch", "Rechazar", "RechazarBatch", "Delete"];
    private static int _dni = 37_500_000;
    private static int _secuencia = 15_000;

    public async Task InitializeAsync()
    {
        await factory.SeedTestUserAsync();
        using var scope = factory.Services.CreateScope();
        await RolesPermisosSeeder.SeedAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>(),
            scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>());
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private static string PermisoDe(string operacion) => operacion switch
    {
        "Verificar" or "VerificarTodos" or "VerificarBatch" => "verifydocs",
        "Rechazar" or "RechazarBatch" => "rejectdocs",
        _ => "deletedocs"
    };

    // ------------------------------------------------------------------ Servidor: documentos de cliente

    [Theory]
    [InlineData("verifydocs")]
    [InlineData("rejectdocs")]
    [InlineData("deletedocs")]
    public async Task CadaPermisoNuevo_HabilitaSoloSuAccion(string permiso)
    {
        using var client = await ClienteConPermisosAsync("clientes.view", "clientes.viewdocs", $"clientes.{permiso}");
        var token = await TokenAsync(client);

        foreach (var operacion in Operaciones)
        {
            var (denegado, efecto) = await EjecutarAsync(client, token, operacion);
            var permitido = PermisoDe(operacion) == permiso;
            Assert.True(denegado != permitido, $"clientes.{permiso}: {operacion} denegado={denegado}, se esperaba permitido={permitido}");
            Assert.True(efecto == permitido, $"clientes.{permiso}: {operacion} efecto={efecto}, se esperaba {permitido}");
        }
    }

    [Fact]
    public async Task ClientesUpdateSinLosPermisosNuevos_YaNoVerificaRechazaNiElimina()
    {
        using var client = await ClienteConPermisosAsync("clientes.view", "clientes.viewdocs", "clientes.update");
        var token = await TokenAsync(client);

        foreach (var operacion in Operaciones)
        {
            var (denegado, efecto) = await EjecutarAsync(client, token, operacion);
            Assert.True(denegado, $"clientes.update ya no alcanza para {operacion}");
            Assert.False(efecto, $"{operacion} no debe cambiar el documento");
        }
    }

    // ------------------------------------------------------------------ Pantallas: documentos de cliente

    [Theory]
    [InlineData("verifydocs")]
    [InlineData("rejectdocs")]
    [InlineData("deletedocs")]
    [InlineData("update")]
    public async Task LasPantallasDeDocumentos_OfrecenCadaBotonSoloConSuPermiso(string permiso)
    {
        var clienteId = await CrearClienteAsync();
        var doc = await CrearDocumentoClienteAsync(clienteId);
        using var client = await ClienteConPermisosAsync("clientes.view", "clientes.viewdocs", $"clientes.{permiso}");
        var verifica = permiso == "verifydocs";
        var rechaza = permiso == "rejectdocs";
        var elimina = permiso == "deletedocs";

        var listado = await HtmlAsync(client, $"/DocumentoCliente?clienteId={clienteId}");
        Assert.Equal(verifica, listado.Contains($"action=\"/DocumentoCliente/Verificar/{doc}", StringComparison.Ordinal));
        Assert.Equal(rechaza, listado.Contains($"data-documento-rechazar=\"/DocumentoCliente/Rechazar/{doc}", StringComparison.Ordinal));
        Assert.Equal(rechaza, listado.Contains("id=\"modal-rechazar-documento\"", StringComparison.Ordinal));
        Assert.Equal(elimina, listado.Contains($"action=\"/DocumentoCliente/Delete/{doc}", StringComparison.Ordinal));

        var detalle = await HtmlAsync(client, $"/DocumentoCliente/Details/{doc}");
        Assert.Equal(verifica, detalle.Contains($"action=\"/DocumentoCliente/Verificar/{doc}", StringComparison.Ordinal));
        Assert.Equal(rechaza, detalle.Contains("id=\"rechazarForm\"", StringComparison.Ordinal));
        Assert.Equal(elimina, detalle.Contains($"action=\"/DocumentoCliente/Delete/{doc}", StringComparison.Ordinal));

        var ficha = await HtmlAsync(client, $"/Cliente/Details/{clienteId}");
        Assert.Equal(verifica, ficha.Contains($"action=\"/DocumentoCliente/Verificar/{doc}", StringComparison.Ordinal));
        Assert.Equal(rechaza, ficha.Contains($"action=\"/DocumentoCliente/Rechazar/{doc}", StringComparison.Ordinal));
        // La pestaña y el modal de rechazo siguen dependiendo solo de clientes.viewdocs (DocumentosPorRolHttpTests).
        Assert.Contains("id=\"panel-documentacion\"", ficha);
    }

    // ------------------------------------------------------------------ Regenerar documentos emitidos

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Regenerar_ElFirmadoExigeRegenerarFirmados_ElNoFirmadoSoloGenerar(bool conRegenerarFirmados)
    {
        var cotizacionId = await CrearCotizacionAsync();
        var generado = await CrearDocumentoEmitidoAsync(cotizacionId, EstadoDocumentoGenerado.Generado);
        var firmado = await CrearDocumentoEmitidoAsync(cotizacionId, EstadoDocumentoGenerado.Firmado);
        using var client = await ClienteConPermisosAsync(conRegenerarFirmados
            ? ["documentos.view", "documentos.generate", "documentos.regeneratesigned"]
            : ["documentos.view", "documentos.generate"]);
        var token = await TokenAsync(client);

        // Un documento no firmado se sigue regenerando con documentos.generate.
        await RegenerarAsync(client, token, generado, confirmarSobreFirmado: false);
        Assert.Equal(EstadoDocumentoGenerado.Reemplazado, await EstadoEmitidoAsync(generado));
        await HtmlAsync(client, "/Documento");

        // Un firmado, aun con la confirmación explícita, solo con «Regenerar firmados».
        await RegenerarAsync(client, token, firmado, confirmarSobreFirmado: true);
        var aviso = await HtmlAsync(client, "/Documento");
        if (conRegenerarFirmados)
        {
            Assert.Equal(EstadoDocumentoGenerado.Reemplazado, await EstadoEmitidoAsync(firmado));
            Assert.DoesNotContain(AvisoSinRegenerarFirmados, aviso);
        }
        else
        {
            Assert.Equal(EstadoDocumentoGenerado.Firmado, await EstadoEmitidoAsync(firmado));
            Assert.False(await ConContextoAsync(ctx => ctx.DocumentosGenerados.AnyAsync(d => d.ReemplazaADocumentoId == firmado)));
            Assert.Contains(AvisoSinRegenerarFirmados, aviso);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PanelDocumentos_OfreceRegenerarUnFirmadoSoloConRegenerarFirmados(bool conRegenerarFirmados)
    {
        var cotizacionId = await CrearCotizacionAsync();
        var generado = await CrearDocumentoEmitidoAsync(cotizacionId, EstadoDocumentoGenerado.Generado);
        var firmado = await CrearDocumentoEmitidoAsync(cotizacionId, EstadoDocumentoGenerado.Firmado);
        using var client = await ClienteConPermisosAsync(conRegenerarFirmados
            ? ["cotizaciones.view", "documentos.view", "documentos.generate", "documentos.regeneratesigned"]
            : ["cotizaciones.view", "documentos.view", "documentos.generate"]);

        var html = await HtmlAsync(client, $"/Cotizacion/Detalles/{cotizacionId}");

        var regenerables = Regex.Matches(html, "<form[^>]*action=\"/Documento/Regenerar\"[^>]*>(.*?)</form>", RegexOptions.Singleline)
            .Select(m => Regex.Match(m.Groups[1].Value, "name=\"id\" value=\"(\\d+)\"").Groups[1].Value)
            .ToList();
        Assert.Contains($"{generado}", regenerables);
        Assert.Equal(conRegenerarFirmados, regenerables.Contains($"{firmado}"));
        Assert.Equal(conRegenerarFirmados, html.Contains("name=\"confirmarSobreFirmado\"", StringComparison.Ordinal));
        // Sin firmar, cancelar ni regenerar el firmado no queda un «Más acciones» vacío.
        Assert.Equal(conRegenerarFirmados ? 2 : 1, Regex.Matches(html, "<details class=\"doc-op-more\">").Count);
    }

    // ------------------------------------------------------------------ Roles sembrados: mismo acceso efectivo que antes

    [Theory]
    [InlineData(Roles.Administrador, true)]
    [InlineData(Roles.Gerente, true)]
    [InlineData(Roles.Vendedor, false)]   // P6 (cierre integral): el Vendedor sembrado ya no verifica, rechaza, elimina ni regenera firmados
    [InlineData(Roles.Cajero, false)]
    [InlineData(Roles.Contador, false)]
    public async Task RolesSembrados_ConservanElAccesoEfectivoDeAntes(string rol, bool puede)
    {
        using var client = await ClienteHttpAsync(rol);
        var token = await TokenAsync(client);

        foreach (var operacion in Operaciones)
        {
            var (denegado, efecto) = await EjecutarAsync(client, token, operacion);
            Assert.True(denegado != puede, $"{rol}: {operacion} denegado={denegado}");
            Assert.True(efecto == puede, $"{rol}: {operacion} efecto={efecto}");
        }

        var firmado = await CrearDocumentoEmitidoAsync(await CrearCotizacionAsync(), EstadoDocumentoGenerado.Firmado);
        await RegenerarAsync(client, token, firmado, confirmarSobreFirmado: true);
        Assert.Equal(puede ? EstadoDocumentoGenerado.Reemplazado : EstadoDocumentoGenerado.Firmado, await EstadoEmitidoAsync(firmado));
    }

    // ------------------------------------------------------------------ Ayudas

    /// <summary>Ejecuta una operación sobre un documento pendiente propio: devuelve si se denegó y si el documento cambió.</summary>
    private async Task<(bool Denegado, bool Efecto)> EjecutarAsync(HttpClient client, string token, string operacion)
    {
        var clienteId = await CrearClienteAsync();
        var doc = await CrearDocumentoClienteAsync(clienteId);
        var respuesta = operacion switch
        {
            "Verificar" => await PostAsync(client, token, $"/DocumentoCliente/Verificar/{doc}"),
            "VerificarTodos" => await PostAsync(client, token, "/DocumentoCliente/VerificarTodos", ("clienteId", $"{clienteId}")),
            "VerificarBatch" => await PostJsonAsync(client, token, "/DocumentoCliente/VerificarBatch", new { ids = new[] { doc } }),
            "Rechazar" => await PostAsync(client, token, $"/DocumentoCliente/Rechazar/{doc}", ("motivo", "Ilegible")),
            "RechazarBatch" => await PostJsonAsync(client, token, "/DocumentoCliente/RechazarBatch", new { ids = new[] { doc }, motivo = "Ilegible" }),
            "Delete" => await PostAsync(client, token, $"/DocumentoCliente/Delete/{doc}"),
            _ => throw new ArgumentOutOfRangeException(nameof(operacion))
        };

        var (estado, eliminado) = await EstadoClienteAsync(doc);
        var efecto = operacion switch
        {
            "Delete" => eliminado,
            "Rechazar" or "RechazarBatch" => estado == EstadoDocumento.Rechazado,
            _ => estado == EstadoDocumento.Verificado
        };
        if (!Denegado(respuesta))
            Assert.True(respuesta.StatusCode is HttpStatusCode.OK or HttpStatusCode.Redirect, $"{operacion}: {(int)respuesta.StatusCode}");
        return (Denegado(respuesta), efecto);
    }

    private static Task<HttpResponseMessage> RegenerarAsync(HttpClient client, string token, int id, bool confirmarSobreFirmado) =>
        PostAsync(client, token, "/Documento/Regenerar", ("id", $"{id}"), ("motivo", "Corrección pedida por el cliente"),
            ("confirmarSobreFirmado", confirmarSobreFirmado ? "true" : "false"), ("returnUrl", "/Documento"));

    /// <summary>403, o la redirección a acceso denegado.</summary>
    private static bool Denegado(HttpResponseMessage respuesta) =>
        respuesta.StatusCode == HttpStatusCode.Forbidden
        || respuesta.Headers.Location?.ToString().Contains("AccessDenied", StringComparison.OrdinalIgnoreCase) == true;

    private static async Task<string> HtmlAsync(HttpClient client, string ruta)
    {
        var respuesta = await client.GetAsync(ruta);
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        return WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());
    }

    private static async Task<string> TokenAsync(HttpClient client)
    {
        var html = await client.GetStringAsync("/Identity/Account/Login");
        return WebUtility.HtmlDecode(Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);
    }

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, string token, string ruta, params (string Clave, string Valor)[] campos)
    {
        var datos = campos.ToDictionary(c => c.Clave, c => c.Valor);
        datos["__RequestVerificationToken"] = token;
        return client.PostAsync(ruta, new FormUrlEncodedContent(datos));
    }

    private static Task<HttpResponseMessage> PostJsonAsync(HttpClient client, string token, string ruta, object cuerpo)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, ruta) { Content = JsonContent.Create(cuerpo) };
        request.Headers.Add("RequestVerificationToken", token);
        return client.SendAsync(request);
    }

    private async Task<T> ConContextoAsync<T>(Func<AppDbContext, Task<T>> accion)
    {
        using var scope = factory.Services.CreateScope();
        return await accion(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    private Task<(EstadoDocumento Estado, bool Eliminado)> EstadoClienteAsync(int id) => ConContextoAsync(async ctx =>
    {
        var d = await ctx.Set<DocumentoCliente>().IgnoreQueryFilters().AsNoTracking().SingleAsync(x => x.Id == id);
        return (d.Estado, d.IsDeleted);
    });

    private Task<EstadoDocumentoGenerado> EstadoEmitidoAsync(int id) =>
        ConContextoAsync(ctx => ctx.DocumentosGenerados.AsNoTracking().Where(d => d.Id == id).Select(d => d.Estado).SingleAsync());

    private Task<int> CrearClienteAsync() => ConContextoAsync(async ctx =>
    {
        var cliente = new Cliente
        {
            Nombre = "Permisos", Apellido = "Documentales", TipoDocumento = "DNI", NumeroDocumento = Interlocked.Increment(ref _dni).ToString(),
            Domicilio = "Calle 1", Telefono = "3415551000", NivelRiesgo = NivelRiesgoCredito.AprobadoCondicional, Activo = true
        };
        ctx.Clientes.Add(cliente);
        await ctx.SaveChangesAsync();
        return cliente.Id;
    });

    private Task<int> CrearDocumentoClienteAsync(int clienteId) => ConContextoAsync(async ctx =>
    {
        var archivo = $"def01_{Guid.NewGuid():N}.pdf";
        var documento = new DocumentoCliente
        {
            ClienteId = clienteId, TipoDocumento = TipoDocumentoCliente.DNI, NombreArchivo = archivo, RutaArchivo = $"uploads/documentos-clientes/{archivo}",
            TipoMIME = "application/pdf", TamanoBytes = 1, Estado = EstadoDocumento.Pendiente
        };
        ctx.Add(documento);
        await ctx.SaveChangesAsync();
        return documento.Id;
    });

    private Task<int> CrearCotizacionAsync() => ConContextoAsync(async ctx =>
    {
        var cotizacion = new Cotizacion
        {
            Numero = $"COT-DEF01-{Interlocked.Increment(ref _secuencia)}", Fecha = DateTime.UtcNow, Estado = EstadoCotizacion.Emitida,
            NombreClienteLibre = "Cliente mostrador", Subtotal = 2000m, DescuentoTotal = 0m, TotalBase = 2000m
        };
        ctx.Cotizaciones.Add(cotizacion);
        await ctx.SaveChangesAsync();
        return cotizacion.Id;
    });

    /// <summary>Presupuesto emitido sobre una cotización con una plantilla sin variables: se puede regenerar sin más configuración.</summary>
    private Task<int> CrearDocumentoEmitidoAsync(int cotizacionId, EstadoDocumentoGenerado estado) => ConContextoAsync(async ctx =>
    {
        var n = Interlocked.Increment(ref _secuencia);
        var tipo = new TipoDocumento { Codigo = $"TDEF01{n}", Nombre = $"Presupuesto DEF-01 {n}", Prefijo = $"D{n}" };
        ctx.TiposDocumento.Add(tipo);
        await ctx.SaveChangesAsync();
        var plantilla = new PlantillaDocumento { TipoDocumentoId = tipo.Id, Codigo = $"PDEF01{n}", Nombre = $"Plantilla DEF-01 {n}", VersionActual = 1 };
        ctx.PlantillasDocumento.Add(plantilla);
        await ctx.SaveChangesAsync();
        var version = new PlantillaDocumentoVersion { PlantillaDocumentoId = plantilla.Id, Numero = 1, Contenido = "Presupuesto de prueba" };
        ctx.PlantillasDocumentoVersion.Add(version);
        await ctx.SaveChangesAsync();

        var doc = new DocumentoGenerado
        {
            TipoDocumentoId = tipo.Id, PlantillaDocumentoId = plantilla.Id, PlantillaDocumentoVersionId = version.Id,
            Numero = $"DEF01-{n}", CotizacionId = cotizacionId, EventoOrigen = EventosDocumentales.PresupuestoGenerado,
            ClaveIdempotencia = $"def01|{n}", Estado = estado, FechaGeneracionUtc = DateTime.UtcNow, UsuarioGeneracion = "tester",
            ContenidoRenderizado = "Presupuesto de prueba", DatosSnapshotJson = "{}", ContentHash = "h"
        };
        ctx.DocumentosGenerados.Add(doc);
        await ctx.SaveChangesAsync();
        return doc.Id;
    });

    /// <summary>Usuario con un rol propio armado sobre las acciones sembradas (sin restricciones por nombre de rol).</summary>
    private async Task<HttpClient> ClienteConPermisosAsync(params string[] permisos)
    {
        using var scope = factory.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rol = new IdentityRole($"Def01{Guid.NewGuid():N}");
        Assert.True((await scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>().CreateAsync(rol)).Succeeded);
        var acciones = await ctx.Set<AccionModulo>().Include(a => a.Modulo).ToListAsync();
        foreach (var permiso in permisos)
        {
            var accion = acciones.SingleOrDefault(a => $"{a.Modulo.Clave}.{a.Clave}" == permiso);
            Assert.True(accion != null, $"No existe la acción sembrada {permiso}.");
            ctx.Add(new RolPermiso { RoleId = rol.Id, ModuloId = accion!.ModuloId, AccionId = accion.Id, ClaimValue = permiso });
        }
        await ctx.SaveChangesAsync();
        return await ClienteHttpAsync(rol.Name!);
    }

    private async Task<HttpClient> ClienteHttpAsync(string rol)
    {
        using var scope = factory.Services.CreateScope();
        var um = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var nombre = $"pd_{Guid.NewGuid().ToString("N")[..16]}";
        var usuario = new ApplicationUser { UserName = nombre, Email = $"{nombre}@example.invalid", EmailConfirmed = true, Activo = true };
        Assert.True((await um.CreateAsync(usuario, "Test123!")).Succeeded);
        Assert.True((await um.AddToRoleAsync(usuario, rol)).Succeeded);
        return factory.CreateClientWithUserId(usuario.Id);
    }
}
