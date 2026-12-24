using System.IO.Compression;
using System.Text;
using ClosedXML.Excel;
using TheBuryProject.Models.Base;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.CalidadDatos;
using TheBuryProject.Services.Planillas;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// Motor de planillas: Excel y CSV terminan en las mismas celdas, Excel no deforma lo que se escribe como texto, una fórmula
/// vale por su resultado y un archivo peligroso (macros, .xls, .zip desmedido) no se lee. Columnas de «Cambiar datos».
/// </summary>
public class PlanillasMotorTests
{
    private static (HojaLeida? Hoja, string? Error) Leer(byte[] bytes, int maximoFilas = PlanillaService.MaximoFilas) =>
        LectorPlanilla.LeerAsync(bytes, maximoFilas).GetAwaiter().GetResult();

    private static ContenidoPlanilla Contenido(bool proteger = true) => new(
        "Prueba",
        [
            new ColumnaPlanilla("Id", TipoColumnaPlanilla.Entero),
            new ColumnaPlanilla("Teléfono", Editable: true),
            new ColumnaPlanilla("Precio", TipoColumnaPlanilla.Numero, Editable: true),
            new ColumnaPlanilla("Activo", Editable: true, Lista: PlantillaCorreccion.ListaSiNo),
            new ColumnaPlanilla("Notas", Editable: true),
            new ColumnaPlanilla(PerfilPlanilla.EncabezadoControl, TipoColumnaPlanilla.Control),
        ],
        [
            ["15", "011 4567-8900", "1500,50", "SI", "=SUMA(1;2)", "firma-1"],
            ["16", "0800", "", "NO", "", "firma-2"],
        ],
        ["Paso uno."],
        new Dictionary<string, IReadOnlyList<ValorLista>> { [PlantillaCorreccion.ListaSiNo] = [new("SI"), new("NO")] },
        proteger);

    [Fact]
    public void Excel_YCsv_SeLeenComoLasMismasCeldas()
    {
        var (excel, errorExcel) = Leer(EscritorPlanilla.Excel(Contenido()));
        var (csv, errorCsv) = Leer(EscritorPlanilla.Csv(Contenido()));

        Assert.Null(errorExcel);
        Assert.Null(errorCsv);
        Assert.True(excel!.EsExcel);
        Assert.False(csv!.EsExcel);
        Assert.Equal(["Id", "Teléfono", "Precio", "Activo", "Notas", PerfilPlanilla.EncabezadoControl], excel.Filas[0].Celdas);
        // Excel conserva el teléfono como texto y el texto que empieza con «=» no es una fórmula.
        Assert.Equal(["15", "011 4567-8900", "1500,5", "SI", "=SUMA(1;2)", "firma-1"], excel.Filas[1].Celdas);
        // El CSV la neutraliza al guardarla (CWE-1236) y el lector la deshace: vuelve el mismo texto.
        Assert.Equal(["15", "011 4567-8900", "1500,50", "SI", "=SUMA(1;2)", "firma-1"], csv.Filas[1].Celdas);
        Assert.Equal(["16", "0800", "", "NO", "", "firma-2"], excel.Filas[2].Celdas);
        Assert.Equal(excel.Filas.Select(f => f.Numero), csv.Filas.Select(f => f.Numero));
    }

    [Fact]
    public void Excel_ProtegeLaReferencia_OcultaLaFirma_YOfreceLasListas()
    {
        using var libro = new XLWorkbook(new MemoryStream(EscritorPlanilla.Excel(Contenido())));
        var datos = libro.Worksheet(LectorPlanilla.HojaDatos);

        Assert.True(datos.IsProtected);
        Assert.True(datos.Cell(2, 1).Style.Protection.Locked);
        Assert.False(datos.Cell(2, 2).Style.Protection.Locked);
        Assert.True(datos.Column(6).IsHidden);
        Assert.Equal("@", datos.Cell(2, 2).Style.NumberFormat.Format);
        var desplegable = Assert.Single(datos.DataValidations, v => v.Ranges.Any(r => r.RangeAddress.FirstAddress.ColumnNumber == 4));
        Assert.Equal(XLAllowedValues.List, desplegable.AllowedValues);
        Assert.Equal($"'{EscritorPlanilla.HojaListas}'!$A$2:$A$3", desplegable.Value);
        Assert.True(libro.TryGetWorksheet(EscritorPlanilla.HojaListas, out _));
        Assert.True(libro.TryGetWorksheet(EscritorPlanilla.HojaInstrucciones, out _));
    }

