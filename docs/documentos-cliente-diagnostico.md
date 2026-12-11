# Diagnóstico de archivos de documentos de cliente

Para instalaciones que cargaron documentos antes de la corrección: el nombre físico era `cliente_tipo_segundo`, por lo que dos cargas del mismo cliente y tipo en el mismo segundo compartían un archivo. La segunda sobrescribía a la primera, y eliminar o reemplazar una borraba el archivo de la otra.

La corrección evita casos nuevos. **No recupera contenido ya perdido ni cambia datos existentes.** Todo lo que sigue es de solo lectura.

## 1. Rutas compartidas

```bash
sqlcmd -S <servidor> -d <base> -E -I -f 65001 -W -s "|" -i scripts/sql/documentos-cliente-rutas-compartidas.sql
```

En una instalación Docker, ejecutar `sqlcmd` dentro del contenedor de SQL Server como se hace para los demás scripts de `scripts/sql/`.

| Resultado | Qué significa |
|---|---|
| Sin filas | No hay documentos activos compartiendo archivo |
| `Activos` 2 o más | Esos documentos muestran el mismo contenido; el de las cargas anteriores pudo perderse |
| `Activos` 1 y `Eliminados` 1 o más | El archivo del activo pudo haberse borrado; confirmarlo con el paso 2 |

## 2. Archivos faltantes o alterados

Generar el listado (sin encabezados) y compararlo con el disco:

```bash
sqlcmd -S <servidor> -d <base> -E -I -b -f 65001 -h -1 -W -w 65535 -i scripts/sql/documentos-cliente-listado-archivos.sql -o listado.txt &&
bash scripts/documentos/verificar-archivos-documentos-cliente.sh listado.txt <wwwroot>
```

Con los archivos en un volumen Docker, montarlo en solo lectura:

```bash
docker run --rm --network none \
  -v <proyecto>_bury-uploads:/w/uploads:ro \
  -v "$PWD":/t:ro \
  bash:5 bash /t/scripts/documentos/verificar-archivos-documentos-cliente.sh /t/listado.txt /w
```

| Línea | Qué significa |
|---|---|
| `FALTANTE` | El documento activo no tiene archivo |
| `TAMANO_DISTINTO` | El archivo no es el que se cargó (indicio de sobrescritura). Dos contenidos del mismo tamaño no se detectan así |
| `RUTA_INVALIDA` | Ruta vacía, absoluta o con `..`; revisar a mano |
| `LISTADO_INVALIDO` | El listado trae un error de `sqlcmd` o líneas cortadas; el resultado no sirve, generarlo de nuevo (código de salida 2) |
| `SIN_REGISTRO_ACTIVO` | Archivo en disco que ningún documento activo usa |

El listado identifica documentos de clientes: guardarlo fuera del repositorio y borrarlo al terminar.

Con un listado vacío (por ejemplo, si `sqlcmd` falló y la salida se redirigió en lugar de usar `-o`) todos los archivos salen como `SIN_REGISTRO_ACTIVO`: generar siempre el listado como se indica arriba.

## 3. Qué hacer con los resultados

No renombrar, borrar ni editar archivos o filas sin una decisión del propietario. Para un `FALTANTE` o `TAMANO_DISTINTO`, las opciones son recuperar el archivo desde un respaldo (`docs/backup-restore.md`) o pedir de nuevo el documento al cliente.

## Límites que permanecen

- Si el proceso se corta entre la escritura del archivo y el guardado en la base, o si un borrado posterior falla, puede quedar un archivo sin registro. No afecta a otros documentos; se ve como `SIN_REGISTRO_ACTIVO` y en el log de la aplicación.
- Si no se puede confirmar si un guardado fallido llegó a aplicarse, el archivo nuevo se conserva a propósito.
