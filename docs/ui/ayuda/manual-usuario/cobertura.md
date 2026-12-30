# Manual de usuario: matriz de cobertura funcional

**Para qué es.** Lista cada tarea del usuario, módulo por módulo, y dice si tiene artículo, recorrido «Mostrame cómo hacerlo» y verificación. Es la base de las Etapas 3 y 4 del requerimiento «Manual de usuario y ayuda interactiva». Plan: `propuesta.md` (Etapa 1). Lo hecho: [`bitacora.md`](bitacora.md). Problemas de la interfaz: [`usabilidad.md`](usabilidad.md).

**Última actualización:** 2026-12-29 (etapa 3: Cajas, Documentos y el Inicio). Fuentes: relevamientos 1, 2 y 3 (lectura del código de `task/ayuda-formato`, 50c71015), `Helpers/Ayuda/CatalogoAyuda.cs`, `Views/Ayuda/Guias/**`, `Helpers/NavegacionModulos.cs` y el historial de `docs/ui/UI-REFACTOR-STATUS.md`. Usuarios y Seguridad: el piloto (`task/manual-usuario`, commits 45c58a18, 694bd519 y 95bb2e95, sin push).

**Estado del catálogo hoy:** en `main` (1c2ec000, con el piloto fusionado por la PR #475), 27 guías, 9 recorridos (3 de pantalla y 6 de tarea) y 6 diálogos «¿Cómo funciona?» armados con el catálogo (Venta, Moneda, Proveedores, Órdenes de compra, Inventario y Seguridad), más 4 ayudas viejas con texto propio (Cuentas por pagar, Tesorería, Valoración de stock, Listas de precios). La etapa 3, tanda de Cajas, Documentos y el Inicio (`task/manual-tanda3`), suma 18 guías, 5 recorridos de tarea, 1 de pantalla y 3 diálogos (Cajas, Documentos y Tickets): 45 guías, 15 recorridos y 9 diálogos.

## Leyenda

| Columna | Valores |
|---|---|
| Funcionalidad | La tarea, con el verbo y los nombres exactos de la interfaz entre «». |
| Pantalla | `Controller/Acción`, pestaña (`?tab=`) o ventana. |
| Permiso | `modulo.accion` de `Data/Seeds/RolesPermisosSeeder.cs`. `edit` y `update` son el mismo permiso (`Helpers/PermissionAliasHelper.cs`): se escribe `update`. «+ turno»: exige además un turno de caja propio abierto. «con sesión»: cualquier usuario que entró. |
| Artículo | Clave de `CatalogoAyuda.Guias` · «Parcial: clave — qué falta» · «—». Una **ayuda vieja** (diálogo con texto propio, fuera del catálogo) no cuenta como artículo. |
| Recorrido | Clave de `CatalogoAyuda.Recorridos`: de pantalla (`venta-asistente`, `moneda-cotizaciones`, `inventario-productos`) o de tarea («Mostrame cómo hacerlo», desde el piloto de Seguridad) · «Propuesto (tarea)»: recorrido de tarea «Mostrame cómo hacerlo» · «No requiere: motivo». Motivos válidos: irreversible o destructiva (el recorrido nunca acompaña hasta confirmarla), uno o dos pasos evidentes, solo consulta, pantalla interna. Un formulario cuyo último botón no se deshace sí puede tener recorrido: acompaña hasta ese botón y no lo toca. |
| Verificado | «Sí — prueba o QA y fecha» · **P-cat**: «Parcial — anclas y permisos por `AyudaCatalogoTests`; texto sin verificar contra la pantalla» (en una guía sin recorrido, permisos y pantallas) · **P-inv**: P-cat más la QA del 2026-12-28 en la previsualización, que contrastó el ajuste «Conté el stock» con «Queda en 0» y su confirmación, la alerta que genera, «Generar alertas ahora» y los enlaces del panel «Producto» · **Sí — QA-seg**: QA del 2026-12-29 en la instancia sintética `:5356`, a 390, 768, 1366 y 1920 px, informada por el coordinador: el recorrido de punta a punta, la lista «¿Qué querés hacer?» y el artículo contra la pantalla, sin guardar nada; más `AyudaRotulosTests` y `AyudaCatalogoTests`. Sin lector de pantalla real · **Sí — QA-t3**: QA del 2026-12-29 en la instancia sintética `:5358` (etapa 3, tanda de Cajas, Documentos y el Inicio): el recorrido de punta a punta a 1366, con los pasos que se tocan también a 390 y a 320×256, sin guardar nada; los nombres del artículo, por `AyudaRotulosTests`; el texto completo del artículo, sin comparar paso por paso con la pantalla. Para probar se crearon en esa base una caja y un ticket, que se pasó a «En curso» · «No». |
| Pendiente | Lo que falta. «Piloto»: entra en la Etapa 2. U-nn y E-n remiten a `usabilidad.md`. «— (U-nn, aparte)»: nada pendiente en la ayuda; la guía ya explica ese problema de la interfaz, que sigue informado aparte. |

## 1. Para empezar (inicio)

Módulo general de la ayuda (`CatalogoAyuda.ModuloGeneral`): sin permisos, lo ve cualquiera con sesión. Entrar y salir: sección 14.

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Moverse con el menú lateral y las pestañas de cada módulo (plegar el menú; botón de menú en el teléfono) | `_Layout`, `_ModuloTabs` | con sesión | primeros-pasos | Propuesto (recorrer el menú y el encabezado) | P-cat | Recorrido |
| Pedir ayuda: «¿Cómo funciona?», «Recorrer esta pantalla» y el centro de ayuda con su buscador | `#btn-ayuda` de `_Layout`, `Ayuda/Index`, panel general | con sesión | primeros-pasos | No requiere: uno o dos pasos evidentes | P-cat | — |
| Imprimir o guardar en PDF el manual: «Manual para imprimir» → «Imprimir o guardar como PDF»; «Imprimir esta guía» | `Ayuda/Manual`, `Ayuda/Guia` | con sesión | primeros-pasos | No requiere: uno o dos pasos evidentes | Parcial — `AyudaManualHttpTests` y PDF con Playwright (2026-12-29); texto sin verificar contra la pantalla | — |
| Saber por qué no ves un módulo, un botón o una guía | todas | con sesión | primeros-pasos | No requiere: solo consulta | P-cat | — |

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

Pestañas: Ventas · Cotizaciones · Devoluciones (`NavegacionModulos.cs:73-79`). Diálogo «¿Cómo funciona una venta?» en Nueva venta y Completar venta (`Views/Venta/_AyudaVenta.cshtml`), con hacer-una-venta, confirmar-cobrar-facturar y cotizacion-a-venta. Anclas `data-ayuda-ancla`: solo en el cotizador.

### Ventas

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Hacer una venta: «Productos», «Cliente», «Entrega», «Formas de pago» → «Cobrar ahora» o «Completar después» («Guardar y continuar» si no cobrás) | `Venta/Create` (cotizador) | `ventas.create`; «Cobrar ahora»: `ventas.confirm` + `cotizaciones.create` y `convert`; descuentos: `ventas.discount` | hacer-una-venta | `venta-asistente` (de pantalla); Propuesto (hacer una venta) | P-cat | E-1; recorrido de tarea |
| Cobrar en el momento: ventana «Revisá antes de cobrar» → «Confirmar y cobrar» | `Venta/Create` | `ventas.confirm` + turno | Parcial: hacer-una-venta — no explica la ventana «Revisá antes de cobrar» | No requiere: irreversible (descuenta stock y mueve la caja) | P-cat | La ventana |
| Completar una venta guardada: filtro «Por confirmar» → «Completar venta» → Productos y cliente, Forma de pago, Entrega, Revisar y confirmar → «Guardar sin confirmar», «Guardar venta», «Guardar cambios» o «Confirmar y cobrar» | `Venta/Edit/{id}` | `ventas.update` o `ventas.editdraft` | Parcial: hacer-una-venta — no nombra los botones finales, «Salir sin guardar» ni la ventana «Cambiaron los precios…» | Propuesto (completar una venta) | P-cat | Botones finales; U-05 |
| Confirmar, cobrar y facturar: «Confirmar sin facturar», «Confirmar, cobrar y facturar», «Confirmar y cobrar» o «Confirmar y generar cuotas»; en Completar venta, la casilla «Facturar ahora» | `Venta/Confirmacion/{id}`; paso 4 de `Venta/Edit` | `ventas.confirm` + turno; facturar: `ventas.invoice` | confirmar-cobrar-facturar | No requiere: irreversible | P-cat | E-2; U-05, U-09 |
| Facturar después o reimprimir: «Facturar» → «Emitir factura»; «Imprimir factura»; «Imprimir este detalle» | `Venta/Facturar/{id}`, `Venta/Details/{id}` | `ventas.invoice` | Parcial: confirmar-cobrar-facturar — dice «en el mismo paso o después», sin el paso a paso | No requiere: uno o dos pasos evidentes | P-cat | Pasos de Facturar |
| Buscar y filtrar ventas: «Buscar», «Más filtros», Todas / Por autorizar / Por confirmar / Por entregar, «Entregas cerradas»; en la fila, «Ver» y «Más» | `Venta/Index` | `ventas.view` | Parcial: hacer-una-venta — solo el filtro «Por confirmar» | Propuesto (recorrido por el listado de ventas) | P-cat | Artículo del listado |
| Autorizar o rechazar una venta: «Autorizar», «Rechazar» | `Venta/Details/{id}` (`?accion=autorizar` o `rechazar`) | `ventas.authorize` / `ventas.reject` | Parcial: confirmar-cobrar-facturar — solo dice que sin autorización no aparece el cobro | No requiere: uno o dos pasos evidentes («Rechazar» es definitivo) | P-cat | Artículo |
| Vender a crédito personal: elegir el plan → «Configurar crédito» (cuotas, anticipo, primer vencimiento) → «Confirmar crédito» → «Generar contrato» → «Confirmar venta» | `Credito/ConfigurarVenta`, `ContratoVentaCredito/Preparar`, ventana «Venta con crédito personal» | `creditos.configure`; confirmar: `ventas.confirm` | Parcial: hacer-una-venta y confirmar-cobrar-facturar — un párrafo cada una | Propuesto (vender a crédito personal) | P-cat | Artículo completo; U-11 |
| Seguir el envío: «Cambiar estado del envío» (Pendiente → Preparando → Despachado → En camino → Entregado; Fallido, Reprogramado, Cancelado); filtro «Por entregar» | `Venta/Details/{id}?accion=envio` | `ventas.update` | — | No requiere: uno o dos pasos evidentes | No | Artículo |
| Recibir dólares billete de una venta pactada en dólares: «Recibir dólares billete», «Completar cobro en dólares» | `Venta/Details/{id}` → `CajaDolares/Recibir` | `caja.movements` + `caja.dolares` | Parcial: tres-monedas — explica pactar, no recibir | No requiere: irreversible (mueve la caja) | P-cat | Artículo |
| Corregir una venta facturada: «Anular factura» → «Cancelar venta» («Es definitivo»); el stock vuelve | `Venta/Details/{id}` (`?accion=anular-factura` o `cancelar`) | anular: `ventas.invoice`; cancelar: `ventas.cancel` + turno | Parcial: confirmar-cobrar-facturar — solo el aviso | No requiere: irreversible | P-cat | Artículo |
| Abrir la caja desde Ventas cuando no hay turno: «Abrir caja», «Crear caja» | aviso de `Venta/Index` → `Caja/Abrir` | `caja.open` / `caja.create` | Parcial: hacer-una-venta — solo avisa que hace falta el turno | No requiere: uno o dos pasos evidentes (la tarea vive en Cajas) | P-cat | Enlazar «Abrir una caja» |

### Cotizaciones

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Guardar una cotización para un cliente: el mismo formulario que Nueva venta → «Guardar cotización» (o «Cobrar ahora») | `Cotizacion/Index` | `cotizaciones.create` | Parcial: hacer-una-venta y cotizacion-a-venta — dicen qué es, sin el paso a paso | Propuesto (guardar una cotización, con las anclas del cotizador) | P-cat | U-07 |
| Buscar cotizaciones guardadas: «Buscar», «Más filtros», Todas / Vigentes / Por vencer / Vencidas / Pasadas a venta / Canceladas | `Cotizacion/Listado` | `cotizaciones.view` | Parcial: cotizacion-a-venta — solo dónde están | No requiere: solo consulta | P-cat | Filtros |
| Pasar una cotización a venta: «Pasar a venta» → «Ver la venta» | `Cotizacion/Detalles/{id}` | `cotizaciones.convert` | cotizacion-a-venta | No requiere: uno o dos pasos evidentes | P-cat | — |
| Imprimir, descargar o numerar el presupuesto: «Más acciones» › «Imprimir», «Descargar PDF», «Emitir presupuesto numerado» | `Cotizacion/Detalles/{id}` | `cotizaciones.view`; numerar: `documentos.generate` | — | No requiere: uno o dos pasos evidentes | No | Artículo |
| Cancelar una cotización: «Cancelar cotización» | `Cotizacion/Detalles/{id}` | `cotizaciones.cancel` | — | No requiere: irreversible | No | Artículo |

### Devoluciones

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Devolver productos de una venta: en la venta, «Más» › «Devolver productos» → qué devuelve, cómo se resuelve («Nota de crédito», «Reembolso en efectivo», «Cambio por el mismo», «Cambio por otro producto»), motivo → «Registrar devolución» | ventana desde `Venta/Index` o `Venta/Details` | `devoluciones.create` + turno; venta Confirmada, Facturada o Entregada, de 30 días o menos | Parcial: confirmar-cobrar-facturar — solo cómo se resuelve la diferencia de un cambio | Propuesto (devolver productos) | P-cat | Artículo; U-06, U-08 |
| Aprobar y completar una devolución: «Aprobar» → «Completar» (mueve caja y stock); «Crear reclamo al proveedor»; «Vincular comprobante fiscal» | `Devolucion/Detalles/{id}` | `devoluciones.approve` / `complete`; `rmas.create`; `notascredito.linkfiscal` | — | No requiere: irreversible («Completar») | No | Artículo |
| Rechazar o anular una devolución: «Rechazar devolución», «Cancelar por error de carga» | `Devolucion/Detalles/{id}` | `devoluciones.reject` (las dos) | — | No requiere: irreversible | No | Artículo; U-08 |
| Buscar devoluciones y garantías: «Buscar», «Más filtros», filtros rápidos, Garantías, «Descargar planilla», «Nueva devolución» | `Devolucion/Index` (`?tab=garantias`) | `devoluciones.view` | — | No requiere: solo consulta | No | Artículo |
| Consultar y usar las notas de crédito: «Con saldo», «Anteriores»; se usan como forma de pago | `Devolucion/NotasCredito` | `notascredito.view` | — | No requiere: solo consulta | No | Artículo |

## 4. Clientes

Pestañas: Clientes · Créditos · Cobranza y mora (Panel · Clientes en mora · Alertas · Registro de procesos) · Documentación (`NavegacionModulos.cs:81-96`). Sin guías ni diálogo propio: «¿Cómo funciona?» abre el panel general.

### Clientes

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Dar de alta un cliente: «Nuevo cliente» → Personales · Cónyuge · Contacto · Laboral · Crédito, con «Anterior» / «Siguiente» → «Crear cliente» | panel de `Cliente/Index` | `clientes.create`; pestaña Crédito: `clientes.configurecredit` | — | Propuesto (dar de alta un cliente) | No | Artículo; U-13 |
| Buscar un cliente y leer su ficha: búsqueda en vivo, «Más filtros»; ficha con Resumen · Crédito · Documentación · Datos; «Imprimir» | `Cliente/Index`, `Cliente/Details/{id}` | `clientes.view` | — | Propuesto (recorrido por la ficha del cliente) | No | Artículo |
| Modificar los datos de un cliente: «Editar» o «Editar cliente» | `Cliente/Edit/{id}` | `clientes.update` | — | Propuesto (el del alta, sobre la edición) | No | Artículo; U-13 |
| Revisar el crédito del cliente: «Recalcular aptitud», «Actualizar BCRA», «Asignar puntaje manual», «Asignar garante», «Límites por puntaje» | ficha › Crédito; `Cliente/Index` («Límites por puntaje») | `clientes.update`, `clientes.consultbcra`, `clientes.managecreditlimits` | — | Propuesto (revisar la aptitud y el cupo) | No | Artículo |
| Cargar las referencias: «Agregar», «Registrar verificación», «Dar de baja» | ficha del cliente | `clientes.update` | — | No requiere: uno o dos pasos evidentes (la baja no se deshace) | No | Artículo |
| Completar los datos del contrato: «Completar datos del cliente» | ventana desde `ContratoVentaCredito/Preparar` | `clientes.view` / `clientes.update` | — | Propuesto (dentro de «Vender a crédito personal») | No | Artículo |
| Actuar sobre clientes marcados: casillas → «Exportar», «Desactivar», «Reactivar», «Quitar marcas», «Dar de baja» | `Cliente/Index` | `clientes.export` / `update` / `delete` | — | No requiere: uno o dos pasos evidentes | No | Artículo |
| Importar o exportar clientes con planilla: «Importar / Exportar» → «Subir y revisar» → «Aplicar…» | menú `PlanillasMenu` de `Cliente/Index` | `clientes.importar` / `clientes.export` | — (solo el «?» del menú, `PlanillasMenu/_Ayuda`) | Propuesto (importar una planilla, el común a los maestros) | No | Artículo común de planillas |
| Dar de baja un cliente: «Dar de baja cliente» → casilla «Confirmo…» → «Dar de baja al cliente» («No se puede deshacer») | `Cliente/Delete/{id}`; ficha › «Zona sensible» | `clientes.delete` | — | No requiere: irreversible | No | Artículo; U-12 |

### Créditos

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Consultar la cartera y las cuotas vencidas: «Buscar», filtros, cuotas vencidas, «Imprimir» del crédito | `Credito/Index`, `Credito/CuotasVencidas`, `Credito/Details/{id}` | `creditos.view` | — | No requiere: solo consulta | No | Artículo |
| Pagar o adelantar cuotas: «Pagar cuota», «Pagar cuota vencida» o «Adelantar» → monto o «Pagar total», medio de pago → vista previa → «Confirmar pago» o «Registrar adelanto» | `Credito/PagarCuota`, `Credito/AdelantarCuota` | `cobranzas.payinstallment` + turno | — | Propuesto (pagar una cuota, sin tocar «Confirmar pago») | No | Artículo |
| Aplicar o anular un punitorio: «Aplicar», «Anular» | `Credito/Details/{id}` | `cobranzas.applyfine` / `cobranzas.revertfine` | — | No requiere: uno o dos pasos evidentes (anular no se deshace) | No | Artículo |
| Aprobar o rechazar un crédito viejo (estado Solicitado): «Aprobar», «Rechazar» | `Credito/Details/{id}` | `creditos.approve` | — | No requiere: uno o dos pasos evidentes | No | Artículo; U-10 |
| Cancelar un crédito: «Cancelar crédito» | `Credito/Details/{id}` | `creditos.approve` | — | No requiere: irreversible | No | Artículo |

### Cobranza y mora

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Seguir la mora: Panel, Clientes en mora, Alertas y Registro de procesos; «Ejecutar proceso ahora», filtros, «Marcar leída», «Resolver» | `Mora/Index`, `ClientesMora`, `Alertas`, `Logs` | `cobranzas.viewarrears` + `mora.view`; acciones: `mora.manage` | — | Propuesto (recorrido por Cobranza y mora) | No | Artículo |
| Gestionar a un cliente en mora: «Registrar contacto», «Registrar promesa», «Crear acuerdo» → «Activar» / «Marcar incumplido»; «Registrar pago» | `Mora/FichaCliente/{id}` | `mora.manage` | — | Propuesto (registrar una promesa o un acuerdo) | No | Artículo |
| Cancelar un acuerdo de pago: «Cancelar» | `Mora/FichaCliente/{id}` | `mora.manage` | — | No requiere: irreversible | No | Artículo |

### Documentación

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Buscar y revisar documentos de clientes: filtros, «Ver», «Descargar» | `DocumentoCliente/Index`, `Details` | `clientes.viewdocs` | — | No requiere: solo consulta | No | Artículo |
| Subir, verificar, rechazar o reemplazar un documento: «Subir» o «Subir documento», «Verificar», «Rechazar», «Reemplazar» | `DocumentoCliente/Upload`, `Details`; ficha › Documentación | `clientes.uploaddocs` / `verifydocs` / `rejectdocs` | — | Propuesto (subir y verificar un documento) | No | Artículo |
| Eliminar un documento: «Eliminar» | `DocumentoCliente/Details` | `clientes.deletedocs` | — | No requiere: irreversible | No | Artículo |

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

Pestañas: Productos · Alertas · Movimientos · Categorías y marcas · Listas de precios (`NavegacionModulos.cs:104-124`). Diálogo «¿Cómo funciona Inventario?» en todas las pestañas de `/Catalogo` (`Views/Catalogo/_AyudaInventario.cshtml`): Buscar · Cargar · Stock · Alertas · Precios.

### Productos

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Buscar y consultar un producto: «Buscar», «Más filtros», Activos / Stock bajo / Agotados / Inactivos, «Columnas»; panel «Producto» con «Ver» | `Catalogo/Index?tab=productos`, `#modal-ver-producto` | `productos.view` | buscar-un-producto | `inventario-productos` (de pantalla) | P-inv | E-3 |
| Cargar un producto: «Nuevo producto» → «Lo esencial», «Costos adicionales e IVA», «Cuotas y crédito personal», «Descripción y características» → «Guardar producto» | ventana CreateAjax | `productos.create` | cargar-un-producto | `inventario-productos` (paso «Nuevo producto»); Propuesto (cargar un producto) | P-cat | Recorrido de tarea |
| Modificar un producto: «Editar» → «Guardar cambios»; estrella y % de comisión en la fila | ventana EditAjax; fila | `productos.update` | cargar-un-producto | Propuesto (el de cargar, sobre Editar) | P-cat | — |
| Cambiar el precio de un producto o revertir un cambio: «Más» › «Cambiar precio»; panel «Producto» › «Cambios de precio» › «Revertir» | fila y panel «Producto» | `productos.update` + `precios.apply`; revertir: `precios.revert` | Parcial: buscar-un-producto y aumentar-precios — los nombran sin el paso a paso | No requiere: uno o dos pasos evidentes | P-cat | Pasos |
| Aumentar precios de muchos productos: marcar → «Aumentar precios (n)» → alcance, «Porcentaje» o «Monto fijo», redondeo, motivo → «Ver cómo quedan» → «Aplicar» → «Deshacer» | `#modal-aumento-precios` | se ve con `precios.simulate`; aplicar: `precios.apply`; deshacer: `precios.revert` | aumentar-precios | `inventario-productos` (paso «Aumentar precios»); Propuesto (aumentar precios, hasta «Ver cómo quedan») | P-cat | U-16 |
| Dejar de vender o eliminar un producto: «Activo»; «Más» › «Eliminar producto…» (se bloquea con stock o con una orden abierta) | ventana Editar; fila | `productos.update` / `productos.delete` | cargar-un-producto | No requiere: irreversible | P-cat | — |
| Gestionar unidades con número de serie: «Stock y unidades» → «Agregar unidades» («Previsualizar» → «Confirmar carga»), «Gestionar» («Reintegrar a stock», «Dar de baja», «Marcar faltante», «Finalizar reparacion»), «Conciliar stock», «Activar trazabilidad» / «Desactivar trazabilidad» | `Producto/Inventario/{id}`, `Producto/Unidades`, `UnidadesGlobal` | `productos.update` (+ `movimientos.create`) | Parcial: cargar-un-producto — solo nombra «Requiere número de serie» y «Stock y unidades» | Propuesto (agregar unidades con número de serie) | P-cat | Artículo; U-18, U-23 |
| Importar o exportar con planilla: «Importar / Exportar» → «Exportar a Excel» o CSV; «Importar planilla…», «Importar precios…», «Importar stock contado…» → «Subir y revisar» → «Aplicar…»; «Descartar la planilla», «Deshacer la planilla», «Armar el lote de precios» | menú `PlanillasMenu`; `Planillas/*` | según el maestro (`productos.importar` / `export`, `precios.importar`…) | Parcial: cargar-un-producto — solo lo nombra; «?» del menú (`PlanillasMenu/_Ayuda`) | Propuesto (importar una planilla, hasta «Aplicar…») | P-cat | Artículo común; U-22 |
| Publicar un producto en Mercado Libre: «Más» › «Crear borrador en Mercado Libre…» | fila | `mercadolibre.sync` | — | No requiere: uno o dos pasos evidentes (sigue en Mercado Libre › Borradores) | No | Artículo |

### Alertas, Movimientos y Categorías y marcas

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Atender las alertas de stock: Pendientes, Críticas; «Ajustar stock», «Resolver», «Más» › «Generar orden de compra», «Marcar en proceso», «Ignorar…»; «Generar alertas ahora» | `Catalogo/Index?tab=alertas`, `AlertaStock/*` | `stock.viewalerts`; acciones: `stock.adjust` | alertas-de-stock | `inventario-productos` (paso «Alertas») | P-inv | U-17 |
| Ajustar el stock: «Registrar ajuste» o «Ajustar stock» → «Entró mercadería», «Salió mercadería» o «Conté el stock» | ventana `_AjusteStockModal` | `movimientos.create` | ajustar-stock | `inventario-productos` (paso «Registrar ajuste»); Propuesto (registrar un ajuste) | P-inv | Recorrido de tarea |
| Ver los movimientos y el Kardex: «Filtrar», «Unidades físicas», «Historial»; Kardex «Imprimir / PDF» | `Catalogo/Index?tab=movimientos`, `MovimientoStock/*` | `movimientos.view` | ajustar-stock | No requiere: solo consulta | P-cat | — |
| Cargar categorías y marcas: «Nueva categoría» / «Nueva marca», «Editar», «Eliminar…», «Importar / Exportar» | `Catalogo/Index?tab=categorias` y `?tab=marcas` | `categorias.*`, `marcas.*` | Parcial: cargar-un-producto — sección «Categorías y marcas», sin «Eliminar…» ni planillas | `inventario-productos` (paso «Categorías o marcas») | P-cat | U-21 |

### Listas de precios

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Crear, editar o dar de baja una lista de precios: «Nueva lista», «Editar», «Dar de baja…» (conserva los precios) | `ListaPrecio/*` | `precios.create` / `update` / `delete` | — (ayuda vieja `_ListaPrecioAyuda`) | Propuesto (crear una lista de precios) | No | Pasar la ayuda vieja al catálogo |
| Fijar el precio de un producto en una lista: «Precios» → «Fijar precio»; «Historial»; «Planilla de la lista» | `ListaPrecio/Precios`, `FijarPrecio` | `precios.view` / `precios.apply` | — (ayuda vieja `_ListaPrecioAyuda`) | No requiere: uno o dos pasos evidentes | No | Artículo |
| Cambiar precios por lotes: «Nueva simulación» → «Simular» → «Autorizar» («Aprobar» o «Rechazar lote») → «Aplicar precios» → «Revertir»; «Cancelar lote»; «Exportar Excel» | `CambiosPrecios/*` | `precios.simulate` / `approve` / `apply` / `revert` / `history` | Parcial: aumentar-precios — solo lo nombra; ayuda vieja `_ListaPrecioAyuda` en `CambiosPrecios/Index` | Propuesto (simular un lote, hasta «Simular») | P-cat | U-19, U-20 |
| Cargar precios en dólares por producto: «Ver precios por producto» → «Guardar precios base», «Guardar «lista»», «Guardar «servicio»» | `PreciosDolares/*` | `precios.view` / `precios.apply`; servicios: `configuracion.update` | — | No requiere: uno o dos pasos evidentes | No | Artículo; U-22 |

## 8. Proveedores

Pestañas: Proveedores · Órdenes de compra · Cuentas por pagar · Tesorería (`NavegacionModulos.cs:126-133`). Diálogos «¿Cómo funcionan los proveedores?» (`Proveedor/_AyudaProveedores`) y «¿Cómo funciona una orden de compra?» (`OrdenCompra/_AyudaOrdenCompra`). Cuentas por pagar y Tesorería conservan sus ayudas viejas. Sin anclas de ayuda.

### Proveedores y Órdenes de compra

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Cargar un proveedor: «Nuevo proveedor» → «Guardar proveedor» | `Proveedor/Index` (ventana) | `proveedores.create` | cargar-un-proveedor | Propuesto (cargar un proveedor) | P-cat | Recorrido |
| Buscar un proveedor y leer su ficha: «Buscar», Activos / Inactivos / Todos, «Ver»; ficha con Resumen · Órdenes de compra · Cuenta corriente | `Proveedor/Index`, `Proveedor/Details/{id}` | `proveedores.view` | cargar-un-proveedor | No requiere: solo consulta | P-cat | U-26 |
| Modificar, desactivar o eliminar un proveedor: «Más» › «Editar proveedor», «Proveedor activo», «Eliminar proveedor» (solo sin órdenes, cheques ni saldo) | `Proveedor/Index`, ficha | `proveedores.update` / `proveedores.delete` | cargar-un-proveedor | No requiere: uno o dos pasos evidentes (eliminar no se deshace) | P-cat | — |
| Importar o exportar proveedores con planilla: «Importar / Exportar» | menú `PlanillasMenu` de `Proveedor/Index` | `proveedores.importar` / `proveedores.export` | — («?» del menú) | Propuesto (importar una planilla, el común) | No | Artículo común |
| Hacer una orden de compra: «Nueva orden» → «Elegir otro proveedor», «Agregar producto», descuento, «Ya se la mandé al proveedor» → «Guardar orden» | `OrdenCompra/Create` (también desde una alerta, el Inicio o la fila del producto) | `ordenescompra.create` | orden-de-compra | Propuesto (hacer una orden de compra) | P-cat | Recorrido |
| Seguir una orden y avanzar su estado: Todas / Por enviar / Esperando mercadería / Recibidas / Canceladas; «Marcar como enviada», «Marcar como confirmada», «Marcar como en tránsito»; «Editar» (Borrador o Enviada) | `OrdenCompra/Index`, `Details/{id}`, `Edit` | `ordenescompra.view` / `update` | orden-de-compra | No requiere: uno o dos pasos evidentes | P-cat | — |
| Recibir la mercadería: «Recibir mercadería» → lo que llegó o «Recibir todo lo que falta» → «Confirmar recepción» (no se anula); «Cerrar sin recibir» | `OrdenCompra/Details/{id}` | `ordenescompra.receive` (orden Confirmada o En tránsito) | recibir-mercaderia | Propuesto (recibir mercadería, sin tocar «Confirmar recepción») | P-cat | Recorrido |
| Cancelar o eliminar una orden: «Más» › «Cancelar orden», «Eliminar» (solo en Borrador) | `OrdenCompra/Index`, `Details/{id}` | `ordenescompra.cancel`; eliminar: sin comprobar | orden-de-compra | No requiere: irreversible | P-cat | — |

### Cuentas por pagar y Tesorería

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Registrar la factura o un comprobante del proveedor: «Registrar factura» (desde la orden) o «Nuevo comprobante» → Factura / Nota de débito / Nota de crédito, «Neto», «IVA» → «Registrar comprobante» | `CuentaPorPagar/Crear` | `cuentasporpagar.createinvoice` | Parcial: recibir-mercaderia — solo cuándo se registra; ayuda vieja `_AyudaCuentasPorPagar` | Propuesto (registrar un comprobante) | P-cat | Pasar la ayuda vieja al catálogo |
| Pagarle a un proveedor: «Registrar pago» → «Pagar el saldo» o importe, medio, «Origen de los fondos», fecha → «Registrar pago»; sin orígenes, «Ir a Tesorería» | `CuentaPorPagar/Pagar` | `cuentasporpagar.pay` | — (ayuda vieja `_AyudaCuentasPorPagar`) | Propuesto (registrar un pago, sin tocar «Registrar pago») | No | Artículo; U-25 |
| Registrar y aplicar anticipos y notas de crédito: «Registrar anticipo», «Aplicar anticipo», «Aplicar nota de crédito» | `CuentaPorPagar/Anticipar`, `AplicarAnticipo`, `ImputarNotaCredito` | `cuentasporpagar.pay` | — (ayuda vieja `_AyudaCuentasPorPagar`) | Propuesto (registrar y aplicar un anticipo) | No | Artículo; U-24 |
| Anular un comprobante, un pago o un anticipo: «Anular comprobante» (antes, anular las imputaciones), «Anular pago», con motivo | `CuentaPorPagar/Detalle/{id}` y otras | `cuentasporpagar.cancel` | — (ayuda vieja) | No requiere: irreversible | No | Artículo |
| Consultar lo que se le debe a cada proveedor: Todos / Por pagar / Sin pagar / Pago parcial / Vencidos / Pagados; «Cuenta corriente», «Antigüedad de deuda» | `CuentaPorPagar/Index`, `EstadoCuenta`, `Antiguedad` | `cuentasporpagar.view` | Parcial: cargar-un-proveedor — solo «Le debés»; ayuda vieja | No requiere: solo consulta | P-cat | Artículo |
| Cargar los orígenes de fondos: períodos, «Nuevo origen de fondos», «Editar», «Eliminar» (solo sin movimientos) | `Tesoreria/*` | `tesoreria.view` / `tesoreria.configure` | — (ayuda vieja `_AyudaTesoreria`) | No requiere: uno o dos pasos evidentes | No | Pasar la ayuda vieja al catálogo |

## 9. Reportes

Pestañas: Reportes · Valoración de stock (`NavegacionModulos.cs:135-139`). Sin guías; Valoración de stock tiene una ayuda vieja.

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Generar el reporte de ventas: Hoy / Este mes / Mes anterior / Este año → «Generar reporte» → «Exportar Excel» / «Exportar PDF» | `Reporte/Index`, `Reporte/Ventas` | `reportes.view`; exportar: `reportes.export` | — | No requiere: solo consulta | No | Artículo; U-28 |
| Ver IVA, márgenes, comisiones y morosidad: «Filtrar», «Configurar umbrales», «Excel» / «PDF» | `Reporte/Iva`, `Margenes`, `ComisionesVendedores`, `Morosidad` | `reportes.view`; exportar: `reportes.export`; umbrales: `configuracion.view`; comisiones de otros: `reportes.viewallcommissions` | — | No requiere: solo consulta | No | Artículo; U-27 |
| Ver los movimientos valorizados: «Generar reporte», «Exportar Excel» | `Reporte/MovimientosValorizados` | `reportes.stock` | — | No requiere: solo consulta | No | Artículo; U-28 |
| Consultar la valoración de stock: «Buscar», «Limpiar filtros», «Exportar a Excel» | `ValoracionStock/Index` | `valoracionstock.view` | — (ayuda vieja `_AyudaValoracionStock`, con simulador) | No requiere: solo consulta | No | Pasar la ayuda vieja al catálogo |
| Revisar las diferencias de cambio: filtrar, «Exportar CSV», «Vincular comprobante», «Quitar» | `DiferenciasCambio/Index` (404 si el criterio no está habilitado) | `reportes.view`; exportar: `reportes.export`; vincular y quitar: `creditos.configure` | — | No requiere: uno o dos pasos evidentes | No | Artículo; U-22 |

## 10. Mercado Libre

Vistas en `Views/MercadoLibre1`; pestañas Panel, Publicaciones, Órdenes, Atención, Aumentos, Borradores, Conexión y Configuración. El encabezado dice «Modo: Simulación» o «Modo: Real». Sin guía, sin ayuda y sin anclas.

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Consultar el panel y el modo: «Modo: Simulación» / «Modo: Real» | `MercadoLibre/Dashboard` | `mercadolibre.view` | — | No requiere: solo consulta | No | Artículo |
| Conectar la cuenta: «Conectar Mercado Libre», «Probar conexión», «Importar publicaciones» | Conexión | `mercadolibre.connect` / `sync` | — | No requiere: uno o dos pasos evidentes | No | Artículo; U-29 |
| Desconectar la cuenta: «Desconectar» | Conexión | `mercadolibre.connect` | — | No requiere: irreversible | No | Artículo |
| Sincronizar y vincular publicaciones: «Previsualizar sync» → «Simular sync» o «Aplicar sync»; «Vincular», «Crear producto», «Pausar» / «Reactivar», fotos | Publicaciones, `Listing` | `mercadolibre.sync` / `link` | — | Propuesto (sincronizar publicaciones, hasta «Simular sync») | No | Artículo; U-23 |
| Finalizar una publicación o aplicar fotos: «Finalizar (irreversible)», «Aplicar fotos» | `Listing` | `mercadolibre.sync` | — | No requiere: irreversible | No | Artículo |
| Preparar un borrador: «Crear borrador», «Validar», «Simular publicación», «Guardar borrador», «Descartar» | Borradores | `mercadolibre.sync` | — | Propuesto (preparar un borrador, sin publicar) | No | Artículo |
| Atender las órdenes: «Importar recientes», «Crear venta» (descuenta stock), «Ignorar», «Actualizar envío», «Registrar en caja», «Resolver» | Órdenes | `mercadolibre.orders` | — | Propuesto (de la orden a la venta, sin tocar «Crear venta») | No | Artículo; U-29 |
| Responder preguntas: «Responder en ML» o «Simular respuesta» | Atención | `mercadolibre.orders` | — | No requiere: uno o dos pasos evidentes | No | Artículo |
| Aumentar precios por lote: «Nuevo lote» → simular, aplicar, cancelar, revertir | Aumentos | `mercadolibre.sync` | — | Propuesto (simular un aumento) | No | Artículo |
| Configurar y pasar a modo real: «Guardar configuración», «Importar catálogo», «Activar modo real», «Volver a simulación» | Configuración | `mercadolibre.config` / `realmode` | — | No requiere: irreversible («Activar modo real» opera de verdad) | No | Artículo |

## 11. Dólar (Moneda)

Configuración › Dólar: Dólar de hoy · Ajustes · Precios en dólares · Historial (`ConfiguracionMoneda/Index`, `Helpers/NavegacionConfiguracion.cs:45-50`). Diálogo «¿Cómo funciona el dólar en el sistema?» (`ConfiguracionMoneda/_AyudaMoneda`), con actualizar-cotizacion, automatica-y-vuelto y tres-monedas.

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Ver qué dólar usa el sistema y si está al día | Dólar de hoy; encabezado | `moneda.view` | actualizar-cotizacion | `moneda-cotizaciones` (de pantalla) | P-cat | — |
| Actualizar la cotización: «Actualizar ahora» | Dólar de hoy | `moneda.updaterate` | actualizar-cotizacion | `moneda-cotizaciones` (paso «Actualizar o cargar a mano») | P-cat | — |
| Cargar la cotización a mano y quitarla: «Cargar a mano» (valor y motivo); «Quitar el valor a mano» | Dólar de hoy | `moneda.updaterate` | actualizar-cotizacion | `moneda-cotizaciones` (paso «Actualizar o cargar a mano») | P-cat | — |
| Resolver un valor por revisar: «Hay un valor por revisar» → «Revisar» → aceptarlo o no | Dólar de hoy | `moneda.updaterate` | actualizar-cotizacion | No requiere: irreversible (aceptarlo cambia el dólar que usa el sistema) | P-cat | — |
| Cambiar la actualización automática: frecuencia, vigencia y variación que pide revisión → «Cambiar» | Ajustes | `moneda.configure` | automatica-y-vuelto | `moneda-cotizaciones` (paso «Actualización automática») | P-cat | — |
| Fijar el tope del vuelto en dólares billete, con motivo | Ajustes | `moneda.configure` | automatica-y-vuelto | `moneda-cotizaciones` (paso «Vuelto cuando pagan con dólares») | P-cat | — |
| Pasar los precios a dólares o volver a pesos: «Los precios siguen al dólar» / «Los precios están en pesos», vista previa, «Dejar de seguir al dólar» | Precios en dólares; `ConversionMoneda/VistaPrevia` | `moneda.activate` | Parcial: automatica-y-vuelto — solo los datos técnicos | `moneda-cotizaciones` (paso «Precios en pesos o en dólares»); tarea: No requiere: irreversible (cambia todos los precios) | P-cat | Artículo |
| Decidir qué pasa con los precios cuando cambia el dólar: «Cuando cambia el dólar» → «Cambiar» → «Guardar»; «Cambios de precios por el dólar» | Precios en dólares | `moneda.revalue` | Parcial: automatica-y-vuelto — solo los datos técnicos | `moneda-cotizaciones` (paso «Precios en pesos o en dólares») | P-cat | Artículo |
| Consultar el historial y las consultas a la fuente: «Columnas» | Historial | `moneda.view` | Parcial: actualizar-cotizacion — no explica el historial | `moneda-cotizaciones` (pasos «Historial» y «Consultas a la fuente») | P-cat | — |
| Entender las tres monedas y pactar una venta en dólares: «Moneda de la venta», «Moneda de cobro», «Pactar en dólares» | Dólar de hoy, `Venta/Create`, `Venta/Edit` | `moneda.view` o `ventas.view`; pactar: `ventas.pactardolares` | tres-monedas | No requiere: solo consulta | P-cat | — |

## 12. Configuración

Menú del usuario › «Configuración»: Ventas y cobros · Dólar (sección 11) · Créditos y mora · Datos y documentos (`Helpers/NavegacionConfiguracion.cs:39-69`). Sin «Editar» en el rol: «Solo lectura…». Sin guías, salvo el Dólar.

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Cargar los medios de pago y las tarjetas: agregar medio o tarjeta, editar, quitar, «Volver a usar» | `ConfiguracionPago/MediosPago` | `configuracion.view` / `update` | — | Propuesto (agregar un medio de pago o una tarjeta) | No | Artículo |
| Eliminar un medio de pago | `ConfiguracionPago/MediosPago` | `configuracion.update` | — | No requiere: irreversible | No | Artículo |
| Fijar los precios de envíos y armados: «Guardar precios» | `ServiciosVenta` | `configuracion.update` | — | No requiere: uno o dos pasos evidentes | No | Artículo; U-30 |
| Fijar los márgenes de rentabilidad: «Guardar» | `ConfiguracionRentabilidad` | `configuracion.update` | — | No requiere: uno o dos pasos evidentes | No | Artículo |
| Configurar el crédito personal: planes, perfiles, recargo por atraso, permitir, dólares | `ConfiguracionPago/CreditoPersonal` | `configuracion.update`; recargo: `configuracion.managepunitorio` | — | Propuesto (configurar un plan de crédito) | No | Artículo |
| Mantener las plantillas de contrato: «Plantilla del contrato»; «Nueva plantilla», «Editar», «Desactivar» / «Activar», «Aplicar al impreso» | `ConfiguracionContratoCredito`, `PlantillaContratoCredito` | `configuracion.view` / `update` | — | Propuesto (crear o editar una plantilla, sin «Aplicar al impreso») | No | Artículo; U-31, U-32, U-33 |
| Configurar el vencimiento de las ventas a crédito sin confirmar: días, simulación, «Guardar» | `VencimientoCreditos` | `configuracion.update` | Parcial: hacer-una-venta — solo dice dónde se fija | No requiere: uno o dos pasos evidentes | P-cat | Artículo |
| Configurar la mora: «Plazos» y «Revisión de cuotas» → «Guardar cambios» | `Mora/ConfiguracionExpandida` | `mora.config` + `cobranzas.viewarrears` | — | Propuesto (configurar los plazos de mora) | No | Artículo; U-30 |
| Recalcular los puntajes: «Ver qué cambiaría» → «Aplicar» | `Mantenimiento/ScoringGlobal` | `configuracion.recalcularscoringglobal` | — | No requiere: irreversible | No | Artículo |
| Fijar cada cuánto se avisa revisar los datos del cliente: «Avisar cada», «Guardar» | `ConfiguracionCliente` | `configuracion.update` | — | No requiere: uno o dos pasos evidentes | No | Artículo |
| Cambiar los prefijos de numeración: «Guardar prefijos» | `PrefijosNumeracion` | `configuracion.update` | — | No requiere: uno o dos pasos evidentes | No | Artículo (la numeración nueva no vuelve atrás) |
| Configurar los documentos: Plantillas, Reglas, Paquetes, Tipos, Datos de la empresa, Variables | `DocumentosConfig` | `documentos.managetemplates` / `managerules` / `managetypes` | — | Propuesto (recorrido por la configuración de documentos) | No | Artículo |
| Revisar y corregir la calidad de datos: filtros, descargar, corregir con planilla, localidades | `CalidadDatos` | `calidaddatos.view` / `export` / `correct` / `revalidate` | — | Propuesto (corregir con planilla, hasta aplicar) | No | Artículo |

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
| Iniciar sesión: «Usuario», «Contraseña», «Mantener sesión iniciada» → «Iniciar sesión» | `Identity/Account/Login` | sin sesión | primeros-pasos | No requiere: uno o dos pasos evidentes | P-cat | — |
| Aceptar los términos en el primer ingreso: «Nombre completo» → «Aceptar y continuar» | `Identity/Account/Login` (términos) | con sesión | primeros-pasos | No requiere: uno o dos pasos evidentes | P-cat | U-46 |
| Saber por qué no podés entrar: 5 intentos fallidos bloquean 5 minutos; un usuario inactivo no entra; «Acceso bloqueado» → «Volver a iniciar sesión»; «¿Olvidaste tu contraseña o no tenés acceso? Contactá al administrador.» | `Login`, `Lockout` | sin sesión | Parcial: primeros-pasos — dice pedir ayuda, sin los 5 intentos ni el bloqueo | No requiere: solo consulta | P-cat | Sumar el bloqueo; U-45 |
| Entender el acceso denegado: «Volver al Dashboard», «Volver atrás» | `AccessDenied` (403) | con sesión | Parcial: primeros-pasos — «Si no ves algo» | No requiere: solo consulta | P-cat | — |
| Cambiar el teléfono en «Mi perfil»: «Teléfono» → «Guardar» | `Identity/Account/Manage` | con sesión | — | No requiere: uno o dos pasos evidentes | No | Artículo; U-45 |
| Cerrar sesión: tu nombre › «Cerrar sesión» | menú del usuario | con sesión | primeros-pasos | No requiere: uno o dos pasos evidentes | P-cat | — |

## Resumen por módulo

| Módulo | Tareas | Artículo completo | Artículo parcial | Sin artículo | Recorrido de pantalla | Recorrido de tarea hecho | Recorrido de tarea propuesto | No requiere recorrido | Verificadas («Sí») | Con pendiente |
|---|---|---|---|---|---|---|---|---|---|---|
| 1. Para empezar (inicio) | 4 | 4 | 0 | 0 | 0 | 0 | 1 | 3 | 0 | 1 |
| 2. Inicio y elementos de todas las pantallas | 8 | 8 | 0 | 0 | 1 | 1 | 1 | 5 | 2 | 1 |
| 3. Ventas | 22 | 3 | 12 | 7 | 1 | 0 | 6 | 16 | 0 | 21 |
| 4. Clientes | 20 | 0 | 0 | 20 | 0 | 0 | 10 | 10 | 0 | 20 |
| 5. Cajas | 8 | 8 | 0 | 0 | 0 | 4 | 0 | 4 | 4 | 1 |
| 6. Documentos | 3 | 3 | 0 | 0 | 0 | 0 | 1 | 2 | 0 | 1 |
| 7. Inventario | 17 | 8 | 5 | 4 | 6 | 0 | 8 | 6 | 0 | 14 |
| 8. Proveedores | 14 | 7 | 2 | 5 | 0 | 0 | 7 | 7 | 0 | 11 |
| 9. Reportes | 5 | 0 | 0 | 5 | 0 | 0 | 0 | 5 | 0 | 5 |
| 10. Mercado Libre | 10 | 0 | 0 | 10 | 0 | 0 | 4 | 6 | 0 | 10 |
| 11. Dólar (Moneda) | 10 | 7 | 3 | 0 | 8 | 0 | 0 | 2 | 0 | 2 |
| 12. Configuración | 13 | 0 | 1 | 12 | 0 | 0 | 6 | 7 | 0 | 13 |
| 13. Usuarios y Seguridad (piloto, Etapa 2) | 12 | 12 | 0 | 0 | 0 | 6 | 0 | 6 | 12 | 0 |
| 14. Ingreso y Mi perfil (Identity) | 6 | 3 | 2 | 1 | 0 | 0 | 0 | 6 | 0 | 3 |
| **Total** | **152** | **63** | **25** | **64** | **16** | **11** | **44** | **85** | **18** | **103** |

Se cuentan las filas de las tablas. «Recorrido de pantalla» y «Recorrido de tarea propuesto» se superponen: una tarea puede tener el recorrido de pantalla y además uno de tarea propuesto. Tienen tareas verificadas Usuarios y Seguridad («Sí — QA-seg»), el Inicio y Cajas («Sí — QA-t3»); las demás guías tienen P-cat o P-inv. «Con pendiente» incluye las filas cuyo único pendiente es un problema de `usabilidad.md` que la guía tiene que explicar; no cuenta «— (U-nn, aparte)», donde la guía ya lo explica.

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
