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
- **Circuito de permisos definitivo.** El vendedor edita solo sus borradores (`ventas.editdraft`); el cajero confirma, cobra y factura desde una
  pantalla de solo lectura (`ventas.confirm`), sin crear ni editar ventas; un crédito en dólares lo autoriza quien lo configura y el cajero lo
  confirma mientras las condiciones no cambien (C-15 ajustada). Ver «Circuito de permisos definitivo».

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
  *Reemplazada en cuanto a los pagos mixtos por la decisión 4 del propietario (2026-12-14): ver [etapa-2.md](etapa-2.md). Las recepciones posteriores siguen sin admitirse.*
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
| Editar la venta en el asistente (moneda, plan, crédito) | Vendedor | OK desde el cierre del circuito: `ventas.editdraft`, solo sus borradores (ver «Circuito de permisos definitivo»). |
| Confirmar y cobrar | Vendedor sin turno propio | Rechazado (confirmar exige el turno PROPIO). |
| Confirmar, cobrar y facturar | Cajero con turno propio | OK desde el cierre del circuito: `ventas.confirm`, pantalla de confirmación de solo lectura. |
| Autorizar, configurar el crédito, confirmar, facturar | Administrador con turno propio | OK. La venta queda en la caja de quien confirma. |

Esta tabla es la del lote 7, con los roles anteriores. El circuito definitivo (vendedor prepara, gerente autoriza y configura, cajero confirma)
está en la sección siguiente.

## Circuito de permisos definitivo

Implementado tras la aprobación del modelo recomendado (antes era una propuesta probada en el laboratorio con permisos de más). El laboratorio se
validó **solo con los permisos definitivos**: se restauraron las asignaciones temporales (Vendedor sin `ventas.update`; Cajero sin
`ventas.create`, `ventas.update`, `creditos.configure` ni `creditos.otorgardolarizado`). Copia previa de la base:
`D:\lab-f49-copias\TheBuryDolar_f49_antes-circuito-definitivo_20261205-1904.bak`.

### Permisos nuevos

| Permiso | Qué permite | Control en el servidor |
|---|---|---|
| `ventas.editdraft` «Editar borradores propios» | Editar en el asistente (Edit, EditAjax, PrepararVenta), configurar el crédito de la venta (`Credito/ConfigurarVenta` GET y POST) y generar el contrato (`ContratoVentaCredito/Generar`) **solo** de sus borradores | `IVentaEdicionAutorizacion`: con `ventas.update` sigue todo como antes; con `editdraft` exige `Venta.VendedorUserId` = usuario actual y estado editable (los de `VentaValidator`). La venta del crédito sale de la relación guardada, no del id enviado. Sin el servicio registrado, solo pasa `ventas.update` (fail-closed). |
| `ventas.confirm` «Confirmar y cobrar» | Confirmar, cobrar y (con `ventas.invoice`) facturar desde `Venta/Confirmacion/{id}`, de solo lectura | Turno de caja propio; la venta y el crédito se muestran sin poder editarlos (el crédito con sus condiciones, quién lo configuró y quién autorizó los dólares). El POST no guarda la venta: confirma la que se mostró, verificando su huella **dentro** de la transacción de confirmación. El GET lee la venta mostrada, el crédito y la huella en una sola transacción serializable. |

- `PermisoRequerido.AccionAlternativa`: una acción alternativa (OR). Edit/EditAjax/PrepararVenta aceptan `update` o `editdraft`; Confirmacion
  acepta solo `confirm` (desde la ronda de seguridad ya no acepta `create`). El endpoint anterior `Venta/Confirmar` exige `ventas.confirm` **y**
  `ventas.create` (dos atributos = AND); la cadena «guardar y confirmar» de Edit (FIN-S-005) exige `ventas.confirm`.
- **Propietario de la venta.** Se registra `VendedorUserId` al crear la venta en el asistente y, desde ahora, también al convertir un presupuesto
  (`CotizacionConversionService`, solo si el usuario existe). Las ventas históricas con `VendedorUserId` vacío **no** se asignan a nadie: solo las
  edita quien tiene `ventas.update`.

### C-15 ajustada: autorización del crédito en dólares

