# UI Component Registry

Catálogo de lo reutilizable del frontend. Consultarlo **antes** de crear CSS, JavaScript o Razor
(protocolo en `AGENTS.md` → "Antirredundancia de frontend"). Las reglas de diseño siguen en
[ERP-UI-STANDARD.md](./ERP-UI-STANDARD.md); el estado por pantalla, en
[UI-REFACTOR-STATUS.md](./UI-REFACTOR-STATUS.md), y su detalle, en el [historial](./historial/UI-REFACTOR-STATUS-historial.md).

Línea base: GLOB-00 y GLOB-01A, 2026-12-09, `origin/main` `fdd7cdd7`. Lista nominal de archivos: [ui-frontend-inventory.csv](./ui-frontend-inventory.csv). Los conteos de consumidores son archivos que
mencionan el símbolo (búsqueda textual) y sirven para dimensionar impacto, no como prueba de uso en runtime.

**Estados**

| Estado | Significado |
|---|---|
| `canónico` | Usar este. No crear otro con el mismo fin. |
| `local` | Válido dentro de su módulo; promoverlo antes de usarlo desde otro. |
| `legacy` | No usar en código nuevo; migrar solo al intervenir esa pantalla. |
| `consolidar` | Hay implementaciones paralelas; requiere decidir la canónica. |
| `verificar` | Sin consumidores detectados o incierto; no borrar sin comprobarlo. |

## 1. Base global (cargada por `Views/Shared/_Layout.cshtml`)

| Nombre | Archivo | Uso y contrato | Estado |
|---|---|---|---|
| Paleta | `css/palette.css` (`--pal-*`) | Única fuente de color. Sin hex ni rgb literales en CSS o vistas nuevas. | canónico |
| Tokens ERP | `css/theme-ml.css` (`--erp-*`) | Superficies, bordes, texto y primario. Se definen **solo** ahí; el archivo no redefine componentes. | canónico |
| Utilidades Tailwind v4 | `css/tailwind-input.css` → `css/tailwind.css` (generado, versionado) | `npm run css:build` / `css:check` (`AGENTS.md` → "CSS compilado"). Hay 73 clases usadas en código que se excluyen a propósito (pendientes de revisión visual, lista en la fuente): no tienen efecto. | canónico |
| Layout | `css/layout.css`, `js/layout.js` | Sidebar, header, menú de usuario (`data-user-menu*`), skip link. Estructura: `#erp-app-shell` > `aside#sidebar` + `#erp-columna` > `header` + `main#main-content` (único contenedor con scroll, `data-moneda-raiz`; el header queda fuera). | canónico |
| Botón flotante de reporte | `css/layout.css` (`.floating-ticket-action`, `.is-apartado`, `scroll-padding-bottom` de `#main-content` a más de 1400 px), `js/floating-ticket-action.js` | Solo visible a más de 1400 px. Se aparta (visibility) mientras tapa un botón o enlace del contenido (al menos ¼ de su ancho, fuera de tablas) o el elemento con foco; el foco por teclado deja libre su franja (WCAG 2.4.11). Prueba: `e2e-js/boton-flotante-reporte.spec.js`. Candidato a integrarse en `js/layout.js`. | canónico |
| Fuentes | `css/local-fonts.css`, `wwwroot/fonts` | Inter, Hanken Grotesk, JetBrains Mono y Material Symbols, todas locales. No enlazar Google Fonts en vistas: la CSP no lo permite. De Material Symbols se sirve solo la instancia recortada (`-fill`); la fuente completa, origen para regenerarla, está en `scripts/frontend/fuentes-origen/` y no se publica. | canónico |
| Responsive del sistema | `css/erp-responsive-system.css` (`erp-page-shell` + `erp-page-shell-xl`, alto del shell y ajustes táctiles) | El andamiaje sin consumidores (`erp-page-header`, `erp-filter-*`, `erp-kpi-*`, `erp-modal-*`, `erp-empty-state`, `erp-mobile-card`) se retiró en GLOB-02B; `erp-page-shell-sm/md/lg/fluid` y `erp-table`, también sin uso, el 2026-12-19. | canónico |

## 2. Componentes CSS compartidos (`css/shared-components.css`)

| Componente | Clases | Vistas | Estado |
|---|---|---|---|
| Botones | `btn-erp-{primary,secondary,ghost,success,warning,danger}`, `btn-erp-sm`, `btn-erp-icon`, `btn-erp-block` | 82 | canónico |
| Botones anteriores | `btn btn-*`, `btn-xs` | 39 / 3 | legacy |
| Acción de fila | `row-action` (+ modificadores) | 27 | canónico |
| Card | `card-erp`, `card-erp-panel`, `card-erp-metric-*` | 56 | canónico |
| Badge | `badge-erp-*` | 27 | canónico |
| Chip | `chip-erp-*` | 3 | canónico (definir frente a badge) |
| Alerta | `alert-erp-*` | 12 | canónico |
| Campos | `input-erp`, `select-erp`, `*-sm` | 9 | canónico; los módulos tienen variantes (`catalogo-input`, `venta-input`, `caja-select`): consolidar. `credito-input` se retiró el 2026-12-19 (sin uso) |
| Filtros | `filter-panel-erp` (+ `__body`), `filter-input-erp`, `filter-select-erp` | 8 | canónico (comportamiento en `module-index.js`) |
| Tabla | `table-erp-wrapper` | 20 | canónico |
| Encabezado de sección | `section-header-erp`, `hero-erp` | 1 / 3 | legacy (`hero-erp`: ver STANDARD §4) |
| Iconos | Material Symbols + `icon-erp-sm` (16), `icon-erp` (20), `icon-erp-md` (20), `icon-erp-lg` (22) | Normalización en `layout.css`; tamaños solo en `shared-components.css`. | canónico |
| Ancho porcentual | `progress-w-0…100` | global | canónico (evita `style=` inline por CSP) |

