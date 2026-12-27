using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Planillas;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// La planilla de stock contado (stock inicial) por HTTP real, con datos sintéticos: va y vuelve en CSV y en Excel, la vista previa
/// no cambia nada y avisa los productos con número de serie, aplicar deja cada producto con lo contado con un ajuste de stock (una
/// sola vez, con su RequestId), un valor inválido o un código que no existe es un error de su fila y no frena a las demás, un stock
/// que cambió después de descargar o de la vista previa no se pisa, deshacer vuelve el stock salvo en los productos que tuvieron
/// movimientos después, y sin «Ver» y «Crear» de Movimientos de stock el servidor rechaza todo. Se importa desde la ventana
/// «Importar stock contado» del listado de productos, que también ve quien solo ajusta stock.
/// </summary>
[Collection("HttpIntegration")]
public class PlanillaStockHttpTests : IClassFixture<CustomWebApplicationFactory>
{
    private const string SoloVerUserId = "test-planilla-stock-solo-ver-id";
    private const string SoloCrearUserId = "test-planilla-stock-solo-crear-id";
    private const string AjustaUserId = "test-planilla-stock-ajusta-id";
    private const string RepositorUserId = "test-planilla-stock-repositor-id";

    private static int _seq;
    private readonly CustomWebApplicationFactory _factory;

    public PlanillaStockHttpTests(CustomWebApplicationFactory factory) => _factory = factory;

    // ---- Cargar, revisar y aplicar ---------------------------------------------------------------------------------------

    [Fact]
    public async Task Csv_DescargarCompletarYAplicar_DejaElStockContado_UnaSolaVez()
    {
        var heladera = await ProductoAsync("Stockqa1 Heladera");
        var lavarropas = await ProductoAsync("Stockqa1 Lavarropas", stock: 5);
        var celular = await ProductoAsync("Stockqa1 Celular", stock: 3, serie: true);
        var cocina = await ProductoAsync("Stockqa1 Cocina", stock: 7);
        await ProductoAsync("Stockqa1 Inactivo", activo: false);
        using var client = await AdminAsync();

        // Solo los activos, con el stock de hoy y la columna para completar vacía.
        var planilla = await BajarCsvAsync(client, "Stockqa1");
        Assert.Equal(PlanillaService.EncabezadosStock, planilla[0]);
        Assert.Equal(new[] { heladera.Id, lavarropas.Id, celular.Id, cocina.Id }.Order(), planilla.Skip(1).Select(f => int.Parse(f[0])).Order());
        Assert.Equal("5", De(planilla, lavarropas)[3]);
        Assert.All(planilla.Skip(1), f => Assert.Equal(string.Empty, f[4]));

        De(planilla, heladera)[4] = "10";
        De(planilla, lavarropas)[4] = "5";
        De(planilla, celular)[4] = "1";
        var lote = LoteDe(await SubirAsync(client, Csv(planilla), "stockqa1.csv"));

        // La vista previa no cambia ningún stock.
        var previa = await ItemsAsync(lote);
        Assert.Equal(AccionImportacionItem.Modificar, previa[heladera.Id].Accion);
        Assert.Equal(AccionImportacionItem.SinCambios, previa[lavarropas.Id].Accion);
        Assert.Equal(AccionImportacionItem.SinCambios, previa[cocina.Id].Accion);
        Assert.Equal(AccionImportacionItem.Modificar, previa[celular.Id].Accion);
        Assert.Contains("número de serie", previa[celular.Id].Mensaje);
        Assert.Equal(0m, await StockAsync(heladera.Id));
        var pagina = await PaginaAsync(client, $"/Planillas/LoteStock/{lote}");
        Assert.Contains("se suman <strong>10 unidades</strong>", pagina);
        Assert.Contains("se restan <strong>2 unidades</strong>", pagina);
        Assert.Contains("1 de estos productos pide número de serie", pagina);
        Assert.Contains("Cargar el stock de 2 productos", pagina);

        Assert.Equal(HttpStatusCode.Redirect, (await PostAsync(client, "AplicarStock", lote)).StatusCode);
        Assert.Equal((10m, 5m, 1m, 7m), (await StockAsync(heladera.Id), await StockAsync(lavarropas.Id), await StockAsync(celular.Id), await StockAsync(cocina.Id)));
        var carga = Assert.Single(await MovimientosAsync(heladera.Id));
        Assert.Equal((TipoMovimiento.Ajuste, 10m, 0m, 10m), (carga.Tipo, carga.Cantidad, carga.StockAnterior, carga.StockNuevo));
        Assert.Equal(PlanillaService.MotivoStock(lote), carga.Motivo);
        Assert.Equal(PlanillaService.ReferenciaStock(lote), carga.Referencia);
        Assert.Equal(PlanillaService.RequestIdStock(lote, heladera.Id, deshacer: false), carga.RequestId);
        Assert.Equal(-2m, Assert.Single(await MovimientosAsync(celular.Id)).Cantidad);
        Assert.Empty(await MovimientosAsync(lavarropas.Id));
        Assert.Empty(await MovimientosAsync(cocina.Id));
        var aplicado = await LoteAsync(lote);
        Assert.Equal((EstadoImportacionLote.Aplicado, 2), (aplicado.Estado, aplicado.Modificados));

        // Aplicar otra vez no carga nada, y la misma planilla subida de nuevo ya no trae diferencias.
        await PostAsync(client, "AplicarStock", lote);
        Assert.Single(await MovimientosAsync(heladera.Id));
        var otra = LoteDe(await SubirAsync(client, Csv(planilla), "stockqa1.csv"));
        Assert.DoesNotContain((await ItemsAsync(otra)).Values, i => i.Accion == AccionImportacionItem.Modificar);
        Assert.Single(await MovimientosAsync(heladera.Id));
    }

