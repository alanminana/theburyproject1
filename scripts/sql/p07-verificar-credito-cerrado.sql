-- P-07: verificación SOLO LECTURA de que el crédito está CERRADO (cupos en $0) antes de habilitar operaciones.
-- No modifica nada (usa la tabla temporal #c de tempdb). Ejecutar con sqlcmd -I contra la base a verificar.
-- Decisión del propietario (2026-11-22): condición inicial = cupo $0 en TODOS los puntajes, montos financiables $0,
-- punitorios 0 % / período 30 / gracia 12, sin planes de cuotas. Todo se cambia luego POR PANTALLA, nunca por SQL.
-- Procedimiento: docs/puesta-en-marcha-p07-p02.md §7 y docs/cierre-credito-cupos-cero-20261122.md.
--
--   @Operando = 0 (defecto): instalación nueva, antes de abrir el crédito. Cualquier cupo > 0 es FALLA.
--   @Operando = 1: el propietario ya definió cupos a propósito. Los cupos pasan a INFO (no FALLA); el resto se informa igual.
--   @Cierre = 1: cierre de la instalación (verificar-servidor.sh --cierre, docs/instalacion-definitiva.md N-21). El punitorio
--                0 % / 30 / gracia 12 y la gracia de mora 12 (criterio 9) pasan de INFO a FALLA si no coinciden: la instalación no los
--                siembra y se cargan por pantalla antes del piloto.
--
-- Cada fila es «control | valor | esperado | estado». Cualquier FALLA detiene el procedimiento.
SET NOCOUNT ON;
DECLARE @Operando bit = 0;
DECLARE @Cierre bit = 0;

IF OBJECT_ID(N'tempdb..#c') IS NOT NULL DROP TABLE #c;
CREATE TABLE #c (n int identity(1,1), control nvarchar(160), valor nvarchar(400), esperado nvarchar(160), estado nvarchar(10));

-- 1) Cupo por puntaje (autoridad del cupo: PuntajeCreditoLimites). Un cupo activo de $0 cierra el crédito con la casilla «Validar
--    límite de crédito» en cualquier estado. Los puntajes sin fila activa no dan cupo con la casilla activada (ver 1b).
DECLARE @cuposPos nvarchar(400) = (
  SELECT STRING_AGG(CONCAT(N'puntaje ', Puntaje, N' = ', CONVERT(nvarchar(40), LimiteMonto)), N'; ')
  FROM PuntajeCreditoLimites WHERE Activo = 1 AND LimiteMonto > 0);
INSERT #c VALUES (N'Cupos por puntaje con monto > 0 (activos)', ISNULL(@cuposPos, N'ninguno'), N'ninguno',
       CASE WHEN @cuposPos IS NULL THEN N'OK' WHEN @Operando = 1 THEN N'INFO' ELSE N'FALLA' END);

INSERT #c SELECT N'Puntajes con cupo configurado y activo', CAST(COUNT(*) AS nvarchar(10)), N'(informativo: el resto no da cupo)', N'INFO'
FROM PuntajeCreditoLimites WHERE Activo = 1;

-- 1b) Puntajes sin límite configurado (decisión R-D1, 2026-12-15): con la casilla «Validar límite de crédito» apagada, el puntaje
--     cuyo cupo está desactivado se opera sin límite. Un cupo activo de $0 no se abre. Sin configuración guardada la aplicación
--     usa el valor por defecto de la casilla (activada).
DECLARE @validaLimite bit = (SELECT TOP 1 ValidarLimiteCredito FROM ConfiguracionesCredito ORDER BY Id DESC);
DECLARE @desactivados nvarchar(400) = (
  SELECT STRING_AGG(CONVERT(nvarchar(10), Puntaje), N', ') FROM PuntajeCreditoLimites WHERE Activo = 0);
