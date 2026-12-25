# CI / quality gates

Este documento describe el workflow `.github/workflows/ci.yml`: que valida, que bloquea el merge,
como reproducirlo en local y como interpretar un fallo. **No incluye despliegue automatico** (eso
es un bloque separado, pendiente).

Tarea relacionada pero **completamente separada**: hay una validacion funcional en curso (tests,
`Services/DocumentoClienteService.cs`, `Services/CotizacionPdfService.cs`, `docs/validacion-funcional.md`)
con cambios sin commit. Este bloque de CI no toco ninguno de esos archivos.

## CI antes de este cambio

| Workflow | Trigger | Restore | Build | Test | Docker | Seguridad |
|---|---|---|---|---|---|---|
| `ci.yml` | `push` a `main`, `pull_request` | `dotnet restore` del csproj de tests | `dotnet build -c Release` | `dotnet test` + TRX como artifact | No | No |
| `playwright.yml` | `push`/`pull_request` a `main`/`master` | `npm ci` | - | `npx playwright test` (E2E navegador) | No | No |

`ci.yml` ya tenia, sin commitear, un cambio previo de otra tarea (`dotnet-version: '8.0.x'` →
`'10.0.x'`) que se preservo y quedo subsumido por el cambio a `global-json-file` (ver mas abajo).
No habia: cache de NuGet, Docker build, validacion de Compose, EF migrations check, secret
scanning, ni auditoria de dependencias.

## CI final

```text
push a main / pull_request
        │
        ├── build-test (ubuntu) ─── restore → build (Release) → test (TRX) → EF pending-model-changes → auditoria .NET
        ├── docker-build (ubuntu) ── docker build (sin push) → inspeccion de archivos → Trivy (imagen)
        ├── frontend-css (ubuntu) ── el tailwind.css versionado coincide con su fuente
        ├── compose-validate (ubuntu) ── docker compose config --quiet (normal / dev / tools / monitoring) → pruebas de scripts de instalacion, despliegue, respaldo y monitor
        ├── network-security (ubuntu) ── firewall/CA/Tailscale con Docker efimero y el bootstrap real
        ├── secret-scan (ubuntu) ── gitleaks sobre los commits NUEVOS del push/PR
        └── windows-scripts (windows, obligatorio en el workflow) ── pruebas simuladas de scripts/install/*.ps1

push a main / workflow_dispatch (windows-paridad.yml)
        └── build-test-windows (windows, informativo, no bloquea) ── restore → build → test
```

Los siete jobs de `ci.yml` corren en paralelo (no hay dependencias `needs` entre ellos): ningun gate espera a
otro innecesariamente. Los cinco obligatorios de `main` son `build-test`, `docker-build`, `compose-validate`, `secret-scan` y `test`
(este ultimo, de `playwright.yml`).

Workflows aparte, que se disparan por las rutas que tocan: `host-independence` (instalacion limpia de punta a punta con `install.sh`,
cierre del credito, verificadores, cron, preflight real, persistencia, reinicios y restauracion), `backup-dr-rotacion`, `backup-offsite-sftp`,
las cuatro suites SQL (`fin-dev-sqlserver`, `fin-s-002-sqlserver`, `sec-configurar-venta-sqlserver`, `sec-superadmin-sqlserver`) y
`pr75-mora-visual`. `regresion-manual` se lanza a mano (suite `todo` antes de fusionar una tanda con riesgo).

## Jobs

