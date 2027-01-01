using static TheBuryProject.Helpers.MediosPagoUi;
using AutoMapper;
using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Auditoria;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Services
{
    public class ConfiguracionPagoService : IConfiguracionPagoService, IConfiguracionPagoGlobalAdminService
    {
        private readonly AppDbContext _context;
        private readonly IMapper _mapper;
        private readonly ILogger<ConfiguracionPagoService> _logger;

        // Tope tecnico de cantidad de cuotas. NO es una fuente de disponibilidad: las cantidades
        // salen siempre de los planes activos. Solo evita caps abiertos cuando ni cliente ni perfil
        // fijan un maximo. Coincide con el rango de validacion de GuardarCuotasCreditoPersonalAsync.
        private const int MinCuotasTecnico = 1;
        private const int MaxCuotasTecnico = 120;

        private const string SinPlanesGlobalesMensaje =
            "No hay planes de crédito personal que se ofrezcan, así que no se puede vender en cuotas con este medio. " +
            "Agregá al menos un plan en Configuración → Créditos y mora → Crédito personal.";

        private readonly ISeguridadAuditoriaService? _auditoria;

        public ConfiguracionPagoService(
            AppDbContext context,
            IMapper mapper,
            ILogger<ConfiguracionPagoService> logger,
            ISeguridadAuditoriaService? auditoria = null)
        {
            _context = context;
            _mapper = mapper;
            _logger = logger;
            _auditoria = auditoria;
        }

        public const string ModuloAuditoriaPlanes = "configuracion";
        public const string AccionAuditoriaPlan = "PlanPagoGlobal";

        /// <summary>Fase 4.7: los cambios de planes de medios de pago (recargos y descuentos) quedan auditados con el estado anterior y el nuevo.</summary>
        private static string DescribirPlan(ConfiguracionPagoPlan plan) =>
            $"{(plan.ConfiguracionTarjetaId is null ? "sin tarjeta" : "tarjeta " + plan.ConfiguracionTarjetaId)}, {plan.CantidadCuotas} cuota(s), " +
            $"ajuste {plan.AjustePorcentaje.ToString("+0.####;-0.####;0", System.Globalization.CultureInfo.GetCultureInfo("es-AR"))} %, " +
            (plan.Activo ? "activo" : "inactivo");

        private void AuditarPlan(string medio, ConfiguracionPagoPlan plan, string? antes, string verbo) =>
            _auditoria?.AgregarEvento(ModuloAuditoriaPlanes, AccionAuditoriaPlan, nameof(ConfiguracionPagoPlan),
                $"{verbo} el plan del medio {medio}: {(antes is null ? "" : antes + " → ")}{DescribirPlan(plan)}.");

        // B-6 (R10): cada cambio de configuración deja el valor de antes y el de después, con el rótulo de su pantalla.
        public const string AccionAuditoriaTarjeta = "TarjetaPagoGlobal";
        public const string AccionAuditoriaRecargoGeneral = "RecargoGeneralCreditoPersonal";
        public const string AccionAuditoriaPerfil = "PerfilCreditoPersonal";
        public const string AccionAuditoriaPlanCreditoPersonal = "PlanCreditoPersonal";
        public const string AccionAuditoriaCuotasSinRecargo = "CuotasSinRecargoCreditoPersonal";
        public const string AccionAuditoriaMontosPorPuntaje = "MontosPorPuntajeCredito";

        private static string NombreTipoTarjeta(object tipo) => tipo is TipoTarjeta.Credito ? "crédito" : "débito";

        private static readonly CampoAuditado[] CamposTarjetaAlta =
        [
            new(nameof(ConfiguracionTarjeta.TipoTarjeta), "Tipo", Mostrar: NombreTipoTarjeta),
            new(nameof(ConfiguracionTarjeta.Activa), "Se ofrece", FormatoAuditoria.SiNo),
            new(nameof(ConfiguracionTarjeta.Observaciones), "Observaciones"),
        ];

        private static readonly CampoAuditado[] CamposTarjeta =
        [
            new(nameof(ConfiguracionTarjeta.NombreTarjeta), "Nombre"),
            new(nameof(ConfiguracionTarjeta.ConfiguracionPagoId), "Número del medio de pago"),
            .. CamposTarjetaAlta,
        ];

        private static readonly CampoAuditado[] CamposMedio =
        [
            new(nameof(ConfiguracionPago.Nombre), "Nombre"),
            new(nameof(ConfiguracionPago.Descripcion), "Descripción"),
            new(nameof(ConfiguracionPago.Activo), "Se ofrece en las ventas", FormatoAuditoria.SiNo),
            new(nameof(ConfiguracionPago.AplicaAjusteEnCobroCuotas), "Aplicar su recargo o descuento de 1 pago al cobrar cuotas y moras",
                FormatoAuditoria.SiNo),
        ];

        private static readonly CampoAuditado[] CamposRecargoGeneral =
        [
            new(nameof(ConfiguracionPago.TasaInteresMensualCreditoPersonal), "Recargo general", FormatoAuditoria.Porcentaje, "sin configurar"),
            new(nameof(ConfiguracionPago.GastosAdministrativosDefaultCreditoPersonal), "Gastos administrativos", FormatoAuditoria.Pesos),
        ];

        private static readonly CampoAuditado[] CamposPerfilAlta =
        [
            new(nameof(PerfilCredito.Descripcion), "Descripción"),
            new(nameof(PerfilCredito.MinCuotas), "Desde cuántas cuotas"),
            new(nameof(PerfilCredito.MaxCuotas), "Hasta cuántas cuotas"),
            new(nameof(PerfilCredito.GastosAdministrativos), "Gastos administrativos", FormatoAuditoria.Pesos),
            new(nameof(PerfilCredito.Orden), "Lugar en la lista"),
            new(nameof(PerfilCredito.TasaMensual), "Tasa mensual de referencia", FormatoAuditoria.Porcentaje),
            new(nameof(PerfilCredito.Activo), "Se puede elegir en los clientes", FormatoAuditoria.SiNo),
        ];

        private static readonly CampoAuditado[] CamposPerfil = [new(nameof(PerfilCredito.Nombre), "Nombre"), .. CamposPerfilAlta];

        private static readonly CampoAuditado[] CamposPlanCreditoPersonalAlta =
        [
            new(nameof(ConfiguracionCreditoPersonalCuota.TasaMensual), "Recargo", FormatoAuditoria.Porcentaje, "el general"),
            new(nameof(ConfiguracionCreditoPersonalCuota.Activo), "Se ofrece", FormatoAuditoria.SiNo),
        ];

        private static readonly CampoAuditado[] CamposPlanCreditoPersonal =
        [
            new(nameof(ConfiguracionCreditoPersonalCuota.CantidadCuotas), "Cantidad de cuotas"),
            .. CamposPlanCreditoPersonalAlta,
            new(nameof(ConfiguracionCreditoPersonalCuota.Orden), "Orden"),
            new(nameof(ConfiguracionCreditoPersonalCuota.PermiteDolares), "Se puede dar en dólares", FormatoAuditoria.SiNo),
        ];

        private static readonly CampoAuditado[] CamposMontoPorPuntaje =
        [
            new(nameof(ConfiguracionCreditoMontoPorPuntaje.MontoMaximoFinanciable), "Monto máximo financiable", FormatoAuditoria.Pesos),
            new(nameof(ConfiguracionCreditoMontoPorPuntaje.RequiereAnalisis), "Requiere análisis", FormatoAuditoria.SiNo),
            new(nameof(ConfiguracionCreditoMontoPorPuntaje.Activo), "Activo", FormatoAuditoria.SiNo),
            new(nameof(ConfiguracionCreditoMontoPorPuntaje.Orden), "Orden"),
        ];

        /// <summary>
        /// El evento de un alta (con sus valores) o de un cambio (antes → después; nada si no cambió). Se agrega al contexto y queda
        /// con el SaveChanges del cambio: si ese guardado falla o se revierte, tampoco queda el evento.
        /// </summary>
        private void AuditarEntidad(object entidad, string accion, string codigoEntidad,
            string encabezadoAlta, IReadOnlyList<CampoAuditado> camposAlta, string encabezadoCambio, IReadOnlyList<CampoAuditado> campos)
        {
            if (_auditoria == null)
                return;

            var entrada = _context.Entry(entidad);
            if (entrada.State == EntityState.Added)
            {
                var valores = DiferenciasAuditoria.Valores(entrada, camposAlta);
                _auditoria.AgregarEvento(ModuloAuditoriaPlanes, accion, codigoEntidad,
                    valores == null ? encabezadoAlta + "." : DiferenciasAuditoria.Detalle(encabezadoAlta, valores));
                return;
            }

            var cambios = DiferenciasAuditoria.Cambios(entrada, campos);
            if (cambios != null)
                _auditoria.AgregarEvento(ModuloAuditoriaPlanes, accion, $"{codigoEntidad}:{entrada.Property("Id").CurrentValue}",
                    DiferenciasAuditoria.Detalle(encabezadoCambio, cambios));
        }

        /// <summary>El evento de una grilla (montos por puntaje): los renglones que cambiaron; nada si no cambió ninguno.</summary>
        private void AuditarRenglones(string accion, string entidad, string encabezado, IEnumerable<string?> renglones)
        {
            if (DiferenciasAuditoria.Unir(renglones) is { } cambios)
                _auditoria?.AgregarEvento(ModuloAuditoriaPlanes, accion, entidad, DiferenciasAuditoria.Detalle(encabezado, cambios));
        }

        /// <summary>«Puntaje 3 (Límite: $ 1,00 → $ 2,00)» para uno que estaba, «Puntaje 3, nuevo (Límite: $ 2,00)» para uno nuevo.</summary>
        private string? RenglonDe(object entidad, string titulo, IReadOnlyList<CampoAuditado> campos)
        {
            var entrada = _context.Entry(entidad);
            return entrada.State == EntityState.Added
                ? DiferenciasAuditoria.Renglon(titulo + ", nuevo", DiferenciasAuditoria.Valores(entrada, campos))
                : DiferenciasAuditoria.Renglon(titulo, DiferenciasAuditoria.Cambios(entrada, campos));
        }

        public async Task<List<ConfiguracionPagoViewModel>> GetAllAsync()
        {
            var configuraciones = await _context.ConfiguracionesPago
                .AsNoTracking()
                .Include(c => c.ConfiguracionesTarjeta)
                .Where(c => !c.IsDeleted)
                .OrderBy(c => c.TipoPago)
                .ToListAsync();

            return _mapper.Map<List<ConfiguracionPagoViewModel>>(configuraciones);
        }

        public async Task<ConfiguracionPagoGlobalAdminViewModel> ObtenerAdminGlobalAsync()
        {
            var configuraciones = await _context.ConfiguracionesPago
                .AsNoTracking()
                .Include(c => c.ConfiguracionesTarjeta)
                .Include(c => c.PlanesPago)
                    .ThenInclude(p => p.ConfiguracionTarjeta)
                .Where(c => !c.IsDeleted)
                .OrderBy(c => c.TipoPago)
                .ThenBy(c => c.Nombre)
                .ToListAsync();

            return new ConfiguracionPagoGlobalAdminViewModel
            {
                Medios = configuraciones.Select(c => new MedioPagoGlobalAdminViewModel
                {
                    Id = c.Id,
                    TipoPago = c.TipoPago,
                    Nombre = c.Nombre,
                    Descripcion = c.Descripcion,
                    Activo = c.Activo,
                    PermiteDescuento = c.PermiteDescuento,
                    PorcentajeDescuentoMaximo = c.PorcentajeDescuentoMaximo,
                    TieneRecargo = c.TieneRecargo,
                    PorcentajeRecargo = c.PorcentajeRecargo,
                    AplicaAjusteEnCobroCuotas = c.AplicaAjusteEnCobroCuotas,
                    Tarjetas = c.ConfiguracionesTarjeta
                        .Where(t => !t.IsDeleted)
                        .OrderBy(t => t.TipoTarjeta)
                        .ThenBy(t => t.NombreTarjeta)
                        .Select(t => new TarjetaGlobalAdminViewModel
                        {
                            Id = t.Id,
                            ConfiguracionPagoId = t.ConfiguracionPagoId,
                            Nombre = t.NombreTarjeta,
                            TipoTarjeta = t.TipoTarjeta,
                            Activa = t.Activa,
                            PermiteCuotas = t.PermiteCuotas,
                            CantidadMaximaCuotas = t.CantidadMaximaCuotas,
                            TipoCuota = t.TipoCuota,
                            TasaInteresesMensual = t.TasaInteresesMensual,
                            TieneRecargoDebito = t.TieneRecargoDebito,
                            PorcentajeRecargoDebito = t.PorcentajeRecargoDebito,
                            Observaciones = t.Observaciones
                        })
                        .ToList(),
                    Planes = c.PlanesPago
                        .Where(p => !p.IsDeleted)
                        .OrderBy(p => p.Orden)
                        .ThenBy(p => p.CantidadCuotas)
                        .ThenBy(p => p.Id)
                        .Select(p => new PlanPagoGlobalAdminViewModel
                        {
                            Id = p.Id,
                            ConfiguracionPagoId = p.ConfiguracionPagoId,
                            ConfiguracionTarjetaId = p.ConfiguracionTarjetaId,
                            NombreTarjeta = p.ConfiguracionTarjeta?.NombreTarjeta,
                            TipoPago = p.TipoPago,
                            CantidadCuotas = p.CantidadCuotas,
                            Activo = p.Activo,
                            TipoAjuste = p.TipoAjuste,
                            AjustePorcentaje = p.AjustePorcentaje,
                            Etiqueta = p.Etiqueta,
                            Orden = p.Orden,
                            Observaciones = p.Observaciones
                        })
                        .ToList()
                }).ToList()
            };
        }

        public async Task<TarjetaGlobalAdminViewModel> CrearTarjetaGlobalAsync(TarjetaGlobalCommandViewModel command)
        {
            ArgumentNullException.ThrowIfNull(command);

            var medio = await ObtenerMedioPagoParaTarjetaAsync(command.ConfiguracionPagoId);

            var nombreNormalizado = NormalizarNombreRequerido(command.NombreTarjeta);
            var claveNombre = NormalizarClaveNombre(nombreNormalizado);

            var inactivas = await _context.ConfiguracionesTarjeta
                .Where(t => t.ConfiguracionPagoId == medio.Id
                            && t.TipoTarjeta == command.TipoTarjeta
                            && !t.Activa
                            && !t.IsDeleted)
                .ToListAsync();

            var existenteInactiva = inactivas.FirstOrDefault(t => NormalizarClaveNombre(t.NombreTarjeta) == claveNombre);

            if (existenteInactiva != null)
            {
                await ValidarTarjetaGlobalCommandAsync(command, medio, existenteInactiva.Id);
                existenteInactiva.TipoTarjeta = command.TipoTarjeta;
                existenteInactiva.Activa = command.Activa;
                existenteInactiva.Observaciones = NormalizarTexto(command.Observaciones);
                existenteInactiva.UpdatedAt = DateTime.UtcNow;
                AuditarEntidad(existenteInactiva, AccionAuditoriaTarjeta, nameof(ConfiguracionTarjeta), string.Empty, [],
                    $"Volvió a cargar la tarjeta «{existenteInactiva.NombreTarjeta}» del medio {medio.Nombre}", CamposTarjeta);
                await _context.SaveChangesAsync();
                return MapTarjetaGlobalAdmin(existenteInactiva);
            }

            await ValidarTarjetaGlobalCommandAsync(command, medio, tarjetaId: null);

            var ahora = DateTime.UtcNow;
            var tarjeta = new ConfiguracionTarjeta
            {
                ConfiguracionPagoId = medio.Id,
                NombreTarjeta = nombreNormalizado,
                TipoTarjeta = command.TipoTarjeta,
                Activa = command.Activa,
                Observaciones = NormalizarTexto(command.Observaciones),
                CreatedAt = ahora,
                UpdatedAt = ahora
            };

            _context.ConfiguracionesTarjeta.Add(tarjeta);
            AuditarEntidad(tarjeta, AccionAuditoriaTarjeta, nameof(ConfiguracionTarjeta),
                $"Agregó la tarjeta «{tarjeta.NombreTarjeta}» al medio {medio.Nombre}", CamposTarjetaAlta, string.Empty, CamposTarjeta);
            await _context.SaveChangesAsync();

            return MapTarjetaGlobalAdmin(tarjeta);
        }

        public async Task<TarjetaGlobalAdminViewModel?> ActualizarTarjetaGlobalAsync(int id, TarjetaGlobalCommandViewModel command)
        {
            ArgumentNullException.ThrowIfNull(command);

            var tarjeta = await _context.ConfiguracionesTarjeta
                .FirstOrDefaultAsync(t => t.Id == id && !t.IsDeleted);

            if (tarjeta == null)
                return null;

            var medio = await ObtenerMedioPagoParaTarjetaAsync(command.ConfiguracionPagoId);
            await ValidarTarjetaGlobalCommandAsync(command, medio, tarjeta.Id);

            tarjeta.ConfiguracionPagoId = medio.Id;
            tarjeta.NombreTarjeta = NormalizarNombreRequerido(command.NombreTarjeta);
            tarjeta.TipoTarjeta = command.TipoTarjeta;
            tarjeta.Activa = command.Activa;
            tarjeta.Observaciones = NormalizarTexto(command.Observaciones);
            tarjeta.UpdatedAt = DateTime.UtcNow;
            AuditarEntidad(tarjeta, AccionAuditoriaTarjeta, nameof(ConfiguracionTarjeta), string.Empty, [],
                $"Modificó la tarjeta «{tarjeta.NombreTarjeta}» del medio {medio.Nombre}", CamposTarjeta);

            await _context.SaveChangesAsync();

            return MapTarjetaGlobalAdmin(tarjeta);
        }

        public async Task<bool> CambiarEstadoTarjetaGlobalAsync(int id, bool activa)
        {
            var tarjeta = await _context.ConfiguracionesTarjeta
                .FirstOrDefaultAsync(t => t.Id == id && !t.IsDeleted);

            if (tarjeta == null)
                return false;

            if (activa)
            {
                var medio = await ObtenerMedioPagoParaTarjetaAsync(tarjeta.ConfiguracionPagoId);
                await ValidarTarjetaGlobalCommandAsync(
                    new TarjetaGlobalCommandViewModel
                    {
                        ConfiguracionPagoId = tarjeta.ConfiguracionPagoId,
                        NombreTarjeta = tarjeta.NombreTarjeta,
                        TipoTarjeta = tarjeta.TipoTarjeta,
                        Activa = true,
                        Observaciones = tarjeta.Observaciones
                    },
                    medio,
                    tarjeta.Id);
            }

            tarjeta.Activa = activa;
            tarjeta.UpdatedAt = DateTime.UtcNow;
            AuditarEntidad(tarjeta, AccionAuditoriaTarjeta, nameof(ConfiguracionTarjeta), string.Empty, [],
                $"{(activa ? "Volvió a ofrecer" : "Quitó")} la tarjeta «{tarjeta.NombreTarjeta}»", CamposTarjeta);
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<PlanPagoGlobalAdminViewModel> CrearPlanGlobalAsync(PlanPagoGlobalCommandViewModel command)
        {
            ArgumentNullException.ThrowIfNull(command);

            var medio = await ObtenerMedioPagoParaPlanAsync(command.ConfiguracionPagoId);

            var existenteInactivo = await _context.ConfiguracionPagoPlanes
                .Include(p => p.ConfiguracionTarjeta)
                .FirstOrDefaultAsync(p => p.ConfiguracionPagoId == medio.Id
                                          && p.ConfiguracionTarjetaId == command.ConfiguracionTarjetaId
                                          && p.CantidadCuotas == command.CantidadCuotas
                                          && !p.Activo
                                          && !p.IsDeleted);

            if (existenteInactivo != null)
            {
                await ValidarPlanGlobalCommandAsync(command, medio, existenteInactivo.Id);
                if (!command.Activo)
                    await ValidarDuplicadoActivoPlanGlobalAsync(
                        medio.Id, medio.TipoPago, command.ConfiguracionTarjetaId,
                        command.CantidadCuotas, existenteInactivo.Id);

                var antesReactivado = DescribirPlan(existenteInactivo);
                existenteInactivo.Activo = true;
                existenteInactivo.AjustePorcentaje = command.AjustePorcentaje;
                existenteInactivo.TipoAjuste = command.TipoAjuste;
                existenteInactivo.Etiqueta = NormalizarTexto(command.Etiqueta);
                existenteInactivo.Orden = command.Orden;
                existenteInactivo.Observaciones = NormalizarTexto(command.Observaciones);
                existenteInactivo.UpdatedAt = DateTime.UtcNow;
                AuditarPlan(medio.Nombre, existenteInactivo, antesReactivado, "Reactivó");
                await _context.SaveChangesAsync();
                return MapPlanGlobalAdmin(existenteInactivo);
            }

            await ValidarPlanGlobalCommandAsync(command, medio, planId: null);

            var ahora = DateTime.UtcNow;
            var plan = new ConfiguracionPagoPlan
            {
                ConfiguracionPagoId = medio.Id,
                ConfiguracionTarjetaId = command.ConfiguracionTarjetaId,
                TipoPago = medio.TipoPago,
                CantidadCuotas = command.CantidadCuotas,
                Activo = command.Activo,
                TipoAjuste = command.TipoAjuste,
                AjustePorcentaje = command.AjustePorcentaje,
                Etiqueta = NormalizarTexto(command.Etiqueta),
                Orden = command.Orden,
                Observaciones = NormalizarTexto(command.Observaciones),
                CreatedAt = ahora,
                UpdatedAt = ahora
            };

            _context.ConfiguracionPagoPlanes.Add(plan);
            AuditarPlan(medio.Nombre, plan, null, "Creó");
            await _context.SaveChangesAsync();

            await _context.Entry(plan).Reference(p => p.ConfiguracionTarjeta).LoadAsync();
            return MapPlanGlobalAdmin(plan);
        }

        public async Task<PlanPagoGlobalAdminViewModel?> ActualizarPlanGlobalAsync(int id, PlanPagoGlobalCommandViewModel command)
        {
            ArgumentNullException.ThrowIfNull(command);

            var plan = await _context.ConfiguracionPagoPlanes
                .Include(p => p.ConfiguracionPago)
                .Include(p => p.ConfiguracionTarjeta)
                .FirstOrDefaultAsync(p => p.Id == id && !p.IsDeleted);

            if (plan == null)
                return null;

            var medio = await ObtenerMedioPagoParaPlanAsync(command.ConfiguracionPagoId);
            await ValidarPlanGlobalCommandAsync(command, medio, plan.Id);
            var antes = DescribirPlan(plan);

            plan.ConfiguracionPagoId = medio.Id;
            plan.ConfiguracionTarjetaId = command.ConfiguracionTarjetaId;
            plan.TipoPago = medio.TipoPago;
            plan.CantidadCuotas = command.CantidadCuotas;
            plan.Activo = command.Activo;
            plan.TipoAjuste = command.TipoAjuste;
            plan.AjustePorcentaje = command.AjustePorcentaje;
            plan.Etiqueta = NormalizarTexto(command.Etiqueta);
            plan.Orden = command.Orden;
            plan.Observaciones = NormalizarTexto(command.Observaciones);
            plan.UpdatedAt = DateTime.UtcNow;
            AuditarPlan(medio.Nombre, plan, antes, "Modificó");

            await _context.SaveChangesAsync();

            await _context.Entry(plan).Reference(p => p.ConfiguracionTarjeta).LoadAsync();
            return MapPlanGlobalAdmin(plan);
        }

        /// <summary>
        /// D7: todas las cuotas de una tarjeta, de «Todas las tarjetas» o de un medio sin tarjetas en una sola operación. Cada fila arma
        /// el comando desde el plan guardado: solo cambia el porcentaje, con el signo que pone acá el servidor según lo que se cobra. Se
        /// valida como <see cref="ActualizarPlanGlobalAsync"/>, se guardan solo las filas que cambiaron respecto de la base y cada una deja
        /// su auditoría. Todo o nada: si una fila no pasa, no se guarda ninguna y el resultado dice cuál.
        /// </summary>
        public async Task<CuotasTarjetaResultado> ActualizarCuotasTarjetaAsync(CuotasTarjetaCommandViewModel command)
        {
            ArgumentNullException.ThrowIfNull(command);

            await using var transaccion = _context.Database.CurrentTransaction == null
                ? await _context.Database.BeginTransactionAsync()
                : null;

            var medio = await ObtenerMedioPagoParaPlanAsync(command.ConfiguracionPagoId);
            string alcance;
            if (command.ConfiguracionTarjetaId is int tarjetaId)
            {
                var tarjeta = await _context.ConfiguracionesTarjeta
                    .AsNoTracking()
                    .FirstOrDefaultAsync(t => t.Id == tarjetaId && t.ConfiguracionPagoId == medio.Id && !t.IsDeleted)
                    ?? throw new InvalidOperationException("La tarjeta indicada no pertenece al medio de pago global.");
                alcance = CuotasTarjetaUi.Alcance(medio.TipoPago, medio.Nombre, tarjeta.NombreTarjeta);
            }
            else
            {
                alcance = CuotasTarjetaUi.Alcance(medio.TipoPago, medio.Nombre, null);
            }

            var planes = await _context.ConfiguracionPagoPlanes
                .Where(p => p.ConfiguracionPagoId == medio.Id && p.ConfiguracionTarjetaId == command.ConfiguracionTarjetaId && !p.IsDeleted)
                .ToDictionaryAsync(p => p.Id);

            const string ListaCambiada = "Mientras tanto cambió la lista de cuotas. Cerrá la ventana, recargá la página y volvé a intentarlo.";
            if (command.Filas.GroupBy(f => f.PlanId).Any(g => g.Count() > 1))
                return new CuotasTarjetaResultado(alcance, 0, ListaCambiada);

            var cambios = new List<(ConfiguracionPagoPlan Plan, decimal Ajuste)>();
            foreach (var fila in command.Filas)
            {
                if (!planes.TryGetValue(fila.PlanId, out var plan))
                    return new CuotasTarjetaResultado(alcance, 0, ListaCambiada);

                var cuotas = Cuotas(plan.CantidadCuotas); // «3 cuotas», «1 pago» (de MediosPagoUi)
                var (ajuste, motivo) = ComponerAjuste(fila.Sentido, fila.Porcentaje);
                if (motivo != null)
                    return new CuotasTarjetaResultado(alcance, 0, $"{cuotas}: {motivo}", plan.Id);
                if (ajuste == plan.AjustePorcentaje)
                    continue;
                // Quitada mientras la ventana estaba abierta: no se cambia sin que se vea.
                if (!plan.Activo)
                    return new CuotasTarjetaResultado(alcance, 0, ListaCambiada);

                try
                {
                    await ValidarPlanGlobalCommandAsync(ComandoDesdePlan(plan, ajuste), medio, plan.Id);
                }
                catch (InvalidOperationException ex)
                {
                    return new CuotasTarjetaResultado(alcance, 0, $"{cuotas}: {char.ToLowerInvariant(ex.Message[0])}{ex.Message[1..]}", plan.Id);
                }
                cambios.Add((plan, ajuste));
            }

            if (cambios.Count == 0)
                return new CuotasTarjetaResultado(alcance, 0);

            var ahora = DateTime.UtcNow;
            foreach (var (plan, ajuste) in cambios)
            {
                var antes = DescribirPlan(plan);
                plan.AjustePorcentaje = ajuste;
                plan.UpdatedAt = ahora;
                AuditarPlan(medio.Nombre, plan, antes, "Modificó");
            }

            try
            {
                await _context.SaveChangesAsync();
                if (transaccion != null)
                    await transaccion.CommitAsync();
            }
            catch
            {
                // Lo que no llegó a la base no queda pendiente en el contexto: otro guardado de esta misma petición (el registro
                // automático de la acción) no lo escribe después.
                _context.ChangeTracker.Clear();
                throw;
            }

            return new CuotasTarjetaResultado(alcance, cambios.Count);
        }

        /// <summary>
        /// El porcentaje con su signo, que lo pone el servidor: recargo positivo, descuento negativo y «Nada» cero. Llega sin signo; un
        /// signo escrito a mano no cambia el sentido, se rechaza. Devuelve el motivo si no se puede guardar.
        /// </summary>
        internal static (decimal Ajuste, string? Motivo) ComponerAjuste(SentidoAjusteCuota? sentido, decimal? porcentaje)
        {
            if (sentido == SentidoAjusteCuota.Ninguno)
                return (0m, null);
            if (sentido is not (SentidoAjusteCuota.Recargo or SentidoAjusteCuota.Descuento))
                return (0m, "elegí qué se cobra.");
            if (porcentaje is not { } valor || valor <= 0m)
                return (0m, "escribí un porcentaje mayor que cero.");
            if (decimal.Round(valor, 4) != valor)
                return (0m, "usá hasta 4 decimales.");
            if (sentido == SentidoAjusteCuota.Descuento)
                return valor >= 100m ? (0m, "el descuento tiene que ser menor que 100 %.") : (-valor, null);
            return valor > 999.9999m ? (0m, "el recargo no puede superar 999,9999 %.") : (valor, null);
        }

        /// <summary>El comando de <see cref="ActualizarPlanGlobalAsync"/> con todo lo guardado del plan y otro porcentaje.</summary>
        private static PlanPagoGlobalCommandViewModel ComandoDesdePlan(ConfiguracionPagoPlan plan, decimal ajuste) => new()
        {
            ConfiguracionPagoId = plan.ConfiguracionPagoId,
            ConfiguracionTarjetaId = plan.ConfiguracionTarjetaId,
            CantidadCuotas = plan.CantidadCuotas,
            Activo = plan.Activo,
            TipoAjuste = plan.TipoAjuste,
            AjustePorcentaje = ajuste,
            Etiqueta = plan.Etiqueta,
            Orden = plan.Orden,
            Observaciones = plan.Observaciones
        };

        public const string AccionAuditoriaMedio = "MedioPagoGlobal";

        /// <summary>
        /// CFG-UX-01: hay un solo medio por tipo (índice único de <c>TipoPago</c>, que cuenta también los eliminados).
        /// Si el tipo se había eliminado, vuelve la misma fila —conserva su id, su historial, las referencias de las ventas
        /// y su configuración— con el nombre, la descripción y el estado pedidos; sus tarjetas y planes vuelven quitados,
        /// porque la baja no guardó cuáles estaban en uso. Si el tipo ya está cargado, se rechaza con un mensaje.
        /// </summary>
        public async Task<MedioPagoAltaResultado> AgregarMedioPagoAsync(MedioPagoGlobalCommandViewModel command)
        {
            ArgumentNullException.ThrowIfNull(command);

            var (_, resultado) = await AgregarORecuperarMedioAsync(new ConfiguracionPago
            {
                TipoPago = command.TipoPago,
                Nombre = command.Nombre.Trim(),
                Descripcion = string.IsNullOrWhiteSpace(command.Descripcion) ? null : command.Descripcion.Trim(),
                Activo = command.Activo
            });
            return resultado;
        }

        private async Task<(ConfiguracionPago Medio, MedioPagoAltaResultado Resultado)> AgregarORecuperarMedioAsync(ConfiguracionPago datos)
        {
            ValidarTipoPagoTarjetaNoPermitidoParaConfiguracionNueva(datos.TipoPago);

            var existente = await _context.ConfiguracionesPago.FirstOrDefaultAsync(c => c.TipoPago == datos.TipoPago);
            if (existente is { IsDeleted: false })
                throw new InvalidOperationException(
                    $"Ya hay un medio de pago de este tipo: «{existente.Nombre}». Elegilo en la lista para cambiarlo.");

            if (existente == null)
            {
                _context.ConfiguracionesPago.Add(datos);
                _auditoria?.AgregarEvento(ModuloAuditoriaPlanes, AccionAuditoriaMedio, nameof(ConfiguracionPago),
                    $"Agregó el medio {datos.Nombre} ({datos.TipoPago}), {(datos.Activo ? "activo" : "inactivo")}.");
                await GuardarAltaDeMedioAsync(datos.TipoPago);
                return (datos, new MedioPagoAltaResultado(datos.Id, Recuperado: false, 0, 0));
            }

            // Lo que se eliminó con el medio. Los planes tienen filtro global de eliminados; las tarjetas, no.
            var tarjetas = await _context.ConfiguracionesTarjeta
                .Where(t => t.ConfiguracionPagoId == existente.Id && t.IsDeleted)
                .ToListAsync();
            var planes = await _context.ConfiguracionPagoPlanes
                .IgnoreQueryFilters()
                .Where(p => p.ConfiguracionPagoId == existente.Id && p.IsDeleted)
                .ToListAsync();

            existente.IsDeleted = false;
            existente.Nombre = datos.Nombre;
            existente.Descripcion = datos.Descripcion;
            existente.Activo = datos.Activo;
            foreach (var tarjeta in tarjetas)
            {
                tarjeta.IsDeleted = false;
                tarjeta.Activa = false;
            }
            foreach (var plan in planes)
            {
                plan.IsDeleted = false;
                plan.Activo = false;
            }

            _auditoria?.AgregarEvento(ModuloAuditoriaPlanes, AccionAuditoriaMedio, nameof(ConfiguracionPago),
                $"Volvió a cargar el medio eliminado {existente.Nombre} ({existente.TipoPago}), {(existente.Activo ? "activo" : "inactivo")}: " +
                $"{tarjetas.Count} tarjeta(s) y {planes.Count} plan(es) vuelven quitados.");
            await GuardarAltaDeMedioAsync(existente.TipoPago);
            return (existente, new MedioPagoAltaResultado(existente.Id, Recuperado: true, tarjetas.Count, planes.Count));
        }

        /// <summary>
        /// Dos altas del mismo tipo a la vez: la segunda choca con el índice único (alta) o con el RowVersion (recuperación).
        /// Se dice qué pasó en lugar del error de la base; cualquier otra falla sigue su curso.
        /// </summary>
        private async Task GuardarAltaDeMedioAsync(TipoPago tipo)
        {
            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException ex)
            {
                _context.ChangeTracker.Clear();
                if (ex is not DbUpdateConcurrencyException
                    && !await _context.ConfiguracionesPago.AsNoTracking().AnyAsync(c => c.TipoPago == tipo && !c.IsDeleted))
                    throw;

                _logger.LogWarning(ex, "Alta simultánea del medio de pago {TipoPago}", tipo);
                throw new InvalidOperationException("Otra persona acaba de cargar este medio de pago. Recargá la página para verlo.");
            }
        }

        public async Task<bool> EliminarMedioPagoAsync(int id)
        {
            var medio = await _context.ConfiguracionesPago
                .FirstOrDefaultAsync(c => c.Id == id && !c.IsDeleted);

            if (medio == null)
                return false;

            // DF-5: los planes del crédito personal son globales (no cuelgan del medio) y seguirían activos después de la baja.
            if (medio.TipoPago == TipoPago.CreditoPersonal)
            {
                var planesActivos = await _context.ConfiguracionCreditoPersonalCuotas.CountAsync(c => c.Activo);
                if (planesActivos > 0)
                    throw new InvalidOperationException(
                        $"No se puede eliminar el crédito personal: tiene {TextoUi.Cantidad(planesActivos, "plan activo", "planes activos")}. " +
                        (planesActivos == 1 ? "Primero desactivalo" : "Primero desactivalos") +
                        " en Configuración › Créditos y mora › Crédito personal (desmarcá «Se ofrece» en cada plan y guardá).");
            }

            var ahora = DateTime.UtcNow;

            var planes = await _context.ConfiguracionPagoPlanes
                .Where(p => p.ConfiguracionPagoId == id)
                .ToListAsync();

            foreach (var plan in planes)
            {
                plan.IsDeleted = true;
                plan.Activo = false;
                plan.UpdatedAt = ahora;
            }

            var tarjetas = await _context.ConfiguracionesTarjeta
                .Where(t => t.ConfiguracionPagoId == id)
                .ToListAsync();

            _auditoria?.AgregarEvento(ModuloAuditoriaPlanes, AccionAuditoriaMedio, nameof(ConfiguracionPago),
                $"Eliminó el medio {medio.Nombre} ({medio.TipoPago}) con {tarjetas.Count(t => !t.IsDeleted)} tarjeta(s) y " +
                $"{planes.Count} plan(es). Se puede volver a cargar desde «Agregar medio».");

            foreach (var tarjeta in tarjetas)
            {
                tarjeta.IsDeleted = true;
                tarjeta.Activa = false;
                tarjeta.UpdatedAt = ahora;
            }

            medio.IsDeleted = true;
            medio.Activo = false;
            medio.UpdatedAt = ahora;

            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> EditarMedioPagoAsync(int id, MedioPagoGlobalEditViewModel command)
        {
            var medio = await _context.ConfiguracionesPago
                .FirstOrDefaultAsync(c => c.Id == id && !c.IsDeleted);

            if (medio == null)
                return false;

            medio.Nombre = command.Nombre.Trim();
            medio.Descripcion = string.IsNullOrWhiteSpace(command.Descripcion) ? null : command.Descripcion.Trim();
            medio.Activo = command.Activo;
            medio.AplicaAjusteEnCobroCuotas = command.AplicaAjusteEnCobroCuotas;
            medio.UpdatedAt = DateTime.UtcNow;
            AuditarEntidad(medio, AccionAuditoriaMedio, nameof(ConfiguracionPago), string.Empty, [],
                $"Modificó el medio {medio.Nombre}", CamposMedio);

            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> CambiarEstadoPlanGlobalAsync(int id, bool activo)
        {
            var plan = await _context.ConfiguracionPagoPlanes
                .Include(p => p.ConfiguracionPago)
                .Include(p => p.ConfiguracionTarjeta)
                .FirstOrDefaultAsync(p => p.Id == id && !p.IsDeleted);

            if (plan == null)
                return false;

            if (activo)
            {
                ValidarTipoPagoPlanSoportado(plan.TipoPago);
                ValidarCoherenciaTarjetaMedio(plan.ConfiguracionPago, plan.ConfiguracionTarjeta);

                await ValidarDuplicadoActivoPlanGlobalAsync(
                    plan.ConfiguracionPagoId,
                    plan.TipoPago,
                    plan.ConfiguracionTarjetaId,
                    plan.CantidadCuotas,
                    plan.Id);
            }

            var antesEstado = DescribirPlan(plan);
            plan.Activo = activo;
            plan.UpdatedAt = DateTime.UtcNow;
            AuditarPlan(plan.ConfiguracionPago?.Nombre ?? plan.ConfiguracionPagoId.ToString(), plan, antesEstado, activo ? "Activó" : "Desactivó");
            await _context.SaveChangesAsync();
            return true;
        }

        private async Task<ConfiguracionPago> ObtenerMedioPagoParaPlanAsync(int configuracionPagoId)
        {
            var medio = await _context.ConfiguracionesPago
                .FirstOrDefaultAsync(c => c.Id == configuracionPagoId && !c.IsDeleted);

            if (medio == null)
                throw new InvalidOperationException("El medio de pago global no existe.");

            ValidarTipoPagoPlanSoportado(medio.TipoPago);
            return medio;
        }

        private async Task<ConfiguracionPago> ObtenerMedioPagoParaTarjetaAsync(int configuracionPagoId)
        {
            var medio = await _context.ConfiguracionesPago
                .FirstOrDefaultAsync(c => c.Id == configuracionPagoId && !c.IsDeleted);

            if (medio == null)
                throw new InvalidOperationException("El medio de pago global no existe.");

            ValidarTipoPagoTarjetaNoPermitidoParaConfiguracionNueva(medio.TipoPago);
            return medio;
        }

        private async Task ValidarTarjetaGlobalCommandAsync(
            TarjetaGlobalCommandViewModel command,
            ConfiguracionPago medio,
            int? tarjetaId)
        {
            var nombre = NormalizarNombreRequerido(command.NombreTarjeta);
            if (!Enum.IsDefined(typeof(TipoTarjeta), command.TipoTarjeta))
                throw new InvalidOperationException("El tipo de tarjeta elegido no es válido.");

            if (command.TipoTarjeta == TipoTarjeta.Credito && medio.TipoPago != TipoPago.TarjetaCredito)
                throw new InvalidOperationException("Una tarjeta de crédito tiene que estar en el medio «Tarjeta Crédito».");

            if (command.TipoTarjeta == TipoTarjeta.Debito && medio.TipoPago != TipoPago.TarjetaDebito)
                throw new InvalidOperationException("Una tarjeta de débito tiene que estar en el medio «Tarjeta Débito».");

            if (command.Activa)
                await ValidarDuplicadoActivoTarjetaGlobalAsync(medio.Id, command.TipoTarjeta, nombre, tarjetaId);
        }

        private async Task ValidarDuplicadoActivoTarjetaGlobalAsync(
            int configuracionPagoId,
            TipoTarjeta tipoTarjeta,
            string nombreTarjeta,
            int? tarjetaId)
        {
            var nombreNormalizado = NormalizarClaveNombre(nombreTarjeta);
            var candidatas = await _context.ConfiguracionesTarjeta
                .AsNoTracking()
                .Where(t => t.ConfiguracionPagoId == configuracionPagoId
                            && t.TipoTarjeta == tipoTarjeta
                            && t.Activa
                            && !t.IsDeleted
                            && (!tarjetaId.HasValue || t.Id != tarjetaId.Value))
                .Select(t => t.NombreTarjeta)
                .ToListAsync();

            if (candidatas.Any(n => NormalizarClaveNombre(n) == nombreNormalizado))
                throw new InvalidOperationException("Ya existe una tarjeta activa con el mismo nombre y tipo.");
        }

        private async Task ValidarPlanGlobalCommandAsync(
            PlanPagoGlobalCommandViewModel command,
            ConfiguracionPago medio,
            int? planId)
        {
            if (command.CantidadCuotas < 1)
                throw new InvalidOperationException("La cantidad de cuotas debe ser al menos 1.");

            if (command.AjustePorcentaje < -100.0000m || command.AjustePorcentaje > 999.9999m)
                throw new InvalidOperationException("El porcentaje debe estar entre -100.0000 y 999.9999.");

            if (command.TipoAjuste != TipoAjustePagoPlan.Porcentaje)
                throw new InvalidOperationException("El tipo de ajuste global indicado no esta soportado.");

            if (command.ConfiguracionTarjetaId.HasValue)
            {
                var tarjeta = await _context.ConfiguracionesTarjeta
                    .AsNoTracking()
                    .FirstOrDefaultAsync(t => t.Id == command.ConfiguracionTarjetaId.Value
                                              && t.ConfiguracionPagoId == medio.Id
                                              && !t.IsDeleted);

                if (tarjeta == null)
                    throw new InvalidOperationException("La tarjeta indicada no pertenece al medio de pago global.");

                ValidarCoherenciaTarjetaMedio(medio, tarjeta);
            }

            var validacionAjuste = ConfiguracionPagoGlobalRules.Calcular(new AjustePagoGlobalRequest
            {
                BaseVenta = 100m,
                PorcentajeAjuste = command.AjustePorcentaje,
                CantidadCuotas = command.CantidadCuotas,
                MedioActivo = true,
                PlanActivo = command.Activo
            });

            if (validacionAjuste.Estado == EstadoValidacionPagoGlobal.DescuentoMayorAlTotal)
                throw new InvalidOperationException(validacionAjuste.Mensaje);

            if (command.Activo)
            {
                await ValidarDuplicadoActivoPlanGlobalAsync(
                    medio.Id,
                    medio.TipoPago,
                    command.ConfiguracionTarjetaId,
                    command.CantidadCuotas,
                    planId);
            }
        }

        private async Task ValidarDuplicadoActivoPlanGlobalAsync(
            int configuracionPagoId,
            TipoPago tipoPago,
            int? configuracionTarjetaId,
            int cantidadCuotas,
            int? planId)
        {
            var existeDuplicado = await _context.ConfiguracionPagoPlanes
                .AnyAsync(p => p.ConfiguracionPagoId == configuracionPagoId
                               && p.TipoPago == tipoPago
                               && p.ConfiguracionTarjetaId == configuracionTarjetaId
                               && p.CantidadCuotas == cantidadCuotas
                               && p.Activo
                               && !p.IsDeleted
                               && (!planId.HasValue || p.Id != planId.Value));

            if (existeDuplicado)
                throw new InvalidOperationException("Ya existe un plan activo para el mismo medio, tarjeta y cantidad de cuotas.");
        }

        private static PlanPagoGlobalAdminViewModel MapPlanGlobalAdmin(ConfiguracionPagoPlan plan) =>
            new()
            {
                Id = plan.Id,
                ConfiguracionPagoId = plan.ConfiguracionPagoId,
                ConfiguracionTarjetaId = plan.ConfiguracionTarjetaId,
                NombreTarjeta = plan.ConfiguracionTarjeta?.NombreTarjeta,
                TipoPago = plan.TipoPago,
                CantidadCuotas = plan.CantidadCuotas,
                Activo = plan.Activo,
                TipoAjuste = plan.TipoAjuste,
                AjustePorcentaje = plan.AjustePorcentaje,
                Etiqueta = plan.Etiqueta,
                Orden = plan.Orden,
                Observaciones = plan.Observaciones
            };

        private static TarjetaGlobalAdminViewModel MapTarjetaGlobalAdmin(ConfiguracionTarjeta tarjeta) =>
            new()
            {
                Id = tarjeta.Id,
                ConfiguracionPagoId = tarjeta.ConfiguracionPagoId,
                Nombre = tarjeta.NombreTarjeta,
                TipoTarjeta = tarjeta.TipoTarjeta,
                Activa = tarjeta.Activa,
                PermiteCuotas = tarjeta.PermiteCuotas,
                CantidadMaximaCuotas = tarjeta.CantidadMaximaCuotas,
                TipoCuota = tarjeta.TipoCuota,
                TasaInteresesMensual = tarjeta.TasaInteresesMensual,
                TieneRecargoDebito = tarjeta.TieneRecargoDebito,
                PorcentajeRecargoDebito = tarjeta.PorcentajeRecargoDebito,
                Observaciones = tarjeta.Observaciones
            };

        private static string NormalizarNombreRequerido(string? value)
        {
            var trimmed = value?.Trim();
            if (string.IsNullOrWhiteSpace(trimmed))
                throw new InvalidOperationException("El nombre de la tarjeta es requerido.");

            return trimmed;
        }

        private static string NormalizarClaveNombre(string value) =>
            NormalizarNombreRequerido(value).ToUpperInvariant();

        private static string? NormalizarTexto(string? value)
        {
            var trimmed = value?.Trim();
            return string.IsNullOrWhiteSpace(trimmed) ? null : trimmed;
        }

        public async Task<ConfiguracionPagoViewModel?> GetByIdAsync(int id)
        {
            var configuracion = await _context.ConfiguracionesPago
                .AsNoTracking()
                .Include(c => c.ConfiguracionesTarjeta)
                .FirstOrDefaultAsync(c => c.Id == id && !c.IsDeleted);

            return configuracion == null ? null : _mapper.Map<ConfiguracionPagoViewModel>(configuracion);
        }

        public async Task<ConfiguracionPagoViewModel?> GetByTipoPagoAsync(TipoPago tipoPago)
        {
            var configuracion = await _context.ConfiguracionesPago
                .AsNoTracking()
                .Include(c => c.ConfiguracionesTarjeta.Where(t => t.Activa && !t.IsDeleted))
                .FirstOrDefaultAsync(c => c.TipoPago == tipoPago && c.Activo && !c.IsDeleted);

            return configuracion == null ? null : _mapper.Map<ConfiguracionPagoViewModel>(configuracion);
        }

        /// <summary>
        /// Fuente canónica del porcentaje de recargo TOTAL único global de Crédito Personal
        /// (no es una tasa mensual ni compuesta: ver <see cref="ConfiguracionPago.TasaInteresMensualCreditoPersonal"/>).
        /// FALLBACK de <see cref="ConfiguracionCreditoPersonalCuota"/>: cuando existe una fila global
        /// activa para una cantidad de cuotas pero su <c>TasaMensual</c> propia es <c>null</c>,
        /// <see cref="ResolverPlanesCreditoPersonalAsync"/> completa el porcentaje del plan con este
        /// valor (revertido — el "nunca hereda" era el contrato ML2.1/ML4; ver histórico de esta
        /// clase). Sigue sin ser autoridad cuando NO existe ninguna fila global para esa cantidad
        /// (solo config de producto): ahí el plan queda sin porcentaje igual que antes. Devuelve
        /// <c>null</c> únicamente cuando no existe configuración persistida o cuando el valor nunca
        /// fue definido — NUNCA cuando el valor configurado es exactamente 0: un recargo de 0 % es
        /// válido y debe distinguirse de "no configurado".
        /// </summary>
        public async Task<decimal?> ObtenerTasaInteresMensualCreditoPersonalAsync()
        {
            var configuracion = await _context.ConfiguracionesPago
                .FirstOrDefaultAsync(c => c.TipoPago == TipoPago.CreditoPersonal && !c.IsDeleted);

            if (configuracion == null)
            {
                _logger.LogWarning(
                    "No existe ConfiguracionPago para CreditoPersonal. " +
                    "Cargalo en Configuración → Créditos y mora → Crédito personal → Recargo general y gastos.");
                return null;
            }

            if (!configuracion.TasaInteresMensualCreditoPersonal.HasValue)
            {
                _logger.LogWarning(
                    "ConfiguracionPago CreditoPersonal no tiene un recargo definido. " +
                    "Cargá un valor (0 o mayor) en Configuración → Créditos y mora → Crédito personal → Recargo general y gastos.");
                return null;
            }

            // 0 % es un recargo valido y explicito: no se reinterpreta como "no configurado".
            return configuracion.TasaInteresMensualCreditoPersonal.Value;
        }

        /// <summary>
        /// Igual que <see cref="AgregarMedioPagoAsync"/>: si el tipo se había eliminado, vuelve la misma fila con el nombre,
        /// la descripción y el estado pedidos, y conserva el resto de su configuración.
        /// </summary>
        public async Task<ConfiguracionPagoViewModel> CreateAsync(ConfiguracionPagoViewModel viewModel)
        {
            ValidarTipoPagoTarjetaNoPermitidoParaConfiguracionNueva(viewModel.TipoPago);

            var (configuracion, _) = await AgregarORecuperarMedioAsync(_mapper.Map<ConfiguracionPago>(viewModel));

            return _mapper.Map<ConfiguracionPagoViewModel>(configuracion);
        }

        public async Task<ConfiguracionPagoViewModel?> UpdateAsync(int id, ConfiguracionPagoViewModel viewModel)
        {
            var configuracion = await _context.ConfiguracionesPago
                .Include(c => c.ConfiguracionesTarjeta)
                .FirstOrDefaultAsync(c => c.Id == id && !c.IsDeleted);

            if (configuracion == null)
                return null;

            configuracion.Nombre = viewModel.Nombre;
            configuracion.Descripcion = viewModel.Descripcion;
            configuracion.Activo = viewModel.Activo;
            configuracion.PermiteDescuento = viewModel.PermiteDescuento;
            configuracion.PorcentajeDescuentoMaximo = viewModel.PorcentajeDescuentoMaximo;
            configuracion.TieneRecargo = viewModel.TieneRecargo;
            configuracion.PorcentajeRecargo = viewModel.PorcentajeRecargo;
            configuracion.TasaInteresMensualCreditoPersonal =
                viewModel.TipoPago == TipoPago.CreditoPersonal
                    ? viewModel.TasaInteresMensualCreditoPersonal
                    : null;
            configuracion.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            return _mapper.Map<ConfiguracionPagoViewModel>(configuracion);
        }

        public async Task<bool> DeleteAsync(int id)
        {
            var configuracion = await _context.ConfiguracionesPago
                .FirstOrDefaultAsync(c => c.Id == id && !c.IsDeleted);
            if (configuracion == null)
                return false;

            configuracion.IsDeleted = true;
            configuracion.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            return true;
        }

        private static void ValidarTipoPagoTarjetaNoPermitidoParaConfiguracionNueva(TipoPago tipoPago)
        {
            if (tipoPago == TipoPago.Tarjeta)
            {
                throw new InvalidOperationException(
                    "El medio «Tarjeta» ya no se usa: elegí «Tarjeta Crédito» o «Tarjeta Débito».");
            }
        }

        private static void ValidarTipoPagoPlanSoportado(TipoPago tipoPago)
        {
            ValidarTipoPagoTarjetaNoPermitidoParaConfiguracionNueva(tipoPago);

            if (tipoPago == TipoPago.CreditoPersonal)
            {
                throw new InvalidOperationException(
                    "Los planes del crédito personal no se cargan acá: se cargan en Configuración → Créditos y mora → Crédito personal.");
            }
        }

        private static void ValidarCoherenciaTarjetaMedio(
            ConfiguracionPago medio,
            ConfiguracionTarjeta? tarjeta)
        {
            if (tarjeta == null)
                return;

            if (tarjeta.TipoTarjeta == TipoTarjeta.Credito && medio.TipoPago != TipoPago.TarjetaCredito)
                throw new InvalidOperationException("Una tarjeta de crédito tiene que estar en el medio «Tarjeta Crédito».");

            if (tarjeta.TipoTarjeta == TipoTarjeta.Debito && medio.TipoPago != TipoPago.TarjetaDebito)
                throw new InvalidOperationException("Una tarjeta de débito tiene que estar en el medio «Tarjeta Débito».");
        }

        private static void ActualizarConfiguracionesTarjeta(
            ConfiguracionPago entidad,
            IReadOnlyList<ConfiguracionTarjetaViewModel>? tarjetasVm,
            DateTime ahora)
        {
            if (tarjetasVm == null || tarjetasVm.Count == 0)
                return;

            var tarjetasMap = entidad.ConfiguracionesTarjeta
                .Where(t => !t.IsDeleted)
                .ToDictionary(t => t.Id);

            foreach (var tarjetaVm in tarjetasVm)
            {
                if (tarjetaVm.Id <= 0 || !tarjetasMap.TryGetValue(tarjetaVm.Id, out var tarjeta))
                    continue;

                tarjeta.NombreTarjeta = tarjetaVm.NombreTarjeta;
                tarjeta.TipoTarjeta = tarjetaVm.TipoTarjeta;
                tarjeta.Activa = tarjetaVm.Activa;
                tarjeta.PermiteCuotas = tarjetaVm.PermiteCuotas;
                tarjeta.CantidadMaximaCuotas = tarjetaVm.PermiteCuotas
                    ? tarjetaVm.CantidadMaximaCuotas
                    : null;
                tarjeta.TipoCuota = tarjetaVm.PermiteCuotas
                    ? tarjetaVm.TipoCuota
                    : null;
                tarjeta.TasaInteresesMensual =
                    tarjetaVm.PermiteCuotas && tarjetaVm.TipoCuota == TipoCuotaTarjeta.ConInteres
                        ? tarjetaVm.TasaInteresesMensual
                        : null;
                tarjeta.TieneRecargoDebito = tarjetaVm.TipoTarjeta == TipoTarjeta.Debito &&
                                             tarjetaVm.TieneRecargoDebito;
                tarjeta.PorcentajeRecargoDebito = tarjeta.TieneRecargoDebito
                    ? tarjetaVm.PorcentajeRecargoDebito
                    : null;
                tarjeta.Observaciones = tarjetaVm.Observaciones;
                tarjeta.UpdatedAt = ahora;
            }
        }

        public async Task<List<ConfiguracionTarjetaViewModel>> GetTarjetasActivasAsync()
        {
            var tarjetas = await _context.ConfiguracionesTarjeta
                .AsNoTracking()
                .Where(t => t.Activa && !t.IsDeleted)
                .OrderBy(t => t.TipoTarjeta)
                .ThenBy(t => t.NombreTarjeta)
                .ToListAsync();

            return _mapper.Map<List<ConfiguracionTarjetaViewModel>>(tarjetas);
        }

        public async Task<List<TarjetaActivaVentaResultado>> GetTarjetasActivasParaVentaAsync()
        {
            var tarjetas = await GetTarjetasActivasAsync();

            return tarjetas.Select(t => new TarjetaActivaVentaResultado
            {
                Id = t.Id,
                Nombre = t.NombreTarjeta,
                Tipo = t.TipoTarjeta,
                PermiteCuotas = t.PermiteCuotas,
                CantidadMaximaCuotas = t.CantidadMaximaCuotas,
                TipoCuota = t.TipoCuota,
                TasaInteres = t.TasaInteresesMensual,
                TieneRecargo = t.TieneRecargoDebito,
                PorcentajeRecargo = t.PorcentajeRecargoDebito
            }).ToList();
        }

        public async Task<ConfiguracionTarjetaViewModel?> GetTarjetaByIdAsync(int id)
        {
            var tarjeta = await _context.ConfiguracionesTarjeta
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.Id == id && !t.IsDeleted);

            return tarjeta == null ? null : _mapper.Map<ConfiguracionTarjetaViewModel>(tarjeta);
        }

        public async Task<bool> ValidarDescuento(TipoPago tipoPago, decimal descuento)
        {
            var config = await GetByTipoPagoAsync(tipoPago);

            if (config == null)
                return true; // Si no hay configuración, permitir

            if (!config.PermiteDescuento)
                return descuento == 0;

            if (config.PorcentajeDescuentoMaximo.HasValue)
                return descuento <= config.PorcentajeDescuentoMaximo.Value;

            return true;
        }

        public async Task<decimal> CalcularRecargo(TipoPago tipoPago, decimal monto)
        {
            var config = await GetByTipoPagoAsync(tipoPago);

            if (config == null || !config.TieneRecargo || !config.PorcentajeRecargo.HasValue)
                return 0;

            return monto * (config.PorcentajeRecargo.Value / 100);
        }

        public async Task<bool> AplicaAjusteEnCobroCuotasAsync(TipoPago tipoPago)
        {
            var aplica = await _context.ConfiguracionesPago
                .AsNoTracking()
                .Where(c => c.TipoPago == tipoPago && c.Activo && !c.IsDeleted)
                .Select(c => (bool?)c.AplicaAjusteEnCobroCuotas)
                .FirstOrDefaultAsync();

            return aplica ?? true;
        }

        public async Task<decimal> ObtenerPorcentajeAjusteUnPagoAsync(TipoPago tipoPago)
        {
            // Regla vigente del medio: plan general de 1 cuota (ajuste % positivo = recargo,
            // negativo = descuento). Fallback: recargo global legacy del medio.
            var ajustePlan = await _context.ConfiguracionPagoPlanes
                .AsNoTracking()
                .Where(p => !p.IsDeleted && p.Activo &&
                            p.TipoPago == tipoPago &&
                            p.ConfiguracionTarjetaId == null &&
                            p.CantidadCuotas == 1)
                .OrderBy(p => p.Orden)
                .Select(p => (decimal?)p.AjustePorcentaje)
                .FirstOrDefaultAsync();

            if (ajustePlan.HasValue)
                return ajustePlan.Value;

            var config = await GetByTipoPagoAsync(tipoPago);
            if (config?.TieneRecargo == true && config.PorcentajeRecargo.HasValue)
                return config.PorcentajeRecargo.Value;

            return 0m;
        }

        public async Task<List<PerfilCreditoViewModel>> GetPerfilesCreditoAsync()
        {
            var perfiles = await _context.PerfilesCredito
                .AsNoTracking()
                .Where(p => !p.IsDeleted)
                .OrderBy(p => p.Orden)
                .ThenBy(p => p.Nombre)
                .ToListAsync();

            return _mapper.Map<List<PerfilCreditoViewModel>>(perfiles);
        }

        public async Task<List<PerfilCreditoViewModel>> GetPerfilesCreditoActivosAsync()
        {
            var perfiles = await _context.PerfilesCredito
                .AsNoTracking()
                .Where(p => !p.IsDeleted && p.Activo)
                .OrderBy(p => p.Orden)
                .ThenBy(p => p.Nombre)
                .ToListAsync();

            return _mapper.Map<List<PerfilCreditoViewModel>>(perfiles);
        }

        public async Task GuardarCreditoPersonalAsync(CreditoPersonalConfigViewModel config)
        {
            // Actualizar defaults globales en ConfiguracionPago (TipoPago = CreditoPersonal)
            var configCreditoPersonal = await _context.ConfiguracionesPago
                .FirstOrDefaultAsync(c => c.TipoPago == TipoPago.CreditoPersonal);

            // CFG-UX-01: con el medio eliminado, los valores generales se guardarían en una fila que nadie ve ni usa.
            if (configCreditoPersonal is { IsDeleted: true } && config.DefaultsGlobales != null)
                throw new InvalidOperationException(
                    "El medio de pago Crédito personal está eliminado. Volvé a cargarlo en Medios de pago y después guardá esta configuración.");

            if (configCreditoPersonal == null && config.DefaultsGlobales != null)
            {
                configCreditoPersonal = new ConfiguracionPago
                {
                    TipoPago = TipoPago.CreditoPersonal,
                    Nombre = TipoPago.CreditoPersonal.ToString(),
                    Activo = true,
                    CreatedAt = DateTime.UtcNow
                };
                _context.ConfiguracionesPago.Add(configCreditoPersonal);
            }

            if (configCreditoPersonal != null && config.DefaultsGlobales != null)
            {
                // CFG-UX-01: vacío deja el recargo como está. Sin configurar (NULL) bloquea el crédito personal; antes la
                // pantalla lo mostraba como 0 y, al guardar cualquier otra sección, lo dejaba en 0 y habilitaba el crédito.
                if (config.DefaultsGlobales.TasaMensual.HasValue)
                    configCreditoPersonal.TasaInteresMensualCreditoPersonal = config.DefaultsGlobales.TasaMensual;
                configCreditoPersonal.GastosAdministrativosDefaultCreditoPersonal = config.DefaultsGlobales.GastosAdministrativos;
                // Min/MaxCuotasDefaultCreditoPersonal quedaron como columnas legacy inertes (Micro-lote 4):
                // la disponibilidad de cuotas sale solo de los planes activos. No se escriben.
                configCreditoPersonal.UpdatedAt = DateTime.UtcNow;
                AuditarEntidad(configCreditoPersonal, AccionAuditoriaRecargoGeneral, nameof(ConfiguracionPago),
                    "Cargó el recargo general y los gastos del crédito personal", CamposRecargoGeneral,
                    "Cambió el recargo general y los gastos del crédito personal", CamposRecargoGeneral);
            }

            // Guardar perfiles de crédito
            if (config.Perfiles != null)
            {
                // Batch: cargar todos los perfiles existentes en una sola query
                var idsPerfiles = config.Perfiles
                    .Where(p => p.Id > 0)
                    .Select(p => p.Id)
                    .ToList();

                var perfilesExistentes = idsPerfiles.Count > 0
                    ? await _context.PerfilesCredito
                        .Where(p => idsPerfiles.Contains(p.Id))
                        .ToDictionaryAsync(p => p.Id)
                    : new Dictionary<int, PerfilCredito>();

                var ahora = DateTime.UtcNow;

                foreach (var perfilViewModel in config.Perfiles)
                {
                    if (perfilViewModel.Id > 0)
                    {
                        if (perfilesExistentes.TryGetValue(perfilViewModel.Id, out var perfil))
                        {
                            _mapper.Map(perfilViewModel, perfil);
                            perfil.UpdatedAt = ahora;
                            AuditarPerfil(perfil);
                        }
                    }
                    else if (await _context.PerfilesCredito.FirstOrDefaultAsync(p => p.Nombre == perfilViewModel.Nombre) is { } mismoNombre)
                    {
                        // Id no informado (0) pero el nombre ya existe (indice unico): se trata como
                        // edicion del perfil existente en vez de intentar un INSERT duplicado.
                        var idExistente = mismoNombre.Id;
                        _mapper.Map(perfilViewModel, mismoNombre);
                        mismoNombre.Id = idExistente;
                        mismoNombre.UpdatedAt = ahora;
                        AuditarPerfil(mismoNombre);
                    }
                    else
                    {
                        var nuevoPerfil = _mapper.Map<PerfilCredito>(perfilViewModel);
                        nuevoPerfil.CreatedAt = ahora;
                        _context.PerfilesCredito.Add(nuevoPerfil);
                        AuditarPerfil(nuevoPerfil);
                    }
                }
            }

            await _context.SaveChangesAsync();
        }

        private void AuditarPerfil(PerfilCredito perfil) =>
            AuditarEntidad(perfil, AccionAuditoriaPerfil, nameof(PerfilCredito),
                $"Agregó el perfil «{perfil.Nombre}»", CamposPerfilAlta, $"Cambió el perfil «{perfil.Nombre}»", CamposPerfil);

        public async Task<ParametrosCreditoCliente> ObtenerParametrosCreditoClienteAsync(int clienteId, decimal tasaGlobal)
        {
            var defaults = await ObtenerDefaultsCreditoPersonalAsync();

            var cliente = await _context.Clientes
                .AsNoTracking()
                .Include(c => c.PerfilCreditoPreferido)
                .FirstOrDefaultAsync(c => c.Id == clienteId && !c.IsDeleted);

            var perfil = cliente?.PerfilCreditoPreferido?.Activo == true
                ? cliente.PerfilCreditoPreferido
                : null;

            var tieneConfigPersonalizada = cliente != null &&
                (cliente.TasaInteresMensualPersonalizada.HasValue ||
                 cliente.GastosAdministrativosPersonalizados.HasValue ||
                 cliente.CuotasMaximasPersonalizadas.HasValue);

            var fuente = tieneConfigPersonalizada
                ? FuenteConfiguracionCredito.PorCliente
                : FuenteConfiguracionCredito.Global;

            // ML2.1 — Fase 3 del contrato congelado: ni el perfil preferido ni la personalizacion
            // propia del cliente son autoridad del porcentaje financiero (el plan de cuotas global
            // resuelto por CreditoConfiguracionVentaService/CreditoSimulacionVentaService lo es
            // siempre). Este campo queda como dato informativo/legado — p. ej. para prellenar el
            // formulario antes de elegir plan — y por eso ya no arma una cascada personalizado >
            // perfil > global: siempre refleja la tasa global unica tal cual.
            var tasaMensual = tasaGlobal;

            var gastos = tieneConfigPersonalizada
                ? (cliente!.GastosAdministrativosPersonalizados ?? perfil?.GastosAdministrativos ?? defaults.GastosAdministrativos)
                : (perfil?.GastosAdministrativos ?? defaults.GastosAdministrativos);

            var cuotasMaximas = tieneConfigPersonalizada
                ? (cliente!.CuotasMaximasPersonalizadas ?? perfil?.MaxCuotas ?? defaults.MaxCuotas)
                : (perfil?.MaxCuotas ?? defaults.MaxCuotas);

            var cuotasMinimas = perfil?.MinCuotas ?? defaults.MinCuotas;

            return new ParametrosCreditoCliente
            {
                Fuente = fuente,
                TasaMensual = tasaMensual,
                GastosAdministrativos = gastos,
                CuotasMaximas = cuotasMaximas,
                CuotasMinimas = cuotasMinimas,
                MontoMinimo = cliente?.MontoMinimoPersonalizado,
                MontoMaximo = cliente?.MontoMaximoPersonalizado,
                PerfilPreferidoId = perfil?.Id,
                PerfilPreferidoNombre = perfil?.Nombre,
                TieneConfiguracionPersonalizada = tieneConfigPersonalizada,
                TieneTasaPersonalizada = cliente?.TasaInteresMensualPersonalizada.HasValue ?? false,
                TasaPersonalizada = cliente?.TasaInteresMensualPersonalizada,
                GastosPersonalizados = cliente?.GastosAdministrativosPersonalizados
            };
        }

        public async Task<(int Min, int Max, string Descripcion, string? PerfilNombre)> ResolverRangoCuotasAsync(
            MetodoCalculoCredito metodo,
            int? perfilId,
            int? clienteId)
        {
            var defaults = await ObtenerDefaultsCreditoPersonalAsync();
            PerfilCredito? perfil = null;
            if (perfilId.HasValue &&
                (metodo == MetodoCalculoCredito.UsarPerfil ||
                 metodo == MetodoCalculoCredito.AutomaticoPorCliente))
            {
                perfil = await _context.PerfilesCredito
                    .AsNoTracking()
                    .FirstOrDefaultAsync(p => p.Id == perfilId.Value && !p.IsDeleted);
            }

            Cliente? cliente = null;
            if (metodo == MetodoCalculoCredito.UsarCliente && clienteId.HasValue)
            {
                cliente = await _context.Clientes
                    .AsNoTracking()
                    .FirstOrDefaultAsync(c => c.Id == clienteId.Value && !c.IsDeleted);
            }

            var (min, max, desc) = CreditoConfiguracionHelper.ResolverRangoCuotasPermitidos(
                metodo,
                perfil,
                cliente,
                defaults.MinCuotas,
                defaults.MaxCuotas);

            // Consolidacion: cuando hay planes de cuotas activos, las cuotas del camino
            // global surgen de esos planes y no del rango min/max default (evita ofrecer
            // cantidades sin plan valido).
            if (desc == "Global")
            {
                var cuotasActivas = await GetCuotasCreditoPersonalActivasAsync();
                if (cuotasActivas.Count > 0)
                {
                    min = cuotasActivas.Min(c => c.CantidadCuotas);
                    max = cuotasActivas.Max(c => c.CantidadCuotas);
                    desc = "Planes de cuotas";
                }
            }

            return (min, max, desc, perfil?.Nombre);
        }

        private async Task<(decimal GastosAdministrativos, int MinCuotas, int MaxCuotas)> ObtenerDefaultsCreditoPersonalAsync()
        {
            var configuracion = await _context.ConfiguracionesPago
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.TipoPago == TipoPago.CreditoPersonal && !c.IsDeleted);

            // Las cantidades de cuotas NO salen del rango legacy Min/MaxCuotasDefaultCreditoPersonal
            // (columnas inertes): la unica fuente son los planes activos. Aqui solo se devuelve el
            // tope tecnico, que actua como cap abierto cuando ni cliente ni perfil fijan un maximo.
            var gastos = configuracion?.GastosAdministrativosDefaultCreditoPersonal ?? 0m;

            return (gastos, MinCuotasTecnico, MaxCuotasTecnico);
        }

        public async Task<MaxCuotasSinInteresResultado?> ObtenerMaxCuotasSinInteresEfectivoAsync(
            int tarjetaId,
            IEnumerable<int> productoIds)
        {
            var tarjeta = await _context.ConfiguracionesTarjeta
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.Id == tarjetaId && t.Activa && !t.IsDeleted);

            if (tarjeta is null)
                return null;

            if (tarjeta.TipoCuota != TipoCuotaTarjeta.SinInteres)
                return null;

            if (!tarjeta.CantidadMaximaCuotas.HasValue)
                return null;

            var maxTarjeta = tarjeta.CantidadMaximaCuotas.Value;

            var ids = productoIds.ToList();
            int? limiteProductos = null;

            if (ids.Count > 0)
            {
                var restricciones = await _context.Productos
                    .AsNoTracking()
                    .Where(p => ids.Contains(p.Id) && !p.IsDeleted && p.MaxCuotasSinInteresPermitidas.HasValue)
                    .Select(p => p.MaxCuotasSinInteresPermitidas!.Value)
                    .ToListAsync();

                if (restricciones.Count > 0)
                    limiteProductos = restricciones.Min();
            }

            int efectivo;
            bool limitadoPorProducto;

            if (limiteProductos.HasValue)
            {
                efectivo = Math.Min(maxTarjeta, limiteProductos.Value);
                limitadoPorProducto = limiteProductos.Value < maxTarjeta;
            }
            else
            {
                efectivo = maxTarjeta;
                limitadoPorProducto = false;
            }

            return new MaxCuotasSinInteresResultado
            {
                TarjetaId = tarjetaId,
                MaxCuotas = Math.Max(1, efectivo),
                LimitadoPorProducto = limitadoPorProducto
            };
        }

        public async Task<List<MontoPorPuntajeCreditoViewModel>> GetMontosPorPuntajeAsync()
        {
            var existentes = await _context.ConfiguracionCreditoMontosPorPuntaje
                .AsNoTracking()
                .OrderBy(x => x.Puntaje)
                .ToListAsync();

            var resultado = new List<MontoPorPuntajeCreditoViewModel>();

            for (var p = 0; p <= 10; p++)
            {
                var e = existentes.FirstOrDefault(x => x.Puntaje == p);
                resultado.Add(e != null
                    ? new MontoPorPuntajeCreditoViewModel
                    {
                        Id = e.Id,
                        Puntaje = e.Puntaje,
                        MontoMaximoFinanciable = e.MontoMaximoFinanciable,
                        RequiereAnalisis = e.RequiereAnalisis,
                        Activo = e.Activo,
                        Orden = e.Orden
                    }
                    : new MontoPorPuntajeCreditoViewModel
                    {
                        Puntaje = p,
                        MontoMaximoFinanciable = 0m,
                        RequiereAnalisis = false,
                        Activo = true,
                        Orden = p
                    });
            }

            return resultado;
        }

        public async Task<(bool Ok, List<string> Errores)> GuardarMontosPorPuntajeAsync(
            List<MontoPorPuntajeCreditoViewModel> items,
            string usuario)
        {
            var errores = new List<string>();

            if (items == null || items.Count == 0)
            {
                errores.Add("No se recibieron registros de monto por puntaje.");
                return (false, errores);
            }

            var puntajesRecibidos = items.Select(i => i.Puntaje).ToList();

            var repetidos = puntajesRecibidos.GroupBy(p => p).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
            if (repetidos.Any())
                errores.Add($"Puntajes duplicados: {string.Join(", ", repetidos)}.");

            var fueraDeRango = puntajesRecibidos.Where(p => p < 0 || p > 10).ToList();
            if (fueraDeRango.Any())
                errores.Add($"Puntajes fuera de rango 0–10: {string.Join(", ", fueraDeRango)}.");

            if (items.Any(i => i.MontoMaximoFinanciable < 0))
                errores.Add("Los montos no pueden ser negativos.");

            if (errores.Any())
                return (false, errores);

            var puntajesIds = items.Where(i => i.Id > 0).Select(i => i.Id).ToList();
            var existentes = puntajesIds.Count > 0
                ? await _context.ConfiguracionCreditoMontosPorPuntaje
                    .Where(e => puntajesIds.Contains(e.Id))
                    .ToDictionaryAsync(e => e.Id)
                : new Dictionary<int, ConfiguracionCreditoMontoPorPuntaje>();

            var existentesPorPuntaje = await _context.ConfiguracionCreditoMontosPorPuntaje
                .Where(e => puntajesRecibidos.Contains(e.Puntaje))
                .ToDictionaryAsync(e => e.Puntaje);

            var fecha = DateTime.UtcNow;
            var renglones = new List<string?>();

            foreach (var item in items)
            {
                ConfiguracionCreditoMontoPorPuntaje? entidad = null;

                if (item.Id > 0 && existentes.TryGetValue(item.Id, out var porId))
                    entidad = porId;
                else if (existentesPorPuntaje.TryGetValue(item.Puntaje, out var porPuntaje))
                    entidad = porPuntaje;

                if (entidad != null)
                {
                    entidad.MontoMaximoFinanciable = item.MontoMaximoFinanciable;
                    entidad.RequiereAnalisis = item.RequiereAnalisis;
                    entidad.Activo = item.Activo;
                    entidad.Orden = item.Orden;
                    entidad.FechaActualizacion = fecha;
                    entidad.UsuarioActualizacion = usuario;
                }
                else
                {
                    entidad = new ConfiguracionCreditoMontoPorPuntaje
                    {
                        Puntaje = item.Puntaje,
                        MontoMaximoFinanciable = item.MontoMaximoFinanciable,
                        RequiereAnalisis = item.RequiereAnalisis,
                        Activo = item.Activo,
                        Orden = item.Orden,
                        FechaActualizacion = fecha,
                        UsuarioActualizacion = usuario
                    };
                    _context.ConfiguracionCreditoMontosPorPuntaje.Add(entidad);
                }

                renglones.Add(RenglonDe(entidad, $"Puntaje {entidad.Puntaje}", CamposMontoPorPuntaje));
            }

            AuditarRenglones(AccionAuditoriaMontosPorPuntaje, "Montos por puntaje", "Cambió los montos por puntaje", renglones);
            await _context.SaveChangesAsync();

            _logger.LogInformation(
                "Montos por puntaje 0–10 guardados — {Count} registros — Usuario {Usuario}",
                items.Count, usuario);

            return (true, errores);
        }

        public async Task<List<CuotaCreditoPersonalViewModel>> GetCuotasCreditoPersonalAsync()
        {
            var existentes = await _context.ConfiguracionCreditoPersonalCuotas
                .AsNoTracking()
                .OrderBy(x => x.Orden)
                .ThenBy(x => x.CantidadCuotas)
                .ToListAsync();

            var vms = existentes.Select(e => new CuotaCreditoPersonalViewModel
            {
                Id = e.Id,
                CantidadCuotas = e.CantidadCuotas,
                TasaMensual = e.TasaMensual,
                Activo = e.Activo,
                Orden = e.Orden
            }).ToList();

            // CSR-ML5: cuotas sin recargo de TODOS los planes (activos e inactivos, la pantalla
            // admin edita ambos) en una unica query batch — reutiliza el mismo helper que ya usa
            // ResolverPlanesCreditoPersonalAsync (CSR-ML4), evita una query por plan.
            var cuotasSinRecargoPorPlan = await CargarCuotasSinRecargoPorPlanAsync(vms);
            foreach (var vm in vms)
            {
                vm.CuotasSinRecargo = cuotasSinRecargoPorPlan.TryGetValue(vm.Id, out var numeros)
                    ? numeros.ToList()
                    : new List<int>();
            }

            return vms;
        }

        public async Task<List<CuotaCreditoPersonalViewModel>> GetCuotasCreditoPersonalActivasAsync()
        {
            var activas = await _context.ConfiguracionCreditoPersonalCuotas
                .AsNoTracking()
                .Where(x => x.Activo)
                .OrderBy(x => x.CantidadCuotas)
                .ToListAsync();

            return activas.Select(e => new CuotaCreditoPersonalViewModel
            {
                Id = e.Id,
                CantidadCuotas = e.CantidadCuotas,
                TasaMensual = e.TasaMensual,
                Activo = e.Activo,
                Orden = e.Orden
            }).ToList();
        }

        public async Task<PlanesCreditoPersonalResultado> ResolverPlanesCreditoPersonalAsync(IEnumerable<int> productoIds)
        {
            var ids = productoIds?.Where(id => id > 0).Distinct().OrderBy(id => id).ToArray() ?? Array.Empty<int>();
            var globales = await GetCuotasCreditoPersonalActivasAsync();

            // Fallback del porcentaje: cuando una fila global existe para una cantidad pero su
            // TasaMensual propia es null, se completa con el recargo unico legacy de ConfiguracionPago
            // (ver ObtenerTasaInteresMensualCreditoPersonalAsync). Se resuelve una sola vez acá y se
            // propaga a ambas construcciones de planes de abajo. Si tampoco hay recargo legacy
            // configurado, el plan queda sin porcentaje igual que antes (configuracion invalida).
            var legacyTasaGlobal = await ObtenerTasaInteresMensualCreditoPersonalAsync();

            // CSR-ML4: cuotas sin recargo de TODOS los planes globales activos en una unica query
            // batch (evita N+1 — una consulta por plan resuelto). El plan resuelto la transporta en
            // PlanCuotaCreditoPersonal.CuotasSinRecargo: los call sites de SimularPlanCredito no
            // vuelven a consultar GetCuotasSinRecargoAsync por separado.
            var cuotasSinRecargoPorPlan = await CargarCuotasSinRecargoPorPlanAsync(globales);

            // Sin productos financiados solo puede regir la tabla global. Sin planes activos no hay
            // cuotas disponibles: rechazo explicito, nunca fallback a un rango.
            if (ids.Length == 0)
                return globales.Count == 0
                    ? PlanesCreditoPersonalResultado.SinPlanesGlobales(SinPlanesGlobalesMensaje)
                    : PlanesCreditoPersonalResultado.Resuelto(
                        ConstruirPlanesSoloGlobales(globales, cuotasSinRecargoPorPlan, legacyTasaGlobal),
                        OrigenPlanesCredito.Global);

            var planesProducto = await _context.ProductoCreditoPersonalCuotas
                .AsNoTracking()
                .Where(p => ids.Contains(p.ProductoId) && p.Activo && !p.Producto.IsDeleted)
                .Select(p => new { p.ProductoId, p.CantidadCuotas, p.TasaMensual })
                .ToListAsync();

            var porProducto = planesProducto
                .GroupBy(p => p.ProductoId)
                .ToDictionary(g => g.Key, g => g.Select(p => p.CantidadCuotas).ToHashSet());

            var productosSinPlanPropio = ids.Where(id => !porProducto.ContainsKey(id)).ToArray();
            var hayProductoSinPlanes = productosSinPlanPropio.Length > 0;

            // Ningun producto tiene configuracion personalizada: rige la global tal cual. Sin planes
            // globales activos no hay cuotas disponibles: rechazo, nunca fallback a un rango.
            if (porProducto.Count == 0)
                return globales.Count == 0
                    ? PlanesCreditoPersonalResultado.SinPlanesGlobales(SinPlanesGlobalesMensaje)
                    : PlanesCreditoPersonalResultado.Resuelto(
                        ConstruirPlanesSoloGlobales(globales, cuotasSinRecargoPorPlan, legacyTasaGlobal),
                        OrigenPlanesCredito.Global);

            // Cantidades efectivas: interseccion de los sets de cada producto con planes propios.
            // La configuracion personalizada REEMPLAZA a la global para ese producto: no incorpora
            // cantidades que solo existan globalmente.
            HashSet<int>? cantidades = null;
            foreach (var set in porProducto.Values)
            {
                cantidades = cantidades == null
                    ? new HashSet<int>(set)
                    : new HashSet<int>(cantidades.Intersect(set));
            }

            var cantidadesPorProducto = ConstruirCantidadesPorProducto(ids, porProducto, globales);

            // Un producto sin planes propios depende de la tabla global. Sin planes globales activos
            // ese producto no tiene cuotas disponibles: la venta no es financiable. No hay fallback
            // a un rango que ofreceria cantidades que ningun plan habilita.
            if (hayProductoSinPlanes && globales.Count == 0)
                return PlanesCreditoPersonalResultado.SinPlanesGlobales(
                    SinPlanesGlobalesMensaje, cantidadesPorProducto);

            // Producto sin planes propios hereda la global: interseca con las cantidades globales.
            if (hayProductoSinPlanes)
                cantidades!.IntersectWith(globales.Select(g => g.CantidadCuotas));

            // Interseccion vacia: la venta NO es financiable. No se cae al rango ni a la tasa
            // global; ese fallback permitia financiar combinaciones que ningun producto admite.
            if (cantidades!.Count == 0)
                return PlanesCreditoPersonalResultado.SinInterseccion(
                    ComponerMensajeSinInterseccion(cantidadesPorProducto),
                    cantidadesPorProducto);

            // El plan de cuotas (fila global) es la autoridad primaria del porcentaje. Cuando existe
            // una cuota global para esta cantidad, su TasaMensual manda; si esa fila no trae un
            // porcentaje propio (null), se completa con el recargo legacy unico de ConfiguracionPago
            // (legacyTasaGlobal, resuelto una sola vez arriba) — y solo si tampoco hay recargo legacy
            // configurado el plan queda sin porcentaje (configuracion invalida). La tasa propia de
            // ProductoCreditoPersonalCuota sigue sin ser fuente de porcentaje: solo decide que
            // cantidades ofrece ese producto, y solo se usa cuando NINGUNA cuota global cubre esa
            // cantidad (unica fuente disponible en ese caso — ahí tampoco hay fallback legacy: no
            // existe fila global de la que colgarlo).
            var resultado = new List<PlanCuotaCreditoPersonal>();
            foreach (var cantidad in cantidades.OrderBy(c => c))
            {
                var entradaGlobal = globales.FirstOrDefault(g => g.CantidadCuotas == cantidad);

                // Sin fila global para esta cantidad no hay porcentaje valido: null (invalido),
                // nunca la tasa propia del producto ni el recargo legacy (que solo es fallback DE
                // una fila global existente, no de una cantidad inexistente en la tabla global).
                decimal? tasaResuelta = entradaGlobal != null
                    ? entradaGlobal.TasaMensual ?? legacyTasaGlobal
                    : null;

                // CSR-ML4: mismo origen que la tasa — solo el plan GLOBAL aporta CuotasSinRecargo.
                // Sin cuota global para esta cantidad no hay exclusiones (coherente con tasaResuelta
                // null: ya es un plan invalido, ProductoCreditoPersonalCuota no la sustituye).
                var cuotasSinRecargoResueltas = entradaGlobal == null
                    ? Array.Empty<int>()
                    : ObtenerCuotasSinRecargoValidadas(
                        entradaGlobal.Id, cantidad, tasaResuelta, cuotasSinRecargoPorPlan);

                resultado.Add(new PlanCuotaCreditoPersonal(
                    cantidad,
                    tasaResuelta,
                    planesProducto
                        .Where(p => p.CantidadCuotas == cantidad)
                        .Select(p => p.ProductoId)
                        .Distinct()
                        .OrderBy(id => id)
                        .ToArray(),
                    hayProductoSinPlanes,
                    cuotasSinRecargoResueltas));
            }

            return PlanesCreditoPersonalResultado.Resuelto(
                resultado,
                hayProductoSinPlanes ? OrigenPlanesCredito.Mixto : OrigenPlanesCredito.Producto,
                cantidadesPorProducto);
        }

        private static IReadOnlyList<PlanCuotaCreditoPersonal> ConstruirPlanesSoloGlobales(
            List<CuotaCreditoPersonalViewModel> globales,
            IReadOnlyDictionary<int, IReadOnlyList<int>> cuotasSinRecargoPorPlan,
            decimal? legacyTasaGlobal)
        {
            // La tasa de cada cuota global es la resolucion final; si esa cuota no trae su propio
            // porcentaje (null), se completa con el recargo legacy unico (legacyTasaGlobal). Solo si
            // tampoco hay recargo legacy configurado el plan queda sin porcentaje (invalido).
            return globales
                .OrderBy(g => g.CantidadCuotas)
                .Select(g =>
                {
                    var tasaResuelta = g.TasaMensual ?? legacyTasaGlobal;
                    return new PlanCuotaCreditoPersonal(
                        g.CantidadCuotas,
                        tasaResuelta,
                        Array.Empty<int>(),
                        true,
                        ObtenerCuotasSinRecargoValidadas(g.Id, g.CantidadCuotas, tasaResuelta, cuotasSinRecargoPorPlan));
                })
                .ToArray();
        }

        /// <summary>
        /// CSR-ML4 — Fase 1: carga en una unica query batch las cuotas sin recargo de todos los
        /// planes globales activos que se estan resolviendo (evita una query por plan). Devuelve un
        /// lookup por <c>ConfiguracionCreditoPersonalCuota.Id</c>, cada lista ya ordenada ascendente
        /// (misma garantia que <see cref="GetCuotasSinRecargoAsync"/>).
        /// </summary>
        private async Task<IReadOnlyDictionary<int, IReadOnlyList<int>>> CargarCuotasSinRecargoPorPlanAsync(
            List<CuotaCreditoPersonalViewModel> globales)
        {
            if (globales.Count == 0)
                return new Dictionary<int, IReadOnlyList<int>>();

            var idsGlobales = globales.Select(g => g.Id).ToArray();

            var filas = await _context.ConfiguracionCreditoPersonalCuotasSinRecargo
                .AsNoTracking()
                .Where(c => idsGlobales.Contains(c.ConfiguracionCreditoPersonalCuotaId))
                .OrderBy(c => c.NumeroCuota)
                .Select(c => new { c.ConfiguracionCreditoPersonalCuotaId, c.NumeroCuota })
                .ToListAsync();

            return filas
                .GroupBy(f => f.ConfiguracionCreditoPersonalCuotaId)
                .ToDictionary(
                    g => g.Key,
                    g => (IReadOnlyList<int>)g.Select(f => f.NumeroCuota).ToArray());
        }

        /// <summary>
        /// CSR-ML4 — Fase 8: validacion defensiva de la seleccion persistida de cuotas sin recargo
        /// de un plan, contra la misma regla pura que ya usa la persistencia
        /// (<see cref="ConfiguracionCreditoPersonalCuotaSinRecargoRules.Validar"/>). La
        /// administracion ya valida al guardar, pero esto no confia ciegamente en el contenido de
        /// la tabla: numeros fuera de rango, duplicados, o todas las cuotas excluidas con un
        /// recargo &gt; 0 no se silencian ni se convierten en lista vacia — se rechaza resolviendo el
        /// plan (falla ruidosamente), igual que otras invariantes "no deberia pasar" de este service.
        /// </summary>
        private static IReadOnlyList<int> ObtenerCuotasSinRecargoValidadas(
            int planId,
            int cantidadCuotas,
            decimal? tasaMensual,
            IReadOnlyDictionary<int, IReadOnlyList<int>> cuotasSinRecargoPorPlan)
        {
            if (!cuotasSinRecargoPorPlan.TryGetValue(planId, out var numeros) || numeros.Count == 0)
                return Array.Empty<int>();

            var errores = ConfiguracionCreditoPersonalCuotaSinRecargoRules.Validar(cantidadCuotas, tasaMensual, numeros);
            if (errores.Count > 0)
                throw new InvalidOperationException(
                    $"Las cuotas sin recargo guardadas para el plan de crédito personal #{planId} ({cantidadCuotas} cuotas) " +
                    $"no son válidas: {string.Join(" ", errores)}");

            return numeros;
        }

        private static Dictionary<int, IReadOnlyList<int>> ConstruirCantidadesPorProducto(
            IReadOnlyList<int> ids,
            IReadOnlyDictionary<int, HashSet<int>> porProducto,
            List<CuotaCreditoPersonalViewModel> globales)
        {
            var cantidadesGlobales = globales.Select(g => g.CantidadCuotas).OrderBy(c => c).ToArray();

            return ids.ToDictionary(
                id => id,
                id => porProducto.TryGetValue(id, out var propias)
                    ? (IReadOnlyList<int>)propias.OrderBy(c => c).ToArray()
                    : cantidadesGlobales);
        }

        private static string ComponerMensajeSinInterseccion(
            IReadOnlyDictionary<int, IReadOnlyList<int>> cantidadesPorProducto)
        {
            var detalle = string.Join("; ", cantidadesPorProducto
                .OrderBy(par => par.Key)
                .Select(par => par.Value.Count == 0
                    ? $"producto #{par.Key}: sin cuotas habilitadas"
                    : $"producto #{par.Key}: {string.Join(", ", par.Value)}"));

            return "Los productos de esta venta no tienen ninguna cantidad de cuotas de crédito personal en común, " +
                   $"así que no se puede financiar con este medio de pago ({detalle}).";
        }

        public async Task<(bool Ok, List<string> Errores)> GuardarCuotasCreditoPersonalAsync(
            List<CuotaCreditoPersonalViewModel> items,
            string usuario)
        {
            var errores = new List<string>();

            items ??= new List<CuotaCreditoPersonalViewModel>();

            var cuotasRecibidas = items.Select(i => i.CantidadCuotas).ToList();

            var repetidas = cuotasRecibidas.GroupBy(c => c).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
            if (repetidas.Any())
                errores.Add($"Cantidades de cuotas duplicadas: {string.Join(", ", repetidas)}.");

            var fueraDeRango = cuotasRecibidas.Where(c => c < 1 || c > 120).ToList();
            if (fueraDeRango.Any())
                errores.Add($"Cantidades de cuotas fuera de rango 1–120: {string.Join(", ", fueraDeRango)}.");

            if (items.Any(i => i.TasaMensual < 0))
                errores.Add("Las tasas mensuales no pueden ser negativas.");

            // Un plan activo puede guardarse sin recargo explicito: al resolverse contra una venta
            // (ResolverPlanesCreditoPersonalAsync), esa cantidad completa el porcentaje con el
            // recargo global legacy si existe; sin recargo legacy tampoco, sigue siendo invalido en
            // ese momento (no acá). 0 % es igual de valido y no dispara ningun fallback.

            if (errores.Any())
                return (false, errores);

            var ids = items.Where(i => i.Id > 0).Select(i => i.Id).ToList();
            var existentesPorId = ids.Count > 0
                ? await _context.ConfiguracionCreditoPersonalCuotas
                    .Where(e => ids.Contains(e.Id))
                    .ToDictionaryAsync(e => e.Id)
                : new Dictionary<int, ConfiguracionCreditoPersonalCuota>();

            var existentesPorCuota = await _context.ConfiguracionCreditoPersonalCuotas
                .Where(e => cuotasRecibidas.Contains(e.CantidadCuotas))
                .ToDictionaryAsync(e => e.CantidadCuotas);

            var fecha = DateTime.UtcNow;

            foreach (var item in items)
            {
                ConfiguracionCreditoPersonalCuota? entidad = null;

                if (item.Id > 0 && existentesPorId.TryGetValue(item.Id, out var porId))
                    entidad = porId;
                else if (existentesPorCuota.TryGetValue(item.CantidadCuotas, out var porCuota))
                    entidad = porCuota;

                if (entidad != null)
                {
                    // Fase 4.5 (C-15, revisión de Codex): la habilitación para dólares la dio un SuperAdmin para ESA cantidad de cuotas. Si se cambia la
                    // cantidad del plan, la habilitación no se traslada: queda desactivada y hay que volver a pedirla (auditada) en Créditos en dólares.
                    if (entidad.PermiteDolares && entidad.CantidadCuotas != item.CantidadCuotas)
                    {
                        _logger.LogWarning(
                            "Plan de crédito personal {Id}: cambió de {Antes} a {Despues} cuotas; se quitó la habilitación para créditos en dólares (C-15).",
                            entidad.Id, entidad.CantidadCuotas, item.CantidadCuotas);
                        entidad.PermiteDolares = false;
                    }
                    entidad.CantidadCuotas = item.CantidadCuotas;
                    entidad.TasaMensual = item.TasaMensual;
                    entidad.Activo = item.Activo;
                    entidad.Orden = item.Orden;
                    entidad.FechaActualizacion = fecha;
                    entidad.UsuarioActualizacion = usuario;
                }
                else
                {
                    entidad = new ConfiguracionCreditoPersonalCuota
                    {
                        CantidadCuotas = item.CantidadCuotas,
                        TasaMensual = item.TasaMensual,
                        Activo = item.Activo,
                        Orden = item.Orden,
                        FechaActualizacion = fecha,
                        UsuarioActualizacion = usuario
                    };
                    _context.ConfiguracionCreditoPersonalCuotas.Add(entidad);
                }

                var plan = $"el plan de {TextoUi.Cantidad(entidad.CantidadCuotas, "cuota")}";
                AuditarEntidad(entidad, AccionAuditoriaPlanCreditoPersonal, nameof(ConfiguracionCreditoPersonalCuota),
                    $"Agregó {plan}", CamposPlanCreditoPersonalAlta, $"Cambió {plan}", CamposPlanCreditoPersonal);
            }

            await _context.SaveChangesAsync();

            _logger.LogInformation(
                "Cuotas de Credito Personal guardadas — {Count} registros — Usuario {Usuario}",
                items.Count, usuario);

            return (true, errores);
        }

        public async Task<IReadOnlyList<int>> GetCuotasSinRecargoAsync(int configuracionCreditoPersonalCuotaId)
        {
            return await _context.ConfiguracionCreditoPersonalCuotasSinRecargo
                .AsNoTracking()
                .Where(c => c.ConfiguracionCreditoPersonalCuotaId == configuracionCreditoPersonalCuotaId)
                .OrderBy(c => c.NumeroCuota)
                .Select(c => c.NumeroCuota)
                .ToListAsync();
        }

        public async Task<(bool Ok, List<string> Errores)> GuardarCuotasSinRecargoCreditoPersonalAsync(
            int configuracionCreditoPersonalCuotaId,
            IReadOnlyList<int> numerosCuota,
            string usuario)
        {
            var errores = new List<string>();

            numerosCuota ??= Array.Empty<int>();

            var plan = await _context.ConfiguracionCreditoPersonalCuotas
                .Include(p => p.CuotasSinRecargo)
                .FirstOrDefaultAsync(p => p.Id == configuracionCreditoPersonalCuotaId);

            if (plan == null)
            {
                errores.Add("El plan de crédito personal elegido no existe.");
                return (false, errores);
            }

            errores.AddRange(ConfiguracionCreditoPersonalCuotaSinRecargoRules.Validar(
                plan.CantidadCuotas, plan.TasaMensual, numerosCuota));

            if (errores.Any())
                return (false, errores);

            var antes = plan.CuotasSinRecargo.Select(c => c.NumeroCuota).Distinct().Order().ToList();
            var despues = numerosCuota.Distinct().Order().ToList();
            if (!antes.SequenceEqual(despues))
            {
                static string Lista(List<int> numeros) => numeros.Count == 0 ? "ninguna" : string.Join(", ", numeros);
                _auditoria?.AgregarEvento(ModuloAuditoriaPlanes, AccionAuditoriaCuotasSinRecargo,
                    $"{nameof(ConfiguracionCreditoPersonalCuota)}:{plan.Id}",
                    DiferenciasAuditoria.Detalle($"Cambió las cuotas sin recargo del plan de {TextoUi.Cantidad(plan.CantidadCuotas, "cuota")}",
                        $"{Lista(antes)} → {Lista(despues)}"));
            }

            _context.ConfiguracionCreditoPersonalCuotasSinRecargo.RemoveRange(plan.CuotasSinRecargo);

            var fecha = DateTime.UtcNow;
            foreach (var numero in numerosCuota.Distinct().OrderBy(n => n))
            {
                _context.ConfiguracionCreditoPersonalCuotasSinRecargo.Add(
                    new ConfiguracionCreditoPersonalCuotaSinRecargo
                    {
                        ConfiguracionCreditoPersonalCuotaId = plan.Id,
                        NumeroCuota = numero
                    });
            }

            plan.FechaActualizacion = fecha;
            plan.UsuarioActualizacion = usuario;

            await _context.SaveChangesAsync();

            _logger.LogInformation(
                "Cuotas sin recargo guardadas para plan {PlanId} ({CantidadCuotas} cuotas) — " +
                "{Count} numeros — Usuario {Usuario}",
                plan.Id, plan.CantidadCuotas, numerosCuota.Distinct().Count(), usuario);

            return (true, errores);
        }
    }
}
