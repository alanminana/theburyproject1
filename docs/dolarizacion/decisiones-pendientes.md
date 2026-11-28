# Dolarización — decisiones pendientes

Para aprobación del propietario. Las marcadas **(contador / asesor)** requieren además validación profesional.
«Recomendación» es una propuesta técnica: no está aplicada.

## Precios y costos (bloquean la fase 2)

| # | Decisión | Alternativas | Recomendación |
|---|---|---|---|
| D-01 | Cómo guardar la referencia | **A.** USD en columnas nuevas y ARS actual como proyección calculada · **B.** USD en las columnas actuales, convertir al leer | A (ver diseño §6) |
| D-02 | Redondeo del precio en ARS que se cobra | **A.** al centavo (conserva exactamente al activar) · **B.** a $10 o $100 hacia el más cercano o hacia arriba, solo precios de venta. El costo siempre al centavo | A para activar; si se quiere B, definir regla única y aceptar que altera el precio y el margen |
| D-03 | Cuándo un nuevo dólar cambia los precios | **A.** automáticamente con cada cotización aceptada · **B.** el usuario ve el nuevo dólar y confirma «aplicar a precios» · **C.** automática en un horario de corte diario | B al comienzo; pasar a C si la operación lo pide. A puede cambiar precios en plena venta |
| D-04 | Cotización vencida o sin cotización | **A.** seguir con la última y avisar · **B.** bloquear ventas nuevas pasado un plazo | A, con aviso visible en Venta |
| D-05 | Alcance de «todos los precios y costos» | confirmar si incluye **envío y armado** (precio y costo). Quedan en ARS: límites y cupos de crédito, umbrales de autorización y de mora, gastos administrativos | incluir producto y listas; envío y armado según el propietario (suelen depender de costos locales) |
| D-08 | Lotes pendientes y precios con vigencia futura al activar o revertir | **A.** exigir aplicarlos o cancelarlos antes · **B.** convertirlos también | A. Además, resolver aparte el defecto de la vigencia futura |
| D-09 | Ventas antiguas sin costo congelado (hoy usan el costo actual) **(contador)** | **A.** completar una única vez el costo en ARS vigente antes de activar, marcado como estimado · **B.** mostrarlas como «sin costo registrado» · **C.** dejarlo como está y que su rentabilidad varíe con el dólar | medir cuántas hay en una copia de la base; A o B. No usar C |
| D-13 | Quién puede activar y revertir | solo SuperAdmin, o también Administrador | solo SuperAdmin |

## Integración comercial (bloquean la fase 3)

| # | Decisión | Alternativas | Recomendación |
|---|---|---|---|
| D-06 | Venta guardada sin confirmar y el dólar cambió (hoy, al editarla, se recalculan los precios) | **A.** conservar la cotización con la que se creó hasta que el usuario pida actualizar · **B.** recalcular al editar, mostrando antes y después y exigiendo aceptación | B. Definir además un plazo máximo para conservarla |
| D-07 | Presupuestos emitidos al activar o revertir | conservar regla actual (precio cotizado salvo que se pida el actual) | conservar; solo agregar la cotización usada |
| D-10 | Costo en USD al recibir mercadería comprada en pesos (hoy la recepción no actualiza el costo) | **A.** mantenerlo manual · **B.** proponer en la recepción actualizar el costo, con el dólar de la fecha de recepción · **C.** con el dólar de la factura del proveedor **(contador)** | A: preserva la regla vigente. B como mejora posterior |
| D-11 | Mercado Libre | **A.** exigir sincronización automática de precio desactivada para activar o revertir, y actualizar con lote revisado · **B.** dejar que publique solo | A. No se publica nada real sin autorización |
| D-14 | Devoluciones | se devuelve el ARS efectivamente pagado, con las reglas actuales, sin recalcular con el dólar del día **(contador)** | confirmar la propuesta. El caso de crédito en USD se decide en C-11 |

## Cotizaciones (Fase 1 ya implementada con estos valores)

| # | Decisión | Valor aplicado |
|---|---|---|
| D-12 | Fuente principal | DolarAPI; Bluelytics seleccionable a mano. Su documentación se contradice sobre la procedencia del oficial (Ámbito / DolarHoy). Confirmar o definir otra fuente de referencia |
| D-12 | Prioridad y vigencia de la carga manual | ver diseño §7 |
| D-12 | Límite de salto sin confirmación · antigüedad máxima · frecuencia | 15 % · 96 h · 180 min (configurables) |
| D-12 | Permisos | ver y actualizar: SuperAdmin y Administrador; configurar: SuperAdmin |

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
