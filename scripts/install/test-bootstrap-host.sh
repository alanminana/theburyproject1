#!/usr/bin/env bash
# Pruebas sin root de la etapa del equipo de server-linux-bootstrap.sh (--harden-ssh, --no-sleep, --timezone, controles de RAM/disco/arranque
# grafico/arquitectura, Docker fijado, sesion SSH y --console), de la limpieza de reglas de SSH de ufw (el plan, sobre salidas sinteticas de
# 'ufw show added') y de tailscale-conectar.sh (--dry-run y --verificar). Usa comandos FALSOS en el PATH; no toca el equipo.
#   bash scripts/install/test-bootstrap-host.sh        (exit 0 = todo OK)
set -uo pipefail
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
BOOT="$HERE/server-linux-bootstrap.sh" TSC="$HERE/tailscale-conectar.sh"
T=$(mktemp -d); trap 'rm -rf "$T"' EXIT
PASS=0 FAIL=0
check() { local n=$1; shift; if "$@"; then PASS=$((PASS+1)); echo "PASS $n"; else FAIL=$((FAIL+1)); echo "FAIL $n"; fi; }
ME=$(id -un)

check "bash -n server-linux-bootstrap.sh, tailscale-conectar.sh y esta prueba" bash -c 'bash -n "$1" && bash -n "$2" && bash -n "$3"' _ "$BOOT" "$TSC" "${BASH_SOURCE[0]}"

# --- comandos falsos del equipo (se leen de variables VS_*)
mkdir -p "$T/bin"
cat >"$T/bin/uname" <<'STUB'
#!/usr/bin/env bash
[[ "${1:-}" == -m ]] && { echo "${VS_ARCH:-x86_64}"; exit 0; }
exec /bin/uname "$@"
STUB
cat >"$T/bin/systemctl" <<'STUB'
#!/usr/bin/env bash
[[ "${1:-}" == get-default ]] && echo "${VS_TARGET:-multi-user.target}"
exit 0
STUB
# Sin paquetes de Docker instalados: el resultado no depende del equipo (el runner del CI trae algunos y el --dry-run listaria solo esos)
printf '#!/usr/bin/env bash\nexit 1\n' >"$T/bin/dpkg-query"
printf '#!/usr/bin/env bash\necho "${VS_TZ:-Etc/UTC}"\n' >"$T/bin/timedatectl"
printf '#!/usr/bin/env bash\necho "Filesystem 1024-blocks Used Available Capacity Mounted on"\necho "/dev/x 200000000 1 ${VS_DF_KB:-100000000} 1%% /"\n' >"$T/bin/df"
chmod +x "$T/bin/"*
printf 'MemTotal:       %s kB\n' 16302420 >"$T/mem16"; printf 'MemTotal:       %s kB\n' 3984588 >"$T/mem4"
printf '# comentario\nssh-ed25519 AAAAC3Nza-sintetica prueba@pc\n' >"$T/ak"; printf '# solo un comentario\n\n' >"$T/ak-vacio"
# boot ARGS...: bootstrap en --dry-run con los comandos falsos, sin la sesion SSH del que corre la prueba
boot() { env -u SSH_CONNECTION -u SSH_CLIENT PATH="$T/bin:$PATH" BURY_MEMINFO="${VS_MEM:-$T/mem16}" BURY_FORCE_DOCKER_INSTALL=1 \
  timeout 120 bash "$BOOT" --dry-run --user "$ME" --allow-from 192.168.1.0/24 "$@" 2>&1; }
said() { grep -qF -- "$1" <<<"$OUT"; }
nsaid() { ! said "$1"; }

