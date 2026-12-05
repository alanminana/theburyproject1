# Fase 4.9 — Venta comercial en dólares

Rama `task/dolarizacion-fase49-20261205`, desde `30aa47f6` (fase 4.8 congelada). Laboratorio propio: base `TheBuryDolar_f49`, app en `:5248`.
No se fusionó, no se desplegó, no se migró ninguna base real. La revaluación automática sigue desactivada.

## Qué cambia para el usuario

- **Moneda de la venta.** El asistente de ventas tiene un selector «Pesos (ARS) / Dólares (USD)». La preferencia de visualización del usuario solo
  *sugiere* la moneda de una venta nueva; las ventas existentes conservan la suya. Si las ventas en dólares no están disponibles (compuerta del
  laboratorio cerrada o sin cotización vigente) el selector no aparece y la moneda viaja en un campo oculto: guardar nunca cambia la moneda de una venta.
- **Importes en las dos monedas.** Precio unitario de cada línea con su equivalente en US$, total en dólares y equivalente en pesos (lo que se
  factura), cotización con fuente y fecha. En una venta en pesos se muestra el equivalente en dólares como dato informativo.
- **Pacto.** Al confirmar y facturar queda fijo el total en US$, la cotización (oficial comprador vigente), su fuente, fecha e identificador. La
  factura se emite en pesos y guarda su propia cotización. Detalle, listado, Dashboard, Excel y comprobante muestran la moneda comercial.
- **Cobro de contado.** Al confirmar: efectivo en pesos o dólares billete, transferencia, débito, crédito o Mercado Pago. Con billetes, los
  dólares deben cubrir el total pactado en US$; el excedente vuelve en pesos (caja multimoneda de la fase 4.8).
- **Financiación con crédito personal (D49-P1, lote 5).** Una venta en USD se puede financiar con el motor de créditos existente. El anticipo se
  paga en pesos o en dólares billete; el capital a financiar en US$ es el total pactado menos el anticipo. Ver «Financiación».
- **Presupuestos en USD (lote 6).** El cotizador tiene «Moneda del presupuesto: Pesos / Dólares». Ver «Cotizador y presupuestos».
- **Vendedor y cajero (lote 7).** El vendedor prepara presupuestos y ventas en la caja de su padrón que abrió el cajero; confirmar y cobrar siguen
  exigiendo un turno propio. Ver «Circuito vendedor / cajero».

## Lote 1 — correcciones previas

| Defecto | Corrección |
|---|---|
| El selector global convertía importes que no debía (históricos, fiscales, cotizaciones, movimientos reales de caja) | La conversión pasó a ser explícita: solo se convierte lo que declara `data-moneda-cotizacion`, `data-moneda-convertible="vigente"` o las pantallas de precios de catálogo. Todo lo demás queda en pesos. |
| «Confirmar y facturar» no era idempotente: un reintento podía duplicar venta, factura, stock o cobro | `IVentaService.ConfirmarYFacturarAsync`: confirmación + factura en una transacción, bajo los locks de cliente y venta, con clave de envío (`Venta.ClaveConfirmacion`, índice único filtrado). Un reintento con la misma clave no repite nada; si la factura falla se revierte todo. |

## Decisiones aplicadas

| Decisión | Aplicación |
|---|---|
| VP-01 alcance | Contado cobrado al confirmar y, desde el lote 5, crédito personal (D49-P1). |
| VP-02 datos | Columnas en `Ventas` (`MonedaComercial`, `TotalPactadoUsd`, `CotizacionPactada`, `CotizacionPactadaId`, `CotizacionPactadaFuente`, `CotizacionPactadaFechaUtc`) y en `Facturas` (`CotizacionFactura*`, `TotalPactadoUsd`). Migraciones aditivas; las ventas anteriores quedan en ARS (default 0). |
| VP-03 cálculo | `TotalPactadoUsd = round2(total a cobrar en pesos ÷ cotización)`. Ver D49-01 para el catálogo dolarizado. |
| VP-04 cotización del pacto | Oficial comprador **vigente** (una desactualizada no habilita ventas ni presupuestos en USD). |
| VP-05 factura | Contado: confirmar y facturar en el mismo paso. Crédito: se factura después de configurar el plan, con la cotización del pacto (criterio provisorio, ver D49-P1). |
| VP-08 reportes | Totales en pesos (fiscales) y lo pactado en US$ aparte; nunca se suman pesos y dólares. |
| VP-10 atomicidad | Resuelta en el lote 1. |

