# Catálogo (Inventario): diagnóstico

> Diagnóstico de la reevaluación integral (METODOLOGIA.MD), presentado al propietario y aprobado el 2026-12-27. Describe
> el estado **antes del rediseño** (`main` 5027bb15); las líneas citadas son de ese commit. Lo implementado y medido
> después está en [validacion.md](validacion.md). Las capturas de evidencia no se versionan.

## 1. Resumen ejecutivo (§27.1)

**Qué encontré.**
- **Alcance.** 68 interfaces en 8 controladores propios más Planillas: una pantalla con 6 pestañas, 11 paneles y diálogos sin URL, unas 30 páginas secundarias, 7 rutas o endpoints heredados sin consumidor y 5 módulos vecinos.
- **El problema central es de tamaño, no de contraste.**
  - El 87 % del texto mide menos de 15 px y en la lista diaria casi la mitad mide 12 px.
  - Paradójicamente, la pantalla menos usada era la única con letra de 16 px: la página de Planillas, que #459 ya reemplazó por un menú.
- **El segundo problema es estructural.**
  - **Ver un producto:** no existe una pantalla para eso. Para conocer su precio hay que entrar a editarlo.
  - **Tareas repartidas:** los movimientos de un producto se ven en 5 lugares, el precio se cambia por 6 caminos y el stock se ajusta con dos formularios distintos en la misma ficha.
  - **Volver:** al regresar a la lista se pierde el filtro.

**Qué funciona bien (se conserva).**
- **Diálogos y teclado:**
  - los diálogos son `<dialog>` nativos y bien resueltos: foco adentro, Escape devuelve el foco y preguntan antes de descartar cambios;
  - el foco se ve en casi todo el módulo;
  - las columnas se pueden mover y ensanchar también por teclado.
- **Lista de productos:**
  - el filtro se reproduce desde la dirección y se pasa a Planillas;
  - la selección se mantiene entre páginas;
  - las tablas se apilan como tarjetas por container queries.
- **Contraste:** cumple 7:1 en el 91 % del texto.
- **Operaciones sensibles:**
  - los cambios de precio y stock usan transacciones, `RowVersion` y `RequestId`;
  - la confirmación de Eliminar es clara y la vista previa del aumento de precios es buena;
  - Categorías y Marcas están bien resueltas, aunque con letra chica.

**Qué funciona mal (prioritario).**
1. Letra de 12 a 14 px y controles de 36 a 40 px en toda la operación diaria (**CRÍTICO** para este usuario).
2. Al ampliar la pantalla se rompe la lista: a 150 % las acciones quedan fuera de la vista; a 200 % y en el teléfono la primera pantalla no muestra ningún producto.
3. No hay una pantalla de «ver producto». «Editar» no dice qué producto se está editando y los 6 campos obligatorios no están marcados.
4. Duplicados: hay 5 vistas de los mismos movimientos, 3 historiales de precio y dos pantallas propias que repiten Alertas y Movimientos.
5. Riesgos de operación:
   - «Ajustar precio base» arranca marcado en «Todo el catálogo» y no le pasa al servidor la cantidad que mostró la vista previa;
   - «Publicar en Mercado Libre» se ejecuta sin confirmar, justo al lado de «Eliminar»;
   - los avisos, errores incluidos, desaparecen a los 4 o 5 segundos.
6. Volver desde la ficha, el Kardex, las unidades o el historial pierde el filtro. En Productos, «Ir al contenido» recarga la página.

**Qué conservaría:**
- los diálogos nativos y su confirmación;
- la tabla con columnas configurables y las tarjetas en móvil;
- Categorías y Marcas;
- la vista previa del aumento;
- las páginas Kardex (para imprimir), Unidades, Listas de precios y Cambios por lotes (con sus pantallas de confirmación), como operaciones avanzadas;
- el menú «Importar / Exportar» con su «?», tal como quedó en #459, igual que en Clientes y Proveedores;
- la solapa «Unidades físicas» de la ficha, que es el único lugar donde se registran unidades de un producto sin número de serie.

**Qué reconstruiría:**
- Un **panel lateral «Producto»** que se abre con un clic en el nombre, sin salir de la lista. Tiene dos modos:
  - **Ver:** precio que se cobra, stock, datos, costo según permiso, y los últimos movimientos y cambios de precio con su «Deshacer».
  - **Editar:** el mismo panel.
