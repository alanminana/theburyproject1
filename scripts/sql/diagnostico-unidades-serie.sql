/*
  Diagnostico de unidades con numero de serie (B5). SOLO LECTURA: no escribe en ninguna tabla de la base
  (solo en las variables de tabla @c y @d de este script). No repara nada.

  Para que sirve: detectar inconsistencias historicas entre unidades fisicas, lineas de venta, movimientos y stock, incluidas
  las que pudieron dejar defectos ya corregidos:
    - eliminar una venta sin confirmar no daba de baja sus lineas ni liberaba la unidad (corregido en la PR #408);
    - la conversion desde el Cotizador marcaba la unidad Vendida antes de confirmar y cancelar esa venta la dejaba Vendida.
  Cada hallazgo se revisa a mano. Cualquier correccion de datos es una operacion aparte que requiere autorizacion y un
  respaldo verificado; este script no la hace ni la propone automaticamente.

  Uso (sobre una copia o, de forma segura, sobre la base real: solo lee):
    sqlcmd -S <servidor> -d <base> -E -C -I -W -s "|" -i scripts/sql/diagnostico-unidades-serie.sql
  Resultado 1: una fila por control. Hallazgos = 0 es lo esperado. Tipo:
    INCONSISTENCIA = estado que ningun flujo vigente produce;
    REVISAR        = puede ser legitimo; mirar el detalle antes de concluir.
  Resultado 2: detalle (hasta 500 filas, las mas recientes primero) con la unidad, la venta y el control que la marca.

  Enums (Models/Enums):
    EstadoUnidad: EnStock=0 Reservada=1 Vendida=2 Entregada=3 Devuelta=4 EnReparacion=5 Faltante=6 Baja=7 Anulada=8
    EstadoVenta:  Cotizacion=0 Presupuesto=1 Confirmada=2 Facturada=3 Entregada=4 Cancelada=5
                  PendienteRequisitos=6 PendienteFinanciacion=7
*/
SET NOCOUNT ON;

DECLARE @c TABLE (Orden int, Control nvarchar(10), Tipo nvarchar(20), Descripcion nvarchar(300));
DECLARE @d TABLE (
    Control        nvarchar(10),
    UnidadId       int NULL,
    Codigo         nvarchar(100) NULL,
    ProductoId     int NULL,
    EstadoUnidad   int NULL,
    VentaDetalleId int NULL,
    VentaId        int NULL,
    VentaNumero    nvarchar(50) NULL,
    EstadoVenta    int NULL,
    Detalle        nvarchar(300) NULL);

INSERT @c VALUES
 (1,  N'UNI-01', N'INCONSISTENCIA', N'Unidad Vendida o Entregada ligada a una linea o venta eliminada'),
 (2,  N'UNI-02', N'INCONSISTENCIA', N'Unidad Vendida o Entregada ligada a una venta Cancelada'),
 (3,  N'UNI-03', N'INCONSISTENCIA', N'Unidad Vendida o Entregada ligada a una venta vigente que todavia no se confirmo'),
 (4,  N'UNI-04', N'INCONSISTENCIA', N'Unidad Vendida o Entregada sin linea de venta (vinculo nulo o inexistente)'),
 (5,  N'UNI-05', N'INCONSISTENCIA', N'Linea vigente de una venta eliminada que retiene una unidad (el indice unico la bloquea para siempre)'),
 (6,  N'UNI-06', N'INCONSISTENCIA', N'Linea vigente de una venta confirmada, facturada o entregada cuya unidad figura EnStock o Reservada'),
 (7,  N'UNI-07', N'INCONSISTENCIA', N'Unidad Vendida o Entregada cuya linea de venta apunta a otra unidad o a ninguna (venta vigente y confirmada)'),
 (8,  N'UNI-08', N'INCONSISTENCIA', N'Linea vigente que apunta a una unidad dada de baja logica'),
 (9,  N'UNI-09', N'INCONSISTENCIA', N'Unidad cuyo estado no coincide con el estado nuevo de su ultimo movimiento, o sin movimientos'),
 (10, N'UNI-10', N'INCONSISTENCIA', N'Unidad en estado Reservada (ningun flujo vigente usa ese estado)'),
 (11, N'UNI-11', N'INCONSISTENCIA', N'Producto (con numero de serie o flexible) con mas unidades EnStock que stock actual'),
 (12, N'UNI-12', N'REVISAR',        N'Unidad EnStock que conserva vinculo de venta, cliente o fecha de venta (puede venir de una reparacion finalizada)'),
 (13, N'UNI-13', N'REVISAR',        N'Producto con numero de serie con stock actual mayor que sus unidades EnStock (stock sin unidad identificada)');
