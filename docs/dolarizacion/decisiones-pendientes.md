# Dolarización — decisiones

D-01 a D-14 fueron **aprobadas por el propietario el 2026-11-28**. C-00 a C-15 (créditos en dólares) siguen pendientes.

## Aprobadas

| # | Decisión aprobada | Fase |
|---|---|---|
| D-01 | Columnas USD nuevas y las columnas en ARS actuales como proyección calculada | 2 |
| D-02 | USD con 8 decimales internos; redondeo comercial al centavo | 2 |
| D-03 | La cotización se aplica a los precios de forma automática o manual, configurable | 2 |
| D-04 | Se conserva la última cotización válida y se avisa si está vencida. Sin cotización válida no se puede hacer la activación inicial | 2 |
| D-05 | Alcance: todos los costos y precios de productos, listas, envío y armado | 2 |
| D-06 | En ventas pendientes se muestran los cambios de importe y se exige confirmación | 3 |
| D-07 | Se conservan las reglas actuales de cotizaciones y presupuestos | 3 |
| D-08 | Hay que resolver los lotes pendientes y las vigencias incompatibles antes de activar o revertir | 2 |
| D-09 | Las ventas históricas sin costo registrado se identifican; no se inventan ni modifican costos históricos | 2 y 3 |
| D-10 | La actualización de costos de compra sigue siendo manual | 3 |
| D-11 | No puede haber publicaciones automáticas involuntarias en Mercado Libre | 2 y 3 |
| D-12 | DolarAPI como principal y Bluelytics seleccionable a mano; consulta cada 3 horas; antigüedad máxima 96 horas; retención de saltos mayores al 15 %; política de carga manual del diseño §7. La pantalla muestra la fuente real de cada dato | 1 |
| D-13 | Solo SuperAdmin activa o revierte la dolarización | 2 |
| D-14 | Devoluciones en pesos con los importes originales y las reglas actuales. Los casos de créditos en dólares quedan pendientes | 3 |

La activación efectiva de la dolarización queda bloqueada fuera del laboratorio hasta completar la fase 3.

**Aprobado después (2026-11-28):**

- Administrador puede consultar y actualizar cotizaciones.
- Solo SuperAdmin configura, activa, revierte y autoriza revaluaciones manuales.
- Una cotización vencida impide activar y revaluar automáticamente.
- La revaluación manual y la reversión con cotización vencida requieren aceptación expresa.
- La reversión se mantiene disponible fuera del laboratorio.
- Se mantienen los bloqueos por la sincronización automática de precios de Mercado Libre.
- La activación sigue bloqueada fuera del laboratorio hasta la aprobación integral de la fase 3.

**Aprobado el 2026-12-01:**

- La confirmación de cambios de precio (D-06) también rige en modo pesos.
- Corrección de la rentabilidad histórica de lo vendido sin costo registrado (D-09).
- **D-15 = A.** Un costo en cero se trata como «sin costo registrado» cuando no se puede distinguir de uno no cargado. Una
  marca de «costo cero confirmado» (B) solo se evaluaría si aparece mercadería bonificada; nunca se reclasifica lo anterior.
- La revaluación automática queda **desactivada** inicialmente (es el valor predeterminado).
- Se difieren las fechas en UTC de Movimientos valorizados y el tamaño del cartel de error de la edición de venta.

**Aprobado el 2026-12-02:**

- La rentabilidad estimada actual se mantiene como está implementada y se identifica como **ganancia histórica revaluada**.
- La revaluación automática sigue **desactivada** inicialmente.
- Las mejoras opcionales (fechas en UTC de Movimientos valorizados, cartel de error de la edición de venta) siguen diferidas.
- Prueba de Mora con fecha fija: corregida con un reloj controlado, sin tocar reglas de negocio.

Propuesta de la fase 4 (C-00 a C-15): [fase-4-propuesta.md](fase-4-propuesta.md). Cuestionario para responder con el propietario, el contador y el asesor legal: [fase-4-cuestionario.md](fase-4-cuestionario.md).

