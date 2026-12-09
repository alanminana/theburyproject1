# Fase 4.3 — Cobranza de créditos en dólares (solo laboratorio)

Estado: implementado y probado en la rama `task/dolarizacion-fase4-20261202`. **No habilita nada fuera del laboratorio**: la compuerta
`ICompuertaCreditosDolarizados` sigue cerrada mientras haya lectores de deuda pendientes (contador real: `LectoresDeDeudaEnDolares.Pendientes`; no se repite
una cifra acá). Los circuitos se validan con dobles controlados de **la compuerta únicamente** (misma regla de cotización y autorización); el resto es el código
de producción, incluidas las barreras de guardado, los filtros y los CHECK de SQL Server.

Decisiones que siguen **bloqueando** partes (no se inventó ninguna): C-00 (legal), C-07 (tasa de punitorios), C-12 (contratos, pagarés, recibos legales),
C-13 (tratamiento contable/fiscal de la diferencia de cambio).

## 1. Cómo se cobra una cuota en dólares

Código: `Services/CreditoService.Dolares.cs`. Los caminos de cobro en pesos **no** operan sobre un crédito en dólares (lo rechazan); el de dólares entra por
`RegistrarCobroEnDolaresAsync` desde `PagarCuotaAsync`, `RegistrarPagoCuotaIndividualAsync` y `RegistrarAdelantoAsync`.

1. Medio de pago habilitado y **sin ajuste** (un recargo/descuento sobre dólares cancelados no está definido: se rechaza, C-13) y caja abierta del usuario.
2. Transacción **serializable**: lock del crédito (el mismo orden que cancelación y otros cobros), `AsegurarCreditoAdmiteCobros`, y el bloqueo
   `MonedaBloqueo.CargaManual` hasta el commit (ver §2).
3. **Idempotencia:** si llega un `OperacionExternaId` ya registrado para esa cuota, se devuelve el cobro anterior sin escribir nada; si estaba registrado en otra cuota, se rechaza.
4. **Cotización de cobro:** la vigente. Si está vencida (la última válida), solo con la autorización expresa de un **SuperAdmin** (rol verificado en el servidor, con
   motivo); queda en el cobro quién autorizó, el motivo, la fecha y la cotización, y un evento de auditoría. Sin ninguna cotización válida no se cobra. Para otorgar nunca se usa una vencida.
5. **Acreditación** (`CreditoDolaresCalculador.AcreditarPago`, criterio de redondeo ya aprobado técnicamente): el importe en pesos cancela los dólares que compra a esa
   cotización con redondeo acumulativo a igual cotización; si cubre el saldo (tolerancia $ 0,01) cancela el saldo exacto; sobrepago se rechaza; menos de US$ 0,01 se rechaza;
   el sobrante de un parcial no se cobra; los importes ya cobrados a otras cotizaciones no se tocan.
   Ejemplo: cuota de US$ 100, cotización 1.600, pago de $ 80.000 → cancela US$ 50 y quedan US$ 50.
6. **Adelanto:** cancela la **última cuota impaga completa, sin quita**, al costo exacto de su saldo a la cotización del día (no negocia importe).
7. Se actualizan, en la misma transacción: `Cuota.MontoPagadoUsd` y `MontoPagado` (pesos efectivamente cobrados, historia), estado de la cuota
   (`EstadoCuotaResolver`, misma regla en las dos monedas), el ledger `PagoCuota` (pesos cobrados, dólares cancelados, cotización y su id, autorización de cotización vencida),
   el movimiento de caja y el saldo del crédito (`SaldoPendienteUsd`, `Finalizado` cuando se paga todo).
8. **Caja:** el movimiento es en pesos por lo realmente cobrado; su descripción deja los dólares cancelados y la cotización aplicada. Un fallo de caja revierte cuota, ledger y crédito.

## 2. Carrera de la cotización (cerrada)

