# Fase 4 — cuestionario de decisiones (C-00 a C-15)

Fecha: 2026-12-02 · Para: propietario, contador y asesor legal · Estado: **respondido el 2026-12-02 salvo C-00 y C-13** (ver [decisiones-pendientes.md](decisiones-pendientes.md)); desarrollo neutral en curso según [fase-4-diseno.md](fase-4-diseno.md).

Es la versión corta de [fase-4-propuesta.md](fase-4-propuesta.md), que tiene el detalle de cada tema. Cada pregunta
indica quién responde, las opciones y cuál recomendamos. Marcá una opción con una X o escribí otra respuesta.

**Cómo funcionaría la modalidad nueva:** el crédito se pacta en dólares y se cobra siempre en pesos, al dólar oficial
comprador del día del cobro. Las cuotas fijas en pesos de hoy no cambian. La modalidad se elige al dar el crédito y no
se puede cambiar después.

**Qué pasa con las respuestas:** el desarrollo no empieza hasta tener C-00 y las demás respondidas. La habilitación
también espera a C-13. Una opción distinta de la recomendada se anota y se evalúa antes de programar.

---

## A. Asesor legal

### C-00 — ¿Se puede pactar un crédito en dólares pagadero en pesos con un consumidor?
- [ ] Sí, con una redacción determinada (adjuntar el texto del contrato y del pagaré)
- [ ] Sí, solo para algunos clientes u operaciones (indicar cuáles)
- [ ] No

Recomendamos pedir el dictamen **antes** de cualquier desarrollo: cambiar los textos después obliga a rehacer los
documentos ya firmados. Conviene que incluya el costo financiero total que se informa al consumidor.

Respuesta: ______________________________________________

### C-12 — ¿Qué tienen que decir los documentos?
- [ ] **Dólares como deuda, con el equivalente en pesos del día como dato indicativo y fechado** (recomendada)
- [ ] Solo dólares

El recibo diría los pesos cobrados, la cotización y los dólares que cancelan. El texto lo aprueba el asesor; no se
reutiliza la plantilla en pesos.

Respuesta: ______________________________________________

## B. Contador

### C-13 — Diferencias de cambio e impuestos (bloquea la habilitación)
Lo cobrado en pesos va a diferir del total facturado en pesos al confirmar la venta. ¿Cómo se trata esa diferencia?
- [ ] Sin comprobante adicional
- [ ] Nota de débito o de crédito por la diferencia (indicar IVA y momento)
- [ ] Otro: ______________________________________________

No suponemos ninguna. El sistema guardará desde el primer día la cotización de origen, la de cada cobro y la
diferencia, para poder aplicar el criterio que se defina. No se modifica ninguna regla fiscal sin aprobación.

Respuesta: ______________________________________________

## C. Propietario, con opinión del contador o del asesor

