# Etapa 3 «Inventario»: guías, recorridos y problemas de uso

> Notas del ejecutor (2026-12-30), escritas sobre `task/manual-inventario` (desde 6ba9dd10). Si estas notas y el código difieren, vale el
> código. Los problemas de uso están informados, no corregidos. Nada de esto se probó en el navegador: la QA la hace el coordinador.

## Catálogo

El módulo `inventario` salió de `Helpers/Ayuda/CatalogoAyuda.cs` a `Helpers/Ayuda/Modulos/AyudaInventario.cs`, como `AyudaVentas.cs`: sus
guías, el recorrido de pantalla `inventario-productos` (sin cambios) y los recorridos de tarea nuevos. En `CatalogoAyuda.cs` quedaron solo las
líneas que lo registran (`AyudaInventario.Modulo`, `.. AyudaInventario.Recorridos` antes de Mercado Libre y `.. AyudaInventario.Guias` antes de
Reportes) y se borraron los campos privados que solo usaba Inventario. `DashboardIndex` sigue ahí porque lo usa `primeros-pasos`. Se conservan
las claves existentes: `buscar-un-producto`, `cargar-un-producto`, `aumentar-precios`, `alertas-de-stock`, `ajustar-stock` e
`inventario-productos`.

## Guías

Permisos: alcanza con uno. Ninguna tiene capturas nuevas («Captura: pendiente» en todas las guías nuevas; las tres capturas que ya existían
en `e2e-ayuda/capturas.spec.js` no cambian).

### Nuevas

| Clave | Título | Parcial (`Views/Ayuda/Guias/Inventario/…`) | Permisos | Pantallas | Recorrido |
|---|---|---|---|---|---|
| `cambiar-precio-de-un-producto` | Cambiar el precio de un producto | `_CambiarPrecioDeUnProducto` | `precios.apply`, `precios.revert` | `Catalogo/Index` | — |
| `unidades-con-numero-de-serie` | Unidades con número de serie | `_UnidadesConNumeroDeSerie` | `productos.update` | `Catalogo/Index`, `Producto/Inventario`, `Producto/Unidades`, `Producto/UnidadesGlobal` | — (propuesto) |
| `categorias-y-marcas` | Categorías y marcas | `_CategoriasYMarcas` | `categorias.create` / `update` / `delete`, `marcas.create` / `update` / `delete` | `Catalogo/Index` | — |
| `producto-a-mercado-libre` | Publicar un producto en Mercado Libre | `_ProductoAMercadoLibre` | `mercadolibre.sync` | `Catalogo/Index` | — |
| `listas-de-precios` | Crear y usar una lista de precios | `_ListasDePrecios` | `precios.create`, `precios.update`, `precios.delete`, `precios.apply` | `ListaPrecio/Index`, `Crear`, `Editar`, `Precios`, `FijarPrecio` | `inventario-crear-lista` |
| `que-precio-se-cobra` | Qué precio cobra el sistema | `_QuePrecioSeCobra` | `precios.view` | `Catalogo/Index`, `ListaPrecio/Index`, `Precios`, `FijarPrecio`, `CambiosPrecios/Index` | — |
| `cambios-por-lotes` | Cambiar precios por lotes | `_CambiosPorLotes` | `precios.simulate`, `precios.approve`, `precios.apply`, `precios.revert` | `CambiosPrecios/Index`, `Simular`, `Preview`, `Autorizar`, `Aplicar`, `Revertir` | `inventario-simular-lote` |
| `precios-dolares-por-producto` | Precios en dólares de cada producto | `_PreciosDolaresPorProducto` | `precios.apply`, `configuracion.update` | `PreciosDolares/Index`, `PreciosDolares/Producto` | — |

### Modificadas

| Clave | Qué cambió |
|---|---|
| `cargar-un-producto` («Cargar o modificar un producto») | Resumen nuevo («Qué datos son obligatorios, cómo se calcula el precio de venta y cómo dejar de vender un producto»). La sección «Categorías y marcas» pasó a su guía: en su lugar, una nota que remite a «Categorías y marcas» y a «Cambiar el precio de un producto». Sin «categoria» ni «marca» en las palabras clave. Recorrido `inventario-cargar-producto` |
| `ajustar-stock` («Ajustar el stock y ver los movimientos») | Pantallas: suma `MovimientoStock/Kardex` y `Producto/Inventario`. Recorrido `inventario-ajustar-stock`. El texto no cambió |

