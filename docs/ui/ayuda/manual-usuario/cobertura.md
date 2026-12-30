# Manual de usuario: matriz de cobertura funcional

**Para qué es.** Lista cada tarea del usuario, módulo por módulo, y dice si tiene artículo, recorrido «Mostrame cómo hacerlo» y verificación. Es la base de las Etapas 3 y 4 del requerimiento «Manual de usuario y ayuda interactiva». Plan: `propuesta.md` (Etapa 1). Lo hecho: [`bitacora.md`](bitacora.md). Problemas de la interfaz: [`usabilidad.md`](usabilidad.md).

**Última actualización:** 2026-12-30 (etapa 3, tanda 2: Ventas, Clientes, Configuración, Ingreso y Mi perfil, Reportes y Mercado Libre). Fuentes: relevamientos 1, 2 y 3 (lectura del código de `task/ayuda-formato`, 50c71015), `Helpers/Ayuda/CatalogoAyuda.cs`, `Views/Ayuda/Guias/**`, `Helpers/NavegacionModulos.cs` y el historial de `docs/ui/UI-REFACTOR-STATUS.md`. Usuarios y Seguridad: el piloto (`task/manual-usuario`, commits 45c58a18, 694bd519 y 95bb2e95, sin push).

**Estado del catálogo hoy:** en `main` (c75b150b, con la tanda 1 de la etapa 3 fusionada por la PR #476), 45 guías, 15 recorridos y 9 diálogos «¿Cómo funciona?» armados con el catálogo, más 4 ayudas viejas con texto propio (Cuentas por pagar, Tesorería, Valoración de stock, Listas de precios). La tanda 2 (`task/manual-tanda4`: Ventas, Clientes, Configuración, Ingreso y Mi perfil, Reportes y Mercado Libre) suma 62 guías, 10 recorridos de tarea y 6 diálogos, y convierte en recorrido de tarea el de pantalla de Nueva venta (`venta-asistente`): 107 guías, 25 recorridos (22 de tarea y 3 de pantalla) y 15 diálogos. Valoración de stock conserva su ayuda vieja por el simulador (sección 9).

## Leyenda

| Columna | Valores |
|---|---|
| Funcionalidad | La tarea, con el verbo y los nombres exactos de la interfaz entre «». |
| Pantalla | `Controller/Acción`, pestaña (`?tab=`) o ventana. |
| Permiso | `modulo.accion` de `Data/Seeds/RolesPermisosSeeder.cs`. `edit` y `update` son el mismo permiso (`Helpers/PermissionAliasHelper.cs`): se escribe `update`. «+ turno»: exige además un turno de caja propio abierto. «con sesión»: cualquier usuario que entró. |
| Artículo | Clave de `CatalogoAyuda.Guias` · «Parcial: clave — qué falta» · «—». Una **ayuda vieja** (diálogo con texto propio, fuera del catálogo) no cuenta como artículo. |
| Recorrido | Clave de `CatalogoAyuda.Recorridos`: de pantalla (`venta-asistente`, `moneda-cotizaciones`, `inventario-productos`) o de tarea («Mostrame cómo hacerlo», desde el piloto de Seguridad) · «Propuesto (tarea)»: recorrido de tarea «Mostrame cómo hacerlo» · «No requiere: motivo». Motivos válidos: irreversible o destructiva (el recorrido nunca acompaña hasta confirmarla), uno o dos pasos evidentes, solo consulta, pantalla interna. Un formulario cuyo último botón no se deshace sí puede tener recorrido: acompaña hasta ese botón y no lo toca. |
| Verificado | «Sí — prueba o QA y fecha» · **P-cat**: «Parcial — anclas y permisos por `AyudaCatalogoTests`; texto sin verificar contra la pantalla» (en una guía sin recorrido, permisos y pantallas) · **P-inv**: P-cat más la QA del 2026-12-28 en la previsualización, que contrastó el ajuste «Conté el stock» con «Queda en 0» y su confirmación, la alerta que genera, «Generar alertas ahora» y los enlaces del panel «Producto» · **Sí — QA-seg**: QA del 2026-12-29 en la instancia sintética `:5356`, a 390, 768, 1366 y 1920 px, informada por el coordinador: el recorrido de punta a punta, la lista «¿Qué querés hacer?» y el artículo contra la pantalla, sin guardar nada; más `AyudaRotulosTests` y `AyudaCatalogoTests`. Sin lector de pantalla real · **Sí — QA-t3**: QA del 2026-12-29 en la instancia sintética `:5358` (etapa 3, tanda de Cajas, Documentos y el Inicio): el recorrido de punta a punta a 1366, con los pasos que se tocan también a 390 y a 320×256, sin guardar nada; los nombres del artículo, por `AyudaRotulosTests`; el texto completo del artículo, sin comparar paso por paso con la pantalla. Para probar se crearon en esa base una caja y un ticket, que se pasó a «En curso» · «No». · **Sí — QA-t4**: QA del 2026-12-30 en la instancia sintética `:5358` (etapa 3, tanda de Ventas, Clientes, Mercado Libre y Configuración): el recorrido de punta a punta a 1366 y a 390 («Plantillas de contrato», solo a 1366), sin guardar nada; los nombres del artículo, por `AyudaRotulosTests`; el texto completo del artículo, sin comparar paso por paso con la pantalla. Para probar se creó en esa base una venta con «Completar después» y se le dio un rato a Administrador el permiso `configuracion.update`, que después se quitó · **Parcial — QA-t4**: lo mismo, hasta el paso que necesita datos que la base de prueba no tiene; ahí el recorrido avisa que no encuentra el elemento y termina · **Sí — QA-t5**: QA del 2026-12-30 en la instancia sintética `:5358` (etapa 3, tanda de Inventario, Proveedores, Dólar, «Para empezar» y los recorridos nuevos de Clientes): el recorrido de punta a punta a 1366 y a 390, sin guardar ni confirmar nada; el de la pantalla del dólar, en sus cuatro vistas; los nombres del artículo, por `AyudaRotulosTests`; el texto completo del artículo, sin comparar paso por paso con la pantalla. Para probar se crearon en esa base una lista de precios, una factura de proveedor y un origen de fondos, y la orden de prueba se pasó a «Confirmada» |
| Pendiente | Lo que falta. «Piloto»: entra en la Etapa 2. U-nn y E-n remiten a `usabilidad.md`. «— (U-nn, aparte)»: nada pendiente en la ayuda; la guía ya explica ese problema de la interfaz, que sigue informado aparte. |

## 1. Para empezar (inicio)

Módulo general de la ayuda (`CatalogoAyuda.ModuloGeneral`): sin permisos, lo ve cualquiera con sesión, salvo la guía común de planillas, que pide los permisos del menú «Importar / Exportar». Entrar y salir: sección 14.

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Moverse con el menú lateral y las pestañas de cada módulo (plegar el menú; botón de menú en el teléfono) | `_Layout`, `_ModuloTabs` | con sesión | primeros-pasos | `menu-y-encabezado` (de pantalla, empieza en `Ayuda/Index`; pasos «El menú», «El menú en el celular», «Achicar el menú», «Dónde estás») | Sí — QA-t5 | — |
| Reconocer la barra de arriba: el nombre de la pantalla, el dólar, la campana, «Notas rápidas», «Incidentes», «¿Cómo funciona?» y tu usuario | `_Layout`, `DolarCotizacion/Encabezado` | con sesión (la campana, `notificaciones.view`; «Incidentes», `tickets.view`) | primeros-pasos (sección «La barra de arriba», nueva) | `menu-y-encabezado` (pasos 4 a 10) | Sí — QA-t5 | — |
| Pedir ayuda: «¿Cómo funciona?», «Recorrer esta pantalla» y el centro de ayuda con su buscador | `#btn-ayuda` de `_Layout`, `Ayuda/Index`, panel general | con sesión | primeros-pasos | No requiere: uno o dos pasos evidentes | P-cat | — |
| Imprimir o guardar en PDF el manual: «Manual para imprimir» → «Imprimir o guardar como PDF»; «Imprimir esta guía» | `Ayuda/Manual`, `Ayuda/Guia` | con sesión | primeros-pasos | No requiere: uno o dos pasos evidentes | Parcial — `AyudaManualHttpTests` y PDF con Playwright (2026-12-29); texto sin verificar contra la pantalla | — |
| Saber por qué no ves un módulo, un botón o una guía | todas | con sesión | primeros-pasos | No requiere: solo consulta | P-cat | — |
| Importar y exportar con una planilla: «Importar / Exportar» → «Exportar a Excel» o «Exportar en CSV»; «Importar planilla…» → «Bajá la planilla», «¿Qué columnas?», «Elegí el archivo» → «Subir y revisar» → «Aplicar la planilla» o «Descartar la planilla»; «Importar precios…»; «Importar stock contado…»; «Deshacer la planilla»; el «?» del menú | `PlanillasMenu` de `Cliente/Index`, `Proveedor/Index` y `Catalogo/Index` (Productos, Categorías, Marcas); `Planillas/Lote*` | alguno de `clientes`, `proveedores` o `productos` `.export` / `.importar`, o `movimientos.create`; precios: `productos.export` + `precios.view` + `precios.importar` + `precios.apply`; stock: `movimientos.view` + `movimientos.create` | planillas-importar-exportar | Propuesto (tarea): faltan anclas en el componente compartido `PlanillasMenu/Default.cshtml` | P-cat | Recorrido |

## 2. Inicio y elementos de todas las pantallas

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Consultar el Inicio: indicadores, accesos rápidos («Nueva Venta», «Nuevo Cliente», «Reportes», «Catálogo», «Caja», «Créditos») y cuotas por cobrar (Vencidas / Próximas) | `Dashboard/Index` | `dashboard.view` + el de cada bloque | inicio-panel | `inicio-panel` (de pantalla, 8 pasos) | Sí — QA-t3 | — (U-02, aparte) |
| Reponer desde el Inicio: «Ver alertas», «Reponer» | `Dashboard/Index` → Alertas o Nueva orden | `stock.viewalerts`; `ordenescompra.create` | alertas-de-stock (nombra el Inicio desde la etapa 3); inicio-panel | No requiere: uno o dos pasos evidentes | P-inv | — |
| Ver las notificaciones: «Marcar todas como leídas», «Eliminar» | campana de `_Layout`, `Notificacion/*` | `notificaciones.view` / `update` / `delete` | notificaciones | No requiere: uno o dos pasos evidentes | P-cat | — |
| Anotar en Notas rápidas: Nota o Checklist, Enter guarda, tildar ítems, borrar | panel de `_Layout` (`notas-rapidas.js`) | con sesión | notas-rapidas (en «Para empezar»: no pide permisos) | No requiere: uno o dos pasos evidentes | P-cat | — (U-03, aparte) |
| Reportar una incidencia o mejora: «Incidentes» › «Nuevo» (o el botón flotante, a partir de 1400 px) → «Título», «Tipo», «Descripción», «Agregar archivos» → «Enviar reporte» | `_TicketModal` desde cualquier pantalla | `tickets.create` (+ `tickets.view`) | tickets-reportar | Propuesto (tarea): la ventana se abre en cualquier pantalla y hoy un recorrido empieza en una pantalla fija | Parcial — QA-t3: se mandó un reporte siguiendo el artículo y el aviso coincide; sin recorrido | Recorrido; U-01 |
| Seguir un ticket: pestañas Todos / Pendientes / En curso / Resueltos / Cancelados, filtros, «Ver detalle», «Gestionar», «Reabrir» | `Ticket/Index`, `Ticket/Details/{id}` | `tickets.view` (+ `update` / `changestatus`) | tickets-seguir | No requiere: solo consulta | P-cat | — (U-01, aparte) |
| Resolver un ticket: «En curso» → «Marcar resuelto» → «Descripción» → «Confirmar cambio» | `Ticket/Index?estado=1`, ventana «Cambio de estado» | `tickets.resolve` | tickets-resolver | `tickets-resolver` (empieza en «En curso»; termina antes de «Confirmar cambio») | Sí — QA-t3; Esc con el cursor en la descripción cierra el recorrido y deja la ventana con lo escrito | — |
| Eliminar un ticket: «Eliminar» | `Ticket/*` | `tickets.delete` | tickets-eliminar | No requiere: destructiva | P-cat | — |

«Ver en» (pesos o dólares en el encabezado) se retiró en la PR #473: ya no hay nada que explicar. La guía `tres-monedas` lo describía y se corrigió (E-5 de `usabilidad.md`). La campana, las notas rápidas y los tickets son el módulo «Inicio, avisos y reportes» de la ayuda (`Helpers/Ayuda/Modulos/AyudaTablero.cs`, 7 guías); el diálogo «¿Cómo funcionan los tickets?» (`Views/Ticket/_AyudaTickets.cshtml`) está en `Ticket/Index` y `Details`. El Inicio no tiene diálogo propio: mezcla módulos, así que muestra el panel general con sus guías y «Recorrer esta pantalla».

## 3. Ventas

Pestañas: Ventas · Cotizaciones · Devoluciones (`NavegacionModulos.cs:73-79`). Guías en `Helpers/Ayuda/Modulos/AyudaVentas.cs`. Diálogos «¿Cómo funciona?»: `Views/Venta/_AyudaVenta.cshtml` (Nueva venta, Completar venta, listado, detalle y Facturar), `Views/Cotizacion/_AyudaCotizacion.cshtml` y `Views/Devolucion/_AyudaDevolucion.cshtml`. `Venta/Confirmacion` sigue sin diálogo (`VentaCircuitoPermisosHttpTests`). Anclas `data-ayuda-ancla`: cotizador, listado de ventas, detalle y Completar venta.

### Ventas

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Hacer una venta: «Productos», «Cliente», «Entrega», «Formas de pago» → «Cobrar ahora» o «Completar después» («Guardar y continuar» si no cobrás) | `Venta/Create` (cotizador) | `ventas.create`; «Cobrar ahora»: `ventas.confirm` + `cotizaciones.create` y `convert`; descuentos: `ventas.discount` | hacer-una-venta | `venta-asistente` (de tarea) | Sí — QA-t4 | E-1; sin los permisos de Cotizaciones se ve el asistente por pasos y el recorrido no aplica |
| Cobrar en el momento: ventana «Revisá antes de cobrar» → «Confirmar y cobrar» | `Venta/Create` | `ventas.confirm` + turno | hacer-una-venta | No requiere: irreversible (`venta-asistente` termina antes de «Cobrar ahora») | P-cat | — |
| Completar una venta guardada: filtro «Por confirmar» → «Completar venta» → Productos y cliente, Forma de pago, Entrega, Revisar y confirmar → «Guardar sin confirmar», «Guardar venta», «Guardar cambios» o «Confirmar y cobrar» | `Venta/Edit/{id}` | `ventas.update` o `ventas.editdraft` | completar-una-venta | `venta-completar` (desde `Venta/Index`) | Sí — QA-t4 | U-05 |
| Confirmar, cobrar y facturar: «Confirmar sin facturar», «Confirmar, cobrar y facturar», «Confirmar y cobrar» o «Confirmar y generar cuotas»; en Completar venta, la casilla «Facturar ahora» | `Venta/Confirmacion/{id}`; paso 4 de `Venta/Edit` | `ventas.confirm` + turno; facturar: `ventas.invoice` | confirmar-cobrar-facturar | No requiere: irreversible | P-cat | E-2; U-05, U-09; `Venta/Confirmacion` sin diálogo propio |
| Facturar después o reimprimir: «Facturar» → «Emitir factura»; «Imprimir factura»; «Imprimir este detalle» | `Venta/Facturar/{id}`, `Venta/Details/{id}` | `ventas.invoice` | facturar-una-venta | No requiere: uno o dos pasos evidentes | P-cat | — |
| Buscar y filtrar ventas: «Buscar», «Más filtros», Todas / Por autorizar / Por confirmar / Por entregar, «Entregas cerradas»; en la fila, «Ver» y «Más» | `Venta/Index` | `ventas.view` | buscar-ventas | No requiere: solo consulta | P-cat | — |
| Autorizar o rechazar una venta: «Autorizar», «Rechazar» | `Venta/Details/{id}` (`?accion=autorizar` o `rechazar`) | `ventas.authorize` / `ventas.reject` | autorizar-una-venta | No requiere: uno o dos pasos evidentes («Rechazar» es definitivo) | P-cat | — |
| Vender a crédito personal: «Crédito personal» → «Seguir con el crédito» → «Vencimiento de la primera cuota» → «Generar contrato» → «Confirmar venta»; o en Completar venta «Elegir las cuotas» → «Guardar las cuotas» → «Generar contrato de venta» | ventana «Venta con crédito personal», paso Forma de pago de `Venta/Edit`, `Credito/ConfigurarVenta` | `creditos.configure`; confirmar: `ventas.confirm` | vender-a-credito | Propuesto (sigue después de guardar la venta) | P-cat | Recorrido; U-11 |
| Seguir el envío: «Cambiar estado del envío» (Pendiente → Preparando → Despachado → En camino → Entregado; «Entrega fallida», Reprogramado, Cancelado); filtro «Por entregar», «Entregas cerradas» | `Venta/Details/{id}?accion=envio` | `ventas.update` + turno | seguir-un-envio | No requiere: uno o dos pasos evidentes | P-cat | — |
| Recibir dólares billete de una venta en efectivo en pesos ya cobrada: «Recibir dólares billete», «Completar cobro en dólares», «Se cobró en pesos: descartar» | `Venta/Details/{id}` → `CajaDolares/Recibir` | `caja.movements` + `caja.dolares` | recibir-dolares-de-una-venta | No requiere: irreversible (mueve la caja) | P-cat | Fuera del diálogo de `Venta/Details` (pruebas) |
| Corregir una venta facturada: «Anular factura» → «Cancelar venta» («Es definitivo»); el stock vuelve | `Venta/Details/{id}` (`?accion=anular-factura` o `cancelar`) | anular: `ventas.invoice`; cancelar: `ventas.cancel` + turno | anular-o-cancelar-una-venta | No requiere: irreversible | P-cat | — |
| Abrir la caja desde Ventas cuando no hay turno: «Abrir caja», «Crear caja» | aviso de `Venta/Index` → `Caja/Abrir` | `caja.open` / `caja.create` | hacer-una-venta | No requiere: uno o dos pasos evidentes (la tarea vive en Cajas) | P-cat | Enlazar «Abrir una caja» |

### Cotizaciones

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Guardar una cotización para un cliente: el mismo formulario que Nueva venta → «Guardar cotización» (o «Cobrar ahora») | `Cotizacion/Index` | `cotizaciones.create` | guardar-una-cotizacion | `cotizacion-guardar` (de tarea) | Sí — QA-t4 | U-07 |
| Buscar cotizaciones guardadas: «Buscar», «Más filtros», Todas / Vigentes / Por vencer / Vencidas / Pasadas a venta / Canceladas | `Cotizacion/Listado` | `cotizaciones.view` | buscar-cotizaciones | No requiere: solo consulta | P-cat | — |
| Pasar una cotización a venta: «Pasar a venta» → «Ver la venta» | `Cotizacion/Detalles/{id}` | `cotizaciones.convert` | cotizacion-a-venta | No requiere: uno o dos pasos evidentes | P-cat | — |
| Imprimir, descargar o numerar el presupuesto: «Más acciones» › «Imprimir», «Descargar PDF», «Emitir presupuesto numerado» | `Cotizacion/Detalles/{id}` | `cotizaciones.view`; numerar: `documentos.generate` | imprimir-una-cotizacion | No requiere: uno o dos pasos evidentes | P-cat | — |
| Cancelar una cotización: «Cancelar cotización» | `Cotizacion/Detalles/{id}` | `cotizaciones.cancel` | cancelar-una-cotizacion | No requiere: irreversible | P-cat | — |

### Devoluciones

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Devolver productos de una venta: en la venta, «Más» › «Devolver productos» → qué devuelve, cómo se resuelve («Nota de crédito», «Reembolso en efectivo», «Cambio por el mismo producto», «Cambio por otro producto»), motivo → «Registrar devolución» | ventana desde `Venta/Index` o `Venta/Details` | `devoluciones.create` + turno; venta Confirmada, Facturada o Entregada, de 30 días o menos | devolver-productos | Propuesto (la opción depende de la fila) | P-cat | Recorrido; U-06, U-08 |
| Aprobar y completar una devolución: «Aprobar» → «Completar» (mueve caja y stock); «Crear reclamo al proveedor»; «Vincular comprobante fiscal» | `Devolucion/Detalles/{id}` | `devoluciones.approve` / `complete`; `rmas.create`; `notascredito.linkfiscal` | aprobar-completar-devolucion | No requiere: irreversible («Completar») | P-cat | — |
| Rechazar o anular una devolución: «Rechazar devolución», «Cancelar por error de carga» | `Devolucion/Detalles/{id}` | `devoluciones.reject` (las dos) | rechazar-cancelar-devolucion | No requiere: irreversible | P-cat | U-08 |
| Buscar devoluciones y garantías: «Buscar», «Más filtros», filtros rápidos, Garantías, «Descargar planilla», «Nueva devolución» | `Devolucion/Index` (`?tab=garantias`) | `devoluciones.view` | buscar-devoluciones | No requiere: solo consulta | P-cat | — |
| Consultar y usar las notas de crédito: «Con saldo», «Anteriores»; se usan como forma de pago | `Devolucion/NotasCredito` | `notascredito.view` | notas-de-credito | No requiere: solo consulta | P-cat | — |

## 4. Clientes

Pestañas: Clientes · Créditos · Cobranza y mora (Panel · Clientes en mora · Alertas · Registro de procesos) · Documentación (`NavegacionModulos.cs:81-96`). En la ayuda es el módulo «Clientes» (`Helpers/Ayuda/Modulos/AyudaClientes.cs`): 18 guías (17 de esta sección y la de Calidad de datos, sección 12) y 3 recorridos de tarea, que empiezan en el listado de su pestaña porque las demás pantallas necesitan saber de qué crédito, cliente o documento se trata. El diálogo «¿Cómo funciona Clientes?» (`Views/Cliente/_AyudaClientes.cshtml`, lista «¿Qué querés hacer?» en cinco grupos) está en las pantallas de las cuatro pestañas y en las de Calidad de datos, salvo `Mora/ConfiguracionExpandida` y la configuración del crédito de una venta.

### Clientes

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Dar de alta un cliente: «Nuevo cliente» → Personales · Cónyuge · Contacto · Laboral · Crédito, con «Anterior» / «Siguiente» → «Crear cliente» | panel de `Cliente/Index` | `clientes.create`; pestaña Crédito: `clientes.configurecredit` | clientes-alta | `clientes-alta` (de tarea, hasta «Siguiente») | Sí — QA-t5 | U-13 |
| Buscar un cliente y leer su ficha: búsqueda en vivo, «Más filtros»; ficha con Resumen · Crédito · Documentación · Datos; «Imprimir» | `Cliente/Index`, `Cliente/Details/{id}` | `clientes.view` | clientes-buscar-ficha | No requiere: solo consulta | P-cat | — |
| Modificar los datos de un cliente: «Editar» o «Editar cliente» | panel de `Cliente/Index` («Editar» en la fila); `Cliente/Edit/{id}` | `clientes.update` | clientes-modificar | `clientes-modificar` (de tarea, desde el listado, hasta «Guardar cambios») | Sí — QA-t5 | U-13 |
| Revisar el crédito del cliente: «Recalcular aptitud», «Actualizar BCRA», «Asignar puntaje manual», «Asignar garante», «Límites por puntaje» | ficha › Crédito; `Cliente/Index` («Límites por puntaje») | `clientes.update`, `clientes.consultbcra`, `clientes.managecreditlimits` | clientes-revisar-credito | No requiere: uno o dos pasos evidentes | P-cat | — |
| Cargar las referencias: «Agregar», «Registrar verificación», «Dar de baja» | ficha del cliente | `clientes.update` | clientes-referencias | No requiere: uno o dos pasos evidentes (la baja no se deshace) | P-cat | — |
| Completar los datos del contrato: «Completar datos del cliente» | ventana desde `Credito/ConfigurarVenta`; enlace desde `ContratoVentaCredito/Preparar` | `clientes.update` | clientes-datos-contrato | Propuesto (dentro de «Vender a crédito personal»): empieza en una venta concreta | P-cat | Recorrido |
| Actuar sobre clientes marcados: casillas → «Exportar», «Desactivar», «Reactivar», «Quitar marcas», «Dar de baja» | `Cliente/Index` | `clientes.export` / `update` / `delete` | clientes-marcados | No requiere: afecta a muchos registros a la vez | P-cat | — |
| Importar o exportar clientes con planilla: «Importar / Exportar» → «Importar planilla…» → «Subir y revisar» → «Aplicar la planilla» o «Descartar la planilla» | menú `PlanillasMenu` de `Cliente/Index` | `clientes.importar` / `clientes.export` | planillas-importar-exportar (y el «?» del menú) | No requiere: afecta a muchos registros a la vez | P-cat | — |
| Dar de baja un cliente: «Dar de baja cliente» → casilla «Confirmo…» → «Dar de baja al cliente» («No se puede deshacer») | `Cliente/Delete/{id}`; ficha › «Zona sensible» | `clientes.delete` | clientes-baja | No requiere: irreversible | P-cat | — (U-12, aparte) |

### Créditos

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Consultar la cartera y las cuotas vencidas: «Buscar», filtros, «Cartera» / «En mora», «Ver cuotas», «Imprimir» del crédito | `Credito/Index`, `Credito/Details/{id}` (`Credito/CuotasVencidas` sin enlace) | `creditos.view` | clientes-creditos-consultar | No requiere: solo consulta | P-cat | — (U-nuevo-1, aparte) |
| Pagar o adelantar cuotas: «Pagar cuota», «Pagar cuota vencida», «Pagar» o «Adelantar» → monto o «Pagar total», medio de pago → vista previa → «Confirmar pago» o «Registrar adelanto»; varias cuotas: «Seleccionar» → «Registrar pago» | `Credito/PagarCuota`, `Credito/AdelantarCuota`, tarjeta del cliente en `Credito/Index` | `cobranzas.payinstallment` + caja abierta | clientes-pagar-cuota | `clientes-pagar-cuota` (`Credito/Index` → tarjeta → el crédito → «Ver detalle del crédito» → «Pagar cuota»; termina antes de «Confirmar pago») | Sí — QA-t4 | — (U-nuevo-2, aparte) |
| Aplicar o anular un punitorio: «Consultar» → «Confirmar aplicación» / «Anular aplicación» → «Confirmar anulación» | `Credito/Details/{id}` | `cobranzas.applyfine` / `cobranzas.revertfine` | clientes-punitorio | No requiere: uno o dos pasos evidentes (anular no se deshace) | P-cat | — (U-nuevo-4, aparte) |
| Aprobar o rechazar un crédito viejo (estado Solicitado): «Aprobar», «Rechazar» | `Credito/Details/{id}` | `creditos.approve` | clientes-aprobar-cancelar-credito | No requiere: uno o dos pasos evidentes | P-cat | — (U-10, aparte) |
| Cancelar un crédito: «Cancelar crédito» → «Motivo de cancelación» → «Confirmar cancelación» | `Credito/Details/{id}` | `creditos.approve` | clientes-aprobar-cancelar-credito | No requiere: irreversible | P-cat | — |

### Cobranza y mora

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Seguir la mora: Panel, Clientes en mora, Alertas y Registro de procesos; «Ejecutar proceso ahora», filtros, «Marcar leída», «Resolver» | `Mora/Index`, `ClientesMora`, `Alertas`, `Logs` | `cobranzas.viewarrears` + `mora.view`; acciones: `mora.manage` | clientes-mora-seguir | No requiere: solo consulta | P-cat | — |
| Gestionar a un cliente en mora: «Registrar contacto», «Registrar promesa», «Crear acuerdo» → «Activar» / «Marcar incumplido»; «Registrar pago» | `Mora/FichaCliente/{id}` | `mora.manage`; pago: `cobranzas.payinstallment` | clientes-mora-gestionar | `clientes-mora-promesa` (`Mora/ClientesMora` → «Ver ficha» → «Registrar promesa»; termina antes de «Guardar promesa») | Parcial — QA-t4: hasta «Abrí la ficha»; la base de prueba no tiene clientes en mora | QA del recorrido con un cliente con alerta activa |
| Cancelar un acuerdo de pago: «Cancelar» | `Mora/FichaCliente/{id}` | `mora.manage` | clientes-mora-gestionar | No requiere: irreversible | P-cat | — |

### Documentación

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Buscar y revisar documentos de clientes: filtros, «Ver documentos», «Ver», «Descargar» | `DocumentoCliente/Index`, `Details` | `clientes.viewdocs` | clientes-documentos-buscar | No requiere: solo consulta | P-cat | — |
| Subir, verificar, rechazar o reemplazar un documento: «Subir documento», «Verificar», «Rechazar», «Reemplazar» | ventana de `DocumentoCliente/Index`, `Upload`, `Details`; ficha › Documentación | `clientes.uploaddocs` / `verifydocs` / `rejectdocs` | clientes-documentos-subir | `clientes-documentos-subir` (`DocumentoCliente/Index` → «Subir documento»; termina antes de subir) | Sí — QA-t4 | — |
| Eliminar un documento: «Eliminar» | `DocumentoCliente/Details`, fila del documento | `clientes.deletedocs` | clientes-documentos-subir | No requiere: irreversible | P-cat | — |

La configuración de la mora está en la sección 12.

## 5. Cajas

Una pantalla (`Caja/Index`) y sus páginas. En la ayuda es el módulo «Cajas» (`Helpers/Ayuda/Modulos/AyudaCaja.cs`): 8 guías y 4 recorridos de tarea, que empiezan en `Caja/Index` porque las demás páginas necesitan saber de qué caja o turno se trata. El diálogo «¿Cómo funciona la caja?» (`Views/Caja/_AyudaCaja.cshtml`, lista «¿Qué querés hacer?» en dos grupos) está en Index, Abrir, RegistrarMovimiento, DetallesApertura, Cerrar, Historial, Cheques y DetallesCierre.

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Abrir una caja: «Caja a abrir», «Fondo inicial» (con atajos), «Fondo en dólares billete», «Observaciones» → «Abrir caja» | `Caja/Abrir` | `caja.open`; dólares: `caja.dolares` | caja-abrir | `caja-abrir` (`Caja/Index` → «Abrir»; termina antes de «Abrir caja») | Sí — QA-t3, con una caja nueva: «1 de 5» a «5 de 5», con los dos pasos opcionales (último cierre y dólares) saltados sin cortar la cuenta | — |
| Registrar un ingreso o un egreso: «Movimiento» o «Nuevo movimiento» → Ingreso / Egreso, «Concepto», «Monto», «Referencia», «Descripción» → «Registrar ingreso» / «Registrar egreso» | `Caja/RegistrarMovimiento` | `caja.movements` | caja-registrar-movimiento | `caja-registrar-movimiento` (termina antes de registrar: un movimiento no se borra) | Sí — QA-t3 | — |
| Seguir el turno: «Ver turno» → Resumen · Ventas · Movimientos · Conciliación · Auditoría; «Imprimir» | `Caja/DetallesApertura/{id}` | `caja.view` | caja-seguir-turno | `caja-seguir-turno` (de tarea: empieza tocando «Ver turno») | Sí — QA-t3 (a 1366) | — |
| Cerrar la caja con arqueo: «Cerrar caja» → «Efectivo real contado» o «Contar por denominación», «Justificación», dólares billete → «Cerrar caja» («El cierre es irreversible») | `Caja/Cerrar` | `caja.close` | caja-cerrar | `caja-cerrar` (acompaña hasta «Cerrar caja» y no lo toca: «cerrás vos») | Sí — QA-t3 (a 1366; la caja siguió abierta) | — |
| Resolver un turno vencido: «Ver turnos vencidos» → cerrar el turno del día anterior (sin cerrar, bloquea ventas, cuotas y movimientos) | aviso de `Caja/Index` | `caja.close` | caja-turno-vencido | No requiere: uno o dos pasos evidentes (después es el cierre) | P-cat | Verificar con un turno vencido: la base sintética no tiene ninguno |
| Operar dólares billete en el turno: movimiento, «Trasladar», «Recibir», «Anular», «Descartar»; un cobro pendiente bloquea el cierre | `Caja/DetallesApertura/{id}`, `CajaDolares/*` | `caja.movements` + `caja.dolares` («Descartar»: solo `caja.movements`) | caja-dolares-billete | No requiere: irreversible («Anular», «Descartar») | P-cat | — |
| Crear, editar, eliminar o reactivar una caja: «Nueva caja», «Editar», «Eliminar», «Reactivar» | «Tus cajas» en `Caja/Index` | `caja.create` / `update` / `delete` | caja-administrar | No requiere: uno o dos pasos evidentes (eliminar es destructiva) | Parcial — QA-t3: se creó una caja con «Código», «Nombre» y «Crear caja», como dice el artículo | — (U-14, U-15, aparte) |
| Consultar cierres y cheques: «Historial de cierres», «Cheques recibidos», filtros, «Ver detalle», «Imprimir» | `Caja/Historial`, `DetallesCierre`, `Cheques` | `caja.view` | caja-historial-cheques | No requiere: solo consulta | P-cat | — |

## 6. Documentos

Una pantalla (`Documento/Index`) y el componente de documentos de cada operación. En la ayuda es el módulo «Documentos» (`Helpers/Ayuda/Modulos/AyudaDocumentos.cs`): 3 guías, sin recorridos. El diálogo «¿Cómo funcionan los documentos?» (`Views/Documento/_AyudaDocumentos.cshtml`) está en `Documento/Index`; en la venta, el crédito y la cotización las guías se ofrecen en el panel general.

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Buscar y reimprimir un documento emitido: Todos / Pendientes de firma / Finalizados / Anulados, «Número o cliente», «Más filtros», «Ver», «Imprimir» | `Documento/Index` | `documentos.view` / `reprint` | documentos-buscar-reimprimir | No requiere: solo consulta | P-cat; el diálogo, visto a 390 (QA-t3) | — |
| Imprimir y firmar los documentos de una operación: «Generar pendientes», «Imprimir el paquete» o «Ver juntos», «Reimprimir», «Registrar firma» | componente `DocumentosOperacion` (venta, crédito, cotización) | `documentos.generate` / `reprint` / `sign` | documentos-imprimir-firmar | Propuesto (tarea): tiene que empezar en una operación concreta, y hoy un recorrido empieza en una pantalla que no necesita saber cuál | P-cat | Recorrido, cuando un recorrido pueda empezar en la operación |
| Regenerar o cancelar un documento: «Regenerar», «Cancelar documento» | `DocumentosOperacion` | `documentos.generate` / `cancel`; uno firmado: además `documentos.regeneratesigned` (`Views/Shared/Components/DocumentosOperacion/Default.cshtml:87-90`, `ViewComponents/DocumentosOperacionViewComponent.cs:101`) | documentos-regenerar-cancelar | No requiere: irreversible | P-cat | — |

«Configurar plantillas y reglas» lleva a Configuración › Documentos (sección 12).

## 7. Inventario

Pestañas: Productos · Alertas · Movimientos · Categorías y marcas · Listas de precios (`NavegacionModulos.cs:104-124`). Diálogo «¿Cómo funciona Inventario?» (`Views/Catalogo/_AyudaInventario.cshtml`, lista «¿Qué querés hacer?» con Productos · Stock · Precios) en todas las pestañas de `/Catalogo`, en `CambiosPrecios/Index`, `Simular` y `Preview`, y en la ficha y las unidades de un producto. Listas de precios conserva su ayuda vieja (`_ListaPrecioAyuda`) por los campos y el simulador; «Lo básico» y «¿Qué precio se usa?» muestran ahora las guías del catálogo.

### Productos

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Buscar y consultar un producto: «Buscar», «Más filtros», Activos / Stock bajo / Agotados / Inactivos, «Columnas»; panel «Producto» con «Ver» | `Catalogo/Index?tab=productos`, `#modal-ver-producto` | `productos.view` | buscar-un-producto | `inventario-productos` (de pantalla) | Sí — QA-t5 | — (E-3 corregido; el paso está en `AyudaInventario.cs:86`) |
| Cargar un producto: «Nuevo producto» → «Lo esencial», «Costos adicionales e IVA», «Cuotas y crédito personal», «Descripción y características» → «Guardar producto» | ventana CreateAjax | `productos.create` | cargar-un-producto | `inventario-cargar-producto` (hasta «Guardar producto», sin tocarlo); también el paso «Nuevo producto» de `inventario-productos` | Sí — QA-t5; Esc con el cursor en un campo del panel cierra el recorrido y deja el panel con lo escrito | — |
| Modificar un producto: «Editar» → «Guardar cambios»; estrella y % de comisión en la fila | ventana EditAjax; fila | `productos.update` | cargar-un-producto | Propuesto (el de cargar, sobre «Editar»: mismas anclas) | P-cat | Recorrido de tarea |
| Cambiar el precio de un producto o revertir un cambio: «Más» › «Cambiar precio» → «Guardar cambios»; panel «Producto» › «Cambios de precio» › «Revertir» | fila y panel «Producto» | `productos.update` + `precios.apply`; revertir: `precios.revert` | cambiar-precio-de-un-producto | No requiere: uno o dos pasos evidentes | P-cat | — |
| Aumentar precios de muchos productos: marcar → «Aumentar precios (n)» → alcance, «Porcentaje» o «Monto fijo», redondeo, motivo → «Ver cómo quedan» → «Aplicar» → «Deshacer» | `#modal-aumento-precios` | se ve con `precios.simulate`; aplicar: `precios.apply`; deshacer: `precios.revert` | aumentar-precios | `inventario-productos` (paso «Aumentar precios»); Propuesto (aumentar precios, hasta «Ver cómo quedan») | P-cat | Recorrido de tarea; U-16 |
| Dejar de vender o eliminar un producto: «Activo»; «Más» › «Eliminar producto…» (se bloquea con stock o con una orden abierta) | ventana Editar; fila | `productos.update` / `productos.delete` | cargar-un-producto | No requiere: irreversible | P-cat | — |
| Gestionar unidades con número de serie: «Stock y unidades» → «Gestionar unidades» → «Agregar unidades» («Previsualizar» → «Confirmar carga»), «Gestionar» («Reintegrar a stock», «Dar de baja», «Marcar faltante», «Finalizar reparacion»), «Conciliar stock», «Activar trazabilidad» / «Desactivar trazabilidad» | `Producto/Inventario/{id}`, `Producto/Unidades`, `UnidadesGlobal` | `productos.update` (+ `movimientos.create`) | unidades-con-numero-de-serie | Propuesto (agregar unidades, desde Productos; pestañas sin `?tab=`) | P-cat | Recorrido de tarea (U-18 y U-23, aparte) |
| Importar o exportar con planilla: «Importar / Exportar» → «Exportar a Excel» o CSV; «Importar planilla…», «Importar precios…», «Importar stock contado…» → «Subir y revisar» → «Aplicar…»; «Descartar la planilla», «Deshacer la planilla», «Armar el lote de precios» | menú `PlanillasMenu`; `Planillas/*` | según el maestro (`productos.importar` / `export`, `precios.importar`…) | planillas-importar-exportar (y el «?» del menú) | Propuesto (el de la guía común) | P-cat | Recorrido; U-22 |
| Publicar un producto en Mercado Libre: «Más» › «Crear borrador en Mercado Libre…» → «Crear borrador» | fila | `mercadolibre.sync` | producto-a-mercado-libre | No requiere: uno o dos pasos evidentes (sigue en Mercado Libre › Borradores) | P-cat | — |

### Alertas, Movimientos y Categorías y marcas

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Atender las alertas de stock: Pendientes, Críticas; «Ajustar stock», «Resolver», «Más» › «Generar orden de compra», «Marcar en proceso», «Ignorar…»; «Generar alertas ahora» | `Catalogo/Index?tab=alertas`, `AlertaStock/*` | `stock.viewalerts`; acciones: `stock.adjust` | alertas-de-stock | `inventario-productos` (paso «Alertas») | P-inv | U-17 |
| Ajustar el stock: «Registrar ajuste» o «Más» › «Ajustar stock» → «Entró mercadería», «Salió mercadería» o «Conté el stock» → «Registrar ajuste» → «Registrar movimiento» | ventana `_AjusteStockModal` | `movimientos.view` + `movimientos.create` | ajustar-stock | `inventario-ajustar-stock` (desde la fila, hasta «Registrar ajuste», sin tocarlo); también el paso «Registrar ajuste» de `inventario-productos` | Sí — QA-t5 | — |
| Ver los movimientos y el Kardex: «Filtrar», «Unidades físicas», «Historial»; Kardex «Imprimir / PDF» | `Catalogo/Index?tab=movimientos`, `MovimientoStock/*` | `movimientos.view` | ajustar-stock | No requiere: solo consulta | P-cat | — |
| Cargar categorías y marcas: «Nueva categoría» / «Nueva marca», «Editar», «Activa», «Eliminar…», «Importar / Exportar» | `Catalogo/Index?tab=categorias` y `?tab=marcas` | `categorias.*`, `marcas.*` | categorias-y-marcas | `inventario-productos` (paso «Categorías o marcas») | P-cat | — (U-21, aparte) |

### Listas de precios

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Crear, editar o dar de baja una lista de precios: «Nueva lista», «Editar», «Dar de baja…» (conserva los precios) | `ListaPrecio/*` | `precios.create` / `update` / `delete` | listas-de-precios (también en «Lo básico» de la ayuda vieja) | `inventario-crear-lista` (hasta «Crear lista», sin tocarla) | Sí — QA-t5, con una lista creada en esa base para el lote | «Los campos» y «Simulador» siguen con texto propio: decidir (notas) |
| Fijar el precio de un producto en una lista: «Precios» → «Buscar» → «Fijar precio»; «Historial» → «Exportar Excel» | `ListaPrecio/Precios`, `FijarPrecio`, `CambiosPrecios/Historial` | `precios.view` / `precios.apply`; historial: `precios.history` | listas-de-precios; qué precio se cobra: que-precio-se-cobra | No requiere: uno o dos pasos evidentes | P-cat | — («Planilla de la lista», en la guía común de planillas) |
| Cambiar precios por lotes: «Nueva simulación» → «Simular» → «Autorizar» («Aprobar lote» o «Rechazar lote») → «Aplicar precios» → «Revertir»; «Cancelar lote» | `CambiosPrecios/*` | `precios.simulate` / `approve` / `apply` / `revert` | cambios-por-lotes | `inventario-simular-lote` (hasta «Simular», sin tocarlo) | Sí — QA-t5 | — (U-19 y U-20, aparte) |
| Cargar precios en dólares por producto: «Ir a Precios en dólares» o «Ver precios por producto» → «Editar» → «Guardar precios base»; el botón «Guardar» de cada lista y de «Envío y armado» | `PreciosDolares/*` | `precios.view` / `precios.apply`; servicios: `configuracion.update` | precios-dolares-por-producto | No requiere: uno o dos pasos evidentes | P-cat | — (U-22, aparte) |

## 8. Proveedores

Pestañas: Proveedores · Órdenes de compra · Cuentas por pagar · Tesorería (`NavegacionModulos.cs:126-133`). Diálogos «¿Cómo funcionan los proveedores?» (`Proveedor/_AyudaProveedores`), «¿Cómo funciona una orden de compra?» (`OrdenCompra/_AyudaOrdenCompra`), «¿Cómo funcionan las cuentas por pagar?» (`CuentaPorPagar/_AyudaCuentasPorPagar`) y «¿Cómo funciona Tesorería?» (`Tesoreria/_AyudaTesoreria`), todos con guías del catálogo. Anclas `compras-*` en Órdenes de compra y `proveedores-*` en Cuentas por pagar.

### Proveedores y Órdenes de compra

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Cargar un proveedor: «Nuevo proveedor» → «Guardar proveedor» | `Proveedor/Index` (ventana) | `proveedores.create` | cargar-un-proveedor | `proveedores-cargar` (de tarea, hasta «Guardar proveedor») | Sí — QA-t5; Esc con el cursor en un campo del panel cierra el recorrido y deja el panel con lo escrito | — |
| Buscar un proveedor y leer su ficha: «Buscar», Activos / Inactivos / Todos, «Ver»; ficha con Resumen · Órdenes de compra · Cuenta corriente | `Proveedor/Index`, `Proveedor/Details/{id}` | `proveedores.view` | cargar-un-proveedor; la cuenta corriente: proveedores-cuenta-corriente | No requiere: solo consulta | P-cat | U-26 |
| Modificar, desactivar o eliminar un proveedor: «Más» › «Editar proveedor», «Proveedor activo», «Eliminar proveedor» (solo sin órdenes, cheques ni saldo) | `Proveedor/Index`, ficha | `proveedores.update` / `proveedores.delete` | cargar-un-proveedor | No requiere: uno o dos pasos evidentes (eliminar no se deshace) | P-cat | — |
| Importar o exportar proveedores con planilla: «Importar / Exportar» | menú `PlanillasMenu` de `Proveedor/Index` | `proveedores.importar` / `proveedores.export` | planillas-importar-exportar (y el «?» del menú) | Propuesto (el de la guía común) | P-cat | Recorrido |
| Hacer una orden de compra: «Nueva orden» → «Elegir otro proveedor», «Agregar producto», «Descuento», «Ya se la mandé al proveedor» → «Guardar orden» | `OrdenCompra/Create` (también desde una alerta, el Inicio o la fila del producto) | `ordenescompra.create` | orden-de-compra | `orden-de-compra` (`OrdenCompra/Index` → «Nueva orden» → alta; termina antes de «Guardar orden») | Sí — QA-t5 | — |
| Seguir una orden y avanzar su estado: Todas / Por enviar / Esperando mercadería / Recibidas / Canceladas; «Marcar como enviada», «Marcar como confirmada», «Marcar en tránsito»; «Editar» (Borrador o Enviada) | `OrdenCompra/Index`, `Details/{id}`, `Edit` | `ordenescompra.view` / `update` | orden-de-compra | No requiere: uno o dos pasos evidentes | P-cat | — |
| Recibir la mercadería: «Recibir mercadería» (fila del listado o ficha) → lo que llegó o «Recibir todo lo que falta» → «Confirmar recepción» (no se anula); «Cerrar sin recibir» | `OrdenCompra/Index`, `Details/{id}` | `ordenescompra.receive` (orden Confirmada o En tránsito) | recibir-mercaderia | `recibir-mercaderia` (`OrdenCompra/Index` → «Recibir mercadería» de la fila → ficha con la recepción abierta; termina antes de «Confirmar recepción») | Sí — QA-t5, con la orden de prueba pasada a «Confirmada» | — |
| Cancelar o eliminar una orden: «Más» › «Cancelar orden», «Eliminar» (solo en Borrador) | `OrdenCompra/Index`, `Details/{id}` | `ordenescompra.cancel`; eliminar: sin comprobar | orden-de-compra | No requiere: irreversible | P-cat | — |

### Cuentas por pagar y Tesorería

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Registrar la factura o un comprobante del proveedor: «Registrar factura» (desde la orden) o «Nuevo comprobante» → Factura / Nota de débito / Nota de crédito, «Neto», «IVA» → «Registrar comprobante» | `CuentaPorPagar/Crear` | `cuentasporpagar.createinvoice` | proveedores-registrar-comprobante | Propuesto (registrar un comprobante): sin proveedor elegido pide «Continuar», un formulario que el recorrido no puede enviar | P-cat | Recorrido (U-nuevo-P1) |
| Pagarle a un proveedor: «Pagar» (fila) o «Registrar pago» → «Pagar el saldo» o importe, medio, «Origen de los fondos», fecha → «Registrar pago»; sin orígenes, «Ir a Tesorería» | `CuentaPorPagar/Index`, `Pagar` | `cuentasporpagar.pay` | proveedores-registrar-pago | `proveedores-registrar-pago` (`CuentaPorPagar/Index` → «Pagar» de la fila → Pagar con la factura elegida; termina antes de «Registrar pago») | Sí — QA-t5, con una factura y un origen de fondos creados en esa base | U-25 |
| Registrar y aplicar anticipos y notas de crédito: «Registrar anticipo», «Aplicar a facturas» → «Completar» → «Aplicar» | `CuentaPorPagar/Anticipar`, `Anticipo/{id}`, `AplicarAnticipo`, `ImputarNotaCredito` | `cuentasporpagar.pay` | proveedores-anticipos-notas-credito (con el ejemplo de la ayuda vieja) | Propuesto (registrar y aplicar un anticipo): «Continuar» sin proveedor y aplicar arranca en una pantalla con id | P-cat | Recorrido (U-nuevo-P1); U-24 |
| Anular un comprobante, un pago o un anticipo: «Anular comprobante» (antes, anular las imputaciones), «Anular pago», «Anular anticipo», «Anular aplicación», con «Motivo de la anulación» → «Confirmar anulación» | `CuentaPorPagar/Detalle/{id}`, `Pago/{id}`, `Anticipo/{id}` | `cuentasporpagar.cancel` | proveedores-anular | No requiere: irreversible | P-cat | — |
| Consultar lo que se le debe a cada proveedor: Todos / Por pagar / Sin pagar / Pago parcial / Vencidos / Pagados, «Más filtros»; «Cuenta corriente», «Antigüedad de deuda» | `CuentaPorPagar/Index`, `EstadoCuenta`, `Antiguedad` | `cuentasporpagar.view` | proveedores-cuenta-corriente | No requiere: solo consulta | P-cat | — |
| Ver de dónde salió la plata y cargar los orígenes de fondos: «Este mes» / «Mes pasado» / «Otro período», «Nuevo origen de fondos», «Editar», «Eliminar» (solo sin movimientos) | `Tesoreria/*` | `tesoreria.view` / `tesoreria.configure` | proveedores-tesoreria (con la tabla y el ejemplo de la ayuda vieja); proveedores-origenes-fondos | No requiere: uno o dos pasos evidentes | P-cat | — |

## 9. Reportes

Pestañas: Reportes · Valoración de stock (`NavegacionModulos.cs:135-139`). Guías en `Helpers/Ayuda/Modulos/AyudaReportes.cs`. Diálogo «¿Cómo funcionan los reportes?» (`Reporte/_AyudaReportes`) en las pantallas de Reporte y en Diferencias de cambio. Valoración de stock conserva su ayuda vieja (`_AyudaValoracionStock`), porque su simulador calcula con la regla real y el formato de guía todavía no lo muestra bien; su texto también es la guía del centro.

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Generar el reporte de ventas: Hoy / Este mes / Mes anterior / Este año → «Generar reporte» → «Exportar Excel» / «Exportar PDF» | `Reporte/Index`, `Reporte/Ventas` | `reportes.view`; exportar: `reportes.export` | reportes-ventas | No requiere: solo consulta | P-cat | — (U-28, aparte) |
| Ver IVA, márgenes, comisiones y morosidad: «Filtrar», «Configurar umbrales», «Excel» / «PDF» | `Reporte/Iva`, `Margenes`, `ComisionesVendedores`, `Morosidad` | `reportes.view`; exportar: `reportes.export`; umbrales: `configuracion.view`; comisiones de otros: `reportes.viewallcommissions` | reportes-margenes-iva-comisiones-morosidad | No requiere: solo consulta | P-cat | — (U-27, aparte) |
| Ver los movimientos valorizados: «Generar reporte», «Exportar Excel» | `Reporte/MovimientosValorizados` | `reportes.stock` | reportes-movimientos-valorizados | No requiere: solo consulta | P-cat | — (U-28, aparte) |
| Consultar la valoración de stock: «Buscar», «Limpiar filtros», «Exportar a Excel» | `ValoracionStock/Index` | `valoracionstock.view` | reportes-valoracion-stock | No requiere: solo consulta | P-cat | Simulador: la pantalla conserva la ayuda vieja; pasarlo al diálogo cuando el formato de guía lo muestre con formato (como `AyudaMonedaSimulador`) |
| Revisar las diferencias de cambio: filtrar, «Exportar CSV», «Vincular comprobante», «Quitar» | `DiferenciasCambio/Index` (404 si el criterio no está habilitado) | `reportes.view`; exportar: `reportes.export`; vincular y quitar: `creditos.configure` | reportes-diferencias-cambio | No requiere: uno o dos pasos evidentes | P-cat | — (U-22, aparte) |

## 10. Mercado Libre

Vistas en `Views/MercadoLibre1`; pestañas Panel, Publicaciones, Órdenes, Atención, Aumentos, Borradores, Conexión y Configuración. El encabezado dice «Modo: Simulación» o «Modo: Real». Guías en `Helpers/Ayuda/Modulos/AyudaMercadoLibre.cs`; diálogo «¿Cómo funciona Mercado Libre?» (`MercadoLibre1/_AyudaMercadoLibre`) en todas sus vistas.

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Consultar el panel y el modo: «Modo: Simulación» / «Modo: Real» | `MercadoLibre/Dashboard` | `mercadolibre.view` | mercadolibre-panel-modo | No requiere: solo consulta | P-cat | — |
| Conectar la cuenta: «Conectar Mercado Libre», «Probar conexión», «Importar publicaciones» | Conexión | `mercadolibre.connect` / `sync` | mercadolibre-conexion | No requiere: uno o dos pasos evidentes | P-cat | — (U-29, aparte) |
| Desconectar la cuenta: «Desconectar» | Conexión | `mercadolibre.connect` | mercadolibre-conexion | No requiere: irreversible | P-cat | — |
| Sincronizar y vincular publicaciones: «Previsualizar sync» → «Simular sync» o «Aplicar sync»; «Vincular», «Crear producto», «Pausar» / «Reactivar», fotos | Publicaciones, `Listing` | `mercadolibre.sync` / `link` | mercadolibre-publicaciones | `mercadolibre-sincronizar` (hasta «Previsualizar sync», sin tocarlo) | Sí — QA-t4 | — (U-23, aparte) |
| Finalizar una publicación o aplicar fotos: «Finalizar (irreversible)», «Aplicar fotos» | `Listing` | `mercadolibre.sync` | mercadolibre-publicaciones | No requiere: irreversible | P-cat | — |
| Preparar un borrador: «Crear borrador», «Validar», «Simular publicación», «Guardar borrador», «Descartar» | Borradores | `mercadolibre.sync` | mercadolibre-borradores | Propuesto (preparar un borrador existente, sin publicar: «Crear borrador» envía un formulario) | P-cat | Recorrido |
| Atender las órdenes: «Importar recientes», «Crear venta» (descuenta stock), «Ignorar», «Actualizar envío», «Registrar en caja», «Resolver» | Órdenes | `mercadolibre.orders` | mercadolibre-ordenes | `mercadolibre-orden-a-venta` (termina en «Crear venta», sin tocarlo) | Parcial — QA-t4: hasta «Pendientes»; la base de prueba no tiene órdenes | QA del recorrido con una orden pendiente (U-29, aparte) |
| Responder preguntas: «Responder en ML» o «Simular respuesta» | Atención | `mercadolibre.orders` | mercadolibre-atencion | No requiere: uno o dos pasos evidentes | P-cat | — |
| Aumentar precios por lote: «Nuevo lote» → «Simular lote», «Aplicar», «Cancelar», «Revertir» | Aumentos | `mercadolibre.sync` | mercadolibre-aumentos | `mercadolibre-simular-aumento` (termina en «Simular lote», sin tocarlo) | Sí — QA-t4 | — |
| Configurar y pasar a modo real: «Guardar configuración», «Importar catálogo», «Activar modo real», «Volver a simulación» | Configuración | `mercadolibre.config` / `realmode` | mercadolibre-configuracion | No requiere: irreversible («Activar modo real» opera de verdad) | P-cat | — |

## 11. Dólar (Moneda)

Configuración › Dólar: Dólar de hoy · Ajustes · Precios en dólares · Historial (`ConfiguracionMoneda/Index`, `Helpers/NavegacionConfiguracion.cs:45-50`). Guías y recorrido en `Helpers/Ayuda/Modulos/AyudaMoneda.cs`. Diálogo «¿Cómo funciona el dólar en el sistema?» (`ConfiguracionMoneda/_AyudaMoneda`), con seis guías en tres grupos: con `moneda.view` solo se ven cuatro, en pestañas; con los permisos de precios, las seis en la lista «¿Qué querés hacer?».

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Ver qué dólar usa el sistema y si está al día | Dólar de hoy; encabezado | `moneda.view` | actualizar-cotizacion | `moneda-cotizaciones` (de pantalla) | Sí — QA-t5 | — |
| Actualizar la cotización: «Actualizar ahora» | Dólar de hoy | `moneda.updaterate` | actualizar-cotizacion | `moneda-cotizaciones` (paso «Actualizar o cargar a mano») | Sí — QA-t5 | — |
| Cargar la cotización a mano y quitarla: «Cargar a mano» (valor y motivo); «Quitar el valor a mano» | Dólar de hoy | `moneda.updaterate` | actualizar-cotizacion | `moneda-cotizaciones` (paso «Actualizar o cargar a mano») | Sí — QA-t5 | — |
| Resolver un valor por revisar: «Hay un valor por revisar» → «Revisar» → aceptarlo o no | Dólar de hoy | `moneda.updaterate` | actualizar-cotizacion | No requiere: irreversible (aceptarlo cambia el dólar que usa el sistema) | P-cat | — |
| Cambiar la actualización automática: frecuencia, vigencia y variación que pide revisión → «Cambiar» | Ajustes | `moneda.configure` | automatica-y-vuelto | `moneda-cotizaciones` (paso «Actualización automática») | Sí — QA-t5 | — |
| Fijar el tope del vuelto en dólares billete, con motivo | Ajustes | `moneda.configure` | automatica-y-vuelto | `moneda-cotizaciones` (paso «Vuelto cuando pagan con dólares») | Sí — QA-t5 | — |
| Pasar los precios a dólares o volver a pesos: «Pasar los precios a dólares» → «Activar la dolarización»; «Dejar de seguir al dólar» → «Volver a precios en pesos» → «Revertir a pesos»; si se confirmó por error, «Ver importes» → «¿Se confirmó por error? Recuperar el estado anterior» | Precios en dólares; `ConversionMoneda/VistaPrevia`, `Detalle`, `Recuperar` | `moneda.activate` | precios-en-dolares | `moneda-cotizaciones` (paso «Precios en pesos o en dólares»); tarea: No requiere: irreversible (cambia todos los precios juntos) | Sí — QA-t5 | — (U-nuevo-1, aparte) |
| Elegir qué pasa con los precios cuando cambia el dólar: «Cuando cambia el dólar» → «Cambiar» → «¿Qué pasa con los precios?» → «Guardar» | Precios en dólares | `moneda.configure` | cuando-cambia-el-dolar | `moneda-cotizaciones` (paso «Precios en pesos o en dólares»); tarea: No requiere: uno o dos pasos evidentes | Sí — QA-t5 | — |
| Actualizar los precios al dólar de hoy: «Actualizar los precios al dólar de hoy» → «Aplicar la cotización a los precios» → «Aplicar la cotización»; los cambios hechos solos; «Cambios de precios por el dólar» → «Ver importes» | Precios en dólares; `ConversionMoneda/VistaPrevia`, `Detalle` | `moneda.revalue` (ver los cambios: `moneda.view`) | cuando-cambia-el-dolar | `moneda-cotizaciones` (paso «Precios en pesos o en dólares»); tarea: No requiere: irreversible (recalcula todos los precios juntos) | Sí — QA-t5 | — (U-nuevo-1, aparte) |
| Consultar el historial y las consultas a la fuente: «Todas» / «Oficial» / «Blue», «Columnas», «Más viejas», «Consultas a la fuente» | Historial | `moneda.view` | historial-del-dolar | `moneda-cotizaciones` (pasos «Historial» y «Consultas a la fuente») | Sí — QA-t5 | — |
| Entender las tres monedas y pactar una venta en dólares: «Moneda de la venta», «Moneda de cobro», «Pactar en dólares» | Dólar de hoy, `Venta/Create`, `Venta/Edit` | `moneda.view` o `ventas.view`; pactar: `ventas.pactardolares` | tres-monedas | No requiere: solo consulta | P-cat | — |

## 12. Configuración

Menú del usuario › «Configuración»: Ventas y cobros · Dólar (sección 11) · Créditos y mora · Datos y documentos (`Helpers/NavegacionConfiguracion.cs:39-69`). Sin «Editar» en el rol: «Solo lectura…». En la ayuda es el módulo «Configuración» (`Helpers/Ayuda/Modulos/AyudaConfiguracion.cs`). El diálogo «¿Cómo funciona la configuración?» (`Views/ConfiguracionPago/_AyudaConfiguracion.cshtml`, lista en tres grupos) está en las 22 pantallas de la sección, salvo el Dólar y Calidad de datos.

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Cargar los medios de pago y las tarjetas: «Agregar tarjeta» → «Agregar cuotas» («Cantidad de cuotas», «¿Qué se cobra?», «Porcentaje») → «Guardar»; «Editar», «Editar tarjeta», «Editar medio», «Quitar», «Volver a usar», «Agregar medio» | `ConfiguracionPago/MediosPago` | `configuracion.view` / `update` | configuracion-medios-pago | Propuesto (tarea: agregar una tarjeta y sus cuotas): las altas son ventanas `<dialog>` modales y hoy el recorrido no puede acompañar dentro de ellas; además «Agregar tarjeta» depende del medio elegido | P-cat | Recorrido, cuando el motor acompañe dentro de un `<dialog>` |
| Eliminar un medio de pago: «Editar medio» → «Eliminar» | `ConfiguracionPago/MediosPago` | `configuracion.update` | configuracion-medios-pago (aviso «Eliminar») | No requiere: destructiva (si se vuelve a agregar, sus tarjetas y cuotas vuelven quitadas) | P-cat | — |
| Fijar los precios de envíos y armados: «Precio al cliente», «Costo», «Se ofrece» → «Guardar precios» | `ServiciosVenta` | `configuracion.update` | configuracion-envios-armados | No requiere: uno o dos pasos evidentes | P-cat | — (U-30, aparte) |
| Fijar los márgenes de rentabilidad: «Margen bajo: menos de», «Margen alto: desde» → «Guardar» | `ConfiguracionRentabilidad` | `configuracion.update` | configuracion-rentabilidad | No requiere: uno o dos pasos evidentes | P-cat | — |
| Configurar el crédito personal: «Agregar un plan», «Recargo general y gastos», «Límite de crédito por puntaje», «Perfiles de clientes», «Referencias del cliente», «Colores de la cuota al simular» → «Guardar cambios»; «Recargo por atraso» → «Cambiar» → «Guardar el recargo»; «Créditos en dólares» | `ConfiguracionPago/CreditoPersonal` | `configuracion.update`; límites: además `clientes.managecreditlimits`; recargo por atraso: `configuracion.viewpunitorio` / `managepunitorio` | configuracion-credito-personal | Propuesto (tarea: agregar un plan): «Agregar un plan» abre una ventana `<dialog>` modal | P-cat | Recorrido, cuando el motor acompañe dentro de un `<dialog>` |
| Mantener las plantillas de contrato: «Plantilla del contrato» → «Guardar plantilla»; «Todas las plantillas» → «Nueva plantilla» (General, Vendedor, Contrato, Pagaré) → «Crear plantilla»; «Editar», «Desactivar» / «Activar», «Aplicar al impreso» | `ConfiguracionContratoCredito`, `PlantillaContratoCredito/Index`, `Create`, `Edit` | `configuracion.view` / `update` | configuracion-contrato-credito | `configuracion-contrato-credito` (de tarea, 7 pasos: empieza en la lista, «Nueva plantilla» y las pestañas; termina antes de «Crear plantilla»; sin «Aplicar al impreso») | Sí — QA-t4 | — (U-31, U-32, U-33 y los nuevos 1 y 2 de estas notas, aparte) |
| Configurar el vencimiento de las ventas a crédito sin confirmar: «Cancelar a los» → «Guardar»; «Qué pasaría hoy» | `VencimientoCreditos` | `configuracion.update` | configuracion-credito-sin-confirmar (hacer-una-venta sigue diciendo dónde se fija) | No requiere: uno o dos pasos evidentes | P-cat | — |
| Configurar la mora: «Plazos» y «Revisión de cuotas» → «Guardar cambios» | `Mora/ConfiguracionExpandida` | `mora.config` + `cobranzas.viewarrears` | configuracion-mora | `configuracion-mora` (de tarea, 5 pasos; termina antes de «Guardar cambios») | Sí — QA-t4 | — (U-30, aparte) |
| Recalcular los puntajes: «Ver qué cambiaría» → «Aplicar» | `Mantenimiento/ScoringGlobal` | `configuracion.recalcularscoringglobal` | configuracion-recalcular-puntajes | No requiere: irreversible | P-cat | — |
| Fijar cada cuánto se avisa revisar los datos del cliente: «Avisar cada», «Guardar» | `ConfiguracionCliente` | `configuracion.update` | configuracion-datos-cliente | No requiere: uno o dos pasos evidentes | P-cat | — |
| Cambiar los prefijos de numeración: «Volver al original», «Guardar prefijos» | `PrefijosNumeracion` | `configuracion.update` | configuracion-prefijos | No requiere: uno o dos pasos evidentes | P-cat | Confirmar qué pasa con el contador al cambiar un prefijo: el artículo dice solo lo de la pantalla («Los ya emitidos no cambian») |
| Configurar los documentos: «Plantillas», «Reglas», «Paquetes»; en «Más», «Tipos de documento», «Datos de la empresa», «Variables» | `DocumentosConfig/*` | `documentos.managetemplates` / `managerules` / `managetypes` | configuracion-documentos | Propuesto (tarea: nueva regla, con el ancla en el botón común de `_Encabezado.cshtml`) | P-cat | Recorrido |
| Revisar y corregir la calidad de datos: filtros, descargar, corregir con planilla, localidades | `CalidadDatos` (también el botón «N por completar» de `Cliente/Index`) | `calidaddatos.view` / `export` / `correct` / `revalidate` | clientes-calidad-datos (módulo Clientes) | No requiere: afecta a muchos registros a la vez | P-cat | — |

## 13. Usuarios y Seguridad (piloto, Etapa 2)

Menú del usuario › «Seguridad» (`/Seguridad?tab=usuarios|roles|permisos-rol|auditoria`); pestañas «Usuarios» (`usuarios.view`), «Roles», «Permisos de Rol» y «Auditoría» (`roles.view`). En la ayuda es el módulo «Usuarios y permisos» (`Helpers/Ayuda/Modulos/AyudaSeguridad.cs`): 12 guías y 6 recorridos de tarea. El diálogo «¿Cómo funciona Seguridad?» (`Views/Seguridad/_AyudaSeguridad.cshtml`) muestra la lista «¿Qué querés hacer?», con los grupos «Usuarios» y «Roles y permisos». Las anclas `data-ayuda-ancla` están en 8 vistas (U-44, corregido en el piloto). Siguen informados aparte: el enlace del menú se muestra sin el permiso de ver (U-35), la columna «Último acceso» puede no aparecer (U-42) y, a 390 px, el título de la barra superior se corta dentro de la palabra (U-47). Rama `task/manual-usuario`, commits 45c58a18, 694bd519 y 95bb2e95, sin push.

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Crear un usuario: «Nuevo usuario» → «Usuario», «Email», «Contraseña», «Confirmar contraseña»; «Nombre», «Apellido», «Teléfono»; «Roles» (al menos uno), «Sucursal», «Usuario activo» → «Guardar Usuario» | ventana «Nuevo Usuario» en `Seguridad?tab=usuarios` | `usuarios.create` (+ `usuarios.assignroles` para los roles) | seguridad-crear-usuario | `seguridad-crear-usuario` | Sí — QA-seg | — (U-40, aparte) |
| Editar un usuario: «Editar» → datos, roles, sucursal, «Usuario activo» → «Guardar cambios» | `Seguridad/EditUsuario/{id}` | `usuarios.update`; «Usuario activo»: además `usuarios.delete` | seguridad-editar-usuario | `seguridad-editar-usuario` (dos páginas: `Seguridad/Index` → `EditUsuario`) | Sí — QA-seg | — (U-38, U-40, aparte) |
| Bloquear y desbloquear un usuario: «Bloquear» → «Motivo de bloqueo», «Bloqueado hasta» → «Confirmar bloqueo»; «Desbloquear» → «Motivo del desbloqueo» → «Confirmar desbloqueo» | ventanas en `Seguridad?tab=usuarios` | `usuarios.update` | seguridad-bloquear-usuario | `seguridad-bloquear-usuario` (bloquear; desbloquear queda en el artículo) | Sí — QA-seg | — |
| Resetear la contraseña: «Contraseña» → «Nueva contraseña», «Confirmar nueva contraseña» → «Resetear contraseña» | ventana «Resetear Contraseña» | `usuarios.resetpassword` | seguridad-resetear-contrasena | `seguridad-resetear-contrasena` | Sí — QA-seg | — (U-37, aparte) |
| Dar de baja y reactivar un usuario: «Desactivar» (sin confirmación) o «Eliminar» → «Motivo de la baja» → «Confirmar baja lógica»; «Mostrar inactivos» → «Reactivar» | fila; `Usuarios/Delete/{id}` | `usuarios.delete` | seguridad-baja-usuario | No requiere: destructiva (baja) | Sí — QA-seg, con `usuarios.delete` dado solo en la base sintética: «Eliminar» hasta antes de confirmar; «Desactivar», «Mostrar inactivos» y «Reactivar» con un usuario de prueba | — (U-34, aparte) |
| Ver el detalle de un usuario y confirmar su email: «Ver» → roles y permisos efectivos → «Confirmar email» | `Usuarios/Details/{id}` | `usuarios.view`; confirmar: `usuarios.update` | seguridad-confirmar-email (con «Permisos efectivos» del detalle) | No requiere: uno o dos pasos evidentes | Sí — QA-seg | — (U-41, aparte) |
| Actuar sobre varios usuarios marcados: «Activar», «Desactivar», «Bloquear», «Asignar rol», «Cambiar sucursal», «Limpiar selección» | barra de lote (`#bulkBar`) | `usuarios.delete`, `update` o `assignroles`, según la acción | seguridad-varios-usuarios | No requiere: uno o dos pasos evidentes (marcar y elegir); afecta a muchos de una vez | Sí — QA-seg | — (U-39, aparte) |
| Crear, editar o duplicar un rol: «Nuevo rol», «Editar» o «Duplicar» → «Nombre del Rol», «Descripción», «Rol activo» → «Guardar rol», «Guardar cambios» o «Duplicar rol» | `Seguridad?tab=roles` | `roles.create` / `roles.update` | seguridad-crear-rol | `seguridad-crear-rol` (crear; editar y duplicar quedan en el artículo) | Sí — QA-seg | — (U-48, aparte) |
| Activar, desactivar o eliminar un rol | `Seguridad?tab=roles` | `roles.update` / `roles.delete` | seguridad-estado-rol | No requiere: irreversible (eliminar) | Sí — QA-seg | — (U-36, U-39, aparte) |
| Asignar permisos a un rol: «Rol» → «Buscar módulo» o «Grupo» → marcar, «Todo» / «Ninguno» → «Guardar permisos» o «Descartar»; desde «Rol: X», «Configurar permisos» | `Seguridad?tab=permisos-rol`, `Seguridad/RolDetails/{id}` | `roles.view`; modificar: `roles.assignpermissions` | seguridad-permisos-rol (también desde el detalle del rol) | `seguridad-permisos-rol` (pestañas «Roles» → «Permisos de Rol»; también arranca desde «Permisos de Rol») | Sí — QA-seg | — (U-40, U-48, aparte) |
| Copiar y comparar permisos: «Copiar permisos desde otro rol» → «Rol origen» → «Copiar permisos» (reemplaza todos); «Comparar roles» → «Mostrar solo diferencias» → «Comparar» | `Seguridad?tab=permisos-rol` | copiar: `roles.assignpermissions`; comparar: `roles.view` | seguridad-copiar-comparar | No requiere: irreversible (copiar reemplaza todos los permisos) | Sí — QA-seg | — |
| Consultar la auditoría: «Usuario», «Módulo», «Acción», «Desde», «Hasta» → «Buscar» / «Limpiar»; «Anterior» / «Siguiente» | `Seguridad?tab=auditoria` | `roles.view` | seguridad-auditoria | No requiere: solo consulta | Sí — QA-seg | — |

## 14. Ingreso y Mi perfil (Identity)

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Iniciar sesión: «Usuario», «Contraseña», «Mantener sesión iniciada» → «Iniciar sesión» | `Identity/Account/Login` | sin sesión | primeros-pasos; cuenta-no-puedo-entrar | No requiere: uno o dos pasos evidentes | P-cat | — |
| Aceptar los términos en el primer ingreso: «Nombre completo» → «Aceptar y continuar» | `Identity/Account/Login` (términos) | con sesión | primeros-pasos | No requiere: uno o dos pasos evidentes | P-cat | — (U-46, aparte: la guía no lo menciona por decisión del propietario) |
| Saber por qué no podés entrar: «Usuario o contraseña incorrectos.»; 5 intentos fallidos bloquean 5 minutos; usuario inactivo; «Acceso bloqueado temporalmente» → «Volver a iniciar sesión»; «¿Olvidaste tu contraseña o no tenés acceso? Contactá al administrador.» | `Login`, `Lockout` | sin sesión | cuenta-no-puedo-entrar | No requiere: solo consulta | P-cat | — (U-45, aparte) |
| Entender el acceso denegado: «403 — Acceso Denegado» → «Volver atrás», «Volver al Dashboard» | `AccessDenied` | con sesión | cuenta-acceso-denegado | No requiere: solo consulta | P-cat | — (nuevo 3 de estas notas, aparte) |
| Cambiar el teléfono en «Mi perfil»: «Teléfono» → «Guardar» | `Identity/Account/Manage` | con sesión | cuenta-mi-perfil | No requiere: uno o dos pasos evidentes | P-cat | — (U-45, aparte) |
| Cerrar sesión: tu nombre › «Cerrar sesión» | menú del usuario | con sesión | primeros-pasos | No requiere: uno o dos pasos evidentes | P-cat | — |

## Resumen por módulo

| Módulo | Tareas | Artículo completo | Artículo parcial | Sin artículo | Recorrido de pantalla | Recorrido de tarea hecho | Recorrido de tarea propuesto | No requiere recorrido | Verificadas («Sí») | Con pendiente |
|---|---|---|---|---|---|---|---|---|---|---|
| 1. Para empezar (inicio) | 6 | 6 | 0 | 0 | 2 | 0 | 1 | 3 | 2 | 1 |
| 2. Inicio y elementos de todas las pantallas | 8 | 8 | 0 | 0 | 1 | 1 | 1 | 5 | 2 | 1 |
| 3. Ventas | 22 | 22 | 0 | 0 | 0 | 3 | 2 | 17 | 3 | 9 |
| 4. Clientes | 20 | 20 | 0 | 0 | 0 | 5 | 1 | 14 | 4 | 4 |
| 5. Cajas | 8 | 8 | 0 | 0 | 0 | 4 | 0 | 4 | 4 | 1 |
| 6. Documentos | 3 | 3 | 0 | 0 | 0 | 0 | 1 | 2 | 0 | 1 |
| 7. Inventario | 17 | 17 | 0 | 0 | 6 | 4 | 4 | 6 | 5 | 6 |
| 8. Proveedores | 14 | 14 | 0 | 0 | 0 | 4 | 3 | 7 | 4 | 5 |
| 9. Reportes | 5 | 5 | 0 | 0 | 0 | 0 | 0 | 5 | 0 | 1 |
| 10. Mercado Libre | 10 | 10 | 0 | 0 | 0 | 3 | 1 | 6 | 2 | 2 |
| 11. Dólar (Moneda) | 11 | 11 | 0 | 0 | 9 | 0 | 0 | 2 | 9 | 0 |
| 12. Configuración | 13 | 13 | 0 | 0 | 0 | 2 | 3 | 8 | 2 | 4 |
| 13. Usuarios y Seguridad (piloto, Etapa 2) | 12 | 12 | 0 | 0 | 0 | 6 | 0 | 6 | 12 | 0 |
| 14. Ingreso y Mi perfil (Identity) | 6 | 6 | 0 | 0 | 0 | 0 | 0 | 6 | 0 | 0 |
| **Total** | **155** | **155** | **0** | **0** | **18** | **32** | **17** | **91** | **49** | **35** |

Se cuentan las filas de las tablas. «Recorrido de pantalla» y «Recorrido de tarea propuesto» se superponen: una tarea puede tener el recorrido de pantalla y además uno de tarea propuesto. Tienen tareas verificadas Usuarios y Seguridad («Sí — QA-seg»), el Inicio y Cajas («Sí — QA-t3»), y Ventas, Clientes, Mercado Libre y Configuración («Sí — QA-t4»); las demás guías tienen P-cat o P-inv. «Con pendiente» incluye las filas cuyo único pendiente es un problema de `usabilidad.md` que la guía tiene que explicar; no cuenta «— (U-nn, aparte)», donde la guía ya lo explica.

## Funciones del servidor sin pantalla (no se documentan como tareas)

| Función | Dónde | Motivo |
|---|---|---|
| Verificar o rechazar varios documentos de una vez y «verificar todos» | `DocumentoClienteController` (`VerificarBatch`, `RechazarBatch`, `VerificarTodos`) | Ninguna vista ni script la llama |
| Acreditar un movimiento de caja | `CajaController.AcreditarMovimiento` | Ninguna vista ni script la llama |
| Vencer las cotizaciones expiradas | `/api/cotizacion/vencer-expiradas` (`CotizacionApiController`) | Proceso interno, sin pantalla |
| Eliminar una venta | `Venta/Delete` (`ventas.delete`) | Ninguna pantalla lleva a ella |
| Configuración de mora en JSON | `ConfiguracionMoraController` | Interna: la pantalla es `Mora/ConfiguracionExpandida` |
| Diagnóstico | `DiagnosticoController` | Solo SuperAdmin en desarrollo; en otros entornos da 404 |
| Recuperar la contraseña, registrarse, confirmar el email por correo, ingreso externo | `Areas/Identity/Pages/Account/`: ForgotPassword, ForgotPasswordConfirmation, ResetPassword, ResetPasswordConfirmation, Register, RegisterConfirmation, ConfirmEmail, ConfirmEmailChange, ResendEmailConfirmation, ExternalLogin | Deshabilitadas con `[PaginaIdentityDeshabilitada]` (404): el ERP no envía correos |
| Listados propios de categorías y marcas | `Categoria/Index`, `Marca/Index` | Redirigen a Inventario (U-21) |
