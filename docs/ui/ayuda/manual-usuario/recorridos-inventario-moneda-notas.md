# Recorridos de Inventario y del dólar: notas de la tanda `task/rec-inventario`

Decisión del 2026-12-30: cada función del manual tiene su recorrido. Esta tanda cubre las secciones «7. Inventario» y «11. Dólar
(Moneda)» de `cobertura.md`, salvo la fila de planillas, que va con la guía común. Fuentes: `Helpers/Ayuda/Modulos/AyudaInventario.cs`,
`Helpers/Ayuda/Modulos/AyudaMoneda.cs` y las vistas de cada pantalla, donde solo se agregaron atributos `data-ayuda-ancla`.

- **Recorridos nuevos:** 53 (39 de Inventario y 14 del dólar).
- **Recorridos cambiados:** 4. `inventario-cargar-producto`, `inventario-ajustar-stock`, `inventario-crear-lista` e
  `inventario-simular-lote` ahora declaran `PermisosTarea`. Sus pasos no cambiaron.
- **Títulos:** se cambiaron dos después de la primera pasada del runner, porque repetían el título de su primer paso y el runner no podía
  reconocer el aviso «No encuentro…»:
  - el del recorrido de aumentar precios;
  - el del paso que abre la vista previa del dólar.
- **`PermisosTarea` exige todos los permisos de la lista** (cambio del coordinador). Las listas de dos son pares que la pantalla pide
  juntos:
  - `movimientos.view` + `movimientos.create` (`PuedeAjustarStock`, `Helpers/PermissionHelper.cs:53`);
  - `ordenescompra.view` + `ordenescompra.create` (`PuedeGenerarOrdenCompra`, `PermissionHelper.cs:60`);
  - `productos.update` + `precios.apply` (el ítem «Cambiar precio», `Views/Catalogo/_Productos.cshtml:138`).
- **Uno u otro:** ningún caso. Ninguna pantalla de inicio ni acción de estas tareas usa `AccionAlternativa`.

Abreviaturas de los pasos:

| Letra | Significa |
|---|---|
| **T** | Tocar |
| **C** | Completar |
| **M** | Mirar |
| (N) | Navega a otra vista de la misma pantalla |
| (P) | El recorrido sigue en otra pantalla |

## Recorridos

Los resultados son del runner a 1366 px, con la copia corregida que se explica en «Runner».

| Resultado | Qué quiere decir |
|---|---|
| **Completo** | El recorrido se hizo de punta a punta. |
| **Sin datos** | El recorrido llega al paso que necesita un dato que la base sintética no tiene, avisa «No encuentro…» y termina. |
| **No se ofrece** | El usuario `administrador` de la base sintética no tiene el permiso, y ninguna guía le muestra el recorrido. No se cambió ningún permiso. |

### Inventario

