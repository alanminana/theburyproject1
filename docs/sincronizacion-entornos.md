# Sincronización entre GitHub, Windows y Ubuntu

## Los dos entornos

El propietario lo decidió el 2026-12-25: hay dos entornos permanentes y ninguna copia suelta que confunda o quede desfasada (AGENTS.md → «Entornos»).

| Entorno | Qué tiene | Dónde | Versión |
|---|---|---|---|
| Desarrollo y pruebas (Windows) | El código | `D:\git\theburyproject1`, en `main` y limpio | `main`, por fast-forward |
| | La instancia de pruebas, la única en marcha | Worktree `D:\git\theburyproject1-previsualizacion-ngrok`, puerto 18787, base `TheBuryNgrok_Preview` con datos sintéticos. Se publica por ngrok con autenticación básica | `main`, después de cada fusión que cambie la aplicación |
| | La base del lanzador local | `TheBuryProjectDb`. Se conserva. `iniciar-erp-local.ps1` también usa el puerto 18787, así que no puede correr mientras corre la instancia de pruebas | Sus migraciones, solo con autorización |
| Producción (servidor Ubuntu con Docker) | La instalación | El servidor (T11b y T12, pendientes del equipo) | La que autorice el propietario, con un respaldo previo |

No son entornos y también se conservan:

- la coordinación de agentes, en `D:\git\_agent-coord`;
- los worktrees de los lanzadores: `D:\git\theburyproject1-base`, que se pone al día solo, y `D:\git\theburyproject1-agent-e1`;
- los respaldos, en `D:\respaldos-erp`, el único lugar para guardarlos.

### Lo temporal

Cada tarea crea solo lo que necesita y lo retira al cerrar, en la misma sesión:

| Qué | Nombre | Se retira |
|---|---|---|
| Worktree y rama | `D:\git\theburyproject1-t-<slug>`, `task/<slug>` | Al fusionar o al abandonar la tarea |
| Clon de base | `TheBury_<slug>` | Al terminar su QA |
| Instancia de QA | En un puerto propio, distinto del 18787 | Al terminar su QA, por su PID |
| Archivos de trabajo | El scratchpad de la sesión o `D:\tmp\<slug>` | Al cerrar la tarea. Lo que haya que conservar va a `docs/` o a `D:\respaldos-erp` |

No se crean previsualizaciones permanentes. Si el propietario quiere ver una rama antes de fusionarla, se levanta una temporal y se retira al fusionar. Se hace con `scripts\previsualizacion-erp.ps1 -Ref origin/task/<rama>`, con su propio `-Worktree`, `-Base` y `-Puerto`.

### Pasar la instancia de pruebas a `main`

Hay que hacerlo después de cada fusión que cambie lo que ejecuta la aplicación: código, vistas, `wwwroot`, migraciones o configuración. Las fusiones que solo tocan `docs/`, las pruebas, `.github/`, `scripts/`, la configuración de agentes o los `.md` de la raíz (`AGENTS.md`, `CLAUDE.md`) no lo necesitan. Los `.md` de otras carpetas sí cuentan, porque la aplicación puede leerlos, como `terminos/`.

```powershell
# Desde el checkout principal, ya en main
$p = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', 'scripts\previsualizacion-erp.ps1',
       '-Worktree', 'D:\git\theburyproject1-previsualizacion-ngrok', '-Base', 'TheBuryNgrok_Preview', '-Puerto', '18787')
powershell @p -Accion Detener
powershell @p -Accion Preparar -Ref origin/main -SinDatos
$env:Fiscal__CriterioV2Desde = '2026-12-15T18:05:41Z'   # siempre la misma fecha (docs/cierre-final/previsualizacion.md)
powershell @p -Accion Iniciar
```

- `Detener` solo detiene el ERP. El túnel de ngrok sigue en marcha y la dirección no cambia.
- Un agente lanza `Iniciar` con `Win32_Process.Create`, para que la instancia no dependa de su sesión.
- `Preparar` pide 4 GB libres. Lo que lo frena está en `docs/cierre-final/previsualizacion.md`.

### Comprobar los dos entornos

Se hace al cerrar cada tanda.

```bash
cd D:/git/theburyproject1 && git fetch -q origin
# 1. El código: esperado «0 0»
git rev-list --left-right --count origin/main...main
# 2. La instancia de pruebas: la versión compilada contra main, sin contar lo que la aplicación no ejecuta
v=$(powershell -NoProfile -Command "(Get-Item D:\git\theburyproject1-previsualizacion-ngrok\bin\preview\TheBuryProyect.dll).VersionInfo.ProductVersion" | tr -d '\r'); sha=${v##*+}
git diff --quiet "$sha" origin/main -- . ':!docs' ':!TheBuryProyect.Tests' ':!.github' ':!.claude' ':!.agents' ':!.codex' ':!.impeccable' ':!e2e*' ':!scripts' ':(exclude,glob)*.md' \
  && echo "pruebas al día" || echo "pruebas DESFASADA: pasarla a main"
# 3. Nada suelto: el principal, -base, -agent-e1, la instancia de pruebas y los worktrees de tareas abiertas
git worktree list
```

