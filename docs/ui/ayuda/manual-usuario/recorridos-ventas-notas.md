# Recorridos de Ventas, Cotizaciones y Devoluciones: notas del ejecutor

Tanda `task/manual-recorridos`, rama `task/rec-ventas` (desde `ad8d064e`). Decisión del propietario del 2026-12-30: cada función del manual tiene su recorrido. Alcance: la sección «3. Ventas» de `cobertura.md`, salvo la fila «Entender las tres monedas y pactar una venta en dólares», que hace el ejecutor de Dólar.

Todo está en `Helpers/Ayuda/Modulos/AyudaVentas.cs`. Las vistas solo suman `data-ayuda-ancla`. No se tocó JS: ningún recorrido entra en las ventanas `div` de `cotizacion-simulador-ui.js`, que son las que cierran con Esc. Los que llegan a «Cobrar ahora», «Seguir con el crédito» o «Elegir las cuotas» terminan en ese botón, porque el botón guarda la venta antes de abrir la ventana.

Resultado del runner a 1366: base sintética `TheBury_recventas_Preview`, usuario `administrador`, instancia en el puerto 5361, commit `7eb0254c`. La base no tiene ventas, cotizaciones ni devoluciones, y el administrador ya tiene su turno de caja abierto. Por eso los recorridos que empiezan en una venta, una cotización o una devolución concreta terminan en «No encuentro…» (`falta-elemento`) y figuran como «sin datos», con el dato que falta.

## Recorridos

Acciones: T = Tocar, C = Completar, M = Mirar. (N) = Navega, (op) = Opcional.

