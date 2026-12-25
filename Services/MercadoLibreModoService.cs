using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Constants;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Services
{
    /// <summary>Datos que necesita la regla del modo real. Se arman desde la base; la regla no consulta nada.</summary>
    public sealed record EntradaModoReal(
        DateTime AhoraUtc,
        bool ModoSimulacion,
        bool CredencialesConfiguradas,
        bool CuentaActiva,
        bool CuentaConTokens,
        DateTime? UltimaPruebaConexionUtc,
        bool? UltimaPruebaConexionOk,
        bool SyncAutomaticaStock,
        bool SyncAutomaticaPrecio,
        int OrdenesOperativasConVentaSinLiquidar,
        int OrdenesOperativasSinVenta,
        bool PermitirPublicacionDesdeErp,
        int LotesSimulados,
        bool WebhookHabilitado,
        int NotificacionesUltimos7Dias,
        int CuentasActivas);

    public sealed record EvaluacionModoReal(IReadOnlyList<CondicionModoReal> Prerrequisitos, IReadOnlyList<CondicionModoReal> Advertencias)
    {
        public bool Cumple => Prerrequisitos.All(p => p.Cumplida);
        public IEnumerable<string> Bloqueos => Prerrequisitos.Where(p => !p.Cumplida).Select(p => p.Codigo);
    }

    /// <summary>
    /// LA regla del paso a modo real (§5 del diseño). Pura: sin base, reloj ni entorno, para probarla sin infraestructura. P1-P6 bloquean;
    /// las advertencias vigentes (A1-A6) hay que marcarlas leídas. P6 sale de A2 (D6): una orden operativa simulada con venta y sin liquidar
    /// queda varada en modo real, porque ya no se liquida (<c>MercadoLibreOrderService.RegistrarLiquidacionAsync</c>) ni se puede ignorar
    /// (<c>MarcarIgnoradaAsync</c> rechaza las que tienen venta).
    /// </summary>
    public static class ReglaModoRealMercadoLibre
    {
        public static readonly TimeSpan VentanaPruebaConexion = TimeSpan.FromMinutes(60);
        public static readonly TimeSpan VentanaNotificaciones = TimeSpan.FromDays(7);

        public static EvaluacionModoReal Evaluar(EntradaModoReal e)
        {
            var pruebaVigente = e.UltimaPruebaConexionOk == true && e.UltimaPruebaConexionUtc is { } prueba
                && prueba <= e.AhoraUtc.AddMinutes(5) && e.AhoraUtc - prueba <= VentanaPruebaConexion;

            var prerrequisitos = new List<CondicionModoReal>
            {
                new("P1", "Credenciales de la aplicación cargadas", e.CredencialesConfiguradas,
                    e.CredencialesConfiguradas
                        ? "ClientId, ClientSecret y RedirectUri están cargados en el servidor."
                        : "Faltan ClientId, ClientSecret o RedirectUri en la configuración del servidor (sección MercadoLibre)."),
                new("P2", "Cuenta conectada, activa y con tokens", e.CuentaActiva && e.CuentaConTokens,
                    !e.CuentaActiva
                        ? "No hay una cuenta de Mercado Libre activa para la configuración. Conectala desde Conexión."
                        : e.CuentaConTokens ? "La cuenta está activa y tiene sus tokens guardados." : "La cuenta no tiene tokens guardados: volvé a conectarla."),
                new("P3", "Prueba de conexión correcta en los últimos 60 minutos", pruebaVigente,
                    pruebaVigente
                        ? "La última prueba de conexión fue correcta y está vigente."
                        : e.UltimaPruebaConexionUtc is null
                            ? "Nunca se probó la conexión. Usá «Probar conexión» en Conexión."
                            : e.UltimaPruebaConexionOk == true
                                ? "La última prueba correcta tiene más de 60 minutos. Volvé a probar la conexión."
                                : "La última prueba de conexión falló. Revisá la cuenta y volvé a probar."),
                new("P4", "Sincronizaciones automáticas de stock y precio apagadas", !e.SyncAutomaticaStock && !e.SyncAutomaticaPrecio,
                    !e.SyncAutomaticaStock && !e.SyncAutomaticaPrecio
                        ? "Están apagadas: activar no envía stock ni precio por sí mismo."
                        : "Apagalas en Configuración → Automatización: si no, la primera notificación de una publicación envía stock o precio reales."),
                new("P5", "El modo vigente es simulación", e.ModoSimulacion,
                    e.ModoSimulacion ? "Hoy opera en simulación." : "Mercado Libre ya está en modo real."),
                new("P6", "Sin órdenes operativas simuladas con venta y sin liquidar", e.OrdenesOperativasConVentaSinLiquidar == 0,
                    e.OrdenesOperativasConVentaSinLiquidar == 0
                        ? "No hay órdenes operativas simuladas pendientes de liquidar."
                        : e.OrdenesOperativasConVentaSinLiquidar == 1
                            ? "Hay 1 orden operativa simulada con venta y sin liquidar. En modo real no se liquida ni se puede ignorar: liquidala antes en simulación."
                            : $"Hay {e.OrdenesOperativasConVentaSinLiquidar} órdenes operativas simuladas con venta y sin liquidar. En modo real no se liquidan ni se pueden ignorar: liquidalas antes en simulación.")
            };

            var advertencias = new List<CondicionModoReal>();
            if (e.PermitirPublicacionDesdeErp)
                advertencias.Add(new("A1", "La publicación desde el ERP está permitida", false,
                    "No depende del modo: cada borrador sigue exigiendo marcar «Publicación REAL». El runbook la pide apagada el primer día."));
            if (e.OrdenesOperativasSinVenta > 0)
                advertencias.Add(new("A2", "Órdenes operativas simuladas sin venta", false,
                    $"Hay {e.OrdenesOperativasSinVenta}. En modo real se pueden ignorar, pero si se les crea la venta ya no se liquidan."));
            if (e.LotesSimulados > 0)
                advertencias.Add(new("A3", "Aumentos masivos en estado simulado", false,
                    $"Hay {e.LotesSimulados}. En modo real, aplicarlos exige confirmar «REAL» y cambia precios en Mercado Libre."));
            if (!e.WebhookHabilitado)
                advertencias.Add(new("A4", "Las notificaciones de Mercado Libre están apagadas en el servidor", false,
                    "MercadoLibre:Webhook:Enabled = false: no se procesan ni se reencolan notificaciones. Es un arranque más conservador."));
            if (e.CuentaActiva && e.NotificacionesUltimos7Dias == 0)
                advertencias.Add(new("A5", "Ninguna notificación de la cuenta en 7 días", false,
                    "Puede indicar que el webhook no llega. Revisá la dirección configurada en Mercado Libre Developers."));
            if (e.CuentasActivas > 1)
                advertencias.Add(new("A6", "Más de una cuenta activa", false,
                    $"Hay {e.CuentasActivas} cuentas activas. El modo real vale para todas."));

            return new EvaluacionModoReal(prerrequisitos, advertencias);
        }
    }

    /// <summary>
    /// Control del modo de operación de Mercado Libre (diseño: <c>docs/mercadolibre-control-modo-real-diseno.md</c>). Usa el
    /// <see cref="AppDbContext"/> del pedido para que el cambio, su auditoría (<see cref="ISeguridadAuditoriaService.AgregarEvento"/>) y la
    /// línea del registro de operaciones se guarden en la misma operación. Nada de este servicio llama a la API de Mercado Libre.
    /// </summary>
    public sealed class MercadoLibreModoService(
        AppDbContext context,
        IMercadoLibreConfiguracionService configuracion,
        ICurrentUserService usuario,
        ISeguridadAuditoriaService auditoria,
        INotificacionService notificaciones,
        UserManager<ApplicationUser> userManager,
        IOptions<MercadoLibreOptions> opciones,
        IConfiguration configuration,
        ILogger<MercadoLibreModoService> logger) : IMercadoLibreModoService
    {
        public const string Modulo = "mercadolibre";
        public const string AccionPermiso = "realmode";
        public const string AccionPermisoAlternativaReversion = "config";
        public const string AccionActivar = "ActivarModoReal";
        public const string AccionVolver = "VolverASimulacion";
        public const string AccionRechazo = "ActivarModoRealRechazado";
        public const string OperacionCambioModo = "CambioModo";
        public const string FraseConfirmacion = "MODO REAL";

        public const string MensajeConcurrencia =
            "Otro usuario cambió la configuración de Mercado Libre mientras confirmabas. No se activó nada: revisá la vista previa.";
        public const string MensajeReautenticacion = "No se pudo verificar tu contraseña. No se activó nada.";
        public const string MensajeBloqueado =
            "Tu usuario está bloqueado temporalmente por intentos fallidos. Esperá unos minutos y volvé a intentarlo. No se activó nada.";
        /// <summary>DEF-011: el bloqueo de un administrador no se levanta esperando.</summary>
        public const string MensajeBloqueadoAdministrativo =
            "Tu usuario está bloqueado por un administrador. Contactá al administrador. No se activó nada.";

        private const int MaxDetalle = 1000;

        public async Task<bool> EsModoSimulacionAsync(CancellationToken ct = default) =>
            await context.MercadoLibreConfiguraciones.AsNoTracking().OrderBy(c => c.Id)
                .Select(c => (bool?)c.ModoSimulacion).FirstOrDefaultAsync(ct) ?? true;

        public async Task<MercadoLibreModoEstadoViewModel> ObtenerEstadoAsync(CancellationToken ct = default)
        {
            var config = await context.MercadoLibreConfiguraciones.AsNoTracking().OrderBy(c => c.Id)
                .Select(c => new { c.ModoSimulacion, c.AccountId }).FirstOrDefaultAsync(ct);
            var cuenta = await CuentaEfectivaAsync(config?.AccountId, ct);
            var historial = await ListarHistorialAsync(10, ct);
            var modoSimulacion = config?.ModoSimulacion ?? true;
            // «Desde» solo si el último evento auditado coincide con el modo vigente (una base anterior a este control puede
            // estar en real sin evento de activación).
            var ultimo = historial.FirstOrDefault() is { } e && e.EsActivacion != modoSimulacion ? e : null;
            var desde = DateTime.UtcNow.AddHours(-24);

            return new MercadoLibreModoEstadoViewModel
            {
                ModoSimulacion = modoSimulacion,
                UltimoCambioUtc = ultimo?.FechaUtc,
                UltimoCambioPor = ultimo?.Usuario,
                CuentaNickname = cuenta?.Nickname,
                CuentaMeliUserId = cuenta?.MeliUserId,
                LotesRealesUltimas24h = await LotesRealesDesdeAsync(desde, ct),
                OrdenesSimuladasSinResolver = modoSimulacion ? 0 : await ContarOrdenesSimuladasSinResolverAsync(context, ct),
                PuedeActivar = usuario.HasPermission(Modulo, AccionPermiso),
                PuedeVolverASimulacion = PuedeRevertir(),
                Historial = historial
            };
        }

        /// <summary>
        /// Órdenes operativas simuladas con venta y sin liquidar: el conteo de P6. En simulación bloquea la activación. En modo real es el aviso de
        /// órdenes varadas, que pueden aparecer después de activar: «Crear venta» no mira el modo (una orden de A2 puede recibir su venta en real)
        /// y una operación que leyó simulación termina en simulación. En real no se liquidan (<c>RegistrarLiquidacionAsync</c>) ni se ignoran
        /// (<c>MarcarIgnoradaAsync</c> rechaza las que tienen venta): se resuelven volviendo a simulación.
        /// </summary>
        public static Task<int> ContarOrdenesSimuladasSinResolverAsync(AppDbContext db, CancellationToken ct = default)
        {
            var marcador = MercadoLibreOrderService.RawOperativaLocalMarker;
            return db.MercadoLibreOrders.AsNoTracking().CountAsync(o =>
                o.RawJson != null && o.RawJson.Contains(marcador)
                && o.VentaId != null && o.MovimientoCajaId == null
                && o.EstadoInterno != MercadoLibreOrderEstadoInterno.Liquidada
                && o.EstadoInterno != MercadoLibreOrderEstadoInterno.Ignorada, ct);
        }

        public async Task<MercadoLibreModoRealViewModel> ObtenerVistaPreviaAsync(CancellationToken ct = default)
        {
            // Asegura la fila (nace en simulación) para tener su RowVersion.
            await configuracion.GetAsync(ct);
            var config = await context.MercadoLibreConfiguraciones.AsNoTracking().OrderBy(c => c.Id).FirstAsync(ct);
            var (entrada, cuenta) = await ArmarEntradaAsync(config, ct);
            var evaluacion = ReglaModoRealMercadoLibre.Evaluar(entrada);

            return new MercadoLibreModoRealViewModel
            {
                ModoSimulacion = config.ModoSimulacion,
                CuentaId = cuenta?.Id,
                CuentaNickname = cuenta?.Nickname,
                CuentaMeliUserId = cuenta?.MeliUserId,
                CuentaSiteId = cuenta?.SiteId,
                Prerrequisitos = evaluacion.Prerrequisitos,
                Advertencias = evaluacion.Advertencias,
                SyncAutomaticaStock = config.SyncAutomaticaStock,
                SyncAutomaticaPrecio = config.SyncAutomaticaPrecio,
                PermitirPublicacionDesdeErp = config.PermitirPublicacionDesdeErp,
                ImportacionAutomaticaOrdenes = config.ImportacionAutomaticaOrdenes,
                CrearVentaAutomatica = config.CrearVentaAutomatica,
                WebhookHabilitado = entrada.WebhookHabilitado,
                NotificacionesAReencolar = await context.MercadoLibreWebhookEvents.AsNoTracking()
                    .CountAsync(e => e.Procesado && e.ErrorProcesamiento == MercadoLibreVerificacionWebhook.NotaModoSimulacion, ct),
                LotesSimulados = entrada.LotesSimulados,
                OrdenesOperativasSinLiquidar = entrada.OrdenesOperativasConVentaSinLiquidar,
                OrdenesOperativasSinVenta = entrada.OrdenesOperativasSinVenta,
                LotesRealesUltimas24h = await LotesRealesDesdeAsync(entrada.AhoraUtc.AddHours(-24), ct),
                RowVersion = Convert.ToBase64String(config.RowVersion ?? [])
            };
        }

        public async Task<ResultadoCambioModo> ActivarModoRealAsync(ActivarModoRealViewModel solicitud, CancellationToken ct = default)
        {
            ArgumentNullException.ThrowIfNull(solicitud);

            // 1. Permiso propio, también con Seguridad:OmitirPermisosEnDev (el atributo se omite; el servicio no).
            if (!usuario.HasPermission(Modulo, AccionPermiso))
                return await RechazarAsync("sin el permiso mercadolibre.realmode",
                    "No tenés permiso para activar el modo real de Mercado Libre.", ct);

            // 2. Frase, motivo y declaraciones (O1-O4). Nada de lo escrito por el usuario va al rechazo auditado.
            if (!string.Equals(solicitud.Confirmacion?.Trim(), FraseConfirmacion, StringComparison.Ordinal))
                return await RechazarAsync("frase de confirmación ausente o distinta",
                    $"Para confirmar escribí {FraseConfirmacion}, en mayúsculas. No se activó nada.", ct);

            var motivo = solicitud.Motivo?.Trim() ?? string.Empty;
            var errorMotivo = ValidarMotivo(motivo);
            if (errorMotivo is not null)
                return await RechazarAsync("motivo ausente o fuera de largo", errorMotivo + " No se activó nada.", ct);

            var faltan = DeclaracionesFaltantes(solicitud);
            if (faltan.Count > 0)
                return await RechazarAsync($"declaraciones sin marcar: {string.Join(", ", faltan)}",
                    "Marcá las cuatro declaraciones para activar. No se activó nada.", ct);

            var version = MercadoLibreConfiguracionService.DecodificarVersion(solicitud.RowVersion);
            if (version is null)
                return await RechazarAsync("sin la versión de la vista previa",
                    "Abrí la vista previa del modo real y confirmá desde ahí. No se activó nada.", ct);

            // Un segundo envío después de activar es inocuo (sin contraseña ni auditoría).
            if (!await EsModoSimulacionAsync(ct))
                return ResultadoCambioModo.SinCambio("Mercado Libre ya está en modo real.");

            // 3. Reautenticación ANTES de tocar la configuración: el almacén de Identity guarda en este mismo contexto.
            var reautenticacion = await ReautenticarAsync(solicitud.Contrasena, ct);
            if (reautenticacion is not null)
                return await RechazarAsync(reautenticacion.Value.Detalle, reautenticacion.Value.Mensaje, ct);

            // 4. Evaluación y guardado en UNA transacción serializable (ver IntentarActivarAsync).
            var intento = await IntentarActivarAsync(solicitud, motivo, version, ct);
            if (intento.Rechazo is { } rechazo)
                return await RechazarAsync(rechazo.Detalle, rechazo.Mensaje, ct);
            if (intento.YaEnReal)
                return ResultadoCambioModo.SinCambio("Mercado Libre ya está en modo real.");

            var quien = usuario.GetUsername();
            logger.LogWarning("Mercado Libre pasó a modo real por {Usuario}", quien);
            await NotificarAsync("Mercado Libre pasó a modo real",
                $"{quien} activó el modo real con la cuenta {intento.Cuenta?.Nickname}. Motivo: {motivo}", PrioridadNotificacion.Alta, ct);
            return ResultadoCambioModo.Aplicado(
                "Mercado Libre pasó a modo real. Activar no envió nada a Mercado Libre: las notificaciones retenidas vuelven a la cola en los próximos minutos.");
        }

        private sealed record IntentoActivacion(bool YaEnReal, MercadoLibreAccount? Cuenta, (string Detalle, string Mensaje)? Rechazo)
        {
            public static IntentoActivacion Rechazada(string detalle, string mensaje) => new(false, null, (detalle, mensaje));
        }

        /// <summary>
        /// Prerrequisitos y guardado del modo en una sola transacción SERIALIZABLE: las lecturas de P1-P6 (cuenta, órdenes, configuración)
        /// retienen sus locks de rango hasta el commit, así que nadie asigna una venta a una orden operativa simulada ni desconecta la cuenta entre
        /// la evaluación y el guardado. Quien llega en el medio espera: si llegó antes, la evaluación lo ve (y rechaza); si llega después, ocurre
        /// ya en modo real y lo muestra el aviso de órdenes simuladas sin resolver. En SQL Server la fila de configuración se toma primero con
        /// UPDLOCK (<see cref="BloquearConfiguracionAsync"/>): dos activaciones, o una activación y un Guardar, se encolan en vez de interbloquearse.
        /// Si igual pierde (interbloqueo 1205, conflicto bajo instantáneas 3960 o versión cambiada), la transacción ya se revirtió: se rechaza con el
        /// aviso de concurrencia y se audita el rechazo; nunca un error técnico. RCSI no afecta: el nivel serializable lee con locks.
        /// </summary>
        private async Task<IntentoActivacion> IntentarActivarAsync(
            ActivarModoRealViewModel solicitud, string motivo, byte[] version, CancellationToken ct)
        {
            try
            {
                await using var transaccion = await context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
                await BloquearConfiguracionAsync(ct);

                // Activación estricta: la fila de la vista previa, sin cambios desde entonces.
                var config = await context.MercadoLibreConfiguraciones.OrderBy(c => c.Id).FirstOrDefaultAsync(ct);
                if (config is null || !config.RowVersion.AsSpan().SequenceEqual(version))
                    return IntentoActivacion.Rechazada("la configuración cambió desde la vista previa", MensajeConcurrencia);
                if (!config.ModoSimulacion)
                    return new IntentoActivacion(true, null, null);

                var (entrada, cuenta) = await ArmarEntradaAsync(config, ct);
                var evaluacion = ReglaModoRealMercadoLibre.Evaluar(entrada);
                if (!evaluacion.Cumple)
                {
                    var bloqueos = string.Join(", ", evaluacion.Bloqueos);
                    return IntentoActivacion.Rechazada($"prerrequisitos sin cumplir: {bloqueos}",
                        $"No se cumplen todos los prerrequisitos ({bloqueos}). No se activó nada.");
                }

                var leidas = new HashSet<string>(solicitud.AdvertenciasLeidas ?? [], StringComparer.OrdinalIgnoreCase);
                var sinLeer = evaluacion.Advertencias.Where(a => !leidas.Contains(a.Codigo)).Select(a => a.Codigo).ToList();
                if (sinLeer.Count > 0)
                    return IntentoActivacion.Rechazada($"advertencias sin marcar como leídas: {string.Join(", ", sinLeer)}",
                        $"Marcá como leídas todas las advertencias ({string.Join(", ", sinLeer)}). No se activó nada.");

                var quien = usuario.GetUsername();
                context.Entry(config).Property(c => c.RowVersion).OriginalValue = version;
                config.ModoSimulacion = false;
                config.UpdatedAt = DateTime.UtcNow;
                config.UpdatedBy = quien;

                var advertencias = evaluacion.Advertencias.Count == 0 ? "ninguna" : string.Join(", ", evaluacion.Advertencias.Select(a => a.Codigo));
                auditoria.AgregarEvento(Modulo, AccionActivar, nameof(MercadoLibreConfiguracion), Recortar(
                    $"Simulación → Real. Motivo: {motivo}. Cuenta: {cuenta?.Nickname} (user_id {cuenta?.MeliUserId}). " +
                    $"Prerrequisitos P1-P6 cumplidos. Advertencias leídas: {advertencias}. " +
                    "Declaró: O1 copia de seguridad hecha; O2 autorización del propietario para esta cuenta; O3 leyó los §5, §6 y §8 del runbook y la limitación de los packs; " +
                    $"O4 webhook configurado con la dirección productiva. Navegador: {Recortar(usuario.GetUserAgent() ?? "—", 160)}."));
                context.MercadoLibreSyncLogs.Add(new MercadoLibreSyncLog
                {
                    AccountId = cuenta?.Id,
                    Operacion = OperacionCambioModo,
                    Exito = true,
                    Detalle = Recortar($"Simulación → Real por {quien}. Motivo: {motivo}.", 2000)
                });

                context.CambioModoMercadoLibrePermitido = true;
                await context.SaveChangesAsync(ct);   // el flag, su auditoría y la línea del registro, juntos
                await transaccion.CommitAsync(ct);
                return new IntentoActivacion(false, cuenta, null);
            }
            catch (Exception ex) when (VentaConcurrencia.EsCarreraConOtraOperacion(ex))
            {
                logger.LogWarning(ex, "La activación del modo real de Mercado Libre perdió frente a otra operación simultánea");
                return IntentoActivacion.Rechazada("otra operación simultánea cambió los datos mientras se confirmaba", MensajeConcurrencia);
            }
            finally
            {
                context.CambioModoMercadoLibrePermitido = false;
            }
        }

        /// <summary>
        /// SQL Server: lock de actualización de la fila de configuración hasta el fin de la transacción, ANTES de leerla (mismo recurso que el
        /// UPDATE de Guardar y de la vuelta a simulación). Sin esto, dos lecturas serializables de la misma fila se interbloquean al pasar a
        /// exclusivo. Otros proveedores (SQLite de las pruebas): un único escritor ya serializa. Mismo patrón que <see cref="VentaConcurrencia"/>.
        /// </summary>
        private async Task BloquearConfiguracionAsync(CancellationToken ct)
        {
            if (!context.Database.IsSqlServer())
                return;
            await context.Database
                .SqlQuery<int>($"SELECT TOP (1) [Id] AS [Value] FROM [MercadoLibreConfiguraciones] WITH (UPDLOCK, HOLDLOCK, ROWLOCK) ORDER BY [Id]")
                .ToListAsync(ct);
        }

        public async Task<ResultadoCambioModo> VolverASimulacionAsync(string? motivo, CancellationToken ct = default)
        {
            if (!PuedeRevertir())
                return ResultadoCambioModo.Falla("No tenés permiso para cambiar el modo de Mercado Libre.");

            var texto = motivo?.Trim() ?? string.Empty;
            var errorMotivo = ValidarMotivo(texto);
            if (errorMotivo is not null)
                return ResultadoCambioModo.Falla(errorMotivo);

            var id = await context.MercadoLibreConfiguraciones.AsNoTracking().OrderBy(c => c.Id)
                .Select(c => (int?)c.Id).FirstOrDefaultAsync(ct);
            if (id is null)
                return ResultadoCambioModo.SinCambio("Mercado Libre ya está en modo simulación.");

            var quien = usuario.GetUsername();
            var ahora = DateTime.UtcNow;

            // Tolerante: sin RowVersion, para que un formulario viejo no trabe el botón de pánico. Condicional y atómico con su evento.
            await using var transaccion = await context.Database.BeginTransactionAsync(ct);
            var filas = await context.MercadoLibreConfiguraciones
                .Where(c => c.Id == id && !c.ModoSimulacion)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(c => c.ModoSimulacion, true)
                    .SetProperty(c => c.UpdatedAt, ahora)
                    .SetProperty(c => c.UpdatedBy, quien), ct);

            if (filas == 0)
            {
                await transaccion.RollbackAsync(ct);
                return ResultadoCambioModo.SinCambio("Mercado Libre ya estaba en modo simulación.");
            }

            var accountId = await context.MercadoLibreConfiguraciones.AsNoTracking().Where(c => c.Id == id)
                .Select(c => c.AccountId).FirstOrDefaultAsync(ct);
            var cuenta = await CuentaEfectivaAsync(accountId, ct);
            var lotes = await LotesRealesDesdeAsync(ahora.AddHours(-24), ct);

            auditoria.AgregarEvento(Modulo, AccionVolver, nameof(MercadoLibreConfiguracion), Recortar(
                $"Real → Simulación. Motivo: {texto}. Cuenta: {cuenta?.Nickname ?? "sin cuenta activa"}" +
                (cuenta is null ? "" : $" (user_id {cuenta.MeliUserId})") +
                $". Lotes reales aplicados en las últimas 24 h: {lotes}. Navegador: {Recortar(usuario.GetUserAgent() ?? "—", 160)}."));
            context.MercadoLibreSyncLogs.Add(new MercadoLibreSyncLog
            {
                AccountId = cuenta?.Id,
                Operacion = OperacionCambioModo,
                Exito = true,
                Detalle = Recortar($"Real → Simulación por {quien}. Motivo: {texto}.", 2000)
            });
            await context.SaveChangesAsync(ct);
            await transaccion.CommitAsync(ct);

            logger.LogWarning("Mercado Libre volvió a modo simulación por {Usuario}", quien);
            await NotificarAsync("Mercado Libre volvió a modo simulación",
                $"{quien} volvió a simulación. Motivo: {texto}", PrioridadNotificacion.Alta, ct);
            return ResultadoCambioModo.Aplicado(
                "Mercado Libre volvió a modo simulación. Lo ya enviado a Mercado Libre no se deshace; lo que empiece desde ahora se simula.");
        }

        public async Task<IReadOnlyList<MercadoLibreModoEventoViewModel>> ListarHistorialAsync(int cantidad = 10, CancellationToken ct = default) =>
            await context.SeguridadEventosAuditoria.AsNoTracking()
                .Where(e => e.Modulo == Modulo && (e.Accion == AccionActivar || e.Accion == AccionVolver))
                .OrderByDescending(e => e.FechaEvento).ThenByDescending(e => e.Id).Take(Math.Clamp(cantidad, 1, 50))
                .Select(e => new MercadoLibreModoEventoViewModel(e.FechaEvento, e.UsuarioNombre, e.Accion, e.Detalle))
                .ToListAsync(ct);

        private bool PuedeRevertir() =>
            usuario.HasPermission(Modulo, AccionPermiso) || usuario.HasPermission(Modulo, AccionPermisoAlternativaReversion);

        private static string? ValidarMotivo(string motivo) =>
            motivo.Length < 5 ? "Indicá el motivo del cambio (al menos 5 caracteres)."
            : motivo.Length > 300 ? "El motivo no puede superar los 300 caracteres."
            : null;

        private static List<string> DeclaracionesFaltantes(ActivarModoRealViewModel s)
        {
            var faltan = new List<string>();
            if (!s.DeclaraRespaldo) faltan.Add("O1");
            if (!s.DeclaraAutorizacion) faltan.Add("O2");
            if (!s.DeclaraLectura) faltan.Add("O3");
            if (!s.DeclaraWebhook) faltan.Add("O4");
            return faltan;
        }

        /// <summary>
        /// Contraseña del usuario actual con el bloqueo de Identity, como el ingreso: un error cuenta para el bloqueo y un acierto lo reinicia.
        /// Null si se verificó. Nunca registra la contraseña. Bloqueado: el aviso de bloqueo solo con la contraseña correcta (R-D4).
        /// </summary>
        private async Task<(string Detalle, string Mensaje)?> ReautenticarAsync(string? contrasena, CancellationToken ct)
        {
            if (string.IsNullOrEmpty(contrasena))
                return ("sin contraseña", "Ingresá tu contraseña para confirmar. No se activó nada.");

            var id = usuario.GetUserId();
            var usuarioIdentity = string.IsNullOrEmpty(id) ? null : await userManager.FindByIdAsync(id);
            if (usuarioIdentity is null)
                return ("usuario actual no encontrado", MensajeReautenticacion);

            if (await userManager.IsLockedOutAsync(usuarioIdentity))
            {
                // CheckPasswordAsync no cuenta intentos ni levanta el bloqueo. DEF-011: el tipo de bloqueo se informa como es (antes, siempre
                // «por intentos fallidos», también el de un administrador).
                var correcta = await userManager.CheckPasswordAsync(usuarioIdentity, contrasena);
                var administrativo = BloqueoUsuario.Clasificar(await userManager.GetLockoutEndDateAsync(usuarioIdentity), DateTimeOffset.UtcNow,
                    userManager.Options.Lockout.DefaultLockoutTimeSpan) == TipoBloqueoUsuario.Administrativo;
                return administrativo
                    ? ("usuario bloqueado por un administrador", correcta ? MensajeBloqueadoAdministrativo : MensajeReautenticacion)
                    : ("usuario bloqueado por intentos fallidos", correcta ? MensajeBloqueado : MensajeReautenticacion);
            }

            if (await userManager.CheckPasswordAsync(usuarioIdentity, contrasena))
            {
                if (userManager.SupportsUserLockout)
                    await userManager.ResetAccessFailedCountAsync(usuarioIdentity);
                return null;
            }

            if (userManager.SupportsUserLockout)
            {
                await userManager.AccessFailedAsync(usuarioIdentity);
                if (await userManager.IsLockedOutAsync(usuarioIdentity))
                    return ("contraseña incorrecta; el usuario quedó bloqueado por intentos fallidos", MensajeReautenticacion);
            }
            return ("contraseña incorrecta (intento contado para el bloqueo)", MensajeReautenticacion);
        }

        /// <summary>Audita el rechazo aparte (nunca en el registro de operaciones de ML: el Panel lo mostraría como error de sync).</summary>
        private async Task<ResultadoCambioModo> RechazarAsync(string detalle, string mensaje, CancellationToken ct)
        {
            // Lo que haya quedado pendiente del intento (flag, evento, línea) no se guarda con el rechazo.
            context.ChangeTracker.Clear();
            await auditoria.RegistrarEventoAsync(Modulo, AccionRechazo, nameof(MercadoLibreConfiguracion),
                Recortar($"Rechazado: {detalle}. No se cambió el modo."));
            logger.LogWarning("Activación del modo real de Mercado Libre rechazada: {Motivo}", detalle);
            return ResultadoCambioModo.Falla(mensaje);
        }

        private async Task<(EntradaModoReal Entrada, MercadoLibreAccount? Cuenta)> ArmarEntradaAsync(
            MercadoLibreConfiguracion config, CancellationToken ct)
        {
            var ahora = DateTime.UtcNow;
            var cuenta = await CuentaEfectivaAsync(config.AccountId, ct);
            var marcador = MercadoLibreOrderService.RawOperativaLocalMarker;
            var operativas = context.MercadoLibreOrders.AsNoTracking()
                .Where(o => o.RawJson != null && o.RawJson.Contains(marcador));

            var desdeNotificaciones = ahora - ReglaModoRealMercadoLibre.VentanaNotificaciones;
            var notificaciones = cuenta is null ? 0 : await context.MercadoLibreWebhookEvents.AsNoTracking()
                .CountAsync(e => e.MeliUserId == cuenta.MeliUserId && e.RecibidoUtc >= desdeNotificaciones, ct);

            var entrada = new EntradaModoReal(
                AhoraUtc: ahora,
                ModoSimulacion: config.ModoSimulacion,
                CredencialesConfiguradas: opciones.Value.EstaConfigurado,
                CuentaActiva: cuenta is not null,
                CuentaConTokens: cuenta is not null && !string.IsNullOrEmpty(cuenta.AccessTokenEncrypted) && !string.IsNullOrEmpty(cuenta.RefreshTokenEncrypted),
                UltimaPruebaConexionUtc: cuenta?.UltimaPruebaConexionUtc,
                UltimaPruebaConexionOk: cuenta?.UltimaPruebaConexionOk,
                SyncAutomaticaStock: config.SyncAutomaticaStock,
                SyncAutomaticaPrecio: config.SyncAutomaticaPrecio,
                OrdenesOperativasConVentaSinLiquidar: await ContarOrdenesSimuladasSinResolverAsync(context, ct),
                OrdenesOperativasSinVenta: await operativas.CountAsync(o =>
                    o.VentaId == null
                    && o.EstadoInterno != MercadoLibreOrderEstadoInterno.Liquidada
                    && o.EstadoInterno != MercadoLibreOrderEstadoInterno.Ignorada, ct),
                PermitirPublicacionDesdeErp: config.PermitirPublicacionDesdeErp,
                LotesSimulados: await context.MercadoLibrePriceBatches.AsNoTracking()
                    .CountAsync(b => b.Estado == MercadoLibrePriceBatchEstado.Simulado, ct),
                WebhookHabilitado: MercadoLibreWebhookSwitch.Habilitado(configuration),
                NotificacionesUltimos7Dias: notificaciones,
                CuentasActivas: await context.MercadoLibreAccounts.AsNoTracking().CountAsync(a => a.Activa, ct));
            return (entrada, cuenta);
        }

        /// <summary>La cuenta de la configuración si está activa; sin cuenta configurada, la primera activa (como el Panel).</summary>
        private Task<MercadoLibreAccount?> CuentaEfectivaAsync(int? accountId, CancellationToken ct) =>
            context.MercadoLibreAccounts.AsNoTracking()
                .Where(a => a.Activa && (accountId == null || a.Id == accountId))
                .OrderBy(a => a.Id)
                .FirstOrDefaultAsync(ct);

        private Task<int> LotesRealesDesdeAsync(DateTime desdeUtc, CancellationToken ct) =>
            context.MercadoLibrePriceBatches.AsNoTracking().CountAsync(b =>
                (b.Estado == MercadoLibrePriceBatchEstado.Aplicado || b.Estado == MercadoLibrePriceBatchEstado.AplicadoParcial)
                && !b.AplicadoEnSimulacion && b.FechaAplicacion >= desdeUtc, ct);

        private async Task NotificarAsync(string titulo, string mensaje, PrioridadNotificacion prioridad, CancellationToken ct)
        {
            try
            {
                await notificaciones.CrearNotificacionParaRolAsync(Roles.SuperAdmin, TipoNotificacion.SistemaMantenimiento,
                    titulo, Recortar(mensaje, 500), "/MercadoLibre/Configuracion#modo-operacion", prioridad);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // El cambio ya quedó guardado y auditado: un aviso que falla no lo deshace.
                logger.LogError(ex, "No se pudo avisar a los SuperAdmin del cambio de modo de Mercado Libre");
            }
        }

        private static string Recortar(string texto, int maximo = MaxDetalle) =>
            texto.Length <= maximo ? texto : texto[..(maximo - 1)] + "…";
    }
}
