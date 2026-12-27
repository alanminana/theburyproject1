# Planillas: procedimientos

Qué son, permisos y garantías: [README.md](README.md). Cada columna de cada planilla: [diccionario-columnas.md](diccionario-columnas.md).

Todo empieza en el listado de cada maestro, con el botón **«Importar / Exportar»**. El **«?»** que está al lado explica qué columnas se pueden cambiar y cuáles hacen falta para crear. Cada ventana muestra «Tus últimas planillas» (las cinco más recientes), con «Ver» para volver a la vista previa o deshacer.

## Bajar la planilla

**Productos:**

1. En Productos, filtrar el listado: búsqueda, categoría, marca, lista, estado.
2. Tocar «Importar / Exportar» y después «Importar precios…».
3. En la ventana, tocar «Lo que ves en la lista, en Excel» (o «o en CSV»). La planilla trae los productos de ese filtro, hasta 5.000.

**Una lista:**

1. En Listas de precios, abrir los precios de la lista.
2. Tocar «Planilla de la lista».
3. Para agregar productos que todavía no están en la lista, tocar «Traer también los productos sin precio en la lista».
4. Elegir Excel o CSV.

## Cambiar precios de productos

1. En la hoja «Datos», escribir solo en «Costo nuevo» y «Precio nuevo». Una celda vacía no cambia nada, y las filas que no se cambian se pueden borrar.
2. En «Costo nuevo» va el costo con IVA. El envío, las percepciones y los otros costos del producto se le suman solos.
3. Guardar el archivo y subirlo en la misma ventana («Importar precios…»): elegir el archivo y tocar «Subir y revisar».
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

1. Abrir la planilla aplicada: en Productos, «Importar / Exportar» › «Importar precios…», en «Tus últimas planillas», tocar «Ver».
2. Tocar «Deshacer la planilla» y confirmar. Vuelven el costo y el precio de todos los productos de la planilla. El botón aparece solo con «Revertir cambio» de Precios.
3. Si alguno cambió después, no se deshace nada. El mensaje nombra hasta cinco de esos productos, y hay que corregirlos a mano. No hay deshacer parcial.
4. Una planilla deshecha queda como «Deshecha» en su pantalla. En la lista de planillas anteriores se sigue viendo como «Aplicada».

## Subir planilla: crear o cambiar

Sirve para cargar o cambiar muchos clientes, proveedores, productos, categorías o marcas de una vez. La misma planilla **crea los que no están y cambia los que ya están**.

1. **Bajar la planilla.** En el listado del maestro (por ejemplo, Clientes):
   - para cambiar los que ya están, filtrar antes el listado y tocar «Importar / Exportar» › «Exportar a Excel» (o «Exportar en CSV»). Trae esos registros, hasta 5.000. Es lo mismo que «Lo que ves en la lista, en Excel» dentro de la ventana «Importar planilla…».
     Categorías y marcas no se filtran: trae todas;
   - para cargar nuevos, tocar «Importar / Exportar» › «Importar planilla…» y, en la ventana, «Vacía, para cargar nuevos» (o «o en CSV»).
2. **Completarla.**
   - Para cambiar un registro, escribir lo nuevo en su fila. Una celda vacía no cambia nada. Las filas que no se cambian se pueden borrar.
   - Para crear uno, escribirlo en una fila nueva, con el «Id» vacío. El «?» («¿Qué columnas?» en la ventana) y la hoja «Instrucciones» dicen qué columnas son obligatorias para crear; la hoja «Listas válidas» trae los códigos que se pueden usar (categorías, marcas, alícuotas, tipos de documento, condiciones frente al IVA).
   - No agregar, quitar ni mover columnas, y no tocar el «Id» ni «Control (no modificar)».
   - Una fila sin Id se busca por su código, por su tipo y número de documento o por su CUIT real: si ya está en el ERP, lo cambia; si no, lo crea.