Criterios:

- **Texto que se arma con datos** no va en `<strong>«…»</strong>`, porque la prueba de rótulos fallaría: «Guardar» con el nombre de la entidad
  (`Views/Catalogo/_EntidadDialogo.cshtml:113`), «Aplicar» y «Revertir» con la cantidad de precios (`Views/CambiosPrecios/Aplicar.cshtml:46`,
  `Revertir.cshtml:49`) y «Guardar» con el nombre de la lista o del servicio (`Views/PreciosDolares/Producto_tw.cshtml:122`,
  `Index_tw.cshtml:165`). La guía describe el botón sin citarlo.
- **«Qué precio cobra el sistema»** es el texto de la pestaña «¿Qué precio se usa?» de la ayuda vieja, con «el sistema» en lugar de «el ERP»,
  el ejemplo sin marca real y el esquema de decisión («¿El producto tiene un precio fijado…?») que estaba en «Lo básico». Los importes son los
  mismos: el sugerido de 143.000 lo comprueba `ListaPrecioAyudaTests`; el resto son precios inventados y la cuenta 143.000 + 15 % = 164.450.
- **La planilla de la lista** no se cita en `listas-de-precios`: `PlanillasHttpTests.PlanillasDePrecios_SinImportar_NiAplicar_NiVerElCosto_NoEntran`
  comprueba que «Planilla de la lista» no aparezca en `ListaPrecio/Precios` para quien no tiene `precios.importar`, y la ayuda forma parte de
  esa página. Va en la guía común de planillas (otra tarea).
- **U-19**: la guía de lotes dice que «IDs de productos puntuales, separados por coma» pide el número interno, que la lista de productos no
  muestra (no hay columna ni dato con el id en `Views/Catalogo`, `Producto`, `ListaPrecio` ni `CambiosPrecios`), y propone elegir categorías o
  marcas. La columna «Impacto en la ayuda» de U-19 en `usabilidad.md` dice «La guía explica dónde se ve el ID»: no se ve en ningún lado.
- **U-20** va como aviso en «Cambiar precios por lotes».

## Diálogo «¿Cómo funciona Inventario?»

`Views/Catalogo/_AyudaInventario.cshtml` (`ayuda-inventario`): 12 guías → lista «¿Qué querés hacer?» con los grupos «Productos» (buscar,
cargar, cambiar el precio, unidades, categorías y marcas, Mercado Libre), «Stock» (ajustar, alertas) y «Precios» (aumentar, listas, qué precio
se cobra, lotes). `precios-dolares-por-producto` no está en el diálogo: sale en la ayuda general de sus dos pantallas (`_AyudaGeneral`, por pantalla).

Incluido en `Catalogo/Index` (ya estaba), `CambiosPrecios/Index` (en lugar de la ayuda vieja), `CambiosPrecios/Simular`,
`CambiosPrecios/Preview`, `Producto/Unidades` y `Producto/Inventario` (`FichaInventario.cshtml`). Ninguna tenía otro `dialog[data-erp-ayuda]`.
No se incluyó en `CambiosPrecios/Autorizar`, `Aplicar`, `Revertir` e `Historial`, `MovimientoStock/*`, `AlertaStock/*`,
`Producto/UnidadesGlobal` ni `PreciosDolares/*`: ahí el botón abre la ayuda general, que lista las guías de esa pantalla.

`AyudaCatalogoTests`: `ElDialogoDeInventario_MuestraSoloLasGuiasQueElUsuarioPuedeVer` lee ahora las pestañas con grupo (12, en tres grupos) y
comprueba además que el repositor (`productos.view`, `movimientos.view`, `movimientos.create`) recibe `inventario-productos` y
`inventario-ajustar-stock`. La Theory `ElDialogoDeUnaPantalla_MuestraLasGuiasDeSuModulo_SinTextoPropio` suma tres filas de `_AyudaInventario`:
`Producto/Unidades`, `CambiosPrecios/Index` y `CambiosPrecios/Simular`.

## La ayuda vieja de Listas de precios

Referencias de `Views/ListaPrecio/_ListaPrecioAyuda.cshtml` (vistas, JS, CSS, pruebas, `e2e*`):

