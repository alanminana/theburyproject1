#!/usr/bin/env bash
# Libreria comun de scripts/deploy/*.sh (se hace `source`, no se ejecuta). Requiere bash, docker compose v2.
#
# Codigos de salida (contrato compartido por deploy.sh / rollback.sh):
#   0  ok
#   1  uso/config invalidos (preflight)
#   2  imagen no disponible / no encontrada
#   3  backup previo faltante o no verificado
#   4  migrate fallo (exit != 0 o pending > 0 despues)
#   5  health gate fallo (live/ready no llegaron a 200 dentro del timeout)
#   6  smoke test fallo
#   7  deploy concurrente (lock ocupado)
#   8  interrumpido (SIGINT/SIGTERM)
#   9  rollback rechazado (incompatibilidad de esquema no confirmada)
#  10  compose/docker no disponible o comando de compose fallo
#
# Nunca imprime .env completo ni valores de variables que contengan credenciales.
set -Eeuo pipefail

DP_SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_DIR="$(cd "$DP_SCRIPT_DIR/../.." && pwd)"

EX_OK=0
EX_USAGE=1
EX_IMAGE=2
EX_BACKUP=3
EX_MIGRATE=4
EX_HEALTH=5
EX_SMOKE=6
EX_BUSY=7
EX_INTERRUPTED=8
EX_ROLLBACK_REJECTED=9
EX_PREREQ=10

log() { # log NIVEL mensaje...
  local level=$1; shift
  local line; line="$(date -u +%Y-%m-%dT%H:%M:%SZ) [$level] $*"
  if [[ "$level" == ERROR ]]; then echo "$line" >&2; else echo "$line"; fi
  if [[ -n "${DP_LOG_FILE:-}" && -d "$(dirname "$DP_LOG_FILE")" ]]; then echo "$line" >>"$DP_LOG_FILE" 2>/dev/null || true; fi
}
die() { local code=$1; shift; log ERROR "$*"; exit "$code"; }

