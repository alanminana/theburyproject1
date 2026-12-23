using TheBuryProject.Models.Enums;

namespace TheBuryProject.Services.Interfaces
{
    /// <summary>
    /// Vencimiento de las ventas a crédito sin confirmar (y de los créditos sin confirmar que ya no usa ninguna venta) que llevan
    /// más días sin movimiento que el plazo configurado. Una sola regla (<c>VencimientoCreditoRegla</c>) decide para la corrida
    /// diaria, la simulación de Configuración y la re-verificación bajo lock.
    /// </summary>
    public interface IBorradorCreditoVencimientoService
    {
        /// <summary>
        /// Corrida del día: vence lo que la regla marca como «Vencería». Cada crédito se procesa en su propia transacción y se
        /// re-verifica bajo lock. Una exclusión esperada (guardia o «ya no corresponde») queda omitida con su motivo; solo un error
        /// técnico cuenta como fallido (la corrida se repite en la próxima revisión). Idempotente y seguro con varias instancias.
        /// </summary>
        Task<BorradorCreditoVencimientoResultado> VencerBorradoresAsync(DateTime ahoraUtc, CancellationToken cancellationToken = default);

        /// <summary>Lo que haría la corrida ahora, sin tomar locks ni escribir nada. Con el plazo desactivado no evalúa.</summary>
        Task<SimulacionVencimientoCreditos> SimularAsync(DateTime ahoraUtc, CancellationToken cancellationToken = default);

        /// <summary>Plazo vigente en días; null si el vencimiento está desactivado (plazo vacío o 0).</summary>
        Task<int?> ObtenerPlazoAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// Guarda el plazo (null o 0 = desactivado; si no, de 1 a <c>BorradorCreditoVencimientoService.PlazoMaximoDias</c>) y lo
        /// audita en el mismo guardado. Fuera de rango: <see cref="ArgumentOutOfRangeException"/>.
        /// </summary>
        Task GuardarPlazoAsync(int? dias, CancellationToken cancellationToken = default);

        /// <summary>Interruptor de la instalación (<c>BorradoresCredito:VencimientoAutomaticoHabilitado</c>): sin él la corrida no se ejecuta.</summary>
        bool VencimientoAutomaticoEncendido { get; }
    }

    public sealed record BorradorCreditoVencimientoResultado(
        bool Habilitado,
        int PlazoDias,
        int Evaluados,
        IReadOnlyList<int> VentasVencidasIds,
        int Omitidos,
        int Fallidos)
    {
        /// <summary>Créditos que dejaron de reservar cupo: los de las ventas vencidas y los que ya no usaba ninguna venta.</summary>
        public IReadOnlyList<int> CreditosLiberadosIds { get; init; } = [];

        /// <summary>Lo que no se venció porque, bajo lock, ya no correspondía; no se reintenta en el día.</summary>
        public IReadOnlyList<VencimientoOmitido> OmitidosConMotivo { get; init; } = [];
    }

    public sealed record VencimientoOmitido(int CreditoId, int? VentaId, string Motivo);

    /// <summary>Resultado de vencer un crédito: <see cref="Vencido"/> false lleva el motivo por el que no correspondía.</summary>
    public sealed record VencimientoCreditoResultado(bool Vencido, int CreditoId, int? VentaId, bool VentaCancelada, string? MotivoOmision)
    {
        public static VencimientoCreditoResultado Omitido(int creditoId, int? ventaId, string motivo) => new(false, creditoId, ventaId, false, motivo);
    }

    public sealed record SimulacionVencimientoCreditos(int? PlazoDias, DateTime AhoraUtc, IReadOnlyList<EvaluacionVencimientoCredito> Filas);

    public enum ResultadoVencimientoCredito
    {
        Venceria,
        NoVence,
        RevisarAMano
    }

    public enum CasoVencimientoCredito
    {
        /// <summary>Ninguno de los casos que vencen (se revisa a mano o no vence).</summary>
        Ninguno,
        /// <summary>Venta en «Falta el plan de crédito» con su crédito sin plan.</summary>
        BorradorSinPlan,
        /// <summary>Venta «Por confirmar» a crédito con el plan elegido y sin contrato.</summary>
        PlanSinContrato,
        /// <summary>Crédito sin confirmar de una venta cancelada.</summary>
        VentaCancelada,
        /// <summary>Crédito sin confirmar de una venta que pasó a otra forma de pago.</summary>
        VentaConOtroMedio,
        /// <summary>Crédito sin confirmar de una venta eliminada.</summary>
        VentaEliminada
    }

    /// <summary>Una fila de la evaluación: qué crédito, qué venta, cuánto cupo ocupa y qué haría la corrida con él.</summary>
    public sealed record EvaluacionVencimientoCredito
    {
        public required int CreditoId { get; init; }
        public required string CreditoNumero { get; init; }
        public required int ClienteId { get; init; }
        public required string ClienteNombre { get; init; }
        public int? VentaId { get; init; }
        public string? VentaNumero { get; init; }
        public bool VentaEliminada { get; init; }
        public EstadoVenta? EstadoVenta { get; init; }
        public TipoPago? TipoPagoVenta { get; init; }
        public required EstadoCredito EstadoCredito { get; init; }
        public required bool EnDolares { get; init; }
        /// <summary>Cupo en pesos que libera (crédito en pesos).</summary>
        public required decimal CupoPesos { get; init; }
        /// <summary>Cupo en dólares que libera (crédito en dólares).</summary>
        public decimal? CupoDolares { get; init; }
        /// <summary>Último movimiento que cuenta: venta, crédito y autorización (o solo el crédito si la venta ya no es a crédito).</summary>
        public required DateTime UltimaActividadUtc { get; init; }
        public required int DiasSinActividad { get; init; }
        /// <summary>La venta espera una autorización que se cerraría al vencer.</summary>
        public bool CierraAutorizacion { get; init; }
        public DateTime? AutorizacionPedidaUtc { get; init; }
        public required ResultadoVencimientoCredito Resultado { get; init; }
        public required CasoVencimientoCredito Caso { get; init; }
        /// <summary>Clave estable del motivo (la comparte el script de diagnóstico).</summary>
        public required string Codigo { get; init; }
        /// <summary>El porqué, en una frase para el propietario.</summary>
        public required string Motivo { get; init; }
    }
}