INSERT #c VALUES (N'Puntajes con el cupo desactivado (sin límite configurado)',
       CONCAT(ISNULL(@desactivados, N'ninguno'), N'; casilla «Validar límite de crédito» ',
              CASE WHEN @validaLimite IS NULL THEN N'activada por defecto' WHEN @validaLimite = 1 THEN N'activada' ELSE N'desactivada' END),
       N'ninguno, o la casilla activada',
       CASE WHEN @desactivados IS NULL OR ISNULL(@validaLimite, 1) = 1 THEN N'OK' WHEN @Operando = 1 THEN N'INFO' ELSE N'FALLA' END);

-- 2) Tabla «monto máximo financiable» (solo configuración: no la consulta ninguna regla de venta; se deja en 0 igualmente).
DECLARE @montosPos nvarchar(400) = (
  SELECT STRING_AGG(CONCAT(N'puntaje ', Puntaje, N' = ', CONVERT(nvarchar(40), MontoMaximoFinanciable)), N'; ')
  FROM ConfiguracionCreditoMontosPorPuntaje WHERE Activo = 1 AND MontoMaximoFinanciable > 0);
INSERT #c VALUES (N'Montos máximos financiables > 0', ISNULL(@montosPos, N'ninguno'), N'ninguno',
       CASE WHEN @montosPos IS NULL THEN N'OK' WHEN @Operando = 1 THEN N'INFO' ELSE N'FALLA' END);

-- 3) Cupos por cliente (autorizaciones deliberadas con permiso clientes.managecreditlimits): no deben existir al inicio.
DECLARE @clientesLim int = (SELECT COUNT(*) FROM Clientes
                            WHERE IsDeleted = 0 AND (ISNULL(LimiteCredito, 0) > 0 OR ISNULL(MontoMaximoPersonalizado, 0) > 0));
INSERT #c VALUES (N'Clientes con límite manual / monto máximo personalizado > 0', CAST(@clientesLim AS nvarchar(10)), N'0',
       CASE WHEN @clientesLim = 0 THEN N'OK' WHEN @Operando = 1 THEN N'INFO' ELSE N'FALLA' END);

DECLARE @clientesCfg int = (SELECT COUNT(*) FROM ClientesCreditoConfiguraciones
                            WHERE ISNULL(LimiteOverride, 0) > 0 OR ISNULL(ExcepcionDelta, 0) > 0 OR NivelCreditoManual IS NOT NULL);
INSERT #c VALUES (N'Clientes con override de límite, excepción de cupo o puntaje manual', CAST(@clientesCfg AS nvarchar(10)), N'0',
       CASE WHEN @clientesCfg = 0 THEN N'OK' WHEN @Operando = 1 THEN N'INFO' ELSE N'FALLA' END);

-- 4) Quién puede saltear el cupo por excepción (ventas.authorize) o fijar cupos (clientes.managecreditlimits). Informativo:
--    al inicio solo debería figurar SuperAdmin; revisar antes de dar roles al personal.
INSERT #c SELECT N'Rol con permiso «' + rp.ClaimValue + N'»', r.Name, N'(informativo: solo SuperAdmin al inicio)', N'INFO'
FROM RolPermisos rp JOIN AspNetRoles r ON r.Id = rp.RoleId
WHERE rp.IsDeleted = 0 AND rp.ClaimValue IN (N'ventas.authorize', N'clientes.managecreditlimits')
GROUP BY rp.ClaimValue, r.Name;

-- 5) Planes de cuotas de Crédito Personal: informativo (sin planes activos no se puede financiar; los planes solos NO dan cupo).
INSERT #c SELECT N'Planes de Crédito Personal activos', CAST(COUNT(*) AS nvarchar(10)), N'(informativo: 0 al inicio)', N'INFO'
FROM ConfiguracionCreditoPersonalCuotas WHERE Activo = 1;

