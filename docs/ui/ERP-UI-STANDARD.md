# ERP UI Standard

Fuente canónica de cómo debe construirse la UI de TheBuryProject. Reglas generalizables
únicamente — no historia de micro-lotes, no datos temporales. Ver estado real de cada
pantalla en [UI-REFACTOR-STATUS.md](./UI-REFACTOR-STATUS.md).

## 1. Propósito

Que cualquier chat o agente pueda auditar o construir una pantalla del ERP sin releer
la historia del proyecto. Este documento define reglas; el código real (Foundation/
`_Layout` + `Venta/Index`) es la implementación de referencia.

## 2. Principios

- Consistencia significa mismo lenguaje y reglas, **no** mismo layout exacto.
- Priorizar jerarquía clara, densidad útil y baja carga cognitiva sobre expresividad visual.
- El backend es la autoridad de negocio; la UI no la duplica ni la reemplaza.
- Preservar ids, nombres, bindings, rutas y `data-*` que sean contrato con JS o backend.
- Cambio mínimo: no rediseñar una pantalla cerrada salvo regresión demostrada.

## 3. Estructura Razor / Layout

- Un único `main#main-content`, provisto por `_Layout`. Una vista que usa `_Layout` **no**
  crea otro `<main>`.
- No incluir datos globales hardcodeados en el header (nombre de usuario, contadores, etc.).
- CSS de un módulo no debe romper componentes compartidos (header, sidebar, modales globales).
- Scopear excepciones locales de `.hidden` al selector más específico posible (ej. por id
  de elemento), nunca a un contenedor genérico de página — un override amplio apaga
  `.hidden` legítimos de otras vistas que comparten el mismo layout.
- Evitar `!important` salvo necesidad demostrada y documentada inline.

## 4. Headers y acciones

- Patrón canónico — sin card de "hero" propio para el título de pantalla (ver
  `Catálogo/Index_tw.cshtml`, `Cliente/Index_tw.cshtml`, `Venta/Index_tw.cshtml`): el
  título ya lo muestra la barra superior global (`_Layout.cshtml`), así que no se repite
  en un card aparte dentro del contenido. Las acciones primarias de la pantalla se
  integran a la cabecera del mismo card de contenido — junto a los tabs cuando la
  pantalla los tiene, o junto al título de la sección/listado cuando no.
- No crear un card o header separado solo para repetir el título de la página. Un
  breadcrumb o dato de contexto adicional (estado operativo, eyebrow, etc.) se justifica
  únicamente si comunica algo que la barra global no cubre — y aun así, evaluar primero si
  puede integrarse sin un card propio antes de sumar una superficie nueva.
- **«‹ Volver a …»** (decisión del propietario, 2027-01-02). Toda pantalla con layout dibuja `<partial name="_Volver" />`
  una sola vez, como primer elemento de su contenedor: arriba a la izquierda, en su propio renglón y antes de las pestañas
  propias de la pantalla, de los avisos, de la miga y del título. Nunca va entre las acciones del encabezado.
  - Es un botón con contorno, de 16 px y 40 px de alto (44 en táctil), que nombra el destino («Volver a la venta»,
    «Volver a Clientes»). Es un `<a href>` real, nunca `history.back()`, que después de guardar vuelve al formulario vacío.
  - En una pantalla principal (una entrada del menú, una pestaña, una sub-pestaña o una sección de Configuración) aparece
    solo si se llegó desde otra pantalla con `returnUrl`. En fichas, formularios y pantallas secundarias aparece siempre.
  - El destino lo resuelve el servidor (`Url.Resolver` en `Helpers/VueltaAlLugar.cs`), en este orden:
    1. `ViewData["Volver"]`, cuando la pantalla sabe más (p. ej. «Volver a la orden OC-…»);
    2. el `returnUrl` local;
    3. la pantalla madre: la pestaña del módulo que el usuario puede ver.
  - `ViewData["SinVolver"] = true` solo con la razón escrita y una excepción en la prueba. Los listados pasan
    `returnUrl=@Context.Request.DireccionActual()` en los enlaces de fila, para volver con la búsqueda y la página.
  - Configuración lo dibuja en `_EncabezadoConfiguracion` y Mercado Libre en su layout, los dos arriba de sus pestañas.
    Cuando `_Layout` dibuja la barra del módulo, la vista se lo delega y va arriba de la barra. Nadie más dibuja un
    `arrow_back` de vuelta; `VolverEnTodasLasPantallasTests` lo controla.
- Acciones condicionadas por permiso (`User.TienePermiso`) se resuelven en el servidor,
  no se ocultan solo con CSS.
- Acciones no disponibles no se muestran si un estado disabled no aporta explicación (ver
  §8).
