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
| Vuelto | En pesos, y **menor** al equivalente de un billete de US$ 100 |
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

## Pendientes (no los resuelve el software)

- **C-00** (asesor legal): habilitar la operación en dólares fuera del laboratorio.
- **C-12** (asesor legal): textos de contratos, pagarés y recibos en dólares; agregar los dólares cobrados a un recibo **legal**.
- **C-13** (contador): tratamiento contable de la diferencia de cambio.
- **Tasa de punitorio en dólares**: la define el propietario; no se inventa.
- **Facturar en dólares** (D48-03): decisión fiscal del contador.
- **Tope de vuelto** (D48-02): confirmar con el propietario si US$ 100 es el adecuado.
- Integración: la rama no se fusiona, no se migra ninguna base real y no se despliega sin autorización específica.