| Clave | Título | Guía | Empieza en | Pasos | PermisosTarea | Runner 1366 |
|---|---|---|---|---|---|---|
| `inventario-cargar-producto` (cambiado) | Cargar un producto | cargar-un-producto (principal) | `Catalogo/Index` | sin cambios | `productos.create` | completo |
| `inventario-editar-producto` | Modificar un producto | cargar-un-producto | `Catalogo/Index` | C buscar · T «Editar» · C lo esencial · C costo y precio · C stock y estado · M guardar | `productos.update` | completo |
| `inventario-cambiar-comision` | Cambiar la comisión de un producto | cargar-un-producto | `Catalogo/Index` | C buscar · T % de «Comisión» · C «Comisión del vendedor» · M guardar | `productos.update` | completo |
| `inventario-destacar-producto` | Destacar un producto | cargar-un-producto | `Catalogo/Index` | C buscar · M estrella. La estrella guarda al tocarla, así que el recorrido no la toca. | `productos.update` | completo |
| `inventario-desactivar-producto` | Dejar de vender un producto | cargar-un-producto | `Catalogo/Index` | C buscar · T «Editar» · C «Activo» (en el grupo de stock) · M guardar | `productos.update` | completo |
| `inventario-eliminar-producto` | Eliminar un producto | cargar-un-producto | `Catalogo/Index` | C buscar · T «Más» · M «Eliminar producto…» | `productos.delete` | completo |
| `inventario-cambiar-precio` | Cambiar el precio de un producto | cambiar-precio-de-un-producto (principal) | `Catalogo/Index` | C buscar · T «Más» · T «Cambiar precio» · C precio · M guardar | `productos.update` + `precios.apply` | completo |
| `inventario-revertir-precio` | Volver al precio anterior | cambiar-precio-de-un-producto | `Catalogo/Index` | C buscar · T nombre · T «Cambios de precio» · M lista con «Revertir» | `precios.revert` | completo hasta la lista. La base no tiene cambios de precio, así que «Revertir» no se vio. |
| `inventario-aumentar-precios` | Aumentar los precios de varios productos | aumentar-precios (principal) | `Catalogo/Index` | T «Aumentar precios» · C alcance · C cuánto · M «Ver cómo quedan» | `precios.simulate` | completo |
| `inventario-publicar-ml` | Crear un borrador en Mercado Libre | producto-a-mercado-libre (principal) | `Catalogo/Index` | C buscar · T «Más» · M «Crear borrador en Mercado Libre…» | `mercadolibre.sync` | completo |
| `inventario-agregar-unidades` | Cargar unidades con número de serie | unidades-con-numero-de-serie (principal) | `Catalogo/Index` | C buscar · T «Más» · T «Stock y unidades» (P) · T «Gestionar unidades» (P) · T «Agregar unidades» · C carga | `productos.update` | sin datos: no hay productos con número de serie |
| `inventario-gestionar-unidad` | Cambiar el estado de una unidad | unidades-con-numero-de-serie | `Catalogo/Index` | los 4 primeros pasos de `inventario-agregar-unidades` · T «Gestionar» · C qué hacer | `productos.update` | sin datos: no hay productos con número de serie |
| `inventario-conciliar-stock` | Conciliar el stock con las unidades | unidades-con-numero-de-serie | `Catalogo/Index` | los 4 primeros pasos de `inventario-agregar-unidades` · T «Conciliar stock» · M stock y unidades | `productos.update` | sin datos: no hay productos con número de serie |
| `inventario-trazabilidad` | Activar o desactivar el número de serie | unidades-con-numero-de-serie | `Catalogo/Index` | C buscar · T «Editar» · T «Cambiar en Trazabilidad» (P) · M activar o desactivar | `productos.update` | completo |
| `inventario-agregar-unidades-fisicas` | Agregar unidades sin número de serie | unidades-con-numero-de-serie | `Catalogo/Index` | C buscar · T «Más» · T «Stock y unidades» (P) · T «Unidades físicas» · C «Agregar unidades físicas» | `productos.update` | completo |
| `inventario-buscar-unidad` | Buscar una unidad por su número | unidades-con-numero-de-serie | `MovimientoStock/Index` | T «Unidades físicas» (P) · C filtros | `productos.view` | completo |
| `inventario-ver-movimientos` | Ver los movimientos del stock | ajustar-stock | `MovimientoStock/Index` | C filtrar · M tabla · T «Historial» (P) · C filtros · M «Imprimir / PDF» | — | completo |
| `inventario-ajustar-stock` (cambiado) | Ajustar el stock | ajustar-stock (principal) | `Catalogo/Index` | sin cambios | `movimientos.view` + `movimientos.create` | completo |
| `inventario-alerta-ajustar` | Reponer el stock de una alerta | alertas-de-stock (principal) | `AlertaStock/Index` | T «Pendientes» (N) · T «Ajustar stock» · C qué pasó · C cantidad · C motivo · M registrar | `movimientos.view` + `movimientos.create` | completo |
| `inventario-alerta-resolver` | Resolver una alerta | alertas-de-stock | `AlertaStock/Index` | T «Pendientes» (N) · M «Resolver» | `stock.adjust` | completo |
| `inventario-alerta-orden-compra` | Generar una orden de compra desde una alerta | alertas-de-stock | `AlertaStock/Index` | T «Pendientes» (N) · T «Más» · M «Generar orden de compra» | `ordenescompra.view` + `ordenescompra.create` | completo |
| `inventario-alerta-en-proceso` | Marcar una alerta en proceso | alertas-de-stock | `AlertaStock/Index` | T «Pendientes» (N) · T «Más» · M «Marcar en proceso» | `stock.adjust` | completo |
| `inventario-alerta-ignorar` | Ignorar una alerta | alertas-de-stock | `AlertaStock/Index` | T «Pendientes» (N) · T «Más» · M «Ignorar…» | `stock.adjust` | completo |
| `inventario-alertas-generar` | Generar las alertas ahora | alertas-de-stock | `AlertaStock/Index` | T «Más» · M «Generar alertas ahora» | `stock.adjust` | completo |
| `inventario-crear-categoria` | Crear una categoría | categorias-y-marcas (principal) | `Catalogo/Index` | T «Categorías y marcas» (N) · T «Nueva categoría» · C datos · C opciones · M guardar | `categorias.create` | completo |
| `inventario-editar-categoria` | Editar una categoría | categorias-y-marcas | `Catalogo/Index` | T pestaña (N) · T «Editar» · C datos · C «Activa» · M guardar | `categorias.update` | completo |
| `inventario-eliminar-categoria` | Eliminar una categoría | categorias-y-marcas | `Catalogo/Index` | T pestaña (N) · T «Más» · M «Eliminar…» | `categorias.delete` | completo |
| `inventario-crear-marca` | Crear una marca | categorias-y-marcas | `Catalogo/Index` | T pestaña (N) · T «Marcas» (N) · T «Nueva marca» · C datos · M guardar | `marcas.create` | completo |
| `inventario-editar-marca` | Editar una marca | categorias-y-marcas | `Catalogo/Index` | T pestaña (N) · T «Marcas» (N) · T «Editar» · C datos · C «Activa» · M guardar | `marcas.update` | completo |
| `inventario-eliminar-marca` | Eliminar una marca | categorias-y-marcas | `Catalogo/Index` | T pestaña (N) · T «Marcas» (N) · T «Más» · M «Eliminar…» | `marcas.delete` | completo |
| `inventario-crear-lista` (cambiado) | Crear una lista de precios | listas-de-precios (principal) | `ListaPrecio/Index` | sin cambios | `precios.create` | completo |
| `inventario-editar-lista` | Editar una lista de precios | listas-de-precios | `ListaPrecio/Index` | T «Editar» (P) · C datos · C precio sugerido · M «Guardar cambios» | `precios.update` | sin datos: no hay listas |
| `inventario-baja-lista` | Dar de baja una lista de precios | listas-de-precios | `ListaPrecio/Index` | T «Más» · M «Dar de baja…» | `precios.delete` | sin datos: no hay listas |
| `inventario-fijar-precio` | Fijar el precio de un producto en una lista | listas-de-precios | `ListaPrecio/Index` | T «Precios» (P) · C «Buscar» · T «Fijar precio» (P) · C precio · M «Fijar precio» | `precios.apply` | sin datos: no hay listas |
| `inventario-historial-precios` | Ver el historial de precios de un producto | listas-de-precios | `ListaPrecio/Index` | T «Precios» (P) · C «Buscar» · T «Historial» (P) · M «Exportar Excel» (opcional) · M cambios | — | sin datos: no hay listas |
| `inventario-simular-lote` (cambiado) | Simular un cambio de precios por lotes | cambios-por-lotes (principal) | `CambiosPrecios/Index` | sin cambios | `precios.simulate` | sin datos acá: no hay listas. Con una lista había dado «Sí — QA-t5». |
| `inventario-autorizar-lote` | Aprobar o rechazar un lote | cambios-por-lotes | `CambiosPrecios/Index` | T «Simulados» (N) · T lote (P) · T «Autorizar» (P) · C «Aprobar lote» · M «Rechazar lote» | `precios.approve` | sin datos: no hay lotes |
| `inventario-aplicar-lote` | Aplicar un lote aprobado | cambios-por-lotes | `CambiosPrecios/Index` | T «Aprobados» (N) · T lote (P) · T «Aplicar precios» (P) · C vigencia · M aplicar | `precios.apply` | sin datos: no hay lotes |
| `inventario-revertir-lote` | Revertir un lote aplicado | cambios-por-lotes | `CambiosPrecios/Index` | T «Aplicados» (N) · T lote (P) · T «Revertir» (P) · C «Motivo de la reversión» · M revertir | `precios.revert` | sin datos: no hay lotes |
| `inventario-cancelar-lote` | Cancelar un lote simulado | cambios-por-lotes | `CambiosPrecios/Index` | T «Simulados» (N) · T lote (P) · M «Cancelar lote» | `precios.approve` | sin datos: no hay lotes |
| `inventario-usd-producto` | Cambiar los dólares de un producto | precios-dolares-por-producto (principal) | `PreciosDolares/Index` | C «Buscar» · T «Editar» (P) · C «Precio y costos base» | `precios.apply` | sin datos: el ERP está en pesos y la pantalla no muestra las secciones |
| `inventario-usd-listas` | Cambiar los dólares de un producto en una lista | precios-dolares-por-producto | `PreciosDolares/Index` | C «Buscar» · T «Editar» (P) · C «Precios de lista vigentes» | `precios.apply` | sin datos: el ERP está en pesos y la pantalla no muestra las secciones |
| `inventario-usd-servicios` | Cambiar el envío y el armado en dólares | precios-dolares-por-producto | `PreciosDolares/Index` | M «Envío y armado» · C precios | `configuracion.update` | no se ofrece: falta `configuracion.update` |

