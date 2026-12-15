using Microsoft.Data.SqlClient;
using Xunit;

namespace TheBuryProject.Tests.Concurrency;

/// <summary>
/// Ejecuta un diagnóstico de solo lectura de <c>scripts/sql/</c> (sin GO) y devuelve sus dos resultados: el resumen por control
/// (Control, Tipo, …, Hallazgos en la cuarta columna) y el detalle (filas crudas), más los PRINT. También calcula una huella de
/// tablas para comprobar que el script no escribió nada.
/// </summary>
internal static class ScriptDiagnosticoSql
{
    internal sealed record FilaResumen(string Control, string Tipo, int Hallazgos);
    internal sealed record Resultado(List<FilaResumen> Resumen, List<object?[]> Detalle, string Mensajes);

    internal static string Ruta(string archivo)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "TheBuryProyect.csproj")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "scripts", "sql", archivo);
    }

    internal static async Task<Resultado> EjecutarAsync(string connectionString, string archivo)
    {
        var mensajes = new List<string>();
        await using var cn = new SqlConnection(connectionString);
        cn.InfoMessage += (_, e) => mensajes.Add(e.Message);
        await cn.OpenAsync();
        await using var cmd = new SqlCommand(await File.ReadAllTextAsync(Ruta(archivo)), cn) { CommandTimeout = 120 };
        await using var rd = await cmd.ExecuteReaderAsync();

        var resumen = new List<FilaResumen>();
        while (await rd.ReadAsync())
            resumen.Add(new FilaResumen(rd.GetString(0), rd.GetString(1), rd.GetInt32(3)));

        Assert.True(await rd.NextResultAsync(), $"{archivo} no devolvió el detalle");
        var detalle = new List<object?[]>();
        while (await rd.ReadAsync())
        {
            var fila = new object?[rd.FieldCount];
            for (var i = 0; i < rd.FieldCount; i++)
                fila[i] = rd.IsDBNull(i) ? null : rd.GetValue(i);
            detalle.Add(fila);
        }
        while (await rd.NextResultAsync()) { }
        await rd.CloseAsync();

        return new Resultado(resumen, detalle, string.Join("\n", mensajes));
    }

    internal static async Task<string> HuellaAsync(string connectionString, params string[] tablas)
    {
        await using var cn = new SqlConnection(connectionString);
        await cn.OpenAsync();
        var partes = new List<string>();
        foreach (var tabla in tablas)
        {
            await using var cmd = new SqlCommand($"SELECT COUNT_BIG(*), CHECKSUM_AGG(BINARY_CHECKSUM(*)) FROM [{tabla}]", cn);
            await using var rd = await cmd.ExecuteReaderAsync();
            await rd.ReadAsync();
            partes.Add($"{tabla}:{rd.GetInt64(0)}:{(rd.IsDBNull(1) ? 0 : rd.GetInt32(1))}");
        }
        return string.Join("|", partes);
    }
}
