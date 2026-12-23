using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.ViewModels;

/// <summary>
/// ViewModel para iniciar una devolución rápida desde la grilla/detalle de ventas.
/// </summary>
public class CrearDevolucionRapidaViewModel
{
    [Required]
    public int VentaId { get; set; }

    [Required]
    public int ClienteId { get; set; }

    [Required(ErrorMessage = "Elegí un motivo.")]
    [Display(Name = "Motivo")]
    public MotivoDevolucion Motivo { get; set; }

    [Required(ErrorMessage = "Elegí cómo se resuelve.")]
    [Display(Name = "Resolución")]
    public TipoResolucionDevolucion TipoResolucion { get; set; } = TipoResolucionDevolucion.NotaCredito;

    [Display(Name = "Registrar egreso en caja")]
    public bool RegistrarEgresoCaja { get; set; }

    [Required(ErrorMessage = "Contá qué pasó.")]
    [StringLength(1000, MinimumLength = 20, ErrorMessage = "Contá qué pasó con al menos 20 letras (hasta 1000).")]
    [Display(Name = "Descripción")]
    public string Descripcion { get; set; } = string.Empty;

    public List<CrearDevolucionRapidaItemViewModel> Items { get; set; } = new();
}

public class CrearDevolucionRapidaItemViewModel
{
    public int ProductoId { get; set; }
    public string ProductoNombre { get; set; } = string.Empty;
    public string? ProductoCodigo { get; set; }
    public int CantidadDisponible { get; set; }
    public decimal PrecioUnitario { get; set; }
    /// <summary>Importe a reintegrar (en CENTAVOS enteros: evita ambigüedad de separadores con la cultura es-AR) que mostró la vista previa; el servidor lo verifica.</summary>
    public long? ImporteEsperadoCentavos { get; set; }

    public bool Seleccionado { get; set; }

    [Range(0, int.MaxValue)]
    public int CantidadDevolver { get; set; }

    [Required]
    public EstadoProductoDevuelto EstadoProducto { get; set; } = EstadoProductoDevuelto.Nuevo;
}

/// <summary>
/// ViewModel para detalles de devolución
/// </summary>
public class DevolucionDetallesViewModel
{
    public Devolucion Devolucion { get; set; } = null!;
    public List<DevolucionDetalle> Detalles { get; set; } = new();
    public NotaCredito? NotaCredito { get; set; }
    public RMA? RMA { get; set; }

    /// <summary>Etapa 2 (decisión 5): parte del reembolso que se devuelve (o se devolvió) en dólares billete, si la venta se cobró así.</summary>
    public TheBuryProject.Services.Moneda.ReembolsoEnDolares? ReembolsoEnDolares { get; set; }

    /// <summary>La venta se cobró por caja: admite reembolso en efectivo.</summary>
    public bool VentaCobradaPorCaja { get; set; } = true;

    /// <summary>La venta tiene un crédito personal vigente: no se puede aprobar ni completar.</summary>
    public bool CreditoVigente { get; set; }

    /// <summary>Quien mira tiene su turno de caja abierto: lo necesita para completar un reembolso.</summary>
    public bool CajaAbierta { get; set; } = true;

    /// <summary>Sin turno vigente, pero con uno de otro día sin cerrar.</summary>
    public bool TurnoAnteriorAbierto { get; set; }

    /// <summary>Observaciones internas que no repiten lo que ya muestra la pantalla.</summary>
    public string? NotaInterna { get; set; }

    /// <summary>Proveedores para el reclamo; null si ahora no se puede crear (estado, permiso o reclamo ya hecho).</summary>
    public List<SelectListItem>? Proveedores { get; set; }

    /// <summary>Lo que se entrega al completar un cambio; null si no hay un cambio por completar.</summary>
    public CambioEntregaViewModel? Cambio { get; set; }

    /// <summary>Lo que el cliente se llevó en un cambio terminado; null si no es un cambio terminado.</summary>
    public IReadOnlyList<CambioEntregado>? SeLlevo { get; set; }

    /// <summary>Qué pasó con el dinero en un cambio por otro producto terminado; null si no corresponde.</summary>
    public CambioDinero? DineroDelCambio { get; set; }
}

