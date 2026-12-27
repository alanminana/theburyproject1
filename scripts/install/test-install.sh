#!/usr/bin/env bash
# Tests focalizados del instalador (scripts/install/install.sh). Sin docker ni root; todo en un temp dir.
#   bash scripts/install/test-install.sh        (exit 0 = todo OK)
# No imprime secretos generados: solo PASS/FAIL.
set -uo pipefail
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
INSTALL="$HERE/install.sh"
T=$(mktemp -d); trap 'rm -rf "$T"' EXIT
PASS=0 FAIL=0
ok()   { PASS=$((PASS+1)); echo "PASS $1"; }
bad()  { FAIL=$((FAIL+1)); echo "FAIL $1"; }
check() { local name=$1; shift; if "$@"; then ok "$name"; else bad "$name"; fi; }
val() { grep -E "^$2=" "$1" | tail -n1 | cut -d= -f2-; }   # val ARCHIVO CLAVE

# H-23: `ip` simulado para que la deteccion de la IP del servidor sea determinista (192.0.2.10, TEST-NET-1) en todos los casos.
# FAKE_IP_OUT reemplaza la salida de `ip -4 route get`; FAKE_IP_FAIL=1 simula que no hay ruta.
mkdir -p "$T/ipbin"
cat >"$T/ipbin/ip" <<'STUB'
#!/usr/bin/env bash
[[ "${FAKE_IP_FAIL:-0}" == 1 ]] && { echo "RTNETLINK answers: Network is unreachable" >&2; exit 2; }
printf '%s\n' "${FAKE_IP_OUT:-1.1.1.1 via 192.0.2.1 dev eth0 src 192.0.2.10 uid 1000}" "    cache"
STUB
chmod +x "$T/ipbin/ip"
export PATH="$T/ipbin:$PATH"

check "bash -n install.sh" bash -n "$INSTALL"
check "bash -n test-install.sh" bash -n "${BASH_SOURCE[0]}"

# deploy.sh exige backup.sh ejecutable: todos los .sh versionados deben tener modo 100755 en Git (si no, un clone nuevo falla al actualizar)
if git -C "$HERE" rev-parse --is-inside-work-tree >/dev/null 2>&1; then
  check "todos los .sh versionados son ejecutables en Git (100755)" bash -c '[[ -z "$(git -C "$1" ls-files -s "*.sh" | awk "\$1 != \"100755\" {print \$4}")" ]]' _ "$HERE"
fi

# --- generacion basica (community) ----------------------------------------------------------------------------------------
E="$T/a.env"
bash "$INSTALL" --env-only --env-file "$E" --domain tbp --admin-email soporte@example.com --backup-dir /srv/bury-test >/dev/null 2>&1; rc=$?
check "--env-only genera .env (rc=0)" test "$rc" = 0 -a -s "$E"
check "sin CHANGE_ME" bash -c '! grep -qi CHANGE_ME "$1"' _ "$E"
for k in MSSQL_SA_PASSWORD MSSQL_DATABASE ERP_DB_USER ERP_DB_PASSWORD ERP_MIGRATION_USER ERP_MIGRATION_PASSWORD ADMIN_EMAIL ERP_DOMAIN ADMIN_PASSWORD; do
  check "define $k" bash -c '[[ -n "$(grep -E "^$2=" "$1" | cut -d= -f2-)" ]]' _ "$E" "$k"
done
check "ERP_DOMAIN=tbp" test "$(val "$E" ERP_DOMAIN)" = tbp
check "ADMIN_EMAIL correcto" test "$(val "$E" ADMIN_EMAIL)" = soporte@example.com
check "MSSQL_PID=Express" test "$(val "$E" MSSQL_PID)" = Express
check "licencia community sin key" test "$(val "$E" AUTOMAPPER_LICENSE_MODE)" = community -a -z "$(val "$E" AUTOMAPPER_LICENSE_KEY)"
check "BACKUP_REQUIRE_OFFSITE=false" test "$(val "$E" BACKUP_REQUIRE_OFFSITE)" = false
check "BACKUP_DIR configurado" test "$(val "$E" BACKUP_DIR)" = /srv/bury-test
check "BACKUP_MIN_FREE_GB=20 en un .env nuevo (un solo disco: la retencion por capacidad deja lugar a la base)" test "$(val "$E" BACKUP_MIN_FREE_GB)" = 20
check "usuario de app != usuario de migracion" test "$(val "$E" ERP_DB_USER)" != "$(val "$E" ERP_MIGRATION_USER)"
check "las 3 passwords SQL son distintas entre si" bash -c '[[ "$1" != "$2" && "$2" != "$3" && "$1" != "$3" ]]' _ \
  "$(val "$E" MSSQL_SA_PASSWORD)" "$(val "$E" ERP_DB_PASSWORD)" "$(val "$E" ERP_MIGRATION_PASSWORD)"
