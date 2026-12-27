#!/usr/bin/env bash
# Pruebas de scripts/install/actualizar.sh, sin Docker, sin red y sin root: un repositorio «origin» y un clon en un directorio temporal, con
# docker, curl y los scripts que actualizar.sh llama (install, backup, restore-test, rollback, escaneo y verificador) reemplazados por
# simulaciones que anotan cada llamada.
#   bash scripts/install/test-actualizar.sh        (exit 0 = todo OK)
set -uo pipefail
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REAL="$HERE/actualizar.sh"
T=$(mktemp -d); trap 'exec 8>&- 2>/dev/null; rm -rf "$T"' EXIT
PASS=0 FAIL=0
ok()  { PASS=$((PASS+1)); echo "PASS $1"; }
bad() { FAIL=$((FAIL+1)); echo "FAIL $1"; }
check() { local name=$1; shift; if "$@"; then ok "$name"; else bad "$name"; fi; }
has()   { grep -qF -- "$2" "$1"; }
hasnt() { ! grep -qF -- "$2" "$1"; }

check "bash -n actualizar.sh" bash -n "$REAL"
check "bash -n test-actualizar.sh" bash -n "${BASH_SOURCE[0]}"

G=(git -c user.name=prueba -c user.email=prueba@example.invalid -c commit.gpgsign=false -c init.defaultBranch=main -c advice.detachedHead=false)

# ---------------------------------------------------------------------------------------------------------------- simulaciones
mkdir -p "$T/bin"
# docker inspect responde la salud del contenedor: una linea de $FAKE_HEALTH por consulta (sin archivo o ya vacio, «healthy»).
cat >"$T/bin/docker" <<'EOF'
#!/usr/bin/env bash
if [[ "$1" == build ]]; then cat >/dev/null; echo "docker $*" >>"$FAKE_LOG"; exit "${FAKE_BUILD_RC:-0}"; fi
echo "docker $*" >>"$FAKE_LOG"
[[ "$1" == images && -r "${FAKE_IMAGES:-}" ]] && cat "$FAKE_IMAGES"
if [[ "$1" == inspect ]]; then
  st=healthy
  if [[ -s "${FAKE_HEALTH:-}" ]]; then st=$(head -n1 "$FAKE_HEALTH"); sed -i 1d "$FAKE_HEALTH"; fi
  echo "$st"
fi
EOF
# curl imita -w '\n%{http_code} %header{x-ratelimit-reset}': el cuerpo y, en la ultima linea, el codigo HTTP ($FAKE_HTTP, 200 por
# defecto) y la hora en que GitHub renueva el limite ($FAKE_RESET, en segundos desde 1970; vacio si no la manda).
cat >"$T/bin/curl" <<'EOF'
#!/usr/bin/env bash
echo "curl ${*: -1}" >>"$FAKE_LOG"
[[ "${FAKE_CURL_RC:-0}" == 0 ]] || exit "$FAKE_CURL_RC"
if [[ "${FAKE_HTTP:-200}" == 200 ]]; then cat "$FAKE_CI_JSON"; else echo '{"message":"API rate limit exceeded"}'; fi
printf '\n%s %s' "${FAKE_HTTP:-200}" "${FAKE_RESET:-}"
EOF
chmod +x "$T/bin/docker" "$T/bin/curl"
export PATH="$T/bin:$PATH" FAKE_LOG="$T/llamadas.log" FAKE_HEALTH="$T/salud" FAKE_IMAGES="$T/imagenes" BURY_ACT_ESPERA_SEG=0

# Simulaciones de los scripts del clon. install.sh imita a deploy.sh: escribe current-image solo si FAKE_INSTALL_WRITES=1.
mkdir -p "$T/fakes/scripts/install" "$T/fakes/scripts/backup" "$T/fakes/scripts/deploy"
fake() {
  cat >"$T/fakes/$1" <<EOF
#!/usr/bin/env bash
echo "$1 \$*" >>"\$FAKE_LOG"
$2
exit "\${$3:-0}"
EOF
}
fake scripts/install/verificar-servidor.sh '' FAKE_VERIF_RC
fake scripts/install/escanear-imagen.sh '' FAKE_SCAN_RC
fake scripts/backup/backup.sh 'echo "  proyecto=$COMPOSE_PROJECT_NAME env=$COMPOSE_ENV_FILES" >>"$FAKE_LOG"' FAKE_BACKUP_RC
fake scripts/backup/restore-test.sh '' FAKE_RESTORE_RC
fake scripts/deploy/rollback.sh '' FAKE_ROLLBACK_RC
fake scripts/install/install.sh 'img=""; while (( $# )); do [[ "$1" == --image ]] && img=$2; shift; done
d="$(cd "$(dirname "$0")/../.." && pwd)/.deploy-state/theburyproject"
[[ "${FAKE_INSTALL_WRITES:-1}" == 1 ]] && echo "$img" >"$d/current-image"' FAKE_INSTALL_RC

