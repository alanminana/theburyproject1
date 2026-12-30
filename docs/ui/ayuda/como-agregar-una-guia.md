# Centro de ayuda: cómo agregar o actualizar una guía

El centro de ayuda (`/Ayuda`) y el botón «¿Cómo funciona?» comparten el contenido. Cada guía se escribe **una sola vez** y se muestra
en el centro, en el buscador, en el diálogo de su pantalla y en el manual para imprimir (`/Ayuda/Manual`). Regla general:
ERP-UI-STANDARD §15 bis.

## Piezas

| Pieza | Dónde | Qué contiene |
|---|---|---|
| Catálogo | `Helpers/Ayuda/CatalogoAyuda.cs` y, para cada módulo nuevo, `Helpers/Ayuda/Modulos/Ayuda<Modulo>.cs` | Módulos, guías (clave, título, resumen, palabras clave, permisos, pantallas, parcial, recorrido, capturas, fuentes) y recorridos (pantalla, permiso, vistas, pasos). El archivo de un módulo expone `Modulo`, `Recorridos` y `Guias`, y `CatalogoAyuda` los suma con `..` (como `AyudaSeguridad`) |
| Texto | `Views/Ayuda/Guias/<Modulo>/_<Guia>.cshtml` | El cuerpo de la guía, con las clases `lp-*` de `erp-ayuda.css` |
| Diálogo de la pantalla | p. ej. `Views/Venta/_AyudaVenta.cshtml` | Pestañas que incluyen los parciales de las guías: no se copia texto |
| Buscador | `Helpers/Ayuda/AyudaBuscador.cs` | Sin tildes ni mayúsculas, por comienzo de palabra, todas las palabras; sinónimos en `Sinonimos` |
| Simuladores | `Helpers/Ayuda/AyudaMonedaSimulador.cs` + `AyudaController.Simular*` | Función pura con la regla real del ERP; GET que no lee ni guarda datos |
| Recorridos | `wwwroot/js/erp-recorrido.js` sobre Driver.js 1.14.0 (`wwwroot/lib/driver.js`) | De pantalla («Recorrer esta pantalla»): resaltan y explican. De tarea («Mostrame cómo hacerlo»): acompañan al usuario mientras él toca y escribe, sin guardar nada |
| Nombres citados | `TheBuryProyect.Tests/Unit/AyudaRotulosTests.cs` | Cada `<strong>«…»</strong>` de una guía y cada «…» de un recorrido de tarea tiene que existir en las pantallas |
| Capturas | `wwwroot/ayuda/capturas/<modulo>/<guia>/<paso>-<1366\|390>.png` + `manifest.json` | Generadas con Playwright sobre datos sintéticos; las dibuja `Views/Ayuda/_Capturas.cshtml` |
| Manual para imprimir | `Views/Ayuda/Manual.cshtml` + `@media print` de `ayuda-centro.css` | Portada, índice y las guías que el usuario puede ver, por módulo; filtros de módulo y rol del centro |

## Agregar una guía

1. Leer el código y los documentos de la pantalla (reglas, permisos, textos de botones). La guía describe lo que el ERP hace hoy:
   nada de importes inventados ni funciones que siguen cerradas por un criterio pendiente (mostrarlas solo si el criterio está habilitado,
   como `_TresMonedas` con `ICriteriosDolares`).
2. Escribir el parcial en `Views/Ayuda/Guias/<Modulo>/`. Arriba, un comentario Razor con la clave de la guía y los archivos que describe.
   Frases cortas y en voseo; los nombres de botones y pantallas, tal como se ven y entre `<strong>«…»</strong>`: `AyudaRotulosTests`
   falla si uno no existe en las pantallas. Un botón que en la computadora es solo un ícono se nombra por su texto al pasar el mouse y
   se describe («el escudo»); si en el celular dice otra cosa, se aclara («En el celular dice «Permisos».»). La prueba no detecta un
   nombre que existe pero en otra pantalla: eso se revisa en el navegador.
3. Registrarla en `CatalogoAyuda.Guias`: permisos con los que se ve (alcanza con uno), pantallas (`controller`/`action`) donde aplica,
   palabras clave con las que la buscaría alguien que no conoce el nombre técnico, y las fuentes (código y documentos). Solo las guías
   del módulo general (`CatalogoAyuda.ModuloGeneral`, «Para empezar») van sin permisos: las ve cualquiera con sesión iniciada.
4. Mostrarla en el diálogo de su pantalla: sumar su clave y el nombre de la pestaña al `AyudaDialogoViewModel` que la pantalla pasa a
   `Views/Ayuda/_DialogoGuias.cshtml` (como `Venta/_AyudaVenta`). El diálogo no tiene texto propio, así el centro y la pantalla dicen lo
   mismo, y solo muestra las guías que el usuario puede ver. Con más de cuatro guías (`CatalogoAyuda.MaximoPestanas`) muestra la
   lista «¿Qué querés hacer?» en lugar de pestañas, agrupada por el `Grupo` de cada `PestanaAyuda`. Si la pantalla no tiene diálogo
   propio, el panel general ya la lista por pantalla y por módulo.
