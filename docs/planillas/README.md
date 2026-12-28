# Planillas: subir planilla, precios, stock y deshacer

Estado al 2026-12-27: las planillas de precios (T5, #443), las altas y el deshacer (T6, #444), el stock contado (#450) y «Subir planilla» (Q-43, #453) están en `main`. «Subir planilla» juntó las dos que había para los maestros: «Cambiar datos con una planilla» (tanda A) y «Dar de alta con una planilla» (PLA-003).

**Dónde se entra (desde el 2026-12-27).** Todo se hace desde el listado de cada maestro (Clientes, Proveedores y, en Inventario, Productos, Categorías y Marcas), con el botón **«Importar / Exportar»** y un **«?»** al lado que lo explica. Ya no hay páginas «Planillas de …»: las direcciones de antes llevan al listado.
- **Exportar a Excel o en CSV** baja lo que se ve en la lista. Con el permiso de importar, es la misma planilla que se vuelve a subir; sin él, la lista para consultar, que no se sube (se describe en el código, `Services/Planillas/`).
- **Importar planilla…** abre una ventana con los tres pasos: bajar, completar y elegir el archivo. «Subir y revisar» lleva a la vista previa, que sigue siendo una página y vuelve al listado.
- En Productos, también **Importar precios…** e **Importar stock contado…**, cada una en su ventana.
- Un error al subir vuelve al listado con la ventana abierta y el mensaje junto al campo del archivo. Las columnas de cada planilla están en el diccionario.

| Documento | Contenido |
|---|---|
| Este archivo | Qué son, permisos, formatos, límites y garantías |
| [procedimientos.md](procedimientos.md) | Subir planilla (crear o cambiar), cambiar precios de productos, cambiar la planilla de una lista, cargar el stock, deshacer y qué significa cada error |
| [diccionario-columnas.md](diccionario-columnas.md) | Cada columna de cada planilla que se sube: obligatoria o no, formato, valores válidos y notas. Se genera desde el código (PLA-005) |

## Qué son

1. **Cambiar precios de productos** (PLA-001). Se entra desde Inventario › Productos › «Importar / Exportar» › «Importar precios…», una ventana del listado (`/Planillas/Precios` lleva ahí).
   - La planilla trae lo que muestra el listado de productos, con el mismo filtro.
   - Trae el costo con IVA de hoy, el precio de venta base y el margen de referencia.
   - Se completan solo dos columnas: «Costo nuevo» y «Precio nuevo».
   - Al subirla, se arma una vista previa. «Aplicar» cambia todo junto, en una sola transacción, y deja un evento de precios con alcance «planilla». El evento guarda el historial del costo y del precio de cada producto.
   - «Deshacer» vuelve el costo y el precio a como estaban.
2. **Planilla de una lista** (PLA-002). Se entra desde Listas de precios › Precios de la lista › «Planilla de la lista» (`/Planillas/Lista/{id}`).
   - La planilla trae los productos con precio en esa lista. Si se pide, trae también los productos activos que no tienen precio en ella.
   - Se completan «Precio nuevo» y «Quitar de la lista» (SI o NO).
   - Al subirla se arma una vista previa. Al confirmarla se crea un lote de precios en Cambios de precios (Q-12). El lote agrega, cambia y quita productos de la lista.
   - El lote sigue su circuito habitual: aprobar, aplicar y revertir, cada paso con su permiso. Hasta que se aplica, no cambia ningún precio.
   - Quitar un producto cierra su precio en la lista: desde ahí la venta cobra el precio base (D1). Las demás listas no cambian.
   - Quitar rige desde que se aplica el lote: un lote que quita productos no admite fecha de vigencia futura.
   - Al aplicar, el lote vuelve a comparar lo que vio quien lo aprobó: los precios de la lista, el costo del producto de cada agregado y el precio base de cada quitado. Si algo cambió, no se aplica nada y hay que volver a armarlo.

La corrección de productos de Calidad de datos ya no trae el costo ni el precio (Q-11.3): se cambian con la planilla de precios.

## Subir planilla: crear o cambiar (PLA-003, Q-43)

Se entra desde el listado de cada maestro: «Importar / Exportar» › «Importar planilla…», una ventana, para clientes, proveedores, productos, categorías y marcas. Una planilla por maestro. **Crea lo que no existe y cambia lo que ya existe.** Reemplaza las tarjetas «Cambiar datos con una planilla» y «Dar de alta con una planilla» (decisión Q-43 del propietario, 2026-12-26).

- **Cómo identifica cada fila**, en este orden:
  1. Con «Id» y su «Control (no modificar)» tal como se bajaron: cambia ese registro. Un Id sin su firma, con la firma de otro registro o con la de otra planilla es un error de la fila.
  2. Sin Id, si su clave ya está en el ERP: cambia ese registro. La clave es el código (productos, categorías y marcas), el tipo y número de documento (clientes) o el CUIT real (proveedores).
  3. Si no, crea un registro nuevo. El CUIT provisional 00000000000 nunca es clave: esa fila siempre crea un proveedor.
- **Dos formas de bajarla** (Excel o CSV, con las hojas «Instrucciones» y «Listas válidas»):
  - **lo filtrado** («Exportar» del menú, o «Lo que ves en la lista» en la ventana), para cambiar: trae los registros del listado, cada uno con su Id y su firma. En Excel, el Id y «Control» están bloqueados y el resto queda libre, también para sumar filas nuevas abajo. Las columnas «solo al crear» vienen vacías, así la planilla nunca muestra el costo;
  - **vacía** («Vacía, para cargar nuevos» en la ventana), para cargar registros nuevos: sin datos y sin bloquear.
  - El detalle de cada columna (qué identifica, qué se cambia, qué solo cuenta al crear y qué hace «Estado») está en el [diccionario](diccionario-columnas.md).
- **Vista previa.** Al subirla se ve «Qué se va a crear», «Qué va a cambiar» (antes y después), «Con errores» y los avisos. La vista previa hace una prueba completa en una transacción que se deshace: primero los cambios y después las altas, con los servicios de cada maestro.
- **Todo o nada.** Una fila con un error, un conflicto, un registro que cambió después de bajar la planilla o uno que ya no existe frena la planilla entera: no se crea ni se cambia nada. Las filas con error se bajan aparte («Bajar las filas con error»), con la columna «Qué hay que corregir» al final, que al subirla de nuevo no se lee.
- **Al aplicar se vuelve a leer todo** con los datos de ese momento. Si algo cambió desde la vista previa, no se aplica nada y cada fila dice el motivo. Por ejemplo, si alguien creó a mano un código que la planilla iba a crear, esa fila no pasa a cambiarlo: «Cambió desde la vista previa: subila de nuevo».
- **Subir dos veces el mismo archivo no duplica:** la segunda vez cada fila encuentra su registro y queda «sin cambios». La excepción es el proveedor sin CUIT o con el provisional: se vuelve a crear, con el aviso de posible duplicado.
- **Valores provisionales al crear** (reemplaza Q-15 en esta planilla). Al crear se aceptan el CUIT 00000000000, «SIN DOMICILIO», el código de área 000 y la condición «Pendiente de determinar». Si el CUIT del proveedor, el domicilio del cliente o su condición frente al IVA vienen vacíos, se completan con el provisional y la fila lo avisa. Calidad de datos los marca al guardar, para completarlos después.
- **Valores provisionales al cambiar.** Poner un provisional sobre un dato real es un error de la fila. Sobre otro provisional, o vacío, no cambia nada.
- **Teléfonos del cliente** (desde el 2026-12-28): cuatro columnas, «Código de área», «Teléfono», «Código de área alternativo» y «Teléfono alternativo».
  - Una celda vacía no cambia nada, como en el resto de la planilla.
  - El código de área se guarda tal cual, como texto: con el `000` (todavía no se sabe) y los ceros de adelante. El `000` completa un área vacía, pero no reemplaza una real.
  - Al número solo se le quitan los espacios y los guiones: el 15 queda y ningún dígito se agrega ni se quita. Un número que empieza con `000` es un error de la fila: el `000` va en el código de área.
  - El área nunca se deduce. Lo que no cumple el formato (2 a 4 números de área, 6 a 10 de número) se guarda y queda marcado en Calidad de datos, sin frenar la planilla.
  - Un `0221` guardado y un `221` en la planilla (Excel quita el cero de adelante) no son un cambio.
  - **La planilla de clientes de antes**, sin las dos columnas de área (bajada hasta el 2026-12-28), se sigue subiendo: sus filas cambian lo que traen y no tocan las áreas. Una columna que no está no cambia nada, igual que una celda vacía.
- **«Estado»:** Activo o Inactivo (también SI o NO). Al crear, vacía es Activo e «Inactivo» crea el registro inactivo. Al cambiar, vacía no cambia. Un producto inactivo se puede crear sin precio; uno activo, no.
- **Lo que no cambia en un registro que ya existe:**
  - la clave: el código y el documento no se cambian por planilla (el CUIT del proveedor sí se corrige, en la fila con su Id);
  - las columnas «solo al crear»: la alícuota, el costo, el precio de venta y «Requiere número de serie» del producto, la categoría padre y el CUIL/CUIT del cliente. Si una fila que cambia trae ahí otro valor, avisa sin frenar: «El costo, el precio y la alícuota no cambian con esta planilla: usá la planilla de costos y precios.». **Los precios y costos de lo que ya existe se cambian con la planilla de precios** («Cambiar precios»);
  - el stock, nunca: se carga con «Importar stock contado».
- **Entre filas:** el mismo registro dos veces (por Id, por clave o por los dos) y el mismo CUIT real en dos filas son errores en todas ellas.
- **Posible duplicado de proveedor:** si la razón social coincide con la de otro proveedor (del ERP o de otra fila) y alguno de los dos tiene el CUIT provisional, la fila avisa «Posible duplicado de …» y se crea igual. Calidad de datos lo marca con `PRV-POSIBLE-DUPLICADO`.
- **Clientes:** un posible duplicado de persona (el mismo número con otro tipo de documento, por ejemplo DNI y CUIL) se crea y queda marcado en Calidad de datos (`CLI-DOC-POSIBLE-DUPLICADO`). Para crear un cliente hacen falta su tipo y número de documento: los clientes sin documento no se cargan por planilla (pendiente de decisión del propietario).
- **Productos:** el stock arranca en 0 (D4). Con la dolarización activa la planilla no crea productos (sus precios van en pesos): esas filas son un error y el resto de la planilla tampoco se aplica. Cambiar productos que ya existen sí se puede.
- Cada registro se crea con el alta del maestro (`AltaMaestros`, la misma pieza que usa `--importar-maestros`) y se cambia con el `UpdateAsync` de su servicio, el mismo de su pantalla, con sus validaciones y su auditoría.
- **Planillas de antes.** Una planilla «Cambiar datos» o «Dar de alta» bajada antes del cambio se rechaza: «Es la planilla de antes: bajá la nueva en el paso 1 y pasale tus datos.». Las que ya se habían subido se siguen viendo, aplicando y deshaciendo como antes. Un enlace guardado a la planilla de altas vacía baja la planilla nueva vacía.

> **Un solo camino por base para la carga inicial.** En una misma base, lo cargado con «Subir planilla» no convive con una importación posterior con `--importar-maestros`. Lo que crea la planilla no queda vinculado al sistema anterior (no tiene `RegistrosOrigen`), así que el importador no lo reconoce: los códigos, documentos y CUIT reales que ya existen dan conflicto y no se importan, ni tampoco lo que depende de ellos (por ejemplo, los productos de una categoría en conflicto); y los proveedores con CUIT provisional se crean otra vez, duplicados. Hay que elegir: el importador o la planilla. Al revés sí se puede: después de importar, la planilla encuentra cada registro por su clave y lo cambia (un proveedor con CUIT provisional, solo desde lo filtrado, con su Id). Ver [importación de maestros](../importacion-maestros/README.md).

## Deshacer (PLA-004)

| Planilla | Qué hace | Cuándo se rechaza entera |
|---|---|---|
| Subir planilla (Q-43, con el criterio de Q-14 y Q-36) | En una transacción, primero vuelve cada registro cambiado a los datos de antes y después da de baja (baja lógica, con el `DeleteAsync` de cada servicio) lo que creó. Un dato de antes que era provisional (por ejemplo «SIN DOMICILIO») vuelve tal cual y Calidad de datos lo vuelve a marcar | Si algo creado ya se usó, o si algo cambiado se modificó después de aplicar la planilla o se dio de baja. La pantalla lista las filas y el motivo de cada una |
| Dar de alta, de antes (Q-14) | Da de baja (baja lógica, con el `DeleteAsync` de cada servicio) todo lo que creó, en una transacción | Si cualquiera de los registros ya se usó: ventas, compras, movimientos de stock, créditos, productos de una categoría o marca, etc. La pantalla lista cuáles lo impiden y por qué. Un registro hijo que ya se dio de baja (por ejemplo un producto borrado) no frena a su categoría o marca, ni la alerta de stock agotado que el sistema genera solo para todo producto nuevo |
| Cambiar datos, de antes (Q-36) | Vuelve cada registro a los datos de antes de la planilla, con el servicio del maestro, en una transacción | Si cualquier fila cambió después de aplicar la planilla (el valor de hoy no es el que dejó la planilla), si el registro se dio de baja o si el valor de antes ya no pasa las validaciones de hoy. Lista las filas y las columnas |

- No hay deshacer parcial ni forzado. Un rechazo no cambia nada y queda guardado en la planilla (los primeros 200 motivos y el total) para verlo después.
- Se deshace una sola vez: la planilla pasa de aplicada a deshecha dentro de la misma transacción. Un segundo intento dice «Esta planilla ya se deshizo».
- Queda un evento de auditoría con el resultado. La planilla queda «Deshecha», también en «Tus planillas anteriores» (en la ventana del listado, «Tus últimas planillas»), que tiene la columna «Planilla» («Subir planilla», o «Dar de alta» y «Cambiar datos» para las de antes). En «Subir planilla» el resultado dice cuántos creó y cuántos cambió.

## Cargar el stock contado (stock inicial)

Se entra desde Inventario › Productos › «Importar / Exportar» › «Importar stock contado…», una ventana del listado (`/Planillas/Stock` lleva ahí). Sirve para cargar el stock contado de muchos productos de una vez: por ejemplo el primer día, porque la importación de maestros y «Subir planilla» dejan el stock en 0 y sin stock no se vende.

- La planilla trae los productos **activos** de lo filtrado en el listado, con su stock de hoy. Se completa solo «Stock contado»: una cantidad entera, 0 o más (las ventas descuentan unidades enteras). Vacía, el stock no cambia.
- **El ajuste es absoluto.** El producto queda con lo contado y el movimiento registra la diferencia (contado − actual), con el ajuste de stock de siempre (`MovimientoStockService.RegistrarAjusteAsync`, tipo Ajuste). Motivo: «Stock inicial por planilla, lote N».
- **Fila por fila.** Una fila con un error (negativo, decimales, texto, un código que no existe) no se carga y las demás sí, a diferencia de las planillas de precios.
- **Lo que cambió no se pisa.** La firma de cada fila guarda el stock del momento de la descarga: si cambió antes de subirla, la fila es un conflicto. Al aplicar, cada fila vuelve a comparar el stock con el de la vista previa; si cambió (una venta en el medio), no se carga y se informa. La RowVersion del producto cubre un cambio entre ese control y el guardado.
- **No duplica.** Cada ajuste lleva un RequestId fijo por planilla y producto, y la vista previa se aplica una sola vez. Subir de nuevo la misma planilla ya no trae diferencias.
- **Productos con número de serie.** Se cargan como en un ajuste de stock: el stock queda sin números de serie. La vista previa dice cuántos son y lo avisa en cada fila.
- **Deshacer.** Vuelve cada producto al stock de antes con otro ajuste (motivo «Deshacer el stock inicial por planilla, lote N»), solo si el producto no tuvo movimientos después de la planilla y sigue con el stock que ella le dejó. **A diferencia de PLA-004, es parcial:** los productos que tuvieron una venta, una compra u otro ajuste después no se tocan y quedan listados, para corregirlos a mano.
- En el CSV se puede agregar una fila con solo el «Código» y el «Stock contado»: el producto se busca por su código. Un código que no existe, o de un producto desactivado, es un error de esa fila.
- La vista previa es un `ImportacionLote` de tipo `StockInicial` (7): un valor nuevo del enum, sin migración.

## Permisos

| Acción | Permisos |
|---|---|
| Entrar a cualquiera de las dos planillas | «Planillas: cambiar precios por planilla» (`precios.importar`), «Ver» de Precios (`precios.view`, el costo) y «Ver» y «Exportar» de Productos |
| Cambiar precios de productos | Además, «Aplicar cambio» de Precios (`precios.apply`) |
| Deshacer una planilla de precios de productos | Además, «Revertir cambio» de Precios (`precios.revert`), como revertir un cambio desde el Catálogo |
| Planilla de una lista | Además, «Simular cambio» de Precios (`precios.simulate`). Aprobar, aplicar y revertir el lote se hacen en Cambios de precios, con sus permisos |
| Ver el costo en la lista de productos para consultar («Exportar» sin el permiso de importar) | «Ver» de Precios (N-37) |
| Subir planilla | «Ver» del maestro y «Planillas: subir planillas (crear o cambiar datos)» del maestro (`<maestro>.importar`; categorías y marcas usan `productos.importar`). Para crear, además «Crear» del maestro (`<maestro>.create`); para cambiar, «Exportar» del maestro (la planilla trae sus datos; categorías y marcas, el de Productos) y su permiso de edición (`clientes.edit`, `proveedores.update`, `productos.update`, `categorias.update` o `marcas.update`). Con uno solo de los dos, la ventana aparece y la fila que necesita el otro es un error de esa fila. Bajar la vacía pide poder crear; bajar lo filtrado, poder cambiar |
| Deshacer «Subir planilla» | Si creó, «Eliminar» del maestro (`<maestro>.delete`); si cambió, los mismos permisos que para cambiar |
| Ver, aplicar y deshacer las planillas «Dar de alta» y «Cambiar datos» de antes | Los de antes: «Crear» del maestro (y «Eliminar» para deshacer) en las de altas; la edición del maestro (y `precios.apply` si la planilla cambió importes) en las de «Cambiar datos» |
| Cargar el stock contado y deshacerlo | Los del ajuste de stock de su pantalla: «Ver» y «Crear» de Movimientos de stock (`movimientos.view` y `movimientos.create`). «Importar stock contado…» aparece en «Importar / Exportar» de Productos, también para quien no exporta ni importa (por ejemplo, el Repositor) |

- El permiso `importar` de Clientes, Proveedores y Productos se llamaba «Planillas: cambiar datos por planilla». Desde Q-43 se llama «Planillas: subir planillas (crear o cambiar datos)», porque también sirve para crear. La clave no cambió: los roles que lo tenían lo siguen teniendo, y el nombre nuevo se actualiza solo en las bases existentes al arrancar el ERP (el seeder actualiza el nombre de cada acción), sin migración.
- Por defecto, `precios.importar` y el `importar` de los maestros lo tienen solo SuperAdmin y Administrador (D6). El Gerente no lo recibe (N-34): ve y baja productos (`productos.view` y `productos.export`, Q-13), pero no los edita.
- El servidor controla cada permiso en cada acción. Sin el permiso, la respuesta es 403. Cada planilla se ve y se aplica solo por quien la subió.
- **Dolarización activa (D5).** Las dos planillas trabajan en pesos y no se ofrecen. En su lugar se muestra un enlace a «Precios en dólares» (Configuración › Moneda › Precios). El servidor rechaza bajar, subir, aplicar y deshacer.

## Formatos

- Excel (`.xlsx`, con la hoja «Datos», instrucciones y las columnas de referencia protegidas) o CSV separado por punto y coma, con BOM. Las dos van y vuelven igual.
- Los importes van en formato argentino (`1.234,56` o `1234,56`) con **2 decimales como máximo**. Si un importe tiene más, es un error de esa celda: no se redondea (Q-11.1).
- La última columna, «Control (no modificar)», es una firma del servidor. Lleva el Id del producto, y en la planilla de una lista también el Id de la lista. Además guarda la huella de los importes del momento de la descarga. Una firma modificada, un Id cambiado o una fila de otra lista son errores de esa fila.
- El costo de la planilla es el costo con IVA: lo que se le paga al proveedor. El envío, las percepciones y los otros costos del producto se le suman solos para formar el costo real, como en el formulario del producto.

## Límites

- Hasta 5.000 filas y 5 MB por archivo (los mismos de «Subir planilla»). Para más productos, se filtra el listado y se hace en partes.
- «Subir planilla» con miles de filas: mientras se arma la vista previa y mientras se aplica, los listados de ese maestro esperan a que termine (Q-38). Con 3.334 clientes, en una prueba con SQLite, la vista previa tardó 25 s y aplicarla, 15 s. Falta medirlo en SQL Server: detrás del proxy (Caddy), una petición que pasa 60 s sin responder se corta.
- Cada celda puede tener hasta 2.000 caracteres.
- El precio tiene que ser mayor que cero. El costo con IVA puede ser cero. Ningún importe, ni el costo real, puede superar el tope de montos del ERP.
- Una fila por producto: un producto repetido es un error en todas sus filas.

## Garantías

- **Vista previa sin efectos.** Subir la planilla no cambia ningún precio. Descartarla tampoco.
- **Todo o nada.** Si alguna fila tiene un error o un conflicto, no se aplica ninguna. «Aplicar» vuelve a comparar cada producto con la vista previa dentro de la transacción. Si alguno cambió, no se cambia ninguno. Una falla a mitad de camino deshace la transacción entera, y la vista previa sigue pendiente.
- **Una sola vez.** La vista previa pasa de pendiente a aplicada dentro de la misma transacción. Un segundo «Aplicar» simultáneo espera y después la encuentra usada. Lo cubre una prueba contra SQL Server.
- **Lo que cambió después de bajar la planilla no se pisa.** Una fila cuyo costo o precio cambió desde la descarga se marca «Cambió después de descargar» y frena la planilla.
- **Deshacer (Q-11.2).** Vuelve el costo y el precio de todos los productos de la planilla. Se rechaza entera si cualquiera de ellos cambió de costo o de precio después: por su importe actual o por un registro posterior en su historial. No hay deshacer parcial ni forzado. El evento de una planilla no se revierte desde el historial del catálogo, porque así volvería el precio sin el costo.
- **Auditoría.** Queda registro de la descarga, la subida, la aplicación, el deshacer y el lote armado, con usuario, fecha y detalle. El evento de precios y el historial de cada producto guardan el usuario y la fecha.

## Piezas

- `Services/Planillas/PlanillaService.Precios.cs` y `PlanillaService.Lista.cs`: lectura, firma, vista previa y confirmación. Reusan el lector y el escritor de planillas de la tanda A.
- `Services/PrecioService.cs`, región «Planillas de precios (T5)»:
  - `AplicarPreciosPorPlanillaAsync` y `DeshacerPreciosPorPlanillaAsync` para la planilla de productos;
  - `CrearLoteDesdePlanillaAsync` para la de una lista.
- `AplicarBatchAsync` y `RevertirBatchAsync` reconocen los productos agregados y quitados del lote. Los guardan en su `AlcanceJson`, así que no hace falta una migración.
- `Controllers/PlanillasController.cs` (acciones `*Precios` y `*Lista`), la ventana «Importar precios» de `PlanillasMenu` y `Views/Planillas/LotePrecios.cshtml`, `Lista.cshtml` y `LoteLista.cshtml`.
- Las vistas previas son `ImportacionLote` de tipo `Precios` (4) y `PreciosLista` (5). Son valores nuevos del enum, sin migración.
- «Subir planilla» (Q-43):
  - `Services/Planillas/PlanillaUnica.cs`: las columnas de cada maestro y su papel (Id, clave, se cambia, solo al crear, Estado, firma), tomadas de las de altas (`AltasPlanilla`) y de las que se cambian (`PlantillaCorreccion.CamposDatos`), sin copiarlas; el título y las instrucciones;
  - `PlanillaService.Unica.cs` (bajar, vista previa, aplicar, filas con error, deshacer) y `PlanillaUnicaModelos.cs`; el perfil `PerfilPlanilla.Unica` firma las filas con su propio propósito;
  - la vista previa es un `ImportacionLote` de tipo `Planilla` (8): un valor nuevo del enum, sin migración;
  - «Importar / Exportar» (2026-12-27): `ViewComponents/PlanillasMenuViewComponent.cs` y `Views/Shared/Components/PlanillasMenu/` (el menú, el «?» en `_Ayuda.cshtml` y las ventanas, con el parcial `_PlanillaPasos`), `wwwroot/js/planillas-menu.js` (los enlaces de Exportar toman el filtro cuando el listado filtra sin recargar) y `wwwroot/js/planilla-archivo.js` (el error «Elegí el archivo de la planilla.» junto al campo); `Views/Planillas/LotePlanilla.cshtml` (vista previa y resultado);
  - rutas: `Descargar` (lo filtrado, o con `vacia=true` la vacía), `Subir`, `Lote/{id}`, `Errores/{id}`, `Aplicar`, `Descartar` y `Deshacer`. Las cuatro últimas y `Lote` eligen por el tipo del lote, así siguen sirviendo para las planillas «Cambiar datos» de antes. `DescargarAlta` lleva a la vacía nueva y se quitó `SubirAlta`;
  - pruebas: `TheBuryProyect.Tests/Unit/PlanillaUnicaColumnasTests.cs`, `PlanillaUnicaAltasTests.cs` e `Integration/PlanillaUnica*Tests.cs` (vista previa, aplicar, deshacer y la medición con muchas filas, que corre con `QA_PLANILLA_UNICA_PERF=1`), y `PlanillasHttpTests.Subir.cs` por HTTP.
- Altas y deshacer (T6), que «Subir planilla» reutiliza:
  - `Services/Planillas/AltaMaestros.cs`: el alta de cada maestro con su servicio, compartida con el importador de maestros;
  - `AltasPlanilla.cs` (columnas de cada maestro), `PlanillaService.Altas.cs` (plantilla, vista previa, crear, filas para corregir y los dos deshacer) y `PlanillaAltasModelos.cs`;
  - las vistas previas de altas son `ImportacionLote` de tipo `Alta` (6) y el estado de una planilla deshecha es `Deshecho` (6): valores nuevos de los enums, sin migración;
  - `Views/Planillas/LoteAlta.cshtml`, `_DeshacerPlanilla.cshtml` (el bloque «Deshacer la planilla», en `Lote` y `LoteAlta`); «Tus planillas anteriores» es el parcial compartido `Shared/_PlanillasAnteriores` con `AccionAlta`, que suma la columna «Planilla»;
  - rutas que quedan para las planillas de altas que ya se subieron: `LoteAlta/{id}`, `ErroresAlta/{id}`, `AplicarAlta`, `DescartarAlta` y `DeshacerAlta`.
- Diccionario: `Services/Planillas/DiccionarioPlanillas.cs` lo genera desde las mismas columnas que arman cada planilla; `DiccionarioPlanillasTests` falla si el documento difiere. Para regenerarlo: `BURY_DICCIONARIO_OUT="$PWD/docs/planillas/diccionario-columnas.md" dotnet test TheBuryProyect.Tests --filter DiccionarioPlanillasTests`.
- Pruebas:
  - `TheBuryProyect.Tests/Integration/PlanillasHttpTests.Precios.cs` y `PlanillasHttpTests.Altas.cs`, por HTTP;
  - `TheBuryProyect.Tests/Concurrency/PlanillaPreciosConcurrenciaSqlServerTests.cs` y `PlanillaAltasConcurrenciaSqlServerTests.cs` (`[PLA-C-01]` el bloqueo del importador, `[PLA-C-02]` dos «Crear» simultáneos de la misma planilla, `[PLA-C-03]` dos planillas con el mismo archivo), contra SQL Server, con `QA_RELEASE_TURNO=1` y `QA_FIN_CONC_SQL`.