# ---------------------------------------------------------------------------------------------------------------- repositorio origin
# C1 = instalada; C2 = nueva sin migraciones (y con otro actualizar.sh: el que corre no debe cambiar a mitad de camino);
# C3 = nueva con una migracion y un cambio en el firewall.
W="$T/trabajo"; "${G[@]}" init -q "$W"
cp -r "$T/fakes/scripts" "$W/"
cp "$REAL" "$W/scripts/install/actualizar.sh"
printf '/.deploy-state/\n.env\n' >"$W/.gitignore"
echo uno >"$W/LEEME"
"${G[@]}" -C "$W" add . && "${G[@]}" -C "$W" commit -qm "version instalada"
C1=$(git -C "$W" rev-parse HEAD)
echo dos >"$W/LEEME"
printf '#!/usr/bin/env bash\necho ESTE-ES-EL-SCRIPT-NUEVO\nexit 99\n' >"$W/scripts/install/actualizar.sh"
echo "# bootstrap con otro mensaje" >"$W/scripts/install/server-linux-bootstrap.sh"   # cambia el bootstrap, no el firewall
"${G[@]}" -C "$W" add . && "${G[@]}" -C "$W" commit -qm "pantalla nueva"
C2=$(git -C "$W" rev-parse HEAD)
mkdir -p "$W/Migrations"; echo "// migracion" >"$W/Migrations/20261227000000_Columna.cs"; echo "// diseno" >"$W/Migrations/20261227000000_Columna.Designer.cs"
echo "# firewall" >"$W/scripts/install/bury-firewall.sh"
"${G[@]}" -C "$W" add . && "${G[@]}" -C "$W" commit -qm "columna nueva"
C3=$(git -C "$W" rev-parse HEAD)
O="$T/origin.git"; git clone -q --bare "$W" "$O"
git -C "$O" tag c2 "$C2"; git -C "$O" tag c3 "$C3"   # para que todo clon tenga los tres commits

ci_json() {   # ci_json ESTADO: verde | pendiente | rojo | faltan
  python3 -I - "$1" >"$T/ci.json" <<'EOF'
import json, sys
modo = sys.argv[1]
nombres = ["build-test", "docker-build", "compose-validate", "secret-scan", "test", "frontend-css"]
if modo == "faltan": nombres.remove("test")
runs = [{"name": n, "status": "completed", "conclusion": "success"} for n in nombres]
if modo == "pendiente": runs[0].update(status="in_progress", conclusion=None)
if modo == "rojo": runs[1]["conclusion"] = "failure"
print(json.dumps({"total_count": len(runs), "check_runs": runs}))
EOF
}
export FAKE_CI_JSON="$T/ci.json" BURY_ACT_GITHUB_REPO=duenio/repo

# preparar DESTINO: clon nuevo en main = C1 con C1 instalada; origin/main pasa a DESTINO.
C="$T/clon"
preparar() {
  rm -rf "$C"
  git -C "$O" update-ref refs/heads/main "$C1"
  git clone -q "$O" "$C"
  mkdir -p "$C/.deploy-state/theburyproject"
  echo "theburyproject/erp:20261226-${C1:0:8}" >"$C/.deploy-state/theburyproject/current-image"
  : >"$C/.env"
  git -C "$O" update-ref refs/heads/main "$1"
  : >"$FAKE_LOG"; : >"$FAKE_HEALTH"; : >"$FAKE_IMAGES"
  export BURY_ACT_FIREWALL="$T/sin-firewall-instalado"
  unset FAKE_HTTP FAKE_RESET FAKE_BUILD_RC FAKE_SCAN_RC FAKE_BACKUP_RC FAKE_RESTORE_RC FAKE_INSTALL_RC FAKE_INSTALL_WRITES FAKE_ROLLBACK_RC FAKE_VERIF_RC FAKE_CURL_RC
  ci_json verde
}
OUT="$T/salida.log"
correr() {   # correr ENTRADA [opciones...]: deja el codigo en RC y la salida en $OUT
  local entrada=$1; shift
  printf '%s' "$entrada" | bash "$C/scripts/install/actualizar.sh" "$@" >"$OUT" 2>&1; RC=$?
}
head_de() { git -C "$C" rev-parse HEAD; }
rama_de() { git -C "$C" symbolic-ref -q --short HEAD || echo detached; }
TAG2="theburyproject/erp:$(date -u +%Y%m%d)-$(git -C "$O" rev-parse --short "$C2")"

