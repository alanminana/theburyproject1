# Manual de usuario: lista de tareas por módulo

Se genera con `node scripts/ayuda/lista-de-tareas.mjs` desde [`cobertura.md`](cobertura.md): no se edita a mano. Cada función del ERP es
una tarea, y se tacha cuando tiene **guía escrita**, **recorrido** «Mostrame cómo hacerlo», está **probada con datos** (llega al último
paso a 1366 y a 390) y **probada sin datos** (en un ERP recién instalado llega al final o avisa qué falta y ofrece cómo crearlo). Lo que
quede en «Pendiente» también la deja abierta, salvo los problemas de uso informados aparte en [`usabilidad.md`](usabilidad.md).

**Avance:** 275 de 307 tareas tachadas.

## Para empezar (inicio)
- [x] Moverse con el menú lateral y las pestañas de cada módulo (plegar el menú; botón de menú en el teléfono) — `menu-y-encabezado`
- [x] Reconocer la barra de arriba: el nombre de la pantalla, el dólar, la campana, «Notas rápidas», «Incidentes», «¿Cómo funciona?» y tu usuario — `menu-y-encabezado`
- [x] Pedir ayuda: «¿Cómo funciona?», «Recorrer esta pantalla» y el centro de ayuda con su buscador — `ayuda-pedir`
- [x] Imprimir o guardar en PDF el manual: «Manual para imprimir» → «Imprimir o guardar como PDF»; «Imprimir esta guía» — `ayuda-imprimir-manual`
- [x] Saber por qué no ves un módulo, un botón o una guía — `ayuda-si-no-ves-algo`
- [x] Importar y exportar con una planilla: «Importar / Exportar» → «Exportar a Excel» o «Exportar en CSV»; «Importar planilla…» → «Bajá la planilla», «¿Qué columnas?», «Elegí el archivo» → «Subir y revisar» → «Aplicar la planilla» o «Descartar la planilla»; «Importar precios…»; «Importar stock contado…»; «Deshacer la planilla»; el «?» del menú — `planillas-importar`, `planillas-exportar`, `planillas-columnas`, `planillas-precios`, `planillas-stock`, `planillas-aplicar`, `planillas-descartar`, `planillas-deshacer`

## Inicio y elementos de todas las pantallas
- [x] Consultar el Inicio: indicadores, accesos rápidos («Nueva Venta», «Nuevo Cliente», «Reportes», «Catálogo», «Caja», «Créditos») y cuotas por cobrar (Vencidas / Próximas) — `inicio-panel`
- [x] Reponer desde el Inicio: «Ver alertas», «Reponer» — `inicio-ver-alertas`, `inicio-reponer`, `inicio-panel`
- [x] Ver las notificaciones: «Marcar todas como leídas», «Eliminar» — `notificaciones-ver`, `notificaciones-marcar-leidas`, `notificaciones-eliminar`
- [x] Anotar en Notas rápidas: Nota o Checklist, Enter guarda, tildar ítems, borrar — `notas-anotar`, `notas-tildar`, `notas-borrar`
- [x] Reportar una incidencia o mejora: «Incidentes» › «Nuevo» (o el botón flotante, a partir de 1400 px) → «Título», «Tipo», «Descripción», «Agregar archivos» → «Enviar reporte» — `tickets-reportar`
- [x] Seguir un ticket: pestañas Todos / Pendientes / En curso / Resueltos / Cancelados, filtros, «Ver detalle», «Gestionar», «Reabrir» — `tickets-buscar`, `tickets-ver-detalle`, `tickets-gestionar`, `tickets-reabrir`
- [x] Resolver un ticket: «En curso» → «Marcar resuelto» → «Descripción» → «Confirmar cambio» — `tickets-resolver`
- [x] Eliminar un ticket: «Eliminar» — `tickets-eliminar`

## Ventas

### Ventas
- [x] Hacer una venta: «Productos», «Cliente», «Entrega», «Formas de pago» → «Cobrar ahora» o «Completar después» («Guardar y continuar» si no cobrás) — `venta-asistente`
- [x] Cobrar en el momento: «Cobrar ahora» → «Revisá antes de cobrar» → «Confirmar y cobrar» — `venta-cobrar`
- [x] Abrir la caja desde Ventas cuando no hay turno: «Abrir caja» — `venta-abrir-caja`
- [x] Crear la primera caja desde Ventas: «Crear caja» — `venta-crear-caja`
- [x] Completar una venta guardada: filtro «Por confirmar» → «Completar venta» → los cuatro pasos → «Guardar sin confirmar», «Guardar venta», «Guardar cambios» o «Confirmar y cobrar» — `venta-completar`
- [x] Confirmar y cobrar una venta guardada: «Confirmar y cobrar» → «Confirmar sin facturar», «Confirmar, cobrar y facturar» o «Confirmar y generar cuotas» — `venta-confirmar`
- [x] Facturar después: «Facturar» → «Emitir factura» — `venta-facturar`
- [x] Reimprimir la factura: «Imprimir factura» — `venta-imprimir-factura`
- [x] Imprimir el detalle: «Imprimir este detalle» — `venta-imprimir-detalle`
- [x] Buscar y filtrar ventas: «Buscar», «Más filtros», Todas / Por autorizar / Por confirmar / Por entregar; en la fila, «Ver» y «Más» — `venta-buscar`
- [x] Autorizar una venta: «Autorizar» — `venta-autorizar`
- [x] Rechazar una venta: «Rechazar» (definitivo) — `venta-rechazar`
- [x] Vender a crédito personal desde Nueva venta: «Crédito personal» → «Seguir con el crédito» → «Vencimiento de la primera cuota» → «Generar contrato» → «Confirmar venta» — `venta-credito`
- [x] Elegir las cuotas al completar una venta: «Elegir las cuotas» → «Guardar las cuotas» → «Generar contrato de venta» — `venta-credito-cuotas`
- [x] Seguir el envío: «Cambiar estado del envío» (Pendiente → Preparando → Despachado → En camino → Entregado; «Entrega fallida», Reprogramado, Cancelado) — `venta-envio`
- [x] Ver las entregas cerradas del mes: filtro «Por entregar» → «Entregas cerradas» — `venta-entregas-cerradas`
- [x] Recibir dólares billete de una venta en pesos ya cobrada: «Recibir dólares billete» — `venta-recibir-dolares`
- [x] Completar un cobro en dólares pendiente: «Completar cobro en dólares», «Se cobró en pesos: descartar» — `venta-completar-cobro-dolares`
- [x] Anular la factura de una venta: «Anular factura» — `venta-anular-factura`
- [x] Cancelar una venta: «Cancelar venta» («Es definitivo»); el stock vuelve — `venta-cancelar`

