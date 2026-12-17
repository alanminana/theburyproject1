# Plan de modernización modular (GLOB-05)

Base: `origin/main` `a4035a64` más la tanda GLOB-05. Complementa [STATUS](./UI-REFACTOR-STATUS.md) (índice; detalle en su [historial](./historial/UI-REFACTOR-STATUS-historial.md)) y [REGISTRY](./UI-COMPONENT-REGISTRY.md); no los reemplaza.
Los defectos "estáticos" salen de leer el código: reproducirlos en la app antes de corregir.

Reglas: no cambiar moneda, cálculos, reglas comerciales ni permisos; pantallas cerradas no se reabren sin motivo; `InvUI.confirmar` no se toca sin necesidad demostrada; Mora espera decisiones del propietario.
Corregido en la tanda GLOB-05: formularios anidados de Mercado Libre > Publicaciones; éxito falso al eliminar y texto mal codificado en Órdenes de compra; escape de comillas en atributos (`TheBury.escapeHtml`). Órdenes de compra y Mercado Libre quedan disponibles cuando esa tanda esté en `main`.

Primera tanda (I-1 a I-3) integrada desde `task/modular1-coord`. Resultado y pendientes: historial de STATUS
("Primera tanda modular"). Las filas y el §3 describen el estado previo a la tanda.

Segunda tanda (Órdenes de compra, Mercado Libre, dólares y `Caja/Cheques`) integrada en `task/ui2-final` (una PR).
Resultado, evaluación independiente y pendientes: historial de STATUS ("Segunda tanda modular"); cierre de validación hecho, los tres
módulos siguen en requiere ajuste. Las filas 22 a 24 describen el estado previo.

Tercera tanda (Crédito, Venta secundaria y Cotización) en `task/t3-coord`: historial de STATUS ("Tercera tanda modular"). Sus filas
describen el estado previo.

Cuarta tanda (Configuración general salvo Contrato, Reportes, Valoración y Usuarios): historial de STATUS ("Cuarta tanda modular" y
"Cierre conjunto"), integrada con la tercera en `task/int-t3-t4`.

## 1. Matriz

Prioridad: P1 mueve dinero o stock con defecto visible; P2 deuda con usuarios reales; P3 cosmética o secundaria; "-" no tocar.
"Paralelo" supone que nadie edita los archivos de §2. C = complejidad.

