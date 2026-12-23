using TheBuryProject.Models.Enums;

namespace TheBuryProject.Services.Models;

public sealed class CotizacionCrearRequest
{
    public CotizacionSimulacionRequest Simulacion { get; init; } = new();
    public CotizacionOpcionPagoSeleccionadaRequest? OpcionSeleccionada { get; init; }
    public string? Observaciones { get; init; }
    public string? NombreClienteLibre { get; init; }
    /// <summary>Número de documento del contacto sin registrar (de cualquier tipo; el nombre se conserva por compatibilidad).</summary>
    public string? DniClienteLibre { get; init; }
    /// <summary>Tipo de documento del contacto sin registrar (TiposDocumentoIdentidad); vacío = DNI.</summary>
    public string? TipoDocumentoClienteLibre { get; init; }
    public string? TelefonoClienteLibre { get; init; }
    public DateTime? FechaVencimiento { get; init; }

    /// <summary>
    /// Total que mostraba la simulación al pedir el guardado. En modo dolarizado tiene que coincidir con el recalculado:
    /// una cotización del dólar que cambió mientras se preparaba no se guarda en silencio.
    /// </summary>
    [System.Text.Json.Serialization.JsonConverter(typeof(TheBuryProject.Helpers.ImporteJsonConverter))]
    public decimal? TotalMostrado { get; init; }

    /// <summary>Checkbox "Esta venta tiene envío a domicilio" del simulador.</summary>
    public bool TieneEnvio { get; init; }

    /// <summary>
    /// Fase 4.9: presupuesto en USD (la moneda viaja en <c>Simulacion.MonedaComercial</c>). Cotización con la que se le mostraron los importes:
    /// si ya no es la vigente no se guarda y se pide reconfirmar con la nueva.
    /// </summary>
    public int? CotizacionPactoMostradaId { get; init; }

    /// <summary>
    /// R-D2: cotización del intento anterior de pasar a venta que esta reemplaza (el Cotizador la manda cuando algo cambió
    /// entre intentos). Si sigue emitida, la guardó el mismo usuario y es del mismo cliente (registrado, o el mismo DNI sin cliente
    /// registrado), queda cancelada con el número de la nueva como motivo, en la misma transacción; si no, no se toca. No exige ni
    /// da el permiso de cancelar cotizaciones.
    /// </summary>
    public int? ReemplazaCotizacionId { get; init; }

    // El importe del envío ya no viaja desde el cliente: lo fija el tipo (Simulacion.TipoEnvio) contra
    // la tabla global de precios.
}

public sealed class CotizacionOpcionPagoSeleccionadaRequest
{
    public CotizacionMedioPagoTipo MedioPago { get; init; }
    public string? Plan { get; init; }
    public int? CantidadCuotas { get; init; }
}

/// <summary>Filtros rápidos del listado. «Vigentes» incluye las que están por vencer.</summary>
public enum VistaCotizaciones
{
    Todas,
    Vigentes,
    PorVencer,
    Vencidas,
    PasadasAVenta,
    Canceladas
}

/// <summary>Cuántas cotizaciones hay en cada filtro rápido, con los demás filtros aplicados.</summary>
public sealed record ConteosCotizaciones(int Todas, int Vigentes, int PorVencer, int Vencidas, int PasadasAVenta, int Canceladas);

