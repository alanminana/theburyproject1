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
