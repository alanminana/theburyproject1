using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;

namespace TheBuryProject.Services
{
    /// <inheritdoc cref="IClienteScoringService"/>
    public class ClienteScoringService : IClienteScoringService
    {
        private readonly AppDbContext _context;
        private readonly ILogger<ClienteScoringService> _logger;

        public ClienteScoringService(AppDbContext context, ILogger<ClienteScoringService> logger)
        {
            _context = context;
            _logger = logger;
        }

        public async Task<ConfiguracionScoringCliente> GetConfiguracionAsync(CancellationToken ct = default)
        {
            return await _context.ConfiguracionesScoringCliente
                .AsNoTracking()
                .FirstOrDefaultAsync(ct)
                ?? ConfiguracionScoringCliente.CrearDefault();
        }

        public async Task<ClienteScoringResultado?> RecalcularAsync(int clienteId, CancellationToken ct = default)
        {
            var cliente = await _context.Clientes
                .FirstOrDefaultAsync(c => c.Id == clienteId && !c.IsDeleted, ct);

            if (cliente == null)
            {
                _logger.LogWarning("Scoring: cliente {ClienteId} no encontrado o eliminado.", clienteId);
                return null;
            }

            var ventas = await _context.Ventas
                .AsNoTracking()
                .Where(v => v.ClienteId == clienteId && !v.IsDeleted)
                .ToListAsync(ct);

            var creditos = await _context.Creditos
                .ConCreditosEnDolares()
                .AsNoTracking()
                .Include(c => c.Cuotas)
                .Where(c => c.ClienteId == clienteId && !c.IsDeleted)
                .ToListAsync(ct);

            var config = await _context.ConfiguracionesScoringCliente
                .AsNoTracking()
                .FirstOrDefaultAsync(ct)
                ?? ConfiguracionScoringCliente.CrearDefault();

            var ahora = DateTime.UtcNow;
            var snapshot = ClienteScoringCalculator.CalcularSnapshot(cliente.CreatedAt, ventas, creditos, ahora);
            var puntaje = ClienteScoringCalculator.CalcularPuntaje(snapshot, cliente.Sueldo, config, ahora);

            AplicarCalculo(cliente, snapshot, puntaje);

            await _context.SaveChangesAsync(ct);

            return new ClienteScoringResultado
            {
                ClienteId = clienteId,
                Puntaje = puntaje,
                Snapshot = snapshot
            };
        }

        public async Task<ClienteScoringResultado?> RecalcularYAuditarAsync(
            int clienteId,
            string origen,
            string? observacion = null,
            string? registradoPor = null,
            CancellationToken ct = default)
        {
            var clienteAntes = await _context.Clientes
                .AsNoTracking()
                .Where(c => c.Id == clienteId)
                .Select(c => new { c.PuntajeCliente, c.NivelRiesgo })
                .FirstOrDefaultAsync(ct);

            if (clienteAntes == null)
                return null;

            var resultado = await RecalcularAsync(clienteId, ct);

            if (resultado == null || resultado.Puntaje == clienteAntes.PuntajeCliente)
                return resultado;

            _context.ClientesPuntajeHistorial.Add(new ClientePuntajeHistorial
            {
                ClienteId = clienteId,
                Puntaje = resultado.Puntaje,
                NivelRiesgo = clienteAntes.NivelRiesgo,
                Fecha = DateTime.UtcNow,
                Origen = origen,
                Observacion = observacion,
                RegistradoPor = registradoPor
            });

            await _context.SaveChangesAsync(ct);

            return resultado;
        }

