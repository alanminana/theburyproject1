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
- **Cobro.** Contado completo al confirmar: efectivo en pesos o dólares billete, transferencia, débito, crédito o Mercado Pago. Con billetes, los
  dólares deben cubrir el total pactado en US$; el excedente vuelve en pesos (caja multimoneda de la fase 4.8).

## Lote 1 — correcciones previas

| Defecto | Corrección |
|---|---|
| El selector global convertía importes que no debía (históricos, fiscales, cotizaciones, movimientos reales de caja) | La conversión pasó a ser explícita: solo se convierte lo que declara `data-moneda-cotizacion`, `data-moneda-convertible="vigente"` o las pantallas de precios de catálogo. Todo lo demás queda en pesos. |
| «Confirmar y facturar» no era idempotente: un reintento podía duplicar venta, factura, stock o cobro | `IVentaService.ConfirmarYFacturarAsync`: confirmación + factura en una transacción, bajo los locks de cliente y venta, con clave de envío (`Venta.ClaveConfirmacion`, índice único filtrado). Un reintento con la misma clave no repite nada; si la factura falla se revierte todo. |

## Decisiones aplicadas

| Decisión | Aplicación |
|---|---|
| VP-01 alcance | Solo contado cobrado al confirmar. |
| VP-02 datos | Columnas en `Ventas` (`MonedaComercial`, `TotalPactadoUsd`, `CotizacionPactada`, `CotizacionPactadaId`, `CotizacionPactadaFuente`, `CotizacionPactadaFechaUtc`) y en `Facturas` (`CotizacionFactura*`, `TotalPactadoUsd`). Migraciones aditivas; las ventas anteriores quedan en ARS (default 0). |
| VP-03 cálculo | `TotalPactadoUsd = round2(total a cobrar en pesos ÷ cotización)`. Ver D49-01 para el catálogo dolarizado. |
| VP-04 cotización del pacto | Oficial comprador **vigente** (una desactualizada no habilita ventas en USD). |
| VP-05 factura | Confirmar y facturar en el mismo paso; la factura guarda su cotización (hoy igual a la del pacto). |
| VP-08 reportes | Totales en pesos (fiscales) y lo pactado en US$ aparte; nunca se suman pesos y dólares. |
| VP-10 atomicidad | Resuelta en el lote 1. |

## Decisiones nuevas del equipo (técnicas, revisables)

- **D49-01 (VP-03 bis) — precio publicado en USD.** Con el catálogo dolarizado, una línea con precio publicado en US$ (lista vigente o producto)
  se vende a ese precio al centavo y sus pesos son `US$ × cotización del pacto`. El catálogo no se toca (no hay revaluación). Los productos sin
  precio en US$ y los servicios (armado, envío) se convierten desde pesos. Se descartó pactar a la cotización aplicada del catálogo porque
  generaba diferencias de cambio en caja.
- **D49-02 — reconfirmación.** El formulario envía la cotización con la que se mostraron los importes (`CotizacionPactoMostradaId`). Si al
  guardar es otra, no se guarda nada y se vuelve a mostrar con la vigente. Al confirmar, si la cotización del pacto dejó de ser la vigente, no se
  confirma. Un cambio de precios por la cotización nueva pasa por la confirmación de importes D-06 existente.
- **D49-03 — cobertura con billetes.** Se mide en US$ contra el total pactado (no contra su equivalente en pesos redondeado). Vuelto =
  `(US$ recibidos − US$ pactados) × cotización`, en pesos, con el tope de vuelto de la fase 4.8.
- **D49-04 — sin cobros posteriores ni mixtos.** Una venta en USD no admite recepciones de dólares posteriores ni pagos mixtos.
- **D49-05 — medios admitidos.** Efectivo, transferencia, tarjeta de débito, tarjeta de crédito y Mercado Pago. Cheques, cuenta corriente, nota de
  crédito y crédito personal quedan bloqueados con un mensaje explícito.

## Pendientes que deciden otros (no se asumió ninguna regla)

| Tema | Quién decide | Estado en el sistema |
|---|---|---|
| VP-06 diferencia de cambio | Contador (C-13) | No se generan diferencias: el pacto, la factura y el cobro usan la misma cotización. |
| VP-07 devoluciones y notas de crédito de ventas en USD | Contador + propietario | **Bloqueadas** en `DevolucionService.CrearDevolucionAsync` con un mensaje. |
| Pagos mixtos (parte en pesos, parte en dólares) | Propietario + contador | Bloqueados (D49-04). |
| Mención del pacto en US$ en la factura fiscal | Contador | Solo en el comprobante interno («Operación pactada en US$ …»). |
| **D49-P1 Financiación de ventas en USD (lote 5)** | Propietario + contador | Bloqueada. Ver abajo. |
| Presupuestos/cotizador en USD | Propietario | Los presupuestos siguen en pesos; ver «Cotizador». |

