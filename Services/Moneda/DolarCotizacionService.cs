using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Constants;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;

namespace TheBuryProject.Services.Moneda
{
    /// <summary>
    /// Candados del proceso (registrar como singleton): impide dos consultas simultáneas a los proveedores y serializa
    /// las cargas manuales. Son independientes para que una consulta lenta no frene una carga manual.
    /// </summary>
    public sealed class DolarActualizacionCandado
    {
        private readonly SemaphoreSlim _consulta = new(1, 1);
        private readonly SemaphoreSlim _cargaManual = new(1, 1);

        public bool IntentarTomar() => _consulta.Wait(0);

        public void Liberar() => _consulta.Release();

        public Task EsperarCargaManualAsync(CancellationToken cancellationToken) => _cargaManual.WaitAsync(cancellationToken);

        public void LiberarCargaManual() => _cargaManual.Release();
    }

    /// <summary>
    /// Cotizaciones del dólar: consulta, historial, carga manual y configuración. No modifica ningún precio, costo,
    /// venta, deuda ni movimiento del ERP.
    /// </summary>
    public sealed class DolarCotizacionService : IDolarCotizacionService
    {
        public const int TamanoPaginaHistorial = 15;
        public const int FrecuenciaMinimaMinutos = 60;
        public const int FrecuenciaMaximaMinutos = 1440;

        /// <summary>Espera mínima entre consultas pedidas por un usuario.</summary>
        public static readonly TimeSpan EsperaEntreConsultas = TimeSpan.FromSeconds(60);

        /// <summary>Tras una falla de conexión, la tarea programada reintenta antes que la frecuencia normal.</summary>
        public static readonly TimeSpan ReintentoTrasError = TimeSpan.FromMinutes(30);

        public static readonly TimeSpan PlazoConfirmacionRechazo = TimeSpan.FromHours(24);

        private const string ModuloAuditoria = "Moneda";
        private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-AR");

        private readonly AppDbContext _context;
        private readonly IReadOnlyDictionary<FuenteCotizacionDolar, IProveedorDolar> _proveedores;
        private readonly IRelojComercial _reloj;
        private readonly ISeguridadAuditoriaService _auditoria;
        private readonly INotificacionService _notificaciones;
        private readonly DolarActualizacionCandado _candado;
        private readonly ILogger<DolarCotizacionService> _logger;
        private readonly IMemoryCache? _cache;

        public DolarCotizacionService(
            AppDbContext context,
            IEnumerable<IProveedorDolar> proveedores,
            IRelojComercial reloj,
            ISeguridadAuditoriaService auditoria,
            INotificacionService notificaciones,
            DolarActualizacionCandado candado,
            ILogger<DolarCotizacionService> logger,
            IMemoryCache? cache = null)
        {
            _cache = cache;
            _context = context;
            _proveedores = proveedores.ToDictionary(p => p.Fuente);
            _reloj = reloj;
            _auditoria = auditoria;
            _notificaciones = notificaciones;
            _candado = candado;
            _logger = logger;
        }

        public async Task<EstadoDolar> ObtenerEstadoAsync(CancellationToken cancellationToken = default)
        {
            var configuracion = await ObtenerConfiguracionAsync(tracking: false, cancellationToken);
            var ahora = _reloj.AhoraUtc;

            var oficial = await UltimaAutomaticaAsync(TipoDolar.Oficial, configuracion.FuenteAutomatica, cancellationToken);
            var blue = await UltimaAutomaticaAsync(TipoDolar.Blue, configuracion.FuenteAutomatica, cancellationToken);
            var manual = await UltimaManualAsync(cancellationToken);
            var intento = await UltimoIntentoAsync(cancellationToken);

            return new EstadoDolar
            {
                Configuracion = configuracion,
                Oficial = oficial,
                Blue = blue,
                Efectiva = DolarReglas.ResolverEfectiva(manual, oficial, ahora, configuracion.HorasVigenciaDato),
                EstadoBlue = blue == null
                    ? EstadoCotizacionDolar.SinCotizacion
                    : DolarReglas.EstadoPorAntiguedad(blue.FechaDatoUtc, ahora, configuracion.HorasVigenciaDato),
                UltimoIntento = intento,
                RechazoConfirmable = EsConfirmable(intento, ahora) ? intento : null
            };
        }

