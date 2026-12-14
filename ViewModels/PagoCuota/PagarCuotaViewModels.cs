using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Models;

namespace TheBuryProject.ViewModels.PagoCuota;

/// <summary>Único modelo bindable del pago individual.</summary>
public sealed class PagarCuotaInputModel : IValidatableObject
{
    [Display(Name = "Importe ingresado")]
    [Required(ErrorMessage = "El importe es obligatorio.")]
    // ParseLimitsInInvariantCulture es obligatorio: el servidor corre con cultura es-AR y
    // RangeAttribute parsea estos límites con CurrentCulture. Sin esto, "0.01" no se puede
    // convertir a decimal y el tag helper de input revienta al generar los atributos de
    // validación cliente — la pantalla entera devuelve HTTP 500. Mismo patrón de defensa que
    // DecimalModelBinder / DateOnlyModelBinder.
    [Range(typeof(decimal), "0.01", "20000000",
        ParseLimitsInInvariantCulture = true,
        ErrorMessage = "El importe debe ser mayor a cero y no superar 20.000.000.")]
    [ModelBinder(typeof(DecimalModelBinder))]
    [TheBuryProject.Validation.MontoSinAmbiguedad]
    public decimal MontoIngresado { get; set; }

    [Display(Name = "Medio de pago")]
    [Required(ErrorMessage = "El medio de pago es obligatorio.")]
    [StringLength(50)]
    public string MedioPago { get; set; } = "Efectivo";

    [Display(Name = "Número de comprobante")]
    [StringLength(100, ErrorMessage = "El comprobante admite hasta 100 caracteres.")]
    public string? Comprobante { get; set; }

    [Display(Name = "Observaciones")]
    [StringLength(500, ErrorMessage = "Las observaciones admiten hasta 500 caracteres.")]
    public string? Observaciones { get; set; }

    [Required(ErrorMessage = "La versión de la cuota es obligatoria. Recargá la pantalla.")]
    public string CuotaRowVersionBase64 { get; set; } = string.Empty;

    /// <summary>
    /// Fase 4.3: identidad de esta intención de cobro (se genera al abrir la pantalla). Un doble envío del mismo formulario devuelve el cobro ya
    /// registrado en lugar de cobrar dos veces. En cuotas en pesos no se usa.
    /// </summary>
    public Guid? OperacionExternaId { get; set; }

    /// <summary>Cotización (id) que se le mostró al operador; el servidor exige que siga siendo la vigente al cobrar.</summary>
    public int? TipoCambioAceptadoId { get; set; }

    /// <summary>Solo si la cotización está vencida: motivo de la autorización. Quién autoriza se toma del usuario autenticado, nunca de este campo.</summary>
    [Display(Name = "Motivo de la autorización")]
    [StringLength(500, ErrorMessage = "El motivo admite hasta 500 caracteres.")]
    public string? MotivoCotizacionVencida { get; set; }

    /// <summary>Fase 4.8: «Dólares billete» como moneda de cobro (solo cuotas de créditos en dólares, en efectivo). Null = cobro en pesos.</summary>
    [Display(Name = "Dólares billete (US$)")]
    [Range(typeof(decimal), "0.01", "1000000", ParseLimitsInInvariantCulture = true, ErrorMessage = "Los dólares deben estar entre US$ 0,01 y US$ 1.000.000.")]
    [TheBuryProject.Validation.MontoSinAmbiguedad]
    public decimal? DolaresBilleteUsd { get; set; }

    /// <summary>
    /// Fase 4.8: moneda de cobro elegida en el formulario («ARS» o «USD»; null si la pantalla no ofrece dólares billete). Con «USD» los dólares
    /// son obligatorios: sin ellos el cobro se registraría en pesos aunque el operador eligió dólares (ingreso ficticio en pesos).
    /// </summary>
    public string? MonedaCobro { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        switch (MonedaCobro)
        {
            case null:
                break;
            case "USD" when DolaresBilleteUsd is null:
                yield return new ValidationResult("Elegiste cobrar en dólares billete: ingresá los dólares que entrega el cliente.",
                    new[] { nameof(DolaresBilleteUsd) });
                break;
            case "ARS" when DolaresBilleteUsd is not null:
                yield return new ValidationResult("Elegiste cobrar en pesos: no se informan dólares billete.", new[] { nameof(DolaresBilleteUsd) });
                break;
            case "USD":
            case "ARS":
                break;
            default:
                yield return new ValidationResult("La moneda de cobro no es válida.", new[] { nameof(MonedaCobro) });
                break;
        }
    }
}

