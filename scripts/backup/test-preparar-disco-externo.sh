#!/usr/bin/env bash
# Pruebas de scripts/backup/preparar-disco-externo.sh SIN root, discos ni Docker reales. Corre sin privilegios: lsblk, findmnt, parted,
# mkfs.ext4, blkid, mount, chattr, systemctl, udevadm y docker son binarios simulados en PATH que solo registran la llamada; stat, df e id
# pasan al binario real salvo en lo que no se puede tener sin root ni discos (otro dispositivo, espacio libre, y `id -u` = 0 para recorrer
# el camino de 'preparar', que exige root). /etc/fstab se reemplaza por un archivo temporal (BURY_DISCO_FSTAB). El script corre desde una
# copia en un repo temporal: backup-offsite.env y .env se escriben ahi, nunca en el repo real. Las claves las genera el docker simulado;
# la prueba comprueba que NO aparezcan en la salida ni en argv y no las imprime.
#   bash scripts/backup/test-preparar-disco-externo.sh        (exit 0 = todo OK)
set -uo pipefail
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
SRC_REPO="$(cd "$HERE/../.." && pwd)"
T=$(mktemp -d); [[ -n "$T" && -d "$T" ]] || exit 1
trap 'rm -rf "$T"' EXIT
PASS=0 FAIL=0
ok()   { PASS=$((PASS+1)); echo "PASS $1"; }
bad()  { FAIL=$((FAIL+1)); echo "FAIL $1"; [[ -n "${2:-}" ]] && echo "     -> $2"; }
check() { local name=$1; shift; if "$@"; then ok "$name"; else bad "$name"; fi; }

for f in preparar-disco-externo.sh test-preparar-disco-externo.sh lib.sh; do check "bash -n $f" bash -n "$HERE/$f"; done
check "finales de linea LF" bash -c '! grep -q $'"'"'\r'"'"' "$1/preparar-disco-externo.sh" "$1/test-preparar-disco-externo.sh"' _ "$HERE"

# ---------------------------------------------------------------------------------------------------------------- repo temporal y simulados
R="$T/repo"; mkdir -p "$R/scripts/backup" "$R/scripts/lib"
cp "$HERE/preparar-disco-externo.sh" "$HERE/lib.sh" "$R/scripts/backup/"; cp "$SRC_REPO/scripts/lib/dotenv.sh" "$R/scripts/lib/"
S="$R/scripts/backup/preparar-disco-externo.sh"
B="$T/bin"; ST="$T/state"; mkdir -p "$B" "$ST"
REAL_STAT=$(command -v stat); REAL_ID=$(command -v id); REAL_DF=$(command -v df)
ME=$("$REAL_ID" -un)
export FAKE_STATE="$ST" BURY_DISCO_FSTAB="$T/fstab"

# lsblk: base de dispositivos $ST/lsblk.db, una fila por dispositivo: nombre|tipo|serie|tamaño|modelo|transporte|montajes
cat >"$B/lsblk" <<'EOF'
#!/usr/bin/env bash
db="$FAKE_STATE/lsblk.db"; dev="${!#}"
case "$1" in
  -dno)   r=$(awk -F'|' -v d="$dev" '$1 == d' "$db"); [[ -n "$r" ]] || { echo "lsblk: $dev: not a block device" >&2; exit 32; }
          IFS='|' read -r n t s sz m tr mp <<<"$r"
          case "$2" in TYPE) echo "$t" ;; SERIAL) echo "  $s  " ;; SIZE) echo " $sz" ;; MODEL) echo "$m" ;; TRAN) echo "$tr" ;; *) echo "" ;; esac ;;
  -dnrpo) awk -F'|' '$2 == "disk" { print $1 " disk" }' "$db" ;;
  -nsrpo) awk -F'|' -v d="$dev" '$1 == d { print $1 " " $2 } $2 == "disk" && d != $1 && index(d, $1) == 1 { print $1 " disk" }' "$db" ;;
  -nrpo)  awk -F'|' -v d="$dev" 'index($1, d) == 1 { print $1 " " $2 }' "$db" ;;
  -nro)   awk -F'|' -v d="$dev" 'index($1, d) == 1 { print $7 }' "$db" ;;
  -o)     echo "NAME SIZE MODEL SERIAL TRAN FSTYPE LABEL UUID MOUNTPOINTS"; awk -F'|' -v d="$dev" 'index($1, d) == 1 { print $1, $4, $5, $3, $6, "-", "-", "-", $7 }' "$db" ;;
  *)      echo "lsblk simulado: argumentos no previstos: $*" >&2; exit 99 ;;
