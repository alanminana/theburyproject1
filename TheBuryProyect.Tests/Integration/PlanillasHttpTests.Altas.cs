using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Planillas;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// PLA-003 y PLA-004 por HTTP real (datos sintéticos): la planilla de altas se baja vacía con instrucciones y listas válidas, la
/// vista previa no crea nada y dice qué fila y qué columna no pasan, «Aplicar» crea todo junto o nada y una sola vez, subirla dos
/// veces no duplica (Excel y CSV), el proveedor exige CUIT real (Q-15), deshacer las altas da de baja todo o nada según el uso
/// (Q-14) y deshacer «Cambiar datos» vuelve los datos de antes salvo que una fila haya cambiado después (Q-36). Cada acción respeta
/// los permisos del maestro («importar», «Crear» y, para deshacer altas, «Eliminar»).
/// </summary>
public partial class PlanillasHttpTests
{
    // ---- Planillas de altas ----------------------------------------------------------------------------------------------

    /// <summary>Una fila de la planilla de altas, con los valores por clave de columna (las demás vacías).</summary>
    private static string[] FilaAlta(EntidadMaestra entidad, params (string Clave, string Valor)[] valores)
    {
        var columnas = AltasPlanilla.Columnas(entidad);
        var fila = Enumerable.Repeat(string.Empty, columnas.Count).ToArray();
        foreach (var (clave, valor) in valores)
            fila[columnas.Select((c, i) => (c.Clave, i)).Single(p => p.Clave == clave).i] = valor;
        return fila;
    }

    private static byte[] CsvAlta(EntidadMaestra entidad, IEnumerable<string[]> filas, bool conCorregir = false)
    {
        var encabezado = AltasPlanilla.Encabezados(entidad).ToList();
        if (conCorregir)
            encabezado.Add(AltasPlanilla.EncabezadoCorregir);
        return CsvErp.ConBom(string.Concat(new[] { encabezado.ToArray() }.Concat(filas.Select(f => conCorregir ? [.. f, "lo de antes"] : f))
            .Select(f => string.Join(CsvErp.Separador, f.Select(CsvErp.Celda)) + "\r\n")));
    }

    private static async Task<HttpResponseMessage> SubirAltaAsync(
        HttpClient client, EntidadMaestra entidad, byte[] archivo, string nombre, string? token = null)
    {
        var contenido = new MultipartFormDataContent
        {
            { new StringContent(token ?? await TokenAsync(client, $"/Planillas?entidad={entidad}")), "__RequestVerificationToken" },
            { new StringContent(entidad.ToString()), "entidad" },
        };
        var parte = new ByteArrayContent(archivo);
        parte.Headers.ContentType = new MediaTypeHeaderValue(nombre.EndsWith(".xlsx") ? EscritorPlanilla.TipoExcel : "text/csv");
        contenido.Add(parte, "archivo", nombre);
        return await client.PostAsync("/Planillas/SubirAlta", contenido);
    }

    private static int LoteAltaDe(HttpResponseMessage subida)
    {
        Assert.Equal(HttpStatusCode.Redirect, subida.StatusCode);
        var match = Regex.Match(subida.Headers.Location!.OriginalString, @"/Planillas/LoteAlta/(\d+)$");
        Assert.True(match.Success, $"La subida no llevó a la vista previa de altas: {subida.Headers.Location}");
        return int.Parse(match.Groups[1].Value);
    }

    /// <summary>Sube la planilla, la aplica y devuelve el lote (falla si no se creó todo).</summary>
    private async Task<int> CrearConPlanillaAsync(HttpClient client, EntidadMaestra entidad, params string[][] filas)
    {
        var lote = LoteAltaDe(await SubirAltaAsync(client, entidad, CsvAlta(entidad, filas), "altas.csv"));
        var aplicado = await PostAsync(client, "AplicarAlta", lote, entidad);
        Assert.Equal(HttpStatusCode.Redirect, aplicado.StatusCode);
        Assert.Equal(EstadoImportacionLote.Aplicado, await EstadoDelLoteAsync(lote));
        return lote;
    }

    private Task<EstadoImportacionLote> EstadoDelLoteAsync(int lote) =>
        LeerAsync(db => db.ImportacionLotes.Where(l => l.Id == lote).Select(l => l.Estado).SingleAsync());

    private Task<List<int>> CreadosAsync(int lote) =>
        LeerAsync(db => db.ImportacionLoteItems.Where(i => i.ImportacionLoteId == lote && i.Aplicado).OrderBy(i => i.Fila)
            .Select(i => i.EntidadId!.Value).ToListAsync());

    private static string Documento() => (41_000_000 + Interlocked.Increment(ref _seq)).ToString();

    private static string Codigo(string prefijo) => prefijo + Interlocked.Increment(ref _seq);

    /// <summary>Un CUIT de persona jurídica con el dígito verificador correcto.</summary>
    private static string CuitValido()
    {
        int[] pesos = [5, 4, 3, 2, 7, 6, 5, 4, 3, 2];
        while (true)
        {
            var cuerpo = "30" + (70_000_000 + Interlocked.Increment(ref _seq)).ToString("D8");
            var resto = 11 - cuerpo.Select((c, i) => (c - '0') * pesos[i]).Sum() % 11;
            if (resto == 10)
                continue;
            return cuerpo + (resto == 11 ? 0 : resto);
        }
    }

