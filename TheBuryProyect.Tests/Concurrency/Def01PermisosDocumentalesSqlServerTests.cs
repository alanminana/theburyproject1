using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data;
using TheBuryProject.Data.Seeds;
using Xunit;

namespace TheBuryProject.Tests.Concurrency;

// ---------------------------------------------------------------------------------------------
// DEF-01 (A6): ensayo de scripts/sql/def01-permisos-documentales.sql contra SQL Server REAL, sobre el esquema completo (todas las
// migraciones) y el sembrador actual, en un catálogo descartable propio ("<catálogo>_def01"). Se reconstruye la base ANTERIOR al cambio
// (sin las 4 acciones ni sus asignaciones), con roles propios y un permiso quitado por el propietario, y se comprueba: el ensayo
// (DryRun=1) no deja cambios; la aplicación otorga exactamente por equivalencia; la segunda corrida no inserta nada; un permiso nuevo
// quitado después no se revive; y el sembrador, corrido después, otorga por la misma equivalencia (nada para revisar).
//
// Mismo gate que los demás harness: QA_RELEASE_TURNO=1 + QA_FIN_CONC_SQL con catálogo "qa_fin_conc*". Con DEF01_CONSERVAR_CATALOGO=1
// el catálogo no se borra al terminar (para repetir el ensayo a mano con sqlcmd en el mismo contenedor descartable).
// ---------------------------------------------------------------------------------------------

public class Def01PermisosDocumentalesSqlServerTests
{
    private static readonly string[] Nuevos = ["clientes.verifydocs", "clientes.rejectdocs", "clientes.deletedocs", "documentos.regeneratesigned"];
    private static readonly string[] DeCliente = ["clientes.deletedocs", "clientes.rejectdocs", "clientes.verifydocs"];

    private sealed record Corrida(
        List<(string Rol, string Permiso)> Otorgadas, List<(string Rol, string Permiso)> Omitidas, List<(string Rol, string Permiso)> ParaRevisar,
        int AccionesCreadas, int AsignacionesInsertadas, bool DryRun, string Mensajes);