esac
EOF
# findmnt: el origen de / sale de FAKE_ROOT_SRC (vacio = no se puede determinar); un punto de montaje esta montado si $ST/mounted lo nombra
cat >"$B/findmnt" <<'EOF'
#!/usr/bin/env bash
a="$*"
if [[ "$a" == "-n -v -o SOURCE /" ]]; then echo "${FAKE_ROOT_SRC-/dev/sda2}"; exit 0; fi
if [[ "$a" == *--mountpoint* ]]; then
  mp=$(awk '{ for (i = 1; i <= NF; i++) if ($i == "--mountpoint") print $(i + 1) }' <<<"$a")
  [[ -f "$FAKE_STATE/mounted" && "$(cat "$FAKE_STATE/mounted")" == "$mp" ]] || exit 1
  case "$a" in *"-o SOURCE"*) echo /dev/sdb1 ;; *"-o UUID"*) cat "$FAKE_STATE/uuid" ;; *) echo "$mp /dev/sdb1" ;; esac
  exit 0
fi
exit 1
EOF
cat >"$B/parted" <<'EOF'
#!/usr/bin/env bash
echo "parted $*" >>"$FAKE_STATE/calls"
for a in "$@"; do [[ "$a" == /dev/* ]] && dev=$a; done
grep -q "^${dev}1|" "$FAKE_STATE/lsblk.db" || echo "${dev}1|part|||||" >>"$FAKE_STATE/lsblk.db"
EOF
cat >"$B/blkid" <<'EOF'
#!/usr/bin/env bash
echo "blkid $*" >>"$FAKE_STATE/calls"; echo "${FAKE_UUID:-0f1e2d3c-4b5a-6978-8796-a5b4c3d2e1f0}"
EOF
cat >"$B/mount" <<'EOF'
#!/usr/bin/env bash
echo "mount $*" >>"$FAKE_STATE/calls"
line=$(awk -v m="$1" '$2 == m' "$BURY_DISCO_FSTAB" | tail -n1)
[[ -n "$line" ]] || { echo "mount: $1: no esta en fstab" >&2; exit 1; }
u=${line%% *}; echo "${u#UUID=}" >"$FAKE_STATE/uuid"; echo "$1" >"$FAKE_STATE/mounted"
EOF
for c in mkfs.ext4 chattr systemctl udevadm; do printf '#!/usr/bin/env bash\necho "%s $*" >>"$FAKE_STATE/calls"\n' "$c" >"$B/$c"; done
cat >"$B/stat" <<EOF
#!/usr/bin/env bash
if [[ "\${1:-}" == -c && "\${2:-}" == %d && -f "\$FAKE_STATE/mounted" ]]; then
  m=\$(cat "\$FAKE_STATE/mounted"); if [[ "\${3:-}" == "\$m" || "\${3:-}" == "\$m"/* ]]; then echo 4242; exit 0; fi
fi
exec "$REAL_STAT" "\$@"
EOF
cat >"$B/df" <<EOF
#!/usr/bin/env bash
if [[ "\${1:-}" == -PB1 ]]; then echo "Filesystem 1-blocks Used Available Capacity Mounted on"; echo "/dev/sdb1 1 1 \${FAKE_FREE:-536870912000} 1% \$2"; exit 0; fi
exec "$REAL_DF" "\$@"
EOF
cat >"$B/id" <<EOF
#!/usr/bin/env bash
if [[ \$# -eq 1 && "\$1" == -u && -n "\${FAKE_ROOT:-}" ]]; then echo 0; exit 0; fi
exec "$REAL_ID" "\$@"
EOF
# docker: registra argv y el entorno de Compose; `obscure -` lee el secreto por stdin y devuelve una salida con forma de obscure;
# lsf/touch simulan el centinela en el disco
cat >"$B/docker" <<'EOF'
#!/usr/bin/env bash
printf '%s\n' "$*" >>"$FAKE_STATE/docker-argv"
printf '%s|%s|%s|%s|%s\n' "${COMPOSE_ENV_FILES:-}" "${COMPOSE_PROJECT_NAME:-}" "${COMPOSE_FILE:-}" "${COMPOSE_PATH_SEPARATOR:-}" "${BACKUP_OFFSITE_DISK_DIR:-}" >>"$FAKE_STATE/docker-env"
last="${!#}"
case "$*" in
  *" obscure -"*) in=$(cat); printf '%s\n' "$in" >>"$FAKE_STATE/docker-stdin"; [[ -z "${FAKE_OBSCURE_FAIL:-}" ]] || exit 1
                  printf 'Ob%s\n' "$(printf '%s' "$in" | sha256sum | cut -c1-48)" ;;
  *" lsf "*)      if [[ -f "$FAKE_STATE/marker" ]]; then echo "${last##*/}"; fi ;;
  *" touch "*)    : >"$FAKE_STATE/marker"; mkdir -p "$BACKUP_OFFSITE_DISK_DIR/erp" && : >"$BACKUP_OFFSITE_DISK_DIR/erp/centinela-cifrado" ;;
