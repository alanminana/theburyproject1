using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Tests.E2ESeeding;
using TheBuryProyect.Migrations;

namespace TheBuryProject.Tests.Esquema;

/// <summary>
/// La migración ClienteCondicionIva completa los clientes existentes con la condición fiscal por defecto de la empresa; si no se
/// reconoce, todos quedarían pendientes y sin poder facturarse, así que el arranque no migra sin decidirlo.
/// </summary>
public class CondicionIvaMigracionTests
{
    [Theory]
    [InlineData(0, 9, null, null)]
    [InlineData(3, 1, "CF", null)]
    [InlineData(3, 9, null, "está vacía")]
    [InlineData(3, 9, "   ", "está vacía")]
    [InlineData(3, 9, " Otra cosa ", "(«Otra cosa») no se reconoce")]
    public void Motivo_SoloConClientesQueQuedarianPendientes(int clientes, int condicion, string? texto, string? esperado)
    {
        var motivo = MigracionesGuard.MotivoCondicionIvaPendiente(clientes, condicion, texto);

        if (esperado == null)
        {
            Assert.Null(motivo);
            return;
        }
        Assert.NotNull(motivo);
        Assert.Contains(esperado, motivo);
        Assert.Contains("ClienteCondicionIva", motivo);
        Assert.Contains(MigracionesGuard.ClaveCondicionIvaPendiente, motivo);
        Assert.Contains("No se modificó nada", motivo);
    }
}

/// <summary>Contra SQL Server real (QA_ESQUEMA_SQL, descartable en loopback); cada prueba crea su base TbpIdq_C_* y la borra.</summary>
public class CondicionIvaMigracionSqlServerTests
{
    private static IConfiguration Cfg(bool permitirPendiente = false) => new ConfigurationBuilder().AddInMemoryCollection(
        new Dictionary<string, string?>
        {
            ["Database:AllowMigrations"] = "true",
            [MigracionesGuard.ClaveHabilitacionFase4] = "true",
            [MigracionesGuard.ClaveCondicionIvaPendiente] = permitirPendiente ? "true" : null,
        }).Build();

    private static async Task ConBaseAsync(Func<string, Task> prueba)
    {
        var nombre = "TbpIdq_C_iva_" + Guid.NewGuid().ToString("N")[..8];
        await BaseEsquemaFixture.EjecutarAsync("master", $"CREATE DATABASE [{nombre}];");
        try
        {
            await prueba(nombre);
        }
        finally
        {
            await BaseEsquemaFixture.BorrarAsync(nombre);
        }
    }

    private static async Task<object?> EscalarAsync(string nombre, string sql, string? texto = null)
    {
        await using var c = new SqlConnection(BaseEsquemaFixture.Cadena(nombre));
        await c.OpenAsync();
        await using var cmd = new SqlCommand(sql, c);
        cmd.Parameters.Add(new SqlParameter("@valor", System.Data.SqlDbType.NVarChar, 60) { Value = (object?)texto ?? DBNull.Value });
        var valor = await cmd.ExecuteScalarAsync();
        return valor is DBNull ? null : valor;
    }

    [RequiresEnvVarFact(BaseEsquemaFixture.Variable)]
    public Task ElSqlDeLaMigracion_TraduceIgualQueCondicionesIva() => ConBaseAsync(async nombre =>
    {
        await BaseEsquemaFixture.EjecutarAsync(nombre,
            "CREATE TABLE EmpresasConfiguracion (Id int IDENTITY PRIMARY KEY, CondicionFiscalClientePorDefecto nvarchar(60) NULL); " +
            "INSERT EmpresasConfiguracion (CondicionFiscalClientePorDefecto) VALUES (NULL);");

        string?[] valores =
        [
            "  Consumidor   Final ", "consumidor final", "CF", "cf", "Responsable Inscripto", "IVA  responsable inscripto", "RI",
            "Monotributo", "Monotributista", "Responsable Monotributo", "Exento", "Éxento", "IVA Exento", "", "   ", null, "Otra cosa",
            "Consumidor", "C F"
        ];
        foreach (var valor in valores)
        {
            var sql = await EscalarAsync(nombre,
                "UPDATE EmpresasConfiguracion SET CondicionFiscalClientePorDefecto = @valor; " + ClienteCondicionIva.CondicionDeLaEmpresaSql +
                "\nSELECT @condicion;", valor);
            var esperado = (int?)CondicionesIva.DesdeTexto(valor) ?? 9;
            Assert.True(esperado == (int)sql!, $"«{valor}»: la migración da {sql} y CondicionesIva.DesdeTexto {esperado}");
        }
    });

    [RequiresEnvVarFact(BaseEsquemaFixture.Variable)]
    public Task ConClientesYSinCondicionReconocida_NoSeMigra_SalvoQueSeCargueOSePermita() => ConBaseAsync(async nombre =>
    {
        await using (var ctx = BaseEsquemaFixture.Contexto(nombre))
        {
            var primera = ctx.Database.GetMigrations().First();
            await BaseEsquemaFixture.EjecutarAsync(nombre,
                "CREATE TABLE __EFMigrationsHistory (MigrationId nvarchar(150) PRIMARY KEY, ProductVersion nvarchar(32) NOT NULL); " +
                $"INSERT __EFMigrationsHistory VALUES (N'{primera}', N'10.0.0'); " +
                "CREATE TABLE Clientes (Id int PRIMARY KEY); INSERT Clientes VALUES (1), (2); " +
                "CREATE TABLE EmpresasConfiguracion (Id int IDENTITY PRIMARY KEY, CondicionFiscalClientePorDefecto nvarchar(60) NULL); " +
                "INSERT EmpresasConfiguracion (CondicionFiscalClientePorDefecto) VALUES (NULL);");
        }

        async Task<string?> IntentarAsync(IConfiguration cfg)
        {
            await using var ctx = BaseEsquemaFixture.Contexto(nombre);
            try
            {
                await MigracionesGuard.AsegurarAutorizadoAsync(ctx, cfg);
                return null;
            }
            catch (MigracionesNoAutorizadasException ex)
            {
                return ex.Message;
            }
        }
        Task CondicionAsync(string? texto) => EscalarAsync(nombre, "UPDATE EmpresasConfiguracion SET CondicionFiscalClientePorDefecto = @valor;", texto);

        var vacia = await IntentarAsync(Cfg());
        Assert.NotNull(vacia);
        Assert.Contains("está vacía", vacia);
        Assert.Contains("sus 2 clientes", vacia);

        await CondicionAsync("Otra cosa");
        Assert.Contains("(«Otra cosa») no se reconoce", await IntentarAsync(Cfg()));

        await CondicionAsync("  consumidor final ");
        Assert.Null(await IntentarAsync(Cfg()));

        await CondicionAsync(null);
        Assert.Null(await IntentarAsync(Cfg(permitirPendiente: true)));

        await EscalarAsync(nombre, "DELETE Clientes;");
        Assert.Null(await IntentarAsync(Cfg()));

        // La condición de la empresa todavía no existe en una base vieja: nacería vacía.
        await EscalarAsync(nombre, "INSERT Clientes VALUES (1); ALTER TABLE EmpresasConfiguracion DROP COLUMN CondicionFiscalClientePorDefecto;");
        Assert.Contains("está vacía", await IntentarAsync(Cfg()));

        // Solo se leyó: el historial sigue con la única migración.
        Assert.Equal(1, (int)(await EscalarAsync(nombre, "SELECT COUNT(*) FROM __EFMigrationsHistory;"))!);
    });
}
