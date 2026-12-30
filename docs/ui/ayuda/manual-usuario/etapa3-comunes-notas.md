# Etapa 3 «Inicio y elementos de todas las pantallas»: problemas de uso encontrados al escribir las guías

Informados, no corregidos. Completan `usabilidad.md`: cuando un punto ya está ahí, lo cito por su U-nn y solo agrego lo nuevo. Los
archivo:línea son de `task/manual-comunes` (desde `origin/main` 8470adee). Los artículos describen las pantallas tal como están hoy. Nada de
esto se probó en el navegador: lo marcado «sin comprobar» sale solo de leer el código.

## Tickets e incidencias

1. **El botón para reportar se ofrece a quien no puede enviar el reporte.** El botón flotante y la ventana aparecen con `tickets.create`
   (`Views/Shared/_Layout.cshtml:96,381-390,404-407`). Pero crear exige también `tickets.view`, porque lo pide la clase
   (`Controllers/TicketApiController.cs:20,55`), y subir los archivos del reporte exige `tickets.update` (L175). Con los permisos de
   fábrica no pasa, porque todos los roles tienen los cuatro. Con un rol armado a mano, la persona completa todo y el error aparece recién
   al enviar. Sin comprobar qué mensaje ve: `PermisoRequerido` contesta 403 y `/api` no tiene página propia (`Program.cs:151-160,557`).
   Es el mismo patrón que U-07.
2. **El botón flotante no se ve en la mayoría de las pantallas, y la lista vacía lo nombra.** Hasta 1400 px de ancho está oculto
   (`wwwroot/css/layout.css:479-483`): no se ve en una notebook común ni en el celular. Además, mientras tapa algo se aparta (L487 y
   `wwwroot/js/floating-ticket-action.js`). La lista vacía de tickets dice «Los reportes creados desde el botón flotante de incidencias
   aparecerán aquí.» (`Views/Ticket/Index_tw.cshtml:353`). La entrada que sí se ve siempre es «Incidentes» → «Nuevo». Amplía U-01: sus
   líneas de `_Layout` cambiaron y hoy son `:265` («Incidentes»), `:344` («Tickets») y `:381-390` (botón flotante).
3. **Eliminar desde la página del ticket vuelve a un ticket que ya no existe (sin comprobar).** La ventana de confirmación manda como
   vuelta la dirección actual (`Views/Ticket/_TicketActionModals.cshtml:4`), y después de eliminar el controlador redirige ahí
   (`Controllers/TicketController.cs:192,227-232`). `Details` devuelve «no encontrado» para un ticket eliminado (L75-82). La persona
   eliminaría el ticket y llegaría a una página de error.
4. **El mismo cambio de estado confirma en un lugar y en otro no.** En la lista y en la página del ticket, «Marcar en curso», «Cancelar» y
   «Reabrir» abren una ventana con «Confirmar cambio» (`wwwroot/js/ticket-module.js`). En el panel se aplican al tocar el botón
   (`wwwroot/js/ticket-panel.js:43-50,420-423,498`). Un toque de más en el panel cancela o reabre un ticket sin aviso.
5. **La «Descripción» del cambio de estado se descarta, salvo al resolver.** La ventana la ofrece siempre, con la pista «Opcional salvo
   resolución» (`_TicketActionModals.cshtml:64-81`). Pero `TicketService.CambiarEstadoMasivoAsync` solo la guarda cuando el estado nuevo es
   Resuelto (`Services/TicketService.cs:201-212`). Quien escribe por qué cancela un ticket pierde ese texto. La ventana lo dice en letra
   chica (L79-81), pero el campo no debería ofrecerse si no se guarda.
6. **«Cancelar» significa dos cosas.** En la ventana del reporte, «Cancelar» cierra la ventana (`Views/Shared/_TicketModal.cshtml:123-127`).
   En un ticket, «Cancelar» lo pasa a Cancelado (`Helpers/TicketUiHelper.cs:41`, `ticket-panel.js:45,47`). La guía tiene que aclarar que
   el primero no cancela nada.
