# Fase 4 — diseño técnico definitivo (créditos referenciados en dólares)

Fecha: 2026-12-02 · Estado: **diseño aprobado para implementar solo los componentes neutrales (§6)**. Decisiones
comerciales C-01..C-15 registradas en [decisiones-pendientes.md](decisiones-pendientes.md). C-00 (legal) y C-13
(contador) siguen **pendientes**: no se supone su aprobación.

Reutiliza el relevamiento previo ([fase-4-propuesta.md](fase-4-propuesta.md)); este documento fija el *cómo*.

## 1. Principios

1. **Un crédito tiene una sola unidad de cuenta**, fijada al otorgarlo e inmutable: `PesosFijos` (hoy) o `Dolares`.
2. **No se reutilizan columnas en pesos para dólares.** Los créditos en dólares guardan sus importes en columnas `*Usd`
   nuevas; las columnas en pesos de esos créditos **no son una proyección confiable** (ver §3.4): ningún lector las usa para
   decidir deuda y todo lector queda protegido antes de poder otorgar el primer crédito en dólares.
3. **Un único servicio de deuda** (`IDeudaCreditoService`) devuelve el exigible en pesos y en dólares. Para
   `PesosFijos` devuelve exactamente lo que hoy calcula `MontoTotal - MontoPagado`.
4. **Conversión solo en dos momentos**: al otorgar (ARS→USD, una vez, C-02) y al cobrar (USD→ARS, C-01). Todo lo
   demás se calcula en dólares. Sin conversiones acumulativas.
5. **Centavos, sin redondeos intermedios nuevos.** Las fórmulas reutilizadas (plan, punitorio) ya redondean a
   centavos y no se tocan; este diseño agrega exactamente **dos** redondeos (ARS→USD al otorgar, USD→ARS al cobrar). Lo
   que está entre medio —sumar y restar importes en USD— es aritmética exacta de centavos.
6. **Fail-closed**: toda operación que no soporte créditos en dólares (acuerdos, devolución con cobros, anulación con
   cobros, reverso) los rechaza explícitamente por modalidad, no por casualidad.
7. **Créditos en pesos intactos**: prueba de equivalencia antes/después y ninguna rama nueva se ejecuta si
   `Modalidad == PesosFijos`.

## 2. Modelo de datos (migración aditiva, valores por defecto = comportamiento actual)

`Credito`
| Columna | Tipo | Notas |
|---|---|---|
| `Modalidad` | `int` NOT NULL default 0 | `ModalidadCredito`: 0 PesosFijos, 1 Dolares. Inmutable tras otorgar |
| `MontoFinanciadoUsd` | `decimal(18,2)` NULL | Capital financiado convertido (C-02) |
| `TipoCambioOrigen` | `decimal(18,4)` NULL | Dólar oficial comprador usado al otorgar |
| `TipoCambioOrigenId` | `int` NULL | FK lógica a `DolarCotizacion` (sin FK dura para no bloquear purgas) |
| `FechaTipoCambioOrigenUtc` | `datetime2` NULL | |
| `AceptacionDolaresPor` / `AceptacionDolaresUtc` | `nvarchar(100)` / `datetime2` NULL | C-15 (forma definitiva = asesor) |
| `SaldoPendienteUsd` | `decimal(18,2)` NULL | Espejo del `SaldoPendiente` (capital) |

`Cuota` (todas NULL en créditos en pesos)
`MontoCapitalUsd`, `MontoInteresUsd`, `MontoTotalUsd`, `MontoPagadoUsd`, `MontoPunitorioUsd` — `decimal(18,2)`.

`PagoCuota` (una fila por cobro; base de C-13)
`TipoCambioCobro` `decimal(18,4)`, `ImporteUsdAcreditado` `decimal(18,2)`, `ImporteAplicadoCuotaUsd`,
`ImporteAplicadoPunitorioUsd`, `TipoCambioCobroId`, `AutorizacionCotizacionVencidaPor` / `…Motivo` / `…Utc`
(C-01: SuperAdmin con cotización vencida). `ImporteTotal` sigue siendo los **pesos efectivamente cobrados**.

