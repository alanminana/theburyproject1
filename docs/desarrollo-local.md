# Desarrollo local en Windows

Windows es el entorno principal de desarrollo; el servidor de referencia es Ubuntu ([instalacion-servidor.md](instalacion-servidor.md)).

## Requisitos

- SDK de **.NET 10** (versión fijada en `global.json`).
- SQL Server LocalDB y `sqlcmd`.
- Git. Node.js solo para las pruebas E2E.

## Configuración inicial (una vez)

Los secretos van en user-secrets, nunca en el repositorio. El lanzador lee la clave plana `ConnectionStrings:DefaultConnection`.

```powershell
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=(localdb)\MSSQLLocalDB;Database=TheBuryProjectDb;Trusted_Connection=True;TrustServerCertificate=True" --project TheBuryProyect.csproj
dotnet user-secrets set "Database:InitializeOnStartup" "false" --project TheBuryProyect.csproj
dotnet user-secrets set "Admin:Email" "<correo>" --project TheBuryProyect.csproj
dotnet user-secrets set "Admin:Password" "<contraseña propia>" --project TheBuryProyect.csproj
```

Con `Database:InitializeOnStartup=false`, arrancar **no** migra ni siembra, y **tampoco avisa** si a la base le faltan migraciones. Por eso se usa el lanzador.

### AutoMapper

En desarrollo **no hace falta clave**. AutoMapper funciona igual y solo registra un aviso al arrancar: `LuckyPennySoftware.AutoMapper.License … allowed for development and testing`. La clave Community es para la instalación real ([licencias.md](cierre-final/licencias.md) §2 y §3).

Cuando el propietario registre la clave Community (pendiente al 2026-12-25, INF-004), si quiere usarla también en esta PC (por ejemplo, para que no aparezca el aviso), va en user-secrets. No se escribe en la línea de comandos, porque queda en el historial de PowerShell. Se pega en una pregunta oculta:

```powershell
$s = Read-Host 'Clave de AutoMapper' -AsSecureString
@{ AUTOMAPPER_LICENSE_KEY = [Net.NetworkCredential]::new('', $s).Password } | ConvertTo-Json | dotnet user-secrets set --project TheBuryProyect.csproj
Remove-Variable s
```

`dotnet user-secrets set` con JSON en la entrada **agrega** la clave y conserva los otros secretos. Para comprobar que está cargada sin mostrar su valor (no usar `dotnet user-secrets list`, que lo imprime):

```powershell
$id = ([xml](Get-Content TheBuryProyect.csproj)).Project.PropertyGroup.UserSecretsId | Where-Object { $_ } | Select-Object -First 1
(Get-Content "$env:APPDATA\Microsoft\UserSecrets\$id\secrets.json" -Raw | ConvertFrom-Json).PSObject.Properties.Name -contains 'AUTOMAPPER_LICENSE_KEY'   # True o False
```

Con la clave cargada, el aviso de «development and testing» deja de aparecer. Si aparece un aviso de clave inválida o vencida, la clave no corresponde o hay que renovarla ([licencias.md](cierre-final/licencias.md) §4). Para quitarla: `dotnet user-secrets remove AUTOMAPPER_LICENSE_KEY --project TheBuryProyect.csproj`. Los user-secrets se guardan sin cifrar en el perfil de Windows: sirven para esta PC, no para el servidor.

### Base nueva

Solo para una base **nueva y vacía** (nunca una con datos). La base debe **existir**: si no existe, `--migrate` termina con error.

```powershell
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -b -Q "CREATE DATABASE [TheBuryProjectDb]"   # falla si ya existe: no continuar sin saber qué contiene
dotnet build TheBuryProyect.csproj
$env:ASPNETCORE_ENVIRONMENT = 'Development'
dotnet bin\Debug\net10.0\TheBuryProyect.dll --migrate     # esperado: [migrate] OK: N migraciones aplicadas, 0 pendientes.
Remove-Item Env:ASPNETCORE_ENVIRONMENT
```

En Development, `--migrate` crea además los usuarios de prueba que falten.

