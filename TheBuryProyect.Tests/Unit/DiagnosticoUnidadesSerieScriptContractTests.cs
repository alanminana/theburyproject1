using System.Text.RegularExpressions;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// B5 (cierre integral final): el diagnóstico de unidades con número de serie es de SOLO LECTURA. Sin base: verifica el texto del
/// script para que nadie le agregue una escritura sin darse cuenta. El comportamiento con datos sintéticos lo prueba
/// <c>DiagnosticoUnidadesSerieSqlServerTests</c> (SQL Server descartable).
/// </summary>
public class DiagnosticoUnidadesSerieScriptContractTests
{
    private static string LeerScript()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "TheBuryProyect.csproj")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return File.ReadAllText(Path.Combine(dir!.FullName, "scripts", "sql", "diagnostico-unidades-serie.sql"));
    }

    private static string SinComentarios(string sql) =>
        Regex.Replace(Regex.Replace(sql, @"/\*.*?\*/", "", RegexOptions.Singleline), @"--[^\r\n]*", "");

    [Fact(DisplayName = "B5 el diagnóstico de unidades con serie no escribe en ninguna tabla de la base")]
    public void Script_EsDeSoloLectura()
    {
        var sql = SinComentarios(LeerScript());

        Assert.DoesNotMatch(@"(?i)\b(UPDATE|DELETE|MERGE|TRUNCATE|DROP|ALTER|CREATE|EXEC|EXECUTE|GRANT|REVOKE|DENY|BACKUP|RESTORE|DBCC|INTO\s+#)\b", sql);
        Assert.DoesNotMatch(@"(?i)\bSELECT\b[^;]*\bINTO\b", sql);
        // Los únicos INSERT van a las variables de tabla del propio script.
        foreach (Match m in Regex.Matches(sql, @"(?i)\bINSERT\s+(INTO\s+)?(\S+)"))
            Assert.Contains(m.Groups[2].Value, new[] { "@c", "@d" });
    }

    [Fact(DisplayName = "B5 cada control declarado tiene su consulta y el resumen informa los trece")]
    public void Script_DeclaraYConsultaTodosLosControles()
    {
        var sql = LeerScript();
        var declarados = Regex.Matches(sql, @"\(\d+,\s+N'(UNI-\d{2})'").Select(m => m.Groups[1].Value).ToList();

        Assert.Equal(13, declarados.Count);
        Assert.Equal(declarados.Count, declarados.Distinct().Count());

        // Las consultas empiezan en el primer INSERT @d: cada control declarado debe aparecer ahí (no solo en la lista).
        var codigo = SinComentarios(sql);
        var consultas = codigo[codigo.IndexOf("INSERT @d", StringComparison.Ordinal)..];
        foreach (var control in declarados)
            Assert.Contains($"N'{control}'", consultas);
        Assert.Contains("PRINT N'RESULTADO: sin inconsistencias.'", sql);
    }
}
