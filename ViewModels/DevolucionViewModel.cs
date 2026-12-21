using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using TheBuryProject.Models.Entities;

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
