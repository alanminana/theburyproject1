using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using TheBuryProject.Data;
using TheBuryProject.Models.Base;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;

namespace TheBuryProject.Services
{
    public class ProductoUnidadService : IProductoUnidadService
    {
        /// <summary>
        /// Lo que lee quien pierde la carrera con otra operación sobre el stock del mismo producto (una venta, un cambio, otra alta o
        /// una conciliación): ni el texto del motor ni el de EF. La transacción se revirtió entera: no quedó nada a medias.
        /// </summary>
        internal const string MensajeStockCambiado =
            "Otra operación acaba de cambiar el stock de este producto. Recargá la página y volvé a intentarlo.";

        private readonly AppDbContext _context;
        private readonly ILogger<ProductoUnidadService> _logger;
        private readonly IMovimientoStockService? _movimientoStockService;

        /// <param name="movimientoStockService">Solo lo usa la conciliación; las pruebas que no la ejercen pueden omitirlo.</param>
        public ProductoUnidadService(
            AppDbContext context,
            ILogger<ProductoUnidadService> logger,
            IMovimientoStockService? movimientoStockService = null)
        {
            _context = context;
            _logger = logger;
            _movimientoStockService = movimientoStockService;
        }

        #region Crear unidad

        public async Task<ProductoUnidad> CrearUnidadAsync(
            int productoId,
            string? numeroSerie = null,
            string? ubicacionActual = null,
            string? observaciones = null,
            string? usuario = null)
        {
            var unidades = await RegistrarAltaAsync(productoId, [numeroSerie], ubicacionActual, observaciones, usuario);
            return unidades[0];
        }

        public async Task<IReadOnlyList<ProductoUnidad>> CrearUnidadesAsync(
            int productoId,
            IReadOnlyCollection<string?> numerosSerie,
            string? ubicacionActual = null,
            string? observaciones = null,
            string? usuario = null)
        {
            if (numerosSerie == null || numerosSerie.Count == 0)
                throw new ArgumentException("Debe informar al menos una unidad para crear.", nameof(numerosSerie));

            return await RegistrarAltaAsync(productoId, numerosSerie.ToList(), ubicacionActual, observaciones, usuario);
        }

        /// <summary>
        /// Alta de una o varias unidades EnStock. Regla UNI-11: nunca más unidades en stock que el stock agregado. La venta y el
        /// cambio «sin número» validan su stock común (stock agregado menos unidades en stock) y lo descuentan con la versión de
        /// fila del producto; el alta participa de esa misma versión (cierre funcional 2026-12-22, INV-UX-01):
        /// 1. lee el producto en seguimiento ANTES de contar sus unidades;
        /// 2. valida el lote entero (series y lugar) con lo leído;
        /// 3. en una transacción escribe primero la fila del producto y recién después las unidades (el orden de bloqueo del
        ///    proyecto: producto antes que unidades).
        /// Si otra operación movió ese stock entre la lectura y la escritura, la escritura del producto choca con su versión y no
        /// se agrega ninguna unidad: quien llega segundo recibe <see cref="MensajeStockCambiado"/>, nunca un error técnico.
        /// </summary>
        private async Task<IReadOnlyList<ProductoUnidad>> RegistrarAltaAsync(
            int productoId,
            IReadOnlyList<string?> numerosSerie,
            string? ubicacionActual,
            string? observaciones,
            string? usuario)
        {
            // Escribe la fila del producto: ninguna conversión de moneda puede intercalarse. Antes de cualquier lectura.
            await using var precios = await Moneda.MonedaBloqueo.AsegurarPreciosAsync(_context);
            await using var transaction = await IniciarTransaccionSiHaceFaltaAsync();

            var productoYaEnSeguimiento = EstaEnSeguimiento<Producto>(productoId);
            var producto = await _context.Productos.FirstOrDefaultAsync(p => p.Id == productoId);

            if (producto == null)
                throw new InvalidOperationException($"No existe el producto con Id {productoId}.");

            if (producto.IsDeleted)
                throw new InvalidOperationException($"El producto con Id {productoId} está eliminado.");

            var unidadesEnStock = await _context.ProductoUnidades
                .CountAsync(u => u.ProductoId == productoId
                              && u.Estado == EstadoUnidad.EnStock
                              && !u.IsDeleted);

            var seriesInformadas = numerosSerie
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Select(s => s!)
                .Distinct()
                .ToList();
            var seriesExistentes = seriesInformadas.Count == 0
                ? new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                : (await _context.ProductoUnidades
                    .Where(u => u.ProductoId == productoId
                             && u.NumeroSerie != null
                             && seriesInformadas.Contains(u.NumeroSerie)
                             && !u.IsDeleted)
                    .Select(u => u.NumeroSerie!)
                    .ToListAsync())
                  .Select(ClaveDeSerie)
                  .ToHashSet(StringComparer.OrdinalIgnoreCase);

            // Mismo orden de validación que el alta individual, unidad por unidad: el primer rechazo del lote es el que se informa.
            var seriesDelLote = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < numerosSerie.Count; i++)
            {
                var numeroSerie = numerosSerie[i];
                if (!string.IsNullOrWhiteSpace(numeroSerie)
                    && (seriesExistentes.Contains(ClaveDeSerie(numeroSerie)) || !seriesDelLote.Add(ClaveDeSerie(numeroSerie))))
                    throw new InvalidOperationException(
                        $"Ya existe una unidad activa con el número de serie '{numeroSerie}' para el producto {productoId}.");

                if (producto.StockActual <= 0)
                    throw new InvalidOperationException(
                        "El stock lógico es 0. No hay unidades para registrar. Registrá una entrada en Kardex primero o usá Conciliación.");

                if ((decimal)(unidadesEnStock + i) >= producto.StockActual)
                    throw new InvalidOperationException(i == 0
                        ? "No podés agregar más unidades físicas porque ya registraste todas las unidades disponibles según el stock lógico. Usá Conciliación si encontraste una unidad adicional."
                        : $"Solo queda lugar para {i} {(i == 1 ? "unidad física" : "unidades físicas")} según el stock lógico y pediste {numerosSerie.Count}. No se agregó ninguna. Usá Conciliación si encontraste unidades adicionales.");
            }

