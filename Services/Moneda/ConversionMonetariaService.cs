using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.Base;
using TheBuryProject.Models.Constants;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Validation;

namespace TheBuryProject.Services.Moneda
{
    /// <summary>
    /// Activación, revaluación y reversión de la dolarización. Cada operación es una sola transacción con el bloqueo
    /// exclusivo de precios: o se aplica completa y verificada, o no se aplica nada.
    /// <para>
    /// Alcanza a los productos no eliminados, los precios de lista vigentes y los servicios de envío y armado. El
    /// historial de listas cerrado, las ventas, las deudas, la caja y los comprobantes no se tocan.
    /// </para>
    /// </summary>
    public sealed partial class ConversionMonetariaService : IConversionMonetariaService
    {
        public const string MotivoAutomatico = "Revaluación automática por cambio de cotización.";
        public const string TituloAvisoRevaluacion = "La cotización no se aplicó a los precios";

        private const string ModuloAuditoria = "Moneda";

        public const string MotivoSinPermiso =
            "Hace falta el permiso de Moneda para activar, revertir o revaluar la dolarización (moneda.activate o moneda.revalue).";
        private const int EjemplosEnMensaje = 3;
        private const int MuestraVentas = 20;
        private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-AR");

        private readonly AppDbContext _context;
        private readonly IDolarCotizacionService _dolar;
        private readonly IRelojComercial _reloj;
        private readonly ISeguridadAuditoriaService _auditoria;
        private readonly INotificacionService _notificaciones;
        private readonly ILogger<ConversionMonetariaService> _logger;

        public ConversionMonetariaService(
            AppDbContext context,
            IDolarCotizacionService dolar,
            IRelojComercial reloj,
            ISeguridadAuditoriaService auditoria,
            INotificacionService notificaciones,
            ILogger<ConversionMonetariaService> logger)
        {
            _context = context;
            _dolar = dolar;
            _reloj = reloj;
            _auditoria = auditoria;
            _notificaciones = notificaciones;
            _logger = logger;
        }

        public Task<VistaPreviaConversion> PrevisualizarAsync(
            TipoConversionMonetaria tipo, CancellationToken cancellationToken = default) =>
            ArmarVistaPreviaAsync(tipo, cancellationToken);

        public Task<ResultadoConversion> EjecutarAsync(
            PedidoConversion pedido, ActorConversion actor, CancellationToken cancellationToken = default)
        {
            var motivo = (pedido.Motivo ?? string.Empty).Trim();
            // La recuperación tiene su propio camino: restaura valores, no convierte con una cotización.
            if (!Enum.IsDefined(pedido.Tipo) || pedido.Tipo == TipoConversionMonetaria.Recuperacion)
                return Task.FromResult(ResultadoConversion.Falla("Operación inválida."));
            if (motivo.Length is < 5 or > 500)
                return Task.FromResult(ResultadoConversion.Falla("Indicá el motivo de la operación (entre 5 y 500 caracteres)."));
            // Activar, revertir y revaluar a mano exige el permiso de Moneda de la operación; la revaluación automática la habilita quien lo tiene.
            if (!actor.Automatica && !actor.TienePermiso
                || actor.Automatica && pedido.Tipo != TipoConversionMonetaria.Revaluacion)
                return Task.FromResult(ResultadoConversion.Falla(MotivoSinPermiso));

            return EnTransaccionExclusivaAsync(pedido.ClaveOperacion, async () =>
            {
                var vista = await ArmarVistaPreviaAsync(pedido.Tipo, cancellationToken);
                if (!vista.PuedeEjecutarse)
                    return ResultadoConversion.Falla(string.Join(" ", vista.Bloqueos));
                if (!actor.Automatica && !string.Equals(vista.Huella, pedido.Huella, StringComparison.Ordinal))
                    return ResultadoConversion.Falla(
                        "La cotización o los precios cambiaron desde la vista previa. No se aplicó nada: revisala de nuevo.");
                if (vista.RequiereAceptarDesactualizada && (actor.Automatica || !pedido.AceptaDesactualizada))
                    return ResultadoConversion.Falla(
                        "La cotización está desactualizada: tenés que aceptarlo expresamente. No se aplicó nada.");

                var conversion = await AplicarAsync(vista, pedido, motivo, actor, cancellationToken);
                return new ResultadoConversion(true, Mensaje(pedido.Tipo, conversion.CompraAplicada, vista), conversion.Id);
            }, cancellationToken);
        }

