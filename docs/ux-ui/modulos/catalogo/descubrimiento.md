# Catálogo (Inventario): descubrimiento técnico

> Estado al 2026-12-26, **antes del rediseño**, sobre `main` 0f8b3546. Lo escribió el Agente 1 de la metodología en solo
> lectura (código y búsqueda textual, sin navegador). Las líneas citadas son de ese commit. Desde entonces, #459 reemplazó
> las páginas de Planillas (CAT-52 a CAT-58) por el menú «Importar / Exportar», y el rediseño cambió buena parte de lo que se
> describe acá: lo vigente está en [validacion.md](validacion.md).

**Límites de la evidencia**
- Nada fue abierto en navegador ni ejecutado; todo sale de lectura de código.
- No usé `codebase-memory-mcp` (índice posiblemente atrasado); la evidencia es lectura directa y búsqueda textual.
- Solo vi por grep, o leí en parte: las vistas de `ListaPrecio`, `CambiosPrecios`, `AlertaStock` y `MovimientoStock`, y `Views/Producto/Unidades.cshtml` y `Views/Catalogo/_ProductoDialogos.cshtml` más allá de los tramos citados.
- No revisé los `expected-tests.json` de las carpetas e2e.

Abreviaturas de controladores: Cat = `Controllers/CatalogoController.cs`, Prod = `ProductoController.cs`, AS = `AlertaStockController.cs`, MS = `MovimientoStockController.cs`, LP = `ListaPrecioController.cs`, CP = `CambiosPreciosController.cs`, PL = `PlanillasController.cs`.

## 1. Inventario de interfaces

El módulo se llama «Inventario» en el menú y lo define `Helpers/NavegacionModulos.cs:102-116` con ocho controladores: Catalogo, Producto, Categoria, Marca, MovimientoStock, AlertaStock, ListaPrecio y CambiosPrecios. Por tareas de usuario alcanza además a Planillas, CalidadDatos, PreciosDolares y ValoracionStock, que no figuran en esa lista.

- **Pantalla única con cinco secciones por URL:** `/Catalogo?tab=productos|categorias|marcas|alertas|movimientos`, más el enlace «Precios» a `ListaPrecio/Index` (`Views/Catalogo/Index_tw.cshtml:57-77`).
- **Superficies sin URL en Productos:** dos drawers de producto con cinco pestañas cada uno, diálogo de comisión, drawer de historial de precios, asistente «Ajustar precio base» de tres pasos, diálogo «Movimientos y costos», popover de menú de fila, popover «Columnas», barra de selección, confirmaciones dinámicas (`InvUI.confirmar`) y «¿Descartar los cambios?».
- **Páginas de producto:** ficha de inventario, unidades (cuatro pestañas por hash), historial de unidad e «Inventario global».
- **Stock:** alertas (listado, detalle, críticos, estadísticas, por producto), movimientos (listado, Kardex con «Imprimir / PDF», alta en modal y alta en página completa).
- **Precios:** listas (ABM, precios por lista, fijar precio, ayuda con simulador) y cambios por lotes (simular, vista previa, autorizar, aplicar, revertir, historial con exportación a Excel).
- **Planillas:** índice por entidad, descargas Excel/CSV, subida, lotes de datos, altas, precios, stock y lista de precios.
- **Condicionadas por estado o configuración:**
  - Dólar activo: columnas US$ y nota de cotización, enlace a `PreciosDolares`, alta por planilla bloqueada (`ViewData["AltaDolarizada"]`), y planillas de precios y de lista reemplazadas por un aviso (`Views/Planillas/Precios.cshtml:69-72`, `Lista.cshtml:66-69`).
  - Número de serie: «Gestionar unidades», pestaña «Unidades» o «Stock», trazabilidad.
  - Crédito personal: pestaña propia del producto con tres modos.
  - Mercado Libre: ítem de menú con `mercadolibre.sync`.
  - Costo de envío: `productos.editshippingcost`. Importes: `precios.apply`.

## 2. Matriz de cobertura

Clasificación: A propio, B compartido, C dependencia necesaria, D relacionado fuera de alcance, E posible obsoleto o duplicado. Las líneas son las del controlador indicado.

