#!/usr/bin/env bash
# SOLO LECTURA: compara los documentos activos con los archivos en disco. No crea, mueve ni borra nada.
# Uso: verificar-archivos-documentos-cliente.sh <listado.txt> <wwwroot>
#   listado.txt: salida de scripts/sql/documentos-cliente-listado-archivos.sql (Id|TamanoBytes|RutaArchivo)
#   wwwroot:     carpeta que contiene uploads/
# Salida: una línea por problema y un resumen. Código 0 = sin problemas, 1 = hay problemas,
# 2 = uso incorrecto o listado inválido (en ese caso el resultado no sirve).
set -u

[ $# -eq 2 ] && [ -f "$1" ] && [ -d "$2/uploads" ] || {
  echo "Uso: $0 <listado.txt> <wwwroot que contiene uploads/>" >&2
  exit 2
}

total=0 faltantes=0 distintos=0 invalidas=0 ilegibles=0
declare -A referenciados

while IFS='|' read -r id tamano ruta || [ -n "$id" ]; do
  ruta=${ruta%$'\r'}
  ruta=${ruta%"${ruta##*[![:space:]]}"}
  id=${id#$'\xEF\xBB\xBF'}
  id=${id%$'\r'}
  [ -z "$id$tamano$ruta" ] && continue
  # Un mensaje de error de sqlcmd o una línea cortada no puede pasar por un inventario sano.
  if [[ ! $id =~ ^[0-9]+$ || ! $tamano =~ ^[0-9]+$ ]]; then
    echo "LISTADO_INVALIDO|$id|$tamano|$ruta"
    ilegibles=$((ilegibles + 1))
    continue
  fi
  total=$((total + 1))

  ruta=${ruta//\\//}
  ruta=${ruta//\/.\//\/}
  if [[ -z $ruta || $ruta == /* || $ruta == *..* ]]; then
    echo "RUTA_INVALIDA|$id|$ruta"
    invalidas=$((invalidas + 1))
    continue
  fi
  referenciados["${ruta##*/}"]=1

  if [ ! -f "$2/$ruta" ]; then
    echo "FALTANTE|$id|$ruta"
    faltantes=$((faltantes + 1))
    continue
  fi

  real=$(wc -c < "$2/$ruta")
  real=${real//[[:space:]]/}
  if [ "$real" != "$tamano" ]; then
    echo "TAMANO_DISTINTO|$id|$ruta|registrado=$tamano|disco=$real"
    distintos=$((distintos + 1))
  fi
done < "$1"

if [ "$ilegibles" -gt 0 ]; then
  echo "El listado tiene $ilegibles líneas que no son Id|TamanoBytes|RutaArchivo: volver a generarlo." >&2
  exit 2
fi

sin_registro=0
for archivo in "$2"/uploads/documentos-clientes/*; do
  [ -f "$archivo" ] || continue
  if [ -z "${referenciados[${archivo##*/}]:-}" ]; then
    echo "SIN_REGISTRO_ACTIVO|-|uploads/documentos-clientes/${archivo##*/}"
    sin_registro=$((sin_registro + 1))
  fi
done

echo "Documentos activos: $total | faltantes: $faltantes | tamaño distinto: $distintos | rutas inválidas: $invalidas | archivos sin registro activo: $sin_registro"
[ $((faltantes + distintos + invalidas + sin_registro)) -eq 0 ]
