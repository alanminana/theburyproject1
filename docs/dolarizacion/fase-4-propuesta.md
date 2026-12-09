# Fase 4 — propuesta para las dos modalidades de financiación

Fecha: 2026-11-28 · Para: propietario, contador y asesor legal · Estado: **propuesta aprobada con las decisiones del 2026-12-02** (C-00 y C-13 pendientes); diseño en [fase-4-diseno.md](fase-4-diseno.md).

Dos modalidades, que se eligen al dar el crédito y quedan grabadas en él para siempre:

- **Cuotas fijas en pesos:** el crédito de hoy, sin ningún cambio.
- **Cuotas referenciadas en dólares:** la deuda se expresa en dólares y se cobra **solo en pesos**, al dólar oficial
  comprador del momento del cobro.

> **Condición previa (C-00).** Este documento no afirma que la segunda modalidad esté permitida ni prohibida. Mientras
> el asesor legal no lo confirme y no entregue la redacción del contrato y del pagaré, no se habilita.

## Resumen: lo que hay que aprobar

| # | Tema | Recomendación | Aprueba |
|---|---|---|---|
| C-00 | Viabilidad legal | Dictamen y textos antes de desarrollar la habilitación | Asesor legal |
| C-01 | Cotización de cobro | Oficial comprador vigente al registrar; sin cotización vigente no se cobra; sin fecha anterior | Propietario |
| C-02 | Origen del crédito | Convertir una sola vez el monto financiado al confirmar y armar el plan en dólares con las fórmulas de hoy | Propietario y contador |
| C-03 | Pagos parciales | Admitirlos, acreditando dólares a la cotización del cobro | Propietario y asesor |
| C-04 | Imputación | Igual que hoy: primero punitorio, después la cuota | Propietario |
| C-05 | Adelanto de cuotas | Igual que hoy: la última cuota completa, sin quita | Propietario |
| C-06 | Cancelación anticipada | No agregarla en esta fase | Propietario y asesor |
| C-07 | Punitorios | En dólares sobre el saldo en dólares, cobrados al dólar del día | Asesor y contador |
| C-08 | Mora y alertas | Días de atraso sin cambios; los umbrales por monto comparan el equivalente del día | Propietario |
| C-09 | Refinanciación y acuerdos | En la primera versión, no admitir acuerdos sobre créditos en dólares | Propietario y asesor |
| C-10 | Cupo | La deuda en dólares consume cupo al dólar del día | Propietario |
| C-11 | Reversos y devoluciones | Mantener las reglas de hoy: sin reverso; no anular ventas con cuotas cobradas | Propietario y contador |
| C-12 | Documentos | Dólares como deuda, equivalente en pesos indicativo y fechado | Asesor legal |
| C-13 | Diferencias de cambio | Definición del contador **antes** de cobrar la primera cuota | Contador |
| C-14 | Reportes | Deuda en dólares separada de la deuda en pesos; lo cobrado, en pesos históricos | Propietario y contador |
| C-15 | Habilitación | Apagada; la activa un SuperAdmin; permiso aparte para elegirla en una venta | Propietario |

Las recomendaciones priorizan reutilizar la lógica actual y no crear reglas financieras nuevas.

## Cómo se apoya en lo que ya existe

Se reutilizan sin cambiar sus fórmulas: el cálculo del plan (sistema francés y cuotas sin recargo), la regla de que la
última cuota absorbe el residuo, la imputación del cobro, el adelanto de la última cuota, el cálculo de punitorios y
el registro de cada cobro (`PagoCuota`) y de caja.

La idea es que esos cálculos trabajen sobre una **unidad de cuenta** (pesos o dólares) y que la conversión ocurra solo
en dos momentos: al **otorgar** el crédito y al **cobrar**.

**Riesgo principal.** Hoy los importes de cuotas y saldos se leen como pesos en **37 archivos** (cupo, mora, cobranza,
reportes, contratos, recibos). Si esas mismas columnas guardaran dólares, cualquier lugar sin adaptar mostraría o
cobraría dólares como si fueran pesos. Por eso se recomienda:

- agregar al crédito la **modalidad** (por defecto, pesos fijos) y columnas **separadas** en dólares para cuotas,
  cobros y punitorios, que son la verdad en los créditos referenciados;
