<#
  Instancia de PREVISUALIZACION del ERP para que el propietario revise una version (rama candidata o main) sin tocar su ERP local
  ni su base: worktree propio (sin rama), base sintetica propia en LocalDB, puerto y nombre de host propios.

    powershell -NoProfile -ExecutionPolicy Bypass -File scripts\previsualizacion-erp.ps1 -Accion Preparar [-Ref origin/main] [-SinDatos]
    powershell -NoProfile -ExecutionPolicy Bypass -File scripts\previsualizacion-erp.ps1 -Accion Iniciar
    powershell -NoProfile -ExecutionPolicy Bypass -File scripts\previsualizacion-erp.ps1 -Accion Estado
    powershell -NoProfile -ExecutionPolicy Bypass -File scripts\previsualizacion-erp.ps1 -Accion Detener

  Preparar: crea o actualiza el worktree (desacoplado en -Ref; se niega si tiene cambios), compila en bin\preview, crea la base si no
            existe, aplica migraciones a ESA base (Development: crea los usuarios de prueba) y siembra el dataset E2E sintetico
            (salvo -SinDatos). Nunca toca otra base: el nombre debe terminar en _Preview y el servidor debe ser local.
  Iniciar:  exige al menos -MinGBLibres de memoria libre y el puerto libre; arranca en segundo plano con CSP Enforce y espera el login.
  Detener:  detiene SOLO el proceso registrado en bin\preview.pid si su linea de comandos es la de esta instancia.
  Documentacion: docs/cierre-final/previsualizacion.md. Codigos de salida: 0 ok | 1 no se hizo (el motivo se imprime).
#>
param(
    [Parameter(Mandatory)][ValidateSet('Preparar', 'Iniciar', 'Estado', 'Detener')][string]$Accion,
    [string]$Ref = 'origin/main',
    [string]$Worktree = '',
    [string]$Base = 'TheBuryProject_Preview',
    [string]$Servidor = '(localdb)\MSSQLLocalDB',
    [ValidateRange(1024, 65535)][int]$Puerto = 5288,
    [ValidateRange(1, 64)][int]$MinGBLibres = 4,
    [switch]$SinDatos
)
$ErrorActionPreference = 'Continue'   # git, dotnet y sqlcmd escriben en stderr sin fallar; se controla $LASTEXITCODE

function Stop-Previa([string]$Motivo) { Write-Host "NO SE HIZO: $Motivo" -ForegroundColor Red; exit 1 }

$repo = Split-Path -Parent $PSScriptRoot
if (-not $Worktree) { $Worktree = Join-Path (Split-Path -Parent $repo) 'theburyproject1-previsualizacion' }
$Worktree = [IO.Path]::GetFullPath($Worktree)
if ($Base -notmatch '^[A-Za-z0-9_]+_Preview$') { Stop-Previa "la base '$Base' no termina en _Preview: esta herramienta solo usa bases sinteticas propias." }
if ($Servidor -notmatch '^(?i)(\(localdb\)\\.+|(\.|localhost|127\.0\.0\.1|\(local\))(\\[^,]+)?(,\d+)?)$') { Stop-Previa "el servidor '$Servidor' no es local." }
$cs = "Server=$Servidor;Database=$Base;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true"
$bin = Join-Path $Worktree 'bin\preview'
$dll = Join-Path $bin 'TheBuryProyect.dll'
$pidFile = Join-Path $Worktree 'bin\preview.pid'
$url = "http://preview.localhost:$Puerto"

function Get-Instancia {
    if (-not (Test-Path $pidFile)) { return $null }
    $id = [int](Get-Content $pidFile -Raw).Trim()
    $p = Get-CimInstance Win32_Process -Filter "ProcessId=$id" -ErrorAction SilentlyContinue
    # Un PID reciclado por otro programa no es esta instancia: se compara la linea de comandos completa.
    if ($p -and $p.CommandLine -and $p.CommandLine.Contains($dll)) { return $p }
    return $null
}

