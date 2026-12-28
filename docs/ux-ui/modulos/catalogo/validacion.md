# Catálogo (Inventario): validación del rediseño

> Estado al 2026-12-28, rama `task/ux-catalogo` sobre `main` dd5266ce. Todo se probó en una previsualización temporal con
> una base de prueba: unos 300 productos ficticios cargados con las planillas del propio ERP, listas, lotes, unidades,
> movimientos y alertas. **Falta la aceptación del propietario**; el CI corre sobre la PR.

## Commits

| Commit | Contenido |
|---|---|
| 586781d3 | Bloque 1: escala del ERP (A-1), cabecera compacta, filtros rápidos con su cantidad y «Agotados» (también al exportar), fila con «Editar» y «Más», menú con permisos (B-2), Mercado Libre con confirmación, columnas fijas, «Ir al contenido» sin recarga (P-25), vuelta con el filtro (P-15), foco de la solapa (P-26) y avisos de error persistentes en todo el ERP (A-2) |
| ad8840c3 | Bloque 2: panel «Producto» en modo Ver (§9.0), `GetJson` con el costo según A-3, formulario único Nuevo y Editar, ajuste de stock con el producto fijo o buscado y «Queda en N», «Aumentar precios» en dos pasos con la cantidad esperada (B-1) y Deshacer |
| 15bffaca | Bloque 3: cinco pestañas con una sola definición y el mismo marco en `/AlertaStock` y `/MovimientoStock`, «Críticas» con una sola definición, acciones en la fila de la alerta, «Unidades físicas», script de Unidades en un archivo |
| 29d2ad37 | Bloque 4: Listas de precios y Cambios por lotes en el marco, «Opciones avanzadas» en la lista, estado vacío de Simular sin listas, filas de Categorías, Marcas y Listas con «Editar» y «Más» |
| a982066f | El error de guardado que no es de un campo (por ejemplo, dos ediciones a la vez) queda a la vista y con el foco |
| 2cac6e73 | Las últimas acciones que eran solo un ícono llevan texto; «Movimientos de stock» en lugar de «Kardex» en pantalla |
| 60b9459d | «Volver a Inventario» desde Calidad de datos y Precios en dólares (S-24), solo hacia una dirección de Inventario |
| 43182709 | Pedidos del propietario sobre la previsualización (ver abajo) |
| 39119ede | Correcciones de la revisión de la tanda (ver «Revisión independiente») |

## Cambios que pidió el propietario sobre la previsualización (2026-12-28)

- **Categorías y Marcas separadas.** El plan las juntaba como dos secciones seguidas en la misma pestaña (S-28); juntas
  obligaban a desplazarse y costaba verlas. Quedan como dos vistas de la pestaña «Categorías y marcas»: «Categorías ·
  Marcas», con el mismo componente que «Listas · Cambios por lotes» (`_ModuloSubTabsNav`). `?tab=categorias` y
  `?tab=marcas` dibujan solo la suya. Las vistas salen de `NavegacionModulos` (`VistasDe`).
- **Barra de Productos más liviana.** «Aumentar precios», «Importar / Exportar» con su «?» y el aviso «N por completar»
  van escritos en chico, sin recuadro (14 px y 32 de alto; 40 en pantallas táctiles). «Columnas» pasa al encabezado de la
  columna de acciones, al lado de Comisión, como en Ventas. Se conservan los ids, los `data-*` y `popovertarget`.

## Pruebas

| Ronda | Pruebas .NET focalizadas | Harness `e2e-js` | axe-core 4.11.3 |
|---|---|---|---|
| Bloque 2 | 524 correctas | 576/576 | 0 violaciones en 7 superficies |
| Bloque 3 | 388 correctas | 576/576 | 0 en 15 superficies |
| Bloque 4 | 238 correctas | 576/576 | 0 en 13 superficies |
| Cierre (a982066f y 2cac6e73) | 481 correctas y 15 omitidas (las que piden SQL Server) | 588/588, dos veces | 0 en 6 superficies |
| S-24 | 62 correctas | — | — |
| Pedidos del propietario | 136 correctas | 588/588 | 0 en 7 superficies |
| Revisión de la tanda | 4591 correctas: Unit, Architecture, acciones mutantes y las HTTP de lo tocado | 588/588, con los mínimos por archivo que exige el CI | — |

- Las pruebas .NET se corrieron filtradas por las clases de lo que cambió cada ronda, como pide AGENTS.md; la suite completa
  la corre el CI.
- `npm run css:check` y `git diff --check` sin observaciones en cada commit.
- Pruebas que fijaban la interfaz anterior, actualizadas con la autorización de A-8 y con el motivo en cada commit: la barra
  del aviso de Calidad de datos (bloque 1); contratos del formulario, e2e de productos y escenarios CSP (bloque 2); la barra
  armada a mano, el enlace de la cabecera, el script en línea de Unidades y `smoke-readonly` (bloque 3); el escenario CSP de
  Categorías y Marcas (bloque 4).
