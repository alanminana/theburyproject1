# Recorridos de Cajas, Proveedores y compras, y Reportes: notas del ejecutor

Tanda `task/manual-recorridos`, rama `task/rec-proveedores` (desde `09431139`). Decisión del propietario del 2026-12-30: cada función del manual tiene su recorrido. Alcance: las secciones «5. Cajas», «8. Proveedores» y «9. Reportes» de `cobertura.md`, salvo la fila de planillas de Proveedores.

Los recorridos están en `Helpers/Ayuda/Modulos/AyudaCaja.cs`, `AyudaProveedores.cs` y `AyudaReportes.cs`. Las vistas solo suman `data-ayuda-ancla`, y en seis lugares una rama `if` con el mismo marcado (ver «Ramas de Razor»). El único JS tocado es `wwwroot/js/caja-index.js`: Esc no cierra el panel lateral de la caja durante un recorrido.

Son 65 recorridos: 57 nuevos y 8 que ya estaban. De los que ya estaban se modificaron 6, que ahora tienen `PermisosTarea`: `caja-abrir`, `caja-registrar-movimiento`, `caja-cerrar`, `orden-de-compra`, `recibir-mercaderia` y `proveedores-registrar-pago`. `caja-seguir-turno` y `proveedores-cargar` siguen como estaban.

Resultado del runner a 1366: base sintética `TheBury_recproveedores_Preview`, usuario `administrador`, puerto 5364, con `AyudaCapturasE2ESeedRunner.Sembrar`. Hubo tres corridas sobre commits intermedios de esta rama, que el commit final reúne:

- la primera, con los 60 recorridos que se le ofrecen al administrador;
- la segunda, con los 25 que cambiaron después;
- la tercera, con los 3 que todavía fallaban.

El código del commit final es el de la tercera corrida, más estas notas. Ningún recorrido cambió después de su última corrida.

La base tiene dos cajas, las dos con el turno abierto. También tiene una orden «Enviada» y una «Borrador», ningún comprobante, pago, anticipo ni nota de crédito de proveedor, ningún origen de fondos y ningún cierre de caja, y el criterio de diferencias de cambio está apagado. Por eso los recorridos que necesitan esos datos terminan en «No encuentro…» (`falta-elemento`). Figuran como «sin datos», con el dato que falta.

| Runner 1366 | Recorridos |
|---|---|
| completo | 34 |
| sin datos | 24 |
| error del runner (`sin-globo`, ver «Pendientes») | 2: con la copia corregida del runner, 1 completo y 1 sin datos |
| no se le ofrecen al administrador (sin `caja.dolares`) | 5 |

## Recorridos

Acciones: T = Tocar, C = Completar, M = Mirar. (N) = Navega, (op) = Opcional. Los pasos se listan por su título.

### Cajas

| Clave | Título | Guía | Inicio | Pasos | `PermisosTarea` | Runner 1366 |
|---|---|---|---|---|---|---|
| `caja-abrir` (modificado) | Abrir la caja | caja-abrir (principal) | `Caja/Index` | «Elegí la caja» T, «La caja» C, «El último cierre» M (op), «Fondo inicial» C, «Dólares billete» C (op), «Observaciones» C, «Abrir» M | `caja.open` | sin datos: las dos cajas de la base tienen el turno abierto, ninguna muestra «Abrir» |
| `caja-registrar-movimiento` (modificado) | Registrar un ingreso o un egreso | caja-registrar-movimiento (principal) | `Caja/Index` | «Abrí el movimiento» T, «Ingreso o egreso» C, «Concepto» C, «Monto» C, «Comprobante» C, «Descripción» C, «Registrar» M | `caja.movements` | completo |
| `caja-seguir-turno` (sin cambios) | Seguir el turno | caja-seguir-turno (principal) | `Caja/Index` | «Abrí el turno» T, «Los números del turno» M, «Dólares billete» M (op), «Las pestañas» M, «Imprimir y cerrar» M | — | completo |
| `caja-cerrar` (modificado) | Cerrar la caja | caja-cerrar (principal) | `Caja/Index` | «Empezá el cierre» T, «Lo que contaste» C, «Contar billete por billete» C, «La diferencia» M, «Dólares billete» M, «Notas» C, «Cerrar» M | `caja.close` | completo |
| `caja-turno-vencido` | Cerrar un turno vencido | caja-turno-vencido (principal) | `Caja/Index` | «Los turnos vencidos» T, «La caja vencida» M, «Empezá el cierre» T, «Lo que hay hoy» C, «Cerrar» M | `caja.close` | sin datos: ningún turno vencido |
| `caja-dolares-movimiento` | Registrar un movimiento en dólares | caja-dolares-billete (principal) | `Caja/Index` | «Abrí el turno» T, «Dólares billete» T, «Ingreso o egreso» C, «Concepto e importe» C, «Descripción» C, «Registrar» M | `caja.movements`, `caja.dolares` | no probado: permiso (el administrador no tiene `caja.dolares`) |
| `caja-dolares-trasladar` | Trasladar dólares a otra caja | caja-dolares-billete (otro) | `Caja/Index` | «Abrí el turno» T, «Dólares billete» T, «Adónde y cuánto» C, «Motivo» C, «Enviar» M | `caja.movements`, `caja.dolares` | no probado: permiso (el administrador no tiene `caja.dolares`) |
| `caja-dolares-recibir-traslado` | Recibir dólares de otra caja | caja-dolares-billete (otro) | `Caja/Index` | «Abrí el turno» T, «Dólares en tránsito» M, «Recibir» M | `caja.movements`, `caja.dolares` | no probado: permiso (el administrador no tiene `caja.dolares`) |
| `caja-dolares-anular-traslado` | Anular un traslado de dólares | caja-dolares-billete (otro) | `Caja/Index` | «Abrí el turno» T, «El motivo» C, «Anular» M | `caja.movements`, `caja.dolares` | no probado: permiso (el administrador no tiene `caja.dolares`) |
| `caja-dolares-recibir-cobro` | Completar un cobro en dólares | caja-dolares-billete (otro) | `Caja/Index` | «Abrí el turno» T, «Cobros sin completar» T, «Lo que te dieron» C, «Recibir» M | `caja.movements`, `caja.dolares` | no probado: permiso (el administrador no tiene `caja.dolares`) |
| `caja-dolares-descartar` | Descartar un cobro en dólares | caja-dolares-billete (otro) | `Caja/Index` | «Abrí el turno» T, «El motivo» C, «Descartar» M | `caja.movements` | sin datos: ningún cobro en dólares pendiente |
| `caja-crear` | Crear una caja | caja-administrar (principal) | `Caja/Index` | «Nueva caja» T, «Código y nombre» C, «Caja activa» C, «Crear» M | `caja.create`, `caja.update` | completo |
| `caja-editar` | Elegir quién usa una caja | caja-administrar (otro) | `Caja/Index` | «Editar la caja» T, «Usuarios habilitados» C, «Los datos» C, «Guardar» M | `caja.update` | sin datos: ninguna caja cerrada (con el turno abierto el lápiz está apagado y sin ancla) |
| `caja-archivar` | Archivar una caja | caja-administrar (otro) | `Caja/Index` | «Editar la caja» T, «Caja activa» C, «Guardar» M | `caja.update` | sin datos: ninguna caja cerrada |
| `caja-reactivar` | Reactivar una caja archivada | caja-administrar (otro) | `Caja/Index` | «Archivadas» T, «Reactivar» T, «Caja activa» C, «Guardar» M | `caja.update` | sin datos: ninguna caja archivada (sin archivadas no aparece «Archivadas») |
| `caja-eliminar` | Eliminar una caja | caja-administrar (otro) | `Caja/Index` | «Elegí la caja» C, «Eliminar» M | `caja.delete`, `caja.update` | sin datos: ninguna caja cerrada (el tacho no se dibuja con el turno abierto) |
| `caja-historial` | Ver un cierre anterior | caja-historial-cheques (principal) | `Caja/Index` | «Historial de cierres» T, «Los totales» M, «Filtros» T, «Caja y fechas» C, «Ver detalle» T, «El cierre» M | — | sin datos: ningún cierre en el historial (llega hasta «Caja y fechas», 4 de 6) |
| `caja-cheques` | Ver los cheques recibidos | caja-historial-cheques (otro) | `Caja/Index` | «Cheques recibidos» T, «Los totales» M, «La lista» M | — | completo |