| Dónde | Qué |
|---|---|
| `Views/ListaPrecio/Index_tw.cshtml:128`, `Form_tw.cshtml:194` (Crear y Editar), `Precios_tw.cshtml:176`, `FijarPrecio_tw.cshtml:91` | La incluyen, con `lista-precio-ayuda.js` |
| `Views/ListaPrecio/_ListaPrecioInfo.cshtml` | Los iconos de información y «Ver más» (`data-lp-info`, `data-lp-campo`) abren la pestaña «Los campos» en el campo |
| `wwwroot/js/lista-precio-ayuda.js` | Depende de `#lp-ayuda`, `lp-tab-campos`, `lp-campo-*` y el simulador (`lp-sim-*`, `ListaPrecio/Simular`) |
| `ListaPrecioHttpTests.LasCuatroPantallas_MuestranElBotonDeAyudaYElModal` | Exige `<dialog id="lp-ayuda"`, el script, los `data-lp-campo` y 13 `data-lp-info` en las cuatro pantallas |
| `ListaPrecioAyudaTests` | Prueban el simulador |
| `Views/CambiosPrecios/Index.cshtml:134` | La incluía. **Reemplazada** por `_AyudaInventario` |

Como la usan los iconos, el script y dos pruebas, **no se retiró**. Pasó al catálogo lo que era texto: «Lo básico» muestra la guía
`listas-de-precios` (con «Mostrame cómo hacerlo» para `inventario-crear-lista`, si el usuario lo puede hacer) y «¿Qué precio se usa?», la
guía `que-precio-se-cobra`. Un solo texto en los dos lugares. «Lo básico» sigue el permiso de su guía: quien solo mira (`precios.view`) no ve
esa pestaña y la ventana abre en «Los campos» (motivo: `ListaPrecioHttpTests.SoloVer_VeElListadoYLosPreciosPeroNoRecibeNingunaAccionDeEscritura`
comprueba que «Nueva lista» no aparezca en la página; antes, «Lo básico» decía «Creá la lista» sin nombrar el botón). Quedan con texto propio
«Los campos» (descripción de cada campo del formulario) y el «Simulador».

**Decisión del coordinador:** (a) dejar así, o (b) pasar «Los campos» y el «Simulador» al formato de guía, con un parcial por campo y el
simulador genérico (`data-ayuda-sim`). Para (b) habría que cambiar `lista-precio-ayuda.js` y las dos pruebas.

`Views/CambiosPrecios/Index.cshtml:137` sigue cargando `lista-precio-ayuda.js`, que sale en la primera línea sin `#lp-ayuda` (sin efecto). No
se quitó (fuera de la lista de escritura: solo anclas e inclusión del diálogo).

## Recorridos

Todos de tarea: empiezan en un listado sin id, con `PermisosPantalla` igual al `[PermisoRequerido]` de esa pantalla, y terminan señalando el
botón que guarda, sin tocarlo. Introducción común: «Te acompaño sobre la pantalla: vos tocás y escribís, y el recorrido no guarda nada. Salís
con Esc cuando quieras.»

| Clave | Inicio | Permisos de pantalla | Pasos |
|---|---|---|---|
| `inventario-cargar-producto` | `Catalogo/Index` | `productos.view` | 1. Tocar «Nuevo producto» (`#btn-crear-producto`) · 2. Completar «Lo esencial» (`inventario-producto-datos`) · 3. Completar costo y precio (`inventario-producto-precio`) · 4. Completar stock (`inventario-producto-stock`) · 5. Mirar «Guardar producto» (`inventario-producto-guardar`), termina |
| `inventario-ajustar-stock` | `Catalogo/Index` | `productos.view` | 1. Completar «Buscar» (`inventario-buscar`) · 2. Tocar «Más» (`[data-row-actions-open]`) · 3. Tocar «Ajustar stock» (`#catalogo-menu-ajustar`) · 4. Completar el tipo (`inventario-ajuste-tipo`) · 5. Completar la cantidad (`inventario-ajuste-cantidad`) · 6. Completar el motivo (`inventario-ajuste-motivo`) · 7. Mirar «Registrar ajuste» (`inventario-ajuste-registrar`), termina |
| `inventario-crear-lista` | `ListaPrecio/Index` | `precios.view` | 1. Tocar «Nueva lista» (`inventario-lista-nueva`) · 2. Completar los datos (`inventario-lista-datos`) · 3. Completar el sugerido (`inventario-lista-sugerido`) · 4. Completar «Opciones avanzadas» (`[data-lp-avanzadas]`) · 5. Mirar «Crear lista» (`inventario-lista-guardar`), termina. Pasos 2-5 en `ListaPrecio/Crear` |
| `inventario-simular-lote` | `CambiosPrecios/Index` | `precios.view` | 1. Tocar «Nueva simulación» (`inventario-lote-nuevo`) · 2. Completar el cambio (`inventario-lote-cambio`) · 3. Completar las listas (`inventario-lote-listas`) · 4. Completar «Limitar el alcance» (`inventario-lote-alcance`) · 5. Mirar «Simular» (`inventario-lote-simular`), termina. Pasos 2-5 en `CambiosPrecios/Simular` |