### Cotizaciones
- [x] Guardar una cotización para un cliente: el mismo formulario que Nueva venta → «Guardar cotización» (o «Cobrar ahora») — `cotizacion-guardar`
- [x] Buscar cotizaciones guardadas: «Buscar», «Más filtros», Todas / Vigentes / Por vencer / Vencidas / Pasadas a venta / Canceladas — `cotizacion-buscar`
- [x] Pasar una cotización a venta: «Pasar a venta» → «Pasar a venta» — `cotizacion-pasar-a-venta`
- [x] Imprimir el presupuesto: «Más acciones» › «Imprimir» — `cotizacion-imprimir`
- [x] Descargar el presupuesto: «Más acciones» › «Descargar PDF» — `cotizacion-descargar-pdf`
- [x] Numerar el presupuesto: «Más acciones» › «Emitir presupuesto numerado» — `cotizacion-numerar`
- [x] Cancelar una cotización: «Cancelar cotización» — `cotizacion-cancelar`

### Devoluciones
- [x] Devolver productos de una venta: «Más» › «Devolver productos» → qué devuelve, cómo se resuelve («Nota de crédito», «Reembolso en efectivo», «Cambio por el mismo producto», «Cambio por otro producto»), motivo → «Registrar devolución» — `devolucion-registrar`
- [x] Empezar una devolución desde Devoluciones: «Nueva devolución» → «Buscar la venta» — `devolucion-nueva`
- [x] Aprobar una devolución: «Aprobar» — `devolucion-aprobar`
- [x] Completar una devolución: «Completar» → «Completar devolución» (mueve caja y stock) — `devolucion-completar`
- [x] Crear un reclamo al proveedor: «Crear reclamo al proveedor» → «Crear reclamo» — `devolucion-reclamo`
- [x] Vincular el comprobante fiscal: «Vincular comprobante fiscal» → «Vincular comprobante» — `devolucion-vincular-fiscal`
- [x] Rechazar una devolución: «Rechazar devolución» — `devolucion-rechazar`
- [x] Anular una devolución cargada por error: «Cancelar por error de carga» → «Cancelar devolución» — `devolucion-cancelar`
- [x] Buscar devoluciones: «Buscar», «Más filtros», filtros rápidos — `devolucion-buscar`
- [x] Ver las garantías: «Garantías», «Por vencer», «En uso» — `devolucion-garantias`
- [x] Descargar la planilla: «Descargar planilla» — `devolucion-descargar`
- [x] Consultar las notas de crédito de un cliente: «Con saldo», «Anteriores» — `notas-credito-consultar`
- [x] Pagar una venta con una nota de crédito: «¿Cómo paga?» › «Nota de crédito» — `notas-credito-usar`

## Clientes

### Clientes
- [x] Dar de alta un cliente: «Nuevo cliente» → Personales · Cónyuge · Contacto · Laboral · Crédito, con «Anterior» / «Siguiente» → «Crear cliente» — `clientes-alta`
- [x] Buscar un cliente y leer su ficha: búsqueda en vivo, «Más filtros»; ficha con Resumen · Crédito · Documentación · Datos; «Imprimir» — `clientes-buscar-ficha`
- [x] Modificar los datos de un cliente: «Editar» o «Editar cliente» — `clientes-modificar`
- [x] Revisar el crédito del cliente: «Recalcular aptitud», «Actualizar BCRA», «Asignar puntaje manual», «Asignar garante», «Límites por puntaje» — `clientes-recalcular-aptitud`, `clientes-actualizar-bcra`, `clientes-puntaje-manual`, `clientes-asignar-garante`, `clientes-limites-puntaje`
- [x] Cargar las referencias: «Agregar», «Registrar verificación», «Dar de baja» — `clientes-referencia-agregar`, `clientes-referencia-verificar`, `clientes-referencia-baja`
- [x] Completar los datos del contrato: «Completar datos del cliente» — `clientes-datos-contrato`
- [x] Actuar sobre clientes marcados: casillas → «Exportar», «Desactivar», «Reactivar», «Quitar marcas», «Dar de baja» — `clientes-marcados-exportar`
- [x] Importar o exportar clientes con planilla: «Importar / Exportar» → «Importar planilla…» → «Subir y revisar» → «Aplicar la planilla» o «Descartar la planilla» — `planillas-importar`, `planillas-exportar`, `planillas-columnas`, `planillas-aplicar`, `planillas-descartar`, `planillas-deshacer`
- [x] Dar de baja un cliente: «Dar de baja cliente» → casilla «Confirmo…» → «Dar de baja al cliente» («No se puede deshacer») — `clientes-baja`

### Créditos
- [x] Consultar la cartera y las cuotas vencidas: «Buscar», filtros, «Cartera» / «En mora», «Ver cuotas», «Imprimir» del crédito — `clientes-creditos-consultar`
- [x] Pagar o adelantar cuotas: «Pagar cuota», «Pagar cuota vencida», «Pagar» o «Adelantar» → monto o «Pagar total», medio de pago → vista previa → «Confirmar pago» o «Registrar adelanto»; varias cuotas: «Seleccionar» → «Registrar pago» — `clientes-pagar-cuota`, `clientes-adelantar-cuota`, `clientes-pagar-varias-cuotas`
- [x] Aplicar o anular un punitorio: «Consultar» → «Confirmar aplicación» / «Anular aplicación» → «Confirmar anulación» — `clientes-punitorio-aplicar`, `clientes-punitorio-anular`
- [ ] Aprobar o rechazar un crédito viejo (estado Solicitado): «Aprobar», «Rechazar» — `clientes-credito-aprobar`, `clientes-credito-rechazar`
    - Falta probada con datos: Parcial — runner 1366 y 390 (integración): `clientes-credito-aprobar` se detiene en «Aprobar» en los dos anchos: hoy nada crea un crédito «Solicitado» (U-R9); `clientes-credito-rechazar` se detiene en «Rechazar» en los dos anchos: hoy nada crea un crédito «Solicitado» (U-R9)
    - Falta pendiente: QA con un crédito Solicitado (U-10, aparte)
- [x] Cancelar un crédito: «Cancelar crédito» → «Motivo de cancelación» → «Confirmar cancelación» — `clientes-credito-cancelar`

### Cobranza y mora
- [x] Seguir la mora: Panel, Clientes en mora, Alertas y Registro de procesos; «Ejecutar proceso ahora», filtros, «Marcar leída», «Resolver» — `clientes-mora-seguir`, `clientes-mora-ejecutar-proceso`, `clientes-mora-alerta-leida`, `clientes-mora-alerta-resolver`
- [x] Gestionar a un cliente en mora: «Registrar contacto», «Registrar promesa», «Crear acuerdo» → «Activar» / «Marcar incumplido»; «Registrar pago» — `clientes-mora-promesa`, `clientes-mora-contacto`, `clientes-mora-acuerdo`, `clientes-mora-acuerdo-activar`
- [x] Cancelar un acuerdo de pago: «Cancelar» — `clientes-mora-acuerdo-cancelar`

### Documentación
- [x] Buscar y revisar documentos de clientes: filtros, «Ver documentos», «Ver», «Descargar» — `clientes-documentos-buscar`
- [x] Subir, verificar, rechazar o reemplazar un documento: «Subir documento», «Verificar», «Rechazar», «Reemplazar» — `clientes-documentos-subir`
- [x] Eliminar un documento: «Eliminar» — `clientes-documentos-eliminar`