## Decisiones del equipo (técnicas, revisables)

- **D49-01 (VP-03 bis) — precio publicado en USD.** Con el catálogo dolarizado, una línea con precio publicado en US$ (lista vigente o producto)
  se vende a ese precio al centavo y sus pesos son `US$ × cotización del pacto`. El catálogo no se toca (no hay revaluación). Los productos sin
  precio en US$ y los servicios (armado, envío) se convierten desde pesos. Se descartó pactar a la cotización aplicada del catálogo porque
  generaba diferencias de cambio en caja.
- **D49-02 — reconfirmación.** El formulario envía la cotización con la que se mostraron los importes (`CotizacionPactoMostradaId`). Si al
  guardar es otra, no se guarda nada y se vuelve a mostrar con la vigente. Al confirmar, si la cotización del pacto dejó de ser la vigente, no se
  confirma. Un cambio de precios por la cotización nueva pasa por la confirmación de importes D-06 existente.
- **D49-03 — cobertura con billetes.** Se mide en US$ contra el total pactado (no contra su equivalente en pesos redondeado). Vuelto =
  `(US$ recibidos − US$ pactados) × cotización`, en pesos, con el tope de vuelto de la fase 4.8.
- **D49-04 — sin cobros posteriores ni mixtos.** Una venta de contado en USD no admite recepciones de dólares posteriores ni pagos mixtos.
- **D49-05 — medios admitidos.** Efectivo, transferencia, tarjeta de débito, tarjeta de crédito, Mercado Pago y, desde el lote 5, crédito
  personal. Cheques, cuenta corriente y nota de crédito siguen bloqueados con un mensaje explícito.

## Financiación de ventas en USD (D49-P1, lote 5)

Criterios aplicados según la autorización. Ninguno es un criterio contable definitivo.

1. **Motor único.** Se reutiliza el otorgamiento de créditos de las fases 4 a 4.7: modalidades «cuotas fijas en pesos» y «cuotas en dólares», tasa,
   gastos y punitorios del plan. No hay modalidades nuevas.
2. **Anticipo en pesos o en dólares billete.** En pesos: su equivalente en US$ es `round2(pesos ÷ cotización del pacto)`. En billetes: los pesos
   son `round2(US$ × cotización)` y los US$ se cobran al confirmar, en la caja en dólares (movimiento «anticipo del crédito», con su contrapartida
   en pesos de la fase 4.8). Una sola conversión, a la cotización del pacto. Recibirlos es un cobro en dólares: exige la caja en dólares
   disponible y el permiso `caja.movements`, igual que el contado, antes de cualquier efecto.
3. **Capital en US$ = total pactado − anticipo en US$.** No se vuelve a convertir el capital pactado con otra cotización.
   El crédito guarda `AnticipoPactoUsd`, `AnticipoBilletePactoUsd` y `CotizacionPactoVentaId`
   (migración `Moneda_Fase49_FinanciacionUsd`, CHECK `CK_Creditos_AnticipoPactoUsd` y FK restrictiva).
4. **Cotización rectora.** La del pacto de la venta. Si al configurar o confirmar ya no es la vigente, no se otorga nada y se pide reconfirmar
   (D49-02); un anticipo en billetes en una venta en pesos se rechaza.
5. **Factura.** En pesos, con la cotización del pacto (criterio **provisorio de laboratorio**, pendiente del contador).
6. **Coherencia.** Venta, crédito, anticipo, caja y factura usan la misma cotización. Si falla la recepción de los billetes se revierte todo.
7. **Corrección incluida.** Una venta a crédito en USD con cuotas en dólares no se podía facturar: el filtro global «solo pesos» ocultaba el crédito.
   La validación previa a facturar ahora lo lee con `ConCreditosEnDolares()`.

