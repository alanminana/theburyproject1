using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Services.Interfaces
{
    /// <summary>
    /// Servicio centralizado para gestión de cajas, aperturas, movimientos y cierres
    /// </summary>
    public interface ICajaService
    {
        #region CRUD de Cajas

        Task<List<Caja>> ObtenerTodasCajasAsync();
        Task<Caja?> ObtenerCajaPorIdAsync(int id);
        Task<Caja> CrearCajaAsync(CajaViewModel model);
        Task<Caja> ActualizarCajaAsync(int id, CajaViewModel model);
        Task EliminarCajaAsync(int id, byte[]? rowVersion = null);
        Task<bool> ExisteCodigoCajaAsync(string codigo, int? cajaIdExcluir = null);

        #endregion

        #region Apertura de Caja

        Task<AperturaCaja> AbrirCajaAsync(AbrirCajaViewModel model, string usuario);

        /// <summary>
        /// Efectivo contado en el cierre más reciente de la caja, o null si nunca cerró.
        /// Se usa como fondo inicial por defecto al abrir (editable por el usuario).
        /// </summary>
        Task<decimal?> ObtenerUltimoEfectivoCierreAsync(int cajaId);

        Task<AperturaCaja?> ObtenerAperturaActivaAsync(int cajaId);
        Task<AperturaCaja?> ObtenerAperturaPorIdAsync(int id);
        Task<List<AperturaCaja>> ObtenerAperturasAbiertasAsync();
        Task<bool> TieneCajaAbiertaAsync(int cajaId);
        Task<AperturaCaja?> ObtenerAperturaActivaParaUsuarioAsync(string usuario);
        
        /// <summary>
        /// Verifica si existe al menos una caja abierta en el sistema.
        /// Usado para validar que se pueden realizar ventas.
        /// </summary>
        Task<bool> ExisteAlgunaCajaAbiertaAsync();

        #endregion

        #region Movimientos de Caja

        Task<MovimientoCaja> RegistrarMovimientoAsync(MovimientoCajaViewModel model, string usuario);
        Task<List<MovimientoCaja>> ObtenerMovimientosDeAperturaAsync(int aperturaId);
        Task<decimal> CalcularSaldoActualAsync(int aperturaId);

        /// <summary>
        /// Calcula el saldo real de caja: solo dinero efectivamente acreditado.
        /// Incluye ingresos Acreditados (o sin estado), egresos sin estado, y
        /// egresos ReversionVenta solo si el ingreso original era Acreditado.
        /// </summary>
        Task<decimal> CalcularSaldoRealAsync(int aperturaId);

        /// <summary>
        /// Marca un movimiento de ingreso como Acreditado.
        /// Solo admite la transición Pendiente → Acreditado.
        /// </summary>
        Task<MovimientoCaja> AcreditarMovimientoAsync(int movimientoId, string usuario);

        /// <summary>
        /// Registra automáticamente el movimiento de caja para una venta confirmada.
        /// Solo aplica para ventas de contado (Efectivo, Tarjeta, Cheque, Transferencia, MercadoPago).
        /// Las ventas a crédito personal no generan ingreso inmediato (se cobra por cuotas).
        /// </summary>
        /// <param name="ventaId">ID de la venta</param>
        /// <param name="ventaNumero">Número de la venta (para referencia)</param>
        /// <param name="monto">Monto total de la venta</param>
        /// <param name="tipoPago">Tipo de pago de la venta</param>
        /// <param name="usuario">Usuario que confirma la venta</param>
        /// <returns>MovimientoCaja creado, o null si no aplica (ej: crédito personal)</returns>
        Task<MovimientoCaja?> RegistrarMovimientoVentaAsync(
            int ventaId,
            string ventaNumero,
            decimal monto,
            TipoPago tipoPago,
            string usuario);

        /// <summary>
        /// Obtiene la primera apertura de caja activa disponible para registrar una venta.
        /// </summary>
        Task<AperturaCaja?> ObtenerAperturaActivaParaVentaAsync();

        /// <summary>
        /// Registra automáticamente el movimiento de caja para el pago de una cuota de crédito.
        /// </summary>
        /// <param name="cuotaId">ID de la cuota pagada</param>
        /// <param name="creditoNumero">Número del crédito (para referencia)</param>
        /// <param name="numeroCuota">Número de la cuota</param>
        /// <param name="monto">Monto pagado</param>
        /// <param name="medioPago">Medio de pago (Efectivo, Tarjeta, etc.)</param>
        /// <param name="usuario">Usuario que registra el pago</param>
        /// <returns>MovimientoCaja creado, o null si no hay caja abierta</returns>
        Task<MovimientoCaja?> RegistrarMovimientoCuotaAsync(
            int cuotaId,
            string creditoNumero,
            int numeroCuota,
            decimal monto,
            string medioPago,
            string usuario);

        /// <summary>
        /// Registra el movimiento de caja del cobro de una cuota separando importe base y
        /// recargo/descuento del medio de pago. El monto del movimiento es base + recargo.
        /// Implementación default: delega en la sobrecarga simple (compatibilidad con stubs).
        /// </summary>
        Task<MovimientoCaja?> RegistrarMovimientoCuotaAsync(
            int cuotaId,
            string creditoNumero,
            int numeroCuota,
            decimal montoBase,
            decimal recargoMedioPago,
            TipoPago? tipoPago,
            string medioPago,
            string usuario)
            => RegistrarMovimientoCuotaAsync(
                cuotaId,
                creditoNumero,
                numeroCuota,
                montoBase + recargoMedioPago,
                medioPago,
                usuario);

        /// <summary>
        /// FIN-CAJA-4-P0 (H-CAJA-4). Igual que la sobrecarga anterior, pero la apertura candidata ya fue resuelta por
        /// el llamador ANTES de abrir su transacción. Dentro de una transacción SERIALIZABLE, volver a consultar "la
        /// apertura activa del usuario" deja un lock de rango compartido sobre <c>AperturasCaja</c> que, al convertirse
        /// en el lock de actualización de la apertura, forma un ciclo con el cierre de caja (deadlock 1205). El id es
        /// solo un candidato: bajo el lock se relee la apertura de la base y se exige que siga abierta, vigente y que
        /// pertenezca a <paramref name="usuario"/>; si no, se rechaza todo el cobro (nunca se elige otra caja).
        /// Implementación default: delega en la sobrecarga sin candidato (compatibilidad con stubs).
        /// </summary>
        Task<MovimientoCaja?> RegistrarMovimientoCuotaAsync(
            int cuotaId,
            string creditoNumero,
            int numeroCuota,
            decimal montoBase,
            decimal recargoMedioPago,
            TipoPago? tipoPago,
            string medioPago,
            string usuario,
            int aperturaIdCandidata)
            => RegistrarMovimientoCuotaAsync(
                cuotaId,
                creditoNumero,
                numeroCuota,
                montoBase,
                recargoMedioPago,
                tipoPago,
                medioPago,
                usuario);

        /// <summary>
        /// Registra automáticamente el movimiento de caja para un anticipo de crédito.
        /// El anticipo es un pago inicial que reduce el monto a financiar.
        /// </summary>
        /// <param name="creditoId">ID del crédito</param>
        /// <param name="creditoNumero">Número del crédito (para referencia)</param>
        /// <param name="montoAnticipo">Monto del anticipo</param>
        /// <param name="usuario">Usuario que registra el anticipo</param>
        /// <param name="ventaId">Venta dueña del anticipo (vínculo directo; ReferenciaId sigue siendo el crédito).
        /// Si ya existe un anticipo vigente para esa venta se devuelve sin duplicar.</param>
        /// <returns>MovimientoCaja creado; null solo si el anticipo es 0.</returns>
        /// <exception cref="InvalidOperationException">Anticipo mayor que 0 y el usuario no tiene caja abierta válida (FIN-ANT-P0).</exception>
        /// <summary>
        /// Fecha (UTC) del cierre vigente más reciente por caja, en una sola consulta agrupada.
        /// Excluye cierres y aperturas eliminados lógicamente. Si <paramref name="cajaIds"/> no es null,
        /// limita el resultado a esas cajas (visibilidad por padrón). Cajas sin cierres no aparecen.
        /// La implementación por defecto no está soportada: los stubs que no la usan siguen compilando.
        /// </summary>
        Task<Dictionary<int, DateTime>> ObtenerUltimosCierresPorCajaAsync(IReadOnlyCollection<int>? cajaIds = null)
            => throw new NotSupportedException();

        Task<MovimientoCaja?> RegistrarMovimientoAnticipoAsync(
            int creditoId,
            string creditoNumero,
            decimal montoAnticipo,
            string usuario,
            int? ventaId = null);

        /// <summary>
        /// Registra un contramovimiento de egreso en caja para neutralizar el ingreso
        /// generado por una venta que se está cancelando.
        /// Retorna null si la venta no tenía ingreso de caja (crédito personal, cotización, etc.)
        /// o si ya existía un contramovimiento previo (guard anti-duplicación).
        /// </summary>
        Task<MovimientoCaja?> RegistrarContramovimientoVentaAsync(
            int ventaId,
            string ventaNumero,
            string motivo,
            string usuario);

        /// <summary>
        /// Registra el egreso de caja por reembolso al cliente al completar una devolución.
        /// </summary>
        Task<MovimientoCaja> RegistrarMovimientoDevolucionAsync(
            int devolucionId,
            int ventaId,
            string ventaNumero,
            string devolucionNumero,
            decimal monto,
            string usuario);

        /// <summary>
        /// Registra en la caja abierta del usuario lo que paga el cliente cuando lo que se lleva en un cambio por otro producto vale más hoy que lo
        /// que devuelve. Solo <see cref="TipoPago.Efectivo"/> (caja física, acreditado) o <see cref="TipoPago.Transferencia"/> (pendiente de
        /// acreditar, como el cobro de una venta por transferencia). Sin VentaId ni recargos: no es un cobro de la venta de origen. Una sola vez
        /// por devolución (clave determinística). La implementación por defecto no está soportada: los stubs que no la usan siguen compilando.
        /// </summary>
        Task<MovimientoCaja> RegistrarCobroCambioProductoAsync(
            int devolucionId,
            string devolucionNumero,
            int ventaId,
            string ventaNumero,
            decimal monto,
            TipoPago medio,
            string usuario)
            => throw new NotSupportedException();

        #endregion

        #region Cierre de Caja

        Task<CierreCaja> CerrarCajaAsync(CerrarCajaViewModel model, string usuario);
        Task<CierreCaja?> ObtenerCierrePorIdAsync(int id);
        Task<List<CierreCaja>> ObtenerHistorialCierresAsync(
            int? cajaId = null,
            DateTime? fechaDesde = null,
            DateTime? fechaHasta = null);

        #endregion

        #region Reportes y Estadsticas

        Task<DetallesAperturaViewModel> ObtenerDetallesAperturaAsync(int aperturaId);
        Task<ReporteCajaViewModel> GenerarReporteCajaAsync(
            DateTime fechaDesde,
            DateTime fechaHasta,
            int? cajaId = null);
        Task<HistorialCierresViewModel> ObtenerEstadisticasCierresAsync(
            int? cajaId = null,
            DateTime? fechaDesde = null,
            DateTime? fechaHasta = null);

        #endregion
    }
}
