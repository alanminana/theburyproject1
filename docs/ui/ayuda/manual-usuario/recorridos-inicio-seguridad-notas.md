# Recorridos de «Para empezar», el Inicio, Seguridad e Ingreso: notas del ejecutor

Tanda `task/manual-recorridos`, ejecutor `task/rec-inicio` (worktree `D:\git\theburyproject1-t-rec-inicio`), 2026-12-30. Secciones 1, 2, 13 y 14 de `cobertura.md`. Commit del código: `368f9e5a`.

Todo se probó en la instancia sintética `:5366` (base `TheBury_recinicio_Preview`), con el usuario `administrador`. Para probar se crearon **en esa base**:

- tres tickets de prueba: uno «Pendiente», uno «En curso» y uno «Resuelto»;
- dos avisos sin leer para `administrador`.

El runner no guardó nada. Al terminar, en esa base no había usuarios bloqueados, seguían los 3 tickets y los 2 avisos sin leer, no había notas rápidas y las 2 órdenes de compra eran las anteriores.

## Recorridos nuevos (28) y modificados (7)

«Tocar», «Mirar» y «Completar» son la acción de cada paso. Runner: `e2e-ayuda/recorridos.spec.js`, proyecto `recorridos-1366`.

### «Para empezar» (en `CatalogoAyuda.cs`, después de `menu-y-encabezado`; guía `primeros-pasos`, `OtrosRecorridos`)

| Clave | Título | Inicio | Pasos | PermisosTarea | Runner 1366 |
|---|---|---|---|---|---|
| `ayuda-pedir` | Pedir ayuda en una pantalla | `Ayuda/Index` | Tocar `#btn-ayuda` · Mirar `[data-ayuda-buscador-defecto]` · Completar `#ayuda-general-q` | — | completo |
| `ayuda-imprimir-manual` | Imprimir el manual | `Ayuda/Manual` | Completar `#manual-rol` · Mirar `[data-action="print"]` | — | completo |
| `ayuda-si-no-ves-algo` | Saber por qué no ves algo | `Ayuda/Index` | Mirar `[data-user-menu-toggle]` · Mirar `#sidebar` · Completar `#ayuda-rol` | — | completo |
| `cuenta-cerrar-sesion` | Cerrar sesión | `Ayuda/Index` | Tocar `[data-user-menu-toggle]` · Mirar `#user-menu-panel` | — | completo |

Los nombres de `Ayuda/Manual` («Mostrar», «Imprimir o guardar como PDF») viven en `Views/Ayuda`, que `AyudaRotulosTests` no lee. Por eso ese recorrido los nombra sin «».

### Planillas (en `CatalogoAyuda.cs`; guía `planillas-importar-exportar`: `Recorrido` = `planillas-importar` y los otros cuatro en `OtrosRecorridos`)

Las anclas están en `Views/Shared/Components/PlanillasMenu/Default.cshtml`. Los recorridos empiezan en `Cliente/Index` (lo general) y en `Catalogo/Index`, pestaña Productos (precios y stock contado, que solo están ahí). Ninguno empieza en `Proveedor/Index`.

| Clave | Título | Inicio | Pasos | PermisosTarea | Runner 1366 |
|---|---|---|---|---|---|
| `planillas-importar` | Crear o cambiar con una planilla | `Cliente/Index` | Tocar `planillas-menu` · Tocar `planillas-importar` · Mirar `planillas-importar-pasos` · Completar `[data-planilla-archivo-mensaje]` · Mirar `planillas-importar-subir` | `clientes.importar` + (`clientes.create` o `update`) | completo |
| `planillas-exportar` | Exportar un listado | `Cliente/Index` | Tocar `planillas-menu` · Mirar `planillas-exportar` | `clientes.export` | completo |
| `planillas-columnas` | Ver qué lleva cada columna | `Cliente/Index` | Tocar `planillas-ayuda` · Mirar `[data-dialogo-cerrar]` («Entendido») | `clientes.export` o `importar` | completo |
| `planillas-precios` | Cambiar precios con una planilla | `Catalogo/Index` | Tocar `planillas-menu` · Tocar `planillas-precios` · Mirar `planillas-precios-pasos` · Mirar `planillas-precios-pie` | `productos.export` + `precios.view` + `precios.importar` + `precios.apply` | completo |
| `planillas-stock` | Cargar el stock contado con una planilla | `Catalogo/Index` | Tocar `planillas-menu` · Tocar `planillas-stock` · Mirar `planillas-stock-pasos` · Completar `[data-planilla-archivo-mensaje]` · Mirar `planillas-stock-subir` | `movimientos.view` + `movimientos.create` | completo |

