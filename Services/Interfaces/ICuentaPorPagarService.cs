using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Models;

namespace TheBuryProject.Services.Interfaces
{
    /// <summary>
    /// D-03: libro administrativo de cuentas por pagar a proveedores (comprobantes, pagos, imputaciones y
    /// notas de crédito). Registro puro: NO mueve Caja, NO toca stock ni costo de producto, NO calcula IVA
    /// crédito fiscal y NO emite comprobantes fiscales; los importes son los informados por el proveedor.
    /// Cada operación que cambia saldos corre en una transacción que serializa por proveedor.
    /// </summary>
    public interface ICuentaPorPagarService
    {
        // ---------- escrituras ----------
        Task<ResultadoCxp> RegistrarComprobanteAsync(ComprobanteProveedorRequest request, string usuario);

        /// <summary>Anula (no borra) un comprobante sin imputaciones vigentes. Exige motivo.</summary>
        Task<ResultadoCxp> AnularComprobanteAsync(int comprobanteId, string? motivo, string usuario);

        /// <summary>
        /// Registra un pago y lo imputa a facturas/notas de débito del mismo proveedor. La suma de las imputaciones
        /// debe igualar el monto del pago y ninguna puede superar el saldo del comprobante.
        /// </summary>
        Task<ResultadoCxp> RegistrarPagoAsync(PagoProveedorRequest request, string usuario);

        /// <summary>Contra-registro: el pago queda como historia y deja de contar para los saldos.</summary>
        Task<ResultadoCxp> AnularPagoAsync(int pagoId, string? motivo, string usuario);

        /// <summary>Aplica una nota de crédito a facturas/notas de débito del mismo proveedor.</summary>
        Task<ResultadoCxp> ImputarNotaCreditoAsync(
            int notaCreditoId, IReadOnlyList<ImputacionRequest> imputaciones, string? claveIdempotencia, string usuario);

        Task<ResultadoCxp> AnularImputacionNotaCreditoAsync(int imputacionId, string? motivo, string usuario);

        /// <summary>Ids de la nota de crédito y del comprobante de una aplicación (null si no existe). Para redirigir a un comprobante real.</summary>
        Task<(int NotaCreditoId, int ComprobanteId)?> ObtenerComprobantesDeImputacionAsync(int imputacionId);

        // ---------- anticipos (D-03 Tesorería, R-09) ----------
        /// <summary>Registra un anticipo a proveedor: egreso de un origen de fondos que queda como saldo a favor.</summary>
        Task<ResultadoCxp> RegistrarAnticipoAsync(AnticipoProveedorRequest request, string usuario);

        /// <summary>Anula un anticipo sin aplicaciones vigentes (contra-registro con motivo). Libera su cheque, si tenía.</summary>
        Task<ResultadoCxp> AnularAnticipoAsync(int anticipoId, string? motivo, string usuario);

        /// <summary>Aplica un anticipo a una o varias facturas del mismo proveedor, sin superar su saldo a favor ni el saldo de cada factura.</summary>
        Task<ResultadoCxp> AplicarAnticipoAsync(
            int anticipoId, IReadOnlyList<ImputacionRequest> imputaciones, string? claveIdempotencia, string usuario);

        Task<ResultadoCxp> AnularAplicacionAnticipoAsync(int aplicacionId, string? motivo, string usuario);

        Task<AnticipoProveedorItem?> ObtenerAnticipoAsync(int anticipoId);

        Task<List<AnticipoProveedorItem>> ListarAnticiposAsync(int proveedorId);

        /// <summary>Anticipos vigentes con saldo a favor aún sin aplicar.</summary>
        Task<List<AnticipoProveedorItem>> ObtenerAnticiposConSaldoAsync(int proveedorId);

        // ---------- consultas ----------
        Task<ListadoComprobantesProveedor> ListarComprobantesAsync(FiltroComprobantesProveedor filtro);

        Task<ComprobanteProveedorDetalle?> ObtenerComprobanteAsync(int comprobanteId);

        /// <summary>Facturas y notas de débito vigentes con saldo, ordenadas por vencimiento (las más urgentes primero).</summary>
        Task<List<ComprobanteProveedorItem>> ObtenerPendientesAsync(int proveedorId);