        public async Task<PaginaHistorialDolar> ObtenerHistorialAsync(
            TipoDolar? tipo, int pagina, CancellationToken cancellationToken = default)
        {
            var consulta = _context.CotizacionesDolar.AsNoTracking();
            if (tipo.HasValue)
                consulta = consulta.Where(c => c.Tipo == tipo.Value);

            var total = await consulta.CountAsync(cancellationToken);
            var totalPaginas = Math.Max(1, (int)Math.Ceiling(total / (double)TamanoPaginaHistorial));
            pagina = Math.Clamp(pagina, 1, totalPaginas);

            var filas = await consulta
                .OrderByDescending(c => c.RegistradaUtc)
                .ThenByDescending(c => c.Id)
                .Skip((pagina - 1) * TamanoPaginaHistorial)
                .Take(TamanoPaginaHistorial)
                .ToListAsync(cancellationToken);

            return new PaginaHistorialDolar(filas, total, pagina, TamanoPaginaHistorial);
        }

        public async Task<IReadOnlyList<DolarActualizacionIntento>> ObtenerIntentosAsync(
            int cantidad, CancellationToken cancellationToken = default) =>
            await _context.IntentosActualizacionDolar
                .AsNoTracking()
                .OrderByDescending(i => i.Id)
                .Take(cantidad)
                .ToListAsync(cancellationToken);

        public async Task<ResultadoOperacionDolar?> ActualizarSiCorrespondeAsync(CancellationToken cancellationToken = default)
        {
            var configuracion = await ObtenerConfiguracionAsync(tracking: false, cancellationToken);
            if (!configuracion.ActualizacionAutomatica)
                return null;

            var ultimo = await UltimoIntentoAsync(cancellationToken);
            if (ultimo != null)
            {
                var espera = TimeSpan.FromMinutes(configuracion.FrecuenciaMinutos);
                if (ultimo.Resultado == ResultadoActualizacionDolar.Error && ReintentoTrasError < espera)
                    espera = ReintentoTrasError;

                // Un intento de otra fuente no cuenta: al cambiar de proveedor se consulta enseguida.
                if (ultimo.Fuente == configuracion.FuenteAutomatica && _reloj.AhoraUtc - ultimo.FechaUtc < espera)
                    return null;
            }

            return await ActualizarAsync(DisparadorActualizacionDolar.Programada, "Sistema", cancellationToken);
        }

        public async Task<ResultadoOperacionDolar> ActualizarAsync(
            DisparadorActualizacionDolar disparador, string usuario, CancellationToken cancellationToken = default)
        {
            if (!_candado.IntentarTomar())
                return ResultadoOperacionDolar.Falla("Ya hay una actualización en curso. Esperá a que termine.");

            try
            {
                var configuracion = await ObtenerConfiguracionAsync(tracking: false, cancellationToken);
                var fuente = configuracion.FuenteAutomatica;
                var anterior = await UltimoIntentoAsync(cancellationToken);

                if (disparador == DisparadorActualizacionDolar.Usuario
                    && anterior != null
                    && anterior.Fuente == fuente
                    && _reloj.AhoraUtc - anterior.FechaUtc < EsperaEntreConsultas)
                    return ResultadoOperacionDolar.Falla("La fuente se consultó hace menos de un minuto. Esperá antes de volver a consultar.");

                var intento = new DolarActualizacionIntento
                {
                    FechaUtc = _reloj.AhoraUtc,
                    Fuente = fuente,
                    Disparador = disparador,
                    Usuario = Recortar(usuario, 256)
                };

                await EjecutarConsultaAsync(configuracion, intento, cancellationToken);

                try
                {
                    await GuardarIntentoBajoBloqueoAsync(intento, cancellationToken);
                }
                catch (MonedaOcupadaException)
                {
                    return ResultadoOperacionDolar.Falla("Hay un otorgamiento o cobro en dólares en curso. La actualización se reintenta en breve.");
                }

                var fallo = intento.Resultado is ResultadoActualizacionDolar.Error or ResultadoActualizacionDolar.Rechazada;
                if (fallo)
                {
                    _logger.LogWarning("Actualización del dólar desde {Fuente} con resultado {Resultado}: {Mensaje}",
                        fuente, intento.Resultado, intento.Mensaje);

                    // Solo se notifica el cambio de estado, para no repetir el aviso en cada reintento. Un rechazo ya
                    // confirmado es un problema resuelto: el siguiente vuelve a avisarse.
                    if (anterior == null || anterior.Resultado != intento.Resultado || anterior.ConfirmadoUtc != null)
                        await NotificarProblemaAsync(intento.Mensaje);
                }
                else
                {
                    _logger.LogInformation("Actualización del dólar desde {Fuente}: {Mensaje}", fuente, intento.Mensaje);
                }

                return new ResultadoOperacionDolar(!fallo, intento.Mensaje);
            }
            finally
            {
                _candado.Liberar();
            }
        }

