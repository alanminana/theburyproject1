#!/usr/bin/env bash
# dotenv_val (scripts/lib/dotenv.sh) contra lo que lee Docker Compose. Los valores esperados se midieron con `docker compose config`
# (Compose 5.3.1, 2026-12-18) sobre estos mismos .env sinteticos; si Compose cambia su lectura, volver a medir antes de tocar esto.
# Sin docker. Uso: bash scripts/lib/test-dotenv.sh
set -u
# shellcheck source=dotenv.sh
source "$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/dotenv.sh"
T="$(mktemp -d)"; trap 'rm -rf "$T"' EXIT
PASS=0; FAIL=0

# caso <descripcion> <contenido del .env (printf %b)> <valor esperado de V (printf %b)>
caso() {
  printf '%b' "$2" >"$T/e"
  local got exp
  got="$(dotenv_val "$T/e" V; printf x)"; got="${got%x}"; got="${got%$'\n'}"
  exp="$(printf '%b' "$3"; printf x)"; exp="${exp%x}"
  if [[ "$got" == "$exp" ]]; then PASS=$((PASS+1)); echo "PASS $1"
  else FAIL=$((FAIL+1)); printf 'FAIL %s: Compose lee [%q], dotenv_val [%q]\n' "$1" "$exp" "$got"; fi
}

caso "export"                                      'export V=secreto\n'                 'secreto'
caso "espacios alrededor del ="                    'V = secreto\n'                      'secreto'
caso "sangria"                                     '  V=secreto\n'                      'secreto'
caso "comentario final con espacio"                'V=Developer # solo pruebas\n'       'Developer'
caso "# sin espacio es parte del valor"            'V=Developer#x\n'                    'Developer#x'
caso "comillas dobles"                             'V="Developer"\n'                    'Developer'
caso "comillas simples"                            "V='Developer'\n"                    'Developer'
caso "comillas y comentario"                       'V="Developer" # c\n'                'Developer'
caso "# dentro de comillas"                        'V="a # b"\n'                        'a # b'
caso "texto despues del cierre"                    'V="abc" resto\n'                    'abc'
caso "vacia"                                       'V=\n'                               ''
caso "vacia entre comillas"                        'V=""\n'                             ''
caso "comentada"                                   '#V=secreto\n'                       ''
caso "gana la ultima aparicion"                    'V=primero\nV=segundo\n'             'segundo'
caso "no confunde prefijos"                        'VV=x\nV_2=y\n'                      ''
caso "CRLF"                                        'V=secreto\r\n'                      'secreto'
caso "\\\" no cierra las dobles"                    'V="a\\"b"\n'                        'a"b'
caso "\\' no cierra las simples"                    "V='a\\\\'b'\n"                      "a'b"
caso "barra sin comilla se conserva"               "V='a\\\\b'\n"                       'a\\b'
caso "barra escapada antes del cierre"             'V="a\\\\"\n'                        'a\\'
# valores de varias lineas: lo que va entre comillas no son asignaciones
caso "simples en varias lineas"                    "V='\nsintetica\n'\n"                '\nsintetica\n'
caso "dobles en varias lineas"                     'V="\nsintetica\n"\n'                '\nsintetica\n'
caso "una asignacion dentro de otro valor no pisa" 'V=Developer\nNOTA="l1\nexport V=Express\n"\n'  'Developer'
caso "...tampoco entre comillas simples"           "V=Developer\nNOTA='l1\nV=Express\n'\n"        'Developer'
caso "# y lineas vacias dentro de comillas"        "V='a\n# no es comentario\n\nb'\n"             'a\n# no es comentario\n\nb'
caso "\\\" al final de linea no cierra"             'V="a\\"\nW=Express\n"\nV2=x\n'      'a"\nW=Express\n'
caso "CRLF dentro de comillas se conserva"         "V='a\r\nb'\r\n"                     'a\r\nb'
# archivo ilegible o inexistente: sin salida y exit 0 (seguro con set -e)
if out="$(dotenv_val "$T/no-existe" V)" && [[ -z "$out" ]]; then PASS=$((PASS+1)); echo "PASS archivo inexistente: vacio y exit 0"
else FAIL=$((FAIL+1)); echo "FAIL archivo inexistente"; fi

echo; echo "dotenv tests: $PASS PASS, $FAIL FAIL"; (( FAIL == 0 ))