| Clave | Título | Guía | Inicio | Pasos | `PermisosTarea` | Runner 1366 |
|---|---|---|---|---|---|---|
| `venta-asistente` (sin cambios) | Hacer una venta | hacer-una-venta (principal) | `Venta/Create` | productos C, cliente C, entrega C, formas de pago C, total M, barra M | — (ver «Pendientes») | no se volvió a correr (no cambió) |
| `venta-cobrar` | Cobrar una venta en el momento | hacer-una-venta (otro) | `Venta/Create` | productos C, cliente C, formas de pago C, factura C (op), total M, «Cobrar ahora» M | `ventas.confirm`, `cotizaciones.view`, `create`, `convert` | completo |
| `venta-abrir-caja` | Abrir la caja desde Ventas | hacer-una-venta (otro) | `Venta/Index` | «Nueva venta» M, «Abrir caja» T, caja C, fondo inicial C, «Abrir caja» M (en `Caja/Abrir`) | `caja.open` | sin datos (`falta-elemento`): el administrador ya tiene su turno abierto y no aparece el aviso con «Abrir caja» |
| `venta-crear-caja` | Crear la primera caja desde Ventas | hacer-una-venta (otro) | `Venta/Index` | «Nueva venta» M, «Crear caja» T, código C, nombre C (en `Caja/Create`) | `caja.create` | sin datos (`falta-elemento`): la base ya tiene cajas y no aparece «Crear caja» |
| `venta-completar` (modificado) | Completar una venta guardada | completar-una-venta (principal) | `Venta/Index` | «Por confirmar» T (N), buscar C, «Ver» T, «Completar venta» T, pasos C, botones M | `ventas.update`, `ventas.editdraft` (nuevo) | sin datos (`falta-elemento`): ninguna venta por confirmar |
| `venta-confirmar` | Confirmar y cobrar una venta | confirmar-cobrar-facturar (principal) | `Venta/Index` | «Por confirmar» T (N), buscar C, «Ver» T, «Confirmar y cobrar» T, cobro C, botones M (en `Venta/Confirmacion`) | `ventas.confirm` | sin datos (`falta-elemento`): ninguna venta por confirmar |
| `venta-facturar` | Facturar una venta cobrada | facturar-una-venta (principal) | `Venta/Index` | buscar C, «Ver» T, «Facturar» T, datos de la factura C, «Emitir factura» M | `ventas.invoice` | sin datos (`falta-elemento`): ninguna venta cobrada sin factura |
| `venta-imprimir-factura` | Imprimir la factura de una venta | facturar-una-venta (otro) | `Venta/Index` | buscar C, «Ver» T, «Imprimir factura» M | — | sin datos (`falta-elemento`): ninguna venta facturada |
| `venta-imprimir-detalle` | Imprimir el detalle de una venta | facturar-una-venta (otro) | `Venta/Index` | buscar C, «Ver» T, «Más acciones» T (op), «Imprimir este detalle» M | — | sin datos (`falta-elemento`): ninguna venta |
| `venta-buscar` | Buscar una venta | buscar-ventas (principal) | `Venta/Index` | buscar C, «Ver» M (op), «Más filtros» T, filtros C, filtros rápidos M | — | completo |
| `venta-autorizar` | Autorizar una venta | autorizar-una-venta (principal) | `Venta/Index` | «Por autorizar» T (N), buscar C, «Ver» T, «Autorizar» T, motivo C, «Autorizar» M | `ventas.authorize` | sin datos (`falta-elemento`): ninguna venta por autorizar |
| `venta-rechazar` | Rechazar una venta | autorizar-una-venta (otro) | `Venta/Index` | «Por autorizar» T (N), buscar C, «Ver» T, «Rechazar» T, motivo C, «Rechazar» M | `ventas.reject` | sin datos (`falta-elemento`): ninguna venta por autorizar |
| `venta-credito` | Vender con crédito personal | vender-a-credito (principal) | `Venta/Create` | productos C, cliente C, «Crédito personal» C, «Seguir con el crédito» M | `creditos.configure`, `cotizaciones.view`, `create`, `convert` | completo |
| `venta-credito-cuotas` | Elegir las cuotas al completar una venta | vender-a-credito (otro) | `Venta/Index` | «Por confirmar» T (N), buscar C, «Ver» T, «Completar venta» T, «Forma de pago» T, «¿Cómo paga?» C, «Elegir las cuotas» M | `creditos.configure` | sin datos (`falta-elemento`): ninguna venta por confirmar |
| `venta-envio` | Cambiar el estado de un envío | seguir-un-envio (principal) | `Venta/Index` | «Por entregar» T (N), buscar C, «Ver» T, «Más acciones» T, «Cambiar estado del envío» T, nuevo estado C, «Guardar estado» M | `ventas.update` | sin datos (`falta-elemento`): ninguna venta por entregar |
| `venta-entregas-cerradas` | Ver las entregas cerradas | seguir-un-envio (otro) | `Venta/Index` | «Por entregar» T (N), «Entregas cerradas» T, mes C | — | completo |
| `venta-recibir-dolares` | Registrar los dólares billete de una venta | recibir-dolares-de-una-venta (principal) | `Venta/Index` | buscar C, «Ver» T, «Más acciones» T, «Recibir dólares billete» M | `caja.dolares` | no corrido: el administrador no tiene `caja.dolares` (solo SuperAdmin) y ninguna guía se lo ofrece |
| `venta-completar-cobro-dolares` | Completar un cobro en dólares pendiente | recibir-dolares-de-una-venta (otro) | `Venta/Index` | buscar C, «Ver» T, «Completar cobro en dólares» M | `caja.dolares` | no corrido: el mismo motivo |
| `venta-anular-factura` | Anular la factura de una venta | anular-o-cancelar-una-venta (principal) | `Venta/Index` | buscar C, «Ver» T, «Más acciones» T, «Anular factura» T, motivo C, «Anular factura» M | `ventas.invoice` | sin datos (`falta-elemento`): ninguna venta facturada |
| `venta-cancelar` | Cancelar una venta | anular-o-cancelar-una-venta (otro) | `Venta/Index` | buscar C, «Ver» T, «Más acciones» T, «Cancelar venta» T, motivo y confirmación C, «Cancelar venta» M | `ventas.cancel` | sin datos (`falta-elemento`): ninguna venta cancelable |
| `cotizacion-guardar` (modificado) | Guardar una cotización | guardar-una-cotizacion (principal) | `Cotizacion/Index` | sin cambios en los pasos | `cotizaciones.create` (nuevo) | completo |
| `cotizacion-buscar` | Buscar una cotización | buscar-cotizaciones (principal) | `Cotizacion/Listado` | buscar C, «Ver» M (op), «Más filtros» T, fechas C, filtros rápidos M | — | completo |
| `cotizacion-pasar-a-venta` | Pasar una cotización a venta | cotizacion-a-venta (principal) | `Cotizacion/Listado` | buscar C, «Ver» T, «Pasar a venta» T, qué cambió C, «Pasar a venta» M | `cotizaciones.convert` | sin datos (`falta-elemento`): ninguna cotización vigente |
| `cotizacion-imprimir` | Imprimir una cotización | imprimir-una-cotizacion (principal) | `Cotizacion/Listado` | buscar C, «Ver» T, «Más acciones» T, «Imprimir» M | — | sin datos (`falta-elemento`): ninguna cotización |
| `cotizacion-descargar-pdf` | Descargar una cotización en PDF | imprimir-una-cotizacion (otro) | `Cotizacion/Listado` | buscar C, «Ver» T, «Más acciones» T, «Descargar PDF» M | — | sin datos (`falta-elemento`): ninguna cotización |
| `cotizacion-numerar` | Emitir el presupuesto numerado | imprimir-una-cotizacion (otro) | `Cotizacion/Listado` | buscar C, «Ver» T, «Más acciones» T, «Emitir presupuesto numerado» M | `documentos.generate` | sin datos (`falta-elemento`): ninguna cotización (y hace falta la regla documental del presupuesto) |
| `cotizacion-cancelar` | Cancelar una cotización | cancelar-una-cotizacion (principal) | `Cotizacion/Listado` | buscar C, «Ver» T, «Más acciones» T, «Cancelar cotización» T, motivo C, «Cancelar cotización» M | `cotizaciones.cancel` | sin datos (`falta-elemento`): ninguna cotización emitida |
| `devolucion-registrar` | Devolver productos de una venta | devolver-productos (principal) | `Venta/Index` | buscar C, «Más» T, «Devolver productos» T, qué devuelve C, cómo se resuelve C, por qué C, «Registrar devolución» M | `devoluciones.create` | sin datos (`falta-elemento`): ninguna venta confirmada, facturada o entregada de 30 días o menos |
| `devolucion-nueva` | Empezar una devolución desde Devoluciones | devolver-productos (otro) | `Devolucion/Index` | «Nueva devolución» T, ¿de qué venta es? C, «Buscar la venta» M | `devoluciones.create` | completo |
| `devolucion-aprobar` | Aprobar una devolución | aprobar-completar-devolucion (principal) | `Devolucion/Index` | buscar C, «Ver» T, «Aprobar» M | `devoluciones.approve` | sin datos (`falta-elemento`): ninguna devolución por aprobar |
| `devolucion-completar` | Completar una devolución | aprobar-completar-devolucion (otro) | `Devolucion/Index` | buscar C, «Ver» T, «Completar» T, qué pasa C, «Completar devolución» M | `devoluciones.complete` | sin datos (`falta-elemento`): ninguna devolución aprobada |
| `devolucion-reclamo` | Crear un reclamo al proveedor | aprobar-completar-devolucion (otro) | `Devolucion/Index` | buscar C, «Ver» T, «Más acciones» T (op), «Crear reclamo al proveedor» T, proveedor C, qué se reclama C, «Crear reclamo» M | `rmas.create` | sin datos (`falta-elemento`): ninguna devolución con producto para reclamar |
| `devolucion-vincular-fiscal` | Vincular el comprobante fiscal de una nota de crédito | aprobar-completar-devolucion (otro) | `Devolucion/Index` | buscar C, «Ver» T, «Más acciones» T, «Vincular comprobante fiscal» T, comprobante C, «Vincular comprobante» M | `notascredito.linkfiscal` | sin datos (`falta-elemento`): ninguna devolución con nota de crédito sin comprobante |
| `devolucion-rechazar` | Rechazar una devolución | rechazar-cancelar-devolucion (principal) | `Devolucion/Index` | buscar C, «Ver» T, «Más acciones» T (op), «Rechazar devolución» T, motivo C, «Rechazar devolución» M | `devoluciones.reject` | sin datos (`falta-elemento`): ninguna devolución por aprobar |
| `devolucion-cancelar` | Cancelar una devolución cargada por error | rechazar-cancelar-devolucion (otro) | `Devolucion/Index` | buscar C, «Ver» T, «Más acciones» T, «Cancelar por error de carga» T, motivo C, «Cancelar devolución» M | `devoluciones.reject` | sin datos (`falta-elemento`): ninguna devolución pendiente |
| `devolucion-buscar` | Buscar una devolución | buscar-devoluciones (principal) | `Devolucion/Index` | buscar C, «Ver» M (op), «Más filtros» T, filtros C, filtros rápidos M | — | completo |
| `devolucion-garantias` | Ver las garantías | buscar-devoluciones (otro) | `Devolucion/Index` | «Garantías» T (N), buscar C, filtros rápidos M | — | completo |
| `devolucion-descargar` | Descargar la planilla de devoluciones | buscar-devoluciones (otro) | `Devolucion/Index` | buscar C, «Descargar planilla» M | — | sin datos (`falta-elemento`): ninguna devolución en la lista |
| `notas-credito-consultar` | Ver las notas de crédito de un cliente | notas-de-credito (principal) | `Devolucion/Index` | buscar C, «Ver» T, «Nota de crédito» T, «Ver todas las notas de crédito del cliente» T, «Anteriores» M (op), «Con saldo» M (en `Devolucion/NotasCredito`) | `notascredito.view` | sin datos (`falta-elemento`): ninguna devolución resuelta con nota de crédito |
| `notas-credito-usar` | Pagar una venta con una nota de crédito | notas-de-credito (otro) | `Venta/Index` | buscar C, «Ver» T, «Completar venta» T, «Forma de pago» T, «¿Cómo paga?» C, nota de crédito C, botones M | `ventas.update`, `ventas.editdraft` | sin datos (`falta-elemento`): ninguna venta por confirmar ni nota de crédito |

