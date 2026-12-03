# Fase 4.7 — Complementos financieros de los créditos en dólares

Rama `task/dolarizacion-fase47-20261203`, creada desde `b629101e` (la fase 4 validada queda intacta en `task/dolarizacion-fase4-20261202`). Sin PR, sin fusionar,
sin migrar bases reales. Todo lo nuevo sigue restringido al laboratorio: la compuerta de créditos en dólares solo abre en Development contra una base de
laboratorio de LocalDB.

**Decisiones aplicadas** (aprobadas por el propietario el 2026-12-03, «todas las decisiones comerciales recomendadas»): C-07 (punitorio en dólares con tasa propia),
C-13 opción B (registrar diferencias de cambio), gastos y tasas por moneda y plan, recargos y descuentos del medio en cobranzas en dólares, soporte de plantillas
(C-12) como documento de prueba. **No se inventó ninguna tasa, gasto ni criterio fiscal**: todos los valores los carga un usuario autorizado; sin valor cargado,
la funcionalidad no opera (no otorga en dólares, no calcula punitorio, no hay gastos).

## 1. Laboratorio propio

| Dato | Valor |
|---|---|
| Base | `TheBuryDolar_f47` (LocalDB), restaurada del respaldo congelado de la fase 4 (`TheBuryDolar_f4_congelado_b629101e.bak`) |
| Marcador | `.laboratorio-dolarizacion` del worktree `D:\git\theburyproject1-dolarizacion-f47` con `TheBuryDolar_f47` |
| Guardas | `LaboratorioGuard.BasesConocidas` y `BasesLaboratorioDolares` incluyen la base 4.7; el guarda de DDL cubre la migración nueva |
| App | `http://localhost:5246` (la de la fase 4 sigue en `:5245` con su base) — script `C:\Users\c0sm3\lab-f4-backups\reiniciar-lab-f47.ps1` |

## 2. Migración `Credito_Dolarizacion_Fase47_Complementos` (aditiva)

| Tabla | Cambio |
|---|---|
| `ConfiguracionCreditoPersonalCuotas` | `TasaMensualUsd` (null = sin configurar), `GastosAdministrativosDolares` (pesos), `FinanciarGastosDolares`; CHECK no negativos |
| `Creditos` | `GastosAdministrativosUsd` (gastos financiados, convertidos una vez) |
| `Cuotas` | `MontoGastosUsd`; `CK_Cuotas_Usd_Coherente` pasa a total = capital + interés + gastos (recreada) |
| `ConfiguracionesPunitorio` | `Moneda` (0 = pesos por defecto); índice único `(Moneda, VigenteDesde)` |
| `PunitoriosAplicados` | `Moneda` |
| `PagosCuota` | `PorcentajeAjusteMedioPago`, `ImporteAjusteMedioPago`, `ImporteCobrado`, `ImporteCuotaAOrigen`, `DiferenciaCambio`; CHECK cobrado = deuda + ajuste |
| `ComprobantesDiferenciaCambio` (nueva) | vinculación manual de comprobantes a un cobro |

Ninguna eliminación, renombre ni cambio de tipo. Las restricciones nuevas se crean con SQL diferido (mismo patrón que la fase 4). Probada en SQL Server real
(migración completa desde base vacía en el arnés y aplicada a `TheBuryDolar_f47`).

## 3. Funcionalidad

### 3.1 Tasas de financiación (por moneda y plan)
- Cada plan tiene una tasa en dólares propia (`TasaMensualUsd`), con la **misma fórmula** que la de pesos (recargo total del plan sobre el capital). La de pesos no cambia.
- Sin tasa en dólares el plan no otorga en dólares (mensaje explícito); nunca se toma la de pesos.
- La tasa la decide el servidor desde el plan (no el formulario). El crédito guarda la tasa aplicada (`TasaInteresAplicada`): cambiar el plan después no lo altera.
- Se configura en **Configuración → Créditos en dólares → Condiciones por plan** (solo SuperAdmin, con motivo; auditoría con valor anterior y nuevo).