# --- arquitectura, RAM, disco, arranque grafico (solo avisos salvo la arquitectura)
OUT=$(VS_ARCH=aarch64 boot); rc=$?
check "arquitectura aarch64 -> error (la imagen de SQL Server es amd64)" bash -c '[[ $1 != 0 ]] && grep -q "necesita x86_64" <<<"$2"' _ "$rc" "$OUT"
OUT=$(boot); rc=$?
check "equipo correcto (x86_64, 16 GB, disco, multi-user) -> rc 0" test "$rc" = 0
check "...sin avisos de RAM, disco ni modo grafico" bash -c '! grep -Eq "AVISO: (RAM|quedan .* GB libres|arranca en modo grafico)" <<<"$1"' _ "$OUT"
check "...Docker fijado: apt-mark hold de los cinco paquetes (y como actualizarlo en la cabecera)" said "apt-mark hold docker-ce docker-ce-cli containerd.io docker-buildx-plugin docker-compose-plugin"
check "...la cabecera explica apt-mark unhold" bash -c 'bash "$1" --help | grep -q "apt-mark unhold"' _ "$BOOT"
OUT=$(VS_MEM="$T/mem4" boot); check "RAM de 4 GB -> AVISO (no error)" bash -c 'grep -q "AVISO: RAM de 4.1 GB" <<<"$1" && grep -q "OK bootstrap completo" <<<"$1"' _ "$OUT"
OUT=$(VS_DF_KB=5000000 boot); check "5 GB libres en / -> AVISO" said "AVISO: quedan 5.1 GB libres en /"

# --- aviso final: en una instalacion nueva manda a install.sh; al repetirlo con el ERP ya instalado, no
OUT=$(boot); check "sin ERP instalado -> el siguiente paso es install.sh" said "Siguiente: scripts/install/install.sh"
mkdir -p "$T/clon/scripts" "$T/clon/.deploy-state/theburyproject"; cp -r "$HERE" "$T/clon/scripts/install"
echo "theburyproject/erp:20261227-0123abcd" >"$T/clon/.deploy-state/theburyproject/current-image"
OUT=$(BOOT="$T/clon/scripts/install/server-linux-bootstrap.sh" boot)
check "con el ERP ya instalado -> no manda a repetir install.sh" bash -c 'grep -q "El ERP ya esta instalado en este clon" <<<"$1" && ! grep -q "Siguiente: scripts/install/install.sh" <<<"$1"' _ "$OUT"
OUT=$(VS_TARGET=graphical.target boot); check "arranque grafico (Ubuntu Desktop) -> AVISO" said "arranca en modo grafico (graphical.target"

# --- zona horaria
OUT=$(boot); check "sin --timezone y zona Etc/UTC -> AVISO del cron en hora local" said "AVISO: zona horaria Etc/UTC"
OUT=$(VS_TZ=America/Argentina/Buenos_Aires boot); check "sin --timezone y zona local -> sin aviso" nsaid "AVISO: zona horaria"
OUT=$(boot --timezone America/Argentina/Buenos_Aires)
check "--timezone: cambia la zona y reinicia cron" bash -c 'grep -q "\[dry-run\] timedatectl set-timezone America/Argentina/Buenos_Aires" <<<"$1" && grep -q "\[dry-run\] systemctl try-restart cron" <<<"$1"' _ "$OUT"
OUT=$(VS_TZ=America/Argentina/Buenos_Aires boot --timezone America/Argentina/Buenos_Aires)
check "--timezone ya aplicada -> no la vuelve a cambiar (idempotente)" bash -c 'grep -q "ya configurada" <<<"$1" && ! grep -q "set-timezone" <<<"$1"' _ "$OUT"
for tz in 'Marte/Olympus' '../../etc/passwd' 'America/Argentina/Buenos_Aires;id' ''; do
  check "--timezone '$tz' invalida -> error" bash -c '! env PATH="$1:$PATH" bash "$2" --dry-run --user "$3" --allow-from 10.0.0.0/8 --timezone "$4" >/dev/null 2>&1' _ "$T/bin" "$BOOT" "$ME" "$tz"
done

# --- sin suspension
OUT=$(boot --no-sleep)
check "--no-sleep: enmascara los cuatro targets de suspension" said "[dry-run] systemctl mask sleep.target suspend.target hibernate.target hybrid-sleep.target"
check "--no-sleep: escribe el drop-in de logind" said "[dry-run] escribir /etc/systemd/logind.conf.d/50-bury-servidor.conf"
check "--no-sleep: el drop-in pone tapa, tecla de suspension e inactividad en ignore" bash -c 'for k in HandleLidSwitch HandleSuspendKey IdleAction; do grep -q "$k=ignore" "$1" || exit 1; done' _ "$BOOT"
check "sin --no-sleep no enmascara nada" bash -c '! grep -q "systemctl mask" <<<"$1"' _ "$(boot)"

