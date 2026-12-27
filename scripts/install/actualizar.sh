#!/usr/bin/env bash
# ACTUALIZAR EL ERP a la ultima version de main, con UN comando y la confirmacion de quien lo corre. Tambien sirve para revisar: si ya
# esta al dia lo dice, verifica la instalacion (verificar-servidor.sh, solo lectura) y no cambia nada.
#
#   scripts/install/actualizar.sh [--revisar] [--project <proyecto>] [--env-file .env]
#
#   --revisar   solo informa si hay una version nueva y si esta lista para instalar; no verifica ni cambia nada
#   --project   proyecto Compose de esta instalacion (default: COMPOSE_PROJECT_NAME o theburyproject)
#   --env-file  .env de esta instalacion (default: el .env del clon)
#
# Que hace, en orden (docs/operacion-servidor-ubuntu.md §2 en un solo comando):
#   1. compara la version instalada (.deploy-state/<proyecto>/current-image) con la ultima de origin/main
#   2. exige que el CI de ese commit en GitHub haya terminado en verde, con los cinco checks obligatorios de main
#   3. muestra los commits nuevos y avisa si cambian la base (migraciones), el firewall, el cron, el monitor o .env.example
#   4. pregunta [s/N]. Sin respuesta (cron, entrada cerrada) NO actualiza: no hay modo automatico
#   5. compila la imagen del commit nuevo SIN tocar el clon (git archive) y la escanea (escanear-imagen.sh)
#   6. respaldo completo con prueba de restauracion (backup.sh all + restore-test.sh)
#   7. pasa el clon al commit nuevo e instala con install.sh --image: preflight, respaldo SQL, migrate, health, smoke y Caddy
#   8. verifica con verificar-servidor.sh
# Si la instalacion falla ANTES de reemplazar el ERP, sigue la version anterior y el clon vuelve a su commit. Si falla con el ERP ya
# reemplazado y la actualizacion NO trae migraciones, vuelve sola a la imagen anterior (rollback.sh). Si trae migraciones NO vuelve sola:
# la base pudo cambiar y hay que decidir (docs/deploy-rollback.md, «fallo despues de migrar»).
# Nunca: editar codigo, instalar un commit que no desciende del instalado, saltear el CI, borrar imagenes ni imprimir secretos.
#
# Salida: 0 al dia o actualizado, y verificado sin FAIL | 1 uso o precondicion | 2 la version nueva no esta lista (CI pendiente, en rojo
#         o sin poder consultarlo) | 3 (--revisar) hay una version nueva lista | 4 la imagen nueva no compilo o no paso el escaneo (no se
#         instalo nada) | 5 la actualizacion fallo y sigue funcionando la version anterior | 6 requiere intervencion |
#         7 verificar-servidor.sh marco FAIL
# Pruebas: scripts/install/test-actualizar.sh. BURY_ACT_GITHUB_REPO=<duenio>/<repo> reemplaza el repositorio deducido del remoto origin;
# BURY_ACT_FIREWALL, el firewall instalado (default /usr/local/sbin/bury-firewall); BURY_ACT_ESPERA_SEG, la pausa entre consultas de salud;
# BURY_ACT_CACHE_MAX, cuanta cache de compilacion de Docker se conserva (default 3gb).
set -Eeuo pipefail

# Todo el script va en un bloque: bash lo lee entero antes de ejecutarlo. Asi, cuando el paso 7 cambia el clon (y con el, este archivo),
# sigue corriendo la version que arranco.
{
PROY="${COMPOSE_PROJECT_NAME:-theburyproject}"
ENV_FILE=""
REVISAR=0
REQUERIDOS=(build-test docker-build compose-validate secret-scan test)   # protección de main (docs/ci.md)

uso() { sed -n '2,/^# Pruebas/p' "$0" | sed -E 's/^# ?//'; }
log()   { printf '[%s] %s\n' "$(date +%H:%M:%S)" "$*"; }
aviso() { printf '[%s] AVISO: %s\n' "$(date +%H:%M:%S)" "$*"; }
die()   { local c=$1; shift; printf '[%s] ERROR: %s\n' "$(date +%H:%M:%S)" "$*" >&2; exit "$c"; }

while (( $# )); do
  case "$1" in
    --revisar) REVISAR=1; shift ;;
    --project) [[ -n "${2:-}" ]] || die 1 "--project necesita un valor"; PROY=$2; shift 2 ;;
    --env-file) [[ -n "${2:-}" ]] || die 1 "--env-file necesita un valor"; ENV_FILE=$2; shift 2 ;;
    -h|--help) uso; exit 0 ;;
    *) die 1 "opcion desconocida: $1 (ver --help)" ;;
  esac
