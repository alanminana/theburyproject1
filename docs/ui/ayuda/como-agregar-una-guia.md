# Centro de ayuda: cómo agregar o actualizar una guía

El centro de ayuda (`/Ayuda`) y el botón «¿Cómo funciona?» comparten el contenido. Cada guía se escribe **una sola vez** y se muestra
en el centro, en el buscador, en el diálogo de su pantalla y en el manual para imprimir (`/Ayuda/Manual`). Regla general:
ERP-UI-STANDARD §15 bis.

## Piezas

| Pieza | Dónde | Qué contiene |
|---|---|---|
| Catálogo | `Helpers/Ayuda/CatalogoAyuda.cs` | Módulos, guías (clave, título, resumen, palabras clave, permisos, pantallas, parcial, recorrido, capturas, fuentes) y recorridos (pantalla, permiso, vistas, pasos) |
| Texto | `Views/Ayuda/Guias/<Modulo>/_<Guia>.cshtml` | El cuerpo de la guía, con las clases `lp-*` de `erp-ayuda.css` |
| Diálogo de la pantalla | p. ej. `Views/Venta/_AyudaVenta.cshtml` | Pestañas que incluyen los parciales de las guías: no se copia texto |
| Buscador | `Helpers/Ayuda/AyudaBuscador.cs` | Sin tildes ni mayúsculas, por comienzo de palabra, todas las palabras; sinónimos en `Sinonimos` |
| Simuladores | `Helpers/Ayuda/AyudaMonedaSimulador.cs` + `AyudaController.Simular*` | Función pura con la regla real del ERP; GET que no lee ni guarda datos |
| Recorridos | `wwwroot/js/erp-recorrido.js` sobre Driver.js 1.14.0 (`wwwroot/lib/driver.js`) | Solo resaltan y explican |
| Capturas | `wwwroot/ayuda/capturas/<modulo>/<guia>/<paso>-<1366\|390>.png` + `manifest.json` | Generadas con Playwright sobre datos sintéticos; las dibuja `Views/Ayuda/_Capturas.cshtml` |
| Manual para imprimir | `Views/Ayuda/Manual.cshtml` + `@media print` de `ayuda-centro.css` | Portada, índice y las guías que el usuario puede ver, por módulo; filtros de módulo y rol del centro |

## Agregar una guía

1. Leer el código y los documentos de la pantalla (reglas, permisos, textos de botones). La guía describe lo que el ERP hace hoy:
   nada de importes inventados ni funciones que siguen cerradas por un criterio pendiente (mostrarlas solo si el criterio está habilitado,
   como `_TresMonedas` con `ICriteriosDolares`).
2. Escribir el parcial en `Views/Ayuda/Guias/<Modulo>/`. Arriba, un comentario Razor con la clave de la guía y los archivos que describe.
   Frases cortas y en voseo; los nombres de botones y pantallas, tal como se ven.
3. Registrarla en `CatalogoAyuda.Guias`: permisos con los que se ve (alcanza con uno), pantallas (`controller`/`action`) donde aplica,
   palabras clave con las que la buscaría alguien que no conoce el nombre técnico, y las fuentes (código y documentos). Solo las guías
   del módulo general (`CatalogoAyuda.ModuloGeneral`, «Para empezar») van sin permisos: las ve cualquiera con sesión iniciada.
4. Mostrarla en el diálogo de su pantalla: sumar su clave y el nombre de la pestaña al `AyudaDialogoViewModel` que la pantalla pasa a
   `Views/Ayuda/_DialogoGuias.cshtml` (como `Venta/_AyudaVenta`). El diálogo no tiene texto propio, así el centro y la pantalla dicen lo
   mismo, y solo muestra las guías que el usuario puede ver. Si la pantalla no tiene diálogo propio, el panel general ya la lista por
   pantalla y por módulo.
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
3. Asociarlo a la guía (`Recorrido: "<clave>"`): el centro muestra «Recorrer la pantalla» y el diálogo, «Recorrer esta pantalla».
4. Un paso cuya ancla no se ve se salta solo (permisos, estados). Si un paso depende de datos, decirlo en su texto.
5. Probarlo de punta a punta con teclado (flechas, Esc) y comprobar que no se creó ni se modificó nada.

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

En la misma PR: actualizar el parcial, revisar las anclas del recorrido y regenerar las capturas si cambió lo que muestran.
`AyudaCatalogoTests` y el harness `e2e-js/ayuda-buscador-recorrido.spec.js` avisan lo que se rompió.