# --- SSH solo con clave
OUT=$(boot --harden-ssh); rc=$?
check "--harden-ssh sin authorized_keys -> se niega" bash -c '[[ $1 != 0 ]] && grep -q "no tiene ninguna clave" <<<"$2"' _ "$rc" "$OUT"
OUT=$(BURY_AUTHORIZED_KEYS="$T/ak-vacio" boot --harden-ssh); rc=$?
check "--harden-ssh con authorized_keys solo con comentarios -> se niega" test "$rc" != 0
OUT=$(BURY_AUTHORIZED_KEYS="$T/ak" boot --harden-ssh); rc=$?
check "--harden-ssh con una clave -> sigue (rc 0)" test "$rc" = 0
check "...escribe 10-bury-solo-clave.conf, lo valida con sshd -t y recarga ssh" said "[dry-run] escribir /etc/ssh/sshd_config.d/10-bury-solo-clave.conf"
check "...el drop-in deja contrasena, teclado interactivo, root y X11 en no" bash -c 'for k in "PasswordAuthentication no" "KbdInteractiveAuthentication no" "PermitRootLogin no" "X11Forwarding no"; do grep -qF "$k" "$1" || exit 1; done' _ "$BOOT"
check "...valida con sshd -t antes de recargar y restaura si falla" bash -c 'grep -q "SSHD\" -t" "$1" && grep -q "se dejo como estaba" "$1"' _ "$BOOT"

# --- sesion SSH y --console (H-19). Las dos primeras suponen que la prueba NO corre dentro de una sesion SSH (como en el CI).
if [[ -z "${SSH_CONNECTION:-}${SSH_CLIENT:-}" ]]; then
  OUT=$(boot --admin-from 192.168.1.20)
  check "--admin-from sin sesion SSH detectable (dry-run) -> AVISO de que la corrida real se detiene salvo --console" said "la corrida real se detendra aqui salvo --console"
  OUT=$(boot --admin-from 192.168.1.20 --console)
  check "--console -> se asume la consola fisica" said "--console: se asume la consola fisica"
else echo "SKIP sin sesion SSH / --console: esta prueba corre dentro de una sesion SSH"; fi
OUT=$(SSH_CONNECTION="192.168.1.20 50000 192.168.1.10 22" env PATH="$T/bin:$PATH" BURY_MEMINFO="$T/mem16" BURY_FORCE_DOCKER_INSTALL=1 bash "$BOOT" --dry-run --user "$ME" --allow-from 192.168.1.0/24 --admin-from 192.168.1.20 2>&1)
check "sesion SSH (SSH_CONNECTION) dentro de --admin-from -> sigue" said "sesion SSH desde 192.168.1.20: dentro de --admin-from"
# Como tras 'sudo' (env_reset) y sin tty: el bootstrap no hereda SSH_CONNECTION; la tiene un proceso antecesor ('bash -c', que sigue vivo
# porque ejecuta dos comandos).
anc() { SSH_CONNECTION="$1 50000 192.168.1.10 22" bash -c 'env -u SSH_CONNECTION -u SSH_CLIENT PATH="$1:$PATH" BURY_MEMINFO="$2" BURY_FORCE_DOCKER_INSTALL=1 bash "$3" --dry-run --user "$4" --allow-from 192.168.1.0/24 --admin-from 192.168.1.20; echo "rc=$?"' _ "$T/bin" "$T/mem16" "$BOOT" "$ME" 2>&1; }
OUT=$(anc 192.168.1.20)
check "sin SSH_CONNECTION propio la sesion se detecta en un proceso antecesor (dentro de --admin-from -> sigue)" bash -c 'grep -q "sesion SSH desde 192.168.1.20: dentro de --admin-from" <<<"$1" && grep -q "^rc=0$" <<<"$1"' _ "$OUT"
OUT=$(anc 192.168.1.99)
check "...y si queda fuera de --admin-from se detiene (ufw dejaria sin acceso)" bash -c 'grep -q "tu sesion SSH actual (192.168.1.99) no esta dentro de --admin-from" <<<"$1" && grep -q "^rc=1$" <<<"$1"' _ "$OUT"
OUT=$(SSH_CONNECTION="::ffff:192.168.1.20 50000 ::ffff:192.168.1.10 22" env PATH="$T/bin:$PATH" BURY_MEMINFO="$T/mem16" BURY_FORCE_DOCKER_INSTALL=1 bash "$BOOT" --dry-run --user "$ME" --allow-from 192.168.1.0/24 --admin-from 192.168.1.20 2>&1)
check "sesion por IPv4 mapeada en IPv6 (::ffff:) -> se reconoce" said "sesion SSH desde 192.168.1.20: dentro de --admin-from"
OUT=$(boot --admin-from 192.168.1.20,100.101.2.3 --console)
check "ufw: las reglas de SSH llevan la marca bury-ssh" bash -c 'grep -q "ufw allow from 192.168.1.20 to any port 22 proto tcp comment bury-ssh" <<<"$1" && grep -q "ufw allow in on tailscale0 from 100.101.2.3 to any port 22 proto tcp comment bury-ssh" <<<"$1"' _ "$OUT"
check "ufw: despues de activarlo se revisan las reglas marcadas viejas" bash -c 'a=$(grep -n "ufw --force enable" <<<"$1" | cut -d: -f1); b=$(grep -n "quitar las reglas de SSH marcadas" <<<"$1" | cut -d: -f1); [[ -n $a && -n $b ]] && (( b > a ))' _ "$OUT"

