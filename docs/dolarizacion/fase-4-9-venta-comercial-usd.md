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
- **Al convertir** (desde el detalle del presupuesto o con «Pasar a venta» del cotizador) se crea una venta en USD **sin confirmar** (se confirma y factura desde la venta, donde se elige el cobro). Con el precio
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

## Propuesta de permisos del circuito (cierre, para decidir)

Propuesta **no aplicada a los roles predeterminados** (`RolesPermisosSeeder` sin cambios). Se probó en el laboratorio asignando permisos desde
Seguridad › Roles con el usuario `administrador`; el único paso con SuperAdmin fue asignar `creditos.otorgardolarizado` al Cajero, que por la regla
C-15 solo puede asignar un SuperAdmin (el Administrador no lo tiene y la pantalla rechaza conceder un permiso propio que no se tiene, verificado).

### Modelo recomendado

| Rol | Hace | Permisos |
|---|---|---|
| Vendedor | Crea presupuestos, prepara ventas, edita **sus** borradores o los asignados, configura el crédito en pesos, pide excepciones | Los de hoy **menos** `ventas.invoice`, **más** un permiso nuevo «editar borradores propios» (ver brechas). Sin `ventas.update` general, sin caja. |
| Cajero | Confirma, cobra y factura ventas preparadas y autorizadas, con turno propio; cobra cuotas | Los de hoy **más** `ventas.invoice` y un permiso nuevo «confirmar y cobrar» (ver brechas). Sin `ventas.create`, `ventas.update` ni `creditos.configure`. |
| Gerente | Autoriza excepciones (BCRA/Veraz, cupo, documentación), configura los créditos en dólares, supervisa | Los de hoy (incluido `creditos.otorgardolarizado`, asignado a mano). No abre caja: no confirma ni cobra. |
| Administrador | Sin cambios | Sin cambios. |

### Prueba en el laboratorio con el catálogo actual

Asignaciones de prueba (copia previa de los permisos: `lab-f4-backups\f49-rolpermisos-antes-circuito.txt`, fuera del repositorio):
Vendedor `+ventas.update −ventas.invoice`; Cajero `+ventas.create +ventas.update +ventas.invoice +creditos.configure +creditos.otorgardolarizado`.

| Paso | Rol | Resultado |
|---|---|---|
| Venta 27 en USD + crédito personal, en el asistente (confirmación de importes D-06: US$ 13,33 = $ 26.260) | Vendedor | OK; queda «requiere autorización» (BCRA/Veraz) y no deja configurar el crédito |
| Autorizar la excepción con motivo | Gerente | OK |
| Configurar el crédito en dólares, 3 cuotas, anticipo US$ 3 billete, aceptación expresa del cliente | Gerente | OK (la modalidad en dólares solo se ofrece con `otorgardolarizado`) |
| Confirmar (cobra los US$ 3 en la caja en dólares) y facturar FA-B-202612-000005 | Cajero, turno propio 12 | OK |
| Cobrar la cuota 1 en pesos | Cajero | OK |

### Brechas: el catálogo actual obliga a dar de más

| Brecha | Exceso que obliga hoy | Cambio de código propuesto (no implementado) |
|---|---|---|
| Confirmar solo se hace desde el asistente de edición, que exige `ventas.update`; confirmar exige además `ventas.create` | El cajero puede editar cualquier venta sin confirmar y crear ventas | Permiso `ventas.confirm`: abre el asistente en modo confirmación (sin editar líneas, precios ni crédito) y confirma con turno propio. Aceptarlo junto a `ventas.create` para no quitar nada a nadie. |
| El paso «Crédito» del asistente incrusta el configurador (`creditos.configure`); sin ese permiso el cajero ve un 403 de página completa dentro del asistente y no puede avanzar | El cajero puede reconfigurar créditos; con `otorgardolarizado` podría configurar créditos en dólares sin el Gerente | En modo confirmación, el paso «Crédito» de solo lectura. Para un crédito en dólares, decidir si basta con que lo haya configurado y aceptado alguien con `otorgardolarizado` (cambia la regla C-15: hoy lo exige también a quien confirma). |
| `ventas.update` no distingue ventas propias | El vendedor puede editar borradores de otros | Permiso `ventas.editdraft` con control en el servidor: estados editables y venta propia o asignada. **Ojo:** el asistente guarda las ventas del vendedor con `VendedorUserId` vacío (solo `CreatedBy` y `VendedorNombre`); hay que completarlo al crear. |

Cambiar los roles predeterminados queda para después de que el propietario apruebe el modelo y se implementen esos permisos.

## Pendientes que deciden otros (no se asumió ninguna regla)