| Id | Pantalla / componente | Funcionalidad | URL + parámetros | Controlador.Acción | Archivo principal | Acceso | Origen → destinos | Acciones | Permiso | Estados | Compartidos | Cl. |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| CAT-01 | Shell «Inventario» | Pestañas, avisos y acciones por sección | `/Catalogo?tab=` | Cat.Index GET :70-247 | `Views/Catalogo/Index_tw.cshtml` | Menú, Dashboard, redirecciones de `/Producto`, `/Categoria`, `/Marca` | → secciones, ListaPrecio, UnidadesGlobal, Planillas, CalidadDatos | Cambiar sección | `productos.view` (:15-20) | Sección sin permiso cae a productos (:141-145); error con «Reintentar» (:241-246); avisos TempData | modulo-tabs, `catalogo-module.css` | A |
| CAT-02 | Productos: filtros y resultados | Buscar, filtrar, ordenar, paginar | `searchTerm, categoriaId, marcaId, stockBajo, estado, orderBy, orderDirection, listaPrecioId, pagina, parcial` | Cat.Index (parcial → `_ProductosResultados`) | `_Productos.cshtml`, `_ProductosResultados.cshtml`, `_ProductoFila.cshtml` | `tab=productos` | → ficha, editar, menú de fila | Destacar (POST ToggleDestacado :263-283), seleccionar, editar | view; `productos.update` | Tres vacíos (`_ProductosResultados:129-156`), error de carga (`inventario-productos.js:61-80`), `aria-busy`, con o sin cotización | NotaCotizacionAplicada, erp-table-cards | A |
| CAT-03 | Barra de selección | Selección que persiste entre páginas | — | — | `_Productos.cshtml:80-94` | Marcar filas | → CAT-11 | Limpiar, ajustar precio | `precios.simulate` | Oculta, n seleccionados, nota de ocultos | — | A |
| CAT-04 | Popover «Columnas» | Mostrar, ocultar, ordenar y ancho de columnas | — (clave `inventario:productos`) | — | `Views/Shared/_TablaColumnasPanel.cshtml` (`_Productos:97-101`) | Botón `[data-columnas-abrir]` | — | Ver, subir, bajar, restablecer | — | No se ofrece en tarjetas | `erp-tabla-columnas.js` (7 módulos) | B |
| CAT-05 | Menú de fila | Ocho acciones secundarias | — | — | `_Productos.cshtml:104-149` | Botón de fila | → CAT-10, 12, 13, 14, 21, 37, 42, 63 | Ficha, historial, Kardex, costos, precio en lista, orden de compra, ML, eliminar | `movimientos.view`, `precios.view`, `ordenescompra.create`, `mercadolibre.sync`, `productos.delete` | Ítems ocultos por permiso o sin lista predeterminada | `TheBury.anclarPopover` | A |
| CAT-06 | Drawer «Nuevo producto» | Alta en 5 pestañas | — | Prod.CreateAjax POST :92-194 | `_ProductoDialogos.cshtml` (`#modal-nuevo-producto`) | `#btn-crear-producto` | → refresca listado | Guardar, autocompletar categoría y marca | `productos.create`; `productos.editshippingcost`, `precios.apply` | Resumen de validación, advertencias, descartar cambios | `InvUI.panelFormulario` | A |
| CAT-07 | Drawer «Editar producto» | Edición en 5 pestañas | `/Catalogo?searchTerm=&amp;editarProducto=ID` | Prod.GetJson GET :236; EditAjax POST :318-321 | `_ProductoDialogos.cshtml` (`#modal-editar-producto`) | Lápiz de fila; enlace profundo | → PreciosDolares/Producto/{id} (:629-631) | Guardar | `productos.edit` | Cargando, RowVersion obsoleto, stock de solo lectura (:930-931) | ídem | A |
| CAT-08 | Crédito personal del producto | Modo y planes por producto | — | Prod.CreditoPersonalCandidatosJson :527; PreviewRecargoCreditoPersonal :549 | `producto-credito-personal-ui.js` | Pestaña de CAT-06/07 | — | Elegir modo | view | Hereda global, propia, no disponible | — | A |
| CAT-09 | Diálogo comisión | Comisión del vendedor | — | Prod.ActualizarComisionVendedor POST :459-462 | `_ProductoPaneles.cshtml` (`#modal-comision-vendedor`) | Botón de la columna comisión | — | Guardar | `productos.edit` | — | — | A |
| CAT-10 | Drawer «Historial de precios» | Ver y revertir cambios | — | Cat.HistorialPrecioProductoApi GET :494-526; RevertirCambioPrecioApi POST :531-546 | `_ProductoPaneles.cshtml` (`#modal-historial-precio`) | Menú de fila | — | Revertir | `precios.view`; `precios.revert` | Cargando, vacío | — | A |
| CAT-11 | Asistente «Ajustar precio base» | Ajuste masivo en 3 pasos | — | Cat.SimularCambioPrecios :297-319; AplicarCambioPrecioDirecto (JSON) :357-386; AplicarCambioPrecios :325-352 | `_ProductoPaneles.cshtml` (`#modal-aumento-precios`) | `#btn-ajuste-masivo`; barra de selección | → CambiosPrecios/Index (:331) | Alcance, tipo, redondeo, vista previa, aplicar | `precios.simulate`; `precios.apply` | Pasos 1-3, aviso de lista | horizontal-scroll-affordance | A |
| CAT-12 | Diálogo «Movimientos y costos» | Movimientos del producto | — | MS.ListJson GET :88 | `_ProductoPaneles.cshtml` (`#modal-movimientos`) | Menú de fila | → ficha `?tab=movimientos` | Filtrar, paginar | `movimientos.view` (clase) | Vacío, cargando | — | A |
| CAT-13 | Confirmar eliminación | Baja de producto | `returnUrl` | Prod.Delete POST :197-228 | `inventario-productos.js:275-297`, `#form-delete-produto` | Menú de fila | → vuelve al listado | Eliminar | `productos.delete` | — | `InvUI.confirmar` | A |
| CAT-14 | Publicar en Mercado Libre | Crear borrador | — | MercadoLibre.BorradorCrear POST | `_Productos.cshtml:151-157` | Menú de fila | → Mercado Libre | Publicar | `mercadolibre.sync` | — | — | D |
| CAT-15 | Categorías | Listado jerárquico y ABM en diálogo | `?tab=categorias` | Categoria.CreateAjax :81, GetJson :143, EditAjax :172, Delete :44 | `_Categorias.cshtml`, `_EntidadDialogo.cshtml` | Pestaña | → Planillas | Crear, editar, eliminar | `categorias.create/update/delete` | Vacío, columna de acciones omitida | `catalogo-entidad-modal.js`, `_PlanillasBoton` | A |
| CAT-16 | Marcas | Ídem | `?tab=marcas` | Marca.CreateAjax :78, GetJson :136, EditAjax :164, Delete :42 | `_Marcas.cshtml`, `_EntidadDialogo.cshtml` | Pestaña | ídem | ídem | `marcas.create/edit/delete` (la vista consulta `marcas.update`, `_Marcas:3`) | ídem | ídem | A |
| CAT-17 | Alertas (panel) | Listado embebido | `?tab=alertas&amp;alerta.*` | Cat.Index :162-193 | `Views/AlertaStock/_AlertaStockListadoPartial.cshtml` | Pestaña (`stock.viewalerts`) | → CAT-31, 32, 33, 37 | Generar alertas | `stock.viewalerts`; `stock.adjust` | Contador (:149-160), vacío, error | — | A |
| CAT-18 | Movimientos (panel) | Listado embebido | `?tab=movimientos&amp;mov.*` | Cat.Index :195-237 | `Views/MovimientoStock/_MovimientoStockListadoPartial.cshtml` | Pestaña (`movimientos.view`) | → OrdenCompra, Proveedor, Venta, Cliente (Details), Kardex | Registrar ajuste | `movimientos.view`; `movimientos.create` | Vacío, error | — | A |
| CAT-19 | Diálogo «Registrar ajuste» | Entrada, salida o ajuste de stock | — | MS.Create POST :258; GetProductoInfo GET :374 | `Views/MovimientoStock/_AjusteStockModal.cshtml` | `[data-ajuste-stock-open]` en Catálogo, ficha, Kardex y MovimientoStock/Index | — | Guardar | `movimientos.create` | Producto bloqueado o libre | `ajuste-stock-modal.js` (5 vistas) | A |
| CAT-20 | Confirmaciones de Inventario | Confirmar, pedir motivo, descartar cambios | — | — | `wwwroot/js/inventario-ui.js` | `data-inv-confirm` o llamada directa | — | — | — | Con motivo obligatorio | Cargado por `_Layout.cshtml:446` | B |
| CAT-21 | Ficha de inventario | Resumen, unidades o stock, movimientos | `/Producto/Inventario/{productoId}?tab=unidades\|fisicas\|movimientos` | Prod.Inventario GET :789 | `Views/Producto/FichaInventario.cshtml` | Nombre del producto; menú de fila | → Unidades, Kardex | Registrar ajuste | view; `movimientos.view/create` | Serializado o no; aviso de diferencia | `_LoteAvisos`, CAT-19 | A |
| CAT-22 | Ficha: formularios en línea | Ajuste rápido y alta de unidades físicas | `ReturnUrl`, `RequestId` | MS.Create POST; Prod.AgregarUnidadesFisicasInline POST :968 | `FichaInventario.cshtml` (`[data-ajuste-inline]`, `[data-uf-form]`) | Pestañas de la ficha | — | Guardar | `movimientos.create`; `productos.edit` | Solo no serializado | — | A (duplica CAT-19) |
| CAT-23 | Unidades del producto | Ver, agregar, conciliar, trazabilidad | `/Producto/Unidades/{productoId}?estado&amp;texto&amp;soloDisponibles&amp;soloVendidas&amp;soloSinNumeroSerie` + `#ver\|agregar\|conciliar\|trazabilidad` | Prod.Unidades GET :755 | `Views/Producto/Unidades.cshtml` | Ficha, Kardex, UnidadesGlobal | → Venta/Details, Kardex, CAT-28 | Filtrar | view; `productos.edit` | Cuatro pestañas por hash | `_EstadoUnidadBadge` | A |
| CAT-24 | Diálogo «Gestionar unidad» | Faltante, baja, reintegro, fin de reparación | — | Prod :1060, :1069, :1078, :1087 POST | `Unidades.cshtml:783` (`#modal-manage`) | Botón «Gestionar» | — | Confirmar con motivo | `productos.edit` | Motivo obligatorio, hasta 500 | — | A |
| CAT-25 | Alta de unidades | Individual y masiva con vista previa | — | Prod.CrearUnidad :873; CrearUnidadesMasivas :911 | `Unidades.cshtml:338`, `:382` | Pestaña «Agregar» | — | Vista previa, confirmar | `productos.edit` | Máximo 200 | — | A |
| CAT-26 | Conciliar stock | Ajuste del stock agregado | — | Prod :1146 / :1157 POST | `Unidades.cshtml:610-613` | Pestaña «Conciliar» | — | Ajustar | `productos.edit` + `movimientos.create` | Diferencia positiva o negativa | `data-inv-confirm` | A |
| CAT-27 | Trazabilidad | Activar o desactivar número de serie | — | Prod.ActivarTrazabilidad :709; Desactivar :732 | `Unidades.cshtml:684`, `:719` | Pestaña «Trazabilidad» | — | Confirmar | `productos.edit` | — | `data-inv-confirm` | A |
| CAT-28 | Historial de unidad | Línea de tiempo | `/Producto/UnidadHistorial/{unidadId}` | Prod.UnidadHistorial GET :1020 | `Views/Producto/UnidadHistorial.cshtml` | Unidades, UnidadesGlobal | → Unidades | — | view | — | `_EstadoUnidadBadge` | A |
| CAT-29 | «Inventario global» | Unidades de todos los productos y movimientos | `/Producto/UnidadesGlobal?productoId&amp;estado&amp;texto&amp;solo*` | Prod.UnidadesGlobal GET :1384; MS.ListJson | `Views/Producto/UnidadesGlobal.cshtml` | Botón «Unidades físicas» | → Unidades, CAT-28, MovimientoStock/Index (:43, :181) | Filtrar | view; `movimientos.view` | Dos pestañas `role="tab"` | `inventario-global.js` | A |
| CAT-30 | Alertas, pantalla propia | Mismo listado, sin catálogo | `/AlertaStock?filtro` | AS.Index GET :36 | `Views/AlertaStock/Index_tw.cshtml` | Menú si falta `productos.view`; Dashboard | → CAT-31 a 34 | Generar alertas | `stock.viewalerts` | — | Mismo parcial que CAT-17 | E (duplicado condicionado) |
| CAT-31 | Detalle de alerta | Resolver, ignorar, en proceso | `/AlertaStock/Details/{id}?returnUrl` | AS.Details :99; Resolver :148; Ignorar :165; MarcarEnProceso :182 | `Views/AlertaStock/Details_tw.cshtml` | Listado | → CAT-34, Kardex | Tres acciones | `stock.adjust` | Por estado | `_AlertaAcciones`, `data-inv-confirm` | A |
| CAT-32 | Productos críticos | Resumen | `/AlertaStock/Criticos` | AS.Criticos :83 | `Criticos_tw.cshtml` | `Index_tw:107`, `AlertaStock/Index_tw:24` | → CAT-33, 34 | — | `stock.viewalerts` | — | — | A |
| CAT-33 | Estadísticas | Resumen | `/AlertaStock/Estadisticas` | AS.Estadisticas :125 | `Estadisticas_tw.cshtml` | `Index_tw:111` | → CAT-32, 34 | — | ídem | — | — | A |
| CAT-34 | Alertas por producto | Listado | `/AlertaStock/PorProducto/{id}` | AS.PorProducto :229 | `PorProducto.cshtml` | CAT-31, 32, 33 | — | — | ídem | — | — | A |
| CAT-35 | Generar alertas | Acción manual | `returnUrl` | AS.GenerarAlertas POST :199 | `Index_tw.cshtml:104-126` | Botón | — | — | `stock.adjust` | — | — | A |
| CAT-36 | Movimientos, pantalla propia | Mismo listado, sin catálogo | `/MovimientoStock?filter` | MS.Index GET :44 | `Views/MovimientoStock/Index_tw.cshtml` | Menú si falta `productos.view`; `UnidadesGlobal:43,181` | — | Registrar ajuste | `movimientos.view` | — | Mismo parcial que CAT-18 | E (duplicado condicionado) |
| CAT-37 | Kardex | Movimientos del producto, filtros en pantalla, impresión | `/MovimientoStock/Kardex/{id}` | MS.Kardex GET :155 | `Kardex_tw.cshtml`, `kardex.js` | Menú de fila, ficha, alertas | → Unidades (:108) | Imprimir (`data-action="print"`, :110-113), registrar ajuste | `movimientos.view` | Vacío | CAT-19 | A |
| CAT-38 | Alta de movimiento en página | Formulario completo | `/MovimientoStock/Create?productoId` | MS.Create GET :191 | `Create_tw.cshtml` | Sin enlace desde vistas | — | Guardar | `movimientos.create` | Se muestra si el POST falla sin ReturnUrl | — | E |
| CAT-39 | Listas de precios | Listado | `/ListaPrecio` | LP.Index :45 | `Views/ListaPrecio/Index_tw.cshtml` | Pestaña «Precios» | → CAT-40 a 43 | Crear, editar, baja | `precios.view` | — | `_ModuloTabs` | A |
| CAT-40 | Crear y editar lista | Formulario | `/ListaPrecio/Crear`, `/Editar/{id}` | LP :78/82, :107/118 | `Form_tw.cshtml` | CAT-39 | — | Guardar | `precios.create/update` | — | `_ListaPrecioInfo` | A |
| CAT-41 | Baja de lista | Confirmación | — | LP.Baja POST :150 | `Index_tw.cshtml` | CAT-39 | — | — | `precios.delete` | Nunca para la predeterminada | `data-inv-confirm` | A |
| CAT-42 | Precios de una lista | Listado por producto | `/ListaPrecio/Precios/{id}?busqueda&amp;pagina` | LP.Precios :182 | `Precios_tw.cshtml` | CAT-39; menú de fila | → CAT-43, 51, Planillas/Lista (:42) | — | `precios.view` | — | NotaCotizacionAplicada | A |
| CAT-43 | Fijar precio | Precio manual por producto | `/ListaPrecio/FijarPrecio?listaId&amp;productoId` | LP :201/209 | `FijarPrecio_tw.cshtml` | CAT-42 | → CAT-51 | Guardar | `precios.apply` | Rechazo bajo margen mínimo | — | A |
| CAT-44 | Ayuda de listas | Cuatro pestañas y simulador | — | LP.Simular GET :62 | `_ListaPrecioAyuda.cshtml` (`#lp-ayuda`) | Botón de ayuda | — | Simular | `precios.view` | — | `lista-precio-ayuda.js` | A |
| CAT-45 | Cambios por lotes | Listado de lotes | `/CambiosPrecios?estado&amp;page&amp;pageSize` | CP.Index :60 | `Views/CambiosPrecios/Index.cshtml` | Subpestaña; `_ProductoPaneles:331` | → CAT-46 a 50 | Nueva simulación | `precios.view` | Por estado del lote | — | A |
| CAT-46 | Simular lote | Formulario | `/CambiosPrecios/Simular` | CP :126/163 | `Simular.cshtml` | CAT-45 | → CAT-47 | — | `precios.simulate` | — | — | A |
| CAT-47 | Vista previa del lote | Detalle y siguiente paso | `/CambiosPrecios/Preview/{id}?page&amp;pageSize` | CP.Preview :820; Cancelar :1010 | `Preview.cshtml` | CAT-45; `Planillas/LoteLista:131` | → CAT-48, 49, 50 | Cancelar | `precios.view`; `precios.approve` | Por estado | `data-inv-confirm` | A |
| CAT-48 | Autorizar | Aprobar o rechazar | `/CambiosPrecios/Autorizar/{id}` | CP :900, :946, :975 | `Autorizar.cshtml` | CAT-47 | — | — | `precios.approve` | — | — | A |
| CAT-49 | Aplicar | Confirmación | `/CambiosPrecios/Aplicar/{id}` | CP :1042, :1087 | `Aplicar.cshtml` | CAT-47 | — | — | `precios.apply` | — | — | A |
| CAT-50 | Revertir | Confirmación | `/CambiosPrecios/Revertir/{id}` | CP :1121, :1165 | `Revertir.cshtml` | CAT-47 | — | — | `precios.revert` | — | — | A |
| CAT-51 | Historial de precios (página) | Por producto y lista, con Excel | `/CambiosPrecios/Historial?productoId&amp;listaId` | CP.Historial :1285; ExportarHistorial :1344 | `Historial.cshtml` (:26-29) | CAT-42, 43 | — | Exportar | `precios.view`; `precios.history` | — | — | A (solapa CAT-10) |
| CAT-52 | Planillas de productos, categorías y marcas | Índice de tareas por planilla | `/Planillas?entidad=Producto\|Categoria\|Marca` + filtro | PL.Index :58 | `Views/Planillas/Index.cshtml` | `_PlanillasBoton` | → CAT-53 a 57 | — | `[Authorize]` + `PlanillasUi.PuedeEntrar` | Secciones por permiso; alta dolarizada | `_PlanillaPasos`, `_PlanillasAnteriores`, `erp-listado.css`, `planillas.css` | C |
| CAT-53 | Descargas | Lista y planilla, Excel o CSV | — | PL.Bajar :88; Descargar :118 | `Planillas/Index.cshtml` | CAT-52 | — | Descargar | `productos.export`; `importar` + edición | — | — | C |
| CAT-54 | Lote de datos | Subir, ver, aplicar, descartar, deshacer | `/Planillas/Lote/{id}` | PL :153, :178, :189, :217, :234 | `Lote.cshtml`, `_DeshacerPlanilla.cshtml` | CAT-52 | — | Aplicar, descartar, deshacer | `PuedeCambiar` | Pendiente, aplicado, descartado | `data-confirm` + `_ConfirmModal` | C |
| CAT-55 | Altas por planilla | Descargar, subir, lote, errores | `/Planillas/LoteAlta/{id}` | PL :251, :274, :298, :308, :335, :354, :371 | `LoteAlta.cshtml` | CAT-52 | — | Crear, descartar, deshacer, bajar errores | `PuedeDarDeAlta`; deshacer exige `delete` | Bloqueada con dólar activo | ídem | C |
| CAT-56 | Precios por planilla | Costo y precio masivos | `/Planillas/Precios?filtro`, `/LotePrecios/{id}` | PL :391, :410, :451, :474, :486, :505, :521 | `Precios.cshtml`, `LotePrecios.cshtml` | CAT-52 (solo Producto) | → ConfiguracionMoneda `?tab=precios` | Aplicar, deshacer, descartar | `precios.importar` + `precios.apply`; deshacer `precios.revert` | Con dólar activo, solo aviso | ídem | C |
| CAT-57 | Stock contado por planilla | Carga masiva de stock | `/Planillas/Stock?filtro`, `/LoteStock/{id}` | PL :683, :706, :744, :767, :779, :810, :826 | `Stock.cshtml`, `LoteStock.cshtml` | CAT-52 (solo Producto) | — | Cargar, deshacer, descartar | `movimientos.view` + `movimientos.create` | — | ídem | C |
| CAT-58 | Planilla de una lista | Precios de lista → lote | `/Planillas/Lista/{id}?incluirSinPrecio`, `/LoteLista/{id}` | PL :541, :562, :606, :631, :643, :662 | `Lista.cshtml`, `LoteLista.cshtml` | `ListaPrecio/Precios_tw:42` | → CAT-47 | Armar lote, descartar | `precios.importar` + `precios.simulate` | Con dólar activo, solo aviso | ídem | C |
| CAT-59 | Calidad de datos | Aviso «N por completar» y corrección | `/CalidadDatos?Entidad=Producto` | CalidadDatos.Index :36 y otras | `Views/Shared/Components/CalidadDatosAviso/Default.cshtml`, `Views/CalidadDatos/*` | Botón en Productos (`Index_tw:79-103`) | ↔ vuelve con `editarProducto` (`Helpers/CalidadDatosUi.cs:150-152`) | — | `calidaddatos.view` | Título «Configuración» | — | D |
| CAT-60 | Precios en dólares | Precio en USD por producto y lista | `/PreciosDolares?busqueda&amp;pagina`, `/PreciosDolares/Producto/{id}` | PreciosDolares :26, :39, :56, :74 | `Views/PreciosDolares/*` | Enlace del drawer de edición; nota de cotización | → ConfiguracionMoneda | Guardar | `precios.view`; `precios.apply` | Solo con dolarización | — | D |
| CAT-61 | Valoración de stock | Reporte gerencial | `/ValoracionStock?filtro&amp;pagina` | ValoracionStock :37, :65, :83 | `Views/ValoracionStock/Index_tw.cshtml` | Módulo Reportes (`NavegacionModulos.cs:127-131`) | — | Exportar | `valoracionstock.view` | — | — | D |
| CAT-62 | Nota de cotización aplicada | Aviso de precios dolarizados | — | ViewComponent | `Views/Shared/Components/NotaCotizacionAplicada/Default.cshtml` | Productos, precios de lista | → PreciosDolares | — | `precios.view` para el enlace | Solo con cotización de compra | — | B |
| CAT-63 | Orden de compra desde producto | Reposición | `/OrdenCompra/Create?productoId` | OrdenCompra.Create | `_ProductoFila.cshtml` (`data-compra-url`) | Menú de fila; Dashboard :556 | — | — | `ordenescompra.create` | — | — | D |
| CAT-64 | API de unidades disponibles | Dato para ventas | `/api/productos/{id}/unidades-disponibles` | ProductoApi GET :29-31 | `Controllers/ProductoApiController.cs` | `venta-create.js`, `cotizacion-simulador.js`, `devolucion-cambio.js` | — | — | `ventas.view` | — | — | D |
| CAT-65 | Rutas heredadas de precios | Redirecciones con aviso | `/Catalogo/Resumen`, `/HistorialCambiosPrecio`, `/DetalleCambioPrecio/{id}` | Cat :252-257, :433-437, :439-443 | — | Solo URL directa | → Catalogo/Index | — | view | — | — | E |
| CAT-66 | Variantes de formulario de precios | Aplicar y revertir por POST de formulario | — | Cat.AplicarCambioPrecioDirecto (form) :391-431; RevertirCambioPrecio :445-489 | — | Sin vista que las use | → redirección heredada | — | `precios.apply`; `precios.revert` | — | — | E |
| CAT-67 | Endpoints «rápidos» de lotes | Simular, aplicar, historial, revertir en JSON | — | CP :232, :348, :456, :601, :655, :699, :1200 | — | Sin vista ni JS; solo pruebas | — | — | `precios.simulate/apply/revert` | — | — | E |
| CAT-68 | Otros restos | Varias rutas | `/AlertaStock/Pendientes`, `/MovimientoStock/BuscarProductos`, `/Producto/ConciliarStockUnidades`, `/Producto`, `/Categoria`, `/Marca` | AS :67; MS :403; Prod :1137-1144, :67-87; Categoria :32; Marca :30 | — | URL directa | → redirecciones | — | según clase | — | — | E |