/// <summary>Un renglón de lo que el cliente se lleva en un cambio, como lo carga quien completa la devolución.</summary>
public class CambioEntregaRenglon
{
    /// <summary>Valor de <see cref="Unidades"/> cuando lo que se lleva no tiene número de unidad.</summary>
    public const int SinNumero = 0;

    public string? Codigo { get; set; }
    public int? Cantidad { get; set; }

    /// <summary>Si el producto tiene unidades en stock, una elección por cada una que se lleva: la unidad o <see cref="SinNumero"/>.</summary>
    public List<int?> Unidades { get; set; } = new();
}

/// <summary>Un producto que se puede entregar en un cambio.</summary>
/// <param name="Cantidad">La que se lleva: la devuelta en el cambio por el mismo producto, la escrita en el cambio por otro.</param>
/// <param name="ExigeUnidad">Solo sale eligiendo una de sus unidades (número de serie obligatorio).</param>
/// <param name="SinNumero">Cuántas del stock se pueden entregar sin número de unidad.</param>
/// <param name="Unidades">Unidades en stock para elegir.</param>
public sealed record CambioEntregaProducto(
    string Codigo, string Nombre, int? Cantidad, decimal Stock, bool ExigeUnidad, decimal SinNumero, IReadOnlyList<CambioEntregaUnidad> Unidades)
{
    /// <summary>Por qué no se puede entregar esa cantidad; null si alcanza.</summary>
    public string? Falta =>
        Cantidad > Stock ? $"No hay stock de {Nombre} para el cambio: hay {Stock:0.##} y se {Necesita}."
        : ExigeUnidad && Cantidad > Unidades.Count ? $"{Nombre} se entrega con número de unidad: hay {Unidades.Count} en stock para elegir y se {Necesita}."
        // Mercado Libre ya reingresó la que el cliente devuelve: cuenta en el stock, pero no es la que se lleva.
        : Cantidad > Unidades.Count + SinNumero ? $"No hay stock de {Nombre} para el cambio: sin contar lo que devuelve, hay {Unidades.Count + SinNumero:0.##} y se {Necesita}."
        : null;

    private string Necesita => $"{(Cantidad == 1 ? "necesita" : "necesitan")} {Cantidad}";
}

public sealed record CambioEntregaUnidad(int Id, string Codigo, string? NumeroSerie);

/// <summary>Un producto que el cliente se llevó en un cambio.</summary>
public sealed record CambioEntregado(string Codigo, string Nombre, decimal Cantidad, IReadOnlyList<CambioEntregaUnidad> Unidades);

/// <summary>Lo que pregunta el diálogo de completar cuando la devolución es un cambio.</summary>
public class CambioEntregaViewModel
{
    /// <summary>Cambio por otro producto: hay que decir cuál. Si no, es el mismo que devuelve.</summary>
    public bool EligeProducto { get; init; }

    public IReadOnlyList<CambioEntregaProducto> Productos { get; init; } = [];

    /// <summary>Lo que ya se había cargado, si el servidor rechazó el envío.</summary>
    public IReadOnlyList<CambioEntregaRenglon> Escrito { get; init; } = [];

    /// <summary>Renglones para cargar en el cambio por otro producto; el primero es obligatorio.</summary>
    public int Renglones { get; init; }

    public int CantidadDevuelta { get; init; }

    /// <summary>El campo del diálogo que explica el error al volver de un rechazo.</summary>
    public string? DescritoPor { get; set; }

    /// <summary>El cambio por el mismo producto no se puede hacer porque no hay stock.</summary>
    public string? SinStock => EligeProducto ? null : Productos.Select(p => p.Falta).FirstOrDefault(f => f != null);

    /// <summary>Cambio por otro producto: la diferencia de precio con lo cargado (la calcula el servidor). Null en el cambio por el mismo.</summary>
    public CambioDiferencia? Diferencia { get; init; }

    /// <summary>Lo que se había elegido para la diferencia, si el servidor rechazó el envío.</summary>
    public CambioDiferenciaEleccion? Eleccion { get; init; }

    /// <summary>Quien completa tiene su turno de caja abierto: lo necesita para cobrar la diferencia o devolver el saldo en efectivo.</summary>
    public bool CajaAbierta { get; init; } = true;

    /// <summary>Dirección que la pantalla consulta para mostrar la diferencia mientras se carga lo que se lleva.</summary>
    public string? UrlDiferencia { get; init; }
}

