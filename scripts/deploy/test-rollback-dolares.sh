#!/usr/bin/env bash
# Prueba de la guarda de dolares de rollback.sh (A10, T5) SIN docker, SIN base y sin tocar nada: la decision, la lectura de la etiqueta y de la huella
# se ejercitan con dobles de `docker` y `dc`. Uso: bash scripts/deploy/test-rollback-dolares.sh
# shellcheck source=lib.sh
source "$(dirname "${BASH_SOURCE[0]}")/lib.sh"
set +e   # las pruebas comprueban codigos de salida; no queremos abortar en la primera

FALLAS=0
ok()   { echo "ok   - $1"; }
falla(){ echo "FALLA - $1"; FALLAS=$((FALLAS+1)); }
espera() { # espera <descripcion> <codigo_esperado> <comando...>
  local desc=$1 esperado=$2; shift 2
  "$@" >/dev/null 2>&1; local rc=$?
  if [[ $rc -eq $esperado ]]; then ok "$desc"; else falla "$desc (se esperaba $esperado y salio $rc)"; fi
}

# ---------------------------------------------------------------- decision pura
espera "sin dolares en la base: se permite aunque la imagen no declare soporte"      0 decidir_rollback_dolares 0 0
espera "con dolares y la imagen declara soporte: se permite"                          0 decidir_rollback_dolares 1 14
espera "con dolares y la imagen NO declara soporte: se rechaza"                       1 decidir_rollback_dolares 0 14
espera "con 1 solo registro en dolares y sin soporte: se rechaza"                     1 decidir_rollback_dolares 0 1
espera "no se pudo consultar la base y sin soporte: se rechaza (falla cerrado)"       1 decidir_rollback_dolares 0 ERROR
espera "no se pudo consultar la base pero la imagen declara soporte: se permite"      0 decidir_rollback_dolares 1 ERROR
espera "total vacio se trata como error y rechaza"                                    1 decidir_rollback_dolares 0 ""
motivo=$(decidir_rollback_dolares 0 14); [[ "$motivo" == *"14 registro(s) en dolares"* && "$motivo" == *"$DP_LABEL_DOLARES"* ]] \
  && ok "el motivo nombra la cantidad y la etiqueta" || falla "el motivo no es claro: $motivo"

# ---------------------------------------------------------------- etiqueta de imagen (doble de docker)
ETIQUETA=""
docker() { # docker image inspect --format <fmt> <imagen>
  [[ "$1 $2" == "image inspect" ]] || return 1
  printf '%s\n' "$ETIQUETA"
}
ETIQUETA="2";            espera "etiqueta 2 (permisos de dolares): la imagen soporta dolares" 0 imagen_soporta_dolares img:nueva
ETIQUETA="3";            espera "etiqueta 3 (versiones futuras): soporta"                  0 imagen_soporta_dolares img:nueva
ETIQUETA="1";            espera "etiqueta 1 (A10, autorizacion general): ya no alcanza"     1 imagen_soporta_dolares img:a10
ETIQUETA="0";            espera "etiqueta 0: no soporta"                                   1 imagen_soporta_dolares img:vieja
ETIQUETA="<no value>";   espera "sin etiqueta: no soporta"                                 1 imagen_soporta_dolares img:vieja
ETIQUETA="";             espera "etiqueta vacia: no soporta"                               1 imagen_soporta_dolares img:vieja
ETIQUETA="si";           espera "etiqueta no numerica: no soporta"                         1 imagen_soporta_dolares img:vieja

# ---------------------------------------------------------------- guarda completa (doble de dc que devuelve la huella)
HUELLA=""
dc() { # dc exec -T db bash -c '...' <base>   (la entrada es el SQL)
  cat >/dev/null
  [[ -n "$HUELLA" ]] || return 1
  printf '%b' "$HUELLA"
}
CON_DOLARES='creditos-en-dolares|4\nventas-en-dolares|5\ncobros-en-dolares|0\nTOTAL|9\n'
SIN_DOLARES='creditos-en-dolares|0\nventas-en-dolares|0\nTOTAL|0\n'
CAJA_USD='fondos-caja-dolares|1\nmovimientos-caja-dolares|2\ncobros-dolares-pendientes|1\nTOTAL|4\n'
log() { :; }   # silencia el registro: lo que importa es el codigo de salida