-- N-12: UNI-11 incluye los productos flexibles (RequiereNumeroSerie = 0), donde podia quedar un residuo de DEF-001: cada unidad
-- EnStock tambien suma en el stock actual, asi que mas unidades que stock es inconsistente en los dos modos. UNI-13 sigue solo
-- para los de numero de serie: en un flexible, stock sin unidad identificada es el stock no trazado y es legitimo.

-- UNI-01: ocupada por una venta o linea eliminada.
INSERT @d
SELECT N'UNI-01', u.Id, u.CodigoInternoUnidad, u.ProductoId, u.Estado, u.VentaDetalleId, v.Id, v.Numero, v.Estado,
       CASE WHEN v.IsDeleted = 1 THEN N'venta eliminada' ELSE N'linea eliminada' END
FROM ProductoUnidades u
JOIN VentaDetalles d ON d.Id = u.VentaDetalleId
JOIN Ventas v ON v.Id = d.VentaId
WHERE u.IsDeleted = 0 AND u.Estado IN (2, 3) AND (d.IsDeleted = 1 OR v.IsDeleted = 1);

-- UNI-02: ligada a una venta Cancelada (vigente).
INSERT @d
SELECT N'UNI-02', u.Id, u.CodigoInternoUnidad, u.ProductoId, u.Estado, u.VentaDetalleId, v.Id, v.Numero, v.Estado,
       N'la cancelacion no devolvio la unidad'
FROM ProductoUnidades u
JOIN VentaDetalles d ON d.Id = u.VentaDetalleId
JOIN Ventas v ON v.Id = d.VentaId
WHERE u.IsDeleted = 0 AND u.Estado IN (2, 3) AND d.IsDeleted = 0 AND v.IsDeleted = 0 AND v.Estado = 5;

-- UNI-03: ligada a una venta vigente sin confirmar (por ejemplo, convertida desde una cotizacion).
INSERT @d
SELECT N'UNI-03', u.Id, u.CodigoInternoUnidad, u.ProductoId, u.Estado, u.VentaDetalleId, v.Id, v.Numero, v.Estado,
       N'la unidad se marco antes de confirmar la venta'
FROM ProductoUnidades u
JOIN VentaDetalles d ON d.Id = u.VentaDetalleId
JOIN Ventas v ON v.Id = d.VentaId
WHERE u.IsDeleted = 0 AND u.Estado IN (2, 3) AND d.IsDeleted = 0 AND v.IsDeleted = 0 AND v.Estado IN (0, 1, 6, 7);

-- UNI-04: Vendida o Entregada sin linea de venta.
INSERT @d
SELECT N'UNI-04', u.Id, u.CodigoInternoUnidad, u.ProductoId, u.Estado, u.VentaDetalleId, NULL, NULL, NULL,
       CASE WHEN u.VentaDetalleId IS NULL THEN N'sin vinculo' ELSE N'el vinculo apunta a una linea inexistente' END
FROM ProductoUnidades u
WHERE u.IsDeleted = 0 AND u.Estado IN (2, 3)
  AND (u.VentaDetalleId IS NULL OR NOT EXISTS (SELECT 1 FROM VentaDetalles d WHERE d.Id = u.VentaDetalleId));