/// <summary>Cómo se le devuelve al cliente el saldo de un cambio por otro producto que cuesta menos.</summary>
public enum SaldoDeCambio
{
    /// <summary>En efectivo, de la caja abierta de quien completa (solo si la venta se cobró por caja).</summary>
    Reembolso = 1,

    /// <summary>Con una nota de crédito en pesos por el saldo, emitida al completar.</summary>
    NotaCredito = 2
}

/// <summary>Lo que elige quien completa un cambio por otro producto con diferencia de precio, y la diferencia que le mostró la pantalla.</summary>
public class CambioDiferenciaEleccion
{
    /// <summary>
    /// La diferencia que mostró la pantalla, en CENTAVOS enteros (sin ambigüedad de separadores con la cultura es-AR): positiva, paga el cliente;
    /// negativa, se le devuelve. El servidor la recalcula y, si no coincide, rechaza para que se confirme de nuevo.
    /// </summary>
    public long? VistaCentavos { get; set; }

    /// <summary>Si cuesta menos: cómo se le devuelve el saldo.</summary>
    public SaldoDeCambio? Saldo { get; set; }

    /// <summary>Si cuesta más: cómo paga el cliente (solo efectivo o transferencia).</summary>
    public TipoPago? Medio { get; set; }
}

/// <summary>
/// Diferencia de precio de un cambio por otro producto: lo que se lleva menos lo que devuelve, los dos a precio de hoy, con el mismo resolver de una
/// venta nueva (sin descuentos ni recargos del medio). La calcula el servidor; la pantalla solo la muestra.
/// </summary>
public sealed record CambioDiferencia
{
    /// <summary>Lo que devuelve, a precio de hoy. Null si algo de lo devuelto no tiene precio vigente.</summary>
    public decimal? ValorDevuelto { get; init; }

    /// <summary>Lo que se lleva, a precio de hoy. Null mientras falte cargarlo, o si algo no tiene precio vigente.</summary>
    public decimal? ValorSeLleva { get; init; }

    /// <summary>Lo que se pagó por lo devuelto: tope de lo que se le devuelve.</summary>
    public decimal TotalDevolucion { get; init; }

    /// <summary>La venta se cobró por caja: el saldo se puede devolver en efectivo.</summary>
    public bool AdmiteReembolso { get; init; }

    /// <summary>Por qué el cambio no se puede completar así (sin precio vigente, venta pactada en dólares con diferencia); null si se puede.</summary>
    public string? Bloqueo { get; init; }

    /// <summary>Lo que se lleva menos lo que devuelve; null mientras falte un valor.</summary>
    public decimal? Diferencia => ValorDevuelto is { } devuelto && ValorSeLleva is { } seLleva ? seLleva - devuelto : null;

    /// <summary>La diferencia en centavos, como la envía la pantalla.</summary>
    public long? Centavos => Diferencia is { } diferencia ? (long)(diferencia * 100m) : null;

    /// <summary>Lo que paga el cliente si cuesta más.</summary>
    public decimal ACobrar => Bloqueo is null && Diferencia is > 0m ? Diferencia.Value : 0m;

    /// <summary>Lo que se le devuelve si cuesta menos: nunca más de lo que pagó por lo que devuelve.</summary>
    public decimal SaldoADevolver => Bloqueo is null && Diferencia is < 0m ? Math.Min(-Diferencia.Value, Math.Max(0m, TotalDevolucion)) : 0m;

    /// <summary>Lo devuelto vale hoy más de lo que se pagó: se devuelve solo lo pagado.</summary>
    public bool SaldoConTope => SaldoADevolver > 0m && -Diferencia!.Value > SaldoADevolver;

    /// <summary>Si el saldo se devuelve en efectivo: la parte que sale en dólares billete porque la venta se cobró así (el resto, en pesos).</summary>
    public TheBuryProject.Services.Moneda.ReembolsoEnDolares? SaldoEnDolares { get; init; }

    // ------------------------------------------------------------------ Textos (los mismos en la pantalla y en la consulta de la pantalla)