## Arrancar

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts\iniciar-erp-local.ps1
```

Usarlo en lugar de `dotnet run` o F5. **No inicia** si:

| Control | Motivo |
|---|---|
| La rama no es `main` | El trabajo en curso va en otro worktree |
| No se puede consultar `origin` | No se puede asegurar la versión (no hay modo sin conexión) |
| `HEAD` difiere de `origin/main` | Código viejo o commits sin publicar |
| Hay cambios de código sin commit | Se ejecutaría algo que no está en GitHub |
| MSBuild incluye archivos no versionados (aunque Git los ignore, p. ej. en `tmp/`) | Se compilaría código local |
| La terminal define `ConnectionStrings__DefaultConnection`, `SQLCONNSTR_DefaultConnection` u otra variante | La aplicación usaría otra base que la validada |
| A la base le faltan migraciones | La aplicación fallaría |
| La base tiene migraciones desconocidas | Código más viejo que la base |
| El puerto está ocupado | Ya hay otra instancia |
| El servidor de base no es local | Es una herramienta de desarrollo |

No bloquean: `.claude/settings.local.json`, las carpetas `.agents/`, `.claude/` y `.codex/`, ni archivos sueltos sin versionar que no se compilen ni se sirvan.
Nunca aplica migraciones, descarta cambios ni cambia de rama. La aplicación recibe exactamente la conexión validada.
La comprobación de archivos evalúa el proyecto: no detecta archivos que un *target* de MSBuild agregue durante la compilación.

Opciones: `-SoloVerificar`, `-Actualizar` (fast-forward), `-Base <nombre>` (otra base local), `-Servidor`, `-Puerto`.

Pruebas del lanzador (repositorios temporales; `sqlcmd` y `dotnet run` simulados, evaluación de MSBuild real): `powershell -NoProfile -ExecutionPolicy Bypass -File scripts\test-iniciar-erp-local.ps1`.
En CI corren en el job `windows-scripts` (Windows PowerShell 5.1).

## Si el puerto está ocupado

Identificar el proceso antes de detenerlo:

```powershell
$id = (Get-NetTCPConnection -State Listen -LocalPort 18787).OwningProcess
Get-CimInstance Win32_Process -Filter "ProcessId=$id" | Select-Object ProcessId, CreationDate, ExecutablePath, CommandLine
```

Para saber qué código ejecuta, mirar el commit grabado en la DLL (no su fecha):
`(Get-Item <carpeta>\TheBuryProyect.dll).VersionInfo.ProductVersion`.

## Aplicar migraciones a una base con datos

**Requiere autorización del propietario.** El ERP debe estar detenido.

1. Respaldar y **probar** la restauración; los dos pasos deben terminar en OK. `-Raiz` es la carpeta desde la que se ejecuta el ERP
   (donde están `keys\`, `wwwroot\uploads\` y `App_Data\`):

   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File scripts\respaldo-local.ps1 -Accion Respaldar -Raiz (Get-Location).Path
   powershell -NoProfile -ExecutionPolicy Bypass -File scripts\respaldo-local.ps1 -Accion Probar    -Raiz (Get-Location).Path
   ```

2. Leer las migraciones pendientes (el lanzador las lista) y ensayarlas sobre una copia restaurada del respaldo.
3. Aplicarlas con las líneas de `dotnet build` y `--migrate` de «Base nueva» (**sin** el `CREATE DATABASE`). `--migrate` aplica migraciones **y** datos iniciales (roles, permisos, sucursales).
   Si a la base le faltan las migraciones de moneda (por ejemplo, está en 145), `--migrate` termina con error y no aplica nada.
   Hace falta `$env:Database__AllowDolarizacionFase4 = 'true'` solo para esa ejecución, y quitarla después ([compatibilidad-esquema.md](compatibilidad-esquema.md)).
   Si la base tiene clientes y le falta `ClienteCondicionIva`, `--migrate` también se detiene sin aplicar nada cuando la «Condición fiscal
   del cliente» de Datos de la empresa está vacía o no se reconoce: se carga antes de migrar ([importacion-maestros/procedimientos.md](importacion-maestros/procedimientos.md)).
   Pasa también al volver a preparar una base de previsualización vieja con clientes sembrados; ahí, si da igual que queden «pendiente de
   determinar», alcanza con `$env:Database__AllowCondicionIvaPendiente = 'true'` solo para esa ejecución.
