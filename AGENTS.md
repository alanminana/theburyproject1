# TheBuryProject — instrucciones compartidas para agentes

## Proyecto

ERP en ASP.NET MVC .NET 10 con C#, EF Core 10, Razor, Tailwind/CSS, JavaScript y Playwright (versiones exactas: `global.json` y los `.csproj`).

Plataforma de referencia del servidor: Ubuntu con Docker Engine. Entorno principal de desarrollo: Windows.

## Entornos

Hay **dos entornos permanentes**, y ninguno queda atrás de `main` (decisión del propietario, 2026-12-25). Inventario, nombres y comprobación: `docs/sincronizacion-entornos.md`.

1. **Desarrollo y pruebas**, en el equipo Windows: el checkout principal, en `main` y sin cambios de código, y **una sola instancia de pruebas** en marcha.
2. **Producción**, en el servidor Ubuntu con Docker. Se actualiza solo con autorización del propietario y con un respaldo previo.

- Todo cambio va en un worktree propio con su rama.
- Todo lo demás es **temporal y de una sola tarea**: el worktree, el clon de base, la instancia de QA y la carpeta de trabajo. Se retira al cerrar esa tarea, en la misma sesión. No se crean previsualizaciones permanentes ni bases de prueba que sobrevivan a su tarea.
- Si el propietario pide ver una rama antes de fusionarla, se levanta una previsualización temporal de esa rama, que se retira al fusionar.
- **Después de cada fusión** que cambie lo que ejecuta la aplicación, la instancia de pruebas pasa a `main` y se comprueba su versión. La tanda no se cierra antes de eso.
- Arrancar el ERP local con `scripts/iniciar-erp-local.ps1`, no con `dotnet run` (`docs/desarrollo-local.md`).
- No aplicar migraciones a bases con datos sin autorización y respaldo probado.
- En el servidor no se edita código y no se ejecuta `docker compose up` sin `ERP_IMAGE` (`docs/operacion-servidor-ubuntu.md` §0).

Actuar como desarrollador senior. Priorizar mantenibilidad, estabilidad, accesibilidad y mejoras incrementales seguras.

## Método de trabajo

1. Revisar `git status --short`, `git diff --stat` y el diff relevante.
2. Identificar el camino canónico y clasificar lo tocado como canónico, legacy, duplicado o incierto.
3. Delimitar un único micro-lote y no mezclar problemas independientes.
4. Leer directamente los archivos afectados antes de modificar.
5. Reutilizar servicios, helpers, estilos y scripts existentes antes de crear otros.
6. Implementar el cambio mínimo que resuelva el pedido.
7. Validar según el impacto.
8. Revisar el diff final y reportar evidencia, riesgos y estado del working tree.

No afirmar que algo funciona sin evidencia suficiente.

## Scope y seguridad

- Mantenerse dentro del pedido.
- No borrar código legacy o incierto sin verificar referencias, DI, rutas, vistas, scripts y tests.
- No modificar reglas de negocio sin diagnóstico y cobertura adecuada.
- No introducir dependencias sin revisar primero las versiones y soluciones existentes.
- No tocar migraciones, entidades, backend, frontend y tests juntos salvo que el alcance funcional realmente lo exija.
- No revertir ni sobrescribir cambios previos del usuario.
- No usar archivos de credenciales, autenticación o uploads como contexto.
- Para datos locales de prueba, leer `.agent-local.md` solo cuando sea necesario. Nunca versionarlo.

## Arquitectura y backend

- El backend es la autoridad para cálculos y reglas sensibles.
- Mantener controllers orientados a coordinación.
- Evitar lógica de negocio en controllers, Razor o JavaScript.
- Reutilizar services, fachadas, helpers y mapeos.
- Verificar transacciones, concurrencia e idempotencia cuando corresponda.
- No crear abstracciones de un solo uso sin beneficio claro.
- No duplicar validaciones de negocio entre capas sin una razón explícita.

## Frontend y UI

- Preservar ids, nombres, bindings, rutas y atributos `data-*` que formen parte de contratos existentes.
- No cambiar reglas de negocio por una mejora visual.
- Mantener coherencia con el resto del ERP, legibilidad, contraste, foco visible y navegación por teclado.
- Evitar rediseños decorativos, animaciones innecesarias y estilos ajenos al sistema existente.
- Antes de tocar CSS o Razor visual, reproducir el problema en navegador cuando sea posible.
- No afirmar que una pantalla quedó responsive sin validarla en navegador real.
- No duplicar listeners ni mover lógica crítica al frontend.

Para cualquier trabajo UI/UX:

1. leer `docs/ui/ERP-UI-STANDARD.md`;
2. consultar en `docs/ui/UI-REFACTOR-STATUS.md` (índice) la fila del módulo y leer solo su sección del historial, como indica el índice;
3. usar `.claude/skills/modulo-ui-refactor/SKILL.md`;
4. respetar pantallas marcadas como cerradas;
5. consultar `docs/ui/UI-COMPONENT-REGISTRY.md` (ver "Antirredundancia de frontend");
6. al cerrar una pantalla, actualizar su fila del índice y su sección del historial ("Al cerrar una pantalla" en el índice);
7. actualizar STANDARD solo ante reglas reusables nuevas;
8. si la pantalla tiene guía de usuario (`Helpers/Ayuda/`), adaptar en la misma PR los nombres, pasos, anclas y capturas que cambiaron (`.claude/skills/manual-usuario/SKILL.md`, uso `actualizar`). `AyudaRotulosTests` y `AyudaCatalogoTests` fallan si una guía cita algo que ya no está.

Toda auditoría UI/UX distingue técnica, visual, flujo UX y estados reales (ver
`ERP-UI-STANDARD.md` §14).

## Antirredundancia de frontend

Obligatorio antes de crear CSS, JavaScript o un componente Razor (parcial, ViewComponent, TagHelper):

1. **Buscar**: `docs/ui/UI-COMPONENT-REGISTRY.md`, `codebase-memory-mcp` y búsqueda textual en `Views/`, `Areas/`, `ViewComponents/` y `wwwroot/` por nombre, clase, `data-*` y comportamiento.
2. **Reutilizar** lo `canónico`; si es `local` y lo necesita otro módulo, promoverlo (mover, no copiar). No sumar usos a lo `legacy`.
3. **Justificar** lo nuevo en la PR: qué se buscó y por qué lo existente no alcanza.
4. **Registrar** en el catálogo, en la misma PR, todo componente compartido nuevo, promovido, retirado o con contrato cambiado.
5. **Verificar antes de integrar**: en el diff, ningún selector, función, formateador, modal, confirmador o parcial nuevo repite uno existente (`git diff origin/main... -- Views Areas wwwroot ViewComponents`).

**Índice vigente.** El proyecto indexado por defecto es el checkout principal, que puede estar atrasado o en otra rama. Desde un worktree: indexarlo (`index_repository` con la ruta del worktree, modo `fast`; crea un proyecto aparte, excluye `docs/`, `scripts/` y `e2e/`, y se borra con `delete_project` al retirar el worktree) o buscar directamente en sus archivos. El checkout principal no se actualiza para poder indexar. Confirmar siempre en el archivo real.

HTML, CSS y JavaScript de cliente: consultar primero `modern-web-guidance` y adaptar a la arquitectura real (CSP sin `unsafe-inline`, sin dependencias nuevas, sin APIs experimentales sin autorización).

## Ejecución paralela

**Siempre que se pueda, en paralelo** (pedido del propietario, 2026-12-30). Si hay trabajo independiente, se reparte entre ejecutores en lugar de hacerlo en serie. Cuando un ejecutor termina y queda otra tarea independiente, se lo reutiliza o se levanta otro para esa tarea, sin esperar al cierre de la tanda. Lo mismo con las corridas largas de prueba: varios procesos a la vez contra la misma instancia, cada uno con su parte.

Solo con independencia real. Un coordinador y **hasta tres ejecutores** a la vez, cada uno único escritor de su worktree. Antes de lanzarlos, el coordinador escribe por tarea esta ficha:

| Campo | Contenido |
|---|---|
| Alcance | superficies y objetivo; qué queda fuera |
| Escritura | lista cerrada de archivos; sin solapamiento entre tareas |
| Lectura | dependencias que puede leer y no tocar |
| Contratos | ids, `data-*`, endpoints, ViewModels y clases compartidas que no puede cambiar |
| Worktree y rama | `D:\git\theburyproject1-t-<slug>`, `task/<slug>`, desde `origin/main` |
| Pruebas aisladas | puerto, base (clon propio) y sesión de navegador propios; salida de build propia |
| Aceptación | criterios verificables, viewports y pruebas |

Reglas:

- Recursos compartidos (`_Layout.cshtml`, `shared-components.css`, `shared-ui.js`, `palette.css`, `tailwind*.css`, el catálogo, STANDARD y STATUS) tienen **un solo escritor: el coordinador**. Si un ejecutor necesita un cambio ahí, lo pide; no lo duplica en su módulo.
- Lo común a dos tareas se hace primero, en la tanda del coordinador, y recién después se paraleliza.
- No usar `git stash` ni cerrar procesos o sesiones ajenas. Sin push ni PR desde los ejecutores: el coordinador integra en una rama y abre una PR por tanda ("Integración por tandas y CI").

