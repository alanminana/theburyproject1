# Catálogo (Inventario): plan de rediseño

> Plan aprobado por el propietario el 2026-12-27, con las decisiones A-1 a A-8 aceptadas como se recomendaron. Lo
> implementado, los cambios que pidió el propietario sobre la previsualización y lo que quedó pendiente están en
> [validacion.md](validacion.md).
>
> **Cambio del 2026-12-28.** A pedido del propietario, Categorías y Marcas no quedan como dos secciones seguidas en la
> pestaña (S-28): son dos vistas de la misma pestaña, «Categorías · Marcas», cada una en su dirección (`?tab=categorias`,
> `?tab=marcas`). En Productos, «Aumentar precios», «Importar / Exportar» y el aviso de Calidad de datos van escritos en
> chico, y «Columnas» va en el encabezado de la columna de acciones.

## 2. Decisiones del propietario (cada una con mi recomendación)

### Bloque A: antes de implementar

| # | Decisión | Recomendación | Por qué |
|---|---|---|---|
| A-1 | Escala tipográfica: **la vigente del ERP**, la de Ventas (tokens `--erp-fs-*`: 13 en etiquetas y encabezados, 14 en ayudas, 15 en celdas, 16 en texto, campos y botones; controles de 40 y 44 para la acción principal y en pantallas táctiles, `theme-ml.css:51-61`), o **18 px de base** (METODOLOGIA §14.1) | **La escala vigente.** Nombre, precio y stock en la tabla a 16; celdas a 15; nada por debajo de 13; títulos de 22 | El problema real hoy son los 12-14 px del vocabulario `inv-*`. La escala vigente es la que aceptaste en Ventas. Con 18 habría dos escalas en el ERP y se perderían columnas a 1366. Si elegís 18, cambian los tokens compartidos y se revisan otra vez Ventas, Configuración y los listados con «Importar / Exportar» |
| A-2 | Avisos de error y advertencia que **queden hasta cerrarlos**, en todo el ERP (componente compartido, 19 scripts) | **Sí**, con un solo cambio en `shared-ui.js:94`. Se retiran las guardas locales de Proveedores y Órdenes de compra, que ya lo hacen a mano. Los de éxito siguen cerrándose solos, como hoy | Hoy un error desaparece a los 4-5 s, sin tiempo para leerlo |
| A-3 | Quién ve el **costo**. Vale tu decisión del 2026-12-20: Costo y Costo US$ solo con `productos.update` y el margen visible (historial de STATUS, `UI-REFACTOR-STATUS-historial.md:3812, 3849`; D7 de Proveedores). Pero `Producto/GetJson` entrega el costo con solo `productos.view` (`ProductoController.cs:237, 264-272`) | **Mantener tu regla y cerrar esa vía.** `GetJson` entrega los importes de costo solo a quien edita el producto (`productos.edit`) o ve costos (`productos.update`). La edición no cambia: quien edita recibe los importes que su formulario devuelve y que `EditAjax` compara (`ProductoController.cs:347-359`) | No revierte decisiones registradas y no rompe la edición. Filtrar el costo para todos dejaba sin poder guardar a quien edita sin ver costos. El margen permite deducir el costo, pero lo dejaste visible a propósito y no lo toco |
| A-4 | «Ajustar precio base» solo sube precios | **Renombrarlo «Aumentar precios»**. Bajar precios queda como pedido funcional aparte | El nombre honesto no cambia ninguna regla |
| A-5 | ¿El aumento masivo pide aprobación, como los lotes? | **No cambia nada.** Sin listas sigue directo, con el alcance elegido a mano, la cantidad esperada y la confirmación con el número. Si el producto tiene listas de precios, el asistente ya arma hoy un lote con aprobación, y eso sigue igual | Es la tarea periódica por inflación |
| A-6 | El menú «Importar / Exportar» (#459, todavía sin tu aceptación) | **No se toca en esta tanda.** Solo se suma «Agotados» al filtro que exporta (`ListadosPlanillaService.cs:17-33`), así sigue bajando lo que se ve | Es igual en todos los listados y ya resuelve lo que este análisis encontró en las páginas de Planillas (3 pantallas de alto) |
| A-7 | Los documentos del módulo (`docs/ux-ui/modulos/catalogo/`) | **Versionarlos en la tanda**, revisando antes que no tengan datos personales, porque el repositorio es público. `METODOLOGIA.MD` la subís vos desde otra sesión, como quedó acordado | Quedan como fuente para los próximos módulos |
| A-8 | Pruebas que fijan la interfaz de hoy y que el rediseño cambia. Se agrupan así:<br>• **Formulario:** solapas (`e2e-tx/productos/04-ui.spec.js:31-64`, `scripts/qa/csp-roles/escenarios/catalogo.js:21-39`) y cadenas literales del Razor (`ProductoEditarModalAccesibilidadContractTests`, `OperacionUiAccesibilidadContractTests`, `CatalogoVista`).<br>• **Lista y pestañas:** el enlace «Unidades físicas» en la cabecera (`ProductoControllerPrecioTests.cs:1160-1184`) y los textos de las pestañas (`CatalogoTabsHttpSmokeTests`).<br>• **Elementos que desaparecen:** los campos del diálogo de movimientos y del formulario en línea.<br>• **Avisos:** el cierre a los 6 s (`e2e-js/avisos-y-filtros-compartidos.spec.js:87-88`). | **Autorizar que se actualicen** en el mismo bloque que las alcanza, conservando lo que protegen (etiquetas asociadas, permisos, rutas) y anotando el motivo de cada cambio | Sin esa autorización, el formulario único y las pestañas no se pueden hacer (regla de contratos e2e) |

### Bloque B: funcional, en tandas aparte después del rediseño

Todo lo de este bloque existe hoy en el código; ninguno lo introduce el rediseño. Se recomienda corregir cada punto en una tanda propia con pruebas.

| # | Decisión | Recomendación |
|---|---|---|
| B-1 | El aumento masivo no le pasa al servidor la **cantidad esperada** (`precio-aumento-modal.js:629-636`; la guarda existe en `PrecioService.cs:575-586`) | **Corregirlo ya, en la tanda 2.** Es una línea de cliente que activa una protección del servidor que ya existe |
| B-2 | «Historial de precios» aparece en el menú sin `precios.view` y termina en error | Corregirlo en la tanda 1: mostrar el ítem con el mismo permiso que pide la acción |
| B-3 | Permisos del alta: hoy carga importes sin `precios.apply` y stock inicial sin `movimientos.create` | El alta pide los mismos permisos que la edición: importes con `precios.apply` y stock inicial con `movimientos.create` |
| B-4 | Categorías y Marcas ignoran su permiso de ver | Aplicarlo |
| B-5 | Las alertas no se resuelven solas y «Ignorar» no dura | Que se resuelvan solas al reponer stock y que «Ignorar» dure hasta que cambie el stock mínimo |
| B-6 | Las notificaciones «Stock bajo» y «Sin stock» existen pero nunca se emiten | Emitirlas desde la generación de alertas, que corre cada 2 h |
| B-7 | Permisos que ningún código consulta (`stock.view`, `stock.viewkardex`, `stock.transfer`) | Retirarlos de la pantalla de roles en la purga |
| B-8 | Cancelar una simulación propia exige `precios.approve` | Que el autor pueda cancelar la suya |
| B-9 | La ficha muestra cliente y medio de pago con solo `productos.view` | Mostrarlos solo con `ventas.view` |
| B-10 | Rutas y endpoints sin consumidor (CAT-65 a CAT-68; algunos solo los usan pruebas) | Retirarlos en una tanda de purga (`purga-segura`) |
| B-11 | Productos sin número de serie muestran Unidades, Conciliar y Trazabilidad | Revisarlo en la tanda de defectos. No se puede ocultar todo: «Activar trazabilidad» de un producto sin número de serie solo existe en Unidades (`Unidades.cshtml:719`), y el alta de sus unidades está en la solapa de la ficha |
| B-12 | Separación de funciones en lotes: hoy la misma persona simula, aprueba y aplica | Permitirlo, con registro de quién hizo cada paso. Es un local chico y el que aprueba sos vos |
| B-13 | Comisión y Destacado se guardan sin `RowVersion` ni historial; `RevertirPost` no controla concurrencia | Sumar control de concurrencia |
| B-14 | Agregar «Agotados» al filtro de stock, y búsqueda que no distinga acentos («eléctrico» hoy da 0 resultados) | **«Agotados», sí, en el bloque 1:** es un filtro de solo lectura y se suma también a lo que exporta el menú.<br>**Sin acentos, en una tanda propia.** No es un cambio menor:<br>• la base es SQL Server con collation sensible a acentos;<br>• hay tres buscadores que alinear (`ProductoService.cs:193-203`, `PrecioService.cs:520-527` y `MovimientoStockController.cs:403`);<br>• las pruebas corren en SQLite, que no pliega acentos.<br>Hay que elegir la técnica (`COLLATE` en la consulta, con una clase de prueba sobre SQL Server, o una columna normalizada con migración) |
| B-15 | Menores: el error de alertas muestra la excepción, `ListJson` no pagina y `/Producto` pierde el filtro de estado | Corregirlos en la tanda de defectos |
| B-16 | Fijar el precio exacto de un producto sin editarlo: el Gerente no edita productos (`RolesPermisosSeeder.cs:622`) y el cambio directo solo acepta porcentaje o monto a sumar | Por ahora «Cambiar precio» abre el formulario en el precio. Más adelante, si se pide, un diálogo corto bajo `precios.apply` (necesita backend nuevo) |
| B-17 | Bajar precios con «Aumentar precios» | No por ahora. Quitar el motivo «Promoción» del asistente, porque solo sube |
| B-18 | `MovimientoStock/ListJson` entrega el costo de cada movimiento (`MovimientoStockController.cs:135-137`) a quien tiene `movimientos.view`, como el Repositor, que no ve costos. Lo usa también «Inventario global» | Ocultarlo sin `productos.update` en la tanda de defectos, con la tabla por rol. El panel no lo muestra |

**Decisiones previas que se respetan:**
- el aviso de Calidad de datos sigue como botón (#441);
- los campos con error no llevan borde rojo (`tailwind-input.css:61-64`);
- la guía del centro de ayuda se escribe después de aceptado el rediseño.

---

## 6. Mapa de navegación actual y recorridos

```
Menú lateral «Inventario» (el Dashboard lo llama «Catálogo»)
└─ /Catalogo?tab=productos            [Unidades físicas] [Importar / Exportar ▾][?] [Ajustar precio base] [Nuevo producto]
   ├─ nombre → /Producto/Inventario/{id} (Stock | Unidades físicas | Movimientos)
   │    ├─ [Registrar ajuste] (diálogo)  +  formulario en línea «Registrar movimiento» (duplicado)
   │    ├─ [Kardex completo] → /MovimientoStock/Kardex/{id} → «Inventario» → /Catalogo (sin filtro)
   │    └─ Unidades → /Producto/Unidades/{id}#ver|agregar|conciliar|trazabilidad
   ├─ lápiz → Editar (drawer, 5 solapas)
   ├─ «···» → Ficha · Historial de precios (drawer) · Kardex · Movimientos y costos (diálogo) · OC · ML · Eliminar
   ├─ comisión → diálogo · estrella → POST
   ├─ [Unidades físicas] → /Producto/UnidadesGlobal («Inventario global») → «Movimientos» → /MovimientoStock
   └─ [Importar / Exportar ▾] → Exportar (Excel, CSV) · Importar planilla… · precios… · stock contado… (ventanas) → vista previa /Planillas/Lote* → vuelve
├─ ?tab=categorias · ?tab=marcas (diálogos), cada una con su «Importar / Exportar ▾»
├─ ?tab=alertas → /AlertaStock/Criticos · /Estadisticas · /Details · /PorProducto
├─ ?tab=movimientos → Kardex · «todos» → /MovimientoStock
└─ «Precios» → /ListaPrecio (sale del marco) ⇄ /CambiosPrecios → Simular → Preview → Autorizar | Aplicar | Revertir
Fuera del módulo: /CalidadDatos (Configuración, sin vuelta) · /PreciosDolares (vuelve a Configuración)
```

Las medidas de los recorridos están en §10, la comparación de eficiencia.

### 6.1 Nuevo mapa de navegación (propuesto)

```
Inventario (un solo nombre; el Dashboard también dice «Inventario»)
├─ Productos  /Catalogo?tab=productos                         ← única pantalla de trabajo
│  ├─ Buscar · [Más filtros (n)] · Activos | Stock bajo | Agotados | Inactivos (con contador)
│  ├─ [Aumentar precios] [Importar / Exportar ▾][?] (#459, sin cambios) [+ Nuevo producto]
│  ├─ Fila: nombre → panel Producto · [Editar] (o [Ver]) · [Más ▾: Cambiar precio · Precio en lista** · Ajustar stock ·
│  │         Movimientos · Unidades* · Generar orden de compra · Crear borrador en ML… · Eliminar…]
│  └─ Panel «Producto» (Ver | Editar); cada bloque según su permiso (§9.0)
│       ├─ Últimos movimientos · Ver todos    → /MovimientoStock/Kardex/{id}   (avanzado, imprimible)
│       ├─ Cambios de precio · revertir · Ver historial → /CambiosPrecios/Historial
│       └─ Stock y unidades                   → /Producto/Inventario/{id} (Stock · Unidades físicas · Movimientos)
│                                               → /Producto/Unidades/{id}
├─ Alertas  ?tab=alertas  (filtro Críticos; fila: [Ajustar stock] [Resolver] [Más ▾: Generar orden de compra ·
│            Marcar en proceso · Ignorar… · Movimientos]; Más ▾ del panel: Estadísticas · Generar alertas ahora)
├─ Movimientos  ?tab=movimientos  ([Registrar ajuste] con búsqueda de producto · [Unidades físicas] → /Producto/UnidadesGlobal)
├─ Categorías y marcas  ?tab=categorias | ?tab=marcas  (dos secciones, cada una con su título y su «Importar / Exportar ▾»)
└─ Listas de precios  /ListaPrecio                             ← avanzado, en el mismo marco
     ├─ Precios por lista · Fijar precio
     └─ Cambios por lotes con aprobación /CambiosPrecios (Simular → Vista previa → Autorizar | Aplicar | Revertir, en sus páginas)
Respaldo por permisos (mismo marco): /AlertaStock · /MovimientoStock
* solo con número de serie   ** solo si hay listas de precios
Vecinos con «Volver a Inventario»: Calidad de datos · Precios en dólares
```

### 6.2 Recorridos por rol (desde el seeder; la prueba con cada rol se hace en la instancia temporal)

| Rol | Permisos en el módulo | Lo que hace hoy | Con la propuesta |
|---|---|---|---|
| Administrador | Todos | Todo, con los rodeos de §10 | Todo, con los recorridos de §10 |
| Gerente | `productos.view` y `export` (`RolesPermisosSeeder.cs:623`); precios por el permiso en bloque | Consulta y exporta. No puede fijar el precio de un producto (B-16) | Consulta en el panel y exporta desde el menú |
| Vendedor | `productos.view`, `categorias.view`, `marcas.view` y `stock.view` (`RolesPermisosSeeder.cs:641-644`) | Ve la fila. No tiene camino a la descripción, las características ni las cuotas. Ve los movimientos en la ficha | Panel en modo Ver: datos, precio, stock, cuotas y características, sin costo. Los movimientos siguen en la ficha, enlazada desde el panel |
| Repositor | `stock.*`, `movimientos.view` y `create`, `productos.view` (`RolesPermisosSeeder.cs:674-676`) | Ajusta el stock desde la ficha o desde Movimientos, eligiendo el producto en un `<select>` con todos | Ajusta desde la fila, el panel o la alerta, con el producto ya elegido, o con un buscador en Movimientos |

---

## 9. OPORTUNIDADES DE SIMPLIFICACIÓN ESTRUCTURAL

La propuesta del coordinador se contrastó con la del Agente 4. De A4 se adoptaron:
- el panel lateral en lugar de una página;
- menos pestañas: 5, no las 4 de A4, porque Alertas y Movimientos tienen permisos distintos;
- los filtros como en Ventas;
- «Aumentar precios» en 2 pasos;
- la comisión como campo del formulario;
- «Críticos» como filtro;
- las acciones en la fila de alerta;
- la búsqueda en el ajuste.

**Por qué panel y no página.** La consulta es la tarea más frecuente. El panel evita cambiar de pantalla y conserva la lista y el filtro. El problema del zoom (P-28) se resuelve haciendo que el panel se desplace entero cuando hay poco alto.

| # | Pantalla actual | Para qué existe y desde dónde | Pasos hoy → propuestos | ¿Necesita pantalla propia? | Componente | Beneficio · riesgo · dependencias | Recomendación |
|---|---|---|---|---|---|---|---|
| S-01 | Ver un producto: hoy no existe (el nombre lleva a la ficha de stock, `_ProductoFila.cshtml:65`; el precio solo se ve en Editar) | La consulta es la tarea más frecuente y la única del Vendedor | Ver precio: 2 clics y modo edición → 1 clic, sin cambiar de pantalla (estimado) | No: **panel lateral «Producto»** con modo Ver y modo Editar (el formulario de S-07) | `InvUI.panelFormulario` y `.inv-drawer`.<br>**Datos:** `GetJson`, con el costo según A-3 y la lista elegida en el filtro (hoy usa `ObtenerFilaAsync(id)` sin lista, `ProductoController.cs:246`, y el precio podría diferir del de la fila), más `HistorialPrecioProductoApi` y `MovimientoStock/ListJson`, cada bloque con su permiso (§9.0).<br>**Regla:** el panel no le muestra a nadie un dato que la lista no le muestre ya.<br>El nombre conserva su `href` a la ficha (Ctrl+clic abre la página) | Una sola superficie de producto, con la lista y el filtro a la vista · riesgo medio · depende de A-3 | **CONVERTIR EN PANEL LATERAL** |
| S-01b | Ficha de inventario `/Producto/Inventario/{id}` | Stock, unidades y movimientos | Pasa a «Stock y unidades», enlazada desde el panel | Sí, avanzada | La misma; el retorno conserva el filtro | Se conservan la ruta y `?tab=` · bajo | **RESERVAR PARA OPERACIONES AVANZADAS** |
| S-02 | «Movimientos y costos» (diálogo del menú) | Movimientos del producto | Menú, diálogo y filtros → panel › «Últimos movimientos (5) · Ver todos» (Kardex) | No | Listado de `MovimientoStock/ListJson`; ids `modal-movimientos` y `catalogo-menu-costos` retirados | Movimientos en 2 lugares (resumen y Kardex) en vez de 6 · bajo | **ELIMINAR POR REDUNDANCIA CON APROBACIÓN**; se fusiona en S-01 |
| S-03 | «Historial de precios» (drawer del menú) | Ver y revertir cambios de precio | Menú y drawer → panel › «Cambios de precio (n)», con revertir y enlace a `/CambiosPrecios/Historial` | No | `HistorialPrecioProductoApi` y `RevertirCambioPrecioApi`; ítem visible solo con `precios.view` (B-2) | Precio e historial juntos · bajo | **FUSIONAR CON OTRA PANTALLA** (S-01) |
| S-04 | Formulario en línea «Registrar un movimiento de stock» de la ficha | Atajo | Dos formas de ajustar → una (el diálogo). La solapa «Unidades físicas» de la ficha **se conserva**: es el único lugar donde se registran unidades de un producto sin número de serie (`FichaInventario.cshtml:16-18, 39-41`) | No | `_AjusteStockModal` | Se elimina la ambigüedad · bajo, porque el POST es el mismo · rompe `e2e-js/cantidades-porcentajes-number.spec.js:27-31` (A-8) | **ELIMINAR POR REDUNDANCIA CON APROBACIÓN** (solo el formulario en línea) |
| S-05 | `/MovimientoStock/Create` | Respaldo cuando un POST de ajuste falla sin `ReturnUrl` (`MovimientoStockController.cs:262, 288`). No tiene enlaces (`FichaInventario.cshtml:165` es un POST) y la usan pruebas de `e2e-tx/productos` | — | Sí, como respaldo | La misma, con la escala nueva | Nadie la ve en el uso normal · nulo | **CONSERVAR INDEPENDIENTE** (respaldo) |
| S-06 | Diálogo «Registrar ajuste» (`_AjusteStockModal`, 5 vistas) | Entrada, salida o corrección de stock | Desde la lista: nombre, botón y registrar (3 clics, 1 cambio de página, se pierde el filtro) → menú › Ajustar stock › registrar (3 clics, sin cambio de página) | No | El mismo diálogo, con el producto fijo y nombrado y `ReturnUrl` igual a la lista filtrada (`_AjusteStockModal.cshtml:13`). Tipo en palabras («Entró», «Salió», «Conté») y «queda en N». Desde la pestaña Movimientos, búsqueda de producto (`MovimientoStockController.cs:401-403`) en lugar del `<select>` con todos | Ajustar sin salir de la lista · bajo, porque se conservan el endpoint, `RequestId` y la doble confirmación | **CONVERTIR EN ACCIÓN DIRECTA** de la fila y del panel |
| S-07 | Nuevo y Editar (dos drawers de 5 solapas, `_ProductoDialogos.cshtml:15-518` y `521-967`) | Alta y edición | 5 solapas con los obligatorios ocultos → una sola columna: «Lo esencial» arriba (nombre, código, categoría, marca, costo con IVA, ganancia ⇄ precio final, stock mínimo, Activo, comisión) con los obligatorios marcados; Costos adicionales e IVA, Cuotas y crédito, y Características en secciones desplegables | Panel lateral (modo Editar de S-01; el alta usa el mismo formulario) | **Un parcial que recibe el juego de ids de cada modo.** Un prefijo no alcanza, porque el alta usa dos familias (`prod-create-Codigo`, `modal-precioCompra`, `_ProductoDialogos.cshtml:64, 160`). Los ids actuales y el POST se conservan tal cual.<br>**Diferencias reales entre modos:**<br>• el stock se escribe solo en el alta (`:466` frente a `:930`);<br>• «Lleva número de serie» se elige en el alta; en Editar es un dato con enlace a Trazabilidad, porque `UpdateAsync` no lo cambia (`ProductoService.cs:490-491`);<br>• subcategoría y submarca van en «Lo esencial».<br>El parcial se suma a `CatalogoVista` | Alta y cambio de precio sin solapas, y la mitad del código · **riesgo alto**: hay pruebas que leen el Razor fuente y las solapas (A-8). Se listan en §13 | **FUSIONAR CON OTRA PANTALLA** (un formulario) |
| S-08 | Sección Precios (15 campos) | Cálculo de costo y precio | 15 campos a la vista → 3 principales y 2 desplegables | — | `<details>` con «Costos adicionales» y «Desglose de IVA», que se abren solos si tienen valores | Menos carga · bajo, porque se conservan ids, cálculo y autoridad del servidor | **CONVERTIR EN SECCIÓN DESPLEGABLE** (lo secundario) |
| S-09 | Solapa Stock del formulario | Stock de solo lectura | Callejón sin salida → línea «Stock actual: 99 [Ajustar stock]» en lo esencial | No | Botón que abre S-06 | Sin callejón · bajo | **INTEGRAR EN PANTALLA PRINCIPAL** (el formulario) |
| S-10 | «Ajustar precio base» (asistente de 3 pasos y confirmación) | Aumento masivo | 4 a 10 clics según el alcance; arranca en «Todos»; después hay que refrescar a mano → 2 pasos: «Qué y cuánto» (alcance, valor, redondeo, motivo) y «Revisá». El alcance inicial es lo seleccionado, o si no lo filtrado (`data-ids-filtrados`); sin ninguno de los dos no se marca nada. «Todo el catálogo» queda como opción explícita, con el número | Panel lateral | El mismo asistente con `aria-current="step"`, cantidad esperada (B-1), refresco automático y aviso persistente con «Deshacer». El cambio directo es un solo evento revertible (`PrecioService.cs:758, 848`) con `RevertirCambioPrecioApi`, que pide `precios.revert` | Menos riesgo y menos pasos · bajo, con los mismos endpoints y sin fusionarlo con los lotes · B-1 | **CONSERVAR INDEPENDIENTE**, como «Aumentar precios» |
| S-11 | Diálogo de comisión (`_ProductoPaneles.cshtml`, endpoint propio sin `RowVersion`) | Comisión del vendedor; ya viaja oculta en el formulario (`_ProductoDialogos.cshtml:789`) | Subrayado punteado → campo visible en «Lo esencial» de **Editar**; el valor de la columna abre Editar en ese campo. El alta sigue sin el campo y crea con 0, como hoy (`ProductoController.cs:175`) | No | El campo que ya existe, ahora visible. Mismo POST: tiene binder y rango (`ProductoViewModel.cs:108-111`) y `UpdateAsync` lo graba (`ProductoService.cs:488`). `ActualizarComisionVendedor` sigue, sin interfaz, hasta la purga, con sus pruebas | Una sola forma de cambiarla · bajo · criterio: guardar sin tocar la comisión la conserva | **ELIMINAR POR REDUNDANCIA CON APROBACIÓN** el diálogo |
| S-12 | Cabecera (Unidades físicas, «Importar / Exportar ▾» con «?», Ajustar precio base, Nuevo producto) y menú «···» de la fila | Accesos poco frecuentes; acciones secundarias | **Cabecera:** 4 botones del mismo peso → «Aumentar precios», «Importar / Exportar ▾» con su «?» (#459, sin cambios) y «+ Nuevo producto» como primario. «Unidades físicas» va a la pestaña Movimientos.<br>**Fila:** «Editar» con texto («Ver» para quien no edita) y «Más ▾» con: Cambiar precio · Precio en lista (si hay listas) · Ajustar stock — Movimientos · Unidades (solo con número de serie) · Generar orden de compra — Crear borrador en Mercado Libre… — Eliminar… Cada ítem aparece solo con el permiso de su acción | No | `.erp-menu`, como en `Venta/_VentaFila.cshtml:60-66` | Las dos tareas de frecuencia media-alta quedan a 2 clics · bajo · rompe `ProductoControllerPrecioTests.cs:1160-1184` y `ProductoGetJsonPermisoContractTests.cs:34-37` (A-8) | **CONVERTIR EN MENÚ DESPLEGABLE** |
| S-13 | `/Producto/UnidadesGlobal` («Inventario global») | Unidades con número de serie de todos los productos | Igual | Sí, avanzada | Renombrar «Unidades físicas» | Un nombre único · bajo · `smoke-readonly.spec.js:59` fija el título | **RESERVAR PARA OPERACIONES AVANZADAS** |
| S-14 | `/Producto/Unidades/{id}` (4 pestañas) | Gestión de unidades; para un producto sin número de serie, también «Activar trazabilidad» (`Unidades.cshtml:719`) | Igual | Sí, avanzada | Script en línea pasado a archivo; solapas compartidas | Cumple la CSP; bajo | **RESERVAR PARA OPERACIONES AVANZADAS** |
| S-15 | Kardex `/MovimientoStock/Kardex/{id}` | Historial completo, con saldo valorizado e impresión | Desde el panel: «Últimos movimientos · Ver todos». Es el único historial completo; la solapa de la ficha muestra los últimos y enlaza aquí | Sí, avanzada | El mismo; retorno con `returnUrl`, como en `AlertaStock/Details_tw.cshtml:16` | Se saca la jerga del camino diario · bajo | **RESERVAR PARA OPERACIONES AVANZADAS** |
| S-16 | «Productos críticos» y «Estadísticas» | Resúmenes. Hoy «crítico» tiene tres definiciones distintas:<br>• la página: alertas pendientes de tipo crítico o agotado (`AlertaStockService.cs:714-720`);<br>• el contador: prioridad crítica o urgente (`:513`);<br>• el filtro: solo urgente (`:467-468`). | 2 páginas sueltas → filtro «Críticos» dentro de Alertas, con la definición de la página, que también pasa a usar el contador. De las columnas propias de la página, «Reposición sugerida» se suma a la fila de la alerta. «Valor en inventario» y «Última venta» se pierden (piden aprobación). Estadísticas y «Generar alertas ahora» van a «Más ▾» | No | Filtros del panel y `.erp-menu` | 1 clic menos y el filtro se conserva · bajo · un ajuste de solo lectura en el servicio | Críticos: **ELIMINAR POR REDUNDANCIA CON APROBACIÓN** (la ruta redirige a Alertas filtrado). Estadísticas: **CONVERTIR EN MENÚ DESPLEGABLE** |
| S-17 | Fila de alerta, detalle y Alertas por producto | Resolver, Marcar en proceso e Ignorar (`_AlertaAcciones.cshtml:10, 18, 27`); historial del producto | Hoy la fila no permite comprar ni ajustar → a la vista quedan «Ajustar stock» (S-06) y «Resolver»; en «Más ▾», Generar orden de compra · Marcar en proceso · Ignorar… · Movimientos. Resolver e Ignorar piden confirmación, como hoy | No | `data-inv-confirm` y S-06 | Reponer desde la alerta en 2 clics · bajo · Details y PorProducto se conservan como ruta | **CONVERTIR EN ACCIÓN DIRECTA** |
| S-18 | `/AlertaStock` y `/MovimientoStock` | Destino para quien no tiene `productos.view` | Igual | Sí: la pide el modelo de permisos | Mismo marco y ancho que las pestañas | Coherencia · bajo | **CONSERVAR INDEPENDIENTE**, con el mismo marco |
| S-19 | Pestaña «Precios»: `/ListaPrecio` y `/CambiosPrecios` | Configuración comercial | Sale del marco → mismo marco del módulo; subpestañas de 44 | Sí, avanzada | `_ModuloTabs` | Orientación · bajo | **RESERVAR PARA OPERACIONES AVANZADAS** (reubicar en el marco) |
| S-20 | Alta y edición de lista (13 campos) | Definir una lista | 13 campos → 6 esenciales y «Opciones avanzadas» | Página | `<details>` | Menos carga · bajo (se conservan los campos) | **CONVERTIR EN SECCIÓN DESPLEGABLE** (lo avanzado) |
| S-21 | Autorizar, Aplicar y Revertir (3 páginas de confirmación) | Pasos del lote. Son 4 formularios: Aprobar con notas, Rechazar con motivo, Aplicar con fecha de vigencia y Revertir (`CambiosPreciosController.cs:946, 975, 1087`) | Igual. Solo cambian la escala y el retorno | Sí, avanzada | Las mismas páginas | Fusionarlas en la vista previa no cabe en `InvUI.confirmar`, cambia los destinos de error y rompe `CambiosPreciosCircuitoMismoUsuarioHttpTests`. Para una tarea poco frecuente no compensa | **CONSERVAR INDEPENDIENTE** |
| S-22 | Simular sin listas | — | Bloque vacío → estado vacío con «Primero creá una lista» y enlace | Sí (la misma) | `inv-empty` | Se desbloquea la tarea · bajo | **CONSERVAR INDEPENDIENTE**, con el estado vacío |
| S-23 | Menú «Importar / Exportar» y vistas previas `Planillas/Lote*` (#459) | Exportar lo filtrado e importar planillas, precios y stock contado | Ya resuelto por #459: exportar cuesta 2 clics, sin scroll (antes, 3 pantallas). Solo se suma «Agotados» al filtro que exporta, y el motor de la lista tiene que seguir emitiendo `inventario:resultados` (`inventario-productos.js:126`) | Las vistas previas, sí | `PlanillasMenu`, compartido | Coherencia con Clientes y Proveedores · bajo · `PlanillasHttpTests` en los bloques 1 y 4 | **CONSERVAR INDEPENDIENTE** (A-6) |
| S-24 | Calidad de datos · Precios en dólares | Viven en Configuración y no ofrecen vuelta (`CalidadDatos/Index.cshtml:7, 25`; `PreciosDolares/Index_tw.cshtml:20`) | Sumar «Volver a Inventario» cuando se llega desde acá, con un `returnUrl`. El aviso de Calidad de datos sigue como botón (#441) | Sí (otro módulo) | — | Vuelta · bajo · módulo vecino | **CONSERVAR INDEPENDIENTE** (D); el enlace de vuelta lo hace el coordinador |
| S-25 | Rutas y endpoints heredados (CAT-65 a CAT-68) | Ninguno | — | No | — | Menos superficie · algunos solo los usan pruebas | **ELIMINAR POR REDUNDANCIA CON APROBACIÓN** (purga, B-10) |
| S-26 | Estrella «Destacar» | Destacado | Ícono de 36 → acción con estado legible («Destacado»), de 44 | — | — | Claridad · bajo | **CONVERTIR EN ACCIÓN DIRECTA** (con texto) |
| S-27 | «Publicar en Mercado Libre» | Crear un borrador | POST sin confirmar → confirmación y rótulo «Crear borrador en Mercado Libre…», separado de Eliminar dentro de «Más ▾» | — | `InvUI.confirmar` | Evita errores · bajo | **CONVERTIR EN MENÚ DESPLEGABLE** (ítem con confirmación) |
| S-28 | 6 pestañas (`NavegacionModulos.cs:105-115`, repetidas a mano en `Index_tw.cshtml:8-22, 70-76`) | Navegación del módulo | 6 → 5: **Productos · Alertas · Movimientos · Categorías y marcas · Listas de precios**.<br>• **Categorías y marcas**: dos secciones, cada una con su título, su cantidad y sus botones («Importar / Exportar ▾», «+ Nueva»). `?tab=categorias` y `?tab=marcas` abren posicionados en la suya.<br>• **Alertas y Movimientos** no se juntan: tienen permisos distintos (`NavegacionModulos.cs:108-109`), y juntarlas exigiría un tercer nivel de navegación, que es lo que se critica en P-08.<br>• **Listas de precios** reemplaza a «Precios» y queda última. | — | `_ModuloTabs` desde `NavegacionModulos` (una sola definición), con «Más» en pantallas angostas | Menos opciones y una sola fuente · **medio**: toca `NavegacionModulosTests` y `CatalogoTabsHttpSmokeTests` (A-8); los `?tab=` se conservan | **FUSIONAR CON OTRA PANTALLA** (Categorías con Marcas) |
| S-29 | Búsqueda con 4 o 5 `<select>` sin etiqueta (`_Productos.cshtml:22-72`) que aplican al cambiar, más «Lista de precios a mostrar» (`:62-63`) | Filtrar | 4 selects en otra fila → el patrón aprobado en Ventas: búsqueda, «Más filtros (n)» con etiquetas (incluida la lista de precios) y «Aplicar filtros» (`Venta/Index_tw.cshtml:71-126`). Filtros rápidos con contador: **Activos** (por defecto, como hoy, `CatalogoController.cs:94-96`) **· Stock bajo · Agotados · Inactivos**, con `erp-filtros-rapidos` (`Venta/_VentasResultados.cshtml:61-69`). «Seleccionar los N resultados» sigue en la barra de selección | — | Componentes ya usados en Ventas y Proveedores | Coherencia con módulos aceptados y una fila menos · bajo · conteos de solo lectura y «Agotados» (B-14), también en el filtro de exportación (S-23) | **INTEGRAR EN PANTALLA PRINCIPAL** |

### 9.0 Panel «Producto»: qué ve cada permiso

Regla: el panel no le muestra a nadie un dato que la lista no le muestre ya, y un bloque sin permiso no aparece (no se pide para recibir un error).

| Bloque | Requiere | Sin el permiso |
|---|---|---|
| Cabecera (nombre, código, categoría, marca, estado), «Se cobra» con la lista del filtro, stock y mínimo | `productos.view` | — |
| Datos: descripción, características · Cuotas y crédito personal | `productos.view` (ya viene en `GetJson`) | — |
| Costo, Costo US$ y costos adicionales | `productos.edit` o `productos.update` (A-3) | No aparece. El margen se ve como hoy en la lista |
| Comisión | La misma regla que su columna en la lista | Como en la lista |
| Últimos movimientos · Ver todos | `movimientos.view` (`MovimientoStockController.cs:15`), sin el costo (B-18) | Enlace «Stock y unidades»: la ficha ya muestra los movimientos con `productos.view`. El Vendedor no pierde nada |
| Cambios de precio · Deshacer | `precios.view` (`CatalogoController.cs:495`); Deshacer con `precios.revert` | No aparece |
| Botones Editar · Cambiar precio · Ajustar stock | `productos.edit` · `productos.edit` y `precios.apply` · `movimientos.create` | No aparecen |

No hay bloque de alertas: hoy no hay un endpoint de lectura para eso (`AlertaStockController.cs:13` solo devuelve vistas). Las alertas del producto se ven en la pestaña Alertas.

### 9.1 Matriz de decisiones (§27.3)

| Pantalla o componente | Decisión | Justificación |
|---|---|---|
| Pestañas (6 → 5) y cabecera | REORGANIZAR | Un primario, «Importar / Exportar ▾» como está, `_ModuloTabs` con una sola definición y 3 filas en lugar de 4 (P-17) |
| Lista de productos | MEJORAR | Escala, acciones con texto, filtros como en Ventas y columnas fijas (P-01 a P-03, P-11, P-18, P-21) |
| Menú de fila | REORGANIZAR | Tareas frecuentes arriba, jerga afuera, cada ítem con su permiso, Mercado Libre con confirmación (P-10) |
| Panel «Producto» (Ver y Editar) | RECONSTRUIR | El drawer de edición pasa a ser la única superficie del producto, con los bloques de §9.0 (P-05, P-06, P-12) |
| Ficha de inventario | REUBICAR | Pasa a «Stock y unidades», avanzada, enlazada desde el panel; conserva la solapa «Unidades físicas» |
| Nuevo y Editar | FUSIONAR | Un formulario con «Lo esencial» y desplegables, los ids de cada modo y el producto en el título (P-12, P-13, P-30) |
| Historial de precios | FUSIONAR | En el panel Producto (P-06) |
| Movimientos y costos | ELIMINAR CON APROBACIÓN | Lo cubren los últimos movimientos del panel, la ficha y el Kardex (P-06) |
| Registrar ajuste | REUBICAR | Acción directa de la fila, el panel y la alerta, con «queda en N» y búsqueda de producto (P-06) |
| Formulario en línea «Registrar un movimiento» de la ficha | ELIMINAR CON APROBACIÓN | Duplica el diálogo (P-06) |
| Solapa «Unidades físicas» de la ficha | CONSERVAR | Es la única alta de unidades de un producto sin número de serie |
| `/MovimientoStock/Create` | CONSERVAR | Respaldo sin enlaces |
| Aumentar precios | MEJORAR | 2 pasos, alcance desde lo seleccionado o filtrado, cantidad esperada y «Deshacer» (P-14) |
| Diálogo de comisión | ELIMINAR CON APROBACIÓN | La comisión pasa a ser un campo visible de Editar; el endpoint queda hasta la purga (P-11) |
| Destacar | MEJORAR | Acción con estado legible (P-11) |
| Categorías y Marcas | FUSIONAR | Una pestaña con dos secciones; cada una conserva sus botones |
| Alertas | REORGANIZAR | «Críticos» como filtro con una sola definición; acciones en la fila (P-24) |
| Productos críticos | ELIMINAR CON APROBACIÓN | Pasa a ser un filtro; la ruta redirige; se pierden dos columnas (P-24) |
| Estadísticas | REUBICAR | Al menú «Más» (P-24) |
| Detalle de alerta y Alertas por producto | CONSERVAR | Quedan como ruta; las acciones también están en la fila (P-24) |
| `/AlertaStock` y `/MovimientoStock` | MEJORAR | Mismo marco; los exige el modelo de permisos (P-07) |
| Panel Movimientos y Kardex | MEJORAR | Retorno con contexto; Kardex como avanzado (P-15) |
| Unidades e «Inventario global» | MEJORAR | Nombre único, script en archivo, acceso desde la pestaña Movimientos (P-09, P-33) |
| Listas de precios | REUBICAR | Dentro del marco, con «Opciones avanzadas» (P-08, P-20) |
| Cambios por lotes | MEJORAR | Escala, retorno y estado vacío sin listas; las confirmaciones siguen en sus páginas (P-20) |
| Menú «Importar / Exportar» (#459) | CONSERVAR | Ya resuelve P-19; solo suma «Agotados» al filtro que exporta |
| Calidad de datos y Precios en dólares | CONSERVAR | Vecinos; solo se suma la vuelta (P-08) |
| Rutas y endpoints heredados | ELIMINAR CON APROBACIÓN | Sin consumidor, en la purga (B-10) |
| Avisos (compartido) | REEMPLAZAR | El comportamiento pasa a persistente para error y advertencia (P-16) |
| Solapas (4 implementaciones) | REEMPLAZAR | Por el helper compartido (P-32) |
| Confirmador `InvUI` y motor de listado | CONSERVAR | Funcionan; la unificación entre módulos va en otra tanda |

### 9.2 Recomendación por problema (§27.6)

Hay una sola recomendación por problema; los números entre corchetes son criterios de §14.

| Problema | Solución | Criterio |
|---|---|---|
| P-01, P-02, P-04 | Bloque 1: tokens `erp-legible` y controles de 44 | [1], [2] |
| P-03 | Bloque 1: columnas fijas, filtros plegables y cabecera compacta | [3] |
| P-05, P-06 | S-01 a S-06, S-15 y §9.0 | [5] |
| P-07 | S-18 | [16] |
| P-08 | S-19 y S-24 | QA visual |
| P-09 | Glosario único de nombres en el bloque correspondiente | Revisión de textos |
| P-10, P-11 | S-12, S-26 y S-27, y el menú reorganizado | [9], [2], [13] |
| P-12, P-13 | S-07 a S-09 | [4], [14] |
| P-14 | S-10 y B-1 | [6] |
| P-15, P-25 | `returnUrl` en todos los «Volver» y arreglo de `popstate` | [7] |
| P-16 | A-2 | [8] |
| P-17, P-18 | S-12, S-28 y S-29, más B-14 | [3] |
| P-19 | Resuelto por #459 (S-23) | [18] |
| P-20 | S-20 a S-22 | QA visual |
| P-21, P-22 | Columnas fijas y margen inferior igual al alto de la barra | [3] |
| P-23 | `aria-invalid` como única fuente y mensaje en texto | [10] |
| P-24 | S-16 y S-17 | QA visual |
| P-26 a P-29 | Foco, nombre accesible, reflow y tooltips | [10], [15] |
| P-30 a P-33 | S-07, solapas compartidas, utilidades canónicas y script en archivo | Revisión del diff (antirredundancia) |
| P-34 | La guía va después de la aceptación | — |

---

## 11. Propuesta visual: wireframes (§27.5)

La captura del estado actual de cada pantalla está en §7.

**Lista a 1366.** Una fila de solapas y dos de controles, con el patrón de filtros de Ventas (S-28, S-29, S-12).
```
Inventario                                                     (barra superior, 22 px)
┌ Productos │ Alertas 5 │ Movimientos │ Categorías y marcas │ Listas de precios ┐   solapas de 16 px
│ 🔍 [Buscar por nombre o código......] [Más filtros (1)]  [Aumentar precios] [Importar / Exportar ▾][?] [+ Nuevo producto] │
│ (Activos 389) (Stock bajo 18) (Agotados 7) (Inactivos 23)        [⚠ 12 por completar]   38 productos · [Columnas] │
├──────────────────────────────────────────────────────────────────────────────────────────────┤
│ ☐ │ Producto ↑ (fija)                       │ Stock          │ Precio          │ (fija)              │
│ ☐ │ Motor Eléctrico 1/2 HP           ★      │ 99 disponibles │ $ 2.000,00      │ [Editar] [Más ▾]    │
│   │ E2EGENERIC-02 · Motores · Genérica      │                │ precio base     │                     │
│ ☐ │ Lavarropas 6 kg                  ★      │ Bajo · 1       │ $ 620.000,00    │ [Editar] [Más ▾]    │
│   │ LAV-014 · Lavado · Marca X              │                │ lista Minorista │                     │
```
- **Tamaños.** Nombre, precio y stock a 16-18 px. La segunda línea, a 14, ocupa dos líneas si no entra.
- **Acciones de la fila.**
  - Llevan texto y miden 44 px. Quien no edita ve «Ver» en lugar de «Editar».
  - «Más ▾» ofrece: Cambiar precio · Precio en lista (si hay listas) · Ajustar stock — Movimientos · Unidades\* · Generar orden de compra — Crear borrador en Mercado Libre… — Eliminar…. Cada ítem aparece solo con el permiso de su acción.
- **Selección.** La barra inferior dice «3 seleccionados · [Aumentar precios (3)] [Quitar selección]» y deja libre el espacio de la última fila.
- **A 1920**, el contenido toma un ancho máximo legible: el nombre ya no queda a 850 px del precio.

**Lista a 390.**
```
☰ Inventario                       🔔 👤
[Productos] [Alertas] [Más ▾]
[🔍 Buscar producto.....] [Filtros (1)]
[+ Nuevo producto]  [Importar / Exportar ▾][?]
Activos 389 · Stock bajo 18 · Agotados 7 ›
┌ Motor Eléctrico 1/2 HP          ★ ┐
│ $ 2.000,00     ·    99 disponibles │
│ E2EGENERIC-02 · Motores            │
│ [Editar]                 [Más ▾]   │
```

**Panel «Producto», modo Ver** (S-01). Se abre con un clic en el nombre y la lista queda detrás.
```
┌ Motor Eléctrico 1/2 HP ─────────────────────────────── [✕] ┐
│ E2EGENERIC-02 · Motores · Genérica · Activo                  │
│ Se cobra   $ 2.000,00   (precio base)                        │
│ Stock      99 disponibles   (mínimo 5)                       │
│ [Editar] [Cambiar precio] [Ajustar stock]   (según permiso)  │
│ ▾ Datos: descripción, características                        │
│ ▸ Costo y costos adicionales   (solo con permiso de costo, A-3) │
│ ▸ Cuotas y crédito personal                                  │
│ ▸ Últimos movimientos (5)                  Ver todos (Kardex) │  (con movimientos.view)
│ ▸ Cambios de precio (3) · Deshacer         Ver historial      │  (con precios.view)
│ Stock y unidades →  (ficha avanzada: stock, unidades, movimientos) │
└──────────────────────────────────────────────────────────────┘
```
- Cada bloque aparece según §9.0. El precio es el de la lista elegida en el filtro, el mismo que muestra la fila.
- Con zoom o con poco alto, cabecera y pie dejan de ser fijos y el panel se desplaza entero (P-28).

**Panel «Producto», modo Editar** (S-07, igual para el alta).
```
┌ Editar: Motor Eléctrico 1/2 HP · E2EGENERIC-02 ───────── [✕] ┐
│ Lo esencial                                                  │
│ Nombre (obligatorio) [.....................]  Código (obligatorio) [.....] │
│ Categoría (obligatorio) [▾]   Subcategoría [▾]               │
│ Marca (obligatorio) [▾]       Submarca [▾]                   │
│ Costo de compra con IVA (obligatorio) [$ 1.000,00]           │
│ Ganancia [100 %]  ⇄  Precio de venta con IVA (obligatorio) [$ 2.000,00] (grande) │
│ ⚠ El precio queda por debajo del costo.   (en línea, persistente) │
│ Stock mínimo [5]   Comisión del vendedor [0,00 %]  (solo en Editar) │
│ [✓] Activo    Número de serie: no lleva · Cambiar en Trazabilidad │
│ Stock actual: 99  [Ajustar stock]                            │
│ ▸ Costos adicionales e IVA (envío, percepciones, otros: $ 0) │
│ ▸ Cuotas y crédito personal                                  │
│ ▸ Características                                            │
│                                  [Cancelar] [Guardar cambios] │
└──────────────────────────────────────────────────────────────┘
```
- **En el alta:**
  - «Lleva número de serie» es una casilla;
  - la línea de stock es «Stock inicial [ ]»;
  - no aparece la comisión.
- **Ids y envío:** se conservan los de cada modo, y el envío también.

**Categorías y marcas** (S-28).
```
┌ Productos │ Alertas │ Movimientos │ Categorías y marcas │ Listas de precios ┐
│ Categorías (4)                       [Importar / Exportar ▾][?] [+ Nueva categoría] │
│  Nombre ↑            Productos   Estado                [Editar] [Más ▾]  │
├──────────────────────────────────────────────────────────────────────────┤
│ Marcas (5)                           [Importar / Exportar ▾][?] [+ Nueva marca]     │
│  Nombre ↑            Productos   Estado                [Editar] [Más ▾]  │
```
Cada sección tiene su título y su cantidad, así los dos menús «Importar / Exportar» no se confunden. Con `?tab=marcas` la pantalla abre posicionada en Marcas.

**Ajustar stock** (S-06).
```
┌ Ajustar stock: Motor Eléctrico 1/2 HP ───────────┐
│ Stock actual: 99                                   │
│ ¿Qué pasó?  (•) Entró  ( ) Salió  ( ) Conté        │
│ Cantidad [ 5 ]          Queda en: 104              │
│ Motivo [Compra a proveedor ▾]   ▸ Detalle (opcional) │
│                       [Cancelar] [Registrar ajuste] │
└────────────────────────────────────────────────────┘
```
«Queda en» es un cálculo de pantalla: el servidor sigue decidiendo. Desde la pestaña Movimientos, el producto se elige con un buscador.

**Aumentar precios** (S-10, 2 pasos).
```
┌ Aumentar precios ────────────────────────────── [✕] ┐
│ Paso 1 de 2 · Qué y cuánto                            │
│ (•) Los 38 que estás viendo (categoría Heladeras)     │
│ ( ) Los 3 seleccionados   ( ) Una categoría o marca   │
│ ( ) Todo el catálogo (412)                            │
│ Aumento [ 8 ] %  ( ) monto fijo   Redondeo [Sin decimales ▾] │
│ Motivo [Ajuste por inflación ▾]                       │
│                     [Cancelar] [Ver cómo quedan]      │
├ Paso 2 de 2 · Revisá ────────────────────────────────┤
│ 38 productos · 5 se cobran por lista y no cambian     │
│ Heladera 320 L   $ 850.000 → $ 918.000   + $ 68.000   │
│                 [Volver] [Aplicar a 38 productos]     │
└───────────────────────────────────────────────────────┘
Después: la lista se actualiza sola, con un aviso fijo «38 precios cambiados · Deshacer».
```
- **Alcance inicial.**
  - Si hay productos seleccionados, parte de esos; si no, de lo filtrado.
  - Sin selección ni filtro, no queda nada marcado.
- **Deshacer.** Lo ve solo quien tiene `precios.revert`.

---

## 12. Plan de implementación

Va en **una rama**, `task/ux-catalogo`, en el worktree `D:\git\theburyproject1-t-ux-catalogo` creado desde `origin/main`. El trabajo avanza por bloques con commits locales. El propietario ve una previsualización antes de cualquier push, y la PR se abre solo con su OK (METODOLOGIA §33). Los archivos compartidos los escribe solo el coordinador.

- **Paso 0: instancia temporal.**
  - Clon de la base sintética con el nombre `TheBury_catalogo_Preview`, en un puerto propio (`:5350`), arrancada con `scripts/iniciar-erp-local.ps1`.
  - Carga de unos 300 productos ficticios con la **planilla de altas del propio ERP** (CSV generado), variados en nombres largos, inactivos, sin stock, stock bajo, número de serie, en dólares, con lista y sin costo.
  - Desde la UI de la instancia: 2 listas de precios, un lote en cada estado, unidades, movimientos, historial de precios, alertas y los usuarios de cada rol (con los Términos aceptados).
  - Capturas de línea base de todos los estados NV de §5 **antes** de tocar código.
  - La instancia se retira al cerrar la tarea.
- **Bloque 1: base y lista de Productos.**
  - Tokens `inv-*` → escala `erp-legible`, según A-1.
  - Cabecera en 3 filas: «Aumentar precios», «Importar / Exportar ▾» sin cambios y «+ Nuevo producto» (S-12).
  - Filtros como en Ventas, con filtros rápidos con contador y «Agotados» (S-29, B-14). «Agotados» también en `FiltroPlanilla`, así «Exportar» sigue trayendo lo que se ve (S-23). El motor de la lista sigue emitiendo `inventario:resultados`.
  - Fila con acciones con texto y el menú reorganizado, cada ítem con su permiso (S-12, S-26, S-27).
  - Columnas Producto y acciones fijas. Filtros plegados con zoom o en pantalla angosta. La barra de selección deja de tapar filas.
  - Arreglos de «Ir al contenido» (P-25) y del foco en solapas y conmutador (P-26, P-27).
  - Retorno con el filtro: `returnUrl` en todos los «Volver».
  - Avisos persistentes (A-2, un cambio en `shared-ui.js`) y permiso del Historial de precios (B-2).
- **Bloque 2: producto.**
  - `GetJson`: los importes de costo solo para `productos.edit` o `productos.update`, y la lista del filtro (A-3, S-01). `EditAjax` no cambia.
  - Panel «Producto» en modo Ver y Editar, con los bloques de §9.0 (S-01 a S-03). La ficha pasa a «Stock y unidades» (S-01b, S-15).
  - Formulario único Nuevo y Editar, con los ids de cada modo (S-07 a S-09, S-11):
    - el producto en el título;
    - «Lo esencial» con los obligatorios marcados;
    - la comisión visible en Editar;
    - el aviso de precio bajo el costo.
  - Ajustar stock como acción directa, con «queda en N» y búsqueda de producto. Se retira el formulario en línea de la ficha y se conserva la solapa «Unidades físicas» (S-04 a S-06).
  - «Aumentar precios» en 2 pasos, con la cantidad esperada y «Deshacer» (S-10, B-1).
- **Bloque 3: pestañas y stock.**
  - 5 pestañas, con una sola definición en `NavegacionModulos` (S-28).
  - Alertas: el filtro «Críticos» con una sola definición, y acciones en la fila (S-16, S-17).
  - Movimientos, con «Unidades físicas».
  - `/AlertaStock` y `/MovimientoStock` con el mismo marco (S-18).
  - Kardex.
  - Unidades e «Inventario global» con un nombre único y el script pasado a archivo (S-13, S-14).
- **Bloque 4: listas de precios, categorías y marcas.**
  - Listas de precios dentro del marco (S-19), con «Opciones avanzadas» en la lista (S-20).
  - Cambios por lotes con la escala nueva y estado vacío sin listas. Las confirmaciones siguen en sus páginas (S-21, S-22).
  - «Categorías y marcas» en una pestaña, con dos secciones.
- **Fuera de esta tanda:**
  - el bloque B, salvo B-1, B-2 y «Agotados» de B-14, en una tanda de defectos con pruebas;
  - la búsqueda sin acentos (B-14), en una tanda propia con la técnica decidida;
  - la purga (S-25, B-10);
  - la guía del centro de ayuda (P-34);
  - la convergencia del motor de listado con `erp-listado.js`.

**Archivos críticos:**
- **Vistas de Catálogo:** `Views/Catalogo/Index_tw.cshtml`, `_Productos.cshtml`, `_ProductoFila.cshtml`, `_ProductosResultados.cshtml`, `_ProductoDialogos.cshtml` (de ahí sale un parcial de formulario, previa búsqueda antirredundancia) y `_ProductoPaneles.cshtml`.
- **Vistas de Producto:** `Views/Producto/FichaInventario.cshtml` y `Unidades.cshtml`.
- **Vistas de stock y precios:** `Views/AlertaStock/*`, `Views/MovimientoStock/*`, `Views/ListaPrecio/*` y `Views/CambiosPrecios/*`.
- **Estilos:** `wwwroot/css/inventario-ui.css`, `inventario-pantallas.css` y `catalogo-module.css`.
- **Scripts:** `wwwroot/js/inventario-productos.js`, `producto-crear-modal.js`, `producto-editar-modal.js`, `precio-aumento-modal.js`, `ajuste-stock-modal.js` y `ficha-inventario.js`.
- **Backend, solo lectura, permisos de lectura y filtros:**
  - `ProductoController.GetJson`: importes de costo según A-3 y lista del filtro;
  - el filtro del catálogo en el servicio: «agotado» y conteos;
  - `Services/Planillas/ListadosPlanillaService.cs` (`FiltroPlanilla`): «agotado»;
  - `AlertaStockService`: una sola definición de «crítico»; la redirección de `AlertaStock/Criticos`;
  - `Helpers/NavegacionModulos.cs`: las 5 pestañas.

**Lo que se reutiliza:**
- `InvUI.panelFormulario` y `InvUI.confirmar` (`wwwroot/js/inventario-ui.js`);
- `.erp-menu` con `TheBury.anclarPopover` y el helper `data-tabs-teclado` (`shared-ui.js:354-379`);
- `TheBury.formatCurrency`, `TheBury.escapeHtml` y `csrf-fetch.js`;
- `erp-tabla-columnas.*`, `_ModuloTabs` con su «Más», los tokens `--erp-fs-*` y `data-prevent-double-submit`.

**Contratos que se conservan:**
- **Enlaces profundos:** `/Catalogo?editarProducto={id}`, `/Producto/Inventario/{id}?tab=`, `/Producto/Unidades/{id}` y `/MovimientoStock/Kardex/{id}`.
- **Identificadores:** `#form-delete-produto`, los ids de los dos modales y de cada campo (los dos juegos), y los `data-*` de las pruebas. Solo cambian, con la autorización de A-8, los que pertenecen a lo que desaparece (solapas, diálogo de movimientos y formulario en línea).
- **Eventos y filtros:** `inventario:resultados` y los parámetros de `FiltroPlanilla`, de los que depende «Importar / Exportar».
- **Operaciones:** el POST transaccional del alta y la edición no se parte; `RowVersion` y `RequestId` se mantienen.

**Componentes compartidos afectados.** Los escribe solo el coordinador y se registran en `docs/ui/UI-COMPONENT-REGISTRY.md`:
- `shared-ui.js` (avisos);
- `modulo-tabs.css` (foco de la solapa activa, en todo el ERP);
- `erp-tabla-columnas.*` (columnas fijas);
- `tailwind-input.css`: se quitan de las exclusiones las clases de las pantallas revisadas y se regenera con `npm run css:build`;
- `erp-legible.css` y `theme-ml.css`, solo si A-1 resulta en 18 px.

**Riesgos y dependencias:**
- **Alto:** la unificación de Nuevo y Editar y el modo Ver dentro del mismo panel. Se mitiga así:
  - un parcial que recibe el juego de ids de cada modo;
  - la batería de pruebas de §13;
  - las pruebas que leen el Razor fuente, actualizadas según A-8.
- **Alto:** el costo en `GetJson` (A-3). Hay que comprobar con roles que quien edita sin ver costos sigue pudiendo guardar, y que la comisión se conserva.
- **Medio:** las 5 pestañas (`NavegacionModulos`, `NavegacionModulosTests`, `CatalogoTabsHttpSmokeTests`). Se conservan los `?tab=`.
- **Medio:** los avisos persistentes en todo el ERP. Se valida con el harness `e2e-js` completo.
- **Dependencia:** ninguna abierta. #453 y #459 ya están en `main`.
- **Dolarización:** las columnas US$, el alta bloqueada y Precios en dólares se validan con el dólar activo en la instancia temporal.
- **Presupuesto:** unas 2 o 3 sesiones de implementación y unas 3 o 4 horas de validación entre todos los bloques. Si se duplica, paro e informo.

---

## 13. Plan de pruebas (proporcional, AGENTS «Validación»)

- **Por bloque:**
  - `dotnet build` y las clases afectadas, filtradas por nombre. Unos 5 minutos, y 15 como máximo por comando:
    - **Lista, columnas y pestañas:** `NavegacionModulosTests`, `CatalogoTabsHttpSmokeTests`, `CategoriaCatalogoContractTests`, `CatalogoColumnasHttpTests`, `ColumnasCatalogoTests` y `PlanillasHttpTests` (bloques 1 y 4).
    - **Producto y formulario:** `ProductoEditarModalAccesibilidadContractTests`, `OperacionUiAccesibilidadContractTests`, `ProductoGetJsonPermisoContractTests`, `ProductoControllerPrecioTests` y `ProductoCamposValidacionHttpTests` (bloque 2). El parcial nuevo se suma a `TheBuryProyect.Tests/Infrastructure/CatalogoVista.cs`.
    - **Transversales:** `QaPrdP1CorreccionesServiceTests`, `ImportesJsonAmbiguosHttpTests` y `AccionesMutantesTodosLosControllersContractTests`.
  - `scripts/qa/seguridad/inventario-acciones-mutantes.json`, si se agrega o mueve una acción.
- **Playwright focalizado**, contra la instancia temporal: `producto-alta-modal.spec.js`, `listas-precios-flujo.spec.js`, `ui-4e-layout-visual.spec.js`, `e2e-tx/productos/01-05` (la 04 fija las solapas, A-8), `scripts/qa/csp-roles/escenarios/catalogo.js`, y la familia `e2e-js` de producto y columnas, incluidas `cantidades-porcentajes-number.spec.js` y `avisos-y-filtros-compartidos.spec.js`.
  - `e2e-smoke/smoke-readonly.spec.js:57-59` ya está desalineado: espera `role=tab`, y la barra es un `<nav>` con `aria-current`. Se corrige en el bloque 3, con el motivo anotado.
- **Harness `e2e-js` completo** antes del push, porque se tocan componentes compartidos.
- **QA visual de cada pantalla cambiada:**
  - **Anchos:** 390, 768, 1366 y 1920, más zoom de 150 y 200 %, por el usuario objetivo.
  - **Accesibilidad:** teclado, axe sin violaciones y consola y red limpias.
  - **Estados y roles:** todos los estados de §5 con datos, y los roles Vendedor, Gerente y Repositor. Se agrega un usuario de prueba con `productos.edit`, sin permiso de costo ni `precios.apply`, para comprobar A-3.
- **CI completo** una vez, sobre el commit final de la PR.

## 14. Criterios de aceptación

1. **Texto** (con la escala de A-1).
   - Ningún texto del módulo baja de 13 px, y solo etiquetas y encabezados de tabla usan 13.
   - Ayudas, 14; celdas, 15; nombre, precio y stock, 16; campos y botones, 16; títulos, 22 o más.
   - Se mide con el mismo script de A5.
2. **Controles.** Todos miden 40 px o más; la acción principal y los controles en pantallas táctiles, 44. Las casillas, 24, con la celda entera como zona activa.
3. **Primera pantalla.** A 1366, la primera fila de la lista aparece en y ≤ 340. A 390 y con zoom de 200 % se ve al menos un producto. A 150 %, las acciones de la fila se ven sin desplazar de costado.
4. **Formulario.** «Editar» nombra el producto en el título. Todos los obligatorios están marcados y quedan en «Lo esencial», sin solapas.
5. **Una forma por tarea.**
   - **Ver producto:** el panel «Producto», con 1 clic en el nombre, con los bloques de §9.0.
     - El Vendedor ve datos, precio, stock, cuotas y características, sin costo, y ninguna llamada del panel le da error.
     - Los movimientos los sigue viendo en la ficha.
   - **Ajustar stock:** el diálogo, desde la fila, el panel y la alerta.
   - **Historial de precios:** el panel.
   - **Comisión:** el formulario.
6. **Aumentar precios** parte de lo seleccionado o de lo filtrado y nunca marca «Todo el catálogo» por su cuenta. Envía la cantidad esperada, y si el alcance cambió el servidor lo rechaza. Al aplicar, la lista se actualiza sola.
7. **Retorno.** Volver desde cualquier detalle conserva el filtro. «Ir al contenido» lleva el foco a la lista sin recargar.
8. **Avisos.** Los de error y advertencia quedan hasta que se cierran (si se aprueba A-2).
9. **Mercado Libre** pide confirmación.
10. **Pruebas.** axe sin violaciones en todas las superficies cambiadas. Las clases de §13, las specs y `e2e-js` en verde. Los contratos de §12 se conservan.
11. **Estados.** Ningún estado de §5 queda NV sin un motivo aceptado por el propietario.
12. **Aceptación del propietario** en la previsualización.
13. **Permisos en la interfaz.** Cada ítem de menú y cada botón aparece solo con el permiso de su acción; por ejemplo, Cambiar precio pide `productos.edit` y `precios.apply`. Cada acción de fila tiene texto visible.
14. **Importes.** En lectura van en un único formato (`$ 1.000,00`). El aviso de precio por debajo del costo aparece en línea y queda a la vista.
15. **Foco.** Visible en solapas, conmutadores, menús y botones, con contraste de 3:1 o más contra el fondo. Se mide, porque axe no lo revisa.
16. **Marco.** `/AlertaStock` y `/MovimientoStock` tienen el mismo ancho de contenido y los mismos contadores que las pestañas. Se mide.
17. **Datos del producto.**
    - Guardar un producto sin tocar la comisión la conserva.
    - Quien edita sin ver costos puede guardar.
    - El panel muestra el mismo precio que la fila, con la lista elegida.
18. **Exportar.** «Importar / Exportar › Exportar» trae exactamente lo que muestra la lista, también con «Agotados».
