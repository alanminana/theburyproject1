namespace TheBuryProject.Services.ImportacionMaestros
{
    /// <summary>
    /// <c>TheBuryProyect.dll --importar-maestros --paquete &lt;carpeta&gt; --modo validar|simular|aplicar [--base &lt;catálogo&gt;]
    /// [--confirmar &lt;sha256 del manifest.json&gt;] [--entidades &lt;lista&gt;] [--informe &lt;archivo.json&gt;]</c>. Corre sin
    /// levantar Kestrel, como <c>--migrate</c>. Aplicar exige nombrar la base conectada y confirmar el paquete: no se importa por
    /// descuido. <c>--entidades proveedores,clientes</c> importa solo esa parte del paquete (sin la opción, todo).
    /// Salida: 0 = OK, 1 = la corrida falló, 2 = argumentos inválidos.
    /// </summary>
    public static class ImportacionMaestrosCli
    {
        public static async Task<int> RunAsync(IHost app, string[] args)
        {
            var paquete = Valor(args, "--paquete");
            var modoTexto = Valor(args, "--modo");
            var pideEntidades = Array.IndexOf(args, "--entidades") >= 0;
            var entidades = Valor(args, "--entidades")?.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            if (paquete == null || !Enum.TryParse<ModoImportacion>(modoTexto, ignoreCase: true, out var modo) || !Enum.IsDefined(modo)
                || (pideEntidades && entidades is not { Length: > 0 }))
            {
                Console.Error.WriteLine("[importar-maestros] Uso: --importar-maestros --paquete <carpeta> --modo validar|simular|aplicar " +
                                        "[--base <catálogo>] [--confirmar <sha256 del manifest.json>] " +
                                        $"[--entidades <una o varias, separadas por coma: {string.Join(",", ImportadorMaestrosService.EntidadesImportables)}>] " +
                                        "[--informe <archivo.json>]");
                return 2;
            }

            // Ctrl+C cancela ordenadamente: se revierte el lote en curso, el lote de importación queda Fallido y se libera el
            // bloqueo (sin esto, el proceso terminaría en medio de una transacción).
            using var cancelacion = new CancellationTokenSource();
            void AlCancelar(object? _, ConsoleCancelEventArgs e)
            {
                e.Cancel = true;
                cancelacion.Cancel();
            }
            Console.CancelKeyPress += AlCancelar;
            InformeImportacionMaestros informe;
            try
            {
                using var scope = app.Services.CreateScope();
                var importador = scope.ServiceProvider.GetRequiredService<ImportadorMaestrosService>();
                informe = await importador.EjecutarAsync(new OpcionesImportacionMaestros(
                    paquete, modo, Valor(args, "--base"), Valor(args, "--confirmar"), Entidades: entidades), cancelacion.Token);
            }
            catch (OperationCanceledException) when (cancelacion.IsCancellationRequested)
            {
                // Al simular o antes de procesar filas (al aplicar, la cancelación durante la corrida la informa el importador).
                Console.Error.WriteLine("[importar-maestros] Cancelada. No quedó ningún lote a medias: volver a correr sigue donde quedó.");
                return 1;
            }
            finally
            {
                Console.CancelKeyPress -= AlCancelar;
            }

            if (Valor(args, "--informe") is { } rutaInforme)
                await File.WriteAllTextAsync(rutaInforme, informe.Serializar());

            Console.WriteLine($"[importar-maestros] Modo {informe.Modo} sobre {informe.Base}; paquete {informe.PaqueteHashFuncional}.");
            Console.WriteLine($"[importar-maestros] Entidades: {string.Join(", ", informe.Entidades)}.");
            foreach (var (entidad, c) in informe.PorEntidad)
                Console.WriteLine($"[importar-maestros] {entidad}: {c.Filas} filas; creados {c.Creados}, vinculados {c.Vinculados}, " +
                                  $"sin cambios {c.SinCambios}, origen modificado {c.OrigenModificado}, conflictos {c.Conflictos}, " +
                                  $"errores {c.Errores}; activos {c.Activos}, inactivos {c.Inactivos}.");
            foreach (var aviso in informe.Avisos)
                Console.WriteLine("[importar-maestros] Aviso: " + aviso);
            foreach (var error in informe.Errores)
                Console.Error.WriteLine("[importar-maestros] ERROR: " + error);
            Console.WriteLine(informe.Exito ? "[importar-maestros] OK" : "[importar-maestros] FALLO");
            return informe.Exito ? 0 : 1;
        }

        private static string? Valor(string[] args, string nombre)
        {
            var i = Array.IndexOf(args, nombre);
            return i >= 0 && i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal) ? args[i + 1] : null;
        }
    }
}