La carrera identificada en 4.2: una cotización podía publicarse entre la validación y el commit de un otorgamiento o cobro. Con la autorización del propietario se
modificó **solo en esta rama** la Fase 1: la publicación automática (`DolarCotizacionService.ActualizarAsync`) y la confirmación de una variación rechazada guardan bajo
`MonedaBloqueo.CargaManual`, el mismo bloqueo (exclusivo, hasta el commit) que toman las cargas manuales y ahora el otorgamiento, la configuración y el cobro en dólares.
Si el bloqueo está ocupado, la actualización automática falla de forma controlada y se reintenta; nunca se publica una cotización en medio de una operación en dólares.
La confirmación del otorgamiento además vuelve a comprobar la cotización justo antes del commit. Si cambió: se rechaza y se pide una nueva aceptación.

## 3. Interfaz

Detalle del crédito (KPI en dólares con su equivalente, cuotas en dólares, resumen), cobro y adelanto de cuota (contexto en dólares, estado de la cotización, motivo de la
autorización con cotización vencida, vista previa en dólares, identidad de la operación contra el doble envío), cuotas vencidas (totales en pesos y en dólares **separados**),
conciliación de caja (el cobro de un crédito en dólares sigue vinculado a su crédito y cliente) y un **comprobante informativo de laboratorio** con ambos importes
(`/Credito/ReciboDolares/{id}`; no es un recibo legal ni fiscal).
**Límite:** el listado Index y el panel de crédito por cliente siguen mostrando solo créditos en pesos; el pago múltiple rechaza cuotas en dólares.

## 4. C-11: cancelaciones y reversos (revisión)

La decisión original fue conservar las restricciones existentes, impedir reversos no aprobados y bloquear devoluciones con cobros aplicados. En 4.2 se había
rechazado **todo** crédito en dólares ya otorgado; eso iba más allá de C-11 y se corrigió:

| Operación | Pesos (existente) | Dólares ahora |
|---|---|---|
| Cancelar una venta con devoluciones vivas | rechaza | igual (misma guardia) |
| Cancelar una venta con anticipo cobrado | rechaza (sin reverso auditado) | igual |
| Cancelar una venta con pagos aplicados | rechaza | igual; **la guardia ahora ve los cobros en dólares** (antes un cobro en dólares le habría pasado inadvertido) |
| Cancelar una venta con crédito otorgado y sin cobros | permite | permite (nada que revertir en dólares) |
| Cancelar un crédito con cuotas parcialmente pagadas | rechaza | igual |

Modificar un crédito en dólares siempre exige la compuerta abierta. No se requiere ninguna definición financiera nueva: lo que **sí** la requeriría y sigue sin existir es un
reverso de un cobro en dólares (C-13: diferencia de cambio realizada) y la devolución de un anticipo; ambos siguen rechazados.

## 5. Lectores

Contador real en `LectoresDeDeudaEnDolares` (la prueba de arquitectura lo exige coherente con el código). Adaptados en esta tanda: `CreditoService.Dolares` (nuevo), `CajaController`,
`CreditoUiQueryService`. Siguen **pendientes** `CreditoService` (listados Index/Panel y pago múltiple), `CreditoController` (Index/Panel), `VentaController` (faltan pruebas del resto del controlador),
Mora/Clientes/Dashboard parciales y documentos (4.5). La compuerta no abre hasta que no quede ninguno.

## 6. Pruebas

- SQLite (servicios reales): `OtorgamientoDolaresTests` (otorgamiento y cobranza), `CajaConciliacionDolaresTests`, `CreditoUiQueryServiceTests`, contrato de la interfaz.
- **SQL Server real** (`CobranzaDolaresSqlServerTests`, gate `QA_RELEASE_TURNO=1` + `QA_FIN_CONC_SQL`): cobro parcial y exacto con los CHECK reales, sobrepago y mínimo,
  parciales con distintas cotizaciones, cobro simultáneo sobre la misma cuota, doble envío concurrente y reintento, rollback completo, cambio de cotización concurrente,
  cotización vencida con y sin autorización, consistencia de caja/ledger/cuota, pesos sin regresión, otorgamiento (configurar + confirmar + doble envío) y cambio de cotización antes de confirmar.
