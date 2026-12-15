#!/usr/bin/env bash
# Pruebas del verificador de archivos de documentos de cliente (scripts/documentos/verificar-archivos-documentos-cliente.sh) con datos
# sintéticos en una carpeta temporal. Sin base ni Docker: corre en CI.
#   bash scripts/documentos/test-verificar-archivos-documentos-cliente.sh
set -uo pipefail
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"; V="$HERE/verificar-archivos-documentos-cliente.sh"
PASS=0 FAIL=0
ok()  { PASS=$((PASS+1)); echo "PASS $1"; }
bad() { FAIL=$((FAIL+1)); echo "FAIL $1"; }
check() { local n=$1; shift; if "$@"; then ok "$n"; else bad "$n"; fi; }

T=$(mktemp -d); trap 'rm -rf "$T"' EXIT
D=uploads/documentos-clientes
mkdir -p "$T/w/$D" "$T/r/$D"
printf 'abcde' > "$T/w/$D/sano.pdf"        # 5 bytes, como se registró
printf 'xyz'   > "$T/w/$D/pisado.pdf"      # 3 bytes, se registraron 5
printf 'nadie' > "$T/w/$D/huerfano.pdf"    # ningún documento activo lo usa
printf 'abcde' > "$T/r/$D/pisado.pdf"      # el respaldo lo tiene con el tamaño registrado
printf '12345' > "$T/r/$D/perdido.pdf"     # faltante en el disco, recuperable
printf '1234'  > "$T/r/$D/otro.pdf"        # faltante en el disco, el respaldo tiene otro tamaño
cat > "$T/listado.txt" <<EOF
1|5|$D/sano.pdf
2|5|$D/pisado.pdf
3|5|$D/perdido.pdf
4|5|$D/otro.pdf
5|5|$D/ausente.pdf
6|5|../fuera.pdf
EOF
printf '%s\r\n' "7|5|$D/sano.pdf" >> "$T/listado.txt"   # fin de línea de Windows

# Sin respaldo: mismo comportamiento de siempre.
out=$(bash "$V" "$T/listado.txt" "$T/w"); rc=$?
check "sin respaldo: código 1 si hay problemas" [ "$rc" -eq 1 ]
check "sin respaldo: FALTANTE sin columna de respaldo" grep -qx "FALTANTE|3|$D/perdido.pdf" <<<"$out"
check "sin respaldo: TAMANO_DISTINTO" grep -qx "TAMANO_DISTINTO|2|$D/pisado.pdf|registrado=5|disco=3" <<<"$out"
check "sin respaldo: RUTA_INVALIDA" grep -qx "RUTA_INVALIDA|6|../fuera.pdf" <<<"$out"
check "sin respaldo: SIN_REGISTRO_ACTIVO" grep -qx "SIN_REGISTRO_ACTIVO|-|$D/huerfano.pdf" <<<"$out"
check "sin respaldo: el CRLF no rompe la línea sana" bash -c '! grep -q "|7|" <<<"$1"' _ "$out"
check "sin respaldo: no informa recuperables" bash -c '! grep -q "Recuperables" <<<"$1"' _ "$out"

# Con respaldo.
out=$(bash "$V" "$T/listado.txt" "$T/w" "$T/r"); rc=$?
check "con respaldo: código 1" [ "$rc" -eq 1 ]
check "con respaldo: faltante recuperable" grep -qx "FALTANTE|3|$D/perdido.pdf|respaldo=RECUPERABLE" <<<"$out"
check "con respaldo: faltante con otro tamaño" grep -qx "FALTANTE|4|$D/otro.pdf|respaldo=TAMANO_DISTINTO" <<<"$out"
check "con respaldo: faltante que no está" grep -qx "FALTANTE|5|$D/ausente.pdf|respaldo=NO_ESTA" <<<"$out"
check "con respaldo: sobrescrito recuperable" grep -qx "TAMANO_DISTINTO|2|$D/pisado.pdf|registrado=5|disco=3|respaldo=RECUPERABLE" <<<"$out"
check "con respaldo: resumen de recuperables" grep -qx "Recuperables desde el respaldo (mismo tamaño registrado): 2 de 4" <<<"$out"

# Solo lectura: el verificador no cambia ninguna de las dos carpetas.
antes=$(cd "$T" && find w r -type f -exec sha256sum {} + | sort)
bash "$V" "$T/listado.txt" "$T/w" "$T/r" >/dev/null
despues=$(cd "$T" && find w r -type f -exec sha256sum {} + | sort)
check "solo lectura: carpetas intactas" [ "$antes" = "$despues" ]

# Uso incorrecto.
bash "$V" "$T/listado.txt" "$T/w" "$T/no-existe" >/dev/null 2>&1; rc=$?
check "respaldo sin uploads/: código 2" [ "$rc" -eq 2 ]
bash "$V" "$T/listado.txt" >/dev/null 2>&1; rc=$?
check "sin wwwroot: código 2" [ "$rc" -eq 2 ]

# Sano: código 0.
mkdir -p "$T/s/$D"; printf 'abcde' > "$T/s/$D/sano.pdf"
printf '1|5|%s\n' "$D/sano.pdf" > "$T/sano.txt"
bash "$V" "$T/sano.txt" "$T/s" >/dev/null; rc=$?
check "todo sano: código 0" [ "$rc" -eq 0 ]

echo "Resultado: $PASS aprobadas, $FAIL fallidas"
[ "$FAIL" -eq 0 ]