- El formulario de alta y edición, como **un solo formulario** con lo esencial arriba (los obligatorios marcados) y el resto en secciones desplegables. El POST no cambia.

**Qué fusionaría.**
- En el panel Producto: «Movimientos y costos», el panel «Historial de precios» y «Alertas por producto».
- Pestañas: de 6 a 5, que quedan **Productos · Alertas · Movimientos · Categorías y marcas · Listas de precios**. Categorías y Marcas comparten pestaña, cada una con su título y sus botones. Las direcciones `?tab=` se conservan.
- En Alertas: «Productos críticos» pasa a ser un filtro, con el mismo criterio que hoy usa la página (alertas pendientes de tipo crítico o agotado). «Estadísticas» va a «Más».

**Qué eliminaría** (pide aprobación):
- el formulario en línea «Registrar un movimiento de stock» de la ficha, que duplica «Registrar ajuste»;
- el diálogo «Movimientos y costos»;
- el diálogo aparte de comisión. La comisión ya viaja oculta en el formulario de edición (`_ProductoDialogos.cshtml:789`, procesada en `ProductoService.cs:488`) y pasa a ser un campo visible. Su endpoint sigue hasta la purga;
- la página «Productos críticos», que pasa a redirigir a Alertas filtrado;
- en una tanda de purga aparte, 7 rutas y endpoints heredados sin consumidor.

`/MovimientoStock/Create` no se elimina: no tiene enlaces y queda como respaldo cuando un POST falla.

**Qué movería:**
- «Unidades físicas» de la cabecera a la pestaña Movimientos;
- «Ajustar stock» y «Cambiar precio» al menú de cada fila;
- «Activo» a lo esencial del formulario. En Editar, «Lleva número de serie» se muestra como dato, con enlace a Trazabilidad, porque la edición no lo cambia;
- en la fila de una alerta, las acciones «Ajustar stock» y «Generar orden de compra».

**Qué agregaría** (lo funcional, sujeto a decisión):
- filtros como los de Ventas (búsqueda más «Más filtros (n)» con etiquetas) y **filtros rápidos con contador**: Activos (por defecto, como hoy) · Stock bajo · Agotados · Inactivos;
- búsqueda de producto en el diálogo de ajuste, en lugar del `<select>` con todos los productos;
- el «stock resultante» a la vista al registrar un ajuste;
- un aviso, en el mismo formulario, cuando el precio queda por debajo del costo;
- avisos de error que se quedan hasta que el usuario los cierra;
- una guía de Inventario en «¿Cómo funciona?», una vez aprobado el rediseño.

**Qué simplificaría:**
- la cabecera de la lista: de 4 filas de controles a 3, con un solo botón primario;
- el precio: 3 campos principales y el desglose en secciones desplegables;
- «Aumentar precios»: de 3 pasos a 2 («Qué y cuánto», después «Revisá»), que parte de lo seleccionado o lo filtrado, nunca de todo el catálogo;
- el alta de listas: 6 campos esenciales y el resto en «Opciones avanzadas».

**Qué modernizaría:**
- una sola implementación de solapas, con el helper compartido y teclado uniforme;
- el menú de fila y el de «Más» con el mismo componente `.erp-menu`;
- avisos persistentes en una región con nombre;
- la escala `erp-legible` en lugar del vocabulario `inv-*` de 12 a 14 px;
- el script en línea de Unidades pasado a un archivo propio.

**Cómo quedaría el flujo nuevo.**
- **La lista es la única pantalla de trabajo.**
  - Un clic en el nombre abre el panel Producto, con todo a la vista y los botones Editar, Cambiar precio y Ajustar stock.
  - El menú de cada fila hace las mismas tareas sin abrir el panel.
- **Al volver de cualquier detalle**, el filtro sigue aplicado.
- **Lo avanzado** queda a un clic, fuera del camino diario: listas y lotes, Kardex imprimible, ficha de stock y unidades, e importación por planilla (menú «Importar / Exportar»).

**Beneficios.**
- Lectura cómoda sin usar el zoom.
- Consultar un producto, incluso para el Vendedor, cuesta 1 clic, sin cambiar de pantalla ni entrar a editar.
- Ajustar stock sin salir de la lista.
- Menos riesgo de cambiar todo el catálogo por error.
- Una sola forma de hacer cada tarea, y 5 pestañas en vez de 6.

