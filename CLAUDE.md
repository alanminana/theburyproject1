# Instrucciones del proyecto (Claude Code)

`AGENTS.md` es la fuente compartida para Claude Code, Codex y otros agentes. No duplicar aquí sus reglas. Claude Code no lo carga por sí solo cuando existe `CLAUDE.md`, así que se importa aquí:

@AGENTS.md

Las instrucciones específicas por carpeta deben vivir en un `CLAUDE.md` anidado o en `.claude/rules/`. Los procedimientos ocasionales deben vivir en skills.

## Skills del proyecto

Claude puede invocar automáticamente estas skills cuando el pedido coincide claramente:

- `modulo-ui-refactor`
- `clasificacion-warnings`
- `codebase-memory-protocolo`
- `playwright-protocolo`
- `tailwind-protocolo`
- `timeouts-y-procesos`
- `ui-responsive-protocolo`
- `codex-review-protocolo`
- `integracion-por-tandas`
- `purga-segura` (barrido horizontal de código muerto) y `refactor-modulo` (refactor vertical de un módulo)
- `manual-usuario` (guías de usuario y «Mostrame cómo hacerlo» de un módulo; adaptarlas después de un rediseño; auditar la cobertura)

Con ámbito acotado por `paths` en su frontmatter (se ofrecen al trabajar con esos archivos):

- `normalize-razor-structure`: vistas `.cshtml`;
- `csharp-testing`: `TheBuryProyect.Tests/`;
- `context7-protocolo`: manifiestos y configuración de librerías (`.csproj`, `package.json`, `global.json`, `Program.cs`, `Extensions/`, configs de Playwright y la fuente de Tailwind).

`/security-review` es la skill integrada de Claude Code, no una skill del proyecto.

`ui-module` es una skill manual (`disable-model-invocation`): Claude no la activa sola. `/ui-module <módulo>` es el pipeline completo de auditoría UX/UI, implementación, QA visual y polish de una pantalla existente (ver "UX/UI especializado" en `.claude/rules/ui-ux.md`).

`ui-ux-pro-max`, `impeccable` y `dotnet-patterns` son consultoras manuales (user-invocable-only en `.claude/settings.json`): Claude no las invoca automáticamente, solo mediante `/ui-ux-pro-max`, `/impeccable` o `/dotnet-patterns` cuando el usuario lo pida expresamente. También son manuales en este repo `playwright-core`, `playwright-automation`, `playwright-qa` y `writing-guidelines`; `android-cli` está apagada. Ver reglas en "UX/UI especializado" (`.claude/rules/ui-ux.md`) y ".NET especializado" (`.claude/rules/dotnet.md`).

## UI/UX: dónde están las reglas

Las reglas UI/UX detalladas viven en `.claude/rules/ui-ux.md` y se cargan automáticamente al trabajar con archivos de `Views/`, `Areas/`, `ViewComponents/`, `wwwroot/`, `docs/ui/` o `e2e*/`. **Obligatorio:** ante cualquier tarea UI/UX (incluida una QA visual hecha solo con Playwright, sin abrir archivos), leer ese archivo completo antes de empezar si todavía no está en contexto.

Secciones que viven allí (toda referencia "CLAUDE.md → <sección>" a ellas se resuelve en ese archivo): "UI/UX" (lectura obligatoria de `docs/ui/`), "Pantallas cerradas", "Referencias visuales", "Criterio de éxito visual", "Libertad de refactor visual", "Estrategia de iteración", "UX/UI especializado" (pipeline `/ui-module`), "Criterio de autoridad visual", "Matriz de cobertura del módulo", "Estados y datos de prueba" y "Evitar sobrevalidación".

Siguen siempre cargadas en este archivo, en "Gates de cierre y seguridad del trabajo": "Cierre visual obligatorio", "Regla de completitud", "Acciones destructivas", "Protección del working tree" e "Informe final obligatorio".

## Integración, Git y CI

Rigen "Autonomía y autorizaciones" e "Integración por tandas y CI" de `AGENTS.md` (fuente única; no se duplican aquí) y `.claude/skills/integracion-por-tandas/SKILL.md`. Claude coordina y ejecuta commits, PR, CI y fusiones normales sin pedir permiso por operación Git; consulta solo lo listado como "requiere autorización". En este archivo, "proponer commit" y `Listo para commit` son **estados de cierre** (gates cumplidos), no una espera de permiso: cumplidos los gates, Claude commitea por su cuenta.

## MCP

- `codebase-memory-mcp`: configuración personal del usuario.
- `context7`, `playwright` y `github`: configuración compartida del proyecto.
- No usar un MCP filesystem; Claude Code ya dispone de herramientas nativas de archivos.
- Verificar primero la versión instalada y el código real antes de aplicar información externa.
- Si al usar el MCP playwright ya existen procesos/sesión de Playwright abiertos porque otro agente los está usando y no terminó el proceso correctamente (no se puede asumir que esté libre para cerrar o matar), no forzar el cierre de esa sesión ni reutilizarla: abrir una nueva sesión de Playwright propia y continuar en esa.

