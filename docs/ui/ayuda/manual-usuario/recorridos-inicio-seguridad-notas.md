# Recorridos de «Para empezar», el Inicio, Seguridad e Ingreso: notas del ejecutor

Tanda `task/manual-recorridos`, ejecutor `task/rec-inicio` (worktree `D:\git\theburyproject1-t-rec-inicio`), 2026-12-30. Secciones 1, 2, 13 y 14 de `cobertura.md`. Commits del código: `368f9e5a` (primera ronda) y `7f3bfb88` (segunda ronda, con los archivos compartidos que cedió el coordinador).

Todo se probó en la instancia sintética `:5366` (base `TheBury_recinicio_Preview`), con el usuario `administrador`. Para probar se crearon **en esa base**:

- tres tickets de prueba: uno «Pendiente», uno «En curso» y uno «Resuelto»;
- dos avisos sin leer para `administrador`;
- en la segunda ronda, un usuario sintético bloqueado y otro con el email sin confirmar;
- también en la segunda ronda, una planilla de Clientes: cambia las «Observaciones» de un cliente sintético. Un script la subió con «Subir y revisar» y, después de la primera vuelta del runner, la aplicó, para probar `planillas-deshacer`.

El runner no guardó nada.

- Al terminar la primera ronda: no había usuarios bloqueados, seguían los 3 tickets y los 2 avisos sin leer, no había notas rápidas y las 2 órdenes de compra eran las anteriores.
- Al terminar la segunda: seguían los 8 roles, ningún usuario inactivo, el bloqueado y el email sin confirmar como los dejé, y una sola planilla (la que aplicó el script).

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
| `seguridad-crear-rol` (modificado) | sin cambios | sin cambios | **nuevo**: `roles.view` + `create` | primera ronda: falta-elemento en el paso 1 (preexistente); segunda: completo |
| `seguridad-permisos-rol` (modificado) | sin cambios | sin cambios | **nuevo**: `roles.view` + `assignpermissions` | primera ronda: falta-elemento en el paso 1 (preexistente); segunda: completo |
| `seguridad-varios-activar` | Activar varios usuarios | Completar `#searchUsuarios` · Tocar `#selectAll` · Mirar `#bulkBar` · Mirar `[data-seguridad-bulk-action="activar"]` (se aplica sin preguntar: no se toca) | `usuarios.view` + `update` + `delete` | no probado: permiso (`usuarios.delete` es solo de SuperAdmin) |
| `seguridad-varios-desactivar` | Desactivar varios usuarios | búsqueda · Tocar `#selectAll` · Mirar `#bulkBar` · Tocar `[data-seguridad-bulk-action="desactivar"]` · Mirar `#confirmModalAction` | `usuarios.view` + `update` + `delete` | no probado: permiso |
| `seguridad-varios-bloquear` | Bloquear varios usuarios | igual, con «Bloquear» | `usuarios.view` + `update` | completo (terminó en la confirmación) |
| `seguridad-varios-asignar-rol` | Asignar un rol a varios usuarios | búsqueda · Tocar `#selectAll` · Tocar `[data-seguridad-bulk-modal]` · Completar `#bulkRoleSelect` · Mirar `#submitBulkConfig` | `usuarios.view` + `update` + `assignroles` | completo |
| `seguridad-varios-limpiar` | Desmarcar a todos | Tocar `#selectAll` · Mirar `#clearSelection` | `usuarios.view` + `update` | completo |

`AyudaCatalogoTests` cambió a propósito en dos pruebas:

- `ElDialogoDeSeguridad_…`: el supervisor (`usuarios.view` + `update`) ahora ve también `seguridad-varios-bloquear` y `seguridad-varios-limpiar`.
- `ElDialogoDeInventario_…`: el repositor ve también `planillas-stock`.

## Segunda ronda: recorridos nuevos (17) y modificados (2)

El coordinador cedió, solo para anclas, cuatro archivos:

- `Views/Shared/_SeguridadTabNav.cshtml`;
- `Views/Shared/_SeguridadUsuariosTab.cshtml`;
- `Views/Shared/_SeguridadRolesTab.cshtml`;
- `Views/Shared/_PlanillasAnteriores.cshtml`.

También cedió la guarda de Esc en `notificaciones.js` y `notas-rapidas.js`. Revisé el diff: las vistas solo suman `data-ayuda-ancla`.

### Arreglo de los dos recorridos de roles (modificados)