# --- plan de limpieza de reglas de SSH (el python que usa el bootstrap, sobre salidas sinteticas de 'ufw show added')
sed -n "/^UFW_PLAN_PY=\$(cat <<'PY'\$/,/^PY\$/p" "$BOOT" | sed '1d;$d' >"$T/plan.py"
check "se extrae el plan de limpieza del bootstrap" test -s "$T/plan.py"
plan() { printf '%s\n' "${@:2}" | python3 -I "$T/plan.py" bury-ssh "$1"; }
H='Added user rules (see '"'"'ufw status'"'"' for running firewall):'
P=$(plan "192.168.1.20 100.101.2.3@tailscale0" "$H" \
  "ufw allow from 192.168.1.20 to any port 22 proto tcp comment 'bury-ssh'" \
  "ufw allow in on tailscale0 from 100.101.2.3 to any port 22 proto tcp comment 'bury-ssh'" \
  "ufw allow from 192.168.1.30 to any port 22 proto tcp comment 'bury-ssh'" \
  "ufw allow in on tailscale0 from 100.64.0.0/10 to any port 22 proto tcp comment 'bury-ssh'" \
  "ufw allow from 192.168.1.40 to any port 22 proto tcp" \
  "ufw allow 41641/udp comment 'bury-ssh'")