    [Fact]
    public async Task ValoresInvalidos_YCodigosQueNoExisten_SonErroresDeSuFila_YLasDemasSeCargan()
    {
        var negativo = await ProductoAsync("Stockqa2 Negativo");
        var decimales = await ProductoAsync("Stockqa2 Decimales");
        var texto = await ProductoAsync("Stockqa2 Texto");
        var ambiguo = await ProductoAsync("Stockqa2 Ambiguo");
        var valido = await ProductoAsync("Stockqa2 Valido");
        var porCodigo = await ProductoAsync("Stockqa2 PorCodigo");
        using var client = await AdminAsync();

        var planilla = await BajarCsvAsync(client, "Stockqa2");
        De(planilla, negativo)[4] = "-1";
        De(planilla, decimales)[4] = "2,5";
        De(planilla, texto)[4] = "diez";
        De(planilla, ambiguo)[4] = "1.500";
        De(planilla, valido)[4] = "4";
        // En el CSV se agregan filas con solo el código: una de un producto que existe y otra de uno que no.
        planilla.Remove(De(planilla, porCodigo));
        planilla.Add(["", porCodigo.Codigo, "", "", "8", ""]);
        planilla.Add(["", "NOEXISTE-QA2", "", "", "3", ""]);
        var lote = LoteDe(await SubirAsync(client, Csv(planilla), "stockqa2.csv"));

        var items = await ItemsAsync(lote);
        Assert.Contains("negativo", items[negativo.Id].Mensaje);
        Assert.Contains("decimales", items[decimales.Id].Mensaje);
        Assert.Contains("no es una cantidad", items[texto.Id].Mensaje);
        Assert.Contains("dos maneras", items[ambiguo.Id].Mensaje);
        Assert.All(new[] { negativo, decimales, texto, ambiguo }, p => Assert.Equal(AccionImportacionItem.Error, items[p.Id].Accion));
        Assert.Equal(AccionImportacionItem.Modificar, items[valido.Id].Accion);
        Assert.Equal(AccionImportacionItem.Modificar, items[porCodigo.Id].Accion);
        var inexistente = Assert.Single(await LeerAsync(db => db.ImportacionLoteItems.AsNoTracking()
            .Where(i => i.ImportacionLoteId == lote && i.EntidadId == null).ToListAsync()));
        Assert.Equal(AccionImportacionItem.Error, inexistente.Accion);
        Assert.Contains("«NOEXISTE-QA2»", inexistente.Mensaje);
        Assert.Contains("Con errores", await PaginaAsync(client, $"/Planillas/LoteStock/{lote}"));

        await PostAsync(client, "AplicarStock", lote);
        Assert.Equal((4m, 8m), (await StockAsync(valido.Id), await StockAsync(porCodigo.Id)));
        foreach (var p in new[] { negativo, decimales, texto, ambiguo })
        {
            Assert.Equal(0m, await StockAsync(p.Id));
            Assert.Empty(await MovimientosAsync(p.Id));
        }
    }