- Una acción que no tiene equivalente en ninguna otra barra de la pantalla (ej. una
  sticky bar mobile) no puede quedar oculta en el breakpoint donde esa barra reemplaza al
  resto de las acciones — solo se ocultan las acciones que sí están duplicadas ahí.

## 5. Tabs

Usar patrón ARIA completo:

```
role="tablist" / role="tab" / role="tabpanel"
aria-selected, aria-controls, aria-labelledby
roving tabindex (solo el tab activo tiene tabindex="0")
ArrowLeft / ArrowRight mueven foco y activan
Home / End van al primer/último tab
```

Además:

- el tab activo debe quedar visible dentro del scroll de la barra;
- si los tabs no entran en el ancho disponible, usar scroll horizontal interno;
- mostrar affordance visual de contenido desplazable (fade lateral) cuando hay overflow;
- mantener el foco visible (`:focus-visible`) en todo momento.

Pestañas que son navegación real (una URL por pestaña, ej. `Seguridad`): `<nav aria-label>` con
`aria-current="page"` (no `tablist`), siempre en la misma posición —primera fila del card, antes de
filtros/toolbar— para que no salten al cambiar de pestaña. La acción primaria vive en la toolbar de la
pestaña, nunca al final de la barra scrolleable (en mobile queda fuera de pantalla). Con overflow, se
centra la pestaña activa y se atenúa el borde que todavía tiene pestañas ocultas.

La barra de pestañas del módulo (`_ModuloTabs`, la del layout) es la excepción: sus pestañas nunca
quedan ocultas detrás de un desplazamiento. Si no entran en un renglón siguen en el de abajo y, en una
barra de 40rem o menos (teléfono, zoom grande), van de a dos por renglón, con ícono y nombre a la
izquierda y el nombre largo en dos renglones (`modulo-tabs.css`, desde el 2026-12-29; antes solo
Configuración). Las pestañas que una pantalla dibuja en su propia tarjeta (Inventario) siguen
desplazándose de costado. Debajo de la barra, todas las pestañas de un módulo usan el mismo ancho de
contenido: ninguna se centra con un tope propio mientras la barra ocupa todo el ancho.

## 6. Tablas y listados

- Tabla real (`<table>`) con `<thead>`/`th scope="col"`, no divs simulando filas.
- Envolver en un contenedor con `role="region"`, `aria-label` descriptivo y scroll
  horizontal propio (`tabindex="0"` para que sea alcanzable por teclado).
- Estados de fila (pill semántica) en columna dedicada, nunca solo color de fondo.
- Acciones por fila agrupadas en una celda `Acciones`, mismo orden en toda la tabla.
- Con 4+ acciones por fila: botones solo-icono de 2rem en una fila sin wrap (nombre accesible visible
  solo en la tarjeta mobile, `title` en desktop; 44px con `pointer: coarse`) y columna `Acciones` fija a
  la derecha (`position: sticky; right: 0`), para que ninguna acción quede fuera de vista ni dispare filas
  de 250px por botones apilados. Las columnas secundarias se fusionan bajo el título de la fila antes que
  agregar scroll horizontal (ver `Views/Ticket/Index_tw.cshtml`, `ticket-module.css`).
- Contenedor angosto (tablet, desktop con sidebar): si la tabla no entra, no dejar columnas clave detrás de
  la columna fija. Container query sobre el shell de la tabla: las columnas secundarias pasan a una línea de
  la celda principal y las acciones se acomodan en 2 filas de botones de 2rem (ver `.seg-table` en
  `seguridad-module.css`).
- Las acciones por fila se resuelven por permiso de cada acción en el servidor (`User.TienePermiso`): un
  botón visible que termina en 403 es un dead end. Sin permiso de escritura, la pantalla queda de solo
  lectura con el motivo explicado, no con controles deshabilitados mudos.
- Barra de selección masiva dentro de un card con `overflow: hidden` no puede ser `sticky` (el card pasa a
  ser el contenedor de scroll): usar `overflow: clip` en ese card para que el conteo siga a la vista al
  recorrer filas.
- Métricas que son a la vez filtros (conteo por estado) van como pestañas con contador y `aria-current`,
  no como tarjetas KPI aparte (§5); cada pestaña conserva el resto de los filtros.
- Columnas configurables por el usuario (mostrar, ordenar, ancho): una sola lista en el servidor arma encabezado, celdas y panel
  (`data-col` en cada una); lo oculto por defecto sale marcado del servidor para que la página sin JavaScript ya muestre lo de siempre.
  Solo en la tabla de escritorio: la tarjeta angosta conserva su composición. El ancho elegido es un mínimo (nunca recorta un importe).
  Mover y cambiar el ancho tienen alternativa con botones (no solo arrastre). La preferencia es del navegador, por usuario, con clave
  versionada; las columnas de datos sensibles se filtran por permiso en el servidor, no se ocultan en el cliente. Componente compartido:
  `erp-tabla-columnas.js` (Inventario › Productos, Ventas, Cotizaciones, Devoluciones, Historial del dólar, Recargo por atraso y Plantillas).
  No en tablas cortas ni de edición: ahí ocultar una columna confunde.
