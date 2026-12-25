/*
  DEF-01 (A6): permisos documentales granulares en una base EXISTENTE.

  Por que existe: verificar, rechazar y eliminar documentos de cliente dejan de exigir clientes.edit y pasan a exigir cada uno su
  permiso; regenerar un documento emitido Firmado exige ademas un permiso propio. Las bases reales arrancan con
  Database:InitializeOnStartup=false (el sembrador no corre al iniciar la app): este script crea las acciones nuevas y las otorga
  a los roles que HOY ya pueden hacer cada accion, para que nadie gane ni pierda acceso efectivo el dia del cambio.

    1) Crea, si faltan, las 4 acciones con los mismos datos que el sembrador (Data/Seeds/RolesPermisosSeeder.cs):
         clientes.verifydocs          Verificar documentos   (orden 11)
         clientes.rejectdocs          Rechazar documentos    (orden 12)
         clientes.deletedocs          Eliminar documentos    (orden 13)
         documentos.regeneratesigned  Regenerar firmados     (orden 9)
    2) Las otorga por EQUIVALENCIA a cualquier rol, del sistema o creado desde Seguridad, que EN ESTA BASE tenga vigente:
         clientes.update (o su alias clientes.edit) -> clientes.verifydocs, clientes.rejectdocs, clientes.deletedocs
         documentos.generate                        -> documentos.regeneratesigned
       salvo al rol del sistema Vendedor (P6, decision del propietario): verificar, rechazar y eliminar documentos de cliente y
       regenerar firmados no se le otorgan, igual que en una instalacion nueva. Si ya los tiene, no se le quitan (Seguridad > Roles).

  NO quita ni da de baja nada, NO revive una asignacion quitada (si el rol ya tiene una fila del permiso nuevo, vigente o dada de
  baja desde Seguridad, se respeta), NO toca usuarios, roles ni otros permisos y NO ejecuta el sembrador. Una accion nueva que ya
  existe dada de baja, inactiva o repetida aborta sin cambiar nada (decision manual).
  Es idempotente (la segunda corrida no inserta nada), transaccional y serializado ante ejecuciones simultaneas.

  Salida, en este orden:
    - asignaciones que otorga (Rol, PermisoOtorgado);
    - asignaciones omitidas porque el rol ya tenia el permiso nuevo quitado (Rol, PermisoOmitido, Motivo);
    - roles con un permiso nuevo vigente SIN su equivalente, para revisar en Seguridad (Rol, PermisoSinEquivalente). Aparecen,
      por ejemplo, si a un rol se le dio a mano un permiso nuevo y despues se le quito el equivalente;
    - el resumen (AccionesCreadas, AsignacionesInsertadas, AsignacionesOmitidas, ParaRevisar, DryRun).

  Uso (sqlcmd; -v es obligatorio para evitar correrlo sin querer):
    sqlcmd -S <servidor> -d <base> -I -b -i def01-permisos-documentales.sql -v DryRun=1   (ensayo: informa y revierte)
    sqlcmd -S <servidor> -d <base> -I -b -i def01-permisos-documentales.sql -v DryRun=0   (aplica)

  Antes de aplicar: respaldo verificado (BACKUP ... WITH CHECKSUM; RESTORE VERIFYONLY). Procedimiento completo en
  docs/permisos-matriz-roles.md, seccion "Aplicar DEF-01 en una base existente".
  Despues de aplicar: los permisos se recalculan en cada pedido; igual conviene que los usuarios vuelvan a iniciar sesion.
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;

DECLARE @DryRun bit = $(DryRun);
DECLARE @Autor nvarchar(256) = N'DEF-01';
DECLARE @Ahora datetime2 = SYSUTCDATETIME();

BEGIN TRANSACTION;

-- 0) Serializa ejecuciones simultaneas del script (bloqueo de aplicacion ligado a la transaccion).
DECLARE @Lock int;
EXEC @Lock = sp_getapplock @Resource = N'def01-permisos-documentales', @LockMode = N'Exclusive', @LockOwner = N'Transaction', @LockTimeout = 30000;
IF @Lock < 0
    THROW 51080, 'No se pudo obtener el bloqueo de aplicacion: hay otra ejecucion en curso.', 1;

-- 1) Modulos que deben existir (si falta alguno, aborta sin cambiar nada).
DECLARE @ModClientes int = (SELECT Id FROM dbo.ModulosSistema WHERE Clave = N'clientes' AND IsDeleted = 0);
DECLARE @ModDocumentos int = (SELECT Id FROM dbo.ModulosSistema WHERE Clave = N'documentos' AND IsDeleted = 0);
IF @ModClientes IS NULL OR @ModDocumentos IS NULL
    THROW 51081, 'Falta el modulo clientes o documentos en ModulosSistema: no se modifica nada.', 1;

-- 2) Acciones nuevas, con los mismos datos que el sembrador.
DECLARE @Acciones TABLE (
    ModuloId int NOT NULL, Clave nvarchar(50) NOT NULL, Nombre nvarchar(100) NOT NULL, Orden int NOT NULL, Permiso nvarchar(200) NOT NULL,
    PRIMARY KEY (ModuloId, Clave));
INSERT @Acciones (ModuloId, Clave, Nombre, Orden, Permiso)
SELECT v.ModuloId, v.Clave, v.Nombre, v.Orden, CASE WHEN v.ModuloId = @ModClientes THEN N'clientes.' ELSE N'documentos.' END + v.Clave
FROM (VALUES
    (@ModClientes,   N'verifydocs',       N'Verificar documentos', 11),
    (@ModClientes,   N'rejectdocs',       N'Rechazar documentos',  12),
    (@ModClientes,   N'deletedocs',       N'Eliminar documentos',  13),
    (@ModDocumentos, N'regeneratesigned', N'Regenerar firmados',    9)
) v (ModuloId, Clave, Nombre, Orden);

-- 2b) Una accion repetida en su modulo es ambigua: aborta.
IF EXISTS (
    SELECT 1 FROM @Acciones n
    JOIN dbo.AccionesModulo a WITH (UPDLOCK, HOLDLOCK) ON a.ModuloId = n.ModuloId AND a.Clave = n.Clave
    GROUP BY n.ModuloId, n.Clave HAVING COUNT(*) > 1)
    THROW 51083, 'Una de las acciones nuevas esta repetida en su modulo: no se modifica nada.', 1;

-- 2c) Una accion nueva que ya existe dada de baja o inactiva es una decision deliberada: no se revive aqui.
IF EXISTS (
    SELECT 1 FROM @Acciones n
    JOIN dbo.AccionesModulo a ON a.ModuloId = n.ModuloId AND a.Clave = n.Clave
    WHERE a.IsDeleted = 1 OR a.Activa = 0)
    THROW 51082, 'Una de las acciones nuevas existe dada de baja o inactiva: no se modifica nada (decision manual).', 1;

INSERT dbo.AccionesModulo (ModuloId, Nombre, Clave, Orden, Activa, CreatedAt, CreatedBy, IsDeleted)
SELECT n.ModuloId, n.Nombre, n.Clave, n.Orden, 1, @Ahora, @Autor, 0
FROM @Acciones n
WHERE NOT EXISTS (SELECT 1 FROM dbo.AccionesModulo a WITH (UPDLOCK, HOLDLOCK) WHERE a.ModuloId = n.ModuloId AND a.Clave = n.Clave);
DECLARE @AccionesCreadas int = @@ROWCOUNT;

-- 3) Equivalencias: quien hoy tiene VIGENTE el permiso con el que hacia la accion recibe el permiso nuevo.
DECLARE @Equivalencias TABLE (Permiso nvarchar(200) NOT NULL, Equivalente nvarchar(200) NOT NULL, PRIMARY KEY (Permiso, Equivalente));
INSERT @Equivalencias (Permiso, Equivalente) VALUES
    (N'clientes.verifydocs', N'clientes.update'),
    (N'clientes.verifydocs', N'clientes.edit'),
    (N'clientes.rejectdocs', N'clientes.update'),
    (N'clientes.rejectdocs', N'clientes.edit'),
    (N'clientes.deletedocs', N'clientes.update'),
    (N'clientes.deletedocs', N'clientes.edit'),
    (N'documentos.regeneratesigned', N'documentos.generate');

-- 3a) Candidatos: cualquier rol existente con el equivalente vigente (el permiso efectivo sale de RolPermisos.ClaimValue), salvo
--     el rol del sistema Vendedor (P6: mismo criterio que el sembrador).
--     Las tablas de trabajo que llevan RoleId no tienen clave primaria (nvarchar(450) supera los 900 bytes de una clave y SQL Server
--     avisaria en cada corrida); las filas salen de SELECT DISTINCT y ModuloId/Permiso dependen de AccionId: no hay duplicados.
DECLARE @Candidatos TABLE (RoleId nvarchar(450) NOT NULL, ModuloId int NOT NULL, AccionId int NOT NULL, Permiso nvarchar(200) NOT NULL);
INSERT @Candidatos (RoleId, ModuloId, AccionId, Permiso)
SELECT DISTINCT eq.RoleId, n.ModuloId, a.Id, n.Permiso
FROM @Acciones n
JOIN dbo.AccionesModulo a ON a.ModuloId = n.ModuloId AND a.Clave = n.Clave AND a.IsDeleted = 0
JOIN @Equivalencias e ON e.Permiso = n.Permiso
JOIN dbo.RolPermisos eq WITH (UPDLOCK, HOLDLOCK) ON LOWER(LTRIM(RTRIM(eq.ClaimValue))) = e.Equivalente AND eq.IsDeleted = 0
JOIN dbo.AspNetRoles r WITH (UPDLOCK, HOLDLOCK) ON r.Id = eq.RoleId
WHERE ISNULL(r.Name, N'') <> N'Vendedor';

-- 3b) Plan: solo los candidatos SIN ninguna fila del permiso nuevo (ni vigente ni quitada desde Seguridad).
DECLARE @Plan TABLE (RoleId nvarchar(450) NOT NULL, ModuloId int NOT NULL, AccionId int NOT NULL, Permiso nvarchar(200) NOT NULL);
INSERT @Plan (RoleId, ModuloId, AccionId, Permiso)
SELECT c.RoleId, c.ModuloId, c.AccionId, c.Permiso
FROM @Candidatos c
WHERE NOT EXISTS (SELECT 1 FROM dbo.RolPermisos x WITH (UPDLOCK, HOLDLOCK)
                  WHERE x.RoleId = c.RoleId AND (x.AccionId = c.AccionId OR LOWER(LTRIM(RTRIM(x.ClaimValue))) = c.Permiso));

-- 3c) Omitidas: el rol tenia el permiso nuevo y se lo quitaron desde Seguridad (fila dada de baja, ninguna vigente).
DECLARE @Omitidas TABLE (RoleId nvarchar(450) NOT NULL, Permiso nvarchar(200) NOT NULL);
INSERT @Omitidas (RoleId, Permiso)
SELECT DISTINCT c.RoleId, c.Permiso
FROM @Candidatos c
WHERE EXISTS (SELECT 1 FROM dbo.RolPermisos y
              WHERE y.RoleId = c.RoleId AND (y.AccionId = c.AccionId OR LOWER(LTRIM(RTRIM(y.ClaimValue))) = c.Permiso) AND y.IsDeleted = 1)
  AND NOT EXISTS (SELECT 1 FROM dbo.RolPermisos w
                  WHERE w.RoleId = c.RoleId AND (w.AccionId = c.AccionId OR LOWER(LTRIM(RTRIM(w.ClaimValue))) = c.Permiso) AND w.IsDeleted = 0);

INSERT dbo.RolPermisos (RoleId, ModuloId, AccionId, ClaimValue, CreatedAt, CreatedBy, IsDeleted)
SELECT p.RoleId, p.ModuloId, p.AccionId, p.Permiso, @Ahora, @Autor, 0
FROM @Plan p;
DECLARE @AsignacionesInsertadas int = @@ROWCOUNT;

-- 4) Para revisar: roles con un permiso nuevo vigente y SIN su equivalente vigente (este script nunca los quita).
DECLARE @ParaRevisar TABLE (RoleId nvarchar(450) NOT NULL, Permiso nvarchar(200) NOT NULL);
INSERT @ParaRevisar (RoleId, Permiso)
SELECT DISTINCT v.RoleId, n.Permiso
FROM dbo.RolPermisos v
JOIN @Acciones n ON LOWER(LTRIM(RTRIM(v.ClaimValue))) = n.Permiso
JOIN dbo.AspNetRoles r ON r.Id = v.RoleId
WHERE v.IsDeleted = 0
  AND NOT EXISTS (SELECT 1 FROM @Equivalencias e
                  JOIN dbo.RolPermisos k ON LOWER(LTRIM(RTRIM(k.ClaimValue))) = e.Equivalente AND k.IsDeleted = 0
                  WHERE e.Permiso = n.Permiso AND k.RoleId = v.RoleId);

-- 5) Verificacion previa al commit: las 4 acciones vigentes y activas, y todo candidato con una fila del permiso nuevo.
IF (SELECT COUNT(*) FROM @Acciones n
    JOIN dbo.AccionesModulo a ON a.ModuloId = n.ModuloId AND a.Clave = n.Clave AND a.IsDeleted = 0 AND a.Activa = 1) <> (SELECT COUNT(*) FROM @Acciones)
   OR EXISTS (SELECT 1 FROM @Candidatos c
              WHERE NOT EXISTS (SELECT 1 FROM dbo.RolPermisos z
                                WHERE z.RoleId = c.RoleId AND (z.AccionId = c.AccionId OR LOWER(LTRIM(RTRIM(z.ClaimValue))) = c.Permiso)))
   OR (SELECT COUNT(*) FROM @Plan) <> @AsignacionesInsertadas
    THROW 51084, 'La verificacion de acciones y asignaciones no coincide: se revierte todo.', 1;

SELECT r.Name AS Rol, p.Permiso AS PermisoOtorgado
FROM @Plan p JOIN dbo.AspNetRoles r ON r.Id = p.RoleId
ORDER BY r.Name, p.Permiso;

SELECT r.Name AS Rol, o.Permiso AS PermisoOmitido, N'Quitado desde Seguridad: no se revive' AS Motivo
FROM @Omitidas o JOIN dbo.AspNetRoles r ON r.Id = o.RoleId
ORDER BY r.Name, o.Permiso;

SELECT r.Name AS Rol, s.Permiso AS PermisoSinEquivalente
FROM @ParaRevisar s JOIN dbo.AspNetRoles r ON r.Id = s.RoleId
ORDER BY r.Name, s.Permiso;

SELECT @AccionesCreadas AS AccionesCreadas, @AsignacionesInsertadas AS AsignacionesInsertadas,
       (SELECT COUNT(*) FROM @Omitidas) AS AsignacionesOmitidas, (SELECT COUNT(*) FROM @ParaRevisar) AS ParaRevisar, @DryRun AS DryRun;

IF @DryRun = 1
BEGIN
    ROLLBACK TRANSACTION;
    PRINT 'DryRun=1: se revirtio todo (ensayo).';
END
ELSE
BEGIN
    COMMIT TRANSACTION;
    PRINT 'DryRun=0: cambios confirmados.';
END
