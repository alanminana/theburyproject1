<#
.SYNOPSIS
  Actualizacion de permisos del circuito vendedor/cajero (fase 4.9) en bases EXISTENTES. PowerShell 5.1.
  Seguro por defecto: el modo por defecto es Preflight (solo lectura) y -Base es obligatorio y explicito.

.DESCRIPTION
  El seeder (RolesPermisosSeeder) solo AGREGA permisos: en una base existente no quita ventas.invoice al Vendedor ni, segun como se arranque la
  aplicacion, garantiza que existan los permisos nuevos. Este procedimiento cierra esa brecha sin pisar permisos personalizados:

    - REVOCA solo ventas.invoice del rol Vendedor (baja logica, IsDeleted = 1, igual que Seguridad > Roles; el seeder no la revive).
    - AGREGA solo lo que falta del modelo: Vendedor + ventas.editdraft; Cajero + ventas.confirm y ventas.invoice. Si la fila ya existe (activa
      o dada de baja a mano) NO se toca: una baja explicita del propietario se respeta.
    - NO toca ningun otro rol, permiso ni usuario. Los permisos extra de Vendedor/Cajero (personalizados) y los permisos asignados a nivel de
      usuario solo se INFORMAN. -Conservar permite dejar un permiso que el propietario autorizo (p. ej. -Conservar ventas.invoice).
    - Marca en la base las filas que revoca o agrega (UpdatedBy/CreatedBy) para poder deshacerlo con -Modo Rollback; el diario en archivo es solo informativo.

  Modos:
    Preflight  (default) Solo lectura. Muestra el estado actual y lo que haria Aplicar. No modifica nada.
    Respaldo   BACKUP COPY_ONLY + CHECKSUM + RESTORE VERIFYONLY. No modifica la base.
    Aplicar    Exige token + respaldo verificado reciente + Preflight GO. Transaccion unica; escribe el diario.
    Verificar  Compara el estado con el modelo. Pasar el mismo -Conservar que se uso al aplicar.
    Rollback   Deshace lo marcado en la base por el procedimiento (reactiva lo revocado, elimina lo que agrego el procedimiento). Exige el mismo token.

  Token: -Autorizado PERM49-<yyyyMMdd> con la fecha de HOY. Sobre la base TheBuryProjectDb, los modos que escriben (Aplicar, Rollback) exigen
  ADEMAS -ConfirmarBaseReal. Los permisos rigen en el siguiente request (se calculan en vivo desde RolPermisos): no hace falta reiniciar.

  Codigos de salida: 0 = GO / OK, 2 = NO-GO (una guarda fallo, no se cambio nada), 3 = error de ejecucion.
  Estado del procedimiento: PREPARADO, NO APLICADO EN PRODUCCION. Ver docs\dolarizacion\fase-4-9-venta-comercial-usd.md.

.EXAMPLE
  .\scripts\ops\permisos-circuito-venta.ps1 -Base TheBuryDolar_f49                                   # Preflight
  .\scripts\ops\permisos-circuito-venta.ps1 -Modo Respaldo -Base TheBuryDolar_f49
  .\scripts\ops\permisos-circuito-venta.ps1 -Modo Aplicar  -Base TheBuryDolar_f49 -Autorizado PERM49-20261206
  .\scripts\ops\permisos-circuito-venta.ps1 -Modo Aplicar  -Base TheBuryDolar_f49 -Autorizado PERM49-20261206 -Conservar ventas.invoice
#>
[CmdletBinding()]
param(
    [ValidateSet('Preflight', 'Respaldo', 'Aplicar', 'Verificar', 'Rollback')]
    [string]$Modo = 'Preflight',
    [Parameter(Mandatory = $true)][string]$Base,
    [string]$Servidor = '(localdb)\MSSQLLocalDB',
    [string]$DirTrabajo = 'D:\tmp\permisos-circuito',
    [string]$Autorizado,
    [switch]$ConfirmarBaseReal,
    [string[]]$Conservar = @(),
    [int]$RespaldoMaxMinutos = 120
)

