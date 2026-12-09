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
- `AcreditarPago(pesos, cot, saldoUsd, usdPreviosMismoTipoCambio)` (parcial, C-03). **Criterio de redondeo de pagos
  fraccionados — sujeto a validación contable.** El costo en pesos de acreditar `x` dólares es el *incremento del redondeo
  acumulado a la misma cotización*: `PesosDeLaCorrida(previos, x, c) = R((previos + x)·c) − R(previos·c)`, con `R` = redondeo
  al centavo (away from zero). Consecuencias:
  - **A igualdad de cotización, dividir un pago nunca cuesta más que el pago único**: la suma de los pagos de una corrida es
    exactamente `R(total·c)` (se telescopa). Antes se redondeaba cada pago por separado y dos pagos de US$ 0,01 a 1.234,50
    costaban $ 24,70 contra $ 24,69 de uno de US$ 0,02.
  - **Cotizaciones distintas:** cada *corrida* (los pagos aplicados con exactamente la misma cotización sobre la misma cuota) se
    redondea por separado; `previos` solo suma `ImporteUsdAcreditado` de pagos `Aplicado` con `TipoCambioCobro` idéntico. Los importes
    ya cobrados **no se recalculan ni se modifican**: el pago nuevo no mira los pesos históricos, solo los dólares de su corrida.
  - Orden de evaluación: (1) si `pesos − costo(saldo) > 0,01` ⇒ rechazo (sobrepago); (2) si `costo(saldo) − pesos ≤ 0,01` ⇒ cancela el
    saldo exacto y registra `costo(saldo)` (misma tolerancia de $ 0,01 que el cobro en pesos); (3) si no, parcial: los máximos
    centavos de dólar cuyo costo no supera lo entregado; `usd < 0,01` ⇒ rechazo; se cobra solo el costo (lo que sobra no se cobra).
  - **Aprobado técnicamente el 2026-12-02 (sujeto a validación contable):** no cobrar el sobrante, rechazar pagos < US$ 0,01, redondeo acumulativo a igual cotización, sin recalcular históricos.
  - Lo que un contador puede preferir distinto (a ratificar): el sobrante de un parcial se devuelve (hoy) en vez de acumularse
    como crédito del cliente; y un pago más chico que un centavo de dólar se rechaza.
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

## 6 bis. Aislamiento y protección de bases reales (verificado 2026-12-02)

- **Estado efectivo de la configuración en esta máquina:** `Database:AllowMigrations` no está definido (appsettings, user-secrets ni
  entorno), `Database:InitializeOnStartup=false` y la cadena de los user-secrets apunta a la base real. El arranque normal **no migra**:
  `MigracionesGuard` corta si hay migraciones pendientes sobre una base con historial. (La nota anterior que decía que la app migra sola
  al iniciar era demasiado pesimista.)
- **Refuerzo de esta rama:** la migración `Credito_Dolarizacion_Fase4_Modelo` queda bloqueada por `MigracionesGuard.ExigirHabilitacionFase4`
  aunque se active `AllowMigrations=true` o el modo `--migrate`: solo corre en la base `TheBuryDolar_f4` o con
  `Database:AllowDolarizacionFase4=true`, nombrada a propósito. Bases nuevas o vacías (CI, instalaciones nuevas) no se ven afectadas.
- **DDL de la fase 4 (CLI de EF y cualquier ejecución):** `GuardDdlFase4Interceptor` bloquea los comandos que agregan sus columnas
  contra toda base con usuarios cargados que no sea `TheBuryDolar_f4` en `(localdb)\MSSQLLocalDB` (o sin `Database:AllowDolarizacionFase4=true`);
  una base nueva o vacía (CI, instalación nueva) no se ve afectada. Probado con `dotnet ef database update` sobre una copia: bloquea sin la
  clave y aplica con ella.
- **Laboratorio independiente:** base `TheBuryDolar_f4` (LocalDB), distinta de `TheBuryDolar_dev` (fases 1 a 3, que quedó en su estado
  original). El archivo marcador local `.laboratorio-dolarizacion` (ignorado por Git) nombra la base en su primera línea; solo se aceptan
  nombres de una lista cerrada (`LaboratorioGuard.BasesConocidas`), nunca la real ni otra arbitraria. El interceptor rechaza cualquier
  conexión a otra base.
