using TheBuryProject.Services;
using System.ComponentModel.DataAnnotations;

namespace TheBuryProject.ViewModels
{
    public class PlantillaContratoCreditoViewModel : IValidatableObject
    {
        public int Id { get; set; }

        [Display(Name = "Nombre")]
        [Required(ErrorMessage = "El nombre de la plantilla es requerido")]
        [StringLength(150)]
        public string Nombre { get; set; } = string.Empty;

        [Display(Name = "Activa")]
        public bool Activa { get; set; } = true;

        // Datos del vendedor: solo para mostrar. Su única fuente es «Datos de la empresa» (que los valida al guardarlos); al guardar la
        // plantilla se copian de ahí y lo que llegue del formulario no se usa, así que no se validan ni se leen del envío
        // (CamposDelVendedor). Admiten null para que MVC no les agregue el «requerido» implícito de los string no anulables, ni en el
        // servidor ni en el navegador. Los ids los lee la vista previa (plantillas-contrato.js).

        [Display(Name = "Nombre del vendedor")]
        public string? NombreVendedor { get; set; }

        [Display(Name = "Domicilio del vendedor")]
        public string? DomicilioVendedor { get; set; }

        [Display(Name = "Documento del vendedor")]
        public string? DniVendedor { get; set; }

        /// <summary>Tipo del documento del vendedor (TiposDocumentoIdentidad); vacío = DNI.</summary>
        [Display(Name = "Tipo de documento del vendedor")]
        public string? TipoDocumentoVendedor { get; set; }

        [Display(Name = "CUIT del vendedor")]
        public string? CuitVendedor { get; set; }

        [Display(Name = "Ciudad de firma")]
        public string? CiudadFirma { get; set; }

        [Display(Name = "Jurisdicción")]
        public string? Jurisdiccion { get; set; }

        /// <summary>Las claves del envío que corresponden al vendedor: el controlador las descarta antes de volver a mostrar el formulario.</summary>
        public static readonly IReadOnlyList<string> CamposDelVendedor =
        [
            nameof(NombreVendedor), nameof(DomicilioVendedor), nameof(DniVendedor), nameof(TipoDocumentoVendedor), nameof(CuitVendedor),
            nameof(CiudadFirma), nameof(Jurisdiccion)
        ];

        /// <summary>
        /// Histórico/sin efecto: el interés por mora de contratos y pagarés sale de los punitorios vigentes
        /// (Configuración → Créditos y mora → Crédito personal → Recargo por atraso), no de la plantilla. Se conserva la columna por compatibilidad y puede ser 0.
        /// </summary>
        [Display(Name = "Interés por mora diario (%)")]
        [Range(0, 100)]
        public decimal InteresMoraDiarioPorcentaje { get; set; }

        [Display(Name = "Texto del contrato")]
        [Required(ErrorMessage = "El texto del contrato es requerido")]
        public string TextoContrato { get; set; } = string.Empty;

        [Display(Name = "Texto del pagaré")]
        [Required(ErrorMessage = "El texto del pagaré es requerido")]
        public string TextoPagare { get; set; } = string.Empty;

        [Display(Name = "Vigente desde")]
        [Required(ErrorMessage = "La fecha de inicio de vigencia es requerida")]
        [DataType(DataType.Date)]
        public DateTime VigenteDesde { get; set; } = RelojComercial.Sistema.InicioDiaComercial;

        [Display(Name = "Vigente hasta")]
        [DataType(DataType.Date)]
        public DateTime? VigenteHasta { get; set; }

        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public string? CreatedBy { get; set; }
        public string? UpdatedBy { get; set; }

        public bool EsNueva => Id == 0;

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (VigenteHasta.HasValue && VigenteHasta.Value.Date < VigenteDesde.Date)
            {
                yield return new ValidationResult(
                    "La vigencia hasta no puede ser anterior a la vigencia desde",
                    new[] { nameof(VigenteHasta) });
            }

            if (VigenteDesde.Date < new DateTime(2000, 1, 1) || VigenteDesde.Date > new DateTime(2100, 12, 31))
            {
                yield return new ValidationResult(
                    "La vigencia desde no es una fecha válida",
                    new[] { nameof(VigenteDesde) });
            }
        }
    }
}
