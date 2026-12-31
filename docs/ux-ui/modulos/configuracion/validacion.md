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
