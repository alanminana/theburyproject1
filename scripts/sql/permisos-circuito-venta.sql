-- Circuito de permisos Vendedor -> Cajero (fase 4.9). Mismo modelo y mismas marcas que scripts/ops/permisos-circuito-venta.ps1.
-- No se corre a mano: lo invoca scripts/ops/permisos-circuito-venta.sh con las variables de sqlcmd
--   Modo      = preflight | aplicar | verificar | rollback
--   Conservar = 0 | 1   (1 = no revocar ventas.invoice a Vendedor, por decision del propietario)
-- REVOCA solo ventas.invoice del rol Vendedor (baja logica); AGREGA solo lo que falte del modelo; una baja hecha a mano se respeta.
SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON;
SET XACT_ABORT ON;

DECLARE @modo nvarchar(10) = N'$(Modo)', @conservar bit = $(Conservar), @marca nvarchar(50) = N'permisos-circuito-4.9';
DECLARE @m TABLE (Accion nvarchar(7), Rol nvarchar(20), Claim nvarchar(30), Estado nvarchar(7));
INSERT INTO @m (Accion, Rol, Claim) VALUES
    (N'REVOCAR', N'Vendedor', N'ventas.invoice'),
    (N'AGREGAR', N'Vendedor', N'ventas.editdraft'),
    (N'AGREGAR', N'Cajero',   N'ventas.confirm'),
    (N'AGREGAR', N'Cajero',   N'ventas.invoice');

-- Guardas: roles y acciones del modelo presentes (las acciones las crea el seeder de la version nueva).
IF EXISTS (SELECT 1 FROM @m x WHERE NOT EXISTS (SELECT 1 FROM AspNetRoles r WHERE r.Name = x.Rol))
    RAISERROR(N'NO-GO: falta alguno de los roles Vendedor o Cajero.', 16, 1);
ELSE IF EXISTS (SELECT 1 FROM @m x WHERE NOT EXISTS (SELECT 1 FROM AccionesModulo a JOIN ModulosSistema mo ON mo.Id = a.ModuloId
                    WHERE mo.Clave + N'.' + a.Clave = x.Claim AND a.IsDeleted = 0))
    RAISERROR(N'NO-GO: falta alguna accion del modelo en el catalogo: desplegar primero la version nueva (el seeder la crea).', 16, 1);