- Configurar un crédito en dólares sigue exigiendo `creditos.otorgardolarizado`. Al configurarlo se registra quién lo autorizó
  (`AutorizacionDolaresPor` y `…UserId`), cuándo (`…Utc`) y la **huella** SHA-256 de las condiciones (`…Huella`). Migración aditiva
  `20261205212802_Moneda_Fase49_AutorizacionCreditoDolares`, con un CHECK que exige el registro completo o vacío.
- La huella (`VentaHuellaCondiciones`, versionada) cubre cliente, medio de pago, líneas, importes, descuentos, envío, moneda y pacto
  (total en US$, cotización), las condiciones del crédito (modalidad, cuotas, tasas, montos, gastos, anticipos, cotización de origen, primera
  cuota, garante) y las del plan en dólares vigente (tasa, gastos, financiar). No cubre estado, caja ni auditoría.
- Al confirmar, quien confirma ya **no** necesita `otorgardolarizado` si hay una autorización registrada y la huella recalculada coincide. Si
  cambió cualquier condición, se rechaza sin efectos: «Las condiciones del crédito en dólares cambiaron desde que se autorizaron…». Un registro
  incompleto también se rechaza. Sin registro (créditos anteriores) rige la regla anterior: quien confirma necesita el permiso.
- Se siguen revalidando la habilitación global y por plan, la compuerta, la aceptación expresa del cliente y la cotización vigente.

### Roles predeterminados (`RolesPermisosSeeder`)

| Rol | Cambio |
|---|---|
| Vendedor | `+ventas.editdraft`, `−ventas.invoice`. Sigue con `ventas.create` y `creditos.configure` (crédito en pesos de sus ventas). |
| Cajero | `+ventas.confirm`, `+ventas.invoice`. Sin `ventas.create`, `ventas.update` ni `creditos.configure`. |
| Gerente | Sin cambios efectivos (recibe `editdraft` y `confirm` por el grant del módulo, que no le agregan nada). `otorgardolarizado` se asigna a mano. |
| Administrador / SuperAdmin | Sin cambios (grant total). |

El seeder solo **agrega** permisos: en una base existente, quitar `ventas.invoice` al Vendedor es manual (Seguridad › Roles). Los permisos de
producción no se tocaron.

**Confirmar es independiente de crear (ronda de seguridad).** `ventas.create` ya no confirma: un Vendedor con `create` y un turno de caja propio
no puede confirmar por ninguna vía (pantalla, POST directo, endpoint anterior ni cadena de Edit). Gerente, Administrador y SuperAdmin conservan la
facultad (tienen `confirm` y `create`). Consecuencias de interfaz: en el detalle de la venta y en el contrato listo, el Vendedor ve el estado sin
botón de confirmar; el panel del crédito del cotizador muestra «Ver la venta» en lugar de «Confirmar»; el botón «Confirmar venta» del asistente,
para quien no tiene `confirm`, queda como guardar con aviso.

### Actualización de permisos en bases existentes (no aplicada en producción)

El seeder solo agrega permisos. Para una base existente se preparó `scripts/ops/permisos-circuito-venta.ps1` (modos `Preflight`, `Respaldo`,
`Aplicar`, `Verificar`, `Rollback`):

- Modelo: quita `ventas.invoice` al Vendedor; agrega `ventas.editdraft` al Vendedor y `ventas.confirm` + `ventas.invoice` al Cajero.
- El Rollback no depende de un archivo: usa las marcas en la base (`UpdatedBy`/`CreatedBy` = `permisos-circuito-4.9`), reactiva solo lo que el
  procedimiento revocó y elimina solo lo que agregó (y sigue activo); por eso es seguro entre instancias con el mismo nombre de base. El diario
  en archivo es informativo; si no se puede escribir, se advierte y lo aplicado sigue siendo reversible.
- Preserva los permisos personalizados: lo que el administrador quitó a mano (baja manual) **no se revive**; lo que ya estaba asignado no se
  duplica; los permisos extra de usuarios y roles no listados no se tocan. Con `-Conservar` se mantienen las asignaciones que hoy tengan los
  roles aunque el modelo las quitaría (por ejemplo, un Vendedor que facture con autorización del propietario).
- Seguridad operativa: copia previa de la base antes de aplicar, token de confirmación `PERM49-aaaammdd`, `-ConfirmarBaseReal` obligatorio para
  `TheBuryProjectDb`, diario de cada cambio en `D:\tmp\permisos-circuito\diario-<base>.txt` y `Rollback` que deshace solo lo que el script
  insertó o revocó (según las marcas de la base).