/// <summary>Fase 4.3: datos de una cuota en dólares para las pantallas de cobro (null en pesos fijos).</summary>
public sealed class PagoCuotaDolaresViewModel
{
    public required decimal TipoCambio { get; init; }
    public int? TipoCambioId { get; init; }
    public DateTime? FechaCotizacionUtc { get; init; }
    public required EstadoCotizacionDolar EstadoCotizacion { get; init; }
    public required string EstadoCotizacionTexto { get; init; }
    public required decimal TipoCambioOrigen { get; init; }
    public required decimal MontoTotalUsd { get; init; }
    public required decimal SaldoUsd { get; init; }
    public required decimal PesosParaCancelarSaldo { get; init; }
    public required decimal SaldoEquivalenteAlOrigen { get; init; }
    public decimal UsdAcreditados { get; init; }
    public decimal PesosAplicados { get; init; }
    public decimal PesosNoAplicados { get; init; }
    public bool CancelaSaldo { get; init; }
    public decimal SaldoUsdRestante { get; init; }
    public bool UsoCotizacionVencida { get; init; }
    /// <summary>Cobro ya registrado que se devuelve por idempotencia: los datos son los del cobro original.</summary>
    public bool EsReintento { get; init; }
    public decimal? SaldoActualUsd { get; init; }

    // ---- Fase 4.7: punitorio en dólares, gastos de la cuota y desglose del cobro (todo calculado por el servidor) ----
    public decimal PunitorioPendienteUsd { get; init; }
    public decimal? PunitorioCalculadoUsd { get; init; }
    public decimal MontoGastosUsd { get; init; }
    public decimal UsdAPunitorio { get; init; }
    public decimal UsdACuota { get; init; }
    public decimal PorcentajeAjusteMedioPago { get; init; }
    public decimal AjusteMedioPago { get; init; }
    public decimal TotalACobrar { get; init; }
    public decimal CuotaAOrigen { get; init; }
    public decimal DiferenciaCambio { get; init; }

    /// <summary>La cotización vigente no está al día: cobrar exige la autorización expresa de un SuperAdmin, con motivo.</summary>
    public bool RequiereAutorizacionVencida => EstadoCotizacion == EstadoCotizacionDolar.Desactualizada;
    public bool SinCotizacion => EstadoCotizacion == EstadoCotizacionDolar.SinCotizacion;

    public static PagoCuotaDolaresViewModel? Desde(PagoCuotaDolaresInfo? info) => info is null ? null : new()
    {
        TipoCambio = info.TipoCambio,
        TipoCambioId = info.TipoCambioId,
        FechaCotizacionUtc = info.FechaCotizacionUtc,
        EstadoCotizacion = info.EstadoCotizacion,
        EstadoCotizacionTexto = info.EstadoCotizacion switch
        {
            EstadoCotizacionDolar.Vigente => "Vigente",
            EstadoCotizacionDolar.Desactualizada => "Vencida (última válida)",
            _ => "Sin cotización"
        },
        TipoCambioOrigen = info.TipoCambioOrigen,
        MontoTotalUsd = info.MontoTotalUsd,
        SaldoUsd = info.SaldoUsd,
        PesosParaCancelarSaldo = info.PesosParaCancelarSaldo,
        SaldoEquivalenteAlOrigen = info.SaldoEquivalenteAlOrigen,
        UsdAcreditados = info.UsdAcreditados,
        PesosAplicados = info.PesosAplicados,
        PesosNoAplicados = info.PesosNoAplicados,
        CancelaSaldo = info.CancelaSaldo,
        SaldoUsdRestante = info.SaldoUsdRestante,
        UsoCotizacionVencida = info.UsoCotizacionVencida,
        EsReintento = info.EsReintento,
        SaldoActualUsd = info.SaldoActualUsd,
        PunitorioPendienteUsd = info.PunitorioPendienteUsd,
        PunitorioCalculadoUsd = info.PunitorioCalculadoUsd,
        MontoGastosUsd = info.MontoGastosUsd,
        UsdAPunitorio = info.UsdAPunitorio,
        UsdACuota = info.UsdACuota,
        PorcentajeAjusteMedioPago = info.PorcentajeAjusteMedioPago,
        AjusteMedioPago = info.AjusteMedioPago,
        TotalACobrar = info.TotalACobrar,
        CuotaAOrigen = info.CuotaAOrigen,
        DiferenciaCambio = info.DiferenciaCambio
    };
}

/// <summary>Campos ocultos y de autorización de un cobro en dólares (partial _PagoCuotaDolaresCampos).</summary>
public sealed record PagoCuotaDolaresCamposModel(PagoCuotaDolaresViewModel Dolares, Guid? OperacionExternaId, string? Motivo);

public sealed class PagarCuotaPageViewModel
{
    public required PagoCuotaContextoViewModel Contexto { get; init; }
    public required PagarCuotaInputModel Input { get; init; }
    public PagoCuotaPreviewViewModel? Preview { get; init; }
    public PagoCuotaResultadoViewModel? Resultado { get; init; }

    /// <summary>El envío se rechazó porque la cuota cambió; la pantalla ya muestra sus datos vigentes.</summary>
    public bool CuotaActualizada { get; set; }
}