Total: 37 recorridos nuevos y 2 modificados (`venta-completar` y `cotizacion-guardar` suman `PermisosTarea`). `venta-asistente` no cambia.

## Anclas nuevas

- `Views/Venta/Index_tw.cshtml`: `venta-mas-filtros` y `venta-nueva` (los dos «Nueva venta»).
- `Views/Venta/_VentasResultados.cshtml`: `venta-filtros-rapidos`, `venta-por-autorizar` y `venta-por-entregar`.
- `Views/Venta/_VentaFila.cshtml`: `venta-mas` y `venta-devolver`.
- `Views/Venta/Details_tw.cshtml`:
  - acciones: `venta-imprimir-factura`, `venta-recibir-dolares`, `venta-autorizar`, `venta-rechazar`, `venta-facturar`, `venta-cambiar-envio`, `venta-anular-factura`, `venta-cancelar`, `venta-completar-cobro-dolares` y `venta-mas-acciones`;
  - ventanas: `venta-factura-datos`, `venta-emitir-factura`, `venta-anular-confirmar` y `venta-envio-guardar`.
  - Las acciones del `switch` pasan a una rama por acción, porque Razor escribe `data-*` aunque el valor sea null.
- `Views/Venta/_VentaDecisionModal.cshtml`: `venta-decision-motivo` y `venta-decision-confirmar`. La ventana es la misma para autorizar, rechazar y cancelar.
- `Views/Venta/Confirmacion_tw.cshtml`: `venta-confirmacion-cobro` y `venta-confirmacion-botones`.
- `Views/Cotizacion/_CotizacionesResultados.cshtml`: `cotizacion-filtros-rapidos` y `cotizacion-ver`.
- `Views/Cotizacion/Listado_tw.cshtml`: `cotizacion-mas-filtros`.
- `Views/Cotizacion/Detalles_tw.cshtml`: `cotizacion-mas-acciones`, `cotizacion-imprimir`, `cotizacion-descargar`, `cotizacion-numerar` y `cotizacion-cancelar`.
- `Views/Devolucion/Index.cshtml`: `devolucion-garantias`, `devolucion-mas-filtros`, `devolucion-nueva-boton` y `devolucion-nueva-buscar-venta`.
- `Views/Devolucion/_DevolucionesResultados.cshtml`: `devolucion-filtros-rapidos`, `devolucion-descargar` y `devolucion-ver`.
- `Views/Devolucion/Detalles.cshtml`:
  - acciones: `devolucion-aprobar`, `devolucion-completar`, `devolucion-reclamar`, `devolucion-fiscal`, `devolucion-rechazar`, `devolucion-cancelar` y `devolucion-mas-acciones`;
  - ventanas: `devolucion-completar-efectos`, `devolucion-completar-confirmar`, `devolucion-reclamar-confirmar`, `devolucion-rechazar-confirmar`, `devolucion-cancelar-confirmar` y `devolucion-fiscal-confirmar`;
  - enlace: `devolucion-ver-notas`.
  - `Accion()` pasa a una rama por acción, por el mismo motivo que en la venta.