| Módulo / pantallas | Estado | Dependencias y compartidos | C | Defectos o deuda conocidos | Pri | Escritura | Paralelo / choca con |
|---|---|---|---|---|---|---|---|
| Devolución: `Detalles`, `NotasCredito` | Sin cierre (Index cerrada) | `DevolucionService` (rowVersion), `_EstadoUnidadBadge`, `csp-actions`, `shared-ui` | M: 6 POST, 660 líneas | Estático: ningún POST con `data-prevent-double-submit`; Aprobar y Completar sin confirmación; botones propios en vez de `btn-erp-*` | P1 | `Views/Devolucion/{Detalles,NotasCredito}.cshtml` | Sí. No tocar `_VentaDevolucionModal` ni `devolucion-module.*` (Index) |
| Cuentas por pagar: todo menos `Index` | Sin cierre | `_CxpAlertas`, `_CxpAnular`, `_AyudaCuentasPorPagar`, `CuentaPorPagarUiHelper`, `erp-table-cards`, Tesorería (egresos) | M: 13 vistas | Solo `Crear` y `Anticipar` con guard compartido; imputaciones con guard propio; anulaciones y desimputación sin ninguno; moneda local | P1 | `Views/CuentaPorPagar/*` salvo `Index_tw`; `js/cuenta-por-pagar-imputacion.js` | Sí. `Index_tw` cerrada |
| Documentos de cliente: `Index`, `Details`, `Upload` | Sin cierre | `documento-*.js`, `module-index`, `data-confirm`, `horizontal-scroll-affordance`; enlazada desde `Cliente/Details` | L: 1850 líneas, tabla y tarjetas duplicadas, 2 vías de carga | Modales `role="dialog"` manuales; script inline; guard propio en la carga; botones heredados | P2 | `Views/DocumentoCliente/*`; `js/documento-{module,index,details,upload,upload-modal}.js`; `css/documentocliente-module.css` | Sí. No confundir con `Documento*`/`documentos-*`; no tocar `Cliente/Details` |
| Órdenes de compra: `Index`, `Create`, `Delete` | Details revisada; resto sin cierre | `_ProveedorContexto`, `ordencompra-*` | M | Moneda local | P2 | `Views/OrdenCompra/*`; `js/ordencompra-*.js`; `css/ordencompra-module.css` | Tras integrar GLOB-05 |
| Mercado Libre (19 vistas) | Sin auditoría | `_MercadoLibre1Layout`, `mercadolibre*`, publicación real no validable | L | «Vincular»/«Desvincular» se muestran sin `mercadolibre.link` (el servidor sí lo exige); scripts inline; `Listing` con 11 POST y guard en 1 | P2 | `Views/MercadoLibre1/*`; `js/mercadolibre*`; `css/mercadolibre1-*` | Tras integrar GLOB-05 |
| Caja `Cheques`; dólares (`CajaDolares`, `CreditosDolares`, `DiferenciasCambio`) | Sin cierre | VC de dólares, `_ConfiguracionPagoTabs`, `dolar-cotizacion.css`, `moneda-*` | M | Estático: `CreditosDolares` y `DiferenciasCambio` sin guard de doble envío | P2 | `Views/{CajaDolares,CreditosDolares,DiferenciasCambio}/*`, `Views/Caja/Cheques_tw.cshtml` | Sí entre sí; no con `Views/ConfiguracionPago` |
| Crédito: `Details`, `CuotasVencidas`, `Delete`, pagos | `Index` cerrada; series propias | `credito-module.js` y `configurar-venta-credito.js` (también Venta) | L | `role="dialog"` x3 en `Details`; `btn` heredados | P2 | `Views/Credito/*`; `js/credito-*.js` | Choca con Venta |
| Venta: `Autorizar`, `Cancelar`, `Rechazar`, `Delete`, `Facturar`, `Confirmacion`, comprobante | Sin cierre propio | `venta-submit-guard`, `_VentaModuleStyles`, `moneda-cobro` | M | `<style>` en comprobante e importes | P3 | las vistas citadas; `js/venta-{facturar,confirmacion}.js` | Choca con Crédito y Cotización (JS y parciales) |
| Contrato y plantillas de crédito | Sin cierre | `plantillas-contrato.*` (toast, `esc` y tabs propios) | S/M | §6 en un solo script | P3 | `Views/{PlantillaContratoCredito,ContratoVentaCredito}/*`; sus JS y CSS | Sí |
| Configuración general: Cliente, Rentabilidad, Prefijos, Servicios, Contrato, Scoring | Sin cierre | `_ModuloTabs` | S | `<style>` en 3 vistas | P3 | `Views/{ConfiguracionCliente,ConfiguracionRentabilidad,PrefijosNumeracion,ServiciosVenta,ConfiguracionContratoCredito,Mantenimiento}/*` | Sí |
| Reportes internos y Valoración | Hub con variante de permiso sin validar | `erp-ayuda`, `erp-table-cards` | M | Scripts inline; `<style>` | P3 | `Views/{Reporte,ValoracionStock}/*` | Sí |
| Cotización: `Detalles`, `Listado`, `Imprimir` | `Simular` cerrada | `_CotizadorForm`, `_FacturaCamposEmision` | M | `role="dialog"` en `Detalles` | P3 | esas vistas | Choca con Venta |
| Usuarios (modales), `Seguridad` | Seguridad cerrada | `seguridad-*`, `_Seguridad*` | S | Eliminar rol confirma en JS (guarda previa, aceptado) | P3 | `Views/Usuarios/*` | Sí |
| Identity, Home | Login y Lockout en REQUIERE AJUSTE | `standalone-tokens.css` | S | Recuperación de contraseña: decisión pendiente; `Manage` responde 500 | P3 | `Areas/Identity/*`, `Views/Home/*` | Sí |
| Mora | Index y Alertas cerradas | `mora-*` | M | Pendiente: tono del pago de acuerdo, confirmación al activar, total con recargo | - | - | Bloqueado por decisión |
| Cerradas: Dashboard, Venta Index/wizard/Details, Cliente, Catálogo e Inventario, Listas, Proveedor, Caja, Tesorería, Tickets, Documentos, ConfiguracionPago, monedas | Cerradas | ver STATUS | - | Solo regresiones demostradas | - | - | - |

## 2. Archivos de un solo escritor (coordinador)

Los ejecutores piden el cambio; no lo duplican en su módulo.

- `Views/Shared/_Layout.cshtml`, `_ConfirmModal.cshtml`, `_ValidationScriptsPartial.cshtml`, `_ModuloTabs.cshtml`.
- `wwwroot/js/{shared-ui,csp-actions,csrf-fetch,module-index,layout,horizontal-scroll-affordance,erp-table-cards}.js`.
- `wwwroot/css/{shared-components,palette,theme-ml,layout,erp-responsive-system}.css`.
- `wwwroot/css/tailwind-input.css` y `tailwind.css` (generado). Una utilidad nueva exige `css:build`: usar clases ya compiladas o pedirlo.
- `e2e-js/expected-tests.json`: el ejecutor crea su spec e informa la cantidad; el coordinador la registra.
- `docs/ui/{UI-REFACTOR-STATUS,UI-COMPONENT-REGISTRY,ERP-UI-STANDARD,UI-MODULAR-PLAN}.md`, `docs/ui/historial/UI-REFACTOR-STATUS-historial.md`, `ui-frontend-inventory.csv`.
- `.github/workflows/*`.

Compartidos entre módulos (un solo ejecutor a la vez): `credito-module.js`, `configurar-venta-credito.js` (Crédito/Venta); `_VentaDevolucionModal`, `devolucion-module.js` (Venta/Devolución); `_CompletarDatosClienteModal`, `_ActualizarDatosClienteModal` (Cliente/Venta/Crédito/Cotización).

## 3. Primeras tres intervenciones (sin archivos de escritura en común)