## 3. CSS transversal por función

| Nombre | Archivo | Uso | Estado |
|---|---|---|---|
| Tabla a tarjetas en teléfono | `erp-table-cards.css` + `erp-table-cards.js` | `<table data-erp-cards>`; `data-card`, `data-card-label` en `<th>`. 47 vistas. | canónico |
| Aviso de scroll horizontal | `horizontal-scroll-affordance.css` + `.js` | `data-oc-scroll*`; `TheBury.initHorizontalScrollAffordance()`. 34 vistas. | canónico |
| Acción masiva sobre tabla con formularios por fila | `Views/MercadoLibre1/Listings.cshtml` | No envolver la tabla en el formulario masivo: dejarlo hermano y asociar sus controles con `form="id"`. | canónico |
| Pestañas de módulo | `modulo-tabs.css` + `modulo-tabs.js` + `_ModuloTabs.cshtml` | Una URL por pestaña, `aria-current`; modelo `BarraModulo` desde `Helpers/NavegacionModulos.cs`. | canónico |
| Resaltado de validación | `validation-motion.css` + `.js` | Automático; no valida. | canónico |
| Ayuda «¿Cómo funciona?» | `erp-ayuda.css` + `erp-ayuda.js` | Botón del header siempre visible con sesión: abre el `<dialog data-erp-ayuda>` de la vista o, si no hay, el panel general (`_AyudaGeneral`, `data-erp-ayuda-general`). Clases `lp-*`. Además: buscador del panel (`form[data-ayuda-buscador]`, `data-ayuda-buscador-{raiz,estado,resultados,defecto}`), simuladores de las guías (`[data-ayuda-sim]` + `data-ayuda-sim-out`/`-error`; el servidor calcula) y acciones comunes clonadas de `#erp-ayuda-acciones` (`data-erp-recorrido-iniciar`). Desde el 2026-12-20. | canónico |
| Centro de ayuda | `ayuda-centro.css` (`ayuda-*`) + `AyudaController` + `Views/Ayuda/**` | `/Ayuda`: buscador, guías por módulo y rol, guía con capturas y «Quién puede hacerlo». Catálogo en `Helpers/Ayuda/CatalogoAyuda.cs`; texto en parciales `Views/Ayuda/Guias/<Modulo>/_<Guia>.cshtml` que también muestra el diálogo de la pantalla. Procedimiento: `docs/ui/ayuda/como-agregar-una-guia.md`. Desde el 2026-12-20. | canónico |
| Recorridos guiados | `erp-recorrido.js` + Driver.js 1.14.0 (`wwwroot/lib/driver.js`, MIT) + tema `.erp-recorrido` en `erp-ayuda.css` | `_Layout` serializa los recorridos de la pantalla en `<script type="application/json" id="erp-recorridos">` y carga Driver.js solo si hay alguno. Inicio: `data-erp-recorrido-iniciar`, evento `erp-recorrido:iniciar` o `?recorrido=<clave>`. Solo resalta: bloquea la interacción y el envío de formularios; salta lo que no se ve. Anclas: `#id` existente o `data-ayuda-ancla`. Desde el 2026-12-20. | canónico |
| Moneda visible | `moneda-visualizacion.css` + `.js` | Selector ARS/USD del header (`.moneda-vis--encabezado`; en angosto, dentro del menú de usuario como `.moneda-vis--menu`). | canónico |
| Cotizaciones del encabezado | `layout.css` (`.cot-enc*`) + VC `DolarCotizacion` vista `Encabezado` | Oficial (efectiva) y blue informativo, compra/venta, fecha y desactualizada. `<details>` nativo, sin JS: chip con los cuatro valores ≥1280, resumen + panel 640–1279, icono + panel <640. Lee la base con caché de 60 s; nunca consulta proveedores. Solo `_Layout`. | canónico |
| Equivalente en dólares del catálogo | `inventario-pantallas.css` (`.inv-col-equivalente`, `.inv-table--con-equivalente`, `.inv-results__cotizacion`) | Columna «Equivalente US$» y rótulo de la cotización usada; la calcula el servidor (`CotizacionEquivalentes`, `FormatoUsd`). Con el mismo peso visual que los pesos y a su lado. «Precio base US$» y «Costo US$» (este, solo con `productos.update`) son columnas que se pueden agregar. Con «Ver en USD» cada importe en dólares va antes que su par en pesos (`data-moneda-principal="USD"` en la tabla). Las celdas en pesos llevan `data-moneda-fija`. | local |
| Columnas configurables | `ViewModels/ColumnaTabla.cs` (`ColumnaTabla`, `PanelColumnas`) + `Shared/_TablaColumnaEncabezado` + `Shared/_TablaColumnasPanel` + `Shared/_TablaColumnasBoton` (el botón, en el último encabezado de la tabla; Inventario conserva el suyo en su barra) + `erp-tabla-columnas.js` + `erp-tabla-columnas.css` | Una sola lista del servidor arma encabezado, celdas (`data-col`) y el panel «Columnas» (`popover`): mostrar, ordenar (botones o arrastre con mouse; cada importe se mueve con su equivalente en dólares), ancho mínimo y «Restablecer». `Protegida` = no se oculta. El panel declara `data-columnas-pantalla`, `-usuario`, `-tabla` y `-evento` (evento que avisa que la tabla se reemplazó). Preferencia en `localStorage`: `erp:<pantalla>:columnas:v1:<usuario>`. Solo cuando la tabla es tabla. Usos: Inventario › Productos (`ColumnasCatalogo`, conserva la clave anterior), Ventas (`ColumnasVentas`), Cotizaciones (`ColumnasCotizaciones`), Devoluciones y Garantías (`ColumnasDevoluciones`), Historial del dólar, Recargo por atraso (Crédito personal) y Plantillas de documentos. Las marcas que el script mira por presencia se escriben enteras (`@(cond ? "data-protegida" : null)`): Razor no omite un `data-*` con valor null. Prueba: `e2e-js/erp-tabla-columnas.spec.js`. Compartido desde el 2026-12-21. | canónico |
| Pantallas de lectura cómoda | `erp-legible.css` (clase `erp-legible` en el contenedor) + escala `--erp-fs-*`, `--erp-control*` en `theme-ml.css` | Lleva los componentes canónicos a 16 px (15 en tablas), controles de 40/44 px y contraste 7:1, y suma piezas de pantalla: `.erp-encabezado`, `.erp-seccion` (`<section>` o `<details>`), `.erp-plegables` (varios `<details>` en una sola sección: lista de renglones que se abren en su lugar), `.erp-datos`, `.erp-total`, `.erp-campo` (`__ayuda`, `__error`), `.erp-opcion`, `.erp-tabla`, `.erp-filtros-rapidos`, `.erp-barra-accion`, `.erp-dialogo`, `.erp-vacio`. La adoptan Ventas y Configuración (2026-12-21); los demás módulos, al rediseñarse. No crear tamaños propios en CSS de módulo. Superficies: `--erp-seccion`, `--erp-seccion-borde` y `--erp-linea` (también para lo que un módulo dibuje como sección). | canónico |
| Listado con búsqueda en vivo | `erp-listado.css` + `erp-listado.js` | Buscador, «Más filtros», filtros rápidos, tabla que en teléfono es tarjeta, y páginas; dentro de `.erp-legible`. El formulario lleva `data-listado="<id de la región>"` y un `input[type=search]`; la búsqueda pide la misma dirección con `parcial=true`, reemplaza la región y avisa con el evento `listado:resultados` (es el `Evento` del panel «Columnas»). Las celdas llevan `data-col`: numero, fecha, cliente, estado, pago y total tienen lugar propio; cada pantalla suma en su CSS lo demás. Usos: Ventas, Cotizaciones y Devoluciones. Prueba: `e2e-js/erp-listado.spec.js`. Desde el 2026-12-21. | canónico |
| Detalle con acción principal | `venta-detalle.css` (`.venta-detalle*`) | Encabezado con total, acción principal y «Más acciones», productos a la izquierda y datos a la derecha, secciones plegables. Usos: Venta, Cotización y Devolución (con notas de crédito); un cambio ahí se revisa en las tres. Si lo necesita otro módulo, promoverlo a `erp-detalle`. | local compartido |
| Monedas de la venta | `.erp-moneda` y `.erp-cuenta` de `erp-legible.css` + `TheBury.mostrarTotalUsd()` y `TheBury.cuentaEnRenglones()` de `shared-ui.js` | Regla única: manda, en grande, la moneda de la venta; debajo, en chico, la otra. En dólares, «US$ …» y «Se factura en pesos: $ …»; en pesos, «$ …» y, si hace falta, «≈ US$ …» informativo. Nombres fijos en pantalla: «Moneda de la venta» y «Moneda de cobro»; la cotización se nombra «Dólar a $ …» con su origen debajo. Una cuenta (cotización, resto, vuelto) va en renglones `.erp-cuenta`, con el resultado en `.erp-cuenta__resultado`. Los importes vienen del servidor. | canónico |
| Calculadora de conteo por denominación | `Caja/_ConteoDenominaciones` (`ConteoDenominacionesViewModel`) + `caja-conteo-denominaciones.js` + `caja-module.css` (`.cc-conteo*`, `.cierre-conteo`) | Suma billetes y monedas en centavos; no se envía ni se guarda. En el detalle de la caja (pestaña Conciliación) compara contra la caja esperada; en Cerrar caja va plegada bajo el efectivo y «Usar como efectivo contado» copia el total (y el desglose a «Detalle del arqueo» si está vacío). Ahí sus campos se asocian con `form=` a un formulario vacío fuera del de cierre (mismo patrón que la acción masiva de Mercado Libre). Desde el 2026-12-20; antes, bloque propio de `caja-conciliacion.js`. | local compartido |
| Cierre de caja por moneda | `caja-module.css` (`.cierre-moneda`, `.cierre-acciones`, `.grid-kpi--cierre`, `data-caja-*`) + `caja-cerrar.js` | Tarjetas de arqueo pesos/dólares, declaración opcional de dólares encontrados (`<details>`), barra de acción fija con aviso irreversible. Solo Cerrar caja. | local |
| Foco de modales de Seguridad | `js/seguridad-module.js` (`bindModalFrame`) | Atributo `data-modal-foco` en la tarjeta: foco inicial, Tab contenido y retorno. Hoy solo los modales de Usuarios. | local |
| Configuración | `configuracion-general.{css,js}` (`.cfg-page`, `.cfg-formulario`, `.cfg-angosto`, `data-cfg-*`), `ConfiguracionPago/_ConfiguracionPagoTabs`, `ConfiguracionCliente/_EncabezadoConfiguracion` y `_BarraGuardado`, `Helpers/NavegacionConfiguracion` | Base de todas las pantallas de Configuración, sobre `erp-legible`. **Marco:** todas las secciones ocupan el ancho de `.cfg-page` y empiezan a la misma altura; la explicación va adentro (`.cfg-intro`) y `.cfg-angosto` limita solo campos, nunca la sección. **Navegación:** una sola definición con los permisos de cada controller, en cuatro grupos (Ventas y cobros · Dólar · Créditos y mora · Datos y documentos) dibujados por `_ModuloTabs`. **Formulario:** `form[data-cfg-form]` con `[data-cfg-barra]` avisa los cambios sin guardar y descarta sin salir; `data-cfg-rechazado="si"` cuando el servidor lo devuelve; `data-cfg-validar` pone el mensaje junto al campo; un error dentro de un `<details>` lo abre; `cfg:restablecido` avisa que se descartó. Lo propio de cada grupo va en `configuracion-pagos`, `dolar-cotizacion`, `configuracion-creditos` y `configuracion-datos`. Rehecha el 2026-12-21. | local compartido |
| Medios de pago | `Helpers/MediosPagoUi` (`MediosPagoUiTests`) + `_MediosPlanes`, `_MediosQuitados`, `_MediosDialogos` + `configuracion-pagos.js` | Un renglón desplegable por tarjeta (`MediosPagoUi.Grupo`, `.erp-plegables`) con una fila por cuota; `data-medios-fila` identifica lo que se marca después de guardar y `data-medios-plegable`, lo que se recuerda desplegado. Un diálogo por entidad, para altas y cambios. El botón que lo abre lleva en `data-medios-datos` el título, dónde se guarda y los valores por nombre de campo; tras un rechazo, `data-medios-reabrir` lo abre con lo escrito. El porcentaje viaja con signo; en pantalla se elige «Recargo» o «Descuento». Desde el 2026-12-21. | local |
| Estado del dólar | `Helpers/DolarHoyUi` (`DolarHoyUiTests`) + `ConfiguracionMoneda/_DolarHoy` | Decide **un** estado y **un** aviso, en este orden: sin cotización, valor por revisar, falló la consulta, dato viejo, al día. No sumar otro cartel al lado: agregar el caso ahí. Desde el 2026-12-21. | local |
| Contrato pendiente sin permiso | `ContratoVentaCredito/_QuienPuedeGenerar` | Texto único para quien ve el contrato pendiente y no puede generarlo; refleja la autorización de `Generar`. Lo usan Venta, Crédito y Preparar. | local |
| Reportes | `reportes-ui.{css,js}` (`rep-*`), `valoracion-stock.css`, `Reporte/_ReporteNav` | Navegación bajo `_ModuloTabs`, filtros e indicadores. | local |
| Planillas | `planillas.css` (`planillas-page`, `planilla-pasos`, `planilla-descarga`, `planilla-columnas`, `planilla-archivo`, `planilla-cambios`, `planilla-resumen`, `planilla-tabla`) | Bajar, completar y subir una planilla, y su vista previa (antes → después): Planillas (`Index`, `Lote`) y Calidad de datos (`Corregir`, `Correccion`, y la tabla de `Index`). `planilla-tabla` es la tabla con una columna larga (`data-col="problemas"`). Promovido desde `calidad-datos.css` el 2026-12-24; ahí queda solo lo propio de Calidad de datos (`calidad-problemas`, `calidad-herramientas`). | local compartido |
| Componentes de Inventario | `inventario-ui.css`, `inventario-pantallas.css` (`inv-*`) | `_Layout` carga las dos hojas juntas en el módulo inventario. 38 vistas con `inv-`. Un nombre no se repite entre ellas con otro significado: se mezclan (`.inv-opciones` es del diálogo de entidad; los filtros de Unidades usan `.inv-filtro-opciones`). | local (candidato a promover) |
| Standalone | `standalone-tokens.css` | Páginas sin `_Layout` (login, imprimibles). | canónico |