- Pantalla nueva o rediseñada: escala de lectura cómoda (`erp-legible`, catálogo §3). Texto de 16 px (15 en tablas, 13 como piso en
  pastillas y encabezados), contraste 7:1, controles de 40 px (44 los principales), sin mayúsculas sostenidas.
- Pantallas que comparten solapas: mismo ancho y mismo inicio del contenido en todas. Al cambiar de solapa no se mueve la barra, el título
  ni el primer bloque. Lo que limita el ancho se pone en los campos, no en la sección; el texto explicativo va adentro del primer bloque.
- **Formato de tabla: el del listado de Clientes** (pedido del propietario, 2026-12-31; lo siguen Clientes y Proveedores). Las piezas están en
  `erp-listado.css` (catálogo, «Listado con búsqueda en vivo»):
  - **listado:**
    - las pestañas del módulo, dentro de la tarjeta (`erp-listado__cabeza`);
    - un renglón con la búsqueda (lupa adentro y sin «Buscar»), «Más filtros» y la acción principal;
    - el conteo siempre a la vista («1–25 de 148 proveedores activos»), con un botón que quita cada filtro aplicado;
    - los filtros rápidos solo cuando son colas de trabajo con su cantidad (estado de órdenes y comprobantes); activos o inactivos van en «Más filtros»;
    - el encabezado que ordena, solo donde el servidor ordena;
    - las herramientas del listado en el encabezado de la última columna;
  - **tabla de una ficha, un detalle o un informe:** la misma tabla, de borde a borde en su sección (`.erp-seccion > .erp-listado__region`, también en una sección plegable `details.erp-seccion`);
  - **toda tabla:**
    - `caption`;
    - la primera columna en negrita, con el enlace que abre el registro desde toda la fila. Si la fila tiene campos, en negrita sin enlace;
    - un dato secundario debajo;
    - los botones a la derecha, alineados y separados;
    - en el teléfono, la tarjeta del listado, con rótulos en línea solo donde un dato sería ambiguo;
    - el `th` de acciones con `data-card="actions"`.

## 7. Mobile

- Desktop y mobile pueden usar representaciones diferentes (tabla vs. cards) cuando eso
  mejora la usabilidad.
- Si existen dos representaciones, **deben compartir la misma lógica funcional** (mismo
  helper de servidor o de JS resuelve qué acciones/estados se muestran en ambas).
- Nunca permitir overflow horizontal de página completa; una tabla puede tener scroll
  horizontal interno.
- Mobile prioriza lectura, acciones claras y targets táctiles adecuados (mínimo ~40px; con `pointer: coarse`, 44 px:
  `--erp-control` pasa a `--erp-control-principal` y también los botones y campos chicos, 2026-12-31).
- Una tabla pasa a tarjetas por el lugar, no solo por el ancho de la ventana: en el teléfono siempre y, en una pantalla más
  ancha, cuando no entra en su lugar (zoom de 200 %, tableta), con `data-erp-cards` (`erp-table-cards.js`). Un listado con
  tarjeta propia la ata a `[data-erp-tarjetas]` con `:where()`, para que sea la misma en los dos casos.
- La barra de acción fija (`.erp-barra-accion`) nunca tapa el campo con foco: `#main-content` reserva su alto medido. Con
  cancelar y la acción, los dos botones van en un renglón si entran.
- CTAs repetidos entre header y barra sticky mobile no se duplican como dos autoridades:
  misma condición de permiso, mismo destino.

## 8. Acciones y estados

**Acciones**

- Desktop y mobile deben resolver las mismas acciones disponibles para el mismo registro.
- No duplicar reglas funcionales entre dos layouts — calcular una vez (helper compartido,
  ej. `@functions` en Razor) y reusar en ambas representaciones.
- Acciones destructivas (cancelar, anular, eliminar) se diferencian visualmente (color de
  peligro) y se separan espacialmente de las acciones neutras.

- Edición sobre una matriz larga (ej. permisos de rol): barra de guardado fija con conteo de cambios sin
  guardar y "Descartar"; confirmar antes de cambiar de contexto (otro rol) y avisar al salir
  (`beforeunload`). Guardar se deshabilita solo mientras no hay cambios, y el estado lo explica.
- Acciones en lote que desactivan o bloquean cuentas piden confirmación con la cantidad afectada.