Nota de procedencia para D-12: la documentación de DolarAPI se contradice sobre el origen del oficial (Ámbito / DolarHoy).
La pantalla identifica al proveedor consultado; no puede afirmar de dónde obtiene el proveedor cada valor.

## Créditos referenciados en dólares (bloquean la fase 4) **(contador / asesor)**

**Antes que todo (C-00):** el asesor debe confirmar que se puede pactar con consumidores una deuda referenciada en USD y
pagadera en pesos, y con qué redacción, teniendo en cuenta el régimen de obligaciones en moneda extranjera, las
restricciones a las cláusulas de actualización o indexación, la defensa del consumidor (información de costo financiero)
y el pagaré. Este documento no afirma que esté permitido ni prohibido.

Hoy el sistema **no tiene** reverso de pagos ni cancelación anticipada con descuento: no hay regla previa que heredar.

| # | Tema | Qué hay que definir (alternativas) |
|---|---|---|
| C-01 | Cotización de cobro | oficial comprador vigente al registrar el cobro. ¿Fines de semana y feriados: última publicada? ¿Cotización vencida: permite cobrar o bloquea? ¿La vista previa fija el valor y por cuánto tiempo? ¿Cobros con fecha anterior? |
| C-02 | Origen del crédito | momento y cotización para pasar la venta y el anticipo a USD; interés, gastos y recargo calculados en USD o en ARS antes de convertir; decimales en USD y a qué cuota va el residuo (hoy: la última) |
| C-03 | Pagos parciales | **A.** se acreditan USD = ARS / cotización del día · **B.** no se admiten parciales. Decimales, tolerancia (hoy $0,01) y qué hacer con restos ínfimos |
| C-04 | Imputación | hoy: punitorio y luego cuota, sin orden interés/capital. ¿Se mantiene? ¿En qué moneda se calcula cada parte? |
| C-05 | Anticipo y adelanto de cuotas | hoy se adelanta la última cuota completa sin descuento. ¿Igual en USD? |
| C-06 | Cancelación anticipada | no existe. ¿Se paga el total sin quita, o hay quita de intereses y cómo se calcula? |
| C-07 | Punitorios | **A.** devengados en USD sobre saldo en USD, convertidos al cobrar · **B.** convertidos a ARS al aplicarse y fijos desde entonces. Tasa y cláusula contractual aplicables |
| C-08 | Mora y alertas | umbrales en ARS: ¿se comparan con el equivalente del día? Un salto del dólar podría cambiar prioridades o bloqueos sin atraso nuevo |
| C-09 | Refinanciación y acuerdos | ¿el acuerdo sigue en USD o convierte a ARS fijos al firmarse? Entrega inicial, quita y control de coincidencia de deuda |
| C-10 | Cupo y aptitud | cupos en ARS: ¿la deuda en USD consume al dólar del día (el disponible puede bajar solo) o al de origen? Relación cuota/ingreso |
| C-11 | Anulaciones, reversos y devoluciones | no existe reverso de pagos. Cotización de un reverso (la del pago original recomendada); qué se devuelve en una venta con cuotas cobradas |
| C-12 | Documentos | contrato, pagaré y recibo: moneda a mostrar, equivalente indicativo, cotización aplicada, cambio entre contrato y confirmación |
| C-13 | Diferencias de cambio | tratamiento contable e impositivo; ¿requieren nota de débito o crédito, con qué IVA y en qué momento? ¿Cómo interactúa con CriterioFiscalV2? |
| C-14 | Reportes | saldos en USD con equivalente del día, separados de las cuotas fijas; lo cobrado, siempre en ARS históricos |
| C-15 | Alta y habilitación | quién puede elegir la modalidad en USD, para qué clientes o planes y con qué aceptación expresa del cliente |

La modalidad elegida quedará guardada en el crédito de forma permanente; desactivar la dolarización general no la modifica.
