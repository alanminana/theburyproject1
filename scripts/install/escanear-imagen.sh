#!/usr/bin/env bash
# Escanea una imagen local con Trivy, con el MISMO criterio que el CI (.github/workflows/ci.yml, pasos «Trivy»), para revisar en la PC o en el
# servidor la imagen que se va a instalar (H-09):
#   - Trivy 0.70.0, la version que instala aquasecurity/trivy-action@v0.36.0 (el CI la fija por etiqueta; aqui se fija ademas por digest);
#   - reporte Critical/High que no bloquea, y compuerta: Critical con arreglo disponible en paquetes de aplicacion (.NET/NuGet).
#     En Trivy 0.70 ya no existe --vuln-type: se usa --pkg-types library (lo mismo que el CI le pasa como TRIVY_PKG_TYPES).
# Trivy corre en un contenedor descartable con el socket de Docker montado en solo lectura (:ro impide reemplazar el socket, no limita la
# API: Trivy solo exporta la imagen para leerla) y un volumen de cache para su base de vulnerabilidades (la primera vez la descarga: Internet).
#
#   scripts/install/escanear-imagen.sh --image <repo:tag> [--solo-compuerta] [--cache-volume bury-trivy-cache]
#
# Codigos de salida (el codigo ES la compuerta): 0 sin hallazgos que bloqueen; 1 hay Critical con arreglo en paquetes de aplicacion;
# 2 uso invalido; 3 no se pudo escanear (docker no responde, imagen inexistente, error de Trivy o sin acceso a su base de datos).
# Borrar la cache: docker volume rm bury-trivy-cache
set -Eeuo pipefail

TRIVY_IMAGE='aquasec/trivy:0.70.0@sha256:be1190afcb28352bfddc4ddeb71470835d16462af68d310f9f4bca710961a41e'   # = ghcr.io/aquasecurity/trivy:0.70.0
GATE_FINDINGS_CODE=9   # codigo interno de Trivy para «hay hallazgos»: distinto del 1 que Trivy usa tambien para sus propios errores

IMAGE=""
REPORT=1
CACHE_VOLUME="bury-trivy-cache"

log() { echo "$(date -u +%Y-%m-%dT%H:%M:%SZ) [$1] ${*:2}"; }
fail() { local code=$1; shift; log ERROR "$*" >&2; exit "$code"; }
usage() { sed -n '2,16p' "$0"; }
while [[ $# -gt 0 ]]; do
  case "$1" in
    --image) [[ $# -ge 2 && -n "$2" ]] || fail 2 "--image requiere un valor"; IMAGE=$2; shift 2 ;;
    --cache-volume) [[ $# -ge 2 && -n "$2" ]] || fail 2 "--cache-volume requiere un valor"; CACHE_VOLUME=$2; shift 2 ;;
    --solo-compuerta) REPORT=0; shift ;;
    -h|--help) usage; exit 0 ;;
    *) fail 2 "argumento desconocido: $1 (ver --help)" ;;
  esac
done
[[ -n "$IMAGE" ]] || fail 2 "--image es obligatorio (p. ej. theburyproject/erp:20261226-0f8b354)"
[[ "$IMAGE" =~ ^[a-z0-9]([a-z0-9._-]*[a-z0-9])?(:[0-9]+)?(/[a-z0-9]([a-z0-9._-]*[a-z0-9])?)*(:[A-Za-z0-9_][A-Za-z0-9_.-]{0,127})?(@sha256:[0-9a-f]{64})?$ ]] \
  || fail 2 "--image invalida: '$IMAGE' (repo:tag o repo@sha256:...)"
[[ "$CACHE_VOLUME" =~ ^[A-Za-z0-9][A-Za-z0-9_.-]{0,63}$ ]] || fail 2 "--cache-volume invalido (nombre de volumen de Docker)"

command -v docker >/dev/null 2>&1 || fail 3 "falta el comando docker"
docker info >/dev/null 2>&1 || fail 3 "docker no responde (daemon detenido o sin permisos)"
docker image inspect "$IMAGE" >/dev/null 2>&1 || fail 3 "la imagen $IMAGE no existe en este equipo (se escanea la imagen local, no la de un registro)"

SOCK=/var/run/docker.sock
if [[ "${DOCKER_HOST:-}" == unix://* ]]; then SOCK=${DOCKER_HOST#unix://}
elif [[ -n "${DOCKER_HOST:-}" ]]; then fail 3 "DOCKER_HOST=$DOCKER_HOST no es un socket local: este script monta el socket de Docker en el contenedor de Trivy"; fi

trivy() { # trivy <argumentos de `trivy image`...> -> codigo de salida de Trivy
  docker run --rm \
    -v "$SOCK:/var/run/docker.sock:ro" \
    -v "$CACHE_VOLUME:/root/.cache/trivy" \
    "$TRIVY_IMAGE" image --cache-dir /root/.cache/trivy --image-src docker "$@"
}

log INFO "=== Trivy 0.70.0 sobre $IMAGE (cache: volumen $CACHE_VOLUME) ==="
if (( REPORT )); then
  log INFO "--- reporte completo Critical/High (no bloquea) ---"
  rc=0; trivy --format table --severity CRITICAL,HIGH --exit-code 0 "$IMAGE" || rc=$?
  (( rc == 0 )) || fail 3 "Trivy fallo en el reporte (codigo $rc): ver el mensaje anterior (sin Internet no puede descargar su base la primera vez)"
fi
log INFO "--- compuerta: Critical con arreglo disponible en paquetes de aplicacion ---"
rc=0; trivy --format table --pkg-types library --severity CRITICAL --ignore-unfixed --exit-code "$GATE_FINDINGS_CODE" "$IMAGE" || rc=$?
case "$rc" in
  0) log INFO "OK   compuerta superada: sin Critical con arreglo en paquetes de aplicacion"; exit 0 ;;
  "$GATE_FINDINGS_CODE") log ERROR "FAIL compuerta: hay Critical con arreglo en paquetes de aplicacion (ver la tabla); no instalar esta imagen" >&2; exit 1 ;;
  *) fail 3 "Trivy fallo en la compuerta (codigo $rc): ver el mensaje anterior" ;;
esac