check "plan: quita la regla marcada de un equipo que ya no esta" grep -qx "BORRAR allow from 192.168.1.30 to any port 22 proto tcp" <<<"$P"
check "plan: quita la regla marcada de la tailnet entera que ya no esta" grep -qx "BORRAR allow in on tailscale0 from 100.64.0.0/10 to any port 22 proto tcp" <<<"$P"
check "plan: NO quita las vigentes" bash -c '! grep -E "BORRAR .*(192\.168\.1\.20|100\.101\.2\.3) " <<<"$1"' _ "$P"
check "plan: una regla SIN la marca fuera de --admin-from solo se avisa" grep -qx "AJENA ufw allow from 192.168.1.40 to any port 22 proto tcp" <<<"$P"
check "plan: no toca reglas que no son de SSH 22 aunque tengan la marca" bash -c '! grep -q 41641 <<<"$1"' _ "$P"
P=$(plan "100.101.2.3/32@tailscale0" "ufw allow in on tailscale0 from 100.101.2.3 to any port 22 proto tcp comment 'bury-ssh'" "ufw allow from 192.168.1.30 to any port 22 proto tcp comment 'bury-ssh'")
check "plan: 100.101.2.3/32 y 100.101.2.3 son la misma regla (no la borra)" bash -c 'grep -qx "BORRAR allow from 192.168.1.30 to any port 22 proto tcp" <<<"$1" && ! grep -q "100.101.2.3" <<<"$1"' _ "$P"
P=$(plan "100.101.2.3@tailscale0" "ufw allow from 100.101.2.3 to any port 22 proto tcp comment 'bury-ssh'" "ufw allow in on tailscale0 from 100.101.2.3 to any port 22 proto tcp comment 'bury-ssh'")
check "plan: la misma IP sin la interfaz tailscale0 es otra regla (se quita)" grep -qx "BORRAR allow from 100.101.2.3 to any port 22 proto tcp" <<<"$P"
P=$(plan "192.168.1.20" "ufw allow from 192.168.1.30 to any port 22 proto tcp comment 'bury-ssh'" "ufw allow from 192.168.1.31 to any port 22 proto tcp comment 'bury-ssh'")
check "plan: si no reconoce ninguna vigente marcada NO borra nada (nunca cero reglas de SSH)" bash -c '! grep -q BORRAR <<<"$1" && grep -q "^NADA" <<<"$1"' _ "$P"
P=$(plan "192.168.1.20" "(None)")
check "plan: sin reglas reconocibles -> no borra nada y lo avisa (no en silencio)" test "$P" = NADA
P=$(plan "192.168.1.20" "ufw allow from 192.168.1.20 to any port 22 proto tcp comment 'bury-ssh'")
check "plan: solo la vigente -> nada que hacer" test -z "$P"

# --- tailscale-conectar.sh
cat >"$T/bin/ip" <<'STUB'
#!/usr/bin/env bash
[[ "$*" == "-o -4 addr show" ]] || exit 1
printf '%s\n' "1: lo    inet 127.0.0.1/8 scope host lo\       valid_lft forever preferred_lft forever" \
  "2: ${VS_IF:-enp3s0}    inet 192.168.1.10/24 brd 192.168.1.255 scope global ${VS_IF:-enp3s0}\       valid_lft forever preferred_lft forever" \
  "3: docker0    inet 172.17.0.1/16 brd 172.17.255.255 scope global docker0\       valid_lft forever preferred_lft forever" \
  "4: tailscale0    inet 100.101.2.3/32 scope global tailscale0\       valid_lft forever preferred_lft forever"
STUB
cat >"$T/bin/tailscale" <<'STUB'
#!/usr/bin/env bash
case "$1 ${2:-}" in
  "debug prefs") printf '{"NetfilterMode":%s,"AdvertiseRoutes":%s}\n' "${VS_TS_NF:-1}" "${VS_TS_RUTAS-[\"192.168.1.10/32\"]}" ;;
  "status --json") printf '{"BackendState":"%s","Self":{"TailscaleIPs":["100.101.2.3","fd7a:115c:a1e0::1"],"Tags":["tag:erp"],"PrimaryRoutes":%s}}\n' "${VS_TS_ESTADO:-Running}" "${VS_TS_PRIM-[\"192.168.1.10/32\"]}" ;;
  *) exit 1 ;;
esac
STUB
chmod +x "$T/bin/ip" "$T/bin/tailscale"
tsc() { env PATH="$T/bin:$PATH" timeout 60 bash "$TSC" "$@" 2>&1; }
rcode() { "$@" >/dev/null 2>&1; echo $?; }
check "tailscale-conectar: sin --lan-ip -> error de uso (2)" test "$(rcode tsc --dry-run)" = 2
for v in 8.8.8.8 100.101.2.3 192.168.1.0/24 192.168.1.256 192.168.01.10 erp.local; do
  check "tailscale-conectar: --lan-ip $v (no es una IPv4 privada) -> 2" test "$(rcode tsc --dry-run --lan-ip "$v")" = 2