### 3.2 Gastos administrativos
- Por plan, en pesos (`GastosAdministrativosDolares`). Si **se financian**, se convierten **una sola vez** a la cotización de origen al configurar el crédito
  (reconfigurar los recalcula, no los suma) y se reparten en centavos entre las cuotas como componente propio (`MontoGastosUsd`): no son capital ni generan interés.
  Si no se financian quedan **declarados**, igual que en los créditos en pesos.
- El desglose (capital, interés del plan, gastos y total) se muestra en la simulación antes de confirmar; la tabla de cuotas agrega la columna «Gastos» cuando corresponde.

### 3.3 Punitorios en dólares (C-07)
- El motor de siempre (`PunitorioService` + `IPunitorioCalculator`). Las configuraciones son **por moneda** (cadenas de versiones independientes, mismas reglas de
  vigencia, retroactividad y gracia). **No hay ninguna configuración en dólares predeterminada**: sin una versión en dólares el punitorio no se calcula.
- Se calcula sobre el saldo vencido en US$ y lo cobrado en US$; el importe aplicado queda en US$ (`PunitorioAplicado.Moneda`).
- Aplicar y anular un punitorio en dólares pasan por la compuerta (laboratorio). La configuración en dólares se carga en **Crédito personal → Punitorios por mora**
  (selector de moneda, solo en el laboratorio). El detalle de punitorio de la cuota muestra los importes en US$.

### 3.4 Cobro: punitorio primero, medio de pago y diferencia de cambio
Un cobro en dólares, en una transacción serializable (sin cambios en el orden de bloqueos ni en la idempotencia):

1. Convierte los pesos ingresados a la cotización del cobro y cancela **primero el punitorio aplicado** (US$) y **después la cuota** (C-04), en una sola corrida de redondeo.
2. Calcula el **recargo o descuento del medio** sobre el equivalente en pesos de lo cancelado (mismo porcentaje y regla que en pesos).
3. Registra por separado: deuda cancelada (`ImporteTotal`, con su parte de cuota y de punitorio en pesos y en US$), ajuste (`ImporteAjusteMedioPago`) y dinero
   cobrado (`ImporteCobrado` = deuda + ajuste, que es lo que entra a caja: base + recargo/descuento).
4. Registra la **diferencia de cambio** de la parte de cuota: pesos cobrados por la cuota − su valor a la cotización de origen. No incluye punitorios (nacen después
   del otorgamiento) ni ajustes.

La vista previa informa antes de confirmar: dólares a punitorio y a cuota, pesos aplicados, ajuste, total a cobrar y diferencia. El reintento idempotente devuelve el
desglose original.

### 3.5 Diferencias de cambio (C-13 opción B)
- **Reportes → Diferencias de cambio** (solo laboratorio): una fila por cobro con la parte de cuota a la cotización de origen separada en capital, interés y gastos
  (proporcional a la composición de la cuota, que es inmutable), y aparte la diferencia, el punitorio y el ajuste. Totales positivos, negativos y neto; subtotales
  por cliente, crédito y mes; filtros por período, cliente y crédito; exportación CSV.
- **Vinculación manual de comprobantes** (nota de débito, nota de crédito u otro: número, fecha, importe opcional, observaciones) y quita con motivo, auditadas.
  El ERP **no emite** notas fiscales, no aplica criterios de IVA y no modifica cobros ni facturas.

### 3.6 Documentación (C-12, solo prueba)
El contexto de plantillas de un crédito en dólares agrega capital, interés y gastos (financiados o declarados), tasa en dólares, plan con gastos por cuota, cotización
de origen, condiciones de pago (texto marcado «Texto de PRUEBA») y, por cobro, pesos aplicados, dólares a cuota y a punitorio, cotización, ajuste y total cobrado.
La vista previa del documento y el comprobante informativo de cada cobro siguen identificados como **documento de prueba**; no se agregó ninguna cláusula legal.

## 4. Permisos y auditoría (existentes)

| Acción | Permiso | Auditoría |
|---|---|---|
| Condiciones en dólares del plan | Rol SuperAdmin (servidor) + motivo | `creditos / CondicionesPlanDolares` con antes → después |
| Versión de punitorios en dólares | `configuracion.managepunitorio` (+ `retroactivepunitorio` si es retroactiva) | versionado append-only con motivo y usuario |
| Aplicar / anular punitorio | `cobranzas.applyfine` / `revertfine` | registro de la aplicación (usuario, motivo, snapshot) |
| Reporte de diferencias | `reportes.view` (CSV: `reportes.export`) | — |
| Vincular / quitar comprobante | `creditos.configure` | `creditos / ComprobanteDiferenciaCambio(Quitado)` |

