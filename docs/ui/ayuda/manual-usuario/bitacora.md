# Manual de usuario: bitácora

Qué se hizo en la ayuda del ERP, en orden de fecha, con su evidencia. Matriz: [`cobertura.md`](cobertura.md). Problemas de la interfaz: [`usabilidad.md`](usabilidad.md). Plan: `propuesta.md`.

**Última actualización:** 2027-01-01.

## Checklist del requerimiento

**Etapa 1: investigación y propuesta**
- [x] Relevamiento 1: Usuarios y Seguridad, Ingreso y Configuración
- [x] Relevamiento 2: Ventas, Clientes, Cajas y Documentos
- [x] Relevamiento 3: Inventario, Proveedores, Reportes, Mercado Libre y elementos de todas las pantallas
- [x] Matriz de cobertura (`cobertura.md`): primera versión, 152 tareas en 14 secciones
- [x] Problemas de usabilidad (`usabilidad.md`): 46 problemas y 3 errores de la ayuda, con archivo:línea comprobado
- [x] Propuesta escrita (`propuesta.md`, commit 45c58a18 en `task/manual-usuario`)
- [x] Propuesta aceptada: el 2026-12-29 el propietario pidió «Dejá de pedirme permisos y empezá a autoaceptar las tareas»; Claude acepta las etapas y sigue

**Etapa 2: piloto de Usuarios y Seguridad**
- [x] Motor de «Mostrame cómo hacerlo» (`wwwroot/js/erp-recorrido.js`)
- [x] Lista «¿Qué querés hacer?» (`Views/Ayuda/_DialogoGuias.cshtml`, con más de cuatro guías)
- [x] Anclas `data-ayuda-ancla` en 8 vistas de Seguridad (U-44, corregido)
- [x] Esc y foco dentro de las ventanas de Seguridad (`wwwroot/js/seguridad-module.js`)
- [x] 12 artículos (`Helpers/Ayuda/Modulos/AyudaSeguridad.cs` y `Views/Ayuda/Guias/Seguridad/`); 2 quedan parciales (ver `cobertura.md`)
- [x] 6 recorridos de tarea
- [x] Capturas: `seguridad/crear-usuario/listado` y `seguridad/crear-rol/listado`, a 1366 y 390
- [x] Pruebas: 53 de 53 en .NET y el harness `e2e-js` completo, 609 de 609 (`ayuda-recorrido-tarea`, 11 pruebas); `css:check` OK. `AyudaRotulosTests` no detecta un nombre que existe pero está mal usado (ver la entrada del piloto)
- [x] Corregir E-1, E-2 y E-3, y E-4, que salió en la QA
- [x] Skill `/manual-usuario` e integración en `AGENTS.md` y `CLAUDE.md` (commit 45c58a18)
- [x] QA en 390, 768, 1366 y 1920, también la guía de baja. Sin verificar: lector de pantalla real
- [x] Push, PR y CI del piloto: PR #475, 18 de 18 checks sobre 4c6cec01, fusionada en `main` (1c2ec000) el 2026-12-29; instancia de pruebas pasada a `main`
- [ ] Evaluación del propietario

**Etapa 3: resto de los módulos** (orden de `cobertura.md`; Usuarios y Seguridad es la Etapa 2)
- [x] Para empezar (tanda 3, `task/manual-tanda5`: recorrido del menú y del encabezado, y la guía común de planillas)
- [x] Inicio y elementos de todas las pantallas (tanda 1, `task/manual-tanda3`; queda propuesto el recorrido de «Avisar un problema»)
- [x] Ventas (tanda 2, `task/manual-tanda4`; quedan propuestos los recorridos del crédito personal y de la devolución)
- [x] Clientes (tanda 2; el alta y la modificación, en la tanda 3; queda propuesto el de los datos del contrato; se rehace o adapta cuando se aplique su rediseño)
- [x] Cajas (tanda 1)
- [x] Documentos (tanda 1; queda propuesto el recorrido de imprimir y firmar)
- [x] Inventario (tanda 3; quedan propuestos modificar un producto, aumentar precios y agregar unidades)
- [x] Proveedores (tanda 3; quedan propuestos el del comprobante y el del anticipo)
- [x] Reportes (tanda 2; sin recorridos: son consultas)
- [x] Mercado Libre (tanda 2; queda propuesto el del borrador)
- [x] Dólar (Moneda) (tanda 3; sin recorridos de tarea: lo que cambia todos los precios juntos no se recorre)
- [x] Configuración (tanda 2; quedan propuestos los de medios de pago, crédito personal y documentos)
- [x] Ingreso y Mi perfil (tanda 2; sin recorridos)

**Etapa 4: auditoría final**
- [ ] Matriz final verificada y justificación de cada función sin recorrido

**Aparte**
- [x] PR #474: CI en verde (18 de 18 checks sobre 50c71015)
- [x] PR #474 fusionada en `main` (34b8ec07), con la autorización del propietario; instancia de pruebas pasada a `main`

## 2026-12-20 — Prototipo del centro de ayuda: Ventas y Moneda

- **Qué se hizo.**
  - Centro de ayuda `/Ayuda`, con buscador y panel general; botón «¿Cómo funciona?» siempre visible con sesión.
  - Seis guías: hacer-una-venta, confirmar-cobrar-facturar y cotizacion-a-venta (Ventas); tres-monedas, actualizar-cotizacion y automatica-y-vuelto (Moneda).
  - Dos recorridos de pantalla: `venta-asistente` y `moneda-cotizaciones`, con Driver.js 1.14.0 copiado en `wwwroot/lib/driver.js`.
  - Guías filtradas por permiso: `AyudaController` da 404 si no se puede ver la guía.
  - Capturas reales versionadas en `wwwroot/ayuda/capturas` (`npm run ayuda:capturas` y workflow manual «Capturas del centro de ayuda»).
- **Evidencia.** PR #429 (merge c32e4432); commits 6edb0b30, 6a778b7f y d63b3949. `AyudaCatalogoTests`, harness `ayuda-buscador-recorrido` y `encabezado-titulo-ayuda`; QA en Chromium a 390, 768, 1366 y 1920; revisión de Codex con tres P2 corregidos. El workflow de capturas corrió en `main` el 2026-12-21 (ejecución 50705678957 sobre c32e4432).
- **Decisiones.** D1 botón siempre visible; D2 Driver.js dentro del repo; D3 capturas versionadas; D4 entorno de práctica fuera del prototipo. Starlight, descartado. Los recorridos solo resaltan: no completan ni envían. Cada guía se escribe después de aceptado el rediseño de su módulo (regla reemplazada el 2026-12-29).
- **Pendiente.** Pasar al catálogo las cuatro ayudas viejas (Cuentas por pagar, Listas de precios, Tesorería, Valoración de stock); sumar módulos; lector de pantalla real; aceptación visual.

## 2026-12-21 — La ayuda sigue los rediseños de Ventas y del Dólar

