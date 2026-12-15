# Cuestionario para el abogado

Fecha: 2026-12-15. Versión del sistema: candidato `8386d5fb`. Reemplaza las preguntas al abogado de los cuestionarios anteriores (ABOG-1 a ABOG-9 del 2026-12-13 y L1 a L8 del 2026-12-14); al final hay una tabla de equivalencias.

## Cómo usarlo

- Cada pregunta se contesta con una letra. Si ninguna sirve, escribir la regla o la redacción.
- Los importes son ejemplos inventados. El dólar a $1.500 o $1.600 es solo para que se entienda la cuenta.
- Las normas citadas salieron de una búsqueda previa del proyecto. **No están verificadas** y no son una opinión legal: el abogado debe confirmar su texto y su vigencia.
- Las opciones describen consecuencias. Una respuesta que cambia un cálculo o un texto no se aplica sola: es un cambio aparte, con autorización del propietario.

## Lo que ya está decidido y no se pregunta

| Tema | Decisión del propietario | Estado en el sistema |
|---|---|---|
| Política comercial de devoluciones | 72 h en el local y 30 días en Mercado Libre; dinero solo en las primeras 24 h, después nota de crédito. Garantía y defecto nunca quedan fuera de política | Vigente, informativa: avisa y no bloquea |
| Gracia de la mora | 12 días, sin recargo retroactivo | Vigente. La tasa de mora hoy es 0 % |
| Cheques de clientes | Solo como dato informativo; no se aceptan para pagar cuotas | Vigente |
| Refinanciación en dólares | No se refinancian deudas en dólares (decisión 7). En pesos siguen los acuerdos de pago por la deuda completa, sin quita | Vigente. La antigua pregunta ABOG-9 queda cerrada |
| Punitorios en dólares | Se calculan sobre el equivalente en pesos (decisión 6) | Implementado; sin tasa cargada |
| Cancelación anticipada | Sin descuento de intereses (decisión 8). Falta la validación legal: L5 | Vigente |

## Por dónde empezar

| Para poder… | Hace falta contestar | Prioridad |
|---|---|---|
| Cargar los recargos y descuentos definitivos por medio de pago | L1 | Antes del piloto |
| Entregar contratos y pagarés en pesos con textos revisados | L2, L3 | Antes del primer crédito personal |
| Dar instrucciones claras al personal sobre arrepentimientos | L4 | Antes del piloto |
| Responder a un cliente que quiere cancelar su crédito antes | L5 | Antes del primer crédito personal |
| Vender o dar crédito en dólares | L6, L7, L8 | Solo cuando se decida activar el dólar |

Material para la reunión, impreso desde la previsualización ([previsualizacion.md](previsualizacion.md)): la plantilla de contrato y pagaré en uso («Plantilla base» en `/PlantillaContratoCredito`), un contrato generado de una venta con crédito personal y la tabla de recargos por medio de pago (menú de usuario → Configuración, que abre `/ConfiguracionPago/MediosPago`).

---

## Parte 1. Para operar en pesos

### L1. ¿Se pueden cobrar precios distintos según el medio de pago? [ABOG-1; C4, C7, C8]

**Contexto.** El sistema permite configurar un descuento o un recargo por cada medio de pago. Normas a revisar: Ley 25.065, artículo 37 inciso c), y Resolución 51/2017 (no se pudo confirmar si la resolución sigue vigente). La lectura literal sugiere que no se pueden hacer diferencias entre pagar al contado y con tarjeta **en un solo pago**, y que en cuotas hay que exhibir el costo financiero total.

**Ejemplo.** Producto de $100.000: en efectivo $95.000 (−5 %); por transferencia $103.000 (+3 %); con tarjeta en un pago $103.000; en cuotas, con el recargo del plan.

| Opción | Consecuencia |
|---|---|
| A. Se pueden mantener todos | No cambia nada |
| B. Mismo precio en un solo pago; recargo solo en cuotas | Se pone en 0 % el recargo de transferencia, débito y tarjeta en un pago. Se hace desde la configuración, sin programar |
| C. Algunos sí y otros no | Indicar cuáles y cómo informarlos al cliente |

**Qué hace hoy el sistema.** Aplica el porcentaje que se configure, sin controlar si está permitido.

