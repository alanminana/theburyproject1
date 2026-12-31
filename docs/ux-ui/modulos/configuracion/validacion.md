# Configuración: validación de la reevaluación integral, PR-1 (T1 a T3)

> Estado al 2026-12-31, rama `task/ux-configuracion-2` sobre `main` 2fddc6c3. Se probó en una previsualización temporal
> con un clon de la base sintética de la instancia de pruebas. Plan aprobado en [plan.md](plan.md); alcance y cobertura
> en [cobertura.md](cobertura.md). T4 (Medios, Envíos y Dólar), T5 (Crédito personal, Puntajes, Mora y Numeración) y el
> Bloque B van en PR propias.

## Commits

| Commit | Contenido |
|---|---|
| 42629981 | T1: mensajes con el camino real (R1) y sin excepción técnica (R7); `_ConfirmModal` con botones de 44 px; un anunciador único y foco al primer campo con error; Esc en una ventana con cambios pregunta antes de cerrar |
| 5a405ec8 | Confirmación común con contraste de 7:1 (rojo oscuro, texto oscuro sobre el acento) |
| 7bc2b6cc | T2: Inicio (`/Configuracion`) con «Falta configurar» y el mapa de secciones; entrada del menú de tu nombre para cualquier permiso de sección (con un solo grupo, directo a su primera sección; sin ninguno, acceso denegado); «Datos de la empresa» como sección; Documentos con sus cuatro opciones a la vista |
| 4a0961de, 528551a9 (integrados en 9f40f5bd y 3678307f) | T3, dos ejecutores en paralelo: conversiones y precios en dólares por producto, y las tres pantallas de la plantilla del contrato, en el marco de Configuración (encabezado, barra, kit legible, barra de guardado común); las cuatro pestañas del editor pasan a secciones a la vista |
| aabbf3ff | T3: guía y recorridos del contrato sin pestañas; el detalle de una conversión cuelga de «Precios en dólares» |
| fa9348d2 | Inicio en dos columnas, el dólar como nota con su insignia en «Dólar de hoy»; guías «Ver qué falta configurar» y «Cargar los datos de la empresa» |
| 3b849a26 | Correcciones de la QA visual del contrato y del dólar (ver abajo) |
| e5c7d91a, 6bc26ed6 | Teléfono y zoom: la barra no suma un renglón por Inicio; la barra de guardado queda separada al final de la página y no tapa el campo enfocado |
| eb9030fc | El recorrido de Inicio termina antes de abrir una sección |
| 09b7e2a9, ae7d7606 | Arreglos de la puesta al día con `main` y de la revisión independiente |

## Pruebas

| Ronda | Pruebas .NET focalizadas | Harness `e2e-js` |
|---|---|---|
| T2 | 242 + 143 (perfiles por rol, matriz de autorización, acceso anónimo) + 137 correctas | 622/622 |
| T3 integrada | 1096 correctas, 51 omitidas (las que piden SQL Server) | 620/620, con los mínimos por archivo que exige el CI |
| Correcciones de la QA | 908 correctas (contrato, documentos, dólar, ayuda, Inicio) + 205 + 100 (ayuda) | 620/620 |

- Pruebas nuevas: `ConfiguracionInicioUiTests` (qué faltantes y notas se arman según los permisos), `ConfiguracionInicioHttpTests`
  (SuperAdmin, solo Documentos, Documentos y Dólar, Vendedor), tres casos de la entrada en `NavegacionConfiguracionTests` y
  `VariablesContratoCreditoTests` (cada variable ofrecida la reconoce el servidor y tiene ejemplo).
- Pruebas que fijaban la interfaz anterior, ajustadas con el motivo en cada commit: el enlace de «Punitorios», el menú del
  usuario en `LayoutUiContractTests`, la barra de Documentos, `pestanas-teclado` (de 6 a 4 casos) y el escenario CSP del alta
  de plantilla.
- `npm run css:check` y `git diff --check` sin observaciones en cada commit.

## Revisión independiente

Un agente revisó en solo lectura el diff de la tanda (permisos, formularios, contratos Razor/JS, XSS, CSP y navegación). No
encontró hallazgos críticos, altos ni medios. Dejó tres de severidad baja, confirmados en el código y corregidos en ae7d7606:

| Hallazgo | Corrección | Prueba |
|---|---|---|
| Inicio contaba los pendientes de Calidad de datos de todos los maestros; la pantalla muestra solo los que el usuario puede ver | El pedido lleva los maestros visibles (`CalidadDatosUi.Visibles`) | `ConfiguracionInicioUiTests` |
| Esc en una ventana con cambios preguntaba aunque el navegador ya la cerrara (segundo `cancel` sin poder cancelarse) | No pregunta si el evento no se puede cancelar | Esc repetido en el navegador: la ventana sigue abierta con lo escrito |
| La guía de Inicio se ofrecía a quien ve secciones de un solo grupo, que nunca llega a Inicio | `GuiaAyuda.Condicion`: se ofrece solo si la entrada lleva a Inicio | `ConfiguracionInicioUiTests` |

