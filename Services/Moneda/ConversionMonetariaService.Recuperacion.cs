using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Services.Moneda
{
    /// <summary>
    /// Recuperación técnica de una conversión confirmada por error: devuelve cada importe, la referencia en USD y el
    /// estado monetario exactamente a como estaban antes. No es la reversión comercial (que convierte a la cotización
    /// actual). Solo se admite si nada cambió después de la conversión.
    /// </summary>
    public sealed partial class ConversionMonetariaService
    {
        public Task<VistaPreviaRecuperacion?> PrevisualizarRecuperacionAsync(
            int conversionId, CancellationToken cancellationToken = default) =>
            ArmarRecuperacionAsync(conversionId, cancellationToken);

        public Task<ResultadoConversion> RecuperarAsync(
            PedidoRecuperacion pedido, ActorConversion actor, CancellationToken cancellationToken = default)
        {
            var motivo = (pedido.Motivo ?? string.Empty).Trim();
            if (motivo.Length is < 5 or > 500)
                return Task.FromResult(ResultadoConversion.Falla("Indicá el motivo de la operación (entre 5 y 500 caracteres)."));
            if (!actor.EsSuperAdmin || actor.Automatica)
                return Task.FromResult(ResultadoConversion.Falla("Solo un SuperAdmin puede recuperar una conversión."));

            return EnTransaccionExclusivaAsync(pedido.ClaveOperacion, async () =>
            {
                var vista = await ArmarRecuperacionAsync(pedido.ConversionId, cancellationToken);
                if (vista == null)
                    return ResultadoConversion.Falla("La conversión no existe.");
                if (!vista.PuedeEjecutarse)
                    return ResultadoConversion.Falla(string.Join(" ", vista.Bloqueos));
                if (!string.Equals(vista.Huella, pedido.Huella, StringComparison.Ordinal))
                    return ResultadoConversion.Falla(
                        "Los precios cambiaron desde la vista previa. No se aplicó nada: revisala de nuevo.");

                var recuperacion = await AplicarRecuperacionAsync(vista, pedido, motivo, actor, cancellationToken);
                return new ResultadoConversion(true,
                    $"Se recuperó el estado anterior a la conversión {vista.Original.Id}: {vista.Filas.Count} importes. " +
                    "La aplicación automática de la cotización quedó desactivada.",
                    recuperacion.Id);
            }, cancellationToken);
        }

        private async Task<VistaPreviaRecuperacion?> ArmarRecuperacionAsync(
            int conversionId, CancellationToken cancellationToken)
        {
            var original = await _context.ConversionesMonetarias.AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == conversionId, cancellationToken);
            if (original == null)
                return null;

            var bloqueos = new List<string>();
            var advertencias = new List<string>();
            var filas = new List<FilaRecuperacion>();
            var vuelveADolarizado = original.Tipo != TipoConversionMonetaria.Activacion;

            if (original.Tipo == TipoConversionMonetaria.Recuperacion)
                bloqueos.Add("Una recuperación no se puede recuperar: usá la operación normal que corresponda.");
            else if (original.HuellaPosterior == null || original.MarcaHistoriales == null)
                bloqueos.Add("Esta conversión se registró sin los datos necesarios para recuperarla con exactitud.");
            if (await _context.ConversionesMonetarias.AsNoTracking().AnyAsync(c => c.Id > original.Id, cancellationToken))
                bloqueos.Add("Hay conversiones posteriores: solo se puede recuperar la última.");

            if (vuelveADolarizado && _compuerta.MotivoDeBloqueo(_context) is { } compuerta)
                bloqueos.Add(compuerta);
            await BloquearPorMercadoLibreAsync(bloqueos, cancellationToken);

            var estadoActual = new StringBuilder();
            if (bloqueos.Count == 0)
            {
                var items = (await _context.ConversionesMonetariasItems.AsNoTracking()
                        .Where(i => i.ConversionId == original.Id).ToListAsync(cancellationToken))
                    .ToDictionary(i => (i.Entidad, i.RegistroId, i.Campo));
                var alcance = await LeerAlcanceAsync(seguimiento: false, cancellationToken);
                var huellaActual = HuellaDeEstado(alcance);
                estadoActual.Append(huellaActual);

                if (huellaActual != original.HuellaPosterior)
                    bloqueos.Add(DescribirCambios(alcance, items, original.Tipo));
                if (await MarcaDeHistorialesAsync(cancellationToken) != original.MarcaHistoriales)
                    bloqueos.Add(
                        "Después de la conversión se registraron cambios de precio o lotes. Recuperar dejaría esos " +
                        "historiales sin coherencia con los importes.");

                if (bloqueos.Count == 0)
                {
                    foreach (var registro in alcance)
                    {
                        foreach (var par in Data.ProyeccionPrecios.Pares[registro.Entidad.GetType()])
                        {
                            var ars = Leer<decimal>(registro.Entidad, par.Pesos);
                            var usd = Leer<decimal?>(registro.Entidad, par.Usd);
                            var (arsAnterior, usdAnterior) = EstadoAnterior(original.Tipo, items, registro, par.Pesos, ars, usd);
                            if (arsAnterior != ars || (usdAnterior != usd && (ars != 0m || usd is > 0m || usdAnterior is > 0m)))
                                filas.Add(new FilaRecuperacion(
                                    registro.Tipo, registro.Entidad.Id, registro.Descripcion, par.Pesos,
                                    ars, usd, arsAnterior, usdAnterior));
                        }
                    }
                }
            }

            var ventas = await _context.Ventas.AsNoTracking()
                .CountAsync(v => !v.IsDeleted && v.CreatedAt > original.FechaUtc, cancellationToken);
            var cotizaciones = await _context.Cotizaciones.AsNoTracking()
                .CountAsync(c => !c.IsDeleted && c.CreatedAt > original.FechaUtc, cancellationToken);
            if (ventas > 0 || cotizaciones > 0)
                advertencias.Add(
                    $"Después de la conversión se registraron {ventas} venta(s) y {cotizaciones} cotización(es). " +
                    "Conservan sus importes: la recuperación no las modifica.");
            advertencias.Add("La aplicación automática de la cotización queda desactivada para que no repita la conversión.");

            return new VistaPreviaRecuperacion
            {
                Original = original,
                VuelveADolarizado = vuelveADolarizado,
                Bloqueos = bloqueos,
                Advertencias = advertencias,
                Filas = filas,
                Huella = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"R|{original.Id}|{estadoActual}")))
            };
        }

        /// <summary>
        /// Cómo estaba un importe antes de la conversión. Los que no tienen detalle eran importes en cero (sin
        /// referencia antes de activar; con referencia cero antes de revertir) o no cambiaron al revaluar.
        /// </summary>
        private static (decimal Ars, decimal? Usd) EstadoAnterior(
            TipoConversionMonetaria tipo,
            Dictionary<(EntidadConvertida, int, string), ConversionMonetariaItem> items,
            Registro registro, string campo, decimal arsActual, decimal? usdActual)
        {
            if (items.TryGetValue((registro.Tipo, registro.Entidad.Id, campo), out var item))
                return (item.ArsAnterior, item.UsdAnterior);

            return tipo switch
            {
                TipoConversionMonetaria.Activacion => (arsActual, null),
                TipoConversionMonetaria.Reversion => (arsActual, 0m),
                _ => (arsActual, usdActual)
            };
        }

        private static string DescribirCambios(
            List<Registro> alcance,
            Dictionary<(EntidadConvertida, int, string), ConversionMonetariaItem> items,
            TipoConversionMonetaria tipo)
        {
            var modificados = new List<string>();
            var presentes = new HashSet<(EntidadConvertida, int, string)>();
            foreach (var registro in alcance)
            {
                foreach (var par in Data.ProyeccionPrecios.Pares[registro.Entidad.GetType()])
                {
                    var clave = (registro.Tipo, registro.Entidad.Id, par.Pesos);
                    if (!items.TryGetValue(clave, out var item))
                        continue;

                    presentes.Add(clave);
                    var usdPosterior = tipo == TipoConversionMonetaria.Reversion ? (decimal?)null : item.Usd;
                    if (Leer<decimal>(registro.Entidad, par.Pesos) != item.ArsResultante
                        || Leer<decimal?>(registro.Entidad, par.Usd) != usdPosterior)
                        modificados.Add($"{registro.Descripcion} ({Helpers.NombreImporte.De(par.Pesos)})");
                }
            }

            var detalle = new List<string>();
            if (modificados.Count > 0)
                detalle.Add($"{modificados.Count} importe(s) cambiaron (por ejemplo: " +
                            $"{string.Join("; ", modificados.Take(EjemplosEnMensaje))})");
            if (presentes.Count < items.Count)
                detalle.Add($"{items.Count - presentes.Count} importe(s) convertidos ya no están vigentes");
            if (detalle.Count == 0)
                detalle.Add("hay productos, precios de lista o servicios nuevos o dados de baja, o cambios en importes " +
                            "que la conversión no había tocado");

            return "Hubo modificaciones posteriores incompatibles: " + string.Join("; ", detalle) + ".";
        }

        private async Task<ConversionMonetaria> AplicarRecuperacionAsync(
            VistaPreviaRecuperacion vista, PedidoRecuperacion pedido, string motivo, ActorConversion actor,
            CancellationToken cancellationToken)
        {
            var original = vista.Original;
            var ahora = _reloj.AhoraUtc;
            var items = (await _context.ConversionesMonetariasItems.AsNoTracking()
                    .Where(i => i.ConversionId == original.Id).ToListAsync(cancellationToken))
                .ToDictionary(i => (i.Entidad, i.RegistroId, i.Campo));
            var margenes = items.Values.Where(i => i.MargenAnterior != null)
                .GroupBy(i => (i.Entidad, i.RegistroId))
                .ToDictionary(g => g.Key, g => g.First().MargenAnterior!.Value);
            var esperado = new Dictionary<(Type, int, string), (decimal Ars, decimal? Usd)>();
            var detalle = new List<ConversionMonetariaItem>(vista.Filas.Count);

            foreach (var registro in await LeerAlcanceAsync(seguimiento: true, cancellationToken))
            {
                var margenActual = registro.Entidad is ProductoPrecioLista antes ? antes.MargenValor : (decimal?)null;
                foreach (var par in Data.ProyeccionPrecios.Pares[registro.Entidad.GetType()])
                {
                    var ars = Leer<decimal>(registro.Entidad, par.Pesos);
                    var usd = Leer<decimal?>(registro.Entidad, par.Usd);
                    var (arsAnterior, usdAnterior) = EstadoAnterior(original.Tipo, items, registro, par.Pesos, ars, usd);

                    Escribir(registro.Entidad, par.Pesos, arsAnterior);
                    Escribir(registro.Entidad, par.Usd, usdAnterior);
                    esperado[(registro.Entidad.GetType(), registro.Entidad.Id, par.Pesos)] = (arsAnterior, usdAnterior);
                }

                if (registro.Entidad is ProductoPrecioLista lista
                    && margenes.TryGetValue((registro.Tipo, lista.Id), out var margen))
                    lista.MargenValor = margen;

                foreach (var fila in vista.Filas.Where(f => f.Entidad == registro.Tipo && f.RegistroId == registro.Entidad.Id))
                    detalle.Add(new ConversionMonetariaItem
                    {
                        Entidad = fila.Entidad,
                        RegistroId = fila.RegistroId,
                        Campo = fila.Campo,
                        ArsAnterior = fila.ArsActual,
                        UsdAnterior = fila.UsdActual,
                        Usd = fila.UsdRestaurado ?? fila.UsdActual ?? 0m,
                        ArsResultante = fila.ArsRestaurado,
                        MargenAnterior = margenActual
                    });
            }

            var configuracion = await _context.ConfiguracionesMoneda
                .SingleAsync(c => c.Id == ConfiguracionMoneda.IdUnico, cancellationToken);
            var compraAnterior = configuracion.CompraAplicada;
            configuracion.Modo = vista.VuelveADolarizado ? ModoMonetario.Dolarizado : ModoMonetario.Pesos;
            configuracion.CompraAplicada = vista.VuelveADolarizado ? original.CompraAnterior : null;
            configuracion.CotizacionAplicadaId = vista.VuelveADolarizado ? original.CotizacionAnteriorId : null;
            configuracion.AplicadaUtc = vista.VuelveADolarizado ? original.AplicadaAnteriorUtc : null;
            // El período vuelve al anterior: los historiales de antes de la conversión recuperan su validez. Una
            // conversión futura toma siempre un número nunca usado.
            configuracion.EpocaMonetaria = original.EpocaAnterior;
            // Si la causa fue una cotización equivocada, la tarea automática no puede volver a aplicarla sola.
            configuracion.RevaluacionAutomatica = false;

            var recuperacion = new ConversionMonetaria
            {
                Tipo = TipoConversionMonetaria.Recuperacion,
                RecuperaConversionId = original.Id,
                FechaUtc = ahora,
                Usuario = actor.Usuario,
                Motivo = motivo,
                CotizacionId = original.CotizacionId,
                Fuente = original.Fuente,
                CotizacionManual = original.CotizacionManual,
                CotizacionDesactualizada = original.CotizacionDesactualizada,
                CompraAnterior = compraAnterior,
                // Cotización con la que quedan expresados los precios; al volver a pesos, la que se deja sin efecto.
                CompraAplicada = vista.VuelveADolarizado ? original.CompraAnterior!.Value : original.CompraAplicada,
                EpocaMonetaria = original.EpocaAnterior,
                EpocaAnterior = original.EpocaMonetaria,
                Huella = vista.Huella,
                ClaveOperacion = pedido.ClaveOperacion,
                Productos = Contar(detalle, EntidadConvertida.Producto),
                PreciosLista = Contar(detalle, EntidadConvertida.PrecioLista),
                Servicios = Contar(detalle, EntidadConvertida.ServicioVenta),
                Items = detalle
            };
            _context.ConversionesMonetarias.Add(recuperacion);

            _auditoria.AgregarEvento(ModuloAuditoria, "RecuperacionConversion", "Precios y costos",
                Recortar($"Recuperación de la conversión {original.Id} ({original.Tipo}). {detalle.Count} importes. " +
                         $"Operación {pedido.ClaveOperacion}. Motivo: {motivo}", 1000));

            _context.ProyeccionSuspendida = true;
            await _context.SaveChangesAsync(cancellationToken);
            _context.ProyeccionSuspendida = false;

            await VerificarIntegridadAsync(
                esperado, vista.VuelveADolarizado ? original.CompraAnterior : null, cancellationToken);
            return recuperacion;
        }

        private static int Contar(List<ConversionMonetariaItem> items, EntidadConvertida entidad) =>
            items.Where(i => i.Entidad == entidad).Select(i => i.RegistroId).Distinct().Count();

        /// <summary>Resumen de todos los importes vigentes: cualquier alta, baja o cambio posterior lo modifica.</summary>
        private static string HuellaDeEstado(IEnumerable<Registro> alcance)
        {
            var texto = new StringBuilder();
            foreach (var registro in alcance)
            {
                texto.Append((int)registro.Tipo).Append(',').Append(registro.Entidad.Id);
                foreach (var par in Data.ProyeccionPrecios.Pares[registro.Entidad.GetType()])
                    texto.Append(',').Append(Texto(Leer<decimal>(registro.Entidad, par.Pesos)))
                        .Append(',').Append(Texto(Leer<decimal?>(registro.Entidad, par.Usd)));
                if (registro.Entidad is ProductoPrecioLista lista)
                    texto.Append(',').Append(Texto(lista.MargenValor));
                texto.Append(';');
            }

            return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(texto.ToString())));
        }

        /// <summary>Último historial, evento y lote de precios registrados: si cambian, hubo actividad posterior.</summary>
        private async Task<string> MarcaDeHistorialesAsync(CancellationToken cancellationToken)
        {
            var historial = await _context.PreciosHistoricos.AsNoTracking().IgnoreQueryFilters()
                .MaxAsync(h => (int?)h.Id, cancellationToken);
            var evento = await _context.CambioPrecioEventos.AsNoTracking().IgnoreQueryFilters()
                .MaxAsync(e => (int?)e.Id, cancellationToken);
            var lote = await _context.PriceChangeBatches.AsNoTracking().IgnoreQueryFilters()
                .MaxAsync(b => (int?)b.Id, cancellationToken);
            return $"{historial ?? 0}|{evento ?? 0}|{lote ?? 0}";
        }
    }
}
