# Manual de usuario y ayuda interactiva: propuesta (Etapa 1)

Fecha: 2026-12-29. Requerimiento: «Manual de usuario y ayuda interactiva». Documentos que acompañan a esta propuesta:

- [`cobertura.md`](cobertura.md): matriz módulo × funcionalidad (artículo, recorrido, verificado y pendiente).
- [`bitacora.md`](bitacora.md): lo que se hizo, con PR, commits y decisiones.
- [`usabilidad.md`](usabilidad.md): problemas de la interfaz que se encontraron durante el relevamiento, informados aparte y sin corregir.

## 1. Resumen

El ERP ya tiene la base:

- el centro de ayuda (`/Ayuda`), con buscador y manual para imprimir;
- el botón «¿Cómo funciona?» en cada pantalla;
- 15 guías filtradas por permiso;
- 3 recorridos por pantalla con Driver.js;
- capturas que se regeneran solas.

Falta cubrir la mayoría de las funciones (unas 110 tareas en 13 módulos; hoy tienen guía menos de 15) y que el recorrido **acompañe al usuario mientras hace la tarea**. Hoy el recorrido solo muestra la pantalla.

La propuesta no cambia de herramienta ni suma dependencias. Agrega cinco cosas:

1. **Una guía por tarea**: un artículo corto, con pasos numerados y los nombres exactos de la pantalla.
2. **«Mostrame cómo hacerlo»**: un recorrido por tarea sobre la pantalla real. El usuario toca los botones de verdad. El recorrido señala, espera y explica: nunca escribe, guarda ni confirma nada por él.
3. **Ayuda de cada pantalla con la lista «¿Qué querés hacer?»**: muestra las tareas de esa pantalla, y al elegir una el artículo se abre en la misma ventana.
4. **Pruebas que detectan guías viejas**: si una pantalla cambia el nombre de un botón o saca un elemento que una guía usa, la prueba falla en la misma PR.
5. **La skill `/manual-usuario`**: escribe las guías de un módulo, las adapta después de un rediseño y audita la cobertura.

## 2. Inventario y cobertura

Detalle por funcionalidad: [`cobertura.md`](cobertura.md). Los relevamientos se hicieron leyendo el código, cada uno con sus citas a archivo:línea.

| Módulo | Tareas aproximadas | Con guía hoy | Recorrido hoy |
|---|---|---|---|
| Para empezar (ingreso, menú, ayuda, «Ver en») | 5 | 1 (Primeros pasos) | — |
| Ventas (Ventas, Cotizaciones, Devoluciones) | 15 | 3 | Nueva venta (de pantalla) |
| Clientes (Clientes, Créditos, Cobranza y mora, Documentación) | 14 | 0 | — |
| Cajas | 7 | 0 | — |
| Documentos | 4 | 0 | — |
| Inventario | 12 | 5 | Productos (de pantalla) |
| Proveedores y compras | 11 | 3 (más 2 ayudas viejas) | — |
| Reportes | 6 | 0 (1 ayuda vieja) | — |
| Mercado Libre | 8 | 0 | — |
| Dólar | 3 | 3 | Cotizaciones (de pantalla) |
| Configuración | 13 | 0 | — |
| Usuarios y Seguridad | 12 | 0 | — |
| Ayudas de todas las pantallas (notificaciones, notas, incidencias) | 4 | 0 | — |

Ya hay tres errores en las guías actuales. Se corrigen en la tanda del piloto:

| | Dónde | Dice | En la pantalla |
|---|---|---|---|
| E-1 | Recorrido de Nueva venta | «Guardar sin cobrar» | «Completar después» o «Guardar y continuar» |
| E-2 | Guía de confirmar y cobrar | «Dejá tildado «Facturar»» | La casilla es «Facturar ahora», y en Confirmar la venta hay botones, no una casilla |
| E-3 | Recorrido de Inventario | cada fila tiene «Editar» y «Más» | Falta «Ver» |

Por eso hacen falta las pruebas del punto 6 y la QA de cada guía contra su pantalla.

## 3. Alternativas evaluadas

