using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Models;

namespace TheBuryProject.Services.Interfaces
{
    public interface IProductoUnidadService
    {
        /// <summary>
        /// Crea una unidad física individual para un producto.
        /// Genera CodigoInternoUnidad automáticamente.
        /// Registra movimiento inicial en el historial.
        /// No deja más unidades en stock que el stock agregado: participa de la versión de fila del producto, así que si otra
        /// operación cambia ese stock al mismo tiempo (una venta, un cambio, otra alta, una conciliación) no agrega nada y lanza
        /// <see cref="InvalidOperationException"/> con un mensaje para recargar e intentar de nuevo.
        /// </summary>
        Task<ProductoUnidad> CrearUnidadAsync(
            int productoId,
            string? numeroSerie = null,
            string? ubicacionActual = null,
            string? observaciones = null,
            string? usuario = null);

        /// <summary>
        /// Crea varias unidades fisicas en una unica transaccion.
        /// Reutiliza la misma regla canonica de alta individual para codigo interno,
        /// estado inicial e historial. Valida el lote entero antes de escribir: o se agregan todas o ninguna.
        /// </summary>
        Task<IReadOnlyList<ProductoUnidad>> CrearUnidadesAsync(
            int productoId,
            IReadOnlyCollection<string?> numerosSerie,
            string? ubicacionActual = null,
            string? observaciones = null,
            string? usuario = null);

        /// <summary>
        /// Retorna todas las unidades activas de un producto.
        /// </summary>
        Task<IEnumerable<ProductoUnidad>> ObtenerPorProductoAsync(int productoId);

        /// <summary>
        /// Retorna el read model de conciliacion entre stock agregado del SKU y unidades fisicas.
        /// Consulta read-only: no modifica Producto.StockActual ni genera MovimientoStock.
        /// </summary>
        Task<ProductoUnidadConciliacionReadModel> ObtenerConciliacionPorProductoAsync(int productoId);

        /// <summary>
        /// Conciliación: lleva el stock agregado a la cantidad de unidades físicas en stock con un ajuste de Kardex
        /// (referencia <c>ConciliacionUnidad:{productoId}</c>). <paramref name="haciaArriba"/> = true solo aplica cuando hay más
        /// unidades que stock agregado; false, cuando hay menos. Lee el producto y cuenta sus unidades dentro de la misma
        /// transacción que el ajuste, con la versión de fila del producto: si otra operación cambia el stock o las unidades
        /// mientras tanto, no ajusta nada. Las unidades no cambian. Devuelve el stock agregado nuevo.
        /// </summary>
        Task<decimal> ConciliarStockConUnidadesAsync(
            int productoId,
            bool haciaArriba,
            string motivo,
            string? usuario = null);

        /// <summary>
        /// Retorna unidades activas de un producto aplicando filtros operativos de consulta.
        /// </summary>
        Task<IEnumerable<ProductoUnidad>> ObtenerPorProductoFiltradoAsync(
            int productoId,
            ProductoUnidadFiltros filtros);

        /// <summary>
        /// Retorna una unidad activa por id con sus datos de consulta.
        /// </summary>
        Task<ProductoUnidad?> ObtenerPorIdAsync(int productoUnidadId);

        /// <summary>
        /// Retorna unidades en estado EnStock y no eliminadas de un producto.
        /// </summary>
        Task<IEnumerable<ProductoUnidad>> ObtenerDisponiblesPorProductoAsync(int productoId);

        /// <summary>
        /// Retorna el historial de movimientos de una unidad, ordenado por FechaCambio ascendente.
        /// </summary>
        Task<IEnumerable<ProductoUnidadMovimiento>> ObtenerHistorialAsync(int productoUnidadId);

        /// <summary>
        /// Marca una unidad como Vendida. Estado previo debe ser EnStock.
        /// Registra VentaDetalleId, ClienteId y FechaVenta. Crea movimiento de historial.
        /// </summary>
        Task<ProductoUnidad> MarcarVendidaAsync(
            int productoUnidadId,
            int ventaDetalleId,
            int? clienteId = null,
            string? usuario = null);

        /// <summary>
        /// Marca una unidad como Faltante. Estado previo debe ser EnStock.
        /// Motivo obligatorio. Crea movimiento de historial.
        /// </summary>
        Task<ProductoUnidad> MarcarFaltanteAsync(
            int productoUnidadId,
            string motivo,
            string? usuario = null);

        /// <summary>
        /// Marca una unidad como Baja. Estado previo debe ser EnStock, Devuelta o Faltante.
        /// Motivo obligatorio. Crea movimiento de historial.
        /// </summary>
        Task<ProductoUnidad> MarcarBajaAsync(
            int productoUnidadId,
            string motivo,
            string? usuario = null);

        /// <summary>
        /// Reintegra una unidad a EnStock. Estado previo debe ser Faltante o Devuelta.
        /// Limpia VentaDetalleId, ClienteId y FechaVenta. Motivo obligatorio. Crea movimiento de historial.
        /// Como el alta, participa de la versión de fila del producto (no cambia su stock agregado).
        /// </summary>
        Task<ProductoUnidad> ReintegrarAStockAsync(
            int productoUnidadId,
            string motivo,
            string? usuario = null);

        /// <summary>
        /// Revierte una unidad de Vendida a EnStock (cancelación de venta).
        /// Limpia VentaDetalleId, ClienteId y FechaVenta. Motivo obligatorio. Crea movimiento de historial.
        /// origenReferencia permite registrar el ventaId de origen, ej: "CancelacionVenta:42".
        /// Como el alta, participa de la versión de fila del producto (no cambia su stock agregado).
        /// </summary>
        Task<ProductoUnidad> RevertirVentaAsync(
            int productoUnidadId,
            string motivo,
            string? usuario = null,
            string? origenReferencia = null);

        /// <summary>
        /// Marca una unidad como Devuelta. Estado previo debe ser Vendida.
        /// Motivo obligatorio. Crea movimiento de historial.
        /// </summary>
        Task<ProductoUnidad> MarcarDevueltaAsync(
            int productoUnidadId,
            string motivo,
            string? usuario = null);

        /// <summary>
        /// Finaliza la reparación de una unidad física.
        /// Estado origen obligatorio: EnReparacion.
        /// Estados destino permitidos: EnStock, Baja, Devuelta.
        /// Motivo obligatorio. Registra ProductoUnidadMovimiento. No modifica stock agregado.
        /// Con destino EnStock, como el alta, participa de la versión de fila del producto.
        /// </summary>
        Task<ProductoUnidad> FinalizarReparacionAsync(
            int productoUnidadId,
            EstadoUnidad estadoDestino,
            string motivo,
            string? usuario = null);

        /// <summary>
        /// Reporte global de unidades físicas con filtros operativos cross-producto.
        /// Consulta read-only: no modifica ningún estado ni genera movimientos.
        /// </summary>
        Task<ProductoUnidadesGlobalResultado> BuscarUnidadesGlobalAsync(ProductoUnidadesGlobalFiltros filtros);
    }
}