5. Si tiene un ejemplo con importes, agregar la prueba que lo verifica contra el servicio real (patrón `AyudaModulosEjemplosTests`).
6. Pensarla también en papel: el manual imprime el parcial tal cual. Un simulador (`.lp-sim`) no sale impreso; antes de él va una
   `<p class="lp-nota lp-solo-papel">` que lo explica, y ese párrafo solo se ve al imprimir. Nada de contenido plegado (`<details>`) que
   haga falta leer.
7. Correr `AyudaCatalogoTests` y revisar la guía en el centro y en el diálogo, en 390, 768, 1366 y 1920 px, y en la vista de impresión
   del manual.

## Agregar un recorrido

1. Elegir anclas estables y visibles al entrar a la pantalla: un `id` existente (los protegen las pruebas) o, si no hay, un
   `data-ayuda-ancla="<nombre>"` en el elemento. Nunca una clase de estilo. Resaltar la tarjeta o sección entera, no solo su título
   o un campo: el globo debe señalar lo que explica.
2. Registrar el recorrido en `CatalogoAyuda.Recorridos` con la pantalla, **todos los permisos que exige abrirla** (los
   `[PermisoRequerido]` del controller y de la acción) y las vistas donde están las anclas. `AyudaCatalogoTests` comprueba las tres cosas.
3. Asociarlo a la guía (`Recorrido: "<clave>"`; los demás recorridos de la guía, en `OtrosRecorridos`): el centro muestra «Recorrer la
   pantalla» y el diálogo, «Recorrer esta pantalla».
4. Un paso cuya ancla no se ve se salta solo (permisos, estados). Si un paso depende de datos, decirlo en su texto.
5. Probarlo de punta a punta con teclado (flechas, Esc) y comprobar que no se creó ni se modificó nada.

### Recorrido de una tarea («Mostrame cómo hacerlo»)

Acompaña una guía paso a paso sobre la pantalla real: el usuario toca y escribe, el recorrido señala y explica. Se registra como los
demás y la guía lo nombra en `Recorrido` o, si la guía tiene varias tareas, en `OtrosRecorridos`: cada función del manual tiene su
recorrido, y la guía ofrece un botón por cada uno, con el título del recorrido como rótulo. Es de tarea si algún paso no es `Mirar`
(`RecorridoAyuda.DeTarea`). `PermisosTarea` oculta el recorrido a quien abre la pantalla pero no puede hacer la tarea: hacen falta
todos, y uno u otro se escribe como un permiso con `AccionAlternativa`, igual que en `[PermisoRequerido]`. `Requisito` (desde el
2026-12-30) dice qué tiene que existir antes, si el recorrido trabaja sobre algo ya cargado: `new("al menos una orden de compra",
"orden-de-compra")`. Si un paso no aparece, el aviso dice «Para esto tiene que haber …» y ofrece «Mostrame cómo: …» con el recorrido que
lo crea, solo a quien puede hacerlo; así, en un ERP sin datos, el recorrido no se corta sin explicar por qué. `Que` va en minúscula y sin
punto; el recorrido previo es de tarea y no es el mismo (`AyudaCatalogoTests`). Se comprueba corriendo los recorridos sobre una base nueva
sin datos (`previsualizacion-erp.ps1 -SinDatos` y `npm run ayuda:recorridos`): cada uno llega al final o avisa qué falta. Cada `PasoRecorrido` tiene:

| Campo | Para qué |
|---|---|
| `Accion` | `Mirar` (se avanza con «Siguiente»), `Tocar` (el globo pide tocar lo señalado y avanza cuando el usuario lo toca; no muestra «Siguiente») o `Completar` (el usuario escribe o elige y sigue con «Siguiente») |
| `Opcional` | El paso se saltea si su ancla no aparece. Un paso obligatorio espera 6 s su ancla y, si no llega, el recorrido termina con un aviso |
| `Pantalla` | Si el paso está en otra página (p. ej. la edición de un usuario), el recorrido sigue ahí cuando el usuario llega |
| `Navega` | El paso es un enlace que carga otra página de la misma pantalla (p. ej. una pestaña con su propia dirección). El recorrido sigue en la página nueva |

Reglas:

- Termina **antes** de guardar: el último paso señala el botón y dice «guardás vos». Mientras corre, ningún formulario se envía y Esc
  cierra el recorrido sin cerrar la ventana ni borrar lo escrito.
