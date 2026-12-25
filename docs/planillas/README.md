# Planillas de precios

Estado al 2026-12-25: tanda T5 del cierre integral (rama `task/cierre-pla-b`), sin fusionar. Las planillas de datos de los maestros («Bajar la lista» y «Cambiar datos», tanda A) se describen en el código (`Services/Planillas/`) y en el plan aprobado de planillas. Este documento cubre las dos planillas de precios.

| Documento | Contenido |
|---|---|
| Este archivo | Qué son, permisos, formatos, límites y garantías |
| [procedimientos.md](procedimientos.md) | Bajar, cambiar precios de productos, cambiar la planilla de una lista, deshacer y qué significa cada error |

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

## Permisos

| Acción | Permisos |
|---|---|
| Entrar a cualquiera de las dos planillas | «Planillas: cambiar precios por planilla» (`precios.importar`), «Ver» de Precios (`precios.view`, el costo) y «Ver» y «Exportar» de Productos |
| Cambiar precios de productos | Además, «Aplicar cambio» de Precios (`precios.apply`) |
| Deshacer una planilla de precios de productos | Además, «Revertir cambio» de Precios (`precios.revert`), como revertir un cambio desde el Catálogo |
| Planilla de una lista | Además, «Simular cambio» de Precios (`precios.simulate`). Aprobar, aplicar y revertir el lote se hacen en Cambios de precios, con sus permisos |
| Ver el costo en «Bajar la lista» de productos | «Ver» de Precios (N-37) |

- Por defecto, `precios.importar` lo tienen solo SuperAdmin y Administrador (D6). El Gerente no lo recibe (N-34): ve y baja productos (`productos.view` y `productos.export`, Q-13), pero no los edita.
- El servidor controla cada permiso en cada acción. Sin el permiso, la respuesta es 403. Cada planilla se ve y se aplica solo por quien la subió.
- **Dolarización activa (D5).** Las dos planillas trabajan en pesos y no se ofrecen. En su lugar se muestra un enlace a «Precios en dólares» (Configuración › Moneda › Precios). El servidor rechaza bajar, subir, aplicar y deshacer.

## Formatos

- Excel (`.xlsx`, con la hoja «Datos», instrucciones y las columnas de referencia protegidas) o CSV separado por punto y coma, con BOM. Las dos van y vuelven igual.
- Los importes van en formato argentino (`1.234,56` o `1234,56`) con **2 decimales como máximo**. Si un importe tiene más, es un error de esa celda: no se redondea (Q-11.1).
- La última columna, «Control (no modificar)», es una firma del servidor. Lleva el Id del producto, y en la planilla de una lista también el Id de la lista. Además guarda la huella de los importes del momento de la descarga. Una firma modificada, un Id cambiado o una fila de otra lista son errores de esa fila.
- El costo de la planilla es el costo con IVA: lo que se le paga al proveedor. El envío, las percepciones y los otros costos del producto se le suman solos para formar el costo real, como en el formulario del producto.

## Límites

- Hasta 5.000 filas y 5 MB por archivo (los mismos de «Cambiar datos»). Para más productos, se filtra el listado y se hace en partes.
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
- Pruebas:
  - `TheBuryProyect.Tests/Integration/PlanillasHttpTests.Precios.cs`, por HTTP;
  - `TheBuryProyect.Tests/Concurrency/PlanillaPreciosConcurrenciaSqlServerTests.cs`, contra SQL Server, con `QA_RELEASE_TURNO=1` y `QA_FIN_CONC_SQL`.