- hacer que **todo** lector de deuda pida el «exigible en pesos» a un único servicio, que para pesos fijos devuelve
  exactamente lo de hoy;
- una prueba de arquitectura que impida leer esas columnas por fuera, y otra que demuestre que un crédito en pesos da
  los mismos resultados antes y después.

## Decisiones, una por una

### C-00 — ¿Se puede pactar?
- **Hoy:** todos los créditos son en pesos.
- **Cambia:** habría deuda referenciada en dólares con consumidores, pagadera en pesos.
- **Alternativas:** (a) permitido con una redacción determinada; (b) permitido solo para algunos clientes u
  operaciones; (c) no permitido: no se implementa la segunda modalidad.
- **Recomendación:** pedir el dictamen primero, incluyendo obligaciones en moneda extranjera, cláusulas de
  actualización, defensa del consumidor (información del costo financiero total) y pagaré. Un cambio posterior en los
  textos obliga a rehacer documentos ya firmados.
- **Aprueba:** asesor legal.

### C-01 — Cotización de cobro
- **Hoy:** se cobra el saldo en pesos de la cuota más el punitorio aplicado. La fecha del cobro la fija el servidor.
- **Cambia:** el importe en pesos de una cuota en dólares depende del día.
- **Alternativas:** fin de semana o feriado: (a) última publicada si sigue vigente (hoy, 96 horas); (b) no cobrar. Sin
  cotización vigente: (a) bloquear; (b) cobrar con aceptación expresa de un SuperAdmin. Vista previa: (a) informativa;
  (b) fija el valor por unos minutos.
- **Recomendación:** oficial comprador vigente al **registrar**; fines de semana con la última publicada mientras esté
  vigente; sin cotización vigente, **bloquear** ese cobro; la vista previa muestra la cotización y, si cambió al
  confirmar, se vuelve a mostrar (igual que la confirmación de ventas pendientes); sin cobros con fecha anterior, como
  hoy. Cada cobro guarda cotización, pesos y dólares acreditados.
- **Aprueba:** propietario.

### C-02 — Origen del crédito
- **Hoy:** el plan se calcula en pesos sobre el monto financiado (total menos anticipo, con interés, gastos y recargo
  según la configuración) y la última cuota absorbe el residuo.
- **Cambia:** hay que definir cuándo y cómo ese plan pasa a dólares.
- **Alternativas:** (a) calcular todo en pesos como hoy y convertir cada cuota al confirmar; (b) convertir primero el
  monto financiado y calcular el plan en dólares.
- **Recomendación:** (b) con las **mismas fórmulas**: se convierte una sola vez el monto financiado, al confirmar la
  venta y con la cotización aplicada en ese momento, y el motor actual arma el plan en dólares con 2 decimales y el
  residuo en la última cuota. El anticipo y lo cobrado al contado quedan en pesos. Así la suma de las cuotas coincide
  exactamente con la deuda y no se acumulan redondeos. La alternativa (a) obliga a redondear cada cuota por separado.
- **Aprueba:** propietario; contador para el tratamiento del interés y de los gastos expresados en dólares.

### C-03 — Pagos parciales
- **Hoy:** se admiten; no se puede pagar de más; hasta $0,01 de diferencia se considera saldo completo.
- **Cambia:** un parcial en pesos cancela una cantidad de dólares que depende del día.
- **Alternativas:** (A) admitirlos: dólares acreditados = pesos ÷ cotización del cobro; (B) no admitirlos.
- **Recomendación:** (A), para no quitar una función vigente. Dólares acreditados redondeados a 2 decimales hacia
  abajo; tolerancia de US$ 0,01; si al pagar el saldo completo la conversión deja un resto menor a la tolerancia, se
  cobra el saldo exacto del servidor, como hoy. El recibo muestra pesos, cotización y dólares.
- **Aprueba:** propietario y asesor (información al cliente).

### C-04 — Imputación
- **Hoy:** primero el punitorio aplicado pendiente y después la cuota; lo que sobra se rechaza. No separa interés de
  capital al cobrar.
- **Cambia:** nada en el orden.
- **Alternativas:** mantenerlo o definir un orden entre interés y capital.
- **Recomendación:** mantenerlo, calculando en dólares y convirtiendo el total una sola vez.
- **Aprueba:** propietario.