esac
exit 0
EOF
chmod +x "$B"/*
run() { OUT="$T/out.txt"; PATH="$B:$PATH" bash "$S" "$@" >"$OUT" 2>&1; RC=$?; }   # run <args...> -> $RC, salida en $OUT
calls() { cat "$ST/calls" 2>/dev/null; }
reset_disk() { rm -f "$ST/calls" "$ST/mounted" "$ST/uuid"
  printf '%s\n' "/dev/sda|disk|SYS111|476.9G|Disco Sistema|sata|" "/dev/sda2|part|||||/" \
                "/dev/sdb|disk|USB222|1.8T|Externo USB|usb|" "/dev/sdc|disk|USB333|931.5G|Otro USB|usb|" "/dev/sdc1|part|||||/media/x" >"$ST/lsblk.db"; }
MNT="$T/mnt/bury-respaldo"
printf 'UUID=raiz-0000 / ext4 defaults 0 1\n/dev/sdz1 %s ext4 defaults 0 2\n' "$MNT" >"$BURY_DISCO_FSTAB"
cp "$BURY_DISCO_FSTAB" "$T/fstab0"

# ================================================================================================================ listar
reset_disk; run listar
check "listar: rc 0" test "$RC" = 0
check "listar: el disco del sistema (el que tiene /) sale como NO USAR" grep -q '^== /dev/sda .*NO USAR' "$OUT"
check "listar: el USB libre es candidato con su serie" grep -q "^== /dev/sdb  candidato, serie 'USB222'" "$OUT"
check "listar: un disco con algo montado no es candidato" grep -q '^== /dev/sdc .*tiene algo montado' "$OUT"

# ================================================================================================================ preparar: rechazos
FST0=$(sha256sum <"$BURY_DISCO_FSTAB")
reset_disk; FAKE_ROOT=1 run preparar --device /dev/sda --serial SYS111 --user "$ME" --mount "$MNT" --yes
check "preparar: el DISCO DEL SISTEMA se rechaza (rc 9) sin tocar nada" bash -c '[[ "$1" == 9 && -z "$3" ]] && grep -q "DISCO DEL SISTEMA" "$2"' _ "$RC" "$OUT" "$(calls)"
reset_disk; FAKE_ROOT=1 run preparar --device /dev/sdb --serial USB999 --user "$ME" --mount "$MNT" --yes
check "preparar: serie distinta se rechaza (rc 9) aun con --yes, sin tocar nada" bash -c '[[ "$1" == 9 && -z "$3" ]] && grep -q "la serie de /dev/sdb es .USB222." "$2"' _ "$RC" "$OUT" "$(calls)"
reset_disk; FAKE_ROOT=1 run preparar --device /dev/sdb --serial usb222 --user "$ME" --mount "$MNT" --yes
check "preparar: la serie se compara EXACTA (otra capitalizacion se rechaza)" bash -c '[[ "$1" == 9 && -z "$2" ]]' _ "$RC" "$(calls)"
reset_disk; FAKE_ROOT=1 run preparar --device /dev/sdc --serial USB333 --user "$ME" --mount "$MNT" --yes
check "preparar: disco con una particion montada se rechaza (rc 9)" bash -c '[[ "$1" == 9 && -z "$3" ]] && grep -q "montadas" "$2"' _ "$RC" "$OUT" "$(calls)"
reset_disk; FAKE_ROOT=1 run preparar --device /dev/sdc1 --serial USB333 --user "$ME" --mount "$MNT" --yes
check "preparar: una particion (no un disco entero) se rechaza (rc 9)" bash -c '[[ "$1" == 9 ]] && grep -q "no es un disco entero" "$2"' _ "$RC" "$OUT"
reset_disk; FAKE_ROOT_SRC="" FAKE_ROOT=1 run preparar --device /dev/sdb --serial USB222 --user "$ME" --mount "$MNT" --yes
check "preparar: sin poder identificar el disco del sistema no se prepara nada (rc 9)" bash -c '[[ "$1" == 9 && -z "$2" ]]' _ "$RC" "$(calls)"
if [[ "$("$REAL_ID" -u)" != 0 ]]; then
  reset_disk; run preparar --device /dev/sdb --serial USB222 --user "$ME" --mount "$MNT" --yes
  check "preparar: sin root (y sin --dry-run) se rechaza (rc 8)" bash -c '[[ "$1" == 8 && -z "$2" ]]' _ "$RC" "$(calls)"
else echo "SKIP preparar sin root: la prueba corre como root"; fi
reset_disk; FAKE_ROOT=1 run preparar --device /dev/sdb --serial USB222 --user no_existe_xyz --mount "$MNT" --yes
check "preparar: usuario inexistente se rechaza (rc 1)" bash -c '[[ "$1" == 1 && -z "$2" ]]' _ "$RC" "$(calls)"
reset_disk; FAKE_ROOT=1 run preparar --device /dev/sdb --serial USB222 --user "$ME" --mount /mnt --yes
check "preparar: --mount de un solo nivel (/mnt) se rechaza (rc 1)" bash -c '[[ "$1" == 1 && -z "$2" ]]' _ "$RC" "$(calls)"
reset_disk; printf 'WRONG\n' >"$T/ans"; FAKE_ROOT=1 run preparar --device /dev/sdb --serial USB222 --user "$ME" --mount "$MNT" <"$T/ans"
check "preparar: sin --yes, confirmacion con otra serie -> rc 9 y nada tocado" bash -c '[[ "$1" == 9 && -z "$3" ]] && grep -q "confirmacion incorrecta" "$2"' _ "$RC" "$OUT" "$(calls)"
mkdir -p "$MNT"; : >"$MNT/escrito-en-el-sistema"
reset_disk; FAKE_ROOT=1 run preparar --device /dev/sdb --serial USB222 --user "$ME" --mount "$MNT" --yes
check "preparar: punto de montaje NO vacio (algo escribio en el disco del sistema) -> rc 9" bash -c '[[ "$1" == 9 && -z "$2" ]] && grep -q "no esta vacio" "$3"' _ "$RC" "$(calls)" "$OUT"
rm -rf "$T/mnt"
check "preparar: ningun rechazo modifico el fstab ni dejo copias" bash -c '[[ "$(sha256sum <"$1")" == "$2" ]] && ! ls "$1".antes-bury-respaldo-* >/dev/null 2>&1' _ "$BURY_DISCO_FSTAB" "$FST0"

# ================================================================================================================ preparar: dry-run y ejecucion
reset_disk; run preparar --device /dev/sdb --serial USB222 --user "$ME" --mount "$MNT" --dry-run
check "preparar --dry-run: sin root, rc 0, muestra el plan y no toca nada" bash -c '[[ "$1" == 0 && -z "$2" && ! -e "$4" ]] && grep -q "DRY-RUN" "$3" && grep -q "nofail" "$3"' _ "$RC" "$(calls)" "$OUT" "$MNT"
check "preparar --dry-run: fstab intacto" test "$(sha256sum <"$BURY_DISCO_FSTAB")" = "$FST0"

reset_disk; FAKE_ROOT=1 run preparar --device /dev/sdb --serial USB222 --user "$ME" --mount "$MNT" --yes
UUID=0f1e2d3c-4b5a-6978-8796-a5b4c3d2e1f0
check "preparar: rc 0" bash -c '[[ "$1" == 0 ]] || { tail -n 5 "$2"; false; }' _ "$RC" "$OUT"
check "preparar: GPT con una particion ext4 en el disco elegido" bash -c 'grep -qx "parted -s -a optimal /dev/sdb mklabel gpt mkpart bury-respaldo ext4 1MiB 100%" <<<"$1"' _ "$(calls)"
check "preparar: mkfs.ext4 con etiqueta y -m 0 sobre la particion nueva" bash -c 'grep -qx "mkfs.ext4 -F -q -L bury-respaldo -m 0 /dev/sdb1" <<<"$1"' _ "$(calls)"
check "preparar: chattr +i del punto de montaje ANTES de montar" bash -c 'c=$(grep -nxF "chattr +i $2" <<<"$1" | cut -d: -f1); m=$(grep -nxF "mount $2" <<<"$1" | cut -d: -f1); [[ -n "$c" && -n "$m" && "$c" -lt "$m" ]]' _ "$(calls)" "$MNT"
check "preparar: systemctl daemon-reload antes de montar" bash -c 'd=$(grep -n "^systemctl daemon-reload" <<<"$1" | cut -d: -f1); m=$(grep -n "^mount " <<<"$1" | cut -d: -f1); [[ -n "$d" && -n "$m" && "$d" -lt "$m" ]]' _ "$(calls)"
LINE="UUID=$UUID $MNT ext4 defaults,nofail,noatime,x-systemd.device-timeout=10s 0 2"
check "preparar: fstab con UNA linea para el punto de montaje, por UUID y con nofail" bash -c '[[ $(awk -v m="$2" '"'"'$2 == m'"'"' "$1" | wc -l) == 1 ]] && grep -qxF "$3" "$1"' _ "$BURY_DISCO_FSTAB" "$MNT" "$LINE"
check "preparar: la linea vieja del mismo punto de montaje se reemplazo y el resto del fstab se conserva" bash -c '! grep -q "^/dev/sdz1 " "$1" && grep -qx "UUID=raiz-0000 / ext4 defaults 0 1" "$1"' _ "$BURY_DISCO_FSTAB"
check "preparar: copia previa del fstab identica al original" bash -c 'b=$(ls "$1".antes-bury-respaldo-* 2>/dev/null | head -n1); [[ -n "$b" ]] && cmp -s "$b" "$2"' _ "$BURY_DISCO_FSTAB" "$T/fstab0"
check "preparar: <mount>/bury con dueño el usuario y modo 700" bash -c '[[ "$("$3" -c %U "$1/bury")" == "$2" && "$("$3" -c %a "$1/bury")" == 700 ]]' _ "$MNT" "$ME" "$REAL_STAT"
check "preparar: indica el siguiente paso (configurar)" grep -qF "preparar-disco-externo.sh configurar --mount $MNT" "$OUT"
cp "$BURY_DISCO_FSTAB" "$T/fstab1"
# repeticion (el disco se desmonto: el punto de montaje vuelve a estar vacio): la linea no se duplica
rm -rf "$MNT/bury"; reset_disk; FAKE_ROOT=1 run preparar --device /dev/sdb --serial USB222 --user "$ME" --mount "$MNT" --yes
check "preparar repetido: rc 0 y fstab IDENTICO al de la primera vez (una linea, un comentario)" bash -c '[[ "$1" == 0 ]] && cmp -s "$2" "$3" && [[ $(grep -c "bury-respaldo: disco externo" "$2") == 1 ]]' _ "$RC" "$BURY_DISCO_FSTAB" "$T/fstab1"
# sin --yes, escribiendo la serie correcta: sigue
rm -rf "$MNT/bury"; reset_disk; printf 'USB222\n' >"$T/ans"; FAKE_ROOT=1 run preparar --device /dev/sdb --serial USB222 --user "$ME" --mount "$MNT" <"$T/ans"
check "preparar sin --yes: escribir la serie correcta confirma y formatea" bash -c '[[ "$1" == 0 ]] && grep -q "^mkfs.ext4 " <<<"$2"' _ "$RC" "$(calls)"

# ================================================================================================================ comprobar
# estado: disco montado (simulado), fstab de 'preparar', <mount>/bury del usuario
run comprobar --mount "$MNT"
check "comprobar: todo bien -> rc 0 y los 5 controles PASS" bash -c '[[ "$1" == 0 && $(grep -c "^PASS" "$2") == 5 ]] && ! grep -q "^FAIL" "$2"' _ "$RC" "$OUT"
sed 's/defaults,nofail,/defaults,/' "$BURY_DISCO_FSTAB" >"$T/fstab-sin-nofail"
BURY_DISCO_FSTAB="$T/fstab-sin-nofail" run comprobar --mount "$MNT"
check "comprobar: falta nofail -> FAIL y rc 1" bash -c '[[ "$1" == 1 ]] && grep -q "^FAIL fstab: .*NO tiene nofail" "$2"' _ "$RC" "$OUT"
rm -f "$ST/mounted"; run comprobar --mount "$MNT"
check "comprobar: disco desmontado -> FAIL 'NO esta montado' y rc 1" bash -c '[[ "$1" == 1 ]] && grep -q "^FAIL montado: .*NO esta montado" "$2"' _ "$RC" "$OUT"
echo "$MNT" >"$ST/mounted"; echo "$UUID" >"$ST/uuid"
chmod 755 "$MNT/bury"; run comprobar --mount "$MNT"
check "comprobar: <mount>/bury con modo 755 -> FAIL" bash -c '[[ "$1" == 1 ]] && grep -q "^FAIL .*/bury: dueño .*, modo 755" "$2"' _ "$RC" "$OUT"
chmod 700 "$MNT/bury"
FAKE_FREE=1073741824 run comprobar --mount "$MNT"
check "comprobar: poco espacio libre -> FAIL" bash -c '[[ "$1" == 1 ]] && grep -q "^FAIL espacio libre" "$2"' _ "$RC" "$OUT"