strong() { [[ ${#1} -ge "$2" && "$1" =~ [A-Z] && "$1" =~ [a-z] && "$1" =~ [0-9] && "$1" =~ ^[A-Za-z0-9]+$ ]]; }
for k in MSSQL_SA_PASSWORD ERP_DB_PASSWORD ERP_MIGRATION_PASSWORD; do
  check "$k: >=28 alfanumericos con mayuscula, minuscula y digito" strong "$(val "$E" "$k")" 28
done
check "ADMIN_PASSWORD: >=20 con mayuscula, minuscula y digito" strong "$(val "$E" ADMIN_PASSWORD)" 20

# permisos 0600 (NTFS bajo Git Bash ignora chmod: se omite ahi, en Linux siempre corre)
: >"$T/probe"; chmod 0600 "$T/probe"
if [[ "$(stat -c %a "$T/probe")" == 600 ]]; then check ".env con modo 600" test "$(stat -c %a "$E")" = 600; else echo "SKIP modo 600: el filesystem no respeta chmod"; fi

# --- las claves del .env generado son exactamente las de .env.example (sin claves nuevas ni faltantes) ----------------------
keys() { grep -E '^[A-Z_][A-Z0-9_]*=' "$1" | cut -d= -f1 | sort; }
check "mismo conjunto de claves que .env.example" diff <(keys "$HERE/../../.env.example") <(keys "$E") >/dev/null

# --- idempotencia: no pisa un .env existente ------------------------------------------------------------------------------
before=$(cksum <"$E")
bash "$INSTALL" --env-only --env-file "$E" --admin-email otro@example.com >/dev/null 2>&1; rc=$?
check "--env-only con .env existente falla (rc!=0)" test "$rc" != 0
check "el .env existente no se modifico" test "$(cksum <"$E")" = "$before"

# --- compatibilidad con el preflight: modo community acepta key vacia ----------------------------------------------------
start=$(grep -n 'am_mode_line=' "$HERE/../deploy/preflight.sh" | head -1 | cut -d: -f1)
end=$(grep -n 'unset am_mode_line' "$HERE/../deploy/preflight.sh" | cut -d: -f1)
sed -n "${start},${end}p" "$HERE/../deploy/preflight.sh" >"$T/snippet.sh"
pf() { ( DP_ENV_FILE="$1"; FAIL=0; log(){ :; }; source "$T/snippet.sh"; exit "$FAIL" ); }
check "preflight acepta el .env community generado" pf "$E"

# --- licencia comercial ---------------------------------------------------------------------------------------------------
bash "$INSTALL" --env-only --env-file "$T/b.env" --admin-email a@example.com --license commercial >/dev/null 2>&1; rc=$?
check "--license commercial sin key falla" test "$rc" != 0 -a ! -e "$T/b.env"
bash "$INSTALL" --env-only --env-file "$T/c.env" --admin-email a@example.com --license commercial --automapper-key KEY.sintetica.123 >/dev/null 2>&1; rc=$?
check "--license commercial con key genera .env" test "$rc" = 0 -a "$(val "$T/c.env" AUTOMAPPER_LICENSE_KEY)" = KEY.sintetica.123 -a -z "$(val "$T/c.env" AUTOMAPPER_LICENSE_MODE)"
check "preflight acepta el .env comercial con key" pf "$T/c.env"

# --- validaciones de argumentos -------------------------------------------------------------------------------------------
rej() { bash "$INSTALL" --env-only --env-file "$T/x.env" "$@" >/dev/null 2>&1; local r=$?; [[ $r != 0 && ! -e "$T/x.env" ]]; }
check "rechaza correo invalido" rej --admin-email no-es-correo
check "rechaza falta de correo" rej --domain tbp
check "rechaza dominio invalido" rej --admin-email a@example.com --domain 'tb p;x'
check "rechaza licencia desconocida" rej --admin-email a@example.com --license gratis
check "rechaza backup-dir relativo" rej --admin-email a@example.com --backup-dir relativo/dir
check "rechaza backup-dir con caracteres raros" rej --admin-email a@example.com --backup-dir '/srv/a b;rm'
check "rechaza argumento desconocido" rej --admin-email a@example.com --foo
check "rechaza --domain vacio" rej --admin-email a@example.com --domain ''

# --- H-23: acceso por IP. Sin --domain, un .env nuevo usa la IPv4 principal del servidor ---------------------------------------
out=$(bash "$INSTALL" --env-only --env-file "$T/ip.env" --admin-email a@example.com 2>&1); rc=$?
check "sin --domain: el .env nuevo usa la IP detectada del servidor" test "$rc" = 0 -a "$(val "$T/ip.env" ERP_DOMAIN)" = 192.0.2.10
check "sin --domain: muestra la direccion detectada y que debe estar reservada" bash -c 'grep -q "Direccion del ERP: https://192.0.2.10 .*IP detectada" <<<"$1" && grep -q "RESERVADA" <<<"$1"' _ "$out"
check "sin --domain: --env-only no muestra la password inicial" bash -c '! grep -qF "$2" <<<"$1"' _ "$out" "$(val "$T/ip.env" ADMIN_PASSWORD)"
FAKE_IP_FAIL=1 bash "$INSTALL" --env-only --env-file "$T/noip.env" --admin-email a@example.com >"$T/noip.out" 2>&1; rc=$?
check "sin --domain y sin IP detectable: se detiene sin crear el .env" test "$rc" != 0 -a ! -e "$T/noip.env"
check "sin --domain y sin IP detectable: pide --domain" grep -q -- '--domain <IP' "$T/noip.out"
check "sin --domain y sin IP detectable: no deja temporales con secretos" bash -c '! ls "$1"/noip.env.* >/dev/null 2>&1' _ "$T"
for o in "1.1.1.1 via 10.0.0.1 dev lo src 127.0.0.1" "1.1.1.1 dev eth0 src 169.254.3.4" "1.1.1.1 dev eth0" "1.1.1.1 dev eth0 src 300.1.1.1" "1.1.1.1 dev eth0 src 010.1.1.1"; do
  FAKE_IP_OUT="$o" bash "$INSTALL" --env-only --env-file "$T/badip.env" --admin-email a@example.com >/dev/null 2>&1; rc=$?
  check "rechaza una IP detectada inservible ('$o')" test "$rc" != 0 -a ! -e "$T/badip.env"
done
bash "$INSTALL" --env-only --env-file "$T/lit.env" --admin-email a@example.com --domain 192.168.1.10 >/dev/null 2>&1
check "--domain acepta la IP del servidor" test "$(val "$T/lit.env" ERP_DOMAIN)" = 192.168.1.10
FAKE_IP_FAIL=1 bash "$INSTALL" --env-only --env-file "$T/explicit.env" --admin-email a@example.com --domain tbp >/dev/null 2>&1; rc=$?
check "--domain explicito no depende de la deteccion" test "$rc" = 0 -a "$(val "$T/explicit.env" ERP_DOMAIN)" = tbp

# --- Windows Server (VM Hyper-V): bootstrap Linux y firewall de puertos publicados ----------------------------------------------
BOOT="$HERE/server-linux-bootstrap.sh"; FW="$HERE/bury-firewall.sh"
check "bash -n server-linux-bootstrap.sh" bash -n "$BOOT"
check "bash -n bury-firewall.sh" bash -n "$FW"
ME=$(id -un)
bootdry() { BURY_FORCE_DOCKER_INSTALL=1 bash "$BOOT" --dry-run --user "$ME" "$@" 2>&1; }
out=$(bootdry --allow-from 192.168.1.0/24,100.64.0.0/10 --admin-from 100.64.0.0/10 --backup-dir /srv/bury-test --tailscale); rc=$?
check "bootstrap --dry-run completo (rc=0)" test "$rc" = 0
check "bootstrap: Docker Engine desde el repo oficial" grep -q 'download.docker.com/linux/ubuntu/gpg' <<<"$out"
check "bootstrap: shutdown-timeout 60 en daemon.json" grep -q 'shutdown-timeout": 60' <<<"$out"
check "bootstrap: drop-in que aplica el firewall con dockerd" grep -q 'bury-firewall' <<<"$out"
check "bootstrap: firewall con las dos redes" grep -q '192.168.1.0/24 100.64.0.0/10@tailscale0' <<<"$out"
check "bootstrap: la red de Tailscale se ata a la interfaz tailscale0" grep -q '100.64.0.0/10@tailscale0' <<<"$out"
check "bootstrap: ufw solo SSH desde --admin-from, atado a tailscale0" grep -q 'ufw allow in on tailscale0 from 100.64.0.0/10 to any port 22 proto tcp' <<<"$out"
check "bootstrap: la LAN (--allow-from) NO recibe regla de SSH en ufw" bash -c '! grep -E "ufw allow .*192\.168\.1\.0/24" <<<"$1"' _ "$out"
check "bootstrap: ufw no abre el 443 (lo filtra DOCKER-USER)" bash -c '! grep -E "ufw allow .*port 443" <<<"$1"' _ "$out"
# Administracion con minimo privilegio: red LAN completa rechazada; equipos /32 y tailnet permitidos
adm() { BURY_FORCE_DOCKER_INSTALL=1 bash "$BOOT" --dry-run --user "$ME" --allow-from 192.168.1.0/24 "$@" 2>&1; }
check "bootstrap rechaza --admin-from con la LAN completa (/24)" bash -c '! BURY_FORCE_DOCKER_INSTALL=1 bash "$1" --dry-run --user "$2" --allow-from 192.168.1.0/24 --admin-from 192.168.1.0/24 >/dev/null 2>&1' _ "$BOOT" "$ME"
check "bootstrap rechaza --admin-from 10.0.0.0/8, 172.16.0.0/12 y 100.0.0.0/8" bash -c 'for v in 10.0.0.0/8 172.16.0.0/12 100.0.0.0/8 100.64.0.0/9; do BURY_FORCE_DOCKER_INSTALL=1 bash "$1" --dry-run --user "$2" --allow-from 192.168.1.0/24 --admin-from "$v" >/dev/null 2>&1 && exit 1; done; exit 0' _ "$BOOT" "$ME"
check "bootstrap rechaza --admin-from con LAN aunque venga mezclada con una IP valida" bash -c '! BURY_FORCE_DOCKER_INSTALL=1 bash "$1" --dry-run --user "$2" --allow-from 192.168.1.0/24 --admin-from 192.168.1.5,192.168.1.0/24 >/dev/null 2>&1' _ "$BOOT" "$ME"
o=$(adm --admin-from 192.168.1.5); check "bootstrap acepta un equipo concreto como administrador (/32 implicito)" grep -q 'ufw allow from 192.168.1.5 to any port 22 proto tcp' <<<"$o"
o=$(adm --admin-from 192.168.1.5/32); check "bootstrap acepta un equipo concreto /32" grep -q 'ufw allow from 192.168.1.5 to any port 22 proto tcp' <<<"$o"
o=$(adm --admin-from 100.101.2.3); check "bootstrap ata la IP de Tailscale del administrador a tailscale0" grep -q 'ufw allow in on tailscale0 from 100.101.2.3 to any port 22 proto tcp' <<<"$o"
check "bootstrap rechaza un equipo publico como administrador (100.128.0.1, 8.8.8.8, 0.0.0.0): la administracion no se abre a Internet" bash -c 'for v in 100.128.0.1 8.8.8.8 0.0.0.0 172.32.0.1 11.0.0.1; do BURY_FORCE_DOCKER_INSTALL=1 bash "$1" --dry-run --user "$2" --allow-from 192.168.1.0/24 --admin-from "$v" >/dev/null 2>&1 && exit 1; done; exit 0' _ "$BOOT" "$ME"
o=$(adm --admin-from 172.16.5.9,10.1.2.3); check "bootstrap acepta equipos privados RFC 1918 (10/8, 172.16/12)" bash -c 'grep -q "from 172.16.5.9 " <<<"$1" && grep -q "from 10.1.2.3 " <<<"$1"' _ "$o"
o=$(adm --admin-from 192.168.1.0/24 --allow-lan-admin); check "--allow-lan-admin es la unica forma de abrir SSH a una red completa" grep -q 'ufw allow from 192.168.1.0/24 to any port 22 proto tcp' <<<"$o"
check "bootstrap: Tailscale solo si se pide" grep -q 'tailscaled' <<<"$out"
out=$(bootdry --allow-from 192.168.1.0/24)
check "bootstrap sin --tailscale no instala Tailscale" bash -c '! grep -q tailscaled <<<"$1"' _ "$out"
check "bootstrap sin --admin-from NO activa ufw" bash -c '! grep -q "ufw --force enable" <<<"$1" && grep -q "sin --admin-from" <<<"$1"' _ "$out"
brej() { bash "$BOOT" --dry-run "$@" >/dev/null 2>&1; [[ $? != 0 ]]; }
check "bootstrap rechaza falta de --allow-from" brej --user "$ME"
check "bootstrap rechaza CIDR invalido" brej --user "$ME" --allow-from '10.0.0.0/33'
check "bootstrap rechaza inyeccion en --allow-from" brej --user "$ME" --allow-from '10.0.0.0/8;id'
check "bootstrap rechaza usuario inexistente" brej --user no_existe_zzz --allow-from 10.0.0.0/8
check "bootstrap rechaza --backup-dir con caracteres raros" brej --user "$ME" --allow-from 10.0.0.0/8 --backup-dir '/srv/a b'
check "bootstrap rechaza argumento desconocido" brej --user "$ME" --allow-from 10.0.0.0/8 --foo
check "bootstrap rechaza lista vacia (--allow-from ',')" brej --user "$ME" --allow-from ','
check "bootstrap rechaza --admin-from vacio ',' (dejaria ufw sin SSH)" brej --user "$ME" --allow-from 10.0.0.0/8 --admin-from ','
out=$(bootdry --allow-from 192.168.1.0/24,100.100.0.0/16,100.101.2.3); check "bootstrap ata TODO origen 100.64.0.0/10 (subred o IP) a tailscale0" grep -q '100.100.0.0/16@tailscale0 100.101.2.3@tailscale0' <<<"$out"
out=$(bootdry --allow-from 100.128.0.0/16,100.63.1.1); check "bootstrap NO ata a tailscale0 lo que esta fuera de 100.64.0.0/10" bash -c '! grep -q tailscale0 <<<"$1"' _ "$out"
check "bootstrap acepta CIDR@interfaz explicito" bash -c 'bash "$1" --dry-run --user "$2" --allow-from 10.0.0.0/8@wg0 >/dev/null 2>&1' _ "$BOOT" "$ME"
check "bootstrap rechaza interfaz invalida" bash -c 'for v in "10.0.0.0/8@" "10.0.0.0/8@a b" "10.0.0.0/8@;id" "10.0.0.0/8@muy_larga_interfaz_0"; do bash "$1" --dry-run --user "$2" --allow-from "$v" >/dev/null 2>&1 && exit 1; done; exit 0' _ "$BOOT" "$ME"
check "bootstrap rechaza --admin-from con interfaz" brej --user "$ME" --allow-from 10.0.0.0/8 --admin-from 10.0.0.0/8@wg0
check "bootstrap rechaza /0 (anula el filtro)" brej --user "$ME" --allow-from 0.0.0.0/0
check "bootstrap rechaza octeto 256 y ceros a la izquierda" bash -c 'for v in 256.1.1.1/24 010.0.0.1; do bash "$1" --dry-run --user "$2" --allow-from "$v" >/dev/null 2>&1 && exit 1; done; exit 0' _ "$BOOT" "$ME"
check "bootstrap rechaza opcion sin valor (--allow-from al final)" brej --user "$ME" --allow-from
check "bootstrap rechaza puerto fuera de rango" brej --user "$ME" --allow-from 10.0.0.0/8 --https-port 70000

# bury-firewall.sh con un iptables simulado (registra los argumentos; -D falla para cortar el bucle de limpieza)
cat >"$T/ipt" <<'STUB'
#!/usr/bin/env bash
echo "$*" >>"$IPT_LOG"
for a in "$@"; do [[ "$a" == -D ]] && exit 1; done
exit 0
STUB
chmod +x "$T/ipt"
printf 'ALLOW_FROM="192.168.1.0/24 100.64.0.0/10@tailscale0"\nHTTPS_PORT=443\n' >"$T/fw.conf"
IPT_LOG="$T/ipt.log" BURY_IPTABLES="$T/ipt" BURY_FW_CONF="$T/fw.conf" bash "$FW" apply >/dev/null 2>&1; rc=$?
check "bury-firewall apply (rc=0)" test "$rc" = 0
check "firewall: cadena nueva enganchada al inicio de DOCKER-USER" grep -qx -- '-I DOCKER-USER 1 -j BURY-ERP-NEW' "$T/ipt.log"
check "firewall: reemplazo atomico (se retira la vieja y se renombra la nueva)" bash -c 'grep -q -- "-D DOCKER-USER -j BURY-ERP$" "$1" && grep -qx -- "-E BURY-ERP-NEW BURY-ERP" "$1"' _ "$T/ipt.log"
check "firewall: el enganche nuevo se inserta ANTES de retirar el viejo" bash -c 'a=$(grep -n -- "-I DOCKER-USER 1 -j BURY-ERP-NEW" "$1" | head -1 | cut -d: -f1); b=$(grep -n -- "-D DOCKER-USER -j BURY-ERP$" "$1" | head -1 | cut -d: -f1); [[ $a -lt $b ]]' _ "$T/ipt.log"
check "firewall: RETURN para cada red y protocolo (2 redes x tcp/udp + final)" test "$(grep -c -- '-j RETURN' "$T/ipt.log")" = 5
check "firewall: DROP del puerto original 443 para el resto (tcp y udp)" test "$(grep -c -- 'ctorigdstport 443 --ctdir ORIGINAL -j DROP' "$T/ipt.log")" = 2
check "firewall: el origen de Tailscale exige entrar por tailscale0 (tcp y udp)" test "$(grep -c -- '-i tailscale0 .*-s 100.64.0.0/10 -j RETURN' "$T/ipt.log")" = 2
# segunda pila: cadena y puerto propios sin tocar la cadena BURY-ERP
printf 'ALLOW_FROM="192.168.1.0/24"
HTTPS_PORT=8443
' >"$T/fw2.conf"
: >"$T/ipt2.log"
IPT_LOG="$T/ipt2.log" BURY_IPTABLES="$T/ipt" BURY_FW_CONF="$T/fw2.conf" BURY_FW_CHAIN=BURY-ERP-PROD bash "$FW" apply >/dev/null 2>&1; rc=$?
check "firewall (2da pila): apply rc=0 con cadena BURY-ERP-PROD" test "$rc" = 0
check "firewall (2da pila): usa solo BURY-ERP-PROD y filtra 8443" bash -c 'grep -qx -- "-I DOCKER-USER 1 -j BURY-ERP-PROD-NEW" "$1" && ! grep -q -- "-j BURY-ERP$" "$1" && grep -q -- "ctorigdstport 8443 --ctdir ORIGINAL -j DROP" "$1"' _ "$T/ipt2.log"
check "firewall: la LAN no lleva restriccion de interfaz" bash -c '! grep -- "-s 192.168.1.0/24" "$1" | grep -q -- "-i "' _ "$T/ipt.log"
check "firewall: los DROP van DESPUES de los RETURN" bash -c 'a=$(grep -n -- "-s 100.64.0.0/10 -j RETURN" "$1" | tail -1 | cut -d: -f1); b=$(grep -n -- "-j DROP" "$1" | head -1 | cut -d: -f1); [[ $a -lt $b ]]' _ "$T/ipt.log"
printf 'ALLOW_FROM=""\n' >"$T/fw-empty.conf"
check "firewall: ALLOW_FROM vacio no aplica nada" bash -c '! IPT_LOG=/dev/null BURY_IPTABLES="$1" BURY_FW_CONF="$2" bash "$3" apply >/dev/null 2>&1' _ "$T/ipt" "$T/fw-empty.conf" "$FW"
printf 'ALLOW_FROM="10.0.0.0/8; id"\n' >"$T/fw-bad.conf"
check "firewall: valor invalido en ALLOW_FROM se rechaza" bash -c '! IPT_LOG=/dev/null BURY_IPTABLES="$1" BURY_FW_CONF="$2" bash "$3" print >/dev/null 2>&1' _ "$T/ipt" "$T/fw-bad.conf" "$FW"
printf 'ALLOW_FROM="10.0.0.0/8"\nHTTPS_PORT=99999\n' >"$T/fw-port.conf"
check "firewall: /0 y octetos invalidos se rechazan" bash -c 'for v in 0.0.0.0/0 10.0.0.256 010.1.1.1; do printf "ALLOW_FROM=\"%s\"\n" "$v" >"$1/fw-x.conf"; BURY_FW_CONF="$1/fw-x.conf" bash "$2" print >/dev/null 2>&1 && exit 1; done; exit 0' _ "$T" "$FW"
check "firewall: interfaz invalida se rechaza" bash -c 'for v in "10.0.0.0/8@" "10.0.0.0/8@a;b" "10.0.0.0/8@interfaz_demasiado_larga"; do printf "ALLOW_FROM=\"%s\"
" "$v" >"$1/fw-x.conf"; BURY_FW_CONF="$1/fw-x.conf" bash "$2" print >/dev/null 2>&1 && exit 1; done; exit 0' _ "$T" "$FW"
check "firewall: puerto fuera de rango se rechaza" bash -c '! BURY_FW_CONF="$1" bash "$2" print >/dev/null 2>&1' _ "$T/fw-port.conf" "$FW"
: >"$T/ipt.log"
IPT_LOG="$T/ipt.log" BURY_IPTABLES="$T/ipt" BURY_FW_CONF="$T/fw.conf" bash "$FW" print >"$T/print.out" 2>&1
check "firewall print no ejecuta iptables" test ! -s "$T/ipt.log"

# --- P-02 / P6: fecha real de V2 desde el instalador --------------------------------------------------------------------
bash "$INSTALL" --env-only --env-file "$T/v1.env" --admin-email a@example.com >/dev/null 2>&1
check "sin --fiscal-v2-desde, FISCAL_CRITERIO_V2_DESDE queda vacio (V1)" test -z "$(val "$T/v1.env" FISCAL_CRITERIO_V2_DESDE)"
bash "$INSTALL" --env-only --env-file "$T/v2.env" --admin-email a@example.com --fiscal-v2-desde 2026-12-01T03:00:00Z >/dev/null 2>&1; rc=$?
check "--fiscal-v2-desde valido se escribe en el .env" test "$rc" = 0 -a "$(val "$T/v2.env" FISCAL_CRITERIO_V2_DESDE)" = 2026-12-01T03:00:00Z
for bad_v in 2026-02-31T03:00:00Z 2026-12-01T03:00 2025-12-01T03:00:00Z 2026-12-01T03:00:00z manana; do
  check "rechaza --fiscal-v2-desde '$bad_v'" rej --admin-email a@example.com --fiscal-v2-desde "$bad_v"
done

# --- proteccion de datos: un .env nuevo no se genera sobre un proyecto Compose que ya tiene volumenes ---------------------
mkdir -p "$T/fakebin"
cat >"$T/fakebin/docker" <<'FAKE'
#!/usr/bin/env bash
case "$1 $2" in
  "volume ls") [[ -n "${FAKE_VOLUMES:-}" ]] && echo "$FAKE_VOLUMES"; exit 0 ;;
  *) exit 0 ;;
esac
FAKE
chmod +x "$T/fakebin/docker"
PATH="$T/fakebin:$PATH" FAKE_VOLUMES=theburyproject_db_data bash "$INSTALL" --no-deploy --yes --env-file "$T/g.env" --project theburyproject --admin-email a@example.com >"$T/g.out" 2>&1; rc=$?
check "proyecto con volumenes y sin .env: se rechaza y no crea .env" test "$rc" != 0 -a ! -e "$T/g.env"
check "el rechazo explica como usar otro proyecto" grep -q -- '--project' "$T/g.out"
PATH="$T/fakebin:$PATH" FAKE_VOLUMES= bash "$INSTALL" --no-deploy --yes --env-file "$T/h.env" --project tbp-prod --admin-email a@example.com --backup-dir "$T/bk" >"$T/h.out" 2>&1; rc=$?
check "proyecto sin volumenes: genera el .env" test -s "$T/h.env"
before=$(cksum <"$T/h.env")
PATH="$T/fakebin:$PATH" bash "$INSTALL" --no-deploy --yes --env-file "$T/h.env" --project tbp-prod --domain otro.nombre >"$T/h2.out" 2>&1; rc=$?
check ".env existente y --domain distinto: el .env no cambia (ERP_DOMAIN incluido)" test "$rc" = 0 -a "$(cksum <"$T/h.env")" = "$before"
check ".env existente y --domain distinto: avisa que no se aplica" grep -q 'domain otro.nombre no se aplica' "$T/h2.out"
FAKE_IP_OUT="1.1.1.1 dev eth0 src 192.0.2.99" PATH="$T/fakebin:$PATH" bash "$INSTALL" --no-deploy --yes --env-file "$T/h.env" --project tbp-prod >/dev/null 2>&1; rc=$?
check ".env existente y otra IP detectada: el .env no cambia" test "$rc" = 0 -a "$(cksum <"$T/h.env")" = "$before"

# --- identidad efectiva de la imagen (defecto 2026-11-23: `dc up -d caddy` recreaba app/migrate con theburyproject/erp:local) -----
# 1) contrato estatico: ERP_IMAGE se exporta en install.sh ANTES de deploy.sh y Caddy se levanta sin recrear dependencias
ln_exp=$(grep -n '^export ERP_IMAGE="\$IMAGE"' "$INSTALL" | head -1 | cut -d: -f1)
ln_dep=$(grep -n '^bash "\$DP_SCRIPT_DIR/deploy.sh"' "$INSTALL" | head -1 | cut -d: -f1)
ln_cad=$(grep -n '^start_caddy$' "$INSTALL" | head -1 | cut -d: -f1)
ln_ver=$(grep -n '^verify_image_identity$' "$INSTALL" | head -1 | cut -d: -f1)
check "install.sh exporta ERP_IMAGE antes de deploy.sh" test -n "$ln_exp" -a -n "$ln_dep" -a "${ln_exp:-999}" -lt "${ln_dep:-0}"
check "install.sh verifica la identidad de imagen despues de levantar Caddy" test -n "$ln_ver" -a "${ln_cad:-999}" -lt "${ln_ver:-0}"
# 2) comportamiento: se extraen las funciones reales y se ejecutan con un docker/dc simulados
extract_fn() { sed -n "/^$1() {/,/^}/p" "$INSTALL"; }
{ echo 'log() { shift; echo "$*"; }; die() { shift; echo "DIE: $*" >&2; exit 1; }; EX_IMAGE=7; DP_PROJECT=t; IMAGE=theburyproject/erp:rel'
  echo 'dc() { echo "dc $*" >>"$DC_LOG"; if [[ "$1 $2 $3" == "ps -a -q" ]]; then echo "cid-$4"; fi; }'
  extract_fn start_caddy; extract_fn verify_image_identity; } >"$T/fns.sh"
cat >"$T/fakebin/docker" <<'FAKE'
#!/usr/bin/env bash
# docker image inspect <tag> -> id de la release; docker inspect <cid> -> id efectivo segun FAKE_ID_<servicio>
case "$1 $2" in
  "image inspect") echo "sha256:${FAKE_REL_ID:-aaaaaaaaaaaaaaaaaaaaaaaa}"; exit 0 ;;
  "volume ls") exit 0 ;;
