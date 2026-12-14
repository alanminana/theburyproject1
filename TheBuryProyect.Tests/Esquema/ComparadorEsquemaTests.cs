using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Tests.E2ESeeding;

namespace TheBuryProject.Tests.Esquema;

/// <summary>
/// El comparador de esquema sin SQL Server: normalización de expresiones, clasificación contra la línea base y lectura de la exportación.
/// Contra una base real (siempre descartable) lo prueba <see cref="EsquemaSqlServerTests"/>.
/// </summary>
public class ComparadorEsquemaTests
{
    // Un contexto de SQL Server que nunca se conecta: construir el modelo no abre la base.
    private static readonly Lazy<EsquemaComparable> Modelo = new(() =>
    {
        using var context = new AppDbContext(
            new DbContextOptionsBuilder<AppDbContext>().UseSqlServer("Server=127.0.0.1,1;Database=sin-conexion;Connect Timeout=1").Options);
        return EsquemaComparable.DesdeModelo(context);
    });

    internal static string Archivo(string nombre)
    {
        var raiz = new DirectoryInfo(AppContext.BaseDirectory);
        while (raiz != null && !File.Exists(Path.Combine(raiz.FullName, "TheBuryProyect.csproj"))) raiz = raiz.Parent;
        return Path.Combine(raiz?.FullName ?? throw new DirectoryNotFoundException("No se encontró la raíz del repositorio."), "scripts", "qa", "esquema", nombre);
    }

    [Theory]
    // Lo que escribe el modelo (izquierda) y lo que devuelve sys.* para la misma expresión (derecha).
    [InlineData("[MonedaComercial] IN (0, 1)", "([MonedaComercial]=(1) OR [MonedaComercial]=(0))")]
    [InlineData("[Puntaje] BETWEEN 0 AND 5", "([Puntaje]>=(0) AND [Puntaje]<=(5))")]
    [InlineData("[IsDeleted] = 0 AND [Estado] IN (1, 2)", "([IsDeleted]=(0) AND ([Estado] IN ((1), (2))))")]
    [InlineData("IsDeleted = 0", "([IsDeleted]=(0))")]
    [InlineData("[A] IS NULL OR ([A] >= 0 AND [A] <= 100)", "([A] IS NULL OR [A]>=(0) AND [A]<=(100))")]
    [InlineData("[AjustePorcentaje] >= -100.0000", "([AjustePorcentaje]>=(-100.0000))")]
    [InlineData("[A] = [B] + COALESCE([C], 0)", "([A]=([B]+coalesce([C],(0))))")]
    [InlineData("CAST(0 AS bit)", "(CONVERT([bit],(0)))")]
    [InlineData("GETUTCDATE()", "(getutcdate())")]
    [InlineData("[Estado] <> 4", "([Estado]!=(4))")]
    public void Normalizar_LaMismaExpresion_DaLoMismo(string modelo, string fisica) =>
        Assert.Equal(ExpresionSql.Normalizar(modelo), ExpresionSql.Normalizar(fisica));

    [Theory]
    // Los paréntesis con significado, los valores y los textos no se pierden al normalizar.
    [InlineData("[A] = 1 AND ([B] = 1 OR [C] = 1)", "[A] = 1 AND [B] = 1 OR [C] = 1")]
    [InlineData("NOT ([A] = 1 AND [B] = 1)", "NOT [A] = 1 AND [B] = 1")]
    [InlineData("[A] - ([B] - [C]) > 0", "[A] - [B] - [C] > 0")]
    [InlineData("[A] >= 0", "[A] > 0")]
    [InlineData("[A] IS NULL", "[A] IS NOT NULL")]
    [InlineData("[A] IN (0, 1)", "[A] IN (0, 2)")]
    [InlineData("[A] = N'Sí'", "[A] = N'sí'")]
    [InlineData("[A] BETWEEN 0 AND 5", "[A] NOT BETWEEN 0 AND 5")]
    public void Normalizar_ExpresionesConOtroSignificado_NoLasIguala(string a, string b)
    {
        Assert.NotEqual(ExpresionSql.Normalizar(a), ExpresionSql.Normalizar(b));
        Assert.DoesNotContain(ExpresionSql.SinInterpretar, ExpresionSql.Normalizar(a) + ExpresionSql.Normalizar(b));
    }

