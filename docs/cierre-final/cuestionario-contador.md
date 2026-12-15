# Cuestionario para el contador

Fecha: 2026-12-15. Versión del sistema: candidato `8386d5fb`. Reemplaza las preguntas al contador de los cuestionarios anteriores (2026-11-19, 2026-12-13 y 2026-12-14); al final hay una tabla de equivalencias para no perder ninguna.

## Cómo usarlo

- Cada pregunta se contesta con una letra. Si ninguna sirve, escribir la regla en una línea.
- Los importes son ejemplos inventados, salvo los marcados «medido en la previsualización».
- Las opciones describen consecuencias. Ninguna es una recomendación fiscal ni contable.
- Una respuesta que cambia un cálculo no se aplica sola: es un cambio de código aparte, con pruebas y autorización del propietario. Rige solo para operaciones nuevas; lo ya emitido no se recalcula.

## Lo que ya está decidido y no se pregunta

| Tema | Decisión | Estado en el sistema |
|---|---|---|
| Factura fiscal | Se emite con CAE en un sistema externo. Los importes de IVA del ERP son informativos | Vigente |
| Redondeo a pesos (C1, C2, respuesta del 2026-11-19) | Hasta $0,50 hacia abajo; más de $0,50 hacia arriba | Vigente desde la instalación (criterio fiscal V2) |
| Descuento por efectivo (C4, C5) | Reduce el importe final y el IVA; se aplica solo a los productos, no al envío ni al armado | Vigente (V2) |
| Período de los informes (C15) | Día comercial argentino: una venta del 31/10 a las 22:30 es de octubre | Vigente |
| Política comercial de devoluciones (C13, C14) | 72 h en el local, 30 días en Mercado Libre; dinero solo en las primeras 24 h, después nota de crédito | Vigente, informativa. Lo legal va al abogado ([cuestionario-abogado.md](cuestionario-abogado.md), L4) |
| Ventas del criterio anterior (V1) | El servidor de producción usa V2 desde su instalación y no tiene ventas: la diferencia de centavos entre pantallas de las ventas V1 (pregunta K4 / CONT-1 anterior) no se presenta | No se pregunta |
| Dólar | Las ocho decisiones comerciales del propietario (2026-12-14): pago en pesos y dólares, dólar oficial comprador del día del pago, vuelto en pesos, pagos mixtos, devolución en la moneda pagada, punitorios sobre el equivalente en pesos, sin refinanciación, sin descuento por pago anticipado | Confirmadas. La dolarización sigue desactivada |

## Por dónde empezar

| Para poder… | Hace falta contestar | Prioridad |
|---|---|---|
| Cargar en el sistema fiscal la factura de una venta con recargo | F1, F2 | Antes del piloto |
| Dar por definitivo el redondeo y el impreso que recibe el cliente | F3, F4 | Antes del piloto |
| Facturar envíos y armados sin dudas | F5 | Antes del piloto |
| Saber si al cobrar una cuota o un punitorio hay que emitir un comprobante | F6, F7 | Antes de dar el primer crédito personal |
| Leer bien la ganancia y el Reporte de IVA | F8, F9, F10, F11 | Durante el piloto |
| Usar el dólar | D1, D2, D3 | Solo cuando se decida activarlo |

---

## Parte 1. Antes del piloto

### F1. ¿El recargo por medio de pago lleva la alícuota de cada producto? [CONT-4; C7, C8]

**Contexto.** La venta con tarjeta en cuotas o con transferencia puede llevar un recargo. Hoy el sistema lo reparte entre las alícuotas de los productos vendidos, como si fuera parte del precio.

**Ejemplo.** Venta de $1.500: un producto de $1.000 al 21 % y otro de $500 al 10,5 %, con recargo del 3 % ($45). Total $1.545.

| Opción | Neto | IVA | Consecuencia |
|---|---|---|---|
| A. Repartirlo según cada producto | 1.317,30 | 227,70 | El recargo es parte del precio. Es lo que hace hoy |
| B. Todo al 21 % | 1.316,13 | 228,87 | El recargo es un servicio aparte. Cambio de código |
| C. No gravarlo | 1.323,94 | 221,06 | El recargo queda fuera del IVA. Cambio de código |

**Qué depende de la respuesta.** El desglose de IVA de toda venta con recargo: comprobante interno, Reporte de IVA y detalle de la venta. Si esos recargos se pueden cobrar es otra pregunta, para el abogado (L1).

### F2. ¿Qué pantalla copia para cargar la factura fiscal de una venta con recargo? [K4 reducida; C5 de código]