esac
if [[ "$1" == inspect ]]; then
  cid=${@: -1}; svc=${cid#cid-}
  v="FAKE_ID_${svc}"; [[ -n "${!v:-}" ]] && echo "sha256:${!v}"; exit 0
fi
exit 0
FAKE
run_fns() { ( export DC_LOG="$T/dc.log"; : >"$DC_LOG"; PATH="$T/fakebin:$PATH"; source "$T/fns.sh"; "$@" ) 2>&1; }
FAKE_REL_ID=aaaaaaaaaaaaaaaaaaaaaaaa FAKE_ID_app=aaaaaaaaaaaaaaaaaaaaaaaa FAKE_ID_migrate=aaaaaaaaaaaaaaaaaaaaaaaa run_fns verify_image_identity >"$T/vi.out"; rc=$?
check "verify_image_identity: app y migrate con la imagen desplegada -> OK" test "$rc" = 0
FAKE_REL_ID=aaaaaaaaaaaaaaaaaaaaaaaa FAKE_ID_app=bbbbbbbbbbbbbbbbbbbbbbbb FAKE_ID_migrate=aaaaaaaaaaaaaaaaaaaaaaaa run_fns verify_image_identity >"$T/vi.out"; rc=$?
check "verify_image_identity: app con otra imagen (erp:local) -> falla" test "$rc" != 0
check "verify_image_identity: el mensaje nombra el servicio que difiere" grep -q 'FAIL app NO usa' "$T/vi.out"
FAKE_REL_ID=aaaaaaaaaaaaaaaaaaaaaaaa FAKE_ID_app=aaaaaaaaaaaaaaaaaaaaaaaa FAKE_ID_migrate=cccccccccccccccccccccccc run_fns verify_image_identity >"$T/vi.out"; rc=$?
check "verify_image_identity: migrate con otra imagen -> falla" test "$rc" != 0
check "verify_image_identity: el mensaje nombra migrate" grep -q 'FAIL migrate NO usa' "$T/vi.out"
FAKE_REL_ID=aaaaaaaaaaaaaaaaaaaaaaaa FAKE_ID_app=aaaaaaaaaaaaaaaaaaaaaaaa run_fns verify_image_identity >"$T/vi.out"; rc=$?
check "verify_image_identity: contenedor ausente -> falla (no se da por bueno)" test "$rc" != 0

# --- H-22: un Caddyfile nuevo (git pull) se aplica al actualizar -----------------------------------------------------------------
# caddy simulado: $CADDY_STATE guarda el sha256 del Caddyfile que ve el contenedor (vacio = no hay contenedor). `up` lo actualiza al crear
# o con --force-recreate, como Docker (FAKE_RECREATE_BROKEN=1 simula un contenedor que sigue con el archivo viejo).
mkdir -p "$T/crepo"; printf 'caddyfile nuevo\n' >"$T/crepo/Caddyfile"
NEW_SHA=$(sha256sum "$T/crepo/Caddyfile" | awk '{print $1}')
{ echo 'log() { shift; echo "$*"; }; die() { shift; echo "DIE: $*" >&2; exit 1; }; sleep() { :; }; EX_PREREQ=10; DP_PROJECT=t; REPO_DIR="$CREPO"'
  cat <<'STUB'
dc() {
  echo "dc $*" >>"$DC_LOG"
  case "$1" in
    exec) [[ -s "$CADDY_STATE" ]] || return 1; echo "$(cat "$CADDY_STATE")  /etc/caddy/Caddyfile" ;;
    up) if [[ "${FAKE_RECREATE_BROKEN:-0}" != 1 && ( " $* " == *" --force-recreate "* || ! -s "$CADDY_STATE" ) ]]; then
          sha256sum "$REPO_DIR/Caddyfile" | awk '{print $1}' >"$CADDY_STATE"; fi ;;
  esac
}
STUB
  extract_fn caddyfile_sha_in_container; extract_fn start_caddy; } >"$T/caddy-fns.sh"
