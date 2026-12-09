namespace TheBuryProject.Services.Models;

public sealed class CreditoSimulacionVentaResultado
{
    private CreditoSimulacionVentaResultado(bool esValido, CreditoSimulacionVentaJson? plan, CreditoSimulacionVentaError? error)
    {
        EsValido = esValido;
        Plan = plan;
        Error = error;
    }

    public bool EsValido { get; }
    public CreditoSimulacionVentaJson? Plan { get; }
    public CreditoSimulacionVentaError? Error { get; }

    public static CreditoSimulacionVentaResultado Valido(CreditoSimulacionVentaJson plan) =>
        new(true, plan, null);

    public static CreditoSimulacionVentaResultado Invalido(string error) =>
        new(false, null, new CreditoSimulacionVentaError { error = error });
}

public sealed class CreditoSimulacionVentaError
{
    public string error { get; init; } = string.Empty;
}

public sealed class CreditoSimulacionVentaJson
{
    /// <summary>Total real de la venta resuelto en servidor (venta.Total cuando hay VentaId).</summary>
    public decimal totalVenta { get; init; }
    public decimal anticipo { get; init; }
    public decimal montoFinanciado { get; init; }
    public decimal cuotaEstimada { get; init; }
    public decimal tasaAplicada { get; init; }
    public decimal interesTotal { get; init; }
    public decimal totalAPagar { get; init; }
    public decimal gastosAdministrativos { get; init; }
    /// <summary>Fase 4.7 (dólares): gastos del plan en pesos y si se financian (convertidos a la cotización de origen) o solo se declaran.</summary>
    public decimal? gastosAdministrativosDeclaradosPesos { get; init; }

    /// <summary>Fase 4.9 (D49-P1): venta pactada en USD. Total pactado, anticipo en US$ (y billetes), capital en US$ y la cotización del pacto. Ausentes en pesos.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public decimal? totalPactadoUsd { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public decimal? anticipoUsd { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public decimal? anticipoBilleteUsd { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public decimal? capitalPactoUsd { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public decimal? cotizacionPacto { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? cotizacionPactoId { get; init; }
    public bool? gastosFinanciados { get; init; }
    public decimal totalPlan { get; init; }
    public string fechaPrimerPago { get; init; } = string.Empty;

    // ---- Fase 4: solo se serializan cuando el plan es en dólares (para pesos el JSON es idéntico al de siempre) ----

    /// <summary>"USD" cuando <see cref="montoFinanciado"/>, las cuotas y los totales están en dólares; ausente (pesos) en el resto.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? moneda { get; init; }

    /// <summary>Dólar oficial comprador con el que se convirtió el monto financiado (se fija una sola vez al otorgar).</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public decimal? cotizacion { get; init; }

    /// <summary>Id de la cotización con la que se simuló: es lo que el formulario devuelve al otorgar para que el servidor compruebe que sigue vigente.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? cotizacionId { get; init; }

    /// <summary>Monto financiado en pesos (total − anticipo) antes de convertirlo.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public decimal? montoFinanciadoPesos { get; init; }

    /// <summary>Equivalente informativo en pesos de la cuota estimada, a la cotización de la simulación (no es el importe a cobrar).</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public decimal? cuotaEstimadaEquivalentePesos { get; init; }

    /// <summary>Equivalente informativo en pesos del total a pagar, a la cotización de la simulación.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public decimal? totalAPagarEquivalentePesos { get; init; }

    /// <summary>
    /// De dónde salió <see cref="tasaAplicada"/>. ML6.1 — Contrato congelado: siempre "Plan" (el
    /// plan de cuotas es la única fuente del porcentaje). Nunca "Producto"/"Perfil"/"Cliente"/
    /// "Manual"/"Global": esas etiquetas describían la disponibilidad de cantidades, no la fuente
    /// financiera.
    /// </summary>
    public string fuentePorcentaje { get; init; } = string.Empty;

    /// <summary>Vector exacto de cuotas de FinancialCalculationService.SimularPlanCredito (ML3).</summary>
    public IReadOnlyList<CreditoSimulacionCuotaJson> cuotas { get; init; } = Array.Empty<CreditoSimulacionCuotaJson>();

    /// <summary>
    /// CSR-ML6: números de cuota (1-based) marcados sin recargo en el plan GLOBAL, tal cual
    /// viajan en <see cref="Services.Models.PlanCuotaCreditoPersonal.CuotasSinRecargo"/> — metadata
    /// del plan, no un cálculo. No se infiere de <c>cuotas[].interes == 0</c>: con un plan 0% todas
    /// las cuotas tendrían interés 0 sin estar necesariamente marcadas como "sin recargo", y esa
    /// inferencia perdería la distinción. Vacía cuando el plan no tiene cuotas excluidas.
    /// </summary>
    public IReadOnlyList<int> cuotasSinRecargo { get; init; } = Array.Empty<int>();

    public string semaforoEstado { get; init; } = string.Empty;
    public string semaforoMensaje { get; init; } = string.Empty;
    public bool mostrarMsgIngreso { get; init; }
    public bool mostrarMsgAntiguedad { get; init; }
}

public sealed class CreditoSimulacionCuotaJson
{
    public int numeroCuota { get; init; }
    public decimal capital { get; init; }
    public decimal interes { get; init; }
    /// <summary>Fase 4.7: gastos administrativos financiados de la cuota (solo créditos en dólares; null en pesos).</summary>
    public decimal? gastos { get; init; }
    public decimal total { get; init; }
}