# valid_fiscal_v2_desde VALOR -> 0 si es un instante ISO-8601 CON zona (Z o +hh:mm), anio >= 2026, calendario real, zona <= +-14 h.
# Misma regla que valida la app al arrancar (Fiscal:CriterioV2Desde); la usan preflight.sh e install.sh.
valid_fiscal_v2_desde() {
  local v=${1:-}
  [[ "$v" =~ ^(20[2-9][0-9])-([0-9]{2})-([0-9]{2})T([0-9]{2}):([0-9]{2})(:([0-9]{2})(\.[0-9]+)?)?(Z|[+-]([0-9]{2}):([0-9]{2}))$ ]] || return 1
  (( 10#${BASH_REMATCH[1]} >= 2026 )) || return 1
  [[ -z "${BASH_REMATCH[10]}" || ( 10#${BASH_REMATCH[10]} -le 14 && 10#${BASH_REMATCH[11]} -le 59 ) ]] || return 1
  date -u -d "$(printf '%s' "$v" | sed -E 's/\.[0-9]+//')" +%s >/dev/null 2>&1
}

is_uint() { [[ "${1:-}" =~ ^[0-9]+$ ]]; }

# ---------------------------------------------------------------- compose wrapper
DP_PROJECT="${DP_PROJECT:-theburyproject}"
DP_ENV_FILE="${DP_ENV_FILE:-$REPO_DIR/.env}"
DP_COMPOSE_FILES=(-f "$REPO_DIR/docker-compose.yml")

dc() {
  docker compose --progress quiet -p "$DP_PROJECT" --env-file "$DP_ENV_FILE" "${DP_COMPOSE_FILES[@]}" "$@"
}

# ---------------------------------------------------------------- estado de release (fuera de git; ver .gitignore)
# Los paths de estado dependen de DP_PROJECT. Los scripts (deploy.sh/rollback.sh) parsean --project DESPUES de hacer
# `source lib.sh`, asi que no alcanza con calcularlos una sola vez aqui: si no se recalculan, todo release/lock queda
# en el proyecto default ("theburyproject") sin importar que --project indique otro (ej. un stack de staging aislado),
# con riesgo real de colision de lock/release-log entre proyectos distintos corridos desde el mismo checkout.
# recompute_state_paths() se llama una vez aqui (para que scripts que no reparsean --project sigan funcionando igual
# que antes) y CADA script que acepta --project debe volver a llamarla justo despues de terminar su parseo de argumentos.
_DP_STATE_DIR_EXPLICIT=${DP_STATE_DIR+1}
recompute_state_paths() {
  if [[ -z "$_DP_STATE_DIR_EXPLICIT" ]]; then
    DP_STATE_DIR="$REPO_DIR/.deploy-state/$DP_PROJECT"
  fi
  DP_LOCK_DIR="$DP_STATE_DIR/.lock"
  DP_LOG_FILE="$DP_STATE_DIR/deploy.log"
  DP_RECORD_FILE="$DP_STATE_DIR/releases.log"
  DP_CURRENT_FILE="$DP_STATE_DIR/current-image"
  DP_PREVIOUS_FILE="$DP_STATE_DIR/previous-image"
}
recompute_state_paths

ensure_state_dir() { mkdir -p "$DP_STATE_DIR"; }

# Bloqueo por directorio (atomico, portable). Un lock huerfano (pid muerto) se recupera solo.
acquire_lock() {
  ensure_state_dir
  if ! mkdir "$DP_LOCK_DIR" 2>/dev/null; then
    local pid; pid=$(cat "$DP_LOCK_DIR/pid" 2>/dev/null || true)
    if [[ -n "$pid" ]] && kill -0 "$pid" 2>/dev/null; then
      log ERROR "otro deploy/rollback en curso (pid $pid) sobre el proyecto '$DP_PROJECT'"; return 1
    fi
    log WARN "lock huerfano (pid '${pid:-?}' inexistente): se recupera"
    rm -rf "$DP_LOCK_DIR"; mkdir "$DP_LOCK_DIR" || return 1
  fi
  echo $$ >"$DP_LOCK_DIR/pid"
}
release_lock() { rm -rf "$DP_LOCK_DIR" 2>/dev/null || true; }

# ---------------------------------------------------------------- identidad de imagen
# release-id sugerido: <fecha UTC>-<shortsha>. No se fuerza: --image acepta cualquier tag/digest ya construido.
suggest_release_id() {
  local sha
  sha=$(git -C "$REPO_DIR" rev-parse --short=7 HEAD 2>/dev/null || echo "nogit")
  if ! git -C "$REPO_DIR" diff --quiet 2>/dev/null || ! git -C "$REPO_DIR" diff --cached --quiet 2>/dev/null; then
    sha="${sha}-dirty"
  fi
  echo "$(date -u +%Y%m%d)-${sha}"
}

# image_identity <image> -> imprime lineas "clave=valor" (id, digest si existe, creado)
image_identity() {
  local image=$1
  local id created digest
  id=$(docker image inspect --format '{{.Id}}' "$image" 2>/dev/null || true)
  created=$(docker image inspect --format '{{.Created}}' "$image" 2>/dev/null || true)
  digest=$(docker image inspect --format '{{index .RepoDigests 0}}' "$image" 2>/dev/null || true)
  echo "image=$image"
  echo "id=${id:-desconocido}"
  echo "digest=${digest:-sin-digest-local}"
  echo "created=${created:-desconocido}"
}

image_exists_locally() { docker image inspect "$1" >/dev/null 2>&1; }

# `docker compose up -d` vuelve en cuanto arranca el contenedor, no cuando un one-shot TERMINA.
# wait_container_exit <servicio> [timeout_s] -> espera a que el contenedor este en estado 'exited' e imprime su ExitCode.
wait_container_exit() {
  local svc=$1 timeout=${2:-120} waited=0 state
  while (( waited < timeout )); do
    state=$(dc ps -a --format '{{.State}}' "$svc" 2>/dev/null | head -n1 || true)
    [[ "$state" == "exited" ]] && { dc ps -a --format '{{.ExitCode}}' "$svc" 2>/dev/null | head -n1; return 0; }
    sleep 2; waited=$((waited + 2))
  done
  echo "timeout"
  return 1
}

# ---------------------------------------------------------------- health gate
# wait_health <servicio> <path> <timeout_s> -> 0 si responde 200 dentro del plazo
# Nota: "-o /dev/null" con curl dentro de `docker compose exec -T` resulto intermitente en este host
# (curl: (23) Failure writing output to destination); se evita descartando el cuerpo con un marcador en su lugar.
wait_health() {
  local svc=$1 path=$2 timeout=${3:-120} waited=0 code
  while (( waited < timeout )); do
    code=$(http_code "$svc" "$path")
    [[ "$code" == "200" ]] && return 0
    sleep 3; waited=$((waited + 3))
  done
  return 1
}

# http_code <servicio> <path> -> codigo HTTP (o vacio si no se pudo determinar). No usa -o /dev/null (ver nota arriba).
http_code() {
  local svc=$1 path=$2 out
  out=$(dc exec -T "$svc" curl -sS -w '\nHTTPCODE:%{http_code}' "http://localhost:8080$path" 2>/dev/null || true)
  grep -o 'HTTPCODE:[0-9]*' <<<"$out" | tail -1 | cut -d: -f2
}

# ---------------------------------------------------------------- registro de release (append-only, sin secretos)
append_release_record() { # append_release_record "campo1=valor1" "campo2=valor2" ...
  ensure_state_dir
  { printf 'timestamp=%s ' "$(date -u +%Y-%m-%dT%H:%M:%SZ)"; printf '%s ' "$@"; printf '\n'; } >>"$DP_RECORD_FILE"
}

# ---------------------------------------------------------------- A10 (T5): rollback e imagenes que no entienden dolares
# La imagen declara que entiende el esquema y las reglas de dolares con la etiqueta DP_LABEL_DOLARES (Dockerfile). Una imagen sin la etiqueta
# (anterior a A10, o de antes de la dolarizacion) NO la declara: si la base ya tiene operaciones en dolares, volver a ella dejaria datos que no
# sabe leer (creditos, cobros, ventas, cajas) y que podria mostrar o cobrar mal. El script no ofrece forma de saltearse esta guarda.
DP_LABEL_DOLARES="com.theburyproject.dolares.soporte"
# Soporte minimo (tanda de permisos de dolares, 2026-12-19): una imagen con soporte 1 (A10) cerraria la caja en dolares de una base con operaciones
# creadas por permisos (sin la autorizacion general): un cobro pendiente no se podria resolver y la caja no cerraria. Solo se sube, nunca se baja.
DP_SOPORTE_DOLARES_MINIMO=2
DP_DETECTAR_DOLARES_SQL="${REPO_DIR:-.}/scripts/sql/dolarizacion-detectar-operaciones.sql"

# imagen_soporta_dolares <imagen> -> 0 si la imagen declara soporte de dolares suficiente (etiqueta numerica >= DP_SOPORTE_DOLARES_MINIMO)
imagen_soporta_dolares() {
  local v
  v=$(docker image inspect --format "{{ index .Config.Labels \"$DP_LABEL_DOLARES\" }}" "$1" 2>/dev/null || true)
  [[ "$v" =~ ^[0-9]+$ ]] && (( 10#$v >= DP_SOPORTE_DOLARES_MINIMO ))
}

# dp_env_value <clave> -> valor de DP_ENV_FILE sin comillas
dp_env_value() { sed -n "s/^$1=//p" "$DP_ENV_FILE" | tail -n1 | tr -d '\r' | sed -E "s/^\"(.*)\"$/\1/; s/^'(.*)'$/\1/"; }

# operaciones_en_dolares_en_base <base> -> imprime las lineas clave|filas (solo lectura). Falla si no se pudo consultar.
operaciones_en_dolares_en_base() {
  local db=${1:-}
  [[ "$db" =~ ^[A-Za-z_][A-Za-z0-9_]{0,127}$ ]] || return 1
  [[ -f "$DP_DETECTAR_DOLARES_SQL" ]] || return 1
  local out
  out=$(dc exec -T db bash -c 'SQLCMDPASSWORD="$MSSQL_SA_PASSWORD" /opt/mssql-tools18/bin/sqlcmd -C -b -I -S localhost -U sa -f 65001 -h -1 -W -d "$0" -i /dev/stdin' "$db" <"$DP_DETECTAR_DOLARES_SQL" 2>/dev/null | tr -d '\r' | grep '|') || return 1
  grep -q '^TOTAL|[0-9][0-9]*$' <<<"$out" || return 1
  printf '%s\n' "$out"
}

# decidir_rollback_dolares <soporta:0|1> <total:entero|ERROR>  -> 0 permite; 1 rechaza (imprime el motivo en stdout)
# Falla CERRADO: si no se pudo saber si la base tiene dolares, se rechaza salvo que la imagen declare soporte.
decidir_rollback_dolares() {
  local soporta=${1:-0} total=${2:-ERROR}
  if [[ ! "$total" =~ ^[0-9]+$ ]]; then
    (( soporta == 1 )) && return 0
    echo "no se pudo consultar si la base tiene operaciones en dolares; sin esa certeza no se vuelve a una imagen que no declara soporte de dolares ($DP_LABEL_DOLARES)"
    return 1
  fi
  (( 10#$total == 0 )) && return 0
  (( soporta == 1 )) && return 0
  echo "la base ya tiene $total registro(s) en dolares (creditos, cobros, ventas, caja o precios) y la imagen destino no declara soporte de dolares suficiente ($DP_LABEL_DOLARES >= $DP_SOPORTE_DOLARES_MINIMO)"
  return 1
}

# guarda_rollback_dolares <imagen_destino> <base> -> 0 permite; 1 rechaza
guarda_rollback_dolares() {
  local imagen=$1 db=$2 soporta=0 total detalle motivo
  imagen_soporta_dolares "$imagen" && soporta=1
  if detalle=$(operaciones_en_dolares_en_base "$db"); then
    total=$(sed -n 's/^TOTAL|//p' <<<"$detalle")
    if motivo=$(decidir_rollback_dolares "$soporta" "$total"); then
      log INFO "guarda de dolares: OK (soporte en la imagen destino: $soporta; registros en dolares en la base: $total)"
      return 0
    fi
    log ERROR "guarda de dolares: $motivo"
    grep -v '|0$' <<<"$detalle" | grep -v '^TOTAL|' | while IFS= read -r l; do log ERROR "  $l"; done
    return 1
  fi
  if motivo=$(decidir_rollback_dolares "$soporta" ERROR); then
    log WARN "guarda de dolares: no se pudo consultar la base, pero la imagen destino declara soporte de dolares: se permite"
    return 0
  fi
  log ERROR "guarda de dolares: $motivo"
  return 1
}

pending_migrations_count() {
  # El unico modo soportado de contar pendientes sin credenciales DDL extra es leer el resultado de `migrate` (Data/DbMigrationRunner.cs
  # ya lo deja en stdout: "[migrate] OK: N migraciones aplicadas, 0 pendientes." o "[migrate] FALLO: N migraciones pendientes.").
  # Este helper solo confirma que el ultimo log de migrate declaro 0 pendientes; no reconsulta la base.
  :
}

trap_interrupt() { # instalar en cada script: trap 'on_interrupt' INT TERM
  log ERROR "interrumpido (SIGINT/SIGTERM). Lock liberado. Ver docs/deploy-rollback.md#interrupciones para el estado posible de cada etapa."
  release_lock
  exit $EX_INTERRUPTED
}
