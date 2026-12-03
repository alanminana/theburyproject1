# Fase 4.8 — operación multimoneda integral (opción B)

Fecha de inicio: 2026-12-03 · Rama `task/dolarizacion-fase48-20261203` (desde la 4.7, `c540e5e1`) · Laboratorio propio
`TheBuryDolar_f48` en `http://localhost:5247` (copia de la base de la 4.7; script `reiniciar-lab-f48.ps1` de la máquina de validación).

**Todo queda limitado al laboratorio** (misma compuerta `CompuertaSoloLaboratorio` de las fases anteriores). No se fusiona,
no se migra ninguna base real y no se despliega.

## Tres monedas que no se mezclan

| Moneda | Qué es | Dónde vive | Quién la cambia |
|---|---|---|---|
| **De visualización** | Cómo ve los importes cada usuario | `PreferenciasMonedaUsuario` (una fila por usuario) | Cada usuario, con el selector del encabezado |
| **Comercial** | En qué moneda se pactó la operación | La operación (venta, crédito) | La operación, al crearse; no cambia después |
| **Cobrada** | Qué entró o salió de la caja | El movimiento de caja | El cobro o pago |

Cambiar la moneda de visualización nunca cambia la moneda comercial ni la cobrada, ni ningún importe guardado.

## Decisiones aplicadas (aprobadas por el propietario)

- Selector global ARS/USD en el layout; preferencia independiente por usuario (vendedor).
- Dólar **oficial comprador** como cotización; DolarAPI como fuente principal y Bluelytics como alternativa (ya implementado en la fase 1).
- Revaluación automática de precios: **desactivada** (no se toca).
- Operaciones históricas: se preservan (ver reglas de visualización).

## Lote 1 — moneda de visualización

### Qué hace

- **Selector** «Ver en ARS | USD» en el encabezado de todas las pantallas (en menos de 640 px, dentro del menú de usuario, para no tapar
  el título). Es un formulario común (funciona sin JavaScript), con `aria-pressed` y la cotización usada a la vista (`oficial $ …`).
  Solo aparece con la compuerta de dolarización abierta.
- **Preferencia por usuario** (`PreferenciaMonedaUsuario`, migración `Moneda_Fase48_Visualizacion`, aditiva). Sin fila = pesos.
- **Capa de visualización** (`wwwroot/js/moneda-visualizacion.js`): con «USD», los importes en pesos de las pantallas de consulta se muestran
  como su equivalente en dólares, con subrayado punteado, el importe original en pesos y la cotización usada en el título y en texto para
  lectores de pantalla. Contenido que se carga después (AJAX, totales) se convierte con un `MutationObserver`.

### Reglas de visualización

| Caso | Se muestra |
|---|---|
| Pantallas de consulta (listados, detalles, Dashboard, reportes) | Equivalente en US$ a la cotización **vigente** (oficial comprador) |
| Una operación con cotización registrada (venta, presupuesto) | Equivalente a **su propia** cotización (`data-moneda-cotizacion`), no a la de hoy |
| Una operación **sin** cotización registrada (ventas anteriores a la dolarización) | Queda en **pesos**, con la aclaración en el título: no se inventa un equivalente histórico |
| Formularios que guardan (`form[method=post]`): altas, cobros, edición | **Moneda comercial**, sin convertir: lo que se carga es lo que se guarda |
| Importes que ya están en dólares (`US$ …`) | Sin cambios |
| Cotizaciones del dólar y precios del dólar («cotización $ 1.900») | Sin convertir (`data-moneda-fija` y detección del contexto) |
| Pantallas de moneda (Moneda y cotizaciones, Conversión, Precios en dólares, Créditos en dólares, Diferencias de cambio) | Sin convertir: ya trabajan en las dos monedas |
| Detalle de un crédito en dólares, recibo y documento de prueba en dólares; panel «Créditos en dólares» del Dashboard | Sin convertir: muestran USD y los pesos efectivamente cobrados de cada cobro (históricos) |
| Sin cotización publicada | En pesos, con el aviso en el selector |
| Cotización desactualizada | Equivalente con el último dato, marcado como desactualizado |

Limitación conocida: la conversión es de presentación sobre el texto ya formateado como pesos (`$ 1.234,56`). Un importe en pesos escrito
sin el signo `$` no se convierte. Una pantalla nueva que muestre cotizaciones debe marcarlas con `data-moneda-fija`.