3. **Subirla.** En «Importar / Exportar» › «Importar planilla…», elegir el archivo y tocar «Subir y revisar». Todavía no cambia nada. Si falta el archivo o la planilla no es la que corresponde, la ventana vuelve a abrirse con el motivo junto al campo.
4. **Revisar la vista previa.** Arriba dice cuántos se crean, cuántos cambian, cuántos quedan igual, cuántas filas tienen errores y cuántas tienen un aviso. Abajo, «Con errores» explica qué corregir en cada fila, «Qué se va a crear» muestra los nuevos y «Qué va a cambiar» muestra el dato de antes y el de después.
5. **Si hay filas con error, no se aplica nada**, porque la planilla va toda junta. Para corregirlas:
   - tocar «Bajar las filas con error en Excel» (o «en CSV»). Trae solo esas filas, como se escribieron, y al final la columna «Qué hay que corregir»;
   - lo más simple es corregir la planilla original y subirla entera de nuevo;
   - también se pueden corregir las filas bajadas, pegarles las filas que estaban bien y subir esa planilla (la última columna no se lee).
6. **Aplicar.** Con todo bien, tocar «Aplicar la planilla» y confirmar. Se crea y se cambia todo junto. Si entre la vista previa y «Aplicar» algo cambió (otra persona tocó uno de esos registros, o creó a mano un código de la planilla), no se aplica nada y cada fila dice el motivo: hay que subirla de nuevo.
7. **Descartar.** Si algo no convence antes de aplicar, tocar «Descartar la planilla». No cambia nada.
8. **Deshacer**, si hace falta, desde «Tus últimas planillas» (ver «Deshacer «Subir planilla»», más abajo). «Volver a Clientes» (o al listado que corresponda) lleva de la vista previa al listado.

**Datos que todavía no tenés (provisionales).** Al crear, la planilla igual carga el registro con un valor provisional y la fila lo avisa:
- un proveedor sin CUIT queda con el CUIT 00000000000;
- un cliente sin domicilio queda con «SIN DOMICILIO», y sin condición frente al IVA, con «Pendiente de determinar»;
- también se acepta un teléfono con código de área 000.

Calidad de datos los marca para completarlos después. Mientras tanto, a un cliente sin domicilio o sin condición frente al IVA no se le puede facturar. Para poner el dato real, se usa esta misma planilla. Al revés no: poner un provisional sobre un dato real es un error de la fila.

**Proveedores sin CUIT.** El CUIT provisional no identifica a ningún proveedor: una fila sin Id y sin CUIT real siempre crea uno nuevo. Para cambiar un proveedor que ya está con el CUIT provisional, bajarlo con lo filtrado y cambiarlo en su fila, con su Id. Si la razón social se parece a la de otro proveedor, la fila avisa «Posible duplicado»: revisar que no sea el mismo.

**Lo que esta planilla no cambia en lo que ya existe:**
- el código y el documento: se corrigen desde la pantalla del registro;
- el costo, el precio de venta y la alícuota de los productos: **se cambian con la planilla de precios** (Inventario › Productos › «Importar / Exportar» › «Importar precios…»);
- el stock: se carga con «Importar stock contado…»;
- «Requiere número de serie», la categoría padre y el CUIL/CUIT del cliente: solo cuentan al crear.

Si una fila que cambia trae otro valor en esas columnas, la vista previa lo avisa y no lo cambia.

**«Estado».** Se escribe «Activo» o «Inactivo». Al crear, vacía es Activo; un producto inactivo se puede crear sin precio. Al cambiar, vacía deja el estado como está.

**Planillas grandes.** Una planilla de cientos o miles de filas conviene subirla en un momento de poco uso, y esperar a que termine sin cerrar la pestaña. Mientras se arma la vista previa y mientras se aplica, los listados de ese maestro esperan a que termine (Q-38).

### La carga inicial

1. Cargar los maestros en este orden: categorías, marcas, proveedores, productos y clientes. Los productos usan los códigos de las categorías y de las marcas, por eso van antes. Una subcategoría puede ir en la misma planilla que su categoría principal.
2. Para cada maestro, bajar la planilla vacía, completarla, subirla y aplicarla. Si son más de 1.000 filas, en varias planillas (ver abajo).
3. Al final, cargar el stock con «Importar stock contado…»: la planilla deja el stock de los productos en 0.