| Tema | Opciones | Decisión y motivo |
|---|---|---|
| Formato del contenido | Markdown (con Markdig u otro lector), JSON o YAML, parciales Razor | **Parciales Razor, como hoy.** Markdown suma una dependencia y un segundo formato, y pierde tres cosas que las guías ya usan: texto que depende del permiso, enlaces a pantallas que se corrigen solos y los componentes visuales del centro (pasos, tarjetas, avisos). Las escribe la skill con una plantilla, así que no hace falta un formato más simple para escribirlas. |
| Carga | Todo dentro de la página o pedir el artículo al abrirlo | **Dentro de la página.** Una guía pesa entre 2 y 5 KB, y la pantalla con más tareas (Seguridad, 12) suma unos 30 KB sin comprimir. Así se ve al instante y no falla por la red. Se revisa si una pantalla pasa de unas 20 tareas. |
| Dónde vive | Sitio aparte, servicio contratado o dentro del ERP | **Dentro del ERP**, decidido el 2026-12-29 con la PR #474: una sola fuente, filtrada por permisos, sin internet y sin costo. |
| Recorridos | Driver.js (ya incluido, MIT), Shepherd.js, Intro.js o una herramienta contratada | **Driver.js.** La versión incluida ya trae lo necesario: pasos que avanzan cuando el usuario toca el elemento (`advanceOn`), espera de elementos que aparecen después (`waitForElement`), aviso de elemento faltante (`onElementMissing`) y pasos dentro de ventanas. Cambiar no aporta nada. |

## 4. Arquitectura

### Una tarea, una guía

Cada funcionalidad de la matriz es una guía del catálogo (`GuiaAyuda`):

- un parcial con el artículo;
- sus permisos (los de la acción en el servidor);
- sus pantallas;
- opcionalmente, su recorrido de tarea.

**El catálogo se divide por módulo:** `Helpers/Ayuda/Modulos/Ayuda<Modulo>.cs`, una clase estática por módulo con sus guías y recorridos, y `CatalogoAyuda` las junta. Con 110 guías, un solo archivo no se puede mantener.

Se usan clases separadas y no `partial`, por un motivo: en una clase `partial`, el orden en que se inicializan los campos estáticos de los distintos archivos no está definido.

### Recorrido de tarea

Se agrega un campo opcional a `PasoRecorrido` y se mantiene compatible con los recorridos actuales:

| Campo | Para qué |
|---|---|
| `Accion` | `Mirar` (por defecto: solo explica y se avanza con «Siguiente») · `Tocar` (se avanza cuando el usuario toca el elemento señalado) · `Completar` (el usuario escribe o elige en el elemento señalado; avanza con «Siguiente») |
| `Opcional` | Si el elemento no está (permiso o estado), el paso se saltea. Si no es opcional, el recorrido lo espera hasta 6 segundos (una ventana que llega del servidor); si no aparece, avisa y termina. |
| `Pantalla` | Pantalla del paso, para los recorridos que pasan de una página a otra. |

Reglas del motor (`wwwroot/js/erp-recorrido.js`), todas comprobadas por pruebas:

1. **Nunca se envía un formulario durante un recorrido.** Ya es así hoy y se mantiene. El último paso señala el botón de guardar y explica que el recorrido termina ahí; guarda el usuario cuando quiere. Ningún paso `Tocar` puede caer en un botón que guarda, confirma o borra.
2. **No escribe ni elige nada por el usuario.**
3. **Esc termina solo el recorrido.** La ventana que estaba abierta queda abierta, con lo escrito: las ventanas de Seguridad se cierran con Esc y se perdería lo cargado.
4. **Si falta un elemento**, un globo final dice «No encuentro «X» en esta pantalla. Puede que tu usuario no tenga permiso o que la pantalla haya cambiado.», con el enlace al artículo.
5. **Entre páginas:** el recorrido guarda en qué paso iba (`sessionStorage`, válido 10 minutos) y sigue cuando carga la pantalla siguiente. Si el usuario va a otro lado, no sigue.
6. **Siempre voluntario:** se abre con «Mostrame cómo hacerlo» o desde la guía, nunca solo. Avanza y retrocede con los botones o las flechas, y se sale con la X o con Esc.

**Anclas:**
- `data-ayuda-ancla="<modulo>-<elemento>"` en el elemento real, o un `#id` estable que ya existe.
- Nunca clases visuales ni posiciones.
- La prueba actual (`CadaAncla_TieneFormaPermitidaYExisteEnSusVistas`) exige que existan en las vistas del recorrido.

