using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;

namespace TheBuryProject.Services
{
    public class ChequeService : IChequeService
    {
        #region Constructor y dependencias

        private readonly AppDbContext _context;
        private readonly ILogger<ChequeService> _logger;
        private readonly ISeguridadAuditoriaService? _auditoria;

        /// <summary>Largo máximo del motivo de <see cref="AnularHeredadosVigentesAsync"/>.</summary>
        public const int MotivoAnulacionMaximo = 200;

        public ChequeService(AppDbContext context, ILogger<ChequeService> logger, ISeguridadAuditoriaService? auditoria = null)
        {
            _context = context;
            _logger = logger;
            _auditoria = auditoria;
        }

        #endregion

        #region CRUD

        public async Task<IEnumerable<Cheque>> GetAllAsync()
        {
            return await _context.Cheques
                .Where(c => !c.IsDeleted)
                .AsNoTracking()
                .Include(c => c.Proveedor)
                .Include(c => c.OrdenCompra)
                .OrderByDescending(c => c.FechaEmision)
                .ToListAsync();
        }

        public async Task<Cheque?> GetByIdAsync(int id)
        {
            return await _context.Cheques
                .AsNoTracking()
                .Include(c => c.Proveedor)
                .Include(c => c.OrdenCompra)
                .FirstOrDefaultAsync(c => c.Id == id && !c.IsDeleted);
        }

        public async Task<Cheque> CreateAsync(Cheque cheque)
        {
            if (await NumeroExisteAsync(cheque.Numero))
                throw new InvalidOperationException($"Ya existe un cheque con el número {cheque.Numero}");

            await using var transaccion = _context.Database.CurrentTransaction == null ? await _context.Database.BeginTransactionAsync() : null;
            await BloquearYValidarProveedorYOrdenAsync(cheque);

            if (cheque.FechaVencimiento.HasValue && cheque.FechaVencimiento.Value < cheque.FechaEmision)
                throw new InvalidOperationException("La fecha de vencimiento no puede ser anterior a la fecha de emisión");

            _context.Cheques.Add(cheque);
            await _context.SaveChangesAsync();
            if (transaccion != null) await transaccion.CommitAsync();

            _logger.LogInformation("Cheque {Numero} creado exitosamente", cheque.Numero);
            return cheque;
        }

        public async Task<Cheque> UpdateAsync(Cheque cheque)
        {
            if (cheque.RowVersion == null || cheque.RowVersion.Length == 0)
                throw new InvalidOperationException("Falta información de concurrencia (RowVersion). Recargá el cheque e intentá nuevamente.");

            var chequeExistente = await _context.Cheques
                .Include(c => c.Proveedor)
                .Include(c => c.OrdenCompra)
                .FirstOrDefaultAsync(c => c.Id == cheque.Id && !c.IsDeleted);

            if (chequeExistente == null)
                throw new InvalidOperationException("El cheque no existe");

            if (await NumeroExisteAsync(cheque.Numero, cheque.Id))
                throw new InvalidOperationException($"Ya existe otro cheque con el número {cheque.Numero}");

            if (cheque.FechaVencimiento.HasValue && cheque.FechaVencimiento.Value < cheque.FechaEmision)
                throw new InvalidOperationException("La fecha de vencimiento no puede ser anterior a la fecha de emisión");

            await using var transaccion = _context.Database.CurrentTransaction == null ? await _context.Database.BeginTransactionAsync() : null;
            await BloquearYValidarProveedorYOrdenAsync(cheque);

            _context.Entry(chequeExistente).Property(c => c.RowVersion).OriginalValue = cheque.RowVersion;

            // Actualizar propiedades
            chequeExistente.Numero = cheque.Numero;
            chequeExistente.Banco = cheque.Banco;
            chequeExistente.Monto = cheque.Monto;
            chequeExistente.FechaEmision = cheque.FechaEmision;
            chequeExistente.FechaVencimiento = cheque.FechaVencimiento;
            chequeExistente.Estado = cheque.Estado;
            chequeExistente.ProveedorId = cheque.ProveedorId;
            chequeExistente.OrdenCompraId = cheque.OrdenCompraId;
            chequeExistente.Observaciones = cheque.Observaciones;

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                throw new InvalidOperationException(
                    "El cheque fue modificado por otro usuario. Recargá la página y volvé a intentar.");
            }
            if (transaccion != null) await transaccion.CommitAsync();

            _logger.LogInformation("Cheque {Numero} actualizado exitosamente", cheque.Numero);
            return chequeExistente;
        }