## Cotizador y presupuestos (lote 6)

- **Moneda del presupuesto.** Selector «Pesos / Dólares» en el cotizador. La preferencia global de visualización solo elige el valor inicial;
  el cambio es explícito y recalcula. En el paso «Cotizar» del asistente de ventas no aparece: ahí la moneda la elige la venta.
- **Mismo motor.** `CotizacionPagoCalculator` calcula como siempre en pesos. En USD, con el catálogo dolarizado manda el precio publicado en US$
  (pesos = su equivalente a la cotización vigente); sin precio publicado, el precio en pesos convertido a US$ al centavo, y los pesos de la línea
  salen de ese US$ (así guardar y convertir con la misma cotización dan el mismo total). Cada opción de pago trae su total en US$.
  Sin caja en dólares disponible o sin cotización vigente no se calcula en dólares.
- **Se muestra:** total en US$, cotización con fuente y fecha (hora comercial), precio en US$ de cada línea y de cada opción, y en el detalle del
  presupuesto el bloque «Presupuesto en dólares».
- **Al guardar** quedan fijos los US$ de cada línea (`PrecioUnitarioPactadoUsd`), el total en US$ y la cotización
  (migración `Moneda_Fase49_PresupuestoUsd` con CHECK y FK). Si la cotización cambió desde que se mostró, no se guarda y se pide reconfirmar.
  El guardado toma el lock de carga manual (que también toma la publicación automática) antes de calcular y lo mantiene hasta el commit.
- **Al convertir** se crea una venta en USD **sin confirmar** (se confirma y factura desde la venta, donde se elige el cobro). Con el precio
  cotizado se conservan los US$ de cada línea y sus pesos salen de la cotización de la conversión. La vista previa compara en US$ y avisa si cambió
  la cotización; la conversión pide reconfirmar con la vigente (bajo el lock de carga manual, revalidado en la transacción). El presupuesto original
  no se modifica.

## Circuito vendedor / cajero (lote 7)

Validado con los roles del laboratorio, sin ampliar permisos y sin SuperAdmin.

| Paso | Rol | Resultado |
|---|---|---|
| Presupuesto en USD: simular, guardar, ver detalle | Vendedor | OK |
| Convertir el presupuesto en venta (reconfirmación de cotización) | Vendedor | OK. La venta convertida se abre en su detalle cuando el usuario no tiene `ventas.update` (antes iba a «Editar» y daba acceso denegado). |
| Alta de venta sin turno propio | Vendedor del padrón | OK: usa el turno abierto hoy de una caja de su padrón (`AperturaParaPrepararVenta`). Fuera del padrón, rechazado. |
| Editar la venta en el asistente (moneda, plan, crédito) | Vendedor | **No disponible**: el rol del seed no tiene `ventas.update`. Pendiente del propietario. |
| Confirmar y cobrar | Vendedor sin turno propio | Rechazado (confirmar exige el turno PROPIO). |
| Confirmar y editar | Cajero | Sin acciones (el rol del seed no tiene `ventas.create` ni `ventas.update`). |
| Autorizar, configurar el crédito, confirmar, facturar | Administrador con turno propio | OK. La venta queda en la caja de quien confirma. |

Con los roles del seed, **ningún rol operativo completa solo una venta**: el vendedor no abre caja y el cajero no crea ventas. Hace falta un
Gerente o Administrador con turno, o una decisión del propietario sobre los permisos (ver pendientes).

## Pendientes que deciden otros (no se asumió ninguna regla)

