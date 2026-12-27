#!/usr/bin/env bash
# H-08: transporte de imagenes con Docker REAL (imagen-exportar.sh -> archivos -> imagen-cargar.sh).
# Exporta una imagen chica con etiqueta de prueba y una dependencia «por digest» (como las de docker-compose.yml) desde un Compose de prueba;
# altera un byte y comprueba que imagen-cargar.sh se niega ANTES de cargar nada; despues, el camino feliz y la repeticion.
# Solo crea etiquetas buryimg-test/* sobre la imagen alpine fijada en docker-compose.yml (la descarga si falta) y las borra al terminar:
# nunca borra la imagen alpine ni otra que no haya creado.
#   bash scripts/install/test-imagen.sh        (exit 0 = todo OK; 2 = sin docker)
set -uo pipefail
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO="$(cd "$HERE/../.." && pwd)"
EXP="$HERE/imagen-exportar.sh"
LOAD="$HERE/imagen-cargar.sh"
PASS=0 FAIL=0
ok()   { PASS=$((PASS+1)); echo "PASS $1"; }
bad()  { FAIL=$((FAIL+1)); echo "FAIL $1"; }
check() { local name=$1; shift; if "$@"; then ok "$name"; else bad "$name"; fi; }

for s in "$EXP" "$LOAD" "${BASH_SOURCE[0]}"; do check "bash -n $(basename "$s")" bash -n "$s"; done
docker info >/dev/null 2>&1 || { echo "SKIP: docker no responde (esta prueba necesita Docker real)"; exit 2; }