caddy_run() { ( export DC_LOG="$T/cdc.log" CADDY_STATE="$T/caddy.state" CREPO="$T/crepo"; : >"$DC_LOG"; source "$T/caddy-fns.sh"; start_caddy ) >"$T/caddy.out" 2>&1; }
ups() { grep '^dc up' "$T/cdc.log"; }
printf '%s\n' "$NEW_SHA" >"$T/caddy.state"; caddy_run; rc=$?
check "Caddyfile sin cambios: no recrea caddy (up -d --no-deps caddy)" test "$rc" = 0 -a "$(ups)" = "dc up -d --no-deps caddy"
printf '%064d\n' 0 >"$T/caddy.state"; caddy_run; rc=$?
check "Caddyfile cambiado (git pull): recrea solo caddy (--no-deps --force-recreate)" test "$rc" = 0 -a "$(ups)" = "dc up -d --no-deps --force-recreate caddy"
check "Caddyfile cambiado: lo informa" grep -q 'el Caddyfile cambio' "$T/caddy.out"
check "Caddyfile cambiado: el contenedor queda con el Caddyfile del clon" test "$(cat "$T/caddy.state")" = "$NEW_SHA"
: >"$T/caddy.state"; caddy_run; rc=$?
check "sin contenedor de caddy (instalacion nueva): lo crea con --no-deps" test "$rc" = 0 -a "$(ups)" = "dc up -d --no-deps --force-recreate caddy"
printf '%064d\n' 0 >"$T/caddy.state"; FAKE_RECREATE_BROKEN=1 caddy_run; rc=$?
check "caddy sigue con el Caddyfile viejo despues de recrear: falla (no se da por bueno)" test "$rc" != 0
check "ese fallo lo explica" grep -q 'no esta usando el Caddyfile actual' "$T/caddy.out"

