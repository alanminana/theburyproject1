using TheBuryProject.Models.Enums;

namespace TheBuryProject.Services.Models
{
    /// <summary>Resultado de una operación del libro de cuentas por pagar (D-03).</summary>
    public sealed record ResultadoCxp(bool Ok, string? Error = null, int? Id = null, bool YaRegistrado = false)
    {
        public static ResultadoCxp Exito(int? id = null, bool yaRegistrado = false) => new(true, null, id, yaRegistrado);
        public static ResultadoCxp Falla(string error) => new(false, error);
    }

    public class ComprobanteProveedorRequest
    {
        public int ProveedorId { get; set; }
        public int? OrdenCompraId { get; set; }
        public TipoComprobanteProveedor Tipo { get; set; } = TipoComprobanteProveedor.Factura;
        public string? NumeroComprobante { get; set; }
        public DateTime? FechaEmision { get; set; }
        public DateTime? FechaVencimiento { get; set; }
        [TheBuryProject.Validation.MontoSinAmbiguedad]
        public decimal ImporteNeto { get; set; }
        [TheBuryProject.Validation.MontoSinAmbiguedad]
        public decimal ImporteIva { get; set; }
        [TheBuryProject.Validation.MontoSinAmbiguedad]
        public decimal ImporteTotal { get; set; }
        public string? Observaciones { get; set; }
    }

    /// <summary>Parte de un pago (o de una nota de crédito) aplicada a un comprobante. Monto vacío o 0 = fila ignorada.</summary>
    public class ImputacionRequest
    {
        public int ComprobanteId { get; set; }
        [TheBuryProject.Validation.MontoSinAmbiguedad]
        public decimal? Monto { get; set; }
    }

    public class PagoProveedorRequest
    {
        public int ProveedorId { get; set; }
        public DateTime? Fecha { get; set; }
        public MedioPagoProveedor Medio { get; set; } = MedioPagoProveedor.Transferencia;
        [TheBuryProject.Validation.MontoSinAmbiguedad]
        public decimal Monto { get; set; }
        public string? Referencia { get; set; }
        public int? ChequeId { get; set; }
        /// <summary>Origen de los fondos (Tesorería administrativa). Obligatorio.</summary>
        public int? OrigenFondosId { get; set; }
        public string? Observaciones { get; set; }
        /// <summary>Token por formulario: reenviar el mismo formulario no registra un segundo pago.</summary>
        public string? ClaveIdempotencia { get; set; }
        public List<ImputacionRequest> Imputaciones { get; set; } = new();
    }

    public class FiltroComprobantesProveedor
    {
        public int? ProveedorId { get; set; }
        public EstadoComprobanteProveedor? Estado { get; set; }
        public TipoComprobanteProveedor? Tipo { get; set; }
        /// <summary>Solo facturas/notas de débito con saldo y vencimiento anterior al día comercial de hoy.</summary>
        public bool SoloVencidos { get; set; }
        /// <summary>Solo facturas/notas de débito con saldo: sin pagar o con pago parcial, vencidas o no.</summary>
        public bool SoloPorPagar { get; set; }
        /// <summary>Tanda 7 de Proveedores (S-09): solo notas de crédito vigentes con saldo, las que todavía no se usaron del todo.</summary>
        public bool SoloNotasCreditoSinUsar { get; set; }
        public DateTime? VencimientoDesde { get; set; }
        public DateTime? VencimientoHasta { get; set; }
        /// <summary>Número del comprobante, o razón social o nombre de fantasía del proveedor (P-21).</summary>
        public string? Busqueda { get; set; }
        public int Pagina { get; set; } = 1;
        public int TamanoPagina { get; set; } = 25;

        /// <summary>
        /// Lo que falta pagar va por vencimiento: el más cercano primero y lo que no vence al final. Lo demás (pagadas, todas, notas
        /// de crédito y anuladas), por la emisión más reciente.
        /// </summary>
        public bool OrdenaPorVencimiento => SoloPorPagar || SoloVencidos
            || (!SoloNotasCreditoSinUsar && Estado is EstadoComprobanteProveedor.Pendiente or EstadoComprobanteProveedor.ParcialmentePagado);