ETIQUETA="<no value>"; HUELLA="$CON_DOLARES"; espera "guarda: base con dolares + imagen vieja -> rechaza"            1 guarda_rollback_dolares img:vieja TheBuryProjectDb
ETIQUETA="2";          HUELLA="$CON_DOLARES"; espera "guarda: base con dolares + imagen nueva -> permite"           0 guarda_rollback_dolares img:nueva TheBuryProjectDb
ETIQUETA="1";          HUELLA="$CON_DOLARES"; espera "guarda: base con dolares + imagen A10 (soporte 1) -> rechaza"  1 guarda_rollback_dolares img:a10 TheBuryProjectDb
ETIQUETA="1";          HUELLA="$CAJA_USD";    espera "guarda: solo fondo y movimientos de caja en dolares + imagen A10 -> rechaza" 1 guarda_rollback_dolares img:a10 TheBuryProjectDb
ETIQUETA="1";          HUELLA="$SIN_DOLARES"; espera "guarda: base sin dolares + imagen A10 -> permite (rollback normal)" 0 guarda_rollback_dolares img:a10 TheBuryProjectDb
ETIQUETA="1";          HUELLA="";             espera "guarda: no se pudo consultar + imagen A10 -> rechaza"          1 guarda_rollback_dolares img:a10 TheBuryProjectDb
ETIQUETA="<no value>"; HUELLA="$SIN_DOLARES"; espera "guarda: base sin dolares + imagen vieja -> permite"           0 guarda_rollback_dolares img:vieja TheBuryProjectDb
ETIQUETA="<no value>"; HUELLA="";             espera "guarda: no se pudo consultar + imagen vieja -> rechaza"        1 guarda_rollback_dolares img:vieja TheBuryProjectDb
ETIQUETA="2";          HUELLA="";             espera "guarda: no se pudo consultar + imagen nueva -> permite"        0 guarda_rollback_dolares img:nueva TheBuryProjectDb
ETIQUETA="<no value>"; HUELLA='basura|x\n';   espera "guarda: respuesta sin TOTAL numerico + imagen vieja -> rechaza" 1 guarda_rollback_dolares img:vieja TheBuryProjectDb
ETIQUETA="<no value>"; HUELLA="$SIN_DOLARES"; espera "guarda: nombre de base invalido -> rechaza (no se interpola en SQL)" 1 guarda_rollback_dolares img:vieja 'x; DROP DATABASE y'

# ---------------------------------------------------------------- contrato del repositorio
raiz="$REPO_DIR"
grep -q "com.theburyproject.dolares.soporte=\"$DP_SOPORTE_DOLARES_MINIMO\"" "$raiz/Dockerfile" && ok "el Dockerfile declara la etiqueta de soporte de dolares con el minimo vigente" || falla "el Dockerfile no declara la etiqueta con el minimo vigente"
for senal in fondos-caja-dolares cobros-dolares-pendientes arqueos-caja-dolares movimientos-caja-dolares; do
  grep -q "N'$senal'" "$raiz/scripts/sql/dolarizacion-detectar-operaciones.sql" && ok "el SQL de deteccion cuenta $senal" || falla "el SQL de deteccion no cuenta $senal"
done
grep -q 'guarda_rollback_dolares' "$raiz/scripts/deploy/rollback.sh" && ok "rollback.sh invoca la guarda" || falla "rollback.sh no invoca la guarda"
# La guarda va DESPUES de tomar el lock y de detener app (nadie escribe mientras se cuenta) y ANTES de sustituir la imagen; si rechaza, se
# restaura la app actual. No hay bandera que la saltee.
r="$raiz/scripts/deploy/rollback.sh"
linea_lock=$(grep -n '^acquire_lock' "$r" | head -1 | cut -d: -f1)
linea_stop=$(grep -n 'dc stop -t 30 app' "$r" | head -1 | cut -d: -f1)
linea_guarda=$(grep -n '^if ! guarda_rollback_dolares' "$r" | head -1 | cut -d: -f1)
linea_export=$(grep -n '^export ERP_IMAGE="\$TO_IMAGE"' "$r" | head -1 | cut -d: -f1)
linea_up=$(grep -n 'dc up -d --no-deps app || die' "$r" | head -1 | cut -d: -f1)
(( linea_lock > 0 && linea_lock < linea_stop && linea_stop < linea_guarda && linea_guarda < linea_export && linea_export < linea_up ))   && ok "la guarda corre con el lock tomado y la app detenida, antes de sustituir la imagen" || falla "orden incorrecto en rollback.sh"
bloque=$(sed -n "${linea_guarda},$((linea_export - 1))p" "$r")
grep -q 'dc up -d --no-deps app' <<<"$bloque" && grep -q 'EX_ROLLBACK_REJECTED' <<<"$bloque"   && ok "si la guarda rechaza, se vuelve a levantar la app actual y se sale con rechazo" || falla "el rechazo no restaura la app actual"
grep -q 'RUNNING_IMAGE=.*docker inspect' "$r" && grep -q 'RESTORE_IMAGE=\${RUNNING_IMAGE:-' "$r"   && ok "al rechazar se restaura la imagen que corria (no la del registro, que puede estar desactualizada)" || falla "el rechazo no restaura la imagen en ejecucion"
grep -qiE -- '--(force|skip|forzar|omitir)[a-z-]*dolares' "$raiz/scripts/deploy/rollback.sh" && falla "rollback.sh ofrece una bandera para saltear la guarda" || ok "rollback.sh no ofrece bandera para saltear la guarda"
[[ -f "$raiz/scripts/sql/dolarizacion-detectar-operaciones.sql" ]] && ok "existe el SQL de deteccion" || falla "falta el SQL de deteccion"
grep -qi 'DELETE\|UPDATE\|INSERT [^@]\|DROP\|ALTER\|TRUNCATE' "$raiz/scripts/sql/dolarizacion-detectar-operaciones.sql" && falla "el SQL de deteccion no es de solo lectura" || ok "el SQL de deteccion es de solo lectura"

echo
if (( FALLAS == 0 )); then echo "TODO OK"; exit 0; else echo "$FALLAS falla(s)"; exit 1; fi
