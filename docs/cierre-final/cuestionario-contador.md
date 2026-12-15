# Cuestionario para el contador

Fecha: 2026-12-15, actualizado con los criterios operativos que el propietario aprobó ese día ([criterios-operativos.md](criterios-operativos.md)). Versión del sistema: candidato `8386d5fb`. Reemplaza las preguntas al contador de los cuestionarios anteriores (2026-11-19, 2026-12-13 y 2026-12-14); al final hay una tabla de equivalencias para no perder ninguna.

## Qué se pide y qué no

- **No se pregunta cómo trabajar**: esas decisiones operativas son del propietario y están cerradas. Están resumidas abajo.
- **Se pide la validación profesional**: con qué alícuota, qué comprobante o qué criterio contable corresponde a lo que el propietario decidió. Si una decisión del propietario contradice una norma, indicar la norma y la regla correcta; el propietario decide el cambio.
- F2 no es una validación fiscal: es el procedimiento de quien carga las facturas en el sistema externo. Va acá porque suele hacerlo el contador.
- Cada pregunta se contesta con una letra. Si ninguna sirve, escribir la regla en una línea.
- Los importes son ejemplos inventados, salvo los marcados «medido en la previsualización». Las opciones describen consecuencias; ninguna es una recomendación fiscal.
- Una respuesta que cambia un cálculo no se aplica sola: es un cambio de código aparte, con pruebas y autorización del propietario. Rige solo para operaciones nuevas; lo ya emitido no se recalcula.

## Decisiones operativas del propietario (no se preguntan)

| Tema | Decisión | Qué valida todavía el contador |
|---|---|---|
| Factura fiscal | Externa, sin integración con ARCA ni CAE; el ERP emite comprobantes internos y su IVA es informativo | El impreso interno (F4) |
| Redondeo | A pesos enteros (hasta $0,50 hacia abajo) y diferencia absorbida en el IVA informativo (criterio 1) | Nada |
| Recargos y descuentos por medio de pago | Configurables; en V2 el descuento va solo sobre productos (criterio 2) | Alícuota del recargo (F1). Su licitud va al abogado (L1) |
| Cuotas | Capital, intereses y recargos discriminados, sin duplicar ingresos (criterio 3) | Comprobante del interés y del recargo (F6) |
| Ganancia | Con el costo de compra con IVA incluido (criterio 4) | Nada |
| Envío y armado | 21 %, configurable (criterio 5) | Nada |
| Punitorios | 0 %, configurables, 12 días de gracia sin retroactividad (criterio 9) | IVA del punitorio, solo antes de cargar una tasa (F7) |
| Notas de crédito fiscales | Externas, imputadas informativamente al mes de emisión | Nada |
| Período de los informes | Día comercial argentino | Nada |
| Devoluciones | 72 h en el local y 30 días en Mercado Libre; dinero en las primeras 24 h, después nota de crédito | Lo legal va al abogado (L4) |
| Dólar | Oficial comprador; pagos mixtos; vuelto en pesos; devolución en la moneda pagada con nota de crédito interna a la cotización original (criterio 8); comprobante interno en pesos con la cotización congelada al confirmar (criterio 7); diferencias de cambio positivas y negativas por separado, sin modificar la operación (criterio 6); sin refinanciación; sin descuento por adelanto de cuotas | Tratamiento fiscal de la diferencia de cambio (D1); factura y nota de crédito fiscales (D2) |

## Por dónde empezar

| Para poder… | Hace falta | Tipo | Prioridad |
|---|---|---|---|
| Cargar en el sistema fiscal la factura de una venta con recargo | F1 y F2 | Validación fiscal y procedimiento | Antes del piloto |
| Entregar el comprobante interno definitivo | F4 | Validación fiscal | Antes del piloto |
| Saber si al cobrar una cuota hay que emitir un comprobante | F6 | Validación fiscal | Antes de dar el primer crédito personal |
| Cargar una tasa de punitorios mayor a 0 % | F7 | Validación fiscal | Solo antes de cargarla |
| Usar los reportes de ventas y de stock como dato contable | F10 y F11 | Validación contable | Durante el piloto |
| Usar el dólar | D1 y D2 | Validación fiscal | Solo cuando se decida activarlo |

---

## Parte 1. Antes del piloto

### F1. ¿Con qué alícuota se grava el recargo por medio de pago? [CONT-4; C7, C8; criterio 2]

