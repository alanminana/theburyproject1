using System.Net;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.CalidadDatos;
using TheBuryProject.Services.Planillas;
using TheBuryProject.Tests.Helpers;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Crear con «Subir planilla» (Q-43) y deshacer, por HTTP real (datos sintéticos): la planilla se baja vacía con instrucciones y
/// listas válidas, la vista previa no crea nada y dice qué fila y qué columna no pasan, «Aplicar» crea todo junto o nada y una sola
/// vez, subirla dos veces no duplica ni cambia nada (Excel y CSV), el proveedor sin CUIT o con el provisional se crea y la vista previa
/// lo avisa, y deshacer da de baja lo creado. Las planillas de antes («Dar de alta» y «Cambiar datos», que ya no se suben) se siguen
/// viendo, aplicando y deshaciendo: deshacer las altas da de baja todo o nada según el uso (Q-14) y deshacer «Cambiar datos» vuelve
/// los datos de antes salvo que una fila haya cambiado después (Q-36). Cada acción respeta los permisos del maestro («importar»,
/// «Crear», su edición y, para deshacer lo creado, «Eliminar»).
/// </summary>
public partial class PlanillasHttpTests
{
    // ---- Planillas -------------------------------------------------------------------------------------------------------

    /// <summary>El usuario de las pruebas HTTP (todos se llaman igual): de él son las planillas de antes que se arman con el servicio.</summary>
    private const string UsuarioDePrueba = "testuser";

    /// <summary>Una fila de la planilla de altas de antes, con los valores por clave de columna (las demás vacías).</summary>
    private static string[] FilaAlta(EntidadMaestra entidad, params (string Clave, string Valor)[] valores)
    {
        var columnas = AltasPlanilla.Columnas(entidad);
        var fila = Enumerable.Repeat(string.Empty, columnas.Count).ToArray();
        foreach (var (clave, valor) in valores)
            fila[columnas.Select((c, i) => (c.Clave, i)).Single(p => p.Clave == clave).i] = valor;
        return fila;
    }

    private static byte[] CsvAlta(EntidadMaestra entidad, IEnumerable<string[]> filas) =>
        CsvErp.ConBom(string.Concat(new[] { AltasPlanilla.Encabezados(entidad).ToArray() }.Concat(filas)
            .Select(f => string.Join(CsvErp.Separador, f.Select(CsvErp.Celda)) + "\r\n")));

    /// <summary>
    /// Una planilla de altas de antes («Dar de alta con una planilla» ya no se sube): subida con el servicio, como quedó en la base,
    /// para ver, aplicar y deshacer por HTTP.
    /// </summary>
    private async Task<int> LoteAltaDeAntesAsync(EntidadMaestra entidad, params string[][] filas)
    {
        using var scope = _factory.Services.CreateScope();
        var (lote, error) = await scope.ServiceProvider.GetRequiredService<PlanillaService>()
            .PrepararAltaAsync(entidad, "altas.csv", new MemoryStream(CsvAlta(entidad, filas)), UsuarioDePrueba);
        Assert.True(lote != null, error);
        return lote!.Value;
    }

    /// <summary>Una planilla de altas de antes, aplicada por HTTP (falla si no se creó todo).</summary>
    private async Task<int> CrearConPlanillaDeAntesAsync(HttpClient client, EntidadMaestra entidad, params string[][] filas)
    {
        var lote = await LoteAltaDeAntesAsync(entidad, filas);
        var aplicado = await PostAsync(client, "AplicarAlta", lote, entidad);
        Assert.Equal(HttpStatusCode.Redirect, aplicado.StatusCode);
        Assert.Equal(EstadoImportacionLote.Aplicado, await EstadoDelLoteAsync(lote));
        return lote;
    }

    /// <summary>
    /// Una planilla «Cambiar datos» de antes (ya no se sube): bajada y subida con el servicio, con lo que <paramref name="cambiar"/> le
    /// cambie, para aplicarla y deshacerla por HTTP.
    /// </summary>
    private async Task<int> LoteCambiarDatosDeAntesAsync(EntidadMaestra entidad, IReadOnlyList<int> ids, Action<Grilla> cambiar)
    {
        using var scope = _factory.Services.CreateScope();
        var servicio = scope.ServiceProvider.GetRequiredService<PlanillaService>();
        var contenido = await servicio.ArmarAsync(PerfilPlanilla.Datos, entidad, ids, problemas: null);
        var planilla = new Grilla { Encabezado = contenido.Columnas.Select(c => c.Encabezado).ToList(), Filas = contenido.Filas.Select(f => f.ToArray()).ToList() };
        cambiar(planilla);
        var (lote, error) = await servicio.PrepararAsync(PerfilPlanilla.Datos, entidad, "cambiar-datos.csv", new MemoryStream(planilla.Csv()),
            UsuarioDePrueba, new PermisosCorreccion(EditarEntidad: true, CambiarImportes: false));
        Assert.True(lote != null, error);
        return lote!.Value;
    }

