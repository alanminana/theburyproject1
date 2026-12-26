# Planillas de precios, altas y deshacer: procedimientos

Qué son, permisos y garantías: [README.md](README.md). Cada columna de cada planilla: [diccionario-columnas.md](diccionario-columnas.md).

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

## Dar de alta con una planilla

1. Entrar a las Planillas del maestro (por ejemplo, Clientes › Planillas) y, en «Dar de alta con una planilla», bajar la planilla vacía en Excel o CSV.
2. Escribir un registro nuevo por fila, desde la fila 2. La hoja «Instrucciones» dice qué columnas son obligatorias y qué va en cada una; la hoja «Listas válidas» trae los códigos que se pueden usar (categorías, marcas, alícuotas, tipos de documento, condiciones frente al IVA).
3. Guardar el archivo y subirlo en la misma tarjeta. Una planilla de otro maestro se rechaza y el mensaje dice dónde subirla.
4. Revisar la vista previa: «Qué se va a crear» y «No se pueden crear», con el motivo de cada fila («Ya existe» o «Con errores»).
5. Si hay filas que no se pueden crear, no se crea ninguna. Tocar «Bajar las filas para corregir» (Excel o CSV): traen las celdas como se escribieron y, al final, «Qué hay que corregir». Trae solo esas filas: corregirlas, copiarle las filas que estaban bien y subirla (la última columna no se lee). También se puede corregir la planilla original y subir esa.
6. Con todo bien, tocar «Crear» y confirmar. Se crea todo junto. Si entre la vista previa y «Crear» alguien dio de alta uno de esos registros, no se crea nada y la pantalla muestra cuáles.
7. Si algo no convence antes de crear, tocar «Descartar la planilla». No se crea nada.
8. Una planilla de cientos o miles de filas conviene subirla en un momento de poco uso. Mientras se arma la vista previa y mientras se crea, los listados de ese maestro esperan a que termine (Q-38).

## Deshacer una planilla de altas

1. Abrir la planilla creada desde «Tus planillas anteriores» (columna «Planilla»: Dar de alta).
2. Tocar «Deshacer la planilla» y confirmar. Se da de baja todo lo que creó la planilla. El botón aparece solo con «Eliminar» del maestro.
3. Si alguno ya se usó (una venta, una compra, stock, un crédito, productos de una categoría o marca…), no se da de baja nada. La alerta de stock agotado que el sistema genera solo para un producto nuevo no cuenta como uso. La pantalla lista cada registro que lo impide y por qué. Lo usado se da de baja desde su pantalla, si corresponde; después se puede volver a intentar.
4. Una planilla deshecha queda «Deshecha», en su pantalla y en «Tus planillas anteriores».

## Deshacer «Cambiar datos»

1. Abrir la planilla aplicada desde «Tus planillas anteriores» (columna «Planilla»: Cambiar datos).
2. Tocar «Deshacer la planilla» y confirmar. Cada registro vuelve a los datos que tenía antes de la planilla.
3. Si alguna fila cambió después (otra persona, otra planilla o el formulario), no vuelve ninguna: la pantalla lista las filas y las columnas que cambiaron. Hay que corregirlas a mano. No hay deshacer parcial.

## Cargar el stock contado

1. En Productos, filtrar el listado si hace falta (por ejemplo, por categoría, para contar por sectores). Tocar «Planillas» y después «Cargar el stock».
2. Descargar la planilla en Excel o CSV. Trae los productos activos de ese filtro con su stock de hoy.
3. Escribir en «Stock contado» cuántas unidades se contaron de cada producto: un número entero, sin puntos ni comas. Si no hay ninguno, 0. Dejar vacíos los que no se contaron.
4. Subir el archivo. La vista previa muestra, por producto, el stock de hoy, el contado y la diferencia, cuántas unidades se suman y se restan en total y cuántos productos piden número de serie.
5. Tocar «Cargar el stock de N productos» y confirmar. Las filas con errores no se cargan; las demás, sí.
6. Para volver atrás: abrir la planilla desde «Tus planillas anteriores» y tocar «Deshacer la planilla». Los productos que tuvieron otro movimiento después no se deshacen y quedan listados.

