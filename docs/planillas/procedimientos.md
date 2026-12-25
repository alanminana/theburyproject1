# Planillas de precios: procedimientos

Qué son, permisos y garantías: [README.md](README.md).

## Bajar la planilla

**Productos:**

1. En Productos, filtrar el listado: búsqueda, categoría, marca, lista, estado.
2. Tocar «Planillas» y después «Cambiar precios».
3. Elegir Excel o CSV. La planilla trae los productos de ese filtro, hasta 5.000.

**Una lista:**

1. En Listas de precios, abrir los precios de la lista.
2. Tocar «Planilla de la lista».
3. Para agregar productos que todavía no están en la lista, tocar «Traer también los productos sin precio en la lista».
4. Elegir Excel o CSV.

## Cambiar precios de productos

1. En la hoja «Datos», escribir solo en «Costo nuevo» y «Precio nuevo». Una celda vacía no cambia nada, y las filas que no se cambian se pueden borrar.
2. En «Costo nuevo» va el costo con IVA. El envío, las percepciones y los otros costos del producto se le suman solos.
3. Guardar el archivo y subirlo en la misma pantalla.
4. Revisar la vista previa: qué cambia en cada producto, el margen nuevo y los avisos (por ejemplo, un precio por debajo del costo).
5. Tocar «Aplicar» y confirmar. Se aplica todo junto o nada.
6. Si algo no convence, tocar «Descartar la planilla». No cambia nada.

## Cambiar la planilla de una lista

1. **Cambiar un precio:** escribir el «Precio nuevo».
2. **Agregar un producto a la lista:** en un producto que no tiene precio en ella, escribir su «Precio nuevo».
3. **Quitar un producto de la lista:** escribir SI en «Quitar de la lista» y dejar vacío su «Precio nuevo». Desde que se aplique, el producto se vende al precio base.
4. Subir el archivo en la pantalla de la lista y revisar la vista previa.
5. Tocar «Armar el lote de precios» y confirmar. Se crea un lote en Cambios de precios. Todavía no cambia ningún precio.
6. Alguien con permiso abre el lote («Ver el lote de precios») y lo aprueba y aplica. El lote siempre pasa por la aprobación.
7. Para volver atrás, se revierte el lote en Cambios de precios. Vuelven los precios cambiados y los productos quitados, y se quitan los agregados.

## Deshacer una planilla de precios de productos

1. Abrir la planilla aplicada: desde «Cambiar precios», en «Tus planillas anteriores».
2. Tocar «Deshacer la planilla» y confirmar. Vuelven el costo y el precio de todos los productos de la planilla. El botón aparece solo con «Revertir cambio» de Precios.
3. Si alguno cambió después, no se deshace nada. El mensaje nombra hasta cinco de esos productos, y hay que corregirlos a mano. No hay deshacer parcial.
4. Una planilla deshecha queda como «Deshecha» en su pantalla. En la lista de planillas anteriores se sigue viendo como «Aplicada».

## Qué significa cada error

| Mensaje | Qué pasó | Qué hacer |
|---|---|---|
| «tiene más de 2 decimales: escribilo con 2 como máximo (no se redondea)» | Un importe con más de 2 decimales, por ejemplo el resultado de una fórmula | Redondearlo en la planilla y subirla de nuevo |
| «el precio tiene que ser mayor que cero» / «el costo no puede ser negativo» | Importe fuera de rango | Corregirlo |
| «el costo real (…) no puede superar …» | El costo con IVA más los gastos del producto pasa el tope de montos | Revisar el costo o los gastos del producto |
| «La columna «Control (no modificar)» falta o fue modificada» | Se tocó la firma, o la fila no viene de una planilla descargada | Descargar la planilla de nuevo |
| «El Id no coincide con la columna «Control (no modificar)»» | Se cambió el Id | No cambiar el Id; descargar de nuevo |
| «El producto está más de una vez en la planilla» | Filas repetidas | Dejar una sola fila por producto |
| «El costo o el precio cambió después de descargar la planilla» / «El precio en la lista cambió…» | Alguien lo cambió después de la descarga | Descargar de nuevo y volver a cargar ese cambio |
| «El producto ya no existe o fue dado de baja» | El producto se borró | Quitar la fila |
| «Una fila tiene errores» / «N filas tienen errores» al aplicar | La planilla va toda junta y tiene filas con errores | Corregirlas y subirla de nuevo |
| «Esta planilla ya se aplicó o se descartó» | Se tocó «Aplicar» dos veces, o en dos pantallas | Nada: ya está aplicada (o descartada) |
| «Las columnas no coinciden con la planilla descargada» | Se agregaron, quitaron o movieron columnas, o se guardó en otro formato | Descargar de nuevo; guardar como Excel o CSV separado por punto y coma |
| «Esta planilla es la de una lista de precios…» / «…la de precios de productos…» | Se subió una planilla en la pantalla de la otra | Subirla donde corresponde |
| «La planilla mezcla filas de varias listas de precios» | Se juntaron filas de dos listas | Una planilla por lista |
| «Quitar de la lista: escribí SI o NO» | Otro valor en esa columna | Escribir SI o NO |
| «Si lo quitás de la lista, dejá vacío «Precio nuevo»» | Las dos cosas a la vez | Elegir una |
| «No tiene precio de venta base…» | Un producto sin precio base se quedaría sin precio si se quita de la lista | Cargarle antes un precio base |
| «No se puede deshacer: N producto(s) cambiaron de costo o de precio después de la planilla» | Hubo cambios posteriores | Corregir esos productos a mano |
| «Este lote quita productos de la lista… no admite una fecha de vigencia futura» | Se quiso aplicar con fecha futura un lote que quita productos | Aplicarlo sin fecha, o armar los cambios con fecha futura en otra planilla sin quitar productos |
| «Los precios cambiaron desde la simulación; volvé a simular.» al aplicar el lote de una lista | Después de armar el lote cambió un precio de la lista, el costo de un producto que se agrega o el precio base de uno que se quita | Descargar la planilla de la lista de nuevo y armar otro lote |
| «Con la dolarización activa los precios se cambian en dólares…» | D5 | Usar «Precios en dólares» |
| «No se pudo aplicar la planilla y no se cambió nada» | Falla inesperada; la transacción se deshizo entera | Reintentar en unos minutos; si sigue, revisar el registro del servidor |