## 5. Validación

### 5.1 Navegador (laboratorio `:5246`, SuperAdmin, compuerta real)

Datos sintéticos del laboratorio. Manipulaciones directas de datos, solo en `TheBuryDolar_f47` y documentadas: (a) baja lógica de una primera versión de punitorio en
dólares cargada con vigencia «hoy», para volver a cargarla por la interfaz con vigencia retroactiva al 01/09 (el versionado no admite una fecha anterior a otra
existente); (b) alta de la fila «Tarjeta de débito, 1 pago, +10 %» en `ConfiguracionPagoPlanes`, porque la pantalla de medios de pago no tiene formulario para el
ajuste general de un pago (el medio se creó por la interfaz). Cotización manual de prueba $ 2.100 (origen del crédito usado: $ 2.000).

| Paso | Resultado | Evidencia |
|---|---|---|
| Condiciones por plan | 3 cuotas: 5 % y $ 20.000 financiados; 6 cuotas: 8 % sin gastos; 12: sin configurar. Auditoría «antes → después» | Captura 01 |
| Punitorio en dólares | Versión 3 % cada 30 días, gracia 5, retroactiva al 01/09 (motivo y permiso); la de pesos sigue en 0 % | Captura 02 |
| Aplicar punitorio (CRE-202612-000004, cuota 2, 45 días) | Calculado US$ 0,17 = 4,32 × 3 % × 40/30 (gracia 5); aplicado; total cobrable US$ 4,49 | Captura 03 |
| Vista previa del cobro ($ 5.000, Tarjeta débito, a $ 2.100) | US$ 2,38 (0,17 punitorio + 2,21 cuota), $ 4.998 aplicados, recargo $ 499,80, total $ 5.497,80, diferencia $ 221 | Captura 04 |
| Cobro confirmado | Base: pesos punitorio 357 + cuota 4.641 = 4.998; cobrado 5.497,80; caja #10: monto 5.497,80, base 4.998, recargo 499,80; punitorio «Pagado»; cuota Parcial (US$ 2,11) | BD |
| Comprobante informativo | Desglose cuota/punitorio, ajuste (10 %), total cobrado, diferencia sobre la parte de cuota | Captura 05 |
| Reporte de diferencias | +$ 221 / $ 0 / neto $ 221; punitorio y ajuste aparte; ND vinculada a mano y auditada | Captura 06 |
| Responsive | Reporte, condiciones, pago, documento de prueba, comprobante y punitorios a 390, 1366 y 1440 px: sin desborde del documento | Capturas `390-*` |

**No validado en navegador en 4.7:** el alta de una venta a crédito en dólares por el asistente y la pantalla «Configurar crédito» con gastos financiados (el
asistente no cambió y se validó en 4.6; el desglose y la generación de cuotas con gastos están cubiertos por pruebas de servicio y de la simulación).

### 5.2 Revisión de Codex (focalizada en los cambios de 4.7)

Tres hallazgos medios, confirmados y corregidos (`b0d44cc2`), con pruebas que los reproducen a una cotización de medio centavo ($ 1.000,50):
1. el valor a origen se redondeaba por cobro y generaba una diferencia de cambio ficticia con varios cobros → corrida acumulada de la cuota;
2. el reparto punitorio/cuota no seguía la corrida del cobro (un centavo desplazado) → reparto dentro de la corrida;
3. el reintento idempotente informaba saldado un punitorio todavía pendiente → reconstruye el punitorio tras ese cobro.

### 5.3 Pruebas automatizadas sobre el commit definitivo (`8163bc86`)

| Conjunto | Aprobadas | Fallidas | Omitidas |
|---|---|---|---|
| Suite completa | 9.862 | 0 | 288 (requieren SQL Server) |
| Gate SQL Server (todas las clases `*SqlServer*`, LocalDB) | 245 | 1 (`I4` del modelo de bloqueos: excepción conocida, ver [fase-4-excepciones-y-defectos-preexistentes.md](fase-4-excepciones-y-defectos-preexistentes.md)) | 31 |