| Job | Objetivo | Bloquea merge |
|---|---|---|
| `build-test` | Restore + build Release + tests + chequeo de migraciones EF + auditoria de dependencias .NET | Si |
| `docker-build` | Construye la imagen del `Dockerfile` existente, inspecciona su contenido y la escanea con Trivy | Si |
| `compose-validate` | Valida sintaxis de `docker-compose.yml` (+ overlay dev, profile `tools`, monitoring) y corre las pruebas de scripts sin Docker real: respaldo (`test-hardening.sh` y afines), lector del `.env` con la sintaxis de Compose (`scripts/lib/test-dotenv.sh`), preflight (`test-preflight-*.sh`, incluido `test-preflight-instalacion.sh`), instalador (`test-install.sh`), `verificar-servidor.sh`, `cerrar-credito-inicial.py`, monitor (`test_monitor.py`, `test_status_chain.py`, `test-instalar-instancia.sh`, `test-instalar-servicio.sh`) | Si |
| `frontend-css` | `npm run css:check`: el CSS compilado de Tailwind coincide con su fuente | Si en el workflow |
| `secret-scan` | Detecta secretos nuevos en los commits del push/PR (no re-escanea todo el historial) | Si |
| `build-test-windows` | Paridad informativa en Windows (build + tests .NET), en `windows-paridad.yml`. Corre en cada push a `main` y a pedido (`workflow_dispatch`), no en las PR: repite la suite completa (~25 min de runner). Para un cambio sensible a Windows (rutas, cultura, procesos), lanzarlo a mano sobre la rama. Vive aparte de `ci.yml` para que lanzarlo a mano no re-emita los checks obligatorios (`secret-scan` con otro rango de commits) sobre el SHA de una PR | No (no es check obligatorio) |
| `windows-scripts` | Pruebas simuladas de los scripts de Windows (acceso, `Check-ErpHealth`, instalador, CA) y del lanzador local (28 casos, desde el 2026-11-27; usa el SDK de `global.json`) | **Si en el workflow** (sin `continue-on-error`); en la rama protegida solo si se agrega a los required checks |
| `network-security` | P-05: firewall/CA/Tailscale con Docker efimero; desde el 2026-11-27, falla cerrada y vigilancia del firewall con el bootstrap y el systemd reales del runner (reinicia Docker; limite 25 min). Evaluacion para exigirlo: [ci-checks-obligatorios-evaluacion.md](ci-checks-obligatorios-evaluacion.md) | Falla el workflow; no esta en los required checks |

### Checks obligatorios e informativos (2026-11-14)

Evidencia: historial de `ci.yml` del 12 al 14-11-2026 (60 corridas; 59 y 54 con resultado en cada job).

| Job | Corridas con resultado | Verdes | Duracion | Decision |
|---|---|---|---|---|
| `windows-scripts` | 59 | 59 | 25-70 s (limite 10 min) | **obligatorio**: se quito `continue-on-error`. Las 4 pruebas terminan con `exit 1` ante un fallo, asi que el paso falla de verdad |
| `build-test-windows` | 54 | 54 | 8,7-14,5 min (limite 20 min) | **sigue informativo**: sin fallos, pero el runtime productivo es Linux y la duracion deja poco margen contra el timeout; un `timeout` del runner no debe frenar fusiones |

Que cada job sea confiable tambien depende de que no necesite el host: `windows-scripts` solo usa dobles de prueba
(sin Docker, WSL, Hyper-V ni credenciales; la unica red es la descarga del SDK) y corre en Windows PowerShell 5.1 y en `pwsh`. Las mediciones de la
tabla son anteriores a sumar el SDK y el lanzador. Lo que **si** depende del host
(ruta `wsl.exe` -> `monitor-status`, `curl.exe --resolve`, SSH real a un servidor remoto, Hyper-V, SQL/Caddy reales) no esta en CI:
queda en `docs/monitoreo-validacion.md` y en `docs/p08-check-erphealth.md` como validacion pendiente del servidor definitivo.

La proteccion de `main` exige hoy `build-test`, `docker-build`, `compose-validate`, `secret-scan` y `test`. Quitar
`continue-on-error` hace que `windows-scripts` ponga el workflow en rojo, pero **no** lo vuelve condicion del merge:
eso requiere agregarlo a los required checks (decision del propietario; no se modifico la proteccion).

## .NET / SDK

- `global.json` fija `10.0.405` con `rollForward: latestPatch`.
- El workflow usa `actions/setup-dotnet@v6` con `global-json-file: global.json` (no una version
  generica como `'10.0.x'`): el SDK que se instala siempre es el que exige `global.json`, sin
  drift silencioso.
- Un paso `dotnet --info` deja registrada la version efectiva en el log de cada corrida.
- Verificado en local: `dotnet --info` reporta `10.0.405`, coincide con `global.json`.

## Tests

- Comando: `dotnet test TheBuryProyect.Tests/TheBuryProyect.Tests.csproj -c Release --no-build --logger "trx;LogFileName=test-results.trx" --results-directory ./TestResults`
- Release: si (build previo en Release, `--no-build` en el test para no recompilar).
- TRX: si, subido como artifact `test-results` (14 dias de retencion).
- Gate real: el **exit code** de `dotnet test` (falla si `Failed > 0`). El resumen Total/Passed/Failed/Skipped
  en `GITHUB_STEP_SUMMARY` se parsea del TRX (`Skipped = Total - Passed - Failed`, mas robusto que
  depender de un atributo de contador que no siempre viene poblado) y es solo informativo, no un
  segundo gate con un numero fijo.
