using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Auditoria;
using TheBuryProject.Services.Exceptions;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;
using TheBuryProject.Services.Moneda;

namespace TheBuryProject.Services
{
    public class CreditoDisponibleService : ICreditoDisponibleService
    {
        private static readonly EstadoCredito[] EstadosVigentes =
        {
            EstadoCredito.Solicitado,
            EstadoCredito.Aprobado,
            EstadoCredito.Activo,
            EstadoCredito.PendienteConfiguracion,
            EstadoCredito.Configurado,
            EstadoCredito.Generado
        };

        private readonly AppDbContext _context;
        private readonly ILogger<CreditoDisponibleService> _logger;
        private readonly ICotizacionDeudaProvider? _cotizaciones;
        private readonly ISeguridadAuditoriaService? _auditoria;

        public CreditoDisponibleService(
            AppDbContext context, ILogger<CreditoDisponibleService> logger, ICotizacionDeudaProvider? cotizaciones = null,
            ISeguridadAuditoriaService? auditoria = null)
        {
            _context = context;
            _logger = logger;
            _cotizaciones = cotizaciones;
            _auditoria = auditoria;
        }

        // B-6 (R10): los límites por puntaje dejan el valor de antes y el de después.
        public const string ModuloAuditoria = "configuracion";
        public const string AccionAuditoriaLimites = "LimitesPorPuntajeCredito";

        private static readonly CampoAuditado[] CamposLimite =
        [
            new(nameof(PuntajeCreditoLimite.LimiteMonto), "Límite", FormatoAuditoria.Pesos),
            new(nameof(PuntajeCreditoLimite.Activo), "Habilitado", FormatoAuditoria.SiNo),
        ];

        public async Task<decimal> ObtenerLimitePorPuntajeAsync(
            int puntaje,
            CancellationToken cancellationToken = default)
        {
            var limiteConfig = await ObtenerPresetPorPuntajeAsync(_context, puntaje, cancellationToken);
            return limiteConfig.LimiteMonto;
        }

        public async Task<decimal> CalcularSaldoVigenteAsync(
            int clienteId,
            CancellationToken cancellationToken = default)
        {
            // Fase 4 (C-10): un crédito en dólares consume cupo por el equivalente en pesos de su saldo pendiente en dólares, a la cotización
            // del día; el cupo disponible puede subir o bajar sin que el cliente compre nada. Para pesos fijos es exactamente lo de siempre.
            var saldos = await _context.Creditos
                .ConCreditosEnDolares()
                .AsNoTracking()
                .Where(c => c.ClienteId == clienteId
                            && !c.IsDeleted
                            && ((c.Modalidad == ModalidadCredito.PesosFijos && c.SaldoPendiente > 0)
                                || (c.Modalidad == ModalidadCredito.Dolares && c.SaldoPendienteUsd > 0))
                            && EstadosVigentes.Contains(c.Estado))
                .Select(c => new { c.Modalidad, c.SaldoPendiente, c.SaldoPendienteUsd, c.TipoCambioOrigen })
                .ToListAsync(cancellationToken);

            decimal? cotizacionDelDia = null;
            if (_cotizaciones != null && saldos.Any(s => s.Modalidad == ModalidadCredito.Dolares))
                cotizacionDelDia = (await _cotizaciones.ObtenerAsync(cancellationToken))?.Compra;

            return saldos.Sum(s => ValuacionDeuda.SaldoCreditoEnPesos(
                s.Modalidad, s.SaldoPendiente, s.SaldoPendienteUsd, cotizacionDelDia, s.TipoCambioOrigen));
        }

        public async Task<CreditoDisponibleResultado> CalcularDisponibleAsync(
            int clienteId,
            CancellationToken cancellationToken = default)
        {
            var cliente = await _context.Clientes
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == clienteId && !c.IsDeleted, cancellationToken);

            if (cliente == null)
            {
                throw new CreditoDisponibleException($"Cliente no encontrado para calcular credito disponible. Id: {clienteId}.");
            }