## 3. Endpoints AJAX/fetch por script

| Script (`wwwroot/js/`) | Endpoint | Método |
|---|---|---|
| `inventario-productos.js:46` | `/Catalogo?…&amp;parcial=true` | GET |
| `inventario-productos.js:294` | `/Producto/Delete/{id}?returnUrl=` | POST formulario |
| `inventario-productos.js:314` | `/Catalogo/ToggleDestacado` | POST |
| `producto-crear-modal.js:70, 96, 319, 343, 482` | `PreviewRecargoCreditoPersonal`, `CreditoPersonalCandidatosJson`, `GetSubcategorias/{id}`, `GetSubmarcas/{id}`, `CreateAjax` (todos de `/Producto`) | GET ×4, POST |
| `producto-editar-modal.js:512, 124/477, 161-184, 320` | `/Producto/GetJson/{id}`, `EditAjax/{id}`, `GetSubcategorias`, `GetSubmarcas`, `PreviewRecargo…` | GET, POST, GET |
| `producto-comision-modal.js:71` | `/Producto/ActualizarComisionVendedor` | POST |
| `precio-aumento-modal.js:408, 628, 638` | `/Catalogo/SimularCambioPrecios`, `AplicarCambioPrecioDirecto`, `AplicarCambioPrecios` | POST |
| `historial-precio-modal.js:170, 197` | `/Catalogo/HistorialPrecioProductoApi`, `RevertirCambioPrecioApi` | GET, POST |
| `movimientos-inventario-modal.js:123` e `inventario-global.js:62` | `/MovimientoStock/ListJson` | GET |
| `ajuste-stock-modal.js:124` | `/MovimientoStock/GetProductoInfo/{id}` | GET |
| `catalogo-entidad-modal.js:11-21, 128-195` | `/Categoria` y `/Marca`: `CreateAjax`, `EditAjax/{id}`, `GetJson/{id}`, `Delete/{id}` | POST, GET |
| `lista-precio-ayuda.js` | `/ListaPrecio/Simular` | GET |
| `valoracion-stock-ayuda.js` | `/ValoracionStock/Simular` | GET |