7. **Los tipos de ticket se escriben distinto en cada lugar, y dos no se entienden.** La ventana del reporte y los filtros de la página
   usan los nombres del enum («Error de Texto», «Error Funcional», «Nueva Funcionalidad»; `Models/Enums/TipoTicket.cs`), y el panel, otros
   («Error texto», «Error funcional», «Nueva func.»; `Views/Shared/_TicketPanel.cshtml:75-81`, `ticket-panel.js:33-40`). «Eliminación» y
   «Fusión» no dicen de qué son. El estado también cambia: «En Curso» en el enum y la ventana (`Models/Enums/EstadoTicket.cs:10`), «En
   curso» en la pestaña (`Index_tw.cshtml:64`).
8. **Cualquiera con `tickets.view` ve los tickets de todos.** La lista no filtra por quien reportó (`Services/TicketService.cs`, búsqueda
   L70-76), y todos los roles tienen `tickets.view` (`Data/Seeds/RolesPermisosSeeder.cs:720-727`). Un reporte puede llevar capturas con
   datos de clientes. No sé si es lo buscado: lo anoto como decisión pendiente, no como error.
9. **Los botones de borrar del panel no se ven en el celular.** La X de cada tarea («Eliminar») y la de cada archivo («Eliminar adjunto»)
   tienen `opacity-0 group-hover:opacity-100` (`ticket-panel.js:361,396`). En Tailwind 4, `group-hover` solo actúa con un mouse
   (`@media (hover: hover)`, `wwwroot/css/tailwind.css:2497-2501`). En una pantalla táctil y con el teclado quedan invisibles, aunque
   siguen ahí y borran sin preguntar (L443-447, L468-472).
10. **El ERP no avisa a quien reportó que su ticket cambió.** `TicketService` no crea notificaciones. La campana existe, pero no se usa para
    esto, y la persona tiene que entrar a mirar.
11. **El comentario del seeder no coincide con los permisos.** Dice «solo Admin/SuperAdmin/Gerente pueden resolver y eliminar»
    (`RolesPermisosSeeder.cs:720`), pero Gerente no tiene el módulo `tickets` en `modulosGerente` (L584-593), y el bucle le da solo `view`,
    `create`, `update` y `changestatus` (L721-727). Hoy resuelven y eliminan solo SuperAdmin y Administrador.
11 bis. **En una pantalla baja, la X de «Cambio de estado» queda fuera de la vista** (QA del 2026-12-29, a 320×256: zoom grande o teléfono
    acostado). La ventana (`Views/Ticket/_TicketActionModals.cshtml:21-26`) está centrada y no se desplaza: la X de la cabecera quedó fuera de la
    vista y no se pudo tocar, y se cerró con Esc (comprobado en el navegador). Por estar centrada, el pie con «Cerrar» y «Confirmar cambio»
    también tendría que quedar cortado (sin comprobar).

## Notificaciones

12. **La campana se muestra a roles que nunca reciben avisos.** Todos los roles tienen `notificaciones.view`
    (`RolesPermisosSeeder.cs:590,646,665,679,695,716`), pero hoy solo se avisa a SuperAdmin, Administrador y Gerente (caja,
    `Services/CajaService.cs:2287-2296`) a SuperAdmin y Administrador (problemas con el dólar, `Services/Moneda/DolarCotizacionService.cs:630-632`) y solo a SuperAdmin
    (revaluación bloqueada y Mercado Libre: `Services/Moneda/ConversionMonetariaService.cs:197`, `Services/MercadoLibreModoService.cs:564`). Para Vendedor, Cajero, Repositor,
    Técnico y Contador la campana siempre está vacía.