El resto de `wwwroot/css/*-module.css` y `venta-*.css` es CSS de módulo (`local`, STANDARD §12.1).

## 4. JavaScript compartido (global desde `_Layout`)

| API / atributo | Archivo | Uso y contrato | Estado |
|---|---|---|---|
| `TheBury.confirmAction(msg, fn, opts)`, `confirmActionWithNote` | `shared-ui.js` + `_ConfirmModal.cshtml` | Confirmación global sobre `<dialog>` modal: apta sobre otro modal; retiene Esc y Tab mientras está abierta (STANDARD §10). | canónico |
| `data-confirm` (`<form>`, botón o enlace), `<form data-confirm-message>`; `-title`, `-label`, `-tone` | `csp-actions.js` (único interceptor) | Confirmación declarativa con el modal compartido. Al aceptar repite el gesto (`click()` o `requestSubmit(submitter)`); sin modal disponible usa `confirm()` nativo. No agregar handlers de confirmación propios sobre estos formularios. Rojo solo para acciones destructivas o irreversibles; el resto `data-confirm-tone="primary"`. Un `<input name="id">` pisa `form.id`: usar `getAttribute('id')`. | canónico |
| `InvUI.confirmar(opts)` | `inventario-ui.js` | `<dialog>` modal con motivo opcional; apto sobre otro modal. | local (candidato a canónico) |
| `TheBury.anclarPopover(popover, () => disparador)` | `shared-ui.js` | Ubica un `popover` fijo junto a su disparador (debajo, arriba o apoyado en el borde inferior) y lo reubica al cambiar el tamaño o desplazar. Los `.erp-menu[popover]` lo usan solos; también el menú de fila de Inventario y el panel «Columnas». Reemplazó a `InvUI.anclar` el 2026-12-21. El anclaje por CSS todavía no es Baseline. | canónico |
| `data-prevent-double-submit` | `shared-ui.js` | Obligatorio en formularios que mueven dinero o stock. Bloquea también los botones externos asociados con `form="id"`. Si el formulario tiene confirmación propia en JS, no volver a preguntar con `dataset.submitting === '1'`. 43 vistas. | canónico |
| `Helpers/VentaAccionesUi`, `VentaEstadoUi` | servidor (C#) | Qué acciones ofrece una venta según estado, permiso, caja y autorización, y el nombre único de cada estado. Lo usan el listado y el detalle: no volver a calcular acciones en la vista. `venta-submit-guard.js` se retiró el 2026-12-21 (lo cubre `data-prevent-double-submit`). | local |
| `Helpers/CotizacionEstadoUi`, `DevolucionEstadoUi`, `NotaCreditoUi` | servidor (C#) | Estado, vencimiento y próximo paso de cotizaciones, devoluciones, garantías, reclamos al proveedor y notas de crédito, en palabras. Salen de los estados guardados: no agregan ninguno. `ListadoCotizaciones` y `ListadoDevoluciones` usan la misma condición para el contador y para el filtro. Desde el 2026-12-21. | local |
| `Helpers/CsvErp` | servidor (C#) | CSV del ERP: `;`, UTF-8 con BOM (`ConBom`), comillas con `""` y neutralización de fórmulas (`Celda`, CWE-1236; `QuitarNeutralizacion` al volver a leer). `Leer` lee un CSV con celdas entre comillas y saltos de línea. Lo usan las exportaciones de Devoluciones y Garantías, Diferencias de cambio y Calidad de datos, las planillas (`EscritorPlanilla`, `LectorPlanilla`) y el importador de maestros: una exportación nueva lo usa, no arma su propio escape. Promovido desde `DevolucionService` el 2026-12-24. | canónico |
| `Services/Planillas/EscritorPlanilla`, `LectorPlanilla`, `PlanillaService`, `ListadosPlanillaService`, `PlanillasUi` | servidor (C#) | Planillas en Excel (`.xlsx`, ClosedXML: hojas «Datos», «Listas válidas» e «Instrucciones») y CSV (`CsvErp`) con las mismas columnas. `LectorPlanilla` detecta el formato y aplica los límites (tamaño, filas, contenido descomprimido), y deshace la neutralización del CSV; Excel se abre o se arma con turno (`TurnoExcel`, dos libros a la vez: `EscritorPlanilla.EscribirAsync` devuelve null sin turno y se avisa con `SinTurno`); `PlanillaService` prepara la vista previa (firma por fila con la huella de los valores editables), aplica una sola vez con el servicio de cada maestro, descarta y lista «Tus planillas anteriores»; `ListadosPlanillaService` trae lo filtrado con la misma búsqueda de cada listado (`FiltroPlanilla`, con los nombres de parámetro del listado); `PlanillasUi` decide quién baja y quién cambia datos. Lo usan Planillas y Calidad de datos (perfiles `PerfilPlanilla.Datos` y `.Calidad`): una planilla nueva se agrega como perfil, no con otro lector o escritor. | canónico |
| `TheBury.formatCurrency(n)` | `shared-ui.js` | ARS. Solo 6 archivos lo usan; hay formateadores propios en más de 20 scripts. | canónico, adopción baja |
| `TheBury.formatUsd(n)` | `shared-ui.js` | Dólares es-AR con dos decimales y espacio no separable (`US$ 1.234,50`). Lo usan `caja-cerrar.js`, `caja-abrir.js`, `moneda-cobro.js`, `cotizacion-conversion.js`, `venta-create.js` y `venta-moneda-comercial.js`; `configurar-venta-credito.js`, `credito-adelanto.js` y `credito-pagar-cuota.js` conservan el suyo (migrar al intervenir cada pantalla). Del lado servidor, `Helpers/FormatoUsd`. | canónico |
| `TheBury.mostrarTotalUsd(total, usd)`, `TheBury.cuentaEnRenglones(filas)` | `shared-ui.js` | Total con la moneda de la venta en grande (`[data-total-usd]`, `[data-total-pesos]` con `[data-total-factura]` adentro) y cuenta en renglones (`<dl class="erp-cuenta">`; cada fila `{ concepto, importe, nota, resultado }`, siempre como texto). | canónico |
| `TheBury.escapeHtml(valor)` | `shared-ui.js` | Escapa `& < > " '`: sirve en texto y dentro de atributos. No usar `textContent` → `innerHTML` para armar atributos: no escapa comillas. | canónico |
| `TheBury.normalizeText`, `show`, `hide`, `autoDismissToasts` (`.toast-msg`) | `shared-ui.js` | Helpers y cierre automático de toasts. Descarta `.toast-msg` y los ids que empiezan con `toast-`. | canónico |
| Evento `catalogo:toast` (`detail: { message, type: 'success' \| 'error' \| 'warning' }`) | `shared-ui.js` (región `#avisos-flotantes`) + `layout.css` | Aviso flotante, abajo a la derecha, para todo el ERP. Los avisos se apilan en la región; con el botón flotante de reporte a la vista, la región sube sobre su franja. El mensaje va como texto. Registro único: una pantalla no vuelve a escuchar el evento. Lo emiten los modales de Catálogo y `ticket-panel.js`. | canónico |
| `<div role="tablist" data-tabs-teclado>` | `shared-ui.js` | Flechas, Inicio y Fin; tabindex itinerante que sigue a `aria-selected`. Activa con `click()`: la pantalla conserva su lógica. Solo tablists presentes al cargar la página. Créditos, Conciliación de caja y Plantillas de contrato. | canónico |
| `data-action` (`print`, `history-back`, `stop`, `toggle-hide`, `submit-closest-form`, `call`, `call-self`), `data-toggle`, `data-hide`, `data-fn` + `data-args`, `data-change-fn`, `data-submit-fn` | `csp-actions.js` | Reemplaza handlers inline (CSP sin `unsafe-inline`). Solo invoca funciones de la lista cerrada `PERMITIDAS`. `remove-closest`, `click-id`, `data-input-fn`, `data-key-fn`/`data-keys` y `data-change-next-opacity` se retiraron el 2026-12-19 por falta de uso; un test impide volver a usarlos sin reponer su rama. | canónico |
| CSRF automático | `csrf-fetch.js` | Agrega `RequestVerificationToken` a `fetch`/XHR mutantes del mismo origen, solo hacia `/api/*` y `Cliente/ActualizarBcra`. Ahí no añadirlo a mano; un `fetch` a un endpoint MVC (formularios, acciones de controller) lleva el token del formulario o del `<meta name="csrf-token">` a mano. | canónico |
| `data-rule` (`nombre`, `dni`, `documento`, `telefono`, `monto`…) | `input-rules.js` | Filtro de tipeo; la autoridad es el servidor. 13 vistas. `documento` sigue al tipo elegido en su `data-tipo` (regla de la opción, ver `_TipoDocumentoOpciones`). Además repone la coma decimal en todo `type="number"` editable, salvo `data-rule="none"`. | canónico |
| `data-fecha` (`hoy`, `hoy-libre`) | `fecha-defaults.js` | Defaults de fecha en día/hora comercial argentina (no la del navegador); expone `TheBury.ahoraComercial()` para validar contra la hora del servidor. 17 vistas. | canónico |
| Token de cotización | `token-monetario.js` + VC `TokenMonetario` | Contrato del modo dolarizado; no quitar. | canónico |
| Fixes jQuery Validate | `jquery-validate-{defaults,number-es-ar,step-fix,messages-es}.js` + `_ValidationScriptsPartial` | Formularios con validación cliente: usar el parcial. Los mensajes van como texto (`escapeHtml`) y los campos de afuera del formulario (`form="…"`) los valida el servidor. | canónico |

### Opcionales (se incluyen por vista)

| API | Archivo | Uso | Estado |
|---|---|---|---|
| Índices: panel de filtros plegable | `module-index.js` | Ids `btn-toggle-filtros` y `filtros-body`. El estado del panel vive en `data-expanded`; el script mantiene `aria-expanded` igual (lo fija al cargar). Las ramas de limpiar filtros (`filterForm`/`btnLimpiar`) y borrar (`data-delete-url`) se retiraron el 2026-12-19: no tenían consumidores. | canónico |
| `TheBury.createProveedorModal` | `proveedor-modal-base.js` | Drawer con foco atrapado, aviso de cambios y errores del servidor. Solo Proveedor. | local (candidato) |
| Diálogo de entidad | `catalogo-entidad-modal.js` + `_EntidadDialogo.cshtml` | Alta y edición de Categoría y Marca. | local |
| `VentaModule.{bindModal, initSharedUi, initScrollAffordance, requiereCredito}` | `venta-module.js` | Comportamiento compartido de Venta. | local |
| Texto en español de códigos de Mercado Libre | `Views/MercadoLibre1/_MlTexto.cshtml` | `(tipo, valor)`: estados, enums y operaciones; un valor desconocido se muestra tal cual. | local |
| Selector de producto de Mercado Libre | `mercadolibre-producto-picker.js` | Buscar y elegir el producto a vincular, en `Listings`, `Listing` y creación. | local |
| Zona de arrastre y validación de archivo | `documento-module.js` (`DocumentoCliente`) | Compartida entre la página y el diálogo de carga. | local |
| Documentos | `documentos-abrir.js` (+ `_DocumentosAbrir`), `documentos-preview.js`, `documentos-firma.js` | Abrir, previsualizar y firmar. El visor de `documentos-preview.js` también se usa en `DocumentoCliente/Details`, con `documento-cliente-preview.js` para pedir el archivo y mostrar imágenes. | local |

## 5. Razor compartido

### ViewComponents (`ViewComponents/`, vistas en `Views/Shared/Components/`)

| Componente | Fin | Estado |
|---|---|---|
| `MonedaVisualizacion`, `MonedaCobro`, `MonedaComercialVenta`, `DolarCotizacion`, `NotaCotizacionAplicada`, `TokenMonetario`, `CajaDolares` | Circuito de dólares. Reutilizar: no recalcular conversiones en vistas ni JS. `DolarCotizacion` tiene dos vistas: la tarjeta (`Default`) y la del encabezado (`Encabezado`). Equivalentes informativos: `IMonedaVisualizacionService.ObtenerCotizacionEquivalentesAsync` (D-5) y `Helpers/FormatoUsd`. | canónico |
| `DocumentosOperacion` | Documentos de una operación (Venta, Crédito, Cotización). | canónico |
| `ClienteReferencias`, `VentaCostoServicios` | Bloques de Cliente y Venta. | local |
| `CalidadDatosAviso` | Aviso de datos por completar o revisar (`InconsistenciasDatos` abiertas). Sin `id`: cantidad de la entidad con enlace a Calidad de datos, solo con `calidaddatos.view` (vista `Default`, `data-calidad-aviso`). Con `id`: los problemas de ese registro para quien lo edita (vista `Registro`, `data-calidad-aviso-registro`). `clase` agrega márgenes de la pantalla anfitriona. Lo usan Clientes, Proveedores y Catálogo; otra pantalla que lo necesite lo invoca, no copia el aviso. Estilos de la pantalla central: `css/calidad-datos.css` (local). | canónico |

### Parciales transversales

| Parcial | Consumidores | Estado |
|---|---|---|
| `_Layout`, `_ConfirmModal`, `_ModuloTabs`, `_DocumentosAbrir`, `_NotasRapidasPanel`, `_TicketModal`, `_TicketPanel`, `_AyudaGeneral` | `_Layout` | canónico |
| `_ValidationScriptsPartial` | 21 vistas | canónico |
| `_EstadoUnidadBadge` | Producto, Devolución (4) | canónico |
| `_ActualizarDatosClienteModal`, `_CompletarDatosClienteModal` | Cliente, Venta, Crédito, Cotización | canónico |
| `_TipoDocumentoOpciones` (`TipoDocumentoOpcionesViewModel`) | Las `<option>` de todo `<select>` de tipo de documento de identidad, desde el catálogo `Helpers/TiposDocumentoIdentidad` (DNI, LE, LC, CI, Pasaporte, Documento extranjero, CUIT, CUIL, CDI). Cada opción lleva su regla en `data-ident-numerico`, `-min`, `-max`, `-patron`, `-regla`, `-ejemplo`, `-abrev` y `-cuil` (`partes`/`numero`/`libre`): la lee `input-rules.js` (`data-rule="documento"` + `data-tipo="#select"`; con `data-ident-pattern` también mantiene `pattern`, y `data-msg-formato` solo si el campo no muestra la regla en su ayuda `data-ident-ayuda`) y `cliente-cuil.js` (`[data-cuil-modo]`). Un tipo guardado que no está en la lista se conserva visible. Usos: titular y cónyuge del cliente, `_CompletarDatosClienteModal`, contacto sin registrar del Cotizador, titular de la empresa (Configuración › Documentos › Empresa) y vendedor de la plantilla de contrato. No escribir opciones de tipo de documento a mano. Prefijo `data-ident-*`, no `data-doc-*` (es del módulo Documentos: `documentos-config.js` busca `[data-doc-ejemplo]` en toda la página). Desde el 2026-12-23. | canónico |
| `_PlanillaPasos` (`PlanillaPasosVista`), `_PlanillaFilas` (`PlanillaFilasVista`), `_PlanillasAnteriores` (`PlanillasAnterioresVista`) | Planillas (`Index`, `Lote`) y Calidad de datos (`Corregir`, `Correccion`): los tres pasos (descargar en Excel o CSV, qué columnas cambiar, subir con `data-prevent-double-submit`), la vista previa y el resultado (`planilla-cambios`, `planilla-errores`, `planilla-avisos`), y la lista de planillas anteriores. Estilos en `planillas.css`. | local compartido (2026-12-24) |
| `_PlanillasBoton` (`PlanillasBotonVista`) | Botón «Planillas» de Clientes, Proveedores y el Catálogo (productos, categorías y marcas): lleva a «Planillas de …» con el filtro del listado (`PlanillasUi.ParametrosDelFiltro`) y aparece solo si esa pantalla deja entrar (`PlanillasUi.PuedeEntrar`); `data-planillas-boton`. `data-planillas-filtro` lista los parámetros que lleva: un listado que filtra sin recargar la página pone el enlace al día con su dirección (el Catálogo, en `inventario-productos.js`, con `inventario:resultados`). Cada listado pasa la clase de su botón secundario. | canónico (2026-12-24) |
| `_FacturaCamposEmision` | Venta, Cotización | local compartido |
| `_VentaDevolucionModal` + `venta-devolucion-modal.js` + `devolucion-module.css` | Venta (listado y detalle). Panel lateral `<dialog>`: qué devuelve, cómo se resuelve, por qué. Lo abre `[data-open-devolucion-modal]` con `data-venta-id`; al registrar ofrece «Ver la devolución». Desde el 2026-12-21. | local compartido |
| `Devolucion/_CambioEntrega` + `devolucion-cambio.js` + `devolucion-module.css` | Diálogo de completar un cambio: qué se lleva el cliente, cuántos y qué unidad. Busca con el buscador de Nueva venta si hay `ventas.view`; sin él, el código se escribe. En el cambio por otro producto muestra la diferencia a precios de hoy que calcula el servidor (`[data-cambio-diferencia]`; resumen `[data-cambio-resumen]` con `TheBury.cuentaEnRenglones`; `[data-cambio-centavos]`, `[data-cambio-medio]`, `[data-cambio-saldo]`, `[data-cambio-reembolso]`, `[data-cambio-caja]`, `[data-cambio-fiscal]`) y pide cómo se cobra o se devuelve. El servidor valida todo. Desde el 2026-12-21; diferencia desde el 2026-12-23. | local |
| `DocumentoCliente/_DocumentoFila`, `_DocumentoPaginacion` | DocumentoCliente | local |
| `_ProveedorContexto` | Proveedor, OrdenCompra, CuentaPorPagar | local compartido |
| `_Seguridad*Tab`, `_SeguridadTabNav` | Seguridad | local |
| `Credito/_CreditoModuleStyles`, `Caja/_CajaModuleStyles`, `*_ModuleStyles` | por módulo | local (solo inclusión de CSS). El homónimo de `Views/Shared` se retiró el 2026-12-19 y `Venta/_VentaModuleStyles`, el 2026-12-21. |
| `CambiosPrecios/_LoteAvisos`, `ConfiguracionPago/_CreditosDolares`, `CuentaPorPagar/_AyudaCuentasPorPagar` | dentro de su módulo (`_CreditosDolares`: sección «Créditos en dólares» de Crédito personal) | local |
| `Ayuda/_DialogoGuias` (`AyudaDialogoViewModel`) | diálogo «¿Cómo funciona?» de una pantalla armado con guías del centro: una pestaña por guía que el usuario puede ver (`CatalogoAyuda.GuiasDelDialogo`); sin ninguna no se dibuja y el botón abre el panel general | canónico |
| `Venta/_AyudaVenta`, `ConfiguracionMoneda/_AyudaMoneda` | Venta Create y Edit; Moneda y cotizaciones: solo eligen las guías y el título de `_DialogoGuias`, sin texto propio (`AyudaCatalogoTests`) | local |
| `Views/Ayuda/Guias/<Modulo>/_<Guia>` | centro de ayuda y diálogo de la pantalla (una sola fuente del texto) | canónico |
| `Venta/_VentaWizardForm` | Venta Create y Edit | canónico (con tests de paridad) |
| `Caja/_ConteoDenominaciones` | Caja: pestaña Conciliación del detalle (apertura y cierre) y Cerrar caja | local compartido (2026-12-20) |

TagHelper propio: `CspNonceTagHelper` (`Security/Csp.cs`) agrega el nonce de la request a todo `<script>` y `<style>` en línea; los `<script src>` no lo llevan. Ninguna vista lo invoca a mano. Helpers de presentación de Razor (`Helpers/*Ui.cs`, `*UiHelper.cs`): las vistas los importan con `@using static` cuando varias comparten el mismo mapeo de estado a clase o texto (Mora, notas de crédito, estado de cotización, documentos generados).

## 6. Duplicaciones detectadas (candidatas a consolidar)

Ninguna se corrige en GLOB-00.

| Patrón | Hoy | Propuesta |
|---|---|---|
| Confirmación | `<dialog>` global (declarativo en GLOB-03A; imperativos y handlers propios en GLOB-03B; eliminar rol sigue en JS por su guarda previa), `InvUI.confirmar` | converger en `TheBury.confirmAction` o en `data-confirm` |
| Modales y drawers | `<dialog>` en 14 vistas, `role="dialog"` manual en 17; trampa de foco repetida en 8 scripts | base única sobre `<dialog>` |
| Pestañas en la página | lógica `tablist` propia en unos 17 scripts; el teclado ya tiene helper (`data-tabs-teclado`, GLOB-04A) | migrar el teclado propio al intervenir cada pantalla |
| Formato de moneda | `Intl.NumberFormat` y `formatMoney`/`formatCurrency` propios; cinco formateadores USD propios | `TheBury.formatCurrency` y `TheBury.formatUsd` (2026-12-19); desde esa fecha `formatCurrency` reutiliza un único formateador |
| Escape de HTML | `esc`, `escHtml`, `escapeHtml` propios en varios scripts (5 ya delegan, incluidos los dos de Mercado Libre) | delegar en `TheBury.escapeHtml` al intervenir cada pantalla, salvo los scripts que funcionan sin `shared-ui.js` (`venta-create.js`, `cotizacion-simulador.js`), que conservan el suyo |
| Toasts | `.toast-msg` + `toast()`/`showToast()` propios; el evento `catalogo:toast` ya tiene receptor compartido | emitir `catalogo:toast` en lugar de un toast propio |
| Campos y botones | variantes por módulo y `btn btn-*` | clases `*-erp` |
| Estilos en vistas | `<style>` en 18 vistas, `<script>` inline en 23 | mover a assets al intervenir cada pantalla |

## 7. Cómo mantener este archivo

- Componente compartido nuevo, promovido, retirado o con contrato cambiado: actualizar su fila en la misma PR.
- Registrar solo lo reutilizable; el detalle de una pantalla va en el historial de STATUS.
- Un `local` pasa a `canónico` cuando un segundo módulo lo necesita: se mueve, no se copia.