    [Fact]
    public void Normalizar_LoQueNoEntiende_LoMarcaYLoComparaComoTexto()
    {
        var caso = ExpresionSql.Normalizar("CASE  WHEN [A] = 1 THEN 1 ELSE 0 END = 1");
        Assert.StartsWith(ExpresionSql.SinInterpretar, caso);
        Assert.Equal(caso, ExpresionSql.Normalizar("CASE WHEN [A] = 1 THEN 1 ELSE 0 END = 1"));
    }

    [Theory]
    [InlineData("CAST(1 AS bit)", "((1))", "bit", true)]
    [InlineData("0", "((0.0))", "decimal(18,2)", true)]
    [InlineData("0", "((1))", "decimal(18,2)", false)]
    [InlineData("N'UN'", "(N'UN')", "nvarchar(20)", true)]
    [InlineData("N'0'", "(N'0.0')", "nvarchar(20)", false)]
    public void NormalizarDefault_ComparaPorValorSoloEnColumnasNumericas(string a, string b, string tipo, bool iguales) =>
        Assert.Equal(iguales, ExpresionSql.NormalizarDefault(a, tipo) == ExpresionSql.NormalizarDefault(b, tipo));

    [Fact]
    public void TodasLasExpresionesDelModeloSeInterpretan() =>
        Assert.DoesNotContain(Modelo.Value.Objetos, o => o.Huella.Contains(ExpresionSql.SinInterpretar));

    [Fact]
    public void ElModeloNoTieneCambiosSinMigracion()
    {
        using var context = new AppDbContext(
            new DbContextOptionsBuilder<AppDbContext>().UseSqlServer("Server=127.0.0.1,1;Database=sin-conexion;Connect Timeout=1").Options);
        Assert.False(context.Database.HasPendingModelChanges());
    }

    [Fact]
    public void ElModeloContraSiMismo_NoTieneDiferencias()
    {
        Assert.Empty(ComparadorEsquema.Comparar(Modelo.Value, Modelo.Value, LineaBase.Vacia).Hallazgos);
        // Sin esta cuenta, un modelo leído vacío también daría cero diferencias.
        Assert.True(Modelo.Value.Objetos.Count(o => o.Clase == "TABLA") > 140);
    }

    public static TheoryData<string, string, string, string> Cambios()
    {
        var m = Modelo.Value;
        string De(string clase, string propiedad, string valor) => m.Objetos.First(o => o.Clase == clase && o.Propiedades.GetValueOrDefault(propiedad) == valor).Ruta;
        return new()
        {
            { "COLUMNA", De("COLUMNA", "tipo", "int"), "tipo", "bigint" },
            { "COLUMNA", De("COLUMNA", "nulabilidad", "NULL"), "nulabilidad", "NOT NULL" },
            { "COLUMNA", De("COLUMNA", "identidad", "1,1"), "identidad", "(no)" },
            { "COLUMNA", De("COLUMNA", "DEFAULT", EsquemaComparable.SinDefault), "DEFAULT", "0" },
            { "COLUMNA", De("COLUMNA", "DEFAULT", "0"), "DEFAULT", EsquemaComparable.SinDefault },
            { "PK", m.Objetos.First(o => o.Clase == "PK").Ruta, "clase", "NONCLUSTERED" },
            { "INDICE", De("INDICE", "único", "sí"), "único", "no" },
            { "INDICE", De("INDICE", "único", "no"), "INCLUDE", "Id" },
            { "CHECK", m.Objetos.First(o => o.Clase == "CHECK").Ruta, "estado", "deshabilitada" },
            { "FK", De("FK", "ON DELETE", "NO ACTION"), "ON DELETE", "CASCADE" },
        };
    }

