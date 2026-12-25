using System.Text.RegularExpressions;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// DEF-01 (A6): el script para bases existentes crea las 4 acciones documentales con los mismos datos que el sembrador y las otorga
/// por equivalencia (clientes.update/edit → verificar, rechazar y eliminar documentos; documentos.generate → regenerar firmados) a
/// cualquier rol salvo el Vendedor del sistema (P6), sin quitar nada, sin tocar usuarios, sin otros nombres de rol en el código;
/// transaccional, serializado, con ensayo obligatorio e idempotente. El ensayo contra SQL Server real está en
/// Def01PermisosDocumentalesSqlServerTests.
/// </summary>
public class Def01PermisosDocumentalesScriptContractTests
{
    private static string Raiz()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "TheBuryProyect.csproj")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    private static string Script() => File.ReadAllText(Path.Combine(Raiz(), "scripts", "sql", "def01-permisos-documentales.sql"));

    private static string SinComentarios(string sql)
    {
        sql = Regex.Replace(sql, @"/\*.*?\*/", string.Empty, RegexOptions.Singleline);
        return Regex.Replace(sql, @"--[^\r\n]*", string.Empty);
    }

    [Fact]
    public void EsTransaccionalSerializadoConEnsayoObligatorioYVerificacion()
    {
        var sql = Script();
        Assert.Contains("SET XACT_ABORT ON", sql);
        Assert.Contains("BEGIN TRANSACTION", sql);
        Assert.Contains("DECLARE @DryRun bit = $(DryRun);", sql);
        Assert.Contains("ROLLBACK TRANSACTION", sql);
        Assert.Contains("sp_getapplock", sql);
        Assert.Contains("THROW 51080", sql);   // bloqueo de aplicación
        Assert.Contains("THROW 51081", sql);   // falta un módulo
        Assert.Contains("THROW 51082", sql);   // acción existente dada de baja o inactiva: decisión manual
        Assert.Contains("THROW 51083", sql);   // acción repetida en el módulo
        Assert.Contains("THROW 51084", sql);   // verificación previa al commit
    }

    [Fact]
    public void SoloInsertaAccionesYAsignaciones_NoBorraNiTocaUsuarios()
    {
        var sql = SinComentarios(Script());
        // Las palabras clave se buscan fuera de los literales: 'clientes.update' es un permiso, no una sentencia.
        var codigo = Regex.Replace(sql, @"N?'[^']*'", "''");

        Assert.DoesNotMatch(@"(?i)\b(DELETE|UPDATE|DROP|TRUNCATE|ALTER|MERGE)\b", codigo);
        Assert.Single(Regex.Matches(codigo, @"(?i)\bEXEC\b"));
        var destinos = Regex.Matches(sql, @"(?i)\bINSERT\s+(?:INTO\s+)?(\S+)").Select(m => m.Groups[1].Value)
            .Where(t => !t.StartsWith('@')).Distinct().OrderBy(t => t).ToArray();
        Assert.Equal(new[] { "dbo.AccionesModulo", "dbo.RolPermisos" }, destinos);
        Assert.DoesNotMatch(@"(?i)AspNetUser", sql);
        Assert.DoesNotMatch(@"(?i)AspNetRoleClaims", sql);
    }

    // P6 (cierre integral): el único nombre de rol en el código es el del Vendedor del sistema, y solo para EXCLUIRLO de los candidatos
    // (igual que el sembrador). Ningún otro rol se nombra: el resto se otorga por equivalencia.
    [Fact]
    public void SoloNombraAlVendedor_ParaExcluirloDeLosCandidatos()
    {
        var sql = SinComentarios(Script());
        foreach (var rol in new[] { "SuperAdmin", "Administrador", "Gerente", "Cajero", "Contador", "Repositor", "Tecnico" })
            Assert.DoesNotContain($"N'{rol}'", sql);
        Assert.Single(Regex.Matches(sql, "N'Vendedor'"));
        Assert.Matches(@"WHERE ISNULL\(r\.Name, N''\) <> N'Vendedor';", sql);
    }

    [Fact]
    public void LasAccionesSonLasDelSembrador_ConElMismoNombreYOrden()
    {
        var sql = SinComentarios(Script());
        var seeder = File.ReadAllText(Path.Combine(Raiz(), "Data", "Seeds", "RolesPermisosSeeder.cs"));

        var acciones = Regex.Matches(sql, @"\(@Mod(Clientes|Documentos),\s*N'(\w+)',\s*N'([^']+)',\s*(\d+)\)")
            .Select(m => (Modulo: m.Groups[1].Value.ToLowerInvariant(), Clave: m.Groups[2].Value, Nombre: m.Groups[3].Value, Orden: m.Groups[4].Value))
            .ToList();

        Assert.Equal(
            new[] { "clientes.deletedocs", "clientes.rejectdocs", "clientes.verifydocs", "documentos.regeneratesigned" },
            acciones.Select(a => $"{a.Modulo}.{a.Clave}").OrderBy(x => x).ToArray());
        foreach (var a in acciones)
            Assert.Contains($"(\"{a.Nombre}\", \"{a.Clave}\", {a.Orden})", seeder);
    }

    [Fact]
    public void LasEquivalenciasSonExactamenteLasDeLaDecision()
    {
        var sql = SinComentarios(Script());

        var equivalencias = Regex.Matches(sql, @"\(N'(\w+\.\w+)',\s*N'(\w+\.\w+)'\)")
            .Select(m => $"{m.Groups[1].Value}<-{m.Groups[2].Value}")
            .OrderBy(x => x)
            .ToArray();

        Assert.Equal(new[]
        {
            "clientes.deletedocs<-clientes.edit", "clientes.deletedocs<-clientes.update",
            "clientes.rejectdocs<-clientes.edit", "clientes.rejectdocs<-clientes.update",
            "clientes.verifydocs<-clientes.edit", "clientes.verifydocs<-clientes.update",
            "documentos.regeneratesigned<-documentos.generate"
        }, equivalencias);
    }

    [Fact]
    public void NoReviveNiPisaAsignacionesExistentes()
    {
        var sql = SinComentarios(Script());

        // Equivalente vigente (no dado de baja) y ninguna fila previa del permiso nuevo para ese rol, esté vigente o dada de baja.
        Assert.Matches(@"eq\.IsDeleted\s*=\s*0", sql);
        Assert.Matches(@"NOT EXISTS\s*\(\s*SELECT 1 FROM dbo\.RolPermisos x WITH \(UPDLOCK, HOLDLOCK\)", sql);
        Assert.DoesNotMatch(@"x\.IsDeleted\s*=\s*0", sql);
    }
}