**Qué depende de la respuesta.** Los porcentajes definitivos de los medios de pago (`/ConfiguracionPago/MediosPago`) y la forma de mostrarlos al cliente (cotizador, presupuesto impreso).

### L2. ¿Aprueba el contrato y el pagaré en pesos, y sobre qué se calcula la mora? [ABOG-2; B11]

**Contexto.** Los textos están cargados en la plantilla de contrato, pero ningún abogado los revisó. El punto principal es la cláusula de mora. Hoy la tasa es 0 %, con 12 días de gracia. Si se carga una tasa, el interés por mora se calcula sobre la **cuota completa** (capital más interés), no solo sobre el capital.

**Ejemplo.** Cuota de $350,35 (capital 333,67 + interés 16,68), 30 días de mora pasada la gracia, tasa de 3 % cada 30 días.

| Opción | Interés por mora | Consecuencia |
|---|---|---|
| A. Aprobar, sobre la cuota completa | 10,51 | Queda como está |
| B. Aprobar, solo sobre el capital | 10,01 | Cambia el cálculo y el texto. Cambio de código |
| C. Reescribir los textos | Según el texto | Entregar la redacción completa; se carga como versión nueva de la plantilla |

**Qué hace hoy el sistema.** A, con tasa 0 %. El contrato imprime la tasa vigente al emitirlo.

**Qué depende de la respuesta.** Abrir el crédito personal con textos revisados y cargar una tasa de mora distinta de 0 %.

### L3. Si cambia la tasa de mora, ¿afecta contratos ya firmados? [ABOG-3]

**Contexto.** El contrato imprime la tasa del día de la firma, pero el sistema calcula con la tasa vigente cada día. Con tasa 0 % no hay diferencia; hay que resolverlo antes de cargar o cambiar una tasa.

**Ejemplo.** Se firma con 3 % cada 30 días. A los seis meses la tasa sube a 5 %. Por una cuota de $50.000 con 30 días de mora posteriores al cambio, el contrato firmado da $1.500 y el sistema calcula $2.500.

| Opción | Consecuencia |
|---|---|
| A. Es admisible | Requiere una cláusula que lo prevea y, quizá, un aviso al cliente. Sin desarrollo |
| B. Cada contrato conserva su tasa | Desarrollo: guardar la tasa de cada contrato y calcular con ella |
| C. Solo se admite si baja | Desarrollo: aplicar la menor de las dos |

**Qué hace hoy el sistema.** Calcula con la tasa vigente cada día.

**Qué depende de la respuesta.** Cambiar la tasa de mora una vez que haya contratos firmados.

### L4. Si un cliente se arrepiente de una compra a distancia, ¿hay que devolverle dinero? [ABOG-5; C14]

**Contexto.** La política comercial da dinero solo en las primeras 24 horas y después nota de crédito. Norma a revisar: Ley 24.240, artículo 34 (revocación en ventas a distancia; las fuentes oficiales consultadas hablan de 10 días corridos) y el botón de arrepentimiento (Disposición 954/2025). En Mercado Libre el reintegro lo condiciona además el circuito de la plataforma.

**Ejemplo.** Compra de $80.000 por Mercado Libre. A los 8 días el cliente se arrepiente y pide el dinero.

| Opción | Consecuencia |
|---|---|
| A. Corresponde dinero dentro del plazo legal | Conviene un aviso específico cuando el motivo es «Arrepentimiento» en una venta a distancia. Cambio chico |
| B. Alcanza con la nota de crédito | Queda como está |
| C. Depende del caso | Indicar los casos |

**Qué hace hoy el sistema.** Avisa según la política comercial, no bloquea, y quien atiende elige cómo devolver. El motivo «Arrepentimiento» existe, sin regla propia para ventas a distancia.

**Qué depende de la respuesta.** La instrucción al personal y el aviso de la pantalla de devoluciones.

### L5. ¿Es válido no descontar intereses cuando el cliente cancela antes su crédito? [ABOG-4; C-06; decisión 8]

**Contexto.** El propietario decidió que no hay descuento. Falta la validación legal.

**Ejemplo.** Crédito de 12 cuotas de $60.000 ($50.000 de capital y $10.000 de interés cada una). Pagó 6 y quiere cancelar hoy el resto.

