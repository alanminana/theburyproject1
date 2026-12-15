# Diagnóstico de documentos: archivos de cliente y referencias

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

### Cruce con un respaldo

Para saber qué `FALTANTE` o `TAMANO_DISTINTO` se pueden recuperar, extraer **solo** `uploads/` de un tar de archivos verificado (`files_<fecha>.tar.gz`, ver `docs/backup-restore.md`) en una carpeta temporal vacía, fuera de la instalación, y pasarla como tercer argumento:

```bash
mkdir -m 700 /tmp/resp-docs && tar -xzf files_<fecha>.tar.gz -C /tmp/resp-docs uploads/
bash scripts/documentos/verificar-archivos-documentos-cliente.sh listado.txt <wwwroot> /tmp/resp-docs
```

Cada `FALTANTE` y `TAMANO_DISTINTO` agrega `respaldo=RECUPERABLE` (el respaldo lo tiene con el tamaño registrado), `respaldo=TAMANO_DISTINTO` o `respaldo=NO_ESTA`, y el resumen cuenta los recuperables. El verificador no copia nada: reponer un archivo es una operación aparte que decide el propietario. La carpeta temporal tiene documentos de clientes: borrarla al terminar.

## 3. Referencias inconsistentes (documentos de cliente y emitidos)

```bash
sqlcmd -S <servidor> -d <base> -E -I -f 65001 -W -s "|" -i scripts/sql/documentos-diagnostico-referencias.sql
```

Solo lee. Devuelve un resumen por control (`Hallazgos` = 0 es lo esperado) y un detalle de hasta 500 filas. Los documentos emitidos (contratos, pagarés, recibos, presupuestos) guardan su contenido en la base, así que no tienen archivo que verificar en disco.

| Control | Tipo | Qué marca |
|---|---|---|
| `DOC-C1` | Inconsistencia | Documento de cliente activo de un cliente dado de baja o inexistente |
| `DOC-C2` | Inconsistencia | Documento de cliente activo sin ruta o con tamaño cero |
| `DOC-C3` | Inconsistencia | Archivo compartido por dos o más documentos (paso 1, por documento) |
| `DOC-C4` | Revisar | Verificado sin fecha o sin usuario de verificación |
| `DOC-C5` | Revisar | Rechazado sin motivo |
| `DOC-E1` | Inconsistencia | Emitido Reemplazado sin reemplazo o con un reemplazo inexistente |
| `DOC-E2` | Inconsistencia | Emitido vigente que figura reemplazado por otro |
| `DOC-E3` | Inconsistencia | Reemplazo no recíproco: el nuevo no apunta al que reemplaza |
| `DOC-E4` | Inconsistencia | Emitido Cancelado sin motivo o sin fecha |
| `DOC-E5` | Inconsistencia | Emitido Firmado sin firmas registradas |
| `DOC-E6` | Inconsistencia | Emitido vigente sin contenido o sin huella del contenido |
| `DOC-E7` | Revisar | Emitido vigente ligado a una venta, crédito o cliente dado de baja |

«Revisar» puede ser legítimo (por ejemplo, un cliente dado de baja después de firmar un contrato). El detalle identifica clientes: guardar la salida fuera del repositorio y borrarla al terminar.

## 4. Qué hacer con los resultados

No renombrar, borrar ni editar archivos o filas sin una decisión del propietario. Para un `FALTANTE` o `TAMANO_DISTINTO`, las opciones son recuperar el archivo desde un respaldo (ver «Cruce con un respaldo») o pedir de nuevo el documento al cliente. Las referencias inconsistentes no se reparan con un script automático: cada caso se revisa y se corrige, si corresponde, con una autorización específica.

## Límites que permanecen

- Si el proceso se corta entre la escritura del archivo y el guardado en la base, o si un borrado posterior falla, puede quedar un archivo sin registro. No afecta a otros documentos; se ve como `SIN_REGISTRO_ACTIVO` y en el log de la aplicación.
- Si no se puede confirmar si un guardado fallido llegó a aplicarse, el archivo nuevo se conserva a propósito.
