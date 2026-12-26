# Planillas de precios, altas y deshacer

Estado al 2026-12-25: tandas T5 (precios, rama `task/cierre-pla-b`) y T6 (altas, deshacer y diccionario, rama `task/cierre-pla-c`) del cierre integral, sin fusionar. «Bajar la lista» y «Cambiar datos» (tanda A) se describen en el código (`Services/Planillas/`) y en el plan aprobado de planillas; sus columnas están en el diccionario. Este documento cubre las planillas de precios, las de altas y el deshacer.

| Documento | Contenido |
|---|---|
| Este archivo | Qué son, permisos, formatos, límites y garantías |
| [procedimientos.md](procedimientos.md) | Bajar, cambiar precios de productos, cambiar la planilla de una lista, dar de alta, deshacer y qué significa cada error |
| [diccionario-columnas.md](diccionario-columnas.md) | Cada columna de cada planilla que se sube: obligatoria o no, formato, valores válidos y notas. Se genera desde el código (PLA-005) |

## Qué son

1. **Cambiar precios de productos** (PLA-001). Se entra desde Productos › Planillas › «Cambiar precios» (`/Planillas/Precios`).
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

## Dar de alta con una planilla (PLA-003)

Se entra desde las Planillas de cada maestro (`/Planillas?entidad=<maestro>`), tarjeta «Dar de alta con una planilla», para clientes, proveedores, productos, categorías y marcas. Una planilla por maestro.

- Se baja vacía (Excel o CSV), con las hojas «Instrucciones» y «Listas válidas» (categorías, marcas, alícuotas, tipos de documento y condiciones frente al IVA del ERP). La hoja «Instrucciones» dice qué columnas son obligatorias y qué va en cada una. El detalle de cada columna está en el [diccionario](diccionario-columnas.md).
- Al subirla se arma una vista previa con «Qué se va a crear» y «No se pueden crear» (con el motivo). La vista previa hace una prueba completa en una transacción que se deshace: aplica las mismas reglas que «Crear», incluidos los servicios de cada maestro.
- **Todo o nada.** Si una fila tiene un error o un conflicto, no se crea ninguna. Las filas con problemas se bajan en una planilla para corregir, con la columna «Qué hay que corregir» (al subirla de nuevo no se lee).
- **No duplica.** Un código, CUIT o documento que ya existe (en el ERP o dos veces en el archivo) es un conflicto en su fila: la planilla solo crea, no modifica lo que existe. Subir el mismo archivo dos veces crea una sola vez: la segunda vista previa marca cada fila como ya existente.
- Cada registro se crea con el servicio del maestro (`AltaMaestros`, la misma pieza que usa `--importar-maestros`), con sus validaciones y su auditoría.
- **Proveedores (Q-15, N-38):** el CUIT tiene que ser real, con su dígito verificador. El CUIT provisional 00000000000 se rechaza en su fila: ese proveedor se da de alta desde su pantalla. Tampoco se aceptan el código de área 000 ni, en clientes, el domicilio provisional.
- **Clientes:** un posible duplicado de persona (el mismo número de persona con otro tipo de documento, por ejemplo DNI y CUIL) se crea y queda marcado en Calidad de datos (`CLI-DOC-POSIBLE-DUPLICADO`).
- **Productos:** el stock arranca en 0 (D4): se carga después con una compra o un ajuste. Con la dolarización activa los productos no se dan de alta por planilla (sus precios van en pesos): se ofrece la pantalla del producto.

## Deshacer (PLA-004)

| Planilla | Qué hace | Cuándo se rechaza entera |
|---|---|---|
| Dar de alta (Q-14) | Da de baja (baja lógica, con el `DeleteAsync` de cada servicio) todo lo que creó, en una transacción | Si cualquiera de los registros ya se usó: ventas, compras, movimientos de stock, créditos, productos de una categoría o marca, etc. La pantalla lista cuáles lo impiden y por qué. Un registro hijo que ya se dio de baja (por ejemplo un producto borrado) no frena a su categoría o marca, ni la alerta de stock agotado que el sistema genera solo para todo producto nuevo |
| Cambiar datos (Q-36) | Vuelve cada registro a los datos de antes de la planilla, con el servicio del maestro, en una transacción | Si cualquier fila cambió después de aplicar la planilla (el valor de hoy no es el que dejó la planilla), si el registro se dio de baja o si el valor de antes ya no pasa las validaciones de hoy. Lista las filas y las columnas |

- No hay deshacer parcial ni forzado. Un rechazo no cambia nada y queda guardado en la planilla (los primeros 200 motivos y el total) para verlo después.
- Se deshace una sola vez: la planilla pasa de aplicada a deshecha dentro de la misma transacción. Un segundo intento dice «Esta planilla ya se deshizo».
- Queda un evento de auditoría con el resultado. La planilla queda «Deshecha», también en «Tus planillas anteriores», que ahora tiene la columna «Planilla» (Dar de alta o Cambiar datos).

## Cargar el stock contado (stock inicial)