### Validación del lote 1

- Pruebas: `MonedaVisualizacionTests` (6: compuerta cerrada, sin preferencia, preferencia por usuario, sin cotización, desactualizada,
  no toca otras tablas) + arquitectura/aislamiento/mapeos/inventario de acciones mutantes (regenerado): 150/150.
- Navegador (lab :5247, usuario `vendedor`): Ventas 1440 px (46 importes con la cotización de cada venta, la venta sin cotización en
  pesos), Dashboard, detalle de crédito USD (sin convertir), 390 px (selector en el menú; título visible), cambio ARS↔USD ida y vuelta.

## Lote 2 — Caja por moneda (dólares billete)

### Qué hace

- **Libro aparte** `MovimientosCajaDolares` (migración `Moneda_Fase48_CajaDolares`, aditiva): los dólares billete de una apertura tienen su
  propio fondo inicial (`AperturaCaja.MontoInicialUsd`), movimientos, saldo esperado, arqueo y cierre. **Nunca** se suman a los totales,
  saldos, arqueos ni diferencias en pesos (los cálculos de pesos no cambiaron).
- **Apertura**: campo opcional «Fondo inicial en dólares billete». Sin la caja en dólares disponible el controlador lo fuerza a 0.
- **Movimientos manuales** (`/CajaDolares/RegistrarMovimiento`): ingreso (depósito, ajuste, otro) o egreso (extracción, gasto, ajuste, otro).
  Mismo permiso (`caja.movements`) y padrón que los de pesos; mismo lock de apertura que el cierre; idempotencia por clave; un egreso
  **no** puede superar los dólares disponibles (los billetes no quedan en negativo y no hay excepción de supervisor).
- **Cierre**: si el turno tuvo dólares, exige contar los dólares; la diferencia en dólares exige su propia justificación. El cierre guarda
  fondo, ingresos, egresos, esperado, contado, diferencia y justificación en dólares (`CierreCaja.ArqueoDolares*`, todo o nada por CHECK).
  Sin dólares en el turno, el cierre es el de siempre. La auditoría del cierre agrega los importes en dólares.
- **Detalle de apertura y de cierre**: bloque «Dólares billete» con fondo, ingresos, egresos, esperado, arqueo y la lista de movimientos
  (con cotización y equivalente en pesos cuando el movimiento convirtió un importe, lote 3).
- **Caja no se convierte a la moneda de visualización**: muestra la moneda cobrada (efectivo físico).
- Corrección preexistente: el detalle de cierre no mostraba el aviso de cierre con diferencia; ahora lo muestra (pesos y dólares).

### Validación del lote 2

- Pruebas `CajaDolaresTests` (12): fondo en dólares sin tocar pesos, rechazo de negativos/decimales, movimientos solo en dólares, egreso sin
  saldo, conceptos por sentido, idempotencia, compuerta cerrada, cierre que exige contar, diferencia sin justificar, arqueos
  independientes por moneda, cierre sin dólares. Caja + autorización de acciones mutantes: 709/709 (50 omitidas por diseño).
- El barrido «SuperAdmin nunca 500» encontró un 500 real en el POST nuevo: `[Range(typeof(decimal), "0.01", …)]` interpretaba el límite
  con la cultura es-AR. Corregido con `ParseLimitsInInvariantCulture` en los tres modelos.
- Script idempotente probado sobre una copia de la base anterior (CHECK sobre columnas nuevas vía `SqlDiferido`).
- Navegador (lab :5247, `admin`): apertura con fondo en US$ (390 px), movimiento en dólares (390 px), detalle (1440 px), cierre con
  faltante en dólares sin justificar (rechazado, error en el campo) y justificado (cerrado, arqueo en dólares en el detalle de cierre).

## Lote 3 — recepción de dólares billete

### Qué hace

- **Recibir dólares billete** (`/CajaDolares/Recibir`) desde el detalle de una venta en efectivo ya confirmada (botón «Recibir dólares
  billete») o desde el comprobante de un cobro en efectivo de una cuota de un crédito en dólares. Mismo permiso (`caja.movements`) y padrón
  que los movimientos de caja; se opera en el turno donde se asentó el cobro, abierto y no vencido.
