# Fase 3 — integración comercial de la dolarización

Fecha: 2026-11-28 · Rama: `task/dolarizacion-fase3-20261128` (apilada sobre la fase 2) · Una migración, solo aditiva:
`Moneda_TrazabilidadOperaciones` (cinco columnas que admiten NULL).

**La activación y la revaluación siguen limitadas al laboratorio** hasta la aprobación integral de esta fase. Esta rama
no cambia la compuerta.

## Qué cambia por área

| Área | Comportamiento |
|---|---|
| Ventas nuevas | Cobran y facturan en pesos. En modo dolarizado guardan la cotización aplicada y el equivalente en USD de precio y costo de cada línea |
| Ventas pendientes | Si al volver a guardarlas cambió un precio del catálogo, hay que confirmarlo (D-06, abajo) |
| Cotizaciones y presupuestos | Sin cambios de reglas ni de vigencias (D-07). Guardan cotización y equivalentes. Al convertir, la venta usa el precio que ya correspondía y la cotización del momento; la cotización original no se modifica |
| Compras y proveedores | La recepción no cambia costos ni referencias: la actualización es manual (D-10). No se tocaron pantallas de Proveedores |
| Costos históricos y rentabilidad | Las ventas sin costo registrado se identifican y quedan fuera de la ganancia (D-09, abajo) |
| Valuación de inventario | Los importes actuales ya salen de la proyección en pesos; en modo dolarizado las pantallas indican con qué cotización. El costo promedio y el último costo de compra siguen siendo históricos en pesos |
| Devoluciones | En pesos con los importes originales (D-14) |
| Facturación | Sin cambios en reglas fiscales. Los comprobantes son en pesos |
| Reportes | Ver D-09 |
| Mercado Libre | La venta de una orden conserva el precio de Mercado Libre y guarda cotización y equivalentes. Siguen bloqueados el precio automático y la activación con él habilitado. No hubo publicaciones reales |
| Concurrencia | Ventas, movimientos de stock y revaluaciones no se intercalan (abajo) |

Una prueba compara **todas las tablas** de la base antes y después de activar, aplicar una cotización y revertir: fuera
de productos, precios, servicios, cotizaciones del dólar, configuración monetaria, auditoría y notificaciones no cambia
ninguna fila.

## Confirmación de importes en ventas pendientes (D-06)

Al guardar la edición, el ERP compara con lo guardado los precios que salen del catálogo: producto, armado y envío. Si
alguno cambió, **no guarda nada** y muestra precio guardado, precio nuevo y total antes y después.

- La aceptación es una huella de todo lo que se está por guardar. Deja de valer si el importe vuelve a cambiar o si
  cambia la venta.
- Se compara por producto y por servicio, no por línea: quitar y volver a agregar un producto no la evita.
- No piden confirmación: cambiar cantidades, elegir o quitar servicios o productos, ni un cambio de solo costo.
- En la pantalla de edición, aceptar no guarda: después hay que usar el botón de guardar o confirmar que se quería.
- En el guardado del borrador de crédito, al aceptar se reintenta solo.
- Confirmar una venta sin editarla no recalcula precios.
- **Rige también en modo pesos.** El problema (precios que cambian sin aviso) no depende de la dolarización. La ayuda
  de Listas de precios quedó actualizada.

## Ventas sin costo registrado (D-09)

Una línea sin costo congelado ya no toma el costo actual del producto: se marca como sin costo registrado y su ingreso
queda fuera de la ganancia y del margen, con un aviso y el importe excluido. No se escribe ni se modifica ningún dato.
También se aplica al kardex valorizado y al costo de las devoluciones.

- **Rige también en modo pesos**, así que los informes de períodos viejos pueden mostrar otra ganancia que antes.
- Un producto cuyo costo real era cero se muestra igual: el sistema no distingue ese caso de un costo no cargado.

Detalle en `docs/reportes-ganancia-devoluciones.md`.