### Proveedores, Órdenes de compra, Cuentas por pagar y Tesorería

| Clave | Título | Guía | Inicio | Pasos | `PermisosTarea` | Runner 1366 |
|---|---|---|---|---|---|---|
| `proveedores-cargar` (sin cambios) | Cargar un proveedor | cargar-un-proveedor (principal) | `Proveedor/Index` | «Nuevo proveedor» T, «Los datos principales» C, «Lo demás, si querés» M, «Guardar» M | `proveedores.create` | completo |
| `orden-de-compra` (modificado) | Hacer una orden de compra | orden-de-compra (principal) | `OrdenCompra/Index` | «Nueva orden» T, «Proveedor y fechas» C, «¿Ya se la mandaste?» C, «Productos» C, «Total y descuento» C, «Guardar» M | `ordenescompra.create` | completo |
| `recibir-mercaderia` (modificado) | Recibir la mercadería de una orden | recibir-mercaderia (principal) | `OrdenCompra/Index` | «Buscá la orden» C, «Recibir mercadería» T, «Abrí la recepción» T (op), «Lo que llegó» C, «Si llegó todo» C, «Lo que recibís» M, «Confirmar» M | `ordenescompra.receive` | sin datos: ninguna orden Confirmada o En tránsito (la base tiene una Enviada y un Borrador) |
| `proveedores-registrar-pago` (modificado) | Registrar un pago a un proveedor | proveedores-registrar-pago (principal) | `CuentaPorPagar/Index` | «Buscá la factura» C, «Pagar» T, «Qué facturas pagás» C, «Medio» C, «Origen de los fondos» C, «Fecha y referencia» C, «Registrar» M | `cuentasporpagar.pay` | sin datos: ninguna factura con saldo |
| `proveedores-buscar` | Buscar un proveedor y ver su ficha | cargar-un-proveedor (otro) | `Proveedor/Index` | «Buscá el proveedor» C, «Activos e inactivos» M, «Abrí su ficha» T, «La ficha» M | — | completo |
| `proveedores-editar` | Cambiar los datos de un proveedor | cargar-un-proveedor (otro) | `Proveedor/Index` | «Buscá el proveedor» C, «Más» T, «Editar proveedor» T, «Los datos» C, «Guardar» M | `proveedores.update` | completo |
| `proveedores-desactivar` | Desactivar un proveedor | cargar-un-proveedor (otro) | `Proveedor/Index` | «Buscá el proveedor» C, «Más» T, «Editar proveedor» T, «Proveedor activo» C, «Guardar» M | `proveedores.update` | completo |
| `proveedores-eliminar` | Eliminar un proveedor | cargar-un-proveedor (otro) | `Proveedor/Index` | «Buscá el proveedor» C, «Más» T, «Eliminar proveedor» M | `proveedores.delete` | completo |
| `compras-seguir` | Buscar una orden y ver su estado | orden-de-compra (otro) | `OrdenCompra/Index` | «Buscá la orden» C, «Por estado» T (N), «Abrí la orden» T, «Su estado» M | — | completo |
| `compras-avanzar-estado` | Marcar una orden como enviada | orden-de-compra (otro) | `OrdenCompra/Index` | «Por enviar» T (N), «El paso siguiente» M | `ordenescompra.update` | completo |
| `compras-editar` | Editar una orden de compra | orden-de-compra (otro) | `OrdenCompra/Index` | «Por enviar» T (N), «Más» T, «Editar» T, «Productos» C, «Guardar» M | `ordenescompra.update` | completo |
| `compras-cancelar` | Cancelar una orden de compra | orden-de-compra (otro) | `OrdenCompra/Index` | «Buscá la orden» C, «Más» T, «Cancelar orden» M | `ordenescompra.cancel` | completo |
| `compras-eliminar` | Eliminar una orden en borrador | orden-de-compra (otro) | `OrdenCompra/Index` | «Por enviar» T (N), «Más» T, «Eliminar» T, «Qué se elimina» M, «Eliminar» M | `ordenescompra.cancel` | completo |
| `proveedores-registrar-comprobante` | Registrar una factura del proveedor | proveedores-registrar-comprobante (principal) | `Proveedor/Index` | «Buscá el proveedor» C, «Abrí su ficha» T, «Más acciones» T, «Nuevo comprobante» T, «El comprobante» C, «Importes» C, «Registrar» M | `cuentasporpagar.view`, `cuentasporpagar.createinvoice` | **error del runner** (`sin-globo` en «Más acciones», ver «Pendientes»); con la copia corregida del runner: completo |
| `proveedores-registrar-anticipo` | Registrar un anticipo a un proveedor | proveedores-anticipos-notas-credito (principal) | `Proveedor/Index` | «Buscá el proveedor» C, «Abrí su ficha» T, «Más acciones» T, «Registrar anticipo» T, «Cuánto le adelantás» C, «Cómo pagás» C, «Registrar» M | `cuentasporpagar.view`, `cuentasporpagar.pay` | **error del runner** (`sin-globo` en «Más acciones», ver «Pendientes»); con la copia corregida: sin datos, ningún origen de fondos (la pantalla muestra el aviso vacío) |
| `proveedores-aplicar-anticipo` | Aplicar un anticipo a facturas | proveedores-anticipos-notas-credito (otro) | `Proveedor/Index` | «Buscá el proveedor» C, «Abrí su ficha» T, «Su cuenta corriente» T, «El anticipo» T, «Aplicar a facturas» T, «A qué facturas» C, «Aplicar» M | `cuentasporpagar.view`, `cuentasporpagar.pay` | sin datos: ningún anticipo (llega a la cuenta corriente, 3 de 7) |
| `proveedores-aplicar-nota-credito` | Aplicar una nota de crédito a facturas | proveedores-anticipos-notas-credito (otro) | `CuentaPorPagar/Index` | «Buscá la nota de crédito» C, «Abrí la nota de crédito» T, «Aplicar a facturas» T, «A qué facturas» C, «Aplicar» M | `cuentasporpagar.pay` | sin datos: ninguna nota de crédito |
| `proveedores-anular-comprobante` | Anular un comprobante | proveedores-anular (principal) | `CuentaPorPagar/Index` | «Buscá el comprobante» C, «Abrí el comprobante» T, «Anular» T, «El motivo» C, «Confirmar» M | `cuentasporpagar.cancel` | sin datos: ningún comprobante |
| `proveedores-anular-pago` | Anular un pago a un proveedor | proveedores-anular (otro) | `Proveedor/Index` | «Buscá el proveedor» C, «Abrí su ficha» T, «Su cuenta corriente» T, «El pago» T, «Anular» T, «El motivo» C, «Confirmar» M | `cuentasporpagar.view`, `cuentasporpagar.cancel` | sin datos: ningún pago (llega a la cuenta corriente, 3 de 7) |
| `proveedores-anular-anticipo` | Anular un anticipo | proveedores-anular (otro) | `Proveedor/Index` | «Buscá el proveedor» C, «Abrí su ficha» T, «Su cuenta corriente» T, «El anticipo» T, «Anular» T, «El motivo» C, «Confirmar» M | `cuentasporpagar.view`, `cuentasporpagar.cancel` | sin datos: ningún anticipo (llega a la cuenta corriente, 3 de 7) |
| `proveedores-anular-aplicacion` | Anular la aplicación de un anticipo | proveedores-anular (otro) | `Proveedor/Index` | «Buscá el proveedor» C, «Abrí su ficha» T, «Su cuenta corriente» T, «El anticipo» T, «La aplicación» T, «El motivo» C, «Confirmar» M | `cuentasporpagar.view`, `cuentasporpagar.cancel` | sin datos: ningún anticipo (llega a la cuenta corriente, 3 de 7) |
| `proveedores-anular-aplicacion-nc` | Anular la aplicación de una nota de crédito | proveedores-anular (otro) | `CuentaPorPagar/Index` | «Buscá la nota de crédito» C, «Abrí la nota de crédito» T, «La aplicación» T, «El motivo» C, «Confirmar» M | `cuentasporpagar.cancel` | sin datos: ninguna nota de crédito |
| `proveedores-deuda` | Ver lo que le debés a los proveedores | proveedores-cuenta-corriente (principal) | `CuentaPorPagar/Index` | «Saldo pendiente» M, «Vencidos» T (N), «Más filtros» T, «Proveedor, tipo y fechas» C | — | completo |
| `proveedores-cuenta-corriente` | Ver la cuenta corriente de un proveedor | proveedores-cuenta-corriente (otro) | `Proveedor/Index` | «Buscá el proveedor» C, «Abrí su ficha» T, «Su cuenta corriente» T, «Saldos» M, «Movimientos» M | `cuentasporpagar.view` | completo |
| `proveedores-antiguedad` | Ver la antigüedad de la deuda | proveedores-cuenta-corriente (otro) | `CuentaPorPagar/Index` | «Antigüedad de deuda» T, «Un proveedor» C, «Por antigüedad» M | — | completo |
| `tesoreria-consultar` | Ver cuánto salió de cada origen | proveedores-tesoreria (principal) | `Tesoreria/Index` | «Cuánto salió» M, «El período» T (N), «Otro período» C | — | completo |
| `tesoreria-nuevo-origen` | Cargar un origen de fondos | proveedores-origenes-fondos (principal) | `Tesoreria/Index` | «Nuevo origen» T, «Los datos» C, «Guardar» M | `tesoreria.configure` | completo |
| `tesoreria-editar-origen` | Cambiar un origen de fondos | proveedores-origenes-fondos (otro) | `Tesoreria/Index` | «Orígenes de fondos» C, «Editar» T, «Los datos» C, «Guardar» M | `tesoreria.configure` | sin datos: ningún origen de fondos |
| `tesoreria-desactivar-origen` | Desactivar un origen de fondos | proveedores-origenes-fondos (otro) | `Tesoreria/Index` | «Orígenes de fondos» C, «Editar» T, «Activo» C, «Guardar» M | `tesoreria.configure` | sin datos: ningún origen de fondos |
| `tesoreria-eliminar-origen` | Eliminar un origen de fondos | proveedores-origenes-fondos (otro) | `Tesoreria/Index` | «Orígenes de fondos» C, «Eliminar» M | `tesoreria.configure` | sin datos: ningún origen de fondos |