### Dólar

| Clave | Título | Guía | Empieza en | Pasos | PermisosTarea | Runner 1366 |
|---|---|---|---|---|---|---|
| `moneda-actualizar` | Actualizar la cotización | actualizar-cotizacion | `ConfiguracionMoneda/Index` | T «Dólar de hoy» (N) · M dólar vigente · M «Actualizar ahora» | `moneda.updaterate` | completo |
| `moneda-cargar-a-mano` | Cargar el dólar a mano | actualizar-cotizacion | `ConfiguracionMoneda/Index` | T «Dólar de hoy» (N) · T «Cargar a mano» · C compra y venta · C «¿Hasta cuándo se usa?» · C motivo · M «Usar este valor» | `moneda.updaterate` | completo |
| `moneda-quitar-manual` | Dejar de usar el dólar cargado a mano | actualizar-cotizacion | `ConfiguracionMoneda/Index` | T «Dólar de hoy» (N) · M dólar vigente · M «Quitar el valor a mano» | `moneda.updaterate` | sin datos: no hay un valor cargado a mano vigente |
| `moneda-revisar-valor` | Revisar un dólar que cambió de golpe | actualizar-cotizacion | `ConfiguracionMoneda/Index` | T «Dólar de hoy» (N) · M aviso · T «Revisar» · M datos · M «Aceptar este valor» / «Cerrar sin aceptar» | `moneda.updaterate` | completo (la base tiene un valor por revisar) |
| `moneda-automatica` | Cambiar la actualización automática | automatica-y-vuelto (principal) | `ConfiguracionMoneda/Index` | T «Ajustes» (N) · M sección · T «Cambiar» · C valores · M «Guardar» | `moneda.configure` | no se ofrece: falta `moneda.configure` |
| `moneda-vuelto` | Cambiar el tope del vuelto en dólares | automatica-y-vuelto | `ConfiguracionMoneda/Index` | T «Ajustes» (N) · M sección · T «Cambiar» · C tope · C «Motivo del cambio» · M «Guardar» | `moneda.configure` | no se ofrece: falta `moneda.configure` |
| `moneda-pasar-a-dolares` | Pasar los precios a dólares | precios-en-dolares (principal) | `ConfiguracionMoneda/Index` | T «Precios en dólares» (N) · T «Pasar los precios a dólares» (P) · M «Qué se va a hacer» · M importes · C confirmar con «Activar la dolarización» | `moneda.activate` | no se ofrece: falta `moneda.activate` |
| `moneda-volver-a-pesos` | Volver a precios en pesos | precios-en-dolares | `ConfiguracionMoneda/Index` | los pasos de `moneda-pasar-a-dolares`, con «Volver a precios en pesos» y «Revertir a pesos» | `moneda.activate` | no se ofrece: falta `moneda.activate` |
| `moneda-recuperar` | Recuperar los precios de antes de un cambio | precios-en-dolares | `ConfiguracionMoneda/Index` | T «Precios en dólares» (N) · T «Ver importes» (P) · T «¿Se confirmó por error? Recuperar el estado anterior» (P) · M «Cómo va a quedar» · C confirmar | `moneda.activate` | no se ofrece: falta `moneda.activate` |
| `moneda-cuando-cambia` | Elegir qué pasa con los precios cuando cambia el dólar | cuando-cambia-el-dolar (principal) | `ConfiguracionMoneda/Index` | T «Precios en dólares» (N) · T «Cambiar» · C «¿Qué pasa con los precios?» · M «Guardar» | `moneda.configure` | no se ofrece: falta `moneda.configure` |
| `moneda-actualizar-precios` | Actualizar los precios al dólar de hoy | cuando-cambia-el-dolar | `ConfiguracionMoneda/Index` | los pasos de `moneda-pasar-a-dolares`, con «Actualizar los precios al dólar de hoy» y «Aplicar la cotización» | `moneda.revalue` | no se ofrece: falta `moneda.revalue` |
| `moneda-ver-cambios-precios` | Ver los cambios de precios por el dólar | cuando-cambia-el-dolar | `ConfiguracionMoneda/Index` | T «Precios en dólares» (N) · M «Cambios de precios por el dólar» · T «Ver importes» (P) · M importes | — | no se ofrece: la guía se ve con `moneda.revalue` o `moneda.configure`, y el administrador no tiene ninguno |
| `moneda-ver-historial` | Ver el historial del dólar | historial-del-dolar (principal) | `ConfiguracionMoneda/Index` | T «Historial» (N) · M cotizaciones · T «Consultas a la fuente» · M consultas | — | completo |
| `moneda-pactar-venta` | Hacer una venta en dólares | tres-monedas (principal) | `Venta/Create` | C productos · C «Moneda de la venta» · C forma de pago · M total · M «Completar después» | `ventas.pactardolares` | no se ofrece: falta `ventas.pactardolares` |

**`moneda-ver-historial` va más allá de la ficha.** La ficha dejaba el historial con el recorrido de la pantalla. Se agregó igual por dos
motivos:

- la guía historial-del-dolar no tenía ningún «Mostrame cómo hacerlo»;
- el recorrido de la pantalla pertenece a otra guía, actualizar-cotizacion.

**`moneda-pactar-venta` usa solo anclas que Nueva venta ya tenía.** El bloque «Moneda de la venta» no tiene un `data-ayuda-ancla` propio,
así que el recorrido señala su texto de ayuda, `#cotizacion-moneda-ayuda`. Ver «Para el coordinador».

## Filas de `cobertura.md` reescritas

Columna «Verificado»: **Sí — runner 1366** es un valor nuevo, que hay que sumar a la leyenda. Quiere decir que se cumplieron estas
condiciones:

- **Recorrido:** el runner `e2e-ayuda/recorridos.spec.js`, con los arreglos de «Runner», lo hizo de punta a punta a 1366 px en la
  instancia sintética `:5363` (base `TheBury_recinventario_Preview`, 2026-12-30), sin escribir, elegir, guardar ni confirmar nada.
