-- SOLO LECTURA. Créditos y autorizaciones que quedaron de ventas canceladas o que cambiaron de medio de pago antes de la corrección.
-- No modifica nada. Uso: sqlcmd -S <servidor> -d <base> -I -W -K ReadOnly -i creditos-reservados-sin-venta-consulta.sql
-- Una venta de las listas 1 y 3 se corrige desde la pantalla: al guardarla de nuevo (o al cancelarla) suelta el credito y cierra la
-- autorizacion. Una ya cancelada no se puede volver a guardar: su credito se cancela desde Creditos, con decision del propietario.
SET NOCOUNT ON; SET TRANSACTION ISOLATION LEVEL READ COMMITTED;
PRINT '1. Creditos sin confirmar que siguen reservando cupo y ya no corresponden a una venta a credito vigente';
SELECT c.Id AS Credito, c.Numero, c.ClienteId,
       CASE c.Estado WHEN 0 THEN 'Solicitado' WHEN 6 THEN 'PendienteConfiguracion' WHEN 7 THEN 'Configurado' END AS EstadoCredito,
       c.SaldoPendiente, c.SaldoPendienteUsd, v.Id AS Venta, v.Numero AS NumeroVenta, v.Estado AS EstadoVenta, v.TipoPago,
       CASE WHEN v.Estado = 5 THEN 'venta cancelada' ELSE 'cambio de medio de pago' END AS Causa
FROM Creditos c JOIN Ventas v ON v.CreditoId = c.Id
WHERE c.IsDeleted = 0 AND v.IsDeleted = 0 AND c.Estado IN (0, 6, 7) AND (v.Estado = 5 OR v.TipoPago <> 5)
  AND NOT EXISTS (SELECT 1 FROM Ventas o WHERE o.CreditoId = c.Id AND o.Id <> v.Id AND o.IsDeleted = 0 AND o.Estado <> 5 AND o.TipoPago = 5)
ORDER BY c.Id;
PRINT '2. Creditos ya confirmados enlazados a una venta cancelada o con otro medio (la correccion NO los toca: revisar a mano)';
SELECT c.Id AS Credito, c.Numero, c.Estado AS EstadoCredito, c.SaldoPendiente, v.Id AS Venta, v.Numero AS NumeroVenta, v.Estado AS EstadoVenta, v.TipoPago
FROM Creditos c JOIN Ventas v ON v.CreditoId = c.Id
WHERE c.IsDeleted = 0 AND v.IsDeleted = 0 AND c.Estado IN (1, 2, 8) AND (v.Estado = 5 OR v.TipoPago <> 5) ORDER BY c.Id;
PRINT '3. Autorizaciones que siguen pendientes en ventas canceladas o con otro medio de pago y un credito enlazado';
SELECT v.Id AS Venta, v.Numero, v.Estado AS EstadoVenta, v.TipoPago, v.CreditoId, v.FechaSolicitudAutorizacion
FROM Ventas v WHERE v.IsDeleted = 0 AND v.EstadoAutorizacion = 1 AND (v.Estado = 5 OR (v.TipoPago <> 5 AND v.CreditoId IS NOT NULL)) ORDER BY v.Id;
PRINT '4. Creditos sin confirmar cuya venta fue eliminada, o sin ninguna venta (los cargados a mano desde Creditos son normales)';
SELECT c.Id AS Credito, c.Numero, c.Estado AS EstadoCredito, c.SaldoPendiente, c.CreatedAt
FROM Creditos c WHERE c.IsDeleted = 0 AND c.Estado IN (0, 6, 7) AND NOT EXISTS (SELECT 1 FROM Ventas v WHERE v.CreditoId = c.Id AND v.IsDeleted = 0) ORDER BY c.Id;
