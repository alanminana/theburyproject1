using TheBuryProject.Services.Models;

namespace TheBuryProject.Services.Interfaces
{
    /// <summary>
    /// D-03 Tesorería administrativa: catálogo configurable de orígenes de fondos y resumen de egresos por origen. Separada de la Caja de
    /// ventas: no abre ni cierra cajas, no registra movimientos de Caja y no calcula saldos (solo identifica y suma los egresos
    /// administrativos vigentes: pagos y anticipos a proveedores no anulados).
    /// </summary>
    public interface ITesoreriaService
    {
        Task<List<OrigenFondosItem>> ListarOrigenesAsync(bool soloActivos = false);
        Task<OrigenFondosItem?> ObtenerOrigenAsync(int id);
        /// <summary>Alta (Id nulo) o edición (con RowVersion) de un origen. Código único sin distinguir mayúsculas ni espacios.</summary>
        Task<ResultadoCxp> GuardarOrigenAsync(OrigenFondosRequest request, string usuario);
        /// <summary>Baja lógica; un origen con pagos o anticipos no se borra (se desactiva).</summary>
        Task<ResultadoCxp> EliminarOrigenAsync(int id, string usuario);
        Task<ResumenTesoreria> ObtenerResumenAsync(DateTime? desde, DateTime? hasta);
        /// <summary>
        /// «Pagos hechos» (tanda 7 de Proveedores, P-22): los pagos y adelantos del período del resumen, anulados incluidos y marcados, con su
        /// proveedor y su cuenta, del más nuevo al más viejo, por cuenta y por búsqueda, en páginas. <see cref="PagosHechosPagina.Suma"/> suma
        /// lo que coincide sin los anulados: el mismo criterio que el resumen. Solo lee: no calcula saldos ni toca la Caja.
        /// </summary>
        Task<PagosHechosPagina> ListarPagosHechosAsync(PagosHechosFiltro filtro);
        /// <summary>
        /// S-03: el origen activo del último pago o anticipo que registró <paramref name="usuario"/> (anulado o no: es el que usó), o
        /// null si no registró ninguno o ese origen ya no está activo. Solo ordena la lista del pago: nunca lo elige.
        /// </summary>
        Task<int?> ObtenerUltimoOrigenUsadoAsync(string usuario);
    }
}