Anclas nuevas del componente, todas con `data-ayuda-ancla`:

- `planillas-menu`, el botón «Importar / Exportar»;
- `planillas-exportar`, el enlace «Exportar a Excel». Va después de `href` porque `PlanillasHttpTests` lee la secuencia `<a class="erp-menu__item" href=`;
- `planillas-importar`, `planillas-precios` y `planillas-stock`, los ítems del menú;
- `planillas-ayuda`, el «?»;
- `planillas-importar-pasos`, `planillas-precios-pasos` y `planillas-stock-pasos`, el cuerpo de cada ventana;
- `planillas-importar-subir` y `planillas-stock-subir`, los botones «Subir y revisar» (solo «Mirar»);
- `planillas-precios-pie`, el pie de la ventana de precios.

### Inicio, campana, notas y tickets (en `AyudaTablero.cs`)

| Clave | Título | Guía | Inicio | Pasos | PermisosTarea | Runner 1366 |
|---|---|---|---|---|---|---|
| `inicio-ver-alertas` | Ver las alertas de stock | `inicio-panel` (Otros) | `Dashboard/Index` | Mirar `#alertas-stock` · Tocar `inicio-ver-alertas` · Mirar `inventario-alertas-rapidos` (en `Catalogo/Index`) | `stock.viewalerts` + `productos.view` | completo |
| `inicio-reponer` | Reponer un producto desde el Inicio | `inicio-panel` (Otros) | `Dashboard/Index` | Tocar `inicio-reponer` · Completar `compras-proveedor` · Completar `compras-agregar` · Mirar `compras-guardar` (en `OrdenCompra/Create`) | `stock.viewalerts` + `ordenescompra.view` + `ordenescompra.create` | completo |
| `notificaciones-ver` | Ver tus avisos | `notificaciones` | `Ayuda/Index` | Tocar `#btn-open-notificaciones` · Mirar `#notificacionesPanel` | `notificaciones.view` | completo |
| `notificaciones-marcar-leidas` | Marcar todos los avisos como leídos | `notificaciones` (Otros) | `Ayuda/Index` | Tocar la campana · Mirar `#marcarTodasLeidasBtn` | `notificaciones.view` + `update` | completo |
| `notificaciones-eliminar` | Eliminar un aviso | `notificaciones` (Otros) | `Ayuda/Index` | Tocar la campana · Mirar `#notificacionesPanel` | `notificaciones.view` + `delete` | completo |
| `notas-anotar` | Anotar una nota o un checklist | `notas-rapidas` | `Ayuda/Index` | Tocar `#btn-open-notas` · Completar `[data-notas-form]` | — | completo |
| `notas-tildar` | Tildar lo que ya hiciste | `notas-rapidas` (Otros) | `Ayuda/Index` | Tocar las notas · Completar `[data-notas-scroll]` | — | completo (base sin notas: el paso señala la lista vacía) |
| `notas-borrar` | Borrar una nota | `notas-rapidas` (Otros) | `Ayuda/Index` | Tocar las notas · Mirar `[data-notas-scroll]` | — | completo (ídem) |
| `tickets-reportar` | Reportar un problema o pedir una mejora | `tickets-reportar` | `Ayuda/Index` | Tocar `#btn-open-ticket-panel` · Tocar `#tp-nuevo-btn` · Completar `#ticket-titulo`, `#ticket-tipo`, `#ticket-descripcion` · Mirar `#ticket-modal-submit` | `tickets.view` + `create` | completo |
| `tickets-buscar` | Buscar un ticket | `tickets-seguir` | `Ticket/Index` | Mirar `tickets-pestanas` · Completar `#form-filtros-tickets` · Mirar `tickets-lista` | — | completo |
| `tickets-ver-detalle` | Ver el detalle de un ticket | `tickets-seguir` (Otros) | `Ticket/Index` | Completar `#busqueda-tickets` · Tocar `tickets-ver-detalle` · Mirar `tickets-detalle-acciones` (en `Ticket/Details`) | — | completo |
| `tickets-gestionar` | Gestionar un ticket en el panel | `tickets-seguir` (Otros) | `Ticket/Index` | Completar la búsqueda · Tocar `[data-ticket-panel-open]` · Mirar `#tp-view-detalle` | — | completo |
| `tickets-reabrir` | Reabrir un ticket | `tickets-seguir` (Otros) | `Ticket/Index` | Tocar `tickets-resueltos` (Navega) · Tocar `[data-ticket-status-action]` · Completar `#ticketStatusDescription` · Mirar `[data-ticket-status-confirm]` | `tickets.changestatus` | completo |
| `tickets-eliminar` | Eliminar un ticket | `tickets-eliminar` | `Ticket/Index` | Completar la búsqueda · Tocar `[data-ticket-delete-action]` · Mirar `#confirmModalAction` | `tickets.delete` | completo (termina en la confirmación, sin tocarla) |
| `tickets-resolver` (modificado) | Resolver un ticket | `tickets-resolver` | `Ticket/Index` | sin cambios | **nuevo**: `tickets.resolve` | completo |