**Sin consumidor en vistas ni JS** (búsqueda en `Views`, `wwwroot/js`, `ViewComponents`, `Helpers`): son las filas CAT-65 a CAT-68 de la matriz, con sus líneas. Lo que agrega esta sección es quién las sigue usando:

- **Lotes en JSON (CAT-67):**
  - `SimularDesdeCatalogo` solo aparece en `DolarizacionHttpTests.Altas.cs:190`.
  - `AplicarRapido` lo usan `CambiosPreciosAplicarRapidoTest`, `CambiosPreciosAplicarRapidoPermisosTest`, `ImportesJsonAmbiguosHttpTests.cs:75-99` y una llamada en `e2e-tx/productos`.
  - Las otras cinco acciones no tienen consumidor.
- **Formularios de precios (CAT-66):** además, `TempData["SuccessLinkUrl"]` y `["SuccessLinkText"]` (Cat :414-420, :467-468) no los dibuja ninguna vista y apuntan a redirecciones heredadas.
- **`MovimientoStock/BuscarProductos`:** solo `e2e-tx/productos/03-stock.spec.js:95`.
- **`Producto/ConciliarStockUnidades`:** solo devuelve un mensaje de error. El formulario de la vista usa `AjustarStockAgregado*` (`Unidades.cshtml:592, 612`).
- **`AlertaStock/Pendientes` y las tres redirecciones de CAT-65:** sin ningún referente.

