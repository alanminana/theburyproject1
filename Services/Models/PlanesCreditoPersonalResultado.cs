namespace TheBuryProject.Services.Models;

/// <summary>
/// De dónde salieron los planes efectivos de una venta.
/// </summary>
public enum OrigenPlanesCredito
{
    /// <summary>
    /// No hay tabla de planes aplicable (ni global ni por producto). Rige la configuración
    /// única global: tasa de <c>ConfiguracionesPago</c> y rango mín/máx del método de cálculo.
    /// </summary>
    SinTablaDePlanes = 0,

    /// <summary>Todas las cantidades salen de la tabla global.</summary>
    Global = 1,

    /// <summary>Todos los productos financiados tienen configuración propia.</summary>
    Producto = 2,

    /// <summary>Conviven productos con configuración propia y productos que heredan la global.</summary>
    Mixto = 3
}

/// <summary>
/// Motivo por el que una venta no puede financiarse con Crédito Personal.
/// </summary>
public enum MotivoSinPlanesCredito
{
    Ninguno = 0,

    /// <summary>Los productos de la venta no comparten ninguna cantidad de cuotas.</summary>
    SinInterseccionEntreProductos = 1,

    /// <summary>
    /// No hay planes globales activos y la venta depende de la configuración global. La única
    /// fuente de cantidades disponibles es la tabla de planes: sin planes activos, Crédito
    /// Personal no ofrece cuotas (no se cae a un rango mín/máx).
    /// </summary>
    SinPlanesGlobalesActivos = 2
}

/// <summary>
/// Plan efectivo de la venta para una cantidad de cuotas.
/// </summary>
public sealed record PlanCuotaCreditoPersonal
{
    private static readonly IReadOnlyList<int> SinExclusiones = Array.Empty<int>();

    /// <param name="cantidadCuotas">Cantidad de cuotas habilitada para todos los productos.</param>
    /// <param name="tasaMensual">
    /// Porcentaje de recargo del plan. Autoridad primaria: el valor de la cuota global
    /// (<c>ConfiguracionCreditoPersonalCuota</c>) para esta cantidad. Si esa cuota existe pero no
    /// tiene porcentaje propio, se completa con el recargo único global legacy de
    /// <c>ConfiguracionPago.TasaInteresMensualCreditoPersonal</c> (fallback); solo si ese valor
    /// tampoco está configurado el resultado es <c>null</c> ("configuración inválida"). Si NO
    /// existe cuota global para esta cantidad (solo config de producto), sigue siendo <c>null</c>
    /// sin ningún fallback — nunca la tasa propia del producto, que no es fuente de porcentaje, ni
    /// Perfil, Cliente o Manual, que tampoco lo son.
    /// </param>
    /// <param name="productosConPlanPropio">Productos que aportaron una configuración personalizada.</param>
    /// <param name="incluyeConfiguracionGlobal">Si algún producto aportó su plan heredando la global.</param>
    /// <param name="cuotasSinRecargo">
    /// CSR-ML4: números de cuota (1-based) del plan GLOBAL sin recargo. Viaja junto al plan
    /// resuelto (ver <see cref="PlanesCreditoPersonalResultado"/>) para que los call sites de
    /// <c>IFinancialCalculationService.SimularPlanCredito</c> no vuelvan a consultar
    /// <c>IConfiguracionPagoService.GetCuotasSinRecargoAsync</c> por separado. Al igual que
    /// <paramref name="tasaMensual"/>, es un dato exclusivo del plan GLOBAL
    /// (<c>ConfiguracionCreditoPersonalCuota</c>): Cliente/Perfil/Producto/Manual nunca la aportan
    /// ni la sustituyen. <c>null</c> se normaliza a vacía — vacía también cuando no hay cuotas
    /// marcadas sin recargo para ese plan (comportamiento histórico) o cuando el plan no tiene
    /// entrada global (p. ej. cantidad que solo existe por configuración de producto).
    /// </param>
    public PlanCuotaCreditoPersonal(
        int cantidadCuotas,
        decimal? tasaMensual,
        IReadOnlyList<int> productosConPlanPropio,
        bool incluyeConfiguracionGlobal,
        IReadOnlyList<int>? cuotasSinRecargo = null)
    {
        CantidadCuotas = cantidadCuotas;
        TasaMensual = tasaMensual;
        ProductosConPlanPropio = productosConPlanPropio;
        IncluyeConfiguracionGlobal = incluyeConfiguracionGlobal;
        CuotasSinRecargo = cuotasSinRecargo ?? SinExclusiones;
    }

    public int CantidadCuotas { get; }
    public decimal? TasaMensual { get; }
    public IReadOnlyList<int> ProductosConPlanPropio { get; }
    public bool IncluyeConfiguracionGlobal { get; }
    public IReadOnlyList<int> CuotasSinRecargo { get; }
}

