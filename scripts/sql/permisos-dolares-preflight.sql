/*
  permisos-dolares-preflight.sql  --  SOLO LECTURA.

  Tanda de permisos de dolares (2026-12-19): se retira la autorizacion general de la instalacion (A10) y las operaciones en dolares pasan a
  depender de los permisos de cada modulo. Algunos permisos EXISTENTES amplian su efecto (ver docs/dolarizacion/permisos-y-configuracion.md):

    moneda.activate, moneda.revalue      ya no exigen ademas el rol SuperAdmin (activar, revertir, recuperar y aplicar cotizacion a precios)
    configuracion.update                 tambien habilita y configura los creditos en dolares (Credito personal, seccion «Creditos en dolares»)
    configuracion.managepunitorio        tambien el punitorio en dolares (antes oculto sin la autorizacion general)
    moneda.configure                     tambien el tope del vuelto en dolares (antes oculto sin la autorizacion general)
    creditos.otorgardolarizado           sin cambios de efecto (se lista para revisar el conjunto)
    caja.dolares, ventas.pactardolares   permisos NUEVOS: el seeder solo los da a SuperAdmin

  Este script lista los roles DISTINTOS de SuperAdmin que hoy tienen alguno de esos permisos. No cambia nada: si lista filas, el propietario
  decide antes de desplegar si esos roles deben conservarlos (se quitan a mano desde Seguridad > Roles).

  Uso (sqlcmd -I obligatorio; BaseEsperada obligatoria, debe coincidir con la base a la que se conecta):
    sqlcmd -S <servidor> -E -C -I -b -W -f 65001 -d <base> -i permisos-dolares-preflight.sql -v BaseEsperada=<base>

  Salida: una fila por rol y permiso (vacia si no hay ninguno) y un veredicto final.
  Codigo de salida 0 = ningun rol distinto de SuperAdmin tiene esos permisos; 1 = hay filas para revisar (no es un error: es una decision).
*/
SET NOCOUNT ON;
GO

DECLARE @Base sysname = N'$(BaseEsperada)';
IF DB_NAME() <> @Base
    THROW 52201, 'Base de destino incorrecta (BaseEsperada no coincide con DB_NAME()). No se evalua nada.', 1;

IF OBJECT_ID(N'dbo.RolPermisos', N'U') IS NULL OR OBJECT_ID(N'dbo.AspNetRoles', N'U') IS NULL
    THROW 52202, 'Faltan las tablas de permisos (RolPermisos, AspNetRoles). No se evalua nada.', 1;

DECLARE @Permisos TABLE (Claim nvarchar(200) NOT NULL PRIMARY KEY, Efecto nvarchar(300) NOT NULL);
INSERT @Permisos VALUES
    (N'moneda.activate',               N'activar, revertir y recuperar la dolarizacion sin el rol SuperAdmin'),
    (N'moneda.revalue',                N'aplicar la cotizacion a precios sin el rol SuperAdmin'),
    (N'configuracion.update',          N'habilitar y configurar los creditos en dolares'),
    (N'configuracion.managepunitorio', N'configurar el punitorio en dolares'),
    (N'moneda.configure',              N'configurar el tope del vuelto en dolares'),
    (N'creditos.otorgardolarizado',    N'otorgar creditos en dolares (sin cambios de efecto)'),
    (N'caja.dolares',                  N'operar dolares billete (permiso nuevo)'),
    (N'ventas.pactardolares',          N'pactar ventas y presupuestos en dolares (permiso nuevo)');

DECLARE @Filas TABLE (Rol nvarchar(256) NOT NULL, Permiso nvarchar(200) NOT NULL, Efecto nvarchar(300) NOT NULL, Usuarios int NOT NULL);
INSERT @Filas
SELECT r.Name, p.Claim, p.Efecto,
       (SELECT COUNT(*) FROM dbo.AspNetUserRoles ur WHERE ur.RoleId = r.Id)
FROM dbo.RolPermisos rp
JOIN dbo.AspNetRoles r ON r.Id = rp.RoleId
JOIN @Permisos p ON p.Claim = LOWER(rp.ClaimValue)
WHERE rp.IsDeleted = 0
  AND r.Name <> N'SuperAdmin';

SELECT Rol, Permiso, Usuarios AS UsuariosConElRol, Efecto FROM @Filas ORDER BY Rol, Permiso;

DECLARE @n int = (SELECT COUNT(*) FROM @Filas);
IF @n = 0
    PRINT N'VEREDICTO: GO. Ningun rol distinto de SuperAdmin tiene permisos cuyo efecto amplia esta tanda.';
ELSE
BEGIN
    PRINT CONCAT(N'VEREDICTO: REVISAR. ', @n, N' asignacion(es) de roles distintos de SuperAdmin amplian su efecto con esta tanda: el propietario decide antes de desplegar.');
    RAISERROR (N'Hay asignaciones para revisar.', 11, 1);
END