- Pruebas nuevas, entre otras: filtros rápidos y «Agotados» en la lista y en la planilla; avisos persistentes; la vuelta a
  Inventario (`CalidadDatosHttpTests`, `DolarizacionHttpTests`); las dos vistas de Categorías y Marcas
  (`NavegacionModulosTests`, `CatalogoTabsHttpSmokeTests`).

## Revisión independiente

Codex revisó en solo lectura el diff de la tanda (nivel N2, esfuerzo `xhigh`); el worktree no cambió durante la revisión.
Dejó tres hallazgos P2, los tres confirmados en el código y corregidos en 39119ede:

| Hallazgo | Corrección | Prueba |
|---|---|---|
| «Ajustar stock» se mostraba con `movimientos.create` solo, y «Generar orden de compra» con `ordenescompra.create` solo; los dos controladores exigen además el permiso de ver, y el botón terminaba en 403 | `PuedeAjustarStock` y `PuedeGenerarOrdenCompra` en `PermissionHelper`, usados por todas las vistas de Inventario | `PermissionHelperTests`, que además impide volver al permiso de crear solo en esas vistas |
| `volverA=/Catalogo/../Usuario` (también `%2e%2e`) pasaba como dirección de Inventario y el navegador la normalizaba fuera del módulo | `VolverAInventario` rechaza los segmentos `.` y `..`, también codificados | Cuatro casos nuevos en `CalidadDatosHttpTests` |
| El selector decía «Precio base», pero sin lista elegida se muestra la lista predeterminada | Vuelve a decir «Precio predeterminado», como antes del rediseño | Revisado en el navegador |

En la misma pasada aparecieron otras tres fallas, también corregidas en 39119ede:

- el recorrido de ayuda del dólar buscaba el ancla `modulo-vistas` en `_ModuloTabs`, que ahora la dibuja con `_ModuloSubTabsNav`;
- dos E2E del check `test` fijaban la interfaz anterior: `producto-alta-modal` (la descripción quedó en «Características») y
  `listas-precios-flujo` («Opciones avanzadas», el título dentro del marco y «Dar de baja…» en «Más»). Se actualizaron con la
  autorización de A-8 y pasan, igual que `ui-4e-layout-visual`, contra la previsualización: 35 de 35;
- el recorrido CSP por roles del CI (`crawl.js`, Chromium) recorre 148 páginas en 7 roles sin 4xx, 5xx ni violaciones.

## Mediciones (1366×768 salvo que se indique otra cosa)

| Medida | Antes | Después |
|---|---|---|
| Primera fila de la lista | y=465 | y=338 |
| Zoom 150 % (911×512) | Las acciones de la fila quedaban fuera de la pantalla | A la vista (borde derecho en 876), sin desplazamiento de costado |
| Zoom 200 % (683×384) | Ningún producto en la primera pantalla | Primera fila en y=434: todavía debajo del borde (residuo) |
| Teléfono (390×844) | Ningún producto en la primera pantalla | Primera fila en y=547 |
| Botones de las filas | Íconos de 36 px, solo con `title` | Texto visible, 40 de alto, 15 px |
| Desborde horizontal | — | Ninguno a 390, 768, 1366 y 1920 |

## Estados y recorridos revisados en el navegador

- **Producto:** panel Ver a 390, 768, 1366, 1920 y con zoom; Editar y Nuevo con el formulario único; alta con errores
  (resumen en columna y foco en el primer campo con error); dos ediciones a la vez (el aviso queda a la vista y con el
  foco); guardar sin tocar la comisión la conserva (comprobado también en la base).
- **Aumentar precios:** sin filtro (no marca nada), filtrado, con alcance vacío, revisión, aplicar y Deshacer.
- **Ajustar stock:** entrada, salida con falta, conteo, búsqueda de producto; desde la fila, el panel, la alerta, la
  ficha, el Kardex y Movimientos. Rechazo del servidor (salida de 999 con stock 10): la confirmación ya avisa, el mensaje
  del servidor queda fijo, el foco va a la cantidad y no cambia nada.
- **Producto con número de serie:** menú «Más» completo, entrada de 3 unidades, carga de 3 números de serie con vista
  previa y confirmación, «Ver unidades».
- **Selección:** sigue al pasar de página («1 no está en esta página y también está seleccionado»).
- **Alertas y Movimientos:** en el catálogo y en sus pantallas propias, con el mismo marco; filtro «Críticas»; menú de la
  fila de una alerta; «Más filtros (n)»; acciones con texto en Movimientos, Alertas por producto, Unidades y los precios de
  una lista.
- **Listas y lotes:** listas, crear, editar con «Opciones avanzadas», precios de una lista, simular (también sin listas),
  vista previa, autorizar, aplicar, revertir e historial.