**Contexto.** Al confirmar y facturar, la pantalla muestra una tabla «Resumen por alícuota». Esa tabla **no incluye el recargo** del medio de pago.

**Ejemplo (medido en la previsualización, venta `VTA-202612-000004`).** Heladera de $950.000 al 21 %, tarjeta en 3 cuotas con recargo del 12 %. El cliente paga $1.064.000. El «Resumen por alícuota» dice base $785.123,97 + IVA $164.876,03 = $950.000; falta el recargo de $114.000.

| Opción | Consecuencia |
|---|---|
| A. Uso el «Resumen por alícuota» | Hay que sumarle el recargo (cambio chico de código, C5) antes de facturar ventas con recargo |
| B. Copio el comprobante interno o el Reporte de IVA | Sin cambios. Conviene aclarar en la pantalla que el resumen no incluye el recargo |
| C. Copio el total cobrado y hago el desglose yo | Sin cambios |

**Qué depende de la respuesta.** Que el importe facturado coincida con lo cobrado en las ventas con tarjeta en cuotas y con transferencia.

### F3. ¿El centavo del redondeo a pesos se descuenta del IVA? [CONT-2; C3; 2.8]

**Contexto.** El total se cobra en pesos enteros. El 2026-11-19 la respuesta fue que la diferencia «no se registra, calcula ni modifica nada», pero una factura no puede dejar una diferencia sin explicar: hoy el sistema la absorbe en el IVA para que neto + IVA = total.

**Ejemplo.** Productos por $1.000,49 (neto 826,85 + IVA 173,64). Se cobran $1.000,00.

| Opción | Neto | IVA | Consecuencia |
|---|---|---|---|
| A. Todo al IVA | 826,85 | 173,15 | El IVA no es exactamente el 21 % del neto. Es lo que hace hoy |
| B. Recalcular sobre lo cobrado | 826,45 | 173,55 | IVA exacto; el neto deja de coincidir con la suma de los renglones. Cambio de código |
| C. Renglón aparte de redondeo | 826,85 | 173,64 | Neto e IVA sin tocar y un renglón de −0,49. Cambio de código |

**Qué depende de la respuesta.** Dar por cerrado el criterio de redondeo de todas las ventas.

### F4. ¿Está bien la leyenda del comprobante interno? [CONT-13; P4]

**Contexto.** Todo impreso que pueda parecer una factura lleva el texto «COMPROBANTE INTERNO — DOCUMENTO NO VÁLIDO COMO FACTURA».

**Ejemplo.** El cliente se lleva un impreso con letra B, número, IVA de $164,88 y esa leyenda.

| Opción | Consecuencia |
|---|---|
| A. Aprobar el texto | Queda como está |
| B. Cambiar el texto | Indicar el texto exacto; cambio chico |
| C. Quitar además la letra y el IVA del impreso | Se parece menos a una factura; cambia el formato |

**Qué depende de la respuesta.** El impreso definitivo que recibe el cliente.

### F5. ¿El envío y el armado van siempre al 21 %? [CONT-6; C6]

**Contexto.** El 2026-11-19 la respuesta fue que llevan IVA «según la operación», sin indicar la alícuota. El sistema usa 21 %.

**Ejemplo.** Envío de $200 de un producto que lleva 10,5 %.

| Opción | Neto | IVA | Consecuencia |
|---|---|---|---|
| A. Siempre 21 % | 165,29 | 34,71 | Regla única. Es lo que hace hoy |
| B. La alícuota del producto | 181,00 | 19,00 | Hay que repartir el envío si hay varios productos. Cambio de código |
| C. 21 % con excepciones | Según el caso | Según el caso | Listar las excepciones |

**Qué depende de la respuesta.** El IVA de envíos y armados en comprobante y reportes.

---

## Parte 2. Antes de dar el primer crédito personal

### F6. ¿Qué se factura de la cuota de un crédito personal? [CONT-3; C9, C11; 2.1, 2.4]

**Contexto.** La factura de la venta incluye el precio de los productos (el capital), no el interés del crédito. Cada cuota trae capital ya facturado, interés y, si paga con transferencia o tarjeta, un recargo por medio de pago.

**Hay una contradicción que resolver.** El 2026-11-19 se respondió que el interés lleva IVA y se documenta al vender (C11), y que se documenta el total de la cuota con el IVA del producto (C9). Una respuesta anterior decía que el interés no está alcanzado. Facturar el total de la cuota repetiría el capital, que ya está en la factura de la venta.

**Ejemplo.** Cuota de $350,35 = capital 333,67 + interés 16,68. Si paga por transferencia con 3 %, se suman 10,51 y paga $360,86.