    private static string Script()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "TheBuryProyect.csproj")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return File.ReadAllText(Path.Combine(dir!.FullName, "scripts", "sql", "def01-permisos-documentales.sql"));
    }

    /// <summary>Ejecuta el script como lo haría sqlcmd -v DryRun=…: es un único lote, sin GO.</summary>
    private static async Task<Corrida> EjecutarScriptAsync(string cs, bool dryRun)
    {
        var mensajes = new StringBuilder();
        await using var cn = new SqlConnection(cs);
        cn.InfoMessage += (_, e) => mensajes.AppendLine(e.Message);
        await cn.OpenAsync();
        await using var cmd = new SqlCommand(Script().Replace("$(DryRun)", dryRun ? "1" : "0", StringComparison.Ordinal), cn) { CommandTimeout = 120 };
        await using var r = await cmd.ExecuteReaderAsync();

        var otorgadas = new List<(string, string)>();
        var omitidas = new List<(string, string)>();
        var revisar = new List<(string, string)>();
        int? creadas = null, insertadas = null;
        bool? ensayo = null;
        do
        {
            var columnas = Enumerable.Range(0, r.FieldCount).Select(r.GetName).ToList();
            while (await r.ReadAsync())
            {
                if (columnas.Contains("PermisoOtorgado")) otorgadas.Add((r.GetString(0), r.GetString(1)));
                else if (columnas.Contains("PermisoOmitido")) omitidas.Add((r.GetString(0), r.GetString(1)));
                else if (columnas.Contains("PermisoSinEquivalente")) revisar.Add((r.GetString(0), r.GetString(1)));
                else if (columnas.Contains("AccionesCreadas"))
                {
                    creadas = r.GetInt32(r.GetOrdinal("AccionesCreadas"));
                    insertadas = r.GetInt32(r.GetOrdinal("AsignacionesInsertadas"));
                    ensayo = r.GetBoolean(r.GetOrdinal("DryRun"));
                }
            }
        } while (await r.NextResultAsync());

        Assert.True(creadas.HasValue, "El script no devolvió el resumen.");
        return new Corrida(Ordenar(otorgadas), Ordenar(omitidas), Ordenar(revisar), creadas!.Value, insertadas!.Value, ensayo!.Value, mensajes.ToString());
    }

    private static List<(string Rol, string Permiso)> Ordenar(List<(string Rol, string Permiso)> filas) =>
        filas.OrderBy(f => f.Rol, StringComparer.Ordinal).ThenBy(f => f.Permiso, StringComparer.Ordinal).ToList();

    private static async Task EjecutarAsync(SqlConnection cn, string sql)
    {
        await using var cmd = new SqlCommand(sql, cn);
        await cmd.ExecuteNonQueryAsync();
    }

    private static async Task<T> EscalarAsync<T>(SqlConnection cn, string sql)
    {
        await using var cmd = new SqlCommand(sql, cn);
        return (T)Convert.ChangeType((await cmd.ExecuteScalarAsync())!, typeof(T));
    }

    /// <summary>Conteos y suma de control de las dos tablas que el script puede tocar.</summary>
    private static async Task<string> HuellaAsync(string cs)
    {
        await using var cn = new SqlConnection(cs);
        await cn.OpenAsync();
        return await EscalarAsync<string>(cn,
            "SELECT CONCAT((SELECT COUNT(*) FROM AccionesModulo), '|', (SELECT CHECKSUM_AGG(BINARY_CHECKSUM(*)) FROM AccionesModulo), '|', " +
            "(SELECT COUNT(*) FROM RolPermisos), '|', (SELECT CHECKSUM_AGG(BINARY_CHECKSUM(*)) FROM RolPermisos))");
    }

    /// <summary>Permisos nuevos vigentes del rol, ordenados.</summary>
    private static async Task<string[]> NuevosVigentesAsync(SqlConnection cn, string rol)
    {
        await using var cmd = new SqlCommand(
            "SELECT rp.ClaimValue FROM RolPermisos rp JOIN AspNetRoles r ON r.Id = rp.RoleId WHERE r.Name = @rol AND rp.IsDeleted = 0", cn);
        cmd.Parameters.AddWithValue("@rol", rol);
        var claims = new List<string>();
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
            claims.Add(r.GetString(0));
        return claims.Where(c => Nuevos.Contains(c, StringComparer.Ordinal)).OrderBy(c => c, StringComparer.Ordinal).ToArray();
    }

    private static string[] Ordenados(IEnumerable<string> claims) => claims.OrderBy(c => c, StringComparer.Ordinal).ToArray();

    /// <summary>Rol propio (creado desde Seguridad) con asignaciones sobre acciones existentes; <c>baja</c> = quitada (IsDeleted=1).</summary>
    private static async Task RolPropioAsync(SqlConnection cn, string nombre, params (string Modulo, string Accion, string Claim, bool Baja)[] permisos)
    {
        var id = Guid.NewGuid().ToString();
        await using (var cmd = new SqlCommand(
                         "INSERT INTO AspNetRoles (Id, Name, NormalizedName, ConcurrencyStamp) VALUES (@id, @n, UPPER(@n), NEWID())", cn))
        {
            cmd.Parameters.AddWithValue("@id", id);
            cmd.Parameters.AddWithValue("@n", nombre);
            await cmd.ExecuteNonQueryAsync();
        }

        foreach (var (modulo, accion, claim, baja) in permisos)
        {
            await using var cmd = new SqlCommand(
                "INSERT INTO RolPermisos (RoleId, ModuloId, AccionId, ClaimValue, CreatedAt, CreatedBy, IsDeleted) " +
                "SELECT @id, m.Id, a.Id, @claim, SYSUTCDATETIME(), N'def01-test', @baja FROM ModulosSistema m JOIN AccionesModulo a ON a.ModuloId = m.Id " +
                "WHERE m.Clave = @m AND a.Clave = @a AND a.IsDeleted = 0", cn);
            cmd.Parameters.AddWithValue("@id", id);
            cmd.Parameters.AddWithValue("@claim", claim);
            cmd.Parameters.AddWithValue("@baja", baja);
            cmd.Parameters.AddWithValue("@m", modulo);
            cmd.Parameters.AddWithValue("@a", accion);
            Assert.Equal(1, await cmd.ExecuteNonQueryAsync());
        }
    }

    private static Task SembrarAsync(AppDbContext ctx) =>
        RolesPermisosSeeder.SeedAsync(ctx, new RoleManager<IdentityRole>(
            new RoleStore<IdentityRole>(ctx), Array.Empty<IRoleValidator<IdentityRole>>(), new UpperInvariantLookupNormalizer(),
            new IdentityErrorDescriber(), NullLogger<RoleManager<IdentityRole>>.Instance));

    [SqlServerConcFact(DisplayName = "DEF01-SQL-01 el script otorga por equivalencia, el ensayo no deja cambios, es idempotente y no revive lo quitado")]
    public async Task Script_OtorgaPorEquivalencia_EnsayoSinCambios_Idempotente_YNoReviveLoQuitado()
    {
        var baseCs = new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable("QA_FIN_CONC_SQL")!);
        var catalogo = baseCs.InitialCatalog + "_def01";
        Assert.StartsWith("qa_fin_conc", catalogo, StringComparison.OrdinalIgnoreCase);
        var rcsi = Environment.GetEnvironmentVariable("QA_FIN_CONC_RCSI") == "1";

        var master = new SqlConnectionStringBuilder(baseCs.ConnectionString) { InitialCatalog = "master" }.ConnectionString;
        await using (var cnMaster = new SqlConnection(master))
        {
            await cnMaster.OpenAsync();
            await EjecutarAsync(cnMaster,
                $"IF DB_ID(N'{catalogo}') IS NOT NULL BEGIN ALTER DATABASE [{catalogo}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{catalogo}]; END; " +
                $"CREATE DATABASE [{catalogo}]; ALTER DATABASE [{catalogo}] SET READ_COMMITTED_SNAPSHOT {(rcsi ? "ON" : "OFF")} WITH ROLLBACK IMMEDIATE;");
            Assert.Equal(rcsi, await EscalarAsync<bool>(cnMaster, $"SELECT is_read_committed_snapshot_on FROM sys.databases WHERE name = N'{catalogo}'"));
        }

        var cs = new SqlConnectionStringBuilder(baseCs.ConnectionString) { InitialCatalog = catalogo }.ConnectionString;
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(cs).Options;
        try
        {
            // 1) Esquema completo y sembrado actual.
            await using (var ctx = new AppDbContext(options))
            {
                await ctx.Database.MigrateAsync();
                await SembrarAsync(ctx);
            }

            // 2) Base ANTERIOR al cambio: sin las 4 acciones ni sus asignaciones. El propietario le había quitado clientes.update al Vendedor y
            //    creó roles propios desde Seguridad.
            var lista = string.Join(", ", Nuevos.Select(n => $"N'{n}'"));
            await using (var cn = new SqlConnection(cs))
            {
                await cn.OpenAsync();
                await EjecutarAsync(cn,
                    "DELETE rp FROM RolPermisos rp JOIN AccionesModulo a ON a.Id = rp.AccionId JOIN ModulosSistema m ON m.Id = a.ModuloId " +
                    $"WHERE m.Clave + N'.' + a.Clave IN ({lista}); " +
                    $"DELETE a FROM AccionesModulo a JOIN ModulosSistema m ON m.Id = a.ModuloId WHERE m.Clave + N'.' + a.Clave IN ({lista}); " +
                    "UPDATE rp SET IsDeleted = 1 FROM RolPermisos rp JOIN AspNetRoles r ON r.Id = rp.RoleId WHERE r.Name = N'Vendedor' AND rp.ClaimValue = N'clientes.update';");
                await RolPropioAsync(cn, "Supervisor documental", ("clientes", "update", "clientes.update", false), ("documentos", "generate", "documentos.generate", false));
                await RolPropioAsync(cn, "Legado edit", ("clientes", "update", "clientes.edit", false));     // claim antiguo, alias de update
                await RolPropioAsync(cn, "Equivalente quitado", ("clientes", "update", "clientes.update", true), ("documentos", "generate", "documentos.generate", true));
                await RolPropioAsync(cn, "Solo lectura", ("clientes", "view", "clientes.view", false), ("clientes", "viewdocs", "clientes.viewdocs", false));
            }

            var esperadas = new List<(string Rol, string Permiso)>();
            foreach (var rol in new[] { "SuperAdmin", "Administrador", "Gerente", "Supervisor documental" })
                esperadas.AddRange(Nuevos.Select(n => (rol, n)));
            esperadas.Add(("Vendedor", "documentos.regeneratesigned"));
            esperadas.AddRange(DeCliente.Select(n => ("Legado edit", n)));
            esperadas = Ordenar(esperadas);
            var antes = await HuellaAsync(cs);

            // 3) Ensayo: informa lo que haría y no deja ningún cambio.
            var ensayo = await EjecutarScriptAsync(cs, dryRun: true);
            Assert.True(ensayo.DryRun);
            Assert.Equal(4, ensayo.AccionesCreadas);
            Assert.Equal(esperadas, ensayo.Otorgadas);
            Assert.Equal(esperadas.Count, ensayo.AsignacionesInsertadas);
            Assert.Contains("DryRun=1", ensayo.Mensajes);
            Assert.Equal(antes, await HuellaAsync(cs));

            // 4) Aplicación: crea las acciones con los datos del sembrador y otorga exactamente por equivalencia.
            var aplicada = await EjecutarScriptAsync(cs, dryRun: false);
            Assert.False(aplicada.DryRun);
            Assert.Equal(4, aplicada.AccionesCreadas);
            Assert.Equal(esperadas, aplicada.Otorgadas);
            Assert.Equal(esperadas.Count, aplicada.AsignacionesInsertadas);
            Assert.Empty(aplicada.ParaRevisar);
            await using (var cn = new SqlConnection(cs))
            {
                await cn.OpenAsync();
                Assert.Equal(4, await EscalarAsync<int>(cn,
                    "SELECT COUNT(*) FROM AccionesModulo a JOIN ModulosSistema m ON m.Id = a.ModuloId WHERE a.Activa = 1 AND a.IsDeleted = 0 AND (" +
                    "(m.Clave = N'clientes' AND ((a.Clave = N'verifydocs' AND a.Nombre = N'Verificar documentos' AND a.Orden = 11) OR " +
                    "(a.Clave = N'rejectdocs' AND a.Nombre = N'Rechazar documentos' AND a.Orden = 12) OR " +
                    "(a.Clave = N'deletedocs' AND a.Nombre = N'Eliminar documentos' AND a.Orden = 13))) OR " +
                    "(m.Clave = N'documentos' AND a.Clave = N'regeneratesigned' AND a.Nombre = N'Regenerar firmados' AND a.Orden = 9))"));

                foreach (var rol in new[] { "SuperAdmin", "Administrador", "Gerente", "Supervisor documental" })
                    Assert.Equal(Ordenados(Nuevos), await NuevosVigentesAsync(cn, rol));
                Assert.Equal(new[] { "documentos.regeneratesigned" }, await NuevosVigentesAsync(cn, "Vendedor"));
                Assert.Equal(Ordenados(DeCliente), await NuevosVigentesAsync(cn, "Legado edit"));
                foreach (var rol in new[] { "Cajero", "Repositor", "Tecnico", "Contador", "Equivalente quitado", "Solo lectura" })
                    Assert.Empty(await NuevosVigentesAsync(cn, rol));
            }

            // 5) Segunda corrida: no inserta nada.
            var segunda = await EjecutarScriptAsync(cs, dryRun: false);
            Assert.Equal(0, segunda.AccionesCreadas);
            Assert.Equal(0, segunda.AsignacionesInsertadas);
            Assert.Empty(segunda.Otorgadas);
            Assert.Empty(segunda.Omitidas);

            // 6) El propietario quita después un permiso nuevo desde Seguridad: el script no lo revive y lo informa.
            await using (var cn = new SqlConnection(cs))
            {
                await cn.OpenAsync();
                await EjecutarAsync(cn,
                    "UPDATE rp SET IsDeleted = 1 FROM RolPermisos rp JOIN AspNetRoles r ON r.Id = rp.RoleId WHERE r.Name = N'Gerente' AND rp.ClaimValue = N'clientes.deletedocs';");
            }
            var tercera = await EjecutarScriptAsync(cs, dryRun: false);
            Assert.Equal(0, tercera.AsignacionesInsertadas);
            Assert.Equal(new List<(string, string)> { ("Gerente", "clientes.deletedocs") }, tercera.Omitidas);
            await using (var cn = new SqlConnection(cs))
            {
                await cn.OpenAsync();
                Assert.DoesNotContain("clientes.deletedocs", await NuevosVigentesAsync(cn, "Gerente"));
            }

            // 7) Despliegue con el servicio migrate: el sembrador corre después del script. No duplica asignaciones, no revive lo quitado y
            //    otorga por la misma equivalencia que el script: el Vendedor, sin clientes.update, no recibe los permisos de documentos de
            //    cliente (revisión de Codex del candidato 2). El script no encuentra nada para revisar.
            await using (var ctx = new AppDbContext(options))
                await SembrarAsync(ctx);
            await using (var cn = new SqlConnection(cs))
            {
                await cn.OpenAsync();
                Assert.Equal(0, await EscalarAsync<int>(cn,
                    "SELECT COUNT(*) FROM (SELECT RoleId, AccionId FROM RolPermisos GROUP BY RoleId, AccionId HAVING COUNT(*) > 1) d"));
                Assert.DoesNotContain("clientes.deletedocs", await NuevosVigentesAsync(cn, "Gerente"));
                var vendedor = await NuevosVigentesAsync(cn, "Vendedor");
                foreach (var n in DeCliente)
                    Assert.DoesNotContain(n, vendedor);
            }
            var revision = await EjecutarScriptAsync(cs, dryRun: true);
            Assert.Equal(0, revision.AsignacionesInsertadas);
            Assert.Empty(revision.ParaRevisar);
        }
        finally
        {
            if (Environment.GetEnvironmentVariable("DEF01_CONSERVAR_CATALOGO") != "1")
            {
                await using var cnMaster = new SqlConnection(master);
                await cnMaster.OpenAsync();
                await EjecutarAsync(cnMaster,
                    $"IF DB_ID(N'{catalogo}') IS NOT NULL BEGIN ALTER DATABASE [{catalogo}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{catalogo}]; END;");
            }
        }
    }
}