**Estados**

- Usar pills/labels semánticos con texto, no depender únicamente del color.
- No usar `line-through` para estados terminales tipo "Cancelada" (ambigüedad con
  tachado de error/typo); un tono `muted` puede complementar el estado.
- No crear controles falsamente interactivos o deshabilitados sin explicación
  (title/aria-label) accesible.

## 8 bis. Reglas generales de interacción (UX-002)

Valen para toda pantalla nueva o rediseñada. Lo específico de cada componente sigue en su sección.

- **Una acción principal por pantalla** (o por estado del registro, como Venta › Detalle): un solo
  `btn-erp-primary` a la vista. Lo demás va como secundario (`btn-erp-secondary`, `btn-erp-ghost`) o en
  «Más acciones». Lo destructivo usa `btn-erp-danger` y queda separado (§8).
- **Qué dice una confirmación** (diálogo compartido: `TheBury.confirmAction` o `data-confirm` /
  `data-confirm-message` con `data-confirm-title` y `data-confirm-label`):
  - el título nombra la acción («Cancelar la orden», «Eliminar origen de fondos»);
  - el texto dice la consecuencia: qué cambia, para quién y si se puede deshacer, sin «¿Estás seguro?»;
  - el botón repite el verbo de la acción («Sí, cancelar la orden», «Confirmar recepción»), nunca «Aceptar»
    ni «Sí» solo;
  - tono `danger` si borra, anula o no tiene vuelta atrás; `primary` para el resto. El foco inicial de
    una confirmación destructiva va a la opción segura (§10).
- **Cambios sin guardar**: un formulario en drawer o modal compara contra la foto tomada al abrirlo
  (`TheBury.formularioModal`). Cerrar con cambios (Escape, la X, el fondo, Cancelar) pregunta «Descartar
  cambios»; sin cambios cierra directo. Una matriz larga sigue la regla de §8 (barra con conteo y
  `beforeunload`).
- **Estados de carga y envío**: todo formulario que cambia datos lleva `data-prevent-double-submit`
  (`shared-ui.js` marca `aria-busy` y deshabilita el envío hasta la respuesta, sin reenviar nada solo).
  Una carga AJAX deja el contenedor con `aria-busy="true"` mientras dura y anuncia el resultado en una
  región `aria-live`; no se usa un spinner sin texto como única señal.
- **Importes en dos monedas**: el servidor decide la moneda y la conversión (componentes del circuito de
  dólares del catálogo; no recalcular en vistas ni JS). Un importe en dólares se escribe con
  `Helpers/FormatoUsd` («US$ 1.234,56»). Un equivalente informativo lleva «≈» y la cotización usada a la
  vista o a un clic. Nunca se muestran dos importes sin decir cuál es el que se cobra o se debe.
- **Impresión**: los documentos con valor (contratos, pagarés, recibos y comprobantes del motor
  documental) se imprimen desde su PDF. Una pantalla que también se imprime (Venta › Detalle, el detalle del
  crédito, el cierre de caja) oculta en `@media print`, en su CSS de módulo, la barra lateral, la barra
  superior y los botones, y deja fluir el contenido en todas las hojas que haga falta (`venta-detalle.css`
  es la referencia).
- **WCAG 2.2 AA**: axe corre con las etiquetas `wcag2a`, `wcag2aa`, `wcag21a`, `wcag21aa` y `wcag22aa`.
  Además de §11:
  - el nombre accesible contiene el texto visible (2.5.3), sin abreviar ni cambiar el verbo;
  - el foco no queda tapado por barras fijas ni drawers (2.4.11);
  - los controles miden al menos 24×24 px (2.5.8; el estándar de la casa es 44 px en táctil);
  - lo que se arrastra tiene alternativa con un clic (2.5.7);
  - un dato ya cargado no se vuelve a pedir en el mismo flujo (3.3.7).

## 9. Filtros y paginación

- Filtros server-rendered vía querystring: la URL con filtros aplicados debe ser
  reproducible (compartible, recargable).
- Cambiar cualquier filtro vuelve a página 1.
- Una página inválida (fuera de rango) se clampea al límite válido, no rompe.
- El total global (para KPIs/tabs) es un dato separado del contenido de la página actual.
- Proveer variante compacta de paginación para mobile (ej. "Página X de Y" en vez de
  todos los números).
- Marcar la página activa con `aria-current="page"`.
- No convertir un tamaño de página puntual (ej. `PageSize=20`) en estándar universal;
  cada listado define el suyo según su propio volumen y necesidad.

## 10. Modales

- Un modal es responsabilidad de un único script (una sola autoridad); no registrar
  listeners de apertura/cierre por duplicado.