public sealed class PagoCuotaContextoViewModel
{
    public required int CuotaId { get; init; }
    public required int CreditoId { get; init; }
    public required int NumeroCuota { get; init; }
    public required string NumeroCredito { get; init; }
    public required string ClienteNombre { get; init; }
    public required DateOnly FechaVencimiento { get; init; }
    public required DateOnly FechaComercial { get; init; }
    public required EstadoCuota Estado { get; init; }
    public required int DiasAtraso { get; init; }
    public required decimal CapitalPendiente { get; init; }
    public decimal? PunitorioCalculadoInformativo { get; init; }
    public required EstadoCalculoPunitorioDetalle EstadoCalculoPunitorio { get; init; }
    public string? MotivoNoCalculoPunitorio { get; init; }
    public decimal? PunitorioAplicadoPendiente { get; init; }
    public decimal? TotalCobrableActual { get; init; }
    public required bool HistorialCompleto { get; init; }
    public string? MotivoHistorialIncompleto { get; init; }
    public required string CuotaRowVersionBase64 { get; init; }
    public PagoCuotaDolaresViewModel? Dolares { get; init; }
    public bool PuedeConfirmar => TotalCobrableActual is > 0m && PunitorioAplicadoPendiente.HasValue;

    /// <summary>La cuota todavía no venció: el cálculo de punitorios no aplica (no es un error del cálculo).</summary>
    public bool CuotaNoVencida => FechaComercial < FechaVencimiento;
}

public sealed class PagoCuotaPreviewViewModel
{
    public required decimal ImporteIngresado { get; init; }
    public required decimal AplicadoPunitorio { get; init; }
    public required decimal AplicadoCapital { get; init; }
    public required decimal Excedente { get; init; }
    public required decimal RecargoMedioPago { get; init; }
    /// <summary>Porcentaje configurado del medio de pago aplicado (negativo = descuento). 0 si no aplica.</summary>
    public decimal PorcentajeRecargoMedioPago { get; init; }
    /// <summary>Etiqueta de la línea del ajuste, p.ej. "Recargo por medio de pago (3 %)".</summary>
    public string EtiquetaAjusteMedioPago => PagoCuotaAjusteTexto.Etiqueta(PorcentajeRecargoMedioPago, RecargoMedioPago);
    public required decimal TotalCaja { get; init; }
    public required decimal PunitorioRestante { get; init; }
    public required decimal CapitalRestante { get; init; }
    public required EstadoCuota EstadoEstimado { get; init; }
    public required string EstadoEstimadoTexto { get; init; }
    public required DateOnly FechaComercial { get; init; }
    public required string CuotaRowVersionBase64 { get; init; }
    public PagoCuotaDolaresViewModel? Dolares { get; init; }
}

public sealed class PagoCuotaResultadoViewModel
{
    public required int CuotaId { get; init; }
    public required decimal ImporteRecibido { get; init; }
    public required decimal AplicadoPunitorio { get; init; }
    public required decimal AplicadoCapital { get; init; }
    public required decimal RecargoMedioPago { get; init; }
    /// <summary>Porcentaje configurado del medio de pago aplicado (negativo = descuento). 0 si no aplica.</summary>
    public decimal PorcentajeRecargoMedioPago { get; init; }
    /// <summary>Etiqueta de la línea del ajuste, p.ej. "Recargo por medio de pago (3 %)".</summary>
    public string EtiquetaAjusteMedioPago => PagoCuotaAjusteTexto.Etiqueta(PorcentajeRecargoMedioPago, RecargoMedioPago);
    public required decimal TotalCaja { get; init; }
    public required decimal PunitorioRestante { get; init; }
    public required decimal CapitalRestante { get; init; }
    public required EstadoCuota EstadoFinal { get; init; }
    public required string EstadoFinalTexto { get; init; }
    public required DateOnly FechaComercial { get; init; }
    public required int MovimientoCajaId { get; init; }
    public required int PagoCuotaId { get; init; }
    public required string MedioPago { get; init; }
    public PagoCuotaDolaresViewModel? Dolares { get; init; }
}

/// <summary>Texto para el operador del estado técnico del cálculo de punitorios (nunca el nombre del enum).</summary>
public static class EstadoCalculoPunitorioPresentacion
{
    public static string Etiqueta(this EstadoCalculoPunitorioDetalle estado, bool cuotaNoVencida = false) => estado switch
    {
        EstadoCalculoPunitorioDetalle.Calculado => "Calculado",
        EstadoCalculoPunitorioDetalle.TasaCero => "Tasa 0%: sin punitorio",
        EstadoCalculoPunitorioDetalle.SinConfiguracion => "Sin configuración de punitorios vigente",
        EstadoCalculoPunitorioDetalle.ConfiguracionInactiva => "Configuración de punitorios inactiva",
        EstadoCalculoPunitorioDetalle.DentroDeGracia => "Dentro del período de gracia",
        EstadoCalculoPunitorioDetalle.HistorialIncompleto => "Historial incompleto",
        EstadoCalculoPunitorioDetalle.SinSaldo => "Sin saldo de capital pendiente",
        // EntradaInvalida también cubre configuraciones o pagos inconsistentes: solo es "no aplica" si la cuota no venció.
        EstadoCalculoPunitorioDetalle.EntradaInvalida => cuotaNoVencida
            ? "No aplica (la cuota todavía no venció)"
            : "Cálculo no disponible: datos inconsistentes (ver detalle)",
        _ => "No disponible"
    };
}