**Decisiones que te pido:** ver §2. El bloque A condiciona el diseño; el bloque B es funcional y va en tandas aparte.

---

## 3. Diagnóstico: problemas por causa y severidad

Las columnas **Evid.** indican quién lo encontró y cómo: `C` = verificado por el coordinador (captura o código), `M` = medido en navegador por un agente, `L` = lectura de código por un agente.

### Causa 1: escala y tamaño (legibilidad)

| Id | Sev. | Problema | Evid. |
|---|---|---|---|
| P-01 | CRÍTICO | **Texto operativo de 12 a 14 px.** El 87 % del texto mide menos de 15 px. En la lista: encabezados, segunda línea y pastillas a 12; nombre e importes a 14. No crece ni a 1920. | M (A5: 690 nodos), C (E01) |
| P-02 | ALTO | **Controles chicos:** botones de 40, íconos de fila de 36, casillas de 18, ayudas de 28 y enlaces de retorno o «Limpiar filtros» de 18-20. | M |
| P-03 | ALTO | **Zoom y teléfono:** a 150 % la columna de acciones queda fuera de pantalla; a 200 % y a 390 la primera pantalla no muestra ningún producto (cabecera, botones y filtros ocupan unos 540 px). En el drawer, con 200 %, quedan 189 px útiles. | M, C (R01-911x1.5, R01-390) |
| P-04 | MEDIO | **Dos escalas en el módulo:** Planillas usa 16/44 y el resto 12-14/36-40. Hay 4 tratamientos de título y 5 anchos de contenido distintos a 1920. | M |

### Causa 2: arquitectura de información y duplicación

| Id | Sev. | Problema | Evid. |
|---|---|---|---|
| P-05 | ALTO | **No existe «ver producto».** El nombre lleva a una ficha que solo muestra stock; para ver el precio hay que entrar a Editar › Precios. | C (F12) |
| P-06 | ALTO | **Una tarea, varios caminos:**<br>• **Movimientos de un producto:** 6 vistas (diálogo, solapa de la ficha, Kardex, pestaña filtrada, `/MovimientoStock` y la solapa de «Inventario global»).<br>• **Precio:** 3 historiales y 6 caminos para cambiarlo.<br>• **Ajuste de stock:** 3 interfaces para el mismo POST, ninguna desde la lista. En la ficha, «Registrar ajuste» (diálogo) y «Registrar un movimiento de stock» (formulario) hacen lo mismo, y queda `/MovimientoStock/Create` como respaldo.<br>• **Consulta:** quien no edita no puede ver descripción, características ni cuotas (`_ProductoFila.cshtml:65, 192`). | L (A1, A4), C |
| P-07 | ALTO | **Alertas y Movimientos duplicados:** `/AlertaStock` y `/MovimientoStock` repiten las pestañas con otro marco (1012 px contra 766 de ancho, sin contadores). Existen como destino para quien no tiene `productos.view`. | C (F03 frente a F04), M |
| P-08 | MEDIO | **Pantallas que sacan de contexto:** «Precios» sale del marco del catálogo y abre un tercer nivel con subpestañas de 36 px. Calidad de datos y Precios en dólares se abren dentro de Configuración y no ofrecen vuelta. | C (F08), M |
| P-09 | MEDIO | **Nombres inconsistentes:** «Inventario», «Catálogo» e «Inventario global» para lo mismo. El número de serie tiene cuatro nombres («Requiere número de serie», «No serializado», «Trazabilidad Desactivada OFF», «La venta no exige elegir una unidad»). También «Kardex», «Simulación» frente a «Lote», y «Ajustar» para algo que solo sube. | M |

### Causa 3: acciones y flujo

