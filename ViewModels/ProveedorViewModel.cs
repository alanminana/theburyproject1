using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using TheBuryProject.Services.Models;
using TheBuryProject.Validation;

namespace TheBuryProject.ViewModels
{
    /// <summary>
    /// ViewModel para crear y editar proveedores
    /// </summary>
    public class ProveedorViewModel
    {
        public int Id { get; set; }

        /// <summary>
        /// RowVersion para control de concurrencia optimista.
        /// Debe enviarse en POST para detectar conflictos.
        /// </summary>
        public byte[]? RowVersion { get; set; }

        [Required(ErrorMessage = "El CUIT es obligatorio")]
        [StringLength(11, MinimumLength = 11, ErrorMessage = "El CUIT debe tener 11 dígitos")]
        [RegularExpression(@"^\d{11}$", ErrorMessage = "El CUIT debe tener 11 dígitos numéricos")]
        [Display(Name = "CUIT")]
        public string Cuit { get; set; } = string.Empty;

        [Required(ErrorMessage = "La razón social es obligatoria")]
        [StringLength(200, ErrorMessage = "La razón social no puede tener más de 200 caracteres")]
        [Display(Name = "Razón Social")]
        public string RazonSocial { get; set; } = string.Empty;

        [StringLength(200, ErrorMessage = "El nombre de fantasía no puede tener más de 200 caracteres")]
        [Display(Name = "Nombre de Fantasía")]
        public string? NombreFantasia { get; set; }

        [EmailAddress(ErrorMessage = "El email no es válido")]
        [StringLength(100, ErrorMessage = "El email no puede tener más de 100 caracteres")]
        [Display(Name = "Email")]
        public string? Email { get; set; }

        [StringLength(50, ErrorMessage = "El teléfono no puede tener más de 50 caracteres")]
        [TelefonoArgentino]
        [Display(Name = "Teléfono")]
        public string? Telefono { get; set; }

        [StringLength(300, ErrorMessage = "La dirección no puede tener más de 300 caracteres")]
        [Display(Name = "Dirección")]
        public string? Direccion { get; set; }

        [StringLength(100, ErrorMessage = "La ciudad no puede tener más de 100 caracteres")]
        [Display(Name = "Ciudad")]
        [NombreLugar]
        public string? Ciudad { get; set; }

        [StringLength(100, ErrorMessage = "La provincia no puede tener más de 100 caracteres")]
        [Display(Name = "Provincia")]
        [NombreLugar(PermitirDigitos = false)]
        public string? Provincia { get; set; }

        [StringLength(10, ErrorMessage = "El código postal no puede tener más de 10 caracteres")]
        [CodigoPostalArgentino]
        [Display(Name = "Código Postal")]
        public string? CodigoPostal { get; set; }

        [StringLength(200, ErrorMessage = "El contacto no puede tener más de 200 caracteres")]
        [Display(Name = "Contacto")]
        [SoloLetras(MinLength = 2, MaxWords = 5)]
        public string? Contacto { get; set; }

        [StringLength(2000, ErrorMessage = "Las aclaraciones no pueden tener más de 2000 caracteres")]
        [Display(Name = "Aclaraciones")]
        public string? Aclaraciones { get; set; }

        [Display(Name = "Activo")]
        public bool Activo { get; set; } = true;

        // Propiedades calculadas para el listado
        public int TotalOrdenesCompra { get; set; }
        public int ChequesVigentes { get; set; }
        public decimal TotalDeuda { get; set; }

        /// <summary>
        /// «Le debés» (D11 A, S-02): el saldo neto de la cuenta corriente con su desglose; negativo, «Tenés a favor». Solo se carga en la
        /// ficha y con cuentasporpagar.view; null sin el permiso (la ficha muestra «Total en órdenes» en su lugar).
        /// </summary>
        [BindNever]
        public DeudaConProveedor? Deuda { get; set; }

        /// <summary>
        /// S-01 (PRV-13, PRV-15): las cifras del encabezado común y «Pendiente con este proveedor», leídas una vez en la ficha; cada
        /// parte solo con el permiso de su módulo (sin él, ni se consulta). Null fuera de la ficha.
        /// </summary>
        [BindNever]
        public ProveedorCifrasViewModel? Cifras { get; set; }

