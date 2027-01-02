using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Models;

namespace TheBuryProject.Services.Interfaces
{
    // Tanda 7 de Proveedores: las lecturas de la cuenta corriente, del pago y del adelanto (ver CuentaPorPagarService.CuentaCorriente.cs).
    public partial interface ICuentaPorPagarService
    {
        Task<AnticipoProveedorItem?> ObtenerAnticipoAsync(int anticipoId);
        Task<PagoProveedorItem?> ObtenerPagoAsync(int pagoId);
        Task<EstadoCuentaProveedor?> ObtenerEstadoCuentaAsync(int proveedorId);
    }
}