    [Theory]
    [InlineData(1500d, "1500")]
    [InlineData(0.5d, "0,5")]
    [InlineData(1358.016d, "1358,0160")]
    [InlineData(1500.5d, "1500,5")]
    [InlineData(7790001234567d, "7790001234567")]
    public void NumeroDeExcel_NuncaQuedaAmbiguo(double numero, string esperado)
    {
        Assert.Equal(esperado, LectorPlanilla.Numero(numero));
        Assert.Null(PlantillaCorreccion.LeerImporte(LectorPlanilla.Numero(numero), out var leido));
        Assert.Equal((decimal)numero, leido);
    }

    [Fact]
    public void Formula_ValePorElResultadoQueGuardoExcel_YUnErrorRechazaElArchivo()
    {
        static byte[] Libro(string formula)
        {
            using var libro = new XLWorkbook();
            var hoja = libro.AddWorksheet("Datos");
            hoja.Cell(1, 1).Value = "Precio";
            hoja.Cell(2, 1).Value = 1000;
            hoja.Cell(3, 1).FormulaA1 = formula;
            using var salida = new MemoryStream();
            libro.SaveAs(salida, new SaveOptions { EvaluateFormulasBeforeSaving = true });
            return salida.ToArray();
        }

        var (hoja, error) = Leer(Libro("A2*1.1"));
        Assert.Null(error);
        Assert.Equal("1100", hoja!.Filas[2].Celdas[0]);

        var (_, conError) = Leer(Libro("A2/0"));
        Assert.Contains("A3", conError);
        Assert.Contains("error de Excel", conError);
    }

    [Fact]
    public void NoSeLeen_LosLibrosConMacros_NiLosXls_NiUnZipDesmedido()
    {
        Assert.Contains("macros", Leer(Zip(("xl/workbook.xml", 10), ("xl/vbaProject.bin", 10))).Error);
        Assert.Contains("97-2003", Leer([0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1, 0, 0]).Error);
        Assert.Contains("demasiado grande", Leer(Zip(("xl/workbook.xml", 10), ("xl/worksheets/sheet1.xml", LectorPlanilla.MaximoDescomprimido + 1))).Error);
        Assert.Contains("no es un libro de Excel", Leer(Zip(("otra/cosa.txt", 10))).Error);
        Assert.Contains("no se pudo abrir", Leer(Zip(("xl/workbook.xml", 10))).Error);
    }

    [Fact]
    public void Excel_ConDemasiadasFilas_SeCortaAlLeer() =>
        Assert.Contains("el máximo es 1", Leer(EscritorPlanilla.Excel(Contenido()), maximoFilas: 1).Error);

    [Fact]
    public void Csv_ConDemasiadasFilas_SeCortaAlLeer()
    {
        Assert.Contains("el máximo es 1", Leer(EscritorPlanilla.Csv(Contenido()), maximoFilas: 1).Error);
        Assert.Null(Leer(EscritorPlanilla.Csv(Contenido()), maximoFilas: 2).Error);
    }

    [Theory]
    [InlineData("'Casa del Sol")]
    [InlineData("'=x")]
    [InlineData("''=1+1")]
    [InlineData("=SUMA(1;2)")]
    public void UnTextoQueEmpiezaConApostrofoOIgual_VuelveIgual_EnExcelYEnCsv(string valor)
    {
        // Un dato guardado así (por ejemplo, importado del sistema anterior) no puede aparecer como un cambio al volver a subir
        // la planilla: Excel toma el primer apóstrofo como prefijo de texto y el CSV neutraliza las fórmulas.
        var contenido = Contenido() with { Filas = [["15", valor, "", "SI", valor, "firma-1"]] };
        var (excel, _) = Leer(EscritorPlanilla.Excel(contenido));
        var (csv, _) = Leer(EscritorPlanilla.Csv(contenido));

        Assert.Equal(valor, excel!.Filas[1].Celdas[1]);
        Assert.Equal(valor, excel.Filas[1].Celdas[4]);
        Assert.Equal(valor, csv!.Filas[1].Celdas[1]);
        Assert.Equal(valor, csv.Filas[1].Celdas[4]);
    }

