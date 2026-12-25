-- SOLO LECTURA (QA-006, precaución de #431 «Antes de desplegar»). No modifica nada.
-- Desde #431, completar una devolución de tipo cambio registra la salida del producto entregado. Si antes de actualizar alguien ya
-- cargó esa salida a mano en Inventario, completar la devolución la registraría otra vez.
-- Uso, antes de actualizar una base con operaciones:
--   sqlcmd -S <servidor> -d <base> -E -C -I -W -K ReadOnly -s "|" -i scripts/sql/devoluciones-cambio-aprobadas-consulta.sql
-- Cero filas en la lista 1 = nada que revisar. Con filas: revisar cada devolución con quien la cargó ANTES de completarla.
SET NOCOUNT ON; SET TRANSACTION ISOLATION LEVEL READ COMMITTED;

PRINT '1. Devoluciones Aprobadas de tipo cambio (todavía sin completar)';
SELECT d.Id AS Devolucion, d.NumeroDevolucion, d.VentaId,
       CASE d.TipoResolucion WHEN 2 THEN 'Cambio por el mismo producto' WHEN 3 THEN 'Cambio por otro producto' END AS Tipo,
       d.FechaAprobacion, d.AprobadoPor
FROM Devoluciones d
WHERE d.IsDeleted = 0 AND d.Estado = 2 AND d.TipoResolucion IN (2, 3)
ORDER BY d.FechaAprobacion, d.Id;

PRINT '2. Salidas manuales de esos productos registradas desde la aprobación (posible salida ya cargada a mano)';
PRINT '   En un cambio por OTRO producto el producto entregado no figura en el detalle: revisar también su Kardex a mano.';
SELECT d.NumeroDevolucion, dd.ProductoId, m.Id AS Movimiento, m.CreatedAt AS FechaMovimiento, m.Cantidad, m.Referencia, m.Motivo, m.CreatedBy
FROM Devoluciones d
JOIN DevolucionDetalles dd ON dd.DevolucionId = d.Id AND dd.IsDeleted = 0
JOIN MovimientosStock m ON m.ProductoId = dd.ProductoId AND m.IsDeleted = 0 AND m.Tipo = 1 AND m.OrdenCompraId IS NULL
     AND m.CreatedAt >= ISNULL(d.FechaAprobacion, d.FechaDevolucion)
     AND (m.Referencia IS NULL OR m.Referencia <> d.NumeroDevolucion)
WHERE d.IsDeleted = 0 AND d.Estado = 2 AND d.TipoResolucion IN (2, 3)
ORDER BY d.NumeroDevolucion, m.CreatedAt;
