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
7. **Arrancar la app del laboratorio.** Los user-secrets suelen traer `Database:InitializeOnStartup=false` (protege la base real): en la terminal del laboratorio forzar
   `$env:Database__InitializeOnStartup = "true"` para que el seeder cree el permiso `creditos.otorgardolarizado` (solo SuperAdmin). No hay migraciones pendientes que aplicar al arrancar.
   ```powershell
   $env:ASPNETCORE_URLS = "http://localhost:5245"
   dotnet run --no-build --no-launch-profile
   ```
8. **Habilitar dentro del laboratorio, por la interfaz y con la compuerta REAL** (desde 4.5 no quedan lectores pendientes; nada de SQL directo ni dobles de la compuerta):
   - Configuración → Moneda y cotizaciones: cargar una cotización (manual o automática) **vigente**.
   - Configuración → Crédito personal: crear los planes sintéticos (cantidades de cuotas) que se van a probar.
   - Configuración → **Créditos en dólares** (como SuperAdmin): habilitar el otorgamiento y admitir dólares en esos planes, con motivo (queda auditado).
   - Seguridad → Roles: asignar «Créditos → Otorgar en dólares» a los roles de prueba que correspondan (por defecto solo SuperAdmin).
   La pantalla «Créditos en dólares» muestra el estado real de la compuerta. Fuera del laboratorio sigue cerrada por código, haga lo que haga esta configuración.
9. **Ejecutar las pruebas.**
   - Rápidas (sin SQL Server): `dotnet test --filter "FullyQualifiedName~CreditosDolares|FullyQualifiedName~CreditoDolares|FullyQualifiedName~AislamientoFase4"`.
   - Con SQL Server real (barreras de guardado y restricciones; migraciones completas desde una base vacía), con el mismo gate de los demás harness:
     ```powershell
     $env:QA_RELEASE_TURNO = "1"
     $env:QA_FIN_CONC_SQL = "Server=(localdb)\MSSQLLocalDB;Database=qa_fin_conc_f4;Trusted_Connection=True;TrustServerCertificate=True"
     dotnet test --filter "FullyQualifiedName~CreditosDolaresSqlServerTests"
     ```
     La prueba crea y borra su propia base `qa_fin_conc_f4_creditosusd`.
   - Suite completa: `dotnet test` (≈ 9 minutos). Parar antes cualquier instancia de la app de esta copia (bloquea el `.exe`).

## Estado al cerrar la 4.6 (revisión visual del propietario)

- URL: `http://localhost:5245` (app de esta copia, Development, base `TheBuryDolar_f4`). Para levantarla: pasos 4 y 7 (o `reiniciar-lab.ps1` de la máquina de validación).
- Usuarios: `admin` (SuperAdmin), `gerente`, `administrador`, `vendedor` y `cajero`. Detalle de roles y permisos en
  [fase-4-6-validacion-integral.md](fase-4-6-validacion-integral.md) §1. **Las contraseñas no se versionan**: se rotaron al cierre por Seguridad → Usuarios
  (reseteo auditado) y se guardan fuera del repositorio, en el archivo de credenciales del laboratorio de la máquina de validación (acceso restringido).
  Si se restaura el respaldo `TheBuryDolar_f4_pre46.bak`, `admin` vuelve a la contraseña de desarrollo del seeder: rotarla otra vez antes de compartir el acceso.
- Datos: clientes «Cliente Lab A…E», créditos en dólares finalizado (CRE-202612-000003), activo con mora (CRE-202612-000004) y cancelado (CRE-202612-000007);
  créditos en pesos para comparar. Habilitación global y planes de 3 y 6 cuotas activos; cotización manual vigente de prueba ($ 2.000, hasta el 09/12/2026).
- Cajas cerradas con arqueo exacto: para operar, abrir un turno (Cajas → Abrir).
- Respaldo previo a la 4.6: `TheBuryDolar_f4_pre46.bak` (restaurable con el paso 6).

## Revertir o rehacer el laboratorio
- Volver atrás la migración: `dotnet ef database update 20261129015937_Moneda_TrazabilidadOperaciones --no-build --connection …` (con `Database__AllowMigrations=true`).
- Rehacer desde cero: `DROP DATABASE TheBuryDolar_f4` y repetir desde el paso 3.

## Qué NO hacer
- No aplicar esta migración a una base real ni a un clon de la real sin autorización del propietario (C-00 y C-13 siguen pendientes).
- No copiar `.laboratorio-dolarizacion` a otra copia de trabajo sin cambiarle el contenido: cada copia declara su base.
