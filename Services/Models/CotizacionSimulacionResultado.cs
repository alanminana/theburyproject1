using System.Text.Json.Serialization;

namespace TheBuryProject.Services.Models;

public sealed class CotizacionSimulacionResultado
{
    public bool Exitoso { get; init; }
    public List<string> Advertencias { get; init; } = new();
    public List<string> Errores { get; init; } = new();

    /// <summary>B-9: si el cálculo se rechazó porque falta configurar algo (el dólar de hoy), qué. No viaja al navegador.</summary>
    [JsonIgnore]
    public TheBuryProject.Models.Enums.FaltaConfiguracion? Falta { get; init; }

    /// <summary>B-9: «Configurar…» ({ texto, url }) para quien puede arreglar <see cref="Falta"/>; lo completa el controller según el permiso.</summary>
    public object? Configurar { get; set; }
    public List<CotizacionProductoResultado> Productos { get; init; } = new();
    public List<CotizacionMedioPagoResultado> OpcionesPago { get; init; } = new();
    public decimal Subtotal { get; init; }
    public decimal DescuentoTotal { get; init; }
    public decimal TotalBase { get; init; }

    /// <summary>Productos netos de descuentos (sin armados ni envío).</summary>
    public decimal TotalProductos { get; init; }
    public decimal TotalArmados { get; init; }
    public decimal ImporteEnvio { get; init; }
    public TheBuryProject.Models.Enums.TipoServicioVenta? TipoEnvio { get; init; }
    public DateTime FechaCalculo { get; init; }

    /// <summary>Fase 4.9: moneda del presupuesto, cotización usada y equivalentes (null si no hay cotización vigente ni se pidió USD).</summary>
    public CotizacionSimulacionMoneda? Moneda { get; init; }
}

/// <summary>
/// Fase 4.9: cotización oficial comprador VIGENTE con la que se calcularon los importes (VP-04) y el total en la otra moneda. En USD el total
/// en US$ es el que se pacta; en pesos es informativo. El navegador solo lo muestra.
/// </summary>
public sealed class CotizacionSimulacionMoneda
{
    public TheBuryProject.Models.Enums.CodigoMoneda Moneda { get; init; }
    public bool Disponible { get; init; }
    public string? Motivo { get; init; }
    public decimal? Cotizacion { get; init; }
    public int? CotizacionId { get; init; }
    public string? Fuente { get; init; }
    public DateTime? FechaUtc { get; init; }
    public decimal? TotalBaseUsd { get; init; }
}