        /// <summary>
        /// La baja del proveedor se decide bajo este mismo lock (<see cref="ProveedorService.DeleteAsync"/>): sin él, el cheque podía quedar sobre un
        /// proveedor dado de baja. Alcanza con el proveedor que el cheque va a tener: al que deja solo se le quita una referencia. Lo que se valida se
        /// lee acá, con el lock tomado y sin seguimiento: el cheque ya cargado trae su orden y EF devolvería esos valores viejos.
        /// </summary>
        private async Task BloquearYValidarProveedorYOrdenAsync(Cheque cheque)
        {
            await ProveedorConcurrencia.BloquearAsync(_context, cheque.ProveedorId);

            if (!await _context.Proveedores.AnyAsync(p => p.Id == cheque.ProveedorId && !p.IsDeleted))
                throw new InvalidOperationException("El proveedor especificado no existe");

            if (cheque.OrdenCompraId.HasValue)
            {
                var proveedorDeLaOrden = await _context.OrdenesCompra
                    .Where(o => o.Id == cheque.OrdenCompraId.Value && !o.IsDeleted)
                    .Select(o => (int?)o.ProveedorId).FirstOrDefaultAsync();
                if (proveedorDeLaOrden == null)
                    throw new InvalidOperationException("La orden de compra especificada no existe");
                if (proveedorDeLaOrden != cheque.ProveedorId)
                    throw new InvalidOperationException("La orden de compra no pertenece al proveedor seleccionado");
            }
        }

        public async Task<bool> DeleteAsync(int id)
        {
            var cheque = await _context.Cheques.FirstOrDefaultAsync(c => c.Id == id && !c.IsDeleted);
            if (cheque == null)
                return false;

            if (cheque.Estado == EstadoCheque.Cobrado || cheque.Estado == EstadoCheque.Depositado)
                throw new InvalidOperationException("No se puede eliminar un cheque que está depositado o cobrado");

            cheque.IsDeleted = true;
            await _context.SaveChangesAsync();

            _logger.LogInformation("Cheque {Id} eliminado exitosamente", id);
            return true;
        }

        #endregion

        #region Búsqueda y consultas

        public async Task<IEnumerable<Cheque>> SearchAsync(
            string? searchTerm = null,
            int? proveedorId = null,
            EstadoCheque? estado = null,
            DateTime? fechaEmisionDesde = null,
            DateTime? fechaEmisionHasta = null,
            DateTime? fechaVencimientoDesde = null,
            DateTime? fechaVencimientoHasta = null,
            bool soloVencidos = false,
            bool soloPorVencer = false,
            string? orderBy = null,
            string? orderDirection = "asc")
        {
            var query = _context.Cheques
                .AsNoTracking()
                .Include(c => c.Proveedor)
                .Include(c => c.OrdenCompra)
                .AsQueryable();

            query = query.Where(c => !c.IsDeleted);

            if (!string.IsNullOrWhiteSpace(searchTerm))
            {
                query = query.Where(c =>
                    c.Numero.Contains(searchTerm) ||
                    c.Banco.Contains(searchTerm) ||
                    (c.Proveedor != null && (
                        c.Proveedor.RazonSocial.Contains(searchTerm) ||
                        (c.Proveedor.NombreFantasia != null && c.Proveedor.NombreFantasia.Contains(searchTerm))
                    )));
            }

            if (proveedorId.HasValue)
                query = query.Where(c => c.ProveedorId == proveedorId.Value);

            if (estado.HasValue)
                query = query.Where(c => c.Estado == estado.Value);

            if (fechaEmisionDesde.HasValue)
                query = query.Where(c => c.FechaEmision >= fechaEmisionDesde.Value);

            if (fechaEmisionHasta.HasValue)
                query = query.Where(c => c.FechaEmision <= fechaEmisionHasta.Value);

            if (fechaVencimientoDesde.HasValue)
                query = query.Where(c => c.FechaVencimiento.HasValue &&
                                         c.FechaVencimiento.Value >= fechaVencimientoDesde.Value);

            if (fechaVencimientoHasta.HasValue)
                query = query.Where(c => c.FechaVencimiento.HasValue &&
                                         c.FechaVencimiento.Value <= fechaVencimientoHasta.Value);

            if (soloVencidos)
            {
                var hoy = RelojComercial.Sistema.InicioDiaComercial;
                query = query.Where(c => c.FechaVencimiento.HasValue &&
                                         c.FechaVencimiento.Value < hoy &&
                                         c.Estado != EstadoCheque.Cobrado &&
                                         c.Estado != EstadoCheque.Rechazado &&
                                         c.Estado != EstadoCheque.Anulado);
            }

            if (soloPorVencer)
            {
                var hoy = RelojComercial.Sistema.InicioDiaComercial;
                var limite = hoy.AddDays(7);
                query = query.Where(c => c.FechaVencimiento.HasValue &&
                                         c.FechaVencimiento.Value >= hoy &&
                                         c.FechaVencimiento.Value <= limite &&
                                         c.Estado != EstadoCheque.Cobrado &&
                                         c.Estado != EstadoCheque.Rechazado &&
                                         c.Estado != EstadoCheque.Anulado);
            }

            query = (orderBy?.ToLower()) switch
            {
                "numero" => orderDirection == "desc"
                    ? query.OrderByDescending(c => c.Numero)
                    : query.OrderBy(c => c.Numero),

                "banco" => orderDirection == "desc"
                    ? query.OrderByDescending(c => c.Banco)
                    : query.OrderBy(c => c.Banco),

                "proveedor" => orderDirection == "desc"
                    ? query.OrderByDescending(c => c.Proveedor != null ? c.Proveedor.RazonSocial : string.Empty)
                    : query.OrderBy(c => c.Proveedor != null ? c.Proveedor.RazonSocial : string.Empty),

                "fechaemision" => orderDirection == "desc"
                    ? query.OrderByDescending(c => c.FechaEmision)
                    : query.OrderBy(c => c.FechaEmision),

                "fechavencimiento" => orderDirection == "desc"
                    ? query.OrderByDescending(c => c.FechaVencimiento)
                    : query.OrderBy(c => c.FechaVencimiento),

                "monto" => orderDirection == "desc"
                    ? query.OrderByDescending(c => c.Monto)
                    : query.OrderBy(c => c.Monto),

                "estado" => orderDirection == "desc"
                    ? query.OrderByDescending(c => c.Estado)
                    : query.OrderBy(c => c.Estado),

                _ => query.OrderBy(c => c.FechaVencimiento ?? c.FechaEmision)
            };

            return await query.ToListAsync();
        }