# ================================================================================================================ configurar
mkdir -p "$T/bk"
ENVF="$R/.env"; OFFENV="$R/backup-offsite.env"
printf '%s\n' "MSSQL_DATABASE=TheBuryProjectDb" "ERP_DOMAIN=erp.ejemplo.invalid" "COMPOSE_PROJECT_NAME=theburyproject-prod" \
              "BACKUP_DIR=$T/bk" "BACKUP_MIN_FREE_GB=0" "BACKUP_REMOTE=" >"$ENVF"
chmod 600 "$ENVF"; cp -p "$ENVF" "$T/env0"
cfgrun() { OUT="$T/cfg.out"; PATH="$B:$PATH" bash "$S" configurar --mount "$MNT" --env-file "$ENVF" "$@" >"$OUT" 2>&1; RC=$?; }
envv() { grep -E "^$1=" "$ENVF" | tail -n1 | cut -d= -f2-; }
export ENVF; export -f envv   # se usa dentro de `bash -c`
sin_cambios() { [[ ! -e "$OFFENV" ]] && cmp -s "$ENVF" "$T/env0"; }

FAKE_ROOT=1 cfgrun
check "configurar como root se rechaza (rc 1) y no cambia nada" bash -c '[[ "$1" == 1 ]]' _ "$RC"
check "configurar como root: sin cambios" sin_cambios
cfgrun --dry-run
check "configurar --dry-run: rc 0 y muestra los cambios" bash -c '[[ "$1" == 0 ]] && grep -q "BACKUP_REQUIRE_OFFSITE=true" "$2" && grep -q "se CREA" "$2"' _ "$RC" "$OUT"
check "configurar --dry-run: no escribe nada ni llama a docker" bash -c 'cmp -s "$1" "$2" && [[ ! -e "$3" && ! -s "$4" ]]' _ "$ENVF" "$T/env0" "$OFFENV" "$ST/docker-argv"
rm -f "$ST/mounted"; cfgrun
check "configurar con el disco desmontado: rc 8" test "$RC" = 8
check "configurar con el disco desmontado: sin cambios" sin_cambios
echo "$MNT" >"$ST/mounted"
FAKE_OBSCURE_FAIL=1 cfgrun
check "configurar: si rclone obscure falla -> rc 8" test "$RC" = 8
check "configurar: si rclone obscure falla no queda nada a medias" sin_cambios
: >"$ST/docker-argv"; : >"$ST/docker-stdin"; : >"$ST/docker-env"
cfgrun
check "configurar: rc 0" bash -c '[[ "$1" == 0 ]] || { tail -n 8 "$2"; false; }' _ "$RC" "$OUT"
check "configurar: backup-offsite.env 0600 con rclone local + crypt sobre /offsite-disk" bash -c '[[ "$("$2" -c %a "$1")" == 600 ]] && grep -qx "RCLONE_CONFIG_OFFSITE_TYPE=local" "$1" && grep -qx "RCLONE_CONFIG_SECURE_TYPE=crypt" "$1" && grep -qx "RCLONE_CONFIG_SECURE_REMOTE=offsite:/offsite-disk/erp" "$1" && grep -qx "RCLONE_CONFIG_SECURE_FILENAME_ENCRYPTION=standard" "$1"' _ "$OFFENV" "$REAL_STAT"
P1=$(grep '^RCLONE_CONFIG_SECURE_PASSWORD=' "$OFFENV" | cut -d= -f2-); P2=$(grep '^RCLONE_CONFIG_SECURE_PASSWORD2=' "$OFFENV" | cut -d= -f2-)
check "configurar: dos claves presentes, distintas y con formato de 'rclone obscure'" bash -c '[[ ${#1} -ge 22 && ${#2} -ge 22 && "$1" != "$2" && "$1" =~ ^[A-Za-z0-9_-]+$ && "$2" =~ ^[A-Za-z0-9_-]+$ ]]' _ "$P1" "$P2"
check "configurar: las claves NO aparecen en la salida" bash -c '[[ -n "$1" && -n "$2" ]] && ! grep -qF -e "$1" -e "$2" "$3"' _ "$P1" "$P2" "$OUT"
check "configurar: ni las claves ni los secretos de entrada viajan en argv de docker (van por stdin)" bash -c '[[ -s "$4" ]] && ! grep -qF -e "$1" -e "$2" "$3" && ! grep -qF -f "$4" "$3"' _ "$P1" "$P2" "$ST/docker-argv" "$ST/docker-stdin"
check "configurar: obscure se pide con '-' (stdin) al servicio backup-offsite (imagen fijada del compose)" grep -q "run --rm -T --no-deps --quiet-pull backup-offsite obscure -$" "$ST/docker-argv"
check "configurar: docker recibe el .env, el proyecto, el overlay y el directorio del disco de esta instalacion" \
  bash -c 'grep -qxF "$1|theburyproject-prod|docker-compose.yml,docker-compose.offsite-disk.yml|,|$2/bury" "$3" && ! grep -vxF "$1|theburyproject-prod|docker-compose.yml,docker-compose.offsite-disk.yml|,|$2/bury" "$3" | grep -q .' _ "$ENVF" "$MNT" "$ST/docker-env"
