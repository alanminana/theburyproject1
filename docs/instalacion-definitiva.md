# Instalación definitiva del ERP en un servidor nuevo (Ruta N)

**Vigente desde el 2026-12-18.** Es el procedimiento único para instalar el ERP en el servidor definitivo: un equipo nuevo, con una
instalación limpia directa a la última migración. No hace falta B-1, congelar escrituras ni la ventana FW-1: el bootstrap instala el firewall
vigente, que falla cerrado, y `Data/MigracionesGuard.cs` crea el esquema completo en una base vacía.

- **Ruta U** (actualizar la notebook de pruebas de 145 a 164 migraciones): sigue en
  [preparacion-produccion.md](cierre-final/preparacion-produccion.md) (PR-01 a PR-22) y en la Parte B de
  [checklist-infraestructura.md](cierre-final/checklist-infraestructura.md). No se recomienda: ese equipo es solo de pruebas.
- **Plataforma:** Ubuntu Server LTS con Docker Engine y Compose v2 (24.04 o 26.04; Docker Engine también admite 22.04).
- **SQL Server:** 2022 CU28-GDR1, fijado por digest en `docker-compose.yml` ([sqlserver-actualizacion.md](sqlserver-actualizacion.md)).
- **Nada de este documento se ejecuta con datos inventados en la base productiva.** Los ensayos van en una pila aparte
  (`scripts/install/test-host-independence.sh`).

## Cómo usarlo