$ErrorActionPreference = 'Continue'
Set-StrictMode -Version 2
$BaseReal = 'TheBuryProjectDb'
$Marca = 'permisos-circuito-4.9'
$sellos = Get-Date -Format 'yyyyMMdd-HHmmss'
$esReal = ($Base -ieq $BaseReal)

# Modelo aprobado (rol, permiso). Revocar: solo estos. Agregar: solo estos.
$Revocar = @(@{ Rol = 'Vendedor'; Claim = 'ventas.invoice' })
$Agregar = @(
    @{ Rol = 'Vendedor'; Claim = 'ventas.editdraft' },
    @{ Rol = 'Cajero'; Claim = 'ventas.confirm' },
    @{ Rol = 'Cajero'; Claim = 'ventas.invoice' }
)
# Lo que el modelo espera en ventas.* para estos roles (lo demas se informa como personalizado).
$Esperado = @{
    'Vendedor' = @('ventas.view', 'ventas.create', 'ventas.requestexception', 'ventas.editdraft')
    'Cajero'   = @('ventas.view', 'ventas.confirm', 'ventas.invoice')
}

$DirTrabajo = [System.IO.Path]::GetFullPath($DirTrabajo)
New-Item -ItemType Directory -Force -Path (Join-Path $DirTrabajo 'logs') | Out-Null
$LogFile = Join-Path $DirTrabajo ("logs\permisos-{0}-{1}-{2}.log" -f $Modo, $Base, $sellos)
$Diario = Join-Path $DirTrabajo ("diario-{0}.txt" -f $Base)

function Log([string]$m) {
    $l = "{0} {1}" -f (Get-Date -Format 'HH:mm:ss'), $m
    Write-Host $l
    Add-Content -Path $LogFile -Value $l -Encoding UTF8
}
$script:NoGo = 0
function Guarda([string]$nombre, [bool]$ok, [string]$detalle) {
    if ($ok) { Log ("[GO]    {0} - {1}" -f $nombre, $detalle) }
    else { Log ("[NO-GO] {0} - {1}" -f $nombre, $detalle); $script:NoGo++ }
}
function Salir([int]$codigo, [string]$msg) {
    Log $msg
    Log ("Log: {0}" -f $LogFile)
    exit $codigo
}

function Sql([string]$db, [string]$sql) {
    $out = & sqlcmd -S $Servidor -d $db -E -C -I -b -h -1 -W -s '|' -f 65001 -Q ("SET NOCOUNT ON; " + $sql) 2>&1 | ForEach-Object { "$_" }
    if ($LASTEXITCODE -ne 0) { throw ("sqlcmd fallo: " + ($out -join ' / ')) }
    $filas = @()
    foreach ($l in $out) { if ($l.Trim().Length -gt 0) { $filas += , @($l.Split('|')) } }
    return , $filas
}
function Escalar([string]$db, [string]$sql) {
    $f = Sql $db $sql
    if ($f.Count -eq 0) { return $null }
    return $f[0][0]
}
function Lit([string]$s) { return "N'" + $s.Replace("'", "''") + "'" }

# --- guardas comunes --------------------------------------------------------------------------------------------------
function GuardasLectura {
    $existe = ([int](Escalar 'master' ("SELECT COUNT(*) FROM sys.databases WHERE name = {0} AND database_id > 4" -f (Lit $Base))) -eq 1)
    Guarda 'Base' $existe ("{0} {1}" -f $Base, $(if ($esReal) { '(BASE REAL)' } else { '(no es la base real)' }))
    if (-not $existe) { Salir 2 'NO-GO: la base no existe.' }
    $tablas = [int](Escalar $Base "SELECT COUNT(*) FROM sys.tables WHERE name IN (N'RolPermisos', N'AccionesModulo', N'ModulosSistema', N'AspNetRoles', N'AspNetRoleClaims', N'AspNetUserClaims')")
    Guarda 'Esquema' ($tablas -eq 6) ("tablas de permisos presentes: {0}/6" -f $tablas)
    if ($tablas -ne 6) { Salir 2 'NO-GO: esquema de permisos incompleto.' }
    foreach ($rol in (($Revocar + $Agregar) | ForEach-Object { $_.Rol } | Sort-Object -Unique)) {
        $n = [int](Escalar $Base ("SELECT COUNT(*) FROM AspNetRoles WHERE Name = {0}" -f (Lit $rol)))
        Guarda ("Rol " + $rol) ($n -eq 1) ("filas: {0}" -f $n)
    }
    foreach ($c in $Agregar) {
        $partes = $c.Claim.Split('.')
        $n = [int](Escalar $Base ("SELECT COUNT(*) FROM AccionesModulo a JOIN ModulosSistema m ON m.Id = a.ModuloId WHERE m.Clave = {0} AND a.Clave = {1} AND a.IsDeleted = 0" -f (Lit $partes[0]), (Lit $partes[1])))
        Guarda ("Accion " + $c.Claim) ($n -eq 1) $(if ($n -eq 1) { 'definida en el catalogo' } else { 'NO existe: arrancar primero la version nueva de la aplicacion (el seeder la crea)' })
    }
}