- La caja registra un **cambio de moneda** (migración `Moneda_Fase48_RecepcionDolares`, aditiva): ingreso en el libro de dólares
  (concepto de la operación, cotización, equivalente en pesos, venta o cobro) y **egreso en pesos** del equivalente
  («Cambio por dólares billete», concepto nuevo `CambioMoneda`), vinculados 1 a 1 (`MovimientoCajaPesosId`, índice único).
  El cobro original en pesos no se toca: la caja en pesos queda en lo que realmente entró.
- Vista previa del equivalente y del vuelto mientras se escribe (`caja-recepcion-dolares.js`); el servidor recalcula y valida todo.
- Comprobante del cobro de cuota: bloque «Dólares billete recibidos» (moneda cobrada) con fecha, US$, cotización, equivalente y vuelto.

### Reglas

| Regla | Detalle |
|---|---|
| Cotización de una venta | Dólar oficial comprador **vigente** al recibir; sin cotización vigente no se reciben dólares |
| Cotización de una cuota | **La del cobro** (`PagoCuota.TipoCambioCobro`): la deuda ya se canceló con ella y la caja en pesos queda exacta |
| Cotización cambiada | Si la cotización cambió entre que se mostró y se confirmó, se rechaza y se muestra la nueva |
| Pagos parciales | Se puede recibir parte en dólares; el resto queda en pesos y puede completarse después |
| Vuelto | En pesos, y **menor** al equivalente del tope configurable (US$ 100 por defecto; ver «Cierre de la fase», punto 1) |
| Pesos disponibles | El equivalente no puede superar los pesos físicos de la caja |
| Concurrencia | Mismo lock de la apertura que cierre y movimientos; idempotencia por clave |
| Operación cubierta | Lo cubierto nunca pasa del total (el equivalente de la última recepción incluye el vuelto); no se reciben más dólares |

### Decisiones financieras nuevas (recomendación aplicada, con alternativas)

- **D48-01 — Cómo entran los dólares de una operación en pesos.** Aplicado: *cambio vinculado a la operación* (la venta sigue en pesos y se
  factura en pesos; la caja registra el cambio). Alternativas: (a) cobrar la venta directamente en USD como medio de pago (exige cambiar
  facturación, devoluciones y reportes por medio de pago; afecta D-14); (b) no vincular el cambio a la operación (pierde la trazabilidad).
  Las devoluciones siguen en pesos (D-14 sin cambios).
- **D48-02 — Vuelto.** Aplicado: *vuelto en pesos, menor al equivalente de US$ 100.* Alternativas: (a) sin vuelto (solo dólares exactos o
  pago mixto); (b) vuelto en dólares (exige cambio chico en USD y complica el arqueo). Pendiente de validar con el propietario si el tope
  de US$ 100 es el adecuado.
- **D48-03 — Moneda comercial de la venta.** Aplicado: *la venta sigue en ARS* y se factura en pesos. Facturar en dólares es una decisión
  **fiscal pendiente del contador** (no se inventan criterios fiscales). Los créditos en dólares ya tienen USD como moneda comercial.

### Validación del lote 3

- Pruebas `CajaDolaresRecepcionTests` (13): venta exacta (pesos netos, venta sin cambios), vuelto, parcial y completar, operación cubierta,
  vuelto de US$ 100 o más, cotización cambiada, sin cotización vigente / desactualizada, idempotencia, sin pesos para el cambio, cobro en otro
  turno, venta no en efectivo, compuerta cerrada, cuota con la cotización del cobro. Caja, autorización, arquitectura, dólares, moneda
  e inventario de acciones mutantes (regenerado): 1533 correctas, 84 omitidas por diseño, 0 fallos.
- La lectura del cobro de cuota usa `ConCreditosEnDolares` y quedó declarada en el inventario de lectores de deuda.
- Navegador (lab :5247, `admin`): apertura 5 con fondo US$ 50; venta en efectivo VTA-202612-000010 ($ 25.231,26) confirmada; US$ 200
  rechazado en pantalla y en el servidor (vuelto excedido); US$ 20 recibido (egreso $ 38.000 con vuelto $ 12.768,74; caja en pesos
  485.147,83 = 497.916,57 + 25.231,26 − 38.000); estado «cubierta». Cobro en efectivo de la cuota 1 del crédito CRE-202612-000009
  ($ 7.562): US$ 4 a la cotización del cobro, vuelto $ 38, listado en el comprobante. 1440 px y 390 px.