    [Fact]
    public async Task StockQueCambio_DespuesDeDescargar_ODespuesDeLaVistaPrevia_NoSePisa()
    {
        var vendido = await ProductoAsync("Stockqa3 Vendido", stock: 2);
        var tarde = await ProductoAsync("Stockqa3 Tarde", stock: 2);
        using var client = await AdminAsync();

        var planilla = await BajarCsvAsync(client, "Stockqa3");
        De(planilla, vendido)[4] = "5";
        De(planilla, tarde)[4] = "6";
        await FijarStockAsync(vendido.Id, 1m); // una venta después de descargar
        var lote = LoteDe(await SubirAsync(client, Csv(planilla), "stockqa3.csv"));
        var previa = await ItemsAsync(lote);
        Assert.Equal(AccionImportacionItem.ConflictoVersion, previa[vendido.Id].Accion);
        Assert.Contains("después de descargar", previa[vendido.Id].Mensaje);
        Assert.Equal(AccionImportacionItem.Modificar, previa[tarde.Id].Accion);

        await FijarStockAsync(tarde.Id, 3m); // y otra después de la vista previa
        await PostAsync(client, "AplicarStock", lote);
        var despues = await ItemsAsync(lote);
        Assert.Equal(AccionImportacionItem.ConflictoVersion, despues[tarde.Id].Accion);
        Assert.False(despues[tarde.Id].Aplicado);
        Assert.Contains("era 2, ahora es 3", despues[tarde.Id].Mensaje);
        Assert.Equal((1m, 3m), (await StockAsync(vendido.Id), await StockAsync(tarde.Id)));
        Assert.Empty(await MovimientosAsync(vendido.Id));
        Assert.Empty(await MovimientosAsync(tarde.Id));
        Assert.Contains("No se aplicaron", await PaginaAsync(client, $"/Planillas/LoteStock/{lote}"));
    }

