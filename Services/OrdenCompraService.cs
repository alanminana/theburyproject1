using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.CalidadDatos;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Services
{
    public class OrdenCompraService : IOrdenCompraService
    {
        #region Constructor y dependencias

        private readonly AppDbContext _context;
        private readonly ILogger<OrdenCompraService> _logger;
        private readonly IMovimientoStockService _movimientoStockService;
        private readonly ICurrentUserService _currentUserService;
        private readonly ISeguridadAuditoriaService? _auditoria;
        private readonly IRelojComercial _reloj;

        /// <summary>El mensaje de siempre cuando el guardado choca con la versión que tenía el formulario.</summary>
        private const string OrdenModificadaPorOtro = "La orden fue modificada por otro usuario. Recargá la página y volvé a intentar.";

        /// <summary>Por qué una orden no se recibe: el mismo texto en el servicio y en el GET de compatibilidad de Recepcionar.</summary>
        public const string NoSeRecibe = "Solo se reciben órdenes enviadas, confirmadas o en tránsito.";

        public OrdenCompraService(
            AppDbContext context,
            ILogger<OrdenCompraService> logger,
            IMovimientoStockService movimientoStockService,
            ICurrentUserService currentUserService,
            ISeguridadAuditoriaService? auditoria = null,
            IRelojComercial? reloj = null)
        {
            _context = context;
            _logger = logger;
            _movimientoStockService = movimientoStockService;
            _currentUserService = currentUserService;
            _auditoria = auditoria;
            _reloj = reloj ?? RelojComercial.Sistema;
        }

        #endregion

        #region CRUD

        public async Task<IEnumerable<OrdenCompra>> GetAllAsync()
        {
            return await _context.OrdenesCompra
                .AsNoTracking()
                .Where(o => !o.IsDeleted)
                .Include(o => o.Proveedor)
                .Include(o => o.Detalles.Where(d => !d.IsDeleted))
                    .ThenInclude(d => d.Producto)
                .AsSplitQuery()
                .OrderByDescending(o => o.FechaEmision)
                .ToListAsync();
        }

        public async Task<OrdenCompra?> GetByIdAsync(int id)
        {
            var orden = await _context.OrdenesCompra
                .Include(o => o.Proveedor)
                .Include(o => o.Detalles.Where(d => !d.IsDeleted))
                    .ThenInclude(d => d.Producto)
                        .ThenInclude(p => p!.Marca)
                .Include(o => o.Detalles.Where(d => !d.IsDeleted))
                    .ThenInclude(d => d.Producto)
                        .ThenInclude(p => p!.Categoria)
                .AsSplitQuery()
                .FirstOrDefaultAsync(o => o.Id == id && !o.IsDeleted);

            if (orden == null)
            {
                _logger.LogWarning("Orden {Id} NO encontrada", id);
                return null;
            }
            return orden;
        }

        /// <summary>
        /// B-5 (P-43): sin número (vacío o en blanco), el alta lo asigna al guardar, dentro de la transacción y serializada con las demás
        /// altas sin número (<see cref="OrdenCompraNumeracion.ReservarAsync"/>): dos personas a la vez ya no calculan el mismo. Con un número
        /// explícito (pruebas, semillas) se conserva el control de repetido de siempre.
        /// </summary>
        public async Task<OrdenCompra> CreateAsync(OrdenCompra ordenCompra)
        {
            var numeroAlGuardar = string.IsNullOrWhiteSpace(ordenCompra.Numero);
            if (!numeroAlGuardar && await NumeroOrdenExisteAsync(ordenCompra.Numero))
            {
                throw new InvalidOperationException($"Ya existe una orden con el número {ordenCompra.Numero}");
            }

            await ValidarProveedorYProductosAsync(ordenCompra, "crear");
            PrepararOrdenNueva(ordenCompra);

            await CalcularTotalesAsync(ordenCompra);
            ValidarDescuentoNoSuperaSubtotal(ordenCompra);

            await using var transaccion = _context.Database.CurrentTransaction == null ? await _context.Database.BeginTransactionAsync() : null;
            await BloquearProveedorVigenteAsync(ordenCompra.ProveedorId);
            await RestriccionesOperativas.ExigirProveedorActivoAsync(_context, ordenCompra.ProveedorId, "crearle una orden de compra");

            if (numeroAlGuardar)
            {
                await OrdenCompraNumeracion.ReservarAsync(_context);
                ordenCompra.Numero = await CalcularSiguienteNumeroAsync();
            }

            _context.OrdenesCompra.Add(ordenCompra);
            await _context.SaveChangesAsync();
            if (transaccion != null) await transaccion.CommitAsync();

            _logger.LogInformation("Orden de compra {Numero} creada exitosamente", ordenCompra.Numero);

            return ordenCompra;
        }

        /// <summary>
        /// COM-S-006 y D3: una orden nueva nace en Borrador o, si ya se la mandaron al proveedor (la casilla del formulario),
        /// Enviada. Los demás estados solo se alcanzan recorriendo el circuito: confirmarla, ponerla en tránsito, recibirla
        /// (Recepcionar ingresa el stock) o cancelarla. CantidadRecibida/FechaRecepcion no vienen del cliente.
        /// Además, cantidades, precios y descuento deben ser coherentes (un descuento negativo subiría el total).
        /// </summary>
        private static void PrepararOrdenNueva(OrdenCompra ordenCompra)
        {
            if (ordenCompra.Estado is not (EstadoOrdenCompra.Borrador or EstadoOrdenCompra.Enviada))
            {
                throw new InvalidOperationException(
                    "Una orden nueva se crea como Borrador o, si ya se la mandaste al proveedor, como Enviada. Los demás estados se alcanzan desde la ficha de la orden.");
            }

            ordenCompra.FechaRecepcion = null;
            foreach (var detalle in ordenCompra.Detalles ?? new List<OrdenCompraDetalle>())
                detalle.CantidadRecibida = 0;

            ValidarImportes(ordenCompra);
        }

        private static void ValidarImportes(OrdenCompra ordenCompra)
        {
            foreach (var detalle in ordenCompra.Detalles ?? new List<OrdenCompraDetalle>())
            {
                if (detalle.Cantidad <= 0)
                    throw new InvalidOperationException("La cantidad de cada producto debe ser mayor a cero.");
                if (detalle.PrecioUnitario < 0)
                    throw new InvalidOperationException("El precio unitario no puede ser negativo.");
            }

            if (ordenCompra.Descuento < 0)
                throw new InvalidOperationException("El descuento no puede ser negativo.");
        }

        private static void ValidarDescuentoNoSuperaSubtotal(OrdenCompra ordenCompra)
        {
            if (ordenCompra.Descuento > ordenCompra.Subtotal)
                throw new InvalidOperationException("El descuento no puede superar el subtotal de la orden.");
        }

        private async Task ValidarProveedorYProductosAsync(OrdenCompra ordenCompra, string accion)
        {
            var proveedor = await _context.Proveedores
                .Include(p => p.ProveedorProductos)
                .FirstOrDefaultAsync(p => p.Id == ordenCompra.ProveedorId && !p.IsDeleted);

            if (proveedor == null)
            {
                throw new InvalidOperationException("El proveedor especificado no existe");
            }

            if (proveedor.ProveedorProductos.Any())
            {
                var productosAsociadosIds = proveedor.ProveedorProductos
                    .Select(pp => pp.ProductoId)
                    .ToHashSet();

                var detalleIds = (ordenCompra.Detalles ?? new List<OrdenCompraDetalle>())
                    .Select(d => d.ProductoId)
                    .Distinct()
                    .ToList();

                var productosNoAsociadosIds = detalleIds
                    .Where(id => !productosAsociadosIds.Contains(id))
                    .ToList();

                if (productosNoAsociadosIds.Any())
                {
                    var nombres = await _context.Productos
                        .AsNoTracking()
                        .Where(p => productosNoAsociadosIds.Contains(p.Id) && !p.IsDeleted)
                        .Select(p => new { p.Id, p.Nombre })
                        .ToListAsync();

                    var nombresPorId = nombres
                        .GroupBy(x => x.Id)
                        .ToDictionary(g => g.Key, g => g.First().Nombre);

                    var productosNoAsociados = productosNoAsociadosIds
                        .Select(id => nombresPorId.TryGetValue(id, out var nombre) ? nombre : $"ID {id}")
                        .ToList();

                    throw new InvalidOperationException(
                        $"No se puede {accion} la orden. Productos no asociados al proveedor '{proveedor.RazonSocial}': {string.Join(", ", productosNoAsociados)}.");
                }
            }
        }

        /// <summary>
        /// La baja del proveedor se decide bajo este mismo lock (<see cref="ProveedorService.DeleteAsync"/>): sin él, la orden podía quedar sobre un
        /// proveedor dado de baja. Alcanza con el proveedor que la orden va a tener: al que deja solo se le quita una referencia. Se toma
        /// después de las demás lecturas porque la edición del proveedor escribe sus productos asociados antes que su fila: leerlos con el lock
        /// tomado era un interbloqueo.
        /// </summary>
        private async Task BloquearProveedorVigenteAsync(int proveedorId)
        {
            await ProveedorConcurrencia.BloquearAsync(_context, proveedorId);
            if (!await _context.Proveedores.AnyAsync(p => p.Id == proveedorId && !p.IsDeleted))
                throw new InvalidOperationException("El proveedor especificado no existe");
        }

        /// <summary>
        /// P11-A (decisión del propietario): una orden con un cheque o un comprobante del proveedor (factura o nota) sin anular no cambia de
        /// proveedor; quedaría un cheque o una factura de un proveedor sobre la orden de otro, el par que sus altas ya rechazan. Se decide con
        /// los dos proveedores bloqueados, siempre en orden de Id (dos órdenes que los intercambian no se interbloquean): el cheque y el
        /// comprobante se guardan con el candado de su proveedor, así que uno en vuelo se ve acá o, si llega después, ve la orden ya movida.
        /// </summary>
        private async Task ValidarCambioDeProveedorAsync(int ordenId, int proveedorActualId, int proveedorNuevoId)
        {
            foreach (var id in new[] { proveedorActualId, proveedorNuevoId }.Order())
                await ProveedorConcurrencia.BloquearAsync(_context, id);

            if (await _context.Cheques.AnyAsync(c => c.OrdenCompraId == ordenId && !c.IsDeleted && c.Estado != EstadoCheque.Anulado))
                throw new InvalidOperationException(
                    "No se puede cambiar el proveedor: la orden tiene cheques sin anular. Anulalos antes de cambiarlo.");

            if (await _context.ComprobantesProveedor.AnyAsync(c => c.OrdenCompraId == ordenId && !c.IsDeleted && c.Estado != EstadoComprobanteProveedor.Anulado))
                throw new InvalidOperationException(
                    "No se puede cambiar el proveedor: la orden tiene facturas o notas del proveedor sin anular. Anulalas antes de cambiarlo.");
        }

        public async Task<OrdenCompra> UpdateAsync(OrdenCompra ordenCompra)
        {
            if (ordenCompra.RowVersion == null || ordenCompra.RowVersion.Length == 0)
                throw new InvalidOperationException("Falta información de concurrencia (RowVersion). Recargá la orden e intentá nuevamente.");

            var ordenExistente = await GetByIdAsync(ordenCompra.Id);
            if (ordenExistente == null)
            {
                throw new InvalidOperationException("La orden de compra no existe");
            }

            if (ordenExistente.Estado != EstadoOrdenCompra.Borrador && ordenExistente.Estado != EstadoOrdenCompra.Enviada)
            {
                throw new InvalidOperationException("Solo se pueden editar órdenes en estado Borrador o Enviada");
            }

            if (ordenCompra.Detalles == null || ordenCompra.Detalles.Count == 0)
            {
                throw new InvalidOperationException("Debe agregar al menos un producto a la orden");
            }

            // B-10 (P-45): una línea con Id es una línea de ESTA orden. Con el Id de otra orden (o de una línea ya quitada) entraba como
            // línea nueva arrastrando un Id ajeno; se rechaza antes de tocar nada.
            var lineasDeLaOrden = (ordenExistente.Detalles ?? new List<OrdenCompraDetalle>()).Select(d => d.Id).ToHashSet();
            if (ordenCompra.Detalles.Any(d => d.Id != 0 && !lineasDeLaOrden.Contains(d.Id)))
            {
                throw new InvalidOperationException(
                    "Una de las líneas no pertenece a esta orden. Recargá la página y volvé a intentar.");
            }

            // B-5: el número lo asigna el alta; una edición que no lo trae conserva el que tiene.
            if (string.IsNullOrWhiteSpace(ordenCompra.Numero))
                ordenCompra.Numero = ordenExistente.Numero;

            _context.Entry(ordenExistente).Property(o => o.RowVersion).OriginalValue = ordenCompra.RowVersion;

            if (await NumeroOrdenExisteAsync(ordenCompra.Numero, ordenCompra.Id))
            {
                throw new InvalidOperationException($"Ya existe otra orden con el número {ordenCompra.Numero}");
            }

            await ValidarProveedorYProductosAsync(ordenCompra, "guardar");
            ValidarImportes(ordenCompra);
            await CalcularTotalesAsync(ordenCompra);
            ValidarDescuentoNoSuperaSubtotal(ordenCompra);

            await using var transaccion = _context.Database.CurrentTransaction == null ? await _context.Database.BeginTransactionAsync() : null;
            if (ordenExistente.ProveedorId != ordenCompra.ProveedorId)
                await ValidarCambioDeProveedorAsync(ordenCompra.Id, ordenExistente.ProveedorId, ordenCompra.ProveedorId);
            await BloquearProveedorVigenteAsync(ordenCompra.ProveedorId);
            // Una orden que ya era de este proveedor se sigue editando aunque esté inactivo; pasarla a uno inactivo, no.
            if (ordenExistente.ProveedorId != ordenCompra.ProveedorId)
                await RestriccionesOperativas.ExigirProveedorActivoAsync(_context, ordenCompra.ProveedorId, "pasarle esta orden de compra");

            ordenExistente.Numero = ordenCompra.Numero;
            ordenExistente.ProveedorId = ordenCompra.ProveedorId;
            ordenExistente.FechaEmision = ordenCompra.FechaEmision;
            ordenExistente.FechaEntregaEstimada = ordenCompra.FechaEntregaEstimada;
            ordenExistente.Subtotal = ordenCompra.Subtotal;
            ordenExistente.Descuento = ordenCompra.Descuento;
            ordenExistente.Iva = ordenCompra.Iva;
            ordenExistente.Total = ordenCompra.Total;
            ordenExistente.Observaciones = ordenCompra.Observaciones;

            var existingDetalles = ordenExistente.Detalles ?? new List<OrdenCompraDetalle>();

            var detallesAEliminar = existingDetalles
                .Where(d => !ordenCompra.Detalles.Any(nd => nd.Id == d.Id))
                .ToList();

            foreach (var detalle in detallesAEliminar)
            {
                detalle.IsDeleted = true;
            }

            foreach (var detalleNuevo in ordenCompra.Detalles)
            {
                var detalleExistente = existingDetalles.FirstOrDefault(d => d.Id == detalleNuevo.Id);
                if (detalleExistente != null)
                {
                    detalleExistente.ProductoId = detalleNuevo.ProductoId;
                    detalleExistente.Cantidad = detalleNuevo.Cantidad;
                    detalleExistente.PrecioUnitario = detalleNuevo.PrecioUnitario;
                    detalleExistente.Subtotal = detalleNuevo.Subtotal;
                    detalleExistente.PorcentajeIVA = detalleNuevo.PorcentajeIVA;
                    detalleExistente.IvaImporte = detalleNuevo.IvaImporte;
                }
                else
                {
                    detalleNuevo.OrdenCompraId = ordenExistente.Id;
                    detalleNuevo.CantidadRecibida = 0;   // COM-S-006: la recepción no se declara al editar
                    (ordenExistente.Detalles ??= new List<OrdenCompraDetalle>())
                        .Add(detalleNuevo);
                }
            }

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                throw new InvalidOperationException(OrdenModificadaPorOtro);
            }
            if (transaccion != null) await transaccion.CommitAsync();
            _logger.LogInformation("Orden de compra {Numero} actualizada exitosamente", ordenCompra.Numero);
            return ordenExistente;
        }

        /// <summary>
        /// B-2 (P-41): se elimina solo un borrador, lo mismo que ofrece la pantalla, y sin facturas ni notas del proveedor vigentes
        /// vinculadas: la factura quedaba apuntando a una orden eliminada y su número quedaba libre para otra. Lo que ya se mandó al
        /// proveedor se cancela; lo recibido o cancelado queda en el historial.
        /// </summary>
        public async Task<bool> DeleteAsync(int id)
        {
            var orden = await GetByIdAsync(id);
            if (orden == null) return false;

            if (orden.Estado != EstadoOrdenCompra.Borrador)
            {
                var queHacer = OrdenCompraTransiciones.EsValida(orden.Estado, EstadoOrdenCompra.Cancelada)
                    ? "Si ya no la vas a usar, cancelala."
                    : "Queda en el historial.";
                throw new InvalidOperationException(
                    $"La orden {orden.Numero} está {OrdenCompraUiHelper.EstadoNombre(orden.Estado)}: solo se eliminan las órdenes en Borrador. {queHacer}");
            }

            // H9-M6: una orden cancelada con recepción parcial conserva el stock ya ingresado y sus movimientos de Kardex
            // ("Orden de Compra OC-...") apuntan a su número. Eliminarla liberaría el número (índice único filtrado por
            // IsDeleted) y una orden nueva lo reutilizaría, dejando ambigua la referencia del Kardex.
            if ((orden.Detalles ?? new List<OrdenCompraDetalle>()).Any(d => d.CantidadRecibida > 0)
                || await _context.MovimientosStock.AnyAsync(m => m.OrdenCompraId == id && !m.IsDeleted))
            {
                throw new InvalidOperationException(
                    "No se puede eliminar una orden con mercadería ya recepcionada: el stock ingresado y el Kardex referencian su número. Dejala como Cancelada.");
            }

            // Mismo candado que toman el cheque y el comprobante del proveedor al guardarse: sin él, uno en vuelo quedaba vigente sobre
            // la orden eliminada. Por eso los dos se leen acá, con el candado tomado.
            await using var transaccion = _context.Database.CurrentTransaction == null ? await _context.Database.BeginTransactionAsync() : null;
            await ProveedorConcurrencia.BloquearAsync(_context, orden.ProveedorId);
            if (await _context.Cheques.AnyAsync(c => c.OrdenCompraId == id && !c.IsDeleted))
            {
                throw new InvalidOperationException("No se puede eliminar una orden con cheques asociados");
            }

            if (await _context.ComprobantesProveedor.AnyAsync(c => c.OrdenCompraId == id && !c.IsDeleted && c.Estado != EstadoComprobanteProveedor.Anulado))
            {
                throw new InvalidOperationException(
                    $"No se puede eliminar la orden {orden.Numero}: tiene facturas o notas del proveedor sin anular. Anulalas primero o, si no corresponde anularlas, cancelá la orden.");
            }

            orden.IsDeleted = true;
            foreach (var detalle in (orden.Detalles ?? new List<OrdenCompraDetalle>()))
                detalle.IsDeleted = true;
            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                // La orden cambió (por ejemplo, la enviaron) entre la lectura y el guardado: lo que se validó ya no vale.
                throw new InvalidOperationException(OrdenModificadaPorOtro);
            }
            if (transaccion != null) await transaccion.CommitAsync();
            _logger.LogInformation("Orden de compra {Id} eliminada exitosamente", id);
            return true;
        }

        #endregion

        #region Búsqueda

        /// <summary>Órdenes por página del listado (D8: de a 25, como Cuentas por pagar).</summary>
        public const int TamanoPaginaListado = 25;

        public async Task<OrdenesCompraPagina> SearchAsync(OrdenCompraFilterViewModel? filtro = null)
        {
            filtro ??= new OrdenCompraFilterViewModel();
            var query = _context.OrdenesCompra.AsNoTracking().Where(o => !o.IsDeleted);

            var searchTerm = filtro.SearchTerm?.Trim();
            if (!string.IsNullOrEmpty(searchTerm))
            {
                query = query.Where(o =>
                    o.Numero.Contains(searchTerm) ||
                    (o.Proveedor != null && o.Proveedor.RazonSocial.Contains(searchTerm)) ||
                    (o.Proveedor != null && o.Proveedor.NombreFantasia != null && o.Proveedor.NombreFantasia.Contains(searchTerm)) ||
                    (o.Observaciones != null && o.Observaciones.Contains(searchTerm)));
            }

            if (filtro.MarcaId is { } marcaId)
                query = query.Where(o => o.Detalles.Any(d => !d.IsDeleted && d.Producto != null && d.Producto.MarcaId == marcaId));

            var productoTerm = filtro.ProductoTerm?.Trim();
            if (!string.IsNullOrEmpty(productoTerm))
            {
                query = query.Where(o => o.Detalles.Any(d => !d.IsDeleted && d.Producto != null &&
                    (d.Producto.Nombre.Contains(productoTerm) || d.Producto.Codigo.Contains(productoTerm))));
            }

            if (filtro.ProveedorId is { } proveedorId)
                query = query.Where(o => o.ProveedorId == proveedorId);

            if (filtro.FechaDesde is { } fechaDesde)
                query = query.Where(o => o.FechaEmision >= fechaDesde);

            if (filtro.FechaHasta is { } fechaHasta)
                query = query.Where(o => o.FechaEmision <= fechaHasta);

            // Entrega vencida: espera mercadería y su fecha estimada ya pasó (mismo criterio que la marca de la fila).
            if (filtro.SoloVencidas)
            {
                var hoy = RelojComercial.Sistema.InicioDiaComercial;
                query = query.Where(o => EsperandoMercaderia.Contains(o.Estado)
                    && o.FechaEntregaEstimada != null && o.FechaEntregaEstimada < hoy);
            }

            // Los conteos de los filtros rápidos llevan los demás filtros, pero no el estado.
            var porEstado = await query.GroupBy(o => o.Estado)
                .Select(g => new { Estado = g.Key, Cantidad = g.Count() })
                .ToDictionaryAsync(x => x.Estado, x => x.Cantidad);
            int Contar(params EstadoOrdenCompra[] estados) => estados.Sum(e => porEstado.GetValueOrDefault(e));
            var conteos = new ConteosOrdenesCompra(
                Todas: porEstado.Values.Sum(),
                PorEnviar: Contar(EstadoOrdenCompra.Borrador),
                Esperando: Contar(EsperandoMercaderia),
                Recibidas: Contar(EstadoOrdenCompra.Recibida),
                Canceladas: Contar(EstadoOrdenCompra.Cancelada),
                ParaFacturar: await ParaFacturar(query).CountAsync());

            query = filtro.Vista switch
            {
                VistaOrdenesCompra.PorEnviar => query.Where(o => o.Estado == EstadoOrdenCompra.Borrador),
                VistaOrdenesCompra.Esperando => query.Where(o => EsperandoMercaderia.Contains(o.Estado)),
                VistaOrdenesCompra.Recibidas => query.Where(o => o.Estado == EstadoOrdenCompra.Recibida),
                VistaOrdenesCompra.Canceladas => query.Where(o => o.Estado == EstadoOrdenCompra.Cancelada),
                VistaOrdenesCompra.ParaFacturar => ParaFacturar(query),
                _ => query
            };

            if (filtro.Estado is { } estado)
                query = query.Where(o => o.Estado == estado);

            var total = await query.CountAsync();
            // D2: sin las canceladas, sobre todo lo filtrado. Los importes se suman acá: Sqlite (pruebas) no suma decimales en la consulta.
            var importes = await query.Where(o => o.Estado != EstadoOrdenCompra.Cancelada).Select(o => o.Total).ToListAsync();

            var paginas = Math.Max(1, (int)Math.Ceiling(total / (double)TamanoPaginaListado));
            var pagina = Math.Clamp(filtro.PageNumber, 1, paginas);

            var desc = string.Equals(filtro.OrderDirection, "desc", StringComparison.OrdinalIgnoreCase);
            IOrderedQueryable<OrdenCompra> ordenada = filtro.OrderBy?.ToLowerInvariant() switch
            {
                "numero" => desc ? query.OrderByDescending(o => o.Numero) : query.OrderBy(o => o.Numero),
                "proveedor" => desc ? query.OrderByDescending(o => o.Proveedor.RazonSocial) : query.OrderBy(o => o.Proveedor.RazonSocial),
                "fechaemision" => desc ? query.OrderByDescending(o => o.FechaEmision) : query.OrderBy(o => o.FechaEmision),
                "estado" => desc ? query.OrderByDescending(o => o.Estado) : query.OrderBy(o => o.Estado),
                "total" => desc ? query.OrderByDescending(o => o.Total) : query.OrderBy(o => o.Total),
                _ => query.OrderByDescending(o => o.FechaEmision)
            };

            var items = await ordenada.ThenByDescending(o => o.Id)
                .Skip((pagina - 1) * TamanoPaginaListado).Take(TamanoPaginaListado)
                .Include(o => o.Proveedor)
                .Include(o => o.Detalles.Where(d => !d.IsDeleted))
                    .ThenInclude(d => d.Producto)
                        .ThenInclude(p => p!.Marca)
                .AsSplitQuery()
                .ToListAsync();

            return new OrdenesCompraPagina(items, total, pagina, TamanoPaginaListado, importes.Sum(), conteos);
        }

        /// <summary>Esperan la mercadería: el filtro rápido «Esperando mercadería» y la entrega vencida.</summary>
        private static readonly EstadoOrdenCompra[] EsperandoMercaderia =
            [EstadoOrdenCompra.Enviada, EstadoOrdenCompra.Confirmada, EstadoOrdenCompra.EnTransito];

        /// <summary>
        /// «Para facturar» (OC-01, OC-05): ya llegó mercadería, toda (Recibida) o una parte (espera el resto con unidades recibidas), y la
        /// orden no tiene ningún comprobante vigente en Cuentas por pagar. Las canceladas no: no se les carga la factura desde la orden.
        /// </summary>
        private IQueryable<OrdenCompra> ParaFacturar(IQueryable<OrdenCompra> query)
        {
            var comprobantes = ComprobantesVigentes();
            return query.Where(o =>
                (o.Estado == EstadoOrdenCompra.Recibida
                 || (EsperandoMercaderia.Contains(o.Estado) && o.Detalles.Any(d => !d.IsDeleted && d.CantidadRecibida > 0)))
                && !comprobantes.Any(c => c.OrdenCompraId == o.Id));
        }

        public async Task<IEnumerable<OrdenCompra>> GetByProveedorIdAsync(int proveedorId)
        {
            return await _context.OrdenesCompra
                .AsNoTracking()
                .Include(o => o.Detalles.Where(d => !d.IsDeleted))
                .Where(o => o.ProveedorId == proveedorId && !o.IsDeleted)
                .OrderByDescending(o => o.FechaEmision)
                .ToListAsync();
        }

        #endregion

        #region Operaciones

        /// <summary>
        /// B-10 (P-45): con <paramref name="rowVersion"/> (la versión que tenía la pantalla), el cambio se rechaza si la orden cambió desde
        /// entonces, como la edición y la recepción: un formulario viejo ya no cancela ni avanza una orden que otro acaba de tocar. Sin
        /// versión, como antes.
        /// </summary>
        public async Task<bool> CambiarEstadoAsync(int id, EstadoOrdenCompra nuevoEstado, byte[]? rowVersion = null)
        {
            var orden = await _context.OrdenesCompra.Include(o => o.Detalles).FirstOrDefaultAsync(o => o.Id == id && !o.IsDeleted);
            if (orden == null) return false;

            if (rowVersion is { Length: > 0 })
            {
                // Antes que la transición: con la pantalla vieja, «no se puede pasar de Enviada a Enviada» no dice qué pasó.
                if (!rowVersion.AsSpan().SequenceEqual(orden.RowVersion))
                    throw new InvalidOperationException(OrdenModificadaPorOtro);
                // Y lo que cambie entre esta lectura y el guardado lo frena el UPDATE.
                _context.Entry(orden).Property(o => o.RowVersion).OriginalValue = rowVersion;
            }

            if (!OrdenCompraTransiciones.EsValida(orden.Estado, nuevoEstado))
            {
                throw new InvalidOperationException(
                    $"No se puede pasar una orden de {OrdenCompraUiHelper.EstadoNombre(orden.Estado)} a {OrdenCompraUiHelper.EstadoNombre(nuevoEstado)}. Los estados solo avanzan.");
            }

            // Una orden pasa a Recibida registrando la recepción (RecepcionarAsync): es lo que ingresa el stock y deja
            // CantidadRecibida/FechaRecepcion coherentes. Marcarla Recibida desde acá la daba por recibida SIN stock.
            if (nuevoEstado == EstadoOrdenCompra.Recibida)
            {
                throw new InvalidOperationException(
                    "Una orden pasa a Recibida registrando la recepción de la mercadería (Recepcionar): eso es lo que ingresa el stock.");
            }

            var estadoPrevio = orden.Estado;
            orden.Estado = nuevoEstado;

            // H9-M6: cancelar no revierte la mercadería ya recepcionada (el stock y el Kardex quedan; devolver al proveedor es
            // otro circuito). Se deja constancia en la auditoría, en la misma operación que el cambio de estado.
            if (nuevoEstado == EstadoOrdenCompra.Cancelada)
            {
                var detalles = (orden.Detalles ?? new List<OrdenCompraDetalle>()).Where(d => !d.IsDeleted).ToList();
                var solicitadas = detalles.Sum(d => d.Cantidad);
                var recibidas = detalles.Sum(d => Math.Min(d.CantidadRecibida, d.Cantidad));
                _auditoria?.AgregarEvento("Compras", "CancelarOrdenCompra", $"OrdenCompra:{orden.Id}",
                    $"Numero={orden.Numero}; EstadoPrevio={estadoPrevio}; Recibido={recibidas}/{solicitadas}; " +
                    (recibidas > 0
                        ? $"Pendiente cancelado={solicitadas - recibidas}; stock ingresado conservado (sin reversión)"
                        : "sin mercadería recepcionada"));
            }

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                throw new InvalidOperationException(OrdenModificadaPorOtro);
            }
            _logger.LogInformation("Estado de orden {Id} cambiado a {Estado}", id, nuevoEstado);
            return true;
        }

        public async Task<bool> NumeroOrdenExisteAsync(string numero, int? excludeId = null)
        {
            return await _context.OrdenesCompra
                .AnyAsync(o =>
                    o.Numero == numero &&
                    !o.IsDeleted &&
                    (excludeId == null || o.Id != excludeId.Value));
        }

        /// <summary>
        /// El número que tendría hoy la próxima orden. Solo orienta: el alta sin número lo vuelve a calcular al guardar
        /// (<see cref="CreateAsync"/>), que es el que vale.
        /// </summary>
        public Task<string> GenerarNumeroOrdenAsync() => CalcularSiguienteNumeroAsync();

        /// <summary>
        /// «{prefijo}-{año}-{NNNN}» con el año de la fecha comercial y el mayor sufijo numérico del prefijo y el año más uno
        /// (<see cref="OrdenCompraNumeracion"/>). Los números se traen y se comparan acá: ordenados como texto en la base, «…-10000»
        /// quedaba antes que «…-9999».
        /// </summary>
        private async Task<string> CalcularSiguienteNumeroAsync()
        {
            var prefijo = await PrefijosNumeracion.ObtenerAsync(_context, TipoPrefijoNumeracion.OrdenCompra);
            var raiz = OrdenCompraNumeracion.Raiz(prefijo, _reloj.HoyComercial);

            var numeros = await _context.OrdenesCompra
                .AsNoTracking()
                .Where(o => o.Numero.StartsWith(raiz) && !o.IsDeleted)
                .Select(o => o.Numero)
                .ToListAsync();

            return OrdenCompraNumeracion.Siguiente(raiz, numeros);
        }

        public async Task<OrdenCompra> RecepcionarAsync(int ordenId, byte[] rowVersion, List<RecepcionDetalleViewModel> detallesRecepcion)
        {
            await using var precios = await Moneda.MonedaBloqueo.AsegurarPreciosAsync(_context);

            var orden = await GetByIdAsync(ordenId);
            if (orden == null)
                throw new InvalidOperationException("Orden no encontrada");

            if (rowVersion == null || rowVersion.Length == 0)
                throw new InvalidOperationException("Falta información de concurrencia (RowVersion). Recargá la orden e intentá nuevamente.");

            _context.Entry(orden).Property(o => o.RowVersion).OriginalValue = rowVersion;

            // A-2: se recibe desde Enviada, Confirmada o En tránsito, el mismo circuito que ofrece la pantalla (OrdenCompraTransiciones).
            if (!OrdenCompraTransiciones.EsValida(orden.Estado, EstadoOrdenCompra.Recibida))
            {
                throw new InvalidOperationException(NoSeRecibe);
            }

            var usuario = _currentUserService.GetUsername();

            await using var transaction = await _context.Database.BeginTransactionAsync();

            var entradas = new List<(int productoId, decimal cantidad, string? referencia)>();
            var costos = new List<MovimientoStockCostoLinea>();
            var referencia = $"Orden de Compra {orden.Numero}";

            foreach (var recepcion in detallesRecepcion)
            {
                if (recepcion.CantidadARecepcionar <= 0) continue;

                var detalle = orden.Detalles?.FirstOrDefault(d => d.Id == recepcion.DetalleId);
                if (detalle == null) continue;

                int cantidadSolicitada = detalle.Cantidad;
                int cantidadRecibidaActual = detalle.CantidadRecibida;

                int totalRecibido = cantidadRecibidaActual + recepcion.CantidadARecepcionar;

                if (totalRecibido > cantidadSolicitada)
                {
                    throw new InvalidOperationException(
                        $"No se puede recepcionar más de lo solicitado para {detalle.Producto?.Nombre ?? "producto"}"
                    );
                }

                detalle.CantidadRecibida = totalRecibido;

                // Stock + movimiento centralizado (batch, respeta auditoría, validaciones y transacción)
                entradas.Add((detalle.ProductoId, recepcion.CantidadARecepcionar, referencia));
                costos.Add(new MovimientoStockCostoLinea(
                    detalle.ProductoId,
                    recepcion.CantidadARecepcionar,
                    referencia,
                    detalle.PrecioUnitario,
                    "OrdenCompraDetalle"));

            }

            // Nada que ingresar: no es una recepcion (antes una llamada vacia cerraba la orden como Recibida).
            if (entradas.Count == 0)
            {
                throw new InvalidOperationException("Indique al menos una cantidad a recepcionar.");
            }

            // La orden se cierra solo si TODAS sus lineas quedaron completas (no solo las que se recibieron ahora): recibir
            // por completo un producto y dejar otro en cero no puede dar la orden por recibida.
            var todosRecibidos = orden.Detalles != null && orden.Detalles.Count > 0
                && orden.Detalles.All(d => d.CantidadRecibida >= d.Cantidad);

            // H3-Q1: una recepcion parcial sobre una orden que ya esta EnTransito solo modifica las lineas, no la cabecera:
            // el RowVersion de la orden no cambiaba y el mismo formulario reenviado (doble envio, pestana vieja) volvia a
            // ingresar la mercaderia. Tocar la cabecera fuerza el UPDATE con su RowVersion original: un formulario viejo
            // choca (la orden ya fue modificada) y cada recepcion avanza el token que ve el siguiente formulario.
            orden.UpdatedAt = DateTime.UtcNow;
            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                throw new InvalidOperationException(OrdenModificadaPorOtro);
            }

            await _movimientoStockService.RegistrarEntradasAsync(
                entradas,
                "Recepción de mercadería",
                usuario,
                ordenCompraId: orden.Id,
                costos: costos);

            if (todosRecibidos)
            {
                orden.Estado = EstadoOrdenCompra.Recibida;
                orden.FechaRecepcion = DateTime.UtcNow;
            }
            else if (orden.Estado is EstadoOrdenCompra.Enviada or EstadoOrdenCompra.Confirmada)
            {
                // Llegó una parte: la orden espera el resto En tránsito, venga de Enviada (A-2) o de Confirmada.
                orden.Estado = EstadoOrdenCompra.EnTransito;
            }

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                throw new InvalidOperationException(OrdenModificadaPorOtro);
            }
            await transaction.CommitAsync();
            return orden;
        }

        public async Task<IReadOnlyList<ComprobanteDeOrdenCompra>> ObtenerComprobantesAsync(IReadOnlyCollection<int> ordenIds)
        {
            if (ordenIds.Count == 0) return [];
            var ids = ordenIds.Distinct().ToList();
            return await ComprobantesVigentes()
                .Where(c => c.OrdenCompraId != null && ids.Contains(c.OrdenCompraId.Value))
                .OrderBy(c => c.FechaEmision).ThenBy(c => c.Id)
                .Select(c => new ComprobanteDeOrdenCompra(c.Id, c.OrdenCompraId!.Value, c.ProveedorId, c.Tipo, c.NumeroComprobante,
                    c.FechaEmision, c.ImporteTotal, c.SaldoPendiente, c.Estado))
                .ToListAsync();
        }

        /// <summary>Los comprobantes que cuentan para una orden: ni anulados ni borrados (el mismo criterio del filtro «Para facturar»).</summary>
        private IQueryable<ComprobanteProveedor> ComprobantesVigentes() => _context.ComprobantesProveedor.AsNoTracking()
            .Where(c => !c.IsDeleted && c.Estado != EstadoComprobanteProveedor.Anulado);

        #endregion

        #region Cálculos

        public async Task<decimal> CalcularTotalOrdenAsync(int ordenId)
        {
            var orden = await GetByIdAsync(ordenId);
            return orden?.Total ?? 0;
        }

        /// <summary>
        /// Los precios unitarios de compra se ingresan CON IVA incluido. El total es
        /// Subtotal - Descuento (el IVA nunca se vuelve a sumar) y el IVA se desglosa
        /// por línea con la alícuota vigente de cada producto (snapshot histórico),
        /// calculado por diferencia para que neto + IVA = total.
        /// </summary>
        private async Task CalcularTotalesAsync(OrdenCompra ordenCompra)
        {
            var detalles = ordenCompra.Detalles ?? new List<OrdenCompraDetalle>();

            foreach (var detalle in detalles)
            {
                detalle.Subtotal = detalle.Cantidad * detalle.PrecioUnitario;
            }

            ordenCompra.Subtotal = detalles.Sum(d => d.Subtotal);

            // VALID-L4: una cantidad absurda (p. ej. int.MaxValue) producía una orden de billones; el subtotal respeta
            // el mismo tope de monto del ERP que el resto de los importes.
            if (ordenCompra.Subtotal > Validation.MontoArgentinoAttribute.Maximo)
            {
                throw new InvalidOperationException(
                    $"El subtotal de la orden no puede superar ${Validation.MontoArgentinoAttribute.Maximo:N0}. Revise cantidades y precios.");
            }

            var total = Math.Max(0m, ordenCompra.Subtotal - ordenCompra.Descuento);
            ordenCompra.Total = total;

            var productoIds = detalles.Select(d => d.ProductoId).Distinct().ToList();
            var productos = await _context.Productos
                .AsNoTracking()
                .Include(p => p.AlicuotaIVA)
                .Include(p => p.Categoria)
                    .ThenInclude(c => c.AlicuotaIVA)
                .Where(p => productoIds.Contains(p.Id))
                .ToListAsync();

            var porcentajePorProducto = productos.ToDictionary(
                p => p.Id,
                ProductoIvaResolver.ResolverPorcentajeIVAProducto);

            // El descuento de cabecera se prorratea entre líneas para el desglose.
            var factorDescuento = ordenCompra.Subtotal > 0 ? total / ordenCompra.Subtotal : 0m;

            foreach (var detalle in detalles)
            {
                detalle.PorcentajeIVA = porcentajePorProducto.TryGetValue(detalle.ProductoId, out var porcentaje)
                    ? porcentaje
                    : ProductoIvaResolver.PorcentajeDefault;

                var subtotalConDescuento = Math.Round(detalle.Subtotal * factorDescuento, 2, MidpointRounding.AwayFromZero);
                detalle.IvaImporte = PrecioIvaCalculator.CalcularIvaIncluido(subtotalConDescuento, detalle.PorcentajeIVA);
            }

            ordenCompra.Iva = detalles.Sum(d => d.IvaImporte);
        }

        #endregion
    }
}