- **Nombres:** los que cita el artículo los verifica `AyudaRotulosTests`.
- **Artículo:** su texto completo no se comparó paso por paso con la pantalla.

En las filas de la sección 11 con «Pantalla: Sí — QA-t5; recorrido de tarea: P-cat», el paso del recorrido de pantalla ya estaba
verificado y el recorrido de tarea nuevo todavía no.

### 7. Inventario › Productos

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Buscar y consultar un producto: «Buscar», «Más filtros», Activos / Stock bajo / Agotados / Inactivos, «Columnas»; panel «Producto» con «Ver» | `Catalogo/Index?tab=productos`, `#modal-ver-producto` | `productos.view` | buscar-un-producto | `inventario-productos` (de pantalla) | Sí — QA-t5 | — (E-3 corregido; el paso está en `AyudaInventario.cs:86`) |
| Cargar un producto: «Nuevo producto» → «Lo esencial», «Costos adicionales e IVA», «Cuotas y crédito personal», «Descripción y características» → «Guardar producto» | ventana CreateAjax | `productos.create` | cargar-un-producto | `inventario-cargar-producto` (hasta «Guardar producto», sin tocarlo); también el paso «Nuevo producto» de `inventario-productos` | Sí — QA-t5; Esc con el cursor en un campo del panel cierra el recorrido y deja el panel con lo escrito. Sí — runner 1366 | — |
| Modificar un producto: «Editar» → «Guardar cambios» | ventana EditAjax | `productos.update` | cargar-un-producto | `inventario-editar-producto` (hasta «Guardar cambios», sin tocarlo) | Sí — runner 1366 | — |
| Cambiar la comisión de un producto: el % de «Comisión» en la fila → «Comisión del vendedor» → «Guardar cambios» | fila; ventana EditAjax | `productos.update` | cargar-un-producto | `inventario-cambiar-comision` | Sí — runner 1366 | — |
| Destacar un producto: la estrella de la fila | fila | `productos.update` | cargar-un-producto | `inventario-destacar-producto` (la señala; la estrella guarda al tocarla) | Sí — runner 1366 | La guía no explica la estrella (ver «Para el coordinador») |
| Cambiar el precio de un producto: «Más» › «Cambiar precio» → «Guardar cambios» | fila; ventana EditAjax | `productos.update` + `precios.apply` | cambiar-precio-de-un-producto | `inventario-cambiar-precio` (hasta «Guardar cambios») | Sí — runner 1366 | — |
| Revertir un cambio de precio: panel «Producto» › «Cambios de precio» › «Revertir» | panel «Producto» | `precios.revert` | cambiar-precio-de-un-producto | `inventario-revertir-precio` (hasta «Revertir», sin tocarlo) | Parcial — sin datos: el runner llega a la lista, pero la base no tiene cambios de precio y «Revertir» no se vio | Verificar con un cambio de precio |
| Aumentar precios de muchos productos: marcar → «Aumentar precios (n)» → alcance, «Porcentaje» o «Monto fijo», redondeo, motivo → «Ver cómo quedan» → «Aplicar» → «Deshacer» | `#modal-aumento-precios` | se ve con `precios.simulate`; aplicar: `precios.apply`; deshacer: `precios.revert` | aumentar-precios | `inventario-aumentar-precios` (hasta «Ver cómo quedan»); también el paso «Aumentar precios» de `inventario-productos` | Sí — runner 1366 | U-16 |
| Dejar de vender un producto: «Editar» › «Activo» → «Guardar cambios» | ventana Editar | `productos.update` | cargar-un-producto | `inventario-desactivar-producto` (hasta «Guardar cambios») | Sí — runner 1366 | — |
| Eliminar un producto: «Más» › «Eliminar producto…» (se bloquea con stock o con una orden abierta) | fila | `productos.delete` | cargar-un-producto | `inventario-eliminar-producto` (hasta «Eliminar producto…», sin confirmar) | Sí — runner 1366 | — |
| Cargar unidades con número de serie: «Stock y unidades» → «Gestionar unidades» → «Agregar unidades» («Agregar unidad», o «Previsualizar» → «Confirmar carga») | `Producto/Inventario/{id}`, `Producto/Unidades` | `productos.update` | unidades-con-numero-de-serie | `inventario-agregar-unidades` (hasta la carga, sin confirmarla) | Parcial — sin datos: no hay productos con número de serie | Verificar con un producto con número de serie (U-18 y U-23, aparte) |
| Cambiar el estado de una unidad: «Gestionar» → «Reintegrar a stock», «Dar de baja», «Marcar faltante», «Finalizar reparacion» | `Producto/Unidades` | `productos.update` | unidades-con-numero-de-serie | `inventario-gestionar-unidad` (hasta «Confirmar», sin tocarlo) | Parcial — sin datos: no hay productos con número de serie | Verificar con unidades |
| Conciliar el stock con las unidades: «Conciliar stock» | `Producto/Unidades` | `productos.update` (+ `movimientos.create`) | unidades-con-numero-de-serie | `inventario-conciliar-stock` | Parcial — sin datos: no hay productos con número de serie | Verificar con unidades |
| Activar o desactivar el número de serie: «Editar» › «Cambiar en Trazabilidad» → «Activar trazabilidad» / «Desactivar trazabilidad» | ventana EditAjax; `Producto/Unidades` | `productos.update` | unidades-con-numero-de-serie | `inventario-trazabilidad` (hasta el botón, sin tocarlo) | Sí — runner 1366 | — |
| Agregar unidades sin número de serie: «Stock y unidades» › «Unidades físicas» → «Agregar unidades» | `Producto/Inventario/{id}` | `productos.update` | unidades-con-numero-de-serie | `inventario-agregar-unidades-fisicas` (hasta «Agregar unidades», sin tocarlo) | Sí — runner 1366 | — |
| Buscar una unidad por su número: «Unidades físicas» → «Filtrar» → «Historial» | `UnidadesGlobal` | `productos.view` | unidades-con-numero-de-serie | `inventario-buscar-unidad` | Sí — runner 1366 | — |
| Importar o exportar con planilla: «Importar / Exportar» → «Exportar a Excel» o CSV; «Importar planilla…», «Importar precios…», «Importar stock contado…» → «Subir y revisar» → «Aplicar…»; «Descartar la planilla», «Deshacer la planilla», «Armar el lote de precios» | menú `PlanillasMenu`; `Planillas/*` | según el maestro (`productos.importar` / `export`, `precios.importar`…) | planillas-importar-exportar (y el «?» del menú) | Propuesto (el de la guía común) | P-cat | Recorrido; U-22 |
| Publicar un producto en Mercado Libre: «Más» › «Crear borrador en Mercado Libre…» → «Crear borrador» | fila | `mercadolibre.sync` | producto-a-mercado-libre | `inventario-publicar-ml` (hasta el ítem del menú, sin confirmar; sigue en Mercado Libre › Borradores) | Sí — runner 1366 | — |