- Estado accesible: `aria-hidden` sincronizado con visibilidad real, foco inicial dentro
  del modal, `Escape` cierra, foco vuelve al disparador al cerrar.
- Footer de acciones: en mobile las acciones se apilan (`column-reverse`, ancho completo);
  en desktop van en fila alineadas a la derecha.

Con `<dialog>` nativo (`showModal`):

- una confirmación que pueda abrirse **sobre** un `<dialog>` modal tiene que ser otro `<dialog>` modal:
  el confirmador global (`TheBury.confirmAction`) o, en Inventario, `InvUI.confirmar`;
- un modal propio (no `<dialog>`) que escuche `Escape`/`Tab` en `document` no recibe esas teclas mientras
  el confirmador global está abierto: no necesita detectarlo;
- el foco inicial de una confirmación destructiva va a la opción segura; no se agrega trampa de foco ni
  `role="dialog"` a un modal nativo;
- el descarte de un panel con cambios se pregunta desde el evento `cancel`.

CSS de componentes fuera de `@layer` y la utilidad `.hidden` de Tailwind: la clase del componente le gana
a `.hidden`. Un elemento que se oculta por script no lleva en el mismo nodo una clase con `display`
(envolverlo, usar el atributo `hidden` o declarar `.componente.hidden`).

Las utilidades de Tailwind no se redefinen: ni en el CSS de un módulo (`.flex`, `.grid`, `.gap-2`…) ni en un
`@layer utilities` escrito a mano en `tailwind-input.css`. Lo que está fuera de capa le gana a toda utilidad, y el
bloque manual se emite después de las generadas: en los dos casos `.hidden` y las variantes responsive (`sm:`, `lg:`,
`xl:`) dejan de aplicarse. Un valor propio lleva un nombre de clase propio.

## 11. Accesibilidad

Mínimo exigible en toda pantalla:

- un solo `main` por página;
- skip link funcional al contenido principal;
- foco visible en todo elemento interactivo: una sola regla de 3 px (`--erp-foco`, `--erp-foco-ancho`); un módulo no
  declara un anillo propio más fino;
- los errores de un formulario, juntos en el resumen común (`Shared/_ErroresFormulario` en el servidor, `erp-errores.js` en el
  navegador): cada uno dice su campo y lleva a él, y el resumen recibe el foco, sin `role="alert"`;
- la acción destructiva confirmada va en el par de peligro de 7:1 (`.btn-erp-danger--lleno`);
- navegación completa por teclado (tabs, modales, paginación, filtros);
- ARIA coherente (roles, `aria-selected`, `aria-current`, `aria-controls`, `aria-label`);
- nombres accesibles en botones con solo ícono (`aria-label` o `title`);
- paginación y modales accesibles según §9 y §10;
- no crear controles falsamente interactivos o deshabilitados sin motivo comunicado.
- borde de campos con `--pal-field-border` (>= 3:1); la regla global está en `theme-ml.css` y `standalone-tokens.css`, no
  redeclarar un borde más tenue en el CSS de módulo;
- acento (lima), éxito (esmeralda) e info (celeste) son colores distintos: no usar uno en lugar de otro.

## 12. CSS

- CSS de módulo scopeado a su contenedor raíz (ej. `#venta-index-rework .clase`), no
  selectores globales que puedan filtrar comportamiento a otras vistas.
- Preferir tokens/componentes ya definidos (`shared-components.css`, `theme-ml.css`,
  variables `--vm-*` del módulo) antes que crear valores nuevos.
- No crear variantes locales de un componente que ya existe compartido, salvo necesidad
  real documentada.
- Eliminar CSS muerto solo con evidencia (sin selector usado en el HTML renderizado real).
- No reorganizar ni fusionar reglas existentes solo por estética.
- Respetar `@media (prefers-reduced-motion: reduce)` en animaciones nuevas.
- Motion: solo explica continuidad, feedback o
  estado; nada decorativo ni que haga esperar al operador. Duraciones 100–150 ms feedback,
  150–300 ms cambio de estado, 200–300 ms overlay/navegación; salida más rápida que entrada.
  Solo `transform`/`opacity`/color. Con reduced-motion se quita el desplazamiento y se
  conserva la opacidad/color que confirma la acción (no se anula todo). Usar `fill-mode:
  backwards` en entradas para no pisar estilos inline de salida (toasts).

### 12.1 Convergencia CSS legacy → compartido

El ERP tiene dos capas de CSS coexistiendo a propósito, no por error:

- `theme-ml.css` es la fuente canónica de **tokens** globales (`--erp-*`, `--color-*`,
  paleta oro/navy) — ya aplicada a todos los módulos, legacy o no, vía cascada de
  variables (ver cabecera del propio archivo).
