namespace TheBuryProject.Models.Enums;

/// <summary>
/// Configuración que falta cuando una venta, una cotización, la caja o el contrato rechazan algo. Viaja junto al mensaje de siempre
/// (<c>ConfiguracionFaltanteException</c>, resultados con su lista de errores) para que la pantalla ofrezca «Configurar…» a quien puede
/// arreglarlo; el destino y el permiso salen de <c>Helpers.DestinosConfiguracion</c>. No se guarda en la base.
/// </summary>
public enum FaltaConfiguracion
{
    /// <summary>Recargo general del crédito personal (Crédito personal → Recargo general y gastos).</summary>
    RecargoGeneral,

    /// <summary>Ningún plan de cuotas de crédito personal que se ofrezca.</summary>
    PlanesCreditoPersonal,

    /// <summary>Plantilla del contrato de crédito activa y vigente, o su texto.</summary>
    PlantillaContrato,

    /// <summary>Recargo por atraso (punitorio) vigente, que el contrato imprime como interés por mora.</summary>
    RecargoAtraso,

    /// <summary>Valor del dólar vigente (Dólar de hoy).</summary>
    CotizacionDolar,

    /// <summary>Habilitación de los créditos en dólares (global o del plan) y sus condiciones.</summary>
    CreditosDolares,

    /// <summary>Datos de la empresa que firma el contrato (nombre, domicilio, ciudad de firma, jurisdicción).</summary>
    DatosEmpresa
}