**Tipo.** Validación fiscal.

**Contexto.** El propietario decidió que los recargos por medio de pago sean configurables (criterio 2) y se muestren discriminados (criterio 3). Falta definir su IVA. Hoy el sistema reparte el recargo entre las alícuotas de los productos vendidos, como si fuera parte del precio.

**Ejemplo.** Venta de $1.500: un producto de $1.000 al 21 % y otro de $500 al 10,5 %, con recargo del 3 % ($45). Total $1.545.

| Opción | Neto | IVA | Consecuencia |
|---|---|---|---|
| A. Repartirlo según cada producto | 1.317,30 | 227,70 | El recargo es parte del precio. Es lo que hace hoy |
| B. Todo al 21 % | 1.316,13 | 228,87 | El recargo es un servicio aparte. Cambio de código |
| C. No gravarlo | 1.323,94 | 221,06 | El recargo queda fuera del IVA. Cambio de código |

**Qué depende de la respuesta.** El desglose de IVA de toda venta con recargo: comprobante interno, Reporte de IVA y detalle de la venta.

### F2. ¿Qué pantalla copia quien carga la factura fiscal de una venta con recargo? [K4 reducida; C5 de código]

**Tipo.** Procedimiento, no validación fiscal.

**Contexto.** La factura fiscal se emite en un sistema externo. Al confirmar y facturar, la pantalla del ERP muestra una tabla «Resumen por alícuota» que **no incluye el recargo** del medio de pago.

**Ejemplo (medido en la previsualización, venta `VTA-202612-000004`).** Heladera de $950.000 al 21 %, tarjeta en 3 cuotas con recargo del 12 %. El cliente paga $1.064.000. El «Resumen por alícuota» dice base $785.123,97 + IVA $164.876,03 = $950.000; falta el recargo de $114.000.

| Opción | Consecuencia |
|---|---|
| A. Uso el «Resumen por alícuota» | Hay que sumarle el recargo (cambio chico de código, C5) antes de facturar ventas con recargo |
| B. Copio el comprobante interno o el Reporte de IVA | Sin cambios. Conviene aclarar en la pantalla que el resumen no incluye el recargo |
| C. Copio el total cobrado y hago el desglose yo | Sin cambios |

**Qué depende de la respuesta.** Que el importe facturado coincida con lo cobrado en las ventas con tarjeta en cuotas y con transferencia.

### F4. ¿El comprobante interno puede confundirse con una factura? [CONT-13; P4]

**Tipo.** Validación fiscal.

**Contexto.** El propietario mantiene la facturación fiscal externa y los comprobantes internos. Todo impreso que pueda parecer una factura lleva el texto «COMPROBANTE INTERNO — DOCUMENTO NO VÁLIDO COMO FACTURA».

**Ejemplo.** El cliente se lleva un impreso con letra B, número, IVA de $164,88 y esa leyenda.

| Opción | Consecuencia |
|---|---|
| A. El impreso es correcto | Queda como está |
| B. Cambiar el texto | Indicar el texto exacto; cambio chico |
| C. Quitar además la letra y el IVA del impreso | Se parece menos a una factura; cambia el formato |

**Qué depende de la respuesta.** El impreso definitivo que recibe el cliente.

---

## Parte 2. Antes de dar el primer crédito personal

### F6. ¿El interés y el recargo de cada cuota necesitan comprobante fiscal? [CONT-3; C9, C11; 2.1, 2.4; criterio 3]

**Tipo.** Validación fiscal.

**Contexto.** El propietario decidió discriminar capital, intereses y recargos sin duplicar ingresos (criterio 3). La factura de la venta ya incluye el capital, así que facturar el total de la cuota queda descartado: repetiría el capital. Eso resuelve la contradicción de las respuestas del 2026-11-19 (C9 y C11) en ese punto. Falta saber qué pasa con el interés y con el recargo por medio de pago.

**Ejemplo.** Cuota de $350,35 = capital 333,67 + interés 16,68. Si paga por transferencia con 3 %, se suman 10,51 y paga $360,86.

| Opción | Consecuencia |
|---|---|
| A. No llevan comprobante fiscal: figuran en el contrato y el recibo | Los $27,19 de interés y recargo no tienen factura. Es lo que hace hoy |
| B. Comprobante fiscal por interés y recargo en cada cobro | Uno por cuota. Si fuera al 21 %: 27,19 = 22,47 + 4,72 |
| C. Todo el interés se factura al vender | Una sola factura, por un interés que se cobra después. Indicar qué pasa con el recargo |

