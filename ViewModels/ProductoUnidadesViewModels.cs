using TheBuryProject.Models.Enums;
using System.ComponentModel.DataAnnotations;

namespace TheBuryProject.ViewModels
{
    public class ProductoUnidadesViewModel
    {
        public int ProductoId { get; set; }
        public string Codigo { get; set; } = string.Empty;
        public string Nombre { get; set; } = string.Empty;
        public bool RequiereNumeroSerie { get; set; }
        public decimal StockActual { get; set; }
        public ProductoUnidadConciliacionViewModel Conciliacion { get; set; } = new();
        public ProductoUnidadesFiltroViewModel Filtros { get; set; } = new();
        public ProductoUnidadCrearViewModel CrearUnidad { get; set; } = new();
        public ProductoUnidadCargaMasivaViewModel CargaMasiva { get; set; } = new();
        public List<ProductoUnidadEstadoResumenViewModel> ResumenEstados { get; set; } = new();
        public List<ProductoUnidadItemViewModel> Unidades { get; set; } = new();
    }

    public class ProductoUnidadConciliacionViewModel
    {
        public int ProductoId { get; set; }
        public string ProductoNombre { get; set; } = string.Empty;
        public string ProductoCodigo { get; set; } = string.Empty;
        public bool RequiereNumeroSerie { get; set; }
        public decimal StockActual { get; set; }
        public int UnidadesEnStock { get; set; }
        public int UnidadesVendidas { get; set; }
        public int UnidadesFaltantes { get; set; }
        public int UnidadesBaja { get; set; }
        public int UnidadesDevueltas { get; set; }
        public int UnidadesReservadas { get; set; }
        public int UnidadesEnReparacion { get; set; }
        public int TotalUnidadesActivas { get; set; }
        public int TotalUnidadesRegistradas => TotalUnidadesActivas;
        public decimal DiferenciaStockVsUnidadesEnStock { get; set; }
        public bool HayDiferencia => DiferenciaStockVsUnidadesEnStock != 0m;
        public DateTime? UltimoMovimientoStockFecha { get; set; }
        public DateTime? UltimoMovimientoUnidadFecha { get; set; }
    }

    public class ProductoUnidadCrearViewModel
    {
        public int ProductoId { get; set; }

        [StringLength(100, ErrorMessage = "El numero de serie no puede superar los 100 caracteres.")]
        public string? NumeroSerie { get; set; }

        [StringLength(200, ErrorMessage = "La ubicacion actual no puede superar los 200 caracteres.")]
        public string? UbicacionActual { get; set; }

        [StringLength(500, ErrorMessage = "Las observaciones no pueden superar los 500 caracteres.")]
        public string? Observaciones { get; set; }
    }

    public class ProductoUnidadCargaMasivaViewModel
    {
        public int ProductoId { get; set; }

        [Range(0, 200, ErrorMessage = "La cantidad sin serie debe estar entre 0 y 200.")]
        public int CantidadSinSerie { get; set; }

        public string? NumerosSerieTexto { get; set; }

        [StringLength(200, ErrorMessage = "La ubicacion actual no puede superar los 200 caracteres.")]
        public string? UbicacionActual { get; set; }

        [StringLength(500, ErrorMessage = "Las observaciones no pueden superar los 500 caracteres.")]
        public string? Observaciones { get; set; }

        public bool Confirmar { get; set; }
        public bool PreviewListo { get; set; }
        public int TotalUnidades => Preview.Count;
        public List<ProductoUnidadCargaMasivaPreviewItemViewModel> Preview { get; set; } = new();
    }

    public class ProductoUnidadCargaMasivaPreviewItemViewModel
    {
        public int Orden { get; set; }
        public string? NumeroSerie { get; set; }
        public bool TieneNumeroSerie => !string.IsNullOrWhiteSpace(NumeroSerie);
    }

    public class ProductoUnidadAjusteViewModel
    {
        public int ProductoUnidadId { get; set; }

        [Required(ErrorMessage = "El motivo es obligatorio.")]
        [StringLength(500, ErrorMessage = "El motivo no puede superar los 500 caracteres.")]
        public string? Motivo { get; set; }
    }

    public class ProductoUnidadFinalizarReparacionViewModel
    {
        public int ProductoUnidadId { get; set; }

        [Required(ErrorMessage = "El estado destino es obligatorio.")]
        public EstadoUnidad EstadoDestino { get; set; }

        [Required(ErrorMessage = "El motivo es obligatorio.")]
        [StringLength(500, ErrorMessage = "El motivo no puede superar los 500 caracteres.")]
        public string? Motivo { get; set; }
    }