13. **El Gerente recibe avisos de caja que no puede abrir.** Los avisos de apertura y cierre llevan a `/Caja/DetallesApertura` y
    `/Caja/DetallesCierre` (`CajaService.cs:321-325,2311-2325`). `CajaController` pide `caja.view` (`Controllers/CajaController.cs:24`), y
    Gerente no tiene el módulo `caja` (`RolesPermisosSeeder.cs:584-593`). Al tocar el aviso llega a «403 — Acceso Denegado».
14. **Solo se alcanzan los últimos 20 avisos y nada borra los viejos.** La lista pide `?limite=20` (`wwwroot/js/notificaciones.js:124`) y
    no tiene «ver más». `NotificacionService.LimpiarNotificacionesAntiguasAsync` (`Services/NotificacionService.cs:283`) no se llama desde
    ningún lado.
15. **«Eliminar» borra el aviso sin confirmar** (`notificaciones.js:96-113`). Mismo caso que U-03, en la campana.

## Notas rápidas

16. **Las notas no se pueden corregir.** La API tiene `PUT` (`Controllers/NotaRapidaApiController.cs:100`), pero `notas-rapidas.js` no lo
    usa y no hay botón para editar. Para cambiar una coma hay que borrar la nota, sin confirmación (U-03), y escribirla de nuevo.
17. **No hay botón de guardar.** Se guarda solo con Enter (`notas-rapidas.js:234-236`), y la única pista es el placeholder («Escribí una
    nota y Enter para guardar…», `Views/Shared/_NotasRapidasContenido.cshtml:17`). En el celular, sin comprobar, no está claro que la
    tecla del teclado guarde. Shift + Enter, para cambiar de renglón, no existe en el teclado del celular.
18. **Un mensaje de error habla del servidor.** Ante un 404 dice «(el servidor no tiene esta función: reiniciá la aplicación)»
    (`notas-rapidas.js:31`). El usuario no puede reiniciar nada: debería decir que avise a quien administra el sistema.
19. **Precisión para U-03.** El checklist entero se borra con el tacho, no con una X (`notas-rapidas.js:116`, ícono `delete`). La nota y
    el ítem sí usan la X (L81, L94).

## Inicio

20. **El Inicio se llama «Dashboard» y no hay cómo volver con un nombre.** El título de la pantalla y su `h1` dicen «Dashboard», en inglés
    (`Views/Dashboard/Index.cshtml:5,65`), y la página de acceso denegado ofrece «Volver al Dashboard»
    (`Areas/Identity/Pages/Account/AccessDenied.cshtml:17`). El menú no tiene una entrada «Inicio»: se vuelve solo con el logo, que no
    tiene texto visible (`_Layout.cshtml:116-136`, `title` «TheBuryProject — Inicio»). En el celular, el logo está dentro del menú plegado.
    Se suma a U-02 (otros nombres del Inicio) y a U-47 (título cortado a 390 px).
21. **Los accesos rápidos se ven en mayúsculas.** El texto es «Nueva Venta», pero se muestra «NUEVA VENTA» por CSS
    (`Index.cshtml:120`, `uppercase`), igual que los títulos «Accesos rápidos», «Notas rápidas» y «Actividad reciente» (L112, L632, L641)
    y los cuatro números (L139-173).
    En mayúsculas cuesta más leer, y la guía no puede citarlo tal como se ve. Se suma a U-02.

## Errores de la ayuda

| Id | Guía | Qué dice | Qué pasa | Dónde |
|---|---|---|---|---|
| E-5 | `tres-monedas` | La fila «En la que ves»: «Cada usuario, con el selector del encabezado.» El resumen del catálogo y las palabras clave «visualizacion» y «equivalente» hablan de la misma moneda. | El selector «Ver en» se retiró de `main` en la PR #473 (`Views/Shared/Components/MonedaVisualizacion` ya no existe). La guía describe tres monedas y una ya no se elige. | `Views/Ayuda/Guias/Moneda/_TresMonedas.cshtml:16`; `Helpers/Ayuda/CatalogoAyuda.cs:249-251` |

`AyudaRotulosTests` no lo detecta, porque «En la que ves» no se cita como rótulo con «».
