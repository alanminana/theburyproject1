#!/usr/bin/env bash
# Carga en el servidor un paquete de imagenes hecho con scripts/install/imagen-exportar.sh (H-08: no se compila en el servidor).
#
#   scripts/install/imagen-cargar.sh --dir <directorio del paquete>
#
# Pasos, en este orden:
#   1. lee manifiesto.txt y valida cada linea (formato, nombres de archivo sin rutas, una sola imagen del ERP)
#   2. verifica el sha256 de TODOS los archivos (contra el manifiesto y contra su .sha256) y la plataforma del servidor ANTES de cargar
#      nada: un archivo alterado o incompleto detiene todo sin tocar Docker
#   3. docker load de cada archivo. Las dependencias se exportan por digest y llegan sin nombre: se les pone la etiqueta
#      <repo>:bury-<digest> para que la referencia con digest de docker-compose.yml se resuelva sin Internet (almacen containerd, el de
#      Docker 29; con el almacen clasico eso no es posible y se informa)
#   4. comprueba que cada referencia exista con la identidad del manifiesto e imprime el comando de install.sh a usar
# Sin secretos: no lee ni escribe el .env. Codigos de salida (scripts/deploy/lib.sh): 0 ok, 1 uso invalido, 2 paquete invalido o alterado
# (no se cargo nada) o carga/verificacion fallida (el mensaje dice cual), 10 docker no disponible.
# shellcheck source=../deploy/lib.sh
source "$(dirname "${BASH_SOURCE[0]}")/../deploy/lib.sh"

DIR=""
usage() { sed -n '2,16p' "$0"; }
while [[ $# -gt 0 ]]; do
  case "$1" in
    --dir) [[ $# -ge 2 && -n "$2" ]] || die $EX_USAGE "--dir requiere un valor"; DIR=$2; shift 2 ;;
    -h|--help) usage; exit 0 ;;
    *) die $EX_USAGE "argumento desconocido: $1 (ver --help)" ;;
  esac
done
[[ -n "$DIR" ]] || die $EX_USAGE "--dir es obligatorio"
[[ -d "$DIR" ]] || die $EX_USAGE "no existe el directorio $DIR"
MANIFEST="$DIR/manifiesto.txt"
[[ -f "$MANIFEST" ]] || die $EX_IMAGE "no hay $MANIFEST: el paquete esta incompleto (imagen-exportar.sh lo escribe al final)"
for c in docker sha256sum; do command -v "$c" >/dev/null 2>&1 || die $EX_PREREQ "falta el comando: $c"; done

TAG_REF_RE='^[a-z0-9]([a-z0-9._-]*[a-z0-9])?(:[0-9]+)?(/[a-z0-9]([a-z0-9._-]*[a-z0-9])?)*:[A-Za-z0-9_][A-Za-z0-9_.-]{0,127}$'
DIGEST_REF_RE='^[a-z0-9]([a-z0-9._-]*[a-z0-9])?(:[0-9]+)?(/[a-z0-9]([a-z0-9._-]*[a-z0-9])?)*(:[A-Za-z0-9_][A-Za-z0-9_.-]{0,127})?@sha256:[0-9a-f]{64}$'
ID_RE='^sha256:[0-9a-f]{64}$'

# ---------------------------------------------------------------- 1. manifiesto
ROLES=() REFS=() IDS=() CFGS=() OCIS=() PLATS=() FILES=() SUMS=()
n=0 erp=0 bad=0
while IFS= read -r line || [[ -n "$line" ]]; do
  line=${line%$'\r'}
  [[ -z "${line//[[:space:]]/}" || "$line" == \#* ]] && continue
  n=$((n + 1))
  read -r rol ref id cfg oci plat file sum extra <<<"$line"
  err=""
  case "$rol" in
    erp) [[ "$ref" =~ $TAG_REF_RE ]] || err="referencia del ERP invalida"; erp=$((erp + 1)) ;;
    dep) [[ "$ref" =~ $DIGEST_REF_RE ]] || err="referencia de dependencia invalida (se espera repo@sha256:...)" ;;
    *) err="rol desconocido '$rol'" ;;
  esac
  [[ "$id" =~ $ID_RE && "$cfg" =~ $ID_RE ]] || err="${err:+$err; }id/config invalidos"
  [[ "$oci" == - || "$oci" =~ $ID_RE ]] || err="${err:+$err; }oci invalido"
  [[ "$plat" =~ ^[a-z0-9]+/[a-z0-9]+$ ]] || err="${err:+$err; }plataforma invalida"
  [[ "$file" =~ ^[A-Za-z0-9][A-Za-z0-9._-]*\.tar\.gz$ ]] || err="${err:+$err; }nombre de archivo invalido (sin rutas)"
  [[ "$sum" =~ ^[0-9a-f]{64}$ ]] || err="${err:+$err; }sha256 invalido"
  [[ -z "$extra" ]] || err="${err:+$err; }campos de mas"
  for f in ${FILES[@]+"${FILES[@]}"}; do [[ "$f" != "$file" ]] || err="${err:+$err; }archivo repetido"; done
  if [[ -n "$err" ]]; then log ERROR "FAIL manifiesto, linea $n: $err"; bad=1; continue; fi
  ROLES+=("$rol"); REFS+=("$ref"); IDS+=("$id"); CFGS+=("$cfg"); OCIS+=("$oci"); PLATS+=("$plat"); FILES+=("$file"); SUMS+=("$sum")