- `Views/Devolucion/NotasCredito.cshtml`: `devolucion-notas-saldo` y `devolucion-notas-anteriores`.

## Filas de la sección 3, reescritas

### Ventas

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Hacer una venta: «Productos», «Cliente», «Entrega», «Formas de pago» → «Cobrar ahora» o «Completar después» («Guardar y continuar» si no cobrás) | `Venta/Create` (cotizador) | `ventas.create`; el cotizador: `cotizaciones.view`, `create` y `convert`; descuentos: `ventas.discount` | hacer-una-venta | `venta-asistente` (de tarea) | Sí — QA-t4 | E-1; sin los permisos de Cotizaciones se ve el asistente por pasos y el recorrido no aplica; falta `PermisosTarea` (ver «Pendientes») |
| Cobrar en el momento: «Cobrar ahora» → «Revisá antes de cobrar» → «Confirmar y cobrar» | `Venta/Create` | `ventas.confirm` + `cotizaciones.create` y `convert` + turno | hacer-una-venta | `venta-cobrar` (termina en «Cobrar ahora», que guarda la venta) | Sí — runner 1366 | — |
| Abrir la caja desde Ventas cuando no hay turno: «Abrir caja» | aviso de `Venta/Index` → `Caja/Abrir` | `caja.open` | hacer-una-venta | `venta-abrir-caja` | Parcial — sin datos: el administrador ya tiene su turno abierto y no aparece el aviso con «Abrir caja» | — |
| Crear la primera caja desde Ventas: «Crear caja» | aviso de `Venta/Index` → `Caja/Create` | `caja.create` | hacer-una-venta | `venta-crear-caja` | Parcial — sin datos: la base ya tiene cajas y no aparece «Crear caja» | — |
| Completar una venta guardada: filtro «Por confirmar» → «Completar venta» → los cuatro pasos → «Guardar sin confirmar», «Guardar venta», «Guardar cambios» o «Confirmar y cobrar» | `Venta/Edit/{id}` | `ventas.update` o `ventas.editdraft` | completar-una-venta | `venta-completar` (desde `Venta/Index`; ahora con `PermisosTarea`) | Sí — QA-t4 (con datos); en el runner 1366, sin datos: ninguna venta por confirmar | U-05 |
| Confirmar y cobrar una venta guardada: «Confirmar y cobrar» → «Confirmar sin facturar», «Confirmar, cobrar y facturar» o «Confirmar y generar cuotas» | `Venta/Confirmacion/{id}` | `ventas.confirm` + turno; facturar: `ventas.invoice` | confirmar-cobrar-facturar | `venta-confirmar` (desde `Venta/Index`) | Parcial — sin datos: ninguna venta por confirmar | E-2; U-05, U-09; U-R1; `Venta/Confirmacion` sin diálogo propio |
| Facturar después: «Facturar» → «Emitir factura» | `Venta/Details/{id}` | `ventas.invoice` | facturar-una-venta | `venta-facturar` | Parcial — sin datos: ninguna venta cobrada sin factura | — |
| Reimprimir la factura: «Imprimir factura» | `Venta/Details/{id}` | `ventas.view` | facturar-una-venta | `venta-imprimir-factura` | Parcial — sin datos: ninguna venta facturada | — |
| Imprimir el detalle: «Imprimir este detalle» | `Venta/Details/{id}` | `ventas.view` | facturar-una-venta | `venta-imprimir-detalle` | Parcial — sin datos: ninguna venta | — |
| Buscar y filtrar ventas: «Buscar», «Más filtros», Todas / Por autorizar / Por confirmar / Por entregar; en la fila, «Ver» y «Más» | `Venta/Index` | `ventas.view` | buscar-ventas | `venta-buscar` | Sí — runner 1366 | — |
| Autorizar una venta: «Autorizar» | `Venta/Details/{id}` | `ventas.authorize` | autorizar-una-venta | `venta-autorizar` | Parcial — sin datos: ninguna venta por autorizar | — |
| Rechazar una venta: «Rechazar» (definitivo) | `Venta/Details/{id}` | `ventas.reject` | autorizar-una-venta | `venta-rechazar` | Parcial — sin datos: ninguna venta por autorizar | — |
| Vender a crédito personal desde Nueva venta: «Crédito personal» → «Seguir con el crédito» → «Vencimiento de la primera cuota» → «Generar contrato» → «Confirmar venta» | ventana «Venta con crédito personal» | `creditos.configure` + los tres de Cotizaciones; confirmar: `ventas.confirm` | vender-a-credito | `venta-credito` (termina en «Seguir con el crédito») | Sí — runner 1366 | U-11 |
| Elegir las cuotas al completar una venta: «Elegir las cuotas» → «Guardar las cuotas» → «Generar contrato de venta» | paso Forma de pago de `Venta/Edit`, `Credito/ConfigurarVenta` | `creditos.configure` | vender-a-credito | `venta-credito-cuotas` (termina en «Elegir las cuotas», que guarda la venta) | Parcial — sin datos: ninguna venta por confirmar | U-11 |
| Seguir el envío: «Cambiar estado del envío» (Pendiente → Preparando → Despachado → En camino → Entregado; «Entrega fallida», Reprogramado, Cancelado) | `Venta/Details/{id}` | `ventas.update` + turno | seguir-un-envio | `venta-envio` | Parcial — sin datos: ninguna venta por entregar | — |
| Ver las entregas cerradas del mes: filtro «Por entregar» → «Entregas cerradas» | `Venta/Index?vista=PorEntregar` | `ventas.view` | seguir-un-envio | `venta-entregas-cerradas` | Sí — runner 1366 | — |
| Recibir dólares billete de una venta en pesos ya cobrada: «Recibir dólares billete» | `Venta/Details/{id}` → `CajaDolares/Recibir` | `caja.movements` + `caja.dolares` | recibir-dolares-de-una-venta | `venta-recibir-dolares` (termina en el botón, que envía el formulario) | P-cat (el usuario de prueba no tiene `caja.dolares`) | U-R3 |
| Completar un cobro en dólares pendiente: «Completar cobro en dólares», «Se cobró en pesos: descartar» | `Venta/Details/{id}` → `CajaDolares/Recibir` | `caja.movements` + `caja.dolares` | recibir-dolares-de-una-venta | `venta-completar-cobro-dolares` (termina en el botón; «Se cobró en pesos: descartar» está en `CajaDolares/Recibir`) | P-cat (el mismo motivo) | U-R3 |
| Anular la factura de una venta: «Anular factura» | `Venta/Details/{id}` | `ventas.invoice` | anular-o-cancelar-una-venta | `venta-anular-factura` | Parcial — sin datos: ninguna venta facturada | — |
| Cancelar una venta: «Cancelar venta» («Es definitivo»); el stock vuelve | `Venta/Details/{id}` | `ventas.cancel` + turno | anular-o-cancelar-una-venta | `venta-cancelar` | Parcial — sin datos: ninguna venta cancelable | — |