        private async Task EjecutarConsultaAsync(
            ConfiguracionMoneda configuracion, DolarActualizacionIntento intento, CancellationToken cancellationToken)
        {
            if (!_proveedores.TryGetValue(intento.Fuente, out var proveedor))
            {
                Cerrar(intento, ResultadoActualizacionDolar.Error, "La fuente configurada no está disponible.");
                return;
            }

            IReadOnlyList<LecturaDolar> lecturas;
            try
            {
                lecturas = await proveedor.ObtenerAsync(cancellationToken);
            }
            catch (ProveedorDolarException ex)
            {
                _logger.LogWarning(ex, "Falla al consultar {Fuente}", intento.Fuente);
                Cerrar(intento, ResultadoActualizacionDolar.Error, $"{ex.Message} Se conserva la última cotización válida.");
                return;
            }

            var avisos = new List<string>();
            await RegistrarBlueAsync(lecturas, intento.Fuente, avisos, cancellationToken);

            var oficial = lecturas.FirstOrDefault(l => l.Tipo == TipoDolar.Oficial);
            if (oficial == null)
            {
                Cerrar(intento, ResultadoActualizacionDolar.Error,
                    Componer("La respuesta no incluye el dólar oficial completo. Se conserva la última cotización válida.", avisos));
                return;
            }

            var invalida = DolarReglas.ValidarLectura(oficial, _reloj.AhoraUtc);
            if (invalida != null)
            {
                Cerrar(intento, ResultadoActualizacionDolar.Error,
                    Componer($"Cotización oficial inválida: {invalida}. Se conserva la última cotización válida.", avisos));
                return;
            }

            var previa = await UltimaAutomaticaAsync(TipoDolar.Oficial, intento.Fuente, cancellationToken);
            if (previa != null && oficial.FechaDatoUtc < previa.FechaDatoUtc)
            {
                Cerrar(intento, ResultadoActualizacionDolar.Error,
                    Componer("El proveedor devolvió un dato oficial más viejo que el ya registrado; se descartó.", avisos));
                return;
            }

            if (previa != null)
            {
                var variacion = DolarReglas.VariacionPorcentaje(previa.Compra, oficial.Compra);
                if (variacion > configuracion.VariacionMaximaPorcentaje)
                {
                    intento.CompraRecibida = oficial.Compra;
                    intento.VentaRecibida = oficial.Venta;
                    intento.FechaDatoRecibidaUtc = oficial.FechaDatoUtc;
                    intento.VariacionPorcentaje = variacion;
                    Cerrar(intento, ResultadoActualizacionDolar.Rechazada, Componer(
                        $"El oficial comprador recibido ({Pesos(oficial.Compra)}) varía {variacion.ToString("0.##", Cultura)} % " +
                        $"respecto de {Pesos(previa.Compra)} y supera el límite de " +
                        $"{configuracion.VariacionMaximaPorcentaje.ToString("0.##", Cultura)} %. No se aplicó: requiere confirmación.",
                        avisos));
                    return;
                }
            }

            var nueva = await AplicarLecturaAsync(oficial, intento.Fuente, null, cancellationToken);
            Cerrar(intento,
                nueva ? ResultadoActualizacionDolar.Exitosa : ResultadoActualizacionDolar.SinCambios,
                Componer(nueva
                    ? $"Dólar oficial actualizado: compra {Pesos(oficial.Compra)}, venta {Pesos(oficial.Venta)}."
                    : "La fuente no publicó cambios en el dólar oficial.", avisos));
        }

