#!/usr/bin/env bash
# DISCO USB EXTERNO para la copia externa cifrada de los respaldos (overlay docker-compose.offsite-disk.yml: rclone `local` + `crypt`).
# Reemplaza los pasos manuales de docs/backup-restore.md §6.2: formatear, montar sin bloquear el arranque, proteger el punto de montaje y
# dejar configurado el ERP. Un solo disco por instalacion.
#
#   scripts/backup/preparar-disco-externo.sh listar
#       (solo lectura) discos enteros con tamaño, modelo, serie y particiones; el disco del sistema (el que tiene /) sale como NO USAR.
#   sudo scripts/backup/preparar-disco-externo.sh preparar --device /dev/sdX --serial <SERIE> --user <usuario del ERP>
#                                                         [--mount /mnt/bury-respaldo] [--label bury-respaldo] [--yes] [--dry-run]
#       (root, BORRA TODO EL DISCO) se niega si no es un disco entero, si es el del sistema, si tiene algo montado o si la serie no coincide
#       EXACTAMENTE. Sin --yes pide escribir la serie (con --yes igual exige --serial coincidente). GPT + una particion ext4, punto de montaje
#       inmutable (chattr +i: con el disco ausente nadie escribe ahi), /etc/fstab por UUID con nofail (el servidor arranca aunque falte el disco;
#       copia previa del fstab), mount, findmnt y <mount>/bury (0700, dueño el usuario). --dry-run: valida y muestra el plan, sin root.
#   scripts/backup/preparar-disco-externo.sh comprobar --mount <M> [--env-file .env] [--user <usuario>]
#       (solo lectura) fstab con nofail, montado, en otro disco que /, <M>/bury con dueño (default: este usuario) y modo 700, espacio libre;
#       con --env-file: BACKUP_OFFSITE_DISK_DIR dentro del montaje, el overlay en COMPOSE_FILE y el resto de la configuracion de §6.2.
#       Una linea PASS/FAIL por control; exit 0 solo si todo pasa.
#   scripts/backup/preparar-disco-externo.sh configurar --mount <M> --env-file <.env> [--min-free-gb N] [--dry-run]
#       (como el usuario del ERP, SIN sudo) backup-offsite.env del repo (rclone local + crypt) con DOS claves nuevas generadas con la imagen
#       rclone fijada del compose y `rclone obscure -` por stdin (nunca en argv), 0600, sin pisar uno existente; claves del .env (copia previa,
#       0600): COMPOSE_PATH_SEPARATOR, COMPOSE_FILE (+overlay), BACKUP_OFFSITE_DISK_DIR=<M>/bury, BACKUP_REMOTE, BACKUP_OFFSITE_MARKER,
#       BACKUP_REQUIRE_OFFSITE=true y BACKUP_MIN_FREE_GB=N (default 20) si hoy vale 0; y el centinela (rclone touch) con el disco verificado.
#       Nunca imprime secretos.
#
# Codigos: 0 ok | 1 uso o comprobacion fallida | 8 prerequisito (root, herramienta, docker, disco no montado) | 9 rechazo de seguridad
# Pruebas: scripts/backup/test-preparar-disco-externo.sh (binarios simulados; BURY_DISCO_FSTAB reemplaza /etc/fstab SOLO en pruebas).
# shellcheck source=lib.sh
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"
# shellcheck source=../lib/dotenv.sh
source "$REPO_DIR/scripts/lib/dotenv.sh"

EX_RECHAZO=9
FSTAB=${BURY_DISCO_FSTAB:-/etc/fstab}
OVERLAY=docker-compose.offsite-disk.yml
OPCIONES_FSTAB="defaults,nofail,noatime,x-systemd.device-timeout=10s"
MARCA_FSTAB="# bury-respaldo: disco externo de los respaldos (scripts/backup/preparar-disco-externo.sh preparar)"
REMOTO=secure:erp
LIBRE_MIN_GB=5   # comprobar: con menos espacio libre en el disco externo la copia no entra

CMD=${1:-}; if (( $# )); then shift; fi
DEV="" SERIAL="" RUN_USER="" CHK_USER="" MNT=/mnt/bury-respaldo LABEL=bury-respaldo YES=0 DRY=0 ENV_FILE="" MIN_FREE_GB=20
while (( $# )); do
  case "$1" in
    --device) DEV="${2:-}"; shift 2 ;;
    --serial) SERIAL="${2:-}"; shift 2 ;;
    --user) RUN_USER="${2:-}"; CHK_USER="${2:-}"; shift 2 ;;
    --mount) MNT="${2:-}"; shift 2 ;;
    --label) LABEL="${2:-}"; shift 2 ;;
    --env-file) ENV_FILE="${2:-}"; shift 2 ;;
    --min-free-gb) MIN_FREE_GB="${2:-}"; shift 2 ;;
    --yes) YES=1; shift ;;
    --dry-run) DRY=1; shift ;;
    -h|--help) sed -n '2,26p' "$0"; exit 0 ;;
    *) die $EX_USAGE "argumento desconocido: $1 (ver --help)" ;;
  esac
done