    /// <summary>La cuenta en tres renglones: lo que devuelve, lo que se lleva y la diferencia.</summary>
    public IReadOnlyList<RenglonDeCuenta> Cuenta =>
    [
        new("Lo que devuelve, a precio de hoy", Importe(ValorDevuelto)),
        new("Lo que se lleva, a precio de hoy", ValorSeLleva is null && Bloqueo is null ? "Falta elegirlo" : Importe(ValorSeLleva)),
        new("Diferencia", TextoDiferencia, SaldoConTope ? "Se le devuelve lo que pagó: hoy lo que devuelve vale más." : null, Resultado: true)
    ];

    private string TextoDiferencia =>
        Bloqueo is not null || Diferencia is not { } diferencia ? "—"
        : ACobrar > 0m ? $"El cliente paga {EnUnRenglon($"{ACobrar:C2}")}"
        : SaldoADevolver > 0m ? $"Le devolvés {EnUnRenglon($"{SaldoADevolver:C2}")}"
        : diferencia < 0m ? "No pagó nada por lo que devuelve"
        : "Sin diferencia";

    /// <summary>Por qué no se puede devolver el saldo en efectivo, o de dónde sale.</summary>
    public string AyudaReembolso(bool cajaAbierta) =>
        !AdmiteReembolso ? "Esta venta no se cobró por caja: el saldo se devuelve con nota de crédito."
        : !cajaAbierta ? "Necesita tu caja abierta."
        : SaldoEnDolares is { } dolares
            ? $"Sale de tu caja: {EnUnRenglon(TheBuryProject.Helpers.FormatoUsd.Texto(dolares.MontoUsd))} en billetes"
              + (SaldoADevolver - dolares.EquivalentePesos > 0m ? $" y {EnUnRenglon($"{SaldoADevolver - dolares.EquivalentePesos:C2}")}." : ".")
        : "Sale de tu caja.";

    /// <summary>Se puede devolver el saldo en efectivo: la venta pasó por caja y quien completa tiene la suya abierta.</summary>
    public bool ReembolsoPosible(bool cajaAbierta) => AdmiteReembolso && cajaAbierta;

    /// <summary>Lo que falta para mover la caja; null si no hace falta o ya está abierta.</summary>
    public string? AvisoCaja(bool cajaAbierta) =>
        cajaAbierta ? null
        : ACobrar > 0m ? "Abrí tu caja para cobrar la diferencia."
        : SaldoADevolver > 0m && AdmiteReembolso ? "Para devolver el saldo en efectivo, abrí tu caja. Si no, elegí nota de crédito."
        : null;

    private static string Importe(decimal? valor) => valor is { } v ? EnUnRenglon($"{v:C2}") : "—";
    private static string EnUnRenglon(string importe) => importe.Replace(' ', '\u00a0');
}

/// <summary>Un renglón de una cuenta «concepto … importe» (<c>.erp-cuenta</c>; en el navegador, <c>TheBury.cuentaEnRenglones</c>).</summary>
public sealed record RenglonDeCuenta(string Concepto, string Importe, string? Nota = null, bool Resultado = false);

/// <summary>Qué pasó con el dinero en un cambio por otro producto ya terminado, leído de la caja y de la nota de crédito.</summary>
/// <param name="Cobrado">Lo que pagó el cliente por la diferencia; 0 si no pagó nada.</param>
/// <param name="MedioCobro">Cómo la pagó.</param>
/// <param name="DevueltoEnPesos">Saldo devuelto en efectivo en pesos.</param>
/// <param name="DevueltoEnDolares">Parte del saldo devuelta en dólares billete, si la venta se cobró así.</param>
/// <param name="EnNotaCredito">Saldo que quedó en la nota de crédito.</param>
public sealed record CambioDinero(
    decimal Cobrado, TipoPago? MedioCobro, decimal DevueltoEnPesos, TheBuryProject.Services.Moneda.ReembolsoEnDolares? DevueltoEnDolares, decimal EnNotaCredito)
{
    /// <summary>Qué pasó con la diferencia, en una frase.</summary>
    public string Frase =>
        Cobrado > 0m ? $"El cliente pagó la diferencia: {EnUnRenglon($"{Cobrado:C2}")} {(MedioCobro == TipoPago.Transferencia ? "por transferencia" : "en efectivo")}."
        : DevueltoEnPesos > 0m || DevueltoEnDolares is not null ? $"Se le devolvió el saldo en efectivo: {Devuelto}."
        : EnNotaCredito > 0m ? $"El saldo quedó en una nota de crédito: {EnUnRenglon($"{EnNotaCredito:C2}")}."
        : "Cuesta lo mismo que lo que devolvió: no hubo diferencia de precio.";

    /// <summary>Lo devuelto en efectivo: los dólares billete con que se pagó y, si queda una parte, los pesos.</summary>
    private string Devuelto =>
        DevueltoEnDolares is { } dolares
            ? EnUnRenglon(TheBuryProject.Helpers.FormatoUsd.Texto(dolares.MontoUsd)) + (DevueltoEnPesos > 0m ? $" y {EnUnRenglon($"{DevueltoEnPesos:C2}")}" : "")
            : EnUnRenglon($"{DevueltoEnPesos:C2}");

    private static string EnUnRenglon(string importe) => importe.Replace(' ', '\u00a0');
}