- Ajustes hechos tras la revisión en navegador: el importe arrancaba en 0 (al tipear «20» quedaba «200»); el aviso de vuelto excedido
  no se veía en rojo; lo cubierto superaba el total cuando hubo vuelto; el subtítulo decía «la operación sigue en pesos» también en
  cuotas de créditos en dólares.

## Lote 4 — reportes y documentos

### Qué hace

| Superficie | Cambio |
|---|---|
| Historial de cierres (`/Caja/Historial`) | Columna «Dólares billete» (contado, esperado y diferencia en US$) cuando algún cierre del período tuvo dólares; en móvil, una línea por tarjeta. Pie: cuántos cierres tuvieron diferencia en dólares (no se suman a las diferencias en pesos) |
| Cajas (`/Caja`) | KPI «Efectivo esperado»: agrega «y US$ X en dólares billete (aparte)» de los turnos mostrados |
| Detalle de venta | Bloque «Dólares billete recibidos» (moneda cobrada): fecha, usuario, US$, cotización, equivalente y vuelto. No se convierte con la moneda de visualización |
| Comprobante informativo del cobro de cuota | Bloque equivalente (lote 3) |
| Reporte de ventas | Con «USD», cada fila usa la cotización de **su** venta (`data-moneda-cotizacion`); la sección «Referencia en dólares» ya muestra ambas monedas y no se reconvierte. Los totales del período se convierten a la cotización vigente (regla del lote 1) |
| Reporte de IVA | **Nunca** se convierte: es fiscal y en pesos |
| Imprimir el turno de caja | Incluye el bloque de dólares (el botón «Movimiento en dólares» no se imprime) |

Sin cambios, por decisión: los documentos del motor documental (recibos, contratos, pagarés) se sirven como PDF en pesos y no los toca la
capa de visualización; agregar los dólares cobrados a un **recibo legal** depende de los textos C-12 (asesor legal). La factura
(`ComprobanteFactura`) y la impresión de cotizaciones no usan el layout y siguen en pesos. Las exportaciones Excel/PDF de reportes
quedan en la moneda comercial (pesos).

### Validación del lote 4

