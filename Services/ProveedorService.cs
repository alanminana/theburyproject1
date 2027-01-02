// ProveedorService.cs
using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Services
{
    public class ProveedorService : IProveedorService
    {
        #region Constructor y dependencias

        private readonly AppDbContext _context;
        private readonly ILogger<ProveedorService> _logger;
        private readonly ISeguridadAuditoriaService? _auditoria;

        public ProveedorService(AppDbContext context, ILogger<ProveedorService> logger, ISeguridadAuditoriaService? auditoria = null)
        {
            _context = context;
            _logger = logger;
            _auditoria = auditoria;
        }

        #endregion

        #region CRUD

        public async Task<IEnumerable<Proveedor>> GetAllAsync()
        {
            try
            {
                return await _context.Proveedores
                    .Where(p => !p.IsDeleted)
                    .AsNoTracking()
                    .AsSplitQuery()
                    .Include(p => p.ProveedorProductos.Where(pp =>
                        !pp.IsDeleted &&
                        pp.Producto != null &&
                        !pp.Producto.IsDeleted))
                        .ThenInclude(pp => pp.Producto)
                    .Include(p => p.ProveedorMarcas)
                        .ThenInclude(pm => pm.Marca)
                    .Include(p => p.ProveedorCategorias)
                        .ThenInclude(pc => pc.Categoria)
                    // Necesario para los campos calculados del ProveedorViewModel (AutoMapperProfile)
                    .Include(p => p.OrdenesCompra.Where(o => !o.IsDeleted))
                    .Include(p => p.Cheques.Where(c => !c.IsDeleted))
                    .OrderBy(p => p.RazonSocial)
                    .ToListAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener todos los proveedores");
                throw;
            }
        }

        public async Task<Proveedor?> GetByIdAsync(int id)
        {
            try
            {
                return await _context.Proveedores
                    .AsNoTracking()
                    .AsSplitQuery()
                    .Include(p => p.ProveedorProductos.Where(pp =>
                        !pp.IsDeleted &&
                        pp.Producto != null &&
                        !pp.Producto.IsDeleted))
                        .ThenInclude(pp => pp.Producto)
                    .Include(p => p.ProveedorMarcas)
                        .ThenInclude(pm => pm.Marca)
                    .Include(p => p.ProveedorCategorias)
                        .ThenInclude(pc => pc.Categoria)
                    // Necesario para los campos calculados del ProveedorViewModel (AutoMapperProfile)
                    .Include(p => p.OrdenesCompra.Where(o => !o.IsDeleted))
                    .Include(p => p.Cheques.Where(c => !c.IsDeleted))
                    .FirstOrDefaultAsync(p => p.Id == id && !p.IsDeleted);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al obtener proveedor {Id}", id);
                throw;
            }
        }

        /// <summary>
        /// El dígito verificador (módulo 11) detecta los errores de tipeo del CUIT. Solo se controla el verificador,
        /// no el prefijo: los proveedores del exterior usan prefijos 50/51/55 que AFIP también emite.
        /// </summary>
        internal static void ValidarVerificadorCuit(string? cuit)
        {
            var digitos = new string((cuit ?? string.Empty).Where(char.IsDigit).ToArray());
            if (digitos.Length != 11)
                return; // el largo ya lo valida el ViewModel

            // El mensaje dice qué número cambiar: «dígito verificador» no le dice a nadie que es el último.
            var esperado = Validation.CuilCuitArgentinoAttribute.CalcularVerificador(digitos[..10]);
            if (esperado != digitos[10] - '0')
                throw new InvalidOperationException(
                    $"El CUIT {digitos} no es válido: con esos 10 primeros números, el último tendría que ser {esperado} y no {digitos[10]}. Revisá que esté bien escrito.");
        }

        public async Task CreateAsync(Proveedor proveedor)
        {
            try
            {
                if (proveedor == null) throw new ArgumentNullException(nameof(proveedor));

                ValidarVerificadorCuit(proveedor.Cuit);

                // Validar CUIT único
                if (await ExistsCuitAsync(proveedor.Cuit))
                {
                    throw new InvalidOperationException($"Ya existe un proveedor con el CUIT {proveedor.Cuit}");
                }

                // Normalizar / deduplicar asociaciones para evitar duplicados (índices únicos)
                PrepareAssociationsForCreate(proveedor);

                _context.Proveedores.Add(proveedor);
                await _context.SaveChangesAsync();

                _logger.LogInformation(
                    "Proveedor creado: {Id} - {RazonSocial} con {ProductosCount} productos, {MarcasCount} marcas, {CategoriasCount} categorías",
                    proveedor.Id,
                    proveedor.RazonSocial,
                    proveedor.ProveedorProductos.Count,
                    proveedor.ProveedorMarcas.Count,
                    proveedor.ProveedorCategorias.Count
                );
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al crear proveedor");
                throw;
            }
        }

        public async Task UpdateAsync(Proveedor proveedor)
        {
            try
            {
                if (proveedor == null) throw new ArgumentNullException(nameof(proveedor));

                if (proveedor.RowVersion == null || proveedor.RowVersion.Length == 0)
                    throw new InvalidOperationException("Falta información de concurrencia (RowVersion). Recargá el proveedor e intentá nuevamente.");

                // Validar CUIT único (excluyendo el registro actual)
                if (await ExistsCuitAsync(proveedor.Cuit, proveedor.Id))
                {
                    throw new InvalidOperationException($"Ya existe otro proveedor con el CUIT {proveedor.Cuit}");
                }

                var existingProveedor = await _context.Proveedores
                    .Include(p => p.ProveedorProductos)
                    .Include(p => p.ProveedorMarcas)
                    .Include(p => p.ProveedorCategorias)
                    .FirstOrDefaultAsync(p => p.Id == proveedor.Id && !p.IsDeleted);

                // Un CUIT cargado antes de esta regla con verificador incorrecto no bloquea la edición del resto de
                // los datos: solo se exige cuando el CUIT es nuevo o cambia.
                // Se compara contra el valor original de la base: la entidad cargada puede ser la misma instancia que se editó.
                var cuitGuardado = existingProveedor == null
                    ? null
                    : _context.Entry(existingProveedor).Property(p => p.Cuit).OriginalValue;
                if (cuitGuardado != proveedor.Cuit)
                    ValidarVerificadorCuit(proveedor.Cuit);

                if (existingProveedor == null)
                {
                    throw new InvalidOperationException("Proveedor no encontrado");
                }

                // Actualizar propiedades básicas sin pisar auditoría/concurrencia (si existen)
                _context.Entry(existingProveedor).CurrentValues.SetValues(proveedor);

                // Concurrencia optimista
                _context.Entry(existingProveedor).Property(p => p.RowVersion).OriginalValue = proveedor.RowVersion;

                var entry = _context.Entry(existingProveedor);
                MarkNotModifiedIfExists(entry, "CreatedAt");
                MarkNotModifiedIfExists(entry, "CreatedBy");
                MarkNotModifiedIfExists(entry, "IsDeleted");

                // Reemplazar asociaciones (hard delete de relaciones para evitar inconsistencias con índices únicos)
                _context.RemoveRange(existingProveedor.ProveedorProductos);
                _context.RemoveRange(existingProveedor.ProveedorMarcas);
                _context.RemoveRange(existingProveedor.ProveedorCategorias);

                PrepareAssociationsForUpdate(existingProveedor.Id, proveedor);

                existingProveedor.ProveedorProductos = proveedor.ProveedorProductos;
                existingProveedor.ProveedorMarcas = proveedor.ProveedorMarcas;
                existingProveedor.ProveedorCategorias = proveedor.ProveedorCategorias;

                try
                {
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateConcurrencyException)
                {
                    throw new InvalidOperationException(
                        "El proveedor fue modificado por otro usuario. Recargá la página y volvé a intentar.");
                }

                _logger.LogInformation("Proveedor actualizado: {Id} - {RazonSocial}", proveedor.Id, proveedor.RazonSocial);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al actualizar proveedor {Id}", proveedor?.Id);
                throw;
            }
        }

        public async Task<bool> DeleteAsync(int id)
        {
            var baja = await EliminarAsync(id);
            if (baja is null)
                return false;
            if (baja.Motivo is { } motivo)
                throw new InvalidOperationException(ProveedorBaja.Rechazo(motivo));
            return true;
        }

        public async Task<ProveedorBaja?> EliminarAsync(int id)
        {
            try
            {
                // QA financiera: la baja se decide bajo el mismo lock de proveedor que usa Cuentas por pagar, así un pago, un
                // anticipo o una factura que se está registrando no puede colarse entre la comprobación de saldos y la baja.
                await using var transaccionPropia = _context.Database.CurrentTransaction == null
                    ? await _context.Database.BeginTransactionAsync()
                    : null;
                await ProveedorConcurrencia.BloquearAsync(_context, id);

                // Respetar query filters (soft delete): si ya está eliminado, no debería aparecer
                var proveedor = await _context.Proveedores.FirstOrDefaultAsync(p => p.Id == id && !p.IsDeleted);
                if (proveedor == null)
                {
                    return null;
                }

                // Las mismas condiciones que usa el listado para no ofrecer «Eliminar» (S-13), ya bajo el lock.
                if ((await MotivosParaNoEliminarAsync([id])).TryGetValue(id, out var motivo))
                {
                    _logger.LogWarning("No se eliminó el proveedor {Id} - {RazonSocial}: {Motivo}", id, proveedor.RazonSocial, motivo);
                    return new ProveedorBaja(proveedor.RazonSocial, motivo);
                }

                // Soft delete. B-10 (P-45): la baja deja su evento de auditoría, en el mismo guardado (si falla, no queda ninguno).
                proveedor.IsDeleted = true;
                _auditoria?.AgregarEvento("Proveedores", "EliminarProveedor", $"Proveedor:{proveedor.Id}",
                    $"RazonSocial={proveedor.RazonSocial}; Cuit={proveedor.Cuit}");
                await _context.SaveChangesAsync();
                if (transaccionPropia != null)
                    await transaccionPropia.CommitAsync();

                _logger.LogInformation("Proveedor eliminado: {Id} - {RazonSocial}", id, proveedor.RazonSocial);
                return new ProveedorBaja(proveedor.RazonSocial, null);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al eliminar proveedor {Id}", id);
                throw;
            }
        }

        /// <summary>
        /// Lo que impide eliminar a cada proveedor, en el orden de siempre de la baja: órdenes de compra, cheques vigentes, comprobantes con
        /// saldo, anticipos sin aplicar y, desde B-10, reclamos al proveedor sin resolver. Cada paso mira solo los proveedores que todavía no tienen motivo, así que cuenta el primero, como
        /// cuando la baja se cortaba en la primera comprobación. Lo usan la baja (<see cref="EliminarAsync"/>) y el listado.
        /// </summary>
        public async Task<IReadOnlyDictionary<int, MotivoNoEliminarProveedor>> MotivosParaNoEliminarAsync(IReadOnlyCollection<int> ids)
        {
            var motivos = new Dictionary<int, MotivoNoEliminarProveedor>();
            var pendientes = ids.Distinct().ToList();

            void Anotar(IEnumerable<int> proveedores, MotivoNoEliminarProveedor motivo)
            {
                foreach (var proveedorId in proveedores)
                    motivos.TryAdd(proveedorId, motivo);
                pendientes.RemoveAll(motivos.ContainsKey);
            }

            // Órdenes de compra asociadas, de cualquier estado.
            if (pendientes.Count > 0)
                Anotar(await _context.OrdenesCompra.AsNoTracking()
                    .Where(o => pendientes.Contains(o.ProveedorId) && !o.IsDeleted)
                    .Select(o => o.ProveedorId).Distinct().ToListAsync(), MotivoNoEliminarProveedor.OrdenesDeCompra);

            // Cheques vigentes asociados (alineado a AutoMapperProfile).
            if (pendientes.Count > 0)
                Anotar(await _context.Cheques.AsNoTracking()
                    .Where(c =>
                        pendientes.Contains(c.ProveedorId) &&
                        !c.IsDeleted &&
                        c.Estado != EstadoCheque.Cobrado &&
                        c.Estado != EstadoCheque.Rechazado &&
                        c.Estado != EstadoCheque.Anulado)
                    .Select(c => c.ProveedorId).Distinct().ToListAsync(), MotivoNoEliminarProveedor.ChequesVigentes);

            // La baja lógica sacaría al proveedor de Cuentas por pagar (ya no admite pagos ni aplicaciones) y dejaría
            // huérfana su deuda o su saldo a favor. Se rechaza mientras exista cualquiera de los dos (mismo criterio que H-24 en clientes).
            if (pendientes.Count > 0)
                Anotar((await _context.ComprobantesProveedor.AsNoTracking()
                        .Where(c => pendientes.Contains(c.ProveedorId) && !c.IsDeleted && c.Estado != EstadoComprobanteProveedor.Anulado)
                        .Select(c => new { c.ProveedorId, c.SaldoPendiente }).ToListAsync()) // se compara en memoria: SQLite no opera decimales
                    .Where(c => c.SaldoPendiente > 0m).Select(c => c.ProveedorId), MotivoNoEliminarProveedor.SaldoEnComprobantes);

            if (pendientes.Count > 0)
            {
                var anticipos = await _context.AnticiposProveedor.AsNoTracking()
                    .Where(a => pendientes.Contains(a.ProveedorId) && !a.IsDeleted && !a.Anulado)
                    .Select(a => new { a.Id, a.ProveedorId, a.Monto }).ToListAsync();
                if (anticipos.Count > 0)
                {
                    var anticipoIds = anticipos.Select(a => a.Id).ToList();
                    var aplicado = (await _context.AnticipoAplicaciones.AsNoTracking()
                            .Where(x => anticipoIds.Contains(x.AnticipoProveedorId) && !x.Anulada)
                            .Select(x => new { x.AnticipoProveedorId, x.Monto }).ToListAsync())
                        .GroupBy(x => x.AnticipoProveedorId).ToDictionary(g => g.Key, g => g.Sum(x => x.Monto));
                    Anotar(anticipos.Where(a => a.Monto - aplicado.GetValueOrDefault(a.Id) > 0m).Select(a => a.ProveedorId),
                        MotivoNoEliminarProveedor.AnticiposSinAplicar);
                }
            }

            // B-10 (P-45): un reclamo abierto quedaría sin proveedor al que seguirle el reemplazo o la nota de crédito.
            if (pendientes.Count > 0)
                Anotar(await _context.RMAs.AsNoTracking()
                    .Where(r => pendientes.Contains(r.ProveedorId) && !r.IsDeleted &&
                                r.Estado != EstadoRMA.Resuelto && r.Estado != EstadoRMA.Rechazado)
                    .Select(r => r.ProveedorId).Distinct().ToListAsync(), MotivoNoEliminarProveedor.ReclamosSinResolver);

            return motivos;
        }

        public async Task<ProveedorActividad?> GetActividadAsync(int id) =>
            await _context.Proveedores
                .AsNoTracking()
                .Where(p => p.Id == id && !p.IsDeleted)
                .Select(p => new ProveedorActividad(p.Activo, p.RowVersion))
                .FirstOrDefaultAsync();

        /// <summary>
        /// S-01: Desactivar y Reactivar desde la ficha. No pasan por <see cref="UpdateAsync"/>, que guarda el formulario entero y borra y
        /// vuelve a crear los productos, marcas y categorías asociados: acá solo cambia <see cref="Proveedor.Activo"/>, sin cargar ni tocar
        /// las asociaciones. Las órdenes abiertas de un proveedor inactivo siguen (Q-26). UpdatedAt y UpdatedBy los pone SaveChangesAsync.
        /// </summary>
        public async Task<ProveedorCambioActividad?> CambiarActividadAsync(int id, bool activo, byte[] rowVersion)
        {
            try
            {
                if (rowVersion == null || rowVersion.Length == 0)
                    throw new InvalidOperationException("Falta información de concurrencia (RowVersion). Recargá el proveedor e intentá nuevamente.");

                var proveedor = await _context.Proveedores.FirstOrDefaultAsync(p => p.Id == id && !p.IsDeleted);
                if (proveedor == null)
                    return null;

                // Ya estaba así (un formulario reenviado o dos personas a la vez): no se guarda nada.
                if (proveedor.Activo == activo)
                    return new ProveedorCambioActividad(proveedor.RazonSocial, Cambio: false);

                // Concurrencia optimista: si alguien lo cambió desde que la persona abrió la ficha, no se pisa.
                _context.Entry(proveedor).Property(p => p.RowVersion).OriginalValue = rowVersion;
                proveedor.Activo = activo;

                try
                {
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateConcurrencyException)
                {
                    // El cambio rechazado no queda pendiente en el contexto: otro guardado de la misma petición no lo reintenta.
                    _context.Entry(proveedor).State = EntityState.Detached;
                    throw new InvalidOperationException(
                        $"No cambió nada: otra persona modificó a {proveedor.RazonSocial} mientras tenías la ficha abierta. Revisá sus datos, que ya están al día, y probá de nuevo.");
                }

                _logger.LogInformation("Proveedor {Accion}: {Id} - {RazonSocial}", activo ? "reactivado" : "desactivado", id, proveedor.RazonSocial);
                return new ProveedorCambioActividad(proveedor.RazonSocial, Cambio: true);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al {Accion} el proveedor {Id}", activo ? "reactivar" : "desactivar", id);
                throw;
            }
        }

        #endregion

        #region Validación y búsqueda

        public async Task<bool> ExistsCuitAsync(string cuit, int? excludeId = null)
        {
            try
            {
                // El CUIT provisional (DEC-07) no cuenta para la unicidad: varios proveedores pueden tenerlo.
                if (ValoresProvisionales.EsCuitProvisional(cuit))
                    return false;

                // Debe coincidir con el índice único filtrado (solo no eliminados y sin el CUIT provisional)
                var query = _context.Proveedores.Where(p => p.Cuit == cuit && !p.IsDeleted);

                if (excludeId.HasValue)
                {
                    query = query.Where(p => p.Id != excludeId.Value);
                }

                return await query.AnyAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al verificar si el CUIT ya está registrado (proveedor excluido {ExcludeId})", excludeId);
                throw;
            }
        }

        public async Task<IEnumerable<Proveedor>> SearchAsync(
            string? searchTerm = null,
            bool soloActivos = false,
            string? orderBy = null,
            string? orderDirection = "asc",
            IReadOnlyCollection<int>? idsPermitidos = null)
        {
            try
            {
                var query = AplicarOrden(
                    AplicarFiltros(ConAsociaciones(_context.Proveedores.AsNoTracking()), searchTerm, soloActivos ? true : null, idsPermitidos),
                    orderBy,
                    orderDirection);

                return await query.ToListAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al buscar proveedores con filtros");
                throw;
            }
        }

        public async Task<ProveedorPaginaResultado> SearchPagedAsync(
            string? searchTerm,
            bool? activo,
            string? orderBy,
            string? orderDirection,
            int pageNumber,
            int pageSize,
            IReadOnlyCollection<int>? idsPermitidos = null)
        {
            try
            {
                pageSize = Math.Clamp(pageSize, 1, 100);

                // Los totales se calculan sobre el filtro completo y sin cargar asociaciones.
                var filtrados = AplicarFiltros(_context.Proveedores.AsNoTracking(), searchTerm, activo, idsPermitidos);
                var total = await filtrados.CountAsync();
                var totalActivos = await filtrados.CountAsync(p => p.Activo);

                // Si se borró el último registro de la última página, se vuelve a la última que existe.
                var totalPaginas = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
                pageNumber = Math.Clamp(pageNumber, 1, totalPaginas);

                var items = await AplicarOrden(
                        AplicarFiltros(ConAsociaciones(_context.Proveedores.AsNoTracking()), searchTerm, activo, idsPermitidos),
                        orderBy,
                        orderDirection)
                    .Skip((pageNumber - 1) * pageSize)
                    .Take(pageSize)
                    .ToListAsync();

                return new ProveedorPaginaResultado(items, total, totalActivos, pageNumber);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al buscar proveedores paginados");
                throw;
            }
        }

        private static IQueryable<Proveedor> ConAsociaciones(IQueryable<Proveedor> query) =>
            query
                .AsSplitQuery()
                .Include(p => p.ProveedorProductos.Where(pp =>
                    !pp.IsDeleted &&
                    pp.Producto != null &&
                    !pp.Producto.IsDeleted))
                    .ThenInclude(pp => pp.Producto)
                .Include(p => p.ProveedorMarcas)
                    .ThenInclude(pm => pm.Marca)
                .Include(p => p.ProveedorCategorias)
                    .ThenInclude(pc => pc.Categoria)
                // Necesario para los campos calculados del ProveedorViewModel (AutoMapperProfile)
                .Include(p => p.OrdenesCompra.Where(o => !o.IsDeleted))
                .Include(p => p.Cheques.Where(c => !c.IsDeleted));

        private static IQueryable<Proveedor> AplicarFiltros(IQueryable<Proveedor> query, string? searchTerm, bool? activo,
            IReadOnlyCollection<int>? idsPermitidos = null)
        {
            // Soft delete
            query = query.Where(p => !p.IsDeleted);

            // Búsqueda por texto
            if (!string.IsNullOrWhiteSpace(searchTerm))
            {
                searchTerm = searchTerm.Trim().ToLower();
                // El listado muestra el CUIT como 30-12345678-9 y el teléfono como se cargó («011 4000-0001», «(0341) 411-4114»):
                // si lo que se busca es solo un número con guiones, puntos, espacios, paréntesis o «+», se compara también contra
                // los dígitos sin separadores.
                var digitos = System.Text.RegularExpressions.Regex.IsMatch(searchTerm, @"^[\d\-.\s()+]+$")
                    ? new string(searchTerm.Where(char.IsDigit).ToArray())
                    : string.Empty;
                // P-21: también por contacto y por teléfono (Exportar usa este mismo filtro).
                query = query.Where(p =>
                    p.Cuit.Contains(searchTerm) ||
                    (digitos != "" && p.Cuit.Contains(digitos)) ||
                    p.RazonSocial.ToLower().Contains(searchTerm) ||
                    (p.NombreFantasia != null && p.NombreFantasia.ToLower().Contains(searchTerm)) ||
                    (p.Email != null && p.Email.ToLower().Contains(searchTerm)) ||
                    (p.Contacto != null && p.Contacto.ToLower().Contains(searchTerm)) ||
                    (p.Telefono != null && p.Telefono.Contains(searchTerm)) ||
                    (digitos != "" && p.Telefono != null &&
                     p.Telefono.Replace(" ", "").Replace("-", "").Replace(".", "").Replace("(", "").Replace(")", "").Replace("+", "")
                         .Contains(digitos))
                );
            }

            // Estado: true solo activos, false solo inactivos, null todos.
            if (activo is bool valor)
            {
                query = query.Where(p => p.Activo == valor);
            }

            // Filtros rápidos del listado (S-15): solo los proveedores que pasan el filtro elegido, sobre todas las páginas. EF.Parameter
            // manda la lista en un solo parámetro (OPENJSON en SQL Server): con un parámetro por id, una lista larga pasaría el tope de
            // 2100 parámetros de SQL Server.
            if (idsPermitidos is not null)
            {
                var ids = idsPermitidos.ToArray();
                query = query.Where(p => EF.Parameter(ids).Contains(p.Id));
            }

            return query;
        }

        private static IOrderedQueryable<Proveedor> AplicarOrden(IQueryable<Proveedor> query, string? orderBy, string? orderDirection)
        {
            var ascending = orderDirection?.ToLower() != "desc";
            var ordenado = (orderBy ?? string.Empty).ToLower() switch
            {
                "cuit" => ascending ? query.OrderBy(p => p.Cuit) : query.OrderByDescending(p => p.Cuit),
                "razonsocial" => ascending ? query.OrderBy(p => p.RazonSocial) : query.OrderByDescending(p => p.RazonSocial),
                "email" => ascending ? query.OrderBy(p => p.Email) : query.OrderByDescending(p => p.Email),
                "telefono" => ascending ? query.OrderBy(p => p.Telefono) : query.OrderByDescending(p => p.Telefono),
                _ => query.OrderBy(p => p.RazonSocial)
            };

            // Desempate estable: sin él, la paginación puede repetir u omitir filas con el mismo valor.
            return ordenado.ThenBy(p => p.Id);
        }

        private static void MarkNotModifiedIfExists(Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry entry, string propertyName)
        {
            var prop = entry.Metadata.FindProperty(propertyName);
            if (prop != null)
            {
                entry.Property(propertyName).IsModified = false;
            }
        }

        private static void PrepareAssociationsForCreate(Proveedor proveedor)
        {
            // Deduplicar por ID y asegurar navegación al proveedor
            var productoIds = proveedor.ProveedorProductos.Select(x => x.ProductoId).Distinct().ToList();
            proveedor.ProveedorProductos = productoIds
                .Select(id => new ProveedorProducto { ProductoId = id, Proveedor = proveedor })
                .ToList();

            var marcaIds = proveedor.ProveedorMarcas.Select(x => x.MarcaId).Distinct().ToList();
            proveedor.ProveedorMarcas = marcaIds
                .Select(id => new ProveedorMarca { MarcaId = id, Proveedor = proveedor })
                .ToList();

            var categoriaIds = proveedor.ProveedorCategorias.Select(x => x.CategoriaId).Distinct().ToList();
            proveedor.ProveedorCategorias = categoriaIds
                .Select(id => new ProveedorCategoria { CategoriaId = id, Proveedor = proveedor })
                .ToList();
        }

        private static void PrepareAssociationsForUpdate(int proveedorId, Proveedor proveedor)
        {
            // Deduplicar por ID y setear FK (sin setear navegación para evitar efectos colaterales)
            var productoIds = proveedor.ProveedorProductos.Select(x => x.ProductoId).Distinct().ToList();
            proveedor.ProveedorProductos = productoIds
                .Select(id => new ProveedorProducto { ProveedorId = proveedorId, ProductoId = id })
                .ToList();

            var marcaIds = proveedor.ProveedorMarcas.Select(x => x.MarcaId).Distinct().ToList();
            proveedor.ProveedorMarcas = marcaIds
                .Select(id => new ProveedorMarca { ProveedorId = proveedorId, MarcaId = id })
                .ToList();

            var categoriaIds = proveedor.ProveedorCategorias.Select(x => x.CategoriaId).Distinct().ToList();
            proveedor.ProveedorCategorias = categoriaIds
                .Select(id => new ProveedorCategoria { ProveedorId = proveedorId, CategoriaId = id })
                .ToList();
        }

        public async Task<IReadOnlyDictionary<int, OrdenesAbiertasProveedor>> ObtenerOrdenesAbiertasAsync(IReadOnlyCollection<int>? proveedorIds = null)
        {
            if (proveedorIds is { Count: 0 })
                return new Dictionary<int, OrdenesAbiertasProveedor>();

            var ordenes = _context.OrdenesCompra.AsNoTracking()
                .Where(o => !o.IsDeleted && o.Estado != EstadoOrdenCompra.Recibida && o.Estado != EstadoOrdenCompra.Cancelada);
            if (proveedorIds is not null)
                ordenes = ordenes.Where(o => proveedorIds.Contains(o.ProveedorId));

            var filas = await ordenes
                .GroupBy(o => o.ProveedorId)
                .Select(g => new
                {
                    ProveedorId = g.Key,
                    Abiertas = g.Count(),
                    EsperandoMercaderia = g.Count(o => o.Estado != EstadoOrdenCompra.Borrador)
                })
                .ToListAsync();

            return filas.ToDictionary(f => f.ProveedorId, f => new OrdenesAbiertasProveedor(f.Abiertas, f.EsperandoMercaderia));
        }

        public async Task<List<ProveedorProducto>> GetProductosProveedorAsync(int proveedorId)
        {
            return await _context.ProveedorProductos
                .AsNoTracking()
                .Include(pp => pp.Producto)
                .Where(pp => pp.ProveedorId == proveedorId && !pp.IsDeleted)
                .ToListAsync();
        }

        public const int SugerenciasMaximo = 20;

        public async Task<IReadOnlyList<ProveedorSugerido>> BuscarParaElegirAsync(
            string? texto, bool soloActivos, int? productoId, int cantidad, CancellationToken cancellationToken = default)
        {
            var buscado = (texto ?? string.Empty).Trim();
            if (buscado.Count(char.IsLetterOrDigit) < 2 || buscado.Length > 100)
                return [];

            var minusculas = buscado.ToLower();
            // Un CUIT escrito como en el listado (30-12345678-9) o con puntos o espacios se compara sin separadores.
            var digitos = System.Text.RegularExpressions.Regex.IsMatch(buscado, @"^[\d\-.\s]+$")
                ? new string(buscado.Where(char.IsDigit).ToArray())
                : string.Empty;

            var query = _context.Proveedores.AsNoTracking().Where(p => !p.IsDeleted);
            if (soloActivos)
                query = query.Where(p => p.Activo);
            query = query.Where(p =>
                p.RazonSocial.ToLower().Contains(minusculas) ||
                (p.NombreFantasia != null && p.NombreFantasia.ToLower().Contains(minusculas)) ||
                (p.Contacto != null && p.Contacto.ToLower().Contains(minusculas)) ||
                p.Cuit.Contains(minusculas) ||
                (digitos != "" && p.Cuit.Contains(digitos)));

            var producto = productoId ?? 0;
            return await query
                .Select(p => new
                {
                    p.Id, p.RazonSocial, p.Cuit, p.Contacto, p.Activo,
                    TieneProducto = producto > 0 && p.ProveedorProductos.Any(pp => pp.ProductoId == producto && !pp.IsDeleted)
                })
                .OrderByDescending(p => p.TieneProducto)
                .ThenByDescending(p => p.Activo)
                .ThenBy(p => p.RazonSocial)
                .ThenBy(p => p.Id)
                .Take(Math.Clamp(cantidad, 1, SugerenciasMaximo))
                .Select(p => new ProveedorSugerido(p.Id, p.RazonSocial, p.Cuit, p.Contacto, p.Activo, p.TieneProducto))
                .ToListAsync(cancellationToken);
        }

        public async Task<List<ProductoProveedorDto>> GetProductosActivosProveedorAsync(int proveedorId)
        {
            return await _context.ProveedorProductos
                .AsNoTracking()
                .Include(pp => pp.Producto)
                .Where(pp => pp.ProveedorId == proveedorId
                          && !pp.IsDeleted
                          && pp.Producto != null
                          && !pp.Producto.IsDeleted)
                .OrderBy(pp => pp.Producto!.Nombre)
                .Select(pp => new ProductoProveedorDto
                {
                    Id     = pp.ProductoId,
                    Codigo = pp.Producto!.Codigo,
                    Nombre = pp.Producto.Nombre,
                    Marca  = pp.Producto.Marca != null ? pp.Producto.Marca.Nombre : null,
                    Categoria = pp.Producto.Categoria != null ? pp.Producto.Categoria.Nombre : null,
                    Precio = pp.Producto.PrecioCompra,
                    Stock  = pp.Producto.StockActual,
                    Activo = pp.Producto.Activo
                })
                .ToListAsync();
        }

        #endregion

        #region Productos del proveedor

        /// <summary>
        /// S-07: «Agregarlo a sus productos» desde el formulario de la orden de compra. Solo agrega (o recupera) la fila de
        /// <see cref="ProveedorProducto"/>; las demás asociaciones no se cargan ni se tocan. El índice único (ProveedorId, ProductoId) no
        /// distingue las filas dadas de baja: una baja lógica se recupera en lugar de insertar otra, y si dos pedidos llegan a la vez, el
        /// segundo encuentra la fila del primero y responde «ya estaba».
        /// </summary>
        public async Task<ProveedorProductoAsociado?> AsociarProductoAsync(int proveedorId, int productoId)
        {
            var proveedor = await _context.Proveedores.AsNoTracking()
                .Where(p => p.Id == proveedorId && !p.IsDeleted)
                .Select(p => new { p.RazonSocial })
                .FirstOrDefaultAsync();
            var producto = await _context.Productos.AsNoTracking()
                .Where(p => p.Id == productoId && !p.IsDeleted)
                .Select(p => new { p.Nombre, p.Activo })
                .FirstOrDefaultAsync();
            if (proveedor is null || producto is null)
                return null;
            if (!producto.Activo)
                throw new InvalidOperationException($"«{producto.Nombre}» está inactivo: no se puede agregar a los productos de {(proveedor.RazonSocial.EndsWith('.') ? proveedor.RazonSocial : proveedor.RazonSocial + ".")}");

            var existente = await _context.ProveedorProductos.IgnoreQueryFilters()
                .FirstOrDefaultAsync(pp => pp.ProveedorId == proveedorId && pp.ProductoId == productoId);
            if (existente is { IsDeleted: false })
                return new ProveedorProductoAsociado(proveedor.RazonSocial, producto.Nombre, Cambio: false);

            var nueva = existente is null ? new ProveedorProducto { ProveedorId = proveedorId, ProductoId = productoId } : null;
            if (nueva is not null)
                _context.ProveedorProductos.Add(nueva);
            else
                existente!.IsDeleted = false;

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException) when (nueva is not null)
            {
                // Otro pedido la agregó entre la consulta y el guardado (el índice único lo frenó): ya está asociada. La fila
                // rechazada no queda pendiente en el contexto.
                _context.Entry(nueva).State = EntityState.Detached;
                if (await _context.ProveedorProductos.AsNoTracking()
                        .AnyAsync(pp => pp.ProveedorId == proveedorId && pp.ProductoId == productoId && !pp.IsDeleted))
                    return new ProveedorProductoAsociado(proveedor.RazonSocial, producto.Nombre, Cambio: false);
                throw;
            }

            _logger.LogInformation("Producto {ProductoId} asociado al proveedor {ProveedorId}", productoId, proveedorId);
            return new ProveedorProductoAsociado(proveedor.RazonSocial, producto.Nombre, Cambio: true);
        }

        #endregion
    }
}