        public async Task<IEnumerable<Cheque>> GetByProveedorIdAsync(int proveedorId)
        {
            return await _context.Cheques
                .AsNoTracking()
                .Include(c => c.OrdenCompra)
                .Where(c => c.ProveedorId == proveedorId && !c.IsDeleted)
                .OrderByDescending(c => c.FechaEmision)
                .ToListAsync();
        }

        public async Task<IEnumerable<Cheque>> GetByOrdenCompraIdAsync(int ordenCompraId)
        {
            return await _context.Cheques
                .AsNoTracking()
                .Include(c => c.Proveedor)
                .Where(c => c.OrdenCompraId == ordenCompraId && !c.IsDeleted)
                .OrderByDescending(c => c.FechaEmision)
                .ToListAsync();
        }

        public async Task<IEnumerable<Cheque>> GetVencidosAsync()
        {
            var hoy = RelojComercial.Sistema.InicioDiaComercial;
            return await _context.Cheques
                .AsNoTracking()
                .Include(c => c.Proveedor)
                .Include(c => c.OrdenCompra)
                .Where(c => !c.IsDeleted &&
                            c.FechaVencimiento.HasValue &&
                            c.FechaVencimiento.Value < hoy &&
                            c.Estado != EstadoCheque.Cobrado &&
                            c.Estado != EstadoCheque.Rechazado &&
                            c.Estado != EstadoCheque.Anulado)
                .OrderBy(c => c.FechaVencimiento)
                .ToListAsync();
        }

        public async Task<IEnumerable<Cheque>> GetPorVencerAsync(int dias = 7)
        {
            var hoy = RelojComercial.Sistema.InicioDiaComercial;
            var limite = hoy.AddDays(dias);

            return await _context.Cheques
                .AsNoTracking()
                .Include(c => c.Proveedor)
                .Include(c => c.OrdenCompra)
                .Where(c => !c.IsDeleted &&
                            c.FechaVencimiento.HasValue &&
                            c.FechaVencimiento.Value >= hoy &&
                            c.FechaVencimiento.Value <= limite &&
                            c.Estado != EstadoCheque.Cobrado &&
                            c.Estado != EstadoCheque.Rechazado &&
                            c.Estado != EstadoCheque.Anulado)
                .OrderBy(c => c.FechaVencimiento)
                .ToListAsync();
        }

        #endregion

        #region Operaciones

        public async Task<bool> CambiarEstadoAsync(int id, EstadoCheque nuevoEstado)
        {
            var cheque = await _context.Cheques.FirstOrDefaultAsync(c => c.Id == id && !c.IsDeleted);
            if (cheque == null)
                return false;

            cheque.Estado = nuevoEstado;
            await _context.SaveChangesAsync();

            _logger.LogInformation("Estado de cheque {Id} cambiado a {Estado}", id, nuevoEstado);
            return true;
        }