# ---------------------------------------------------------------------------------------------------------------- al dia
preparar "$C1"; correr ""
check "al dia: sale 0" test "$RC" = 0
check "al dia: lo dice" has "$OUT" "YA ESTA EN LA ULTIMA VERSION"
check "al dia: verifica la instalacion con el proyecto y el .env" has "$FAKE_LOG" "scripts/install/verificar-servidor.sh --project theburyproject --env-file $C/.env"
check "al dia: no consulta el CI, no compila ni instala" bash -c '! grep -qE "^(curl|docker|scripts/install/install.sh)" "$1"' _ "$FAKE_LOG"

preparar "$C1"; export FAKE_VERIF_RC=1; correr ""
check "al dia con FAIL en el verificador: sale 7" test "$RC" = 7

preparar "$C1"; correr "" --revisar
check "--revisar al dia: sale 0 sin verificar" bash -c '[[ $1 == 0 ]] && ! grep -q verificar-servidor "$2"' _ "$RC" "$FAKE_LOG"

# ---------------------------------------------------------------------------------------------------------------- --revisar con version nueva
preparar "$C2"; correr "" --revisar
check "--revisar con version nueva: sale 3" test "$RC" = 3
check "--revisar: consulta el CI del commit nuevo" has "$FAKE_LOG" "curl https://api.github.com/repos/duenio/repo/commits/$C2/check-runs?per_page=100"
check "--revisar: muestra el commit nuevo" has "$OUT" "pantalla nueva"
check "--revisar: sin migraciones no avisa de la base" hasnt "$OUT" "CAMBIA LA BASE"
check "--revisar: un cambio del bootstrap que no toca el firewall no pide repetirlo" hasnt "$OUT" "repetir el bootstrap"
check "--revisar: no pregunta, no compila ni instala" bash -c '! grep -qF "¿Actualizar" "$1" && ! grep -qE "^(docker|scripts/install/install.sh|scripts/backup)" "$2"' _ "$OUT" "$FAKE_LOG"

preparar "$C3"; correr "" --revisar
check "--revisar con migracion: avisa que cambia la base" has "$OUT" "CAMBIA LA BASE (1 archivo(s)"
check "--revisar con migracion: lista la migracion y omite el Designer" bash -c 'grep -qF "Migrations/20261227000000_Columna.cs" "$1" && ! grep -qF "Columna.Designer.cs" "$1"' _ "$OUT"
check "--revisar sin firewall instalado: no pide repetir el bootstrap" hasnt "$OUT" "repetir el bootstrap"
preparar "$C3"; echo "# firewall viejo" >"$T/fw"; export BURY_ACT_FIREWALL="$T/fw"; correr "" --revisar
check "--revisar con el firewall instalado distinto del nuevo: pide repetir el bootstrap" has "$OUT" "repetir el bootstrap"
preparar "$C3"; git -C "$O" show "$C3:scripts/install/bury-firewall.sh" >"$T/fw"; export BURY_ACT_FIREWALL="$T/fw"; correr "" --revisar
check "--revisar con el firewall instalado igual al nuevo: no pide repetirlo" hasnt "$OUT" "repetir el bootstrap"

# ---------------------------------------------------------------------------------------------------------------- el CI manda
for estado in pendiente rojo faltan; do
  preparar "$C2"; ci_json "$estado"; correr "s"
  check "CI $estado: sale 2 sin compilar ni instalar" bash -c '[[ $1 == 2 ]] && ! grep -qE "^(docker|scripts/install/install.sh|scripts/backup)" "$2"' _ "$RC" "$FAKE_LOG"
