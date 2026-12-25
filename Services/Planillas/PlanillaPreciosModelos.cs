using TheBuryProject.Models.Entities;
using TheBuryProject.Services.CalidadDatos;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Services.Planillas
{
    /// <summary>
    /// PLA-001: lo que cambia una fila de la planilla de precios, con los valores que vio la vista previa. Al aplicarla,
    /// <c>PrecioService</c> controla que el producto siga así (costo real, gastos y precio) y, si no, no cambia nada.
    /// </summary>
    /// <param name="CostoAnterior">Costo real (<see cref="Producto.PrecioCompra"/>: compra con IVA más los gastos).</param>
    /// <param name="GastosAnteriores">Envío, percepciones y otros costos de compra.</param>
    /// <param name="PrecioAnterior">Precio de venta base.</param>
    /// <param name="CompraConIvaNueva">Costo con IVA nuevo, sin los gastos (se le suman al guardar). Null: el costo no cambia.</param>
    /// <param name="PrecioNuevo">Precio de venta base nuevo. Null: el precio no cambia.</param>
    public sealed record CambioPrecioPlanilla(
        int ProductoId,
        string Codigo,
        decimal CostoAnterior,
        decimal GastosAnteriores,
        decimal PrecioAnterior,
        decimal? CompraConIvaNueva,
        decimal? PrecioNuevo);

    /// <summary>PLA-002: qué hace una fila con el producto en la lista.</summary>
    public enum MovimientoListaPlanilla
    {
        /// <summary>Tiene precio en la lista y se le pone otro.</summary>
        Cambiar = 1,
        /// <summary>No tiene precio en la lista: se le carga uno (hasta entonces la venta cobra el precio base).</summary>
        Agregar = 2,
        /// <summary>Se quita de la lista (se cierra su precio): la venta cobra el precio base.</summary>
        Quitar = 3,
    }

    /// <summary>
    /// PLA-002: lo que cambia una fila de la planilla de una lista, con el precio que vio la vista previa. Al armar el lote,
    /// <c>PrecioService</c> controla que la lista siga así y, si no, no arma nada.
    /// </summary>
    /// <param name="PrecioAnterior">Precio vigente en la lista; null si el producto no tiene precio en ella.</param>
    /// <param name="CostoAnterior">Costo guardado con ese precio; null si no tiene precio en la lista.</param>
    /// <param name="PrecioNuevo">Precio nuevo en la lista; null al quitarlo.</param>
    public sealed record CambioListaPlanilla(
        int ProductoId,
        string Codigo,
        MovimientoListaPlanilla Movimiento,
        decimal? PrecioAnterior,
        decimal? CostoAnterior,
        decimal? PrecioNuevo);

    /// <summary>Lo que se guarda de cada fila de la planilla de precios (en <see cref="ImportacionLoteItem.CambiosJson"/>).</summary>
    internal sealed record DetallePrecioPlanilla(string Nombre, IReadOnlyList<CambioCampo> Cambios, CambioPrecioPlanilla? Cambio);

    /// <summary>Lo que se guarda de cada fila de la planilla de una lista (en <see cref="ImportacionLoteItem.CambiosJson"/>).</summary>
    internal sealed record DetalleListaPlanilla(
        string Nombre, IReadOnlyList<CambioCampo> Cambios, int? ListaId, CambioListaPlanilla? Cambio);

    /// <summary>Página «Cambiar precios con una planilla» (PLA-001).</summary>
    public sealed class PlanillaPreciosViewModel
    {
        /// <summary>El filtro del listado de productos como parámetros de dirección: lo lleva la descarga.</summary>
        public required IReadOnlyDictionary<string, string?> Ruta { get; init; }
        public required IReadOnlyList<string> Filtrado { get; init; }
        public required int Registros { get; init; }

        /// <summary>D5: con la dolarización activa los precios se cambian en dólares; esta planilla (en pesos) no se ofrece.</summary>
        public required bool Dolarizado { get; init; }

        public required IReadOnlyList<ImportacionLote> Anteriores { get; init; }
        public required string VolverUrl { get; init; }
    }

    /// <summary>Vista previa (o resultado) de una planilla de precios de productos.</summary>
    public sealed class LotePreciosViewModel
    {
        public required ImportacionLote Lote { get; init; }
        public required IReadOnlyList<FilaCorreccionVista> Filas { get; init; }

        /// <summary>El evento de precios con que se aplicó (null si todavía no se aplicó).</summary>
        public int? EventoId { get; init; }

        /// <summary>Cuándo se deshizo (null si sigue aplicada).</summary>
        public DateTime? DeshechaEn { get; init; }
        public string? DeshechaPor { get; init; }
        public required bool Dolarizado { get; init; }
    }

    /// <summary>Página «Cambiar los precios de una lista con una planilla» (PLA-002).</summary>
    public sealed class PlanillaListaViewModel
    {
        public required ListaPrecio Lista { get; init; }
        public required bool IncluirSinPrecio { get; init; }

        /// <summary>Productos con precio en la lista y, con <see cref="IncluirSinPrecio"/>, los activos que no lo tienen.</summary>
        public required int Registros { get; init; }
        public required bool Dolarizado { get; init; }
    }

    /// <summary>Vista previa de una planilla de una lista (antes de armar el lote de precios).</summary>
    public sealed class LoteListaViewModel
    {
        public required ImportacionLote Lote { get; init; }
        public required IReadOnlyList<FilaCorreccionVista> Filas { get; init; }
        public required ListaPrecio? Lista { get; init; }

        /// <summary>El lote de precios que se armó con la planilla (null si todavía no se armó).</summary>
        public int? BatchId { get; init; }
        public required int Agregados { get; init; }
        public required int Quitados { get; init; }
        public required bool Dolarizado { get; init; }
    }
}