        /// <inheritdoc />
        /// <remarks>
        /// DF-9: al aplicar, el recálculo es todo o nada. Primero se calculan todos los puntajes sin escribir y fuera de la
        /// transacción; después se guardan, lote por lote, en una sola transacción corta. Así los clientes quedan bloqueados solo
        /// mientras se escribe, no durante todo el cálculo, y un cobro de cuota en el medio no espera. Si un cliente cambió entre el
        /// cálculo y el guardado (su <c>RowVersion</c> ya no es la leída), se recalcula dentro de la transacción. Un error o una
        /// cancelación deshace todo (<see cref="RecalculoGlobalScoringResultado.Revertido"/>): ningún puntaje ni registro del historial
        /// queda a medias. Un cliente que ya no existe no deshace nada. Si quien llama ya abrió una transacción no se abre otra: el error
        /// o la cancelación se propagan para que la deshaga quien la abrió. La vista previa no escribe y no abre transacción.
        /// </remarks>
        public async Task<RecalculoGlobalScoringResultado> RecalcularTodosAsync(
            RecalculoGlobalScoringOpciones opciones,
            CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(opciones);

            if (ct.IsCancellationRequested)
            {
                return new RecalculoGlobalScoringResultado { Preview = opciones.Preview, Interrumpido = true };
            }

            var batchSize = Math.Max(1, opciones.BatchSize);

            var clienteIds = await ObtenerClienteIdsElegiblesAsync(ct);
            var config = await GetConfiguracionAsync(ct);

            var aplicar = !opciones.Preview;
            var transaccionExterna = aplicar && _context.Database.CurrentTransaction != null;

            var examinados = 0;
            var recalculados = 0;
            var sinCambios = 0;
            var fallidos = 0;
            var idsFallidos = new List<int>();
            var interrumpido = false;
            var revertir = false;
            var pendientes = new List<CalculoPuntaje>();

            // 1. Calcular: solo lecturas, sin transacción ni bloqueos de escritura.
            foreach (var clienteId in clienteIds)
            {
                if (ct.IsCancellationRequested)
                {
                    interrumpido = true;
                    break;
                }

                examinados++;

                try
                {
                    var calculo = await CalcularSoloLecturaAsync(clienteId, config, ct);

                    if (calculo == null)
                    {
                        _logger.LogWarning(
                            "Recalculo global de scoring: cliente {ClienteId} no encontrado o eliminado, se omite.",
                            clienteId);

                        fallidos++;
                        idsFallidos.Add(clienteId);
                        if (opciones.PoliticaErrores == PoliticaErroresRecalculoGlobal.DetenerEnPrimerFallo)
                        {
                            interrumpido = true;
                            break;
                        }
                        continue;
                    }

                    if (calculo.Cambia)
                        recalculados++;
                    else
                        sinCambios++;

                    if (aplicar)
                        pendientes.Add(calculo);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested && !transaccionExterna)
                {
                    // Cancelar no es un fallo del cliente: corta el cálculo y, al aplicar, no se guarda nada (más abajo).
                    interrumpido = true;
                    break;
                }
                catch (Exception ex) when (!transaccionExterna)
                {
                    _logger.LogError(
                        ex, "Recalculo global de scoring: fallo al procesar el cliente {ClienteId}.", clienteId);

                    fallidos++;
                    idsFallidos.Add(clienteId);

                    // Al aplicar, un error no guarda nada: guardar el resto dejaría el recálculo a medias.
                    if (aplicar)
                    {
                        revertir = true;
                        interrumpido = true;
                        break;
                    }

                    if (opciones.PoliticaErrores == PoliticaErroresRecalculoGlobal.DetenerEnPrimerFallo)
                    {
                        interrumpido = true;
                        break;
                    }
                }
            }

            if (aplicar && interrumpido && ct.IsCancellationRequested)
            {
                // Con la transacción de quien llama, la cancelación se propaga: la deshace quien la abrió.
                if (transaccionExterna)
                    ct.ThrowIfCancellationRequested();
                revertir = true;
            }

            // 2. Guardar: una transacción corta con lo calculado.
            if (aplicar && !revertir && pendientes.Count > 0)
            {
                await using var transaccion = transaccionExterna ? null : await _context.Database.BeginTransactionAsync(ct);

                try
                {
                    foreach (var lote in Lotear(pendientes, batchSize))
                    {
                        if (ct.IsCancellationRequested)
                        {
                            if (transaccionExterna)
                                ct.ThrowIfCancellationRequested();
                            interrumpido = true;
                            revertir = true;
                            break;
                        }

                        var ids = lote.Select(c => c.ClienteId).ToList();
                        var clientes = await _context.Clientes
                            .Where(c => ids.Contains(c.Id) && !c.IsDeleted)
                            .ToDictionaryAsync(c => c.Id, ct);

                        foreach (var calculo in lote)
                        {
                            if (!clientes.TryGetValue(calculo.ClienteId, out var cliente))
                            {
                                // Se borró entre el cálculo y el guardado: como un cliente que ya no existe, no deshace nada.
                                _logger.LogWarning(
                                    "Recalculo global de scoring: cliente {ClienteId} eliminado antes de guardar, se omite.",
                                    calculo.ClienteId);
                                if (calculo.Cambia) recalculados--; else sinCambios--;
                                fallidos++;
                                idsFallidos.Add(calculo.ClienteId);
                                continue;
                            }

                            var vigente = calculo;
                            if (!cliente.RowVersion.AsSpan().SequenceEqual(calculo.RowVersion))
                            {
                                // Cambió mientras se calculaba (p. ej., un cobro): se recalcula con lo que hay ahora.
                                vigente = await CalcularAsync(cliente, config, ct);
                                if (vigente.Cambia != calculo.Cambia)
                                {
                                    if (calculo.Cambia) { recalculados--; sinCambios++; }
                                    else { sinCambios--; recalculados++; }
                                }
                            }

                            AplicarCalculo(cliente, vigente.Snapshot, vigente.PuntajeDespues);

                            if (vigente.Cambia)
                            {
                                _context.ClientesPuntajeHistorial.Add(new ClientePuntajeHistorial
                                {
                                    ClienteId = cliente.Id,
                                    Puntaje = vigente.PuntajeDespues,
                                    NivelRiesgo = cliente.NivelRiesgo,
                                    Fecha = DateTime.UtcNow,
                                    Origen = opciones.Origen,
                                    Observacion = opciones.Observacion,
                                    RegistradoPor = opciones.RegistradoPor
                                });
                            }
                        }

                        await _context.SaveChangesAsync(ct);
                    }

                    if (transaccion != null && !revertir)
                        await transaccion.CommitAsync(ct);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested && !transaccionExterna)
                {
                    interrumpido = true;
                    revertir = true;
                }
                catch (Exception ex) when (!transaccionExterna)
                {
                    _logger.LogError(ex, "Recalculo global de scoring: no se pudo guardar; se deshace todo el recálculo.");
                    fallidos++;
                    interrumpido = true;
                    revertir = true;
                }

                if (revertir && transaccion != null)
                {
                    try
                    {
                        await transaccion.RollbackAsync(CancellationToken.None);
                    }
                    catch (Exception ex)
                    {
                        // La transacción ya pudo quedar deshecha (p. ej., tras un commit fallido): al descartarla tampoco se guarda nada.
                        _logger.LogWarning(ex, "Recalculo global de scoring: la transacción ya no se podía deshacer explícitamente.");
                    }
                }
            }

            if (revertir)
            {
                // Lo que quedó en memoria corresponde a cambios que ya no están en la base.
                _context.ChangeTracker.Clear();
                _logger.LogWarning(
                    "Recalculo global de scoring: no se guardó ningún puntaje ({Examinados} clientes revisados).",
                    examinados);
            }

            return new RecalculoGlobalScoringResultado
            {
                Examinados = examinados,
                Recalculados = recalculados,
                SinCambios = sinCambios,
                Fallidos = fallidos,
                IdsFallidos = idsFallidos,
                Preview = opciones.Preview,
                Interrumpido = interrumpido,
                Revertido = revertir
            };
        }