### C-05 — Anticipo y adelanto de cuotas
- **Hoy:** se puede adelantar solo la **última** cuota pendiente, completa y sin descuento.
- **Cambia:** su valor en pesos es el del día.
- **Alternativas:** igual que hoy, o con alguna quita.
- **Recomendación:** igual que hoy. El anticipo de la venta se cobra en pesos antes de calcular la deuda (C-02).
- **Aprueba:** propietario.

### C-06 — Cancelación anticipada
- **Hoy:** **no existe** como operación con quita.
- **Cambia:** quien quiera liberarse de la deuda en dólares va a pedirla.
- **Alternativas:** (a) no incorporarla (se paga cuota por cuota o adelantando la última); (b) cobro del total sin
  quita en una operación; (c) con quita de intereses y una fórmula.
- **Recomendación:** (a) en esta fase. (b) y (c) son reglas financieras nuevas; el asesor debe confirmar si el
  consumidor tiene derecho a una quita.
- **Aprueba:** propietario y asesor.

### C-07 — Punitorios
- **Hoy:** porcentaje por período configurable, con días de gracia y prorrateo diario, sobre el saldo vencido; se
  **aplican** a la cuota y quedan registrados con su base y su desglose. No hay estimaciones en las alertas.
- **Cambia:** la base está en dólares.
- **Alternativas:** (A) se calculan en dólares sobre el saldo en dólares y se cobran al dólar del día; (B) al
  aplicarlos se convierten a pesos y quedan fijos.
- **Recomendación:** (A) con el mismo calculador: una sola moneda por crédito y ninguna mezcla al imputar. **Alerta:**
  el recargo en pesos sube además con el dólar; la tasa para créditos en dólares puede necesitar ser distinta. No se
  fija ninguna tasa sin el asesor y el contador.
- **Aprueba:** asesor legal y contador; el propietario fija la tasa.

### C-08 — Mora y alertas
- **Hoy:** la prioridad de cobranza sube por días de atraso **o** por monto vencido, con umbrales en pesos.
- **Cambia:** con la misma deuda en dólares, el monto en pesos puede cruzar un umbral solo porque subió el dólar.
- **Alternativas:** (a) comparar el equivalente en pesos del día; (b) comparar con el equivalente del origen; (c)
  umbrales propios en dólares.
- **Recomendación:** (a) para la prioridad, que es un orden de trabajo; los días de atraso no cambian. Los **bloqueos**
  por monto se evalúan solo si además hay atraso, para que un salto del dólar no bloquee a un cliente al día.
- **Aprueba:** propietario.

### C-09 — Refinanciación y acuerdos de pago
- **Hoy:** hay acuerdos con deuda original, mora, condonación, entrega inicial, cuotas propias y control de qué cuotas
  cubren.
- **Cambia:** habría que decidir en qué moneda queda el acuerdo.
- **Alternativas:** (a) el acuerdo sigue en dólares; (b) al firmarlo se convierte a pesos fijos; (c) en la primera
  versión no se admiten acuerdos sobre créditos en dólares.
- **Recomendación:** (c). Los acuerdos son la parte con más reglas propias; conviene incorporarlos después, con (a) o
  (b) ya dictaminada. Hasta entonces, el sistema lo informa y no deja crearlos.
- **Aprueba:** propietario y asesor.

### C-10 — Cupo y aptitud
- **Hoy:** el cupo disponible descuenta el saldo vigente en pesos; los límites son por puntaje, en pesos.
- **Cambia:** el consumo en pesos de una deuda en dólares varía.
- **Alternativas:** (a) al dólar del día; (b) al de origen.
- **Recomendación:** (a): refleja lo que el cliente debe hoy. Efecto a aceptar: el disponible puede bajar sin que el
  cliente compre nada, y quedar en cero. No cancela ni modifica créditos ya otorgados. Para la relación cuota/ingreso,
  la cuota al dólar del día del otorgamiento.
- **Aprueba:** propietario.

### C-11 — Anulaciones, reversos y devoluciones
- **Hoy:** **no hay reverso de cobros**, y no se puede cancelar una venta cuyo crédito tiene pagos aplicados.
- **Cambia:** nada, si no se agregan operaciones nuevas.
- **Alternativas:** (a) mantener; (b) crear un reverso que devuelva pesos a la cotización del cobro original; (c) a la
  del día.