| Tema | Quién decide | Estado en el sistema |
|---|---|---|
| VP-06 diferencia de cambio | Contador (C-13) | No se generan diferencias: pacto, anticipo, factura y cobro usan la misma cotización. |
| VP-07 devoluciones y notas de crédito de ventas en USD | Contador + propietario | **Bloqueadas** en `DevolucionService` con un mensaje (verificado en el navegador). |
| Cotización de facturación de una venta financiada | Contador | Provisorio: la del pacto. |
| Pagos mixtos (parte en pesos, parte en dólares) | Propietario + contador | Bloqueados (D49-04); el anticipo es en pesos **o** en billetes. |
| Mención del pacto en US$ en la factura fiscal | Contador | Solo en el comprobante interno («Operación pactada en US$ …»). |
| Permisos del circuito: vendedor sin `ventas.update` (no edita en el asistente) y cajero sin `ventas.create` (no confirma) | Propietario | Sin cambios de permisos. |
| Permiso del paso previo del cotizador (`ventas.update`) frente a confirmar (`ventas.create`) | Propietario | Divergencia preexistente, solo documentada. |
| Convertir y confirmar en un paso desde el cotizador en USD | Propietario | Bloqueado: el presupuesto en USD se convierte sin confirmar. |
| Cuenta corriente y cheques en USD | Propietario + contador | Bloqueados. |

## Garantías técnicas

- **Inmutabilidad.** `VentaPactoUsdSaveGuard` (en el punto único de guardado) impide cambiar el pacto de una venta confirmada, facturada o
  entregada, la cotización de una factura emitida y el anticipo pactado de un crédito otorgado.
- **Base.** CHECK `CK_Ventas_*`, `CK_Facturas_CotizacionFactura`, `CK_Creditos_AnticipoPactoUsd`, `CK_Cotizaciones_MonedaComercial`,
  `CK_Cotizaciones_PactoSoloUsd`, `CK_Cotizaciones_PactoUsdCompleto` y `CK_CotizacionDetalles_PrecioPactadoUsd`; FK restrictivas a `CotizacionesDolar`.
  La migración `Moneda_Fase49_PactoUsdSinNulos` exige `IS NOT NULL` en los CHECK de pacto completo de ventas y presupuestos (una comparación
  sobre NULL no los hacía cumplir).
- **Concurrencia.** Confirmar y facturar toma los locks cliente → venta (y crédito → venta → apertura para facturar) en una transacción, con la clave
  de envío como idempotencia. La conversión de un presupuesto en USD toma el lock de carga manual de cotizaciones y revalida la vigente dentro de la
  transacción; guardar un presupuesto en USD toma el mismo lock (USD-06).
- **Idempotencia.** Reutilizar la clave de «Confirmar y facturar» con datos incompatibles (otra venta, otro cobro, cobro nuevo, otro tipo de
  factura) se rechaza sin efectos (`VentaService.MensajeClaveConfirmacionReutilizada`).

## Matriz de aceptación