-- UNI-05: linea vigente de una venta eliminada que retiene su unidad.
INSERT @d
SELECT N'UNI-05', d.ProductoUnidadId, u.CodigoInternoUnidad, d.ProductoId, u.Estado, d.Id, v.Id, v.Numero, v.Estado,
       N'la linea sigue vigente y ocupa el indice unico de la unidad'
FROM VentaDetalles d
JOIN Ventas v ON v.Id = d.VentaId
LEFT JOIN ProductoUnidades u ON u.Id = d.ProductoUnidadId
WHERE d.IsDeleted = 0 AND v.IsDeleted = 1 AND d.ProductoUnidadId IS NOT NULL;

-- UNI-06: venta confirmada, facturada o entregada cuya unidad esta disponible. Se excluye la unidad que, despues de su
-- ultima marca de venta, paso por Devuelta, EnReparacion o Faltante: volver a stock por esos caminos es legitimo.
INSERT @d
SELECT N'UNI-06', u.Id, u.CodigoInternoUnidad, u.ProductoId, u.Estado, d.Id, v.Id, v.Numero, v.Estado,
       N'la unidad vendida figura disponible: podria venderse dos veces'
FROM VentaDetalles d
JOIN Ventas v ON v.Id = d.VentaId
JOIN ProductoUnidades u ON u.Id = d.ProductoUnidadId
WHERE d.IsDeleted = 0 AND v.IsDeleted = 0 AND v.Estado IN (2, 3, 4) AND u.IsDeleted = 0 AND u.Estado IN (0, 1)
  AND NOT EXISTS (
      SELECT 1 FROM ProductoUnidadMovimientos x
      WHERE x.ProductoUnidadId = u.Id AND x.IsDeleted = 0 AND x.EstadoNuevo IN (4, 5, 6)
        AND x.Id > ISNULL((SELECT MAX(y.Id) FROM ProductoUnidadMovimientos y
                           WHERE y.ProductoUnidadId = u.Id AND y.IsDeleted = 0 AND y.EstadoNuevo = 2), 0));

-- UNI-07: la unidad vendida y su linea no se apuntan mutuamente (venta vigente y confirmada). No cuenta la entregada en un cambio
-- (su ultima salida es de una devolucion): queda ligada a la linea de lo devuelto, que conserva su propia unidad.
INSERT @d
SELECT N'UNI-07', u.Id, u.CodigoInternoUnidad, u.ProductoId, u.Estado, u.VentaDetalleId, v.Id, v.Numero, v.Estado,
       CASE WHEN d.ProductoUnidadId IS NULL THEN N'la linea no tiene unidad'
            ELSE CONCAT(N'la linea apunta a la unidad ', d.ProductoUnidadId) END
FROM ProductoUnidades u
JOIN VentaDetalles d ON d.Id = u.VentaDetalleId
JOIN Ventas v ON v.Id = d.VentaId
WHERE u.IsDeleted = 0 AND u.Estado IN (2, 3) AND d.IsDeleted = 0 AND v.IsDeleted = 0 AND v.Estado IN (2, 3, 4)
  AND (d.ProductoUnidadId IS NULL OR d.ProductoUnidadId <> u.Id)
  AND ISNULL((SELECT TOP 1 m.OrigenReferencia FROM ProductoUnidadMovimientos m
              WHERE m.ProductoUnidadId = u.Id AND m.IsDeleted = 0 AND m.EstadoNuevo = 2
              ORDER BY m.Id DESC), N'') NOT LIKE N'Devolucion:%';

-- UNI-08: linea vigente que apunta a una unidad dada de baja logica.
INSERT @d
SELECT N'UNI-08', u.Id, u.CodigoInternoUnidad, u.ProductoId, u.Estado, d.Id, v.Id, v.Numero, v.Estado,
       N'unidad con baja logica'
FROM VentaDetalles d
JOIN Ventas v ON v.Id = d.VentaId
JOIN ProductoUnidades u ON u.Id = d.ProductoUnidadId
WHERE d.IsDeleted = 0 AND v.IsDeleted = 0 AND u.IsDeleted = 1;