## Cajas
- [x] Abrir una caja: «Abrir» en «Tus cajas» → «Caja a abrir», «Fondo inicial» (con atajos), «Fondo en dólares billete», «Observaciones» → «Abrir caja» — `caja-abrir`
- [x] Registrar un ingreso o un egreso: «Movimiento» o «Nuevo movimiento» → Ingreso / Egreso, «Concepto», «Monto», «Referencia», «Descripción» → «Registrar ingreso» / «Registrar egreso» — `caja-registrar-movimiento`
- [x] Seguir el turno: «Ver turno» → Resumen · Ventas · Movimientos · Conciliación · Auditoría; «Imprimir» — `caja-seguir-turno`
- [x] Cerrar la caja con arqueo: «Cerrar caja» → «Efectivo real contado» o «Contar por denominación», «Justificación», dólares billete → «Cerrar caja» — `caja-cerrar`
- [x] Cerrar un turno vencido: «Ver turnos vencidos» → «Cerrar caja» en la tarjeta vencida → el cierre — `caja-turno-vencido`
- [x] Registrar un movimiento en dólares: «Ver turno» → «Movimiento en dólares» → «Ingreso» / «Egreso», «Concepto», «Importe», «Descripción» → «Registrar» — `caja-dolares-movimiento`
- [x] Trasladar dólares a otra caja: «Trasladar a otra caja» → «Caja destino», importe, «Motivo» → «Enviar traslado» — `caja-dolares-trasladar`
- [x] Recibir dólares de otra caja: «Recibir» en el traslado en tránsito — `caja-dolares-recibir-traslado`
- [x] Anular un traslado enviado: «Motivo para anular» → «Anular y reintegrar» — `caja-dolares-anular-traslado`
- [x] Completar un cobro en dólares pendiente: la operación pendiente → «Dólares recibidos» → «Recibir dólares» — `caja-dolares-recibir-cobro`
- [x] Descartar un cobro en dólares cobrado en pesos: «Motivo del descarte» → «Se cobró en pesos: descartar» — `caja-dolares-descartar`
- [x] Crear una caja: «Nueva caja» («Crear primera caja» si no hay) → «Código», «Nombre», «Caja activa» → «Crear caja» — `caja-crear`
- [x] Elegir quién usa una caja: el lápiz → «Usuarios habilitados» → «Guardar cambios» — `caja-editar`
- [x] Archivar una caja: el lápiz → apagar «Caja activa» → «Guardar cambios» — `caja-archivar`
- [x] Reactivar una caja archivada: «Archivadas» → «Reactivar» → «Caja activa» → «Guardar cambios» — `caja-reactivar`
- [x] Eliminar una caja: el tacho → confirmar («Eliminar permanentemente» en «Archivadas») — `caja-eliminar`
- [x] Ver un cierre anterior: «Historial de cierres» → totales, «Filtros», «Ver detalle» → «Imprimir» — `caja-historial`
- [x] Ver los cheques recibidos: «Cheques recibidos» → totales y lista — `caja-cheques`

## Documentos
- [x] Buscar y reimprimir un documento emitido: Todos / Pendientes de firma / Finalizados / Anulados, «Número o cliente», «Más filtros», «Ver», «Imprimir» — `documentos-buscar`, `documentos-reimprimir`
- [x] Imprimir y firmar los documentos de una operación: «Generar pendientes», «Imprimir el paquete» o «Ver juntos», «Reimprimir», «Registrar firma» — `documentos-imprimir-operacion`, `documentos-firmar`
- [x] Regenerar o cancelar un documento: «Regenerar», «Cancelar documento» — `documentos-regenerar`, `documentos-cancelar`

## Inventario

### Productos
- [x] Buscar y consultar un producto: «Buscar», «Más filtros», Activos / Stock bajo / Agotados / Inactivos, «Columnas»; panel «Producto» con «Ver» — `inventario-productos`
- [x] Cargar un producto: «Nuevo producto» → «Lo esencial», «Costos adicionales e IVA», «Cuotas y crédito personal», «Descripción y características» → «Guardar producto» — `inventario-cargar-producto`, `inventario-productos`
- [x] Modificar un producto: «Editar» → «Guardar cambios» — `inventario-editar-producto`
- [x] Cambiar la comisión de un producto: el % de «Comisión» en la fila → «Comisión del vendedor» → «Guardar cambios» — `inventario-cambiar-comision`
- [x] Destacar un producto: la estrella de la fila — `inventario-destacar-producto`
- [x] Cambiar el precio de un producto: «Más» › «Cambiar precio» → «Guardar cambios» — `inventario-cambiar-precio`
- [x] Revertir un cambio de precio: panel «Producto» › «Cambios de precio» › «Revertir» — `inventario-revertir-precio`
- [x] Aumentar precios de muchos productos: marcar → «Aumentar precios (n)» → alcance, «Porcentaje» o «Monto fijo», redondeo, motivo → «Ver cómo quedan» → «Aplicar» → «Deshacer» — `inventario-aumentar-precios`, `inventario-productos`
- [x] Dejar de vender un producto: «Editar» › «Activo» → «Guardar cambios» — `inventario-desactivar-producto`
- [x] Eliminar un producto: «Más» › «Eliminar producto…» (se bloquea con stock o con una orden abierta) — `inventario-eliminar-producto`
- [x] Cargar unidades con número de serie: «Stock y unidades» → «Gestionar unidades» → «Agregar unidades» («Agregar unidad», o «Previsualizar» → «Confirmar carga») — `inventario-agregar-unidades`
- [x] Cambiar el estado de una unidad: «Gestionar» → «Reintegrar a stock», «Dar de baja», «Marcar faltante», «Finalizar reparacion» — `inventario-gestionar-unidad`
- [x] Conciliar el stock con las unidades: «Conciliar stock» — `inventario-conciliar-stock`
- [x] Activar o desactivar el número de serie: «Editar» › «Cambiar en Trazabilidad» → «Activar trazabilidad» / «Desactivar trazabilidad» — `inventario-trazabilidad`
- [x] Agregar unidades sin número de serie: «Stock y unidades» › «Unidades físicas» → «Agregar unidades» — `inventario-agregar-unidades-fisicas`
- [x] Buscar una unidad por su número: «Unidades físicas» → «Filtrar» → «Historial» — `inventario-buscar-unidad`
- [x] Importar o exportar con planilla: «Importar / Exportar» → «Exportar a Excel» o CSV; «Importar planilla…», «Importar precios…», «Importar stock contado…» → «Subir y revisar» → «Aplicar…»; «Descartar la planilla», «Deshacer la planilla», «Armar el lote de precios» — `planillas-importar`, `planillas-aplicar`, `planillas-descartar`, `planillas-deshacer`, `planillas-precios`, `planillas-stock`
- [x] Publicar un producto en Mercado Libre: «Más» › «Crear borrador en Mercado Libre…» → «Crear borrador» — `inventario-publicar-ml`