- `shared-components.css` es la fuente canónica de **componentes** reutilizables
  (`.card-erp-metric`, `.filter-panel-erp`, `.chip-erp-*`, `.badge-erp-*`,
  `.table-erp-wrapper`, etc.).
- El CSS legacy por módulo (`cliente-module.css`, `credito-module.css`, etc.) define sus
  propias clases de componente (`card`, `chip-ok`, `page-head`...) con su propio
  `:root` de variables, consumiendo igual los tokens de `theme-ml.css` para el color.

Reglas de convergencia:

1. No migrar CSS legacy existente de forma aislada solo por uniformidad de clases — no es
   un proyecto en sí mismo.
2. Cuando un módulo entra en auditoría, refactor, rediseño funcional o mantenimiento
   relevante (no por el solo hecho de tocarlo tangencialmente):
   - revisar primero si sus componentes locales tienen equivalente en
     `shared-components.css`;
   - si existe equivalente y la migración es de bajo riesgo, reemplazar y eliminar el CSS
     local redundante;
   - si el componente local responde a una necesidad real específica del módulo, puede
     mantenerse, documentando la excepción inline o en la sección de la pantalla en
     `historial/UI-REFACTOR-STATUS-historial.md`.
3. Todo componente nuevo usa primero tokens y componentes compartidos (ya cubierto por
   las reglas de arriba en este mismo §12).
4. No hacer una migración ERP-wide masiva de legacy existente de una sola vez — la
   convergencia avanza módulo por módulo, aprovechando trabajo ya necesario sobre esa
   pantalla (ver §14 y §15: toda migración de componentes pasa por la misma auditoría de
   4 capas y el mismo QA obligatorio que cualquier otro cambio de pantalla).

Objetivo: reducir progresivamente CSS duplicado y aumentar la adopción de
`shared-components.css`, sin introducir regresiones ni trabajo cosmético de bajo valor.

## 13. JavaScript

- Una sola autoridad por comportamiento (un único script inicializa un componente dado).
- No mantener timers/listeners duplicados; usar flags (`dataset.xBound`) para evitar
  doble bind al re-renderizar parciales.
- Eliminar JS sin consumidor demostrado (verificar carga dinámica, no solo texto).
- Preferir helpers compartidos (`VentaModule`, `TheBury`) para comportamiento transversal
  (scroll affordance, toasts) antes de reimplementarlo por módulo.
- Handlers idempotentes cuando el nodo puede volver a inicializarse (modales, tabs tras
  fetch parcial).
- Formularios que mueven dinero o stock (caja, compras, tesorería, cuentas por pagar) llevan `data-prevent-double-submit` (`shared-ui.js`): un reenvío antes de la respuesta no registra la operación dos veces. Enter en un buscador/autocompletar dentro de un formulario nunca debe enviarlo.

## 14. Metodología de auditoría (4 capas)

Que una pantalla esté técnicamente normalizada, sea responsive, accesible y comparta
bien componentes **no significa que su UX esté optimizada**. Toda auditoría UI/UX
evalúa explícitamente estas 4 capas, no solo la primera:

1. **Técnica** — Razor/HTML, partials, CSS, JS, duplicación, contratos, responsive
   técnico, accesibilidad técnica, tests. Pregunta: ¿está bien construido y es
   consistente?
2. **Visual** — jerarquía, densidad, spacing, uso del color, contraste semántico,
   cards/bordes/pills, prioridad visual, scanability, redundancia visual. Pregunta:
   ¿se entiende qué es importante?
3. **Flujo UX** — la pantalla como tarea real: qué intenta hacer el usuario, qué ve
   primero, qué necesita decidir, qué información necesita, qué lo bloquea, qué acción
   espera, si hay acciones compitiendo, pasos o información innecesarios, ambigüedad
   entre guardar/confirmar/aplicar/continuar, dead ends, paridad de prioridad funcional
   en mobile. Sin cambiar reglas de negocio.
4. **Estados reales** — no solo happy path: vacío, con datos, completado, error,
   bloqueado, no viable, estado terminal, mobile. Muchos problemas de UX aparecen solo
   con datos, errores, bloqueos o estados terminales.

**Regla de evidencia**: una pantalla puede pasar la auditoría técnica y aun así
requerir mejoras de UX. El cierre distingue explícitamente
`Técnicamente: ✅/🟡`, `Visualmente: ✅/🟡`, `Flujo UX: ✅/🟡`. Buena paridad, responsive
y tests no habilitan por sí solos la conclusión "no hace falta tocarla".