| Opción | Paga | Consecuencia |
|---|---|---|
| A. Es válido | $360.000 | Queda como está |
| B. Hay que descontar los intereses futuros | $300.000 | Desarrollo: no existe una función de cancelación anticipada |
| C. Descuento parcial o con cargo por cancelación | Entre $300.000 y $360.000 | Desarrollo; indicar la fórmula |

**Qué hace hoy el sistema.** No hay cancelación anticipada: se pagan las cuotas futuras por su valor completo.

**Qué depende de la respuesta.** Qué contestar a un cliente que pide cancelar con descuento, y la cláusula del contrato.

---

## Parte 2. Solo antes de usar el dólar

La dolarización está desactivada y cerrada por código. Estas preguntas no frenan el piloto en pesos.

### L6. ¿Se puede vender y dar crédito en dólares a consumidores? [ABOG-6; C-00]

**Ejemplo.** Crédito de US$ 100 en 4 cuotas de US$ 27,50. Con el dólar a $1.500 la cuota es de $41.250; si sube a $1.600, pasa a $44.000.

| Opción | Consecuencia |
|---|---|
| A. Sí | Se sigue con L7 y L8 |
| B. Sí, con condiciones | Indicar cuáles: topes, información previa, tipo de cliente |
| C. No | Las ventas pactadas y los créditos en dólares quedan cerrados |

**Qué hace hoy el sistema.** C: están cerrados.

**Qué depende de la respuesta.** Toda venta pactada y todo crédito en dólares.

### L7. ¿Qué deben decir el contrato y el pagaré en dólares, y cómo acepta el cliente? [ABOG-7; C-12, C-15]

**Contexto.** El propietario eligió la estructura: deuda en dólares, equivalente en pesos informativo, cotización y fecha. Faltan las cláusulas y la forma de aceptación.

**Ejemplo.** «US$ 100, equivalentes a $150.000 al dólar oficial comprador de $1.500 del 13/12/2026. Cada cuota se paga en pesos a la cotización del día del pago o en dólares billete».

| Opción | Consecuencia |
|---|---|
| A. Aprobar la estructura, con firma en el contrato | Entregar las cláusulas. Desarrollo mediano a grande |
| B. Aprobarla y sumar una hoja donde el cliente acepta el riesgo del dólar | Lo anterior más un documento nuevo |
| C. Cambiar la estructura | Por ejemplo, pagaré en pesos. Hay que rediseñarla |

**Qué hace hoy el sistema.** No emite contrato, pagaré ni recibo definitivo en dólares. Una prueba automática impide habilitar los créditos en dólares mientras falten.

**Qué depende de la respuesta.** Programar el contrato y el pagaré en dólares, requisito para otorgar esos créditos.

### L8. ¿Qué tasa y qué cláusula de mora corresponden en dólares? [ABOG-8; C-07]

**Contexto.** La base ya está decidida: el equivalente en pesos (decisión 6).

**Ejemplo.** Cuota de US$ 100 con 42 días de atraso y 12 de gracia. Con 3 % cada 30 días, el interés sería de US$ 3.

| Opción | Consecuencia |
|---|---|
| A. La misma tasa que en pesos | Simple |
| B. Una tasa propia | Indicar el porcentaje y la cláusula |
| C. Sin interés por mora | El atraso no tiene costo |

**Qué hace hoy el sistema.** Puede calcularlo, pero no trae ninguna tasa cargada.

**Qué depende de la respuesta.** Cobrar mora en créditos en dólares.

---

## Registro de respuestas

| Pregunta | Respuesta | Fecha | Observaciones o redacción entregada |
|---|---|---|---|
| L1 | | | |
| L2 | | | |
| L3 | | | |
| L4 | | | |
| L5 | | | |
| L6 | | | |
| L7 | | | |
| L8 | | | |

## Equivalencias con los cuestionarios anteriores

| Antes | Ahora | Nota |
|---|---|---|
| ABOG-1 | L1 | |
| ABOG-2, B11 | L2 | |
| ABOG-3 | L3 | Necesaria antes de cargar una tasa de mora |
| ABOG-5, C14 | L4 | |
| ABOG-4, C-06 | L5 | |
| ABOG-6, C-00 | L6 | |
| ABOG-7, C-12, C-15 | L7 | |
| ABOG-8, C-07 | L8 | |
| ABOG-9, C-09 | — | Cerrada por la decisión 7 del propietario |