| Id | Sev. | Problema | Evid. |
|---|---|---|---|
| P-10 | ALTO | **Menú «···»:** no ofrece Editar, Cambiar precio ni Ajustar stock. Mezcla tres historiales parecidos y usa jerga. «Publicar en Mercado Libre» envía un POST sin confirmar, justo encima de «Eliminar», y en realidad crea un borrador. | C (E02; `inventario-productos.js:267-273`) |
| P-11 | ALTO | **Acciones solo con ícono** (lápiz, «···», estrella), explicadas solo con `title`. El nombre del producto, único destino de la fila, es un blanco de 115×21. | M |
| P-12 | ALTO | **Editar:** el título no nombra el producto en ninguna solapa. Los 6 obligatorios no están marcados y quedan repartidos en dos solapas. «Activo» y «Requiere número de serie» están en la solapa Stock, que además es un callejón: dice «Solo lectura» y no ofrece enlace. | C (E04a, E04f) |
| P-13 | ALTO | **Sección Precios:** 15 campos con jerga fiscal y scroll interno en todos los anchos. Los importes aparecen en tres formatos («1000,00», «2000», «$ 1.000,00») y «Ganancia %» se ve cortado. Acepta una ganancia negativa sin avisar (precio 96.801 con costo 121.001). | C (E04b, P36c) |
| P-14 | ALTO | **Aumento masivo:** sin selección previa arranca en «Todos los productos», que alcanza todo el catálogo en 4 clics. No envía la cantidad esperada (B-1). Al terminar pide «refrescá los filtros» en lugar de refrescar la lista. | C (E06; `precio-aumento-modal.js:629-660`) |
| P-15 | ALTO | **Retornos que pierden el contexto:** «← Inventario» desde la ficha, el Kardex, las unidades y el historial cae en Productos sin el filtro. El botón Atrás del navegador sí lo conserva. | M |
| P-16 | ALTO | **Avisos efímeros:** los avisos, errores incluidos, se descartan a los 4-5 s (`shared-ui.js:164`, `catalogo-index.js:159-161`). | C (código) |
| P-17 | MEDIO | **Cabecera de la lista** en 2 filas, con 4 botones del mismo peso. La primera fila de la tabla empieza en y=417 de 768. | C (E01) |
| P-18 | MEDIO | **Filtros y búsqueda:**<br>• filtros sin etiqueta visible; los `<select>` aplican al cambiar;<br>• falta «Sin stock»;<br>• la búsqueda distingue acentos;<br>• el estado vacío es genérico. | M, C |
| P-19 | ~~MEDIO~~ | **Planillas:** 3 pantallas de alto, 5 tareas apiladas y lo más simple al fondo (y=1580 a 1984). **Resuelto por #459**, que reemplazó la página por el menú «Importar / Exportar» y sus ventanas. Falta tu aceptación. | C (F17 antes, G02 después) |
| P-20 | MEDIO | **Listas y lotes:**<br>• Cambios por lotes no se puede usar sin listas, y la pantalla no lo explica (bloque vacío);<br>• pide «IDs separados por coma»;<br>• el alta de lista tiene 13 campos, y según su propia ayuda 5 no tienen efecto. | C (F11), M |
| P-21 | MEDIO | **Columnas extra sin columnas fijas:** al desplazarse se pierde de qué producto es cada fila o dónde están sus acciones. | M |
| P-22 | MEDIO | **La barra de selección tapa filas:** 62 px a 1366 y 147 a 390. | M |
| P-23 | MEDIO | **Cuatro formas de validar:** mensaje propio, burbuja nativa, mensaje junto al campo e ida al servidor. La comisión fuera de rango no muestra texto. | M |
| P-24 | MEDIO | **Alertas:** sin filtros, el panel vacío dice «con esos filtros». «Críticos» y «Estadísticas» son páginas sueltas con un retorno de 20 px. | C (F03), M |

### Causa 4: accesibilidad técnica

| Id | Sev. | Problema | Evid. |
|---|---|---|---|
| P-25 | ALTO | En Productos, «Ir al contenido principal» recarga la página: `popstate` → `reload`, en `inventario-productos.js:124` (WCAG 2.4.1, nivel A). | C (código), M |
| P-26 | ALTO | Foco invisible en la solapa activa (1,97:1, `modulo-tabs.css:81-101`, compartido) y en el conmutador «Producto Activo». | M |
| P-27 | ALTO | El conmutador «Activo» del alta no tiene nombre accesible (`_ProductoDialogos.cshtml:482`). Es la única violación que detecta axe, de severidad crítica. | M |
| P-28 | MEDIO | Reflow a 400 % del drawer: el cuerpo deja 48 px visibles y el pie queda cortado. | M |
| P-29 | BAJO | Menús sin rol; 1 de 10 ayudas asociada con `aria-describedby`; 46 `title` como tooltips; placeholders a 6,3:1; la instrucción atenuada de una opción deshabilitada a 4,21:1. | M, L |