La fila de planillas no cambia: queda fuera de esta tanda.

### 7. Inventario › Alertas, Movimientos y Categorías y marcas

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Reponer el stock de una alerta: Pendientes, Críticas → «Ajustar stock» → «Registrar ajuste» | `Catalogo/Index?tab=alertas`, `AlertaStock/*`; ventana `_AjusteStockModal` | `stock.viewalerts`; ajustar: `movimientos.view` + `movimientos.create` | alertas-de-stock | `inventario-alerta-ajustar` (hasta «Registrar ajuste», sin tocarlo); también el paso «Alertas» de `inventario-productos` | Sí — runner 1366 | — |
| Resolver una alerta: «Resolver» | `AlertaStock/*` | `stock.adjust` | alertas-de-stock | `inventario-alerta-resolver` (hasta el botón, sin tocarlo) | Sí — runner 1366 | U-17 |
| Generar una orden de compra desde una alerta: «Más» › «Generar orden de compra» | `AlertaStock/*` → `OrdenCompra/Create` | `ordenescompra.view` + `ordenescompra.create` | alertas-de-stock | `inventario-alerta-orden-compra` | Sí — runner 1366 | — |
| Marcar una alerta en proceso: «Más» › «Marcar en proceso» | `AlertaStock/*` | `stock.adjust` | alertas-de-stock | `inventario-alerta-en-proceso` (hasta el botón, sin tocarlo) | Sí — runner 1366 | U-17 |
| Ignorar una alerta: «Más» › «Ignorar…» | `AlertaStock/*` | `stock.adjust` | alertas-de-stock | `inventario-alerta-ignorar` (hasta el botón, sin tocarlo) | Sí — runner 1366 | U-17 |
| Generar las alertas ahora: «Más» › «Generar alertas ahora» | `AlertaStock/*` | `stock.adjust` | alertas-de-stock | `inventario-alertas-generar` (hasta el botón, sin tocarlo) | Sí — runner 1366 | — |
| Ajustar el stock: «Registrar ajuste» o «Más» › «Ajustar stock» → «Entró mercadería», «Salió mercadería» o «Conté el stock» → «Registrar ajuste» → «Registrar movimiento» | ventana `_AjusteStockModal` | `movimientos.view` + `movimientos.create` | ajustar-stock | `inventario-ajustar-stock` (desde la fila, hasta «Registrar ajuste», sin tocarlo); también el paso «Registrar ajuste» de `inventario-productos` | Sí — QA-t5. Sí — runner 1366 | — |
| Ver los movimientos y el Kardex: «Filtrar», «Historial»; Kardex «Imprimir / PDF» | `Catalogo/Index?tab=movimientos`, `MovimientoStock/*` | `movimientos.view` | ajustar-stock | `inventario-ver-movimientos` (hasta «Imprimir / PDF», sin tocarlo) | Sí — runner 1366 | — |
| Crear una categoría: «Nueva categoría» → guardar | `Catalogo/Index?tab=categorias` | `categorias.create` | categorias-y-marcas | `inventario-crear-categoria` (hasta guardar, sin tocarlo); también el paso «Categorías o marcas» de `inventario-productos` | Sí — runner 1366 | — (U-21, aparte) |
| Editar o desactivar una categoría: «Editar» → «Activa» → guardar | `Catalogo/Index?tab=categorias` | `categorias.update` | categorias-y-marcas | `inventario-editar-categoria` | Sí — runner 1366 | — |
| Eliminar una categoría: «Más» › «Eliminar…» | `Catalogo/Index?tab=categorias` | `categorias.delete` | categorias-y-marcas | `inventario-eliminar-categoria` (hasta «Eliminar…», sin confirmar) | Sí — runner 1366 | — |
| Crear una marca: «Marcas» → «Nueva marca» → guardar | `Catalogo/Index?tab=marcas` | `marcas.create` | categorias-y-marcas | `inventario-crear-marca` | Sí — runner 1366 | — |
| Editar o desactivar una marca: «Editar» → «Activa» → guardar | `Catalogo/Index?tab=marcas` | `marcas.update` | categorias-y-marcas | `inventario-editar-marca` | Sí — runner 1366 | — |
| Eliminar una marca: «Más» › «Eliminar…» | `Catalogo/Index?tab=marcas` | `marcas.delete` | categorias-y-marcas | `inventario-eliminar-marca` (hasta «Eliminar…», sin confirmar) | Sí — runner 1366 | — |

Dos cosas salieron de la fila original de Movimientos:

- **«Unidades físicas»**: ahora es la fila «Buscar una unidad por su número», en Productos.
- **«Importar / Exportar» de categorías y marcas**: queda con la guía común de planillas.