- Un paso `Tocar` nunca cae en un botón que envía (`AyudaRotulosTests.UnPasoTocar_NuncaCaeEnUnBotonQueEnvia`).
- En una lista, el recorrido empieza por el buscador («Buscá a la persona»). Si después el paso de fila encuentra su botón en varias
  filas, resalta la lista, les pone un borde punteado y dice «Si hay varias, elegí la que necesitás»: el texto del paso nombra el estado
  que tiene que tener («Tocá «Ver» en la venta que vas a facturar»). Una fila es un `tr`, `li`, `article` o `role="row"`, o, en una lista
  de tarjetas, cada hijo del bloque común con la misma etiqueta y la misma primera clase; una barra de pestañas o un menú no cuentan. Si
  lo elegido no sirve, el aviso propone volver y probar con otro. Un ancla de fila va en cada fila; un ancla de pestaña, en una sola.
- Lo que está dentro de un `<details>` cerrado no se señala: el paso anterior tiene que decir que se abra («Tocá «Anular anticipo»»).
- Iniciado desde el diálogo, empieza en el paso de la página donde está el usuario (si ya está en la pestaña de permisos, no le pide
  volver a la lista).
- De 2 a 7 pasos. Las pruebas del motor están en `e2e-js/ayuda-recorrido-tarea.spec.js`.
- Lo que no se deshace (dar de baja, eliminar, cancelar) también lleva recorrido: acompaña hasta el botón final, no lo toca y lo dice.

### Probar los recorridos en el navegador

`npm run ayuda:recorridos`, con `$env:E2E_BASE_URL`, `$env:E2E_USER` y `$env:E2E_PASS` de una instancia con base sintética, recorre de
punta a punta cada recorrido que las guías ofrecen a ese usuario, a 1366 y a 390. Toca lo que cada paso «Tocar» señala, nunca escribe ni
envía nada, y no toca un botón que guarde, confirme o borre. `$env:RECORRIDOS` acota a unas claves; `$env:RECORRIDOS_SIN_DATOS` acepta
que esas terminen en «No encuentro…» porque la base no tiene los datos que necesitan. En una lista que deja elegir, toca la primera
fila marcada y, si el recorrido termina en «No encuentro…», lo repite con la siguiente (hasta 4); el informe dice cuál sirvió. El informe queda en
`qa-evidence/ayuda/recorridos-<ancho>.json`. No corre en el CI: necesita una instancia con datos.

## Capturas

- Se generan con datos sintéticos: una base `*_Preview` o el stack efímero del CI, sembrados con `GenericE2ESeedRunner`,
  `ClienteAptitudPunitorioE2ESeedRunner` (caja abierta del administrador) y `AyudaCapturasE2ESeedRunner` (cotizaciones). El sembrador
  se niega fuera de una base `_Preview` local o del CI.
- Local: `$env:E2E_BASE_URL`, `$env:E2E_USER` y `$env:E2E_PASS` del administrador de la base sintética, y `npm run ayuda:capturas`.
  En GitHub: workflow «Capturas del centro de ayuda» (manual), que publica el artefacto `ayuda-capturas` con la misma estructura.
- Para una captura nueva: agregarla en `e2e-ayuda/capturas.spec.js` (URL, elemento que indica que la pantalla terminó de cargar y vistas
  de origen) y en la guía (`Capturas`). `AyudaCatalogoTests` falla si falta un archivo o si queda uno sin guía.
- Fechas y horas se tapan solas (`time`); otro dato variable se marca con `data-ayuda-volatil`. Dos corridas seguidas deben dar los
  mismos archivos.
- Regenerar todas juntas con el mismo método (local o CI): las fuentes del sistema cambian el render.
- Se versionan porque son parte del manual. Se sirven como cualquier estático de `wwwroot`, sin sesión: solo pueden mostrar datos
  sintéticos.
- `npm run ayuda:capturas:revisar` lista las capturas cuyas vistas cambiaron después de generarlas (informativo, no bloquea).

## Manual para imprimir

- `/Ayuda/Manual` arma un manual con las guías que el usuario puede ver; admite `?modulo=<clave>` y `?rol=<rol>` como el centro.
  «Imprimir o guardar como PDF» usa `data-action="print"` (`csp-actions.js`); cada guía tiene además «Imprimir esta guía».
- La impresión sale en A4 con texto negro sobre blanco: oculta el menú, el encabezado, los filtros, los botones y los simuladores, salta
  de hoja en cada módulo y no corta capturas, pasos ni tarjetas. Todo eso vive en el `@media print` de `ayuda-centro.css`.
- Las capturas del manual cargan sin `loading="lazy"`: si no, la impresión las deja en blanco.

## Cuando cambia una pantalla con guía

En la misma PR: actualizar el parcial, revisar las anclas del recorrido y regenerar las capturas si cambió lo que muestran. Si cambió
solo un nombre, se adapta la guía; se reescribe solo la tarea cuyo flujo cambió. `AyudaRotulosTests`, `AyudaCatalogoTests` y los
harness `e2e-js/ayuda-buscador-recorrido.spec.js` y `ayuda-recorrido-tarea.spec.js` avisan lo que se rompió. La skill
`/manual-usuario actualizar` hace la revisión completa.