- **Cargar un producto**: el panel de alta y el de edición usan el mismo `_ProductoFormulario.cshtml`; las anclas están en los dos y el motor
  señala el que se ve (`buscarVisible`).
- **Ajustar el stock** sale de la fila del producto, como lo cuenta la guía. «Registrar ajuste» todavía pide confirmar con «Registrar
  movimiento»; el recorrido no toca ninguno de los dos.
- **Simular** guarda el lote en estado simulado (no cambia precios), por eso el recorrido termina antes.

Sin recorrido y por qué:

- Modificar un producto, aumentar precios y agregar unidades con número de serie: **siguen propuestos** por el máximo de 4 recorridos de la
  tarea. Modificar puede reusar las anclas del formulario (falta «Más» › «Editar»); unidades puede empezar en Productos («Más» › «Stock y
  unidades» abre la ficha) y seguir en `Producto/Unidades`, pero sus pestañas no tienen `?tab=` (U-23).
- Importar o exportar con planilla: fuera de esta tarea.
- Cambiar el precio de un producto, publicarlo en Mercado Libre, fijar el precio en una lista y los precios en dólares: uno o dos pasos
  evidentes. Dejar de vender o eliminar: irreversible. Movimientos y Kardex: solo consulta.

Anclas nuevas (todas `data-ayuda-ancla`, puestas justo después del nombre de la etiqueta; las líneas no cambian):
`Views/Catalogo/_ProductoFormulario.cshtml` L57, L147, L210, L508; `Views/MovimientoStock/_AjusteStockModal.cshtml` L64, L89, L96, L108;
`Views/ListaPrecio/Index_tw.cshtml` L21; `Views/ListaPrecio/Form_tw.cshtml` L44, L95, L187; `Views/CambiosPrecios/Index.cshtml` L35;
`Views/CambiosPrecios/Simular.cshtml` L45, L78, L94, L123. `[data-lp-avanzadas]` (`Form_tw.cshtml:117`) y `#catalogo-menu-ajustar`
(`_Productos.cshtml:158`) ya existían.

## Filas de `cobertura.md` reescritas

### 7. Inventario

Pestañas: Productos · Alertas · Movimientos · Categorías y marcas · Listas de precios (`NavegacionModulos.cs:104-124`). Diálogo «¿Cómo funciona
Inventario?» (`Views/Catalogo/_AyudaInventario.cshtml`, lista «¿Qué querés hacer?» con Productos · Stock · Precios) en todas las pestañas de
`/Catalogo`, en `CambiosPrecios/Index`, `Simular` y `Preview`, y en la ficha y las unidades de un producto. Listas de precios conserva su
ayuda vieja (`_ListaPrecioAyuda`) por los campos y el simulador; «Lo básico» y «¿Qué precio se usa?» muestran ahora las guías del catálogo.