**Regla de valor real**: toda propuesta visual o de flujo debe responder al menos una:
¿reduce carga cognitiva?, ¿aclara prioridad?, ¿elimina redundancia?, ¿reduce pasos?,
¿hace más evidente una acción?, ¿evita errores?, ¿mejora lectura, responsive o
accesibilidad?, ¿elimina ambigüedad? Si ninguna aplica, no cambiar.

**Redundancia cognitiva**: mismo estado repetido, mismo error mostrado varias veces,
mismo total destacado en varios lugares, badges + color + ícono + label diciendo lo
mismo, información duplicada entre resumen y detalle. Clasificar cada caso como
duplicación útil, duplicación accidental o redundancia cognitiva antes de tocar nada.

**Contradicciones de acciones**: detectar casos como un estado "Rechazado" junto a un
CTA "Confirmar", un CTA primario habilitado sobre un estado "no viable", o la misma
acción duplicada en header y panel. Distinguir contradicción visual (el layout la
sugiere) de contradicción funcional (el backend realmente lo permite); no afirmar bug
funcional sin verificar la lógica real.

**Color y señales**: rojo = bloqueo/error real, amarillo = advertencia, verde =
aprobado/completado, neutro = dato. No comunicar lo mismo simultáneamente con color +
borde + pill + ícono + badge + barra + texto; no tratar cada importe como si fuera un
estado semántico.

**Tablas y resúmenes densos** (complementa §6): priorizar scanability y alineación de
valores, no destacar todas las cifras por igual, dar ancho suficiente a las columnas
importantes, evitar repetir el mismo total con la misma prominencia, separar
claramente editable / calculado / resumen / detalle.

**Microcopy**: para títulos, labels, badges, mensajes, errores y acciones — ¿se
entiende?, ¿usa jerga interna innecesaria?, ¿explica qué hacer después?, ¿distingue
acción de resultado? No cambiar terminología de negocio establecida sin evidencia.

**Flujo end-to-end**: cuando la pantalla es parte de un flujo evidente (pantalla
anterior → actual → acción → resultado/siguiente pantalla), no auditarla como isla.

## 15. QA obligatorio

Antes de marcar una pantalla como cerrada, como mínimo:

```
Playwright contra la app real (no solo tests HTTP)
Viewports: la matriz de abajo, según el nivel del cambio
Navegación por teclado (tabs, modal, paginación)
Sin overflow horizontal de página
Consola sin errores nuevos
dotnet build del proyecto afectado
Tests focalizados relevantes
git diff revisado
```

**Matriz de anchos (fuente única, N-39 / Q-37).** `ui-responsive-protocolo` y la aceptación del
propietario remiten a esta tabla; no repiten otra lista.

| Nivel | Cuándo | Anchos |
|---|---|---|
| 1. Pantalla completa | Pantalla nueva o rediseñada, cierre de una pantalla, drawer, modal complejo, tabla o navegación responsive | Chromium a 390x844, 768x1024, 1366x768 y 1920x1080. 360x800, 900x720, 1024x720, 1280x720 o 1440x900 solo si el problema está cerca de ese ancho |
| 2. Ajuste acotado | Corrección puntual o cierre de una tanda sobre pantallas ya validadas | Chromium a 390 y 1366. 768 y 1920 solo si el cambio toca la grilla, las columnas, los anchos o un breakpoint |
| Aceptación | Recorrido del propietario (`docs/cierre-final/aceptacion-propietario.md`, C1-b) | 1440x900, 1366x768, 1024x768 y 390x844, en su navegador |

Las pruebas Playwright versionadas (`playwright.config.js`) son la regresión automática: sus proyectos
(1366x768, 1280x720, 768x1024, 390x844, 1440x900, 360x740 y 412x915) no reemplazan la QA de esta matriz.

Los anchos se fijaron el 2026-12-19 y se redujeron el 2026-12-25, por pedido del propietario de no gastar tiempo en pruebas sin sentido. La QA visual cubre solo las pantallas que cambió la tanda; las demás no se vuelven a recorrer. Firefox y WebKit se prueban solo en el CI, o ante una incompatibilidad concreta.

Playwright observa, además de responsive: estado vacío, con datos, errores/bloqueos,
prioridad de acciones, scroll, redundancias visibles, modales, feedback y mobile — no
solo el happy path. No ejecutar acciones destructivas.

No afirmar que una pantalla quedó responsive o accesible sin haberla probado en
navegador real. No hacer push sin autorización explícita.

## 15 bis. Navegación por módulos y ayuda contextual

- El menú lateral y las pestañas salen de `Helpers/NavegacionModulos.cs`. Una función nueva se agrega como pestaña o
  sub-pestaña de un módulo existente, no como entrada nueva del menú.
- Cada pestaña declara el mismo permiso que exige su controller; el módulo aparece si el usuario puede abrir al menos una
  y enlaza la primera permitida. La autorización real sigue en el servidor.