- Resultado local (2026-09-22, antes de estos cambios de CI, sin tocar tests): **4965 total, 4963
  passed, 0 failed, 2 skipped**, ~2m46s. Estos numeros **no** se hardcodean en el workflow; crecen
  con el tiempo. Los 2 skipped son `ClienteAptitudPunitorioE2ESeedRunner.Limpiar`/`.Sembrar`
  (runners de seed E2E, se saltan intencionalmente fuera de un entorno E2E real).
- No se atribuye a esta tarea ninguna correccion de tests: la suite se ejecuto tal cual estaba,
  incluyendo los cambios sin commitear de la tarea de validacion funcional concurrente.

## Docker

- Build: `docker/build-push-action@v7` sobre el `Dockerfile` **existente**, sin modificarlo.
- Tag CI: `theburyproject/erp:ci-<sha>`.
- Push: no. `push: false`, `load: true` (la imagen queda solo en el runner para inspeccionarla).
- Secretos de build: ninguno. El `Dockerfile` no requiere ningun build-arg — `dotnet publish` no
  toca la base de datos (las migraciones las aplica el servicio `migrate` en runtime, no el build).
  Verificado: `docker build .` completa sin pasar ningun `--build-arg`.
- Inspeccion de imagen: se exporta el filesystem (`docker export | tar -tf -`, sin ejecutar el
  entrypoint de la app) y se busca `.env`, `*.bak`, `.git`, `backup-offsite.env`, `secrets.json`,
  `appsettings.Development.json`. Defensa adicional, no reemplaza el secret scanning del repo.
- Scan de imagen: Trivy `0.36.0` (version fijada, no `latest`), dos pasadas:
  - Reporte completo (`CRITICAL,HIGH`, OS + libreria), no bloqueante — visibilidad total.
  - Gate: solo `CRITICAL` en paquetes de aplicacion (.NET/NuGet), `ignore-unfixed: true` (no
    bloquea por CVEs sin fix disponible). Los hallazgos de paquetes de SO **no bloquean** en este
    bloque porque no se modifica el `Dockerfile`/imagen base para resolverlos (eso implicaria
    tocar el Dockerfile, fuera de alcance). Ver "Pendientes".

## Compose

- Archivos validados: `docker-compose.yml`, `docker-compose.yml + docker-compose.dev.yml`,
  `docker-compose.yml` con `--profile tools`, `docker-compose.monitoring.yml` (standalone, sin
  secretos del ERP).
- Variables sinteticas: `.env` temporal en `$RUNNER_TEMP` generado desde `.env.example`
  reemplazando `CHANGE_ME` por `CI_SYNTHETIC_VALUE_DO_NOT_USE_1234`; se borra al final del job
  (`if: always()`), nunca se commitea ni se sube como artifact.
- `docker compose config` corre con `--quiet` (valida y no vuelca la configuracion resuelta a los
  logs, evitando exponer variables interpoladas).
- Resultado local: las 4 validaciones pasan (`OK base`, `OK dev`, `OK tools`, `OK monitoring`).

## EF

- Comando: `dotnet ef migrations has-pending-model-changes --project TheBuryProyect.csproj` (EF
  Core 10 / `dotnet-ef` 10.0.12, instalado como global tool pinneado a esa version en el job).
- No requiere SQL Server real: compara el modelo compilado contra el snapshot de la ultima
  migracion.
- Estado local verificado: **"No changes have been made to the model since the last migration."**
  (0 pending). El numero de migraciones existentes (~106) no se usa como condicion del gate; el
  gate es la alineacion modelo/migraciones, no un conteo.

## Secret scanning

- Herramienta: gitleaks `v8.30.1`, binario oficial descargado por version fija desde GitHub
  Releases (sin `curl | bash`; se descarga el tarball, se extrae y se ejecuta el binario
  directamente).
- Alcance: **solo los commits nuevos** de este push/PR —
  `gitleaks git --log-opts="<base>..<head>"` (PR: base/head del PR; push: `before..sha`, con
  fallback a `sha~1..sha` si `before` es todo-ceros, primer push de una rama).