`seguridad-crear-rol` y `seguridad-permisos-rol` empiezan con un paso nuevo: Tocar `seguridad-tab-roles` («Roles», `Navega: true`). Antes, desde el centro de ayuda, Seguridad abría en «Usuarios» y fallaban en el paso 1. Ahora: completo.

### Seguridad (en `AyudaSeguridad.cs`)

| Clave | Título | Guía | Pasos | PermisosTarea | Runner 1366 |
|---|---|---|---|---|---|
| `seguridad-ver-usuario` | Ver el detalle de un usuario | `seguridad-confirmar-email` (Otros) | Completar `#searchUsuarios` · Tocar `seguridad-ver` · Mirar `seguridad-detalle-roles` y `seguridad-detalle-permisos` (en `Usuarios/Details`) | `usuarios.view` | completo |
| `seguridad-confirmar-email` | Confirmar el email de un usuario | `seguridad-confirmar-email` | Completar `#filterEstado` («Sin confirmar») · Tocar `seguridad-ver` · Mirar `seguridad-confirmar-email` (en `Usuarios/Details`) | `usuarios.view` + `update` | falta-elemento: el runner no elige «Sin confirmar» y abre a alguien con el email confirmado. Seguido con un script que elige el filtro, el último paso encuentra «Confirmar email» |
| `seguridad-desbloquear-usuario` | Desbloquear un usuario | `seguridad-bloquear-usuario` (Otros) | Completar `#filterEstado` · Tocar `seguridad-desbloquear` · Completar `#unlockMotivo` · Mirar `#submitUnlockUser` | `usuarios.view` + `update` | completo (con un usuario bloqueado de prueba) |
| `seguridad-desactivar-usuario` | Desactivar un usuario | `seguridad-baja-usuario` (Otros) | Completar la búsqueda · Mirar `seguridad-desactivar` (se aplica en el acto) | `usuarios.view` + `delete` | no probado: permiso |
| `seguridad-reactivar-usuario` | Reactivar un usuario | `seguridad-baja-usuario` (Otros) | Tocar `seguridad-mostrar-inactivos` (Navega) · Completar la búsqueda · Mirar `seguridad-reactivar` | `usuarios.view` + `delete` | no probado: permiso |
| `seguridad-eliminar-usuario` | Dar de baja un usuario | `seguridad-baja-usuario` | Completar la búsqueda · Tocar `seguridad-eliminar` · Completar `#motivo` · Mirar `seguridad-baja-confirmar` (en `Usuarios/Delete`) | `usuarios.view` + `delete` | no probado: permiso |
| `seguridad-varios-cambiar-sucursal` | Cambiar la sucursal de varios usuarios | `seguridad-varios-usuarios` (Otros) | búsqueda · Tocar `#selectAll` · Tocar `seguridad-cambiar-sucursal` · Completar `#bulkSucursalSelect` · Mirar `#submitBulkConfig` | `usuarios.view` + `update` | completo |
| `seguridad-editar-rol` | Editar un rol | `seguridad-crear-rol` (Otros) | Tocar «Roles» · Completar `#searchRoles` · Tocar `seguridad-editar-rol` · Completar `seguridad-editar-rol-datos` · Mirar `#submitEditRole` | `roles.view` + `update` | completo |
| `seguridad-duplicar-rol` | Duplicar un rol | `seguridad-crear-rol` (Otros) | Tocar «Roles» · búsqueda · Tocar `seguridad-duplicar-rol` · Completar `seguridad-duplicar-rol-datos` · Mirar `#submitDuplicateRole` | `roles.view` + `create` | completo |
| `seguridad-estado-rol` | Activar o desactivar un rol | `seguridad-estado-rol` | Tocar «Roles» · búsqueda · Mirar `seguridad-rol-estado` | `roles.view` + `update` | completo |
| `seguridad-eliminar-rol` | Eliminar un rol | `seguridad-estado-rol` (Otros) | Tocar «Roles» · búsqueda · Mirar `seguridad-eliminar-rol` | `roles.view` + `delete` | no probado: permiso (`roles.delete`, solo SuperAdmin) |
| `seguridad-copiar-permisos` | Copiar los permisos de otro rol | `seguridad-copiar-comparar` | Tocar «Roles» · búsqueda · Tocar el escudo (Navega) · Tocar `#btnCopyPermissions` · Completar `seguridad-copiar-origen` · Mirar `#submitCopyPermissions` | `roles.view` + `assignpermissions` | completo |
| `seguridad-comparar-roles` | Comparar los permisos de dos roles | `seguridad-copiar-comparar` (Otros) | Tocar `seguridad-tab-permisos-rol` (Navega) · Tocar `#compareRolesPanel` · Completar `#compareRolesPanel` | `roles.view` | completo |
| `seguridad-auditoria` | Buscar quién cambió qué | `seguridad-auditoria` | Tocar `seguridad-tab-auditoria` (Navega) · Completar `#usuario`, `#modulo` y `#desde` | `roles.view` | completo |