    [Fact]
    public async Task Excel_Deshacer_VuelveElStock_SalvoLosQueTuvieronMovimientosDespues()
    {
        var quieto = await ProductoAsync("Stockqa4 Quieto");
        var movido = await ProductoAsync("Stockqa4 Movido", stock: 4);
        using var client = await AdminAsync();

        var descarga = await client.GetAsync("/Planillas/DescargarStock?SearchTerm=Stockqa4&formato=Excel");
        Assert.Equal(HttpStatusCode.OK, descarga.StatusCode);
        byte[] archivo;
        using (var libro = new XLWorkbook(new MemoryStream(await descarga.Content.ReadAsByteArrayAsync())))
        {
            PonerContado(libro, quieto.Id, 12);
            PonerContado(libro, movido.Id, 9);
            using var salida = new MemoryStream();
            libro.SaveAs(salida);
            archivo = salida.ToArray();
        }
        var lote = LoteDe(await SubirAsync(client, archivo, "stockqa4.xlsx"));
        await PostAsync(client, "AplicarStock", lote);
        Assert.Equal((12m, 9m), (await StockAsync(quieto.Id), await StockAsync(movido.Id)));

        // Una compra después de la planilla: ese producto no se deshace.
        using (var scope = _factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<IMovimientoStockService>()
                .RegistrarAjusteAsync(movido.Id, TipoMovimiento.Entrada, 1m, "Compra qa", "Compra qa");

        Assert.Equal(HttpStatusCode.Redirect, (await PostAsync(client, "DeshacerStock", lote)).StatusCode);
        Assert.Equal((0m, 10m), (await StockAsync(quieto.Id), await StockAsync(movido.Id)));
        var vuelta = (await MovimientosAsync(quieto.Id)).OrderBy(m => m.Id).Last();
        Assert.Equal((TipoMovimiento.Ajuste, -12m, PlanillaService.MotivoDeshacerStock(lote)), (vuelta.Tipo, vuelta.Cantidad, vuelta.Motivo));
        var deshecho = await LoteAsync(lote);
        Assert.Equal(EstadoImportacionLote.Deshecho, deshecho.Estado);
        var resumen = JsonSerializer.Deserialize<ResumenDeshacer>(deshecho.Resumen!)!;
        Assert.Equal(1, resumen.TotalBloqueos);
        Assert.Contains("movimientos después", Assert.Single(resumen.Bloqueos).Motivo);
        var pagina = await PaginaAsync(client, $"/Planillas/LoteStock/{lote}");
        Assert.Contains("Planilla deshecha, salvo 1 producto", pagina);
        Assert.Contains("Este producto no se deshizo: si hace falta, corregilo a mano", pagina);
        Assert.Contains($"{System.Net.WebUtility.HtmlEncode(movido.Nombre)}</span> (fila", pagina);
        Assert.Contains("2 cargados, 1 vuelto atrás", await PaginaAsync(client, "/Catalogo")); // «Tus últimas planillas» de la ventana

        // Una sola vez.
        await PostAsync(client, "DeshacerStock", lote);
        Assert.Equal(2, (await MovimientosAsync(quieto.Id)).Count);
    }

    // ---- Permisos ------------------------------------------------------------------------------------------------------

    [Fact]
    public async Task SinVerYCrearDeMovimientosDeStock_ElServidorRechaza_YLaEntradaNoAparece()
    {
        // Los tres exportan productos (ven «Importar / Exportar»); solo el último ajusta stock.
        await SembrarUsuarioAsync(SoloVerUserId, 1600, "productos.view", "productos.export", "movimientos.view");
        await SembrarUsuarioAsync(SoloCrearUserId, 1620, "productos.view", "productos.export", "movimientos.create");
        await SembrarUsuarioAsync(AjustaUserId, 1640, "productos.view", "productos.export", "movimientos.view", "movimientos.create");
        var producto = await ProductoAsync("Stockqa5 Permiso");
        using var admin = await AdminAsync();
        var planilla = await BajarCsvAsync(admin, "Stockqa5");
        De(planilla, producto)[4] = "3";
        var lote = LoteDe(await SubirAsync(admin, Csv(planilla), "stockqa5.csv"));

        foreach (var usuario in new[] { SoloVerUserId, SoloCrearUserId })
        {
            using var client = _factory.CreateClientWithUserId(usuario);
            foreach (var url in new[] { "/Planillas/Stock", "/Planillas/DescargarStock?formato=Csv", $"/Planillas/LoteStock/{lote}" })
                Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(url)).StatusCode);
            var token = await TokenAsync(client, "/Catalogo");
            Assert.Equal(HttpStatusCode.Forbidden, (await SubirAsync(client, Csv(planilla), "stockqa5-sin.csv", token)).StatusCode);
            foreach (var accion in new[] { "AplicarStock", "DeshacerStock", "DescartarStock" })
                Assert.Equal(HttpStatusCode.Forbidden, (await PostAsync(client, accion, lote, token)).StatusCode);
            var catalogo = await PaginaAsync(client, "/Catalogo");
            Assert.DoesNotContain("Importar stock contado", catalogo);
            Assert.DoesNotContain("id=\"planillas-stock\"", catalogo);
        }
        Assert.Equal(0m, await StockAsync(producto.Id));
        Assert.False(await LeerAsync(db => db.ImportacionLotes.AnyAsync(l => l.ArchivoNombre == "stockqa5-sin.csv")));
        Assert.Equal(EstadoImportacionLote.Simulado, (await LoteAsync(lote)).Estado);