### 7. Inventario › Listas de precios

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Crear una lista de precios: «Nueva lista» → «Crear lista» | `ListaPrecio/*` | `precios.create` | listas-de-precios (también en «Lo básico» de la ayuda vieja) | `inventario-crear-lista` (hasta «Crear lista», sin tocarla) | Sí — QA-t5, con una lista creada en esa base para el lote. Sí — runner 1366 | «Los campos» y «Simulador» siguen con texto propio: decidir (notas) |
| Editar una lista de precios: «Editar» → «Guardar cambios» | `ListaPrecio/Editar/{id}` | `precios.update` | listas-de-precios | `inventario-editar-lista` (hasta «Guardar cambios», sin tocarlo) | Parcial — sin datos: no hay listas | Verificar con una lista |
| Dar de baja una lista de precios: «Más» › «Dar de baja…» (conserva los precios) | `ListaPrecio/Index` | `precios.delete` | listas-de-precios | `inventario-baja-lista` (hasta «Dar de baja…», sin confirmar) | Parcial — sin datos: no hay listas | Verificar con una lista |
| Fijar el precio de un producto en una lista: «Precios» → «Buscar» → «Fijar precio» | `ListaPrecio/Precios`, `FijarPrecio` | `precios.view` / `precios.apply` | listas-de-precios; qué precio se cobra: que-precio-se-cobra | `inventario-fijar-precio` (hasta «Fijar precio», sin tocarlo) | Parcial — sin datos: no hay listas | Verificar con una lista («Planilla de la lista», en la guía común de planillas) |
| Ver el historial de precios de un producto: «Precios» → «Historial» → «Exportar Excel» | `CambiosPrecios/Historial` | `precios.view`; exportar: `precios.history` | listas-de-precios | `inventario-historial-precios` | Parcial — sin datos: no hay listas | Verificar con una lista |
| Simular un cambio de precios por lotes: «Nueva simulación» → «Simular» | `CambiosPrecios/Index`, `Simular` | `precios.simulate` | cambios-por-lotes | `inventario-simular-lote` (hasta «Simular», sin tocarlo) | Sí — QA-t5. Con el runner, en esta base no hay listas | — (U-19 y U-20, aparte) |
| Aprobar o rechazar un lote: «Autorizar» → «Aprobar lote» o «Rechazar lote» | `CambiosPrecios/Preview`, `Autorizar` | `precios.approve` | cambios-por-lotes | `inventario-autorizar-lote` (hasta los botones, sin tocarlos) | Parcial — sin datos: no hay lotes | Verificar con un lote simulado |
| Aplicar un lote aprobado: «Aplicar precios» | `CambiosPrecios/Aplicar` | `precios.apply` | cambios-por-lotes | `inventario-aplicar-lote` (hasta el botón, sin tocarlo) | Parcial — sin datos: no hay lotes | Verificar con un lote aprobado |
| Revertir un lote aplicado: «Revertir» | `CambiosPrecios/Revertir` | `precios.revert` | cambios-por-lotes | `inventario-revertir-lote` (hasta el botón, sin tocarlo) | Parcial — sin datos: no hay lotes | Verificar con un lote aplicado |
| Cancelar un lote simulado: «Cancelar lote» | `CambiosPrecios/Preview` | `precios.approve` | cambios-por-lotes | `inventario-cancelar-lote` (hasta el botón, sin tocarlo) | Parcial — sin datos: no hay lotes | Verificar con un lote simulado |
| Cargar los dólares de un producto: «Ir a Precios en dólares» o «Ver precios por producto» → «Editar» → «Guardar precios base» | `PreciosDolares/*` | `precios.view` / `precios.apply` | precios-dolares-por-producto | `inventario-usd-producto` (hasta «Guardar precios base», sin tocarlo) | Parcial — sin datos: el ERP de prueba está en pesos | Verificar con precios en dólares (U-22, aparte) |
| Cargar los dólares de un producto en cada lista: el botón «Guardar» de cada lista | `PreciosDolares/Producto/{id}` | `precios.apply` | precios-dolares-por-producto | `inventario-usd-listas` | Parcial — sin datos: el ERP de prueba está en pesos | Verificar con precios en dólares |
| Cargar el envío y el armado en dólares: el botón «Guardar» de «Envío y armado» | `PreciosDolares/Index` | `configuracion.update` | precios-dolares-por-producto | `inventario-usd-servicios` | P-cat (el administrador sintético no tiene `configuracion.update`) | Verificar con `configuracion.update` y precios en dólares |