            var codigos = await GenerarCodigosInternosAsync(productoId, producto.Codigo, numerosSerie.Count);
            var unidades = numerosSerie
                .Select((numeroSerie, i) => NuevaUnidad(productoId, codigos[i], numeroSerie, ubicacionActual, observaciones, usuario))
                .ToList();

            try
            {
                // 1. La fila del producto (solo su fecha de actualización): cambia su versión. Una venta o un cambio que validó su
                //    stock común antes de esta alta ya no puede descontarlo, y si fueron ellos los que escribieron primero, esta
                //    escritura es la que falla.
                producto.UpdatedAt = DateTime.UtcNow;
                await _context.SaveChangesAsync();

                // 2. Las unidades, con su movimiento inicial.
                _context.ProductoUnidades.AddRange(unidades);
                await _context.SaveChangesAsync();

                if (transaction != null)
                    await transaction.CommitAsync();
            }
            catch (Exception ex) when (transaction != null && EsCarreraDelAlta(ex))
            {
                await DescartarIntentoAsync(transaction, (producto, productoYaEnSeguimiento),
                    unidades.SelectMany(u => u.Historial.Cast<object>().Append(u)).ToList());
                _logger.LogWarning(ex,
                    "Alta de unidades del producto {ProductoId}: otra operación cambió su stock al mismo tiempo. No se agregó ninguna.",
                    productoId);
                throw new InvalidOperationException(MensajeStockCambiado);
            }

            foreach (var unidad in unidades)
            {
                _logger.LogInformation(
                    "Unidad creada: {Codigo} para ProductoId {ProductoId}",
                    unidad.CodigoInternoUnidad, productoId);
            }

            return unidades;
        }

        private static ProductoUnidad NuevaUnidad(
            int productoId,
            string codigoInterno,
            string? numeroSerie,
            string? ubicacionActual,
            string? observaciones,
            string? usuario)
        {
            var unidad = new ProductoUnidad
            {
                ProductoId = productoId,
                CodigoInternoUnidad = codigoInterno,
                NumeroSerie = string.IsNullOrWhiteSpace(numeroSerie) ? null : numeroSerie,
                Estado = EstadoUnidad.EnStock,
                UbicacionActual = string.IsNullOrWhiteSpace(ubicacionActual) ? null : ubicacionActual,
                Observaciones = string.IsNullOrWhiteSpace(observaciones) ? null : observaciones,
                FechaIngreso = DateTime.UtcNow
            };

            unidad.Historial.Add(new ProductoUnidadMovimiento
            {
                EstadoAnterior = EstadoUnidad.EnStock,
                EstadoNuevo = EstadoUnidad.EnStock,
                Motivo = "Ingreso inicial de unidad",
                OrigenReferencia = "AltaUnidad",
                UsuarioResponsable = usuario,
                FechaCambio = DateTime.UtcNow
            });

            return unidad;
        }

        /// <summary>
        /// SQL Server compara sin los espacios finales (también el índice único de la serie): «SN1 » es la misma serie que «SN1». La
        /// verificación en memoria hace lo mismo, así un duplicado se informa como duplicado y no como carrera.
        /// </summary>
        private static string ClaveDeSerie(string numeroSerie) => numeroSerie.TrimEnd();

        /// <summary>
        /// La carrera que pierde un alta: la versión de fila del producto cambió (otra venta, cambio, alta o conciliación), un
        /// interbloqueo o un conflicto bajo instantáneas, o el índice único del código interno o del número de serie (otra alta
        /// del mismo producto guardó primero).
        /// </summary>
        private static bool EsCarreraDelAlta(Exception ex) =>
            VentaConcurrencia.EsCarreraConOtraOperacion(ex)
            || (ex is DbUpdateException actualizacion && EsIndiceUnicoDeUnidad(actualizacion));