done
check "tailscale-conectar: --hostname invalido -> 2" test "$(rcode tsc --dry-run --lan-ip 192.168.1.10 --hostname 'Mal Nombre')" = 2
check "tailscale-conectar: IP privada que no es de este equipo -> 1" test "$(rcode tsc --dry-run --lan-ip 192.168.1.11)" = 1
check "tailscale-conectar: IP de una interfaz de Docker (docker0) -> 1" test "$(rcode tsc --dry-run --lan-ip 172.17.0.1)" = 1
check "tailscale-conectar: IP en una interfaz que no es de la LAN (wg0) -> 1" test "$(VS_IF=wg0 rcode tsc --dry-run --lan-ip 192.168.1.10)" = 1
OUT=$(tsc --dry-run --lan-ip 192.168.1.10); rc=$?
check "tailscale-conectar --dry-run -> rc 0" test "$rc" = 0
for f in "tailscale up" "--hostname=tbp" "--advertise-tags=tag:erp" "--advertise-routes=192.168.1.10/32" "--accept-dns=false" "--accept-routes=false" "--ssh=false" "--netfilter-mode=nodivert"; do
  check "tailscale-conectar: el comando lleva $f" said "$f"
done
check "tailscale-conectar: nunca pasa claves de autenticacion ni exit node" bash -c '! grep -Eqi "auth-?key|advertise-exit-node|--reset" <<<"$1"' _ "$OUT"
check "tailscale-conectar: --hostname propio" bash -c 'grep -q -- "--hostname=erp-local" <<<"$1"' _ "$(tsc --dry-run --lan-ip 192.168.1.10 --hostname erp-local)"
OUT=$(tsc --verificar --lan-ip 192.168.1.10); rc=$?
check "--verificar: nodivert, ruta anunciada y aprobada -> rc 0" test "$rc" = 0
check "--verificar: informa la IP 100.x del servidor" said "IP del servidor en Tailscale: 100.101.2.3"
check "--verificar: con la ruta aprobada no pide aprobarla" nsaid "Edit route settings"
check "--verificar: muestra el bootstrap con la LAN y la tailnet" said "--allow-from 192.168.1.0/24,100.64.0.0/10"
check "--verificar: muestra como validar la politica con --lan-ip" said "--require-real-identities --lan-ip 192.168.1.10"
OUT=$(VS_TS_PRIM=null tsc --verificar --lan-ip 192.168.1.10); rc=$?
check "--verificar: ruta sin aprobar -> PENDIENTE y como aprobarla (rc 0)" bash -c '[[ $1 == 0 ]] && grep -q "PENDIENTE aprobar la ruta 192.168.1.10/32" <<<"$2" && grep -q "Edit route settings" <<<"$2"' _ "$rc" "$OUT"
check "--verificar: netfilter 'on' -> FALLA (rc 1)" bash -c '[[ $1 == 1 ]] && grep -q "FALLA netfilter en modo .on." <<<"$2"' _ "$(VS_TS_NF=2 rcode tsc --verificar --lan-ip 192.168.1.10)" "$(VS_TS_NF=2 tsc --verificar --lan-ip 192.168.1.10)"
check "--verificar: ruta sin anunciar -> rc 1" test "$(VS_TS_RUTAS=null rcode tsc --verificar --lan-ip 192.168.1.10)" = 1
check "--verificar: otra ruta ademas de la /32 -> rc 1" test "$(VS_TS_RUTAS='["192.168.1.10/32","192.168.1.0/24"]' rcode tsc --verificar --lan-ip 192.168.1.10)" = 1
check "--verificar: exit node anunciado -> rc 1" test "$(VS_TS_RUTAS='["192.168.1.10/32","0.0.0.0/0","::/0"]' rcode tsc --verificar --lan-ip 192.168.1.10)" = 1
check "--verificar: Tailscale sin conectar -> rc 1" test "$(VS_TS_ESTADO=NeedsLogin rcode tsc --verificar --lan-ip 192.168.1.10)" = 1
check "tailscale-conectar --help" bash -c 'bash "$1" --help | grep -q "netfilter-mode=nodivert"' _ "$TSC"

echo; echo "bootstrap host tests: $PASS PASS, $FAIL FAIL"; (( FAIL == 0 ))
