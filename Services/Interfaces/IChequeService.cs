using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Services.Interfaces
{
    public interface IChequeService
    {
        Task<IEnumerable<Cheque>> GetAllAsync();
        Task<Cheque?> GetByIdAsync(int id);
        Task<Cheque> CreateAsync(Cheque cheque);
        Task<Cheque> UpdateAsync(Cheque cheque);
        Task<bool> DeleteAsync(int id);

        Task<IEnumerable<Cheque>> SearchAsync(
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
            string? orderDirection = "asc");

        Task<IEnumerable<Cheque>> GetByProveedorIdAsync(int proveedorId);
        Task<IEnumerable<Cheque>> GetByOrdenCompraIdAsync(int ordenCompraId);
        Task<IEnumerable<Cheque>> GetVencidosAsync();
        Task<IEnumerable<Cheque>> GetPorVencerAsync(int dias = 7);
        Task<bool> CambiarEstadoAsync(int id, EstadoCheque nuevoEstado);
        Task<bool> NumeroExisteAsync(string numero, int? excludeId = null);

        /// <summary>B-6: anula, con motivo y auditoría, los cheques emitidos heredados vigentes del proveedor que no respaldan un pago.</summary>
        Task<AnulacionChequesHeredados> AnularHeredadosVigentesAsync(int proveedorId, string? motivo, string usuario);
    }

    /// <summary>
    /// Resultado de <see cref="IChequeService.AnularHeredadosVigentesAsync"/>: los números anulados y los vigentes que quedaron porque
    /// respaldan un pago o un anticipo vigente (hay que anular primero ese pago).
    /// </summary>
    public sealed record AnulacionChequesHeredados(IReadOnlyList<string> Anulados, IReadOnlyList<string> EnUso);
}