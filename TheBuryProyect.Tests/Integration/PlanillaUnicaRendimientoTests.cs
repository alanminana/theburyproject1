using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using TheBuryProject.Models.Enums;
using TheBuryProject.Tests.Helpers;
using Xunit.Abstractions;
using static TheBuryProject.Tests.Helpers.PlanillaUnicaPrueba;

namespace TheBuryProject.Tests.Integration;

// Medición, no regresión: corre solo con QA_PLANILLA_UNICA_PERF=1.

public sealed class PlanillaUnicaRendimientoFactAttribute : FactAttribute
{
    public PlanillaUnicaRendimientoFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("QA_PLANILLA_UNICA_PERF") != "1")
            Skip = "Medición: requiere QA_PLANILLA_UNICA_PERF=1.";
    }
}

/// <summary>
/// Q-43: cuánto tarda la planilla única con una carga del tamaño de la real (3.334 clientes, todos sintéticos) en SQLite: la vista
/// previa y «Aplicar» de la carga inicial (todo altas), la misma planilla subida otra vez (todo sin cambios) y un cambio en todos.
/// El objetivo es menos de 60 s por paso; los tiempos salen en la salida de la prueba.
/// </summary>
/// <remarks>
/// <c>$env:QA_PLANILLA_UNICA_PERF='1'; dotnet test --filter "FullyQualifiedName~PlanillaUnicaRendimientoTests" --logger "console;verbosity=detailed"</c>
/// </remarks>
[Collection("HttpIntegration")]
public class PlanillaUnicaRendimientoTests
{
    private const int Clientes = 3_334;
    private readonly ITestOutputHelper _salida;

    public PlanillaUnicaRendimientoTests(ITestOutputHelper salida) => _salida = salida;

    /// <summary>Un apellido de solo letras, distinto para cada número.</summary>
    private static string Letras(int numero)
    {
        var texto = string.Empty;
        for (var n = numero + 26 * 26; n > 0; n /= 26)
            texto = (char)('a' + n % 26) + texto;
        return char.ToUpperInvariant(texto[0]) + texto[1..];
    }

    /// <summary>
    /// La planilla única de <paramref name="cantidad"/> clientes sintéticos (DNI desde 50.000.000), todos en
    /// <paramref name="localidad"/>. Uno de cada tres, sin domicilio ni condición (quedan los provisionales), como la carga real. La usa
    /// también la medición en SQL Server (<c>PlanillaUnicaRendimientoSqlServerTests</c>).
    /// </summary>
    internal static byte[] PlanillaDeClientes(int cantidad, string localidad) =>
        PlanillaUnicaPrueba.Csv(EntidadMaestra.Cliente, Enumerable.Range(0, cantidad).Select(i => (IReadOnlyList<string>)Fila(EntidadMaestra.Cliente,
            ("TipoDocumento", "DNI"), ("NumeroDocumento", (50_000_000 + i).ToString()), ("Apellido", Letras(i)), ("Nombre", "Persona"),
            ("Domicilio", i % 3 == 0 ? "" : $"Calle {i} 100"), ("Localidad", localidad), ("Telefono", $"02226 4{i:D5}"),
            ("CondicionIva", i % 3 == 0 ? "" : "Consumidor Final"))).ToArray());

    [PlanillaUnicaRendimientoFact]
    public async Task TresMilClientes_VistaPreviaYAplicar_TardanMenosDeUnMinutoPorPaso()
    {
        // Sin IClassFixture: xUnit crearía la base aunque la medición esté omitida.
        await using var factory = new CustomWebApplicationFactory();
        var p = new PlanillaUnicaPrueba(factory);
        var inicial = PlanillaDeClientes(Clientes, "Ciudad");
        var cambio = PlanillaDeClientes(Clientes, "Otra ciudad");
        _salida.WriteLine($"Archivo: {Clientes:N0} filas, {inicial.Length / 1024:N0} KB.");

        var tiempos = new List<(string Paso, TimeSpan Tiempo)>();
        async Task<T> MedirAsync<T>(string paso, Func<Task<T>> accion)
        {
            var reloj = Stopwatch.StartNew();
            var resultado = await accion();
            tiempos.Add((paso, reloj.Elapsed));
            _salida.WriteLine($"{paso}: {reloj.Elapsed.TotalSeconds:N1} s");
            return resultado;
        }
        async Task<int> PrepararAsync(string paso, byte[] archivo)
        {
            var (lote, error) = await MedirAsync(paso, () => p.SubirAsync(EntidadMaestra.Cliente, archivo));
            Assert.True(lote != null, error);
            return lote!.Value;
        }

        var altas = await PrepararAsync("Vista previa de la carga inicial (3.334 altas)", inicial);
        var vista = await p.VerAsync(altas);
        Assert.True(vista.SePuedeAplicar, string.Join(" | ", vista.AltasRechazadas.Take(3).SelectMany(f => f.Errores).Select(e => e.Texto)));
        Assert.Equal(Clientes, vista.ParaCrear.Count);
        var (aplicada, error) = await MedirAsync("Aplicar la carga inicial", () => p.AplicarAsync(altas));
        Assert.True(aplicada != null, error);
        Assert.Equal(Clientes, aplicada!.Creados);

        var otraVez = await PrepararAsync("Vista previa de la misma planilla otra vez (3.334 sin cambios)", inicial);
        Assert.Equal(Clientes, (await p.VerAsync(otraVez)).SinCambios.Count);

        var cambios = await PrepararAsync("Vista previa de un cambio en todos (3.334 por documento)", cambio);
        Assert.Equal(Clientes, (await p.VerAsync(cambios)).ACambiar.Count);
        var (modificada, errorCambio) = await MedirAsync("Aplicar el cambio en todos", () => p.AplicarAsync(cambios));
        Assert.True(modificada != null, errorCambio);
        Assert.Equal(Clientes, modificada!.Modificados);
        Assert.Equal(Clientes, await p.LeerAsync(db => db.Clientes.CountAsync(c => c.Localidad == "Otra ciudad")));

        Assert.All(tiempos, t => Assert.True(t.Tiempo < TimeSpan.FromSeconds(60), $"{t.Paso}: {t.Tiempo.TotalSeconds:N1} s"));
    }
}
