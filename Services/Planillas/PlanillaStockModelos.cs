using TheBuryProject.Models.Entities;
using TheBuryProject.Services.CalidadDatos;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Services.Planillas
{
    /// <summary>
    /// Lo que carga una fila de la planilla de stock, con el stock que vio la vista previa. Al aplicarla, si el producto ya no
    /// tiene <paramref name="StockAnterior"/>, la fila no se carga (conflicto).
    /// </summary>
    /// <param name="StockAnterior">El stock del producto en la vista previa.</param>
    /// <param name="StockContado">Lo contado: el stock con que queda el producto.</param>
    /// <param name="RequiereNumeroSerie">El producto pide número de serie: el stock cargado queda sin números de serie.</param>
    public sealed record CambioStockPlanilla(
        int ProductoId, string Codigo, decimal StockAnterior, int StockContado, bool RequiereNumeroSerie);

    /// <summary>Lo que se guarda de cada fila de la planilla de stock (en <see cref="ImportacionLoteItem.CambiosJson"/>).</summary>
    internal sealed record DetalleStockPlanilla(string Nombre, IReadOnlyList<CambioCampo> Cambios, CambioStockPlanilla? Cambio);

    /// <summary>Página «Cargar el stock contado».</summary>
    public sealed class PlanillaStockViewModel
    {
        /// <summary>El filtro del listado de productos como parámetros de dirección (siempre solo activos): lo lleva la descarga.</summary>
        public required IReadOnlyDictionary<string, string?> Ruta { get; init; }
        public required IReadOnlyList<string> Filtrado { get; init; }
        public required int Registros { get; init; }
        public required IReadOnlyList<ImportacionLote> Anteriores { get; init; }
        public required string VolverUrl { get; init; }
        public required string VolverTexto { get; init; }
    }

    /// <summary>Vista previa (o resultado) de una planilla de stock.</summary>
    public sealed class LoteStockViewModel
    {
        public required ImportacionLote Lote { get; init; }
        public required IReadOnlyList<FilaCorreccionVista> Filas { get; init; }

        /// <summary>Las unidades que suma y que resta lo que se carga (o se cargó).</summary>
        public required decimal Suben { get; init; }
        public required decimal Bajan { get; init; }

        /// <summary>Cuántos de los productos que se cargan piden número de serie.</summary>
        public required int ConNumeroSerie { get; init; }

        /// <summary>El último intento de deshacerla (null si nunca se intentó).</summary>
        public ResumenDeshacer? Deshacer { get; init; }
    }
}