- **Lista predeterminada:** el panel muestra el mismo precio que la fila y el menú ofrece «Precio en lista».
- **Modo dólar:** panel, Editar y lista, con el modo activado por SQL en la base de prueba y restaurado desde su respaldo.
- **Roles:** Administrador, Gerente (panel sin costo ni Editar), Vendedor (panel sin costo y menú sin lo que no puede
  hacer) y Repositor (panel y ajuste).
- **Vuelta a Inventario:** el aviso «N por completar» lleva a Calidad de datos, que ofrece «Volver a Inventario» con el
  filtro; Precios en dólares la ofrece con la dirección directa y no acepta otra web ni otro módulo; el guardado la
  conserva (prueba HTTP).
- **Pedidos del propietario:** las dos vistas a 1366 y 390; «Columnas» abre su panel desde la tabla y devuelve el foco con
  Escape; «Aumentar precios» e «Importar / Exportar» abren lo suyo desde la barra en chico.

## Contratos que se conservan

Las direcciones `?tab=` y los enlaces profundos (`/Catalogo?editarProducto={id}`, `/Producto/Inventario/{id}?tab=`,
`/Producto/Unidades/{id}`, `/MovimientoStock/Kardex/{id}`); los ids de los campos de cada modo del formulario; los POST,
con `RowVersion` y `RequestId`; el evento `inventario:resultados` y los parámetros de `FiltroPlanilla`; `#btn-ajuste-masivo`,
`data-columnas-abrir` y `popovertarget="catalogo-columnas"`. Lo que se retiró (solapas del formulario, diálogo «Movimientos y
costos», diálogo de comisión, formulario en línea de la ficha, vista de Productos críticos) está en los commits, con A-8.

## Lo que no quedó validado y los residuos

- **Zoom 200 %:** la primera fila de la lista queda en y=434 con una pantalla de 384: hay que desplazarse para ver el
  primer producto. Mejoró (antes, y=499), pero no cumple el criterio 3 en ese caso.
- **Pestañas y vistas a 14 px:** son el componente compartido de todo el ERP; agrandarlas es un cambio aparte.
- **`GetProductosCriticosAsync`** quedó sin uso: va a la purga.
- **«Valor en inventario» y «Última venta»** de la vieja página de Productos críticos se perdieron, como estaba previsto en
  S-16.
- **Simular** sigue pidiendo los productos por número (P-20).
- **Lector de pantalla:** no se probó.
- **Cajero y Contador:** no aplican, no tienen permisos de Inventario.
- **Modo dólar:** se probó activándolo por SQL en la base de prueba, no desde Configuración.
- **Criterio 17b** («quien edita sin ver costos puede guardar»): no aplica. Con A-3, quien edita (`productos.edit`) recibe
  los importes de costo, así que no existe editar sin verlos.
- **Destructivas sin ejecutar:** eliminar un producto y dar de baja una lista.
- **Sin revisión visual propia en esta tanda:** detalle de alerta, Estadísticas, Conciliar y Trazabilidad de Unidades, el
  historial de una unidad, «Unidades físicas», la nota de cotización con la vuelta (solo aparece con cotización aplicada) e
  imprimir el Kardex.
- **Base de prueba:** quedó con datos de las pruebas; se borra al cerrar la tarea.

## Criterios de aceptación (§14 del plan)

| # | Criterio | Estado |
|---|---|---|
| 1 | Texto con la escala del ERP | Cumple. Las acciones en chico y las vistas usan 14 px, el tamaño de apoyo |
| 2 | Controles de 40 px (44 la acción principal y en pantallas táctiles) | Cumple, salvo lo que pidió el propietario: las acciones en chico miden 32 en escritorio (40 en táctil) y «Columnas», 36, como en Ventas |
| 3 | Primera pantalla | Cumple a 1366, a 390 y con zoom de 150 %. **No cumple con zoom de 200 %** |
| 4 | El formulario nombra el producto y marca los obligatorios, sin solapas | Cumple |
| 5 | Una forma por tarea | Cumple |
| 6 | Aumentar precios parte de lo elegido, manda la cantidad esperada y refresca | Cumple |
| 7 | La vuelta conserva el filtro; «Ir al contenido» no recarga | Cumple |
| 8 | Avisos de error persistentes | Cumple |
| 9 | Mercado Libre pide confirmación | Cumple |
| 10 | axe sin violaciones y pruebas en verde | Cumple en local; falta el CI |
| 11 | Ningún estado sin validar sin motivo aceptado | Los de la lista de arriba esperan la aceptación del propietario |
| 12 | Aceptación del propietario | Pendiente |
| 13 | Permisos en la interfaz y texto en cada acción de fila | Cumple |
| 14 | Importes en un formato y aviso de precio bajo el costo | Cumple |
| 15 | Foco visible | Cumple |
| 16 | Mismo marco en `/AlertaStock` y `/MovimientoStock` | Cumple |
| 17 | Datos del producto | 17a y 17c cumplen; 17b no aplica |
| 18 | Exportar trae lo que se ve, también con «Agotados» | Cumple |
