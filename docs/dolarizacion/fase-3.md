# Fase 3 — integración comercial de la dolarización

Fecha: 2026-11-29 · Rama: `task/dolarizacion-fase3-20261128` (apilada sobre la fase 2) · Una migración, solo aditiva:
`Moneda_TrazabilidadOperaciones` (cinco columnas que admiten NULL).

**La activación y la revaluación siguen limitadas al laboratorio** hasta la aprobación integral de esta fase. Esta rama
no cambia la compuerta.

## Qué cambia por área

| Área | Comportamiento |
|---|---|
| Ventas nuevas | Cobran y facturan en pesos. En modo dolarizado guardan la cotización aplicada y el equivalente en USD de precio y costo de cada línea, y no se crean si cambió algo de lo que estaba en pantalla sin confirmarlo (abajo) |
| Ventas pendientes | Si al volver a guardarlas cambió un precio del catálogo, hay que confirmarlo (D-06, abajo) |
| Cotizaciones y presupuestos | Sin cambios de reglas ni de vigencias (D-07). Guardan cotización y equivalentes. Al convertir, la venta usa el precio que ya correspondía y la cotización del momento; la cotización original no se modifica |
| Compras y proveedores | La recepción no cambia costos ni referencias: la actualización es manual (D-10). No se tocaron pantallas de Proveedores |
| Costos históricos y rentabilidad | Las ventas sin costo registrado se identifican y quedan fuera de la ganancia (D-09, abajo) |
| Valuación de inventario | Los importes actuales ya salen de la proyección en pesos; en modo dolarizado las pantallas indican con qué cotización y suman la valuación actual al costo de ficha en US$ y en pesos (Excel incluido). El costo promedio y el último costo de compra siguen siendo históricos en pesos |
| Devoluciones | En pesos con los importes originales (D-14) |
| Facturación | Sin cambios en reglas fiscales. Los comprobantes son en pesos |
| Reportes | Ver D-09 y «Referencias en USD» (abajo): cotización por operación, referencia en US$, equivalente actual y rentabilidad estimada actual, también en las exportaciones |
| Mercado Libre | La venta de una orden conserva el precio de Mercado Libre y guarda cotización y equivalentes. Siguen bloqueados el precio automático y la activación con él habilitado. No hubo publicaciones reales |
| Concurrencia | Ventas, movimientos de stock y revaluaciones no se intercalan (abajo) |

Una prueba compara **todas las tablas** de la base antes y después de activar, aplicar una cotización y revertir: fuera
de productos, precios, servicios, cotizaciones del dólar, configuración monetaria, auditoría y notificaciones no cambia
ninguna fila.

## Cambio de cotización mientras se prepara una operación

Requisito 12 del pedido original: no modificar en silencio el importe que se está por confirmar. **Solo en modo
dolarizado**; en pesos nada cambia. No se tocan plazos de vigencia ni reglas de conversión.

| Operación | Control |
|---|---|
| Alta de venta (y líneas agregadas al editar) | Compara el precio en pantalla de cada producto, armado y envío con el que se va a guardar. Si difiere, no crea nada y pide la confirmación descrita abajo |
| Guardar presupuesto | El total de la simulación tiene que ser el recalculado. Si no, no guarda, vuelve a simular, actualiza las tarjetas y deja el aviso visible |
| Convertir presupuesto con **precio actual** | La cotización del dólar de la vista previa tiene que seguir vigente. Con **precio cotizado** no cambia nada |

## Confirmación de importes en ventas pendientes (D-06)

Al guardar la edición, el ERP compara con lo guardado los precios que salen del catálogo: producto, armado y envío. Si
alguno cambió, **no guarda nada** y muestra precio anterior, precio nuevo, la diferencia y el total antes y después.
Los descuentos guardados y las reglas fiscales no cambian.

- La aceptación es una huella de todo lo que se está por guardar (cliente, medio de pago, tarjeta, descuento, neto,
  IVA, total, envío y cada línea). Deja de valer si el importe vuelve a cambiar o si cambia la venta.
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
En una venta mixta, las líneas sin costo se llevan además su parte del recargo o descuento del medio de pago, así no
aparecen ganancias ni pérdidas que no existen. El costo de lo devuelto es el mismo en la rentabilidad y en el kardex:
el registrado, repartido entre las unidades vendidas. Un movimiento con costo parcial queda marcado como tal, y un
costo desconocido se muestra como «—», no como $ 0,00.

