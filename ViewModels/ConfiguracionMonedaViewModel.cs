using System.ComponentModel.DataAnnotations;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Moneda;

namespace TheBuryProject.ViewModels
{
    public class ConfiguracionMonedaViewModel
    {
        public EstadoDolar Estado { get; set; } = null!;
        public PaginaHistorialDolar Historial { get; set; } = null!;
        public IReadOnlyList<DolarActualizacionIntento> Intentos { get; set; } = [];
        public TipoDolar? FiltroTipo { get; set; }
        public CargaManualDolarViewModel Manual { get; set; } = new();
        public ConfiguracionCotizacionViewModel Config { get; set; } = new();

        /// <summary>Fase 4.8 (D48-02): tope del vuelto al recibir dólares billete. Null si la caja en dólares no está disponible.</summary>
        public EstadoVueltoDolares? VueltoDolares { get; set; }

        /// <summary>Formulario que volvió con errores y se muestra desplegado: <see cref="FormularioManual"/> o <see cref="FormularioConfiguracion"/>.</summary>
        public string? FormularioConErrores { get; set; }

        public const string FormularioManual = "manual";
        public const string FormularioConfiguracion = "configuracion";
    }

    public class CargaManualDolarViewModel
    {
        public const string VigenciaHastaFecha = "fecha";
        public const string VigenciaIndefinida = "indefinida";

        [Display(Name = "Dólar oficial comprador")]
        [Required(ErrorMessage = "Ingresá el valor comprador")]
        [Range(1, 10_000_000, ErrorMessage = "El valor comprador debe estar entre 1 y 10.000.000")]
        [TheBuryProject.Validation.MontoSinAmbiguedad]
        public decimal? Compra { get; set; }

        [Display(Name = "Dólar oficial vendedor (opcional)")]
        [Range(1, 10_000_000, ErrorMessage = "El valor vendedor debe estar entre 1 y 10.000.000")]
        [TheBuryProject.Validation.MontoSinAmbiguedad]
        public decimal? Venta { get; set; }

        [Required]
        public string Vigencia { get; set; } = VigenciaHastaFecha;

        /// <summary>Hora de Argentina, como la carga el usuario.</summary>
        [Display(Name = "Vigente hasta (hora de Argentina)")]
        public DateTime? VigenteHasta { get; set; }

        [Display(Name = "Motivo")]
        [Required(ErrorMessage = "Indicá el motivo de la carga manual")]
        [StringLength(500, MinimumLength = 5, ErrorMessage = "El motivo debe tener entre 5 y 500 caracteres")]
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
        [Display(Name = "Actualizar automáticamente")]
        public bool ActualizacionAutomatica { get; set; }

        [Display(Name = "Fuente")]
        public FuenteCotizacionDolar FuenteAutomatica { get; set; } = FuenteCotizacionDolar.DolarApi;

        [Display(Name = "Frecuencia de actualización")]
        [Range(60, 1440, ErrorMessage = "La frecuencia debe estar entre 60 y 1440 minutos")]
        public int FrecuenciaMinutos { get; set; } = 180;

        [Display(Name = "Antigüedad máxima del dato (horas)")]
        [Range(1, 720, ErrorMessage = "La antigüedad máxima debe estar entre 1 y 720 horas")]
        public int HorasVigenciaDato { get; set; } = 96;

        [Display(Name = "Variación máxima sin confirmación (%)")]
        [Range(1, 100, ErrorMessage = "La variación máxima debe estar entre 1 % y 100 %")]
        public decimal VariacionMaximaPorcentaje { get; set; } = 15m;

        public byte[]? RowVersion { get; set; }
    }
}
