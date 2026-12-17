---
name: purga-segura
description: "Barrido HORIZONTAL de código muerto, roto o redundante sobre un tipo de componente de TheBuryProject (controllers, services, viewmodels, views, assets js/css): inventario, clasificación con evidencia (rutas, navegación, DI, vistas, EF, JS, tests, E2E, historial git) y eliminación en micro-lotes con build y tests como árbitro. Usar con 'purga-segura <tipo>' o al pedir buscar o limpiar código muerto, triage de un tipo, qué sobra o unificar redundantes. Un módulo en profundidad: refactor-modulo."
argument-hint: "<controllers | services | viewmodels | views | assets>"
---

# /purga-segura `<tipo>`

Barrido **horizontal** de un tipo de componente: inventario → evidencia → clasificación → eliminación en micro-lotes → reorganización opcional. Un tipo por corrida. Invariante: **evidencia o no pasa; el build y los tests son el árbitro.**

`<tipo>` ∈ `controllers | services | viewmodels | views | assets` (JS y CSS propios de `wwwroot/`). Sin argumento: proponer el tipo más rentable y pedir confirmación.

## Principios

- Nada se elimina por sospecha ni por un análisis previo, tampoco el del usuario: es una hipótesis hasta probarla con búsqueda, DI, git y build.
- Si lo hallado contradice cómo fue descrito, mostrar la contradicción y no avanzar.
- Rige AGENTS.md: no borrar legacy o incierto sin verificar referencias, DI, rutas, vistas, scripts y tests; un micro-lote por problema; staging selectivo (nunca `git add -A` ni `.claude/settings.local.json`); validación proporcional.
- `services` es solo estructural: sin consumidores, reorganización, deduplicación mecánica. La lógica interna es de `refactor-modulo`. Orden sugerido: `purga-segura` a lo ancho, después `refactor-modulo <modulo>` en profundidad.
- Pantallas cerradas en `docs/ui/UI-REFACTOR-STATUS.md`: no se modifican incidentalmente (CLAUDE.md). Si un borrado toca un asset o parcial que carga una pantalla cerrada, demostrar que lo renderizado no cambia; si cambia, queda fuera de la purga.

## Fase 0 — Aislamiento

- Worktree propio desde `origin/main` (`D:\git\theburyproject1-t-<slug>`, rama `task/<slug>`; AGENTS → Entornos). `git status --short` debe mostrar solo cambios propios: el trabajo ajeno no se toca ni se guarda con `git stash`; si molesta, otro worktree.
- Índice: `index_repository` del worktree en modo `fast`, o búsqueda directa (AGENTS → "Índice vigente"; `codebase-memory-protocolo`). El índice excluye `docs/`, `scripts/` y `e2e/`: buscar siempre a mano en `docs/`, `scripts/` y `e2e*/`.

## Fase 1 — Inventario

`git ls-files` del tipo, incluidas subcarpetas. Clasificación provisoria: canónico, legacy, duplicado o incierto. Para views y assets, cruzar con `docs/ui/UI-COMPONENT-REGISTRY.md` (estados `legacy`, `consolidar`, `verificar` y §6 "Duplicaciones detectadas").

## Fase 2 — Matriz de evidencia

Por candidato, correr **todas** las sondas de su tipo más las comunes. Cero referencias vivas en todas = candidato a muerto. `search_graph` y `trace_path` (`direction: inbound`, `include_tests: false`) orientan; Grep confirma; el archivo real manda.

**Comunes:** tests de `TheBuryProyect.Tests`, incluidos los que leen fuentes por ruta (`FindRepoRoot`, `LeerVista`, `File.ReadAllText`); E2E en `e2e/`, `e2e-js/`, `e2e-smoke/`, `e2e-tx/`; `scripts/`; historial (`git log --all --diff-filter=D -- <ruta>` distingue "nunca existió" de "borrado a medias").

**controllers**
- Razor y C#: `asp-controller="X"`, `Url.Action(…, "X")`, `RedirectToAction(…, "X")`, `nameof(XController)`.
- URLs literales `/X/` en `*.cshtml`, `*.js` y `*.cs` (`fetch`, `href`, `action`).
- Navegación: `Helpers/NavegacionModulos.cs`, única definición del menú lateral y las pestañas (controllers por nombre).
- Rutas: `MapControllerRoute` en `Program.cs`, `[Route]` en el controller.
- Vista real de cada `View("Nombre")`/`PartialView`: `Views/<Controller>/` o `Views/Shared/`. Si no existe, la acción está rota. Excepción: `MercadoLibreController` resuelve en `Views/MercadoLibre1/` (`Extensions/MercadoLibre1ViewLocationExpander.cs`).
- Permisos `[PermisoRequerido]`: los sembrados en `Data/Seeds/RolesPermisosSeeder.cs` no se borran en una purga (seguridad; requieren decisión).