done

REPO_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
if [[ -z "$ENV_FILE" ]]; then ENV_FILE="$REPO_DIR/.env"; elif [[ "$ENV_FILE" != /* ]]; then ENV_FILE="$PWD/$ENV_FILE"; fi
cd "$REPO_DIR"

# ---------------------------------------------------------------------------------------------------------------- precondiciones
[[ "$PROY" =~ ^[a-z0-9][a-z0-9_-]*$ ]] || die 1 "nombre de proyecto invalido: $PROY"
for c in git docker curl python3 flock; do command -v "$c" >/dev/null 2>&1 || die 1 "falta el programa $c"; done
[[ -f "$ENV_FILE" ]] || die 1 "no existe $ENV_FILE: este equipo no tiene el ERP instalado (primero install.sh, docs/instalacion-definitiva.md)"
STATE_DIR="$REPO_DIR/.deploy-state/$PROY"
CUR_IMAGE=$(cat "$STATE_DIR/current-image" 2>/dev/null || true)
[[ -n "$CUR_IMAGE" ]] || die 1 "no hay una instalacion registrada del proyecto '$PROY' ($STATE_DIR/current-image): primero install.sh"
[[ "$CUR_IMAGE" =~ -([0-9a-f]{7,40})(-dirty)?$ ]] || die 1 "no se reconoce el commit de la imagen instalada ($CUR_IMAGE)"
CUR_SHORT=${BASH_REMATCH[1]}
CUR_DIRTY=0; [[ -z "${BASH_REMATCH[2]}" ]] || CUR_DIRTY=1
[[ -z "$(git -c core.fileMode=false status --porcelain)" ]] \
  || die 1 "hay cambios sin commitear en el clon ($REPO_DIR): en el servidor no se edita codigo. Revisar con 'git status'"

exec 9>"$STATE_DIR/actualizar.lock"
flock -n 9 || die 1 "ya hay otra actualizacion en curso"

verificar() {
  # La contrasena se pide recien aca: pedida al principio, el permiso de sudo podria vencer durante la compilacion.
  if [[ -t 0 ]] && command -v sudo >/dev/null 2>&1; then
    log "Tu contrasena de Ubuntu, para la verificacion completa (sin ella, lo que necesita root queda en SKIP):"
    sudo -v || aviso "sin sudo: verificar-servidor.sh va a marcar SKIP lo que necesita root"
  fi
  log "Verificando la instalacion (solo lectura)..."
  if bash "$REPO_DIR/scripts/install/verificar-servidor.sh" --project "$PROY" --env-file "$ENV_FILE"; then
    log "Verificacion sin FAIL."
    return 0
  fi
  aviso "verificar-servidor.sh marco FAIL (o no pudo empezar): revisar las lineas FAIL de arriba"
  return 7
}

# ---------------------------------------------------------------------------------------------------------------- 1. versiones
log "Buscando la ultima version en GitHub..."
git fetch -q origin main || die 2 "no se pudo consultar el repositorio (¿hay Internet?): no se cambio nada"
TARGET=$(git rev-parse origin/main)
CUR_FULL=$(git rev-parse -q --verify "${CUR_SHORT}^{commit}" 2>/dev/null) \
  || die 1 "el commit de la version instalada ($CUR_SHORT) no esta en este clon"
ORIG_SHA=$(git rev-parse HEAD)
ORIG_BRANCH=$(git symbolic-ref -q --short HEAD || true)
[[ "$ORIG_SHA" == "$CUR_FULL" ]] \
  || aviso "el clon esta en ${ORIG_SHA:0:8} y la version instalada es ${CUR_FULL:0:8} (pasa si se hizo git pull sin instalar)"
fecha() { git show -s --format='%cd' --date=format:'%Y-%m-%d %H:%M' "$1"; }
log "Instalada:  $CUR_IMAGE (commit ${CUR_FULL:0:8}, del $(fecha "$CUR_FULL"))"
log "En GitHub:  main en ${TARGET:0:8}, del $(fecha "$TARGET")"

if [[ "$CUR_FULL" == "$TARGET" ]] && (( ! CUR_DIRTY )); then
  log "YA ESTA EN LA ULTIMA VERSION: no hay nada que actualizar."
  (( REVISAR )) && exit 0
  rc=0; verificar || rc=$?
  exit "$rc"
fi
(( ! CUR_DIRTY )) || aviso "la version instalada se compilo con cambios locales (-dirty): se reemplaza por la de main"
git merge-base --is-ancestor "$CUR_FULL" "$TARGET" \
  || die 1 "la version instalada (${CUR_FULL:0:8}) no es anterior a la de main: no se actualiza sola. Revisarlo con quien mantiene el repositorio"

# ---------------------------------------------------------------------------------------------------------------- 2. CI en GitHub
url=""
GH_REPO=${BURY_ACT_GITHUB_REPO:-}
if [[ -z "$GH_REPO" ]]; then
  url=$(git remote get-url origin 2>/dev/null || true)
  GH_REPO=$(sed -nE 's#^(https://github\.com/|git@github\.com:|ssh://git@github\.com/)([^/]+/[^/]+)$#\2#p' <<<"$url")
  GH_REPO=${GH_REPO%.git}
fi
[[ "$GH_REPO" =~ ^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$ ]] \
  || die 2 "no se pudo saber el repositorio de GitHub del remoto origin (${url:-sin remoto}): sin el CI no se instala"

log "Comprobando el CI de ${TARGET:0:8} en GitHub..."
# Sin cuenta, GitHub admite 60 consultas por hora por conexion publica, contando las de todos los equipos de la red: un 403 o 429
# casi siempre es ese limite, que se renueva solo a la hora que GitHub manda en x-ratelimit-reset (%header{} pide curl 7.84 o mas nuevo;
# con uno mas viejo queda vacio y el aviso no da la hora).
resp=$(curl -sS --max-time 30 -w '\n%{http_code} %header{x-ratelimit-reset}' -H 'Accept: application/vnd.github+json' \
         "https://api.github.com/repos/$GH_REPO/commits/$TARGET/check-runs?per_page=100") \
  || die 2 "no se pudo conectar con GitHub para ver el CI (¿hay Internet?): sin esa confirmacion no se instala (no se cambio nada)"
fin=${resp##*$'\n'}; json=${resp%$'\n'*}
http=${fin%% *}; renueva=""
[[ "${fin#* }" =~ ^[0-9]+$ ]] && renueva=$(date -d "@${fin#* }" +%H:%M 2>/dev/null) && renueva="desde las $renueva"
case "$http" in
  200) ;;
  403|429) die 2 "GitHub limito las consultas sin cuenta desde esta conexion (60 por hora, sumando los demas equipos de la red): probar de nuevo ${renueva:-en un rato}. No se cambio nada" ;;
  404) die 2 "GitHub no encuentra el repositorio $GH_REPO o el commit ${TARGET:0:8} (¿el repositorio dejo de ser publico?): no se instala" ;;
  *) die 2 "GitHub respondio $http al consultar el CI: sin esa confirmacion no se instala (no se cambio nada)" ;;
esac
# Un check cuenta si termino en success, skipped o neutral; los obligatorios tienen que estar. Sale: estado en la linea 1, detalle en la 2.
estado=$(python3 -I -c '
import json, sys
req = sys.argv[1:]
d = json.load(sys.stdin)
runs = d.get("check_runs") or []
total = d.get("total_count", len(runs))
pend, malos, ok = [], [], set()
for r in runs:
    n = r.get("name") or "?"
    if r.get("status") != "completed":
        pend.append(n)
    elif r.get("conclusion") in ("success", "skipped", "neutral"):
        ok.add(n)
    else:
        malos.append("%s (%s)" % (n, r.get("conclusion")))
faltan = [n for n in req if n not in ok]
if malos:
    print("rojo"); print(", ".join(sorted(malos)))
elif total > len(runs):
    print("error"); print("hay %d checks y solo se leyeron %d" % (total, len(runs)))
elif pend:
    print("pendiente"); print("en curso: " + ", ".join(sorted(pend)))
elif faltan:
    print("pendiente"); print("todavia no aparecen: " + ", ".join(faltan))
else:
    print("verde"); print("%d checks en verde, los obligatorios incluidos" % len(runs))
' "${REQUERIDOS[@]}" <<<"$json" 2>/dev/null) || die 2 "la respuesta del CI no se pudo leer: no se instala"
ci=$(sed -n 1p <<<"$estado"); det=$(sed -n 2p <<<"$estado")
case "$ci" in
  verde)     log "CI en verde: $det." ;;
  pendiente) die 2 "el CI de esa version todavia no termino ($det): probar de nuevo en unos minutos. No se cambio nada" ;;
  rojo)      die 2 "el CI de esa version esta en ROJO: $det. No se instala" ;;
  *)         die 2 "no se pudo confirmar el CI ($det): no se instala" ;;
esac

# ---------------------------------------------------------------------------------------------------------------- 3. que cambia
N=$(git rev-list --no-merges --count "$CUR_FULL..$TARGET")
log "Cambios: $N commit(s) nuevos:"
git log -n 20 --no-merges --no-decorate --format='    %h %s' "$CUR_FULL..$TARGET"
(( N <= 20 )) || echo "    ... y $((N - 20)) mas"
(( N )) || log "Es el mismo commit: se vuelve a compilar sin los cambios locales"
mapfile -t MIGR < <(git diff --name-only "$CUR_FULL" "$TARGET" -- Migrations/ | grep -vE '(\.Designer\.cs|ModelSnapshot\.cs)$' || true)
if (( ${#MIGR[@]} )); then
  aviso "esta version CAMBIA LA BASE (${#MIGR[@]} archivo(s) de migracion). Se aplican solos al instalar:"
  printf '    %s\n' "${MIGR[@]}"
  aviso "con datos reales, confirmar es autorizarlas. Si el ERP nuevo falla despues de migrar, NO vuelve solo a la version anterior"
fi
cambio() { [[ -n "$(git diff --name-only "$CUR_FULL" "$TARGET" -- "$@")" ]]; }
POST=()
# El bootstrap copia el firewall a /usr/local/sbin y actualizar el ERP no lo cambia: solo hace falta repetirlo si el instalado difiere
# del de la version nueva (lo mismo que mide V17c de verificar-servidor.sh). Un cambio en otra parte del bootstrap no lo exige.
FW_INSTALADO=${BURY_ACT_FIREWALL:-/usr/local/sbin/bury-firewall}
if [[ -r "$FW_INSTALADO" ]] && ! git show "$TARGET:scripts/install/bury-firewall.sh" 2>/dev/null | cmp -s - "$FW_INSTALADO"; then
  POST+=("repetir el bootstrap con los mismos datos (instructivo, paso 4): el firewall instalado en el servidor no es el de esta version")
fi
if cambio scripts/backup/install-schedule.sh; then
  POST+=("reinstalar el cron de respaldos con las mismas opciones (sudo scripts/backup/install-schedule.sh --install ...)")
fi
if cambio scripts/monitoring ':(exclude)scripts/monitoring/test*'; then
  POST+=("si el monitor esta instalado: sudo bash scripts/monitoring/instalar-agente.sh")
fi
if cambio .env.example; then
  POST+=("revisar .env.example: puede traer variables nuevas (el .env no cambia solo)")
fi
if (( ${#POST[@]} )); then
  aviso "despues de actualizar va a hacer falta:"
  printf '    - %s\n' "${POST[@]}"
fi

if (( REVISAR )); then
  log "Hay una version nueva lista para instalar. Para instalarla: scripts/install/actualizar.sh"
  exit 3
fi

# ---------------------------------------------------------------------------------------------------------------- 4. confirmacion
printf '\n¿Actualizar de %s a %s? El ERP se corta unos minutos durante el respaldo y la instalacion. [s/N] ' \
  "${CUR_FULL:0:8}" "${TARGET:0:8}"
ans=""
read -r ans || true
[[ "$ans" =~ ^[sS]$ ]] || { echo; log "Cancelado: no se cambio nada."; exit 0; }

# ---------------------------------------------------------------------------------------------------------------- 5. imagen nueva
TAG="theburyproject/erp:$(date -u +%Y%m%d)-$(git rev-parse --short "$TARGET")"
log "Compilando la imagen $TAG (unos minutos; el clon no se toca)..."
git archive --format=tar "$TARGET" | docker build -t "$TAG" - || die 4 "fallo la compilacion de la imagen nueva: no se instalo nada"
log "Revisando la imagen con Trivy..."
bash "$REPO_DIR/scripts/install/escanear-imagen.sh" --image "$TAG" \
  || die 4 "la imagen nueva no paso el escaneo de vulnerabilidades: no se instalo nada (la imagen $TAG queda para revisarla)"

# ---------------------------------------------------------------------------------------------------------------- 6. respaldo
log "Respaldo completo y prueba de restauracion..."
if ! { COMPOSE_PROJECT_NAME="$PROY" COMPOSE_ENV_FILES="$ENV_FILE" bash "$REPO_DIR/scripts/backup/backup.sh" all \
       && COMPOSE_PROJECT_NAME="$PROY" COMPOSE_ENV_FILES="$ENV_FILE" bash "$REPO_DIR/scripts/backup/restore-test.sh"; }; then
  die 5 "el respaldo o su prueba de restauracion fallaron: no se actualiza. El ERP sigue en la version anterior"
fi

# ---------------------------------------------------------------------------------------------------------------- 7. instalar
ANTERIOR=$CUR_IMAGE
# El clon pasa al commit nuevo SIN mover la rama: si la instalacion falla, volver_clon lo deja exactamente como estaba.
volver_clon() {
  if [[ -n "$ORIG_BRANCH" ]]; then git switch -q "$ORIG_BRANCH"; else git switch -q --detach "$ORIG_SHA"; fi \
    || aviso "no se pudo devolver el clon a ${ORIG_BRANCH:-${ORIG_SHA:0:8}}: revisarlo con 'git status' antes de volver a actualizar"
}
# Con exito, la rama main avanza al commit instalado (solo si es un avance directo: nunca descarta commits).
fijar_clon() {
  if [[ "$ORIG_BRANCH" == main ]] && git merge-base --is-ancestor "$ORIG_SHA" "$TARGET"; then
    git branch -q -f main "$TARGET" && git switch -q main \
      || aviso "el ERP quedo actualizado, pero la rama main del clon no se pudo mover a ${TARGET:0:8}: revisarlo con 'git status'"
  fi
}
# deploy.sh ya comprobo /health/ready, pero el chequeo de salud de Docker tarda en pasar de «starting» a «healthy»: sin esperarlo,
# verificar-servidor.sh marcaria V01 en FAIL segundos despues de una instalacion buena. Hasta 3 minutos.
esperar_app_sana() {
  local i st=""
  for (( i = 0; i < 36; i++ )); do
    st=$(docker inspect -f '{{if .State.Health}}{{.State.Health.Status}}{{else}}sin-chequeo{{end}}' "${PROY}-app-1" 2>/dev/null || echo ausente)
    case "$st" in healthy|sin-chequeo) return 0 ;; unhealthy) break ;; esac
    sleep "${BURY_ACT_ESPERA_SEG:-5}"
  done
  aviso "el ERP nuevo sigue en '${st:-?}' para Docker: la verificacion lo va a mostrar"
  return 1
}
# Cada actualizacion deja una imagen (unos 300 MB propios) y cache de compilacion (mas de 1 GB): sin limpiar, el disco se llena con los
# meses. Quedan la imagen instalada y la anterior (la de rollback.sh y previous-image); `docker image rm` sin -f no borra una en uso. De la
# cache queda lo usado mas recientemente, hasta BURY_ACT_CACHE_MAX, para que la proxima compilacion reuse lo que no cambio.
limpiar_espacio() {
  local img prev="" n=0
  [[ -r "$STATE_DIR/previous-image" ]] && prev=$(head -n1 "$STATE_DIR/previous-image")
  while read -r img; do
    case "$img" in "$TAG"|"$ANTERIOR"|"$prev"|*:"<none>") continue ;; esac
    docker image rm "$img" >/dev/null 2>&1 && n=$((n + 1))
  done < <(docker images --format '{{.Repository}}:{{.Tag}}' "${TAG%%:*}" 2>/dev/null)
  docker builder prune -f --max-used-space "${BURY_ACT_CACHE_MAX:-3gb}" >/dev/null 2>&1 \
    || aviso "no se pudo achicar la cache de compilacion de Docker (no afecta al ERP)"
  log "Espacio: $n imagen(es) viejas del ERP borradas (quedan la instalada y la anterior) y cache de compilacion achicada"
}
registrar() {
  printf '%s de=%s a=%s resultado=%s\n' "$(date -u +%Y-%m-%dT%H:%M:%SZ)" "$ANTERIOR" "$TAG" "$1" >>"$STATE_DIR/actualizaciones.log"
}
log "Version anterior, para volver atras: $ANTERIOR"
git switch -q --detach "$TARGET" \
  || die 5 "no se pudo pasar el clon a ${TARGET:0:8} (ver el mensaje de git): no se instalo nada y el ERP sigue en la version anterior"
log "Instalando $TAG..."
rc=0
bash "$REPO_DIR/scripts/install/install.sh" --yes --image "$TAG" --project "$PROY" --env-file "$ENV_FILE" || rc=$?

if (( rc != 0 )); then
  ahora=$(cat "$STATE_DIR/current-image" 2>/dev/null || true)
  if [[ "$ahora" == "$TAG" ]]; then
    fijar_clon
    registrar "instalada-con-fallo-posterior"
    die 6 "el ERP nuevo quedo instalado ($TAG), pero fallo un paso posterior de install.sh (codigo $rc, ver arriba). El clon queda en la version nueva: corregirlo y volver a correr este script"
  fi
  if (( rc == 5 || rc == 6 )); then
    # EX_HEALTH / EX_SMOKE (scripts/deploy/lib.sh): el ERP ya se reemplazo y la version nueva no responde bien.
    if (( ${#MIGR[@]} )); then
      registrar "fallo-despues-de-migrar"
      die 6 "el ERP nuevo fallo despues de aplicar las migraciones: NO vuelve solo, porque la base pudo cambiar. Seguir docs/deploy-rollback.md («fallo despues de migrar»). Version anterior: $ANTERIOR. El clon quedo en ${TARGET:0:8}"
    fi
    log "El ERP nuevo fallo (codigo $rc) y esta actualizacion no cambia la base: vuelvo a la version anterior..."
    if bash "$REPO_DIR/scripts/deploy/rollback.sh" --to-image "$ANTERIOR" --confirm-compatible --env-file "$ENV_FILE" --project "$PROY"; then
      volver_clon
      registrar "fallo-y-vuelta-atras"
      die 5 "la version nueva fallo y se volvio a la anterior ($ANTERIOR). Pasarle los mensajes de arriba a quien mantiene el ERP"
    fi
    registrar "fallo-sin-vuelta-atras"
    die 6 "la version nueva fallo y no se pudo volver sola a $ANTERIOR: seguir la Reversion de docs/instalacion-definitiva.md"
  fi
  if (( rc == 8 )); then
    registrar "interrumpida"
    die 6 "la instalacion se interrumpio (codigo 8): revisar el estado con verificar-servidor.sh antes de seguir. El clon quedo en ${TARGET:0:8}"
  fi
  if (( rc == 4 && ${#MIGR[@]} > 0 )); then
    registrar "fallo-migracion"
    die 6 "fallo la migracion de la base: el ERP anterior sigue en marcha, pero la base pudo quedar a medio migrar. No reintentar sin revisar docs/deploy-rollback.md. El clon quedo en ${TARGET:0:8}"
  fi
  volver_clon
  registrar "fallo-antes-de-reemplazar"
  die 5 "la instalacion fallo antes de reemplazar el ERP (codigo $rc, ver arriba): sigue funcionando la version anterior y el clon volvio a como estaba"
fi

fijar_clon
registrar "ok"
limpiar_espacio
log "ERP actualizado a $TAG."

# ---------------------------------------------------------------------------------------------------------------- 8. verificar
log "Esperando que el ERP nuevo termine de arrancar..."
esperar_app_sana || true
rc=0; verificar || rc=$?
echo
log "Falta: generar un paquete de recuperacion nuevo (instructivo, paso 15). Su manifiesto guarda el commit con el que hay que recuperar."
if (( ${#POST[@]} )); then
  log "Y ademas:"
  printf '    - %s\n' "${POST[@]}"
fi
exit "$rc"
}