        /// <summary>
        /// Clientes activos elegibles para el recálculo global, orden determinístico. Método propio
        /// (no inline en <see cref="RecalcularTodosAsync"/>) para permitir que los tests inyecten
        /// escenarios de fallo controlados (ver <c>protected internal virtual</c>) sin depender de
        /// fragilidad de base de datos real.
        /// </summary>
        protected internal virtual async Task<List<int>> ObtenerClienteIdsElegiblesAsync(CancellationToken ct)
        {
            return await _context.Clientes
                .AsNoTracking()
                .Where(c => !c.IsDeleted && c.Activo)
                .OrderBy(c => c.Id)
                .Select(c => c.Id)
                .ToListAsync(ct);
        }

        /// <summary>
        /// Lo que resultaría para el cliente, sin escribir nada: mismo <see cref="ClienteScoringCalculator"/> que
        /// <see cref="RecalcularAsync"/>, con todo <c>AsNoTracking</c>. Lo usan la vista previa y el cálculo previo al guardado de
        /// <see cref="RecalcularTodosAsync"/>. <c>null</c> si el cliente no existe o está eliminado (mismo criterio que
        /// <see cref="RecalcularAsync"/>).
        /// </summary>
        private async Task<CalculoPuntaje?> CalcularSoloLecturaAsync(int clienteId, ConfiguracionScoringCliente config, CancellationToken ct)
        {
            var cliente = await _context.Clientes
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == clienteId && !c.IsDeleted, ct);