- Historico conocido: hay una contrasena de administrador de desarrollo expuesta historicamente en
  el repo (detallado en `docs/secretos-produccion.md`, commit `4bdd461` entre otros). **No se
  reescribio el historial y no se muestra el valor en ningun lado.** Al acotar el scan al rango de
  commits nuevos, ese secreto historico queda fuera del rango escaneado y **no bloquea CI**.
  Verificado localmente (gitleaks vía Docker, `--redact`): escanear el commit `4bdd461` en
  aislamiento con las reglas por defecto no lo marca como hallazgo (es una contrasena reutilizada
  con formato generico, no un token/API-key/clave privada reconocible por patron) — es una
  limitacion conocida de la deteccion por patrones, no del alcance del workflow. La rotacion de esa
  credencial sigue siendo una tarea operativa separada (ver "Secretos historicos" abajo); CI no la
  resuelve.
- Nuevos leaks: cualquier secreto con formato reconocible (token, API key, clave privada,
  connection string con credenciales embebidas, etc.) introducido en los commits nuevos **bloquea
  CI** (`--exit-code 1`).
- Politica de fallo: bloquear siempre que gitleaks encuentre un hallazgo en el rango de commits
  nuevos. No hay allowlist/baseline con el valor del secreto historico (evita agregarlo en texto
  plano al repo); en su lugar, el scan simplemente no llega a esos commits.

### Secretos historicos (accion pendiente, fuera de CI)

La contrasena de administrador de desarrollo expuesta historicamente sigue pendiente de
**rotacion en cada cuenta donde se haya reutilizado**. CI no soluciona una credencial ya
comprometida; esto es una accion operativa aparte (ver `docs/secretos-produccion.md`). No se
reescribe el historial de Git como parte de este bloque.

## Dependencias .NET

Auditoria con `dotnet list package --vulnerable --include-transitive --format json` sobre
`TheBuryProyect.csproj` y `TheBuryProyect.Tests/TheBuryProyect.Tests.csproj`, contra el feed de
NuGet configurado. No actualiza ningun paquete.

| Package/advisory | Tipo | Severidad | Gate |
|---|---|---|---|
| (sin hallazgos al momento de este cambio, 2026-09-22) | - | - | - |

Politica: `Critical`/`High` bloquean CI; `Moderate` se registra para revision; `Low` solo se
informa. La tabla real de cada corrida queda en `GITHUB_STEP_SUMMARY` y como artifact
`dotnet-dependency-audit` (JSON crudo por proyecto). Verificado en local: ambos proyectos, sin
paquetes vulnerables.

## Container scan

- Herramienta: Trivy, action `aquasecurity/trivy-action@0.36.0` (version fijada).
- Findings: se registran todos (`CRITICAL,HIGH`, OS + libreria) en el log del job, sin bloquear.
- Criterio de bloqueo: solo `CRITICAL`, solo paquetes de aplicacion (.NET/NuGet), solo con fix
  disponible (`ignore-unfixed: true`). Paquetes de SO se informan pero no bloquean en este bloque
  (requeriria tocar el `Dockerfile`/imagen base, fuera de alcance). No hay allowlist de
  excepciones definida todavia; si aparece un finding que se decide aceptar, la excepcion debe
  documentarse aqui con motivo y fecha de revision (no como una lista gigante sin contexto).

## Workflow security

- `permissions: contents: read` a nivel de workflow (minimo privilegio; ningun job necesita
  `write`, `packages: write` ni `id-token: write` porque no hay publicacion/deploy en este bloque).
- Actions de terceros usadas (todas con version fijada, no rangos flotantes ni `latest`):

  | Action | Version | Uso |
  |---|---|---|
  | `actions/checkout` | `v7` | Checkout del repo |
  | `actions/setup-dotnet` | `v6` | Instala el SDK segun `global.json` |
  | `actions/cache` | `v6` | Cache de paquetes NuGet |
  | `actions/upload-artifact` | `v7` | Sube TRX y reportes de seguridad |
  | `docker/setup-buildx-action` | `v4` | Builder de Docker Buildx |
  | `docker/build-push-action` | `v7` | Build de la imagen (sin push) |
  | `aquasecurity/trivy-action` | `0.36.0` | Scan de vulnerabilidades de la imagen |

  Todas son oficiales/mantenidas por el proveedor del ecosistema respectivo (GitHub, Docker,
  Aqua Security). `gitleaks` no se usa como Action de terceros: se descarga el binario oficial
  pinneado por version desde GitHub Releases y se ejecuta directamente, evitando una dependencia
  de licencia de la Action oficial.
- Forks: el workflow no usa `pull_request_target` ni requiere secretos productivos para correr
  (todo el bloque — build, test, Docker, Compose, seguridad — usa datos sinteticos o ninguno), asi
  que puede correr igual sobre PRs de forks sin exponer nada.