/// <summary>
/// ViewModel para crear garantía
/// </summary>
public class CrearGarantiaViewModel
{
    [Required]
    [Display(Name = "Venta Detalle")]
    public int VentaDetalleId { get; set; }

    [Required]
    [Display(Name = "Producto")]
    public int ProductoId { get; set; }

    [Required]
    [Display(Name = "Cliente")]
    public int ClienteId { get; set; }

    [Required]
    [Display(Name = "Fecha de Inicio")]
    [DataType(DataType.Date)]
    public DateTime FechaInicio { get; set; } = DateTime.UtcNow;

    [Required]
    [Range(1, 60, ErrorMessage = "Los meses de garantía deben estar entre 1 y 60")]
    [Display(Name = "Meses de Garantía")]
    public int MesesGarantia { get; set; } = 12;

    [Display(Name = "Garantía Extendida")]
    public bool GarantiaExtendida { get; set; } = false;

    [Display(Name = "Condiciones de Garantía")]
    [StringLength(1000)]
    public string? CondicionesGarantia { get; set; }

    [Display(Name = "Observaciones")]
    [StringLength(500)]
    public string? ObservacionesActivacion { get; set; }
}

/// <summary>
/// ViewModel para crear RMA
/// </summary>
public class CrearRMAViewModel
{
    [Required]
    [Display(Name = "Devolución")]
    public int DevolucionId { get; set; }

    [Required]
    [Display(Name = "Proveedor")]
    public int ProveedorId { get; set; }

    [Required]
    [StringLength(1000, MinimumLength = 20)]
    [Display(Name = "Motivo de Solicitud")]
    public string MotivoSolicitud { get; set; } = string.Empty;

    // Info de la devolución (solo lectura)
    public string? NumeroDevolucion { get; set; }
    public string? ClienteNombre { get; set; }
    public decimal? MontoDevolucion { get; set; }
}

/// <summary>
/// ViewModel para gestionar RMA
/// </summary>
public class GestionarRMAViewModel
{
    public RMA RMA { get; set; } = null!;

    [Display(Name = "Número RMA Proveedor")]
    [StringLength(50)]
    public string? NumeroRMAProveedor { get; set; }

    [Display(Name = "Número de Guía")]
    [StringLength(50)]
    public string? NumeroGuiaEnvio { get; set; }

    [Display(Name = "Tipo de Resolución")]
    public TipoResolucionRMA? TipoResolucion { get; set; }

    [Display(Name = "Monto Reembolso")]
    [DataType(DataType.Currency)]
    public decimal? MontoReembolso { get; set; }

    [Display(Name = "Detalle de Resolución")]
    [StringLength(1000)]
    public string? DetalleResolucion { get; set; }

    [Display(Name = "Observaciones del Proveedor")]
    [StringLength(500)]
    public string? ObservacionesProveedor { get; set; }
}

/// <summary>
/// ViewModel para notas de crédito del cliente
/// </summary>
public class NotasCreditoClienteViewModel
{
    public int ClienteId { get; set; }
    public string ClienteNombre { get; set; } = string.Empty;
    public string ClienteDocumento { get; set; } = string.Empty;
    public List<NotaCredito> NotasVigentes { get; set; } = new();
    public List<NotaCredito> NotasUtilizadas { get; set; } = new();
    public decimal CreditoTotalDisponible { get; set; }
}