    private static string[] ClienteAlta(string documento, string nombre) => FilaAlta(EntidadMaestra.Cliente,
        ("TipoDocumento", "DNI"), ("NumeroDocumento", documento), ("Apellido", "Altaqa"), ("Nombre", nombre),
        ("Domicilio", "Calle 2 200"), ("CondicionIva", CondicionesIva.Texto(CondicionIvaCliente.ConsumidorFinal)));

    // ---- PLA-003 -----------------------------------------------------------------------------------------------------

    [Fact]
    public async Task AltaDeClientes_ConLaPlantillaVacia_CreaUnaSolaVez_YSubirlaDosVecesNoDuplica_EnExcelYEnCsv()
    {
        await _factory.SeedUserWithPlanillasAltasAsync();
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasAltasUserId);
        Assert.Contains("Dar de alta con una planilla", await PaginaAsync(client, "/Planillas?entidad=Cliente"));

        // La plantilla vacía: los datos, sus instrucciones y las listas válidas salen de la misma definición.
        var descarga = await client.GetAsync("/Planillas/DescargarAlta?entidad=Cliente");
        Assert.Equal(HttpStatusCode.OK, descarga.StatusCode);
        Assert.Equal(EscritorPlanilla.TipoExcel, descarga.Content.Headers.ContentType?.MediaType);
        var (uno, dos) = (Documento(), Documento());
        byte[] excel;
        using (var libro = new XLWorkbook(new MemoryStream(await descarga.Content.ReadAsByteArrayAsync())))
        {
            Assert.Contains(EscritorPlanilla.HojaInstrucciones, libro.Worksheets.Select(h => h.Name));
            Assert.Contains(EscritorPlanilla.HojaListas, libro.Worksheets.Select(h => h.Name));
            var hoja = libro.Worksheet(LectorPlanilla.HojaDatos);
            Assert.Equal(AltasPlanilla.Encabezados(EntidadMaestra.Cliente), hoja.Row(1).CellsUsed().Select(c => c.GetString()).ToList());
            Assert.False(hoja.RowsUsed().Skip(1).Any(), "La plantilla de altas se baja vacía.");
            foreach (var (fila, valores) in new[] { (2, ClienteAlta(uno, "Uno")), (3, ClienteAlta(dos, "Dos")) })
                for (var c = 0; c < valores.Length; c++)
                    if (valores[c].Length > 0)
                        hoja.Cell(fila, c + 1).Value = valores[c];
            using var salida = new MemoryStream();
            libro.SaveAs(salida);
            excel = salida.ToArray();
        }
        Task<int> AltaqaAsync() => LeerAsync(db => db.Clientes.CountAsync(c => c.NumeroDocumento == uno || c.NumeroDocumento == dos));

        var lote = LoteAltaDe(await SubirAltaAsync(client, EntidadMaestra.Cliente, excel, "clientes-nuevos.xlsx"));
        var previa = await PaginaAsync(client, $"/Planillas/LoteAlta/{lote}");
        Assert.Contains("Revisá lo que se va a crear", previa);
        Assert.Contains("Crear 2 clientes", previa);
        Assert.Equal(0, await AltaqaAsync()); // la vista previa no crea nada

        var aplicado = await PostAsync(client, "AplicarAlta", lote, EntidadMaestra.Cliente);
        Assert.Equal(HttpStatusCode.Redirect, aplicado.StatusCode);
        Assert.Contains("Se crearon 2 clientes.", await PaginaAsync(client, aplicado.Headers.Location!.OriginalString));
        Assert.Equal(2, await AltaqaAsync());
        var registrado = await LeerAsync(db => db.ImportacionLotes.SingleAsync(l => l.Id == lote));
        Assert.Equal(TipoImportacionLote.Alta, registrado.Tipo);
        Assert.Equal(EstadoImportacionLote.Aplicado, registrado.Estado);
        Assert.Equal(2, registrado.Creados);
        Assert.Equal(2, (await CreadosAsync(lote)).Count);

        // Aplicar dos veces no repite.
        var otraVez = await PostAsync(client, "AplicarAlta", lote, EntidadMaestra.Cliente);
        Assert.Contains(PrecioService.MensajePlanillaYaUsada, await PaginaAsync(client, otraVez.Headers.Location!.OriginalString));
        Assert.Equal(2, await AltaqaAsync());

        // Subir el mismo archivo otra vez: cada fila es un conflicto y no se crea nada (Excel y CSV, la misma lectura).
        foreach (var (archivo, nombre) in new[] { (excel, "clientes-nuevos.xlsx"), (CsvAlta(EntidadMaestra.Cliente, [ClienteAlta(uno, "Uno"), ClienteAlta(dos, "Dos")]), "clientes-nuevos.csv") })
        {
            var repetida = LoteAltaDe(await SubirAltaAsync(client, EntidadMaestra.Cliente, archivo, nombre));
            var pagina = await PaginaAsync(client, $"/Planillas/LoteAlta/{repetida}");
            Assert.Equal(2, Regex.Matches(pagina, "Ya existe un cliente con ese tipo y número de documento").Count);
            Assert.DoesNotContain("Crear 2 clientes", pagina);
            var rechazada = await PostAsync(client, "AplicarAlta", repetida, EntidadMaestra.Cliente);
            Assert.Contains("2 filas no se pueden crear", await PaginaAsync(client, rechazada.Headers.Location!.OriginalString));
            Assert.Equal(EstadoImportacionLote.Simulado, await EstadoDelLoteAsync(repetida));
        }
        Assert.Equal(2, await AltaqaAsync());