function Estado([string]$rol, [string]$claim) {
    # Devuelve: Activo | Baja | Ausente
    $f = Sql $Base ("SELECT TOP 1 CASE WHEN rp.IsDeleted = 1 THEN 'Baja' ELSE 'Activo' END FROM RolPermisos rp JOIN AspNetRoles r ON r.Id = rp.RoleId WHERE r.Name = {0} AND rp.ClaimValue = {1} ORDER BY rp.IsDeleted" -f (Lit $rol), (Lit $claim))
    if ($f.Count -eq 0) { return 'Ausente' }
    return $f[0][0]
}

function Informe {
    Log '--- Estado actual de ventas.* por rol del circuito ---'
    foreach ($rol in $Esperado.Keys) {
        $activos = @((Sql $Base ("SELECT rp.ClaimValue FROM RolPermisos rp JOIN AspNetRoles r ON r.Id = rp.RoleId WHERE r.Name = {0} AND rp.IsDeleted = 0 AND rp.ClaimValue LIKE N'ventas.%' ORDER BY rp.ClaimValue" -f (Lit $rol))) | ForEach-Object { $_[0] })
        $usuarios = [int](Escalar $Base ("SELECT COUNT(*) FROM AspNetUserRoles ur JOIN AspNetRoles r ON r.Id = ur.RoleId WHERE r.Name = {0}" -f (Lit $rol)))
        Log ("{0} ({1} usuario/s): {2}" -f $rol, $usuarios, ($activos -join ', '))
        $extra = @($activos | Where-Object { $Esperado[$rol] -notcontains $_ })
        $falta = @($Esperado[$rol] | Where-Object { $activos -notcontains $_ })
        if ($extra.Count -gt 0) { Log ("    personalizados (NO se tocan salvo lo revocable del modelo): {0}" -f ($extra -join ', ')) }
        if ($falta.Count -gt 0) { Log ("    del modelo que faltan: {0}" -f ($falta -join ', ')) }
    }
    $puedeConfirmar = @((Sql $Base "SELECT DISTINCT r.Name FROM RolPermisos rp JOIN AspNetRoles r ON r.Id = rp.RoleId WHERE rp.IsDeleted = 0 AND rp.ClaimValue = N'ventas.confirm' ORDER BY r.Name") | ForEach-Object { $_[0] })
    Log ("Roles con ventas.confirm (pueden confirmar): {0}" -f ($puedeConfirmar -join ', '))
    $porUsuario = Sql $Base "SELECT u.UserName, uc.ClaimValue FROM AspNetUserClaims uc JOIN AspNetUsers u ON u.Id = uc.UserId WHERE uc.ClaimType = N'Permission' AND uc.ClaimValue IN (N'ventas.invoice', N'ventas.confirm', N'ventas.editdraft', N'ventas.update') ORDER BY u.UserName"
    if ($porUsuario.Count -gt 0) { Log ("Permisos de ventas asignados a nivel de USUARIO (solo informativo, no se tocan): {0}" -f (($porUsuario | ForEach-Object { $_[0] + ':' + $_[1] }) -join ', ')) }
}