-- UNI-09: estado actual frente al ultimo movimiento (toda unidad nace con un movimiento inicial).
INSERT @d
SELECT N'UNI-09', u.Id, u.CodigoInternoUnidad, u.ProductoId, u.Estado, u.VentaDetalleId, NULL, NULL, NULL,
       CASE WHEN m.EstadoNuevo IS NULL THEN N'sin movimientos'
            ELSE CONCAT(N'ultimo movimiento deja el estado ', m.EstadoNuevo) END
FROM ProductoUnidades u
OUTER APPLY (SELECT TOP 1 x.EstadoNuevo FROM ProductoUnidadMovimientos x
             WHERE x.ProductoUnidadId = u.Id AND x.IsDeleted = 0
             ORDER BY x.FechaCambio DESC, x.Id DESC) m
WHERE u.IsDeleted = 0 AND (m.EstadoNuevo IS NULL OR m.EstadoNuevo <> u.Estado);

-- UNI-10: estado Reservada.
INSERT @d
SELECT N'UNI-10', u.Id, u.CodigoInternoUnidad, u.ProductoId, u.Estado, u.VentaDetalleId, NULL, NULL, NULL, N'estado Reservada'
FROM ProductoUnidades u
WHERE u.IsDeleted = 0 AND u.Estado = 1;

-- UNI-11 y UNI-13: stock actual frente a unidades EnStock. UNI-11 en todo producto; UNI-13 solo con numero de serie (N-12).
INSERT @d
SELECT CASE WHEN s.EnStock > p.StockActual THEN N'UNI-11' ELSE N'UNI-13' END,
       NULL, NULL, p.Id, NULL, NULL, NULL, NULL, NULL,
       CONCAT(N'stock actual ', p.StockActual, N', unidades EnStock ', s.EnStock,
              CASE WHEN p.RequiereNumeroSerie = 1 THEN N'' ELSE N' (producto flexible)' END)
FROM Productos p
CROSS APPLY (SELECT COUNT(*) AS EnStock FROM ProductoUnidades u
             WHERE u.ProductoId = p.Id AND u.IsDeleted = 0 AND u.Estado = 0) s
WHERE p.IsDeleted = 0
  AND (s.EnStock > p.StockActual OR (p.RequiereNumeroSerie = 1 AND s.EnStock < p.StockActual));

-- UNI-12: EnStock con restos de una venta.
INSERT @d
SELECT N'UNI-12', u.Id, u.CodigoInternoUnidad, u.ProductoId, u.Estado, u.VentaDetalleId, NULL, NULL, NULL,
       N'EnStock con vinculo de venta, cliente o fecha de venta'
FROM ProductoUnidades u
WHERE u.IsDeleted = 0 AND u.Estado = 0
  AND (u.VentaDetalleId IS NOT NULL OR u.ClienteId IS NOT NULL OR u.FechaVenta IS NOT NULL);

-- Resultado 1: resumen.
SELECT c.Control, c.Tipo, c.Descripcion,
       (SELECT COUNT(*) FROM @d d WHERE d.Control = c.Control) AS Hallazgos
FROM @c c
ORDER BY c.Orden;

-- Resultado 2: detalle acotado.
SELECT TOP (500) d.Control, d.UnidadId, d.Codigo, d.ProductoId, d.EstadoUnidad, d.VentaDetalleId,
       d.VentaId, d.VentaNumero, d.EstadoVenta, d.Detalle
FROM @d d
ORDER BY d.Control, d.VentaId DESC, d.UnidadId DESC;

DECLARE @inconsistencias int =
    (SELECT COUNT(*) FROM @d d JOIN @c c ON c.Control = d.Control WHERE c.Tipo = N'INCONSISTENCIA');
IF @inconsistencias = 0
    PRINT N'RESULTADO: sin inconsistencias.';
ELSE
    PRINT CONCAT(N'RESULTADO: ', @inconsistencias, N' hallazgo(s) de tipo INCONSISTENCIA. Revisar el detalle; no reparar sin autorizacion.');