### Cotizaciones

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Guardar una cotización para un cliente: el mismo formulario que Nueva venta → «Guardar cotización» (o «Cobrar ahora») | `Cotizacion/Index` | `cotizaciones.create` | guardar-una-cotizacion | `cotizacion-guardar` (de tarea; ahora con `PermisosTarea`) | Sí — QA-t4 y runner 1366 | U-07 |
| Buscar cotizaciones guardadas: «Buscar», «Más filtros», Todas / Vigentes / Por vencer / Vencidas / Pasadas a venta / Canceladas | `Cotizacion/Listado` | `cotizaciones.view` | buscar-cotizaciones | `cotizacion-buscar` | Sí — runner 1366 | — |
| Pasar una cotización a venta: «Pasar a venta» → «Pasar a venta» | `Cotizacion/Detalles/{id}` | `cotizaciones.convert` | cotizacion-a-venta | `cotizacion-pasar-a-venta` | Parcial — sin datos: ninguna cotización vigente | — |
| Imprimir el presupuesto: «Más acciones» › «Imprimir» | `Cotizacion/Detalles/{id}` | `cotizaciones.view` | imprimir-una-cotizacion | `cotizacion-imprimir` | Parcial — sin datos: ninguna cotización | — |
| Descargar el presupuesto: «Más acciones» › «Descargar PDF» | `Cotizacion/Detalles/{id}` | `cotizaciones.view` | imprimir-una-cotizacion | `cotizacion-descargar-pdf` | Parcial — sin datos: ninguna cotización | — |
| Numerar el presupuesto: «Más acciones» › «Emitir presupuesto numerado» | `Cotizacion/Detalles/{id}` | `documentos.generate` | imprimir-una-cotizacion | `cotizacion-numerar` | Parcial — sin datos: ninguna cotización (y hace falta la regla documental del presupuesto) | — |
| Cancelar una cotización: «Cancelar cotización» | `Cotizacion/Detalles/{id}` | `cotizaciones.cancel` | cancelar-una-cotizacion | `cotizacion-cancelar` | Parcial — sin datos: ninguna cotización emitida | — |