| # | Pregunta | Opciones | Recomendada | También opina |
|---|---|---|---|---|
| C-01 | ¿Con qué dólar se cobra una cuota? | **A.** Oficial comprador vigente al registrar el cobro; fin de semana con la última publicada mientras siga vigente (hoy, 96 horas); sin cotización vigente, no se cobra · **B.** Igual, pero un SuperAdmin puede aceptar cobrar sin cotización vigente | **A** | — |
| C-02 | ¿Cuándo pasa el crédito a dólares? | **A.** Se arma en pesos y se convierte cada cuota al confirmar · **B.** Se convierte una sola vez el monto financiado al confirmar y se arma el plan en dólares con las fórmulas de hoy | **B** (la suma de cuotas coincide exacta con la deuda; el anticipo queda en pesos) | Contador: interés y gastos |
| C-03 | ¿Se aceptan pagos parciales? | **A.** Sí, acreditando dólares = pesos ÷ cotización del cobro · **B.** No | **A** (hoy se admiten) | Asesor: información al cliente |
| C-04 | ¿En qué orden se imputa un pago? | **A.** Igual que hoy: primero el punitorio, después la cuota · **B.** Definir un orden entre interés y capital | **A** | — |
| C-05 | ¿Se puede adelantar cuotas? | **A.** Igual que hoy: solo la última cuota pendiente, completa y sin quita · **B.** Con alguna quita | **A** | — |
| C-06 | ¿Se agrega la cancelación anticipada? | **A.** No en esta fase · **B.** Cobro del total sin quita en una operación · **C.** Con quita de intereses | **A** (hoy no existe) | Asesor: si el consumidor tiene derecho a una quita |
| C-07 | ¿En qué moneda se calculan los punitorios? | **A.** En dólares sobre el saldo en dólares, cobrados al dólar del día · **B.** Se convierten a pesos al aplicarlos y quedan fijos | **A** | Asesor y contador. La tasa la fija el propietario: puede necesitar ser distinta de la de pesos |
| C-08 | ¿Cómo se prioriza la cobranza? | **A.** Los días de atraso no cambian; los umbrales por monto comparan el equivalente en pesos del día · **B.** Equivalente al origen · **C.** Umbrales propios en dólares | **A**. Los bloqueos por monto solo si además hay atraso | — |
| C-09 | ¿Se admiten acuerdos de pago sobre créditos en dólares? | **A.** El acuerdo sigue en dólares · **B.** Se convierte a pesos fijos al firmar · **C.** En la primera versión, no | **C** (los acuerdos tienen más reglas propias) | Asesor |
| C-10 | ¿A qué dólar consume cupo la deuda? | **A.** Al del día · **B.** Al del origen | **A**. Efecto a aceptar: el disponible puede bajar sin que el cliente compre nada | — |
| C-11 | ¿Se agregan reversos de cobros y devoluciones de ventas en dólares? | **A.** Mantener las reglas de hoy: sin reverso; no anular ventas con cuotas cobradas · **B.** Reverso a la cotización del cobro original · **C.** A la del día | **A** | Contador: la devolución de una venta con cuotas ya cobradas |
| C-14 | ¿Cómo se informa la deuda en reportes? | **A.** Pesos fijos y dólares por separado, con el equivalente del día y su cotización a la vista; lo cobrado en pesos históricos · **B.** Un total único al dólar del día | **A** | Contador |
| C-15 | ¿Quién puede dar un crédito en dólares? | **A.** Apagada por defecto; la activa un SuperAdmin; permiso aparte para elegirla en una venta; por plan; con aceptación expresa del cliente registrada en el contrato · **B.** Cualquier vendedor | **A**. Apagar la dolarización de precios no modifica créditos ya otorgados | Asesor: forma de la aceptación |

Respuestas y observaciones: ______________________________________________

---

## Resumen para devolver

| # | Responde | Recomendada | Respuesta |
|---|---|---|---|
| C-00 | Asesor legal | Dictamen primero | |
| C-01 | Propietario | A | |
| C-02 | Propietario y contador | B | |
| C-03 | Propietario y asesor | A | |
| C-04 | Propietario | A | |
| C-05 | Propietario | A | |
| C-06 | Propietario y asesor | A | |
| C-07 | Asesor y contador (tasa: propietario) | A | |
| C-08 | Propietario | A | |
| C-09 | Propietario y asesor | C | |
| C-10 | Propietario | A | |
| C-11 | Propietario y contador | A | |
| C-12 | Asesor legal | Dólares + equivalente indicativo | |
| C-13 | Contador | Sin recomendación; bloqueante | |
| C-14 | Propietario y contador | A | |
| C-15 | Propietario (forma de aceptación: asesor) | A | |

Con estas respuestas se actualiza `fase-4-propuesta.md` y se arma el plan de trabajo de la Fase 4. Hasta entonces el
sistema no ofrece ninguna financiación en dólares: los créditos de la fase actual siguen en pesos.