## CSS compilado (Tailwind)

`wwwroot/css/tailwind.css` se genera; no se edita a mano. Fuente: `wwwroot/css/tailwind-input.css`.

```powershell
npm ci                 # una vez por worktree
npm run css:build      # regenerar tras usar una utilidad nueva o cambiar la fuente
npm run css:check      # el versionado coincide con su fuente
```

- Una utilidad nueva en Razor, JavaScript o C# no tiene efecto hasta regenerar; el CSS regenerado va en la misma PR.
- Solo se escanean las fuentes listadas en `tailwind-input.css`. Las exclusiones `@source not inline(...)` son clases pendientes de revisión visual: se quitan al revisar su pantalla, no se agregan.
- Versiones fijadas (`tailwindcss` y `@tailwindcss/cli` 4.2.2): actualizarlas es un cambio propio con comparación del CSS.

## Herramientas

Usar la herramienta mínima necesaria:

- `codebase-memory-mcp`: dependencias cruzadas, símbolos, referencias, impacto y camino canónico incierto.
- Context7: documentación externa actual, después de verificar la versión instalada en el repositorio.
- Playwright MCP: reproducción y QA interactivo en navegador.
- Tests Playwright versionados: regresiones repetibles y flujos críticos.
- Lectura directa: autoridad final sobre el código real.

Ninguna herramienta reemplaza la lectura de los archivos afectados.

## Validación

Elegir validaciones proporcionales:

- build del proyecto afectado;
- tests focalizados;
- pruebas de integración cuando cambia una regla de negocio;
- Playwright para interacción, JavaScript, responsive o accesibilidad;
- consola y requests para flujos de navegador;
- `git diff --check` antes de cerrar.

**Tiempo de pruebas.** El propietario lo pidió el 2026-12-25: «evitar pruebas infinitas o de horas que no tienen sentido». El CI corre todo en cada push, así que en local se prueba solo lo que cambió:

- **Durante el desarrollo:** el build y las clases de prueba de lo tocado, filtradas por nombre de clase. Unos 5 minutos.
- **Suite completa:** ni la de .NET ni la E2E completa se corren en local; las corre el CI, una vez por tanda. Excepciones:
  - un cambio en la infraestructura de pruebas (factory, colecciones, orden o configuración de xUnit);
  - reproducir una falla del CI, y solo con las pruebas que fallaron;
  - un pedido explícito.
- **Harness `e2e-js`:** se corre entero antes del push si la tanda toca componentes, textos o atributos compartidos. Tarda menos de un minuto.
- **QA visual:** solo las pantallas que cambió la tanda, con los anchos de la matriz de `docs/ui/ERP-UI-STANDARD.md` §15. No se repite la QA de pantallas que no cambiaron ni la evidencia ya obtenida sobre código que no cambió.
- **Límite por comando:** ninguna prueba dura más de 15 minutos; poner el timeout explícito. Si se pasa o se cuelga: detenerla, diagnosticar y no relanzarla igual. Solo se reintenta con evidencia de intermitencia.
- **Presupuesto de la tanda:** al planificarla, estimar cuánto lleva validarla. Si ese tiempo se duplica, parar e informar antes de seguir.

Si un comando queda colgado, detenerlo, diagnosticar y no repetirlo indefinidamente. Cerrar únicamente procesos iniciados por la ejecución actual.

## Autonomía y autorizaciones

Claude (coordinador y único escritor) ejecuta **sin pedir permiso por cada operación Git**, dentro del alcance técnico seguro de la tarea: commits (locales e intermedios), ramas y worktrees propios, push de la tanda validada, PR, correcciones, revisiones de Codex, CI y fusión normal (sin `--admin`).

**Requiere autorización explícita del usuario**: migraciones productivas sensibles, modificaciones destructivas de datos reales, credenciales o cuentas reales, decisiones funcionales o financieras críticas, cambios de alcance, y cambios de la protección de `main`. Ante duda de si algo entra en esa lista, se consulta.

**Prohibido siempre**: `--admin` (o cualquier bypass) para evitar protecciones, desactivar checks obligatorios, secret-scan o auditorías, y tocar trabajo ajeno (worktrees, ramas, WIP de otros). Una autorización vale solo para lo que nombra.

Roles: con Claude como interlocutor del usuario, **Claude coordina y es el único escritor; Codex solo revisa** (solo lectura). La sección "Coordinación Codex → Claude Code" aplica únicamente cuando el usuario instruye a Codex como interlocutor.