### Reportes

| Clave | Título | Guía | Inicio | Pasos | `PermisosTarea` | Runner 1366 |
|---|---|---|---|---|---|---|
| `reportes-ventas` | Sacar el reporte de ventas | reportes-ventas (principal) | `Reporte/Ventas` | «El período» C, «Los filtros» C, «Generar» M | — | completo |
| `reportes-ventas-exportar` | Exportar el reporte de ventas | reportes-ventas (otro) | `Reporte/Ventas` | «El período» C, «Generar y exportar» M | `reportes.export` | completo |
| `reportes-margenes` | Ver los márgenes de los productos | reportes-margenes-iva-comisiones-morosidad (principal) | `Reporte/Margenes` | «Categoría y marca» C, «Filtrar» M | — | completo |
| `reportes-margenes-exportar` | Exportar los márgenes a Excel | reportes-margenes-iva-comisiones-morosidad (otro) | `Reporte/Margenes` | «Categoría y marca» C, «Exportar» M | `reportes.export` | completo |
| `reportes-umbrales` | Cambiar los umbrales de margen | reportes-margenes-iva-comisiones-morosidad (otro) | `Reporte/Margenes` | «Umbrales» T, «Margen bajo y alto» M | `configuracion.view` | completo |
| `reportes-iva` | Ver el IVA de compras y ventas | reportes-margenes-iva-comisiones-morosidad (otro) | `Reporte/Iva` | «El período» C, «Operación y alícuota» C, «Filtrar» M | — | completo |
| `reportes-comisiones` | Ver las comisiones de los vendedores | reportes-margenes-iva-comisiones-morosidad (otro) | `Reporte/ComisionesVendedores` | «El período» C, «Vendedor y venta» C, «Filtrar» M | — | completo |
| `reportes-morosidad` | Ver la morosidad | reportes-margenes-iva-comisiones-morosidad (otro) | `Reporte/Index` | «Morosidad» T, «Los totales» M, «Antigüedad» M | — | completo |
| `reportes-morosidad-exportar` | Exportar la morosidad | reportes-margenes-iva-comisiones-morosidad (otro) | `Reporte/Index` | «Morosidad» T, «Excel o PDF» M | `reportes.export` | completo |
| `reportes-movimientos` | Ver los movimientos valorizados | reportes-movimientos-valorizados (principal) | `Reporte/MovimientosValorizados` | «El período» C, «Los filtros» C, «Generar» M | — | completo |
| `reportes-movimientos-exportar` | Exportar los movimientos valorizados | reportes-movimientos-valorizados (otro) | `Reporte/MovimientosValorizados` | «El período» C, «Generar y exportar» M | `reportes.export` | completo |
| `reportes-valoracion` | Consultar la valoración de stock | reportes-valoracion-stock (principal) | `ValoracionStock/Index` | «Cuánto vale» M, «Los filtros» C, «Buscar» M | — | completo |
| `reportes-valoracion-exportar` | Exportar la valoración de stock | reportes-valoracion-stock (otro) | `ValoracionStock/Index` | «Qué exportás» C, «Exportar» M | — | completo |
| `reportes-diferencias` | Revisar las diferencias de cambio | reportes-diferencias-cambio (principal) | `Reporte/Index` | «Diferencias de cambio» T, «Período y crédito» C, «Los totales» M | — | sin datos: el criterio de diferencias de cambio no está habilitado y la tarjeta no aparece |
| `reportes-diferencias-exportar` | Exportar las diferencias de cambio | reportes-diferencias-cambio (otro) | `Reporte/Index` | «Diferencias de cambio» T, «Exportar CSV» C | `reportes.export` | sin datos: criterio no habilitado (no aparece la tarjeta) |
| `reportes-diferencias-vincular` | Vincular un comprobante a una diferencia | reportes-diferencias-cambio (otro) | `Reporte/Index` | «Diferencias de cambio» T, «Vincular comprobante» T, «El comprobante» C | `creditos.configure` | sin datos: criterio no habilitado (no aparece la tarjeta) |
| `reportes-diferencias-quitar` | Quitar un comprobante vinculado | reportes-diferencias-cambio (otro) | `Reporte/Index` | «Diferencias de cambio» T, «Quitar» T, «El motivo» C | `creditos.configure` | sin datos: criterio no habilitado (no aparece la tarjeta) |