#### Productos

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Buscar y consultar un producto: «Buscar», «Más filtros», Activos / Stock bajo / Agotados / Inactivos, «Columnas»; panel «Producto» con «Ver» | `Catalogo/Index?tab=productos`, `#modal-ver-producto` | `productos.view` | buscar-un-producto | `inventario-productos` (de pantalla) | P-inv | — (E-3 corregido; el paso está en `AyudaInventario.cs:86`) |
| Cargar un producto: «Nuevo producto» → «Lo esencial», «Costos adicionales e IVA», «Cuotas y crédito personal», «Descripción y características» → «Guardar producto» | ventana CreateAjax | `productos.create` | cargar-un-producto | `inventario-cargar-producto` (hasta «Guardar producto», sin tocarlo); también el paso «Nuevo producto» de `inventario-productos` | P-cat | Esc durante el recorrido cierra el panel (problema 1) |
| Modificar un producto: «Editar» → «Guardar cambios»; estrella y % de comisión en la fila | ventana EditAjax; fila | `productos.update` | cargar-un-producto | Propuesto (el de cargar, sobre «Editar»: mismas anclas) | P-cat | Recorrido de tarea |
| Cambiar el precio de un producto o revertir un cambio: «Más» › «Cambiar precio» → «Guardar cambios»; panel «Producto» › «Cambios de precio» › «Revertir» | fila y panel «Producto» | `productos.update` + `precios.apply`; revertir: `precios.revert` | cambiar-precio-de-un-producto | No requiere: uno o dos pasos evidentes | P-cat | — |
| Aumentar precios de muchos productos: marcar → «Aumentar precios (n)» → alcance, «Porcentaje» o «Monto fijo», redondeo, motivo → «Ver cómo quedan» → «Aplicar» → «Deshacer» | `#modal-aumento-precios` | se ve con `precios.simulate`; aplicar: `precios.apply`; deshacer: `precios.revert` | aumentar-precios | `inventario-productos` (paso «Aumentar precios»); Propuesto (aumentar precios, hasta «Ver cómo quedan») | P-cat | Recorrido de tarea; U-16 |
| Dejar de vender o eliminar un producto: «Activo»; «Más» › «Eliminar producto…» (se bloquea con stock o con una orden abierta) | ventana Editar; fila | `productos.update` / `productos.delete` | cargar-un-producto | No requiere: irreversible | P-cat | — |
| Gestionar unidades con número de serie: «Stock y unidades» → «Gestionar unidades» → «Agregar unidades» («Previsualizar» → «Confirmar carga»), «Gestionar» («Reintegrar a stock», «Dar de baja», «Marcar faltante», «Finalizar reparacion»), «Conciliar stock», «Activar trazabilidad» / «Desactivar trazabilidad» | `Producto/Inventario/{id}`, `Producto/Unidades`, `UnidadesGlobal` | `productos.update` (+ `movimientos.create`) | unidades-con-numero-de-serie | Propuesto (agregar unidades, desde Productos; pestañas sin `?tab=`) | P-cat | Recorrido de tarea (U-18 y U-23, aparte) |
| Importar o exportar con planilla: «Importar / Exportar» → «Exportar a Excel» o CSV; «Importar planilla…», «Importar precios…», «Importar stock contado…» → «Subir y revisar» → «Aplicar…»; «Descartar la planilla», «Deshacer la planilla», «Armar el lote de precios» | menú `PlanillasMenu`; `Planillas/*` | según el maestro (`productos.importar` / `export`, `precios.importar`…) | Parcial: cargar-un-producto — solo lo nombra; «?» del menú (`PlanillasMenu/_Ayuda`) | Propuesto (importar una planilla, hasta «Aplicar…») | P-cat | Guía común `planillas-importar-exportar` (otra tarea); U-22 |
| Publicar un producto en Mercado Libre: «Más» › «Crear borrador en Mercado Libre…» → «Crear borrador» | fila | `mercadolibre.sync` | producto-a-mercado-libre | No requiere: uno o dos pasos evidentes (sigue en Mercado Libre › Borradores) | P-cat | — |