| Opción | Consecuencia |
|---|---|
| A. Nada más: interés y recargo figuran solo en el contrato y el recibo | Los $27,19 de interés y recargo no tienen factura. Es lo que hace hoy |
| B. Facturar interés y recargo en cada cobro | Un comprobante externo por cuota. Si fuera al 21 %: 27,19 = 22,47 + 4,72 |
| C. Facturar todo el interés al vender | Una sola factura, por un interés que se cobra después. Falta decidir el recargo |

Si elige B o C, indicar **la alícuota**: 21 %, 10,5 % o la de los productos vendidos.

**Qué depende de la respuesta.** Saber si, al cobrar una cuota, hay que emitir un comprobante en el sistema fiscal. El recibo de cobro ya muestra capital, interés, punitorio y recargo por separado.

### F7. ¿Los punitorios llevan IVA? [CONT-5; C10]

**Contexto.** El punitorio es el recargo por pagar tarde. La respuesta del 2026-11-19 fue contradictoria: «sin IVA porque el capital ya lo tiene», pero «al facturarlos llevarían 21 %». Hoy la tasa de mora es 0 %: todavía no se cobra ningún punitorio.

**Ejemplo.** Punitorio de $300. La venta era dos tercios al 21 % y un tercio al 10,5 %.

| Opción | IVA incluido en los $300 | Consecuencia |
|---|---|---|
| A. Sin IVA y sin factura | 0 | Es lo que hace hoy |
| B. Con IVA, repartido según los productos | 44,21 (34,71 + 9,50) | Hay que llevar la proporción de cada venta. Cambio de código |
| C. Con IVA, todo al 21 % | 52,07 | Más simple. Cambio de código |

**Qué depende de la respuesta.** Cargar una tasa de mora distinta de 0 % y facturar punitorios.

---

## Parte 3. Para leer bien los reportes (no cambia lo que se cobra)

### F8. ¿El IVA de las compras es un costo o se recupera? [CONT-7; C12; 2.2]

**Contexto.** El 2026-11-19 quedó sin respuesta. El sistema calcula la ganancia con el costo con IVA incluido, lo que supone que ese IVA no se recupera.

**Ejemplo.** Se vende en $1.000 (neto 826,45) algo que costó $400 con IVA (330,58 sin IVA).

| Opción | Ganancia | Consecuencia |
|---|---|---|
| A. Es costo | 826,45 − 400,00 = 426,45 | Es lo que hace hoy |
| B. Se recupera (crédito fiscal) | 826,45 − 330,58 = 495,87 | Cambio de código en los reportes de ganancia |

**Qué depende de la respuesta.** Los reportes de ganancia y margen.

### F9. ¿En qué mes se resta el IVA de una devolución? [CONT-8; C13; 2.5]

**Contexto.** Hoy el Reporte de IVA resta la devolución en el mes de la nota de crédito **fiscal**, y solo cuando su número, fecha e importe se cargaron en el ERP. Falta confirmar ese criterio y que la nota de crédito fiscal la emite siempre el sistema externo.

**Ejemplo.** Venta de octubre por $950 (IVA 164,88). La devolución se aprueba el 30 de noviembre y la nota de crédito fiscal se emite el 2 de diciembre.

| Opción | Se resta en | Consecuencia |
|---|---|---|
| A. Mes de la nota de crédito fiscal | Diciembre | Sin nota de crédito cargada no se resta nada. Es lo que hace hoy |
| B. Mes en que se aprobó la devolución | Noviembre | Se resta antes de tener el comprobante. Cambio de código |
| C. Mes de la venta | Octubre | Cambia un período quizá ya presentado. Cambio de código |

**Qué depende de la respuesta.** Usar el Reporte de IVA para controlar lo presentado.

### F10. ¿Cuándo se reconoce una devolución en ventas y ganancia? [2.8]

**Contexto.** Pregunta contable, no fiscal. Hoy una devolución **aprobada** ya resta de ventas y ganancia, aunque la mercadería no haya vuelto.

| Opción | Consecuencia |
|---|---|
| A. Al aprobarla | Es lo que hace hoy |
| B. Al completarla (mercadería recibida) | Cambia qué estados restan en los reportes. Cambio de código |

**Qué depende de la respuesta.** Los reportes de ventas netas y ganancia del mes.

### F11. ¿Con qué método se valúa la mercadería, y hay retenciones o percepciones? [CONT-9; R-03, R-05]

**Contexto.** La ganancia usa el costo cargado en la ficha del producto. El promedio ponderado se muestra solo como informe de gestión. No hay campos para retenciones ni percepciones.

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