- Probado en un **clon descartable** del laboratorio: preflight, aplicar, verificar, reaplicar (idempotente) y rollback. Nunca se ejecutó contra
  una base real ni de producción. La aplicación queda como paso del despliegue, con decisión del propietario.

### Recorrido en el laboratorio, solo con los permisos definitivos

| Paso | Rol | Resultado |
|---|---|---|
| Editar una venta ajena o histórica (`VendedorUserId` vacío) | Vendedor | Acceso denegado |
| Convertir un presupuesto: la venta 28 queda con `VendedorUserId` del vendedor | Vendedor | OK |
| Pasar su borrador a USD + crédito personal (US$ 13,07 = $ 25.747), crédito 13 | Vendedor | OK |
| Abrir la confirmación sin turno propio | Vendedor | Vuelve al detalle con el aviso |
| Autorizar la excepción y configurar el crédito en dólares con aceptación del cliente | Gerente | OK; el crédito registra quién autorizó, la hora y la huella (se autorizó dos veces porque cambió el total) |
| Editar, crear o configurar el crédito | Cajero | Acceso denegado |
| Confirmación de solo lectura: «Configuró gerente», autorización «gerente, 05/12/2026 19:13» | Cajero, turno 12 | OK |
| Cambio del plan en dólares después de autorizar (tasa 6 → 7) y confirmar | Cajero | Rechazado con el mensaje de autorización invalidada; venta y crédito sin cambios, sin cuotas |
| Plan restaurado a 6 y confirmar, cobrar y facturar | Cajero | OK: venta facturada, 3 cuotas, turno 12, factura B |

Para el recorrido, el Gerente se agregó por SQL al padrón de la caja 2 (`CreatedBy = 'qa-f49-circuito'`), porque el padrón de una caja abierta no
se edita desde la interfaz.

## Ronda de seguridad (2026-12-06)

- **Confirmar separado de crear.** Ver «Confirmar es independiente de crear». Hallazgo de Codex confirmado y corregido: la conversión del
  cotizador (`CotizacionConversionService`, preflight y confirmación) todavía confirmaba con `ventas.update`; ahora exige `ventas.confirm`
  (prueba nueva `Convertir_ConConfirmarVenta_ConUpdateSinConfirm_…`: crea la venta, no confirma ni llama al servicio de ventas).
- **Concurrencia en SQL Server (LocalDB), edición vs confirmación** (`VentaEdicionVsConfirmacionSqlServerTests`, con `QA_RELEASE_TURNO=1`): EC-01
  la lectura de la pantalla de confirmación es una instantánea (una edición simultánea espera y la huella no cambia), EC-02 una edición posterior
  a la revisión rechaza la confirmación sin efectos, EC-03 en paralelo nunca se confirma contenido distinto del revisado. **3/3 con RCSI 0 y 3/3
  con RCSI 1.** Los catálogos temporales `qa_fin_conc*` se eliminaron.
- **Aviso anticipado.** `Venta/Confirmacion` (GET) muestra, dentro de la misma transacción serializable de solo lectura, que la autorización del
  crédito en dólares quedó invalidada (`MotivoAutorizacionDolaresInvalidadaAsync`, recalcula la huella con las condiciones del plan vigente) y la
  trata como bloqueo del botón. No reemplaza ninguna validación: el POST sigue verificando la huella y las condiciones dentro de la transacción de
  confirmación. 4 pruebas `AvisoAnticipado_*`.
- **Doble envío.** Corrección a un informe anterior: la pantalla de confirmación **ya** deshabilitaba el botón tras un envío válido
  (`data-prevent-double-submit`, `shared-ui.js`); no se agregó código. Queda cubierta por la prueba de contrato de la vista.
- **Resumen por alícuota:** ver «Diagnóstico del resumen por alícuota».

## Pendientes que deciden otros (no se asumió ninguna regla)