Esta sección rige sobre cualquier frase más antigua de AGENTS.md, CLAUDE.md o skills que exija autorización para commit, push, PR o merge.

## Integración por tandas y CI

Política para minimizar corridas de CI sin perder gates. Procedimiento: `.claude/skills/integracion-por-tandas/SKILL.md`; workflows y propuestas de tiempo: `docs/ci.md`.

- **Planificar antes de empezar** tandas suficientemente amplias, con objetivo y criterios de aceptación, y agrupar **varios módulos compatibles** cuando sea técnicamente viable (sin archivos en común ni decisiones pendientes mezcladas). **Una PR por tanda compatible**; no se abre una PR por agente, por módulo ni por corrección menor. Sin frecuencias rígidas por día ni cantidad obligatoria de módulos: manda la compatibilidad técnica.
- Durante el desarrollo: pruebas **focalizadas** locales. Los **commits locales intermedios están permitidos y recomendados**; lo que se evita son los **pushes innecesarios**, porque cada push a una rama con PR dispara el CI completo. Se pushea una vez, con la tanda ya consolidada y validada: todos los commits locales que hagan falta, nada de pushes "para ver si pasa".
- La **suite completa** la corre el CI. En local, solo en las excepciones de "Validación".
- Antes del push: pruebas focalizadas, `git diff --check`, análisis estático aplicable y control de secretos.
- **Una revisión de Codex por tanda** sobre el diff consolidado. Revisiones adicionales solo si el riesgo lo justifica (hallazgo `high`/`critical` corregido, nuevo código sensible); presupuesto en `codex-review-protocolo`.
- **CI completo sobre el commit final** de la PR. Si cambia el commit (push, rebase, amend, merge de `main`), se esperan los checks del SHA nuevo; nunca se justifica una fusión con checks de un commit anterior.
- Mientras el CI de una PR corre, **avanzar en tareas independientes** (siguiente tanda en otro worktree, diagnóstico, documentación) sin pushear a la rama de esa PR.
- **No abrir PR exclusivamente documental** si el cambio puede viajar en una tanda compatible: se prepara en commit local y se incorpora a la próxima tanda. Se admite PR propia solo bajo las excepciones de abajo.
- **Excepciones** que justifican PR/CI aparte: vulnerabilidad urgente, bloqueo operativo (p. ej. CI roto en `main`, servicio caído), cambio que requiera rollback independiente y cambio de las directivas de trabajo pedido por el propietario (rige para las tandas siguientes, así que tiene que estar en `main` antes de que empiecen). Se documenta el motivo en la PR.
- Los cinco checks obligatorios de `main` (`build-test`, `docker-build`, `compose-validate`, `secret-scan`, `test`) no se omiten ni se debilitan.
- Ante un check rojo: workflow, job, paso y mensaje exacto → logs → causa raíz → clasificar (código, test, configuración, permisos Git, Docker, runner, dependencia externa) → corregir la causa real. Si parece intermitente, evidencia antes de reintentar. Prohibido ocultarlo con excepciones, `continue-on-error`, skips o allowlists.
- Fusión normal. Después, en la misma sesión:
  - retirar lo temporal propio de la tanda: worktrees, ramas, clones de base, instancias y carpetas;
  - dejar `main` local actualizado;
  - pasar la instancia de pruebas a `main` y comprobar los dos entornos (`docs/sincronizacion-entornos.md`).
- Agentes/worktrees paralelos solo para tareas independientes, con archivos repartidos de antemano. Un único informe por tanda.

## Revisión independiente (Claude ↔ Codex)

- Claude es el único agente que escribe en un worktree; Codex revisa en solo lectura. Procedimiento, umbrales y registro: `.claude/skills/codex-review-protocolo/SKILL.md`.
- Configuración de Codex derivada de la de Claude (fuente única): `.codex/agents/*.toml` y los registros de `.agents/skills/` se generan con `node scripts/agentes/sincronizar-codex.mjs` y no se editan a mano; `ConfiguracionCodexSincronizadaTests` falla si divergen. El script documenta qué skills se registran y por qué.
- Si actuás como revisor: no modifiques archivos. Reportá solo hallazgos materiales, con severidad, archivo:línea y evidencia (código leído, no suposiciones).
- Prioridad en este repo: permisos/autorización, dinero (Caja, Crédito, Venta, cuotas, mora), transacciones/concurrencia/idempotencia, migraciones EF, hubs SignalR y contratos Razor/JS (ids, data-*).
- No marques estilo ni refactors fuera de alcance, ni repitas hallazgos ya resueltos que figuren en el pedido.