public sealed class CotizacionFiltros
{
    public VistaCotizaciones Vista { get; init; }
    /// <summary>Clave de <see cref="Helpers.ColumnasCotizaciones"/>; null u otra cosa = lo más nuevo primero.</summary>
    public string? Orden { get; init; }
    public bool Descendente { get; init; }
    /// <summary>Pide además <see cref="CotizacionListadoResultado.Conteos"/> (una consulta más).</summary>
    public bool ConConteos { get; init; }
    public int? ClienteId { get; init; }
    public EstadoCotizacion? Estado { get; init; }
    public DateTime? FechaDesde { get; init; }
    public DateTime? FechaHasta { get; init; }
    public string? Busqueda { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 25;
}

public sealed class CotizacionResultado
{
    public int Id { get; init; }
    public string Numero { get; init; } = string.Empty;
    public DateTime Fecha { get; init; }
    public EstadoCotizacion Estado { get; init; }
    public int? ClienteId { get; init; }
    public string? ClienteNombre { get; init; }
    public string? NombreClienteLibre { get; init; }
    public string? DniClienteLibre { get; init; }
    public string? TipoDocumentoClienteLibre { get; init; }
    public string? TelefonoClienteLibre { get; init; }
    public string? Observaciones { get; init; }
    public decimal Subtotal { get; init; }
    public decimal DescuentoTotal { get; init; }
    public decimal TotalBase { get; init; }
    public CotizacionMedioPagoTipo? MedioPagoSeleccionado { get; init; }
    public string? PlanSeleccionado { get; init; }
    public int? CantidadCuotasSeleccionada { get; init; }
    public decimal? TotalSeleccionado { get; init; }
    public decimal? ValorCuotaSeleccionada { get; init; }

    /// <summary>Anticipo simulado para Credito personal (0 si no aplica). Intencion, no snapshot.</summary>
    public decimal Anticipo { get; init; }

    public DateTime? FechaVencimiento { get; init; }

    /// <summary>Pesos por dólar registrados al guardar el presupuesto; null si se guardó en modo pesos.</summary>
    public decimal? CotizacionAplicada { get; init; }
    /// <summary>Fase 4.9: moneda comercial y pacto del presupuesto en USD.</summary>
    public CodigoMoneda MonedaComercial { get; init; }
    public decimal? CotizacionPactada { get; init; }
    public int? CotizacionPactadaId { get; init; }
    public string? CotizacionPactadaFuente { get; init; }
    public DateTime? CotizacionPactadaFechaUtc { get; init; }
    public decimal? TotalPactadoUsd { get; init; }
    public bool TieneEnvio { get; init; }

    /// <summary>Importe del envío persistido en la cotización (0 si no hay envío o no tiene costo).</summary>
    public decimal ImporteEnvio { get; init; }

    /// <summary>
    /// Total de la opción elegida (o TotalBase si aún no hay opción) + envío. Calculado en backend
    /// con la misma fórmula que Venta.TotalACobrar; el envío no recibe recargo del plan.
    /// </summary>
    public decimal TotalACobrar { get; init; }

    public TheBuryProject.Models.Enums.TipoServicioVenta? TipoEnvio { get; init; }
    public decimal ImporteArmados { get; init; }

    /// <summary>true = armados y envío ya están dentro de TotalBase/TotalSeleccionado (modelo nuevo).</summary>
    public bool EnvioIncluidoEnTotal { get; init; }
    public IReadOnlyList<CotizacionDetalleResultado> Detalles { get; init; } = Array.Empty<CotizacionDetalleResultado>();
    public IReadOnlyList<CotizacionPagoSimuladoResultado> OpcionesPago { get; init; } = Array.Empty<CotizacionPagoSimuladoResultado>();

    public string? MotivoCancelacion { get; init; }