        /// <summary>
        /// S-13: la fila del listado ofrece «Eliminar proveedor» solo si la baja lo aceptaría (sin órdenes de compra, cheques vigentes
        /// ni saldos; <c>IProveedorService.MotivosParaNoEliminarAsync</c>). Lo calcula el listado y solo con proveedores.delete.
        /// </summary>
        [BindNever]
        public bool SePuedeEliminar { get; set; }

        // Propiedades para las asociaciones con el catálogo
        [Display(Name = "Categorías")]
        public List<int> CategoriasSeleccionadas { get; set; } = new List<int>();

        [Display(Name = "Marcas")]
        public List<int> MarcasSeleccionadas { get; set; } = new List<int>();

        [Display(Name = "Productos")]
        public List<int> ProductosSeleccionados { get; set; } = new List<int>();

        // Propiedades para los dropdowns (UI)
        public List<Microsoft.AspNetCore.Mvc.Rendering.SelectListItem> CategoriasDisponibles { get; set; } = new List<Microsoft.AspNetCore.Mvc.Rendering.SelectListItem>();
        public List<Microsoft.AspNetCore.Mvc.Rendering.SelectListItem> MarcasDisponibles { get; set; } = new List<Microsoft.AspNetCore.Mvc.Rendering.SelectListItem>();
        public List<Microsoft.AspNetCore.Mvc.Rendering.SelectListItem> ProductosDisponibles { get; set; } = new List<Microsoft.AspNetCore.Mvc.Rendering.SelectListItem>();

        // Propiedades para mostrar en la vista de detalles
        public List<string> CategoriasAsociadas { get; set; } = new List<string>();
        public List<string> MarcasAsociadas { get; set; } = new List<string>();
        public List<string> ProductosAsociados { get; set; } = new List<string>();

        // JSON enriquecido (id, código, nombre, marca, categoría) para el picker de productos del drawer de edición
        public string ProductosPickerJson { get; set; } = "[]";
    }

    /// <summary>
    /// Datos que necesitan los paneles de alta y edición de proveedor (Index y Details los comparten).
    /// </summary>
    public class ProveedorModalesViewModel
    {
        public bool PuedeCrear { get; set; }
        public bool PuedeEditar { get; set; }
        public List<Microsoft.AspNetCore.Mvc.Rendering.SelectListItem> Categorias { get; set; } = new();
        public List<Microsoft.AspNetCore.Mvc.Rendering.SelectListItem> Marcas { get; set; } = new();
        public string ProductosPickerJson { get; set; } = "[]";
    }

    /// <summary>
    /// Campos del formulario de proveedor; <see cref="Prefix"/> distingue los ids del panel de alta y el de edición.
    /// </summary>
    public class ProveedorFormFieldsViewModel
    {
        public string Prefix { get; set; } = string.Empty;
        public bool ActivoPorDefecto { get; set; }

        /// <summary>
        /// La casilla «Proveedor activo». El alta no la muestra (P-14): un proveedor nuevo arranca activo y se desactiva desde su
        /// ficha; el formulario igual envía Activo=true, así CreateAjax no lo recibe como desmarcado.
        /// </summary>
        public bool MostrarActivo { get; set; } = true;
        public List<Microsoft.AspNetCore.Mvc.Rendering.SelectListItem> Categorias { get; set; } = new();
        public List<Microsoft.AspNetCore.Mvc.Rendering.SelectListItem> Marcas { get; set; } = new();
    }

    /// <summary>
    /// DTO para la API de productos de un proveedor (endpoint GetProductos).
    /// </summary>
    public class ProductoProveedorDto
    {
        public int Id { get; set; }
        public string? Codigo { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public string? Marca { get; set; }
        public string? Categoria { get; set; }
        /// <summary>Costo de compra. Solo con productos.update, como en el Catálogo (D7): sin el permiso no viaja en el JSON.</summary>
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public decimal? Precio { get; set; }
        public decimal Stock { get; set; }
        public bool Activo { get; set; }
    }
}
