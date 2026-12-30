# Etapa 3 «Inicio y elementos de todas las pantallas»: ficha de las guías y pasos de los recorridos

> Ficha de trabajo (2026-12-29), escrita sobre `task/manual-comunes` (desde `origin/main` 8470adee, después de la PR #473). Si esta
> ficha y el código difieren, vale el código. Los artículos están en `Views/Ayuda/Guias/Inicio/`. Problemas de uso encontrados al
> escribirlos: `etapa3-comunes-notas.md`.

Fuente para cargar 7 guías y 3 recorridos en `Helpers/Ayuda/CatalogoAyuda.cs` (o en un `Helpers/Ayuda/Modulos/AyudaInicio.cs`, si se
sigue el formato del piloto). Cubre las filas de la sección 2 de `cobertura.md`.

## Criterios comunes

- **Filas de `cobertura.md`.**
  - «Consultar el Inicio» y «Reponer desde el Inicio» van juntas en `inicio-panel`. Para el usuario es una sola pantalla, y «Reponer»
    es un botón de una de sus partes.
  - «Seguir y resolver tickets» se divide en `tickets-seguir` y `tickets-resolver`, porque son dos públicos distintos. Por defecto, seguir
    y cambiar de estado lo pueden hacer todos los roles (`tickets.view` y `changestatus`), y resolver, solo SuperAdmin y Administrador
    (`tickets.resolve`; `Data/Seeds/RolesPermisosSeeder.cs:720-727`). Resolver es además la única tarea de tickets con varios pasos que se
    repite, y lleva su propio recorrido. Si el coordinador prefiere un solo artículo, alcanza con pegar `_ResolverTicket` como sección
    de `_SeguirTickets` y mover el recorrido.
  - Las demás filas tienen un artículo cada una.
- **«Ver en».** No tiene guía: el selector se retiró de `main` (PR #473, `Views/Shared/Components/MonedaVisualizacion` ya no existe).
  Quedó un resto en una guía existente: lo anoto como E-5 en las notas.
- **Pantallas «todas».** La campana, las notas rápidas, «Incidentes» y el botón flotante están en `Views/Shared/_Layout.cshtml` y se ven en
  todas las pantallas. Hoy el catálogo no tiene una pantalla comodín (ver la duda 1). Mientras no exista, propongo listar Dashboard/Index
  y, para lo de tickets, Ticket/Index y Ticket/Details.
- **Permisos.** En cada guía figura solo el permiso que habilita la tarea, como en el piloto. Ninguno está declarado hoy como
  `PermisoAyuda`: hay que agregar `dashboard.view`, `notificaciones.view`, `tickets.view`, `tickets.create`, `tickets.resolve` y
  `tickets.delete` (claves de `RolesPermisosSeeder.cs:334-338,426` y `Models/Constants/TicketConstants.cs:23-28`).
- **Botones de ícono.** Se nombran por su `title` o su `aria-label`, con el ícono entre paréntesis: «Notificaciones» (la campana),
  «Notas rápidas» (el ícono de la lista con tildes), «Incidentes» (el portapapeles), «Reportar una incidencia o mejora» (el bichito) y
  «Registrar pago» (el ícono del billete). En la pantalla de tickets, desde 640 px, las acciones de fila son solo íconos con el texto
  oculto (`wwwroot/css/ticket-module.css:156-162`, se muestra debajo de 640 px). Los artículos las nombran por ese texto y lo explican.
- **Mensajes.** Van entre «» sin `<strong>`. Las partes variables, `'…'`.
- **Rótulos.** Comprobé todos los `<strong>«…»</strong>` de los 7 parciales con la misma regla de `AyudaRotulosTests` (piloto): están
  en el código de las pantallas. La prueba todavía no está en esta rama.
- **Referencias entre guías.** Se nombran por su título, sin «», como texto: «la guía Hacer una orden de compra y seguirla».
- **Ejemplos.** No hay datos de personas. Ningún ejemplo va en `<strong>` con «».

## Guías

### 1. `inicio-panel`: Consultar el Inicio

- **Parcial:** `Guias/Inicio/_InicioPanel`. **Recorrido:** `inicio-panel` (de pantalla).
- **Resumen:** Qué muestra la primera pantalla, cómo volver a ella y cómo cobrar o reponer desde ahí.
- **Palabras clave:** inicio, dashboard, panel, pantalla principal, resumen, pendientes, cuotas vencidas, cobrar, alertas de stock,
  reponer, stock bajo, ventas del mes, cobranza, accesos rapidos, destacados, actividad, volver al inicio, logo.
- **Permisos:** `dashboard.view`. Las partes piden el suyo: `creditos.view` (cuotas, «Monto vencido», «Cobranza del mes», «Créditos en
  dólares»), `ventas.view` («Ventas del mes»), `cobranzas.payinstallment` («Registrar pago»), `stock.viewalerts` («Ver alertas»),
  `ordenescompra.create` («Reponer»), `productos.view` («Ver catálogo») y el de cada acceso rápido (`Views/Dashboard/Index.cshtml:30-49`).
- **Pantallas:** Dashboard/Index.
- **Fuentes:** `Views/Dashboard/Index.cshtml`, `Controllers/DashboardController.cs`, `Services/DashboardService.cs` (alertas de stock y
  `FactorStockCritico`, L845-885; actividad, L960-990), `Views/Shared/Components/DolarCotizacion/Default.cshtml`,
  `Controllers/OrdenCompraController.cs` (Create con `productoId`, L124-166), `Controllers/HomeController.cs:20-22`,
  `Views/Shared/_Layout.cshtml:116-136` (logo).
- **Sin «»:** el logo (no tiene texto: `title` «TheBuryProject — Inicio»), la línea de estado cuando hay pendientes (su texto se arma
  con el número) y las columnas de las tablas.
- **Grupo de filas:** cubre «Reponer desde el Inicio» en su sección «Reponer un producto».
- **Sin confirmar:** nada.

### 2. `notificaciones`: Ver tus avisos (la campana)

- **Parcial:** `Guias/Inicio/_Notificaciones`. **Recorrido:** ninguno.
- **Resumen:** Ver los avisos del ERP, marcarlos como leídos y sacarlos de la lista.
- **Palabras clave:** notificaciones, avisos, campana, alertas, sin leer, marcar como leida, eliminar aviso, caja abierta, cierre de caja,
  diferencia de caja, dolar.
- **Permisos:** `notificaciones.view`. Marcar pide `notificaciones.update` y eliminar, `notificaciones.delete`
  (`Controllers/NotificacionController.cs:85,114,139`).
- **Pantallas:** todas (`_Layout.cshtml:221-246`). Mientras no haya comodín, Dashboard/Index.
- **Fuentes:** `Views/Shared/_Layout.cshtml:221-246`, `wwwroot/js/notificaciones.js`, `wwwroot/css/layout.css:675-688` (punto de no
  leída), `Controllers/NotificacionController.cs`, `Services/NotificacionService.cs`, los que envían avisos:
  `Services/CajaService.cs:321,2287-2325`, `Services/Moneda/DolarCotizacionService.cs:630-632`,
  `Services/Moneda/ConversionMonetariaService.cs:197` y `Services/MercadoLibreModoService.cs:274,427`.
- **Sin «»:** los títulos de los avisos (salen de los servicios y no son rótulos de la pantalla).
- **Sin recorrido:** son uno o dos pasos que se ven solos, y «Eliminar» borra sin confirmar.
- **Sin confirmar:** qué ve en la campana quien no tiene permiso para marcar como leído al tocar un aviso (el script intenta marcarlo
  y navega igual; `notificaciones.js:159-165`).

### 3. `notas-rapidas`: Anotar algo para no olvidarte (notas rápidas)

- **Parcial:** `Guias/Inicio/_NotasRapidas`. **Recorrido:** ninguno.
- **Resumen:** Escribir notas personales y listas para tildar, desde cualquier pantalla o desde el Inicio.
- **Palabras clave:** notas, notas rapidas, anotador, recordatorio, checklist, lista, tareas, pendientes, tildar, borrar nota.
- **Permisos:** ninguno. La ve cualquier usuario con sesión (`_Layout.cshtml:250-259`; `Controllers/NotaRapidaApiController.cs` no pide
  permiso).
- **Pantallas:** todas, más la tarjeta del Inicio (Dashboard/Index, `Index.cshtml:629`).
- **Fuentes:** `Views/Shared/_NotasRapidasPanel.cshtml`, `Views/Shared/_NotasRapidasContenido.cshtml`, `wwwroot/js/notas-rapidas.js`,
  `Controllers/NotaRapidaApiController.cs` (límites y mensajes, L58-153).
- **Sin «»:** el campo de texto (su placeholder es largo: «Escribí una nota y Enter para guardar…»), el campo del ítem («Agregar ítem…»)
  y los mensajes «Guardada» y «Checklist creado: agregá ítems abajo», que van sin `<strong>`.
- **Sin recorrido:** escribir una nota es un paso, y los botones de borrar no confirman.
- **Sin confirmar:** si en el teclado del celular la tecla Enter guarda la nota (el script escucha `keydown` Enter, L234-236; no hay
  botón de guardar).

### 4. `tickets-reportar`: Avisar un problema o pedir una mejora

- **Parcial:** `Guias/Inicio/_ReportarIncidencia`. **Recorrido:** `tickets-reportar`, condicionado a la duda 1 (ver abajo).
- **Resumen:** Mandar un reporte de un error o un pedido de mejora desde la pantalla donde pasó.
- **Palabras clave:** reportar, incidencia, incidente, error, falla, problema, no funciona, mejora, pedido, sugerencia, ticket, bichito,
  captura, adjuntar.
- **Permisos:** `tickets.create`. Enviar pide además `tickets.view` (`Controllers/TicketApiController.cs`, clase y Crear), y subir
  archivos, `tickets.update` (ver la nota 1). Por defecto todos los roles tienen los tres.
- **Pantallas:** todas. Mientras no haya comodín, Dashboard/Index y Ticket/Index.
- **Fuentes:** `Views/Shared/_TicketModal.cshtml`, `wwwroot/js/ticket-modal.js`, `Views/Shared/_Layout.cshtml:262-269,381-390,404-412`,
  `wwwroot/css/layout.css:479-487`, `wwwroot/js/floating-ticket-action.js`, `Views/Shared/_TicketPanel.cshtml:41-47`,
  `Models/Enums/TipoTicket.cs`, `Controllers/TicketApiController.cs`.
- **Sin «»:** «Reportar incidencia» (el título de la ventana no se cita) y los placeholders.
- **Tipos sin explicar:** «Eliminación» y «Fusión». No encontré en el código qué significan, así que el artículo no los nombra (duda 6).
- **Orden de las entradas:** el artículo empieza por «Incidentes» → «Nuevo» porque funciona en todos los anchos. El botón flotante solo se
  ve en pantallas de más de 1400 px (nota 2).
- **Sin confirmar:** qué ve quien tiene `tickets.create` sin `tickets.view` al tocar «Enviar reporte» (nota 1).

### 5. `tickets-seguir`: Seguir un reporte

- **Parcial:** `Guias/Inicio/_SeguirTickets`. **Recorrido:** ninguno.
- **Resumen:** Encontrar un ticket, ver en qué estado está, cambiarlo y sumarle tareas o archivos.
- **Palabras clave:** tickets, incidentes, reporte, estado, pendiente, en curso, resuelto, cancelado, reabrir, seguimiento, buscar ticket,
  adjuntos, checklist.
- **Permisos:** `tickets.view`. Cambiar el estado pide `tickets.changestatus`, y las tareas y los archivos, `tickets.update`.
- **Pantallas:** Ticket/Index, Ticket/Details y el panel (todas).
- **Fuentes:** `Views/Ticket/Index_tw.cshtml`, `Views/Ticket/Details_tw.cshtml`, `Views/Ticket/_TicketActionModals.cshtml`,
  `Views/Shared/_TicketPanel.cshtml`, `wwwroot/js/ticket-panel.js`, `wwwroot/js/ticket-module.js`, `Helpers/TicketUiHelper.cs`,
  `Controllers/TicketController.cs`, `Services/TicketService.cs` (búsqueda L70-76, transiciones, `CambiarEstadoMasivoAsync` L181-222).
- **Sin «»:** el buscador del panel (placeholder «Buscar...»), «Nuevo ítem...», el enlace «N en los últimos 7 días» (se arma con el número)
  y «Gestión de Tickets» / «Tickets / Solicitudes» (títulos; U-01).
- **Sin recorrido:** es consulta, y cada cambio de estado es uno o dos pasos. En el panel, además, el cambio se aplica al tocar el botón,
  así que un paso «Tocar» ya cambiaría el ticket.
- **Sin confirmar:** nada.

### 6. `tickets-resolver`: Resolver un ticket

- **Parcial:** `Guias/Inicio/_ResolverTicket`. **Recorrido:** `tickets-resolver`.
- **Resumen:** Marcar como resuelto un ticket en curso y dejar escrito cómo se resolvió.
- **Palabras clave:** resolver, resuelto, cerrar ticket, terminar, solucion, resolucion, marcar resuelto, tickets, incidentes.
- **Permisos:** `tickets.resolve` (`TicketController.cs`, CambiarEstado; `TicketApiController`, resolución).
- **Pantallas:** Ticket/Index, Ticket/Details y el panel (todas).
- **Fuentes:** las de `tickets-seguir`, más `Index_tw.cshtml:241-243` (filtro de transiciones por permiso) y `ticket-panel.js:336-342`.
- **Sin «»:** el título de la ventana («Cambio de estado» / «Cambio masivo de estado», lo pone el script).
- **Sin confirmar:** nada.

### 7. `tickets-eliminar`: Eliminar un ticket

- **Parcial:** `Guias/Inicio/_EliminarTicket`. **Recorrido:** ninguno (destructiva).
- **Resumen:** Sacar de la lista un ticket repetido o cargado por error.
- **Palabras clave:** eliminar ticket, borrar ticket, ticket repetido, duplicado, error de carga, tickets, incidentes.
- **Permisos:** `tickets.delete` (`TicketController.cs:160`).
- **Pantallas:** Ticket/Index y Ticket/Details.
- **Fuentes:** `Views/Ticket/Index_tw.cshtml:179-187,325-336`, `Views/Ticket/Details_tw.cshtml:106-116`, `Views/Shared/_ConfirmModal.cshtml`,
  `wwwroot/js/ticket-module.js:224-240`, `Controllers/TicketController.cs:157-192`, `Services/TicketService.cs` (baja lógica).
- **Sin «»:** el mensaje de confirmación (lleva el número y el título).
- **Sin recorrido:** borra. El artículo avisa que no se recupera.
- **Sin confirmar:** qué pasa después de eliminar desde la página del ticket (nota 3).

## Recorridos

Reglas que siguen todos:

- Ninguno envía nada. El último paso señala el botón que guarda.
- Las anclas nuevas van con `data-ayuda-ancla`. Las existentes (`#…` y `[data-…]`) se comprobaron literales en las vistas.

### `inicio-panel` (de pantalla, «Recorrer esta pantalla»)

- **Pantalla:** Dashboard/Index. **Permisos de pantalla:** `dashboard.view`.
- **Vistas:** `Views/Dashboard/Index.cshtml`.
- **Introducción:** Te muestro las partes del Inicio. Ves solo las que tu rol puede usar.
- **Partes que pueden faltar:** los accesos (si el rol no tiene ninguno), los números, las cuotas y las alertas (sin `creditos.view` o
  si falló la carga, `Index.cshtml:105,133,244,469`). Como es de pantalla, el recorrido salta lo que no se ve.

| # | Elemento | Ancla propuesta | Acción | Esperar | Opcional | Título | Texto |
|---|---|---|---|---|---|---|---|
| 1 | `Index.cshtml:66`, `<p data-dashboard-status>` | `[data-dashboard-status]` (ya existe) | Mirar | — | — | Lo pendiente de hoy | Acá ves cuántas cuotas vencieron y cuántos productos hay que reponer. Tocá cualquiera para bajar a su lista. Si no hay nada, dice «Todo al día». |
| 2 | `Index.cshtml:108`, `div.dashboard-area-accesos` | `[data-ayuda-ancla="inicio-accesos"]` | Mirar | — | — | Accesos rápidos | Botones para ir directo a lo que más se usa. Ves solo los que tu rol puede abrir. |
| 3 | `Index.cshtml:135`, `div.dashboard-kpis` | `[data-ayuda-ancla="inicio-indicadores"]` | Mirar | — | — | Los números del mes | Lo vencido, lo vendido y lo cobrado en el mes, y cuántos productos hay que reponer. Tocá uno para ver el detalle. |
| 4 | `Index.cshtml:246`, `#cuotas-por-cobrar` | `#cuotas-por-cobrar` (ya existe) | Mirar | — | — | Cuotas por cobrar | Las cuotas vencidas y las que vencen en los próximos 7 días. Cambiá de lista con las pestañas. |
| 5 | `Index.cshtml:472`, `#alertas-stock` | `#alertas-stock` (ya existe) | Mirar | — | — | Alertas de stock | Los productos que llegaron al stock mínimo. Con «Reponer» armás la orden de compra. |
| 6 | `Index.cshtml:629`, `section[data-dashboard-notes]` | `[data-dashboard-notes]` (ya existe) | Mirar | — | — | Notas rápidas | Tu anotador personal. Son las mismas notas del ícono de arriba. |
| 7 | `Index.cshtml:638`, `section` de «Actividad reciente» | `[data-ayuda-ancla="inicio-actividad"]` | Mirar | — | — | Actividad reciente | Las últimas ventas, los clientes nuevos y los productos que se quedaron con poco stock. |

### `tickets-resolver` (de tarea, «Mostrame cómo hacerlo»)

- **Pantalla:** Ticket/Index. **Permisos de pantalla:** `tickets.view` (clase `TicketController`; Index no pide otro).
- **Vistas:** `Views/Ticket/Index_tw.cshtml`, `Views/Ticket/_TicketActionModals.cshtml`.
- **Introducción:** Te muestro cómo marcar un ticket como resuelto. No se guarda nada hasta que toques «Confirmar cambio».
- **Paso 2 sin ancla nueva.** En la pestaña «En curso», el primer `[data-ticket-status-action]` de la página es «Marcar resuelto» de la
  primera fila: las transiciones de En curso son Resuelto y Cancelado, en ese orden (`Helpers/TicketUiHelper.cs`), y el recorrido solo lo
  ve quien tiene `tickets.resolve`. Así no hace falta poner un ancla dentro del `foreach` de `Index_tw.cshtml:309-324`. Si el coordinador
  prefiere un ancla propia, tiene que sacar el caso Resuelto del `foreach`: con un atributo armado en Razor, el ancla no quedaría literal y
  `CadaAncla_TieneFormaPermitidaYExisteEnSusVistas` no la encontraría.
- **El botón del paso 2 es `type="button"`** (L311) y solo abre la ventana. El envío lo hace «Confirmar cambio», que el recorrido solo
  señala.

| # | Elemento | Ancla propuesta | Acción | Esperar | Opcional | Título | Texto |
|---|---|---|---|---|---|---|---|
| 1 | `Index_tw.cshtml:63`, pestaña «En curso» (enlace GET) | `[data-ayuda-ancla="tickets-pestana-en-curso"]` | Tocar (`Navega`) | — | no | Pestaña En curso | Tocá «En curso». Solo se resuelven los tickets que están en curso. |
| 2 | `Index_tw.cshtml:314`, primer botón de estado de la primera fila | `[data-ticket-status-action]` (ya existe) | Tocar | `#ticketStatusModal` | no | Marcar resuelto | En la fila del ticket, tocá «Marcar resuelto» (el círculo con el tilde). |
| 3 | `_TicketActionModals.cshtml:51`, `#ticketStatusSelect` | `#ticketStatusSelect` (ya existe) | Mirar | — | no | Nuevo estado | Ya dice «Resuelto». No hace falta cambiarlo. |
| 4 | `_TicketActionModals.cshtml:72`, `#ticketStatusDescription` | `#ticketStatusDescription` (ya existe) | Completar | — | no | Cómo se resolvió | Escribí qué se hizo. Es obligatorio y lo va a leer quien lo reportó. |
| 5 | `_TicketActionModals.cshtml:94-100`, botón de confirmar | `[data-ticket-status-confirm]` (ya existe) | Mirar | — | no | Confirmar | Cuando esté listo, tocá «Confirmar cambio». El recorrido termina acá. |

### `tickets-reportar` (de tarea, condicionado)

Lo propongo solo si el motor puede arrancar un recorrido en la pantalla en la que está el usuario (duda 1). El reporte guarda la pantalla
de origen (`ticket-modal.js:39-49`). Si «Mostrame cómo hacerlo» lleva primero a una pantalla fija (Ticket/Index o el Inicio), el
reporte queda con un origen que no es el del problema. Sin ese soporte, recomiendo no cargarlo: el artículo alcanza.

- **Pantalla:** la actual (comodín). **Permisos de pantalla:** ninguno propio. El recorrido lo ve quien tiene `tickets.view` y
  `tickets.create`.
- **Vistas:** `Views/Shared/_Layout.cshtml`, `Views/Shared/_TicketPanel.cshtml`, `Views/Shared/_TicketModal.cshtml`.
- **Introducción:** Te muestro cómo mandar un reporte desde esta pantalla. No se envía nada hasta que toques «Enviar reporte».

| # | Elemento | Ancla propuesta | Acción | Esperar | Opcional | Título | Texto |
|---|---|---|---|---|---|---|---|
| 1 | `_Layout.cshtml:264`, `#btn-open-ticket-panel` | `#btn-open-ticket-panel` (ya existe) | Tocar | `#tp-nuevo-btn` (el panel entra deslizándose, ver la duda 3) | no | Incidentes | Tocá «Incidentes» (el portapapeles), arriba a la derecha. |
| 2 | `_TicketPanel.cshtml:41`, `#tp-nuevo-btn` | `#tp-nuevo-btn` (ya existe) | Tocar | `#ticket-modal` visible | no | Nuevo | Tocá «Nuevo» para abrir la ventana del reporte. |
| 3 | `_TicketModal.cshtml:46`, `#ticket-titulo` | `#ticket-titulo` (ya existe) | Completar | — | no | Título | Escribí en pocas palabras qué pasa. |
| 4 | `_TicketModal.cshtml:62`, `#ticket-tipo` | `#ticket-tipo` (ya existe) | Completar | — | no | Tipo | Elegí qué es: un error, un texto mal escrito o un pedido. Si dudás, «Otro». |
| 5 | `_TicketModal.cshtml:80`, `#ticket-descripcion` | `#ticket-descripcion` (ya existe) | Completar | — | no | Descripción | Contá qué hiciste, qué pasó y qué esperabas que pasara. |
| 6 | `_TicketModal.cshtml:91`, `div` de Adjuntos | `[data-ayuda-ancla="ticket-adjuntos"]` | Mirar | — | no | Archivos | Si ayuda, sumá una captura con «Agregar archivos». Es opcional. |
| 7 | `_TicketModal.cshtml:129`, `#ticket-modal-submit` | `#ticket-modal-submit` (ya existe) | Mirar | — | no | Enviar | Cuando esté todo, tocá «Enviar reporte». El recorrido termina acá. |

`#ticket-modal-submit` es `type="button"` (L128), pero envía: por eso es Mirar.

### Sin recorrido

| Guía | Motivo |
|---|---|
| `notificaciones` | Uno o dos pasos que se ven solos; «Eliminar» borra sin confirmar. |
| `notas-rapidas` | Escribir es un paso; los tres botones de borrar no confirman. |
| `tickets-seguir` | Consulta; los cambios de estado son de uno o dos pasos y en el panel se aplican al tocar. |
| `tickets-eliminar` | Destructiva. |

## Dudas para el coordinador

1. **Pantalla comodín.** La campana, las notas, «Incidentes» y el botón flotante están en `_Layout`. ¿El catálogo va a tener una pantalla
   «todas», para que esas guías salgan en «¿Cómo funciona?» de cualquier pantalla y para que `tickets-reportar` arranque donde está el
   usuario? `CatalogoAyuda.Es` hoy compara controller y acción exactos. Sin comodín: guías en Dashboard/Index (y Ticket/Index para las de
   tickets) y sin `tickets-reportar`.
2. **Módulo de las guías de tickets.** Las propongo en `inicio` («Para empezar») porque reportar es de todos. `PuedeVer` las filtra por
   permiso igual, pero el comentario del catálogo dice que las de `ModuloGeneral` no piden permisos. ¿Se acepta que este módulo tenga
   guías con permiso, o se abre un módulo «Tickets»?
3. **Esperar al panel.** `#ticket-panel` está siempre en el DOM y se oculta con `translate-x-full` (`_TicketPanel.cshtml:15`), no con
   `hidden`. Si el motor solo mira si el elemento es visible, puede dar el panel por abierto antes de que entre. Por eso el paso 1 de
   `tickets-reportar` espera a `#tp-nuevo-btn`, y quizás también haga falta mirar la clase.
4. **Ventanas que se cierran solas.** La ventana del reporte se cierra con Esc y tocando el fondo (`ticket-modal.js:331-335,365-367`), y
   la de cambio de estado también (`ticket-module.js:343-347,359-362`). Es la misma duda 2 del piloto: si el motor toca o enfoca fuera de la
   ventana, la cierra, y el texto del reporte se pierde.
5. **Ancla dentro de HTML que arma el script.** No propongo anclas en el detalle del panel (`ticket-panel.js` arma «Registrar resolución»
   y «Confirmar resolución» como texto). Si algún día se quiere un recorrido por el panel, `CadaAncla_TieneFormaPermitidaYExisteEnSusVistas`
   solo busca en vistas `.cshtml`.
6. **Tipos «Eliminación» y «Fusión».** ¿Qué significan? Si son pedidos de borrar o unir registros, convendría decirlo en la ventana. Hasta
   saberlo, el artículo no los nombra.
7. **Fila nueva en `cobertura.md`.** El chip del dólar del encabezado (`Views/Shared/Components/DolarCotizacion/Encabezado.cshtml`, todo
   usuario con sesión) no tiene guía ni fila. `inicio-panel` solo nombra la tarjeta del Inicio. ¿Se agrega una fila en el módulo del dólar?
8. **Propuestas para guías que no puedo tocar:**
   - `primeros-pasos`: agregar «Para volver al Inicio, tocá el logo de arriba del menú» en «Moverte por el sistema». Hoy no dice cómo
     volver.
   - `alertas-de-stock` (`Views/Ayuda/Guias/Inventario/_AlertasDeStock.cshtml`): una línea que diga que las alertas también se ven en el
     Inicio, con «Reponer», y sumar Dashboard/Index a sus pantallas.
   - `tres-monedas`: corregir E-5 (ver las notas).
9. **«¿Cómo funciona?» en Dashboard/Index y Ticket/Index.** Con estas guías, el Inicio tendría tres o cuatro (primeros-pasos,
   inicio-panel, notas-rapidas y quizás notificaciones). Ticket/Index tendría cuatro (seguir, resolver, eliminar y reportar). Ninguno
   pasa el límite de pestañas del diálogo, si sigue siendo el del piloto.