### Devoluciones

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Devolver productos de una venta: «Más» › «Devolver productos» → qué devuelve, cómo se resuelve («Nota de crédito», «Reembolso en efectivo», «Cambio por el mismo producto», «Cambio por otro producto»), motivo → «Registrar devolución» | ventana desde `Venta/Index` o `Venta/Details` | `devoluciones.create` + turno; venta Confirmada, Facturada o Entregada, de 30 días o menos | devolver-productos | `devolucion-registrar` (desde `Venta/Index`) | Parcial — sin datos: ninguna venta confirmada, facturada o entregada de 30 días o menos | U-06, U-08 |
| Empezar una devolución desde Devoluciones: «Nueva devolución» → «Buscar la venta» | `Devolucion/Index` | `devoluciones.create` | devolver-productos | `devolucion-nueva` | Sí — runner 1366 | — |
| Aprobar una devolución: «Aprobar» | `Devolucion/Detalles/{id}` | `devoluciones.approve` | aprobar-completar-devolucion | `devolucion-aprobar` | Parcial — sin datos: ninguna devolución por aprobar | — |
| Completar una devolución: «Completar» → «Completar devolución» (mueve caja y stock) | `Devolucion/Detalles/{id}` | `devoluciones.complete` | aprobar-completar-devolucion | `devolucion-completar` | Parcial — sin datos: ninguna devolución aprobada | — |
| Crear un reclamo al proveedor: «Crear reclamo al proveedor» → «Crear reclamo» | `Devolucion/Detalles/{id}` | `rmas.create` | aprobar-completar-devolucion | `devolucion-reclamo` | Parcial — sin datos: ninguna devolución con producto para reclamar | — |
| Vincular el comprobante fiscal: «Vincular comprobante fiscal» → «Vincular comprobante» | `Devolucion/Detalles/{id}` | `notascredito.linkfiscal` | aprobar-completar-devolucion | `devolucion-vincular-fiscal` | Parcial — sin datos: ninguna devolución con nota de crédito sin comprobante | — |
| Rechazar una devolución: «Rechazar devolución» | `Devolucion/Detalles/{id}` | `devoluciones.reject` | rechazar-cancelar-devolucion | `devolucion-rechazar` | Parcial — sin datos: ninguna devolución por aprobar | U-08 |
| Anular una devolución cargada por error: «Cancelar por error de carga» → «Cancelar devolución» | `Devolucion/Detalles/{id}` | `devoluciones.reject` | rechazar-cancelar-devolucion | `devolucion-cancelar` | Parcial — sin datos: ninguna devolución pendiente | U-08 |
| Buscar devoluciones: «Buscar», «Más filtros», filtros rápidos | `Devolucion/Index` | `devoluciones.view` | buscar-devoluciones | `devolucion-buscar` | Sí — runner 1366 | — |
| Ver las garantías: «Garantías», «Por vencer», «En uso» | `Devolucion/Index?tab=garantias` | `devoluciones.view` | buscar-devoluciones | `devolucion-garantias` | Sí — runner 1366 | — |
| Descargar la planilla: «Descargar planilla» | `Devolucion/Index` | `devoluciones.view` | buscar-devoluciones | `devolucion-descargar` | Parcial — sin datos: ninguna devolución en la lista | — |
| Consultar las notas de crédito de un cliente: «Con saldo», «Anteriores» | `Devolucion/NotasCredito?clienteId=` (desde una devolución) | `notascredito.view` | notas-de-credito | `notas-credito-consultar` (desde `Devolucion/Index`: la pantalla pide el cliente) | Parcial — sin datos: ninguna devolución resuelta con nota de crédito | — |
| Pagar una venta con una nota de crédito: «¿Cómo paga?» › «Nota de crédito» | paso Forma de pago de `Venta/Edit/{id}` | `ventas.update` o `ventas.editdraft` | notas-de-credito | `notas-credito-usar` (desde `Venta/Index`) | Parcial — sin datos: ninguna venta por confirmar ni nota de crédito | — |