## 4. Referencias entrantes y salientes

**Entrantes**
- **Menú lateral:** `Helpers/NavegacionModulos.cs:102-116`. Sin `productos.view`, Alertas y Movimientos van a sus pantallas propias (`:53-65`).
- **Dashboard** (`Views/Dashboard/Index.cshtml`):
  - acceso rápido rotulado «Catálogo» (:47);
  - enlace de alertas a `Catalogo?tab=alertas` o a `AlertaStock/Index` según permisos (:480-488);
  - «Reponer» → `OrdenCompra/Create` (:556);
  - enlace al catálogo (:582).
- **Proveedores:** `wwwroot/js/proveedor-module.js:239` abre `/Catalogo?searchTerm=…&amp;editarProducto=ID`.
- **Calidad de datos:** `Helpers/CalidadDatosUi.cs:150-152` vuelve al catálogo con `editarProducto`, o a las pestañas de categorías y marcas.
- **Ventas, cotizador y devoluciones:** consumen `/api/productos/{id}/unidades-disponibles` (`venta-create.js:364, 1339, 1416`; `cotizacion-simulador.js:556`; `devolucion-cambio.js:173`). No encontré enlaces a la ficha ni al catálogo desde las vistas de Venta, Cotización, Orden de compra o Mercado Libre.
- **Configuración de moneda:** `Views/ConfiguracionMoneda/_DolarPrecios.cshtml:65` → `PreciosDolares/Index`.
- **Layout:** `Views/Shared/_Layout.cshtml:4, 60-61, 446` carga `inventario-ui.css`, `inventario-pantallas.css` e `inventario-ui.js` solo en los controladores del módulo; `:94, 389` marca `data-moneda-precios` en Catalogo, Producto, ListaPrecio y ValoracionStock.
- **Campana de notificaciones:** sin referencias. `TipoNotificacion.StockBajo` y `StockAgotado` solo tienen ícono (`Services/NotificacionService.cs:318-319`); fuera de las pruebas no encontré código que las emita.
- **Centro de ayuda:** `Helpers/Ayuda/CatalogoAyuda.cs:97-103` define solo Ventas, Dólar y Proveedores. Inventario no tiene guías ni recorridos; sí ayuda contextual propia en Listas de precios y Valoración de stock.
- **Búsqueda global:** no encontré ninguna en `_Layout.cshtml`.