## Cambios de configuración

`/doctor` sirve para auditar y proponer. No aplicar ni aceptar cambios de configuración sin revisar después `git diff` y los servidores o skills afectados.

## Gates de cierre y seguridad del trabajo

### Cierre visual obligatorio

No cerrar una tarea visual por cumplimiento técnico solamente.

Antes de usar expresiones como:

- "Listo para commit";
- "cerrado";
- "terminado";
- "completo";
- "10/10";

Claude debe haber revisado el resultado renderizado real y, cuando exista referencia visual, comparado la pantalla contra ella.

Si todavía quedan diferencias relevantes de composición, proporción, densidad, jerarquía, spacing, alineación, aprovechamiento del viewport o responsive, el veredicto debe ser `REQUIERE AJUSTE`.

Además de lo anterior, las expresiones "cerrado", "terminado", "completo", "10/10" y "Listo para commit" están prohibidas mientras quede cualquier gate obligatorio pendiente (ver "Regla de completitud"). Antes de usarlas, comprobar que:

- no quedan gates obligatorios pendientes;
- no quedan superficies relevantes en `NO VALIDADA`, salvo excepciones justificadas expresamente aceptadas por el usuario;
- las viewports obligatorias fueron revisadas;
- el resultado renderizado real fue inspeccionado;
- las fases formales exigidas por el pipeline fueron realmente ejecutadas y no se sustituyeron por revisiones informales;
- los tests técnicos aplicables fueron ejecutados;
- no quedan regresiones conocidas;
- `UI-REFACTOR-STATUS.md` refleja el estado real.

Si falta cualquiera de esos puntos, el veredicto es `REQUIERE AJUSTE` y se lista exactamente qué falta.

### Regla de completitud

Las fases obligatorias definidas por el flujo activo (`CLAUDE.md`, skills invocadas o pipeline `/ui-module`) son gates de cierre, no sugerencias. Una fase obligatoria no puede omitirse silenciosamente ni sustituirse por una validación distinta. Por ejemplo:

- una revisión manual no sustituye `impeccable critique`;
- una revisión visual informal no sustituye `impeccable polish` cuando esa fase está requerida;
- build verde o tests verdes no sustituyen QA visual;
- medir overflow por script no sustituye la captura visual requerida;
- revisar Create no valida Edit; revisar Index no valida drawers, modales ni pantallas relacionadas;
- revisar desktop no valida mobile; revisar una viewport no valida las demás;
- la ausencia de datos no convierte un estado en validado;
- un CI verde no prueba por sí solo que el objetivo visual o UX se cumplió.

Si una fase obligatoria no puede ejecutarse:

1. intentar resolver el impedimento de forma segura;
2. usar los mecanismos ya existentes del proyecto;
3. documentar exactamente qué bloquea la validación;
4. continuar únicamente con lo que siga siendo seguro;
5. marcar el resultado final como `REQUIERE AJUSTE`.

### Acciones destructivas

Delete, dar de baja, cancelar, anular, eliminar relaciones u otra operación destructiva no se ejecutan sobre datos que deban preservarse solo para completar QA. Preferir fixture, entidad temporal, base de desarrollo reproducible, test automatizado o rollback/transacción si existe un mecanismo seguro.

Si no existe una forma segura: validar visualmente hasta el punto previo a la acción, verificar permisos, copy, confirmación y estado previo, y marcar la acción final como `NO VALIDADA` (nunca validada por inferencia).

### Protección del working tree

No modificar, restaurar, borrar, resetear ni incluir en commits cambios ajenos. Con archivos de modificaciones mezcladas: identificar cuáles pertenecen a la tarea, usar staging selectivo, no asumir autoría de cambios previos. Un working tree sucio no es motivo para omitir QA; sí lo es para evitar operaciones destructivas sobre esos archivos.

### Informe final obligatorio

En tareas UI/UX relevantes, el cierre incluye de forma compacta: módulo/pantallas trabajadas, superficies validadas, superficies no validadas, viewports probados, tests/checks ejecutados, fases formales ejecutadas, riesgos pendientes y el estado final:

`Estado: LISTO PARA COMMIT` o `Estado: REQUIERE AJUSTE` (en este caso, listar los pendientes concretos).

## .NET: dónde están las reglas

Las reglas ".NET especializado" (componentes adaptados de ECC, `dotnet-patterns`, `csharp-testing`, agente `csharp-reviewer`) viven en `.claude/rules/dotnet.md` y se cargan automáticamente al trabajar con archivos `.cs` o `.csproj`.