            return cliente == null ? null : await CalcularAsync(cliente, config, ct);
        }

        private async Task<CalculoPuntaje> CalcularAsync(Cliente cliente, ConfiguracionScoringCliente config, CancellationToken ct)
        {
            var ventas = await _context.Ventas
                .AsNoTracking()
                .Where(v => v.ClienteId == cliente.Id && !v.IsDeleted)
                .ToListAsync(ct);

            var creditos = await _context.Creditos
                .ConCreditosEnDolares()
                .AsNoTracking()
                .Include(c => c.Cuotas)
                .Where(c => c.ClienteId == cliente.Id && !c.IsDeleted)
                .ToListAsync(ct);

            var ahora = DateTime.UtcNow;
            var snapshot = ClienteScoringCalculator.CalcularSnapshot(cliente.CreatedAt, ventas, creditos, ahora);
            var puntaje = ClienteScoringCalculator.CalcularPuntaje(snapshot, cliente.Sueldo, config, ahora);
            return new CalculoPuntaje(cliente.Id, cliente.PuntajeCliente, cliente.RowVersion ?? [], snapshot, puntaje);
        }

        private static void AplicarCalculo(Cliente cliente, ClienteScoringSnapshot snapshot, int puntaje)
        {
            cliente.AntiguedadDias = snapshot.AntiguedadDias;
            cliente.UltimaVentaFecha = snapshot.UltimaVentaFecha;
            cliente.CantidadComprasCliente = snapshot.CantidadComprasCliente;
            cliente.CreditosEnTermino = snapshot.CreditosEnTermino;
            cliente.CreditosConAtraso = snapshot.CreditosConAtraso;
            cliente.PuntajeCliente = puntaje;
        }

        /// <summary>Resultado del cálculo de un cliente: el puntaje de antes, el de después y la versión de la fila leída.</summary>
        private sealed record CalculoPuntaje(
            int ClienteId, int PuntajeAntes, byte[] RowVersion, ClienteScoringSnapshot Snapshot, int PuntajeDespues)
        {
            public bool Cambia => PuntajeDespues != PuntajeAntes;
        }

        private static IEnumerable<List<T>> Lotear<T>(List<T> items, int batchSize)
        {
            for (var i = 0; i < items.Count; i += batchSize)
                yield return items.GetRange(i, Math.Min(batchSize, items.Count - i));
        }
    }
}