Derivable en reportes (no se guarda): diferencia de cambio = `ImporteTotal − ImporteUsdAcreditado × TipoCambioOrigen`
(insumo para C-13; sin tratamiento fiscal asumido).

Restricciones (locales a cada tabla, porque un CHECK no ve la fila padre; la coherencia entre `Credito`, `Cuota` y
`PagoCuota` la valida el servicio dentro de la transacción de otorgamiento y de cobro):

- `Credito`: `Modalidad IN (0,1)`; en 0 las columnas USD son NULL; en 1 `MontoFinanciadoUsd > 0` y `TipoCambioOrigen > 0`
  no nulos.
- `Cuota`: las cinco columnas `*Usd` son todas NULL o `MontoCapitalUsd`, `MontoInteresUsd`, `MontoTotalUsd`,
  `MontoPagadoUsd` todas no nulas, con `MontoTotalUsd = MontoCapitalUsd + MontoInteresUsd`, `0 ≤ MontoPagadoUsd`.
- `PagoCuota`: `TipoCambioCobro` e `ImporteUsdAcreditado` ambos NULL o ambos no nulos, con `TipoCambioCobro > 0` e
  `ImporteUsdAcreditado > 0`.

Índices: ninguno nuevo (no hay consultas por estas columnas).

## 3. Motor financiero

### 3.1 Calculadora pura `CreditoDolaresCalculador` (sin DB, sin reloj)
- `ConvertirFinanciadoAUsd(montoArs, cotizacion)` → `Math.Round(ars / cot, 2, AwayFromZero)`. Se usa **una vez**.
- `ArmarPlanUsd(...)`: delega en `FinancialCalculationService.SimularPlanCredito` pasando el capital en USD (las
  fórmulas actuales ya trabajan a 2 decimales con residuo en la última cuota). Σ cuotas == deuda por construcción.
- `ImporteEnPesos(usd, cot)` → `Math.Round(usd × cot, 2, AwayFromZero)`.
- `AcreditarPago(pesos, cot, saldoUsd)` (parcial, C-03), en este orden:
  1. `pesosSaldo = ImporteEnPesos(saldoUsd, cot)`. Si `pesos − pesosSaldo > 0,01` ⇒ rechazo (sobrepago).
  2. Si `pesosSaldo − pesos ≤ 0,01` ⇒ **cancela el saldo exacto** y se registra `pesosSaldo` como cobrado. Es la misma
     tolerancia de $ 0,01 que ya usa el cobro en pesos (`CreditoService.ResolverCobroCuotaAsync` registra el saldo del
     servidor cuando el importe está dentro de la tolerancia); el pago exacto nunca deja un resto.
  3. Si no, parcial: `usd = floor(pesos / cot, 2 decimales)`; si `usd < 0,01` ⇒ rechazo; **se cobra solo lo que se
     acredita** (`pesosAplicados = ImporteEnPesos(usd, cot) ≤ pesos`); el sobrante (< `cot × 0,01`) **no se cobra**.
  4. Si lo entregado alcanza exacto para un centavo más (por el redondeo de `ImporteEnPesos`), se acredita ese centavo.
  *Residuo conocido (hallazgo de Codex):* cada pago redondea a centavo de peso; dos pagos de US$ 0,01 pueden costar hasta
  $ 0,01 más que uno de US$ 0,02. Cota: medio centavo de peso por pago; a ratificar o absorber en 4.3.
  *Criterio de redondeo propuesto, a ratificar por el propietario/contador:* ni el cliente ni la empresa pierden valor,
  porque dólares acreditados y pesos registrados siempre se corresponden; dos pagos parciales cuestan lo mismo que
  uno solo por el total de lo acreditado, no más. El costo es que un pago más chico que un centavo de dólar se rechaza.
- Invariantes verificadas con pruebas de propiedades: Σ acreditado = deuda original tras pagos hasta saldo cero; sin
  saldos negativos; sin saldos residuales < 0,01; monotonía.