done
preparar "$C2"; ci_json rojo; correr "s"
check "CI rojo: nombra el check que fallo" has "$OUT" "docker-build (failure)"
preparar "$C2"; export FAKE_CURL_RC=6; correr "s"
check "sin conexion con GitHub: sale 2 sin instalar" bash -c '[[ $1 == 2 ]] && ! grep -q "^scripts/install/install.sh" "$2" && grep -q "no se pudo conectar con GitHub" "$3"' _ "$RC" "$FAKE_LOG" "$OUT"
for http in 403 429; do
  preparar "$C2"; export FAKE_HTTP=$http; correr "s"
  check "GitHub responde $http (limite sin cuenta): sale 2, lo explica y no instala" \
    bash -c '[[ $1 == 2 ]] && grep -q "GitHub limito las consultas sin cuenta" "$2" && ! grep -q "^scripts/install/install.sh" "$3"' _ "$RC" "$OUT" "$FAKE_LOG"
done
preparar "$C2"; export FAKE_HTTP=403 FAKE_RESET=$(date -d 'today 14:05' +%s); correr "s"
check "limite con la hora de renovacion: dice desde que hora reintentar" has "$OUT" "probar de nuevo desde las 14:05"
preparar "$C2"; export FAKE_HTTP=403; correr "s"
check "limite sin la hora de renovacion: dice en un rato" has "$OUT" "probar de nuevo en un rato"
preparar "$C2"; export FAKE_HTTP=404; correr "s"
check "GitHub responde 404: sale 2 y dice que no encuentra el repositorio" bash -c '[[ $1 == 2 ]] && grep -q "no encuentra el repositorio duenio/repo" "$2"' _ "$RC" "$OUT"
preparar "$C2"; export FAKE_HTTP=500; correr "s"
check "GitHub responde 500: sale 2 sin instalar" bash -c '[[ $1 == 2 ]] && grep -q "GitHub respondio 500" "$2"' _ "$RC" "$OUT"

# ---------------------------------------------------------------------------------------------------------------- confirmacion
preparar "$C2"; correr "n"
check "respuesta n: sale 0 y no cambia nada" bash -c '[[ $1 == 0 ]] && grep -q "Cancelado" "$2" && ! grep -q "^docker" "$3"' _ "$RC" "$OUT" "$FAKE_LOG"
preparar "$C2"; bash "$C/scripts/install/actualizar.sh" </dev/null >"$OUT" 2>&1; RC=$?
check "sin entrada (cron): no actualiza" bash -c '[[ $1 == 0 ]] && ! grep -q "^docker" "$2"' _ "$RC" "$FAKE_LOG"

# ---------------------------------------------------------------------------------------------------------------- actualizacion completa
preparar "$C2"; correr "s"
check "actualizacion: sale 0" test "$RC" = 0
orden=$(grep -oE '^(docker build -t|scripts/install/escanear-imagen.sh|scripts/backup/backup.sh all|scripts/backup/restore-test.sh|scripts/install/install.sh|scripts/install/verificar-servidor.sh)' "$FAKE_LOG" | tr '\n' '|')
check "actualizacion: compila, escanea, respalda, prueba el respaldo, instala y verifica, en ese orden" \
  test "$orden" = "docker build -t|scripts/install/escanear-imagen.sh|scripts/backup/backup.sh all|scripts/backup/restore-test.sh|scripts/install/install.sh|scripts/install/verificar-servidor.sh|"
check "actualizacion: compila con la etiqueta del commit nuevo" has "$FAKE_LOG" "docker build -t $TAG2 -"
check "actualizacion: el respaldo usa el proyecto y el .env de la instalacion" has "$FAKE_LOG" "proyecto=theburyproject env=$C/.env"
check "actualizacion: instala esa imagen sin volver a preguntar" has "$FAKE_LOG" "scripts/install/install.sh --yes --image $TAG2 --project theburyproject --env-file $C/.env"
check "actualizacion: el clon queda en main, en el commit nuevo" test "$(rama_de) $(head_de)" = "main $C2"
check "actualizacion: no corrio el actualizar.sh nuevo a mitad de camino" hasnt "$OUT" "ESTE-ES-EL-SCRIPT-NUEVO"
check "actualizacion: queda registrada" grep -qE "de=theburyproject/erp:20261226-${C1:0:8} a=$TAG2 resultado=ok" "$C/.deploy-state/theburyproject/actualizaciones.log"
check "actualizacion: recuerda el paquete de recuperacion" has "$OUT" "paquete de recuperacion nuevo"
check "actualizacion: achica la cache de compilacion" has "$FAKE_LOG" "docker builder prune -f --max-used-space 3gb"