| Tema | Quién decide | Estado en el sistema |
|---|---|---|
| VP-06 diferencia de cambio | Contador (C-13) | No se generan diferencias: pacto, anticipo, factura y cobro usan la misma cotización. |
| VP-07 devoluciones y notas de crédito de ventas en USD | Contador + propietario | **Bloqueadas** en `DevolucionService` con un mensaje (verificado en el navegador). |
| Cotización de facturación de una venta financiada | Contador | Provisorio: la del pacto. |
| Pagos mixtos (parte en pesos, parte en dólares) | Propietario + contador | Bloqueados (D49-04); el anticipo es en pesos **o** en billetes. |
| Mención del pacto en US$ en la factura fiscal | Contador | Solo en el comprobante interno («Operación pactada en US$ …»). |
| Permisos del circuito: modelo recomendado y permisos nuevos `ventas.confirm` / `ventas.editdraft` | Propietario | Propuesta probada en el laboratorio (ver «Propuesta de permisos del circuito»); roles predeterminados sin cambios. |
| Cajero que confirma un crédito en dólares: ¿necesita `creditos.otorgardolarizado` (C-15 actual) o alcanza con que lo haya configurado el Gerente? | Propietario | Hoy lo necesita quien confirma. |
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
| 16 | Financiación: modalidad cuotas en dólares | `Pacto_AnticipoEnPesos_EnDolares_…`, `Pacto_AnticipoEnBilletes_EnDolares_…`; navegador (venta 27, crédito CRE-202612-000012) | OK (antes no estaba disponible porque el Administrador no tiene `creditos.otorgardolarizado`; la configuró el Gerente) |
| 17 | Redondeos del pacto | Theory de redondeo (3 casos); simulador | OK |
| 18 | Cuenta corriente y cheques en USD bloqueados | `VentaEnUsd_ConMedioSinReglasEnDolares_SeRechaza` | OK |
| 19 | Devoluciones de ventas en USD bloqueadas (VP-07) | Bloqueo en `DevolucionService`; navegador (venta 23) | OK (bloqueo) |
| 20 | Reportes, Dashboard, exportación y comprobante por moneda | Navegador (ronda anterior) | OK |
| 21 | Presupuesto en USD: simular, guardar, detalle | Pruebas del simulador; navegador (COT-20261205-0001) | OK |
| 22 | Presupuesto en USD: convertir conservando US$ y reconfirmando | `CotizacionConversionUsdTests`; navegador (venta 25) | OK |
| 23 | Idempotencia con datos incompatibles | 4 pruebas `MismaClave_…` / `ClaveDeOtraVenta` | OK |
| 24 | Vendedor del padrón prepara en la caja del cajero | `Circuito_…`; navegador | OK |
| 25 | Vendedor no confirma ni cobra; cajero no confirma | `Circuito_…`; navegador | OK |
| 26 | Vendedor edita la venta en el asistente | Navegador con la propuesta (venta 27, `+ventas.update` en el laboratorio) | OK en el laboratorio; **PENDIENTE** el permiso acotado a borradores propios y la decisión del propietario |
| 27 | Cierre de caja concilia pesos y dólares | Navegador: cierre del turno 10 ($ 20.000 y US$ 100, sin diferencias) | OK |
| 28 | Regresión completa | Ver «Pruebas ejecutadas por Claude» | OK |
| 29 | Anticipo en billetes exige `caja.movements` | `Pacto_AnticipoEnBilletes_SinPermisoDeMovimientosDeCaja_NoConfirma_NiMueveCaja` | OK |
| 30 | Guardar y convertir con la misma cotización conservan el total (sin precio publicado) | `Usd_SinPrecioPublicado_ElTotalEsLaSumaDeLosPreciosAlCentavo_…` | OK |
| 31 | Guardar un presupuesto en USD no se intercala con una cotización nueva | SQL USD-06 | OK |
| 32 | La base rechaza un pacto con cotización o total NULL | SQL USD-05 ampliada | OK |
| 33 | Oferta de crédito en dólares configurada desde la interfaz | Configuración › Créditos en dólares: plan de 3 cuotas, tasa 6 %, gastos $ 10.000 financiados (valores sintéticos, motivo auditado) | OK |
| 34 | Crédito en dólares de punta a punta: otorgamiento, anticipo, cuotas, factura, cobranza, caja | Navegador (venta 27) + base; ver «Cierre de pendientes» | OK |
| 35 | F2 en pantalla: simular, guardar y convertir con la misma cotización conservan los importes (sin precio publicado) | Navegador con el laboratorio revertido a pesos (COT-20261205-0004/0005, venta 28) + base | OK |
| 36 | «Pasar a venta» del cotizador con un presupuesto en USD | Corregido (convertía y confirmaba en un paso, que el servidor rechaza); navegador (venta 28) + `Script_PasarAVenta_PresupuestoEnDolares_…` | OK |
| 37 | Circuito de permisos recomendado | Prueba en el laboratorio (ver «Propuesta de permisos») | Propuesta probada; **PENDIENTE** de aprobación y de dos permisos nuevos |