Común: worktree y base clon propios; 1440, 1280, 1024, 768 y 390 px; teclado, foco, consola limpia, CSP Enforce; `git diff --check` y `npm run css:check`.

### I-1. Devolución: Detalles y Notas de crédito

- Alcance: `Detalles.cshtml`, `NotasCredito.cshtml`, nuevo `e2e-js/devolucion-envios.spec.js`. Sin servicios, controller, Index ni modal de devolución.
- Cambios: `data-prevent-double-submit` en los 6 POST; `data-confirm` en Completar (y en Aprobar si el propietario lo quiere), tono `primary` salvo irreversible; botones `btn-erp-*`.
- Aceptación: un solo POST con respuesta demorada; cancelar la confirmación no envía ni deja el botón bloqueado; se conservan `rowVersion`, nombres de campos, `data-testid="nc-fiscal-form"` y la apertura de paneles rechazar/cancelar.
- Pruebas: spec nueva; `Devolucion*`, `NcFiscalExternaPermisoYUiTests`, `CspEscrituraD05ContractTests`; en vivo aprobar, completar con y sin reembolso, rechazar, cancelar.
- Riesgos: Completar mueve stock y caja (solo datos sintéticos); estados difíciles de sembrar quedan NO VALIDADOS.

### I-2. Cuentas por pagar: pantallas secundarias

- Alcance: vistas del módulo salvo `Index_tw`, `cuenta-por-pagar-imputacion.js`, nuevo `e2e-js/cxp-envios.spec.js`.
- Cambios: guard compartido en pago, anticipo, imputación, NC y anulación; retirar el guard propio del JS; usar `TheBury.formatCurrency` (misma configuración `es-AR`/ARS: probar igualdad de salida); revisar jerarquía y responsive.
- Aceptación: un solo POST por gesto; motivo obligatorio sigue funcionando sin JS; ids, `data-cxp-*` e idempotencia intactos; textos de importes idénticos.
- Pruebas: spec nueva; `CuentaPorPagarHttpTests`, `CuentaPorPagarUiContractTests`; `e2e/cuentas-por-pagar-flujo.spec.js` sobre clon.
- Riesgos: dinero real y egresos de Tesorería; no cambiar sumas ni validaciones; varias vistas requieren datos previos.

### I-3. Documentos de cliente

- Alcance: `Views/DocumentoCliente/*`, `documento-*.js`, `documentocliente-module.css`, nuevo `e2e-js/documento-cliente-modales.spec.js`. Sin `Cliente/Details` ni backend.
- Cambios: modales sobre `<dialog>` (patrón de `_EntidadDialogo`/`_ConfirmModal`); script inline a asset; botones `*-erp`; un solo juego de acciones tabla/tarjetas solo si no rompe el contrato de tests.
- Aceptación: foco atrapado y devuelto, Esc, confirmador utilizable sobre el modal; subir, reemplazar, verificar, rechazar y eliminar sin cambios de contrato; `ReturnUrl` conservado.
- Pruebas: `e2e-js/glob03b-handlers.spec.js` (fija la cantidad de formularios con `data-confirm-message` y `data-prevent-double-submit`; cambiarla solo deliberadamente), `confirmaciones-declarativas.spec.js`, tests `DocumentoCliente*`; en vivo con archivos sintéticos.
- Riesgos: es la mayor (L); carga de archivos y permisos; si crece, separar Upload.

Siguientes, tras integrar GLOB-05: Órdenes de compra, Mercado Libre y dólares.

## 4. Cuándo consolidar las duplicaciones (REGISTRY §6)

| Duplicación | Cuándo | Cómo |
|---|---|---|
| Confirmación (`InvUI.confirmar`) | Sin intervención asignada | No tocar sin necesidad demostrada. En I-1 e I-2 usar solo `data-confirm`. |
| Modales y drawers | I-3 primero; luego Crédito/Details, Cotización/Detalles y Venta secundaria | `<dialog>` nativo. Extraer base compartida recién con un segundo consumidor (tanda del coordinador). Drawers cerrados: no migrar. |
| Pestañas en la página | Contrato y plantillas (teclado ya resuelto); demás al intervenir cada pantalla | `data-tabs-teclado`; no reescribir scripts de pantallas cerradas. |
| Formato de moneda | I-2; luego Órdenes de compra y Crédito | `TheBury.formatCurrency` solo si la salida es idéntica; USD y modo dolarizado quedan fuera. |
| Escape de HTML | Helper `TheBury.escapeHtml` creado en GLOB-05; los demás escapes locales, al intervenir cada pantalla | Delegar en el helper. Prioridad a los que arman atributos. |
| Toasts | Contrato y plantillas | Mismo criterio: emisor compartido primero, adopción después. |
| Campos y botones heredados | I-1, I-2, I-3 y cada intervención | `btn-erp-*`, `input-erp`; sin reemplazo masivo. |
| `<style>` y `<script>` inline | I-3 (script); Configuración general, Reportes y Venta secundaria (estilos) | Mover a assets al intervenir; `Imprimir`/comprobante pueden conservar CSS propio de impresión. |