- **Recomendación:** (a). Si más adelante se crea el reverso, (b): deshace exactamente lo ocurrido. Las devoluciones
  siguen en pesos con los importes originales (D-14); el caso de devolver una venta financiada en dólares con cuotas
  ya cobradas debe definirlo el contador antes de habilitarlo y, hasta entonces, el sistema lo rechaza.
- **Aprueba:** propietario y contador.

### C-12 — Documentos
- **Hoy:** contrato, pagaré y recibo en pesos, desde plantillas configurables.
- **Cambia:** deben decir qué se debe y cómo se paga.
- **Alternativas:** mostrar solo dólares, o dólares con el equivalente en pesos del día.
- **Recomendación:** plantillas separadas para esta modalidad: la deuda y las cuotas en dólares, la cláusula de pago en
  pesos con la cotización y la fuente, y un equivalente **indicativo** con fecha. El recibo: pesos cobrados, cotización
  y dólares cancelados. Si la cotización cambia entre generar el contrato y confirmar la venta, se regenera. El texto
  lo aprueba el asesor; no se reutiliza la plantilla en pesos.
- **Aprueba:** asesor legal.

### C-13 — Diferencias de cambio e impuestos
- **Hoy:** la venta se factura en pesos; el tratamiento fiscal vigente es CriterioFiscalV2.
- **Cambia:** lo cobrado en pesos va a diferir del total facturado en pesos.
- **Alternativas:** según el contador: sin comprobante adicional, o notas de débito o crédito por la diferencia, con su
  IVA y su momento.
- **Recomendación:** **no suponer ninguna**. El sistema debe guardar desde el primer día cotización de origen, de cada
  cobro y la diferencia, para poder aplicar el criterio que se defina. No se modifica ninguna regla fiscal sin
  aprobación. Es **bloqueante** para habilitar.
- **Aprueba:** contador.

### C-14 — Reportes
- **Hoy:** deuda, mora y cobranzas en pesos.
- **Cambia:** sumar deuda en dólares con deuda en pesos mezcla un valor fijo con uno que varía.
- **Alternativas:** un total único al dólar del día, o dos columnas.
- **Recomendación:** separar: pesos fijos, dólares y equivalente del día con su cotización a la vista. Lo cobrado,
  siempre en los pesos históricos, sin revalorizar.
- **Aprueba:** propietario y contador.

### C-15 — Alta y habilitación
- **Hoy:** quien puede configurar un crédito elige entre los planes habilitados.
- **Cambia:** elegir dólares traslada un riesgo al cliente.
- **Alternativas:** cualquier vendedor; o un permiso aparte; limitar por cliente o por plan.
- **Recomendación:** apagada por defecto; la habilita un SuperAdmin; permiso propio para elegirla; por plan; aceptación
  expresa del cliente registrada y visible en el contrato. Desactivar la dolarización de precios **no** modifica los
  créditos ya otorgados, y la modalidad de un crédito no se puede cambiar.
- **Aprueba:** propietario; el asesor define la forma de la aceptación.

## Orden de trabajo propuesto

Se implementa primero lo neutral (ver [fase-4-diseno.md](fase-4-diseno.md) §6); lo demás espera C-00 y C-13.

| Etapa | Contenido | Condición de salida |
|---|---|---|
| 4.1 | Modalidad en el crédito, columnas en dólares, servicio único de «exigible en pesos» y adaptación de los lectores | Los créditos en pesos dan resultados idénticos; ningún cambio visible |
| 4.2 | Otorgamiento en dólares (solo laboratorio): plan, anticipo y documentos | Contrato y pagaré aprobados por el asesor |
| 4.3 | Cobros: vista previa, parciales, adelanto, caja y recibo | Concurrencia probada en SQL Server |
| 4.4 | Punitorios, mora, cupo, reportes y bloqueos de lo no admitido | Revisión independiente |
| 4.5 | Habilitación | C-13 resuelta y aprobación expresa |

**Pruebas imprescindibles:** equivalencia de la modalidad en pesos; suma de cuotas igual a la deuda; cobro total y
parciales sin restos; cotización que cambia entre la vista previa y la confirmación; doble envío; dos cobros
simultáneos; dólar en alza y en baja; sin cotización vigente; y que ningún importe en dólares pueda mostrarse o
cobrarse como pesos.