    [Theory, MemberData(nameof(Cambios))]
    public void UnaPropiedadCambiada_EsUnaSolaDiferenciaNueva(string clase, string ruta, string propiedad, string valor)
    {
        var fisico = Modelo.Value.Copiar(objetos =>
        {
            var i = objetos.FindIndex(o => o.Clase == clase && o.Ruta == ruta);
            objetos[i] = objetos[i] with { Propiedades = new(objetos[i].Propiedades) { [propiedad] = valor } };
        });
        var r = ComparadorEsquema.Comparar(Modelo.Value, fisico, LineaBase.Vacia);
        var d = Assert.Single(r.Nuevas);
        Assert.Equal((clase, ruta, propiedad, valor), (d.Clase, d.Objeto, d.Propiedad, d.Fisico));
    }

    [Fact]
    public void UnaTablaQueFalta_SeInformaUnaVezYNoPorCadaColumna()
    {
        var tabla = Modelo.Value.Objetos.First(o => o.Clase == "TABLA").Tabla;
        var r = ComparadorEsquema.Comparar(Modelo.Value, Modelo.Value.Copiar(l => l.RemoveAll(o => o.Tabla == tabla)), LineaBase.Vacia);
        Assert.Equal(new Diferencia("TABLA", tabla, "objeto", ComparadorEsquema.Existe, ComparadorEsquema.NoExiste), Assert.Single(r.Nuevas));

        // Lo que ya se conocía de esa tabla no pasa a «resuelto» porque la tabla no esté.
        var columna = Modelo.Value.Objetos.First(o => o.Clase == "COLUMNA" && o.Tabla == tabla);
        var lineaBase = new LineaBase("", [new("cosmética", "motivo de prueba", [new("COLUMNA", columna.Ruta, "nulabilidad", "NULL", "NOT NULL")])]);
        Assert.Equal(EstadoDiferencia.Nueva, Assert.Single(
            ComparadorEsquema.Comparar(Modelo.Value, Modelo.Value.Copiar(l => l.RemoveAll(o => o.Tabla == tabla)), lineaBase).Hallazgos).Estado);
    }

    [Fact]
    public void Historial_DistingueHuecoPendienteYDesconocida()
    {
        var todas = Modelo.Value.Migraciones;
        Diferencia Unica(IEnumerable<string> aplicadas) =>
            Assert.Single(ComparadorEsquema.Comparar(Modelo.Value, Modelo.Value.Copiar(migraciones: aplicadas.ToList()), LineaBase.Vacia).Nuevas);

        Assert.Equal((todas[10], "hueco en el historial"), (Unica(todas.Where((_, i) => i != 10)).Objeto, Unica(todas.Where((_, i) => i != 10)).Propiedad));
        Assert.Equal((todas[^1], "pendiente"), (Unica(todas.SkipLast(1)).Objeto, Unica(todas.SkipLast(1)).Propiedad));
        Assert.Equal("desconocida para este código", Unica(todas.Append("29990101000000_DeOtraVersion")).Propiedad);
        // El mismo id con otra grafía no es otra migración.
        Assert.Empty(ComparadorEsquema.Comparar(Modelo.Value, Modelo.Value.Copiar(migraciones: todas.Select(x => x.ToUpperInvariant()).ToList()), LineaBase.Vacia).Hallazgos);
    }

    [Fact]
    public void LineaBase_ConocidaResueltaYConocidaQueCambioDeValor()
    {
        var indice = Modelo.Value.Objetos.First(o => o.Clase == "INDICE" && o.Propiedades["único"] == "sí");
        EsquemaComparable Con(string filtro) => Modelo.Value.Copiar(l =>
            l[l.IndexOf(indice)] = indice with { Propiedades = new(indice.Propiedades) { ["filtro"] = filtro } });

        var conocida = Assert.Single(ComparadorEsquema.Comparar(Modelo.Value, Con("[x]=1"), LineaBase.Vacia).Nuevas);
        var lineaBase = new LineaBase("", [new("rendimiento", "motivo de prueba", [conocida])]);

        var igual = ComparadorEsquema.Comparar(Modelo.Value, Con("[x]=1"), lineaBase);
        Assert.Equal(("rendimiento", EstadoDiferencia.Conocida), (Assert.Single(igual.Hallazgos).Severidad, igual.Hallazgos[0].Estado));

        // Otro valor en el mismo lugar es NUEVA, y no se cuenta además como resuelta.
        var distinta = Assert.Single(ComparadorEsquema.Comparar(Modelo.Value, Con("[x]=2"), lineaBase).Hallazgos);
        Assert.Equal(EstadoDiferencia.Nueva, distinta.Estado);
        Assert.Contains("era conocida con otro valor", distinta.Motivo);

        Assert.Equal(EstadoDiferencia.Resuelta, Assert.Single(ComparadorEsquema.Comparar(Modelo.Value, Modelo.Value, lineaBase).Hallazgos).Estado);
    }

