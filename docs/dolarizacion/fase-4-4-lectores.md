# Fase 4.4 — Mora, punitorios, clientes, dashboard y reportes con créditos en dólares (solo laboratorio)

Estado: implementado y probado en la rama `task/dolarizacion-fase4-20261202`. **No habilita nada fuera del laboratorio**: la compuerta
`ICompuertaCreditosDolarizados` sigue cerrada mientras haya lectores de deuda pendientes. El contador real es `LectoresDeDeudaEnDolares.Pendientes`
(una prueba de arquitectura exige que los pendientes sean exactamente los cuatro lectores documentales de la etapa 4.5; no se repite una cifra acá).

Siguen **bloqueando** partes, sin inventar nada: C-00 (legal), C-07 (tasa de punitorios), C-12 (contratos, pagarés, recibos legales), C-13 (diferencia de cambio).

## 1. Principio común

La deuda de una cuota en dólares es `MontoTotalUsd − MontoPagadoUsd`. Las columnas en pesos de un crédito en dólares son un equivalente **congelado** (no es deuda)
y `Cuota.MontoPagado` son los pesos **efectivamente cobrados** (historia, no se revalúa). El helper `Services/Moneda/SaldoCuotaDolares.cs` es el único punto que
lee la deuda de una cuota en su moneda (predicado EF `ConSaldoDeCapital`, saldo en su moneda, saldo en pesos, mora de capital).

## 2. Mora y alertas (C-08)

- **Mora = días de atraso + saldo en dólares.** Se mantienen las reglas actuales de días. El equivalente en pesos (cotización de hoy; la de origen del crédito solo
  si nunca hubo una) **solo** se usa para comparar los umbrales monetarios de prioridad y aptitud y para ordenar la bandeja.
- **Una suba del dólar no vuelve moroso a quien está al día:** la condición de mora no depende de ningún importe en pesos. Probado: un cliente al día con el dólar a
  100.000 no genera alerta ni mora de aptitud ni impacto en el score.
- `MoraService`: el proceso de mora, las alertas preventivas, las alertas resueltas por regularización y el score por mora ven las cuotas en dólares; las
  consultas de `AlertasCobranza` usan `ConCreditosEnDolares()` (el filtro `SoloPesosFijos` también alcanza a las alertas de créditos en dólares).
- La alerta guarda el **equivalente** en `MontoVencido` (se refresca en cada corrida) y el mensaje trae el saldo en US$; la ficha, la bandeja y el tablero muestran los
  dólares aparte (`MontoVencidoUsd`, `MontoCapitalVencidoUsd`, `MontoEnMoraUsd`…) con su equivalente.
- **Acuerdos de pago y refinanciaciones en dólares siguen rechazados (C-09).**

## 3. Punitorios (C-07): soporte técnico, sin habilitar

`Services/Moneda/PunitorioDolares.cs` reutiliza `IPunitorioCalculator` con los importes en dólares de la cuota y de sus cobros (`ImporteAplicadoCuotaUsd`). Distingue:

| Situación | Significado | Importe |
|---|---|---|
| `Inexistente` | crédito en dólares sin mora de capital: no corrió ningún día | US$ 0 |
| `NoCalculableTasaPendiente` | crédito en dólares **con** mora: existiría pero no puede calcularse hasta aprobar la tasa y la cláusula | desconocido (`null`, **no** es cero) |
| `Calculado` | solo con configuración en dólares aprobada **y** `TasaAprobada = true` | calculado en US$ |
| `NoEsDeDolares` | crédito en pesos: rige `PunitorioService` de siempre | — |

`PunitorioDolares.TasaAprobada` es `false` y no existe ninguna configuración en dólares: nunca se reutiliza la tasa de pesos ni se inventa una. Cuando C-07 se resuelva
alcanza con cargar la configuración y activar la bandera. `PunitorioService` sigue rechazando calcular, aplicar o anular punitorios de créditos en dólares. La ficha de mora
muestra «no puede calcularse todavía (C-07). No es cero».

## 4. Clientes y cupo

- `ClienteAptitudService`: la mora de capital incluye cuotas en dólares (días + saldo en dólares); `MontoMoraCapital` es el equivalente (umbrales monetarios) y
  `MontoMoraCapitalUsd` la parte en dólares. `GetCreditoUtilizadoAsync` suma el saldo en dólares al dólar de hoy. El cupo disponible ya estaba adaptado (C-10).
- `ClienteScoringCalculator`/`ClienteScoringService`: el atraso de una cuota en dólares se mide por días y saldo en dólares; un capital saldado en dólares no es atraso aunque el
  estado quede `Parcial`.
