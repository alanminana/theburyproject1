> Archivado el 2026-12-17. El índice vigente es [../UI-REFACTOR-STATUS.md](../UI-REFACTOR-STATUS.md). Las secciones nuevas se agregan al final.

# UI Refactor Status

Mapa rápido de qué pantallas ya siguen [ERP-UI-STANDARD.md](../ERP-UI-STANDARD.md) y cuáles
faltan. Actualizar esta tabla al cerrar cada pantalla.

| Área | Pantalla | Estado | Referencia |
|---|---|---|---|
| Global | `_Layout` / Foundation | ✅ Cerrado | `ERP-UI-STANDARD.md` |
| Venta | `Index` | ✅ Cerrado | `79b4c91`, `e1de859`, `3225b95` + ENVIO-ML + VENTA-INDEX-CLIENTE-PARIDAD-01 + VENTA-INDEX-SIN-HERO-01 (ver resumen abajo) |
| Venta | `Create` | ✅ Cerrado | `_VentaWizardForm.cshtml` + tests de paridad + ENVIO-ML (ver resumen abajo) |
| Venta | `Edit` | ✅ Cerrado | `_VentaWizardForm.cshtml` + tests de paridad + ENVIO-ML (ver resumen abajo) |
| Venta | `Details` | ✅ Cerrado | serie VENTA-DETAILS (ver resumen abajo) + ENVIO-ML (ver resumen abajo) |
| Cotización | `Simular` (`_CotizadorForm.cshtml`) | ✅ Cerrado | serie COTIZACION-SIMULAR-REDESIGN (ver resumen abajo) + ENVIO-ML (ver resumen abajo) |
| ConfiguracionPago | `MediosPago` + `CreditoPersonal` | ✅ Unificado en un solo módulo con pestañas (2026-09-25) | CONFIGPAGO-UNIFICACION-01 (ver resumen abajo) |
| Dashboard | `Index` | ✅ Cerrado (2026-11-24) | estado del día en lugar de hero, tabs con contador, permisos en accesos/acciones, paneles planos, composición por ancho de columna; filas reales de cuotas verificadas en el saneamiento pre-PR; validado con roles restringidos (2026-09-24, cierre de módulo); datos financieros gateados por permiso de módulo ; **cierre 2026-11-24**: roles restringidos y filas con datos validados sobre Docker+Caddy (7 roles × 5 viewports × 3 navegadores: 0 axe, 0 desbordes; todo acceso visible abre para su rol; corregido «Ver alertas»). Ver `docs/qa-ronda-interfaz-20261124.md` |
| Configuración | `ConfiguracionMoneda` (Moneda y cotizaciones) + tarjeta de cotizaciones en `Dashboard/Index` | ✅ Cerrado técnico (2026-11-28) | dolarización fase 1: 5 viewports (1440/1280/1024/768/390) sin desborde, axe 0 en 1440 y 390, CSP Enforce sin violaciones. Dashboard reabierto solo para agregar la tarjeta |
| Configuración | `ConversionMoneda/VistaPrevia` y `Detalle`, `PreciosDolares/Index` y `Producto`, sección de dolarización en `ConfiguracionMoneda` | ✅ Cerrado técnico (2026-11-28) | dolarización fase 2 (solo laboratorio): 5 viewports sin desborde, axe 0 en 1440 y 390, CSP Enforce, Firefox y WebKit en 390. Pendiente aceptación visual del propietario |
| Venta | `Create` y `Edit`: diálogo de confirmación de importes | ✅ Cerrado técnico (2026-11-28) | dolarización fase 3 (D-06), solo se agrega el diálogo: 5 viewports (1440/1280/1024/768/390) sin desborde, axe 0 en 1440 y 390, foco inicial en la opción segura, Esc. Observado sin modificar: al rechazar un guardado en `Edit`, el cartel de error queda muy alto en escritorio y las migas pierden el número. Pendiente aceptación visual del propietario |
| Reportes / Inventario | Nota de cotización aplicada en `AlertaStock/Criticos`, `AlertaStock/Estadisticas` y `ValoracionStock`; ventas sin costo registrado en `Reporte/Ventas` | ✅ Cerrado técnico (2026-11-28) | dolarización fase 3: nota solo en modo dolarizado, 5 viewports sin desborde, axe 0 en la nota; `Reporte/Ventas` con una venta sin costo: 5 viewports sin desborde y axe 0 en 1440 y 390. Pendiente aceptación visual del propietario |
| Cliente | `Index` | ✅ Cerrado | CLIENTE-INDEX-SIN-HERO-01 (ver resumen abajo) |
| Cliente | `Nuevo cliente` (drawer Create) | ✅ Cerrado | serie wizard Cliente (ver resumen abajo) |
| Cliente | `Details` | ✅ Cerrado | serie CLIENTE-DETAILS-TABS (ver resumen abajo) |
| Catálogo | `Inventario` (tab Productos) | ✅ Cerrado | ver resumen abajo |
| Catálogo | `Inventario` (tab Categorías + modales Nueva/Editar + eliminar) | ✅ Cerrado (2026-09-25) | CATEGORIA-CIERRE-01 (ver resumen abajo) |
| Proveedor | `Index`, `Details`, drawers Nuevo/Editar, eliminar | ✅ Cerrado (2026-09-25) | cierre de módulo `/ui-module proveedores` (ver resumen abajo) |
| Seguridad | `Index` (Usuarios, Roles, Permisos de Rol, Auditoría), `RolDetails`, `EditUsuario`, modales de usuarios/roles/permisos | ✅ Cerrado (2026-11-24) | `/ui-module seguridad` (ver resumen abajo) ; **cierre 2026-11-24**: pestañas, RolDetails, EditUsuario, errores (fechas invertidas, id inexistente) y acceso denegado por rol validados en 3 navegadores con axe 0; modales sin violaciones. Ver `docs/qa-ronda-interfaz-20261124.md` |
| Caja | `Index`, `Create`/`Edit` (página + panel lateral), `Abrir`, `RegistrarMovimiento`, `Cerrar`, `DetallesApertura`, `DetallesCierre`, `Historial` | ✅ Cerrado (2026-09-25) | cierre de módulo `/ui-module caja` (ver resumen abajo) |
| Tesorería | `Index` (orígenes de fondos, egresos) | ✅ Cerrado técnico (2026-11-24) | PR #322 (D-03) + ronda de interfaz: 5 viewports, axe 0, 3 navegadores (`docs/qa-ronda-interfaz-20261124.md`) |
| Mora | `Index`, `Alertas` | ✅ Cerrado técnico (2026-11-24) | mora lotes 1-2 + ronda de interfaz (idem) |
| Reportes | `Index` | ✅ Cerrado técnico (2026-11-24) | ronda de interfaz (idem) |
| Devolución | `Index` (Devoluciones y garantías) | ✅ Cerrado técnico (2026-11-24) | D-02/#320 (modal, axe móvil) + ronda de interfaz (idem) |
| Cuentas por pagar | `Index` | ✅ Cerrado técnico (2026-11-24) | ronda de interfaz (idem) |
| Listas de precio | `Index` | ✅ Cerrado técnico (2026-11-24) | ronda de interfaz (idem)  ; **2026-11-27**: ayuda «¿Cómo funciona?» en Index, Create, Edit, Precios y Fijar precio (modal con pestañas, iconos de información y simulador que calcula en el servidor sin guardar). Textos de campos en `Helpers/ListaPrecioAyudaCampos.cs`: actualizarlos si cambia una regla de precios. Validado en 1366/1024/390, axe 0 en el modal, e2e `listas-precios-flujo` 9/9 con CSP Enforce |
| Crédito | `Index` (Cartera / Moras) | ✅ Cerrado técnico (2026-11-24) | serie CREDITO-VISUAL + ronda de interfaz (idem); deuda conocida: título centrado en `Credito/Index` |

Reorganización de navegación (2026-11-27, aprobada por el propietario): se reabrieron solo para la navegación,
los encabezados duplicados y la ayuda: `_Layout`, Inventario, Listas de precios, Cambios por lotes, Alertas y Movimientos
de stock, Cliente/Index, Crédito/Index, Mora, Proveedor (Index y Details), Órdenes de compra/Index, Cuentas por pagar,
Tesorería, Reportes, Valoración de stock y Configuración. Reglas en `ERP-UI-STANDARD.md` §15 bis. No cambia el estado de
cierre de las demás pantallas.

Leyenda:

- ✅ Cerrado — auditado y validado contra el estándar completo.
- ◐ Foundation aplicada / refactor pendiente — solo recibió fixes estructurales globales
  (ej. scoping de `.hidden`, `main` único), sin auditoría ni refactor completo de la pantalla.
- ⏳ Pendiente — sin trabajo de este estándar todavía.

## GLOB-01A — compilación reproducible de Tailwind (2026-12-09)

`tailwind.css` vuelve a ser exactamente la compilación de `tailwind-input.css` (Tailwind 4.2.2 fijado;
`npm run css:check`; mismo resultado en Windows y Linux). Sin cambios en vistas ni en JavaScript.

- Comparación de estilos calculados, CSS anterior contra nuevo sobre el mismo DOM, con base clonada:
  170 rutas (168 comparadas, 2 sin `tailwind.css`) a 1440, 1024, 768 y 390 px; sin clases retiradas
  presentes en el DOM. Únicas diferencias: el aviso autodescartable (`.toast-msg`, `shared-ui.js`)
  capturado antes y después de ocultarse; depende del momento y no del CSS.
- Alcance de la evidencia: primer estado de cada ruta alcanzada por enlaces con un usuario administrador;
  modales, drawers y estados que requieren interacción NO VALIDADA. No es una auditoría visual de pantallas.
- Pendiente (fuera de GLOB-01A): 73 utilidades escritas en el código que nunca se compilaron siguen
  excluidas en `tailwind-input.css`; se habilitan al revisar la pantalla que las usa.

## GLOB-02A — confirmador global sobre `<dialog>` nativo (2026-12-09)

`_ConfirmModal.cshtml` + `shared-ui.js`: mismas API, IDs y atributos. Cubierto por
`e2e-js/confirm-modal-dialog.spec.js` (Chromium, Firefox, WebKit; página sintética con el JS y CSS reales).
`proveedor-modal-base.js` dejó de detectar el confirmador por la clase `hidden`.
Fuera de alcance: `InvUI.confirmar`, `data-confirm` de `csp-actions.js` y el resto de los modales.

## GLOB-02B — consolidación del CSS compartido (2026-12-09)

Sin cambios de vistas ni de JavaScript. Una sola definición para tokens `--erp-*` (`theme-ml.css`),
componentes (`shared-components.css`) e íconos; retirado el CSS sin consumidores (clases comerciales y
de página nunca aplicadas, y `site.css`, `dark-theme.css`, `mercadolibre-dashboard.css`,
`mercadolibre-module.css`, que ninguna vista enlazaba). Sin cambio visual buscado.

- Pendiente: breakpoints dispares en hojas de módulo (639 / 639.98 / 640), `@layer` para el CSS propio,
  `.material-symbols-outlined` definido además en `tailwind-input.css`, `local-fonts.css` y
  `standalone-tokens.css`, y el literal `#f5c51880` de `section-header-erp`.

## Integración de la tanda GLOB-01B + 02A + 02B (2026-12-10)

Laboratorio con base nueva y datos sintéticos, CSP en `Enforce`, 1440×900 y 390×844:

- VALIDADA: confirmador desde un formulario (Esc, Cancelar, fondo, foco devuelto, doble confirmación = un solo
  envío), confirmador sobre el drawer de Proveedor, drawer de Proveedor, "Nueva categoría", "Nuevo producto",
  Notas rápidas, enlace "Ir al contenido principal", menú móvil, fuentes locales sin pedidos externos.
- VALIDADA (solo 1440; el botón se oculta hasta 1400 px, como antes): modal de reporte de incidencia.
- NO VALIDADA: Mercado Libre con cuenta conectada (publicaciones y borradores).
- Preexistente, fuera de la tanda: `/Identity/Account/Manage` responde 500 (sección `Scripts` sin renderizar en
  el layout del paquete Identity); ninguna vista enlaza esa ruta.
- Procedencia y licencias de fuentes: `wwwroot/fonts/LICENCIAS.txt`.

## GLOB-03A — confirmaciones declarativas sobre el confirmador global (2026-12-10)

`data-confirm` y `data-confirm-message` tienen un único interceptor (`csp-actions.js`); se retiraron los
handlers duplicados de `shared-ui.js`, Caja, Órdenes de compra y Medios de pago. Sin cambios de reglas,
permisos ni backend. Cubierto por `e2e-js/confirmaciones-declarativas.spec.js` (harness: 82 pruebas; el
control de `playwright.yml` espera 64 y se actualiza al integrar la tanda).

Laboratorio con base nueva y datos sintéticos, CSP en `Enforce`:

- VALIDADA (Chromium y Firefox 1440, WebKit 390): Scoring global, activar/desactivar plantilla de contrato,
  eliminar medio de pago, avanzar envío de orden de compra y eliminar caja.
- NO VALIDADA en la app real (mismo interceptor, sin datos): Mercado Libre, cotización de moneda,
  documentos (reglas, plantillas, regenerar y cancelar) y Mora. `scripts/qa/csp-roles` y
  `csp-sintetico/ml.js` quedaron adaptados al diálogo, sin ejecutar.
- Pendiente (GLOB-03B): `confirm()` imperativos, handlers propios con `form.submit()` e `InvUI.confirmar`.

## Inventario técnico de vistas (GLOB-00, 2026-12-09, `fdd7cdd7`)

297 archivos `.cshtml` versionados (incluye parciales), obtenidos con `git ls-files '*.cshtml'`. Fuera de `Views/`
solo está `Areas/Identity`; no hay `.razor`. Los HTML de `docs/ui-reference/`, `pagina/` y `templates/` son
referencias de diseño, no vistas de la aplicación. El estado resume esta página; "sin cierre registrado" no implica
que la pantalla tenga defectos.

| Módulo | Carpetas (`Views/`) | Archivos | Estado registrado |
|---|---|---|---|
| Global / Shared | `Shared` | 35 | Foundation cerrada |
| Venta | `Venta` | 20 | Index, Create, Edit, Details cerradas. Autorizar, Cancelar, ComprobanteFactura, Confirmacion, Delete, Facturar y Rechazar intervenidas (tanda modular 3), requiere ajuste |
| Cotización | `Cotizacion` | 6 | Simular (`_CotizadorForm`) cerrada. Detalles, Listado e Imprimir intervenidas (tanda modular 3), requiere ajuste |
| Cliente | `Cliente` | 10 | Index, Details, drawer de alta cerradas; Create, Edit, Delete auditadas |
| Catálogo e Inventario | `Catalogo`, `AlertaStock`, `MovimientoStock`, `Producto`, `CambiosPrecios` | 34 | Cerrado (modernización 2026-11-27/28) |
| Listas de precio | `ListaPrecio` | 7 | Cerrado |
| Proveedor | `Proveedor` | 5 | Cerrado; quedan estados NO VALIDADA |
| Órdenes de compra | `OrdenCompra` | 5 | Details revisada (2026-09-25); Index, Create/Edit y Delete intervenidas y cerradas con validación real (UI 2), requiere ajuste: Details 390/1024 |
| Cuentas por pagar | `CuentaPorPagar` | 14 | Index cerrada; secundarias intervenidas (tanda modular 1), requiere ajuste |
| Caja | `Caja` | 20 | Cerrado; Cheques intervenida (UI 2) |
| Tesorería | `Tesoreria` | 3 | Index cerrada; Form sin cierre propio |
| Crédito | `Credito` | 20 | Index cerrada; ConfigurarVenta con serie propia; Details, CuotasVencidas, Delete y pagos intervenidas (tanda modular 3), requiere ajuste; vistas USD sin cierre |
| Mora | `Mora` | 6 | Index y Alertas cerradas; ClientesMora, ConfiguracionExpandida, FichaCliente, Logs sin cierre |
| Devoluciones | `Devolucion` | 3 | Index cerrada; Detalles y NotasCredito listas (tanda modular 1), sin integrar |
| Seguridad y Usuarios | `Seguridad`, `Usuarios` | 13 | Seguridad cerrada (2026-11-24); Detalle, baja y modales de Usuarios intervenidos (tanda modular 4), requiere ajuste |
| Tickets | `Ticket` | 4 | Cerrado en módulo; queda táctil real NO VALIDADA |
| Reportes y valoración | `Reporte`, `ValoracionStock` | 10 | Intervenidos (tanda modular 4), requiere ajuste; Reporte/Index mantiene una variante de permiso sin validar; `landmark-unique` corregido (2026-12-17) |
| Documentos | `Documento`, `DocumentosConfig`, `DocumentoCliente`, `ContratoVentaCredito`, `PlantillaContratoCredito` | 21 | Documento y DocumentosConfig sin pendientes propios; DocumentoCliente intervenida (tanda modular 1), requiere ajuste; Contrato y Plantillas sin cierre registrado |
| Dashboard y Home | `Dashboard`, `Home` | 3 | Dashboard cerrado; Home sin cierre |
| Configuración monetaria | `ConfiguracionMoneda`, `ConversionMoneda`, `PreciosDolares` | 6 | Cerrado técnico; pendiente aceptación visual del propietario |
| Dólares (caja, créditos, diferencias) | `CajaDolares`, `CreditosDolares`, `DiferenciasCambio` | 5 | Intervenidas (UI 2); `DiferenciasCambio` sin validar en la instancia real (compuerta de laboratorio), requiere ajuste; `landmark-unique` corregido (2026-12-17) |
| Configuración general | `ConfiguracionPago`, `ConfiguracionCliente`, `ConfiguracionContratoCredito`, `ConfiguracionRentabilidad`, `PrefijosNumeracion`, `ServiciosVenta`, `Mantenimiento`, `ClienteReferencia` | 10 | ConfiguracionPago unificada; Cliente, Rentabilidad, Prefijos, Envíos y armados y Recálculo intervenidos (tanda modular 4), requiere ajuste; Contrato de crédito diferido |
| Mercado Libre | `MercadoLibre1` | 19 | Intervenido (UI 2); validado contra simulador local, requiere ajuste: sin cuenta real |
| Identity | `Areas/Identity` | 16 | Login, Lockout, Acceso denegado y Mi perfil (REQUIERE AJUSTE); el resto responde 404 por lista blanca |
| Imports raíz | `Views/_ViewImports`, `_ViewStart` | 2 | NO APLICA |

## Venta / Index — cerrado

Resumen no cronológico de lo que quedó implementado:

- responsive desktop/mobile con lógica funcional paritaria (tabla + cards);
- tabs accesibles con teclado (roving tabindex, Arrow/Home/End) y scroll affordance;
- paginación server-rendered, filtros preservados en la URL;
- acciones normalizadas y compartidas entre tabla y cards vía helper único;
- barra sticky mobile sin CTAs duplicados;
- cleanup de CSS/JS muerto;
- toast con una sola autoridad de inicialización;
- validación integrada de responsive y accesibilidad;
- cierre reproducible desde Git (ver commits en la tabla arriba).

- reapertura VENTA-INDEX-CLIENTE-PARIDAD-01, a pedido explícito del usuario de
  converger la composición visual con `Cliente/Index` (referencia interna, no
  rediseño inventado). Causa raíz confirmada en código antes de tocar nada:
  `#venta-index-rework.venta-index-shell` tenía `max-width:1440px; margin-inline:auto`
  propio — `.shell.cliente-index` (`cliente-module.css`) ya había convergido a ancho
  fluido sin cap (el gutter real lo aporta `_Layout.cshtml`) en la serie
  CLIENTE-INDEX-REDESIGN, dejando ~130px de margen muerto por lado en Venta/Index a
  1920px que Cliente/Index no tiene. Fix: `.venta-index-shell` pasa a fluido con el
  mismo criterio (`max-width:none`); el id `#venta-index-rework` es exclusivo de esta
  vista (no lo comparten Create/Edit/Details de Venta), así que no requirió scope
  adicional. Efecto colateral corregido en el mismo lote: al liberar el shell, el
  campo único de la fila base de filtros ("Buscar venta") se estiraba a >1400px de
  ancho — se acota su pista de grid a un máximo útil (28rem), mismo criterio de "no
  convertir el filtro en una card gigante" que ya sigue Cliente/Index. Acciones por
  fila de la tabla desktop (Ver/Devolver/Anular) convergen de botones llenos
  (`btn btn-xs btn-soft/btn-amber/btn-danger`) al componente compartido `.row-action`
  (`shared-components.css`, mismo patrón ya usado por `Cliente/Index`) — ícono-only
  (la tabla desktop de Venta sólo se muestra ≥768px, igual que la de Cliente ≥900px),
  bajando el peso visual de 3 controles y sumando `aria-label`/`title` reales que
  antes no tenían (dependían del texto visible). Tabs, hero, filtros avanzados,
  paginación y las cards mobile no se tocaron — ya usan un patrón de tabs con ARIA
  completo equivalente al resto del ERP y Cliente/Index no tiene tabs con qué
  compararlos; las cards mobile mantienen sus botones locales, mismo criterio ya
  documentado en Cliente/Index (`.row-action` pasa a ícono-only desde 640px, antes
  del breakpoint donde se muestran las cards). Sin cambios de reglas de negocio,
  permisos, contratos backend, paginación funcional, ids ni `data-*` (`data-open-devolucion-modal`/
  `data-venta-id` intactos). Validado en vivo con Playwright (instancia propia en
  :5199, sin tocar la instancia :18787 del usuario) comparando contra `Cliente/Index`
  en 1920×1080, 1440×900, 1280×720, 1024×720, 768×1024, 390×844 y 360×800: mismo
  ancho útil y mismo borde derecho de contenido que Cliente/Index a ≥1440px, sin
  overflow horizontal en ningún viewport, 0 errores de consola; modal de devolución
  verificado end-to-end contra una venta real desde el nuevo botón ícono; build 0/0;
  105/105 tests focalizados de Venta (`VentaController*`, `VentaApiController*`,
  `VentaDetailsUiContractTests`, `VentaEnvio*`) verdes.

- reapertura VENTA-INDEX-SIN-HERO-01, a pedido explícito del usuario tras comparar
  capturas reales de Inventario/Cliente/Ventas y preferir la composición de Catálogo
  (sin card de hero propio, acciones integradas a la barra de tabs). Convergencia
  literal con `Catálogo/Index_tw.cshtml` (ver también CLIENTE-INDEX-SIN-HERO-01, misma
  sesión): se retira la `<section class="venta-hero card">` (eyebrow "Centro operativo",
  breadcrumb "Ventas › Centro de ventas", `<h1>Centro de Ventas</h1>`) — el título ya lo
  muestra la barra superior global, y el breadcrumb no aportaba navegación real (un solo
  nivel, sin jerarquía). El único botón que vivía en el hero ("Medios de pago") se mueve
  a la barra de tabs, junto a "Ver cotizaciones"/"Nueva Venta", pero **fuera** del `<div
  class="venta-tabs__actions">` que ya se ocultaba a <768px por duplicar la sticky mobile
  bar — "Medios de pago" no tiene equivalente en esa barra (único punto de entrada real a
  `ConfiguracionPago/MediosPago` desde Ventas, verificado por grep) y hubiera quedado sin
  acceso en mobile si se agrupaba con esos dos. CSS muerto retirado de
  `ventas-index.css` (`.venta-hero`, `::before`, `__content`, `__eyebrow`, `.dot`/
  `.dot-green`, `.venta-breadcrumb*` y sus 2 variantes en media queries) — `id="venta-
  index-rework"` es exclusivo de esta vista, confirmado sin otros consumidores. Sin
  cambios de cálculo, reglas de negocio, ids, `data-*` ni contratos backend; ERP-UI-
  STANDARD.md §4 actualizado para documentar este patrón (sin hero, acciones integradas
  al card de contenido) como canónico, con `Catálogo/Index_tw.cshtml` como referencia.
  Validado en vivo con Playwright (instancia del usuario en :18787, solo lectura, sin
  tocarla) en 1920×1080, 1440×900, 1280×720, 1024×720, 768×1024, 390×844 y 360×800: sin
  overflow horizontal en ningún viewport, 0 errores de consola; tab switching y "Medios de
  pago" (visible y navegable en los 7 viewports, incluido mobile real) verificados
  funcionalmente; build 0/0; 501/501 tests focalizados (`Cliente*` + `VentaEnvioUiContractTests`)
  verdes.
- reapertura VENTA-INDEX-MOBILE-P0 (<1024px, hallazgo de la auditoría mobile): con la
  barra de tabs en `flex-direction: column` (≤1023px), el `flex: 1 1 44rem` de
  `.tabs-scroll-shell` — un ancho base pensado para la fila — pasaba a ser la **altura**:
  ~700px de bloque vacío entre las tabs y las acciones a 390 y 768, empujando filtros y
  listado una pantalla hacia abajo. Además `flex-wrap: wrap` volvía la columna multi-línea
  y el shell medía 613px dentro de una tarjeta de 358, así que "Cotizaciones/Devoluciones/
  Envíos" quedaban recortadas por `.tabs-card{overflow:hidden}` sin poder deslizarse. Fix
  aditivo dentro del `@media (max-width: 1023px)` existente (`flex: 0 0 auto` +
  `flex-wrap: nowrap`), sin tocar las reglas base. Scroll total 1790→1122px (390) y
  1407→960px (768); el shell pasa a 329px y las tabs se deslizan; ≥1024px idéntico (capturas
  1440/1280/1024 iguales byte a byte); 70/70 tests focalizados verdes.
- reapertura `/ui-module ventas` (2026-09-24): la tabla desktop de Venta/Index cortaba la
  columna "Acciones" a 1440px y 1280px (con el aviso "Deslizá la tabla" visible en desktop).
  Causa raíz: `--oc-scroll-min-width: 72rem` (1152px) superaba el ancho útil (1077px a
  1440) y, a 1280, el contenido (961px) el de 909px. Fix sólo CSS en `ventas-index.css`:
  min-width 72→52rem, padding lateral/letter-spacing/gap de acciones reducidos <1440px y
  número de venta en una sola línea. Medido en vivo: 1440 y 1280 sin scroll ni aviso;
  768/1024 conservan el scroll con aviso (comportamiento previsto). Details
  (VENTA-DETAILS-DUPLICACION-04, a pedido explícito): se retiran los chips de forma de
  pago/fecha del hero y el campo "Cliente" de Resumen (ambos ya visibles en la misma
  pantalla); Resumen pasa a 3 columnas y Acciones/Total suben ~60px. 74/74 tests
  focalizados (VentaDetails*, VentaEnvioUi*) verdes; 1440/390 sin overflow. Fuera de
  alcance: título duplicado topbar+h1 (patrón global); `.venta-info-pill` en
  `venta-module.css` quedó sin uso.
- Cotizador · Crédito personal desde "Mi Venta" (2026-09-26): la excepción documental ahora deja
  el crédito como alternativa elegida (antes una selección previa la pisaba) y "Continuar con
  excepción"/crédito elegido abre el modal `#modal-confirmar-credito` (fecha de 1ª cuota →
  generar contrato → confirmar) sobre `Credito/ConfigurarVenta`, `ContratoVentaCredito/Generar` y
  `Venta/Confirmar`, sin pasar por el wizard. La conversión devuelve `creditoId` y crea el crédito
  pendiente con excepción autorizada. Verificado en vivo 1440 (flujo completo hasta venta
  confirmada) y 390 (sin overflow); 70/70 `CotizacionConversionServiceTests`. Autorización
  pendiente sin excepción validada en vivo 1440/390 (2026-12-15, cierre residual): mensaje +
  link «Abrir en el wizard» a esa venta; «Generar» otra vez ya no crea otra venta. Cierre
  residual 2026-12-15: Crédito personal «No apto» con el motivo de la validación de venta (dato
  `venta` de `/api/cotizacion/aptitud-credito`); los reintentos de pasar a venta reutilizan la
  cotización o cancelan la reemplazada con motivo. No validado: Venta/Confirmar con caja cerrada
  desde el modal, 768/1024.
- `/ui-module ventas`, recorrido completo del módulo (2026-09-24; 360 cargas = 12 pantallas
  × 10 ventas × 5 viewports, 0 errores HTTP/consola/overflow; gates de estado por
  redirección verificados). Correcciones: (1) Facturar: `z-80` no existe en el Tailwind
  precompilado, el botón flotante de tickets tapaba el extremo de "Emitir factura" →
  `.venta-aux-page[data-facturar-panel]{z-index:80}`; (2) `border-sky-500/25` tampoco
  existe (borde blanco en "Resumen comercial") → `/20` en Facturar_tw y
  `_FacturaCamposEmision`; (3) cotizador: el acento pasó a menta con texto blanco
  (~1.5:1) y el hover del acento a violeta por la migración de paleta → texto
  `--pal-neutral-950` y hover `--pal-info-500`; (4) terminología: "Anular venta" (Index)
  → "Cancelar venta", como su pantalla destino; (5) fecha "00:00" ya no se muestra
  cuando la venta no tiene hora (Details/Cancelar/Delete/Autorizar/Rechazar);
  (6) pestañas secundarias de Index avisan "Hay filtros activos…" + Limpiar cuando el
  filtro deja vacía la lista; (7) CTA del sidebar del wizard usa flecha salvo en el paso
  que confirma; (8) tilde en "Configuración global activa cargada". 1494/1494 tests de
  `Venta*`/`Cotizacion*` verdes. Sin cubrir: Autorizar/Rechazar renderizados (no hay ventas
  pendientes de autorización en la base), Edit de ventas con crédito.
- `/ui-module ventas`, ronda con QA sobre copia de la base (backup/restore a `_qa`, instancia :5199,
  ya eliminadas; la base real no se tocó): ventas reales creadas, confirmadas, facturadas, con
  devolución, canceladas y a crédito personal con excepción documental. Correcciones: (1) el botón
  de Create decía "Confirmar Transacción" y "se generará la factura" pero sólo crea la venta
  (queda en Presupuesto) → "Crear venta" + nota real (contrato de paridad actualizado); (2) tras
  aplicar la excepción documental el badge seguía "NO VIABLE" → "VIABLE CON EXCEPCIÓN" (se
  restaura al retirarla); (3) "ReciboSueldo" crudo → "Recibo de sueldo" (sólo presentación);
  (4) modal de Devolución: Motivo truncado y "Reflejar en caja" comprimido a ≥1280px, y la
  selección de producto quedaba bajo el pliegue sin indicar (ahora scroll + marca al fallar);
  (5) CTA duplicado del header vs sidebar a ≥1280px → sólo el del sidebar (Crédito conserva el
  del header); (6) "Ver cotizaciones" → "Cotizaciones guardadas", "Añadir" → "Agregar",
  "Elegibilidad" → "Viabilidad del crédito"; (7) Details: badge "Autorización: …", copy de
  Facturación para canceladas/ya facturadas, Autorizar/Rechazar apilados; (8) texto <12px de las
  vistas de Venta llevado a `--erp-fs-min` con una regla; (9) z-index global `.z-80`. Crítica
  Impeccable (dual-agent, snapshot en `.impeccable/critique/`): 25/40, detector 0 hallazgos.
  Suite completa 4996/4996 (4 omitidos: seeders E2E). Sin resolver: cotizador con textos de
  10–11.5px propios; Details de Cotización sin "Confirmar" es decisión previa del usuario;
  aplicar la excepción crea un borrador de venta (CreateAjax) que queda huérfano si se abandona.
- `/ui-module ventas`, cierre del módulo (2026-09-25; instancias propias :5290 sobre la base real y :5199 sobre
  una copia `_qa`, ya eliminadas). Recorrido: Index, Create (Cotizar → "Continuar con wizard"), Edit (5 pasos y
  paso Crédito con excepción documental), Details, Facturar (emisión real), Devolución (creada), Cancelar
  (ejecutada), Autorizar, Rechazar, Cotización y Listado; 5 viewports, sin overflow ni errores HTTP/consola.
  Fases formales ejecutadas: `ux-heuristics`, Impeccable critique dual-agent (26/40, detector 0 hallazgos),
  polish y QA final. Correcciones: (1) P1 flujo: con un turno de caja abierto de un día anterior el aviso
  decía "Sin caja abierta" y "Abrir caja" llevaba a un formulario sin cajas (callejón sin salida) — Index y
  Details distinguen "Turno de caja vencido" (caja y fecha) y su CTA lleva a Cajas; Details ya no dice "Sin
  acciones disponibles" cuando el bloqueo es la caja; (2) el texto de ayuda bajo el CTA del wizard sólo se
  muestra en el paso que confirma; (3) "Continuar con wizard" sin cliente avisa antes de guardar (ya no deja
  una cotización escrita); (4) cotizador: textos de 10–11.5px llevados a 12px, con cabeceras/etiquetas acortadas
  ("Subtotal", "Cuotas", "Cuota") donde el tamaño nuevo las truncaba; (5) Listado de Cotización: labels
  asociados a sus campos (a11y), tildes en título/cabeceras; (6) tabs de Index en <1024px con degradé que indica
  que se deslizan; (7) "1 días" → "1 día" (modal de devolución y mora del cotizador); (8) "Próximo paso…" en
  Details de una Cotización → "Esperando confirmación". 2034/2034 tests `Venta*`/`Cotizacion*`/`Devolucion*`/`Ui*`
  (2 nuevos). Cabeceras alineadas a ERP-UI-STANDARD §4 (sin hero, título en la barra global): Details
  pasa a "Detalle de venta" en la barra y la miga ("Ventas / Detalle"), así el número de venta aparece una
  sola vez (H1 con su estado); el Listado de Cotización pierde su hero (la descripción y "Nueva cotización"
  pasan a la cabecera del card de filtros, H1 sólo para lectores de pantalla); el cotizador standalone deja
  de repetir "Cotización" bajo la barra global (embebido en Venta/Create sigue como título del paso).
  En la copia de la base también se ejecutaron anulación de factura y Delete de venta (desktop y mobile).
  Segunda crítica Impeccable dual-agent sobre las cabeceras (26/40, detector 0 hallazgos; QA en 1440/1280/768/390
  sin overflow ni errores). Corregido: "Ventas" queda activo en el sidebar en Cotización y su Listado; h1 sólo
  para lectores de pantalla en Venta/Index y Cotización; selects/buscador del panel de tickets con aria-label;
  copy del Listado. Decisiones/deuda: el acento menta del cotizador es la decisión de COTIZACION-MOCKUP (no se
  unifica con el lima de Ventas); filtros del Listado apilados en mobile y "Cotizaciones" con tres accesos/nombres
  quedan como deuda de diseño.

## Venta / Create + Edit — cerrados conjuntamente

Resumen no cronológico de lo que quedó implementado:

- vistas finas (`Create_tw.cshtml`, `Edit_tw.cshtml`) sin lógica propia relevante;
- `_VentaWizardForm.cshtml` como núcleo único compartido entre ambos modos;
- misma estructura visual entre Crear y Editar;
- mismo JS y CSS funcional entre ambos modos;
- diferencias visuales existentes justificadas por diferencias funcionales reales por modo;
- paridad Crear/Editar protegida por tests;
- responsive validado;
- accesibilidad compartida vía el mismo parcial;
- configurador de crédito embebido (`_ConfigurarVentaEmbebida.cshtml`) usa container
  queries propias (`credito-module.css`, scopeadas a `[data-credito-config-embedded]`)
  en vez de breakpoints de Tailwind atados al viewport, porque el ancho real del
  contenedor no es monótono con el ancho de pantalla dentro del wizard; validación
  integral final sin regresiones en el rango completo de viewports soportados;
- reapertura CREDITO-VISUAL del paso Crédito cerrada (padding monetario, señales/motivos
  no duplicados, densidad/detalle por cuota colapsable, excepción documental contextual
  junto al bloqueante, labels asociados a su input real) sin cambios de cálculo ni de
  reglas de negocio;
- reapertura VENTA-CREDITO-ARQUITECTURA-VISUAL-01 del paso Crédito — micro-lote 1 de 2:
  banner de verificación automática se oculta una vez hay resultado; Resultado SCORE
  compactado (Cupo Disponible + barra siempre visibles, Límite/Utilizado a detalle
  expandible); excepción documental aplicada colapsa a un teaser de una línea ("Ver
  motivo ▸") en vez del formulario completo con textarea permanente; "Cantidad de
  cuotas" y "Valores del crédito" unificados en una única sección "Configurar plan";
  mini-resumen vivo reducido a cuota/total financiado/cantidad/primer vencimiento, con
  el resto del detalle financiero colapsado; evaluación preliminar (semáforo) compacta
  a badge siempre visible + detalle expandible; CTA "Confirmar crédito" renombrado a
  "Guardar configuración" (no aprobaba elegibilidad, persistía la configuración del
  plan). Sin cambios de cálculo, reglas de negocio, ids ni contratos backend. Paso
  Revisión sin cambios en este lote — la transferencia del resumen financiero completo,
  evaluación y contrato a Revisión queda para VENTA-CREDITO-ARQUITECTURA-VISUAL-02.
  Hallazgo conocido no corregido en este lote: Enter no alterna los `<details>` del
  paso Crédito (interceptado por el handler global de avance del wizard en
  `venta-page-wizard.js`, preexistente — Espacio sí funciona correctamente).
- reapertura VENTA-CREDITO-ARQUITECTURA-VISUAL-02 del paso Crédito — micro-lote 2 de 2,
  completa la arquitectura: Revisión pasa a ser la fase real de revisión financiera/
  asesoria/contractual, Crédito queda enfocado en configurar. Resumen financiero completo,
  evaluación preliminar completa y estado final (elegibilidad/pendientes/excepción
  documental) se muestran en Revisión como un espejo de la misma autoridad que ya los
  calcula/pinta en Crédito (`actualizarPlanResumen`/`actualizarSemaforo` en
  `configurar-venta-credito.js`) — mismo `data` de `/Credito/SimularPlanVenta`, sin
  segundo cálculo ni segundo fetch; la documentación contractual se reubica en Revisión
  moviendo el nodo real del DOM (mismos ids/listeners) en vez de duplicarlo. "Documentación
  — exceptuada" reemplaza el rojo de bloqueante real en "Otros motivos" una vez aplicada la
  excepción documental (antes volvía a aparecer como pendiente sin resolver, contradiciendo
  la excepción ya aplicada). Sidebar compactada (Vendedor a meta-línea, Observaciones a
  `<details>` colapsado por defecto). Breakpoint del split sidebar/contenido del wizard
  pasa de 1024 a 1280 (antes `lg:` de Tailwind): a 1024px la sidebar se apila y el
  contenido recupera el ancho completo — altura de Step 4 medida con Playwright bajó de
  ~2924px a ~1777px en 1024×720 (y mejoras equivalentes en el resto de los viewports
  obligatorios), sin overflow horizontal en ningún caso. Enter ahora sí alterna los
  `<details>` (excluido del handler global de avance sólo cuando el foco está en un
  `<summary>`; Espacio seguía funcionando). "Continuar a revisión" aparece tras guardar la
  configuración del crédito. Sin cambios de cálculo, reglas de negocio, ids ni contratos
  backend. Validado en vivo con Playwright (Create y Edit, cliente con documentación+cupo+
  mora bloqueantes, excepción aplicada, plan configurado, "no viable" con plan guardado)
  y 4706/4706 tests (2 skipped ajenos), 0 rojos propios.
  Deuda conocida no bloqueante: no se agregó spec E2E versionado nuevo (la validación fue
  interactiva vía Playwright MCP); estados "viable sin bloqueantes" y "contrato ya
  generado" no se ejercitaron en esta corrida; colisión preexistente de `id="plan-total"`
  entre `_ConfigurarVentaEmbebida.cshtml` y `_CotizadorForm.cshtml` (ajena a este lote,
  sin efecto funcional porque el JS de Crédito siempre consulta con `root` scopeado).
- reapertura VENTA-CREDITO-REDESIGN-VISUAL-IMPLEMENTACION-01 del paso Crédito: reduce el
  paso a 2 superficies principales. "Verificación crediticia" se renombra a "Estado del
  crédito" y fusiona en una sola superficie (filas `.credito-estado-row`, separador
  superior liviano, color sólo en ícono/texto) lo que antes eran hasta 6 cards con fondo/
  borde propio — Resultado SCORE, Cupo suficiente (eliminado, redundante), Documentación,
  Excepción documental aplicada, Alerta de Mora, Otros motivos — más una fila nueva
  "Riesgo" espejada del mismo semáforo que ya calcula "Configurar plan"
  (`actualizarSemaforo`, sin segundo cálculo ni fetch; la card "Evaluación preliminar" se
  retira de Configurar plan). "Ver detalle financiero" y "Detalle por cuota" se fusionan
  en un único `<details>` "Ver desglose ▸" (antes dos expansiones separadas). El motivo
  completo de la excepción documental se reubica de un `<details>Ver motivo▸` en Crédito a
  texto plano en Revisión (mismo id/gate de permiso, sin duplicarse). CTA: nuevo estado
  `scoreDisponible` (SCORE ya corrió, independiente de si el plan quedó guardado) permite
  que el CTA contextual pase por Verificar crédito → Guardar configuración → Continuar a
  revisión sin inventar "Reverificar"; el submit persistente del sidebar (`#btn-confirmar`)
  se oculta por completo durante todo el paso Crédito porque nunca ejecutaba esa acción
  (sólo avanzar(), bloqueado en ese paso) — corrige la incoherencia de 2/3 CTAs "Verificar
  crédito" simultáneos detectada en el audit previo. Sin cambios de cálculo, reglas de
  negocio, ids ni contratos backend; standalone `ConfigurarVenta_tw.cshtml` con 0 diff.
  2 bugs propios de este lote encontrados y corregidos en vivo con Playwright antes de
  cerrar: colisión de CSS Cascade Layers (una regla sin `@layer` le ganaba a `.hidden` de
  Tailwind, dejando filas vacías visibles antes de tener datos) y un CTA "Guardar
  configuración" en no-op silencioso cuando el configurador embebido queda bloqueado
  (fallback agregado con el mismo helper `mostrarRequisitoCredito` ya usado en otros
  bloqueos del wizard). Validado en vivo (cliente con documentación+cupo+mora
  bloqueantes, excepción aplicada, plan guardado, Revisión con motivo completo) en
  1440/1280/1024/390px sin overflow horizontal; 4718/4720 tests (2 skipped ajenos), 0
  rojos propios. Deuda no bloqueante: no se aisló con precisión el instante "SCORE aún no
  corrió" en pruebas scripteadas (el fetch resuelve demasiado rápido en el entorno local);
  la garantía de "sin CTA duplicado" en ese sub-estado se apoya en que el sidebar queda
  oculto incondicionalmente durante todo el paso, no en una captura puntual de ese
  instante. El apilado de Vendedor/Observaciones/Volver/Imprimir debajo del contenido
  (explícitamente opcional en la spec) no se implementó.
- reapertura VENTA-CREDITO-REDESIGN-VISUAL-CIERRE-01 del paso Crédito: cierra la mitad
  inferior en exactamente 2 superficies principales para todo el paso (Estado del
  crédito + Configurar plan). Antes de este lote esa mitad seguía leyéndose como hasta 4
  bloques con chrome propio consecutivos: título externo "Configuración de Crédito
  Personal" (retirado — "Configurar plan" queda como única identidad de sección) + card
  "Configurar plan" + `<aside>` "Resumen del plan" (retirado — el resultado vivo se
  integra al cierre de la misma card, sin su propio wrapper ni la caja verde
  `.result-card.is-ok`) + card "Ver desglose" (retirado — el mismo `<details>` fusionado
  en VISUAL-IMPLEMENTACION-01 pasa a vivir sin wrapper de card propio). "Cantidad de
  cuotas" se suma a la grilla de Anticipo/Gastos/Vencimiento (antes ocupaba una fila
  propia a ancho completo sin razón funcional) con un umbral nuevo de contenedor a 4
  columnas. CTA: el hero global del wizard (`[data-wizard-primary]`, header + barra
  sticky mobile) se oculta durante Crédito en cuanto existe un botón equivalente dentro
  del Plan (`guardar-configuracion`/`continuar-revision`) — sólo `verify-credit` (sin
  equivalente en el Plan) lo deja visible; nunca dos "Guardar configuración" a la vez.
  Sidebar: sólo durante el paso Crédito (todos los viewports, incluido desktop ≥1280px)
  el grid principal del wizard pasa a una columna — Vendedor/Observaciones/Volver/
  Imprimir fluyen debajo del contenido en vez de reservar una columna propia (~30% del
  ancho, casi vacía durante todo el scroll); el resto de los pasos no cambia. Sin cambios
  de cálculo, reglas de negocio, ids ni contratos backend; standalone
  `ConfigurarVenta_tw.cshtml` sin diff. 1 regresión propia encontrada y corregida antes
  de cerrar: retirar el wrapper `data-plan-cuotas-detalle` de la card de "Ver desglose"
  dejaba sin estilo (cursor/marcador/foco visible) al `<summary>` embebido — la regla CSS
  scopeada a ese atributo sumó la variante `data-plan-cuotas-detalle-details` (que ya
  llevaba el `<details>`) como bloque propio, sin tocar el selector original que protege
  la página standalone. Validado en vivo (Playwright, Create y Edit) en 1440/1280/1024/
  768/390/360px sin overflow horizontal, teclado (Enter/Espacio en "Ver desglose"),
  guardar → continuar a revisión → volver a Crédito sin pérdida de valores, y standalone
  intacto; 4731/4733 tests (2 skipped ajenos), 0 rojos propios.
- reapertura VENTA-CREDITO-REDESIGN-VISUAL-POLISH-01 del paso Crédito: pulido final de
  densidad dentro de "Configurar plan", sin tocar "Estado del crédito" ni reabrir las 2
  superficies ya cerradas. Grilla de inputs (Cuotas/Anticipo/Gastos/Vencimiento) más
  compacta (`gap-3`); separadores internos (recargo, primera cuota, resumen, CTA)
  reducidos de `margin-top:1.1rem;padding-top:1rem` a `.85rem`/`.75rem`. Resultado
  financiero deja de ser un bloque vertical (cuota + `<dl>` con "Cantidad de cuotas" +
  franja amarilla de ancho completo para el vencimiento) y pasa a una grilla de 3
  columnas en desktop ("Cuota" / "Total financiado" / "Vencimiento", container query
  nueva `[data-plan-resumen-grid]` a 26.25rem, mismo mecanismo que la grilla de inputs)
  con stack en mobile; el acento verde queda exclusivo de la cuota (Total financiado pasa
  a texto neutro, nueva clase `.result-value-sm`). Fila "Cantidad de cuotas" retirada del
  resumen (redundante con el input de arriba y con "N cuotas de $X ▸" del `<summary>` de
  "Ver desglose" bajo ella) — mismo id `plan-cuotas-label` sigue actualizándose vía JS
  (`if` guard) para no tocar la página standalone, que conserva la fila. Hallazgo
  adicional detectado en vivo durante la validación: la etiqueta "Cuota" del resumen
  también se sobrescribía dinámicamente a "N cuotas de $X"/"Ver detalle por cuota"
  (`formatearDetalleCuotas`), duplicando (y en el caso "Ver detalle por cuota" hasta
  simulando un segundo CTA no interactivo) lo que ya dice el `<summary>` de "Ver
  desglose" — se desactivó esa sobrescritura sólo para el fragmento embebido (`!embebido`
  en `configurar-venta-credito.js`); el standalone conserva el comportamiento dinámico
  sin cambios, ahí no es redundante. Recargo del plan con sufijo `%` visual (nueva clase
  `.field-percent`, mismo patrón que `.field-money`) sin tocar el valor que pinta el JS.
  Primera cuota (caso "no aplica") pasa de párrafo a nota `.hint` de una línea. CTA
  "Guardar configuración"/"Continuar a revisión" deja de ser `btn-block` en desktop
  (nueva clase `.plan-cta-row`, container query a 26.25rem: `align-items:flex-end` +
  ancho automático con mínimo `15rem`); mobile conserva ancho completo. Microcopy de
  "Gastos administrativos" y "Recargo del plan" abreviada; el texto protegido por test
  ("El backend valida los importes finales…") se mantiene literal, sólo con menos margen.
  Sin cambios de cálculo, reglas de negocio, ids, contratos backend ni arquitectura de 2
  superficies; standalone `ConfigurarVenta_tw.cshtml` sin diff. Validado en vivo
  (Playwright, Edit) en 1440/1024/390/360px sin overflow horizontal, edición de
  cuotas/anticipo/gastos/fecha con recálculo en vivo, primera cuota "aplica"/"no aplica",
  teclado (Enter en "Ver desglose"), guardar → continuar a revisión, standalone intacto;
  4731/4733 tests (2 skipped ajenos), 0 rojos propios. Hallazgo fuera de alcance (no
  corregido, es backend): al reconfigurar un crédito ya guardado, Anticipo y Gastos
  administrativos no persisten el nuevo valor en el POST de confirmación (vuelven al
  valor previamente guardado), mientras que Fecha de primera cuota sí persiste — pre-
  existente, ajeno a este lote (no se tocó `CreditoController`/`venta-credito-embebido.js`),
  reproducido en vivo sobre la venta VTA-202608-000080.
- reapertura VENTA-WIZARD-MOBILE-01 (mobile ≤767px, a pedido explícito: "que se vea
  especialmente bien en mobile"): medido en vivo a 390×844, antes de este lote el paso
  Productos **desbordaba 408px** horizontalmente (regresión ya commiteada, no mobile-only:
  `grid-template-columns: 1fr` en los resets ≤1279px de `venta-page-wizard.css` equivale a
  `minmax(auto, 1fr)`, así que el min-content de la tabla de productos ensanchaba la
  columna; también afectaba 1024–1279px) — corregido a `minmax(0, 1fr)` + `min-width: 0`
  (el test `VentaPageWizardCss_SidebarSinColumnaDedicadaDuranteCredito` se actualizó: el
  valor `1fr` era el bug, la intención "una columna" se conserva). Shell mobile: hero
  compacto (título + Cancelar en una fila; sin breadcrumb, sin descripción, sin el CTA del
  hero, que duplicaba el de la barra), stepper con los N pasos visibles a la vez (inactivos
  = número, activo = número + nombre; el nombre accesible se conserva; 40×40px, 34px a
  ≤380px; `venta-page-wizard.js` centra el activo si con Crédito no entran), barra de
  resumen fija abajo en una fila (Total + CTA; antes sticky arriba y apilada, 100px,
  tapando el campo en edición), sin el tercer CTA de la tarjeta amarilla del sidebar (sólo
  Revisión conserva recordatorio/"Facturar al confirmar"/"Guardar sin confirmar", neutra y
  sin botón principal: el de la barra dispara el mismo `#btn-confirmar`, verificado con el
  submit interceptado), encabezado de paso sólo con título (el círculo numerado se
  desincronizaba del stepper), tabla de productos → tarjetas (cantidad, precio, descuento
  y subtotal ahora visibles sin scroll horizontal; mismo DOM y `data-*`), filtros de
  búsqueda en `<details data-collapse-mobile>` cerrado en mobile (abierto y sin summary en
  ≥768px) y campos a 16px (iOS no hace zoom). Altura de los pasos Cliente/Productos/Pago/
  Envío 1547–1777px → 892px; el contenido empieza en el primer tercio de la pantalla.
  Sin cambios de reglas de negocio, ids ni contratos backend; desktop/tablet sin cambios
  (verificado 768 y 1440). Tablet y horizontal, que quedaron fuera de este lote, se
  resolvieron en VENTA-WIZARD-TABLET-01 (entrada siguiente).
- VENTA-WIZARD-TABLET-01 (tablet 768–1279px y teléfono en horizontal, continuación de
  VENTA-WIZARD-MOBILE-01): medido en vivo, **768–1279px es un solo rango** — el wizard se
  apila por debajo de 1280 y la columna útil queda en ~630–880px según la sidebar del ERP
  (16rem / 4.5rem / drawer), así que a 1024 con sidebar abierta fallaba igual que a 768:
  stepper cortado en "Envío" con "Revisión" oculta, tabla de productos con Subtotal y
  Eliminar detrás de scroll horizontal, y el CTA repetido en el hero y en la tarjeta
  amarilla. El bloque mobile se reorganizó en capas: (1) `@media (max-width: 1279px)`
  — hero de una fila sin breadcrumb/descripción/CTA duplicado, tarjeta amarilla sólo en
  Revisión, encabezado de paso sin círculo numerado y barra de resumen **sticky** al pie
  de la columna (no `fixed`: la sidebar del ERP cambia de ancho y la taparía; por eso la
  barra pasó a ser lo último del `<form>`); (2) **container queries** para lo que depende
  del ancho real y no del viewport — el stepper pasa a números + paso activo con nombre
  bajo 47rem de fila (`vmsteps`) y la tabla de productos pasa a tarjetas bajo 46rem de
  contenedor (`vmdetalle`); (3) `@media (max-width: 767px)` sólo teléfono (barra `fixed`,
  descripciones ocultas, filtros colapsados, campos a 16px); (4) viewport bajo (≤500px de
  alto): hero y barra compactos. Verificado en vivo en 768×1024, 900×720, 1024×720,
  1279×720, 844×390 y 667×375: 0 overflow horizontal y 0 errores de consola en
  Create/Edit; el CTA de la barra avanza el paso en Create y en Edit/Revisión dispara
  `#btn-confirmar` (incluido el modal "Confirmar y facturar"); crédito de 7 pasos entra
  completo en 768; nombres accesibles del stepper intactos. Regresión: las 26 capturas de
  teléfono 390/360 son idénticas byte a byte a las de antes de reorganizar el bloque. Dos
  hallazgos propios corregidos en el camino: un `sticky bottom` se ancla a la caja de
  contenido del scroller, y `_Layout` fija `padding-bottom: 6rem` inline, así que la barra
  flotaba 6rem sobre el borde visible (se compensa con `calc(.75rem - 6rem)`); y una regla
  de 16px para pantallas táctiles cortaba la fecha del cotizador en 768 (se retiró, queda
  sólo ≤767px). **Efecto colateral en escritorio, a confirmar:** por ser container query,
  la tabla de productos también pasa a tarjetas en ≥1280px cuando la columna izquierda
  (2fr) mide <736px (1280–1440 con sidebar abierta) — ahí la tabla ya cortaba Subtotal y
  Eliminar; sólo cambia el paso Productos (el resto de las capturas de 1280/1440 son
  idénticas). Si se prefiere conservar la tabla en escritorio, alcanza con envolver el
  `@container vmdetalle` en `@media (max-width: 1279px)`. Fuera de alcance: el paso Cotizar
  en 768–1023px conserva sus 2 columnas del cotizador (angostas, sin cortes).

## Venta / Details — cerrado

Resumen no cronológico de lo que quedó implementado:

- vista fina (`Details_tw.cshtml`) con card "Acciones" como única autoridad de qué mostrar,
  derivada de los mismos predicados `Puede*`/permisos que ya controlan cada botón (sin
  duplicar lógica de negocio);
- estado vacío explícito cuando ninguna acción está disponible para el estado actual;
- ningún CTA se ofrece si otra condición previa lo va a bloquear en el backend (ej. una
  venta con autorización pendiente ya no muestra "Configurar Crédito" — el backend la
  rechaza igual — y "Autorizar"/"Rechazar" queda como la única acción real disponible);
- foco contenido dentro de los modales (Cancelar, Anular Factura, Facturar);
- copy de acciones alineado con lo que realmente hace el endpoint;
- datos de crédito vigentes hidratados desde la misma fuente que gobierna cuotas y pagos
  (sin tabla legacy paralela);
- responsive validado.

Backlog transversal conocido (no bloquea el cierre): sin cobertura E2E propia en `e2e/`
todavía; el botón de impresión del header usa `window.print()` genérico sin hoja de
estilos de impresión dedicada para el módulo.

- reapertura VENTA-DETAILS-DUPLICACION-01 (H11), a partir de reporte directo del usuario
  sobre duplicación excesiva: causa raíz real del DNI repetido no era Razor — el mapeo
  compartido `Venta→VentaViewModel` (`AutoMapperProfile.cs`) armaba `ClienteNombre` con
  `ToDisplayName()`, que incrusta "- DNI: ..." en el nombre (pensado para desambiguar en
  listas sin columna de documento propia). `ClienteDocumento` ya es un campo separado en
  todas las vistas que consumen `VentaViewModel` (Details, Index), así que el sufijo
  quedaba duplicado contra ese campo; mismo criterio de anti-patrón ya corregido antes en
  `cotizacion-simulador.js`. Fix acotado al mapeo (no se tocó `ToDisplayName()`, que sigue
  vigente para Cuota/Garante y otros contextos que sí lo necesitan) — valida en vivo tanto
  en Details como en Index (pantalla cerrada, mismo campo, sin columna de DNI propia; sin
  pérdida de legibilidad observada). Además, sólo dentro de `Details_tw.cshtml`: la card
  hero "Detalle" (conteo de ítems/unidades) se retira — duplicaba el badge ya visible en
  "Detalle de productos" sin aportar valor de decisión (grilla hero pasa de 4 a 3
  columnas); columnas "Descuento"/"Desc. gral." de la tabla de productos se ocultan juntas
  cuando ninguna línea tiene descuento real (evita dos columnas vacías repetidas por fila
  sin perder el dato cuando sí existe). Sin cambios de cálculo, reglas de negocio, ids ni
  contratos backend. Hallazgos documentados sin implementar en este lote (duplicación
  legítima entre superficies con propósito distinto, no se tocan): Total de la venta
  repetido en 7 superficies (hero/línea/resumen/crédito/factura/alícuota); número de
  factura en 4 superficies; número de contrato en 2. Formato de moneda sin ceros de
  centavos cuando el importe es entero: evaluado y descartado por ahora (crearía
  inconsistencia de formato sólo en esta pantalla frente al resto del ERP, que mantiene 2
  decimales fijos) — candidata a regla reusable si se decide adoptarla ERP-wide.
  Validado en vivo con Playwright (segunda instancia en :5199 sobre el mismo build, sin
  tocar la instancia :18787 del usuario) en 1440×900 y 390×844 sin overflow horizontal, 0
  errores de consola; 1220/1220 tests focalizados (Venta + MappingProfile) verdes.

- reapertura VENTA-DETAILS-DUPLICACION-02 (H12), a partir de reporte directo del usuario
  sobre una segunda pasada de duplicación en la misma pantalla. De los ítems reportados,
  la mayoría ya estaba evaluada y aceptada en H11 (Total, número de factura, número de
  contrato, "Crédito Personal" repetidos entre superficies con propósito distinto) y no se
  tocó. Un ítem sí era nuevo: el CTA "Ver contrato" aparecía dos veces — como botón en la
  card "Acciones" y como botón propio dentro de la card "Contrato generado" (mismo
  `asp-controller/asp-action/asp-route-ventaId`, mismo target). A diferencia del resto
  (dato repetido en contextos distintos), acá era el mismo control interactivo duplicado,
  y contradecía el principio ya documentado de que "Acciones" es la única autoridad de qué
  mostrar (mismo patrón que ya respeta "Facturación", que no repite "Imprimir Factura"
  fuera de Acciones). Causa raíz verificada en código (no asumida): `hayAccionVerContrato`
  en Acciones estaba condicionado a `puedeOperarVentas` (caja abierta), pero
  `ContratoVentaCreditoController.Ver` es de solo lectura y no tiene ninguna verificación
  de caja — el mismo criterio que ya aplica `hayAccionImprimirFactura`, que nunca tuvo ese
  gate. Ese gate de más ocultaba el único acceso al contrato cuando no había caja abierta,
  lo que había forzado a duplicar el botón sin condición dentro de "Contrato generado" para
  no perder esa vía. Fix: se retira `puedeOperarVentas` de `hayAccionVerContrato` (deja de
  bloquear una acción de solo lectura que el backend siempre permite) y se retira el botón
  redundante de "Contrato generado", que queda como card informativa (mismo patrón que
  Facturación). Sin cambios de cálculo, reglas de negocio, ids ni contratos backend.
  Validado en vivo con Playwright (segunda instancia en :5199, sin tocar :18787) sobre la
  venta real reportada por el usuario, en 1440×900 y 390×844 sin overflow horizontal, 0
  errores de consola; 66/66 tests focalizados (VentaDetails + ContratoVentaCredito) verdes,
  build 0/0.

- reapertura VENTA-DETAILS-DUPLICACION-03 (H13): el usuario confirmó que la duplicación
  seguía sintiéndose real después de H11/H12, sobre los 4 grupos que H11 había aceptado
  como "duplicación legítima" (Total, N° de factura, "Crédito Personal", N° de contrato).
  Se re-evaluó cada uno mirando la pantalla renderizada (no solo el código) en vez de
  repetir la conclusión anterior sin evidencia fresca. Resultado: 2 de los 4 eran
  redundancia cognitiva real (mismo string, mismo bloque visual, sin scroll de por medio,
  sin aportar nada que el vecino no dijera ya) y se corrigieron; los otros 2 se
  reconfirmaron como duplicación útil con evidencia visual directa, no solo repitiendo el
  argumento de H11:
  - el chip de factura del hero (fila de pills superior) repetía el mismo número que la
    tarjeta "Facturación" de la grilla hero, un instante después sin scroll — se retira el
    chip, la tarjeta ya tiene más contexto (fecha de emisión) y el badge "Facturada" ya
    cubre la señal de "hay factura" a nivel chip;
  - el badge "Crédito Personal" en el header de la card "Información de la venta" repetía
    el mismo ícono+texto que el campo "Forma de Pago" dos renglones abajo, dentro de la
    misma tarjeta — se retira el badge, el campo ya lo dice con más contexto;
  - Total de la venta en el hero vs. la fila "Total" al pie de "Detalle de productos": se
    mantienen ambos — vistos en pantalla no compiten por la misma atención (estilo y
    tamaño distintos) y cumplen roles distintos (vistazo rápido vs. derivación visible del
    cálculo Subtotal→IVA→Total); "Monto Financiado" (Crédito Personal), factura.Total
    (Facturación) y el total del resumen por alícuotas son campos propios que hoy
    coinciden numéricamente en este caso de prueba pero pueden diferir en anticipo o
    facturación parcial — no se tocan;
  - "Crédito Personal" como chip superior del hero, campo "Forma de Pago" (tras retirar el
    badge redundante) y título de su propia sección: se mantienen los 3 — cada uno cumple
    un rol distinto (tag de escaneo rápido, campo de dato, identidad de sección) y ninguno
    queda pegado sin contexto contra otro que diga lo mismo;
  - N° de contrato (campo "Contrato N°") vs. nombre del PDF al pie de la misma tarjeta: se
    mantienen ambos — el nombre de archivo confirma qué documento se va a abrir, patrón
    estándar (mismo criterio que el nombre de archivo de una factura).
  Sin cambios de cálculo, reglas de negocio, ids ni contratos backend. Validado en vivo con
  Playwright (segunda instancia en :5199, sin tocar :18787) sobre la misma venta real del
  reporte, en 1440×900 y 390×844 sin overflow horizontal, 0 errores de consola; 66/66 tests
  focalizados (VentaDetails + ContratoVentaCredito) verdes, build 0/0.

- reapertura VENTA-DETAILS-CONFIRMAR-DUPLICADO-01, a partir de reporte directo del usuario
  con capturas ("me aparece 2 veces el botón confirmar/facturar, está mal que aparezca en
  detalles, borralo"): "Confirmar Venta" (+ checkbox "Facturar al confirmar" + modal
  "Confirmar y facturar") vivía duplicado en 2 pantallas para la misma venta — el mismo
  botón/modal ya existe en el paso Revisión del wizard de `Venta/Edit` (agregado el mismo
  día por `c4c23c6`/`93c7f4e`, que además unificó el patrón visual con Details sin notar la
  duplicación de superficie). Se retira por completo de Details: bloque `@if
  (hayAccionConfirmar)` (form, checkbox, modal `#modal-confirmar-facturar`) eliminado de
  `Details_tw.cshtml`; declaraciones `hayAccionConfirmar`/`puedeFacturarAlConfirmar`
  retiradas (sólo se usaban ahí); JS muerto correspondiente (`formConfirmar`,
  `chkFacturarDetails`, `btnConfirmarFacturarDetails`, `modalConfirmarFacturarDetails` y sus
  listeners) retirado de `details-venta.js`. "Editar Venta" queda como única vía desde
  Details hacia esa acción; `hayAccionFacturar` (venta ya confirmada, sólo falta
  facturarla — estado distinto, sin equivalente en el wizard) no se toca. Test
  `DetailsView_OfreceConfirmarYFacturarEnUnPaso` (`VentaDetailsUiContractTests.cs`), que
  protegía la presencia de ese bloque, reemplazado por
  `DetailsView_NoDuplicaConfirmarVentaDelWizardDeEdicion` (verifica ausencia del bloque
  retirado). Deuda no bloqueante, fuera de alcance de este lote: `ViewBag
  .PrimeraCuotaVenceHoy`/`PrimeraCuotaDecisionCobrar`/`PrimeraCuotaDecisionMedio` sigue
  poblándose en el controller (`VentaController.Details`) pero ya no lo renderiza ninguna
  vista — no se tocó el controller para no mezclar con lógica de negocio de cobro de 1ª
  cuota, cubierta por `VentaControllerConfirmarCreditoPersonalTests`. Sin cambios de
  cálculo, reglas de negocio, ids (`Confirmar`/`ConfirmarYFacturar` siguen existiendo como
  actions, sólo se retira el botón que los invocaba desde Details) ni contratos backend.
  Validado con build 0/0 y 11/11 tests focalizados (`VentaDetailsUiContractTests`).
  Hallazgo aparte durante la misma investigación (no es un bug de código, no se tocó
  nada por esto): el proceso `TheBuryProyect.exe` corriendo en esta máquina llevaba
  arrancado desde ~4h antes de los commits `c4c23c6`/`93c7f4e` que agregaron "Confirmar
  venta + Facturar" — el controller compilado en memoria todavía no tenía ese `switch`
  (las vistas sí se ven actualizadas por recompilación en caliente de Razor). Reproducido
  con una réplica exacta del POST real (`accionConfirmacion=confirmar-facturar`
  confirmado en el FormData enviado) que igual cayó en el `default` del código viejo.
  Requiere rebuild + restart del proceso para validar cualquier cambio de controller
  de esta sesión.

- reapertura VENTA-DETAILS-GEOMETRIA-01, a pedido explícito del usuario de converger la
  geometría de la pantalla con `Venta/Index` (ancho fluido) y `Cliente/Details` (ficha
  ejecutiva), sin agregar tabs ni tocar reglas de negocio. Causa raíz confirmada con
  geometría real medida en vivo (Playwright, instancia propia, 1920×1080), no asumida:
  `#venta-details-page` tenía `mx-auto w-full max-w-7xl px-4 py-4 sm:px-6 lg:px-8` propio
  — un `max-width` de 1280px centrado más un gutter horizontal duplicado sobre el que ya
  aporta `_Layout.cshtml` — mientras `#venta-index-rework` (`ventas-index.css`) y
  `.shell.cliente-details` (`cliente-module.css`) ya habían convergido a ancho fluido sin
  cap (mismo criterio que `VENTA-INDEX-CLIENTE-PARIDAD-01`). Medido: shell real de 1280px
  centrado con ~160px de margen muerto por lado a 1920px (vs. 1600px fluido de Index y
  Cliente/Details) y, como efecto colateral no evidente sin medir, la tabla de productos
  ya scrolleaba internamente incluso a 1920px (wrapper de 802px contra el
  `min-width:56rem` de la tabla). Fix: `#venta-details-page` pasa a `w-full py-4` (sin
  `max-w-7xl`/`mx-auto`/gutter propio); el grid main/aside pasa de `grid-cols-3` +
  `col-span-2` fijo (66/33 sin piso) a `lg:grid-cols-[minmax(0,1.65fr)_minmax(18rem,1fr)]`
  junto con `min-w-0` en main — mismo patrón ya usado en `Venta/Autorizar_tw.cshtml` y
  `Venta/Cancelar_tw.cshtml` (consistencia dentro del propio módulo), con piso de 18rem en
  el aside y `minmax(0,…)` para que la tabla no fuerce un blowout del grid. Resultado
  verificado: shell de Details pasa a 1600px, igual que Index y Cliente/Details; la tabla
  deja de scrollear internamente a 1920px (972px de contenido en un wrapper de 982px).
  Se evaluó explícitamente forzar además el layout a una sola columna en el rango
  1024–1536px para eliminar también ahí el scroll interno de la tabla, y se descartó: se
  comprobó en vivo que sin el piso de `min-width:56rem` los importes envuelven a 2 líneas
  ("$" / "120.000,00") y la columna final llega a recortarse contra el aside a 1280px —
  el piso de 56rem no es cosmético, protege exactamente la regla "evitar wrap innecesario
  en importes"; con un aside real de ≥18rem y un main+aside lado a lado, no hay ancho
  suficiente para 8 columnas financieras por debajo de ~1780px viewport. El scroll interno
  de fallback en ese rango (1024–1440px) es, por lo tanto, una decisión evidenciada, no
  una regresión: ya existía antes de este lote (el cap de 1280px tampoco daba espacio
  suficiente ahí) y el estándar admite explícitamente scroll "como fallback cuando
  realmente haga falta". Tarjetas con grids dependientes de breakpoints de viewport
  (Información, Crédito Personal, Contrato, Envío) se revisaron en vivo con datos reales
  tras el cambio de proporciones y no mostraron cramping en ningún viewport — no se
  tocaron. Sin cambios de cálculo, reglas de negocio, permisos, ids ni contratos backend;
  ninguna otra vista comparte `#venta-details-page` (verificado por grep). Validado en
  vivo con Playwright (instancia propia en :5199, build a `bin/valrun` para no chocar con
  el proceso `TheBuryProyect.exe` del usuario en :18787, detenida al cerrar) sobre 3
  ventas reales distintas (sin crédito/envío, con envío, con Crédito Personal + contrato
  generado) en 1920×1080, 1440×900, 1280×720, 1024×720, 768×1024, 390×844 y 360×800: sin
  overflow horizontal de página en ningún viewport, 0 errores/warnings de consola; build
  0/0; 11/11 tests focalizados (`VentaDetailsUiContractTests`) verdes. 3 tests de
  `VentaDetailsAjustePlanUiContractTests` fallan buscando contenido
  (`Model.TieneExcepcionDocumentalRegistrada`, `_VentaRazonesAutorizacion`) que no existe
  en `Details_tw.cshtml` ni en `HEAD` antes de este lote — confirmado pre-existente y
  ajeno a este cambio, no corregido (fuera de alcance). Working tree con WIP externo
  concurrente detectado (`Controllers/VentaController.cs` modificado,
  `VentaControllerEditEnvioModelStateTests.cs` nuevo) — no tocado.

- reapertura VENTA-DETAILS-TOTALES-01 (/ui-module, 2026-10-02), bloque de totales de
  `Details_tw.cshtml`: Subtotal $37.500 + IVA $6.508 no sumaba al Total $37.500 (el IVA está
  incluido pero se listaba como sumando) y el Subtotal repetía el desglose Productos/Armados
  de la tarjeta superior; la tarjeta (320px) y las filas (256px) estaban desalineadas y el
  importe del armado se partía ("$" / "25.000,00"). Fix: una sola columna `max-w-xs`
  alineada, "Incluye IVA" como nota bajo el Total, Subtotal oculto sólo cuando coincide con
  el desglose y no hay descuento, importes de armado sin wrap. Sin cambios de backend ni de
  ids. QA real 1440/1024/390/360: 0 overflow, 0 errores de consola; `VentaDetails*` 58/58.
  No validadas: variantes con envío fuera del total, descuento y recargos (sin datos
  reproducibles; sólo revisadas por código).

## Cotización / Simular — cerrado

### Venta en efectivo con contacto libre (2026-09-26)

- Alcance solicitado: DNI en el contacto libre del cotizador integrado en Venta. Nombre,
  DNI de 7–8 dígitos y teléfono completos permiten confirmar únicamente en efectivo. La
  regla se valida en preflight, conversión y VentaService; no se crea ni se vincula un
  cliente por coincidencia de DNI. Los otros medios siguen requiriendo cliente registrado.
- La venta conserva los tres datos con ClienteId nullable. Listado/detalle, comprobante,
  referencias de stock, reportes y conciliación de caja usan ese nombre cuando no hay
  cliente registrado. Confirmación y cobro reutilizan los servicios y transacciones existentes.
- DNI visible con label y teclado numérico; resumen final con nombre, DNI y teléfono.
  Campos en una fila en escritorio y apilados con altura de 40px en tablet/teléfono.
- Reapertura visual acotada (2026-09-27): para usuario con baja visión, "Datos de
  contacto libres" pasa a subtítulo visible; labels, nombres y "Condiciones de
  cotización" suben contraste/peso. Placeholder de DNI acortado a "Sin puntos" para
  evitar recorte en desktop angosto.
- Técnica ✅ / visual ✅ / flujo UX ✅ para este alcance: build Release, pruebas focalizadas
  de conversión, persistencia, caja, crédito, mapeos, comprobantes y stock. Caso de integración
  HTTP con servicios reales: factura + stock + un único cobro, sin alta de cliente aunque
  ya exista su DNI; rechaza datos incompletos y los cinco medios distintos de efectivo.
- Playwright propio (MCP ocupado), Razor real y SQLite aislado: 1440×900, 1280×720,
  768×1024, 390×844 y 360×800; captura e inspección visual, foco/Tab, estado vacío/completo,
  bloqueo por datos incompletos y transferencia, confirmación y presencia en caja.
  Sin overflow de página, errores JavaScript ni respuestas 5xx. Evidencia local en
  `artifacts/venta-contacto-qa/`. No se agregaron ventas de prueba a la base de uso.
- Migración `AddVentaContactoLibre`: columnas nuevas y FK opcional; conserva registros
  anteriores. Su reversión se bloquea si hay ventas sin cliente para evitar perder identidad.

Parcial compartido `_CotizadorForm.cshtml` (pantalla completa en `Cotizacion/Index_tw` y
embebido en la pestaña Cotizar de `Venta/Create`). Serie COTIZACION-SIMULAR-REDESIGN,
desktop/tablet cerrado en IMPLEMENTACION-01 (7a0d3fd) + TOAST-OVERLAP-FIX-01 (6f41a08) +
POLISH-01 (f722a23); mobile real cerrado en CIERRE-01 (este lote):

- banda angosta (<40rem de contenedor, viewports 390/360px reales): Resultados pasa a
  aparecer primero también acá — antes sólo se reordenaba desde 40rem, por debajo de eso
  el panel completo de Productos se mostraba primero y empujaba Resultados fuera del
  primer viewport (mismo mecanismo de `grid-template-areas` vía container query ya usado
  en las bandas más anchas, sin duplicar DOM);
- Productos y Configuración pasan a paneles colapsables (arrancan cerrados, un `<button>`
  real con `aria-expanded`/`aria-controls` los expande) — reutilizan el DOM real de cada
  zona, no hay una segunda representación ni un drawer nuevo; el botón vive siempre en el
  documento pero es `display:none` (fuera del árbol de accesibilidad) fuera de esa banda,
  mismo patrón que el toggler de un navbar responsive;
  el CTA de Configuración (`.panel-foot`, Total + Simular/Guardar) nunca se colapsa;
- tabla de Resultados: mismos `<td>` y mismos hooks (`data-cotizacion-row-key`,
  `data-cotizacion-opcion-key`, `data-g`, `aria-expanded`) que desktop, reflow a filas
  compactas de 2 líneas vía flexbox + `nth-child` (Medio/plan + Total en la línea 1;
  Plan/Cuota + Estado en la línea 2) sin ningún cambio de JS — el click delegado en
  `#cotizacion-resultados-tbody` sigue funcionando igual. Recargo se oculta de la fila
  compacta; sigue disponible al tocar la fila (abre el mismo drawer "Detalle del plan" que
  ya usa desktop). Antes la tabla desbordaba ~266px con scroll horizontal interno;
- patrón elegido: A (Resultados primero + paneles secundarios colapsables) sobre B
  (drawers laterales) — reutiliza el DOM real sin gestión de foco nueva que mantener;
- sin barra sticky: descartada explícitamente — con Productos/Config colapsados el CTA ya
  queda a 1-2 scrolls de Resultados (antes ~2200px de scroll total en 390px, ahora la
  página completa entra sin scrollear en el estado vacío) y evita competir con el botón
  flotante global "Reportar incidencia" (`_Layout.cshtml`, fuera de alcance de este
  módulo);
- sin cambios de cálculo, reglas de negocio, `state.opcionSeleccionada`, `bestKey`, payload
  Guardar, semántica "Mejor precio"/"Pago único"/"Seleccionado" ni tabla desktop; desktop/
  tablet (1440/1280/1024/768) revalidado sin cambios perceptibles.
  Validado en vivo con Playwright en 390×844 y 360×800 (toggles, agregar producto, editar
  cantidad, cambiar cliente, expandir/colapsar grupo Tarjeta/Crédito personal, seleccionar
  opción, Simular, Guardar) sin overflow horizontal de página ni de tabla; test E2E nuevo
  T9 en `e2e/cotizacion-simulador.spec.js` (10/10 verdes en esa spec).
  Hallazgo fuera de alcance encontrado durante la validación (no corregido, ajeno a este
  lote): `e2e/cotizacion-conversion.spec.js` (T9-T12) espera que Guardar navegue a
  `/Cotizacion/Detalles/{id}` (`page.waitForURL`) — comportamiento desactualizado desde
  IMPLEMENTACION-01, que dejó a Guardar en la misma página con un link "Ver cotización"
  (reproducido en vivo en navegador real, sin relación con CIERRE-01: ocurre a 1366px,
  fuera de cualquier banda tocada por este lote).

- reapertura COTIZACION-SIMULAR-DENSIDAD-01, a partir de reporte directo del usuario
  ("lo veo todo demasiado amontonado, y poco legible") sobre la misma pantalla ya cerrada.
  Causa raíz verificada en vivo con datos reales (no asumida): el umbral de 68rem que activa
  el workspace de "comparación completa" (3 columnas: Productos | Resultados | Config) y el
  piso `minmax()` de esas dos columnas laterales (14rem/19% Productos, 15.5rem/21% Config)
  estaban desalineados — a 68rem el componente porcentual todavía no le ganaba al piso, así
  que cruzar a "modo comparación ancho" daba MENOS aire a Productos/Config que la banda de 2
  columnas anterior (ahí ocupan la mitad del contenedor completo, ~450-490px medido en vivo a
  1280px), en vez de más. Reproducido con datos reales (2 productos, comparativa completa de
  6 medios con Tarjeta crédito expandida a 3 planes) tanto en `Cotizacion/Index_tw` a 1440px
  como embebido en la pestaña Cotizar de `Venta/Create` hasta 1920px de viewport (contenedor
  real más angosto que standalone por la sidebar del wizard, ~1336px a 1920px): nombres de
  producto truncados en el carrito y los inputs "Dto. %"/"Dto. $" de cada línea prácticamente
  sin ancho usable — justo el rango de resoluciones de escritorio más común (1366-1536px
  reales standalone, y hasta 1920px embebido). Fix acotado a 3 valores en
  `wwwroot/css/cotizacion-simulador.css` (piso subido a 17rem/18rem, umbral corrido de 68rem
  a 84rem, aplicado a los 2 bloques `@container` que comparten ese umbral — el de la grilla/
  alto de panel y el del padding reservado para el botón flotante global "Reportar
  incidencia"): la banda de 2 columnas, más generosa, pasa a cubrir standalone hasta
  ~1536px reales y embebido hasta 1920px reales; el modo de 3 columnas queda para standalone
  ≥~1600px o embebido en monitores aún más anchos, donde el piso nuevo ya entra holgado (no
  se tocó la banda ≥90rem en la práctica porque a esos anchos el componente porcentual ya
  superaba ambos pisos, viejo y nuevo, sin cambio perceptible). Sin cambios de cálculo,
  reglas de negocio, ids, `data-*` ni contratos backend — sólo 2 números (`min-width` de los
  `@container`) y 2 valores de piso (`minmax()`) más los comentarios que documentan la
  decisión. Validado en vivo con Playwright, con datos mockeados a nivel `fetch` (base local
  sin productos utilizables en el momento de la validación, ajeno a este módulo) porque el
  hallazgo sólo es observable con el workspace de Resultados poblado, no en el estado vacío:
  1440×900 y 1920×1000 en `Cotizacion/Index_tw` (pasan de 3 a 2 columnas / se mantienen en 3
  columnas con piso más generoso, respectivamente) y en la pestaña Cotizar de `Venta/Create`
  (pasan de 3 a 2 columnas en ambos casos), más regresión en 1280×800, 1024×720, 768×1024 y
  390×844 sin cambios perceptibles y sin overflow horizontal ni errores de consola. Deuda no
  bloqueante: no se re-ejecutó `e2e/cotizacion-simulador.spec.js` (requiere una segunda
  instancia de la app en el puerto que usa `playwright.config.js`, no se levantó para este
  lote) — el cambio es sólo CSS de `@container`/`minmax()` sobre ids y estructura ya
  existentes, sin tocar nada que esas specs excluyan; sus aserciones son de visibilidad, no
  de posición de columnas.

- reapertura COTIZACION-SIMULAR-ORDEN-01, misma sesión, a partir de reporte directo del
  usuario ("está ordenado de forma horrible") sobre 3 aspectos distintos, confirmados los 3
  con evidencia real:
  - **orden de paneles**: en la banda de 2 columnas (44rem-84rem, ampliada por
    DENSIDAD-01 a cubrir la mayoría del escritorio real) Resultados ocupaba la fila
    superior completa, por delante de Productos — un simulador vacío ("Sin simulación
    todavía") recibía al operador antes que el punto de partida real (buscar un
    producto), y antes que Configuración (Cliente/Descuentos/Anticipo). Se invirtieron
    las 2 filas (Productos + Config primero, Resultados después a todo el ancho); se
    evaluó y descartó un layout con Resultados como columna lateral angosta porque
    ninguna proporción de columnas deja ancho suficiente para la tabla de 6 columnas Y
    un riel de Productos usable a la vez en este rango (medido en vivo a 1024px:
    introducía scroll horizontal interno en la tabla que no existía antes). La banda de
    3 columnas y el mobile real (<40rem, ya cerrado en CIERRE-01 con "Resultados
    primero" deliberado) no se tocan;
  - **orden de las filas de Resultados**: los medios de pago se pintaban en el orden fijo
    en que los devuelve el backend (enum), no por conveniencia — un medio "Sin
    planes"/"Req. cliente" en el medio de la lista interrumpía la comparación de precios
    entre los medios sí disponibles. `cotizacion-simulador.js`: los grupos con planes
    disponibles ahora se ordenan por su plan más barato (mismo criterio que ya usa la
    pill "Mejor precio"), los grupos sin planes quedan al final en su orden relativo
    original (sort estable); no cambia `bestKey`, `opcionSeleccionada` ni ningún cálculo,
    sólo el orden de pintado — verificado en vivo con datos mockeados que fuerzan un
    medio "off" intercalado en el medio del enum;
  - **orden interno de Configuración**: "Anticipo (Crédito personal)" — condicional, sólo
    relevante con ese medio incluido, y ya tratado como secundario por el propio JS
    (`data-anticipo-activo` lo atenúa cuando no aplica) — aparecía antes que "Descuentos
    generales", universal. Se invierte el orden en `_CotizadorForm.cshtml` (mismos ids,
    sin cambios de JS).
  Sin cambios de cálculo, reglas de negocio, ids, `data-*` ni contratos backend. Validado
  en vivo con Playwright (datos mockeados, mismo motivo que DENSIDAD-01) en 1024×900,
  1280×800, 1440×1000 y 768×1024 standalone (sin overflow horizontal ni de tabla en
  ninguno) y en la pestaña Cotizar de `Venta/Create` a 1440px; regresión en mobile real
  390×844 confirmando que el orden "Resultados primero" de CIERRE-01 sigue intacto.

- reapertura COTIZACION-SIMULAR-GUARDAR-DIRECTO-01, misma sesión, a pedido explícito del
  usuario: "Guardar" y "Pasar a venta" pasan a ser una sola acción, sin el modal de
  confirmación intermedio ("Guardar cotización": resumen + advertencia + botón
  confirmar). Un click en "Guardar" guarda la cotización y, si hay un cliente de sistema
  seleccionado (requisito real preexistente de `pasarAVenta()`, no nuevo), continúa solo
  a convertirla en venta y navega — sin pausa para revisar un resumen que ya se ve
  completo en el propio formulario antes de guardar (Cliente/Resultados/Total ya están a
  la vista). Guarda primero con su propio try/catch; si guarda bien, la UI queda siempre
  en el estado "guardado" real (`mostrarAccionesPostGuardado`) antes de intentar pasar a
  venta — si esa segunda llamada falla, o no hay cliente de sistema en ese momento, el
  operador ve la cotización guardada con "Pasar a venta" disponible para reintentar a
  mano, en vez de quedar en un estado ambiguo. Decisión explícita del usuario (con el
  trade-off planteado y confirmado): esto vuelve irrepetible por UI, desde el simulador,
  el escenario de fondo que usaba `e2e/cotizacion-conversion.spec.js` (T9-T12) — guardar
  con cliente de sistema ya no deja una cotización "Emitida" sin convertir en
  `Cotizacion/Detalles` para ejercitar ahí el modal de conversión manual
  (`#cotizacion-btn-convertir`), porque ese modal comparte la misma precondición
  (ClienteId) que ahora dispara la conversión automática desde el simulador. Esa pantalla
  de conversión manual en Detalles no se tocó y sigue funcionando (p. ej. para una
  cotización guardada sin cliente de sistema en su momento); los 4 tests afectados ahora
  skipean con el motivo real documentado en el propio archivo — reescribirlos para llegar
  a ese estado por API directa (sin conducir el simulador) queda pendiente como
  seguimiento, fuera de este lote. Modal "Guardar cotización" completo (`#modal-guardar`,
  `#cotizacion-guardar-confirm`, resumen `mg*`) retirado de `_CotizadorForm.cshtml`,
  `cotizacion-simulador.js` y `cotizacion-simulador-ui.js` (listener de Escape); sin
  cambios de cálculo, reglas de negocio, ids ni contratos backend en el resto del flujo.
  Validado en vivo con Playwright: click en Guardar sin cliente de sistema → guarda,
  sin modal, feedback explica por qué no continuó, "Pasar a venta" queda disponible;
  click en Guardar con cliente de sistema → guarda y encadena sola a la conversión,
  navega a `/Venta/Edit/{id}` sin ningún click intermedio (verificado contra endpoints
  mockeados, dado que la base local no tiene productos utilizables ahora mismo — ver
  hallazgo de DENSIDAD-01). Tests focalizados: `CotizacionControllerUiTests` (43/43,
  incluye el reemplazo de `Modal_Guardar_MuestraOpcionSeleccionadaNoMejorOpcion` por
  `CotizadorForm_NoDeclaraModalGuardarPropio`) y build 0/0.

- reapertura COTIZACION-WORKSTATION-01, a pedido explícito del usuario con mockup como
  referencia visual autorizada, tras el rework funcional de la etapa (Cotización agnóstica
  al medio de pago). Diagnóstico del usuario, confirmado en vivo: la pantalla se leía como
  "formulario + formulario + tabla cruda" — carditis (card dentro de card dentro de card),
  Cliente y Condiciones cargados como una lista plana de campos, Crédito personal dominando
  todo el panel Cliente con una banda roja, Guardar con peso de CTA primario, y una
  transición débil entre configurar → simular → comparar → elegir → continuar. Alcance
  visual/UX: no se tocaron reglas de negocio, cálculos, recargos, cuotas, permisos,
  aptitud, autorización, stock, caja, endpoints ni ViewModels.
  - **Superficies (§3/§24)**: quedan 3 con borde (Productos, Cliente+Condiciones,
    Resultados) más la franja de Totales. `.card-sub` se restringe al drawer de plan; la
    ficha de Cliente, la aptitud crediticia y los avisos de descuento pasan a acento
    lateral/tipografía. Una escala de spacing única (.45/.55/.7/.9rem).
  - **Cliente (§5/§6)**: identidad (avatar + nombre + documento) con el estado de Crédito
    personal contiguo y subordinado — acento lateral de 2px (verde/ámbar/rojo) con eyebrow
    "Crédito personal" que nombra su alcance real, en vez de una banda que teñía todo el
    panel como si la operación entera estuviera rechazada. El detalle (cupo, motivos) sigue
    detrás de "Ver situación".
  - **Totales + CTA (§8/§9)**: la franja Subtotal/Descuento/Total base pasa a ser el puente
    entre configuración y resultados y aloja la única acción primaria de la etapa, que
    alterna "Simular cotización" ↔ "Actualizar cotización". El CTA del header del wizard se
    oculta durante Cotizar (`ocultarCtaGlobal` en `venta-page-wizard.js`, mismo mecanismo ya
    usado en el paso Crédito): antes la misma intención existía duplicada a media pantalla
    de distancia, con el botón local escondido por CSS.
  - **Comparador (§11-§15)**: columna ACCIÓN con "Elegir" explícito por alternativa —
    antes la única forma de elegir era clickear cualquier parte de la fila, sin affordance
    visible, y eso además abría siempre el drawer. Ahora "Elegir" selecciona sin abrir el
    detalle y el click en el resto de la fila abre el detalle; el drawer cierra el circuito
    con "Elegir esta opción". Jerarquía padre/hijo real (la fila del medio lleva ícono,
    peso tipográfico y separador de grupo; las de plan van indentadas, más livianas y **sin
    repetir el Estado**, que es el mismo para todo el grupo). Bajo el nombre de Crédito
    personal va el dato que explica su estado (cupo vs. monto solicitado), no una segunda
    copia del veredicto que ya está en la columna Estado.
  - **Cierre (§16/§17)**: barra de selección al pie del comparador con la opción elegida y
    dos acciones de jerarquía explícita. **Cambio de intención pedido por el usuario**:
    "Guardar" deja de ser `.btn-success` a ancho completo y de hacer dos cosas a la vez
    (persistir + convertir); ahora es secundaria (`.btn-soft`) y sólo persiste, y
    "Continuar con esta opción" es la única primaria y encadena la conversión. Mismos
    endpoints, mismo payload y misma secuencia interna (`guardarCotizacion()` +
    `continuarConOpcion()` en `cotizacion-simulador.js`).
  - **Filtros de medios (§3)**: la banda permanente de 6 chips sobre el comparador pasa a
    un desplegable en el encabezado. Mismos checkboxes y mismos `data-cotizacion-medio`.
  - **Responsive (§27/§28)**: el orden del DOM pasa a ser el orden del flujo (Productos →
    Cliente/Condiciones → Totales+Simular → Resultados), que es el que el usuario fijó para
    mobile. Eso **revierte a propósito** el "Resultados primero + Productos/Config
    colapsables" de CIERRE-01: con Productos ya primero no hay nada que plegar, así que los
    toggles y su handler se retiraron. Umbral de 2 columnas bajado de 44rem a 38rem de
    contenedor: a 1024×720 y 768×1024 el comparador sube ~400px (de `top:1291` a `top:891`).
  - Hallazgos propios encontrados y corregidos durante el QA en vivo, no asumidos: (a) el
    leak de `venta-page-wizard.css` ya documentado para `.total-display`/`.field` también le
    gana a los utilitarios `pl-8`/`pl-6`/`pr-6` — dentro del wizard el ícono de búsqueda
    quedaba encima de la primera letra del placeholder y el "$" pegado al valor del Anticipo
    (sólo reproducible embebido, no en standalone); (b) `.hidden` de Tailwind (una clase)
    perdía contra cualquier `.cotz-app .x { display:… }` propio, así que `show()/hide()`
    dejaban de funcionar en los componentes nuevos — blindado una vez con
    `.cotz-app .hidden { display:none !important }`; (c) `.rt-accion { width:1% }` es un
    truco de layout de tabla que como flex-item se resolvía a ~4px reales y desbordaba la
    fila: eran los 6px de scroll horizontal dentro del panel de Resultados a 390px; (d) en
    el rail angosto de Productos (≤52rem de contenedor, que incluye la banda de 2 columnas
    de 1024/768) el stepper dejaba ~60px por descuento y las etiquetas "Dto. %"/"Dto. $"
    partían en dos líneas.
  - **Validación**: build 0 errores / 0 advertencias. Tests .NET focalizados
    (`Cotizacion|Venta|Credito|Ui`): 2384/2394 — los 10 rojos restantes son pre-existentes
    y ajenos (`Views/Producto/Edit_tw.cshtml` no existe; `Create_tw.cshtml`,
    `_VentaWizardForm.cshtml` y `venta-create.js` están en HEAD sin modificar;
    `Details_tw.cshtml` es WIP externo concurrente). E2E: `cotizacion-simulador.spec.js` +
    `venta-cotizar-step.spec.js` + `cotizacion-conversion.spec.js` = 26 passed, 4 skipped
    (skips conocidos y documentados en el propio spec), 0 rojos. QA visual en vivo con
    Playwright (instancia propia contra el proceso del usuario en :18787) en 1920×1080,
    1440×900, 1280×720, 1024×720, 768×1024, 390×844 y 360×800: sin overflow horizontal en
    ninguno, 0 errores de consola, y a 1920×1080 se mantiene el above-the-fold pedido
    (header, Productos, Cliente+Condiciones, franja de Totales, encabezado de Resultados y
    la primera alternativa real cierran en y=904). Verificado además el host standalone
    (`Cotizacion/Index_tw`), que comparte el parcial.
  - Contratos de markup actualizados, no borrados, donde el pedido del usuario cambió la
    intención que protegían: `CtaSimularGuardar_SimuladaDegradaSimularASecundaria` (Guardar
    ya no es `.btn-success`), `ClienteSeleccionado_NombreSinDniDuplicado` (el botón-ícono
    "Quitar cliente" pasó a un botón con texto "Cambiar"),
    `EstadoDeSimulacion_NoCuadruplicaSenales`, `Descuento_NeutralPorDefecto…`,
    `VentaPageWizardJs_OcultaCtaGlobalCuandoElPlanTieneBotonEquivalente` y el T9 mobile de
    `cotizacion-simulador.spec.js`.
  - Working tree con WIP externo concurrente (Caja/Conciliación, `VentaController.cs`,
    `Views/Venta/Details_tw.cshtml`, `VentaControllerEditEnvioModelStateTests.cs`) — no
    tocado. Sin commit ni push.

- COTIZACION-WORKSTATION-02 — pasada de fidelidad visual y contraste, a pedido explícito
  ("los productos seleccionados y el cliente seleccionado no se distinguen del fondo; la
  pantalla sigue demasiado plana"). No es un rediseño: corrige la jerarquía de superficies
  que WORKSTATION-01 dejó pendiente. Sin tocar endpoints, servicios, ViewModels, reglas de
  negocio, cálculos, recargos, cuotas, aptitud, autorización, stock, caja ni conversiones.

  **Causa raíz (medida en vivo, no supuesta): la escala de elevación estaba invertida.**
  El fondo de la app es `#0b0e14` (`--ml-bg`), el panel `#111827`, y todo lo que vivía
  DENTRO del panel era **más oscuro** que él: `.cart-row` y `.field` en `#0f172a` (a 3
  puntos de RGB entre sí y del propio panel) y las filas padre del comparador en `#0e1726`.
  Un bloque más oscuro que su contenedor se lee como un hueco, no como contenido elevado —
  de ahí que el producto agregado y el cliente elegido "se mezclaran con el fondo" y que el
  producto compitiera en peso con los inputs del buscador.

  La escala correcta ya existía en el design system: `theme-ml.css` define
  `--ml-bg < --ml-panel < --ml-panel-2 < --ml-elev`, **ascendente**. Se introduce ese mismo
  contrato como tokens locales (`--cz-s1/--cz-s2/--cz-s3/--cz-sunk`) expresado en la familia
  navy que ya usa el cotizador — mismo rol y mismos saltos de luminancia, no una paleta
  nueva (§19 del pedido) — más un nivel *hundido* para los controles de entrada, que sí
  deben quedar por debajo de la superficie que los contiene:

  | nivel | uso | color |
  | --- | --- | --- |
  | fondo app | shell ERP (no lo pinta el cotizador) | `#0b0e14` |
  | superficie workstation | `.panel`, `thead`, fila de plan hija | `#111827` |
  | bloque | producto agregado, cliente elegido, fila de medio, franja de totales | `#1b2539` |
  | hover de bloque | `.cart-row:hover`, fila de medio hover | `#223050` |
  | hundido | `.field`, zona Condiciones, pie de selección | `#0c1220` / velos |
  | elegida | alternativa seleccionada (acento, no superficie) | `rgba(59,130,246,.16)` + barra de 3px |

  Cambios por zona: producto agregado y cliente elegido pasan a bloque elevado con borde y
  hover (comparten lenguaje visual: son ambos "lo que ya cargué"); Condiciones pasa a una
  zona **recesada** dentro del mismo panel — Cliente elevado / Condiciones hundido se
  distinguen sin agregar otra card (§9); la franja de Totales sube a nivel bloque con
  degradado propio, borde reforzado, valores de `.95rem` a `1.02rem` y divisor vertical
  antes del CTA (es la única superficie con degradado de la pantalla, que es justamente lo
  que la marca como transición, §13); en el comparador el nivel de elevación de la fila
  **es** su nivel jerárquico — toda alternativa de primer nivel (con planes o sin ellos)
  sube a bloque y los planes hijos vuelven al nivel del panel (antes las filas de medio sin
  planes no tenían fondo alguno y pesaban igual que un plan hijo); la aptitud de Crédito
  personal conserva el acento lateral y suma un velo semántico del 7% **sobre su propio
  bloque**, nunca sobre el panel Cliente (§8).

  Cuatro defectos propios encontrados midiendo en vivo durante esta pasada:
  - `wwwroot/css/layout.css` declara `header { min-height: 4rem }` con selector de
    **elemento** — pensado para el header global del ERP pero aplicado a cualquier
    `<header>` de cualquier página: la barra contextual de Cotización medía **64px para una
    línea de 30px**. Neutralizado con `min-height: 0` scopeado a `.cotz-app` (gana por
    especificidad, sin `!important`, sin tocar `layout.css`). Devuelve ~24px de alto a la
    workstation (§16). *Deuda ajena: cualquier otro `<header>` anidado del ERP paga lo
    mismo — no se toca acá.*
  - El leak ya documentado de `venta-page-wizard.css` (`#venta-create-page input[type=…]`,
    id + atributo) también fija `background-color` y borde de los inputs: el nivel hundido
    no llegaba a aplicarse **justo en el host embebido**, el que se estaba corrigiendo. Se
    agregan esas dos propiedades a la neutralización existente; la geometría se deja como
    estaba para no alterar densidad ya validada.
  - Mismo leak vía `#venta-create-page .btn { min-height: 2.55rem }`: todo `.btn-xs` del
    cotizador se renderizaba a 41px dentro del wizard y a 30px en standalone.
  - A 1024×720 y 768×1024 el comparador necesitaba 706px en 620px disponibles: el
    `overflow-x: auto` del panel salvaba el layout pero obligaba a scrollear horizontalmente
    la herramienta de decisión de la pantalla. Banda intermedia nueva
    (`@container (min-width: 38rem) and (max-width: 46rem)`) que ajusta sólo aire horizontal
    — ninguna columna se oculta ni se recorta. Medido después: `scrollWidth == clientWidth`.

  Validación: 7 viewports (1920×1080, 1440×900, 1280×720, 1024×720, 768×1024, 390×844,
  360×800) sin overflow horizontal —ni de documento ni dentro del comparador— y 0 errores de
  consola; above-the-fold a 1920×1080 preservado con la primera alternativa real visible;
  host standalone `Cotizacion/Index_tw` verificado (mismo parcial, misma escala, topbar 44px);
  estados cubiertos: vacío, 1 producto, 2 productos, cliente no apto colapsado y con "Ver
  situación" desplegado, Crédito personal expandido, alternativa elegida y drawer de plan.
  Sin tests nuevos: el lote es cosmético y no introduce contratos de markup nuevos (los
  contratos existentes —`.cart-row`, `<header class="cotz-topbar">`, ids y `data-*`— se
  preservan intactos).

- reapertura puntual, a partir de reporte directo del usuario sobre el panel Productos del
  paso Cotizar de `Venta/Create` ("los productos agregados no se distinguen del fondo").
  QA en vivo (Playwright, sesión propia sobre el proceso del usuario en :18787, sin
  reiniciarlo) confirmó que WORKSTATION-02 ya resolvía el pedido — `.cart-row` elevado con
  borde/hover, jerarquía nombre/meta/precio, subtotal anclado — en 1920×1080, 1440×900,
  1024×720, 390×844 y 360×800 con 1 y 2 productos. A 1280×720 apareció un defecto propio no
  documentado hasta ahora: los inputs Dto. %/Dto. $ del producto agregado se renderizaban
  rotos (spinner nativo del navegador cortado, se leía como un "(" en vez de "0"). Causa
  raíz medida en vivo (no asumida): el mismo leak cruzado de `venta-page-wizard.css`
  (`#venta-create-page input[type="number"]`, ID+atributo) ya documentado arriba para
  `.field`/`.total-display`/`.btn-xs` también le gana a `.cotz-app .qty-step input` (dos
  clases) y fuerza `width:100%` + padding/borde/fondo propios en el input de cantidad — a
  886px de contenedor real (banda "auto 1fr 1fr" de `.cart-row-inputs`), el stepper pasaba
  de ~86px a 285px, dejando sólo 44px para cada input de descuento. El mismo leak también
  vaciaba visualmente el dígito de Cantidad (padding heredado de 24px horizontales sobre un
  input de 34px). Fix: `.cotz-app .qty-step input` neutraliza ancho/padding/borde/fondo con
  `!important`, mismo patrón ya usado para `.field`. Sin cambios de cálculo, reglas de
  negocio, ids ni contratos backend. Revalidado en vivo (1440×900, 1280×720, 1024×720,
  390×844, 360×800, 1 y 2 productos) sin overflow horizontal, 0 errores de consola.

Auditoría de 4 capas (sin trabajo previo de este estándar). Micro-lote 1 (bloqueante+alto)
más micro-lote 2 (deuda de paleta/tokens, a pedido explícito de ampliar alcance):

- breadcrumb real ("Inicio › Configuracion global de pagos") reemplaza un eyebrow que
  repetía casi literal el H1 sin aportar navegación (§4 exigía breadcrumb, la pantalla no
  tenía);
- aviso "Credito personal se administra en una fase separada" retirado del header genérico
  (se mostraba siempre, para cualquier medio seleccionado) — queda solo una vez, dentro del
  panel del medio Crédito personal, que ya lo explica con más contexto y su propio CTA;
- badges "N tarjetas activas" / "N planes" del panel del medio ahora se condicionan a
  `permiteTarjetas`/`permitePlanesGlobales`: para Crédito personal (que el propio backend
  bloquea para ambos conceptos) ya no se muestra "0 tarjetas activas" / "0 planes", que
  sugería un estado vacío completable en vez de un bloqueo real por diseño;
- breakpoint nuevo en 1024px para `.payments-topbar` y `.method-panel-header`: sin él, el
  H1 "Configuracion de pagos" y el H2 del medio seleccionado se partían en 2 líneas de
  forma antiestética en el rango 701–1024px (grid de 2 columnas con poco espacio para el
  texto) — confirmado en vivo con Playwright en 1024×720/900, resuelto apilando antes.
  Sin cambios de cálculo, reglas de negocio, ids, `data-*` ni contratos backend.
  Validado en vivo con Playwright en 1440×900, 1024×900/720 y 390×844 (Efectivo,
  Transferencia, Tarjeta crédito con Visa expandida, Crédito personal, form "Editar
  método" en mobile) sin overflow horizontal, 0 errores/warnings de consola; build 0/0.

Micro-lote 2 — tokens de paleta (`--pay-*`, ~40 usos) dejan de hardcodear valores propios
y pasan a derivar de los tokens de tema reales (`--erp-bg`, `--erp-surface`,
`--erp-surface-raised`, `--erp-border`, `--erp-text`, `--erp-text-muted`,
`--erp-text-faint`, `--erp-primary`, definidos en `theme-ml.css`): si el tema del ERP
cambia, la pantalla cambia con el resto en vez de divergir en silencio. `--pay-ok`/
`--pay-warn`/`--pay-danger` se alinean a los mismos tonos que usa
`.badge-erp-success/-warning/-danger` (`shared-components.css`) para que el significado
cromático (descuento/recargo/inactivo) sea idéntico al resto del ERP. Los hardcodes sueltos
que no pasaban por variable (`#f5c518`, `#0f172a`, `#fff`, `#0a1322`/`#f8fafc` en
`.pay-field`) se reemplazan por sus tokens equivalentes. Se retira además el hack
`margin: -1rem` de `.payments-page` (cancelaba el padding del `_Layout` solo en mobile,
dejando un residuo inconsistente en tablet/desktop) — la pantalla ahora vive dentro del
padding estándar del layout, igual que el resto del ERP (`Venta/Index` no usa este hack).

Se mantiene como variante local deliberada (no deuda pendiente, decisión de diseño con
justificación real): las clases `.pay-badge-*`/`.pay-mini-button` en sí (no se renombran a
`.badge-erp-*`/`.btn-erp-*`) porque el sistema compartido está dimensionado para listados/
tablas (botones de 36-44px de alto) y esta pantalla necesita mayor densidad — acordeones
anidados con varias filas de tarjetas/planes por medio — que un botón de ese tamaño
degradaría; forzar el reemplazo cambiaría la densidad visual ya validada sin resolver
ningún riesgo real (el color ya deriva del mismo origen desde este mismo lote).
Sin cambios de cálculo, reglas de negocio, ids, `data-*` ni contratos backend. Validado en
vivo con Playwright en 1440×900, 1280×720, 1024×900/720, 390×844 y 360×800 (Efectivo,
Crédito personal, Tarjeta crédito con Visa expandida) sin overflow horizontal, 0 errores/
warnings de consola; build 0/0.

Micro-lote 3 — a pedido explícito de cerrar también los hallazgos de prioridad baja del
diagnóstico original:

- **V3 (forma)** — `.payments-shell-card` pasa de radio propio (22px) + sombra grande
  (`0 28px 90px`) a radio alineado a `.hero-erp` (`shared-components.css`, 1.5rem) sin
  box-shadow — el resto del ERP distingue una superficie elevada con borde + fondo, no con
  sombra grande; la diferencia de luminosidad entre `--pay-shell`/`--pay-bg` (ya
  retokenizados en el micro-lote 2) alcanza para distinguir el shell del fondo;
- **U2** — cada fila de plan (`.plan-summary`) tenía un `<span class="pay-mini-button">
  Editar</span>` con apariencia de botón aislado cuando en realidad toda la fila (el
  `<summary>` completo) es el único control que abre el formulario — visualmente sugería
  que solo el botón reaccionaba. Se reemplaza por un chevron (`.plan-chevron`, mismo patrón
  que `.payment-card-chevron` ya usa el acordeón de tarjeta) que comunica "expandible" en
  vez de "acción aislada", sin cambiar el comportamiento real (clic en cualquier punto de
  la fila sigue abriendo el mismo form). Aplicado a los 3 lugares donde se repite el patrón
  (planes por tarjeta, planes generales en "opciones avanzadas", planes generales de medio
  simple). `.plan-actions` (CSS y su regla responsive) quedó sin consumidor y se eliminó;
- **U3** — la descripción de cada método, cuando `Descripcion` está vacía en la base
  (los 6 medios de seed), mostraba el mismo texto fijo idéntico
  ("Metodo global con historial preservado..."). Pasa a depender de qué admite
  realmente el medio (`permiteTarjetas`/`permitePlanesGlobales`, ya calculados): "administra
  tarjetas propias..." / "usa un plan general..." / "tiene configuracion propia — ver
  detalle mas abajo" para Crédito personal. Sin inventar dato de negocio nuevo, solo
  reflejando una condición que el propio código ya calculaba;
- **sidebar "METODOS"** — mismo hallazgo que U1 (micro-lote 1) pero en el nav lateral, no
  tocado en su momento: el link de Crédito personal mostraba "0 tarjetas" en el meta y "0"
  en el badge de conteo de planes, igual que un medio vacío completable. Ahora, solo para
  el caso donde el medio no admite ni tarjetas ni planes propios (hoy exclusivo de Crédito
  personal), el meta dice "Config. propia" y el badge muestra "—" con
  `title="Se administra en su propia pantalla"`; el resto de medios (que sí tienen "0
  tarjetas" como dato real, no engañoso) no cambia.

Sin cambios de cálculo, reglas de negocio, ids, `data-*` ni contratos backend. Validado en
vivo con Playwright en 1440×900, 1024×900/720, 390×844 y 360×800 (Efectivo con plan
general expandido, Crédito personal, Tarjeta crédito con Visa y un plan expandido para
confirmar que el form de edición sigue abriendo igual) sin overflow horizontal, 0
errores/warnings de consola; build 0/0.

Con esto, ningún hallazgo del diagnóstico original (4 capas) queda sin cerrar o sin
justificación de diseño explícita.

Micro-lote 4 — bug reportado en vivo por el usuario tras el cierre: cambiar de medio en el
sidebar "METODOS" reiniciaba el scroll al tope en cada click. Causa raíz: el scroll real de
la pantalla vive en el contenedor `.overflow-y-auto` de `_Layout` (no en el `body`/
`window`), y cada link del sidebar navegaba a una URL nueva (`?medioId=X`) con recarga
completa de documento — cualquier navegación de documento reinicia ese contenedor, sin
relación con el resto de los cambios de esta pantalla (reproducido también contra la
versión previa a este lote). Fix (a pedido explícito del usuario, opción "sin recargar la
página" sobre la alternativa de solo aterrizar en el panel): los links del sidebar de
métodos pasan a interceptarse por JS — `fetch` de la misma URL, reemplazo del `<nav>` de
métodos y de `.payments-main` vía `DOMParser`, `history.pushState`/`popstate` para que
atrás/adelante sigan funcionando, foco movido al link activo tras el reemplazo. Como el
documento nunca se recarga, el contenedor de scroll no se toca. Progressive enhancement:
los `<a href>` siguen siendo reales — si el `fetch` falla, cae a navegación normal
(`window.location.href`). El spinner de envío de formularios (`@section Scripts`) pasa de
bindearse por-formulario a delegación de eventos en el contenedor raíz, para seguir
funcionando en los forms que trae cada reemplazo AJAX sin necesitar re-bind. Los ~10
formularios de guardar/editar/cambiar-estado siguen siendo POST + redirect real (no se
tocaron, fuera del alcance reportado) — sí reinician scroll al guardar, pero eso ya
volvía al mismo medio en el que se estaba, no "a otra sección" como el bug reportado.
Validado en vivo con Playwright en 1440×900 y 390×844: cambio de sección preserva
scrollTop exacto (probado en ambos anchos), botón atrás del navegador re-sincroniza el
panel y el sidebar correctamente, un submit real (Editar método → Guardar) sigue
funcionando end-to-end con toast de éxito tras el reemplazo AJAX, sin overflow horizontal,
0 errores/warnings de consola; build 0/0.

- COTIZACION-MOBILE-01 (banda angosta, <38rem de contenedor: 390/360px, standalone y
  embebido en Venta/Create — a pedido explícito): scroll total de 2951px → ~1920px con
  producto + cliente + simulación (390×844). El `.workspace` pasa de grid a flex en una
  columna (mismo apilado) para que la franja Totales + "Simular/Actualizar cotización"
  quede **sticky abajo** (compacta: sólo "Total base" + el botón; Subtotal y Descuento ya
  están en Productos y en los propios campos); Descuento %/$ y Anticipo/Válida hasta
  vuelven a ir de a dos (bloque ~450px → ~300px); productos agregados con objetivos
  táctiles de 40px (eran 24–28px) y descuentos por ítem como campos con borde; comparador:
  los medios con planes **arrancan colapsados** en banda angosta (~1400px de filas de plan;
  nunca el grupo con la opción elegida o la de mejor precio; se abren al tocar, mismo
  handler), las filas de plan pierden la celda "Plan" (repetía "N cuotas") y dejan
  nombre+total / cuota+Elegir en dos líneas ordenadas, y la fila padre pierde el "—" y el
  botón "Ver planes" (el chevron ya lo comunica); textos `text-[10px]` generados por JS a
  12px y campos a 16px. JS: sólo clases semánticas (`rt-plan`, `rt-cuota`, `is-empty`),
  `esBandaAngosta()` y el colapso inicial en `appendGroup`. Sin cambios de cálculo,
  endpoints, ids ni contratos; banda de 2 columnas y desktop sin cambios.
  Corrección posterior (VENTA-WIZARD-TABLET-01): embebido en Venta/Create la barra sticky
  flotaba ~104px sobre el borde inferior — `_Layout` trae `padding-bottom: 6rem` inline en
  el scroller y un sticky se ancla a la caja de contenido —, mientras que standalone
  (`/Cotizacion`, sin ese padding) quedaba bien a 8px. Se compensa sólo para el host
  embebido, en `venta-page-wizard.css`.

- reapertura COTIZACION-MOCKUP-01 (Venta/Create paso Cotizar + Cotizacion/Simular), a pedido
  explícito del usuario con un mockup como referencia visual autorizada
  (`templates/Nueva Venta — Cotizar (completa)-html/Main.dc.html`, viewport 1440 sin sidebar):
  "readaptarlo para que sea exacto". Alcance visual: no se tocaron reglas de negocio, cálculos,
  permisos, endpoints ni contratos backend; ids y `data-*` intactos.
  - **Sistema visual**: paleta grafito del mockup como tokens `--cz-*` locales de `.cotz-app`
    (card `#10151b`, bloque `#171e26`, líneas `#232b34/#2c3644`, texto `#f1f4f8/#b8c2cc/#8993a1/
    #62707e`, acento `#5b8def`), radios 16/14/12, paddings 22-24px, escala tipográfica 10–15px,
    importes proporcionales con cifras tabulares (antes monoespaciados) y pegados al símbolo
    (`$180.758,90`, sólo presentación en el cotizador — `TheBury.formatCurrency` global intacto).
    Los inputs toman el tono opuesto al de su contenedor (`--cz-field-bg`).
  - **Estructura**: Productos | Cliente en 2 columnas iguales; línea de producto en una fila
    (nombre, CANT., DESCUENTO con selector %/$, precio, ×) + Subtotal; ficha de cliente con avatar
    de acento; **aptitud crediticia como card propia** (eyebrow + pill de estado + "Ver
    situación"); Condiciones como card elevada de grilla 2×2 igual; franja de totales con los
    **cinco datos siempre** (Subtotal · Descuento · Total productos · Envío · Total a cobrar) y
    CTA primario "Actualizar cotización"; comparador con **cada medio de pago como bloque
    redondeado** (cabecera con chevron + tile de color por medio, planes colgando, barra lateral
    verde en el más barato/seleccionado, "Seleccionado" sólido de acento); **barra "Opción
    seleccionada" como card propia** con Guardar / Continuar con wizard / Confirmar Mi Venta.
  - **Chrome del wizard (sólo paso Cotizar, ≥1280px)**: breadcrumb + Cancelar en una fila, título
    22px, stepper de pastillas numeradas con conectores y "Incompleta", todo sin card y cerrado
    por un divisor. Se anula el `px-8` propio de la página en ese paso para llegar al gutter de 32px
    del mockup.
  - **Responsive**: la grilla de 7 columnas y las 2 columnas de Productos|Cliente rigen desde
    60rem de contenedor (medido: por debajo la cifra del Total final y "Solicitar excepción"
    se encimaban); entre 38 y 60rem las filas de la tabla pasan al reflow de dos líneas (con
    Recargo visible); por debajo de 38rem se conserva el reflow y la barra sticky de mobile.
    La línea de producto se apila por debajo de 78rem de contenedor.
  - **Decisiones de adaptación (no copia literal)**: (1) acento del wizard = oro del ERP y del
    cotizador = azul del mockup (`--cz-accent`; el stepper es del wizard completo y no debe
    cambiar de color entre pasos); (2) tipografía Inter (el mockup usa Manrope, que el ERP no
    carga — no se agregó dependencia); (3) "Datos de contacto libres" del mockup dibuja
    Teléfono/Email/Dirección con cliente seleccionado, pero `Cotizacion` sólo persiste nombre y
    teléfono libres y sólo aplican sin cliente de sistema: se conservan esos dos campos, visibles
    únicamente sin cliente; (4) el descuento por línea del mockup es un único campo con selector
    %/$: los dos `<input>` reales siguen en el DOM y alternar sólo decide cuál se ve (un descuento
    cargado en el otro modo no se pierde; queda un punto ámbar en su botón).
  - **Criterios previos superados por la referencia** (tests de contrato actualizados):
    "Simular" ya no se degrada a `.btn-soft` con simulación vigente; recargo 0% pasa de neutro a
    verde; Envío/Total a cobrar dejan de esconderse sin envío; la compactación del hero a 1080p
    de VENTA-COTIZACION-REWORK-03 rige sólo por debajo de 1280px (con la geometría del mockup la
    primera alternativa de pago queda bajo el pliegue a 1080p).

- COTIZACION-MOCKUP-02 (resto de las pantallas de Venta al formato del mockup), a pedido explícito
  del usuario ("readaptá el resto de las ventanas de venta para que se acoplen al nuevo formato").
  El mockup sólo dibuja el paso Cotizar; el resto se **deriva de su lenguaje visual** (no hay
  referencia por pantalla). Sin cambios de reglas de negocio, permisos, endpoints ni ids/`data-*`.
  - **Pendientes de MOCKUP-01 resueltos**: el drawer "Detalle del plan" salía a ancho completo
    porque `sm:w-105` no está en el Tailwind precompilado (ahora 420px desde 640px, superficies
    grafito) y los nombres de medio de pago que sólo difieren del canónico en mayúsculas/tildes
    ("tarjeta credito") muestran el canónico ("Tarjeta crédito"); cualquier otro nombre
    configurado se respeta.
  - **Wizard Create + Edit, los seis pasos** (`venta-page-wizard.css`): tokens `--venta-wizard-*`
    a la escala grafito; el hero del mockup (breadcrumb + acciones, título 22px, stepper con
    conectores, "Incompleta", divisor) deja de ser exclusivo de Cotizar y rige en todos los pasos
    y en Edit desde 1280px — el stepper no cambia de aspecto ni de ancho al navegar (el tope de
    1400px se libera para los seis pasos por el mismo motivo); cards de 16px/20px de aire sin
    sombra, títulos de 15px, chips neutros, campos de 40px con foco azul, resumen lateral
    grafito con CTA de 44px (oro del ERP), ficha de cliente neutra con "Cambiar" en azul (no rojo:
    no es destructivo). El número estático de cada card (1…5) no seguía al stepper (Cliente es el
    2 en Create; Revisión repetía el 5): se retira (`.vm-step-bubble`), el número real lo lleva el
    stepper. Filtros de Productos con `auto-fit` (Min/Max quedaban en ~50px a 1280–1440px).
  - **Details y pantallas auxiliares** (`venta-module.css`): tokens `--vm-*` a grafito, remap de
    utilitarios slate de Tailwind a la escala grafito (alcance: wizard, Details, Cancelar,
    Autorizar, Rechazar, Eliminar y el panel Facturar), cards/métricas/botones/badges de los
    componentes globales (`.card-erp-*`, `.btn-erp-*`, `.badge-erp-neutral`) pintados con las
    superficies del mockup **sólo dentro de estas pantallas**; el hero de Details adopta el mismo
    patrón (breadcrumb + Volver/Imprimir en la primera fila, título + estado, descripción, chips,
    KPI, divisor) desde 1280px con hooks `venta-hero-*`. Facturar carga ahora el partial de
    estilos del módulo.
  - **Index** (`ventas-index.css`): tokens y literales azulados a grafito; sin cambios de layout.
  - **Cierre de pendientes (segunda ronda)**: la tabla "Detalle de productos" de Details cortaba
    "Subtotal final" a 1440–1688px (región de 832px contra 896px de `--oc-scroll-min-width`). La
    columna lateral pasa a ancho casi fijo (`clamp(18rem, 20vw, 24rem)`, hook `venta-details-grid`),
    los importes no se parten en dos líneas, las celdas se compactan, el piso baja a 36rem y se
    anula la reserva de 10px de `scrollbar-gutter` del componente en esta tabla: entera de 1280 a
    1688px sin scroll; a 1024px conserva el scroll horizontal, ahora con su aviso visible también
    en desktop (antes `lg:hidden`). Los nombres de "Forma de pago" del wizard (Create y Edit)
    salían de la configuración global en minúscula ("credito personal"): `aplicarMediosGlobales
    AlSelector` (`venta-create.js`) conserva el nombre canónico que Razor ya renderiza por tipo de
    pago cuando el configurado sólo difiere en mayúsculas/tildes; un nombre realmente distinto
    ("debito", "medio digital") se respeta.
  - **Fuera de alcance**: `ComprobanteFactura` (documento imprimible, no una ventana de trabajo) y
    los componentes globales del ERP fuera de Venta (siguen con su paleta).
  - **Verificación**: capturas reales en 1688 (1440 de contenido), 1280, 1024, 768 y 390 de
    Create (seis pasos, con y sin Crédito personal), Edit, Details ×3 estados, Cancelar, Eliminar,
    Facturar e Index: 0 overflow horizontal, 0 errores de consola. E2E `venta-wizard-accessibility`
    (9 viewports), `venta-cotizar-step`, `cotizacion-simulador`, `cotizacion-continuar-wizard`
    en verde. `venta-pago-por-item` no es ejecutable: prueba el pago por ítem
    (`.btn-configurar-pago-item`, `#modal-pago-item`), que ya no existe en ninguna vista ni script
    (retirado en "Aislar pago por producto y restaurar pago general en ventas"); spec obsoleta,
    candidata a eliminarse. Tests C# de Venta/Cotización: 1481/1489, los 8 rojos son anteriores a
    esta tarea (los fragmentos que buscan tampoco están en HEAD): "Guardar cambios" de Edit,
    panel de diagnóstico y razones de autorización/justificación en Details.

## Dashboard / Index — foundation aplicada (header + tabs accesibles)

A partir de un pedido del usuario de adoptar como estándar visual ERP-wide una imagen de
referencia (sidebar oscuro + KPIs + filtros + tabla), se auditó Dashboard como candidato:
ya usa el sistema canónico compartido en su mayoría (`card-erp-metric` para el row de 4
KPIs, `card-erp-panel` para las secciones) — el único gap real contra `ERP-UI-STANDARD.md`
§4 era la ausencia de header de página. Se agregó `<h1>Dashboard</h1>` + subtítulo, sin
breadcrumb (Dashboard es la raíz de navegación — `Home/Index` redirige acá, un breadcrumb
de un solo nivel no aporta) ni acciones primarias nuevas (ya las cubre "Accesos rápidos"
del sidebar, sin duplicar autoridad). Validado en vivo con Playwright (instancia propia)
en 1440×900, 1280×720, 1024×720, 768×1024, 390×844 y 360×800, sin overflow horizontal en
ningún viewport, 0 errores de consola; build 0/0.

**Segunda pasada (misma sesión, auditoría de 4 capas contra `ERP-UI-STANDARD.md` con
gate previo al usuario):**

- *Header* (§4, bajo riesgo): el `<h1>`/subtítulo existente se envolvió en `.hero-erp`, el
  contenedor canónico que ya usan ~12 pantallas cerradas (referencia:
  `Views/AlertaStock/Index_tw.cshtml`) — las clases de texto ya coincidían, solo faltaba el
  contenedor boxed. Sin breadcrumb ni acciones nuevas, sin cambio de contenido.
- *Tabs "Vencidas"/"Próximas"* (§5/§11, antes solo `aria-pressed` sin semántica de tabs):
  se llevó al patrón ARIA completo tomando como referencia la implementación ya resuelta en
  `Views/Venta/Index_tw.cshtml` / `wwwroot/js/venta-index.js` (antes `venta-index-rework.js`, unificado el 2026-10-06) — contenedor
  `role="tablist"` con `aria-label`, botones `role="tab"` + `aria-selected` +
  `aria-controls` apuntando al `<tbody>` correspondiente, los `<tbody id="tbodyVencidas"/
  "tbodyProximas">` pasan a `role="tabpanel"` + `aria-labelledby`, roving `tabindex`
  (0 en la tab activa, -1 en la inactiva) y navegación por teclado
  (`ArrowLeft`/`ArrowRight` circular, `Home`, `End`) agregada en `wwwroot/js/dashboard-index.js`.
  Mismo contenido, misma lógica de datos y mismo click-handler conceptual — solo se
  reemplazó `aria-pressed` por `aria-selected` y se sumó el manejo de teclado; sin cambios
  visuales.
- *Fuera de alcance, documentado como hallazgo transversal, no corregido*: los wrappers
  `data-oc-scroll-region` de las tablas (Dashboard y otras pantallas) no tienen
  `role="region"` + `aria-label` propio (exigido por §6) — verificado que esto también
  falta en pantallas ya cerradas como `AlertaStock/Index_tw.cshtml`, por lo que es un gap
  del patrón compartido `horizontal-scroll-affordance`, no algo propio de Dashboard;
  corregirlo solo acá generaría inconsistencia con el resto del ERP. Candidato a una tarea
  aparte sobre el patrón compartido.

Validado en vivo con Playwright (instancia propia, puerto aislado): los 6 viewports
(1440/1280/1024/768/390/360) sin overflow horizontal; QA de teclado específico sobre las
tabs (foco inicial, `ArrowRight` mueve foco y activa el panel, `Home`/`End` van al primer/
último tab) confirmado vía inspección de `aria-selected`/`tabIndex`/panel oculto en cada
paso; 0 errores/warnings de consola en toda la sesión; build 0 warnings/0 errores;
57/57 tests de `LayoutUiContractTests` (no hay contrato UI dedicado a `Dashboard/Index`
todavía). Resto de la pantalla (contenido de la tabla de cobranzas, alertas de stock,
productos destacados, sidebar de accesos/notas/actividad) sigue sin auditoría de 4 capas
completa — no se marca "✅ Cerrado". Sin commit, sin push (pendiente autorización).

### Dashboard / Index — `/ui-module dashboard` (2026-09-24, sin commit)

Pipeline completo (ux-heuristics + Impeccable critique/polish + `modulo-ui-refactor`) sobre el
WIP previo del working tree (header con estado del día, estados vacíos, KPIs con container
queries), sin revertirlo. Impeccable critique corrió en modo degradado (un solo contexto).

- *Flujo/UX:* "Accesos rápidos", "Reponer", "Ver crédito" y "Ver catálogo" ahora respetan los
  permisos del destino (`ventas.create`, `clientes.create`, `reportes.view`, `productos.view`,
  `caja.view`, `creditos.view`, `ordenescompra.create`); antes llevaban a un 403. Bug del
  vacío de "Próximas" (evaluaba `cuotasVencidas.Count`) corregido. Las tabs muestran su
  contador (se quitó el texto "N vencidas · M próximas" duplicado) y una nota "Mostrando las 5
  más antiguas de N" + "Ver créditos" avisa que la lista está acotada. Notas rápidas aclaran
  "Solo en este navegador" (localStorage).
- *Visual:* el `<h1>` queda `sr-only` (la barra global ya muestra el título, §4); se eliminó
  el panel dentro de panel (`.dashboard-table-wrap`) y la franja vacía del hint; sin
  encabezados de tabla sobre un estado vacío; pill de stock sin salto de línea.
- *Responsive:* la columna lateral pasó de ≥1024 a ≥1280px (a 1024 dejaba ~320px de contenido y
  recortaba KPIs/tabs/botones — el chequeo de overflow no lo detectaba); KPIs por container
  query (1/2/4 columnas según el ancho real); en teléfono los KPIs son filas compactas
  (~296px en vez de ~500px); accesos 3×2 entre 640 y 1279px.
- *A11y:* regiones de scroll con `role="region"` + `aria-label`.
- *Validado en vivo* (Playwright, app propia en :18787) a 1920/1440/1280/1024/768/390/360: sin
  overflow, sin recortes, 0 errores/requests fallidos; tabs con mouse y teclado. Build 0 errores.
- *Sin verificar:* la BD dev no tiene cuotas, así que el estado con filas (tabla llena, nota de
  truncado renderizada por servidor, "Ver crédito") no se vio real; el toggle JS de la nota se
  probó con markup simulado. Tampoco se probó con un rol de permisos restringidos.
- *Deuda documentada:* Accesos rápidos queda al final en mobile (reordenar por CSS rompería el
  orden de foco; el menú cubre las rutas); el chip de sección (COBRANZAS/INVENTARIO/DESTACADOS)
  es identidad transversal (25 vistas), no se tocó; el gating de "Ver alertas" conserva su
  lógica previa (`cotizaciones.view`, distinta de `productos.view` del Catálogo).

### Saneamiento pre-PR (2026-09-24, rama `saneamiento-cambios-pendientes-20260924`)

Re-validación con datos reales en un clon de la LocalDB (`_qa`, con un crédito de 12 cuotas y una
venta pendiente de autorización sembrados solo en el clon) y Chrome/Playwright propio, a
1440/1366/1024/768/390/360. Impeccable `critique` corrió con dos sub-agentes aislados (A: diseño,
B: detector + navegador) y luego `polish`; el detector devolvió 0 hallazgos sobre Dashboard y Venta.

- *Corregido (contratos descubiertos):*
  - Dashboard: la tabla "Cuotas por cobrar" (mín. 47,25 rem) recortaba la columna Acciones a 1440px
    con sidebar; ahora 40 rem con `px-4`. El DNI ya no viaja incrustado en `ClienteNombre`
    (`CuotaVencidaDto`/`CuotaProximaVencerDto.ClienteDocumento`), misma causa raíz que H11.
  - Venta wizard, mobile: la regla que oculta las descripciones del encabezado de paso
    (`.venta-section > .mb-6.flex p`) también alcanzaba al dropdown del buscador de productos y
    ocultaba nombre/código/descripción (`display:none`); ahora se limita a `.mb-6.flex.items-start`
    (test de contrato en `VentaCreateUiContractTests`).
  - Venta/Details, Historial: `size-4.5` y `before:left-2.25` no existen en el Tailwind
    precompilado (punto de 4px y línea sobre el texto); pasan a `.venta-timeline` en `venta-module.css`.
  - Venta/Index: las acciones de la tabla se alinean al inicio (2 vs 3 acciones desalineaban el primer ícono).
  - Etiquetas accesibles en los buscadores del cotizador y en Observaciones del wizard.
- *Validado:* Dashboard (KPIs, tabs Vencidas/Próximas con mouse y teclado, stock bajo KPI=tabla,
  accesos, notas, actividad); Venta Index/Details (cotización y confirmada)/Create hasta el paso
  Revisión con el CTA "Crear venta"/Edit/Facturar/Cancelar/Autorizar/Rechazar (hasta el envío del
  formulario, sin ejecutar acciones destructivas); panel de filtros compartido en OrdenCompra y
  Caja/Historial (mouse, Enter, Espacio; Escape no está implementado); smoke de paleta en Caja,
  Crédito, Catálogo, Cliente, Orden de Compra, MercadoLibre. 0 errores de consola / requests fallidos.
- *NO validado:* Dashboard con un rol de permisos restringidos; Details de una venta Facturada con
  crédito; Delete de Venta (destructivo); Login/Identity con sesión cerrada solo se capturó.
- *Deuda conocida (no introducida por esta rama):* contraste de textos `text-slate-500` pequeños
  (~3,3:1) por el mapeo de paleta; tap targets <44px en `btn-xs` de tarjetas mobile de Venta/Index;
  el POST de "Autorizar" sin motivo muestra el error antes de que la persona escriba nada;
  `Credito/Index` tiene el título alineado a la derecha (`.credito-index-head {justify-content:flex-end}`);
  los `h1` del layout ("TheBuryProject") coexisten con el título de página.

### Dashboard / Index — cierre de módulo `/ui-module dashboard` (2026-09-24, sin commit)

Pipeline completo sobre clon de la LocalDB (`_qa`, crédito de 12 cuotas sembrado solo en el clon) y
Chrome/Playwright propio; roles admin, contador y repositor. Impeccable `critique` con dos
sub-agentes aislados (A diseño 25/40, B detector: 0 hallazgos) y `polish`.

- *Corregido:* a 1440px el importe de la cuota se partía en "$ / 10.000,00" y las filas medían ~112px;
  a 1280px la tabla recortaba Acciones. La columna Estado se fusionó en Vencimiento (Vencidas:
  "Hace N d" con "Vencida" para lectores de pantalla; Próximas: fecha + "Por vencer/Programado"),
  celdas `px-3 py-3`, importe y nº de crédito sin salto (filas ~65px, sin scroll horizontal a 1280).
- *Permisos:* la columna Acciones ya no se dibuja si el rol no tiene ninguna acción; en Vencidas, sin
  `cobranzas.payinstallment` pero con `creditos.view`, se ofrece "Ver crédito". "Ver créditos" con área táctil ≥40px.
- *Validado:* 1440/1280/1024/768/390/360 (sin overflow, 0 errores de consola), tabs con mouse y teclado,
  estado vacío/lleno, roles admin/contador/repositor, 488/488 tests de Dashboard/UiContract.
- *Cierre de pendientes (2026-09-25, por pedido del usuario):* cada bloque financiero exige el permiso de su
  módulo (Ventas del mes y actividad de ventas → `ventas.view`; Cobranza, Monto vencido, "Cuotas por cobrar"
  y estado de cuotas → `creditos.view`; actividad de clientes → `clientes.view`); Repositor ya no ve montos ni
  datos de clientes. KPIs con `auto-fit` (los visibles reparten el ancho) y el de cuotas vencidas encabeza la fila;
  columna Acciones de "Alertas de stock" solo con `ordenescompra.create`; notas más bajas; `h1` de marca del
  layout → `<p>` (un único `h1` por página); DNI/ID sin salto a 1280px sin scroll. Gating solo de vista: el
  servicio sigue calculando todo (el gate del controller sigue siendo `dashboard.view`).
- *Deuda menor restante:* ninguna conocida del módulo.

## GLOB-03B — Confirmaciones unificadas (2026-12-10)

- Cliente, garante, Seguridad, Proveedor, documentos de cliente, Cotización, Mercado Libre y Orden de
  compra usan el diálogo global; ningún `form.submit()` tras confirmar en esos flujos y ningún camino
  ejecuta sin preguntar cuando falta el confirmador.
- Rojo solo para acciones destructivas o irreversibles (decisión del propietario).
- `data-prevent-double-submit` en los envíos que mueven stock o dinero tocados.
- Pendiente: `InvUI.confirmar` (sin converger), acuerdos de Mora sin confirmación y formularios de
  Orden de compra sin anti doble envío. Los dos últimos se resolvieron en GLOB-04.

## GLOB-04 — helpers, anti doble envío, Mora y QA visual (2026-12-10)

Rama `integracion/glob04a` sobre `21b62a85`. Sin migraciones ni cambios de backend.

- **GLOB-04A:** teclado compartido para pestañas (`data-tabs-teclado`) en Créditos, Conciliación de caja y Plantillas de
  contrato. Validado en la app a 1440 y 390. No se tocaron moneda ni escape de HTML.
- **Órdenes de compra:** anti doble envío en recepción, cambio de estado, avance desde el listado y eliminación
  (alta y edición ya lo tenían). El botón externo «Confirmar recepción» también queda bloqueado y ahora se ve
  bloqueado (`[data-submit-locked]` en `shared-components.css`). Validado en la app a 390 con respuesta demorada
  4 s: cambio de estado, avance desde el listado y recepción envían un solo POST; el stock ingresa una sola vez.
- **Mora/FichaCliente:** confirmación global al cancelar o marcar incumplido un acuerdo y al registrar su pago, con anti
  doble envío en el pago. Validado a 1440 y 390 con datos sintéticos, incluida la cancelación real de un acuerdo activo
  y un pago con respuesta demorada (un solo movimiento de caja).
- **Cliente/Details** (reabierta para este alcance): email largo y acciones de documentos ya no se superponen.
- **Venta/Index** (reabierta para este alcance): retirada la máscara fija de pestañas; queda el aviso de scroll compartido.
- **Confirmaciones GLOB-03A/03B:** recorridas en laboratorio con CSP Enforce (40 casos a 1440, 26 también a 390).
  NO VALIDADAS: respuestas y publicación reales de Mercado Libre.

Pendientes: «Desvincular» de Mercado Libre > Publicaciones no hace nada (formularios anidados en
`Views/MercadoLibre1/Listings.cshtml`, anterior a GLOB); `OrdenCompraController.DeleteConfirmed` informa éxito aunque
`DeleteAsync` devuelva `false`; texto mal codificado en «Mercadería recepcionada»; `InvUI.confirmar` sin converger.
Decisiones del propietario: tono del registro de pago de acuerdo, confirmación al activar un acuerdo y si la ficha debe
mostrar el total con recargo.

## GLOB-05 — validación global y preparación modular (2026-12-10)

Rama `task/glob05-coord` sobre `a4035a64`. Sin migraciones ni cambios de reglas, moneda o workflows.

- **Escape en atributos:** `textContent` → `innerHTML` no escapa comillas. Un nombre como `Monitor 24" LED` se
  truncaba en Orden de compra (también en el campo enviado), en las características del producto y en el selector de
  productos de Proveedor. Se agregó `TheBury.escapeHtml` y lo usan los tres. Regresión en `e2e-js` (harness: 132).
- **Mercado Libre > Publicaciones:** retirados los formularios anidados; «Vincular» y «Desvincular» funcionan
  también en la primera fila. Datos simulados; sin cuentas reales.
- **Órdenes de compra:** eliminar una orden inexistente o ya eliminada informa error; corregido el texto mal
  codificado de `OrdenCompraController`.
- Validado en la app (base nueva, CSP Enforce): nombres con comillas en alta de orden y en el modal de producto
  (1440 y 390, sin errores de consola) y mensaje de error al eliminar dos veces (1440).
- Antes de integrar, en Chromium, Firefox y WebKit (1440, base nueva): selector de Proveedor, alta de orden, éxito y
  error al eliminar, y formularios de Publicaciones, con los datos enviados comprobados. Observado, sin corregir: si el
  buscador del selector queda en el borde inferior del panel, la lista se abre fuera de la ventana (visto en WebKit;
  el posicionamiento no cambió en esta tanda). Queda para la intervención de Proveedor.
- **Barrido de las 297 vistas:** sin otros formularios anidados ni handlers inline.
- **Formato de moneda:** el canónico es `TheBury.formatCurrency` (ARS, 2 decimales). Las variantes locales difieren
  en decimales o símbolo; se consolidan por módulo y solo si la salida es idéntica. Nada cambia globalmente.

Deuda global (se resuelve por módulo, ver [UI-MODULAR-PLAN](../UI-MODULAR-PLAN.md)): 214 de 272 formularios POST sin
`data-prevent-double-submit` (no todos mueven dinero o stock; algunos tienen guarda propia); modales `role="dialog"`
manuales; `InvUI.confirmar` sin converger; scripts y estilos inline; textos mal codificados fuera de Órdenes de compra
(validación de archivos, y mensajes de Producto, Categoría, Marca, Devolución, documentos y stock). Sin validar:
respuestas y publicación reales de Mercado Libre. Mora espera decisiones del propietario.

**Cierre de la etapa global:** (1) tanda GLOB-05 en `main` con CI verde; (2) sin defectos globales reproducibles
abiertos; (3) cada duplicación del registro §6 con canónico o intervención asignada. Después, lo compartido se cambia
solo cuando una intervención modular lo necesita.

## Primera tanda modular — I-1, I-2, I-3 (2026-12-10)

Rama `task/modular1-coord` sobre `23ca48ff`, integrada a `main` en una única PR. Sin migraciones ni cambios de reglas o
permisos. El único
cambio de backend es la corrección de integridad de archivos de documentos de cliente (autorizada el 2026-12-11).
Validación conjunta tras la segunda ronda: harness JS 169/169; .NET focalizadas 1467 correctas / 0 fallos / 24 omitidas
(filtro distinto del de la primera ronda: Devolución, CxP, DocumentoCliente, NotaCredito, Csp, Contract); E2E de CxP
22/22 sobre la app integrada; 11 pantallas en Chromium, Firefox y WebKit de 1440 a 390 sin desborde ni errores de
consola (CSP Enforce, datos sintéticos); `css:check` y `git diff --check` correctos; Codex adversarial sobre el delta
sin hallazgos (revisión estática).

| Módulo | Estado | Segunda ronda | Pendiente / NO VALIDADO |
|---|---|---|---|
| Devoluciones: `Detalles`, `NotasCredito` | Integrado | En revisión, ventas a crédito/CC, NC vencida/parcial/agotada, vacíos, roles, escenario D-05 de Completar. Corregido: NC vencida figuraba disponible; reembolso sin caja anunciaba egreso | Datos de crédito forzados por SQL |
| Cuentas por pagar: vistas secundarias | Integrado | «Saldo» limitado a lo disponible; sin formulario cuando no hay saldo; permisos, anulados y vacíos | NC anulada por URL; 1280/1024/768 en estados nuevos |
| Documentos de cliente | Integrado | Sin scroll horizontal en vista plana ni diálogo por cliente; Escape en WebKit era el `<select>` enfocado, no la confirmación apilada. Corregida la pérdida de archivos (ver abajo) | Safari real; arrastre desde el sistema; permisos del Vendedor (decisión del propietario) |

Usabilidad (Nielsen /40, Assessment A de `impeccable critique`, un evaluador aislado por módulo; Assessment B fue solo el
detector): Devoluciones 27 → 26, CxP 24 → 23, Documentos 22 → 24. El «antes» se midió sobre la primera pasada de cada
módulo, no sobre `main`. Una sola corrida por medición: diferencias de 1–2 puntos no son concluyentes.

**Verificación previa a integrar (2026-12-11).** Codex adversarial sobre el diff consolidado (`7aab7490`): aprobado, sin
hallazgos materiales (revisión estática). D-05 en Chromium con CSP Enforce sobre un stack Docker nuevo: 12/12, 0
violaciones; incluye el contrato de crédito (generar, PDF, confirmar), que antes no llegaba a ejecutarse porque la
preparación no dejaba al cliente apto ni configuraba punitorios, y el rechazo de facturación pasó al Repositor (el Cajero
factura desde la fase 4.9). Diagnóstico de archivos probado sobre un volumen Docker con datos sintéticos (sano, alterado y
listado con error). La prueba de borrado fallido ahora provoca el fallo también en Linux (14/14 en contenedor sin
privilegios; como root se omite de forma visible).

**Integridad de archivos de documentos (2026-12-11).** Dos cargas del mismo cliente y tipo en el mismo segundo
compartían archivo (nombre al segundo + `FileMode.Create`). Ahora: nombre con GUID y `FileMode.CreateNew`; una baja o
reemplazo no borra un archivo que use otro documento activo; una carga fallida no deja archivo ni cambios pendientes; un
borrado fallido tras guardar se registra y no convierte la operación en error. Validado: pruebas de integración
(`DocumentoClienteIntegridadArchivosTests`), .NET Documento/Cliente/Upload/Seguridad/Permiso/Contract/Csp 2569 correctas /
0 fallos / 18 omitidas, y 8 cargas simultáneas por HTTP contra SQL Server local con datos sintéticos. **No recupera
archivos ya perdidos:** diagnóstico de solo lectura en `docs/documentos-cliente-diagnostico.md` (no ejecutado en
instalaciones reales).

Defectos confirmados sin corregir:
- El rol Vendedor verifica, rechaza y elimina documentos (`clientes.update` equivale a `edit`).
- Fechas de Devolución (devolución, aprobación, emisión y vencimiento de NC) se muestran en UTC; la fiscal externa es
  fecha comercial. Existe `Reloj.UtcAComercial`.
- CxP `Detalle` no lista anticipos aplicados y ofrece «Anular comprobante» que el servidor rechaza.
- `tailwind-input.css` redeclara `sm:grid-cols-2` y anula `lg:grid-cols-3/5` y `xl:grid-cols-3..6` (queda en 2
  columnas): `Reporte/*`, `DiferenciasCambio`, diálogos de Producto, `Venta/Confirmacion` y `Venta/Details`.
- `.input-erp` recorta `textarea`; `Cuentas por pagar/Index` recorta 21px el saldo a 390. (Corregido en el backlog
  residual: DEF-05 en la ficha de Mora y DEF-06.)

Observaciones de usabilidad abiertas (evaluadores, sin tratar): CxP `Pagar` no traslada lo imputado al monto; Documentos
sin vista previa en `Details` y «Rechazar» solo allí; Devolución con formularios opcionales siempre abiertos. (Devolución: corregido, DEF-10.)

## Backlog transversal

**P2 — horizontal-scroll-affordance: resuelto (2026-12-10)**

El final del desplazamiento era inalcanzable en Chromium: `scrollbar-gutter: stable` descontaba
de `clientWidth` un canal que no reduce el recorrido real. Corregido en el helper compartido.
La máscara fija de las pestañas de `Venta/Index` por debajo de 1024 px se retiró en GLOB-04.

## Venta + Cotización / Envío a domicilio — cerrado (serie ENVIO-ML)

Extensión aditiva sobre las 5 pantallas ya cerradas de la tabla (Venta Index/Create/Edit/
Details, Cotización Simular): no se rediseñó nada existente, se agregó el concepto de
envío que antes no existía en el módulo de Venta (solo existía para MercadoLibre, dominio
no reutilizable).

- Modelo: `VentaEnvio` 1:1 con `Venta` (mismo patrón que `DatosCheque`), 7 estados
  (Pendiente→Preparando→Despachado→EnCamino→Entregado, +Fallido/Cancelado) con máquina de
  transición fail-closed en `VentaEnvioService`. El costo de envío es puramente
  informativo — no toca Total/IVA/caja/crédito/factura.
- Simular (`_CotizadorForm.cshtml`): checkbox "Esta venta tiene envío a domicilio". Al
  guardar y convertir a venta, si estaba tildado se crea el `VentaEnvio` Pendiente
  precargado con el domicilio del cliente.
- Wizard (`Create`/`Edit`): paso "Envío" siempre visible entre Pago y Revisión (a
  diferencia de Crédito, que se oculta condicionalmente), con checkbox interno que
  muestra/oculta el formulario de datos de entrega y botón "Usar domicilio del cliente".
- Details: card "Envío" + acción "Actualizar Estado de Envío" (modal con `<select>` que
  solo ofrece las transiciones válidas desde el estado actual).
- Index: quinto tab "Envíos pendientes" con badge de conteo, derivado en memoria del
  conjunto ya filtrado (mismo patrón que "Cotizaciones y presupuestos"/"Devoluciones"),
  sin acción de controller nueva.

**Validación (4 capas):**

- *Técnica*: `dotnet build` 0 warnings/0 errores; suite completa 4798 tests, 0 regresiones
  propias (10 rojos preexistentes sin relación); tests nuevos dedicados
  (`VentaEnvioServiceTests` sobre la máquina de estados y "no toca totales",
  `VentaEnvioUiContractTests` sobre los hooks DOM/JS, casos en
  `CotizacionConversionServiceTests`).
- *Visual y flujo UX*: recorrido real end-to-end contra una instancia propia recién
  compilada (build aislado, sin tocar la app del usuario) — Simular con envío → Guardar
  (convierte directo a `Venta/Edit`) → paso Envío prellenado con destinatario/domicilio/
  teléfono del cliente → Details muestra la card y el botón de acción → modal cambia el
  estado (Pendiente→Preparando) → aparece en "Envíos pendientes" del Index → al pasar a un
  estado terminal (Cancelado) desaparece de esa lista. Sin errores de consola nuevos.
- *Estados reales*: verificado sobre una venta real creada en el flujo (no datos
  mockeados), con el `<select>` del modal ofreciendo únicamente las transiciones válidas
  para cada estado real de la fila.
- *Responsive*: barrido en los 7 viewports de la matriz mínima (1440×900, 1280×720,
  1024×720, 900×720, 768×1024, 390×844, 360×800) sobre las 3 pantallas nuevas/tocadas
  (wizard paso Envío, Details, Index tab Envíos pendientes) — sin overflow horizontal de
  página en ninguno. La barra de tabs del wizard y del Index reutiliza el scroll
  horizontal de pills ya existente en el resto de la app (no es una regresión de esta
  serie).

`EstadoVenta` no se sincroniza automáticamente con el estado del envío (decisión
deliberada: son dos máquinas de estado independientes; queda como posible extensión
futura a validar con el usuario, no como pendiente de esta serie).

### Envío cobrable: Total a cobrar ≠ Total facturable (VENTA-ENVIO-TOTAL-01)

Reemplaza la decisión "el costo de envío es sólo informativo" de esta serie: el importe de
envío (`VentaEnvio.CostoEnvio`, campo único, sin duplicar) es un concepto **separado** que el
cliente paga. `Venta.Total` sigue siendo el total de productos; el envío no entra en IVA,
precio unitario, recargos del medio de pago, crédito ni comprobante. Fórmula única en backend
(`Helpers/VentaMontos`): `TotalACobrar = Total + ImporteEnvio`; `TotalFacturable = Total`
(el envío no está en ningún cálculo fiscal del sistema — sin línea, alícuota ni configuración —
y no se cambió sin evidencia; la diferencia queda explícita en UI).

- Cotizador (`Simular`): la franja de totales pasa a Subtotal · Descuento · Total productos ·
  Envío · **TOTAL A COBRAR** cuando hay envío guardado (sin envío queda idéntica); el resumen de
  la opción elegida y el modal de "Confirmar Mi Venta" separan Productos / Envío / Total a
  cobrar; el importe viaja con la cotización (`Cotizacion.CostoEnvio`, migración
  `AddCotizacionCostoEnvio`) y sobrevive a "Pasar a venta". Cotización/Detalles muestra Envío y
  Total a cobrar.
- Wizard (`Create`/`Edit`): paso Envío sin "informativo"; Revisión muestra Total productos /
  Envío / **Total a cobrar** (dominante) y la barra sticky mobile dice "A cobrar"; Crédito
  Personal aclara que el envío no se financia.
- `Venta/Details`: el resumen superior separa Productos / Envío / Total a cobrar; la card Envío
  dice "Costo de envío"; la card Facturación explica que el comprobante no incluye el envío.
- Facturar (modal de Details, página `Facturar_tw` y partial compartido con el Cotizador):
  bloque "Resumen comercial" (Productos · Envío · Total a cobrar) por encima del comprobante.
- Caja: `ConfirmarVentaAsync` registra **un** ingreso por `TotalACobrar` (la reversión por
  cancelación espeja ese ingreso e incluye el envío); Ventas del turno muestra Productos y
  Envío dentro de la celda Total; Vendido/Cobrado/Pendiente/Caja esperada usan lo realmente
  cobrado. Crédito Personal/Cuenta corriente: sin cambios (el envío no se financia; queda como
  pendiente de cobro explícito).

**Validación (4 capas):** *Técnica*: tests nuevos `VentaEnvioTotalACobrarTests` (fórmula,
persistencia tras recargar, Caja Efectivo/Transferencia/Tarjeta/MP, pago parcial, sin envío, envío
cero, crédito personal, cancelación, guard de edición), casos de Cotización/Conversión/Confirmar y
contrato UI. *Visual y flujo UX*: recorrido real Cotizador → Confirmar Mi Venta → Details → Caja →
Facturar, más Cotizador → wizard (Revisión) con instancia propia. *Estados reales*: venta
confirmada real ($180.758,90 + $1.000,00 → Caja +$181.758,90) y venta legacy con envío
"informativo" que ahora figura con $1.000,00 pendiente. *Responsive*: 7 viewports (1920×1080 a
360×800) × Cotizador, Revisión, Details, Caja Resumen/Ventas y modal Facturar, 0 overflow.

### Envíos (Ciudad/Rural) y armados (N.º 1–6) con precio global (VENTA-SERVICIOS-01)

**Reemplaza** la regla de VENTA-ENVIO-TOTAL-01 para las ventas nuevas: envío y armados ahora forman
parte de `Venta.Total` (y, por eso, reciben el recargo del medio de pago, se facturan y entran al
crédito). Todo opcional, precios fijos administrados en **Configuración de pagos → Envíos y armados**
(`ServiciosVenta/Index`, permisos `configuracion:view/update`, tabla `ServiciosVentaPrecios`, 8 servicios
sin fila = precio 0). La venta congela un snapshot del precio (`VentaEnvio.CostoEnvio`,
`VentaDetalle.ArmadoPrecioUnitario`); el precio que llegue del cliente se ignora.

- Wizard: paso Productos con select "Armado" por línea (Sin armado · Caja cerrada · N.º 1–6; 5 y 6
  domiciliarios; se cobra por unidad y muestra `cant × precio`); paso Envío con select "Tipo de envío"
  (reemplaza al costo libre); Revisión y Details desglosan Productos / Armados (con cantidades) / Envío /
  Recargo por forma de pago / Total. El preview (`CalcularTotalesVenta`) devuelve `totalProductos`,
  `totalArmados`, `importeEnvio` y el recargo del plan se calcula sobre el conjunto.
- Comprobante/Facturar: armados y envío salen como líneas propias y en el resumen de alícuotas
  (alícuota general del sistema); `Factura.Total` = `Venta.Total`.
- Compatibilidad: envíos previos (`IncluidoEnTotal = false`) se siguen cobrando aparte (`TotalACobrar`)
  y sus pantallas no cambian; al editarlos hay que elegir un tipo de envío.
- Fix incluido: `recalcularTotales` ignora respuestas desactualizadas (carrera al cargar Edit).
- **Cotizador (mismo lote, segunda parte):** el Simular usa los mismos precios globales. Select "Armado"
  por línea de producto; el modal de envío reemplaza "Costo de envío" por "Tipo de envío" (Ciudad/Rural,
  con su precio); la franja de totales suma **Armados** y `Total a cobrar` = `totalBase`, que ya incluye
  armados + envío, así que **el recargo del plan los alcanza** (igual que Venta). `CotizacionPagoCalculator`
  resuelve los precios server-side (`TotalProductos/TotalArmados/ImporteEnvio` en el resultado);
  `Cotizacion` guarda `TipoEnvio`, `ImporteArmados`, `EnvioIncluidoEnTotal` (false = cotización anterior,
  envío aparte) y `CotizacionDetalle` el snapshot del armado. "Pasar a venta" crea la Venta con armados por
  línea y `VentaEnvio` (`TipoEnvio`, `IncluidoEnTotal = true`), `Venta.Total` con servicios; Detalles y PDF de
  la cotización muestran Armados/Envío. Migración `AddServiciosCotizacion`.
- **Edit de una venta con tarjeta:** ahora rehidrata tarjeta y plan guardados (el servidor emite la tarjeta
  elegida y el `hdn` del plan; `venta-create.js` recuerda el plan y lo reaplica cuando se dibujan los
  planes), por lo que el preview del wizard coincide con el total guardado (antes omitía el recargo).

**Validación:** 17 tests nuevos (`VentaServiciosEnvioArmadoTests`) + contrato UI; QA real con instancia
propia sobre clon de la base (admin de precios, Create con armado + envío + tarjeta 3 cuotas, Details,
Edit, confirmar → Caja, facturar → comprobante) en 1440/1280/1024/768/390/360 sin overflow.
Cotizador validado en vivo sobre otro clon: armado N.º 3 + envío Rural → total base 270.060 (256.060 + 5.000 +
9.000), guardado, Detalles, "Pasar a venta" → Venta con total 270.060 y Edit hidratado (armado y tipo de
envío), 1440 y 390 sin overflow; Edit de venta con tarjeta 3 cuotas → recargo 52.212, total 574.332 igual al
guardado. `impeccable critique` ejecutado (dual-agent, 24/40; snapshot en `.impeccable/critique/`) y sus P1/P2
aplicados: envío del Cotizador pasa a una fila visible bajo el carrito (antes dentro de "Condiciones"), el aviso
del topbar se oculta con un modal abierto y "Crédito personal…" lleva tildes, select de Armado alineado a la
izquierda con "sin costo" en vez de "$0" y "Caja cerrada · entrega sin armar" (Cotizador y wizard), Revisión con
un solo libro (Productos/Armados/Envío/Recargo/Total) y "Detalle de IVA" plegado cuando hay servicios. QA en vivo
1440/390 sin overflow. Falta `impeccable polish` formal (lo lanza el usuario): estado REQUIERE AJUSTE solo por eso.

## Cliente / Nuevo cliente (drawer Create) — cerrado

Alcance estrictamente acotado al drawer de alta (`data-cliente-wizard="create"`, dentro
de `_ClienteModal.cshtml` dentro de `Cliente/Index_tw.cshtml`). Implementado en 3 lotes
(navegación real → UX contextual → responsive y acabado final), auditado y autorizado
por el usuario entre cada lote. No tocado: drawer Edit (sigue con su comportamiento
legacy de formulario con tabs, sin progresión ni bloqueo de pasos), `/Cliente/Create`
página completa (`Create_tw.cshtml`), `/Cliente/Edit/{id}` página completa
(`Edit_tw.cshtml`), reglas de negocio, modelos, validadores, permisos.

Resumen no cronológico de lo que quedó implementado:

- wizard real de 5 pasos navegables — Personales, Cónyuge, Contacto, Laboral,
  Crédito — con progresión, `Anterior`/`Siguiente` y `Crear cliente` disponible
  únicamente en el paso final (nunca se envía el form desde un paso intermedio);
- Cónyuge condicional: se marca "No aplica" (estado propio `skip`, no reutiliza
  pending/complete/error) según el Estado civil elegido en Personales, en vez de
  forzar completarlo siempre;
- Referencias queda fuera del flujo navegable de 5 pasos (no es un paso del wizard,
  texto técnico limpiado);
- validación por paso: `Siguiente` no avanza con campos obligatorios del paso actual
  incompletos, reutilizando las reglas `[Required]` del ViewModel (`asp-validation-for`
  junto con `_ValidationScriptsPartial`) en vez de duplicarlas a mano en JS; el primer
  campo con error recibe foco y `scrollIntoView`;
- estados de paso claramente distinguibles vía `data-step-state`: `pending`, `current`,
  `complete`, `error`, `skip` (Cónyuge no aplicable) — cada uno con su propio color de
  ícono/texto, sin reutilizar el semáforo de otro estado para significar algo distinto;
- bloqueo de pasos futuros inválidos: solo se puede saltar por click directo a un paso
  ya alcanzado/permitido, nunca a uno posterior sin completar los anteriores;
- resumen lateral dinámico (desktop: columna lateral; tablet/mobile: se apila debajo del
  formulario vía el mismo breakpoint `lg:` de Tailwind que ya gobierna el grid, sin
  breakpoint nuevo) — iniciales, nombre, documento, contacto (oculto por completo si no
  hay teléfono ni email cargados, sin fila vacía), estado, aptitud, límite; sin datos
  ficticios ni duplicados;
- accesibilidad: `aria-current="step"` en el tab activo, `aria-invalid`/
  `aria-describedby` en campos con error, anuncio de "Paso X de 5" vía `aria-live`,
  navegación con teclado completa, foco visible; el texto de cada tab vive en un
  `<span class="tab-label">` propio para poder ocultarlo visualmente sin sacarlo del
  árbol de accesibilidad (ver punto de mobile abajo);
- barra de pasos sin truncar nombres ("Crédito" completo) en desktop/tablet; el tab
  activo se mantiene visible dentro de la barra horizontalmente scrolleable vía
  `scrollIntoView({ block: 'nearest', inline: 'nearest' })` en cada cambio de paso —
  antes, en anchos como 1024px, "Crédito" podía quedar totalmente fuera de vista sin
  aviso al llegar al último paso con `Siguiente`;
- mobile (≤640px): se suma un stepper compacto ("Paso X de 5" + ícono/nombre del paso
  actual + barra de progreso) **arriba** de la barra de 5 tabs, en vez de comprimir el
  texto hasta cortar palabras a la mitad. La barra de tabs no se oculta ni se reemplaza:
  su texto pasa a `sr-only` (mismo patrón ya usado en `cliente-module.css`, no
  `display:none`) y los tabs quedan ícono-only, pero siguen siendo del mismo tamaño y
  totalmente clickeables — "abrir manualmente un paso permitido" con un click directo
  en un tab funciona igual que en desktop. Decisión explícita: el mockup original del
  usuario sugería reemplazar la barra por completo; se corrigió a este diseño aditivo
  porque la sustitución total rompía 2 tests ya existentes que protegen esa capacidad;
- footer con las 3 combinaciones de botones según la posición del paso (inicial:
  `Cancelar` + `Siguiente`; intermedio: `Anterior` + `Siguiente`; último: `Anterior` +
  `Crear cliente`), sin `Cancelar` duplicado, targets táctiles adecuados en mobile;
- scroll: header fijo, contenido central scrolleable, footer fijo — sin doble scrollbar,
  sin inputs ocultos tras el footer;
- validado en los 7 viewports de la matriz mínima (1920/1440/1280/1024/768/390/360 —
  vía los 7 proyectos configurados en `playwright.config.js`): sin overflow horizontal
  inesperado, sin pasos truncados, footer usable, resumen bien posicionado en cada
  banda, navegación `Anterior`/`Siguiente` correcta, `Crear cliente` solo al final,
  consola limpia.

**Validación:** `dotnet build` 0 warnings/0 errores; `ClienteWizardUiContractTests.cs`
(16 tests, contrato sobre el markup real vía `File.ReadAllText`, sin renderizar Razor);
`e2e/cliente-wizard-nuevo.spec.js` (10 tests) verde en los 7 proyectos de Playwright
configurados (71/71 corridas); suite completa filtrada por `Cliente` 462/462 tests
(2 skipped ajenos), 0 rojos propios.

Deuda no bloqueante: el stepper compacto de mobile es aditivo (ícono-only + resumen
arriba) en vez de reemplazar la barra por completo, por la razón de compatibilidad
explicada arriba — es una decisión de diseño ya tomada, no una tarea pendiente. No se
tocó `/Cliente/Create` ni `/Cliente/Edit/{id}` página completa: si se quiere el mismo
wizard fuera del drawer, es un alcance nuevo a autorizar aparte.

## Cliente / Details — cerrado (serie CLIENTE-DETAILS-TABS)

Reorganización estructural/visual a pedido explícito del usuario (imagen de referencia +
spec funcional detallada, 2026-09-14): la ficha pasa de scroll único muy largo a
estructura híbrida — resumen ejecutivo y alerta principal siempre visibles arriba, resto
de la pantalla organizado en 5 solapas fijas. Sin cambios de backend, ViewModel, reglas
de negocio, cálculo de crédito, BCRA, permisos ni rutas.

- arriba de las solapas (siempre visible): identidad del cliente (avatar, nombre,
  chips de aptitud/estado, DNI/CUIL/edad, Imprimir/Editar perfil), resumen ejecutivo de
  4 KPIs (Crédito disponible, Estado de aptitud, Documentos, Situación BCRA) y la alerta
  principal de aptitud (única, con motivo condensado + `Recalcular aptitud`) — todo
  contenido ya existente, sin nuevas métricas ni reglas;
- solapas `[ Resumen | Crédito | Documentación | Datos | Historial ]` con patrón ARIA
  completo (`role="tablist/tab/tabpanel"`, `aria-selected`, `aria-controls`,
  `aria-labelledby`, roving tabindex, `ArrowLeft/ArrowRight/Home/End`) — mismo enfoque que
  `Views/Venta/Index_tw.cshtml` (`.tabs-scroll-shell`/`.tab-btn`) y el roving tabindex de
  `wwwroot/js/dashboard-index.js`; paneles 100% server-renderizados, mostrados/ocultados
  por JS (`cliente-details.js`, sin fetch adicional, sin SPA); Resumen es la solapa activa
  por defecto;
- **Persistencia de solapa (lote 10/10, 2026-09-14)**: la solapa activa se refleja en el
  hash de la URL (`#credito`, `#documentacion`, ...) vía `history.replaceState` (nunca
  `pushState`, para no ensuciar "Atrás"); al cargar, un hash inválido o ausente cae a
  Resumen; un `hashchange` (link a otra solapa sin recarga completa) también resincroniza.
  Las acciones que redirigen directo al `returnUrl` recibido (Verificar/Rechazar/Subir
  documento — `DocumentoClienteController` hace `LocalRedirect` literal a esa URL) reciben
  el hash de la solapa activa agregado al campo oculto antes de enviar el form, sin tocar
  ningún controller. Las acciones que redirigen vía `RedirectToAction(Details, ...)`
  (Recalcular aptitud/scoring, asignar/limpiar puntaje manual) arman una URL nueva por
  routing y no preservan el fragmento — quedan en Resumen tras usarse (deuda documentada,
  requeriría tocar esos controllers);
- **Resumen**: Ventas pendientes de autorización (movida acá desde su posición anterior
  como banner siempre visible — evita competir con la alerta principal), bloque "Crédito"
  condensado a chips (lote 10/10: ya no repite "Crédito disponible" como card grande
  idéntica al KPI superior — solo lo que el KPI no muestra: puntaje, mora, capital en
  mora), card BCRA completa (movida tal cual), Motivos de (no) aptitud (movida tal cual),
  Documentación condensada (solo ítems que requieren atención — faltantes/pendientes — sin
  las acciones de carga/revisión, que quedan en la solapa Documentación, con estado vacío
  honesto cuando no hay nada pendiente) y Garante (movido tal cual, con su modal);
- **Crédito**: card "Información crediticia" completa (desglose, puntaje, acciones
  Asignar puntaje manual/Límites, punitorio aplicado pendiente — movida tal cual),
  Scoring de comportamiento + Historial de puntaje (colapsables, sin cambios), Últimos
  créditos del cliente (tabla ya acotada a 5 + "Ver todos", sin cambios);
  ambas antes compartían fila de grid 50/50 con BCRA — al perder su acompañante pasan a
  ancho completo dentro de su solapa;
- **Documentación**: card completa (carga, verificar, rechazar, reemplazar) movida tal
  cual, sin recortes de funcionalidad;
- **Datos**: Datos personales + Contacto (movidas tal cual) y Zona sensible (movida al
  final, visualmente aislada con su borde rojo existente — decisión explícita del usuario
  de ubicarla acá en vez de al final de Resumen);
- **Historial**: nueva card mínima que reutiliza el mismo link ya existente a
  `Credito/Index` filtrado por cliente ("Ver todos los créditos (N)") — no se inventó una
  bitácora nueva; el historial de puntaje, al ya vivir como colapsable dentro de la card
  de Crédito, se mantuvo ahí (mismo criterio que la spec del usuario: "si ya existe
  colapsable, mantener ese comportamiento");
- mobile: barra de tabs con scroll horizontal interno + affordance de fade lateral
  (`data-oc-scroll`/`horizontal-scroll-affordance.js`, reutilizado del resto del ERP, no
  cargado antes en esta vista) — las 5 secciones siguen alcanzables y clickeables sin
  truncar texto ni ocultar funcionalidad; identificador de crédito (`CRE-202609-000123`)
  ya no se parte en varias líneas en la tabla de últimos créditos (lote 10/10: la celda
  mono queda `white-space:nowrap`, resuelto por el mismo scroll horizontal de la tabla);
- densidad (lote 10/10): `dl.kv` dentro de las solapas queda con `max-width:34rem` — en
  1920/2560px un par label/valor de una sola columna ya no se estira de punta a punta del
  monitor (shell sigue fluido, sin volver a `max-width:1120px`);
- BCRA (lote 10/10): un error de red/servidor al refrescar ya no pisa el último dato real
  conocido (`bcra-desc`) con un texto genérico — mensaje propio (`#bcra-error`) cerca del
  botón, reintentable con el mismo botón (queda habilitado de nuevo al terminar);
- CSS nuevo acotado a `.shell.cliente-details .tab-btn`/`.tabs-scroll` (scopeado a la
  ficha, mismo patrón de convergencia que ya usa Venta) — `.tab-panel` se reutilizó tal
  cual (ya existía en `cliente-module.css`, compartido con el wizard de Create/Edit).

Sin cambios de cálculo, reglas de negocio, ids, `data-*` ni contratos backend/ViewModel.
Riesgo real encontrado y corregido (lote inicial): `e2e/cliente-aptitud-punitorio.spec.js`
verificaba visibilidad del bloque de mora/punitorio asumiendo que vivía siempre visible;
se agregó un paso explícito de navegación a la solapa Crédito en los 4 tests que lo
requerían (los que solo verifican ausencia con `toHaveCount(0)` no lo necesitaban). Ese
spec requiere IDs de clientes sembrados por variables de entorno no disponibles en esta
sesión — se verificó sintácticamente (`node --check`) pero no se re-ejecutó contra los 9
escenarios sembrados.

Se validó en vivo con Playwright (instancia propia en :18787 y luego :5199, detenidas al
cerrar) sobre 2 clientes reales de la base de desarrollo en ambos lotes, incluida
navegación por teclado completa (`ArrowRight`/`Home`/`End`), persistencia de solapa por
reload real (`#credito` sobrevive a F5), fallback a Resumen ante hash inválido, y consola
limpia en 1920/1440/1280/1024/768/390/360. `ClienteDetailsTabsUiContractTests.cs` (17
tests) y `e2e/cliente-details-tabs.spec.js` (6 tests, no requiere seed especial), ambos
verdes; suite focalizada por `Cliente` 484/486 tests (2 skipped ajenos), 0 rojos propios;
build 0/0.

Deuda no resuelta en este lote (evaluada y descartada deliberadamente, no pendiente por
olvido): formato de DNI con puntos de miles — se dejó tal cual (dígitos sin separador) por
ser el mismo criterio usado sin excepción en `Cliente/Index`, `Cliente/Edit` y
`Cliente/Delete`; agregar puntos solo en Details introduciría la inconsistencia que se
buscaba evitar, no resolverla.

### Cliente / Details — auditoría `/ui-module` (2026-09-24)

Reabierta para este alcance (Index se trabajó antes; Create/Edit/drawer/Delete quedan
aparte). 4 capas con `ux-heuristics` + critique (un solo contexto), sobre la ficha real de
un cliente No apto sin cupo usado y BCRA en error, en las 5 solapas. Solo Razor/CSS/JS de
presentación; sin cambios de backend, ViewModel, reglas, permisos ni ids/`data-*`:

- **Jerga técnica al usuario (P1)**: el KPI y la card BCRA mostraban `Error API (400)`
  (texto interno del servicio, que además lo detecta por ese prefijo). Se muestra "No se
  pudo consultar" (vista y refresco JS de `cliente-details.js`); el dato persistido y el
  servicio no se tocan. La solapa Historial exponía una nota de desarrollo ("mismo acceso que
  ya ofrecía esta ficha"): reescrita.
- **Señales de color contradictorias (P2)**: el cupo disponible ($ 1.000.000.000, 100% libre)
  y su barra salían en rojo por la aptitud del cliente, mientras el KPI de arriba estaba en
  acento. El tono de esa card/barra sigue ahora al cupo (rojo solo si está agotado); la
  aptitud ya la comunican el chip del encabezado, el KPI y la alerta principal.
- **Microcopy (P2)**: ~30 textos visibles sin tilde ("Crédito disponible", "Situación BCRA",
  "Última consulta", "Requiere autorización", "Al día", "Teléfono", "Automático", etc.);
  4 aserciones de tests de contrato + 1 spec e2e actualizadas al texto nuevo. Placeholders
  `ph-label` que repetían el título del estado vacío, retirados. Sigue sin tilde
  "Monto maximo personalizado" (texto que arma `CreditoDisponibleService`, backend, fuera de
  alcance).
- **Equilibrio del layout (P2, desktop)**: la columna izquierda de Resumen quedaba ~750px
  vacía bajo Motivos. Garante pasa al final de esa columna. En <1024px las columnas se
  aplanan (`display:contents`) y Garante, la card menos urgente, cierra la lista (BCRA y
  Documentación antes).
- **Mobile (P2)**: los KPI de texto (Estado de aptitud, Situación BCRA) pueden bajar de línea
  (`.kpi-value--text`); con `nowrap` "No se pudo consultar" se cortaba.
- **Accesibilidad (P2)**: los botones de subir archivo por documento faltante eran solo un
  ícono cuyo nombre accesible era la palabra "upload"; ahora `aria-label`/`title` "Subir
  archivo de <documento>".

Validado en vivo (Playwright, :18787, solo lectura) en 1440, 1280, 768, 390 y 360 × 5 solapas:
sin overflow de página ni textos cortados dentro de las solapas, 0 errores de consola. 503/503
tests `Cliente*` verdes (2 omitidos por diseño). No re-ejecutados: los specs Playwright
`e2e/cliente-details-tabs.spec.js` y `cliente-aptitud-punitorio.spec.js` (este último exige
seed). Técnicamente: ✅ · Visualmente: ✅ · Flujo UX: ✅ (ver seguimiento abajo).

**Seguimiento (mismo día, a pedido "soluciona los pendientes")** — los tres puntos que habían
quedado abiertos por decisión de producto:
- **Redundancia de "No apto"**: se retira el chip de aptitud del encabezado (repetía el KPI
  "Estado de aptitud" a 40px de distancia). Quedan el KPI (estado), la alerta principal (motivo +
  acción, pedido explícito del usuario) y la card "Motivos", que detalla la lista. La fila "Estado
  de aptitud" del aviso de punitorio en Crédito **se conserva**: `cliente-aptitud-punitorio.spec.js`
  la exige como contrato (se había quitado y el CI lo detectó; restaurada).
- **Solapa Historial fusionada en Crédito**: era una card con un único link a
  `Credito/Index?clienteId=` que "Últimos créditos del cliente" ya tiene ("Ver todos (N)").
  La ficha pasa de 5 a **4 solapas** (Resumen/Crédito/Documentación/Datos). Un `#historial`
  guardado abre Crédito (alias en `cliente-details.js`) en vez de caer a Resumen. Tests de
  contrato y `e2e/cliente-details-tabs.spec.js` actualizados (+1 test del alias): 43/43 en los
  5 viewports del proyecto Playwright; 503/503 `Cliente*`.
- **Navegación duplicada**: se retira el breadcrumb "Clientes / Detalle" y queda "Volver a
  clientes" (target más grande; respeta `returnUrl`); la ubicación la dan la barra global y el
  ítem activo del menú.

Validado de nuevo en vivo en 1440/1280/768/390/360 × 4 solapas: sin overflow, sin textos
cortados, 0 errores de consola. Flujo UX: ✅.

### Cliente / Create y Edit (páginas completas) — auditoría `/ui-module` (2026-09-24)

Alcance: `/Cliente/Create` y `/Cliente/Edit/{id}` (`Create_tw`, `Edit_tw`) y el parcial de campos
`_ClienteFormCampos`, que **comparte** con el drawer. No se convirtió la página a wizard (el
estado del drawer ya lo dejaba como alcance aparte y la auditoría no lo justificó: el formulario
es corto, los obligatorios están todos en la primera solapa y los errores se ven). Sin cambios de
backend, ViewModel, validaciones, permisos ni ids/`name`:

- **Jerga y contradicción en Edit (P1)**: mostraba el enum crudo `AprobadoCondicional` dos veces
  (chip del encabezado y "Aptitud" del resumen) — no es la aptitud del cliente (Details dice "No
  apto") sino su nivel de riesgo. Ahora "Nivel de riesgo: Medio" con la misma clasificación y textos
  que Cliente/Index (`ClienteHelper.ClasificarRiesgo`); se retira el chip duplicado del encabezado;
  "Score 6,00" pasa a "Puntaje de riesgo 60%" (misma escala que Index y su tooltip).
- **Solapa oculta (P1)**: a 1280px la sexta solapa ("Crediticio", con los montos
  mínimo/máximo personalizados) quedaba fuera de la barra sin ninguna pista. 1024–1439px: la
  barra pierde los íconos (el texto basta) y, entre 1024 y 1279px, la tarjeta lateral baja debajo
  del formulario; ≤640px la barra scrollea con fade en el borde derecho. Medido: las 6 solapas
  entran completas de 768 a 1920.
- **Accesibilidad (P2)**: 3 campos sin etiqueta asociada (Estado civil, Monto mínimo y máximo
  personalizados: el `<label asp-for>` apuntaba a un id distinto del `id` fijado en el input). Corrige
  también el drawer (parcial compartido).
- Sin cambio deliberado: el `<h1>` repite el título de la barra global — se conserva como encabezado
  del formulario (título + subtítulo con la advertencia de aptitud); nombre en minúsculas
  ("cotizacion, cotizacion") es dato cargado, no presentación.

Validado en vivo 1440/1280/768/390/360 en ambas páginas (sin overflow, 0 errores de consola);
503/503 `Cliente*`; e2e `cliente-wizard-nuevo` + `cliente-details-tabs` 113/113 en los 5 proyectos
Playwright. Técnicamente: ✅ · Visualmente: ✅ · Flujo UX: ✅.

**Seguimiento — errores en solapas ocultas y Escape (P1, solo `cliente-form.js`, páginas
Create/Edit; el drawer y su wizard usan `cliente-modal.js` y no cambian)**: Teléfono y Domicilio
son obligatorios pero viven en la solapa Contacto. jQuery Validation ignora los campos ocultos, así
que "Crear cliente" desde Personales se enviaba, el servidor lo rechazaba y la página volvía a
Personales **sin ningún error visible** (los mensajes quedaban en Contacto). Ahora se validan todas
las solapas (`ignore` = solo `input[type=hidden]`); si algo falla se abre la primera solapa con error,
se enfoca el campo y las solapas con errores llevan un punto rojo (+ "(con errores)" para lectores de
pantalla); lo mismo tras un rechazo del servidor. "Recordá" de Create avisa que teléfono y domicilio
son obligatorios. Además `Escape` (volver a la pantalla anterior) solo actúa con el formulario
intacto: con datos escritos —o al cerrar un desplegable con Escape— descartaba todo sin aviso.
Verificado en vivo: 0 POST al servidor con obligatorios de Contacto vacíos, foco en Teléfono, Escape
sin navegar; 113/113 e2e del wizard/solapas siguen verdes.

**Corrección posterior (regresión propia, detectada al auditar el drawer)**: la validación entre
solapas de `cliente-form.js` validaba también las reglas `number` en solapas ocultas y los decimales
llegan con coma (es-AR: `Sueldo="5000000,00"`), así que guardar un cliente existente en `/Cliente/Edit/{id}`
quedaba bloqueado ("The field Sueldo must be a number"). Ahora, en solapas inactivas solo se exigen los
`[Required]` (la activa se valida completa; el servidor sigue siendo la autoridad). Nuevo
`e2e/cliente-form-validacion.spec.js` (29 corridas): obligatorio de Contacto abre y marca la solapa sin
enviar, Escape con/sin datos, y "editar un cliente existente sin cambios es válido en el navegador".

### Cliente / Drawer de edición — auditoría `/ui-module` (2026-09-24)

Drawer del botón "Editar" del listado (`_ClienteModal` + `_ClienteFormPartial`, `cliente-modal.js`); el
wizard de alta no cambia. 4 capas, sin overflow ni errores de consola en 1440/1280/768/390/360:
- **P1 (técnica/estados)**: el drawer de edición no corría jQuery Validation: con Teléfono vacío en otra
  solapa el guardado iba al servidor y volvía como cartel arriba, sin solapa marcada, sin campo enfocado ni
  error junto al campo. Ahora valida `[Required]` entre solapas, abre y marca la primera con error y enfoca
  el campo (solo `[Required]`: mismo motivo de la coma decimal que arriba).
- **P1 (flujo)**: Escape, clic en el fondo y Cancelar descartaban cambios sin avisar. En edición con cambios
  sin guardar ahora piden confirmación ("Hay cambios sin guardar…"); sin cambios cierran directo.
- Cambios: `cliente-modal.js` (solo edición; `requestClose`, flags de sucio con listeners solo en la rama de
  edición) y `cliente-module.css` (punto de solapa con error también en `#cliente-modal-form`). Sin C#.
- Sin resolver (P3 / requiere C#): errores de servidor de `EditAjax` llegan como lista sin campo ni solapa
  (siguen en el cartel superior); el foco no se mueve al abrir/cerrar el drawer; doble "Cancelar"
  (cabecera y pie); sin confirmación al cerrar el wizard de alta (para no arriesgar sus e2e).
- QA: 503 tests `Cliente*` y `cliente-wizard-nuevo` verdes; sin guardar datos reales.

### Cliente / Delete ("Dar de baja") — auditoría `/ui-module` (2026-09-24)

`DeleteAsync` es un **soft-delete** (`IsDeleted = true`, se conserva el historial) y en Details el
mismo botón se llama "Dar de baja cliente… Se conserva el historial", pero la pantalla de destino
decía "Eliminar cliente / Esta acción es permanente / Eliminar definitivamente" y el menú de Index
"Eliminar cliente" con un diálogo genérico "no se puede deshacer": tres nombres y una promesa falsa
para la misma acción (P1, confianza/error de comprensión). Se unifica en **"Dar de baja"** con lo que
el código realmente hace:
- Delete: título, alerta ("El cliente dejará de aparecer en el listado… se conserva su historial…
  Hoy el sistema no ofrece reactivarlo" — verificado: no existe reactivación en servicio/controller/
  vistas de Cliente), confirmación y botón ("Dar de baja al cliente"); se retiran del detalle los
  datos que repetían el encabezado (nombre, documento, estado), "Qué se va a eliminar" pasa a
  "Créditos y deuda del cliente" (no lista lo que se borra) y "Créditos activos" deja de ir en verde.
- Index: el ítem del menú (tabla y tarjetas) pasa a "Dar de baja cliente" y es un link directo a esa
  pantalla, que ya es la confirmación (checkbox): se elimina el diálogo previo redundante que
  además afirmaba "no se puede deshacer" (`module-index.js` compartido con otros módulos, no se toca).
- Mensaje de éxito: "Cliente dado de baja" (única línea de C# tocada, `ClienteController.DeleteConfirmed`).
Sin cambios de permisos (`clientes.delete`), rutas ni del servicio. Validado en 5 viewports, sin
overflow ni errores de consola; 503/503 `Cliente*`. Técnicamente: ✅ · Visualmente: ✅ · Flujo UX: ✅.

### Cliente / cierre de módulo — barrido `/ui-module` (2026-09-25)

Barrido de todas las superficies del módulo (Index con datos y sin resultados, menú "Más", modal
"Límites por puntaje", drawer de alta, Details, Edit y Delete) en 1440×900 y 390×844, sin overflow ni
errores de consola. Lo ya auditado el 2026-09-24 no se reabrió; la única superficie sin auditar era el
modal de límites. Cambios (solo Razor/CSS, sin negocio, permisos ni contratos):
- **Menú "Más" en mobile (P2, visual)**: Documentos y Créditos salían centrados y desalineados de
  "Límites por puntaje". Causa: la regla global de `erp-responsive-system.css` para links de "solo ícono"
  (`a[href]:has(> .material-symbols-outlined:only-child)`) los centraba. Se restituye la alineación
  izquierda con un selector local en `cliente-module.css`.
- **Modal "Límites por puntaje" (P2, microcopy/señal falsa)**: sin tildes ("Limites", "configuracion",
  "maximo"), voseo inconsistente ("No tenes permiso") y los puntajes 3 y 5 resaltados en verde sin
  significado alguno. Se corrige el texto, todos los puntajes quedan neutros y en modo lectura el botón
  dice "Cerrar" en vez de "Cancelar".

Validación técnica: 503/503 tests `Cliente*` (2 omitidos por diseño). Lo que en el primer barrido quedó sin validar por falta de datos (paginación multi-página, roles sin permisos, guardado real) se validó después en una copia QA de la base; ver abajo. La decisión de producto sobre mostrar la aptitud en el listado ("Disponible $1.000.000.000" en un cliente que Details marca "No apto") se resolvió mostrando el badge.
**Aptitud en el listado (implementada y validada en base QA)**: `ClienteViewModel.EstadoCrediticio` (ignorada en el mapeo inverso) y un badge "No apto" / "Requiere autorización" bajo "Disponible" en tabla y tarjetas de `Cliente/Index` (Apto/No evaluado no muestran nada; "Requiere autorización" baja a 2 líneas en 1024–1440px, sin recorte). **Hallazgo P1 corregido**: un rol solo-lectura (Cajero) veía "Nuevo cliente" (barra y estado vacío) aunque `Create` le da AccessDenied; ahora se oculta con `ViewBag.PuedeCrearClientes` (`clientes.create`). Validado en una copia QA de la base (30 clientes sembrados, luego eliminada) en 1440/1280/1024/768/390/360: sin overflow ni errores de consola; paginación 25/31 y página 2, clamp de página 99, filtros conservados al paginar; Cajero: sin Nuevo/Editar/Baja, Edit/Delete/Create → AccessDenied, modal de límites en solo lectura (inputs deshabilitados, "Cerrar"); Vendedor: Editar y Nuevo sí, Baja no; alta real por el drawer y guardado real de límites OK; e2e wizard/validación/solapas 41/41 en 1440 y 390; 503/503 `Cliente*`. Contador validado (su "login fallido" era el paso de Términos y Condiciones del primer ingreso, que pide además nombre y apellido; no es un defecto): sin Nuevo/Editar/Baja, Create/Edit/Delete → AccessDenied, límites en solo lectura.

**Crítica `impeccable critique` (dual-agent: A revisión de diseño 26/40 · B detector + evidencia de navegador)**. Detector estático sobre `Views/Cliente`: exit 0, 0 hallazgos; el overlay vivo (headless, sin pestaña [Human]) dio ruido heredado del shell compartido (`layout-transition`, `clipped-overflow-container`, `dark-glow` del token primario). Corregido en esta pasada: (1) Details: la card "Crédito disponible" seguía en lima junto a "No apto" (contradicción; ahora neutra y con "· no habilita operar a crédito" / "· requiere autorización"); (2) Index: el nombre del cliente era lo más liviano de la fila (ahora 14px/600); (3) el menú "Más" quedaba abierto detrás del modal de límites (se cierra al abrirlo). No se tocó, con motivo: filtros `tp-filter-*` sin etiqueta (pertenecen al panel de tickets del layout, no a Clientes); contraste 4.0:1 de `#15110a` sobre `#607e16` (token compartido de gradiente lima, fuera del módulo); targets táctiles de 40px en mobile (el estándar del ERP no fija 44px); nombre en minúsculas (dato cargado); "Crediticio" vs "Crédito" (contenidos distintos: montos personalizados vs resumen); filtro rápido por aptitud y compactar importes (funcionalidad nueva, no pedida).


## Cliente / Index — cerrado (CLIENTE-INDEX-SIN-HERO-01)

La búsqueda/filtros/paginación/permisos de esta pantalla se implementaron el 2026-09-14
(ver historial de memoria del proyecto) sin actualizar esta tabla en su momento. Este
lote (mismo día que VENTA-INDEX-SIN-HERO-01) cierra específicamente el patrón de header,
a pedido explícito del usuario tras comparar capturas reales de Inventario/Cliente/Ventas
y preferir la composición sin hero de Catálogo:

- se retira el `<header class="hero-erp cliente-page-head">` (título `<h1>Gestión de
  Clientes</h1>` + subtítulo "Buscá y administrá tus clientes." + acciones) — el título ya
  lo muestra la barra superior global (`_Layout.cshtml`), y el subtítulo era descriptivo
  sin valor de decisión, redundante con el propio nombre de la pantalla;
- "Nuevo cliente" y el menú "Más" (Documentos/Créditos/Límites por puntaje) se mueven a
  una toolbar dentro del mismo card de contenido (`.cliente-section`), alineada a la
  derecha por encima de "Listado de clientes" — mismo criterio que la fila de
  tabs+acciones de `Catálogo/Index_tw.cshtml` y `Venta/Index_tw.cshtml`
  (VENTA-INDEX-SIN-HERO-01), adaptado a que Cliente no tiene tabs. `.hero-erp` (componente
  compartido de `shared-components.css`, usado por Dashboard/AlertaStock/Proveedor/
  ConfiguracionPago/Ticket/CambiosPrecios) no se toca, sólo se deja de usar en esta vista;
- doble espaciado retirado: `.cliente-section` tenía `margin-top:1.5rem` (y `1.25rem` en
  mobile) pensado como separación bajo el header que se retira — sumado al
  `padding-top` propio de `.cliente-index`, dejaba ~48px de hueco vacío bajo la barra
  global en vez de los ~32px de Catálogo; se retira el margin duplicado (ambas reglas,
  `cliente-module.css`) y `.cliente-index` sigue aportando el espaciado real;
- `data-cliente-modal-open="create"` y `data-cliente-row-menu` (selectores por atributo,
  no por posición en el DOM) verificados sin cambios de comportamiento: el modal "Nuevo
  cliente" y el menú "Más" abren igual desde la nueva ubicación;
- `aria-labelledby="cliente-page-title"` retirado del contenedor raíz junto con el `id`
  que referenciaba (removido con el header); ningún test ni JS lo consumía (verificado por
  grep). CSS muerto retirado de `cliente-module.css` (`.page-head__copy`, única regla,
  único consumidor). Sin cambios de reglas de negocio, permisos, contratos backend, ids ni
  `data-*` funcionales.
  Validado en vivo con Playwright (instancia del usuario en :18787, solo lectura, sin
  tocarla) en 1440×900 y 390×844: sin overflow horizontal, 0 errores de consola; modal
  "Nuevo cliente" (wizard completo) y menú "Más" (Documentos/Créditos/Límites) verificados
  funcionalmente end-to-end; build 0/0; 501/501 tests focalizados (`Cliente*` +
  `VentaEnvioUiContractTests`) verdes.

Deuda conocida, no iniciada en este lote: la búsqueda/filtros/paginación/permisos del
2026-09-14 no recibieron la auditoría de 4 capas de §14 — este cierre cubre
específicamente el patrón de header (CLIENTE-INDEX-SIN-HERO-01), no una auditoría
integral de la pantalla. (Retomada por `/ui-module cliente`, ver abajo.)

### Cliente / Index — auditoría `/ui-module` (2026-09-24)

Reabierta para este alcance (pantalla por pantalla; Details/Create/Edit no se tocaron).
Auditoría de 4 capas con `ux-heuristics` + critique (en un solo contexto, sin sub-agentes)
sobre la pantalla real (1 cliente en la DB local + estado vacío por búsqueda sin
resultados). Hallazgos y cambios, todo en `Index_tw.cshtml` y `cliente-module.css`, sin
tocar reglas de negocio, permisos, contratos ni `data-*`:

- **Mobile ≤640px (P1, flujo/visual)**: los 5 filtros apilados ocupaban una pantalla
  entera antes del primer cliente (y empujaban el estado vacío bajo el pliegue). Búsqueda a
  ancho completo + Estado/Riesgo y Tipo/Mostrar de a pares; "Nuevo cliente" y "Más" en una
  sola fila. El primer cliente y el estado vacío completo entran ahora en 390×844.
- **Desktop (P2, microcopy/datos)**: el CUIT/CUIL se truncaba con "…" (identificador
  ilegible sin abrir el legajo). El prefijo baja de línea; el número nunca se corta. El
  porcentaje de riesgo ("60%") sin etiqueta gana `title="Puntaje de riesgo: N%"`.
- **Tarjetas mobile/tablet (P2)**: el "$" del importe se separaba del número (nbsp);
  Crédito toma el ancho de su importe y Riesgo el resto (apilados ≤380px, donde el chip
  desbordaba); "Editar"/"Más" pierden la etiqueta bajo 390px de viewport útil → siempre
  visible (ancho de sobra); entre 421 y 899px "Más" caía en una fila aparte (bug previo:
  `.cliente-card-menu{grid-column:1/-1}` dentro de la grilla interna de 2 columnas); el
  botón "Editar" no tenía borde y "Más" sí → mismo peso.
- **Microcopy (P3)**: la opción "Todos los tipos" del filtro Tipo de documento pasa a
  "Todos" (igual que Estado/Riesgo; el label ya dice qué se filtra; se cortaba a 360px).
- Sin cambio deliberado: "Limpiar filtros" en chips + estado vacío es duplicación útil
  (recuperación en el punto del fallo).

Validado en vivo (Playwright, instancia del usuario :18787, solo lectura): 1440×900,
768×1024, 390×844 y 360×800, con datos y estado vacío; sin overflow horizontal, 0
errores/warnings de consola; menú "Más" y autosubmit de filtros verificados. Build OK,
503/503 tests `Cliente*` (2 omitidos por diseño, seeders E2E).
- **Laptops 900–1439px (P2, visual/datos)**: a 1280×720 (contenedor ≈948px) la tabla
  scrolleaba en horizontal y Cliente/Contacto quedaban en ~124px c/u ("cotizacion, co…",
  "asdf.123…"): las columnas fijas sumaban 712px. En esa banda la columna Estado se oculta
  y su pill (misma lógica) pasa bajo el nombre; el piso de tabla baja a 854px y el reparto
  es Cliente 160 / Documento 140 / Crédito 150 (Contacto recibe el resto, ≈212px). Efecto
  aceptado: en la banda no se puede ordenar por Estado (el filtro Estado sí). Medido en
  vivo: sin scroll ni truncado de 1280 a 1920; a 900/1024 (contenedor < 854px) se mantiene
  el scroll interno con aviso, diseño previo.
- **Progreso del wizard "Nuevo cliente"**: la barra deja de animar `width` (layout) y avanza
  con `transform: scaleX` (`cliente-modal.js`), con `prefers-reduced-motion`.

Técnicamente: ✅ · Visualmente: ✅ · Flujo UX: ✅ (sobre el volumen real de datos local: 1
cliente; no se evaluó la tabla con paginación multi-página).

## Catálogo / Inventario (tab Productos) — cerrado

A pedido explícito del usuario, con una captura de referencia como fuente visual
autorizada (fidelidad literal confirmada por el usuario), para converger geometría y
composición con `Cliente/Index` y `Venta/Index` sin tocar reglas de negocio, permisos,
rutas ni ViewModels.

- **Shell**: `erp-page-shell-xl` (cap `--erp-shell-xl: 1480px`, centrado) reemplazado por
  `erp-page-shell` fluido (sin modificador de ancho máximo) — mismo criterio de
  convergencia ya aplicado en `Cliente/Index` (`.shell.cliente-index`) y `Venta/Index`
  (`#venta-index-rework.venta-index-shell`): el gutter real ya lo aporta `_Layout.cshtml`.
  Medido en vivo (Playwright, 1920×1080): 1480px → 1774px, igual que Venta (1774px) y
  Cliente (1784px), mismo gutter izquierdo (104px). `erp-page-shell-xl` sigue vigente sin
  cambios para las otras 2 vistas que la comparten (`DocumentoCliente/Index_tw`,
  `Producto/UnidadesGlobal`), no tocadas.
- **Tabs**: ícono + fondo pill dorado en el tab activo (antes texto con subrayado
  inferior); aplica a los 5 tabs (Productos/Categorías/Marcas/Alertas/Movimientos), scroll
  horizontal interno sin cambios cuando no entran a lo ancho.
- **Acciones superiores**: "Nuevo producto" se reubica junto a "Inventario"/"Ajuste
  Masivo" (antes vivía en una cabecera propia dentro del tab Productos); se retira el
  bloque "Productos del catálogo / Filtrá, seleccioná..." — el contador de productos
  visibles (`#productos-visible-count`, mismo id que actualiza `catalogo-index.js`) y
  "Limpiar filtros" pasan a la fila de filtros.
- **Tabla de Productos**: `table-layout: fixed` con anchos por intención (Producto 42% >
  Precio 18% > Stock 12% > Acciones 15% > Comisión 10%), scopeado a
  `#tab-productos .erp-table` en `catalogo-module.css` para no afectar las tablas de
  Categorías/Marcas/Alertas/Movimientos, que comparten la clase `.erp-table` con otras
  columnas.
- **Badge "Inactivo"**: se reduce peso visual (de `font-bold` rojo saturado a
  `font-semibold` más sutil) sin eliminarlo ni moverlo a columna propia (confirmado con el
  usuario que la referencia lo mostraba junto al nombre del producto, no en columna
  separada).
- **Acciones por fila**: "Inventario" y "···" (más acciones) convergen al componente
  compartido `.row-action` (`shared-components.css`, mismo patrón ya usado en
  `Cliente/Index`/`Venta/Index`) — ghost, ícono-only; "Editar" conserva texto.
- Regresión propia encontrada y corregida en el mismo lote: al ensanchar la columna
  Producto, el `flex-1` del nombre estiraba el badge "Inactivo" lejos del texto visible
  (hasta ~700px de distancia). Corregido reemplazando `flex-1` por `shrink` + `max-w-xl`
  en el nombre.
- Sin cambios de cálculo, reglas de negocio, permisos, ids, rutas ni `data-*`.
  Validado en vivo con Playwright (instancia del usuario en :18787, solo lectura, sin
  tocarla) en 1920×1080, 1440×900, 1280×720, 1024×720, 768×1024, 390×844 y 360×800: sin
  overflow horizontal de página en ningún viewport, 0 errores/warnings de consola; tab
  switching, modal "Nuevo producto", selección múltiple (chip + badge + barra sticky) y
  atributos/hrefs de acciones verificados funcionalmente sin cambios; build 0/0; 73/73
  tests focalizados de Catálogo verdes.

Hallazgos fuera de alcance detectados durante la auditoría, no corregidos (preexistentes,
ajenos a este lote): el botón "···" (más acciones) no tiene ningún listener JS que lo abra
en `catalogo-index.js` ni `catalogo-module.js` (botón inerte); a exactamente 1024px de
viewport el input de búsqueda del formulario de filtros se comprime a ~92px y su label
pasa a 2 líneas (breakpoint `lg:` del formulario de filtros, sin relación con el shell ni
la tabla).

Deuda conocida, no iniciada en este lote: Categorías/Marcas/Alertas/Movimientos se
benefician del shell fluido y del rediseño de tabs, pero no recibieron auditoría completa
de 4 capas — quedan fuera del alcance visual pedido (limitado a "Inventario"/Productos).
Categorías quedó cerrada después en CATEGORIA-CIERRE-01 (ver más abajo).

## Catálogo / Inventario (tab Categorías) — CATEGORIA-CIERRE-01

Cierre de módulo pedido por el usuario (`/ui-module`): tab Categorías, modales Nueva/Editar,
confirmación de eliminación y la barra de pestañas compartida con el resto de Inventario.
Reabre lo que quedaba como deuda en el cierre de Productos ("Categorías ... no recibieron
auditoría completa de 4 capas").

Defectos reales encontrados y corregidos (los dos primeros solo se vieron ejercitando el flujo,
no con build/tests):

- **Cambio de pestaña con un clic dejaba dos pestañas resaltadas** (Productos seguía en verde
  con texto ilegible): el JS y Razor usaban juegos de clases distintos. El estado activo ahora
  es `aria-selected` (server y JS), pintado por `.catalogo-tab` en `catalogo-module.css`;
  `role=tablist/tab/tabpanel`, roving tabindex y flechas/Home/End. `?tab=` se mantiene en la
  URL con `replaceState` (recargar/volver conserva la pestaña).
- **No se podía desactivar una categoría**: el checkbox desmarcado no viaja y
  `CategoriaViewModel.Activo` vale `true` por defecto. Se agrega el hidden `Activo=false`
  después del checkbox (patrón de `Html.CheckBox`).
- **Permisos por acción sin enforcement**: `create/update/delete` existían en el seeder pero el
  controller solo exigía `view`. Ahora `CreateAjax` (create), `EditAjax`/`GetJson` (update) y
  `Delete` (delete) los exigen; la vista oculta Nueva/Editar/Eliminar (y la columna Acciones
  si no queda ninguna). Con solo `view` el rol Vendedor lista sin acciones y recibe 403.
- **Editar solo ofrecía categorías raíz como padre** (un padre no raíz o inactivo se perdía en
  silencio al guardar). Alta y edición usan la misma lista (todas las vigentes, en orden
  jerárquico, "(inactiva)" marcada); la edición oculta la opción propia; el servidor sigue
  validando ciclos.
- **La fila se armaba en JS con HTML duplicado** (clases del tema claro, sin descripción, sin
  contador ni sangría). Tras crear/editar se recarga `/Catalogo?tab=categorias` y el aviso viaja
  por TempData; eliminar también vuelve a la pestaña (antes caía en Productos).
- Barra superior: la última pestaña ("Movimientos") quedaba recortada a 1440px porque el bloque
  de acciones le quitaba el ancho; "Ajuste masivo" y "Nuevo producto" (solo aplican a Productos)
  se ocultan fuera de esa pestaña con `[hidden]` (antes el toggle por clase no ganaba a
  `.btn-erp-*` y en el render server seguían visibles). El contador de la pestaña activa pasa a
  contraste legible.

UX/UI: lista en orden jerárquico con sangría y conector (padre → hijas), columna Estado como
única señal (se retira el "Inactivo" duplicado bajo el nombre), acciones con `.row-action`
(icono en ≥sm, texto en mobile), estado vacío con siguiente paso, copy en voseo sin relleno.
Modales: mismo partial para campos e interruptores (`.catalogo-switch`, foco visible), `<label for>`,
obligatorios marcados, validación por campo con foco en el primero, mensaje claro si falta permiso
o venció la sesión, `novalidate`, cuerpo scrolleable con `.catalogo-modal-form` (cabecera y pie
siempre completos, verificado hasta 844×390).

Sin cambios de reglas de negocio, contratos de servicio, rutas ni datos. Tests: 10 nuevos de
contrato (`CategoriaCatalogoContractTests`).

Validado en vivo (Playwright propio, Chrome del sistema, contra clon de la LocalDB en :5199):
1920/1536/1440/1280/1024/768/390/360 (sin overflow, 0 errores de consola/requests); alta, edición
(incluye desactivar), eliminar con hijas (error del servidor), eliminar OK, código duplicado,
validación de campos, estado vacío (admin, mobile y solo lectura), roles SuperAdmin,
Administrador (permisos completos) y Vendedor (solo `view`: sin botones y 403 en POST).

Fuera de alcance, sin corregir ni auditar: la pestaña Marcas comparte la barra de pestañas (ya
corregida) pero su tabla y modales no se revisaron; `MarcaController` solo declara `marcas.view` a
nivel de clase (verificado) y podría tener los mismos defectos que tenía Categorías. El modal de
confirmación genérico (`TheBury.confirmAction`, "Confirmar acción / Confirmar") es compartido por
todo el ERP.

## Caja — cierre de módulo `/ui-module caja` (2026-09-25, sin commit)

### Corrección acotada: acción de turno abierto (2026-09-26)

- En `Caja/Index`, las acciones de cajas en uso ya no muestran el atajo "Ver arriba"
  hacia `#cajas-abiertas`; ahora enlazan directo a `DetallesApertura` como "Ver turno"
  en tabla desktop y card mobile. Sin cambios de permisos, reglas de caja, saldos ni JS.
- Validado en vivo en la instancia local `:18787` con usuario local de prueba:
  1440×900, 1280×720, 768×1024, 390×844 y 360×800; 0 textos "Ver arriba", enlaces a
  `/Caja/DetallesApertura/{id}`, sin overflow horizontal y sin errores/warnings de consola.

### Corrección acotada: desglose de servicios (2026-09-26)

- Detalle de turno y cierre, pestaña Ventas: bajo Total se muestran Productos, Armados y Envío
  desde los snapshots guardados. Los servicios elegidos a precio cero también aparecen. La
  diferencia por forma de pago/redondeo queda explícita y el desglose suma el total cobrado.
- Conserva envíos anteriores cobrados aparte y ventas sin servicios; no modifica movimientos,
  saldos, precios, cobros ni reglas de negocio. Se excluyen detalles eliminados del desglose.
- Técnica ✅ / visual ✅ / flujo ✅ para este alcance. Pruebas focalizadas de conciliación,
  servicios y compatibilidad; QA con Razor real + SQLite aislado (factory de pruebas), datos
  con/sin servicios, gratuitos, recargo/descuento, envío anterior y estado vacío. Playwright
  en 1440×900, 1280×720, 768×1024, 390×844 y 360×800: sin overflow ni conceptos recortados;
  filtros y teclado comprobados, consola sin errores. Para la navegación del fixture se sirvió
  la respuesta HTTP real del servidor de pruebas mediante Playwright (la navegación directa
  del usuario de test redirige al login). Capturas en `artifacts/caja-desglose-qa/`.
- La instancia de desarrollo ya abierta no se reinició: necesita recompilar/reiniciar para
  cargar los cambios. La validación usa Release porque el proceso existente bloquea Debug.

Barrido de todas las superficies (Index con turnos vencidos, panel lateral Nueva/Editar, Create/Edit de página completa, eliminar con confirmación, Abrir, Registrar movimiento, Cerrar, Detalle de turno con sus 5 pestañas, Detalle de cierre, Historial con datos, filtros abiertos y estado vacío) en 1440×900, 1280×720, 768×1024, 390×844 y 360×800: 0 overflow, 0 errores de consola, 0 requests fallidos. QA en una copia de la base (`TheBuryProjectDb_caja_qa`, instancia :5199, ya eliminadas) con flujos de escritura reales: abrir turno, ingreso, egreso, cierre con sobrante y justificación obligatoria, alta y baja de caja.

Hallazgos corregidos (sin cambiar reglas de negocio, permisos ni contratos):
- **P1 funcional — `Create` nacía inactiva**: el GET no pasaba modelo y "Caja activa" se renderizaba destildada ("Estado inicial: Inactiva" en rojo); una caja nueva quedaba sin poder abrirse sin que nadie lo decidiera. Ahora `View("Create_tw", new CajaViewModel())`.
- **P1 flujo — callejón sin salida en turno vencido**: el Detalle mostraba "Turno abierto" y "Nuevo movimiento" en un turno de día anterior; el formulario se completaba y el servicio lo rechazaba al guardar. El Detalle ahora dice "Turno vencido" (chip + aviso, también en Información del turno), oculta "Nuevo movimiento" y deja solo "Cerrar caja"; `RegistrarMovimiento` (GET) redirige al detalle si la apertura está vencida. El servicio sigue siendo la autoridad.
- **P1 contrato de formulario — "Descripción (opcional)" era obligatoria** en Registrar movimiento (`[Required]` + `required`): la etiqueta ahora marca `*`. Inversamente, "Sucursal *" en Create/Edit de página no es obligatoria en el modelo (verificado creando una caja solo con código y nombre): pasa a "(opcional)".
- **P2 — arqueo alarmista**: Cerrar precargaba `0` y mostraba de entrada "Faltante −$691.982,80" con justificación obligatoria. Ahora el campo arranca vacío, la diferencia es neutra ("—") hasta ingresar el conteo y el estado (Exacto/Sobrante/Faltante) se muestra como chip de texto, no solo color; se retiró un ícono suelto que se colaba bajo el texto. Registrar movimiento: Monto también vacío al abrir.
- **P2 — botón principal cortado**: el panel lateral de alta/edición (`100vh-4rem`) dejaba "Cancelar/Guardar" fuera del viewport a 1440×900 (parte 32px más abajo del header); ahora `100dvh-8rem` a ≥1024px.
- **P2 — primer click perdido en validación**: al corregir el último campo y pulsar el botón, el blur retiraba el mensaje, el botón subía y el click se perdía; los mensajes de validación de los formularios de Caja reservan su línea.
- **P2 — Historial a 1280px**: la tabla (min 66rem) escondía la columna "Ver detalle" tras un scroll horizontal sin pista; baja a 54rem y entra completa desde 1280px (por debajo sigue con scroll y su aviso). El respiro bajo el título de "Filtros" colapsado dejaba ~16px vacíos.
- **P2 — paridad mobile**: las tarjetas de "Tus cajas" no ofrecían Eliminar (sí el desktop); ahora aparece con la misma condición (admin, caja sin turno) y la misma confirmación; el aviso "Quedó abierta del día anterior…" se repetía en cada tarjeta además del banner y el chip "Vencida" y se retiró.
- **P2 — panel lateral desactualizaba la pantalla**: tras crear/editar una caja el JS parchaba el DOM (filas y tarjetas sin "Eliminar", RowVersion viejo, KPIs y chips "Todas/Disponibles/En uso" sin actualizar); ahora `caja-index.js` avisa y recarga (se eliminó el código de armado de filas del cliente). Verificado en 1440 y 390: la caja nueva aparece con Eliminar y los contadores suben.
- **P3**: número de venta en la pestaña Ventas ya no se parte en dos líneas; buscador del libro mayor sin recorte del placeholder; placeholder de código "CAJA-01" en los paneles (antes "C01-HQ", contradecía la ayuda).

Validación técnica: 257/257 tests `Caja*` (2 nuevos: `Create_Get_EntregaModeloConCajaActivaPorDefecto`, `RegistrarMovimiento_Get_AperturaVencida_RedirigeAlDetalleSinMostrarElFormulario`); build 0 errores. `ux-heuristics` ejecutada; `impeccable critique` formal dual-agent (A revisión de diseño 31/40 · B detector: `impeccable detect Views/Caja` = 0 hallazgos, sin errores de consola ni de a11y programática) y `polish` ejecutados. Sin pendientes propios; los datos "test"/"cotizacion" que se ven en las capturas son de la base local.

**Segunda pasada (crítica formal + roles)**: (1) Index: el banner de turno vencido enlaza a las tarjetas ("Ver turnos vencidos"); (2) KPIs "Egresos efectivo" (Cerrar) y "Sobrantes/Faltantes" (Historial) solo se pintan de rojo/ámbar si el valor es mayor a 0; (3) Cerrar: "Movimientos: N · ver detalle" abre el detalle en pestaña nueva sin perder el conteo cargado; (4) rol Cajero sin cajas asignadas (validado con el usuario real `cajero`): el estado vacío decía "No hay cajas activas configuradas" y "Seleccione una caja disponible" (falso y sin salida); ahora "No tenés cajas asignadas. Pedile a un administrador que te habilite…" y voseo consistente. Cajero: Create/Edit → AccessDenied, sin Nueva/Editar/Eliminar, detalle/cierre de turnos ajenos redirigen; solo Historial disponible.
**Tercera pasada (todo lo que había quedado abierto)**: (1) Cerrar con diferencia pide una segunda confirmación con el monto ("Vas a cerrar la caja con un faltante de $X…"), sin inventar umbral: se dispara ante cualquier diferencia; (2) Historial muestra "% del esperado" bajo cada diferencia (escala sin definir tolerancia de negocio); (3) Abrir pierde los 4 KPI redundantes (Responsable y hora pasan a una línea bajo el título); (4) en Index las filas/tarjetas "En uso" ya no repiten "Ver turno": apuntan a la tarjeta de "Cajas abiertas ahora" ("Ver arriba"); (5) Cerrar enlaza a la calculadora por denominación del detalle (`#conciliacion`, ahora las pestañas aceptan hash); (6) el filtro activo de Historial ya se veía (el panel se expande solo con filtros); (7) layout: el título del topbar deja de ser `<h2>` (antes precedía al `<h1>` en todas las pantallas); (8) hallazgos nuevos de la validación por roles: los GET de Abrir/Registrar movimiento/Cerrar no exigían `caja.open/movements/close` (solo el POST) y Registrar/Cerrar mostraban su formulario sobre un turno ya cerrado; ahora exigen el permiso y redirigen al detalle; Index y Detalle solo ofrecen Abrir/Movimiento/Cerrar si el usuario tiene ese permiso.
Últimos retoques: la pestaña Movimientos ya no repite la referencia cuando la descripción la nombra ("Venta COT-…" + enlace) y las tarjetas Top sobrantes/faltantes de Historial no se estiran entre sí.
**Roles validados con cuentas reales en copia de la base**: Cajero (sin acceso a Create/Edit, sin cajas asignadas → mensaje guiado), Vendedor (Historial y turno en solo lectura sin botones de operar, Create/Edit → AccessDenied) y Contador (sin `caja.view` → AccessDenied en todo el módulo). 258/258 tests `Caja*` (+1 nuevo por turno cerrado) y 712/712 con Layout/UiContract/Sidebar.

## Mobile transversal — MOBILE-DEBT-01 (deuda de la auditoría mobile 2026-09-20)

Lote transversal que cierra la deuda restante de la auditoría mobile (101 rutas, 390/360/768).
No es una pantalla: toca `_Layout`, un componente compartido nuevo y CSS por módulo; cada
pantalla afectada sigue con su estado de cierre propio.

- **Nombre de módulo en el header <lg.** `_Layout` ocultaba el `<h2>` (`hidden lg:block`)
  aunque en <lg la sidebar es un drawer y el header es lo único que nombra la pantalla: 20 de
  101 rutas quedaban sin título visible en mobile/tablet (Venta, Cliente, Catálogo, Seguridad,
  Proveedor, Órdenes de compra, …). Ahora se muestra siempre, truncado con `min-w-0`; costo
  vertical cero (el header ya medía 64px). 20 → 2 rutas sin nombre visible (las 2 son
  `Cotizacion/Imprimir`, vista de impresión sin layout).
- **ERP-TABLE-CARDS-01 (componente compartido, opt-in).** `wwwroot/css/erp-table-cards.css` +
  `wwwroot/js/erp-table-cards.js`, cargados desde `_Layout`. Solo actúan sobre
  `<table data-erp-cards>` y solo bajo 640px: la fila pasa a tarjeta y el resto de anchos
  conserva la tabla. Cada `<th>` declara `data-card="title|half|actions|select|hide"`; el JS
  copia a cada `<td>` la etiqueta (`data-label`, leída del `<th>`) y el rol, sin mover nodos,
  y restituye los roles ARIA de tabla mientras el navegador los pierde por el `display`.
  El `<thead>` no se pierde: los `<th>` con controles (botones de orden, "seleccionar todos")
  quedan como franja sobre las tarjetas. Roles de columna: `title` (sube al tope de la tarjeta),
  `half`, `third` (tres cantidades cortas por renglón), `actions`, `select`, `hide`; las filas con
  `colspan` (totales, "cargando", vacío) mantienen las etiquetas del resto de las columnas.
  Aplicado a: Catálogo (Productos, Categorías, Marcas, Historial de precios y Movimientos),
  Proveedor (Index y Details), Órdenes de compra (Index y Create, editable), Cotización/Listado
  y Cotización/Detalles (líneas y medios de pago), Venta/Details (líneas), Seguridad (Usuarios,
  Roles, Auditoría), Tickets, Kardex, Movimientos de stock, Reporte de márgenes, Unidades
  globales y los dos listados del Dashboard. **No** se aplicó a las que ya tienen alternativa
  mobile propia (Venta/Index `mobile-sales-list`, Caja/Historial `hide-mobile`), al desglose de
  IVA de Venta/Details (3 filas de 4 columnas que entran) ni a los editores de propiedades y
  la simulación de precios de Catálogo. Costo asumido: las tarjetas son más altas que las filas
  (Catálogo +1090px con 5 productos en 390); en Kardex el wrapper con scroll interno
  (`max-height`) se anula en teléfono para que el scroll sea el de la página.
- **Hallazgo propio, corregido:** el ordenamiento por columna de Catálogo no funcionaba en
  ningún ancho (el JS buscaba `th[data-sort]` pero el atributo vive en el `<button>` del `<th>`);
  se corrigió en `catalogo-index.js` porque la franja "Ordenar por" de mobile lo expone.
- **Overflow puntual (0 en 390/360/768 al cierre):** `Credito/CuotasVencidas` (3 KPIs con
  `repeat(3,1fr)` inline → `.grid-kpi--3`, apilados en teléfono), `MercadoLibre/Dashboard`
  (`.kgrid` con `1fr` → `minmax(0,1fr)` y 1 columna bajo 560px), `Cotizacion/Detalles` (acciones
  del header sin `flex-wrap`), `Reporte/Morosidad` (header sin wrap a 360), `Seguridad` (header
  full-bleed con `md:-mx-10` sobre un padding de 24/32px: desbordaba 16px a 768 y 8px en
  escritorio; ahora compensa el padding real del layout) y el filtro de Auditoría (5 columnas
  desde `lg`, desbordaba 38px a 1024 → desde `xl`). Tablas de Mercado Libre (`.tbl` dentro de
  `.card{overflow:hidden}` sin wrapper): la card ahora scrollea en X.
- **Fuente de íconos 3.86 MB → 0.77 MB.** `material-symbols-outlined-fill.woff2`: misma fuente
  con los ejes `GRAD=0` y `opsz=24` fijados (los únicos valores que usa el sitio) y `wght`
  acotado a 400–700 (hay un `::after` con `font-weight:900` en Venta/Index), conservando `FILL`
  (las estrellas) y los 6570 glifos/ligaduras. Comparación de 12 pantallas en 1440 y 390:
  idénticas salvo un chevron 1–2px; las demás diferencias también aparecen entre dos cargas de
  la fuente original (contenido dinámico). El original queda en `wwwroot/fonts/` como fuente
  para regenerar (receta en `local-fonts.css`); si se regenera hay que cambiarle el nombre
  (la URL no lleva versión). Caché y compresión: entrada siguiente.
- **Compresión y caché de estáticos.** `Program.cs`: `Cache-Control` explícito (`immutable` con
  `?v=`, 30 días para `/fonts`) y compresión sólo de `text/css`, `text/javascript`,
  `application/javascript` e `image/svg+xml` (`tailwind.css` pesa 230 KB). HTML y JSON quedan
  fuera a propósito: pueden reflejar tokens antiforgery y comprimirlos sobre HTTPS abre BREACH.
  Cubierto por `StaticAssetsCacheHttpTests` (incluye "el HTML no se comprime"). Toma efecto al
  reiniciar la app.
- **Paso Cotizar del wizard en 768–1023px.** Embebido, el cotizador dispone de ~630–750px y su
  banda de 2 columnas (≥38rem) dejaba columnas de ~310–350px: etiquetas partidas ("DESCUENTO %"),
  placeholders cortados y una columna de Productos con 250px contra 500px de Cliente/Condiciones.
  Bajo 46rem de contenedor el host embebido (`#venta-create-page`) apila en 1 columna
  (Productos → Cliente y condiciones → Totales → Resultados); a 900px/1280px conserva las 2
  columnas y `/Cotizacion` standalone no cambia. Costo: +187–240px de scroll a 768/1024.
- **Otros:** `#erp-app-shell` usa `100dvh` (el `h-screen` de `_Layout` era `100vh` y dejaba el pie
  bajo la barra de URL móvil); en teléfono todos los campos a 16px con `!important` (iOS hace
  zoom con <16px; 354 → 0, incluidos los de CSS de módulo con mayor especificidad); en
  pantallas táctiles checkboxes/radios ≥24px, botones/chips chicos y links de una sola línea o
  de solo ícono ≥40px.
- **Validación:** barrido de las mismas 101 rutas en 390×844, 360×800 y 768×1024 antes/después
  (instancia propia en :5199 con el build actual, porque la del usuario tenía la vista de
  Details apuntando a un modelo aún sin compilar): rutas con overflow 4/5/1 → 0/0/0; rutas con
  tabla en scroll 23 → 2 (390; las 2 restantes son las tablas de Caja/DetallesApertura que no
  eran una lista con datos al medir, luego convertidas y verificadas por pestaña); inputs <16px
  354 → 0; controles <36px 500 → 228 y <24px 108 → 26; rutas sin nombre de página 20 → 2;
  0 errores de consola; 0 rutas con status distinto de 200. Filtros de fila (Caja) y ordenamiento
  y "seleccionar todos" (Catálogo) verificados con las filas como tarjetas. 2865/2873 tests
  focalizados; los 8 rojos son los mismos de antes (Venta wizard/Details, trabajo en curso del
  usuario). Pantallas ≥640px sin cambios visuales salvo el header con título (<lg), el filtro de
  Auditoría a 1024–1279 y el paso Cotizar a 768–1023.
- **Deuda que queda:** `/Mora` (500: `Views/Mora/Index` y el resto de las vistas del controller
  no existen; bug funcional ajeno a mobile, excluido a pedido); tablas de editores (propiedades
  y simulación de precios de Catálogo) sin reflow; ~26 controles <24px, casi todos links de
  breadcrumb de una línea; la tabla de productos del wizard pasa a tarjetas también en ≥1280px
  con la columna <736px (decisión pendiente, se dejó como está).

## Proveedor — cierre de módulo `/ui-module proveedores` (2026-09-25, sin commit)

Pantallas: `Views/Proveedor/Index_tw`, `Details_tw`, drawers Nuevo/Editar (ahora `_ProveedorModales` +
`_ProveedorFormFields`, compartidos por Index y Details), eliminar. JS: `proveedor-modal-base.js` (nuevo),
`proveedor-crear/editar-modal.js`, `proveedor-module.js`, `proveedor-index.js`, `proveedor-product-picker.js`.
Método: ux-heuristics (Nielsen/Krug) + Impeccable critique y polish aplicados leyendo sus archivos, **en un
solo contexto** (no se lanzaron sub-agentes: la sesión no los pidió; el detector `impeccable detect` dio 0
hallazgos y no sustituye la inspección visual). QA con Chrome propio (playwright-core) sobre un clon de la
LocalDB en :5199; la base real y la app del usuario no se tocaron.

Defectos reales (build y tests no los mostraban):

- **Pérdida de datos al editar**: `ProveedorService.UpdateAsync` reemplaza TODAS las asociaciones con lo que
  llega, y el drawer del Index no enviaba categorías ni marcas (se borraban en cada edición; el clon tenía 0
  asociaciones). El modal de Details era una copia legacy sin el picker de productos (los borraba) y con fondo
  blanco/títulos invisibles. Ahora hay un único drawer que carga y devuelve productos, categorías y marcas, y
  el editor se niega a abrirse si el picker no está listo.
- **Permisos**: `create/update/delete` de `proveedores` sin enforcement (solo `view` a nivel clase): un
  Contador (solo lectura) veía y podía usar Nuevo/Editar/Eliminar. Ahora `CreateAjax`, `GetEditData`, `EditAjax`
  y `DeleteConfirmed` exigen su permiso y la vista solo ofrece lo permitido (verificado con rol Contador: 0
  botones, llamadas directas 403).
- Copy inventado en el drawer ("el contacto recibe el envío automático de órdenes de compra") y guía de carga
  eliminados; columna "Productos" en realidad mostraba categorías → "Cobertura"; KPI "Deuda" (en rojo aun en $0)
  era la suma de órdenes no canceladas → "Total en órdenes", en neutro; mapa falso en Details retirado.
- Guardar recarga la página y el aviso lo dibuja el servidor (TempData); se eliminó el HTML de filas duplicado
  en JS. Endpoints POST `Create`/`Edit` clásicos sin llamadores retirados.
- UX: filtros automáticos (sin botón Filtrar), foco de la búsqueda restituido, estados vacíos distintos (sin
  proveedores / sin resultados), errores del servidor junto a cada campo con `aria-invalid`, foco atrapado y
  devuelto, aviso de cambios sin guardar (ESC/fondo/Cancelar), guardado con botón bloqueado, mensajes claros para
  403/sesión vencida, error de productos ya no se muestra como "sin productos", el buscador de productos ya no
  se cierra al hacer scroll.
- Tablet/laptop chica: la tabla entra sin scroll hasta 1024px (Editar/Eliminar quedaban fuera de vista).

Matriz de cobertura: VALIDADA (desktop y mobile, 1440/1280/1024/900/768/390/360, overflow 0, 0 errores de
consola/red): Index con datos, vacío sin proveedores, vacío por filtro, filtros automáticos, drawer Nuevo
(errores de servidor, CUIT duplicado, dirty-guard, alta), drawer Editar desde Index y desde Details (persistencia
de productos/categorías/marcas), Details, confirmación y baja (en clon), vista solo lectura (Contador).
NO VALIDADA: baja bloqueada por órdenes/cheques (el clon no tiene órdenes), conflicto de concurrencia
(RowVersion), estado de error de carga del Index (catch del controller), baja de proveedores con datos reales.

Tests: `ProveedorModuloContractTests` (6 casos: permisos, cobertura completa en el drawer, drawer único,
labels). Suite completa 5020/5020 (4 omitidos previos), build 0 errores. Riesgo pendiente: la app corriendo
del usuario necesita reinicio para tomar los cambios de C# (permisos, TempData); Razor/JS/CSS se refrescan solos.

### Proveedor — segunda pasada `/ui-module` (2026-10-13, sin commit)

Hallazgos corregidos: (1) la búsqueda no encontraba un CUIT tal como lo muestra el listado (`30-50268047-8`) ni
términos con espacios sobrantes → `ProveedorService.SearchAsync` recorta y, si el término es solo número con
guiones/puntos/espacios, compara contra los 11 dígitos; (2) el CUIT pegado con guiones quedaba truncado por
`maxlength=11` → el drawer lo normaliza a dígitos al pegar/escribir; (3) el error del CUIT salía duplicado y pegado
("…11 dígitos …11 dígitos numéricos") → `showErrors` descarta el mensaje que es prefijo de otro; (4) el Index no mostraba
las marcas → línea "Marcas: …" en Cobertura; (5) categorías/marcas del drawer sin conteo → "· N seleccionadas";
(6) Ciudad/Provincia/Código postal sin "(opcional)". Test nuevo `Search_PorCuitFormateadoConGuiones…`.
QA real: 1440/1280/768/390/360, alta y edición reales sobre clon de la base (asociaciones preservadas), 0 overflow,
0 errores de consola. Fuera de alcance, sin tocar: título del header cortado en 390px (`_Layout`/`layout.css`, WIP
ajeno), dígito verificador del CUIT y paginación del Index (decisiones de negocio/escala), "Total en órdenes" a verificar.
La baja con bloqueo por OC/cheques y el conflicto de RowVersion siguen NO VALIDADOS.

**Tercera pasada (2026-10-13, misma fecha, `/ui-module` con crítica dual real: Assessment A 27/40 + Assessment B).**
Legibilidad del listado: el link del nombre heredaba un `min-height: 2.75rem` propio del módulo y abría ~30px entre
nombre y CUIT; los íconos de contacto eran de 24px (clases `text-[14px]` inexistentes en el CSS compilado) → con mouse
(`pointer: fine`) se compactan, en táctil se conserva el objetivo de 44px; "Sin contacto/Sin cobertura" pasan a un guion
con `aria-label`; el desplegable de productos pasa a un link a la ficha (`#prov-productos`); fila entera clickeable;
Eliminar separado de Ver/Editar; placeholders con "Ej.:". Index paginado en servidor (`SearchPagedAsync`, 25 por página,
totales del filtro completo, página fuera de rango se corrige). Details: campos vacíos ocultos, "Volver" duplicado y
"Razón social" repetida retirados, total con 2 decimales ("$71,95"). Drawer: aviso NO bloqueante de dígito verificador
del CUIT (el test `Cuit_OnceDigitos_NoExigeDigitoVerificadorAfip` fija que no se exige), cierre de 44px, campos de 16px en
mobile. Fuera de módulo: título del header en mobile (2 líneas, `.header-title`) y badge de Notas con contraste 1.67 →
texto oscuro; `LayoutUiContractTests` buscaba "layout.js" suelto y chocaba con un comentario del layout.
Validado en vivo (clon de la base): baja con OC bloqueada con mensaje, baja sin dependencias, conflicto de RowVersion
(mensaje + drawer abierto + datos tipeados conservados), paginación con 33 registros, 1440/1280/768/390/360, 0 overflow,
0 errores de consola. Suite completa 5422/5422 (4 omitidos). Pendiente conocido: baja con cheque vigente solo cubierta por
test de servicio; selección masiva/exportación y filtro por categoría/marca no se tocaron (producto).

## Stock — cierre de módulo `/ui-module` (Movimientos, Kardex, Inventario global; 2026-09-25, sin commit)

Pantallas: `MovimientoStock/Index`, `MovimientoStock/Kardex/{id}`, `Producto/UnidadesGlobal` (con su pestaña
Movimientos), `MovimientoStock/Create` y el modal de ajuste; el parcial del listado también alimenta la pestaña
Movimientos de Catálogo.

Hallazgos corregidos (todos verificados en navegador):
- **Bug de datos:** Index, la pestaña Movimientos y `ListJson` mostraban la hora en UTC (3 h de diferencia con
  Kardex); ahora todo en hora local. El filtro por fecha del Kardex usa la fecha local.
- **Control falso:** el selector "Promedio pond. / PEPS (FIFO)" del Kardex no calculaba nada; retirado.
  "Exportar" solo imprimía (duplicaba "Imprimir"): retirado; queda "Imprimir / PDF".
- **Copy honesto:** KPIs del Kardex dicen "Total histórico" (no reaccionan a filtros); "Costo promedio" era el
  último costo → "Último costo". Los totales del pie se recalculan con las filas visibles y aparece un
  estado vacío por filtros con "Limpiar filtros". Stats de Index con unidad explícita (movimientos / unidades).
- Chip "Salida" del Kardex pasa a rojo (coherente con su columna y con Ficha); banner de Index al tono info.
- Index: columna "Fuente costo" integrada bajo "Costo total" (la acción "Ver kardex" quedaba fuera de vista
  a 1440px); importes/fechas sin partirse, cifras tabulares.
- Inventario global: subtítulo ya no contradice las pestañas; el vacío sin filtros dice "Todavía no hay
  unidades físicas registradas" (antes "con los filtros actuales"); Estado y los atajos "Solo …" se excluyen
  entre sí (combinarlos daba 0 sin explicación); dropdown de estados con etiquetas legibles; el link de
  fallback del header solo se ve sin JS; la pestaña Movimientos limita a 50 filas, muestra signo y unidades;
  tabs con `aria-controls`, `tabpanel` y flechas de teclado.

Matriz de cobertura: VALIDADA en 1440/1280/768/390/360 (overflow 0, 0 errores de consola/red): Index con datos,
vacío por filtro, modal de ajuste (abre/Esc), Kardex con datos, filtrado, vacío por filtro y limpiar, modal de
ajuste, envío real del ajuste (en clon de DB: 3→5 u, aviso de éxito y fila nueva), Create standalone, Inventario global con datos/vacío/vacío por filtro, pestaña Movimientos (desktop y
mobile), pestaña Movimientos de Catálogo (overflow/consola).
NO VALIDADA: Unidades globales con
unidades reales (la base no tiene ninguna), paginación de Index (12 movimientos = 1 página).

Tests: 331/331 (MovimientoStock, Catálogo, ProductoUnidad), build 0 errores. Riesgo: la app corriendo del usuario
necesita reinicio para ver los cambios de C# (`ListJson`, etiquetas del dropdown); Razor/JS se refrescan solos.

## Tickets — cierre de módulo `/ui-module tickets` (2026-09-25, sin commit)

Pantallas: `Ticket/Index`, `Ticket/Details/{id}`, panel lateral de incidentes, modal de cambio de estado
(individual y masivo), confirmación de eliminar y modal "Reportar incidencia".

Hallazgos corregidos (verificados en navegador, en una clon de la DB):
- **Acciones inalcanzables:** en Index la columna `Acciones` quedaba fuera de vista por scroll horizontal
  (tabla de 1513px) y cada fila medía 253px por 5 botones apilados. Ahora: 6→4 columnas (Reportado y Origen
  pasan a la línea de contexto del ticket), botones solo-icono en una fila y columna fija a la derecha;
  filas de ~99px y sin scroll horizontal ≥1280px; en tablet el Tipo se integra a la fila.
- **Details:** el título quedaba aplastado en ~220px (14 líneas) por las acciones en la misma fila; ahora la
  cabecera va sin hero (§4) con las acciones en su propia fila. Descripción vacía con texto de fallback.
- **Hero + 6 tarjetas KPI** (ocupaban el primer viewport y "1 abiertos" bajo "En curso" confundía) →
  pestañas de estado con contador que además filtran (`?estado=`); chip "últimos 7 días" conserva el
  atajo. El select de Estado del filtro se retira (lo cubren las pestañas).
- Filtros en grilla (una fila ≥56rem del card, dos filas en tablet, 2 columnas en mobile); etiquetas
  "Creado desde/hasta"; búsqueda accesible.
- Barra de selección masiva `sticky` (antes quedaba fuera de vista al seleccionar filas del medio).
- Errores y copy: la transición inválida masiva ahora dice "El ticket #4 no puede pasar de Cancelado a En
  Curso. No se modificó ningún ticket." (antes `'Cancelado' → 'EnCurso'`); el modal de estado deshabilita los
  estados no permitidos y ya no usa eyebrow ni jerga ("El backend actual…"); etiquetas de acción unificadas
  entre Index/Details/panel (Marcar en curso / Marcar resuelto / Reabrir / Cancelar).
- "Reportar incidencia": validación con foco en el campo con error y `aria-invalid`, orden de errores igual al
  del formulario, foco/acento del sistema (antes azul legacy); el listado se recarga tras crear.
- Panel: al cerrarlo tras un cambio recarga Index/Details (mostraban el estado anterior); fechas 24 h;
  adjuntos < 1 KB en bytes (antes "0 KB").
- Toasts con `role="status"/"alert"`.

Matriz de cobertura: VALIDADA en 1440/1280/1024/768/390/360 (overflow de página 0, 0 errores de consola/red):
Index con datos, tabs, filtros, vacío por filtro, paginación (2 páginas), cambio de estado individual,
resolución sin descripción (error) y con descripción, cambio masivo (éxito y rechazo transaccional), selección
masiva sticky, eliminar real (clon), Details en Pendiente/En curso/Resuelto con checklist, adjunto y resolución,
panel (abrir/Esc/estado/checklist/adjunto/resolución) en desktop y mobile, modal de estado desktop/mobile,
modal Reportar incidencia (validación y alta real).
También VALIDADA: variante solo-lectura (usuario con solo `tickets.view` en la clon: sin casillas, barra masiva,
estados ni eliminar; Details y panel de solo lectura; POST directo a `CambiarEstado`/`Eliminar` sin efecto),
Details en Cancelado, estado vacío sin filtros (base real) y emulación táctil (`pointer: coarse`, objetivos de
44px, sin overflow). NO VALIDADA: botones solo-ícono en hardware táctil real (solo emulado).

Datos: la LocalDB real tenía un ticket con `Id = 0` (insertado a mano; la app descarta ids ≤ 0, así que no se
podía gestionar). Se marcó `IsDeleted = 1` (reversible). Decisión de diseño mantenida: acciones de fila como
íconos con `title` + nombre accesible (Eliminar separado al borde); la crítica los marcó como reconocimiento
débil y se aceptó por densidad, con etiqueta visible en tarjeta mobile y 44px en táctil.

Fases: contexto → ux-heuristics → Impeccable critique (dual-agent: A diseño 28/40 sin P0, B mecánico: 0 overflow,
0 contraste, 0 sin nombre accesible, 0 errores; 3 mejoras aplicadas: casillas 24px, pestañas 44px en táctil,
ficha sin Estado/Tipo duplicados) → implementación → QA visual → Impeccable polish → QA final. La primera
pasada de critique fue inline y posterior a la implementación; se repitió formalmente con sub-agentes.
Detector de Impeccable: 0 hallazgos. Tests: 2 nuevos
(`TicketServiceEstadoMasivoTests`) + `LayoutUiContractTests` (58/59; el rojo es `Layout_TieneNavItemDashboard`
por cambios ajenos en `_Layout.cshtml`), build 0 errores. Riesgo: la app corriendo del usuario necesita
reinicio para ver el mensaje nuevo de `TicketService`; las vistas no dependen de C# nuevo (verificado: :18787 responde 200) y Razor/JS/CSS se refrescan solos.

### OrdenCompra/Details + Recepcionar unificados (2026-09-25)

Recepcionar deja de ser una pantalla: vive en Details cuando la orden es Confirmada/En tránsito
(columnas Pendiente y A recepcionar, panel lateral con resumen, avance y "Confirmar recepción" encima de
"Cambiar estado"). `GET /OrdenCompra/Recepcionar/{id}` redirige a Details; los errores del POST vuelven a Details.
Los inputs de la tabla se asocian a un `<form>` aparte con `form="form-recepcionar"` (evita forms anidados
con el de Cambiar estado).

- *Validado (clon de la LocalDB):* recepción parcial (67 %, pasa a En tránsito) y completa (Recibida, sin
  panel ni inputs), tope por producto, modal de confirmación, redirect de la ruta vieja, error al
  recepcionar una orden Recibida; 1440/1024/768/390 sin overflow de página; 41 tests de OrdenCompra verdes.
- *NO validado:* rol sin permiso `receive` (el panel se muestra igual y el POST lo rechaza el servidor,
  mismo comportamiento que el botón previo); orden con varios productos.

## Seguridad — `/ui-module seguridad` (2026-09-30, sin commit) — REQUIERE AJUSTE (cierre formal pendiente)

Pipeline completo sobre `Seguridad/Index` (4 pestañas), `RolDetails`, `EditUsuario`, `/Seguridad/Auditoria`
(legacy) y los modales inyectados. QA real en una instancia propia (:5199) sobre un clon de la LocalDB
(la app del usuario tenía C# viejo y el Razor WIP, por eso daba 500 en Permisos de Rol).

**Hallazgos reales (medidos en el render, no inferidos):**

- Usuarios: 6 acciones apiladas en una columna de 101px → filas de 295px y columna Acciones cortada.
  Ahora filas de ~65–91px, acciones en una fila (desktop) o 2 filas de 2rem (contenedor angosto), columna
  fija a la derecha; Nombre completo + Email + Sucursal pasan a la celda del usuario.
- Las pestañas saltaban de posición según la pestaña (y=195/195/323/305) y en mobile quedaban bajo el
  fold; "Nuevo usuario"/"Nuevo rol" quedaban fuera de pantalla dentro del scroll de pestañas. Ahora un
  único `_SeguridadTabNav` (nav + `aria-current`) en la primera fila del card y la acción primaria en la
  toolbar (primera en mobile). Reemplaza 4 copias del markup y el header hero de `Auditoria_tw`.
- Permisos de Rol: cambiar de rol o salir descartaba ediciones sin aviso y "Guardar" estaba solo arriba de
  una matriz de 32 módulos → barra de guardado fija con conteo, Descartar, confirmación al cambiar de rol
  y `beforeunload`. "Cargar matriz" (verde, competía con Guardar) queda solo como fallback sin JS.
- Auditoría: paginación falsa (botones disabled + "1") sobre una consulta sin tope → paginación real
  server-side (25 por página, filtros en la URL, página fuera de rango clampeada); el mismo total
  aparecía 5 veces → uno solo; `ConsultarEventosAsync` acepta `skip`/`take` opcionales y devuelve
  `TotalRegistros` (compatible: sin `take` devuelve todo). `/Seguridad/Auditoria` redirige a la pestaña.
- Botones sin permiso (Nuevo usuario, Editar, Desactivar, Contraseña, Eliminar, Guardar/Copiar permisos)
  llevaban a 403 → se resuelven en el servidor por permiso de cada acción; pestañas según
  `TabPermissions`; matriz de solo lectura con motivo si falta `roles.assignpermissions`.
- "Último acceso" decía "Nunca" para todos porque `UltimoAcceso` no se escribe en ningún flujo de login:
  la columna aparece solo si algún usuario tiene dato.
- Acciones en lote Desactivar/Bloquear y Desactivar rol sin confirmación → confirman con la cantidad de
  usuarios afectados.
- RolDetails/EditUsuario: eyebrow repetido, tiles de relleno ("Cobertura RBAC", "Contacto OK", copy que
  se repetía por cada rol) retirados.
- Verificado y descartado: los modales sí tienen `role="dialog"`/`aria-modal`, foco inicial y retorno de
  foco (mecanismo global).

**Superficies y viewports.** Validadas en 1440x900, 1280x720, 1024x720, 768x1024, 390x844 y 360x800 (sin
overflow horizontal, 0 errores de consola): Usuarios, Roles, Permisos de Rol (sin rol, con rol, cambios
sin guardar, comparación, solo lectura), Auditoría (datos, paginación, vacío), RolDetails, EditUsuario,
redirect de `/Seguridad/Auditoria`, modales Crear/Editar/Duplicar rol, Copiar permisos, Crear usuario,
Bloquear, Contraseña, Acción masiva, y roles restringidos (`administrador` sin `*.delete`; `contador`
solo con `roles.view`). Acciones reales ejecutadas solo en el clon (editar/duplicar/desactivar/eliminar rol,
bloquear/desbloquear usuario, editar usuario, guardar permisos).

**Tests.** 5 nuevos de paginación en `SeguridadAuditoriaServiceTests` + 2 de redirect en
`SeguridadControllerAuditoriaRedirectTests`; 22/22 verdes. Barrido focalizado
(Seguridad/Usuario/Rol/Contract/Layout/Ui): 1569/1571, los 2 rojos son de Cotización
(`Layout_TieneAccesoSeparadoACotizacion` por el WIP de `_Layout.cshtml`, y
`ClienteSeleccionado_NombreSinDniDuplicado`), ajenos a este módulo.

**Gates (actualizado 2026-09-30).** `impeccable critique` re-ejecutado en modo dual-agent (A: revisión de
diseño, B: detector + overlay en navegador): 27/40, 0 P0/P1; snapshot en `.impeccable/critique/`. Detector CLI
0 hallazgos; overlay con anti-patrones mayormente de CSS/layout global (animación de propiedades de layout,
sombras) y un salto de heading h3→h5 en el modal de confirmación compartido (`_ConfirmModal.cshtml`, fuera de
alcance). Corregido tras el critique: "Último acceso" truncado (ahora columna secundaria + línea inline en
contenedor angosto, sin overflow en 1440–360). Abiertos (P2/P3, sin tocar): acciones por fila solo con ícono
(6), Bloquear vs Desactivar sin explicación, EditUsuario plano, búsqueda después del CTA en mobile.

**Bug real hallado al validar RowVersion.** `EditUsuario` pisaba cambios ajenos (último guardado ganaba):
`UsuarioService.UpdateUsuarioAsync` ahora compara el `RowVersion` de forma explícita y devuelve conflicto;
2 tests nuevos. Verificado en navegador (dos pestañas: la vieja recibe "El usuario fue modificado por otro
usuario…", recargar y guardar funciona). Nota: registrar `UltimoAcceso` en el login también mueve el
`RowVersion`, así que editar a un usuario que inicia sesión mientras tanto da conflicto (correcto).

**Sin validar / deuda.** Error de carga del Index (no reproducible de forma segura).
`UltimoAcceso` se registra en el login (`Login.cshtml.cs`, best-effort); `ToggleRolActivo` rechaza desactivar
SuperAdmin o un rol propio del usuario actual; la pestaña Permisos de Rol contiene WIP ajeno ("Comparar
roles", sin tests ni commit) que se preservó sin tocar su lógica.

## Inventario — modernización integral (2026-11-27, rama `task/inventario-modernizacion-20261127`; aprobada visualmente el 2026-11-28)

Reabre las pantallas de Inventario y reemplaza el cierre "Stock" del 2026-09-25 en lo visual.

- **Alcance:** Catálogo (productos, categorías, marcas, alertas, movimientos) con una sección por URL;
  diálogos de producto, categoría, marca, comisión, historial, ajuste masivo y movimientos; ficha de
  inventario; unidades por producto, global e historial de unidad; movimientos, alta y Kardex (con
  impresión); alertas; lotes de precios; listas de precios.
- **Componentes:** `wwwroot/js/inventario-ui.js`, `wwwroot/css/inventario-ui.css`,
  `wwwroot/css/inventario-pantallas.css` (solo tokens). Reglas nuevas en `ERP-UI-STANDARD.md` §10.
- **Validado:** axe (WCAG 2.1 AA) sin violaciones en 21 pantallas y 9 diálogos; sin desborde a 1440, 1024,
  768, 683 y 390 px; foco visible con Tab; escenarios CSP Enforce del Catálogo y recorrido por 7 roles en
  Chromium, Firefox y WebKit; `e2e/listas-precios-flujo.spec.js`; PDF del Kardex.
- **NO VALIDADA:** lector de pantalla real; dispositivo táctil físico; venta y devolución de una unidad
  serializada desde el navegador (solo pruebas automatizadas); publicación efectiva en Mercado Libre
  (solo la apertura del borrador).
- **Pendientes de decisión (sin cambiar reglas de negocio):** aplicar un lote con vigencia futura cierra
  el precio actual en el momento; los filtros por fecha de movimientos y alertas pueden comparar contra
  la fecha UTC.

## Regla para mantener estos documentos

Al cerrar una pantalla:

1. actualizar la tabla y el resumen de esta página;
2. actualizar `ERP-UI-STANDARD.md` únicamente si apareció una regla reusable nueva;
3. no agregar detalles específicos que no generalicen (datos de una corrida de QA,
   cantidades, usuarios de prueba);
4. una pantalla cerrada no se rediseña de nuevo salvo regresión demostrada.

## ConfiguracionPago / MediosPago + CreditoPersonal — unificación (CONFIGPAGO-UNIFICACION-01, 2026-09-25)

- **Una sola ventana:** ambas pantallas comparten título "Configuración de pagos" y la barra de pestañas
  `Views/ConfiguracionPago/_ConfiguracionPagoTabs.cshtml` (Medios de pago | Crédito personal). Cada una conserva
  su URL, su formulario y su contrato backend (fusionarlas en un solo formulario habría mezclado un POST global
  con ~20 acciones AJAX/POST independientes sin ganancia real).
- **MediosPago:** 4 cards de métricas → una fila de chips compactos (en mobile ocupaban una pantalla entera);
  se retira la leyenda de chips "-5% / 0% / +5%" (duplicaba el subtítulo); `confirm()` nativo de "Eliminar
  método" reemplazado por `TheBury.confirmAction` (`data-confirm`); el acceso a Crédito personal también se ve
  en modo solo lectura; nota de tarjeta quitada sin `border-left` de 3px.
- **CreditoPersonal:** 7 secciones → 5 (Resumen, Recargos y cuotas, Límites por puntaje, Perfiles, Punitorios);
  "Semáforo" pasó a sub-bloque de Recargos y cuotas (sin `<details>`: un input inválido oculto bloquea el submit);
  "Reglas canónicas" pasó a un `<details>` del Resumen en lenguaje llano; se eliminaron los rótulos "Sección N" y
  la numeración; texto técnico (`PuntajesCreditoLimite`, `ClienteAptitudService`) reemplazado por lenguaje llano
  (contrato `CreditoPersonalConfigUiContractTests` actualizado deliberadamente); "Guardar configuracion" →
  "Guardar cambios"; Escape ahora cierra también "Agregar cuota" (antes solo "Nuevo perfil"), foco inicial,
  foco atrapado y retorno de foco en ambos modales; el hash `#sN` ya no deja el encabezado con pestañas fuera de vista.
- **Ids preservados:** `s1..s4`, `s7`, `data-target`, formularios y `name` de campos (e2e `configuracion-punitorio` usa `#s7`).
- **Cierre de críticas (mismo día):** cabecera idéntica en ambas pestañas (`.cfgpago-crumb/title/sub` en el partial de
  pestañas; se retiró el CSS `payments-title/subtitle/breadcrumb`), tildes en títulos/nombres de medios y "Límites reales
  por puntaje", copy "canonical" reemplazado, "Volver" duplicado en solo lectura retirado, aviso `beforeunload` al salir de
  Crédito personal con cambios sin guardar, labels de MediosPago asociados por `for/id` (script, también tras el reemplazo
  AJAX del panel), targets táctiles ≥44px (pestañas y `.pay-*` en ≤700px), reset del scroll del hash `#sN`.
- **Validación:** 483/483 tests (`CreditoPersonal|ConfiguracionPago|ConfiguracionPunitorio`); QA Playwright propio en
  1440/1280/768/390/360, 0 overflow, 0 errores de consola/requests; guardado real de Crédito personal (gastos, semáforo,
  cuota nueva, perfil nuevo, validación nativa) y e2e `configuracion-punitorio` 14/14 en un clon de la BD (:5199, ya
  eliminado). Impeccable critique con dos evaluaciones aisladas (A: 25/40; B: detector 0 hallazgos, contraste y foco OK).
- **Deuda cerrada:** importes de "Límites por puntaje" con lectura `= $ 1.234.567` debajo del input (el valor enviado no cambia);
  Perfiles aclara que su rango de cuotas es propio del perfil (lo consume `CreditoConfiguracionHelper`) y no cambia los planes
  globales; `GuardarCreditoPersonalAsync` trata un perfil con Id 0 y nombre existente como edición (test nuevo) en vez de
  insertar un duplicado; cabecera y pestañas quedan en la misma posición en ambas pantallas.
- **Nota:** el e2e de punitorios crea versiones append-only y no es idempotente entre proyectos/viewports: correrlo siempre
  sobre un clon de la BD y de a un proyecto.

### CONFIGPAGO-CREDITO-VISTA-01 (2026-09-25) — refactor de vista de Crédito personal

- **Cabecera compartida compacta** (`_ConfiguracionPagoTabs` + ambas pantallas): sin breadcrumb (duplicaba título y sidebar), h1 1.35–1.75rem, subtítulo sin `min-height` reservado; Crédito personal pasó de ~230px a ~155px de cabecera y en mobile las acciones son una fila con scroll horizontal.
- **Navegación de secciones:** la columna lateral de 220px (y el `<select>` "Ir a" en mobile) se reemplazó por una sola barra de pills bajo la cabecera (wrap ≥640px, scroll con fade <640px); el contenido usa todo el ancho. `data-target`, ids `s1..s4/s7` y hash `#sN` intactos.
- **Sin tarjetas anidadas:** las secciones ya no son una tarjeta con icono grande; el encabezado es título + una línea + acción.
- **Recargos y cuotas:** los tres avisos redundantes (planes activos ×2, fallback) y el párrafo de 5 líneas pasaron a un único estado + dos `<details>` ("Cómo se aplican estos valores", "Cómo se calcula el recargo de un plan"); los planes son filas tipo tabla con una sola cabecera de columnas (Plan | Recargo total | Cuotas sin recargo) en vez de tarjetas con la etiqueta repetida; en <1024px se apilan.
- **Perfiles:** los acordeones `<details>` pasaron a filas tipo tabla (Nombre | Tasa | Gastos | Mín. | Máx. | Orden | Estado + descripción) con cabecera única en >=1280px, grilla de 6 columnas entre 640 y 1279px y apilado en mobile; todos los campos quedan editables sin expandir. Nombres de inputs y binding intactos (crear, editar y activar/desactivar perfil verificados con persistencia real en un clon de la BD, ya eliminado).
- **Límites por puntaje:** filas tipo tabla (Puntaje | Límite | Equivale a | Estado) con cabecera única en >=1024px, apiladas en mobile; persistencia (monto y activo) verificada en clon. **Punitorios:** formulario de nueva versión en una fila de 4 campos (vigencia, porcentaje, período, gracia) con "Activa" y la regla fija de prorrateo como texto; tildes corregidas; historial y e2e intactos (14/14).
- **Barra de guardado:** sólida, no se muestra en Resumen (solo lectura) ni en Punitorios (form propio), en <1024px baja al borde y en mobile solo botones.
- **Contrato de test actualizado deliberadamente:** `ConfiguracionPagoGlobalAdminViewTests` pedía el texto del breadcrumb "Configuracion global de pagos"; ahora pide el h1 "Configuración de pagos".
- **Medios de pago (misma tarea):** el desfase de ~20px entre pestañas era preexistente (`.payments-page` con `padding: 1.25rem` y shell de 1240px ya en HEAD); se alineó el shell de Medios de pago con el de Crédito personal (mismas x/y de cabecera en los 6 viewports, 0 overflow, 0 clipping).
- **Accesibilidad:** `aria-current` + subrayado/negrita en la sección activa (no solo color), anillo de foco en `.cp-field`, `scroll-margin` para que un control inválido enfocado y su mensaje queden sobre la barra sticky (verificado 1440/1024/768/390/360). Tab/Shift+Tab, Space en checkboxes, Enter/Space en `<details>`, modales (foco atrapado, Escape, retorno de foco) y labels verificados.
- **Validación:** 484/484 tests (`CreditoPersonal|ConfiguracionPago|ConfiguracionPunitorio`) y Release build 0 errores tras el último cambio; e2e `configuracion-punitorio` 14/14 (1 skip por diseño) en 1366x768, 768x1024 y 360x740, cada uno sobre un clon limpio de la BD; persistencia real en el clon (gastos, recargo explícito, recargo 0, herencia vacía, activo/inactivo, cuotas sin recargo, semáforo, límite por puntaje: POST 302 + recarga con los valores guardados); QA Playwright propio en 1440/1280/1024/768/390/360 × 5 secciones, 0 overflow, 0 errores de consola/requests. El clon se eliminó.
- **Deuda:** los importes de "Límites por puntaje" siguen siendo `type=number` (contrato de binding).

## Tickets QA 27 y 29 — Proveedor, Orden de compra y modal de Producto (2026-10-01, sin push)

Corrección de los reportes de QA con el pipeline `/ui-module` aplicado sobre lo tocado: `ux-heuristics`, Impeccable critique en
**modo dual** (A: revisión de diseño, B: detector + evidencia medida, dos agentes aislados), implementación de los hallazgos,
QA Playwright propia en 1440/1024/390 y pasada final. El pulido (`reference/polish.md`: foco, estados, formato, copy, contraste) se aplicó junto con la implementación de la crítica, no como una fase separada. Puntaje de A: 26/40 (Acceptable, 65 %) antes de las correcciones; B: detector
0 hallazgos en `OrdenCompra/Index`, `OrdenCompra/Create` y `Proveedor/Details`, 0 errores de consola, 0 requests fallidos, 0 overflow,
contraste ≥ 6,76 en todas las pantallas. En `Catalogo/Index` el detector marca los `border-l-4` de los encabezados de sección de los
modales (preexistentes en todo el módulo) y un falso positivo (texto casi negro sobre ámbar).

**Cambios de producto**

- **OrdenCompra/Create** (`ordencompra-form.js`): el bloqueo proveedor↔producto era una regla correcta (el servidor exige producto
  asociado) aplicada sin explicación. El buscador avisa qué productos coinciden pero no están asociados (con enlace a la ficha); "sin
  proveedores para este producto" es un aviso fijo con enlace "Ir a Proveedores" y copy corregido ("o elegí otro producto", ya no
  "quitalo de la orden"); elegir un producto lleva el foco a Cantidad; los importes visibles usan formato `es-AR`
  (`$ 1.234,50`). Corrección (UI 2, verificada): los hidden que viajan al servidor llevan **coma** decimal y dos decimales, sin
  miles (`1234,56`); `DecimalModelBinder` acepta coma o punto sin depender de la cultura. Los `type="number"` visibles entregan punto,
  pero no se envían.
- **OrdenCompra/Index**: botón "Proveedores", filtros Marca y Producto, columna Marca, avance de envío por fila con confirmación
  (tono primario, "Avanzar envío / Confirmar envío", dice de qué estado a cuál y que se puede revertir desde el detalle), botones según
  permisos; relleno de celdas reducido (la tabla desbordaba ~70px en 1440 y cortaba Acciones).
- **Proveedor/Details**: columnas Marca y Categoría, botón Editar por fila (`productos.view` + `productos.edit` + acceso al Catálogo)
  que abre `/Catalogo?editarProducto={id}`; se quitó el pie que repetía "N productos asociados".
- **Proveedor / drawer Editar** (`proveedor-product-picker.js`): elegir un producto tilda su marca y categoría, lo anuncia (`aria-live`,
  nombra marca y categoría) y acerca lo tildado a la vista dentro de su lista; el buscador es un combobox (`role=combobox/listbox/option`,
  ↑ ↓ Enter, Enter ya no envía el drawer); avisa "Mostrando 25 de N" cuando corta; contador en singular.
- **Catálogo / modal Editar producto**: `Producto.PorcentajeIVACompra` (decimal(5,2) nullable, migración `AddProductoPorcentajeIVACompra`,
  null = no informada → 21 %) se persiste y reabre; rótulo "IVA del precio de compra" con ayuda en lenguaje de negocio; el desglose
  muestra importes `es-AR`; textos "precio base" sin jerga; 25 etiquetas asociadas con `for=`, y `aria-label` en el interruptor
  "Producto activo" y en los controles de características (antes ~28 controles sin nombre accesible).
  `UpdateAsync` no pisa `UnidadMedida` ni borra la alícuota de compra cuando el flujo no la envía.
- **Modal de confirmación compartido** (`shared-ui.js`, usado por todo el ERP): ahora mueve el foco al diálogo ("Cancelar", o la nota
  si se pide), retiene Tab y devuelve el foco a quien lo abrió; admite `options.title/confirmLabel/tone` (por defecto sigue siendo la
  confirmación roja de siempre; verificado en Catálogo y Caja que las llamadas clásicas y con nota no cambian ni heredan opciones).
- **Seguridad**: `ProductoController.GetJson` exige `productos.view` (antes lo leía cualquier usuario autenticado y devolvía costos y
  precios); el Catálogo no ofrece Editar sin ese permiso.

**Validación (copia de la LocalDB, ya eliminada, migración aplicada al arrancar):** guardado real del proveedor con producto nuevo, creación
de una orden, guardado del modal de producto desde Productos asociados (stock actual y unidad `KG` intactos), IVA de compra 10,5 %
guardado y reabierto con el desglose correcto, confirmación del avance de envío (cancelar no cambia el estado; confirmar sí), foco
atrapado (12 Tab, 0 fugas) y devuelto, filtros Marca/Producto, selector con teclado, `contador` (solo ver proveedores y órdenes): sin
botones de escritura, `/OrdenCompra/Create` → AccessDenied, POST directo a `CambiarEstado` rechazado con la base sin cambios, `GetJson`
rechazado para `contador` y `gerente`. 1440/1024/390 sin overflow de página, 0 errores de consola.

**Deuda de la crítica resuelta en pasadas posteriores (2026-10-01)**

- "Agregar producto" queda bloqueado (`aria-disabled`, sin agregar la fila) cuando ningún proveedor tiene el producto; el aviso fijo con enlace sigue explicando por qué.
- El listado de órdenes marca "Vencida" (texto rosa) en la fecha de entrega de órdenes Enviada/Confirmada/En tránsito con entrega anterior a hoy; fechas en `dd/MM/yyyy` y badge `nowrap`: "EN TRÁNSITO" ya no se parte y no hay overflow en 1440.
- Dropdown del buscador de la orden: los nombres largos se parten en vez de truncarse (con `title`).
- Modal Crear/Editar producto en <640px: solapas con padding menor y degradado a la derecha que indica que hay más (CSS plano en `catalogo-module.css`; tailwind.css no se regenera).
- Foco del modal "Editar producto" medido: 45 Tab sin salir del modal, Escape cierra.

- Objetivos táctiles de 44px en Orden de compra (listado: acciones, filtros y botones; Crear: campos y botones), Proveedor (listado: acciones, filtros, enlaces de contacto; drawer: casillas con fila de 44px y casilla de 20px). CSS plano en `ordencompra-module.css` / `proveedor-module.css` acotado a esas pantallas; el estándar global del ERP (40px) no se tocó. Medido en 1440: 0 elementos interactivos < 44px en esas pantallas.
- Corte de 25 resultados reproducido con 30 productos sintéticos en la copia de QA: "Mostrando 25 de 30. Escribí más para acotar la búsqueda."

**Deuda: ninguna abierta en este alcance.**

Estado: **LISTO PARA COMMIT** para este alcance (fases formales ejecutadas, sin superficies relevantes en NO VALIDADA); la deuda de
arriba es explícita y no bloquea.

## Reporte/Index (hub de reportes) — `/ui-module` 2026-10-02

Pantalla: `Views/Reporte/Index_tw.cshtml` (única vista tocada; sin cambios de backend, rutas ni contratos).

- **Hallazgos (ux-heuristics + critique, detector `impeccable detect` sin findings):** (P1) el `h1` "Reportes" repetía el título del header de la app; (P1) la tarjeta "Movimientos valorizados" se mostraba a quien no tiene `reportes.stock` y llevaba a un 403 (el controller exige ese permiso); (P2) ícono centrado con texto alineado a la izquierda (alineación rota), sin indicio de navegación; (P2) ancho `max-w-5xl` distinto de los reportes (`max-w-7xl`), el contenido "saltaba" al entrar.
- **Cambio:** h1 → `sr-only`; grid auto-fill (3 columnas desde ~1440; `lg:grid-cols-3` queda pisado por una regla `sm:` posterior del tailwind.css precompilado); lista semántica `<ul>` de 6 tarjetas con ícono en tile, título, descripción y flecha; `max-w-7xl`; tarjeta de Movimientos condicionada por `User.TienePermiso("reportes","stock")`. Mismos destinos (`asp-action`), mismos textos.
- **QA real (Playwright, LocalDB, admin):** 1440×900, 1280×720, 1024×720, 768×1024, 390×844, 360×800 sin overflow horizontal (scrollWidth = innerWidth), 0 errores de consola; foco por teclado visible.
- **NO VALIDADA:** variante sin `reportes.stock` (ningún rol sembrado la produce: Gerente/Contador tienen todas las acciones de `reportes`; sólo se alcanza con un rol personalizado). Lógica verificada por lectura de código, no renderizada.
- Estado: **REQUIERE AJUSTE** únicamente por esa variante pendiente.

## Identity / Login + Lockout — `/ui-module` 2026-10-03

Pantallas: `Areas/Identity/Pages/Account/Login.cshtml` (paso usuario/contraseña y paso Términos), nueva `Lockout.cshtml(.cs)` (reemplaza la página por defecto de Identity UI) y `wwwroot/css/standalone-tokens.css`. Sin cambios en `Login.cshtml.cs`, políticas de bloqueo, rutas ni contratos de binding.

- **Hallazgos (ux-heuristics + critique degradada, detector: sólo "overused-font"/Inter, falso positivo — es la fuente del ERP):** (P1) tras 5 intentos fallidos `Login` redirige a `/Lockout`, que era la plantilla por defecto en inglés, sin estilos ("Locked out"); (P1) "¿Olvidaste tu contraseña?" llevaba a `/ForgotPassword` por defecto: inglés, sin estilos, pide email (el login es por usuario) y no hay `IEmailSender` registrado, o sea que no puede entregar nada; (P2) el placeholder `••••••••` parecía una contraseña ya escrita; (P2) tras un error el foco quedaba en `body` y los campos inválidos no tenían `aria-invalid`/`aria-describedby` ni borde de error; (P2) "Recordar usuario" en realidad persiste la sesión (`RememberMe`); (P2) ojo de contraseña de 24px y "Olvidaste…" de 16px de alto (táctil); (P2) contraste: footer 3.79:1 y placeholder 4.29:1; (P3) token antiforgery duplicado y 24px de asimetría en la card por `space-y-6` con inputs ocultos al final; (P3) "Iniciar Sesión" vs "Iniciar sesión".
- **Cambio:** enlace a ForgotPassword retirado y unificado con la línea "¿Olvidaste tu contraseña o no tenés acceso? Contactá al administrador."; `Lockout` propia (misma shell que Login, copy en español, minutos tomados de `IdentityOptions.Lockout`, CTA "Volver a iniciar sesión"); foco inicial (campo inválido → contraseña tras credenciales incorrectas → usuario con puntero fino); `aria-invalid`/`aria-describedby` + borde de peligro; "Mantener sesión iniciada"; ojo 40px y fila de recordar 44px; contraste footer 7.42:1 y placeholder 6.2:1; forms `flex flex-col gap-6` sin token manual duplicado (queda el del tag helper: 1 token por form, verificado en DOM).
- **QA real (Playwright, instancia propia :5199 desde `bin/valrun`, ya detenida y borrada):** 1440×900, 1280×720, 768×1024, 390×844, 360×800; sin overflow horizontal; 0 errores de consola; estados vacío (errores de campo), credenciales incorrectas (usuario inexistente, no bloquea cuentas reales) y Lockout renderizados; orden de tab y foco visible en ojo. Tests: `Login|DesafioALosDioses|TerminosCondiciones|StaticAssetsCache` 26/26.
- **NO VALIDADA:** (a) paso "Términos y Condiciones" (renderizado) — requiere un usuario válido sin aceptación vigente; los forms de ese paso comparten los cambios (flex-col, token, aria) y sus POST están cubiertos por los tests anteriores, pero no se vio en pantalla; (b) redirección real a Lockout por bloqueo de una cuenta (destructivo sobre usuarios reales; se validó la página por URL directa). 1280×720: la página scrollea ~95px (footer bajo el pliegue), ya ocurría antes; el formulario completo es visible.
- **Fuera de alcance / deuda:** `/ForgotPassword` y `/ResetPassword` siguen siendo las páginas por defecto en inglés (inalcanzables desde la UI); definir si se implementa recuperación real (requiere `IEmailSender`) o se desactivan.
- Estado: **REQUIERE AJUSTE** únicamente por las dos superficies NO VALIDADAS.

## Documentos (sistema documental configurable) — pantallas nuevas, 2026-10-04 (sin commit)

Pantallas nuevas (no existían; no reabren ninguna pantalla cerrada): `Views/DocumentosConfig/*` (Plantillas, PlantillaEdit con vista previa e historial de versiones, Reglas, ReglaEdit con editor de condiciones, Paquetes, PaqueteEdit, Tipos, TipoEdit, Variables), `Views/Documento/Index` (documentos emitidos) y el panel `DocumentosOperacion` (ViewComponent) insertado en `Venta/Details`, `Credito/Details` y en el resultado de `Credito/PagarCuota`. Sin cambios de reglas de negocio de ventas/créditos; el comportamiento de generación de contrato se documenta en `docs/sistema-documental.md`.

- **Identidad visual:** hoja propia `wwwroot/css/documentos-module.css` sobre tokens de `palette.css` (sin clases Tailwind nuevas: el artefacto está precompilado); tablas en tarjetas en teléfono con el componente compartido `data-erp-cards` (ERP-TABLE-CARDS-01); pestaña "Documentos" en la navegación de Configuración y ítem "Documentos" en el menú lateral (requiere `documentos.view`).
- **QA real (Playwright con Chrome del sistema, instancia propia :5199 sobre un clon de la LocalDB, ya detenida y borrada):** 13 pantallas × 6 viewports (1440×900, 1280×720, 1024×768, 768×1024, 390×844, 360×800) sin overflow horizontal (scrollWidth = innerWidth), 0 errores de consola. Hallazgos propios corregidos durante el QA: (1) los `.sr-only` de la cabecera "Acciones" escapaban del scroll de la tabla y ensanchaban la página a 1024/768 (el wrapper pasó a ser su bloque contenedor); (2) un ciclo de `Include` (Cuota→Crédito→Cuotas) en el contexto de pago rompía el cobro real — lo encontró el cobro en vivo, no los tests; el motor ahora tampoco bloquea un paso por un error inesperado salvo que haya una regla obligatoria.
- **Flujos validados en vivo:** generar contrato+pagaré de una venta a crédito (legado → motor), ver PDF individual y "Ver juntos", reimprimir juntos, firmar el pagaré (→ Firmado), cancelar el contrato con motivo (queda Cancelado como histórico), pagar una cuota real y ver el recibo en el resultado del pago (REC-… asociado a pago, cuota, crédito y venta), editor de reglas (campos filtrados por evento, JSON declarativo generado, guardado), vista previa con datos de ejemplo y con una venta real, foco por teclado.
- **Segunda pasada de QA (2026-10-04, Playwright, instancia propia sobre otro clon, ya borrada):** formularios completos `PlantillaEdit`, `ReglaEdit`, `ReglaNueva`, `PaqueteEdit`, `TipoEdit` y listados a 390 y 360 px: 34/34 comprobaciones, sin desbordes y con objetivos táctiles de 44px (corregido: botones y chips de variables medían 24–36px); textarea de contenido accesible con viewport reducido (teclado en pantalla). Rol Vendedor con permisos por defecto: sin acceso a la configuración (AccessDenied), ve el panel y no ve "Cancelar documento" (8/8). Sin `documentos.view`: `/Documento` bloqueado, sin panel ni ítem de menú, `Venta/Details` conserva la tarjeta informativa del contrato (5/5). Regeneración desde la UI de un contrato importado: usa la plantilla estándar vigente y deja el original como Reemplazado.
- **Unificación en `Venta/Details`:** con `documentos.view` ya no se muestra la tarjeta legada "Documentación contractual" (el panel "Documentos" tiene número, estado y acciones); queda solo para quien no tiene ese permiso.
- **NO VALIDADA:** ninguna superficie relevante.
- Estado: **LISTO PARA COMMIT** (fases de QA ejecutadas, sin superficies en NO VALIDADA).

### Documentos — seguimiento de pendientes (2026-10-04, sin commit)

Pantallas/superficies: `DocumentosConfig/Empresa` (nueva), botón "Presupuesto" y panel "Documentos" en `Cotizacion/Detalles`, recuadro de firma manuscrita en el panel de documentos, constancia de entrega en `Venta/Details`.

- **QA real (Playwright, Chrome del sistema, instancia propia sobre un clon de la LocalDB, ya borrada; login admin / Admin123!):** `Empresa` a 1440, 1024, 390 y 360 px sin overflow; guardar y error de negocio (nombre vacío); el editor de contrato anterior refleja la empresa. Cotización: Presupuesto abre el PDF, segundo pedido devuelve el mismo documento, panel con `PRE-…`. Firma: dibujo con el mouse en el recuadro, registro → Firmado "con firma manuscrita", PDF generado; a 390 px el recuadro entra en pantalla y no hay overflow. Marcar Entregado emite la constancia. 20/20 comprobaciones, 0 errores de consola.
- **NO VALIDADA:** el dibujo con el dedo en un dispositivo táctil real (se probó con el mouse; el recuadro usa Pointer Events con `touch-action: none`).
- Estado: **REQUIERE AJUSTE** únicamente por esa superficie NO VALIDADA (dedo en dispositivo táctil real).


## Documento/Index (Documentos emitidos) — corrección visual y UX, 2026-10-05 (sin commit)

Estado: Documento sin pendientes propios (la serie Documento → DocumentosConfig → coherencia sigue abierta). Fase 1 de 3 (Documento → DocumentosConfig → coherencia).

- **Cambios (locales a Documento/Index + `documentos-module.css`):** cabecera compacta con el CTA de configuración a la derecha; filtros en una fila en desktop y "Más filtros" plegable (botón con `aria-expanded`) en ≤720px; select "Estado" acotado a la pestaña activa (oculto en Pendientes); tabla en tarjetas desde ≤1100px (el componente compartido `erp-table-cards` sólo cubre <640px; sin tocarlo); targets de barra a 44px; Número/Fecha sin partir y `tabular-nums`; chip Cancelado/Reemplazado sin tachado; hex literales y fallbacks muertos reemplazados por tokens `--pal-*`; estilos inline a clases.
- **Hallazgo global (no corregido):** `erp-responsive-system.css` (<768px) `a[href]:has(> .material-symbols-outlined:only-child)` fija 40px a cualquier link "ícono + texto suelto". Se evitó localmente envolviendo el texto en `<span>`; otros links con ese patrón siguen en 40px.
- **Validado:** 1440/1280/1100/1024/768/390/360, sin overflow, 0 targets de barra <44px, foco/teclado, consola y red sin errores, estado vacío real (Finalizados+Firmado), 281/281 tests `Documento`, detector Impeccable 0 findings (11 avisos de rampa/radio, preexistentes).
- **Validado además en DB clon (descartada al terminar):** paginación (40 documentos, conserva Vista/filtros), Anulados con datos, nombre de cliente muy largo (sin overflow; Cliente pasa a fila completa en tarjetas) y rol con sólo `documentos.view` (sin CTA de configuración ni "Imprimir"; DocumentosConfig y Reimprimir → AccessDenied).
- **NO APLICA:** loading y error (página renderizada en servidor).

## Documentos (configuración) — corrección visual y UX, fases 2 y 3, 2026-10-05 (sin commit)

Estado: sin pendientes propios. Corregido sobre las 10 pantallas de `/DocumentosConfig` (Plantillas, Reglas, Paquetes, Tipos, Empresa, Variables y los 4 editores).

- **Cambios:** `h1` propio por pantalla con eyebrow "← Documentos emitidos" (`_DocEyebrow`, texto plano si no hay `documentos.view`); acción primaria ("Nueva …") en la cabecera, con las pestañas debajo; pestañas de una fila con scroll en ≤720px; PlantillaEdit con el texto del documento primero y panel de variables con buscador (columna a ≥1280px, plegable debajo); Variables con buscador, grupos plegables y filas compactas (7.500px → ~2.000px; 18.000px → ~1.900px en mobile); Reglas con eventos sin reglas en una fila compacta; Plantillas con Versión/Vigencia plegadas bajo el nombre (fin del recorte a 1280px) y botón "Aplicar" en el filtro (antes auto-envío); 44px reales vía `.doc-module a.doc-btn[href]`; estilos inline a utilidades; mensaje de error de red de la vista previa en español.
- **Compartido:** `documentos-module.css` (Documento, DocumentosConfig, panel `doc-op` — conserva su altura original) y `documentos-preview.js`. `erp-table-cards` y la regla global de `erp-responsive-system.css` no se tocaron.
- **Validado:** 6 viewports × 10 pantallas sin overflow ni recortes, 0 targets de barra <44px, consola/red sin errores, teclado y foco, 1091/1091 tests (Documento/UI/Layout), detector Impeccable 0 findings. En DB clon (descartada): guardar plantilla (v2 con variable insertada en el cursor), restaurar versión, activar/desactivar plantilla y regla, editar regla, crear y eliminar regla, guardar paquete/tipo/empresa, vista previa PDF (éxito, error 500 y caída de red) y permisos parciales (solo `managerules`, solo `managetypes`).
- **NO VALIDADO / deuda:** `confirm()` nativo en Eliminar regla y Restaurar versión (convención del repo, deuda global); permiso `managetemplates` sin `view` y combinaciones de permisos no probadas una a una; `@@admin` al inicio de "Contrato de Venta Crédito" es contenido de la plantilla, no de la UI.

## Documentos: reemisión explícita tras cancelar y enlaces de "Operación", 2026-10-05 (sin commit)

Cambio de comportamiento (backend) pedido por el usuario: "Generar pendientes" ahora reemite lo que quedó solo como Cancelado/Reemplazado, incluidos Contrato y Pagaré de una venta a crédito, que antes no tenían forma de reemitirse.

- **Diseño:** `DocumentoEventoRequest.ReemitirCancelados` (false por defecto; solo lo activa `ReintentarEventoAsync`, o sea el botón). Los flujos automáticos no cambian: un documento cancelado nunca se reemite solo. Con reintento explícito solo cuenta lo vigente (incluye regeneraciones `base#r…` y reemisiones `base#e…`); si solo quedan cancelados/reemplazados se emite uno nuevo con clave `base#e…` (la clave es única en la base). Nuevo `ReintentarVentaAsync`: confirmación de venta + contrato de crédito, este último solo si la venta ya pasó por él.
- **Validado:** 6 tests nuevos (`DocumentoReemisionTests`), suite completa 5392/5392, y en DB clon (descartada): Pagaré cancelado → "Se generaron 1 documento(s)" (contrato vigente intacto, número nuevo, mismo repetido no duplica) y recibo cancelado → un único recibo nuevo.
- **Columna "Operación" de `/Documento`:** enlaza a Cotización (`Detalles`) y a Crédito (`Details`) además de Venta. Cotización validada con un documento de prueba reasignado en la clon.
- **Pendientes resueltos (mismo día):** "Cancelar" ahora avisa que para corregir texto o datos conviene Regenerar y que lo cancelado se reemite con "Generar pendientes" (panel `DocumentosOperacion`); los links de Operación respetan `ventas`/`cotizaciones`/`creditos` `view` (sin permiso se muestra el dato como texto) y el subtítulo de `/Documento` no menciona "reimprimir" sin `documentos.reprint`. Validado en DB clon (descartada) con rol solo `documentos.view`; y con roles de solo `managetemplates`, `managerules` y `managetypes` (pestañas y accesos correctos).
- **Cierre de la deuda global (mismo día, pedido explícito del usuario):**
  - `confirm()` nativo → modal compartido en los 4 diálogos de Documentos (Regenerar, Cancelar documento, Eliminar regla, Restaurar versión). `shared-ui.js` suma un manejador opt-in `form[data-confirm-message]` (+ `data-confirm-title/label/tone`); no afecta a ningún formulario sin ese atributo. Validado en clon: sin diálogos nativos, Escape no ejecuta, la validación `required` del motivo corre antes del modal y confirmar ejecuta la acción. Los `confirm()` de otras vistas (CambiosPrecios, AlertaStock, etc.) siguen igual.
  - `erp-responsive-system.css` (<768px): la regla "links solo ícono" pasa a `:where(...)` (especificidad 0) porque también alcanzaba a links "ícono + texto" y rebajaba a 40px a componentes que piden 44px; los links `.btn` conservan el piso de 40px. Medido a 390px sobre 88 links de 24 pantallas (Dashboard, Venta, Cliente, Caja, Catálogo, Proveedor, Configuración de pago, Ticket, Crédito, Cotización, Documentos): ninguno por debajo de 40px y sin overflow. Se retiró el override local de `documentos-module.css`.
- **`@@admin` en las plantillas (mismo día):** no era contenido roto sino una directiva de formato (`DocumentoLayout`: `@@admin` en la primera línea = A4 blanco y negro, monoespaciado, sin cabecera/pie decorativos; también `@@linea`, `@@salto`, `@@firmas`, `@@cols/@@col/@@fincols`, `@@tabla/@@fintabla` y los prefijos `**`, `^^`, `>>`). El PDF real del contrato no la imprime (verificado con `pdftotext`: 0 apariciones). No se tocó el contenido de ninguna plantilla; el editor ahora lo explica: texto de ayuda visible y grupo "Formato de impresión" insertable en el panel de variables (las directivas se insertan en línea propia y `@@admin` siempre al principio, sin duplicarse).

## Venta/Index: unificación de `venta-index.js` + `venta-index-rework.js`, 2026-10-06 (sin commit)

Estado: sin pendientes propios. Pantalla cerrada reabierta solo para este alcance (limpieza de JS de la auditoría de código redundante del módulo Venta); **sin cambios visuales ni de comportamiento**.

- **Cambio:** las tabs del Centro de Ventas (roving tabindex, flechas/Home/End, deep-link `#hash`) pasan de `venta-index-rework.js` a `initTabs()` dentro de `venta-index.js`, que conserva el mismo orden de ejecución (toasts y scroll → CTA "Nueva venta" bloqueada → tabs). Se borra `venta-index-rework.js` y su `<script>` en `Index_tw.cshtml`; se corrige el comentario de `dashboard-index.js` que lo citaba. El contenedor sigue llamándose `#venta-index-rework` (ID y CSS no se tocaron).
- **Validado en vivo (Chrome, DB clon descartada al terminar):** 29/29 checks — el JS viejo ya no se pide y el unificado se carga una vez, 1 tab activa al inicio, click, ArrowRight/ArrowLeft con wrap, Home/End, deep-link `#envios`, scroll affordances enlazadas (2/2), 1440/1280/1024/900/768/390/360 sin overflow y con las 5 tabs renderizadas, consola y red sin errores; capturas 1440 y 390 revisadas. CTA "Nueva venta" bloqueada (estado real "Turno de caja vencido"): resalta el panel, muestra el mensaje y se limpia a los 2,2 s. 533/533 tests (UiContract/Venta*/Dashboard).
- **NO VALIDADO:** modal de devolución (el archivo `venta-devolucion-modal.js` no se tocó); estado con caja abierta (CTA "Nueva venta" normal, no pasa por este JS).

## _Layout: campana de notificaciones (H5-G2), 2026-10-29

Estado: pantalla global `_Layout` reabierta solo para este alcance (conectar el backend de notificaciones que ya existía, sin rediseñar el header).

- **Cambio:** campana con contador de no leídas y desplegable (lista, "Marcar todas como leídas") en el header, visible solo con permiso `notificaciones.view` (marcar leídas exige `notificaciones.update`). `notificaciones.js` reescrito: carga `GET /api/Notificacion` y `/noLeidas/cantidad`, marca leída con `rowVersion`, se actualiza con el evento real del hub (`NotificacionesActualizadas`; el JS viejo escuchaba `RecibirNotificacion`, que el servidor nunca emite). Contenido con `textContent`; la navegación solo sigue URLs del mismo origen.
- **Trampa:** `shared-ui.js` frena en captura todo clic dentro de `[id$="Menu"]`; por eso el panel se llama `notificacionesPanel` y no `notificacionesMenu`.
- **Validado en vivo (clon descartada):** 1366x768, 1024x768 y 390x844; abrir/cerrar, ESC con foco al botón, clic fuera, lista, estados cargando/error/vacío (mock de red), marcar una (con y sin URL), marcar todas, XSS en título/mensaje, URL externa ignorada, `#sidebar` inert en mobile, sin overflow, sin errores de consola en Venta/Cliente/Caja/Producto/Ticket.
- **NO VALIDADO:** usuario sin permiso `notificaciones.view` (cubierto solo por test de contrato del Razor); llegada en vivo por SignalR de una notificación nueva.

## Hito 8 L-responsive: pendientes de baja complejidad de la revisión UX, 2026-10-29

Estado: pantallas cerradas reabiertas solo para el defecto puntual de cada una (sin rediseño ni cambios funcionales).

- **Devoluciones/Index:** el panel "Radar" se apila bajo la tabla hasta 1536px y las columnas secundarias se ocultan por breakpoint (Motivo < 1536px; Venta e Impacto < 1280px, con el número de venta bajo el ID). Estado y Monto visibles sin scroll a 1366 y 1024 (`wwwroot/css/devolucion-module.css`). A 390 sigue el scroll interno con aviso.
- **Venta/Details:** el aviso de scroll horizontal de "Detalle de productos" usa el mismo recuadro con ícono que OrdenCompra/Details (a 1024 la tabla sigue con scroll interno: 394 de 631px).
- **Mora/FichaCliente:** la opción del select de alerta muestra el monto primero (Contacto y Promesa).
- **Modal de devolución:** encabezado compacto a < 640px (chips en una fila, tipografías y padding menores): 336px a 203px, el área de scroll pasa de 230px a 363px a 390x844.
- **Labels:** campos calculados y filtro de precios/movimientos del Catálogo, Marca Código/Nombre (partial), input de archivo de Cliente/Details.
- **Validado en vivo (clon descartada):** 1366x768, 1024x768 y 390x844 antes y después; sin overflow de página ni errores de consola; abrir detalle/garantías, guardar contacto de mora, carga del modal de devolución y modal Nuevo producto.
- **NO VALIDADO:** envío real del formulario de devolución desde el modal; Venta/Details con descuentos (9 columnas) a 1024.

## Hito 9 M2: Cotizador -> Venta, Venta/Details con descuentos y envio real de devolucion, 2026-10-30

- **Venta/Details (1024-1279px):** con descuentos la tabla de productos tiene 9 columnas (~910px); con la columna lateral quedaba en 394px con encabezados recortados. En ese rango el aside se apila bajo el contenido (como en mobile) y la tabla pasa a 702px con scroll y aviso; desde 1280px vuelve la grilla de dos columnas. Validado en clon descartada con venta con descuento de linea y general a 1366x768, 1024x768 y 390x844 (sin overflow de pagina).
- **Modal de devolucion (envio real):** crear, aprobar y completar con reembolso desde la UI sobre una venta Facturada del clon; stock +1, egreso de caja solo con "Reflejar en caja" marcado, y bloqueo con credito vigente (Generado) con mensaje visible en 1366 y 390.
- **Hallazgos sin corregir (decision de dinero):** (1) `Cotizacion -> Venta` ignora `DescuentoPorcentajeSnapshot` y el descuento general (test `Convertir_ConSoloDescuentoPorcentajeSnapshot_DescuentoDetalleEsCero` lo fija "por diseno"); (2) la devolucion valua con `SubtotalFinal` y no prorratea el ajuste/descuento del plan del medio de pago (Efectivo -5%): reembolsa mas de lo cobrado. (3) "Siguiente: Cliente" del paso Cotizar no traslada el estado del cotizador (flujo separado documentado; decision de producto).

## Agente 4 — UX funcional: envíos involuntarios (2026-11-22)

Sin reabrir pantallas cerradas ni cambiar diseño. (1) Compras/Create|Edit: Enter en el buscador de productos sin coincidencias enviaba la orden completa; ahora elige el primer resultado o explica el motivo. (2) Forms de Caja (Registrar movimiento, Abrir, Cerrar), Compras (Create/Edit), Tesorería (Guardar) y Cuentas por pagar (Crear, Anticipar) no tenían guard anti doble envío: nuevo `data-prevent-double-submit` en `shared-ui.js` (no bloquea si la validación o la confirmación cancelan el envío; se libera con bfcache). Prueba: `e2e-js/compras-caja-envio-involuntario.spec.js` (falla con el JS anterior, pasa con el nuevo). No validado en la app real: este entorno no tiene `dotnet`.

## Inventario: categorías, marcas y comisión (2026-11-28)

Estado: aprobada visualmente por el propietario (2026-11-28). Reabre solo los diálogos de categoría, marca y comisión y el texto de conciliación.

- **Cambio:** alta y edición de Categoría y Marca usan un único parcial (`Views/Catalogo/_EntidadDialogo.cshtml`) y un único script (`wwwroot/js/catalogo-entidad-modal.js`), en lugar de cuatro formularios, dos juegos de campos y cuatro scripts. Comisión del vendedor rediseñada con los mismos componentes; el éxito se avisa con el toast del catálogo. Componentes nuevos en `inventario-ui.css`: `.inv-dialog__form`, `.inv-dialog__header--cerrar`, `.inv-form-grid`, `.inv-opciones`, `.inv-sufijo`. Sin cambios de endpoints, permisos ni validaciones del servidor.
- **Defecto de la rama corregido:** al separar una URL por sección, `window.CatalogoData` quedó solo en Productos; la edición de marca armaba desde ahí el combo «Marca padre», que llegaba vacío, y guardar borraba el padre. Ahora los padres salen del servidor con todas las marcas.
- **Trampas:** una regla global centra las etiquetas con casilla (usar `.inv-opciones > .inv-opcion`); en WebKit el diálogo se cierra un ciclo después de Escape.
- **Validado:** alta, edición, desactivación y baja con datos ficticios en Chromium (81 comprobaciones, con axe), Firefox y WebKit (70); 1440x900, 390x844, 320x568 y 683x384; escenarios CSP Enforce de catálogo 6/6; 1586 pruebas relacionadas sin fallas.
- **NO VALIDADO:** diálogos con un usuario sin permiso de alta o edición en el navegador (cubierto por pruebas HTTP), lector de pantalla y dispositivo táctil físico.

## Segunda tanda modular — UI 2: Órdenes de compra, Mercado Libre, dólares y cheques (2026-12-11)

Rama `task/ui2-coord` sobre `133ad7f7`, sin push ni PR. Solo frontend y pruebas: sin backend, permisos, cálculos,
dependencias ni configuración. Estado de los tres módulos: **REQUIERE AJUSTE** (quedan superficies NO VALIDADAS, abajo).

| Módulo | Cambios | Nielsen /40: autoevaluación | Nielsen /40: evaluador a ciegas |
|---|---|---|---|
| Órdenes de compra: `Index`, `Create`/`Edit`, `Delete` | Listado de cinco columnas con acciones visibles y tarjetas sin desborde; alta con proveedor primero, errores por campo y buscador con flechas; eliminar lista los productos; cierre: Index a 1024 con detalle abierto sin desborde, filtros sin truncar, aviso de no asociados fijo al pie, botón destructivo sólido. `Details` sin cambios | 23 → 29 | 23,2 → 26,8 |
| Mercado Libre (`MercadoLibre1`) | Tablas como tarjetas en teléfono; pestañas con teclado; anti doble envío; acciones según permisos; scripts inline a assets; cierre: estados, operaciones y orígenes en español (`_MlTexto.cshtml`), Acciones fijas a la derecha entre 640 y 1279 px, navegación del canal con las 8 opciones en teléfono, editar por fila en Borradores | 22 → 29 | 23,6 → 26,8 |
| `Caja/Cheques`, `CajaDolares`, `CreditosDolares`, `DiferenciasCambio` | Moneda explícita (ARS/USD); jerarquía de importes; Créditos en teléfono como tarjetas; Diferencias reagrupada; cierre: Recibir sin importes partidos a 1024, Diferencias con aviso y degradados de desplazamiento en todo ancho que desborda | 23 → 29 | 23,6 → 26,9 |

**Evaluación visual independiente.** 165 pares de capturas (Chromium, 1440/1024/390) anonimizados con la asignación A/B al azar por
par; el evaluador no vio código, informes ni puntajes. Sobre los comparables (158; 7 excluidos por estado o datos distintos): la
versión nueva gana 144, empata 13 y pierde 1 (Borradores 1440, falta la acción de editar por fila; restaurada). La mejora medida
es de unos 3,3 puntos Nielsen, menor que la autoevaluada (unos 6): los puntajes de los ejecutores sobreestiman. Limitación: captura
estática; heurísticas de interacción puntuadas igual en ambas versiones.

Validación sobre la rama integrada `d5650a10`: harness JS 197/197; .NET focalizadas (MercadoLibre, OrdenCompra, Cheque, Dolar,
Cambio, Csp, Contract) 2362 correctas / 0 fallos / 68 omitidas; `css:check` y `git diff --check` correctos. Recorridos en Chromium,
Firefox y WebKit sobre datos sintéticos con CSP Enforce, sin desbordes de página ni errores de consola o HTTP en las pantallas
alcanzables. Codex adversarial aprobó la rama previa (`08130a5a`); los tres commits de cierre son CSS, vistas, un parcial de
texto, un script de 8 líneas y comentarios, revisados por el coordinador.

**Órdenes de compra: validado.** Guardado real de edición y alta con decimales (persisten y coinciden en los tres navegadores; un
solo POST), errores de servidor (fechas, descuento, concurrencia, orden recibida) con foco y datos conservados, 500 y corte de red,
permisos con cuatro roles sintéticos (solo ver, editor sin cancelar, solo recibir, sin acceso; también POST directos). Tema claro:
NO APLICA, el ERP es solo oscuro (`<html class="dark">` fijo; las capturas con esquema claro son idénticas).

**Mercado Libre: validado contra simulador local** (no cuenta real), servidor real: conectar, probar conexión, importar
publicaciones y órdenes, pausar, editar precio, sincronizar, aumento masivo, publicar borrador, responder pregunta, envío y
desvincular, cada una en éxito, 500 y 401. Barrido de 99 páginas en tres navegadores. Permisos: 21 acciones por POST con usuarios
sintéticos. La vista 19 es `_ViewStart.cshtml` (sin superficie visible).

Operaciones que exigen cuenta real: conectar/OAuth (credenciales y `RedirectUri` registrada); probar conexión e importar
(cuenta); pausar, reactivar, finalizar y editar publicación (publicación real; fotos con URL pública); sincronizar y aplicar o
revertir aumentos (publicaciones reales); publicar borrador (categorías y atributos importados y un ítem aceptado); preguntas y
mensajes (reales); envío, reclamos y devoluciones (envío o reclamo real); crear venta (cliente ML configurado); liquidar (caja
abierta y neto real); webhooks (cuenta con webhook).

**Dólares: validado** (Cheques, CajaDolares con Recibir de una cuota, caja cerrada y sin cotización, CreditosDolares) con permisos
sintéticos. `DiferenciasCambio`: instancia real **NO VALIDADA**; `IInstalacionDolares.EsLaboratorio()` exige Development,
`(localdb)\MSSQLLocalDB` y una de las bases `TheBuryDolar_f4/_f47/_f48/_f49/_f5`, ya existentes y ajenas; fuera de ellas responde
404. Validada con un servidor de prueba (mismo código, doble `InstalacionDolaresDePrueba` ya existente en los tests, no
commiteado). ERP sin tema claro. Tabla con desplazamiento horizontal interno entre 640 y ~1320 px (necesita ~960 px), con aviso y
degradados.

**NO VALIDADO / pendiente**
- `DiferenciasCambio` en la instancia real (requiere decisión del propietario sobre la compuerta, criterio C-13/VP-06).
- Mercado Libre contra cuenta real; importación de catálogo, subida de imágenes y liquidación en caja; crear venta con cliente ML.
- Órdenes de compra: pestaña activa cortada en `Index` 390, vista por el evaluador y no reproducida (componente compartido `_ModuloTabs`).

**Sin corregir (frontend compartido y backend)**
- `tailwind-input.css` sigue redeclarando `sm:grid-cols-2`/`3`; no se tocó globalmente (cambia `Reporte/*`, diálogos de Producto,
  `Venta/Confirmacion` y `Venta/Details`). `DiferenciasCambio` lo resuelve localmente.
- Backend, Mercado Libre: (a) los contadores de `Listings` se calculan sobre la lista filtrada
  (`MercadoLibreController.cs:199-201`, `MercadoLibreListingService.cs:146-176`; con `?filtro=vinculadas` dice «2 importadas · 0 sin
  vincular» con 7 en total); (b) «Probar conexión» solo exige `view` (`MercadoLibreController.cs:172-185`) y el botón se muestra sin
  permiso; (c) con CSP Enforce, `form-action 'self'` bloquea Conectar en Chromium y WebKit (`Security/Csp.cs:50`); (d) `img-src`
  bloquea las fotos de Mercado Libre (`Csp.cs:42`). (c) y (d) solo aplican si el propietario activa Enforce (hoy `Off`).
- Ficha de proveedor: la tarjeta de órdenes muestra la cantidad a quien no tiene `ordenescompra.view` (sin enlaces).
- Mensajes de error de Mercado Libre con rutas técnicas (`GET /users/me`); códigos externos (`SubStatus`, `TrackingMethod`) sin
  traducir.

### Integración final de la segunda tanda (2026-12-11)

Rama `task/ui2-final` = `origin/main` (5cb35e8f) + `task/ui2-coord` + política de tandas (`7766f2d3`), una sola PR.

**Corregido en esta pasada**
- `shared-ui.js`: el guard `data-prevent-double-submit` se libera también con `offline`/`online` (WebKit no navega ni dispara `pageshow` si la red corta el envío). Solo rehabilita el botón: no reenvía nada, así que con resultado desconocido decide la persona. Pruebas en Chromium, Firefox y WebKit (la de corte falla con el JS anterior).
- Mercado Libre: las miniaturas bloqueadas por `img-src` o caídas muestran «Sin vista previa» en lugar de imagen rota. La CSP admite en `img-src` solo `https://http2.mlstatic.com` (B2, 2026-12-15); los demás hosts siguen mostrando «Sin vista previa».
- Órdenes de compra `Details`: «Cambiar estado» y «Recepcionar» se ofrecían a quien solo tenía `ordenescompra.view` (el POST ya devolvía 403). Ahora exigen `update` / `receive`, igual que el controller; prueba HTTP nueva. Con `view` solo se muestra el aviso de falta de permiso.

**Validado** (servidor sintético en base `_sint` nueva, Development, CSP Enforce; Chromium, Firefox, WebKit; 1440/1024/390; sin desbordes, errores de consola ni violaciones CSP): `cajero` y `contador` reales del seed (Caja, Cheques, accesos denegados a CreditosDolares, OrdenCompra y DiferenciasCambio); roles sintéticos de Mercado Libre solo-ver y vincula/ordena (páginas permitidas, 403 en el resto, formularios visibles según permiso); `OrdenCompra/Details` a 390 y 1024.

**Compuerta de Diferencias de cambio** (`CriterioPendienteDolares.DiferenciaDeCambio`, C-13/VP-06): el criterio contable es del contador y está sin resolver; la superficie solo abre en el laboratorio (`EsLaboratorioFase4`: Development + `(localdb)\MSSQLLocalDB` + una base de la lista cerrada `TheBuryDolar_f4/f47/f48/f49/f5`). Todas esas bases existen y son ajenas, así que no se validó en una instalación: con la instalación sintética responde 404 (también al `contador`, que sí tiene `reportes.view`), como corresponde. Sigue validada solo con el doble de pruebas. No se tocó la compuerta.

**Bloqueo que requiere decisión de seguridad (no es frontend)**: con CSP Enforce, «Conectar» es un POST que responde 302 a Mercado Libre y `form-action 'self'` (`Security/Csp.cs:50`) lo bloquea en Chromium y WebKit. Un `fetch` tampoco sirve (`connect-src 'self'`, redirección opaca). Opciones: permitir solo los hosts de autorización de Mercado Libre en `form-action`, o que el POST devuelva la URL y la navegación la haga un enlace. Hoy Enforce está en `Off`. Las fotos de Mercado Libre requieren `img-src` (o un proxy propio): igual decisión.

## Tercera tanda modular — UI 3: Crédito, Venta y Cotización (2026-12-12)

Rama `task/t3-coord` sobre `32a4e458`, sin push ni PR. Solo frontend y pruebas: sin backend, permisos, cálculos,
migraciones, CSP ni dependencias. Estado de los tres módulos: **REQUIERE AJUSTE** (superficies NO VALIDADAS y
defectos de backend, abajo). Sin aceptación visual del propietario.

| Módulo | Cambios | Nielsen /40 (autoevaluación) |
|---|---|---|
| Crédito: `Details`, `CuotasVencidas`, `Delete`, `PagarCuota`, `AdelantarCuota` | Plan de cuotas a ancho completo con estado y acciones visibles, tarjetas en pantallas angostas; diálogos `<dialog>`; vista previa atrasada ya no habilita confirmar; sin barra superior con datos fijos; se quitó «Editar» de Details (solo redirigía a la misma pantalla) | 22 → 29 |
| Venta: `Autorizar`, `Cancelar`, `Rechazar`, `Delete`, `Facturar`, `Confirmacion`, `ComprobanteFactura` | Estructura común, total destacado, productos visibles antes de decidir; Facturar pasa de panel superpuesto a página; cobro en columna lateral | 22 → 29 |
| Cotización: `Detalles`, `Listado`, `Imprimir` | Paginación del listado; conversión sobre `<dialog>` sin reenvío; motivo de cancelación y aviso de vencida; total legible en la impresión | 20 → 28 |

**Evaluación a ciegas.** 46 pares (Chromium, 1440/390) con A/B al azar; el evaluador no vio código ni informes: versión nueva
preferida en 38, empate en 7, anterior en 1; promedio 27,3 → 31,9. Las capturas son previas a los últimos tres arreglos menores.

**Validación.** Harness JS 225/225; suite .NET completa 10120 superadas, 0 fallos, 316 omitidas; e2e 1366x768 con base sembrada
227 superadas y 4 omitidas esperadas; 405 visitas en Chromium, Firefox y WebKit a 1440/1280/1024/768/390 sin errores HTTP, de
consola, CSP (Enforce) ni desborde de página; `css:check` y `git diff --check` correctos; Codex `review` sin hallazgos.

**NO VALIDADO.** Dólares (`ReciboDolares`, parciales, autorización en US$); impresión en Firefox, WebKit e impresora física;
lector de pantalla y táctil real. Lo demás que figuraba acá se validó en «Cierre de integridad y QA residual» (2026-12-14).

Los pendientes hallados en esta tanda se trataron en el cierre conjunto (abajo).

## Cuarta tanda modular — UI 4: Configuración general, Reportes y Usuarios (2026-12-12)

Modernizadas: Datos de cliente, Rentabilidad, Prefijos, Envíos y armados, Recálculo de puntajes; índice de Reportes,
Ventas, Márgenes, Comisiones, Morosidad, IVA, Movimientos valorizados y Valoración de stock; Detalle, baja lógica y modales
de alta, bloqueo y contraseña de Usuarios. Sin intervenir: listado de usuarios (Seguridad cerrada) y
`ConfiguracionContratoCredito` (**diferida**: usa `Credito/_CreditoModuleStyles`). Estado: **REQUIERE AJUSTE**. Sin
aceptación visual del propietario. Evaluación a ciegas (26 parejas): 24 a favor de lo nuevo, 2 empates.

## Cierre conjunto de las tandas 3 y 4 (2026-12-12)

Rama `task/int-t3-t4` sobre `32a4e458`, integrada por una única PR (tandas 3 y 4). Sin cambios de backend, permisos, cálculos, migraciones, CSP ni
dependencias.

**Corregido.**
- Modales de Usuarios: foco inicial, contención con Tab, Escape y retorno al disparador (`data-modal-foco`; los demás
  modales de Seguridad no cambian).
- `Cotizacion/Imprimir`: armados y envío, y Total igual al «Total a cobrar» (mismos conceptos que el PDF).
- `CuotasVencidas`: misma regla de «Vencida» que `Details` para cuotas aún `Pendiente` en la base.
- `Venta/Delete` sin `ventas.delete`: informa la falta de permiso y no ofrece confirmar. El GET no expone datos que
  `Details` no muestre.
- Comprobante: medio de pago legible («Tarjeta Crédito»).

**Requiere decisión o backend.** Descuento de línea, recargo duplicado, baja repetida de usuario, baja de crédito con
cuota parcial, acción de baja visible y tono del recálculo quedaron corregidos (ver «Correcciones finales»). Sigue
pendiente lo de la tanda 4: `ConfiguracionPago/_ConfiguracionPagoTabs` ocupa media pantalla en 390; reglas globales
`header` de `layout.css`; fechas de usuario sin convertir desde UTC; Prefijos y Envíos pierden lo escrito si el servidor
rechaza; Movimientos muestra nombres internos.

**NO VALIDADO.** Operaciones y modo dolarizado (compuerta de laboratorio; solo se validó la referencia en US$ de
`Reporte/Ventas`), impresora física, lector de pantalla, táctil real y botón «Presupuesto».

**Validación integrada.** Harness JS 251/251; suite .NET 10120 superadas, 0 fallos, 316 omitidas (antes de las tres
pruebas de contrato añadidas); concurrencia SQL Server 18/18; e2e 227 superadas y 4 omitidas esperadas; barrido en
Chromium, Firefox y WebKit sin desborde ni errores y axe sin violaciones; cifras y exportaciones de siete reportes iguales
a `main`; Codex `adversarial-review` del delta: aprobado.

### Correcciones finales (2026-12-12)

Backend autorizado solo para integridad de créditos y auditoría de usuarios. Sin cambios de cálculo, permisos,
migraciones, CSP ni dependencias. Estado: **REQUIERE AJUSTE** (superficies no validadas y decisiones abajo).

| Defecto | Resultado |
|---|---|
| DEF-24 descuento de línea | `Venta/Details` y comprobante muestran `5 % (-$ 70.000,00)`; filas legacy con importe fijo o ambiguas, solo el importe; descuento general prorrateado aparte |
| DEF-20 recargo duplicado | En el comprobante, con el recargo incluido en el Total, la línea del plan muestra solo identificación y porcentaje |
| DEF-22 baja repetida de usuario | GET y POST sobre un inactivo se rechazan con aviso; simultáneas: gana la primera (ConcurrencyStamp) |
| DEF-18 baja de crédito | Rechaza cuotas pagadas total o parcialmente y pagos del ledger, bajo el lock de la fila del crédito |
| DEF-18 acción visible | `Credito/Delete` usa la regla del servidor: muestra el motivo y no ofrece confirmar |
| DEF-25 recálculo | Éxito, incompleto (warning) y sin éxito (error) según las cifras del servicio |

**Validado** (base sintética, CSP Enforce; Chromium, Firefox, WebKit; 1280/390): casos corregidos, botón «Presupuesto»,
rechazo del servidor al pagar y monto excesivo, paginación de Cotización conservando el filtro, contraste (axe) de
reportes y de los estados de error, teclado en Detalle y Baja de usuario, comprobante en pantalla y PDF. Morosidad sin
datos ya estaba acreditada (tanda 4). En WebKit sobre Windows, Tab omite los enlaces también en un HTML sin código del
ERP (motor); el aviso CSP de estilo aparece solo al capturar la pantalla (herramienta).

**Observado, fuera de alcance (sin modificar).**
- `Venta/Details` repite el recargo («por forma de pago» y «por plan») y, al venir de lo persistido, difiere en centavos
  del comprobante (recargo 516.037,10 contra 516.037,00; IVA 695.606,93 contra 695.606,26; subtotal 3.948.726,07 contra
  neto 3.948.726,74). Unificarlo toca cálculo o presentación fiscal: requiere decisión.
- `PagarCuota`: tras el rechazo por cuota modificada hay que recargar para reintentar (el mensaje lo pide); el campo
  oculto conserva la versión anterior.
- `TempData["Info"]`/`["Warning"]` de Usuarios (desactivar ya inactivo, reactivar ya activo) no se muestran en Seguridad.

**NO VALIDADO.** Operaciones en dólares, impresora física, lector de pantalla, táctil real.

**CI.** Las bajas simultáneas (DEF-18/DEF-22) se ejecutan en `fin-dev-sqlserver.yml` con RCSI 0 y 1; el paso falla si
alguna de las tres pruebas no figura como `Passed` en el TRX.

## Backlog residual (2026-12-13)

Rama `task/backlog-residual` sobre `cae15e36`, sin push ni PR. Sin cambios de permisos, cálculos, reglas financieras,
criterio fiscal, migraciones ni dependencias.

| Defecto | Resultado |
|---|---|
| DEF-05 textarea de Mora | La ficha respeta `rows`; el ajuste vive en `mora-clientes.css` (otras pantallas no cambian) |
| DEF-06 saldo de CxP | A 390 las métricas pasan a una columna y el saldo no sale de su tarjeta |
| DEF-07 productos en alta de Proveedor | La lista se abre hacia arriba si no entra debajo y limita su alto a la ventana |
| DEF-08 errores técnicos | Documentos y «Generar contrato» muestran un mensaje propio; los redactados para el usuario se conservan |
| DEF-10 formularios de Devolución | RMA y vínculo fiscal externo quedan en `<details>`; RMA abre solo si el detalle lo requiere |

**Pendiente de decisión funcional (sin implementar).** DEF-03: listar anticipos en `Detalle` de CxP (requiere backend).
DEF-09: vista previa y «Rechazar» de documentos.

## Última tanda de modernización (2026-12-13)

Rama `task/ui-ultima-tanda` sobre `48c11b2f` (CI posterior al merge de #402 en verde), PR #403. Sin cambios de
permisos, cálculos, reglas financieras, texto contractual, migraciones, dependencias ni CSP.

| Código | Resultado |
|---|---|
| I-12 / I-14 contratos de crédito | Plantillas (listado, alta, edición), Configuración de contrato y «Generar contrato» (ahora `<dialog>`). Enter en el buscador de variables ya no guarda la plantilla |
| I-17 Identity y Home | Login, Lockout, Acceso denegado, Privacy y perfil propio (`Account/Manage/Index`, corrige el 500), con enlace «Mi perfil». Se eliminó `Views/Home/Index`, inalcanzable |
| DEF-04 grillas | Inventario en tarjetas: la columna del precio es más ancha y el importe no se parte |
| DEF-23 componentes globales | Los selectores `header` de `layout.css` valen solo para el encabezado de la aplicación (`:where(#erp-columna) > header`); pestañas de Configuración en una fila por debajo de 1024 px |
| DEF-26 cuota modificada | `PagarCuota` y `AdelantarCuota` muestran datos y versión vigentes, conservan lo completado, avisan y nunca reenvían |
| DEF-27 avisos de Usuarios | El listado muestra también `Warning` e `Info` |
| DEF-08 concordancia | «Las observaciones no pueden superar…» |

Las decisiones y superficies que quedaron pendientes en esta tanda se resolvieron o actualizaron en «Cierre técnico integral», abajo.

**NO VALIDADO.** Guardado y activación reales de plantillas; listado de plantillas vacío; contrato en dólares; cuota en
dólares; bloqueo hecho por un administrador; 2FA; lector de pantalla y dispositivo físico. Sin aceptación visual del
propietario.

## Cierre técnico integral (2026-12-13)

Misma rama, sobre `d3d4087b`, PR #403. Sin cambios de permisos efectivos, cálculos, criterio fiscal, texto
contractual, migraciones, dependencias, workflows ni CSP. Evidencias: `D:\git\QA-AUDITORIA\cierre-integral-20261213`.

| Código | Resultado |
|---|---|
| SEC-04 Identity | Lista blanca: Login, Logout, Lockout, Acceso denegado y Mi perfil. El resto del área responde 404 a todo verbo |
| I-12 / I-14 contratos | «Generar contrato» y la edición de plantillas se muestran a quien el servidor autoriza; los demás ven quién puede hacerlo (`ContratoVentaCredito/_QuienPuedeGenerar`). La «plantilla en uso» es la que toma el contrato cuando dos empatan |
| Usuarios | Los filtros no ocultaban filas: «Seleccionar todos» y las acciones en lote alcanzaban cuentas ajenas al filtro. También al volver con Atrás |
| Documentos | «Rechazar» desde la ficha del cliente no enviaba nada. Avisos a la vista en teléfono, error una sola vez y con foco, fechas en hora comercial |
| DEF-04 / DEF-23 | Importes de ocho cifras enteros a 320 px; pestaña activa y enfocada siempre a la vista; título legible con «¿Cómo funciona?» (su texto aparece desde 1280 px) |
| DEF-07 / DEF-10 | Escape cierra la lista de productos sin cerrar el alta; un rechazo reabre el plegable con el error al lado |
| DEF-08 | Plantilla de contrato, archivo inválido y generación sin conexión: mensaje propio, sin detalle técnico |
| DEF-26 / DEF-27 / I-18 | Aviso de cuota al día con el importe corregido; `Usuarios/Details` muestra los cuatro avisos; sin recuadro rojo vacío en Mora |
| Cotizador | El diálogo de crédito recibe el foco y cierra con Escape, salvo mientras genera |

Viewports 320, 390, 768 y 1440 en Chromium, Firefox y WebKit (matrices en `C-frontend`).

**Corrección tras el primer CI de la PR #403.** Mi perfil cargaba la validación desde un CDN, porque por nombre se resolvía el
parcial de Identity.UI: la CSP la marcaba. Ahora usa `~/Views/Shared/_ValidationScriptsPartial.cshtml`. El mensaje del teléfono
reserva su alto: al borrarse, «Guardar» subía y el primer clic se perdía. Recorrido CSP por 7 roles y 3 navegadores: 0 violaciones.

**Estado: REQUIERE AJUSTE** por lo siguiente.

**Pendiente de decisión (sin implementar).**
- Una cuenta con 2FA activo no puede ingresar: revisar la base real antes de desplegar.
- DEF-03 (anticipos en el detalle de CxP) y DEF-09 (vista previa de documentos): propuestas entregadas.

**Resuelto después (I-17, 2026-12-14).** Guardar el teléfono en Mi perfil ya no cierra las otras sesiones.

**Defectos menores conocidos.** Se corrigieron el 2026-12-14.

**NO VALIDADO.** Lector de pantalla, Safari y dispositivos reales; contenido impreso del
contrato; `/Reporte/DiferenciasCambio` (404 hasta definir el criterio). Sin aceptación visual del propietario.

## Estabilización integral (2026-12-13)

Rama `task/estabilizacion-integral`. Sin cambios de cálculos, criterio fiscal, texto contractual,
asignación de roles, migraciones, dependencias ni CSP. Evidencias: `D:\git\QA-AUDITORIA\estabilizacion-20261213`.

| Código | Resultado |
|---|---|
| SEC-05 tickets | El panel ya no marca «Resuelto»: se resuelve registrando la resolución, con `tickets.resolve`. Un ticket reabierto muestra la anterior y admite otra |
| SEC-06 usuarios | «Usuario activo» es de solo lectura sin `usuarios.delete` |
| DEF-01 clientes | La ficha muestra documentos solo con `clientes.viewdocs` |
| DEF-03 cuentas por pagar | El detalle lista los anticipos aplicados y no ofrece «Anular» si hay vigentes |
| DEF-09 documentos | Vista previa con el tipo decidido por el servidor; «Rechazar» también en la fila del listado |
| DEF-11 pago a proveedores | Botón «Usar el total imputado como monto» |
| DEF-12 / DEF-14 Mercado Libre | Contadores sobre el total importado. «Conectar» muestra una página propia con el enlace y ya no lo bloquea la CSP |
| P10 Mercado Libre | Liquidar y reingresar stock dos veces la misma orden muestra un mensaje y no repite la operación. Pantallas sin cambios |
| P13 Cancelar venta | Si el stock ya volvió desde Mercado Libre, la venta se cancela sin sumarlo otra vez. El aviso dice que el stock y las unidades están disponibles |
| P13 bis Devoluciones | Si el stock ya volvió desde Mercado Libre, la devolución se completa sin sumarlo. Queda escrito en «Observaciones internas», con las unidades para reparar, descartar o devolver al proveedor que siguen contadas |
| DEF-02 fechas | Mora, Seguridad, Tickets, Usuarios, Venta, Devolución y Crédito en hora comercial, con sus filtros. El fin de un bloqueo se elige en hora argentina |

Navegador a 1440 y 390 con CSP Enforce; la vista previa y «Conectar», en Chromium, Firefox y WebKit.

**Pendiente de decisión.** Fotos de Mercado Libre (`img-src`): el host real no se puede confirmar desde el código.
`Reporte/DiferenciasCambio` sigue en 404 fuera del laboratorio por la compuerta C-13/VP-06, a la espera del contador.

**NO VALIDADO.** PDF en Safari real; OAuth con una cuenta real; lector de pantalla y dispositivos físicos. Sin
aceptación visual del propietario.

## Cierre de integridad y QA residual (2026-12-14)

Rama `task/cierre-integridad-qa`. Solo lo que seguía sin validar o con defecto confirmado. Sin cambios de permisos, cálculos,
criterio fiscal, migraciones ni CSP. Evidencias: `D:\git\QA-AUDITORIA\cierre-integridad-20261214`.

**Corregido**

| Pantalla | Cambio |
|---|---|
| Cotizador | Los seis diálogos reciben el foco, retienen Tab y lo devuelven al cerrar. Etiquetas de la franja pendiente: 3,89 → 5,43:1 |
| `Credito/ConfigurarVenta` | El pie entra en su tarjeta desde 1024 px; campos con etiqueta; tildes; detalle por cuota con teclado |
| Pagar y adelantar cuota | En el celular, el rechazo del servidor queda a la vista y con el foco |
| Cartera de créditos | «Registrar pago» entra en su tarjeta a 390 y 360 px |
| Botón ámbar («Quitar», «Generar contrato») | De 2,88–4,00 a 5,70:1 |
| Resumen por alícuota | Se recorre con teclado en los diálogos que lo incluyen |
| Prefijos, Envíos y armados | Si el servidor rechaza, se conserva lo escrito |
| Medios de pago | Foco visible en las tarjetas |
| Movimientos valorizados | Nombres legibles en pantalla, filtro y Excel |
| Documentos del cliente | Al resolver uno se vuelve a Documentación; título de página en el listado |
| Cotización, panel Documentos | Los avisos se ven en la misma ficha |
| Seguridad | Los iconos de las filas no se leen; en WebKit el foco vuelve al botón que abrió el diálogo |
| Mi perfil | En Firefox ya no se pierde la sesión al guardar |
| Error | El identificador entra en la tarjeta a 390 px |
| Páginas sin sesión | Ya no piden las notas rápidas (401) |
| Mercado Libre, borrador editable | «Sin vista previa» cuando la imagen no carga |
| Ventas | Salir hacia otra pantalla no deja una transición abortada |
| Casillas y radios en WebKit | Una regla en `shared-components.css`: de 1,1–1,2 a 17:1 sin marcar |

**Consolidación (rama `integracion/cierre-integridad-importes`).** Incorpora `task/importes-y-auditoria-lote` y completa lo hallado en la
validación dirigida. Evidencias: `D:\git\QA-AUDITORIA\importes-auditoria-20261214` y `D:\git\QA-AUDITORIA\consolidacion-20261214`.

| Código | Resultado |
|---|---|
| I-13 importes | Un importe que admite dos lecturas («1.500») se avisa junto al campo y no se envía hasta corregirlo, también en diálogos, filas agregadas y líneas del Cotizador que se redibujan. El servidor rechaza lo mismo, incluidos los dólares billete al cobrar una cuota. Con el navegador en inglés la coma decimal ya no se pierde («9500,50» llegaba como 950050) |
| I-16 auditoría de usuarios en lote | El historial nombra a cada cuenta alcanzada y el cambio de rol, y dice cuántas no se modificaron |
| H-2 configuración | Verificado: un rechazo conserva lo escrito (ya corregido en esta rama) |
| H-3 Comisiones | «Pendiente de requisitos», «Pendiente de financiación» y «Cotización» en el filtro y en la tabla. El valor del filtro no cambia |
| H-5 detalle del crédito | «Producto que fijó el límite» con el nombre del producto, en lugar del nombre interno del campo |
| H-6 baja de crédito | Sin `creditos.delete` se informa el motivo y no se ofrece confirmar. El servidor ya la negaba; los permisos no cambian |
| H-7 PDF de cotización | Las columnas de importes se ensanchan desde el millón: ya no se parten. Probado hasta $ 1.999.999.998,00 |
| H-8 cotización impresa y PDF | El recargo del plan figura una sola vez, el armado se detalla bajo su producto y los medios de pago llevan tilde. Ningún importe cambia |

Cotizador, por la revisión independiente: un importe sin aclarar tampoco se guarda desde «Facturar al confirmar» ni si quedó detrás de «%»
o en «Condiciones» cerrado; el aviso entra en la tarjeta de 320 a 1920 px; sin flechas en el descuento, donde un clic cargaba 0,01.

Detalle e impresión de cotización, detalle y baja de crédito y Comisiones, a 1440 y 390: sin desborde ni violaciones de axe.

**Validado sin cambios:** `CuotasVencidas` vacía; rechazo de crédito, anulación de punitorio y baja de crédito con envío real; contratos;
selector de producto de Proveedor en WebKit; anular una factura con anticipo vigente; «Presupuesto»; rechazos al pagar; lote de
usuarios con filtro; cuenta bloqueada por un administrador; permisos documentales de Vendedor y Contador; vacíos de los reportes.

**Pendiente de decisión.** El Excel de Movimientos valorizados no exige `reportes.stock`, que sí pide la pantalla. Una cuenta con 2FA
no puede ingresar y ve «Usuario o contraseña incorrectos». Cierre formal de `/ui-module seguridad`: falta `impeccable polish`.

**Defectos menores conocidos.** `{{cantidad}}` se imprime como importe en los documentos; `Credito/Delete` no tiene enlace;
en el celular, el detalle abierto de Comisiones lista los encabezados de la tabla antes de las tarjetas; en
escritorio, el descuento en pesos del Cotizador muestra unas cuatro cifras; la auditoría anota «intentos fallidos» también cuando bloqueó un administrador; en Chromium 149, de Ventas al detalle la página tarda en
dibujarse (en Chrome 158 y Edge 159 no ocurre).

**NO VALIDADO.** Safari real, pantalla táctil, lector de pantalla, impresora física y cuenta real de Mercado Libre. El aviso de dólares
billete ambiguos en la pantalla de cobro (la moneda está desactivada; el rechazo se probó en el servidor). Sin aceptación visual del
propietario.

## Seguridad, contratos e Identity (2026-12-14)

Rama `task/cierre-seguridad-contratos-identity`. Sin migraciones, textos contractuales ni cambios de roles.

| Código | Resultado |
|---|---|
| I-12 / I-14 plantillas de contrato | El cartel dice si el contrato impreso coincide con la plantilla en uso, si difiere (botón «Aplicar al impreso», `configuracion.update`) o si el texto se administra en Documentos › Plantillas. Rótulos «En uso» y «Activa, sin uso». Si otra persona está guardando, el formulario conserva lo escrito y dice solo ese motivo |
| DEF-12 Mercado Libre | «Probar conexión» solo se muestra con `mercadolibre.connect`; el error ya no expone el detalle técnico |
| I-17 Mi perfil | Guardar el teléfono no cierra las otras sesiones. Misma regla de teléfono que la edición de usuarios |
| T2-06 validación en el navegador | `jquery-validation` 1.22.1. Pantallas sin cambios: 26 formularios comparados con la versión anterior |

Plantillas revisada a 1440, 1024 y 390 en los tres estados, con rol que edita y rol que solo consulta, teclado y confirmación.
Perfil: 25 guardados seguidos en Firefox y Chromium con dos sesiones abiertas, sin perder ninguna.

**NO VALIDADO.** Guardado con las plantillas definitivas e impresión en papel. Sin aceptación visual del propietario.

## Integridad de datos y QA residual (2026-12-14)

Rama `task/integridad-datos-qa-residual`. Sin migraciones, permisos efectivos, CSP, cálculos, criterio fiscal ni activación de dólares.
Evidencias: `D:\git\QA-AUDITORIA\integridad-datos-20261214`.

| Pantalla | Cambio |
|---|---|
| Cantidades y porcentajes (`type="number"`) | «9,5» vale 9,5 también con el navegador en inglés; antes se guardaba 95. Campo, envío y base iguales en Chromium, Firefox y WebKit |
| Cotizador, alta de producto en Venta y en Orden de compra | Una cantidad con decimales se rechaza con aviso; antes se cortaba a 9. En el Cotizador ya no se pierde el foco al teclear |
| Ajuste de stock (alta, diálogo y ficha de inventario) | «1,500» se rechaza por ambiguo en los tres motores, con aviso antes de enviar; Firefox lo guardaba como 1,50 |
| Ganancia en pesos (Producto) | «-3,5» conserva la coma y el signo con el navegador en inglés; WebKit guardaba -35. «-9.500,50» se entiende en los tres motores |
| Venta en dólares billete (laboratorio) | El servidor rechaza «1.500» por ambiguo y no confirma. Con Pesos elegido no bloquea |
| Venta | Si otra venta tomó la misma unidad, o alguien ya anuló la factura, se dice el motivo en vez de un error técnico |
| Venta, eliminar | Una venta sin confirmar libera su unidad con serie, también la convertida desde una cotización. Si cambió mientras se eliminaba, se avisa y no se toca nada |
| Devolución | Rechazar, Cancelar, Crear RMA y Vincular comprobante conservan lo escrito si el servidor rechaza |
| Usuarios | «Inactivo» trae las cuentas inactivas y conserva los demás filtros |
| Comisiones | En teléfono, el detalle no repite los encabezados |
| `ContratoVentaCredito/Preparar` | No ofrece confirmar una venta cancelada, confirmada, facturada o entregada |
| Mercado Libre, conexión | La completa quien la pidió, una sola vez; las fallas se explican y no dejan cuentas a medias |
| Mercado Libre, borrador | Escribir una URL no vuelve a pedir las fotos |

**Validado ahora (estaba como NO VALIDADO).** Cotizador con caja cerrada a 768 y 1024; detalle de Venta con envío aparte, descuento y recargo por plan;
Dashboard, notificaciones, Categorías y Marcas con roles restringidos; nota de crédito anulada en Cuentas por pagar; bajas bloqueadas y conflicto en Proveedores;
unidades globales y páginas de Movimientos; orden con varios productos; venta y devolución de una unidad con serie. Chromium a 1440, 1024, 768 y 390.

**Defectos conocidos.** «Actividad reciente» del Dashboard atrasa tres horas las ventas. Una unidad que quedó ocupada por una venta eliminada antes de este cambio no se libera sola.
Una cotización con unidad con serie elegida se convierte en venta pero no se puede confirmar («no está disponible (estado: Vendida)»); cancelar esa venta deja la unidad ocupada.

**NO VALIDADO.** Safari físico, táctil, lector de pantalla, impresora, cuenta real de Mercado Libre, pantallas en dólares (salvo `CajaDolares/RegistrarMovimiento`, validada en el cierre residual).
Sin aceptación visual del propietario.

## Cierre integral final — DEF-01 permisos documentales (2026-12-15)

Verificar, rechazar y eliminar documentos de cliente y regenerar un documento firmado tienen permiso propio (`clientes.verifydocs`, `clientes.rejectdocs`, `clientes.deletedocs`, `documentos.regeneratesigned`). Cada botón de Documentación, Ficha del cliente y el panel de documentos de la operación depende de su permiso; el servidor exige lo mismo. Los roles que hoy hacen cada acción reciben el permiso nuevo: nadie gana ni pierde acceso. Reemplazar un documento de cliente da de baja el anterior: exige subir y eliminar documentos (decisión del propietario), y el botón «Reemplazar» de Documentación, del detalle del documento y de la Ficha del cliente aparece solo con los dos. Bases existentes: `scripts/sql/def01-permisos-documentales.sql` (procedimiento en `docs/permisos-matriz-roles.md` §6; requiere autorización).

**Validado.** HTML de `/DocumentoCliente`, `/DocumentoCliente/Details`, `/Cliente/Details` y `/Cotizacion/Detalles` por permiso (pruebas HTTP); script en SQL Server con RCSI 0 y 1. Reemplazo: pantalla y envío por combinación de permisos en roles propios, sin nombres de rol (`DocumentoClienteReemplazoPermisosHttpTests`).

**NO VALIDADO.** Navegador real: solo cambian condiciones Razor, sin marcado nuevo. Los endpoints por lote no tienen pantalla.

## Cierre integral final: ajustes antes de publicar (2026-12-15)

Rama `task/cierre-integral-final`. Sin migraciones, permisos, CSP, cálculos, criterio fiscal ni activación de dólares.
Evidencias: `D:\git\QA-AUDITORIA\cierre-final-20261215\coordinacion\r4-fix` y `a3a5-navegador`.

| Pantalla | Cambio |
|---|---|
| Cantidades, cuotas y enteros (`type="number"`) | Pegar o arrastrar «1.500,50» vale 1500,50 en Chromium, Firefox y WebKit, con el navegador en español o en inglés. Antes quedaba 1,5005 en Chromium y en WebKit en inglés, y vacío en Firefox. Un formato que no se entiende («1.50.0,5», «1.500,50 kg») deja el campo como estaba y lo avisa. Los importes no cambian |

**Validado ahora (estaba como NO VALIDADO).** En la previsualización (`9c317d1d`, base sintética), con un proveedor, una orden de compra y planes de crédito sintéticos:

- **Orden de compra, recepción (A3).** «9,5» queda a la vista, inválido, fuera del total y con aviso; «Confirmar recepción» no envía. «1.500,50» pegado queda 1500,50 y se rechaza igual. El servidor rechaza un envío forzado con 9,5 sin tocar el stock. Con 4 unidades la recepción se registra (quedan 6 pendientes). A 1440 y 390, sin desborde.
- **Venta, configurar crédito (A5).** Con «9,5» cuotas no se simula ni se acerca a un plan, aparece «La cantidad de cuotas debe ser un número entero.» y «Guardar configuración» queda deshabilitado; con 12 simula el plan de 12. A 1440 y 390, sin desborde.

**NO VALIDADO.** Arrastrar texto desde otra aplicación (dispositivo). Safari físico.

## Cierre residual — res-ui (2026-12-15)

Rama `task/res-ui` (base `8386d5fb`). Sin migraciones, permisos, contratos ni utilidades Tailwind nuevas. Evidencias: `D:\git\QA-AUDITORIA\cierre-residual-20261215\res-ui`.

| Pantalla | Cambio |
|---|---|
| Proveedores / Index (B7 R9) | Si falla la consulta del listado: error persistente `role="alert"` con «Reintentar» (misma URL, filtros, orden y página), sin «Nuevo proveedor» ni «0 proveedores». El vacío real no cambia. |
| Usuarios, Seguridad e Identity (B7 R5) | Errores de Identity en español (`IdentityErrorDescriberEs`, mismo `Code`). `ConfirmarEmail` que pierde contra otra edición avisa en concreto. |
| Layout: botón flotante de reporte (B3) | A más de 1400 px se aparta mientras tapa un botón o enlace (≥ ¼ de su ancho, fuera de tablas) o el elemento con foco; `scroll-padding-bottom: 6rem` en `#main-content`. A 1400 px o menos, sin cambios. |
| CajaDolares / RegistrarMovimiento (B7 R10) | El error del servidor va dentro del formulario, antes de «Registrar», con `role="alert" tabindex="-1" autofocus` (patrón de Moneda). |

**Validado.** Proveedores a 1440 y 390 (error real provocado en una copia propia de la base, y vacío real). Borrador de Mercado Libre a 1440/1366/1024/390: Guardar tapado en 8 posiciones antes y en 0 después; con Tab, sin superposición. Dashboard y Seguridad a 1440/1366 sin cambios. Caja en dólares a 390 y 1440, con y sin error (Chromium y Firefox; WebKit a 390). Consola y CSP limpias en Chromium.

**NO VALIDADO.** Lector de pantalla real, Safari físico, 1920 px, errores de campo devueltos por el servidor en Caja en dólares (sin foco, como antes).

## Cierre funcional y seguridad local — P-3 (2026-12-16)

Rama `task/cierre-funcional-seguridad-local` (base `13f3afef`). Pantalla cerrada `Credito/ConfigurarVenta` reabierta solo para P-3, por
pedido expreso. Sin cambios de montos, reglas, permisos, contratos ni utilidades Tailwind nuevas. Evidencias:
`D:\git\QA-AUDITORIA\cierre-funcional-20261216` (`p3-*.png`, `datos/p3-antes.json`, `datos/p3-despues.json`).

| Pantalla | Cambio |
|---|---|
| `Credito/ConfigurarVenta`, «Detalle por cuota» del resumen lateral (P-3) | Con el contenedor angosto (menos de 26rem: el resumen lateral desde 1024 px y el celular), Capital, Recargo y Gastos pasan a una línea rotulada bajo el total de cada cuota (container query `plan-cuotas`, patrón de §6). Antes la tabla se desplazaba 8 px a 1440, 33 a 1366, 62 a 1280, 147 a 1024 y 29 a 390, y la columna Total quedaba detrás del desplazamiento; con un plan en dólares que financia gastos eran cinco columnas en unos 275 px |
| Desglose del asistente (`_ConfigurarVentaEmbebida`) | Mismo comportamiento en el celular; con espacio, la tabla sigue con todas sus columnas. Se agrega el encabezado oculto de Gastos que faltaba (la fila quedaba con una celda más que la cabecera) |
| Las dos tablas | `th scope="col"` |

**Validado.** Instancia sintética con CSP Enforce, venta a crédito real de 12 cuotas: sin desplazamiento a 1440/1366/1280/1024/768/390/360 en la pantalla de crédito y en el asistente (tabla completa a 768 en las dos y en el asistente desde 1024). Con importes de 9 cifras queda un desplazamiento propio y accesible (`role="region"`, `tabindex="0"`) de 7 a 40 px, y de 125 px a 1024. axe WCAG 2.2 AA sin violaciones en las tres variantes. Arnés `credito-detalle-cuota-angosto.spec.js` (plan en dólares con gastos, cinco columnas, 275 y 900 px, en las dos vistas): 4/4; con el código de main fallan 3.

**NO VALIDADO.** El plan en dólares con gastos en la instancia (cubierto por el arnés con la vista, el CSS y el JS reales), Safari físico y lector de pantalla real.

## Cierre funcional y seguridad local — comprobante (2026-12-16)

Misma rama. Pendiente de la etapa 2 del dólar («el comprobante puede cortar un importe negativo entre el signo y el número»), acordado con la
terminal de dolarización; la línea de dólares billete, su ayudante `SinCortarImportes` y sus pruebas quedan como estaban.

| Pantalla | Cambio |
|---|---|
| `Venta/ComprobanteFactura` (comprobante interno), cuadro de totales | Los importes (`.total-row > strong` y los dos importes del renglón «Recargo/Descuento del medio de pago incluido: neto … + IVA …», ahora en `span.importe`) van con `white-space: nowrap` y cifras tabulares. El nombre del plan aplicado (`data-plan-aplicado`) sí puede pasar de línea. El renglón suma `column-gap: 12px`: con importes largos el rótulo tocaba el importe |

**Validado.** Comprobante real de una venta con tarjeta en 3 cuotas (+12 %), con los importes del cuadro reemplazados por negativos de hasta 9 cifras, en Chromium (Chrome del sistema), Firefox y WebKit a 320, 390 y 1366 px: con la regla anulada se parten uno o dos importes según el ancho (el del renglón del medio de pago, entre «-» y «$»); con la regla, 0, sin desborde de página ni importes fuera del cuadro. Comprobante real a 390 y 1366 sin desborde ni violaciones de CSP. Pruebas de contrato de la vista y del renglón del medio de pago (`VentaDetailsAjustePlanUiContractTests`, `VentaDetalleRecargoIntegradoHttpTests`) y las del comprobante en dólares, en verde.

**NO VALIDADO.** Impresión en papel (la regla aplica igual en `@media print`) y un descuento real del medio de pago en la instancia (no hay planes con descuento sembrados: se inyectaron importes negativos sobre el comprobante real). Con un cuadro forzado a 200 px, más angosto que cualquier pantalla soportada, el Total negativo de 9 cifras queda fuera del cuadro en vez de partirse.

## Consolidación final — Confirmación con cobro mixto (2026-12-16)

Rama `integracion/consolidacion-final` (base `13f3afef`). Aceptación de pagos mixtos (D1 del propietario) sobre la copia sintética aislada
`TheBuryConsol_mixto`, con el dólar autorizado solo en esa copia. Sin cambios de reglas, montos, permisos ni contratos. Evidencias:
`D:\git\QA-AUDITORIA\consolidacion-final-20261216\pagos-mixtos` (`mixto-*.png`, `cobro-dolares-y-webhook.trx`).

| Pantalla | Cambio |
|---|---|
| `Venta/Confirmacion`, campo «Dólares que entrega el cliente» del componente `MonedaCobro` | Usaba `.field`, que vive en `caja-module.css` y esa pantalla no carga: quedaba sin fondo, borde ni relleno y con 20 px de alto. Ahora usa `venta-input`, como el selector de factura: 46 px, 49 px en móvil. Nueva Venta y el cotizador no cambian |
| Aviso de éxito al confirmar con «Pesos y dólares» | Agrega «y el resto en pesos»: antes decía «cobrada en dólares billete (US$ X)» aunque los dólares cubrieran solo una parte |

**Validado.** Como `cajero`, desde «Confirmar venta» del Detalle: resto en pesos en pantalla, rechazo en el navegador y en el servidor de los dólares que cubren todo el total y del campo vacío, confirmar, cobrar y facturar, y confirmar sin facturar. Caja en pesos y en dólares y comprobante coherentes. Sin desbordes ni errores de consola a 1440/1366/1280/1024/900/768/390/360, antes y después de la corrección; capturas a 1366, 768 y 390. Arnés `moneda-cobro-mixto.spec.js`: 4/4. Pruebas `CobroDolaresAlConfirmar*` y del webhook: 132/132.

**NO VALIDADO.** Venta pactada en dólares con cobro mixto en pantalla, porque fuera del laboratorio está cerrada (C-13 y VP-05); la cubren las pruebas de integración y el arnés. Tampoco se probó Safari físico ni con lector de pantalla real.

## Estabilización residual — Reportes y Configurar crédito (2026-12-17)

Rama `task/estabilizacion-residual` (base `0f00a198`). Sin cambios de reglas, montos, permisos ni contratos. Evidencias:
`D:\git\QA-AUDITORIA\estabilizacion-residual-20261217` (`a11y-reportes`, `simular-plan`).

**Reportes: `landmark-unique` (axe).** Nueve regiones de desplazamiento de tablas, en siete vistas, tomaban su nombre del título de la sección
(`aria-labelledby`) y repetían el nombre de la `section` que las contiene, así que había dos landmarks con el mismo nombre. Cada región
pasa a tener nombre propio con `aria-label`; el componente compartido (`role="region"` + `tabindex="0"`, patrón de tabla con
desplazamiento de Modern Web Guidance) no cambia.

| Vista | Región (nombre nuevo) |
|---|---|
| `Reporte/Margenes` | Tabla de productos |
| `Reporte/Iva` | Tabla de compras por alícuota · Tabla de ventas por alícuota · Tabla de notas de crédito fiscales por alícuota |
| `Reporte/ComisionesVendedores` | Tabla de resumen por vendedor |
| `Reporte/Morosidad` | Tabla de clientes en mora |
| `Reporte/MovimientosValorizados` | Tabla de detalle de movimientos |
| `Reporte/Ventas` | Tabla de ventas del período |
| `DiferenciasCambio/Index` (`/Reporte/DiferenciasCambio`) | Tabla de detalle por cobro |

**Validado.** Las siete vistas renderizadas por la app con datos sintéticos y todas las tablas pobladas (2 filas por tabla,
`ReportesLandmarksPobladosHttpTests`) y el contrato sobre todas las vistas (`LandmarksNombreUnicoContractTests`); con las vistas de
`0f00a198` las dos fallan. axe-core 4.14.1 en Chromium a 1440 y 390 sobre ese HTML: `landmark-unique` 9 nodos antes, 0 después; sin reglas
nuevas.

**NO VALIDADO localmente.** La ronda de interfaz sobre la app real (`regresion-manual.yml`), que se corre sobre el candidato.

**Configurar crédito: la simulación del plan con error.** Un 400 de `/Credito/SimularPlanVenta` (o un 500, o la red caída) dejaba el saldo a
financiar en «Calculando…» y el plan anterior a la vista. Ahora el resumen queda en «—», sin filas de cuotas, con el aviso visible y
Confirmar deshabilitado; cada cambio cancela en el acto la simulación en vuelo, cada simulación tiene tiempo límite (15 s) y ninguna
respuesta vieja cambia lo que se ve, tampoco durante la espera de 400 ms antes de la nueva.

**Validado.** Arnés `e2e-js/credito-simulacion-errores.spec.js` (8 casos, con los fragmentos de la vista y el JS reales bajo CSP estricta;
7 fallan con el JS de `0f00a198`) y capturas del panel con la vista y el CSS reales a 1440 y 390 antes y después.

**NO VALIDADO.** Un 400 real del servidor en la instancia (no hay un caso sembrado que lo provoque) y el wizard embebido de Venta con un
error real (usa el mismo JS; lo cubre `credito-embebido-inicializacion.spec.js` sin errores).

## Contraste de consistencia del índice con el código (2026-12-17)

Las ocho inconsistencias halladas al armar el índice, contrastadas con el código y el `git log` de `origin/main` (`799e8f0a`).
Solo se corrige lo que prueban el código, los commits o el texto literal de este historial; una fase del pipeline o una
aceptación visual no se deducen del código. Las secciones anteriores no se reescriben.

- **Seguridad.** El cierre del 2026-11-24 y la falta de `impeccable polish` (2026-12-14) son estados de proceso. Cambios
  posteriores ya registrados (`6531eb05`, `c259a7b6`, `30f5d2e1`). Sin cambios.
- **Reportes / `Index`.** `0197231d` (2026-12-12, UI 4) reescribió la vista después del cierre técnico del 2026-11-24; la
  variante sin `reportes.stock` sigue (`puedeVerStock`). Vale REQUIERE AJUSTE.
- **Devolución / `Detalles`, `NotasCredito`.** «Sin integrar» (GLOB-00) quedó viejo: `26248914` y `d577eb9a` entraron a
  `main` con #397 (`648e00d5`, 2026-12-11); correcciones hasta `8988d17a` (2026-12-16). Sin cierre registrado.
- **Órdenes de compra / `Details`.** El pendiente «Details 390/1024» (`2f129f5f`) lo retiró `d9ac7ec0` el mismo día al
  registrar la validación; `72f1a30d` exige `update`/`receive` en la vista, con prueba HTTP. La validación visual no se
  prueba con código.
- **Contratos.** «Sin cierre registrado» y «diferido» (GLOB-00) son anteriores a `c1c20fa3` (2026-12-13), que reescribió
  las tres carpetas; siguieron `32b2adfd` y `2fda031e` (2026-12-14). REQUIERE AJUSTE consta en `## Cierre técnico integral
  (2026-12-13)`. `5e10ae46` (2026-12-16, contrato en dólares) tocó `Preparar.cshtml`.
- **Listas de precio.** `c136816d` (2026-11-27) reescribió `Index`, `Form`, `Precios` y `FijarPrecio` en la rama de la
  modernización de Inventario (#384, `5823ce82`, 2026-11-28), cuyo alcance literal incluye «listas de precios» y que figura
  aprobada visualmente el 2026-11-28. El cierre técnico del 2026-11-24 era solo de `Index` y anterior. Fila del índice corregida.
- **Tabla inicial.** Registro histórico incompleto; el índice suma los módulos faltantes y la modernización reemplaza
  Catálogo y Stock (`0492004a`…`4995cac6`, 2026-11-27/28).
- **Fotos de Mercado Libre.** El pendiente de `## Estabilización integral (2026-12-13)` lo resolvió `e2bb627b`
  (2026-12-15): `img-src` admite solo `https://http2.mlstatic.com` (`Security/Csp.cs`), con `CspHttpTests` y
  `e2e-js/mercadolibre-imagenes.spec.js`.

## Mercado Libre — control del modo real (2026-12-17)

Rama `task/ml-control-modo-real`. Diseño: `docs/mercadolibre-control-modo-real-diseno.md`.

**Superficies nuevas o cambiadas:**
- tarjeta «Modo de operación» en Configuración;
- vista previa `ModoReal`;
- diálogos para activar y para volver a simulación;
- chip de modo en la cabecera del módulo y en el Panel;
- alertas del Panel en modo real y de órdenes simuladas sin resolver.

**QA visual real:** app propia contra LocalDB sintéticas nuevas, sin cuenta ni API reales de Mercado Libre, a 320, 768, 1024 y 1440 px. Sin desborde horizontal ni errores de consola.

**Estados validados:**
- Configuración en simulación y en real, como SuperAdmin y como Administrador. El Administrador solo puede volver a simulación.
- Vista previa bloqueada (P3) y vista previa con P6 en falta y A1–A5. P6 se validó en singular.
- Vista previa con todo cumplido.
- Diálogos: el foco va a «Cancelar» y Escape no envía nada.
- Contraseña incorrecta y usuario bloqueado (reproducido con una carrera real entre dos pestañas).
- Aviso de concurrencia con una vista previa vieja.
- Vista «Modo real activo» e historial.
- Órdenes simuladas sin resolver, en singular y en plural, en la tarjeta y en el Panel.

**Pendiente:** el estado del módulo sigue en `REQUIERE AJUSTE` porque no hay una cuenta real. El modo real se activó solo sobre bases sintéticas.

**Observación anterior a la rama:** el Panel cuenta como «Webhooks con error» los eventos retenidos en simulación (`MercadoLibreDashboardService.CargarWebhooksAsync`).

## QA-02 filas 9 y 10 — pasada visual (2026-12-18)

Hecha en la preparación de la instalación definitiva. El detalle está en `docs/cierre-final/cierre-residual-operativo.md`,
sección «QA-02, filas 9 y 10: pasada visual del 2026-12-18».

**Entorno:** previsualización propia sobre una base LocalDB sintética nueva, descartada al terminar. Chrome por Playwright, a 1366 y 390 px.
Los estados se produjeron en esa base y los datos de la fila 10 se cargaron por la aplicación.

**Superficies validadas:**
- Paso «Términos y Condiciones» del ingreso, con sus validaciones.
- `Reporte/Index` sin `reportes.stock`, y «Acceso denegado» por URL directa.
- Redirección real a «Acceso bloqueado».
- Baja de proveedor bloqueada por una orden de compra.
- Conflicto de concurrencia al editar un proveedor.
- Unidades globales con unidades y el tope de 50 movimientos.
- Barra de módulo de Órdenes de compra a 390 px: la pestaña activa cortada no se reproduce.
- Venta, confirmación, factura y devolución de una unidad con serie.

Sin desborde horizontal ni errores de consola.

**No validada:** la baja de proveedor bloqueada por cheques. Muestra el mismo aviso y la regla está cubierta por pruebas.

**Observaciones abiertas (preexistentes, sin corregir en esta tanda):**
- H-QA02-1: `Venta/Details` no muestra la unidad física vendida.
- H-QA02-2: la columna «Cliente / venta» de Unidades del producto muestra el id de la línea (`#<VentaDetalleId>`) como si fuera el número de venta.
- H-QA02-3 (menor): recorte de textos largos en los controles nativos del asistente de venta a 390 px.

## Corrección de defectos de frontend P0-1 a P0-6 y H-QA02 (2026-12-18)

Rama `task/frontend-p0-hqa02`, sobre `main` 9066c797. Corrige los defectos confirmados por la auditoría de frontend
(P0-1 a P0-6) y las observaciones H-QA02-1 a H-QA02-3 de `## QA-02 filas 9 y 10 — pasada visual (2026-12-18)`. Reapertura
acotada de pantallas cerradas: se conservó el diseño aprobado y solo cambió lo necesario para cada defecto.

**Cambios por superficie:**
- Catálogo, modal de edición del producto (P0-1): el costo real ya no se guarda en 0 al editar sin tocar los precios. El cálculo
  se rehace al abrir el `<dialog>` y, además, el servidor decide el costo: conserva el guardado si no cambió ningún componente
  (compra, envío, percepciones, otros) y, si cambió alguno, lo recompone; el valor del navegador solo se compara y no frena
  la edición. Los campos de margen (alta y edición) admiten valores negativos: con venta bajo el costo, el margen calculado
  bloqueaba el guardado en silencio, y la política vigente advierte sin impedir.
- Cliente (P0-2): `cliente-module.css` redefinía sin capa utilidades de Tailwind y le ganaba a `.hidden` y a las variantes
  responsive (el «Enviando…» del modal de incidentes quedaba a la vista). Quedan solo las reglas con valor propio.
- Global (P0-3): el bloque `@layer utilities` manual de `tailwind-input.css` anulaba variantes `lg:`/`xl:`. Se quitó y, para no
  cambiar el aspecto aprobado, se quitaron las variantes que nunca tuvieron efecto en `Venta/Details`, el asistente de venta,
  `OrdenCompra/Index` y las tarjetas de crédito del producto.
- Inventario (P0-5): `.inv-opciones` existía en las dos hojas del módulo con significados distintos. El diálogo de entidad
  conserva el nombre y declara su aspecto; los filtros de Unidades usan `.inv-filtro-opciones` (pierden el borde superior ajeno).
- Tickets y layout (P0-4): los avisos del evento `catalogo:toast` se ven en todo el ERP (antes solo en Catálogo) y se apilan en
  una región fija: el éxito y la advertencia de venta bajo el costo llegaban juntos y se superponían. Con el botón flotante de
  reporte a la vista (más de 1400 px), la región sube sobre su franja: antes el botón tapaba el final del mensaje.
- Índices con filtros plegables (P0-6): `aria-expanded` acompaña al estado del panel (Caja/Historial no lo traía).
- `Venta/Details` (H-QA02-1): cada línea con unidad física muestra «Unidad <código>» y «Serie <número>» en dos renglones, para no
  ensanchar la columna del producto.
- Unidades del producto (H-QA02-2): «Cliente / venta» muestra el número de la venta, enlazado a su detalle con `ventas.view`.
- Asistente de venta a 390 px (H-QA02-3): el producto elegido ocupa el ancho completo y, debajo de `md`, la unidad elegida se
  repite completa bajo el select (el control nativo la corta).

**QA visual real:** instancia propia de la rama contra una copia sintética de la base de aceptación. Comparación de estilos
calculados antes y después en 15 pantallas y 5 viewports (1440, 1280, 768, 390 y 360): solo aparecieron los cambios buscados.
Recorridos dirigidos de H-QA02 en los 5 viewports y avisos flotantes a 1920, 1440, 1280, 768, 390 y 360. Sin desborde horizontal
ni errores de consola. Revisión independiente de Codex: dos hallazgos medios, corregidos (margen negativo y validación del
costo enviado). La segunda revisión, sobre el delta, encontró que un oculto manipulado en el extremo de `decimal` desbordaba
la comparación con el costo resuelto (HTTP 500); corregido.

**Estados validados:** edición del producto sin cambiar precios, con un gasto agregado, guardada otra vez sin cambios y con el
gasto quitado (costo verificado en la base en cada paso); venta bajo el costo con gastos mayores al costo guardado; aviso de
error en Tickets y en Catálogo; éxito y advertencia juntos; panel de filtros plegado y
desplegado; venta con unidad y serie; unidad vendida con su número de venta enlazado; asistente sin unidad elegida, con unidad
elegida y al quitar la elección.

**Alta de producto desde el modal:** la valida en navegador la spec `e2e/producto-alta-modal.spec.js`, que corre en el job
Playwright del CI contra la app real con SQL Server. El modal calcula el costo real, el servidor guarda ese costo, el aviso de
éxito sale en la región compartida y editar después solo la descripción conserva el costo.

**Observaciones preexistentes, sin corregir:**
- A 1280 y 768 px la columna del producto de `Venta/Details` ya era angosta: el código de la unidad corta en los guiones.
- Asistente de venta: con stock no trazado en 0 y la unidad física elegida, sigue a la vista la advertencia «la cantidad supera
  el stock no trazado disponible» (pasa igual en `main`).

## Simplificación de frontend, O-2 y sin-internet (2026-12-19)

Rama `task/frontend-simplificacion`, sobre `main` 2c37ad83. Toma las optimizaciones opcionales de la auditoría de frontend del
2026-12-18 (sección A y B-2) que no cambian el aspecto aprobado, más la observación O-2 y la intermitencia de
`e2e-js/sin-internet.spec.js`. Reapertura acotada de pantallas cerradas sin cambio visual: el árbitro fue la comparación de
estilos calculados antes y después.

**Cambios:**
- JavaScript muerto: `caja-detalles-apertura.js` y `site.js` (sin consumidores); ramas y exports sin uso en `caja-abrir.js`,
  `credito-module.js`, `modulo-tabs.js`, `module-index.js` (quedan solo el panel de filtros), `catalogo-module.js`,
  `cotizacion-simulador-ui.js`, `horizontal-scroll-affordance.js`, `seguridad-module.js` y `movimientos-inventario-modal.js`.
- `csp-actions.js`: menos superficie invocable desde HTML. Se retiran `remove-closest`, `click-id`, `data-input-fn`,
  `data-key-fn`/`data-keys`, `data-change-next-opacity` y funciones de la lista cerrada sin uso; un test impide volver a usarlos.
- `shared-ui.js`: fuera el guard `[id$="Menu"]` (ningún id lo usa); `formatCurrency` reutiliza un único formateador.
  `Venta/Autorizar`, `Cancelar`, `Delete` y `Rechazar` ya no cargan `shared-ui.js` por segunda vez.
- CSS muerto: 122 reglas sin consumidores en 15 hojas (las inciertas y las de prefijo armado en JS quedan). Cliente y Venta dejan de
  duplicar el reset global de movimiento reducido, y Cliente la hoja canónica de scroll horizontal.
- `panel-borders.css` (sin reglas) deja de pedirse en cada página; `Views/Shared/_CreditoModuleStyles.cshtml` (sin reglas en uso)
  se retira con su único consumidor, `ConfiguracionPago/CreditoPersonal`.
- Recursos: copias sin uso de `wwwroot/lib` (jQuery sin minificar y slim, additional-methods, validación sin minificar) y la
  fuente completa de Material Symbols (3,9 MB) salen de la publicación; `venta-page-wizard.css` se enlaza solo en Create y Edit.
- Razor: los mapeos de estado repetidos de Mora, Devolución, Cotización y Documentos pasan a `Helpers/*Ui.cs` (`@using static`).
- Modal de devolución rápida: nombre accesible (`aria-labelledby`).
- O-2: la advertencia «la cantidad supera el stock no trazado» se calcula después de configurar el origen de stock y al elegir
  la unidad física.
- `sin-internet.spec.js`: la app local se abre en una pestaña nueva (en CI el `goto` se interrumpía por la página de error).

**QA visual real:** dos instancias, una con `main` y otra con la rama, sobre la misma copia sintética de la base de aceptación.
Comparación de estilos calculados de cada nodo, cajas, capturas y HTML normalizado en 36 pantallas de los módulos tocados, a
390, 768 y 1440: sin diferencias de estilo ni de caja. El HTML solo difiere en los `<link>` retirados y en el nombre accesible
del modal de devolución, y los helpers de Razor generan el mismo HTML. Las capturas difieren en unos pocos píxeles de
antialiasing: el mismo ruido que da capturar dos veces la misma instancia. La interacción es igual antes y después: menú de usuario,
notificaciones, panel y modal de incidentes, filtros plegables de Órdenes de compra y `Caja/Historial`, y menús «Más» de
Catálogo y de Cliente (1440 y 390). Envío real de `Cancelar`, `Delete`, `Autorizar` y `Rechazar` en la copia: el motivo vacío
se bloquea, sale un solo envío y aparece el aviso. O-2 se reprodujo en el asistente real con un producto con unidades físicas
y stock no trazado en 0: con la corrección, la advertencia aparece solo con el origen no trazado. Sin errores de consola.
Revisión independiente de Codex sin hallazgos.

**Estados sin datos en la copia:** cotizaciones guardadas, notas de crédito y documentos generados. Sus mapeos de estado
quedan fijados por un test unitario que recorre cada valor de los enums.

**Notas:** bajo movimiento reducido, Cliente y Venta pasan a usar el reset global (0.01ms en lugar de 0.001ms; imperceptible).
El asistente de venta y el cotizador conservan su propio escape de HTML, porque hay specs del arnés que los cargan sin
`shared-ui.js`.

**Pendiente o fuera de alcance:** O-1 (sin desarrollo, por decisión del usuario). De la auditoría de frontend del
2026-12-18 quedan A-14, A-17 y A-18 (beneficio marginal) y B-3 a B-14; cada uno pide su propia tanda con pruebas de
igualdad, y B-13/B-14 una decisión del propietario. La sustitución por CSS nativo (`:has()`, `<details>`, `hidden`) cae en
pantallas cerradas: se propone al reabrir cada una.

## Paleta y bordes de campos en toda la web (2026-12-19)

- `palette.css`: éxito `#34d399`, info `#38bdf8`, violeta `#c084fc`; token nuevo `--pal-field-border` `#736991`.
- Campos con borde >= 3:1 (regla global; ajustes en Cotización, y en campos rellenos sin borde de Tickets y Seguridad).
- `.bg-emerald-600.text-white` usa texto oscuro.
- Medido en escritorio 1440 y celular 390 sobre las pantallas principales. NO VALIDADAS: modales, drawers, pestañas
  internas, Venta/Create (sin caja abierta), detalles y ediciones, vistas de impresión.

## Dólares por permisos de módulo, cotizaciones, catálogo, venta/cotizador y caja (2026-12-19)

Rama `task/dolar-permisos-integral`, sobre `main` 681a5393 (con `main` addea9cb, #424, incorporado). Retira la autorización general de la
instalación (A10): las operaciones en dólares pasan a los permisos de cada módulo (`caja.dolares` y `ventas.pactardolares` son los únicos
nuevos y nacen solo en SuperAdmin). Reabre por pedido explícito del propietario pantallas cerradas (Layout, Inventario, Listas de precio,
Venta `Create`/`Edit`, Cotizador, Caja). Fuente funcional única: `docs/dolarizacion/permisos-y-configuracion.md`. No cambia ninguna
fórmula monetaria; los equivalentes en dólares son de presentación y los calcula el servidor.

**Cambios por superficie:**
- Encabezado global (`_Layout`): cotizaciones oficial (la efectiva; «manual» si corresponde) y blue «informativo», compra y venta, fecha y
  hora e indicador de desactualizada; «Sin cotización» si falta. `<details>` nativo sin JavaScript: chip con los valores desde 1280 px,
  resumen con panel entre 640 y 1279 px, icono con panel por debajo de 640 px. Lee de la base con caché corta; nunca consulta a los
  proveedores. El selector «Ver en» pasa al menú de usuario por debajo de 1536 px. Entre 640 y 1535 px el título de la pantalla ocupa
  hasta dos renglones antes de cortarse.
- Catálogo (también con filtro por categoría): columna «Equivalente US$» después del precio vigente, con un rótulo de la cotización usada;
  sin cotización no hay columna y un aviso lo explica; con cotización vencida se marca «Desactualizada». En modo dolarizado reemplaza la
  línea `Ref. US$` de la celda.
- Listas de precio (`Precios`) y Fijar precio: equivalente `≈ US$` como dato secundario; los términos del glosario no se parten. El modal
  de edición de producto no lo muestra a propósito (es carga de precio).
- Configuración de pago › Crédito personal: sección «Créditos en dólares» en la subnavegación existente (habilitación global con motivo,
  «admite dólares» por plan, tasa, gastos y financiación, historial); solo lectura sin `configuracion.update`. Los desplegables tienen
  marcador de abierto/cerrado y las tarjetas de cada plan, el ancho de su contenido. Se retiró `/Configuracion/CreditosDolares`, su
  pestaña y su entrada del menú.
- Nueva Venta (`Create`/`Edit`): franja de monedas en el paso Pago (moneda de la venta, de cobro y de visualización); equivalentes `≈ US$`
  por línea, total, descuento, recargo, armados y envío, que calcula el servidor. Pactar en dólares solo se ofrece con
  `ventas.pactardolares` (y la preferencia de ver en dólares solo lo sugiere si está permitido); cobrar en dólares, solo con `caja.dolares`.
- Ergonomía del asistente: encabezado en una fila (sin migas ni descripción fija); en el paso Cotizar, barra de avance fija de una fila
  con el paso actual y el aviso junto al botón, que queda a la vista en todos los anchos; los totales embebidos vuelven al flujo.
- Cotizador: `≈ US$` del total y de la cuota de cada plan; sin `ventas.pactardolares` no se ofrece la moneda del presupuesto. Cliente
  registrado primero y contacto libre plegado (DNI y teléfono juntos), totales en el hueco de la columna de Productos, comparador más
  denso; en angosto, «Ver guardadas» como botón de icono de 44 px con nombre accesible y el aviso y el mensaje en renglones propios.
  Contraste de los textos secundarios, foco visible en la cantidad, texto de al menos 12 px y tildes.
- Paso Cotizar y Cotizador: entre un 11 % y un 23 % más cortos en los anchos donde no entraban enteros, sin bajar el tamaño de texto
  (medidas en la evidencia).
- Cerrar caja (rediseño): indicadores por moneda, tarjetas de arqueo pesos | dólares, declaración opcional de dólares encontrados cuando no
  se esperaban (`<details>`), barra de acción fija con el aviso de cierre irreversible. Diferencia en dólares en vivo con signo y tono por
  moneda, todos los errores a la vez con foco en el primero y confirmación con ambas diferencias. El servidor exige y pega a su campo cada
  error (también por POST directo), con el mismo texto que el cliente. Botones de 44 px en pantallas táctiles.
- Historial, detalle del cierre y componente de dólares de Caja: clasifican con la tolerancia de cada moneda (chip por moneda en el
  detalle). La apertura menciona la diferencia en dólares del último cierre.

**Fases formales:** Nueva Venta y Cotizador: capturas «antes», evaluación heurística (Krug/Nielsen), crítica con el procedimiento de
`impeccable critique` ejecutado a mano (la herramienta no permite invocar la skill), implementación con `modulo-ui-refactor` y Modern Web
Guidance, QA, pulido y QA final; se aplicaron P1-1, P1-2 y los P2/P3 salvo los que son decisión del propietario. Cerrar caja: crítica
(evaluación única, declarada), pulido de P2/P3 y QA final.

**QA visual real:** copia propia de la base local, instancia aparte; cotización vigente, ausente y vencida (restaurada después).
- Encabezado y catálogo: Chromium, Firefox y WebKit a 360, 390, 768, 1024, 1366, 1440 y 1920; después de incorporar #424, Chromium a 390,
  768, 1366 y 1920 (encabezado en Venta y Producto con el panel abierto, sin cotización y vencida; títulos largos a 768, 1024 y 1366).
- Cerrar caja: Chromium, Firefox y WebKit en los siete anchos tras el rediseño (sin dólares esperados con sobrante, con dólares esperados
  con faltante, errores del cliente, confirmación y rechazo del servidor; Chromium también sin JavaScript); tras el pulido, Chromium a 390,
  768, 1366 y 1920. El botón de cierre queda a la vista sin desplazar en todos los anchos.
- Nueva Venta y Cotizador: Chromium a 390, 768, 1366 y 1920: sin desborde, consola limpia, foco nunca tapado por la barra fija, flujo con
  cliente obligatorio y contacto libre.
- Crédito personal «Créditos en dólares» (Administrador de solo lectura y SuperAdmin con formularios), Listas de precio, Fijar precio y
  Confirmación con cobro en dólares y mixto (importes correctos, sin guardar): Chromium a 390, 768, 1366 y 1920.
- axe (WCAG 2.2 AA): sin violaciones en Cerrar caja, Crédito personal, Confirmación con cobro en dólares, catálogo y encabezado con el
  panel; en Venta y Cotizador solo `aria-conditional-attr` de `tr.parent`, preexistente.
- Firefox y WebKit de lo cambiado después de incorporar #424 quedan para la corrida única de CI (pruebas proporcionales, pedido del
  propietario).
Evidencia y medidas: `D:\git\QA-AUDITORIA\dolar-permisos-20261219\`.

**No validadas en esta corrida (validadas el 2026-12-20, ver abajo):** pacto en dólares (VP-05) y créditos en dólares (C-12), que siguen
cerrados fuera del laboratorio; catálogo en modo dolarizado; `e2e/cotizacion-conversion.spec.js` (sin las cotizaciones sembradas).

**Limitaciones conocidas:**
- Cerrar caja sin JavaScript no muestra la justificación en pesos (igual que en `main`).
- A 768 px un título con un código largo sin espacios (por ejemplo «Confirmar E2EDESCPERM-0001») todavía se corta.
- Radios de «Moneda de cobro» con el acento del navegador y contador de notificaciones del layout a 10 px (componentes sin cambios en la
  tanda).
- `floating-ticket-action.js` no reacciona a cambios de layout sin desplazamiento (preexistente; la barra del paso Cotizar le deja lugar).
- Cinco formateadores de dólares locales sin migrar a `TheBury.formatUsd` (se migran al intervenir cada pantalla).
- Pruebas e2e frágiles a 390 px, preexistentes (el CI corre a 1366): T9 de `cotizacion-simulador.spec.js` (el grupo de planes sin el mejor
  precio arranca plegado) y el filtro por categoría de `venta-create-nombres-accesibles.spec.js` (en móvil los filtros arrancan plegados).

**Decisiones del propietario (resueltas el 2026-12-20):** se conservan los dos caminos para terminar desde el paso Cotizar y la tolerancia
de 0,01 en cada moneda; `caja.dolares` y `ventas.pactardolares` siguen solo en SuperAdmin (D-1: se delegan desde Seguridad → Roles); el
preflight se corre antes de cada despliegue (previsualización de aceptación: GO). Se implementaron las otras cuatro (abajo).

### Ajustes del 2026-12-20 (decisiones del propietario)

- **Franja del paso Cotizar:** la barra «Paso 1 · Cotizar / Siguiente: Cliente» era sticky dentro del panel y en posiciones intermedias de
  desplazamiento tapaba en parte campos y botones (hasta el 99 % de un control a 1366 y 1920). Ahora es una franja al pie de la columna
  del layout (que no se desplaza) y `<main>` le reserva su alto: medido a 390, 768, 1366 y 1920, ninguna posición deja un control debajo y
  el foco nunca queda tapado. Va después de `#step-panel-cotizar` (contenedor de consultas) y solo existe en Create; se oculta en los demás
  pasos y le deja su esquina al botón flotante de incidencias por encima de 1400 px.
- **Cotizador con la estética del ERP:** Hanken Grotesk, acento lima con tinta oscura y botones de 44 px como `.btn-erp-*` (antes Inter,
  menta y 40 px del mockup). El lima queda para la acción principal, el foco y la selección; lo informativo usa el azul de estado; el avatar
  del cliente y el rótulo «Total a cobrar» pasan a neutros. Contraste de los textos tocados ≥ 6,5:1. Solo CSS.
- **«Contar por denominación» dentro de Cerrar caja:** la calculadora del detalle de la caja pasa a un parcial y un script compartidos
  (`_ConteoDenominaciones`, `caja-conteo-denominaciones.js`; sin código duplicado). En Cerrar caja va plegada bajo el efectivo;
  «Usar como efectivo contado» copia el total, recalcula la diferencia, se pliega y devuelve el foco al campo, y deja el desglose en
  «Detalle del arqueo» solo si está vacío o conserva el suyo. Sus campos no pertenecen al formulario de cierre (`form=` a uno vacío):
  no se envían ni lo validan, y Enter pasa al campo siguiente.
- **Confirmación del cierre exacto:** también el cierre sin diferencias pide confirmar el cierre irreversible, con lo contado en cada moneda.

Fases formales: evaluación y crítica con el procedimiento de `impeccable` ejecutado a mano (la herramienta no permite invocar la skill),
pulido (tras la crítica: azul informativo y avatar neutro, que tomaban el lima) y QA final. QA en Chromium a 390, 768, 1366 y 1920 sobre
una copia propia: sondeo de superposición antes/después, medidas del paso Cotizar y del Cotizador (mismas alturas que antes del ajuste),
contraste, axe sin violaciones nuevas (solo `aria-conditional-attr` de `tr.parent`, igual que en `main`), consola limpia, sin desborde. En
Cerrar caja la confirmación del cierre exacto se abrió y se canceló (no se cerró ninguna caja). Harness: `caja-conteo-denominaciones` (4) y
`caja-cerrar-centavos` (5); e2e de Venta y Cotizador en la base sembrada como el CI, con el código de la rama (detalle en
`docs/e2e-omitidos-clasificacion.md` §4).

**Validación en laboratorio (copia descartable de `TheBuryDolar_f5`, código de la tanda):** catálogo dolarizado en 4 anchos (con filtro por
categoría, precios intactos); venta pactada en dólares con cobro en billetes y mixto, y presupuesto en dólares; sin `ventas.pactardolares` o
sin `caja.dolares` la opción no se ofrece y el POST manipulado se rechaza sin efectos; configuración de créditos en dólares con y sin
`configuracion.update` y otorgamiento de un crédito en dólares (cuotas = capital + interés). Todo pasa; la base original se restauró con
los conteos iniciales. Defectos preexistentes registrados (no de la tanda, iguales en `main`): la Confirmación de una venta en dólares de
cobro inmediato ofrece «Confirmar sin facturar», que el servidor rechaza; la ayuda del cobro dice «la venta sigue en pesos» en una venta
pactada en dólares. Informe: `D:\git\QA-AUDITORIA\dolar-permisos-20261219\LAB-VALIDACION.md`. Ambos se corrigieron el 2026-12-20
(`## Venta / Confirmación en dólares y ayuda del cobro (2026-12-20)`).

## Venta / Confirmación en dólares y ayuda del cobro (2026-12-20)

Rama `task/usd-confirmacion-fiscal`, sobre `main` 2765edd1 (#425). Corrige los dos defectos preexistentes que registró la validación en
laboratorio de la tanda de dólares y el mensaje de `CajaDolares/Recibir` que quedó como observación. Reapertura acotada de
`Venta/Confirmacion`, del paso de pago del asistente (`Create`/`Edit`), de `Venta/Details` (acción «Recibir dólares billete») y de
`CajaDolares/Recibir`; los estados de la tabla no cambian. Sin cambios de fórmulas, migraciones ni CSS (no hay utilidades nuevas); la
única regla del servidor que se toca reutiliza la de la Fase 4.9 al declarar un cobro pendiente (abajo).

**Cambios por superficie:**
- `Venta/Confirmacion`: una venta pactada en dólares de cobro inmediato (no crédito personal) se confirma y se factura en el mismo paso
  (VP-05; el servidor ya rechazaba confirmarla sin facturar). Ya no se ofrece «Confirmar sin facturar»; queda solo «Confirmar, cobrar y
  facturar» con la nota «Venta en dólares: se confirma y se factura (en pesos) en el mismo paso.» junto a la acción. Sin `ventas.invoice`
  el servidor degradaba la acción a «confirmar» y la rechazaba: ahora la pantalla muestra un bloqueo («la confirma un usuario con permiso
  para facturar») en lugar de un botón que fallaría. Regla única en `VentaConfirmacionViewModel.SeFacturaAlConfirmar`, que usan la vista y
  `BloqueosParaConfirmar`. Las ventas en pesos conservan los dos botones.
- `MonedaCobro` (componente compartido; asistente de venta, Confirmación y Cotizador): la ayuda tiene dos textos y `moneda-cobro.js`
  muestra el de dólares («La venta está pactada en dólares y se factura su equivalente en pesos; elegí cómo paga el cliente.») cuando el
  bloque recibe el total pactado (`data-total-usd`, contrato existente); sin él, el de pesos. Es la descripción accesible del grupo
  (`aria-describedby`); el texto oculto con `hidden` no se lee. En el Cotizador un presupuesto en dólares no se confirma ahí: conserva el
  texto de pesos. El contrato público del componente no cambia (el catálogo no requiere cambios).
- `Venta/Details` y `CajaDolares/Recibir`: una venta pactada en dólares cobrada en pesos o mixto ofrecía «Recibir dólares billete». El
  botón declaraba un cobro pendiente que bloquea el cierre de la caja y abría Recibir con «La venta sigue en pesos», para una recepción
  que el servidor siempre rechaza (Fase 4.9: los dólares se reciben al confirmarla). Se reutiliza esa regla: `ObtenerPendienteAsync`
  informa si la venta está pactada en dólares; Declarar la rechaza con el mismo mensaje que Recibir (`MotivoVentaPactadaUsd`); Details no
  ofrece la acción y Recibir dice «La venta está pactada en dólares.» y muestra la regla y «Volver a la venta» en lugar del formulario. El
  descarte de un pendiente anterior sigue disponible. Las ventas en pesos no cambian.

**Validación:** pruebas HTTP nuevas en `VentaCircuitoPermisosHttpTests` (venta en dólares sin «Confirmar sin facturar» y con la nota; venta
en pesos con los dos botones; sin permiso de facturar, bloqueo y sin acciones; la venta sigue en Presupuesto) que fallan con la regla
mutada; harness `moneda-cobro-mixto` (5, con la ayuda según la moneda y su descripción accesible) y `venta-confirmacion`. Revisión de Codex
N1 sin hallazgos. QA en Chromium sobre una copia descartable de `TheBuryDolar_f5` (código de la rama, restaurada después con los conteos
iniciales): en el asistente la ayuda cambia al elegir «Dólares (USD)»; Confirmación de una venta en dólares a 390, 768, 1366 y 1920 (un
solo botón de 44 px, nota visible, ayuda en dólares, sin desborde horizontal, consola limpia) y confirmación real con US$ 8 billete
(«confirmada, cobrada en dólares billete y facturada en un solo paso»); Confirmación de una venta en pesos con los dos botones y la ayuda
en pesos. Capturas: `D:\git\QA-AUDITORIA\usd-confirmacion-20261220\`.

**Validación de la segunda pasada (2026-12-20):** pruebas nuevas en `CajaDolaresCierreFase48Tests` (venta pactada en dólares cobrada en
pesos: Declarar y Recibir la rechazan y la caja cierra) y `PermisosDolaresHttpTests` (Details sin la acción y Recibir con la regla; la
venta en pesos conserva ambas), que fallan con la regla mutada. Revisión de Codex N1 sin hallazgos. QA en Chromium sobre otra copia
descartable de `TheBuryDolar_f5` (código de la rama; restaurada con los conteos iniciales): con el rol Cajero sin `ventas.invoice` en la
copia, la Confirmación de una venta en dólares muestra el bloqueo y ningún botón de confirmar a 390, 768, 1366 y 1920; una venta en dólares
confirmada y facturada con cobro en pesos no ofrece «Recibir dólares billete» en Details, y `CajaDolares/Recibir?ventaId=…` muestra la
regla a 390, 768, 1366 y 1920 (sin desborde, consola limpia).

## Configuración / ConfiguracionMoneda — UI/UX rehecha (2026-12-20)

Pedido del propietario sobre la auditoría UI/UX del mismo día (cuatro hallazgos altos): priorizar las cotizaciones y las acciones
frecuentes, reducir espacio y texto repetido, plegar lo avanzado, mostrar la configuración a quien solo puede leerla y pedir la
confirmación de variación solo cuando hay una variación excesiva. Fórmulas, permisos y restricciones sin cambios.

**Orden de la pantalla:** tarjeta de cotizaciones (componente compartido `DolarCotizacion`, sin cambios), retenida por variación (si
corresponde), «Actualizar la cotización» y «Actualización automática» en dos columnas, historial, dolarización, vuelto en dólares y
últimas consultas. El título visible queda en la barra superior y en la pestaña (`h1.sr-only`, STANDARD §4); el subtítulo permanente y
las explicaciones largas pasan a la ayuda `<dialog data-erp-ayuda>` (`_AyudaMoneda.cshtml`, sin importes). «Actualizar ahora» pasa a
botón primario.

**Plegables (`<details>` nativo, `.moneda-plegable` en `dolar-cotizacion.css`):** carga manual (abierta si vuelve con errores),
«Cambiar la configuración», «Cambiar la forma de aplicación», «Cambiar el tope», capacidad para la auditoría (abierta solo si el espacio
no alcanza para un año) y últimas consultas. «Vigente hasta» se oculta con `:has()` al elegir «Hasta que un usuario la quite».

**Solo lectura:** la actualización automática, la forma de aplicación y el tope del vuelto se muestran como valores (`dl`), no como
controles deshabilitados (STANDARD §6); quien puede configurarlos los cambia desde el plegable. El aviso es neutro («Solo lectura: tu rol
no permite…») y no nombra claves de permiso. Se quitó «(D48-02)» del texto visible.

**Confirmación de variación:** la casilla ya no se muestra de antemano. El servicio marca el rechazo de una carga manual por variación
excesiva (`ResultadoOperacionDolar.RequiereConfirmarVariacion`); el controller vuelve a mostrar el formulario con la casilla, sin
marcar, y una constancia del rechazo protegida con Data Protection (`Manual.TokenVariacion`: id del usuario y valor rechazado, vence a
los 30 minutos). La confirmación solo cuenta con esa constancia, para ese valor y ese usuario; el valor «confirmado» nunca se toma del
formulario (`[BindNever]`). Marcada sin un rechazo previo, con otro valor o con una constancia alterada, vencida o ajena, el servidor
vuelve a controlar la variación.

**Microcopy:** capacidad en KB por debajo de 1 MB, «Según {límite}», filtro del historial en línea y oculto sin registros.

**Validación:** pruebas nuevas en `MonedaConfiguracionPantallaHttpTests` (confirmación solo tras el rechazo; ignorada si se marca antes
aun enviando el valor a mano, con la constancia alterada, con otro valor o con la constancia de otro usuario; registrada con la
constancia propia y el mismo valor; falla si el servidor acepta la confirmación sin constancia; Administrador ve valores y no controles
deshabilitados) y aserción del indicador en
`DolarCotizacionServiceTests`; focalizadas de moneda, dolarización, conversión y permisos de dólares en verde. QA en Chromium sobre copias
descartables de bases locales (código de la rama; actualización automática apagada en la copia; ninguna consulta externa) con SuperAdmin
y Administrador a 1920, 1440, 1280, 768, 390 y 360: carga manual con variación excesiva, confirmación y registro; error de configuración
con el plegable abierto; ayuda; estado vacío; sin desborde horizontal; consola sin errores ni advertencias con CSP en modo Enforce.

**Modo dolarizado y retenida por variación (2026-12-20, copia descartable de `TheBuryDolar_f5`):** con un rechazo por variación
sembrado solo en la copia, SuperAdmin aceptó el valor retenido (diálogo primario, éxito, la sección desaparece y el oficial pasa a
$ 1.900 con la aplicada en $ 1.590, por la aplicación «Con vista previa»); el modo dolarizado mostró el aviso de cotización
pendiente, «Revisar aplicación», «Revisar reversión» y «Precios en dólares» (los cuatro enlaces responden 200). Administrador a
390 ve la retenida con «Aceptar este valor», la aplicación como valor, sin enlaces de aplicar ni revertir y con «Solo un SuperAdmin
puede activar o revertir la dolarización». 1440, 768 y 390 sin desborde; consola y log sin errores. La aceptación visual del
propietario sigue pendiente.

## Inventario / Productos — columnas configurables y precio en dólares (2026-12-20)

Pedido del propietario: ver el precio en dólares de los productos y poder agregar, quitar, mover, agrandar y achicar columnas en
`/Catalogo?tab=productos`. Reapertura acotada de la tabla de Productos; el resto de Inventario no cambia. Sin migraciones ni reglas de
precio, margen o cotización nuevas; sin utilidades Tailwind nuevas.

**Decisiones del propietario (2026-12-20):** columnas configurables por cada usuario (mostrar, ordenar, ancho y «Restablecer»), solo en la
tabla de escritorio; el dólar con el mismo peso que los pesos y a su lado, más importes en US$ como columnas opcionales y, con «Ver en USD»,
el dólar primero; preferencia guardada en el navegador, por usuario; «Costo» y «Costo US$» solo con `productos.update` (el margen sigue
visible como antes).

**Cambios:**
- Una sola lista de columnas (`ViewModels/ColumnasCatalogo.cs`) arma encabezado, celdas (`_ProductoFila`, una celda por clave) y el panel
  «Columnas» (`_Productos`). Columnas: Código, Categoría y Marca (ocultas), Stock, Precio vigente, Equivalente US$, Precio base, Precio base
  US$, Costo y Costo US$ (ocultas), Margen (sale de la celda del precio) y Comisión. Selección, Producto y Acciones son fijas. Cada una
  ordena (Stock, Código, Categoría, Marca, Precio base, Costo y Margen son nuevas); solo la columna ordenada lleva `aria-sort`.
- Lo oculto por defecto sale marcado del servidor (`data-col-oculta`): sin JavaScript la tabla es la de siempre. `inventario-productos-columnas.js`
  aplica la preferencia (`localStorage`, clave versionada por usuario), la vuelve a aplicar tras cada búsqueda, orden o página
  (`inventario:resultados`) y reordena las celdas existentes. Mover: botones Subir/Bajar del panel o arrastre del encabezado con mouse
  (umbral, marca de destino, Escape cancela; una búsqueda que reemplaza la tabla cancela el arrastre). Cada importe en pesos y su
  equivalente en dólares se mueven juntos: un orden guardado que los separe se muestra con el par unido. Ancho: botones o borde del encabezado (doble clic lo restablece); es un mínimo, nunca recorta
  un importe. Anuncios en una región `role="status"`.
- Dólar: «Equivalente US$» con el mismo peso que el precio en pesos. «Precio base US$» y «Costo US$» con la misma regla D-5 (referencia
  guardada si el catálogo está dolarizado; sin costo registrado, sin equivalente). Con «Ver en USD» la tabla lleva
  `data-moneda-principal="USD"` y cada importe en dólares va antes que su par en pesos, también sobre un orden guardado; en la tarjeta el
  equivalente pasa al primer lugar del importe. Los pesos quedan `data-moneda-fija`.
- La línea «código · categoría · marca» no repite lo que ya tiene columna a la vista (separadores por CSS).
- Tarjetas (< 720 px): misma composición que antes, con lugares explícitos que no dependen del orden elegido; las columnas que solo existen
  en la tabla no se muestran; el margen y la línea de costo del catálogo dolarizado siguen dentro de la celda del precio (`.inv-solo-tarjeta`).
- `InvUI.anclar` (posición del menú de fila, extraída de `inventario-productos.js`) también ubica el panel.

**Validación:** unitarias `ColumnasCatalogoTests` (orden con y sin cotización y con «Ver en USD», costo por permiso, equivalentes de base y
costo, referencias del catálogo dolarizado, orden por margen y por las columnas en dólares); HTTP `CatalogoColumnasHttpTests` (encabezado,
celdas y panel con la misma lista, marcas por defecto, pesos fijos, USD primero también en la respuesta parcial, sin costo para solo
lectura, sin columnas en dólares sin cotización) y `CatalogoEquivalenteUsdHttpTests` actualizada; harness `inventario-productos-columnas`
(13, con preferencias manipuladas y arrastre interrumpido) y `css-global-encabezados` (11); `e2e/ui-4e-layout-visual` (Catálogo). QA en Chromium sobre una copia de la base de la
previsualización (código de la rama), a 320, 390, 768, 1280, 1366 y 1920: valores por defecto, mostrar y ocultar, mover con botones y
arrastre, ancho con botones, borde y doble clic, recarga, búsqueda y orden parciales, Restablecer, recorrido con teclado, «Ver en USD»,
rol Vendedor (sin costo), sin cotización y catálogo dolarizado; sin desborde horizontal de la página y consola limpia.

**Pendiente o riesgo conocido:** con muchas columnas, la tabla se desplaza dentro de su contenedor (Producto no baja de 16rem).

**Costo en teléfono y tablet (2026-12-20, pedido del propietario al autorizar la previsualización):** con el catálogo dolarizado, la
tarjeta mostraba la línea «Costo $ … · ref. US$ …» a cualquier usuario (y el HTML la traía también en escritorio, oculta por CSS).
Ahora sale con la misma regla que las columnas Costo y Costo US$: solo si la lista de columnas del usuario trae Costo
(`productos.update`), igual en cualquier dispositivo. El margen sigue visible para todos. Prueba HTTP en `CatalogoColumnasHttpTests`
(falla con la línea sin la condición).

## Ayuda / Centro de ayuda — prototipo Ventas y Moneda (2026-12-20)

**Pedido:** centro de ayuda y manual interactivo dentro del ERP, sin servicios externos, que reutilice «¿Cómo funciona?». Se evaluaron
Starlight (descartado: segunda cadena de herramientas, CSP con `wasm-unsafe-eval` y manual público sin permisos), recorridos nativos con
posicionamiento por ancla (sin soporte en Firefox) y Driver.js 1.14.0 sobre la ayuda existente (elegido; copiado en `wwwroot/lib`).

**Qué hay:** catálogo en C# (`Helpers/Ayuda/CatalogoAyuda.cs`) con seis guías (Ventas: hacer una venta, confirmar/cobrar/facturar, de
cotización a venta; Moneda: tres monedas, actualizar la cotización, automática y vuelto) y dos recorridos. El texto vive una sola vez, en
parciales `Views/Ayuda/Guias/<Modulo>/`; el centro (`/Ayuda`) y los diálogos de Nueva venta y de Moneda los incluyen sin texto propio
(la ayuda de Moneda de #427 se movió a los parciales). `AyudaController` filtra por permisos (404 si no se puede ver la guía). Buscador
local con tildes y sinónimos. Botón «¿Cómo funciona?» siempre visible con sesión: abre el diálogo de la pantalla o el panel general
(buscador y guías de la pantalla y del módulo). Las cuatro ayudas anteriores (Cuentas por pagar, Listas de precios, Tesorería,
Valoración de stock) conservan su contenido y suman «Centro de ayuda» al pie. Simuladores de conversión y de retención por variación
con la regla real, por GET sin datos. Capturas reales con Playwright sobre datos sintéticos (`npm run ayuda:capturas`, workflow manual
«Capturas del centro de ayuda»), versionadas en `wwwroot/ayuda/capturas` con manifiesto de vistas de origen.

**Decisiones:** botón siempre visible (D1); Driver.js en `wwwroot/lib` (D2); capturas versionadas (D3); entorno de práctica fuera del
prototipo (D4). Los recorridos solo resaltan: no completan campos, no envían ni cambian de paso; el desplazamiento es inmediato porque
Driver.js descarta una tecla pulsada mientras la pantalla se mueve. Nueva venta exige caja abierta: la guía lo avisa.

**Validado:** centro, módulo, guía, buscador (con y sin resultados), panel general, estados vacíos (rol sin guías), diálogos de Nueva
venta y de Moneda, las cuatro ayudas anteriores con el pie nuevo y los dos recorridos de punta a punta con teclado, en Chromium a 390,
768, 1366 y 1920 px; sin desborde horizontal; consola sin errores. Roles: cada uno ve solo sus guías. Ningún recorrido creó ni modificó
ventas, cotizaciones ni intentos. Pruebas: `AyudaCatalogoTests` (permisos, pantallas, anclas, capturas y diálogos sin texto propio),
retención del simulador contra `DolarCotizacionService`, harness `ayuda-buscador-recorrido` y `encabezado-titulo-ayuda`. Dos corridas
de capturas dan los mismos archivos.

**Revisión independiente (Codex, solo lectura):** tres hallazgos P2 confirmados y corregidos. El recorrido exige todos los permisos
de la pantalla (los de la clase y la acción). Los diálogos de Venta y Moneda se arman con `Ayuda/_DialogoGuias`, que solo muestra
las guías permitidas. El buscador ya no falla con emojis.

**No validado:** lector de pantalla real (sí `role=dialog`, descripción y foco); Firefox y WebKit (solo en el CI); aceptación
visual del propietario.

**Validado después:** el workflow «Capturas del centro de ayuda» corrió en `main` el 2026-12-21 (ejecución 50705678957 sobre
`c32e4432`): éxito, con las cuatro capturas y el manifiesto en el artefacto.

**Pendiente:** pasar las cuatro ayudas anteriores al catálogo moviendo su contenido y sumar módulos por tanda (Caja, Clientes/Crédito,
Inventario…). Guía de mantenimiento: `docs/ui/ayuda/como-agregar-una-guia.md`.

## Venta / Rediseño UX/UI, entrega 1 (2026-12-21)

**Pedido del propietario:** rehacer el ERP módulo por módulo para un usuario de 60 años que lee con dificultad el texto chico. Ventas es el
primero. Entrega 1: nueva venta y cotizador, completar o editar, listado, detalle, confirmar, facturar, comprobante, autorizar, rechazar y
cancelar. Entrega 2, sin empezar: cotizaciones guardadas, devoluciones, notas de crédito y contrato. Sin migraciones ni dependencias nuevas.

**Cambios de pantalla:**
- **Escala de lectura** (`erp-legible.css`, tokens de `theme-ml.css`): 16 px, 15 en tablas, contraste 7:1, controles de 40 y 44 px.
- **Nueva venta** es el cotizador en una sola pantalla, con dos finales: «Cobrar ahora» y «Completar después». Se retiró el formulario vacío.
  Quien crea ventas sin permisos de Cotizaciones entra al formulario por pasos.
- **Completar o editar**: cuatro pasos (Productos y cliente, Forma de pago, Entrega, Revisar y confirmar), con «Volver» y «Continuar» en el
  mismo lugar, el total siempre a la vista y los errores junto al campo.
- **Listado**: búsqueda por número o cliente, filtros rápidos con contador, orden por columna, columnas configurables, «Ver» y «Más».
- **Detalle**: una acción principal por estado (`VentaAccionesUi`), secciones plegables, y Autorizar, Rechazar y Cancelar en `<dialog>`.
  Una venta facturada ofrece «Anular factura» y recién después «Cancelar venta»; el servidor no cambió.
- Barra del módulo: Ventas, Cotizaciones y Devoluciones, cada una con su permiso.

**Ajustes posteriores, con autorización del propietario:**
- **Descuento general.** Editar una venta lo borraba: la pantalla recalculaba con descuento 0 y guardaba ese valor. Ahora es un campo
  visible que solo cambia quien tiene `ventas.discount`. Sin el permiso, los descuentos aplicados (por producto y general) se ven en solo
  lectura en Completar venta y en el detalle; el formulario los envía en 0 y el servidor conserva los guardados, también si el permiso se
  otorga con la pantalla abierta (`DescuentosSoloLectura`, en el guardado y en el cálculo previo).
- **Crédito reservado.** Cancelar la venta o guardarla con otra forma de pago libera el crédito que todavía no se confirmó: queda
  `Cancelado`, sin saldo ni cupo, y la venta vuelve a «Por confirmar» (`VentaService.LiberarCreditoSinConfirmarAsync`). Uno confirmado, con
  anticipo o con pagos no se toca y el cambio se rechaza. La autorización pendiente se cierra sin darla por autorizada ni rechazada; motivos,
  fecha y quién la pidió quedan en la venta, en su historial y en la auditoría (`LiberarCredito`, `CerrarAutorizacionPendiente`,
  `RetirarAutorizacionAnterior`). Una autorización dada para el crédito anterior no vale para uno nuevo. En dólares rige la misma compuerta
  que al cancelar.
- **Cobrar** se ofrece solo con permiso, turno de caja, autorización resuelta y un estado válido; si no, se dice qué falta. El servidor ya lo exigía.
- **Primera cuota:** no había regla definida. Se propone un mes calendario desde el día comercial (`PrimerVencimientoPropuesto`), editable.
  Una fecha guardada se respeta; los créditos existentes no cambian.
- **«Por confirmar»** reemplaza a «Presupuesto» como nombre del estado: en el resto del ERP, presupuesto es el documento para el cliente.
  Alcanza también a Reportes › Comisiones.
- La observación automática dice «Plan cotizado, de referencia»; el detalle enlaza la cotización de origen.

**Validado:** Chromium a 390, 768, 1366 y 1920; Firefox y WebKit a 390 y 1366 (axe y ventas completas); teclado de punta a punta; roles
administrador, gerente, vendedor y cajero; venta en dólares en una base de laboratorio (pactada, con descuento, cobro mixto y en billetes,
crédito en dólares con contrato), sin habilitar nada en producción. Revisión de Codex en dos rondas: tres hallazgos confirmados y corregidos,
uno descartado (un nombre de filtro que nunca se publicó).

**No validado:** lector de pantalla real, impresión en papel del comprobante, envío de una devolución (entrega 2).

**Pendiente del propietario:** (1) activar o no el vencimiento automático de ventas a crédito abandonadas (existe y está apagado:
`docs/credito-borradores-vencimiento.md`); (2) los créditos que ya habían quedado reservados no se modificaron: los lista, sin escribir,
`scripts/sql/creditos-reservados-sin-venta-consulta.sql`. «Cobrar ahora» en dólares sigue con las restricciones de siempre, por su decisión.

**Aceptada por el propietario el 2026-12-21.** Antes de cerrarla pidió un último pulido de dólares, solo de presentación (sin cambios de
fórmulas, reglas, permisos ni restricciones):
- Una regla para todo el módulo: manda, en grande, la moneda de la venta; debajo, en chico, la otra. En dólares, «US$ 8,53» y «Se factura en
  pesos: $ 13.564,10»; en pesos, el equivalente lleva «≈» y es informativo.
- «Moneda de la venta» y «Moneda de cobro» se llaman igual en Completar, Confirmar, Detalle y la ayuda. La cotización se lee «Dólar a $ …»
  con su origen debajo.
- Cotización, resto en pesos y vuelto se muestran como una cuenta en renglones, con el resultado destacado. Si falta un dato o el cobro no se
  puede hacer, el mensaje dice qué hacer.
- El detalle distingue cobro en dólares billete, en pesos y dólares, y anticipo; muestra lo recibido y el vuelto real.
- Las cuotas en dólares muestran primero la primera cuota y el total, con su equivalente de hoy.
- La misma regla en Nueva venta y el cotizador se aplicó después, con su autorización (ver «Cierre de Ventas» en la entrega 2).

## Venta / Rediseño UX/UI, entrega 2 (2026-12-21)

**Pedido del propietario:** la misma lectura cómoda de la entrega 1 en cotizaciones guardadas, devoluciones, garantías, notas de crédito y
contrato de la venta. Sin migraciones, dependencias ni cambios de fórmulas, reglas, permisos o restricciones.

**Cambios de pantalla:**
- **Cotizaciones guardadas**: filtros rápidos con contador (vigentes, por vencer, vencidas, pasadas a venta, canceladas), columna «Vence»,
  orden por encabezado y columnas configurables. «Por vencer» son tres días: es un criterio de presentación.
- **Detalle de la cotización**: un solo total y «Pasar a venta» como acción principal; PDF, imprimir, presupuesto y cancelar en «Más
  acciones». Al pasar a venta se muestra solo lo que cambió; los importes y la conversión siguen siendo del servidor.
- **Devoluciones**: dos pestañas (Devoluciones y Garantías) con un solo juego de contadores que filtra, el próximo paso de cada una en
  palabras, fecha y búsqueda en vivo. Salieron «Radar operativo», «Motivos frecuentes» y la columna «Impacto» (sigue en la planilla).
- **Detalle de la devolución**: una acción principal por estado; motivos y confirmaciones en `<dialog>`; si caja, crédito o forma de cobro
  impiden seguir, se dice antes. «RMA» se lee «Reclamo al proveedor» (la numeración no cambia).
- **Devolver productos** (desde la venta): panel lateral en orden, qué devuelve, cómo se resuelve y por qué, con el importe y el botón siempre
  a la vista. Al terminar ofrece «Ver la devolución». Se retiró la casilla «Egreso de caja»: era obligatoria y el servidor ya la decidía.
- **Notas de crédito**: el saldo disponible manda; las vencidas van con las anteriores y no suman.
- **Contrato del crédito**: página normal con un bloque de estado, qué falta y una acción principal. Antes, diálogo a pantalla completa.

**Un solo listado.** `erp-listado.css` y `erp-listado.js` sirven a Ventas, Cotizaciones y Devoluciones; el detalle de cotizaciones y el de
devoluciones usan `venta-detalle.css`. Se retiraron `devolucion-index.js`, `devolucion-detalles.js`, `devolucion-module.js` y los estilos sin
uso del modal viejo, del estado de cotización y del diálogo del contrato.

**Defectos corregidos:**
- Una columna ocultada reaparecía al recargar (Ventas e Inventario): Razor escribía vacío el atributo que marca las fijas.
- En Garantías, el contador, el filtro y la etiqueta de «Por vencer» usaban criterios distintos. Los tres usan ahora el día comercial, que el
  filtro ya usaba.
- Una devolución aprobada con reembolso de una venta no cobrada por caja quedaba sin salida en pantalla: ahora ofrece «Rechazar», que el
  servidor ya permitía.
- Guardar una venta que no es a crédito, pero arrastra un crédito ya confirmado o con cobros, se rechazaba como si cambiara la forma de pago
  (efecto de la regla de liberación de la entrega 1). Ahora se guarda y ese crédito no se toca (`ArrastraCreditoLiberableAsync`).
- Al completar una venta en dólares con descuento general, el renglón en dólares se mostraba con el descuento ya restado y abajo se restaba
  otra vez. Las dos monedas muestran ahora el mismo subtotal; el total siempre fue el correcto (hallazgo de Codex).

**Validación:** Chromium a 390, 768, 1366 y 1920 px con datos, axe a 390 y 1366, teclado y foco, tres roles (gerente, vendedor, cajero), una
devolución completa por pantalla, pruebas focalizadas .NET, del harness y e2e a 1366, revisión de Codex con un hallazgo corregido.

**Cierre de Ventas, con autorización del propietario (2026-12-21):**
- **Nueva venta y cotizador en dólares.** «Moneda de la venta» queda a la vista, debajo de la entrega, para quien puede pactar en dólares; si
  no está disponible, se pliega y dice por qué. En dólares mandan los US$ en cada renglón, forma de pago y total, con los pesos de la factura
  debajo. Como el servidor no cobra una venta en dólares desde ahí, no se ofrece «Cobrar ahora»: queda «Completar después» (en Cotización,
  «Pasar a venta»). Permisos, restricciones e importes, iguales.
- **Cambios de producto: lo que se lleva el cliente sale del stock.** Al completar un cambio, lo devuelto volvía al stock y lo entregado no
  salía. Ahora sale en la misma transacción y una sola vez, antes de reingresar lo devuelto (`DevolucionService.Cambios.cs`). Por el mismo
  producto, solo; por otro, se elige en el diálogo, con su unidad si tiene número. Sin stock no se completa y se dice qué hacer. La diferencia
  de precio no se registra: es una decisión comercial pendiente. **Antes de actualizar una base con datos:** revisar los cambios aprobados y
  sin completar; si su salida ya se cargó a mano en Inventario, al completarlos saldría otra vez.
- **Botón «Columnas» (pedido del propietario):** competía con «Nueva venta» y estaba lejos de la tabla. Pasó al último encabezado, sobre
  «Ver / Más», sin recuadro (`_TablaColumnasBoton`), en Ventas, Cotizaciones, Devoluciones y Garantías; queda a la vista aunque la tabla se
  desplace. De paso, Ventas entre 1024 y 1279 px ya no deja «Ver / Más» fuera de la vista. Inventario conserva el suyo.
- **Vencimiento de cotizaciones.** Se comparaba con la hora UTC: vencían a las 21:00 del día anterior. Sirven hasta las 23:59 de su día en
  Argentina, igual en la conversión, la corrida diaria, los filtros y los contadores. El filtro por fecha y el número `COT-aaaammdd` usan el
  día argentino.
- **Presupuesto en dólares.** La hoja, el PDF y el presupuesto numerado salían en pesos aunque se hubiera pactado en dólares. Los tres
  muestran ahora los US$ pactados, con el total en pesos, el dólar usado y la frase de la factura (`CotizacionImpresaUsd`, una sola cuenta
  para los tres). Las plantillas guardadas no se tocan y los documentos ya emitidos no se regeneran. En pesos dicen lo mismo, salvo la
  cantidad del presupuesto y el remito numerados, que se escribía como plata («$ 2,00 x …»).
- **Descuentos.** «Confirmar la venta» mostraba el importe con el descuento general ya restado y lo volvía a listar debajo: ahora lo aclara, y
  nombra el recargo o descuento de la forma de pago. El detalle nombra los centavos del redondeo a pesos.

**Validación del cierre:** en un laboratorio de dólares, por pantalla y con los importes de la base al lado: venta con descuento, cobro en
billetes con vuelto, factura en pesos, dos devoluciones parciales (US$ 6,85 y US$ 6,85 más $ 15,91 suman los $ 21.805,35 cobrados) y
cotización pasada a venta y cobrada. Cambios de producto a 390 y 1366, con el stock comprobado y envíos simultáneos. Guion D-05: 14 de 14
escenarios, sin violaciones de CSP. Pruebas focalizadas .NET y del harness sobre la
rama completa.

**Sin validar:** Firefox y WebKit, y las pruebas de concurrencia contra SQL Server (quedan para el CI), lector de pantalla real e impresión en
papel.

## Configuración / Rediseño UX/UI integral (2026-12-21)

**Pedido del propietario:** tratar las diez secciones de Configuración como un único módulo, para una persona de 60 años que lee mal el texto
chico. Moneda, de cero; lo frecuente (dólar, recargos y tarjetas, envíos) primero. Sin migraciones, dependencias ni cambios de reglas,
importes, fórmulas, permisos o auditoría.

**Navegación.** Diez pestañas sueltas pasaron a cuatro grupos con segundo nivel: Ventas y cobros, Dólar, Créditos y mora, Datos y documentos
(`Helpers/NavegacionConfiguracion`, una sola definición con los permisos de cada controller). Documentos vuelve a tenerla. Mora y Recálculo
marcan «Configuración» en el menú. Las direcciones no cambian.

**Cambios de pantalla:**
- **Dólar:** cuatro vistas con dirección propia (`?tab=`). En «Dólar de hoy» manda el valor vigente con sus dos acciones; cargar a mano y
  revisar son ventanas. Un solo estado y un solo aviso, decididos en `Helpers/DolarHoyUi`. Ajustes: una frase por regla con «Cambiar».
  Precios en dólares: una acción principal según el estado y la vuelta a pesos aparte. Historial: tabla con filtros y columnas configurables.
- **Crédito personal:** sin «Resumen» ni pestañas internas; secciones plegables cuyo título dice el valor actual. Un error abre su sección y
  «Descartar» restablece sin salir. El historial del recargo por atraso tiene columnas configurables.
- **Mora:** 8 campos en lugar de 15. Los 7 que ninguna parte del sistema usa salieron de la pantalla y conservan su valor guardado.
- **Recálculo de puntajes:** primero «Ver qué cambiaría», después aplicar con confirmación.
- **Medios de pago:** la lista a un lado y el medio elegido al otro. Cada tarjeta es un renglón que ya dice sus cuotas («3 cuotas: recargo 10 %») y se
  despliega para editarlas.
  Ocho formularios repetidos en desplegables pasaron a un diálogo por entidad (medio, tarjeta, cuotas). Se elige «Recargo», «Descuento» o
  «Sin recargo» y el servidor recibe el mismo número con signo. Quitar y dejar de ofrecer piden confirmación; lo quitado queda plegado. Después
  de guardar la lista queda donde estaba, con el renglón marcado.
- **Envíos y armados, Rentabilidad:** una tabla editable y un formulario corto, con guardar siempre a la vista.
- **Datos de cliente, Prefijos:** una frase editable y un renglón por documento, con el error en su campo.
- **Documentos:** Plantillas, Reglas y Paquetes a la vista; Tipos, Datos de la empresa y Variables en «Más». Texto y vista previa juntos,
  datos por su nombre en lugar del código, y desactivar dice qué deja de generarse.

**Defectos corregidos:**
- Crédito personal: un límite menor que el del puntaje anterior se rechazaba al final, con los planes ya guardados y el aviso «No se guardaron
  los cambios». Ahora se controla antes de escribir (misma regla).
- Crédito personal: «Cancelar» en una ventana dejaba lo escrito y se guardaba con el siguiente «Guardar cambios».
- Mora, Prefijos, Documentos y la carga manual del dólar perdían lo escrito, o mostraban el error lejos del campo, después de un rechazo.
- Una plantilla inactiva figuraba como si se generara.
- Un aviso de validación corría la pantalla mientras se pulsaba otro control y se perdía el clic.

**Código.** Se retiraron `moneda-cotizaciones.js`, el ViewComponent `Dolarizacion` y los `<style>` y `<script>` de Crédito personal y de Medios de pago (más de 2.000 líneas). Lo común
quedó en `configuracion-general.{css,js}`; lo de cada grupo, en su hoja (catálogo §3).

**Validación:** Chromium a 390, 768, 1366 y 1920 px, axe a 390 y 1366, tres perfiles (edita, solo lectura, sin acceso), todos los estados del
dólar, comparación por SQL (guardar sin cambios no altera nada; un cambio altera solo su dato) y pruebas focalizadas .NET y del harness.

**Ajustes por la revisión del propietario (2026-12-21):**
- «Al pasar de solapa se reacomoda todo»: cada sección tenía su ancho (832, 960 o 1046 px) y su texto inicial corría el contenido a cuatro
  alturas distintas; además la barra de desplazamiento aparecía y desaparecía. Ahora todas ocupan el mismo ancho (`.cfg-page`, 76 rem), la
  explicación va dentro del primer bloque (`.cfg-intro`) y el lugar de la barra está reservado. Medido en 13 vistas a 390, 1366 y 1920 px con
  barra de desplazamiento real: solapas, título y primer bloque en la misma posición, sin saltos al cargar.
- «Las secciones se pierden con el fondo»: fondo `neutral-850` y contorno `neutral-600` (2,3:1; antes 1,25:1) en `erp-legible.css`. Alcanza
  también a Ventas, que usa las mismas piezas.
- «El recuadro de guardar termina raro»: estaba pegado al borde, sin cierre abajo y más angosto que las solapas. Es una tarjeta completa,
  separada del borde, y lo que pasa por detrás se apaga antes de llegar.
- Medios de pago: los botones dicen «Editar» («Cambiar medio» se podía leer como elegir otro).
- «Los recuadros de cuotas y descuentos no estaban en modo listado ni eran acoplables»: había un recuadro por tarjeta en dos columnas. Pasaron a
  una lista de renglones que se despliegan (`.erp-plegables`), y lo que se deja desplegado sigue así al guardar o al volver. Se probó antes una tabla
  única con todos los medios y el propietario la descartó: no volver a proponerla.

- El botón «Columnas» pasó al último encabezado de la tabla (`Shared/_TablaColumnasBoton`) en Historial del dólar, Recargo por atraso y Plantillas,
  igual que en los listados de Ventas, donde lo pidió el propietario.

**Aceptación:** el propietario aprobó el módulo completo el 2026-12-21, sobre la previsualización de `a4fbd871`; el cambio del botón «Columnas» es
posterior.

**Sin validar:** Firefox y WebKit (quedan para el CI), lector de pantalla real, el dibujo del PDF en el visor y la vista previa del contrato
con una venta real.

## Cierre funcional / Inventario, Medios de pago, Cambios y Créditos sin confirmar (2026-12-23)

Tanda `task/cierre-funcional` (desde `15012f6a`): los pendientes funcionales que dejaron #431 y #432. Sin migraciones. Decisiones del
propietario del 2026-12-22: el cambio compara los precios de hoy de los dos productos; la diferencia se cobra en efectivo o por transferencia;
el vencimiento alcanza el plan elegido sin contrato y los créditos sin venta vigente; se retiran los cinco endpoints sin consumidores.

**INV-UX-01, alta de unidades físicas.** Agregar unidades ya no puede dejar más unidades en stock que el stock del producto. Si al mismo
tiempo una venta, un cambio, otra alta o una conciliación cambia ese stock, gana una sola operación; la otra avisa «Otra operación acaba de
cambiar el stock de este producto. Recargá la página y volvé a intentarlo.» sin dejar nada a medias. Varias unidades juntas entran todas o
ninguna («Solo queda lugar para N…»). La conciliación cuenta las unidades y ajusta el stock en un mismo paso. Causa raíz: el alta leía el
producto sin seguimiento y nunca tocaba su versión de fila.

**CFG-UX-01, Medios de pago, Crédito personal y Envíos.**
- Un medio eliminado se vuelve a cargar desde «Agregar medio»: vuelve la misma fila, con su historial, y sus tarjetas y cuotas quedan en
  «Quitado» para elegir cuáles volver a usar (la baja no guardó cuáles estaban activas). Si el tipo ya existe, el mensaje lo dice; ningún
  error de la base llega a la pantalla. La baja y la recuperación quedan auditadas.
- Recargo general de crédito personal sin configurar: se muestra «Sin configurar» y guardar otra parte de la página ya no lo pasa a 0 (antes
  habilitaba financiar al 0 % los planes que lo heredan). Con un valor escrito, el campo vuelve a ser obligatorio.
- Guardar Envíos y armados sin cambios ya no crea filas en 0.
- Retirados `ListarTarjetasGlobales`, `ObtenerTarjetaGlobal`, `GetTarjetaConfig`, `CalcularCuotas` y `EliminarTarjetaGlobal` (sin
  consumidores según el historial de Git; responden 404).

**VTA-UX-01, cambio por otro producto.** Al completar, el diálogo muestra lo que devuelve y lo que se lleva, los dos a precio de hoy, y la
diferencia (la calcula el servidor). Si cuesta más, el cliente paga en efectivo (entra a la caja) o por transferencia (pendiente de
acreditar, como en una venta). Si cuesta menos, se le devuelve el saldo, nunca más de lo que pagó, en efectivo o con nota de crédito; una
venta que no se cobró por caja solo admite la nota. Si cuesta lo mismo, no se mueve dinero. Si el precio cambió desde que se mostró, pide
confirmar de nuevo; una venta pactada en dólares solo admite el cambio del mismo precio. El detalle del cambio dice cómo se resolvió y la
auditoría guarda los valores. El comprobante fiscal de la diferencia lo emite el sistema fiscal.

**CRE-UX-01, ventas a crédito sin confirmar.** Página nueva en Configuración › Créditos y mora › «Ventas a crédito sin confirmar»
(`/VencimientoCreditos`): se elige a los cuántos días sin movimiento se cancela sola una venta a crédito que nadie terminó (vacío o 0 la
apaga; máximo 90; queda auditado) y se ve, sin cambiar nada, qué pasaría hoy: cuáles se cancelarían, cuáles hay que revisar a mano, cuáles
no vencen y por qué, y el cupo que quedaría libre. El vencimiento automático sigue apagado en todas las instalaciones y la pantalla lo
dice; con `configuracion.view` es de solo lectura. Alcance (decisión del propietario): la venta sin plan, la venta con plan elegido y sin
contrato, y el crédito sin confirmar cuya venta ya no lo usa (cancelada, eliminada o pasada a otro medio); lo que tiene contrato, anticipo,
cobros, factura o crédito confirmado no vence, y los créditos sin venta se revisan a mano. Una venta vencida dice «Venció sin actividad
(N días)» en el listado, el encabezado y el historial; el crédito muestra la fecha y el motivo de su cancelación. Eliminar una venta «Por
confirmar» ahora libera el crédito que reservaba (antes quedaba ocupando cupo). Causas raíz: la regla vieja descartaba toda venta preparada
en una caja abierta (todas desde la fase 4.9), no veía el plan sin contrato ni los créditos en dólares, y la baja de la venta no liberaba
el crédito. Para la base real, `scripts/sql/creditos-vencimiento-simulacion.sql` da la misma lista en solo lectura.

**Validación (INV, CFG y VTA).** Pruebas focalizadas .NET de los tres frentes sobre la rama integrada (2.193 superadas, 0 fallidas) y
concurrencia en SQL Server con RCSI apagado y encendido (`[INV-01]`..`[INV-05]`, `[VTA-01]`..`[VTA-04]`, 16/16 en cada modo). En la
previsualización con datos sintéticos (Chromium): los cinco casos del cambio (más caro en efectivo y por transferencia, más barato en
efectivo y con nota de crédito, mismo precio) a 390, 768, 1366 y 1920 px, con la caja y la nota verificadas en la base; sin caja abierta, el
rechazo con su aviso y «Abrir caja»; axe sin violaciones en el diálogo; recuperar el medio y «Volver a usar» su tarjeta; el recargo
«Sin configurar» en solo lectura y como SuperAdmin (guardar otra sección lo conserva en NULL; 0 se guarda); Envíos sin cambios no escribe;
el lote de unidades que no entra se rechaza entero y el que entra se carga. Consola sin errores.

**Presentación de CRE-UX-01.** La tabla de la simulación es una tabla real que en el teléfono pasa a tarjetas (`data-erp-cards`).
El último movimiento va bajo la venta y el crédito, como en Tickets (STANDARD, tablas), para que a 768 px entren todas las columnas
sin desplazarse. La autorización pendiente que se cerraría figura dentro de Estado. En el historial de la venta (y de la devolución,
que usa la misma lista), el motivo que ocupa las dos columnas ya no le quita ancho al nombre del paso ni a la fecha
(`contain: inline-size` en el párrafo; la fecha conserva `minmax(max-content, 1fr)`).

**Validación (CRE y tanda completa).** Rama integrada: suite .NET completa con 11.988 correctas y 0 fallas (03c70f12). Todas las clases
SQL Server del workflow `fin-dev-sqlserver.yml` sobre LocalDB, con RCSI 0 y 1: 348 de 348 por modo, incluidas INV-01..05, VTA-01..04 y
CRE-01..05. Pruebas focalizadas de pantalla, contratos, CSP, ayuda y devolución (797 correctas sobre f5ea797a), harness e2e-js
completo (542, `verificar-harness` OK), `has-pending-model-changes` sin cambios, `css:check` y `git diff --check`. En Chromium
(previsualización :5310, datos sintéticos `CFPREV`), a 390, 768, 1366 y 1920 px: la simulación sin desbordes, con 4 que vencerían,
2 para revisar a mano y 2 que no vencen; el plazo (91 rechazado, 10 guardado y auditado, vacío lo apaga, 7 restaurado); el modo de solo
lectura con `configuracion.view` (un POST con token no cambia nada); la venta vencida por el servicio real (`V-CFPREV-CRE-08`) en el
listado, el encabezado y el historial; el crédito cancelado con su fecha y motivo; y el historial de la devolución. axe (WCAG 2.1 AA)
sin violaciones en `/VencimientoCreditos`, el detalle de la venta y el de la devolución, y consola sin errores propios. Falta la
aceptación del propietario y un lector de pantalla real.

**Revisión independiente.** Codex no pudo revisar: se cortó por el límite de uso de la cuenta (vuelve el 2026-12-26) sin emitir
hallazgos. La revisaron, en solo lectura, tres revisores `csharp-reviewer` (uno por frente), sin hallazgos críticos ni altos. Se
corrigió, con su prueba: el vencimiento del crédito de una venta que pasó a otro medio dejaba la venta trabada en «Falta el plan de
crédito» si venía de antes de #431 (ahora vuelve a ser una venta común, como el cambio de medio); una respuesta vieja de la vista previa
del cambio podía pintarse después de editar; completar un cambio informaba error si fallaba la lectura posterior; y una serie repetida
con un espacio al final se informaba como carrera y no como duplicada. Queda anotado (solo presentación): un motivo de cancelación
escrito a mano que empiece con «Venció sin actividad (» se muestra como vencimiento.

## Tipos de documento de identidad (2026-12-23)

Tanda `task/tipos-documento` (desde `03328098`). Pedido del propietario: además del DNI, las personas se identifican con LE, LC, CI,
Pasaporte, Documento extranjero, CUIT, CUIL o CDI, cada uno con su regla (longitud, números o letras y números). Decisiones del 2026-12-23:
entran el cliente registrado (titular y cónyuge), el cliente no registrado del Cotizador y su venta, el documento del titular de la empresa
y el del vendedor en los contratos; Pasaporte, CI y Documento extranjero llevan un campo opcional de 11 dígitos para el CUIL, CUIT o CDI; el
CDI se valida solo por sus 11 dígitos (CUIT y CUIL conservan el dígito verificador).

**Catálogo y parcial.** `Helpers/TiposDocumentoIdentidad` es la única fuente de las reglas: código guardado, nombre, abreviatura, expresión
regular, ejemplo y cómo se arma el CUIL. El número se normaliza (sin espacios, puntos, guiones ni barras, en mayúsculas) antes de validar y
de comparar duplicados. El parcial compartido `_TipoDocumentoOpciones` escribe las opciones de todo selector de tipo, con la regla en
`data-ident-*` (no `data-doc-*`, que es del módulo Documentos); `input-rules.js` filtra el tecleo y muestra la regla en la ayuda del campo.
El servidor valida igual. Un tipo viejo que no está en la lista se conserva visible.

**Pantallas.**
- Cliente (drawer de alta, edición, cónyuge, «Completar datos del cliente», listado con filtro por tipo, ficha y baja): cada campo muestra la
  regla del tipo elegido debajo; DNI, LE y LC arman el CUIL por partes; con CUIT, CUIL o CDI el CUIL es el mismo número (ya no se pierde al
  editar); con Pasaporte, CI o Documento extranjero el CUIL es un campo libre opcional. El listado muestra el tipo y debajo el número, sin
  cortarlo.
- Cotizador, contacto sin registrar: selector de tipo junto al número; el error de formato no repite la regla que ya está escrita debajo. Los
  detalles de la cotización y de la venta dicen el tipo («Pasaporte BB765432»).
- Crédito, Mora (Clientes en mora, Alertas, Ficha) y Dashboard: dicen el tipo real donde antes decía «DNI» fijo.
- Configuración › Documentos › Datos de la empresa: «Tipo de documento del titular» y «Número de documento», con la regla en la ayuda. La
  plantilla de contrato (Contratos) toma el tipo junto con el número; en solo lectura el selector se ve como los demás campos.
- Documentos impresos: el tipo del cliente se imprime «D.N.I.», «L.E.», «Pasaporte», etc.; `empresa.titularTipoDocumento` (nueva) sigue
  diciendo «DNI» para un DNI y para los demás usa el mismo texto que el cliente. Un fiador sin tipo se imprime como antes. Las plantillas
  guardadas con «D.N.I.» escrito a mano no se reescriben (ver «Correcciones posteriores» para las que siguen con el texto por defecto).
- CUIL: con CUIT, CUIL o CDI es el mismo número de documento también para los clientes guardados antes (que lo tienen vacío): el BCRA, la
  aptitud, la ficha y los documentos lo toman de ahí, sin modificar datos.
- Fiador sin tipo: `fiador.tipoDocumento` imprime «D.N.I.» y el número tal cual, como el contrato por defecto anterior.

**Esquema.** Migración aditiva `AddTiposDocumentoIdentidad`: `DniClienteLibre` pasa de 8 a 20 caracteres y se agregan las columnas de tipo
en Ventas, Cotizaciones, Empresa y Plantillas de contrato (vacía equivale a DNI, así lo guardado sigue igual). La huella de la venta solo
cambia si el tipo no es DNI.

**Validación.** Chromium a 390, 768, 1366 y 1920 en la previsualización propia (base sintética): listado, ficha, edición y baja de un
cliente con pasaporte; drawer de alta con Pasaporte, LE, CUIT, CI, CDI y DNI, y el paso Cónyuge; «Completar datos del cliente» (1366 y 390);
Cotizador con contacto sin registrar hasta guardar y pasar a venta; detalles de cotización y venta; crédito, Mora y Dashboard con un cliente
LE; Datos de la empresa con LE y su plantilla; vista previa de un contrato con el tipo del titular. Sin desborde horizontal ni errores de
consola. Pruebas xUnit y del arnés JS de los módulos tocados.

**No validado en navegador.** `PlantillaContratoCredito/CreateEdit` y `ConfiguracionContratoCredito` editables (exigen SuperAdmin; cubiertas
por pruebas HTTP), y un contrato de crédito impreso con cliente LE (cubierto por pruebas del motor de documentos). Falta la aceptación del
propietario y un lector de pantalla real.

### Correcciones posteriores (2026-12-23)

Pedido del propietario: resolver los riesgos y pendientes de la tanda y los defectos de su informe.

- **CUIL sin cargar.** El «00» + DNI + «0» con que el formulario guarda un CUIL vacío ya no se imprime en el contrato ni en los documentos,
  ni se muestra en el listado ni en la ficha, ni se manda al BCRA: `CuilHelper.EstaCargado` es la única regla. Decisión del propietario: sin
  CUIL se completa con ceros y la consulta falla; la aptitud lo evalúa como consulta fallida (requiere autorización, no «no apto»).
- **Misma persona con otro documento (decisión del propietario).** Alta, edición y «Completar datos del cliente» rechazan solo el mismo
  CUIL/CUIT/CDI cargado, con el nombre y el documento del otro cliente; el mismo tipo y número de documento se sigue rechazando como antes.
  El mismo número de persona con otro documento (el mismo DNI, LE o LC, o ese número dentro de un CUIT o CUIL de persona física, también el
  CUIL cargado junto a un pasaporte, una CI o un documento extranjero) se guarda y queda marcado como **posible duplicado**: insignia en el
  listado (tabla y tarjeta), aviso en la ficha con enlace al otro cliente y aviso al guardar desde el modal. Un número de documento es de una
  sola persona, así que la marca sigue aunque los dos tengan un CUIL válido y distinto (uno tiene el prefijo o el número mal, revisión T5);
  con el mismo CUIL no se puede guardar; corregir el documento que está mal o dar de baja uno quita la marca. Dos guardados a la vez con el
  mismo CUIL se serializan con un lock de aplicación en SQL Server (`ClienteConcurrencia.SerializarPorCuilAsync`, revisión T3) y la búsqueda
  de la marca es por igualdad con índice (`CuilHelper.CuilesDePersona`, revisión T2). Un CDI solo cuenta entero (sus números del medio no son un DNI). En la
  edición, un documento que no cambió queda como estaba guardado, así dos fichas gemelas que ya existían («07123456» y «7123456») se siguen
  pudiendo editar y completar.
- **Ceros adelante.** DNI, LE y LC se guardan sin ceros adelante (sin bajar del mínimo del tipo) y la unicidad compara también las formas
  guardadas con ceros. Nunca vuelve válido un número inválido (no agrega ceros ni recorta uno más largo que el máximo).
- **Cónyuge.** Un número sin tipo se guarda como DNI.
- **CUIL opcional de Pasaporte, CI y Documento extranjero.** Si se carga, exige prefijo y dígito verificador (el error dice el correcto).
- **Antigüedad laboral.** «Antigüedad» se guarda: columna nueva `Clientes.TiempoTrabajo` (migración aditiva `AddClienteTiempoTrabajo`, en el
  preflight F6 y en la línea base del esquema).
- **Puntaje inicial.** Un cliente nuevo arranca con puntaje 0, el de «cliente nuevo» de la tabla de cupos y el que da el recálculo sin
  historial; con 1 quedaba con cupo $0. No hace falta recalcular clientes anteriores: el propietario va a recrear la base.
- **Plantillas.** `--configurar-documentos` le agrega una versión nueva, con el tipo de documento en variables, a una plantilla de contrato
  que sigue exactamente con un texto por defecto anterior (reconocido por su huella); las editadas, las versiones anteriores y los documentos
  emitidos no se tocan. El contrato legado tiene `{{COMPRADOR_TIPO_DOCUMENTO}}` y lo usa en el texto por defecto de una instalación nueva;
  las plantillas legadas ya guardadas no se reescriben.
- **Inventario › Nuevo producto.** En la solapa Stock, la casilla «Requiere número de serie» se marca según el «Control de serie por
  defecto» de la categoría o la subcategoría elegida, y se puede cambiar antes de guardar; la edición no cambia. Al reabrir el alta ya no
  quedan la categoría y la marca anteriores en los campos ocultos.

**Validación.** Pruebas xUnit de las clases tocadas y del arnés JS del alta de producto; comparación del esquema en un SQL Server descartable
(166 migraciones, sin novedades). Chromium en la previsualización propia: «Nuevo producto» a 390, 768, 1366 y 1920 (casilla con y sin el
ajuste, al borrar la categoría, foco visible y al reabrir); edición de cliente a 1366 y 390 con la persona repetida y con el verificador del
CUIL opcional; Antigüedad guardada y releída.

## Configuración / Calidad de datos — pantalla nueva y avisos en Clientes, Proveedores y Catálogo (2026-12-24)

Pedido del propietario (migración de maestros del sistema anterior): los datos que falten o haya que revisar en clientes, productos,
proveedores, categorías y marcas tienen que poder filtrarse y avisarse, para que se completen; mientras tanto el servidor impide lo que no
se puede hacer sin ellos (por ejemplo, sin domicilio no se factura).

- **Ubicación.** Configuración › Datos y documentos › «Calidad de datos» (`CalidadDatos/Index`), no una entrada nueva en el menú lateral
  (STANDARD §15 bis). Permiso `calidaddatos.view`; «Revisar todos» exige `calidaddatos.revalidate`. Por defecto solo SuperAdmin y
  Administrador; a otros roles se les asigna en Seguridad.
- **Pantalla.** Patrón `erp-listado`: búsqueda en vivo, pestañas por entidad con su cantidad (`erp-filtros-rapidos`, `aria-current`),
  «Más filtros» en un popover (qué falta, importancia, lo que falta resolver o lo ya resuelto, activos o inactivos) y la tabla con tarjetas en
  teléfono. Cada registro lista sus problemas con la importancia («Bloquea», «Por completar», «Para revisar», «Aviso»), qué hacer y qué no se
  puede hacer mientras tanto. «Completar» lleva a la edición del registro y vuelve a la misma búsqueda; sin el permiso de edición se dice «Tu
  rol no permite editarlo». En lo ya resuelto la insignia es «Resuelto», con la fecha (hora comercial).
- **Resolución.** Un problema se resuelve solo cuando el dato se corrige y se vuelve a revisar (al guardar el registro, por cualquier
  camino, o con «Revisar todos», que no cambia datos). No hay «marcar resuelto» a mano.
- **Avisos en pantallas cerradas (cambio acotado).** `CalidadDatosAviso` en los listados de Clientes, Proveedores y Catálogo (cantidad con
  enlace «Ver cuáles» a la pantalla filtrada) y en `Cliente/Edit` y `Proveedor/Details` (los problemas de ese registro; en el cliente, la
  solapa del formulario donde se carga el dato). No hay aviso por registro en el modal del producto: el costo pendiente de todos los
  importados lo volvería ruido. Los listados no cambian su búsqueda ni sus filtros.

**Validación.** Pruebas xUnit del servicio y HTTP (permisos, parcial, enlaces, antiforgery, mensaje de la revisión). Chromium a 390, 768,
1366 y 1920 sobre una base descartable con un paquete sintético: las cinco pestañas, estado vacío, sin resultados, popover (Escape devuelve
el foco), búsqueda en vivo, filtro por problema, página 2, lo ya resuelto, la confirmación y el resultado de «Revisar todos», completar un
domicilio desde la pantalla (sale de lo que falta y aparece en lo resuelto) y el enlace de un producto (abre su modal de edición); los
avisos de las cinco pantallas anfitrionas. Sin desborde horizontal de la página ni errores de consola. Queda la aceptación del propietario
y un lector de pantalla real.

### Descargar la lista y corregir con una planilla (2026-12-24)

Para completar muchos datos de una vez (por ejemplo los CUIT de los proveedores importados) sin pasar registro por registro.

- **Acceso.** Encima de la tabla de Calidad de datos, solo si hay resultados: «Descargar la lista» (`calidaddatos.export`, un CSV con una fila
  por dato, de lo filtrado) y «Corregir con una planilla» (además `calidaddatos.correct` y el permiso de edición del maestro; no se ofrece en
  lo ya resuelto).
- **`CalidadDatos/Corregir`.** Tres pasos numerados: descargar la planilla de lo filtrado (hasta 5.000 registros; si son más, se pide filtrar),
  completar solo las columnas listadas (celda vacía = sin cambio) y subirla. El campo de archivo es el nativo con `::file-selector-button`
  (Modern Web Guidance), etiqueta visible y ayuda en `aria-describedby`. Debajo, «Tus planillas anteriores» con su estado.
- **`CalidadDatos/Correccion/{id}`.** Vista previa antes de aplicar: qué cambia en cada fila (antes tachado → después), qué dato se resuelve
  o aparece, y las filas con errores con su motivo («Con errores», «Cambió después de descargar», «Ya no existe»). «Aplicar N cambios» pide
  confirmación (`data-confirm`, tono primario) y se aplica una sola vez; «Descartar la planilla» no cambia nada. Después, la misma página
  muestra el resultado (aplicada, descartada o interrumpida) según lo que de verdad se aplicó en cada fila.
- **Mensajes.** Éxito si se aplicó todo lo que la vista previa mostraba para cambiar (las filas con errores ya estaban a la vista); error solo
  si algo falló al aplicar. Singular y plural concuerdan («Se corrigió 1 proveedor», «1 no se pudo corregir»).

**Validación.** Pruebas HTTP (permisos de cada acción, antiforgery, descarga filtrada, vista previa sin cambios, aplicar una sola vez, firma
alterada, registro modificado o borrado, cambio entre la vista previa y aplicar, fórmulas, costos sin `precios.apply`, archivos ajenos,
descartar) y unitarias de la lectura de celdas. Chromium a 390, 768, 1366 y 1920: listado con herramientas, Corregir (con y sin planillas
anteriores), vista previa de clientes y de productos, planilla sin nada para cambiar, archivo ajeno, diálogo de confirmación (también abierto
directamente en teléfono), cancelar (el foco vuelve a «Aplicar»), resultado, descartada, foco visible del campo de archivo con el teclado.
Sin desborde ni errores de consola. Queda la aceptación del propietario y un lector de pantalla real.

### Costo sin cargar en pantallas cerradas (2026-12-24, misma tanda)

Los productos importados entran con costo 0 («Sin costo», DEC-02: un costo desconocido nunca se trata como cero). Cambios acotados, con la
convención D-15 que ya usaban reportes, catálogo, valoración y kardex:
- **Inventario / modal de edición** (`producto-precio-calculo.js`): sin costo, «Ganancia %» y «Ganancia en pesos» quedan vacíos con el texto
  «Sin costo» en vez de mostrar el precio entero como ganancia. Al cargar el costo, el precio de venta no cambia (antes pasaba a ser igual al
  costo, porque el margen era 0 %): se calcula la ganancia, también mientras se escribe tecla por tecla, y borrar el margen para escribir
  otro no lo reescribe. Prueba del arnés `producto-editar-costo-real` (falla con el script anterior).
- **Inventario / alertas** (`Criticos`, `Estadisticas`): «Valor en riesgo» agrega «Quedan fuera N sin costo registrado.» y la fila muestra
  «Sin costo». Regla local `.inv-resumen dd .inv-ayuda-texto` (en su línea, peso normal): `.inv-sub` no sirve porque corta con puntos
  suspensivos.
- **Lotes de precios / vista previa**: el margen sin costo se muestra «—» (la vista ya lo admitía; el servicio guardaba 0). Un lote
  «% sobre el costo» con productos sin costo avisa en la simulación y, al aplicar, dice cuántos no tienen costo en vez de pedir que se
  corrija el porcentaje.
- **Listas de precio** (`Precios`, Fijar precio) e **historial de precios del producto** (`CambiosPrecios/Historial`): costo «Sin costo» y
  margen «—». El Excel del historial escribe «Sin costo registrado» y deja el margen vacío; el de valoración deja vacía «Costo de ficha».
- **Proveedor / ficha** (productos, `proveedor-module.js`) y **Precios en dólares**: el producto sin costo dice «Sin costo».

**Validación.** Chromium a 390, 768, 1366 y 1920 sobre una base descartable con el paquete sintético: modal (abrir un importado y cargarle
el costo: el precio queda en 101.500, ganancia 41.500, margen 69,17 %), Productos críticos y Estadísticas con dos productos sin costo y uno
con costo. Segunda pasada, misma matriz, otra base descartable: `Precios` y Fijar precio con un precio fijado desde la pantalla a un
producto sin costo y a otro con costo, el historial de ambos, la ficha del proveedor con dos productos vinculados (filas temporales) y
Precios en dólares en modo dolarizado (estado fijado en la base descartable como en `DolarizacionHttpTests`). Sin desborde ni errores de
consola, log sin errores. Mercado Libre (`Listing`) queda fuera de esta tanda: no tiene que ver con la importación y sigue estimando la
ganancia con el costo en 0 (pendiente).

## Clientes y Proveedores / Index — por defecto solo activos (2026-12-24)

Pedido del propietario: un cliente o proveedor inactivo no inicia operaciones nuevas y la importación dejó inactivos a la mayoría,
así que los listados arrancan mostrando solo los activos.

- **Filtro «Estado»** (Activos, Inactivos, Todos), con el valor en la URL (`Estado` en Clientes, `estado` en Proveedores; helper
  `EstadoActividadListado`). Clientes conserva su selector; en Proveedores la casilla «Solo activos» pasa a ser el mismo selector. El
  estado por defecto no cuenta como filtro aplicado ni lleva chip; «Inactivos» y «Activos e inactivos» sí. Ordenar, paginar y
  «Reintentar» conservan el estado.
- **Totales**: dicen qué cuentan («N clientes activos», «N proveedores inactivos»; con «Todos», Proveedores agrega «· N activos»).
- **Vacío con inactivos ocultos**: si la búsqueda solo encuentra inactivos, «No hay … activos» con cuántos inactivos coinciden y «Ver los
  inactivos», en lugar de «No hay clientes registrados» o «Todavía no cargaste proveedores». El alta de proveedor sigue visible.
- **Órdenes de compra / Edit**: una orden ya hecha conserva su proveedor aunque esté inactivo (opción «(inactivo)»); antes el formulario
  quedaba en «Seleccione un proveedor». Validado por prueba HTTP; sin QA visual propia.

**Validación.** Chromium a 390, 768, 1366 y 1920 con la base de revisión de la importación (solo lectura): los tres estados de cada
listado, los dos vacíos con inactivos ocultos (1366 y 390), elegir en el selector, ordenar, página 2, quitar el chip y «Ver los
inactivos». Sin desborde ni errores de consola. Selector en lugar de botones de opción para seguir el patrón de las barras de filtros.

## Inventario / Catálogo — por defecto solo productos activos (2026-12-24)

Pedido del propietario, como en Clientes y Proveedores: un producto inactivo no entra en ventas ni cotizaciones nuevas, y la importación
dejó inactivos a la mayoría.

- **Filtro «Estado»** en «Filtros»: «Productos activos» (por defecto), «Productos inactivos» y «Activos e inactivos» (`estado` en la URL,
  helper `EstadoActividadListado`). Solo lo que no es el valor por defecto cuenta en «Filtros (N)» y en «Limpiar filtros». Ordenar y
  paginar conservan el estado; «Seleccionar los N resultados» toma lo filtrado.
- **Total**: «N productos activos» o «N productos inactivos».
- **Vacío con inactivos ocultos**: «No hay productos activos que coincidan», cuántos inactivos coinciden y «Ver los inactivos».

**Validación.** Prueba HTTP (los tres estados y el vacío con inactivos ocultos). Chromium a 390, 768, 1366 y 1920 con la base de revisión
de la importación (solo lectura): 724 activos, 1139 inactivos y 1863 en total; elegir en el selector sin recargar, página 2 y «Ver los
inactivos» (390 y 1366). Sin desborde ni errores de consola.

## Planillas — bajar lo filtrado y cambiar datos en Excel o CSV (2026-12-24)

Rama `task/planillas` (tanda A del plan de planillas; decisiones D1–D6 del propietario del 2026-12-24: solo botón, sin API;
Excel y también CSV). Pantallas nuevas `Planillas/Index?entidad=…` («Planillas de clientes», «… de proveedores», «… de
productos», «… de categorías», «… de marcas») y `Planillas/Lote/{id}` (vista previa y resultado), y botón «Planillas» en los
listados de Clientes, Proveedores y el Catálogo (Productos, Categorías y Marcas), que lleva el filtro del listado.

**Qué hace.** «Cambiar datos con una planilla» (clientes, proveedores y productos): descargar en Excel o CSV lo que muestra el
listado (hasta 5.000 filas), cambiar las columnas de título amarillo, subirla y revisar qué cambia antes de aplicar; aplicar una
sola vez, con el servicio de cada maestro, y la fila que alguien cambió después de descargar no se pisa. «Bajar la lista» (los
cinco maestros): lo filtrado con las columnas del listado, hasta 50.000 filas, para consultar; no se vuelve a subir. Abajo, «Tus
planillas anteriores». Una acción principal por pantalla: con permiso para cambiar datos, la descarga de la planilla; si no, bajar
la lista.

**Permisos (D6).** Bajar: ver el maestro y su «Exportar» (`clientes.export`, `proveedores.export` nuevo, `productos.export` para
productos, categorías y marcas). Cambiar datos: además «Planillas: cambiar datos por planilla» (`<maestro>.importar`, solo
SuperAdmin y Administrador) y el permiso de edición de su pantalla; la planilla trae los datos de hasta 5.000 registros, así que
también exige «Exportar» y su descarga se audita como exportación. El botón aparece solo si la pantalla deja entrar
(`PlanillasUi`). Una base limpia pasa a 639 permisos (`docs/instalacion-definitiva.md`).

**Componentes.** Promovidos desde Calidad de datos (se movieron, no se copiaron): los pasos, la vista previa y la lista de
planillas anteriores son parciales compartidos (`_PlanillaPasos`, `_PlanillaFilas`, `_PlanillasAnteriores`) y sus estilos pasaron
a `planillas.css`; el motor (`EscritorPlanilla`, `LectorPlanilla`, `PlanillaService`) es el mismo para las dos pantallas. Calidad
de datos suma la planilla en Excel y no cambia de rutas ni de columnas. Registrados en `UI-COMPONENT-REGISTRY.md`. El menú
marca el módulo del maestro (`ViewData["ControladorDelMenu"]`, nuevo en `_Layout`).

**Correcciones de la revisión en pantalla.** «1 deja de estar activo» en singular; el error de un código de categoría o marca
nombra la hoja «Listas válidas» y su columna; en «Cambiar datos», «Datos por completar» compara con lo que le falta hoy al
registro (un registro sin diagnosticar mostraba como causados por el cambio problemas que ya tenía); una planilla subida de nuevo
después de aplicarla queda «sin cambios» en lugar de «Cambió después de descargar»; en Clientes, en el teléfono, las acciones
bajan a una segunda fila en lugar de partir su texto en tres líneas; el ancho mínimo de la columna del registro rige desde 1280 px
(a 768 la tabla desbordaba).

**Validación.** Previsualización propia (`:5350`, base sintética `TheBuryPlanillas_Preview`, dos proveedores de prueba cargados
en esa base) en Chromium a 390, 768, 1366 y 1920: las cinco «Planillas de …», la vista previa con cambios, errores, conflicto y
«no trae nada para cambiar», la confirmación, el resultado, descartar, los botones de los cinco listados, Calidad de datos
(`Index`, `Corregir`, `Correccion`) y el gerente (solo «Bajar la lista» de clientes y proveedores; sin `productos.export`, no
entra a las de productos). Ida y vuelta real: Excel de clientes y productos, y CSV de proveedores guardado en Windows-1252 como lo
deja Excel. Sin desborde ni errores de consola; teclado en orden y con foco visible. Pruebas: `PlanillasHttpTests` (11),
`PlanillasMotorTests`, Calidad de datos, contratos de acciones que cambian datos (inventario versionado regenerado), matriz de
permisos y listados.

**Pendiente.** Aceptación del propietario en la previsualización; un lector de pantalla real; la guía del centro de ayuda,
después de la aceptación. Tandas siguientes del plan: precios (B), altas y deshacer (C).

**Con el filtro «Estado» del Catálogo (#439).** Las planillas de productos leen el mismo parámetro `estado` del listado: por
defecto solo activos, como el Catálogo; el botón lo lleva y la pantalla lo dice («solo inactivos», «activos e inactivos»).

## Configuración / Dólar — la actualización automática queda siempre activa (2026-12-24)

Pedido del propietario (commit 19f07248 de `task/dolar-siempre-automatico`, sumado a la tanda de planillas con su OK). Se quita
el interruptor «Actualizar el dólar automáticamente»: el ERP consulta siempre la fuente elegida (DolarApi por defecto) con la
frecuencia configurada, y una carga manual vigente sigue teniendo prioridad. La columna `ActualizacionAutomatica` queda como
legado, sin migración. Cambian «Dólar de hoy» («Se actualiza solo, cada …»), «Ajustes» (la regla y la ventana «Cambiar», sin el
interruptor), la tarjeta del dólar del Dashboard (sin «Actualización automática activada/desactivada») y la guía del centro de
ayuda. Consecuencia: la app completa (también los entornos de prueba que la levantan entera) consulta dolarapi.com desde el
primer arranque; las pruebas .NET no, porque el host de pruebas quita el servicio en segundo plano.

**Validación.** Pruebas de dólar, moneda, cotizaciones y ayuda (1520). Previsualización `:5350` en Chromium a 390, 768, 1366 y
1920: «Dólar de hoy», «Ajustes», la ventana «Cambiar» (con un SuperAdmin temporal en la base sintética: entra entera en el
teléfono, Esc la cierra y el foco vuelve al botón; guardar cambia la regla y se volvió al valor anterior), la tarjeta del
Dashboard y la del encabezado. La consulta automática a DolarApi se hizo sola al arrancar. Sin desborde ni errores de consola.

## Listados — el aviso de Calidad de datos es un botón de la barra de acciones (2026-12-24)

Decisión del propietario: de la PR #437 se integra solo el aviso; lo de mostrar u ocultar inactivos ya lo resolvió la #438 con el
filtro «Estado», y la #437 se cierra. En Clientes, Proveedores y el Catálogo, el cartel amarillo sobre el listado pasa a ser el
botón «N por completar» de la barra de acciones (`CalidadDatosAviso`, vista `Default`), que lleva a Calidad de datos de ese
maestro. Cada pantalla le da el aspecto de sus otros botones (`clase`, como `_PlanillasBoton`). El nombre accesible es el texto
visible seguido de «: ver cuáles», y el título explica cuántos registros y qué les falta. Sin `calidaddatos.view` no se dibuja.
El aviso de la edición de un registro (vista `Registro`) no cambia.

**Validación.** Prueba HTTP nueva (los tres listados: enlace en la barra, destino y texto); grupos de Calidad de datos, Clientes,
Proveedores, Catálogo, Planillas e Inventario. Previsualización propia `:5360` con datos sintéticos, Chromium a 390, 768, 1366 y
1920: sin desborde, foco visible, Tab y Enter llegan a Calidad de datos, nombre accesible correcto; con vendedor (sin el permiso)
no aparece. Consola sin errores.

## Cierre integral, ola 1 — clientes, proveedores, usuarios, Mercado Libre, documentos y mora (2026-12-25)

Primera tanda del cierre integral (decisiones en `docs/cierre-final/decisiones-cierre-integral.md`). Reaperturas acotadas; ninguna
cambia el estado de su pantalla.

- **Cliente.** El alta y la edición comparten `TheBury.formularioModal` (`modal-form-base.js`, antes `proveedor-modal-base.js`,
  promovido al sumarse Cliente). `CreateAjax` y `EditAjax` devuelven los errores por campo (la clave vacía es el error general):
  cada uno se marca en su campo y el resumen, con `role="alert"`, recibe el foco. El cierre queda en el encabezado y hay un solo
  «Cancelar» al pie. En la ficha, Documentación ofrece aprobar un pendiente o un rechazado y rechazar un pendiente o un
  verificado (`DocumentoClienteService.PuedeVerificarse` y `PuedeRechazarse`, las mismas reglas que el servicio); sus botones de
  solo ícono se nombran por la acción y el documento, con el ícono oculto al lector, como `_DocumentoFila`.
- **Proveedor.** La ficha muestra órdenes y total solo con `ordenescompra.view`, y cheques vigentes solo con `cheques.view`
  (DEF-008); la grilla ancha toma tantas columnas como tarjetas quedan. Con el drawer abierto, el fondo queda inerte.
- **Seguridad y Usuarios.** «Desbloquear» abre un modal que dice qué bloqueo tiene la cuenta (por intentos fallidos o de un
  administrador, con su vigencia) y pide un motivo obligatorio de hasta 250 caracteres; el desbloqueo queda en la auditoría de
  seguridad con el motivo y el bloqueo levantado (DEF-011).
- **Documentos.** `DocumentoCliente` (listado y detalle) aplica las mismas transiciones que la ficha del cliente. En
  `DocumentosConfig`, la vista previa de una plantilla con una operación real exige el permiso de la pantalla de esa operación y
  queda auditada (SEG-004); sin permiso, la vista previa muestra el motivo en lugar de un error genérico.
- **Venta.** La etiqueta «Venció sin actividad (N días)» sale del evento de auditoría que escribe el vencimiento, no del texto del
  motivo (DEF-007): un motivo escrito a mano con las mismas palabras ya no la muestra. Sin cambio visual.
- **Mercado Libre.** Diagnóstico avanzado tiene un contador por estado de los webhooks (procesados, pendientes o en reintento, con
  error, con reintentos agotados, retenidos por simulación, descartados o informativos; DEF-009), y el valor de cada mosaico se
  alinea abajo para que los títulos de dos renglones no desparejen la fila. La orden y Órdenes dicen el estado del envío en
  castellano, con el código de Mercado Libre entre paréntesis (DEF-010).
- **Mora.** `FichaCliente` pide confirmación al activar un acuerdo y al registrar su pago; el pago aclara que el recargo o
  descuento del medio se suma al cobrar (DEC-001 a DEC-003).
- **Crédito.** Se retira `Credito/Delete` (DEF-006): ninguna pantalla lo enlazaba.

**Validación.** Suite .NET completa, harness e2e-js completo con `verificar-harness`, `css:check` y pruebas focalizadas
posteriores. Clon descartable con datos sintéticos, Chromium a 390, 768, 1366 y 1920 (los modales a 390 y 1366): Ventas (listado
y detalle de una venta vencida), Mercado Libre (panel, orden y órdenes), ficha de Proveedor como administrador y como gerente
(sin cheques), alta de proveedor, desbloqueo con y sin motivo, alta de cliente (validación del paso y error del servidor), edición
desde el listado, aprobar un rechazado y rechazar un verificado en la ficha, y la vista previa de una plantilla con una venta real.
Sin desborde horizontal ni errores de consola. axe-core 4.14.1 con WCAG 2.2 AA (`wcag22aa` se suma a los barridos de
`scripts/qa`): sin violaciones en esas pantallas ni en los modales.

**Documentos por rol y por acceso directo (QA-005, 2026-12-25).** Se probó en un clon de `TheBuryProjectDb` con dos documentos
sintéticos que el vendedor subió desde la interfaz. Por rol se revisaron la pestaña Documentación de la ficha del cliente (a 390 y
1366), las URL directas (listado, vista previa, descarga, alta, `Documento`, plantillas) y los POST de verificar, rechazar y
eliminar enviados con el token y sin pasar por la interfaz:

- **Gerente:** todo, incluidas las plantillas de documentos.
- **Vendedor:** el clon venía de una base anterior a P6 y el rol tenía los cuatro permisos. Con ellos veía Aprobar y Rechazar, y los
  POST se ejecutaban. Se le quitaron desde Seguridad › Permisos de rol: 46 → 42, el mismo conjunto que en una instalación nueva.
  Después, la ficha muestra solo «Ver» y «Subir», y los tres POST terminan en AccessDenied.
- **Cajero:** conserva los permisos heredados de la equivalencia de DEF-01, así que ve y ejecuta las tres acciones.
- **Contador**, sin `clientes.viewdocs`: la pestaña no aparece y todas las URL dan AccessDenied.

Coincide con lo decidido en P6: en una base existente, el sembrador no quita permisos. Si la base de producción no es una instalación
nueva, hay que quitárselos al Vendedor (y al Cajero, si corresponde) desde Seguridad › Permisos de rol.

**No validado en la app.** `Mora/FichaCliente` (el clon no tiene créditos ni acuerdos; las confirmaciones las cubre
`e2e-js/mora-confirmaciones.spec.js`), la vista previa de plantilla sin permiso (la cubre su prueba HTTP) y un lector de pantalla
real. Sigue pendiente la aceptación del propietario.

## Planillas — cambiar costos y precios de productos y los precios de una lista (2026-12-25)

Pantallas nuevas de la tanda T5 (PLA-001 y PLA-002), con las decisiones Q-08, Q-11, Q-12, Q-13, Q-32 y Q-33. Sin componentes compartidos nuevos: usan las tarjetas, la tabla de cambios y el diálogo de confirmación (`data-confirm`) de las planillas existentes.

**Cambiar precios de productos (`Precios`, `LotePrecios/{id}`).**
- Se entra desde Planillas › Productos, con una tarjeta propia. Se baja en Excel o CSV lo que muestra el listado, con el costo con IVA y el precio de venta de hoy; solo se completan «Costo nuevo» y «Precio nuevo».
- La vista previa muestra por producto el antes y el después del precio, el costo y el margen. Las filas con error se listan aparte con su motivo, y entonces no se ofrece aplicar.
- «Aplicar N cambios» pide confirmación (Q-32), aplica todo junto y lo informa. «Deshacer la planilla» también pide confirmación. Aparece solo con «Revertir cambio» de Precios y vuelve el costo y el precio. La planilla deshecha queda como «Deshecha» con su fecha y usuario.
- «Tus planillas anteriores» lista las subidas con su estado.

**Planilla de una lista (`Lista/{id}`, `LoteLista/{id}`).**
- Se entra desde los precios de la lista, con el botón «Planilla de la lista». Se puede traer también los productos sin precio, para agregarlos.
- La vista previa dice cuántos cambian, se agregan y se quitan. Un quitado se muestra con el precio base al que se va a vender.
- «Armar el lote de precios» pide confirmación y crea un lote en Cambios de precios. Ahí se aprueba, se aplica y se revierte con el circuito y los permisos de siempre (Q-12). Un lote que quita productos rechaza una vigencia futura con un mensaje que dice por qué.

**Dolarización activa (D5, Q-33).** Las dos pantallas reemplazan el formulario por un aviso y el enlace «Ir a Precios en dólares». Las entradas siguen visibles para que se entienda por qué no se usan.

**Accesibilidad.** El nombre accesible de «Fijar precio» en los precios de la lista contiene su texto visible (WCAG 2.5.3); el caso venía de antes.

**Validación.**
- Pruebas HTTP, unitarias y de SQL Server de la tanda (permisos, decimales, firma de control, todo o nada, doble aplicación, deshacer con cambios posteriores, lote de lista, D5).
- QA en navegador sobre una copia de la base de laboratorio con admin: el circuito completo de las dos planillas (error, descarte, aplicar, deshacer; armar, aprobar, aplicar con y sin vigencia futura y revertir) y D5.
- Desborde revisado a 390, 768, 1366 y 1920. axe con WCAG 2.2 AA sin violaciones a 390 y 1366. Consola sin errores.

**Observaciones para la aceptación.**
- En la vista del lote de una lista, «Cambio» es el promedio con signo y «Variación promedio» el promedio sin signo: son dos números distintos.
- En «Tus planillas anteriores», una planilla deshecha figura como «Aplicada»; la pantalla de la planilla dice «Deshecha».
- Los mensajes usan «producto(s)», como el resto de `PrecioService`.

**Pendiente.** La aceptación del propietario y la prueba con un lector de pantalla real.

## Planillas — altas por planilla y deshacer (2026-12-25)

Tanda T6 (PLA-003, PLA-004 y PLA-005), con las decisiones Q-14, Q-15, Q-36, Q-38 y Q-39.

**Dar de alta con una planilla (`Index`, `LoteAlta/{id}`).**
- Hay una tarjeta en las Planillas de cada maestro: clientes, proveedores, productos, categorías y marcas. La planilla vacía se baja en Excel o CSV, con instrucciones y listas válidas.
- La vista previa separa «Qué se va a crear» de «No se pueden crear», con el motivo, y permite bajar las filas para corregir.
- «Crear N» pide confirmación, con el foco en «Cancelar». Crea todo junto, con el servicio de cada maestro (`AltaMaestros`, extraído del importador).
- «Descartar la planilla» no crea nada. Con la dolarización activa, los productos no se dan de alta por planilla.

**Deshacer (PLA-004).**
- Las altas se deshacen todo o nada (Q-14): si un registro ya se usó, no se da de baja ninguno y la pantalla lista cuáles lo impiden.
- La alerta de stock agotado que el sistema genera para un producto nuevo no cuenta como uso (Q-39). La QA encontró que, sin esa regla, un producto creado por planilla no se podía deshacer nunca.
- «Cambiar datos» se deshace con el mismo criterio de todo o nada (Q-36). Vuelve a vaciar los campos que estaban vacíos, incluidos un teléfono obligatorio y una subcategoría.

**Compartido.** «Tus planillas anteriores» vuelve a ser el parcial `_PlanillasAnteriores` (REGISTRY), con la columna opcional «Planilla» y el estado «Deshecha». Se retiró `_TusPlanillas`.

**Textos.** Concuerdan en género para categorías y marcas (`CalidadDatosUi.Concordar`). La fila muestra el nombre, sin repetir el código.

**Validación.**
- Pruebas HTTP de Planillas (permisos, todo o nada, no duplica, deshacer con uso y con cambios posteriores, campos vaciados).
- Pruebas SQL Server PLA-C-01..03 en `fin-dev-sqlserver.yml`.
- QA en navegador sobre un clon descartable con admin, con 13 estados: Index de categoría y de cliente; LoteAlta con errores, descartada, en vista previa y creada; el producto creado; el deshacer bloqueado; «Tus planillas anteriores»; los deshechos; y los diálogos.
- Desborde 0 a 390, 768, 1366 y 1920. axe con WCAG 2.2 AA sin violaciones. Consola sin errores y ninguna respuesta 4xx/5xx.
- Revisión propia del diff, sin Codex: H-1, H-2 y M-1 corregidos. M-2 se decidió en Q-38. L-1 y L-2 quedan como riesgos aceptados.

**Pendiente.** La aceptación del propietario y la prueba con un lector de pantalla real. El botón nativo del archivo dice «Choose File» en el Chromium en inglés (es del navegador).

## Planillas — cargar el stock contado (2026-12-26)

La importación de maestros deja el stock en 0, y con 0 el ERP no vende. Esta planilla carga de una vez el stock que se contó, por ejemplo el primer día.

**Pantallas (`Stock`, `LoteStock/{id}`).**
- La entrada es una tarjeta en las Planillas de productos. Solo la ve quien tiene `movimientos.view` y `movimientos.create`, los mismos permisos del ajuste de stock, y el servidor los exige en cada acción.
- La planilla trae los productos activos de lo filtrado, con «Stock actual» de referencia y «Stock contado» para completar. Una celda vacía no cambia nada.
- La vista previa muestra «Qué va a cambiar», con la diferencia de cada producto, y «Con errores», con el motivo. También dice cuántas unidades se suman y cuántas se restan, y avisa de los productos que piden número de serie.
- «Cargar el stock de N productos» pide confirmación. «Descartar la planilla» no carga nada.

**Reglas.**
- El ajuste es absoluto y va por `MovimientoStockService.RegistrarAjusteAsync`. Cada fila tiene un `RequestId` fijo por planilla y producto, así que reaplicar no duplica.
- Se aplica fila por fila, no todo o nada. Un negativo, un decimal, un texto, un número ambiguo («1.500») o un código inexistente es un error de su fila.
- Si el stock cambió después de bajar la planilla, o entre la vista previa y «Cargar», esa fila no se carga y se informa.
- El deshacer es parcial. Es una excepción a PLA-004, escrita en `docs/planillas/README.md`: vuelve el stock solo en los productos sin movimientos posteriores y lista los demás.
- No hay migración: el lote es un `ImportacionLote` de tipo `StockInicial` (7).

**Compartido.** `_PlanillasAnteriores` suma un caso para este tipo (REGISTRY). Los demás tipos no cambian.

**Validación.**
- `PlanillaStockHttpTests`, 5 de 5: carga sin duplicar; errores por fila; conflictos; deshacer parcial; 403 sin uno de los dos permisos, con la tarjeta oculta.
- Las clases de Planillas y de Calidad de datos, 54 de 54.
- QA en navegador sobre una base sintética descartable, a 390 y 1366: vista previa con errores y conflicto, confirmación, aplicada, deshecha en parte y planillas anteriores. Sin desborde ni errores de consola.
- En la base se comprobaron el stock y los movimientos: reaplicar no agregó movimientos, y el deshacer omitió el producto que tuvo un movimiento después.
- Revisión propia del diff, sin Codex.

**No validado en navegador.** La subida de un Excel y el rechazo por permisos (los cubren las pruebas HTTP), y «Descartar». Tampoco 768 ni 1920: las pantallas reusan los parciales y la grilla no cambia.

**Riesgos aceptados.**
- A 390, en la tarjeta de un error, un código muy largo junto a «Cambió después de descargar» queda en una columna angosta. Pasa igual en Precios, y los códigos reales tienen hasta 9 caracteres.
- El cambio entre el control y el guardado lo frena la RowVersion. En SQLite no hay prueba de ese caso.

**Pendiente.** La aceptación del propietario y la prueba con un lector de pantalla real.

## Contratos — edición de plantillas con SuperAdmin en navegador (QA-002, 2026-12-25)

Pantallas de `PlantillaContratoCredito`, revisadas con admin (SuperAdmin) en un clon descartable, sin guardar:
- el listado, «Nueva plantilla» y la edición, con desborde 0 a 390, 768, 1366 y 1920 y axe con WCAG 2.2 AA sin violaciones;
- las pestañas General, Vendedor, Contrato y Pagaré;
- la vista previa con datos de ejemplo y sin ellos (muestra las variables `{{…}}`).

Consola sin errores y ninguna respuesta 4xx/5xx.

**Cobertura sin recorrido.**
- El usuario sin `configuracion.update` lo cubre la prueba HTTP por rol `PlantillaDeContrato_EsEditableExactamenteParaQuienPuedeGuardarla`.
- La vista previa con una operación real queda NO VALIDADA en navegador: el clon no tiene créditos. La cubren las pruebas de `ContratoVentaCreditoService`.

**Estado.** El módulo sigue en REQUIERE AJUSTE por lo pendiente del 2026-12-14.

## Proveedores, Órdenes de compra, Cuentas por pagar y Tesorería — lote L1 de textos y avisos (2026-12-25)

Primer lote (L1) de la propuesta de Proveedores, Compras, Cuentas por pagar y Tesorería, con las decisiones D1-A y D5-A. Solo textos, avisos y diálogos: sin reglas de negocio nuevas, sin migraciones y sin recursos compartidos.

**Órdenes de compra.**
- El aviso de avance y la ayuda del cambio de estado ya no prometen volver atrás ni avisar al proveedor: los estados solo avanzan. Desde el listado, a quien tiene el permiso se le indica que puede cancelar en el detalle.
- Los diálogos de avance, cambio de estado, cancelación y recepción tienen título y botón propios y dicen la consecuencia. Cancelar la orden es rojo («Sí, cancelar la orden»), para no confundirlo con el «Cancelar» del diálogo.
- El éxito nombra el estado para personas («En tránsito») y se va solo. El error queda arriba, como aviso de la página, hasta que se cierra.
- Mayúsculas de oración, «Órdenes de compra» en la ruta de navegación y plurales sin «(s)».
- El nombre accesible de las acciones del listado contiene su texto visible (WCAG 2.5.3): «0 de 7 recibidos» y «Recibir mercadería».

**Proveedores.** Salir del buscador de productos del drawer con Tab o Mayús+Tab cierra la lista; un clic en una opción la sigue eligiendo. Con un error o una advertencia a la vista, los avisos no se borran solos.

**Cuentas por pagar.** «Registrar pago» sin orígenes de fondos activos se bloquea como «Registrar anticipo»: un mensaje y el camino a Tesorería, sin el formulario. El cheque emitido se muestra y se envía solo con el medio Cheque; sin cheques, una línea dice que el número va en Referencia y se suma a la descripción accesible del campo.

**Tesorería.** Eliminar un origen de fondos pide confirmación con el diálogo compartido y su botón rojo.

**Validación.**
- Contratos, pruebas HTTP y harness de navegador con la spec nueva `compras-avisos-error` (con reloj simulado).
- QA en navegador sobre una copia de la base de laboratorio, a 1366 y 390, con desborde revisado también a 768 y 1920: listado y detalle de órdenes (los cuatro diálogos y la recepción), Pagar y Anticipar con y sin orígenes, el bloque del cheque, la baja de un origen y la persistencia del error y la advertencia en el listado de Proveedores.
- axe con WCAG 2.2 AA sin violaciones en las pantallas y los diálogos del lote. Consola sin errores.

**Pendiente.** Los lotes L2–L7 de la propuesta (entre ellos H-04, la etiqueta de los botones de avance), la prueba con un lector de pantalla real y la aceptación del propietario.

## Proveedores, Órdenes de compra, Cuentas por pagar y Tesorería — rediseño legible, lotes L2 a L7 (2026-12-25)

Lotes L2 a L7 de la propuesta de Proveedores, Compras, Cuentas por pagar y Tesorería, con las decisiones D1 a D11 en su opción recomendada (Q-41 de `docs/cierre-final/decisiones-cierre-integral.md`). Todas las pantallas pasan a `erp-legible`. Sin migraciones y sin dependencias nuevas. Ninguna regla de importes, saldos ni stock cambia; D3 y D7 restringen.

**L2, encabezado común del proveedor** (`_ProveedorContexto`): ruta de navegación, una sola acción principal según el permiso («Nueva orden», si no «Registrar pago», si no «Editar proveedor») y el resto en «Más» (`.erp-menu[popover]`). Los botones no se parten a 390.

**L3, Proveedores.**
- Listado con búsqueda en vivo (`_ProveedoresResultados`, `?parcial=true`), filtros rápidos Activos, Inactivos y Todos con su cantidad, «Ordenar», «Ver» y «Más» por fila, de a 25. Los estados vacíos explican el motivo.
- Drawers de alta y edición: cuatro datos de uso diario arriba y tres plegables («Dirección», «Qué le compramos», «Más datos y notas») que dicen cerrados lo que tienen. Un error del servidor abre su plegable.
- Ficha: el dato principal es «Le debés» (o «Saldo a tu favor»), el saldo neto de la cuenta corriente, con `cuentasporpagar.view` (D11). Sin ese permiso, «Total en órdenes». El costo de compra solo sale del servidor con `productos.update` (D7). «Cheques vigentes» aparece solo si hay alguno (D1).

**L4 y L5, Órdenes de compra.**
- Listado: filtros rápidos con conteos (Por enviar, Esperando mercadería, Recibidas, Canceladas), de a 25 (D8) y total sin canceladas sobre todo lo filtrado (D2). Marca y filtro «Entrega vencida».
- Una sola definición de lo que se ofrece por estado y permiso (`OrdenCompraAccionesUi`): la usan la fila, la ficha y `CambiarEstado` desde el listado.
- Alta: nace en Borrador o, con «Ya se la mandé al proveedor», Enviada. El servidor rechaza los demás estados (D3). Desde la ficha del proveedor, el proveedor viene fijo.
- «Eliminar» solo en Borrador, en «Más»; «Cancelar orden», a la vista (D6). Eliminar conserva su página (D4).
- Ficha: modo recepción con «Recibo ahora», «Recibir todo lo que falta» y la barra fija; «Completo» en lo ya recibido. Impresión A4 (F3).

**L6, Cuentas por pagar y Tesorería.**
- «Registrar pago»: qué facturas se pagan (tabla común `_CxpImputacion` con «Pagar el saldo»), cómo se paga y una barra con el total. El monto es la suma de lo imputado y ya no se escribe dos veces. El servidor sigue exigiendo igualdad, saldos y `ClaveIdempotencia`.
- Todos los errores juntos, con un enlace a cada campo, en el servidor y antes de enviar (H-09).
- Nuevo comprobante: el Total es Neto + IVA (D9). El código del origen de fondos sigue obligatorio, mejor explicado (D10).
- Listado con saldo pendiente, filtros rápidos y tarjetas en el teléfono. Cuenta corriente con «Comprobantes con saldo» primero. Antigüedad y Tesorería se aplican con «Ver», no al elegir (WCAG 3.2.2).

**L7, ayuda.** Módulo «Proveedores y compras» del centro de ayuda con tres guías (`cargar-un-proveedor`, `orden-de-compra`, `recibir-mercaderia`) y el «¿Cómo funciona?» propio de Proveedores y de Órdenes de compra (`_AyudaProveedores`, `_AyudaOrdenCompra`). Cuentas por pagar y Tesorería conservan el suyo. Los comentarios de esas ayudas ya no citan una prueba que no existe (H-29).

**Compartido.**
- `TheBury.confirmAction` acepta `cancelLabel` (`data-confirm-cancel-label`): al cancelar una orden, el diálogo dice «No, volver» al lado de «Sí, cancelar la orden».
- En `erp-legible.css`, la etiqueta de una tarjeta se parte aunque su celda sea un importe.
- `tailwind.css`, regenerado sin 49 utilidades que dejaron de usarse.

**Validación.**
- Cada lote, en su base copiada de la de aceptación: QA en Chromium a 390, 768, 1366 y 1920, axe WCAG 2.2 AA a 390 y 1366 sin violaciones, y flujos reales: alta y edición, recepción parcial y total con el stock comprobado en la base, doble clic sin doble ingreso, pago a una y a varias facturas, roles restringidos.
- e2e `cuentas-por-pagar-flujo` a 1366 y 390.
- Integrado: 781 pruebas .NET focalizadas (709 superadas, 71 omitidas de SQL Server, la única falla corregida) y 85 del harness. QA de lo que cambió al integrar (encabezado, ayuda, «No, volver», tarjetas de Antigüedad) sin desborde ni errores de consola. Capturas en `D:\git\QA-AUDITORIA\cierre-integral-20261225\t9-*`.

**No validado en el navegador.**
- La vista de error de carga de Proveedores: la cubre su prueba HTTP.
- Las anulaciones de Cuentas por pagar: las ejecuta el e2e sobre sus propios datos.
- Un lector de pantalla real.

**Pendiente.**
- La aceptación del propietario.
- Un filtro «Por pagar» que junte pendientes y parciales: el servicio no lo tiene.
- `.erp-datos { margin: 0 }` le gana al margen después del título de sección. Corregirlo cambia el espaciado de pantallas ya aceptadas, así que queda para una pasada visual propia.

## Cuentas por pagar — filtro «Por pagar» (2026-12-26)

Rama `task/produccion`. Resuelve el pendiente de T9 «un filtro "Por pagar" que junte pendientes y parciales».

**Cambio.**
- `FiltroComprobantesProveedor.SoloPorPagar`: facturas y notas de débito sin pagar o con pago parcial, vencidas o no. Deja afuera las pagadas, las anuladas y las notas de crédito, igual que el saldo del resumen.
- `Index_tw`: «Por pagar» es el segundo filtro rápido, entre «Todos» y «Sin pagar». Se conserva al buscar, figura en los filtros aplicados y elegir otro filtro rápido lo quita. Los demás filtros no cambian.
- Sin componentes nuevos: usa `erp-filtros-rapidos` de `erp-listado.css`.

**Validación.**
- `CuentaPorPagarServiceTests`: 61 superadas, con la nueva `Listado_PorPagar_JuntaSinPagarYParciales_SinPagadasNiNotasDeCredito`.
- Navegador, en una instancia temporal de la rama (puerto 5401, base sintética con una factura sin pagar, una parcial, una pagada y una nota de crédito):
  - «Por pagar» muestra 2 comprobantes, la sin pagar y la parcial, con saldo de $ 263.000,00;
  - buscar «102» con el filtro puesto deja 1 comprobante y el filtro sigue marcado;
  - pasar a «Sin pagar» quita «Por pagar».
- 1366: los seis filtros entran en una fila. 390: pasan a tres renglones sin desborde horizontal.

**No validado.** Un lector de pantalla real.

**Pendiente.** La aceptación del propietario, junto con la de T9.

## Planillas — un solo botón «Subir planilla» que crea o cambia (2026-12-26)

Rama `task/planilla-unica`, sin fusionar. Decisión Q-43 de `docs/cierre-final/decisiones-cierre-integral.md`, aprobada por el propietario el 2026-12-26. En las Planillas de cada maestro, una sola tarjeta «Subir planilla» reemplaza las dos de antes, «Cambiar datos con una planilla» y «Dar de alta con una planilla». La misma planilla crea lo que no existe y cambia lo que ya existe.

**Pantallas (`Index`, `LotePlanilla`).**
- `Index`: la tarjeta (`section aria-labelledby="planillas-subir"`, `data-planilla-subir`) usa `_PlanillaPasos` con Id `planilla`. Ofrece «Bajar lo filtrado en Excel» (primaria) y «Bajar la planilla vacía en Excel» (secundaria; primaria si no hay nada filtrado), las columnas obligatorias al crear y el campo del archivo con «Subir planilla».
- Con la dolarización activa no ofrece la vacía ni las obligatorias, y muestra `MensajeAltaProductosDolarizada`. Si el usuario puede cambiar, sigue ofreciendo lo filtrado.
- Categorías y marcas: su listado no filtra (`PlanillasUi.ListadoFiltra`), así que la tarjeta dice «Hay N categorías» y «Bajar todas en Excel» (`TraeTodos`) en lugar de «Lo filtrado trae N» y «Bajar lo filtrado en Excel». La descarga trae todas las que no están dadas de baja; antes respondía con un error 500 (2026-12-27).
- Sin archivo, el error «Elegí el archivo de la planilla.» aparece junto al campo (`planilla-archivo.js`), con `aria-invalid` y el foco en el campo. Sin JavaScript, lo pinta el servidor en el mismo lugar.
- `LotePlanilla` (`#planillas-lote-planilla`):
  - un resumen de cuántos se crean, cuántos cambian, cuántos quedan sin cambios, cuántos tienen errores y cuántos tienen un aviso;
  - primero «Con errores», con «Bajar las filas con error»;
  - después «Qué se va a crear» y «Qué va a cambiar» (`_PlanillaFilas`);
  - «Aplicar la planilla», con confirmación y los conteos; «Descartar la planilla»; y después de aplicar, «Deshacer la planilla» (`_DeshacerPlanilla`).
- Se retiraron de `Index` los ids `planilla-datos-*`, `planilla-alta-*` y `data-planilla-alta`: no los usaba ningún JavaScript ni e2e. El POST `SubirAlta` se quitó. `DescargarAlta` lleva a la vacía nueva.

**Reglas.**
- Cada fila se identifica por su Id firmado; si no, por su clave real (código; tipo y número de documento; CUIT real); y si no, crea. El CUIT provisional nunca es clave.
- Al crear se aceptan los provisionales: un CUIT, un domicilio o una condición frente al IVA vacíos se completan con el provisional y avisan. Al cambiar, un provisional sobre un dato real es un error.
- «Estado» (Activo o Inactivo). Las columnas «solo al crear» avisan y no cambian lo que ya existe: los precios siguen por la planilla de precios.
- Todo o nada al aplicar y al deshacer. Permisos por fila. La planilla de antes se rechaza («Es la planilla de antes: bajá la nueva desde esta pantalla.»).
- Detalle en `docs/planillas/README.md` y `procedimientos.md`. Sin migración: el lote es un `ImportacionLote` de tipo `Planilla` (8).
- El permiso `importar` de los maestros se muestra como «Planillas: subir planillas (crear o cambiar datos)», con la misma clave. El seeder actualiza el nombre en las bases existentes al arrancar.

**Compartido (REGISTRY).**
- `_PlanillaPasos` suma `DescargaVacia`, `CreaYCambia`, `ObligatoriasAlCrear` y `ErrorArchivo`. Precios, Stock, Lista y Calidad › Corregir también muestran ahora el error del archivo junto al campo (sus controllers no cambiaron).
- `planilla-archivo.js` (nuevo, opcional por vista).
- `_PlanillasAnteriores` suma el caso `Planilla` («Subir planilla»).
- `planillas.css` suma `data-col="clave"`: la columna CUIT de «Qué se va a crear» no se parte a 1366, y en el teléfono va arriba a la derecha del nombre.

**Validación.**
- `PlanillasHttpTests` (las tres partes): 38 de 38.
- Las clases de Planillas, Calidad de datos, acciones mutantes e importador: 401 correctas, 0 con error y 6 omitidas (las 5 de SQL Server, por su gate, y la medición).
- Harness `e2e-js` entero: 572 superadas. `tailwind.css` sin cambios.
- Medición en SQLite con 3.334 clientes: la vista previa de la carga inicial tardó 25,2 s y aplicarla, 15,1 s.
- QA en navegador sobre una base sintética descartable, a 1366 y 390, con 0 errores de consola. Se vieron:
  - la tarjeta;
  - el error sin archivo y el foco con el teclado;
  - la vista previa mezclada con un error y la lista para aplicar, con su confirmación;
  - aplicada, deshecha y el deshacer con bloqueos;
  - descartada (solo a 390);
  - «Tus planillas anteriores»;
  - un usuario sin permiso de subir;
  - Precios como otro consumidor de `_PlanillaPasos` (solo a 1366).

**No validado en navegador.**
- La confirmación de deshacer a 390: es el mismo diálogo compartido que el de aplicar.
- Los otros cuatro maestros: las vistas son las mismas y los cubren las pruebas HTTP.
- La tarjeta con la dolarización activa: la cubre una prueba HTTP.
- Las pantallas de las planillas de antes, `LoteAlta` y `Lote`, que no cambiaron.
- Stock, Lista y Calidad › Corregir a otros anchos.
- En el Chromium sin interfaz, el botón del archivo dice «Choose File». En un Chrome en castellano sale en castellano.

**Riesgos.**
- Una vista previa de miles de filas que tarde más de 60 s se corta detrás de Caddy (`write_idle`). En SQLite tardó 25 s; falta medir en SQL Server.
- Lo cargado por planilla no convive con una importación posterior en la misma base: hay que elegir un solo camino. Está en `docs/importacion-maestros/README.md`.

**Pendiente.**
- La aceptación del propietario.
- La QA de lo NO VALIDADO.
- La medición en SQL Server.
- La prueba con un lector de pantalla real.
- La decisión sobre los clientes sin documento.

## Planillas — «Importar / Exportar» desde el listado (2026-12-27)

Rama `task/planillas-menu`. El propietario pidió quitar las páginas «Planillas de …», que le resultaban feas y poco amigables, y resolver todo desde el listado: un desplegable con importar y exportar, y un «?» con la explicación. Eligió las cuatro opciones recomendadas:
- un desplegable «Importar / Exportar ▾» con un «?» al lado;
- Exportar baja lo filtrado en la planilla que se vuelve a subir, y quien no puede importar baja la lista para consultar;
- la vista previa sigue siendo una página y vuelve al listado;
- en Productos, precios y stock contado pasan a ser ventanas.

**Pantallas.**
- Clientes, Proveedores y el Catálogo (Productos, Categorías y Marcas): donde estaba el botón «Planillas» va el ViewComponent `PlanillasMenu`, que reemplaza a `_PlanillasBoton`. Tiene tres partes:
  - el menú (`.erp-menu[popover]`) con «Exportar a Excel», «Exportar en CSV», «Importar planilla…» y, en Productos, «Importar precios…» e «Importar stock contado…»;
  - el «?», con lo que el usuario puede hacer: exportar, las columnas que cambian y las obligatorias al crear, precios y stock;
  - las ventanas para importar, con los tres pasos en modo compacto, «Tus últimas planillas» en un `<details>` y «Subir y revisar» en el pie.
- Un error al subir (sin archivo o planilla rechazada) vuelve al listado con esa ventana abierta y el mensaje junto al campo, con `aria-invalid`, `aria-describedby` y el foco en el campo. Un error al bajar vuelve al listado con su filtro y el aviso de error.
- Se retiraron las vistas `Planillas/Index`, `Precios` y `Stock`. Sus direcciones redirigen al listado con el filtro; Precios y Stock conservan su permiso y abren su ventana, así los enlaces guardados siguen andando.
- Vistas previas (`Lote`, `LotePlanilla`, `LoteAlta`, `LotePrecios`, `LoteStock`):
  - «Volver a Clientes | Proveedores | Productos | Categorías | Marcas» lleva al listado;
  - el título pasa a «Importar {plural}», «Importar precios» o «Importar stock contado»;
  - Descartar vuelve al listado.
- Los textos que nombraban la pantalla vieja (mensajes de rechazo, hoja «Instrucciones», auditoría de precios y diccionario de columnas) dicen el camino nuevo, por ejemplo «Clientes › Importar / Exportar › Importar planilla».

**Compartido (REGISTRY).**
- `PlanillasMenu` (nuevo, canónico) y `planillas-menu.js`. Este script pone al día todos los enlaces con `data-planillas-filtro` cuando el listado filtra sin recargar, y reemplaza las copias de `inventario-productos.js` y `proveedor-index.js`.
- `_PlanillaPasos` suma `AyudaId` y `FiltroDeLaDescarga`, y `_PlanillasAnteriores` suma `Id` y `EnVentana`. `_PlanillasBoton` se retiró.
- `planillas.css` suma:
  - `planillas-acciones`;
  - `planillas-ventana`;
  - `planillas-ayuda`;
  - `planillas-ultimas`.
- En el teléfono:
  - `proveedor-module.css`: el par ocupa el renglón;
  - `cliente-module.css`: el par crece como los demás botones;
  - `inventario-pantallas.css`: el par va en su propio renglón y `grid-auto-flow: dense` sube el botón siguiente.
- La ayuda «?» enfoca su título al abrir (`tabindex="-1" autofocus`, como Cotización y Devolución). Con el foco en «Entendido», en el pie fijo, el navegador bajaba hasta el final.

**Validación.**
- Pruebas por clase, todas correctas:
  - Planillas, stock, vista previa, diccionario y Calidad › Corrección: 84;
  - `Unit`, `Architecture` y los contratos de autorización, CSP y landmarks: 4.415.
- Harness `e2e-js` entero, con el control del registro: 575. Se sumó `planillas-menu.spec.js`, con 3 pruebas.
- `css:build` y `css:check`: correctos.
- QA en navegador sobre una previsualización temporal con base sintética, con 0 errores de consola y sin desborde:
  - a 1366 y 390: los cinco listados con el menú, el «?» y cada ventana (importar, precios y stock), y el error sin archivo que vuelve a abrir la ventana;
  - a 768 y 1920: la barra con el menú abierto;
  - el recorrido completo en Clientes: exportar lo filtrado en CSV, cambiar un teléfono, importar, vista previa, aplicar, deshacer, «Volver a Clientes» y «Tus últimas planillas»;
  - el filtro sin recargar en Productos: Exportar y Precios toman la búsqueda;
  - el teclado: Enter abre, Tab entra en las opciones y Escape cierra y devuelve el foco;
  - los roles: el gerente exporta la lista de consulta (`Bajar`) y en Productos ve también el stock; el vendedor y el cajero no ven el menú;
  - la ventana de precios con la dolarización activa, a 1366 y 390.

**No validado en navegador.**
- El rechazo de una planilla de otro maestro o de la de antes: lo cubren las pruebas HTTP, con el mismo camino que el error sin archivo.
- Descartar desde la vista previa (el redireccionamiento lo cubre una prueba HTTP).
- Un usuario que solo puede crear (sin exportar): lo cubren las pruebas HTTP.
- En el Chromium sin interfaz, el botón del archivo dice «Choose File»; en un Chrome en castellano sale en castellano.

**Observación (componente compartido, sin cambio).** `.erp-menu` se ubica en el evento `toggle`, que llega justo después de abrir. Una captura tomada en el mismo instante lo muestra arriba a la izquierda; a los pocos milisegundos ya está junto al botón. Es así en todos los menús del ERP.

**Pendiente.** La aceptación del propietario y la prueba con un lector de pantalla real.

## Cliente / Index — marcar varios clientes y actuar sobre los marcados (2026-12-27)

Rama `task/clientes-marcados`. El propietario pidió poder marcar varios clientes para darlos de baja o exportar solo esos, y ver u ocultar los inactivos. El filtro «Estado» (Activos, Inactivos, Todos; por defecto Activos) ya existía desde el 2026-12-24 y no cambió. Eligió:
- las acciones: dar de baja, desactivar, reactivar y «las típicas»;
- que la marca se conserve al cambiar de página o de búsqueda.

Quedaron fuera a propósito las acciones de crédito (límite, nivel, consulta al BCRA): son decisiones financieras o consultas externas, una por cliente.

**Pantalla.**
- Una columna de casillas en la tabla, con «Marcar o desmarcar los clientes de esta página» en el encabezado (queda a medias si solo algunos están marcados). En el teléfono, «Marcar los N de esta página» arriba de las tarjetas y una casilla a la izquierda del nombre en cada tarjeta.
- Solo se ven si el usuario puede hacer al menos una acción: exportar (`PlanillasUi.PuedeModificar` o la lista de consulta), editar o dar de baja.
- La marca vive en `sessionStorage`: se conserva al cambiar de página, de búsqueda o de filtro y se borra al cerrar la pestaña. Por cliente guarda si estaba activo, para ofrecer solo la acción que cambia algo.
- Con algo marcado aparece una barra fija al pie: «N clientes marcados (M fuera de esta página)» y las acciones:
  - «Exportar a Excel» y «Exportar en CSV»: la misma planilla que «Importar / Exportar › Exportar» (o la lista de consulta), con los marcados, activos o no, sin el filtro de la pantalla. Conserva la marca;
  - «Desactivar» (solo si hay activos marcados) y «Reactivar» (solo si hay inactivos marcados), con `clientes.edit`, como «Cliente activo» del formulario de edición;
  - «Quitar marcas»;
  - «Dar de baja», en rojo y separada, con la regla del botón de siempre (`clientes.delete` y Administrador o SuperAdmin) y la de H-24 cliente por cliente: los que tienen créditos vigentes o cuotas pendientes no se dan de baja y el aviso dice cuáles y por qué.
- Cada acción que cambia datos confirma con la cantidad (`data-confirm`) y vuelve a la misma página del listado con el resultado: cuántos cambiaron y cuántos ya estaban así o los dieron de baja mientras tanto. Después se borra la marca.
- Hasta 500 por acción (`IdsMarcados.MaximoAccion`). Con más, el servidor no cambia nada y pide repetirlo por partes; la página conserva la marca para quitar las que sobran. Exportar admite hasta 5.000, como la planilla.
- El aviso de la página usa el ícono `warning`; antes era `group`, propio del aviso de cliente duplicado.

**Servidor.**
- `ClienteController.CambiarActividadMarcados` y `EliminarMarcados`, y `PlanillasController.ExportarMarcados` (solo Clientes), por POST con antifalsificación. Los ids llegan en un solo campo, que lee `Helpers/IdsMarcados`.
- `IClienteService.CambiarActividadAsync` cambia solo a los que cambian (no dados de baja). `ListadosPlanillaService.ListadoClientesAsync(ids)` arma la lista de consulta de los marcados.
- Auditoría: `clientes`/`desactivar`, `reactivar` y `delete`, y la exportación como las demás.
- Revisión antes de fusionar: si guardar una baja fallaba, el cambio quedaba pendiente en el contexto de la solicitud y lo habría guardado la auditoría, fuera de la transacción y de sus locks. `ClienteService.DeleteAsync` ahora lo descarta antes de relanzar el error (prueba nueva en `ClienteServiceTests`).

**Compartido (REGISTRY).**
- `Helpers/IdsMarcados` (nuevo, canónico): la lista de marcados en un solo campo.
- La barra y la marca (`cliente-index.js` `initMarcados`, `.cliente-marca*` y `.cliente-marcados*` de `cliente-module.css`) quedan `local`.
- Lecciones de la QA, anotadas en su fila:
  - la barra fija compensa el `padding-bottom` de 6rem del `<main>`, como `.cierre-acciones` de Caja;
  - por encima de 1400 px deja lugar al botón flotante de incidencias;
  - los `.sr-only` de las tarjetas necesitan un antecesor posicionado: sin él, en el teléfono, alargaban el documento entero.

**Validación.**
- Pruebas nuevas en `ClientesMarcadosHttpTests` (13): desactivar y reactivar, listas no válidas, repetidos, más de 500, la baja con rechazados, los permisos de cada acción (incluido `clientes.delete` sin el rol), qué ofrece el listado según el rol y la exportación de activos e inactivos. Más la prueba de la baja que no se pudo guardar.
- Clases relacionadas, todas correctas: `ClienteServiceTests`, `PlanillasHttpTests`, `AutorizacionMatrizPorRolHttpTests` y los contratos de landmarks, accesibilidad y Cliente.
- QA en navegador sobre una previsualización temporal con un clon de la base de pruebas, sin errores de consola:
  - a 1366: marcar, la casilla de la página a medias, la marca entre páginas, Desactivar, Reactivar desde «Inactivos», Dar de baja con rechazados, Exportar en CSV (solo los marcados, con la marca conservada), las confirmaciones con la cantidad y más de 500;
  - a 390: la casilla junto al nombre, «Marcar los N de esta página» y la barra compacta («Excel» y «CSV» a la vista; el lector de pantalla oye «Exportar a Excel»);
  - a 768 y 1920: la barra (a 1920, en un renglón y sin quedar debajo del botón flotante);
  - a 1024 y 1280: la tabla con la columna nueva (a 1024 ya se desplazaba antes, con su aviso);
  - «Quitar marcas»: anuncia «No hay clientes marcados» y deja el foco en la casilla de la página.

**No validado en navegador.**
- Exportar a Excel (el CSV sí; el Excel lo cubre la prueba HTTP).
- La exportación como lista de consulta (sin permiso de importar) y la barra de un usuario que solo exporta: las cubren las pruebas HTTP.
- La baja que se detiene por un error de la base.

**Pendiente.** La aceptación del propietario y la prueba con un lector de pantalla real.

## Localidades oficiales — buscador, provincia como lista y corrección (2026-12-28)

Rama `task/localidades-oficiales` (Q-44). El propietario pidió que la localidad se busque mientras se escribe, que provincias y localidades salgan de una fuente oficial guardada en la base, que al elegir una localidad se complete la provincia, que pase lo mismo en las demás pantallas con localidad y que se corrijan los clientes ya cargados. Eligió las opciones recomendadas: todas las pantallas, sugerir y dejar escribir, provincias también de la API y corregir lo ya cargado.

**Pantallas.**
- Cliente (alta, edición y los dos drawers), «Completar datos del cliente» (el `<dialog>` de Nueva venta y del crédito), envío de «Completar venta», envío del cotizador (Nueva venta y Cotización) y ciudad del proveedor (alta y edición): la localidad sugiere la lista oficial desde dos letras, con el partido y la provincia de cada una. Al elegir, escribe el nombre oficial y completa la provincia. Se puede dejar escrita otra. «Completar datos del cliente» no tiene provincia y busca en todo el país.
- La provincia pasa a ser una lista con los 24 nombres oficiales en cliente, proveedor, venta y cotizador; en venta y cotizador antes era texto. Un valor guardado que no está en la lista se conserva como opción.
- Calidad de datos › Clientes: una franja con el estado de la lista («Lista oficial de localidades: N, al día el …» o «todavía no se descargó», con el último error), «Corregir localidades con la lista oficial» y «Actualizar la lista».
- Corrección automática (cambio del propietario del 2026-12-28): la tarea de fondo aplica sola cada hora los mismos cambios seguros, firmados por «Sistema», y la franja dice «Última corrección automática: N clientes, el …». Así la importación inicial en el servidor definitivo queda bien aunque se haga después de bajar la lista.
- La vista previa de la corrección con el botón usa `Correccion/{id}`: arriba, «Qué se corrige» (está escrito → queda, con la cantidad de clientes) y «Quedan N clientes para revisar a mano», con los motivos; abajo, la tabla de siempre, sin «Fila N». Descartar vuelve a Calidad de datos.

**Compartido (REGISTRY).**
- `localidad-buscador.js` (nuevo, global desde `_Layout`), `input[data-localidad]` y `.erp-sugerencias` en `shared-components.css`: combobox con la lista en la capa superior (`popover="manual"`), dentro del `<dialog>` o del drawer del campo, así no lo recortan tarjetas, paneles con `transform` ni el fondo inerte de un diálogo.
- `TheBury.asegurarOpcion` en `shared-ui.js` y el parcial `_ProvinciaOpciones`.
- La regla `lugar` de `input-rules.js` admite `( ) , °`, como los nombres oficiales.
- `PlanillaFilasVista.Automatica`.

**Validación.**
- Pruebas por clase, todas correctas: catálogo, cliente de Georef, servicio de descarga, atributos, evaluador de calidad, HTTP de localidades, Calidad › Corrección, Planillas y los contratos de venta, cotizador, proveedor y cliente.
- Harness `e2e-js` entero, con el control del registro. Se sumó `localidad-buscador.spec.js`, con 12 pruebas: dos letras, flechas y Enter sin enviar, clic, Escape dentro de un `<dialog>`, respuesta vieja, nombres como texto, sin campos nuevos en el formulario, hacia arriba cerca del borde, sin coincidencias, sin la lista descargada, la regla `lugar` y `asegurarOpcion`.
- `css:build` y `css:check`: correctos.
- QA en navegador sobre una previsualización temporal con base sintética y la lista real descargada de Georef, con 0 errores de consola y sin desborde:
  - a 1366 y 390: Calidad de datos con y sin la lista, la vista previa de la corrección, aplicar y su resultado;
  - a 1366: `Cliente/Edit` guardando una localidad oficial con paréntesis y su provincia, el drawer de edición de Cliente (la lista por encima de la tarjeta y Escape no cierra el drawer), el envío de «Completar venta» (Enter elige sin avanzar el paso), el envío del cotizador (precarga del cliente), alta y edición de proveedor (una provincia fuera de la lista se conserva y el resumen «Dirección» se actualiza);
  - a 390: alta de Cliente (Enter elige sin avanzar el asistente, filtro por provincia, sin coincidencias, Tab), el cotizador con la barra fija (la lista se abre hacia arriba) y «Completar datos del cliente» dentro del `<dialog>`;
  - «Actualizar la lista» con la descarga real.
- La corrección sobre los datos reales se midió en solo lectura, con agregados de localidad y provincia y el mismo `Identificar`, sin copiar la base ni capturas.

**Correcciones de la QA.**
- «Para revisar a mano» no contaba al cliente que solo recibe el nombre oficial de su provincia con una localidad que no coincide.
- «Qué se corrige» en teléfono dejaba un número suelto: pasó a «está escrito → queda» en una celda y «N clientes» arriba.
- La lista medía lo que el campo: en el envío del cotizador partía los nombres largos en tres renglones. Ahora mide al menos 288 px.
- Descartar la corrección llevaba a «Corregir clientes con una planilla».

**No validado en navegador.**
- Descartar con el arreglo: el navegador mostró el defecto (volvía a la planilla) y la vuelta a Calidad de datos la cubre una prueba HTTP.
- Los roles sin permiso para corregir o actualizar: lo cubren las pruebas HTTP.

**Pendiente.** La aceptación del propietario, la prueba con un lector de pantalla real y, con su autorización expresa, migrar la base real y aplicar la corrección.

## Inventario / Rediseño UX/UI integral (2026-12-28)

Reevaluación integral con METODOLOGIA.MD, pedida por el propietario. El plan se aprobó el 2026-12-27, con las decisiones A-1 a A-8 aceptadas como se recomendaron. Rama `task/ux-catalogo`. Los documentos del módulo (descubrimiento, diagnóstico, plan, cobertura y validación) están en `docs/ux-ui/modulos/catalogo/`.

**Qué cambió.**
- **Escala:** la del ERP (`--erp-fs-*`, controles de 40 y 44 px) en todo el módulo, en lugar del vocabulario `inv-*` de 12 a 14 px.
- **Pestañas:** cinco, con una sola definición (`NavegacionModulos.BarraDe`, `_ModuloTabsNav`, `InventarioPestanasViewComponent`): Productos, Alertas, Movimientos, Categorías y marcas, y Listas de precios. Las dos últimas tienen vistas (`_ModuloSubTabsNav`): «Categorías · Marcas» y «Listas · Cambios por lotes». `/AlertaStock` y `/MovimientoStock` usan el mismo marco.
- **Productos:**
  - filtros como en Ventas: «Más filtros (n)» y filtros rápidos con su cantidad, con «Agotados», que también exporta;
  - «Aumentar precios», «Importar / Exportar» y el aviso de Calidad de datos escritos en chico, y «Columnas» en el encabezado de las acciones;
  - fila con «Editar» y «Más ▾», cada ítem según su permiso;
  - columnas de selección, producto y acciones fijas.
- **Producto:**
  - panel «Producto» en modo Ver, con cada sección según su permiso;
  - formulario único de Nuevo y Editar, con lo esencial arriba y los obligatorios marcados;
  - la comisión es un campo de Editar.
- **Stock:** «Ajustar stock» como acción directa desde la fila, el panel, la alerta, la ficha y el Kardex, con «¿Qué pasó?» en palabras y «Queda en N». Desde Movimientos, el producto se busca.
- **Precios:** «Aumentar precios» (antes «Ajustar precio base») en dos pasos. Parte de lo elegido o lo filtrado, manda la cantidad esperada y ofrece Deshacer.
- **Alertas:** «Críticas» es un filtro, con una sola definición, y las acciones van en la fila. La página de Productos críticos redirige.
- **Avisos:** los de error y advertencia quedan hasta cerrarlos, en todo el ERP (`shared-ui.js`).
- **Vuelta a la lista:** conserva el filtro desde los detalles, y también desde Calidad de datos y Precios en dólares, solo hacia una dirección de Inventario.
- **Se retiraron:**
  - las solapas del formulario;
  - los diálogos «Movimientos y costos» y de comisión;
  - el formulario en línea de la ficha;
  - la vista de Productos críticos.

**Pedido del propietario sobre la previsualización.** Categorías y Marcas separadas en dos vistas: juntas obligaban a desplazarse. Las acciones secundarias de Productos van en chico, y «Columnas» en la tabla.

**Validación.**
- Por bloque: pruebas focalizadas, el harness `e2e-js` y axe sin violaciones.
- QA a 390, 768, 1366 y 1920, y con zoom de 150 y 200 %.
- Roles Administrador, Gerente, Vendedor y Repositor; Cajero y Contador no tienen permisos de Inventario.
- Modo dólar, conflicto de edición, ajuste rechazado por el servidor y producto con número de serie.

El detalle está en `docs/ux-ui/modulos/catalogo/validacion.md`.

**Pendiente.**
- La aceptación del propietario, el CI y un lector de pantalla real.
- Con zoom de 200 %, la primera fila de la lista queda debajo del borde.
- Las pestañas usan 14 px, como el componente compartido.
- `GetProductosCriticosAsync` quedó sin uso, para la purga.

## Teléfonos del cliente — código de área separado (2026-12-28)

Rama `task/telefonos-area` (Q-45). El propietario pidió separar el código de área en los dos teléfonos del cliente, validar el formato solo en el navegador, mostrar el `000` como pendiente sin frenar la operación, cargar la corrección con la planilla de siempre y que Calidad de datos marque cada teléfono por separado. Celda vacía: no cambia nada; `CLI-TEL-FALTANTE` se mantiene.

**Pantallas.**
- Cliente (alta y edición en página y los dos drawers): «Teléfono» y «Teléfono alternativo» son un grupo [Código de área][Teléfono], con el área angosta y monoespaciada, una ayuda corta debajo y el aviso «Código de área pendiente de corregir» cuando el área es `000`.
  - Al tipear o pegar se quitan los espacios y los guiones. Las letras no se borran: las marca el mensaje.
  - Solo se valida lo que el usuario cambió. Un valor histórico sin tocar no frena el guardado.
- «Completar datos del cliente» (Nueva venta y crédito): el área al lado del teléfono, con la misma validación antes de enviar.
- Listado (fila y tarjeta), legajo y Dar de baja: «área número». Con `000`, la insignia «Área pendiente»; en el listado va en su propia línea.
- Calidad de datos: reglas por teléfono (tabla en `docs/importacion-maestros/calidad-datos.md`). La lista, la lista descargada y el aviso del cliente dicen «En el teléfono principal» o «En el teléfono alternativo».
- Planillas: columnas «Código de área» y «Código de área alternativo». La vista previa dice en cuál de los dos teléfonos se resuelve algo.

**Compartido (REGISTRY).**
- Reglas `codigo-area` y `telefono-cliente` de `input-rules.js`.
- `telefono-cliente.js` (`TheBury.telefonoCliente`), local compartido, incluido por vista.

**Validación.**
- Pruebas por clase, todas correctas, entre ellas: planilla única de teléfonos, columnas, altas, corrección, evaluador de calidad, revalidación, servicio y validación HTTP del cliente, «Completar datos», Calidad › Corrección y los atributos argentinos.
- Harness `e2e-js` entero, con el control del registro. Se sumó `telefono-cliente.spec.js`, con 7 pruebas.
- `css:check` correcto. La migración no deja cambios pendientes del modelo.
- QA en navegador sobre una previsualización temporal con base sintética, con navegador propio, a 390 y 1366, con 0 errores de consola y sin desborde:
  - listado, en fila y en tarjeta;
  - legajo con área real, y con el formato de antes y las dos insignias;
  - `Edit`: el aviso del `000` aparece y se va, el área queda angosta y en la misma línea que el número, y el aviso del cliente nombra los dos teléfonos;
  - `Edit` con un dato histórico sin tocar (`02226-15551234` a 1366 y `000 405678` a 390): se guarda, vuelve al legajo y el teléfono queda igual;
  - `Create`: «555-123» queda «555123», con los errores de área y de largo;
  - drawer «Nuevo cliente»: pegar «15 5551-2345» queda «1555512345», con el resumen «0221 1555512345»;
  - drawer de edición con `000`;
  - Dar de baja;
  - «Completar datos del cliente»: precarga el `000`, muestra el aviso y da el error al guardar sin cerrarse;
  - Calidad de datos filtrada por la regla del `000`;
  - vista previa de la planilla: el área nueva, el `000` sobre un área real rechazado y el número sin separadores.
- Prueba con los datos reales en una copia descartable de la base, fuera del repositorio y solo con conteos:
  - la migración no cambió datos;
  - la planilla del formato anterior se acepta;
  - el archivo completo cambia solo las cuatro columnas de teléfono;
  - volver a subirlo no cambia nada;
  - deshacer restaura todo.

**Correcciones de la QA.**
- La insignia «Área pendiente» al lado del número lo cortaba en la columna Contacto a 1366 («000 4…»). Ahora va en su propia línea, en la fila y en la tarjeta.
- Con la misma regla en los dos teléfonos:
  - la lista de Calidad mostraba dos renglones iguales;
  - la vista previa decía «Lo pendiente sigue igual» al corregir uno solo.

  Ahora dicen en cuál de los dos teléfonos está, y la vista previa compara regla y campo.

- El primer intento de guardar `Edit` con el dato histórico lo rechazó el servidor por el CUIL del cliente sintético, con un dígito verificador inválido en el sembrado y ajeno a este cambio. Con un CUIL válido se guardó. Además, una prueba HTTP cubre que el servidor guarde tal cual `000 405678` y `02226-15551234`.

**No validado en navegador.** Nada de lo pedido.

**Pendiente.** La aceptación del propietario y la prueba con un lector de pantalla real. Con su autorización expresa: migrar la base real, «Revisar todo» e importar la planilla corregida.

## Inventario / Productos — el primer producto se ve con zoom de 200 % (2026-12-28)

Acotada sobre el rediseño del mismo día (#462), que había dejado pendiente el zoom de 200 %: en 1366×768 con ese zoom, la primera fila de la lista quedaba debajo del borde. Rama `task/ux-catalogo-zoom`.

**Qué cambió** (`inventario-pantallas.css`).
- **Con poco alto** (`max-height: 560px`: zoom de 150-200 % o un teléfono acostado):
  - menos relleno arriba de la página, en las pestañas, en la barra de búsqueda, en los filtros rápidos y en la barra de orden de las tarjetas, en todas las pantallas de Inventario que usan esas piezas;
  - el conteo «1–N de M productos» queda solo para el lector de pantalla, porque el filtro rápido elegido ya dice cuántos hay y el paginador, la página.
- **En tarjetas angostas:** los botones de orden entran en un renglón desde unos 380 px; si no entran, bajan como antes.

**Resultado.**
- Con zoom de 200 % sobre 1366 se ven el nombre y el código del primer producto, y su precio queda a un desplazamiento corto. Sobre 1920 se ve la fila entera.
- A 1366 al 100 %, la primera fila sigue en el mismo lugar.

**Validación.** axe, consola, red y desborde en las pantallas de Inventario con zoom de 150 y 200 %, a 390 y a 1366. También las E2E de diseño y de alta de producto, y las specs `e2e-js` que cargan este CSS.

**Pendiente.**
- La aceptación del propietario.
- Para subir también el precio habría que mover de barra «Aumentar precios» e «Importar / Exportar», que el propietario pidió en chico junto a la búsqueda, o achicar la barra superior de todo el ERP.

## Inventario — aceptado por el propietario (2026-12-28)

El propietario aceptó Inventario el 2026-12-28, después de ver el rediseño integral (#462) y el ajuste del zoom de 200 % (#464) en la instancia de pruebas. La pantalla pasa a cerrada: no se rediseña de nuevo salvo regresión demostrada o pedido suyo.

**Queda abierto:**
- la prueba con un lector de pantalla real;
- a 1366 con zoom de 200 %, el precio de la primera fila queda apenas debajo del borde (ver la sección del zoom);
- los estados sin validar de `docs/ux-ui/modulos/catalogo/validacion.md`.

Listas de precio tiene su propia fila y su aceptación sigue pendiente.

## Ayuda / Inventario — cinco guías y recorrido (2026-12-28)

Después de que el propietario aceptó Inventario, se escribieron sus guías del centro de ayuda, como pide la regla de escribirlas recién con el rediseño aceptado. Rama `task/ayuda-inventario`.

**Qué se agregó.**
- **Cinco guías** en `Views/Ayuda/Guias/Inventario/`, registradas en `CatalogoAyuda` con el módulo «Inventario»:
  - «Buscar y consultar un producto», con `productos.view`;
  - «Cargar o modificar un producto», con `productos.create` o `productos.update`;
  - «Ajustar el stock y ver los movimientos», con `movimientos.view` o `movimientos.create`;
  - «Alertas de stock», con `stock.viewalerts`;
  - «Aumentar precios», con `precios.simulate`.
- **«¿Cómo funciona?»** en todas las pestañas de `/Catalogo` (`Catalogo/_AyudaInventario`): pestañas Buscar · Cargar · Stock · Alertas · Precios, solo las que el usuario puede ver. El Vendedor ve solo «Buscar», sin pestañas. `/AlertaStock` y `/MovimientoStock` muestran sus guías en el panel general.
- **«Recorrido por Inventario»**: una presentación y 10 pasos sobre anclas `id` o `data-ayuda-ancla` (`inventario-buscar`, `inventario-rapidos`, `inventario-tabla` e `inventario-alertas`). En cada pestaña se saltan los pasos que no se ven: en Productos quedan 8 globos y en Movimientos, Alertas y Categorías y marcas, 4.
- **Buscador:** sinónimos «artículo» → producto y «existencias» → stock.

**Lo que se corrigió al revisarlo en la previsualización.**
- El paso «Buscar» caía en el buscador de Alertas, que usa el mismo `id="filterForm"`: pasó a un ancla propia.
- Los párrafos seguidos quedaban pegados, porque `erp-ayuda.css` no les da margen. Pasaron a listas o tarjetas, sin tocar el CSS compartido.
- A 390 px no entraban las cinco pestañas: «Cargar un producto» y «Aumentar precios» pasaron a «Cargar» y «Precios».
- «Al final de cada fila» pasó a «cada producto», porque en el teléfono la lista son tarjetas.
- El consejo sobre las tildes se comprobó en la base: «electrico» no encuentra «Eléctrico», ni al revés. Ahora dice que se escriba la palabra como está cargada.

**Validación.**
- `AyudaCatalogoTests`, `AyudaModulosEjemplosTests`, `NavegacionModulosTests` y `CatalogoTabsHttpSmokeTests`: 86 de 86.
- Harness `ayuda-buscador-recorrido` y `encabezado-titulo-ayuda`: 11 de 11.
- Diálogo a 390, 768, 1366 y 1920: axe sin violaciones en las cinco pestañas, sin desborde, flechas entre pestañas y Escape que devuelve el foco a «¿Cómo funciona?».
- Las cinco páginas `/Ayuda/Guia/…` a 390 y 1366: axe sin violaciones y sin desborde.
- El recorrido con teclado en las cuatro pestañas y a 390, y el diálogo con el Vendedor.
- Los textos se contrastaron con la previsualización: el ajuste «Conté el stock» con su «Queda en 0» y su confirmación, la alerta que genera, «Generar alertas ahora» y los enlaces del panel «Producto».

**Pendiente.**
- La aceptación del propietario.
- La prueba con un lector de pantalla real.
- Las guías no tienen capturas.
- En todo el centro de ayuda, el texto de las guías mide 14 px y los párrafos van sin separación. Si se cambia, es en `erp-ayuda.css` y en otra tanda.

## Global / _Layout — versión del ERP al pie del menú lateral (2026-12-28)

Pedido del propietario: «empezar a versionar y poner el número de versión y que se vea». Eligió el formato automático y solo el pie
del menú lateral; descartó un número a mano y mostrarla en el ingreso o en la Ayuda.

**Qué se ve.** «Versión 2026.12.28 · 297632f9»: la fecha del commit compilado (hora de Argentina) y sus primeros 8 caracteres, los
mismos que muestra `scripts/install/actualizar.sh`. Va al pie de `#sidebar`, debajo del menú y arriba del botón para plegarlo, en
13 px y `text-slate-400` (9,97:1 sobre el fondo del menú). Con el menú plegado no se ve, como las etiquetas, y no deja el renglón
vacío (`layout.css`). En el teléfono queda al pie del menú abierto.

**De dónde sale.** `Helpers/VersionErp.cs` lee el commit y su fecha que graba la compilación (target `VersionErp` de
`TheBuryProyect.csproj`): de `version-erp.txt` cuando lo completa `git archive` (`export-subst`, el camino de `actualizar.sh`) o el
Dockerfile (`ERP_VERSION`, que pasa `install.sh`), y si no, del repositorio. Sin ninguno de los dos dice «Versión sin identificar»
(por ejemplo, la imagen que arma el CI).

**Validación.** Previsualización temporal con base sintética, a 390 y 1366, con el menú abierto, plegado y vuelto a abrir: sin
desborde, sin errores de consola y la versión dentro de la pantalla. `VersionErpTests` y `LayoutUiContractTests`, 75 de 75. El target
se probó en Windows (clon) y en Linux con el SDK 10 (clon, `git archive` y sin datos).

**Pendiente.** La aceptación del propietario y un lector de pantalla real. La pantalla de ingreso sigue diciendo «Sistema v1.0»,
un texto fijo que no es la versión: queda fuera de este pedido.

## Inventario / Productos — el ancho de Producto se puede elegir (2026-12-28)

Acotada sobre la pantalla aceptada el mismo día, por pedido del propietario con una captura a unos 2000 px: «no puedo ajustar el tamaño de las columnas y no puedo acercar Stock a Producto». Producto ocupaba todo el espacio libre, no tenía borde para arrastrar ni lugar en el panel, y las demás columnas solo se podían ensanchar. Rama `task/columnas-producto`.

**Qué cambió.**
- **Producto tiene ancho elegible:** con el borde de su encabezado (mouse o lápiz) o con «Achicar» y «Agrandar» en «Columnas», donde va primera y no se mueve ni se oculta. Se angosta hasta 15rem. El doble clic en el borde y «Restablecer» la devuelven a ocupar el resto. Se guarda con las demás columnas.
- **Con un ancho elegido**, Stock y los importes quedan pegados al nombre y el espacio que sobra queda antes de «Editar» y «Más», que siguen contra el borde derecho, sin la línea de separación de las acciones fijas. Sin ancho elegido, la tabla queda como estaba.
- **Componente compartido** (`erp-tabla-columnas`): la columna principal es opcional (`PanelColumnas.Principal`). Ninguna otra pantalla la usa todavía.
- **Defecto previo corregido:** Producto estaba fija a 3.25rem del borde y la selección mide 2.75rem: se corría 8 px sobre la columna siguiente. Ahora las dos usan 2.75rem.

**Validación.** Previsualización temporal de la rama, a 2000, 1366 y 390 px, con el mouse y con el teclado. Las pruebas del componente (`e2e-js/erp-tabla-columnas.spec.js`, con una prueba nueva) y `CatalogoColumnasHttpTests`.

**OK del propietario** sobre la previsualización temporal de la rama (2026-12-28).

**Pendiente.**
- Un ancho elegido en una pantalla grande se conserva en una más chica del mismo navegador: si no entra, la tabla se desplaza de costado, como con las demás columnas.
- El lector de pantalla real, como en el resto de Inventario.

## Identity / Login — el pie ya no dice «Sistema v1.0» (2026-12-28)

Decisión del propietario sobre la recomendación: sacarlo. «Sistema v1.0» era un texto fijo, no la versión. Tampoco se pone la real:
la pantalla de ingreso (y la de Términos, que usa el mismo pie) la ve cualquiera que llegue a la dirección sin usuario, y con el
repositorio público el commit diría exactamente qué código corre. La versión se ve después de entrar, al pie del menú lateral
(`## Global / _Layout — versión del ERP al pie del menú lateral (2026-12-28)`).

El pie queda con «Acceso restringido» y el «©». Salen `.id-dot` (`standalone-tokens.css`) y las utilidades `w-1` y `h-1`, que no
usaba nada más.

**Validación.** Previsualización temporal con base sintética, ingreso y Términos a 390 y 1366: sin desborde, sin errores de consola y
sin la palabra versión en la página. Harness `e2e-js` completo (incluye `identity-ui.spec.js`), 595 de 595; `css:check`.

**Pendiente.** El resto de la fila sigue igual (REQUIERE AJUSTE del 2026-12-14).

## Clientes — rediseño integral, tandas 0 y 1: textos, enlaces y confirmaciones (2026-12-28)

Primeras dos tandas del rediseño del menú Clientes (cuatro pestañas) con METODOLOGIA.MD, en modo reevaluación integral. El propietario aprobó el plan y las decisiones A-1 a A-12 el 2026-12-28. Diagnóstico, cobertura y plan en `docs/ux-ui/modulos/clientes/`. Estas tandas no rediseñan pantallas: corrigen lo que se lee y lo que lleva a otro lado. La escala del ERP y los rediseños son las tandas 2 a 6.

**Qué cambió.**
- **Nombre del cliente:** Créditos y Documentación mostraban solo el nombre de pila (AutoMapper completaba `ClienteNombre` con `Cliente.Nombre`). Ahora es «Apellido, Nombre» (`ClienteFormatting.NombreParaMostrar`).
- **Nombres en palabras:** estados del crédito (`CreditoEstadoUi`: «Falta configurar», «Pagado»), estados y formato de los documentos («Imagen JPG»), prioridad de las alertas y nivel de riesgo del drawer de edición. Sin jerga de desarrollo («persistido», «servidor», «Identificadores», «(automática)», «override»), con tildes, singular y plural reales y sin mayúsculas de título; títulos alineados con las pestañas.
- **Enlaces que faltaban:** el número del crédito lleva al detalle desde la cartera y desde la ficha de mora; las alertas llevan a la ficha del cliente y a su cobranza; la ficha ofrece «Ver cobranza» junto a la mora; «Ver documento» lleva al detalle; el adelanto ofrece «Volver al crédito»; `#referencias-card` abre la solapa Datos. Cada enlace sale con el permiso que pide su destino.
- **Confirmaciones** con la acción en el título, la consecuencia en el texto y el verbo en el botón: desactivar, reactivar y dar de baja clientes marcados, verificar y eliminar documentos, revisar las cuotas vencidas ahora y marcar una promesa incumplida.
- **Menú «Más» de la fila de clientes:** pasa del `<details>` propio al `.erp-menu[popover]` (se abría hacia arriba, quedaba tapado y perdía el foco).
- **Avisos que se perdían:** la ficha y la cartera muestran también los de advertencia e información.
- **Accesibilidad:** el chip de días de atraso de «En mora» llega a 7:1; los campos marcan el foco con contorno en colores forzados.
- **Aviso de mora de la venta:** lleva a la ficha del cliente (la ficha de mora le respondía «Acceso denegado» al Vendedor).
- **Texto de las alertas nuevas:** importe con separador de miles y el documento una sola vez. Las alertas ya creadas conservan el texto con que se guardaron.

**Validación.** Previsualización temporal de la rama con base descartable, a 1366 y 390 px: cada pantalla cambiada de las cuatro pestañas, los menús y las confirmaciones abiertos, el menú «Más» con teclado (abre, recorre, cierra con Escape y devuelve el foco), un cobro y un adelanto en la base descartable, y los enlaces con y sin permiso. Sin desborde horizontal ni errores de consola; axe sin violaciones en las pantallas medidas. Pruebas focalizadas de las cuatro pestañas y harness `e2e-js` completo.

**Revisión.** Codex (revisión nativa, esfuerzo alto): sin hallazgos. Revisión independiente con METODOLOGIA.MD §31: dos hallazgos medios y siete bajos, sin pérdida de funciones, cambios de reglas ni permisos mal puestos. Corregidos: specs de humo con los títulos nuevos, dos textos equivocados (el teléfono del alta, las referencias), un solo nombre por concepto, plurales del garante, tamaño de «Ver cobranza» y las dos acciones de la promesa. Diferidos: el nombre del riesgo en el drawer, que retira A-5 en la tanda 3, y los textos del modo dólar, cubiertos por pruebas y sin validar a la vista.

**OK del propietario** sobre la previsualización temporal de la rama (2026-12-28). Aceptó que cuatro superficies queden cubiertas solo por pruebas: los avisos de advertencia e información de la ficha, los textos del modo dólar y los textos de dos errores que no se pueden provocar (bandeja de mora y pago múltiple).

**Corrección del CI.** La tanda había quitado «(automática)» de la fecha comercial en Pagar cuota, Adelantar y el contexto en dólares; vuelve, porque le dice al usuario que la fecha la pone el sistema, y es lo que comprueba el contrato PUN-ML9-D.

**Pendiente.**
- El encabezado de Pagar cuota y Adelantar muestra el cliente como «Nombre Apellido» (ya era así antes de estas tandas): va con los textos de la tanda 5.
- El aviso de advertencia de la ficha no tiene hoy un recorrido que lo produzca (el drawer recarga la pantalla de origen): queda cubierto por la prueba de contrato, sin captura.
- Lo que el plan asigna a las tandas 2 a 6 (escala del ERP, encabezados, densidad de listados, diálogos canónicos, cobro, Documentación).

## Clientes — barra de pestañas, mismo ancho en las cuatro pestañas y botones (2026-12-29)

Observación del propietario sobre la instancia de prueba: Calidad de datos de clientes «se ve raro», la barra de pestañas de Clientes también, y pidió revisar la lógica y la consistencia visual de todos los botones. Causas y cambios:

- **Barra de pestañas (componente compartido).** A 390 px se veían dos de las cuatro pestañas y la tercera cortada; entre 480 y 600 px, Documentación quedaba afuera. Ahora, si no entran en un renglón, siguen en el de abajo y, con 40rem o menos, van de a dos, con ícono y nombre a la izquierda. La regla que ya tenía Configuración pasa a `modulo-tabs.css` y se retira de `configuracion-general.css`. A esos anchos cambia también la barra de Ventas, Proveedores y Configuración; las pestañas de Inventario, en su propia tarjeta, siguen desplazándose.
- **La barra se corría 10 px.** El lugar de la barra de desplazamiento se reservaba solo en las pantallas con `.erp-legible`: al pasar a una pantalla corta sin esa clase (Documentación), la barra y el contenido se corrían. Ahora se reserva en `#main-content` para todas (`layout.css`).
- **Ancho distinto en cada pestaña.** Bajo una barra a todo el ancho, Créditos quedaba centrada en 1120 px y Documentación en 1480 px, mientras Clientes y Mora ocupan todo el ancho. Las cuatro usan ahora el mismo (`.shell.credito-index`, como `.shell.cliente-index`); `erp-page-shell-xl`, que quedó sin uso, se retira. El detalle del crédito y los cobros conservan su tope.
- **Encabezado del listado de clientes.** Las acciones iban arriba del título «Listado de clientes». Ahora va primero el título con la cantidad y después las acciones, del tamaño de los botones de los demás listados (antes 36 px y 13 px). Una regla de `cliente-module.css` le sacaba el borde a todo botón de la pantalla: «Importar / Exportar», «?», «Límites por puntaje» y los de la barra de marcados se veían sin contorno al lado de «41 por completar». Los `btn-erp-*` lo conservan; los botones propios del módulo, en los paneles, no cambian.
- **Calidad de datos.** «Descargar la lista» y «Corregir con una planilla» compartían renglón con las pestañas de maestros y, a 1366, mandaban dos de ellas a un segundo renglón. Van en «Importar / Exportar», como en los otros listados (con permiso para una sola, el botón directo); la primera fila sube de y≈628 a y≈583. En teléfono los botones van a todo el ancho.
- **Papel de los botones.** Documentación tenía dos acciones principales a la vista («Buscar» y «Subir documento»): Buscar pasa a secundario, como en Ventas, Proveedores y Calidad de datos, y también el «Subir documento» del estado vacío. En Créditos, «Ver cuotas en mora» usaba el rojo de lo destructivo para cambiar de pestaña: pasa a neutro.

**Validación.** Previsualización temporal con base descartable (copia de la base de pruebas, con 30 clientes ficticios con datos incompletos a propósito), a 390, 768, 1366 y 1920 px. Se revisaron las cuatro pestañas, las cuatro vistas de Cobranza y mora, Calidad de datos y las barras de Ventas, Proveedores, Configuración y Reportes. En todas: ninguna pestaña afuera de la barra ni cortada, sin desborde de página, y la barra y el contenido con la misma posición y el mismo ancho en las pestañas de un módulo. axe sin infracciones a 390 y 1366 y la consola sin errores. Lógica de los botones en once pantallas del módulo y en Calidad de datos: los 83 enlaces distintos responden 200, y los 61 botones que abren un menú, una ventana o un panel lo abren. `e2e-js` completo (598), 355 pruebas focalizadas, `css:check` y compilación.

**Lo que no cambió (va en las tandas 2 a 6).** Las fichas y los formularios (detalle del cliente, alta y edición, detalle del crédito, cobro, ficha de mora) siguen con los botones propios del módulo (`btn btn-*`, con otro alto y otra letra que `btn-erp-*`), y Créditos y Mora con letra de 14 px. El plan aprobado los pasa a `btn-erp-*` y a la escala del ERP pantalla por pantalla (P-11). Calidad de datos sigue dentro de Configuración: llegando desde Clientes, no ofrece volver.

**Pendiente.** OK del propietario sobre la previsualización.

## Clientes y Calidad de datos — listados armados como Inventario (2026-12-29)

Observaciones del propietario sobre la instancia de prueba, con la tanda anterior instalada: de Calidad de datos, «esa parte es un asco, inventario quedó mucho mejor»; del listado de clientes, «se ve feo, no seas conservador». Sobre las capturas de la primera vuelta pidió además llevar las herramientas y el aviso «por completar» a la columna que sigue a «Crédito disponible», pasar Activos / Inactivos / Todos a los filtros («roban espacio») y «hacer algo» con «Nuevo cliente». Aprobó el listado («joya») y Calidad de datos («continua») sobre la previsualización. Corresponde a S-07 del plan de Clientes, con A-5 (sin «Riesgo» en el listado) y A-6 («Límites por puntaje» en «Más»); B-14 («Con cuotas vencidas») sigue sin decidir y no se hizo.

**Listado de clientes (`Cliente/Index`).**

- **Una tarjeta.** Las pestañas del módulo van dentro de la tarjeta del listado (`SinBarraModulo` + `_ModuloTabsNav`, como Inventario). `.modulo-cabeza`, en `modulo-tabs.css`, es el contenedor para una pantalla que dibuja la barra en su tarjeta.
- **Renglón de búsqueda.** Búsqueda con la lupa adentro, que filtra mientras se escribe (`erp-listado.js`: pide `?parcial=true` y reemplaza `_ClientesResultados`). Al lado van «Más filtros» y «Nuevo cliente», que sale del renglón de las pestañas, donde competía con la pestaña activa. En el teléfono, «Nuevo cliente» va arriba y a lo ancho, y la búsqueda comparte renglón con «Filtros».
- **Más filtros.** Tres campos: «Mostrar» (Activos, Inactivos, Activos e inactivos, cada uno con su cantidad, que `cliente-index.js` pone al día al buscar), el tipo de documento y cuántos por página. Si se elige un estado que no es el normal, aparece junto al conteo con su «×».
- **Herramientas en el encabezado de la última columna.** Arriba de Ver / Editar / Más van el aviso «N por completar», «Importar / Exportar» con su «?» y «⋯», que tiene «Límites por puntaje». Son dos renglones compactos, y uno a 1600 px o más. En el teléfono forman una franja sobre las tarjetas. Cuando no hay resultados, quedan sobre el aviso. La búsqueda las vuelve a dibujar y sus scripts escuchan en el documento, así que siguen andando.
- **Filas de dos renglones.** El nombre más grande, con el documento debajo; el teléfono, con «Área pendiente» y el email; el crédito disponible con su aptitud; y Ver / Editar / Más. Toda la fila abre la ficha. Sale la columna «Riesgo» (A-5) y solo se marca «Inactivo». En la tableta el teléfono pasa debajo del nombre; en el teléfono cada cliente es una tarjeta (`data-erp-cards`) y se retiraron las tarjetas duplicadas.
- **Resultado.** A 1366 entran 5 clientes, contra 3 y medio antes, y la primera fila sube a 372 px; a 1920 entran 9. Retiradas del listado viejo: unas 45 clases de `cliente-module.css`.

**Calidad de datos (`CalidadDatos/Index`).**

- **Ancho completo.** Es la única sección de Configuración sin el tope de 76rem.
- **Sin título visible.** La pestaña activa ya dice dónde se está. `CfgTituloOculto`, nuevo en `_EncabezadoConfiguracion`, deja el `h1` solo para el lector de pantalla.
- **Búsqueda con lupa, sin «Buscar».** Filtra mientras se escribe.
- **«Qué revisar».** El maestro (Clientes, Productos, Proveedores, Categorías, Marcas, cada uno con su cantidad) pasa de botones a «Más filtros». El conteo dice cuál se ve. `CalidadDatosService` ya descarta un «qué falta» de otro maestro.
- **Herramientas en el encabezado de la última columna, como en Clientes.**
  - «Importar / Exportar»: Descargar la lista y Corregir con una planilla. Envían el formulario de búsqueda a su acción (`formaction`), así que llevan lo filtrado.
  - «⋯»: Revisar todos, que antes estaba en el encabezado (`_RevisarTodo` es ahora un ítem de menú), y, en Clientes, Localidades. Localidades trae el estado de la lista oficial, que antes ocupaba un renglón sobre la tabla, y sus dos acciones, con las mismas confirmaciones.
- **«Completar», a la derecha, debajo de las herramientas.** En la tableta, la importancia va encima de cada problema y la columna larga baja a 16rem.
- **Resultado.** La primera fila sube de 545 a 414 px a 1366 (3 filas en lugar de 2) y de 1004 a 564 px en el teléfono.

**Componente compartido.** `erp-listado.css` suma lo que usan las dos pantallas:

- la búsqueda con lupa: `__campo`;
- el texto corto en el teléfono: `__texto-largo` y `__texto-corto`;
- las herramientas en el encabezado de la última columna: `__th-herramientas`, `__herramientas`, `__herramientas-vacio` y `__mas`;
- los botones de cada fila alineados debajo de las herramientas.

Registrado en el catálogo.

**Validación.** Previsualización temporal con base descartable, a 390, 768, 1024, 1366 y 1920 px, con la barra lateral abierta y plegada. Sin desborde horizontal ni errores de consola. axe sin infracciones a 390 y 1366 en las dos pantallas.

- **Clientes: 42 controles en el navegador.**
  - Búsqueda sin recargar, con el foco, la dirección y el chip para quitarla; vacío.
  - Mostrar activos, inactivos y los dos, con cantidades que siguen a la búsqueda.
  - Orden A–Z y Z–A; «Más filtros» con por página y páginas.
  - Ver, Editar, Más y toda la fila; Nuevo cliente; Límites por puntaje.
  - Importar / Exportar, el «?» y el aviso. Después de buscar, «Exportar a Excel» lleva la búsqueda y «Límites» sigue abriendo.
  - Marcar: la marca sigue después de buscar y las acciones vuelven a la lista buscada.
- **Calidad de datos: 25 controles en el navegador.**
  - Los dos menús; buscar sin recargar. Después de buscar, «Descargar la lista» lleva la búsqueda y «⋯» sigue abriendo.
  - «Revisar todos los clientes» se ejecutó en la base descartable: no cambió datos.
  - «Corregir localidades» y «Actualizar la lista oficial» piden confirmación (canceladas).
  - Cambiar a Productos descarta el «qué falta» de clientes; lo ya resuelto; «Completar».
- **Pruebas focalizadas: 215 correctas.** Las de estado de los listados, Calidad de datos, Localidades, Configuración, Planillas, marcados y accesibilidad estructural. Una de Localidades detectó que la nota «la lista oficial todavía no se descargó» desaparecía para quien no puede actualizarla; se corrigió.

**Pendiente.** Un lector de pantalla real. Del plan de Clientes: el filtro «Documentación pendiente» (necesita una consulta nueva), columnas configurables y B-14.

## Ayuda / Manual para imprimir, «Primeros pasos», letra de 16 px y capturas (2026-12-29)

Pedido del propietario: elegir el formato más completo y moderno para la guía de usuario. Se decidió mantener la guía dentro del ERP, escrita una sola vez (parciales de `Views/Ayuda/Guias/`), y sumar lo que le faltaba. Rama `task/ayuda-formato`.

**Qué se sumó.**

- **Manual para imprimir (`/Ayuda/Manual`).** Portada con la versión del ERP, la fecha y la cantidad de guías; índice con enlaces; todas las guías que el usuario puede ver, agrupadas por módulo. Admite `?modulo=` y el filtro «Para quién» (`?rol=`). El botón usa el `data-action="print"` existente. Enlaces desde el centro de ayuda y el panel general.
- **«Imprimir esta guía»** en cada guía.
- **Impresión.** El bloque `@media print` de `ayuda-centro.css` imprime en A4, negro sobre blanco, sin menú, encabezado, migas ni botones. Cada módulo empieza en hoja nueva. No se cortan capturas, avisos, filas de tarjetas, tablas, pasos ni el título de una guía con su resumen. Los simuladores no salen en papel: los reemplaza una línea `.lp-solo-papel`.
- **«Primeros pasos».** Módulo general `inicio` («Para empezar») y guía sin permisos: la ve cualquier usuario con sesión y nadie sin sesión.
- **Letra de lectura de 16 px** en guías, diálogos «¿Cómo funciona?» y recorridos. Notas y tablas con un piso de 13 px. Los párrafos seguidos llevan separación.
- **Capturas** en Proveedores, Órdenes de compra y las guías de Inventario Productos, Alertas y Movimientos. El sembrador `AyudaCapturasE2ESeeder` suma proveedores, órdenes, productos, alertas y movimientos de ejemplo, con fechas fijas. Las 14 capturas se regeneraron juntas. El bloque de capturas pasó al parcial `Ayuda/_Capturas`, que usan la guía y el manual.

**Defectos corregidos en el camino.**

- **El `caption.sr-only` de las tablas de las guías desplazaba la raíz del documento.** No tenía un ancestro posicionado. En las guías sobraban de 32 a 1102 px, y en el manual el enlace del índice dejaba el encabezado en −64 px. `.lp-contenido` pasa a `position: relative`. Ahora no hay desborde de la raíz, y el destino del índice queda a 80 px del borde, a 1366 y a 390.
- **«Mostrar» bajaba de línea en el filtro del manual.** El `min-width` en porcentaje no cuenta en el ancho del formulario, así que el campo pasa a un ancho de 16rem. A 640 px o menos, todo el filtro ocupa el ancho.

**Validación.** Instancia temporal con base descartable.

- **Pantallas:**
  - `/Ayuda` y `/Ayuda/Manual` a 390, 768, 1366 y 1920;
  - una guía con captura y «Primeros pasos» a 390 y 1366;
  - el manual con `?modulo=` y `?rol=Vendedor` a 390 y 1366. El vendedor ve Primeros pasos, Ventas, Las tres monedas y Buscar un producto.
- **Diálogos «¿Cómo funciona?»:** los diez (Venta, Moneda, Proveedores, Órdenes de compra, Inventario, Cuentas por pagar, Tesorería, Valoración de stock, Listas de precio y el panel general), a 390 y 1366. Ninguno desborda.
- **Recorrido de Inventario** con el texto en 16 px, dentro de la pantalla.
- **Impresión:** PDF del manual completo, de 24 hojas, y de una guía suelta, con Playwright.
- Sin errores de consola ni bloqueos de la CSP.
- **Pruebas:** `AyudaCatalogoTests`, `AyudaModulosEjemplosTests` y `AyudaManualHttpTests` (nueva). Cubren el vendedor sin las guías del dólar, el manual que no cae en la ruta de módulo y la guía general con y sin sesión. También el filtro de contratos y arquitectura, y el harness `e2e-js` completo (598).

**Capturas, nota.** Entre corridas, Productos a 1366 y Órdenes de compra a 390 alternan entre dos versiones. Difieren en 16 y 31 píxeles del borde redondeado de una tarjeta, y el contenido es idéntico. Las demás salen iguales.

**Observado, fuera de alcance.**

- A 390, el título del encabezado de `_Layout` se parte dentro de la palabra («Primero s pasos», «Inventar io»).
- A 1366, la tabla de Alertas recorta el botón «Más».

**Pendiente.** La aceptación del propietario y un lector de pantalla real.

## Global / _Layout — se retira el selector «Ver en ARS / USD» (2026-12-29)

Pedido del propietario: preguntó qué cambiaba el selector y, al saber que no habilitaba ni bloqueaba ninguna operación (los dólares
dependen de `ventas.pactardolares`, `caja.dolares` y la cotización vigente), eligió sacarlo entero.

**Qué cambia.** El encabezado y el menú de usuario ya no muestran «Ver en ARS | USD» ni «Ver importes en». Los importes se ven en pesos.
En Inventario, cada equivalente en US$ va siempre después de su par en pesos, en la tabla, en la tarjeta y en el panel «Columnas»
(un orden guardado con el dólar antes se muestra con los pesos primero). La venta nueva y el cotizador arrancan en «Pesos»; con el
permiso, «Dólares» se elige a mano como antes. Siguen igual el dólar oficial del encabezado, las columnas en US$ y los equivalentes.
Se retiran `MonedaVisualizacionController`, el ViewComponent, `moneda-visualizacion.js` y `.css`; la tabla `PreferenciasMonedaUsuario`
queda sin uso, sin migración. La guía «Primeros pasos» (#474) ya no explica el selector.

**Validación.** Previsualización temporal de la rama con base sintética: encabezado a 1600, 1366 y 390 con el menú de usuario abierto,
sin hueco donde estaba el selector; Inventario a 1366 y 390 con «Precio vigente» antes que «Equivalente US$»; venta nueva y cotizador
a 1366 y 390 con «Pesos» marcado (con SuperAdmin; «Dólares» deshabilitado por el criterio fiscal pendiente). Sin desborde, sin errores
de consola y sin pedidos fallidos. Pruebas focalizadas, 372 correctas; harness `e2e-js` entero, 598 correctas.

**Pendiente.** Los atributos `data-moneda-fija` y `data-moneda-cotizacion` de las vistas ya no tienen efecto; se pueden purgar aparte.

## Ayuda / Usuarios y permisos — piloto del manual: guías, «Mostrame cómo hacerlo» y recorridos de tarea (2026-12-29)

Requerimiento del propietario «Manual de usuario y ayuda interactiva», etapa 2: piloto en Administración de usuarios. Propuesta en `docs/ui/ayuda/manual-usuario/propuesta.md`. Rama `task/manual-usuario`.

**Qué se sumó.**

- **Módulo «Usuarios y permisos»** en su propio archivo de catálogo (`Helpers/Ayuda/Modulos/AyudaSeguridad.cs`), con doce guías: crear, editar, bloquear o desbloquear, resetear la contraseña, confirmar el email, dar de baja o reactivar y cambiar varios usuarios a la vez; crear, editar o duplicar un rol, sus permisos, copiar o comparar, activar, desactivar o eliminar, y la auditoría.
- **Lista «¿Qué querés hacer?».** Un diálogo con más de cuatro guías muestra una lista de tareas agrupada en lugar de pestañas. Cada tarea abre su artículo, con «Todas las tareas» para volver.
- **«Mostrame cómo hacerlo».** Recorridos de tarea que acompañan al usuario mientras él toca y escribe en la pantalla real: crear un usuario, editarlo (sigue en su página de edición), bloquearlo, resetear la contraseña, crear un rol y elegir sus permisos (sigue en la pestaña Permisos de Rol). Terminan antes de guardar: guarda el usuario.
- **Motor** (`erp-recorrido.js`): pasos para mirar, tocar o completar; pasos opcionales; pasos en otra página o en una pestaña con dirección propia. Mientras corre, ningún formulario se envía; Esc cierra el recorrido sin cerrar la ventana ni borrar lo escrito, también con el cursor en un campo. Los pasos de fila señalan la primera fila visible. Si falta un elemento obligatorio, el recorrido termina con un aviso.
- **Capturas** de las pestañas Usuarios y Roles, con el último acceso tapado.
- **`AyudaRotulosTests`:** cada nombre citado entre «» en una guía o en un recorrido de tarea tiene que existir en las pantallas, y un paso «tocá» nunca cae en un botón que envía.
- **Correcciones en guías existentes:** el botón «Completar después» del cotizador, «Facturar ahora» y «Confirmar, cobrar y facturar» en Confirmar y cobrar, y «Editar» o «Ver» según el permiso en el recorrido de Inventario.

**Defectos corregidos en la QA.** En los pasos «tocá», «Siguiente» aparecía apagado y se veía igual que uno activo: ahora no se muestra. Esc no cerraba el recorrido con el cursor en el primer campo de una ventana. El escudo de la fila de un rol se nombraba «Permisos»: en la computadora es «Configurar permisos» y en el celular, «Permisos». En la revisión antes del push: un paso guardado de una tarea que llegaba a una pantalla sin ese recorrido abría solo el recorrido de esa pantalla; ahora no abre ninguno.

**Validación.** Instancia temporal con base sintética descartable.

- **Diálogo y artículos:** a 390, 768, 1366 y 1920, contra la pantalla.
- **Los seis recorridos:** de punta a punta a 1366, y el de bloqueo también a 390. Comprobados el paso a la página de edición, el paso a la pestaña de permisos y el arranque desde esa pestaña, Esc dentro de las ventanas, el clic fuera del globo y Enter en un campo. No se guardó nada.
- **Pantalla baja y letra grande** (contra la guía «persistent-app-tours» de Modern Web Guidance, WCAG 1.4.4, 1.4.10 y 2.4.11): a 320 × 256 el globo tapaba el botón que había que tocar y el recorrido no podía seguir. Con alto de hasta 32rem el globo usa como máximo la mitad de la pantalla (`erp-ayuda.css`) y se desplaza si el texto no entra. Comprobado a 320 × 256, 683 × 384 (zoom de 200 %), letra al 200 % a 1366 × 768, 390 y 1366: el botón se puede tocar en todos. En la ventana, a 320 × 256, el globo tapa parte del campo que se completa, que sigue visible y con el cursor.
- **Guía de baja:** con el permiso de eliminar usuarios dado solo en la base sintética y sacado después. «Eliminar» se probó hasta antes de confirmar; desactivar y reactivar, con un usuario de prueba.
- **Pruebas:** `AyudaRotulosTests`, `AyudaCatalogoTests`, `AyudaManualHttpTests`, `AyudaModulosEjemplosTests` y `ConfiguracionCodexSincronizadaTests`; harness `e2e-js` completo (610), con `ayuda-recorrido-tarea.spec.js` (12); `css:check`.

**Observado, fuera de alcance.** Los problemas de la interfaz encontrados en el relevamiento están en `docs/ui/ayuda/manual-usuario/usabilidad.md`; no se corrigen dentro del requerimiento.

**Pendiente.** La aceptación del propietario y un lector de pantalla real.

## Ayuda / Cajas, Documentos y el Inicio — etapa 3 del manual (2026-12-29)

Requerimiento «Manual de usuario y ayuda interactiva», etapa 3, tanda 1. Rama `task/manual-tanda3`, desde el piloto (PR #475). Matriz y bitácora: `docs/ui/ayuda/manual-usuario/cobertura.md` y `bitacora.md`.

**Qué se sumó.**

- **Cajas** (`Helpers/Ayuda/Modulos/AyudaCaja.cs`): ocho guías y cuatro recorridos de tarea. Abrir la caja, registrar un movimiento y cerrar acompañan hasta el botón final y no lo tocan. Seguir el turno empieza tocando «Ver turno». Los cuatro arrancan en `Caja/Index`, porque las otras páginas necesitan saber de qué caja o turno se trata. Diálogo `Views/Caja/_AyudaCaja.cshtml`, en lista, en las ocho páginas de Caja.
- **Documentos** (`AyudaDocumentos.cs`): tres guías y el diálogo de `Documento/Index`. Sin recorrido: imprimir y firmar empieza en una operación concreta.
- **Inicio, avisos y reportes** (`AyudaTablero.cs`): siete guías, el recorrido de pantalla del Inicio y el de resolver un ticket, que termina antes de «Confirmar cambio». Diálogo `Views/Ticket/_AyudaTickets.cshtml` en `Ticket/Index` y `Details`. El Inicio mezcla módulos y muestra el panel general.
- **Anclas** `data-ayuda-ancla` en las vistas de Caja, `Dashboard/Index` y `Ticket/Index_tw`. Sin cambio visual.
- **Tickets** (`ticket-module.js`): durante un recorrido, Esc no cierra la ventana de cambio de estado, como en Seguridad.
- **Guía de las monedas:** describía el selector «Ver en», retirado por la PR #473 (E-5 de `usabilidad.md`). Ahora se llama «Las monedas de una operación».

**Defectos corregidos en la QA** (`erp-recorrido.js`).

- Desde la ayuda, un recorrido de tarea empezaba en el paso más avanzado cuyo elemento se veía. En Tickets, «Marcar resuelto» también se ve en «Todos», así que se salteaba la presentación y «En curso», y con un ticket pendiente arriba habría señalado «Marcar en curso». Ahora empieza más adelante solo si el enlace que lleva a esa pestaña no está o es la página actual (`aria-current="page"`, como indica la guía «navbar» de Modern Web Guidance).
- «N de M» contaba también los pasos opcionales, y uno que faltaba dejaba un salto («2 de 7» → «4 de 7»). Ahora cuenta solo los obligatorios, y uno opcional que está se muestra sin número.

**Validación.** Instancia temporal con base sintética descartable (`:5358`).

- **Los seis recorridos:** de punta a punta a 1366, sin guardar ni confirmar nada. Para probarlos se crearon en esa base una caja y un ticket «En curso».
- **Otros anchos:** a 390, los pasos que se tocan en Cajas y Tickets, y los diálogos de Cajas y Documentos, sin desborde. A 320×256, el globo no tapa el botón que hay que tocar.
- **Esc:** con el cursor en la descripción del ticket, cierra el recorrido y deja la ventana con lo escrito.
- **Consola:** sin errores ni bloqueos de la política de seguridad.
- **Pruebas:** `AyudaRotulosTests`, `AyudaCatalogoTests`, `AyudaManualHttpTests` y `AyudaModulosEjemplosTests`; `ayuda-recorrido-tarea.spec.js` (13 pruebas; la de la pestaña falla con el motor anterior) y `ayuda-buscador-recorrido.spec.js`.

**Observado, fuera de alcance.** Los problemas de uso que anotaron los redactores están en `etapa3-cajas-documentos-notas.md` y `etapa3-comunes-notas.md`. El nuevo de la QA: a 320×256 la X de la ventana «Cambio de estado» de un ticket queda fuera de la vista.

**Pendiente.** Un turno vencido real, los artículos de Documentos contra una operación con documentos, la aceptación del propietario y un lector de pantalla real.

## Ayuda / Ventas, Clientes, Reportes, Mercado Libre, Configuración e Ingreso — etapa 3 del manual, tanda 2 (2026-12-30)

Requerimiento «Manual de usuario y ayuda interactiva», etapa 3, tanda 2. Rama `task/manual-tanda4`, desde `main` (c75b150b, PR #476). Cuatro ejecutores en paralelo, uno por worktree, y la integración del coordinador. Matriz y bitácora: `docs/ui/ayuda/manual-usuario/cobertura.md` y `bitacora.md`.

**Qué se sumó.**

- **Ventas** (`Helpers/Ayuda/Modulos/AyudaVentas.cs`, que sale de `CatalogoAyuda.cs`): 20 guías y tres recorridos de tarea. `venta-asistente`, que era de pantalla. `venta-completar` va de la lista «Por confirmar» a la venta, «Completar venta» y los cuatro pasos. `cotizacion-guardar`. Los tres acompañan hasta el botón final y no lo tocan. Diálogos `_AyudaVenta` (11 guías en 3 grupos), `_AyudaCotizacion` y `_AyudaDevolucion`. `Venta/Confirmacion` queda sin diálogo.
- **Clientes** (`AyudaClientes.cs`): 18 guías y tres recorridos: pagar una cuota, registrar una promesa de pago y subir un documento. Diálogo `Views/Cliente/_AyudaClientes.cshtml` en Clientes, Créditos, Mora, Documentación y Calidad de datos.
- **Reportes** (`AyudaReportes.cs`): cinco guías, sin recorridos. Valoración de stock conserva su ayuda vieja, porque su simulador usa la regla real.
- **Mercado Libre** (`AyudaMercadoLibre.cs`): ocho guías y tres recorridos: sincronizar hasta «Previsualizar sync», convertir una orden en venta hasta «Crear venta» y simular un aumento hasta «Simular lote».
- **Configuración** (`AyudaConfiguracion.cs`): once guías, con el permiso de modificar la configuración, y dos recorridos: la mora y las plantillas de contrato. **Ingreso y Mi perfil** (`AyudaCuenta.cs`): tres guías.
- **Anclas** `data-ayuda-ancla` en las vistas de cada módulo. Sin cambio visual.

**Defectos corregidos en la QA.**

- `erp-recorrido.js`: los listados arman sus enlaces copiando la dirección, así que también copiaban `?recorrido=`. Tocar «Por confirmar» volvía a empezar el recorrido y, después de terminarlo, cualquier filtro lo abría solo. Al llegar con `?recorrido=`, el motor ahora lo quita también de esos enlaces. En una pantalla, los recorridos se inician con botones, nunca con enlaces.
- «Completar una venta» señalaba toda la barra de filtros: un toque en otro filtro avanzaba el recorrido. Ahora señala el enlace «Por confirmar», que se arma en su propia rama porque Razor escribe los `data-*` aunque el valor sea `null` o `false`.
- «Pagar una cuota» no encontraba «Ver detalle del crédito», que está en un `<template>` y aparece recién al desplegar el crédito. Tiene un paso para abrirlo; monto y medio de pago quedan juntos, para seguir en siete.
- `documento-index.js`: Esc cerraba la ventana «Subir documento» y dejaba el recorrido andando. Ahora cierra el recorrido y deja la ventana con lo escrito, como en Tickets y Seguridad.

**Validación.** Instancia temporal con base sintética descartable (`:5358`).

- **Los once recorridos:** de punta a punta a 1366 y diez también a 390, sin guardar ni confirmar nada; ningún globo tapa lo que señala. «Plantillas de contrato» se recorrió solo a 1366. Para probar se creó una venta con «Completar después». También se le dio un rato a Administrador `configuracion.update`, que después se quitó.
- **Dentro de un `<dialog>`:** el globo se ve a 1366 y a 390. Driver.js 1.14 lo pone sobre los `<dialog>` abiertos.
- **Guías y diálogos:** las páginas de guía de la tanda abren, y los diálogos abren a 390 sin desborde.
- **Consola:** sin errores; solo los reintentos de conexión mientras se reiniciaba la instancia.
- **Pruebas:** las cuatro clases de Ayuda, las de cada vista tocada y `Arquitectura|Contract|Convencion`, filtradas por nombre; el harness `e2e-js` completo, 611 de 611.

**Observado, fuera de alcance.** Los problemas de uso que anotaron los redactores están en `etapa3-ventas-notas.md`, `etapa3-clientes-notas.md`, `etapa3-config-notas.md` y `etapa3-reportes-ml-notas.md`, enlazados desde `usabilidad.md`.

**Pendiente.**

- Los recorridos de la promesa de pago y de la orden de Mercado Libre, desde el paso que necesita datos que la base sintética no tiene.
- Los recorridos propuestos: crédito personal y devolución; alta, modificación y datos del contrato de un cliente; borrador de Mercado Libre; medios de pago, crédito personal y documentos de Configuración.
- La aceptación del propietario.
- Un lector de pantalla real.

## Ayuda / Inventario, Proveedores, Dólar y «Para empezar» — etapa 3 del manual, tanda 3 (2026-12-30)

Requerimiento «Manual de usuario y ayuda interactiva», etapa 3, tanda 3. Rama `task/manual-tanda5`, desde `main` (c64771aa, PR #477). Tres ejecutores en paralelo, uno por worktree, y la integración del coordinador. Matriz y bitácora: `docs/ui/ayuda/manual-usuario/cobertura.md` y `bitacora.md`.

**Qué se sumó.**

- **Inventario** (`Helpers/Ayuda/Modulos/AyudaInventario.cs`, que sale de `CatalogoAyuda.cs`): 13 guías, ocho nuevas, y cuatro recorridos de tarea: cargar un producto, ajustar el stock, crear una lista de precios y simular un lote. Cada uno termina en el botón de guardar y no lo toca. El diálogo «¿Cómo funciona Inventario?» pasa a la lista agrupada (Productos, Stock, Precios) y se suma a Cambios por lotes, la ficha y las unidades de un producto. La ayuda vieja de Listas de precios se conserva por los campos y el simulador.
- **Proveedores y compras** (`AyudaProveedores.cs`): diez guías, siete nuevas, y cuatro recorridos de tarea: cargar un proveedor, hacer una orden de compra, recibir la mercadería y pagarle a un proveedor, cada uno hasta antes del botón final. Las ayudas viejas de Cuentas por pagar y Tesorería pasan al diálogo de guías y conservan sus ids; sus ejemplos con importes quedan como tablas, y `AyudaModulosEjemplosTests` los sigue comprobando.
- **Dólar** (`AyudaMoneda.cs`): seis guías, tres nuevas (historial, precios en dólares y cuando cambia el dólar). El diálogo de `ConfiguracionMoneda` pasa a seis guías en tres grupos. El recorrido de la pantalla no cambia.
- **«Para empezar»:** el recorrido de pantalla del menú y del encabezado, que empieza en el centro de ayuda y usa solo anclas que ya estaban en el layout. También la guía común «Importar y exportar con una planilla», en los diálogos de Clientes, Proveedores e Inventario. Reemplaza a la de Clientes, que nombraba «Subir planilla» en lugar de «Subir y revisar».
- **Clientes:** los recorridos del alta, hasta «Siguiente», y de la modificación, hasta «Guardar cambios». Estaban propuestos por el panel de `modal-form-base.js`.
- **Anclas** `data-ayuda-ancla` en las vistas de cada módulo. Sin cambio visual.

**Defectos corregidos en la integración.**

- Durante un recorrido, Esc cerraba la ventana o el panel y el recorrido seguía, y en Inventario preguntaba «¿Descartar los cambios?». `erp-recorrido.js` ahora frena el `cancel` de los `<dialog>` durante el recorrido. En `modal-form-base.js`, Esc no cierra el panel, Tab no saca el foco del globo, y el globo y su capa no quedan inertes.
- Dos guías usaban la clave `precios-en-dolares`, una de Dólar y otra de Inventario. La prueba de claves únicas lo detectó al integrar, y la de Inventario pasa a `precios-dolares-por-producto`.

**Validación.** Instancia temporal con base sintética descartable (`:5358`).

- **Los trece recorridos:** de punta a punta a 1366 y a 390, sin guardar ni confirmar nada; ningún globo tapa lo que señala. El de la pantalla del dólar, también en sus cuatro vistas. Para probar se crearon una lista de precios, una factura de proveedor y un origen de fondos, y la orden de prueba se pasó a «Confirmada».
- **Esc y Tab:** con el cursor en un campo del panel «Nuevo proveedor» y de la ventana «Nuevo producto», Esc cierra el recorrido y deja el panel con lo escrito, sin pedir confirmación. Tab recorre solo los botones del globo.
- **Guías y diálogos:** las 126 páginas del centro de ayuda abren con su título, y los diálogos de las doce pantallas de la tanda abren a 1366 y a 390 sin desborde.
- **Consola:** sin errores; solo los reintentos de conexión mientras se reiniciaba la instancia.
- **Pruebas:** las clases de Ayuda, 66 de 66; un filtro amplio de los módulos tocados más `Arquitectura|Contract|Convencion`, 6770 correctas y 0 fallas; el harness `e2e-js` completo, 611 de 611. Contra la instancia, las E2E de las pantallas tocadas, 31 de 31.

**Observado, fuera de alcance.** Los problemas de uso que anotaron los redactores están en `etapa3-inventario-notas.md`, `etapa3-proveedores-notas.md` y `etapa3-moneda-inicio-notas.md`, enlazados desde `usabilidad.md`. Sigue abierto que un recorrido se ofrece aunque el usuario no pueda hacer su primer paso.

**Pendiente.**

- Los recorridos propuestos: modificar un producto, aumentar precios y agregar unidades; comprobante y anticipo del proveedor; datos del contrato de un cliente.
- La tanda de capturas de todos los módulos y la matriz final (etapa 4).
- La aceptación del propietario.
- Un lector de pantalla real.

## Ayuda / Un recorrido por cada función — etapa 3 del manual (2026-12-30)

Pedido del propietario: «quiero que todas las funciones que se mencionan tengan su guía interactiva». Rama `task/manual-recorridos`, desde `main` (cca6c705, PR #478). Seis ejecutores en dos rondas, cada uno con su worktree y su instancia, y la integración y la QA del coordinador, con agentes en paralelo que cargaron los datos de prueba. Matriz y bitácora: `docs/ui/ayuda/manual-usuario/cobertura.md` y `bitacora.md`; notas de cada ejecutor en `recorridos-*-notas.md`.

**Qué se sumó.**

- **Recorridos:** 344 «Mostrame cómo hacerlo», uno o varios por guía (`GuiaAyuda.OtrosRecorridos`), con los botones del diálogo «¿Cómo funciona?» y de la guía. Las consultas muestran dónde mirar; las tareas irreversibles terminan antes del botón final y no lo tocan.
- **Permisos:** un recorrido se ofrece solo a quien tiene todos sus permisos de tarea (`PermisosTarea`), con acción alternativa como en `PermisoRequerido`.
- **Anclas:** `data-ayuda-ancla` en las vistas de todos los módulos, sin cambio visual. Donde el ancla dependía del estado se separaron las ramas de Razor. En Reportes, la tarjeta se escribe una sola vez con una función local `async`.
- **Runner** (`e2e-ayuda/recorridos.spec.js`, `npm run ayuda:recorridos`): sigue cada recorrido desde su guía hasta el último paso, sin escribir ni confirmar.
  - Admite un filtro por recorrido (`RECORRIDOS_FILTRO`), varios procesos a la vez (`RECORRIDOS_INFORME`) y otra sesión (`RECORRIDOS_SESION`).
  - Distingue «tapado» de «oculto».
- **Diferencias de cambio:** queda sin recorridos mientras la pantalla responda 404 (criterio C-13). La guía ya lo explica.

**Defectos corregidos en la integración.** Ninguno de reglas de negocio ni de permisos.

- «Saber por qué no ves algo» señala el botón del menú en el celular.
- Medios de pago no dice «a la izquierda».
- Documentos señala el botón «Ver documentos» y no la fila, que en el celular es más alta que la pantalla.
- Seguridad suma el paso opcional «Filtros».
- El contrato pasa por «Más acciones».
- «Elegir las cuotas» señala el bloque de las cuotas.
- Harness: el recorte de la barra de Reportes ya no depende de los atributos de la etiqueta.

**Validación.** Instancia temporal con base sintética descartable (`:5360`), con el administrador y un SuperAdmin de prueba.

- **Recorridos:** todos a 1366 y a 390. Los datos que faltaban se cargaron desde la pantalla, y el ERP pasó a dólares y volvió a pesos.
- **Resultado:** 321 de 344 llegan al último paso en los dos anchos. Los otros 23 se detienen donde falta el dato:
  - Mercado Libre necesita una cuenta conectada.
  - Un turno vencido necesita un día anterior.
  - Crear la primera caja necesita una base sin cajas.
  - Hoy ningún crédito llega a «Solicitado».
- **Pruebas:** las clases de Ayuda, Arquitectura, Contract y Convención, y las de las pantallas tocadas. Harness `e2e-js` completo, 611 de 611.

**Observado, fuera de alcance.** U-R1 a U-R16 en `docs/ui/ayuda/manual-usuario/usabilidad.md`. Los más claros:

- la lista de clientes de los selectores queda guardada 5 minutos;
- «Aprobar» y «Rechazar» se muestran para un estado al que hoy no se llega;
- en Crédito personal, un error en otra sección impide guardar.

**Pendiente.**

- Mercado Libre con una cuenta, o un sembrador de prueba.
- La tanda de capturas y la matriz final (etapa 4).
- La aceptación del propietario.
- Un lector de pantalla real.

## Proveedor / Drawers — ayuda del CUIT con el número que falta o el último que corresponde (2026-12-30)

**Pedido del propietario.** Con «12121212121» el alta decía que el dígito verificador no coincidía y que tendría que ser 7. Al poner el 7 aparecía «El CUIT debe tener 11 dígitos». La validación estaba bien: el campo admite 11 números y no dejaba agregar el 7 al final sin borrar el 1, y al borrarlo quedaban 10. Ningún texto decía que el verificador es el último número.

**Cambios.**

- La ayuda bajo el CUIT, en el alta y en la modificación:
  - con menos de 11 números dice cuántos faltan;
  - con 11 y el último que no coincide, dice cuál tendría que ser y cuál está escrito;
  - con 11 correctos dice «CUIT completo.». Antes volvía a «11 dígitos, sin guiones.», que se leía como un error justo después de corregirlo.
- El error del servidor nombra también el último número, el que corresponde y el escrito.
- Al volver a abrir el alta, la ayuda arranca limpia: `reset()` no dispara `input` y conservaba el aviso anterior.

**Validación.** Instancia de pruebas con el JavaScript de la rama servido en el navegador, a 1366 y a 390, sin desborde: alta (falta, último incorrecto, corregido y reabrir) y modificación con la respuesta de un proveedor simulada, porque la base de pruebas no tiene proveedores. El texto del servidor, con `ProveedorServiceTests` y `ComprasStockCamposValidacionHttpTests`. Harness `e2e-js` completo, 611 de 611.

**Pendiente.** Ver el error del servidor renderizado desde una instancia de la rama; un lector de pantalla real.

## Ayuda / Recorridos sin datos y lista de tareas por módulo (2026-12-30)

Pedido del propietario: que los recorridos funcionen o expliquen qué falta en un ERP sin datos («compras a proveedor no es interactivo»), y una lista de tareas por módulo para tachar y consultar siempre. Rama `task/ayuda-vacios`, desde `main` (046496e0).

**Qué se sumó.**

- **Requisito de cada recorrido** (`RequisitoRecorrido` en `CatalogoAyuda`): qué tiene que haber antes y qué recorrido lo crea.
  - El aviso de `erp-recorrido.js` lo dice cuando falta un elemento, con «Mostrame cómo: …» y la guía escrita en renglones aparte.
  - Si la pantalla mandó al usuario a otra, avisa que el recorrido empieza allá (`#erp-recorrido-pedido`).
  - `VentaController` conserva `?recorrido=` al mandar a Cajas.
- **Anclas.**
  - El «Nuevo proveedor» del estado vacío tiene ancla.
  - «Ver turno» lleva el ancla en la tarjeta propia cuando hay turno propio.
  - Los botones «Recibir» y «Anular» de un traslado tienen su propia ancla.
  - Ningún cambio visual.
- **Textos.**
  - Los nombres de Valoración de stock en su ayuda, iguales a los de la pantalla.
  - La numeración al cambiar un prefijo.
  - La venta en dólares al confirmar.
  - El título «Ver los umbrales de margen».
- **Matriz y lista.**
  - `cobertura.md` suma la columna «Sin datos».
  - `lista-de-tareas.md` se genera desde la matriz (`npm run ayuda:lista`) y la skill `manual-usuario` la consulta.

**Validación.** Base nueva, sin datos, en una instancia temporal (`:5370`), con un SuperAdmin de prueba.

- **Sin datos:** los 344 recorridos a 1366 y a 390. Llegan al final o avisan qué tiene que haber.
- **Con datos de Caja cargados desde la pantalla:** los recorridos de Caja, a 1366 y 390. El turno vencido, el de recibir y el de anular un traslado llegan al final.
- **Capturas:** el aviso a 1366 y 390 y los textos cambiados, sin errores de consola.
- **Pruebas:** las clases de Ayuda y la sincronización de Codex; el harness `ayuda-recorrido-tarea` (15/15) y `e2e-js` completo.

**Observado, fuera de alcance.** U-R17 a U-R21 en `docs/ui/ayuda/manual-usuario/usabilidad.md`. U-R20 lo decide el propietario: al cambiar el prefijo de cotización, las ventas «Por confirmar» con el prefijo viejo no se renumeran.

**Pendiente.**

- Mercado Libre con una cuenta o un sembrador.
- Las capturas (etapa 4).
- La aceptación del propietario.
- Un lector de pantalla real.

## Ayuda / Elegir la fila en una lista y lo plegado — recorridos con datos (2026-12-30)

Siguiente paso después de cargar datos en la instancia de pruebas: los recorridos de fila se cortaban si la primera fila no estaba en el estado que pedían, y lo que estaba dentro de un `<details>` cerrado se daba por visible. Rama `task/ayuda-elegir-fila`, desde `main` 4744adc2.

**Qué cambió.**

- **`erp-recorrido.js`, elegir la fila.** Un paso `tocar` cuyo elemento está en varias filas visibles resalta la lista, marca las filas con `data-erp-recorrido-opcion` (borde punteado en `erp-ayuda.css`) y suma «Si hay varias, elegí la que necesitás».
  - Fila: `tr`, `li`, `article`, `role="row"`, o hijos del bloque común con la misma etiqueta y primera clase; nunca en `nav`, `tablist`, `menubar` ni `toolbar`.
  - Mientras se elige, los demás clics dentro de la lista no llegan, y el área que se desplaza suma relleno y `scroll-padding-bottom` para que la última fila suba por encima del globo.
  - El paso guardado lleva `eligio`: si después falta un paso, el aviso propone probar con otro de la lista.
- **Lo plegado.** `visible()` deja afuera lo que está dentro de un `<details>` cerrado (salvo su `<summary>`).
- **Mercado Libre.** El ancla `mercadolibre-pestana-conexion` queda solo en «Conexión» (`_MercadoLibre1Layout.cshtml`); estaba también en «Configuración». Sin cambio visual.
- **Runner `e2e-ayuda/recorridos.spec.js`.** Toca la primera fila marcada y, si el recorrido termina en «No encuentro…», lo repite con la siguiente (hasta 4).

**Validación.** Copia de la base de pruebas con datos (`TheBury_ayudaelegir_Preview`, `:5380`), con el administrador.

- **Runner:** los 288 recorridos a 1366 y a 390, sin filtros. 240 llegan al final en los dos anchos (antes, 232) y los 48 restantes avisan qué falta; sin regresiones.
- **Con filtro o desde la ficha:** 8 de los que tienen la fila correcta después de la cuarta, y los dos de acuerdos de Mora.
- **Capturas:** la elección en Ventas (17 filas) a 1366 y 390, y la última fila de Proveedores a 390, que sube por encima del globo. Sin errores de consola.
- **Pruebas:** harness `ayuda-recorrido-tarea` (22/22) y `e2e-js` completo; las clases de Ayuda.

**Observado, fuera de alcance.** U-R22 (filtro «Con acuerdo activo» siempre vacío, `Services/MoraService.cs:917`) y U-R23 (alerta «Mora elevada» nueva cada día, `:217-221`) en `docs/ui/ayuda/manual-usuario/usabilidad.md`.

**Pendiente.**

- Corregir U-R22 y U-R23, en una tanda propia de Mora.
- El plan de crédito personal (lo crea un SuperAdmin) y el primer ingreso del cajero, para los recorridos de Documentos y de la caja.
- Mercado Libre con una cuenta o un sembrador.
- La aceptación del propietario y un lector de pantalla real.

## Seguridad / Auditoría — queda lo que hace cada persona, en castellano (2026-12-31)

**Pedido del propietario.** Trabajó con un usuario y la pestaña Auditoría solo mostró su salida del sistema. Además decía «Sistema» en los intentos de entrada y en la corrección automática, y mostraba códigos («LoginFallido», «correct», «calidaddatos», «Usuario:<id>»).

**Causa.** La auditoría solo tenía lo que algunos módulos registraban a mano (usuarios, roles, documentos, cajas, precios, planillas). Una venta, un cliente o un producto no dejaban nada. La entrada correcta tampoco quedaba. «Sistema» era el nombre de quien no tiene sesión (un intento de entrada) y también el de los procesos automáticos.

**Cambios.**

- `RegistroAccionesFilter` (global): toda acción que no es GET, con sesión y que escribió en la base (`CambiosEnLaBase`: guardados de EF, `ExecuteUpdate`/`ExecuteDelete` y SQL de escritura, sin las filas de la propia auditoría) queda a nombre de quien la hizo.
  - Si terminó mal, igual queda, y el detalle dice «Terminó con un error y puede que no se haya guardado».
  - Lo que no escribió no queda, aunque la pantalla diga «eliminada».
  - Si el mismo módulo ya guardó su evento propio, más detallado, no agrega otro. Un evento de otro módulo o uno que es consecuencia de la acción («LiberarCredito», «Denegado»…) no lo reemplaza.
  - El id es el parámetro «id» que usó la acción; en un alta, el que devuelve el servidor.
- Identity: la entrada correcta, aceptar los términos, entrar sin aceptarlos y cambiar el teléfono en «Mi perfil» registran su evento.
- `RotulosAuditoria`: módulo, acción, usuario y entidad se muestran en castellano. Lo guardado no cambia, así que los filtros viejos siguen. Ejemplos: «Contraseña incorrecta», «Calidad de datos», «Usuario «nombre»», «Sin sesión», «Automático», «Automático o sin sesión» en el filtro.
- Los filtros muestran una opción por nombre en pantalla y buscan todos los códigos con ese nombre.
- Guía «Ver quién cambió qué» adaptada.

**Validación.** Pruebas: `RegistroAccionesHttpTests`, `RegistroAccionesFilterTests`, `RotulosAuditoriaTests`, `SeguridadAuditoriaServiceTests`, `AutorizacionMutantesSinEfectosHttpTests` (286 acciones con ids inexistentes: sin eventos) y las 59 clases que leen la auditoría: 1.584 correctas. Las clases de Ayuda: 71 correctas. Revisión de seguridad automática en tres rondas, con todo lo encontrado corregido. Previsualización de la rama con base sintética (`TheBury_bitacora_Preview`): intento fallido, entrada, alta de una marca, términos, perfil y salida, revisados en la pestaña a 1366 y a 390, con los filtros, el estado vacío y la consola sin errores. El recorrido «Buscar quién cambió qué» llega al final en los dos anchos. Harness `e2e-js` completo, 620 de 620.

**Pendiente.** La aceptación del propietario; un lector de pantalla real. Lo que se hizo antes de esta versión no está en la auditoría y no se puede reconstruir.

## Configuración / Reevaluación integral, PR-1: Inicio, entrada y pantallas al marco (2026-12-31)

Reevaluación integral del módulo con la metodología de `docs/ux-ui/METODOLOGIA.MD`, por pedido del propietario. Plan,
diagnóstico, cobertura y validación en `docs/ux-ui/modulos/configuracion/`. Esta PR lleva las tandas T1 a T3; T4 (Medios,
Envíos y Dólar), T5 (Crédito personal, Puntajes, Mora y Numeración) y el Bloque B van aparte.

- **T1, textos y piezas compartidas.** Los mensajes que mandaban a lugares inexistentes («Administración → Tipos de Pago»,
  «Configuración → Punitorios») nombran el camino real; los errores ya no muestran la excepción técnica. `_ConfirmModal`
  con botones de 44 px y contraste de 7:1. En Configuración, un anunciador único, foco al primer campo con error y Esc en
  una ventana con cambios pregunta antes de cerrar.
- **T2, Inicio y entrada.** `/Configuracion` muestra «Falta configurar» (recargo general, plantilla del contrato activa,
  recargo por atraso y dólar sin cotización, cada uno solo si el usuario ve esa sección; «Configurar» solo con permiso de
  escritura) y el mapa de secciones con notas (dólar en uso, envíos sin precio, datos por revisar). La entrada del menú de
  tu nombre aparece con el permiso de cualquier sección: con secciones de un solo grupo lleva directo a la primera; sin
  ninguna, acceso denegado. «Datos de la empresa» pasa a sección propia y Documentos muestra sus cuatro opciones a la vista.
- **T3, pantallas al marco.** La plantilla del contrato (en uso, listado y editor), la vista previa, el detalle y la
  recuperación de un cambio de precios y Precios en dólares por producto usan el encabezado, la barra, el kit legible y la
  barra de guardado de Configuración. El editor deja las pestañas por cuatro secciones a la vista. Dos ejecutores en
  paralelo, con archivos separados; el coordinador integró y escribió lo compartido.
- **Correcciones de la QA visual.** Una sola lista de variables del contrato (`Helpers/VariablesContratoCredito`) para la
  plantilla en uso, el editor y la vista previa, con `{{INTERES_MORA_TEXTO}}`; la vista previa usa el vendedor de la
  plantilla; una sola barra de desplazamiento en la columna lateral; aire sobre la barra de guardado al final de la página
  y bajo ella en el teléfono; foco en el estado después de «Descartar»; con la barra angosta, la pestaña Inicio se oculta
  para no sumar un renglón (se llega con «Configuración» del menú de tu nombre).
- **Regla reusable:** ninguna nueva para STANDARD.
- **Pendientes:** la aceptación del propietario, un lector de pantalla real y la corrida sin datos de tres recorridos. Lo
  anotado de antes de la tanda queda en `validacion.md`.

## Configuración / Reevaluación integral, PR-2: Medios, Dólar, Crédito personal, Puntajes y Prefijos (2026-12-31)

Segunda PR de la reevaluación integral (tandas T4 y T5 del plan de `docs/ux-ui/modulos/configuracion/plan.md`). Validación
en `docs/ux-ui/modulos/configuracion/validacion.md`.

- **Medios de pago (D7).** «Editar cuotas», en el renglón de cada tarjeta, abre una ventana con todas sus cuotas («¿Qué se
  cobra?» y «Porcentaje» por fila) y un solo «Guardar». El servidor compara con lo guardado, compone el signo, controla el
  cheque y escribe solo las filas cambiadas, en una transacción y con auditoría. Ante un rechazo, la ventana vuelve
  abierta con lo escrito y el foco en la cuota que hay que corregir. La ventana por cuota sigue para quitar y para lo demás.
  Eliminar «Crédito personal» tiene su propia confirmación.
- **Envíos y armados.** La tabla tiene leyenda, y «Envíos» y «Armados» encabezan su grupo de filas.
- **Dólar (D3).** «Cargar a mano» en el chip del encabezado (con permiso para cargar). Aviso «Los precios usan otro
  dólar» en Dólar de hoy, con enlace a Precios en dólares. Un nombre por operación: el botón final de la vista previa
  repite el que la abrió, y el mensaje de éxito también. Confirmación al cambiar la fuente.
- **Crédito personal (D8).** «Guardar cambios» guarda todo o nada: los pasos del guardado van en una transacción, en un
  servicio. «Agregar el plan» y «Agregar el perfil» tienen su propio envío y guardan solo lo suyo. Con cambios pendientes
  en la página, la ventana ofrece «Guardar los cambios primero» o «Descartarlos». No se sumó un `h2` por sección: la guía
  de acordeón de Modern Web Guidance pide no poner encabezados dentro de `summary`.
- **Recálculo de puntajes.** «Aplicar» llega deshabilitado hasta una vista previa con cambios, y la confirmación dice
  cuántos cambian.
- **Prefijos (D6).** Si existen los tipos de documento Contrato y Pagaré, sus prefijos se ven de solo lectura, con
  «Cambiarlo en Tipos de documento».
- **Kit de lectura.** Un botón secundario o fantasma deshabilitado se ve apagado. El refuerzo de contorno de
  `erp-legible.css` lo pisaba en todas las pantallas del kit.
- **Revisión independiente.** Tres hallazgos en el envío de Crédito personal, corregidos con su prueba: Enter con la
  ventana de alta cerrada, el guardado de la página que leía los campos de alta, y «Guardar los cambios primero» después de
  un alta vacía.
- **Regla reusable:** ninguna nueva para STANDARD.
- **Pendientes:** la aceptación del propietario, un lector de pantalla real y el Bloque B (PR-3).

## Proveedores / Rediseño integral — tandas 0 y 1 (2026-12-31)

Reevaluación integral del menú Proveedores (Proveedores, Órdenes de compra, Cuentas por pagar y Tesorería) con `docs/ux-ui/METODOLOGIA.MD` §1.4. Análisis y plan en `docs/ux-ui/modulos/proveedores/` (79 interfaces, 54 problemas en 11 causas raíz). El propietario aprobó el plan y A-1 a A-5 el 2026-12-31. Rama `task/ux-proveedores`, desde `main` 2fddc6c3. Las tandas 0 y 1 viajan en una sola PR.

**Tanda 0: piezas de todo el ERP.**

- **Tablas a tarjetas por el lugar (P-37).**
  - En el teléfono, siempre. Más ancho, cuando la tabla no entra en un lugar de menos de 720 px (zoom de 200 %, tableta).
  - `erp-table-cards.js` mide el lugar y la tabla misma.
  - Los listados atan su tarjeta propia a `[data-erp-tarjetas]` con `:where()`: es la misma con zoom que en el teléfono.
- **Barra de acción fija (P-11).**
  - `#main-content` reserva su alto medido (`--erp-barra-alto`). Si la barra aparece junto con el foco, al medirla se trae el campo por encima.
  - Con cancelar y la acción, los dos botones van en un renglón si entran. Pagar a 390 pasó de 213 a 161 px.
- **Confirmación compartida (P-36).** Es el diálogo canónico: 16 px, botones de 44 y el rojo lleno a 7:1 (`--pal-peligro`, `.btn-erp-danger--lleno`).
- **Foco, tamaños y menús (P-38, P-39).**
  - Una sola regla de foco de 3 px, que llega también al menú lateral y al encabezado.
  - Alto mínimo en botones y campos, y 44 px con puntero grueso, incluida la barra de herramientas del listado.
  - El menú «Más» se cierra al salir con Tab; el filtro elegido lleva ✓.
- **Anuncios y resumen de errores (P-48, P-47).**
  - El conteo de la búsqueda en vivo lo anuncia una región de estado.
  - Nuevo resumen de errores común: `Shared/_ErroresFormulario` y `erp-errores.js`, que reemplaza a `cuenta-por-pagar-errores.js`. Lo usan Cuentas por pagar, Tesorería y el alta y la edición de la orden.
- **Tope de importes (Clientes B-19, Proveedores B-12).** «El importe máximo es $ …», con el tope del servidor en Cuentas por pagar.
- **Salir y página sin permiso (P-31, P-34).** Al salir de un formulario con cambios: «Salir sin guardar» / «Seguir editando». La página sin permiso, en castellano claro.
- **La página ya no se corre.** `#main-content` es `position: relative`: un `.sr-only` agrandaba el documento y, al seguir un enlace, se iba el encabezado. Además, `#main-content :target` deja 5 rem de aire arriba.

**Tanda 1: lo que hoy causa errores, sin cambiar reglas.**

- **Un pago, una vez (B-1, P-40).** En Registrar pago, Registrar anticipo, Aplicar anticipo y Aplicar nota de crédito:
  - `autocomplete="off"`;
  - aviso, sin bloquear, de lo registrado en los últimos 15 minutos, con «ver el pago» o «ver el anticipo».
- **Totales (P-17).** Con un importe ambiguo, el total muestra «—» y no un número falso.
- **Orden de compra.**
  - Recepción: las cantidades ya no se corrigen solas, y Esc pregunta antes de cerrar (P-15).
  - Producto repetido: suma la cantidad sin pisar el precio (P-16).
  - Fecha de emisión con los límites del servidor (P-18). Aviso cuando el descuento supera el subtotal (P-19).
  - Salir con productos cargados pregunta (P-05).
  - «Recibida en parte (N de M)» (P-29). Las advertencias quedan hasta cerrarlas (Catálogo A-2).
- **Proveedor inactivo (S-01, P-26, P-30).**
  - `ProveedorController.CambiarActividad`: un POST propio que cambia solo el estado, con su versión.
  - En la ficha: «Desactivar proveedor» en «Más», con confirmación; «Reactivar» como principal del inactivo; sin «Nueva orden» para un inactivo.
- **Ayuda adaptada.** Guías de la orden, la recepción, el pago y los anticipos. Recorrido de Desactivar por la ficha y un recorrido nuevo, «Reactivar un proveedor».

**Validación.** Instancia propia en :5371, con una copia de la base sintética con datos; :5370 queda como el «antes».

- **Pruebas versionadas:**
  - harness `e2e-js` completo: 658 pruebas y gate en verde;
  - .NET focalizado: Cuentas por pagar, Tesorería, Órdenes, Proveedor, Arquitectura, contratos, Ayuda y mutantes;
  - E2E `cuentas-por-pagar-atras-reenviar` y `cuentas-por-pagar-flujo`: 9 de 9;
  - los 31 recorridos de ayuda del módulo, a 1366 y a 390.
- **QA visual con tres agentes**, de Proveedores y órdenes, de Cuentas por pagar y Tesorería, y de las piezas compartidas en otros módulos:
  - anchos de 390 a 1920 y zoom de 150 y 200 %;
  - axe sin violaciones; consola y CSP sin errores.
- **Hallazgos medios corregidos y comprobados en la aplicación:**
  - la página que se corría al seguir un enlace;
  - la tarjeta genérica con zoom en el listado de Cuentas por pagar;
  - el campo de la recepción bajo la barra;
  - el alta sin el nombre del campo en el error;
  - los botones de la barra de herramientas en 36 px con puntero grueso;
  - Cotizaciones en tabla o en tarjetas según la carga.
- **Sin cambios en el teléfono:** siete listados a 390, comparados contra :5370. Solo cambia la fila de la orden nueva que creó la QA.

**Observado, bajo o de antes; queda para su tanda:**

- **Foco y teclado:**
  - Tab después del último botón de la confirmación sale del diálogo (también en `main`);
  - el foco de 2 px en Clientes y en los encabezados ordenables de Ventas.
- **Zoom y barras:** las barras fijas ocupan del 27 al 57 % de la vista con zoom de 200 %.
- **Cortes a 390:**
  - a 360, Pagar y Anticipar todavía van en dos renglones;
  - las pestañas de Clientes y la pestaña «Cuenta corriente» del proveedor;
  - el chip «Recibida en parte (1 de 10)» se parte;
  - «Más» se corta a 1366 en Cuentas por pagar.
- **Textos y mensajes:**
  - el aviso de la fecha dice «y hoy», pero el servidor acepta mañana en UTC (regla de validación, sin cambios);
  - los textos del servidor ante datos mal escritos;
  - «Anular pago» todavía sin el resumen común;
  - «Volver atrás» sin página anterior sale del ERP.

**Pendiente.**

- Las tandas 2 a 7 y la purga del plan. `erp-detalle` pasa a la tanda 5.
- Del resumen común quedan `.prov-summary` y `.prod-form__resumen` para la purga.
- La barra en Venta Create, Confirmación y Devolución: la caja del administrador estaba cerrada.
- El panel de Cliente con cambios y la confirmación de cerrar caja.
- Un lector de pantalla real. El propietario aceptó las tandas 0 y 1 el 2027-01-01 (ver «Proveedores / Tablas con el formato de Clientes»).

## Proveedores / Tablas con el formato de Clientes (2026-12-31)

Pedido del propietario: «basate en la tabla clientes, que siga el mismo formato; mirá todas las tablas que hay en los distintos paths». En la misma rama `task/ux-proveedores`, después de las tandas 0 y 1. Regla nueva en STANDARD §6 («Formato de tabla: el del listado de Clientes») y piezas promovidas en el catálogo («Listado con búsqueda en vivo»).

**Piezas compartidas** (de `clientes-listado.css` a `erp-listado.css`, sin cambio visual en Clientes):
- `erp-listado__cabeza`, `__barra--busqueda`, `__conteo`, `__quitar`, `__orden` y `__nombre`;
- los botones de la fila alineados y separados (antes solo en Clientes; en Ventas, Cotizaciones y Devoluciones hay un solo botón por fila y no se mueve);
- `.erp-seccion > .erp-listado__region`: la tabla de una ficha, un detalle o un informe, de borde a borde en su sección (`--erp-seccion-pad` en `erp-legible.css`).

**Por pantalla** (16 tablas; dos ejecutores en paralelo para Órdenes y para Cuentas por pagar con Tesorería, integrados y revisados):
- **Proveedores:**
  - pestañas en la tarjeta;
  - búsqueda en un renglón con «Más filtros» (el estado) y «Nuevo proveedor»;
  - conteo siempre a la vista con el filtro que se quita;
  - el encabezado «Proveedor» que ordena: reemplaza a «Ordenar», y el orden por CUIT queda solo por dirección;
  - sin la columna Estado: la marca «Inactivo» va junto al nombre;
  - «Ver», «Editar» y «Más»;
  - herramientas en el encabezado de la última columna;
  - en la ficha, la tabla de productos de borde a borde, con la tarjeta del teléfono.
- **Órdenes de compra:**
  - listado con pestañas en la tarjeta, búsqueda sin «Buscar» y cada filtro con su «×»;
  - ordenan solo los encabezados que ordena el servidor;
  - los filtros rápidos por estado se conservan: son colas de trabajo con su cantidad;
  - las tablas de productos de la ficha y del alta, de borde a borde, con una tarjeta por línea en el teléfono.
- **Cuentas por pagar:**
  - pestañas y resumen en la tarjeta;
  - búsqueda en vivo (`_CxpResultados`, `?parcial=true`; el resumen se actualiza con lo buscado);
  - cada filtro con su «×»; se conservan los filtros rápidos;
  - entre 640 y 1280 px, el total va debajo del saldo y el vencimiento debajo del estado (había 140 px de scroll a 800 en `main`);
  - las tablas del detalle, la cuenta corriente, la antigüedad, el pago, el anticipo y la imputación, con el mismo formato.
- **Tesorería:**
  - sus dos tablas con el mismo formato;
  - conserva la barra del módulo, porque no tiene un listado único.

**Validación:**
- .NET focalizado: 2781 correctas y 0 con error, más 1353 después de los últimos ajustes.
- Harness `e2e-js`: 658 de 658, con el gate.
- `css:check`, `git diff --check` y `ayuda:lista -- --check`.
- Los 31 recorridos del módulo, a 1366 y a 390.
- **QA en :5371:**
  - 14 pantallas en 5 anchos (390, 768, 1366, 1920 y zoom de 200 %);
  - sin scroll horizontal ni celdas desbordadas;
  - todas con `caption` y de borde a borde;
  - axe sin violaciones; consola sin errores.
- **Proveedores contra Clientes, a 1366 y a 768:** la misma geometría (pestañas, barra y tabla en las mismas posiciones, fila de 66 px).
- **Otros listados contra :5370 (`main`), a 1366, 768 y 390:**
  - los botones de Clientes, Ventas, Devoluciones y Calidad de datos, en el mismo lugar;
  - los 3 px más de las pestañas vienen de la letra de 16 px de la tanda 0, no de esta tanda.

**No validado con datos:** las tablas de aplicaciones de un anticipo y la nota de crédito del detalle (la base no tenía un anticipo aplicado a la vista de la QA). Su marcado lo cubren `CuentaPorPagarUiContractTests`.

**Observado, queda para su tanda:**
- con la letra de 16 px de la tanda 0, la pestaña «Cobranza y mora» de Clientes ocupa dos renglones a 390;
- en Órdenes, «1 de 10 unidades recibidas» repite lo que dice la pastilla del estado.

## Configuración / Reevaluación integral, PR-3: Bloque B (2027-01-01)

Tercera PR de la reevaluación integral: el Bloque B funcional del plan (`docs/ux-ui/modulos/configuracion/plan.md`), que la aprobación del plan autorizó. Validación en `docs/ux-ui/modulos/configuracion/validacion.md`. Ninguno pidió migración ni tocó filas de bases existentes.

- **B-1, cupos iniciales.** Una base nueva arranca con los seis cupos por puntaje en $0 (decisión del 22/11). La semilla traía $200.000 para el puntaje 0 y la regla de límites crecientes rechazaba el primer guardado de Crédito personal. Se corrige al arrancar la base nueva, sin tocar `HasData`; las bases existentes no cambian.
- **B-2, recálculo de puntajes.** «Aplicar» es todo o nada. Primero se calculan todos los puntajes sin escribir; después se guardan en una transacción corta, así un cobro de cuota en el medio no queda esperando (hallazgo de la revisión independiente). Un cliente que cambió mientras se calculaba se recalcula al guardar. Ante un error o una cancelación se deshace todo y se avisa «No se guardó ningún puntaje». La pantalla y su guía lo dicen.
- **B-3, prefijos.** Un tipo de documento no puede usar el prefijo de otro: los dos darían los mismos números. Se controla al crear y al cambiar el prefijo.
- **B-4, baja del crédito personal.** No se elimina mientras tenga planes activos (los planes son globales y seguían activos). El rechazo dice cuántos y dónde desactivarlos, y la confirmación ya no promete que «quedan guardados».
- **B-5, purga.** Se retiraron `ConfiguracionMoraController` (solo tenía un GET sin uso) y el POST legado `Mora/GuardarConfiguracion`, sin llamadores. Las dos rutas dan 404.
- **B-6, auditoría.** Los cambios de configuración dejan el valor de antes y el de después: tarjetas, edición de medios, cada sección del guardado de Crédito personal, precios de servicios, márgenes de rentabilidad, prefijos, aviso de datos del cliente y configuración de mora. El evento viaja en el mismo guardado: si se revierte, no queda. Antes, al guardar Crédito personal solo quedaba el evento de las referencias y el resto no dejaba rastro.
- **B-8, vendedor.** Los datos del vendedor del contrato salen solo de Datos de la empresa: se quitó la copia de la plantilla hacia la empresa. En la plantilla se ven de solo lectura, con «Cambiarlos en Datos de la empresa». Los contratos ya emitidos no cambian (snapshot). Cambia el permiso efectivo: quien solo tenía `configuracion.update` ya no cambia la empresa a través de la plantilla.
- **B-9, rechazos con destino.** Un rechazo por configuración faltante suma «Configurar…» con vuelta a la pantalla, solo con el permiso de escritura del destino: contrato (Preparar), cuotas y ConfigurarVenta del crédito, detalle y formulario de la venta, recibo de dólares y cotizador. Un solo catálogo, `Helpers/DestinosConfiguracion`, que también usa Inicio. Los textos de los mensajes no cambiaron. «Volver» en Dólar de hoy y en Datos de la empresa.
- **Componentes:** `Shared/_ConfigurarFaltante` + `configurar-faltante.js` y `ConfiguracionCliente/_VolverConfiguracion`, registrados en el catálogo. En la plantilla del contrato, «Volver» lleva a la pantalla de origen y la miga «Crédito personal» va siempre a Crédito personal.
- **Revisión independiente:** un hallazgo (medio) en B-2, el bloqueo de los clientes durante todo el recálculo, corregido con su prueba. Sin hallazgos en el resto.
- **Regla reusable:** ninguna nueva para STANDARD.
- **Aceptación:** el propietario aceptó la reevaluación integral (las tres PR) el 2027-01-01, sobre la página «antes y después».
- **Pendientes:** un lector de pantalla real; ver en pantalla los rechazos de B-9 dentro de la venta y del cotizador (en el contrato se vieron a 1366 y a 390, con SuperAdmin y Vendedor); la conversión de un presupuesto en dólares sin cotización y el Guardar del cotizador todavía no llevan enlace.

## Configuración / Reevaluación integral, PR-4: lo que faltaba del Bloque B (2027-01-01)

Cuarta PR de la reevaluación integral: los pendientes de la PR-3 que no necesitaban una decisión del propietario. Validación en `docs/ux-ui/modulos/configuracion/validacion.md` (sección PR-4). Sin migraciones ni cambios de datos.

- **B-9, rechazos que todavía no ofrecían «Configurar…»:**
  - guardar un presupuesto en dólares sin cotización vigente (`POST /api/cotizacion/guardar`) y pasarlo a venta (vista previa y conversión, en el detalle y en el cotizador): «Configurar el dólar de hoy», con el mensaje de siempre;
  - Configurar crédito abierto fuera de la venta: el rechazo del guardado (por ejemplo, el recargo general borrado mientras la pantalla estaba abierta) muestra el aviso con el enlace; los enlaces de la pantalla vuelven a ella por GET.
- **«Volver» de Dólar de hoy:** sigue después de «Actualizar ahora», «Usar este valor», «Quitar el valor a mano» y «Aceptar este valor» (`returnUrl` oculto, validado con `Url.GetSafeReturnUrl`; el inventario de acciones suma ese parámetro en las cuatro).
- **B-3:** Tipos de documento avisa los prefijos que ya usan dos o más tipos, con sus nombres, y dice cómo arreglarlo («Editar»). No cambia ningún dato ni agrega un índice único.
- **B-6:** guardar los límites por puntaje desde Clientes deja un solo evento, el de Configuración con el antes y el después (el registro automático ya no suma «Guardar límites por puntaje»).
- **Encontrado en la QA:** fuera del kit `erp-legible` (Configurar crédito, el detalle del crédito) «Configurar…» tenía el color del aviso y no estaba subrayado. La regla de `.erp-enlace` del kit se aplica ahora a `a[data-configurar-faltante]` en cualquier pantalla (catálogo actualizado).
- **Revisión independiente:** sin hallazgos.
- **Regla reusable:** ninguna nueva para STANDARD.
- **Pendientes:** ver en pantalla los dos enlaces del cotizador en dólares (solo se habilitan en una base de laboratorio de dólares; los cubren las pruebas HTTP y el harness) y «Aceptar este valor» con un valor retenido; en el modal de crédito del cotizador, los rechazos de «Configurar el crédito» y del contrato todavía no dibujan el `configurar` que manda el servidor; un lector de pantalla real. Siguen esperando la decisión del propietario los campos que la venta lee y ninguna pantalla edita, y los ajustes sin efecto.

## Proveedores / Rediseño integral — tanda 2 (2027-01-01)

Tanda 2 del plan (`docs/ux-ui/modulos/proveedores/plan.md` §9): una deuda, la vuelta al lugar y los menús. Rama `task/ux-proveedores-t2`, desde `main` 5596adec, con tres ejecutores en paralelo (Cuentas por pagar y Tesorería, Órdenes de compra, la ficha y el listado de proveedores) sobre piezas comunes hechas antes por el coordinador. Ninguna regla de negocio ni cálculo cambia.

**Piezas comunes.**

- **«Le debés» (S-02, D11 A).** `ICuentaPorPagarService.ObtenerDeudaAsync(proveedorId?)` da las facturas sin pagar, lo que está a favor sin aplicar (notas de crédito y anticipos), lo vencido y lo que vence en 7 días. «Le debés» es el saldo neto de la cuenta corriente (lo comprueban las pruebas del servicio). La parcial `CuentaPorPagar/_LeDebes` lo muestra igual en la ficha, el listado de Cuentas por pagar, la cuenta corriente, el pago y la antigüedad: «Le debés», «Les debés» (todos) o «Tenés a favor», con el desglose solo si hay algo a favor.
- **Volver al lugar (S-11).** `Helpers/VueltaAlLugar` (`Url.Vuelta`, `VolverO`) y la parcial `Shared/_VolverAlLugar`: solo direcciones del mismo sitio, con el nombre del destino («Volver al proveedor», «Volver a la cuenta corriente»…). `_VolverConfiguracion` pasa a dibujarla. `modulo-tabs.js` recuerda también la búsqueda en vivo de la pestaña.
- **El alta abre la ficha (P-10).** `modal-form-base.js` va a `redirectUrl` si la respuesta trae una dirección del mismo sitio; si no, recarga como antes.

**Proveedores.** «Eliminar proveedor» aparece solo si la baja lo aceptaría: una lectura por lote con las mismas condiciones y el mismo orden que la baja (`MotivosParaNoEliminarAsync` y `EliminarAsync`, una sola fuente). Si no se puede y está activo, la fila ofrece «Desactivar proveedor». Eliminar y desactivar vuelven al listado con su búsqueda. Avisos con el nombre («Cargaste a …», «Se eliminó a «…».»). Los enlaces del encabezado de la ficha llevan la vuelta. Títulos: «Proveedores» y «Ficha de …».

**Órdenes de compra.** Cambiar el estado desde la fila vuelve al listado con su búsqueda y sus filtros; desde la ficha, a la ficha. La pestaña de la ficha del proveedor se reconoce por `FichaProveedor=true`: el filtro de proveedor del listado general ya no la imita. «‹ Volver a …» en las acciones del encabezado de la ficha, el alta y la edición. La página de eliminar vuelve al origen y, si era la orden eliminada, al listado. En un borrador, «Cancelar orden» y «Eliminar» dicen su diferencia. «Cancelar orden» y «Registrar factura» piden los mismos permisos que el servidor. Mensajes con el número de la orden y sin «exitosamente».

**Cuentas por pagar y Tesorería.** Estados «Sin pagar», «Pago parcial», «Pagada» y «Anulada» (P-33). El resumen del listado ya no cambia con la búsqueda: solo la cantidad. La cuenta corriente dice «Compras y cargos» y «Pagos y créditos», y lo que está a favor lleva «Ya restado en «Le debés»». La antigüedad suma «A favor sin aplicar» por proveedor, que no se descuenta de los tramos. Crear, Pagar, Anticipar, Aplicar anticipo y Aplicar nota de crédito llevan «Cancelar» y «‹ Volver a …» al origen, también después de un rechazo. Tesorería vuelve al mismo período. Avisos que nombran lo hecho («Registraste el pago de $ … a …»).

**Encontrado en la QA y corregido.**

- `_LeDebes` dentro de `.erp-datos`: el desglose se partía en una columna angosta. El kit pone el total en su propio renglón y le conserva el rótulo y el peso.
- A 390, el desglose separaba «$» de su número: el formato es-AR usa un espacio común.
- La antigüedad tenía el pie sin el relleno del cuerpo: los totales quedaban corridos. Era de antes.
- «‹ Volver a …» de la orden estaba arriba de la ruta: pasó a las acciones del encabezado, como en el resto.
- El pago repetía el importe de las facturas debajo del desglose: queda la cantidad.
- La confirmación de «Eliminar proveedor» explicaba cuándo no se puede, aunque ahora solo aparece cuando se puede: dice solo la consecuencia.

**Validación.** Instancia propia en :5394, con una copia de la base sintética con datos (156 proveedores, órdenes en todos los estados, facturas, notas de crédito y anticipos).

- **Pruebas versionadas:**
  - .NET focalizado: Proveedor, Cuentas por pagar, Órdenes, Tesorería, Ayuda, Planillas, contratos y mutantes (inventario regenerado: 14 POST suman `returnUrl`);
  - harness `e2e-js` completo, gate en verde;
  - E2E `cuentas-por-pagar-flujo` y `cuentas-por-pagar-atras-reenviar`: 9 de 9;
  - 9 recorridos de ayuda, a 1366 y a 390.
- **QA en navegador:** 18 pantallas a 390, 768, 1366 y 1920 y con el ancho de un zoom de 200 %, sin desplazamiento lateral ni errores de consola. Con clics, a 1366 y a 390: los menús de la fila, la búsqueda en vivo y su vuelta, el alta que abre la ficha, la baja que vuelve al listado buscado, el cambio de estado de una orden desde la fila y desde la ficha, «Cancelar» y «Volver» del pago y de la cuenta corriente, y el período de Tesorería.
- **La misma cifra:** «Le debés» coincide en la ficha, el listado filtrado, la cuenta corriente, el pago y la antigüedad.

**Observado; queda para su tanda.**

- Anular un comprobante, un pago o un anticipo todavía no lleva la vuelta: después de anular, el detalle pierde «‹ Volver a …».
- «Eliminar» de una orden se ofrece en un borrador con cheques, que el servidor rechaza: va con la tanda técnica (B-2).
- La vuelta puede anidarse en la dirección (un detalle que vuelve a otro).
- La columna Proveedor del listado de Cuentas por pagar se parte con nombres largos.

**Revisión independiente:** sin hallazgos medios ni altos. Dos bajos, corregidos: la vuelta del formulario modal compara el origen con `new URL()` (una dirección como «/⇥/otro» pasaba el filtro anterior) y los dos métodos nuevos del servicio de proveedores son obligatorios en la interfaz, así ningún doble de prueba los omite.

**Regla reusable:** ninguna nueva para STANDARD. **Aceptación:** el propietario la aceptó el 2027-01-02. **Pendiente:** un lector de pantalla real.

## Proveedores / Rediseño integral — tanda 3 (2027-01-01)

Tanda 3 del plan (`docs/ux-ui/modulos/proveedores/plan.md` §9): pagar. Rama `task/ux-proveedores-t3`, sobre la tanda técnica (`task/prov-tecnica`, que trae el buscador de proveedor), con dos ejecutores en paralelo (el pago y la ventana de Tesorería) sobre piezas comunes hechas antes por el coordinador. Ningún cálculo ni regla de dinero cambia: el servidor sigue validando importes, saldos, idempotencia y permisos. Lo único que cambia del servidor es la respuesta de `Tesoreria/Guardar` al pedido de la ventana.

**Piezas comunes.**

- **El importe en el botón.** `cuenta-por-pagar-imputacion.js` completa `[data-cxp-submit-importe]` con la suma («Registrar pago de $ X», «Usar $ X»), o lo vacía si el importe no se entiende.
- **La última cuenta usada.** `ITesoreriaService.ObtenerUltimoOrigenUsadoAsync(usuario)`: la cuenta del último pago o adelanto de esa persona, solo si sigue activa.
- **`NuevoOrigenDialogoVista`**, el contrato de la ventana «Crear otra cuenta».

**Registrar pago (S-03, S-04, B-7).**

- **Un encabezado para los dos modos** (`_PagoEncabezado`):
  - «Pagar a …» con el CUIT;
  - «Pagar facturas» y «Adelantar dinero» como subpestañas del ERP;
  - «Le debés»;
  - «Tenés $ X a favor», con cada nota de crédito y adelanto en su renglón y su «Usar en facturas», que vuelve al pago.
- **Sin proveedor elegido,** el buscador de proveedor, solo con los activos, y «Continuar». Desde un comprobante, la página toma su proveedor y pone ese comprobante primero.
- **«Cómo pagás»** (`_PagoComoPagas`), común al pago y al adelanto:
  - la cuenta viene elegida solo si hay una activa;
  - con varias, la última que usó esa persona va primera con «(la última que usaste)», pero sin elegir;
  - «Crear otra cuenta»;
  - con Efectivo, «Este pago no sale de la Caja de ventas.» (B-7);
  - «Fecha del pago», con tope en mañana.
- **Qué facturas pagás:** «Marcar las vencidas» y el importe en el botón.
- **Sin cuentas activas:** «Crear una cuenta» es la acción principal y va primero; «Ir a Tesorería» queda como secundaria.

**Usar lo que está a favor (S-10 b).**

- «Aplicar anticipo» y «Aplicar nota de crédito» pasan a una vista común, `_UsarSaldoAFavor`.
- El título dice qué se usa: «Usar el adelanto del … de …» o «Usar la nota de crédito … de …».
- Muestra lo disponible, «En qué facturas lo usás», «Usás $ X» contra lo disponible y el botón «Usar $ X».
- La sugerencia completa las facturas de la más vieja a la más nueva, hasta agotar lo disponible. No sugiere nada si hubo un registro reciente (B-1).
- Al guardar se vuelve al lugar de origen: al pago, con los saldos nuevos, si se llegó desde ahí; si no, a la nota o al adelanto.

**Crear otra cuenta (D10 B).**

- `Tesoreria/_NuevoOrigenDialogo` y `tesoreria-nueva-cuenta.js`, solo con `tesoreria.view` y `tesoreria.configure`.
- La ventana pide nombre, tipo y código. El código se sugiere desde el nombre.
- Guarda con `Tesoreria/Guardar`, con las mismas validaciones y permisos. Al pedido de la ventana responde JSON, y los errores van junto a cada campo y en el resumen.
- La cuenta nueva queda elegida, el foco vuelve al campo y se anuncia. Esc conserva lo escrito.

**Vocabulario.**

- «Adelanto» en lugar de «anticipo» en:
  - el pago;
  - el menú «Más» de la ficha («Adelantar dinero»);
  - el detalle del adelanto («Usar en facturas»);
  - el desglose de «Le debés»;
  - los avisos: «Registraste el adelanto…», «Usaste el adelanto…» y «Usaste la nota de crédito…».
- Los avisos terminan con un solo punto aunque la razón social ya lo traiga (`CuentaPorPagarUiHelper.Frase`).

**Encontrado en la QA y corregido.**

- «Le debés» decía «anticipos» al lado de «Adelanto del …».
- En el adelanto, la barra de abajo bajaba los botones a la izquierda, debajo del texto. Ahora quedan a la derecha, como en el pago.
- El texto del modo adelanto decía «se aplica».
- Los avisos terminaban en «S.A..» con una razón social con punto.
- Sin cuentas, «Ir a Tesorería» quedaba arriba de «Crear una cuenta» y el texto mandaba a Tesorería.

**Medidas (§8), en la instancia de la tanda, a 1366.**

- **Usar un adelanto y pagar la diferencia**, desde «Registrar pago»: 4 clics y 4 pantallas con una sola cuenta activa, o 6 clics con varias (el desplegable de la cuenta suma 2). El plan estimaba 5 clics y 4 pantallas; antes eran 10 clics medidos, más 3 para volver al pago.
- **Pagar con una cuenta que todavía no existe:** 4 clics (5 si se cambia el tipo), 2 pantallas y una ventana, sin perder lo escrito. El plan estimaba 5 clics; antes eran 11 clics y 9 pantallas.

**Validación.** Instancia propia en :5395, con una copia de la base sintética con datos.

- **Pruebas versionadas:**
  - .NET focalizado: Cuentas por pagar, Tesorería, Proveedor, Ayuda, contratos, CSP, landmarks, perfiles por rol y mutantes;
  - pruebas nuevas:
    - `CuentaPorPagarHttpTests.Tanda3` (5): la vuelta al pago con los saldos nuevos, la sugerencia, las dos claves de la página y la última cuenta usada;
    - `TesoreriaGuardarDialogoHttpTests` (18 casos): la respuesta JSON, los permisos y los errores;
    - casos nuevos en `TesoreriaServiceTests`, `CuentaPorPagarServiceTests` y los contratos de Cuentas por pagar y Tesorería;
  - harness `e2e-js` completo, con el gate en verde: `tesoreria-nueva-cuenta.spec.js` (8) es nuevo y `cxp-envios.spec.js` pasa de 30 a 38 casos;
  - E2E `cuentas-por-pagar-flujo` y `cuentas-por-pagar-atras-reenviar` contra la instancia: 9 de 9;
  - los 4 recorridos de ayuda que cambiaron, a 1366 y a 390: los 4 llegan al final.
- **QA en navegador:**
  - 11 pantallas a 390, 768, 1366, 1920 y con el ancho de un zoom de 200 %, sin desplazamiento lateral ni errores de consola. El script marcaba un desborde que es el panel fijo de reportes del layout, fuera de la vista.
  - Flujos reales, 21 pasos a 1366 y 21 a 390:
    - usar una nota de crédito desde el pago y volver con los saldos nuevos;
    - crear una cuenta en la ventana: el foco al abrir, el código sugerido, Esc que conserva lo escrito y devuelve el foco, la cuenta elegida y anunciada, y el código repetido rechazado junto al campo;
    - un pago en efectivo, con su aviso;
    - la última cuenta usada, primera y sin elegir;
    - un adelanto.
  - Sin cuentas activas, desactivadas en la copia y reactivadas después: el estado vacío del pago y del adelanto a 1366 y a 390, el orden del foco, y crear la primera cuenta, que vuelve a la pantalla con ella elegida.

**Observado; queda para su tanda.**

- El detalle del adelanto se titula «Anticipo a …», y la cuenta corriente y Tesorería siguen diciendo «anticipo»: tandas 5 y 7.
- El campo se llama «Origen de los fondos» y la ventana y los botones dicen «cuenta»: se unifican con las cuentas de pago de la tanda 7.
- Siguen pendientes la vuelta en Anular (comprobante, pago y adelanto), en la tanda 5, y la columna Proveedor del listado de Cuentas por pagar con nombres largos, en la 7.

**Revisión independiente:** sin hallazgos críticos, altos ni medios. Uno bajo, corregido: sin cuentas, crear la primera recargaba la página, y si esa página era la respuesta a un pago rechazado, el navegador ofrecía reenviarlo (no se duplicaba: el servidor y la clave lo frenan). Ahora va a la pantalla por GET.

**Regla reusable:** ninguna nueva para STANDARD. **Aceptación:** el propietario la aceptó el 2027-01-02. **Pendiente:** un lector de pantalla real.

## Proveedores / Rediseño integral — tanda técnica (2027-01-01)

Bloque B del plan (`docs/ux-ui/modulos/proveedores/plan.md` §2.3 y §9): B-2, B-4, B-5, B-6 y B-10, más el aviso de B-7 en Tesorería y el buscador de proveedor compartido que usan las tandas 3 a 5 (S-04). Rama `task/prov-tecnica`, en paralelo con la tanda 2 (otra sesión) y después sobre ella. Las reglas que cambian son las que el propietario aprobó en el plan; ningún cálculo cambia.

**Órdenes de compra.**

- **B-5, el número al guardar.** El alta ya no pide número: la pantalla dice «El número se asigna al guardar.» y el servicio lo asigna dentro de la transacción, con el mismo formato, un candado de numeración (`sp_getapplock`) y la secuencia ordenada por número, no como texto. El año sale de la fecha comercial (B-10). La edición muestra el número. Con dos altas a la vez, la segunda espera y toma el número siguiente (escenario SqlServer `[OC-NUM-01]`).
- **B-2, eliminar.** Solo en Borrador, también en el servidor, y no con facturas o notas del proveedor vigentes: el mensaje dice qué hacer («Anulalas primero o, si no corresponde anularlas, cancelá la orden»). Con una factura en vuelo, la eliminación espera el candado del proveedor y se rechaza (`[OC-DEL-01]`).
- **B-10, la versión en el cambio de estado.** Los formularios de la ficha y de la fila mandan `rowVersion`; si otra persona cambió la orden, el aviso lo dice. Una línea con el id de otra orden se rechaza al editar.

**Cuentas por pagar y Tesorería.**

- **B-4.** Facturas, pagos y anticipos con fecha hasta mañana, en el servicio y en el campo de la fecha de emisión.
- **B-7 (B-10 en el plan).** Editar un origen de fondos que ya se usó avisa que cambiar su nombre o su tipo cambia cómo se ven esos pagos, y sugiere crear uno nuevo.

**Proveedores.**

- **B-6, los cheques heredados.** Sin pantalla de cheques, un cheque emitido viejo bloqueaba para siempre la baja del proveedor. La ficha muestra «Cheques del sistema anterior» solo si hay cheques vigentes y la persona tiene `cheques.cancel`: un motivo obligatorio, «Anular los cheques» y la confirmación «No se puede deshacer». Se anulan de una vez los que no respaldan un pago o un anticipo vigente, con el motivo en cada cheque y un evento de auditoría por cheque; los que respaldan un pago quedan, y el aviso los nombra. Después, la baja procede.
- **B-10, la baja.** Se rechaza también con reclamos al proveedor sin resolver, y deja un evento de auditoría.
- **S-04, el buscador de proveedor (pieza compartida).** `Shared/_BuscadorProveedor` y `proveedor-buscador.js` reemplazarán al desplegable con todos en la orden, el comprobante, el pago y el adelanto. Busca por nombre, contacto y CUIT con o sin guiones (`GET /api/proveedores/buscar`, con el permiso de ver cualquiera de esas pantallas), marca los inactivos o los deja afuera y pone primero a los que tienen el producto. La lista, el teclado y la espera salen de `localidad-buscador.js` a un motor común (`erp-sugerencias.js`); el buscador de localidad queda encima sin cambiar su comportamiento.

**Encontrado después de la QA y corregido.**

- **El alta con el número vacío no se guardaba.** `Numero` es un texto no anulable y el enlace de datos lo daba por obligatorio, aunque ya no tuviera `[Required]`. La QA de la tanda miró la pantalla pero no guardó una orden, y las pruebas HTTP mandaban un número. Lo encontró el ejecutor del formulario de la tanda 4. `Numero` ya no se valida en el formulario: lo pone el servicio. Prueba nueva en `ComprasStockCamposValidacionHttpTests`, que falla sin el cambio.
- **El buscador de proveedor nunca mostraba los inactivos.** Razor escribe un atributo `data-*` aunque su valor sea null, así que «solo activos» quedaba siempre puesto. Lo encontró la prueba HTTP del comprobante de la tanda 5. Ahora el atributo va con «true» o «false».
- **`PerfilesPorRolQaHttpTests` no sabía que `/api/proveedores/buscar` revisa su permiso por dentro** («cualquiera de los tres»). Ahora figura en `PantallasConControlInterno`, con la misma lista del controlador.

**Pieza compartida corregida.** La confirmación declarativa se abría antes que el resumen de errores en un formulario con `data-erp-errores`, porque ese resumen apaga la validación del navegador. Ahora `csp-actions.js` revisa el formulario primero: si falta un dato, el resumen lo muestra; completo, pregunta y envía una vez.

**Validación.** Instancia propia en :5384 con la base sintética con datos; los cheques se sembraron en esa base.

- **Pruebas versionadas:**
  - .NET focalizado: Proveedor, Órdenes, Cuentas por pagar, Tesorería, Cheques, Planillas, Ayuda, contratos y mutantes (inventario regenerado con el POST nuevo);
  - pruebas nuevas: `ChequeServiceAnularHeredadosTests`, `ProveedorAnularChequesHeredadosHttpTests`, `ProveedoresApiBuscarHttpTests`, los casos nuevos de `ProveedorBajaConSaldoCxpTests` y `CuentaPorPagarServiceTests`, y las partes `.Numeracion` e `.Integridad` de `OrdenCompraServiceTests`;
  - `OrdenCompraIntegridadSqlServerTests` en LocalDB y, por nombre, en el paso H3-Q1 de `fin-dev-sqlserver.yml`;
  - harness `e2e-js` completo (680), gate en verde; nuevos `proveedor-buscador.spec.js` (5) y un caso de `confirmaciones-declarativas.spec.js`.
- **QA en navegador, a 390 y 1366:**
  - el alta y la edición de la orden, con el número;
  - el aviso de Tesorería;
  - el tope de la fecha del comprobante;
  - el bloque de cheques: sin motivo, el resumen sin enviar; con motivo, la confirmación y el resultado «Anulaste 2 cheques…»; el bloque desaparece;
  - sin desplazamiento lateral, controles de 44 px y consola limpia, salvo el aviso de SignalR al salir de la página mientras se conectaba (no es de esta tanda).

**Ayuda.** La guía «Cargar y consultar un proveedor» suma los reclamos a lo que impide eliminar y cómo anular los cheques del sistema anterior, con el recorrido nuevo `proveedores-anular-cheques`, que termina en el botón sin tocarlo. Runner a 1366 y a 390: con un proveedor con cheques vigentes llega al final (y `proveedores-eliminar` también); con uno sin cheques avisa qué falta. Su requisito no ofrece otro recorrido: los cheques del sistema anterior no se cargan en ninguna pantalla.

**Regla reusable:** ninguna nueva para STANDARD. **Aceptación:** el propietario la aceptó el 2027-01-02. **Pendiente:** un lector de pantalla real.

## Proveedores / Rediseño integral — tanda 6 (2027-01-01)

Tanda 6 del plan (`docs/ux-ui/modulos/proveedores/plan.md` §9): el proveedor. Rama `task/ux-proveedores-t6`, sobre la tanda 3. Sin cambios de reglas, permisos, cálculos ni migraciones.

- **Listado (S-15).** Columnas «Le debés» (con lo vencido) y «Órdenes abiertas», con su permiso; se retira «Qué le compramos». Filtros rápidos «Con deuda vencida» y «Con órdenes esperando», que Exportar respeta (`ProveedorFiltrosRapidos`). Busca también por contacto y teléfono. El «Más» de la fila: Nueva orden, Registrar pago, Editar datos, Desactivar o Reactivar y, sin historia, Eliminar.
- **Ficha (S-01).** Contacto en el encabezado; cifras Le debés, Vencido y Órdenes abiertas en las tres pestañas, sin lecturas sin permiso; una acción principal por pestaña; «Pendiente con este proveedor»; «Agregar productos»; «Dirección y notas» plegado; los avisos de Calidad de datos abren la edición en su sección.
- **Paneles.** Alta y edición en `<dialog>`, con contacto, teléfono y email a la vista. `modal-form-base.js` acepta `<dialog>`; el camino de Clientes no cambia.
- **Servidor.** Dos lecturas en lote; `EF.Parameter` para los ids de los filtros rápidos; los avisos con la razón social terminan en un solo punto.
- **Validación.** Pruebas focalizadas y de arquitectura; harness `e2e-js` 716 de 716; `cliente-wizard-nuevo` 78 de 78 (una supone que no hay condición de IVA por defecto y falla igual contra `main` si la hay); QA en navegador a 390, 768, 1366, 1920 y zoom 200 % sin desbordes ni errores de consola; roles Gerente, Contador, Repositor y Vendedor (los dos últimos, «Sin permiso»); 14 recorridos de ayuda a 1366 y 390; filtros rápidos sobre SQL Server.
- **Sin validar:** lector de pantalla real. **Aceptación:** el propietario la aceptó el 2027-01-02.

## Proveedores / Rediseño integral — tandas 4 y 5 (2027-01-01)

Tandas 4 (la orden de compra) y 5 (el hilo de la compra y el comprobante) del plan (`docs/ux-ui/modulos/proveedores/plan.md` §9). Rama `task/ux-proveedores-t45`, sobre la tanda técnica. Tres ejecutores en paralelo, cada uno en su worktree:

- el formulario de la orden;
- la ficha, el listado y la recepción;
- el comprobante.

Se integraron en una sola PR porque la 5 une la orden con la factura. Decisiones aplicadas: A-2 (recibir desde Enviada), A-4 (el costo de compra según el permiso) y el aviso de B-3. La única regla que cambia es la de A-2. Ningún cálculo cambia.

**La orden de compra (tanda 4).**

- **S-07, armarla sin dejar la pantalla.**
  - El proveedor se elige con el buscador común (`_BuscadorProveedor`). Muestra solo los activos y pone primero a los que tienen el producto. Con el proveedor fijo desde su ficha, «Elegir otro proveedor» muestra el buscador en el lugar.
  - Los productos van arriba. La cantidad y el precio se corrigen en la línea.
  - Cambiar de proveedor conserva las líneas y marca las que no son suyas. Con `proveedores.update`, «Agregarlo a sus productos» las asocia sin salir de la orden. Lo hace el POST nuevo `OrdenCompra/AsociarProducto`, idempotente, que restaura una baja lógica.
  - Descuento y Observaciones van plegados. «Ya se la mandé al proveedor» queda al final, fuera de la barra fija: en el teléfono la casilla tapaba las líneas.
- **OC-14, los errores.** El resumen común también se arma en el navegador: la fecha, las líneas y la falta de productos. El del servidor avisa el proveedor y los productos en el mismo envío, en el orden del formulario, y cada error lleva a su campo.
- **A-4, el costo de compra.** El formulario y la ficha lo muestran solo con `productos.update` o `ordenescompra.create` (`OrdenCompraFormularioPermisos`). Sin ese permiso, el precio se escribe a mano y la ficha no muestra importes. El servidor no los manda.
- **S-06 y A-2, la ficha.**
  - Muestra el recorrido Pedida · Mercadería · Factura · Pago, con `aria-current="step"` y el estado en palabras, y una acción principal por paso: «Mandar al proveedor», «Recibir mercadería», «Cargar la factura» o «Pagar $ …».
  - «Marcar como confirmada» y «Marcar en tránsito» van en «Más». «Cancelar la orden» está a la vista.
  - La mercadería se recibe desde Enviada, Confirmada o En tránsito (`OrdenCompraTransiciones`, `RecepcionarAsync`). Una recepción en parte deja la orden En tránsito. El cambio de estado sigue sin poder pasarla a Recibida: solo la recepción lo hace, con su permiso.
  - Al recibir, el aviso dice cuántas unidades entraron al stock y ofrece «¿Ya tenés la factura? Cargala».
  - Sin cuentas por pagar, el paso dice «Lo carga Administración».
  - OC-15: la «Fecha de recepción» aparece cuando llega todo.
  - OC-19: la orden impresa lleva el CUIT y la dirección del proveedor.
- **El listado.** Tiene el filtro rápido «Para facturar» con su cantidad y «Cargar factura» en la fila. El buscador de proveedor está en «Más filtros».

**El comprobante (tanda 5).**

- **A-1 y S-10(a), sin el paso del proveedor.** El proveedor se elige en el mismo formulario, con el buscador común. La dirección vieja de ese paso lleva al formulario.
  - Los datos siguen el orden del papel: tipo, número, fecha y vencimiento con «Contado», «A 30 días» y «A 60 días». Después, el neto y el IVA, y el total se suma solo.
  - La nota de crédito no pide vencimiento ni orden.
- **B-3, el aviso de factura repetida.** Al escribir el número, avisa con «Ver» si ya hay un comprobante del proveedor con los mismos dígitos. No frena la carga: la unicidad por texto no cambia (`GET ComprobantesParecidos`, con `createinvoice`).
- **S-05, la factura de una orden.**
  - La pantalla se titula «Cargar factura de …», con el CUIT, y «Volver» lleva a la orden.
  - Un panel muestra el total, el IVA y lo recibido, que calcula el servidor. Ofrece «Usar los importes de la orden» y compara con la factura.
  - Se puede elegir otra orden del proveedor sin factura (`GET OrdenesDelProveedor`).
- **Después de registrar.**
  - La factura de una orden vuelve a la orden.
  - Una nota de crédito, si el proveedor tiene facturas con saldo, va a «Usar en facturas», y desde ahí vuelve al lugar de partida.
  - Lo demás va al detalle.
- **S-10(c), el detalle.**
  - Las acciones van arriba: «Pagar» o «Usar en facturas», y «Más».
  - Las secciones vacías no se muestran.
  - Cada pago se nombra «Pago n.º 12 del 31/12/2026», con su enlace, y el proveedor lleva a su ficha.
- Los avisos ya no repiten el punto después de «S.A.» o «S.R.L.». Los dos controladores usan `CuentaPorPagarUiHelper.Frase`, de la tanda 3.
- **«Anular», la vuelta y el resumen de errores** (lo que la tanda 2 dejó para la 3 y la 5, hecho acá después de la 3, porque comparte la pieza). Aplica al comprobante, al pago, al anticipo y a las aplicaciones:
  - `_CxpAnular` manda oculta la vuelta de la ficha, ya validada como local;
  - después de anular, la persona se queda en la ficha y la ficha conserva su «‹ Volver a …»;
  - una vuelta externa se descarta;
  - sin motivo aparece el resumen común (`data-erp-errores`), y sin JavaScript el navegador frena el envío igual;
  - prueba `CuentaPorPagarHttpTests.Anular_ElComprobanteYElPago_ConservanLaVueltaAlLugar_YUnaVueltaExternaSeDescarta`.

**Encontrado en la integración y corregido.**

- El desplegable marcaba «(inactivo)» al proveedor inactivo de una orden ya hecha, y con el buscador eso se perdía. Ahora lo dice la ayuda del campo, y `ListadosEstadoActividadHttpTests` revisa el buscador.
- La lectura de comprobantes de la orden usa `SaldoPendiente` de un comprobante del proveedor, no de un crédito. Entra en `LectoresDeDeudaEnDolares` como «no aplica», igual que `CuentaPorPagarService`.
- El rótulo «Registrar factura» de la guía pasó a «Cargar la factura».
- `cuentas-por-pagar-atras-reenviar.spec.js` acepta la llegada de la nota de crédito a «Usar en facturas».
- El paso H3-Q1 de `fin-dev-sqlserver.yml` nombra `[OC-REC-03]`.
- **El botón flotante de incidencias tapaba la esquina de la acción de la barra fija** (pieza compartida, anterior a estas tandas). Pasaba a más de 1840 px cuando la barra queda al pie, por ejemplo con «Registrar comprobante» a 1920. En main, :18787, se midió lo mismo: 16 px encima del botón. `erp-legible.css` suponía que en esos anchos el flotante no llegaba, pero el contenido ocupa el ancho de la ventana. Ahora la barra le deja su lugar desde 1400 px, en todos los anchos. Configuración conserva su excepción en `configuracion-general.css`.

**Medidas (§8), en la base de QA.**

- **Armar una orden con tres productos:**
  - clics: 12, igual que antes;
  - desplazamientos: 0 (antes, 1);
  - a 1366, el buscador de productos sube de y=751 a y=442 y «Agregar producto» de y=807 a y=498: los dos quedan en la primera pantalla.
- **Cargar la factura de una orden recibida:** 3 clics, 3 pantallas, un campo (el número) y una decisión, sin desplazar.
- **Nota de crédito con facturas con saldo:** 6 clics, 4 pantallas y 4 campos, terminando en «Usar en facturas».
- **Sin medir:** la orden con un producto no asociado (la meta del plan es 7 clics y 3 pantallas) y el ciclo completo de una compra. La medida de antes del ciclo era compuesta y no se repitió entera.

**Validación.** Instancias propias: una por ejecutor, y la de la integración en :5384, con la base sintética `TheBury_prov45_Preview`.

- **Pruebas versionadas:**
  - .NET focalizado: órdenes, Cuentas por pagar, Proveedores, Ayuda, contratos, arquitectura y mutantes. El inventario se regeneró con el POST nuevo;
  - `[OC-REC-03]` contra SQL Server;
  - harness `e2e-js` completo: 692 de 692, gate en verde;
  - `ordencompra-ui2.spec.js` pasa a 20 casos y `cxp-envios.spec.js` a 35.
- **QA de los ejecutores:**
  - anchos 390, 768, 1366 y 1920, y zoom al 150 y al 200 %;
  - teclado;
  - el cambio de proveedor con «Agregarlo a sus productos»;
  - la ficha en cada estado con y sin el permiso del costo (Contador y otros roles);
  - la impresión A4;
  - 320 px sin desplazamiento lateral;
  - axe sin hallazgos.
- **QA de la integración a 1366, de punta a punta:**
  1. armar una orden ya mandada;
  2. recibir todo: «Recibiste la mercadería… entraron 3 unidades al stock y ya llegó todo» y «¿Ya tenés la factura? Cargala»;
  3. cargar la factura con «Usar los importes de la orden»;
  4. volver a la orden: «Registraste la factura … de Distribuidora Ejemplo S.A.», sin doble punto, y «Pagar $ 1.950.000,00» como acción;
  5. el filtro «Para facturar» ya no la muestra;
  6. la nota de crédito sigue en «Usar en facturas»;
  7. el detalle de la factura tiene «Pagar» arriba.

  Además, cinco pantallas a 390 y a 1366 sin desplazamiento lateral y con la consola limpia.
- **Recorridos, runner a 1366 y a 390:**
  - con datos, los 10 de la orden y del comprobante llegan al final;
  - con la lista vacía, los 9 que parten de una orden o de un comprobante avisan qué falta, y `orden-de-compra` llega al final.

**Observado y fuera del alcance.** El Total del listado de órdenes y «Total en órdenes» de la ficha del proveedor se muestran sin el permiso del costo. A-4 nombra el formulario y la ficha de la orden, y la ficha del proveedor es de la tanda 6.

**Ayuda.**

- Se adaptaron las guías «Hacer una orden», «Recibir la mercadería», «Registrar la factura del proveedor» y «Anticipos y notas de crédito», y la de pagos.
- El recorrido nuevo es `compras-cargar-factura`, que termina en el botón.
- Los pasos de los recorridos de Compras y del comprobante usan los rótulos nuevos.
- Se regeneró la captura `proveedores/orden-de-compra/listado`.
- `cobertura.md` tiene una fila nueva y `lista-de-tareas.md` tacha 271 de 305.

**Regla reusable:** ninguna nueva para STANDARD. **Aceptación:** el propietario las aceptó el 2027-01-02. **Pendientes:** un lector de pantalla real y las dos medidas sin repetir.

## Proveedores / Rediseño integral — tanda 7 (2027-01-02)

Tanda 7 del plan (`docs/ux-ui/modulos/proveedores/plan.md` §9): Facturas y pagos, y la cuenta corriente (S-09, S-12, P-22, P-28, CXP-01 a 05, 14, 20 y 21, TES-01 a 07). Rama `task/ux-proveedores-t7`, sobre las tandas 4 y 5 (#493) y la 6 (#494). Primero lo común, del coordinador (C0), y después tres ejecutores en paralelo, cada uno en su worktree: Pagos hechos, Facturas con Por proveedor, y la cuenta corriente con la orden de pago. Ningún cálculo ni regla cambia: la deuda, los saldos y lo que está a favor salen de las mismas lecturas.

**Lo común (C0).**

- La pestaña «Cuentas por pagar» se llama «Facturas y pagos» y la de «Tesorería» se va. Sus vistas son Facturas (`CuentaPorPagar/Index`, `cuentasporpagar.view`), Pagos hechos (`Tesoreria/Index`, `tesoreria.view`) y Por proveedor (`CuentaPorPagar/Antiguedad`). La pestaña se ve con cualquiera de los dos permisos y cada vista pide el suyo (`NavegacionModulos`, `_FacturasYPagosPestanas`).
- Pagos y adelantos se nombran con su número en todo el módulo: «Pago n.º 12» y «Adelanto n.º 4» (`CuentaPorPagarUiHelper.NumeroPago` y `NumeroAdelanto`).
- La cuenta corriente, el pago y el adelanto pasan a archivos propios (`*.CuentaCorriente.cs` del controller, el servicio, su interfaz y los ViewModels), sin reescribir el código.
- «Volver a Facturas», «Volver a Por proveedor» y «Volver a Pagos hechos» (`VueltaAlLugar`).

**Facturas y Por proveedor (E2).**

- Facturas busca por número o proveedor. «Por pagar» y «Vencidas» dicen cuántas hay; «Pagadas» y «Todas», no. Ordena por vencimiento, con «Notas de crédito sin usar» en «Más filtros». El proveedor abre su ficha y cada fila tiene «Más»; «Adelantar dinero» está en el «Más» de la barra.
- Por proveedor es una vista de la pestaña, ya no un botón: tramos por vencimiento y «A favor sin usar» en su columna, de la misma lectura que «Le debés» (`LeerAFavorSinUsarAsync`, con la regla de `ArmarDeuda` de la tanda 6).

**Pagos hechos (E1).**

- El período a la vista («Este mes», «Mes pasado», Desde y Hasta), lo que salió en total y por cuenta (un botón por cuenta que filtra la lista) y la lista de pagos y adelantos con búsqueda en vivo (`_PagosHechosResultados`, `ListarPagosHechosAsync`). Los anulados se ven marcados y no suman.
- Las cuentas de pago viven en la ventana «Cuentas de pago» del «Más» (`_NuevoOrigenDialogo` con `EnLaLista`, `Nueva()` y `Editar()`). `Tesoreria/Crear` y `Editar/{id}` redirigen a `?cuentas=nueva|editar&id=`, que abre la ventana; `Form_tw` se borra. Un rechazo reabre la ventana con lo escrito y el error junto al campo.

**La cuenta corriente y la orden de pago (E3).**

- La cuenta corriente entra en los «Últimos 3 meses», con «Este año», «Todo» y Desde y Hasta. La primera fila es el saldo anterior. Con más de 50 movimientos va por páginas y entra en la última; «Ver todo el período en una página» la junta para imprimir. «A favor sin usar» muestra siempre los adelantos y notas con saldo, elija el período que elija.
- «Imprimir estado de cuenta» y, en cada pago, «Imprimir orden de pago» (`data-action="print"`, `cuentaporpagar-cuenta.css`): el proveedor con su CUIT y su dirección y, en la orden, lugar para las firmas.
- Recorridos nuevos: `proveedores-imprimir-estado-cuenta` y `proveedores-imprimir-orden-pago`.

**Lo del coordinador al integrar.**

- «Cuenta de pago» y «adelanto» en todo lo que ve la persona: el aviso sin cuentas de Pagar y Adelantar dinero («No hay cuentas de pago activas.», «Ir a las cuentas de pago»), los mensajes del servicio («Elegí la cuenta de donde sale el pago», «El adelanto no existe», «un adelanto solo se usa en facturas…»), el aviso de anular y la pantalla de usar el saldo. Los registros de auditoría no cambian.
- El adelanto se nombra con su número también donde la tanda 6 lo nombraba por la fecha: «Pendiente con este proveedor» de la ficha, «Tenés … a favor» del pago y «Usar el adelanto n.º X del …».
- En la cifra «Vencido» del encabezado, «Antigüedad de deuda» pasa a «Ver por antigüedad» (abre Por proveedor con el proveedor elegido).
- Se quitan los ViewModels que quedaron sin uso (`TesoreriaIndexViewModel`, `OrigenFondosFormViewModel`, `EstadoCuentaViewModel.Pagos` y `Anticipos`).
- El merge de main (#493 y #494) deja `ObtenerDeudaAsync` como en la tanda 6 (`ArmarDeuda`); la lectura de lo que está a favor de E2 queda para Por proveedor, con la misma regla.
- Recorrido `proveedores-deuda`: a 390 sin datos el globo quedaba debajo del panel «Más filtros», que es un `popover` en la capa superior. Driver.js solo sube el globo a la capa superior dentro de un `<dialog>`. «Más filtros» pasa a ser un paso para mirar, como en Clientes.
- No se agregó «Imprimir estado de cuenta» al «Más» del encabezado: está junto al período, que decide qué se imprime, y repetirlo en dos lugares no suma.

**Validación.**

- **Build y pruebas .NET** de lo tocado, filtradas por clase: Ayuda, CuentaPorPagar, Tesoreria, ProveedorFicha, ProveedorCifras, ProveedorDetails, Cheque, CreditosDolarizados y Navegacion (686 pasan, ninguna falla). Tras el merge de main, un filtro más amplio: 1752 pasan. El inventario de acciones mutantes no cambia.
- **Harness `e2e-js`** completo: 732 de 732 (`tesoreria-nueva-cuenta.spec.js` pasa de 10 a 14 en `expected-tests.json`).
- **E2E** de Cuentas por pagar (`cuentas-por-pagar-flujo` y `cuentas-por-pagar-atras-reenviar`) contra una instancia con datos: 9 de 9.
- **QA visual**, en dos instancias propias (con datos: una copia de la base de la QA de las tandas 4 y 5; y una base nueva sin datos):
  - 15 pantallas a 390, 768, 1366 y 1920, y con zoom de 200 % (683×384): 75 capturas, sin errores de consola, sin desborde horizontal y sin respuestas que no sean 200;
  - la impresión del estado de cuenta y de la orden de pago, en PDF y en la vista previa;
  - los estados sin datos: sin cuentas de pago (Pagar y Adelantar dinero), sin pagos en el período y un proveedor sin movimientos.
- **axe** (WCAG 2.2 AA), 11 pantallas y la ventana «Cuentas de pago», a 390 y a 1366: sin violaciones.
- **Recorridos**: los 34 de Proveedores, a 1366 y a 390.
  - Con datos, 33 llegan al final. `proveedores-anular-cheques` avisa qué falta: la base no tenía cheques del sistema anterior; llegó al final en la tanda técnica.
  - Sin datos, 6 llegan al final y 28 avisan qué falta, con su requisito.
- Capturas en `D:\tmp\ux-proveedores-2\capturas\t7\` (no versionadas).

**Revisión propia antes de integrar** (dos revisores: C# y Razor/JS). Sin hallazgos críticos, altos ni medios en C#; uno medio y cuatro bajos en Razor/JS. Se corrigieron todos:

- **Pagos hechos sigue el diagnóstico**: la lista de pagos y adelantos, la búsqueda y el filtro por cuenta piden además `cuentasporpagar.view` (S-09: «son datos de Cuentas por pagar»). Sin ese permiso se ve lo que salió y lo de cada cuenta, para leer, con un aviso en lugar de la lista; la búsqueda y la cuenta de la dirección se ignoran. «Registrar pago» pide ver y pagar, como `CuentaPorPagar/Pagar`.
- **La búsqueda en vivo** deja lo buscado en el período, cada cuenta y las vueltas de «Cuentas de pago» (`[data-tes-busqueda]`, `cuenta-por-pagar-listado.js`). Sin resultados, la cuenta elegida conserva su nombre.
- **«Cancelar» después de un rechazo** al editar una cuenta vuelve a lo guardado, no a lo rechazado (`data-tes-guardado`).
- **El foco**: «Cuentas de pago» abierta al cargar lo devuelve a «Más» al cerrarse (`data-dialogo-volver`, `shared-ui.js`).
- **Estado de cuenta**: una anulación hecha el 31/12 a las 22 quedaba en el 01/01 (el día UTC) y fuera del período. Ahora cuenta en el día comercial.
- Validación de las correcciones: 1295 pruebas .NET de lo tocado (ninguna falla; la nueva del día de la anulación falla sin la corrección), el harness completo (735 de 735), los 5 recorridos de Tesorería a 1366 y a 390, y la QA visual de Pagos hechos con y sin el detalle a 390 y a 1366, con axe sin violaciones (`capturas\t7-revision\`). Sin el detalle se probó con Gerente y `tesoreria.view` agregado solo en la base de QA, y se quitó después.

**Quedan.**

- Un lector de pantalla real. El propietario aceptó la tanda el 2027-01-02.
- Con muchas facturas con saldo (el proveedor de prueba tiene 96), «Comprobantes con saldo» deja los movimientos muy abajo en la cuenta corriente. No es de esta tanda: el propietario aceptó la tanda sin pedir cambiarlo, así que queda anotado.
- En «Adelantar dinero», el título sigue diciendo «Pagar a …» (de la tanda 3).
- La purga (P-47, P-49) viene después, en su propia tanda.

## Proveedores / Rediseño integral — purga (2027-01-02)

Rama `task/ux-proveedores-purga`, sobre la tanda 7 (#495). Método `purga-segura`: inventario sobre main 65e207de y verificado de nuevo sobre la tanda 7 (`D:\tmp\ux-proveedores-2\fichas\PURGA-inventario.md`, no versionado). Nada cambia lo que ve la persona.

**Lo que se retiró o se unificó.**

- **Código muerto del formulario de la orden** (`ordencompra-form.js`): el respaldo `window.__productosDisponibles`, que nada define, y los respaldos PascalCase (`?.Id`, `?.Nombre` y otros) de los datos de productos, proveedores y líneas. La vista los serializa en camelCase (`Create_tw.cshtml:8`), y las fixtures del harness también.
- **La clase clara del hover** de la opción del buscador de productos (`hover:bg-slate-100`): `<html class="dark">` es fijo y la variante oscura, que va después en el CSS compilado con la misma especificidad, siempre ganaba.
- **Una sola confirmación de los cambios de estado** (D3 de P-47): la ficha de la orden usaba su propio diálogo (`data-oc-estado`, `-accion` y `-aviso` en `ordencompra-details.js`), con un respaldo para un selector de estado que ya no existe (H-06). Ahora usa `data-confirm-*` de `csp-actions.js`, como la fila del listado, con el mismo título, rótulo, tono y mensaje. `ordencompra-doble-envio.spec.js` lo prueba con el Razor real.
- **El CUIT y la dirección para imprimir**, en un helper (`Helpers/ProveedorParaImprimir.cs`). Antes, la orden de compra y el estado de cuenta con la orden de pago tenían cada uno su copia.
- **Los rótulos de la fila de la orden** («Recibir mercadería», «Cargar factura» y «Pagar») salen de `OrdenCompraAccionesUi`, como los de la ficha. `TextoEnFila` ya no existe solo para una prueba.

**Lo que queda, con motivo.**

- `!important` de `ordencompra-module.css`: ganan a la tabla en tarjetas común (`erp-table-cards.css:123,128`) o son el patrón `[hidden]`.
- `rose-*` y `slate-900`: ya son tokens de la paleta por el puente de `palette.css`.
- `.prov-summary` (D1): `modal-form-base.js` es compartido con Clientes, cuyo rediseño está en pausa.
- Los GET `Proveedor/Create`, `Edit` y `Delete`, que redirigen al listado: mantienen vivos enlaces y marcadores viejos. Retirarlos es retirar rutas.
- El buscador de productos sin `erp-sugerencias` (D6), la miga de pan y el paginador (D4 y D5): cambian el comportamiento o son transversales.
- Sin vistas, JS, clases CSS ni miembros de helpers sin uso en el módulo, incluido lo nuevo de la tanda 7.

**Validación.** Build, 1643 pruebas .NET de lo tocado (OrdenCompra, CuentaPorPagar, Proveedor, Ayuda, UiContract, CspHandlers, Frontend, Architecture y Codificacion; ninguna falla), la prueba nueva del helper, el inventario de acciones mutantes igual, y el harness `e2e-js` completo (735 de 735).

## Transversal / «‹ Volver a …» en todas las pantallas — tanda 0 (2027-01-02)

Pedido del propietario (2027-01-02): «en todas o casi todas las páginas falta el botón volver atrás: ponelo y fijate que esté bien ubicado». Había unas 35 pantallas sin ninguno. Donde existía, estaba hecho a mano de seis formas distintas, la mayoría un enlace gris chico, y en Proveedores, Órdenes y Cuentas por pagar era la primera acción de la derecha. Rama `task/volver`, con tres ejecutores por carpetas. Se consultó Modern Web Guidance (accesibilidad, migas, navegación).

**Decisiones del propietario.**
- P1: arriba a la izquierda, en su propio renglón y primero en la pantalla, antes del título.
- P2: en las pantallas principales (menú, pestañas y secciones de Configuración), solo si se llegó desde otra pantalla.

**Lo común** (STANDARD §4 y §15 bis; fila de `Shared/_Volver` en el catálogo).
- `Shared/_Volver` es la única forma de dibujarlo: un `<a href>` real con contorno, 16 px y 40 px de alto (44 en táctil). Nunca `history.back()`, que después de guardar vuelve al formulario vacío.
- El destino lo resuelve `Url.Resolver` (`Helpers/VueltaAlLugar.cs`), en este orden:
  1. `ViewData["Volver"]`;
  2. el `returnUrl` local, con el nombre del destino (también por pestaña: «Volver a Usuarios», «Volver a Alertas»);
  3. nada, en una pantalla principal;
  4. la pestaña madre que el usuario puede ver (`NavegacionModulos.Madre`, `NavegacionConfiguracion.Madre`).
- Quién lo dibuja:
  - Configuración lo dibuja en `_EncabezadoConfiguracion` y Mercado Libre en su layout, los dos arriba de sus pestañas.
  - Cuando `_Layout` dibuja la barra del módulo, la vista se lo delega y va arriba de la barra.
  - `_VolverConfiguracion` se retiró.
- Al imprimir no se ve.
- `VolverEnTodasLasPantallasTests` exige que cada vista completa lo dibuje una sola vez, antes del título, y que no quede ningún `arrow_back` de vuelta hecho a mano.

**Migración.**
- 126 vistas: se quitó el «Volver» a mano, se conservó el destino de cada una en `ViewData["Volver"]` (p. ej. «Volver a Por entregar», «Volver al turno», la vuelta S-11 de Proveedores) y se agregó donde faltaba.
- Los textos que nombran una pestaña van con su nombre («Volver a Clientes», «Volver a Cajas»).
- El listado de Clientes pasa `returnUrl` a la ficha para volver con la búsqueda.
- La confirmación de salida del alta de una orden también pregunta al tocar el «Volver» de arriba (`ordencompra-form.js`).

**QA en navegador** (previsualización temporal, copia de la base de la instancia de pruebas, 390, 768, 1366 y 1920). Se recorrieron:
- pantallas principales con y sin vuelta, y una vuelta externa, que se ignora;
- altas y formularios, fichas abiertas desde su listado y pantallas secundarias.

Resultados:
- Mismo alto, misma letra y la misma alineación con el contenido en todas.
- Sin scroll horizontal y sin errores de consola.
- Destinos que abren sin error.
- Después de guardar, la vuelta no lleva al formulario.
- Con teclado: foco de 3 px, y Enter vuelve a la lista con la búsqueda.

Se corrigió durante la QA:
- en Configuración y Mercado Libre iba debajo de las pestañas, a más de 400 px en el teléfono;
- en una principal con vuelta iba debajo de la barra del módulo;
- «Completar venta» sumaba 56 px de scroll por su alto mínimo.

**Queda, con motivo.**
- El espacio debajo de «Volver» es de 16 px en las pantallas de bloque y de 28 a 32 en las que separan sus bloques con `gap`, que se suma al margen. No hay un contenedor común donde unificarlo sin listar módulos.
- En Clientes y Créditos queda 24 px más abajo por el margen superior propio de esas pantallas.
- Las pantallas secundarias de Mercado Libre conservan su miga, que repite el primer destino.
- Falta la aceptación del propietario.

**Validación.**
- Build y 1.477 pruebas .NET de lo tocado, sin fallas; después, 1.308 de layout, navegación, Mercado Libre y Ventas, con la prueba nueva del orden.
- Harness `e2e-js` completo.
- `css:check` y `git diff --check`.
- Recorridos de ayuda de las pantallas donde cambió el lugar, a 1366 y a 390: 30 de 30 llegan al final. Además, uno necesita datos que
  la base no tiene, como antes, y cinco no se los ofrece ninguna guía a este usuario.
- La captura del asistente de venta del manual, regenerada. Las demás que marca `ayuda:capturas:revisar` no cambian a la vista
  (pantallas principales, sin vuelta) y se regeneran con las tandas de listados.

## Transversal / Listados con el formato de Clientes — tanda 1 (2027-01-02)

Pedido del propietario (2027-01-02): «todos los demás index tienen que usar el formato del de Clientes». Plan en cuatro tandas: la 0 fue «Volver» (#497) y esta es la primera de listados. Cubre Ventas, Cotizaciones, Devoluciones y Notas de crédito; Créditos, Cuotas vencidas y Documentación; Cajas, Historial de cierres, Cheques y Documentos emitidos.

**La receta** (STANDARD §6, la de Proveedores y Facturas y pagos):
- las pestañas del módulo dentro de la tarjeta;
- un renglón con la búsqueda (lupa adentro y sin «Buscar», solo donde el servidor ya buscaba), «Más filtros» y la acción principal;
- la búsqueda en vivo con `parcial=true`;
- el conteo siempre a la vista y un «quitar» por filtro;
- la tabla que en el teléfono es tarjeta, con caption;
- los botones a la derecha;
- los enlaces de fila con `returnUrl`.
No se agregaron búsquedas ni lecturas nuevas.

**Por pantalla.**
- Ventas, Cotizaciones y Devoluciones: la receta completa. Las entregas cerradas pasan a una tabla en su sección plegable. El detalle de una venta vuelve al listado con la búsqueda. Notas de crédito: tablas de borde a borde, y «Volver a Notas de crédito» desde lo que abre.
- Créditos: búsqueda en vivo, que devuelve la misma vista. Las pestañas «Cartera» y «En mora» se actualizan con la búsqueda (`credito-index.js`). Sigue agrupado por cliente hasta la decisión S-04 del rediseño de Clientes.
- Cuotas vencidas: el formato de tabla, sin búsqueda, como antes.
- Documentación: «Más filtros», conteo y páginas. Sigue agrupada por cliente, porque así la arma el servicio. Se retiró `#btnLimpiar`.
- Cajas: «Mostrar» (activas, disponibles, en uso, archivadas) va en «Más filtros» y filtra en el navegador. Una sola tabla con tarjetas en lugar de dos listas. «Más» y «Eliminar» aparecen solo con `caja.delete`, también en las archivadas.
- Historial de cierres: los filtros en «Más filtros». La caja elegida ahora cuenta como filtro aplicado y tiene su «quitar»: antes se leía de `ViewBag.CajaId`, que el controlador no envía. Se retiró `caja-historial.js`, que no tenía más uso.
- Cheques: el formato de tabla.
- Documentos emitidos: la receta completa, con `_DocumentosResultados` y la búsqueda en vivo.

**Lo común.** La tabla de borde a borde dentro de una sección plegable (`details.erp-seccion > .erp-listado__region`) pasa a `erp-listado.css`. La usan las entregas cerradas y las notas de crédito anteriores. Las piezas que hoy usa un solo módulo quedan en su CSS y se promueven si las usa otra tanda:
- el «quitar» como botón y el título de la tarjeta en Cajas;
- el conteo sin barra, el pie de tabla y el atenuado mientras busca, en Créditos.

**QA en navegador** (previsualización temporal, 390, 768, 1366 y 1920). Los 11 listados de la tanda más Clientes y Proveedores, como referencia:
- axe en 0, sin scroll horizontal y sin errores de consola;
- «Más filtros» dentro de la pantalla;
- la búsqueda en vivo responde donde existe;
- «Volver»: 30 casos sin problemas (principales con y sin vuelta, y secundarias).
Con datos temporales en la base de la previsualización, restaurados después, se midieron las dos tablas plegables: no se salen de su sección y alinean con el título.

Se corrigió durante la integración:
- la región de la tabla de Cajas, Historial y Cheques repetía el nombre de su sección;
- «Eliminar» de Cajas se mostraba sin el permiso.

**Queda, con motivo.**
- Recorridos de ayuda: «Regenerar» y «Cancelar un documento» no encuentran «Más acciones» porque el crédito que eligen no tiene documentos. Faltan datos, como antes, y ahora llegan un paso más lejos.
- «Reactivar una caja archivada» pide elegir «Archivadas» en «Mostrar», y el ejecutor automático no elige opciones en los pasos para completar. Hecho como lo haría una persona, a 390 y a 1366, llega a «Reactivar» sin que el globo tape nada.
- Créditos y Documentación siguen agrupados por cliente.
- Falta la aceptación del propietario.

**Validación.**
- Build y 1.884 pruebas .NET de las vistas tocadas; una falló (nombres de landmarks) y se corrigió.
- Harness `e2e-js` completo: 735 de 735.
- `css:check` y `git diff --check`.
- Recorridos de las pantallas de la tanda, a 1366 y a 390: 23 de 26 llegan al final en cada ancho.
- Las capturas de Moneda, Proveedores y Órdenes de compra que dejó viejas la tanda 0, regeneradas. Las de Inventario y Seguridad se regeneran con sus tandas.
