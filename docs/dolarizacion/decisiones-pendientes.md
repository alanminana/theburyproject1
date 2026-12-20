# Dolarización — decisiones

D-01 a D-14 fueron **aprobadas por el propietario el 2026-11-28**. C-01 a C-12 y C-14/C-15 fueron **seleccionadas el 2026-12-02** (ver abajo). C-13 quedó seleccionada el 2026-12-03 (opción B: registro, reporte y vinculación
manual; ver «Fase 4.7»); su tratamiento fiscal y contable (notas, IVA, asientos) sigue con el contador. **C-00 sigue pendiente** del asesor legal.

## Tanda de permisos de dólares (2026-12-19)

Aprobadas por el propietario: D-1 (permisos nuevos `caja.dolares` y `ventas.pactardolares` solo para SuperAdmin; la visualización usa el permiso
de consulta de cada módulo), D-2 (`moneda.activate`/`moneda.revalue` y `configuracion.update` reemplazan los chequeos de rol de D-13 y C-15;
C-01 sigue con SuperAdmin), D-3 (sin migración; columnas `InstalacionDolares*` como historial), D-4 (cotizaciones visibles para todo usuario
autenticado), D-5 (equivalentes con el oficial comprador efectivo; con catálogo dolarizado, la cotización aplicada) y D-6 (tolerancia de arqueo
separada por moneda, ambas en 0,01). Se mantienen todas las restricciones fiscales, contables y legales pendientes y no cambia ninguna fórmula
monetaria. Detalle: [permisos-y-configuracion.md](permisos-y-configuracion.md).

## Confirmado por el propietario el 2026-12-14

No se vuelve a consultar. La dolarización sigue desactivada.

| # | Decisión | Estado en el código |
|---|---|---|
| 1 | Se paga en pesos y en dólares | Implementado |
| 2 | Cotización del día del pago, dólar oficial comprador (C-01) | Implementado |
| 3 | Vuelto siempre en pesos (D48-02) | Implementado |
| 4 | Pagos mixtos permitidos. Reemplaza a D49-04 | Implementado en la etapa 2: «Pesos y dólares billete» al confirmar una venta (en pesos o en dólares) y en el anticipo de un crédito en dólares (`CajaDolares`, `PactoVentaUsd`) |
| 5 | Devolución en la moneda pagada. Reemplaza a D-14 para lo pagado en dólares | Implementado en la etapa 2: lo cobrado en dólares billete se devuelve en dólares por la caja en dólares y el resto en pesos; la nota de crédito queda en pesos (`DevolucionService`, `ReembolsoDolares`) |
| 6 | Punitorios sobre el equivalente en pesos (C-07) | Implementado: mismo importe con la misma tasa |
| 7 | No se refinancian deudas (C-09) | Implementado para créditos en dólares |
| 8 | No se descuentan intereses por pago anticipado (C-05) | Implementado |

La nota de crédito de una devolución queda en pesos (los importes de la venta); los dólares devueltos se valúan a la cotización con la que se cobraron.
Siguen abiertas C-00, C-12 (textos definitivos), el tratamiento fiscal de C-13, VP-05 y VP-06. Detalle de la etapa 2: [etapa-2.md](etapa-2.md).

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

> **A10 (2026-12-09):** la activación ya no depende solo del laboratorio: requiere la autorización explícita de la instalación por un SuperAdmin (cerrada por defecto). Las decisiones fiscales, contables y legales que siguen abiertas (C-00, C-12, C-13, VP-05, VP-06, VP-07) están registradas en código y cerradas fuera del laboratorio. Ver [activacion-comercial-a10.md](activacion-comercial-a10.md) §3 y §8.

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

## Créditos referenciados en dólares — decisiones seleccionadas el 2026-12-02 (propietario + ChatGPT)

Diseño técnico definitivo: [fase-4-diseno.md](fase-4-diseno.md). Consumidores: [fase-4-consumidores.md](fase-4-consumidores.md).

