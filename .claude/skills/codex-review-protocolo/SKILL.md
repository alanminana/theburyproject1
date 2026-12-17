---
name: codex-review-protocolo
description: Protocolo de revisión independiente Claude ↔ Codex (plugin oficial codex@openai-codex) en TheBuryProject: cuándo consultar a Codex, cómo invocarlo sin copiar/pegar, presupuesto de consultas, verificación de hallazgos y registro. Usar en tareas de lógica, seguridad/permisos, dinero, migraciones EF, SignalR o concurrencia, o cuando el usuario pida revisión independiente.
---

# Protocolo de revisión Claude ↔ Codex

Claude coordina e implementa. Codex solo revisa, en solo lectura. Este protocolo aplica la instrucción explícita del usuario y prevalece sobre la regla de la skill interna `codex-result-handling` ("detenerse y preguntar antes de corregir"): Claude corrige los hallazgos **verificados, dentro del alcance autorizado y no sensibles**; todo lo demás se consulta o se lista como pendiente.

## Prohibido siempre
- `--write` en cualquier llamada a Codex; `setup --enable-review-gate`; `transfer`.
- Esta skill es de **solo lectura para Codex**: Codex nunca commitea, pushea ni abre PR. Las operaciones Git de Claude siguen AGENTS.md → "Autonomía y autorizaciones" (autónomo en lo seguro; `--admin`, rebase/borrado de ramas ajenas y destructivos, no).
- Cambiar configuración global, hooks, otros worktrees o el plugin.
- Reemplazar una revisión de Codex por una opinión propia o simular su resultado. Si Codex falla: informar el error literal y continuar sin su revisión, marcándolo en el informe.

## Niveles
| Nivel | Tarea | Codex |
|---|---|---|
| N0 | Texto, doc, trivial, UI/CSS puro | Ninguno. Registrar igual "N0, sin consulta" |
| N1 | Lógica normal (services, controllers, JS con comportamiento, migraciones aditivas) | 1 revisión nativa con esfuerzo `high` al terminar |
| N2 (crítica) | Seguridad/permisos, dinero, EF con datos, SignalR, concurrencia, configuración de seguridad | 1 consulta de plan (`task --effort high`, solo lectura) antes de implementar + 1 revisión nativa con esfuerzo `xhigh` y foco al terminar |

**Por tanda** (`integracion-por-tandas`): una revisión sobre el diff consolidado de la rama de integración, con el nivel del riesgo más alto que contenga, en lugar de una por subtarea. Revisiones adicionales solo con justificación de riesgo (abajo).

Presupuesto por tarea o tanda: ≤1 consulta de plan y ≤2 revisiones finales. La segunda solo si se corrigió algo `high`/`critical`, y enfocada en el delta. `task` de rescate solo tras 2 intentos fallidos o causa raíz desconocida. Ante la duda entre niveles, el menor que cubra el riesgo; no consultar por costumbre.

## Pasos
0. **Aislamiento.** `git status` del worktree de la tarea debe mostrar solo cambios de la tarea. Si hay trabajo ajeno (la revisión nativa lo incluiría), crear un worktree limpio `D:\git\theburyproject1-t-<slug>` desde `origin/main` (autónomo; sin tocar el trabajo ajeno). Claude es el único escritor y no edita el worktree mientras corre una revisión.
1. **Registro.** Copiar `D:\git\_agent-coord\theburyproject1\reviews\PLANTILLA-TAREA.md` a `AAAAMMDD-HHMM-<slug>.md` y completarlo; agregar una línea a `INDEX.md`.
2. **Analizar y planificar** (leer código real, AGENTS.md, skills aplicables). Fijar nivel.
3. **Consulta de plan (solo N2).** Prompt autocontenido: tarea, plan, invariantes, qué riesgos buscar. Pedir respuesta breve con riesgos concretos.
4. **Implementar** solo lo autorizado. Ejecutar las pruebas relevantes antes de revisar.
5. **Revisión de Codex** (N1/N2) sobre el worktree de la tarea. **Antes y después** de cada job calcular un hash del estado del worktree y comprobar que coinciden (Codex no debe escribir); si difieren, detenerse e informar:
   ```powershell
   function Get-WtHash { $x = (git rev-parse HEAD) + (git status --porcelain=v1 | Out-String) + (git diff HEAD | Out-String); $b = [Text.Encoding]::UTF8.GetBytes($x); -join ([Security.Cryptography.SHA256]::Create().ComputeHash($b) | % { $_.ToString('x2') }) }
   $h0 = Get-WtHash   # antes del job
   # ... job ...
   $h1 = Get-WtHash; if ($h0 -ne $h1) { 'ALERTA: el worktree cambió durante la revisión' }
   ```
   Registrar ambos hashes en el registro. Se calcula en memoria (sin archivos intermedios codificados).