## Anclas nuevas

- `Views/Caja/Index_tw.cshtml`:
  - `caja-historial`, `caja-ver-vencidos`, `caja-vencida` y `caja-cerrar-vencida`;
  - `caja-tus-cajas`, `caja-editar` (el lápiz habilitado, en la tabla y en la tarjeta del teléfono), `caja-eliminar` (el tacho) y `caja-reactivar`.
- `Views/Caja/_CreateModal_tw.cshtml` y `_EditModal_tw.cshtml`: `caja-form-datos`, `caja-form-activa` y `caja-form-guardar`. La edición suma `caja-form-usuarios`.
- `Views/Caja/Historial_tw.cshtml`: `caja-historial-totales` y `caja-historial-ver`, en la fila y en la tarjeta.
- `Views/Caja/Cheques_tw.cshtml`: `caja-cheques-totales` y `caja-cheques-lista`.
- `Views/CajaDolares/`:
  - `RegistrarMovimiento_tw`: `caja-dolares-tipo`, `-importe`, `-descripcion` y `-registrar`;
  - `Trasladar_tw`: `caja-dolares-destino`, `-motivo` y `-enviar`;
  - `Recibir_tw`: `caja-dolares-recibidos` y `-recibir`.
- `Views/Proveedor/`:
  - `_ProveedoresResultados`: `proveedores-estados`, `proveedores-ver`, `proveedores-mas`, `proveedores-editar` y `proveedores-eliminar`;
  - `_ProveedorFormFields`: `proveedores-activo`;
  - `_ProveedorModales`: `proveedores-guardar-editar`;
  - `Details_tw`: `proveedores-ficha-resumen` y `proveedores-ver-cuenta`.
- `Views/OrdenCompra/`:
  - `_OrdenesResultados`: `compras-por-enviar` y `compras-esperando`, en esos dos filtros rápidos;
  - `_OrdenCompraFila`: `compras-numero`, `compras-avanzar` (en el botón: el formulario de la fila tiene `display: contents` y no ocupa lugar), `compras-mas`, `compras-editar`, `compras-cancelar` y `compras-eliminar`;
  - `Delete_tw`: `compras-eliminar-acciones`;
  - `Details_tw`: `compras-estado`.
- `Views/CuentaPorPagar/`:
  - `Index_tw`: `proveedores-antiguedad`, `proveedores-cuentas-vencidos` (filtro rápido), `proveedores-cuentas-mas-filtros`, `proveedores-cuentas-nc` (número de una nota de crédito) y `proveedores-cuentas-numero` (número de los demás);
  - `Crear_tw`: `proveedores-comprobante-datos`, `-importes` y `-registrar`;
  - `Anticipar_tw`: `proveedores-anticipo-cuanto`, `-como` y `-registrar`;
  - `EstadoCuenta_tw`: `proveedores-ec-saldos`, `-movimientos`, `-pago` y `-anticipo`;
  - `Pago_tw`: `proveedores-pago-anular`;
  - `Anticipo_tw`: `proveedores-anticipo-anular`, `proveedores-anticipo-aplicar` y `proveedores-aplicacion-anular`;
  - `Detalle_tw`: `proveedores-nc-aplicar`, `proveedores-aplicacion-anular` y `proveedores-comprobante-anular`;
  - `_CxpAnular`: `proveedores-anular-motivo` y `proveedores-anular-confirmar`;
  - `_CxpImputacion`: `proveedores-imputar-facturas`;
  - `AplicarAnticipo_tw`: `proveedores-aplicar-confirmar`;
  - `ImputarNotaCredito_tw`: `proveedores-nc-confirmar`;
  - `Antiguedad_tw`: `proveedores-antiguedad-filtro` y `-tabla`.
- `Views/Tesoreria/`:
  - `Index_tw`: `tesoreria-egresos`, `tesoreria-mes-pasado`, `tesoreria-otro-periodo`, `tesoreria-nuevo`, `tesoreria-editar`, `tesoreria-eliminar` y `tesoreria-catalogo`;
  - `Form_tw`: `tesoreria-datos`, `tesoreria-activo` y `tesoreria-guardar`.
- `Views/Reporte/`:
  - `Index_tw`: `reportes-tarjeta-morosidad` y `reportes-tarjeta-diferencias`;
  - `Ventas_tw`, `Iva_tw`, `ComisionesVendedores_tw` y `MovimientosValorizados_tw`: `reportes-periodo`, `reportes-filtros` y `reportes-generar`, más `reportes-exportar` en Ventas y Movimientos;
  - `Margenes_tw`: `reportes-exportar`, `reportes-umbrales`, `reportes-filtros` y `reportes-generar`;
  - `Morosidad_tw`: `reportes-exportar`, `reportes-morosidad-totales` y `reportes-morosidad-antiguedad`.
- `Views/ValoracionStock/Index_tw.cshtml`: `reportes-valoracion-resumen`, `reportes-filtros`, `reportes-generar` y `reportes-exportar`.
- `Views/DiferenciasCambio/Index_tw.cshtml`: `reportes-filtros`, `reportes-diferencias-totales`, `reportes-diferencias-vincular`, `-vincular-datos`, `-quitar` y `-quitar-motivo`.

### Ramas de Razor (mismo marcado)

Un ancla que va en un solo elemento de un `foreach` o de una condición necesita su propia rama:

- `Caja/Index_tw`: «Cerrar caja» se separó en `puedeCerrar && esVencida` (`caja-cerrar-vencida`) y `puedeCerrar` (`caja-cerrar`). Por eso `caja-cerrar` ya no señala la tarjeta de un turno vencido, que tiene su propio recorrido.
- `CuentaPorPagar/Index_tw`:
  - el número del comprobante, en `NotaCredito` (`proveedores-cuentas-nc`) y los demás (`proveedores-cuentas-numero`): `proveedores-cuentas-numero` no señala una nota de crédito;
  - el filtro rápido «Vencidos».
- `OrdenCompra/_OrdenesResultados`: los filtros rápidos «Por enviar» y «Esperando mercadería».
- `Reporte/Index_tw`: las tarjetas de Morosidad y de Diferencias de cambio.

Sin las anclas, el diff de esas vistas es vacío salvo esas ramas.

## Filas de las secciones 5, 8 y 9, reescritas

