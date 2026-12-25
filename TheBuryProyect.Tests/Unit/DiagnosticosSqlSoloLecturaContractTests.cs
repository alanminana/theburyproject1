using System.Text.RegularExpressions;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// Cierre integral final (B4, B5): los diagnósticos de <c>scripts/sql/</c> que se corren sobre bases reales son de SOLO LECTURA.
/// Sin base: verifica el texto de cada script para que nadie le agregue una escritura sin darse cuenta, y que cada control
/// declarado tenga su consulta. El comportamiento con datos sintéticos lo prueban <c>DiagnosticoUnidadesSerieSqlServerTests</c> y
/// <c>DiagnosticoDocumentosSqlServerTests</c> (SQL Server descartable).
/// </summary>
public class DiagnosticosSqlSoloLecturaContractTests
{
    public static TheoryData<string, string, int> Scripts => new()
    {
        { "diagnostico-unidades-serie.sql", "UNI", 13 },
        { "documentos-diagnostico-referencias.sql", "DOC", 12 }
    };

    public static TheoryData<string> SoloLectura => new()
    {
        "diagnostico-unidades-serie.sql",
        "documentos-diagnostico-referencias.sql",
        "documentos-cliente-rutas-compartidas.sql",
        "documentos-cliente-listado-archivos.sql",
        "consulta-cuentas-2fa.sql",
        // CRE-UX-01: simulación del vencimiento de ventas a crédito sin confirmar (la compara VencimientoCreditosSqlServerTests).
        "creditos-vencimiento-simulacion.sql",
        // QA-006: devoluciones de cambio aprobadas y salidas manuales posteriores (PR-07 bis de preparacion-produccion.md).
        "devoluciones-cambio-aprobadas-consulta.sql"
    };

    private static string LeerScript(string archivo)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "TheBuryProyect.csproj")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return File.ReadAllText(Path.Combine(dir!.FullName, "scripts", "sql", archivo));
    }

    private static string SinComentarios(string sql) =>
        Regex.Replace(Regex.Replace(sql, @"/\*.*?\*/", "", RegexOptions.Singleline), @"--[^\r\n]*", "");

    [Theory(DisplayName = "B4/B5 el diagnóstico no escribe en ninguna tabla de la base")]
    [MemberData(nameof(SoloLectura))]
    public void Script_EsDeSoloLectura(string archivo)
    {
        var sql = SinComentarios(LeerScript(archivo));

        Assert.DoesNotMatch(@"(?i)\b(UPDATE|DELETE|MERGE|TRUNCATE|DROP|ALTER|CREATE|EXEC|EXECUTE|GRANT|REVOKE|DENY|BACKUP|RESTORE|DBCC|INTO\s+#)\b", sql);
        Assert.DoesNotMatch(@"(?i)\bSELECT\b[^;]*\bINTO\b", sql);
        // Los únicos INSERT van a las variables de tabla del propio script.
        foreach (Match m in Regex.Matches(sql, @"(?i)\bINSERT\s+(INTO\s+)?(\S+)"))
            Assert.Contains(m.Groups[2].Value, new[] { "@c", "@d" });
    }

    [Theory(DisplayName = "B4/B5 cada control declarado tiene su consulta y el resumen los informa todos")]
    [MemberData(nameof(Scripts))]
    public void Script_DeclaraYConsultaTodosLosControles(string archivo, string prefijo, int controles)
    {
        var sql = LeerScript(archivo);
        var declarados = Regex.Matches(sql, $@"\(\d+,\s+N'({prefijo}-[A-Z]?\d{{1,2}})'").Select(m => m.Groups[1].Value).ToList();

        Assert.Equal(controles, declarados.Count);
        Assert.Equal(declarados.Count, declarados.Distinct().Count());

        // Las consultas empiezan en el primer INSERT @d: cada control declarado debe aparecer ahí (no solo en la lista).
        var codigo = SinComentarios(sql);
        var consultas = codigo[codigo.IndexOf("INSERT @d", StringComparison.Ordinal)..];
        foreach (var control in declarados)
            Assert.Contains($"N'{control}'", consultas);
        Assert.Contains("PRINT N'RESULTADO: sin inconsistencias.'", sql);
    }
}