### 3.2 Servicio de deuda (`DeudaCreditoCalculador`; el wrapper con DI y cotización llega en 4.3)
`ObtenerDeudaCuota(cuota, cotizacion?)` → `{Moneda, SaldoCuotaUsd?, SaldoCuotaPesos, PunitorioPendiente…}`. Para
`PesosFijos` ignora la cotización. Para `Dolares` exige cotización (vigente o autorizada) y calcula en USD →
convierte **una vez**. Los 37+ lectores migran a este servicio (§5); hasta migrarlos, el crédito en dólares **no
puede otorgarse** (compuerta §4).

### 3.3 Cotización de cobro (C-01)
`ITipoCambioCobroProvider.Resolver(usuario)` usa `IDolarCotizacionService.ObtenerEstadoAsync`:
- `Vigente` (incluye fin de semana/feriado con la última publicada dentro de 96 h) → usa.
- `Desactualizada` → bloquea; SuperAdmin puede autorizar usar la última válida con **motivo** (queda en `PagoCuota`).
- `SinCotizacion` → bloquea siempre.
- La vista previa devuelve `(cotizacionId, valor)`; la confirmación reenvía ambos; si la efectiva cambió ⇒ se rechaza
  con "la cotización cambió" y se muestra nuevamente (patrón de D-06).

### 3.4 Columnas en pesos de créditos en dólares (corregido tras la revisión de Codex)
Una «proyección al origen» **mezcla bases**: con una cuota de US$ 100 otorgada a $ 1.000 (`MontoTotal` = 100.000), un
cobro de US$ 50 a $ 2.000 deja `MontoPagado` = 100.000 y los lectores en pesos verían saldo cero con US$ 50 pendientes;
dejarlas en 0 oculta la deuda y libera cupo. Por eso **no hay valor seguro**: la defensa es que ningún lector pueda
ejecutarse sobre un crédito en dólares sin haber sido adaptado.
Decisión: al otorgar (4.2) se guardan `MontoTotal/Capital/Interes` con el equivalente congelado al origen (solo
referencia visual), `MontoPagado` **no se escribe** y el crédito en dólares **no puede otorgarse hasta que**: (a) los
lectores de §5 categorías A–C estén adaptados o filtren por `Modalidad`, incluidos los filtros SQL (p. ej. `MoraService`
al procesar mora y puntaje) y los lectores de `Credito.SaldoPendiente` (`ValidacionVentaService`:
`VerificarCupoUnificado`, `ObtenerSaldoCreditoPropioAsync`); (b) la prueba de inventario (§5) esté en verde.

## 4. Habilitación y compuertas (C-15)

`ICompuertaCreditosDolarizados.MotivoDeBloqueo(context, plan)` devuelve null solo si **todas**: laboratorio
(`CompuertaSoloLaboratorio`), flag SuperAdmin `ConfiguracionMoneda.CreditosEnDolaresHabilitados` (default false),
plan con `PermiteDolares` y cotización vigente. Permiso `creditos.otorgardolarizado` (4.5). Fuera del laboratorio,
la compuerta está **cableada en código a bloqueo**, igual que la activación de dolarización. El flag no altera créditos
existentes. C-00 y C-13 impiden quitar la restricción de laboratorio.

## 5. Consumidores y estrategia

Clasificación completa en [fase-4-consumidores.md](fase-4-consumidores.md). Resumen: leen cuotas/saldos como pesos
`CreditoService` (cobro, adelanto, saldo, cupo), `MoraService`, `PunitorioService`/`PunitorioCalculator`,
`VentaService`, `DashboardService`, `ContratoVentaCreditoService`/`Documentos`, `ClienteAptitudService`,
`CreditoDisponibleService`, `ReporteService`, `DevolucionService`, `NotaCreditoCanje`, `CajaController`,
`CreditoUiQueryService`, y otros. Regla: nadie lee `Cuota.Monto*` de un crédito en dólares; todos pasan por
`IDeudaCreditoService` o rechazan por modalidad. Dos pruebas de arquitectura: (1) las columnas `*Usd` y `Modalidad` solo se referencian desde archivos autorizados;
(2) **inventario de lectores**: todo archivo de Services/Controllers que lee `Cuotas`, `PagosCuota` o
`Credito.SaldoPendiente` está en una lista explícita; un lector nuevo falla hasta clasificarse (esto cubre a los
lectores que nunca mencionan columnas USD).