### Causa 5: técnica frontend

| Id | Sev. | Problema | Evid. |
|---|---|---|---|
| P-30 | MEDIO | Alta y edición duplicadas: dos formularios de unas 500 líneas y dos scripts de unas 600, con controles distintos para el mismo dato (autocompletado frente a `<select>`). | L |
| P-31 | MEDIO | **Tres vocabularios visuales** (`inv-*`, `erp-legible`, `moneda-*`) y Tailwind crudo en los diálogos.<br>**Clases sin efecto:** 3, excluidas de la compilación (`tailwind-input.css:16-19`).<br>**CSS muerto:** reglas de borde rojo que pisa la regla vigente del ERP «sin borde rojo» (`tailwind-input.css:61-64`), que **se conserva** como decisión previa. | L, C |
| P-32 | MEDIO | Cuatro implementaciones de solapas con teclado distinto; el helper compartido `data-tabs-teclado` (`shared-ui.js:354-379`) no lo usa ninguna. | L |
| P-33 | BAJO | **Duplicados:** 5 formateadores de moneda y 3 de escape HTML, que repiten `TheBury.formatCurrency` y `escapeHtml`.<br>**Código en la vista:** un script en línea de 200 líneas con una variable global (`Unidades.cshtml:826-1020`) y 15 atributos `style=""`.<br>**Carga:** 12 scripts sin `defer`. | L |
| P-34 | BAJO | Inventario no tiene guía en el centro de ayuda. Coincide con la decisión previa de escribirla después de aprobar el rediseño. | L |

---

## 8. Modern Web Guidance (§7.5)

- **Disponibilidad.** La herramienta estuvo disponible y se ejecutó de verdad: 19 búsquedas y 25 guías recuperadas, con `--skill-version 2026_12_03-43a3eefc`. Solo corre desde PowerShell.
- **Sin guía específica** para subida de archivos, combobox ni paginación.

| Guía | Estado actual | Decisión |
|---|---|---|
| `dialog`, `navigation-drawer` | `<dialog>` + `showModal()` correcto; encabezados mezclados (h1 y h2) | **Aplicar**: un solo nivel de encabezado y foco inicial con `autofocus`. Promover `.inv-drawer` a canónico |
| `light-dismiss-a-dialog` | Respaldo por script ya presente | **Aplicar** `closedby="any"` solo en paneles de consulta (mejora progresiva) |
| `declarative-dialog-popover-control` | Apertura por JS | **Descartar**: recién disponible y el polyfill sería una dependencia |
| `animate-to-from-top-layer` | Entrada animada, respeta `reduced-motion` | **Descartar** la animación de salida (solo Chromium) |
| `tabs` | 4 implementaciones; clases alternadas por JS | **Aplicar**: una sola, con `hidden` y estilo desde `aria-selected`. **Descartar** `focusgroup` (limitado) |
| `menu`, `viewport-aware-dropdowns` | `.erp-menu` con popover y anclaje por JS (el respaldo que pide la guía) | **Aplicar**: también «Más» con `.erp-menu`. **Posponer** el anclaje por CSS |
| `tooltip` | 46 `title` | **Aplicar**: texto visible o toggletip (se promueve `[data-lp-info]`). Sin `interestfor` |
| `responsive-table`, `size-aware-styling` | Container queries correctas | **Conservar**; sumar encabezado y columna fijos |
| `sortable-table` | Orden en servidor con `aria-sort` | **Conservar** |
| `scrollability-affordance-hints` | 81 líneas de JS | **Proponer** al coordinador la técnica de fondo `local` sin JS (34 vistas): tanda aparte |
| `forms` | Etiquetas ocultas; aplica al cambiar; 14 px y 40 de alto | **Aplicar**: etiquetas visibles, escala, `aria-current="step"`, foco al cambiar de paso |
| `accessible-error-announcement`, `validate-input-after-interaction`, `required-field-feedback` | Mensajes por campo correctos; marca visual neutralizada | **Aplicar**: `aria-invalid` como única fuente, `:user-invalid` y obligatorios marcados con texto, sin borde rojo (regla del ERP) |
| `persistent-toast-notifications`, `accessibility` | Descarte a 4-5 s; región sin nombre | **Aplicar** (decisión A-2): región fija con nombre y Cerrar. Sin `ariaNotify` |
| `typography`, `respect-os-text-scale` | `rem` correcto; tamaños chicos | **Aplicar** la escala. **Descartar** `<meta name="text-scale">` (limitado) |
| `drag-and-drop`, `accordion` | Columnas con alternativa por teclado; `<details>` nativo | **Conservar** |