**Salientes**
- `OrdenCompra/Create?productoId`, `OrdenCompra/Details`, `Proveedor/Details`, `Venta/Details`, `Cliente/Details`.
- `MercadoLibre/BorradorCrear` (POST).
- `PreciosDolares/Producto/{id}` y `ConfiguracionMoneda/Index?tab=precios`.
- `Planillas/*`, `CalidadDatos/Index` y `Reporte/Index` (desde Valoración de stock).

## 5. Duplicados y posible código muerto

- **`Producto/Edit` ya no existe.** No hay acciones GET Edit, Create ni Details en `ProductoController`, y `Views/Producto` tiene solo cinco archivos. La edición canónica es el drawer `#modal-editar-producto`.
- **Listados duplicados por permiso:** `AlertaStock/Index_tw` y `MovimientoStock/Index_tw` usan los mismos parciales que las pestañas del catálogo. No son código muerto: son el destino de quien no tiene `productos.view`, y los fijan `CatalogoTabsHttpSmokeTests` y `NavegacionModulosTests.cs:42, 100`. Además, `UnidadesGlobal.cshtml:43, 181` enlaza a la pantalla propia de movimientos aunque el usuario vea el catálogo.
- **Cinco vistas de los mismos movimientos:** pestaña Movimientos, diálogo «Movimientos y costos», Kardex, pestaña de la ficha y pestaña de «Inventario global».
- **Dos formas de registrar stock en la ficha:** formulario en línea y modal (CAT-22 y CAT-19). Una tercera en página completa (`MovimientoStock/Create_tw`) no tiene enlaces. `ViewModels/AjusteStockModalViewModel.cs:8` dice que el modal la reemplaza, pero la sostienen `QaPrdP1HttpTests.cs:35-86`, `QaPrdPermisosHttpTests.cs:51, 81` y `e2e-js/cantidades-porcentajes-number.spec.js:28`.
- **Tres superficies de historial de precios:** drawer del catálogo, página `CambiosPrecios/Historial` y enlace desde Fijar precio.
- **Cinco caminos para cambiar precios:** asistente del catálogo, lotes, planilla de precios, precios en dólares y fijar precio de lista. Se suma la edición del producto.
- **Dos caminos para agregar unidades:** formulario en línea de la ficha y pestaña «Agregar» de Unidades.
- **Dos sistemas de confirmación en el recorrido:**
  - `InvUI.confirmar` y `data-inv-confirm`, en las pantallas de Inventario;
  - `data-confirm` con `_ConfirmModal`, en Planillas y Calidad de datos.
  - `docs/ui/UI-COMPONENT-REGISTRY.md:91, 174` ya lo anota como pendiente de convergencia.
