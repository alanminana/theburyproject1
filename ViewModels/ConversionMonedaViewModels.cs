using System.ComponentModel.DataAnnotations;
using TheBuryProject.Models.Entities;
using TheBuryProject.Services.Moneda;

namespace TheBuryProject.ViewModels
{
    public sealed class ConfirmarConversionViewModel
    {
        [Required(ErrorMessage = "Falta la vista previa. Volvé a generarla.")]
        public string? Huella { get; set; }

        public Guid ClaveOperacion { get; set; }

        [Required(ErrorMessage = "Indicá el motivo de la operación.")]
        [StringLength(500, MinimumLength = 5, ErrorMessage = "El motivo debe tener entre 5 y 500 caracteres.")]
        public string? Motivo { get; set; }

        public bool Confirmo { get; set; }

        public bool AceptaDesactualizada { get; set; }
    }

    public sealed class VistaPreviaConversionViewModel
    {
        public required VistaPreviaConversion Vista { get; init; }

        public required ConfirmarConversionViewModel Confirmacion { get; init; }

        public int Pagina { get; init; }

        public int TotalPaginas { get; init; }

        public int FilasPorPagina { get; init; }

        public IEnumerable<FilaConversion> FilasDePagina =>
            Vista.Filas.Skip((Pagina - 1) * FilasPorPagina).Take(FilasPorPagina);
    }

    public sealed class VistaPreviaRecuperacionViewModel
    {
        public required VistaPreviaRecuperacion Vista { get; init; }

        public required ConfirmarConversionViewModel Confirmacion { get; init; }

        public int Pagina { get; init; }

        public int TotalPaginas { get; init; }

        public int FilasPorPagina { get; init; }

        public IEnumerable<FilaRecuperacion> FilasDePagina =>
            Vista.Filas.Skip((Pagina - 1) * FilasPorPagina).Take(FilasPorPagina);
    }

    public sealed record DetalleConversionViewModel(
        ConversionMonetaria Conversion,
        IReadOnlyList<ConversionMonetariaItem> Items,
        int Total,
        int Pagina,
        int TamanoPagina)
    {
        public int TotalPaginas => Math.Max(1, (int)Math.Ceiling(Total / (double)TamanoPagina));
    }

    public sealed class PreciosDolaresViewModel
    {
        public required ReferenciaMonetaria Referencia { get; init; }

        public string? Busqueda { get; init; }

        public required PaginaProductosUsd Pagina { get; init; }

        public required IReadOnlyList<ServicioVentaPrecio> Servicios { get; init; }
    }

    public sealed class ProductoDolaresViewModel
    {
        public required ReferenciaMonetaria Referencia { get; init; }

        public required Producto Producto { get; init; }

        public required IReadOnlyList<ProductoPrecioLista> Listas { get; init; }
    }

    public sealed class EditarProductoUsdViewModel
    {
        private const string Falta = "Completá todos los importes (usá 0 si no corresponde).";

        public int Id { get; set; }

        [Required(ErrorMessage = Falta)] public decimal? Venta { get; set; }

        [Required(ErrorMessage = Falta)] public decimal? Compra { get; set; }

        [Required(ErrorMessage = Falta)] public decimal? CostoEnvio { get; set; }

        [Required(ErrorMessage = Falta)] public decimal? Percepciones { get; set; }

        [Required(ErrorMessage = Falta)] public decimal? OtrosCostos { get; set; }

        public string? RowVersion { get; set; }

        public string? Token { get; set; }

        /// <summary>Si se llegó desde Inventario, a dónde ofrece volver la pantalla después de guardar (solo navegación).</summary>
        public string? VolverA { get; set; }
    }

    public sealed class EditarImporteUsdViewModel
    {
        private const string Falta = "Completá el precio y el costo en dólares.";

        public int Id { get; set; }

        public int ProductoId { get; set; }

        [Required(ErrorMessage = Falta)] public decimal? Precio { get; set; }

        [Required(ErrorMessage = Falta)] public decimal? Costo { get; set; }

        public string? RowVersion { get; set; }

        public string? Token { get; set; }

        /// <summary>Si se llegó desde Inventario, a dónde ofrece volver la pantalla después de guardar (solo navegación).</summary>
        public string? VolverA { get; set; }
    }
}