```powershell
# Bases: TheBuryProjectDb, TheBuryNgrok_Preview y los clones de tareas abiertas
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -h -1 -W -Q "SET NOCOUNT ON; SELECT name FROM sys.databases WHERE database_id > 4"
# ERP en marcha: la instancia de pruebas y las de QA de tareas abiertas
Get-CimInstance Win32_Process -Filter "Name='dotnet.exe'" | Where-Object CommandLine -match 'TheBuryProyect.dll' | Select-Object ProcessId, CommandLine
```

Si aparece algo que no figura en esta página:

- si es de la tarea, se retira;
- si no, se informa al propietario y no se toca.

## Qué se sincroniza y qué no

| Elemento | Fuente de verdad | Cómo llega al resto |
|---|---|---|
| Código, migraciones, scripts, documentación | **`origin/main` en GitHub** | `git` (solo fast-forward) |
| Esquema de cada base | Las migraciones del código | Windows: manual y autorizado · Ubuntu: `migrate` dentro de `install.sh` |
| Datos | Cada instalación tiene los suyos | **No se sincronizan.** Se mueven solo con respaldo y restauración autorizados |
| `.env`, `backup-offsite.env`, claves | Cada servidor + custodia externa | Nunca por Git ([operacion-servidor-ubuntu.md](operacion-servidor-ubuntu.md) §3.2) |
| user-secrets, `.claude/settings.local.json` | Cada equipo de desarrollo | Nunca por Git |

## Flujo

```text
rama en un worktree ──push──> PR en GitHub ──CI verde──> main
                                                          ├─ Windows: instancia de pruebas a main (después de cada fusión)
                                                          └─ Ubuntu:  respaldo → git pull --ff-only → install.sh --yes
```

1. **Se cambia código solo en Windows**, en una rama de un worktree propio. El checkout principal queda en `main` y limpio.
2. **Se integra solo por PR**, con los checks del commit final aprobados.
3. **Windows**: después de la fusión, la instancia de pruebas pasa a `main` («Pasar la instancia de pruebas a `main`», arriba). Integrar no actualiza ninguna instancia en ejecución: se hace en ese paso, al cerrar la tanda.
4. **Ubuntu** se actualiza cuando se decide desplegar ([operacion-servidor-ubuntu.md](operacion-servidor-ubuntu.md) §2). **Integrado no significa desplegado.**
5. En el servidor **no se edita ni se hace commit**. Un arreglo urgente también pasa por PR.

## Comprobar que las tres partes coinciden

```powershell
# GitHub
git ls-remote origin refs/heads/main
# Windows (en el checkout principal)
git fetch origin; git rev-list --left-right --count origin/main...HEAD      # esperado: 0  0
(Get-Item bin\Debug\net10.0\TheBuryProyect.dll).VersionInfo.ProductVersion  # commit realmente compilado
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\iniciar-erp-local.ps1 -SoloVerificar
```

```bash
# Ubuntu
git rev-parse HEAD
cat .deploy-state/theburyproject/current-image          # AAAAMMDD-<commit> de lo desplegado
docker inspect --format '{{.Config.Image}}' "$(docker compose ps -q app)"   # lo que está corriendo
```

`git rev-parse HEAD` indica el código **descargado**; la imagen indica el **desplegado**. Si difieren, hubo `pull` sin despliegue o un rollback.
Una imagen terminada en `-dirty` se construyó con cambios sin commit: no usarla en producción.

## Registro de despliegues

El servidor guarda `.deploy-state/<proyecto>/releases.log`, que **se pierde con el servidor**. Anotar además fuera de él, tras cada despliegue:
fecha, commit, imagen, cantidad de migraciones, resultado de la verificación y fecha del paquete de recuperación generado.

## Errores que ya ocurrieron

- Ejecutar el ERP local desde una rama atrasada: la DLL podía ser del día y el código de semanas antes. Mirar el commit, no la fecha.
- Tener la base con migraciones que el código no conoce, o al revés. El lanzador se niega en ambos casos.
- `docker compose up` sin `ERP_IMAGE` en el servidor ([operacion-servidor-ubuntu.md](operacion-servidor-ubuntu.md) §0).