4. Verificar con `iniciar-erp-local.ps1 -SoloVerificar`.

Volver atrás exige restaurar el respaldo del paso 1 (sobrescribe la base; requiere autorización) con el ERP detenido, y después ejecutar el código anterior:

```powershell
$bak = '<carpeta del respaldo>\TheBuryProjectDb.bak'
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -C -b -Q "ALTER DATABASE [TheBuryProjectDb] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; RESTORE DATABASE [TheBuryProjectDb] FROM DISK = N'$bak' WITH REPLACE, CHECKSUM, RECOVERY; ALTER DATABASE [TheBuryProjectDb] SET MULTI_USER;"
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -C -d TheBuryProjectDb -h -1 -W -Q "SELECT COUNT(*) FROM __EFMigrationsHistory"   # igual a «migraciones» del manifest.json
```

Si el `RESTORE` falla, la base queda en `SINGLE_USER`: volver a `MULTI_USER` y leer el error antes de reintentar.

Los archivos van aparte: `respaldo-local.ps1` no tiene una acción para restaurarlos. Con el ERP detenido, desde la carpeta de ejecución,
primero se aparta lo actual y después se copia lo del respaldo:

```powershell
$resp = '<carpeta del respaldo>'; $aparte = "D:\respaldos-erp\apartado-$(Get-Date -Format yyyyMMdd-HHmmss)"
foreach ($s in 'keys', 'wwwroot\uploads', 'App_Data') {
    if (Test-Path $s) { New-Item -ItemType Directory -Force (Split-Path (Join-Path $aparte $s)) | Out-Null; Move-Item $s (Join-Path $aparte $s) }
    if (Test-Path (Join-Path $resp $s)) { Copy-Item (Join-Path $resp $s) $s -Recurse }
}
```

`keys` son las claves de Data Protection: si no coinciden con la base, se pierden las sesiones y los datos protegidos con ellas. Por eso se
restauran siempre junto con la base del mismo respaldo. `-Accion Probar` compara las sha256 de esos archivos con el manifiesto.
Se ensayó el 2026-12-16 sobre una base sintética, de 164 a 145. Tardó menos de un segundo, y las huellas de las 140 tablas quedaron iguales a las del respaldo ([checklist-infraestructura.md](cierre-final/checklist-infraestructura.md), A4).
`respaldo-local.ps1` no incluye user-secrets. Los respaldos contienen datos sensibles y no quedan cifrados.

Las herramientas de EF (`dotnet ef`) también están protegidas: contra `TheBuryProjectDb` exigen `Database__AllowMigrations=true`.

## Trabajar con ramas y revisar cambios

```powershell
git fetch origin
git worktree add -b task/<tema> ..\theburyproject1-<tema> origin/main
```

Para revisar un PR sin tocar el checkout principal: worktree propio, **base propia** (copia restaurada), otro puerto y un nombre de host propio
(`http://<tema>.localhost:<puerto>`): las cookies no distinguen puertos. Los worktrees comparten user-secrets: indicar siempre la base de prueba.
No copiar `keys\` a una copia de revisión: así no puede leer los tokens cifrados de integraciones externas.

## Relación con `ejecutar-erp-local.ps1`

`scripts\ejecutar-erp-local.ps1` es un lanzador anterior para un **worktree de ejecución dedicado** (deja el checkout en `origin/main` sin rama y
compila en `bin\app`). Lo usan los procedimientos de CSP ([csp-enforce-activacion.md](csp-enforce-activacion.md)). **No comprueba migraciones.**
Para el desarrollo diario usar `iniciar-erp-local.ps1`. En cualquiera de los dos casos, ejecutar siempre desde la misma carpeta: `keys\`,
`wwwroot\uploads\` y `App_Data\` viven en el directorio de ejecución.

## Pruebas

```powershell
dotnet test TheBuryProyect.Tests     # unitarios e integración
npx playwright test                  # E2E (ver ci-playwright-e2e.md)
```