ELSE
BEGIN
    IF @modo = N'rollback'
    BEGIN
        IF NOT EXISTS (SELECT 1 FROM RolPermisos WHERE (IsDeleted = 1 AND UpdatedBy = @marca) OR (IsDeleted = 0 AND CreatedBy = @marca))
            RAISERROR(N'NO-GO: no hay cambios marcados por este procedimiento. No se cambio nada.', 16, 1);
        ELSE
        BEGIN
            BEGIN TRAN;
            -- Reactiva lo revocado. El espejo en AspNetRoleClaims se repone solo si el rol ya tenia espejo (editado desde Seguridad > Roles):
            -- una base sembrada no lo tiene y el rollback debe dejarla como estaba. Los permisos efectivos salen de RolPermisos.
            INSERT INTO AspNetRoleClaims (RoleId, ClaimType, ClaimValue)
                SELECT rp.RoleId, N'Permission', rp.ClaimValue FROM RolPermisos rp
                WHERE rp.IsDeleted = 1 AND rp.UpdatedBy = @marca AND ISNULL(rp.CreatedBy, N'') <> @marca
                  AND EXISTS (SELECT 1 FROM AspNetRoleClaims o WHERE o.RoleId = rp.RoleId AND o.ClaimType = N'Permission')
                  AND NOT EXISTS (SELECT 1 FROM AspNetRoleClaims rc WHERE rc.RoleId = rp.RoleId AND rc.ClaimType = N'Permission' AND rc.ClaimValue = rp.ClaimValue);
            UPDATE RolPermisos SET IsDeleted = 0, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @marca + N'-rollback'
                OUTPUT N'REACTIVADO|' + inserted.ClaimValue
                WHERE IsDeleted = 1 AND UpdatedBy = @marca AND ISNULL(CreatedBy, N'') <> @marca;
            DELETE FROM RolPermisos OUTPUT N'ELIMINADO|' + deleted.ClaimValue WHERE IsDeleted = 0 AND CreatedBy = @marca;
            COMMIT;
        END
    END
    ELSE
    BEGIN
        UPDATE x SET Estado = ISNULL((SELECT TOP 1 CASE WHEN rp.IsDeleted = 1 THEN N'Baja' ELSE N'Activo' END
                                      FROM RolPermisos rp JOIN AspNetRoles r ON r.Id = rp.RoleId
                                      WHERE r.Name = x.Rol AND rp.ClaimValue = x.Claim ORDER BY rp.IsDeleted), N'Ausente')
        FROM @m x;
        UPDATE @m SET Accion = N'NADA' WHERE (Accion = N'REVOCAR' AND Estado <> N'Activo') OR (Accion = N'AGREGAR' AND Estado <> N'Ausente');
        UPDATE @m SET Accion = N'NADA' WHERE Accion = N'REVOCAR' AND @conservar = 1;

        SELECT N'plan|' + Accion + N'|' + Rol + N'|' + Claim + N'|estado actual: ' + Estado FROM @m;
        SELECT N'rol|' + r.Name + N'|' + STRING_AGG(CAST(rp.ClaimValue AS nvarchar(max)), N', ') WITHIN GROUP (ORDER BY rp.ClaimValue)
            FROM RolPermisos rp JOIN AspNetRoles r ON r.Id = rp.RoleId
            WHERE rp.IsDeleted = 0 AND rp.ClaimValue LIKE N'ventas.%' GROUP BY r.Name ORDER BY r.Name;
        SELECT N'usuario|' + u.UserName + N'|' + uc.ClaimValue + N' (permiso a nivel de usuario: solo informativo)'
            FROM AspNetUserClaims uc JOIN AspNetUsers u ON u.Id = uc.UserId
            WHERE uc.ClaimType = N'Permission' AND uc.ClaimValue IN (N'ventas.invoice', N'ventas.confirm', N'ventas.editdraft', N'ventas.update');

        IF @modo = N'verificar'
        BEGIN
            IF EXISTS (SELECT 1 FROM @m WHERE Accion IN (N'REVOCAR', N'AGREGAR'))
                RAISERROR(N'DIFERENCIAS: hay cambios del modelo sin aplicar.', 16, 1);
            ELSE IF EXISTS (SELECT 1 FROM RolPermisos rp JOIN AspNetRoles r ON r.Id = rp.RoleId
                            WHERE r.Name = N'Vendedor' AND rp.IsDeleted = 0 AND rp.ClaimValue = N'ventas.confirm')
                RAISERROR(N'DIFERENCIAS: el rol Vendedor TIENE ventas.confirm.', 16, 1);
        END
        ELSE IF @modo = N'aplicar'
        BEGIN
            BEGIN TRAN;
            DELETE rc FROM AspNetRoleClaims rc JOIN AspNetRoles r ON r.Id = rc.RoleId JOIN @m x ON x.Rol = r.Name AND x.Claim = rc.ClaimValue
                WHERE x.Accion = N'REVOCAR' AND rc.ClaimType = N'Permission';
            UPDATE rp SET IsDeleted = 1, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @marca
                OUTPUT N'REVOCADO|' + inserted.ClaimValue
                FROM RolPermisos rp JOIN AspNetRoles r ON r.Id = rp.RoleId JOIN @m x ON x.Rol = r.Name AND x.Claim = rp.ClaimValue
                WHERE x.Accion = N'REVOCAR' AND rp.IsDeleted = 0;
            INSERT INTO RolPermisos (RoleId, ModuloId, AccionId, ClaimValue, Observaciones, CreatedAt, CreatedBy, IsDeleted)
                OUTPUT N'AGREGADO|' + inserted.ClaimValue
                SELECT r.Id, a.ModuloId, a.Id, x.Claim, N'Circuito de permisos fase 4.9', SYSUTCDATETIME(), @marca, 0
                FROM @m x JOIN AspNetRoles r ON r.Name = x.Rol
                JOIN ModulosSistema mo ON x.Claim LIKE mo.Clave + N'.%'
                JOIN AccionesModulo a ON a.ModuloId = mo.Id AND mo.Clave + N'.' + a.Clave = x.Claim AND a.IsDeleted = 0
                WHERE x.Accion = N'AGREGAR';
            COMMIT;
        END
    END
END