| # | Decisión seleccionada | Estado | Aprobación profesional pendiente |
|---|---|---|---|
| C-00 | Viabilidad legal | **PENDIENTE** (asesor legal). No se emiten contratos reales ni se comercializa | Asesor legal |
| C-01 | **B.** Oficial comprador vigente al registrar el cobro; fin de semana/feriado, última publicada vigente; vencida: SuperAdmin autoriza la última válida con motivo (queda registrado); sin cotización nunca: bloquea; si cambia entre vista previa y confirmación, se pide aceptar de nuevo | Seleccionada | — |
| C-02 | **B.** Convertir el financiado a USD una sola vez al confirmar y armar el plan en USD con las fórmulas actuales; anticipo en pesos | Seleccionada | Contador: intereses y gastos |
| C-03 | **A.** Pagos parciales; saldo se cobra a la cotización del próximo pago; sin pérdidas ni residuos artificiales | Seleccionada | — |
| C-04 | **A.** Punitorios y luego saldo de la cuota; sin reglas nuevas | Seleccionada | — |
| C-05 | **A.** Adelanto de la última cuota pendiente, completa y sin quita; pesos con la cotización del cobro | Seleccionada | — |
| C-06 | **A.** Sin cancelación anticipada en esta fase | Seleccionada | Asesor: derechos del consumidor |
| C-07 | **A.** Punitorio en USD sobre saldo vencido en USD, cobrado en pesos; calculador actual; **sin tasa nueva** | Seleccionada | Asesor/contador: tasa y cláusula (no se asume la tasa de pesos). **4.4:** soporte técnico listo (`PunitorioDolares`, bandera `TasaAprobada = false`); distingue «inexistente» (0) de «no calculable todavía» (desconocido); no se habilita ni se inventa tasa |
| C-08 | **A.** Días de atraso sin cambios; umbrales con equivalente en pesos del día; sin bloqueos por variación cambiaria en clientes al día | Seleccionada | Implementada en 4.4: la mora se decide por días y saldo en USD; el equivalente solo compara umbrales (probado: un cliente al día no entra en mora aunque el dólar suba) |
| C-09 | **C.** Sin acuerdos ni refinanciaciones sobre créditos en dólares (se informa); acuerdos en pesos intactos | Seleccionada | Asesor |
| C-10 | **A.** Cupo consumido por el equivalente en pesos actual; no se tocan créditos otorgados | Seleccionada | — |
| C-11 | **A.** Sin reversos; ventas con cuotas cobradas no se anulan; importes históricos conservados; sin devoluciones de operaciones en USD con cobros hasta criterio contable. **Revisada en 4.3:** se conservan las restricciones existentes (devoluciones vivas, anticipo cobrado, pagos aplicados, cuotas parciales) y se hacen valer también sobre los cobros en dólares; un crédito en dólares otorgado **sin cobros** se puede cancelar como uno en pesos (no hay nada que revertir en dólares). Un reverso de un cobro en dólares sigue rechazado hasta C-13. Ver [fase-4-3-cobranzas.md](fase-4-3-cobranzas.md) §4 | Seleccionada | Contador |
| C-12 | Contratos/pagarés: deuda en USD + equivalente informativo + cotización y fecha; recibos: pesos cobrados, cotización, USD cancelados | Seleccionada (estructura) | **Asesor: cláusulas y plantillas definitivas** **4.5:** soporte técnico listo (contexto y vista previa de PRUEBA solo en el laboratorio, con leyenda); emisión definitiva bloqueada hasta los textos del asesor |
| C-13 | Diferencias de cambio | **PENDIENTE** (contador). Solo se registran los datos (cotización de origen y de cada cobro, pesos, USD, diferencia); sin tratamiento fiscal, IVA, notas ni asientos | Contador |
| C-14 | **A.** Reportes separados: deuda en pesos, deuda en USD, equivalente actual con cotización, cobros históricos en pesos | Seleccionada | Implementada en 4.4 (dashboard, cobranza mensual, créditos por estado, clientes y listados; los cobros históricos son los pesos efectivamente cobrados) |
| C-15 | **A.** Desactivados por defecto; solo SuperAdmin habilita; permiso específico; por plan; aceptación expresa del cliente; modalidad inmutable; desactivar dolarización de precios no altera créditos existentes | Seleccionada | Asesor: forma de la aceptación **Implementada en 4.5:** permiso `creditos.otorgardolarizado`, habilitación global y por plan solo SuperAdmin, auditadas; otorgar ≠ cobrar |

