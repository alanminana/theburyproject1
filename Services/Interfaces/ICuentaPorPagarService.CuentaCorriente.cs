using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Models;

namespace TheBuryProject.Services.Interfaces
{
    // Tanda 7 de Proveedores: las lecturas de la cuenta corriente, del pago y del adelanto (ver CuentaPorPagarService.CuentaCorriente.cs).
    public partial interface ICuentaPorPagarService
    {
        Task<AnticipoProveedorItem?> ObtenerAnticipoAsync(int anticipoId);
        Task<PagoProveedorItem?> ObtenerPagoAsync(int pagoId);

        /// <summary>
        /// La cuenta corriente del proveedor. Sin <paramref name="consulta"/>, todos los movimientos en una sola página, como siempre.
        /// Con ella, los del período y la página pedidos, con el saldo anterior y el de cada página calculados acá (S-12).
        /// </summary>
        Task<EstadoCuentaProveedor?> ObtenerEstadoCuentaAsync(int proveedorId, ConsultaEstadoCuenta? consulta = null);
    }
}