check "test-verificar-servidor.sh: validacion de puertos publicados y de la cadena de firewall (21 casos)" bash "$HERE/test-verificar-servidor.sh" >/dev/null 2>&1
check "test-deploy-respaldo-previo.sh: el respaldo previo a migrar falla cerrado (H-21)" bash "$HERE/../deploy/test-deploy-respaldo-previo.sh" >/dev/null 2>&1

# --- H-08 / H-09: transporte y escaneo de imagenes, sin docker (argumentos, manifiesto e integridad; la carga real: test-imagen.sh) -------
EXP="$HERE/imagen-exportar.sh"; LOADI="$HERE/imagen-cargar.sh"; SCAN="$HERE/escanear-imagen.sh"
for s in "$EXP" "$LOADI" "$SCAN" "$HERE/test-imagen.sh"; do check "bash -n $(basename "$s")" bash -n "$s"; done
# --con-dependencias exporta exactamente las imagenes fijadas por digest de docker-compose.yml (el overlay del disco externo no agrega)
sed -n '/^deps_from_compose() {/,/^}/p' "$EXP" >"$T/deps.sh"
deps=$(source "$T/deps.sh"; deps_from_compose "$HERE/../../docker-compose.yml" "$HERE/../../docker-compose.offsite-disk.yml" | sort)
want=$(grep -E '^[[:space:]]*image:[[:space:]]*[^[:space:]]+@sha256:[0-9a-f]{64}' "$HERE/../../docker-compose.yml" | awk '{print $2}' | sort -u)
check "--con-dependencias: todas las imagenes fijadas de Compose, sin repetir" test -n "$want" -a "$deps" = "$want"
check "--con-dependencias: incluye SQL Server, Caddy, alpine y rclone" bash -c 'for n in mssql/server caddy: alpine: rclone/rclone; do grep -q "$n" <<<"$1" || exit 1; done' _ "$deps"
# archive_identity: un archivo exportado solo sirve si trae la config y todas las capas de su manifest.json (docker save puede salir 0 sin ellas)
sed -n '/^archive_identity() {/,/^}/p' "$EXP" >"$T/arch.sh"
C1=$(printf 'c%.0s' {1..64}); L1=$(printf 'd%.0s' {1..64}); I1=$(printf 'e%.0s' {1..64})
mkoci() { # mkoci DIR [sin-capa|solo-manifiesto] -> DIR.tar.gz con layout OCI sintetico
  local d=$1; rm -rf "$d"; mkdir -p "$d/blobs/sha256"
  printf '[{"Config":"blobs/sha256/%s","RepoTags":["a/b:c"],"Layers":["blobs/sha256/%s"]}]' "$C1" "$L1" >"$d/manifest.json"
  printf '{"schemaVersion":2,"manifests":[{"digest":"sha256:%s"}]}' "$I1" >"$d/index.json"
  [[ "${2:-}" == solo-manifiesto ]] || echo cfg >"$d/blobs/sha256/$C1"
  [[ -n "${2:-}" ]] || echo capa >"$d/blobs/sha256/$L1"
  echo manifiesto >"$d/blobs/sha256/$I1"
  tar -C "$d" -czf "$d.tar.gz" manifest.json index.json blobs   # sin ./ al principio, como docker save
}
arch_id() { ( source "$T/arch.sh"; archive_identity "$1" ) 2>"$T/arch.err"; }
mkoci "$T/oci-ok"; out=$(arch_id "$T/oci-ok.tar.gz"); rc=$?
check "exportar: archivo completo -> identidades config y oci" test "$rc" = 0 -a "$out" = "sha256:$C1 sha256:$I1"
mkoci "$T/oci-sin-capa" sin-capa; arch_id "$T/oci-sin-capa.tar.gz" >/dev/null; rc=$?
check "exportar: falta una capa -> se rechaza" bash -c '[[ $1 != 0 ]] && grep -q "faltan 1 de 2" "$2"' _ "$rc" "$T/arch.err"
mkoci "$T/oci-solo" solo-manifiesto; arch_id "$T/oci-solo.tar.gz" >/dev/null; rc=$?
check "exportar: solo el manifiesto (como SQL Server en Docker Desktop) -> se rechaza" bash -c '[[ $1 != 0 ]] && grep -q "faltan 2 de 2" "$2"' _ "$rc" "$T/arch.err"
head -c 512 /dev/urandom >"$T/basura.tar.gz"; arch_id "$T/basura.tar.gz" >/dev/null
check "exportar: un archivo que no es tar.gz -> se rechaza" test $? != 0
xrej() { bash "$EXP" "$@" >/dev/null 2>&1; [[ $? == 1 ]]; }
check "exportar: sin argumentos -> rc 1" xrej
check "exportar: --image sin valor -> rc 1" xrej --image
check "exportar: imagen por digest -> rc 1" xrej --image "alpine@sha256:$(printf '%064d' 0)" --out "$T/x1"
check "exportar: sin --out -> rc 1" xrej --image a/b:c
check "exportar: --compose-file sin --con-dependencias -> rc 1" xrej --image a/b:c --out "$T/x1" --compose-file "$HERE/../../docker-compose.yml"
check "exportar: argumento desconocido -> rc 1" xrej --image a/b:c --out "$T/x1" --foo
check "exportar: ningun rechazo creo el directorio de salida" test ! -e "$T/x1"
# imagen-cargar.sh verifica TODO antes de llamar a docker: con un docker que solo registra llamadas, un paquete alterado no lo invoca nunca
mkdir -p "$T/logbin" "$T/pk"
printf '#!/usr/bin/env bash\necho "docker $*" >>"$DOCKER_LOG"\nexit 1\n' >"$T/logbin/docker"; chmod +x "$T/logbin/docker"
head -c 4096 /dev/urandom >"$T/pk/a_b_c.tar.gz"
sum=$(sha256sum "$T/pk/a_b_c.tar.gz" | awk '{print $1}'); printf '%s  %s\n' "$sum" a_b_c.tar.gz >"$T/pk/a_b_c.tar.gz.sha256"
Z="sha256:$(printf '%064d' 0)"
printf '# prueba\nerp a/b:c %s %s - linux/amd64 a_b_c.tar.gz %s\n' "$Z" "$Z" "$sum" >"$T/pk/manifiesto.txt"
cargar() { ( export DOCKER_LOG="$T/docker.log"; : >"$DOCKER_LOG"; PATH="$T/logbin:$PATH"; bash "$LOADI" --dir "$1" ) >"$T/cargar.out" 2>&1; }
cargar "$T/pk"; rc=$?
check "cargar: paquete integro con docker caido -> rc 10, sin docker load" bash -c '[[ $1 == 10 ]] && ! grep -q "docker load" "$2"' _ "$rc" "$T/docker.log"
cp -r "$T/pk" "$T/pk-alt"; printf 'X' | dd of="$T/pk-alt/a_b_c.tar.gz" bs=1 seek=100 conv=notrunc 2>/dev/null
[[ "$(sha256sum "$T/pk-alt/a_b_c.tar.gz" | awk '{print $1}')" != "$sum" ]] || printf 'Y' | dd of="$T/pk-alt/a_b_c.tar.gz" bs=1 seek=100 conv=notrunc 2>/dev/null
cargar "$T/pk-alt"; rc=$?
check "cargar: un byte alterado -> rc 2 sin llamar a docker" test "$rc" = 2 -a ! -s "$T/docker.log"
check "cargar: el mensaje dice que no se cargo nada" grep -q 'no se cargo ninguna imagen' "$T/cargar.out"
cp -r "$T/pk" "$T/pk-side"; rm -f "$T/pk-side/a_b_c.tar.gz.sha256"; cargar "$T/pk-side"; rc=$?
check "cargar: falta el .sha256 -> rc 2 sin llamar a docker" test "$rc" = 2 -a ! -s "$T/docker.log"
cp -r "$T/pk" "$T/pk-nomani"; rm -f "$T/pk-nomani/manifiesto.txt"; cargar "$T/pk-nomani"; rc=$?
check "cargar: sin manifiesto (exportacion incompleta) -> rc 2" test "$rc" = 2 -a ! -s "$T/docker.log"
cp -r "$T/pk" "$T/pk-dos"; grep '^erp' "$T/pk/manifiesto.txt" >>"$T/pk-dos/manifiesto.txt"; cargar "$T/pk-dos"; rc=$?
check "cargar: manifiesto con dos imagenes del ERP o archivo repetido -> rc 2" test "$rc" = 2 -a ! -s "$T/docker.log"
cp -r "$T/pk" "$T/pk-ruta"; sed -i 's# a_b_c.tar.gz # ../a_b_c.tar.gz #' "$T/pk-ruta/manifiesto.txt"; cargar "$T/pk-ruta"; rc=$?
check "cargar: archivo con ruta en el manifiesto -> rc 2" test "$rc" = 2 -a ! -s "$T/docker.log"
bash "$LOADI" >/dev/null 2>&1; check "cargar: sin --dir -> rc 1" test $? = 1
# escanear-imagen.sh con un docker simulado: argumentos de Trivy (los del CI) y traduccion de codigos
mkdir -p "$T/scanbin"
cat >"$T/scanbin/docker" <<'FAKE'
#!/usr/bin/env bash
echo "docker $*" >>"$DOCKER_LOG"
case "$1" in
  info) exit 0 ;;
  image) [[ "$2" == inspect && "${FAKE_NO_IMAGE:-0}" != 1 ]] && exit 0; exit 1 ;;
  run) if [[ " $* " == *" --ignore-unfixed "* ]]; then exit "${FAKE_GATE_RC:-0}"; else exit "${FAKE_REPORT_RC:-0}"; fi ;;