### Alertas, Movimientos y Categorías y marcas
- [x] Reponer el stock de una alerta: Pendientes, Críticas → «Ajustar stock» → «Registrar ajuste» — `inventario-alerta-ajustar`, `inventario-productos`
- [x] Resolver una alerta: «Resolver» — `inventario-alerta-resolver`
- [x] Generar una orden de compra desde una alerta: «Más» › «Generar orden de compra» — `inventario-alerta-orden-compra`
- [x] Marcar una alerta en proceso: «Más» › «Marcar en proceso» — `inventario-alerta-en-proceso`
- [x] Ignorar una alerta: «Más» › «Ignorar…» — `inventario-alerta-ignorar`
- [x] Generar las alertas ahora: «Más» › «Generar alertas ahora» — `inventario-alertas-generar`
- [x] Ajustar el stock: «Registrar ajuste» o «Más» › «Ajustar stock» → «Entró mercadería», «Salió mercadería» o «Conté el stock» → «Registrar ajuste» → «Registrar movimiento» — `inventario-ajustar-stock`, `inventario-productos`
- [x] Ver los movimientos y el Kardex: «Filtrar», «Historial»; Kardex «Imprimir / PDF» — `inventario-ver-movimientos`
- [x] Crear una categoría: «Nueva categoría» → guardar — `inventario-crear-categoria`, `inventario-productos`
- [x] Editar o desactivar una categoría: «Editar» → «Activa» → guardar — `inventario-editar-categoria`
- [x] Eliminar una categoría: «Más» › «Eliminar…» — `inventario-eliminar-categoria`
- [x] Crear una marca: «Marcas» → «Nueva marca» → guardar — `inventario-crear-marca`
- [x] Editar o desactivar una marca: «Editar» → «Activa» → guardar — `inventario-editar-marca`
- [x] Eliminar una marca: «Más» › «Eliminar…» — `inventario-eliminar-marca`

### Listas de precios
- [x] Crear una lista de precios: «Nueva lista» → «Crear lista» — `inventario-crear-lista`
- [x] Editar una lista de precios: «Editar» → «Guardar cambios» — `inventario-editar-lista`
- [x] Dar de baja una lista de precios: «Más» › «Dar de baja…» (conserva los precios) — `inventario-baja-lista`
- [x] Fijar el precio de un producto en una lista: «Precios» → «Buscar» → «Fijar precio» — `inventario-fijar-precio`
- [x] Ver el historial de precios de un producto: «Precios» → «Historial» → «Exportar Excel» — `inventario-historial-precios`
- [x] Simular un cambio de precios por lotes: «Nueva simulación» → «Simular» — `inventario-simular-lote`
- [x] Aprobar o rechazar un lote: «Autorizar» → «Aprobar lote» o «Rechazar lote» — `inventario-autorizar-lote`
- [x] Aplicar un lote aprobado: «Aplicar precios» — `inventario-aplicar-lote`
- [x] Revertir un lote aplicado: «Revertir» — `inventario-revertir-lote`
- [x] Cancelar un lote simulado: «Cancelar lote» — `inventario-cancelar-lote`
- [x] Cargar los dólares de un producto: «Ir a Precios en dólares» o «Ver precios por producto» → «Editar» → «Guardar precios base» — `inventario-usd-producto`
- [x] Cargar los dólares de un producto en cada lista: el botón «Guardar» de cada lista — `inventario-usd-listas`
- [x] Cargar el envío y el armado en dólares: el botón «Guardar» de «Envío y armado» — `inventario-usd-servicios`

## Proveedores

### Proveedores y Órdenes de compra
- [x] Cargar un proveedor: «Nuevo proveedor» → «Guardar proveedor» — `proveedores-cargar`
- [x] Buscar un proveedor y leer su ficha: «Buscar», Activos / Inactivos / Todos, «Ver» — `proveedores-buscar`
- [x] Modificar un proveedor: «Más» de la fila › «Editar datos» → «Guardar cambios» — `proveedores-editar`
- [x] Desactivar un proveedor: «Más» de la fila › «Desactivar» → «Sí, desactivar» — `proveedores-desactivar`
- [x] Reactivar un proveedor: «Inactivos» → «Más» de la fila › «Reactivar» — `proveedores-reactivar`
- [x] Eliminar un proveedor: «Más» de la fila › «Eliminar» (solo sin órdenes, cheques, saldo ni reclamos sin resolver) — `proveedores-eliminar`
- [x] Anular los cheques del sistema anterior: ficha › «Cheques del sistema anterior» › motivo › «Anular los cheques» (B-6) — `proveedores-anular-cheques`
- [x] Hacer una orden de compra: «Nueva orden» → «Proveedor» (buscador), «Buscar producto», «Agregar producto», cantidad y precio en la fila, «Descuento» y «Observaciones» plegados, «Ya se la mandé al proveedor» → «Guardar orden» — `orden-de-compra`
- [x] Buscar una orden y ver su estado: «Buscar», Todas / Por enviar / Esperando mercadería / Para facturar / Recibidas / Canceladas, el número; en la ficha, el recorrido Pedida · Mercadería · Factura · Pago — `compras-seguir`
- [x] Mandar una orden al proveedor: «Por enviar» › «Mandar al proveedor» en la fila; en la ficha, «Más» › «Marcar como confirmada» o «Marcar en tránsito» — `compras-avanzar-estado`
- [x] Editar una orden: «Más» › «Editar» (Borrador o Enviada) → «Guardar cambios» — `compras-editar`
- [x] Recibir la mercadería: «Recibir mercadería» → lo que llegó → «Confirmar recepción» — `recibir-mercaderia`
- [x] Cargar la factura de una orden recibida: «Para facturar» › «Cargar factura» en la fila, o «Cargar la factura» en la ficha o en el aviso «¿Ya tenés la factura? Cargala» → «Usar los importes de la orden» → «Registrar comprobante» (vuelve a la orden) — `compras-cargar-factura`
- [x] Cancelar una orden: «Más» › «Cancelar la orden» en la fila; en la ficha, «Cancelar la orden» a la vista — `compras-cancelar`
- [x] Eliminar una orden en borrador: «Más» › «Eliminar» → «Eliminar la orden» — `compras-eliminar`

