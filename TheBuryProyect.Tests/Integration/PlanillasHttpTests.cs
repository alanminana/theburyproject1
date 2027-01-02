using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.CalidadDatos;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Planillas;
using TheBuryProject.Tests.Helpers;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Planillas por HTTP real (datos sintéticos), desde «Importar / Exportar» de cada listado: «Exportar» lleva el filtro del listado (la
/// lista para consultar, que trae lo mismo que el listado y queda auditada sin datos personales, o la planilla que se vuelve a subir);
/// «Importar planilla» (Q-43) con lo filtrado va y vuelve en Excel y en CSV, la vista previa no cambia nada y cuenta aparte lo que pasa
/// a Inactivo, aplicar cambia una sola vez y todo junto o nada, un registro que cambió después de descargar frena la planilla y
/// descartar no cambia nada. Cada acción respeta el permiso del maestro (ver, exportar, «importar», su «Crear» y su edición) y el costo
/// solo se baja con el permiso que lo muestra en el catálogo. Las direcciones de las pantallas de antes llevan al listado. Las altas, el
/// deshacer y las planillas de antes: PlanillasHttpTests.Altas.cs y PlanillasHttpTests.Subir.cs.
/// </summary>
[Collection("HttpIntegration")]
public partial class PlanillasHttpTests : IClassFixture<CustomWebApplicationFactory>
{
    private static int _seq;
    private readonly CustomWebApplicationFactory _factory;

    public PlanillasHttpTests(CustomWebApplicationFactory factory) => _factory = factory;

    // ---- Datos ---------------------------------------------------------------------------------------------------------

    private async Task<Cliente> ClienteAsync(string apellido, bool activo = true)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var cliente = new Cliente
        {
            TipoDocumento = "DNI",
            NumeroDocumento = (34_000_000 + Interlocked.Increment(ref _seq)).ToString(),
            Apellido = apellido, Nombre = "Ana",
            Domicilio = "Calle 1 100", Localidad = "Ciudad", Telefono = "02226 401234",
            CondicionIva = CondicionIvaCliente.ConsumidorFinal,
            Activo = activo,
        };
        db.Clientes.Add(cliente);
        await db.SaveChangesAsync();
        return cliente;
    }

    private async Task<Proveedor> ProveedorAsync(string razonSocial)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var proveedor = new Proveedor
        {
            Cuit = ValoresProvisionales.CuitProveedor, RazonSocial = razonSocial, Telefono = "02226 401234", Activo = true,
        };
        db.Proveedores.Add(proveedor);
        await db.SaveChangesAsync();
        return proveedor;
    }

    private async Task<Producto> ProductoAsync(string nombre, bool activo = true)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var codigo = "PL" + Interlocked.Increment(ref _seq);
        var categoria = new Categoria { Codigo = codigo, Nombre = "Cat " + codigo, Activo = true };
        var marca = new Marca { Codigo = codigo, Nombre = "Marca " + codigo, Activo = true };
        db.AddRange(categoria, marca);
        await db.SaveChangesAsync();
        var producto = new Producto
        {
            Codigo = codigo, Nombre = nombre, CategoriaId = categoria.Id, MarcaId = marca.Id,
            PrecioCompra = 500m, PrecioVenta = 1000m, PorcentajeIVA = 21m, Activo = activo,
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

    // ---- Planillas -----------------------------------------------------------------------------------------------------

    /// <summary>Una planilla leída como grilla de texto, igual si vino en Excel o en CSV.</summary>
    private sealed class Grilla
    {
        public required List<string> Encabezado { get; init; }
        public required List<string[]> Filas { get; init; }

        public string[] De(string texto) => Filas.Single(f => f.Contains(texto));

        public string Valor(string[] fila, string columna) => fila[Encabezado.IndexOf(columna)];

        public void Poner(string[] fila, string columna, string valor) => fila[Encabezado.IndexOf(columna)] = valor;

        public byte[] Csv() => CsvErp.ConBom(string.Concat(new[] { Encabezado.ToArray() }.Concat(Filas)
            .Select(f => string.Join(CsvErp.Separador, f.Select(CsvErp.Celda)) + "\r\n")));
    }

    private static Grilla LeerCsv(byte[] bytes)
    {
        var filas = CsvErp.Leer(new StringReader(Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF'))).ToList();
        return new Grilla { Encabezado = filas[0].ToList(), Filas = filas.Skip(1).Select(f => f.Select(CsvErp.QuitarNeutralizacion).ToArray()).ToList() };
    }

    /// <summary>Cambia en la hoja «Datos» del libro la celda de la fila cuyo valor en <paramref name="buscar"/> es <paramref name="clave"/>.</summary>
    private static void PonerEnExcel(XLWorkbook libro, string buscar, string clave, string columna, string valor)
    {
        var hoja = libro.Worksheet(LectorPlanilla.HojaDatos);
        var encabezado = hoja.Row(1).CellsUsed().ToDictionary(c => c.GetString(), c => c.Address.ColumnNumber);
        var fila = hoja.RowsUsed().Skip(1).Single(r => r.Cell(encabezado[buscar]).GetString() == clave);
        fila.Cell(encabezado[columna]).Value = valor;
    }

    private static async Task<string> TokenAsync(HttpClient client, string pagina)
    {
        var html = await (await client.GetAsync(pagina)).Content.ReadAsStringAsync();
        var match = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"", RegexOptions.CultureInvariant);
        if (!match.Success) // sin formularios en la página: el del layout, para fetch
            match = Regex.Match(html, "<meta name=\"csrf-token\" content=\"([^\"]+)\"", RegexOptions.CultureInvariant);
        Assert.True(match.Success, $"No se encontró el token antiforgery en {pagina}.");
        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }

    /// <summary>El listado del maestro: ahí están «Importar / Exportar» y sus ventanas, y ahí vuelve lo que se rechaza.</summary>
    private static string Listado(EntidadMaestra entidad) => entidad switch
    {
        EntidadMaestra.Cliente => "/Cliente",
        EntidadMaestra.Proveedor => "/Proveedor",
        EntidadMaestra.Categoria => "/Catalogo?tab=categorias",
        EntidadMaestra.Marca => "/Catalogo?tab=marcas",
        _ => "/Catalogo",
    };

    /// <summary>El HTML del menú «Importar / Exportar» del maestro en la página de su listado; null si el menú no está.</summary>
    private static string? Menu(string pagina, EntidadMaestra entidad)
    {
        var menu = Regex.Match(pagina, $"<div id=\"planillas-menu-{entidad.ToString().ToLowerInvariant()}\"[^>]*>(.*?)</div>", RegexOptions.Singleline);
        return menu.Success ? menu.Groups[1].Value : null;
    }

    /// <summary>Adónde lleva «Exportar a Excel» del menú del maestro: la acción y sus parámetros; null si no se ofrece.</summary>
    private static (string Accion, Dictionary<string, string> Parametros)? Exportar(string pagina, EntidadMaestra entidad)
    {
        var enlace = Regex.Match(Menu(pagina, entidad) ?? string.Empty, "<a class=\"erp-menu__item\" href=\"([^\"]*)\"");
        if (!enlace.Success)
            return null;
        var url = enlace.Groups[1].Value;
        var signo = url.IndexOf('?');
        return (url[..signo], Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(url[signo..])
            .ToDictionary(p => p.Key, p => p.Value.ToString()));
    }

    /// <summary>El HTML de una ventana (dialog) del listado, por su id; null si no está.</summary>
    private static string? Ventana(string pagina, string id)
    {
        var ventana = Regex.Match(pagina, $"<dialog id=\"{id}\"(.*?)</dialog>", RegexOptions.Singleline);
        return ventana.Success ? ventana.Value : null;
    }

    /// <summary>La ventana se abre sola al cargar el listado (data-dialogo-al-cargar).</summary>
    private static bool SeAbreAlCargar(string ventana) =>
        Regex.IsMatch(ventana[..(ventana.IndexOf('>') + 1)], "data-dialogo-al-cargar(=\"\")?[ >]");

    private static async Task<HttpResponseMessage> SubirAsync(
        HttpClient client, EntidadMaestra entidad, byte[] archivo, string nombre, string? token = null)
    {
        var contenido = new MultipartFormDataContent
        {
            { new StringContent(token ?? await TokenAsync(client, Listado(entidad))), "__RequestVerificationToken" },
            { new StringContent(entidad.ToString()), "entidad" },
        };
        var parte = new ByteArrayContent(archivo);
        parte.Headers.ContentType = new MediaTypeHeaderValue(nombre.EndsWith(".xlsx") ? EscritorPlanilla.TipoExcel : "text/csv");
        contenido.Add(parte, "archivo", nombre);
        return await client.PostAsync("/Planillas/Subir", contenido);
    }

    private static int LoteDe(HttpResponseMessage subida)
    {
        Assert.Equal(HttpStatusCode.Redirect, subida.StatusCode);
        var match = Regex.Match(subida.Headers.Location!.OriginalString, @"/Planillas/Lote/(\d+)$");
        Assert.True(match.Success, $"La subida no llevó a la vista previa: {subida.Headers.Location}");
        return int.Parse(match.Groups[1].Value);
    }

    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string accion, int lote, EntidadMaestra entidad) =>
        await client.PostAsync($"/Planillas/{accion}/{lote}", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = await TokenAsync(client, Listado(entidad)),
        }));

    private static async Task<string> PaginaAsync(HttpClient client, string url) =>
        WebUtility.HtmlDecode(await (await client.GetAsync(url)).Content.ReadAsStringAsync());

    // ---- Permisos ------------------------------------------------------------------------------------------------------

    [Fact]
    public async Task SinExportarNiImportar_NoEntra_NoDescarga_NiSube()
    {
        await _factory.SeedUserWithPlanillasSinImportarAsync();
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasSinImportarUserId);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/Planillas?entidad=Cliente")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/Planillas/Bajar?entidad=Cliente")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/Planillas/Descargar?entidad=Cliente")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/Planillas/Descargar?entidad=Cliente&vacia=true")).StatusCode);
        // Edita clientes por su pantalla, pero sin «importar» no sube planillas (el token sale de una página que sí puede abrir).
        var token = await TokenAsync(client, "/Cliente");
        var subida = await SubirAsync(client, EntidadMaestra.Cliente, Encoding.UTF8.GetBytes("Id;Documento\r\n"), "planilla.csv", token);
        Assert.Equal(HttpStatusCode.Forbidden, subida.StatusCode);
    }

    [Fact]
    public async Task ConImportarPeroSinExportar_NoDescargaLaPlanillaNiSube()
    {
        // Modificar con «Subir planilla» baja los datos de hasta 5.000 registros: es también una exportación. Sin «Crear», tampoco
        // tiene la planilla vacía.
        await _factory.SeedUserWithPlanillasSinExportarAsync();
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasSinExportarUserId);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/Planillas?entidad=Cliente")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/Planillas/Descargar?entidad=Cliente")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/Planillas/Descargar?entidad=Cliente&vacia=true")).StatusCode);
        var token = await TokenAsync(client, "/Cliente");
        var subida = await SubirAsync(client, EntidadMaestra.Cliente, Encoding.UTF8.GetBytes("Id;Documento\r\n"), "planilla.csv", token);
        Assert.Equal(HttpStatusCode.Forbidden, subida.StatusCode);
    }

    [Fact]
    public async Task SoloBajar_VeLaLista_SinCambiarDatos_NiElCosto()
    {
        await _factory.SeedUserWithPlanillasBajarAsync();
        await _factory.SeedUserWithPlanillasCambiarAsync();
        await _factory.SeedUserWithPlanillasVerCostoAsync();
        await ProductoAsync("Costoqa Heladera");
        using var bajar = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasBajarUserId);
        using var cambiar = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasCambiarUserId);
        using var verCosto = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasVerCostoUserId);

        // «Exportar» baja la lista para consultar; no hay nada para importar.
        var listado = await PaginaAsync(bajar, "/Cliente");
        Assert.Equal("/Planillas/Bajar", Exportar(listado, EntidadMaestra.Cliente)?.Accion);
        Assert.DoesNotContain("Importar planilla", Menu(listado, EntidadMaestra.Cliente));
        Assert.Null(Ventana(listado, "planillas-importar-cliente"));
        Assert.DoesNotContain("/Planillas/Subir", listado);
        Assert.Equal(HttpStatusCode.Forbidden, (await bajar.GetAsync("/Planillas/Descargar?entidad=Cliente")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await bajar.GetAsync("/Planillas/Descargar?entidad=Cliente&vacia=true")).StatusCode);
        // Sin la ventana tampoco sube: el token sale del listado que sí ve.
        var subida = await SubirAsync(bajar, EntidadMaestra.Cliente, Encoding.UTF8.GetBytes("Id;Documento\r\n"), "planilla.csv");
        Assert.Equal(HttpStatusCode.Forbidden, subida.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await bajar.GetAsync("/Planillas?entidad=Proveedor")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await bajar.GetAsync("/Planillas/Bajar?entidad=Categoria")).StatusCode);

        // N-37 (R-22): el costo y el margen se bajan con «Ver» de Precios, no con la edición de productos.
        var sinCosto = LeerCsv(await (await bajar.GetAsync("/Planillas/Bajar?entidad=Producto&SearchTerm=Costoqa&formato=Csv")).Content.ReadAsByteArrayAsync());
        var editaSinVerPrecios = LeerCsv(await (await cambiar.GetAsync("/Planillas/Bajar?entidad=Producto&SearchTerm=Costoqa&formato=Csv")).Content.ReadAsByteArrayAsync());
        var conCosto = LeerCsv(await (await verCosto.GetAsync("/Planillas/Bajar?entidad=Producto&SearchTerm=Costoqa&formato=Csv")).Content.ReadAsByteArrayAsync());
        Assert.DoesNotContain("Costo", sinCosto.Encabezado);
        Assert.DoesNotContain("Margen (%)", sinCosto.Encabezado);
        Assert.DoesNotContain("Costo", editaSinVerPrecios.Encabezado);
        Assert.DoesNotContain("Margen (%)", editaSinVerPrecios.Encabezado);
        Assert.Contains("Costo", conCosto.Encabezado);
        Assert.Contains("Margen (%)", conCosto.Encabezado);
        Assert.Equal("500,00", conCosto.Valor(conCosto.De("Costoqa Heladera"), "Costo"));
    }

    [Fact]
    public async Task BajarProductos_SigueElEstadoDelCatalogo_SoloActivosPorDefecto()
    {
        await _factory.SeedUserWithPlanillasCambiarAsync();
        var activo = await ProductoAsync("Estadoqa Activo");
        var inactivo = await ProductoAsync("Estadoqa Inactivo", activo: false);
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasCambiarUserId);

        async Task<List<int>> BajarAsync(string accion, string filtro)
        {
            var respuesta = await client.GetAsync($"/Planillas/{accion}?entidad=Producto&SearchTerm=Estadoqa&formato=Csv{filtro}");
            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            return LeerCsv(await respuesta.Content.ReadAsByteArrayAsync()).Filas.Select(f => int.Parse(f[0])).Order().ToList();
        }

        // Como el catálogo (#439): por defecto solo activos; «todos» e «inactivos» con el mismo parámetro del listado.
        foreach (var accion in new[] { "Bajar", "Descargar" })
        {
            Assert.Equal([activo.Id], await BajarAsync(accion, ""));
            Assert.Equal(new[] { activo.Id, inactivo.Id }.Order(), await BajarAsync(accion, "&estado=todos"));
            Assert.Equal([inactivo.Id], await BajarAsync(accion, "&estado=inactivos"));
        }
    }

    // Rediseño de Inventario (2026-12-27): el filtro rápido «Agotados» también viaja a la planilla, así baja lo que se ve.
    [Fact]
    public async Task BajarProductos_ConAgotados_TraeSoloLosDeStockEnCero()
    {
        await _factory.SeedUserWithPlanillasCambiarAsync();
        var agotado = await ProductoAsync("Agotqa Sin stock");
        var conStock = await ProductoAsync("Agotqa Con stock");
        await CambiarAsync(async db =>
        {
            (await db.Productos.FindAsync(agotado.Id))!.StockActual = 0m;
            (await db.Productos.FindAsync(conStock.Id))!.StockActual = 8m;
            await db.SaveChangesAsync();
        });
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasCambiarUserId);

        foreach (var accion in new[] { "Bajar", "Descargar" })
        {
            var respuesta = await client.GetAsync($"/Planillas/{accion}?entidad=Producto&SearchTerm=Agotqa&formato=Csv&agotados=true");
            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            var ids = LeerCsv(await respuesta.Content.ReadAsByteArrayAsync()).Filas.Select(f => int.Parse(f[0])).ToList();
            Assert.Equal([agotado.Id], ids);
        }
    }

    [Fact]
    public async Task Exportar_LlevaElFiltroDelListado_YElMenuSoloApareceSiSePuedeEntrar()
    {
        await _factory.SeedUserWithPlanillasBajarAsync();
        await _factory.SeedUserWithPlanillasCambiarAsync();
        await _factory.SeedUserWithPlanillasSinImportarAsync();
        using var bajar = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasBajarUserId);
        using var cambiar = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasCambiarUserId);
        using var sinExportar = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasSinImportarUserId);

        // El filtro del listado viaja; la página y lo que la planilla no entiende, no. Quien solo exporta baja la lista para consultar.
        var clientes = Exportar(await PaginaAsync(bajar, "/Cliente?Estado=todos&SearchTerm=Botonqa&page=2&extra=1"), EntidadMaestra.Cliente);
        Assert.Equal("/Planillas/Bajar", clientes?.Accion);
        Assert.Equal(new Dictionary<string, string> { ["Estado"] = "todos", ["SearchTerm"] = "Botonqa", ["entidad"] = "Cliente", ["formato"] = "Excel" },
            clientes?.Parametros);

        var productos = Exportar(await PaginaAsync(bajar, "/Catalogo?searchTerm=Botonqa&stockBajo=true&estado=todos"), EntidadMaestra.Producto);
        Assert.Equal(new Dictionary<string, string>
        {
            ["searchTerm"] = "Botonqa", ["stockBajo"] = "true", ["estado"] = "todos", ["entidad"] = "Producto", ["formato"] = "Excel",
        }, productos?.Parametros);

        // Categorías no se filtran: no llevan la búsqueda de productos.
        var categorias = Exportar(await PaginaAsync(bajar, "/Catalogo?tab=categorias&searchTerm=Botonqa"), EntidadMaestra.Categoria);
        Assert.Equal(new Dictionary<string, string> { ["entidad"] = "Categoria", ["formato"] = "Excel" }, categorias?.Parametros);

        // Quien puede importar exporta la planilla que se vuelve a subir, con el mismo filtro.
        var paraImportar = Exportar(await PaginaAsync(cambiar, "/Cliente?SearchTerm=Botonqa"), EntidadMaestra.Cliente);
        Assert.Equal("/Planillas/Descargar", paraImportar?.Accion);
        Assert.Equal(new Dictionary<string, string> { ["SearchTerm"] = "Botonqa", ["entidad"] = "Cliente", ["formato"] = "Excel" },
            paraImportar?.Parametros);

        // Sin «Exportar» no hay nada que ofrecer: el menú no aparece.
        var sinMenu = await PaginaAsync(sinExportar, "/Cliente");
        Assert.Null(Menu(sinMenu, EntidadMaestra.Cliente));
        Assert.DoesNotContain("data-planillas-boton", sinMenu);
    }

    [Fact]
    public async Task LasPantallasDeAntes_LlevanAlListado_ConSuFiltro_YPreciosYStockAbrenSuVentana()
    {
        await _factory.SeedTestUserAsync();
        using var client = _factory.CreateAuthenticatedClient();
        async Task<string> DestinoAsync(string url)
        {
            var respuesta = await client.GetAsync(url);
            Assert.Equal(HttpStatusCode.Redirect, respuesta.StatusCode);
            return respuesta.Headers.Location!.OriginalString;
        }

        // Los enlaces guardados siguen andando: el listado con el mismo filtro (y la solapa del Catálogo).
        Assert.Equal("/Cliente?SearchTerm=Antesqa&Estado=todos", await DestinoAsync("/Planillas?entidad=Cliente&SearchTerm=Antesqa&Estado=todos"));
        Assert.Equal("/Catalogo?tab=marcas", await DestinoAsync("/Planillas?entidad=Marca"));
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/Planillas?entidad=Venta")).StatusCode);

        // «Cambiar precios» y «Cargar el stock contado» abren su ventana en el listado de productos; nada más se abre solo.
        var precios = await DestinoAsync("/Planillas/Precios?SearchTerm=Antesqa");
        Assert.Equal("/Catalogo?SearchTerm=Antesqa", precios);
        var catalogo = await PaginaAsync(client, precios);
        Assert.True(SeAbreAlCargar(Ventana(catalogo, "planillas-precios")!));
        Assert.False(SeAbreAlCargar(Ventana(catalogo, "planillas-stock")!));
        Assert.False(SeAbreAlCargar(Ventana(catalogo, "planillas-importar-producto")!));

        var stock = await DestinoAsync("/Planillas/Stock");
        Assert.Equal("/Catalogo", stock);
        catalogo = await PaginaAsync(client, stock);
        Assert.True(SeAbreAlCargar(Ventana(catalogo, "planillas-stock")!));
        Assert.False(SeAbreAlCargar(Ventana(catalogo, "planillas-precios")!));

        // Una vez abierta, la ventana no se vuelve a abrir al recargar.
        Assert.False(SeAbreAlCargar(Ventana(await PaginaAsync(client, "/Catalogo"), "planillas-stock")!));
    }

    [Fact]
    public async Task UnaPlanillaDeOtroUsuario_NoSeVeNiSeAplica()
    {
        await _factory.SeedUserWithPlanillasCambiarAsync();
        var cliente = await ClienteAsync("Ajenaqa");
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasCambiarUserId);
        var planilla = LeerCsv(await (await client.GetAsync("/Planillas/Descargar?entidad=Cliente&SearchTerm=Ajenaqa&formato=Csv")).Content.ReadAsByteArrayAsync());
        planilla.Poner(planilla.De("Ajenaqa"), "Localidad", "Lobos");
        var lote = LoteDe(await SubirAsync(client, EntidadMaestra.Cliente, planilla.Csv(), "planilla.csv"));
        // La planilla es de quien la subió (por su nombre de usuario; en estas pruebas todos se llaman igual).
        await CambiarAsync(async db => (await db.ImportacionLotes.SingleAsync(l => l.Id == lote)).Usuario = "otra.persona");

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/Planillas/Lote/{lote}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(client, "Aplicar", lote, EntidadMaestra.Cliente)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(client, "Descartar", lote, EntidadMaestra.Cliente)).StatusCode);
        Assert.Equal("Ciudad", await LeerAsync(db => db.Clientes.Where(c => c.Id == cliente.Id).Select(c => c.Localidad).SingleAsync()));
    }

    // ---- Bajar la lista ------------------------------------------------------------------------------------------------

    [Fact]
    public async Task BajarClientes_TraeLoQueMuestraElListado_YQuedaAuditadoSinLaBusqueda()
    {
        await _factory.SeedUserWithPlanillasCambiarAsync();
        var activo = await ClienteAsync("Bajarqa Activo");
        var inactivo = await ClienteAsync("Bajarqa Inactivo", activo: false);
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasCambiarUserId);

        async Task<List<int>> BajarAsync(string filtro)
        {
            var respuesta = await client.GetAsync($"/Planillas/Bajar?entidad=Cliente&SearchTerm=Bajarqa&formato=Csv{filtro}");
            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            return LeerCsv(await respuesta.Content.ReadAsByteArrayAsync()).Filas.Select(f => int.Parse(f[0])).Order().ToList();
        }

        Assert.Equal([activo.Id], await BajarAsync(""));
        Assert.Equal(new[] { activo.Id, inactivo.Id }.Order(), await BajarAsync("&Estado=todos"));
        Assert.Equal([inactivo.Id], await BajarAsync("&Estado=inactivos"));

        // Lo mismo que la búsqueda del listado con ese filtro.
        using (var scope = _factory.Services.CreateScope())
        {
            var (listado, _, _) = await scope.ServiceProvider.GetRequiredService<IClienteService>().SearchPagedAsync(
                "Bajarqa", null, null, null, null, null, null, null, page: 1, pageSize: 100);
            Assert.Equal(listado.Select(c => c.Id).Order(), await BajarAsync("&Estado=todos"));
        }

        var excel = await client.GetAsync("/Planillas/Bajar?entidad=Cliente&SearchTerm=Bajarqa");
        Assert.Equal(EscritorPlanilla.TipoExcel, excel.Content.Headers.ContentType?.MediaType);
        using (var libro = new XLWorkbook(new MemoryStream(await excel.Content.ReadAsByteArrayAsync())))
            Assert.Equal("Bajarqa Activo", libro.Worksheet(LectorPlanilla.HojaDatos).Cell(2, 2).GetString());

        var eventos = await LeerAsync(db => db.SeguridadEventosAuditoria.AsNoTracking()
            .Where(e => e.Modulo == "clientes" && e.Accion == "export" && e.Detalle!.Contains("Bajó la lista")).ToListAsync());
        Assert.NotEmpty(eventos);
        Assert.Contains(eventos, e => e.Detalle!.Contains("con una búsqueda") && e.Detalle.Contains("solo inactivos"));
        Assert.All(eventos, e => Assert.DoesNotContain("Bajarqa", e.Detalle));

        // Lo filtrado para «Subir planilla» también queda como exportación.
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/Planillas/Descargar?entidad=Cliente&SearchTerm=Bajarqa&formato=Csv")).StatusCode);
        Assert.True(await LeerAsync(db => db.SeguridadEventosAuditoria.AnyAsync(e =>
            e.Modulo == "clientes" && e.Accion == "export" && e.Detalle!.Contains("Descargó la planilla para «Subir planilla»"))));
    }

    // ---- Proveedores: los filtros rápidos del listado (S-15) -----------------------------------------------------------

    /// <summary>
    /// Cinco proveedores con la misma marca en la razón social: con deuda vencida, con una orden esperando mercadería, con las dos
    /// cosas, sin nada y con solo un borrador (no espera nada).
    /// </summary>
    private async Task<(int Vencido, int Esperando, int LasDos, int Nada, int Borrador)> ProveedoresConFiltrosRapidosAsync(string marca)
    {
        var vencido = await ProveedorAsync($"{marca} Vencido");
        var esperando = await ProveedorAsync($"{marca} Esperando");
        var lasDos = await ProveedorAsync($"{marca} Las dos");
        var nada = await ProveedorAsync($"{marca} Nada");
        var borrador = await ProveedorAsync($"{marca} Borrador");
        var hoy = DateTime.UtcNow.Date;
        await CambiarAsync(db =>
        {
            foreach (var p in new[] { vencido, lasDos })
                db.ComprobantesProveedor.Add(new ComprobanteProveedor
                {
                    ProveedorId = p.Id, Tipo = TipoComprobanteProveedor.Factura, NumeroComprobante = $"FC-{marca}-{p.Id}",
                    FechaEmision = hoy.AddDays(-40), FechaVencimiento = hoy.AddDays(-10), ImporteNeto = 100m, ImporteIva = 0m,
                    ImporteTotal = 100m, SaldoPendiente = 100m, Estado = EstadoComprobanteProveedor.Pendiente
                });
            foreach (var (p, estado) in new[] { (esperando, EstadoOrdenCompra.Enviada), (lasDos, EstadoOrdenCompra.Confirmada), (borrador, EstadoOrdenCompra.Borrador) })
                db.OrdenesCompra.Add(new OrdenCompra
                {
                    Numero = $"OC-{marca}-{p.Id}", ProveedorId = p.Id, Estado = estado, FechaEmision = DateTime.UtcNow, Total = 100m
                });
            return Task.CompletedTask;
        });
        return (vencido.Id, esperando.Id, lasDos.Id, nada.Id, borrador.Id);
    }

    private static async Task<List<int>> BajarProveedoresAsync(HttpClient client, string marca, string filtro)
    {
        var respuesta = await client.GetAsync($"/Planillas/Bajar?entidad=Proveedor&SearchTerm={marca}&formato=Csv{filtro}");
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        return LeerCsv(await respuesta.Content.ReadAsByteArrayAsync()).Filas.Select(f => int.Parse(f[0])).Order().ToList();
    }

    [Fact]
    public async Task BajarProveedores_ConCadaFiltroRapido_TraeLoMismoQueElListado_YLoNombraEnLaAuditoria()
    {
        await _factory.SembrarPermisosAsync();
        const string marca = "Rapidoqa";
        var (vencido, esperando, lasDos, nada, borrador) = await ProveedoresConFiltrosRapidosAsync(marca);
        using var client = await _factory.ClienteConPermisosAsync(
            "proveedores.view", "proveedores.export", "cuentasporpagar.view", "ordenescompra.view");

        Assert.Equal(new[] { vencido, esperando, lasDos, nada, borrador }.Order(), await BajarProveedoresAsync(client, marca, ""));
        Assert.Equal(new[] { vencido, lasDos }.Order(), await BajarProveedoresAsync(client, marca, "&ConDeudaVencida=true"));
        // Con el nombre como lo escribe el listado (planillas-menu.js lo copia de su dirección).
        Assert.Equal(new[] { esperando, lasDos }.Order(), await BajarProveedoresAsync(client, marca, "&conOrdenesEsperando=true"));
        Assert.Equal([lasDos], await BajarProveedoresAsync(client, marca, "&ConDeudaVencida=true&ConOrdenesEsperando=true"));

        // La auditoría dice el filtro en palabras, sin lo buscado.
        var detalles = await LeerAsync(db => db.SeguridadEventosAuditoria.AsNoTracking()
            .Where(e => e.Modulo == "proveedores" && e.Accion == "export" && e.Detalle!.Contains("Bajó la lista")).Select(e => e.Detalle!).ToListAsync());
        Assert.Contains(detalles, d => d.Contains("con deuda vencida") && d.Contains("con órdenes esperando"));
        Assert.Contains(detalles, d => d.Contains("con deuda vencida") && !d.Contains("con órdenes esperando"));
        Assert.All(detalles, d => Assert.DoesNotContain(marca, d));

        // El menú del listado lleva el filtro rápido a «Exportar» y se lo deja copiar a planillas-menu.js al cambiar la dirección.
        var listado = await PaginaAsync(client, $"/Proveedor?searchTerm={marca}&conDeudaVencida=true");
        var exportar = Exportar(listado, EntidadMaestra.Proveedor);
        Assert.Equal("/Planillas/Bajar", exportar?.Accion);
        Assert.Equal("true", exportar?.Parametros.GetValueOrDefault("conDeudaVencida"));
        var permitidos = Regex.Match(Menu(listado, EntidadMaestra.Proveedor) ?? "", "data-planillas-filtro=\"([^\"]*)\"").Groups[1].Value.Split(' ');
        Assert.Contains("ConDeudaVencida", permitidos);
        Assert.Contains("ConOrdenesEsperando", permitidos);
    }

    [Fact]
    public async Task BajarProveedores_SinElPermisoDeCadaDato_SuFiltroRapidoSeIgnora()
    {
        await _factory.SembrarPermisosAsync();
        const string marca = "Rapidosinqa";
        var (vencido, esperando, lasDos, nada, borrador) = await ProveedoresConFiltrosRapidosAsync(marca);
        var todos = new[] { vencido, esperando, lasDos, nada, borrador }.Order().ToList();
        const string losDos = "&ConDeudaVencida=true&ConOrdenesEsperando=true";

        // Sin ver la cuenta corriente ni las órdenes: baja todo, como el listado, que ignora los dos.
        var (usuario, soloProveedores) = await _factory.UsuarioConPermisosAsync("proveedores.view", "proveedores.export");
        using (soloProveedores)
            Assert.Equal(todos, await BajarProveedoresAsync(soloProveedores, marca, losDos));
        // Con uno solo de los permisos, rige solo ese filtro.
        using (var conCuenta = await _factory.ClienteConPermisosAsync("proveedores.view", "proveedores.export", "cuentasporpagar.view"))
            Assert.Equal(new[] { vencido, lasDos }.Order(), await BajarProveedoresAsync(conCuenta, marca, losDos));
        using (var conOrdenes = await _factory.ClienteConPermisosAsync("proveedores.view", "proveedores.export", "ordenescompra.view"))
            Assert.Equal(new[] { esperando, lasDos }.Order(), await BajarProveedoresAsync(conOrdenes, marca, losDos));

        // Lo ignorado no figura en la auditoría como si se hubiera filtrado.
        var detalle = await LeerAsync(db => db.SeguridadEventosAuditoria.AsNoTracking()
            .Where(e => e.Modulo == "proveedores" && e.Accion == "export" && e.UsuarioId == usuario.Id).Select(e => e.Detalle!).SingleAsync());
        Assert.Contains("(con una búsqueda, solo activos)", detalle);
    }

    // ---- Subir planilla: cambiar lo que ya existe -----------------------------------------------------------------------

    [Fact]
    public async Task CambiarClientesEnExcel_LaVistaPreviaCuentaLosQueSeDesactivan_YAplicarCambiaUnaSolaVez()
    {
        await _factory.SeedUserWithPlanillasCambiarAsync();
        var queda = await ClienteAsync("Idaqa Queda");
        var baja = await ClienteAsync("Idaqa Baja");
        var otro = await ClienteAsync("Idaqa Otro");
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasCambiarUserId);

        var descarga = await client.GetAsync("/Planillas/Descargar?entidad=Cliente&SearchTerm=Idaqa");
        Assert.Equal(HttpStatusCode.OK, descarga.StatusCode);
        Assert.Equal(EscritorPlanilla.TipoExcel, descarga.Content.Headers.ContentType?.MediaType);
        byte[] subida;
        using (var libro = new XLWorkbook(new MemoryStream(await descarga.Content.ReadAsByteArrayAsync())))
        {
            var encabezado = libro.Worksheet(LectorPlanilla.HojaDatos).Row(1).CellsUsed().Select(c => c.GetString()).ToList();
            Assert.Equal(PlanillaUnica.Encabezados(EntidadMaestra.Cliente), encabezado);
            PonerEnExcel(libro, "Apellido", "Idaqa Queda", "Localidad", "Lobos");
            PonerEnExcel(libro, "Apellido", "Idaqa Baja", "Localidad", "Lobos");
            PonerEnExcel(libro, "Apellido", "Idaqa Baja", PlantillaCorreccion.De(EntidadMaestra.Cliente).CampoEstado.Encabezado, PlantillaCorreccion.EstadoInactivo);
            using var salida = new MemoryStream();
            libro.SaveAs(salida);
            subida = salida.ToArray();
        }

        var lote = LoteDe(await SubirAsync(client, EntidadMaestra.Cliente, subida, "clientes.xlsx"));

        var previa = await PaginaAsync(client, $"/Planillas/Lote/{lote}");
        Assert.Contains("Revisá la planilla antes de aplicarla", previa);
        Assert.Contains("<strong>2</strong> para cambiar", previa);
        Assert.Contains("<strong>0</strong> para crear", previa);
        Assert.Contains("Aplicar la planilla", previa);
        Assert.Contains("De los cambios, 1 pasa a Inactivo.", previa);
        Assert.Contains("Se van a cambiar 2 clientes tal como se ve en esta página. De los cambios, 1 pasa a Inactivo.", previa); // la confirmación
        Assert.DoesNotContain("Datos por completar", previa); // ninguna fila resuelve ni suma un dato por completar
        Assert.Equal("Ciudad", await LeerAsync(db => db.Clientes.Where(c => c.Id == queda.Id).Select(c => c.Localidad).SingleAsync()));

        var aplicado = await PostAsync(client, "Aplicar", lote, EntidadMaestra.Cliente);
        Assert.Equal(HttpStatusCode.Redirect, aplicado.StatusCode);
        var resultado = await PaginaAsync(client, aplicado.Headers.Location!.OriginalString);
        Assert.Contains("Se aplicó la planilla: se cambiaron 2 clientes.", resultado);
        Assert.Contains("De los cambios, 1 pasó a Inactivo.", resultado);

        var clientes = await LeerAsync(db => db.Clientes.AsNoTracking().Where(c => c.Apellido.StartsWith("Idaqa")).ToDictionaryAsync(c => c.Id));
        Assert.Equal("Lobos", clientes[queda.Id].Localidad);
        Assert.True(clientes[queda.Id].Activo);
        Assert.Equal("Lobos", clientes[baja.Id].Localidad);
        Assert.False(clientes[baja.Id].Activo);
        Assert.Equal("Ciudad", clientes[otro.Id].Localidad);
        var registrado = await LeerAsync(db => db.ImportacionLotes.SingleAsync(l => l.Id == lote));
        Assert.Equal(TipoImportacionLote.Planilla, registrado.Tipo);
        Assert.Equal(EstadoImportacionLote.Aplicado, registrado.Estado);
        Assert.Equal(2, registrado.Modificados);

        var otraVez = await PostAsync(client, "Aplicar", lote, EntidadMaestra.Cliente);
        Assert.Contains(PrecioService.MensajePlanillaYaUsada, await PaginaAsync(client, otraVez.Headers.Location!.OriginalString));

        // La planilla aparece en «Tus últimas planillas» de la ventana para importar, con su resultado.
        var importar = Ventana(await PaginaAsync(client, "/Cliente"), "planillas-importar-cliente");
        Assert.Contains("Tus últimas planillas", importar);
        Assert.Contains("2 cambiados", importar);
        Assert.Contains($"/Planillas/Lote/{lote}", importar);
    }

    [Fact]
    public async Task CambiarProveedoresEnCsv_IdaYVuelta()
    {
        await _factory.SeedUserWithPlanillasCambiarAsync();
        var a = await ProveedorAsync("Csvqa Alfa SRL");
        var b = await ProveedorAsync("Csvqa Beta SA");
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasCambiarUserId);

        var descarga = await client.GetAsync("/Planillas/Descargar?entidad=Proveedor&SearchTerm=Csvqa&formato=Csv");
        Assert.Equal("text/csv", descarga.Content.Headers.ContentType?.MediaType);
        var planilla = LeerCsv(await descarga.Content.ReadAsByteArrayAsync());
        Assert.Equal(PlanillaUnica.Encabezados(EntidadMaestra.Proveedor), planilla.Encabezado);
        Assert.Equal(2, planilla.Filas.Count);
        planilla.Poner(planilla.De("Csvqa Alfa SRL"), "Nombre de fantasía", "Alfa Hogar");

        var lote = LoteDe(await SubirAsync(client, EntidadMaestra.Proveedor, planilla.Csv(), "proveedores.csv"));
        var previa = await PaginaAsync(client, $"/Planillas/Lote/{lote}");
        Assert.Contains("<strong>1</strong> para cambiar", previa);
        Assert.Contains("<strong>1</strong> sin cambios", previa);
        // El CUIT provisional ya le faltaba antes (nunca se diagnosticó): no lo causa el cambio, así que no se muestra.
        Assert.DoesNotContain("Datos por completar", previa);
        await PostAsync(client, "Aplicar", lote, EntidadMaestra.Proveedor);

        var proveedores = await LeerAsync(db => db.Proveedores.AsNoTracking().Where(p => p.RazonSocial.StartsWith("Csvqa")).ToDictionaryAsync(p => p.Id));
        Assert.Equal("Alfa Hogar", proveedores[a.Id].NombreFantasia);
        Assert.Null(proveedores[b.Id].NombreFantasia);
        Assert.Equal(ValoresProvisionales.CuitProveedor, proveedores[a.Id].Cuit); // el CUIT provisional mostrado no se toma como cambio

        // Subida otra vez después de aplicarla: ya tiene los valores de hoy, así que no pisa nada ni es un conflicto.
        var otraVez = await PaginaAsync(client, $"/Planillas/Lote/{LoteDe(await SubirAsync(client, EntidadMaestra.Proveedor, planilla.Csv(), "proveedores.csv"))}");
        Assert.Contains("La planilla no trae nada para crear ni para cambiar", otraVez);
        Assert.Contains("<strong>2</strong> sin cambios", otraVez);
        Assert.DoesNotContain("Aplicar la planilla", otraVez);
        Assert.DoesNotContain("Se modificó después de descargar", otraVez);
    }

    [Fact]
    public async Task UnProductoCambiadoDespuesDeDescargar_FrenaLaPlanilla_YDescartarNoCambiaNada()
    {
        await _factory.SeedUserWithPlanillasCambiarAsync();
        var cambiado = await ProductoAsync("Conflictoqa Lavarropas");
        var bueno = await ProductoAsync("Conflictoqa Cocina");
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasCambiarUserId);
        var planilla = LeerCsv(await (await client.GetAsync("/Planillas/Descargar?entidad=Producto&SearchTerm=Conflictoqa&formato=Csv")).Content.ReadAsByteArrayAsync());
        foreach (var fila in planilla.Filas)
            planilla.Poner(fila, "Stock mínimo", "5");
        await CambiarAsync(async db => (await db.Productos.SingleAsync(p => p.Id == cambiado.Id)).Descripcion = "Cambiada por otra persona");

        var lote = LoteDe(await SubirAsync(client, EntidadMaestra.Producto, planilla.Csv(), "productos.csv"));
        var previa = await PaginaAsync(client, $"/Planillas/Lote/{lote}");
        Assert.Contains("<strong>1</strong> para cambiar", previa);
        Assert.Contains("Cambió después de descargar", previa);
        // La planilla se aplica toda junta: con una fila que no pasa, no se ofrece aplicar y lo dice.
        Assert.Contains("Una fila tiene errores: no se aplica nada hasta corregirla.", previa);
        Assert.DoesNotContain("Aplicar la planilla", previa);
        var forzada = await PostAsync(client, "Aplicar", lote, EntidadMaestra.Producto);
        Assert.Contains("Una fila no se puede aplicar", await PaginaAsync(client, forzada.Headers.Location!.OriginalString));
        Assert.Equal(0m, await LeerAsync(db => db.Productos.Where(p => p.Id == bueno.Id).Select(p => p.StockMinimo).SingleAsync()));

        var descartado = await PostAsync(client, "Descartar", lote, EntidadMaestra.Producto);
        Assert.Equal(HttpStatusCode.Redirect, descartado.StatusCode);
        Assert.Contains("Se descartó la planilla: no se creó ni se cambió nada.", await PaginaAsync(client, descartado.Headers.Location!.OriginalString));
        Assert.Equal(0m, await LeerAsync(db => db.Productos.Where(p => p.Id == bueno.Id).Select(p => p.StockMinimo).SingleAsync()));
        Assert.Equal(EstadoImportacionLote.Descartado, await LeerAsync(db => db.ImportacionLotes.Where(l => l.Id == lote).Select(l => l.Estado).SingleAsync()));

        // Descartada, ya no se aplica.
        var aplicar = await PostAsync(client, "Aplicar", lote, EntidadMaestra.Producto);
        Assert.Contains(PrecioService.MensajePlanillaYaUsada, await PaginaAsync(client, aplicar.Headers.Location!.OriginalString));
        Assert.Equal(0m, await LeerAsync(db => db.Productos.Where(x => x.Id == bueno.Id).Select(x => x.StockMinimo).SingleAsync()));
    }

    [Fact]
    public async Task UnCorteAMitadDeLaPlanilla_NoCambiaNada_YLaPlanillaSePuedeAplicarDespues()
    {
        await _factory.SeedUserWithPlanillasCambiarAsync();
        foreach (var nombre in new[] { "Corteqa Alfa SRL", "Corteqa Beta SRL", "Corteqa Gama SRL" })
            await ProveedorAsync(nombre);
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasCambiarUserId);
        var planilla = LeerCsv(await (await client.GetAsync("/Planillas/Descargar?entidad=Proveedor&SearchTerm=Corteqa&formato=Csv")).Content.ReadAsByteArrayAsync());
        foreach (var fila in planilla.Filas)
            planilla.Poner(fila, "Nombre de fantasía", "Corte " + planilla.Valor(fila, "Id"));
        var lote = LoteDe(await SubirAsync(client, EntidadMaestra.Proveedor, planilla.Csv(), "proveedores.csv"));
        Task<int> CambiadosAsync() => LeerAsync(db => db.Proveedores.CountAsync(p => p.RazonSocial.StartsWith("Corteqa") && p.NombreFantasia != null));

        // El segundo guardado falla de una forma que la planilla no espera (por ejemplo, la base deja de responder).
        var usuario = await LeerAsync(db => db.ImportacionLotes.Where(l => l.Id == lote).Select(l => l.Usuario).SingleAsync());
        using (var scope = _factory.Services.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var servicio = new PlanillaService(sp.GetRequiredService<AppDbContext>(), sp.GetRequiredService<IDataProtectionProvider>(),
                new ProveedoresQueFallan(sp, fallaEn: 2), sp.GetRequiredService<ISeguridadAuditoriaService>(),
                sp.GetRequiredService<ILogger<PlanillaService>>());
            var (aplicado, error) = await servicio.AplicarUnicaAsync(lote, usuario, new PermisosPlanillaUnica(Crear: false, Editar: true));
            Assert.Null(aplicado);
            Assert.Equal("No se pudo aplicar la planilla y no se cambió nada. Intentá de nuevo en unos minutos.", error);
        }

        // Todo junto o nada: ni la primera fila quedó cambiada, y la planilla sigue sin aplicar (no «aplicándose» para siempre).
        Assert.Equal(0, await CambiadosAsync());
        Assert.Equal(EstadoImportacionLote.Simulado, await LeerAsync(db => db.ImportacionLotes.Where(l => l.Id == lote).Select(l => l.Estado).SingleAsync()));
        Assert.Contains("Aplicar la planilla", await PaginaAsync(client, $"/Planillas/Lote/{lote}"));

        // Con la base respondiendo, se aplica entera.
        var reintento = await PostAsync(client, "Aplicar", lote, EntidadMaestra.Proveedor);
        Assert.Contains("Se aplicó la planilla: se cambiaron 3 proveedores.", await PaginaAsync(client, reintento.Headers.Location!.OriginalString));
        Assert.Equal(3, await CambiadosAsync());
    }

    /// <summary>Los servicios de la aplicación, salvo el guardado número <c>fallaEn</c> de proveedores, que no responde.</summary>
    private sealed class ProveedoresQueFallan(IServiceProvider interno, int fallaEn) : IServiceProvider
    {
        private int _guardados;

        private bool EsElQueFalla() => ++_guardados == fallaEn;

        public object? GetService(Type tipo) =>
            tipo == typeof(IProveedorService) ? new Proveedores(this, interno.GetRequiredService<IProveedorService>()) : interno.GetService(tipo);

        private sealed class Proveedores(ProveedoresQueFallan padre, IProveedorService real) : IProveedorService
        {
            public Task UpdateAsync(Proveedor proveedor) =>
                padre.EsElQueFalla() ? throw new TimeoutException("La base no respondió.") : real.UpdateAsync(proveedor);
            public Task<IEnumerable<Proveedor>> GetAllAsync() => real.GetAllAsync();
            public Task<Proveedor?> GetByIdAsync(int id) => real.GetByIdAsync(id);
            public Task CreateAsync(Proveedor proveedor) => real.CreateAsync(proveedor);
            public Task<bool> DeleteAsync(int id) => real.DeleteAsync(id);
            public Task<ProveedorBaja?> EliminarAsync(int id) => real.EliminarAsync(id);
            public Task<IReadOnlyDictionary<int, MotivoNoEliminarProveedor>> MotivosParaNoEliminarAsync(IReadOnlyCollection<int> ids) =>
                real.MotivosParaNoEliminarAsync(ids);
            public Task<ProveedorActividad?> GetActividadAsync(int id) => real.GetActividadAsync(id);
            public Task<ProveedorCambioActividad?> CambiarActividadAsync(int id, bool activo, byte[] rowVersion) =>
                real.CambiarActividadAsync(id, activo, rowVersion);
            public Task<bool> ExistsCuitAsync(string cuit, int? excludeId = null) => real.ExistsCuitAsync(cuit, excludeId);
            public Task<IEnumerable<Proveedor>> SearchAsync(string? searchTerm = null, bool soloActivos = false, string? orderBy = null, string? orderDirection = "asc",
                IReadOnlyCollection<int>? idsPermitidos = null) =>
                real.SearchAsync(searchTerm, soloActivos, orderBy, orderDirection, idsPermitidos);
            public Task<ProveedorPaginaResultado> SearchPagedAsync(string? searchTerm, bool? activo, string? orderBy, string? orderDirection, int pageNumber, int pageSize,
                IReadOnlyCollection<int>? idsPermitidos = null) =>
                real.SearchPagedAsync(searchTerm, activo, orderBy, orderDirection, pageNumber, pageSize, idsPermitidos);
            public Task<List<ProveedorProducto>> GetProductosProveedorAsync(int proveedorId) => real.GetProductosProveedorAsync(proveedorId);
            public Task<IReadOnlyDictionary<int, OrdenesAbiertasProveedor>> ObtenerOrdenesAbiertasAsync(IReadOnlyCollection<int>? proveedorIds = null) =>
                real.ObtenerOrdenesAbiertasAsync(proveedorIds);
            public Task<List<ProductoProveedorDto>> GetProductosActivosProveedorAsync(int proveedorId) => real.GetProductosActivosProveedorAsync(proveedorId);
            public Task<IReadOnlyList<ProveedorSugerido>> BuscarParaElegirAsync(string? texto, bool soloActivos, int? productoId, int cantidad,
                CancellationToken cancellationToken = default) => real.BuscarParaElegirAsync(texto, soloActivos, productoId, cantidad, cancellationToken);
            public Task<ProveedorProductoAsociado?> AsociarProductoAsync(int proveedorId, int productoId) =>
                real.AsociarProductoAsync(proveedorId, productoId);
        }
    }

    [Fact]
    public async Task UnaPlanillaDeCalidadDeDatos_SeRechazaEnCambiarDatos()
    {
        await _factory.SeedUserWithPlanillasCambiarAsync();
        await _factory.SeedUserWithCalidadCorregirAsync();
        await ProveedorAsync("Otraplanillaqa SRL");
        using var calidad = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CalidadCorregirUserId);
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasCambiarUserId);
        var deCalidad = await (await calidad.GetAsync("/CalidadDatos/Exportar?Entidad=Proveedor&Buscar=Otraplanillaqa&tipo=correccion")).Content.ReadAsByteArrayAsync();

        var subida = await SubirAsync(client, EntidadMaestra.Proveedor, deCalidad, "calidad.csv");

        Assert.Equal(HttpStatusCode.Redirect, subida.StatusCode);
        Assert.Equal("/Proveedor", subida.Headers.Location!.OriginalString);
        var pantalla = await PaginaAsync(client, subida.Headers.Location!.OriginalString);
        Assert.Contains("Configuración › Calidad de datos", Ventana(pantalla, "planillas-importar-proveedor"));
        Assert.Equal(0, await LeerAsync(db => db.ImportacionLotes.CountAsync(l => l.Usuario == CustomWebApplicationFactory.PlanillasCambiarUserId && l.ArchivoNombre == "calidad.csv")));
    }

    // ---- Calidad de datos: la planilla de corrección también en Excel --------------------------------------------------

    [Fact]
    public async Task CalidadDeDatos_DescargaLaCorreccionEnExcel()
    {
        await _factory.SeedUserWithCalidadCorregirAsync();
        await ProveedorAsync("Excelcalqa SRL");
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.CalidadCorregirUserId);

        var respuesta = await client.GetAsync("/CalidadDatos/Exportar?Entidad=Proveedor&Buscar=Excelcalqa&tipo=correccion&formato=Excel");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal(EscritorPlanilla.TipoExcel, respuesta.Content.Headers.ContentType?.MediaType);
        using var libro = new XLWorkbook(new MemoryStream(await respuesta.Content.ReadAsByteArrayAsync()));
        var hoja = libro.Worksheet(LectorPlanilla.HojaDatos);
        Assert.Equal(CorreccionCsvService.Encabezados(EntidadMaestra.Proveedor), hoja.Row(1).CellsUsed().Select(c => c.GetString()));
        Assert.Equal("Excelcalqa SRL", hoja.Cell(2, 2).GetString());
    }
}