### Lote 5 — análisis de la financiación

El motor de créditos en dólares de las fases 4 a 4.7 ya otorga un crédito en USD sobre una venta en pesos. Convierte una sola vez el monto
financiado a la cotización aceptada al configurar, con tasa y gastos del plan en dólares (4.7). Se puede reutilizar sin duplicar servicios, pero
hacen falta tres definiciones financieras que no existen:

1. **Moneda del anticipo.** Hoy el anticipo se paga en pesos. En una venta pactada en US$ puede pagarse en pesos o en dólares.
2. **Qué cotización manda.** El crédito se configura y se confirma en pasos separados, a veces en días distintos. Hay que decidir si el capital en US$
   del crédito debe ser exactamente `TotalPactadoUsd − anticipo` (cotización del pacto) o la cotización del día de la configuración, como hoy.
   Esto choca con VP-05 (confirmar y facturar en un paso).
3. **Factura del crédito.** Hoy la venta a crédito se factura después de configurar el plan. Hay que definir con qué cotización.

Hasta definirlas, una venta en USD con crédito personal se rechaza al guardar («todavía no se puede financiar con crédito personal»).
No hay cuentas corrientes ni cheques en USD.

### Cotizador y presupuestos

La conversión de una cotización a venta (`CotizacionConversionService`) calcula precios con su propio camino. Pactar USD ahí duplicaría el motor
del pacto, lo que la autorización prohíbe. Los presupuestos se guardan y convierten en pesos. Para vender en dólares, el vendedor abre la venta
convertida en el asistente y elige USD. El asistente recalcula con el motor único y pide confirmar los importes nuevos (D-06 + D49-02).
El paso «Cotizar» del asistente muestra el selector de visualización como siempre. Adaptar el cotizador para pactar en USD queda pendiente
de la decisión del propietario sobre si los presupuestos deben poder emitirse en US$.

## Garantías técnicas

- **Inmutabilidad.** `VentaPactoUsdSaveGuard` (en el punto único de guardado) impide cambiar el pacto de una venta confirmada, facturada o
  entregada, y la cotización de una factura emitida.
- **Base.** CHECK `CK_Ventas_MonedaComercial`, `CK_Ventas_PactoSoloUsd`, `CK_Ventas_PactoUsdCompleto`, `CK_Ventas_TotalPactadoUsd` y
  `CK_Facturas_CotizacionFactura`; FK restrictivas a `CotizacionesDolar`.
- **Concurrencia.** Confirmar y facturar toma los locks cliente → venta (y crédito → venta → apertura para facturar) en una transacción, con la clave
  de envío como idempotencia.

## Matriz de aceptación