| # | Criterio | Evidencia | Resultado |
|---|---|---|---|
| 1 | El selector global no convierte importes fiscales, históricos ni movimientos de caja | Lote 1 (opt-in); observaciones de la venta marcadas fijas (lote 7) | OK |
| 2 | Reintento de «Confirmar y facturar» sin duplicados | SQLite; SQL CYF-01/02/03; USD-01 | OK |
| 3 | Moneda ARS/USD, total pactado, cotización con fuente/fecha/id | Pruebas; navegador (ventas 23, 25, 26) | OK |
| 4 | Cotización de facturación independiente | FA-B-000004 (venta 26) con cotización 63 | OK |
| 5 | Trazabilidad inmutable | `VentaEnUsd_ConfirmadaElPactoEsInmutable`, `Pacto_ConfirmadoEsInmutable_…` | OK |
| 6 | Migraciones aditivas | USD-03, USD-04, USD-05 (SQL Server) | OK |
| 7 | Preferencia global solo sugiere; cambio explícito | Navegador: asistente y cotizador | OK |
| 8 | Precios, totales y equivalente en la otra moneda | Navegador 1440/768/390 | OK |
| 9 | Reconfirmación ante cambio de cotización | Pruebas de venta, crédito y presupuesto; navegador (presupuesto 17: 1960 → 1970) | OK |
| 10 | VP-03: precio publicado en US$ sin revaluación | Navegador: US$ 12,41 se mantiene a 1960 y 1970 | OK |
| 11 | Contado cobrado al confirmar en pesos o billetes | Pruebas; navegador (venta 23) | OK |
| 12 | Factura en pesos | Comprobantes | OK |
| 13 | Cobro atómico y recuperación ante fallo | `ConfirmarYFacturar_SiLaFacturaFalla…`; `Pacto_SiFallaLaRecepcionDeLosBilletes_…` | OK |
| 14 | Financiación: anticipo en pesos | Prueba; navegador (venta 25: $ 5.000 = US$ 2,54, capital US$ 9,87, caja en pesos) | OK |
| 15 | Financiación: anticipo en billetes | Prueba con conciliación; navegador (venta 26: US$ 5 = $ 9.850, capital US$ 8,07, caja en dólares + contrapartida en pesos) | OK |
| 16 | Financiación: modalidad cuotas en dólares | `Pacto_AnticipoEnPesos_EnDolares_…`, `Pacto_AnticipoEnBilletes_EnDolares_…` | OK en pruebas; **NO VALIDADA en el navegador** (la oferta en dólares no estaba disponible para ese crédito en el laboratorio) |
| 17 | Redondeos del pacto | Theory de redondeo (3 casos); simulador | OK |
| 18 | Cuenta corriente y cheques en USD bloqueados | `VentaEnUsd_ConMedioSinReglasEnDolares_SeRechaza` | OK |
| 19 | Devoluciones de ventas en USD bloqueadas (VP-07) | Bloqueo en `DevolucionService`; navegador (venta 23) | OK (bloqueo) |
| 20 | Reportes, Dashboard, exportación y comprobante por moneda | Navegador (ronda anterior) | OK |
| 21 | Presupuesto en USD: simular, guardar, detalle | Pruebas del simulador; navegador (COT-20261205-0001) | OK |
| 22 | Presupuesto en USD: convertir conservando US$ y reconfirmando | `CotizacionConversionUsdTests`; navegador (venta 25) | OK |
| 23 | Idempotencia con datos incompatibles | 4 pruebas `MismaClave_…` / `ClaveDeOtraVenta` | OK |
| 24 | Vendedor del padrón prepara en la caja del cajero | `Circuito_…`; navegador | OK |
| 25 | Vendedor no confirma ni cobra; cajero no confirma | `Circuito_…`; navegador | OK |
| 26 | Vendedor edita la venta en el asistente | — | **PENDIENTE** de decisión de permisos |
| 27 | Cierre de caja concilia pesos y dólares | Navegador: cierre del turno 10 ($ 20.000 y US$ 100, sin diferencias) | OK |
| 28 | Regresión completa | Ver «Pruebas ejecutadas por Claude» | OK |
| 29 | Anticipo en billetes exige `caja.movements` | `Pacto_AnticipoEnBilletes_SinPermisoDeMovimientosDeCaja_NoConfirma_NiMueveCaja` | OK |
| 30 | Guardar y convertir con la misma cotización conservan el total (sin precio publicado) | `Usd_SinPrecioPublicado_ElTotalEsLaSumaDeLosPreciosAlCentavo_…` | OK |
| 31 | Guardar un presupuesto en USD no se intercala con una cotización nueva | SQL USD-06 | OK |
| 32 | La base rechaza un pacto con cotización o total NULL | SQL USD-05 ampliada | OK |

## Pruebas ejecutadas por Claude

Sobre el código final (antes del commit):

| Ejecución | Resultado |
|---|---|
| Suite completa (`dotnet test`) | 10.013 superadas, 0 con error, 304 omitidas (las de SQL Server sin el gate, y omisiones preexistentes) |
| Clases focalizadas de la fase (otorgamiento, simulador, conversión, presupuestos, cobro en dólares) | 291/291 |
| SQL Server LocalDB, todas las clases de `Concurrency` (`QA_RELEASE_TURNO=1`, en 6 lotes) | 289 superadas, 31 omitidas por su propio gate, 1 con error **esperado**: `CancelarVsPagoLockModelSqlServerTests.I4` es un modelo del TOCTOU histórico marcado «FAIL esperado» (la corrección real la cubre `CancelarVsPagoServiciosRealesSqlServerTests`, que pasa) |

