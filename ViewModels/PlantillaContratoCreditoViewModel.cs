using TheBuryProject.Services;
using System.ComponentModel.DataAnnotations;
using TheBuryProject.Validation;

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

        [Display(Name = "Nombre del vendedor")]
        [Required(ErrorMessage = "El nombre del vendedor es requerido")]
        [StringLength(200)]
        public string NombreVendedor { get; set; } = string.Empty;

        [Display(Name = "Domicilio del vendedor")]
        [Required(ErrorMessage = "El domicilio del vendedor es requerido")]
        [StringLength(300)]
        public string DomicilioVendedor { get; set; } = string.Empty;

        [Display(Name = "Documento del vendedor")]
        [StringLength(20)]
        [DocumentoArgentino(nameof(TipoDocumentoVendedor))]
        public string? DniVendedor { get; set; }

        /// <summary>Tipo del documento del vendedor (TiposDocumentoIdentidad); vacío = DNI.</summary>
        [Display(Name = "Tipo de documento del vendedor")]
        [StringLength(20)]
        public string? TipoDocumentoVendedor { get; set; }

        [Display(Name = "CUIT del vendedor")]
        [StringLength(20)]
        public string? CuitVendedor { get; set; }

        [Display(Name = "Ciudad de firma")]
        [Required(ErrorMessage = "La ciudad de firma es requerida")]
        [StringLength(120)]
        public string CiudadFirma { get; set; } = string.Empty;

        [Display(Name = "Jurisdicción")]
        [Required(ErrorMessage = "La jurisdicción es requerida")]
        [StringLength(200)]
        public string Jurisdiccion { get; set; } = string.Empty;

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
            if (!string.IsNullOrWhiteSpace(CuitVendedor) && CuitVendedor.Count(char.IsDigit) != 11)
            {
                yield return new ValidationResult(
                    "El CUIT del vendedor debe tener 11 dígitos (se admiten guiones)",
                    new[] { nameof(CuitVendedor) });
            }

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
