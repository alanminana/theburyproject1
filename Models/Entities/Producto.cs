using System.ComponentModel.DataAnnotations;
using TheBuryProject.Models.Base;

namespace TheBuryProject.Models.Entities
{
    /// <summary>
    /// Entidad que representa un producto en el sistema
    /// </summary>
    public class Producto  : AuditableEntity


    {
        /// <summary>
        /// C�digo �nico del producto
        /// </summary>
        [Required(ErrorMessage = "El c�digo es obligatorio")]
        [StringLength(50, ErrorMessage = "El c�digo no puede superar 50 caracteres")]
        public string Codigo { get; set; } = string.Empty;

        /// <summary>
        /// Nombre del producto
        /// </summary>
        [Required(ErrorMessage = "El nombre es obligatorio")]
        [StringLength(200, ErrorMessage = "El nombre no puede superar 200 caracteres")]
        public string Nombre { get; set; } = string.Empty;

        /// <summary>
        /// Descripci�n detallada del producto
        /// </summary>
        [StringLength(1000, ErrorMessage = "La descripci�n no puede superar 1000 caracteres")]
        public string? Descripcion { get; set; }

        /// <summary>
        /// ID de la categor�a a la que pertenece
        /// </summary>
        [Required(ErrorMessage = "La categor�a es obligatoria")]
        public int CategoriaId { get; set; }

        /// <summary>
        /// ID de la subcategor�a (opcional, debe ser hija de CategoriaId)
        /// </summary>
        public int? SubcategoriaId { get; set; }

        /// <summary>
        /// ID de la marca del producto
        /// </summary>
        [Required(ErrorMessage = "La marca es obligatoria")]
        public int MarcaId { get; set; }

        /// <summary>
        /// ID de la submarca (opcional, debe ser hija de MarcaId)
        /// </summary>
        public int? SubmarcaId { get; set; }

        /// <summary>
        /// precio de costo del producto (costo real final: compra con IVA + gastos)
        /// </summary>
        [Required(ErrorMessage = "El precio de costo es obligatorio")]
        [Range(0, double.MaxValue, ErrorMessage = "El precio de costo debe ser mayor o igual a 0")]
        public decimal PrecioCompra { get; set; }

        /// <summary>
        /// Costo de envío de la última compra. Componente informativo del costo real:
        /// PrecioCompra ya lo incluye.
        /// </summary>
        [Range(0, double.MaxValue, ErrorMessage = "El costo de envío debe ser mayor o igual a 0")]
        public decimal CostoEnvio { get; set; }

        /// <summary>
        /// Percepciones de la última compra. Componente informativo del costo real:
        /// PrecioCompra ya lo incluye.
        /// </summary>
        [Range(0, double.MaxValue, ErrorMessage = "Las percepciones deben ser mayores o iguales a 0")]
        public decimal PercepcionesCompra { get; set; }

        /// <summary>
        /// Otros gastos de la última compra. Componente informativo del costo real:
        /// PrecioCompra ya lo incluye.
        /// </summary>
        [Range(0, double.MaxValue, ErrorMessage = "Los otros gastos deben ser mayores o iguales a 0")]
        public decimal OtrosCostosCompra { get; set; }

        /// <summary>
        /// Precio de venta del producto
        /// </summary>
        [Required(ErrorMessage = "El precio de venta es obligatorio")]
        [Range(0, double.MaxValue, ErrorMessage = "El precio de venta debe ser mayor o igual a 0")]
        public decimal PrecioVenta { get; set; }

        // Referencia en USD (dolarización). En modo pesos son null. En modo dolarizado son la fuente de verdad y las
        // columnas en pesos son su proyección a la cotización aplicada (ver Data/ProyeccionPrecios.cs).
        public decimal? PrecioCompraUsd { get; set; }
        public decimal? CostoEnvioUsd { get; set; }
        public decimal? PercepcionesCompraUsd { get; set; }
        public decimal? OtrosCostosCompraUsd { get; set; }
        public decimal? PrecioVentaUsd { get; set; }

        /// <summary>
        /// Porcentaje de IVA aplicable al producto (ej: 21, 10.5, 27)
        /// </summary>
        [Required(ErrorMessage = "El porcentaje de IVA es obligatorio")]
        [Range(0, 100, ErrorMessage = "El IVA debe estar entre 0 y 100")]
        public decimal PorcentajeIVA { get; set; } = 21m;