-- 6) Créditos ya existentes: una venta/crédito creado ANTES de cerrar los cupos se puede confirmar después sin volver a evaluar el cupo
--    (el cupo se evalúa al crear). En una instalación nueva debe haber 0.
DECLARE @creditos int = (SELECT COUNT(*) FROM Creditos WHERE IsDeleted = 0);
INSERT #c VALUES (N'Créditos existentes (no eliminados)', CAST(@creditos AS nvarchar(10)), N'0 en instalación nueva',
       CASE WHEN @creditos = 0 THEN N'OK' WHEN @Operando = 1 THEN N'INFO' ELSE N'FALLA' END);

-- 7) Punitorios: misma selección que ConfiguracionPunitorioService.ObtenerVigenteAsync para pesos (Moneda = 0, ModalidadCredito.PesosFijos;
--    una versión en dólares no cuenta) y la última con VigenteDesde <= hoy comercial UTC-3 (aunque esté inactiva).
--    Esperado 0 % / 30 días / gracia 12 y versión Activa. Informa; con @Cierre = 1 es FALLA si no coincide. Se edita por pantalla.
DECLARE @hoy date = CONVERT(date, DATEADD(hour, -3, SYSUTCDATETIME()));
DECLARE @pPorc decimal(18,4), @pPer int, @pGra int, @pDesde date, @pActiva bit;
SELECT TOP 1 @pPorc = Porcentaje, @pPer = PeriodoDias, @pGra = DiasGracia, @pDesde = CONVERT(date, VigenteDesde), @pActiva = Activa
FROM ConfiguracionesPunitorio WHERE IsDeleted = 0 AND Moneda = 0 AND VigenteDesde <= @hoy ORDER BY VigenteDesde DESC, Id DESC;
INSERT #c VALUES (N'Punitorio vigente hoy',
       CASE WHEN @pPer IS NULL THEN N'(sin versión vigente)'
            ELSE CONCAT(CONVERT(nvarchar(20), @pPorc), N' % / ', @pPer, N' días / gracia ', @pGra, N' (desde ', CONVERT(nvarchar(10), @pDesde),
                        CASE WHEN @pActiva = 1 THEN N', activa)' ELSE N', INACTIVA)' END) END,
       N'0 % / 30 días / gracia 12, activa',
       CASE WHEN @pPer IS NOT NULL AND @pActiva = 1 AND @pPorc = 0 AND @pPer = 30 AND @pGra = 12 THEN N'OK'
            WHEN @Cierre = 1 THEN N'FALLA' ELSE N'INFO' END);

-- 8) Gracia de la mora (Mora -> Configuración): misma fila que usa la aplicación (la primera no eliminada; sin fila, la aplicación crea
--    una con gracia 3). Esperado 12 (criterio 9). Informa; con @Cierre = 1 es FALLA si no coincide. Se edita por pantalla.
DECLARE @mGra int, @mHay bit = 0;
SELECT TOP 1 @mGra = DiasGracia, @mHay = 1 FROM ConfiguracionesMora WHERE IsDeleted = 0 ORDER BY Id;
INSERT #c VALUES (N'Gracia de la mora (días)',
       CASE WHEN @mHay = 0 THEN N'(sin configuración guardada: la aplicación usa 3)' ELSE ISNULL(CONVERT(nvarchar(10), @mGra), N'(vacía: sin gracia)') END,
       N'12',
       CASE WHEN @mGra = 12 THEN N'OK' WHEN @Cierre = 1 THEN N'FALLA' ELSE N'INFO' END);

SELECT control, valor, esperado, estado FROM #c ORDER BY n;
DECLARE @fallas int = (SELECT COUNT(*) FROM #c WHERE estado = N'FALLA');
DROP TABLE #c;
IF @fallas > 0 RAISERROR(N'RESULTADO: %d FALLA(S). No habilitar operaciones de crédito.', 16, 1, @fallas); -- con sqlcmd -b corta con código de salida distinto de 0
ELSE PRINT N'RESULTADO: sin FALLA.';