function PlanDeAccion {
    $plan = @()
    foreach ($c in $Revocar) {
        $conserva = $Conservar -contains $c.Claim
        $e = Estado $c.Rol $c.Claim
        if ($e -eq 'Activo' -and $conserva) { $plan += [pscustomobject]@{ Accion = 'CONSERVAR'; Rol = $c.Rol; Claim = $c.Claim; Motivo = 'decision del propietario (-Conservar)' } }
        elseif ($e -eq 'Activo') { $plan += [pscustomobject]@{ Accion = 'REVOCAR'; Rol = $c.Rol; Claim = $c.Claim; Motivo = 'baja logica (igual que Seguridad > Roles)' } }
        else { $plan += [pscustomobject]@{ Accion = 'NADA'; Rol = $c.Rol; Claim = $c.Claim; Motivo = "ya esta $e" } }
    }
    foreach ($c in $Agregar) {
        $e = Estado $c.Rol $c.Claim
        if ($e -eq 'Ausente') { $plan += [pscustomobject]@{ Accion = 'AGREGAR'; Rol = $c.Rol; Claim = $c.Claim; Motivo = 'falta del modelo' } }
        elseif ($e -eq 'Baja') { $plan += [pscustomobject]@{ Accion = 'RESPETAR'; Rol = $c.Rol; Claim = $c.Claim; Motivo = 'dado de baja a mano: no se revive' } }
        else { $plan += [pscustomobject]@{ Accion = 'NADA'; Rol = $c.Rol; Claim = $c.Claim; Motivo = 'ya esta activo' } }
    }
    return $plan
}

function MostrarPlan($plan) {
    Log '--- Plan ---'
    foreach ($p in $plan) { Log ("{0,-9} {1,-9} {2,-18} {3}" -f $p.Accion, $p.Rol, $p.Claim, $p.Motivo) }
}

function ExigirAutorizacion {
    $esperado = 'PERM49-' + (Get-Date -Format 'yyyyMMdd')
    Guarda 'Token' ($Autorizado -ceq $esperado) ("se espera -Autorizado {0}" -f $esperado)
    if ($esReal) { Guarda 'Base real' $ConfirmarBaseReal.IsPresent 'la base real exige -ConfirmarBaseReal' }
}

function UltimoRespaldo {
    $f = Get-ChildItem -Path $DirTrabajo -Filter ("{0}-*.bak" -f $Base) -File -ErrorAction SilentlyContinue | Sort-Object LastWriteTime -Descending | Select-Object -First 1
    return $f
}

# --- modos ------------------------------------------------------------------------------------------------------------
Log ("== permisos-circuito-venta | modo {0} | base {1} | servidor {2} ==" -f $Modo, $Base, $Servidor)