        // En CSV también se crea, una sola vez.
        var tres = Documento();
        var csv = CsvAlta(EntidadMaestra.Cliente, [ClienteAlta(tres, "Tres")]);
        await CrearConPlanillaAsync(client, EntidadMaestra.Cliente, ClienteAlta(tres, "Tres"));
        var deNuevo = LoteAltaDe(await SubirAltaAsync(client, EntidadMaestra.Cliente, csv, "uno-mas.csv"));
        Assert.Contains("Ya existe un cliente con ese tipo y número de documento", await PaginaAsync(client, $"/Planillas/LoteAlta/{deNuevo}"));
        Assert.Equal(1, await LeerAsync(db => db.Clientes.CountAsync(c => c.NumeroDocumento == tres)));

        // La planilla aparece en «Tus planillas anteriores».
        var planillas = await PaginaAsync(client, "/Planillas?entidad=Cliente");
        Assert.Contains("2 creados", planillas);
        Assert.Contains($"/Planillas/LoteAlta/{lote}", planillas);
    }

    [Fact]
    public async Task AltaDeProveedores_ExigeUnCuitReal_YSinCuitRealNoSeCreaNinguno()
    {
        await _factory.SeedUserWithPlanillasAltasAsync();
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasAltasUserId);
        var valido = CuitValido();
        var malVerificador = valido[..10] + (char)('0' + (valido[10] - '0' + 1) % 10);
        string[] Fila(string cuit, string razon) => FilaAlta(EntidadMaestra.Proveedor, ("Cuit", cuit), ("RazonSocial", razon));
        var filas = new[]
        {
            Fila("", "Cuitqa Vacio SRL"),
            Fila(ValoresProvisionales.CuitProveedor, "Cuitqa Provisional SRL"),
            Fila(malVerificador, "Cuitqa Verificador SRL"),
            Fila(valido[..2] + "-" + valido[2..10] + "-" + valido[10..], "Cuitqa Valido SRL"),
        };

        var lote = LoteAltaDe(await SubirAltaAsync(client, EntidadMaestra.Proveedor, CsvAlta(EntidadMaestra.Proveedor, filas), "proveedores.csv"));
        var previa = await PaginaAsync(client, $"/Planillas/LoteAlta/{lote}");
        Assert.Contains("Es obligatoria.", previa);
        Assert.Contains("Es el CUIT provisional: en la planilla el CUIT tiene que ser real.", previa);
        Assert.Contains("No es un CUIT válido: revisá los números y el dígito verificador.", previa);
        Assert.DoesNotContain("Crear 1 proveedor", previa);

        var rechazada = await PostAsync(client, "AplicarAlta", lote, EntidadMaestra.Proveedor);
        Assert.Contains("3 filas no se pueden crear", await PaginaAsync(client, rechazada.Headers.Location!.OriginalString));
        Assert.Equal(0, await LeerAsync(db => db.Proveedores.CountAsync(p => p.RazonSocial.StartsWith("Cuitqa"))));

        // Corregidas (solo la válida), se crea con el CUIT sin guiones.
        await CrearConPlanillaAsync(client, EntidadMaestra.Proveedor, filas[3]);
        Assert.Equal(valido, await LeerAsync(db => db.Proveedores.Where(p => p.RazonSocial == "Cuitqa Valido SRL").Select(p => p.Cuit).SingleAsync()));
    }

    [Fact]
    public async Task AltaDeCategorias_UnaFilaConErrorNoCreaNinguna_SeBajaParaCorregir_YCorregidaSeCreaYSeDeshace()
    {
        await _factory.SeedUserWithPlanillasAltasAsync();
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasAltasUserId);
        var (principal, sub, otra) = (Codigo("CQA"), Codigo("CQB"), Codigo("CQC"));
        string[] Fila(string codigo, string padre) => FilaAlta(EntidadMaestra.Categoria, ("Codigo", codigo), ("Nombre", "Cat " + codigo), ("Padre", padre));
        Task<int> CreadasAsync() => LeerAsync(db => db.Categorias.IgnoreQueryFilters().CountAsync(c => c.Codigo == principal || c.Codigo == sub || c.Codigo == otra));

        var conError = LoteAltaDe(await SubirAltaAsync(client, EntidadMaestra.Categoria,
            CsvAlta(EntidadMaestra.Categoria, [Fila(principal, ""), Fila(sub, principal), Fila(otra, "NOEXISTEQA")]), "categorias.csv"));
        var previa = await PaginaAsync(client, $"/Planillas/LoteAlta/{conError}");
        Assert.Contains("Categoría padre (código):", previa);
        Assert.Contains("No hay una categoría principal con el código «NOEXISTEQA», ni en el ERP ni en esta planilla.", previa);
        Assert.Contains("una fila no se puede crear", previa);
        var rechazada = await PostAsync(client, "AplicarAlta", conError, EntidadMaestra.Categoria);
        Assert.Contains("Una fila no se puede crear", await PaginaAsync(client, rechazada.Headers.Location!.OriginalString));
        Assert.Equal(0, await CreadasAsync());

        // Las filas para corregir: las columnas de la planilla y qué corregir al final.
        var errores = await client.GetAsync($"/Planillas/ErroresAlta/{conError}?formato=Csv");
        Assert.Equal(HttpStatusCode.OK, errores.StatusCode);
        var paraCorregir = LeerCsv(await errores.Content.ReadAsByteArrayAsync());
        Assert.Equal([.. AltasPlanilla.Encabezados(EntidadMaestra.Categoria), AltasPlanilla.EncabezadoCorregir], paraCorregir.Encabezado);
        var fila = Assert.Single(paraCorregir.Filas);
        Assert.Equal(otra, paraCorregir.Valor(fila, "Código"));
        Assert.Contains("NOEXISTEQA", paraCorregir.Valor(fila, AltasPlanilla.EncabezadoCorregir));

        // Corregida y con la columna «Qué hay que corregir» todavía puesta (no se lee): se crean las tres, las hijas bajo la principal.
        var corregida = LoteAltaDe(await SubirAltaAsync(client, EntidadMaestra.Categoria,
            CsvAlta(EntidadMaestra.Categoria, [Fila(principal, ""), Fila(sub, principal), Fila(otra, principal)], conCorregir: true), "categorias.csv"));
        Assert.Contains("Crear 3 categorías", await PaginaAsync(client, $"/Planillas/LoteAlta/{corregida}"));
        Assert.Equal(HttpStatusCode.Redirect, (await PostAsync(client, "AplicarAlta", corregida, EntidadMaestra.Categoria)).StatusCode);
        var categorias = await LeerAsync(db => db.Categorias.Where(c => c.Codigo == principal || c.Codigo == sub || c.Codigo == otra).ToDictionaryAsync(c => c.Codigo));
        Assert.Equal(3, categorias.Count);
        Assert.Null(categorias[principal].ParentId);
        Assert.Equal(categorias[principal].Id, categorias[sub].ParentId);
        Assert.Equal(categorias[principal].Id, categorias[otra].ParentId);

        // Sin uso: deshacer da de baja las tres (las hijas no cuentan como uso de su principal), una sola vez.
        var pagina = await PaginaAsync(client, $"/Planillas/LoteAlta/{corregida}");
        Assert.Contains("Deshacer la planilla", pagina);
        var deshecha = await PostAsync(client, "DeshacerAlta", corregida, EntidadMaestra.Categoria);
        var resultado = await PaginaAsync(client, deshecha.Headers.Location!.OriginalString);
        Assert.Contains("Se deshizo la planilla: se dio de baja lo que había creado (3 categorías).", resultado);
        Assert.Contains("Deshecha", resultado);
        Assert.Equal(EstadoImportacionLote.Deshecho, await EstadoDelLoteAsync(corregida));
        Assert.True(await LeerAsync(db => db.Categorias.IgnoreQueryFilters().Where(c => c.Codigo == principal || c.Codigo == sub || c.Codigo == otra).AllAsync(c => c.IsDeleted)));
        var otraVez = await PostAsync(client, "DeshacerAlta", corregida, EntidadMaestra.Categoria);
        Assert.Contains("Esta planilla ya se deshizo.", await PaginaAsync(client, otraVez.Headers.Location!.OriginalString));
    }

    [Fact]
    public async Task DeshacerAltas_ConUso_NoDaDeBajaNinguna_YListaLasFilas_ProductosClientesProveedoresYMarcas()
    {
        await _factory.SeedUserWithPlanillasAltasAsync();
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasAltasUserId);

        // Marcas y categoría por planilla; después, productos por planilla que las usan.
        var (marcaUsada, marcaLibre, categoria) = (Codigo("MQA"), Codigo("MQB"), Codigo("CQD"));
        var loteMarcas = await CrearConPlanillaAsync(client, EntidadMaestra.Marca,
            FilaAlta(EntidadMaestra.Marca, ("Codigo", marcaUsada), ("Nombre", "Marca " + marcaUsada)),
            FilaAlta(EntidadMaestra.Marca, ("Codigo", marcaLibre), ("Nombre", "Marca " + marcaLibre)));
        var loteCategoria = await CrearConPlanillaAsync(client, EntidadMaestra.Categoria,
            FilaAlta(EntidadMaestra.Categoria, ("Codigo", categoria), ("Nombre", "Cat " + categoria)));
        var (conMovimiento, conVenta) = (Codigo("PQA"), Codigo("PQB"));
        string[] Producto(string codigo) => FilaAlta(EntidadMaestra.Producto, ("Codigo", codigo), ("Nombre", "Producto " + codigo),
            ("Categoria", categoria), ("Marca", marcaUsada), ("Alicuota", "IVA_21"), ("CostoConIva", "800"), ("PrecioVenta", "1500,50"));
        var loteProductos = await CrearConPlanillaAsync(client, EntidadMaestra.Producto, Producto(conMovimiento), Producto(conVenta));
        var productos = await CreadosAsync(loteProductos);
        var nuevo = await LeerAsync(db => db.Productos.AsNoTracking().SingleAsync(p => p.Id == productos[1]));
        Assert.Equal(1500.50m, nuevo.PrecioVenta);
        Assert.Equal(800m, nuevo.PrecioCompra);
        Assert.Equal(0m, nuevo.StockActual); // D4: sin stock

        var documento = Documento();
        var loteClientes = await CrearConPlanillaAsync(client, EntidadMaestra.Cliente, ClienteAlta(documento, "Conventa"), ClienteAlta(Documento(), "Sinventa"));
        var clientes = await CreadosAsync(loteClientes);
        var loteProveedor = await CrearConPlanillaAsync(client, EntidadMaestra.Proveedor,
            FilaAlta(EntidadMaestra.Proveedor, ("Cuit", CuitValido()), ("RazonSocial", "Usoqa Con OC SRL")));
        var proveedor = Assert.Single(await CreadosAsync(loteProveedor));

        // El uso: un movimiento de stock, una venta (de un cliente y un producto de las planillas) y una orden de compra.
        await CambiarAsync(async db =>
        {
            db.Set<MovimientoStock>().Add(new MovimientoStock { ProductoId = productos[0], Tipo = TipoMovimiento.Entrada, Cantidad = 5m, Motivo = "Recepción de test" });
            var venta = new Venta
            {
                ClienteId = clientes[0], Numero = Codigo("VQA-"), Estado = EstadoVenta.Presupuesto, TipoPago = TipoPago.MercadoPago, Total = 1500m,
                RequiereAutorizacion = false, EstadoAutorizacion = EstadoAutorizacionVenta.NoRequiere,
            };
            db.Ventas.Add(venta);
            await db.SaveChangesAsync();
            db.VentaDetalles.Add(new VentaDetalle { VentaId = venta.Id, ProductoId = productos[1], Cantidad = 1, PrecioUnitario = 1500m, Subtotal = 1500m });
            db.OrdenesCompra.Add(new OrdenCompra { Numero = Codigo("OCQA-"), ProveedorId = proveedor, Estado = EstadoOrdenCompra.Borrador, FechaEmision = DateTime.UtcNow, Total = 0m });
        });

        async Task RechazadaAsync(int lote, EntidadMaestra entidad, params string[] motivos)
        {
            var respuesta = await PostAsync(client, "DeshacerAlta", lote, entidad);
            var pagina = await PaginaAsync(client, respuesta.Headers.Location!.OriginalString);
            Assert.Contains("No se deshizo", pagina);
            Assert.Contains("No se pudo deshacer", pagina);
            foreach (var motivo in motivos)
                Assert.Contains(motivo, pagina);
            Assert.Equal(EstadoImportacionLote.Aplicado, await EstadoDelLoteAsync(lote));
        }

        await RechazadaAsync(loteProductos, EntidadMaestra.Producto, "Fila 2: Ya se usó: tiene movimientos de stock.", "Fila 3: Ya se usó: tiene ventas.");
        await RechazadaAsync(loteClientes, EntidadMaestra.Cliente, "Fila 2: Ya se usó: tiene ventas.");
        await RechazadaAsync(loteProveedor, EntidadMaestra.Proveedor, "Fila 2: Ya se usó: tiene órdenes de compra.");
        await RechazadaAsync(loteMarcas, EntidadMaestra.Marca, "Fila 2: Ya se usó: tiene productos.");
        await RechazadaAsync(loteCategoria, EntidadMaestra.Categoria, "Fila 2: Ya se usó: tiene productos.");

        // Todo o nada: ni el cliente sin venta ni la marca sin productos se dieron de baja.
        Assert.False(await LeerAsync(db => db.Clientes.IgnoreQueryFilters().Where(c => clientes.Contains(c.Id)).AnyAsync(c => c.IsDeleted)));
        Assert.False(await LeerAsync(db => db.Marcas.IgnoreQueryFilters().Where(m => m.Codigo == marcaUsada || m.Codigo == marcaLibre).AnyAsync(m => m.IsDeleted)));
        Assert.False(await LeerAsync(db => db.Productos.IgnoreQueryFilters().Where(p => productos.Contains(p.Id)).AnyAsync(p => p.IsDeleted)));
        Assert.False(await LeerAsync(db => db.Proveedores.IgnoreQueryFilters().AnyAsync(p => p.Id == proveedor && p.IsDeleted)));
    }

    [Fact]
    public async Task DeshacerAltas_DeUnProductoDadoDeBaja_YaNoFrenaASuCategoria()
    {
        await _factory.SeedUserWithPlanillasAltasAsync();
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasAltasUserId);
        var (categoria, marca, codigo) = (Codigo("CQE"), Codigo("MQE"), Codigo("PQE"));
        var loteCategoria = await CrearConPlanillaAsync(client, EntidadMaestra.Categoria, FilaAlta(EntidadMaestra.Categoria, ("Codigo", categoria), ("Nombre", "Cat " + categoria)));
        await CrearConPlanillaAsync(client, EntidadMaestra.Marca, FilaAlta(EntidadMaestra.Marca, ("Codigo", marca), ("Nombre", "Marca " + marca)));
        var loteProducto = await CrearConPlanillaAsync(client, EntidadMaestra.Producto, FilaAlta(EntidadMaestra.Producto, ("Codigo", codigo),
            ("Nombre", "Producto " + codigo), ("Categoria", categoria), ("Marca", marca), ("Alicuota", "IVA_10_5"), ("PrecioVenta", "100")));

        // El producto nace sin stock y el sistema le genera la alerta de agotado: no es un uso y no frena el deshacer.
        var productoId = Assert.Single(await CreadosAsync(loteProducto));
        await CambiarAsync(async db => db.AlertasStock.Add(new AlertaStock
        {
            ProductoId = productoId, Tipo = TipoAlertaStock.StockAgotado, Prioridad = PrioridadAlerta.Critica, Estado = EstadoAlerta.Pendiente,
            Mensaje = "Agotado", StockActual = 0, StockMinimo = 0, FechaAlerta = DateTime.UtcNow, NotificacionUrgente = true,
        }));

        // Primero lo último: deshecho el producto (sin uso), la categoría ya no tiene productos y se deshace.
        Assert.Contains("Se deshizo la planilla", await PaginaAsync(client, (await PostAsync(client, "DeshacerAlta", loteProducto, EntidadMaestra.Producto)).Headers.Location!.OriginalString));
        Assert.Contains("Se deshizo la planilla", await PaginaAsync(client, (await PostAsync(client, "DeshacerAlta", loteCategoria, EntidadMaestra.Categoria)).Headers.Location!.OriginalString));
        Assert.True(await LeerAsync(db => db.Productos.IgnoreQueryFilters().Where(p => p.Codigo == codigo).Select(p => p.IsDeleted).SingleAsync()));
        Assert.True(await LeerAsync(db => db.Categorias.IgnoreQueryFilters().Where(c => c.Codigo == categoria).Select(c => c.IsDeleted).SingleAsync()));
    }

    [Fact]
    public async Task AltasPorPlanilla_ExigenImportarYCrear_YDeshacerlasExigeEliminar()
    {
        await _factory.SeedUserWithPlanillasAltasSinImportarAsync();
        await _factory.SeedUserWithPlanillasAltasSinCrearAsync();
        await _factory.SeedUserWithPlanillasAltasSinBorrarAsync();
        await _factory.SeedUserWithPlanillasAltasAsync();
        await _factory.SeedUserWithPlanillasCambiarAsync();
        var csv = CsvAlta(EntidadMaestra.Cliente, [ClienteAlta(Documento(), "Permisoqa")]);

        // Crea clientes por su pantalla, sin «importar»: no entra, no baja la plantilla ni sube.
        using (var sinImportar = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasAltasSinImportarUserId))
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await sinImportar.GetAsync("/Planillas?entidad=Cliente")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await sinImportar.GetAsync("/Planillas/DescargarAlta?entidad=Cliente")).StatusCode);
            var subida = await SubirAltaAsync(sinImportar, EntidadMaestra.Cliente, csv, "altas.csv", await TokenAsync(sinImportar, "/Cliente"));
            Assert.Equal(HttpStatusCode.Forbidden, subida.StatusCode);
        }

        // «importar» sin «Crear»: cambia datos por planilla, pero no ve ni usa la de altas.
        using (var sinCrear = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasAltasSinCrearUserId))
        {
            var pantalla = await PaginaAsync(sinCrear, "/Planillas?entidad=Cliente");
            Assert.Contains("Cambiar datos con una planilla", pantalla);
            Assert.DoesNotContain("Dar de alta con una planilla", pantalla);
            Assert.DoesNotContain("/Planillas/DescargarAlta", pantalla);
            Assert.Equal(HttpStatusCode.Forbidden, (await sinCrear.GetAsync("/Planillas/DescargarAlta?entidad=Cliente")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await SubirAltaAsync(sinCrear, EntidadMaestra.Cliente, csv, "altas.csv")).StatusCode);
        }
        using (var cambiar = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasCambiarUserId))
            Assert.DoesNotContain("Dar de alta con una planilla", await PaginaAsync(cambiar, "/Planillas?entidad=Proveedor"));

        // Sin «Eliminar»: da de alta, pero no se le ofrece deshacer ni lo puede forzar.
        using var sinBorrar = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasAltasSinBorrarUserId);
        var pantallaSinBorrar = await PaginaAsync(sinBorrar, "/Planillas?entidad=Cliente");
        Assert.Contains("Dar de alta con una planilla", pantallaSinBorrar);
        Assert.DoesNotContain("Cambiar datos con una planilla", pantallaSinBorrar);
        Assert.DoesNotContain("Bajar la lista", pantallaSinBorrar);
        var lote = await CrearConPlanillaAsync(sinBorrar, EntidadMaestra.Cliente, ClienteAlta(Documento(), "Sinborrar"));
        Assert.DoesNotContain("Deshacer la planilla", await PaginaAsync(sinBorrar, $"/Planillas/LoteAlta/{lote}"));
        Assert.Equal(HttpStatusCode.Forbidden, (await PostAsync(sinBorrar, "DeshacerAlta", lote, EntidadMaestra.Cliente)).StatusCode);
        Assert.Equal(EstadoImportacionLote.Aplicado, await EstadoDelLoteAsync(lote));

        // La planilla es de quien la subió (por su nombre de usuario; en estas pruebas todos se llaman igual): la de otra persona no
        // se ve, no se aplica, no se descarta ni se deshace.
        using var todo = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasAltasUserId);
        var pendiente = LoteAltaDe(await SubirAltaAsync(todo, EntidadMaestra.Cliente, csv, "altas.csv"));
        await CambiarAsync(async db =>
        {
            foreach (var ajeno in await db.ImportacionLotes.Where(l => l.Id == lote || l.Id == pendiente).ToListAsync())
                ajeno.Usuario = "otra.persona";
        });
        Assert.Equal(HttpStatusCode.NotFound, (await todo.GetAsync($"/Planillas/LoteAlta/{lote}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await todo.GetAsync($"/Planillas/ErroresAlta/{pendiente}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(todo, "AplicarAlta", pendiente, EntidadMaestra.Cliente)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(todo, "DescartarAlta", pendiente, EntidadMaestra.Cliente)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(todo, "DeshacerAlta", lote, EntidadMaestra.Cliente)).StatusCode);
        Assert.Equal(EstadoImportacionLote.Simulado, await EstadoDelLoteAsync(pendiente));
        Assert.Equal(EstadoImportacionLote.Aplicado, await EstadoDelLoteAsync(lote));

        // Categorías y marcas: con el «importar» de Productos y su «Crear».
        Assert.Contains("Dar de alta con una planilla", await PaginaAsync(todo, "/Planillas?entidad=Marca"));
        Assert.Equal(HttpStatusCode.Forbidden, (await sinBorrar.GetAsync("/Planillas/DescargarAlta?entidad=Marca")).StatusCode);
    }

    [Fact]
    public async Task ConDolarizacion_LosProductosNoSeDanDeAltaPorPlanilla()
    {
        await _factory.SeedUserWithPlanillasAltasAsync();
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasAltasUserId);
        var token = await TokenAsync(client, "/Planillas?entidad=Producto");
        var antes = await FijarMonedaAsync(ModoMonetario.Dolarizado, 1000m);
        try
        {
            var pantalla = await PaginaAsync(client, "/Planillas?entidad=Producto");
            Assert.Contains(PlanillaService.MensajeAltaProductosDolarizada, pantalla);
            Assert.DoesNotContain("/Planillas/DescargarAlta", pantalla);
            var csv = CsvAlta(EntidadMaestra.Producto, [FilaAlta(EntidadMaestra.Producto, ("Codigo", Codigo("PQD")), ("Nombre", "Dolarqa"))]);
            var subida = await SubirAltaAsync(client, EntidadMaestra.Producto, csv, "productos.csv", token);
            Assert.Equal(HttpStatusCode.Redirect, subida.StatusCode);
            Assert.Contains(PlanillaService.MensajeAltaProductosDolarizada, await PaginaAsync(client, subida.Headers.Location!.OriginalString));
            // Las demás planillas de altas siguen.
            Assert.Contains("/Planillas/DescargarAlta", await PaginaAsync(client, "/Planillas?entidad=Marca"));
        }
        finally
        {
            await FijarMonedaAsync(antes.Modo, antes.Compra);
        }
    }

    // ---- PLA-004: deshacer «Cambiar datos» (Q-36) ----------------------------------------------------------------------------

    [Fact]
    public async Task DeshacerCambiarDatos_VuelveLosDatosDeAntes_YSiUnaFilaCambioDespuesNoVuelveNinguna()
    {
        await _factory.SeedUserWithPlanillasCambiarAsync();
        var a = await ClienteAsync("Undoqa Alfa");
        var b = await ClienteAsync("Undoqa Beta");
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasCambiarUserId);

        var planilla = LeerCsv(await (await client.GetAsync("/Planillas/Descargar?entidad=Cliente&SearchTerm=Undoqa&formato=Csv")).Content.ReadAsByteArrayAsync());
        planilla.Poner(planilla.De("Undoqa Alfa"), "Localidad", "Lobos");
        planilla.Poner(planilla.De("Undoqa Beta"), "Localidad", "Lobos");
        planilla.Poner(planilla.De("Undoqa Beta"), "Email", "beta@example.com");
        var lote = LoteDe(await SubirAsync(client, EntidadMaestra.Cliente, planilla.Csv(), "clientes.csv"));
        Assert.Equal(HttpStatusCode.Redirect, (await PostAsync(client, "Aplicar", lote, EntidadMaestra.Cliente)).StatusCode);
        Assert.Contains("Deshacer la planilla", await PaginaAsync(client, $"/Planillas/Lote/{lote}"));
        Task<Cliente> LeidoAsync(int id) => LeerAsync(db => db.Clientes.AsNoTracking().SingleAsync(c => c.Id == id));
        Assert.Equal("beta@example.com", (await LeidoAsync(b.Id)).Email);

        // Alguien cambió una fila después: no vuelve ninguna y se lista cuál lo impide.
        await CambiarAsync(async db => (await db.Clientes.SingleAsync(c => c.Id == a.Id)).Localidad = "Navarro");
        var rechazada = await PostAsync(client, "Deshacer", lote, EntidadMaestra.Cliente);
        Assert.Equal(HttpStatusCode.Redirect, rechazada.StatusCode);
        var pagina = await PaginaAsync(client, rechazada.Headers.Location!.OriginalString);
        Assert.Contains("No se deshizo", pagina);
        Assert.Contains("Se cambió después de aplicar la planilla: Localidad.", pagina);
        Assert.Equal("Lobos", (await LeidoAsync(b.Id)).Localidad);
        Assert.Equal(EstadoImportacionLote.Aplicado, await EstadoDelLoteAsync(lote));

        // Vuelto al valor que dejó la planilla, se deshace: las dos filas, con lo vacío otra vez vacío.
        await CambiarAsync(async db => (await db.Clientes.SingleAsync(c => c.Id == a.Id)).Localidad = "Lobos");
        var deshecha = await PostAsync(client, "Deshacer", lote, EntidadMaestra.Cliente);
        var resultado = await PaginaAsync(client, deshecha.Headers.Location!.OriginalString);
        Assert.Contains("Se deshizo la planilla: 2 clientes volvieron a sus datos de antes.", resultado);
        Assert.Contains("Planilla deshecha: volvieron los datos de antes", resultado);
        var (alfa, beta) = (await LeidoAsync(a.Id), await LeidoAsync(b.Id));
        Assert.Equal("Ciudad", alfa.Localidad);
        Assert.Equal("Ciudad", beta.Localidad);
        Assert.True(string.IsNullOrEmpty(beta.Email));
        Assert.Equal(EstadoImportacionLote.Deshecho, await EstadoDelLoteAsync(lote));
        Assert.Contains("Deshecha", await PaginaAsync(client, "/Planillas?entidad=Cliente"));

        // Deshacer dos veces no repite.
        var otraVez = await PostAsync(client, "Deshacer", lote, EntidadMaestra.Cliente);
        Assert.Contains("Esta planilla ya se deshizo.", await PaginaAsync(client, otraVez.Headers.Location!.OriginalString));
    }

    [Fact]
    public async Task DeshacerCambiarDatos_VuelveAVaciarUnTelefonoObligatorio_YUnaSubcategoriaQueNoTenia()
    {
        await _factory.SeedUserWithPlanillasCambiarAsync();
        var cliente = await ClienteAsync("Vacioqa Gama");
        await CambiarAsync(async db => (await db.Clientes.SingleAsync(c => c.Id == cliente.Id)).Telefono = string.Empty);
        var producto = await ProductoAsync("Vacioqa Mesa");
        var subcategoria = "SB" + producto.Codigo;
        await CambiarAsync(async db => db.Categorias.Add(new Categoria
        {
            Codigo = subcategoria, Nombre = "Sub " + producto.Codigo, ParentId = producto.CategoriaId, Activo = true,
        }));
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasCambiarUserId);

        // La planilla completa el teléfono que faltaba (Teléfono es obligatorio en la base: antes era «», no null).
        var clientes = LeerCsv(await (await client.GetAsync("/Planillas/Descargar?entidad=Cliente&SearchTerm=Vacioqa&formato=Csv")).Content.ReadAsByteArrayAsync());
        clientes.Poner(clientes.De("Vacioqa Gama"), "Teléfono", "02226 405555");
        var loteClientes = LoteDe(await SubirAsync(client, EntidadMaestra.Cliente, clientes.Csv(), "clientes.csv"));
        Assert.Equal(HttpStatusCode.Redirect, (await PostAsync(client, "Aplicar", loteClientes, EntidadMaestra.Cliente)).StatusCode);
        Assert.Equal("02226 405555", await LeerAsync(db => db.Clientes.Where(c => c.Id == cliente.Id).Select(c => c.Telefono).SingleAsync()));

        var deshechaClientes = await PostAsync(client, "Deshacer", loteClientes, EntidadMaestra.Cliente);
        Assert.Contains("Se deshizo la planilla", await PaginaAsync(client, deshechaClientes.Headers.Location!.OriginalString));
        Assert.Equal(string.Empty, await LeerAsync(db => db.Clientes.Where(c => c.Id == cliente.Id).Select(c => c.Telefono).SingleAsync()));
        Assert.Equal(EstadoImportacionLote.Deshecho, await EstadoDelLoteAsync(loteClientes));

        // La planilla le pone una subcategoría a un producto que no tenía: deshacer la quita (SubcategoriaId vuelve a null).
        var productos = LeerCsv(await (await client.GetAsync("/Planillas/Descargar?entidad=Producto&SearchTerm=Vacioqa&formato=Csv")).Content.ReadAsByteArrayAsync());
        productos.Poner(productos.De("Vacioqa Mesa"), "Subcategoría (código)", subcategoria);
        var loteProductos = LoteDe(await SubirAsync(client, EntidadMaestra.Producto, productos.Csv(), "productos.csv"));
        Assert.Equal(HttpStatusCode.Redirect, (await PostAsync(client, "Aplicar", loteProductos, EntidadMaestra.Producto)).StatusCode);
        Assert.NotNull(await LeerAsync(db => db.Productos.Where(p => p.Id == producto.Id).Select(p => p.SubcategoriaId).SingleAsync()));

        var deshechaProductos = await PostAsync(client, "Deshacer", loteProductos, EntidadMaestra.Producto);
        Assert.Contains("Se deshizo la planilla", await PaginaAsync(client, deshechaProductos.Headers.Location!.OriginalString));
        Assert.Null(await LeerAsync(db => db.Productos.Where(p => p.Id == producto.Id).Select(p => p.SubcategoriaId).SingleAsync()));
        Assert.Equal(EstadoImportacionLote.Deshecho, await EstadoDelLoteAsync(loteProductos));
    }

    [Fact]
    public async Task DeshacerCambiarDatos_SinPermisoDeCambiar_Es403_YDeOtraPersonaNoSeEncuentra()
    {
        await _factory.SeedUserWithPlanillasCambiarAsync();
        await _factory.SeedUserWithPlanillasBajarAsync();
        var cliente = await ClienteAsync("Undoqa Permiso");
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasCambiarUserId);
        var planilla = LeerCsv(await (await client.GetAsync("/Planillas/Descargar?entidad=Cliente&SearchTerm=Undoqa%20Permiso&formato=Csv")).Content.ReadAsByteArrayAsync());
        planilla.Poner(planilla.De("Undoqa Permiso"), "Localidad", "Lobos");
        var lote = LoteDe(await SubirAsync(client, EntidadMaestra.Cliente, planilla.Csv(), "clientes.csv"));
        await PostAsync(client, "Aplicar", lote, EntidadMaestra.Cliente);

        // Solo bajar (sin «importar» ni la edición): no deshace, aunque la planilla lleve su nombre (en estas pruebas todos se llaman igual).
        using var bajar = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasBajarUserId);
        var token = await TokenAsync(bajar, "/Planillas?entidad=Cliente");
        var sinPermiso = await bajar.PostAsync($"/Planillas/Deshacer/{lote}", new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = token }));
        Assert.Equal(HttpStatusCode.Forbidden, sinPermiso.StatusCode);
        Assert.DoesNotContain("Deshacer la planilla", await PaginaAsync(bajar, $"/Planillas/Lote/{lote}"));

        await CambiarAsync(async db => (await db.ImportacionLotes.SingleAsync(l => l.Id == lote)).Usuario = "otra.persona");
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(client, "Deshacer", lote, EntidadMaestra.Cliente)).StatusCode);
        Assert.Equal("Lobos", await LeerAsync(db => db.Clientes.Where(c => c.Id == cliente.Id).Select(c => c.Localidad).SingleAsync()));
        Assert.Equal(EstadoImportacionLote.Aplicado, await EstadoDelLoteAsync(lote));
    }
}