### Facturas y pagos (Cuentas por pagar y Tesorería)
- [x] Registrar un comprobante del proveedor: ficha › «Más» › «Cargar factura o nota» (o «Nuevo comprobante» en Facturas, con el buscador de proveedor) → Factura / Nota de débito / Nota de crédito, número, fecha, «Contado», «A 30 días» o «A 60 días», «Neto», «IVA» → «Registrar comprobante» — `proveedores-registrar-comprobante`
- [x] Pagarle a un proveedor: «Pagar» (fila de Facturas) → lo a favor con «Usar en facturas», importe, medio, «Cuenta de donde sale» (o «Crear otra cuenta»; sin cuentas, «Crear una cuenta» o «Ir a las cuentas de pago») → «Registrar pago de $ …» — `proveedores-registrar-pago`
- [x] Adelantarle dinero: ficha › «Más» › «Adelantar dinero» (o «Más» de Facturas) → importe, medio y cuenta de pago → «Registrar adelanto de $ …» — `proveedores-registrar-anticipo`
- [x] Usar un adelanto en facturas: cuenta corriente › «A favor sin usar» › «Usar en facturas» (o desde «Tenés … a favor» del pago) → «Usar $ …» — `proveedores-aplicar-anticipo`
- [x] Usar una nota de crédito en facturas: el número de la nota → «Usar en facturas» (o desde «Tenés … a favor» del pago) → «Usar $ …» — `proveedores-aplicar-nota-credito`
- [x] Anular un comprobante: el número → «Anular comprobante» → «Motivo de la anulación» → «Confirmar anulación» — `proveedores-anular-comprobante`
- [x] Anular un pago: cuenta corriente › «Movimientos» › el pago («Pago n.º …») → «Anular pago» → motivo → «Confirmar anulación» — `proveedores-anular-pago`
- [x] Anular un adelanto: cuenta corriente › «Movimientos» › el adelanto («Adelanto n.º …») → «Anular adelanto» → motivo → «Confirmar anulación» — `proveedores-anular-anticipo`
- [x] Anular la aplicación de un adelanto: el adelanto → «Facturas a las que se aplicó» › «Anular aplicación» → motivo → «Confirmar anulación» — `proveedores-anular-aplicacion`
- [x] Anular la aplicación de una nota de crédito: la nota → «Anular aplicación» → motivo → «Confirmar anulación» — `proveedores-anular-aplicacion-nc`
- [x] Ver lo que se le debe a los proveedores: «Les debés», «Vencido» y «Vence en 7 días»; «Número o proveedor»; Por pagar / Vencidas / Pagadas / Todas; «Más filtros» (se explica sin abrirlo) — `proveedores-deuda`
- [x] Ver la cuenta corriente de un proveedor: ficha › pestaña «Cuenta corriente» → «Le debés», el período («Últimos 3 meses», «Este año», «Todo», «Desde» y «Hasta»), «Movimientos» con el saldo anterior — `proveedores-cuenta-corriente`
- [x] Imprimir el estado de cuenta: cuenta corriente › el período → «Imprimir estado de cuenta» (para más de una página, antes «Ver todo el período en una página») — `proveedores-imprimir-estado-cuenta`
- [x] Imprimir la orden de pago: cuenta corriente › el pago → «Imprimir orden de pago» — `proveedores-imprimir-orden-pago`
- [x] Ver la antigüedad de la deuda: «Por proveedor» → «Proveedor» → «Ver»; tramos por vencimiento y «A favor sin usar» — `proveedores-antiguedad`
- [x] Ver lo que salió de cada cuenta: «Este mes» / «Mes pasado» / «Desde» y «Hasta»; lo que salió por cuenta; la lista de pagos y adelantos — `tesoreria-consultar`
- [x] Crear una cuenta de pago: «Más» › «Cuentas de pago» › «Nueva cuenta» → «Nombre», «Tipo», «Código» → «Guardar» — `tesoreria-nuevo-origen`
- [x] Cambiar una cuenta de pago: «Más» › «Cuentas de pago» › «Editar» → datos → «Guardar» — `tesoreria-editar-origen`
- [x] Desactivar una cuenta de pago: «Más» › «Cuentas de pago» › «Editar» → desmarcar «Activa» → «Guardar» — `tesoreria-desactivar-origen`
- [x] Eliminar una cuenta de pago: «Más» › «Cuentas de pago» › «Eliminar» (solo sin movimientos) — `tesoreria-eliminar-origen`

## Reportes
- [x] Sacar el reporte de ventas: Hoy / Este mes / Mes anterior / Este año, filtros → «Generar reporte» — `reportes-ventas`
- [x] Exportar el reporte de ventas: «Generar reporte» → «Exportar Excel» / «Exportar PDF» — `reportes-ventas-exportar`
- [x] Ver los márgenes: «Categoría», «Marca» → «Filtrar» — `reportes-margenes`
- [x] Exportar los márgenes: «Exportar Excel» — `reportes-margenes-exportar`
- [x] Ver los umbrales de margen desde Márgenes: «Configurar umbrales» — `reportes-umbrales`
- [x] Ver el IVA de compras y ventas: período, «Tipo de operación», «Alícuota (%)» → «Filtrar» — `reportes-iva`
- [x] Ver las comisiones: período, «Vendedor» → «Filtrar» — `reportes-comisiones`
- [x] Ver la morosidad: totales y antigüedad — `reportes-morosidad`
- [x] Exportar la morosidad: «Excel» / «PDF» — `reportes-morosidad-exportar`
- [x] Ver los movimientos valorizados: período, filtros → «Generar reporte» — `reportes-movimientos`
- [x] Exportar los movimientos valorizados: «Generar reporte» → «Exportar Excel» — `reportes-movimientos-exportar`
- [x] Consultar la valoración de stock: «Buscar», «Limpiar filtros» — `reportes-valoracion`
- [x] Exportar la valoración de stock: «Exportar a Excel» — `reportes-valoracion-exportar`
- [ ] Revisar las diferencias de cambio: «Desde», «Hasta», «Crédito» → «Filtrar»
    - Falta recorrido: No es posible hoy: la pantalla responde 404 mientras el criterio C-13 siga pendiente (solo existe en el laboratorio de dólares). Se arma cuando se habilite
    - Falta pendiente: Recorrido cuando se habilite la pantalla (C-13)
- [ ] Exportar las diferencias de cambio: «Exportar CSV»
    - Falta recorrido: No es posible hoy: la pantalla responde 404 mientras el criterio C-13 siga pendiente (solo existe en el laboratorio de dólares). Se arma cuando se habilite
    - Falta pendiente: Recorrido cuando se habilite la pantalla (C-13)
- [ ] Vincular un comprobante a una diferencia: «Vincular comprobante» → «Tipo», «Número», «Fecha» → «Vincular»
    - Falta recorrido: No es posible hoy: la pantalla responde 404 mientras el criterio C-13 siga pendiente (solo existe en el laboratorio de dólares). Se arma cuando se habilite
    - Falta pendiente: Recorrido cuando se habilite la pantalla (C-13)
- [ ] Quitar un comprobante vinculado: «Quitar» → «Motivo» → «Quitar»
    - Falta recorrido: No es posible hoy: la pantalla responde 404 mientras el criterio C-13 siga pendiente (solo existe en el laboratorio de dólares). Se arma cuando se habilite
    - Falta pendiente: Recorrido cuando se habilite la pantalla (C-13)

## Mercado Libre
- [x] Consultar el panel y el modo: «Modo: Simulación» / «Modo: Real»; «Diagnóstico avanzado» — `mercadolibre-panel`
- [x] Conectar la cuenta: «Conectar Mercado Libre» — `mercadolibre-conectar`
- [ ] Probar la conexión: «Probar conexión» — `mercadolibre-probar-conexion`
    - Falta probada con datos: Parcial — runner 1366 y 390 (integración): se detiene en «La cuenta» en los dos anchos: sin una cuenta de Mercado Libre conectada no hay cuenta que mostrar (conectarla es una cuenta real)
    - Falta pendiente: QA con una cuenta conectada (U-29, aparte)