- Build verde; suites de caja, venta, reportes, crédito, autorización, arquitectura, dólares y moneda tras el lote 4: 4587 correctas, 141 omitidas por diseño, 0 fallos.
- Navegador (lab :5247, `admin`): historial 1440 px (cierre #4: contado US$ 145, esperado US$ 150, faltante US$ 5; los demás «—») y
  390 px; detalle de VTA-202612-000010 en 390 px con el bloque de dólares; con la vista en USD el detalle convierte 9 importes a la
  cotización de la venta ($ 1.930) y deja el bloque de dólares intacto; reporte de ventas en USD (8 filas con la cotización de cada venta,
  referencia sin reconvertir); KPI de Cajas con US$ 74 aparte.

## Lote 5 — validación integral en navegador

Recorrido completo en el lab :5247 con tres usuarios. Preparación: se agregó `cajero` al padrón de la caja 2 en la base del laboratorio
(`CajaVendedores`, `CreatedBy = qa-lote5`): el padrón estaba vacío y un cajero sin padrón no opera ninguna caja.

| Paso | Usuario | Viewport | Resultado |
|---|---|---|---|
| Preferencia por usuario | admin / cajero / vendedor | — | admin USD, cajero ARS, vendedor USD a la vez: independientes |
| Abrir caja 2 con $ 20.000 y US$ 30 | cajero | 768 | Apertura 6 |
| Egreso de US$ 31 (saldo US$ 30) | cajero | 768 | Rechazado: «supera los dólares disponibles (US$ 30,00)» |
| Depósito de US$ 25 | cajero | 768 | Registrado; esperado US$ 55 |
| Cierre con $ 20.000 y US$ 55 | cajero | 768 | Cierre #5 exacto en las dos monedas |
| Historial | cajero | 768 | Solo los cierres de su caja (padrón), con el arqueo en dólares |
| Detalle de VTA-202612-000010 | vendedor (sin `caja.movements`) | 1440 | Sin botón «Recibir dólares billete»; bloque de dólares cobrados visible y sin convertir; 9 importes en USD con la cotización de la venta |
| GET directo a `/CajaDolares/Recibir` | vendedor | — | Acceso denegado |
| POST directo sin permiso ni token | vendedor | — | Rechazado; ninguna recepción nueva en la base |
| Reporte de IVA con la vista en USD | admin | 1440 | 0 importes convertidos (fiscal, siempre en pesos) |
| Cierre de la apertura 5 (pesos $ 485.109,83; US$ 74) | admin | 1440 / 390 | Cierre #6 exacto: fondo US$ 50 + venta US$ 20 + cuota US$ 4 |

Corrección hecha en este lote: en la tabla de movimientos en dólares, «US$ 20,00» y «$ 1.900,00 · $ 38.000,00» se partían en dos líneas
(ahora sin cortes dentro de cada importe). Las vistas del lab se compilan en tiempo de ejecución: el build no detecta un error de Razor,
por eso cada vista modificada se abrió en el navegador (uno apareció y se corrigió antes del commit).

## Cierre de la fase — puntos de la revisión de f4cb29f3

### 1. Tope del vuelto configurable (D48-02)

- `ConfiguracionMoneda.VueltoMaximoUsd` (por defecto **US$ 100**, el billete más grande; nunca más). El vuelto en pesos tiene que ser
  **menor** al equivalente del tope a la cotización usada.
- Pantalla **Configuración → Moneda y cotizaciones → «Vuelto al recibir dólares billete»** (solo con la caja en dólares disponible):
  permiso `moneda.configure` (en el atributo del controlador y otra vez en el servicio), motivo obligatorio (5 a 300 caracteres), rango
  US$ 1 a US$ 100 con dos decimales. Cada cambio queda auditado (`moneda` / `VueltoMaximoDolares`, «US$ anterior → US$ nuevo», motivo)
  y se guarda junto con su auditoría. El historial de los últimos cambios se ve en la misma sección.
- **Valor inicial provisorio: pendiente de aprobación comercial.** La pantalla lo indica.
- La base exige `VueltoMaximoUsd > 0`; el máximo lo controlan el servicio y la lectura (una restricción `<= 100` no funciona en SQLite,
  que guarda los decimales como texto). Si el valor guardado estuviera fuera de rango, la recepción usa US$ 100.

### 2. Cobro en dólares: estado pendiente explícito (D48-04)

**Problema.** El ingreso en pesos de una venta en efectivo se registra al confirmarla y la recepción de los dólares es un paso posterior.
Si ese paso se interrumpe, la caja en pesos queda con un ingreso que en realidad fueron dólares.

**Decisión aplicada (recomendada): estado pendiente explícito con bloqueo del cierre.**

- «Recibir dólares billete» (detalle de la venta y comprobante del cobro de cuota) es ahora un **POST** que *declara* el cobro en dólares:
  crea un `CobroDolaresPendiente` (una sola declaración abierta por operación; índice único filtrado) bajo el mismo bloqueo de la apertura.
- **La caja no se puede cerrar** mientras haya un cobro declarado sin completar: el cierre lo verifica dentro de su transacción y bajo su
  bloqueo, y lista las operaciones pendientes.
- Se resuelve: **completando** la recepción (la última recepción que cubre la operación lo marca completado, en la misma transacción);
  **descartándolo** con motivo («el cliente pagó en pesos»; auditado: `caja` / `DescarteCobroDolares`); o solo si la operación se
  **anuló** (venta cancelada o cobro anulado), el cierre lo marca «operación anulada».
- Una recepción **parcial** sin declaración previa crea la declaración: lo que falta queda pendiente hasta completarlo o descartarlo.
- La recepción en sí es **atómica**: el egreso en pesos («Cambio por dólares billete»), el ingreso en dólares y la actualización de la
  declaración van en una sola transacción. Probado con un corte simulado entre el egreso y el ingreso: no queda nada.
- El detalle de la caja muestra «Cobros en dólares sin completar» con el enlace a cada operación; el botón de la venta pasa a
  «Completar cobro en dólares (pendiente)».

Alternativas no elegidas:

| Alternativa | Por qué no |
|---|---|
| (a) Atomicidad total: confirmar la venta y recibir los dólares en un solo paso | La confirmación tiene varias entradas (asistente de edición, «Confirmar Mi Venta», contrato de crédito, cotizador): habría que llevar los dólares a todas, incluidas pantallas cerradas. Queda como mejora si se pacta la venta en USD (punto 5) |
| (b) Solo advertir en el arqueo | La diferencia aparece, pero se puede cerrar justificándola: no impide el ingreso ficticio |

**Límite que queda:** entre la confirmación de la venta y la declaración no hay registro de la intención (igual que cualquier venta en
efectivo: confirmarla afirma que se cobró en pesos). La declaración cubre la interrupción de la recepción misma.

### 3. Idempotencia exacta de la recepción

- `MovimientoCajaDolares.VueltoPesos` guarda el vuelto de cada recepción. Un reintento con la misma clave devuelve **exactamente** el
  resultado original: mismo movimiento, cotización, equivalente, aplicado (equivalente − vuelto) y vuelto.
- La misma clave con **otros datos** (importe, operación, cotización o usuario distintos) se rechaza: «La clave de la operación ya se usó
  con otros datos». No se registra nada.
- Recepciones **anteriores** a la columna: la migración completa con vuelto 0 las que no tuvieron vuelto (sin observaciones). Si una
  quedara sin vuelto guardado, su reintento se rechaza con un mensaje propio («ya estaba registrada (movimiento #N) y no guarda su
  vuelto»), nunca como «otros datos» (hallazgo de la revisión de Codex, corregido).
- Datos del laboratorio: las dos recepciones anteriores a la columna (movimientos 2 y 3) se completaron a mano con su vuelto
  ($ 12.768,74 y $ 38,00, tomados de sus observaciones). Ninguna base real tiene esta tabla.

### 4. Devoluciones, anulaciones, traslados, cierres concurrentes y conciliación

| Caso | Resultado | Cómo se validó |
|---|---|---|
| Venta cancelada **después** de recibir dólares | La reversión devuelve **pesos** (moneda comercial, D48-01); los dólares ya se cambiaron y quedan en el libro de dólares; el cierre cuadra en las dos monedas | Prueba |
| Venta cancelada con cobro **declarado** | No admite más dólares; el cierre resuelve la declaración como «operación anulada» y cierra | Prueba |
| Devolución de una venta cobrada en dólares | Sale en pesos; el libro de dólares no cambia | Prueba |
| Cobro de cuota anulado | No admite dólares (exige cobro aplicado); la declaración se resuelve como anulada al cerrar | Prueba (lote 3) + regla del cierre |
| Traslados | No hay traslados entre cajas ni hacia Tesorería para dólares: los dólares salen de la caja solo con movimientos manuales (extracción, gasto) que no pueden dejar el saldo en negativo. Tesorería opera solo en pesos | Revisión del código + prueba del lote 2 |
| Recepción con el cierre en curso | Espera el bloqueo y se rechaza («caja cerrada»), sin egreso en pesos ni dólares | **SQL Server real** (USD-REC-01) |
| Cierre con una recepción en vuelo | Espera e incorpora el cambio en pesos (egreso $ 150.000 con el vuelto) y los US$ 150; diferencia cero en las dos monedas | **SQL Server real** (USD-REC-02) |
| Cierre con una declaración en vuelo | Espera y se rechaza: no cierra con un cobro en dólares pendiente | **SQL Server real** (USD-REC-03) |
| Conciliación | El cambio es un egreso **en efectivo** de la caja en pesos (incluye el vuelto); el efectivo esperado = fondo + venta − cambio; el libro de dólares tiene arqueo propio | Prueba + cierres exactos en el navegador |

### 5. Alcance del selector global y venta pactada en USD

Revisado en el navegador (lab, `admin` con «USD»):

| Pantalla | Qué muestra con «USD» | Moneda |
|---|---|---|
| Catálogo / Inventario (precios y costos) | Equivalente en US$ | Visualización |
| Listas de precios, Cambios de precios, Valoración de stock | Equivalente en US$ | Visualización |
| Movimientos de stock, Dashboard, listados y reportes | Equivalente en US$ a la cotización vigente (o la de cada operación) | Visualización |
| Asistente de ventas (crear/editar, «Confirmar Mi Venta») | **Pesos**, sin convertir (formulario que guarda) | Comercial |
| Caja, recepción de dólares, comprobantes de cobro | Pesos y dólares billete tal como se cobraron | Cobrada |
| Reporte de IVA y documentos fiscales | Pesos | Fiscal |

**Corrección hecha.** Con los precios dolarizados, Catálogo, Listas de precios, Cambios de precios y Valoración de stock convertían los
pesos con la cotización **vigente** ($ 1.900) aunque los precios estaban calculados con la **aplicada** ($ 1.930): el US$ mostrado no
coincidía con el precio en dólares del producto (QA-CARO: US$ 23.260,87 en lugar de US$ 22.899,30). Ahora esas pantallas usan la
cotización aplicada a los precios (`ConfiguracionMoneda.CompraAplicada`), y el título del importe lo aclara. Verificado contra la base:
QA-CARO precio US$ 22.899,30 y costo US$ 14.879,34, iguales a `PrecioVentaUsd` y `PrecioCompraUsd`.

**Corrección hecha.** El aviso de éxito de una recepción («Recibidos US$ 10,00 (= $ 19.000,00)») se reconvertía en el detalle de la venta
(«= US$ 9,84»). Los avisos del detalle de la venta ahora informan lo registrado en su moneda (`data-moneda-fija`).

**Qué falta para pactar una venta comercial en USD manteniendo la facturación en pesos** (no implementado; requiere decisión):

1. **Datos de la venta:** moneda comercial (`ARS`/`USD`), total pactado en USD y cotización pactada (fuente, fecha e id). Hoy la venta solo
   guarda una trazabilidad informativa (`CotizacionAplicada`, `PrecioUnitarioUsd`).
2. **Asistente de ventas:** elegir la moneda comercial; precios de línea, descuentos, recargos por medio de pago y envío en USD; mostrar
   el equivalente en pesos con la cotización pactada.
3. **Cotización de la factura:** la factura se emite en pesos. Hay que definir qué cotización la convierte (la del pacto o la del día de
   emisión) y cómo se trata la diferencia entre la confirmación y la factura. **Decisión del contador** (relacionada con C-13 y D48-03).
4. **Cobro:** en USD (dólares billete, ya disponible) o en pesos a la cotización del día del cobro. Diferencia de cambio entre lo pactado
   y lo cobrado (C-13).
5. **Devoluciones y notas de crédito:** en qué moneda y con qué cotización se devuelve (hoy, D-14: en pesos).
6. **Reportes:** ventas pactadas en USD separadas de las pactadas en pesos, y totales por moneda comercial.
7. **Créditos personales:** ya existen en USD (fase 4); una venta pactada en USD con financiación tendría que reutilizarlos.
8. **Atomicidad:** con la venta pactada en USD, confirmar y recibir los dólares en un solo paso (alternativa (a) del punto 2).

### 6. Revisiones visuales que estaban pendientes

| Revisión | Viewport | Resultado |
|---|---|---|
| Recepción de dólares (con cobro declarado, aviso y descarte) | 768 | Correcta: tarjetas, campo, regla del vuelto, aviso ámbar y formulario de descarte sin cortes |
| Reporte de ventas en USD | 390 | Correcto: la tabla se desplaza dentro de su contenedor; importes sin cortes con la cotización de cada venta |
| Lista de cajas con un turno con dólares | 390 | Correcta: «y US$ 50,00 en dólares billete (aparte)» dentro del indicador |
| Compuerta cerrada | 390 / 1440 | Sin selector de moneda, sin botones ni secciones de dólares, sin sección del tope; acceso directo a la recepción rechazado con el motivo |

La compuerta cerrada se vio con una segunda instancia de la misma rama (puerto 5248), con el marcador de laboratorio renombrado solo
durante el arranque y sin inicializar la base; la instancia se apagó al terminar. Observación previa a la 4.8, no corregida (fuera de
alcance): a 390 px el panel lateral cerrado del layout deja una barra de desplazamiento horizontal del documento.

### Recorrido en el navegador (lab :5247, `admin`)

Apertura 7 (fondo US$ 50) → venta en efectivo VTA-202612-000011 ($ 23.959,09) con «Confirmar Mi Venta» (el asistente quedó en pesos con
la vista en USD) → «Recibir dólares billete» declaró el cobro → US$ 10 recibidos (sin vuelto; quedó pendiente $ 4.959,09) → el detalle de la
caja listó el cobro sin completar → **el cierre se rechazó** con el nombre de la venta → descarte con motivo (auditado) → cierre #7 exacto
($ 490.068,92 y US$ 60). Tope cambiado a US$ 50 y vuelto a US$ 100 desde la pantalla (dos eventos de auditoría). Apertura 8 (US$ 50)
para la revisión a 390 px y cierre #8 exacto.

### Matriz de aceptación del cierre

| Punto | Criterio | Evidencia | Estado |
|---|---|---|---|
| 1 | Tope configurable con permiso, motivo y auditoría | Pruebas (permiso, motivo, rango, auditoría, valor por defecto) + navegador (50 → 100, dos eventos) | Cumplido; valor **pendiente de aprobación comercial** |
| 2 | Sin ingreso ficticio si se interrumpe el cobro en dólares | Pruebas (declarado sin recibir bloquea el cierre; parcial; descarte; corte simulado) + SQL Server USD-REC-03 + navegador (cierre rechazado y descarte) | Cumplido (estado pendiente explícito) |
| 3 | Reintento idéntico; misma clave con otros datos rechazada | Pruebas (reintento exacto con vuelto; importe, venta, cotización y usuario distintos; histórico sin vuelto) | Cumplido |
| 4 | Devoluciones, anulaciones, traslados, cierres concurrentes, conciliación | Pruebas + SQL Server USD-REC-01/02/03 + cierres #7 y #8 exactos | Cumplido |
| 5 | Alcance del selector y brecha para venta pactada en USD | Navegador (Catálogo, Listas de precios, asistente) + base (QA-CARO) | Cumplido; venta pactada en USD **no implementada** (decisión pendiente) |
| 6 | Tres revisiones visuales | Navegador 768 / 390 / compuerta cerrada | Cumplido |
| 7 | Suite completa, SQL Server, revisión de Codex | Ver abajo | Cumplido con la aclaración de entorno |
| 8 | Documentación, matriz y commit | Este documento | Cumplido |

**Pruebas ejecutadas por Claude (máquina de validación):**

- Suite completa con SQL Server habilitado (1 h 9 min): 10.139 superadas, 22 con error, 44 omitidas. Diagnóstico de los 22:
  - **2 reales, corregidos:** el inventario versionado de acciones mutantes no tenía `Declarar`, `Descartar` y `GuardarVueltoDolares`
    (regenerado); el contrato de acciones mutantes no tenía como excepción el selector de visualización (`MonedaVisualizacionController.Cambiar`,
    preferencia personal del lote 1, mismo criterio que las notas personales).
  - **7 de `CancelarVsPagoLockModel`**: el catálogo base `qa_fin_conc_f48` no existía (el arnés lo espera creado). Creado: 6 pasan; I4 es un
    «FAIL esperado» documentado en la propia prueba (modelo TOCTOU con SQL directo, sin servicios; archivo idéntico al de `main`).
  - **6 FIN-ANT y D03-MIG-01**: tiempo de espera de LocalDB bajo la carga de la suite completa. Aparte: 13/13.
  - **7 HTTP de autorización y cuentas**: tiempo de espera del cliente HTTP bajo carga. Aparte: 154/154 de autorización; la transición de
    cuentas, dentro de la corrida siguiente.
- Corrida focalizada después de las correcciones (contrato de acciones, CajaDolares, configuración y visualización de moneda, transición de
  cuentas, SQL Server de la recepción): 201 superadas; los 7 con error eran los de `CancelarVsPagoLockModel` sin catálogo (ver arriba).
- SQL Server real de la fase: USD-REC-01, 02 y 03 pasan.
- Revisión de Codex (adversarial, N2): un hallazgo medium (reintento de recepciones anteriores a la migración), confirmado y corregido, con prueba.

## Pendientes (no los resuelve el software)

- **C-00** (asesor legal): habilitar la operación en dólares fuera del laboratorio.
- **C-12** (asesor legal): textos de contratos, pagarés y recibos en dólares; agregar los dólares cobrados a un recibo **legal**.
- **C-13** (contador): tratamiento contable de la diferencia de cambio.
- **Tasa de punitorio en dólares**: la define el propietario; no se inventa.
- **Facturar en dólares** (D48-03): decisión fiscal del contador.
- **Tope de vuelto** (D48-02): ya es configurable (permiso `moneda.configure`, motivo y auditoría); el valor inicial de US$ 100 queda
  **pendiente de aprobación comercial** del propietario.
- **Venta pactada en USD con factura en pesos**: requiere las decisiones listadas en «Cierre de la fase», punto 5 (cotización de la
  factura y diferencia de cambio: contador, C-13 y D48-03).
- **Política de cancelación con dólares recibidos** (aplicada: se devuelve en pesos, los dólares quedan en caja): confirmar con el
  propietario y el contador.
- Integración: la rama no se fusiona, no se migra ninguna base real y no se despliega sin autorización específica.