- **Dos mecanismos de pestañas:**
  - enlaces con `aria-current` (catálogo y `_ModuloTabs`);
  - botones `role="tab"` en la misma página (Unidades, Inventario global, ficha).
- **Dos familias visuales:**
  - Inventario usa `inv-*`, con clases Tailwind crudas dentro de los drawers de producto y del asistente de precios;
  - Planillas usa `erp-*`, `btn-erp-*` y `card-erp-panel`.
- **Redirección con parámetro que el destino no acepta:** `ProductoController.Index` (:67-87) pasa `soloActivos`; `CatalogoController.Index` filtra por `estado`.
- **Permisos con nombres distintos:** `productos.update` y `productos.edit` son equivalentes por alias (`Helpers/PermissionAliasHelper.cs:11`), así que no es un defecto funcional. Sí hay una asimetría real: `Marca.GetJson` no exige permiso adicional y `Categoria.GetJson` exige `categorias.update`.
- **Nombres:** el módulo aparece como «Inventario» (menú y título), «Catálogo» (acceso rápido del Dashboard) e «Inventario global» (unidades).
- **Id con errata que es contrato:** `#form-delete-produto` (`_Productos.cshtml:159-161`, `inventario-productos.js:292`).

Los candidatos a obsoleto son CAT-38 y CAT-65 a CAT-68. Ninguno debe darse por muerto sin revisar antes las pruebas que los usan.

## 6. Pruebas que fijan contratos