        /// <summary>
        /// Un estado elegido en «Más filtros» reemplaza al filtro rápido cuando juntos no pueden traer nada: «Por pagar» y «Vencidas»
        /// viajan ocultos en el formulario, y con «Notas de crédito sin usar», «Pagada o aplicada» o «Anulada» la lista quedaría
        /// vacía. «Sin pagar» o «Pago parcial» con «Vencidas» sí se combinan. Cambia este mismo filtro (lo lee la pantalla) y lo devuelve.
        /// </summary>
        public FiltroComprobantesProveedor SinContradicciones()
        {
            if (SoloNotasCreditoSinUsar && Estado is EstadoComprobanteProveedor.Pagado or EstadoComprobanteProveedor.Anulado)
                Estado = null;
            if (SoloNotasCreditoSinUsar || Estado is EstadoComprobanteProveedor.Pagado or EstadoComprobanteProveedor.Anulado)
            {
                SoloPorPagar = false;
                SoloVencidos = false;
            }
            return this;
        }
    }

    /// <summary>
    /// Tanda 7 de Proveedores (P-33): cuántos comprobantes traen las dos colas de trabajo, «Por pagar» y «Vencidas», con la búsqueda, el
    /// proveedor, el tipo y las fechas elegidos. Cada cifra es la misma que daría la lista con ese filtro.
    /// </summary>
    public class ConteosComprobantesProveedor
    {
        public int PorPagar { get; set; }
        public int Vencidas { get; set; }
    }

    public class ComprobanteProveedorItem
    {
        public int Id { get; set; }
        public int ProveedorId { get; set; }
        public string ProveedorNombre { get; set; } = string.Empty;
        public TipoComprobanteProveedor Tipo { get; set; }
        public string NumeroComprobante { get; set; } = string.Empty;
        public DateTime FechaEmision { get; set; }
        public DateTime? FechaVencimiento { get; set; }
        public decimal ImporteTotal { get; set; }
        public decimal SaldoPendiente { get; set; }
        public EstadoComprobanteProveedor Estado { get; set; }
        /// <summary>Días de atraso respecto del día comercial (0 si no está vencido o no corresponde).</summary>
        public int DiasVencido { get; set; }
        public bool EsDeuda => Tipo != TipoComprobanteProveedor.NotaCredito;
    }

    public class ListadoComprobantesProveedor
    {
        public List<ComprobanteProveedorItem> Items { get; set; } = new();
        public int Total { get; set; }
        public int Pagina { get; set; }
        public int TamanoPagina { get; set; }
        /// <summary>Suma de saldos de facturas/notas de débito vigentes que cumplen el filtro (no solo la página).</summary>
        public decimal SaldoDeuda { get; set; }
        public int TotalPaginas => TamanoPagina <= 0 ? 1 : Math.Max(1, (int)Math.Ceiling(Total / (double)TamanoPagina));
        /// <summary>Los filtros rápidos con su cantidad (tanda 7).</summary>
        public ConteosComprobantesProveedor Conteos { get; set; } = new();
        /// <summary>Si la lista va por vencimiento (<see cref="FiltroComprobantesProveedor.OrdenaPorVencimiento"/>) o por emisión.</summary>
        public bool PorVencimiento { get; set; }
    }

    public class ImputacionPagoItem
    {
        public int PagoId { get; set; }
        public int ComprobanteId { get; set; }
        public string ComprobanteNumero { get; set; } = string.Empty;
        public DateTime FechaPago { get; set; }
        public MedioPagoProveedor Medio { get; set; }
        public decimal Monto { get; set; }
        public bool PagoAnulado { get; set; }
    }

    public class ImputacionNotaCreditoItem
    {
        public int Id { get; set; }
        public int NotaCreditoId { get; set; }
        public string NotaCreditoNumero { get; set; } = string.Empty;
        public int ComprobanteId { get; set; }
        public string ComprobanteNumero { get; set; } = string.Empty;
        public decimal Monto { get; set; }
        public DateTime Fecha { get; set; }
        public bool Anulada { get; set; }
        public string? MotivoAnulacion { get; set; }
    }