Se entra desde Productos › Planillas › «Cargar el stock» (`/Planillas/Stock`). Sirve para cargar el stock contado de muchos productos de una vez: por ejemplo el primer día, porque la importación de maestros y las altas por planilla dejan el stock en 0 y sin stock no se vende.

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
| Ver el costo en «Bajar la lista» de productos | «Ver» de Precios (N-37) |
| Dar de alta por planilla | «Ver» del maestro, «Planillas» del maestro (`<maestro>.importar`; categorías y marcas usan `productos.importar`) y «Crear» del maestro (`<maestro>.create`) |
| Deshacer una planilla de altas | Además, «Eliminar» del maestro (`<maestro>.delete`) |
| Deshacer «Cambiar datos» | Los mismos permisos que «Cambiar datos» (y `precios.apply` si la planilla cambió importes) |
| Cargar el stock contado y deshacerlo | Los del ajuste de stock de su pantalla: «Ver» y «Crear» de Movimientos de stock (`movimientos.view` y `movimientos.create`). La tarjeta aparece en las Planillas de productos para quien además puede entrar a ellas |

- Por defecto, `precios.importar` lo tienen solo SuperAdmin y Administrador (D6). El Gerente no lo recibe (N-34): ve y baja productos (`productos.view` y `productos.export`, Q-13), pero no los edita.
- El servidor controla cada permiso en cada acción. Sin el permiso, la respuesta es 403. Cada planilla se ve y se aplica solo por quien la subió.
- **Dolarización activa (D5).** Las dos planillas trabajan en pesos y no se ofrecen. En su lugar se muestra un enlace a «Precios en dólares» (Configuración › Moneda › Precios). El servidor rechaza bajar, subir, aplicar y deshacer.

## Formatos

- Excel (`.xlsx`, con la hoja «Datos», instrucciones y las columnas de referencia protegidas) o CSV separado por punto y coma, con BOM. Las dos van y vuelven igual.
- Los importes van en formato argentino (`1.234,56` o `1234,56`) con **2 decimales como máximo**. Si un importe tiene más, es un error de esa celda: no se redondea (Q-11.1).
- La última columna, «Control (no modificar)», es una firma del servidor. Lleva el Id del producto, y en la planilla de una lista también el Id de la lista. Además guarda la huella de los importes del momento de la descarga. Una firma modificada, un Id cambiado o una fila de otra lista son errores de esa fila.
- El costo de la planilla es el costo con IVA: lo que se le paga al proveedor. El envío, las percepciones y los otros costos del producto se le suman solos para formar el costo real, como en el formulario del producto.

## Límites

- Hasta 5.000 filas y 5 MB por archivo (los mismos de «Cambiar datos» y de las altas). Para más productos, se filtra el listado y se hace en partes.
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
- `Controllers/PlanillasController.cs` (acciones `*Precios` y `*Lista`) y `Views/Planillas/Precios.cshtml`, `LotePrecios.cshtml`, `Lista.cshtml` y `LoteLista.cshtml`.
- Las vistas previas son `ImportacionLote` de tipo `Precios` (4) y `PreciosLista` (5). Son valores nuevos del enum, sin migración.
- Altas y deshacer (T6):
  - `Services/Planillas/AltaMaestros.cs`: el alta de cada maestro con su servicio, compartida con el importador de maestros;
  - `AltasPlanilla.cs` (columnas de cada maestro), `PlanillaService.Altas.cs` (plantilla, vista previa, crear, filas para corregir y los dos deshacer) y `PlanillaAltasModelos.cs`;
  - las vistas previas de altas son `ImportacionLote` de tipo `Alta` (6) y el estado de una planilla deshecha es `Deshecho` (6): valores nuevos de los enums, sin migración;
  - `Views/Planillas/LoteAlta.cshtml`, `_DeshacerPlanilla.cshtml` (el bloque «Deshacer la planilla», en `Lote` y `LoteAlta`); «Tus planillas anteriores» es el parcial compartido `Shared/_PlanillasAnteriores` con `AccionAlta`, que suma la columna «Planilla»;
  - rutas: `DescargarAlta`, `SubirAlta`, `LoteAlta/{id}`, `ErroresAlta/{id}`, `AplicarAlta`, `DescartarAlta`, `DeshacerAlta` y `Deshacer` (de «Cambiar datos»).
- Diccionario: `Services/Planillas/DiccionarioPlanillas.cs` lo genera desde las mismas columnas que arman cada planilla; `DiccionarioPlanillasTests` falla si el documento difiere. Para regenerarlo: `BURY_DICCIONARIO_OUT="$PWD/docs/planillas/diccionario-columnas.md" dotnet test TheBuryProyect.Tests --filter DiccionarioPlanillasTests`.
- Pruebas:
  - `TheBuryProyect.Tests/Integration/PlanillasHttpTests.Precios.cs` y `PlanillasHttpTests.Altas.cs`, por HTTP;
  - `TheBuryProyect.Tests/Concurrency/PlanillaPreciosConcurrenciaSqlServerTests.cs` y `PlanillaAltasConcurrenciaSqlServerTests.cs` (`[PLA-C-01]` el bloqueo del importador, `[PLA-C-02]` dos «Crear» simultáneos de la misma planilla, `[PLA-C-03]` dos planillas con el mismo archivo), contra SQL Server, con `QA_RELEASE_TURNO=1` y `QA_FIN_CONC_SQL`.
