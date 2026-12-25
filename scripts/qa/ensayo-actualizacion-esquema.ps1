<#
  Ensayo de actualizacion de esquema sobre un CLON de una base LocalDB. La base de origen solo se lee (BACKUP WITH COPY_ONLY).
  Clona como T2Esq_Ensayo_*, comprueba el bloqueo por esquema incompatible, migra, verifica integridad y flags, abre Ventas y Dashboard
  con un usuario QA creado solo en el clon, y al final borra el clon y el .bak (tambien si falla).

    powershell -NoProfile -ExecutionPolicy Bypass -File scripts\qa\ensayo-actualizacion-esquema.ps1 [-Origen TheBuryProjectDb] [-Puerto 5391]

  Requiere el proyecto ya compilado (dotnet build). Documentacion: docs/compatibilidad-esquema.md
#>
param(
    [ValidatePattern('^[A-Za-z0-9_]+$')][string]$Origen = 'TheBuryProjectDb',
    [string]$Servidor = '(localdb)\MSSQLLocalDB',
    [int]$Puerto = 5391,
    [string]$Dll = ''
)
$ErrorActionPreference = 'Stop'
if ($Servidor -notmatch '^\(localdb\)\\') { throw 'Este ensayo solo corre contra LocalDB.' }

$raiz = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
if (-not $Dll) { $Dll = Join-Path $raiz 'bin\Debug\net10.0\TheBuryProyect.dll' }
if (-not (Test-Path $Dll)) { throw "No existe $Dll (compilar primero)." }
if (Get-NetTCPConnection -State Listen -LocalPort $Puerto -ErrorAction SilentlyContinue) { throw "El puerto $Puerto ya esta en uso." }

$clon = 'T2Esq_Ensayo_' + [Guid]::NewGuid().ToString('N').Substring(0, 8)
$trabajo = Join-Path ([IO.Path]::GetTempPath()) $clon
New-Item -ItemType Directory $trabajo | Out-Null
$bak = Join-Path $trabajo "$clon.bak"
$cadena = "Server=$Servidor;Database=$clon;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true"
$fallos = New-Object System.Collections.Generic.List[string]

function Invoke-Sql([string]$Base, [string]$Sql) {
    $r = sqlcmd -S $Servidor -E -C -b -h -1 -W -d $Base -Q "SET NOCOUNT ON; SET QUOTED_IDENTIFIER ON; $Sql" 2>&1
    if ($LASTEXITCODE -ne 0) { throw "SQL fallo en $Base : $r" }
    return @($r | ForEach-Object { "$_".Trim() } | Where-Object { $_ })
}
function Get-Sql([string]$Base, [string]$Sql) {
    $r = sqlcmd -S $Servidor -E -C -b -h -1 -W -d $Base -Q "SET NOCOUNT ON; $Sql" 2>&1
    if ($LASTEXITCODE -ne 0) { throw "SQL fallo en $Base : $r" }
    return @($r | ForEach-Object { "$_".Trim() } | Where-Object { $_ })
}
function Test-Paso([bool]$Ok, [string]$Texto) {
    if ($Ok) { Write-Host "OK    $Texto" -ForegroundColor Green } else { Write-Host "FALLA $Texto" -ForegroundColor Red; $fallos.Add($Texto) }
}
# Conteo de filas de cada tabla y suma de cada columna decimal (solo agregados; no se extraen datos).
function Get-Agregados([string]$Base) {
    $gen = @"
SELECT 'SELECT ''' + t.name + '|#|'' + CONVERT(varchar(40), COUNT_BIG(*)) FROM ' + QUOTENAME(t.name) + ';'
FROM sys.tables t WHERE t.name <> '__EFMigrationsHistory'
UNION ALL
SELECT 'SELECT ''' + t.name + '|' + c.name + '|'' + ISNULL(CONVERT(varchar(60), SUM(CAST(' + QUOTENAME(c.name) + ' AS decimal(38,6)))), ''0'') FROM ' + QUOTENAME(t.name) + ';'
FROM sys.tables t JOIN sys.columns c ON c.object_id = t.object_id JOIN sys.types y ON y.user_type_id = c.user_type_id
WHERE y.name IN ('decimal','numeric','money')
"@
    $consultas = Get-Sql $Base $gen
    $archivo = Join-Path $trabajo 'agregados.sql'
    Set-Content -Path $archivo -Value (@('SET NOCOUNT ON;') + $consultas) -Encoding ASCII
    $r = sqlcmd -S $Servidor -E -C -b -h -1 -W -d $Base -i $archivo
    if ($LASTEXITCODE -ne 0) { throw "No se pudieron calcular los agregados de $Base" }
    $h = @{}
    foreach ($l in $r) { $p = "$l".Trim() -split '\|'; if ($p.Count -eq 3) { $h["$($p[0])|$($p[1])"] = $p[2] } }
    return $h
}
function Get-Migraciones([string]$Base) { return [int]@(Get-Sql $Base 'SELECT COUNT(*) FROM __EFMigrationsHistory')[0] }