    private static byte[] Zip(params (string Nombre, long Bytes)[] entradas)
    {
        using var salida = new MemoryStream();
        using (var zip = new ZipArchive(salida, ZipArchiveMode.Create, leaveOpen: true))
        {
            var bloque = new byte[1024 * 1024];
            foreach (var (nombre, bytes) in entradas)
            {
                using var contenido = zip.CreateEntry(nombre, CompressionLevel.Fastest).Open();
                for (var restante = bytes; restante > 0; restante -= bloque.Length)
                    contenido.Write(bloque, 0, (int)Math.Min(bloque.Length, restante));
            }
        }
        return salida.ToArray();
    }

    [Fact]
    public void Csv_EnAnsi_SeLeeConSusTildes()
    {
        var ansi = CodePagesEncodingProvider.Instance.GetEncoding(1252)!;
        var (hoja, error) = Leer(ansi.GetBytes("Id;Razón social\r\n1;Pérez\r\n"));

        Assert.Null(error);
        Assert.True(hoja!.Ansi);
        Assert.Equal(["1", "Pérez"], hoja.Filas[1].Celdas);
    }

    // ---- Columnas de «Cambiar datos» ------------------------------------------------------------------------------------

    [Fact]
    public void CambiarDatos_SumaActivo_YNoTraeLoQueNoSeEditaPorPlanilla()
    {
        foreach (var entidad in PerfilPlanilla.Datos.Entidades)
        {
            var encabezados = PerfilPlanilla.Datos.Encabezados(entidad);
            Assert.Equal("Id", encabezados[0]);
            Assert.Equal(PerfilPlanilla.EncabezadoControl, encabezados[^1]);
            Assert.Contains("Activo", encabezados);
            Assert.DoesNotContain("Estado", encabezados);
            Assert.Equal(encabezados.Count, encabezados.Distinct().Count());
            // Las columnas de Calidad siguen siendo un subconjunto: la misma clave lee lo mismo en las dos planillas.
            Assert.All(PlantillaCorreccion.De(entidad).Campos.Where(c => !c.EsImporte),
                c => Assert.Contains(PerfilPlanilla.Datos.Campos(entidad), d => d.Clave == c.Clave));
        }
        // D3: ni documento ni CUIL del cliente; ni código, alícuota, stock ni precios del producto.
        Assert.DoesNotContain(PerfilPlanilla.Datos.Campos(EntidadMaestra.Cliente), c => c.Clave is "NumeroDocumento" or "TipoDocumento" or "CuilCuit");
        Assert.DoesNotContain(PerfilPlanilla.Datos.Campos(EntidadMaestra.Producto),
            c => c.Clave is "Codigo" or "AlicuotaIVAId" or "StockActual" or "PrecioVenta" or "PrecioCompra");
    }

    private static Interpretacion Interpretar(EntidadMaestra entidad, string clave, string celda, AuditableEntity actual, ContextoCorreccion? ctx = null) =>
        PlantillaCorreccion.De(entidad).Interpretar(
            PerfilPlanilla.Datos.Campos(entidad).Single(c => c.Clave == clave), celda, Registro(actual), ctx ?? new ContextoCorreccion());

    private static RegistroCorregible Registro(AuditableEntity entidad) => new()
    {
        Id = 1, Version = [1], Nombre = "Registro", Activo = true, Valores = new Dictionary<string, string>(), Entidad = entidad,
    };

