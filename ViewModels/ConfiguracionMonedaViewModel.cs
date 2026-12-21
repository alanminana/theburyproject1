using System.ComponentModel.DataAnnotations;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Moneda;

namespace TheBuryProject.ViewModels
{
    /// <summary>
    /// Configuración → Dólar: cuatro vistas con URL propia (<c>?tab=</c>). Cada una carga solo sus datos; lo que no usa queda en null.
    /// </summary>
    public class ConfiguracionMonedaViewModel
    {
        public const string TabHoy = "hoy";
        public const string TabAjustes = "ajustes";
        public const string TabPrecios = "precios";
        public const string TabHistorial = "historial";

        public string Tab { get; set; } = TabHoy;
        public EstadoDolar Estado { get; set; } = null!;

        /// <summary>Hoy: los últimos cambios del oficial. Historial: la página pedida.</summary>
        public PaginaHistorialDolar? Historial { get; set; }

        public IReadOnlyList<DolarActualizacionIntento> Intentos { get; set; } = [];
        public TipoDolar? FiltroTipo { get; set; }
        public CargaManualDolarViewModel Manual { get; set; } = new();
        public ConfiguracionCotizacionViewModel Config { get; set; } = new();

        /// <summary>Últimas conversiones de precios, de la más nueva a la más vieja.</summary>
        public IReadOnlyList<ConversionMonetaria> Conversiones { get; set; } = [];

        /// <summary>Null si no se pudo consultar el tamaño de la base.</summary>
        public CapacidadAuditoria? Capacidad { get; set; }

        /// <summary>Fase 4.8 (D48-02): tope del vuelto al recibir dólares billete. Null si la caja en dólares no está disponible.</summary>
        public EstadoVueltoDolares? VueltoDolares { get; set; }

        /// <summary>Tope y motivo tal como se escribieron, si el servidor los rechazó.</summary>
        public (decimal? Tope, string? Motivo)? VueltoRechazado { get; set; }

        /// <summary>
        /// Formulario que volvió con errores y se muestra abierto: <see cref="FormularioManual"/>, <see cref="FormularioConfiguracion"/>
        /// o <see cref="FormularioVuelto"/>.
        /// </summary>
        public string? FormularioConErrores { get; set; }

        public const string FormularioManual = "manual";
        public const string FormularioConfiguracion = "configuracion";
        public const string FormularioVuelto = "vuelto";
    }

    public class CargaManualDolarViewModel
    {
        public const string VigenciaHastaFecha = "fecha";
        public const string VigenciaIndefinida = "indefinida";

        [Display(Name = "Precio de compra")]
        [Required(ErrorMessage = "Ingresá el precio de compra.")]
        [Range(1, 10_000_000, ErrorMessage = "El precio de compra debe estar entre 1 y 10.000.000.")]
        [TheBuryProject.Validation.MontoSinAmbiguedad]
        public decimal? Compra { get; set; }

        [Display(Name = "Precio de venta (opcional)")]
        [Range(1, 10_000_000, ErrorMessage = "El precio de venta debe estar entre 1 y 10.000.000.")]
        [TheBuryProject.Validation.MontoSinAmbiguedad]
        public decimal? Venta { get; set; }

        [Required]
        public string Vigencia { get; set; } = VigenciaHastaFecha;

        /// <summary>Hora de Argentina, como la carga el usuario.</summary>
        [Display(Name = "Fecha y hora")]
        public DateTime? VigenteHasta { get; set; }

        [Display(Name = "Motivo")]
        [Required(ErrorMessage = "Indicá el motivo.")]
        [StringLength(500, MinimumLength = 5, ErrorMessage = "El motivo debe tener entre 5 y 500 caracteres.")]
        public string? Motivo { get; set; }

        [Display(Name = "Confirmo que el valor es correcto aunque difiera mucho de la cotización actual")]
        public bool ConfirmaVariacion { get; set; }

        /// <summary>
        /// Valor comprador que el servidor rechazó por variación excesiva, leído de <see cref="TokenVariacion"/>; nunca del
        /// formulario. La confirmación solo vale para ese mismo valor: marcada de antemano, o después de cambiar el valor,
        /// no saltea el control.
        /// </summary>
        [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever]
        public decimal? CompraConfirmada { get; set; }

        /// <summary>Constancia protegida por el servidor (usuario, valor y vencimiento) del rechazo por variación.</summary>
        public string? TokenVariacion { get; set; }

        /// <summary>Hay una variación excesiva detectada para el valor actual: la vista muestra la confirmación.</summary>
        public bool PideConfirmarVariacion => CompraConfirmada is { } marcada && marcada == Compra;
    }

    public class ConfiguracionCotizacionViewModel
    {
        [Display(Name = "Actualizar el dólar automáticamente")]
        public bool ActualizacionAutomatica { get; set; }

        [Display(Name = "De dónde sale el dato")]
        public FuenteCotizacionDolar FuenteAutomatica { get; set; } = FuenteCotizacionDolar.DolarApi;

        [Display(Name = "Cada cuánto se consulta")]
        [Range(60, 1440, ErrorMessage = "La frecuencia debe estar entre 60 y 1440 minutos.")]
        public int FrecuenciaMinutos { get; set; } = 180;

        [Display(Name = "Un dato es viejo después de")]
        [Range(1, 720, ErrorMessage = "Ingresá entre 1 y 720 horas.")]
        public int HorasVigenciaDato { get; set; } = 96;

        [Display(Name = "Pedir revisión si cambia más de")]
        [Range(1, 100, ErrorMessage = "Ingresá entre 1 % y 100 %.")]
        public decimal VariacionMaximaPorcentaje { get; set; } = 15m;

        public byte[]? RowVersion { get; set; }
    }
}