Después de poner la rama al día con `main` (Auditoría, #483), la prueba de arquitectura de créditos en dólares tomó
`pedido.Credito` por una lectura del crédito: la propiedad pasó a `CreditoPersonal` (09b7e2a9). Unit y Architecture
completas: 4897 correctas.

## Recorridos de ayuda (`npm run ayuda:recorridos`, 1366 y 390)

| Recorrido | Resultado |
|---|---|
| `configuracion-doc-empresa` | Llega al final |
| `configuracion-contrato-plantilla` | Llega al final (con «Nombre y vigencia» primero) |
| `configuracion-contrato-credito` | Llega al final, sin pestañas |
| `configuracion-contrato-editar` | Llega al final |
| `configuracion-inicio` | Llega al final (de consulta; termina antes de abrir una sección) |

## QA visual (Chromium; capturas en la carpeta local de evidencias, no versionadas)

| Pantalla | Anchos y estados | Resultado |
|---|---|---|
| Inicio | 1366 y 390 con dos faltantes (recargo general y plantilla activa quitados un momento en el clon y repuestos); 1366 sin faltantes; 683×384 (zoom 200 %) | «Configurar» lleva a la sección y la abre; dos columnas en escritorio, una en el teléfono; título en y=238 a 200 % |
| Entrada por rol | SuperAdmin, Administrador (Inicio en solo lectura, sin «Configurar»), Gerente (directo a «Datos de la empresa»), Vendedor (sin entrada; `/Configuracion` niega el acceso) | Correcto |
| Barra de la sección en el teléfono | 390, Inicio y Créditos y mora | Dos renglones, como antes de Inicio (206 → 138 px en Inicio) |
| Plantilla en uso (C-14) | 1366, 768, 1920, 390 y 200 % (QA del agente); 1366 y 390 después de las correcciones; Administrador en solo lectura a 390 | Sin desborde; letra mínima 14 px; la lista de variables es la del editor (29) |
| Listado de plantillas (C-15) | 1366 y 390, SuperAdmin y Administrador | Sin desborde ni errores de consola |
| Editor (C-16), Nueva y Editar | Cinco anchos; insertar variable, Esc, salir con cambios, teclado; 1366×768 después de las correcciones | Una sola barra en la columna lateral (más el visor de la hoja); 16 px de aire sobre la barra de guardado; `{{INTERES_MORA_TEXTO}}` reconocida; el vendedor de la vista previa es el de la plantilla |
| Conversión: vista previa (C-08) | 1366 y 390 | Correcto |
| Precios en dólares por producto (C-11, C-12) | En pesos: 1366, 768, 1920 y 390 | El aviso dice dónde se cambian los precios y cómo pasarlos a dólares; el producto vuelve directo a la sección |

## Correcciones que salieron de la QA

- Dos listas de variables con nombres distintos (la plantilla en uso mostraba los alias viejos `{{Vendedor.Nombre}}`):
  ahora salen de una sola lista (`Helpers/VariablesContratoCredito`), con descripción y ejemplo.
- La pantalla pedía usar `{{INTERES_MORA_TEXTO}}` y la vista previa la marcaba como desconocida; además se ofrecía el
  porcentaje diario, que el servicio rechaza con un recargo distinto de 0 %.
- La vista previa mostraba un vendedor de ejemplo en lugar del escrito en la plantilla.
- Plantilla en uso: el nombre y el estado estaban dentro de «Datos del vendedor»; quien solo puede mirar leía «al guardarla».
- Editor a 1366×768: dos barras de desplazamiento en la columna lateral y sin aire antes de la barra de guardado.
- Después de «Descartar» el foco se perdía; en el teléfono la barra (dos renglones) podía tapar el campo enfocado: una
  regla propia del contrato pisaba la común.

## Pendientes

- **Recorridos sin datos:** falta la corrida sobre un ERP recién instalado de `configuracion-inicio` y de los dos del editor
  del contrato (cambiaron); la matriz del manual los deja pendientes.
- **Sin datos en la base (NO APLICA):** detalle y recuperación de una conversión (C-09, C-10); el listado con otra
  plantilla; la lista de precios en dólares con el ERP dolarizado (dolarizar no se hace sobre la base de QA).
- **Anotados, de antes de la tanda:** el «Editar» del bloque «en uso» repite el de la fila (C-15); la vista previa de una
  conversión muestra los dólares con hasta 8 decimales, a propósito, y no avisa si la cotización es del día anterior (va con
  el Dólar, en T4); la barra de una sección con subsecciones sigue ocupando la primera pantalla a 200 % (M-01 de
  [diagnostico.md](diagnostico.md)).
- **Lector de pantalla real:** no se probó.
- **Aceptación del propietario:** pendiente.

# PR-2 (T4 y T5)

> Estado al 2026-12-31, rama `task/ux-configuracion-3` sobre `main` 1243ad51 (PR-1 fusionada, #484). Previsualización
> temporal en el puerto 5390 con un clon de la base sintética. En ese clon, y solo ahí, se cargaron los datos que faltaban
> para ver cada estado: una tarjeta con dos cuotas, los precios en dólares, un dólar a mano y los tipos de documento
> Contrato y Pagaré.

## Commits

| Commit | Contenido |
|---|---|
| d3c4f373 | Envíos y armados: leyenda de la tabla y «Envíos» y «Armados» como encabezado de su grupo de filas |
| 4b69a13b | Recálculo de puntajes (C-19): «Aplicar» llega deshabilitado hasta una vista previa con cambios y la confirmación dice cuántos cambian |
| a349f83a | Prefijos (D6): con los tipos Contrato y Pagaré, sus prefijos son de solo lectura y dicen dónde se cambian |
| c339b772 (integrado en 83b05a03) | Dólar (D3), ejecutor en paralelo: «Cargar a mano» en el chip, aviso «Los precios usan otro dólar», un nombre por operación y confirmación al cambiar la fuente |
| 624906e2 (integrado en 6b111edf) | Medios (D7), ejecutor en paralelo: «Editar cuotas» cambia todas las cuotas de una tarjeta en una ventana (solo las filas cambiadas, en una transacción y con auditoría); eliminar «Crédito personal» dice qué pasa |
| 9d324cdd, a55601c3 | Crédito personal (D8): el guardado de la página es todo o nada (una transacción); «Agregar el plan» y «Agregar el perfil» tienen su propio envío y guardan solo lo suyo; con cambios pendientes, la ventana ofrece guardarlos o descartarlos |
| f1bc0de6 | Guía de Crédito personal, rótulos de auditoría de las tres acciones nuevas y mensajes de la conversión con el nombre del botón |
| 5249af7e | Hallazgos de la revisión independiente (abajo) |
| 64ef619f | Kit de lectura: un botón secundario o fantasma deshabilitado se ve apagado |

## Pruebas

| Ronda | Pruebas .NET focalizadas | Harness `e2e-js` |
|---|---|---|
| Integración de T4 y T5 | 5305 correctas, 7 omitidas (Unit, arquitectura y las clases de integración de Configuración) | 621/621 |
| Ayuda, rótulos y moneda | 351 correctas, 14 omitidas | — |
| Hallazgos de la revisión | 649 correctas, 4 omitidas (Crédito personal, controlador, permisos, inventario de acciones y arquitectura) | 623/623 |

- Integridad por base: un paso rechazado al final del guardado deja el recargo general y los planes como estaban
  (`CreditoPersonalGuardadoHttpTests`; sin la transacción la prueba falla).
- Recorridos de ayuda a 1366 y 390: los de Medios (con el nuevo), Dólar, Crédito personal, Recálculo y Prefijos llegan
  al final.

## Revisión independiente

Un agente revisó el diff consolidado sin tocar archivos. Sin hallazgos en el guardado todo o nada, los permisos, Medios,
Dólar, Recálculo, Prefijos ni el inventario. Tres en el envío de Crédito personal, corregidos en 5249af7e con su prueba
(las dos del harness fallan sin la corrección):

1. Sin perfiles, Enter en un campo de la página enviaba con «Agregar el plan» (el primer botón del formulario, en una
   ventana cerrada) y se perdía lo cambiado. Ahora se envía como «Guardar cambios».
2. El guardado de la página todavía leía los campos de las ventanas de alta: un alta rechazada que «Descartar» devolvía
   podía pisar un perfil con el mismo nombre. El POST principal ya no los recibe.
3. «Guardar los cambios primero», después de un «Agregar el plan» vacío, no enviaba nada.

## QA visual

Chromium a 390, 683 (1366 con zoom al 200 %), 768, 1366 y 1920, sin desbordes ni errores de consola:

- Medios, ventana «Editar las cuotas de …»: en el teléfono cada cuota es un bloque. El foco empieza en la primera opción
  y Esc con cambios pregunta antes de cerrar.
- Crédito personal: el aviso de cambios pendientes en «Agregar un plan»; «Descartarlos» vuelve la página a lo guardado y
  esconde el aviso.
- Dólar: el chip con «Cargar a mano» abre la ventana en Dólar de hoy. El aviso «Los precios usan otro dólar» aparece
  con un dólar a mano distinto. La confirmación al cambiar la fuente dice de cuál a cuál y que lo cargado a mano sigue
  rigiendo. «Pasar los precios a dólares» se confirmó en el clon: el mensaje repite el nombre del botón.
- Recálculo: «Aplicar» deshabilitado se ve apagado (corregido en 64ef619f; antes se veía igual que habilitado).
- Prefijos: contrato y pagaré de solo lectura con «Cambiarlo en Tipos de documento»; sin esos tipos siguen editables.

## Pendientes

- **Bloque B** (PR-3).
- **Lector de pantalla real:** no se probó.
- **Aceptación del propietario:** pendiente.