### Fila resumen del módulo

| Módulo | Funciones | Con recorrido | Verificadas en el runner | Sin datos | Sin correr |
|---|---|---|---|---|---|
| Ventas (sin la fila de monedas) | 40 | 40 | 9 (y `venta-asistente`, QA-t4) | 28 | 2 (`caja.dolares`) |

## Problemas de uso nuevos

- **U-R1.** `Helpers/VentaAccionesUi.cs:130`. «Confirmar y cobrar» se ofrece solo a quien puede confirmar y no puede editar la venta. Quien edita (el administrador, el gerente) cobra en el último paso de «Completar venta». La misma tarea queda en dos lugares según el rol. `venta-confirmar` lo dice en su paso: «Si en su lugar ves «Completar venta»…».
- **U-R2.** `wwwroot/js/cotizacion-simulador.js:1139` y `:1323`. «Cobrar ahora» guarda la cotización y la convierte antes de abrir «Revisá antes de cobrar». Si el usuario cierra esa ventana, la venta queda guardada sin que se lo hayan dicho. Lo mismo pasa con «Elegir las cuotas»: `wwwroot/js/venta-credito-embebido.js:21` guarda la venta con EditAjax o CreateAjax.
- **U-R3.** `Views/Shared/Components/CajaDolares/Default.cshtml:83`. El enlace a `CajaDolares/Recibir` desde la lista del turno no tiene ancla, y la pantalla responde 400 sin `ventaId` ni `pagoCuotaId`. Un recorrido no puede llegar a «Dólares recibidos» ni a «Se cobró en pesos: descartar»: los dos de dólares terminan en el botón de la venta. Hace falta un ancla en el componente compartido, fuera de este alcance.