# Nombres (no valores) de las variables de entorno que el ensayo modifica y luego restaura.
$variables = @(
    'ASPNETCORE_ENVIRONMENT'
    'ConnectionStrings__DefaultConnection'
    'Database__InitializeOnStartup'
    'Database__AllowDolarizacionFase4'
    'Admin__UserName'
    'Admin__Email'
    'Admin__Password'
    'MercadoLibre__Webhook__Enabled'
    'DataProtection__KeysPath'
    'Fiscal__CriterioV2Desde'
)
$previas = @{}; foreach ($v in $variables) { $previas[$v] = [Environment]::GetEnvironmentVariable($v) }
$app = $null

function Start-App {
    $p = Start-Process dotnet -ArgumentList @("`"$Dll`"", '--contentRoot', "`"$raiz`"", '--urls', "http://127.0.0.1:$Puerto") -PassThru -WindowStyle Hidden `
        -WorkingDirectory $raiz -RedirectStandardOutput (Join-Path $trabajo 'app.log') -RedirectStandardError (Join-Path $trabajo 'app.err')
    for ($i = 0; $i -lt 60; $i++) {
        Start-Sleep -Milliseconds 750
        if ($p.HasExited) { throw "La aplicacion termino al arrancar (codigo $($p.ExitCode))." }
        if ((Get-Codigo '/health/live') -eq 200) { return $p }
    }
    Stop-Process -Id $p.Id -Force; throw 'La aplicacion no respondio.'
}
function Get-Codigo([string]$Ruta) {
    return [int]"$(curl.exe -s -o NUL -w '%{http_code}' --max-time 60 "http://127.0.0.1:$Puerto$Ruta")"
}

try {
    $migrOrigen = Get-Migraciones $Origen
    Write-Host "Origen $Origen : $migrOrigen migraciones (solo lectura). Clon: $clon"

    Invoke-Sql 'master' "BACKUP DATABASE [$Origen] TO DISK = N'$bak' WITH COPY_ONLY, INIT, CHECKSUM" | Out-Null
    $archivos = sqlcmd -S $Servidor -E -C -b -h -1 -W -s '|' -d master -Q "SET NOCOUNT ON; RESTORE FILELISTONLY FROM DISK = N'$bak'"
    $moves = @()
    $i = 0
    foreach ($l in $archivos) {
        $p = "$l" -split '\|'
        if ($p.Count -lt 3) { continue }
        $ext = if ($p[2].Trim() -eq 'L') { 'ldf' } else { 'mdf' }
        $moves += "MOVE N'$($p[0].Trim())' TO N'$(Join-Path $trabajo "$clon`_$i.$ext")'"
        $i++
    }
    Invoke-Sql 'master' "RESTORE DATABASE [$clon] FROM DISK = N'$bak' WITH $($moves -join ', '), CHECKSUM" | Out-Null
    Test-Paso ((Get-Migraciones $clon) -eq $migrOrigen) "clon restaurado con $migrOrigen migraciones"
    $antes = Get-Agregados $clon

    # Desde aqui TODA conexion de la aplicacion va al clon. Entorno Staging: no carga user-secrets (que apuntan a la base original).
    $env:ASPNETCORE_ENVIRONMENT = 'Staging'
    $env:ConnectionStrings__DefaultConnection = $cadena
    $env:Database__InitializeOnStartup = 'false'
    $env:MercadoLibre__Webhook__Enabled = 'false'
    $env:DataProtection__KeysPath = Join-Path $trabajo 'keys'
    $env:Database__AllowDolarizacionFase4 = $null
    $env:Fiscal__CriterioV2Desde = $null
    $env:Admin__UserName = 't2esq_qa'
    $env:Admin__Email = 't2esq_qa@example.invalid'
    $env:Admin__Password = 'T2esq#' + [Guid]::NewGuid().ToString('N') + 'Aa1'
    if ($env:ConnectionStrings__DefaultConnection -notmatch "Database=T2Esq_") { throw 'La cadena no apunta al clon.' }

    # 1. Con el clon atrasado la aplicacion no atiende
    $app = Start-App
    Test-Paso ((Get-Codigo '/health/ready') -eq 503 -and (Get-Codigo '/Identity/Account/Login') -eq 503) 'clon atrasado: live 200, ready 503, login 503'
    Stop-Process -Id $app.Id -Force; $app.WaitForExit(); $app = $null
    Test-Paso ((Get-Migraciones $clon) -eq $migrOrigen) 'arrancar la aplicacion no aplico ninguna migracion'

    # 2. Si la fase 4 sigue pendiente en el origen, --migrate sin su habilitacion especifica debe fallar sin tocar nada.
    #    Si ya esta aplicada, la guarda no interviene: el paso no aplica y el paso 3 migra sin la habilitacion.
    $fase4Pendiente = [int]@(Get-Sql $clon "SELECT COUNT(*) FROM __EFMigrationsHistory WHERE MigrationId LIKE N'%[_]Credito_Dolarizacion_Fase4_Modelo'")[0] -eq 0
    $ErrorActionPreference = 'Continue'
    if ($fase4Pendiente) {
        Push-Location $raiz
        dotnet $Dll --migrate *> (Join-Path $trabajo 'migrate-sin-flag.log'); $c1 = $LASTEXITCODE
        Pop-Location
        Test-Paso ($c1 -ne 0 -and (Get-Migraciones $clon) -eq $migrOrigen) "--migrate sin Database:AllowDolarizacionFase4 falla (exit $c1) y no aplica nada"
    }
    else {
        Write-Host 'NO APLICA la fase 4 ya esta aplicada en el origen: --migrate no necesita Database:AllowDolarizacionFase4'
    }

    # 3. --migrate (habilitando SOLO el esquema de la fase 4 cuando sigue pendiente; en el clon)
    if ($fase4Pendiente) { $env:Database__AllowDolarizacionFase4 = 'true' }
    Push-Location $raiz
    dotnet $Dll --migrate *> (Join-Path $trabajo 'migrate.log'); $c2 = $LASTEXITCODE
    Pop-Location
    $env:Database__AllowDolarizacionFase4 = $null
    $ErrorActionPreference = 'Stop'
    $linea = (Get-Content (Join-Path $trabajo 'migrate.log') | Where-Object { $_ -match '^\[migrate\]' }) -join ' '
    if ($c2 -ne 0) { Get-Content (Join-Path $trabajo 'migrate.log') -Tail 30 }
    Test-Paso ($c2 -eq 0) "--migrate exit $c2 $linea"
    $migrFinal = Get-Migraciones $clon
    Write-Host "Historial del clon: $migrOrigen -> $migrFinal"

    # 4. Integridad
    $despues = Get-Agregados $clon
    $distintos = @($antes.Keys | Where-Object { $despues[$_] -ne $antes[$_] } | Sort-Object)
    Write-Host "Agregados comparados: $($antes.Count) (conteos y sumas). Distintos: $($distintos.Count)"
    foreach ($k in $distintos) { Write-Host "  $k : $($antes[$k]) -> $($despues[$k])" }
    $db = sqlcmd -S $Servidor -E -C -b -d master -Q "DBCC CHECKDB ([$clon]) WITH NO_INFOMSGS, ALL_ERRORMSGS"
    Test-Paso ($LASTEXITCODE -eq 0 -and -not ($db -match 'Msg ')) 'DBCC CHECKDB sin errores'

    # 5. Flags fiscales y de dolarizacion
    Write-Host 'Columnas de habilitacion / permiso de dolares (valores distintos):'
    $flags = Get-Sql $clon "SELECT TABLE_NAME + '|' + COLUMN_NAME FROM INFORMATION_SCHEMA.COLUMNS WHERE (COLUMN_NAME LIKE '%Habilitad%' AND (COLUMN_NAME LIKE '%Dolar%' OR TABLE_NAME LIKE '%Moneda%' OR TABLE_NAME LIKE '%Dolar%')) OR COLUMN_NAME = 'PermiteDolares' OR COLUMN_NAME LIKE '%ActualizacionAutomatica%' OR COLUMN_NAME LIKE '%RevaluacionAutomatica%' OR COLUMN_NAME LIKE '%CriterioFiscal%'"
    foreach ($f in $flags) {
        $t, $col = $f -split '\|'
        $vals = Get-Sql $clon "SELECT CONCAT(ISNULL(CONVERT(varchar(40), [$col]), 'NULL'), ' x', COUNT(*)) FROM [$t] GROUP BY [$col]"
        Write-Host "  $t.$col = $(if ($vals) { $vals -join ', ' } else { '(sin filas)' })"
    }

    # 6. Ventas y Dashboard con un usuario QA. El bootstrap no crea cuentas si ya hay un SuperAdmin activo: se desactivan SOLO en el
    #    clon y se repite --migrate (de paso comprueba que repetirlo es idempotente).
    Invoke-Sql $clon 'UPDATE AspNetUsers SET Activo = 0' | Out-Null
    $ErrorActionPreference = 'Continue'
    Push-Location $raiz
    dotnet $Dll --migrate *> (Join-Path $trabajo 'migrate-repetido.log'); $c3 = $LASTEXITCODE
    Pop-Location
    $ErrorActionPreference = 'Stop'
    Test-Paso ($c3 -eq 0 -and (Get-Migraciones $clon) -eq $migrFinal) "--migrate repetido exit $c3, sin cambios de historial"
    $app = Start-App
    Test-Paso ((Get-Codigo '/health/ready') -eq 200) 'clon migrado: /health/ready 200'
    $base = "http://127.0.0.1:$Puerto"
    function Get-Token($html) { return [regex]::Match($html, 'name="__RequestVerificationToken" type="hidden" value="([^"]+)"').Groups[1].Value }
    $login = Invoke-WebRequest "$base/Identity/Account/Login" -UseBasicParsing -SessionVariable s
    $r = Invoke-WebRequest "$base/Identity/Account/Login" -Method Post -UseBasicParsing -WebSession $s -Body @{
        'Input.UserName' = 't2esq_qa'; 'Input.Password' = $env:Admin__Password; '__RequestVerificationToken' = (Get-Token $login.Content) }
    if ($r.Content -match 'Input\.AceptaTerminos') {
        $r = Invoke-WebRequest "$base/Identity/Account/Login" -Method Post -UseBasicParsing -WebSession $s -Body @{
            'Input.NombreCompleto' = 'Ensayo T2Esq'; 'Input.AceptaTerminos' = 'true'; '__RequestVerificationToken' = (Get-Token $r.Content) }
    }
    foreach ($ruta in '/Dashboard', '/Venta') {
        $pag = Invoke-WebRequest "$base$ruta" -UseBasicParsing -WebSession $s -TimeoutSec 120 -Headers @{ Accept = 'text/html' }
        $final = $pag.BaseResponse.ResponseUri.AbsolutePath
        Test-Paso ($pag.StatusCode -eq 200 -and $final -like "$ruta*") "$ruta carga (HTTP $($pag.StatusCode), url final $final)"
    }
    $errores = @(Get-Content (Join-Path $trabajo 'app.log') | Where-Object { $_ -match '\s(fail|crit):' })
    Test-Paso ($errores.Count -eq 0) "log de la aplicacion sin errores ($($errores.Count))"
    if ($errores.Count) { Get-Content (Join-Path $trabajo 'app.log') | Select-String -Pattern '(fail|crit):' -Context 0, 4 | Select-Object -First 5 }
}
finally {
    $ErrorActionPreference = 'Continue'
    if ($app -and -not $app.HasExited) { Stop-Process -Id $app.Id -Force; $app.WaitForExit() }
    foreach ($v in $variables) { [Environment]::SetEnvironmentVariable($v, $previas[$v]) }
    sqlcmd -S $Servidor -E -C -b -d master -Q "IF DB_ID(N'$clon') IS NOT NULL BEGIN ALTER DATABASE [$clon] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [$clon]; END" | Out-Null
    Remove-Item -Recurse -Force $trabajo -ErrorAction SilentlyContinue
    Write-Host "Limpieza: clon eliminado=$(-not (Get-Sql 'master' "SELECT name FROM sys.databases WHERE name = N'$clon'")); carpeta temporal eliminada=$(-not (Test-Path $trabajo))"
    Write-Host "Origen $Origen despues del ensayo: $(Get-Migraciones $Origen) migraciones"
}
if ($fallos.Count) { Write-Host "ENSAYO CON $($fallos.Count) FALLA(S)" -ForegroundColor Red; exit 1 }
Write-Host 'ENSAYO OK' -ForegroundColor Green
