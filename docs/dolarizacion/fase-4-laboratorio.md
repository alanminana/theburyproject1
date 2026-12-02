# Fase 4 — procedimiento reproducible para preparar el laboratorio en otra máquina

Fecha: 2026-12-02 · Verificado el mismo día desde una base vacía (las migraciones completas se aplicaron y las restricciones quedaron en la base).

El laboratorio de la fase 4 es una base **exclusiva y descartable** (`TheBuryDolar_f4`, en LocalDB) y una copia de trabajo marcada como laboratorio.
Nada de lo de abajo toca la base real ni la de las fases 1 a 3 (`TheBuryDolar_dev`). No se despliega nada ni se migra ninguna base real.

## Requisitos
- Windows con SQL Server LocalDB (`(localdb)\MSSQLLocalDB`), .NET SDK 10.0.4xx (`global.json`) y la herramienta `dotnet ef`.
- La rama `task/dolarizacion-fase4-20261202` (no está fusionada).

## Pasos

1. **Clonar la rama en su propia carpeta** (worktree o clon): `git worktree add ../theburyproject1-dolarizacion-f4 task/dolarizacion-fase4-20261202`.
2. **Marcar la copia como laboratorio de la fase 4.** Crear en la raíz de la copia el archivo `.laboratorio-dolarizacion` (está ignorado por Git, no se versiona)
   con la base en la primera línea:
   ```
   TheBuryDolar_f4
   ```
   Solo se aceptan nombres de la lista cerrada `LaboratorioGuard.BasesConocidas` (`TheBuryDolar_dev`, `TheBuryDolar_f4`); cualquier otro nombre (por ejemplo la base real) hace fallar el arranque.
3. **Crear la base vacía** (una vez, por fuera de la aplicación):
   ```powershell
   sqlcmd -S "(localdb)\MSSQLLocalDB" -I -Q "CREATE DATABASE TheBuryDolar_f4"
   ```
4. **Apuntar la conexión al laboratorio.** Los user-secrets del proyecto pueden apuntar a la base real: SIEMPRE forzar la cadena con una variable de entorno en esa terminal:
   ```powershell
   $env:ConnectionStrings__DefaultConnection = "Server=(localdb)\MSSQLLocalDB;Database=TheBuryDolar_f4;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True"
   $env:ASPNETCORE_ENVIRONMENT = "Development"
   ```
5. **Aplicar las migraciones** (todas, incluida `Credito_Dolarizacion_Fase4_Modelo`):
   ```powershell
   $env:Database__AllowMigrations = "true"
   dotnet build
   dotnet ef database update --no-build --connection $env:ConnectionStrings__DefaultConnection
   Remove-Item Env:Database__AllowMigrations
   ```
   - Contra cualquier otra base con usuarios cargados, el interceptor `GuardDdlFase4Interceptor` bloquea el DDL de la fase 4 aunque se active `AllowMigrations` o `--migrate`:
     solo se habilita en `TheBuryDolar_f4` de `(localdb)\MSSQLLocalDB` o con `Database__AllowDolarizacionFase4=true` (no usar fuera del laboratorio).
   - Comprobación: `SELECT TOP 1 MigrationId FROM __EFMigrationsHistory ORDER BY MigrationId DESC` devuelve `…_Credito_Dolarizacion_Fase4_Modelo` y existen las restricciones
     `CK_Creditos_Modalidad_Dolares`, `CK_Cuotas_Usd_Coherente`, `CK_PagosCuota_Usd_Coherente`.
6. **Datos de prueba (opcional).** Para tener usuarios y datos, restaurar un respaldo de la base de laboratorio de las fases 1 a 3 con otro nombre:
   ```powershell
   sqlcmd -S "(localdb)\MSSQLLocalDB" -I -Q "BACKUP DATABASE TheBuryDolar_dev TO DISK='C:\ruta\dev.bak' WITH COPY_ONLY"
   sqlcmd -S "(localdb)\MSSQLLocalDB" -I -Q "RESTORE DATABASE TheBuryDolar_f4 FROM DISK='C:\ruta\dev.bak' WITH MOVE 'TheBuryDolar_dev' TO 'C:\ruta\TheBuryDolar_f4.mdf', MOVE 'TheBuryDolar_dev_log' TO 'C:\ruta\TheBuryDolar_f4_log.ldf', REPLACE"
   ```
   y repetir el paso 5 (aplica solo la migración que falte). Ver la advertencia de `sqlcmd`: usar PowerShell (Git Bash falla con «Acceso denegado» en rutas de archivos).
7. **Habilitar la funcionalidad dentro del laboratorio** (solo para pruebas; el interruptor es un dato de la base):
   ```sql
   UPDATE ConfiguracionesMoneda SET CreditosEnDolaresHabilitados = 1;
   ```
   Aun así, la compuerta `ICompuertaCreditosDolarizados` **permanece cerrada** mientras `LectoresDeDeudaEnDolares.Pendientes > 0`: es una decisión de código, no de configuración.
8. **Ejecutar las pruebas.**
   - Rápidas (sin SQL Server): `dotnet test --filter "FullyQualifiedName~CreditosDolares|FullyQualifiedName~CreditoDolares|FullyQualifiedName~AislamientoFase4"`.
   - Con SQL Server real (barreras de guardado y restricciones; migraciones completas desde una base vacía), con el mismo gate de los demás harness:
     ```powershell
     $env:QA_RELEASE_TURNO = "1"
     $env:QA_FIN_CONC_SQL = "Server=(localdb)\MSSQLLocalDB;Database=qa_fin_conc_f4;Trusted_Connection=True;TrustServerCertificate=True"
     dotnet test --filter "FullyQualifiedName~CreditosDolaresSqlServerTests"
     ```
     La prueba crea y borra su propia base `qa_fin_conc_f4_creditosusd`.
   - Suite completa: `dotnet test` (≈ 9 minutos). Parar antes cualquier instancia de la app de esta copia (bloquea el `.exe`).

## Revertir o rehacer el laboratorio
- Volver atrás la migración: `dotnet ef database update 20261129015937_Moneda_TrazabilidadOperaciones --no-build --connection …` (con `Database__AllowMigrations=true`).
- Rehacer desde cero: `DROP DATABASE TheBuryDolar_f4` y repetir desde el paso 3.

## Qué NO hacer
- No aplicar esta migración a una base real ni a un clon de la real sin autorización del propietario (C-00 y C-13 siguen pendientes).
- No copiar `.laboratorio-dolarizacion` a otra copia de trabajo sin cambiarle el contenido: cada copia declara su base.