        /// <summary>El blue es informativo: si falla, se avisa pero no cambia el resultado de la actualización.</summary>
        private async Task RegistrarBlueAsync(
            IReadOnlyList<LecturaDolar> lecturas, FuenteCotizacionDolar fuente, List<string> avisos,
            CancellationToken cancellationToken)
        {
            var blue = lecturas.FirstOrDefault(l => l.Tipo == TipoDolar.Blue);
            var invalida = blue == null ? "no vino en la respuesta" : DolarReglas.ValidarLectura(blue, _reloj.AhoraUtc);
            if (invalida != null)
            {
                avisos.Add($"Blue sin actualizar: {invalida}.");
                return;
            }

            var previa = await UltimaAutomaticaAsync(TipoDolar.Blue, fuente, cancellationToken);
            if (previa == null || blue!.FechaDatoUtc >= previa.FechaDatoUtc)
                await AplicarLecturaAsync(blue!, fuente, null, cancellationToken);
        }

        /// <summary>Agrega la lectura al historial o confirma la fila idéntica. Devuelve true si es un dato nuevo.</summary>
        private async Task<bool> AplicarLecturaAsync(
            LecturaDolar lectura, FuenteCotizacionDolar fuente, string? motivo, CancellationToken cancellationToken)
        {
            var ahora = _reloj.AhoraUtc;
            var compra = decimal.Round(lectura.Compra, 4, MidpointRounding.AwayFromZero);
            var venta = decimal.Round(lectura.Venta, 4, MidpointRounding.AwayFromZero);

            // La comparación de importes se hace en memoria: SQLite (tests) no compara decimales de forma exacta en SQL.
            var mismaFecha = await _context.CotizacionesDolar
                .Where(c => c.Origen == OrigenCotizacionDolar.Automatica
                            && c.Tipo == lectura.Tipo
                            && c.Fuente == fuente
                            && c.FechaDatoUtc == lectura.FechaDatoUtc)
                .ToListAsync(cancellationToken);

            var existente = mismaFecha.FirstOrDefault(c => c.Compra == compra && c.Venta == venta);
            if (existente != null)
            {
                existente.UltimaVerificacionUtc = ahora;
                return false;
            }

            _context.CotizacionesDolar.Add(new DolarCotizacion
            {
                Tipo = lectura.Tipo,
                Fuente = fuente,
                Origen = OrigenCotizacionDolar.Automatica,
                Compra = compra,
                Venta = venta,
                FechaDatoUtc = lectura.FechaDatoUtc,
                RegistradaUtc = ahora,
                UltimaVerificacionUtc = ahora,
                Motivo = motivo
            });
            return true;
        }

        public Task<ResultadoOperacionDolar> CargarManualAsync(
            CargaManualDolar carga, string usuario, CancellationToken cancellationToken = default) =>
            ConCandadoManualAsync(() => RegistrarCargaManualAsync(carga, usuario, cancellationToken), cancellationToken);