# ------------------------------------------------------------------------------------------------------------------ utilidades
mnt_valido() {
  MNT=${MNT%/}
  [[ "$MNT" =~ ^/[A-Za-z0-9_.-]+/[A-Za-z0-9_./-]+$ && "$MNT" != *"/../"* && "$MNT" != */.. && "$MNT" != *"/./"* && "$MNT" != */. && "$MNT" != *"//"* ]] \
    || die $EX_USAGE "--mount debe ser una ruta absoluta normalizada de dos niveles o mas (p. ej. /mnt/bury-respaldo), sin espacios ni ':'"
}
campo() { lsblk -dno "$1" "$2" 2>/dev/null | head -n1 | sed 's/^[[:space:]]*//; s/[[:space:]]*$//' || true; }   # campo <COLUMNA> <disco>
settle() { if command -v udevadm >/dev/null 2>&1; then udevadm settle --timeout=15 >/dev/null 2>&1 || true; fi; }

# Discos (/dev/...) que sostienen `/` (particion, LVM o RAID incluidos). Vacio si no se puede determinar.
discos_sistema() {
  local src; src=$(findmnt -n -v -o SOURCE / 2>/dev/null | tail -n1 || true)
  src=${src%%\[*}
  [[ "$src" == /dev/* ]] || return 0
  lsblk -nsrpo NAME,TYPE "$src" 2>/dev/null | awk '$2 == "disk" { print $1 }' | sort -u || true
}
montajes() { lsblk -nro MOUNTPOINTS "$1" 2>/dev/null | tr -d '[:space:]' || true; }   # montajes <disco> -> vacio si nada montado (ni swap)

# Ultima linea activa de fstab cuyo punto de montaje es $MNT.
fstab_linea() {
  [[ -r "$FSTAB" ]] || return 0
  awk -v m="$MNT" '/^[[:space:]]*#/ || NF < 4 { next } { t = $2; gsub(/\\040/, " ", t); if (t != "/") sub(/\/+$/, "", t); if (t == m) l = $0 } END { if (l != "") print l }' "$FSTAB"
}

CHK_FAILS=0
chk_ok()   { printf 'PASS %s\n' "$*"; }
chk_fail() { CHK_FAILS=$((CHK_FAILS + 1)); printf 'FAIL %s\n' "$*"; }

# Controles del disco montado (solo lectura). chequeos_disco <dueño esperado de <M>/bury>
chequeos_disco() {
  local u=$1 line opts src dm dr own mode free
  line=$(fstab_linea)
  if [[ -z "$line" ]]; then
    chk_fail "fstab: no hay ninguna linea para $MNT en $FSTAB (la agrega 'preparar')"
  else
    opts=$(awk '{ print $4 }' <<<"$line")
    if [[ ",$opts," == *,nofail,* ]]; then chk_ok "fstab: $MNT con nofail (el servidor arranca aunque falte el disco)"
    else chk_fail "fstab: la linea de $MNT NO tiene nofail: si el disco falta el servidor no arranca solo (opciones: $opts)"; fi
  fi
  src=$(findmnt -rn --mountpoint "$MNT" -o SOURCE 2>/dev/null | head -n1 || true)
  if [[ -n "$src" ]]; then chk_ok "montado: $MNT <- $src"; else chk_fail "montado: $MNT NO esta montado (¿disco desconectado? conectar y 'sudo mount $MNT')"; fi
  dm=$(stat -c %d "$MNT" 2>/dev/null || true); dr=$(stat -c %d / 2>/dev/null || true)
  if [[ -n "$dm" && -n "$dr" && "$dm" != "$dr" ]]; then chk_ok "dispositivo: $MNT esta en otro disco que /"
  else chk_fail "dispositivo: $MNT esta en el mismo disco que / (o no existe): el disco externo no esta montado"; fi
  if [[ -d "$MNT/bury" ]]; then
    own=$(stat -c %U "$MNT/bury" 2>/dev/null || echo "?"); mode=$(stat -c %a "$MNT/bury" 2>/dev/null || echo "?")
    if [[ "$own" == "$u" && "$mode" == 700 ]]; then chk_ok "$MNT/bury: dueño $own, modo $mode"
    else chk_fail "$MNT/bury: dueño $own, modo $mode (debe ser $u y 700)"; fi
  else
    chk_fail "$MNT/bury no existe (lo crea 'preparar' con el disco montado)"
  fi
  free=$(df -PB1 "$MNT" 2>/dev/null | awk 'NR == 2 { print $4 }' || true)
  if is_uint "$free"; then
    if (( free >= LIBRE_MIN_GB * 1073741824 )); then chk_ok "espacio libre en $MNT: $((free / 1073741824)) GiB"
    else chk_fail "espacio libre en $MNT: $((free / 1073741824)) GiB (< $LIBRE_MIN_GB GiB: la copia externa no entra)"; fi
  else
    chk_fail "espacio libre en $MNT: no se pudo medir"
  fi
}

# ------------------------------------------------------------------------------------------------------------------ listar
cmd_listar() {
  local sys disks d mark
  command -v lsblk >/dev/null 2>&1 || die $EX_PREREQ "falta lsblk (util-linux)"
  sys=$(discos_sistema)
  [[ -n "$sys" ]] || echo "AVISO: no se pudo determinar el disco del sistema (el que tiene /): NO preparar ningun disco hasta identificarlo"
  disks=$(lsblk -dnrpo NAME,TYPE 2>/dev/null | awk '$2 == "disk" { print $1 }' || true)
  [[ -n "$disks" ]] || die $EX_PREREQ "lsblk no lista ningun disco"
  while IFS= read -r d; do
    if grep -qxF -- "$d" <<<"$sys"; then mark="<<< DISCO DEL SISTEMA (tiene /): NO USAR >>>"
    elif [[ -n "$(montajes "$d")" ]]; then mark="(tiene algo montado o swap: no se puede preparar)"
    else mark="candidato, serie '$(campo SERIAL "$d")'"; fi
    echo; echo "== $d  $mark"
    lsblk -o NAME,SIZE,MODEL,SERIAL,TRAN,FSTYPE,LABEL,UUID,MOUNTPOINTS "$d" 2>/dev/null || true
  done <<<"$disks"
  echo
  echo "Siguiente paso, con el disco USB correcto identificado por modelo, tamaño y serie (la serie se copia tal cual):"
  echo "  sudo scripts/backup/preparar-disco-externo.sh preparar --device /dev/sdX --serial <SERIE> --user <usuario del ERP> --dry-run"
}

# ------------------------------------------------------------------------------------------------------------------ preparar (root, destructivo)
fstab_escribir() { # fstab_escribir <uuid>: reemplaza la linea previa del mismo punto de montaje (idempotente), con copia previa fechada
  local uuid=$1 tmp bak
  [[ -f "$FSTAB" ]] || die $EX_PREREQ "no existe $FSTAB"
  bak="$FSTAB.antes-bury-respaldo-$(date +%Y%m%d-%H%M%S)"
  [[ ! -e "$bak" ]] || bak="$bak-$$"
  cp -p -- "$FSTAB" "$bak" || die $EX_PREREQ "no se pudo copiar $FSTAB a $bak"
  tmp=$(mktemp "$FSTAB.bury.XXXXXX") || die $EX_PREREQ "no se pudo crear un temporal junto a $FSTAB"
  if awk -v m="$MNT" -v marca="$MARCA_FSTAB" '
       $0 == marca { next }
       /^[[:space:]]*#/ || NF < 2 { print; next }
       { t = $2; gsub(/\\040/, " ", t); if (t != "/") sub(/\/+$/, "", t); if (t == m) next; print }' "$FSTAB" >"$tmp" \
     && printf '%s\nUUID=%s %s ext4 %s 0 2\n' "$MARCA_FSTAB" "$uuid" "$MNT" "$OPCIONES_FSTAB" >>"$tmp" \
     && chmod 644 "$tmp" && mv -f -- "$tmp" "$FSTAB"; then
    log INFO "fstab: UUID=$uuid $MNT ext4 $OPCIONES_FSTAB 0 2 (copia previa: $bak)"
  else
    rm -f "$tmp"; die $EX_PREREQ "no se pudo escribir $FSTAB (sin cambios; copia previa en $bak)"
  fi
}

cmd_preparar() {
  [[ -n "$DEV" && -n "$SERIAL" && -n "$RUN_USER" ]] || die $EX_USAGE "preparar requiere --device, --serial y --user (ver --help)"
  [[ "$DEV" =~ ^/dev/[A-Za-z0-9/_.:+-]+$ && "$DEV" != *..* ]] || die $EX_USAGE "--device invalido: $DEV (p. ej. /dev/sdb o /dev/disk/by-id/usb-...)"
  [[ "$SERIAL" =~ ^[A-Za-z0-9._:-]{1,128}$ ]] || die $EX_USAGE "--serial invalido: copiarlo tal cual de 'listar'"
  [[ "$LABEL" =~ ^[A-Za-z0-9_-]{1,16}$ ]] || die $EX_USAGE "--label invalida (letras, digitos, _ y -; hasta 16)"
  [[ "$RUN_USER" =~ ^[a-z_][a-z0-9_-]*$ ]] && id -u "$RUN_USER" >/dev/null 2>&1 || die $EX_USAGE "--user: el usuario '$RUN_USER' no existe"
  mnt_valido
  (( DRY )) || [[ "$(id -u)" == 0 ]] || die $EX_PREREQ "preparar requiere root (sudo); --dry-run no"
  local c; for c in lsblk findmnt parted mkfs.ext4 blkid mount chattr install; do
    command -v "$c" >/dev/null 2>&1 || die $EX_PREREQ "falta '$c' (paquetes util-linux, parted, e2fsprogs)"
  done

  local real; real=$(readlink -f -- "$DEV" 2>/dev/null || true); [[ -n "$real" ]] || real=$DEV
  local typ; typ=$(campo TYPE "$real")
  [[ "$typ" == disk ]] || die $EX_RECHAZO "$DEV no es un disco entero (tipo '${typ:-desconocido}'): indicar el disco (p. ej. /dev/sdb), no una particion. No se cambio nada"
  local sys; sys=$(discos_sistema)
  [[ -n "$sys" ]] || die $EX_RECHAZO "no se pudo determinar el disco del sistema (el que tiene /): no se prepara ningun disco. No se cambio nada"
  if grep -qxF -- "$real" <<<"$sys"; then die $EX_RECHAZO "$DEV es el DISCO DEL SISTEMA (tiene /): NO se toca. No se cambio nada"; fi
  local mnts; mnts=$(montajes "$real")
  [[ -z "$mnts" ]] || die $EX_RECHAZO "$DEV tiene particiones montadas o en uso como swap ($mnts): no se prepara un disco en uso. No se cambio nada"
  local ser; ser=$(campo SERIAL "$real")
  [[ -n "$ser" ]] || die $EX_RECHAZO "$DEV no informa numero de serie: no se puede confirmar que sea el disco correcto. No se cambio nada"
  [[ "$ser" == "$SERIAL" ]] || die $EX_RECHAZO "la serie de $DEV es '$ser', no '$SERIAL': ¿otro disco? No se cambio nada"
  local tran; tran=$(campo TRAN "$real")
  [[ "$tran" == usb ]] || log WARN "$DEV no esta conectado por USB (transporte '${tran:-?}'): confirmar que es el disco externo"
  if [[ -e "$MNT" || -L "$MNT" ]]; then
    [[ -d "$MNT" && ! -L "$MNT" ]] || die $EX_RECHAZO "$MNT existe y no es un directorio. No se cambio nada"
    if findmnt -rn --mountpoint "$MNT" >/dev/null 2>&1; then die $EX_RECHAZO "$MNT ya es un punto de montaje (desmontarlo antes). No se cambio nada"; fi
    [[ -z "$(ls -A -- "$MNT" 2>/dev/null)" ]] || die $EX_RECHAZO "$MNT no esta vacio: algo escribio en el disco del sistema; revisar y vaciarlo a mano antes de seguir. No se cambio nada"
  fi
  local desc; desc="$real ($(campo SIZE "$real") $(campo MODEL "$real"), serie $ser)"

  if (( DRY )); then
    echo "DRY-RUN: comprobaciones superadas para $desc. No se cambio nada. Se haria:"
    echo "  parted -s -a optimal $real mklabel gpt mkpart $LABEL ext4 1MiB 100%    (BORRA TODO EL DISCO)"
    echo "  mkfs.ext4 -F -q -L $LABEL -m 0 <particion nueva>"
    echo "  mkdir -p $MNT && chattr +i $MNT    (vacio e inmutable mientras el disco no este montado)"
    echo "  $FSTAB: UUID=<uuid nuevo> $MNT ext4 $OPCIONES_FSTAB 0 2    (copia previa con fecha)"
    echo "  systemctl daemon-reload && mount $MNT && findmnt $MNT"
    echo "  install -d -m 0700 -o $RUN_USER $MNT/bury"
    return 0
  fi
  if (( ! YES )); then
    echo "ATENCION: se BORRA TODO el contenido de $desc."
    printf 'Para confirmar, escribir la serie del disco: '
    local ans=""; read -r ans || true
    [[ "$ans" == "$SERIAL" ]] || die $EX_RECHAZO "confirmacion incorrecta: no se cambio nada"
  fi

  log INFO "1/7 tabla GPT y una particion en $desc"
  parted -s -a optimal "$real" mklabel gpt mkpart "$LABEL" ext4 1MiB 100% || die $EX_PREREQ "parted fallo sobre $real"
  settle
  local part; part=$(lsblk -nrpo NAME,TYPE "$real" 2>/dev/null | awk '$2 == "part" { print $1; exit }' || true)
  [[ -n "$part" ]] || die $EX_PREREQ "no aparecio la particion nueva en $real"
  log INFO "2/7 ext4 en $part (etiqueta $LABEL, sin bloques reservados)"
  mkfs.ext4 -F -q -L "$LABEL" -m 0 "$part" || die $EX_PREREQ "mkfs.ext4 fallo sobre $part"
  settle
  local uuid; uuid=$(blkid -p -s UUID -o value "$part" 2>/dev/null | tr -d '[:space:]' || true)
  [[ "$uuid" =~ ^[0-9a-fA-F-]{36}$ ]] || die $EX_PREREQ "no se pudo leer el UUID de $part"
  log INFO "3/7 punto de montaje $MNT vacio e inmutable (si el disco falta nadie escribe ahi)"
  if [[ ! -d "$MNT" ]]; then mkdir -p -- "$MNT" && chmod 755 "$MNT" || die $EX_PREREQ "no se pudo crear $MNT"; fi
  chattr +i "$MNT" || log WARN "chattr +i fallo sobre $MNT: sin la proteccion del punto de montaje (la guarda de backup.sh sigue evitando copiar al disco del sistema)"
  log INFO "4/7 $FSTAB"
  fstab_escribir "$uuid"
  log INFO "5/7 systemctl daemon-reload"
  if command -v systemctl >/dev/null 2>&1; then systemctl daemon-reload || log WARN "systemctl daemon-reload fallo (el montaje por fstab sigue funcionando)"; fi
  log INFO "6/7 mount $MNT"
  mount "$MNT" || die $EX_PREREQ "mount $MNT fallo (revisar la linea de $FSTAB)"
  [[ "$(findmnt -rn --mountpoint "$MNT" -o UUID 2>/dev/null | head -n1 || true)" == "$uuid" ]] \
    || die $EX_PREREQ "findmnt no muestra $MNT montado desde UUID=$uuid"
  log INFO "7/7 $MNT/bury (0700, dueño $RUN_USER)"
  install -d -m 0700 -o "$RUN_USER" -g "$(id -gn "$RUN_USER")" "$MNT/bury" || die $EX_PREREQ "no se pudo crear $MNT/bury"
  log INFO "disco preparado: $desc montado en $MNT (UUID=$uuid, nofail)"
  echo
  echo "Siguiente paso, como $RUN_USER y SIN sudo, desde el repo del ERP:"
  echo "  scripts/backup/preparar-disco-externo.sh configurar --mount $MNT --env-file <ruta absoluta del .env de la instalacion>"
}

# ------------------------------------------------------------------------------------------------------------------ comprobar (solo lectura)
cmd_comprobar() {
  mnt_valido
  local u=${CHK_USER:-$(id -un)}
  CHK_FAILS=0
  chequeos_disco "$u"
  if [[ -n "$ENV_FILE" ]]; then
    local env odir cf sep f has=0 offenv="$REPO_DIR/backup-offsite.env" bdir
    env=$(readlink -f -- "$ENV_FILE" 2>/dev/null || true)
    if [[ -z "$env" || ! -f "$env" ]]; then
      chk_fail ".env: no existe $ENV_FILE"
    else
      odir=$(dotenv_val "$env" BACKUP_OFFSITE_DISK_DIR); odir=${odir%/}
      if [[ "$odir" == "$MNT"/* ]]; then chk_ok ".env: BACKUP_OFFSITE_DISK_DIR=$odir dentro del montaje"
      else chk_fail ".env: BACKUP_OFFSITE_DISK_DIR='${odir}' no esta dentro de $MNT"; fi
      cf=$(dotenv_val "$env" COMPOSE_FILE); sep=$(dotenv_val "$env" COMPOSE_PATH_SEPARATOR); sep=${sep:-:}
      local -a files=(); [[ -n "$cf" ]] && IFS="$sep" read -r -a files <<<"$cf"
      for f in "${files[@]}"; do [[ "${f##*/}" == "$OVERLAY" ]] && has=1; done
      if (( has )); then chk_ok ".env: COMPOSE_FILE incluye $OVERLAY"; else chk_fail ".env: COMPOSE_FILE no incluye $OVERLAY (rclone no veria el disco)"; fi
      if [[ -n "$(dotenv_val "$env" BACKUP_REMOTE)" ]]; then chk_ok ".env: BACKUP_REMOTE definido"; else chk_fail ".env: BACKUP_REMOTE vacio (no hay copia externa)"; fi
      if [[ "$(dotenv_val "$env" BACKUP_REQUIRE_OFFSITE)" == true ]]; then chk_ok ".env: BACKUP_REQUIRE_OFFSITE=true"; else chk_fail ".env: BACKUP_REQUIRE_OFFSITE no es true (un fallo de la copia externa pasaria como aviso)"; fi
      if [[ -n "$(dotenv_val "$env" BACKUP_OFFSITE_MARKER)" ]]; then chk_ok ".env: BACKUP_OFFSITE_MARKER definido"; else chk_fail ".env: BACKUP_OFFSITE_MARKER vacio (sin centinela)"; fi
      if [[ -f "$offenv" && "$(stat -c %a "$offenv" 2>/dev/null)" == 600 ]]; then chk_ok "backup-offsite.env presente, modo 600"
      else chk_fail "backup-offsite.env ausente o sin modo 600 ($offenv)"; fi
      # La misma guarda que aplica backup.sh antes de subir (otro dispositivo que BACKUP_DIR y que /).
      bdir=$(dotenv_val "$env" BACKUP_DIR); bdir=${bdir:-./backups}; [[ "$bdir" == /* ]] || bdir="$REPO_DIR/${bdir#./}"
      if [[ -n "$odir" ]]; then
        if BACKUP_DIR=${bdir%/} offsite_disk_check "$odir"; then chk_ok "guarda de backup.sh: $odir esta en otro disco que BACKUP_DIR y que /"
        else chk_fail "guarda de backup.sh: $OFFSITE_DISK_WHY"; fi
      fi
    fi
  fi
  echo "---"
  if (( CHK_FAILS )); then echo "comprobar: $CHK_FAILS control(es) FALLARON"; exit $EX_USAGE; fi
  echo "comprobar: todo OK"
}

# ------------------------------------------------------------------------------------------------------------------ configurar (usuario del ERP)
ENV_BAK=""
# env_actualizar <archivo> <CLAVE=valor>...: reemplaza la primera asignacion activa de cada clave (quita las repetidas, que Compose resolveria
# a favor de la ultima) y agrega al final las que faltan. Copia previa con fecha (0600) y escritura atomica en el mismo directorio, 0600.
env_actualizar() {
  local f=$1 tmp; shift
  ENV_BAK="$f.bak-$(date +%Y%m%d-%H%M%S)"
  [[ ! -e "$ENV_BAK" ]] || ENV_BAK="$ENV_BAK-$$"
  cp -p -- "$f" "$ENV_BAK" && chmod 600 "$ENV_BAK" || die $EX_PREREQ "no se pudo copiar $f a $ENV_BAK"
  tmp=$(mktemp "$f.tmp-bury.XXXXXX") || die $EX_PREREQ "no se pudo crear un temporal junto a $f"
  if ! printf '%s\n' "$@" | awk -v cab="# copia externa en disco USB: scripts/backup/preparar-disco-externo.sh configurar ($(date -u +%Y-%m-%d))" '
      NR == FNR { p = index($0, "="); k = substr($0, 1, p - 1); val[k] = $0; ord[++n] = k; next }
      { l = $0; sub(/\r$/, "", l); t = l; sub(/^[ \t]+/, "", t); sub(/^export[ \t]+/, "", t)
        if (t !~ /^#/ && (p = index(t, "=")) > 0) {
          k = substr(t, 1, p - 1); sub(/[ \t]+$/, "", k)
          if (k in val) { if (!(k in hecho)) { print val[k]; hecho[k] = 1 }; next }
        }
        print }
      END { for (i = 1; i <= n; i++) if (!(ord[i] in hecho)) { if (!c++) print cab; print val[ord[i]] } }' - "$f" >"$tmp"; then
    rm -f "$tmp"; die $EX_PREREQ "no se pudo reescribir $f (sin cambios; copia previa en $ENV_BAK)"
  fi
  chmod 600 "$tmp" && mv -f -- "$tmp" "$f" || { rm -f "$tmp"; die $EX_PREREQ "no se pudo reemplazar $f (sin cambios; copia previa en $ENV_BAK)"; }
}

# Clave crypt nueva: 256 bits aleatorios ofuscados con la imagen rclone fijada del compose. El secreto entra por stdin (nunca en argv ni en
# el historial) y la salida no se imprime. Mismo formato que ca-seal-init.sh; se descarta y se repite si cae en un patron que check-custody rechaza.
secreto() { head -c 32 /dev/urandom | base64 | tr -d '\n=' | tr '+/' '-_'; }
ofuscar() { dc run --rm -T --no-deps --quiet-pull backup-offsite obscure - 2>/dev/null; }
nueva_clave() {
  local v i
  for i in 1 2 3 4 5; do
    v=$(secreto | ofuscar | tr -d '\r\n') || v=""
    if (( ${#v} >= 22 )) && [[ "$v" =~ ^[A-Za-z0-9_-]+$ && ! "${v,,}" =~ (changeme|password|obscure|example|secret|xxxx|1234) ]]; then printf '%s' "$v"; return 0; fi
  done
  return 1
}

cmd_configurar() {
  [[ -n "$ENV_FILE" ]] || die $EX_USAGE "configurar requiere --env-file <ruta del .env de esta instalacion>"
  mnt_valido
  [[ "$MIN_FREE_GB" =~ ^[0-9]{1,5}$ ]] || die $EX_USAGE "--min-free-gb debe ser un entero de GB (0 = no cambiar BACKUP_MIN_FREE_GB)"
  [[ "$(id -u)" != 0 ]] || die $EX_USAGE "configurar se ejecuta como el usuario del ERP, SIN sudo (los archivos tienen que quedar de ese usuario)"
  local env; env=$(readlink -f -- "$ENV_FILE" 2>/dev/null || true)
  [[ -n "$env" && -f "$env" ]] || die $EX_USAGE "no existe el .env: $ENV_FILE"
  [[ -w "$env" && -w "$(dirname "$env")" ]] || die $EX_PREREQ "no se puede escribir $env o su directorio (usuario $(id -un))"
  local me; me=$(id -un)
  local odir="$MNT/bury" offenv="$REPO_DIR/backup-offsite.env"

  echo "--- disco"
  CHK_FAILS=0; chequeos_disco "$me"
  (( CHK_FAILS == 0 )) || die $EX_PREREQ "el disco externo no esta listo ($CHK_FAILS control(es) fallaron): conectarlo y montarlo, o prepararlo con 'sudo scripts/backup/preparar-disco-externo.sh preparar'. No se cambio nada"
  # cfg/Compose leen ESTE .env; BACKUP_DIR de la instalacion para la misma guarda que aplica backup.sh antes de subir. Sin escribir en backup.log.
  export COMPOSE_ENV_FILES="$env"
  load_config; LOG_FILE=""
  offsite_disk_check "$odir" || die $EX_PREREQ "$OFFSITE_DISK_WHY. No se cambio nada"

  # ---- configuracion actual (solo claves no secretas del .env) y conflictos: este script configura SOLO el disco externo, no pisa otro destino
  local cur_remote cur_odir cur_cf cur_sep cur_marker cur_minfree
  cur_remote=$(dotenv_val "$env" BACKUP_REMOTE); cur_odir=$(dotenv_val "$env" BACKUP_OFFSITE_DISK_DIR); cur_odir=${cur_odir%/}
  cur_cf=$(dotenv_val "$env" COMPOSE_FILE); cur_sep=$(dotenv_val "$env" COMPOSE_PATH_SEPARATOR)
  cur_marker=$(dotenv_val "$env" BACKUP_OFFSITE_MARKER); cur_minfree=$(dotenv_val "$env" BACKUP_MIN_FREE_GB)
  [[ -z "$cur_remote" || "$cur_remote" == "$REMOTO" ]] \
    || die $EX_RECHAZO "BACKUP_REMOTE ya apunta a otro destino ('$cur_remote'): no se cambia (este script configura solo el disco externo; ver docs/backup-restore.md §6). No se cambio nada"
  [[ -z "$cur_odir" || "$cur_odir" == "$odir" ]] \
    || die $EX_RECHAZO "BACKUP_OFFSITE_DISK_DIR ya vale '$cur_odir': no se cambia (si se reemplaza el disco a proposito, borrar esa linea del .env y repetir). No se cambio nada"
  local sep=${cur_sep:-:} f has=0 new_cf
  local -a files=()
  if [[ -n "$cur_cf" ]]; then IFS="$sep" read -r -a files <<<"$cur_cf"; else files=(docker-compose.yml); fi
  for f in "${files[@]}"; do
    [[ "${f##*/}" != docker-compose.offsite-sftp.yml ]] || die $EX_RECHAZO "COMPOSE_FILE ya incluye el overlay SFTP: la copia externa va a otro equipo; no se mezcla con el disco. No se cambio nada"
    [[ "$f" != *,* ]] || die $EX_RECHAZO "COMPOSE_FILE tiene un archivo con ',' ('$f'): corregirlo a mano. No se cambio nada"
    [[ "${f##*/}" == "$OVERLAY" ]] && has=1
  done
  (( has )) || files+=("$OVERLAY")
  new_cf=$(IFS=,; printf '%s' "${files[*]}")
  local marker=${cur_marker:-.bury-offsite-ok}
  local -a kv=("COMPOSE_PATH_SEPARATOR=," "COMPOSE_FILE=$new_cf" "BACKUP_OFFSITE_DISK_DIR=$odir" "BACKUP_REMOTE=$REMOTO"
               "BACKUP_OFFSITE_MARKER=$marker" "BACKUP_REQUIRE_OFFSITE=true")
  if (( MIN_FREE_GB > 0 )) && [[ -z "$cur_minfree" || "$cur_minfree" =~ ^0*(\.0*)?$ ]]; then kv+=("BACKUP_MIN_FREE_GB=$MIN_FREE_GB"); fi

  local gen=1
  if [[ -e "$offenv" || -L "$offenv" ]]; then
    local t1 t2 r
    t1=$(dotenv_val "$offenv" RCLONE_CONFIG_OFFSITE_TYPE); t2=$(dotenv_val "$offenv" RCLONE_CONFIG_SECURE_TYPE); r=$(dotenv_val "$offenv" RCLONE_CONFIG_SECURE_REMOTE)
    if [[ "$t1" == local && "$t2" == crypt && "$r" == offsite:/offsite-disk/* && -n "$(dotenv_val "$offenv" RCLONE_CONFIG_SECURE_PASSWORD)" \
          && -n "$(dotenv_val "$offenv" RCLONE_CONFIG_SECURE_PASSWORD2)" ]]; then
      gen=0
    else
      die $EX_RECHAZO "$offenv ya existe con otra configuracion (OFFSITE_TYPE='${t1:-?}', SECURE_TYPE='${t2:-?}'): NO se pisa (sus claves pueden ser las unicas de respaldos existentes). No se cambio nada"
    fi
  fi

  echo "--- cambios"
  if (( gen )); then echo "backup-offsite.env: se CREA $offenv (rclone local + crypt, dos claves nuevas, 0600)"
  else echo "backup-offsite.env: ya existe con rclone local + crypt: se CONSERVA (no se generan claves nuevas)"; fi
  echo ".env ($env):"; printf '  %s\n' "${kv[@]}"
  echo "centinela: rclone touch $REMOTO/$marker (con el disco verificado)"
  if (( DRY )); then echo "DRY-RUN: no se cambio nada"; return 0; fi

  command -v docker >/dev/null 2>&1 || die $EX_PREREQ "docker no esta disponible"
  # El entorno del proceso manda sobre el .env (Compose y cfg): todas las llamadas a rclone usan YA la configuracion nueva y el .env de esta instalacion.
  export COMPOSE_PATH_SEPARATOR=, COMPOSE_FILE="$new_cf" BACKUP_OFFSITE_DISK_DIR="$odir"
  local proj; proj=$(dotenv_val "$env" COMPOSE_PROJECT_NAME)
  if [[ -n "$proj" && -z "${COMPOSE_PROJECT_NAME:-}" ]]; then export COMPOSE_PROJECT_NAME="$proj"; fi

  if (( gen )); then
    local p1="" p2=""
    p1=$(nueva_clave) || p1=""; p2=$(nueva_clave) || p2=""
    [[ -n "$p1" && -n "$p2" && "$p1" != "$p2" ]] || die $EX_PREREQ "no se pudieron generar las claves de cifrado (rclone obscure por docker fallo). No se cambio nada"
    ( umask 077; set -C
      { printf '# bury copia externa en DISCO USB (rclone local + crypt) - generado %s por scripts/backup/preparar-disco-externo.sh configurar.\n' "$(date -u +%Y-%m-%dT%H:%M:%SZ)"
        printf '# CUSTODIA: copiar las DOS passwords al gestor de contraseñas del propietario y al paquete de recuperacion (recovery-package.sh).\n'
        printf '# Sin ellas los respaldos del disco externo NO se pueden leer. No commitear (esta en .gitignore).\n'
        printf 'RCLONE_CONFIG_OFFSITE_TYPE=local\nRCLONE_CONFIG_SECURE_TYPE=crypt\nRCLONE_CONFIG_SECURE_REMOTE=offsite:/offsite-disk/erp\n'
        printf 'RCLONE_CONFIG_SECURE_FILENAME_ENCRYPTION=standard\nRCLONE_CONFIG_SECURE_PASSWORD=%s\nRCLONE_CONFIG_SECURE_PASSWORD2=%s\n' "$p1" "$p2"
      } >"$offenv" ) || die $EX_PREREQ "no se pudo crear $offenv (¿aparecio mientras tanto?). No se cambio el .env"
    p1=""; p2=""
    chmod 600 "$offenv"
    log INFO "creado $offenv (modo 600)"
  fi

  env_actualizar "$env" "${kv[@]}"
  log INFO ".env actualizado (copia previa: $ENV_BAK, modo 600)"

  # Centinela: SOLO con el disco verificado justo antes (montado y en otro dispositivo que BACKUP_DIR y /), como lo exige backup.sh.
  CHK_FAILS=0; chequeos_disco "$me" >/dev/null
  (( CHK_FAILS == 0 )) || die $EX_PREREQ "el disco externo dejo de estar listo: no se crea el centinela (repetir 'configurar' con el disco montado)"
  offsite_disk_check "$odir" || die $EX_PREREQ "$OFFSITE_DISK_WHY: no se crea el centinela"
  local have err; err=$(mktemp)
  have=$(dc run --rm -T --no-deps --quiet-pull backup-offsite lsf "$REMOTO/$marker" 2>/dev/null </dev/null | tr -d '\r' || true)
  if [[ "$have" != "$marker" ]]; then
    if ! dc run --rm -T --no-deps --quiet-pull backup-offsite touch "$REMOTO/$marker" >/dev/null 2>"$err" </dev/null; then
      local why; why=$(rclone_errtext "$(cat "$err" 2>/dev/null)"); rm -f "$err"
      die $EX_PREREQ "no se pudo crear el centinela $REMOTO/$marker: $why"
    fi
    have=$(dc run --rm -T --no-deps --quiet-pull backup-offsite lsf "$REMOTO/$marker" 2>/dev/null </dev/null | tr -d '\r' || true)
  fi
  rm -f "$err"
  [[ "$have" == "$marker" ]] || die $EX_PREREQ "el centinela no quedo legible en $REMOTO (¿password crypt distinta o el overlay no monta el disco?)"
  [[ -n "$(find "$odir" -mindepth 1 -maxdepth 3 -print -quit 2>/dev/null)" ]] || die $EX_PREREQ "el centinela no aparecio en $odir: rclone no escribe en el disco externo"
  log INFO "centinela $REMOTO/$marker presente en el disco externo"

  local pre=""; [[ "$env" == "$REPO_DIR/.env" ]] || pre="COMPOSE_ENV_FILES=$env ${proj:+COMPOSE_PROJECT_NAME=$proj }"
  echo
  echo "OK  copia externa en el disco $MNT configurada (cifrada, $REMOTO)."
  echo "SECRETOS: las dos passwords de cifrado estan SOLO en $offenv (modo 600). Copiarlas AHORA al gestor de contraseñas del propietario"
  echo "  y regenerar el paquete de recuperacion (scripts/backup/recovery-package.sh create --out <fuera del servidor>): sin ellas el disco no se puede leer."
  echo ".env: copia previa en $ENV_BAK (contiene secretos: modo 600; borrarla cuando el respaldo funcione)."
  echo "Siguientes pasos, como $me:"
  echo "  1. ${pre}scripts/backup/backup.sh full              -> 'copia externa sql: subida y VERIFICADA', exit 0"
  echo "  2. ${pre}scripts/backup/restore-test.sh --offsite   -> restaura desde el disco externo en una base temporal"
  echo "  3. ${pre}scripts/backup/check-custody.sh            -> custodia de claves OK"
  echo "  4. monitor: agregar \"$MNT\" a disk_paths de su configuracion (espacio del disco externo)"
}

case "$CMD" in
  listar) cmd_listar ;;
  preparar) cmd_preparar ;;
  comprobar) cmd_comprobar ;;
  configurar) cmd_configurar ;;
  -h|--help|"") sed -n '2,26p' "$0"; [[ -n "$CMD" ]] || exit $EX_USAGE ;;
  *) die $EX_USAGE "subcomando desconocido: $CMD (listar | preparar | comprobar | configurar)" ;;
esac
