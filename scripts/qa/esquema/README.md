# Comparador de esquema: cómo usarlo

Compara tres cosas: lo que declara el código (modelo de EF), las migraciones anotadas en `__EFMigrationsHistory` y lo que existe de verdad en SQL Server.
Es de **solo lectura**: no lee datos del negocio, no crea ni cambia nada. Cuándo correrlo sobre la base real lo decide el propietario.

## 1. Exportar el catálogo (en la máquina de la base, menos de un segundo)

```powershell
sqlcmd -S <servidor> -d <base> -E -b -y 0 -f 65001 -i scripts\qa\esquema\exportar-esquema.sql -o esquema.jsonl
```

- `-y 0` es obligatorio: sin él, `sqlcmd` corta las filas. Si el archivo llega cortado, el comparador lo rechaza y lo dice.
- En un contenedor: `docker exec -i -e SQLCMDPASSWORD <contenedor> /opt/mssql-tools18/bin/sqlcmd -C -b -y 0 -S localhost -U <usuario> -d <base> < scripts/qa/esquema/exportar-esquema.sql > esquema.jsonl`
- Alcanza con un usuario con `GRANT VIEW DEFINITION` y `GRANT SELECT ON dbo.__EFMigrationsHistory`. El usuario de la aplicación no sirve: no ve las definiciones, y el comparador lo rechaza.
- El archivo (unos 600 KB) tiene nombres de tablas y columnas, no datos.

## 2. Comparar (en cualquier máquina con el código; no se conecta a ninguna base)

```powershell
$env:QA_ESQUEMA_ARCHIVO = 'C:\ruta\esquema.jsonl'
dotnet test TheBuryProyect.Tests --filter "FullyQualifiedName~InformeDesdeArchivo"
```

El detalle queda en `esquema.jsonl.informe.txt`. La prueba falla si hay diferencias nuevas.

## 3. Leer el informe

| Grupo | Significado | Qué hacer |
|---|---|---|
| **NUEVA** | No está en la línea base, o estaba con otro valor | Investigarla antes de migrar o desplegar |
| **RESUELTA** | Era conocida y ya no aparece | Quitarla de `scripts/qa/esquema/linea-base.json` |
| **CONOCIDA** | Una de las 163 aceptadas, con severidad y motivo | Nada |

- **La base está en una versión anterior** (por ejemplo, 145 de 164 migraciones): usar el código de *esa* versión no es posible, porque no trae esta herramienta. Migrar una base vacía hasta la misma migración
  (`dotnet ef database update <migración>` en un SQL Server descartable), exportarla y compararlas entre sí con `$env:QA_ESQUEMA_REFERENCIA = 'referencia.jsonl'`. Así no interviene la línea base.
- Para aceptar una diferencia nueva, el informe la escribe al final en el formato de la línea base: copiarla al grupo que corresponda, con su motivo.