Una fila por función. «runner 1366» es la corrida de esta tanda. La fila de planillas de Proveedores («Importar o exportar proveedores con planilla») queda como está, después de «Eliminar un proveedor».

### 5. Cajas

Encabezado: «8 guías y 18 recorridos de tarea, que empiezan en `Caja/Index` porque las demás páginas necesitan saber de qué caja o turno se trata».

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Abrir una caja: «Abrir» en «Tus cajas» → «Caja a abrir», «Fondo inicial» (con atajos), «Fondo en dólares billete», «Observaciones» → «Abrir caja» | `Caja/Abrir` | `caja.open`; dólares: `caja.dolares` | caja-abrir | `caja-abrir` (`PermisosTarea`: `caja.open`) | Sí — QA-t3; runner 1366: sin datos (las dos cajas tienen el turno abierto) | — |
| Registrar un ingreso o un egreso: «Movimiento» o «Nuevo movimiento» → Ingreso / Egreso, «Concepto», «Monto», «Referencia», «Descripción» → «Registrar ingreso» / «Registrar egreso» | `Caja/RegistrarMovimiento` | `caja.movements` + turno | caja-registrar-movimiento | `caja-registrar-movimiento` (`PermisosTarea`: `caja.movements`) | Sí — QA-t3 y runner 1366 | — |
| Seguir el turno: «Ver turno» → Resumen · Ventas · Movimientos · Conciliación · Auditoría; «Imprimir» | `Caja/DetallesApertura/{id}` | `caja.view` | caja-seguir-turno | `caja-seguir-turno` | Sí — QA-t3 y runner 1366 | — |
| Cerrar la caja con arqueo: «Cerrar caja» → «Efectivo real contado» o «Contar por denominación», «Justificación», dólares billete → «Cerrar caja» | `Caja/Cerrar` | `caja.close` | caja-cerrar | `caja-cerrar` (`PermisosTarea`: `caja.close`; ya no señala una tarjeta vencida) | Sí — QA-t3 y runner 1366 | — |
| Cerrar un turno vencido: «Ver turnos vencidos» → «Cerrar caja» en la tarjeta vencida → el cierre | aviso de `Caja/Index`, `Caja/Cerrar` | `caja.close` | caja-turno-vencido | `caja-turno-vencido` | Parcial — runner 1366, sin datos: ningún turno vencido | Probar con un turno vencido |
| Registrar un movimiento en dólares: «Ver turno» → «Movimiento en dólares» → «Ingreso» / «Egreso», «Concepto», «Importe», «Descripción» → «Registrar» | `CajaDolares/RegistrarMovimiento` (desde el turno) | `caja.movements` + `caja.dolares` + turno | caja-dolares-billete | `caja-dolares-movimiento` | No — el usuario de prueba no tiene `caja.dolares` | Probar con `caja.dolares`; ancla en el componente (ver «Pendientes») |
| Trasladar dólares a otra caja: «Trasladar a otra caja» → «Caja destino», importe, «Motivo» → «Enviar traslado» | `CajaDolares/Trasladar` (desde el turno) | `caja.movements` + `caja.dolares` + turno | caja-dolares-billete | `caja-dolares-trasladar` | No — sin `caja.dolares` | Ídem |
| Recibir dólares de otra caja: «Recibir» en el traslado en tránsito | bloque «Dólares billete» del turno | `caja.movements` + `caja.dolares` + turno | caja-dolares-billete | `caja-dolares-recibir-traslado` (termina en «Recibir») | No — sin `caja.dolares` | Ídem |
| Anular un traslado enviado: «Motivo para anular» → «Anular y reintegrar» | bloque «Dólares billete» del turno | `caja.movements` + `caja.dolares` + turno | caja-dolares-billete | `caja-dolares-anular-traslado` (termina en «Anular y reintegrar») | No — sin `caja.dolares` | Ídem |
| Completar un cobro en dólares pendiente: la operación pendiente → «Dólares recibidos» → «Recibir dólares» | `CajaDolares/Recibir` (desde el turno) | `caja.movements` + `caja.dolares` + turno | caja-dolares-billete | `caja-dolares-recibir-cobro` | No — sin `caja.dolares` | Ídem |
| Descartar un cobro en dólares cobrado en pesos: «Motivo del descarte» → «Se cobró en pesos: descartar» | bloque «Dólares billete» del turno | `caja.movements` + turno | caja-dolares-billete | `caja-dolares-descartar` (termina en el botón) | Parcial — runner 1366, sin datos: ningún cobro en dólares pendiente | — |
| Crear una caja: «Nueva caja» («Crear primera caja» si no hay) → «Código», «Nombre», «Caja activa» → «Crear caja» | «Tus cajas» en `Caja/Index` (panel lateral) | `caja.create` (el botón, a quien administra cajas) | caja-administrar | `caja-crear` (`PermisosTarea`: `caja.create`, `caja.update`) | Sí — runner 1366 | — (U-14, U-15, aparte) |
| Elegir quién usa una caja: el lápiz → «Usuarios habilitados» → «Guardar cambios» | panel lateral de `Caja/Index` | `caja.update` | caja-administrar | `caja-editar` | Parcial — runner 1366, sin datos: ninguna caja cerrada (con turno abierto el lápiz está apagado) | — |
| Archivar una caja: el lápiz → apagar «Caja activa» → «Guardar cambios» | panel lateral de `Caja/Index` | `caja.update` | caja-administrar | `caja-archivar` | Parcial — runner 1366, sin datos: ninguna caja cerrada | — |
| Reactivar una caja archivada: «Archivadas» → «Reactivar» → «Caja activa» → «Guardar cambios» | panel lateral de `Caja/Index` | `caja.update` | caja-administrar | `caja-reactivar` | Parcial — runner 1366, sin datos: ninguna caja archivada | — |
| Eliminar una caja: el tacho → confirmar («Eliminar permanentemente» en «Archivadas») | «Tus cajas» en `Caja/Index` | `caja.delete` (el botón, a quien administra cajas) | caja-administrar | `caja-eliminar` (`PermisosTarea`: `caja.delete`, `caja.update`; termina en el tacho) | Parcial — runner 1366, sin datos: ninguna caja cerrada | — |
| Ver un cierre anterior: «Historial de cierres» → totales, «Filtros», «Ver detalle» → «Imprimir» | `Caja/Historial`, `DetallesCierre/{id}` | `caja.view` | caja-historial-cheques | `caja-historial` | Parcial — runner 1366, sin datos: ningún cierre (llega a «Caja y fechas», 4 de 6) | — |
| Ver los cheques recibidos: «Cheques recibidos» → totales y lista | `Caja/Cheques` | `caja.view` | caja-historial-cheques | `caja-cheques` | Sí — runner 1366 | — |