done <"$MANIFEST"
(( bad == 0 )) || die $EX_IMAGE "manifiesto invalido: no se cargo nada"
(( ${#FILES[@]} > 0 )) || die $EX_IMAGE "el manifiesto no lista imagenes: no se cargo nada"
(( erp == 1 )) || die $EX_IMAGE "el manifiesto debe tener exactamente una imagen del ERP (tiene $erp): no se cargo nada"

# ---------------------------------------------------------------- 2. integridad y plataforma, antes de cargar nada
log INFO "=== verificando ${#FILES[@]} archivo(s) de $DIR (sha256) antes de cargar ==="
for i in "${!FILES[@]}"; do
  f="$DIR/${FILES[$i]}"
  if [[ ! -f "$f" ]]; then log ERROR "FAIL falta ${FILES[$i]}"; bad=1; continue; fi
  side=$(head -n1 "$f.sha256" 2>/dev/null | tr -d '\r' || true)
  if [[ "$side" != "${SUMS[$i]}  ${FILES[$i]}" ]]; then log ERROR "FAIL ${FILES[$i]}.sha256 falta o no coincide con el manifiesto"; bad=1; fi
  got=$(sha256sum "$f" | awk '{print $1}')
  if [[ "$got" != "${SUMS[$i]}" ]]; then
    log ERROR "FAIL ${FILES[$i]}: sha256 ${got:0:12}... distinto del esperado ${SUMS[$i]:0:12}... (archivo alterado o copia incompleta)"; bad=1
  else
    log INFO "OK   ${FILES[$i]} (sha256 ${got:0:12})"
  fi
done
(( bad == 0 )) || die $EX_IMAGE "el paquete no paso la verificacion: no se cargo ninguna imagen. Volver a copiarlo (o exportarlo) y repetir"

docker info >/dev/null 2>&1 || die $EX_PREREQ "docker no responde (daemon detenido o sin permisos: grupo docker)"
SERVER_PLAT=$(docker version --format '{{.Server.Os}}/{{.Server.Arch}}' 2>/dev/null || true)
for i in "${!FILES[@]}"; do
  [[ "${PLATS[$i]}" == "$SERVER_PLAT" ]] || die $EX_IMAGE "${REFS[$i]} es ${PLATS[$i]} y este servidor es ${SERVER_PLAT:-desconocido}: no se cargo nada"
done
STORE=clasico
docker info --format '{{json .DriverStatus}}' 2>/dev/null | grep -q 'io.containerd.snapshotter' && STORE=containerd

# ---------------------------------------------------------------- 3. carga
id_matches() { [[ "$1" == "$2" || "$1" == "$3" || "$1" == "$4" ]]; }   # id_matches EFECTIVO ID CONFIG OCI
repo_of() { # repo_of REF -> repositorio sin etiqueta ni digest (respeta el puerto de un registro: host:5000/x:tag -> host:5000/x)
  local name=${1%@sha256:*} last
  last=${name##*/}
  if [[ "$last" == *:* ]]; then printf '%s' "${name%:*}"; else printf '%s' "$name"; fi
}
loaded=0
for i in "${!FILES[@]}"; do
  ref=${REFS[$i]}; file=${FILES[$i]}
  log INFO "cargando $file ($ref)"
  out=$(docker load -i "$DIR/$file" 2>&1) || die $EX_IMAGE "docker load fallo para $file (se cargaron $loaded de ${#FILES[@]}): $(tail -n1 <<<"$out")"
  loaded=$((loaded + 1))
  if [[ "${ROLES[$i]}" == dep ]] && ! image_exists_locally "$ref"; then
    lid=$(sed -nE 's/^Loaded image ID: (sha256:[0-9a-f]{64})$/\1/p' <<<"$out" | tail -n1)
    id_matches "$lid" "${IDS[$i]}" "${CFGS[$i]}" "${OCIS[$i]}" \
      || die $EX_IMAGE "docker load de $file no devolvio la imagen esperada (${lid:-sin id}): no se etiqueta"
    dg=${ref##*@sha256:}; tag="$(repo_of "$ref"):bury-${dg:0:12}"
    docker tag "$lid" "$tag" || die $EX_IMAGE "no se pudo etiquetar $lid como $tag"
    log INFO "  etiqueta $tag (para resolver $ref sin Internet)"
  fi
done

# ---------------------------------------------------------------- 4. verificacion
for i in "${!FILES[@]}"; do
  ref=${REFS[$i]}
  got=$(docker image inspect --format '{{.Id}}' "$ref" 2>/dev/null || true)
  if [[ -z "$got" ]]; then
    if [[ "${ROLES[$i]}" == dep && "$STORE" == clasico ]]; then
      log ERROR "FAIL $ref no se puede resolver sin Internet: este Docker usa el almacen de imagenes clasico, que al cargar no conserva el digest de registro; docker compose intentaria descargarla. Opciones: dar Internet al servidor para ese paso (docker pull $ref) o usar el almacen containerd (Docker 29, instalacion nueva)"
    else
      log ERROR "FAIL $ref no existe despues de cargar ${FILES[$i]}"
    fi
    bad=1; continue
  fi
  if id_matches "$got" "${IDS[$i]}" "${CFGS[$i]}" "${OCIS[$i]}"; then
    log INFO "OK   $ref (${got:7:12})"
  else
    log ERROR "FAIL $ref tiene la identidad ${got:7:12}, distinta de la del manifiesto (${IDS[$i]:7:12}): hay otra imagen con ese nombre"; bad=1
  fi
done
(( bad == 0 )) || die $EX_IMAGE "verificacion posterior a la carga fallida (ver arriba): no usar este paquete para instalar"

ERP_IMAGE_TAG=""
for i in "${!FILES[@]}"; do [[ "${ROLES[$i]}" == erp ]] && ERP_IMAGE_TAG=${REFS[$i]}; done
# La imagen y el clon del servidor deben ser del mismo commit (docker-compose.yml, Caddyfile y scripts). La etiqueta de install.sh
# termina en -<commit>[-dirty]: si el clon esta en otro, se avisa (no se cambia nada).
if [[ "$ERP_IMAGE_TAG" =~ -([0-9a-f]{7,40})(-dirty)?$ ]]; then
  img_sha=${BASH_REMATCH[1]}
  head_sha=$(git -C "$REPO_DIR" rev-parse HEAD 2>/dev/null || true)
  if [[ -n "$head_sha" && "$head_sha" != "$img_sha"* ]]; then
    log WARN "el clon esta en ${head_sha:0:12} y la imagen es del commit $img_sha: antes de instalar, poner el clon en ese commit (git fetch && git checkout $img_sha)"
  fi
fi

log INFO "=== ${#FILES[@]} imagen(es) cargada(s) y verificada(s) (almacen $STORE) ==="
echo
echo "Imagen del ERP lista: $ERP_IMAGE_TAG. Desde el clon del repositorio:"
echo "  instalacion nueva:  bash scripts/install/install.sh --image $ERP_IMAGE_TAG --admin-email <correo> --schedule --yes"
echo "  actualizacion:      bash scripts/install/install.sh --image $ERP_IMAGE_TAG --yes"
echo "(sin --domain, la instalacion nueva usa la IP de este servidor; con --image no se compila nada)"