**Planillas grandes: de a 1.000 filas y sin nadie usando el sistema.** Medido en SQL Server con 3.334 clientes (Q-38, `PlanillaUnicaRendimientoSqlServerTests`):

- la vista previa tardó unos 38 s y aplicar unos 34 s;
- con la base sin RCSI, como en producción (A2), el listado de clientes de otra persona esperó lo mismo, y una consulta que espera más de 30 s termina con error;
- el proxy corta una página que tarda más de 1 minuto sin responder.

Por eso la carga inicial se hace antes de empezar a usar el sistema, con los archivos partidos en planillas de hasta 1.000 filas. Cada una se aplica toda junta o nada.

Una planilla del uso diario, de decenas de filas, tarda unos segundos y no frena a nadie.

**Atención: un solo camino por base.** En una misma base, la carga inicial se hace con el importador de maestros o con esta planilla, no con los dos. Lo creado por planilla no queda vinculado al sistema anterior: si después se corre el importador, lo que ya existe da conflicto y no se importa, y los proveedores con CUIT provisional se crean otra vez, duplicados. Después de importar sí se puede usar la planilla para cambiar lo importado. Más detalle en el [README](README.md#subir-planilla-crear-o-cambiar-pla-003-q-43).

## Deshacer «Subir planilla»

1. Abrir la planilla aplicada: en el listado, «Importar / Exportar» › «Importar planilla…», en «Tus últimas planillas», tocar «Ver».
2. Tocar «Deshacer la planilla» y confirmar. Lo que la planilla cambió vuelve a los datos de antes y lo que creó se da de baja, todo junto. El botón aparece solo con los permisos de lo que hizo la planilla: «Eliminar» del maestro si creó, y el de editar si cambió.
3. Si algo creado ya se usó (una venta, una compra, stock, un crédito, productos de una categoría o marca…) o si alguien cambió después algo de lo cambiado, no se deshace nada. La alerta de stock agotado que el sistema genera solo para un producto nuevo no cuenta como uso. La pantalla lista cada fila que lo impide y por qué. Lo usado se da de baja desde su pantalla, si corresponde; lo cambiado después se corrige a mano. Después se puede volver a intentar.
4. Una planilla deshecha queda «Deshecha», en su pantalla y en «Tus últimas planillas».

## Deshacer las planillas de antes («Dar de alta» y «Cambiar datos»)

Las planillas que se subieron antes de «Subir planilla» se siguen abriendo desde «Tus últimas planillas» de la ventana «Importar planilla…» (dicen «Dar de alta» o «Cambiar datos»), y se deshacen como antes, todo junto o nada:

- **Dar de alta:** se da de baja todo lo que creó la planilla. El botón aparece solo con «Eliminar» del maestro. Si alguno ya se usó, no se da de baja nada y la pantalla lista cada registro que lo impide.
- **Cambiar datos:** cada registro vuelve a los datos que tenía antes de la planilla. Si alguna fila cambió después (otra persona, otra planilla o el formulario), no vuelve ninguna: la pantalla lista las filas y las columnas que cambiaron, para corregirlas a mano.

## Cargar el stock contado

1. En Productos, filtrar el listado si hace falta (por ejemplo, por categoría, para contar por sectores). Tocar «Importar / Exportar» y después «Importar stock contado…».
2. En la ventana, tocar «Lo que ves en la lista, en Excel» (o «o en CSV»). Trae los productos activos de ese filtro con su stock de hoy.
3. Escribir en «Stock contado» cuántas unidades se contaron de cada producto: un número entero, sin puntos ni comas. Si no hay ninguno, 0. Dejar vacíos los que no se contaron.
4. Elegir el archivo y tocar «Subir y revisar». La vista previa muestra, por producto, el stock de hoy, el contado y la diferencia, cuántas unidades se suman y se restan en total y cuántos productos piden número de serie.
5. Tocar «Cargar el stock de N productos» y confirmar. Las filas con errores no se cargan; las demás, sí.
6. Para volver atrás: abrir la planilla desde «Tus últimas planillas» de la misma ventana («Ver») y tocar «Deshacer la planilla». Los productos que tuvieron otro movimiento después no se deshacen y quedan listados.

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

### Subir planilla

| Mensaje | Qué pasó | Qué hacer |
|---|---|---|
| «Elegí el archivo de la planilla.» | Se tocó «Subir y revisar» sin elegir el archivo | Elegir el archivo y subirlo |
| «Las columnas no coinciden con la planilla…» | Se agregaron, quitaron o movieron columnas, o se guardó en otro formato | Bajar la planilla de nuevo; guardarla como Excel o como CSV separado por punto y coma |
| «Es la planilla de antes: bajá la nueva en el paso 1 y pasale tus datos.» | Es una planilla «Cambiar datos» o «Dar de alta» bajada antes del cambio | Bajar la planilla nueva (lo filtrado o vacía) y pasar ahí los datos |
| «Esta planilla es de …: subila desde …» / «Es la planilla de antes, de …» | Se subió en las Planillas de otro maestro | Subirla donde dice el mensaje |
| «La planilla no tiene filas…» | Solo trae el encabezado | Escribir un registro por fila, desde la fila 2 |
| «Es obligatoria.» | En una fila que crea falta una columna obligatoria | Completarla. Si la fila tenía que cambiar uno que ya está, revisar su código, su documento o su CUIT |
| «Está más de una vez en la planilla (filas …)» / «El registro está más de una vez en la planilla (filas …)» | El mismo registro en dos filas: con el mismo Id, la misma clave, o una fila con su Id y otra con su clave | Dejar una sola |
| «… el mismo CUIT (…) está en las filas …» | El mismo CUIT real en una fila que crea y en otra que cambia | Dejar una sola |
| «La fila tiene Id, pero la columna «Control (no modificar)» falta o fue modificada…» | Se escribió un Id a mano, o se tocó la firma | Para crear, dejar el Id vacío; para cambiar, bajar la planilla de nuevo |
| «El Id no coincide con la columna «Control (no modificar)»: no cambies el Id.» / «La fila es de …, no de …» | Se cambió el Id, o se pegó una fila de otro maestro | Bajar la planilla de nuevo |
| «Código: no es el del registro de esta fila (…)…» / «Tipo y número de documento: no son los del cliente de esta fila…» | Se cambió el código o el documento en una fila con Id | El código y el documento no se cambian por planilla: corregirlos desde la pantalla del registro. Para otro registro, usar una fila nueva sin Id |
| «El CUIT 00000000000 es provisional: escribí el CUIT real.» / ««SIN DOMICILIO» es provisional…» / «El código de área 000 es provisional…» | En una fila que cambia, un valor provisional sobre un dato real | Dejar la celda vacía (no cambia) o escribir el dato real |
| «Escribí una de estas condiciones: …» | Una condición frente al IVA que no es de la lista. Al cambiar, tampoco vale «Pendiente de determinar» sobre una condición real | Elegir una de la lista. Al crear, si no se sabe, dejarla vacía |
| «No es un CUIT válido: revisá los números y el dígito verificador.» / «El CUIT tiene 11 números.» | CUIT mal escrito | Corregirlo. Si todavía no se sabe, dejarlo vacío: el proveedor se crea con el CUIT provisional |
| «Escribí Activo o Inactivo (también SI o NO).» | Otro valor en «Estado» | Corregirlo |
| «Es obligatoria en un producto activo. Para crearlo sin precio, escribí «Inactivo» en «Estado».» | Un producto nuevo, activo y sin precio de venta | Escribir el precio, o crearlo inactivo |
| «Estado: el producto no tiene precio de venta. Cargale el precio antes de volver a venderlo.» | Se quiso activar un producto que no tiene precio | Cargarle el precio con «Importar precios…» y después activarlo |
| «Tu rol no permite crear …: esta fila no está en el ERP…» / «Tu rol no permite editar …: esta fila cambia uno que ya existe.» | El rol no tiene el permiso de lo que hace esa fila | Quitar la fila o pedirle el permiso a un administrador |
| «No hay una categoría con el código …» / «No hay una marca…» / «No hay una alícuota de IVA activa…» | Un código que no está en «Listas válidas» | Usar uno de la lista |
| «… es una subcategoría…» / «La subcategoría … no es de la categoría …» | Categoría y subcategoría cruzadas | Poner la categoría principal y su subcategoría |
| «La categoría padre … no se puede crear: corregí su fila.» | La categoría padre está en la planilla pero tiene errores | Corregir la fila de la categoría padre |
| «Si es el mismo registro, descargalo en la planilla y cambialo en su fila (con su Id).» | La fila iba a crear un registro que ya está, escrito de otra forma (por ejemplo, el mismo documento con otro formato) | Bajarlo con lo filtrado y cambiarlo en su fila |
| «Con la dolarización activa los precios se cargan en dólares: los productos se dan de alta desde su pantalla…» | D5: con la dolarización activa, la planilla no crea productos | Crear esos productos desde su pantalla; las filas que cambian productos sí se pueden subir |
| «Una fila no se puede aplicar» / «N filas no se pueden aplicar» al aplicar | La planilla va toda junta y tiene filas con errores | Bajar las filas con error, corregirlas y subirla de nuevo |
| «Desde la vista previa cambió algo: …» con «Cambió desde la vista previa: subila de nuevo.» en una fila | Entre la vista previa y «Aplicar», alguien cambió uno de esos registros o creó a mano uno que la planilla iba a crear | Subir la planilla de nuevo: la vista previa nueva muestra lo de hoy |
| «Se modificó después de descargar la planilla: descargala de nuevo y volvé a cargar este cambio.» | Una fila con Id cuyo registro cambió después de bajar la planilla | Bajar la planilla de nuevo y volver a escribir el cambio |
| «No se pudo aplicar la planilla y no se cambió nada.» | Falla inesperada; la transacción se deshizo entera | Reintentar en unos minutos; si sigue, revisar el registro del servidor |

Los **avisos** no frenan la planilla, pero conviene leerlos:

| Aviso | Qué quiere decir |
|---|---|
| «Vacía: se completó con el CUIT provisional (00000000000)…» / «Vacía: queda «Pendiente de determinar»…» / el domicilio «SIN DOMICILIO» | Se crea con un valor provisional. Calidad de datos lo marca para completarlo después |
| «Posible duplicado de «…»» / «Posible duplicado de la fila …» | Hay otro proveedor con la misma razón social y alguno de los dos tiene el CUIT provisional. Se crea igual: revisar que no sea el mismo |
| «El costo, el precio y la alícuota no cambian con esta planilla: usá la planilla de costos y precios.» | Una fila que cambia un producto trae otro costo, precio o alícuota. No se cambian: para eso está «Cambiar precios» |
| «…: solo se usa al crear, así que no cambia en … que ya existe.» | Una fila que cambia trae otro valor en una columna «solo al crear». No se cambia |

### Deshacer

| Mensaje | Qué pasó | Qué hacer |
|---|---|---|
| «No se deshizo: … No se cambió ni se dio de baja nada…» o «No se deshizo: … No se dio de baja nada…», con «Ya se usó: tiene …» | Un registro creado por la planilla ya se usó | Darlo de baja desde su pantalla si corresponde, o dejar la planilla como está |
| «No se deshizo…» con «Se cambió después de aplicar la planilla: …» | Una fila que la planilla cambió se modificó después | Corregirla a mano |
| «Tu rol no permite dar de baja …: deshacer esta planilla da de baja lo que creó.» / «Tu rol no permite editar …: deshacer esta planilla vuelve a sus datos de antes lo que cambió.» | Falta el permiso de lo que hace el deshacer | Pedirlo a un administrador |
| «El registro ya no existe o fue dado de baja.» | Un registro de la planilla se borró | Nada que deshacer en esa fila; la planilla no se deshace |
| «…: el valor de antes ya no pasa las validaciones de hoy.» | El dato de antes ya no es válido (por ejemplo, otro registro tomó ese CUIT) | Corregirlo a mano |
| «Esta planilla ya se deshizo.» | Se tocó «Deshacer» dos veces | Nada: ya está deshecha |
| «Esta planilla no se aplicó: no hay nada para deshacer.» | Es una vista previa sin aplicar | Descartarla |