esac
exit 0
FAKE
chmod +x "$T/scanbin/docker"
scan() { ( export DOCKER_LOG="$T/scan.log"; : >"$DOCKER_LOG"; PATH="$T/scanbin:$PATH"; unset DOCKER_HOST; bash "$SCAN" "$@" ) >"$T/scan.out" 2>&1; }
scan; check "escanear: sin --image -> rc 2" test $? = 2
scan --image 'x;id'; check "escanear: imagen invalida -> rc 2" test $? = 2
scan --image a/b:c --foo; check "escanear: argumento desconocido -> rc 2" test $? = 2
bash "$SCAN" --help >/dev/null 2>&1; check "escanear: --help -> rc 0" test $? = 0
FAKE_NO_IMAGE=1 scan --image a/b:c; check "escanear: imagen inexistente -> rc 3 (no se escanea un registro)" test $? = 3
scan --image theburyproject/erp:t1; rc=$?
check "escanear: sin hallazgos -> rc 0" test "$rc" = 0
check "escanear: Trivy 0.70.0 fijado por digest" grep -qE '^docker run .* aquasec/trivy:0\.70\.0@sha256:[0-9a-f]{64} image ' "$T/scan.log"
check "escanear: socket de Docker en solo lectura y volumen de cache" grep -qF -- '-v /var/run/docker.sock:/var/run/docker.sock:ro -v bury-trivy-cache:/root/.cache/trivy' "$T/scan.log"
check "escanear: compuerta del CI (--pkg-types library, CRITICAL, --ignore-unfixed)" grep -qE -- '--pkg-types library --severity CRITICAL --ignore-unfixed --exit-code [0-9]+ theburyproject/erp:t1$' "$T/scan.log"
check "escanear: reporte Critical/High que no bloquea" grep -qE -- '--severity CRITICAL,HIGH --exit-code 0 theburyproject/erp:t1$' "$T/scan.log"
check "escanear: sin --vuln-type (eliminado en Trivy 0.70)" bash -c '! grep -q -- --vuln-type "$1"' _ "$T/scan.log"
FAKE_GATE_RC=9 scan --image theburyproject/erp:t1; check "escanear: hallazgos bloqueantes -> rc 1" test $? = 1
FAKE_GATE_RC=1 scan --image theburyproject/erp:t1; check "escanear: un error de Trivy no pasa por hallazgo ni por OK -> rc 3" test $? = 3
FAKE_REPORT_RC=1 scan --image theburyproject/erp:t1; check "escanear: error en el reporte -> rc 3" test $? = 3
scan --image theburyproject/erp:t1 --solo-compuerta; check "escanear: --solo-compuerta corre solo la compuerta" test "$(grep -c '^docker run' "$T/scan.log")" = 1

echo
echo "install tests: $PASS PASS, $FAIL FAIL"
(( FAIL == 0 ))