        /// <summary>
        /// Una operación completa y exclusiva sobre los precios: se confirma solo si terminó bien. Un mismo pedido no se
        /// repite.
        /// </summary>
        private async Task<ResultadoConversion> EnTransaccionExclusivaAsync(
            Guid claveOperacion, Func<Task<ResultadoConversion>> operacion, CancellationToken cancellationToken)
        {
            if (claveOperacion == Guid.Empty)
                return ResultadoConversion.Falla("Falta la identificación de la operación. Volvé a abrir la vista previa.");

            // Nada leído antes puede reutilizarse: todo se vuelve a leer bajo el bloqueo.
            _context.ChangeTracker.Clear();
            try
            {
                await using var transaccion = await _context.Database.BeginTransactionAsync(cancellationToken);
                await MonedaBloqueo.TomarAsync(_context, MonedaBloqueo.Precios, cancellationToken: cancellationToken);

                if (await _context.ConversionesMonetarias.AnyAsync(c => c.ClaveOperacion == claveOperacion, cancellationToken))
                    return ResultadoConversion.Falla("Esa operación ya se aplicó. No se repitió.");

                var resultado = await operacion();
                if (!resultado.Exitoso)
                    return resultado;

                // El estado en que quedó todo permite saber después si algo cambió (recuperación exacta).
                await SellarAsync(resultado.ConversionId!.Value, cancellationToken);
                await transaccion.CommitAsync(cancellationToken);

                _logger.LogInformation("Conversión monetaria {Id} aplicada: {Mensaje}", resultado.ConversionId, resultado.Mensaje);
                return resultado;
            }
            catch (MonedaOcupadaException ex)
            {
                return ResultadoConversion.Falla(ex.Message);
            }
            catch (DbUpdateConcurrencyException ex)
            {
                _logger.LogWarning(ex, "Conversión monetaria cancelada por una modificación simultánea");
                return ResultadoConversion.Falla(
                    "Un registro cambió mientras se convertía (por ejemplo, una venta movió stock). No se aplicó nada: " +
                    "volvé a generar la vista previa.");
            }
            catch (IntegridadConversionException ex)
            {
                _logger.LogError(ex, "Conversión monetaria cancelada por la verificación de integridad");
                return ResultadoConversion.Falla(ex.Message);
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(ex, "Conversión monetaria cancelada por un error al guardar");
                return ResultadoConversion.Falla("No se pudo guardar la conversión. No se aplicó nada.");
            }
            finally
            {
                _context.ProyeccionSuspendida = false;
                // Las entidades seguidas pueden tener valores no confirmados.
                _context.ChangeTracker.Clear();
            }
        }

        private async Task SellarAsync(int conversionId, CancellationToken cancellationToken)
        {
            var conversion = await _context.ConversionesMonetarias
                .SingleAsync(c => c.Id == conversionId, cancellationToken);
            conversion.HuellaPosterior =
                HuellaDeEstado(await LeerAlcanceAsync(seguimiento: false, cancellationToken));
            conversion.MarcaHistoriales = await MarcaDeHistorialesAsync(cancellationToken);
            await _context.SaveChangesAsync(cancellationToken);
        }

        public async Task<ResultadoConversion?> RevaluarSiCorrespondeAsync(CancellationToken cancellationToken = default)
        {
            var configuracion = await _context.ConfiguracionesMoneda.AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == ConfiguracionMoneda.IdUnico, cancellationToken);
            if (configuracion is not { Modo: ModoMonetario.Dolarizado, RevaluacionAutomatica: true })
                return null;

            var efectiva = (await _dolar.ObtenerEstadoAsync(cancellationToken)).Efectiva;
            // Con una cotización desactualizada nunca se cambian precios sin que alguien lo decida.
            if (efectiva is not { Estado: EstadoCotizacionDolar.Vigente, Cotizacion: { } cotizacion }
                || cotizacion.Compra == configuracion.CompraAplicada)
                return null;