- **Rige también en modo pesos**, así que los informes de períodos viejos pueden mostrar otra ganancia que antes.
- Un costo real igual a cero no se distingue de uno no cargado: el ERP guarda cero en los dos casos (D-15, pendiente).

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

## Referencias en USD en Inventario, reportes y presupuestos (§11, §13, §19)

Solo se muestran con la dolarización activa; en modo pesos las pantallas quedan como siempre. Son **informativas**: no
cambian ningún importe y se leen de lo que ya está guardado. La edición sigue centralizada en «Precios en dólares».

| Dónde | Qué se agrega |
|---|---|
| Catálogo de Inventario (productos) | Referencia en US$ del precio vigente y del costo, junto al importe en pesos (que es su equivalente a la cotización aplicada). Un costo en cero se muestra como «sin costo registrado», no como margen 0 % (D-15) |
| Listas de precios (Precios de una lista, Fijar precio) | Referencia en US$ del costo, del precio de lista y del precio base |
| Envíos y armados | Referencia en US$ de cada precio y costo con importe cargado |
| Editar producto | Bloque de solo lectura con la referencia guardada, su equivalente vigente y el enlace a «Precios en dólares» |
| Reporte de márgenes | Rentabilidad estimada actual por producto, con referencias en US$ (pantalla y Excel) y D-15 |
| Valoración de stock | Stock al costo de ficha vigente en US$ y en pesos (los productos sin costo quedan afuera y se cuentan) |
| Reporte de ventas | Sección «Referencia en dólares»: cotización de cada operación, total y ganancia en US$, equivalente actual y rentabilidad estimada actual; hoja «Referencia USD» del Excel y sección del PDF |
| Presupuesto (PDF e impresión) | La cotización del dólar guardada al emitir, como nota informativa. Los importes siguen en pesos y la vigencia no cambia |

**Rentabilidad estimada actual** (definición aprobada el 2026-12-02, identificada en pantalla y exportaciones como
«ganancia histórica revaluada»): la ganancia en US$ de cada operación valuada a la cotización aplicada hoy. No usa precios ni costos actuales de reposición, para no reconstruir costos históricos con datos
actuales (D-09); la rentabilidad con costos vigentes es la del reporte de Márgenes. Detalle y reglas en
`docs/reportes-ganancia-devoluciones.md`.

Una operación sin cotización registrada no se completa: queda fuera de la referencia en US$, se cuenta aparte y los
importes históricos la siguen incluyendo. Movimientos valorizados, Morosidad e IVA no tienen referencia en US$ (los
movimientos de stock no guardan cotización; morosidad e IVA son en pesos por definición).

## Crecimiento de la auditoría y rendimiento

### Comprobación de capacidad (en la pantalla Moneda y cotizaciones)

La pantalla muestra, con datos de la base real y sin escribir nada: cantidad de productos, importes que cambian en una
aplicación, crecimiento estimado por aplicación (bytes por importe medidos en esa base cuando tiene al menos 5.000 filas
de auditoría; si no, 151 bytes, la medición de referencia), crecimiento en un año aplicando a diario o una vez por semana,
espacio usado, límite de la edición (SQL Server **Express: 10 GB por base hasta la versión 2022 y 50 GB desde la 2025**; se
lee la versión real), disco libre, espacio disponible estimado, qué lo limita y cuántas aplicaciones entran. No considera el
crecimiento del resto de la base ni bloquea nada; avisa si aplicar una vez por día agotaría el espacio en menos de un año.
La instalación predeterminada usa SQL Server 2022 Express (10 GB).

### Medición de referencia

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

## Matriz del requerimiento original

Referencias a las secciones del pedido. **Hecho** = implementado y con pruebas; **Parcial** = ver la nota.