        private static bool EsIndiceUnicoDeUnidad(DbUpdateException ex)
        {
            // SQL Server nombra el índice; SQLite, la tabla y la columna.
            var mensaje = ex.InnerException?.Message ?? ex.Message;
            return mensaje.Contains("UX_ProductoUnidades_CodigoInterno", StringComparison.OrdinalIgnoreCase)
                || mensaje.Contains("UX_ProductoUnidades_NumeroSerie", StringComparison.OrdinalIgnoreCase)
                || mensaje.Contains("ProductoUnidades.CodigoInternoUnidad", StringComparison.OrdinalIgnoreCase)
                || mensaje.Contains("ProductoUnidades.NumeroSerie", StringComparison.OrdinalIgnoreCase);
        }

        #endregion

        #region Conciliación

        public async Task<decimal> ConciliarStockConUnidadesAsync(
            int productoId,
            bool haciaArriba,
            string motivo,
            string? usuario = null)
        {
            if (_movimientoStockService == null)
                throw new InvalidOperationException("La conciliación necesita el servicio de movimientos de stock.");

            await using var precios = await Moneda.MonedaBloqueo.AsegurarPreciosAsync(_context);
            await using var transaction = await IniciarTransaccionSiHaceFaltaAsync();

            var productoYaEnSeguimiento = EstaEnSeguimiento<Producto>(productoId);
            Producto? producto = null;

            try
            {
                // En seguimiento y ANTES de contar las unidades: el ajuste se guarda con la versión de fila leída acá. Si un alta,
                // una venta o un cambio mueve el stock o las unidades mientras tanto, el ajuste falla en vez de fijar un stock
                // calculado con datos viejos.
                producto = await _context.Productos.FirstOrDefaultAsync(p => p.Id == productoId && !p.IsDeleted);
                if (producto == null)
                    throw new InvalidOperationException($"No existe el producto con Id {productoId}.");

                var unidadesEnStock = await _context.ProductoUnidades
                    .CountAsync(u => u.ProductoId == productoId
                                  && u.Estado == EstadoUnidad.EnStock
                                  && !u.IsDeleted);
                var diferencia = producto.StockActual - unidadesEnStock;

                if (diferencia == 0m)
                    throw new InvalidOperationException("El stock ya esta conciliado. No se genero ningun ajuste.");

                if (haciaArriba && diferencia > 0m)
                    throw new InvalidOperationException(
                        "Esta accion solo aplica cuando hay mas unidades fisicas disponibles que stock agregado.");

                if (!haciaArriba && diferencia < 0m)
                    throw new InvalidOperationException(
                        "Esta accion solo aplica cuando el stock agregado es mayor que las unidades fisicas disponibles.");

                var nuevoStock = (decimal)unidadesEnStock;
                await _movimientoStockService.RegistrarAjusteAsync(
                    productoId,
                    TipoMovimiento.Ajuste,
                    nuevoStock,
                    $"ConciliacionUnidad:{productoId}",
                    motivo,
                    usuario);

                if (transaction != null)
                    await transaction.CommitAsync();

                return nuevoStock;
            }
            catch (Exception ex) when (transaction != null && VentaConcurrencia.EsCarreraConOtraOperacion(ex))
            {
                // Interbloqueo o conflicto bajo instantáneas. La versión de fila la traduce el ajuste («El stock fue modificado…»).
                var ajustesSinGuardar = _context.ChangeTracker.Entries<MovimientoStock>()
                    .Where(e => e.State == EntityState.Added && e.Entity.ProductoId == productoId)
                    .Select(e => (object)e.Entity)
                    .ToList();
                await DescartarIntentoAsync(transaction, producto is null ? null : (producto, productoYaEnSeguimiento), ajustesSinGuardar);
                _logger.LogWarning(ex, "Conciliación del producto {ProductoId}: otra operación cambió su stock al mismo tiempo", productoId);
                throw new InvalidOperationException(MensajeStockCambiado);
            }
        }

        #endregion

        #region Consultas

        public async Task<IEnumerable<ProductoUnidad>> ObtenerPorProductoAsync(int productoId)
        {
            return await _context.ProductoUnidades
                .AsNoTracking()
                .Where(u => u.ProductoId == productoId && !u.IsDeleted)
                .OrderBy(u => u.CodigoInternoUnidad)
                .ToListAsync();
        }

        public async Task<ProductoUnidadConciliacionReadModel> ObtenerConciliacionPorProductoAsync(int productoId)
        {
            var producto = await _context.Productos
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == productoId && !p.IsDeleted);

            if (producto == null)
                throw new InvalidOperationException($"No existe el producto con Id {productoId}.");