    // Trazabilidad: venta generada por conversión (null si no fue convertida aún)
    public int? VentaConvertidaId { get; init; }
    public string? NumeroVentaConvertida { get; init; }
}

public sealed class CotizacionDetalleResultado
{
    public int ProductoId { get; init; }
    public string CodigoProductoSnapshot { get; init; } = string.Empty;
    public string NombreProductoSnapshot { get; init; } = string.Empty;
    public decimal Cantidad { get; init; }
    public decimal PrecioUnitarioSnapshot { get; init; }
    public decimal? PrecioUnitarioPactadoUsd { get; init; }
    public decimal? DescuentoPorcentajeSnapshot { get; init; }
    public decimal? DescuentoImporteSnapshot { get; init; }
    public decimal Subtotal { get; init; }
    public TheBuryProject.Models.Enums.TipoServicioVenta? TipoArmado { get; init; }
    public bool EntregaCajaCerrada { get; init; }
    public decimal ArmadoPrecioUnitario { get; init; }
    public decimal ArmadoSubtotal { get; init; }
    public int? ProductoUnidadId { get; init; }
    public string? ProductoUnidadEtiqueta { get; init; }
}

public sealed class CotizacionPagoSimuladoResultado
{
    public CotizacionMedioPagoTipo MedioPago { get; init; }
    public string NombreMedioPago { get; init; } = string.Empty;
    public CotizacionOpcionPagoEstado Estado { get; init; }
    public string? Plan { get; init; }
    public int? CantidadCuotas { get; init; }
    public decimal RecargoPorcentaje { get; init; }
    public decimal DescuentoPorcentaje { get; init; }
    public decimal InteresPorcentaje { get; init; }
    public decimal? TasaMensual { get; init; }
    public decimal? CostoFinancieroTotal { get; init; }
    public decimal Total { get; init; }
    public decimal? ValorCuota { get; init; }
    public bool Recomendado { get; init; }
    public bool Seleccionado { get; init; }
    public string? AdvertenciasJson { get; init; }
}

public sealed class CotizacionListadoItem
{
    public int Id { get; init; }
    public string Numero { get; init; } = string.Empty;
    public DateTime Fecha { get; init; }
    public EstadoCotizacion Estado { get; init; }
    public string Cliente { get; init; } = "Cliente mostrador";
    public decimal TotalBase { get; init; }
    public decimal? TotalSeleccionado { get; init; }
    /// <summary>Total de la opción elegida (o el total base) más el envío que se cobra aparte: el mismo del detalle.</summary>
    public decimal TotalACobrar { get; init; }
    public DateTime? FechaVencimiento { get; init; }
    public CotizacionMedioPagoTipo? MedioPagoSeleccionado { get; init; }
    public string? PlanSeleccionado { get; init; }
    public CodigoMoneda MonedaComercial { get; init; }
    public decimal? TotalPactadoUsd { get; init; }
}

public sealed class CotizacionListadoResultado
{
    /// <summary>Solo si se pidieron con <see cref="CotizacionFiltros.ConConteos"/>.</summary>
    public ConteosCotizaciones? Conteos { get; init; }
    public IReadOnlyList<CotizacionListadoItem> Items { get; init; } = Array.Empty<CotizacionListadoItem>();
    public int Total { get; init; }
    public int Page { get; init; }
    public int PageSize { get; init; }
}

public sealed class CotizacionCancelacionRequest
{
    public string Motivo { get; init; } = string.Empty;
}

public sealed class CotizacionCancelacionResultado
{
    public bool Exitoso { get; init; }
    public List<string> Errores { get; init; } = new();
    public int CotizacionId { get; init; }
    public string? MotivoCancelacion { get; init; }

    public static CotizacionCancelacionResultado Fallido(int cotizacionId, IEnumerable<string> errores) =>
        new() { Exitoso = false, CotizacionId = cotizacionId, Errores = errores.ToList() };
}

/// <summary>
/// Resultado de una corrida de vencimiento. Cada cotización vence por separado: <see cref="Exitoso"/> es <c>true</c> solo si vencieron
/// todas las evaluadas; si alguna quedó pendiente, las demás igual vencieron (ver <see cref="CotizacionesVencidasIds"/>) y
/// <see cref="Pendientes"/> dice cuáles y por qué. Las pendientes se vuelven a evaluar en la corrida siguiente.
/// </summary>
public sealed class CotizacionVencimientoResultado
{
    public bool Exitoso { get; init; }
    public int CantidadEvaluadas { get; init; }
    public int CantidadVencidas { get; init; }
    public List<int> CotizacionesVencidasIds { get; init; } = new();
    public List<string> Advertencias { get; init; } = new();
    public List<string> Errores { get; init; } = new();
    public int CantidadPendientes { get; init; }
    public List<CotizacionVencimientoPendiente> Pendientes { get; init; } = new();

    public static CotizacionVencimientoResultado Fallido(IEnumerable<string> errores) =>
        new() { Exitoso = false, Errores = errores.ToList() };
}

/// <summary>Cotización que no se venció en esta corrida, con el motivo (sin detalle técnico).</summary>
public sealed class CotizacionVencimientoPendiente
{
    public int CotizacionId { get; init; }
    public string Numero { get; init; } = string.Empty;
    public string Motivo { get; init; } = string.Empty;
}