### 8. Proveedores y Órdenes de compra

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Cargar un proveedor: «Nuevo proveedor» → «Guardar proveedor» | `Proveedor/Index` (ventana) | `proveedores.create` | cargar-un-proveedor | `proveedores-cargar` | Sí — QA-t5 y runner 1366 | — |
| Buscar un proveedor y leer su ficha: «Buscar», Activos / Inactivos / Todos, «Ver» | `Proveedor/Index`, `Proveedor/Details/{id}` | `proveedores.view` | cargar-un-proveedor | `proveedores-buscar` | Sí — runner 1366 | U-26 |
| Modificar un proveedor: «Más» › «Editar proveedor» → «Guardar cambios» | `Proveedor/Index` (ventana) | `proveedores.update` | cargar-un-proveedor | `proveedores-editar` | Sí — runner 1366 | — |
| Desactivar un proveedor: «Más» › «Editar proveedor» → apagar «Proveedor activo» → «Guardar cambios» | `Proveedor/Index` (ventana) | `proveedores.update` | cargar-un-proveedor | `proveedores-desactivar` | Sí — runner 1366 | — |
| Eliminar un proveedor: «Más» › «Eliminar proveedor» (solo sin órdenes, cheques ni saldo) | `Proveedor/Index` | `proveedores.delete` | cargar-un-proveedor | `proveedores-eliminar` (termina en el botón) | Sí — runner 1366 | — |
| Hacer una orden de compra: «Nueva orden» → «Elegir otro proveedor», «Agregar producto», «Descuento», «Ya se la mandé al proveedor» → «Guardar orden» | `OrdenCompra/Create` | `ordenescompra.create` | orden-de-compra | `orden-de-compra` (`PermisosTarea`: `ordenescompra.create`) | Sí — QA-t5 y runner 1366 | — |
| Buscar una orden y ver su estado: «Buscar», Todas / Por enviar / Esperando mercadería / Recibidas / Canceladas, el número | `OrdenCompra/Index`, `Details/{id}` | `ordenescompra.view` | orden-de-compra | `compras-seguir` | Sí — runner 1366 | — |
| Avanzar el estado de una orden: «Marcar como enviada» en la fila; en la ficha, «Marcar como confirmada» o «Marcar en tránsito» | `OrdenCompra/Index`, `Details/{id}` | `ordenescompra.update` | orden-de-compra | `compras-avanzar-estado` (termina en el botón) | Sí — runner 1366 | — |
| Editar una orden: «Más» › «Editar» (Borrador o Enviada) → «Guardar cambios» | `OrdenCompra/Edit/{id}` | `ordenescompra.update` | orden-de-compra | `compras-editar` | Sí — runner 1366 | — |
| Recibir la mercadería: «Recibir mercadería» → lo que llegó → «Confirmar recepción» | `OrdenCompra/Index`, `Details/{id}` | `ordenescompra.receive` (orden Confirmada o En tránsito) | recibir-mercaderia | `recibir-mercaderia` (`PermisosTarea`: `ordenescompra.receive`) | Sí — QA-t5; runner 1366: sin datos (ninguna orden Confirmada o En tránsito) | — |
| Cancelar una orden: «Más» › «Cancelar orden» | `OrdenCompra/Index` | `ordenescompra.cancel` | orden-de-compra | `compras-cancelar` (termina en el botón) | Sí — runner 1366 | — |
| Eliminar una orden en borrador: «Más» › «Eliminar» → «Eliminar la orden» | `OrdenCompra/Delete/{id}` | `ordenescompra.cancel` | orden-de-compra | `compras-eliminar` (termina en el botón) | Sí — runner 1366 | — |

### 8. Cuentas por pagar y Tesorería

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Registrar un comprobante del proveedor: ficha › «Más» › «Nuevo comprobante» → Factura / Nota de débito / Nota de crédito, «Neto», «IVA» → «Registrar comprobante» | `CuentaPorPagar/Crear` (desde la ficha) | `cuentasporpagar.createinvoice` | proveedores-registrar-comprobante | `proveedores-registrar-comprobante` (empieza en `Proveedor/Index`; `PermisosTarea`: `cuentasporpagar.view`, `createinvoice`) | Parcial — el runner corta en «Más» (ver «Pendientes»); con la copia corregida, completo | Ancla en `_ProveedorContexto` o arreglo del runner |
| Pagarle a un proveedor: «Pagar» (fila) → importe, medio, «Origen de los fondos» → «Registrar pago» | `CuentaPorPagar/Index`, `Pagar` | `cuentasporpagar.pay` | proveedores-registrar-pago | `proveedores-registrar-pago` (`PermisosTarea`: `cuentasporpagar.pay`) | Sí — QA-t5; runner 1366: sin datos (ninguna factura con saldo) | U-25 |
| Registrar un anticipo: ficha › «Más» › «Registrar anticipo» → monto, medio y origen → «Registrar anticipo» | `CuentaPorPagar/Anticipar` (desde la ficha) | `cuentasporpagar.pay` | proveedores-anticipos-notas-credito | `proveedores-registrar-anticipo` (`PermisosTarea`: `cuentasporpagar.view`, `pay`) | Parcial — el runner corta en «Más»; con la copia corregida, sin datos (ningún origen de fondos) | Ídem; U-24 |
| Aplicar un anticipo a facturas: cuenta corriente › el anticipo → «Aplicar a facturas» → «Aplicar anticipo» | `Anticipo/{id}`, `AplicarAnticipo` | `cuentasporpagar.pay` | proveedores-anticipos-notas-credito | `proveedores-aplicar-anticipo` (`PermisosTarea`: `cuentasporpagar.view`, `pay`) | Parcial — runner 1366, sin datos: ningún anticipo | — |
| Aplicar una nota de crédito a facturas: el número de la nota → «Aplicar a facturas» → «Aplicar nota de crédito» | `Detalle/{id}`, `ImputarNotaCredito` | `cuentasporpagar.pay` | proveedores-anticipos-notas-credito | `proveedores-aplicar-nota-credito` | Parcial — runner 1366, sin datos: ninguna nota de crédito | — |
| Anular un comprobante: el número → «Anular comprobante» → «Motivo de la anulación» → «Confirmar anulación» | `Detalle/{id}` | `cuentasporpagar.cancel` | proveedores-anular | `proveedores-anular-comprobante` (termina en el botón) | Parcial — runner 1366, sin datos: ningún comprobante | — |
| Anular un pago: cuenta corriente › el pago → «Anular pago» → motivo → «Confirmar anulación» | `Pago/{id}` | `cuentasporpagar.cancel` | proveedores-anular | `proveedores-anular-pago` (`PermisosTarea`: `cuentasporpagar.view`, `cancel`) | Parcial — runner 1366, sin datos: ningún pago | — |
| Anular un anticipo: cuenta corriente › el anticipo → «Anular anticipo» → motivo → «Confirmar anulación» | `Anticipo/{id}` | `cuentasporpagar.cancel` | proveedores-anular | `proveedores-anular-anticipo` (`PermisosTarea`: `cuentasporpagar.view`, `cancel`) | Parcial — runner 1366, sin datos: ningún anticipo | — |
| Anular la aplicación de un anticipo: el anticipo → «Anular aplicación» → motivo → «Confirmar anulación» | `Anticipo/{id}` | `cuentasporpagar.cancel` | proveedores-anular | `proveedores-anular-aplicacion` (`PermisosTarea`: `cuentasporpagar.view`, `cancel`) | Parcial — runner 1366, sin datos: ningún anticipo | — |
| Anular la aplicación de una nota de crédito: la nota → «Anular aplicación» → motivo → «Confirmar anulación» | `Detalle/{id}` | `cuentasporpagar.cancel` | proveedores-anular | `proveedores-anular-aplicacion-nc` | Parcial — runner 1366, sin datos: ninguna nota de crédito | — |
| Ver lo que se le debe a los proveedores: «Saldo pendiente», Todos / Por pagar / Sin pagar / Pago parcial / Vencidos / Pagados, «Más filtros» | `CuentaPorPagar/Index` | `cuentasporpagar.view` | proveedores-cuenta-corriente | `proveedores-deuda` | Sí — runner 1366 | — |
| Ver la cuenta corriente de un proveedor: ficha › «Ver la cuenta corriente» → saldos y movimientos | `CuentaPorPagar/EstadoCuenta` | `cuentasporpagar.view` | proveedores-cuenta-corriente | `proveedores-cuenta-corriente` (`PermisosTarea`: `cuentasporpagar.view`) | Sí — runner 1366 | — |
| Ver la antigüedad de la deuda: «Antigüedad de deuda» → «Proveedor» → «Ver» | `CuentaPorPagar/Antiguedad` | `cuentasporpagar.view` | proveedores-cuenta-corriente | `proveedores-antiguedad` | Sí — runner 1366 | — |
| Ver cuánto salió de cada origen: «Este mes» / «Mes pasado» / «Otro período» | `Tesoreria/Index` | `tesoreria.view` | proveedores-tesoreria | `tesoreria-consultar` | Sí — runner 1366 | — |
| Cargar un origen de fondos: «Nuevo origen de fondos» → «Nombre», «Tipo», «Código» → «Guardar» | `Tesoreria/Crear` | `tesoreria.configure` | proveedores-origenes-fondos | `tesoreria-nuevo-origen` (`PermisosTarea`: `tesoreria.configure`) | Sí — runner 1366 | — |
| Cambiar un origen de fondos: «Editar» → datos → «Guardar» | `Tesoreria/Editar/{id}` | `tesoreria.configure` | proveedores-origenes-fondos | `tesoreria-editar-origen` | Parcial — runner 1366, sin datos: ningún origen de fondos | — |
| Desactivar un origen de fondos: «Editar» → desmarcar «Activo» → «Guardar» | `Tesoreria/Editar/{id}` | `tesoreria.configure` | proveedores-origenes-fondos | `tesoreria-desactivar-origen` | Parcial — runner 1366, sin datos: ningún origen de fondos | — |
| Eliminar un origen de fondos: «Eliminar» (solo sin movimientos) | `Tesoreria/Index` | `tesoreria.configure` | proveedores-origenes-fondos | `tesoreria-eliminar-origen` (termina en el botón) | Parcial — runner 1366, sin datos: ningún origen de fondos | — |