- Secrets: no se usa ningun secret de GitHub Actions (`secrets.*`) en este workflow.
- Logs: ningun paso imprime `.env` real, passwords, tokens ni connection strings reales (el
  `.env` de Compose es sintetico y se genera/borra dentro del job; `docker compose config` corre
  con `--quiet`). No se usa `set -x` alrededor de datos sensibles.

## Artifacts

| Artifact | Contenido | Retencion | Datos sensibles excluidos |
|---|---|---|---|
| `test-results` | `*.trx` de la suite de tests | 14 dias | No hay datos de runtime/DB en el TRX |
| `dotnet-dependency-audit` | JSON de `dotnet list package --vulnerable` por proyecto | 14 dias | No contiene secretos, solo nombres/versiones de paquetes |

No se sube el `.env` sintetico de Compose, ni la imagen Docker, ni binarios de produccion.

## Required checks recomendados

Nombres exactos de job para configurar como required checks en la proteccion de rama (no se
modifico la configuracion del repositorio; esto es solo la recomendacion documentada):

```text
build-test
docker-build
compose-validate
secret-scan
test            # workflow "Playwright Tests"
```

Son cinco los checks obligatorios vigentes en `main` (verificado con `gh api repos/:owner/:repo/branches/main/protection/required_status_checks`).

`build-test-windows` **no** deberia ser required check (es informativo; desde el 2026-12-25 vive en `windows-paridad.yml` y no corre en las PR).

## Politica de integracion por tandas

Cada push a una rama con PR abierta dispara `ci.yml` y `playwright.yml` completos. Para reducir minutos sin tocar gates: pruebas focalizadas locales, commits locales intermedios (permitidos), una revision de Codex por tanda, **una PR por tanda compatible** (planificada de antemano y amplia, con varios modulos compatibles cuando sea viable; sin PR por agente, modulo, correccion menor ni solo documental), suite completa solo en el CI (en local, solo las excepciones de AGENTS.md → Validación), y un unico push de la tanda consolidada y validada (mientras corre el CI se avanza en tareas independientes); excepciones: vulnerabilidad urgente, bloqueo operativo, cambios con rollback independiente y cambios de directivas pedidos por el propietario; el CI completo corre sobre el commit final. Los cinco checks obligatorios nunca se omiten y, si cambia el commit, se esperan los del nuevo SHA. Procedimiento y diagnostico de fallos: `.claude/skills/integracion-por-tandas/SKILL.md`; autorizaciones: `AGENTS.md`.

## Optimizacion de tiempos

### Aplicado el 2026-12-25