**services**
- Consumidores no-test de `I<X>`: constructores, `GetRequiredService<I<X>>`, servicios de fondo.
- Registro: `Program.cs` y `Extensions/*ServiceCollectionExtensions.cs` (también `AddHostedService`).
- Si se evalúa borrar la **entidad**: `_context.<DbSet>`, navegaciones, configuración en `Data/` y `CreateMap<Entidad,` (`Helpers/AutoMapperProfile.cs`, `Helpers/MercadoLibreMappingProfile.cs`). Un service sin consumidores no prueba que la entidad esté muerta.
- Clases `partial` en varios archivos (`CajaService.Cheques.cs`): se evalúan juntas.
- `<X>Tests` existentes → posible `TESTEADO-SIN-UI`.

**viewmodels**
- `\bNombre\b` con límite de palabra (`ListaPrecioViewModel` es parte de `CrearListaPrecioViewModel`) en `*.cs` y `*.cshtml`; `@model`; `CreateMap<`; tests de mapeo.
- Clase dentro de un archivo con VMs vivos: borrar la clase, no el archivo.

**views**
- Quién la renderiza: nombre exacto en controllers (muchas terminan en `_tw`), `<partial name>`, `Html.PartialAsync`, ViewComponents (`ViewComponents/` → `Views/Shared/Components/<X>/Default.cshtml`) y cargas AJAX por URL.

**assets (js/css)**
- Carga global en `Views/Shared/_Layout.cshtml`; por vista en `@section Scripts`/`Styles` y en parciales como `_CreditoModuleStyles.cshtml`. No hay `bundleconfig.json`.
- JS: además de llamadas directas, funciones invocadas por `data-fn`, `data-submit-fn`, `data-input-fn`, `data-change-fn` o `data-key-fn` mediante la lista `PERMITIDAS` de `wwwroot/js/csp-actions.js`. Si se borra una, quitarla también de la lista: `CspHandlersInlineContractTests` exige que toda función usada esté en ella, pero no detecta entradas sobrantes.
- Arnés `e2e-js`: specs que cargan `wwwroot/js/*.js` por ruta, con mínimos por spec en `e2e-js/expected-tests.json`.
- CSS: un selector está muerto solo si no aparece en el HTML renderizado real, incluido el que genera JS (STANDARD §12).
- Candidato conocido al 2026-12-17: `wwwroot/js/site.js` (plantilla vacía, sin cargas).

## Fase 3 — Clasificar y decidir

| Clase | Señal | Decisión |
|---|---|---|
| VIVO | Consumidor real comprobado | No tocar |
| MUERTO-INALCANZABLE | 0 refs en todas las sondas; sin vista ni contrato | Eliminar en micro-lote |
| ROTO-ENLAZADO | Enlazado desde UI viva, destino inexistente (500/404) | Urgente: recablear o retirar acción y enlace; si toca lógica, UX o una función, consultar |
| TESTEADO-SIN-UI | Sin consumidor de producción, con tests o lógica completa | Mostrar: decisión de producto, no basura |
| INFRA-COMPARTIDA | El manager está muerto; la entidad o util la usan otros | Conservar la infra, retirar solo el manager (`docs/cheques-modulo-retirado.md`) |
| REDUNDANTE | Dos unidades para el mismo flujo; canónica con evidencia | Retirar o redirigir la legacy; ante duda, git y vistas |

- **Proceder:** muertos, VMs y assets huérfanos, deduplicación mecánica.
- **Consultar antes:** retirar una función o rutas (aunque estén rotas), borrar lógica testeada, tocar god-classes, UX o permisos, dropear tablas y toda contradicción. Datos reales, decisiones funcionales y cambios de alcance requieren autorización (AGENTS → "Autonomía y autorizaciones").

## Fase 4 — Micro-lotes

