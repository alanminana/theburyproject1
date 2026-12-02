using System.ComponentModel.DataAnnotations;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Models.Entities
{
    /// <summary>Bitácora de cada consulta a un proveedor de cotizaciones. Es la fuente de los errores visibles en pantalla.</summary>
    public class DolarActualizacionIntento
    {
        public int Id { get; set; }
        public DateTime FechaUtc { get; set; }
        public FuenteCotizacionDolar Fuente { get; set; }
        public DisparadorActualizacionDolar Disparador { get; set; }

        [Required]
        [StringLength(256)]
        public string Usuario { get; set; } = "Sistema";

        public ResultadoActualizacionDolar Resultado { get; set; }

        [Required]
        [StringLength(500)]
        public string Mensaje { get; set; } = string.Empty;

        /// <summary>Valores oficiales recibidos cuando el intento fue rechazado por variación (para poder confirmarlos).</summary>
        public decimal? CompraRecibida { get; set; }
        public decimal? VentaRecibida { get; set; }
        public DateTime? FechaDatoRecibidaUtc { get; set; }
        public decimal? VariacionPorcentaje { get; set; }

        public DateTime? ConfirmadoUtc { get; set; }

        [StringLength(256)]
        public string? ConfirmadoPor { get; set; }
    }
}
