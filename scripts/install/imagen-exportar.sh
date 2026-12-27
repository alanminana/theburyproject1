#!/usr/bin/env bash
# Exporta la imagen del ERP (y con --con-dependencias, las imagenes fijadas por digest en los archivos Compose) a archivos .tar.gz con su
# sha256 y un manifiesto, para llevarlas al servidor sin compilar alli ni depender de Internet (H-08). Se ejecuta en la PC con Docker donde
# se construyo la imagen; en el servidor: scripts/install/imagen-cargar.sh --dir <dir> y despues install.sh --image <tag>.
#
#   scripts/install/imagen-exportar.sh --image theburyproject/erp:<fecha>-<commit> --out <dir> [--con-dependencias] [--compose-file F ...]
#
#   --image             imagen ya construida en esta PC, por etiqueta (repo:tag; no por digest: la etiqueta es la que usa install.sh)
#   --out               directorio de salida: se crea; si ya existe debe estar vacio (nunca se pisa ni se mezcla un paquete anterior)
#   --con-dependencias  agrega las imagenes fijadas por digest (@sha256:) de docker-compose.yml y docker-compose.offsite-disk.yml
#                       (SQL Server, Caddy, alpine, rclone). Las que falten en esta PC se descargan por su digest.
#   --compose-file F    reemplaza esa lista de archivos Compose (repetible; p. ej. sumar docker-compose.monitoring.yml)
#
# Deja en <dir>: <imagen>.tar.gz, <imagen>.tar.gz.sha256 (formato de sha256sum) y manifiesto.txt, una linea por imagen:
#   rol referencia id config oci plataforma archivo sha256      (rol: erp | dep; id/config/oci: identidades de la imagen)
# Solo contiene imagenes: ningun .env ni secreto. Un fallo a mitad de camino no deja manifiesto (imagen-cargar.sh lo rechaza).
# Codigos de salida (scripts/deploy/lib.sh): 0 ok, 1 uso invalido, 2 imagen inexistente o exportacion fallida, 10 docker no disponible.
# shellcheck source=../deploy/lib.sh
source "$(dirname "${BASH_SOURCE[0]}")/../deploy/lib.sh"

IMAGE=""
OUT=""
WITH_DEPS=0
COMPOSE_FILES=()

usage() { sed -n '2,19p' "$0"; }
need_value() { [[ $# -ge 2 && -n "$2" ]] || die $EX_USAGE "$1 requiere un valor (ver --help)"; }
while [[ $# -gt 0 ]]; do
  case "$1" in
    --image) need_value "$@"; IMAGE=$2; shift 2 ;;
    --out) need_value "$@"; OUT=$2; shift 2 ;;
    --con-dependencias) WITH_DEPS=1; shift ;;
    --compose-file) need_value "$@"; COMPOSE_FILES+=("$2"); shift 2 ;;
    -h|--help) usage; exit 0 ;;
    *) die $EX_USAGE "argumento desconocido: $1 (ver --help)" ;;
  esac
done

# referencia por etiqueta: [registro[:puerto]/]ruta:tag, sin digest
TAG_REF_RE='^[a-z0-9]([a-z0-9._-]*[a-z0-9])?(:[0-9]+)?(/[a-z0-9]([a-z0-9._-]*[a-z0-9])?)*:[A-Za-z0-9_][A-Za-z0-9_.-]{0,127}$'
DIGEST_REF_RE='^[a-z0-9]([a-z0-9._-]*[a-z0-9])?(:[0-9]+)?(/[a-z0-9]([a-z0-9._-]*[a-z0-9])?)*(:[A-Za-z0-9_][A-Za-z0-9_.-]{0,127})?@sha256:[0-9a-f]{64}$'
[[ -n "$IMAGE" ]] || die $EX_USAGE "--image es obligatorio (p. ej. theburyproject/erp:20261226-0f8b354)"
[[ "$IMAGE" =~ $TAG_REF_RE ]] || die $EX_USAGE "--image debe ser repo:tag (sin digest): '$IMAGE'"
[[ -n "$OUT" ]] || die $EX_USAGE "--out es obligatorio"
if [[ -e "$OUT" ]]; then
  [[ -d "$OUT" ]] || die $EX_USAGE "--out existe y no es un directorio: $OUT"
  [[ -z "$(ls -A "$OUT")" ]] || die $EX_USAGE "--out no esta vacio: $OUT (usar un directorio nuevo; nunca se pisa un paquete anterior)"