- Un foco por lote: `git rm` y edición de las referencias (DI, navegación, mapeos, `csp-actions.js`).
- Después de **cada** lote: build y tests focalizados de lo tocado y de sus consumidores. El grep omite; el build no. Nunca commitear una remoción sin build verde.
- Si se borró o movió Razor, JS o C#: `npm run css:build` y `npm run css:check`; el `tailwind.css` regenerado va en el mismo commit (AGENTS → CSS compilado). Regenerar `docs/ui/ui-frontend-inventory.csv` (`node scripts/frontend/inventario-frontend.mjs`) y actualizar el REGISTRY si el elemento figuraba (REGISTRY §7).
- Retiro de una función o de rutas: documentarlo en `docs/<funcion>-retirado.md` (qué se retira, qué se conserva, cómo reactivarlo), como `docs/cheques-modulo-retirado.md`.
- Commit local por lote (autonomía Git de AGENTS) con este gate:
  1. `git status --short`: lo staged coincide con lo intencionado, modificados **y** borrados. `git add` con una ruta inexistente aborta: verificar el resultado.
  2. Compila aislado: las ediciones que quitan referencias van en el mismo commit que el borrado.
  3. Mensaje en castellano, p. ej. `refactor(<modulo>): eliminar <qué> sin consumidores`.
  Si faltó algo, commit correctivo; no reescribir historia ya revisada o pusheada.
- Push, PR, CI y revisión: `integracion-por-tandas` (una PR por tanda; la purga viaja con tareas compatibles) y `codex-review-protocolo` (CSS puro N0; controllers, services o JS con comportamiento N1; permisos, dinero o EF con datos N2).

### Si la purga dropea tablas

- Tanda separada (`integracion-por-tandas` §1) y autorización explícita: es destructivo si hay datos.
- `dotnet ef migrations add <Nombre> --project TheBuryProyect.csproj`; revisar `Up` y `Down` (solo las tablas esperadas, reversible); `dotnet ef migrations has-pending-model-changes --project TheBuryProyect.csproj` sin cambios.
- Nunca aplicar (`dotnet ef database update`, `--migrate`, `Database__AllowMigrations=true`) sin autorización y respaldo probado (AGENTS → Entornos; `docs/desarrollo-local.md`).
- Borrar un enum de una entidad no rompe el historial: `Migrations/` no referencia los tipos enum.

## Fase 5 — Reorganización en carpetas (solo a pedido)

- `git mv` a `<Tipo>/<Modulo>/` (preserva historial). Controllers: namespace `TheBuryProject.Controllers` sin cambios y sin Areas (cambian el routing). Las subcarpetas existentes usan namespace anidado (`TheBuryProject.Services.Moneda`): acordar con el usuario cuál seguir.
- El build no detecta tests que leen fuentes por ruta ni specs `e2e-js` que cargan JS por ruta: buscarlos y actualizar la ruta. Tras un reorg o una extracción de archivos, correr la suite completa de `TheBuryProyect.Tests` (refactor transversal: `integracion-por-tandas` §2).

## Reglas anti-error

- Los fuentes son UTF-8 (`docs/codificacion-y-dependencias.md`). Nunca escribir el carácter de reemplazo U+FFFD para que una edición coincida: `CodificacionArchivosTests` falla. Si `old_string` no coincide, releer el archivo.
- No descartar ni restaurar por glob (`git checkout -- '<glob>'`, `git clean`): rutas explícitas y solo cambios propios.
- Comandos colgados y errores fuera de alcance: `timeouts-y-procesos`.

## Comandos

```powershell
dotnet build TheBuryProyect.csproj --nologo
dotnet build TheBuryProyect.Tests/TheBuryProyect.Tests.csproj --nologo   # compila también el principal
dotnet test TheBuryProyect.Tests/TheBuryProyect.Tests.csproj --no-build --filter "FullyQualifiedName~<Clase>"
git diff --check
```

El CI compila en `-c Release` (`.github/workflows/ci.yml`); si local y CI difieren, reproducir con `-c Release`.

## Informe

Formato "Entregable" de AGENTS.md, más:

- tabla unidad → clase → evidencia → decisión;
- infraestructura conservada y por qué (entidad usada por otros, permisos sembrados);
- `Inventario: N <tipo> → eliminados n, conservados m · VIVO a · MUERTO b · ROTO c · TESTEADO-SIN-UI d · INFRA e · Reorg: n renames | no aplicó`;
- siguiente tipo, o `refactor-modulo <modulo>`.

Veredicto: `Listo para commit`, `Requiere ajuste` o `Bloqueado`.

## Alcance

Solo el tipo pedido. Lo que aparezca fuera → deuda en el informe, sin corregir ni ampliar el alcance.