/// <summary>
/// Resultado canónico de resolver los planes de Crédito Personal de una venta.
/// </summary>
/// <remarks>
/// Los planes activos son la ÚNICA fuente de cantidades disponibles. Estados posibles:
/// <list type="bullet">
///   <item>hay planes compatibles → <see cref="EsValido"/> true y <see cref="Planes"/> no vacío;</item>
///   <item>no hay planes globales activos (y la venta los necesita) → <see cref="EsValido"/> false,
///         motivo <see cref="MotivoSinPlanesCredito.SinPlanesGlobalesActivos"/>;</item>
///   <item>la intersección entre productos es vacía → <see cref="EsValido"/> false,
///         motivo <see cref="MotivoSinPlanesCredito.SinInterseccionEntreProductos"/>.</item>
/// </list>
/// Ni "sin planes" ni "intersección vacía" se reinterpretan como "usar el rango global": no existe
/// fallback a un rango mín/máx. <see cref="SinTablaDePlanes"/> / <see cref="RigeConfiguracionUnicaGlobal"/>
/// quedan solo por compatibilidad de dobles de test; el resolutor productivo no los emite.
/// </remarks>
public sealed class PlanesCreditoPersonalResultado
{
    private static readonly IReadOnlyList<PlanCuotaCreditoPersonal> SinPlanes =
        Array.Empty<PlanCuotaCreditoPersonal>();

    private PlanesCreditoPersonalResultado(
        bool esValido,
        MotivoSinPlanesCredito motivo,
        string? mensajeRechazo,
        OrigenPlanesCredito origen,
        IReadOnlyList<PlanCuotaCreditoPersonal> planes,
        IReadOnlyDictionary<int, IReadOnlyList<int>> cantidadesPorProducto)
    {
        EsValido = esValido;
        Motivo = motivo;
        MensajeRechazo = mensajeRechazo;
        Origen = origen;
        Planes = planes;
        CantidadesPorProducto = cantidadesPorProducto;
    }

    public bool EsValido { get; }

    public MotivoSinPlanesCredito Motivo { get; }

    /// <summary>Mensaje funcional listo para mostrar. Solo cuando <see cref="EsValido"/> es false.</summary>
    public string? MensajeRechazo { get; }

    public OrigenPlanesCredito Origen { get; }

    /// <summary>Cantidades comunes a todos los productos, ordenadas. Vacío si no rige tabla de planes.</summary>
    public IReadOnlyList<PlanCuotaCreditoPersonal> Planes { get; }

    /// <summary>Cantidades que admite cada producto por separado. Para diagnóstico y mensajes.</summary>
    public IReadOnlyDictionary<int, IReadOnlyList<int>> CantidadesPorProducto { get; }

    /// <summary>
    /// No hay tabla de planes que restrinja la venta: rige la tasa única global y el rango
    /// mín/máx del método de cálculo. NO equivale a "sin planes compatibles".
    /// </summary>
    public bool RigeConfiguracionUnicaGlobal => EsValido && Origen == OrigenPlanesCredito.SinTablaDePlanes;

    /// <summary>
    /// B-9: sin planes globales que se ofrezcan, el rechazo se arregla en Configuración (planes de cuotas). La falta de una cantidad común
    /// entre productos no: se resuelve en la venta o en cada producto.
    /// </summary>
    public TheBuryProject.Models.Enums.FaltaConfiguracion? Falta =>
        Motivo == MotivoSinPlanesCredito.SinPlanesGlobalesActivos ? TheBuryProject.Models.Enums.FaltaConfiguracion.PlanesCreditoPersonal : null;

    public PlanCuotaCreditoPersonal? BuscarPlan(int cantidadCuotas) =>
        Planes.FirstOrDefault(p => p.CantidadCuotas == cantidadCuotas);

    public static PlanesCreditoPersonalResultado SinTablaDePlanes() =>
        new(true, MotivoSinPlanesCredito.Ninguno, null, OrigenPlanesCredito.SinTablaDePlanes,
            SinPlanes, new Dictionary<int, IReadOnlyList<int>>());

    public static PlanesCreditoPersonalResultado Resuelto(
        IReadOnlyList<PlanCuotaCreditoPersonal> planes,
        OrigenPlanesCredito origen,
        IReadOnlyDictionary<int, IReadOnlyList<int>>? cantidadesPorProducto = null) =>
        new(true, MotivoSinPlanesCredito.Ninguno, null, origen, planes,
            cantidadesPorProducto ?? new Dictionary<int, IReadOnlyList<int>>());

    public static PlanesCreditoPersonalResultado SinInterseccion(
        string mensajeRechazo,
        IReadOnlyDictionary<int, IReadOnlyList<int>> cantidadesPorProducto) =>
        new(false, MotivoSinPlanesCredito.SinInterseccionEntreProductos, mensajeRechazo,
            OrigenPlanesCredito.Producto, SinPlanes, cantidadesPorProducto);

    /// <summary>
    /// No hay planes globales activos y la venta los necesita: Crédito Personal no ofrece cuotas.
    /// Rechazo explícito, sin fallback a un rango mín/máx.
    /// </summary>
    public static PlanesCreditoPersonalResultado SinPlanesGlobales(
        string mensajeRechazo,
        IReadOnlyDictionary<int, IReadOnlyList<int>>? cantidadesPorProducto = null) =>
        new(false, MotivoSinPlanesCredito.SinPlanesGlobalesActivos, mensajeRechazo,
            OrigenPlanesCredito.SinTablaDePlanes, SinPlanes,
            cantidadesPorProducto ?? new Dictionary<int, IReadOnlyList<int>>());
}
