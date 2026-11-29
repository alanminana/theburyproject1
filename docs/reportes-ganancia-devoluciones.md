# Reportes: devoluciones netas y ganancia sobre neto (Hito 10)

Fuente única del cálculo: `Services/VentasNetas.cs`. Usada por `ReporteService` y `DashboardService`, por lo que ambos coinciden.

## Fórmulas

- **Ventas brutas** = Σ `Venta.Total` de las ventas del período que cuentan como venta efectiva.
- **Devoluciones** = Σ `TotalDevolucion` (ya valuada por el importe realmente cobrado, ver `DevolucionService.ImporteCobradoDeLinea`) de devoluciones en estado Aprobada o Completada, por su **fecha de efecto** (C13, 2026-11-20): con criterio fiscal V2 en la venta es `FechaAprobacion` (el mismo instante en que se emite la nota de crédito o se decide el reintegro); con V1 y en registros sin aprobación es `FechaDevolucion`, para no reimputar períodos ya informados. Nunca por la fecha de la venta. Con V2, una devolución dada de alta el 30/09 y aprobada el 02/10 resta en octubre: no modifica septiembre a posteriori. Pendientes y rechazadas no restan.
- **Ventas netas** = brutas − devoluciones.
- **Ganancia por venta** = `(Total − IVA − neto del recargo de débito) − costo`.
  - Costo: `CostoTotalAlMomento`; si falta, `CostoUnitarioAlMomento × cantidad`. **Nunca** el costo actual del producto.
- **Sin costo registrado (D-09):** una línea con unitario y total en cero se identifica. Su neto no es ganancia ni
  entra en la base del margen, y se informa aparte (pantalla, PDF y una columna del Excel). Si ninguna línea de la venta
  tiene costo, la venta entera queda fuera de la ganancia. En una venta mixta, esas líneas se llevan además su parte
  del recargo o descuento del medio de pago (por alícuota y por importe, con el criterio fiscal de la venta: en V2 un
  descuento no alcanza a los servicios); el recargo de débito sigue fuera de todo. En una devolución, la parte de esas
  líneas (proporcional al importe vendido de ese producto) tampoco resta ganancia. Ventas totales, IVA y reparto
  fiscal no cambian y no se escribe ningún dato histórico.
- **Costo de lo devuelto** (rentabilidad y kardex, una sola función): el costo **registrado** de ese producto en la
  venta, repartido entre todas las unidades vendidas. El movimiento de stock queda como `VentaDetalleSnapshot`,
  `CostoParcialRegistrado` (algunas líneas sin costo) o `SinCostoRegistrado` (ninguna). Un costo desconocido se
  muestra como «—», no como $ 0,00. La anulación de una venta repone cada línea con su propio costo.
- **Ganancia neta del período** = Σ ganancia de ventas − (neto devuelto − costo de lo devuelto).
- **Margen** = ganancia neta / (Σ ingreso neto − neto devuelto).
- Se usa `Total − IVA` y no `Subtotal` porque las ventas de cotización antiguas tienen `Subtotal == Total`.

## Casos borde

- Descuentos y recargos que no son de débito quedan dentro de `Total`/`IVA`.
- Envío y armados son ingreso sin costo.
- Factura emitida o no: no cambia nada, se leen los campos de la venta.
- Producto vendido con costo cero: no se distingue de un costo no registrado, así que se informa como tal.
- Venta cancelada: no suma ni resta.
- Recargo de débito: se excluye de la ganancia de la venta y, de forma simétrica, la parte proporcional del recargo se descuenta del neto devuelto (devolución total de una venta con débito deja ganancia 0, no negativa).
- Filtro común (`VentasNetas.Comerciales()`): ventas comerciales, no eliminadas y de cliente no eliminado, igual en Reporte y Dashboard.
- Márgenes: calcula sobre precio neto y resta las unidades devueltas de los últimos 30 días.

## Decisiones pendientes (comportamiento actual conservado)

1. `PrecioCompra` incluye IVA de compra: no se sabe si es crédito fiscal recuperable (contador).
2. Envío y armados siguen dentro de la ganancia, sin costo.
3. El recargo de tarjeta en cuotas y de transferencia sigue dentro de la ganancia; solo el de débito se separa.
4. La merma por devolución de producto dañado no aparece (el costo se revierte igual).
5. Una devolución Aprobada sin completar ya resta, en vez de esperar a Completada.
6. `FechaVenta` y la fecha de efecto de la devolución (`FechaAprobacion`) están en UTC y se comparan con límites de día locales: cerca de medianoche una devolución puede caer en el día siguiente en «hoy».
7. El ticket promedio del Dashboard sigue bruto.
8. Una nota de crédito cancelada después no revierte el conteo de la devolución.

## Fuera de alcance

El Reporte de IVA y «IVA a depositar» no netean devoluciones; los tops de productos y `VentasAgrupadas` usan ganancia neta de IVA pero no restan devoluciones.