        private async Task<ResultadoOperacionDolar> RegistrarCargaManualAsync(
            CargaManualDolar carga, string usuario, CancellationToken cancellationToken)
        {
            var ahora = _reloj.AhoraUtc;
            var compra = decimal.Round(carga.Compra, 4, MidpointRounding.AwayFromZero);
            var venta = carga.Venta is { } v ? decimal.Round(v, 4, MidpointRounding.AwayFromZero) : (decimal?)null;
            var motivo = (carga.Motivo ?? string.Empty).Trim();

            if (compra < DolarReglas.ValorMinimo || compra > DolarReglas.ValorMaximo)
                return ResultadoOperacionDolar.Falla("El valor comprador está fuera de rango.");
            if (venta is { } valorVenta && (valorVenta < compra || valorVenta > DolarReglas.ValorMaximo))
                return ResultadoOperacionDolar.Falla("El valor vendedor no puede ser menor que el comprador.");
            if (motivo.Length is < 5 or > 500)
                return ResultadoOperacionDolar.Falla("Indicá el motivo de la carga manual (entre 5 y 500 caracteres).");
            if (carga.HastaUtc is { } hasta && hasta <= ahora)
                return ResultadoOperacionDolar.Falla("La vigencia de la carga manual debe terminar en el futuro.");

            // La validación y el reemplazo son una sola operación, también entre instancias: el bloqueo se toma antes de
            // leer la cotización efectiva y dura hasta el commit.
            await using var transaccion = await _context.Database.BeginTransactionAsync(cancellationToken);
            await MonedaBloqueo.TomarAsync(_context, MonedaBloqueo.CargaManual, cancellationToken: cancellationToken);

            var estado = await ObtenerEstadoAsync(cancellationToken);
            if (estado.Efectiva.Cotizacion is { } actual && !carga.ConfirmaVariacion)
            {
                var variacion = DolarReglas.VariacionPorcentaje(actual.Compra, compra);
                if (variacion > estado.Configuracion.VariacionMaximaPorcentaje)
                    return ResultadoOperacionDolar.FallaPorVariacion(
                        $"El valor cargado varía {variacion.ToString("0.##", Cultura)} % respecto de {Pesos(actual.Compra)}. " +
                        "Revisalo y, si es correcto, marcá la confirmación de variación.");
            }

            var anteriores = await _context.CotizacionesDolar
                .Where(c => c.Origen == OrigenCotizacionDolar.Manual && c.ManualFinalizadaUtc == null)
                .ToListAsync(cancellationToken);
            foreach (var anterior in anteriores)
            {
                anterior.ManualFinalizadaUtc = ahora;
                anterior.ManualFinalizadaPor = Recortar(usuario, 100);
            }

            // Se cierran antes de insertar la nueva: la base admite una sola carga abierta.
            await _context.SaveChangesAsync(cancellationToken);

            _context.CotizacionesDolar.Add(new DolarCotizacion
            {
                Tipo = TipoDolar.Oficial,
                Fuente = FuenteCotizacionDolar.Manual,
                Origen = OrigenCotizacionDolar.Manual,
                Compra = compra,
                Venta = venta,
                FechaDatoUtc = ahora,
                RegistradaUtc = ahora,
                UltimaVerificacionUtc = ahora,
                ManualHastaUtc = carga.HastaUtc,
                Motivo = motivo
            });

            var vigencia = carga.HastaUtc is { } fin
                ? $"hasta {_reloj.UtcAComercial(fin).ToString("dd/MM/yyyy HH:mm", Cultura)}"
                : "hasta que un usuario la quite";
            var previo = estado.Efectiva.Cotizacion is { } p ? Pesos(p.Compra) : "sin cotización";
            _auditoria.AgregarEvento(ModuloAuditoria, "CargaManualDolar", "Dólar oficial comprador",
                Recortar($"Anterior: {previo}. Nuevo: {Pesos(compra)}, {vigencia}. Motivo: {motivo}", 1000));

            await _context.SaveChangesAsync(cancellationToken);
            await transaccion.CommitAsync(cancellationToken);
            InvalidarEncabezado();
            return ResultadoOperacionDolar.Ok($"Cotización manual registrada ({Pesos(compra)}), vigente {vigencia}.");
        }

        /// <summary>
        /// Serializa las operaciones sobre la carga manual dentro del proceso. Entre instancias lo hace
        /// <see cref="MonedaBloqueo.CargaManual"/>; el índice único y el rowversion quedan como última defensa.
        /// </summary>
        private async Task<ResultadoOperacionDolar> ConCandadoManualAsync(
            Func<Task<ResultadoOperacionDolar>> operacion, CancellationToken cancellationToken)
        {
            await _candado.EsperarCargaManualAsync(cancellationToken);
            try
            {
                return await operacion();
            }
            catch (MonedaOcupadaException ex)
            {
                return ResultadoOperacionDolar.Falla(ex.Message);
            }
            catch (DbUpdateException ex)
            {
                _logger.LogWarning(ex, "Conflicto al modificar la cotización manual");
                return ResultadoOperacionDolar.Falla("Otro usuario modificó la cotización manual. Recargá la página y volvé a intentar.");
            }
            finally
            {
                _candado.LiberarCargaManual();
            }
        }