Anclas nuevas:

- `_SeguridadTabNav`: `seguridad-tab-roles`, `-permisos-rol` y `-auditoria`.
- `_SeguridadUsuariosTab`:
  - en todas las filas: `seguridad-ver`, `-desactivar`, `-reactivar`, `-desbloquear` y `-eliminar`;
  - en la barra del lote: `seguridad-cambiar-sucursal`;
  - en el enlace «Mostrar inactivos»: `seguridad-mostrar-inactivos`.
- `_SeguridadRolesTab`, en todas las filas: `seguridad-editar-rol`, `-duplicar-rol`, `-rol-estado` y `-eliminar-rol`.
- `Views/Usuarios/Details_tw.cshtml`: `seguridad-detalle-roles`, `-detalle-permisos` y `-confirmar-email` (el aviso del email sin confirmar).
- `Views/Usuarios/Delete_tw.cshtml`: `seguridad-baja-confirmar`.
- `Views/Seguridad/_EditRoleModal_tw.cshtml`: `seguridad-editar-rol-datos`.
- `Views/Seguridad/_DuplicateRoleModal_tw.cshtml`: `seguridad-duplicar-rol-datos`.
- `Views/Seguridad/_CopyPermisosRolModal_tw.cshtml`: `seguridad-copiar-origen`.

Desactivar, reactivar y eliminar un usuario, y activar, desactivar o eliminar un rol, son botones `submit`. Por eso el último paso es «Mirar» y no se toca.

### Planillas ya subidas (en `CatalogoAyuda.cs`; guía `planillas-importar-exportar`, `OtrosRecorridos`)

| Clave | Título | Inicio | Pasos | PermisosTarea | Runner 1366 |
|---|---|---|---|---|---|
| `planillas-aplicar` | Aplicar una planilla que subiste | `Cliente/Index` | Tocar el menú · Tocar `planillas-importar` · Tocar `planillas-anteriores` («Tus últimas planillas») · Tocar `planillas-anterior-ver` · Mirar `planillas-aplicar` (en `Planillas/Lote`) | `clientes.importar` + (`create` o `update`) | completo (con la planilla de prueba sin aplicar) |
| `planillas-descartar` | Descartar una planilla que subiste | `Cliente/Index` | los mismos cuatro · Mirar `planillas-descartar` | ídem | completo (ídem) |
| `planillas-deshacer` | Deshacer una planilla aplicada | `Cliente/Index` | los mismos cuatro · Mirar `planillas-deshacer` | ídem | completo (con la misma planilla, ya aplicada) |

Anclas nuevas:

- `_PlanillasAnteriores`: `planillas-anteriores`, el desplegable de la ventana, y `planillas-anterior-ver`, su «Ver». La tabla de la página (`:144`) no lo necesitó.
- `Views/Planillas/LotePlanilla.cshtml`: `planillas-aplicar` y `planillas-descartar`.
- `Views/Planillas/_DeshacerPlanilla.cshtml`: `planillas-deshacer`.

Los pasos de estos tres recorridos van también en la página de la planilla, porque el `_Layout` suma los recorridos con un paso en la pantalla. `PlanillasHttpTests` exige que esa página no diga «Aplicar la planilla» ni «Deshacer la planilla» a quien no puede. Por eso el texto nombra «Aplicar» y «Deshacer», las palabras que pide la confirmación, y no el rótulo del botón.

### Esc

`wwwroot/js/notificaciones.js` y `wwwroot/js/notas-rapidas.js` ya no cierran su panel con Esc durante un recorrido. Usan la misma guarda que `ticket-modal.js`.

`AyudaCatalogoTests.ElDialogoDeSeguridad_…` volvió a cambiar a propósito. El supervisor (`usuarios.view` + `update`) ve además:

- `seguridad-varios-cambiar-sucursal`;
- `seguridad-ver-usuario`;
- `seguridad-confirmar-email`;
- `seguridad-desbloquear-usuario`.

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
| Importar y exportar con una planilla: «Importar / Exportar» → «Exportar a Excel» o «Exportar en CSV»; «Importar planilla…» → «Bajá la planilla», «¿Qué columnas?», «Elegí el archivo» → «Subir y revisar» → «Aplicar la planilla» o «Descartar la planilla»; «Importar precios…»; «Importar stock contado…»; «Deshacer la planilla»; el «?» del menú | `PlanillasMenu` de `Cliente/Index`, `Proveedor/Index` y `Catalogo/Index` (Productos, Categorías, Marcas); `Planillas/Lote*` | alguno de `clientes`, `proveedores` o `productos` `.export` / `.importar`, o `movimientos.create`; precios: `productos.export` + `precios.view` + `precios.importar` + `precios.apply`; stock: `movimientos.view` + `movimientos.create` | planillas-importar-exportar | `planillas-importar` (Clientes); además `planillas-exportar`, `planillas-columnas` (Clientes), `planillas-precios` y `planillas-stock` (Inventario › Productos), y `planillas-aplicar`, `planillas-descartar` y `planillas-deshacer` (Clientes, desde «Tus últimas planillas») | Sí — runner 1366 (menú, ventanas y «?» en Clientes y Productos; aplicar, descartar y deshacer con una planilla de prueba) | — |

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
| Bloquear y desbloquear un usuario | ventanas en `Seguridad?tab=usuarios` | `usuarios.update` | seguridad-bloquear-usuario | `seguridad-bloquear-usuario`; además `seguridad-desbloquear-usuario` | Sí — QA-seg; Sí — runner 1366 (los dos; desbloquear, con un usuario bloqueado de prueba) | — |
| Resetear la contraseña | ventana «Resetear Contraseña» | `usuarios.resetpassword` | seguridad-resetear-contrasena | `seguridad-resetear-contrasena` (ahora pide `usuarios.view` + `resetpassword`) | Sí — QA-seg; Sí — runner 1366 | — (U-37, aparte) |
| Dar de baja y reactivar un usuario | fila; `Usuarios/Delete/{id}` | `usuarios.delete` | seguridad-baja-usuario | `seguridad-eliminar-usuario`; además `seguridad-desactivar-usuario` y `seguridad-reactivar-usuario` | Parcial — artículo Sí — QA-seg; los tres recorridos no probados: permiso (`usuarios.delete`, solo SuperAdmin) | Probar los recorridos con `usuarios.delete` |
| Ver el detalle de un usuario y confirmar su email | `Usuarios/Details/{id}` | `usuarios.view`; confirmar: `usuarios.update` | seguridad-confirmar-email | `seguridad-confirmar-email`; además `seguridad-ver-usuario` | Sí — QA-seg; Sí — runner 1366 (ver); confirmar: seguido con un script que elige «Sin confirmar», porque el runner no completa el filtro | — |
| Actuar sobre varios usuarios marcados: «Activar», «Desactivar», «Bloquear», «Asignar rol», «Cambiar sucursal», «Limpiar selección» | barra de lote (`#bulkBar`) | `usuarios.delete`, `update` o `assignroles`, según la acción | seguridad-varios-usuarios | `seguridad-varios-bloquear`; además `seguridad-varios-activar`, `-desactivar`, `-asignar-rol`, `-cambiar-sucursal` y `-limpiar` | Parcial — runner 1366: bloquear, asignar rol, cambiar sucursal y limpiar; activar y desactivar no probados: permiso (`usuarios.delete`, solo SuperAdmin) | Probar activar y desactivar con `usuarios.delete` |
| Crear, editar o duplicar un rol | `Seguridad?tab=roles` | `roles.create` / `roles.update` | seguridad-crear-rol | `seguridad-crear-rol` (empieza tocando «Roles»; pide `roles.view` + `create`); además `seguridad-editar-rol` y `seguridad-duplicar-rol` | Sí — QA-seg; Sí — runner 1366 (los tres, desde el centro de ayuda) | — (U-48, aparte) |
| Activar, desactivar o eliminar un rol | `Seguridad?tab=roles` | `roles.update` / `roles.delete` | seguridad-estado-rol | `seguridad-estado-rol`; además `seguridad-eliminar-rol` | Parcial — artículo Sí — QA-seg; runner 1366: activar o desactivar, completo; eliminar no probado: permiso (`roles.delete`, solo SuperAdmin) | Probar `seguridad-eliminar-rol` con `roles.delete` (U-36, U-39, aparte) |
| Asignar permisos a un rol | `Seguridad?tab=permisos-rol`, `Seguridad/RolDetails/{id}` | `roles.view`; modificar: `roles.assignpermissions` | seguridad-permisos-rol | `seguridad-permisos-rol` (empieza tocando «Roles»; pide `roles.view` + `assignpermissions`) | Sí — QA-seg; Sí — runner 1366 (desde el centro de ayuda) | — (U-40, U-48, aparte) |
| Copiar y comparar permisos | `Seguridad?tab=permisos-rol` | copiar: `roles.assignpermissions`; comparar: `roles.view` | seguridad-copiar-comparar | `seguridad-copiar-permisos` (termina en «Copiar permisos», sin tocarlo); además `seguridad-comparar-roles` | Sí — QA-seg; Sí — runner 1366 | — |
| Consultar la auditoría | `Seguridad?tab=auditoria` | `roles.view` | seguridad-auditoria | `seguridad-auditoria` | Sí — QA-seg; Sí — runner 1366 | — |