Si elige B o C, indicar **la alícuota**: 21 %, 10,5 % o la de los productos vendidos.

**Qué depende de la respuesta.** Saber si, al cobrar una cuota, hay que emitir un comprobante en el sistema fiscal. El recibo de cobro ya muestra capital, interés, punitorio y recargo por separado.

---

## Parte 3. Solo antes de cargar una tasa de punitorios

### F7. ¿Los punitorios llevan IVA? [CONT-5; C10; criterio 9]

**Tipo.** Validación fiscal.

**Contexto.** El propietario fijó los punitorios en 0 %, configurables para el futuro, con 12 días de gracia sin retroactividad (criterio 9). Mientras la tasa sea 0 % no hay punitorio que facturar: esta respuesta hace falta solo antes de cargar una tasa mayor. La respuesta del 2026-11-19 era contradictoria: «sin IVA porque el capital ya lo tiene», pero «al facturarlos llevarían 21 %».

**Ejemplo.** Punitorio de $300. La venta era dos tercios al 21 % y un tercio al 10,5 %.

| Opción | IVA incluido en los $300 | Consecuencia |
|---|---|---|
| A. Sin IVA y sin factura | 0 | Es lo que hace hoy |
| B. Con IVA, repartido según los productos | 44,21 (34,71 + 9,50) | Hay que llevar la proporción de cada venta. Cambio de código |
| C. Con IVA, todo al 21 % | 52,07 | Más simple. Cambio de código |

**Qué depende de la respuesta.** Cargar una tasa de punitorios mayor a 0 %.

---

## Parte 4. Para leer bien los reportes (no cambia lo que se cobra)

### F10. ¿Cuándo se reconoce una devolución en ventas y ganancia? [2.8]

**Tipo.** Validación contable.

**Contexto.** Hoy una devolución **aprobada** ya resta de ventas y ganancia, aunque la mercadería no haya vuelto.

| Opción | Consecuencia |
|---|---|
| A. Al aprobarla | Es lo que hace hoy |
| B. Al completarla (mercadería recibida) | Cambia qué estados restan en los reportes. Cambio de código |

**Qué depende de la respuesta.** Los reportes de ventas netas y ganancia del mes.

### F11. ¿Con qué método se valúa la mercadería, y hay retenciones o percepciones? [CONT-9; R-03, R-05]

**Tipo.** Validación contable y fiscal.

**Contexto.** La ganancia usa el costo cargado en la ficha del producto, con IVA incluido (criterio 4). El promedio ponderado se muestra solo como informe de gestión. No hay campos para retenciones ni percepciones.

**Ejemplo de valuación.** Se compran 10 unidades a $100 y después 10 a $150. Se vende una a $200.

| Opción | Costo de la unidad vendida | Ganancia |
|---|---|---|
| A. Promedio ponderado | 125 | 75 |
| B. Último costo | 150 | 50 |
| C. Primero en entrar, primero en salir | 100 | 100 |

**Ejemplo de percepción.** Una factura de proveedor de $100.000 trae $3.000 de percepción de Ingresos Brutos.

| Opción | Consecuencia |
|---|---|
| A. Seguir llevándolas fuera del sistema | Sin cambios |
| B. Registrarlas como dato informativo | Desarrollo mediano |
| C. Calcularlas y reportarlas | Desarrollo grande; reglas por jurisdicción |

**Qué depende de la respuesta.** Usar el valor del stock del sistema como dato contable.

---

## Parte 5. Solo antes de usar el dólar

La dolarización está desactivada. Estas preguntas no frenan el piloto en pesos. El código mantiene bloqueadas la diferencia de cambio y la facturación de ventas en dólares hasta que el contador las defina: la decisión operativa del propietario no alcanza para habilitarlas.

### D1. ¿Cómo se trata fiscalmente la diferencia de cambio? [K1; CONT-10; C-13, VP-06; criterio 6]

**Tipo.** Validación fiscal.

**Contexto.** El propietario decidió registrar las diferencias de cambio positivas y negativas por separado, sin modificar la operación original (criterio 6). Falta su tratamiento fiscal.