# imagenes en el equipo: dos viejas, la registrada como previa, la instalada antes y la nueva, ademas de una sin etiqueta
preparar "$C2"; VIEJA="theburyproject/erp:20261201-aaaaaaaa"; PREVIA="theburyproject/erp:20261220-bbbbbbbb"
printf '%s\n' "theburyproject/erp:20261115-cccccccc" "$VIEJA" "$PREVIA" "theburyproject/erp:20261226-${C1:0:8}" "$TAG2" "theburyproject/erp:<none>" >"$FAKE_IMAGES"
echo "$PREVIA" >"$C/.deploy-state/theburyproject/previous-image"; correr "s"
check "limpieza: busca solo las imagenes del ERP" has "$FAKE_LOG" "docker images --format {{.Repository}}:{{.Tag}} theburyproject/erp"
check "limpieza: borra las imagenes viejas, sin forzar" bash -c 'grep -qx "docker image rm $2" "$1" && grep -qx "docker image rm theburyproject/erp:20261115-cccccccc" "$1"' _ "$FAKE_LOG" "$VIEJA"
check "limpieza: conserva la nueva, la anterior y la registrada como previa" \
  bash -c '! grep -qE "^docker image rm .*($2|$3|$4|<none>)" "$1"' _ "$FAKE_LOG" "$TAG2" "${C1:0:8}" "$PREVIA"
check "limpieza: lo informa" has "$OUT" "Espacio: 2 imagen(es) viejas del ERP borradas"
preparar "$C2"; printf '%s\n' "theburyproject/erp:20261115-cccccccc" >"$FAKE_IMAGES"; export FAKE_INSTALL_RC=1; correr "s"
check "limpieza: si la instalacion falla no se borra nada" bash -c '! grep -qE "^docker (image rm|builder prune)" "$1"' _ "$FAKE_LOG"

preparar "$C2"; correr "s"
check "actualizacion: el aviso del clon adelantado explica que pasa tras un git pull" bash -c '! grep -q "alguien cambio el clon" "$1"' _ "$OUT"

preparar "$C2"; printf 'starting\nstarting\nhealthy\n' >"$FAKE_HEALTH"; correr "s"
check "Docker todavia en «starting»: espera a «healthy» y recien verifica" \
  bash -c '[[ $1 == 0 ]] && [[ $(grep -c "^docker inspect" "$2") == 3 ]] && [[ $(grep -n "^docker inspect" "$2" | tail -1 | cut -d: -f1) -lt $(grep -n "^scripts/install/verificar-servidor.sh" "$2" | cut -d: -f1) ]]' _ "$RC" "$FAKE_LOG"
check "...consulta el contenedor app de esta instalacion" has "$FAKE_LOG" "theburyproject-app-1"
preparar "$C2"; echo unhealthy >"$FAKE_HEALTH"; export FAKE_VERIF_RC=1; correr "s"
check "Docker en «unhealthy»: avisa, verifica igual y sale 7" bash -c '[[ $1 == 7 ]] && grep -q "sigue en .unhealthy." "$2" && grep -q "^scripts/install/verificar-servidor.sh" "$3"' _ "$RC" "$OUT" "$FAKE_LOG"

preparar "$C2"; export FAKE_VERIF_RC=1; correr "s"
check "actualizado pero el verificador marca FAIL: sale 7" test "$RC" = 7

# ---------------------------------------------------------------------------------------------------------------- fallos antes de instalar
preparar "$C2"; export FAKE_BUILD_RC=1; correr "s"
check "falla la compilacion: sale 4, sin respaldo ni instalacion, clon intacto" \
  bash -c '[[ $1 == 4 ]] && ! grep -qE "^(scripts/backup|scripts/install/install.sh)" "$2" && [[ $3 == "main '"$C1"'" ]]' _ "$RC" "$FAKE_LOG" "$(rama_de) $(head_de)"
preparar "$C2"; export FAKE_SCAN_RC=1; correr "s"
check "no pasa el escaneo: sale 4 sin respaldo ni instalacion" bash -c '[[ $1 == 4 ]] && ! grep -qE "^(scripts/backup|scripts/install/install.sh)" "$2"' _ "$RC" "$FAKE_LOG"
preparar "$C2"; export FAKE_RESTORE_RC=1; correr "s"
check "falla la prueba del respaldo: sale 5 sin instalar, clon intacto" \
  bash -c '[[ $1 == 5 ]] && ! grep -q "^scripts/install/install.sh" "$2" && [[ $3 == "main '"$C1"'" ]]' _ "$RC" "$FAKE_LOG" "$(rama_de) $(head_de)"

