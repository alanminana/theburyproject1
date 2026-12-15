#!/usr/bin/env bash
# SOLO LECTURA: compara los documentos activos con los archivos en disco. No crea, mueve ni borra nada.
# Uso: verificar-archivos-documentos-cliente.sh <listado.txt> <wwwroot> [<wwwroot-de-un-respaldo>]
#   listado.txt: salida de scripts/sql/documentos-cliente-listado-archivos.sql (Id|TamanoBytes|RutaArchivo)
#   wwwroot:     carpeta que contiene uploads/
#   wwwroot-de-un-respaldo (opcional): copia de uploads/ restaurada de un respaldo en una carpeta aparte, montada en solo lectura.
#                Para cada FALTANTE o TAMANO_DISTINTO agrega si ese respaldo lo tiene con el tamaño registrado
#                (respaldo=RECUPERABLE), con otro tamaño (respaldo=TAMANO_DISTINTO) o no lo tiene (respaldo=NO_ESTA).
#                No copia nada: recuperar es una operación aparte que decide el propietario.
# Salida: una línea por problema y un resumen. Código 0 = sin problemas, 1 = hay problemas,
# 2 = uso incorrecto o listado inválido (en ese caso el resultado no sirve).
set -u

{ [ $# -eq 2 ] || { [ $# -eq 3 ] && [ -d "$3/uploads" ]; }; } && [ -f "$1" ] && [ -d "$2/uploads" ] || {
  echo "Uso: $0 <listado.txt> <wwwroot que contiene uploads/> [<wwwroot de un respaldo que contiene uploads/>]" >&2
  exit 2
}
respaldo=${3:-}

# Con respaldo: deja en $marca si el archivo esperado está en la copia restaurada y con el tamaño registrado.
marca_respaldo() {
  marca=""
  [ -n "$respaldo" ] || return 0
  if [ ! -f "$respaldo/$1" ]; then
    marca='|respaldo=NO_ESTA'
  elif [ "$(wc -c < "$respaldo/$1" | tr -d '[:space:]')" = "$2" ]; then
    marca='|respaldo=RECUPERABLE'
    recuperables=$((recuperables + 1))
  else
    marca='|respaldo=TAMANO_DISTINTO'
  fi
}

total=0 faltantes=0 distintos=0 invalidas=0 ilegibles=0 recuperables=0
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
    marca_respaldo "$ruta" "$tamano"
    echo "FALTANTE|$id|$ruta$marca"
    faltantes=$((faltantes + 1))
    continue
  fi

  real=$(wc -c < "$2/$ruta")
  real=${real//[[:space:]]/}
  if [ "$real" != "$tamano" ]; then
    marca_respaldo "$ruta" "$tamano"
    echo "TAMANO_DISTINTO|$id|$ruta|registrado=$tamano|disco=$real$marca"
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
[ -n "$respaldo" ] && echo "Recuperables desde el respaldo (mismo tamaño registrado): $recuperables de $((faltantes + distintos))"
[ $((faltantes + distintos + invalidas + sin_registro)) -eq 0 ]
