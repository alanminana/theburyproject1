using System.Net;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;
using TheBuryProject.Services.Planillas;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Planillas de precios por HTTP real (T5, datos sintéticos). PLA-001: el costo con IVA y el precio de venta de productos van y
/// vuelven en Excel y en CSV, la vista previa no cambia nada, «Aplicar» va todo junto o nada (una fila con error frena la
/// planilla), un importe con más de 2 decimales es un error de su celda, queda un evento de precios con su historial y
/// «Deshacer» vuelve precio y costo, salvo que alguno haya cambiado después. PLA-002: la planilla de una lista arma un lote de
/// precios que agrega, cambia y quita productos de esa lista, y revertirlo deja todo como antes. Permisos (precios.importar,
/// precios.apply, precios.view) y D5 (con la dolarización activa no se ofrecen y el servidor las rechaza).
/// </summary>
public partial class PlanillasHttpTests
{
    // ---- Datos de las planillas de precios ---------------------------------------------------------------------------------

    private async Task<Producto> ProductoConPreciosAsync(
        string nombre, decimal costoReal, decimal precio, decimal envio = 0m, decimal percepciones = 0m, decimal otros = 0m)
    {
        var producto = await ProductoAsync(nombre);
        await CambiarAsync(async db =>
        {
            var p = await db.Productos.SingleAsync(x => x.Id == producto.Id);
            p.PrecioCompra = costoReal;
            p.PrecioVenta = precio;
            p.CostoEnvio = envio;
            p.PercepcionesCompra = percepciones;
            p.OtrosCostosCompra = otros;
        });
        return await LeerAsync(db => db.Productos.AsNoTracking().SingleAsync(p => p.Id == producto.Id));
    }

    private Task<Producto> ProductoLeidoAsync(int id) => LeerAsync(db => db.Productos.AsNoTracking().SingleAsync(p => p.Id == id));