            var config = await _context.ClientesCreditoConfiguraciones
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.ClienteId == clienteId, cancellationToken);

            var resuelto = await ResolverLimiteAsync(_context, cliente, config, DateTime.UtcNow, cancellationToken);
            var nivelAutomatico = resuelto.NivelAutomatico;
            var nivelManual = resuelto.NivelManual;
            var nivelFinal = resuelto.NivelFinal;
            var limite = resuelto.Limite;
            var origenLimite = resuelto.OrigenLimite;
            var limitePresetId = resuelto.PresetId;

            var saldoVigente = await CalcularSaldoVigenteAsync(clienteId, cancellationToken);
            var disponible = Math.Max(0m, limite - saldoVigente);

            return new CreditoDisponibleResultado
            {
                NivelCreditoAutomatico = nivelAutomatico,
                NivelCreditoManual = nivelManual,
                NivelCreditoFinal = nivelFinal,
                FuenteNivelCredito = PuntajeCreditoEfectivo.Fuente(nivelManual),
                MotivoNivelCreditoManual = config?.MotivoNivelCreditoManual,
                NivelCreditoManualAsignadoPor = config?.NivelCreditoManualAsignadoPor,
                NivelCreditoManualAsignadoEnUtc = config?.NivelCreditoManualAsignadoEnUtc,
                LimitePresetId = limitePresetId,
                Limite = limite,
                OrigenLimite = origenLimite,
                SaldoVigente = saldoVigente,
                Disponible = disponible
            };
        }

        /// <summary>
        /// Resultado de resolver el límite de crédito de un cliente (autoridad única del cupo).
        /// Override/ExcepcionDelta son los insumos que efectivamente intervinieron en el límite.
        /// </summary>
        internal sealed record LimiteResuelto(
            int NivelAutomatico,
            int? NivelManual,
            int NivelFinal,
            decimal Limite,
            string OrigenLimite,
            int? PresetId,
            decimal? Override,
            decimal ExcepcionDelta);

        /// <summary>
        /// Resuelve el límite de crédito del cliente. La usan CalcularDisponibleAsync y el snapshot que
        /// VentaService guarda en la venta, para que ambos coincidan siempre. Lanza
        /// CreditoDisponibleException si falta el preset activo que corresponde.
        /// </summary>
        internal static async Task<LimiteResuelto> ResolverLimiteAsync(
            AppDbContext context,
            Cliente cliente,
            ClienteCreditoConfiguracion? config,
            DateTime fechaUtc,
            CancellationToken cancellationToken = default)
        {
            var nivelAutomatico = cliente.PuntajeCliente;
            var nivelManual = config?.NivelCreditoManual;
            var nivelFinal = PuntajeCreditoEfectivo.Resolver(nivelAutomatico, nivelManual);

            decimal limite;
            string origenLimite;
            int? limitePresetId;
            decimal? limiteOverride = null;
            decimal excepcionDelta = 0m;

            if (nivelManual.HasValue)
            {
                var presetManual = await ObtenerPresetPorPuntajeAsync(context, nivelManual.Value, cancellationToken);
                limite = presetManual.LimiteMonto;
                limitePresetId = presetManual.Id;
                origenLimite = "Puntaje crediticio manual";
            }
            else if (config is not null)
            {
                var limiteBase = await ObtenerLimiteBaseAsync(context, cliente, config, cancellationToken);
                limiteOverride = config.LimiteOverride;
                excepcionDelta = ObtenerExcepcionDeltaVigente(config, fechaUtc);

                var limiteEfectivo = CalcularLimiteEfectivo(limiteBase.LimiteMonto, limiteOverride, excepcionDelta);
                limite = limiteEfectivo.Limite;
                limitePresetId = limiteBase.PresetId;
                origenLimite = limiteEfectivo.OrigenLimite;
            }
            else
            {
                var presetAutomatico = await ObtenerPresetPorPuntajeAsync(context, nivelAutomatico, cancellationToken);
                limite = presetAutomatico.LimiteMonto;
                limitePresetId = presetAutomatico.Id;
                origenLimite = "Puntaje crediticio";

                if (cliente.LimiteCredito.HasValue && cliente.LimiteCredito.Value > limite)
                {
                    limite = cliente.LimiteCredito.Value;
                    origenLimite = "Limite manual del cliente";
                }

                if (cliente.MontoMaximoPersonalizado.HasValue && cliente.MontoMaximoPersonalizado.Value > limite)
                {
                    limite = cliente.MontoMaximoPersonalizado.Value;
                    origenLimite = "Monto maximo personalizado";
                }
            }

            return new LimiteResuelto(
                nivelAutomatico, nivelManual, nivelFinal, limite, origenLimite,
                limitePresetId, limiteOverride, excepcionDelta);
        }

        public static (decimal Limite, string OrigenLimite) CalcularLimiteEfectivo(
            decimal limiteBase,
            decimal? limiteOverride,
            decimal excepcionDeltaVigente)
        {
            if (limiteOverride.HasValue)
            {
                return (limiteOverride.Value, "Override absoluto");
            }

            var limite = limiteBase + Math.Max(0m, excepcionDeltaVigente);
            var origen = excepcionDeltaVigente > 0m
                ? "Preset + Excepcion"
                : "Preset";

            return (limite, origen);
        }

        private static async Task<(decimal LimiteMonto, int? PresetId)> ObtenerLimiteBaseAsync(
            AppDbContext context,
            Cliente cliente,
            ClienteCreditoConfiguracion config,
            CancellationToken cancellationToken)
        {
            if (config.CreditoPresetId.HasValue)
            {
                var preset = await context.PuntajesCreditoLimite
                    .AsNoTracking()
                    .FirstOrDefaultAsync(
                        p => p.Id == config.CreditoPresetId.Value && p.Activo,
                        cancellationToken);

                if (preset == null)
                {
                    throw new CreditoDisponibleException(
                        $"No existe preset activo para CreditoPresetId={config.CreditoPresetId.Value} del cliente {cliente.Id}.");
                }

                return (preset.LimiteMonto, preset.Id);
            }

            var presetAutomatico = await ObtenerPresetPorPuntajeAsync(context, cliente.PuntajeCliente, cancellationToken);
            return (presetAutomatico.LimiteMonto, presetAutomatico.Id);
        }

        private static async Task<PuntajeCreditoLimite> ObtenerPresetPorPuntajeAsync(
            AppDbContext context,
            int puntaje,
            CancellationToken cancellationToken)
        {
            var limiteConfig = await context.PuntajesCreditoLimite
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    p => p.Puntaje == puntaje && p.Activo,
                    cancellationToken);

            if (limiteConfig == null)
            {
                throw new CreditoDisponibleException(
                    $"No existe limite de credito configurado para el puntaje interno {puntaje}.");
            }

            return limiteConfig;
        }

        private static decimal ObtenerExcepcionDeltaVigente(
            ClienteCreditoConfiguracion config,
            DateTime fechaUtc)
        {
            if (!config.ExcepcionDelta.HasValue || config.ExcepcionDelta.Value <= 0m)
            {
                return 0m;
            }

            if (config.ExcepcionDesde.HasValue && config.ExcepcionDesde.Value > fechaUtc)
            {
                return 0m;
            }

            if (config.ExcepcionHasta.HasValue && config.ExcepcionHasta.Value < fechaUtc)
            {
                return 0m;
            }

            return config.ExcepcionDelta.Value;
        }

        public async Task<(bool Ok, List<string> Errores)> GuardarLimitesPorPuntajeAsync(
            IReadOnlyList<(int Puntaje, decimal LimiteMonto, bool Activo)> items,
            string usuario)
        {
            var errores = new List<string>();

            if (!items.Any())
            {
                errores.Add("No se recibieron registros para guardar.");
                return (false, errores);
            }

            var puntajesEsperados = new[] { 0, 1, 2, 3, 4, 5 };

            if (items.Any(i => i.LimiteMonto != decimal.Truncate(i.LimiteMonto)))
                errores.Add("Los limites por puntaje deben cargarse como numeros enteros.");

            var puntajesRecibidos = items.Select(i => i.Puntaje).ToList();

            var repetidos = puntajesRecibidos
                .GroupBy(p => p)
                .Where(g => g.Count() > 1)
                .Select(g => g.Key)
                .ToList();

            if (repetidos.Any())
                errores.Add("Existen puntajes duplicados en la grilla de configuracion.");

            if (puntajesRecibidos.Count != puntajesEsperados.Length
                || puntajesEsperados.Except(puntajesRecibidos).Any())
                errores.Add("La configuracion debe contener exactamente los puntajes del 0 al 5.");

            if (items.Any(i => i.LimiteMonto < 0m))
                errores.Add("Los limites por puntaje no pueden ser negativos.");

            // Un puntaje mayor nunca puede tener un limite menor que uno inferior (los puntajes inactivos no cuentan).
            var activos = items.Where(i => i.Activo).OrderBy(i => i.Puntaje).ToList();
            for (var k = 1; k < activos.Count; k++)
            {
                if (activos[k].LimiteMonto < activos[k - 1].LimiteMonto)
                    errores.Add($"El limite del puntaje {activos[k].Puntaje} no puede ser menor que el del puntaje {activos[k - 1].Puntaje}.");
            }

            if (errores.Any())
                return (false, errores);

            var puntajes = items.Select(i => i.Puntaje).ToList();
            var existentes = await _context.PuntajesCreditoLimite
                .Where(p => puntajes.Contains(p.Puntaje))
                .ToListAsync();

            var fecha = DateTime.UtcNow;
            var renglones = new List<string?>();

            foreach (var item in items.OrderBy(i => i.Puntaje))
            {
                var existente = existentes.FirstOrDefault(x => x.Puntaje == item.Puntaje);

                if (existente == null)
                {
                    var nuevo = new PuntajeCreditoLimite
                    {
                        Puntaje = item.Puntaje,
                        LimiteMonto = item.LimiteMonto,
                        Activo = item.Activo,
                        FechaActualizacion = fecha,
                        UsuarioActualizacion = usuario
                    };
                    _context.PuntajesCreditoLimite.Add(nuevo);
                    renglones.Add(DiferenciasAuditoria.Renglon($"Puntaje {item.Puntaje}, nuevo",
                        DiferenciasAuditoria.Valores(_context.Entry(nuevo), CamposLimite)));
                }
                else
                {
                    existente.LimiteMonto = item.LimiteMonto;
                    existente.Activo = item.Activo;
                    existente.FechaActualizacion = fecha;
                    existente.UsuarioActualizacion = usuario;
                    renglones.Add(DiferenciasAuditoria.Renglon($"Puntaje {item.Puntaje}",
                        DiferenciasAuditoria.Cambios(_context.Entry(existente), CamposLimite)));
                }
            }

            if (_auditoria != null && DiferenciasAuditoria.Unir(renglones) is { } cambios)
                _auditoria.AgregarEvento(ModuloAuditoria, AccionAuditoriaLimites, "Límites por puntaje",
                    DiferenciasAuditoria.Detalle("Cambió los límites de crédito por puntaje", cambios));

            await _context.SaveChangesAsync();

            _logger.LogInformation("Limites de credito por puntaje guardados - {Count} registros - Usuario {Usuario}",
                items.Count, usuario);

            return (true, errores);
        }

        public async Task<List<PuntajeCreditoLimite>> GetAllLimitesPorPuntajeAsync()
        {
            return await _context.PuntajesCreditoLimite
                .AsNoTracking()
                .OrderBy(x => x.Puntaje)
                .ToListAsync();
        }
    }
}