        public Task<ResultadoOperacionDolar> FinalizarManualAsync(
            int cotizacionId, string usuario, CancellationToken cancellationToken = default) =>
            ConCandadoManualAsync(() => QuitarCargaManualAsync(cotizacionId, usuario, cancellationToken), cancellationToken);

        private async Task<ResultadoOperacionDolar> QuitarCargaManualAsync(
            int cotizacionId, string usuario, CancellationToken cancellationToken)
        {
            var ahora = _reloj.AhoraUtc;
            await using var transaccion = await _context.Database.BeginTransactionAsync(cancellationToken);
            await MonedaBloqueo.TomarAsync(_context, MonedaBloqueo.CargaManual, cancellationToken: cancellationToken);

            var cotizacion = await _context.CotizacionesDolar
                .FirstOrDefaultAsync(c => c.Id == cotizacionId, cancellationToken);

            if (cotizacion == null || !DolarReglas.TienePrioridadManual(cotizacion, ahora))
                return ResultadoOperacionDolar.Falla("Esa cotización manual ya no está vigente. Recargá la página.");

            cotizacion.ManualFinalizadaUtc = ahora;
            cotizacion.ManualFinalizadaPor = Recortar(usuario, 100);
            _auditoria.AgregarEvento(ModuloAuditoria, "QuitarCargaManualDolar", "Dólar oficial comprador",
                $"Se quitó la prioridad de la carga manual {cotizacion.Id} ({Pesos(cotizacion.Compra)}).");

            await _context.SaveChangesAsync(cancellationToken);
            await transaccion.CommitAsync(cancellationToken);
            InvalidarEncabezado();
            return ResultadoOperacionDolar.Ok("Se quitó la cotización manual. Vuelve a regir la última automática.");
        }

        /// <summary>
        /// Fase 4.3: publicar una cotización nueva (automática) toma el mismo bloqueo que las cargas manuales, el otorgamiento y la cobranza en dólares, que lo
        /// retienen hasta su commit: ninguna cotización se publica entre que se validó la que aceptó el cliente (o la de cobro) y el guardado de la operación.
        /// </summary>
        private async Task GuardarIntentoBajoBloqueoAsync(DolarActualizacionIntento intento, CancellationToken cancellationToken)
        {
            await using var transaccion = await _context.Database.BeginTransactionAsync(cancellationToken);
            await MonedaBloqueo.TomarAsync(_context, MonedaBloqueo.CargaManual, cancellationToken: cancellationToken);
            _context.IntentosActualizacionDolar.Add(intento);
            await _context.SaveChangesAsync(cancellationToken);
            await transaccion.CommitAsync(cancellationToken);
            InvalidarEncabezado();
        }

        /// <summary>
        /// Tanda de permisos de dólares (L3): el encabezado lee las cotizaciones de un caché de <see cref="CotizacionesEncabezado.Duracion"/>; cada
        /// escritura de este servicio lo descarta para que el próximo pedido lea la base. Nunca se consulta al proveedor para pintar una pantalla.
        /// </summary>
        private void InvalidarEncabezado() => _cache?.Remove(CotizacionesEncabezado.ClaveCache);