### 11. Dólar (Moneda)

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Ver qué dólar usa el sistema y si está al día | Dólar de hoy; encabezado | `moneda.view` | actualizar-cotizacion | `moneda-cotizaciones` (de pantalla) | Sí — QA-t5 | — |
| Actualizar la cotización: «Actualizar ahora» | Dólar de hoy | `moneda.updaterate` | actualizar-cotizacion | `moneda-actualizar` (hasta el botón, sin tocarlo); también el paso «Actualizar o cargar a mano» de `moneda-cotizaciones` | Sí — QA-t5. Sí — runner 1366 | — |
| Cargar la cotización a mano: «Cargar a mano» → compra y venta, «¿Hasta cuándo se usa?», motivo → «Usar este valor» | Dólar de hoy | `moneda.updaterate` | actualizar-cotizacion | `moneda-cargar-a-mano` (hasta «Usar este valor», sin tocarlo); también el paso «Actualizar o cargar a mano» de `moneda-cotizaciones` | Sí — QA-t5. Sí — runner 1366 | — |
| Quitar el valor cargado a mano: «Quitar el valor a mano» | Dólar de hoy | `moneda.updaterate` | actualizar-cotizacion | `moneda-quitar-manual` (hasta el botón, sin tocarlo); también el paso «Actualizar o cargar a mano» de `moneda-cotizaciones` | Pantalla: Sí — QA-t5; recorrido de tarea: Parcial — sin datos (no hay un valor a mano vigente) | Verificar con un valor cargado a mano |
| Resolver un valor por revisar: «Hay un valor por revisar» → «Revisar» → aceptarlo o no | Dólar de hoy | `moneda.updaterate` | actualizar-cotizacion | `moneda-revisar-valor` (hasta «Aceptar este valor» y «Cerrar sin aceptar», sin tocarlos); también el paso «Un aviso para resolver» de `moneda-cotizaciones` | Sí — runner 1366 | — |
| Cambiar la actualización automática: frecuencia, vigencia y variación que pide revisión → «Cambiar» → «Guardar» | Ajustes | `moneda.configure` | automatica-y-vuelto | `moneda-automatica` (hasta «Guardar», sin tocarlo); también el paso «Actualización automática» de `moneda-cotizaciones` | Pantalla: Sí — QA-t5; recorrido de tarea: P-cat (el administrador sintético no tiene `moneda.configure`) | Verificar con `moneda.configure` |
| Fijar el tope del vuelto en dólares billete, con motivo: «Cambiar» → «El vuelto tiene que ser menor a», «Motivo del cambio» → «Guardar» | Ajustes | `moneda.configure` | automatica-y-vuelto | `moneda-vuelto` (hasta «Guardar», sin tocarlo); también el paso «Vuelto cuando pagan con dólares» de `moneda-cotizaciones` | Pantalla: Sí — QA-t5; recorrido de tarea: P-cat (falta `moneda.configure`) | Verificar con `moneda.configure` |
| Pasar los precios a dólares: «Pasar los precios a dólares» → «Activar la dolarización» | Precios en dólares; `ConversionMoneda/VistaPrevia` | `moneda.activate` | precios-en-dolares | `moneda-pasar-a-dolares` (hasta «Activar la dolarización», sin tocarlo); también el paso «Precios en pesos o en dólares» de `moneda-cotizaciones` | Pantalla: Sí — QA-t5; recorrido de tarea: P-cat (falta `moneda.activate`) | Verificar con `moneda.activate` (U-nuevo-1, aparte) |
| Volver a precios en pesos: «Dejar de seguir al dólar» › «Volver a precios en pesos» → «Revertir a pesos» | Precios en dólares; `ConversionMoneda/VistaPrevia` | `moneda.activate` | precios-en-dolares | `moneda-volver-a-pesos` (hasta «Revertir a pesos», sin tocarlo); también el paso «Precios en pesos o en dólares» de `moneda-cotizaciones` | Pantalla: Sí — QA-t5; recorrido de tarea: P-cat (falta `moneda.activate`) | Verificar con `moneda.activate` y precios en dólares |
| Recuperar el estado anterior si se confirmó por error: «Ver importes» → «¿Se confirmó por error? Recuperar el estado anterior» | `ConversionMoneda/Detalle`, `Recuperar` | `moneda.activate` | precios-en-dolares | `moneda-recuperar` (hasta el botón final, sin tocarlo) | P-cat (falta `moneda.activate`) | Verificar con `moneda.activate` y un cambio hecho |
| Elegir qué pasa con los precios cuando cambia el dólar: «Cuando cambia el dólar» → «Cambiar» → «¿Qué pasa con los precios?» → «Guardar» | Precios en dólares | `moneda.configure` | cuando-cambia-el-dolar | `moneda-cuando-cambia` (hasta «Guardar», sin tocarlo); también el paso «Precios en pesos o en dólares» de `moneda-cotizaciones` | Pantalla: Sí — QA-t5; recorrido de tarea: P-cat (falta `moneda.configure`) | Verificar con `moneda.configure` |
| Actualizar los precios al dólar de hoy: «Actualizar los precios al dólar de hoy» → «Aplicar la cotización a los precios» → «Aplicar la cotización» | Precios en dólares; `ConversionMoneda/VistaPrevia` | `moneda.revalue` | cuando-cambia-el-dolar | `moneda-actualizar-precios` (hasta «Aplicar la cotización», sin tocarlo); también el paso «Precios en pesos o en dólares» de `moneda-cotizaciones` | Pantalla: Sí — QA-t5; recorrido de tarea: P-cat (falta `moneda.revalue`) | Verificar con `moneda.revalue` y precios en dólares (U-nuevo-1, aparte) |
| Ver los cambios de precios hechos, también los hechos solos: «Cambios de precios por el dólar» → «Ver importes» | Precios en dólares; `ConversionMoneda/Detalle` | `moneda.view` | cuando-cambia-el-dolar | `moneda-ver-cambios-precios` | P-cat (la guía no se le muestra al administrador sintético) | Verificar con un cambio hecho |
| Consultar el historial y las consultas a la fuente: «Todas» / «Oficial» / «Blue», «Columnas», «Más viejas», «Consultas a la fuente» | Historial | `moneda.view` | historial-del-dolar | `moneda-ver-historial`; también los pasos «Historial» y «Consultas a la fuente» de `moneda-cotizaciones` | Sí — QA-t5. Sí — runner 1366 | — |
| Entender las tres monedas y pactar una venta en dólares: «Moneda de la venta», «Moneda de cobro», «Pactar en dólares» | Dólar de hoy, `Venta/Create`, `Venta/Edit` | `moneda.view` o `ventas.view`; pactar: `ventas.pactardolares` | tres-monedas | `moneda-pactar-venta` (desde Nueva venta, hasta «Completar después», sin tocarlo) | P-cat (el administrador sintético no tiene `ventas.pactardolares`) | Verificar con `ventas.pactardolares` |

### Resumen por módulo

Las filas 7, 11 y Total reemplazan a las actuales. La fila Total suma las demás secciones sin cambios.

| Módulo | Tareas | Artículo completo | Artículo parcial | Sin artículo | Recorrido de pantalla | Recorrido de tarea hecho | Recorrido de tarea propuesto | No requiere recorrido | Verificadas («Sí») | Con pendiente |
|---|---|---|---|---|---|---|---|---|---|---|
| 7. Inventario | 45 | 45 | 0 | 0 | 6 | 43 | 1 | 0 | 29 | 22 |
| 11. Dólar (Moneda) | 15 | 15 | 0 | 0 | 12 | 14 | 0 | 0 | 5 | 10 |
| **Total** | **187** | **187** | **0** | **0** | **21** | **85** | **14** | **83** | **69** | **61** |

**Cómo se contó:**

- «Verificadas («Sí»)» cuenta las filas cuyo «Verificado» empieza con «Sí». Las filas con «Pantalla: Sí — QA-t5; recorrido de tarea: …»
  no entran, porque el recorrido de tarea nuevo no está verificado.
- «Recorrido de pantalla» cuenta las filas que nombran un paso de `inventario-productos` o de `moneda-cotizaciones`.
- U-17 pasó a las tres filas de las alertas a las que se refiere: «Resolver», «Marcar en proceso» e «Ignorar…».

## Runner

El runner versionado (`e2e-ayuda/recorridos.spec.js`) tiene tres fallas. No son de esta tanda: en esta misma instancia, los recorridos de
control `venta-completar` e `inventario-simular-lote` tampoco le llegan al final.

1. **Lee el texto del paso en el lugar equivocado** (`recorridos.spec.js:93`). El runner lee `.driver-popover-description`, pero Driver
   1.14 pone el texto de un paso «Tocar» en `.driver-popover-instruction-text`.
   - **Qué pasa:** lee el texto de relleno «Popover description is here», no encuentra el «Tocá «X»» y hace clic en el centro de lo
     señalado.
   - **Cuándo falla:** cuando lo señalado es una barra, como las sub-pestañas `modulo-vistas` o los filtros rápidos. El clic cae entre dos
     enlaces, el recorrido avanza sin que la página cambie y el runner informa `sin-globo`.
   - **A las personas no les pasa:** tocan el nombre que dice el globo. Se comprobó haciendo clic en «Dólar de hoy» dentro de la barra: la
     página cambia y el recorrido sigue.
2. **Se cuelga cuando el botón «Siguiente» está apagado** (`recorridos.spec.js:111-114`). Mientras Driver espera un elemento que no
   aparece, el botón queda apagado.
   - **Qué pasa:** el runner hace clic igual, el clic se vence a los 10 s y corta la prueba entera. No escribe el informe JSON ni corre los
     recorridos que faltaban.
   - **Caso parecido** (`recorridos.spec.js:120-124`): ante un paso «Tocar» que todavía no tiene elemento, informa `sin-elemento` en vez
     de esperar el aviso «No encuentro…».