| Mensaje | Qué pasó | Qué hacer |
|---|---|---|
| «No puede ser negativo» / «Tiene decimales» / «no es una cantidad» | Lo contado no es un entero de 0 o más | Corregirlo en la planilla y subirla de nuevo |
| «se puede leer de dos maneras» | Un número como 1.500 (¿mil quinientos o uno y medio?) | Escribirlo sin puntos ni comas: 1500 |
| «No hay ningún producto con el código…» | Una fila agregada en el CSV con un código que no existe | Revisar el código |
| «El stock cambió después de descargar la planilla» | Hubo una venta o una compra después de la descarga | Descargar la planilla de nuevo |
| «El stock cambió después de subir la planilla (era X, ahora es Y)» al aplicar | Hubo un movimiento entre la vista previa y «Cargar» | Subir la planilla de nuevo: muestra la diferencia de hoy |
| «Tuvo movimientos después de la planilla» al deshacer | Ese producto ya se vendió, se compró o se ajustó | Corregirlo a mano desde Movimientos de stock |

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

### Altas

| Mensaje | Qué pasó | Qué hacer |
|---|---|---|
| «Es obligatoria.» | Falta una columna obligatoria | Completarla |
| «Ya existe … con ese código / CUIT / documento.» y «La planilla solo crea registros nuevos…» | El código, CUIT o documento ya existe en el ERP (por ejemplo, la planilla se subió dos veces) | Quitar la fila; para cambiar el que existe, usar «Cambiar datos» |
| «Está más de una vez en la planilla (filas …)» | El mismo código, CUIT o documento en dos filas | Dejar una sola |
| «Es el CUIT provisional: en la planilla el CUIT tiene que ser real…» | Un proveedor con 00000000000 | Escribir el CUIT real o darlo de alta desde su pantalla |
| «No es un CUIT válido: revisá los números y el dígito verificador.» / «El CUIT tiene 11 números.» | CUIT mal escrito | Corregirlo |
| «El código de área 000 es provisional…» / «… es provisional: escribí el domicilio real.» | Un dato provisional | Escribir el dato real |
| «No hay una categoría con el código …» / «No hay una marca…» / «No hay una alícuota de IVA activa…» | Un código que no está en «Listas válidas» | Usar uno de la lista |
| «… es una subcategoría…» / «La subcategoría … no es de la categoría …» | Categoría y subcategoría cruzadas | Poner la categoría principal y su subcategoría |
| «La categoría padre … no se puede crear: corregí su fila.» | La categoría padre está en la planilla pero tiene errores | Corregir la fila de la categoría padre |
| «Una fila no se puede crear» / «N filas no se pueden crear» al crear | La planilla va toda junta | Bajar las filas para corregir, corregirlas y subir de nuevo |
| «Desde la vista previa cambió algo…» | Entre la vista previa y «Crear», alguien dio de alta uno de esos registros | Revisar las filas marcadas, quitarlas y subir de nuevo |
| «Las columnas no coinciden con la planilla de altas…» | Se agregaron, quitaron o movieron columnas, o se guardó en otro formato | Bajar la planilla vacía de nuevo; guardar como Excel o CSV separado por punto y coma |
| «Esta planilla es de altas de …: subila desde Planillas de …» / «Esta es la planilla «Cambiar datos»…» | Se subió en la pantalla equivocada | Subirla donde dice el mensaje |
| «Con la dolarización activa los precios se cargan en dólares: los productos se dan de alta desde su pantalla…» | D5 | Dar de alta los productos desde su pantalla |
| «No se pudo aplicar la planilla y no se creó nada.» | Falla inesperada; la transacción se deshizo entera | Reintentar en unos minutos |

### Deshacer

| Mensaje | Qué pasó | Qué hacer |
|---|---|---|
| «No se deshizo: … No se dio de baja nada…» con «Ya se usó: tiene …» | Un registro creado por la planilla ya se usó | Darlo de baja desde su pantalla si corresponde, o dejar la planilla como está |
| «No se deshizo…» con «Se cambió después de aplicar la planilla: …» | Una fila de «Cambiar datos» cambió después | Corregirla a mano |
| «El registro ya no existe o fue dado de baja.» | Un registro de la planilla se borró | Nada que deshacer en esa fila; la planilla no se deshace |
| «…: el valor de antes ya no pasa las validaciones de hoy.» | El dato de antes ya no es válido (por ejemplo, otro registro tomó ese CUIT) | Corregirlo a mano |
| «Esta planilla ya se deshizo.» | Se tocó «Deshacer» dos veces | Nada: ya está deshecha |
| «Esta planilla no se aplicó: no hay nada para deshacer.» | Es una vista previa sin aplicar | Descartarla |