    /// <summary>Sube con «Subir planilla» y aplica (falla si no se aplicó).</summary>
    private async Task<int> CrearConPlanillaAsync(HttpClient client, EntidadMaestra entidad, params IReadOnlyList<string>[] filas)
    {
        var lote = LoteDe(await SubirAsync(client, entidad, PlanillaUnicaPrueba.Csv(entidad, filas), "planilla.csv"));
        var aplicado = await PostAsync(client, "Aplicar", lote, entidad);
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

    private static readonly (string Clave, string Valor)[] DatosDeCliente =
    [
        ("TipoDocumento", "DNI"), ("Apellido", "Altaqa"), ("Domicilio", "Calle 2 200"),
        ("CondicionIva", CondicionesIva.Texto(CondicionIvaCliente.ConsumidorFinal)),
    ];

    /// <summary>Un cliente nuevo para «Subir planilla».</summary>
    private static string[] ClienteNuevo(string documento, string nombre) =>
        PlanillaUnicaPrueba.Fila(EntidadMaestra.Cliente, [.. DatosDeCliente, ("NumeroDocumento", documento), ("Nombre", nombre)]);

    /// <summary>Un cliente nuevo para la planilla de altas de antes.</summary>
    private static string[] ClienteAlta(string documento, string nombre) =>
        FilaAlta(EntidadMaestra.Cliente, [.. DatosDeCliente, ("NumeroDocumento", documento), ("Nombre", nombre)]);

    // ---- Crear con «Subir planilla» ----------------------------------------------------------------------------------------

    [Fact]
    public async Task AltaDeClientes_ConLaPlanillaVacia_CreaUnaSolaVez_YSubirlaDosVecesNoCambiaNada_EnExcelYEnCsv()
    {
        await _factory.SeedUserWithPlanillasAltasAsync();
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasAltasUserId);
        Assert.NotNull(Ventana(await PaginaAsync(client, "/Cliente"), "planillas-importar-cliente"));

        // La planilla vacía: los datos, sus instrucciones y las listas válidas salen de la misma definición.
        var descarga = await client.GetAsync("/Planillas/Descargar?entidad=Cliente&vacia=true");
        Assert.Equal(HttpStatusCode.OK, descarga.StatusCode);
        Assert.Equal(EscritorPlanilla.TipoExcel, descarga.Content.Headers.ContentType?.MediaType);
        var (uno, dos) = (Documento(), Documento());
        byte[] excel;
        using (var libro = new XLWorkbook(new MemoryStream(await descarga.Content.ReadAsByteArrayAsync())))
        {
            Assert.Contains(EscritorPlanilla.HojaInstrucciones, libro.Worksheets.Select(h => h.Name));
            Assert.Contains(EscritorPlanilla.HojaListas, libro.Worksheets.Select(h => h.Name));
            var hoja = libro.Worksheet(LectorPlanilla.HojaDatos);
            Assert.Equal(PlanillaUnica.Encabezados(EntidadMaestra.Cliente), hoja.Row(1).CellsUsed().Select(c => c.GetString()).ToList());
            Assert.False(hoja.RowsUsed().Skip(1).Any(), "La planilla se baja vacía.");
            foreach (var (fila, valores) in new[] { (2, ClienteNuevo(uno, "Uno")), (3, ClienteNuevo(dos, "Dos")) })
                for (var c = 0; c < valores.Length; c++)
                    if (valores[c].Length > 0)
                        hoja.Cell(fila, c + 1).Value = valores[c];
            using var salida = new MemoryStream();
            libro.SaveAs(salida);
            excel = salida.ToArray();
        }
        Task<int> AltaqaAsync() => LeerAsync(db => db.Clientes.CountAsync(c => c.NumeroDocumento == uno || c.NumeroDocumento == dos));

        var lote = LoteDe(await SubirAsync(client, EntidadMaestra.Cliente, excel, "clientes-nuevos.xlsx"));
        var previa = await PaginaAsync(client, $"/Planillas/Lote/{lote}");
        Assert.Contains("Revisá la planilla antes de aplicarla", previa);
        Assert.Contains("<strong>2</strong> para crear", previa);
        Assert.Contains("Qué se va a crear", previa);
        Assert.Contains("Aplicar la planilla", previa);
        Assert.Equal(0, await AltaqaAsync()); // la vista previa no crea nada

        var aplicado = await PostAsync(client, "Aplicar", lote, EntidadMaestra.Cliente);
        Assert.Equal(HttpStatusCode.Redirect, aplicado.StatusCode);
        Assert.Contains("Se aplicó la planilla: se crearon 2 clientes.", await PaginaAsync(client, aplicado.Headers.Location!.OriginalString));
        Assert.Equal(2, await AltaqaAsync());
        var registrado = await LeerAsync(db => db.ImportacionLotes.SingleAsync(l => l.Id == lote));
        Assert.Equal(TipoImportacionLote.Planilla, registrado.Tipo);
        Assert.Equal(EstadoImportacionLote.Aplicado, registrado.Estado);
        Assert.Equal(2, registrado.Creados);
        Assert.Equal(2, (await CreadosAsync(lote)).Count);

        // Aplicar dos veces no repite.
        var otraVez = await PostAsync(client, "Aplicar", lote, EntidadMaestra.Cliente);
        Assert.Contains(PrecioService.MensajePlanillaYaUsada, await PaginaAsync(client, otraVez.Headers.Location!.OriginalString));
        Assert.Equal(2, await AltaqaAsync());

        // Subir el mismo archivo otra vez: cada fila encuentra su cliente por el documento y no cambia nada (Excel y CSV, la misma lectura).
        foreach (var (archivo, nombre) in new[]
                 {
                     (excel, "clientes-nuevos.xlsx"),
                     (PlanillaUnicaPrueba.Csv(EntidadMaestra.Cliente, ClienteNuevo(uno, "Uno"), ClienteNuevo(dos, "Dos")), "clientes-nuevos.csv"),
                 })
        {
            var repetida = LoteDe(await SubirAsync(client, EntidadMaestra.Cliente, archivo, nombre));
            var pagina = await PaginaAsync(client, $"/Planillas/Lote/{repetida}");
            Assert.Contains("<strong>2</strong> sin cambios", pagina);
            Assert.Contains("La planilla no trae nada para crear ni para cambiar", pagina);
            Assert.DoesNotContain("Aplicar la planilla", pagina);
            var rechazada = await PostAsync(client, "Aplicar", repetida, EntidadMaestra.Cliente);
            Assert.Contains("La planilla no trae nada para crear ni para cambiar.", await PaginaAsync(client, rechazada.Headers.Location!.OriginalString));
            Assert.Equal(EstadoImportacionLote.Simulado, await EstadoDelLoteAsync(repetida));
        }
        Assert.Equal(2, await AltaqaAsync());

        // La planilla aparece en «Tus últimas planillas» de la ventana para importar, con su enlace.
        var planillas = Ventana(await PaginaAsync(client, "/Cliente"), "planillas-importar-cliente");
        Assert.Contains("2 creados", planillas);
        Assert.Contains($"/Planillas/Lote/{lote}", planillas);
    }