**Playwright**
- `e2e/producto-alta-modal.spec.js`: `#btn-crear-producto`, `#modal-nuevo-producto`, `#modal-editar-producto`, `#btn-guardar-producto`, `#btn-guardar-producto-edit`, `#prod-create-Codigo`, `#prod-create-Nombre`, `#modal-precioCompra`, `#modal-precioFinal`, `[data-prod-create-tab]`, `[data-prod-edit-id]`, `[data-ac-value]`.
- `e2e/listas-precios-flujo.spec.js`: `[data-modulo-tab="precios"]`, `[data-lp-baja]`, `#lp-error`, `#Nombre`, `#MargenMinimoPorcentaje`, `#ReglaRedondeo`; flujo completo de listas y responsive.
- `e2e/ui-4e-layout-visual.spec.js`: capturas `catalogo-desktop.png` y `catalogo-mobile.png`.
- `e2e-js/producto-editar-modal-dependientes.spec.js` y `producto-editar-costo-real.spec.js`: `#form-editar-producto`, `#prod-edit-*` (código, marca, subcategoría, submarca, costos, margen, precio), `#prod-edit-validation-text`, `[data-prod-edit-modal-close]`.
- `e2e-js/producto-alta-control-serie.spec.js`: `#prod-create-RequiereNumeroSerie`, `#ac-categoria-clear`, `#form-nuevo-producto`.
- `e2e-js/erp-tabla-columnas.spec.js`: `#catalogo-columnas`, `#productos-resultados`, `#productos-tbody`, `[data-col="codigo|precio|precio-usd|stock|comision"]`, `[data-col-asa]`, `[data-columna-ver]`.
- `e2e-js/com-xss-render.spec.js`: `data-catalogo-modal-close="historial-precio"`, `data-catalogo-action="historial-revert"`, `data-catalogo-evento-id`.
- `e2e-js/avisos-y-filtros-compartidos.spec.js`: evento `catalogo:toast`, con un solo listener en `shared-ui.js`.
- `e2e-js/cantidades-porcentajes-number.spec.js:28-30`: `asp-for="Cantidad"`, `#ajuste-stock-cantidad`, `#fi-stock-cantidad`.
- `e2e-js/css-global-encabezados.spec.js`: tarjetas de Inventario con importes largos y equivalente en dólares.
- `e2e-tx/productos/01` a `05`: contratos HTTP de alta, edición, precios, stock, permisos e idempotencia (`RequestId`). `04-ui.spec.js` suma `#btn-ajuste-masivo`, `#catalogo-menu-eliminar`, `#prod-edit-stockActual`, `[data-prod-stock]`, `[data-producto-codigo]`.
- `e2e-tx/financiero/*`: POST `/MovimientoStock/Create`.
- `e2e-smoke/smoke-readonly.spec.js:57-59`: `/Catalogo`, `/Producto` y `/Producto/UnidadesGlobal`. Exige `getByRole('tab', { name: /Productos/ })`, pero la vista dibuja enlaces con `aria-current` y sin `role="tab"` (`Index_tw.cshtml:60`). Parece desactualizada; no la ejecuté.
- `e2e-ayuda/capturas.spec.js`: no toca Inventario.

**.NET, por nombre**
- **Navegación y pestañas:** `NavegacionModulosTests`, `CatalogoTabsHttpSmokeTests`, `CatalogoControllerTabsTests`.
- **Contratos de vista:**
  - `CategoriaCatalogoContractTests`: `btn-crear-categoria`, `data-cat-edit-id`, `data-cat-delete-id`, hidden `Activo`.
  - `ProductoEditarModalAccesibilidadContractTests`: `form-editar-producto`, `prod-edit-activo`.
  - `ProductoGetJsonPermisoContractTests`: `data-prod-edit-id`.
  - `ProductoCreditoPersonalUiContractTests`.
  - `ListaPrecioUiContractTests`: `data-inv-confirm` en la baja.
  - `InventarioConfirmacionCamposContractTests`.
  - `InventarioConfirmacionesHttpTests`: enlaces del menú de fila y JSON de trazabilidad.
- **Columnas y dólar:**
  - `CatalogoColumnasHttpTests`: `data-col`, `data-moneda-principal`, `id="catalogo-columnas"`.
  - `CatalogoEquivalenteUsdHttpTests`, `ColumnasCatalogoTests`, `CatalogoCostoEnvioPermisoHttpTests`, `ReferenciaUsdInventarioTests`.
- **Producto:** `ProductoCamposValidacionHttpTests`, `ProductoCostoRealHttpTests`, `ProductoAltaControlSerieHttpTests`, `ProductoSubcategoriaSubmarcaHttpTests`, `ProductoUnidadesVentaHttpTests`, `ProductoApiControllerTests`, `ConciliacionStockUnidadesTests`.
- **Precios:** `ListaPrecioHttpTests`, `ListaPrecioAyudaTests`, `CambiosPreciosAplicarRapidoTest`, `CambiosPreciosAplicarRapidoPermisosTest`, `CambiosPreciosCircuitoMismoUsuarioHttpTests`, `PrecioService*Tests`, `EscrituraDePreciosArquitecturaTests`, `PermisosMoraPreciosPorRolTests`.
- **Stock:** `MovimientoStockControllerTests`, `AlertaStockServiceTests`, `QaPrdP1HttpTests`, `QaPrdPermisosHttpTests`.
- **Planillas y calidad:** `PlanillasHttpTests` (más `.Altas` y `.Precios`), `PlanillaStockHttpTests`, `PlanillasMotorTests`, `DiccionarioPlanillasTests`, `CalidadDatosHttpTests`, `CalidadDatosUiTests`.
- **Seguridad:** `MutantesInventario`, `AccionesMutantesTodosLosControllersContractTests` y `scripts/qa/seguridad/inventario-acciones-mutantes.json`.
- **Ayuda:** `AyudaCatalogoTests` (anclas de recorridos; ninguna de Inventario).

## 7. Dónde termina la responsabilidad del módulo

- **Con Ventas:** el catálogo no vende ni cotiza. Ventas busca productos con sus propios endpoints y solo pide al módulo las unidades disponibles. El enlace a `Venta/Details` desde unidades y movimientos es de consulta.
- **Con Compras:** el catálogo solo dispara `OrdenCompra/Create?productoId`. La recepción, que mueve stock, es de Compras. La ficha del proveedor entra al catálogo por el enlace de edición.
- **Con Configuración:**
  - Calidad de datos pertenece a Configuración (`Helpers/NavegacionConfiguracion.cs:68`; sus vistas se titulan «Configuración»).
  - Precios en dólares pertenece a Moneda; su «Volver» va a `ConfiguracionMoneda`.
  - Las reglas de crédito personal globales y las alícuotas de IVA se consumen pero no se administran aquí.
- **Con Reportes:** Valoración de stock es del módulo Reportes (`NavegacionModulos.cs:127-131`), aunque comparte hoja `inv-*` y la marca `data-moneda-precios`.
- **Con Planillas:** es una pantalla compartida con Clientes y Proveedores. Se asigna al menú de Inventario por `PlanillasUi.ControladorDelListado` (`Services/Planillas/PlanillasUi.cs:120-124`). Sus secciones de precios, stock y lista de precios son exclusivas de productos, y por tarea de usuario forman parte del recorrido del módulo aunque el controlador sea otro.
- **Con Mercado Libre:** solo el POST de creación de borrador.