- La barra la dibuja `_Layout` en las pantallas principales. Esas pantallas no repiten título, miga ni botones que
  lleven a otra pestaña. Formularios y detalles usan miga, y todas llevan «‹ Volver a …» arriba a la izquierda (§4). En
  las principales aparece solo si se llegó desde otra pantalla (`NavegacionModulos.EsPantallaPrincipal`).
- Las pantallas de un mismo proveedor usan `_ProveedorContexto` (ocultan la barra con `ViewData["SinBarraModulo"]`).
- Acciones frecuentes visibles; las secundarias en un menú «Más» (`details[data-modulo-mas]`).
- Ayuda: el botón «¿Cómo funciona?» del encabezado está siempre visible con sesión. Abre el `<dialog data-erp-ayuda>` de
  la vista si lo tiene o, si no, el panel general de `_Layout` (`_AyudaGeneral`: buscador, guías de la pantalla y del
  módulo, centro de ayuda). No agregar otro botón por pantalla ni textos explicativos permanentes. Los ejemplos con
  importes necesitan una prueba que los verifique contra el servicio real, y los simuladores no leen ni guardan datos.
- Centro de ayuda (`/Ayuda`): una guía es un parcial Razor (`Views/Ayuda/Guias/<Modulo>/`) registrado en
  `Helpers/Ayuda/CatalogoAyuda.cs` con sus permisos, pantallas, recorrido y capturas. El mismo parcial se muestra en el
  centro, en el diálogo de la pantalla y en el manual para imprimir (`/Ayuda/Manual`): el texto no se copia. Las guías
  del módulo general («Para empezar») no piden permisos y las ve cualquiera con sesión; las demás piden al menos uno.
  Procedimiento: `docs/ui/ayuda/como-agregar-una-guia.md`.
- El texto de lectura de la ayuda (guías, diálogos y recorridos) va en 16 px (`--erp-fs-lectura`), con piso de 13 px
  para etiquetas y notas. Lo que no se puede leer en papel (simuladores) se reemplaza al imprimir por una nota
  `.lp-solo-papel`.
- Quien cambie una pantalla con guía actualiza en la misma PR el texto, el recorrido (anclas `#id` o `data-ayuda-ancla`)
  y las capturas (`npm run ayuda:capturas`). `AyudaCatalogoTests` falla si un parcial, un permiso, una pantalla, un ancla
  o una captura ya no existen; `npm run ayuda:capturas:revisar` avisa qué capturas quedaron viejas.
- Un recorrido de pantalla solo resalta y explica: no completa campos, no permite accionar lo resaltado y no envía
  formularios.
- Un recorrido de tarea («Mostrame cómo hacerlo») acompaña al usuario sobre la pantalla real: el usuario toca y escribe, y
  el recorrido señala, espera y explica. Nunca escribe ni elige por él, nunca envía un formulario y un paso «tocar» nunca
  cae en un botón que guarda, confirma o borra (`AyudaRotulosTests`). Esc cierra solo el recorrido, no la ventana abierta.
  Lo que no se deshace, lo que afecta a muchos registros y las consultas llevan solo el artículo.
- Una guía cita los nombres de la pantalla tal cual, en `<strong>«…»</strong>`; `AyudaRotulosTests` falla si uno ya no
  existe. El diálogo de una pantalla con más de cuatro guías muestra la lista «¿Qué querés hacer?» en lugar de pestañas.
  Skill: `/manual-usuario` (escribir un módulo, `actualizar` después de un cambio, `auditar`).

## 16. Implementaciones de referencia

| Referencia | Cubre |
|---|---|
| Global / `_Layout` (`Views/Shared/_Layout.cshtml`) | `main` único, skip link, sidebar, header, permisos por sección, modales globales |
| Catálogo / Inventario (`Views/Catalogo/Index_tw.cshtml`) | patrón de header sin hero (§4): título solo en la barra global, acciones primarias integradas a la cabecera del card de tabs/contenido |
| Venta / Index (`Views/Venta/Index_tw.cshtml`, `_VentasResultados`, `erp-listado.css`, `erp-listado.js`) | listado de lectura cómoda: filtros rápidos con contador, búsqueda y orden server-rendered, columnas configurables, una acción a la vista y el resto en «Más», tarjetas en el teléfono |
| Venta / Details y Completar venta (`Details_tw`, `_VentaWizardForm`) | `erp-legible`: una acción principal por estado, secciones plegables con su resumen, decisiones en `<dialog>`, pasos con «Volver» y «Continuar» fijos |

No asumir que toda pantalla nueva debe copiar literalmente `Venta/Index`; debe seguir
las mismas reglas de este documento, con el layout que su contenido requiera.