- [ ] Traer las publicaciones de la cuenta: «Importar publicaciones» — `mercadolibre-importar-publicaciones`
    - Falta probada con datos: Parcial — runner 1366 y 390 (integración): se detiene en «La cuenta» en los dos anchos: sin una cuenta de Mercado Libre conectada no hay cuenta que mostrar (conectarla es una cuenta real)
    - Falta pendiente: QA con una cuenta conectada
- [ ] Desconectar la cuenta: «Desconectar» — `mercadolibre-desconectar`
    - Falta probada con datos: Parcial — runner 1366 y 390 (integración): se detiene en «La cuenta» en los dos anchos: sin una cuenta de Mercado Libre conectada no hay cuenta que mostrar (conectarla es una cuenta real)
    - Falta pendiente: QA con una cuenta conectada
- [x] Sincronizar el stock y el precio: «Previsualizar sync» → «Simular sync» o «Aplicar sync» — `mercadolibre-sincronizar`
- [ ] Vincular una publicación con su producto: «Sin vincular» → el producto → «Vincular» — `mercadolibre-vincular`
    - Falta probada con datos: Parcial — runner 1366 y 390 (integración): se detiene en «Elegí el producto» en los dos anchos: sin una cuenta conectada no hay publicaciones: solo se traen de Mercado Libre o se publican en real
    - Falta pendiente: QA con publicaciones
- [ ] Crear el producto de una publicación: «Crear producto» → «Crear producto y vincular» — `mercadolibre-crear-producto`
    - Falta probada con datos: Parcial — runner 1366 y 390 (integración): se detiene en «Crear producto» en los dos anchos: sin una cuenta conectada no hay publicaciones: solo se traen de Mercado Libre o se publican en real
    - Falta pendiente: QA con publicaciones
- [ ] Desvincular una publicación: «Desvincular producto» — `mercadolibre-desvincular`
    - Falta probada con datos: Parcial — runner 1366 y 390 (integración): se detiene en «Desvincular» en los dos anchos: sin una cuenta conectada no hay publicaciones: solo se traen de Mercado Libre o se publican en real
    - Falta pendiente: QA con publicaciones
- [ ] Pausar o reactivar una publicación: «Pausar publicación» / «Reactivar publicación» — `mercadolibre-pausar`
    - Falta probada con datos: Parcial — runner 1366 y 390 (integración): se detiene en «Abrí la publicación» en los dos anchos: sin una cuenta conectada no hay publicaciones: solo se traen de Mercado Libre o se publican en real
    - Falta pendiente: QA con publicaciones
- [ ] Cambiar el título, el precio o el stock: pestaña «Editar» → «Guardar cambios» — `mercadolibre-editar-publicacion`
    - Falta probada con datos: Parcial — runner 1366 y 390 (integración): se detiene en «Abrí la publicación» en los dos anchos: sin una cuenta conectada no hay publicaciones: solo se traen de Mercado Libre o se publican en real
    - Falta pendiente: QA con publicaciones (U-23, aparte)
- [ ] Finalizar una publicación: «Finalizar (irreversible)» — `mercadolibre-finalizar`
    - Falta probada con datos: Parcial — runner 1366 y 390 (integración): se detiene en «Abrí la publicación» en los dos anchos: sin una cuenta conectada no hay publicaciones: solo se traen de Mercado Libre o se publican en real
    - Falta pendiente: QA con publicaciones
- [ ] Cambiar las fotos de una publicación: pestaña «Fotos» → «Aplicar fotos» — `mercadolibre-aplicar-fotos`
    - Falta probada con datos: Parcial — runner 1366 y 390 (integración): se detiene en «Abrí la publicación» en los dos anchos: sin una cuenta conectada no hay publicaciones: solo se traen de Mercado Libre o se publican en real
    - Falta pendiente: QA con publicaciones (U-23, aparte)
- [x] Crear un borrador: el producto → «Crear borrador» — `mercadolibre-crear-borrador`
- [x] Completar y validar un borrador: «Guardar borrador», «Validar», «Simular publicación» — `mercadolibre-preparar-borrador`
- [x] Descartar un borrador: «Descartar» — `mercadolibre-descartar-borrador`
- [x] Traer las órdenes recientes: «Importar recientes» — `mercadolibre-importar-ordenes`
- [ ] Crear la venta de una orden: «Crear venta» (descuenta stock) — `mercadolibre-orden-a-venta`
    - Falta probada con datos: Parcial — runner 1366 y 390 (integración): se detiene en «Abrí la orden» en los dos anchos: sin publicaciones vinculadas no se pueden simular órdenes
    - Falta pendiente: QA del recorrido con una orden pendiente
- [ ] Ignorar una orden: «Ignorar» — `mercadolibre-orden-ignorar`
    - Falta probada con datos: Parcial — runner 1366 y 390 (integración): se detiene en «Abrí la orden» en los dos anchos: sin publicaciones vinculadas no se pueden simular órdenes
    - Falta pendiente: QA con una orden pendiente
- [ ] Actualizar el envío de una orden: «Actualizar envío» — `mercadolibre-orden-envio`
    - Falta probada con datos: Parcial — runner 1366 y 390 (integración): se detiene en «Abrí la orden» en los dos anchos: sin publicaciones vinculadas no se pueden simular órdenes
    - Falta pendiente: QA con una orden
- [ ] Registrar en caja lo acreditado: «Neto real acreditado» → «Registrar en caja» — `mercadolibre-orden-registrar-caja`
    - Falta probada con datos: Parcial — runner 1366 y 390 (integración): se detiene en «Abrí la orden» en los dos anchos: sin publicaciones vinculadas no se pueden simular órdenes
    - Falta pendiente: QA con una orden con venta
- [ ] Resolver una devolución: «Decisión de devolución» → «Resolver» — `mercadolibre-orden-devolucion`
    - Falta probada con datos: Parcial — runner 1366 y 390 (integración): se detiene en «Abrí la orden» en los dos anchos: sin publicaciones vinculadas no se pueden simular órdenes
    - Falta pendiente: QA con una devolución
- [ ] Responder una pregunta: «Responder» → «Responder en ML» o «Simular respuesta» — `mercadolibre-responder-pregunta`
    - Falta probada con datos: Parcial — runner 1366 y 390 (integración): se detiene en «Responder» en los dos anchos: sin publicaciones ni órdenes no se pueden simular preguntas
    - Falta pendiente: QA con una pregunta pendiente
- [ ] Responder un mensaje: «Ver conversación en la orden» → «Responder en ML» o «Simular respuesta» — `mercadolibre-responder-mensaje`
    - Falta probada con datos: Parcial — runner 1366 y 390 (integración): se detiene en «La conversación» en los dos anchos: sin órdenes no se pueden simular mensajes
    - Falta pendiente: QA con un mensaje