Pruebas nuevas de 4.7: `OtorgamientoDolaresTests.Fase47*` (tasas, gastos, punitorios, cobros con ajuste, diferencias, reporte, documentos y regresiones de
Codex) y `ComplementosDolaresSqlServerTests` (CHECK, cobro con punitorio y recargo real, concurrencia). Una corrida previa del gate con dos aplicaciones de
laboratorio levantadas tardó 50 min y dos pruebas ajenas a 4.7 cortaron por tiempo (`DolarCargaManual…DosInstancias`, `APERTURA-03`); con la carga reducida pasan.

## 6. Matriz

| Funcionalidad | Estado | Pruebas | Navegador |
|---|---|---|---|
| Tasa en dólares por plan, independiente de pesos | Implementada | Servicio + SQL (CHECK) | Sí |
| Condiciones históricas intactas al cambiar el plan | Implementada | Servicio | — |
| Auditoría de cambios de configuración | Implementada | Servicio | Sí |
| Gastos administrativos por plan (financiados / declarados), conversión única | Implementada | Servicio + SQL (CHECK) | Sí (cierre, §8.2) |
| Desglose capital/interés/gastos antes de confirmar | Implementada | Simulación (servicio) | Sí (cierre, §8.2) |
| Punitorio en dólares (motor existente, tasa propia, gracia, sin predeterminada) | Implementada | Servicio + SQL | Sí |
| Punitorio primero, después cuota; cobro en pesos a la cotización | Implementada | Servicio + SQL + concurrencia | Sí |
| Recargos y descuentos del medio en cobros en dólares | Implementada | Servicio + SQL | Sí (recargo y descuento) |
| Recargo o descuento en un pago configurable desde Medios de pago, auditado | Implementada (cierre) | Servicio | Sí |
| Deuda, ajuste y dinero cobrado por separado; caja conciliada | Implementada | Servicio + SQL | Sí |
| Dólares cancelados informados antes de confirmar | Implementada | Servicio | Sí |
| Idempotencia y redondeos (corridas) | Implementada | Servicio + SQL + regresiones Codex | — |
| Diferencias de cambio (opción B) positivas y negativas | Implementada | Servicio | Sí (positiva y negativa) |
| Cobros anteriores a la 4.7 (sin diferencia registrada): aviso aparte, sin recalcular | Implementada (cierre) | Servicio | Sí |
| Dashboard y KPIs de mora: cobranza = cuota cancelada (sin punitorio ni ajuste) | Corregida (cierre) | Servicio | Sí (dashboard) |
| Dashboard rotula «aplicada a cuotas» y remite a Caja; Caja muestra el dinero recibido | Corregida (cierre, `de1891a6`) | Suite completa | Sí (1366 y 390) |
| Venta nueva por el asistente real (gastos financiados y no financiados, anticipo) | Validada (cierre) | — | Sí |
| Reporte por crédito, cliente, cobro y período; CSV | Implementada | Servicio | Sí |
| Vinculación manual de comprobantes (sin emisión fiscal) | Implementada | Servicio | Sí |
| Soporte de plantillas (documento de prueba) | Implementada | Servicio | Sí |
| Regresiones en pesos | Sin cambios | Suite completa sobre `de1891a6`: 9.869 / 0 fallidas | — |
| Migración y restricciones SQL Server | Implementada | Gate SQL sobre `de1891a6`: 239 + 6 repetidas / `I4` (excepción conocida) | — |

## 7. Pendientes y bloqueantes reales