- **Qué se hizo.** La guía de Ventas dice dónde se elige la moneda de la venta. El Dólar pasa a cuatro vistas (Dólar de hoy, Ajustes, Precios en dólares, Historial), con su ayuda por vista.
- **Evidencia.** 0469658e (PR #431, merge 85789917); 27136aff y 60e7b359 (PR #432, merge 15012f6a).
- **Pendiente.** La QA de los recorridos del 2026-12-20 es anterior a estos rediseños: los textos de Ventas y Dólar no se volvieron a contrastar con la pantalla (E-1 y E-2 lo confirman).

## 2026-12-23 — AYUDA-01

- **Qué se hizo.** Las guías de Ventas explican cómo se resuelve la diferencia de un cambio y el vencimiento de las ventas a crédito sin confirmar.
- **Evidencia.** 4e27ee16 (PR #433, merge 03328098).

## 2026-12-24 — Actualización automática del dólar

- **Qué se hizo.** La actualización automática queda siempre activa; la guía se ajustó.
- **Evidencia.** 67929c50 (PR #440, merge b5cf5e5c).

## 2026-12-25 — Proveedores y compras

- **Qué se hizo.** Módulo de ayuda «Proveedores y compras» con tres guías: cargar-un-proveedor, orden-de-compra y recibir-mercaderia. «¿Cómo funciona?» propio en Proveedores (`_AyudaProveedores`) y en Órdenes de compra (`_AyudaOrdenCompra`). Cuentas por pagar y Tesorería conservan su ayuda vieja. Es el lote L7 del rediseño legible de Proveedores (lotes L2 a L7).
- **Evidencia.** Commit 2150d251 (T9-L7); PR #445, rama `task/cierre-t9` (merge 8851297e). Validación de la tanda: 781 pruebas .NET focalizadas (709 superadas y 71 omitidas de SQL Server) y 85 del harness; QA de la ayuda sin desborde ni errores de consola.
- **Decisiones.** D1 a D11 de Q-41 (`docs/cierre-final/decisiones-cierre-integral.md`), en su opción recomendada.
- **Pendiente.** Capturas (hechas el 2026-12-29); lector de pantalla real.

## 2026-12-28 — Inventario

- **Qué se hizo.** Cinco guías: buscar-un-producto, cargar-un-producto, ajustar-stock, alertas-de-stock y aumentar-precios. «¿Cómo funciona Inventario?» en todas las pestañas de `/Catalogo`. Recorrido de pantalla `inventario-productos`, de 10 pasos. Sinónimos «artículo» y «existencias» en el buscador.
- **Evidencia.** PR #465, rama `task/ayuda-inventario` (merge 297632f9); commits c287047e, 09076023 y ddb3a4a1. `AyudaCatalogoTests`, `AyudaModulosEjemplosTests`, `NavegacionModulosTests` y `CatalogoTabsHttpSmokeTests`: 86 de 86. Harness: 11 de 11. axe sin violaciones a 390, 768, 1366 y 1920. Textos contrastados con la previsualización: el ajuste «Conté el stock», la alerta que genera, «Generar alertas ahora» y el panel «Producto».
- **Decisiones.** Se escribieron después de que el propietario aceptó Inventario, como pedía la regla del 2026-12-20.
- **Pendiente.** Aceptación del propietario; lector de pantalla real; capturas (hechas el 2026-12-29). E-3, encontrado después.

## 2026-12-29 — Formato de la guía (PR #474)

- **Pedido del propietario.** Decidir el formato más completo y moderno para la guía de usuario.
- **Decisión.** La guía queda dentro del ERP, con una sola fuente: los parciales de `Views/Ayuda/Guias/`.
- **Qué se sumó.**
  - Manual para imprimir o guardar en PDF (`/Ayuda/Manual`), con `?modulo=` y `?rol=`.
  - «Imprimir esta guía» en cada guía.
  - «Primeros pasos», en el módulo general «Para empezar», sin permisos.
  - Letra de lectura de 16 px en guías, diálogos y recorridos.
  - Capturas en 5 guías: cargar-un-proveedor, orden-de-compra, buscar-un-producto, ajustar-stock y alertas-de-stock. Las 14 capturas se regeneraron juntas.
- **Qué se corrigió.**
  - El desplazamiento de la raíz por los `caption.sr-only` de las tablas (`.lp-contenido` pasa a `position: relative`).
  - Los cortes al imprimir.
  - «Mostrar», que bajaba de línea en el filtro del manual.
- **Evidencia.** Rama `task/ayuda-formato`, commits 3d4cab88, 20f99dcf, 2a669787 y 50c71015; PR #474. `AyudaCatalogoTests`, `AyudaModulosEjemplosTests`, `AyudaManualHttpTests` (nueva) y el harness `e2e-js` completo (598). QA a 390, 768, 1366 y 1920; PDF del manual completo (24 hojas) y de una guía suelta, con Playwright. CI: 18 de 18 checks en verde sobre 50c71015.
- **Fusión.** El propietario la autorizó con «Ok» a las 21:30, después de ver el checklist. La fusionó el coordinador: merge 34b8ec07 en `main` (2026-12-29 21:30, hora argentina; `gh pr view 474`).
- **Cierre de la tanda.** La instancia de pruebas pasó a `main`: ERP con PID 972, «0 0» y «pruebas al día». Se retiraron el worktree de la tanda, su QA, la rama y la base `TheBury_ayudaformato_Preview`.
- **Observado, fuera de alcance.** A 390, el título del encabezado se parte dentro de la palabra; a 1366, la tabla de Alertas recorta «Más».
- **Pendiente.** Aceptación del propietario; lector de pantalla real.

## 2026-12-29 — Requerimiento «Manual de usuario y ayuda interactiva»

- **Etapas.**
  1. Investigación y propuesta.
  2. Piloto en Administración de usuarios (Seguridad).
  3. Resto de los módulos.
  4. Auditoría final con la matriz de cobertura.
- **Restricciones.** No se cambian reglas de negocio, permisos ni procesos financieros. La restricción original, «sin push, PR, merge ni despliegues sin autorización», quedó reemplazada el mismo día por la autonomía de `AGENTS.md` («Autonomía y autorizaciones»), por decisión del propietario.
- **Qué se hizo.**
  - Relevamientos 1, 2 y 3, por lectura del código de `task/ayuda-formato` (base 575f36bb), con citas a archivo:línea.
  - Propuesta de la Etapa 1: `docs/ui/ayuda/manual-usuario/propuesta.md` (rama `task/manual-usuario`, sin commit).
  - Este registro (rama `task/manual-registro`, sin commit): `cobertura.md`, con 152 tareas; `usabilidad.md`, con 46 problemas y 3 errores de la ayuda; y esta bitácora.
- **Evidencia.** Cada archivo:línea de los relevamientos se comprobó en el código. Lo que no coincidía se corrigió en `usabilidad.md`: U-14, U-15, U-21, U-39 y E-3.
- **Decisiones del propietario.**
  - Es una guía interactiva. «Mostrame cómo hacerlo» acompaña sobre la pantalla real: el usuario toca los botones reales; nunca completa ni guarda por él; no confirma acciones irreversibles.
  - Abarca todos los módulos.
  - «Hacé las guías igual»: también los módulos sin rediseñar. Si después se rediseñan, las guías se adaptan con la skill `/manual-usuario` y solo se reescribe la tarea cuyo flujo cambió. Reemplaza la regla del 2026-12-20, que pedía esperar el rediseño.
  - Pidió este registro, para tener asentado todo lo que se hizo.
  - Pidió el checklist del requerimiento, al principio de esta bitácora.
  - «Dejá de pedirme permisos y empezá a autoaceptar las tareas»: rige la autonomía de `AGENTS.md`. Claude acepta las etapas y sigue; con esa instrucción, la propuesta de la Etapa 1 queda aceptada.
- **Pendientes de decisión.** Ninguno por ahora.

## 2026-12-29 — Piloto de Usuarios y Seguridad: primer avance

- **Qué se hizo.**
  - Motor de «Mostrame cómo hacerlo», en `wwwroot/js/erp-recorrido.js`.
  - Lista «¿Qué querés hacer?»: `Views/Ayuda/_DialogoGuias.cshtml` la muestra cuando el diálogo tiene más de cuatro guías.
  - Esc y foco dentro de las ventanas de Seguridad, en `wwwroot/js/seguridad-module.js`.
  - Prueba nueva `AyudaRotulosTests` y harness del motor.
- **Evidencia.** Rama `task/manual-usuario`, sin commit. Los archivos `e2e-js/ayuda-recorrido-tarea.spec.js` y `TheBuryProyect.Tests/Unit/AyudaRotulosTests.cs` existen en el worktree. Resultados que informó el coordinador:
  - harness: `ayuda-recorrido-tarea.spec.js` (7 pruebas) y `ayuda-buscador-recorrido` (8), 15 de 15;
  - .NET: `AyudaRotulosTests` con las guías actuales, junto con `AyudaCatalogoTests`, `AyudaManualHttpTests` y `AyudaModulosEjemplosTests`, 49 de 49.
- **Limitación de `AyudaRotulosTests`.** Detecta un nombre entre «» que ya no existe en ninguna pantalla, pero no uno que existe y está mal usado. Por eso no detecta E-2: «Facturar» existe en otra pantalla. Los errores de ese tipo siguen dependiendo de la QA contra la pantalla real.
- **Pendiente.** Anclas en las vistas de Seguridad; los 12 artículos (los escribe otro agente); los 6 recorridos de tarea; capturas; skill `/manual-usuario`; corrección de E-1, E-2 y E-3 (en curso); QA en 390 y 1366; evaluación del propietario.

## 2026-12-29 — Piloto de Usuarios y Seguridad: guías, recorridos y QA

- **Qué se hizo.**
  - Catálogo de Seguridad en `Helpers/Ayuda/Modulos/AyudaSeguridad.cs`: módulo «Usuarios y permisos», con 12 guías (`Views/Ayuda/Guias/Seguridad/`) y 6 recorridos de tarea:
    - `seguridad-crear-usuario`;
    - `seguridad-editar-usuario`, en dos páginas: `Seguridad/Index` → `EditUsuario`;
    - `seguridad-bloquear-usuario`;
    - `seguridad-resetear-contrasena`;
    - `seguridad-crear-rol`;
    - `seguridad-permisos-rol`, en dos pestañas: «Roles» → «Permisos de Rol».
  - Diálogo `Views/Seguridad/_AyudaSeguridad.cshtml`, en modo lista «¿Qué querés hacer?», con los grupos «Usuarios» y «Roles y permisos».
  - Anclas `data-ayuda-ancla` en 8 vistas: `Views/Shared/_SeguridadUsuariosTab.cshtml`, `_SeguridadRolesTab.cshtml` y `_SeguridadPermisosRolTab.cshtml`; `Views/Seguridad/EditUsuario_tw.cshtml` y `_CreateRoleModal_tw.cshtml`; `Views/Usuarios/_CreateModal_tw.cshtml`, `_BloquearUsuarioModal_tw.cshtml` y `_CambiarPasswordModal_tw.cshtml`. Cierra U-44.
  - Motor (`wwwroot/js/erp-recorrido.js`):
    - los pasos «tocá» no muestran «Siguiente»; antes aparecía apagado y se veía activo;
    - Esc cierra el recorrido también con el cursor en un campo, y la ventana queda abierta con lo escrito;
    - los pasos de fila señalan la primera fila visible, y los recorridos de fila empiezan por el buscador.
  - Errores de la ayuda: E-1, E-2 y E-3, corregidos. E-4, nuevo, salió en la QA y quedó corregido: el escudo de la fila de un rol se citaba «Permisos», pero en computadora se llama «Configurar permisos» (`title`); «Permisos» es la etiqueta del celular (`Views/Shared/_SeguridadRolesTab.cshtml:181-183`). Se corrigió en `AyudaSeguridad.cs`, `_PermisosRol` y `_CrearRol`.
  - Capturas `seguridad/crear-usuario/listado` y `seguridad/crear-rol/listado`, a 1366 y 390. `data-ayuda-volatil` tapa el «Último acceso» (`Views/Shared/_SeguridadUsuariosTab.cshtml:283,349`).
  - Skill `/manual-usuario` (`.claude/skills/manual-usuario/SKILL.md` y su registro en `.agents/skills/`), con el paso 8 del trabajo UI/UX en `AGENTS.md` y la entrada en `CLAUDE.md`.
- **Evidencia.** Rama `task/manual-usuario`, commits locales 45c58a18, 694bd519 y 95bb2e95, sin push. Comprobado en el código: el catálogo, el diálogo, las anclas de las 8 vistas, las correcciones de E-1 a E-4 y los archivos de las capturas. Al registrar esto, los PNG de las capturas y `wwwroot/ayuda/capturas/manifest.json` estaban en el worktree, sin commit. Resultados que informó el coordinador:
  - .NET: `AyudaRotulosTests`, `AyudaCatalogoTests`, `AyudaManualHttpTests`, `AyudaModulosEjemplosTests` y `ConfiguracionCodexSincronizadaTests`, 53 de 53;
  - harness `e2e-js` completo: 608 de 608 y `verificar-harness` OK, con 10 pruebas en `ayuda-recorrido-tarea`;
  - `css:check` OK.
- **QA en navegador.** Instancia sintética `:5356`, a 390, 768, 1366 y 1920 px:
  - los 6 recorridos de punta a punta, incluidos el de dos páginas y el de pestañas, más el arranque desde la pestaña «Permisos de Rol»;
  - Esc en las ventanas propias, clic fuera del globo y Enter en un campo: no se envía nada;
  - la lista y los artículos, contra la pantalla.
  - No se guardó nada: siguen 8 usuarios activos y 8 roles.
- **Guía de baja.** Verificada con `usuarios.delete` dado al Administrador solo en la base sintética y sacado después: «Eliminar» hasta antes de confirmar; «Desactivar», «Mostrar inactivos» y «Reactivar» con un usuario de prueba.
- **Revisión del coordinador antes del push.** Un paso guardado de una tarea que llegaba a una pantalla sin ese recorrido abría solo el recorrido de esa pantalla: corregido, con su prueba en `ayuda-recorrido-tarea.spec.js` (11 pruebas).
- **Artículos completados.** `seguridad-confirmar-email` nombra «Permisos efectivos» del detalle y `seguridad-permisos-rol`, el camino desde el detalle del rol.
- **Sin verificar.** El lector de pantalla real.
- **Usabilidad nueva.** U-47: a 390 px, el título de la barra superior se corta en mitad de una palabra; la ayuda no lo puede compensar. U-48: el escudo de la fila de un rol tiene dos nombres, como U-37; la guía nombra los dos.
- **Pendiente.**
  - Push, PR y CI del piloto.
  - Lector de pantalla real.
  - Evaluación del propietario.

## 2026-12-29 — Etapa 3, tanda 1: Cajas, Documentos y el Inicio

- **Qué se hizo.** Rama `task/manual-tanda3`, desde el piloto.
  - Cajas (`Helpers/Ayuda/Modulos/AyudaCaja.cs`): 8 guías (`Views/Ayuda/Guias/Caja/`) y 4 recorridos de tarea: `caja-abrir`, `caja-registrar-movimiento`, `caja-seguir-turno` y `caja-cerrar`. Todos empiezan en `Caja/Index`, porque las otras páginas necesitan saber de qué caja o turno se trata. El del cierre acompaña hasta «Cerrar caja» y no lo toca. Diálogo `Views/Caja/_AyudaCaja.cshtml`, en lista, en las 8 páginas de Caja.
  - Documentos (`AyudaDocumentos.cs`): 3 guías y el diálogo de `Documento/Index`. Sin recorrido: imprimir y firmar empieza en una operación concreta.
  - Inicio, avisos y reportes (`AyudaTablero.cs`): 7 guías; el recorrido de pantalla `inicio-panel` y el de tarea `tickets-resolver`, que termina antes de «Confirmar cambio». Notas rápidas va en «Para empezar»: no pide permisos. Diálogo `Views/Ticket/_AyudaTickets.cshtml` en `Ticket/Index` y `Details`.
  - Anclas `data-ayuda-ancla` en 10 vistas de Caja, `Dashboard/Index` y `Ticket/Index_tw`; ningún cambio visual.
  - `ticket-module.js`: Esc durante un recorrido no cierra la ventana de cambio de estado, como en Seguridad.
  - E-5: la guía de las monedas describía el selector «Ver en», retirado por la PR #473. Corregida: «Las monedas de una operación».
  - Motor (`erp-recorrido.js`), por la QA:
    - desde la ayuda, un recorrido empieza más adelante solo si el usuario ya está en esa pestaña. En «Todos», «Marcar resuelto» también se ve y salteaba la presentación y «En curso»;
    - «N de M» cuenta solo los pasos obligatorios: un paso opcional que falta ya no deja «2 de 7» → «4 de 7».
- **Redactores.** Dos agentes escribieron los artículos de Cajas y Documentos y los del Inicio. Sus fichas y sus notas de usabilidad están en `etapa3-cajas-documentos-guias.md`, `etapa3-cajas-documentos-notas.md`, `etapa3-comunes-guias.md` y `etapa3-comunes-notas.md`. Una corrección a su relevamiento: `documentos.regeneratesigned` sí se controla en la vista (`Views/Shared/Components/DocumentosOperacion/Default.cshtml:87-90`).
- **QA en navegador.** Instancia sintética `:5358` (la `:5357` la usa Windows):
  - los 6 recorridos de punta a punta a 1366, sin guardar ni confirmar nada. Para probar se crearon una caja («QA-AYUDA», para la apertura) y un ticket, que se pasó a «En curso»;
  - a 390, los pasos que se tocan en Cajas y Tickets, y los diálogos de Cajas y Documentos, sin desborde;
  - a 320×256, el globo no tapa el botón que hay que tocar;
  - Esc con el cursor en la descripción del ticket: termina el recorrido y la ventana queda con lo escrito;
  - consola sin errores ni bloqueos de la política de seguridad.
- **Pruebas.** `AyudaRotulosTests`, `AyudaCatalogoTests`, `AyudaManualHttpTests` y `AyudaModulosEjemplosTests`, 54 de 54. `ayuda-recorrido-tarea` y `ayuda-buscador-recorrido`, 21 de 21; la prueba nueva de la pestaña falla con el motor anterior.
- **Sin verificar.** Un turno vencido (la base sintética no tiene ninguno), los artículos de Documentos contra una operación con documentos, y el lector de pantalla real.
- **Usabilidad nueva.** A 320×256, la X de la ventana «Cambio de estado» de un ticket queda fuera de la pantalla y solo se cierra con Esc (en `etapa3-comunes-notas.md`).

## 2026-12-30 — Etapa 3, tanda 2: Ventas, Clientes, Reportes, Mercado Libre, Configuración e Ingreso

- **Qué se hizo.** Rama `task/manual-tanda4`, desde `main` (c75b150b), con cuatro ejecutores en paralelo, cada uno en su worktree, y la integración del coordinador.
  - Ventas (`AyudaVentas.cs`, fuera de `CatalogoAyuda.cs`): 20 guías y 3 recorridos de tarea: `venta-asistente` (era de pantalla), `venta-completar` (`Venta/Index` → la venta → «Completar venta» → los cuatro pasos) y `cotizacion-guardar`. Diálogos `_AyudaVenta` (11 guías en 3 grupos), `_AyudaCotizacion` y `_AyudaDevolucion`.
  - Clientes (`AyudaClientes.cs`): 18 guías y 3 recorridos: `clientes-pagar-cuota`, `clientes-mora-promesa` y `clientes-documentos-subir`. Diálogo `Views/Cliente/_AyudaClientes.cshtml` en 21 vistas.
  - Reportes (`AyudaReportes.cs`): 5 guías, sin recorridos. Valoración de stock conserva su ayuda vieja, porque su simulador usa la regla real.
  - Mercado Libre (`AyudaMercadoLibre.cs`): 8 guías y 3 recorridos: `mercadolibre-sincronizar`, `mercadolibre-orden-a-venta` y `mercadolibre-simular-aumento`.
  - Configuración (`AyudaConfiguracion.cs`): 11 guías y 2 recorridos, `configuracion-mora` y `configuracion-contrato-credito`. Ingreso y Mi perfil (`AyudaCuenta.cs`): 3 guías.
  - Anclas `data-ayuda-ancla` en las vistas de cada módulo; ningún cambio visual.
- **Correcciones de la QA.**
  - Motor (`erp-recorrido.js`): los listados arman sus enlaces copiando la dirección, así que copiaban `?recorrido=`. Tocar «Por confirmar» volvía a empezar el recorrido, y después de terminarlo cualquier filtro lo abría solo. Al llegar con `?recorrido=`, el motor ahora lo quita también de esos enlaces.
  - «Completar una venta»: el primer paso señala el enlace «Por confirmar» (`venta-por-confirmar`) y no toda la barra. El enlace se arma en su propia rama, porque Razor escribe los atributos `data-*` aunque el valor sea `null` o `false`.
  - «Pagar una cuota»: paso nuevo para abrir el crédito. El enlace «Ver detalle del crédito» está en un `<template>` y aparece recién al desplegarlo. Monto y medio de pago quedan en un solo paso, para seguir en siete.
  - `documento-index.js`: durante un recorrido, Esc cierra el recorrido y deja abierta la ventana «Subir documento», como en Tickets y Seguridad. Antes cerraba la ventana y el recorrido seguía.
- **QA en navegador.** Instancia sintética `:5358`, con datos de prueba:
  - los 11 recorridos a 1366, y 10 también a 390 («Plantillas de contrato» solo a 1366), sin guardar ni confirmar nada. Ningún globo tapa lo que señala;
  - para probar se creó una venta con «Completar después». Además se le dio un rato a Administrador `configuracion.update`, que después se quitó, para ver las guías de Configuración y su recorrido;
  - las 57 páginas de guía de la tanda abren (las 10 de Configuración, con ese permiso), y los diálogos de cada módulo abren a 390 sin desborde;
  - dentro de la ventana «Subir documento», el globo se ve a 1366 y a 390: Driver.js 1.14 lo pone sobre los `<dialog>` abiertos. Por eso la duda de la tarea de Configuración sobre los recorridos de medios de pago y crédito personal no se sostiene. Siguen propuestos, para una tanda próxima;
  - consola sin errores; solo los reintentos de conexión de las notificaciones mientras se reiniciaba la instancia.
- **Pruebas.** Las cuatro clases de Ayuda y las de cada vista tocada, filtradas por nombre (las del cierre: 180 y 89, sin fallas); `Arquitectura|Contract|Convencion`; un filtro amplio de los seis módulos, 8298 correctas y 0 fallas; el harness `e2e-js` completo, 611 de 611.
- **Sin verificar.** «Registrar una promesa de pago», a partir de «Abrí la ficha»: la base de prueba no tiene clientes en mora. «Convertir una orden en venta», a partir de «Abrí la orden»: no tiene órdenes de Mercado Libre. Hasta ahí, los dos avisan que no encuentran el elemento y terminan bien. Tampoco el lector de pantalla real.
- **Usabilidad nueva.** En las notas de cada tarea (`etapa3-ventas-notas.md`, `etapa3-clientes-notas.md`, `etapa3-config-notas.md` y `etapa3-reportes-ml-notas.md`) y enlazadas desde `usabilidad.md`.

## 2026-12-30 — Etapa 3, tanda 3: Inventario, Proveedores y compras, Dólar y «Para empezar»

- **Qué se hizo.** Rama `task/manual-tanda5`, desde `main` (c64771aa), con tres ejecutores en paralelo, cada uno en su worktree, y la integración del coordinador.
  - Inventario (`AyudaInventario.cs`, fuera de `CatalogoAyuda.cs`): 13 guías, ocho nuevas, y 4 recorridos de tarea nuevos: `inventario-cargar-producto`, `inventario-ajustar-stock`, `inventario-crear-lista` y `inventario-simular-lote`. Cada uno termina en el botón de guardar, sin tocarlo. El diálogo «¿Cómo funciona Inventario?» pasa a la lista agrupada y se suma a Cambios por lotes, la ficha y las unidades de un producto.
  - Proveedores y compras (`AyudaProveedores.cs`): 10 guías, siete nuevas, y 4 recorridos de tarea: `orden-de-compra`, `recibir-mercaderia` y `proveedores-registrar-pago`, más `proveedores-cargar`, del coordinador. Las ayudas viejas de Cuentas por pagar y Tesorería pasan al diálogo de guías y conservan sus ids.
  - Dólar (`AyudaMoneda.cs`): 6 guías, tres nuevas; el recorrido de pantalla `moneda-cotizaciones`, sin cambios.
  - «Para empezar»: el recorrido de pantalla `menu-y-encabezado`, que empieza en el centro de ayuda, y la guía común `planillas-importar-exportar`, en los diálogos de Clientes, Proveedores e Inventario. Reemplaza a `clientes-planillas`, que nombraba «Subir planilla» en lugar de «Subir y revisar» (E-6).
  - Clientes: los recorridos `clientes-alta` y `clientes-modificar`, del coordinador, que estaban propuestos por la ventana de `modal-form-base.js`.
  - Anclas `data-ayuda-ancla` en las vistas de cada módulo; ningún cambio visual.
- **Correcciones de la integración.**
  - Motor y paneles: durante un recorrido, Esc cierra el recorrido y deja abierta la ventana o el panel. `erp-recorrido.js` frena el `cancel` de los `<dialog>`, para que los paneles de Inventario no pregunten «¿Descartar los cambios?». En `modal-form-base.js`, Esc no cierra el panel, Tab no saca el foco del globo, y el globo y su capa no quedan inertes.
  - Dos guías usaban la clave `precios-en-dolares`, una de Dólar y otra de Inventario; la prueba de claves únicas lo detectó al integrar. La de Inventario pasa a `precios-dolares-por-producto`.
- **QA en navegador.** Instancia sintética `:5358`, con datos de prueba:
  - los 13 recorridos de la tanda a 1366 y a 390, sin guardar ni confirmar nada, y el de la pantalla del dólar en sus cuatro vistas. Ningún globo tapa lo que señala;
  - para probar se crearon en esa base una lista de precios, una factura de proveedor y un origen de fondos, y la orden de prueba se pasó a «Confirmada»;
  - Esc con el cursor en un campo, en el panel «Nuevo proveedor» y en la ventana «Nuevo producto»: cierra el recorrido y deja el panel abierto con lo escrito, sin preguntar «¿Descartar los cambios?». Tab recorre solo los botones del globo;
  - las 126 páginas del centro de ayuda abren con su título, y los diálogos de las doce pantallas de la tanda abren a 1366 y a 390 sin desborde;
  - consola sin errores; solo los reintentos de conexión de las notificaciones mientras se reiniciaba la instancia.
- **Pruebas.** Las clases de Ayuda, 66 de 66; un filtro amplio de los módulos tocados más `Arquitectura|Contract|Convencion`, 6770 correctas y 0 fallas; el harness `e2e-js` completo, 611 de 611; y contra la instancia, las pruebas E2E de las pantallas tocadas (`cliente-form-validacion`, `cliente-wizard-nuevo`, `cuentas-por-pagar-flujo`, `listas-precios-flujo` y `producto-alta-modal`), 31 de 31.
- **Sin verificar.** El lector de pantalla real.
- **Usabilidad nueva.** En las notas de cada tarea (`etapa3-inventario-notas.md`, `etapa3-proveedores-notas.md` y `etapa3-moneda-inicio-notas.md`) y enlazadas desde `usabilidad.md`. Sigue abierto que un recorrido se ofrece aunque el usuario no pueda hacer su primer paso.

## 2026-12-30 — Un recorrido por cada función

- **Qué se pidió.** «Quiero que todas las funciones que se mencionan tengan su guía interactiva»: cada fila de `cobertura.md` con su «Mostrame cómo hacerlo». Las consultas muestran dónde mirar; las tareas irreversibles terminan antes del botón final, sin tocarlo.
- **Cómo se hizo.** Rama `task/manual-recorridos`, desde `main` (cca6c705). Seis ejecutores en dos rondas, cada uno en su worktree y con su instancia: Ventas; Clientes y Documentos; Inventario y Dólar; Proveedores, Cajas y Reportes; Configuración y Mercado Libre; Para empezar, Inicio, Seguridad e Ingreso. Notas de cada uno en `recorridos-*-notas.md`. La integración y la QA las hizo el coordinador, con agentes en paralelo que cargaron los datos de prueba.
- **Catálogo.** 344 recorridos, uno o varios por guía (`GuiaAyuda.OtrosRecorridos`). Cada uno se ofrece solo a quien tiene todos sus permisos de tarea (`PermisosTarea`, con acción alternativa como en `PermisoRequerido`). Las anclas `data-ayuda-ancla` van en las vistas, sin cambio visual. Donde un ancla dependía del estado se separaron las ramas de Razor: la tarjeta de un reporte se escribe una sola vez con una función local.
- **Runner** (`e2e-ayuda/recorridos.spec.js`, `npm run ayuda:recorridos`). Abre cada recorrido desde su guía y lo sigue hasta el último paso. Toca solo lo que el paso pide, nunca escribe y nunca confirma. Variables:
  - `RECORRIDOS`: cuáles correr.
  - `RECORRIDOS_SIN_DATOS`: acepta «No encuentro…» como resultado.
  - `RECORRIDOS_FILTRO`: abre la pantalla de inicio ya filtrada.
  - `RECORRIDOS_INFORME`: sufijo del informe, para varios procesos a la vez.
  - `RECORRIDOS_SESION`: otra sesión guardada.

  El runner lee el texto que se ve en el globo, abre lo plegado como haría la persona y separa lo tapado (`tapado`) de lo que no se ve (`oculto`).
- **Correcciones de la integración.**
  - «Saber por qué no ves algo» señala el botón del menú en el celular.
  - El paso del medio de pago ya no dice «a la izquierda».
  - «Ver documentos» señala el botón y no la fila, que en el celular es más alta que la pantalla.
  - Seguridad tiene un paso opcional «Filtros» en el celular.
  - El contrato pasa por «Más acciones».
  - «Elegir las cuotas» señala el bloque de las cuotas, que también está cuando la venta viene del cotizador.
  - Diferencias de cambio queda sin recorridos mientras la pantalla responda 404 (criterio C-13).
  - En el harness, el recorte de la barra de Reportes no depende de los atributos.
- **QA.** Base sintética `TheBury_manualrecorridos_Preview` en `:5360`, con el administrador y un SuperAdmin de prueba. Todos los recorridos se corrieron a 1366 y a 390, en procesos paralelos.
  - Para los que necesitaban datos, cuatro agentes los cargaron desde la pantalla, sin SQL de escritura: ventas, devoluciones y una nota de crédito; documentos, plantillas y reglas; tickets; usuarios bloqueados y sin confirmar; planillas; listas, lotes y unidades con número de serie; facturas, pagos, anticipos y orígenes de fondos; medios de pago con tarjetas; límites por puntaje, un plan y un perfil de crédito; y los dólares billete.
  - El ERP pasó a dólares y volvió a pesos con «Recuperar el estado anterior»; las fotos de antes y después coinciden. Para poder pasar a dólares hubo que resolver los dos lotes de precios de prueba: uno aprobado se canceló con la acción del ERP, porque la pantalla no ofrece ese botón (U-R12).
  - Resultado: 321 de 344 llegan al último paso en los dos anchos. Los 23 restantes se detienen en el paso donde falta el dato, sin error del recorrido:
    - Mercado Libre (19): hace falta una cuenta conectada.
    - Turno vencido: un turno vence recién al cambiar el día.
    - Crear la primera caja: hay cajas.
    - Aprobar y rechazar un crédito: nada crea hoy uno «Solicitado» (U-R9).
  - La matriz los marca «Parcial» con ese motivo.
- **Pruebas.** Las clases de Ayuda, Arquitectura, Contract y Convención; las de las pantallas tocadas; y el harness `e2e-js` completo, 611 de 611.
- **Usabilidad nueva.** U-R1 a U-R16 en `usabilidad.md`.
- **Sin verificar.** Mercado Libre con una cuenta real y el lector de pantalla real.

## 2026-12-30 — Recorridos sin datos y lista de tareas por módulo

- **Qué se pidió.** «Veo manuales incompletos, por ejemplo compras a proveedor no es interactivo». Después: «armar un checklist con todas las tareas y acciones de cada módulo e ir tachándolas y siempre consultar el checklist».
- **Causa.** En la instancia de pruebas no había proveedores ni órdenes. Sin datos, el recorrido se cortaba con «No encuentro…» sin decir qué faltaba. Además, «Cargar un proveedor» fallaba con la lista vacía: el botón «Nuevo proveedor» del estado vacío no tenía ancla.
- **Cómo se hizo.** Rama `task/ayuda-vacios`, desde `main` (046496e0). Base nueva, como recién instalada (`previsualizacion-erp.ps1 -SinDatos`), en `:5370`. Tres agentes de solo lectura armaron los requisitos y buscaron problemas; otros dos cargaron datos de Caja desde la pantalla e investigaron seis pendientes de contenido.
- **Requisito de cada recorrido** (`RecorridoAyuda.Requisito`):
  - Qué tiene que haber antes y qué recorrido lo crea. 210 recorridos de tarea lo tienen.
  - Si falta un elemento, el aviso dice «Para esto tiene que haber …» y ofrece «Mostrame cómo: …» y la guía escrita, cada enlace en su renglón.
  - Si la pantalla manda a otra (Ventas con la caja cerrada lleva a Cajas), el aviso dice que el recorrido empieza allá y qué tiene que haber. La redirección conserva `?recorrido=`.
- **Resultado sin datos.** Los 344 recorridos, con un SuperAdmin, a 1366 y a 390: 132 llegan al final y los demás avisan qué falta. Antes, 183 se cortaban sin explicar nada.
- **Con datos (Caja).** «Cerrar un turno vencido», «Recibir dólares de otra caja» y «Anular un traslado de dólares» llegan al final en los dos anchos. El turno se pasó a ayer con SQL sobre la base de prueba. «Crear la primera caja» se verifica sin datos, que es el único estado en que aparece.
- **Corregido en los recorridos.**
  - «Ver turno» señala la tarjeta de la caja propia: quien ve todas las cajas caía en la de otro usuario.
  - «Recibir» y «Anular» un traslado señalan su propio botón.
  - «Cargar un proveedor» funciona con la lista vacía.
  - «Ver los umbrales de margen» (Reportes) solo los muestra; cambiarlos es `configuracion-margenes`.
- **Corregido en las guías.**
  - Valoración de stock: la ayuda de la pantalla usa los nombres que muestra la pantalla.
  - Prefijos: qué cuenta vuelve a 1 y cuál sigue.
  - Confirmar una venta: en dólares no aparece «Confirmar sin facturar».
- **Lista de tareas.** [`lista-de-tareas.md`](lista-de-tareas.md) se genera desde la matriz (`npm run ayuda:lista`). Una tarea se tacha con guía, recorrido, probada con datos y probada sin datos. Hoy hay 271 de 300 tachadas. Las 29 abiertas:
  - Mercado Libre (19): necesita una cuenta o el modo real.
  - Diferencias de cambio (4): la pantalla responde 404 (C-13).
  - Ingreso (4): sin sesión no hay ayuda.
  - Calidad de datos (1): no lleva recorrido.
  - Aprobar o rechazar un crédito (1): U-R9.
- **Problemas de uso nuevos.** U-R17 a U-R21 en `usabilidad.md`. U-R20 es para el propietario: al cambiar el prefijo de cotización, las ventas «Por confirmar» con el prefijo viejo no pasan a VTA.

## 2026-12-30 — Elegir la fila en una lista

- **Qué se pidió.** Seguir la secuencia recomendada después de cargar los datos en la instancia de pruebas: que los recorridos de fila no se corten cuando la primera fila no es la que sirve, que no señalen lo plegado y revisar el filtro de Mora «Con acuerdo activo».
- **Cómo se hizo.** Rama `task/ayuda-elegir-fila`, desde `main` (4744adc2). Un agente revisó, en solo lectura, cómo se arma cada lista de los 24 recorridos con ese problema, a 1366 y a 390; otro diagnosticó el filtro de Mora. QA sobre una copia de la base de pruebas con datos (`TheBury_ayudaelegir_Preview`, en `:5380`).
- **Elegir la fila** (`erp-recorrido.js`):
  - Si el botón de un paso «Tocá…» está en varias filas que se ven, el recorrido resalta la lista, marca esas filas con un borde punteado y dice «Si hay varias, elegí la que necesitás».
  - Una fila es un `tr`, `li`, `article` o `role="row"`, o, en una lista de tarjetas, cada hijo del bloque común con la misma etiqueta y primera clase. Nunca dentro de una barra de pestañas o un menú.
  - Mientras se elige, los demás botones de la lista no reaccionan, y la lista suma lugar al final: a 390, la última fila quedaba debajo del globo sin forma de subirla.
  - Si lo elegido no tiene el paso siguiente, el aviso dice que puede no estar en ese estado y que se pruebe con otro de la lista.
- **Lo plegado.** Lo que está dentro de un `<details>` cerrado ya no cuenta como visible: «Anular un anticipo» señalaba el formulario cerrado. Ahora espera a que se abra.
- **Ancla corregida.** La pestaña «Configuración» de Mercado Libre tenía el ancla de «Conexión».
- **Runner.** Toca la primera fila marcada; si el recorrido termina en «No encuentro…», lo repite con la siguiente, hasta 4. Antes de tocar, sube la fila como haría la persona.
- **Resultado.** Los 288 recorridos del administrador, a 1366 y a 390, sin filtros: 240 llegan al final en los dos anchos (antes, 232), sin regresiones. Los 48 restantes avisan qué falta:
  - Mercado Libre (23): no hay cuenta conectada.
  - La fila que sirve está después de la cuarta (17): con el filtro anotado por los agentes que cargaron los datos, 8 de esos llegan al final (ventas facturadas, contrato, BCRA, unidades, punitorio). Los dos de acuerdos de Mora llegan al final desde la ficha del cliente. Los demás necesitan un crédito «Solicitado» (U-R9), el plan de crédito personal o el usuario cajero.
  - Otros (8): estados que se excluyen entre sí (abrir o crear caja), datos que no se cargaron a propósito (usuarios bloqueados o sin confirmar, dólar a mano, precios en dólares) y el descarte en dólares (U-R17).
- **Pruebas.** Harness `ayuda-recorrido-tarea` (22/22, 8 nuevas), `e2e-js` completo, las clases de Ayuda (100 correctas, 2 omitidas) y `lista-de-tareas --check`.
- **Problemas nuevos, de Mora.** U-R22: el filtro y el contador «Con acuerdo» salen siempre vacíos. U-R23: una cuota con más de 90 días de atraso genera una alerta nueva cada día. Los dos se informan y no se corrigen en esta tanda.

## 2026-12-31 — Auditoría: guía adaptada

- **Qué cambió en la pantalla.** La pestaña Auditoría de Seguridad registra ahora cada cambio de cada persona, en cualquier módulo, y cada entrada y salida. Muestra «Sin sesión» y «Automático» en lugar de «Sistema», y los nombres en castellano.
- **Guía.** «Ver quién cambió qué» (`seguridad-auditoria`):
  - la introducción ya no dice «algunas acciones de otros módulos»;
  - una nota explica «Sin sesión», «Automático» y «Automático o sin sesión»;
  - otra nota avisa que lo anterior a esta versión no está;
  - la descripción del catálogo y sus fuentes, actualizadas.
- **Recorrido.** Sin cambios: los campos y las anclas son los mismos. «Buscar quién cambió qué» llega al final a 1366 y a 390 contra una previsualización de la rama.
- **Pruebas.** `AyudaRotulosTests`, `AyudaCatalogoTests`, `AyudaManualHttpTests` y `AyudaModulosEjemplosTests`: 71 correctas.

## 2026-12-31 — Configuración: Inicio, Datos de la empresa y contrato sin pestañas

- **Qué se pidió.** Adaptar la ayuda a la reevaluación integral de Configuración (PR-1, tandas T1 a T3): `/manual-usuario actualizar configuracion`.
- **Cómo se hizo.** Rama `task/ux-configuracion-2`, desde `main` (2fddc6c3). QA sobre un clon de la base sintética en una previsualización temporal.
- **Guías nuevas.** «Ver qué falta configurar» (Inicio, con su recorrido de consulta, que termina antes de abrir una sección) y «Cargar los datos de la empresa», que sale de la guía de Documentos con su recorrido. El diálogo «¿Cómo funciona la configuración?» suma las dos.
- **Adaptadas.** La guía y los recorridos del contrato ya no tocan pestañas: el editor muestra «Nombre y vigencia», «Datos del vendedor», «Texto del contrato» y «Texto del pagaré» a la vista. La plantilla en uso empieza por «Nombre y vigencia». Documentos ya no tiene «Más»: las tareas de Tipos y de Datos de la empresa nombran el camino nuevo. «Precios en dólares por producto» cita el aviso nuevo de los precios en pesos.
- **Resultado.** `configuracion-inicio`, `configuracion-doc-empresa`, `configuracion-contrato-plantilla`, `configuracion-contrato-credito` y `configuracion-contrato-editar` llegan al final a 1366 y a 390. Falta la corrida sin datos de Inicio y de los dos del editor (lista de tareas: 269 de 301).
- **Pruebas.** Las clases de Ayuda (100 correctas, 2 omitidas); `AyudaCatalogoTests` pidió que la pantalla de inicio de un recorrido se abra sin parámetros obligatorios (el token de cancelación de `Configuracion/Index` pasó a tener valor por defecto).

## 2026-12-31 — Configuración: cuotas de una tarjeta juntas, un nombre por operación del dólar y altas que guardan solo lo suyo

- **Qué se pidió.** Adaptar la ayuda a la PR-2 de la reevaluación de Configuración (tandas T4 y T5): `/manual-usuario actualizar configuracion`.
- **Cómo se hizo.** Rama `task/ux-configuracion-3`. QA sobre un clon de la base sintética en una previsualización temporal; los datos que faltaban (una tarjeta con cuotas, precios en dólares, un dólar a mano y los tipos de documento de contrato y pagaré) se cargaron solo en ese clon.
- **Recorrido nuevo.** «Cambiar todas las cuotas de una tarjeta juntas» (`configuracion-editar-cuotas-juntas`): elegir el medio, abrir la tarjeta, «Editar cuotas», cada fila y «Guardar». Va en «Otros recorridos» de la guía de Medios de pago.
- **Adaptadas.**
  - Dólar: el botón final de la vista previa repite el que la abrió («Pasar los precios a dólares», «Volver a precios en pesos», «Actualizar los precios al dólar de hoy»). El chip del encabezado suma «Cargar a mano».
  - Crédito personal: «Agregar el plan» y «Agregar el perfil» guardan solo lo suyo; una nota explica «Guardar los cambios primero» y «Descartarlos».
  - Prefijos: una nota para el contrato y el pagaré, que numera el tipo de documento cuando existe.
  - Recálculo de puntajes: «Aplicar» se habilita después de «Ver qué cambiaría».
- **Resultado.** Llegan al final a 1366 y a 390 los cinco recorridos de Medios (con el nuevo), los cuatro de conversión del dólar y de carga a mano, Agregar un plan y Agregar un perfil, Recalcular puntajes y Prefijos. Lista de tareas: 270 de 302.
- **Lo que se vio de paso.** El runner toca un medio por el nombre que da el texto («como «Tarjeta de crédito»»); sin ese medio toca el centro de la lista, que a 390, con tres medios en dos columnas, cae en un hueco. No es de la pantalla: con el medio cargado los recorridos llegan al final.
- **Pruebas.** `AyudaRotulosTests`, `AyudaCatalogoTests` y las de Moneda y conversión: 351 correctas, 14 omitidas.

## 2026-12-31 — Proveedores, después de las tandas 0 y 1 del rediseño

- **Qué se pidió.** Adaptar la ayuda de Proveedores, Compras y Cuentas por pagar a las tandas 0 y 1 del rediseño integral (`docs/ux-ui/modulos/proveedores/plan.md`), en la misma PR que las pantallas.
- **Guías adaptadas:**
  - «Orden de compra»: «Recibida en parte (10 de 20)», la fecha de emisión de hoy, el producto repetido que suma a su línea con su precio, el aviso del descuento, y «Salir sin guardar» / «Seguir editando».
  - «Recibir mercadería»: las cantidades que no valen no se corrigen solas, se avisan bajo el campo y no dejan confirmar; Esc pregunta «Cerrar sin recibir» / «Seguir recibiendo».
  - «Registrar un pago» y «Anticipos y notas de crédito»: el aviso de lo registrado en los últimos 15 minutos, con «ver el pago» o «ver el anticipo», y el total «—» con un importe mal escrito.
  - «Cargar un proveedor»: para dejar de usarlo, «Más» › «Desactivar proveedor» › «Sí, desactivar»; para volver, «Reactivar».
- **Recorridos:**
  - `proveedores-desactivar`, rehecho por la ficha.
  - `proveedores-reactivar`, nuevo.
  - Los dos llegan hasta el botón sin tocarlo.
- **Resultado del runner.** Los 31 recorridos del módulo, a 1366 y a 390, sobre una copia de la base con datos (:5371): los 31 llegan al final. `proveedores-anular-anticipo` necesitó el filtro de un proveedor con anticipo (`RECORRIDOS_FILTRO`), porque los primeros cuatro de la lista no tienen. Sin datos no se corrió: la matriz lo dice.
- **Pruebas.** `AyudaRotulosTests` y `AyudaCatalogoTests`. La prueba del permiso de editar busca el botón de la ficha por su ancla, porque el texto «Desactivar proveedor» también está en la guía de la página.

## 2026-12-31 — Proveedores, con el formato de la tabla de Clientes

- **Qué cambió en las pantallas.** Las tablas del menú Proveedores siguen el formato del listado de Clientes (pedido del propietario):
  - en Proveedores, el estado pasa a «Más filtros» › «Mostrar»;
  - la fila tiene «Ver», «Editar» y «Más»;
  - la búsqueda ya no tiene botón «Buscar»;
  - en Cuentas por pagar, la tabla, los filtros rápidos y el conteo pasan a `_CxpResultados`.
- **Guía.** «Cargar un proveedor»:
  - los inactivos se ven con «Más filtros» › «Inactivos»;
  - para cambiar los datos, «Editar» en la fila.
- **Recorridos:**
  - `proveedores-editar`: ya no pasa por «Más»;
  - `proveedores-reactivar`: empieza por «Más filtros» › «Inactivos»;
  - `proveedores-buscar`: el paso del estado nombra «Más filtros»;
  - los cinco de Cuentas por pagar que señalan la tabla también miran `_CxpResultados`.
- **Resultado del runner.** Los 31 recorridos del módulo, a 1366 y a 390, contra :5371 (`9caafd0a`): los 31 llegan al final. Dos necesitaron filtrar la lista hacia un registro en el estado que piden:
  - `proveedores-reactivar?estado=inactivos`;
  - `proveedores-anular-anticipo?searchTerm=Demo Sur`, porque los primeros proveedores por nombre no tienen un anticipo sin aplicar.
- **Pruebas.** `AyudaRotulosTests`, `AyudaCatalogoTests` y `AyudaManualHttpTests` (en el .NET focalizado de la tanda); `ayuda:lista -- --check` al día.

## 2027-01-01 — Configuración: el vendedor sale de Datos de la empresa, el crédito personal con planes no se elimina y el recálculo es todo o nada

- **Qué cambió en las pantallas** (reevaluación integral de Configuración, PR-3):
  - en la plantilla del contrato, los datos del vendedor son de solo lectura y salen de «Datos de la empresa»;
  - el crédito personal no se elimina mientras tenga planes activos;
  - «Aplicar» del Recálculo de puntajes no guarda ninguno si algo falla;
  - los rechazos por configuración faltante ofrecen «Configurar…» a quien puede arreglarlo.
- **Guías:** «Cambiar la plantilla del contrato» y «Medios de pago» (aviso de «Eliminar»), y «Recalcular los puntajes».
- **Recorridos:**
  - `configuracion-contrato-plantilla` y `configuracion-contrato-credito`: el paso del vendedor pasa de completar a mirar;
  - `configuracion-eliminar-medio` y `configuracion-recalcular-puntajes`: el texto del último paso.
- **Resultado del runner.** Los 4, a 1366 y a 390, contra :5390 (`cd1258e1`): los 4 llegan al final.
- **Pruebas.** `AyudaRotulosTests`, `AyudaCatalogoTests` y `AyudaManualHttpTests`; `ayuda:lista -- --check` al día.

## 2027-01-01 — Configuración: Tipos de documento avisa los prefijos repetidos

- **Qué cambió en las pantallas** (reevaluación integral de Configuración, PR-4):
  - Tipos de documento avisa arriba los tipos que comparten prefijo;
  - «Volver» de Dólar de hoy sigue después de sus acciones;
  - más rechazos ofrecen «Configurar…» (cotizador en dólares, Configurar crédito).
- **Guías:** «Documentos», en el renglón de «Tipos de documento»: dos tipos no pueden empezar con las mismas letras y, si
  ya pasa, la lista lo avisa y se arregla con «Editar».
- **Recorridos:** sin cambios. Ningún botón, rótulo ni ancla cambió de nombre o de lugar.
- **Pruebas.** `AyudaRotulosTests` y `AyudaCatalogoTests`.

## 2027-01-01 — Proveedores: «Le debés» en todas las pantallas, la vuelta al lugar y «Eliminar» solo si se puede

- **Qué cambió en las pantallas** (rediseño integral de Proveedores, tanda 2):
  - «Le debés» con su desglose en la ficha, el listado de Cuentas por pagar («Les debés»), la cuenta corriente, el pago y la antigüedad;
  - estados «Sin pagar», «Pago parcial», «Pagada» y «Anulada»; «Compras y cargos» y «Pagos y créditos»;
  - «Eliminar proveedor» solo para un proveedor sin historia; si no, «Desactivar proveedor»;
  - el alta abre la ficha; «‹ Volver a …» y «Cancelar» llevan al lugar de origen.
- **Guías:** «Cargar un proveedor», «La cuenta corriente», «Anticipos y notas de crédito», «Registrar un pago», «Anular», «Orígenes de fondos», «Orden de compra» y «Recibir mercadería».
- **Recorridos:** `proveedores-deuda` («Les debés»), `proveedores-cuenta-corriente`, `proveedores-antiguedad`, `proveedores-eliminar` (con su requisito: un proveedor sin órdenes, cheques ni saldos) y `proveedores-cargar` (se abre su ficha).
- **Capturas:** los listados de Proveedores y de Órdenes de compra, a 1366 y a 390.
- **Resultado del runner.** 9 recorridos del módulo, a 1366 y a 390, contra :5394: los 9 llegan al final.
- **Pruebas.** `AyudaRotulosTests`, `AyudaCatalogoTests` y `AyudaManualHttpTests`.

## 2027-01-01 — Proveedores: anular los cheques del sistema anterior y los reclamos en la baja

- **Qué cambió en las pantallas** (rediseño integral de Proveedores, tanda técnica):
  - la ficha muestra «Cheques del sistema anterior» cuando hay cheques vigentes y la persona puede anularlos: motivo, «Anular los cheques» y la confirmación;
  - eliminar un proveedor también se rechaza con reclamos sin resolver;
  - la orden de compra nueva dice «El número se asigna al guardar.»;
  - editar un origen de fondos ya usado avisa que cambia cómo se ven sus pagos.
- **Guías:** «Cargar y consultar un proveedor» (los reclamos, y los cheques del sistema anterior con su aviso «Importante»).
- **Recorridos:** `proveedores-anular-cheques`, nuevo. Termina en el botón sin tocarlo. Su requisito no ofrece otro recorrido, porque los cheques del sistema anterior ya no se cargan en ninguna pantalla.
- **Resultado del runner.** A 1366 y a 390, contra :5384: `proveedores-anular-cheques` y `proveedores-eliminar` llegan al final con datos. Con un proveedor sin cheques, `proveedores-anular-cheques` avisa qué falta.
- **Observado en el motor, sin cambiar:** el aviso «No encuentro…» dice siempre «Si todavía no hay, empezá por ahí.». No encaja cuando lo que falta no se puede crear desde el ERP, como estos cheques.
- **Pruebas.** `AyudaRotulosTests`, `AyudaCatalogoTests` y `AyudaManualHttpTests`.

## 2027-01-01 — Proveedores: pagar, usar lo que está a favor y crear la cuenta sin salir

- **Qué cambió en las pantallas** (rediseño integral de Proveedores, tanda 3):
  - «Registrar pago» tiene dos modos, «Pagar facturas» y «Adelantar dinero», y muestra «Tenés $ X a favor» con un «Usar en facturas» por saldo, que vuelve al pago;
  - «Usar el adelanto» y «Usar la nota de crédito» tienen una vista común, con la sugerencia ya cargada y el botón «Usar $ X»;
  - la cuenta viene elegida solo si hay una, y «Crear otra cuenta» abre una ventana sin salir del pago;
  - «Marcar las vencidas», el aviso de efectivo y el importe en el botón;
  - «adelanto» en lugar de «anticipo» en el pago, el menú de la ficha y los avisos.
- **Guías:** «Pagarle a un proveedor» (reescrita) y «Adelantos y notas de crédito del proveedor» (antes «Anticipos y notas de crédito del proveedor»), con el vocabulario nuevo.
- **Recorridos:** `proveedores-registrar-pago`, `proveedores-registrar-anticipo`, `proveedores-aplicar-anticipo` y `proveedores-aplicar-nota-credito`, con sus pasos y anclas en las parciales nuevas del pago (`proveedores-usar-confirmar` reemplaza a las dos anclas de confirmar).
- **Capturas:** ninguna de estas pantallas tiene captura en el manual.
- **Resultado del runner.** Los 4 recorridos, a 1366 y a 390, contra :5395: los 4 llegan al final.
- **Usabilidad:**
  - U-24 queda corregido;
  - U-R19 mejora: con permiso de Tesorería, la primera cuenta se crea desde el pago;
  - U-R4 mejora en el pago: el buscador reemplaza al desplegable, pero elegir el proveedor sigue siendo un paso aparte («Continuar»).
- **Pruebas.** `AyudaRotulosTests`, `AyudaCatalogoTests` y `AyudaManualHttpTests`.

## 2027-01-01 — Proveedores, tanda 6 (listado, ficha y paneles)

- **Guía** «Cargar y consultar un proveedor», reescrita con el listado («Le debés», órdenes abiertas, filtros rápidos), el panel y la ficha nuevos.
- **Recorridos:** editar, desactivar, reactivar y eliminar pasan al «Más» de la fila; «Cargar factura o nota» reemplaza a «Nuevo comprobante» en la ficha; los que iban a la cuenta corriente usan la pestaña (ancla `proveedores-tab-cuenta`).
- **Captura** `proveedores/cargar-un-proveedor/listado`, regenerada a 1366 y 390 con datos inventados.
- **Runner:** los 14 recorridos de proveedores llegan al final a 1366 y 390. Reactivar y eliminar necesitan la lista ya filtrada (`RECORRIDOS_FILTRO`), porque el runner no elige filtros ni escribe en el buscador.

## 2027-01-01 — Proveedores: armar, mandar y recibir la orden, y cargar su factura desde la orden

- **Qué cambió en las pantallas** (rediseño integral de Proveedores, tandas 4 y 5):
  - la orden nueva elige el proveedor con un buscador y corrige la cantidad y el precio en cada línea;
  - cambiar de proveedor ofrece «Agregarlo a sus productos»;
  - la ficha muestra el recorrido Pedida · Mercadería · Factura · Pago, con «Mandar al proveedor», «Recibir mercadería» (también desde Enviada), «Cargar la factura» y «Pagar»;
  - el listado suma «Para facturar» y «Cargar factura» en la fila;
  - «Cargar un comprobante» ya no pide el proveedor en un paso aparte: tiene los plazos «Contado», «A 30 días» y «A 60 días», avisa si el número ya se cargó y, desde una orden, ofrece «Usar los importes de la orden»;
  - la nota de crédito sigue en «Usar en facturas»;
  - el detalle del comprobante tiene «Pagar» o «Usar en facturas» arriba.
- **Guías:** «Hacer una orden», «Recibir la mercadería», «Registrar la factura del proveedor», «Anticipos y notas de crédito» y la de pagos.
- **Recorridos:**
  - nuevo: `compras-cargar-factura`, que termina en el botón;
  - al día: `orden-de-compra` (ancla `compras-descuento`), `compras-avanzar-estado`, `compras-cancelar`, `compras-seguir`, `recibir-mercaderia`, `proveedores-registrar-comprobante` y `proveedores-aplicar-nota-credito` (el paso «Usar en facturas»).
- **Resultado del runner.** A 1366 y a 390, contra :5384:
  - con datos, los 10 recorridos de la orden y del comprobante llegan al final;
  - con la lista vacía, 9 avisan qué falta, con su requisito, y `orden-de-compra` llega al final.
- **Captura regenerada:** `proveedores/orden-de-compra/listado`. La de `proveedores/cargar-un-proveedor/listado` sigue desactualizada desde la tanda 2 y se regenera en la 6, que rehace ese listado.
- **Pruebas.** `AyudaRotulosTests` y `AyudaCatalogoTests` (64), y el harness `e2e-js` completo.

## 2027-01-02 — Proveedores, tanda 7: Facturas y pagos, y la cuenta corriente

- **Qué cambió en las pantallas** (rediseño integral de Proveedores, tanda 7):
  - «Cuentas por pagar» y «Tesorería» son una sola pestaña, «Facturas y pagos», con tres vistas: Facturas, Pagos hechos y Por proveedor;
  - Facturas busca por «Número o proveedor», con Por pagar / Vencidas / Pagadas / Todas;
  - Pagos hechos muestra el período, lo que salió por cuenta y la lista de pagos y adelantos;
  - las cuentas de pago se crean y se cambian en la ventana «Cuentas de pago» («Más» de Pagos hechos); `Tesoreria/Crear` y `Editar` llevan a esa ventana;
  - la cuenta corriente entra en los «Últimos 3 meses», con el saldo anterior y páginas de 50, y se imprime con «Imprimir estado de cuenta»;
  - el pago tiene «Imprimir orden de pago»;
  - pagos y adelantos se nombran con su número («Pago n.º 12», «Adelanto n.º 4») y se dice «adelanto» y «cuenta de pago» en todo el módulo.
- **Guías:** la de la cuenta corriente, la de pagos, la de adelantos y notas de crédito, «De dónde salió la plata: Pagos hechos» y «Crear o cambiar una cuenta de pago».
- **Recorridos:**
  - nuevos: `proveedores-imprimir-estado-cuenta` y `proveedores-imprimir-orden-pago`, que terminan en el botón;
  - al día: `proveedores-deuda`, `proveedores-cuenta-corriente`, `proveedores-antiguedad` (empieza en «Por proveedor»), `proveedores-aplicar-anticipo` (desde «A favor sin usar»), `proveedores-anular-pago`, `proveedores-anular-anticipo`, `proveedores-anular-aplicacion` y los cinco de `tesoreria-*` (por la ventana «Cuentas de pago»);
  - `proveedores-deuda` explica «Más filtros» sin abrirlo. A 390 sin datos, el globo quedaba debajo del panel: es un `popover` en la capa superior, y Driver.js solo sube el globo a la capa superior dentro de un `<dialog>`. Es lo mismo que en Clientes.
- **Resultado del runner.** Los 34 recorridos de Proveedores, a 1366 y a 390:
  - con datos (:5391), llegan al final 33. `proveedores-anular-cheques` avisa qué falta porque la base de la QA no tenía cheques del sistema anterior; llegó al final en la tanda técnica;
  - con la base vacía (:5392), 6 llegan al final y 28 avisan qué falta, cada uno con su requisito.
- **Capturas:** ninguna de Proveedores quedó desactualizada (`npm run ayuda:capturas:revisar`).
- **Matriz:** el resumen de Proveedores decía 30 tareas y tenía 33; con las dos de imprimir son 35.
- **Después de la revisión:** la lista de «Pagos hechos», la búsqueda y tocar una cuenta piden poder ver las cuentas por pagar. La guía «De dónde salió la plata» lo dice en una nota. El recorrido «Ver lo que salió de cada cuenta» ya tenía esos dos pasos como opcionales y sigue llegando al final.
- **Pruebas:** `AyudaRotulosTests`, `AyudaCatalogoTests` y el harness `e2e-js` completo.