Para los cuatro recorridos que se abren desde cualquier pantalla (la campana, las notas y el reporte), el inicio es el centro de ayuda, que no pide permisos, como en `menu-y-encabezado`. La campana y las notas se cierran con un clic afuera, así que después de abrirlas queda un solo paso.

Anclas nuevas:

- `Views/Dashboard/Index.cshtml`: `inicio-ver-alertas`, el enlace «Ver alertas»; `inicio-reponer`, el enlace «Reponer» de cada fila.
- `Views/Ticket/Index_tw.cshtml`: `tickets-pestanas` (el `nav`), `tickets-resueltos` (la pestaña «Resueltos»), `tickets-lista` (la región de la tabla) y `tickets-ver-detalle` (el «Ver detalle» de cada fila).
- `Views/Ticket/Details_tw.cshtml`: `tickets-detalle-acciones`.

`wwwroot/js/ticket-modal.js` y `ticket-panel.js` ya no se cierran con Esc durante un recorrido. Siguen el modelo de `ticket-module.js`.

### Usuarios y Seguridad (en `AyudaSeguridad.cs`)

`Seguridad/Index` no pide permisos (cada pestaña pide el suyo), así que los recorridos piden en `PermisosTarea` el permiso de la pestaña y el de la tarea. Los cinco de varios usuarios son de la guía `seguridad-varios-usuarios`: `Recorrido` = `seguridad-varios-bloquear`, y los otros cuatro en `OtrosRecorridos`.

| Clave | Título | Pasos | PermisosTarea | Runner 1366 |
|---|---|---|---|---|
| `seguridad-crear-usuario` (modificado) | sin cambios | sin cambios | **nuevo**: `usuarios.view` + `create` | completo |
| `seguridad-editar-usuario` (modificado) | sin cambios | sin cambios | **nuevo**: `usuarios.view` + `update` | completo |
| `seguridad-bloquear-usuario` (modificado) | sin cambios | sin cambios | **nuevo**: `usuarios.view` + `update` | completo |
| `seguridad-resetear-contrasena` (modificado) | sin cambios | sin cambios | **nuevo**: `usuarios.view` + `resetpassword` | completo |
| `seguridad-crear-rol` (modificado) | sin cambios | sin cambios | **nuevo**: `roles.view` + `create` | **falta-elemento en el paso 1** (preexistente, ver abajo) |
| `seguridad-permisos-rol` (modificado) | sin cambios | sin cambios | **nuevo**: `roles.view` + `assignpermissions` | **falta-elemento en el paso 1** (preexistente) |
| `seguridad-varios-activar` | Activar varios usuarios | Completar `#searchUsuarios` · Tocar `#selectAll` · Mirar `#bulkBar` · Mirar `[data-seguridad-bulk-action="activar"]` (se aplica sin preguntar: no se toca) | `usuarios.view` + `update` + `delete` | no probado: permiso (`usuarios.delete` es solo de SuperAdmin) |
| `seguridad-varios-desactivar` | Desactivar varios usuarios | búsqueda · Tocar `#selectAll` · Mirar `#bulkBar` · Tocar `[data-seguridad-bulk-action="desactivar"]` · Mirar `#confirmModalAction` | `usuarios.view` + `update` + `delete` | no probado: permiso |
| `seguridad-varios-bloquear` | Bloquear varios usuarios | igual, con «Bloquear» | `usuarios.view` + `update` | completo (terminó en la confirmación) |
| `seguridad-varios-asignar-rol` | Asignar un rol a varios usuarios | búsqueda · Tocar `#selectAll` · Tocar `[data-seguridad-bulk-modal]` · Completar `#bulkRoleSelect` · Mirar `#submitBulkConfig` | `usuarios.view` + `update` + `assignroles` | completo |
| `seguridad-varios-limpiar` | Desmarcar a todos | Tocar `#selectAll` · Mirar `#clearSelection` | `usuarios.view` + `update` | completo |

`AyudaCatalogoTests` cambió a propósito en dos pruebas:

- `ElDialogoDeSeguridad_…`: el supervisor (`usuarios.view` + `update`) ahora ve también `seguridad-varios-bloquear` y `seguridad-varios-limpiar`.
- `ElDialogoDeInventario_…`: el repositor ve también `planillas-stock`.