    [Fact]
    public void LineaBaseVersionada_CadaConocidaTieneSeveridadMotivoYFiguraUnaSolaVez()
    {
        var lineaBase = LineaBase.Leer(Archivo("linea-base.json"));
        var todas = lineaBase.Grupos.SelectMany(g => g.Diferencias).ToList();
        Assert.Equal(todas.Count, todas.Select(d => d.Lugar).Distinct().Count());
        Assert.All(lineaBase.Grupos, g => Assert.Contains(g.Severidad, new[] { "cosmética", "rendimiento", "integridad" }));
        Assert.All(lineaBase.Grupos, g => Assert.False(string.IsNullOrWhiteSpace(g.Motivo)));
        Assert.All(todas, d => Assert.NotEqual(d.Esperado, d.Fisico));
        // Lo esperado se toma del modelo actual: si el modelo cambió, la conocida quedó vieja aunque nadie haya corrido SQL Server.
        var propiedades = Modelo.Value.Objetos.SelectMany(o => o.Propiedades.Select(p => (Lugar: $"{o.Clase}|{o.Ruta}|{p.Key}".ToLowerInvariant(), p.Value))).ToDictionary(x => x.Lugar, x => x.Value);
        Assert.All(todas.Where(d => propiedades.ContainsKey(d.Lugar)), d => Assert.Equal(propiedades[d.Lugar], d.Esperado));
    }

    [Theory]
    [InlineData("""{"tipo":"base","formato":1,"nombre":"X","intercalacion":"C","verDefiniciones":false,"tablas":0}""", "VIEW DEFINITION")]
    [InlineData("""{"tipo":"base","formato":1,"nombre":"X","intercalacion":"C","verDefiniciones":true,"tablas":2}""", "incompleta")]
    [InlineData("""{"tipo":"base","formato":1,"nombre":"X","intercalacion":"C","verDefiniciones":true,"tablas":0}""", "historial")]
    [InlineData("""{"tipo":"historial","existe":false}""", "no es una exportación")]
    [InlineData("""{"tipo":"base","formato":1,"nom""", "cortada")]
    public void UnaExportacionIncompleta_SeRechazaEnVezDeInformarDiferencias(string fila, string motivo) =>
        Assert.Contains(motivo, Assert.Throws<EsquemaNoVerificableException>(() => EsquemaComparable.DesdeCatalogo([fila], "prueba")).Message);

    /// <summary>
    /// Para quien opera: compara con el modelo el archivo exportado con <c>exportar-esquema.sql</c>. No se conecta a ninguna base.
    /// Con QA_ESQUEMA_REFERENCIA (otra exportación) compara dos bases entre sí y no usa la línea base.
    /// </summary>
    [RequiresEnvVarFact("QA_ESQUEMA_ARCHIVO")]
    public void InformeDesdeArchivo()
    {
        var ruta = Environment.GetEnvironmentVariable("QA_ESQUEMA_ARCHIVO")!;
        var referencia = Environment.GetEnvironmentVariable("QA_ESQUEMA_REFERENCIA");
        EsquemaComparable Leer(string archivo) => EsquemaComparable.DesdeCatalogo(File.ReadLines(archivo), Path.GetFileName(archivo));

        var resultado = string.IsNullOrWhiteSpace(referencia)
            ? ComparadorEsquema.Comparar(Modelo.Value, Leer(ruta), LineaBase.Leer(Archivo("linea-base.json")))
            : ComparadorEsquema.Comparar(Leer(referencia), Leer(ruta), LineaBase.Vacia);
        File.WriteAllText(ruta + ".informe.txt", resultado.Informe());
        Assert.True(resultado.Nuevas.Count == 0, $"{resultado.Nuevas.Count} diferencias nuevas. Detalle en {ruta}.informe.txt");
    }
}