        /// <summary>
        /// B-6 (P-44, dentro de D1 A y O-1): desde que se retiró la pantalla de cheques, un cheque emitido heredado no se podía anular,
        /// y mientras siguiera vigente el proveedor no se podía dar de baja ni la orden cambiar de proveedor. Esta acción única anula,
        /// con un motivo y un evento de auditoría por cheque, los vigentes del proveedor (los mismos que mira la baja: ni cobrados,
        /// ni rechazados, ni anulados). Los que respaldan un pago o un anticipo vigente no se tocan, como dice el alta del pago: hay
        /// que anular primero ese pago. Se decide con el candado del proveedor, el mismo del alta del cheque y de la baja.
        /// </summary>
        public async Task<AnulacionChequesHeredados> AnularHeredadosVigentesAsync(int proveedorId, string? motivo, string usuario)
        {
            var texto = (motivo ?? string.Empty).Trim();
            if (texto.Length == 0)
                throw new InvalidOperationException("Escribí el motivo por el que anulás los cheques.");
            if (texto.Length > MotivoAnulacionMaximo)
                throw new InvalidOperationException($"El motivo no puede superar los {MotivoAnulacionMaximo} caracteres.");
            if (_auditoria is null)
                throw new InvalidOperationException("No se pueden anular los cheques sin registrar la auditoría.");

            await using var transaccion = _context.Database.CurrentTransaction == null ? await _context.Database.BeginTransactionAsync() : null;
            await ProveedorConcurrencia.BloquearAsync(_context, proveedorId);
            if (!await _context.Proveedores.AnyAsync(p => p.Id == proveedorId && !p.IsDeleted))
                throw new InvalidOperationException("El proveedor no existe.");

            var vigentes = await _context.Cheques
                .Where(c => c.ProveedorId == proveedorId && !c.IsDeleted &&
                            c.Estado != EstadoCheque.Cobrado && c.Estado != EstadoCheque.Rechazado && c.Estado != EstadoCheque.Anulado)
                .OrderBy(c => c.Id)
                .ToListAsync();
            if (vigentes.Count == 0)
                return new AnulacionChequesHeredados(Array.Empty<string>(), Array.Empty<string>());

            var ids = vigentes.Select(c => c.Id).ToList();
            var usadosEnPagos = await _context.PagosProveedor.AsNoTracking()
                .Where(p => p.ChequeId != null && ids.Contains(p.ChequeId.Value) && !p.Anulado && !p.IsDeleted)
                .Select(p => p.ChequeId!.Value).ToListAsync();
            var usadosEnAnticipos = await _context.AnticiposProveedor.AsNoTracking()
                .Where(a => a.ChequeId != null && ids.Contains(a.ChequeId.Value) && !a.Anulado && !a.IsDeleted)
                .Select(a => a.ChequeId!.Value).ToListAsync();
            var enUso = usadosEnPagos.Concat(usadosEnAnticipos).ToHashSet();

            var anulados = new List<string>();
            foreach (var cheque in vigentes.Where(c => !enUso.Contains(c.Id)))
            {
                var estadoPrevio = cheque.Estado;
                cheque.Estado = EstadoCheque.Anulado;
                var nota = $"Anulado por {usuario}: {texto}";
                cheque.Observaciones = string.IsNullOrWhiteSpace(cheque.Observaciones)
                    ? nota
                    : $"{cheque.Observaciones.Trim()} | {nota}";
                if (cheque.Observaciones.Length > 500)
                    cheque.Observaciones = cheque.Observaciones[^500..];
                _auditoria.AgregarEvento("Cheques", "AnularChequeHeredado", $"Cheque:{cheque.Id}",
                    $"Numero={cheque.Numero}; Proveedor={proveedorId}; EstadoPrevio={estadoPrevio}; Monto={cheque.Monto:0.00}; Motivo={texto}; Usuario={usuario}");
                anulados.Add(cheque.Numero);
            }

            if (anulados.Count > 0)
            {
                try
                {
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateConcurrencyException)
                {
                    throw new InvalidOperationException(
                        "Otro usuario cambió uno de los cheques. Recargá la página y volvé a intentar.");
                }
            }
            if (transaccion != null) await transaccion.CommitAsync();

            _logger.LogInformation("Cheques heredados del proveedor {ProveedorId} anulados: {Cantidad}", proveedorId, anulados.Count);
            return new AnulacionChequesHeredados(
                anulados,
                vigentes.Where(c => enUso.Contains(c.Id)).Select(c => c.Numero).ToList());
        }

        public async Task<bool> NumeroExisteAsync(string numero, int? excludeId = null)
        {
            return await _context.Cheques
                .AnyAsync(c =>
                    c.Numero == numero &&
                    !c.IsDeleted &&
                    (excludeId == null || c.Id != excludeId.Value));
        }

        #endregion
    }
}