**Ejemplo.** Una cuota de US$ 100 se pactó con el dólar a $1.500 ($150.000). Se cobra con el dólar a $1.600: entran $160.000. Hay $10.000 de diferencia.

| Opción | Consecuencia |
|---|---|
| A. Resultado financiero, sin IVA | Se informa aparte, sin comprobante |
| B. Con IVA, en un comprobante aparte | Al 21 %: 8.264,46 + 1.735,54 |
| C. Se informa y se resuelve fuera del sistema | El sistema solo entrega el listado |

**Qué depende de la respuesta.** El reporte de diferencias de cambio (hoy cerrado) y los cobros de ventas en dólares.

### D2. ¿Con qué cotización y qué leyenda se emiten la factura y la nota de crédito fiscales en dólares? [K2; CONT-11; VP-05; criterios 7 y 8]

**Tipo.** Validación fiscal.

**Contexto.** El propietario decidió que el comprobante interno vaya en pesos con la cotización congelada al confirmar la venta (criterio 7), y que la nota de crédito interna use la cotización original de la operación (criterio 8). La factura y la nota de crédito **fiscales** se emiten en el sistema externo: falta su criterio.

**Ejemplo.** Venta de US$ 500 confirmada con el dólar a $1.500 (comprobante interno de $750.000). La factura fiscal se emite al día siguiente, con el dólar a $1.520.

| Opción | Factura fiscal | Consecuencia |
|---|---|---|
| A. La cotización congelada al confirmar | $750.000 | Coincide con el comprobante interno |
| B. La del día de la factura | $760.000 | No coincide con el comprobante interno si cambia el dólar |
| C. Facturar el mismo día de la confirmación | $750.000 | No se puede facturar después |

Indicar además **el texto** sobre los dólares y la cotización que debe llevar la factura, y si la nota de crédito fiscal de una devolución sigue la misma regla.

**Qué depende de la respuesta.** Las ventas y devoluciones en dólares.

---

## Para la reunión

Llevar impresos desde la previsualización ([previsualizacion.md](previsualizacion.md)): el comprobante de una venta facturada durante la aceptación, la pantalla de facturar de una venta con tarjeta en cuotas (F2), un recibo de cobro de cuota con recargo, el Reporte de IVA del mes y la tabla de alícuotas configuradas. La venta `VTA-202612-000003` ya cargada se emitió con el criterio anterior (V1), así que no sirve de ejemplo de producción.

## Registro de respuestas

| Pregunta | Respuesta | Fecha | Observaciones |
|---|---|---|---|
| F1 | | | |
| F2 | | | |
| F4 | | | |
| F6 (y alícuota si B o C) | | | |
| F7 | | | |
| F10 | | | |
| F11 (valuación / percepciones) | | | |
| D1 | | | |
| D2 (y leyenda) | | | |

## Equivalencias con los cuestionarios anteriores

| Antes | Ahora | Nota |
|---|---|---|
| CONT-1 / K4 | F2 | Se quita la parte de centavos de ventas V1: no aplica a producción |
| CONT-2, C3, 2.8 (redondeo) | — | F3 cerrada por el criterio 1 |
| CONT-3, C9, C11, 2.1, 2.4 | F6 | Facturar el total de la cuota, descartado por el criterio 3 |
| CONT-4, C7, C8, 2.3 | F1 | La licitud de los recargos va al abogado (L1) |
| CONT-5, C10 | F7 | Solo antes de cargar una tasa (criterio 9) |
| CONT-6, C6, 2.6 | — | F5 cerrada por el criterio 5 |
| CONT-7, C12, 2.2 | — | F8 cerrada por el criterio 4 |
| CONT-8, C13, 2.5 | — | F9 cerrada: mes de emisión de la nota de crédito fiscal (decisión mantenida) |
| 2.8 (reconocimiento de devoluciones) | F10 | Nunca se había respondido |
| CONT-9 | F11 | |
| CONT-13 | F4 | |
| CONT-10 / K1 | D1 | El registro por separado lo decidió el propietario (criterio 6) |
| CONT-11 / K2 | D2 | Suma la nota de crédito fiscal |
| CONT-12 / K3 | — | D3 cerrada por el criterio 8; la nota de crédito fiscal pasa a D2 |
| C1, C2, C4, C5, C14, C15, 2.7 | — | Respondidas e implementadas |