## Pendientes para el coordinador

- **`venta-asistente` sin `PermisosTarea`.** El cotizador y sus anclas aparecen solo con `cotizaciones.view`, `create` y `convert` (`Views/Venta/Create_tw.cshtml:8`). Sin esos permisos se ve el asistente por pasos y el recorrido no encuentra sus anclas. No se agregan porque `AyudaCatalogoTests.ElRecorridoDeNuevaVenta_ExigePoderCrearVentas` exige exactamente un recorrido para quien tiene solo `ventas.view` y `ventas.create`. `venta-cobrar` y `venta-credito` sí los piden.
- **Runner: «sin-globo» cuando el primer paso falta.** El aviso «No encuentro…» lleva como título el del recorrido, que es el mismo de la presentación, y el runner espera un título distinto. Si el primer paso falta, el resultado sale `sin-globo` y no `falta-elemento`.
- **Runner: «sin-elemento» cuando falta el primer paso de una página nueva.** Si el primer paso que se muestra en la página nueva falta, Driver.js muestra mientras espera un globo sin elemento, y el runner lo marca `sin-elemento`.
- **Cómo se evitaron los dos casos.** Cada página empieza por un paso que siempre está: el buscador después de un filtro rápido y «Nueva venta» en abrir y crear la caja. Convendría que el runner los distinga.
- **Rama base.** `task/manual-recorridos` avanzó a `2e2282ae` («Harness: el contrato del diálogo con un botón por recorrido»). Esta rama sale de `ad8d064e` y no la incluye.

## Pruebas

- `dotnet build`: correcto (1 advertencia previa en `Views/OrdenCompra/Create_tw.cshtml`).
- Las cuatro clases de Ayuda: 68 de 68.
- Vistas tocadas, HTTP de Ventas, Cotizaciones, Devoluciones y Caja, `PermisosDolaresHttpTests` y `VentaCircuitoPermisosHttpTests`: 943 de 943, después de corregir una.
  - La que falló fue `VentaCircuitoPermisosHttpTests.Confirmacion_VentaEnDolaresDeCobroInmediato_NoOfreceConfirmarSinFacturar`: el texto de `venta-confirmar` nombraba «Confirmar sin facturar» en la pantalla de confirmación. Se reescribió sin nombrarlo.
- Arquitectura, Contract y Convención, con las de Ayuda y las HTTP del listado de ventas: 1142 de 1142, en la última corrida.
- `git diff --check`: limpio.
- Specs que abren estas pantallas (no se corrieron):
  - `e2e/`: `caja-abrir-monto-inicial`, `cotizacion-conversion`, `cotizacion-credito-personal-*`, `cotizacion-mi-venta`, `cotizacion-simulador`, `venta-confirmar-facturar-modal`, `venta-cotizar-step`, `venta-create-nombres-accesibles`, `venta-descuento-permiso`, `venta-edit-confirmar-post-blocker`, `venta-excepcion-documental-reload` y `venta-functional-audit`;
  - `e2e-js/`: `cotizacion-residual`, `cotizacion-t3`, `devolucion-cambio`, `devolucion-envios` y `venta-t3`.

## Lo que no se pudo comprobar

- Los pasos en una venta, una cotización o una devolución concretas: la base sintética no tiene ninguna, y la consigna prohíbe crear datos por la interfaz. Están escritos sobre el código: la vista, `VentaAccionesUi` y el `Accion()` de la devolución.
- Los dos recorridos de dólares billete: el usuario de prueba no tiene `caja.dolares`.
- Abrir y crear la caja desde Ventas: el administrador ya tiene su turno abierto y la base ya tiene cajas, así que el aviso no aparece.