        // Con los dos, la dirección de antes abre la ventana en el listado, y el menú la ofrece.
        using var ajusta = _factory.CreateClientWithUserId(AjustaUserId);
        var antes = await ajusta.GetAsync("/Planillas/Stock");
        Assert.Equal(HttpStatusCode.Redirect, antes.StatusCode);
        Assert.Equal("/Catalogo", antes.Headers.Location!.OriginalString);
        var conStock = await PaginaAsync(ajusta, "/Catalogo");
        Assert.Contains("Importar stock contado…", conStock);
        Assert.Matches("<dialog id=\"planillas-stock\"[^>]*data-dialogo-al-cargar", conStock);
    }

    [Fact]
    public async Task SoloAjustaStock_SinExportarNiImportar_VeElMenuSoloConElStock()
    {
        // Como el Repositor: ve el catálogo y ajusta stock, sin exportar ni importar productos.
        await SembrarUsuarioAsync(RepositorUserId, 1660, "productos.view", "movimientos.view", "movimientos.create");
        using var client = _factory.CreateClientWithUserId(RepositorUserId);

        var catalogo = await PaginaAsync(client, "/Catalogo");
        var menu = Regex.Match(catalogo, "<div id=\"planillas-menu-producto\"[^>]*>(.*?)</div>", RegexOptions.Singleline);
        Assert.True(menu.Success, "Sin el menú no tiene dónde cargar el stock contado.");
        var opciones = menu.Groups[1].Value;
        Assert.Contains("Importar stock contado…", opciones);
        Assert.DoesNotContain("Exportar", opciones);
        Assert.DoesNotContain("Importar planilla", opciones);
        Assert.DoesNotContain("Importar precios", opciones);
        Assert.Contains("<dialog id=\"planillas-stock\"", catalogo);
        Assert.DoesNotContain("id=\"planillas-importar-producto\"", catalogo);
    }

    // ---- Datos ---------------------------------------------------------------------------------------------------------

    /// <summary>El usuario de prueba SuperAdmin (sembrado: sin él, la transformación de permisos le saca el rol).</summary>
    private async Task<HttpClient> AdminAsync()
    {
        await _factory.SeedTestUserAsync();
        return _factory.CreateAuthenticatedClient();
    }

    private async Task<Producto> ProductoAsync(string nombre, decimal stock = 0m, bool activo = true, bool serie = false)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var codigo = "SQ" + Interlocked.Increment(ref _seq);
        var categoria = new Categoria { Codigo = codigo, Nombre = "Cat " + codigo, Activo = true };
        var marca = new Marca { Codigo = codigo, Nombre = "Marca " + codigo, Activo = true };
        db.AddRange(categoria, marca);
        await db.SaveChangesAsync();
        var producto = new Producto
        {
            Codigo = codigo, Nombre = nombre, CategoriaId = categoria.Id, MarcaId = marca.Id,
            PrecioCompra = 500m, PrecioVenta = 1000m, PorcentajeIVA = 21m, Activo = activo, StockActual = stock,
            RequiereNumeroSerie = serie,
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

    private Task<decimal> StockAsync(int productoId) =>
        LeerAsync(db => db.Productos.AsNoTracking().Where(p => p.Id == productoId).Select(p => p.StockActual).SingleAsync());

    private async Task FijarStockAsync(int productoId, decimal stock)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        (await db.Productos.SingleAsync(p => p.Id == productoId)).StockActual = stock;
        await db.SaveChangesAsync();
    }

    private Task<List<MovimientoStock>> MovimientosAsync(int productoId) =>
        LeerAsync(db => db.MovimientosStock.AsNoTracking().Where(m => m.ProductoId == productoId).ToListAsync());

    private Task<ImportacionLote> LoteAsync(int loteId) =>
        LeerAsync(db => db.ImportacionLotes.AsNoTracking().SingleAsync(l => l.Id == loteId));

    /// <summary>Las filas del lote que encontraron su producto, por producto.</summary>
    private Task<Dictionary<int, ImportacionLoteItem>> ItemsAsync(int loteId) =>
        LeerAsync(db => db.ImportacionLoteItems.AsNoTracking()
            .Where(i => i.ImportacionLoteId == loteId && i.EntidadId != null)
            .ToDictionaryAsync(i => i.EntidadId!.Value));

    private async Task SembrarUsuarioAsync(string userId, int moduloId, params string[] permisos)
    {
        using var scope = _factory.Services.CreateScope();
        var fabrica = scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>();
        await using var db = await fabrica.CreateDbContextAsync();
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

    // ---- Planillas -----------------------------------------------------------------------------------------------------

    private static async Task<List<string[]>> BajarCsvAsync(HttpClient client, string busqueda)
    {
        var descarga = await client.GetAsync($"/Planillas/DescargarStock?SearchTerm={Uri.EscapeDataString(busqueda)}&formato=Csv");
        Assert.Equal(HttpStatusCode.OK, descarga.StatusCode);
        var texto = Encoding.UTF8.GetString(await descarga.Content.ReadAsByteArrayAsync()).TrimStart('\uFEFF');
        return CsvErp.Leer(new StringReader(texto)).Select(f => f.Select(c => CsvErp.QuitarNeutralizacion(c) ?? string.Empty).ToArray()).ToList();
    }

    private static string[] De(List<string[]> planilla, Producto producto) =>
        planilla.Single(f => f[0] == producto.Id.ToString(System.Globalization.CultureInfo.InvariantCulture));

    private static byte[] Csv(List<string[]> planilla) =>
        CsvErp.ConBom(string.Concat(planilla.Select(f => string.Join(CsvErp.Separador, f.Select(CsvErp.Celda)) + "\r\n")));

    private static void PonerContado(XLWorkbook libro, int productoId, int contado)
    {
        var hoja = libro.Worksheet(LectorPlanilla.HojaDatos);
        var encabezado = hoja.Row(1).CellsUsed().ToDictionary(c => c.GetString(), c => c.Address.ColumnNumber);
        var fila = hoja.RowsUsed().Skip(1).Single(r => r.Cell(encabezado["Id"]).GetString() == productoId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        fila.Cell(encabezado[PlanillaService.EncabezadoStockContado]).Value = contado;
    }

    private static async Task<string> TokenAsync(HttpClient client, string pagina)
    {
        var html = await (await client.GetAsync(pagina)).Content.ReadAsStringAsync();
        var match = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"", RegexOptions.CultureInvariant);
        Assert.True(match.Success, $"No se encontró el token antiforgery en {pagina}.");
        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }

    private static async Task<HttpResponseMessage> SubirAsync(HttpClient client, byte[] archivo, string nombre, string? token = null)
    {
        var contenido = new MultipartFormDataContent
        {
            { new StringContent(token ?? await TokenAsync(client, "/Catalogo")), "__RequestVerificationToken" },
        };
        var parte = new ByteArrayContent(archivo);
        parte.Headers.ContentType = new MediaTypeHeaderValue(nombre.EndsWith(".xlsx") ? EscritorPlanilla.TipoExcel : "text/csv");
        contenido.Add(parte, "archivo", nombre);
        return await client.PostAsync("/Planillas/SubirStock", contenido);
    }

    private static int LoteDe(HttpResponseMessage subida)
    {
        Assert.Equal(HttpStatusCode.Redirect, subida.StatusCode);
        var match = Regex.Match(subida.Headers.Location!.OriginalString, @"/Planillas/LoteStock/(\d+)$");
        Assert.True(match.Success, $"La subida no llevó a la vista previa: {subida.Headers.Location}");
        return int.Parse(match.Groups[1].Value);
    }

    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string accion, int lote, string? token = null) =>
        await client.PostAsync($"/Planillas/{accion}/{lote}", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token ?? await TokenAsync(client, "/Catalogo"),
        }));

    private static async Task<string> PaginaAsync(HttpClient client, string url) =>
        WebUtility.HtmlDecode(await (await client.GetAsync(url)).Content.ReadAsStringAsync());
}