Medicion previa (PR #445, dos corridas): unos 40 min de reloj por push. El camino critico era `fin-dev-sqlserver` (37 min), despues
`playwright.yml` (~25 min con todos sus pasos), `build-test` (24,5 min) y `build-test-windows` (~25 min, repitiendo la suite).

| Cambio | Causa medida | Efecto |
|---|---|---|
| Las colecciones seriales HTTP arrancan primero (`ColeccionesSerialesPrimero`, `[assembly: TestCollectionOrderer]`) | En el runner hay 4 hilos; con el orden por defecto `HttpIntegration.4` (67 clases, en serie y en orden alfabetico) arrancaba en el minuto 8 y corria sola los ultimos 7 de los 21 minutos de pruebas | Junto con el reparto: en local (18 nucleos) la suite completa paso de 15:14 a 12:22, sin fallas (13.050 pruebas) |
| Reparto de las clases HTTP pesadas entre las cuatro particiones | `.4` tenia `AutorizacionPorRolCajaVentaMercadoLibre`, `PerfilesPorRolQa` y `RolesReservados`: 5,3 min seguidos aun en una maquina de 18 nucleos | Las cuatro particiones quedan en ~5,3 min de trabajo serial cada una (antes `.4` tenia 7,7 y `.1` 2,9); se movieron 7 clases |
| La factory de pruebas hashea las claves con 1 iteracion (`PasswordHasherOptions`) | Identity usa PBKDF2 de 100.000 iteraciones en cada alta de usuario: las tres clases de arriba bajaron de 5,2 a 3,0 min solo con esto | Menos CPU en toda la suite; produccion no cambia |
| `build-test-windows` pasa a `windows-paridad.yml`: push a `main` y `workflow_dispatch` (propuesta 2) | Informativo y repetia las 13.048 pruebas en cada push de PR. No se agrega `workflow_dispatch` a `ci.yml`: re-emitiria `secret-scan` sobre el SHA de una PR mirando solo el ultimo commit | ~25 min de runner menos por push |
| `fin-dev-sqlserver` en cuatro jobs: RCSI 0/1 por mitad A/B (`sqlserver-concurrencia (0, A)`, etc.) | 23 invocaciones de `dotnet test` en serie, cada una con su arranque | De 37 min a la mitad; cada mitad conserva sus verificaciones «no omitidos» |

Sin cambios: los cinco checks obligatorios, sus nombres y lo que verifican. La duracion real se mide en la primera PR posterior.

Queda abierto en las pruebas .NET: la primera prueba de cada grupo HTTP tarda ~7 min en local (3 a 8 en el CI) y todas terminan
cuando se vacian las ~600 colecciones cortas. No es el arranque del host (sacar el contexto de sincronizacion en `CreateHost` no
cambio nada, 12:49): la hipotesis es que cada `await` de esas pruebas vuelve a la cola de xUnit 2.5 (algoritmo agresivo,
`maxParallelThreads` = nucleos) detras de todas las colecciones activas. Probarlo exige tocar la concurrencia de toda la suite
(`maxParallelThreads` o actualizar xUnit a 2.8+ con `parallelAlgorithm`), con el antecedente de inanicion de CPU registrado en
`HttpIntegrationCollection`: va en un lote propio, medido.

Siguiente candidato: `playwright.yml` (~25 min, check `test`). Sus pasos largos son gates (recorrido CSP por roles y navegadores 6,7 min,
suite E2E 5,6 min, harness 3,3 min); sacarlos del job obligatorio debilitaria el control. Lo que queda sin tocar gates: superponer la
compilacion de `TheBuryProyect.Tests` (3 min) con el build de la imagen (3,6 min) y reusar la cache `type=gha` de `docker-build`
(propuestas 3 y 4).

### Propuestas (2026-11-14)

Auditoria de `ci.yml` y `playwright.yml` (2026-11-14). Ya existen: `concurrency` con `cancel-in-progress`, cache NuGet, cache `type=gha` de Docker en `docker-build`. Ninguna propuesta se aplica sin evaluarla; las que cambian cuando corre un check requerido deben preservar un estado verde real (un check requerido que no corre queda `Pending` y bloquea el merge).

| # | Propuesta | Ahorro estimado | Riesgo / condicion |
|---|---|---|---|
| 1 | `playwright.yml`: cache de `~/.npm` (`setup-node` con `cache: npm`) y de browsers de Playwright (`~/.cache/ms-playwright`, clave por `package-lock.json`) | 1-3 min por corrida | Bajo; no toca checks requeridos |
| 2 | **Aplicada el 2026-12-25.** `build-test-windows` (informativo, 8,7-14,5 min, `continue-on-error`): correrlo solo en `push` a `main` y `workflow_dispatch`, no en cada PR | 9-14 min de runner por push de PR | Bajo: no es check requerido; se pierde paridad Windows en PR |
| 3 | `playwright.yml`: cache de capas Docker de la imagen `app` (`type=gha`) en lugar de `compose up --build` sin cache | varios min | Medio: ajustar el overlay compose |
| 4 | `playwright.yml` recompila `TheBuryProyect.Tests` en Release aunque `ci.yml` ya lo hizo: compartir `obj/bin` por cache con clave por `hashFiles` de fuentes, o unir en un workflow con `needs` | 1-2 min | Medio: workflows distintos |
| 5 | Particionar los tests .NET en 2 jobs paralelos con `--filter` | segun suite (~6000 tests) | Medio: nuevos nombres de job obligan a actualizar la proteccion de `main` (consulta previa) |
| 6 | `paths-ignore` para `docs/**` y `*.md` | evita CI completo en PRs documentales | **Alto**: requiere un job "gate" que siempre reporte los cinco nombres; consulta previa por tocar la proteccion de `main` |
| 7 | PRs en Draft sin CI (`draft == false` + `ready_for_review`) | elimina corridas durante el desarrollo | **Alto**: mismo problema de checks pendientes; la politica de tandas (un push por tanda) logra casi lo mismo sin tocar workflows |

Recomendacion: aplicar primero 1 y 2 (bajo riesgo, en una PR propia) y decidir 5-7 con el propietario. La 2 se aplico el 2026-12-25 (ver arriba).

## Ejecucion local

```bash
# .NET
dotnet restore TheBuryProyect.Tests/TheBuryProyect.Tests.csproj
dotnet build TheBuryProyect.Tests/TheBuryProyect.Tests.csproj -c Release --no-restore
dotnet test TheBuryProyect.Tests/TheBuryProyect.Tests.csproj -c Release --no-build \
  --logger "trx;LogFileName=test-results.trx" --results-directory ./TestResults

# EF: pending model changes (requiere `dotnet tool install --global dotnet-ef --version 10.0.12`)
dotnet ef migrations has-pending-model-changes --project TheBuryProyect.csproj

# Auditoria de dependencias
dotnet list TheBuryProyect.csproj package --vulnerable --include-transitive --format json --output-version 1

# Docker build (sin push)
docker build -t theburyproject/erp:ci-local .

# Compose (con .env sintetico, nunca el .env real)
ENV_FILE=$(mktemp)
sed 's/CHANGE_ME/CI_SYNTHETIC_VALUE_DO_NOT_USE_1234/g' .env.example > "$ENV_FILE"
docker compose --env-file "$ENV_FILE" -f docker-compose.yml config --quiet
docker compose --env-file "$ENV_FILE" -f docker-compose.yml -f docker-compose.dev.yml config --quiet
docker compose --env-file "$ENV_FILE" -f docker-compose.yml --profile tools config --quiet
docker compose -f docker-compose.monitoring.yml config --quiet
rm -f "$ENV_FILE"

# Secret scan (gitleaks, solo el ultimo commit como ejemplo)
docker run --rm -v "$PWD:/repo" -w /repo ghcr.io/gitleaks/gitleaks:v8.30.1 \
  git --log-opts="HEAD~1..HEAD" --redact -v --exit-code 1
```

## Como interpretar un fallo

- **`build-test` falla en Build**: error de compilacion real, revisar el log del paso "Build
  (Release)". No deberia fallar por warnings (no se usa `TreatWarningsAsErrors`).
- **`build-test` falla en Test**: hay tests en rojo (`Failed > 0`). Descargar el artifact
  `test-results` para ver el TRX completo. No asumir que es un test nuevo: puede ser preexistente
  o parte del WIP de otra tarea si corre sobre una rama con cambios sin commitear (en un push/PR
  real, el checkout siempre parte de un commit, asi que esto solo aplica a corridas locales).
- **`build-test` falla en "EF Core - pending model changes"**: hay un cambio de modelo (entidad,
  propiedad, indice, etc.) sin su migracion correspondiente. Generar la migracion con
  `dotnet ef migrations add <Nombre>` antes de mergear.
- **`build-test` falla en el gate de vulnerabilidades**: algun paquete tiene un advisory
  `Critical`/`High`. Revisar la tabla en el step summary o el artifact `dotnet-dependency-audit`
  y decidir si se actualiza el paquete (fuera de alcance de este bloque, se hace aparte) o se
  documenta una excepcion explicita.
- **`docker-build` falla en "Inspeccionar contenido de la imagen"**: el build esta incluyendo un
  archivo que no deberia (revisar `.dockerignore`).
- **`docker-build` falla en el gate de Trivy**: hay una vulnerabilidad `CRITICAL` con fix
  disponible en un paquete de aplicacion (.NET/NuGet). El reporte completo (paso anterior, no
  bloqueante) tiene el detalle completo incluyendo SO.
- **`compose-validate` falla**: error real de sintaxis/referencias en algun `docker-compose*.yml`,
  o una variable requerida (`:?`) que no esta cubierta por el `.env` sintetico generado desde
  `.env.example` (si se agrega una variable requerida nueva, agregarla tambien a `.env.example`).
- **`secret-scan` falla**: gitleaks encontro un patron de secreto en alguno de los commits nuevos
  del push/PR. Revisar el log del job (gitleaks reporta archivo/linea con `--redact`, sin imprimir
  el valor); si es un falso positivo evidente, evaluarlo caso por caso, nunca commitear el secreto
  real para "probar" el workflow.

## Archivos modificados

| Archivo | Proposito |
|---|---|
| `.github/workflows/ci.yml` | Workflow de CI ampliado: SDK segun `global.json`, cache NuGet, EF migrations check, auditoria de dependencias .NET, Docker build + inspeccion + Trivy, validacion de Compose con `.env` sintetico, secret scanning de commits nuevos, `permissions`, `concurrency`, timeouts, job informativo de Windows |
| `docs/ci.md` | Este documento |

No se modifico ningun otro archivo. En particular, no se tocaron: codigo del ERP, controllers,
services, views, tests existentes, migraciones, `Program.cs`, `Dockerfile`, `docker-compose*.yml`,
`Caddyfile`, scripts de backup/monitoreo, ni `docs/validacion-funcional.md`.

## Estado

```text
VALIDADO LOCALMENTE:
  - dotnet --info -> SDK 10.0.401 (coincide con global.json)
  - dotnet restore + build -c Release -> 0 errores, 8 warnings preexistentes (no bloquean)
  - dotnet test -> 4965 total, 4963 passed, 0 failed, 2 skipped (~2m46s)
  - dotnet ef migrations has-pending-model-changes -> "No changes have been made to the model
    since the last migration."
  - dotnet list package --vulnerable --include-transitive (ambos proyectos) -> sin hallazgos
  - docker build . -> build exitoso, sin build-args, imagen generada
  - docker compose config --quiet (normal, dev, profile tools, monitoring) -> las 4 validaciones OK
  - gitleaks (binario oficial via Docker, v8.30.1) con --log-opts sobre un rango acotado -> sintaxis
    y comportamiento de "solo commits nuevos" verificados
  - YAML del workflow parseado y validado sintacticamente (PyYAML)

REQUIERE PRIMERA EJECUCION REAL EN GITHUB:
  - Los 5 jobs completos dentro de GitHub Actions (runners, permisos del token, cache real,
    Trivy Action, upload-artifact) no se ejecutaron dentro de GitHub Actions en si; se validaron
    los comandos y la logica localmente/via Docker donde fue posible.
```

## Pendientes (solo CI / quality gates)

- `git diff --check` (chequeo liviano de whitespace/marcadores de conflicto en el diff) no se
  agrego: es opcional segun el alcance pedido y el repo tiene deuda historica de estilo; se deja
  como mejora futura no bloqueante si se decide agregarlo.
- El scan de Trivy no bloquea por vulnerabilidades de paquetes de SO (solo las informa); resolverlas
  implica tocar el `Dockerfile`/imagen base, fuera de alcance de este bloque.
- No hay allowlist/baseline de excepciones de container scan todavia (no hizo falta: sin hallazgos
  Critical al momento de este cambio). Si aparece una excepcion real, documentarla aqui con motivo
  y fecha de revision en vez de crear una lista gigante.
- Tests dependientes de locale/timezone: no se detecto ninguno al ejecutar la suite completa en
  este runner (Windows, cultura `es-*`), pero no se audito exhaustivamente el codigo de tests en
  busca de dependencias implicitas de `CultureInfo.CurrentCulture`/zona horaria. Si aparecen,
  documentarlos para la tarea de validacion funcional (no se tocan tests en este bloque).
- Branch protection / required checks: no se cambio ninguna configuracion de GitHub (Settings del
  repo); la lista de checks recomendados queda documentada arriba para que se active manualmente.
- Conexion con un registry real (build-once-promote-same-image): todavia no hay registry
  configurado. Cuando exista, el paso natural es reemplazar `load: true` por `push: true` con las
  credenciales del registry como secret de GitHub Actions, y promover la misma imagen (por
  digest) a los ambientes siguientes en vez de reconstruirla. Eso pertenece al bloque de deploy,
  no a este.
- Deploy automatico: explicitamente fuera de alcance de este bloque (SSH deploy, `docker compose
  pull` de produccion, restart de servidor, push a registry, migraciones productivas).

## Confirmacion

```text
No modifique codigo funcional, tests existentes, Dockerfile, Compose, Caddy, backups, monitoreo,
VPN ni firewall.
No hice staging, commit ni push.
```

## Harness `e2e-js` y CSS compilado (2026-12-10)

- `scripts/qa/verificar-harness.js` exige, por spec, al menos las pruebas declaradas en `e2e-js/expected-tests.json`, sin specs sin registrar, omitidas, falladas ni flaky. Al agregar un spec se registra en ese archivo; ya no hay un total fijo en el workflow.
- El job `frontend-css` de `ci.yml` ejecuta `npm run css:check`. No es un check obligatorio de `main`.

## Hosts de prueba y límite de inotify en Linux (2026-12-13)

El runner de Linux admite 128 instancias inotify por usuario. Cada host de prueba que renderiza una página abre una para `wwwroot`
(`asp-append-version`) y ASP.NET no la libera al cerrarlo; `CustomWebApplicationFactory.CreateHost` lo hace al detenerse el host y
`LiberacionHostDePruebaTests` lo fija. Toda factory derivada con `WithWebHostBuilder` se libera al terminar su prueba. Si el error
reaparece, buscar hosts sin liberar: no subir el límite ni activar `DOTNET_USE_POLLING_FILE_WATCHER`.