#### Alertas, Movimientos y Categorías y marcas

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Atender las alertas de stock: Pendientes, Críticas; «Ajustar stock», «Resolver», «Más» › «Generar orden de compra», «Marcar en proceso», «Ignorar…»; «Generar alertas ahora» | `Catalogo/Index?tab=alertas`, `AlertaStock/*` | `stock.viewalerts`; acciones: `stock.adjust` | alertas-de-stock | `inventario-productos` (paso «Alertas») | P-inv | U-17 |
| Ajustar el stock: «Registrar ajuste» o «Más» › «Ajustar stock» → «Entró mercadería», «Salió mercadería» o «Conté el stock» → «Registrar ajuste» → «Registrar movimiento» | ventana `_AjusteStockModal` | `movimientos.view` + `movimientos.create` | ajustar-stock | `inventario-ajustar-stock` (desde la fila, hasta «Registrar ajuste», sin tocarlo); también el paso «Registrar ajuste» de `inventario-productos` | P-inv (el recorrido nuevo, P-cat) | Esc durante el recorrido cierra la ventana (problema 1) |
| Ver los movimientos y el Kardex: «Filtrar», «Unidades físicas», «Historial»; Kardex «Imprimir / PDF» | `Catalogo/Index?tab=movimientos`, `MovimientoStock/*` | `movimientos.view` | ajustar-stock | No requiere: solo consulta | P-cat | — |
| Cargar categorías y marcas: «Nueva categoría» / «Nueva marca», «Editar», «Activa», «Eliminar…», «Importar / Exportar» | `Catalogo/Index?tab=categorias` y `?tab=marcas` | `categorias.*`, `marcas.*` | categorias-y-marcas | `inventario-productos` (paso «Categorías o marcas») | P-cat | — (U-21, aparte) |

#### Listas de precios

| Funcionalidad | Pantalla | Permiso | Artículo | Recorrido | Verificado | Pendiente |
|---|---|---|---|---|---|---|
| Crear, editar o dar de baja una lista de precios: «Nueva lista», «Editar», «Dar de baja…» (conserva los precios) | `ListaPrecio/*` | `precios.create` / `update` / `delete` | listas-de-precios (también en «Lo básico» de la ayuda vieja) | `inventario-crear-lista` (hasta «Crear lista», sin tocarla) | P-cat | «Los campos» y «Simulador» siguen con texto propio: decidir (notas) |
| Fijar el precio de un producto en una lista: «Precios» → «Buscar» → «Fijar precio»; «Historial» → «Exportar Excel» | `ListaPrecio/Precios`, `FijarPrecio`, `CambiosPrecios/Historial` | `precios.view` / `precios.apply`; historial: `precios.history` | listas-de-precios; qué precio se cobra: que-precio-se-cobra | No requiere: uno o dos pasos evidentes | P-cat | — («Planilla de la lista», en la guía común de planillas) |
| Cambiar precios por lotes: «Nueva simulación» → «Simular» → «Autorizar» («Aprobar lote» o «Rechazar lote») → «Aplicar precios» → «Revertir»; «Cancelar lote» | `CambiosPrecios/*` | `precios.simulate` / `approve` / `apply` / `revert` | cambios-por-lotes | `inventario-simular-lote` (hasta «Simular», sin tocarlo) | P-cat | — (U-19 y U-20, aparte) |
| Cargar precios en dólares por producto: «Ir a Precios en dólares» o «Ver precios por producto» → «Editar» → «Guardar precios base»; el botón «Guardar» de cada lista y de «Envío y armado» | `PreciosDolares/*` | `precios.view` / `precios.apply`; servicios: `configuracion.update` | precios-dolares-por-producto | No requiere: uno o dos pasos evidentes | P-cat | — (U-22, aparte) |

### Resumen por módulo (fila nueva)

| Módulo | Tareas | Artículo completo | Artículo parcial | Sin artículo | Recorrido de pantalla | Recorrido de tarea hecho | Recorrido de tarea propuesto | No requiere recorrido | Verificadas («Sí») | Con pendiente |
|---|---|---|---|---|---|---|---|---|---|---|
| 7. Inventario | 17 | 16 | 1 | 0 | 6 | 4 | 4 | 6 | 0 | 8 |

Con pendiente: cargar y ajustar (Esc), modificar, aumentar y unidades (recorrido), planillas (guía común), alertas (U-17) y crear una lista
(ayuda vieja). En el párrafo «Estado del catálogo hoy» de `cobertura.md`: Inventario pasa de 5 a 13 guías y de 1 a 5 recorridos (4 de tarea),
y la ayuda vieja de Listas de precios queda solo con «Los campos» y el «Simulador».

## Dónde listar la guía común de planillas