check "configurar: .env con las claves de la copia externa en disco" bash -c '[[ "$(envv COMPOSE_PATH_SEPARATOR)" == "," && "$(envv COMPOSE_FILE)" == "docker-compose.yml,docker-compose.offsite-disk.yml" && "$(envv BACKUP_OFFSITE_DISK_DIR)" == "$1/bury" && "$(envv BACKUP_REMOTE)" == "secure:erp" && "$(envv BACKUP_OFFSITE_MARKER)" == ".bury-offsite-ok" && "$(envv BACKUP_REQUIRE_OFFSITE)" == true && "$(envv BACKUP_MIN_FREE_GB)" == 20 ]]' _ "$MNT"
check "configurar: cada clave una sola vez (BACKUP_REMOTE= y BACKUP_MIN_FREE_GB=0 reemplazadas en su lugar)" bash -c 'for k in BACKUP_REMOTE BACKUP_MIN_FREE_GB COMPOSE_FILE BACKUP_REQUIRE_OFFSITE BACKUP_OFFSITE_DISK_DIR; do [[ $(grep -c "^$k=" "$1") == 1 ]] || exit 1; done' _ "$ENVF"
check "configurar: el resto del .env se conserva y sigue con modo 600" bash -c 'grep -qx "ERP_DOMAIN=erp.ejemplo.invalid" "$1" && grep -qx "COMPOSE_PROJECT_NAME=theburyproject-prod" "$1" && [[ "$("$2" -c %a "$1")" == 600 ]]' _ "$ENVF" "$REAL_STAT"
check "configurar: copia previa del .env identica al original y con modo 600" bash -c 'b=$(ls "$1".bak-* 2>/dev/null | head -n1); [[ -n "$b" ]] && cmp -s "$b" "$2" && [[ "$("$3" -c %a "$b")" == 600 ]]' _ "$ENVF" "$T/env0" "$REAL_STAT"
check "configurar: no deja temporales junto al .env" bash -c '! ls "$1".tmp-bury.* >/dev/null 2>&1' _ "$ENVF"
check "configurar: centinela creado con rclone touch en el disco verificado" bash -c '[[ -f "$1/marker" && -f "$2/bury/erp/centinela-cifrado" ]] && grep -q "backup-offsite touch secure:erp/.bury-offsite-ok" "$1/docker-argv"' _ "$ST" "$MNT"
check "configurar: dice dónde quedaron los secretos y los siguientes pasos" bash -c 'grep -qF "SOLO en $2" "$1" && grep -q "backup.sh full" "$1" && grep -q "restore-test.sh --offsite" "$1" && grep -q "disk_paths" "$1"' _ "$OUT" "$OFFENV"
cp -p "$OFFENV" "$T/off1"; cp -p "$ENVF" "$T/env1"; : >"$ST/docker-argv"
cfgrun
check "configurar repetido: rc 0, NO pisa backup-offsite.env ni genera claves nuevas" bash -c '[[ "$1" == 0 ]] && cmp -s "$2" "$3" && ! grep -q " obscure " "$4"' _ "$RC" "$OFFENV" "$T/off1" "$ST/docker-argv"
check "configurar repetido: .env identico (sin claves duplicadas ni otro encabezado)" cmp -s "$ENVF" "$T/env1"
# un backup-offsite.env existente con OTRA configuracion (p. ej. SFTP) nunca se pisa
printf 'RCLONE_CONFIG_OFFSITE_TYPE=sftp\nRCLONE_CONFIG_SECURE_TYPE=crypt\nRCLONE_CONFIG_SECURE_PASSWORD=aaaaaaaaaaaaaaaaaaaaaaaa\n' >"$OFFENV"; chmod 600 "$OFFENV"
cp -p "$OFFENV" "$T/off2"; cp -p "$ENVF" "$T/env2"
cfgrun
check "configurar: backup-offsite.env con otra configuracion -> rc 9 y ni ese archivo ni el .env cambian" bash -c '[[ "$1" == 9 ]] && cmp -s "$2" "$3" && cmp -s "$4" "$5" && grep -q "NO se pisa" "$6"' _ "$RC" "$OFFENV" "$T/off2" "$ENVF" "$T/env2" "$OUT"
check "configurar: el rechazo no imprime los valores del archivo existente" bash -c '! grep -q aaaaaaaaaaaaaaaa "$1"' _ "$OUT"
# BACKUP_REMOTE apuntando a otro destino: no se cambia
rm -f "$OFFENV"; cp -p "$T/env0" "$ENVF"; sed -i 's|^BACKUP_REMOTE=$|BACKUP_REMOTE=offsite:bucket/erp|' "$ENVF"
cfgrun
check "configurar: BACKUP_REMOTE ya configurado con otro destino -> rc 9, sin backup-offsite.env" bash -c '[[ "$1" == 9 && ! -e "$2" ]] && grep -q "otro destino" "$3"' _ "$RC" "$OFFENV" "$OUT"

