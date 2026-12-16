# Checklist operativo de infraestructura (2026-12-16)

Reúne en un solo lugar lo que falta para poner el ERP en producción del lado de la infraestructura: qué se verificó, qué quedó preparado y qué falta ejecutar, con los comandos y los bloqueos. Parte de los procedimientos de esta carpeta (los cuatro commits documentales `fbc44f2d`..`99ef08e5`, integrados en la PR #412) y del diagnóstico del servidor del 2026-12-12 (`D:\tmp\preparacion-servidor-20261212\`). No reemplaza la lista de producción PR-01 a PR-22 de [preparacion-produccion.md](preparacion-produccion.md): le agrega el estado de hoy y los comandos de cada paso.

**Alcance de esta intervención:** solo lectura. No se actualizó ningún servidor, no se cambió ninguna configuración real, no se restauró ninguna base, no se ejecutaron migraciones, no se corrieron pruebas pesadas y no se tocó Notion. Consultas hechas: el observador y el destino de copias en la PC, los paquetes de custodia (solo su `sha256`), el repositorio, el CI en GitHub y los registros públicos de imágenes (MCR, Docker Hub y las versiones publicadas en GitHub).

Marcas:

- **[V]**: verificado hoy (2026-12-16, de 00:20 a 00:40, hora local).
- **[P]**: verificado antes y no repetido. Se indica la fecha y la fuente.
- **[PREP]**: preparado. El comando está listo y revisado, pero no se ejecutó.
- **[PEND]**: falta ejecutarlo. Se indica quién lo autoriza.
- **[BLOQ]**: bloqueado. Se indica qué lo levanta.

## 0. El bloqueo que condiciona todo: el servidor está apagado

| Hecho | Marca |
|---|---|
| La notebook `192.168.50.223` no responde por SSH ni por ping (00:24 y 00:31) y no figura en la tabla ARP de la PC | [V] |
| El observador registró `CORRIENTE_PERDIDA` el 12/12 a las 17:48:59 y `EQUIPO_CAIDO` el 13/12 a las 03:08:58 («funcionaba a batería (2 %)»). Desde entonces acumula 3.603 muestras fallidas | [V] |
| Lo último que llegó a la PC: el respaldo completo del 13/12 a las 03:00 (SQL y archivos, marcas `_ok-sql` y `_ok-files` de las 03:01) y el último log del 13/12 a las 02:52. Después, nada | [V] |
| La base no tiene datos comerciales: un usuario y cero clientes, productos y ventas. El corte no perdió operaciones | [P] 12/12 |
| El corte de las 17:48 coincidió con la conexión de un adaptador USB con lector. Lo más probable es que se haya desenchufado el cargador; no está confirmado. El corte de las 16:24 sigue sin explicación | [P] 12/12 |

Todo lo que depende del servidor se apoya, entonces, en el estado del 12/12. Para refrescarlo, correr F0 (§2) apenas vuelva. **Lo levanta el propietario:** conectar el cargador, encender la notebook y encontrar la causa de los cortes (cargador, adaptador USB o tomacorriente); se recomienda una UPS. Con el equipo a batería no se abre ninguna ventana (PR-03).

Detalle menor: mientras el equipo está caído, el observador no evalúa el ERP, así que `estado.json` conserva `"erp": "up"` del último dato. No es una falla.

## 1. Resumen por frente

| Frente | Verificado | Preparado | Falta ejecutar | Bloqueo |
|---|---|---|---|---|
| Versiones y actualizaciones | Lo fijado en el repositorio y lo publicado hoy [V]; lo instalado [P] 12/12 (§3) | F0 | Paquetes del sistema, Docker 29.10.2 y Compose 5.8.1, SQL Server CU28-GDR1, Caddy, rclone y alpine | Servidor apagado; cada actualización requiere autorización |
| Respaldo y restauración | Última copia en la PC del 13/12 03:00 [V]; los 6 paquetes de custodia con `sha256` OK [V]; suites de recuperación, rotación de claves, copia SFTP e independencia del equipo en verde en el CI del 14/12, con los scripts idénticos al candidato [V] | F1 | `restore-test` local y contra la copia externa en el servidor; prueba de la passphrase desde la custodia | Servidor apagado; passphrases solo en el servidor; copia LUKS caída desde el 28/11 |
| Firewall, monitoreo, alertas y energía | Pruebas de firewall (aislamiento, cierre por defecto, vigilancia) y del monitor en verde en el CI de `main` [V]; observador en ejecución y alertando [V]; firewall instalado que falla abierto y sin vigilancia [P] 12/12 | F2 | Ventana de firewall; canal de alertas externo; UPS | Energía; custodia de la passphrase (requisito previo); consola física y `sudo` |
| Documentos históricos y unidades con número de serie | 13 controles en 0 sobre la previsualización [P] 15/12; base real sin datos [P] 12/12 | F3 | Sobre la copia del ensayo (PR-06) y después de cargar datos (PR-20) | Servidor apagado |
| Esquema físico | Comparación sobre la previsualización (`8386d5fb`): 0 nuevas, 0 resueltas, 163 conocidas [P] 15/12. Sigue valiendo: entre `8386d5fb` y `main` `ed0c618e` (con la PR #412) no cambió ningún archivo de `Migrations/` ni de `Data/` [V] | F4 | Exportar y comparar la copia migrada en PR-06 | Servidor apagado |
| Usuarios, permisos, 2FA y SuperAdmin | 1 usuario (`prov-admin`) [P] 12/12; consulta de 2FA con 0 filas sobre la previsualización [P] 15/12 | F5 | PR-07, PR-08 y el circuito de venta (PR-09 y PR-17) | Servidor apagado; las personas las define el propietario |
| Migraciones | 145 en `1ba62e7a` y en el clon `ea7229d8`; 164 en `main` `ed0c618e`; faltan 19, todas de moneda y dólares [V] | F6 | Ensayo B-1 sobre la copia (PR-06) y B-1 en la ventana (PR-13) | Autorización; aceptación |
| AutoMapper | La clave recorre `.env` → `docker-compose.yml` → `Program.cs` → `cfg.LicenseKey`, y el preflight respeta `AUTOMAPPER_LICENSE_MODE`; AutoMapper 16.3.0 [V] | F7 | Registro y clave (propietario); carga en PR-11; verificación en PR-16 | La clave del propietario (no impide operar) |
| Despliegue, reversión y piloto | Los 14 scripts del procedimiento pasan `bash -n` (y el `.py`, el análisis de Python) y tienen todas las opciones que se usan abajo; CI de `main` `5ef4f0a2` 6/6 en verde; PR #412 fusionada (`main` `ed0c618e`), con sus workflows en curso al cerrar este documento [V] | F8 | PR-01 a PR-22 | #412 sin fusionar; aceptación; energía |

## 2. Checklist con comandos

**Desde la PC** (PowerShell). SSH con el cliente de Windows y la clave cargada en `ssh-agent`; el `ssh` de Git Bash no la ve:

```powershell
$S='snowsh@192.168.50.223'; $SSH='C:\Windows\System32\OpenSSH\ssh.exe'; $SCP='C:\Windows\System32\OpenSSH\scp.exe'
```

**En el servidor**, al abrir cada sesión, desde el clon de la instancia. Estas funciones solo leen: la contraseña de `sa` no sale del contenedor `db`, y `sqlro` es la misma técnica que usa `verificar-servidor.sh`:

```bash
cd ~/theburyproject-prov
export PROY=theburyproject-prov ENVF="$PWD/.env" COMPOSE_PROJECT_NAME=theburyproject-prov COMPOSE_ENV_FILES="$PWD/.env"
DBN=$(sed -n 's/^MSSQL_DATABASE=//p' "$ENVF" | tail -n1); DBN=${DBN:-TheBuryProjectDb}
sqlq()  { docker exec "$PROY-db-1" bash -c 'SQLCMDPASSWORD="$MSSQL_SA_PASSWORD" exec /opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -d "$1" -h -1 -W -Q "SET NOCOUNT ON; $0"' "$1" "$DBN"; }
sqlro() {  # sqlro <archivo.sql> [cierre]: con «cierre», @Cierre = 1 en una copia; el original no cambia
  local t; t=$(mktemp)
  if [ "${2:-}" = cierre ]; then sed 's/DECLARE @Cierre bit = 0/DECLARE @Cierre bit = 1/' "$1" >"$t"; else cp "$1" "$t"; fi
  chmod 644 "$t"; docker cp "$t" "$PROY-db-1:/tmp/ro.sql" >/dev/null; rm -f "$t"
  docker exec "$PROY-db-1" bash -c 'SQLCMDPASSWORD="$MSSQL_SA_PASSWORD" exec /opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -d "$0" -I -b -W -s "|" -i /tmp/ro.sql' "$DBN"
}
```

El clon del servidor está en `ea7229d8`, y a ese commit le faltan varios scripts de este checklist: `consulta-cuentas-2fa.sql`, `diagnostico-unidades-serie.sql`, `documentos-diagnostico-referencias.sql`, `documentos-cliente-listado-archivos.sql`, `dolarizacion-f6-preflight.sql`, `exportar-esquema.sql`, `escrituras.sh`, `permisos-circuito-venta.sh` y `verificar-archivos-documentos-cliente.sh` [V]. **No actualizar el clon para conseguirlos:** de él leen los cron de respaldo, y actualizarlo es parte del despliegue. Los SQL se copian a `/tmp` desde la PC, desde el worktree del commit aceptado:

```powershell
$R='D:\git\theburyproject1-infra'   # o el worktree del commit aceptado
& $SSH $S 'mkdir -p /tmp/infra-ro'
& $SCP "$R\scripts\sql\consulta-cuentas-2fa.sql" "$R\scripts\sql\p07-verificar-cuentas.sql" "$R\scripts\sql\p07-verificar-credito-cerrado.sql" `
       "$R\scripts\sql\diagnostico-unidades-serie.sql" "$R\scripts\sql\documentos-diagnostico-referencias.sql" `
       "$R\scripts\sql\documentos-cliente-listado-archivos.sql" "$R\scripts\sql\verificar-invariantes-financieros.sql" `
       "$R\scripts\sql\dolarizacion-f6-preflight.sql" "$R\scripts\qa\esquema\exportar-esquema.sql" "${S}:/tmp/infra-ro/"
```

### F0. Reencendido e inventario (solo lectura) — PR-03 y PR-04

Desde la PC:

```powershell
Test-Connection 192.168.50.223 -Count 2
Get-Content D:\bury-observador\eventos.log -Tail 6        # EQUIPO_RECUPERADO y CORRIENTE_RESTABLECIDA
curl.exe -s -o NUL -w "%{http_code}`n" --cacert D:\bury-observador\ca.crt --resolve tbp-prov:8443:192.168.50.223 https://tbp-prov:8443/health/ready   # 200
```

En el servidor:

```bash
cat /sys/class/power_supply/AC/online /sys/class/power_supply/BAT0/capacity    # 1 y más de 80 antes de cualquier ventana
journalctl --list-boots --no-pager | tail -3
. /etc/os-release; echo "$PRETTY_NAME"; uname -r; [ -f /var/run/reboot-required ] && echo "REINICIO PENDIENTE"
stat -c '%y %n' /var/lib/apt/lists/*InRelease | sort | tail -1                # antigüedad del índice de paquetes
apt list --upgradable 2>/dev/null | tail -n +2 | wc -l                         # actualizables, según ese índice
apt list --upgradable 2>/dev/null | grep -c -- '-security'                     # de seguridad
docker version --format '{{.Server.Version}}'; docker compose version --short
cat .deploy-state/$PROY/current-image; git rev-parse --short HEAD; git status --porcelain
docker inspect --format '{{.Config.Image}} {{.Image}}' "$(docker compose ps -q app)"
docker compose exec app dotnet --list-runtimes
docker compose exec app dpkg-query -W libc6 libc-bin
docker compose exec db dpkg-query -W libc6
sqlq "SELECT SERVERPROPERTY('ProductVersion'), SERVERPROPERTY('ProductUpdateLevel'), SERVERPROPERTY('Edition')"
sqlq "SELECT COUNT(*), MAX(MigrationId) FROM __EFMigrationsHistory"
sqlq "SELECT is_read_committed_snapshot_on FROM sys.databases WHERE name = DB_NAME()"   # PR-04: RCSI
df -h / /srv; free -h
```

Valores esperados (último estado conocido, [P] 12/12): Ubuntu 26.04.1 LTS con kernel 7.0.0-48 y sin reinicio pendiente; 107 paquetes actualizables, 0 de seguridad; Docker 29.10.0 y Compose 5.8.0; `current-image` `theburyproject/erp:20261125-1ba62e7a`, clon `ea7229d8` sin cambios; .NET 10.0.13; glibc de la app 2.39-0ubuntu8.9; SQL Server 16.0.4295.3 (CU27), Express; glibc de SQL Server 2.35-0ubuntu3.14; **145** migraciones, la última `20261120015427_P02NotaCreditoFiscalExterna`; disco al 22 %. El RCSI nunca se consultó en el servidor: queda pendiente. Si resulta 0, el caso A2 sigue abierto ([aceptacion-propietario.md](aceptacion-propietario.md)), y activarlo es una decisión aparte.

**Detenerse** si el commit de `current-image` no es `1ba62e7a`, si `app` corre otra imagen, si el clon tiene cambios o si la cantidad de migraciones no es 145 ([redespliegue-net-10016.md](../redespliegue-net-10016.md) §3).

Para refrescar el índice de paquetes (`sudo apt update`) hace falta autorización: es un cambio en el equipo, aunque no instale nada.

### F1. Respaldo y restauración — PR-03, PR-12 y PR-20

Solo lectura, en el servidor:

```bash
B=/srv/bury-backups-prov
sqlq "SELECT TOP 4 type, backup_finish_date FROM msdb.dbo.backupset WHERE database_name = DB_NAME() ORDER BY backup_finish_date DESC"
grep -E 'copia externa (sql|files): subida y VERIFICADA' $B/logs/backup.log | tail -2
cat /etc/cron.d/bury-backup-prov; crontab -l | grep -i restore-test
lsblk -o NAME,SIZE,TYPE,FSTYPE,MOUNTPOINT; ls /dev/mapper/                       # copia LUKS: el disco no aparece desde el 28/11
```

Desde la PC:

```powershell
Get-ChildItem E:\bury-respaldo-pc\datos\erp\_ok-sql, E:\bury-respaldo-pc\datos\erp\_ok-files | Sort-Object LastWriteTime -Descending | Select-Object -First 2 Name, LastWriteTime
Select-String -Path D:\bury-observador\eventos.log -Pattern 'COPIA' | Select-Object -Last 4
```

Integridad de los paquetes de custodia (sin la passphrase). Hoy: **6 de 6 OK** [V]:

```bash
cd /d/custodia-B-tbp && for f in */*.gpg; do [ "$(awk '{print $1}' "$f.sha256")" = "$(sha256sum "$f" | awk '{print $1}')" ] && echo "OK $f" || echo "FALLA $f"; done
```

Faltan ejecutar:

| Paso | Comando | Marca |
|---|---|---|
| Comprobar que la passphrase guardada **fuera** del equipo abre el paquete vigente (`bury-recovery_20261127-035932Z_74d1ce1c`) | [actualizacion-notebook-firewall.md](../actualizacion-notebook-firewall.md) §8.1 y §8.2: `scripts/backup/recovery-package.sh verify <paquete>` desde WSL, con la frase sacada del gestor de contraseñas | [PEND] propietario. Hoy las passphrases están solo en el servidor: si se pierde la notebook, las copias de la PC no se pueden leer |
| Prueba de restauración local y desde la copia externa (ninguna desde el 27/11 y el 26/11; no se hicieron las semanales del 29/11, 06/12 y 13/12 ni la mensual del 01/12) | `scripts/backup/restore-test.sh && scripts/backup/restore-test.sh --offsite` | [PEND] con autorización: restaura en `<db>_RestoreTest` y `<db>_OffsiteRestoreTest`, valida y las borra. No toca la base viva, pero escribe en el servidor. Fuera de 02:15–04:15 |
| Respaldo completo antes de cada cambio | `scripts/backup/backup.sh all` (detiene `app` unos segundos) | [PREP]; se corre en cada ventana |
| Copia LUKS | Reconectar el disco y verificarlo, o decidir reemplazarlo | [PEND] propietario |
| Copia fuera del local | Hoy la PC y el servidor están en el mismo lugar | [PEND] propietario: destino o aceptación escrita del riesgo |

Ya verificado y que no se repite: recuperación integral, rotación de claves, custodia de la clave de la CA y copia SFTP. Pasaron en CI sobre `b913d984` (14/12), y entre ese commit y `main` `ed0c618e` no cambió ningún script de `scripts/backup`, `scripts/deploy`, `scripts/install` ni `scripts/monitoring`, ni `docker-compose.yml` ni el `Dockerfile` (solo `scripts/install/test-verificadores-sql.sh`, con 7 líneas de prueba) [V].

### F2. Firewall, monitoreo, alertas y energía — PR-19

Solo lectura, sin `sudo`, en el servidor:

```bash
systemctl is-active docker bury-firewall bury-firewall-prov bury-firewall-watch bury-monitor   # hoy watch no existe [P]
sha256sum /usr/local/sbin/bury-firewall | cut -c1-16        # 9290e777… = versión que falla abierta; la de `main` es 1b03926c…
systemctl cat docker.service | grep bury-firewall            # «ExecStartPost=-…» = falla abierta
docker ps --format '{{.Names}} {{.Ports}}' | grep -E '0\.0\.0\.0|:::'   # solo Caddy, en 443 y 8443
systemctl show bury-monitor -p MemoryCurrent -p MemoryMax    # el 12/12 usaba 177 de 192 MiB
upower -i "$(upower -e | grep -m1 BAT)" | grep -E 'state|percentage|energy-full|capacity'
```

Desde la PC:

```powershell
22,443,8443,1433,8080,2019 | ForEach-Object { '{0} {1}' -f $_, (Test-NetConnection 192.168.50.223 -Port $_ -WarningAction SilentlyContinue).TcpTestSucceeded }   # True solo 22, 443 y 8443
(Get-ScheduledTask BuryObservador).State     # Running [V]
```

Faltan ejecutar:

| Paso | Procedimiento | Marca |
|---|---|---|
| **FW-1: ventana de firewall**, después de PR-03 y antes de cargar datos | [actualizacion-notebook-firewall.md](../actualizacion-notebook-firewall.md) §1 a §7: clon aparte `~/bury-fw` en el commit de `main`, `check-config` y `verify` antes de cambiar nada, instalación, corte desde un origen no autorizado, vigilancia que repone una regla borrada y reinicio con la consola delante | [PEND] con autorización. Requiere consola física, `sudo`, batería sobre 80 %, la PC encendida y la passphrase ya en custodia (§8). La lista PR-01 a PR-22 solo pide verificarlo (PR-19): **sin FW-1, PR-19 no puede pasar** |
| Verificación integral | `scripts/install/verificar-servidor.sh --project "$PROY" --lan-cidr 192.168.50.0/24 --fw-chain BURY-ERP-PROV --sudo-cmd sudo` | [PREP]; esperado: 0 FAIL |
| Alertas externas | Hoy solo avisan en la PC. El repositorio trae el reenvío a Telegram (`scripts/monitoring/telegram_relay.py`, `activar-canales.sh`) y el observador externo ([monitoreo-alertas.md](../monitoreo-alertas.md), «Uptime Kuma»), sin instalar | [PEND] propietario: canal, token y quién recibe |
| Energía | Cargador fijo, causa de los cortes y UPS. Batería con 40,3 de 45,7 Wh de diseño y 258 ciclos [P] 12/12 | [BLOQ] propietario |
| Red | IP reservada en el router para el servidor y la PC. Hoy usan Wi-Fi y DHCP | [PEND] propietario |
| Tailscale | Sin instalar; solo acceso por la red local | [PEND] decisión del propietario |

### F3. Documentos históricos y unidades con número de serie — PR-06 y PR-20

Sobre la base real se puede correr en solo lectura, pero hoy no tiene datos [P] 12/12: el resultado útil sale sobre la copia del ensayo (PR-06) y después de cargar datos reales (PR-20).

```bash
sqlro /tmp/infra-ro/diagnostico-unidades-serie.sql           # 13 controles; Hallazgos = 0
sqlro /tmp/infra-ro/documentos-diagnostico-referencias.sql   # DOC-C1..C5 y DOC-E1..E7; Hallazgos = 0
sqlro /tmp/infra-ro/verificar-invariantes-financieros.sql    # Violaciones = 0
# Archivos: el listado se genera sin encabezados y se compara con el volumen montado en solo lectura
docker cp /tmp/infra-ro/documentos-cliente-listado-archivos.sql "$PROY-db-1:/tmp/l.sql"
docker exec "$PROY-db-1" bash -c 'SQLCMDPASSWORD="$MSSQL_SA_PASSWORD" exec /opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -d "$0" -I -b -h -1 -W -w 65535 -i /tmp/l.sql -o /tmp/listado.txt' "$DBN"
mkdir -m 700 /tmp/docs-diag && docker cp "$PROY-db-1:/tmp/listado.txt" /tmp/docs-diag/
docker run --rm --network none --entrypoint bash \
  -v "${PROY}_bury-uploads:/w/uploads:ro" -v /tmp/docs-diag:/t:ro -v "$HOME/bury-fw/scripts/documentos:/s:ro" \
  "$(cat .deploy-state/$PROY/current-image)" /s/verificar-archivos-documentos-cliente.sh /t/listado.txt /w
```

Para no descargar otra imagen, el último paso usa la del ERP ya instalada, que trae `bash`; la guía ([documentos-cliente-diagnostico.md](../documentos-cliente-diagnostico.md) §2) usa `bash:5`. El script se toma del clon aparte `~/bury-fw` (FW-1), porque el de la instancia no lo trae. El listado y la salida identifican clientes: borrar `/tmp/docs-diag` y `/tmp/infra-ro` al terminar. Cualquier corrección de datos se autoriza aparte.

### F4. Esquema físico — PR-06

1. Exportar en el servidor (solo lectura; tarda menos de un segundo; nombres de tablas y columnas, sin datos), sobre la base de la copia migrada del ensayo (proyecto de Compose `<ensayo>`):

   ```bash
   docker exec -i "<ensayo>-db-1" bash -c 'SQLCMDPASSWORD="$MSSQL_SA_PASSWORD" exec /opt/mssql-tools18/bin/sqlcmd -C -b -y 0 -S localhost -U sa -d "$0"' "$DBN" \
     < /tmp/infra-ro/exportar-esquema.sql > ~/esquema-ensayo-$(date +%Y%m%d).jsonl
   ```

2. Traerlo a la PC (`scp`) y comparar. Es prueba pesada: hay que tomar el turno (§6).

   ```powershell
   $env:QA_ESQUEMA_ARCHIVO='D:\git\QA-AUDITORIA\<carpeta>\esquema-ensayo.jsonl'
   dotnet test TheBuryProyect.Tests --filter "FullyQualifiedName~InformeDesdeArchivo"
   ```

   Criterio: **0 NUEVAS** ([scripts/qa/esquema/README.md](../../scripts/qa/esquema/README.md)).

Antes de migrar, la base real (145) no se puede comparar contra la línea base (164): haría falta una referencia de 145 armada en un SQL Server descartable (README, «La base está en una versión anterior»). No se armó porque es una prueba pesada y porque la base real salió de un `migrate` limpio del 25/11, sin datos ni cambios manuales conocidos. La comparación que decide es la del paso 1, después de B-1.

### F5. Usuarios, permisos, 2FA y SuperAdmin — PR-07, PR-08 y PR-09

```bash
sqlro /tmp/infra-ro/consulta-cuentas-2fa.sql                # 0 filas (el propietario decidió no usar 2FA). Con filas: decide el propietario cuenta por cuenta
sqlro /tmp/infra-ro/p07-verificar-cuentas.sql               # informativo
sqlro /tmp/infra-ro/p07-verificar-cuentas.sql cierre        # hoy debe FALLAR: hay un solo SuperAdmin (prov-admin) [P]
sqlro /tmp/infra-ro/p07-verificar-credito-cerrado.sql       # crédito cerrado, punitorio 0 % / 30 / 12 y control 1b (R-D1)
```

En pantalla: Mora → Configuración, con gracia 12 (criterio 9; ya se cargó el 26/11 [P]).

| Paso | Qué | Marca |
|---|---|---|
| PR-08 | El propietario crea, desde Seguridad → Usuarios, su SuperAdmin y uno de recuperación; los dos ingresan; la contraseña de recuperación se guarda fuera del equipo. Recién entonces se cambia y se desactiva `prov-admin` ([piloto-30-dias-preparacion.md](../piloto-30-dias-preparacion.md) §3). Control final: `verificar-servidor.sh … --cierre` sin FAIL | [PEND] propietario |
| PR-09 | Quiénes son Vendedor, Cajero y Gerente, y el padrón de cada caja | [PEND] propietario |
| PR-09 → PR-17 | `scripts/ops/permisos-circuito-venta.sh preflight` | **Se mueve a la ventana (PR-17).** El script no está en el clon `ea7229d8`, y los permisos que revisa (`ventas.confirm` y los demás) los siembra el `migrate` de la versión nueva. Antes de migrar no da un resultado útil |
| PR-17 | `permisos-circuito-venta.sh preflight`, después `aplicar --autorizado PERM49-<yyyyMMdd>` **sin** `--conservar-invoice` (Vendedor deja de facturar, respondida A el 13/12) y `verificar` | [PREP]; `aplicar` exige un respaldo completo de menos de 120 minutos |

Cuando migre, **Vendedor deja de confirmar ventas** (lo exige `ventas.confirm`, que su rol no recibe): es el circuito Vendedor → Cajero → Gerente que ya aprobó el propietario ([preparacion-produccion.md](preparacion-produccion.md), D5).

### F6. Migraciones — PR-06, PR-13 a PR-15

Verificado hoy desde el repositorio [V]:

| Revisión | Migraciones | Última |
|---|---|---|
| `1ba62e7a` (imagen instalada) y `ea7229d8` (clon) | 145 | `20261120015427_P02NotaCreditoFiscalExterna` |
| `8386d5fb` (previsualización), `main` `5ef4f0a2` y `main` `ed0c618e` (con la PR #412) | 164 | `20261209164330_Moneda_A10_AutorizacionInstalacionDolares` |

Faltan 19, todas de moneda y dólares, listadas en [preparacion-produccion.md](preparacion-produccion.md) D5. Ninguna PR posterior a `8386d5fb` agregó o cambió una migración.

- **No se aplican con `deploy.sh` ni con `install.sh`.** Se aplican con B-1, solo con autorización: escrituras congeladas, respaldo y `ERP_IMAGE=<tag> docker compose --env-file "$ENVF" -p "$PROY" run --rm -e Database__AllowDolarizacionFase4=true migrate` ([fase-6-procedimiento-produccion.md](../dolarizacion/fase-6-procedimiento-produccion.md) §5).
- Los controles previos y posteriores salen de `dolarizacion-f6-preflight.sql`. Necesitan un login con `VIEW SERVER STATE` (`sa`): `sqlro /tmp/infra-ro/dolarizacion-f6-preflight.sql` → `RESULTADO: GO`. El control C3 admite exactamente 145, 163 o 164.
- Ensayos que ya pasaron y no se repiten: 145 → 163 con `deploy.sh`, `rollback.sh` y restauración (8 y 9/12); 145 → 164 con datos sintéticos y control de esquema (11/12) [P]. Falta el ensayo con la copia de la base real y la imagen exacta (PR-06).

### F7. AutoMapper — PR-11 y PR-16

Verificado hoy en `main` `ed0c618e` [V]: `.env.example` trae `AUTOMAPPER_LICENSE_MODE` y `AUTOMAPPER_LICENSE_KEY`; `docker-compose.yml` le pasa la clave solo a `app`; `Program.cs` la lee de la configuración y la asigna a `cfg.LicenseKey` solo si no está vacía, sin escribirla en el log; `preflight.sh` no exige la clave con `community` y la exige con el modo vacío, sin imprimirla. AutoMapper 16.3.0.

| Paso | Qué | Marca |
|---|---|---|
| Registro y clave anual | [licencias.md](licencias.md) §2. La clave va al gestor de contraseñas, nunca a un chat ni al repositorio | [PEND] propietario |
| PR-11, con `app` detenida | Editar el `.env` con un editor (no con `echo`), con permisos `600`: `AUTOMAPPER_LICENSE_MODE=community` y `AUTOMAPPER_LICENSE_KEY=<clave>` | [PREP] |
| PR-16 | `docker compose --env-file "$ENVF" -p "$PROY" logs app --since 15m \| grep -i -E 'luckypenny\|license'` → ninguna línea de aviso o error | [PREP] |

Nunca usar `docker compose config`, `docker inspect` ni `env` para comprobarla: imprimen la clave. Sin clave, la aplicación funciona igual y solo deja un aviso en el log.

### F8. Despliegue, reversión y piloto — PR-01 a PR-22

Los pasos y sus criterios de corte están en [preparacion-produccion.md](preparacion-produccion.md) D6. El estado de hoy:

| Paso | Estado hoy | Marca |
|---|---|---|
| PR-01 Aceptación definitiva | Sobre `main` `ed0c618e` (incluye la PR #412), cuando sus workflows terminen en verde | [PEND] propietario; antes, el CI de `ed0c618e` en verde |
| PR-02 Contador (F1, F2, F4) y abogado (L1, L4) | Sin respuesta | [PEND] |
| PR-03 Energía y respaldos al día | Servidor apagado desde el 13/12 | [BLOQ] §0 |
| FW-1 Ventana de firewall | Ver F2 | [PEND] |
| PR-04 Estado de partida y RCSI | F0 | [PREP] |
| PR-05 Imagen del commit aceptado, escaneada | `git switch --detach <SHA> && TAG=theburyproject/erp:$(date -u +%Y%m%d)-$(git rev-parse --short HEAD) && docker build -t "$TAG" .`, después `scripts/deploy/preflight.sh --image "$TAG" --env-file "$ENVF" --project "$PROY"` y Trivy ([redespliegue-net-10016.md](../redespliegue-net-10016.md) §8). Se construye en un clon aparte, no en el de la instancia. La documentación fija Trivy 0.70.0 (la última publicada es 0.77.0): se usa la fijada, salvo que se decida otra cosa. Conservar la imagen anterior; nunca `prune` | [PREP]; requiere el SHA aceptado |
| PR-06 Ensayo sobre la copia del último respaldo | En un proyecto de Compose aparte: B-1 145 → 164, `migrate` repetido sin pendientes, preflight SQL, F3, F4 e invariantes. Es pesado para la notebook (174 GB libres [P]) | [PREP] |
| PR-07 a PR-09 | F5 | [PREP] y [PEND] |
| PR-10 Fecha y hora | 60 minutos, fuera del horario de ventas; a los 40 minutos sin PR-15 en verde, se vuelve atrás | [PEND] propietario |
| PR-11 a PR-18 Ventana | Comandos en D6 y en [fase-6-procedimiento-produccion.md](../dolarizacion/fase-6-procedimiento-produccion.md) §5 y §14. Se agregan F7 (PR-11 y PR-16) y el `preflight` de permisos (PR-17) | [PREP] |
| Reversión | Imagen: `scripts/deploy/rollback.sh --confirm-compatible --env-file "$ENVF" --project "$PROY"` (vuelve a la imagen anterior sin deshacer el esquema y **reintroduce** .NET 10.0.13 y glibc 8.9: es temporal). Base: solo si B-1 falla, restaurando el completo de PR-12 (con autorización). Usar el `rollback.sh` del clon ya actualizado: el de `ea7229d8` tiene el defecto que corrigió #382 | [PREP] |
| PR-19 Firewall y monitoreo | Depende de FW-1 | [PEND] |
| PR-20 Respaldo nocturno, copia a la PC y diagnósticos | F1 y F3 | [PREP] |
| PR-21 Mercado Libre real y el caso D-1 en un teléfono | Después del despliegue | [PEND] |
| PR-22 Piloto de 30 días | Empieza con la primera operación real: verificar versión fiscal 2 y Subtotal + IVA = Total (`p02-verificar-instalacion.sql`). Generar un paquete de recuperación nuevo y custodiarlo | [PEND] |

## 3. Inventario de versiones

| Componente | Instalado ([P] 12/12) | Fijado en `main` `ed0c618e` [V] | Publicado hoy [V] | Qué hace falta |
|---|---|---|---|---|
| Ubuntu (anfitrión) | 26.04.1 LTS, kernel 7.0.0-48; 107 actualizables, 0 de seguridad; glibc 2.43-2ubuntu2.8 | — | No se puede consultar con el equipo apagado | Ventana de mantenimiento con autorización (`apt`, reinicio). F0 vuelve a contar |
| Docker Engine / Compose | 29.10.0 / 5.8.0 | — | 29.10.2 (10/12) / 5.8.1 (27/11) | Ventana de mantenimiento con autorización, antes del despliegue |
| Imagen del ERP | `20261125-1ba62e7a`: .NET 10.0.13, glibc 2.39-0ubuntu8.9 | `aspnet:10.0` con digest `e4f02c02…` (10.0.16, compilada el 08/12); el `Dockerfile` exige glibc 2.39-0ubuntu8.13 o posterior y falla el build si no la alcanza | `aspnet:10.0.16` recompilada el 15/12 (`70aed277…`, misma versión de .NET); no hay 10.0.17 | El despliegue (PR-05 a PR-15) trae 10.0.16 y el glibc corregido. Actualizar el digest es un lote de dependencias aparte (T2-06) |
| SQL Server | 2022 CU27, 16.0.4295.3, Express; glibc 2.35-0ubuntu3.14 | `mssql/server@sha256:4402d880…` = `2022-CU27-ubuntu-22.04` (16.0.4295.3, compilada el 26/08) | `2022-CU27-GDR2` (16.0.4315.2, 22/10) y `2022-CU28-GDR1` (16.0.4335.5, 05/12; es `2022-latest`) | **Hay dos compilaciones de seguridad (GDR) posteriores a la instalada.** Cambiarla requiere una PR propia (digest en `docker-compose.yml`, que también usan `db-init` y los respaldos) con las 4 suites SQL Server del CI, ensayo sobre la copia y ventana. Decide el propietario. No forma parte del despliegue del ERP. Antes de decidir, leer la nota de Microsoft de cada GDR |
| Caddy | — | `caddy:2-alpine`, `de23def3…` = v2.11.4 (desde el 22/09) | v2.11.9 | Lote de dependencias (T2-06) |
| rclone | — | `rclone/rclone:1`, `45401ad7…` = 1.75.1 (desde el 22/09) | 1.76.1 | Lote de dependencias. Toca la copia externa: probar `restore-test --offsite` |
| alpine | — | `alpine:3`, `294b683c…` (compilada el 17/09) | Hay una más nueva (`5cae5332…`) | Lote de dependencias |
| Trivy (escaneo) | — | 0.70.0 en la documentación | 0.77.0 | Decidir si se actualiza antes de PR-05 |
| Migraciones | 145 | 164 | — | F6 |

## 4. Bloqueos concretos

| # | Bloqueo | Impide | Evidencia | Lo levanta |
|---|---|---|---|---|
| B1 | Servidor apagado desde el 13/12 03:08, sin corriente | Todo lo del servidor: F0 a F6 en vivo, PR-03 en adelante | §0 | Propietario: energía estable y causa de los cortes |
| B2 | CI de `main` `ed0c618e` (PR #412 fusionada) en curso al cerrar este documento | Fijar el commit aceptado (PR-01 y PR-05) | `gh run list --branch main` | El CI en verde |
| B3 | Aceptación sin ejecutar | PR-01 | [aceptacion-propietario.md](aceptacion-propietario.md) | Propietario |
| B4 | Validaciones F1, F2, F4, L1 y L4 sin responder | PR-02 | [cuestionario-contador.md](cuestionario-contador.md), [cuestionario-abogado.md](cuestionario-abogado.md) | Contador y abogado |
| B5 | Passphrases solo en el servidor | La prueba de custodia y FW-1 | [P] 12/12; los paquetes de la PC están íntegros [V] | Propietario (§8 del documento del firewall) |
| B6 | Firewall que falla abierto, sin vigilancia | PR-19 | [P] 12/12 | FW-1, con consola física y `sudo` |
| B7 | Copia LUKS caída y nada fuera del local | Recuperar ante robo o incendio | [P] 12/12 | Propietario |
| B8 | Un solo SuperAdmin | `p07 --cierre` y el piloto | [P] 12/12 | Propietario (PR-08) |
| B9 | Clave de AutoMapper | Quitar el aviso del log (no impide operar) | [licencias.md](licencias.md) | Propietario |
| B10 | `sudo` y la contraseña de `snowsh` sin cambiar desde el 24/11 | FW-1 y cualquier verificación con root | [P] | Propietario |
| B11 | Servidor definitivo sin decidir (P-04); Wi-Fi y DHCP | Salir del servidor provisional | [P] | Propietario |
| B12 | Actualizaciones de SQL Server, Caddy, rclone, Docker y del sistema | Cerrar las brechas de §3 | §3 [V] | Autorización de un lote de dependencias y de una ventana de mantenimiento |

## 5. Autorizaciones que van a hacer falta, en orden

1. Ninguna para enchufar el cargador y encender la notebook. Después, F0 en solo lectura.
2. Prueba de restauración local y desde la copia externa (F1).
3. Ventana de mantenimiento del anfitrión (paquetes, Docker y Compose), si se decide hacerla antes del despliegue.
4. FW-1: ventana de firewall.
5. Lote de dependencias: SQL Server GDR, Caddy, rclone y alpine (PR propia y CI), si se decide antes del piloto.
6. PR-05 y PR-06: construir la imagen y ensayar sobre una copia en el servidor.
7. La ventana PR-11 a PR-18, nombrando imagen, fecha y hora, con las 19 migraciones y el cambio de permisos.
8. Activar RCSI, si PR-04 lo muestra apagado (decisión aparte).
9. Qué hacer con la instancia de laboratorio en el puerto 443 (`theburyproject-notebook`).

## 6. Coordinación con las otras terminales

- Esta intervención trabajó en su propio worktree, `D:\git\theburyproject1-infra`, rama local `task/preparacion-infraestructura`, rebasada sobre `main` `ed0c618e` después de fusionarse la PR #412. No tocó los worktrees de la última tanda ni de la aceptación, la previsualización (`:5288`), la LocalDB ni el CI de la #412.
- No corrió ninguna prueba pesada: no hubo build, pruebas, contenedores ni SQL Server. Al empezar había 6,1 GB de memoria libre.
- Turno único para pruebas pesadas, acordado entre las tres terminales activas (infraestructura, última tanda y dolarización) el 2026-12-16: antes de algo pesado (suite .NET, bloque SQL, contenedores de SQL o de la app, arnés grande o restauraciones), mirar si existe `D:\git\_agent-coord\theburyproject1\turno-pesado.txt`. Si no existe, crearlo con una línea «sesión | qué | hora de inicio» y borrarlo al terminar; si existe, esperar. Se aplica a la comparación de F4 en la PC y al CI de la PR que integre este documento, que conviene abrir después de fusionar la #412.
- Lo pesado del servidor (ensayo PR-06, Trivy, rendimiento C10) corre en la notebook y no compite con la PC, pero se hace dentro de las ventanas autorizadas.

## 7. Evidencias

En `D:\git\QA-AUDITORIA\infraestructura-20261216\` (fuera del repositorio):

| Archivo | Contenido |
|---|---|
| `servidor-observador.txt` | SSH y ping sin respuesta, `estado.json` y eventos del observador desde el 12/12, archivos más nuevos del destino de copias, tarea del observador, `sshd` y espacio libre en `E:` |
| `custodia-sha256.txt` | Los 6 paquetes de `D:\custodia-B-tbp` con su `sha256` OK |
| `inventario-versiones.txt` | Digests y versiones de MCR y Docker Hub, versiones publicadas en GitHub, imágenes fijadas, migraciones por revisión, hashes del firewall y scripts cambiados desde las últimas corridas de recuperación en CI |
| `scripts-estatico.txt` | `bash -n` y opciones de los 14 scripts del procedimiento |
| `ci.txt` | Workflows y jobs de `main` `5ef4f0a2`, corridas de recuperación, SFTP e independencia del equipo, y la PR abierta |

Evidencias anteriores que se reutilizan: `D:\tmp\preparacion-servidor-20261212\INFORME.md` y `INFORME-2-diagnostico-operativo.md` (estado del servidor del 12/12) y `D:\git\QA-AUDITORIA\cierre-final-20261215\preparacion-definitiva\` (diagnósticos y esquema sobre la previsualización).