| § | Requisito | Estado | Fase | Nota |
|---|---|---|---|---|
| 5 | Relevamiento y fuentes de verdad | Hecho | 0 | `relevamiento-y-diseno.md` |
| 6 | Configuración «Moneda y cotizaciones», desactivada al inicio | Hecho | 1 y 2 | |
| 7 | APIs (DolarAPI y Bluelytics), fallas, carga manual | Hecho | 1 | Sin consultas desde el navegador ni cambio automático de fuente |
| 8 | Dashboard de dólar | Hecho | 1 | Pendiente la aprobación visual del propietario (#385) |
| 9 | Conversión masiva con vista previa, auditoría y concurrencia | Hecho | 2 | |
| 10 | Reversión y, aparte, recuperación técnica | Hecho | 2 | |
| 11 | Costos, precios y listas en USD con equivalente en pesos | Hecho | 2 y 3 | La edición directa en USD está en «Precios en dólares». Catálogo, listas de precios, envío y armado y la edición de producto muestran la referencia en US$ junto al importe en pesos (solo con la dolarización activa) |
| 12 | Ventas: cotización aplicada, referencias, sin cambios silenciosos, históricos fijos | Hecho | 3 | |
| 13 | Presupuestos: mismas reglas, con trazabilidad, sin recalcular históricos | Hecho | 3 | La trazabilidad se guarda y el PDF y la impresión indican la cotización aplicada como referencia informativa |
| 14 | Dos modalidades de financiación | Parcial | 3 y 4 | La de pesos fijos es la actual y no cambia con la dolarización. La referenciada en USD: propuesta, sin implementar |
| 15 | Compras y proveedores en pesos; costo en USD según reglas vigentes | Hecho | 3 | La recepción no cambia costos: actualización manual (D-10) |
| 16 | Caja y tesorería en pesos | Hecho | 3 | Una conversión no modifica caja |
| 17 | Devoluciones y anulaciones en pesos con el importe original | Hecho | 3 | |
| 18 | Facturación en pesos y CriterioFiscalV2 | Hecho | 3 | Sin cambios de reglas fiscales; suite fiscal completa |
| 19 | Reportes que diferencien USD, equivalentes, históricos y rentabilidad | Hecho | 3 | Rentabilidad histórica correcta; referencia en US$, equivalente actual, cotización por operación y rentabilidad estimada actual (ventas) y márgenes/valuación actuales con referencias, en pantalla y exportaciones. Importes históricos sin recalcular. Las operaciones anteriores a la fase 3 no tienen cotización guardada y no se completan. «Créditos referenciados» queda para la fase 4 |
| 20 | Mercado Libre en pesos, sin publicaciones ni sincronización | Hecho | 2 y 3 | Con precio automático no se puede convertir; en modo dolarizado no se publica solo |
| 21 | Permisos y auditoría | Hecho | 1 a 3 | |
| 22 | Cálculo centralizado, precisión, migraciones no destructivas, CSP y accesibilidad | Hecho | 1 a 3 | |
| 24 | Escenarios obligatorios | Parcial | 1 a 3 | Cubiertos salvo créditos referenciados y sus pagos parciales (fase 4) |

## Escenarios de validación de esta ronda

| Escenario | Dónde se comprueba |
|---|---|
| Activar no cambia precios | `DolarizacionTests` y laboratorio |
| Suba y baja del dólar, automático y manual, reversión, recuperación | `DolarizacionTests` (incluida la recuperación) y laboratorio de las fases 2 y 3 |
| Venta durante una revaluación | SQL Server: `DolarizacionVentaSqlServerTests` y `DolarizacionOperacionesSqlServerTests` |
| Cuotas fijas en pesos, presupuestos, devoluciones, caja y comprobantes intactos | `Conversiones_NoModificanOperacionesNiComprobantes` (todas las tablas) |
| Presupuestos vigentes y vencidos | Pruebas de conversión existentes, sin cambios de reglas |
| Compras | `Recepcionar_Dolarizado_NoModificaElCostoNiSuReferenciaEnDolares` |
| Devoluciones parciales y totales con costo completo, parcial y desconocido | `ReporteVentasSinCostoTests` y `DevolucionServiceTests` |
| Dolarización desactivada | Suite completa (el modo por defecto es pesos) y `AltaEnPesos_SigueComoSiempre` |
| Permisos y auditoría | Pruebas de las fases 1 y 2 |

Los resultados con el commit exacto están en la descripción de la PR.

## Límites conocidos

- Los equivalentes en USD son informativos: ningún cálculo los usa.
- Las operaciones guardadas antes de esta fase no tienen cotización ni equivalentes, y no se completan.
- Movimientos valorizados, Morosidad e IVA no tienen referencia en US$ (ver arriba).
- Confirmar una venta ya guardada no recalcula precios, así que no pide confirmación.
- La conversión de presupuesto con precio actual y el guardado del borrador de crédito se probaron también en el navegador
  (laboratorio, dolarización activa).
- Safari real no se probó.
- El reporte de movimientos valorizados muestra las fechas en UTC; ya era así.
- Al rechazar un guardado, la pantalla de edición de venta muestra el cartel de error muy alto en escritorio y pierde
  el número de la venta en las migas. Es del manejo de errores que ya tenía la pantalla; no se modificó.
- Créditos referenciados en USD: no implementados (C-00 a C-15 pendientes).