- `ClienteService` + `AutoMapperProfile`: el listado, la búsqueda por «con créditos activos» y la ficha cuentan los créditos en dólares. `MontoAdeudado` es **solo deuda fija en pesos**;
  la deuda en dólares va aparte en `MontoAdeudadoUsd`. La baja del cliente ya estaba protegida con créditos y cuotas en dólares.
- `CreditoService.GetAllAsync` / `GetByClienteIdAsync` (Index y panel por cliente): ven los créditos en dólares con su saldo en US$ y su equivalente aparte. La mora en pesos y en dólares del
  Index y del panel va por separado. **El pago múltiple sigue rechazando cuotas en dólares** y el panel deshabilita su casilla (se cobra cada cuota por separado).
- `VentaController`: el aviso de la primera cuota que vence hoy distingue pesos y dólares (un crédito en dólares sin confirmar no ofrece cobrarla al generar; confirmado, se cobra
  como cualquier otra cuota).

## 5. Dashboard y reportes (C-14)

- Efectividad de cobranza: en **pesos fijos** como siempre; la de dólares se mide en dólares (recaudado / esperado), nunca pesos contra dólares.
- Cobranza mensual: por mes, esperado y recaudado en pesos fijos **y** en dólares, más `PesosCobradosEnDolares` (los pesos efectivamente cobrados, sin revaluar con la cotización de hoy).
- Créditos por estado: `Monto` (pesos fijos) y `MontoFinanciadoUsd` (capital financiado en dólares) separados, con la cantidad de créditos en dólares.
- Deuda vigente y vencida, saldos pendientes y KPIs: ya estaban separados (pesos / dólares / equivalente) desde 4.3; el reporte de morosidad exportable también.
- Sin cotización vigente se usa la última válida (la de origen del crédito solo si nunca hubo una); el equivalente se presenta como «equivalente a hoy», nunca como valor histórico.
- Revisión de Codex: la cobranza en dólares (dashboard y KPIs de mora) se toma del **ledger de pagos aplicados por su fecha de pago**, no de la cuota: un cobro parcial cuenta el día y el mes en que se hizo, y lo recaudado de otros meses no entra en la efectividad. Los créditos en pesos conservan su cálculo de siempre.

## 6. Cobranzas: correcciones focalizadas (cada una con su prueba)

1. **Identificador de idempotencia:** era opcional dentro del servicio. Ahora todo cobro en dólares (formulario, comando individual, adelanto) exige `OperacionExternaId`; sin él se rechaza.
2. **Cotización del reintento:** el resultado recuperado por idempotencia decía «vigente» aunque el cobro original usó una vencida con autorización. Ahora refleja el cobro original.
3. **Reintento tras cerrar la caja:** la caja y el medio de pago se exigían antes de reconocer el reintento. Ahora el reintento se resuelve primero (no escribe nada) y la caja/medio se exigen
   solo para una operación **nueva**. Tras finalizar el crédito el reintento ya devolvía el cobro original (probado, sin cambios).
4. **Datos históricos vs. saldo actual:** el reintento devolvía el saldo de hoy como si fuera el que dejó ese cobro. Ahora `SaldoUsdRestante`/`CancelaSaldo` son los del cobro original,
   `EsReintento = true` (estado posterior al cobro, fecha del dato de la cotización original y medio de pago opcional en el reintento) y `SaldoActualUsd` trae el saldo de hoy aparte; la pantalla avisa que no se cobró de nuevo.

## 7. Lectores

Quedan **pendientes** solo los cuatro documentales de la etapa 4.5 (`ContratoVentaCreditoService`, `DocumentoContextoBuilder`, `DocumentoService`, `DocumentoConfiguracionService`),
que dependen de C-12. Todo lo demás está adaptado, rechaza expresamente (acuerdos, punitorios, pago múltiple) o es solo-pesos por diseño.

## 8. Pruebas

- SQLite: `CreditosDolaresLectores44Tests` (mora con distintas cotizaciones, clientes al día, ambas monedas, umbrales, aptitud, scoring, clientes, dashboard, `VentaController`, punitorio),
  `OtorgamientoDolaresTests.Reintentos` / `.Listados`, `ListadosDolaresUiContractTests`, pruebas de arquitectura (los pendientes son exactamente los cuatro de 4.5).
- SQL Server real (gate `QA_RELEASE_TURNO=1` + `QA_FIN_CONC_SQL`): `Etapa44_MoraAptitudClientesYDashboard_…` con los CHECK reales, más las de cobranza.
- Pesos sin regresión: las suites existentes de mora, aptitud, scoring, clientes, dashboard y créditos pasan sin cambios de expectativa.
