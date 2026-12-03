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
| Gastos administrativos por plan (financiados / declarados), conversión única | Implementada | Servicio + SQL (CHECK) | No (ver 5.1) |
| Desglose capital/interés/gastos antes de confirmar | Implementada | Simulación (servicio) | No (ver 5.1) |
| Punitorio en dólares (motor existente, tasa propia, gracia, sin predeterminada) | Implementada | Servicio + SQL | Sí |
| Punitorio primero, después cuota; cobro en pesos a la cotización | Implementada | Servicio + SQL + concurrencia | Sí |
| Recargos y descuentos del medio en cobros en dólares | Implementada | Servicio + SQL | Sí (recargo) |
| Deuda, ajuste y dinero cobrado por separado; caja conciliada | Implementada | Servicio + SQL | Sí |
| Dólares cancelados informados antes de confirmar | Implementada | Servicio | Sí |
| Idempotencia y redondeos (corridas) | Implementada | Servicio + SQL + regresiones Codex | — |
| Diferencias de cambio (opción B) positivas y negativas | Implementada | Servicio | Sí (positiva) |
| Reporte por crédito, cliente, cobro y período; CSV | Implementada | Servicio | Sí |
| Vinculación manual de comprobantes (sin emisión fiscal) | Implementada | Servicio | Sí |
| Soporte de plantillas (documento de prueba) | Implementada | Servicio | Sí |
| Regresiones en pesos | Sin cambios | Suite completa | — |
| Migración y restricciones SQL Server | Implementada | SQL | — |

## 7. Pendientes y bloqueantes reales

| # | Tipo | Detalle |
|---|---|---|
| 1 | Validación | Alta de una venta a crédito en dólares por el asistente con gastos financiados en el navegador (cubierta por pruebas; el asistente no cambió) |
| 2 | Decisión | Textos legales definitivos de contrato, pagaré y recibo (C-12, asesor legal): hoy solo documento de prueba |
| 3 | Decisión | Tratamiento fiscal y contable de las diferencias de cambio (C-13: notas, IVA, asientos): hoy solo registro y vinculación manual |
| 4 | Decisión | C-00 viabilidad legal: la compuerta sigue cerrada fuera del laboratorio |
| 5 | Integración | Igual que la fase 4 (bloqueante B-1 de [integracion-procedimiento.md](integracion-procedimiento.md) en su rama): la migración 4.7 forma parte del paquete de créditos en dólares y requiere la misma autorización |
| 6 | Interfaz | La pantalla de medios de pago no permite cargar el ajuste general «1 pago» de un medio sin tarjeta (preexistente; en el laboratorio se cargó por base) |

Las tasas, gastos y porcentajes cargados en el laboratorio son **sintéticos**; ninguno es una propuesta comercial.