## Filas reescritas de `cobertura.md`

«Sí — runner 1366» es el runner del 2026-12-30 en `:5366`, de punta a punta, sin guardar nada. Además pasan `AyudaRotulosTests` y `AyudaCatalogoTests`. No se comparó el texto completo del artículo con la pantalla.

### 1. Para empezar (inicio)

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Moverse con el menú lateral y las pestañas de cada módulo (plegar el menú; botón de menú en el teléfono) | `_Layout`, `_ModuloTabs` | con sesión | primeros-pasos | `menu-y-encabezado` (de pantalla, empieza en `Ayuda/Index`; pasos «El menú», «El menú en el celular», «Achicar el menú», «Dónde estás») | Sí — QA-t5; Sí — runner 1366 | — |
| Reconocer la barra de arriba: el nombre de la pantalla, el dólar, la campana, «Notas rápidas», «Incidentes», «¿Cómo funciona?» y tu usuario | `_Layout`, `DolarCotizacion/Encabezado` | con sesión (la campana, `notificaciones.view`; «Incidentes», `tickets.view`) | primeros-pasos (sección «La barra de arriba») | `menu-y-encabezado` (pasos 4 a 10) | Sí — QA-t5; Sí — runner 1366 | — |
| Pedir ayuda: «¿Cómo funciona?», «Recorrer esta pantalla» y el centro de ayuda con su buscador | `#btn-ayuda` de `_Layout`, `Ayuda/Index`, panel general | con sesión | primeros-pasos | `ayuda-pedir` | Sí — runner 1366 | — |
| Imprimir o guardar en PDF el manual: «Manual para imprimir» → «Imprimir o guardar como PDF»; «Imprimir esta guía» | `Ayuda/Manual`, `Ayuda/Guia` | con sesión | primeros-pasos | `ayuda-imprimir-manual` (el manual). «Imprimir esta guía»: No es posible: `Ayuda/Guia` necesita la clave de la guía en la ruta | Sí — runner 1366; `AyudaManualHttpTests` y PDF con Playwright (2026-12-29) | — |
| Saber por qué no ves un módulo, un botón o una guía | todas | con sesión | primeros-pasos | `ayuda-si-no-ves-algo` | Sí — runner 1366 | — |
| Importar y exportar con una planilla: «Importar / Exportar» → «Exportar a Excel» o «Exportar en CSV»; «Importar planilla…» → «Bajá la planilla», «¿Qué columnas?», «Elegí el archivo» → «Subir y revisar» → «Aplicar la planilla» o «Descartar la planilla»; «Importar precios…»; «Importar stock contado…»; «Deshacer la planilla»; el «?» del menú | `PlanillasMenu` de `Cliente/Index`, `Proveedor/Index` y `Catalogo/Index` (Productos, Categorías, Marcas); `Planillas/Lote*` | alguno de `clientes`, `proveedores` o `productos` `.export` / `.importar`, o `movimientos.create`; precios: `productos.export` + `precios.view` + `precios.importar` + `precios.apply`; stock: `movimientos.view` + `movimientos.create` | planillas-importar-exportar | `planillas-importar` (Clientes); además `planillas-exportar`, `planillas-columnas` (Clientes), `planillas-precios` y `planillas-stock` (Inventario › Productos). «Aplicar», «Descartar» y «Deshacer la planilla»: No es posible todavía: se llega desde «Tus últimas planillas», cuyos enlaces no tienen ancla (`Views/Shared/_PlanillasAnteriores.cshtml:95`, `:144`), y `Planillas/Lote*` necesita el id | Sí — runner 1366 (menú, ventanas y «?» en Clientes y Productos) | Recorrido de aplicar, descartar y deshacer: anclas en `_PlanillasAnteriores.cshtml` |