### 9. Reportes

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Sacar el reporte de ventas: Hoy / Este mes / Mes anterior / Este año, filtros → «Generar reporte» | `Reporte/Ventas` | `reportes.view` | reportes-ventas | `reportes-ventas` | Sí — runner 1366 | — (U-28, aparte) |
| Exportar el reporte de ventas: «Generar reporte» → «Exportar Excel» / «Exportar PDF» | `Reporte/Ventas` | `reportes.export` | reportes-ventas | `reportes-ventas-exportar` (termina en «Generar reporte»: los botones aparecen después) | Sí — runner 1366 | — |
| Ver los márgenes: «Categoría», «Marca» → «Filtrar» | `Reporte/Margenes` | `reportes.view` | reportes-margenes-iva-comisiones-morosidad | `reportes-margenes` | Sí — runner 1366 | — (U-27, aparte) |
| Exportar los márgenes: «Exportar Excel» | `Reporte/Margenes` | `reportes.export` | reportes-margenes-iva-comisiones-morosidad | `reportes-margenes-exportar` | Sí — runner 1366 | — |
| Cambiar los umbrales de margen: «Configurar umbrales» | `ConfiguracionRentabilidad/Index` (desde Márgenes) | `configuracion.view`; guardar: `configuracion.update` | reportes-margenes-iva-comisiones-morosidad | `reportes-umbrales` (termina en «Margen bajo y alto») | Sí — runner 1366 | Ver solapamiento con Configuración («Pendientes») |
| Ver el IVA de compras y ventas: período, «Tipo de operación», «Alícuota (%)» → «Filtrar» | `Reporte/Iva` | `reportes.view` | reportes-margenes-iva-comisiones-morosidad | `reportes-iva` | Sí — runner 1366 | — |
| Ver las comisiones: período, «Vendedor» → «Filtrar» | `Reporte/ComisionesVendedores` | `reportes.view`; las de todos: `reportes.viewallcommissions` | reportes-margenes-iva-comisiones-morosidad | `reportes-comisiones` | Sí — runner 1366 | — |
| Ver la morosidad: totales y antigüedad | `Reporte/Morosidad` | `reportes.view` | reportes-margenes-iva-comisiones-morosidad | `reportes-morosidad` (empieza en la tarjeta de `Reporte/Index`) | Sí — runner 1366 | — |
| Exportar la morosidad: «Excel» / «PDF» | `Reporte/Morosidad` | `reportes.export` | reportes-margenes-iva-comisiones-morosidad | `reportes-morosidad-exportar` | Sí — runner 1366 | — |
| Ver los movimientos valorizados: período, filtros → «Generar reporte» | `Reporte/MovimientosValorizados` | `reportes.stock` | reportes-movimientos-valorizados | `reportes-movimientos` | Sí — runner 1366 | — (U-28, aparte) |
| Exportar los movimientos valorizados: «Generar reporte» → «Exportar Excel» | `Reporte/MovimientosValorizados` | `reportes.stock` + `reportes.export` | reportes-movimientos-valorizados | `reportes-movimientos-exportar` (termina en «Generar reporte») | Sí — runner 1366 | — |
| Consultar la valoración de stock: «Buscar», «Limpiar filtros» | `ValoracionStock/Index` | `valoracionstock.view` | reportes-valoracion-stock | `reportes-valoracion` | Sí — runner 1366 | Simulador (sin cambios) |
| Exportar la valoración de stock: «Exportar a Excel» | `ValoracionStock/Index` | `valoracionstock.view` | reportes-valoracion-stock | `reportes-valoracion-exportar` | Sí — runner 1366 | — |
| Revisar las diferencias de cambio: «Desde», «Hasta», «Crédito» → «Filtrar» | `DiferenciasCambio/Index` (404 sin el criterio) | `reportes.view` | reportes-diferencias-cambio | `reportes-diferencias` (empieza en la tarjeta de `Reporte/Index`) | Parcial — runner 1366, sin datos: el criterio está apagado y la tarjeta no aparece | Probar con el criterio habilitado (U-22, aparte) |
| Exportar las diferencias de cambio: «Exportar CSV» | `DiferenciasCambio/Index` | `reportes.export` | reportes-diferencias-cambio | `reportes-diferencias-exportar` | Parcial — ídem | Ídem |
| Vincular un comprobante a una diferencia: «Vincular comprobante» → «Tipo», «Número», «Fecha» → «Vincular» | `DiferenciasCambio/Index` | `creditos.configure` | reportes-diferencias-cambio | `reportes-diferencias-vincular` (termina en el formulario) | Parcial — ídem | Ídem |
| Quitar un comprobante vinculado: «Quitar» → «Motivo» → «Quitar» | `DiferenciasCambio/Index` | `creditos.configure` | reportes-diferencias-cambio | `reportes-diferencias-quitar` (termina en el formulario) | Parcial — ídem | Ídem |

### Fila resumen de los módulos