    private async Task<ListaPrecio> ListaAsync(string nombre)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var lista = new ListaPrecio
        {
            Codigo = "LP" + Interlocked.Increment(ref _seq), Nombre = nombre, Tipo = TipoListaPrecio.Contado, Activa = true, Orden = 90,
        };
        db.ListasPrecios.Add(lista);
        await db.SaveChangesAsync();
        return lista;
    }

    private Task PrecioEnListaAsync(int productoId, int listaId, decimal precio, decimal costo) =>
        CambiarAsync(db =>
        {
            db.ProductosPrecios.Add(new ProductoPrecioLista
            {
                ProductoId = productoId, ListaId = listaId, Precio = precio, Costo = costo,
                MargenPorcentaje = Math.Round((precio - costo) / costo * 100m, 2), MargenValor = precio - costo,
                VigenciaDesde = DateTime.UtcNow.AddDays(-1), EsVigente = true, EsManual = true,
            });
            return Task.CompletedTask;
        });

    /// <summary>Los precios vigentes de un producto en una lista (normalmente uno o ninguno).</summary>
    private Task<List<decimal>> VigentesEnListaAsync(int productoId, int listaId) =>
        LeerAsync(db => db.ProductosPrecios.AsNoTracking()
            .Where(p => p.ProductoId == productoId && p.ListaId == listaId && p.EsVigente && !p.IsDeleted)
            .Select(p => p.Precio).ToListAsync());

    private async Task<PrecioVigenteResultado?> PrecioDeVentaAsync(int productoId, int listaId)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IPrecioVigenteResolver>().ResolverAsync(productoId, listaId);
    }

    /// <summary>D5: deja la moneda dolarizada (o en pesos) sin pasar por la conversión; devuelve cómo estaba para restaurarla.</summary>
    private async Task<(ModoMonetario Modo, decimal? Compra)> FijarMonedaAsync(ModoMonetario modo, decimal? compra)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var moneda = await db.ConfiguracionesMoneda.SingleAsync();
        var antes = (moneda.Modo, moneda.CompraAplicada);
        moneda.Modo = modo;
        moneda.CompraAplicada = compra;
        await db.SaveChangesAsync();
        return antes;
    }

    private static async Task<HttpResponseMessage> SubirPlanillaAsync(
        HttpClient client, string accion, string paginaDelToken, byte[] archivo, string nombre)
    {
        var contenido = new MultipartFormDataContent
        {
            { new StringContent(await TokenAsync(client, paginaDelToken)), "__RequestVerificationToken" },
            { new StringContent(nameof(EntidadMaestra.Producto)), "entidad" },
        };
        var parte = new ByteArrayContent(archivo);
        parte.Headers.ContentType = new MediaTypeHeaderValue(nombre.EndsWith(".xlsx") ? EscritorPlanilla.TipoExcel : "text/csv");
        contenido.Add(parte, "archivo", nombre);
        return await client.PostAsync($"/Planillas/{accion}", contenido);
    }

    private static Task<HttpResponseMessage> SubirPreciosAsync(HttpClient client, byte[] archivo, string nombre) =>
        SubirPlanillaAsync(client, "SubirPrecios", "/Catalogo", archivo, nombre);

    private static Task<HttpResponseMessage> SubirListaAsync(HttpClient client, int listaId, byte[] archivo, string nombre) =>
        SubirPlanillaAsync(client, "SubirLista", $"/Planillas/Lista/{listaId}", archivo, nombre);

    private static int LoteDe(HttpResponseMessage subida, string vista)
    {
        Assert.Equal(HttpStatusCode.Redirect, subida.StatusCode);
        var match = Regex.Match(subida.Headers.Location!.OriginalString, $@"/Planillas/{vista}/(\d+)$");
        Assert.True(match.Success, $"La subida no llevó a la vista previa: {subida.Headers.Location}");
        return int.Parse(match.Groups[1].Value);
    }

    private static async Task<HttpResponseMessage> PostPlanillaAsync(HttpClient client, string accion, int id, string paginaDelToken) =>
        await client.PostAsync($"/Planillas/{accion}/{id}", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = await TokenAsync(client, paginaDelToken),
        }));

    private static Task<HttpResponseMessage> PostPreciosAsync(HttpClient client, string accion, int lote) =>
        PostPlanillaAsync(client, accion, lote, "/Catalogo");

    private async Task<Grilla> BajarPreciosCsvAsync(HttpClient client, string busqueda)
    {
        var descarga = await client.GetAsync($"/Planillas/DescargarPrecios?SearchTerm={Uri.EscapeDataString(busqueda)}&formato=Csv");
        Assert.Equal(HttpStatusCode.OK, descarga.StatusCode);
        Assert.Equal("text/csv", descarga.Content.Headers.ContentType?.MediaType);
        return LeerCsv(await descarga.Content.ReadAsByteArrayAsync());
    }

    private async Task<byte[]> VersionDelLoteDePreciosAsync(int batchId) =>
        await LeerAsync(db => db.PriceChangeBatches.AsNoTracking().Where(b => b.Id == batchId).Select(b => b.RowVersion).SingleAsync());

    // ---- Permisos ------------------------------------------------------------------------------------------------------

    [Fact]
    public async Task PlanillasDePrecios_SinImportar_NiAplicar_NiVerElCosto_NoEntran()
    {
        await _factory.SeedUserWithPlanillasPreciosSinImportarAsync();
        await _factory.SeedUserWithPlanillasPreciosSinAplicarAsync();
        await _factory.SeedUserWithPlanillasPreciosSinVerAsync();
        var lista = await ListaAsync("Permisoqa Lista");
        var csv = System.Text.Encoding.UTF8.GetBytes(string.Join(";", PlanillaService.EncabezadosPrecios) + "\r\n");

        // Sin «Planillas: cambiar precios por planilla» (precios.importar) no entra a ninguna, aunque aplique y simule precios.
        using (var sinImportar = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasPreciosSinImportarUserId))
        {
            foreach (var url in new[] { "/Planillas/Precios", "/Planillas/DescargarPrecios?formato=Csv", $"/Planillas/Lista/{lista.Id}",
                         $"/Planillas/DescargarLista/{lista.Id}?formato=Csv" })
                Assert.Equal(HttpStatusCode.Forbidden, (await sinImportar.GetAsync(url)).StatusCode);
            var token = await TokenAsync(sinImportar, "/Catalogo");
            var contenido = new MultipartFormDataContent
            {
                { new StringContent(token), "__RequestVerificationToken" },
                { new ByteArrayContent(csv), "archivo", "permisoqa-precios.csv" },
            };
            Assert.Equal(HttpStatusCode.Forbidden, (await sinImportar.PostAsync("/Planillas/SubirPrecios", contenido)).StatusCode);
            var catalogo = await PaginaAsync(sinImportar, "/Catalogo");
            Assert.DoesNotContain("Importar precios", Menu(catalogo, EntidadMaestra.Producto));
            Assert.Null(Ventana(catalogo, "planillas-precios"));
            Assert.DoesNotContain("Planilla de la lista", await PaginaAsync(sinImportar, $"/ListaPrecio/Precios/{lista.Id}"));
        }

        // Sin «Aplicar cambio» no cambia costos ni precios de productos; la planilla de una lista solo arma un lote (simular).
        using (var sinAplicar = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasPreciosSinAplicarUserId))
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await sinAplicar.GetAsync("/Planillas/Precios")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await sinAplicar.GetAsync("/Planillas/DescargarPrecios?formato=Csv")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await sinAplicar.GetAsync($"/Planillas/Lista/{lista.Id}")).StatusCode);
            Assert.Null(Ventana(await PaginaAsync(sinAplicar, "/Catalogo"), "planillas-precios"));
            Assert.Contains("Planilla de la lista", await PaginaAsync(sinAplicar, $"/ListaPrecio/Precios/{lista.Id}"));
        }

        // N-37: sin «Ver» de Precios no se ve el costo, así que ninguna de las dos planillas.
        using (var sinVer = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasPreciosSinVerUserId))
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await sinVer.GetAsync("/Planillas/Precios")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await sinVer.GetAsync($"/Planillas/Lista/{lista.Id}")).StatusCode);
            var bajada = LeerCsv(await (await sinVer.GetAsync("/Planillas/Bajar?entidad=Producto&formato=Csv")).Content.ReadAsByteArrayAsync());
            Assert.DoesNotContain("Costo", bajada.Encabezado);
        }

        Assert.False(await LeerAsync(db => db.ImportacionLotes.AnyAsync(l =>
            (l.Tipo == TipoImportacionLote.Precios || l.Tipo == TipoImportacionLote.PreciosLista) && l.ArchivoNombre == "permisoqa-precios.csv")));
    }

    [Fact]
    public async Task LasEntradas_AparecenConElPermiso_YLlevanElFiltroDelListado()
    {
        await _factory.SeedUserWithPlanillasPreciosAsync();
        var lista = await ListaAsync("Entradaqa Lista");
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasPreciosUserId);

        // «Importar precios…» en el menú de productos; su ventana baja lo que muestra el listado.
        var catalogo = await PaginaAsync(client, "/Catalogo?SearchTerm=Entradaqa");
        Assert.Contains("Importar precios…", Menu(catalogo, EntidadMaestra.Producto));
        var ventana = Ventana(catalogo, "planillas-precios")!;
        Assert.Contains("/Planillas/DescargarPrecios?formato=Excel&SearchTerm=Entradaqa", ventana);
        Assert.Contains("Lo que ves en la lista, en Excel", ventana);
        Assert.Contains("form=\"planilla-precios-form\"", ventana);
        Assert.Contains($"/Planillas/Lista/{lista.Id}", await PaginaAsync(client, $"/ListaPrecio/Precios/{lista.Id}"));
    }

    // ---- PLA-001: costos y precios de productos ----------------------------------------------------------------------------

    [Fact]
    public async Task CambiarPreciosEnExcel_AplicaTodoJuntoUnaSolaVez_YDeshacerVuelvePrecioYCosto()
    {
        await _factory.SeedUserWithPlanillasPreciosAsync();
        var conPrecio = await ProductoConPreciosAsync("Preexqa Heladera", costoReal: 500m, precio: 1000m);
        // Costo real 1.500 = compra con IVA 1.200 + envío 100 + percepciones 150 + otros 50.
        var conGastos = await ProductoConPreciosAsync("Preexqa Cocina", costoReal: 1500m, precio: 2000m, envio: 100m, percepciones: 150m, otros: 50m);
        var igual = await ProductoConPreciosAsync("Preexqa Horno", costoReal: 700m, precio: 900m);
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasPreciosUserId);

        var descarga = await client.GetAsync("/Planillas/DescargarPrecios?SearchTerm=Preexqa");
        Assert.Equal(HttpStatusCode.OK, descarga.StatusCode);
        Assert.Equal(EscritorPlanilla.TipoExcel, descarga.Content.Headers.ContentType?.MediaType);
        byte[] subida;
        using (var libro = new XLWorkbook(new MemoryStream(await descarga.Content.ReadAsByteArrayAsync())))
        {
            var hoja = libro.Worksheet(LectorPlanilla.HojaDatos);
            Assert.Equal(PlanillaService.EncabezadosPrecios, hoja.Row(1).CellsUsed().Select(c => c.GetString()).ToList());
            var encabezado = hoja.Row(1).CellsUsed().ToDictionary(c => c.GetString(), c => c.Address.ColumnNumber);
            var cocina = hoja.RowsUsed().Skip(1).Single(r => r.Cell(encabezado["Nombre"]).GetString() == "Preexqa Cocina");
            Assert.Equal(1200d, cocina.Cell(encabezado["Costo actual"]).GetDouble()); // el costo con IVA, sin los gastos
            PonerEnExcel(libro, "Nombre", "Preexqa Heladera", PlanillaService.EncabezadoPrecioNuevo, "1100");
            PonerEnExcel(libro, "Nombre", "Preexqa Cocina", PlanillaService.EncabezadoCostoNuevo, "1300");
            PonerEnExcel(libro, "Nombre", "Preexqa Horno", PlanillaService.EncabezadoPrecioNuevo, "900"); // el mismo: sin cambio
            using var salida = new MemoryStream();
            libro.SaveAs(salida);
            subida = salida.ToArray();
        }

        var lote = LoteDe(await SubirPreciosAsync(client, subida, "precios.xlsx"), "LotePrecios");
        var previa = await PaginaAsync(client, $"/Planillas/LotePrecios/{lote}");
        Assert.Contains("Revisá los cambios antes de aplicarlos", previa);
        Assert.Contains("Aplicar 2 cambios", previa);
        Assert.Contains("1000,00", previa);
        Assert.Contains("1100,00", previa);
        Assert.Contains("1300,00", previa);
        Assert.Equal(1000m, (await ProductoLeidoAsync(conPrecio.Id)).PrecioVenta); // la vista previa no cambia nada

        var aplicado = await PostPreciosAsync(client, "AplicarPrecios", lote);
        Assert.Equal(HttpStatusCode.Redirect, aplicado.StatusCode);
        var resultado = await PaginaAsync(client, aplicado.Headers.Location!.OriginalString);
        Assert.Contains("Se cambiaron 2 producto(s).", resultado);
        Assert.Contains("Deshacer la planilla", resultado);

        var heladera = await ProductoLeidoAsync(conPrecio.Id);
        Assert.Equal((500m, 1100m), (heladera.PrecioCompra, heladera.PrecioVenta));
        var cocinaLeida = await ProductoLeidoAsync(conGastos.Id);
        Assert.Equal((1600m, 2000m), (cocinaLeida.PrecioCompra, cocinaLeida.PrecioVenta)); // 1.300 + 300 de gastos
        Assert.Equal((700m, 900m), ((await ProductoLeidoAsync(igual.Id)).PrecioCompra, (await ProductoLeidoAsync(igual.Id)).PrecioVenta));

        // Un evento de precios con su historial de costo y precio, y la auditoría con usuario, fecha y detalle.
        var filtros = PrecioService.FiltrosPlanilla(lote);
        var evento = await LeerAsync(db => db.CambioPrecioEventos.AsNoTracking().Include(e => e.Detalles)
            .SingleAsync(e => e.Alcance == PrecioService.AlcancePlanilla && e.FiltrosJson == filtros));
        Assert.Equal(2, evento.CantidadProductos);
        Assert.Equal("testuser", evento.Usuario);
        Assert.Equal($"Planilla de precios #{lote}", evento.Motivo);
        Assert.Equal([conPrecio.Id], evento.Detalles.Select(d => d.ProductoId).ToList()); // solo el precio de venta que cambió
        var historial = await LeerAsync(db => db.PreciosHistoricos.AsNoTracking()
            .Where(h => h.MotivoCambio == evento.Motivo).OrderBy(h => h.ProductoId).ToListAsync());
        Assert.Equal(2, historial.Count);
        Assert.All(historial, h => Assert.False(h.PuedeRevertirse));
        var deCocina = historial.Single(h => h.ProductoId == conGastos.Id);
        Assert.Equal((1500m, 1600m, 2000m, 2000m), (deCocina.PrecioCompraAnterior, deCocina.PrecioCompraNuevo, deCocina.PrecioVentaAnterior, deCocina.PrecioVentaNuevo));
        var registrado = await LeerAsync(db => db.ImportacionLotes.AsNoTracking().SingleAsync(l => l.Id == lote));
        Assert.Equal((TipoImportacionLote.Precios, EstadoImportacionLote.Aplicado, 2), (registrado.Tipo, registrado.Estado, registrado.Modificados));
        Assert.True(await LeerAsync(db => db.SeguridadEventosAuditoria.AnyAsync(a =>
            a.Modulo == "precios" && a.Accion == "importar" && a.Detalle!.Contains($"Aplicó la planilla de precios {lote}: 2 producto(s)"))));

        // Una sola vez.
        var otraVez = await PostPreciosAsync(client, "AplicarPrecios", lote);
        Assert.Contains(PrecioService.MensajePlanillaYaUsada, await PaginaAsync(client, otraVez.Headers.Location!.OriginalString));
        Assert.Equal(1100m, (await ProductoLeidoAsync(conPrecio.Id)).PrecioVenta);

        // El evento no se revierte desde el historial del catálogo (volvería el precio y no el costo): se deshace desde la planilla.
        using (var scope = _factory.Services.CreateScope())
        {
            var (exitoso, mensaje, _) = await scope.ServiceProvider.GetRequiredService<IPrecioService>().RevertirCambioPrecioEventoAsync(evento.Id);
            Assert.False(exitoso);
            Assert.Equal(PrecioService.MensajeEventoDePlanilla, mensaje);
        }

        var deshecho = await PostPreciosAsync(client, "DeshacerPrecios", lote);
        var trasDeshacer = await PaginaAsync(client, deshecho.Headers.Location!.OriginalString);
        Assert.Contains("Se deshizo la planilla: volvieron el costo y el precio de 2 producto(s).", trasDeshacer);
        Assert.Contains("Deshecha", trasDeshacer);
        heladera = await ProductoLeidoAsync(conPrecio.Id);
        Assert.Equal((500m, 1000m), (heladera.PrecioCompra, heladera.PrecioVenta));
        cocinaLeida = await ProductoLeidoAsync(conGastos.Id);
        Assert.Equal((1500m, 2000m), (cocinaLeida.PrecioCompra, cocinaLeida.PrecioVenta));
        Assert.NotNull(await LeerAsync(db => db.CambioPrecioEventos.Where(e => e.Id == evento.Id).Select(e => e.RevertidoEn).SingleAsync()));
        Assert.True(await LeerAsync(db => db.SeguridadEventosAuditoria.AnyAsync(a =>
            a.Modulo == "precios" && a.Accion == "importar" && a.Detalle == $"Deshizo la planilla de precios {lote}.")));

        var deNuevo = await PostPreciosAsync(client, "DeshacerPrecios", lote);
        Assert.Contains("Esta planilla ya se deshizo.", await PaginaAsync(client, deNuevo.Headers.Location!.OriginalString));
        Assert.Equal(1000m, (await ProductoLeidoAsync(conPrecio.Id)).PrecioVenta);
    }

    [Fact]
    public async Task CambiarPreciosEnCsv_UnImporteConMasDeDosDecimalesEsErrorDeSuCelda_YNoSeAplicaNada()
    {
        await _factory.SeedUserWithPlanillasPreciosAsync();
        var a = await ProductoConPreciosAsync("Decimalqa Alfa", costoReal: 500m, precio: 1000m);
        var b = await ProductoConPreciosAsync("Decimalqa Beta", costoReal: 600m, precio: 1200m, envio: 1m);
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasPreciosUserId);

        var planilla = await BajarPreciosCsvAsync(client, "Decimalqa");
        Assert.Equal(PlanillaService.EncabezadosPrecios, planilla.Encabezado);
        Assert.Equal("599,00", planilla.Valor(planilla.De("Decimalqa Beta"), "Costo actual"));
        planilla.Poner(planilla.De("Decimalqa Alfa"), PlanillaService.EncabezadoPrecioNuevo, "1234,567");
        planilla.Poner(planilla.De("Decimalqa Beta"), PlanillaService.EncabezadoPrecioNuevo, "1300");

        var lote = LoteDe(await SubirPreciosAsync(client, planilla.Csv(), "precios.csv"), "LotePrecios");
        var previa = await PaginaAsync(client, $"/Planillas/LotePrecios/{lote}");
        Assert.Contains("Precio nuevo: tiene más de 2 decimales: escribilo con 2 como máximo (no se redondea).", previa);
        Assert.Contains("La planilla se aplica toda junta y tiene filas con errores", previa);
        Assert.DoesNotContain("Aplicar 1 cambio", previa);

        // Aunque se fuerce el pedido, una fila con error frena la planilla entera.
        var forzado = await PostPreciosAsync(client, "AplicarPrecios", lote);
        Assert.Contains("Una fila tiene errores. La planilla se aplica toda junta o nada", await PaginaAsync(client, forzado.Headers.Location!.OriginalString));
        Assert.Equal(1200m, (await ProductoLeidoAsync(b.Id)).PrecioVenta);
        Assert.Equal(EstadoImportacionLote.Simulado, await LeerAsync(db => db.ImportacionLotes.Where(l => l.Id == lote).Select(l => l.Estado).SingleAsync()));

        // El costo real (costo con IVA más gastos) tiene el mismo tope que el formulario del producto; un precio de cero no vale.
        planilla.Poner(planilla.De("Decimalqa Alfa"), PlanillaService.EncabezadoPrecioNuevo, "0");
        planilla.Poner(planilla.De("Decimalqa Beta"), PlanillaService.EncabezadoCostoNuevo,
            TheBuryProject.Validation.MontoArgentinoAttribute.Maximo.ToString("0.00", System.Globalization.CultureInfo.GetCultureInfo("es-AR")));
        var conTope = await PaginaAsync(client, $"/Planillas/LotePrecios/{LoteDe(await SubirPreciosAsync(client, planilla.Csv(), "precios.csv"), "LotePrecios")}");
        Assert.Contains("Precio nuevo: el precio tiene que ser mayor que cero.", conTope);
        Assert.Contains("Costo nuevo: el costo real (costo con IVA, envío, percepciones y otros costos) no puede superar", conTope);

        // Corregida, la misma planilla en CSV se aplica entera.
        planilla.Poner(planilla.De("Decimalqa Alfa"), PlanillaService.EncabezadoPrecioNuevo, "1234,56");
        planilla.Poner(planilla.De("Decimalqa Beta"), PlanillaService.EncabezadoCostoNuevo, "700");
        var corregida = LoteDe(await SubirPreciosAsync(client, planilla.Csv(), "precios.csv"), "LotePrecios");
        Assert.Contains("Aplicar 2 cambios", await PaginaAsync(client, $"/Planillas/LotePrecios/{corregida}"));
        await PostPreciosAsync(client, "AplicarPrecios", corregida);
        Assert.Equal(1234.56m, (await ProductoLeidoAsync(a.Id)).PrecioVenta);
        var beta = await ProductoLeidoAsync(b.Id);
        Assert.Equal((701m, 1300m), (beta.PrecioCompra, beta.PrecioVenta));
        Assert.Equal(EstadoImportacionLote.Simulado, await LeerAsync(db => db.ImportacionLotes.Where(l => l.Id == lote).Select(l => l.Estado).SingleAsync()));
    }

    [Fact]
    public async Task UnPrecioCambiadoDespuesDeDescargar_EsConflicto_YLaColumnaDeControlNoSeAdultera()
    {
        await _factory.SeedUserWithPlanillasPreciosAsync();
        var cambiado = await ProductoConPreciosAsync("Firmaqa Lavarropas", costoReal: 500m, precio: 1000m);
        var adulterado = await ProductoConPreciosAsync("Firmaqa Secarropas", costoReal: 500m, precio: 1000m);
        var otroId = await ProductoConPreciosAsync("Firmaqa Freezer", costoReal: 500m, precio: 1000m);
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasPreciosUserId);
        var planilla = await BajarPreciosCsvAsync(client, "Firmaqa");
        foreach (var fila in planilla.Filas)
            planilla.Poner(fila, PlanillaService.EncabezadoPrecioNuevo, "1500");
        planilla.Poner(planilla.De("Firmaqa Secarropas"), "Control (no modificar)", "adulterada");
        planilla.Poner(planilla.De("Firmaqa Freezer"), "Id", adulterado.Id.ToString());
        await CambiarAsync(async db => (await db.Productos.SingleAsync(p => p.Id == cambiado.Id)).PrecioVenta = 1050m);

        var previa = await PaginaAsync(client, $"/Planillas/LotePrecios/{LoteDe(await SubirPreciosAsync(client, planilla.Csv(), "precios.csv"), "LotePrecios")}");
        Assert.Contains("El costo o el precio cambió después de descargar la planilla", previa);
        Assert.Contains("falta o fue modificada: descargá la planilla de nuevo.", previa);
        Assert.Contains("El Id no coincide con la columna", previa);
        Assert.Equal(1050m, (await ProductoLeidoAsync(cambiado.Id)).PrecioVenta);
        Assert.Equal(1000m, (await ProductoLeidoAsync(otroId.Id)).PrecioVenta);

        // Una planilla de otra persona no se ve ni se aplica.
        var ajena = LoteDe(await SubirPreciosAsync(client, (await BajarPreciosCsvAsync(client, "Firmaqa Freezer")).Csv(), "precios.csv"), "LotePrecios");
        await CambiarAsync(async db => (await db.ImportacionLotes.SingleAsync(l => l.Id == ajena)).Usuario = "otra.persona");
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/Planillas/LotePrecios/{ajena}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PostPreciosAsync(client, "AplicarPrecios", ajena)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PostPreciosAsync(client, "DeshacerPrecios", ajena)).StatusCode);
    }

    [Fact]
    public async Task Deshacer_SeRechazaEntera_SiUnProductoCambioDespues()
    {
        await _factory.SeedUserWithPlanillasPreciosAsync();
        var queda = await ProductoConPreciosAsync("Despuesqa Mesa", costoReal: 500m, precio: 1000m);
        var tocado = await ProductoConPreciosAsync("Despuesqa Silla", costoReal: 300m, precio: 600m);
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasPreciosUserId);
        var planilla = await BajarPreciosCsvAsync(client, "Despuesqa");
        planilla.Poner(planilla.De("Despuesqa Mesa"), PlanillaService.EncabezadoPrecioNuevo, "1100");
        planilla.Poner(planilla.De("Despuesqa Silla"), PlanillaService.EncabezadoCostoNuevo, "350");
        var lote = LoteDe(await SubirPreciosAsync(client, planilla.Csv(), "precios.csv"), "LotePrecios");
        await PostPreciosAsync(client, "AplicarPrecios", lote);
        Assert.Equal(350m, (await ProductoLeidoAsync(tocado.Id)).PrecioCompra);

        // Después de la planilla alguien cambia el costo de la silla.
        await CambiarAsync(async db => (await db.Productos.SingleAsync(p => p.Id == tocado.Id)).PrecioCompra = 360m);
        var rechazado = await PostPreciosAsync(client, "DeshacerPrecios", lote);
        Assert.Contains("No se puede deshacer: 1 producto(s) cambiaron de costo o de precio después de la planilla",
            await PaginaAsync(client, rechazado.Headers.Location!.OriginalString));
        Assert.Equal(1100m, (await ProductoLeidoAsync(queda.Id)).PrecioVenta); // no se deshace nada, ni lo que no cambió

        // Aunque vuelva al mismo importe, el cambio posterior queda en el historial: tampoco se deshace.
        await CambiarAsync(async db =>
        {
            (await db.Productos.SingleAsync(p => p.Id == tocado.Id)).PrecioCompra = 350m;
            db.PreciosHistoricos.Add(new PrecioHistorico
            {
                ProductoId = tocado.Id, PrecioCompraAnterior = 360m, PrecioCompraNuevo = 350m, PrecioVentaAnterior = 600m,
                PrecioVentaNuevo = 600m, FechaCambio = DateTime.UtcNow.AddSeconds(1), UsuarioModificacion = "otra.persona",
                MotivoCambio = "Edición del producto",
            });
        });
        var otraVez = await PostPreciosAsync(client, "DeshacerPrecios", lote);
        Assert.Contains("No se puede deshacer", await PaginaAsync(client, otraVez.Headers.Location!.OriginalString));
        Assert.Equal(1100m, (await ProductoLeidoAsync(queda.Id)).PrecioVenta);
        var filtros = PrecioService.FiltrosPlanilla(lote);
        Assert.Null(await LeerAsync(db => db.CambioPrecioEventos.Where(e => e.FiltrosJson == filtros && e.Alcance == PrecioService.AlcancePlanilla)
            .Select(e => e.RevertidoEn).SingleAsync()));
    }

    [Fact]
    public async Task Deshacer_ExigeRevertirCambioDePrecios_ComoDesdeElCatalogo()
    {
        await _factory.SeedUserWithPlanillasPreciosSinRevertirAsync();
        var producto = await ProductoConPreciosAsync("Revertirqa Mesa", costoReal: 500m, precio: 1000m);
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasPreciosSinRevertirUserId);
        var planilla = await BajarPreciosCsvAsync(client, "Revertirqa");
        planilla.Poner(planilla.De("Revertirqa Mesa"), PlanillaService.EncabezadoPrecioNuevo, "1100");
        var lote = LoteDe(await SubirPreciosAsync(client, planilla.Csv(), "precios.csv"), "LotePrecios");
        await PostPreciosAsync(client, "AplicarPrecios", lote);
        Assert.Equal(1100m, (await ProductoLeidoAsync(producto.Id)).PrecioVenta);

        // Aplica la planilla, pero deshacerla es revertir un cambio de precios: sin «Revertir cambio» no se ofrece ni se acepta.
        Assert.DoesNotContain($"/Planillas/DeshacerPrecios/{lote}", await PaginaAsync(client, $"/Planillas/LotePrecios/{lote}"));
        Assert.Equal(HttpStatusCode.Forbidden, (await PostPreciosAsync(client, "DeshacerPrecios", lote)).StatusCode);
        Assert.Equal(1100m, (await ProductoLeidoAsync(producto.Id)).PrecioVenta);
    }

    // ---- D5: con la dolarización activa ------------------------------------------------------------------------------------

    [Fact]
    public async Task ConDolarizacion_LasPlanillasDePreciosNoSeOfrecen_YElServidorLasRechaza()
    {
        await _factory.SeedUserWithPlanillasPreciosAsync();
        var producto = await ProductoConPreciosAsync("Dolarqa Aire", costoReal: 500m, precio: 1000m);
        var lista = await ListaAsync("Dolarqa Lista");
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasPreciosUserId);
        var planilla = await BajarPreciosCsvAsync(client, "Dolarqa");
        planilla.Poner(planilla.De("Dolarqa Aire"), PlanillaService.EncabezadoPrecioNuevo, "1500");
        var pendiente = LoteDe(await SubirPreciosAsync(client, planilla.Csv(), "precios.csv"), "LotePrecios");
        var token = await TokenAsync(client, "/Catalogo");
        var lotesAntes = await LeerAsync(db => db.ImportacionLotes.CountAsync());

        var antes = await FijarMonedaAsync(ModoMonetario.Dolarizado, 1000m);
        try
        {
            var pantalla = Ventana(await PaginaAsync(client, "/Catalogo?SearchTerm=Dolarqa"), "planillas-precios")!;
            Assert.Contains("Con la dolarización activa, los precios se cambian en dólares", pantalla);
            Assert.Contains("/ConfiguracionMoneda?tab=precios", pantalla);
            Assert.DoesNotContain("/Planillas/DescargarPrecios", pantalla);
            Assert.Contains("/ConfiguracionMoneda?tab=precios", await PaginaAsync(client, $"/Planillas/Lista/{lista.Id}"));

            var descarga = await client.GetAsync("/Planillas/DescargarPrecios?SearchTerm=Dolarqa&formato=Csv");
            Assert.Equal(HttpStatusCode.Redirect, descarga.StatusCode);
            Assert.Equal(HttpStatusCode.Redirect, (await client.GetAsync($"/Planillas/DescargarLista/{lista.Id}?formato=Csv")).StatusCode);

            var contenido = new MultipartFormDataContent
            {
                { new StringContent(token), "__RequestVerificationToken" },
                { new ByteArrayContent(planilla.Csv()), "archivo", "precios.csv" },
            };
            var subida = await client.PostAsync("/Planillas/SubirPrecios", contenido);
            Assert.Equal(HttpStatusCode.Redirect, subida.StatusCode);
            Assert.Equal("/Catalogo", subida.Headers.Location!.OriginalString);
            // Vuelve al listado con la ventana de precios abierta: dice por qué esta planilla no se usa.
            var rechazada = Ventana(await PaginaAsync(client, subida.Headers.Location!.OriginalString), "planillas-precios")!;
            Assert.True(SeAbreAlCargar(rechazada));
            Assert.Contains("Con la dolarización activa, los precios se cambian en dólares", rechazada);
            Assert.Equal(lotesAntes, await LeerAsync(db => db.ImportacionLotes.CountAsync()));

            Assert.DoesNotContain("Aplicar 1 cambio", await PaginaAsync(client, $"/Planillas/LotePrecios/{pendiente}"));
            var aplicar = await PostPreciosAsync(client, "AplicarPrecios", pendiente);
            Assert.Contains(PrecioService.MensajePlanillaDolarizada, await PaginaAsync(client, aplicar.Headers.Location!.OriginalString));
            Assert.Equal(1000m, (await ProductoLeidoAsync(producto.Id)).PrecioVenta);
            Assert.Equal(EstadoImportacionLote.Simulado, await LeerAsync(db => db.ImportacionLotes.Where(l => l.Id == pendiente).Select(l => l.Estado).SingleAsync()));
        }
        finally
        {
            await FijarMonedaAsync(antes.Modo, antes.Compra);
        }
    }

    // ---- PLA-002: la planilla de una lista ---------------------------------------------------------------------------------

    [Fact]
    public async Task PlanillaDeUnaLista_AgregaCambiaYQuita_PorLoteConAprobacion_YRevertirDejaTodoComoAntes()
    {
        await _factory.SeedUserWithPlanillasPreciosAsync();
        var lista = await ListaAsync("Listaqa Mayorista");
        var otra = await ListaAsync("Listaqa Otra");
        var cambia = await ProductoConPreciosAsync("Listaqa Cambia", costoReal: 700m, precio: 1000m);
        var sale = await ProductoConPreciosAsync("Listaqa Sale", costoReal: 1400m, precio: 2000m);
        var entra = await ProductoConPreciosAsync("Listaqa Entra", costoReal: 2000m, precio: 3000m);
        await PrecioEnListaAsync(cambia.Id, lista.Id, 1100m, 700m);
        await PrecioEnListaAsync(sale.Id, lista.Id, 2100m, 1400m);
        await PrecioEnListaAsync(cambia.Id, otra.Id, 1200m, 700m);
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasPreciosUserId);

        // Sin «incluir sin precio» trae solo los que tienen precio en la lista.
        var soloConPrecio = LeerCsv(await (await client.GetAsync($"/Planillas/DescargarLista/{lista.Id}?formato=Csv")).Content.ReadAsByteArrayAsync());
        Assert.Equal(PlanillaService.EncabezadosLista, soloConPrecio.Encabezado);
        Assert.Equal(["Listaqa Cambia", "Listaqa Sale"], soloConPrecio.Filas.Select(f => soloConPrecio.Valor(f, "Nombre")).ToList());
        Assert.Equal("1100,00", soloConPrecio.Valor(soloConPrecio.De("Listaqa Cambia"), "Precio actual en la lista"));

        var descarga = await client.GetAsync($"/Planillas/DescargarLista/{lista.Id}?incluirSinPrecio=true&formato=Csv");
        Assert.Equal(HttpStatusCode.OK, descarga.StatusCode);
        var planilla = LeerCsv(await descarga.Content.ReadAsByteArrayAsync());
        Assert.Equal(string.Empty, planilla.Valor(planilla.De("Listaqa Entra"), "Precio actual en la lista"));
        planilla.Poner(planilla.De("Listaqa Cambia"), PlanillaService.EncabezadoPrecioNuevo, "1150");
        planilla.Poner(planilla.De("Listaqa Sale"), PlanillaService.EncabezadoQuitar, "SI");
        planilla.Poner(planilla.De("Listaqa Entra"), PlanillaService.EncabezadoPrecioNuevo, "3300");

        var lote = LoteDe(await SubirListaAsync(client, lista.Id, planilla.Csv(), "lista.csv"), "LoteLista");
        var previa = await PaginaAsync(client, $"/Planillas/LoteLista/{lote}");
        Assert.Contains("Revisá los cambios antes de armar el lote de precios", previa);
        Assert.Contains("De los productos, 1 cambia de precio, 1 se agrega a la lista, 1 se quita de la lista.", previa);
        Assert.Contains("se quita: se vende al precio base (2000,00)", previa);
        Assert.Equal([1100m], await VigentesEnListaAsync(cambia.Id, lista.Id));

        var confirmado = await PostPlanillaAsync(client, "ConfirmarLista", lote, $"/Planillas/Lista/{lista.Id}");
        var resultado = await PaginaAsync(client, confirmado.Headers.Location!.OriginalString);
        var batchId = await LeerAsync(db => db.PriceChangeBatches.AsNoTracking()
            .Where(b => b.AlcanceJson.Contains($"\"importacionLoteId\":{lote},")).Select(b => b.Id).SingleAsync());
        Assert.Contains($"Se armó el lote de precios #{batchId}.", resultado);
        Assert.Contains($"/CambiosPrecios/Preview/{batchId}", resultado);
        Assert.True(await LeerAsync(db => db.SeguridadEventosAuditoria.AnyAsync(a =>
            a.Modulo == "precios" && a.Detalle!.Contains($"Armó el lote de precios {batchId} con la planilla {lote}") && a.Detalle.Contains("1 agregado(s), 1 quitado(s)"))));

        // El lote queda para aprobar: todavía no cambió ningún precio. Se ve en Cambios de precios con sus movimientos.
        var batch = await LeerAsync(db => db.PriceChangeBatches.AsNoTracking().Include(b => b.Items).SingleAsync(b => b.Id == batchId));
        Assert.Equal((EstadoBatch.Simulado, TipoCambio.AsignacionDirecta, 3), (batch.Estado, batch.TipoCambio, batch.Items.Count));
        Assert.Equal("testuser", batch.SolicitadoPor);
        Assert.Equal([1100m], await VigentesEnListaAsync(cambia.Id, lista.Id));
        await _factory.SeedTestUserAsync();
        using (var superAdmin = _factory.CreateClient())
        {
            var preview = await PaginaAsync(superAdmin, $"/CambiosPrecios/Preview/{batchId}");
            Assert.Contains("Se quita de la lista: se va a vender al precio base.", preview);
            Assert.Contains("Se agrega a la lista (hasta ahora se vende al precio base).", preview);
        }
        var otraVez = await PostPlanillaAsync(client, "ConfirmarLista", lote, $"/Planillas/Lista/{lista.Id}");
        Assert.Contains(PrecioService.MensajePlanillaYaUsada, await PaginaAsync(client, otraVez.Headers.Location!.OriginalString));

        using (var scope = _factory.Services.CreateScope())
        {
            var precios = scope.ServiceProvider.GetRequiredService<IPrecioService>();
            await precios.AprobarBatchAsync(batchId, "aprobador", await VersionDelLoteDePreciosAsync(batchId));
            await precios.AplicarBatchAsync(batchId, "aplicador", await VersionDelLoteDePreciosAsync(batchId));
        }

        Assert.Equal([1150m], await VigentesEnListaAsync(cambia.Id, lista.Id));
        Assert.Empty(await VigentesEnListaAsync(sale.Id, lista.Id));
        Assert.Equal([3300m], await VigentesEnListaAsync(entra.Id, lista.Id));
        Assert.Equal([1200m], await VigentesEnListaAsync(cambia.Id, otra.Id)); // la otra lista no cambia
        // D1: el quitado se vende al precio base; el agregado, al de la lista.
        var ventaSale = await PrecioDeVentaAsync(sale.Id, lista.Id);
        Assert.Equal((2000m, true), (ventaSale!.PrecioFinalConIva, ventaSale.EsFallbackProductoBase));
        Assert.Equal(3300m, (await PrecioDeVentaAsync(entra.Id, lista.Id))!.PrecioFinalConIva);
        Assert.Equal(1200m, (await PrecioDeVentaAsync(cambia.Id, otra.Id))!.PrecioFinalConIva);

        using (var scope = _factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<IPrecioService>()
                .RevertirBatchAsync(batchId, "revisor", await VersionDelLoteDePreciosAsync(batchId), "vuelta atrás");

        Assert.Equal([1100m], await VigentesEnListaAsync(cambia.Id, lista.Id));
        Assert.Equal([2100m], await VigentesEnListaAsync(sale.Id, lista.Id));
        Assert.Empty(await VigentesEnListaAsync(entra.Id, lista.Id));
        Assert.Equal([1200m], await VigentesEnListaAsync(cambia.Id, otra.Id));
        Assert.Equal(3000m, (await PrecioDeVentaAsync(entra.Id, lista.Id))!.PrecioFinalConIva);
        Assert.Equal(2100m, (await PrecioDeVentaAsync(sale.Id, lista.Id))!.PrecioFinalConIva);
    }

    [Fact]
    public async Task PlanillaDeUnaLista_ElLoteNoSeAplica_ConVigenciaFutura_NiSiElProductoCambioDespues()
    {
        await _factory.SeedUserWithPlanillasPreciosAsync();
        var lista = await ListaAsync("Vigenciaqa Lista");
        var sale = await ProductoConPreciosAsync("Vigenciaqa Sale", costoReal: 1400m, precio: 2000m);
        var entra = await ProductoConPreciosAsync("Vigenciaqa Entra", costoReal: 2000m, precio: 3000m);
        await PrecioEnListaAsync(sale.Id, lista.Id, 2100m, 1400m);
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasPreciosUserId);
        var planilla = LeerCsv(await (await client.GetAsync($"/Planillas/DescargarLista/{lista.Id}?incluirSinPrecio=true&formato=Csv"))
            .Content.ReadAsByteArrayAsync());
        planilla.Poner(planilla.De("Vigenciaqa Sale"), PlanillaService.EncabezadoQuitar, "SI");
        planilla.Poner(planilla.De("Vigenciaqa Entra"), PlanillaService.EncabezadoPrecioNuevo, "3300");
        var lote = LoteDe(await SubirListaAsync(client, lista.Id, planilla.Csv(), "vigencia.csv"), "LoteLista");
        await PostPlanillaAsync(client, "ConfirmarLista", lote, $"/Planillas/Lista/{lista.Id}");
        var batchId = await LeerAsync(db => db.PriceChangeBatches.AsNoTracking()
            .Where(b => b.AlcanceJson.Contains($"\"importacionLoteId\":{lote},")).Select(b => b.Id).SingleAsync());
        using (var scope = _factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<IPrecioService>()
                .AprobarBatchAsync(batchId, "aprobador", await VersionDelLoteDePreciosAsync(batchId));

        async Task<string?> AplicarAsync(DateTime? vigencia)
        {
            using var scope = _factory.Services.CreateScope();
            try
            {
                await scope.ServiceProvider.GetRequiredService<IPrecioService>()
                    .AplicarBatchAsync(batchId, "aplicador", await VersionDelLoteDePreciosAsync(batchId), vigencia);
                return null;
            }
            catch (InvalidOperationException ex)
            {
                return ex.Message;
            }
        }

        // Quitar rige desde que se aplica: con vigencia futura, la venta cobraría el precio base desde hoy.
        Assert.Equal(PrecioService.MensajeQuitadosConVigenciaFutura, await AplicarAsync(DateTime.UtcNow.AddDays(3)));
        Assert.Equal([2100m], await VigentesEnListaAsync(sale.Id, lista.Id));

        // El agregado toma el costo del producto de cuando se armó el lote: si cambió después, no se aplica nada.
        await CambiarAsync(async db => (await db.Productos.SingleAsync(p => p.Id == entra.Id)).PrecioCompra = 2100m);
        Assert.StartsWith(PrecioService.MensajeLoteDesactualizado, await AplicarAsync(null));
        await CambiarAsync(async db => (await db.Productos.SingleAsync(p => p.Id == entra.Id)).PrecioCompra = 2000m);

        // El quitado pasa a venderse al precio base que vio quien aprobó: si cambió después, tampoco.
        await CambiarAsync(async db => (await db.Productos.SingleAsync(p => p.Id == sale.Id)).PrecioVenta = 2500m);
        Assert.StartsWith(PrecioService.MensajeLoteDesactualizado, await AplicarAsync(null));
        Assert.Equal([2100m], await VigentesEnListaAsync(sale.Id, lista.Id));
        Assert.Empty(await VigentesEnListaAsync(entra.Id, lista.Id));
        await CambiarAsync(async db => (await db.Productos.SingleAsync(p => p.Id == sale.Id)).PrecioVenta = 2000m);

        Assert.Null(await AplicarAsync(null));
        Assert.Empty(await VigentesEnListaAsync(sale.Id, lista.Id));
        Assert.Equal([3300m], await VigentesEnListaAsync(entra.Id, lista.Id));
    }

    [Fact]
    public async Task PlanillaDeUnaLista_ConErrores_NoArmaElLote()
    {
        await _factory.SeedUserWithPlanillasPreciosAsync();
        var lista = await ListaAsync("Errorlistaqa Lista");
        var a = await ProductoConPreciosAsync("Errorlistaqa Uno", costoReal: 700m, precio: 1000m);
        var b = await ProductoConPreciosAsync("Errorlistaqa Dos", costoReal: 700m, precio: 1000m);
        var c = await ProductoConPreciosAsync("Errorlistaqa Tres", costoReal: 700m, precio: 1000m);
        await PrecioEnListaAsync(a.Id, lista.Id, 1100m, 700m);
        await PrecioEnListaAsync(b.Id, lista.Id, 1100m, 700m);
        await PrecioEnListaAsync(c.Id, lista.Id, 1100m, 700m);
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasPreciosUserId);
        var planilla = LeerCsv(await (await client.GetAsync($"/Planillas/DescargarLista/{lista.Id}?formato=Csv")).Content.ReadAsByteArrayAsync());
        planilla.Poner(planilla.De("Errorlistaqa Uno"), PlanillaService.EncabezadoPrecioNuevo, "1200,555");
        planilla.Poner(planilla.De("Errorlistaqa Dos"), PlanillaService.EncabezadoQuitar, "QUIZAS");
        planilla.Poner(planilla.De("Errorlistaqa Tres"), PlanillaService.EncabezadoQuitar, "SI");
        planilla.Poner(planilla.De("Errorlistaqa Tres"), PlanillaService.EncabezadoPrecioNuevo, "1300");

        var lote = LoteDe(await SubirListaAsync(client, lista.Id, planilla.Csv(), "lista.csv"), "LoteLista");
        var previa = await PaginaAsync(client, $"/Planillas/LoteLista/{lote}");
        Assert.Contains("Precio nuevo: tiene más de 2 decimales", previa);
        Assert.Contains("Quitar de la lista: escribí SI o NO.", previa);
        Assert.Contains("Si lo quitás de la lista, dejá vacío «Precio nuevo».", previa);
        Assert.DoesNotContain("Armar el lote de precios</", previa);

        var forzado = await PostPlanillaAsync(client, "ConfirmarLista", lote, $"/Planillas/Lista/{lista.Id}");
        Assert.Contains("3 filas tienen errores. La planilla va toda junta o nada", await PaginaAsync(client, forzado.Headers.Location!.OriginalString));
        Assert.False(await LeerAsync(db => db.PriceChangeBatches.AnyAsync(x => x.AlcanceJson.Contains($"\"importacionLoteId\":{lote},"))));

        // La planilla de precios de productos no se confunde con la de una lista.
        var deProductos = await SubirPreciosAsync(client, planilla.Csv(), "lista.csv");
        Assert.Contains("Esta planilla es la de una lista de precios", await PaginaAsync(client, deProductos.Headers.Location!.OriginalString));

        var descartado = await PostPlanillaAsync(client, "DescartarLista", lote, $"/Planillas/Lista/{lista.Id}");
        Assert.Equal($"/Planillas/Lista/{lista.Id}", descartado.Headers.Location!.OriginalString);
        Assert.Equal(EstadoImportacionLote.Descartado, await LeerAsync(db => db.ImportacionLotes.Where(l => l.Id == lote).Select(l => l.Estado).SingleAsync()));
    }
}