### 2. Inicio y elementos de todas las pantallas

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Consultar el Inicio: indicadores, accesos rápidos («Nueva Venta», «Nuevo Cliente», «Reportes», «Catálogo», «Caja», «Créditos») y cuotas por cobrar (Vencidas / Próximas) | `Dashboard/Index` | `dashboard.view` + el de cada bloque | inicio-panel | `inicio-panel` (de pantalla, 8 pasos) | Sí — QA-t3; Sí — runner 1366 | — (U-02, aparte) |
| Reponer desde el Inicio: «Ver alertas», «Reponer» | `Dashboard/Index` → Alertas o Nueva orden | `stock.viewalerts`; `ordenescompra.create` | alertas-de-stock; inicio-panel | `inicio-ver-alertas`, `inicio-reponer` (en `inicio-panel`) | Sí — runner 1366 (dos alertas de la base sintética) | — |
| Ver las notificaciones: «Marcar todas como leídas», «Eliminar» | campana de `_Layout`, `Notificacion/*` | `notificaciones.view` / `update` / `delete` | notificaciones | `notificaciones-ver`; además `notificaciones-marcar-leidas` y `notificaciones-eliminar` | Sí — runner 1366 (con dos avisos de prueba) | — (nuevo 2 de estas notas, aparte) |
| Anotar en Notas rápidas: Nota o Checklist, Enter guarda, tildar ítems, borrar | panel de `_Layout` (`notas-rapidas.js`) | con sesión | notas-rapidas | `notas-anotar`; además `notas-tildar` y `notas-borrar` | Sí — runner 1366 (sin notas en la base: tildar y borrar señalan la lista vacía) | — (U-03 y nuevo 2, aparte) |
| Reportar una incidencia o mejora: «Incidentes» › «Nuevo» (o el botón flotante, a partir de 1400 px) → «Título», «Tipo», «Descripción», «Agregar archivos» → «Enviar reporte» | `_TicketModal` desde cualquier pantalla | `tickets.create` (+ `tickets.view`) | tickets-reportar | `tickets-reportar` (empieza en el centro de ayuda; termina antes de «Enviar reporte») | Sí — runner 1366; QA-t3 del artículo | U-01 |
| Seguir un ticket: pestañas Todos / Pendientes / En curso / Resueltos / Cancelados, filtros, «Ver detalle», «Gestionar», «Reabrir» | `Ticket/Index`, `Ticket/Details/{id}` | `tickets.view` (+ `update` / `changestatus`) | tickets-seguir | `tickets-buscar`; además `tickets-ver-detalle`, `tickets-gestionar` y `tickets-reabrir` | Sí — runner 1366 (con tickets de prueba) | — (U-01, aparte) |
| Resolver un ticket: «En curso» → «Marcar resuelto» → «Descripción» → «Confirmar cambio» | `Ticket/Index?estado=1`, ventana «Cambio de estado» | `tickets.resolve` | tickets-resolver | `tickets-resolver` (ahora pide `tickets.resolve`) | Sí — QA-t3; Sí — runner 1366 | — |
| Eliminar un ticket: «Eliminar» | `Ticket/*` | `tickets.delete` | tickets-eliminar | `tickets-eliminar` (termina en la confirmación) | Sí — runner 1366 | — |