Cada paso tiene **qué hacer**, **pasa si** y **reversión**. Anotar el resultado en el [registro de evidencias](#registro-de-evidencias)
antes de seguir. Si un paso no pasa, no se avanza.

Valores de esta instalación (completarlos antes de empezar; los comandos los usan así):

| Variable | Qué es | Ejemplo de forma (no usar tal cual) |
|---|---|---|
| `PROY` | Proyecto Compose. Con uno solo en el equipo, dejar el predeterminado | `theburyproject` |
| `DOMINIO` | Dirección del ERP: la IP del servidor en la LAN, reservada en el router (decisión P-1: la misma en el local y por Tailscale) | `192.168.10.10` |
| `LAN_CIDR` | Redes que acceden al ERP por HTTPS (con Tailscale, agregar `100.64.0.0/10`) | `192.168.10.0/24` |
| `ADMIN_FROM` | Equipos que administran por SSH: IPv4 `/32` concretos o `100.64.0.0/10` | `192.168.10.20/32` |
| `USUARIO` | Usuario Linux que administra el ERP (queda en el grupo `docker`, que equivale a root) | `bury` |
| `RESP` | Carpeta de respaldos | `/srv/bury-backups` |
| `SHA` | Commit candidato congelado (G-1) | 40 caracteres |

```bash
PROY=theburyproject DOMINIO=<IP del servidor> LAN_CIDR=<cidr> ADMIN_FROM=<ip>/32 USUARIO=<usuario> RESP=/srv/bury-backups
```

## 0. Compuertas previas (sin servidor)

| # | Qué hacer | Pasa si | Si no pasa |
|---|---|---|---|
| G-1 | Congelar el commit candidato | CI en verde sobre ese SHA, incluida `regresion-manual` con la suite `todo` | Esperar o corregir |
| G-2 | Aceptación C0 a C4 en la previsualización de ese SHA y O-1 con las tarjetas reales ([aceptacion-propietario.md](cierre-final/aceptacion-propietario.md) §0) | Filas registradas | Tanda de corrección y nuevo candidato |
| G-3 | F1, F2 y F4 del contador; L1 y L4 del abogado | Respondidas, o una excepción del propietario por escrito | Si cambian un cálculo: PR aparte |
| G-4 | Decisiones A de la [sección de decisiones](#decisiones-del-propietario) y recursos en mano | Lista completa | No se agenda la instalación |
| G-5 | SQL Server CU28-GDR1 | **Hecho el 2026-12-18**: digest fijado y las suites SQL del CI en verde | — |

## 1. Equipo y sistema

| # | Qué hacer | Pasa si | Reversión |
|---|---|---|---|
| N-01 | SSD; 16 GB de RAM recomendados (con 8, swap: con 4,5 GB sin swap el build se colgó; con la imagen precompilada alcanzan 8); sin UPS (decisión del propietario); BIOS con el encendido al volver la luz en «Power On» («AC Recovery», «After Power Loss» o «Restore on AC power loss», según el fabricante); cable de red; IP reservada en el router | `free -h`; desenchufado 30 segundos y vuelto a enchufar, el equipo arranca solo | — |
| N-02 | Ubuntu Server LTS, zona horaria comercial (el cron usa la hora local; los nombres de archivo, UTC), parches al día | `timedatectl`; sin reinicio pendiente | Reinstalar el sistema: no hay datos |
| N-03 | Clonar con `git clone` el candidato, **nunca** copiarlo desde Windows (los CRLF rompen el smoke) | `git -C ~/theburyproject status --porcelain` vacío y `git rev-parse HEAD` = `SHA` | — |
| N-04 | Bootstrap: el equipo (SSH solo con clave, sin suspensión, zona horaria), Docker con las versiones fijadas, el firewall que falla cerrado, `ufw` y la carpeta de respaldos. Antes, copiar la clave SSH de la PC (`ssh-copy-id`). Primero `--dry-run`, revisar, y ejecutar **con la consola del equipo delante** | `systemctl is-active docker bury-firewall bury-firewall-watch`, `sudo bury-firewall verify` y, en **otra** terminal, que el SSH con clave sigue entrando | Secuencia `guard` de [Reversión](#reversión); nunca `bury-firewall remove` |
| N-05 | Prueba de red (más abajo) | Desde la LAN autorizada entra; desde otra red no; 1433, 8080 y 2019 cerrados | Igual que N-04 |
| N-06 | Tailscale, opción A (más abajo): la política con las identidades y la IP reales, `tailscale-conectar.sh`, la ruta aprobada a mano y el segundo bootstrap | `tailscale-conectar.sh --verificar` sin FALLA; desde un celular fuera del local, con Tailscale encendido, `https://$DOMINIO` abre el ERP; pruebas por rol de [p05-permisos-acceso-remoto.md](p05-permisos-acceso-remoto.md) §6 | `sudo tailscale down`: queda solo la LAN |

```bash
git clone <url del repositorio> ~/theburyproject && cd ~/theburyproject && git switch --detach "$SHA"
sudo scripts/install/server-linux-bootstrap.sh --user "$USUARIO" --allow-from "$LAN_CIDR" --admin-from "$ADMIN_FROM" \
     --backup-dir "$RESP" --tailscale --harden-ssh --no-sleep --timezone America/Argentina/Buenos_Aires \
     --dry-run                               # revisar; repetir sin --dry-run
```

`--admin-from` tiene que incluir la IP desde la que se está conectado por SSH: si no, la sesión se corta y solo se corrige desde la consola.
El bootstrap la detecta y se detiene si no la encuentra; desde la consola física, agregar `--console`. `--harden-ssh` se niega si el
usuario no tiene una clave en `~/.ssh/authorized_keys`, y valida la configuración con `sshd -t` antes de aplicarla. Docker queda con las
versiones fijadas (`apt-mark hold`): `apt upgrade` no lo cambia solo, porque un Docker nuevo puede disparar el «falla cerrado» del
firewall. Para actualizarlo a propósito, ver la cabecera del script.

**Tailscale, opción A (N-06).** La misma dirección `https://$DOMINIO` en el local y afuera ([p05-tailscale-acceso-remoto.md](p05-tailscale-acceso-remoto.md) §4):

1. En la consola de Tailscale, la política `deploy/tailscale/policy.hujson` con los dos correos reales y `"erp-lan": "<IP del servidor>/32"`,
   validada antes con `python3 scripts/install/tailscale-policy-check.py deploy/tailscale/policy.hujson --profile linux-vm --require-real-identities --lan-ip "$DOMINIO"`.
   Va primero: sin ella Tailscale rechaza la etiqueta `tag:erp`.
2. `sudo scripts/install/tailscale-conectar.sh --lan-ip "$DOMINIO"`: abre un enlace para entrar con la cuenta administradora, anuncia la
   ruta `/32` y comprueba `nodivert`. Muestra la IP 100.x del servidor.
3. Consola → *Machines* → el servidor → *Edit route settings*: aprobar `<IP>/32` (sin «exit node») y *Disable key expiry*.
4. Segundo bootstrap, igual que el primero pero con la tailnet:
   `--allow-from "$LAN_CIDR,100.64.0.0/10" --admin-from "$ADMIN_FROM,<IP 100.x del equipo del administrador>"`. Las reglas de SSH viejas que
   marcó el primero se quitan solas.

**Firewall y certificados**

- El 443 que publica Docker lo filtra solo la cadena de `DOCKER-USER` que crea `bury-firewall`; `ufw` no lo filtra. Detalle:
  [red-privada-lan-vpn.md](red-privada-lan-vpn.md) §6 y [operacion-servidor-ubuntu.md](operacion-servidor-ubuntu.md) §7.
- Prueba de red (N-05), adaptada de [actualizacion-notebook-firewall.md](actualizacion-notebook-firewall.md) §6: desde un equipo autorizado
  `https://<DOMINIO>` responde; desde uno no autorizado no; `ss -ltn` en el servidor muestra solo 443 publicado; borrar a mano una regla de la
  cadena y comprobar que la vigilancia la repone (`cat /var/lib/bury-firewall/estado`); reiniciar con la consola delante y volver a verificar.
- TLS: Caddy usa una CA interna (`tls internal`). `install.sh` exporta su parte pública a `caddy-root-ca.crt`. Cada cliente la instala con
  `scripts/install/Install-ErpCa.ps1 -Sha256 <huella>` (N-24), con la huella entregada **por otro canal**:

  ```bash
  openssl x509 -in caddy-root-ca.crt -noout -fingerprint -sha256
  ```

- La clave privada de esa CA viaja en los respaldos según `BACKUP_CA_KEY` (`include`) o sellada aparte (`seal`, con
  `scripts/backup/ca-seal-init.sh`): [backup-ca-key-custodia.md](backup-ca-key-custodia.md).

## 2. Instalación

| # | Qué hacer | Pasa si | Reversión |
|---|---|---|---|
| N-07 | La imagen, compilada y escaneada en una PC con Docker y llevada al servidor (más abajo); o compilada en el servidor, si tiene 8 GB de RAM libres e Internet | `escanear-imagen.sh` termina con 0 (la compuerta del CI: 0 CRITICAL de la aplicación con arreglo disponible); `imagen-cargar.sh` verifica todos los sha256 y termina bien | No instalar |
| N-08 | `install.sh` (más abajo) | `[migrate] OK` con 0 pendientes; `/health/ready` 200; edición Express (tope de 10 GB por base: vigilarlo) | Antes de cargar datos: reinstalar ([Reversión](#reversión)) |
| N-09 | Cerrar el crédito **antes** de cambiar la contraseña del administrador inicial | `cerrar-credito-inicial.py` termina bien; V07 sin FAIL | Repetirlo: es idempotente |
| N-10 | Contraseña definitiva del administrador, quitar `ADMIN_PASSWORD` del `.env`, borrar el contenedor `migrate` y cargar la clave de AutoMapper | El log de `app` dice «valid license key… expires on…» (anotar el vencimiento) | Con la clave mal la app funciona igual: corregir y recrear |
| N-11 | `verificar-servidor.sh` | 0 FAIL | Corregir lo que señale |

**Imagen precompilada (N-07).** En una PC con Docker, en un clon en el mismo commit `SHA`:

```bash
TAG="theburyproject/erp:$(date -u +%Y%m%d)-$(git rev-parse --short HEAD)"
docker build -t "$TAG" .
bash scripts/install/escanear-imagen.sh --image "$TAG"            # 0 = sigue; 1 = hallazgos que bloquean
bash scripts/install/imagen-exportar.sh --image "$TAG" --out <carpeta nueva en un pendrive> --con-dependencias
```

`--con-dependencias` suma SQL Server, Caddy, alpine y rclone, fijados por digest. El paquete pesa unos 520 MB más la imagen del ERP, y cada
archivo lleva su sha256 en `manifiesto.txt`. Trivy necesita Internet la primera vez, para su base de vulnerabilidades. En el servidor:

```bash
bash scripts/install/imagen-cargar.sh --dir <carpeta del paquete>   # verifica TODO antes de cargar; imprime el --image a usar
```

Para usar las dependencias sin Internet, el Docker del servidor tiene que usar el almacén containerd (`docker info` con
`io.containerd.snapshotter`), que es lo que trae un Docker 29 instalado de cero. Con el almacén clásico, solo la imagen del ERP funciona
sin Internet. Compilar en el servidor sigue siendo posible: `docker build` y después el mismo `--image`.

```bash
scripts/install/install.sh --admin-email <correo real del responsable> --image "$TAG" --backup-dir "$RESP" \
     --fiscal-v2-desde <instante del corte, UTC> --schedule                    # con otro proyecto: --project "$PROY"
```

- Sin `--domain`, un `.env` nuevo usa la IP del servidor (la de su ruta principal) y la muestra en un recuadro: tiene que ser `$DOMINIO`,
  la reservada en el router. Si no puede detectarla, se detiene y pide `--domain <IP>`. Un `.env` existente no cambia nunca.
- En un `.env` nuevo, `BACKUP_MIN_FREE_GB` queda en 20: con un solo disco interno, la retención por capacidad deja ese espacio para la
  base ([backup-restore.md](backup-restore.md) §8.2).
- Si un `git pull` trajo un Caddyfile nuevo, `install.sh` recrea solo `caddy` y comprueba que el contenedor use el actual. HTTPS se corta
  unos segundos.

- `--schedule` instala el cron de respaldos con el proyecto y el `.env` de esta instalación (`COMPOSE_PROJECT_NAME` y `COMPOSE_ENV_FILES` en
  cada línea).
- El preflight falla con el correo de ejemplo o de un dominio reservado, con `MSSQL_PID=Developer`, con el `.env` legible por otros, con
  `AllowDolarizacionFase4` en el `.env` o en el compose, y con `BACKUP_REQUIRE_OFFSITE=true` sin `BACKUP_REMOTE`.
- `install.sh` crea el `.env` (0600) con secretos aleatorios: **guardarlo en el gestor de contraseñas** antes de seguir.

N-09, N-10 y N-11, en ese orden:

```bash
python3 scripts/install/cerrar-credito-inicial.py --base "https://$DOMINIO" --ca caddy-root-ca.crt --resolve 127.0.0.1 \
     --env-file .env --nombre-completo "<nombre y apellido de quien instala>"
```

- El script ingresa con la cuenta inicial. Si los Términos y Condiciones están pendientes, los acepta **a nombre de `--nombre-completo`**;
  sin ese dato se detiene. Lleva todos los cupos a $0 por la pantalla real y no imprime la contraseña.
- Después, en el navegador: ingresar con la cuenta inicial y cambiar la contraseña (mínimo 10 caracteres, mayúscula, minúscula y dígito).
- En el `.env` (con un editor, conservando 0600): borrar la línea `ADMIN_PASSWORD` y completar `AUTOMAPPER_LICENSE_KEY`
  ([licencias.md](cierre-final/licencias.md)). Luego:

```bash
docker compose -p "$PROY" rm -f migrate
export ERP_IMAGE="$(cat .deploy-state/$PROY/current-image)" && docker compose -p "$PROY" --env-file .env up -d --no-deps app
scripts/install/verificar-servidor.sh --project "$PROY" --env-file .env --sudo-cmd sudo
```

`verificar-servidor.sh` sin `--cierre` admite avisos (WARN) de lo que todavía no se hizo: copia externa, monitor, primer respaldo. Con
`--cierre` (al terminar N-21, cuando ya están las cuentas y la configuración del criterio 9) exige además dos SuperAdmin reales,
`ADMIN_PASSWORD` fuera del `.env` (V24) y el punitorio y la gracia de mora del criterio 9 (V07).

Desde el 2026-12-26 (H-39), el crédito abierto da FAIL solo con `--cierre`. En una corrida de rutina da WARN, porque abrirlo por pantalla es
lo esperado. V15 toma las redes permitidas de `/etc/bury/firewall.conf`, así que no hace falta `--lan-cidr`. Si se pasa, la tailnet va
como `100.64.0.0/10@tailscale0`. Con Tailscale también se controla el modo `nodivert` (V25, FAIL) y que la ruta `/32` del ERP esté
anunciada y aprobada (V25b, WARN). Del equipo se avisan tres cosas: el SSH con contraseña (V26), la suspensión sin bloquear (V26b) y la
zona horaria en UTC (V26c).

## 3. Respaldo, copia externa y custodia

| # | Qué hacer | Pasa si | Reversión |
|---|---|---|---|
| N-12 | Primer `backup.sh all` y `restore-test.sh` | VERIFYONLY y sha256 bien; restore-test en verde; V18 y V18b en PASS (el cron apunta a este clon, este proyecto y este `.env`) | — |
| N-13 | Copia externa (más abajo) | `restore-test.sh --offsite` en verde | `BACKUP_REQUIRE_OFFSITE=false`, con la alerta a la vista |
| N-14 | Paquete de recuperación y custodia (más abajo) | `recovery-package.sh verify` **desde otro equipo**, con la passphrase sacada del gestor; `check-custody.sh` sin FAIL | Regenerarlo antes de cargar datos |
| N-15 | `test-host-independence.sh` desde un clon aparte, un reinicio y un desenchufe real (sin UPS): es la condición de P-04 para este hardware | Sin FAIL; el equipo arranca solo y `/health/ready` da 200 | Revisar BIOS y servicios |

```bash
scripts/backup/backup.sh all && scripts/backup/restore-test.sh
```

### Copia externa (N-13)

Decisión del propietario (P-4): un disco USB conectado al servidor, cifrado. Si el disco falta o no está montado, `backup.sh` no sube nada
y lo marca como falla, aunque el centinela no esté configurado (la guarda compara el dispositivo con el de `/` y el de `$RESP`). Pasos:

```bash
scripts/backup/preparar-disco-externo.sh listar                       # solo lectura; el disco del sistema sale como NO USAR
sudo scripts/backup/preparar-disco-externo.sh preparar --device /dev/sdX --serial <SERIE> --user "$USUARIO" --dry-run
sudo scripts/backup/preparar-disco-externo.sh preparar --device /dev/sdX --serial <SERIE> --user "$USUARIO"   # BORRA el disco: pide la serie
scripts/backup/preparar-disco-externo.sh configurar --mount /mnt/bury-respaldo --env-file "$PWD/.env"   # como $USUARIO, sin sudo
scripts/backup/preparar-disco-externo.sh comprobar --mount /mnt/bury-respaldo --env-file "$PWD/.env"    # todo en PASS
scripts/backup/backup.sh full && scripts/backup/restore-test.sh --offsite && scripts/backup/check-custody.sh
```

- `preparar` se niega con el disco del sistema, con algo montado, con la serie distinta o si el gabinete no informa la serie. Formatea en
  ext4 y monta por UUID con `nofail`, así el servidor arranca aunque el disco falte. El punto de montaje queda inmutable: sin el disco,
  nadie escribe ahí.
- `configurar` genera `backup-offsite.env` (0600) con las dos contraseñas de `rclone crypt` y completa el `.env`: overlay, directorio,
  `BACKUP_REMOTE`, centinela y `BACKUP_REQUIRE_OFFSITE=true`. No imprime las contraseñas: copiarlas del archivo al gestor del propietario y
  regenerar el paquete de recuperación (N-14).
- Agregar `/mnt/bury-respaldo` a `disk_paths` del monitor (N-16).
- Con el disco ausente no se borra historial por días. Sí corre la retención por capacidad, para que el disco interno no se llene
  ([backup-restore.md](backup-restore.md) §6.4).

Otros destinos, con sus overlays ya probados ([backup-restore.md](backup-restore.md) §6). La PC del local **no** es una copia fuera del local:

| Opción | Cómo | Protege de robo o incendio |
|---|---|---|
| SFTP en otro sitio | `docker-compose.offsite-sftp.yml`, host key fijada ([backup-sftp-simulacros.md](backup-sftp-simulacros.md); destino Windows: `scripts/backup/destino-pc-windows.ps1`, [backup-restore.md](backup-restore.md) §6.7) | Sí |
| Disco USB externo, rotado fuera del local | `docker-compose.offsite-disk.yml` con centinela `BACKUP_OFFSITE_MARKER` ([backup-restore.md](backup-restore.md) §6.2); el disco que sale del local se alterna con otro | Solo el disco que está afuera |
| Sin copia externa | Aceptación escrita del riesgo por el propietario (V22 queda en WARN) | No |

Siempre con `rclone crypt` y las dos contraseñas de cifrado en el gestor, fuera del servidor. Orden:

1. Configurar `backup-offsite.env` (0600) y, en el `.env`, `COMPOSE_PATH_SEPARATOR=,`, `COMPOSE_FILE=docker-compose.yml,<overlay>` y
   `BACKUP_REMOTE=secure:erp`. Con SFTP, los `RCLONE_*` de tiempo límite de `backup-offsite.env.example` son obligatorios.
2. `scripts/backup/backup.sh full` → «copia externa sql: subida y VERIFICADA».
3. `scripts/backup/restore-test.sh --offsite` en verde.
4. Recién entonces `BACKUP_REQUIRE_OFFSITE=true` en el `.env` y la prueba mensual desde la copia externa en el cron:

```bash
sudo scripts/backup/install-schedule.sh --install --user "$USUARIO" --project "$PROY" --env-file "$PWD/.env" --offsite-restore-test-dom 3
```

Con el disco externo, `configurar` ya deja `BACKUP_REQUIRE_OFFSITE=true`: los pasos 1 y 4 los hace el script, y queda el cron con la prueba
mensual.

Horario y retención (decisión del 2026-12-25): rigen los valores por defecto, copia completa a las 02:30 (hora del servidor) y 30 días en la
copia externa (`BACKUP_REMOTE_RETENTION_DAYS=30` de `.env.example`), porque más días dan más puntos de recuperación fuera del local. Las 03:00 y
los 14 días de [backup-restore.md](backup-restore.md) §6.7 son del piloto con la PC como destino y su tope de 50 GB: usarlos solo si el destino
definitivo es esa PC (`--full-at 03:00` y `BACKUP_REMOTE_RETENTION_DAYS=14`).

Además, a las 13:40 se respaldan los archivos (documentos subidos, claves y la CA) sin detener el ERP, y van también al disco externo. Así,
una pérdida del equipo deja como máximo media jornada de documentos, y la base hasta el último log. No coincide con el log de las y media,
que no espera. `--midday-files-at HH:MM` cambia la hora y `--no-midday-files` lo quita. Para recuperar con ese respaldo:
`recover.sh --with-logs --archive <tar de las 13:40> --full <full de las 02:30>` ([backup-restore.md](backup-restore.md) §10.2).

### Paquete de recuperación y custodia (N-14)

```bash
scripts/backup/recovery-package.sh create --out <carpeta fuera del servidor>     # passphrase por teclado, dos veces
scripts/backup/check-custody.sh
```

Checklist de custodia. Lo que **no** está en los respaldos de datos se guarda aparte
([operacion-servidor-ubuntu.md](operacion-servidor-ubuntu.md) §3.2):

| Pieza | Dónde | Hecho |
|---|---|---|
| `.env` y `backup-offsite.env` (dentro del paquete de recuperación) | Paquete fuera del servidor | ☐ |
| Passphrase del paquete | Gestor de contraseñas, en un lugar distinto del paquete; dos custodios | ☐ |
| Contraseñas de `rclone crypt` | Gestor de contraseñas | ☐ |
| Carpeta de `BACKUP_OFFSITE_SSH_DIR` (clave y `known_hosts` del SFTP): **ningún paquete la incluye** | Copia cifrada fuera del servidor | ☐ |
| `ca-seal.env`, solo con `BACKUP_CA_KEY=seal` | Separada de los respaldos ([backup-ca-key-custodia.md](backup-ca-key-custodia.md)) | ☐ |
| Clave y encabezado LUKS de la copia local, si existe | `scripts/backup/exportar-custodia.sh` | ☐ |
| Clave de AutoMapper y su vencimiento | Gestor; recordatorio a los 11 meses | ☐ |
| Acceso al repositorio (cuenta y segundo factor) | Independiente del servidor | ☐ |

`/etc/bury/firewall.conf` y `/etc/bury-monitor/*.env` no se custodian: se rehacen con el bootstrap y con `activar-canales.sh`.
Regenerar el paquete después de cada cambio del `.env`.

## 4. Monitoreo: Healthchecks.io y Telegram

El monitor externo es **Healthchecks.io** (OP-09). Uptime Kuma quedó descartado: `docker-compose.monitoring.yml` se conserva solo como
referencia y no se instala.

| # | Qué hacer | Pasa si | Reversión |
|---|---|---|---|
| N-16 | Agente y servicio base del monitor (más abajo) | `systemctl is-active bury-monitor`; V23 en PASS | `sudo systemctl disable --now bury-monitor` |
| N-17 | Cuentas y canales: un check **nuevo** en Healthchecks.io (Period 2 minutos, Grace 3 minutos, los valores probados) y un bot de Telegram | `activar-canales.sh` envía el mensaje de prueba y `--test-channel` entrega firing y resolved | Restaura la copia `.previo` |
| N-18 | Pruebas con recepción humana: `app` detenida unos 4 minutos; el monitor detenido; desenchufe real, autorizado | Las personas reciben CRITICAL y RESUELTO, y la caída y vuelta del heartbeat | — |
| N-19 | Observador de la PC apuntando al servidor nuevo, con clave SSH `restrict` | `eventos.log` muestra el servidor nuevo | — |

```bash
sudo bash scripts/monitoring/instalar-agente.sh
sudo scripts/monitoring/instalar-servicio.sh --project "$PROY" --backup-dir "$RESP" --base-url "https://$DOMINIO" \
     --ca-file caddy-root-ca.crt --enable                               # con copia externa: --keep-offsite
sudo bash scripts/monitoring/activar-canales.sh --telegram --heartbeat
```

- `instalar-servicio.sh` crea `/etc/bury-monitor` (0700) y `config.json` y `monitor.env` (0600) solo si no existen; nunca pisa ni imprime
  secretos. Sin `--keep-offsite` quita las ventanas de la copia externa.
- Telegram: crear el bot con BotFather y obtener el chat de destino; `activar-canales.sh` pide el token, el chat y la URL del check sin eco.
  El estilo del heartbeat es `healthchecks` (el predeterminado).
- La URL de heartbeat que quedó expuesta en pruebas anteriores no se reutiliza: el check es nuevo.
- Observador (PC Windows): `scripts/monitoring/observador-pc/instalar-observador.ps1 -Ip <IP del servidor> -Domain <DOMINIO> -SshUser <usuario> -Gateway <IP del router>`.
  Los cuatro datos son obligatorios.
- Detalle y matriz de alertas: [monitoreo-alertas.md](monitoreo-alertas.md); receptor: [p08-receptor-alertas-procedimiento.md](p08-receptor-alertas-procedimiento.md).

## 5. Cuentas, configuración inicial y salida

| # | Qué hacer | Pasa si | Reversión |
|---|---|---|---|
| N-20 | Cuentas (más abajo) | Los dos SuperAdmin ingresaron y la cuenta de instalación está desactivada; `consulta-cuentas-2fa.sql` sin filas | — |
| N-21 | Configuración inicial por pantalla (más abajo) | `verificar-servidor.sh --cierre` sin FAIL (V07, V08 y V24); `p07-verificar-credito-cerrado.sql` con `@Cierre = 1` sin FALLA; `permisos-circuito-venta.sh verificar` OK; `def01-permisos-documentales.sql` con `DryRun = 1` sin pendientes | Corregir por pantalla |
| N-22 | Catálogo, stock inicial, clientes y proveedores: los maestros con `--importar-maestros` ([procedimientos](importacion-maestros/procedimientos.md)) y el stock contado con la planilla de stock ([«Cargar el stock contado»](planillas/procedimientos.md#cargar-el-stock-contado)) | Diagnósticos de unidades y documentos e invariantes financieros en 0 | Corregir por pantalla |
| N-23 | CSP en `ReportOnly`, con la autorización 1 (responsable y suplente del archivado diario) | El centinela registra a través de Caddy | Volver a `Off` |
| N-24 | Clientes: `hosts` o DNS; `Install-ErpCa.ps1 -Sha256 <huella>`; Firefox aparte; la CA en el teléfono | `https://<DOMINIO>` sin avisos en cada equipo | `Install-ErpCa.ps1 -Remove` |
| N-25 | `verificar-post-despliegue.py` una vez por rol | Todos los roles OK | Ajustar permisos por pantalla |
| N-26 | **Punto de reversión limpio:** `backup.sh all`, `restore-test.sh`, copia externa y paquete de recuperación nuevo, custodiado | Los tres en verde | — |
| N-27 | Primera operación real: es P1 a P9 de [fase-6-aceptacion.md](dolarizacion/fase-6-aceptacion.md) con usuarios reales y sin registros inventados: apertura de caja, venta del Vendedor confirmada y facturada por el Cajero, cierre de caja | `p02-verificar-instalacion.sql`: V2 y Subtotal + IVA = Total | Falla grave antes de operar en serio: restaurar N-26 |
| N-28 | Piloto de 30 días: revisión semanal, restore-test semanal y externo mensual | Sin alertas abiertas | [Reversión](#reversión) |

### Cuentas (N-20)

1. Con la cuenta inicial, en **Seguridad → Usuarios**: crear el SuperAdmin del propietario y uno de recuperación (su contraseña, fuera del
   equipo). Cada uno ingresa, acepta los Términos con su nombre y fija su contraseña. No seguir hasta que ambos hayan ingresado.
2. Personal: una cuenta por persona real, con el rol mínimo, su sucursal y, quien opere caja, su caja. Los permisos de cada rol se revisan en
   **Seguridad → Roles**; ningún cambio de permisos se hace por script.
3. Desactivar la cuenta de instalación **después** de verificar los dos SuperAdmin.
4. El control con `--cierre` se corre al terminar N-21: exige también la gracia y el punitorio del criterio 9, que se cargan ahí.

### Configuración inicial (N-21), en este orden y siempre por pantalla

1. Empresa (datos fiscales y del comprobante).
2. Orígenes de fondos y cajas; padrón de cajas con Cajero y Vendedor.
3. Medios de pago y recargos (el −5 % / +3 % de referencia **no** está aprobado: cargar los que defina el propietario).
4. Tarjetas y planes.
5. Envío y armado.
6. **Mora → Configuración:** gracia 12 días. **Punitorios:** 0 % / 30 días / gracia 12, activa (criterio 9; la instalación no los siembra).
7. **Configuración de pagos → Crédito personal** (`/ConfiguracionPago/CreditoPersonal`): revisar y guardar una vez (ADV2-1).
8. Crédito cerrado: los cupos quedan en $0 (N-09) y la importación de maestros se hace así. Abrirlo es una decisión posterior, por
   pantalla (Clientes → «Límites por puntaje»), con la escala provisoria de P-7 ($200.000 en los puntajes 0 a 5).
9. Control de cierre (cuentas de N-20 y criterio 9):
   `scripts/install/verificar-servidor.sh --project "$PROY" --env-file .env --sudo-cmd sudo --cierre`, sin FAIL.

Controles de solo lectura, sin aplicar nada:

```bash
scripts/ops/permisos-circuito-venta.sh verificar --env-file .env --project "$PROY"    # el circuito Vendedor → Cajero nace aplicado
```

- `def01-permisos-documentales.sql` con `DryRun = 1`: 0 pendientes.
- En una base limpia **no** se ejecutan `permisos-circuito-venta.sh aplicar`, `def01` con `DryRun = 0` ni B-1: ya nacen aplicados.
- Una base limpia trae **643 permisos activos**: Administrador 193, Cajero 25, Contador 28, Gerente 115, Repositor 17, SuperAdmin 206,
  Técnico 23 y Vendedor 36. Sobre los 639 medidos el 2026-12-24 en una previsualización sintética, las planillas de precios (T5, 2026-12-25)
  suman «Planillas: cambiar precios por planilla» (`precios.importar`) a SuperAdmin y Administrador, y «Ver» y «Exportar» de Productos
  al Gerente (Q-13; N-34: el Gerente no recibe `precios.importar`). Los 620 del 2026-12-18 no contaban los permisos del dólar, Calidad de
  datos ni Planillas. Contarlos en el servidor y anotarlos en R-05; una diferencia se explica antes de seguir.

### Datos que hay que juntar antes de N-21 y N-22

La planilla `carga-inicial-piloto.xlsx` (fuera del repositorio) tiene una hoja por grupo, en el orden de carga:

| Hoja | Qué | Dónde se carga |
|---|---|---|
| 1-Empresa | Razón social, CUIT, condición frente al IVA, domicilio, datos del comprobante | Configuración de la empresa |
| 3-Usuarios | Personas, rol mínimo, sucursal, caja | Seguridad → Usuarios (N-20) |
| 4-Cajas y 5-Orígenes de fondos | Cajas, cajero asignado, orígenes | Caja → configuración |
| 6-Medios de pago y 6b-Planes de tarjeta | Medios, recargos o descuentos, tarjetas, planes y cuotas | Configuración de pagos |
| 7-Envío y armado | Costos y reglas | Servicios de venta |
| 8-Categorías y marcas, 9-Proveedores, 10-Productos | Catálogo inicial, proveedores, precios y stock | Catálogo, Proveedores, Productos (N-22) |
| 11-Equipos | PCs, teléfonos e impresoras que usan el ERP | N-24 |
| 12-Decisiones | Lo que decide el propietario | [Decisiones](#decisiones-del-propietario) |

## Reversión

| Situación | Vuelta atrás | Límite |
|---|---|---|
| Antes de cargar datos (falla N-08 a N-21) | Reinstalar: `docker compose -p "$PROY" down -v`, revisar el `.env` y volver a `install.sh`. No hay imagen anterior para `rollback.sh` | Sin pérdida: no hay datos |
| Una actualización posterior falla (migración de categoría A) | Antes de cada actualización, anotar la imagen en uso: `ANTERIOR="$(cat .deploy-state/$PROY/current-image)"` (y en el registro de evidencias). Si falla: `scripts/deploy/rollback.sh --to-image "$ANTERIOR" --confirm-compatible --env-file .env --project "$PROY"` **antes** de cambiar el clon; después `git switch --detach <SHA anterior>`. Sin `--to-image`, `rollback.sh` usa `previous-image`, que `deploy.sh` solo escribe cuando una actualización termina bien | Nunca `prune` de la imagen anterior; con control de esquema, nombrar cada migración posterior en `ERP_MIGRACIONES_TOLERADAS` ([deploy-rollback.md](deploy-rollback.md)) |
| Categoría B o C, o datos dañados | `backup.sh full` → detener `app` → `restore-sql.sh --backup <full previo> --overwrite --confirm-overwrite …` → `rollback.sh --to-image "$ANTERIOR" --confirm-compatible …` → arrancar `app` | Se pierde lo posterior al respaldo; los archivos subidos no vuelven; no ejecutar el `compose up` que sugiere `restore-sql.sh` |
| Pérdida del equipo | [operacion-servidor-ubuntu.md](operacion-servidor-ubuntu.md) §6: bootstrap, `recovery-package.sh extract`, respaldos, `recover.sh --plan` y después `--apply` | Nada de `install.sh`, `deploy.sh` ni `up` antes de «recover OK» |
| Docker no arranca por el firewall | `sudo bury-firewall guard && sudo systemctl reset-failed docker && sudo systemctl start docker && sudo systemctl start bury-firewall` | Nunca `bury-firewall remove` ni borrar el drop-in |
| CSP | Volver a `ReportOnly` (5 minutos o menos) | — |
| SQL Server, si se actualiza después | R1 o R2 de [sqlserver-actualizacion.md](sqlserver-actualizacion.md) §4 | Solo lo anterior a descongelar |

## Registro de evidencias

Una fila por paso, con fecha, quién y la evidencia (salida resumida, captura o archivo). Sin secretos.

| Paso | Fecha y quién | Resultado | Evidencia |
|---|---|---|---|
| G-1 a G-4 | | | |
| N-01 a N-06 | | | |
| N-07 imagen y Trivy | | | |
| N-08 `install.sh` | | | |
| N-09 crédito cerrado | | | |
| N-10 contraseña, `migrate`, AutoMapper (vencimiento) | | | |
| N-11 `verificar-servidor.sh` | | | |
| N-12 primer respaldo y restore-test | | | |
| N-13 copia externa y restore-test externo | | | |
| N-14 paquete verificado en otro equipo | | | |
| N-15 independencia, reinicio y corte | | | |
| N-16 a N-19 monitoreo con recepción humana | | | |
| N-20 cuentas | | | |
| N-21 configuración y `--cierre` | | | |
| R-05 permisos de la base limpia (cifra) | | | |
| N-22 a N-26 | | | |
| N-27 primera operación | | | |

## Decisiones del propietario

**A. Antes de instalar (G-4):** equipo y plataforma (P-04); red (nombre del ERP, IP, LAN y Tailscale con quién administra la tailnet);
UPS; destino de la copia externa; custodia (dónde, dos personas, CA en `include` o `seal`); cuentas del administrador inicial y de los dos
SuperAdmin; sucursal («Casa Central» o desarrollar la pantalla); convivencia con el sistema anterior durante el piloto; fechas.

**B. Antes del piloto:** C1 a C4 y O-1; F1, F2, F4, L1 y L4 (o salir sin ellas con constancia escrita); datos de la planilla; quiénes
reciben las alertas; autorización 1 de la CSP; autorizar el desenchufe y las pruebas de restauración.

**C. Activaciones posteriores:** crédito personal (F6, L2, L5); punitorios mayores a 0 % (F7, L3); CSP Enforce (autorización 2, después de
10 días hábiles en `ReportOnly` con un cierre de mes); Mercado Libre en modo real ([mercadolibre-produccion.md](mercadolibre-produccion.md));
dólar ([fase-6-aceptacion.md](dolarizacion/fase-6-aceptacion.md)).

**D. Ya decidido, no se vuelve a preguntar:** Ruta N; Ubuntu con Docker Engine; SQL Server 2022 CU28-GDR1; Healthchecks.io (OP-09) y
Telegram; AutoMapper Community con clave; sin 2FA; criterios 1 a 12; P7, P9, P11 y P14 en opción A; R-D1 a R-D4; A6; A7 y el circuito
Vendedor → Cajero → Gerente; V2 = reloj del sistema en el momento del corte; crédito cerrado con cupos en $0; Trivy 0.70.0.

**Respuestas del propietario del 2026-12-26 (A y parte de B).** Los nombres de las cuentas y la razón social van en la ficha de
instalación, fuera del repositorio (este es público).

- Equipo: una PC aparte con Ubuntu, todavía sin definir. La instalación sigue esta guía cuando llegue.
- Sin UPS. N-01 y N-15 se hacen sin la UPS: el BIOS en «Restore on AC power loss» y un corte de energía real en lugar del corte por la UPS.
- Tailscale: la tailnet la administra el propietario.
- Copia externa: un disco externo conectado al servidor. No protege de un robo ni de un incendio, así que V22 queda en WARN con esta
  aceptación, salvo que el disco se rote fuera del local.
- Custodia: una sola persona, el propietario, en lugar de dos. Si pierde la passphrase no se pueden abrir los respaldos cifrados.
- Cuentas: el propietario es el SuperAdmin; el administrador inicial es otra persona, con el rol Administrador. Se recomienda igual el
  SuperAdmin de recuperación de N-20, bajo la misma custodia.
- Empresa: la razón social ya está definida, con una sola sucursal, «Casa Central».
- AutoMapper: licencia Community, con la clave cargada después (`AUTOMAPPER_LICENSE_MODE=community` hasta entonces; [licencias](cierre-final/licencias.md)).
- Sin convivencia: desde el primer día se usa solo el ERP. No se importan cuotas, saldos ni ventas del sistema anterior: se empieza de
  nuevo con los maestros, y lo que falta queda en Calidad de datos.
- F1, F2, F4, L1 y L4: se sale sin esas validaciones, con los criterios de facturación ya definidos. Esta es la constancia escrita de B.
- Fechas: lo antes posible, cuando esté el equipo. La autorización expresa para instalar se dio el 2026-12-26 y vale solo para ese equipo.

**Respuestas del propietario del 2026-12-26 a la auditoría de la instalación de prueba (P-1 a P-9).**

- Acceso (P-1, opción A): la misma dirección en el local y afuera, `https://<IP del servidor>`. Afuera se entra por Tailscale: el servidor
  anuncia una sola ruta /32, la de su propia IP en la LAN, y la ruta se aprueba a mano en la consola. No hace falta un nombre aparte ni
  tocar `hosts`.
- Tailscale (P-2 y P-3): plan gratuito. Entran dos personas: el propietario como administrador (web y SSH) y el dueño del negocio como
  usuario (solo la web).
- Copia externa (P-4): el propietario acepta por escrito que un disco en el mismo local no protege de robo, incendio ni ransomware.
- Pérdida máxima en una recuperación completa (P-5): 15 minutos. La recuperación aplica los logs (`recover.sh --with-logs`).
- Clave de la CA (P-6): aparte (`BACKUP_CA_KEY=seal`), con la clave de sellado en el gestor de contraseñas del propietario.
- Crédito (P-7): se instala y se importa con los cupos en $0. Al abrir el crédito, por pantalla, la escala provisoria es de $200.000 en los
  puntajes 0 a 5, hasta que el propietario defina la suya. Los permisos de excepción de Administrador y Gerente no se quitan: se asignan por
  casilla en Seguridad.
- SuperAdmin de recuperación (P-8): se crea en N-20, bajo la custodia del propietario.
- Administración por SSH (P-9): se reserva en el router solo la IP de la PC principal del propietario; desde los demás equipos se entra por
  Tailscale.

## Documentos

**Vigentes para esta instalación:** este documento; [instalacion-servidor.md](instalacion-servidor.md) (detalle de cada script);
[operacion-servidor-ubuntu.md](operacion-servidor-ubuntu.md) (operar, actualizar, restaurar y recuperar); [backup-restore.md](backup-restore.md),
[backup-custodia.md](backup-custodia.md) y [backup-ca-key-custodia.md](backup-ca-key-custodia.md); [monitoreo-alertas.md](monitoreo-alertas.md);
[red-privada-lan-vpn.md](red-privada-lan-vpn.md) y [p05-tailscale-acceso-remoto.md](p05-tailscale-acceso-remoto.md);
[deploy-rollback.md](deploy-rollback.md); [secretos-produccion.md](secretos-produccion.md); [sqlserver-actualizacion.md](sqlserver-actualizacion.md);
[csp-enforce-activacion.md](csp-enforce-activacion.md); [aceptacion-propietario.md](cierre-final/aceptacion-propietario.md).

**Históricos (no seguirlos para un servidor nuevo):** [instalacion-windows-server.md](instalacion-windows-server.md),
[staging-preproduccion.md](staging-preproduccion.md), [propuesta-infraestructura-produccion.md](propuesta-infraestructura-produccion.md),
[red-local-vpn.md](red-local-vpn.md), [servidor-provisional-notebook.md](servidor-provisional-notebook.md),
[offsite-monitoring-activacion.md](offsite-monitoring-activacion.md) y la Parte B del checklist (Ruta U).