ALPINE=$(grep -oE 'alpine:3@sha256:[0-9a-f]{64}' "$REPO/docker-compose.yml" | head -n1)
[[ -n "$ALPINE" ]] || { echo "FAIL no se encontro la imagen alpine fijada en docker-compose.yml"; exit 1; }
docker image inspect "$ALPINE" >/dev/null 2>&1 || docker pull -q "$ALPINE" >/dev/null || { echo "SKIP: no se pudo descargar $ALPINE"; exit 2; }
ALPINE_ID=$(docker image inspect --format '{{.Id}}' "$ALPINE")
DIG=${ALPINE##*@sha256:}
STORE=clasico
docker info --format '{{json .DriverStatus}}' 2>/dev/null | grep -q 'io.containerd.snapshotter' && STORE=containerd

RUN="t$(date +%s)$$"
ERP="buryimg-test/erp:$RUN"
if [[ "$STORE" == containerd ]]; then
  # Dependencia propia y borrable: con el almacen containerd, repo:tag@sha256 se resuelve por una imagen del mismo repositorio con ese digest.
  DEP_TAG="buryimg-test/dep:$RUN"; DEP_REF="$DEP_TAG@sha256:$DIG"; BURY_TAG="buryimg-test/dep:bury-${DIG:0:12}"
else
  # Almacen clasico: una referencia con digest solo existe si se descargo del registro; se usa la alpine real (no se borra nunca).
  DEP_TAG=""; DEP_REF="$ALPINE"; BURY_TAG=""
fi
T=$(mktemp -d)
cleanup() {
  local r
  for r in "$ERP" "$DEP_TAG" "$BURY_TAG"; do [[ -n "$r" ]] && docker rmi "$r" >/dev/null 2>&1; done
  rm -rf "$T"
}
trap cleanup EXIT
present() { docker image inspect "$1" >/dev/null 2>&1; }
echo "almacen de imagenes: $STORE; prueba $RUN"

docker tag "$ALPINE" "$ERP" || { echo "FAIL no se pudo crear la etiqueta de prueba"; exit 1; }
[[ -z "$DEP_TAG" ]] || docker tag "$ALPINE" "$DEP_TAG"
printf 'services:\n  dep:\n    image: %s\n  erp:\n    image: ${ERP_IMAGE:-theburyproject/erp:local}\n' "$DEP_REF" >"$T/compose.yml"

# --- uso invalido ------------------------------------------------------------------------------------------------------------
bash "$EXP" --out "$T/x" >/dev/null 2>&1; check "exportar sin --image -> rc 1" test $? = 1
bash "$EXP" --image "$ALPINE" --out "$T/x" >/dev/null 2>&1; check "exportar rechaza una referencia por digest como imagen del ERP" test $? = 1
mkdir -p "$T/lleno"; : >"$T/lleno/otro"
bash "$EXP" --image "$ERP" --out "$T/lleno" >/dev/null 2>&1; check "exportar no escribe en un --out con contenido (rc 1)" test $? = 1 -a "$(ls "$T/lleno")" = otro
bash "$EXP" --image buryimg-test/no-existe:x --out "$T/x" >/dev/null 2>&1; check "exportar imagen inexistente -> rc 2" test $? = 2
bash "$LOAD" >/dev/null 2>&1; check "cargar sin --dir -> rc 1" test $? = 1

# --- exportar ----------------------------------------------------------------------------------------------------------------
t0=$(date +%s)
bash "$EXP" --image "$ERP" --out "$T/pkg" --con-dependencias --compose-file "$T/compose.yml" >"$T/exp.out" 2>&1; rc=$?
check "exportar con dependencias (rc 0, $(( $(date +%s) - t0 )) s)" test "$rc" = 0
[[ $rc == 0 ]] || tail -5 "$T/exp.out"
check "paquete: 2 .tar.gz, 2 .sha256 y manifiesto" bash -c 'cd "$1" && [[ $(ls *.tar.gz | wc -l) == 2 && $(ls *.tar.gz.sha256 | wc -l) == 2 && -s manifiesto.txt ]]' _ "$T/pkg"
check "los .sha256 verifican con sha256sum -c" bash -c 'cd "$1" && sha256sum -c --quiet ./*.sha256' _ "$T/pkg"
check "manifiesto: una linea erp y una dep con la referencia de Compose" bash -c 'grep -q "^erp $2 " "$1" && grep -q "^dep $3 " "$1" && [[ $(grep -vc "^#" "$1") == 2 ]]' _ "$T/pkg/manifiesto.txt" "$ERP" "$DEP_REF"
check "sin archivos temporales en el paquete" bash -c '[[ -z $(ls -A "$1" | grep partial) ]]' _ "$T/pkg"

# fuera de la PC: se quitan las etiquetas de prueba para simular el servidor (la alpine sigue: solo se borran nombres)
docker rmi "$ERP" >/dev/null 2>&1; [[ -z "$DEP_TAG" ]] || docker rmi "$DEP_TAG" >/dev/null 2>&1
check "simulacion de servidor: la imagen del ERP de prueba no existe" bash -c '! docker image inspect "$1" >/dev/null 2>&1' _ "$ERP"
if [[ "$STORE" == containerd ]]; then check "simulacion de servidor: la dependencia por digest no se resuelve" bash -c '! docker image inspect "$1" >/dev/null 2>&1' _ "$DEP_REF"; fi

# --- alterado: un byte de la dependencia (la segunda linea) -> no se carga NINGUNA ----------------------------------------------
flip() { python3 -c 'import sys;p=sys.argv[1];b=bytearray(open(p,"rb").read());i=len(b)//2;b[i]^=0xFF;open(p,"wb").write(b)' "$1"; }
cp -r "$T/pkg" "$T/alterado"
depfile=$(awk '$1=="dep"{print $7}' "$T/alterado/manifiesto.txt")
flip "$T/alterado/$depfile"
bash "$LOAD" --dir "$T/alterado" >"$T/alt.out" 2>&1; rc=$?
check "byte alterado en la dependencia -> rc 2" test "$rc" = 2
check "byte alterado -> el mensaje nombra el archivo y el sha256" grep -q "FAIL $depfile: sha256" "$T/alt.out"
check "byte alterado -> la imagen del ERP (archivo intacto) tampoco se cargo" bash -c '! docker image inspect "$1" >/dev/null 2>&1' _ "$ERP"
if [[ "$STORE" == containerd ]]; then check "byte alterado -> la dependencia no se cargo" bash -c '! docker image inspect "$1" >/dev/null 2>&1' _ "$DEP_REF"; fi

# --- .sha256 que no coincide con el manifiesto, nombre con ruta y otra plataforma: tampoco se carga nada -----------------------------
cp -r "$T/pkg" "$T/side"; erpfile=$(awk '$1=="erp"{print $7}' "$T/side/manifiesto.txt")
printf '%064d  %s\n' 0 "$erpfile" >"$T/side/$erpfile.sha256"
bash "$LOAD" --dir "$T/side" >"$T/side.out" 2>&1; rc=$?
check ".sha256 distinto del manifiesto -> rc 2 y nada cargado" bash -c '[[ $1 == 2 ]] && ! docker image inspect "$2" >/dev/null 2>&1' _ "$rc" "$ERP"
cp -r "$T/pkg" "$T/ruta"; sed -i "s#^erp \(.*\) $erpfile #erp \1 ../$erpfile #" "$T/ruta/manifiesto.txt"
bash "$LOAD" --dir "$T/ruta" >"$T/ruta.out" 2>&1; rc=$?
check "archivo con ruta (../) en el manifiesto -> rc 2" bash -c '[[ $1 == 2 ]] && grep -q "nombre de archivo invalido" "$2"' _ "$rc" "$T/ruta.out"
cp -r "$T/pkg" "$T/plat"; sed -i -E 's# linux/[a-z0-9]+ # linux/plataformaajena #' "$T/plat/manifiesto.txt"
bash "$LOAD" --dir "$T/plat" >"$T/plat.out" 2>&1; rc=$?
check "plataforma distinta a la del servidor -> rc 2 y nada cargado" bash -c '[[ $1 == 2 ]] && grep -q "linux/plataformaajena" "$2" && ! docker image inspect "$3" >/dev/null 2>&1' _ "$rc" "$T/plat.out" "$ERP"

# --- camino feliz ------------------------------------------------------------------------------------------------------------
t0=$(date +%s)
bash "$LOAD" --dir "$T/pkg" >"$T/ok.out" 2>&1; rc=$?
check "cargar el paquete integro (rc 0, $(( $(date +%s) - t0 )) s)" test "$rc" = 0
[[ $rc == 0 ]] || tail -8 "$T/ok.out"
check "la imagen del ERP existe con la identidad exportada" test "$(docker image inspect --format '{{.Id}}' "$ERP" 2>/dev/null)" = "$ALPINE_ID"
check "la referencia con digest de Compose se resuelve sin Internet" present "$DEP_REF"
if [[ "$STORE" == containerd ]]; then check "la dependencia recibio la etiqueta $BURY_TAG" present "$BURY_TAG"; fi
check "imprime el comando install.sh --image con la etiqueta" grep -qF "install.sh --image $ERP " "$T/ok.out"
bash "$LOAD" --dir "$T/pkg" >/dev/null 2>&1; check "cargar dos veces es idempotente (rc 0)" test $? = 0

echo
echo "imagen tests: $PASS PASS, $FAIL FAIL (almacen $STORE)"
(( FAIL == 0 ))
