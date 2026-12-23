namespace TheBuryProject.Models.Enums
{
    /// <summary>
    /// Concepto del movimiento de caja
    /// </summary>
    public enum ConceptoMovimientoCaja
    {
        VentaEfectivo = 0,
        VentaTarjeta = 1,
        VentaCheque = 2,
        CobroCuota = 3,
        VentaTransferencia = 6,
        VentaMercadoPago = 7,
        VentaNotaCredito = 9,
        LiquidacionMercadoLibre = 8,
        CancelacionCredito = 4,
        AnticipoCredito = 5,
        GastoOperativo = 10,
        ExtraccionEfectivo = 11,
        DepositoEfectivo = 12,
        /// <summary>Acreditación de un cheque recibido cuya caja de origen ya cerró (ingreso bancario, no físico).</summary>
        AcreditacionCheque = 13,
        /// <summary>Contrapartida del rechazo de un cheque que ya estaba acreditado (egreso bancario, no físico).</summary>
        RechazoCheque = 14,
        DevolucionCliente = 20,
        ReversionVenta = 21,
        /// <summary>
        /// Lo que paga el cliente cuando lo que se lleva en un cambio por otro producto vale más hoy que lo que devuelve. Ingreso en efectivo o por
        /// transferencia, sin VentaId: no es cobro de la venta de origen (no está en <c>IngresoVentaCaja.Conceptos</c>).
        /// </summary>
        CobroCambioProducto = 22,
        AjusteCaja = 30,
        /// <summary>
        /// Fase 4.8: el cliente entregó dólares billete por un importe en pesos. Egreso en EFECTIVO de la caja en pesos por el
        /// equivalente (oficial comprador); los dólares entran en el libro de dólares (MovimientoCajaDolares) vinculado.
        /// </summary>
        CambioMoneda = 40,
        /// <summary>Fase 4.8: traslado de dólares billete entre cajas (solo en el libro de dólares; ver TrasladoDolares).</summary>
        TrasladoEntreCajas = 41,
        Otro = 99
    }
}