        public async Task<ResultadoOperacionDolar> ConfirmarRechazadaAsync(
            int intentoId, string usuario, CancellationToken cancellationToken = default)
        {
            if (!_candado.IntentarTomar())
                return ResultadoOperacionDolar.Falla("Hay una actualización en curso. Esperá a que termine.");

            try
            {
                // Fase 4.3: mismo bloqueo que el resto de las publicaciones de cotización (ver GuardarIntentoBajoBloqueoAsync).
                await using var transaccion = await _context.Database.BeginTransactionAsync(cancellationToken);
                try
                {
                    await MonedaBloqueo.TomarAsync(_context, MonedaBloqueo.CargaManual, cancellationToken: cancellationToken);
                }
                catch (MonedaOcupadaException)
                {
                    return ResultadoOperacionDolar.Falla("Hay un otorgamiento o cobro en dólares en curso. Reintentá en unos segundos.");
                }

                var ultimoId = (await UltimoIntentoAsync(cancellationToken))?.Id;
                var intento = await _context.IntentosActualizacionDolar
                    .FirstOrDefaultAsync(i => i.Id == intentoId, cancellationToken);

                if (intento == null || intento.Id != ultimoId || !EsConfirmable(intento, _reloj.AhoraUtc))
                    return ResultadoOperacionDolar.Falla("Ese rechazo ya no se puede confirmar. Actualizá la cotización y revisá el nuevo valor.");

                var lectura = new LecturaDolar(
                    TipoDolar.Oficial, intento.CompraRecibida!.Value, intento.VentaRecibida!.Value,
                    DateTime.SpecifyKind(intento.FechaDatoRecibidaUtc!.Value, DateTimeKind.Utc));

                await AplicarLecturaAsync(lectura, intento.Fuente,
                    Recortar($"Variación de {intento.VariacionPorcentaje?.ToString("0.##", Cultura)} % confirmada por {usuario}.", 500),
                    cancellationToken);

                intento.ConfirmadoUtc = _reloj.AhoraUtc;
                intento.ConfirmadoPor = Recortar(usuario, 256);
                _auditoria.AgregarEvento(ModuloAuditoria, "ConfirmarVariacionDolar", "Dólar oficial comprador",
                    $"Se aceptó {Pesos(lectura.Compra)} de {intento.Fuente} (variación {intento.VariacionPorcentaje?.ToString("0.##", Cultura)} %).");

                await _context.SaveChangesAsync(cancellationToken);
                await transaccion.CommitAsync(cancellationToken);
                InvalidarEncabezado();
                return ResultadoOperacionDolar.Ok($"Se aceptó el dólar oficial comprador {Pesos(lectura.Compra)}.");
            }
            finally
            {
                _candado.Liberar();
            }
        }

        public async Task<ResultadoOperacionDolar> GuardarConfiguracionAsync(
            ConfiguracionMonedaCambios cambios, CancellationToken cancellationToken = default)
        {
            if (cambios.FuenteAutomatica is not (FuenteCotizacionDolar.DolarApi or FuenteCotizacionDolar.Bluelytics))
                return ResultadoOperacionDolar.Falla("Elegí una fuente automática válida.");
            if (cambios.FrecuenciaMinutos is < FrecuenciaMinimaMinutos or > FrecuenciaMaximaMinutos)
                return ResultadoOperacionDolar.Falla($"La frecuencia debe estar entre {FrecuenciaMinimaMinutos} y {FrecuenciaMaximaMinutos} minutos.");
            if (cambios.HorasVigenciaDato is < 1 or > 720)
                return ResultadoOperacionDolar.Falla("La antigüedad máxima debe estar entre 1 y 720 horas.");
            if (cambios.VariacionMaximaPorcentaje is < 1m or > 100m)
                return ResultadoOperacionDolar.Falla("La variación máxima debe estar entre 1 % y 100 %.");

            var configuracion = await ObtenerConfiguracionAsync(tracking: true, cancellationToken);
            if (cambios.RowVersion is { Length: > 0 })
                _context.Entry(configuracion).Property(c => c.RowVersion).OriginalValue = cambios.RowVersion;

            var antes = Describir(configuracion);
            configuracion.ActualizacionAutomatica = cambios.ActualizacionAutomatica;
            configuracion.FuenteAutomatica = cambios.FuenteAutomatica;
            configuracion.FrecuenciaMinutos = cambios.FrecuenciaMinutos;
            configuracion.HorasVigenciaDato = cambios.HorasVigenciaDato;
            configuracion.VariacionMaximaPorcentaje = cambios.VariacionMaximaPorcentaje;

            _auditoria.AgregarEvento(ModuloAuditoria, "ConfigurarCotizaciones", "Configuración de cotizaciones",
                Recortar($"Antes: {antes}. Después: {Describir(configuracion)}.", 1000));

            try
            {
                await _context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                return ResultadoOperacionDolar.Falla("Otro usuario modificó la configuración. Recargá la página y volvé a intentar.");
            }
            InvalidarEncabezado();

            return ResultadoOperacionDolar.Ok("Configuración de cotizaciones guardada.");
        }

        private async Task<ConfiguracionMoneda> ObtenerConfiguracionAsync(bool tracking, CancellationToken cancellationToken)
        {
            IQueryable<ConfiguracionMoneda> consulta = _context.ConfiguracionesMoneda;
            if (!tracking)
                consulta = consulta.AsNoTracking();

            return await consulta.FirstOrDefaultAsync(c => c.Id == ConfiguracionMoneda.IdUnico, cancellationToken)
                ?? throw new InvalidOperationException("Falta la fila de configuración monetaria: revisá las migraciones.");
        }

        private Task<DolarCotizacion?> UltimaAutomaticaAsync(
            TipoDolar tipo, FuenteCotizacionDolar fuente, CancellationToken cancellationToken) =>
            _context.CotizacionesDolar
                .AsNoTracking()
                .Where(c => c.Origen == OrigenCotizacionDolar.Automatica && c.Tipo == tipo && c.Fuente == fuente)
                .OrderByDescending(c => c.FechaDatoUtc)
                .ThenByDescending(c => c.UltimaVerificacionUtc)
                .ThenByDescending(c => c.Id)
                .FirstOrDefaultAsync(cancellationToken);

        private Task<DolarCotizacion?> UltimaManualAsync(CancellationToken cancellationToken) =>
            _context.CotizacionesDolar
                .AsNoTracking()
                .Where(c => c.Origen == OrigenCotizacionDolar.Manual && c.Tipo == TipoDolar.Oficial)
                .OrderByDescending(c => c.RegistradaUtc)
                .ThenByDescending(c => c.Id)
                .FirstOrDefaultAsync(cancellationToken);

        private Task<DolarActualizacionIntento?> UltimoIntentoAsync(CancellationToken cancellationToken) =>
            _context.IntentosActualizacionDolar
                .AsNoTracking()
                .OrderByDescending(i => i.Id)
                .FirstOrDefaultAsync(cancellationToken);

        private static bool EsConfirmable(DolarActualizacionIntento? intento, DateTime ahoraUtc) =>
            intento is
            {
                Resultado: ResultadoActualizacionDolar.Rechazada,
                ConfirmadoUtc: null,
                CompraRecibida: not null,
                VentaRecibida: not null,
                FechaDatoRecibidaUtc: not null
            }
            && ahoraUtc - intento.FechaUtc <= PlazoConfirmacionRechazo;

        private async Task NotificarProblemaAsync(string mensaje)
        {
            try
            {
                foreach (var rol in new[] { Roles.SuperAdmin, Roles.Administrador })
                    await _notificaciones.CrearNotificacionParaRolAsync(
                        rol, TipoNotificacion.SistemaError, "Problema al actualizar el dólar",
                        Recortar(mensaje, 500), "/ConfiguracionMoneda", PrioridadNotificacion.Alta);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "No se pudo notificar el problema de actualización del dólar");
            }
        }

        private static void Cerrar(DolarActualizacionIntento intento, ResultadoActualizacionDolar resultado, string mensaje)
        {
            intento.Resultado = resultado;
            intento.Mensaje = Recortar(mensaje, 500);
        }

        private static string Componer(string mensaje, IReadOnlyList<string> avisos) =>
            avisos.Count == 0 ? mensaje : $"{mensaje} {string.Join(' ', avisos)}";

        private static string Describir(ConfiguracionMoneda c) =>
            $"automática {(c.ActualizacionAutomatica ? "sí" : "no")}, fuente {c.FuenteAutomatica}, cada {c.FrecuenciaMinutos} min, " +
            $"antigüedad máxima {c.HorasVigenciaDato} h, variación máxima {c.VariacionMaximaPorcentaje.ToString("0.##", Cultura)} %";

        private static string Pesos(decimal valor) => "$ " + valor.ToString("#,##0.00##", Cultura);

        private static string Recortar(string texto, int maximo) =>
            texto.Length <= maximo ? texto : texto[..maximo];
    }
}
