using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using TheBuryProject.Helpers;
using TheBuryProject.Validation;

namespace TheBuryProject.ViewModels
{
    /// <summary>
    /// ViewModel para la gestión de productos en las vistas
    /// </summary>
    public class ProductoViewModel
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "El código es obligatorio")]
        [Display(Name = "Código")]
        [StringLength(50, ErrorMessage = "El código no puede superar 50 caracteres")]
        [RegularExpression(@"^[A-Za-z0-9]+(?:[ _.-][A-Za-z0-9]+)*$", ErrorMessage = "El código solo puede contener letras sin tilde, números, espacios simples, punto, guion y guion bajo (ej. CAT-01 o 001002).")]
        public string Codigo { get; set; } = string.Empty;

        [Required(ErrorMessage = "El nombre es obligatorio")]
        [Display(Name = "Nombre")]
        [StringLength(200, ErrorMessage = "El nombre no puede superar 200 caracteres")]
        public string Nombre { get; set; } = string.Empty;

        [Display(Name = "Descripción")]
        [StringLength(1000, ErrorMessage = "La descripción no puede superar 1000 caracteres")]
        public string? Descripcion { get; set; }

        [Required(ErrorMessage = "La categoría es obligatoria")]
        [Display(Name = "Categoría")]
        public int CategoriaId { get; set; }

        [Display(Name = "Categoría")]
        public string? CategoriaNombre { get; set; }

        [Display(Name = "Subcategoría")]
        public int? SubcategoriaId { get; set; }

        [Display(Name = "Subcategoría")]
        public string? SubcategoriaNombre { get; set; }

        [Required(ErrorMessage = "La marca es obligatoria")]
        [Display(Name = "Marca")]
        public int MarcaId { get; set; }

        [Display(Name = "Marca")]
        public string? MarcaNombre { get; set; }

        [Display(Name = "Submarca")]
        public int? SubmarcaId { get; set; }

        [Display(Name = "Submarca")]
        public string? SubmarcaNombre { get; set; }

        [Required(ErrorMessage = "El precio de costo es obligatorio")]
        [Display(Name = "precio de costo")]
        [ModelBinder(typeof(DecimalModelBinder))]
        [MontoArgentino]
        [DisplayFormat(DataFormatString = "{0:C2}", ApplyFormatInEditMode = false)]
        public decimal PrecioCompra { get; set; }

        /// <summary>
        /// Compra con IVA tal como la carga el formulario del catálogo (sin envío, percepciones ni otros costos).
        /// Solo viaja en el request: el servidor recalcula con ella <see cref="PrecioCompra"/> (costo real) en vez de
        /// confiar en el oculto que suma el JavaScript. Null si el cliente no la envía (contrato anterior).
        /// </summary>
        [Display(Name = "compra con IVA")]
        [ModelBinder(typeof(DecimalModelBinder))]
        [MontoArgentino]
        public decimal? PrecioCompraTotalConIva { get; set; }

        [Display(Name = "Envío")]
        [MontoArgentino]
        public decimal CostoEnvio { get; set; }

        [Display(Name = "Percepciones")]
        [MontoArgentino]
        public decimal PercepcionesCompra { get; set; }

        [Display(Name = "Otros gastos")]
        [MontoArgentino]
        public decimal OtrosCostosCompra { get; set; }

        [Required(ErrorMessage = "El precio de venta es obligatorio")]
        [Display(Name = "Precio de Venta")]
        [ModelBinder(typeof(DecimalModelBinder))]
        [MontoArgentino(Minimo = 0.01)]
        [DisplayFormat(DataFormatString = "{0:C2}", ApplyFormatInEditMode = false)]
        public decimal PrecioVenta { get; set; }

        [Required(ErrorMessage = "El porcentaje de IVA es obligatorio")]
        [Display(Name = "IVA (%)")]
        [ModelBinder(typeof(DecimalModelBinder))]
        [AlicuotaIvaArgentina]
        public decimal PorcentajeIVA { get; set; } = 21m;

        [Display(Name = "IVA incluido en la compra (%)")]
        [ModelBinder(typeof(DecimalModelBinder))]
        [AlicuotaIvaArgentina]
        public decimal? PorcentajeIVACompra { get; set; }

        [Display(Name = "Alícuota IVA")]
        public int? AlicuotaIVAId { get; set; }

        public string? AlicuotaIVANombre { get; set; }

        [Display(Name = "Comisión vendedor (%)")]
        [ModelBinder(typeof(DecimalModelBinder))]
        [Range(0, 100, ErrorMessage = "La comisión vendedor debe estar entre 0 y 100")]
        public decimal ComisionPorcentaje { get; set; } = 0m;

        [Display(Name = "Máx. cuotas sin interés")]
        [Range(1, 60, ErrorMessage = "El máximo de cuotas debe estar entre 1 y 60")]
        public int? MaxCuotasSinInteresPermitidas { get; set; }

        /// <summary>
        /// Configuración de Crédito Personal específica del producto (sección "Crédito personal").
        /// Se administra desde Producto/Edit y sobrescribe la configuración global.
        /// </summary>
        public ProductoCreditoPersonalConfigViewModel CreditoPersonal { get; set; } = new();

        [Display(Name = "Stock Mínimo")]
        [Range(0, 999999.99, ErrorMessage = "El stock mínimo debe estar entre 0 y 999999.99")]
        public decimal StockMinimo { get; set; } = 0;

        [Display(Name = "Stock Actual")]
        [Range(0, 999999.99, ErrorMessage = "El stock actual debe estar entre 0 y 999999.99")]
        public decimal StockActual { get; set; } = 0;

        [Display(Name = "Activo")]
        public bool Activo { get; set; } = true;

        /// <summary>
        /// Solo en el alta: la venta del producto exige elegir una unidad con número de serie. El modal del
        /// catálogo lo propone según «Control de serie por defecto» de la categoría o subcategoría elegida, y
        /// el usuario puede cambiarlo antes de guardar. Si no se envía queda en false, como antes. La edición
        /// no lo cambia (ProductoService.UpdateAsync lo ignora): después del alta se activa o desactiva desde
        /// las unidades del producto.
        /// </summary>
        [Display(Name = "Requiere número de serie")]
        public bool RequiereNumeroSerie { get; set; }

        public List<ProductoCaracteristicaViewModel> Caracteristicas { get; set; } = new();


        /// <summary>
        /// RowVersion para control de concurrencia optimista.
        /// Debe enviarse en POST/PUT para detectar conflictos.
        /// </summary>
        public byte[]? RowVersion { get; set; }

        // Propiedades calculadas
        [Display(Name = "Margen de Ganancia")]
        public decimal? MargenGanancia
        {
            get
            {
                if (PrecioCompra > 0)
                {
                    return ((PrecioVenta - PrecioCompra) / PrecioCompra) * 100;
                }
                return null;
            }
        }

        [Display(Name = "Estado Stock")]
        public string EstadoStock
        {
            get
            {
                if (StockActual <= 0)
                    return "Sin Stock";
                else if (StockActual <= StockMinimo)
                    return "Stock Bajo";
                else
                    return "Stock OK";
            }
        }

        // Propiedades de auditoría (para mostrar en detalles)
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public string? CreatedBy { get; set; }
        public string? UpdatedBy { get; set; }
    }

    /// <summary>
    /// Resultado de búsqueda de producto para el panel de venta.
    /// Incluye precio vigente de lista y campo de coincidencia exacta de código.
    /// </summary>
    public class ProductoVentaDto
    {
        public int Id { get; set; }
        public string Codigo { get; set; } = string.Empty;
        public string Nombre { get; set; } = string.Empty;
        public string? Marca { get; set; }
        public string? Submarca { get; set; }
        public string? Categoria { get; set; }
        public string? Subcategoria { get; set; }
        public string? Descripcion { get; set; }
        public decimal StockActual { get; set; }
        /// <summary>
        /// Umbral de reposición del producto. El buscador de la venta lo usa para
        /// marcar "stock bajo" con el mismo criterio que Dashboard y AlertaStock.
        /// </summary>
        public decimal StockMinimo { get; set; }
        public int UnidadesEnStock { get; set; }
        public decimal StockSinIdentificar { get; set; }
        public decimal PrecioVenta { get; set; }
        public bool RequiereNumeroSerie { get; set; }
        public List<ProductoCaracteristicaDto> Caracteristicas { get; set; } = new();
        public string CaracteristicasResumen { get; set; } = string.Empty;
        public bool CodigoExacto { get; set; }
    }

    public class ProductoCaracteristicaDto
    {
        public string Nombre { get; set; } = string.Empty;
        public string Valor { get; set; } = string.Empty;
    }
}