### 13. Usuarios y Seguridad

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Crear un usuario | ventana «Nuevo Usuario» en `Seguridad?tab=usuarios` | `usuarios.create` (+ `usuarios.assignroles` para los roles) | seguridad-crear-usuario | `seguridad-crear-usuario` (ahora pide `usuarios.view` + `create`) | Sí — QA-seg; Sí — runner 1366 | — (U-40, aparte) |
| Editar un usuario | `Seguridad/EditUsuario/{id}` | `usuarios.update`; «Usuario activo»: además `usuarios.delete` | seguridad-editar-usuario | `seguridad-editar-usuario` (ahora pide `usuarios.view` + `update`) | Sí — QA-seg; Sí — runner 1366 | — (U-38, U-40, aparte) |
| Bloquear y desbloquear un usuario | ventanas en `Seguridad?tab=usuarios` | `usuarios.update` | seguridad-bloquear-usuario | `seguridad-bloquear-usuario` (bloquear). Desbloquear: No es posible todavía: «Desbloquear» de la fila sin ancla (`Views/Shared/_SeguridadUsuariosTab.cshtml:414`) | Sí — QA-seg; Sí — runner 1366 (bloquear) | Recorrido de desbloquear: ancla |
| Resetear la contraseña | ventana «Resetear Contraseña» | `usuarios.resetpassword` | seguridad-resetear-contrasena | `seguridad-resetear-contrasena` (ahora pide `usuarios.view` + `resetpassword`) | Sí — QA-seg; Sí — runner 1366 | — (U-37, aparte) |
| Dar de baja y reactivar un usuario | fila; `Usuarios/Delete/{id}` | `usuarios.delete` | seguridad-baja-usuario | No es posible todavía: «Desactivar», «Reactivar» y «Eliminar» de la fila sin ancla (`_SeguridadUsuariosTab.cshtml:381`, `:395`, `:443`) | Sí — QA-seg (artículo) | Recorrido: anclas |
| Ver el detalle de un usuario y confirmar su email | `Usuarios/Details/{id}` | `usuarios.view`; confirmar: `usuarios.update` | seguridad-confirmar-email | No es posible todavía: «Ver» de la fila sin ancla (`_SeguridadUsuariosTab.cshtml:366`) | Sí — QA-seg (artículo) | Recorrido: ancla |
| Actuar sobre varios usuarios marcados: «Activar», «Desactivar», «Bloquear», «Asignar rol», «Cambiar sucursal», «Limpiar selección» | barra de lote (`#bulkBar`) | `usuarios.delete`, `update` o `assignroles`, según la acción | seguridad-varios-usuarios | `seguridad-varios-bloquear`; además `seguridad-varios-activar`, `-desactivar`, `-asignar-rol` y `-limpiar`. «Cambiar sucursal»: No es posible todavía: `data-seguridad-bulk-modal="cambiarSucursal"` (`_SeguridadUsuariosTab.cshtml:94`) no tiene la forma de un ancla (mayúscula) y el botón no tiene otra | Parcial — runner 1366: bloquear, asignar rol y limpiar; activar y desactivar no probados: permiso (`usuarios.delete`, solo SuperAdmin) | Recorrido de «Cambiar sucursal»: ancla; probar activar y desactivar con `usuarios.delete` |
| Crear, editar o duplicar un rol | `Seguridad?tab=roles` | `roles.create` / `roles.update` | seguridad-crear-rol | `seguridad-crear-rol` (crear; ahora pide `roles.view` + `create`). Editar y duplicar: No es posible todavía: sin ancla (`Views/Shared/_SeguridadRolesTab.cshtml:143`, `:152`) | Parcial — runner 1366: desde el centro de ayuda no encuentra el paso 1 (la pantalla abre en «Usuarios»); desde el diálogo de Seguridad en «Roles», Sí — QA-seg | Ancla de la pestaña «Roles» (`Views/Shared/_SeguridadTabNav.cshtml:18`) y un primer paso que la toque; anclas de editar y duplicar |
| Activar, desactivar o eliminar un rol | `Seguridad?tab=roles` | `roles.update` / `roles.delete` | seguridad-estado-rol | No es posible todavía: sin anclas (`_SeguridadRolesTab.cshtml:162-199`) ni en la pestaña «Roles» | Sí — QA-seg (artículo) | Recorrido: anclas |
| Asignar permisos a un rol | `Seguridad?tab=permisos-rol`, `Seguridad/RolDetails/{id}` | `roles.view`; modificar: `roles.assignpermissions` | seguridad-permisos-rol | `seguridad-permisos-rol` (ahora pide `roles.view` + `assignpermissions`) | Parcial — runner 1366: desde el centro de ayuda no encuentra el paso 1; desde el diálogo, Sí — QA-seg | Ancla de la pestaña «Roles» (`_SeguridadTabNav.cshtml:18`) |
| Copiar y comparar permisos | `Seguridad?tab=permisos-rol` | copiar: `roles.assignpermissions`; comparar: `roles.view` | seguridad-copiar-comparar | No es posible todavía: no hay cómo abrir «Permisos de Rol» con un paso (`_SeguridadTabNav.cshtml:20`). `#btnCopyPermissions` y `#compareRolesPanel` ya existen | Sí — QA-seg (artículo) | Recorrido: ancla de la pestaña |
| Consultar la auditoría | `Seguridad?tab=auditoria` | `roles.view` | seguridad-auditoria | No es posible todavía: no hay cómo abrir «Auditoría» con un paso (`_SeguridadTabNav.cshtml:22`). Los filtros ya tienen id | Sí — QA-seg (artículo) | Recorrido: ancla de la pestaña |

### 14. Ingreso y Mi perfil (Identity)

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Iniciar sesión | `Identity/Account/Login` | sin sesión | primeros-pasos; cuenta-no-puedo-entrar | No es posible: sin sesión no hay centro de ayuda (`Login.cshtml`, `Layout = null`) | P-cat | — |
| Aceptar los términos en el primer ingreso | `Identity/Account/Login` (términos) | con sesión | primeros-pasos | No es posible: la página es `Login.cshtml` (`Layout = null`), sin la barra de arriba ni el centro de ayuda | P-cat | — (U-46, aparte) |
| Saber por qué no podés entrar | `Login`, `Lockout` | sin sesión | cuenta-no-puedo-entrar | No es posible: sin sesión no hay centro de ayuda (`Login.cshtml` y `Lockout.cshtml`, `Layout = null`) | P-cat | — (U-45, aparte) |
| Entender el acceso denegado | `AccessDenied` | con sesión | cuenta-acceso-denegado | No es posible todavía: es una Razor Page de Identity y el catálogo solo acepta pantallas MVC (propuesta abajo) | P-cat | Propuesta Identity |
| Cambiar el teléfono en «Mi perfil» | `Identity/Account/Manage` | con sesión | cuenta-mi-perfil | No es posible todavía: Razor Page de Identity (propuesta abajo) | P-cat | Propuesta Identity |
| Cerrar sesión: tu nombre › «Cerrar sesión» | menú del usuario | con sesión | primeros-pasos | `cuenta-cerrar-sesion` (en primeros-pasos) | Sí — runner 1366 | — |