| Tema | Quién decide | Estado en el sistema |
|---|---|---|
| VP-06 diferencia de cambio | Contador (C-13) | No se generan diferencias: pacto, anticipo, factura y cobro usan la misma cotización. |
| VP-07 devoluciones y notas de crédito de ventas en USD | Contador + propietario | **Bloqueadas** en `DevolucionService` con un mensaje (verificado en el navegador). |
| Cotización de facturación de una venta financiada | Contador | Provisorio: la del pacto. |
| Pagos mixtos (parte en pesos, parte en dólares) | Propietario | Resuelto (decisión 4, 2026-12-14) y programado en la etapa 2: al confirmar y en el anticipo. |
| Mención del pacto en US$ en la factura fiscal | Contador | Solo en el comprobante interno («Operación pactada en US$ …»). |
| Quitar `ventas.invoice` al Vendedor en bases existentes (el seeder solo agrega) | Propietario | Procedimiento preparado (`permisos-circuito-venta.ps1`), probado en clon; **no aplicado** en producción. |
| Resumen por alícuota del modal de factura frente a los totales de cabecera | Contador | Diagnosticado, sin cambio de código (ver «Diagnóstico del resumen por alícuota»). |
| Permiso del paso previo del cotizador (`ventas.update`) frente a confirmar (`ventas.create`) | Propietario | Divergencia preexistente, solo documentada. |
| Convertir y confirmar en un paso desde el cotizador en USD | Propietario | Bloqueado: el presupuesto en USD se convierte sin confirmar. |
| Cuenta corriente y cheques en USD | Propietario + contador | Bloqueados. |

## Diagnóstico del resumen por alícuota

El resumen por alícuota del modal de factura y los totales de cabecera salen del mismo criterio fiscal de la venta (`CriterioFiscal` V1:
`TruncarAPesos` = `Math.Floor`; V2: redondeo comercial). El total de la venta se trunca a pesos enteros; el resumen reparte ese total entero entre las alícuotas y la
cabecera suma los netos e IVA calculados por línea con centavos, de modo que puede aparecer una diferencia de centavos entre ambos. No es un
defecto de la dolarización (ocurre igual en pesos) ni se introdujo ningún criterio nuevo. **Excepción:** el resumen no incluye el recargo del
medio de pago; en una venta con recargo la diferencia es el recargo completo, no centavos (desde la etapa 2 la pantalla lo aclara junto al resumen, E-03). Cambiar el redondeo o el reparto es una decisión
fiscal: queda pendiente con el contador, junto con la cotización de facturación de las ventas financiadas.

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
| 26 | Vendedor edita la venta en el asistente | `ventas.editdraft`: `VentaCircuitoPermisosHttpTests`; navegador (venta 28, solo permisos definitivos) | OK |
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
| 37 | Circuito de permisos definitivo | Ver «Circuito de permisos definitivo»; laboratorio con las asignaciones temporales restauradas | OK |
| 47 | Vendedor con `ventas.create` y turno propio no confirma por ninguna vía (Confirmacion GET/POST, `Confirmar`, cadena de Edit); Gerente con `create`+`confirm` conserva | `VentaCircuitoPermisosHttpTests` (3 nuevas) | OK |
| 48 | Procedimiento de permisos para bases existentes: preserva bajas manuales y personalizados, idempotente, con rollback | `permisos-circuito-venta.ps1` en clon descartable | OK (clon); producción **no** tocada |
| 49 | Edición vs confirmación en SQL Server: la lectura de confirmación es una instantánea, una edición posterior invalida la confirmación sin efectos y nunca se confirma contenido distinto del revisado | `VentaEdicionVsConfirmacionSqlServerTests` EC-01/02/03, con RCSI 0 y 1 | OK |
| 50 | Aviso anticipado de autorización en dólares invalidada en la pantalla de confirmación (no reemplaza la validación del servidor) | `AvisoAnticipado_*` (4); navegador | Ver «Ronda de seguridad» |
| 51 | Botón de confirmar deshabilitado tras un envío válido (preexistente: `data-prevent-double-submit`) | Prueba de contrato de la vista; navegador | Ver «Ronda de seguridad» |
| 38 | `editdraft`: borrador ajeno o histórico sin propietario, por pantalla y por acceso directo (Edit, EditAjax, PrepararVenta, ConfigurarVenta GET/POST, Generar contrato) | `VentaCircuitoPermisosHttpTests`, `ConfigurarVentaSeguridadHttpTests`; navegador | OK (denegado) |
| 39 | `editdraft`: venta propia en estado no editable; ids cruzados crédito/venta | `VentaCircuitoPermisosHttpTests` (409 con ids cruzados) | OK (denegado) |
| 40 | `confirm`: confirmación de solo lectura con turno propio; sin turno, sin permiso o por el endpoint anterior `Confirmar`, denegado | `VentaCircuitoPermisosHttpTests`; navegador (cajero, vendedor) | OK |
| 41 | `confirm`: la venta cambió después de mostrarse → no se confirma nada | `VentaCircuitoPermisosHttpTests` (huella dentro de la transacción); GET en una lectura serializable (hallazgo de Codex) | OK |
| 42 | C-15: el cajero sin `otorgardolarizado` confirma un crédito autorizado; se registra quién configuró y autorizó | `C15_ConAutorizacionRegistrada_ElCajeroSinElPermisoConfirma_…`, `C15_ConfigurarEnDolares_Registra…`; navegador (crédito 13) | OK |
| 43 | C-15: cambio de importes, cantidades, total, plan o cotización después de autorizar → invalidada; registro incompleto → rechazado | 5 pruebas `C15_…`; navegador (tasa 6 → 7) | OK |
| 44 | C-15: se revalidan habilitación global, compuerta, aceptación y cotización | `C15_ConAutorizacionRegistrada_LaHabilitacionGlobalYLaCompuertaSeRevalidan`, `…SiLaCotizacionCambio_NoSeConfirma` | OK |
| 45 | Roles predeterminados del modelo aprobado; matrices de permisos por rol | `AutorizacionMatrizPorRolHttpTests`, `PerfilesPorRolQaHttpTests`, inventario de acciones mutantes regenerado | OK |
| 46 | Crédito en dólares y confirmación en 768 y 390 px | Navegador (paso «Crédito» en USD y `Venta/Confirmacion`) | OK |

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