function Invoke-ConBase([scriptblock]$Bloque) {
    $previo = @{ A = $env:ASPNETCORE_ENVIRONMENT; C = $env:ConnectionStrings__DefaultConnection; I = $env:Database__InitializeOnStartup }
    $env:ASPNETCORE_ENVIRONMENT = 'Development'
    $env:ConnectionStrings__DefaultConnection = $cs
    $env:Database__InitializeOnStartup = 'false'
    try { & $Bloque } finally {
        $env:ASPNETCORE_ENVIRONMENT = $previo.A; $env:ConnectionStrings__DefaultConnection = $previo.C; $env:Database__InitializeOnStartup = $previo.I
    }
}

switch ($Accion) {
    'Preparar' {
        if (Get-Instancia) { Stop-Previa "la instancia esta en ejecucion; detenerla antes de preparar." }
        foreach ($c in 'git', 'dotnet', 'sqlcmd') { if (-not (Get-Command $c -ErrorAction SilentlyContinue)) { Stop-Previa "falta el comando '$c'." } }
        git -C $repo fetch --quiet origin
        $commit = "$(git -C $repo rev-parse --verify --quiet "$Ref^{commit}")"
        if (-not $commit) { Stop-Previa "no existe la referencia '$Ref'." }

        if (Test-Path $Worktree) {
            $lista = git -C $repo worktree list --porcelain | Where-Object { $_ -like 'worktree *' } | ForEach-Object { [IO.Path]::GetFullPath($_.Substring(9)) }
            if ($lista -notcontains $Worktree) { Stop-Previa "'$Worktree' existe y no es un worktree de este repositorio." }
            if ("$(git -C $Worktree branch --show-current)") { Stop-Previa "'$Worktree' tiene una rama; la previsualizacion usa un worktree sin rama propio." }
            if (git -C $Worktree status --porcelain --untracked-files=no) { Stop-Previa "'$Worktree' tiene cambios; no se descartan." }
            git -C $Worktree checkout --quiet --detach $commit
        } else {
            git -C $repo worktree add --quiet --detach $Worktree $commit
        }
        if ($LASTEXITCODE -ne 0 -or "$(git -C $Worktree rev-parse HEAD)" -ne $commit) { Stop-Previa "no se pudo dejar el worktree en $commit." }

        dotnet build (Join-Path $Worktree 'TheBuryProyect.csproj') -c Release -o $bin --nologo -v q
        if ($LASTEXITCODE -ne 0) { Stop-Previa "fallo la compilacion." }

        $existe = "$(sqlcmd -S $Servidor -E -b -h -1 -W -Q "SET NOCOUNT ON; SELECT COUNT(*) FROM sys.databases WHERE name = N'$Base'")".Trim()
        if ($LASTEXITCODE -ne 0) { Stop-Previa "no se pudo consultar el servidor '$Servidor'." }
        if ($existe -eq '0') {
            sqlcmd -S $Servidor -E -b -Q "CREATE DATABASE [$Base]" | Out-Null
            if ($LASTEXITCODE -ne 0) { Stop-Previa "no se pudo crear la base '$Base'." }
        }
        Push-Location $Worktree
        try { Invoke-ConBase { dotnet $dll --migrate } } finally { Pop-Location }
        if ($LASTEXITCODE -ne 0) { Stop-Previa "fallo la migracion de '$Base'." }

        if (-not $SinDatos) {
            # Dataset E2E versionado e idempotente (TheBuryProyect.Tests/E2ESeeding): clientes, productos, cajas y escenarios de mora.
            $env:E2E_SEED_CONNECTION = $cs
            try {
                Push-Location $Worktree
                dotnet test TheBuryProyect.Tests/TheBuryProyect.Tests.csproj -c Release --nologo -v q `
                    --filter 'FullyQualifiedName~GenericE2ESeedRunner.Sembrar|FullyQualifiedName~ClienteAptitudPunitorioE2ESeedRunner.Sembrar'
            } finally { Pop-Location; Remove-Item Env:E2E_SEED_CONNECTION -ErrorAction SilentlyContinue }
            if ($LASTEXITCODE -ne 0) { Stop-Previa "fallo el sembrado de datos sinteticos." }
        }
        Write-Host "Preparada: $($commit.Substring(0, 8)) en $Worktree, base $Base. Iniciar con -Accion Iniciar." -ForegroundColor Green
    }
    'Iniciar' {
        if (Get-Instancia) { Stop-Previa "ya esta en ejecucion en $url." }
        if (-not (Test-Path $dll)) { Stop-Previa "no esta preparada (falta $dll). Usar -Accion Preparar." }
        $libres = (Get-CimInstance Win32_OperatingSystem).FreePhysicalMemory / 1MB
        if ($libres -lt $MinGBLibres) { Stop-Previa ("hay {0:N1} GB libres y hacen falta {1}. Cerrar otros programas y reintentar." -f $libres, $MinGBLibres) }
        if (Get-NetTCPConnection -State Listen -LocalPort $Puerto -ErrorAction SilentlyContinue) { Stop-Previa "el puerto $Puerto esta ocupado." }

        $previoCsp = $env:Csp__Mode
        $env:Csp__Mode = 'Enforce'
        try {
            $p = Invoke-ConBase {
                Start-Process dotnet -PassThru -WindowStyle Hidden -WorkingDirectory $Worktree `
                    -ArgumentList @('exec', "`"$dll`"", '--contentRoot', "`"$Worktree`"", '--urls', "http://127.0.0.1:$Puerto") `
                    -RedirectStandardOutput (Join-Path $Worktree 'bin\preview.log') -RedirectStandardError (Join-Path $Worktree 'bin\preview.err')
            }
        } finally { $env:Csp__Mode = $previoCsp }
        Set-Content -Path $pidFile -Value $p.Id -Encoding ascii

        $ok = $false
        for ($i = 0; $i -lt 80 -and -not $ok; $i++) {
            Start-Sleep -Milliseconds 750
            if ($p.HasExited) { Stop-Previa "la aplicacion termino al arrancar (codigo $($p.ExitCode)). Ver $Worktree\bin\preview.err." }
            try { $ok = (Invoke-WebRequest "http://127.0.0.1:$Puerto/Identity/Account/Login" -UseBasicParsing -TimeoutSec 3).StatusCode -eq 200 } catch { }
        }
        if (-not $ok) { Stop-Process -Id $p.Id -Force; Stop-Previa "la aplicacion no respondio a tiempo; se detuvo." }
        $commit = "$(git -C $Worktree rev-parse --short=8 HEAD)"
        Write-Host "Previsualizacion $commit en $url (PID $($p.Id), base $Base, CSP Enforce)." -ForegroundColor Green
        Write-Host "Usuarios de prueba: administrador/Admin123!, gerente/Gerente123!, vendedor/Vendedor123!, cajero/Cajero123!."
    }
    'Estado' {
        $p = Get-Instancia
        $commit = if (Test-Path $Worktree) { "$(git -C $Worktree rev-parse --short=8 HEAD)" } else { '(sin worktree)' }
        if ($p) { Write-Host "En ejecucion: $commit en $url (PID $($p.ProcessId), base $Base)." }
        else { Write-Host "Detenida. Worktree: $Worktree ($commit). Base: $Base." }
    }
    'Detener' {
        $p = Get-Instancia
        if (-not $p) { Remove-Item $pidFile -ErrorAction SilentlyContinue; Write-Host 'No estaba en ejecucion.'; exit 0 }
        Stop-Process -Id $p.ProcessId -Force
        Remove-Item $pidFile -ErrorAction SilentlyContinue
        Write-Host "Detenida (PID $($p.ProcessId))."
    }
}