# ---------------------------------------------------------------------------------------------------------------- fallos al instalar
preparar "$C2"; export FAKE_INSTALL_RC=10 FAKE_INSTALL_WRITES=0; correr "s"
check "install falla antes de reemplazar el ERP: sale 5, sin vuelta atras, clon como estaba" \
  bash -c '[[ $1 == 5 ]] && ! grep -q "^scripts/deploy/rollback.sh" "$2" && [[ $3 == "main '"$C1"'" ]]' _ "$RC" "$FAKE_LOG" "$(rama_de) $(head_de)"

preparar "$C2"; export FAKE_INSTALL_RC=5 FAKE_INSTALL_WRITES=0; correr "s"
check "health falla sin migraciones: vuelve sola a la imagen anterior" \
  has "$FAKE_LOG" "scripts/deploy/rollback.sh --to-image theburyproject/erp:20261226-${C1:0:8} --confirm-compatible --env-file $C/.env --project theburyproject"
check "health falla sin migraciones: sale 5 y el clon vuelve a como estaba" test "$RC $(rama_de) $(head_de)" = "5 main $C1"

preparar "$C2"; export FAKE_INSTALL_RC=6 FAKE_INSTALL_WRITES=0 FAKE_ROLLBACK_RC=5; correr "s"
check "smoke falla y la vuelta atras tambien: sale 6" test "$RC" = 6

preparar "$C3"; export FAKE_INSTALL_RC=5 FAKE_INSTALL_WRITES=0; correr "s"
check "health falla CON migraciones: no vuelve sola (sale 6, sin rollback)" bash -c '[[ $1 == 6 ]] && ! grep -q "^scripts/deploy/rollback.sh" "$2"' _ "$RC" "$FAKE_LOG"
check "health falla CON migraciones: remite a docs/deploy-rollback.md" has "$OUT" "docs/deploy-rollback.md"

preparar "$C3"; export FAKE_INSTALL_RC=4 FAKE_INSTALL_WRITES=0; correr "s"
check "falla la migracion con migraciones: sale 6" test "$RC" = 6

preparar "$C2"; export FAKE_INSTALL_RC=10 FAKE_INSTALL_WRITES=1; correr "s"
check "ERP nuevo instalado y falla un paso posterior: sale 6 sin vuelta atras, clon en el commit nuevo" \
  bash -c '[[ $1 == 6 ]] && ! grep -q "^scripts/deploy/rollback.sh" "$2" && [[ $3 == "main '"$C2"'" ]]' _ "$RC" "$FAKE_LOG" "$(rama_de) $(head_de)"

# ---------------------------------------------------------------------------------------------------------------- precondiciones
preparar "$C2"; echo cambio >>"$C/LEEME"; correr "s"
check "clon con cambios: sale 1 sin consultar nada" bash -c '[[ $1 == 1 ]] && [[ ! -s $2 ]]' _ "$RC" "$FAKE_LOG"
preparar "$C2"; rm "$C/.deploy-state/theburyproject/current-image"; correr "s"
check "sin instalacion registrada: sale 1" test "$RC" = 1
preparar "$C2"; rm "$C/.env"; correr "s"
check "sin .env: sale 1" test "$RC" = 1
preparar "$C1"; echo "theburyproject/erp:20261226-${C2:0:8}" >"$C/.deploy-state/theburyproject/current-image"; correr "s"
check "la instalada es mas nueva que main: sale 1 sin instalar" bash -c '[[ $1 == 1 ]] && ! grep -q "^scripts/install/install.sh" "$2"' _ "$RC" "$FAKE_LOG"
preparar "$C2"; exec 8>"$C/.deploy-state/theburyproject/actualizar.lock"; flock 8; correr "s"; exec 8>&-
check "otra actualizacion en curso: sale 1" bash -c '[[ $1 == 1 ]] && grep -q "otra actualizacion en curso" "$2"' _ "$RC" "$OUT"
correr "" --opcion-que-no-existe
check "opcion desconocida: sale 1" test "$RC" = 1
correr "" --help
check "--help: sale 0 y explica --revisar" bash -c '[[ $1 == 0 ]] && grep -q -- "--revisar" "$2"' _ "$RC" "$OUT"

echo
echo "PASS=$PASS FAIL=$FAIL"
(( FAIL == 0 ))