Incidente de entorno: con C: lleno, la primera corrida SQL falló por «PRIMARY filegroup is full». Se borraron solo los catálogos efímeros de
estas pruebas y se corrió por lotes. No es un defecto del código.

## Verificaciones propias en el navegador (laboratorio `:5248`)

Las cotizaciones 62 ($ 1.960) y 63 ($ 1.970) son cargas manuales de prueba del laboratorio, no datos reales.

- **Vendedor (1440/768/390):** cotizador en USD sugerido por su preferencia; línea a US$ 12,41 = $ 24.323,60 (1960) y $ 24.447,70 (1970);
  presupuesto COT-20261205-0001 guardado y su detalle; conversión con la cotización cambiada: aviso en la vista previa, rechazo y reconfirmación;
  venta 25 abierta en su detalle; alta en la caja del padrón (sin turno propio); sin acciones de confirmar ni cobrar.
- **Cajero:** detalle sin confirmar ni editar; «Editar» da acceso denegado.
- **Administrador (turno propio):** venta 26 cambiada a USD + crédito personal (confirmación de importes D-06), autorización, configuración con
  anticipo de US$ 5 billete, contrato, confirmación y factura FA-B-202612-000004 a la cotización del pacto. Venta 25 con anticipo de $ 5.000.
  Base: créditos, cuotas, movimientos de caja en pesos y en dólares y factura coinciden con lo esperado.
- **Defectos encontrados y corregidos en esta ronda:** el selector de moneda del presupuesto aparecía en el paso «Cotizar» del asistente y en
  mobile quedaba tapado por la franja de totales; la tarjeta de la línea mostraba el precio en pesos del catálogo; la fecha de la cotización salía
  en la hora equivocada (fecha sin «Z»); la vista previa de la conversión comparaba pesos (marcaba «precio cambió» sin cambio en US$); las
  observaciones de la venta convertida se convertían a la cotización del día; el campo «US$» del anticipo tapaba el número; el bloque de
  dólares recibidos describía el anticipo como pago total; la venta convertida llevaba al vendedor a «Editar» (acceso denegado).
- Preexistente, no de esta fase: el total de la venta se redondea a pesos enteros ($ 25.747,90 → $ 25.747) también en pesos.

## Revisión independiente (Codex)

Protocolo N2 (registro fuera del repo: `_agent-coord/theburyproject1/reviews/20261205-0800-dolarizacion-fase49-venta-usd.md`). Codex trabajó
en solo lectura; el hash del árbol de trabajo fue el mismo antes y después de cada revisión.

| Job | Resultado |
|---|---|
| Consulta de plan del cierre (task-mxakmg7x) | Riesgos incorporados al plan |
| Revisión adversarial sobre e068b4e7 + cambios (review-mxao9ttg) | needs-attention: 1 high, 3 medium, todos confirmados y corregidos |
| Re-revisión enfocada en las correcciones | approve, sin hallazgos |

| ID | Hallazgo | Corrección |
|---|---|---|
| F1 (high) | El anticipo en billetes del crédito no exigía `caja.movements` | Se exige antes de cualquier efecto, como en el contado |
| F2 | Sin precio publicado en US$, guardar y convertir con la misma cotización daban totales distintos | Los pesos de la línea salen del US$ al centavo |
| F3 | Guardar un presupuesto en USD no se serializaba con la publicación de cotizaciones | Lock de carga manual desde antes de calcular hasta el commit (USD-06) |
| F4 | Los CHECK de pacto completo aceptaban NULL | Migración `Moneda_Fase49_PactoUsdSinNulos` (presupuestos y ventas) |