3. **No reconoce el aviso cuando falta el primer paso** (`recorridos.spec.js:81-85`).
   - **Por qué:** el aviso «No encuentro…» lleva el título del recorrido (`wwwroot/js/erp-recorrido.js:174`), que es el mismo de la
     presentación.
   - **Qué pasa:** el runner espera a que el título cambie y termina informando `sin-globo`.

Los arreglos se probaron en una copia fuera del repositorio. El diff, listo para aplicar sobre `e2e-ayuda/recorridos.spec.js`, está en
`C:\Users\c0sm3\AppData\Local\Temp\claude\s\526448139341\scratchpad\dbg\runner-arreglos.diff`.

- **Falla 1:** leer primero `.driver-popover-instruction-text` cuando está a la vista.
- **Falla 2:** con «Siguiente» apagado, o con un «Tocar» todavía sin elemento, esperar hasta 10 s a que aparezca el elemento o a que cambie
  el globo.
- **Falla 3:** dar por cambiado el globo cuando la descripción dice «No encuentro».

**Resultados del runner:**

- **Versionado, primera pasada con los 57 recorridos:** se cortó por la falla 2 y no escribió el informe. Antes de cortarse marcó como
  faltantes los 10 recorridos que no se le ofrecen al administrador. Marcó `sin-globo` en los que empiezan tocando una sub-pestaña y en
  `inventario-baja-lista`.
- **Con los arreglos, sobre los 47 recorridos que se le ofrecen al administrador:** 32 completos, 15 sin datos (todos explicados en las
  tablas) y 0 errores.
  - En la primera pasada, `inventario-aumentar-precios` dio `sin-globo`: el recorrido y su primer paso se llamaban igual. Se cambió el
    título y en la segunda pasada salió completo.
- **Cambios de `PermisosTarea` después del runner:** se amplió la lista de 4 recorridos: `inventario-ajustar-stock`,
  `inventario-alerta-ajustar`, `inventario-alerta-orden-compra` e `inventario-cambiar-precio`. Los pasos no cambiaron y el administrador
  sintético tiene todos esos permisos, así que el resultado es el mismo.

## Para el coordinador

- **Nueva venta.** El bloque «Moneda de la venta» (`Views/Cotizacion/_CotizadorMoneda.cshtml`) no tiene `data-ayuda-ancla`. Propuesta:
  poner `data-ayuda-ancla="cotizar-moneda"` en su `<fieldset>` y que el paso de `moneda-pactar-venta` lo señale en lugar de
  `#cotizacion-moneda-ayuda`.
- **Guía «Cargar o modificar un producto».** `Views/Ayuda/Guias/Inventario/_CargarUnProducto.cshtml` no menciona la estrella para
  destacar un producto, que ahora tiene su recorrido en esa guía.
- **Prueba de `PermisosTarea` con todos los permisos.** `AyudaCatalogoTests.UnaGuia_OfreceSoloLosRecorridosQueElUsuarioPuedeHacer`
  (`TheBuryProyect.Tests/Unit/AyudaCatalogoTests.cs:68`) le da al usuario solo `PermisosTarea[0]`. Con la regla nueva, si el primer
  recorrido que elige tiene una lista de dos, el usuario necesita los dos.

## Lo que no se pudo verificar

- **Recorridos que no se le ofrecen al administrador sintético:** 10.

  | Permiso que falta | Recorridos |
  |---|---|
  | `moneda.configure` | `moneda-automatica`, `moneda-vuelto`, `moneda-cuando-cambia` |
  | `moneda.activate` | `moneda-pasar-a-dolares`, `moneda-volver-a-pesos`, `moneda-recuperar` |
  | `moneda.revalue` | `moneda-actualizar-precios` |
  | `moneda.revalue` o `moneda.configure`, que pide la guía | `moneda-ver-cambios-precios` |
  | `ventas.pactardolares` | `moneda-pactar-venta` |
  | `configuracion.update` | `inventario-usd-servicios` |

  Para el runner hace falta un usuario con esos permisos. Las anclas y los nombres de esos recorridos los verifican `AyudaCatalogoTests`
  y `AyudaRotulosTests`.
- **Recorridos que llegan hasta el dato que falta:** 15. Además, «Revertir» de `inventario-revertir-precio` no se vio. En la base no hay
  listas de precios, lotes, productos con número de serie, cambios de precio, precios en dólares ni un dólar cargado a mano. No se crearon
  datos por la interfaz.
- **Anchos y lector de pantalla:** solo se probó a 1366, sin 390 y sin lector de pantalla.

## Pruebas

- **Build:** `dotnet build`, 0 errores. Queda un aviso anterior en `Views/OrdenCompra/Create_tw.cshtml`, que esta tanda no tocó.
- **Ayuda:** `AyudaCatalogoTests`, `AyudaRotulosTests`, `AyudaManualHttpTests` y `AyudaModulosEjemplosTests`, 68 de 68. Se corrieron
  después del último cambio de `PermisosTarea`.
- **Clases que leen o abren las pantallas tocadas:** 818 pruebas en 45 clases, entre ellas `ListaPrecioUiContractTests`,
  `ProductoFormularioIdsContractTests`, `MonedaConfiguracionPantallaHttpTests`, `DolarizacionHttpTests` y
  `VentaCreateUiContractTests`.
  - **Falló una:** `ProductoEditarModalAccesibilidadContractTests.ElFormularioDeProductoAsociaCadaEtiquetaConSuControl`, que exige el
    texto exacto `<label for="@ids.Activo" class="inv-opcion">`.
  - **Arreglo:** se sacó el ancla que se había agregado en esa etiqueta, y el paso señala el grupo de stock, que la contiene.
  - **Después del arreglo:** la clase volvió a pasar.
- **`Arquitectura`, `Contract` y `Convencion`:** 992 de 992.
- **Runner a 1366:** ver «Runner».
- **`git diff --check`:** sin errores.
- **Specs E2E que abren las pantallas tocadas:** no se corrieron.
  - `e2e/listas-precios-flujo.spec.js`
  - `e2e/producto-alta-modal.spec.js`
  - `e2e/ui-4e-layout-visual.spec.js`
  - `e2e-js/com-xss-render.spec.js`
  - `e2e-js/glob03b-cotizacion-ml.spec.js`
  - `e2e-js/planillas-menu.spec.js`
  - `e2e-js/producto-editar-costo-real.spec.js`

  Las vistas solo suman atributos `data-ayuda-ancla`: no cambia ningún id, `data-*` existente, clase ni texto.
