using System.ComponentModel.DataAnnotations;
using TheBuryProject.Models.Enums;
using TheBuryProject.Validation;

namespace TheBuryProject.ViewModels
{
    public class VentaEnvioViewModel
    {
        public int Id { get; set; }

        public int VentaId { get; set; }

        [Display(Name = "Estado del envío")]
        public EstadoEnvio Estado { get; set; } = EstadoEnvio.Pendiente;

        [Display(Name = "Destinatario")]
        [Required(ErrorMessage = "El destinatario es requerido")]
        [StringLength(200)]
        public string Destinatario { get; set; } = string.Empty;

        [Display(Name = "Teléfono")]
        [StringLength(30)]
        [TelefonoArgentino]
        public string? Telefono { get; set; }

        [Display(Name = "Domicilio de entrega")]
        [Required(ErrorMessage = "El domicilio de entrega es requerido")]
        [StringLength(300)]
        [DomicilioReal]
        public string Domicilio { get; set; } = string.Empty;

        [Display(Name = "Localidad")]
        [StringLength(100)]
        [SoloLetras(MinLength = 2, MaxWordLength = 20, MaxWords = 6, PermitirDigitos = true)]
        public string? Localidad { get; set; }

        [Display(Name = "Provincia")]
        [StringLength(100)]
        [SoloLetras(MinLength = 2, MaxWordLength = 20, MaxWords = 6)]
        public string? Provincia { get; set; }

        [Display(Name = "Código postal")]
        [StringLength(20)]
        [CodigoPostalArgentino]
        public string? CodigoPostal { get; set; }

        [Display(Name = "Transportista")]
        [StringLength(150)]
        public string? Transportista { get; set; }

        [Display(Name = "N° de seguimiento")]
        [StringLength(100)]
        public string? NumeroSeguimiento { get; set; }

        [Display(Name = "Costo de envío"), DataType(DataType.Currency)]
        [MontoArgentino]
        public decimal? CostoEnvio { get; set; }

        /// <summary>Envío Ciudad / Rural. El costo lo fija el servidor con el precio global del tipo.</summary>
        [Display(Name = "Tipo de envío")]
        public TipoServicioVenta? TipoEnvio { get; set; }

        /// <summary>true = el costo ya está dentro de Venta.Total; false = envío legacy cobrado aparte.</summary>
        public bool IncluidoEnTotal { get; set; }

        public decimal? CostoFueraDelTotal => IncluidoEnTotal ? null : CostoEnvio;

        public string TipoEnvioDisplay => TipoEnvio?.NombreVisible() ?? "Envío a domicilio";

        [Display(Name = "Fecha programada")]
        [DataType(DataType.Date)]
        public DateTime? FechaProgramada { get; set; }

        /// <summary>Cuándo se creó / se tocó por última vez el envío (auditoría), para el historial de la venta.</summary>
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public DateTime FechaUltimoCambio => UpdatedAt ?? CreatedAt;

        public DateTime? FechaDespacho { get; set; }
        public DateTime? FechaEntregaReal { get; set; }

        [StringLength(500)]
        public string? MotivoNoEntrega { get; set; }

        [Display(Name = "Observaciones")]
        [StringLength(500)]
        public string? Observaciones { get; set; }

        #region Presentación

        public string EstadoDisplay => Estado switch
        {
            EstadoEnvio.Pendiente => "Pendiente",
            EstadoEnvio.Preparando => "Preparando",
            EstadoEnvio.Despachado => "Despachado",
            EstadoEnvio.EnCamino => "En camino",
            EstadoEnvio.Entregado => "Entregado",
            EstadoEnvio.Fallido => "Entrega fallida",
            EstadoEnvio.Cancelado => "Cancelado",
            EstadoEnvio.Reprogramado => "Reprogramado",
            _ => Estado.ToString()
        };

        public string EstadoPillClass => Estado switch
        {
            EstadoEnvio.Pendiente => "pill-slate",
            EstadoEnvio.Preparando => "pill-blue",
            EstadoEnvio.Despachado => "pill-cyan",
            EstadoEnvio.EnCamino => "pill-amber",
            EstadoEnvio.Entregado => "pill-green",
            EstadoEnvio.Fallido => "pill-red",
            EstadoEnvio.Cancelado => "pill-red",
            EstadoEnvio.Reprogramado => "pill-amber",
            _ => "pill-slate"
        };

        /// <summary>
        /// Variante badge-erp (estilo global) para pantallas que no cargan los .pill locales de
        /// Centro de Ventas, como Venta/Details.
        /// </summary>
        public string EstadoBadgeClass => Estado switch
        {
            EstadoEnvio.Entregado => "badge-erp-success",
            EstadoEnvio.Cancelado or EstadoEnvio.Fallido => "badge-erp-danger",
            EstadoEnvio.Reprogramado or EstadoEnvio.EnCamino => "badge-erp-warning",
            EstadoEnvio.Preparando or EstadoEnvio.Despachado => "badge-erp-info",
            _ => "badge-erp-neutral"
        };

        public bool EsTerminal => Estado is EstadoEnvio.Entregado or EstadoEnvio.Cancelado;

        /// <summary>
        /// Espejo, sólo para poblar el &lt;select&gt; del modal "Actualizar estado de
        /// envío", de la máquina de estados real en VentaEnvioService. La autoridad que
        /// de verdad valida y escribe sigue siendo el service (fail-closed); esto es
        /// nada más que una ayuda de UI para no ofrecer transiciones imposibles.
        /// </summary>
        public IEnumerable<EstadoEnvio> EstadosSiguientesPosibles => Estado switch
        {
            EstadoEnvio.Pendiente => new[] { EstadoEnvio.Preparando, EstadoEnvio.Entregado, EstadoEnvio.Reprogramado, EstadoEnvio.Cancelado },
            EstadoEnvio.Preparando => new[] { EstadoEnvio.Despachado, EstadoEnvio.Entregado, EstadoEnvio.Reprogramado, EstadoEnvio.Cancelado },
            EstadoEnvio.Despachado => new[] { EstadoEnvio.EnCamino, EstadoEnvio.Entregado, EstadoEnvio.Fallido, EstadoEnvio.Reprogramado },
            EstadoEnvio.EnCamino => new[] { EstadoEnvio.Entregado, EstadoEnvio.Fallido, EstadoEnvio.Reprogramado },
            EstadoEnvio.Fallido => new[] { EstadoEnvio.Pendiente, EstadoEnvio.Preparando, EstadoEnvio.Reprogramado, EstadoEnvio.Cancelado },
            EstadoEnvio.Reprogramado => new[] { EstadoEnvio.Preparando, EstadoEnvio.Despachado, EstadoEnvio.Entregado, EstadoEnvio.Reprogramado, EstadoEnvio.Cancelado },
            _ => Array.Empty<EstadoEnvio>()
        };

        public static string EstadoDisplayFor(EstadoEnvio estado) => estado switch
        {
            EstadoEnvio.Pendiente => "Pendiente",
            EstadoEnvio.Preparando => "Preparando",
            EstadoEnvio.Despachado => "Despachado",
            EstadoEnvio.EnCamino => "En camino",
            EstadoEnvio.Entregado => "Entregado",
            EstadoEnvio.Fallido => "Entrega fallida",
            EstadoEnvio.Cancelado => "Cancelado",
            EstadoEnvio.Reprogramado => "Reprogramado",
            _ => estado.ToString()
        };

        #endregion
    }
}