| # | Tipo | Detalle |
|---|---|---|
| 1 | ~~Validación~~ | ~~Alta de una venta por el asistente con gastos financiados~~ — **resuelto en el cierre** (§8.2) |
| 2 | Decisión | Textos legales definitivos de contrato, pagaré y recibo (C-12, asesor legal): hoy solo documento de prueba |
| 3 | Decisión | Tratamiento fiscal y contable de las diferencias de cambio (C-13: notas, IVA, asientos): hoy solo registro y vinculación manual |
| 4 | Decisión | C-00 viabilidad legal: la compuerta sigue cerrada fuera del laboratorio |
| 5 | Integración | Igual que la fase 4 (bloqueante B-1 de [integracion-procedimiento.md](integracion-procedimiento.md) en su rama): la migración 4.7 forma parte del paquete de créditos en dólares y requiere la misma autorización |
| 6 | ~~Interfaz~~ | ~~Ajuste «1 pago» sin formulario~~ — **resuelto en el cierre** (§8.1) |

Las tasas, gastos y porcentajes cargados en el laboratorio son **sintéticos**; ninguno es una propuesta comercial.

## 8. Cierre de la Fase 4.7

Commits del cierre sobre `bde158c1`: `b354ed5d` (medios de pago, lectores y cobros anteriores), `f1b9cda1` (correcciones halladas en el navegador),
`e8673d73` (hallazgo de Codex), `de1891a6` (rótulos del Dashboard) y el de esta documentación. Sin migraciones nuevas.

### 8.1 Recargo o descuento en un pago desde la interfaz

Medios de pago → medio con tarjetas → tarjeta **«Recargo o descuento en un pago»**. Reutiliza el plan general de 1 cuota sin tarjeta de
`ConfiguracionPagoPlanes` (el mismo que lee `ObtenerPorcentajeAjusteUnPagoAsync` para el cobro de cuotas y moras) y los POST existentes
`EditarPlanGlobal` / `CrearPlanGlobal`, con su permiso (`configuracion.update`), antifalsificación y validador (`ValidarPlanGlobalCommandAsync`: rechaza un
duplicado activo, cuotas fuera de rango, ajuste fuera de −100…999,9999 %). Positivo = recargo, negativo = descuento. Alta, cambio y activación/desactivación de
planes quedan auditados (`configuracion / PlanPagoGlobal`) con el estado anterior y el nuevo; si la validación falla no se audita ni se guarda. Los demás planes
(por tarjeta y cuotas) no cambian. En el laboratorio, el plan «+10 %» que se había cargado por base se editó por la interfaz a −5 % y se volvió a +10 %:
auditoría «ajuste +10 % → ajuste −5 %». Ya no hace falta SQL.

### 8.2 Validación integral en navegador (`:5246`, compuerta real)

Preparación documentada (solo `TheBuryDolar_f47`): para tener punitorio se movió el vencimiento de la cuota 2 del crédito nuevo a 40 días atrás (simula el
paso del tiempo). Todo lo demás, por la interfaz. Cliente sin consulta BCRA: la venta exige autorización de otro usuario (gerente); el paso Crédito del
asistente crea el crédito y reinicia la autorización, que se volvió a dar antes de ConfigurarVenta (comportamiento vigente, ya registrado en 4.6).

**Venta 1 — VTA-202612-000008 / CRE-202612-000008.** Asistente real: 4 × QA-002 = $ 92.134, crédito 3 cuotas.

| Paso | Resultado |
|---|---|
| Configurar (dólares, anticipo $ 10.000, cotización $ 2.100) | Capital US$ 39,11 (= $ 82.134 / 2.100), interés 5 % US$ 1,96, gastos US$ 9,52 (= $ 20.000 / 2.100, en las cuotas), total US$ 50,59; cuotas 13,04 + 0,65 + 3,17 = 16,86 |
| Confirmación | Sin contrato (C-12): documento de prueba y «Confirmar operación»; cuotas generadas iguales a la simulación; anticipo $ 10.000 en caja |
| Cambio de cotización | Carga manual $ 2.400 y luego $ 1.900 por Moneda y cotizaciones (auditadas) |
| Cobro parcial, débito +10 %, a $ 2.400 | US$ 8,33 → $ 19.992 aplicados, recargo $ 1.999,20, caja $ 21.991,20, a origen $ 17.493, **diferencia +$ 2.499**; $ 8 no aplicados (no se cobran) |
| Ajuste del medio a −5 % por la interfaz | Auditado (§8.1) |
| Cobro total, débito −5 %, a $ 1.900 | US$ 8,53 → $ 16.207, descuento −$ 810,35, caja $ 15.396,65, a origen $ 17.913 (corrida: 35.406 − 17.493), **diferencia −$ 1.706** |
| Punitorio (cuota 2, 40 días) | Calculado y aplicado US$ 0,59 (3 % cada 30 días, gracia 5) |
| Cobro total con punitorio, débito −5 %, a $ 1.900 | US$ 17,45 = 0,59 punitorio ($ 1.121) + 16,86 cuota ($ 32.034); descuento −$ 1.657,75; caja $ 31.497,25; **diferencia −$ 3.372** |