Circuito de permisos definitivo (C: con ~2 GB libres; copias en D:):

| Ejecución | Resultado |
|---|---|
| Suite completa (`dotnet test`) con el circuito implementado | 10.037 superadas, 0 con error, 304 omitidas |
| Ronda de seguridad: suite completa antes de las correcciones de Codex | 10.044 superadas, 0 con error, 307 omitidas |
| Ronda de seguridad, tras las correcciones de Codex: conversión del cotizador, cotizador y circuito | 190/190 |
| SQL Server LocalDB, `VentaEdicionVsConfirmacionSqlServerTests` con RCSI 0 y 1 | 3/3 y 3/3 |
| `permisos-circuito-venta.ps1` en clon descartable (estado «base anterior»): aplicar, respetar baja manual, idempotencia, rollback | OK; clon eliminado |
| `node --check` de `cotizacion-simulador.js` | Sin errores |
| Después de los ajustes visuales (vistas, CSS del crédito): clases de UI, contratos de vista, venta, crédito y permisos | 934/934 |
| Después de la corrección del hallazgo de Codex (lectura serializable del GET): circuito, `ConfigurarVentaSeguridadHttpTests`, `OtorgamientoDolaresTests`, matrices por rol y `VentaController*` | 347/347 |

Pruebas positivas y negativas de autorización: `VentaCircuitoPermisosHttpTests` (11, por HTTP con roles reales: borrador propio, ajeno,
histórico, POST directo, crédito y contrato de una venta ajena, confirmación de solo lectura, venta cambiada después de revisarla, huella
ausente o inventada, endpoint anterior, sin `ventas.invoice`, sin `confirm` ni `create`) y `OtorgamientoDolaresTests.Fase49Permisos` (10, C-15).
Las matrices de permisos por rol (`AutorizacionMatrizPorRolHttpTests`, `PerfilesPorRolQaHttpTests`, inventario de acciones mutantes) entienden
ahora la acción alternativa (`ventas.confirm|create`).

La prueba de concurrencia en SQL Server pendiente se ejecutó en la ronda de seguridad (ver abajo).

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
  otorgada; las pantallas en 768/390 se revisaron en la ronda anterior con el crédito en pesos). **Cerrado en la ronda del circuito** (abajo).

### Circuito de permisos definitivo (tercera ronda, mismo laboratorio)

- Recorrido completo con los permisos definitivos: ver «Circuito de permisos definitivo › Recorrido en el laboratorio».
- **Crédito en dólares a 1440, 768 y 390 px** (crédito 13, antes de otorgarse): sin desborde horizontal. Corregidos los radios de modalidad y
  de pacto y la casilla de aceptación, que quedaban desalineados de su texto (`credito-module.css`).
