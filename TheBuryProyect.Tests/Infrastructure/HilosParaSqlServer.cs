using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace TheBuryProject.Tests.Infrastructure;

/// <summary>
/// Pruebas contra un SQL Server real (variable <c>QA_FIN_CONC_SQL</c>, workflow «FIN SQL Server…»): muchas clases corren a la vez y sus
/// operaciones quedan esperando a propósito en la base (compuertas y locks). En el runner del CI (Linux, 4 núcleos) el grupo de hilos arranca
/// con 4 y crece de a poco; con todas esas esperas se quedaba sin hilos libres y los temporizadores se atrasaban: comandos con tiempo límite de
/// 30 s que fallaban a los 67 s, decenas de pruebas que vencían sus esperas de 60 s en el mismo segundo y migraciones que perdían su lock
/// (diagnóstico 2026-12-23, PR #434). Con más hilos desde el arranque no se espera a que el grupo crezca. Si igual se atrasa, lo escribe en la
/// salida («[hilos] …») para que el próximo fallo traiga la evidencia. La primera corrida con este registro mostró que no era solo el grupo:
/// el hilo propio del vigía también quedaba detenido minutos (una sola línea por episodio), o sea el proceso entero; por eso el workflow corre
/// ese paso en dos tandas y el vigía informa además memoria y GC cuando el proceso se detiene y una vez por minuto.
/// Sin la variable (build-test, test, cualquier corrida local) no hace nada.
/// </summary>
internal static class HilosParaSqlServer
{
    internal const int MinimoDeHilos = 128;
    private static readonly TimeSpan Intervalo = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan AtrasoQueSeInforma = TimeSpan.FromSeconds(2);

    [ModuleInitializer]
    internal static void Preparar()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("QA_FIN_CONC_SQL")))
            return;

        ThreadPool.GetMinThreads(out var trabajo, out var entradaSalida);
        var aplicado = ThreadPool.SetMinThreads(Math.Max(trabajo, MinimoDeHilos), Math.Max(entradaSalida, MinimoDeHilos));
        Console.WriteLine($"[hilos] {DateTime.UtcNow:HH:mm:ss} mínimo de hilos {MinimoDeHilos}: {(aplicado ? "aplicado" : "NO aplicado")}; {Estado()}");

        // Hilo propio (no del grupo): sigue midiendo aunque el grupo esté lleno.
        new Thread(Vigilar) { IsBackground = true, Name = "vigia-hilos" }.Start();
    }

    private static readonly TimeSpan Resumen = TimeSpan.FromMinutes(1);

    private static void Vigilar()
    {
        var ultimoResumen = Stopwatch.GetTimestamp();
        while (true)
        {
            var antes = Stopwatch.GetTimestamp();
            Thread.Sleep(Intervalo);
            // Este hilo no es del grupo: si durmió bastante más de lo pedido, estuvo detenido el proceso entero (GC, memoria o CPU del
            // runner), no solo el grupo de hilos.
            var detenido = Stopwatch.GetElapsedTime(antes) - Intervalo;
            if (detenido >= AtrasoQueSeInforma)
                Console.WriteLine($"[hilos] {DateTime.UtcNow:HH:mm:ss} el proceso estuvo detenido {detenido.TotalSeconds:F1} s; {Estado()}");
            else if (Stopwatch.GetElapsedTime(ultimoResumen) >= Resumen)
            {
                Console.WriteLine($"[hilos] {DateTime.UtcNow:HH:mm:ss} resumen; {Estado()}");
                ultimoResumen = Stopwatch.GetTimestamp();
            }

            var encolado = Stopwatch.GetTimestamp();
            ThreadPool.UnsafeQueueUserWorkItem(_ =>
            {
                var atraso = Stopwatch.GetElapsedTime(encolado);
                if (atraso >= AtrasoQueSeInforma)
                    Console.WriteLine($"[hilos] {DateTime.UtcNow:HH:mm:ss} un trabajo esperó {atraso.TotalSeconds:F1} s para empezar; {Estado()}");
            }, null);
        }
    }

    private static string Estado()
    {
        var gc = GC.GetGCMemoryInfo();
        return $"hilos={ThreadPool.ThreadCount} pendientes={ThreadPool.PendingWorkItemCount} " +
               $"heap={gc.HeapSizeBytes / 1_048_576} MB proceso={Environment.WorkingSet / 1_048_576} MB " +
               $"pausas GC={GC.GetTotalPauseDuration().TotalSeconds:F1} s gen2={GC.CollectionCount(2)} " +
               $"equipo: {MemoriaDelEquipo()}";
    }

    // Linux (/proc/meminfo): memoria disponible y swap usada del runner. En otro sistema no hay dato.
    private static string MemoriaDelEquipo()
    {
        try
        {
            long? disponible = null, swapTotal = null, swapLibre = null;
            foreach (var linea in File.ReadLines("/proc/meminfo"))
            {
                if (linea.StartsWith("MemAvailable:", StringComparison.Ordinal)) disponible = Kb(linea);
                else if (linea.StartsWith("SwapTotal:", StringComparison.Ordinal)) swapTotal = Kb(linea);
                else if (linea.StartsWith("SwapFree:", StringComparison.Ordinal)) swapLibre = Kb(linea);
            }
            return $"disponible={disponible / 1024} MB swap usada={(swapTotal - swapLibre) / 1024} MB";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return "sin dato";
        }
    }

    private static long? Kb(string linea) =>
        long.TryParse(linea.Split(':', 2)[1].Trim().Split(' ')[0], out var kb) ? kb : null;
}
