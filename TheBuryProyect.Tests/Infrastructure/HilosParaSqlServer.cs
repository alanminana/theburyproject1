using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace TheBuryProject.Tests.Infrastructure;

/// <summary>
/// Pruebas contra un SQL Server real (variable <c>QA_FIN_CONC_SQL</c>, workflow «FIN SQL Server…»): muchas clases corren a la vez y sus
/// operaciones quedan esperando a propósito en la base (compuertas y locks). En el runner del CI (Linux, 4 núcleos) el grupo de hilos arranca
/// con 4 y crece de a poco; con todas esas esperas se quedaba sin hilos libres y los temporizadores se atrasaban: comandos con tiempo límite de
/// 30 s que fallaban a los 67 s, decenas de pruebas que vencían sus esperas de 60 s en el mismo segundo y migraciones que perdían su lock
/// (diagnóstico 2026-12-23, PR #434). Con más hilos desde el arranque no se espera a que el grupo crezca. Si igual se atrasa, lo escribe en la
/// salida («[hilos] …») para que el próximo fallo traiga la evidencia. Sin la variable (build-test, test, cualquier corrida local) no hace nada.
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
        ThreadPool.SetMinThreads(Math.Max(trabajo, MinimoDeHilos), Math.Max(entradaSalida, MinimoDeHilos));

        // Hilo propio (no del grupo): sigue midiendo aunque el grupo esté lleno.
        new Thread(Vigilar) { IsBackground = true, Name = "vigia-hilos" }.Start();
    }

    private static void Vigilar()
    {
        while (true)
        {
            Thread.Sleep(Intervalo);
            var encolado = Stopwatch.GetTimestamp();
            ThreadPool.UnsafeQueueUserWorkItem(_ =>
            {
                var atraso = Stopwatch.GetElapsedTime(encolado);
                if (atraso >= AtrasoQueSeInforma)
                    Console.WriteLine(
                        $"[hilos] {DateTime.UtcNow:HH:mm:ss} un trabajo esperó {atraso.TotalSeconds:F1} s para empezar; " +
                        $"hilos={ThreadPool.ThreadCount} pendientes={ThreadPool.PendingWorkItemCount}");
            }, null);
        }
    }
}