        /// <summary>
        /// Alícuota de IVA incluida en el precio de compra (informada por el proveedor). Solo desglosa
        /// "Compra sin IVA" / "IVA compra" en el formulario: el costo real se calcula con la compra total.
        /// Null = no informada (la UI asume 21%).
        /// </summary>
        [Range(0, 100, ErrorMessage = "El IVA de compra debe estar entre 0 y 100")]
        public decimal? PorcentajeIVACompra { get; set; }

        /// <summary>
        /// Alícuota de IVA configurable. Si está informada y activa, tiene prioridad sobre PorcentajeIVA.
        /// </summary>
        public int? AlicuotaIVAId { get; set; }

        /// <summary>
        /// Porcentaje de comisión que gana el vendedor al vender este producto.
        /// Ejemplo: 8 representa 8%.
        /// </summary>
        public decimal ComisionPorcentaje { get; set; } = 0m;

        /// <summary>
        /// Máximo de cuotas sin interés permitidas para este producto.
        /// Null = sin restricción; se usa el máximo configurado en la tarjeta.
        /// Solo aplica cuando la tarjeta tiene TipoCuota.SinInteres.
        /// </summary>
        public int? MaxCuotasSinInteresPermitidas { get; set; }

        /// <summary>
        /// Indica si el producto requiere n�mero de serie para control individual
        /// </summary>
        public bool RequiereNumeroSerie { get; set; } = false;

        /// <summary>
        /// Stock m�nimo que debe mantener el producto (alerta)
        /// </summary>
        [Range(0, double.MaxValue, ErrorMessage = "El stock m�nimo debe ser mayor o igual a 0")]
        public decimal StockMinimo { get; set; } = 0;

        /// <summary>
        /// Stock actual del producto
        /// </summary>
        [Range(0, double.MaxValue, ErrorMessage = "El stock actual debe ser mayor o igual a 0")]
        public decimal StockActual { get; set; } = 0;

        /// <summary>
        /// Unidad de medida (ej: "UN", "KG", "MT", "LT")
        /// </summary>
        [StringLength(10, ErrorMessage = "La unidad de medida no puede superar 10 caracteres")]
        public string UnidadMedida { get; set; } = "UN";

        /// <summary>
        /// Indica si el producto est� activo para la venta
        /// </summary>
        public bool Activo { get; set; } = true;

        /// <summary>
        /// Indica si el producto está marcado como destacado en el catálogo.
        /// </summary>
        public bool EsDestacado { get; set; } = false;

        // Propiedades de navegaci�n
        /// <summary>
        /// Categor�a a la que pertenece el producto
        /// </summary>
        public virtual Categoria Categoria { get; set; } = null!;

        /// <summary>
        /// Subcategor�a del producto (opcional)
        /// </summary>
        public virtual Categoria? Subcategoria { get; set; }

        /// <summary>
        /// Marca del producto
        /// </summary>
        public virtual Marca Marca { get; set; } = null!;

        /// <summary>
        /// Submarca del producto (opcional)
        /// </summary>
        public virtual Marca? Submarca { get; set; }

        /// <summary>
        /// Alícuota de IVA configurable del producto.
        /// </summary>
        public virtual AlicuotaIVA? AlicuotaIVA { get; set; }

        /// <summary>
        /// Características variables del producto (ej: color, pulgadas, capacidad)
        /// </summary>
        public virtual ICollection<ProductoCaracteristica> Caracteristicas { get; set; } = new List<ProductoCaracteristica>();

        /// <summary>
        /// Condiciones de pago declaradas especificamente para este producto.
        /// </summary>
        public virtual ICollection<ProductoCondicionPago> CondicionesPago { get; set; } =
            new List<ProductoCondicionPago>();

        /// <summary>
        /// Restricciones de credito personal declaradas especificamente para este producto.
        /// </summary>
        public virtual ICollection<ProductoCreditoRestriccion> CreditoRestricciones { get; set; } =
            new List<ProductoCreditoRestriccion>();

        /// <summary>
        /// Planes de cuotas de credito personal especificos de este producto (cantidad + tasa).
        /// Vacio = hereda la configuracion global de credito personal.
        /// </summary>
        public virtual ICollection<ProductoCreditoPersonalCuota> CreditoPersonalCuotas { get; set; } =
            new List<ProductoCreditoPersonalCuota>();

        /// <summary>
        /// Unidades físicas individuales de este producto (trazabilidad individual).
        /// Solo aplica cuando RequiereNumeroSerie = true o se gestiona trazabilidad por unidad.
        /// </summary>
        public virtual ICollection<ProductoUnidad> ProductoUnidades { get; set; } = new List<ProductoUnidad>();
    }
}