**Venta 2 — VTA-202612-000009 / CRE-202612-000009 (gastos declarados no financiados).** Plan de 6 cuotas cambiado por la interfaz a 8 % y $ 15.000 sin
financiar; 2 × QA-003, anticipo $ 5.000, a $ 1.900: capital US$ 22,11, interés US$ 1,77, «$ 15.000 declarados (no se financian)», 6 cuotas de US$ 3,98 sin
gastos; documento de prueba coherente.

**Conciliación.**

| Fuente | Importe del día (créditos en dólares) |
|---|---|
| Caja (apertura 4): «cobrado» digital | $ 74.382,90 (= los 4 cobros de 4.7 del día: 5.497,80 + 21.991,20 + 15.396,65 + 31.497,25) |
| `PagosCuota.ImporteCobrado` | $ 74.382,90 — cada movimiento de caja = `ImporteCobrado` de su cobro |
| Reporte de diferencias: total cobrado | $ 74.382,90 (positivas $ 2.720, negativas −$ 5.078, punitorios $ 1.478, ajustes $ 30,90) |
| Dashboard: cobranza (deuda de cuota cancelada) | $ 72.874 = 74.382,90 − 1.478 (punitorios) − 30,90 (ajustes) |
| Dashboard: cobranza del mes | $ 444.451,76 = $ 108.385,66 pesos + $ 336.066,10 cuota en dólares (con la lógica anterior habría sumado $ 337.544,10) |

**Defectos hallados en el navegador y corregidos (`f1b9cda1`, con pruebas):** (1) ConfigurarVenta en dólares mostraba en el resumen la cuota sin los gastos
financiados (US$ 13,69 frente a US$ 16,86 de la tabla); (2) el campo de gastos en pesos seguía editable en dólares (el servidor lo rechaza) y su ayuda decía que
los gastos no van en las cuotas; (3) el resumen mostraba US$ 0,00 para gastos declarados no financiados; (4) el documento de prueba, antes de confirmar, mostraba
US$ 0,00 de gastos financiados; (5) importes en pesos sin formato en los cobros del documento; (6) «Saldo actual» del documento era solo el capital pendiente:
ahora se informan «Saldo de las cuotas (capital + interés + gastos)» y «Capital pendiente».

Capturas: [capturas-4-7/cierre/](capturas-4-7/cierre/) (1440; documento, medios de pago y reporte también a 1366 y 390, sin desborde horizontal).

### 8.3 Lectores: dinero ingresado frente a deuda cancelada

| Concepto | Fuente | Incluye |
|---|---|---|
| **Dinero ingresado** | Caja / `PagoCuota.ImporteCobrado` | cuota + punitorio + recargo (o − descuento) del medio |
| **Deuda cancelada en pesos** | `PagoCuota.ImporteTotal` | cuota + punitorio (sin ajuste) |
| **Cobranza (dashboard, KPIs de mora)** | `ImporteAplicadoCuota` / `ImporteAplicadoCuotaUsd` | solo la cuota, igual que `Cuota.MontoPagado` en pesos |

Inconsistencia confirmada con prueba (`F47_Lectores_*`): `DashboardService.PagosEnDolaresAsync` y `MoraService.PagosEnDolaresAplicadosDesdeAsync` sumaban
`ImporteTotal` (cuota + punitorio) y `ImporteUsdAcreditado` (dólares de punitorio incluidos): con un cobro de $ 16.000 (US$ 5 de punitorio y US$ 5 de cuota) el
dashboard informaba $ 16.000 y US$ 10. Afectaba cobranza del día, del mes y del año, la efectividad en dólares, la cobranza mensual y los KPIs de mora
(`MontoCobradoHoy`, `TasaRecuperoMes`; estos KPIs no se muestran hoy en ninguna pantalla). Corregido a la parte de cuota. Efectividad: dólares de cuota
cobrados / dólares de cuota vencidos, sin punitorios. El recargo o descuento nunca entró en la cobranza (se tomaba la deuda, no lo cobrado); ahora queda
explícito.