### Resumen por módulo (filas de estas secciones)

| Módulo | Tareas | Artículo completo | Artículo parcial | Sin artículo | Recorrido de pantalla | Recorrido de tarea hecho | Recorrido de tarea propuesto | No requiere recorrido | Verificadas («Sí») | Con pendiente |
|---|---|---|---|---|---|---|---|---|---|---|
| 1. Para empezar (inicio) | 6 | 6 | 0 | 0 | 2 | 4 | 0 | 0 | 6 | 1 |
| 2. Inicio y elementos de todas las pantallas | 8 | 8 | 0 | 0 | 1 | 7 | 0 | 0 | 8 | 1 |
| 13. Usuarios y Seguridad | 12 | 12 | 0 | 0 | 0 | 7 | 5 | 0 | 9 | 9 |
| 14. Ingreso y Mi perfil (Identity) | 6 | 6 | 0 | 0 | 0 | 1 | 2 | 3 | 1 | 2 |

Cómo se cuenta:

- «Recorrido de tarea propuesto» cuenta las filas «No es posible todavía» (Seguridad 5, Identity 2).
- En Identity, «No requiere recorrido» son las 3 filas «No es posible: sin sesión».
- Las filas «Parcial» de Seguridad (varios usuarios, crear rol, asignar permisos) cuentan como recorrido hecho, pero no como verificadas. Las «Sí — QA-seg (artículo)» sí cuentan como verificadas.

## Anclas que faltan en archivos fuera de mi escritura (para el coordinador)

1. `Views/Shared/_SeguridadTabNav.cshtml`: un `data-ayuda-ancla` en cada pestaña.
   - Líneas 13, 18, 20 y 22, por ejemplo `seguridad-tab-usuarios`, `-roles`, `-permisos-rol` y `-auditoria`.
   - Con eso, `seguridad-crear-rol` y `seguridad-permisos-rol` empiezan con un paso «Tocá «Roles»» (`Navega: true`) y dejan de fallar desde el centro de ayuda.
   - Habilita además los recorridos de copiar y comparar y de auditoría.
   - **Es un defecto que ya estaba**: el runner lo marca `falta-elemento` en el paso 1, porque `/Seguridad?recorrido=…` abre «Usuarios» a quien tiene `usuarios.view`.
2. `Views/Shared/_SeguridadUsuariosTab.cshtml`: anclas en las acciones de la fila, en todas las filas.
   - «Ver» (`:366`), «Desactivar» (`:381`), «Reactivar» (`:395`), «Desbloquear» (`:414`) y «Eliminar» (`:443`).
   - Para «Cambiar sucursal» (`:94`), un `data-ayuda-ancla="seguridad-cambiar-sucursal"`.
3. `Views/Shared/_SeguridadRolesTab.cshtml`: «Editar» (`:143`), «Duplicar» (`:152`), «Activar»/«Desactivar» (`:162-175`) y «Eliminar» (`:197`).
4. `Views/Shared/_PlanillasAnteriores.cshtml:95` y `:144`: el enlace de cada planilla anterior. Así se llega a `Planillas/Lote*` para aplicar, descartar o deshacer.

## Propuesta para Identity (Mi perfil y acceso denegado)

`AccessDenied.cshtml` y `Manage/Index.cshtml` usan `_Layout`, así que tienen la barra de arriba y el centro de ayuda. Igual no pueden tener recorrido, por tres motivos:

- `PantallaAyuda` es `(Controlador, Accion)` y las pruebas exigen una acción GET de un controller (`CadaPantalla_EsUnaAccionGetDeUnController`).
- `_Layout.cshtml:6-10` (y `_AyudaGeneral`) calculan los recorridos de la pantalla con `RouteData["controller"]` y `["action"]`, que una Razor Page no tiene.
- `AyudaController.Guia` arma el enlace con `Url.Action`.

Lo que haría falta:

1. `PantallaAyuda` con área y página opcionales, por ejemplo `PantallaAyuda.Pagina("Identity", "/Account/Manage/Index")`, o un registro hermano.
2. `_Layout` y `_AyudaGeneral` leen `RouteData.Values["page"]` y `["area"]` cuando no hay controller. `CatalogoAyuda.Es` y `RecorridosDePantalla` comparan también por página.
3. `AyudaController.Guia` usa `Url.Page(pagina, new { area, recorrido })` para esas pantallas.
4. Pruebas: `CadaPantalla_EsUnaAccionGetDeUnController`, `CadaRecorrido_EmpiezaEnUnaPantallaQueSeAbreSinId` y `CadaRecorrido_ExigeLosMismosPermisosQueSuPantalla` aceptan un PageModel. Revisan su `OnGet` y su `[Authorize]`.
5. Anclas en `Areas/Identity/Pages/Account/Manage/Index.cshtml` (el «Teléfono» y «Guardar») y en `AccessDenied.cshtml` («Volver atrás», «Volver al Dashboard»).

Mientras tanto se podría hacer un recorrido hasta «Mi perfil» dentro de `#user-menu-panel` (en el centro de ayuda), como `cuenta-cerrar-sesion`. El enlace no tiene ancla, pero el panel sí. No lo agregué: no explica el formulario.

Login, términos y Lockout tienen `Layout = null` y no tienen sesión: ahí no hay centro de ayuda.

## Problemas de usabilidad nuevos

1. **Recorridos de roles desde el centro de ayuda** (defecto de la ayuda, no de la pantalla).
   - Pasa en `Helpers/Ayuda/Modulos/AyudaSeguridad.cs` (`seguridad-crear-rol`, `seguridad-permisos-rol`) y `Views/Shared/_SeguridadTabNav.cshtml:18`.
   - «Mostrame cómo hacerlo» desde la guía abre Seguridad en «Usuarios» y el recorrido dice «No encuentro…» en el primer paso.
   - Arreglo: ancla 1 de la lista de arriba.
2. **Esc cierra la campana y las notas durante un recorrido.**
   - Pasa en `wwwroot/js/notificaciones.js:176` y `wwwroot/js/notas-rapidas.js:311`, que no tienen la guarda `data-erp-recorrido`.
   - Esc cierra el recorrido y también el panel. Es menor: el recorrido igual termina.
   - Son JS compartidos, fuera de mi escritura.
«Eliminar» de un aviso borra sin preguntar (`wwwroot/js/notificaciones.js:97`), pero no es nuevo: la guía `notificaciones` ya lo avisa y el recorrido también lo dice.

## Lo que no pude verificar

- `seguridad-varios-activar` y `seguridad-varios-desactivar`: `administrador` no tiene `usuarios.delete` (solo SuperAdmin), así que el centro de ayuda no los ofrece. No toqué permisos.
- `notas-tildar` y `notas-borrar`: la base no tenía notas. El paso señala la lista vacía y no se vio un checklist con ítems.
- Solo a 1366: no corrí 390. El panel de tickets y la ventana del reporte a 390 no se probaron con el recorrido.
- Sin lector de pantalla.

## Pruebas ejecutadas

- `dotnet build TheBuryProyect.csproj`: correcto. Queda una advertencia que ya estaba (`OrdenCompra/Create_tw.cshtml:50`).
- Ayuda (`AyudaCatalogoTests|AyudaRotulosTests|AyudaManualHttpTests|AyudaModulosEjemplosTests`): 70/70.
- Vistas tocadas: 0 fallas en total.
  - Primera corrida: 330 de 331. `PlanillasHttpTests.Exportar_LlevaElFiltroDelListado_…` falló porque el ancla estaba antes de `class`; la moví después de `href`.
  - Planillas, Calidad de datos, Clientes marcados y pestañas de Catálogo: 105/105.
  - Dashboard, Layout, Tickets (3 clases), Paneles inertes, Moneda y las demás: 296/296, junto con las de ayuda.
- `Arquitectura|Contract|Convencion`: 992/992.
- Runner 1366, primera vuelta con 35 claves: 32 completos y 3 `falta-elemento`.
  - `tickets-resolver`: faltaba un ticket «En curso». Lo creé y la segunda vuelta dio completo.
  - `seguridad-crear-rol` y `seguridad-permisos-rol`: el defecto que ya estaba.
- Resultado final: 33 completos, 0 sin datos, 2 con error preexistente y 2 no probados por permiso.
- `git diff --check`: limpio.

Specs `e2e`/`e2e-js` que abren las pantallas tocadas (no las corrí):

- `e2e-js/planillas-menu.spec.js`
- `e2e-js/ticket-panel-fechas.spec.js`
- `e2e-js/usuarios-lote-filtrado.spec.js`
- `e2e-js/avisos-y-filtros-compartidos.spec.js`
- `e2e-js/glob03b-handlers.spec.js`
- `e2e/credito-pago-cuota-returnurl.spec.js`
- `e2e-ayuda/capturas.spec.js`

Como el componente `PlanillasMenu` es compartido, conviene correr el harness `e2e-js` entero antes del push.