- [x] Simular un aumento de precios: «Nuevo lote» → «Simular lote» — `mercadolibre-simular-aumento`
- [x] Aplicar un lote: «Aplicar» — `mercadolibre-aumento-aplicar`
- [x] Cancelar un lote: «Cancelar» — `mercadolibre-aumento-cancelar`
- [ ] Revertir un lote aplicado: «Motivo del rollback» → «Revertir» — `mercadolibre-aumento-revertir`
    - Falta probada con datos: Parcial — runner 1366 y 390 (integración): se detiene en «Revertir» en los dos anchos: hace falta un lote aplicado, y sus artículos salen de las publicaciones de una cuenta conectada
    - Falta pendiente: QA con un lote aplicado
- [x] Configurar el canal: «Cuenta», «Precios y stock», «Automatización» → «Guardar configuración» — `mercadolibre-guardar-configuracion`
- [x] Importar el catálogo de categorías: «Importar catálogo» — `mercadolibre-importar-catalogo`
- [x] Pasar a modo real: «Revisar y pasar a modo real» → «Activar modo real» — `mercadolibre-activar-modo-real`
- [ ] Volver a simulación: el motivo → «Volver a simulación» — `mercadolibre-volver-simulacion`
    - Falta probada con datos: Parcial — runner 1366 y 390 (integración): se detiene en «El motivo» en los dos anchos: el «Motivo» aparece solo en modo real, que necesita una cuenta conectada
    - Falta pendiente: QA en modo real

## Dólar (Moneda)
- [x] Ver qué dólar usa el sistema y si está al día — `moneda-cotizaciones`
- [x] Actualizar la cotización: «Actualizar ahora» — `moneda-actualizar`, `moneda-cotizaciones`
- [x] Cargar la cotización a mano: «Cargar a mano» → compra y venta, «¿Hasta cuándo se usa?», motivo → «Usar este valor» — `moneda-cargar-a-mano`, `moneda-cotizaciones`
- [x] Quitar el valor cargado a mano: «Quitar el valor a mano» — `moneda-quitar-manual`, `moneda-cotizaciones`
- [x] Resolver un valor por revisar: «Hay un valor por revisar» → «Revisar» → aceptarlo o no — `moneda-revisar-valor`, `moneda-cotizaciones`
- [x] Cambiar la actualización automática: frecuencia, vigencia y variación que pide revisión → «Cambiar» → «Guardar» — `moneda-automatica`, `moneda-cotizaciones`
- [x] Fijar el tope del vuelto en dólares billete, con motivo: «Cambiar» → «El vuelto tiene que ser menor a», «Motivo del cambio» → «Guardar» — `moneda-vuelto`, `moneda-cotizaciones`
- [x] Pasar los precios a dólares: «Pasar los precios a dólares» → otra vez «Pasar los precios a dólares» — `moneda-pasar-a-dolares`, `moneda-cotizaciones`
- [x] Volver a precios en pesos: «Dejar de seguir al dólar» › «Volver a precios en pesos» → otra vez «Volver a precios en pesos» — `moneda-volver-a-pesos`, `moneda-cotizaciones`
- [x] Recuperar el estado anterior si se confirmó por error: «Ver importes» → «¿Se confirmó por error? Recuperar el estado anterior» — `moneda-recuperar`
- [x] Elegir qué pasa con los precios cuando cambia el dólar: «Cuando cambia el dólar» → «Cambiar» → «¿Qué pasa con los precios?» → «Guardar» — `moneda-cuando-cambia`, `moneda-cotizaciones`
- [x] Actualizar los precios al dólar de hoy: «Actualizar los precios al dólar de hoy» → otra vez «Actualizar los precios al dólar de hoy» — `moneda-actualizar-precios`, `moneda-cotizaciones`
- [x] Ver los cambios de precios hechos, también los hechos solos: «Cambios de precios por el dólar» → «Ver importes» — `moneda-ver-cambios-precios`
- [x] Consultar el historial y las consultas a la fuente: «Todas» / «Oficial» / «Blue», «Columnas», «Más viejas», «Consultas a la fuente» — `moneda-ver-historial`, `moneda-cotizaciones`
- [x] Entender las tres monedas y pactar una venta en dólares: «Moneda de la venta», «Moneda de cobro», «Pactar en dólares» — `moneda-pactar-venta`

## Configuración
- [ ] Ver qué falta configurar: menú del usuario › «Configuración» (Inicio) → «Configurar» — `configuracion-inicio`
    - Falta probada sin datos: Pendiente: no depende de datos, falta la corrida sin datos
    - Falta pendiente: correr `ayuda:recorridos` sin datos
- [x] Agregar un medio de pago: «Agregar medio» → «Guardar» — `configuracion-agregar-medio`
- [x] Cambiar un medio de pago: «Editar medio» → «Guardar» — `configuracion-editar-medio`
- [x] Eliminar un medio de pago: «Editar medio» → «Eliminar» — `configuracion-eliminar-medio`
- [x] Agregar una tarjeta: «Agregar tarjeta» → «Guardar» — `configuracion-agregar-tarjeta`
- [x] Cambiar una tarjeta: «Editar tarjeta» → «Guardar» — `configuracion-editar-tarjeta`
- [x] Quitar una tarjeta: «Editar tarjeta» → «Quitar» — `configuracion-quitar-tarjeta`
- [x] Agregar cuotas: «Agregar cuotas» («Cantidad de cuotas», «¿Qué se cobra?», «Porcentaje») → «Guardar» — `configuracion-agregar-cuotas`
- [x] Cambiar unas cuotas: «Editar» → «Guardar» — `configuracion-editar-cuotas`
- [x] Cambiar todas las cuotas de una tarjeta juntas: «Editar cuotas» («¿Qué se cobra?», «Porcentaje» en cada fila) → «Guardar» — `configuracion-editar-cuotas-juntas`
- [x] Quitar unas cuotas: «Editar» → «Quitar» — `configuracion-quitar-cuotas`
- [x] Volver a usar una tarjeta o unas cuotas: «Quitado» → «Volver a usar» — `configuracion-volver-a-usar`
- [x] Fijar los precios de envíos y armados: «Precio al cliente», «Costo», «Se ofrece» → «Guardar precios» — `configuracion-envios`
- [x] Fijar los márgenes de rentabilidad: «Margen bajo: menos de», «Margen alto: desde» → «Guardar» — `configuracion-margenes`
- [x] Agregar un plan de crédito: «Agregar un plan» → «Agregar el plan» — `configuracion-credito-plan`
- [x] Cambiar el recargo general y los gastos: «Recargo general y gastos» → «Guardar cambios» — `configuracion-credito-recargo`
- [x] Cambiar el límite de crédito por puntaje: «Límite de crédito por puntaje» → «Guardar cambios» — `configuracion-credito-limites`
- [x] Agregar un perfil de cliente: «Perfiles de clientes» → «Agregar un perfil» → «Agregar el perfil» — `configuracion-credito-perfil-agregar`
- [x] Cambiar un perfil de cliente: «Perfiles de clientes» → «Cambiar» → «Guardar el perfil» — `configuracion-credito-perfil-cambiar`
- [x] Pedir referencias del cliente: «Referencias del cliente» → «Guardar cambios» — `configuracion-credito-referencias`
- [x] Cambiar los colores de la cuota al simular: «Colores de la cuota al simular» → «Guardar cambios» — `configuracion-credito-colores`
- [x] Cambiar el recargo por atraso: «Recargo por atraso» → «Cambiar» → «Guardar el recargo» — `configuracion-credito-atraso`
- [x] Permitir créditos en dólares: «Créditos en dólares» → «Permitir» / «Dejar de otorgar» — `configuracion-credito-dolares`
- [x] Admitir dólares en un plan: «Admitir dólares» / «Dejar solo en pesos» — `configuracion-credito-dolares-plan`
- [x] Cambiar el recargo y los gastos en dólares: «Cambiar recargo y gastos» → «Guardar» — `configuracion-credito-dolares-condiciones`
- [x] Cambiar la plantilla del contrato: «Plantilla del contrato» → «Guardar plantilla» — `configuracion-contrato-plantilla`
- [ ] Crear una plantilla de contrato: «Todas las plantillas» → «Nueva plantilla» (Nombre y vigencia, Datos del vendedor, Texto del contrato y Texto del pagaré, a la vista) → «Crear plantilla» — `configuracion-contrato-credito`
    - Falta probada sin datos: Pendiente: cambió el recorrido, falta la corrida sin datos
    - Falta pendiente: correr `ayuda:recorridos` sin datos