    /// <summary>Parte de un anticipo aplicada a un comprobante, vista desde el comprobante (DEF-03).</summary>
    public class AnticipoAplicadoItem
    {
        public int AnticipoId { get; set; }
        public DateTime FechaAnticipo { get; set; }
        public MedioPagoProveedor Medio { get; set; }
        public decimal Monto { get; set; }
        /// <summary>La aplicación o su anticipo están anulados: no descuenta saldo ni impide anular el comprobante.</summary>
        public bool Anulada { get; set; }
    }

    public class ComprobanteProveedorDetalle
    {
        public ComprobanteProveedorItem Cabecera { get; set; } = new();
        public decimal ImporteNeto { get; set; }
        public decimal ImporteIva { get; set; }
        public int? OrdenCompraId { get; set; }
        public string? OrdenCompraNumero { get; set; }
        public string? Observaciones { get; set; }
        public string? CreadoPor { get; set; }
        public DateTime CreadoEn { get; set; }
        public string? AnuladoPor { get; set; }
        public DateTime? FechaAnulacion { get; set; }
        public string? MotivoAnulacion { get; set; }
        public List<ImputacionPagoItem> Pagos { get; set; } = new();
        /// <summary>Anticipos aplicados a este comprobante, incluidas las aplicaciones anuladas.</summary>
        public List<AnticipoAplicadoItem> Anticipos { get; set; } = new();
        /// <summary>Notas de crédito aplicadas a este comprobante (si es deuda) o aplicaciones de esta NC (si es NC).</summary>
        public List<ImputacionNotaCreditoItem> NotasCredito { get; set; } = new();
    }

    public partial class PagoProveedorItem
    {
        public int Id { get; set; }
        public int ProveedorId { get; set; }
        public string ProveedorNombre { get; set; } = string.Empty;
        public DateTime Fecha { get; set; }
        public MedioPagoProveedor Medio { get; set; }
        public decimal Monto { get; set; }
        public string? Referencia { get; set; }
        public int? ChequeId { get; set; }
        public string? ChequeNumero { get; set; }
        public int? OrigenFondosId { get; set; }
        public string? OrigenFondosNombre { get; set; }
        public string? Observaciones { get; set; }
        public bool Anulado { get; set; }
        public string? AnuladoPor { get; set; }
        public DateTime? FechaAnulacion { get; set; }
        public string? MotivoAnulacion { get; set; }
        public string? CreadoPor { get; set; }
        public List<ImputacionPagoItem> Imputaciones { get; set; } = new();
    }

    public enum TipoMovimientoCuentaPorPagar
    {
        Factura = 1,
        NotaDebito = 2,
        NotaCredito = 3,
        Pago = 4,
        AnulacionPago = 5,
        AnulacionComprobante = 6,
        Anticipo = 7,
        AnulacionAnticipo = 8
    }

    public partial class MovimientoCuentaPorPagar
    {
        public DateTime Fecha { get; set; }
        public TipoMovimientoCuentaPorPagar Tipo { get; set; }
        public string Descripcion { get; set; } = string.Empty;
        /// <summary>Aumenta la deuda con el proveedor.</summary>
        public decimal Debe { get; set; }
        /// <summary>Reduce la deuda con el proveedor.</summary>
        public decimal Haber { get; set; }
        public decimal SaldoCorrido { get; set; }
        public int? ComprobanteId { get; set; }
        public int? PagoId { get; set; }
        public int? AnticipoId { get; set; }
    }