switch ($Modo) {
    'Preflight' {
        GuardasLectura
        Informe
        MostrarPlan (PlanDeAccion)
        if ($script:NoGo -gt 0) { Salir 2 ("NO-GO: {0} guarda/s fallaron. No se cambio nada." -f $script:NoGo) }
        Salir 0 'GO (solo lectura): nada modificado.'
    }
    'Respaldo' {
        GuardasLectura
        $bak = Join-Path $DirTrabajo ("{0}-{1}.bak" -f $Base, $sellos)
        $r = Sql 'master' ("BACKUP DATABASE [{0}] TO DISK = {1} WITH COPY_ONLY, CHECKSUM, INIT; RESTORE VERIFYONLY FROM DISK = {1} WITH CHECKSUM;" -f $Base.Replace(']', ']]'), (Lit $bak))
        Salir 0 ("Respaldo verificado: {0}" -f $bak)
    }
    'Aplicar' {
        GuardasLectura
        ExigirAutorizacion
        $bak = UltimoRespaldo
        $reciente = ($null -ne $bak) -and (((Get-Date) - $bak.LastWriteTime).TotalMinutes -le $RespaldoMaxMinutos)
        Guarda 'Respaldo' $reciente $(if ($null -ne $bak) { "{0} ({1:N0} min)" -f $bak.Name, ((Get-Date) - $bak.LastWriteTime).TotalMinutes } else { 'no hay respaldo: correr -Modo Respaldo' })
        Informe
        $plan = PlanDeAccion
        MostrarPlan $plan
        if ($script:NoGo -gt 0) { Salir 2 ("NO-GO: {0} guarda/s fallaron. No se cambio nada." -f $script:NoGo) }

        $sql = New-Object System.Text.StringBuilder
        [void]$sql.AppendLine('SET XACT_ABORT ON; BEGIN TRAN;')
        foreach ($p in ($plan | Where-Object { $_.Accion -eq 'REVOCAR' })) {
            [void]$sql.AppendLine(("UPDATE rp SET IsDeleted = 1, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = {0} OUTPUT N'REVOCADO|' + CAST(inserted.Id AS nvarchar(20)) FROM RolPermisos rp JOIN AspNetRoles r ON r.Id = rp.RoleId WHERE r.Name = {1} AND rp.ClaimValue = {2} AND rp.IsDeleted = 0;" -f (Lit $Marca), (Lit $p.Rol), (Lit $p.Claim)))
            # Espejo de claims del rol (lo que hace RolService.SyncRoleClaimsAsync); los permisos efectivos salen de RolPermisos.
            [void]$sql.AppendLine(("DELETE rc FROM AspNetRoleClaims rc JOIN AspNetRoles r ON r.Id = rc.RoleId WHERE r.Name = {0} AND rc.ClaimType = N'Permission' AND rc.ClaimValue = {1};" -f (Lit $p.Rol), (Lit $p.Claim)))
        }
        foreach ($p in ($plan | Where-Object { $_.Accion -eq 'AGREGAR' })) {
            $partes = $p.Claim.Split('.')
            [void]$sql.AppendLine(("INSERT INTO RolPermisos (RoleId, ModuloId, AccionId, ClaimValue, Observaciones, CreatedAt, CreatedBy, IsDeleted) OUTPUT N'AGREGADO|' + CAST(inserted.Id AS nvarchar(20)) SELECT r.Id, a.ModuloId, a.Id, {0}, {1}, SYSUTCDATETIME(), {2}, 0 FROM AspNetRoles r CROSS JOIN AccionesModulo a JOIN ModulosSistema m ON m.Id = a.ModuloId WHERE r.Name = {3} AND m.Clave = {4} AND a.Clave = {5} AND a.IsDeleted = 0 AND NOT EXISTS (SELECT 1 FROM RolPermisos x WHERE x.RoleId = r.Id AND x.ModuloId = a.ModuloId AND x.AccionId = a.Id);" -f (Lit $p.Claim), (Lit 'Circuito de permisos fase 4.9'), (Lit $Marca), (Lit $p.Rol), (Lit $partes[0]), (Lit $partes[1])))
        }
        [void]$sql.AppendLine('COMMIT;')
        $filas = Sql $Base $sql.ToString()
        $lineas = @($filas | ForEach-Object { $_[0] + '|' + $_[1] })
        # La fuente de verdad del Rollback es la propia base (filas marcadas con $Marca en UpdatedBy/CreatedBy), no este archivo:
        # el diario es solo un registro legible. Un fallo al escribirlo no invalida lo aplicado ni impide el Rollback.
        foreach ($l in $lineas) { Log ("  {0}" -f $l) }
        try {
            Add-Content -Path $Diario -Value ("# {0} {1} servidor={2} base={3}" -f $sellos, $Marca, $Servidor, $Base) -Encoding UTF8 -ErrorAction Stop
            foreach ($l in $lineas) { Add-Content -Path $Diario -Value $l -Encoding UTF8 -ErrorAction Stop }
            Log ("Diario: {0}" -f $Diario)
        } catch {
            Log ("ADVERTENCIA: no se pudo escribir el diario ({0}). El Rollback no lo necesita: usa las marcas de la base." -f $_.Exception.Message)
        }
        Salir 0 ("APLICADO: {0} cambio/s en una transaccion. Verificar con -Modo Verificar." -f $lineas.Count)
    }
    'Verificar' {
        GuardasLectura
        Informe
        $plan = PlanDeAccion
        MostrarPlan $plan
        $pendientes = @($plan | Where-Object { $_.Accion -in @('REVOCAR', 'AGREGAR') })
        Guarda 'Modelo aplicado' ($pendientes.Count -eq 0) $(if ($pendientes.Count -eq 0) { 'sin diferencias con el modelo' } else { "{0} cambio/s pendiente/s" -f $pendientes.Count })
        $vend = Estado 'Vendedor' 'ventas.invoice'
        $cajConf = Estado 'Cajero' 'ventas.confirm'
        $puedenConfirmarVendedor = [int](Escalar $Base "SELECT COUNT(*) FROM RolPermisos rp JOIN AspNetRoles r ON r.Id = rp.RoleId WHERE r.Name = N'Vendedor' AND rp.IsDeleted = 0 AND rp.ClaimValue = N'ventas.confirm'")
        Guarda 'Vendedor no confirma' ($puedenConfirmarVendedor -eq 0) $(if ($puedenConfirmarVendedor -eq 0) { 'el rol Vendedor no tiene ventas.confirm' } else { 'el rol Vendedor TIENE ventas.confirm (personalizado)' })
        Log ("Vendedor/ventas.invoice: {0} | Cajero/ventas.confirm: {1}" -f $vend, $cajConf)
        if ($script:NoGo -gt 0) { Salir 2 ("DIFERENCIAS: {0}" -f $script:NoGo) }
        Salir 0 'OK: el estado coincide con el modelo.'
    }
    'Rollback' {
        GuardasLectura
        ExigirAutorizacion
        # Identidad por base: el Rollback solo toca filas de ESTA base marcadas por este procedimiento (no depende de un archivo).
        $revocados = @((Sql $Base ("SELECT Id FROM RolPermisos WHERE IsDeleted = 1 AND UpdatedBy = {0} AND ISNULL(CreatedBy, N'') <> {0}" -f (Lit $Marca))) | ForEach-Object { $_[0] })
        $agregados = @((Sql $Base ("SELECT Id FROM RolPermisos WHERE IsDeleted = 0 AND CreatedBy = {0}" -f (Lit $Marca))) | ForEach-Object { $_[0] })
        Guarda 'Cambios marcados' (($revocados.Count + $agregados.Count) -gt 0) ("{0} revocado/s y {1} agregado/s por este procedimiento en {2}" -f $revocados.Count, $agregados.Count, $Base)
        if ($script:NoGo -gt 0) { Salir 2 ("NO-GO: {0} guarda/s fallaron. No se cambio nada." -f $script:NoGo) }
        $sql = 'SET XACT_ABORT ON; BEGIN TRAN;'
        foreach ($id in $revocados) { $sql += (" UPDATE RolPermisos SET IsDeleted = 0, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = {0} OUTPUT N'REACTIVADO|' + CAST(inserted.Id AS nvarchar(20)) WHERE Id = {1} AND IsDeleted = 1 AND UpdatedBy = {2};" -f (Lit ($Marca + '-rollback')), [int]$id, (Lit $Marca)) }
        # Las filas agregadas las creo este procedimiento (CreatedBy = marca): se eliminan, no se dejan como baja (una baja se leeria como decision del propietario).
        foreach ($id in $agregados) { $sql += (" DELETE FROM RolPermisos OUTPUT N'ELIMINADO|' + CAST(deleted.Id AS nvarchar(20)) WHERE Id = {0} AND CreatedBy = {1} AND IsDeleted = 0;" -f [int]$id, (Lit $Marca)) }
        $sql += ' COMMIT;'
        $filas = Sql $Base $sql
        foreach ($f in $filas) { Log ("  {0}|{1}" -f $f[0], $f[1]) }
        if (Test-Path $Diario) { Move-Item -Path $Diario -Destination ($Diario + '.deshecho-' + $sellos) -Force }
        Salir 0 ("ROLLBACK aplicado: {0} reactivado/s, {1} agregado/s eliminado/s." -f $revocados.Count, $agregados.Count)
    }
}