## Git

- No usar `git add -A` ni `git add --all`.
- Commits locales, push, PR, CI y fusión normal: ver "Autonomía y autorizaciones" (no se pide permiso por cada operación Git).
- No limpiar el working tree destruyendo trabajo previo.
- Agregar únicamente archivos del scope (staging selectivo; nunca archivos ajenos ni `.claude/settings.local.json`).
- Antes de cerrar, ejecutar:

```powershell
git diff --check
git diff --stat
git status --short
```

## Coordinación Codex → Claude Code

Aplica cuando el usuario da una instrucción corta ("continuá con los pendientes", "hacé QA", "revisá Ventas", "implementá la siguiente tarea aprobada"). Codex es analista, planificador y verificador; **Claude Code es el único escritor de código**. Si sos Claude ejecutando una delegación, no invoques Codex ni el wrapper, e ignorá `codex-review-protocolo`.

1. **Contexto**: leer `docs/agentes/STATE.md` (pendientes, decisiones, fuentes), `git status`, `git worktree list` y re-verificar lo que vaya a usar. STATE.md es un punto en el tiempo, no autoridad.
2. **Decidir** qué investigar o implementar. Lectura, análisis, planes y verificación los hace Codex; la edición de código la hace Claude. Para lo que no sea escribir (diagnóstico, auditoría), Codex no necesita delegar.
3. **Delegar**: escribir `docs/agentes/delegations/<id>/task.md` desde `docs/agentes/delegations/TEMPLATE.md` (objetivo, alcance, criterios de aceptación verificables, pruebas) y ejecutar, con esta forma exacta (única que la regla de ejecución autoriza fuera del sandbox):

   ```powershell
   powershell.exe -NoProfile -ExecutionPolicy Bypass -File D:\git\_agent-coord\theburyproject1\delegate\bin\delegate-claude.ps1 -TaskFile <ruta-absoluta-del-task.md> [-Perfil docs|code] [-BaseRef origin/main] [-TimeoutSec 600] [-MaxBudgetUsd 1.5] [-ResumeSession <sessionId>]
   ```

   Si el sandbox bloquea el comando o pide aprobación, **detenerse e informar**; nunca ejecutar `claude` directo, ni reescribir el wrapper, ni abrir red, ni usar otro mecanismo.
4. **El wrapper** crea el worktree `D:\git\theburyproject1-t-<id>` (rama `task/<id>`) desde `BaseRef`, ejecuta Claude con `acceptEdits` y herramientas acotadas, aplica timeout y bloqueo por tarea, y deja en `D:\git\_agent-coord\theburyproject1\delegate\runs\<id>\` el `result-r<N>.json` (estado, `permissionModeObserved`, salida estructurada de Claude, evidencia git propia), el stream y el prompt.
5. **Verificar de forma independiente** (no basta el relato de Claude): leer `result-r<N>.json`; en el worktree de la tarea revisar con `git -c safe.directory='*' -C <worktree> status|diff` los archivos realmente cambiados contra el alcance; confirmar `headEqualsBase = true` (Claude no hizo commits); correr las pruebas de los criterios de aceptación; contrastar con la salida de Claude.
6. **Corregir**: si falla un criterio, reanudar con `-ResumeSession <sessionId>` y la corrección en el mismo `task.md`. Máximo 2 rondas de corrección (el wrapper lo impone); luego escalar al usuario.
7. **Informar** al usuario: qué se delegó, evidencia real (rutas de `result`, diff, pruebas), criterios cumplidos o no, bloqueos y estado Git. El commit, PR y merge de lo delegado siguen "Autonomía y autorizaciones"; el wrapper no commitea (`headEqualsBase`).

Prohibido: `bypassPermissions`/`--dangerously-skip-permissions`, escrituras simultáneas (un solo escritor por worktree), tocar E1, A5, otros worktrees, hooks Git compartidos o configuración global de Codex/Claude, e invocar delegaciones desde una delegación. Instalación y mantenimiento del wrapper: `docs/agentes/README.md`.

## Entregable

Responder de forma breve y operativa:

1. resumen y veredicto;
2. diagnóstico, solo si fue necesario;
3. cambios aplicados;
4. validaciones ejecutadas;
5. riesgos reales;
6. working tree;
7. commits realizados (hash) o, si no se commiteó, comando `git add` exacto;
8. siguiente micro-lote, solo si aporta valor.

Veredictos válidos:

- `Listo para commit`
- `Requiere ajuste`
- `Bloqueado`
