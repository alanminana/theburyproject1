# Venta pactada en USD con factura en pesos: decisiones necesarias

Fecha: 2026-12-04 · Rama `task/dolarizacion-fase48-20261203` · **Nada de esto estaba implementado a esa fecha**; se
implementó después en la fase 4.9 ([fase-4-9-venta-comercial-usd.md](fase-4-9-venta-comercial-usd.md)) y sigue cerrado por VP-05. Es la lista de decisiones que hacen
falta antes de construirlo, con alternativas y una recomendación por punto. Amplía el punto 5 de «Cierre de la fase» de
[fase-4-8-multimoneda.md](fase-4-8-multimoneda.md).

No se inventan tasas ni criterios fiscales: donde la decisión es contable, fiscal o legal, la recomendación es solo técnica (qué deja el
sistema más simple y auditable) y la decisión queda del contador o del asesor legal.

## Qué existía el 2026-12-04 y qué no

| Pieza | Estado |
|---|---|
| Moneda **comercial** de la venta | No existe: toda venta se pacta en pesos. La venta guarda solo una trazabilidad informativa (`CotizacionAplicada`, `PrecioUnitarioUsd`) |
| Cobro en **dólares billete** al confirmar | **Existe** (esta ronda): se elige la moneda antes de confirmar y la recepción va en la misma transacción que la confirmación |
| Cotización del cobro | Oficial comprador vigente, validada al confirmar (si cambió, se rechaza y se vuelve a mostrar) |
| Créditos en USD | Existen (fase 4), con cobranza en pesos a la cotización del día o en billetes |
| Factura | Siempre en pesos |
| Devoluciones y notas de crédito | En pesos (D-14) |

La diferencia entre «cobrar en dólares» (ya resuelto) y «pactar en dólares» (este documento): al pactar en USD, **el importe que debe el
cliente está fijado en dólares** y los pesos son un equivalente que cambia con la cotización. Mientras la venta se cobre entera en el
mismo momento en que se confirma y se factura, las dos cosas coinciden y no hay diferencia de cambio.

## Decisiones

### VP-01. Alcance de la primera versión — decide el propietario

| Alternativa | Qué implica |
|---|---|
| **(a) Solo contado al confirmar** (recomendada) | Venta pactada en USD que se cobra completa (billetes, pesos o mezcla) al confirmar y se factura en el mismo paso. Pacto, factura y cobro usan la misma cotización: **no hay diferencia de cambio**. Reutiliza el cobro al confirmar de esta ronda |
| (b) Contado + financiación con crédito en USD | Además de (a), el saldo financiado se convierte en un crédito en USD (fase 4). La diferencia de cambio queda en las cuotas, donde ya está resuelta la cobranza a la cotización del día |
| (c) Todo, incluido cuenta corriente y cheques | Saldos en USD cobrados en fechas posteriores: diferencia de cambio en cada cobro (C-13 obligatorio antes de empezar) |

**Recomendación:** (a), y (b) como segunda etapa. (c) no hasta resolver C-13.

### VP-02. Qué se guarda en la venta — técnica (recomendación del equipo)

| Alternativa | Qué implica |
|---|---|
| **(a) Columnas en la venta** (recomendada) | `MonedaComercial` (ARS/USD), `TotalPactadoUsd` y la cotización pactada (id, valor, fuente y fecha). Inmutables desde la confirmación |
| (b) Entidad aparte de «pacto en moneda» | Más flexible (varios pactos por venta) pero ninguna regla actual lo necesita |

Las ventas existentes quedan con `MonedaComercial = ARS`; no se recalcula ningún histórico.

### VP-03. Cómo se calcula el total en USD — decide el propietario

| Alternativa | Qué implica |
|---|---|
| **(a) Pesos ÷ cotización pactada** (recomendada) | El asistente calcula como hoy en pesos (precios, descuentos con su permiso, recargos por medio de pago, envío, armado) y el total en USD es el equivalente a la cotización pactada. No cambia ninguna regla de precios existente |
| (b) Precio de lista en USD por producto | Usa `PrecioVentaUsd` de los productos dolarizados; los no dolarizados se convierten. Hay que reescribir descuentos, recargos y envío en USD, y convivir con dos listas |

**Recomendación:** (a). Si después se quiere precio de lista en USD, se agrega sin cambiar lo que ya se guardó.

### VP-04. Qué cotización fija el pacto — decide el propietario (con el contador)

| Alternativa | Qué implica |
|---|---|
| **(a) La misma que usa todo el sistema: oficial comprador vigente al confirmar** (recomendada) | Ya aprobada para el resto de la dolarización; se valida al confirmar (si cambió, se rechaza y se vuelve a mostrar, como el cobro de esta ronda) |
| (b) Oficial vendedor | Otra fuente para un solo caso; tendría que aprobarla el propietario |
| (c) Cotización acordada a mano con el cliente | Requiere permiso, motivo y auditoría, y se aleja de una fuente verificable |