### Ayuda de cada pantalla

- **Más de cuatro tareas:** el diálogo «¿Cómo funciona?» muestra la lista **«¿Qué querés hacer?»**, con el título y una línea por tarea. Al elegir una, el artículo se abre en la misma ventana, con «‹ Todas las tareas» y el botón «Mostrame cómo hacerlo».
- **Cuatro tareas o menos:** sigue con pestañas, como hoy, para no cambiar las ventanas ya aceptadas. Pasan a la lista cuando su módulo se complete (Etapa 3).
- **Manual para imprimir, centro y buscador:** muestran las guías nuevas sin cambios.

### Plantilla del artículo

```
Para qué sirve (una línea, .lp-lead)
[Mostrame cómo hacerlo]             (solo si tiene recorrido)
Pasos (lista numerada, .lp-pasos; un paso, una acción; nombres exactos entre «» en <strong>)
Importante (.lp-aviso)              (solo si evita un error real: algo que no se deshace, dinero, permisos)
Si algo no sale (mensajes del sistema y qué hacer)   (solo si hay mensajes frecuentes)
```

Sin términos técnicos: se usa lo que dice la pantalla. Si la pantalla usa un término técnico (por ejemplo «RBAC»), la guía no lo repite y el caso se anota en `usabilidad.md`.

### Capturas

- Se generan con Playwright (`npm run ayuda:capturas`) sobre una base de prueba con datos inventados (`AyudaCapturasE2ESeeder`), en 1366 y 390 de ancho.
- Seguridad suma usuarios y roles de ejemplo.
- No se usan datos reales: el repositorio es público.

## 5. Mostrame cómo hacerlo (estrategia con Driver.js)

Ejemplo, «Crear un usuario»:

1. Señala «Nuevo usuario» con el texto «Tocá «Nuevo usuario»». El recorrido espera el toque.
2. Espera a que se abra la ventana.
3. Señala «Usuario» y «Email» («Escribí…»). El usuario escribe y toca «Siguiente».
4. Señala «Contraseña», con los requisitos.
5. Señala «Roles»: «Elegí al menos uno».
6. Señala «Guardar Usuario»: «Cuando esté todo, tocá «Guardar Usuario». El recorrido termina acá.»

No hay recorrido cuando no aporta. Cada caso tiene su motivo en la matriz:

- **Lo que no se deshace** (eliminar un rol, cancelar una venta, cerrar la caja, copiar permisos encima de otros): solo el artículo, con un aviso claro. El recorrido nunca acompaña hasta confirmarlo.
- **Tareas de uno o dos pasos evidentes**, como confirmar un email.
- **Pantallas de consulta**, como Auditoría y los reportes: alcanza con el artículo o con el recorrido de la pantalla.

## 6. Mantenimiento

**Pruebas que fallan si la guía queda vieja** (en el CI, en cada PR):
- `AyudaCatalogoTests`, que ya existe: anclas, permisos, pantallas y parciales.
- **`AyudaRotulosTests`** (nueva): cada nombre entre «» dentro de `<strong>` en una guía tiene que existir en las vistas, los scripts o los helpers de texto del ERP, fuera de `Views/Ayuda`. Detecta el botón o el campo que se renombró o se sacó. No detecta un nombre que sigue existiendo en otra pantalla pero está mal usado (como E-2, porque «Facturar» existe en otro lado): eso lo cubren la QA de cada guía contra su pantalla y la revisión. Los nombres que se arman con datos van en una lista corta de excepciones, cada una con su motivo. Exige además que un paso «tocar» nunca caiga en un botón que envía.
- **Pruebas del motor en el harness `e2e-js`:** tocar para avanzar, esperar la ventana, Esc no cierra la ventana, elemento faltante, envío bloqueado y continuación en otra página.

**Skill `/manual-usuario`:**

| Uso | Qué hace |
|---|---|
| `/manual-usuario <módulo>` | Releva las pantallas, permisos y tareas del módulo y actualiza `cobertura.md`. Después escribe los artículos con la plantilla, agrega las anclas y los recorridos, genera las capturas y corre las pruebas y la QA en 390 y 1366. |
| `/manual-usuario actualizar [módulo]` | Después de un cambio de pantalla: corre las pruebas, lista los nombres y las anclas que ya no existen, corrige solo esos pasos y regenera las capturas. Un artículo se reescribe solo si cambió el flujo de la tarea. |
| `/manual-usuario auditar` | Compara la matriz con el catálogo (tareas sin artículo, guías fuera de la matriz y capturas más viejas que su pantalla) y deja el informe en la bitácora. |