**Criterio de redondeo de pagos fraccionados (aprobado técnicamente el 2026-12-02, sujeto a validación contable):** a igual cotización, la suma de
varios pagos es exactamente igual al pago único; con cotizaciones distintas cada corrida se redondea por separado y no se modifican
importes históricos. Aprobado técnicamente: no se cobra el sobrante de un pago parcial; se rechazan pagos inferiores a US$ 0,01; redondeo
acumulativo para pagos a igual cotización; sin recalcular importes históricos. Detalle en [fase-4-diseno.md](fase-4-diseno.md) §3.1.

**Bloqueantes reales para habilitar fuera del laboratorio:** C-00 y C-13. Hasta entonces la compuerta queda cableada
en código a «solo laboratorio».

**4.6 (2026-12-02):** validación integral y cierre técnico del laboratorio ([fase-4-6-validacion-integral.md](fase-4-6-validacion-integral.md), informe en
[fase-4-informe-final.md](fase-4-informe-final.md)). C-12 en el laboratorio: un crédito en dólares se confirma **sin** contrato ni pagaré (compuerta real abierta),
con vista previa de prueba; fuera del laboratorio sigue rechazado. Pendientes sin cambios: C-00, C-07, C-12 (textos) y C-13. El cierre técnico no autoriza uso comercial.

**Antes del congelamiento (2026-12-03):** prueba concurrente cobro en dólares vs. cierre de caja en SQL Server (arnés aislado); `I4` documentada como excepción
conocida; contraseñas del laboratorio retiradas de la documentación y rotadas; defectos preexistentes P-1 a P-6 registrados en
[fase-4-excepciones-y-defectos-preexistentes.md](fase-4-excepciones-y-defectos-preexistentes.md). Sin cambios de alcance funcional ni de código de producción.

Cuestionario original: [fase-4-cuestionario.md](fase-4-cuestionario.md). Propuesta: [fase-4-propuesta.md](fase-4-propuesta.md).

## Fase 4.7 — decisiones comerciales aprobadas (2026-12-03, propietario: «todas las recomendadas»)

| Tema | Decisión aplicada | Implementación |
|---|---|---|
| Tasas | Independientes por moneda y plan, misma fórmula; sin tasa en dólares el plan no otorga en dólares | `ConfiguracionCreditoPersonalCuota.TasaMensualUsd` |
| Gastos administrativos | Por moneda y plan; financiados = conversión única a la cotización de origen, componente aparte | `GastosAdministrativosDolares`, `FinanciarGastosDolares`, `Cuota.MontoGastosUsd` |
| C-07 punitorios | Aprobada: motor existente, tasa propia en dólares **cargada por un usuario** (no hay predeterminada), saldo vencido en US$, cobro en pesos, punitorio antes que la cuota | `ConfiguracionPunitorio.Moneda` |
| Medios de pago | Recargo/descuento del medio sobre el equivalente en pesos; deuda, ajuste y cobrado por separado | `PagoCuota.ImporteAjusteMedioPago`, `ImporteCobrado` |
| C-13 | **Opción B**: registrar diferencias de cambio (cobro vs. origen) de la parte de cuota, con reporte y vinculación manual de comprobantes; sin emisión fiscal ni IVA | `PagoCuota.DiferenciaCambio`, Reportes → Diferencias de cambio |
| C-12 | Soporte de plantillas con todos los datos del crédito y de cada cobro, **solo como documento de prueba**; sin cláusulas definitivas | contexto `credito.*` y `cobrosDolares` |

**Siguen pendientes:** C-00 (viabilidad legal) y los textos legales definitivos de C-12 (asesor). El **tratamiento fiscal y contable** de las diferencias de cambio
(C-13: notas, IVA, asientos) no está definido: el ERP solo registra el dato y permite vincular comprobantes emitidos por fuera. Detalle:
[fase-4-7-complementos-financieros.md](fase-4-7-complementos-financieros.md).
