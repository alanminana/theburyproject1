# Instalación del ERP en un servidor nuevo: instructivo paso a paso

**Vigente desde el 2026-12-26.** Es el procedimiento único para instalar el ERP a mano en un equipo nuevo, con la base vacía. Sirve igual
para el servidor definitivo y para un ensayo en la notebook de prueba; las diferencias están marcadas como **«En la notebook de prueba»**.

- **Plataforma:** Ubuntu Server LTS 26.04 con Docker Engine. SQL Server 2022 Express va dentro de Docker y no se instala aparte.
- **Duración:** la auditoría del 2026-12-26 estimó unas 2 h 45 min si todo sale a la primera y unas 5 h en un caso normal, desde la
  instalación de Ubuntu y sin la configuración comercial. La máquina trabaja sola unos 10 minutos de ese total (medido en la notebook:
  compilación 3,5 min e instalación 2,6 min); el resto es tu trabajo y las esperas.
- **Los datos reales se cargan al final** (paso 21). Antes de eso, si algo sale mal, se borra todo y se empieza de nuevo sin perder nada
  ([Reversión](#reversión)).

## Cómo leer este instructivo

Cada paso dice:

- **Dónde:** en qué equipo y en qué ventana se escribe el comando.
  - **En la PC:** la PC con Windows desde la que administrás, en una ventana de PowerShell.
  - **En el servidor:** una terminal conectada al servidor por SSH (paso 2), con tu usuario y dentro de la carpeta del ERP
    (`cd ~/theburyproject`), salvo que diga otra cosa.
- **Para qué:** qué hace el paso y por qué hace falta.
- **El comando**, para copiar y pegar. Lo que está entre `<` y `>` se reemplaza por tu dato, sin los `<` `>`.
- **Salió bien si:** cómo darte cuenta de que funcionó. Si no pasa, no sigas: mirá «Si falla» o [Si algo sale mal](#si-algo-sale-mal).

Cuando un comando empieza con `sudo`, Ubuntu pide la contraseña de tu usuario: se escribe sin que se vea nada y se confirma con Enter. Los
pasos llevan entre paréntesis su código de la Ruta N (N-01 a N-28), el que usan los demás documentos.

## Antes de empezar: lo que tenés que tener a mano

| Dato o cosa | Para qué | Cómo conseguirlo |
|---|---|---|
| Un gestor de contraseñas | Guardar el `.env`, la contraseña del paquete de recuperación y las claves | El que uses (Bitwarden, KeePass, 1Password). Todo lo que este instructivo manda «al gestor» va ahí |
| El equipo | El servidor | x86-64, 16 GB de RAM (8 alcanzan si la imagen se compila en otra PC), SSD de 256 GB o más y cable de red |
| Un pendrive con Ubuntu Server 26.04 | Instalar el sistema | Bajar la imagen de ubuntu.com/download/server y grabarla con Rufus o balenaEtcher |
| La IP del servidor, reservada en el router | Es la dirección del ERP: `https://<IP del servidor>` | Paso 1: la ves con `ip -4 -br addr` y la reservás en el router por la MAC (`ip link`) |
| La red de tu local | El firewall deja entrar al ERP solo desde ahí | La IP del servidor con el final cambiado: si es `192.168.1.10` con `/24`, la red es `192.168.1.0/24` |
| La IP de tu PC, reservada en el router | Solo tu PC puede administrar el servidor por SSH | En la PC: `ipconfig`, «Dirección IPv4». Reservarla también en el router |
| Tu usuario de Ubuntu | El que administra el ERP | Lo creás al instalar Ubuntu. No usar `root` ni nombres de prueba |
| El correo del responsable | La cuenta inicial del ERP | Un correo real. El instalador rechaza `example.com` y los dominios reservados |
| Tu nombre y apellido | El ERP acepta los Términos y Condiciones a ese nombre | — |
| El commit a instalar, con el CI en verde | Instalar una versión probada | En la PC: `gh run list --branch main --workflow ci.yml --status success --limit 1 --json headSha`. O en GitHub → *Actions* → el último *CI* en verde de `main` |
| Opcional: un disco USB solo para respaldos | La copia externa (paso 13) | USB 3 de 1 TB o más. Su número de serie se lee en el paso 13 |
| Opcional: una cuenta de Tailscale | Entrar desde afuera del local (paso 17) | login.tailscale.com, plan gratuito |
| Opcional: Telegram y Healthchecks.io | Las alertas (paso 18) | [monitoreo-alertas.md](monitoreo-alertas.md) |
| Después: la clave de AutoMapper | La licencia de una biblioteca del ERP | [licencias.md](cierre-final/licencias.md). El ERP funciona sin ella hasta cargarla |

**En la notebook de prueba:** ya tiene Ubuntu Desktop y Docker, y entra por Wi-Fi. Se saltean los pasos 1 y 2 si ya entrás por SSH con
tu clave. El bootstrap avisa del modo gráfico; es solo un aviso.

**Compuertas, solo para el servidor definitivo.** No se instala sin cumplirlas. En la notebook de prueba no hacen falta.

| # | Qué | Pasa si |
|---|---|---|
| G-1 | Elegir el commit a instalar | CI en verde sobre ese commit, incluida `regresion-manual` con la suite `todo` |
| G-2 | Aceptación C0 a C4 y O-1 ([aceptacion-propietario.md](cierre-final/aceptacion-propietario.md) §0) | Filas registradas |
| G-3 | F1, F2 y F4 del contador; L1 y L4 del abogado | Respondidas, o una excepción escrita del propietario (dada el 2026-12-26) |
| G-4 | Decisiones A ([Decisiones del propietario](#decisiones-del-propietario)) | Lista completa |
| G-5 | SQL Server CU28-GDR1 | Hecho el 2026-12-18 |

## Parte 1. El equipo y la conexión

### Paso 1. Instalar Ubuntu y reservar la IP (N-01, N-02)

**Dónde:** en el equipo, con teclado y pantalla. **Tarda:** unos 30 minutos.

1. **BIOS:** buscar la opción de qué hacer al volver la luz («AC Recovery», «After Power Loss» o «Restore on AC Power Loss») y ponerla en
   **Power On**. No hay UPS: así el servidor arranca solo después de un corte.
2. **Instalar Ubuntu Server 26.04** desde el pendrive:
   - la red por cable;
   - el disco entero, sin cifrado con contraseña: si no, después de un corte el equipo queda esperando que alguien la escriba;
   - un nombre de equipo corto y tu usuario con una contraseña fuerte, que va al gestor;
   - **marcar «Install OpenSSH server»**;
   - **no elegir ningún paquete snap**, en especial el de Docker.
3. Ya en el equipo, con tu usuario:

   ```bash
   ip -4 -br addr          # la IP del servidor: la de la placa de red, no la de "lo"
   ip link                 # la MAC de esa placa (link/ether)
   sudo apt update && sudo apt full-upgrade -y && sudo reboot
   ```

4. En el router, **reservar esa IP** para esa MAC, y también la IP de tu PC.

**Salió bien si:** después de reiniciar, `ip -4 -br addr` muestra la misma IP. Y si desenchufás el equipo 30 segundos y lo volvés a
enchufar, arranca solo.

### Paso 2. Entrar desde tu PC con una clave SSH

**Dónde:** en la PC. **Tarda:** 5 minutos. **Para qué:** administrar el servidor sin contraseña. En el paso 4 el SSH con contraseña
queda apagado, así que la clave tiene que andar antes.

```powershell
ssh-keygen -t ed25519                     # si ya tenés una clave, saltealo. Enter en todo; la contraseña de la clave es opcional
type $env:USERPROFILE\.ssh\id_ed25519.pub | ssh <usuario>@<IP del servidor> "mkdir -p ~/.ssh && cat >> ~/.ssh/authorized_keys"
ssh <usuario>@<IP del servidor>           # tiene que entrar sin pedir la contraseña de Ubuntu
```

**Salió bien si:** el último comando entra al servidor sin pedir la contraseña de Ubuntu. A partir de acá, «en el servidor» es esa
ventana. Para salir: `exit`.

**Para no quedarte afuera.** Después del paso 4, el SSH solo acepta claves: perder la clave es perder el acceso remoto.

- Guardá una copia de la clave privada (`%USERPROFILE%\.ssh\id_ed25519`) en el gestor.
- Agregá la clave de un segundo equipo, como una notebook o el celular con un cliente SSH. Se agrega desde esta PC, que ya entra:
  `type <clave pública del otro equipo, .pub> | ssh <usuario>@<IP del servidor> "cat >> ~/.ssh/authorized_keys"`.
  Ese equipo entra después desde afuera, por Tailscale (paso 17).
- Si todo falla, queda la consola del servidor, con teclado y pantalla: el firewall nunca la bloquea.

### Paso 3. Bajar el ERP (N-03)

**Dónde:** en el servidor, en tu carpeta personal. **Tarda:** 1 minuto.

```bash
cd ~
git clone https://github.com/alanminana/theburyproject1.git theburyproject
cd ~/theburyproject
git switch --detach <commit del CI en verde>     # en la notebook de prueba podés quedarte en main y saltear esta línea
git status --porcelain                           # no tiene que mostrar nada
```

Siempre con `git clone`, **nunca** copiando la carpeta desde Windows: los finales de línea de Windows rompen los scripts.

Tus datos, en un archivo, para que los comandos de los pasos siguientes funcionen tal cual. No lleva contraseñas:

```bash
nano ~/datos-instalacion.sh
```

Pegá estas seis líneas con tus datos en lugar de los `<...>`, guardá con Ctrl+O y salí con Ctrl+X:

```bash
PROY=theburyproject                 # nombre interno de la instalación: dejarlo así
USUARIO=<tu usuario de Ubuntu>
RESP=/srv/bury-backups              # carpeta de respaldos: la crea el paso 4, no hay que crearla
DOMINIO=<IP del servidor>           # la dirección del ERP: https://<esta IP>, en el local y desde afuera
LAN_CIDR=<red del local, por ejemplo 192.168.1.0/24>   # quién puede ABRIR el ERP: todos los equipos de esa red
ADMIN_FROM=<IP de tu PC>            # quién puede ADMINISTRAR el servidor por SSH: solo esa PC
```

Son datos de la red donde está **el servidor**, no de donde estés vos:

- Las PCs y los celulares del local entran porque están en `LAN_CIDR`.
- Desde afuera, por ejemplo desde tu casa, se entra a la misma dirección con Tailscale. El paso 17 suma esos equipos a `LAN_CIDR`, y
  tu equipo de afuera a `ADMIN_FROM`.
- Si el servidor se muda a otra red, estos datos cambian y la instalación también.
- Si cambia la IP de tu PC, solo se corrige `ADMIN_FROM`, y solo afecta el SSH: por eso conviene reservarla en el router.

**Cada vez que abras una terminal nueva** en el servidor, empezá por:

```bash
cd ~/theburyproject && source ~/datos-instalacion.sh
```

### Paso 4. Preparar el servidor: el bootstrap (N-04)

**Dónde:** en el servidor. **Tarda:** 5 a 10 minutos. **Para qué:** un solo script deja el equipo listo para el ERP:

- el SSH solo con clave;
- el equipo sin suspenderse;
- la hora de Argentina (los respaldos usan la hora local);
- Docker instalado, con la versión fijada;
- el firewall del ERP, que solo deja entrar desde tu red y, si algo falla, cierra en lugar de quedar abierto;
- el firewall del SSH, que solo deja administrar desde tu PC;
- la carpeta de respaldos.

Primero en modo prueba, que solo muestra lo que haría:

```bash
sudo scripts/install/server-linux-bootstrap.sh --user "$USUARIO" --allow-from "$LAN_CIDR" --admin-from "$ADMIN_FROM" \
     --backup-dir "$RESP" --tailscale --harden-ssh --no-sleep --timezone America/Argentina/Buenos_Aires --dry-run
```

Leé la salida: tiene que mencionar tu red y tu PC y no tener errores. Después, el mismo comando **sin** `--dry-run`. Si no vas a usar
Tailscale, sacá `--tailscale`; solo instala el programa, sin conectarlo.

**Salió bien si:**

```bash
systemctl is-active docker bury-firewall bury-firewall-watch     # tres veces "active"
sudo bury-firewall verify
```

Después, **sin cerrar esta ventana**, abrí otra en la PC y entrá con `ssh <usuario>@<IP del servidor>`. Tiene que entrar con la clave.
Recién entonces cerrá la primera con `exit` y seguí en la nueva, empezando por la línea `cd ... && source ...` del paso 3. Volver a
entrar también hace falta para que tu usuario pueda usar Docker.

**Si falla:**

- **«no se pudo detectar el origen de tu sesion SSH»:** estás en la consola del equipo. Agregá `--console`.
- **«tu sesion SSH actual (...) no esta dentro de --admin-from»:** `ADMIN_FROM` no es la IP desde la que estás conectado. Corregila en
  `~/datos-instalacion.sh`: si no, ufw te dejaría afuera.
- **«--admin-from: ... es una red completa»:** `ADMIN_FROM` tiene que ser la IP de un solo equipo, la de tu PC, no la red.
- **«--harden-ssh: ... no tiene ninguna clave»:** tu usuario no tiene clave en `~/.ssh/authorized_keys`. Repetí el paso 2.
- **Docker no arranca:** ver la secuencia `guard` en [Reversión](#reversión).

Docker queda con la versión fijada: un `apt upgrade` no lo cambia, porque un Docker nuevo puede hacer que el firewall cierre el ERP. Para
actualizarlo a propósito, seguir la cabecera de `server-linux-bootstrap.sh`.

### Paso 5. Probar la red (N-05)

**Dónde:** en la PC. **Tarda:** 2 minutos. **Para qué:** comprobar que el firewall deja pasar solo lo que tiene que pasar. El 443 todavía
no responde, porque el ERP no está instalado: se repite después del paso 7.

```powershell
foreach ($p in 22, 443, 1433, 8080, 2019) { '{0} {1}' -f $p, (Test-NetConnection <IP del servidor> -Port $p -WarningAction SilentlyContinue).TcpTestSucceeded }
```

**Salió bien si,** después del paso 7: 22 y 443 en `True`; 1433, 8080 y 2019 en `False`. Desde un equipo fuera de tu red, como el
celular con datos móviles y sin Tailscale, `https://<IP del servidor>` no abre.

El 443 lo filtra el firewall del ERP (`bury-firewall`), no `ufw`: por eso `sudo ufw status` no lo muestra. Detalle:
[red-privada-lan-vpn.md](red-privada-lan-vpn.md) §6.

Prueba de la vigilancia del firewall, solo en el servidor definitivo:

1. Borrar a mano una regla de la cadena: `sudo iptables -D BURY-ERP 1`.
2. Esperar 30 segundos.
3. `cat /var/lib/bury-firewall/estado`: la vigilancia la repuso y dejó un incidente abierto.
4. Cerrarlo con `sudo bury-firewall ack <id>`. Si no sabés el id, `sudo bury-firewall ack` sin nada lo muestra.

## Parte 2. El ERP

### Paso 6. Compilar y revisar la imagen del ERP (N-07)

**Dónde:** en el servidor. **Tarda:** unos 4 minutos. **Para qué:** armar el programa del ERP y revisarlo con Trivy, un escáner de
vulnerabilidades, con el mismo criterio que el CI, antes de instalarlo.

```bash
TAG="theburyproject/erp:$(date -u +%Y%m%d)-$(git rev-parse --short HEAD)"
docker build -t "$TAG" .
bash scripts/install/escanear-imagen.sh --image "$TAG"
```

**Salió bien si:** la última línea dice `OK   compuerta superada`. Antes muestra una tabla de lo crítico y lo alto, que es solo
informativa. Si dice `FAIL compuerta`, hay una vulnerabilidad crítica con arreglo disponible: no instalar esa imagen y avisar.

`TAG` vale solo en esta terminal. Si abrís otra después del paso 7, se recupera así:
`TAG="$(cat ~/theburyproject/.deploy-state/theburyproject/current-image)"`.

Si el servidor tiene menos de 8 GB de RAM libres o no tiene Internet, la imagen se compila en otra PC: ver
[Imagen compilada en otra PC](#imagen-compilada-en-otra-pc).

### Paso 7. Instalar el ERP (N-08)

**Dónde:** en el servidor. **Tarda:** unos 3 minutos. **Para qué:** el instalador hace todo esto:

- crea la configuración (`.env`) con contraseñas al azar;
- crea la base;
- aplica las migraciones;
- levanta el ERP y su HTTPS;
- prueba que responde;
- programa los respaldos.

```bash
sudo -v      # pide tu contraseña ahora, así no la pide a mitad de la instalación
scripts/install/install.sh --admin-email <correo del responsable> --domain "$DOMINIO" --image "$TAG" --backup-dir "$RESP" \
     --fiscal-v2-desde "$(date -u +%Y-%m-%dT%H:%M:%SZ)" --schedule
```

- Cuando pregunta «¿Construir y desplegar el ERP ahora?», escribí `s` y Enter.
- **La dirección del ERP** queda fija en el `.env`: `install.sh` nunca cambia un `.env` que ya existe. Si pusiste mal la IP, se corrige
  reinstalando ([Reversión](#reversión)), antes de cargar datos.
- **`--fiscal-v2-desde`:** el momento desde el que rige el criterio fiscal vigente. En una instalación nueva es ahora: el comando lo
  calcula solo.
- **La contraseña inicial** del administrador (usuario `admin`) aparece **una sola vez**, al crear el `.env`. Copiala al gestor. Si se
  perdió: `grep ^ADMIN_PASSWORD= .env`.
- **El `.env`** tiene todas las contraseñas del servidor: copiá su contenido al gestor antes de seguir (`cat .env`). No lo pegues en
  chats ni correos.

**Salió bien si:** termina con `[migrate] OK` y 0 migraciones pendientes, `/health/ready` en 200 y la prueba de humo en verde. Repetí la
prueba de red del paso 5.

**Si falla:** el instalador explica la causa. Las más comunes son el correo de ejemplo, un `.env` legible por otros usuarios y el puerto
443 ocupado. Se puede volver a ejecutar: nunca pisa un `.env` existente. Antes de cargar datos, una instalación fallida se borra y se
repite ([Reversión](#reversión)).

### Paso 8. Instalar el certificado en tus equipos (N-24)

**Para qué:** el HTTPS del ERP usa una autoridad de certificados propia, la CA de Caddy. Hasta que cada equipo la instala, el navegador
avisa que «la conexión no es privada». Se instala una vez por equipo. Si un equipo tenía la CA de una instalación anterior, hay que
sacarla: cada instalación crea una nueva.

En el servidor, anotá la huella digital (fingerprint) de la CA y pasala por otro canal. En el equipo, comparala antes de instalar:

```bash
openssl x509 -in caddy-root-ca.crt -noout -fingerprint -sha256
```

- **Windows,** en PowerShell como administrador. El script compara la huella y se niega si no coincide:

  ```powershell
  scp <usuario>@<IP del servidor>:theburyproject/caddy-root-ca.crt $env:USERPROFILE\Downloads\
  powershell -ExecutionPolicy Bypass -File <carpeta del repositorio en la PC>\scripts\install\Install-ErpCa.ps1 `
     -CertPath $env:USERPROFILE\Downloads\caddy-root-ca.crt -Sha256 '<huella>' -Scope LocalMachine
  ```

  Para sacar la CA de una instalación anterior, listar las de Caddy con su huella y retirar la vieja por su huella:

  ```powershell
  Get-ChildItem Cert:\LocalMachine\Root, Cert:\CurrentUser\Root | Where-Object Subject -like '*Caddy*' |
     ForEach-Object { '{0}  {1}  {2}' -f $_.PSParentPath.Split(':')[-1], $_.NotBefore, $_.GetCertHashString('SHA256') }
  powershell -ExecutionPolicy Bypass -File <carpeta del repositorio en la PC>\scripts\install\Install-ErpCa.ps1 `
     -Remove -Sha256 '<huella vieja>' -Scope LocalMachine        # con CurrentUser si la lista la mostró ahí
  ```

  Firefox 120 o posterior usa las CA del sistema.
- **Android:**
  1. Pasá el `.crt` al celular.
  2. En Ajustes → Seguridad → Encriptación y credenciales → Instalar un certificado → **Certificado de CA**. El camino cambia según la
     marca, y el celular tiene que tener bloqueo de pantalla.
- **iPhone:**
  1. Abrí el `.crt` en Safari.
  2. Ajustes → Perfil descargado → Instalar.
  3. Ajustes → General → Información → Ajustes de confianza de certificados → activarlo.

**Salió bien si:** `https://<IP del servidor>` abre la pantalla de ingreso sin avisos.

### Paso 9. Cerrar el crédito (N-09)

**Dónde:** en el servidor. **Tarda:** 1 minuto. **Para qué:** el ERP se instala y se importa con todos los cupos de crédito en $0
(decisión del propietario). El script entra con la cuenta inicial, acepta los Términos a tu nombre si están pendientes y deja los cupos en
$0, usando la misma pantalla que una persona. **Tiene que ser antes** del paso 10, porque usa la contraseña inicial.

```bash
python3 scripts/install/cerrar-credito-inicial.py --base "https://$DOMINIO" --ca caddy-root-ca.crt --resolve 127.0.0.1 \
     --env-file .env --nombre-completo "<tu nombre y apellido>"
```

**Salió bien si:** termina sin error. Se puede repetir sin problema. Abrir el crédito es una decisión posterior, por pantalla
(Clientes → «Límites por puntaje»): la escala provisoria es de $200.000 en los puntajes 0 a 5.

### Paso 10. Contraseña definitiva y limpieza (N-10)

**Para qué:** que la contraseña inicial deje de servir y de estar escrita en el servidor.

1. **En el navegador:** entrá con `admin` y la contraseña inicial, y cambiala. Tiene que tener 10 caracteres o más, mayúscula, minúscula
   y un número. La nueva va al gestor.
2. **En el servidor:** sacá la contraseña inicial del `.env`, borrá el contenedor que aplicó las migraciones y reiniciá el ERP:

   ```bash
   sed -i '/^ADMIN_PASSWORD=/d' .env && stat -c %a .env       # tiene que decir 600
   docker compose -p "$PROY" rm -f migrate
   export ERP_IMAGE="$(cat .deploy-state/$PROY/current-image)" && docker compose -p "$PROY" --env-file .env up -d --no-deps app
   ```

3. **La clave de AutoMapper,** cuando la tengas:
   1. `nano .env` y completar `AUTOMAPPER_LICENSE_KEY=`. Se guarda con Ctrl+O y se sale con Ctrl+X; nano conserva los permisos.
   2. Repetir la última línea del punto 2.
   3. Anotar el vencimiento que muestra `docker compose -p "$PROY" logs app | grep -i "license key"`.

### Paso 11. Verificar la instalación (N-11)

**Dónde:** en el servidor. **Tarda:** 1 a 2 minutos. **Para qué:** un solo comando revisa todo y no cambia nada:

- la salud del ERP y las migraciones;
- los puertos y el firewall;
- el HTTPS;
- los respaldos y su programación;
- el SSH, la suspensión y la hora.

```bash
sudo -v && scripts/install/verificar-servidor.sh --project "$PROY" --env-file .env
```

**Salió bien si:** termina con **0 FAIL**. Los WARN son avisos de lo que todavía falta, como la copia externa, el monitor o el
crédito abierto: no invalidan la instalación. Al terminar todo se corre con `--cierre` (paso 20), que exige además las cuentas reales y
la configuración de mora.

## Parte 3. Respaldos

### Paso 12. Primer respaldo y prueba de restauración (N-12)

**Dónde:** en el servidor. **Tarda:** 1 minuto. **Para qué:** comprobar que el respaldo funciona y que se puede restaurar. Desde el
paso 7 ya están programados:

- el completo, todos los días a las 02:30;
- el de la base, cada 15 minutos;
- el de los documentos, a las 13:40;
- una prueba de restauración por semana.

```bash
scripts/backup/backup.sh all && scripts/backup/restore-test.sh
```

**Salió bien si:** las dos terminan en verde y `verificar-servidor.sh` muestra V18 y V18b en PASS.

Horario y retención (decisión del 2026-12-25): rigen los valores por defecto, con 30 días en la copia externa. Con una recuperación
completa se pierden como máximo 15 minutos de la base (P-5) y media jornada de documentos subidos.

### Paso 13. Copia en el disco externo (N-13)

**Dónde:** en el servidor, con el disco USB conectado. **Tarda:** 10 minutos. **Para qué:** tener una copia cifrada en otro disco. Si
el disco interno se rompe, los datos están ahí. El disco queda conectado al servidor, así que no protege de un robo, un incendio o un
virus que cifra archivos: esto lo aceptó el propietario (P-4).

**En la notebook de prueba:** opcional. Sin disco, `verificar-servidor.sh` lo deja en WARN.

```bash
scripts/backup/preparar-disco-externo.sh listar
```

Muestra los discos con su tamaño, modelo y número de serie, y marca el del sistema como NO USAR. Anotá el nombre (`/dev/sdX`) y la
serie del disco USB.

```bash
sudo scripts/backup/preparar-disco-externo.sh preparar --device /dev/<sdX> --serial <SERIE> --user "$USUARIO" --dry-run
sudo scripts/backup/preparar-disco-externo.sh preparar --device /dev/<sdX> --serial <SERIE> --user "$USUARIO"
```

**El segundo comando BORRA todo el disco** y pide escribir la serie para confirmar. Se niega si el disco es el del sistema, si la serie no
coincide o si el disco está en uso. Lo deja montado en `/mnt/bury-respaldo` de modo que, si falta, el servidor arranca igual.

```bash
scripts/backup/preparar-disco-externo.sh configurar --mount /mnt/bury-respaldo --env-file "$PWD/.env"     # sin sudo
scripts/backup/preparar-disco-externo.sh comprobar --mount /mnt/bury-respaldo --env-file "$PWD/.env"
scripts/backup/backup.sh full && scripts/backup/restore-test.sh --offsite
sudo scripts/backup/install-schedule.sh --install --user "$USUARIO" --project "$PROY" --env-file "$PWD/.env" --offsite-restore-test-dom 3
```

- `configurar` crea `backup-offsite.env` con las dos contraseñas de cifrado de la copia. **Copiá ese archivo al gestor**: sin esas
  contraseñas la copia no se puede leer. No las muestra en pantalla.
- `comprobar` tiene que dar todo PASS.
- La última línea suma la prueba de restauración desde el disco, el día 3 de cada mes.

Otros destinos (SFTP en otro sitio o un disco que se rota fuera del local): [backup-restore.md](backup-restore.md) §6. La PC del local no
cuenta como copia fuera del local.

**Si el disco se desconecta:** el respaldo no copia nada al disco interno y avisa la falla. Al reconectarlo: `sudo mount /mnt/bury-respaldo`
y `scripts/backup/backup.sh full`.

### Paso 14. La clave de la CA, aparte (P-6)

**Dónde:** en el servidor. **Tarda:** 3 minutos. **Para qué:** la clave privada de la CA del paso 8 no viaja dentro de los respaldos:
va sellada, y la clave del sello la guarda solo el propietario, en su gestor. Así, quien consiga un respaldo no puede hacerse pasar por
el servidor.

```bash
mkdir -m 700 ~/.bury-sello
scripts/backup/ca-seal-init.sh --out ~/.bury-sello/ca-seal.env
echo "$HOME/.bury-sello/ca-seal.env"          # la ruta completa, para el .env
```

1. Con `nano .env`, cambiar `BACKUP_CA_KEY=include` por `BACKUP_CA_KEY=seal` y completar `BACKUP_CA_SEAL_ENV=` con la ruta que mostró
   el último comando.
2. Copiar `~/.bury-sello/ca-seal.env` al gestor.
3. Comprobarlo:

   ```bash
   scripts/backup/check-custody.sh && scripts/backup/backup.sh files
   ```

**Salió bien si:** `check-custody.sh` no tiene FAIL (C13 en OK) y el respaldo de archivos termina bien.

### Paso 15. Paquete de recuperación (N-14)

**Dónde:** en el servidor y en la PC. **Tarda:** 5 minutos. **Para qué:** los respaldos no incluyen el `.env` ni `backup-offsite.env`,
y sin ellos no se pueden usar. Este paquete los junta en un solo archivo cifrado, que se guarda **fuera** del servidor.

```bash
mkdir -m 700 ~/paquete
scripts/backup/recovery-package.sh create --out ~/paquete        # pide una contraseña nueva, dos veces: al gestor
```

En la PC: `scp <usuario>@<IP del servidor>:paquete/* <carpeta en un pendrive>`. Después, en el servidor: `rm -r ~/paquete`.

**Salió bien si,** en otro equipo con bash y gpg (por ejemplo WSL en la PC, en la carpeta del repositorio):
`bash scripts/backup/recovery-package.sh verify <archivo .gpg>`, con la contraseña del gestor, lista los archivos. También tiene que
pasar `scripts/backup/check-custody.sh` en el servidor sin FAIL.

Repetir este paso cada vez que cambie el `.env`. Qué va a cada lugar: [Custodia](#custodia).

### Paso 16. Reinicio, corte de luz y prueba de independencia (N-15)

**Dónde:** en el servidor y en el equipo. **Tarda:** 20 minutos. **Para qué:** comprobar que el ERP vuelve solo después de un reinicio
y de un corte de luz, y que la instalación no depende de nada armado a mano.

```bash
TAG="$(cat ~/theburyproject/.deploy-state/theburyproject/current-image)"
git clone ~/theburyproject ~/tbp-prueba && cd ~/tbp-prueba
timeout 900 bash scripts/install/test-host-independence.sh --image "$TAG" --out ~/prueba-independencia
cd ~ && rm -rf ~/tbp-prueba
```

Después:

1. `sudo reboot`.
2. Esperar 2 minutos y abrir `https://<IP del servidor>`.
3. Desenchufar el equipo 30 segundos, volver a enchufarlo y esperar 3 minutos.
4. En el servidor: `cd ~/theburyproject && scripts/install/verificar-servidor.sh --project "$PROY" --env-file .env`.

**Salió bien si:** la prueba de independencia termina sin FAIL, el ERP vuelve solo las dos veces y el verificador no tiene FAIL. Esta
prueba no toca la base real: usa una aparte, que borra al terminar.

**En la notebook de prueba:** con la batería, desenchufarla no corta la luz. Alcanza con el reinicio.

## Parte 4. Acceso desde afuera y alertas

### Paso 17. Tailscale, opción A (N-06)

**Dónde:** en la consola de Tailscale (login.tailscale.com), en el servidor y en el celular. **Tarda:** 30 minutos. **Para qué:** entrar
al ERP desde afuera del local con la misma dirección, `https://<IP del servidor>`, sin abrir puertos en el router. Entran dos personas:
el propietario, con la web y el SSH, y el dueño del negocio, solo con la web. **En la notebook de prueba:** opcional; se probó el
2026-12-27 con un celular Android con datos móviles.

1. **Cuentas:**
   1. Entrar a la consola con tu cuenta (Google u otra), crear la tailnet en el plan gratuito y activar la verificación en dos pasos de
      esa cuenta.
   2. Si la tailnet ya tenía una política propia, guardar una copia (*Access controls* → *JSON editor*): la del punto 2 la reemplaza
      entera.
   3. *Users* → *Invite users*: invitar al dueño del negocio como *Member*. Él abre la invitación con **su** cuenta, no con un alias de
      la tuya, y elige esta tailnet. Si la consola pide aprobar su equipo, aprobarlo.
   4. Instalar la app de Tailscale en tu PC y en tu celular, y entrar con tu cuenta.
2. **La política,** en el servidor. La copia con los correos queda en tu carpeta personal, fuera del repositorio, que es público:

   ```bash
   sed -e 's/admin-remoto@example.com/<tu correo de Tailscale>/g' \
       -e 's/usuario-remoto@example.com/<correo del dueño>/g' \
       -e "s#192.168.1.10/32#$DOMINIO/32#g" deploy/tailscale/policy.hujson > ~/politica-tailscale.hujson
   python3 scripts/install/tailscale-policy-check.py ~/politica-tailscale.hujson --profile linux-vm --require-real-identities --lan-ip "$DOMINIO"
   cat ~/politica-tailscale.hujson
   ```

   - Los dos correos tienen que ser exactamente los que muestra *Users*. Cada uno aparece varias veces, en los grupos y en las pruebas
     de la política, y el `sed` los cambia todos.
   - Si el validador da error, corregir los correos y repetir. Nunca borrar pruebas para que pase.
   - Copiar lo que muestra `cat`, desde la primera `{` hasta la última `}`, y pegarlo en *Access controls* → *JSON editor* → *Save*. La
     consola corre las pruebas: tienen que pasar.
   - Va antes del punto 3: sin la política, Tailscale rechaza la etiqueta del servidor.
3. **Conectar el servidor:**

   ```bash
   scripts/install/tailscale-conectar.sh --lan-ip "$DOMINIO" --dry-run     # solo muestra lo que va a hacer
   sudo scripts/install/tailscale-conectar.sh --lan-ip "$DOMINIO"
   ```

   - El modo prueba tiene que mostrar una sola ruta, `<IP del servidor>/32`, la etiqueta `tag:erp` y `--netfilter-mode=nodivert`.
   - El segundo comando muestra un enlace: abrilo, entrá con tu cuenta y autorizá el equipo. No lo compartas.
   - El servidor queda en la tailnet con el nombre `tbp` (`--hostname` lo cambia). Puede terminar avisando que la ruta está pendiente:
     se aprueba en el punto 4.
4. **En la consola,** en *Machines* → `tbp`:
   - *Edit route settings*: marcar solo `<IP del servidor>/32` y guardar, sin «exit node»;
   - *Key expiry*: si dice que vence, *Disable key expiry*. Un equipo que entró con etiqueta suele tenerla desactivada.

   Después, `sudo scripts/install/tailscale-conectar.sh --lan-ip "$DOMINIO" --verificar`, que no cambia nada, tiene que mostrar
   nodivert, `tag:erp` y la ruta anunciada y aprobada.
5. **Abrir la web a Tailscale.** Hasta acá el celular ya llega al servidor, pero la página no abre: el firewall del ERP solo deja entrar
   a la red del local, y Chrome muestra `ERR_CONNECTION_ABORTED` o tarda y corta. Hay que sumar la red de Tailscale a quién puede abrir
   el ERP:
   1. `nano ~/datos-instalacion.sh` y, al final de la línea `LAN_CIDR`, agregar `,100.64.0.0/10`, sin espacios. Por ejemplo:
      `LAN_CIDR=192.168.1.0/24,100.64.0.0/10`. Guardar, salir y cargar el cambio con `source ~/datos-instalacion.sh`.
   2. Repetir el comando del paso 4, primero con `--dry-run`. Tiene que mostrar tu red y `100.64.0.0/10@tailscale0`: el firewall ata la
      red de Tailscale a su interfaz, para que ningún equipo del local se haga pasar por ella. Después, el mismo comando sin `--dry-run`.

   Hacerlo sin nadie usando el ERP y con la consola del equipo a mano. Si el firewall no se puede aplicar, detiene Docker y el ERP queda
   cortado, porque falla cerrado. El SSH queda igual, porque `ADMIN_FROM` no cambió. Al terminar dice «El ERP ya esta instalado en este
   clon»: no hay que repetir `install.sh`.

   **Salió bien si** `sudo cat /etc/bury/firewall.conf` muestra `ALLOW_FROM="<tu red> 100.64.0.0/10@tailscale0"` y
   `sudo bury-firewall verify` no da error.
6. **SSH desde afuera,** opcional y solo para vos:
   - En la línea `ADMIN_FROM`, agregar la IP 100.x de cada equipo desde el que vas a administrar, separadas por comas. Por ejemplo:
     `ADMIN_FROM=192.168.1.20,100.101.2.3`. La muestra la app de Tailscale de ese equipo, y en una PC también `tailscale ip -4`; no
     cambia mientras el equipo siga en la tailnet.
   - `source ~/datos-instalacion.sh` y repetir el paso 4, como en el punto 5.
   - Antes de cerrar la sesión, probar entrar desde otra ventana.
   - Si después sacás una IP de esa línea y repetís el paso 4, el bootstrap le quita el acceso a ese equipo.

**Salió bien si:**

- `sudo scripts/install/tailscale-conectar.sh --lan-ip "$DOMINIO" --verificar` no muestra ninguna FALLA;
- desde el celular, con el Wi-Fi apagado y Tailscale encendido, `https://<IP del servidor>` abre el ERP sin aviso de certificado. Para
  eso el celular tiene instalada la CA (paso 8);
- con Tailscale apagado, no abre;
- desde la PC del local, sigue abriendo como antes;
- el dueño, con su cuenta y fuera del local, abre la web pero no el SSH. En una PC con Windows y PowerShell:
  `Test-NetConnection <IP del servidor> -Port 443 -InformationLevel Quiet` da `True` y con `-Port 22` da `False`.

Windows, macOS, Android e iOS aceptan la ruta del servidor sin configurar nada. Una PC con Linux necesita
`sudo tailscale set --accept-routes=true`.

**Si falla:**

- **El celular se conecta a Tailscale pero la página no abre:** falta el punto 5, o se repitió el paso 4 sin el `source`. Mirar
  `sudo cat /etc/bury/firewall.conf`.
- **Tailscale rechaza la etiqueta `tag:erp`:** la política no está guardada en la consola, o tu correo no es exactamente el de
  *Users*. Repetir el punto 2.
- **El celular no ve el servidor:** la app tiene que estar en la misma tailnet, y el equipo aprobado en la consola.
- **La ruta sigue pendiente:** aprobarla en *Machines* (punto 4) y repetir `--verificar`.
- **Para cerrar el acceso desde afuera:** sacar `,100.64.0.0/10` de la línea `LAN_CIDR`, hacer `source` y repetir el paso 4. Después,
  en la consola, desmarcar la ruta del servidor.

Detalle: [p05-tailscale-acceso-remoto.md](p05-tailscale-acceso-remoto.md).

### Paso 18. Monitor y alertas (N-16 a N-19)

**Para qué:** que te llegue un aviso por Telegram si el ERP se cae, si un respaldo falla o si el disco se llena, y que Healthchecks.io
avise si el servidor entero deja de responder. **En la notebook de prueba:** opcional.

```bash
sudo bash scripts/monitoring/instalar-agente.sh
sudo scripts/monitoring/instalar-servicio.sh --project "$PROY" --backup-dir "$RESP" --base-url "https://$DOMINIO" \
     --ca-file caddy-root-ca.crt --enable                   # con el disco externo: agregar --keep-offsite
sudo bash scripts/monitoring/activar-canales.sh --telegram --heartbeat
```

- `activar-canales.sh` pide el token del bot de Telegram, el chat y la dirección del check de Healthchecks.io. No los muestra, y manda un
  mensaje de prueba.
- Con el disco externo: agregar `/mnt/bury-respaldo` a `disk_paths` en `/etc/bury-monitor/config.json`.
- Observador en la PC (N-19), con los cuatro datos obligatorios:
  `scripts\monitoring\observador-pc\instalar-observador.ps1 -Ip <IP del servidor> -Domain <IP del servidor> -SshUser <usuario> -Gateway <IP del router>`.
- Cómo crear el bot y el check: [monitoreo-alertas.md](monitoreo-alertas.md). Las pruebas con recepción humana (N-18) están en
  [p08-receptor-alertas-procedimiento.md](p08-receptor-alertas-procedimiento.md).

**Salió bien si:** `systemctl is-active bury-monitor` dice `active`, te llegó el mensaje de prueba y V23 da PASS.

## Parte 5. Cuentas, configuración y datos

### Paso 19. Cuentas (N-20)

En el navegador, con la cuenta inicial, en **Seguridad → Usuarios**:

1. Crear tu SuperAdmin y uno de recuperación. La contraseña del de recuperación va al gestor y no se usa en el día a día. Cada uno
   entra, acepta los Términos con su nombre y fija su contraseña. No seguir hasta que los dos hayan entrado.
2. Personal: una cuenta por persona real, con el rol mínimo, su sucursal y, quien opere caja, su caja. Los permisos de cada rol se
   revisan en **Seguridad → Roles**; ningún cambio de permisos se hace por script.
3. Desactivar la cuenta inicial **después** de comprobar los dos SuperAdmin.

### Paso 20. Configuración inicial (N-21), en este orden y siempre por pantalla

1. Empresa (datos fiscales y del comprobante).
2. Orígenes de fondos y cajas; padrón de cajas con Cajero y Vendedor.
3. Medios de pago y recargos (el −5 % / +3 % de referencia **no** está aprobado: cargar los que defina el propietario).
4. Tarjetas y planes.
5. Envío y armado.
6. **Mora → Configuración:** gracia 12 días. **Punitorios:** 0 % / 30 días / gracia 12, activa (criterio 9; la instalación no los siembra).
7. **Configuración de pagos → Crédito personal** (`/ConfiguracionPago/CreditoPersonal`): revisar y guardar una vez (ADV2-1).
8. El crédito queda cerrado, con los cupos en $0 desde el paso 9, y la importación de maestros se hace así.
9. Control de cierre:

   ```bash
   sudo -v && scripts/install/verificar-servidor.sh --project "$PROY" --env-file .env --cierre
   scripts/ops/permisos-circuito-venta.sh verificar --env-file .env --project "$PROY"
   ```

   Tiene que dar 0 FAIL: dos SuperAdmin reales, la contraseña inicial fuera del `.env` y la mora configurada. El circuito Vendedor →
   Cajero ya viene aplicado: el segundo comando solo lo comprueba.

Controles de la base limpia, de solo lectura:

- `def01-permisos-documentales.sql` con `DryRun = 1`: 0 pendientes.
- En una base limpia **no** se ejecutan `permisos-circuito-venta.sh aplicar`, `def01` con `DryRun = 0` ni B-1: ya vienen aplicados.
- Una base limpia trae **643 permisos activos**: Administrador 193, Cajero 25, Contador 28, Gerente 115, Repositor 17, SuperAdmin 206,
  Técnico 23 y Vendedor 36. Contarlos y anotarlos en R-05; una diferencia se explica antes de seguir.

### Paso 21. Datos: maestros y stock (N-22)

Clientes, proveedores y productos se importan con el paquete de maestros del sistema anterior. El stock contado se carga después con la
planilla de stock. Sin stock no se vende.

- Importación en el servidor: [importacion-maestros/procedimientos.md](importacion-maestros/procedimientos.md), «En el servidor (Docker)».
  Hace falta `sudo apt install -y p7zip-full` para abrir el paquete.
- Stock: [«Cargar el stock contado»](planillas/procedimientos.md#cargar-el-stock-contado), desde Inventario › Productos › «Importar / Exportar» ›
  «Importar stock contado…».

**Salió bien si:** los diagnósticos de unidades y documentos y los invariantes financieros dan 0.

### Paso 22. Salida a producción (N-23 a N-28)

| # | Qué hacer | Pasa si |
|---|---|---|
| N-23 | CSP en `ReportOnly`, con la autorización 1 (responsable y suplente del archivado diario) | El centinela registra a través de Caddy |
| N-25 | `verificar-post-despliegue.py` una vez por rol | Todos los roles OK |
| N-26 | **Punto de vuelta atrás limpio:** `backup.sh all`, `restore-test.sh`, la copia externa y un paquete de recuperación nuevo | Los tres en verde |
| N-27 | Primera operación real, P1 a P9 de [fase-6-aceptacion.md](dolarizacion/fase-6-aceptacion.md): apertura de caja, una venta del Vendedor confirmada y facturada por el Cajero, cierre de caja | `p02-verificar-instalacion.sql`: V2, y Subtotal + IVA = Total |
| N-28 | Piloto de 30 días: revisión semanal, restore-test semanal y externo mensual | Sin alertas abiertas |

### Datos que hay que juntar antes de los pasos 20 y 21

La planilla `carga-inicial-piloto.xlsx` (fuera del repositorio) tiene una hoja por grupo, en el orden de carga:

| Hoja | Qué | Dónde se carga |
|---|---|---|
| 1-Empresa | Razón social, CUIT, condición frente al IVA, domicilio, datos del comprobante | Configuración de la empresa |
| 3-Usuarios | Personas, rol mínimo, sucursal, caja | Seguridad → Usuarios (paso 19) |
| 4-Cajas y 5-Orígenes de fondos | Cajas, cajero asignado, orígenes | Caja → configuración |
| 6-Medios de pago y 6b-Planes de tarjeta | Medios, recargos o descuentos, tarjetas, planes y cuotas | Configuración de pagos |
| 7-Envío y armado | Costos y reglas | Servicios de venta |
| 8-Categorías y marcas, 9-Proveedores, 10-Productos | Catálogo inicial, proveedores, precios y stock | Catálogo, Proveedores, Productos (paso 21) |
| 11-Equipos | PCs, teléfonos e impresoras que usan el ERP | Paso 8 |
| 12-Decisiones | Lo que decide el propietario | [Decisiones](#decisiones-del-propietario) |

## Actualizar el ERP

**Dónde:** en el servidor. **Tarda:** de 10 a 15 minutos con la base vacía (en la prueba, compilar llevó 4 e instalar 3); con datos, más.
**Para qué:** pasar el ERP a la última versión de GitHub, o comprobar que ya la tiene. El mismo comando sirve para las dos cosas.

```bash
cd ~/theburyproject
scripts/install/actualizar.sh
```

- **«YA ESTA EN LA ULTIMA VERSION»:** no hay nada nuevo. Pide la contraseña de Ubuntu y revisa la instalación, sin cambiar nada.
- **Hay una versión nueva:** muestra qué trae y pregunta `¿Actualizar ...? [s/N]`. Con `s` la instala; con Enter no cambia nada.
  Antes de instalar compila la imagen, la revisa con Trivy y hace un respaldo completo con prueba de restauración. Al terminar borra
  las imágenes viejas del ERP, salvo la instalada y la anterior, que sirve para volver atrás, y achica la caché de compilación de Docker.
  Así el disco no se llena con los meses.
- **«CAMBIA LA BASE»:** la versión trae migraciones y se aplican solas al instalar. Con datos reales, responder `s` es autorizarlas.
- **«el CI de esa version todavia no termino»:** GitHub todavía está probando esa versión. Repetir en unos minutos.
- **«esta en ROJO»:** esa versión falló las pruebas y no se instala.
- **«GitHub limito las consultas»:** sin cuenta, GitHub responde 60 consultas por hora a cada conexión a Internet, sumando las de todos
  los equipos de la red. Repetir desde la hora que indica el mensaje. No se cambió nada.

**Salió bien si** termina con `ERP actualizado a theburyproject/erp:...` y `Verificacion sin FAIL`. Después:

1. hacer de nuevo el [paso 15](#paso-15-paquete-de-recuperación-n-14), el paquete de recuperación;
2. hacer lo que el script liste en «despues de actualizar va a hacer falta», si lista algo. Por ejemplo, repetir el bootstrap cuando cambió
   el firewall.

Si la instalación falla, el script dice cómo quedó el ERP:

- **«sigue funcionando la version anterior»** o **«se volvio a la anterior»:** no se perdió nada. Pasar los mensajes a quien mantiene el ERP.
- **«NO vuelve solo»:** la versión traía migraciones y la base pudo cambiar. No repetir: seguir
  [deploy-rollback.md](deploy-rollback.md), «fallo después de migrar».

Para solo mirar si hay algo nuevo, sin instalar ni revisar: `scripts/install/actualizar.sh --revisar`.

## Si algo sale mal

| Qué pasa | Qué hacer |
|---|---|
| El navegador dice «la conexión no es privada» | Falta la CA en ese equipo (paso 8), o está la de una instalación anterior: sacarla e instalar la nueva |
| El celular no abre `https://<IP>` en el local | ¿Está en el Wi-Fi del local? ¿La IP es la reservada? `Test-NetConnection` desde la PC (paso 5) |
| No abre desde afuera | Tailscale encendido en el celular; en la consola, la ruta aprobada (paso 17, punto 4); en el servidor, la red de Tailscale en `/etc/bury/firewall.conf` (paso 17, punto 5) |
| El SSH ya no entra | Desde la consola del equipo: `sudo ufw status numbered` para ver desde dónde se permite, y repetir el bootstrap con la IP correcta en `--admin-from` y con `--console` |
| La IP del servidor cambió | Volver a la reservada: revisar la reserva en el router y reiniciar el servidor. Cambiar la dirección del ERP ya instalado no está cubierto acá: es una tarea aparte |
| Perdí la contraseña inicial | `grep ^ADMIN_PASSWORD= .env` (solo hasta el paso 10) |
| Docker no arranca | La secuencia `guard` de [Reversión](#reversión). Nunca `bury-firewall remove` ni borrar a mano el ajuste de Docker |
| Un comando pide la contraseña a mitad de camino | Escribirla. Para que no pase, `sudo -v` justo antes |
| `verificar-servidor.sh` da FAIL | El mensaje dice qué falta. Corregirlo y repetir; nunca seguir con un FAIL |

## Imagen compilada en otra PC

Para un servidor sin Internet o con poca memoria. En una PC con Docker, en un clon del repositorio en el **mismo commit**:

```bash
TAG="theburyproject/erp:$(date -u +%Y%m%d)-$(git rev-parse --short HEAD)"
docker build -t "$TAG" .
bash scripts/install/escanear-imagen.sh --image "$TAG"
bash scripts/install/imagen-exportar.sh --image "$TAG" --out <carpeta nueva en un pendrive> --con-dependencias
```

En el servidor: `bash scripts/install/imagen-cargar.sh --dir <carpeta del pendrive>`. Revisa todo antes de cargar nada y muestra el `TAG`
que va en el paso 7.

- `--con-dependencias` suma SQL Server, Caddy, alpine y rclone. El paquete pesa unos 520 MB más el ERP.
- Para usar esas dependencias sin Internet, el Docker del servidor tiene que usar el almacén containerd: `docker info` muestra
  `io.containerd.snapshotter`. Es lo que trae un Docker 29 instalado de cero.
- El Docker Desktop de la PC de desarrollo no exporta bien la imagen de SQL Server, y el script lo detecta y se detiene. Exportar desde
  otro equipo.

## Custodia

Lo que **no** está en los respaldos se guarda aparte. Lo guarda una sola persona, el propietario (decisión del 2026-12-26). Si pierde la
contraseña del paquete, los respaldos no se pueden volver a levantar en otro equipo.

| Pieza | Dónde | Hecho |
|---|---|---|
| `.env` y `backup-offsite.env` (también dentro del paquete de recuperación) | Gestor y paquete fuera del servidor | ☐ |
| Contraseña del paquete de recuperación | Gestor, en un lugar distinto del paquete | ☐ |
| Contraseñas de cifrado de la copia externa (`backup-offsite.env`) | Gestor | ☐ |
| `ca-seal.env`, la clave del sello de la CA (paso 14) | Gestor, separada de los respaldos ([backup-ca-key-custodia.md](backup-ca-key-custodia.md)) | ☐ |
| Clave de AutoMapper y su vencimiento | Gestor; recordatorio a los 11 meses | ☐ |
| Acceso a GitHub y a Tailscale (cuenta y segundo factor) | Independiente del servidor | ☐ |

Con SFTP o con una copia local cifrada con LUKS hay piezas de más: [operacion-servidor-ubuntu.md](operacion-servidor-ubuntu.md) §3.2.
`/etc/bury/firewall.conf` y `/etc/bury-monitor/*.env` no se custodian: se rehacen con el bootstrap y con `activar-canales.sh`.

## Reversión

| Situación | Vuelta atrás | Límite |
|---|---|---|
| Antes de cargar datos (falla en los pasos 7 a 20) | Reinstalar: `docker compose -p "$PROY" down -v`, revisar el `.env` (para cambiar la dirección del ERP, borrarlo con `rm .env`) y volver a `install.sh`. `down -v` borra también la CA: repetir el paso 8 en cada equipo. No hay imagen anterior para `rollback.sh` | Sin pérdida: no hay datos |
| Una actualización posterior falla (migración de categoría A) | Antes de cada actualización, anotar la imagen en uso: `ANTERIOR="$(cat .deploy-state/$PROY/current-image)"` (y en el registro de evidencias). Si falla: `scripts/deploy/rollback.sh --to-image "$ANTERIOR" --confirm-compatible --env-file .env --project "$PROY"` **antes** de cambiar el clon; después `git switch --detach <SHA anterior>`. Sin `--to-image`, `rollback.sh` usa `previous-image`, que `deploy.sh` solo escribe cuando una actualización termina bien | Nunca `prune` de la imagen anterior; con control de esquema, nombrar cada migración posterior en `ERP_MIGRACIONES_TOLERADAS` ([deploy-rollback.md](deploy-rollback.md)) |
| Categoría B o C, o datos dañados | `backup.sh full` → detener `app` → `restore-sql.sh --backup <full previo> --overwrite --confirm-overwrite …` → `rollback.sh --to-image "$ANTERIOR" --confirm-compatible …` → arrancar `app` | Se pierde lo posterior al respaldo; los archivos subidos no vuelven; no ejecutar el `compose up` que sugiere `restore-sql.sh` |
| Pérdida del equipo | [operacion-servidor-ubuntu.md](operacion-servidor-ubuntu.md) §6: bootstrap, `recovery-package.sh extract`, respaldos, `recover.sh --plan --with-logs` y después `--apply --with-logs` | Nada de `install.sh`, `deploy.sh` ni `up` antes de «recover OK» |
| Docker no arranca por el firewall | `sudo bury-firewall guard && sudo systemctl reset-failed docker && sudo systemctl start docker && sudo systemctl start bury-firewall` | Nunca `bury-firewall remove` ni borrar el drop-in |
| CSP | Volver a `ReportOnly` (5 minutos o menos) | — |
| SQL Server, si se actualiza después | R1 o R2 de [sqlserver-actualizacion.md](sqlserver-actualizacion.md) §4 | Solo lo anterior a descongelar |

## Registro de evidencias

Una fila por paso, con fecha, quién y la evidencia (salida resumida, captura o archivo). Sin secretos.

| Paso | Fecha y quién | Resultado | Evidencia |
|---|---|---|---|
| G-1 a G-4 (solo el servidor definitivo) | | | |
| Pasos 1 a 5: equipo, bootstrap y red (N-01 a N-05) | | | |
| Paso 6: imagen y Trivy (N-07) | | | |
| Paso 7: `install.sh` (N-08) | | | |
| Paso 8: CA en cada equipo, con la huella (N-24) | | | |
| Paso 9: crédito cerrado (N-09) | | | |
| Paso 10: contraseña, `migrate`, AutoMapper y su vencimiento (N-10) | | | |
| Paso 11: `verificar-servidor.sh` (N-11) | | | |
| Paso 12: primer respaldo y restore-test (N-12) | | | |
| Paso 13: disco externo y restore-test externo (N-13) | | | |
| Paso 14: clave de la CA sellada (P-6) | | | |
| Paso 15: paquete verificado en otro equipo (N-14) | | | |
| Paso 16: independencia, reinicio y corte (N-15) | | | |
| Paso 17: Tailscale (N-06) | | | |
| Paso 18: monitoreo con recepción humana (N-16 a N-19) | | | |
| Paso 19: cuentas (N-20) | | | |
| Paso 20: configuración y `--cierre` (N-21); R-05, permisos de la base limpia (cifra) | | | |
| Pasos 21 y 22 (N-22 a N-26) | | | |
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