    [Fact]
    public void Cliente_LeeActivo_YLaFechaDeNacimientoConLaReglaDelFormulario()
    {
        var cliente = new Cliente();
        Assert.Equal("SI", Interpretar(EntidadMaestra.Cliente, "Activo", "sí", cliente).Valor);
        Assert.Equal("NO", Interpretar(EntidadMaestra.Cliente, "Activo", "no", cliente).Valor);
        Assert.Contains("SI o NO", Interpretar(EntidadMaestra.Cliente, "Activo", "quizás", cliente).Error);
        Assert.Equal("05/03/1960", Interpretar(EntidadMaestra.Cliente, "FechaNacimiento", "5/3/1960", cliente).Valor);
        Assert.Contains("01/01/1900", Interpretar(EntidadMaestra.Cliente, "FechaNacimiento", "01/01/1800", cliente).Error);
        Assert.Contains("no es una fecha", Interpretar(EntidadMaestra.Cliente, "FechaNacimiento", "ayer", cliente).Error);

        var plantilla = PlantillaCorreccion.De(EntidadMaestra.Cliente);
        plantilla.Asignar(cliente, [new CambioCampo("Activo", "Activo", "SI", "NO"), new CambioCampo("FechaNacimiento", "Fecha", "", "05/03/1960")], new ContextoCorreccion());
        Assert.False(cliente.Activo);
        Assert.Equal(new DateTime(1960, 3, 5), cliente.FechaNacimiento);
    }

    [Fact]
    public void Producto_CambiaDeCategoria_SoloConUnaSubcategoriaDeLaNueva()
    {
        var producto = new Producto { Id = 1, CategoriaId = 10, SubcategoriaId = 2, MarcaId = 5, PrecioVenta = 0m, Activo = false };
        var ctx = new ContextoCorreccion();
        ctx.CategoriaPorCodigo["ELEC"] = (10, true, "Electro");
        ctx.CategoriaPorCodigo["HOGAR"] = (20, true, "Hogar");
        ctx.CategoriaPorCodigo["VIEJA"] = (30, false, "Vieja");
        ctx.SubcategoriaPorCodigo["SUB-E"] = (2, 10);
        ctx.SubcategoriaPorCodigo["SUB-H"] = (9, 20);
        var plantilla = PlantillaCorreccion.De(EntidadMaestra.Producto);
        var registro = Registro(producto);

        Assert.Contains("inactiva", Interpretar(EntidadMaestra.Producto, "Categoria", "vieja", producto, ctx).Error);
        Assert.Contains("No hay una categoría", Interpretar(EntidadMaestra.Producto, "Categoria", "NADA", producto, ctx).Error);

        // Solo la categoría: el producto tiene una subcategoría de la actual.
        var soloCategoria = new List<CambioCampo> { new("Categoria", "Categoría (código)", "ELEC", "HOGAR") };
        Assert.Single(plantilla.RevisarFila(registro, soloCategoria, ctx));

        // Con una subcategoría de la categoría nueva, en la misma fila.
        ctx.CambiosFila = soloCategoria;
        Assert.Equal("SUB-H", Interpretar(EntidadMaestra.Producto, "Subcategoria", "sub-h", producto, ctx).Valor);
        Assert.Contains("no es de la categoría", Interpretar(EntidadMaestra.Producto, "Subcategoria", "SUB-E", producto, ctx).Error);
        var conSubcategoria = new List<CambioCampo>(soloCategoria) { new("Subcategoria", "Subcategoría (código)", "SUB-E", "SUB-H") };
        Assert.Empty(plantilla.RevisarFila(registro, conSubcategoria, ctx));
        plantilla.Asignar(producto, conSubcategoria, ctx);
        Assert.Equal((20, (int?)9), (producto.CategoriaId, producto.SubcategoriaId));

        // Volver a vender un producto sin precio, no.
        Assert.Contains(plantilla.RevisarFila(registro, [new CambioCampo("Activo", "Activo", "NO", "SI")], ctx), e => e.Contains("precio de venta"));
    }

    [Fact]
    public void Producto_StockMinimoYComision_ConLosLimitesDelFormulario()
    {
        var producto = new Producto();
        Assert.Equal("2,5", Interpretar(EntidadMaestra.Producto, "StockMinimo", "2,50", producto).Valor);
        Assert.NotNull(Interpretar(EntidadMaestra.Producto, "ComisionPorcentaje", "150", producto).Error);
        Assert.Contains("no es un número", Interpretar(EntidadMaestra.Producto, "StockMinimo", "muchos", producto).Error);
    }
}