    [Fact]
    public async Task AltaDeProveedores_SinCuitOConElProvisional_SeCrean_YLaVistaPreviaLoAvisa()
    {
        await _factory.SeedUserWithPlanillasAltasAsync();
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasAltasUserId);
        var valido = CuitValido();
        var malVerificador = valido[..10] + (char)('0' + (valido[10] - '0' + 1) % 10);
        string[] Fila(string cuit, string razon) => PlanillaUnicaPrueba.Fila(EntidadMaestra.Proveedor, ("Cuit", cuit), ("RazonSocial", razon));
        var filas = new[]
        {
            Fila("", "Cuitqa Vacio SRL"),
            Fila(ValoresProvisionales.CuitProveedor, "Cuitqa Provisional SRL"),
            Fila(malVerificador, "Cuitqa Verificador SRL"),
            Fila(valido[..2] + "-" + valido[2..10] + "-" + valido[10..], "Cuitqa Valido SRL"),
        };

        // Q-43: sin CUIT o con el provisional, el proveedor se crea con el provisional (Calidad de datos lo marca); un CUIT mal escrito
        // sigue siendo un error y, con él, no se aplica nada.
        var lote = LoteDe(await SubirAsync(client, EntidadMaestra.Proveedor, PlanillaUnicaPrueba.Csv(EntidadMaestra.Proveedor, filas), "proveedores.csv"));
        var previa = await PaginaAsync(client, $"/Planillas/Lote/{lote}");
        Assert.Contains("<strong>3</strong> para crear", previa);
        Assert.Contains($"Vacía: se completó con el CUIT provisional ({ValoresProvisionales.CuitProveedor}).", previa);
        Assert.Contains("No es un CUIT válido: revisá los números y el dígito verificador.", previa);
        Assert.Contains("Una fila tiene errores: no se aplica nada hasta corregirla.", previa);
        Assert.DoesNotContain("Aplicar la planilla", previa);
        var rechazada = await PostAsync(client, "Aplicar", lote, EntidadMaestra.Proveedor);
        Assert.Contains("Una fila no se puede aplicar", await PaginaAsync(client, rechazada.Headers.Location!.OriginalString));
        Assert.Equal(0, await LeerAsync(db => db.Proveedores.CountAsync(p => p.RazonSocial.StartsWith("Cuitqa"))));

