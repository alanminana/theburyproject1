-- Cuentas que no pueden ingresar por tener 2FA activo. SOLO LECTURA: un único SELECT, no modifica nada.
-- No muestra hashes, claves de autenticador ni códigos de recuperación: solo si existen.
-- Uso: sqlcmd -S <servidor> -d <base> -E -I -b -W -s "|" -i scripts/sql/consulta-cuentas-2fa.sql (checklist D6: docs/cierre-final/preparacion-produccion.md)
-- Cero filas = no hay cuentas afectadas.
SET NOCOUNT ON;
SELECT u.UserName, u.Activo,
       Roles = ISNULL((SELECT STRING_AGG(r.Name, ', ') FROM AspNetUserRoles ur JOIN AspNetRoles r ON r.Id = ur.RoleId WHERE ur.UserId = u.Id), '(sin rol)'),
       TieneAutenticador = CASE WHEN EXISTS (SELECT 1 FROM AspNetUserTokens t WHERE t.UserId = u.Id AND t.Name = 'AuthenticatorKey') THEN 1 ELSE 0 END,
       TieneCodigos = CASE WHEN EXISTS (SELECT 1 FROM AspNetUserTokens t WHERE t.UserId = u.Id AND t.Name = 'RecoveryCodes') THEN 1 ELSE 0 END,
       u.UltimoAcceso
FROM AspNetUsers u
WHERE u.TwoFactorEnabled = 1
ORDER BY u.Activo DESC, u.UserName;