- **Compuerta (`ICompuertaCreditosDolarizados`)**: abre solo con (1) Development + `TheBuryDolar_f4`, (2) cero lectores de deuda pendientes
  de adaptar (`LectoresDeDeudaEnDolares`), (3) flag de SuperAdmin `ConfiguracionMoneda.CreditosEnDolaresHabilitados` y (4) cotización
  vigente. Hoy está cerrada por (2). La barrera de guardado también valida la moneda del padre (consulta el crédito o la cuota si no están rastreados) y rechaza cambios de datos en dólares sobre cobros ya guardados. **Barrera de guardado** (`CreditosDolaresSaveGuard` en `AppDbContext`): sin que la compuerta haya
  autorizado el contexto, no se guarda ningún dato de crédito, cuota o cobro en dólares; nunca se guarda una mezcla de monedas ni un
  cambio de modalidad.
- **Autorización por operación:** `ICompuertaCreditosDolarizados.AutorizarAsync(operacion, …)` autoriza **otorgar** o **cobrar**, no ambas: otorgar da de alta créditos y cuotas;
  cobrar registra cobros (`PagoCuota`) y puede actualizar saldos y estados. Con una cotización vencida solo se puede **cobrar**, y únicamente con la autorización expresa de un
  SuperAdmin con motivo (`AutorizacionCotizacionVencida`, C-01 B); sin ninguna cotización válida no se cobra. Las modificaciones de datos en dólares se detectan solo cuando la
  propiedad tiene o tenía un valor (un `Update()` completo de una entidad en pesos no es un cambio en dólares).
- **Filtro de consulta `SoloPesosFijos`:** todo lector que no pidió dólares con `ConCreditosEnDolares()` no ve créditos en dólares ni
  sus cuotas, cobros, punitorios, acuerdos, alertas o contratos (incluidos `Include`). Para créditos en pesos la condición es siempre
  verdadera. Es el reemplazo de adaptar 60+ sitios de consulta uno por uno: lo no adaptado queda ciego, no equivocado. Adaptar un lector
  = cambiar su estado en `LectoresDeDeudaEnDolares` a `Adaptado` con el opt-in y la lógica en dólares.

## 6 ter. Qué es una columna en pesos de un crédito en dólares (definición para 4.2)

- `Credito.TotalAPagar` y `Cuota.MontoCapital/MontoInteres/MontoTotal`: **equivalente congelado al origen**, solo informativo (qué se pactó en pesos al otorgar). **No es deuda.**
- `Cuota.MontoPagado`: **pesos efectivamente cobrados** (suma de `PagoCuota.ImporteTotal`); es el dato histórico para cobranza y reportes (C-14). Nunca se compara con `MontoTotal`.
- La deuda de un crédito en dólares se lee **siempre** de las columnas `*Usd`, y su equivalente en pesos con `ValuacionDeuda` (cotización del día; si nunca hubo una,
  la de origen del crédito).

## 6 quater. Estado de los lectores (2026-12-02)

La fuente de verdad es `LectoresDeDeudaEnDolares`. **Adaptados y probados:** cupo (`CreditoDisponibleService`), validación de ventas (saldo propio y cupo contra un
crédito), simulación (`CreditoSimulacionVentaService`, solo con la compuerta abierta y una cotización vigente, sin gastos), proyección del plan, ViewModels y mapeos,
reporte de morosidad. **Rechazan expresamente:** punitorios (C-07, falta tasa y cláusula) y acuerdos de pago (C-09). **Parciales (siguen pendientes):** Dashboard
(KPIs de deuda, listas y morosidad listos; faltan efectividad de cobranza y cobranza por mes), Mora (acuerdos rechazados; falta el proceso de mora, alertas y bloqueos),
baja de clientes (protegida), `CreditoService` (cobro rechazado explícitamente; faltan estado de cuotas vencidas, cobros y saldo). **Sin adaptar:** documentos,
contratos, Caja, controladores y vistas (4.2–4.5). Mientras quede alguno pendiente la compuerta no abre.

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