    public class ProductoUnidadesFiltroViewModel
    {
        public EstadoUnidad? Estado { get; set; }
        public string? Texto { get; set; }
        public bool SoloDisponibles { get; set; }
        public bool SoloVendidas { get; set; }
        public bool SoloSinNumeroSerie { get; set; }
    }

    public class ProductoUnidadEstadoResumenViewModel
    {
        public EstadoUnidad Estado { get; set; }
        public int Cantidad { get; set; }
    }

    public class ProductoUnidadItemViewModel
    {
        public int Id { get; set; }
        public string CodigoInternoUnidad { get; set; } = string.Empty;
        public string? NumeroSerie { get; set; }
        public EstadoUnidad Estado { get; set; }
        public string? UbicacionActual { get; set; }
        public DateTime FechaIngreso { get; set; }
        public string? ClienteAsociado { get; set; }
        public int? VentaDetalleId { get; set; }
        // Venta de la unidad vendida, para mostrar su número y enlazarla (H-QA02-2).
        public int? VentaId { get; set; }
        public string? VentaNumero { get; set; }
        public DateTime? FechaVenta { get; set; }
        public string? Observaciones { get; set; }
        public bool PuedeMarcarFaltante { get; set; }
        public bool PuedeDarBaja { get; set; }
        public bool PuedeReintegrarAStock { get; set; }
        public bool PuedeFinalizarReparacion { get; set; }
    }

    public class ProductoUnidadHistorialViewModel
    {
        public int UnidadId { get; set; }
        public int ProductoId { get; set; }
        public string ProductoCodigo { get; set; } = string.Empty;
        public string ProductoNombre { get; set; } = string.Empty;
        public string CodigoInternoUnidad { get; set; } = string.Empty;
        public string? NumeroSerie { get; set; }
        public EstadoUnidad EstadoActual { get; set; }
        public List<ProductoUnidadMovimientoItemViewModel> Movimientos { get; set; } = new();
    }

    public class ProductoUnidadMovimientoItemViewModel
    {
        public DateTime FechaCambio { get; set; }
        public EstadoUnidad EstadoAnterior { get; set; }
        public EstadoUnidad EstadoNuevo { get; set; }
        public string Motivo { get; set; } = string.Empty;
        public string? OrigenReferencia { get; set; }
        public string? UsuarioResponsable { get; set; }
    }

    public class ProductoUnidadConciliarStockViewModel
    {
        public int ProductoId { get; set; }

        [Required(ErrorMessage = "El motivo es obligatorio.")]
        [StringLength(500, ErrorMessage = "El motivo no puede superar los 500 caracteres.")]
        public string? Motivo { get; set; }
    }

    // -------------------------------------------------------------------------
    // Reporte global de unidades físicas (Fase 10.1)
    // -------------------------------------------------------------------------

    public class ProductoUnidadesGlobalViewModel
    {
        public ProductoUnidadesGlobalFiltrosViewModel Filtros { get; set; } = new();
        public ProductoUnidadesGlobalResumenViewModel Resumen { get; set; } = new();
        public List<ProductoUnidadGlobalItemViewModel> Items { get; set; } = new();
    }

    public class ProductoUnidadesGlobalFiltrosViewModel
    {
        public int? ProductoId { get; set; }
        public EstadoUnidad? Estado { get; set; }
        public string? Texto { get; set; }
        public bool SoloDisponibles { get; set; }
        public bool SoloSinNumeroSerie { get; set; }
        public bool SoloVendidas { get; set; }
        public bool SoloFaltantes { get; set; }
        public bool SoloBaja { get; set; }
        public bool SoloDevueltas { get; set; }
    }

    public class ProductoUnidadesGlobalResumenViewModel
    {
        public int TotalUnidades { get; set; }
        public int TotalEnStock { get; set; }
        public int TotalVendidas { get; set; }
        public int TotalFaltantes { get; set; }
        public int TotalBaja { get; set; }
        public int TotalDevueltas { get; set; }
        public int TotalEnReparacion { get; set; }
        public int TotalAnuladas { get; set; }
        public int TotalReservadas { get; set; }
    }

    public class ProductoUnidadGlobalItemViewModel
    {
        public int Id { get; set; }
        public int ProductoId { get; set; }
        public string ProductoCodigo { get; set; } = string.Empty;
        public string ProductoNombre { get; set; } = string.Empty;
        public string CodigoInternoUnidad { get; set; } = string.Empty;
        public string? NumeroSerie { get; set; }
        public EstadoUnidad Estado { get; set; }
        public string? UbicacionActual { get; set; }
        public DateTime FechaIngreso { get; set; }
        public string? ClienteNombre { get; set; }
        public int? VentaDetalleId { get; set; }
        public DateTime? FechaVenta { get; set; }
    }
}