    public partial class EstadoCuentaProveedor
    {
        public int ProveedorId { get; set; }
        public string ProveedorNombre { get; set; } = string.Empty;
        public string? ProveedorCuit { get; set; }
        public List<MovimientoCuentaPorPagar> Movimientos { get; set; } = new();
        /// <summary>Deuda neta con el proveedor: facturas y notas de débito menos notas de crédito menos pagos vigentes.</summary>
        public decimal SaldoNeto { get; set; }
        /// <summary>Suma de saldos pendientes de facturas y notas de débito.</summary>
        public decimal SaldoComprobantes { get; set; }
        /// <summary>Notas de crédito vigentes aún sin aplicar a facturas.</summary>
        public decimal NotasCreditoSinAplicar { get; set; }
        /// <summary>Anticipos vigentes con saldo a favor aún sin aplicar a facturas (ya forman parte del saldo neto).</summary>
        public decimal AnticiposSinAplicar { get; set; }
    }

    public class AntiguedadDeudaProveedor
    {
        public int ProveedorId { get; set; }
        public string ProveedorNombre { get; set; } = string.Empty;
        /// <summary>No vencido (incluye vence hoy y los comprobantes sin fecha de vencimiento).</summary>
        public decimal PorVencer { get; set; }
        public decimal Vencido1a30 { get; set; }
        public decimal Vencido31a60 { get; set; }
        public decimal VencidoMas60 { get; set; }
        /// <summary>Facturas y notas de débito sin pagar (la suma de los tramos). Lo que está a favor no se descuenta.</summary>
        public decimal Total => PorVencer + Vencido1a30 + Vencido31a60 + VencidoMas60;
        /// <summary>Notas de crédito y anticipos vigentes con saldo sin aplicar: lo mismo que resta «Le debés».</summary>
        public decimal AFavorSinAplicar { get; set; }
    }

    public class AntiguedadDeuda
    {
        public DateTime FechaCorte { get; set; }
        public List<AntiguedadDeudaProveedor> Proveedores { get; set; } = new();
        public decimal PorVencer => Proveedores.Sum(p => p.PorVencer);
        public decimal Vencido1a30 => Proveedores.Sum(p => p.Vencido1a30);
        public decimal Vencido31a60 => Proveedores.Sum(p => p.Vencido31a60);
        public decimal VencidoMas60 => Proveedores.Sum(p => p.VencidoMas60);
        public decimal Total => Proveedores.Sum(p => p.Total);
        public decimal AFavorSinAplicar => Proveedores.Sum(p => p.AFavorSinAplicar);
    }

    /// <summary>
    /// «Le debés» (D11 A, S-02 de Proveedores): la deuda neta con un proveedor, o con todos, y su desglose. Es la misma cifra que
    /// el saldo neto de la cuenta corriente (facturas y notas de débito, menos notas de crédito, pagos y anticipos vigentes): lo que
    /// falta pagar de las facturas, menos lo que está a favor sin usar.
    /// </summary>
    public class DeudaConProveedor
    {
        /// <summary>Saldo de las facturas y notas de débito vigentes: lo que falta pagar de cada una.</summary>
        public decimal FacturasSinPagar { get; set; }
        /// <summary>Cuántas facturas y notas de débito tienen saldo.</summary>
        public int FacturasSinPagarCantidad { get; set; }
        /// <summary>Notas de crédito vigentes, por lo que todavía no se usó en facturas.</summary>
        public decimal NotasCreditoSinUsar { get; set; }
        /// <summary>Anticipos vigentes, por lo que todavía no se usó en facturas.</summary>
        public decimal AnticiposSinUsar { get; set; }
        /// <summary>La parte de «Facturas sin pagar» con el vencimiento antes de hoy.</summary>
        public decimal Vencido { get; set; }
        /// <summary>La parte de «Facturas sin pagar» que vence de hoy a 7 días.</summary>
        public decimal VenceEn7Dias { get; set; }
        /// <summary>Lo que está a favor sin usar: notas de crédito y anticipos.</summary>
        public decimal AFavorSinUsar => NotasCreditoSinUsar + AnticiposSinUsar;
        /// <summary>«Le debés»: negativo si lo que está a favor supera a las facturas sin pagar («Tenés a favor»).</summary>
        public decimal LeDebes => FacturasSinPagar - AFavorSinUsar;
    }

    public record ProveedorOpcion(int Id, string Nombre);

