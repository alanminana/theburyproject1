# Actualización de seguridad .NET 10.0.16 + glibc (CVE-2026-136270): despliegue y vuelta atrás

**Estado (2026-12-11): preparado y probado en un entorno aislado. NO desplegado en ningún servidor.** Cada despliegue requiere autorización del propietario.
Procedimiento general: [operacion-servidor-ubuntu.md](operacion-servidor-ubuntu.md) §0, §2 y §5; diseño y categorías de cambio: [deploy-rollback.md](deploy-rollback.md) §14.

## 1. Qué se corrige

| Riesgo | Corrección |
|---|---|
| Runtime ASP.NET Core 10.0.13 y paquetes (CVE-2026-133289, -133298, -133299, -136581 según PR #398) | Runtime y paquetes 10.0.16, SDK 10.0.405 |
| CVE-2026-136270, glibc: `OUTPUT_CHARSET` no se limpia en programas setuid/setgid; escalada **local** de privilegios, CVSS 3.1 7.8 | `libc6`/`libc-bin` >= 2.39-0ubuntu8.13 en la imagen de la aplicación (`Dockerfile`) |

Fuentes del CVE: [Ubuntu](https://ubuntu.com/security/CVE-2026-136270) (prioridad alta; noble corregido en 2.39-0ubuntu8.13), [USN-9730-1](https://ubuntu.com/security/notices/USN-9730-1),
[NVD](https://nvd.nist.gov/vuln/detail/CVE-2026-136270) (glibc 2.2 a 2.44; aviso GLIBC-SA-2026-0033). Al 2026-12-11 el digest `aspnet:10.0` de MCR trae todavía 8.12,
por eso el `Dockerfile` actualiza esos dos paquetes y **falla el build** si no alcanza el mínimo. Para explotarlo hace falta ya poder ejecutar código dentro del
contenedor (que corre sin root); no se conoce un camino remoto.

**Fuera del alcance de la imagen de la aplicación** (decisiones del propietario):

- El **anfitrión Ubuntu** tiene su propia glibc: aplicar la actualización de seguridad del sistema (`sudo apt-get update && sudo apt-get install --only-upgrade libc6 libc-bin`, y reiniciar), en una ventana acordada.
- La imagen de **SQL Server** fijada en `docker-compose.yml` (también usada por `db-init` y respaldos) es Ubuntu 22.04 con glibc 2.35-0ubuntu3.14; la corrección es 3.19. Queda **sin corregir** (no se actualiza SQL Server en esta tanda).
- Caddy, rclone y alpine no se modifican (alpine no usa glibc).

## 2. Dos caminos. No mezclarlos

| | A. Parche sobre la versión instalada | B. `main` completo |
|---|---|---|
| Rama | `task/t2-parche-instalado-10016`, base `1ba62e7a` | `main` con esta corrección |
| Migraciones | **Ninguna** | 19 desde `1ba62e7a` (moneda/dólares) |
| Vuelta atrás | Solo imagen | Según el procedimiento de dolarización (§5) |
| Requiere | Confirmar que lo instalado es `1ba62e7a` | Autorización de migraciones, procedimiento específico de dolarización y respaldo probado |

`1ba62e7a` es el **último registro (2026-11-25), sin reverificar**: el camino A es un candidato condicionado al paso 3.

## 3. Verificar lo instalado (solo lectura, por cada instancia)

En el servidor, dentro del clon de la instancia. Registro previo: `theburyproject-prov` en `~/theburyproject-prov`; puede haber otra (`theburyproject-notebook`): verificarla por separado.

```bash
P=theburyproject-prov                     # proyecto Compose de la instancia
export COMPOSE_PROJECT_NAME=$P
git rev-parse HEAD; git status --porcelain
cat .deploy-state/$P/current-image        # AAAAMMDD-<commit>[-dirty]
docker compose ps
docker inspect --format '{{.Config.Image}} {{.Image}}' "$(docker compose ps -q app)"
docker compose exec app dotnet --list-runtimes
docker compose exec app dpkg-query -W libc6 libc-bin
docker compose exec db sh -c 'S=$(ls /opt/mssql-tools*/bin/sqlcmd | tail -n1); SQLCMDPASSWORD="$MSSQL_SA_PASSWORD" "$S" -C -S localhost -U sa -h -1 -W \
  -d TheBuryProjectDb -Q "SET NOCOUNT ON; SELECT COUNT(*), MAX(MigrationId) FROM __EFMigrationsHistory"'
git ls-tree -r --name-only 1ba62e7a Migrations/ | grep -E '/[0-9]{14}_[^.]+\.cs$' | sort | tail -n1   # esperado en la base para el camino A
git ls-tree -r --name-only 1ba62e7a Migrations/ | grep -cE '/[0-9]{14}_[^.]+\.cs$'                    # cantidad esperada
```

(Si la base tiene otro nombre, usar el de `MSSQL_DATABASE` del `.env`.)

**Detenerse y no continuar** si ocurre cualquiera: el commit de `current-image` no es `1ba62e7a`; el contenedor `app` corre una imagen distinta de `current-image`;
tiene el sufijo `-dirty` o el clon tiene cambios; el runtime no es 10.0.13; la última migración o la cantidad no coinciden. Con otro estado, revisar antes y, si corresponde, regenerar el parche (§6).

## 4. Camino A: aplicar el parche (sin migraciones)

1. Llevar la rama al clon del servidor (cuando el coordinador la publique: `git fetch origin task/t2-parche-instalado-10016`; sin publicar, con `git bundle`:
   `git bundle create parche.bundle 1ba62e7a..task/t2-parche-instalado-10016` en la máquina de desarrollo y `git fetch parche.bundle task/t2-parche-instalado-10016` en el servidor).
2. Confirmar que no trae migraciones (debe salir **vacío**): `git diff --name-status 1ba62e7a FETCH_HEAD -- Migrations/`.
3. Respaldo con par coherente y prueba de restauración: `scripts/backup/backup.sh all && scripts/backup/restore-test.sh`. Anotar el nombre del full.
   Conservar la imagen actual (no hacer `prune`) y anotar `current-image`.
4. Desplegar (construye `AAAAMMDD-<commit>`, preflight, respaldo SQL, `migrate` sin cambios, `app`, health y smoke):

   ```bash
   git switch --detach FETCH_HEAD && git status --porcelain      # vacío
   bash scripts/install/install.sh --yes --project $P
   ```

5. Verificar:

   ```bash
   docker compose exec app dotnet --list-runtimes               # ASP.NET Core 10.0.16
   docker compose exec app dpkg-query -W libc6 libc-bin         # 2.39-0ubuntu8.13 o posterior
   scripts/install/verificar-servidor.sh --project $P --lan-cidr <cidr> --sudo-cmd "sudo -n"   # prov: agregar --fw-chain BURY-ERP-PROV
   ```

   Repetir la consulta de migraciones de §3 (sin cambios). Iniciar sesión, abrir una pantalla de cada módulo y generar un PDF (QuestPDF) y una carga de documento de prueba.
6. Registrar commit, imagen y fecha, y generar un paquete de recuperación nuevo.

**Vuelta atrás (A):** el esquema no cambia (categoría A). `scripts/deploy/rollback.sh --confirm-compatible --project $P` (usa `previous-image`) y luego `git switch --detach 1ba62e7a`.
La imagen anterior **reintroduce las vulnerabilidades**: es temporal. No restaurar la base. En `1ba62e7a`, `rollback.sh` no recrea el contenedor `migrate`
(conserva la imagen nueva, inocuo porque no hay migraciones); para alinearlo: `ERP_IMAGE="<anterior>" docker compose up --no-start --no-deps --force-recreate migrate`.

## 5. Camino B: `main` completo (con migraciones)

**No usar `install.sh` a secas.** Sobre una base con datos, `main` rechaza las migraciones de dólares: ni `--migrate` ni `Database:AllowMigrations` las habilitan
(`Data/MigracionesGuard.cs`), y `docker-compose.yml` no reenvía la variable desde `.env`. Probado el 2026-12-11: `deploy.sh` sobre una base de la versión `1ba62e7a`
con datos termina con `migrate fallo` y la aplicación anterior sigue en servicio.

Solo con autorización expresa del propietario, siguiendo [dolarizacion/fase-6-procedimiento-produccion.md](dolarizacion/fase-6-procedimiento-produccion.md) §5 (preflight, congelar escrituras, respaldo y
`restore-test`, `run --rm -e Database__AllowDolarizacionFase4=true migrate`, luego `deploy.sh`). Considerar también el cambio de permisos de su §7
(roles sin `ventas.confirm` dejan de confirmar ventas). La dolarización queda desactivada: este despliegue no la activa.

Vuelta atrás: la de ese procedimiento y `docs/deploy-rollback.md` §14 (con operaciones en dólares, `rollback.sh` rechaza volver a una imagen sin soporte).

## 6. Regenerar el parche desde otro commit instalado

En un worktree nuevo desde `<commit-instalado>`:

1. `git cherry-pick 2af54e8f 812e1121` (paquetes, `dotnet-ef`, `global.json`, SDK, digests). Resolver conflictos conservando las referencias del commit instalado.
2. Agregar al `Dockerfile` la actualización de `libc6`/`libc-bin` (commit de glibc de la rama de parche).
3. Verificar: `git diff --name-status <commit-instalado> HEAD -- Migrations/` vacío; `dotnet ef migrations has-pending-model-changes` sin cambios;
   `dotnet list package --vulnerable --include-transitive`; suite completa; `docker build` y Trivy.

## 7. Qué se ensayó (2026-12-11, Docker Desktop, proyecto aislado, datos sintéticos)

Camino A: `deploy.sh` con `1ba62e7a` (145 migraciones) -> parche -> `rollback.sh` -> parche: health y login 200 en cada paso, mismas 145 migraciones.
`main`: instalación nueva con health y login 200. **No ensayado**: respaldo/restauración (`backup.sh` exige `flock`, ausente en Git Bash: hacerlo en el servidor),
`install.sh`, Caddy, inicio de sesión y recorrido funcional autenticado, PDF.

## 8. Escanear la imagen antes de desplegar

```bash
docker run --rm -v /var/run/docker.sock:/var/run/docker.sock aquasec/trivy:0.70.0 image --severity CRITICAL,HIGH <imagen>
```

Gate de CI (sin cambios): `CRITICAL`, paquetes de aplicación y con corrección disponible. Los paquetes de sistema se informan pero **no bloquean**: revisarlos a mano.