fi
if (( ${#COMPOSE_FILES[@]} > 0 )); then
  (( WITH_DEPS )) || die $EX_USAGE "--compose-file solo tiene sentido con --con-dependencias"
  for f in "${COMPOSE_FILES[@]}"; do [[ -f "$f" ]] || die $EX_USAGE "no existe el archivo Compose: $f"; done
else
  for f in "$REPO_DIR/docker-compose.yml" "$REPO_DIR/docker-compose.offsite-disk.yml"; do [[ -f "$f" ]] && COMPOSE_FILES+=("$f"); done
fi

for c in docker gzip sha256sum tar; do command -v "$c" >/dev/null 2>&1 || die $EX_PREREQ "falta el comando: $c"; done
docker info >/dev/null 2>&1 || die $EX_PREREQ "docker no responde (daemon detenido o sin permisos)"
image_exists_locally "$IMAGE" || die $EX_IMAGE "la imagen $IMAGE no existe en esta PC (construirla: docker build -t $IMAGE .)"

# deps_from_compose ARCHIVO... -> referencias image: con digest, sin repetir (las de variables, como ${ERP_IMAGE}, no llevan digest)
deps_from_compose() {
  sed -nE "s/^[[:space:]]*image:[[:space:]]*[\"']?([^\"'[:space:]#]+@sha256:[0-9a-f]{64})[\"']?([[:space:]].*)?$/\1/p" "$@" | awk '!seen[$0]++'
}
platform_of() { docker image inspect --format '{{.Os}}/{{.Architecture}}' "$1" 2>/dev/null; }
file_for() { # file_for REF -> nombre de archivo sin rutas: '/' y ':' pasan a '_'; las dependencias llevan 12 caracteres del digest
  local ref=$1 name dg
  if [[ "$ref" == *@sha256:* ]]; then dg=${ref##*@sha256:}; name="${ref%@sha256:*}_${dg:0:12}"; else name=$ref; fi
  printf '%s.tar.gz' "$(tr '/:' '__' <<<"$name")"
}

DEPS=()
if (( WITH_DEPS )); then
  mapfile -t DEPS < <(deps_from_compose "${COMPOSE_FILES[@]}")
  (( ${#DEPS[@]} > 0 )) || die $EX_USAGE "no se encontraron imagenes fijadas por digest en: ${COMPOSE_FILES[*]}"
  for d in "${DEPS[@]}"; do [[ "$d" =~ $DIGEST_REF_RE ]] || die $EX_USAGE "referencia con formato inesperado en Compose: $d"; done
fi

PLATFORM=$(platform_of "$IMAGE")
for d in ${DEPS[@]+"${DEPS[@]}"}; do
  if ! image_exists_locally "$d"; then
    log INFO "descargando $d (fijada por digest en Compose)"
    docker pull --platform "$PLATFORM" "$d" >/dev/null || die $EX_IMAGE "no se pudo descargar $d"
  fi
  [[ "$(platform_of "$d")" == "$PLATFORM" ]] || die $EX_IMAGE "$d es $(platform_of "$d") y la imagen del ERP es $PLATFORM: el servidor no podria usarlas juntas"
done

mkdir -p "$OUT" || die $EX_USAGE "no se pudo crear $OUT"
OUT=$(cd "$OUT" && pwd)
cleanup() { rm -f "$OUT"/.*.partial "$OUT"/.*.partial.why 2>/dev/null || true; }
trap cleanup EXIT
trap 'log ERROR "interrumpido: el paquete en $OUT queda incompleto (sin manifiesto)"; exit $EX_INTERRUPTED' INT TERM

# archive_identity ARCHIVO.tar.gz -> imprime "<config> <oci|->": las identidades que no dependen del almacen de imagenes del servidor (la config
# de manifest.json y el manifiesto OCI de index.json). Antes exige que el archivo sea autosuficiente: la config y TODAS las capas que lista
# manifest.json tienen que estar adentro. `docker save` puede salir 0 con solo el manifiesto si la copia local de la imagen no tiene su
# contenido (visto con SQL Server en Docker Desktop: 6 KB en vez de ~480 MB); sin esta comprobacion el error recien aparece en el servidor.
# Si falta algo, lo explica en stderr y sale 1. Descomprime el archivo dos veces: tambien prueba que el gzip es valido.
archive_identity() {
  local f=$1 meta members refs r cfg oci missing=0 total
  members=$(gzip -dc "$f" | tar -tf - 2>/dev/null | sed 's#^\./##') || { echo "no es un tar.gz valido" >&2; return 1; }
  meta=$(mktemp -d)
  gzip -dc "$f" | tar -xf - -C "$meta" manifest.json index.json 2>/dev/null || true
  refs=$(grep -oE '"(blobs/sha256/[0-9a-f]{64}|[0-9a-f]{64}\.json|[0-9a-f]{64}/layer\.tar)"' "$meta/manifest.json" 2>/dev/null | tr -d '"' | sort -u || true)
  cfg=$(grep -oE '"Config":"[^"]*"' "$meta/manifest.json" 2>/dev/null | head -n1 | grep -oE '[0-9a-f]{64}' | head -n1 || true)
  oci=$(grep -oE '"digest":"sha256:[0-9a-f]{64}"' "$meta/index.json" 2>/dev/null | head -n1 | grep -oE '[0-9a-f]{64}' || true)
  rm -rf "$meta"
  [[ -n "$cfg" && -n "$refs" ]] || { echo "sin manifest.json legible (config y capas)" >&2; return 1; }
  total=$(wc -l <<<"$refs")
  while IFS= read -r r; do grep -qxF "$r" <<<"$members" || missing=$((missing + 1)); done <<<"$refs"
  (( missing == 0 )) || { echo "incompleto: faltan $missing de $total blobs (config y capas) dentro del archivo" >&2; return 1; }
  printf 'sha256:%s %s\n' "$cfg" "${oci:+sha256:}${oci:--}"
}

MANIFEST_LINES=()
export_one() { # export_one ROL REF
  local rol=$1 ref=$2 file part id ids why sum
  file=$(file_for "$ref"); part="$OUT/.$file.partial"
  [[ ! -e "$OUT/$file" ]] || die $EX_IMAGE "dos imagenes darian el mismo archivo ($file)"
  id=$(docker image inspect --format '{{.Id}}' "$ref") || die $EX_IMAGE "no se pudo leer la identidad de $ref"
  log INFO "exportando $ref -> $file"
  docker save "$ref" | gzip -c >"$part" || die $EX_IMAGE "docker save/gzip fallo para $ref (revisar espacio libre en $OUT)"
  if ! ids=$(archive_identity "$part" 2>"$part.why"); then
    why=$(cat "$part.why" 2>/dev/null); rm -f "$part.why"
    die $EX_IMAGE "el archivo exportado de $ref no sirve ($why): la copia local de esa imagen no tiene todo su contenido. Volver a descargarla en esta PC (docker image rm $ref && docker pull $ref, si ningun contenedor la usa) o exportar desde otro equipo, y repetir con un --out nuevo"
  fi
  rm -f "$part.why"
  mv -f "$part" "$OUT/$file"
  sum=$(sha256sum "$OUT/$file" | awk '{print $1}')
  printf '%s  %s\n' "$sum" "$file" >"$OUT/$file.sha256"
  MANIFEST_LINES+=("$rol $ref $id $ids $(platform_of "$ref") $file $sum")
  log INFO "OK   $file ($(du -h "$OUT/$file" | cut -f1), sha256 ${sum:0:12})"
}

STORE=clasico
docker info --format '{{json .DriverStatus}}' 2>/dev/null | grep -q 'io.containerd.snapshotter' && STORE=containerd
log INFO "=== exportar: $IMAGE ($PLATFORM) -> $OUT; dependencias: ${#DEPS[@]} ==="
export_one erp "$IMAGE"
for d in ${DEPS[@]+"${DEPS[@]}"}; do export_one dep "$d"; done

{
  echo "# Paquete de imagenes de TheBuryProject (scripts/install/imagen-exportar.sh). Cargar con: scripts/install/imagen-cargar.sh --dir <este directorio>"
  echo "# creado=$(date -u +%Y-%m-%dT%H:%M:%SZ) docker=$(docker version --format '{{.Server.Version}}' 2>/dev/null || echo '?') almacen=$STORE"
  echo "# rol referencia id config oci plataforma archivo sha256"
  printf '%s\n' "${MANIFEST_LINES[@]}"
} >"$OUT/.manifiesto.txt.partial"
mv -f "$OUT/.manifiesto.txt.partial" "$OUT/manifiesto.txt"

log INFO "=== paquete listo: $OUT ($(du -sh "$OUT" | cut -f1), ${#MANIFEST_LINES[@]} imagen(es)) ==="
echo
echo "Llevar el directorio completo al servidor (p. ej. en un disco USB) y alli, desde el clon del repositorio:"
echo "  bash scripts/install/imagen-cargar.sh --dir <ruta del directorio en el servidor>"
echo "imagen-cargar.sh verifica los sha256 antes de cargar e indica el comando de install.sh (--image $IMAGE)."