### 14. Ingreso y Mi perfil (Identity)

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Iniciar sesión | `Identity/Account/Login` | sin sesión | primeros-pasos; cuenta-no-puedo-entrar | No es posible: sin sesión no hay centro de ayuda (`Login.cshtml`, `Layout = null`) | P-cat | — |
| Aceptar los términos en el primer ingreso | `Identity/Account/Login` (términos) | con sesión | primeros-pasos | No es posible: la página es `Login.cshtml` (`Layout = null`), sin la barra de arriba ni el centro de ayuda | P-cat | — (U-46, aparte) |
| Saber por qué no podés entrar | `Login`, `Lockout` | sin sesión | cuenta-no-puedo-entrar | No es posible: sin sesión no hay centro de ayuda (`Login.cshtml` y `Lockout.cshtml`, `Layout = null`) | P-cat | — (U-45, aparte) |
| Entender el acceso denegado | `AccessDenied` | con sesión | cuenta-acceso-denegado | No es posible: la pantalla aparece sola cuando falta un permiso; no se llega a ella desde un botón | P-cat | — |
| Cambiar el teléfono en «Mi perfil» | `Identity/Account/Manage` | con sesión | cuenta-mi-perfil | En curso (coordinador) | P-cat | Recorrido (coordinador: necesita un ancla en `_Layout`) |
| Cerrar sesión: tu nombre › «Cerrar sesión» | menú del usuario | con sesión | primeros-pasos | `cuenta-cerrar-sesion` (en primeros-pasos) | Sí — runner 1366 | — |

### Resumen por módulo (filas de estas secciones)

| Módulo | Tareas | Artículo completo | Artículo parcial | Sin artículo | Recorrido de pantalla | Recorrido de tarea hecho | Recorrido de tarea propuesto | No requiere recorrido | Verificadas («Sí») | Con pendiente |
|---|---|---|---|---|---|---|---|---|---|---|
| 1. Para empezar (inicio) | 6 | 6 | 0 | 0 | 2 | 4 | 0 | 0 | 6 | 0 |
| 2. Inicio y elementos de todas las pantallas | 8 | 8 | 0 | 0 | 1 | 7 | 0 | 0 | 8 | 1 |
| 13. Usuarios y Seguridad | 12 | 12 | 0 | 0 | 0 | 12 | 0 | 0 | 9 | 3 |
| 14. Ingreso y Mi perfil (Identity) | 6 | 6 | 0 | 0 | 0 | 1 | 1 | 4 | 1 | 1 |

Cómo se cuenta:

- «Recorrido de tarea propuesto» cuenta la fila «En curso (coordinador)» de Mi perfil.
- En Identity, «No requiere recorrido» son las 4 filas «No es posible»: las 3 sin sesión y el acceso denegado.
- Las filas «Parcial» de Seguridad (baja y reactivar, varios usuarios, estado de un rol) cuentan como recorrido hecho, pero no como verificadas: les falta probar lo que pide `usuarios.delete` o `roles.delete`.

## Anclas que faltaban en archivos compartidos

Las cuatro de la primera ronda (`_SeguridadTabNav`, `_SeguridadUsuariosTab`, `_SeguridadRolesTab` y `_PlanillasAnteriores`) se pusieron en la segunda (ver arriba). Para estas secciones no queda ninguna.

## Propuesta para Identity (Mi perfil y acceso denegado)

Después de la primera ronda, el coordinador decidió:

- Mi perfil lo resuelve él: necesita un ancla en `_Layout`.
- Acceso denegado queda como «No es posible»: la pantalla aparece sola, no se llega desde un botón.

Dejo la propuesta como estaba, por si sirve.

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

Los dos de la primera ronda quedaron resueltos en la segunda: el primer paso de pestaña y la guarda de Esc.

1. **Recorridos de roles desde el centro de ayuda** (defecto de la ayuda, no de la pantalla). Resuelto en la segunda ronda.
   - Pasa en `Helpers/Ayuda/Modulos/AyudaSeguridad.cs` (`seguridad-crear-rol`, `seguridad-permisos-rol`) y `Views/Shared/_SeguridadTabNav.cshtml:18`.
   - «Mostrame cómo hacerlo» desde la guía abre Seguridad en «Usuarios» y el recorrido dice «No encuentro…» en el primer paso.
   - Arreglo: ancla 1 de la lista de arriba.
2. **Esc cierra la campana y las notas durante un recorrido.** Resuelto en la segunda ronda.
   - Pasa en `wwwroot/js/notificaciones.js:176` y `wwwroot/js/notas-rapidas.js:311`, que no tienen la guarda `data-erp-recorrido`.
   - Esc cierra el recorrido y también el panel. Es menor: el recorrido igual termina.
   - Son JS compartidos, fuera de mi escritura.
«Eliminar» de un aviso borra sin preguntar (`wwwroot/js/notificaciones.js:97`), pero no es nuevo: la guía `notificaciones` ya lo avisa y el recorrido también lo dice.

## Lo que no pude verificar

- No probados por permiso: `administrador` no tiene `usuarios.delete` ni `roles.delete` (son solo de SuperAdmin), así que el centro de ayuda no le ofrece estos recorridos. No toqué permisos.
  - `seguridad-varios-activar` y `seguridad-varios-desactivar`;
  - `seguridad-desactivar-usuario`, `seguridad-reactivar-usuario` y `seguridad-eliminar-usuario`;
  - `seguridad-eliminar-rol`.
- `seguridad-confirmar-email`: el runner no elige «Sin confirmar» en el filtro (un paso «Completar») y abre a alguien con el email confirmado. Lo seguí con un script que sí elige el filtro: el último paso encuentra «Confirmar email».
- Aplicar, descartar y deshacer planillas: probados solo con «Subir planilla» de Clientes. Las planillas de precios, stock y altas tienen sus propias páginas (`LotePrecios`, `LoteStock`, `LoteAlta`), sin anclas ni recorrido.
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

Segunda ronda (commit `7f3bfb88`):

- Build: correcto.
- Ayuda: 70/70. La primera corrida dio 69/70: la lista de `ElDialogoDeSeguridad_…` se actualizó a propósito.
- Vistas tocadas (Seguridad, Usuarios, Planillas, Roles, Calidad de datos, Layout, Notificaciones, Notas y las demás que las nombran): 1422 de 1448, con 0 fallas. Las 26 omitidas piden variables de entorno.
  - La primera corrida dio 5 fallas en `PlanillasHttpTests`: los textos de la página de la planilla decían «Aplicar la planilla» y «Deshacer la planilla».
- `Arquitectura|Contract|Convencion`: 992/992.
- `git diff --check`: limpio.
- Runner 1366, 21 claves en dos vueltas: los 19 nuevos o modificados, más `notificaciones-ver` y `notas-anotar` por la guarda de Esc.
  - 16 completos: 14 de los 19, más esos dos;
  - 1 `falta-elemento` (`seguridad-confirmar-email`, ver arriba);
  - 4 sin probar por permiso.

Specs `e2e`/`e2e-js` que abren las pantallas tocadas (no las corrí):

- `e2e-js/planillas-menu.spec.js`
- `e2e-js/ticket-panel-fechas.spec.js`
- `e2e-js/usuarios-lote-filtrado.spec.js`
- `e2e-js/avisos-y-filtros-compartidos.spec.js`
- `e2e-js/glob03b-handlers.spec.js`
- de la segunda ronda, además: `e2e-js/usuarios-ui4.spec.js`. Los de crédito de `e2e/` (`credito-adelanto-pago-multiple`, `credito-pago-cuota-individual`) solo coinciden por la palabra «notificaciones»
- `e2e/credito-pago-cuota-returnurl.spec.js`
- `e2e-ayuda/capturas.spec.js`

Como el componente `PlanillasMenu` es compartido, conviene correr el harness `e2e-js` entero antes del push.