            var conteosPorEstado = await _context.ProductoUnidades
                .AsNoTracking()
                .Where(u => u.ProductoId == productoId && !u.IsDeleted)
                .GroupBy(u => u.Estado)
                .Select(g => new { Estado = g.Key, Cantidad = g.Count() })
                .ToListAsync();

            var conteos = conteosPorEstado.ToDictionary(x => x.Estado, x => x.Cantidad);
            var unidadesEnStock = ObtenerConteo(conteos, EstadoUnidad.EnStock);

            var ultimoMovimientoStockFecha = await _context.MovimientosStock
                .AsNoTracking()
                .Where(m => m.ProductoId == productoId && !m.IsDeleted)
                .OrderByDescending(m => m.CreatedAt)
                .Select(m => (DateTime?)m.CreatedAt)
                .FirstOrDefaultAsync();

            var ultimoMovimientoUnidadFecha = await _context.ProductoUnidadMovimientos
                .AsNoTracking()
                .Where(m => !m.IsDeleted
                         && !m.ProductoUnidad.IsDeleted
                         && m.ProductoUnidad.ProductoId == productoId)
                .OrderByDescending(m => m.FechaCambio)
                .Select(m => (DateTime?)m.FechaCambio)
                .FirstOrDefaultAsync();

            return new ProductoUnidadConciliacionReadModel
            {
                ProductoId = producto.Id,
                ProductoNombre = producto.Nombre,
                ProductoCodigo = producto.Codigo,
                RequiereNumeroSerie = producto.RequiereNumeroSerie,
                StockActual = producto.StockActual,
                UnidadesEnStock = unidadesEnStock,
                UnidadesVendidas = ObtenerConteo(conteos, EstadoUnidad.Vendida),
                UnidadesFaltantes = ObtenerConteo(conteos, EstadoUnidad.Faltante),
                UnidadesBaja = ObtenerConteo(conteos, EstadoUnidad.Baja),
                UnidadesDevueltas = ObtenerConteo(conteos, EstadoUnidad.Devuelta),
                UnidadesReservadas = ObtenerConteo(conteos, EstadoUnidad.Reservada),
                UnidadesEnReparacion = ObtenerConteo(conteos, EstadoUnidad.EnReparacion),
                TotalUnidadesActivas = conteos.Values.Sum(),
                DiferenciaStockVsUnidadesEnStock = producto.StockActual - unidadesEnStock,
                UltimoMovimientoStockFecha = ultimoMovimientoStockFecha,
                UltimoMovimientoUnidadFecha = ultimoMovimientoUnidadFecha
            };
        }

        public async Task<IEnumerable<ProductoUnidad>> ObtenerPorProductoFiltradoAsync(
            int productoId,
            ProductoUnidadFiltros filtros)
        {
            filtros ??= new ProductoUnidadFiltros();

            var query = _context.ProductoUnidades
                .AsNoTracking()
                .Include(u => u.Cliente)
                .Include(u => u.VentaDetalle)
                    .ThenInclude(d => d!.Venta)
                .Where(u => u.ProductoId == productoId && !u.IsDeleted);

            if (filtros.SoloDisponibles)
                query = query.Where(u => u.Estado == EstadoUnidad.EnStock);

            if (filtros.SoloVendidas)
                query = query.Where(u => u.Estado == EstadoUnidad.Vendida);

            if (filtros.SoloSinNumeroSerie)
                query = query.Where(u => string.IsNullOrEmpty(u.NumeroSerie));

            if (filtros.Estado.HasValue)
                query = query.Where(u => u.Estado == filtros.Estado.Value);

            if (!string.IsNullOrWhiteSpace(filtros.Texto))
            {
                var texto = filtros.Texto.Trim();
                query = query.Where(u =>
                    u.CodigoInternoUnidad.Contains(texto) ||
                    (u.NumeroSerie != null && u.NumeroSerie.Contains(texto)));
            }

            return await query
                .OrderBy(u => u.CodigoInternoUnidad)
                .ToListAsync();
        }

        public async Task<ProductoUnidad?> ObtenerPorIdAsync(int productoUnidadId)
        {
            return await _context.ProductoUnidades
                .AsNoTracking()
                .Include(u => u.Producto)
                .Include(u => u.Cliente)
                .Include(u => u.VentaDetalle)
                .FirstOrDefaultAsync(u => u.Id == productoUnidadId && !u.IsDeleted);
        }

        public async Task<IEnumerable<ProductoUnidad>> ObtenerDisponiblesPorProductoAsync(int productoId)
        {
            return await _context.ProductoUnidades
                .AsNoTracking()
                .Where(u => u.ProductoId == productoId
                         && u.Estado == EstadoUnidad.EnStock
                         && !u.IsDeleted)
                .OrderBy(u => u.CodigoInternoUnidad)
                .ToListAsync();
        }

        public async Task<IEnumerable<ProductoUnidadMovimiento>> ObtenerHistorialAsync(int productoUnidadId)
        {
            return await _context.ProductoUnidadMovimientos
                .AsNoTracking()
                .Where(m => m.ProductoUnidadId == productoUnidadId)
                .OrderBy(m => m.FechaCambio)
                .ToListAsync();
        }

        private static int ObtenerConteo(
            IReadOnlyDictionary<EstadoUnidad, int> conteos,
            EstadoUnidad estado)
            => conteos.TryGetValue(estado, out var cantidad) ? cantidad : 0;

        public async Task<ProductoUnidadesGlobalResultado> BuscarUnidadesGlobalAsync(
            ProductoUnidadesGlobalFiltros filtros)
        {
            filtros ??= new ProductoUnidadesGlobalFiltros();

            var query = _context.ProductoUnidades
                .AsNoTracking()
                .Where(u => !u.IsDeleted && !u.Producto.IsDeleted);

            if (filtros.ProductoId.HasValue)
                query = query.Where(u => u.ProductoId == filtros.ProductoId.Value);

            if (filtros.Estado.HasValue)
                query = query.Where(u => u.Estado == filtros.Estado.Value);

            if (filtros.SoloDisponibles)
                query = query.Where(u => u.Estado == EstadoUnidad.EnStock);

            if (filtros.SoloVendidas)
                query = query.Where(u => u.Estado == EstadoUnidad.Vendida);

            if (filtros.SoloFaltantes)
                query = query.Where(u => u.Estado == EstadoUnidad.Faltante);

            if (filtros.SoloBaja)
                query = query.Where(u => u.Estado == EstadoUnidad.Baja);

            if (filtros.SoloDevueltas)
                query = query.Where(u => u.Estado == EstadoUnidad.Devuelta);

            if (filtros.SoloSinNumeroSerie)
                query = query.Where(u => string.IsNullOrEmpty(u.NumeroSerie));

            if (!string.IsNullOrWhiteSpace(filtros.Texto))
            {
                var texto = filtros.Texto.Trim();
                query = query.Where(u =>
                    u.CodigoInternoUnidad.Contains(texto) ||
                    (u.NumeroSerie != null && u.NumeroSerie.Contains(texto)) ||
                    u.Producto.Nombre.Contains(texto) ||
                    u.Producto.Codigo.Contains(texto));
            }

            var items = await query
                .OrderBy(u => u.Producto.Nombre)
                .ThenBy(u => u.CodigoInternoUnidad)
                .Select(u => new ProductoUnidadGlobalItem
                {
                    Id = u.Id,
                    ProductoId = u.ProductoId,
                    ProductoCodigo = u.Producto.Codigo,
                    ProductoNombre = u.Producto.Nombre,
                    CodigoInternoUnidad = u.CodigoInternoUnidad,
                    NumeroSerie = u.NumeroSerie,
                    Estado = u.Estado,
                    UbicacionActual = u.UbicacionActual,
                    FechaIngreso = u.FechaIngreso,
                    ClienteId = u.ClienteId,
                    ClienteNombre = u.Cliente != null
                        ? u.Cliente.Apellido + ", " + u.Cliente.Nombre
                        : null,
                    VentaDetalleId = u.VentaDetalleId,
                    FechaVenta = u.FechaVenta
                })
                .ToListAsync();

            return new ProductoUnidadesGlobalResultado
            {
                TotalUnidades = items.Count,
                TotalEnStock = items.Count(i => i.Estado == EstadoUnidad.EnStock),
                TotalVendidas = items.Count(i => i.Estado == EstadoUnidad.Vendida),
                TotalFaltantes = items.Count(i => i.Estado == EstadoUnidad.Faltante),
                TotalBaja = items.Count(i => i.Estado == EstadoUnidad.Baja),
                TotalDevueltas = items.Count(i => i.Estado == EstadoUnidad.Devuelta),
                TotalEnReparacion = items.Count(i => i.Estado == EstadoUnidad.EnReparacion),
                TotalAnuladas = items.Count(i => i.Estado == EstadoUnidad.Anulada),
                TotalReservadas = items.Count(i => i.Estado == EstadoUnidad.Reservada),
                Items = items
            };
        }

        #endregion

        #region Transiciones de estado

        public async Task<ProductoUnidad> MarcarVendidaAsync(
            int productoUnidadId,
            int ventaDetalleId,
            int? clienteId = null,
            string? usuario = null)
        {
            var unidad = await CargarYValidarTransicionAsync(
                productoUnidadId,
                new[] { EstadoUnidad.EnStock },
                EstadoUnidad.Vendida);

            var estadoAnterior = unidad.Estado;
            unidad.Estado = EstadoUnidad.Vendida;
            unidad.VentaDetalleId = ventaDetalleId;
            unidad.ClienteId = clienteId;
            unidad.FechaVenta = DateTime.UtcNow;

            _context.ProductoUnidadMovimientos.Add(CrearMovimiento(
                unidad.Id, estadoAnterior, EstadoUnidad.Vendida,
                "Venta de unidad",
                $"VentaDetalle:{ventaDetalleId}",
                usuario));

            await _context.SaveChangesAsync();

            _logger.LogInformation(
                "Unidad {Codigo} marcada como Vendida. VentaDetalleId: {VentaDetalleId}",
                unidad.CodigoInternoUnidad, ventaDetalleId);

            return unidad;
        }

        public async Task<ProductoUnidad> MarcarFaltanteAsync(
            int productoUnidadId,
            string motivo,
            string? usuario = null)
        {
            if (string.IsNullOrWhiteSpace(motivo))
                throw new ArgumentException("El motivo es obligatorio.", nameof(motivo));

            var unidad = await CargarYValidarTransicionAsync(
                productoUnidadId,
                new[] { EstadoUnidad.EnStock },
                EstadoUnidad.Faltante);

            var estadoAnterior = unidad.Estado;
            unidad.Estado = EstadoUnidad.Faltante;

            _context.ProductoUnidadMovimientos.Add(CrearMovimiento(
                unidad.Id, estadoAnterior, EstadoUnidad.Faltante,
                motivo, "AjusteUnidad:Faltante", usuario));

            await _context.SaveChangesAsync();

            _logger.LogInformation(
                "Unidad {Codigo} marcada como Faltante. Motivo: {Motivo}",
                unidad.CodigoInternoUnidad, motivo);

            return unidad;
        }

        public async Task<ProductoUnidad> MarcarBajaAsync(
            int productoUnidadId,
            string motivo,
            string? usuario = null)
        {
            if (string.IsNullOrWhiteSpace(motivo))
                throw new ArgumentException("El motivo es obligatorio.", nameof(motivo));

            var unidad = await CargarYValidarTransicionAsync(
                productoUnidadId,
                new[] { EstadoUnidad.EnStock, EstadoUnidad.Devuelta, EstadoUnidad.Faltante },
                EstadoUnidad.Baja);

            var estadoAnterior = unidad.Estado;
            unidad.Estado = EstadoUnidad.Baja;

            _context.ProductoUnidadMovimientos.Add(CrearMovimiento(
                unidad.Id, estadoAnterior, EstadoUnidad.Baja,
                motivo, "AjusteUnidad:Baja", usuario));

            await _context.SaveChangesAsync();

            _logger.LogInformation(
                "Unidad {Codigo} marcada como Baja. Motivo: {Motivo}",
                unidad.CodigoInternoUnidad, motivo);

            return unidad;
        }

        public async Task<ProductoUnidad> ReintegrarAStockAsync(
            int productoUnidadId,
            string motivo,
            string? usuario = null)
        {
            if (string.IsNullOrWhiteSpace(motivo))
                throw new ArgumentException("El motivo es obligatorio.", nameof(motivo));

            var unidad = await VolverAEnStockAsync(
                productoUnidadId,
                new[] { EstadoUnidad.Faltante, EstadoUnidad.Devuelta },
                EstadoUnidad.EnStock,
                u =>
                {
                    var estadoAnterior = u.Estado;
                    u.Estado = EstadoUnidad.EnStock;
                    u.VentaDetalleId = null;
                    u.ClienteId = null;
                    u.FechaVenta = null;
                    return CrearMovimiento(
                        u.Id, estadoAnterior, EstadoUnidad.EnStock,
                        motivo, "AjusteUnidad:Reintegro", usuario);
                });

            _logger.LogInformation(
                "Unidad {Codigo} reintegrada a stock. Motivo: {Motivo}",
                unidad.CodigoInternoUnidad, motivo);

            return unidad;
        }

        public async Task<ProductoUnidad> RevertirVentaAsync(
            int productoUnidadId,
            string motivo,
            string? usuario = null,
            string? origenReferencia = null)
        {
            if (string.IsNullOrWhiteSpace(motivo))
                throw new ArgumentException("El motivo es obligatorio.", nameof(motivo));

            var unidad = await VolverAEnStockAsync(
                productoUnidadId,
                new[] { EstadoUnidad.Vendida },
                EstadoUnidad.EnStock,
                u =>
                {
                    var estadoAnterior = u.Estado;
                    u.Estado = EstadoUnidad.EnStock;
                    u.VentaDetalleId = null;
                    u.ClienteId = null;
                    u.FechaVenta = null;
                    return CrearMovimiento(
                        u.Id, estadoAnterior, EstadoUnidad.EnStock,
                        motivo, origenReferencia ?? "CancelacionVenta", usuario);
                });

            _logger.LogInformation(
                "Unidad {Codigo} revertida a EnStock por cancelación. Motivo: {Motivo}",
                unidad.CodigoInternoUnidad, motivo);

            return unidad;
        }

        public async Task<ProductoUnidad> FinalizarReparacionAsync(
            int productoUnidadId,
            EstadoUnidad estadoDestino,
            string motivo,
            string? usuario = null)
        {
            if (string.IsNullOrWhiteSpace(motivo))
                throw new ArgumentException("El motivo es obligatorio.", nameof(motivo));

            var destinosPermitidos = new[] { EstadoUnidad.EnStock, EstadoUnidad.Baja, EstadoUnidad.Devuelta };
            if (!destinosPermitidos.Contains(estadoDestino))
                throw new ArgumentException(
                    $"El estado destino '{estadoDestino}' no es válido para finalizar una reparación. " +
                    $"Los estados permitidos son: EnStock, Baja, Devuelta.",
                    nameof(estadoDestino));

            ProductoUnidadMovimiento Finalizar(ProductoUnidad u)
            {
                var estadoAnterior = u.Estado;
                u.Estado = estadoDestino;
                return CrearMovimiento(
                    u.Id, estadoAnterior, estadoDestino,
                    motivo,
                    $"FinalizacionReparacion:{u.Id}",
                    usuario);
            }

            ProductoUnidad unidad;
            if (estadoDestino == EstadoUnidad.EnStock)
            {
                unidad = await VolverAEnStockAsync(productoUnidadId, new[] { EstadoUnidad.EnReparacion }, estadoDestino, Finalizar);
            }
            else
            {
                // A Baja o Devuelta la unidad no suma al stock común: no participa de la versión del producto.
                unidad = await CargarYValidarTransicionAsync(
                    productoUnidadId,
                    new[] { EstadoUnidad.EnReparacion },
                    estadoDestino);
                _context.ProductoUnidadMovimientos.Add(Finalizar(unidad));
                await _context.SaveChangesAsync();
            }

            _logger.LogInformation(
                "Reparación finalizada: unidad {Codigo} pasó de {EstadoAnterior} a {EstadoDestino}. Motivo: {Motivo}",
                unidad.CodigoInternoUnidad, EstadoUnidad.EnReparacion, estadoDestino, motivo);

            return unidad;
        }

        public async Task<ProductoUnidad> MarcarDevueltaAsync(
            int productoUnidadId,
            string motivo,
            string? usuario = null)
        {
            if (string.IsNullOrWhiteSpace(motivo))
                throw new ArgumentException("El motivo es obligatorio.", nameof(motivo));

            var unidad = await CargarYValidarTransicionAsync(
                productoUnidadId,
                new[] { EstadoUnidad.Vendida },
                EstadoUnidad.Devuelta);

            var estadoAnterior = unidad.Estado;
            unidad.Estado = EstadoUnidad.Devuelta;

            _context.ProductoUnidadMovimientos.Add(CrearMovimiento(
                unidad.Id, estadoAnterior, EstadoUnidad.Devuelta,
                motivo, null, usuario));

            await _context.SaveChangesAsync();

            _logger.LogInformation(
                "Unidad {Codigo} marcada como Devuelta. Motivo: {Motivo}",
                unidad.CodigoInternoUnidad, motivo);

            return unidad;
        }

        private async Task<ProductoUnidad> CargarYValidarTransicionAsync(
            int productoUnidadId,
            EstadoUnidad[] estadosPermitidos,
            EstadoUnidad estadoDestino)
        {
            var unidad = await _context.ProductoUnidades
                .FirstOrDefaultAsync(u => u.Id == productoUnidadId && !u.IsDeleted);

            if (unidad == null)
                throw new InvalidOperationException(
                    $"No existe la unidad con Id {productoUnidadId}.");

            if (!estadosPermitidos.Contains(unidad.Estado))
                throw new InvalidOperationException(
                    $"La unidad '{unidad.CodigoInternoUnidad}' está en estado '{unidad.Estado}' " +
                    $"y no permite la transición a '{estadoDestino}'.");

            return unidad;
        }

        /// <summary>
        /// Una unidad que vuelve a EnStock sin mover el stock agregado (reintegro, fin de reparación, reversión de una venta) achica el
        /// stock común que la venta y el cambio «sin número» validan con la versión de fila del producto. Igual que el alta: primero
        /// la fila del producto y después la unidad, en una transacción (la del llamador, si ya hay una). No valida lugar: si queda
        /// más de una unidad que stock agregado, se resuelve con Conciliación.
        /// </summary>
        private async Task<ProductoUnidad> VolverAEnStockAsync(
            int productoUnidadId,
            EstadoUnidad[] estadosPermitidos,
            EstadoUnidad estadoDestino,
            Func<ProductoUnidad, ProductoUnidadMovimiento> aplicar)
        {
            await using var precios = await Moneda.MonedaBloqueo.AsegurarPreciosAsync(_context);
            await using var transaction = await IniciarTransaccionSiHaceFaltaAsync();

            var unidadYaEnSeguimiento = EstaEnSeguimiento<ProductoUnidad>(productoUnidadId);
            var unidad = await CargarYValidarTransicionAsync(productoUnidadId, estadosPermitidos, estadoDestino);

            // Dentro de una venta o un reclamo el producto ya suele estar en seguimiento (acaban de mover su stock): se reutiliza
            // esa instancia, con la versión que ellos guardaron.
            var productoYaEnSeguimiento = EstaEnSeguimiento<Producto>(unidad.ProductoId);
            var producto = await _context.Productos.FirstAsync(p => p.Id == unidad.ProductoId);
            ProductoUnidadMovimiento? movimiento = null;

            try
            {
                producto.UpdatedAt = DateTime.UtcNow;
                await _context.SaveChangesAsync();

                movimiento = aplicar(unidad);
                _context.ProductoUnidadMovimientos.Add(movimiento);
                await _context.SaveChangesAsync();

                if (transaction != null)
                    await transaction.CommitAsync();

                return unidad;
            }
            catch (Exception ex) when (transaction != null && VentaConcurrencia.EsCarreraConOtraOperacion(ex))
            {
                // Con transacción del llamador (venta, reclamo) la excepción sigue tal cual: la traduce y revierte quien la abrió.
                await DescartarIntentoAsync(transaction, (producto, productoYaEnSeguimiento),
                    movimiento is null ? [] : [movimiento]);
                await SoltarOReleerAsync(unidad, unidadYaEnSeguimiento);
                _logger.LogWarning(ex,
                    "Unidad {ProductoUnidadId}: otra operación cambió el stock del producto {ProductoId} al mismo tiempo. No se cambió nada.",
                    productoUnidadId, unidad.ProductoId);
                throw new InvalidOperationException(MensajeStockCambiado);
            }
        }

        private async Task<IDbContextTransaction?> IniciarTransaccionSiHaceFaltaAsync() =>
            _context.Database.CurrentTransaction != null
                ? null
                : await _context.Database.BeginTransactionAsync();

        private bool EstaEnSeguimiento<T>(int id) where T : AuditableEntity =>
            _context.ChangeTracker.Entries<T>().Any(e => e.Entity.Id == id);

        /// <summary>
        /// Revierte la transacción propia y deja el contexto como antes del intento: suelta lo agregado y el producto (o lo relee si el
        /// llamador ya lo tenía en seguimiento), sin desvincular el resto.
        /// </summary>
        private async Task DescartarIntentoAsync(
            IDbContextTransaction transaction,
            (Producto Entidad, bool YaEnSeguimiento)? producto,
            IReadOnlyCollection<object> agregadas)
        {
            try { await transaction.RollbackAsync(); }
            catch (Exception ex) { _logger.LogWarning(ex, "Rollback fallido (la conexión pudo cerrarse)"); }
            try { await transaction.DisposeAsync(); }
            catch (Exception ex) { _logger.LogWarning(ex, "No se pudo liberar la transacción"); }

            foreach (var entidad in agregadas)
                Soltar(entidad);

            if (producto is { } p)
                await SoltarOReleerAsync(p.Entidad, p.YaEnSeguimiento);
        }

        private async Task SoltarOReleerAsync(object entidad, bool yaEnSeguimiento)
        {
            if (yaEnSeguimiento)
            {
                try
                {
                    await _context.Entry(entidad).ReloadAsync();
                    return;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "No se pudo releer {Entidad} después de descartar el intento", entidad.GetType().Name);
                }
            }

            Soltar(entidad);
        }

        private void Soltar(object entidad)
        {
            var entry = _context.Entry(entidad);
            if (entry.State != EntityState.Detached)
                entry.State = EntityState.Detached;
        }

        private static ProductoUnidadMovimiento CrearMovimiento(
            int productoUnidadId,
            EstadoUnidad estadoAnterior,
            EstadoUnidad estadoNuevo,
            string motivo,
            string? origenReferencia,
            string? usuario)
            => new()
            {
                ProductoUnidadId = productoUnidadId,
                EstadoAnterior = estadoAnterior,
                EstadoNuevo = estadoNuevo,
                Motivo = motivo,
                OrigenReferencia = origenReferencia,
                UsuarioResponsable = usuario,
                FechaCambio = DateTime.UtcNow
            };

        #endregion

        #region Generación de código interno

        /// <summary>
        /// Genera los siguientes <paramref name="cantidad"/> CodigoInternoUnidad del producto.
        /// Formato: {ProductoCodigo}-U-{NNNN}
        /// El correlativo se calcula sobre el total histórico (incluye soft-deleted)
        /// para garantizar que el código sea siempre creciente y no colisione con
        /// registros activos previos.
        /// </summary>
        private async Task<IReadOnlyList<string>> GenerarCodigosInternosAsync(int productoId, string productoCodigo, int cantidad)
        {
            var total = await _context.ProductoUnidades
                .IgnoreQueryFilters()
                .CountAsync(u => u.ProductoId == productoId);

            var baseCodigo = string.IsNullOrWhiteSpace(productoCodigo)
                ? productoId.ToString()
                : productoCodigo;

            return Enumerable.Range(total + 1, cantidad)
                .Select(secuencia => $"{baseCodigo}-U-{secuencia:D4}")
                .ToList();
        }

        #endregion
    }
}