Para la tarea de `planillas-importar-exportar`: en `_AyudaInventario` (grupo «Productos»), porque el menú `PlanillasMenu` está en
`Views/Catalogo/_Productos.cshtml:96`, `_Categorias.cshtml:19` y `_Marcas.cshtml:16`; y en las pantallas de `ListaPrecio/Precios`
(«Planilla de la lista», `Views/ListaPrecio/Precios_tw.cshtml:44`), que muestran la ayuda vieja: ahí hay que poner la guía en `Pantallas` y,
si se quiere en esa ventana, mostrarla solo a quien tiene `precios.importar` (por la prueba citada arriba). La ficha del producto
(`Producto/Inventario`) no tiene planilla.

## Problemas de uso nuevos (para `usabilidad.md`)

Líneas comprobadas en `task/manual-inventario` (las anclas nuevas no movieron líneas).

1. **Esc durante un recorrido cierra los paneles de Inventario.** `panelFormulario` escucha `cancel` y llama a `intentarCerrar()` aunque haya
   un recorrido (`wwwroot/js/inventario-ui.js:261-263`); el motor solo hace `preventDefault` (`erp-recorrido.js:75-77`), que no lo detiene. Con
   Esc, el recorrido termina y además se cierra el panel o aparece «¿Descartar los cambios?». Afecta el alta y la edición de un producto, el
   ajuste de stock, la ventana de categorías y marcas, el aumento de precios, el panel «Producto» y las unidades (los que usan
   `panelFormulario`). Corrección como `ticket-module.js:345`: salir si `document.documentElement` tiene `data-erp-recorrido`. Es un archivo
   compartido del módulo: no se tocó.
2. **Un recorrido puede aparecer a quien no puede hacer su primer paso.** La guía se ve con cualquiera de sus permisos y el recorrido, con los
   de la pantalla de inicio (`CatalogoAyuda.cs:330-332`), pero el botón que abre la tarea pide otro: «Nuevo producto» pide `productos.create`
   (`Views/Catalogo/Index_tw.cshtml:73`) y la guía se ve también con `productos.update`; «Ajustar stock», `movimientos.view` y `create`
   (`Helpers/PermissionHelper.cs:53-54`) y la guía se ve con `movimientos.view`; «Nueva lista», `precios.create` (`ListaPrecioController.cs:50`)
   y la guía se ve con `precios.apply`; «Nueva simulación», `precios.simulate` (`Views/CambiosPrecios/Index.cshtml:8`) y la guía se ve con
   `approve`, `apply` o `revert`. Esa persona ve «Mostrame cómo hacerlo», el primer paso no encuentra el botón y el recorrido termina.
   Corrección en el catálogo (compartido): permisos propios del recorrido, aparte de los de la pantalla.
3. **Botones con texto armado**: «Guardar» + entidad (`_EntidadDialogo.cshtml:113`), «Aplicar» y «Revertir» + cantidad de precios
   (`Aplicar.cshtml:46`, `Revertir.cshtml:49`), «Guardar» + lista o servicio (`PreciosDolares/Producto_tw.cshtml:122`, `Index_tw.cshtml:165`).
   No es un error de la pantalla, pero la ayuda no los puede citar con la prueba de rótulos.
4. **U-19, impacto mal descrito**: el id de un producto no se ve en ninguna pantalla de Inventario (sección «Guías», criterios). Habría que
   corregir la columna «Impacto en la ayuda» o mostrar el id en algún lado.

## Lo que no se pudo comprobar

- Todo en el navegador: el diálogo agrupado en las 6 pantallas, la ayuda vieja de Listas de precios con las guías nuevas adentro (estilos de
  `lp-flujo`, `lp-decision`, `lp-precios`, `lp-cascada` dentro de `lp-ayuda`, y que abra en «Los campos» sin «Lo básico») y los cuatro
  recorridos de punta a punta, a 390 y 1366.
- Cómo señala el motor el panel de alta cuando también está en la página el de edición (los dos tienen las anclas; el motor busca el visible).
- `inventario-ajustar-stock` arrancado desde «Mostrame cómo hacerlo» en la pestaña Movimientos: el recorrido empieza en Productos y no tiene
  pasos en Movimientos (la guía sí está ahí).
- En `inventario-simular-lote`, la pantalla `Simular` sin listas activas no muestra el formulario: los pasos 2-5 no encontrarían sus anclas.
- Los textos de las guías nuevas contra la pantalla, paso por paso: solo los nombres entre «» (`AyudaRotulosTests`) y lo leído en las vistas,
  controladores y servicios.
- Capturas: pendientes en las 8 guías nuevas.