        // Sin la fila mal escrita, se crean las tres; la válida, con el CUIT sin guiones.
        await CrearConPlanillaAsync(client, EntidadMaestra.Proveedor, filas[0], filas[1], filas[3]);
        var cuits = await LeerAsync(db => db.Proveedores.Where(p => p.RazonSocial.StartsWith("Cuitqa")).ToDictionaryAsync(p => p.RazonSocial, p => p.Cuit));
        Assert.Equal(valido, cuits["Cuitqa Valido SRL"]);
        Assert.Equal(ValoresProvisionales.CuitProveedor, cuits["Cuitqa Vacio SRL"]);
        Assert.Equal(ValoresProvisionales.CuitProveedor, cuits["Cuitqa Provisional SRL"]);
    }

    [Fact]
    public async Task AltaDeCategorias_UnaFilaConErrorNoCreaNinguna_SeBajaParaCorregir_YCorregidaSeCreaYSeDeshace()
    {
        await _factory.SeedUserWithPlanillasAltasAsync();
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasAltasUserId);
        var (principal, sub, otra) = (Codigo("CQA"), Codigo("CQB"), Codigo("CQC"));
        string[] Fila(string codigo, string padre) =>
            PlanillaUnicaPrueba.Fila(EntidadMaestra.Categoria, ("Codigo", codigo), ("Nombre", "Cat " + codigo), ("Padre", padre));
        Task<int> CreadasAsync() => LeerAsync(db => db.Categorias.IgnoreQueryFilters().CountAsync(c => c.Codigo == principal || c.Codigo == sub || c.Codigo == otra));

        var conError = LoteDe(await SubirAsync(client, EntidadMaestra.Categoria,
            PlanillaUnicaPrueba.Csv(EntidadMaestra.Categoria, Fila(principal, ""), Fila(sub, principal), Fila(otra, "NOEXISTEQA")), "categorias.csv"));
        var previa = await PaginaAsync(client, $"/Planillas/Lote/{conError}");
        Assert.Contains("Categoría padre (código):", previa);
        Assert.Contains("No hay una categoría principal con el código «NOEXISTEQA», ni en el ERP ni en esta planilla.", previa);
        Assert.Contains("Una fila tiene errores: no se aplica nada hasta corregirla.", previa);
        Assert.Contains("Bajar las filas con error", previa);
        var rechazada = await PostAsync(client, "Aplicar", conError, EntidadMaestra.Categoria);
        Assert.Contains("Una fila no se puede aplicar", await PaginaAsync(client, rechazada.Headers.Location!.OriginalString));
        Assert.Equal(0, await CreadasAsync());

        // Las filas para corregir: las columnas de la planilla y qué corregir al final.
        var errores = await client.GetAsync($"/Planillas/Errores/{conError}?formato=Csv");
        Assert.Equal(HttpStatusCode.OK, errores.StatusCode);
        var paraCorregir = LeerCsv(await errores.Content.ReadAsByteArrayAsync());
        Assert.Equal([.. PlanillaUnica.Encabezados(EntidadMaestra.Categoria), AltasPlanilla.EncabezadoCorregir], paraCorregir.Encabezado);
        var fila = Assert.Single(paraCorregir.Filas);
        Assert.Equal(otra, paraCorregir.Valor(fila, "Código"));
        Assert.Contains("NOEXISTEQA", paraCorregir.Valor(fila, AltasPlanilla.EncabezadoCorregir));

        // Corregida, se crean las tres, las hijas bajo la principal.
        var corregida = await CrearConPlanillaAsync(client, EntidadMaestra.Categoria, Fila(principal, ""), Fila(sub, principal), Fila(otra, principal));
        var categorias = await LeerAsync(db => db.Categorias.Where(c => c.Codigo == principal || c.Codigo == sub || c.Codigo == otra).ToDictionaryAsync(c => c.Codigo));
        Assert.Equal(3, categorias.Count);
        Assert.Null(categorias[principal].ParentId);
        Assert.Equal(categorias[principal].Id, categorias[sub].ParentId);
        Assert.Equal(categorias[principal].Id, categorias[otra].ParentId);

        // Sin uso: deshacer da de baja las tres (las hijas no cuentan como uso de su principal), una sola vez.
        Assert.Contains("Deshacer la planilla", await PaginaAsync(client, $"/Planillas/Lote/{corregida}"));
        var deshecha = await PostAsync(client, "Deshacer", corregida, EntidadMaestra.Categoria);
        var resultado = await PaginaAsync(client, deshecha.Headers.Location!.OriginalString);
        Assert.Contains("Se deshizo la planilla: 3 categorías dadas de baja.", resultado);
        Assert.Contains("Planilla deshecha: se volvió todo atrás", resultado);
        Assert.Equal(EstadoImportacionLote.Deshecho, await EstadoDelLoteAsync(corregida));
        Assert.True(await LeerAsync(db => db.Categorias.IgnoreQueryFilters().Where(c => c.Codigo == principal || c.Codigo == sub || c.Codigo == otra).AllAsync(c => c.IsDeleted)));
        var otraVez = await PostAsync(client, "Deshacer", corregida, EntidadMaestra.Categoria);
        Assert.Contains("Esta planilla ya se deshizo.", await PaginaAsync(client, otraVez.Headers.Location!.OriginalString));
        Assert.Contains("Deshecha", Ventana(await PaginaAsync(client, "/Catalogo?tab=categorias"), "planillas-importar-categoria"));
    }

    [Fact]
    public async Task SubirPlanilla_ExigeImportarYCrearOEditar_YDeshacerLoCreadoExigeEliminar()
    {
        await _factory.SeedUserWithPlanillasAltasSinImportarAsync();
        await _factory.SeedUserWithPlanillasAltasSinCrearAsync();
        await _factory.SeedUserWithPlanillasAltasSinBorrarAsync();
        await _factory.SeedUserWithPlanillasAltasAsync();
        await _factory.SeedUserWithPlanillasCambiarAsync();
        var csv = PlanillaUnicaPrueba.Csv(EntidadMaestra.Cliente, ClienteNuevo(Documento(), "Permisoqa"));

        // Crea clientes por su pantalla, sin «importar»: no entra, no baja la planilla ni sube.
        using (var sinImportar = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasAltasSinImportarUserId))
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await sinImportar.GetAsync("/Planillas?entidad=Cliente")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await sinImportar.GetAsync("/Planillas/Descargar?entidad=Cliente&vacia=true")).StatusCode);
            var subida = await SubirAsync(sinImportar, EntidadMaestra.Cliente, csv, "planilla.csv", await TokenAsync(sinImportar, "/Cliente"));
            Assert.Equal(HttpStatusCode.Forbidden, subida.StatusCode);
        }

        // «importar» y la edición sin «Crear»: cambia con la planilla, pero no tiene la vacía y una fila nueva es un error de esa fila.
        using (var sinCrear = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasAltasSinCrearUserId))
        {
            var pantalla = Ventana(await PaginaAsync(sinCrear, "/Cliente"), "planillas-importar-cliente")!;
            Assert.Contains("Cambia los clientes que ya están.", pantalla);
            Assert.DoesNotContain("Vacía, para cargar", pantalla);
            Assert.DoesNotContain("vacia=", pantalla, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(HttpStatusCode.Forbidden, (await sinCrear.GetAsync("/Planillas/Descargar?entidad=Cliente&vacia=true")).StatusCode);
            var lote = LoteDe(await SubirAsync(sinCrear, EntidadMaestra.Cliente, csv, "planilla.csv"));
            Assert.Contains("Tu rol no permite crear clientes", await PaginaAsync(sinCrear, $"/Planillas/Lote/{lote}"));
        }
        using (var cambiar = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasCambiarUserId))
            Assert.DoesNotContain("Vacía, para cargar", Ventana(await PaginaAsync(cambiar, "/Proveedor"), "planillas-importar-proveedor"));

        // «Crear» sin la edición ni «Exportar»: crea con la planilla vacía, sin bajar lo filtrado; sin «Eliminar» no se le ofrece deshacer
        // ni lo puede forzar.
        using var sinBorrar = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasAltasSinBorrarUserId);
        var listadoSinBorrar = await PaginaAsync(sinBorrar, "/Cliente");
        var pantallaSinBorrar = Ventana(listadoSinBorrar, "planillas-importar-cliente")!;
        Assert.Contains("Crea clientes nuevos.", pantallaSinBorrar);
        Assert.Contains("Vacía, para cargar nuevos", pantallaSinBorrar);
        Assert.DoesNotContain("Lo que ves en la lista", pantallaSinBorrar);
        Assert.Null(Exportar(listadoSinBorrar, EntidadMaestra.Cliente)); // sin «Exportar», el menú solo importa
        Assert.Equal(HttpStatusCode.Forbidden, (await sinBorrar.GetAsync("/Planillas/Descargar?entidad=Cliente")).StatusCode);
        var creada = await CrearConPlanillaAsync(sinBorrar, EntidadMaestra.Cliente, ClienteNuevo(Documento(), "Sinborrar"));
        Assert.DoesNotContain("Deshacer la planilla", await PaginaAsync(sinBorrar, $"/Planillas/Lote/{creada}"));
        Assert.Equal(HttpStatusCode.Forbidden, (await PostAsync(sinBorrar, "Deshacer", creada, EntidadMaestra.Cliente)).StatusCode);
        Assert.Equal(EstadoImportacionLote.Aplicado, await EstadoDelLoteAsync(creada));

        // La planilla es de quien la subió (por su nombre de usuario; en estas pruebas todos se llaman igual): la de otra persona no
        // se ve, no se baja con errores, no se aplica, no se descarta ni se deshace.
        using var todo = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasAltasUserId);
        var pendiente = LoteDe(await SubirAsync(todo, EntidadMaestra.Cliente, csv, "planilla.csv"));
        await CambiarAsync(async db =>
        {
            foreach (var ajeno in await db.ImportacionLotes.Where(l => l.Id == creada || l.Id == pendiente).ToListAsync())
                ajeno.Usuario = "otra.persona";
        });
        Assert.Equal(HttpStatusCode.NotFound, (await todo.GetAsync($"/Planillas/Lote/{creada}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await todo.GetAsync($"/Planillas/Errores/{pendiente}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(todo, "Aplicar", pendiente, EntidadMaestra.Cliente)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(todo, "Descartar", pendiente, EntidadMaestra.Cliente)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(todo, "Deshacer", creada, EntidadMaestra.Cliente)).StatusCode);
        Assert.Equal(EstadoImportacionLote.Simulado, await EstadoDelLoteAsync(pendiente));
        Assert.Equal(EstadoImportacionLote.Aplicado, await EstadoDelLoteAsync(creada));

        // Categorías y marcas: con el «importar» de Productos y su «Crear».
        Assert.NotNull(Ventana(await PaginaAsync(todo, "/Catalogo?tab=marcas"), "planillas-importar-marca"));
        Assert.Equal(HttpStatusCode.Forbidden, (await sinBorrar.GetAsync("/Planillas/Descargar?entidad=Marca&vacia=true")).StatusCode);
    }

    /// <summary>
    /// Categorías y marcas: «Exportar» y «Todas en Excel» de la ventana bajan todas (su listado no filtra), con su Id y su control,
    /// para cambiarlas y subirlas de nuevo. Lo encontró la QA: antes se ofrecía el enlace y el servidor respondía con un error.
    /// </summary>
    [Theory]
    [InlineData(EntidadMaestra.Categoria)]
    [InlineData(EntidadMaestra.Marca)]
    public async Task CategoriasYMarcas_Descargar_BajaTodas_ParaCambiarlas(EntidadMaestra entidad)
    {
        await _factory.SeedTestUserAsync();
        using var client = _factory.CreateClient();
        var p = new PlanillaUnicaPrueba(_factory);
        int id;
        string codigo;
        if (entidad == EntidadMaestra.Categoria)
        {
            var categoria = await p.CategoriaAsync();
            (id, codigo) = (categoria.Id, categoria.Codigo);
        }
        else
        {
            var marca = await p.MarcaAsync();
            (id, codigo) = (marca.Id, marca.Codigo);
        }
        var enlace = $"/Planillas/Descargar?entidad={entidad}&formato=Csv";
        var listado = await PaginaAsync(client, Listado(entidad));
        var menu = Menu(listado, entidad)!;
        var pantalla = Ventana(listado, $"planillas-importar-{entidad.ToString().ToLowerInvariant()}")!;
        Assert.Contains(enlace, menu); // «Exportar en CSV»
        Assert.Contains(enlace, pantalla); // el «o en CSV» de la ventana
        // Su listado no filtra: dicen «todas», no «lo que ves en la lista».
        Assert.Contains("Exportar todas las", menu);
        Assert.Contains("Todas en Excel", pantalla);
        Assert.DoesNotContain("lo que ves en la lista", menu + pantalla, StringComparison.OrdinalIgnoreCase);

        var descarga = await client.GetAsync(enlace);

        Assert.Equal(HttpStatusCode.OK, descarga.StatusCode);
        var planilla = LeerCsv(await descarga.Content.ReadAsByteArrayAsync());
        Assert.Equal(PlanillaUnica.Encabezados(entidad), planilla.Encabezado);
        // Todas las que no se dieron de baja (otra prueba de esta clase da de baja categorías al deshacer).
        Assert.Equal(await LeerAsync(db => entidad == EntidadMaestra.Categoria
            ? db.Categorias.CountAsync(x => !x.IsDeleted)
            : db.Marcas.CountAsync(x => !x.IsDeleted)), planilla.Filas.Count);
        var fila = Assert.Single(planilla.Filas, f => planilla.Valor(f, "Código") == codigo);
        Assert.Equal(id.ToString(), fila[0]);
        Assert.NotEqual(string.Empty, fila[1]); // el control que identifica la fila al subirla
    }

    [Fact]
    public async Task ConDolarizacion_LosProductosNoSeCreanPorPlanilla()
    {
        await _factory.SeedUserWithPlanillasAltasAsync();
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasAltasUserId);
        var token = await TokenAsync(client, "/Catalogo");
        Assert.Contains("vacia=", Ventana(await PaginaAsync(client, "/Catalogo"), "planillas-importar-producto"), StringComparison.OrdinalIgnoreCase);
        var antes = await FijarMonedaAsync(ModoMonetario.Dolarizado, 1000m);
        try
        {
            // Solo crea productos (no los cambia ni los exporta): con la dolarización no queda nada para ofrecerle en Productos.
            var catalogo = await PaginaAsync(client, "/Catalogo");
            Assert.Null(Menu(catalogo, EntidadMaestra.Producto));
            Assert.Null(Ventana(catalogo, "planillas-importar-producto"));
            // Subida igual (por ejemplo, desde una pestaña abierta antes), el servidor no la crea.
            var csv = PlanillaUnicaPrueba.Csv(EntidadMaestra.Producto, PlanillaUnicaPrueba.Fila(EntidadMaestra.Producto, ("Codigo", Codigo("PQD")), ("Nombre", "Dolarqa")));
            var lote = LoteDe(await SubirAsync(client, EntidadMaestra.Producto, csv, "productos.csv", token));
            Assert.Contains(PlanillaService.MensajeAltaProductosDolarizada, await PaginaAsync(client, $"/Planillas/Lote/{lote}"));
            // Las demás planillas siguen creando.
            Assert.Contains("vacia=", Ventana(await PaginaAsync(client, "/Catalogo?tab=marcas"), "planillas-importar-marca"), StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            await FijarMonedaAsync(antes.Modo, antes.Compra);
        }
    }

    // ---- Las planillas de altas de antes (PLA-003/PLA-004): se ven, se aplican y se deshacen ----------------------------------

    [Fact]
    public async Task LaPlanillaDeAltasDeAntes_YaNoSeSube_PeroLaQueYaSeSubioSeVeYSeAplica()
    {
        await _factory.SeedUserWithPlanillasAltasAsync();
        await _factory.SeedUserWithPlanillasAltasSinBorrarAsync();
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasAltasUserId);

        // «Dar de alta con una planilla» ya no está: el enlace guardado baja la planilla vacía nueva y el formato viejo se rechaza.
        var enlaceViejo = await client.GetAsync("/Planillas/DescargarAlta?entidad=Cliente&formato=Csv");
        Assert.Equal(HttpStatusCode.Redirect, enlaceViejo.StatusCode);
        Assert.Equal("/Planillas/Descargar?entidad=Cliente&formato=Csv&vacia=true", enlaceViejo.Headers.Location!.OriginalString, ignoreCase: true);
        var vieja = await SubirAsync(client, EntidadMaestra.Cliente, CsvAlta(EntidadMaestra.Cliente, [ClienteAlta(Documento(), "Viejaqa")]), "altas.csv");
        Assert.Contains(PlanillaService.MensajePlanillaDeAntes, await PaginaAsync(client, vieja.Headers.Location!.OriginalString));

        // La que ya se había subido: se ve, se baja con errores, se aplica y aparece en «Tus últimas planillas» como «Dar de alta».
        var (bien, mal) = (Documento(), "12AB");
        var conError = await LoteAltaDeAntesAsync(EntidadMaestra.Cliente, ClienteAlta(bien, "Bien"), ClienteAlta(mal, "Mal"));
        Assert.Contains("No se pueden crear", await PaginaAsync(client, $"/Planillas/LoteAlta/{conError}"));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/Planillas/ErroresAlta/{conError}?formato=Csv")).StatusCode);
        var lote = await CrearConPlanillaDeAntesAsync(client, EntidadMaestra.Cliente, ClienteAlta(Documento(), "Antesqa"));
        var planillas = Ventana(await PaginaAsync(client, "/Cliente"), "planillas-importar-cliente");
        Assert.Contains($"/Planillas/LoteAlta/{lote}", planillas);
        Assert.Contains("Dar de alta", planillas);

        // Sin «Eliminar» no se le ofrece deshacerla ni la puede forzar; de otra persona no se encuentra.
        using var sinBorrar = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasAltasSinBorrarUserId);
        Assert.DoesNotContain("Deshacer la planilla", await PaginaAsync(sinBorrar, $"/Planillas/LoteAlta/{lote}"));
        Assert.Equal(HttpStatusCode.Forbidden, (await PostAsync(sinBorrar, "DeshacerAlta", lote, EntidadMaestra.Cliente)).StatusCode);
        await CambiarAsync(async db =>
        {
            foreach (var ajeno in await db.ImportacionLotes.Where(l => l.Id == lote || l.Id == conError).ToListAsync())
                ajeno.Usuario = "otra.persona";
        });
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/Planillas/LoteAlta/{lote}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/Planillas/ErroresAlta/{conError}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(client, "AplicarAlta", conError, EntidadMaestra.Cliente)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(client, "DescartarAlta", conError, EntidadMaestra.Cliente)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(client, "DeshacerAlta", lote, EntidadMaestra.Cliente)).StatusCode);
        Assert.Equal(EstadoImportacionLote.Aplicado, await EstadoDelLoteAsync(lote));
    }

    [Fact]
    public async Task DeshacerAltas_ConUso_NoDaDeBajaNinguna_YListaLasFilas_ProductosClientesProveedoresYMarcas()
    {
        await _factory.SeedUserWithPlanillasAltasAsync();
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasAltasUserId);

        // Marcas y categoría por planilla; después, productos por planilla que las usan.
        var (marcaUsada, marcaLibre, categoria) = (Codigo("MQA"), Codigo("MQB"), Codigo("CQD"));
        var loteMarcas = await CrearConPlanillaDeAntesAsync(client, EntidadMaestra.Marca,
            FilaAlta(EntidadMaestra.Marca, ("Codigo", marcaUsada), ("Nombre", "Marca " + marcaUsada)),
            FilaAlta(EntidadMaestra.Marca, ("Codigo", marcaLibre), ("Nombre", "Marca " + marcaLibre)));
        var loteCategoria = await CrearConPlanillaDeAntesAsync(client, EntidadMaestra.Categoria,
            FilaAlta(EntidadMaestra.Categoria, ("Codigo", categoria), ("Nombre", "Cat " + categoria)));
        var (conMovimiento, conVenta) = (Codigo("PQA"), Codigo("PQB"));
        string[] Producto(string codigo) => FilaAlta(EntidadMaestra.Producto, ("Codigo", codigo), ("Nombre", "Producto " + codigo),
            ("Categoria", categoria), ("Marca", marcaUsada), ("Alicuota", "IVA_21"), ("CostoConIva", "800"), ("PrecioVenta", "1500,50"));
        var loteProductos = await CrearConPlanillaDeAntesAsync(client, EntidadMaestra.Producto, Producto(conMovimiento), Producto(conVenta));
        var productos = await CreadosAsync(loteProductos);
        var nuevo = await LeerAsync(db => db.Productos.AsNoTracking().SingleAsync(p => p.Id == productos[1]));
        Assert.Equal(1500.50m, nuevo.PrecioVenta);
        Assert.Equal(800m, nuevo.PrecioCompra);
        Assert.Equal(0m, nuevo.StockActual); // D4: sin stock

        var documento = Documento();
        var loteClientes = await CrearConPlanillaDeAntesAsync(client, EntidadMaestra.Cliente, ClienteAlta(documento, "Conventa"), ClienteAlta(Documento(), "Sinventa"));
        var clientes = await CreadosAsync(loteClientes);
        var loteProveedor = await CrearConPlanillaDeAntesAsync(client, EntidadMaestra.Proveedor,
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
        var loteCategoria = await CrearConPlanillaDeAntesAsync(client, EntidadMaestra.Categoria, FilaAlta(EntidadMaestra.Categoria, ("Codigo", categoria), ("Nombre", "Cat " + categoria)));
        await CrearConPlanillaDeAntesAsync(client, EntidadMaestra.Marca, FilaAlta(EntidadMaestra.Marca, ("Codigo", marca), ("Nombre", "Marca " + marca)));
        var loteProducto = await CrearConPlanillaDeAntesAsync(client, EntidadMaestra.Producto, FilaAlta(EntidadMaestra.Producto, ("Codigo", codigo),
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

    // ---- Las planillas «Cambiar datos» de antes: PLA-004, deshacer (Q-36) ----------------------------------------------------

    [Fact]
    public async Task DeshacerCambiarDatos_VuelveLosDatosDeAntes_YSiUnaFilaCambioDespuesNoVuelveNinguna()
    {
        await _factory.SeedUserWithPlanillasCambiarAsync();
        var a = await ClienteAsync("Undoqa Alfa");
        var b = await ClienteAsync("Undoqa Beta");
        using var client = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasCambiarUserId);

        var lote = await LoteCambiarDatosDeAntesAsync(EntidadMaestra.Cliente, [a.Id, b.Id], planilla =>
        {
            planilla.Poner(planilla.De("Undoqa Alfa"), "Localidad", "Lobos");
            planilla.Poner(planilla.De("Undoqa Beta"), "Localidad", "Lobos");
            planilla.Poner(planilla.De("Undoqa Beta"), "Email", "beta@example.com");
        });
        // La que ya se había subido se ve con su pantalla de antes y se aplica.
        Assert.Contains("Revisá los cambios antes de aplicarlos", await PaginaAsync(client, $"/Planillas/Lote/{lote}"));
        var aplicada = await PostAsync(client, "Aplicar", lote, EntidadMaestra.Cliente);
        Assert.Contains("Se cambiaron 2 clientes.", await PaginaAsync(client, aplicada.Headers.Location!.OriginalString));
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
        var planillas = Ventana(await PaginaAsync(client, "/Cliente"), "planillas-importar-cliente");
        Assert.Contains("Deshecha", planillas);
        Assert.Contains("Cambiar datos", planillas);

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
        var loteClientes = await LoteCambiarDatosDeAntesAsync(EntidadMaestra.Cliente, [cliente.Id],
            clientes => clientes.Poner(clientes.De("Vacioqa Gama"), "Teléfono", "02226 405555"));
        Assert.Equal(HttpStatusCode.Redirect, (await PostAsync(client, "Aplicar", loteClientes, EntidadMaestra.Cliente)).StatusCode);
        // La columna del número quita los espacios y guiones; el área no se deduce (Calidad de datos pide cargarla aparte).
        Assert.Equal("02226405555", await LeerAsync(db => db.Clientes.Where(c => c.Id == cliente.Id).Select(c => c.Telefono).SingleAsync()));

        var deshechaClientes = await PostAsync(client, "Deshacer", loteClientes, EntidadMaestra.Cliente);
        Assert.Contains("Se deshizo la planilla", await PaginaAsync(client, deshechaClientes.Headers.Location!.OriginalString));
        Assert.Equal(string.Empty, await LeerAsync(db => db.Clientes.Where(c => c.Id == cliente.Id).Select(c => c.Telefono).SingleAsync()));
        Assert.Equal(EstadoImportacionLote.Deshecho, await EstadoDelLoteAsync(loteClientes));

        // La planilla le pone una subcategoría a un producto que no tenía: deshacer la quita (SubcategoriaId vuelve a null).
        var loteProductos = await LoteCambiarDatosDeAntesAsync(EntidadMaestra.Producto, [producto.Id],
            productos => productos.Poner(productos.De("Vacioqa Mesa"), "Subcategoría (código)", subcategoria));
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
        var lote = await LoteCambiarDatosDeAntesAsync(EntidadMaestra.Cliente, [cliente.Id],
            planilla => planilla.Poner(planilla.De("Undoqa Permiso"), "Localidad", "Lobos"));
        await PostAsync(client, "Aplicar", lote, EntidadMaestra.Cliente);

        // Solo bajar (sin «importar» ni la edición): no deshace, aunque la planilla lleve su nombre (en estas pruebas todos se llaman igual).
        using var bajar = _factory.CreateClientWithUserId(CustomWebApplicationFactory.PlanillasBajarUserId);
        var token = await TokenAsync(bajar, "/Cliente");
        var sinPermiso = await bajar.PostAsync($"/Planillas/Deshacer/{lote}", new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = token }));
        Assert.Equal(HttpStatusCode.Forbidden, sinPermiso.StatusCode);
        Assert.DoesNotContain("Deshacer la planilla", await PaginaAsync(bajar, $"/Planillas/Lote/{lote}"));

        await CambiarAsync(async db => (await db.ImportacionLotes.SingleAsync(l => l.Id == lote)).Usuario = "otra.persona");
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(client, "Deshacer", lote, EntidadMaestra.Cliente)).StatusCode);
        Assert.Equal("Lobos", await LeerAsync(db => db.Clientes.Where(c => c.Id == cliente.Id).Select(c => c.Localidad).SingleAsync()));
        Assert.Equal(EstadoImportacionLote.Aplicado, await EstadoDelLoteAsync(lote));
    }
}