        /// <summary>Notas de crédito vigentes con importe aún sin aplicar.</summary>
        Task<List<ComprobanteProveedorItem>> ObtenerNotasCreditoConSaldoAsync(int proveedorId);

        Task<PagoProveedorItem?> ObtenerPagoAsync(int pagoId);

        Task<List<PagoProveedorItem>> ListarPagosAsync(int proveedorId);

        Task<EstadoCuentaProveedor?> ObtenerEstadoCuentaAsync(int proveedorId);

        /// <summary>
        /// «Le debés» con su desglose (S-02): la misma cifra que el saldo neto de la cuenta corriente, sin armar el libro.
        /// <paramref name="proveedorId"/> nulo = todos los proveedores.
        /// </summary>
        Task<DeudaConProveedor> ObtenerDeudaAsync(int? proveedorId = null);

        /// <summary>
        /// «Le debés» de varios proveedores en una lectura (S-01, S-15: el listado y la ficha), con la misma regla que
        /// <see cref="ObtenerDeudaAsync"/>. Solo trae a los que tienen algún comprobante o anticipo vigente: el que no está no debe
        /// nada. <paramref name="proveedorIds"/> nulo = todos.
        /// </summary>
        Task<IReadOnlyDictionary<int, DeudaConProveedor>> ObtenerDeudaPorProveedorAsync(IReadOnlyCollection<int>? proveedorIds = null);

        /// <summary>Antigüedad de deuda al día comercial actual; <paramref name="proveedorId"/> nulo = todos los proveedores.</summary>
        Task<AntiguedadDeuda> ObtenerAntiguedadAsync(int? proveedorId = null);

        Task<List<ProveedorOpcion>> ObtenerProveedoresAsync();

        Task<ProveedorOpcion?> ObtenerProveedorAsync(int proveedorId);

        /// <summary>El CUIT del proveedor tal como está guardado (null si no existe), para mostrarlo junto a su nombre en el pago.</summary>
        Task<string?> ObtenerCuitProveedorAsync(int proveedorId);

        Task<List<OrdenCompraOpcion>> ObtenerOrdenesCompraAsync(int proveedorId);

        /// <summary>Resuelve el proveedor de una orden de compra (para prellenar el alta desde la orden).</summary>
        Task<int?> ObtenerProveedorDeOrdenCompraAsync(int ordenCompraId);

        /// <summary>Cheques del proveedor (solo referencia para el pago).</summary>
        Task<List<ChequeOpcion>> ObtenerChequesAsync(int proveedorId);

        // ---------- operaciones recientes (B-1: aviso al abrir un formulario de dinero) ----------
        /// <summary>El pago o anticipo no anulado más reciente del proveedor, registrado en los últimos 15 minutos (por fecha de alta).</summary>
        Task<OperacionRecienteCxp?> ObtenerEgresoRecienteAsync(int proveedorId);

        /// <summary>La última aplicación no anulada del anticipo en los últimos 15 minutos, con todas las facturas de ese envío.</summary>
        Task<OperacionRecienteCxp?> ObtenerAplicacionRecienteDeAnticipoAsync(int anticipoId);

        /// <summary>La última aplicación no anulada de la nota de crédito en los últimos 15 minutos, con todas las facturas de ese envío.</summary>
        Task<OperacionRecienteCxp?> ObtenerAplicacionRecienteDeNotaCreditoAsync(int notaCreditoId);

        // ---------- formulario del comprobante (tanda 5: lecturas, no validan ni bloquean) ----------
        /// <summary>El proveedor con su CUIT y si está activo, para el título del comprobante; null si no existe.</summary>
        Task<ProveedorDelComprobante?> ObtenerProveedorDelComprobanteAsync(int proveedorId);

        /// <summary>B-3: comprobantes vigentes del proveedor y tipo con los mismos dígitos significativos en el número (solo avisa).</summary>
        Task<List<ComprobanteParecido>> BuscarComprobantesParecidosAsync(int proveedorId, TipoComprobanteProveedor tipo, string? numero);

        /// <summary>S-05: la orden pedida (primera) y las otras del proveedor sin factura vigente, con sus importes y lo recibido.</summary>
        Task<List<OrdenParaFacturar>> ObtenerOrdenesParaFacturarAsync(int ordenCompraId);
    }
}