## Pruebas ejecutadas por Claude

Sobre el código final (antes del commit):

| Ejecución | Resultado |
|---|---|
| Suite completa (`dotnet test`) | 10.013 superadas, 0 con error, 304 omitidas (las de SQL Server sin el gate, y omisiones preexistentes) |
| Clases focalizadas de la fase (otorgamiento, simulador, conversión, presupuestos, cobro en dólares) | 291/291 |
| SQL Server LocalDB, todas las clases de `Concurrency` (`QA_RELEASE_TURNO=1`, en 6 lotes) | 289 superadas, 31 omitidas por su propio gate, 1 con error **esperado**: `CancelarVsPagoLockModelSqlServerTests.I4` es un modelo del TOCTOU histórico marcado «FAIL esperado» (la corrección real la cubre `CancelarVsPagoServiciosRealesSqlServerTests`, que pasa) |

Cierre de pendientes (solo cambió el botón «Pasar a venta» del cotizador y su prueba de contrato; no se repitió la suite completa):

| Ejecución | Resultado |
|---|---|
| `node --check` de `cotizacion-simulador.js` | Sin errores |
| `CotizacionControllerUiTests`, `CotizacionConversionUsdTests`, `CotizacionConversionServiceTests`, `CotizacionConversionSecurityTests` | 150/150 |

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

### Cierre de pendientes (segunda ronda, mismo laboratorio)

Valores sintéticos de laboratorio, no reales. Antes de cada paso de riesgo se respaldó la base en `D:\lab-f49-copias` (C: tiene ~2 GB libres).

- **Crédito en dólares (venta 27, VTA-202612-000018, crédito CRE-202612-000012), 1440 px.** Total pactado US$ 13,33 a $ 1.970 (cotización 63).
  Anticipo US$ 3 billete = $ 5.910; capital US$ 10,33; interés 6 % US$ 0,62; gastos $ 10.000 = US$ 5,08 financiados; total US$ 16,03 en
  3 cuotas de 5,34 / 5,34 / 5,35 (capital 3,45 / 3,45 / 3,43). Factura FA-B-202612-000005 por $ 26.260,00 (IVA $ 4.557,44) con la cotización
  del pacto. Cuota 1 cobrada en pesos: $ 10.519,80 = US$ 5,34 × 1.970 (pago #15). Caja del turno 12: pesos = fondo $ 56.958,22 + anticipo
  $ 5.910 − contrapartida por los billetes $ 5.910 + cuota $ 10.519,80 = **$ 67.478,02**, igual a la «caja esperada» de la pantalla; dólares
  **US$ 3,00**, igual a la pantalla; saldo de capital del crédito US$ 6,88 ($ 13.553,60).
- **F2 (presupuesto en USD sin precio publicado).** En el catálogo dolarizado todos los productos tienen precio en US$, así que ese camino solo
  existe con el catálogo en pesos. Se respaldó la base, se revirtió a pesos desde la interfaz (Moneda › Revertir a pesos, a $ 1.970), se probó y
  se restauró el respaldo (el laboratorio volvió a modo dolarizado). Vendedor, QA-006 × 2 ($ 26.759,77 en pesos = US$ 13,58364):
  simulación y presupuesto COT-20261205-0005 con **US$ 13,58 c/u = $ 26.752,60**, total **US$ 27,16 = $ 53.505,20**; la venta 28 convertida
  con la misma cotización tiene exactamente esos importes (línea, US$ de la línea, total y total en US$). Respaldo de evidencia:
  `D:\lab-f49-copias\TheBuryDolar_f49_evidencia_f2_pesos.bak`.
- **Defecto encontrado y corregido:** «Pasar a venta» del cotizador pedía convertir y confirmar en un paso; con un presupuesto en USD el servidor
  lo rechaza (D49) y el usuario quedaba sin venta, con un aviso de 4 segundos. Ahora, en dólares, convierte sin confirmar y abre la venta.
- **Hallazgos no corregidos (fuera de alcance):** en el laboratorio el medio de pago se llama «CreditoPersonal» (es el nombre cargado en
  Configuración de pagos, no código); en el historial del detalle de venta, «Venta creada» muestra la hora en UTC (preexistente desde el commit
  inicial; las demás fechas usan la hora comercial).
- **No validado en esta ronda:** el paso del crédito en dólares solo se revisó a 1440 px (la configuración en dólares no se puede reabrir una vez
  otorgada; las pantallas en 768/390 se revisaron en la ronda anterior con el crédito en pesos).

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