## 6. Qué se implementa ahora (neutral) y qué queda bloqueado

**Implementado en esta tanda (no cambia comportamiento; sin forma de crear un crédito en dólares):** enum y columnas
(migración aditiva `Credito_Dolarizacion_Fase4_Modelo`, aplicada y revertida solo en la base de laboratorio),
`CreditoDolaresCalculador` + pruebas de propiedades, `DeudaCreditoCalculador` (rama pesos idéntica a hoy; rama dólares
probada en unidad), guarda `CreditoModalidadGuard.ExigirPesosFijos`, restricciones CHECK probadas en SQLite y SQL
Server, y dos pruebas de arquitectura (columnas confinadas e inventario de lectores). **Aún no:** la compuerta
`ICompuertaCreditosDolarizados` y su flag (se cablean junto con el otorgamiento en 4.2: hoy no hay ningún camino que
cree un crédito en dólares, y esa ausencia es la garantía).

**Bloqueado:** otorgar crédito en dólares y plantillas de contrato/pagaré (C-00, C-12 textos); cualquier asiento,
nota o criterio fiscal (C-13); tasa de punitorio propia (C-07 tasa); aceptación del cliente (forma = asesor);
cancelación anticipada, reversos, devoluciones y acuerdos (C-06, C-09, C-11); producción/Ubuntu/migraciones reales.

## 7. Concurrencia y consistencia

Cobro = una transacción (ya existente: `CreditoConcurrencia`): relectura de la cuota con `RowVersion`, recálculo del
saldo en USD dentro de la transacción, `PagoCuota` + `MovimientoCaja` + cuota dentro de la misma transacción (hoy hay varios `SaveChanges` dentro de ella). Doble envío:
Doble envío: **hoy el cobro manual no es idempotente** (`OperacionExternaId` es NULL y su índice único solo cubre no
nulos; lo que protege es la transacción serializable, el bloqueo del crédito y `RowVersion`). El cobro en dólares
agrega un identificador de intención generado en la vista previa y devuelto en la confirmación (se guarda en
`OperacionExternaId`); un reintento recupera el resultado anterior en vez de cobrar de nuevo. Cambio de cotización entre vista previa y confirmación: rechazo y re-aceptación.
Sobrepago: rechazo. Rechazo ⇒ ningún cambio parcial (transacción).

## 7 bis. Punitorios: circuito completo (condición de 4.4)

`PunitorioAplicado` (y sus snapshots), `PunitorioService.ConstruirEntrada/ResolverMontoPagadoAplicacion` y
`PunitorioCalculator.Calcular` reconstruyen saldos históricos con `MontoTotal` e `ImporteAplicadoCuota`/`Punitorio`.
Para créditos en dólares esa cadena debe trabajar en USD de punta a punta: columnas `*Usd` en `PunitorioAplicado`,
reconstrucción con `ImporteAplicadoCuotaUsd` y moneda explícita en cada entrada. Mientras no exista, los punitorios
sobre créditos en dólares **se rechazan** (`ExigirPesosFijos`). Tasa: sin definir (C-07).

## 7 ter. Plan convertido (aclaración de C-02)

`SimularPlanCredito` recibe total, anticipo y gastos y devuelve el total del plan aparte de las cuotas. En USD se invoca
con el **capital ya convertido** como total, anticipo 0 y los gastos administrativos convertidos con **la misma
cotización de origen** (una sola conversión); el tratamiento contable de intereses y gastos en dólares queda
**pendiente del contador** (C-02) y no se activa antes.

## 8. Plan

4.1 modelo + servicio de deuda (esta tanda, neutral) → 4.2 otorgamiento/simulación (lab; requiere textos del asesor
para contrato) → 4.3 cobros → 4.4 mora/punitorios/cupo/reportes → 4.5 documentación/permisos/habilitación →
4.6 pruebas integrales + revisión independiente.
