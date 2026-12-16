using TheBuryProject.Models.Enums;

namespace TheBuryProject.Services.Models;

public sealed class CreditoSimulacionVentaRequest
{
    /// <summary>Ignorado cuando <see cref="VentaId"/> tiene valor: el total real de la venta manda.</summary>
    public decimal TotalVenta { get; init; }

    /// <summary>
    /// Fase 4: unidad de cuenta del plan simulado. Por defecto pesos fijos (comportamiento de siempre). Con
    /// <see cref="TheBuryProject.Models.Enums.ModalidadCredito.Dolares"/> la simulación solo corre si la compuerta de créditos en dólares está abierta.
    /// </summary>
    public TheBuryProject.Models.Enums.ModalidadCredito Modalidad { get; init; } = TheBuryProject.Models.Enums.ModalidadCredito.PesosFijos;
    public decimal? Anticipo { get; init; }

    /// <summary>Fase 4.9 (D49-P1): dólares billete del anticipo de una venta pactada en USD (sustituye a <see cref="Anticipo"/>).</summary>
    public decimal? AnticipoBilleteUsd { get; init; }

    /// <summary>Etapa 2 (decisión 4): anticipo mixto, <see cref="Anticipo"/> en pesos más <see cref="AnticipoBilleteUsd"/> en billetes.</summary>
    public bool AnticipoMixto { get; init; }
    public int Cuotas { get; init; }
    public decimal? GastosAdministrativos { get; init; }
    public string? FechaPrimeraCuota { get; init; }

    /// <summary>
    /// ML6.1 — Contrato congelado: ignorado siempre. El servidor resuelve el porcentaje
    /// exclusivamente desde el plan de cuotas (o la tasa única global sin contexto de productos).
    /// Se conserva el campo por compatibilidad de API, nunca como autoridad del porcentaje —ni
    /// siquiera con <see cref="FuenteConfiguracion"/> y <see cref="MetodoCalculo"/> ambos Manual.
    /// </summary>
    public decimal? TasaMensual { get; init; }

    /// <summary>Venta a la que pertenece la simulación. Autoritativa para el total y los planes.</summary>
    public int? VentaId { get; init; }

    /// <summary>
    /// Productos a cotizar cuando todavía no existe una venta persistida (p. ej. Cotización).
    /// Ignorados cuando <see cref="VentaId"/> tiene valor: en ese caso los productos salen de
    /// <c>venta.Detalles</c>. Habilita la misma resolución de planes/porcentaje que usa una venta
    /// real, sin necesidad de crearla primero.
    /// </summary>
    public IEnumerable<int>? ProductoIds { get; init; }

    /// <summary>Cliente a evaluar cuando no hay <see cref="VentaId"/> (ver <see cref="ProductoIds"/>).</summary>
    public int? ClienteId { get; init; }

    /// <summary>
    /// ML6.1: ya no decide de dónde sale el porcentaje (siempre del plan). Solo sigue
    /// determinando si hace falta resolver <see cref="ClienteId"/> (rama "por cliente").
    /// </summary>
    public MetodoCalculoCredito? MetodoCalculo { get; init; }

    /// <summary>
    /// ML6.1: ya no decide de dónde sale el porcentaje (siempre del plan). Solo sigue
    /// determinando si hace falta resolver <see cref="ClienteId"/> (rama "por cliente").
    /// </summary>
    public FuenteConfiguracionCredito? FuenteConfiguracion { get; init; }
}