6. **Validar cada hallazgo** contra el código real y, cuando sea posible, con una prueba reproductora. Estados: `confirmado` (se corrige), `rechazado` (solo con contraevidencia escrita), `diferido` (real pero fuera de alcance → pendiente), `escalado` (sensible o desacuerdo sin evidencia → usuario decide).
7. **Corregir** confirmados en alcance; volver a probar; re-revisión solo si aplica el presupuesto.
8. **Informe único** al usuario: formato "Entregable" de AGENTS.md + sección "Revisión independiente" (jobs, hallazgos y disposición, pruebas, límites). Actualizar el registro con el estado final.

## Invocación (sin copiar/pegar)
El esfuerzo se fija **en cada llamada**, nunca en la configuración compartida del repo ni en la global de Codex (que el usuario usa con su propio esfuerzo). Modelo: el de la configuración del usuario (verificado: `gpt-6.1-sol` admite `high` y `xhigh`).

**Revisión final (N1 `high`, N2 `xhigh`)**: revisor nativo de la CLI de Codex, en solo lectura y sin broker:

```powershell
Set-Location <worktree-de-la-tarea>
# N1: objetivo nativo (sin commits todavía: --uncommitted; un commit: --commit <sha>)
codex review --base origin/main -c model_reasoning_effort='"high"' -c sandbox_mode='"read-only"' *> "$env:TEMP\codex-review-<slug>.txt"
# N2: el foco va como instrucción propia que nombra el diff consolidado (commits + cambios sin commit + archivos nuevos)
$base = git merge-base origin/main HEAD
codex review -c model_reasoning_effort='"xhigh"' -c sandbox_mode='"read-only"' "Revisá en solo lectura el diff consolidado de este repo: git diff $base (commits de la rama y cambios sin commit del working tree) más los archivos sin seguimiento que liste git status --porcelain. Foco: <invariantes y riesgos a atacar>. Reportá solo hallazgos materiales con severidad, archivo:línea y evidencia." *> "$env:TEMP\codex-review-<slug>.txt"
```

`--base`, `--commit` y `--uncommitted` no admiten texto de foco (la CLI lo rechaza: "cannot be used with '[PROMPT]'").

**Consulta de plan o rescate** (`task`, solo lectura porque nunca lleva `--write`), con el runtime del plugin:

```powershell
$cc = (Get-ChildItem "$env:USERPROFILE\.claude\plugins\cache\openai-codex\codex\*\scripts\codex-companion.mjs" | Sort-Object FullName | Select-Object -Last 1).FullName
node $cc task --background --effort high "<prompt autocontenido de solo lectura>"
node $cc status <job-id> --wait --timeout-ms 240000   # repetir hasta completar
node $cc result <job-id>
node $cc status --json                                # comprobar write=false y stopReviewGate=false
```

- Opciones reales del runtime (`codex-companion.mjs --help`): solo `task` acepta `--effort` y `--background`. `review` y `adversarial-review` del runtime aceptan `--background` en el parser pero lo ignoran y no aceptan `--effort`; por eso la revisión final usa `codex review` de la CLI.
- Las revisiones duran minutos: correrlas con la salida redirigida a un archivo y en segundo plano del arnés (`run_in_background`); **nunca** cortar su salida con `| Select-Object -First N` (mata el cliente y deja el job en `running`). Los ids de `task` salen de `%TEMP%\codex-companion\<repo>-<hash>\jobs\*.json` (campos `id`, `kind`, `status`, `write`).
- Brokers: `task --background` deja un broker (`app-server-broker.mjs serve`) que cierra el hook `SessionEnd` del plugin `codex`, habilitado a nivel de proyecto en `.claude/settings.json`. Si al cerrar la tarea queda alguno de la sesión propia, cerrarlo por su carpeta de `codex-companion`, nunca uno ajeno.

Los slash commands `/codex:review` y `/codex:adversarial-review` son solo del usuario; Claude usa la CLI o el runtime directamente. Los ids de job se anotan en el registro tal cual.

## Registro
Fuera del repo: `D:\git\_agent-coord\theburyproject1\reviews\` (`INDEX.md`, `PLANTILLA-TAREA.md`, un archivo por tarea). Cada tarea registra: tarea, worktree/rama/HEAD base, nivel, jobs (id, tipo, `write`, estado, veredicto), tabla de hallazgos (ID, severidad, archivo:línea, afirmación de Codex, evidencia de Claude, estado), pruebas, estado final.