| # | Criterio | Evidencia | Resultado |
|---|---|---|---|
| 1 | El selector global no convierte importes fiscales, históricos ni movimientos de caja | Lote 1 (opt-in) + revisión en Detalle/Comprobante | OK |
| 2 | Reintento de «Confirmar y facturar» sin duplicados | SQLite 6 pruebas; SQL CYF-01/02/03; USD-01 | OK |
| 3 | Moneda ARS/USD, total pactado, cotización con fuente/fecha/id | `VentaEnUsd_AlGuardar_…`; navegador (venta 23) | OK |
| 4 | Cotización de facturación independiente | Factura FA-B-000002/000003 con su cotización | OK |
| 5 | Trazabilidad inmutable | `VentaEnUsd_ConfirmadaElPactoEsInmutable` | OK |
| 6 | Migraciones aditivas; ventas anteriores en pesos | USD-03 (default 0, nullable); `VentaEnPesos_NoTienePacto…` | OK |
| 7 | Preferencia global solo sugiere; cambio explícito | Navegador: alta sugerida en USD, cambio a ARS restituye el precio de catálogo | OK |
| 8 | Precios, totales y equivalente en la otra moneda | Navegador 1440/768/390 | OK |
| 9 | Reconfirmación ante cambio de cotización | `…CotizacionMostradaDistinta…`, `…CotizacionCambioDesdeQueSeGuardo…`; navegador (venta 24: 1950 → 1960) | OK |
| 10 | VP-03: precio publicado en US$ sin revaluación | Navegador: US$ 12,41 y US$ 12,18 se mantienen con cotizaciones distintas | OK |
| 11 | Contado cobrado al confirmar en pesos o billetes | `…ConBilletes_CubreElPactado…`, `…PorTransferencia…`; navegador (US$ 20, vuelto $ 14.800,50) | OK |
| 12 | Factura en pesos | Comprobante: total e IVA en pesos | OK |
| 13 | Cobro atómico y recuperación ante fallo de facturación | `ConfirmarYFacturar_SiLaFacturaFalla…`; CYF-03 | OK |
| 14 | Crédito, cuenta corriente y cheques en USD bloqueados | `VentaEnUsd_ConCreditoPersonal_SeRechaza`; navegador (mensaje en el asistente) | OK |
| 15 | Devoluciones de ventas en USD sin regla asumida | Bloqueo en `DevolucionService` | OK (bloqueo) |
| 16 | Reportes, Dashboard, exportación y comprobante por moneda | Navegador (detalle, listado, Dashboard, comprobante); Excel con columnas propias | OK |
| 17 | Regresión en pesos | 4.139 pruebas superadas, 0 con error (filtro amplio) | OK |
| 18 | Cierre de caja concilia pesos y dólares | Navegador: cierre del turno 11 (pesos $ 56.958,22; US$ 253) | OK |
| 19 | Validación con vendedor | Lectura de detalle, listado y comprobante | PARCIAL: el rol vendedor del laboratorio no puede abrir caja y la venta exige un turno propio |
| 20 | Validación con cajero | Apertura de caja, detalle de la venta y cierre con dólares | PARCIAL: el rol cajero no tiene permiso de crear ventas |
| 21 | Cotizador/presupuestos en USD | — | PENDIENTE de decisión (ver «Cotizador y presupuestos») |
| 22 | Financiación de ventas en USD | Análisis (lote 5) | PENDIENTE de decisión (D49-P1) |

## Pruebas ejecutadas por Claude

- SQLite: `CobroDolaresAlConfirmarTests` 29/29 (6 del lote 1 y 11 de los lotes 2 a 4).
- SQL Server real (`QA_RELEASE_TURNO=1`, catálogo descartable `qa_fin_conc_f49`): `ConfirmarYFacturarSqlServerTests` 3/3 y
  `VentaUsdSqlServerTests` 3/3 (paralelo con la misma clave y cobro en dólares; CHECK y FK; migración aditiva).
- Regresión con filtro amplio (Venta, Caja, Factura, Devolución, Moneda, Dólar, AutoMapper, Migraciones, Cotización, Cobro, Dashboard, Reporte,
  Inventario, Comprobante): 4.139 superadas, 0 con error, 168 omitidas (SQL con gate).

## Verificaciones propias en el navegador (laboratorio `:5248`)

- Admin, 1440 px: alta sugerida en USD; línea a US$ 12,41 × $ 1.950 = $ 24.199,50; cambio a ARS restituye $ 23.959,09; venta 23 confirmada y
  facturada con US$ 20 billete (vuelto $ 14.800,50); detalle, comprobante, listado y Dashboard.
- 768 px: mensaje de bloqueo con crédito personal; sin desborde horizontal.
- 390 px: panel de moneda; venta 24; cambio de cotización 1950 → 1960 (cotizaciones de prueba cargadas a mano, no son datos reales): confirmación de
  importes nuevos, luego confirmada y facturada a 1960 con el mismo US$ 12,18.
- Cajero: apertura de caja, detalle de la venta en USD y cierre con dólares. Vendedor: lectura.
- Preexistente, no de esta fase: con tarjeta de débito sin plan configurado el cálculo de totales responde 400 («Debe seleccionar un plan de pago»).

## Revisión independiente (Codex)

- Consulta de plan previa a la implementación: **no se hizo** (el protocolo N2 la pide; queda registrada la omisión).
- `adversarial-review` sobre el diff contra `30aa47f6`, solo lectura (hash del worktree igual antes y después). Veredicto: *needs-attention*,
  un hallazgo de severidad media.
- Hallazgo: en el detalle de la venta, con la preferencia USD, el desglose fiscal por línea convertía el neto y el total pero dejaba el IVA en
  pesos. **Confirmado y corregido**: toda la tabla de detalle queda en pesos (`data-moneda-fija`), igual que el «Subtotal» (neto) del bloque de
  totales, que mostraba la misma mezcla. Solo el total sigue la preferencia, con su equivalencia en pesos en la ayuda.
- Verificado en el navegador (1440 px, preferencia USD, venta 23) y con `Details|Fase49|MonedaVisualizacion|CobroDolares`: 193/193 superadas.