Popover ya se usa sin respaldo (Baseline recién disponible desde 2025-01). **Se mantiene:** el ERP corre en Chrome actualizado y ya depende de él en otros módulos.

---

## 10. Comparación de eficiencia (§27.4)

**Cómo se cuenta y de dónde sale cada número:**
- **Convención de conteo:** clics en botones y enlaces; no cuentan el tipeo ni las elecciones dentro de un `<select>`.
- **«Hoy»:** medido por A3a a 1366×768 como administrador.
- **«Propuesto»:** es una **estimación**, que se mide en la previsualización.
- **Contraste con el código:** A4 contó los mismos recorridos con una convención más amplia, que suma los selects y la confirmación. Por ejemplo, ajustar el stock da 9 clics hoy y 7 con la propuesta. La mejora relativa es la misma con las dos convenciones.

| Tarea | Hoy (medido) | Propuesto (estimado) | Pantallas | Campos manuales | Desplazamientos | Cambios de contexto |
|---|---|---|---|---|---|---|
| Consultar precio, costo y stock | 2 clics (lápiz y Precios), en modo edición. El nombre lleva a una ficha sin precio. El Vendedor no tiene camino a la descripción ni a las cuotas | 1 clic (nombre → panel en modo Ver) | 2 → 1 | 0 | Precios con scroll interno → sin scroll a 1366 | 1 → 0 |
| Encontrar por código | 1 clic y escribir; 28 tabulaciones | Igual, con unas 12 tabulaciones al arreglar «Ir al contenido» | 1 | 1 | 0 | 0 |
| Cambiar el precio de un producto | 3 clics y el campo; nada nombra el producto; a 390 y con zoom, varias pantallas de scroll | 3 clics (Más › Cambiar precio abre Editar en el precio, Guardar) y el campo; el producto en el título | 1 | 1 | Varias pantallas → 0 a 1366 | 0 |
| Ajustar el stock | 3 clics y 1 cambio de página; se pierde el filtro | 3 clics (Más › Ajustar stock › Registrar), sin cambio de página, con «queda en N» | 2 → 1 | 2 (cantidad y motivo) | 0 | 1 → 0 |
| Crear un producto | 3 clics y cambio de solapa obligatorio; obligatorios sin marcar en 2 solapas | 2 clics (Nuevo › Guardar); una sola vista con todo lo obligatorio arriba | 1 | 8 | 1 o 2 en una columna | 0 |
| Aumento a una categoría | 4 clics desde «Todos», más elegir la categoría y refrescar a mano | 3 clics si la categoría ya está filtrada (Aumentar › Ver cómo quedan › Aplicar), sin refresco manual | 1 | 1 o 2 | 0 | 0 |
| Ver los movimientos de un producto | 3 clics (por Kardex) o 5 (por filtro), con cambio de pantalla | 1 clic (los últimos en el panel); 2 al Kardex, con retorno al filtro | 2 → 1 | 0 | 0 | 1 → 0 |
| Reponer lo que está bajo | 4 desde el select Stock y el menú; desde Alertas no hay acción de compra | 3 (filtro rápido «Stock bajo» › Más › Generar orden de compra), también desde la alerta | 2 | 0 | 0 | 1 |
| Desactivar un producto | 4 (lápiz › solapa Stock › interruptor › Guardar) | 3 (Editar › interruptor › Guardar) | 1 | 0 | 0 | 0 |
| Bajar la lista en Excel | Antes de #459: 2 clics y 3 pantallas de scroll. En 5027bb15: 2 clics (Importar / Exportar › Exportar a Excel), sin scroll | Igual que en 5027bb15, también con «Agotados» | 1 | 0 | 0 | 0 |
| Volver a la lista desde un detalle | Pierde el filtro (medido) | Conserva el filtro | — | — | — | — |

**Desplazamientos (estimado):**
- **A 1366:** la primera fila de la lista pasa de y=417 a y≈330. Entran unas 7 u 8 filas en vez de 6, aun con letra de 16.
- **A 390:** el primer producto queda en y≈300, contra y=604 de hoy.

---