La cotización se fija **al confirmar**, no al crear el borrador: un borrador guardado días antes no conserva una cotización vieja.

### VP-05. Con qué cotización se emite la factura en pesos — **decide el contador** (C-13, D48-03)

| Alternativa | Qué implica |
|---|---|
| (a) La cotización pactada | Factura = pacto; con el alcance VP-01 (a) es también la del día de emisión, porque se confirma y factura en un paso |
| (b) La cotización del día de emisión según el criterio fiscal que indique el contador | Si la factura se emite otro día, hay diferencia entre lo pactado y lo facturado |

**Recomendación técnica:** con VP-01 (a), confirmar y facturar en el mismo paso, de modo que (a) y (b) den el mismo número. Igual se guarda
la cotización de la factura aparte de la pactada, para no depender de que coincidan.

### VP-06. Cobro y diferencia de cambio — **decide el contador** (C-13)

Con VP-01 (a) no hay diferencia: se cobra al confirmar, a la misma cotización. Para cualquier saldo que se cobre después (VP-01 (b) o (c)):

| Alternativa | Qué implica |
|---|---|
| (a) El saldo se convierte en crédito en USD | La cobranza ya está resuelta (cotización del día); la diferencia queda dentro del crédito |
| (b) Saldo en USD en cuenta corriente | Cada cobro en pesos genera una diferencia de cambio: su tratamiento contable es C-13 |

**Recomendación:** (a); (b) solo después de C-13.

### VP-07. Devoluciones y notas de crédito — **decide el contador** (con el propietario)

| Alternativa | Qué implica |
|---|---|
| **(a) En pesos, a la cotización de la factura** (recomendada técnicamente) | La nota de crédito refleja la factura (simetría fiscal) y sigue D-14. Si el cliente pagó en billetes, se le devuelven pesos: igual que la política de cancelación aplicada en la 4.8, pendiente de confirmar |
| (b) En USD billete | Requiere egreso de dólares con su propio control y una decisión de qué cotización lleva la nota de crédito |
| (c) En pesos a la cotización del día de la devolución | La nota de crédito ya no refleja la factura: diferencia de cambio en la devolución |

### VP-08. Reportes — técnica (recomendación del equipo)

- Ventas con su **moneda comercial**: totales separados por moneda (nunca sumar USD con pesos) y el equivalente en pesos a la cotización
  pactada de cada venta.
- Reporte de IVA y documentos fiscales: **siempre en pesos**, con la cotización de la factura.
- La moneda de visualización sigue siendo solo eso: no cambia la moneda comercial ni la cobrada.

### VP-09. Créditos personales — decide el propietario

Una venta pactada en USD con financiación (VP-01 (b)) genera un **crédito en USD** (fase 4) por el saldo. No se crea un tercer tipo de
financiación. Hasta que se apruebe (b), el asistente no ofrece financiar una venta pactada en USD.

### VP-10. Atomicidad — ya resuelta por esta ronda

Confirmar, cobrar en dólares billete y facturar en un solo paso ya existe (cobro con moneda elegida antes de confirmar; recepción en la
misma transacción). La venta pactada en USD lo reutiliza; no se agrega otro flujo de cobro.

## Qué haría falta construir (con las recomendaciones aceptadas)

1. Migración aditiva: columnas de VP-02 en la venta (ventas existentes = ARS).
2. Asistente: selector de moneda comercial, total en USD y cotización pactada visibles; la moneda comercial USD exige cobro al confirmar
   (VP-01 (a)) y confirmar con facturación en el mismo paso.
3. Validación en el servidor: cotización vigente al confirmar, total en USD recalculado, cobro completo.
4. Factura en pesos con la cotización guardada aparte (VP-05).
5. Reportes por moneda comercial (VP-08).
6. Pruebas de servicio, concurrencia con SQL Server y recorrido en el navegador en las tres resoluciones.

## Resumen de quién decide

| Decisión | Quién | Recomendación |
|---|---|---|
| VP-01 alcance | Propietario | Solo contado al confirmar; luego crédito en USD |
| VP-02 datos | Equipo | Columnas en la venta |
| VP-03 cálculo del total | Propietario | Pesos ÷ cotización pactada |
| VP-04 cotización del pacto | Propietario + contador | Oficial comprador vigente al confirmar |
| VP-05 cotización de la factura | **Contador** | Confirmar y facturar en un paso; guardar la cotización de la factura aparte |
| VP-06 diferencia de cambio | **Contador** (C-13) | Saldos como crédito en USD |
| VP-07 devoluciones | **Contador** + propietario | En pesos a la cotización de la factura |
| VP-08 reportes | Equipo | Totales separados por moneda; fiscal en pesos |
| VP-09 créditos | Propietario | Reutilizar el crédito en USD |
| VP-10 atomicidad | — | Ya resuelta |

Habilitar la operación en dólares fuera del laboratorio sigue sujeto a **C-00** (asesor legal).