            var resultado = await EjecutarAsync(
                new PedidoConversion(TipoConversionMonetaria.Revaluacion, string.Empty, Guid.NewGuid(), MotivoAutomatico, false),
                ActorConversion.Sistema, cancellationToken);
            if (!resultado.Exitoso)
                await AvisarRevaluacionBloqueadaAsync(resultado.Mensaje, cancellationToken);
            return resultado;
        }

        /// <summary>
        /// Los precios quedaron con una cotización vieja: se avisa a SuperAdmin una sola vez mientras el aviso anterior
        /// siga sin leer (la tarea programada reintenta cada pocos minutos).
        /// </summary>
        private async Task AvisarRevaluacionBloqueadaAsync(string motivo, CancellationToken cancellationToken)
        {
            try
            {
                if (await _context.Notificaciones.AsNoTracking()
                        .AnyAsync(n => !n.IsDeleted && !n.Leida && n.Titulo == TituloAvisoRevaluacion, cancellationToken))
                    return;

                await _notificaciones.CrearNotificacionParaRolAsync(
                    Roles.SuperAdmin, TipoNotificacion.SistemaError, TituloAvisoRevaluacion,
                    Recortar(motivo, 500), "/ConfiguracionMoneda", PrioridadNotificacion.Alta);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "No se pudo avisar que la revaluación automática está bloqueada");
            }
        }

        public async Task<ResultadoConversion> GuardarModoRevaluacionAsync(
            bool automatica, byte[] rowVersion, CancellationToken cancellationToken = default)
        {
            var configuracion = await _context.ConfiguracionesMoneda
                .SingleAsync(c => c.Id == ConfiguracionMoneda.IdUnico, cancellationToken);
            _context.Entry(configuracion).Property(c => c.RowVersion).OriginalValue = rowVersion;

            var antes = configuracion.RevaluacionAutomatica;
            configuracion.RevaluacionAutomatica = automatica;
            _auditoria.AgregarEvento(ModuloAuditoria, "ModoRevaluacion", "Precios y costos",
                $"Aplicación automática de la cotización: {(antes ? "sí" : "no")} → {(automatica ? "sí" : "no")}.");

            try
            {
                await _context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                _context.ChangeTracker.Clear();
                return ResultadoConversion.Falla("Otro usuario modificó la configuración. Recargá la página y volvé a intentar.");
            }

            return new ResultadoConversion(true, automatica
                ? "Cada cotización vigente se aplicará sola a los precios."
                : "La cotización la aplicará un usuario desde la vista previa.");
        }

        public async Task<IReadOnlyList<ConversionMonetaria>> ObtenerHistorialAsync(
            int cantidad, CancellationToken cancellationToken = default) =>
            await _context.ConversionesMonetarias.AsNoTracking()
                .OrderByDescending(c => c.Id)
                .Take(cantidad)
                .ToListAsync(cancellationToken);

        public async Task<(ConversionMonetaria? Conversion, IReadOnlyList<ConversionMonetariaItem> Items, int Total)>
            ObtenerDetalleAsync(int id, int pagina, int tamano, CancellationToken cancellationToken = default)
        {
            var conversion = await _context.ConversionesMonetarias.AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == id, cancellationToken);
            if (conversion == null)
                return (null, [], 0);

            var consulta = _context.ConversionesMonetariasItems.AsNoTracking().Where(i => i.ConversionId == id);
            var total = await consulta.CountAsync(cancellationToken);
            var items = await consulta.OrderBy(i => i.Id)
                .Skip((Math.Max(1, pagina) - 1) * tamano).Take(tamano)
                .ToListAsync(cancellationToken);
            return (conversion, items, total);
        }

        // ---------------------------------------------------------------- vista previa

        private sealed record Registro(EntidadConvertida Tipo, AuditableEntity Entidad, string Descripcion);

        private async Task<List<Registro>> LeerAlcanceAsync(bool seguimiento, CancellationToken cancellationToken)
        {
            IQueryable<T> Consulta<T>(IQueryable<T> origen) where T : class =>
                seguimiento ? origen : origen.AsNoTracking();

            var productos = await Consulta(_context.Productos.IgnoreQueryFilters().Where(p => !p.IsDeleted))
                .OrderBy(p => p.Id).ToListAsync(cancellationToken);
            var listas = await Consulta(_context.ProductosPrecios.IgnoreQueryFilters().Where(p => !p.IsDeleted && p.EsVigente))
                .OrderBy(p => p.Id).ToListAsync(cancellationToken);
            var servicios = await Consulta(_context.ServiciosVentaPrecios.IgnoreQueryFilters().Where(s => !s.IsDeleted))
                .OrderBy(s => s.Id).ToListAsync(cancellationToken);
            var nombresLista = await _context.ListasPrecios.AsNoTracking().IgnoreQueryFilters()
                .ToDictionaryAsync(l => l.Id, l => l.Nombre, cancellationToken);
            var codigos = productos.ToDictionary(p => p.Id, p => p.Codigo);

            var alcance = new List<Registro>(productos.Count + listas.Count + servicios.Count);
            alcance.AddRange(productos.Select(p =>
                new Registro(EntidadConvertida.Producto, p, $"{p.Codigo} · {p.Nombre}")));
            alcance.AddRange(listas.Select(p => new Registro(EntidadConvertida.PrecioLista, p,
                $"{codigos.GetValueOrDefault(p.ProductoId, $"Producto {p.ProductoId}")} · lista {nombresLista.GetValueOrDefault(p.ListaId, p.ListaId.ToString(Cultura))}")));
            alcance.AddRange(servicios.Select(s =>
                new Registro(EntidadConvertida.ServicioVenta, s, s.Tipo.ToString())));
            return alcance;
        }

        private async Task<VistaPreviaConversion> ArmarVistaPreviaAsync(
            TipoConversionMonetaria tipo, CancellationToken cancellationToken)
        {
            var referencia = await ReferenciaMonetaria.LeerAsync(_context, cancellationToken);
            var efectiva = (await _dolar.ObtenerEstadoAsync(cancellationToken)).Efectiva;
            var cotizacion = efectiva.Cotizacion is { } c && efectiva.Estado != EstadoCotizacionDolar.SinCotizacion
                ? new CotizacionDeConversion(
                    c.Id, c.Compra, c.Fuente, efectiva.EsManual,
                    efectiva.Estado == EstadoCotizacionDolar.Desactualizada, c.FechaDatoUtc)
                : null;

            var bloqueos = new List<string>();
            var advertencias = new List<string>();
            await VerificarPrecondicionesAsync(tipo, referencia, cotizacion, bloqueos, advertencias, cancellationToken);

            var modoCorrecto = tipo == TipoConversionMonetaria.Activacion ? !referencia.Dolarizado : referencia.Dolarizado;
            var filas = new List<FilaConversion>();
            var huella = new StringBuilder()
                .Append((int)tipo).Append('|').Append(referencia.Dolarizado).Append('|').Append(referencia.Epoca).Append('|')
                .Append(Texto(referencia.Compra)).Append('|').Append(cotizacion?.Id).Append('|')
                .Append(Texto(cotizacion?.Compra)).Append('|').Append(cotizacion?.Desactualizada);

            if (modoCorrecto && cotizacion != null)
            {
                var sinReferencia = new List<string>();
                var conReferenciaEnPesos = new List<string>();
                var noReconstruibles = new List<string>();
                var quedanEnCero = new List<string>();
                var sobreElTope = 0;

                foreach (var registro in await LeerAlcanceAsync(seguimiento: false, cancellationToken))
                {
                    foreach (var par in ProyeccionPrecios.Pares[registro.Entidad.GetType()])
                    {
                        var ars = Leer<decimal>(registro.Entidad, par.Pesos);
                        var usdAnterior = Leer<decimal?>(registro.Entidad, par.Usd);
                        huella.Append(';').Append((int)registro.Tipo).Append(',').Append(registro.Entidad.Id).Append(',')
                            .Append(par.Pesos).Append(',').Append(Texto(ars)).Append(',').Append(Texto(usdAnterior));

                        var donde = $"{registro.Descripcion} ({par.Pesos})";
                        decimal usd, resultado;
                        if (tipo == TipoConversionMonetaria.Activacion)
                        {
                            if (usdAnterior != null)
                                conReferenciaEnPesos.Add(donde);
                            usd = ConversionPrecios.AUsd(ars, cotizacion.Compra);
                            resultado = ConversionPrecios.APesos(usd, cotizacion.Compra);
                            if (resultado != ars)
                                noReconstruibles.Add(donde);
                        }
                        else
                        {
                            if (usdAnterior is null)
                            {
                                sinReferencia.Add(donde);
                                continue;
                            }

                            usd = usdAnterior.Value;
                            resultado = ConversionPrecios.APesos(usd, cotizacion.Compra);
                            if (resultado == 0m && ars > 0m)
                                quedanEnCero.Add(donde);
                        }

                        if (resultado > MontoArgentinoAttribute.Maximo && ars <= MontoArgentinoAttribute.Maximo)
                            sobreElTope++;

                        // Lo que no se detalla tiene que poder deducirse al recuperar: ceros, o importes que no cambian.
                        var seInforma = tipo == TipoConversionMonetaria.Revaluacion
                            ? resultado != ars
                            : ars != 0m || resultado != 0m
                              || tipo == TipoConversionMonetaria.Reversion && usdAnterior is > 0m;
                        if (seInforma)
                            filas.Add(new FilaConversion(
                                registro.Tipo, registro.Entidad.Id, registro.Descripcion, par.Pesos,
                                ars, usdAnterior, usd, resultado));
                    }
                }

                Agregar(bloqueos, conReferenciaEnPesos, "importes tienen una referencia en dólares estando en modo pesos");
                Agregar(bloqueos, sinReferencia, "importes no tienen referencia en dólares estando en modo dolarizado");
                Agregar(bloqueos, noReconstruibles, "importes cambiarían al activar con esta cotización");
                Agregar(bloqueos, quedanEnCero, "importes quedarían en $ 0");
                if (sobreElTope > 0)
                    advertencias.Add(
                        $"{sobreElTope} importe(s) superarían el tope de carga manual de $ {MontoArgentinoAttribute.Maximo.ToString("N0", Cultura)}.");
            }

            var (ventasSinCosto, muestra) = await VentasSinCostoAsync(cancellationToken);
            if (ventasSinCosto > 0)
                advertencias.Add(
                    $"{ventasSinCosto} línea(s) de venta no tienen costo registrado. No se les inventa ni modifica ningún " +
                    "costo; el reporte de rentabilidad todavía usa para ellas el costo actual (se corrige en la fase 3).");

            return new VistaPreviaConversion
            {
                Tipo = tipo,
                Referencia = referencia,
                Cotizacion = cotizacion,
                Bloqueos = bloqueos,
                Advertencias = advertencias,
                Filas = filas,
                Productos = Contar(filas, EntidadConvertida.Producto),
                PreciosLista = Contar(filas, EntidadConvertida.PrecioLista),
                Servicios = Contar(filas, EntidadConvertida.ServicioVenta),
                VentasSinCosto = ventasSinCosto,
                MuestraVentasSinCosto = muestra,
                Huella = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(huella.ToString())))
            };
        }

        private async Task VerificarPrecondicionesAsync(
            TipoConversionMonetaria tipo, ReferenciaMonetaria referencia, CotizacionDeConversion? cotizacion,
            List<string> bloqueos, List<string> advertencias, CancellationToken cancellationToken)
        {
            if (tipo == TipoConversionMonetaria.Activacion && referencia.Dolarizado)
                bloqueos.Add("El ERP ya está en modo dolarizado: no se puede convertir dos veces.");
            if (tipo != TipoConversionMonetaria.Activacion && !referencia.Dolarizado)
                bloqueos.Add("El ERP está en modo pesos: no hay nada para revaluar ni revertir.");

            if (cotizacion == null)
                bloqueos.Add("No hay una cotización oficial válida.");
            else if (cotizacion.Desactualizada && tipo == TipoConversionMonetaria.Activacion)
                bloqueos.Add("La cotización está desactualizada: para la activación hace falta una vigente.");
            else if (cotizacion.Desactualizada)
                advertencias.Add("La cotización está desactualizada. Es la última válida.");

            if (tipo == TipoConversionMonetaria.Revaluacion && cotizacion != null && cotizacion.Compra == referencia.Compra)
                bloqueos.Add("Esa cotización ya es la aplicada a los precios.");

            await BloquearPorMercadoLibreAsync(bloqueos, cancellationToken);

            if (tipo == TipoConversionMonetaria.Revaluacion)
                return;

            var lotes = await _context.PriceChangeBatches.AsNoTracking()
                .CountAsync(b => !b.IsDeleted && (b.Estado == EstadoBatch.Simulado || b.Estado == EstadoBatch.Aprobado),
                    cancellationToken);
            if (lotes > 0)
                bloqueos.Add($"Hay {lotes} lote(s) de precios sin resolver. Aplicalos, rechazalos o cancelalos antes.");

            var ahora = _reloj.AhoraUtc;
            var incompatibles = await _context.ProductosPrecios.AsNoTracking()
                .CountAsync(p => !p.IsDeleted && p.EsVigente
                                 && (p.VigenciaDesde > ahora || (p.VigenciaHasta != null && p.VigenciaHasta < ahora)),
                    cancellationToken);
            if (incompatibles > 0)
                bloqueos.Add(
                    $"Hay {incompatibles} precio(s) de lista con vigencia futura o vencida marcados como vigentes. " +
                    "Resolvelos antes de convertir.");
        }

        private async Task BloquearPorMercadoLibreAsync(List<string> bloqueos, CancellationToken cancellationToken)
        {
            if (await _context.MercadoLibreConfiguraciones.AsNoTracking()
                    .AnyAsync(m => !m.IsDeleted && m.SyncAutomaticaPrecio, cancellationToken))
                bloqueos.Add(
                    "Mercado Libre tiene activa la sincronización automática de precios. Desactivala para que no se " +
                    "publique nada sin revisión.");
        }

        private async Task<(int Total, IReadOnlyList<VentaSinCosto> Muestra)> VentasSinCostoAsync(
            CancellationToken cancellationToken)
        {
            // Comparaciones sobre importes sin signo: "sin costo" es exactamente cero en ambas columnas.
            var consulta = _context.VentaDetalles.AsNoTracking()
                .Where(d => !d.IsDeleted && !d.Venta.IsDeleted
                            && d.CostoUnitarioAlMomento == 0 && d.CostoTotalAlMomento == 0);

            var total = await consulta.CountAsync(cancellationToken);
            if (total == 0)
                return (0, []);

            var muestra = await consulta
                .OrderByDescending(d => d.Id)
                .Take(MuestraVentas)
                .Select(d => new VentaSinCosto(d.Venta.Numero, d.Venta.FechaVenta, d.Producto.Nombre))
                .ToListAsync(cancellationToken);
            return (total, muestra);
        }

        // ---------------------------------------------------------------- aplicación

        private async Task<ConversionMonetaria> AplicarAsync(
            VistaPreviaConversion vista, PedidoConversion pedido, string motivo, ActorConversion actor,
            CancellationToken cancellationToken)
        {
            var cotizacion = vista.Cotizacion!;
            var tipo = pedido.Tipo;
            var ahora = _reloj.AhoraUtc;
            var esperado = new Dictionary<(Type, int, string), (decimal Ars, decimal? Usd)>();
            var margenes = new Dictionary<(EntidadConvertida, int), decimal>();

            foreach (var registro in await LeerAlcanceAsync(seguimiento: true, cancellationToken))
            {
                var cambianPesos = false;
                foreach (var par in ProyeccionPrecios.Pares[registro.Entidad.GetType()])
                {
                    var ars = Leer<decimal>(registro.Entidad, par.Pesos);
                    var usdAnterior = Leer<decimal?>(registro.Entidad, par.Usd);
                    decimal nuevoArs;
                    decimal? nuevoUsd;

                    if (tipo == TipoConversionMonetaria.Activacion)
                    {
                        nuevoUsd = ConversionPrecios.AUsd(ars, cotizacion.Compra);
                        nuevoArs = ars;
                    }
                    else
                    {
                        nuevoArs = ConversionPrecios.APesos(usdAnterior!.Value, cotizacion.Compra);
                        nuevoUsd = tipo == TipoConversionMonetaria.Reversion ? null : usdAnterior;
                    }

                    cambianPesos |= nuevoArs != ars;
                    Escribir(registro.Entidad, par.Pesos, nuevoArs);
                    Escribir(registro.Entidad, par.Usd, nuevoUsd);
                    esperado[(registro.Entidad.GetType(), registro.Entidad.Id, par.Pesos)] = (nuevoArs, nuevoUsd);
                }

                // El margen en pesos solo se recalcula si cambiaron los importes; el anterior queda guardado.
                if (cambianPesos && registro.Entidad is ProductoPrecioLista lista)
                {
                    margenes[(registro.Tipo, lista.Id)] = lista.MargenValor;
                    lista.MargenValor = lista.Precio - lista.Costo;
                }
            }

            var configuracion = await _context.ConfiguracionesMoneda
                .SingleAsync(c => c.Id == ConfiguracionMoneda.IdUnico, cancellationToken);
            var dolarizado = tipo != TipoConversionMonetaria.Reversion;
            var (epocaAnterior, cotizacionAnteriorId, aplicadaAnterior) =
                (configuracion.EpocaMonetaria, configuracion.CotizacionAplicadaId, configuracion.AplicadaUtc);
            if (tipo != TipoConversionMonetaria.Revaluacion)
            {
                // Un número nunca usado: después de una recuperación el período actual puede ser menor al último.
                var mayorUsada = await _context.ConversionesMonetarias
                    .MaxAsync(c => (int?)c.EpocaMonetaria, cancellationToken) ?? 0;
                configuracion.EpocaMonetaria = Math.Max(configuracion.EpocaMonetaria, mayorUsada) + 1;
            }
            configuracion.Modo = dolarizado ? ModoMonetario.Dolarizado : ModoMonetario.Pesos;
            configuracion.CotizacionAplicadaId = dolarizado ? cotizacion.Id : null;
            configuracion.CompraAplicada = dolarizado ? cotizacion.Compra : null;
            configuracion.AplicadaUtc = dolarizado ? ahora : null;

            var conversion = new ConversionMonetaria
            {
                Tipo = tipo,
                FechaUtc = ahora,
                Usuario = actor.Usuario,
                Automatica = actor.Automatica,
                Motivo = motivo,
                CotizacionId = cotizacion.Id,
                Fuente = cotizacion.Fuente,
                CotizacionManual = cotizacion.Manual,
                CotizacionDesactualizada = cotizacion.Desactualizada,
                CompraAnterior = vista.Referencia.Compra,
                CompraAplicada = cotizacion.Compra,
                EpocaMonetaria = configuracion.EpocaMonetaria,
                EpocaAnterior = epocaAnterior,
                CotizacionAnteriorId = cotizacionAnteriorId,
                AplicadaAnteriorUtc = aplicadaAnterior,
                Huella = vista.Huella,
                ClaveOperacion = pedido.ClaveOperacion,
                Productos = vista.Productos,
                PreciosLista = vista.PreciosLista,
                Servicios = vista.Servicios,
                Items = vista.Filas.Select(f => new ConversionMonetariaItem
                {
                    Entidad = f.Entidad,
                    RegistroId = f.RegistroId,
                    Campo = f.Campo,
                    ArsAnterior = f.ArsAnterior,
                    UsdAnterior = f.UsdAnterior,
                    Usd = f.Usd,
                    ArsResultante = f.ArsResultante,
                    MargenAnterior = margenes.TryGetValue((f.Entidad, f.RegistroId), out var margen) ? margen : null
                }).ToList()
            };
            _context.ConversionesMonetarias.Add(conversion);

            _auditoria.AgregarEvento(ModuloAuditoria, $"Conversion{tipo}", "Precios y costos",
                Recortar(
                    $"{(actor.Automatica ? "Automática. " : string.Empty)}Cotización {Pesos(cotizacion.Compra)} " +
                    $"({cotizacion.Fuente}{(cotizacion.Manual ? ", manual" : string.Empty)}" +
                    $"{(cotizacion.Desactualizada ? ", desactualizada" : string.Empty)}). " +
                    $"{vista.Filas.Count} importes. Operación {pedido.ClaveOperacion}. Motivo: {motivo}", 1000));

            _context.ProyeccionSuspendida = true;
            await _context.SaveChangesAsync(cancellationToken);
            _context.ProyeccionSuspendida = false;

            await VerificarIntegridadAsync(esperado, dolarizado ? cotizacion.Compra : null, cancellationToken);
            return conversion;
        }

        /// <summary>Relee la base (dentro de la transacción) y exige que haya quedado exactamente lo calculado.</summary>
        private async Task VerificarIntegridadAsync(
            Dictionary<(Type, int, string), (decimal Ars, decimal? Usd)> esperado, decimal? compra,
            CancellationToken cancellationToken)
        {
            var verificados = 0;
            foreach (var registro in await LeerAlcanceAsync(seguimiento: false, cancellationToken))
            {
                foreach (var par in ProyeccionPrecios.Pares[registro.Entidad.GetType()])
                {
                    var ars = Leer<decimal>(registro.Entidad, par.Pesos);
                    var usd = Leer<decimal?>(registro.Entidad, par.Usd);
                    var coherente = esperado.TryGetValue((registro.Entidad.GetType(), registro.Entidad.Id, par.Pesos), out var e)
                                    && ars == e.Ars && usd == e.Usd
                                    && (compra is null ? usd is null : usd is { } u && ConversionPrecios.APesos(u, compra.Value) == ars);
                    if (!coherente)
                        throw new IntegridadConversionException(
                            $"La verificación de integridad falló en {registro.Descripcion} ({par.Pesos}). No se aplicó nada.");
                    verificados++;
                }
            }

            if (verificados != esperado.Count)
                throw new IntegridadConversionException("La verificación de integridad no coincide en cantidad. No se aplicó nada.");
        }

        private sealed class IntegridadConversionException(string mensaje) : InvalidOperationException(mensaje);

        // ---------------------------------------------------------------- auxiliares

        private static T Leer<T>(object entidad, string propiedad) =>
            (T)entidad.GetType().GetProperty(propiedad)!.GetValue(entidad)!;

        private static void Escribir(object entidad, string propiedad, decimal? valor) =>
            entidad.GetType().GetProperty(propiedad)!.SetValue(entidad, valor);

        private static int Contar(List<FilaConversion> filas, EntidadConvertida entidad) =>
            filas.Where(f => f.Entidad == entidad).Select(f => f.RegistroId).Distinct().Count();

        private static void Agregar(List<string> bloqueos, List<string> casos, string descripcion)
        {
            if (casos.Count == 0)
                return;

            bloqueos.Add($"{casos.Count} {descripcion} (por ejemplo: {string.Join("; ", casos.Take(EjemplosEnMensaje))}).");
        }

        // Texto invariante y sin ceros sobrantes: la escala del decimal no puede cambiar la huella.
        private static string Texto(decimal? valor) =>
            valor?.ToString("0.########", CultureInfo.InvariantCulture) ?? "-";

        private static string Pesos(decimal valor) => "$ " + valor.ToString("#,##0.00##", Cultura);

        // Con el nombre del botón que la hizo («Pasar los precios a dólares», «Actualizar los precios al dólar de hoy», «Volver a precios en pesos»).
        private static string Mensaje(TipoConversionMonetaria tipo, decimal compra, VistaPreviaConversion vista)
        {
            var alcance = $"{vista.Productos} productos, {vista.PreciosLista} precios de lista y {vista.Servicios} servicios";
            return tipo switch
            {
                TipoConversionMonetaria.Activacion => $"Se pasaron los precios a dólares con el dólar a {Pesos(compra)}: {alcance}. Los precios en pesos no cambiaron.",
                TipoConversionMonetaria.Revaluacion => $"Se actualizaron los precios al dólar de hoy, {Pesos(compra)}: {alcance}.",
                _ => $"Se volvió a precios en pesos con el dólar a {Pesos(compra)}: {alcance}. Los precios se cargan otra vez en pesos."
            };
        }

        private static string Recortar(string texto, int maximo) => texto.Length <= maximo ? texto : texto[..maximo];
    }
}