### 8.4 Cobros anteriores a la 4.7

No tienen `DiferenciaCambio`, `ImporteCuotaAOrigen`, `ImporteAplicadoCuotaUsd`, ajuste ni `ImporteCobrado`. Tratamiento explícito:
- **Reporte de diferencias:** no se incluyen ni se recalculan; se cuentan aparte y la pantalla muestra «N cobros en dólares del filtro se registraron antes de la
  Fase 4.7, sin diferencia de cambio guardada…» (en el laboratorio, 5). El CSV exporta solo los cobros con diferencia registrada.
- **Lectores:** usan `ImporteAplicadoCuota ?? ImporteTotal` y `ImporteAplicadoCuotaUsd ?? ImporteUsdAcreditado`: antes de la 4.7 no había punitorio en dólares,
  todo lo acreditado fue cuota. Documento de prueba y comprobante: «cobrado» = `ImporteCobrado ?? ImporteTotal` (antes no había ajuste en dólares).

### 8.5 Pruebas y revisión

Todo sobre el commit definitivo de código `de1891a6` (la documentación posterior no cambia código), con la app de 4.7 detenida.

| Conjunto | Aprobadas | Fallidas | Omitidas |
|---|---|---|---|
| Suite completa | 9.869 | 0 | 288 (requieren SQL Server; se cubren con el gate) |
| Gate SQL Server (clases `*SqlServer*`, LocalDB, `QA_RELEASE_TURNO=1`), corrida completa | 239 | 7 | 31 |
| Repetición aislada de las 6 fallas por tiempo | 6 | 0 | 0 |
| Pruebas de JavaScript (`playwright.js-harness.config.js`), tras `e8673d73` | 51 | 0 | 0 |

Detalle de las 7 fallas de la corrida completa del gate:
- **`I4`** (`CancelarVsPagoLockModelSqlServerTests.I4_…`): excepción conocida del modelo de bloqueos, preexistente y documentada en
  [fase-4-excepciones-y-defectos-preexistentes.md](fase-4-excepciones-y-defectos-preexistentes.md). No cambia en 4.7.
- **6 por tiempo de espera de SQL Server** (`SqlException: Se agotó el tiempo de espera`, todas a los 37–40 s): `CAJA-04`, `H2a`, `CV-05`, `BAJA-09`, `ANT-03`
  y `USD-CAJA-02`. Son pruebas de concurrencia con bloqueos; ninguna falla de negocio. Repetidas solas sobre el mismo binario, pasan 6/6 en 8 s. Durante la
  corrida completa la misma LocalDB atendía además la app de la Fase 4 congelada (`:5245`, no se detuvo por restricción). Lo mismo se observó en 5.3.

Omitidas: las 288 de la suite son las de SQL Server; las 31 del gate son pruebas condicionadas que ya se omitían en 5.3 (misma cantidad).

**Revisión de Codex** (solo los cambios nuevos del cierre: `b354ed5d` y `f1b9cda1`): un hallazgo P2, confirmado y corregido en `e8673d73`: al pasar
ConfigurarVenta a dólares el campo de gastos quedaba en 0 y al volver a pesos se perdía el valor cargado; ahora se guarda y se restaura (verificado con el
script real: 1.500 → 0 de solo lectura → 1.500). Sin otros hallazgos.

**Dashboard frente a Caja** (navegador, `de1891a6`): el Dashboard rotula la cobranza como «aplicada a cuotas, sin punitorios ni recargos; el dinero recibido
figura en Caja» y la tabla mensual en dólares como «Pesos aplicados a cuotas». Caja muestra en «Cobrado» el dinero recibido (digital $ 74.382,90) y en cada
movimiento la base y el recargo o descuento. Son indicadores distintos y así se presentan. Capturas `20-`, `21-` y `22-` en [capturas-4-7/cierre/](capturas-4-7/cierre/).