**Integración con las instrucciones:**
- en `AGENTS.md`: «quien cambia textos, botones o anclas de una pantalla con guía adapta la guía en la misma PR»;
- en `CLAUDE.md`: la skill en la lista;
- la sincronización de Codex (`node scripts/agentes/sincronizar-codex.mjs`).

**Decisión del propietario del 2026-12-29:** las guías se hacen ya en todos los módulos, también en los que todavía no se rediseñaron. Si después se rediseñan, se adaptan con `actualizar`.

## 7. Riesgos

| Riesgo | Cómo se cubre |
|---|---|
| Esc o el foco de las ventanas de Seguridad (no son `<dialog>`) cierran la ventana o se roban el foco del globo | El recorrido toma Esc antes que la ventana, y el foco de la ventana se suspende mientras se usa el globo. Hay prueba de las dos cosas. |
| Ventanas nativas (`<dialog>`, capa superior) tapan el globo | Driver.js dibuja el globo dentro de la ventana abierta. Se prueba en las ventanas de cada módulo al llegar a él. |
| Recorridos entre páginas que quedan a medias | Vencen a los 10 minutos y no siguen si la pantalla no es la esperada. |
| Guías de módulos sin rediseñar que quedan viejas | Lo detecta `AyudaRotulosTests` y se corrige con `/manual-usuario actualizar`. Las capturas se regeneran con un comando. |
| Volumen (unas 110 guías) | Artículos cortos con plantilla, prioridad a lo diario y el catálogo dividido por módulo. |
| Tapar con el manual una pantalla confusa | El problema se anota en `usabilidad.md` y se informa; la guía describe la pantalla tal como es, sin inventar. |
| Datos reales en capturas o ejemplos | Solo la base de prueba con datos inventados. |

## 8. Piloto (Etapa 2): Usuarios y Seguridad

| Tarea | Artículo | Recorrido |
|---|---|---|
| Crear un usuario | Sí | Sí |
| Editar un usuario (datos, roles, sucursal) | Sí | Sí, de dos páginas |
| Bloquear y desbloquear | Sí | Sí |
| Resetear la contraseña | Sí | Sí |
| Dar de baja y reactivar | Sí | No: baja |
| Confirmar el email | Sí | No: un paso |
| Acciones con varios usuarios marcados | Sí | No: afecta a muchos de una vez |
| Crear, editar o duplicar un rol | Sí | Sí |
| Activar, desactivar o eliminar un rol | Sí | No: eliminar no se deshace |
| Asignar permisos a un rol | Sí | Sí |
| Copiar y comparar permisos | Sí | No: copiar reemplaza todo |
| Ver la auditoría | Sí | No: consulta |

Se incluye además:
- lista «¿Qué querés hacer?» en la ayuda de Seguridad;
- motor de recorridos de tarea;
- anclas en las vistas de Seguridad;
- arreglo de Esc y del foco;
- capturas;
- pruebas (C# y harness);
- skill `/manual-usuario`;
- corrección de E-1, E-2 y E-3;
- QA en 390 y 1366 sobre una instancia propia con datos inventados.

El 2026-12-29 el propietario pidió no esperar sus aprobaciones («Dejá de pedirme permisos y empezá a autoaceptar las tareas»): esta propuesta queda aceptada por esa instrucción. El piloto se integra con la autonomía de `AGENTS.md` (PR, CI y fusión normal), y después sigue la Etapa 3.

## 9. Problemas de usabilidad

Están en [`usabilidad.md`](usabilidad.md) y no se corrigen dentro de este requerimiento. Los que más afectan al piloto:

- «Desactivar» y «Eliminar» hacen la misma baja, una sin confirmación y otra con motivo. La guía explica las dos tal como son.
- El enlace «Seguridad» aparece sin el permiso de ver y la pantalla rechaza la entrada.
- El botón de la fila dice «Contraseña» y la edición dice «Resetear contraseña».
- La pantalla muestra términos técnicos: «RBAC», «Username» y las claves de permisos.