| Módulo | Funciones | Con recorrido | Completas en el runner | Sin datos | Error del runner | Sin correr |
|---|---|---|---|---|---|---|
| 5. Cajas | 18 | 18 | 5 | 8 | 0 | 5 (`caja.dolares`) |
| 8. Proveedores (sin la fila de planillas) | 30 | 30 | 16 | 12 | 2 | 0 |
| 9. Reportes | 17 | 17 | 13 | 4 | 0 | 0 |

Para la tabla «Resumen por módulo» de `cobertura.md`, todas las funciones tienen artículo y recorrido de tarea, y ninguna queda en «No requiere»:

- Cajas: 18 tareas, 18 con recorrido de tarea hecho.
- Proveedores: 31 tareas, 30 con recorrido de tarea hecho y 1 propuesto, la de planillas.
- Reportes: 17 tareas, 17 con recorrido de tarea hecho.

## Problemas de uso nuevos

- **U-R4.** `Views/CuentaPorPagar/Crear_tw.cshtml:42` y `Anticipar_tw.cshtml:43`. Sin proveedor elegido, «Nuevo comprobante» y «Registrar anticipo» piden elegirlo y tocar «Continuar», un formulario GET. Ya figuraba como U-nuevo-P1. Por eso los dos recorridos empiezan en la ficha del proveedor: «Registrar anticipo» solo está en su «Más».
- **U-R5.** `Views/Caja/Index_tw.cshtml:367`. Con el turno abierto, el lápiz de la caja se ve apagado y no explica por qué. Los recorridos de editar y archivar lo dicen en el paso.

## Pendientes para el coordinador

- **Runner: «Tocá «X»» dentro de lo señalado no funciona.**
  - En `e2e-ayuda/recorridos.spec.js:103`, `const texto = descripcion || instruccion;` toma la descripción oculta de un paso «Tocar». Driver.js le deja su texto de muestra, «Popover description is here».
  - Así el runner nunca lee el «X» de la instrucción y toca el centro del elemento señalado.
  - Cuando lo señalado es un contenedor, como una barra de acciones o un menú, toca otra cosa o nada, y el recorrido sale `sin-globo`.
  - Con una copia local corregida (`/Tocá «/.test(instruccion) ? instruccion : …`), `proveedores-registrar-comprobante` sale completo y `proveedores-registrar-anticipo` sin datos.
  - Para no depender de eso, todo lo demás se señala en el enlace exacto: las tarjetas de Reportes, los filtros rápidos, «Más filtros», «Mes pasado» y «Configurar umbrales».
- **Anclas en `Views/Shared/_ProveedorContexto.cshtml`** (solo lectura para este ejecutor):
  - El botón «Más» de la ficha no tiene ancla ni `data-*`. El paso usa `[data-proveedor-acciones]`, la barra entera.
  - El menú usa `#proveedor-contexto-mas`.
  - Con `data-ayuda-ancla="proveedores-contexto-mas"` en el botón y `proveedores-contexto-comprobante` / `proveedores-contexto-anticipo` en los dos enlaces, los dos recorridos pasan con el runner de hoy.
- **Anclas en `Views/Shared/Components/CajaDolares/Default.cshtml`** (solo lectura): los pasos de dólares usan los `data-*` que ya existían (`[data-caja-dolares]`, `[data-traslados-en-transito]`, `[data-traslado]`, `[data-cobros-dolares-pendientes]`, `[data-cobro-dolares-descartar]`). Dos son «Tocar» sobre un contenedor, con el mismo problema del runner: «Movimiento en dólares» / «Trasladar a otra caja» y la operación pendiente. Anclas en esos enlaces los harían firmes. Con U-R3 de Ventas.
- **Puente en el catálogo.** `CatalogoAyuda.Recorridos` no junta `AyudaReportes.Recorridos`, y `CatalogoAyuda.cs` no estaba en esta ficha. Van sumados al final de `AyudaProveedores.Recorridos`, con un comentario. Al integrar: agregar `.. AyudaReportes.Recorridos` en `CatalogoAyuda.Recorridos` y quitar esa línea de `AyudaProveedores.cs`.
- **`reportes-umbrales`** termina en `ConfiguracionRentabilidad/Index` (`[data-cfg-bajo]`). Si el ejecutor de Configuración hizo uno para esa pantalla, son tareas distintas («Cambiar los umbrales» desde Márgenes): revisar que no se superpongan las claves ni las guías.
- **`caja-crear` y `caja-eliminar` piden también `caja.update`.**
  - «Nueva caja», el lápiz y el tacho se dibujan solo para quien administra cajas (`EsAdminCaja`: SuperAdmin, Administrador o `caja.update`).
  - `PermisosTarea` no puede expresar un rol, así que se usa `caja.update`.
  - Un SuperAdmin o un Administrador sin `caja.update` no recibiría el recorrido. Hoy Administrador tiene todos los de caja salvo `caja.dolares`.
- **«Uno u otro»:** ninguno. Ninguna acción de estos módulos tiene `AccionAlternativa`.
- **Rama base.** `task/manual-recorridos` avanzó a `31b00756` («Mi perfil»). Toca `CatalogoAyuda.cs`, `AyudaCuenta.cs` y `_Layout.cshtml`, que esta rama no toca.

## Pruebas

- `dotnet build TheBuryProyect.csproj`: correcto.
- Las cuatro clases de Ayuda: 70 de 70.
- Vistas tocadas: 1986 correctas, 0 con error y 133 omitidas, de 2119.
  - Son las clases HTTP y de contrato de Caja, Cheque, CuentaPorPagar, OrdenCompra, Proveedor, Reporte, Tesoreria, ValoracionStock, DiferenciasCambio y NavegacionModulos.
  - También corrieron las que buscan esas vistas o sus `data-*`: dólares, landmarks, accesibilidad, fechas comerciales, `ListadosEstadoActividadHttpTests`, `MontoAmbiguoCajaHttpTests`, `ExportarMovimientosValorizadosPermisoHttpTests` y otras.
- Arquitectura, Contract y Convención, con las de Ayuda: 1062 de 1062.
- `git diff --check`: limpio.
- Runner 1366, el oficial: 34 completos, 24 sin datos, 2 con error del runner y 5 que no se le ofrecen al administrador.
- Specs que abren estas pantallas (no se corrieron):
  - `e2e/`: `caja-abrir-monto-inicial`, `cuentas-por-pagar-flujo` y `ui-4e-layout-visual`;
  - `e2e-js/`: `caja-cerrar-centavos`, `caja-conteo-denominaciones`, `compras-avisos-error`, `compras-caja-envio-involuntario`, `cxp-envios`, `dolares-ui2`, `glob03b-handlers`, `ordencompra-doble-envio`, `ordencompra-recepcion-enteros`, `ordencompra-ui2`, `pestanas-teclado` y `reportes-ui4`.

## Lo que no se pudo comprobar

- Los pasos sobre datos que la base sintética no tiene: los de abajo están escritos sobre el código, es decir, la vista, el controller y `OrdenCompraAccionesUi`. La consigna no permite crear datos por la interfaz.
  - una caja cerrada o archivada, un turno vencido y un cierre;
  - una orden Confirmada o En tránsito;
  - comprobantes, pagos, anticipos y notas de crédito de proveedor;
  - orígenes de fondos;
  - el criterio de diferencias de cambio.
- Los cinco recorridos de dólares billete con `caja.dolares`: el usuario de prueba no tiene ese permiso.
- La corrida a 390 px: no estaba en la consigna.
