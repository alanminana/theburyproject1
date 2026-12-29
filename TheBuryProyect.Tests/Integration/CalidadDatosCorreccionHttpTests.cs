using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.CalidadDatos;
using TheBuryProject.Services.Planillas;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Calidad de datos: descarga en CSV y corrección con planilla por HTTP real (datos sintéticos). La planilla exporta solo lo
/// filtrado; la vista previa no cambia nada; aplicar cambia solo las celdas corregidas de esos registros, una sola vez, con el
/// servicio de cada maestro; una fila alterada, de un registro que cambió o que ya no existe no se aplica; respeta permisos.
/// </summary>
[Collection("HttpIntegration")]
public class CalidadDatosCorreccionHttpTests : IClassFixture<CustomWebApplicationFactory>
{
    private static int _seq;
    private readonly CustomWebApplicationFactory _factory;

    public CalidadDatosCorreccionHttpTests(CustomWebApplicationFactory factory) => _factory = factory;

    // ---- Datos ---------------------------------------------------------------------------------------------------------

    private async Task<Proveedor> ProveedorAsync(string razonSocial, string? direccion = null)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var proveedor = new Proveedor
        {
            Cuit = ValoresProvisionales.CuitProveedor,
            RazonSocial = razonSocial,
            Telefono = "02226 401234",
            Direccion = direccion,
            Activo = true,
        };
        db.Proveedores.Add(proveedor);
        await db.SaveChangesAsync();
        return proveedor;
    }

    private async Task<Cliente> ClienteAsync(string apellido)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var cliente = new Cliente
        {
            TipoDocumento = "DNI",
            NumeroDocumento = (33_000_000 + Interlocked.Increment(ref _seq)).ToString(),
            Apellido = apellido, Nombre = "Ana",
            Domicilio = ValoresProvisionales.DomicilioCliente, Localidad = "Ciudad", CodigoArea = "2226", Telefono = "401234",
            CondicionIva = CondicionIvaCliente.PendienteDeterminar,
            Activo = true,
        };
        db.Clientes.Add(cliente);
        await db.SaveChangesAsync();
        return cliente;
    }

    private async Task<Producto> ProductoSinCostoAsync(string nombre)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var codigo = "CQ" + Interlocked.Increment(ref _seq);
        var categoria = new Categoria { Codigo = codigo, Nombre = "Cat " + codigo, Activo = true };
        var marca = new Marca { Codigo = codigo, Nombre = "Marca " + codigo, Activo = true };
        db.AddRange(categoria, marca);
        await db.SaveChangesAsync();
        var producto = new Producto
        {
            Codigo = codigo, Nombre = nombre, CategoriaId = categoria.Id, MarcaId = marca.Id,
            PrecioCompra = 0m, PrecioVenta = 1000m, PorcentajeIVA = 21m, Activo = true,
        };
        db.Productos.Add(producto);
        await db.SaveChangesAsync();
        return producto;
    }

    private async Task<T> LeerAsync<T>(Func<AppDbContext, Task<T>> consulta)
    {
        using var scope = _factory.Services.CreateScope();
        return await consulta(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    private async Task CambiarAsync(Func<AppDbContext, Task> cambio)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await cambio(db);
        await db.SaveChangesAsync();
    }

    private Task<bool> AbiertaAsync(EntidadMaestra entidad, int id, string regla, string? campo = null) =>
        LeerAsync(db => db.InconsistenciasDatos.AnyAsync(i =>
            i.EntidadTipo == entidad && i.EntidadId == id && i.Regla == regla && (campo == null || i.Campo == campo)
            && i.Estado == EstadoInconsistencia.Abierta));

    /// <summary>CUIT con dígito verificador válido, distinto en cada llamada.</summary>
    private static string CuitValido()
    {
        while (true)
        {
            var baseCuit = "20" + (40_000_000 + Interlocked.Increment(ref _seq) * 7).ToString("D8");
            for (var d = 0; d <= 9; d++)
                if (EvaluadorCalidad.CuitConVerificadorValido(baseCuit + d))
                    return baseCuit + d;
        }
    }

    // ---- CSV -----------------------------------------------------------------------------------------------------------

    private sealed class Planilla
    {
        public required List<string> Encabezado { get; init; }
        public required List<string[]> Filas { get; init; }

        public string[] De(string nombre) => Filas.Single(f => f.Contains(nombre));

        public void Poner(string[] fila, string columna, string valor) => fila[Encabezado.IndexOf(columna)] = valor;

        public string Valor(string[] fila, string columna) => fila[Encabezado.IndexOf(columna)];

        public byte[] Bytes() => CsvErp.ConBom(string.Concat(new[] { Encabezado.ToArray() }.Concat(Filas)
            .Select(f => string.Join(CsvErp.Separador, f.Select(CsvErp.Celda)) + "\r\n")));
    }

    private static Planilla Leer(byte[] bytes)
    {
        var texto = Encoding.UTF8.GetString(bytes);
        var filas = CsvErp.Leer(new StringReader(texto.TrimStart('\uFEFF'))).ToList();
        return new Planilla { Encabezado = filas[0].ToList(), Filas = filas.Skip(1).ToList() };
    }

    private static async Task<HttpResponseMessage> DescargarAsync(HttpClient client, string consulta) =>
        await client.GetAsync($"/CalidadDatos/Exportar?{consulta}");

    private static async Task<string> TokenAsync(HttpClient client, EntidadMaestra entidad)
    {
        var html = await (await client.GetAsync($"/CalidadDatos/Corregir?Entidad={entidad}")).Content.ReadAsStringAsync();
        var match = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"", RegexOptions.CultureInvariant);
        Assert.True(match.Success, "No se encontró el token antiforgery.");
        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }

    private static async Task<HttpResponseMessage> SubirAsync(HttpClient client, EntidadMaestra entidad, byte[] archivo, string? token = null)
    {
        var contenido = new MultipartFormDataContent
        {
            { new StringContent(token ?? await TokenAsync(client, entidad)), "__RequestVerificationToken" },
            { new StringContent(entidad.ToString()), "entidad" },
        };
        var parte = new ByteArrayContent(archivo);
        parte.Headers.ContentType = new MediaTypeHeaderValue("text/csv");
        contenido.Add(parte, "archivo", "planilla.csv");
        return await client.PostAsync("/CalidadDatos/Corregir", contenido);
    }

    private static int LoteDe(HttpResponseMessage subida)
    {
        Assert.Equal(HttpStatusCode.Redirect, subida.StatusCode);
        var match = Regex.Match(subida.Headers.Location!.OriginalString, @"/CalidadDatos/Correccion/(\d+)$");
        Assert.True(match.Success, $"La subida no llevó a la vista previa: {subida.Headers.Location}");
        return int.Parse(match.Groups[1].Value);
    }

    private static async Task<HttpResponseMessage> AplicarAsync(HttpClient client, int lote, EntidadMaestra entidad) =>
        await client.PostAsync($"/CalidadDatos/Aplicar/{lote}", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = await TokenAsync(client, entidad),
        }));

    private static async Task<string> ErrorDeSubidaAsync(HttpClient client, HttpResponseMessage subida)
    {
        Assert.Equal(HttpStatusCode.Redirect, subida.StatusCode);
        Assert.StartsWith("/CalidadDatos/Corregir", subida.Headers.Location!.OriginalString);
        return WebUtility.HtmlDecode(await (await client.GetAsync(subida.Headers.Location.OriginalString)).Content.ReadAsStringAsync());
    }

    // ---- Descargas -----------------------------------------------------------------------------------------------------

    [Fact]
    public async Task Diagnostico_TraeSoloLoFiltrado_ConBomYUnaFilaPorDato()
    {
        await _factory.SeedUserWithCalidadDescargarAsync();
        var elegido = await ClienteAsync("Diagnosticoqa");
        await ClienteAsync("Otroclientediagqa");
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CalidadDescargarUserId);

        var respuesta = await DescargarAsync(client, "Entidad=Cliente&Buscar=Diagnosticoqa");
        var bytes = await respuesta.Content.ReadAsByteArrayAsync();

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal("text/csv", respuesta.Content.Headers.ContentType?.MediaType);
        Assert.True(bytes.AsSpan().StartsWith(Encoding.UTF8.Preamble), "El CSV tiene que llevar BOM (Excel).");
        var planilla = Leer(bytes);
        Assert.Equal("Problema", planilla.Encabezado[5]);
        Assert.All(planilla.Filas, f => Assert.Equal(elegido.Id.ToString(), f[0]));
        Assert.Equal(["CLI-DOM-PROVISIONAL", "CLI-IVA-PENDIENTE"], planilla.Filas.Select(f => f[5]).Order());
    }

    [Fact]
    public async Task Descargas_RespetanPermisos()
    {
        await _factory.SeedUserWithCalidadVerAsync();
        await _factory.SeedUserWithCalidadDescargarAsync();
        using var soloVer = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CalidadVerUserId);
        using var descargar = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CalidadDescargarUserId);

        Assert.Equal(HttpStatusCode.Forbidden, (await DescargarAsync(soloVer, "Entidad=Cliente")).StatusCode);
        // Descargar la planilla para corregir exige poder corregir.
        Assert.Equal(HttpStatusCode.Forbidden, (await DescargarAsync(descargar, "Entidad=Cliente&tipo=correccion")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await descargar.GetAsync("/CalidadDatos/Corregir?Entidad=Cliente")).StatusCode);

        // La lista muestra nombres y documentos: sin ver proveedores no se descargan ni se ofrecen en «Qué revisar».
        Assert.Equal(HttpStatusCode.OK, (await DescargarAsync(descargar, "Entidad=Cliente")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await DescargarAsync(descargar, "Entidad=Proveedor")).StatusCode);
        var pantalla = await (await descargar.GetAsync("/CalidadDatos?Entidad=Proveedor")).Content.ReadAsStringAsync();
        Assert.DoesNotContain("<option value=\"Proveedor\"", pantalla);
        Assert.Contains("<option value=\"Cliente\" selected=\"selected\"", pantalla); // se muestra el maestro que sí puede ver
    }

    // ---- Corrección ----------------------------------------------------------------------------------------------------

    [Fact]
    public async Task CorregirCuits_LaVistaPreviaNoCambiaNada_YAplicarCambiaSoloEsosUnaSolaVez()
    {
        await _factory.SeedUserWithCalidadCorregirAsync();
        var a = await ProveedorAsync("Cuitqa Alfa SRL");
        var b = await ProveedorAsync("Cuitqa Beta SA");
        var c = await ProveedorAsync("Cuitqa Gama SA");
        var (cuitA, cuitB) = (CuitValido(), CuitValido());
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CalidadCorregirUserId);

        var descarga = await DescargarAsync(client, "Entidad=Proveedor&Buscar=Cuitqa&tipo=correccion");
        Assert.Equal(HttpStatusCode.OK, descarga.StatusCode);
        var planilla = Leer(await descarga.Content.ReadAsByteArrayAsync());
        Assert.Equal(CorreccionCsvService.Encabezados(EntidadMaestra.Proveedor), planilla.Encabezado);
        Assert.Equal(3, planilla.Filas.Count);
        Assert.Equal("00-00000000-0", planilla.Valor(planilla.De("Cuitqa Alfa SRL"), "CUIT"));
        planilla.Poner(planilla.De("Cuitqa Alfa SRL"), "CUIT", cuitA);
        planilla.Poner(planilla.De("Cuitqa Beta SA"), "CUIT", $"{cuitB[..2]}-{cuitB[2..10]}-{cuitB[10]}");
        planilla.Poner(planilla.De("Cuitqa Beta SA"), "Razón social", ""); // vacía: no cambia

        var lote = LoteDe(await SubirAsync(client, EntidadMaestra.Proveedor, planilla.Bytes()));

        var previa = WebUtility.HtmlDecode(await (await client.GetAsync($"/CalidadDatos/Correccion/{lote}")).Content.ReadAsStringAsync());
        Assert.Contains("Revisá los cambios antes de aplicarlos", previa);
        Assert.Contains("Aplicar 2 cambios", previa);
        Assert.Contains("Se resuelve", previa);
        Assert.Equal(ValoresProvisionales.CuitProveedor, await LeerAsync(db => db.Proveedores.Where(p => p.Id == a.Id).Select(p => p.Cuit).SingleAsync()));

        var aplicado = await AplicarAsync(client, lote, EntidadMaestra.Proveedor);
        Assert.Equal(HttpStatusCode.Redirect, aplicado.StatusCode);

        var proveedores = await LeerAsync(db => db.Proveedores.AsNoTracking().Where(p => p.RazonSocial.StartsWith("Cuitqa")).ToDictionaryAsync(p => p.Id));
        Assert.Equal(cuitA, proveedores[a.Id].Cuit);
        Assert.Equal(cuitB, proveedores[b.Id].Cuit);
        Assert.Equal(ValoresProvisionales.CuitProveedor, proveedores[c.Id].Cuit);
        Assert.Equal("Cuitqa Beta SA", proveedores[b.Id].RazonSocial);
        Assert.All(proveedores.Values, p => Assert.True(p.Activo));
        Assert.Equal(3, proveedores.Count);
        Assert.False(await AbiertaAsync(EntidadMaestra.Proveedor, a.Id, "PRV-CUIT-PROVISIONAL"));
        Assert.True(await AbiertaAsync(EntidadMaestra.Proveedor, c.Id, "PRV-CUIT-PROVISIONAL"));
        var registrado = await LeerAsync(db => db.ImportacionLotes.Include(l => l.Items).SingleAsync(l => l.Id == lote));
        Assert.Equal(EstadoImportacionLote.Aplicado, registrado.Estado);
        Assert.Equal(2, registrado.Modificados);
        Assert.Equal(2, registrado.Items.Count(i => i.Aplicado));
        Assert.Contains(registrado.Items, i => i.EntidadId == a.Id && i.CambiosJson!.Contains("00-00000000-0")
            && i.CambiosJson.Contains($"{cuitA[..2]}-{cuitA[2..10]}-{cuitA[10]}"));

        // Una sola vez: volver a aplicar no hace nada.
        var otraVez = await AplicarAsync(client, lote, EntidadMaestra.Proveedor);
        var resultado = WebUtility.HtmlDecode(await (await client.GetAsync(otraVez.Headers.Location!.OriginalString)).Content.ReadAsStringAsync());
        Assert.Contains("Esta vista previa ya se aplicó o se descartó.", resultado);
        Assert.Contains("Resultado de la planilla", resultado);
    }

    [Fact]
    public async Task FilasAlteradas_ModificadasDespues_OInexistentes_NoSeAplican()
    {
        await _factory.SeedUserWithCalidadCorregirAsync();
        var alterada = await ProveedorAsync("Controlqa Alterada");
        var cambiada = await ProveedorAsync("Controlqa Cambiada");
        var borrada = await ProveedorAsync("Controlqa Borrada");
        var buena = await ProveedorAsync("Controlqa Buena");
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CalidadCorregirUserId);
        var planilla = Leer(await (await DescargarAsync(client, "Entidad=Proveedor&Buscar=Controlqa&tipo=correccion")).Content.ReadAsByteArrayAsync());
        foreach (var fila in planilla.Filas)
            planilla.Poner(fila, "Dirección", "Calle Nueva 100");
        var control = planilla.De("Controlqa Alterada");
        var firma = planilla.Valor(control, CorreccionCsvService.EncabezadoControl);
        planilla.Poner(control, CorreccionCsvService.EncabezadoControl, firma[..^4] + (firma.EndsWith("AAAA") ? "BBBB" : "AAAA"));
        await CambiarAsync(async db => (await db.Proveedores.SingleAsync(p => p.Id == cambiada.Id)).Telefono = "02226 409999");
        await CambiarAsync(async db => (await db.Proveedores.SingleAsync(p => p.Id == borrada.Id)).IsDeleted = true);

        var lote = LoteDe(await SubirAsync(client, EntidadMaestra.Proveedor, planilla.Bytes()));
        var aplicado = await AplicarAsync(client, lote, EntidadMaestra.Proveedor);

        // Lo que no se iba a aplicar ya estaba en la vista previa: el resultado es un éxito.
        var resultado = WebUtility.HtmlDecode(await (await client.GetAsync(aplicado.Headers.Location!.OriginalString)).Content.ReadAsStringAsync());
        Assert.Contains("Se corrigió 1 proveedor.", resultado);
        Assert.Contains("Cambió después de descargar", resultado);
        Assert.Contains("Ya no existe", resultado);
        var items = await LeerAsync(db => db.ImportacionLoteItems.Where(i => i.ImportacionLoteId == lote).ToListAsync());
        var conFirmaAlterada = items.Single(i => i.EntidadId == null);
        Assert.Equal(AccionImportacionItem.Error, conFirmaAlterada.Accion);
        Assert.Contains("Controlqa Alterada", conFirmaAlterada.CambiosJson); // el nombre de la planilla, para ubicar la fila
        Assert.Equal(AccionImportacionItem.ConflictoVersion, items.Single(i => i.EntidadId == cambiada.Id).Accion);
        Assert.Equal(AccionImportacionItem.NoEncontrado, items.Single(i => i.EntidadId == borrada.Id).Accion);
        Assert.True(items.Single(i => i.EntidadId == buena.Id).Aplicado);
        var direcciones = await LeerAsync(db => db.Proveedores.IgnoreQueryFilters().AsNoTracking()
            .Where(p => p.RazonSocial.StartsWith("Controlqa")).ToDictionaryAsync(p => p.Id, p => p.Direccion));
        Assert.Equal("Calle Nueva 100", direcciones[buena.Id]);
        Assert.Null(direcciones[alterada.Id]);
        Assert.Null(direcciones[cambiada.Id]);
        Assert.Null(direcciones[borrada.Id]);
    }

    [Fact]
    public async Task UnCambioEntreLaVistaPreviaYAplicar_NoSePisa()
    {
        await _factory.SeedUserWithCalidadCorregirAsync();
        var editado = await ProveedorAsync("Carreraqa Editado");
        var otro = await ProveedorAsync("Carreraqa Otro");
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CalidadCorregirUserId);
        var planilla = Leer(await (await DescargarAsync(client, "Entidad=Proveedor&Buscar=Carreraqa&tipo=correccion")).Content.ReadAsByteArrayAsync());
        foreach (var fila in planilla.Filas)
            planilla.Poner(fila, "Dirección", "Calle de la Planilla 1");
        var lote = LoteDe(await SubirAsync(client, EntidadMaestra.Proveedor, planilla.Bytes()));

        // Alguien lo edita en pantalla después de ver la vista previa y antes de aplicar.
        await CambiarAsync(async db => (await db.Proveedores.SingleAsync(p => p.Id == editado.Id)).Direccion = "Calle de la Pantalla 2");
        var aplicado = await AplicarAsync(client, lote, EntidadMaestra.Proveedor);

        var resultado = WebUtility.HtmlDecode(await (await client.GetAsync(aplicado.Headers.Location!.OriginalString)).Content.ReadAsStringAsync());
        Assert.Contains("Se corrigió 1 proveedor. 1 no se pudo corregir", resultado);
        var direcciones = await LeerAsync(db => db.Proveedores.AsNoTracking()
            .Where(p => p.RazonSocial.StartsWith("Carreraqa")).ToDictionaryAsync(p => p.Id, p => p.Direccion));
        Assert.Equal("Calle de la Pantalla 2", direcciones[editado.Id]);
        Assert.Equal("Calle de la Planilla 1", direcciones[otro.Id]);
        var item = await LeerAsync(db => db.ImportacionLoteItems.SingleAsync(i => i.ImportacionLoteId == lote && i.EntidadId == editado.Id));
        Assert.Equal(AccionImportacionItem.ConflictoVersion, item.Accion);
        Assert.False(item.Aplicado);
    }

    [Fact]
    public async Task UnCambioFueraDeLasColumnasEditables_NoInvalidaLaFila()
    {
        await _factory.SeedUserWithCalidadCorregirAsync();
        var proveedor = await ProveedorAsync("Huellaqa SA");
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CalidadCorregirUserId);
        var planilla = Leer(await (await DescargarAsync(client, "Entidad=Proveedor&Buscar=Huellaqa&tipo=correccion")).Content.ReadAsByteArrayAsync());
        planilla.Poner(planilla.Filas.Single(), "Dirección", "Calle Huella 5");

        // Cambia la versión del registro, pero no lo que la planilla muestra (como un movimiento de stock en un producto).
        await CambiarAsync(async db => (await db.Proveedores.SingleAsync(p => p.Id == proveedor.Id)).NombreFantasia = "Fantasía nueva");
        var lote = LoteDe(await SubirAsync(client, EntidadMaestra.Proveedor, planilla.Bytes()));
        await AplicarAsync(client, lote, EntidadMaestra.Proveedor);

        var guardado = await LeerAsync(db => db.Proveedores.AsNoTracking().SingleAsync(p => p.Id == proveedor.Id));
        Assert.Equal("Calle Huella 5", guardado.Direccion);
        Assert.Equal("Fantasía nueva", guardado.NombreFantasia);
    }

    [Fact]
    public async Task UnaPlanillaGuardadaComoAnsi_SeLeeComoWindows1252()
    {
        await _factory.SeedUserWithCalidadCorregirAsync();
        var proveedor = await ProveedorAsync("Ansiqa Güemes");
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CalidadCorregirUserId);
        var planilla = Leer(await (await DescargarAsync(client, "Entidad=Proveedor&Buscar=Ansiqa&tipo=correccion")).Content.ReadAsByteArrayAsync());
        planilla.Poner(planilla.Filas.Single(), "Dirección", "Ñandú – Local 2");
        // Excel en español guarda «CSV (delimitado por comas)» en Windows-1252, sin BOM; la raya «–» no existe en Latin-1.
        var texto = Encoding.UTF8.GetString(planilla.Bytes()).TrimStart('\uFEFF');
        var ansi = CodePagesEncodingProvider.Instance.GetEncoding(1252)!.GetBytes(texto);

        var lote = LoteDe(await SubirAsync(client, EntidadMaestra.Proveedor, ansi));
        var item = await LeerAsync(db => db.ImportacionLoteItems.SingleAsync(i => i.ImportacionLoteId == lote));
        Assert.Equal(AccionImportacionItem.Modificar, item.Accion);
        Assert.DoesNotContain("Razón social", item.CambiosJson); // el nombre con acento, sin tocar, no es un cambio
        await AplicarAsync(client, lote, EntidadMaestra.Proveedor);

        Assert.Equal("Ñandú – Local 2", await LeerAsync(db => db.Proveedores.Where(p => p.Id == proveedor.Id).Select(p => p.Direccion).SingleAsync()));
    }

    [Fact]
    public async Task UnaCeldaDemasiadoLarga_DejaLaFilaConError()
    {
        await _factory.SeedUserWithCalidadCorregirAsync();
        var proveedor = await ProveedorAsync("Largaqa SA");
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CalidadCorregirUserId);
        var planilla = Leer(await (await DescargarAsync(client, "Entidad=Proveedor&Buscar=Largaqa&tipo=correccion")).Content.ReadAsByteArrayAsync());
        planilla.Poner(planilla.Filas.Single(), "Dirección", new string('x', 2001));

        var lote = LoteDe(await SubirAsync(client, EntidadMaestra.Proveedor, planilla.Bytes()));

        var item = await LeerAsync(db => db.ImportacionLoteItems.SingleAsync(i => i.ImportacionLoteId == lote));
        Assert.Equal(AccionImportacionItem.Error, item.Accion);
        Assert.Contains("caracteres", item.Mensaje);
        Assert.Null(await LeerAsync(db => db.Proveedores.Where(p => p.Id == proveedor.Id).Select(p => p.Direccion).SingleAsync()));
    }

    [Fact]
    public async Task Clientes_AreaPendiente_SeFiltra_SeBaja_SeCorrige_YQuedaResuelta()
    {
        await _factory.SeedUserWithCalidadCorregirAsync();
        var pendiente = await ClienteAsync("Areaqa Pendiente");
        var otro = await ClienteAsync("Areaqa Otro");
        await CambiarAsync(async db =>
        {
            var c = await db.Clientes.SingleAsync(x => x.Id == pendiente.Id);
            c.CodigoArea = "000";
            c.TelefonoAlternativo = "555-123";
        });
        Assert.True(await AbiertaAsync(EntidadMaestra.Cliente, pendiente.Id, "CLI-TEL-AREA-PROVISIONAL"));
        Assert.True(await AbiertaAsync(EntidadMaestra.Cliente, pendiente.Id, "CLI-TEL-SEPARADORES"));
        Assert.True(await AbiertaAsync(EntidadMaestra.Cliente, pendiente.Id, "CLI-TEL-AREA-FALTANTE"));
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CalidadCorregirUserId);

        // Solo los de esa regla.
        var planilla = Leer(await (await DescargarAsync(client,
            "Entidad=Cliente&Buscar=Areaqa&Regla=CLI-TEL-AREA-PROVISIONAL&tipo=correccion")).Content.ReadAsByteArrayAsync());
        var fila = Assert.Single(planilla.Filas);
        Assert.Contains("Areaqa Pendiente, Ana", fila);
        Assert.Contains("Código de área", planilla.Encabezado);
        planilla.Poner(fila, "Código de área", "2271");
        planilla.Poner(fila, "Código de área alternativo", "0221");
        planilla.Poner(fila, "Teléfono alternativo", "555123");

        var lote = LoteDe(await SubirAsync(client, EntidadMaestra.Cliente, planilla.Bytes()));
        await AplicarAsync(client, lote, EntidadMaestra.Cliente);

        var despues = await LeerAsync(db => db.Clientes.AsNoTracking().SingleAsync(x => x.Id == pendiente.Id));
        Assert.Equal("2271", despues.CodigoArea);
        Assert.Equal("401234", despues.Telefono);
        Assert.Equal("0221", despues.CodigoAreaAlternativo);
        Assert.Equal("555123", despues.TelefonoAlternativo);
        Assert.False(await AbiertaAsync(EntidadMaestra.Cliente, pendiente.Id, "CLI-TEL-AREA-PROVISIONAL"));
        Assert.False(await AbiertaAsync(EntidadMaestra.Cliente, pendiente.Id, "CLI-TEL-SEPARADORES"));
        Assert.False(await AbiertaAsync(EntidadMaestra.Cliente, pendiente.Id, "CLI-TEL-AREA-FALTANTE"));
        Assert.Equal("2226", (await LeerAsync(db => db.Clientes.AsNoTracking().SingleAsync(x => x.Id == otro.Id))).CodigoArea);
    }

    [Fact]
    public async Task Clientes_LosDosTelefonosPendientes_CorregirElPrincipal_DiceCualSeResuelveYCualSigue()
    {
        await _factory.SeedUserWithCalidadCorregirAsync();
        var cliente = await ClienteAsync("Dosqa Telefonos");
        await CambiarAsync(async db =>
        {
            var c = await db.Clientes.SingleAsync(x => x.Id == cliente.Id);
            c.CodigoArea = "000";
            c.CodigoAreaAlternativo = "000";
            c.TelefonoAlternativo = "405679";
        });
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CalidadCorregirUserId);
        var planilla = Leer(await (await DescargarAsync(client,
            "Entidad=Cliente&Buscar=Dosqa&Regla=CLI-TEL-AREA-PROVISIONAL&tipo=correccion")).Content.ReadAsByteArrayAsync());
        var fila = Assert.Single(planilla.Filas);
        planilla.Poner(fila, "Código de área", "2271");

        // La misma regla está en los dos teléfonos: la vista previa dice que se resuelve la del principal, no «sigue igual».
        var lote = LoteDe(await SubirAsync(client, EntidadMaestra.Cliente, planilla.Bytes()));
        var previa = WebUtility.HtmlDecode(await (await client.GetAsync($"/CalidadDatos/Correccion/{lote}")).Content.ReadAsStringAsync());
        Assert.Contains("no sirve para comunicarse. En el teléfono principal.", previa);
        Assert.DoesNotContain("En el teléfono alternativo.", previa);
        Assert.DoesNotContain("Lo pendiente sigue igual", previa);

        // Aplicada, la lista dice en cuál de los dos sigue pendiente.
        await AplicarAsync(client, lote, EntidadMaestra.Cliente);
        Assert.False(await AbiertaAsync(EntidadMaestra.Cliente, cliente.Id, "CLI-TEL-AREA-PROVISIONAL", "CodigoArea"));
        Assert.True(await AbiertaAsync(EntidadMaestra.Cliente, cliente.Id, "CLI-TEL-AREA-PROVISIONAL", "CodigoAreaAlternativo"));
        var lista = WebUtility.HtmlDecode(await (await client.GetAsync("/CalidadDatos?Entidad=Cliente&Buscar=Dosqa")).Content.ReadAsStringAsync());
        Assert.Contains("En el teléfono alternativo.", lista);
        Assert.DoesNotContain("En el teléfono principal.", lista);
    }

    [Fact]
    public async Task Clientes_CorrigeDomicilioEIva_SinTocarEstadoNiCredito_YRechazaElValorProvisional()
    {
        await _factory.SeedUserWithCalidadCorregirAsync();
        var bien = await ClienteAsync("Domicilioqa Bien");
        var mal = await ClienteAsync("Domicilioqa Mal");
        var antes = await LeerAsync(db => db.Clientes.AsNoTracking().SingleAsync(x => x.Id == bien.Id));
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CalidadCorregirUserId);
        var planilla = Leer(await (await DescargarAsync(client, "Entidad=Cliente&Buscar=Domicilioqa&tipo=correccion")).Content.ReadAsByteArrayAsync());
        var filaBien = planilla.Filas.Single(f => f.Contains("Domicilioqa Bien, Ana"));
        planilla.Poner(filaBien, "Domicilio", "Belgrano 742");
        planilla.Poner(filaBien, "Condición frente al IVA", "Responsable Inscripto");
        var filaMal = planilla.Filas.Single(f => f.Contains("Domicilioqa Mal, Ana"));
        planilla.Poner(filaMal, "Domicilio", "sin domicilio ");
        planilla.Poner(filaMal, "Teléfono", "000 401234");
        planilla.Poner(filaMal, "Código de área", "000");

        var lote = LoteDe(await SubirAsync(client, EntidadMaestra.Cliente, planilla.Bytes()));
        var previa = WebUtility.HtmlDecode(await (await client.GetAsync($"/CalidadDatos/Correccion/{lote}")).Content.ReadAsStringAsync());
        Assert.Contains("«SIN DOMICILIO» es provisional", previa);
        // El 000 va en su columna y no reemplaza un área real.
        Assert.Contains("El 000 provisional va en la columna del código de área, no en el teléfono.", previa);
        Assert.Contains("Ya tiene el código de área 2226: el 000 provisional no lo reemplaza.", previa);
        await AplicarAsync(client, lote, EntidadMaestra.Cliente);

        var despues = await LeerAsync(db => db.Clientes.AsNoTracking().SingleAsync(x => x.Id == bien.Id));
        Assert.Equal("Belgrano 742", despues.Domicilio);
        Assert.Equal(CondicionIvaCliente.ResponsableInscripto, despues.CondicionIva);
        Assert.Equal(antes.Activo, despues.Activo);
        Assert.Equal(antes.NivelRiesgo, despues.NivelRiesgo);
        Assert.Equal(antes.PuntajeRiesgo, despues.PuntajeRiesgo);
        Assert.Equal(antes.MontoMaximoPersonalizado, despues.MontoMaximoPersonalizado);
        Assert.Equal(antes.Telefono, despues.Telefono);
        Assert.False(await AbiertaAsync(EntidadMaestra.Cliente, bien.Id, "CLI-DOM-PROVISIONAL"));
        Assert.False(await AbiertaAsync(EntidadMaestra.Cliente, bien.Id, "CLI-IVA-PENDIENTE"));
        var sinCambiar = await LeerAsync(db => db.Clientes.AsNoTracking().SingleAsync(x => x.Id == mal.Id));
        Assert.Equal(ValoresProvisionales.DomicilioCliente, sinCambiar.Domicilio);
        Assert.True(await AbiertaAsync(EntidadMaestra.Cliente, mal.Id, "CLI-DOM-PROVISIONAL"));
    }

    [Fact]
    public async Task UnaCeldaConFormula_SeExportaNeutralizada_YSinTocarlaNoEsUnCambio()
    {
        await _factory.SeedUserWithCalidadCorregirAsync();
        await ProveedorAsync("Formulaqa SA", direccion: "=HIPERVINCULO(\"x\")");
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CalidadCorregirUserId);

        var bytes = await (await DescargarAsync(client, "Entidad=Proveedor&Buscar=Formulaqa&tipo=correccion")).Content.ReadAsByteArrayAsync();
        var planilla = Leer(bytes);
        Assert.Equal("'=HIPERVINCULO(\"x\")", planilla.Valor(planilla.Filas.Single(), "Dirección"));

        var lote = LoteDe(await SubirAsync(client, EntidadMaestra.Proveedor, bytes));
        var item = await LeerAsync(db => db.ImportacionLoteItems.SingleAsync(i => i.ImportacionLoteId == lote));
        Assert.Equal(AccionImportacionItem.SinCambios, item.Accion);
    }

    [Fact]
    public async Task Productos_LaCorreccionYaNoTraeCostoNiPrecio()
    {
        // Q-11.3 (T5): el costo y el precio salen de esta planilla; se cambian con la planilla de precios (Productos › Importar / Exportar › Importar precios).
        await _factory.SeedUserWithCalidadCorregirAsync();
        var producto = await ProductoSinCostoAsync("Costoqa heladera");
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CalidadCorregirUserId);
        var planilla = Leer(await (await DescargarAsync(client, "Entidad=Producto&Buscar=Costoqa&tipo=correccion")).Content.ReadAsByteArrayAsync());

        Assert.DoesNotContain("Compra con IVA", planilla.Encabezado);
        Assert.DoesNotContain("Precio de venta", planilla.Encabezado);
        // Lo que falta se sigue informando: el producto sin costo está en la planilla, pero el costo se carga en otra.
        Assert.Contains("costo", planilla.Valor(planilla.Filas.Single(), PerfilPlanilla.EncabezadoProblemas), StringComparison.OrdinalIgnoreCase);

        var lote = LoteDe(await SubirAsync(client, EntidadMaestra.Producto, planilla.Bytes()));
        var item = await LeerAsync(db => db.ImportacionLoteItems.SingleAsync(i => i.ImportacionLoteId == lote));
        Assert.Equal(AccionImportacionItem.SinCambios, item.Accion);
        Assert.Equal(0m, await LeerAsync(db => db.Productos.Where(p => p.Id == producto.Id).Select(p => p.PrecioCompra).SingleAsync()));
    }

    [Fact]
    public async Task ArchivosQueNoSonLaPlanilla_SeRechazanSinGuardarNada()
    {
        await _factory.SeedUserWithCalidadCorregirAsync();
        await ProveedorAsync("Malformadoqa SA");
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CalidadCorregirUserId);
        var lotesAntes = await LeerAsync(db => db.ImportacionLotes.CountAsync());
        var buena = Leer(await (await DescargarAsync(client, "Entidad=Proveedor&Buscar=Malformadoqa&tipo=correccion")).Content.ReadAsByteArrayAsync());

        var otraColumna = new Planilla { Encabezado = buena.Encabezado.Append("Notas").ToList(), Filas = buena.Filas };
        Assert.Contains("Las columnas no coinciden", await ErrorDeSubidaAsync(client, await SubirAsync(client, EntidadMaestra.Proveedor, otraColumna.Bytes())));
        Assert.Contains("comillas sin cerrar", await ErrorDeSubidaAsync(client,
            await SubirAsync(client, EntidadMaestra.Proveedor, Encoding.UTF8.GetBytes("Id;\"Proveedor\n1;x"))));
        Assert.Contains("es de proveedores", await ErrorDeSubidaAsync(client, await SubirAsync(client, EntidadMaestra.Cliente, buena.Bytes())));
        var demasiadas = new Planilla { Encabezado = buena.Encabezado, Filas = Enumerable.Repeat(buena.Filas[0], CorreccionCsvService.MaximoFilas + 1).ToList() };
        Assert.Contains("el máximo es", await ErrorDeSubidaAsync(client, await SubirAsync(client, EntidadMaestra.Proveedor, demasiadas.Bytes())));
        Assert.Contains("pasa de 2 MB", await ErrorDeSubidaAsync(client,
            await SubirAsync(client, EntidadMaestra.Proveedor, new byte[CorreccionCsvService.MaximoBytes + 1])));

        Assert.Equal(lotesAntes, await LeerAsync(db => db.ImportacionLotes.CountAsync()));
    }

    [Fact]
    public async Task Descartar_NoCambiaNada_YDespuesNoSePuedeAplicar()
    {
        await _factory.SeedUserWithCalidadCorregirAsync();
        var proveedor = await ProveedorAsync("Descartarqa SA");
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CalidadCorregirUserId);
        var planilla = Leer(await (await DescargarAsync(client, "Entidad=Proveedor&Buscar=Descartarqa&tipo=correccion")).Content.ReadAsByteArrayAsync());
        planilla.Poner(planilla.Filas.Single(), "Dirección", "Calle Descartada 1");
        var lote = LoteDe(await SubirAsync(client, EntidadMaestra.Proveedor, planilla.Bytes()));

        var descartar = await client.PostAsync($"/CalidadDatos/Descartar/{lote}", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = await TokenAsync(client, EntidadMaestra.Proveedor),
        }));
        Assert.Equal(HttpStatusCode.Redirect, descartar.StatusCode);
        await AplicarAsync(client, lote, EntidadMaestra.Proveedor);

        Assert.Equal(EstadoImportacionLote.Descartado, await LeerAsync(db => db.ImportacionLotes.Where(l => l.Id == lote).Select(l => l.Estado).SingleAsync()));
        var pagina = WebUtility.HtmlDecode(await (await client.GetAsync($"/CalidadDatos/Correccion/{lote}")).Content.ReadAsStringAsync());
        Assert.Contains("Planilla descartada: no se cambió ningún dato", pagina);
        Assert.Contains("Qué iba a cambiar", pagina);
        Assert.DoesNotContain("corregidos", pagina);
        Assert.DoesNotContain("Qué se cambió", pagina);
        Assert.DoesNotContain("action=\"/CalidadDatos/Aplicar/", pagina);
        Assert.Null(await LeerAsync(db => db.Proveedores.Where(p => p.Id == proveedor.Id).Select(p => p.Direccion).SingleAsync()));
    }

    [Fact]
    public async Task LaVistaPreviaDeOtroUsuario_NoSeVeNiSeAplica()
    {
        await _factory.SeedUserWithCalidadCorregirAsync();
        var proveedor = await ProveedorAsync("Ajenoqa SA");
        var lote = new ImportacionLote
        {
            Tipo = TipoImportacionLote.Correccion, Estado = EstadoImportacionLote.Simulado, Entidad = EntidadMaestra.Proveedor,
            ArchivoNombre = "ajena.csv", Usuario = "otro-usuario", Inicio = DateTime.UtcNow, Modificados = 1,
            Items =
            [
                new ImportacionLoteItem
                {
                    Fila = 2, EntidadTipo = EntidadMaestra.Proveedor, EntidadId = proveedor.Id, Accion = AccionImportacionItem.Modificar,
                    CambiosJson = "{\"Nombre\":\"Ajenoqa SA\",\"Cambios\":[{\"Clave\":\"Direccion\",\"Encabezado\":\"Dirección\",\"Antes\":\"\",\"Despues\":\"Calle Ajena 1\"}],\"Resuelve\":[],\"Aparece\":[]}",
                },
            ],
        };
        await CambiarAsync(db => { db.ImportacionLotes.Add(lote); return Task.CompletedTask; });
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CalidadCorregirUserId);

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/CalidadDatos/Correccion/{lote.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await AplicarAsync(client, lote.Id, EntidadMaestra.Proveedor)).StatusCode);
        Assert.DoesNotContain("ajena.csv", await (await client.GetAsync("/CalidadDatos/Corregir?Entidad=Proveedor")).Content.ReadAsStringAsync());
        Assert.Equal(EstadoImportacionLote.Simulado, await LeerAsync(db => db.ImportacionLotes.Where(l => l.Id == lote.Id).Select(l => l.Estado).SingleAsync()));
        Assert.Null(await LeerAsync(db => db.Proveedores.Where(p => p.Id == proveedor.Id).Select(p => p.Direccion).SingleAsync()));
    }

    [Fact]
    public async Task Subir_SinAntiforgery_OSinPermisoDeCorregir_SeRechaza()
    {
        await _factory.SeedUserWithCalidadCorregirAsync();
        await _factory.SeedUserWithCalidadDescargarAsync();
        using var corregir = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CalidadCorregirUserId);
        using var descargar = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CalidadDescargarUserId);
        var archivo = Encoding.UTF8.GetBytes("Id\r\n");

        Assert.Equal(HttpStatusCode.BadRequest, (await SubirAsync(corregir, EntidadMaestra.Cliente, archivo, token: "invalido")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await SubirAsync(descargar, EntidadMaestra.Cliente, archivo, token: await TokenAsync(corregir, EntidadMaestra.Cliente))).StatusCode);
    }
}