## Parte 4. Solo antes de usar el dólar

La dolarización está desactivada. Estas preguntas no frenan el piloto en pesos.

### D1. ¿Cómo se trata la diferencia de cambio? [K1; CONT-10; C-13, VP-06]

**Ejemplo.** Una cuota de US$ 100 se pactó con el dólar a $1.500 ($150.000). Se cobra con el dólar a $1.600: entran $160.000. Hay $10.000 de diferencia.

| Opción | Consecuencia |
|---|---|
| A. Resultado financiero, sin IVA | Se informa aparte, sin comprobante |
| B. Parte del precio, con IVA | Hay que emitir un comprobante. Al 21 %: 8.264,46 + 1.735,54 |
| C. Se informa y se resuelve fuera del sistema | El sistema solo entrega el listado |

**Qué depende de la respuesta.** El reporte de diferencias de cambio (hoy cerrado) y los cobros de ventas en dólares.

### D2. ¿Con qué cotización se factura una venta en dólares y qué leyenda lleva? [K2; CONT-11; VP-05]

**Ejemplo.** Venta de US$ 500 pactada con el dólar a $1.500. Se factura al día siguiente, a $1.520.

| Opción | Total | Consecuencia |
|---|---|---|
| A. La del pacto | $750.000 | Factura igual a lo acordado. Es lo que hace hoy, marcado como provisorio |
| B. La del día de la factura | $760.000 | Factura distinta de lo acordado si cambia el dólar |
| C. Obligar a facturar el mismo día | $750.000 | No se puede facturar después |

Indicar además **el texto** que debe llevar la factura sobre los dólares y la cotización.

**Qué depende de la respuesta.** Las ventas pactadas en dólares.

### D3. ¿Qué cotización lleva la nota de crédito cuando se devuelven dólares? [K3; CONT-12]

**Contexto.** El propietario ya decidió devolver en la moneda pagada (decisión 5). Falta la cotización de la nota de crédito.

**Ejemplo.** Venta de US$ 500 facturada a $750.000. Se devuelve con el dólar a $1.600.

| Opción | Nota de crédito | Consecuencia |
|---|---|---|
| A. La de la factura | $750.000 | Coincide con la factura |
| B. La del día | $800.000 | Supera a la factura en $50.000 |

**Qué depende de la respuesta.** Programar la devolución en dólares (hoy se rechaza).

---

## Para la reunión

Llevar impresos desde la previsualización ([previsualizacion.md](previsualizacion.md)): el comprobante de una venta facturada durante la aceptación, la pantalla de facturar de una venta con tarjeta en cuotas (F2), un recibo de cobro de cuota con recargo, el Reporte de IVA del mes y la tabla de alícuotas configuradas. La venta `VTA-202612-000003` ya cargada se emitió con el criterio anterior (V1), así que no sirve de ejemplo de producción.

## Registro de respuestas

| Pregunta | Respuesta | Fecha | Observaciones |
|---|---|---|---|
| F1 | | | |
| F2 | | | |
| F3 | | | |
| F4 | | | |
| F5 | | | |
| F6 (y alícuota si B o C) | | | |
| F7 | | | |
| F8 | | | |
| F9 | | | |
| F10 | | | |
| F11 (valuación / percepciones) | | | |
| D1 | | | |
| D2 (y leyenda) | | | |
| D3 | | | |

## Equivalencias con los cuestionarios anteriores

| Antes | Ahora | Nota |
|---|---|---|
| CONT-1 / K4 | F2 | Se quita la parte de centavos de ventas V1: no aplica a producción |
| CONT-2, C3, 2.8 (redondeo) | F3 | |
| CONT-3, C9, C11, 2.1, 2.4 | F6 | Con la contradicción C9/C11 explicada |
| CONT-4, C7, C8, 2.3 | F1 | La licitud de los recargos va al abogado (L1) |
| CONT-5, C10 | F7 | |
| CONT-6, C6, 2.6 | F5 | |
| CONT-7, C12, 2.2 | F8 | |
| CONT-8, C13, 2.5 | F9 | |
| 2.8 (reconocimiento de devoluciones) | F10 | Nunca se había respondido |
| CONT-9 | F11 | |
| CONT-13 | F4 | |
| CONT-10 / K1 | D1 | |
| CONT-11 / K2 | D2 | |
| CONT-12 / K3 | D3 | La moneda de devolución ya la decidió el propietario |
| C1, C2, C4, C5, C14, C15, 2.7 | — | Respondidas e implementadas |