- **Confirmación de solo lectura a 1440, 768 y 390 px:** corregidas utilidades que no existían en el CSS compilado (el bloque de totales se
  desarmaba) y el importe del botón, que se partía en dos líneas.
- **Hallazgos no corregidos:** el «▸» duplicado junto a «Ver desglose» (preexistente, fijado por pruebas de contrato, en ambas monedas); la
  confirmación no anticipaba en el GET que la autorización en dólares quedó invalidada (**resuelto en la ronda de seguridad**); el redondeo del
  total a pesos enteros (preexistente); el resumen por alícuota del modal de factura difiere de sus totales de cabecera (relacionado con la
  decisión pendiente de la cotización de facturación); los radios de «moneda de cobro» son nativos (componente compartido, sin cambios).
- **No validado en esta ronda:** el cobro de una cuota del crédito 13 (la cobranza en dólares se validó en 4.7 y en la segunda ronda).

### Ronda de seguridad (cuarta ronda, mismo laboratorio)

Vendedor en `:5248`, 1440 px: los detalles de las ventas 25 y 28 no ofrecen ninguna acción visible de confirmar (el único «Confirmar» del DOM es
un botón oculto de un diálogo) y `Venta/Confirmacion/28` por URL directa devuelve «Acceso denegado».
**No validado en el navegador en esta ronda:** el aviso anticipado y el botón deshabilitado tras el envío, porque el laboratorio no tiene ahora
una venta con crédito en dólares pendiente de confirmar y no se fabricaron datos; quedan cubiertos por pruebas (`AvisoAnticipado_*`, contrato de
la vista, `shared-ui.js` preexistente). Tampoco se revisaron en 768/390 px los cambios mínimos de visibilidad por permiso (botón ausente o enlace
«Ver la venta» del cotizador). El panel del crédito en el cotizador no se abrió (la ruta usada devolvió 404 y no se reintentó).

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

### Circuito de permisos definitivo (N2)

| Job | Resultado |
|---|---|
| Consulta de plan (task-mxax6fwb-yq1juq) | Requiere ajuste: 4 altas, 1 media. Incorporadas: propiedad también en `ContratoVentaCredito/Generar` y venta del crédito desde la relación guardada; la versión revisada se verifica dentro de la transacción de confirmación (huella en lugar de RowVersion, que el propio bloqueo cambia); huella con cliente, garante, medio de pago, total en US$, envío, método de cálculo y primera cuota, versionada y canónica; registro de autorización completo o rechazo (solo la ausencia total activa la regla anterior), con el id del autorizador; la huella excluye caja, estado y auditoría. Sobre `create` como alternativa de `confirm`: compatibilidad explícita, residual documentado. |
| Revisión adversarial final (review-mxaz98ch-hc2je0) | needs-attention: 1 high (abajo), confirmado y corregido |
| Re-revisión enfocada en la corrección (review-mxazgvbl-0c69tp) | approve, sin hallazgos (lectura estática; sin prueba de concurrencia en SQL Server) |

| ID | Hallazgo | Corrección |
|---|---|---|
| P1 (high) | El GET de confirmación leía la venta mostrada y después, en otra consulta, la huella: una edición entre ambas lecturas haría confirmar condiciones que el cajero no vio | Venta mostrada, resumen del crédito y huella en una sola transacción serializable de solo lectura; ante un choque con una escritura (interbloqueo) no se muestra nada y se pide reintentar |

### Ronda de seguridad (N2)

| Job | Resultado |
|---|---|
| Consulta de plan | No se hizo esta ronda (alcance cerrado y acotado) |
| Revisión adversarial final | needs-attention: 2 high, 1 medium (abajo), todos confirmados y corregidos |
| Re-revisión enfocada en las correcciones | approve, sin hallazgos (lectura estática); hash del árbol idéntico antes y después |

| ID | Hallazgo | Corrección |
|---|---|---|
| S1 (high) | La conversión del cotizador confirmaba con `ventas.update` (sin `ventas.confirm`) | Preflight y confirmación exigen `ventas.confirm`; prueba nueva |
| S2 (high) | El diario del rollback se identificaba solo por nombre de base: otra instancia podía reactivar o borrar filas ajenas | El rollback usa las marcas de la propia base; reactiva/elimina con los predicados revalidados |
| S3 (medium) | El commit podía quedar sin diario recuperable | El diario ya no es necesario para revertir; su fallo se advierte sin invalidar lo aplicado |