## Concurrencia

Las operaciones que leen precios o costos y además mueven stock o congelan importes (venta, conversión de presupuesto,
orden y devolución de Mercado Libre, devolución, recepción y ajuste de stock) toman al empezar el bloqueo
**compartido** `moneda:precios` y lo sostienen hasta terminar. Una conversión usa el **exclusivo**.

- Entre sí no se bloquean. Mientras una conversión espera o corre, las operaciones nuevas esperan.
- El bloqueo es de la sesión de SQL Server, porque varias operaciones leen precios antes de abrir su transacción.
- La espera máxima es de 20 s. Pasado ese tiempo la operación se rechaza con «Hay otra operación de moneda en curso»,
  sin guardar nada.
- Una prueba de arquitectura exige el bloqueo en los servicios que mueven stock.

## Crecimiento de la auditoría y rendimiento

Medido en LocalDB, compilación Release, con dos listas de precios por producto (seis importes por producto). Son datos
sintéticos en un equipo de desarrollo: no representan el servidor. Se puede repetir con `QA_DOLAR_PERF=1`.

| Productos | Operación | Filas de auditoría | Espacio (datos e índices) | Vista previa | Aplicación |
|---|---|---|---|---|---|
| 1.000 | activar | 6.000 | 0,9 MB | 0,4 s | 3,9 s |
| 1.000 | aplicar cotización | 6.000 | 0,9 MB | 0,1 s | 3,5 s |
| 5.000 | aplicar cotización | 30.000 | 4,3 MB | 0,3 s | 5,4 s |
| 20.000 | aplicar cotización | 120.000 | 17,4 MB | 0,4 s | 31,0 s |

**Espacio.** Unos 151 bytes por importe que cambia (cerca de 0,9 KB por producto en cada aplicación con dos listas).
La instalación usa SQL Server **Express** de forma predeterminada, que limita cada base a **10 GB**.

| Productos | Una aplicación por día, un año | Una por semana, un año |
|---|---|---|
| 5.000 | 1,6 GB | 0,22 GB |
| 20.000 | 6,2 GB | 0,9 GB |

**Tiempo.** La aplicación no crece en proporción: con cuatro veces más productos tardó casi seis veces más. Con 20.000
productos supera los 20 s de espera, así que las ventas que lleguen al principio se rechazarían y habría que
reintentarlas. La memoria asignada acumulada fue de 0,3, 1,3 y 5,4 GB (no es el pico, que no se midió). No se consultó
el tamaño del catálogo real.

No se eliminó ni se resumió trazabilidad. Antes de habilitar la aplicación automática conviene decidir según el tamaño
del catálogo:

1. dejarla manual, o exigir una variación mínima para que corra sola;
2. comprimir la tabla de auditoría (disponible en Express; no se midió);
3. archivar auditoría antigua en otra base, sin borrarla;
4. si el catálogo se acerca a 20.000 productos, optimizar la aplicación antes de usarla en horario de venta.

## Validación

Se completa en la descripción de la PR, con el commit exacto.

## Límites conocidos

- Los equivalentes en USD son informativos y todavía no se muestran en pantallas ni reportes.
- Las operaciones guardadas antes de esta fase no tienen cotización ni equivalentes, y no se completan.
- La confirmación de importes no cubre ventas creadas o confirmadas sin editar.
- En el navegador se probó el rechazo y el reintento del guardado del borrador de crédito; un reintento que termine
  guardando solo está cubierto por las pruebas del servicio (el cliente de prueba no reunía los requisitos de crédito).
- Safari real no se probó.
- Al rechazar un guardado, la pantalla de edición de venta muestra el cartel de error muy alto en escritorio y pierde
  el número de la venta en las migas. Es del manejo de errores que ya tenía la pantalla; no se modificó.
- Créditos referenciados en USD: no implementados (C-00 a C-15 pendientes).