# ================================================================================================================ comprobar --env-file
cp -p "$T/env0" "$ENVF"; rm -f "$ST/marker"; cfgrun
check "configurar desde cero otra vez: rc 0" test "$RC" = 0
run comprobar --mount "$MNT" --env-file "$ENVF"
check "comprobar --env-file tras configurar: todo PASS, incluida la guarda de backup.sh" bash -c '[[ "$1" == 0 ]] && ! grep -q "^FAIL" "$2" && grep -q "^PASS guarda de backup.sh" "$2" && grep -q "^PASS .env: COMPOSE_FILE incluye docker-compose.offsite-disk.yml" "$2"' _ "$RC" "$OUT"
sed -i 's/,docker-compose.offsite-disk.yml//' "$ENVF"; run comprobar --mount "$MNT" --env-file "$ENVF"
check "comprobar --env-file: COMPOSE_FILE sin el overlay -> FAIL y rc 1" bash -c '[[ "$1" == 1 ]] && grep -q "^FAIL .env: COMPOSE_FILE no incluye" "$2"' _ "$RC" "$OUT"
rm -f "$ST/mounted"; run comprobar --mount "$MNT" --env-file "$ENVF"
check "comprobar --env-file con el disco desmontado: la guarda de backup.sh tambien falla" bash -c '[[ "$1" == 1 ]] && grep -q "^FAIL guarda de backup.sh" "$2"' _ "$RC" "$OUT"

echo; echo "resultado: $PASS OK, $FAIL fallos"; (( FAIL == 0 ))