    public record OrdenCompraOpcion(int Id, string Numero);

    public record ChequeOpcion(int Id, string Descripcion);

    // ---------------- D-03 Tesorería administrativa: orígenes de fondos y anticipos ----------------

    public class OrigenFondosRequest
    {
        public int? Id { get; set; }
        public string? Codigo { get; set; }
        public string? Nombre { get; set; }
        public TipoOrigenFondos Tipo { get; set; } = TipoOrigenFondos.Otro;
        public string? Descripcion { get; set; }
        public bool Activo { get; set; } = true;
        public int Orden { get; set; }
        /// <summary>Control de concurrencia optimista (solo en edición).</summary>
        public byte[]? RowVersion { get; set; }
    }

    public class OrigenFondosItem
    {
        public int Id { get; set; }
        public string Codigo { get; set; } = string.Empty;
        public string Nombre { get; set; } = string.Empty;
        public TipoOrigenFondos Tipo { get; set; }
        public string? Descripcion { get; set; }
        public bool Activo { get; set; }
        public int Orden { get; set; }
        public byte[] RowVersion { get; set; } = Array.Empty<byte>();
        /// <summary>Cantidad de pagos y anticipos vigentes o anulados que lo usan (si &gt; 0 no se borra: se desactiva).</summary>
        public int Movimientos { get; set; }
    }

    /// <summary>Egresos vigentes (pagos y anticipos no anulados) de un origen de fondos en un período.</summary>
    public class EgresosOrigenFondos
    {
        public int? OrigenFondosId { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public decimal Pagos { get; set; }
        public decimal Anticipos { get; set; }
        public decimal Total => Pagos + Anticipos;
        public int Cantidad { get; set; }
    }

    public class ResumenTesoreria
    {
        public DateTime Desde { get; set; }
        public DateTime Hasta { get; set; }
        public List<EgresosOrigenFondos> Origenes { get; set; } = new();
        public decimal Total => Origenes.Sum(o => o.Total);
    }

    public class AnticipoProveedorRequest
    {
        public int ProveedorId { get; set; }
        public DateTime? Fecha { get; set; }
        [TheBuryProject.Validation.MontoSinAmbiguedad]
        public decimal Monto { get; set; }
        public int? OrigenFondosId { get; set; }
        public MedioPagoProveedor Medio { get; set; } = MedioPagoProveedor.Transferencia;
        public string? Referencia { get; set; }
        public int? ChequeId { get; set; }
        public string? Observaciones { get; set; }
        public string? ClaveIdempotencia { get; set; }
    }

    public class AnticipoAplicacionItem
    {
        public int Id { get; set; }
        public int AnticipoId { get; set; }
        public int ComprobanteId { get; set; }
        public string ComprobanteNumero { get; set; } = string.Empty;
        public decimal Monto { get; set; }
        public DateTime Fecha { get; set; }
        public bool Anulada { get; set; }
        public string? MotivoAnulacion { get; set; }
    }

    public partial class AnticipoProveedorItem
    {
        public int Id { get; set; }
        public int ProveedorId { get; set; }
        public string ProveedorNombre { get; set; } = string.Empty;
        public DateTime Fecha { get; set; }
        public decimal Monto { get; set; }
        /// <summary>Saldo a favor aún sin aplicar (0 si está anulado).</summary>
        public decimal SaldoSinAplicar { get; set; }
        public int OrigenFondosId { get; set; }
        public string OrigenFondosNombre { get; set; } = string.Empty;
        public MedioPagoProveedor Medio { get; set; }
        public string? Referencia { get; set; }
        public int? ChequeId { get; set; }
        public string? ChequeNumero { get; set; }
        public string? Observaciones { get; set; }
        public bool Anulado { get; set; }
        public string? AnuladoPor { get; set; }
        public DateTime? FechaAnulacion { get; set; }
        public string? MotivoAnulacion { get; set; }
        public string? CreadoPor { get; set; }
        public List<AnticipoAplicacionItem> Aplicaciones { get; set; } = new();
    }
}