- [ ] Cambiar una plantilla de contrato: «Editar» → «Guardar cambios» — `configuracion-contrato-editar`
    - Falta probada sin datos: Pendiente: cambió el recorrido, falta la corrida sin datos
    - Falta pendiente: correr `ayuda:recorridos` sin datos
- [x] Desactivar o activar una plantilla de contrato: «Desactivar» / «Activar» — `configuracion-contrato-activar`
- [x] Aplicar la plantilla al contrato impreso: «Aplicar al impreso» — `configuracion-contrato-aplicar`
- [x] Configurar el vencimiento de las ventas a crédito sin confirmar: «Cancelar a los» → «Guardar»; «Qué pasaría hoy» — `configuracion-credito-sin-confirmar`
- [x] Configurar la mora: «Plazos» y «Revisión de cuotas» → «Guardar cambios» — `configuracion-mora`
- [x] Recalcular los puntajes: «Ver qué cambiaría» → «Aplicar» — `configuracion-recalcular-puntajes`
- [x] Fijar cada cuánto se avisa revisar los datos del cliente: «Avisar cada», «Guardar» — `configuracion-datos-cliente`
- [x] Cambiar los prefijos de numeración: «Volver al original», «Guardar prefijos» — `configuracion-prefijos`
- [x] Crear una plantilla de documento: «Nueva plantilla» → «Guardar plantilla» — `configuracion-doc-plantilla-nueva`
- [x] Cambiar el texto de un documento: «Editar» → «Guardar plantilla» — `configuracion-doc-plantilla-editar`
- [x] Volver a un texto anterior: «Versiones anteriores» → «Volver a este texto» — `configuracion-doc-plantilla-version`
- [x] Desactivar o activar una plantilla de documento: «Más» › «Desactivar» / «Activar» — `configuracion-doc-plantilla-activar`
- [x] Crear una regla de documento: «Nueva regla» → «Guardar regla» — `configuracion-doc-regla-nueva`
- [x] Cambiar una regla de documento: «Editar» → «Guardar regla» — `configuracion-doc-regla-editar`
- [x] Desactivar o activar una regla: «Más» › «Desactivar» / «Activar» — `configuracion-doc-regla-activar`
- [x] Eliminar una regla: «Más» › «Eliminar» — `configuracion-doc-regla-eliminar`
- [x] Crear un paquete de documentos: «Nuevo paquete» → «Guardar paquete» — `configuracion-doc-paquete-nuevo`
- [x] Cambiar un paquete de documentos: «Editar» → «Guardar paquete» — `configuracion-doc-paquete-editar`
- [x] Crear un tipo de documento: «Tipos de documento» → «Nuevo tipo» → «Guardar tipo» — `configuracion-doc-tipo-nuevo`
- [x] Cambiar un tipo de documento: «Editar» → «Guardar tipo» — `configuracion-doc-tipo-editar`
- [x] Cargar los datos de la empresa: «Datos y documentos» › «Datos de la empresa» → «Guardar datos» — `configuracion-doc-empresa`
- [x] Buscar un dato para los documentos: editor de una plantilla › «Ver cómo se usan» — `configuracion-doc-variables`
- [ ] Revisar y corregir la calidad de datos: filtros, descargar, corregir con planilla, localidades
    - Falta recorrido: No requiere: afecta a muchos registros a la vez (sin cambios: la guía y la pantalla son de Clientes)

## Usuarios y Seguridad (piloto, Etapa 2)
- [x] Crear un usuario — `seguridad-crear-usuario`
- [x] Editar un usuario — `seguridad-editar-usuario`
- [x] Bloquear y desbloquear un usuario — `seguridad-bloquear-usuario`, `seguridad-desbloquear-usuario`
- [x] Resetear la contraseña — `seguridad-resetear-contrasena`
- [x] Dar de baja y reactivar un usuario — `seguridad-eliminar-usuario`, `seguridad-desactivar-usuario`, `seguridad-reactivar-usuario`
- [x] Ver el detalle de un usuario y confirmar su email — `seguridad-confirmar-email`, `seguridad-ver-usuario`
- [x] Actuar sobre varios usuarios marcados: «Activar», «Desactivar», «Bloquear», «Asignar rol», «Cambiar sucursal», «Limpiar selección» — `seguridad-varios-bloquear`, `seguridad-varios-activar`
- [x] Crear, editar o duplicar un rol — `seguridad-crear-rol`, `seguridad-editar-rol`, `seguridad-duplicar-rol`
- [x] Activar, desactivar o eliminar un rol — `seguridad-estado-rol`, `seguridad-eliminar-rol`
- [x] Asignar permisos a un rol — `seguridad-permisos-rol`
- [x] Copiar y comparar permisos — `seguridad-copiar-permisos`, `seguridad-comparar-roles`
- [x] Consultar la auditoría — `seguridad-auditoria`

## Ingreso y Mi perfil (Identity)
- [ ] Iniciar sesión
    - Falta recorrido: No es posible: sin sesión no hay centro de ayuda (`Login.cshtml`, `Layout = null`)
- [ ] Aceptar los términos en el primer ingreso
    - Falta recorrido: No es posible: la página es `Login.cshtml` (`Layout = null`), sin la barra de arriba ni el centro de ayuda
- [ ] Saber por qué no podés entrar
    - Falta recorrido: No es posible: sin sesión no hay centro de ayuda (`Login.cshtml` y `Lockout.cshtml`, `Layout = null`)
- [ ] Entender el acceso denegado
    - Falta recorrido: No es posible: la pantalla aparece sola cuando falta un permiso; no se llega a ella desde un botón
- [x] Cambiar el teléfono en «Mi perfil» — `cuenta-mi-perfil`
- [x] Cerrar sesión: tu nombre › «Cerrar sesión» — `cuenta-cerrar-sesion`
