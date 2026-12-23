-- SOLO LECTURA. Ventas a credito sin confirmar: cuales se cancelarian solas por falta de movimiento con el plazo @Dias, cuales no
-- y por que, y cuales hay que revisar a mano. Es el mismo criterio que Configuracion > Creditos y mora > Ventas a credito sin
-- confirmar (VencimientoCreditoRegla); VencimientoCreditosSqlServerTests compara las dos listas sobre datos sembrados.
-- No modifica nada. Uso: sqlcmd -S <servidor> -d <base> -I -W -K ReadOnly -i creditos-vencimiento-simulacion.sql
-- Para otro plazo, cambiar el valor de @Dias abajo (dias sin movimiento; debe ser 1 o mas).
-- Resultados: 1) resumen por resultado (Resultado, Tipo, Descripcion, Cantidad); 2) un renglon por credito sin confirmar que reserva
-- cupo, con su venta, el ultimo movimiento, el cupo que libera y el porque (Codigo, igual al de la pantalla).
SET NOCOUNT ON; SET TRANSACTION ISOLATION LEVEL READ COMMITTED;

DECLARE @Dias int = 7;
DECLARE @AhoraUtc datetime2 = SYSUTCDATETIME();
DECLARE @Limite datetime2 = DATEADD(day, -@Dias, @AhoraUtc);

DECLARE @d TABLE (
    Credito int NOT NULL PRIMARY KEY,
    NumeroCredito nvarchar(50) NULL,
    ClienteId int NOT NULL,
    Venta int NULL,
    NumeroVenta nvarchar(50) NULL,
    VentaEliminada bit NULL,
    EstadoVenta int NULL,
    TipoPago int NULL,
    EstadoCredito int NOT NULL,
    Moneda nvarchar(10) NOT NULL,
    CupoPesos decimal(18, 2) NOT NULL,
    CupoUsd decimal(18, 2) NULL,
    UltimaActividadUtc datetime2 NOT NULL,
    DiasSinActividad bigint NOT NULL,
    CierraAutorizacion bit NOT NULL,
    Caso nvarchar(30) NOT NULL,
    Codigo nvarchar(30) NOT NULL,
    Resultado nvarchar(20) NOT NULL);

-- Poblacion: creditos no borrados sin confirmar (0 Solicitado, 6 PendienteConfiguracion, 7 Configurado) que reservan cupo en su moneda.
-- Ventas: Estado 1 Presupuesto, 2 Confirmada, 3 Facturada, 4 Entregada, 5 Cancelada, 7 PendienteFinanciacion; TipoPago 5 = credito personal.
-- MovimientosCaja.Concepto 5 = anticipo de credito (ReferenciaId es el credito en los historicos). Los registros dados de baja cuentan.
WITH pob AS (
    SELECT c.Id, c.Numero, c.ClienteId, c.Estado, c.Modalidad, c.SaldoPendiente, c.SaldoPendienteUsd,
           COALESCE(c.UpdatedAt, c.CreatedAt) AS ActCredito
    FROM Creditos c
    WHERE c.IsDeleted = 0 AND c.Estado IN (0, 6, 7)
      AND ((c.Modalidad = 0 AND c.SaldoPendiente > 0) OR (c.Modalidad = 1 AND c.SaldoPendienteUsd > 0))
),
cuenta AS (
    SELECT p.Id AS Credito,
           (SELECT COUNT(*) FROM Ventas v WHERE v.CreditoId = p.Id) AS NVentas,
           (SELECT COUNT(*) FROM Ventas v WHERE v.CreditoId = p.Id AND v.IsDeleted = 0 AND v.Estado <> 5) AS NVigentes,
           COALESCE(
               (SELECT MAX(v.Id) FROM Ventas v WHERE v.CreditoId = p.Id AND v.IsDeleted = 0 AND v.Estado <> 5),
               (SELECT MAX(v.Id) FROM Ventas v WHERE v.CreditoId = p.Id AND v.IsDeleted = 0),
               (SELECT MAX(v.Id) FROM Ventas v WHERE v.CreditoId = p.Id)) AS Venta,
           CASE WHEN EXISTS (SELECT 1 FROM Cuotas cu WHERE cu.CreditoId = p.Id) THEN 1 ELSE 0 END AS TieneCuotas,
           CASE WHEN EXISTS (SELECT 1 FROM MovimientosCaja m WHERE m.Concepto = 5
                                 AND (m.ReferenciaId = p.Id OR m.VentaId IN (SELECT v.Id FROM Ventas v WHERE v.CreditoId = p.Id)))
                THEN 1 ELSE 0 END AS TieneAnticipo,
           CASE WHEN EXISTS (SELECT 1 FROM MovimientosCaja m JOIN Ventas v ON v.Id = m.VentaId WHERE v.CreditoId = p.Id)
                  OR EXISTS (SELECT 1 FROM MovimientosCajaDolares m JOIN Ventas v ON v.Id = m.VentaId WHERE v.CreditoId = p.Id)
                THEN 1 ELSE 0 END AS TieneCaja,
           CASE WHEN EXISTS (SELECT 1 FROM Facturas f JOIN Ventas v ON v.Id = f.VentaId WHERE v.CreditoId = p.Id) THEN 1 ELSE 0 END AS TieneFactura,
           CASE WHEN EXISTS (SELECT 1 FROM Devoluciones dv JOIN Ventas v ON v.Id = dv.VentaId WHERE v.CreditoId = p.Id) THEN 1 ELSE 0 END AS TieneDevolucion,
           CASE WHEN EXISTS (SELECT 1 FROM Ventas v WHERE v.CreditoId = p.Id
                                 AND (v.Estado IN (2, 3, 4) OR v.FechaConfirmacion IS NOT NULL OR v.FechaFacturacion IS NOT NULL OR v.FechaEntrega IS NOT NULL))
                THEN 1 ELSE 0 END AS Confirmada,
           CASE WHEN EXISTS (SELECT 1 FROM ContratosVentaCredito k WHERE k.IsDeleted = 0
                                 AND (k.CreditoId = p.Id OR k.VentaId IN (SELECT v.Id FROM Ventas v WHERE v.CreditoId = p.Id)))
                THEN 1 ELSE 0 END AS ContratoVigente,
           CASE WHEN EXISTS (SELECT 1 FROM ContratosVentaCredito k WHERE k.IsDeleted = 1
                                 AND (k.CreditoId = p.Id OR k.VentaId IN (SELECT v.Id FROM Ventas v WHERE v.CreditoId = p.Id)))
                THEN 1 ELSE 0 END AS ContratoSinEfecto
    FROM pob p
),
caso AS (
    SELECT p.Id, p.Numero, p.ClienteId, p.Estado, p.Modalidad, p.SaldoPendiente, p.SaldoPendienteUsd, k.*,
           ve.Numero AS NumeroVenta, ve.IsDeleted AS VentaEliminada, ve.Estado AS EstadoVenta, ve.TipoPago,
           CASE WHEN ve.IsDeleted = 0 AND ve.EstadoAutorizacion = 1 THEN 1 ELSE 0 END AS CierraAutorizacion,
           CASE
               WHEN k.NVigentes = 1 AND ve.TipoPago = 5 AND ve.Estado = 7 AND p.Estado = 6 AND ve.FechaConfiguracionCredito IS NULL THEN N'BorradorSinPlan'
               WHEN k.NVigentes = 1 AND ve.TipoPago = 5 AND ve.Estado = 1 AND p.Estado = 7 THEN N'PlanSinContrato'
               WHEN k.NVigentes = 1 AND ve.TipoPago = 5 THEN N'Ninguno'
               WHEN k.NVigentes = 1 THEN N'VentaConOtroMedio'
               WHEN k.NVigentes = 0 AND ve.IsDeleted = 0 THEN N'VentaCancelada'
               WHEN k.NVigentes = 0 AND ve.Id IS NOT NULL THEN N'VentaEliminada'
               ELSE N'Ninguno'
           END AS Caso,
           -- Con la venta a credito vigente cuentan su movimiento, el del credito y el de su autorizacion; si no, solo el del credito.
           CASE WHEN k.NVigentes = 1 AND ve.TipoPago = 5
                THEN (SELECT MAX(x.Fecha) FROM (VALUES (p.ActCredito), (COALESCE(ve.UpdatedAt, ve.CreatedAt)),
                                                       (ve.FechaSolicitudAutorizacion), (ve.FechaAutorizacion)) x(Fecha))
                ELSE p.ActCredito
           END AS Actividad
    FROM pob p
    JOIN cuenta k ON k.Credito = p.Id
    LEFT JOIN Ventas ve ON ve.Id = k.Venta
),
decision AS (
    SELECT c.*,
           CASE
               WHEN c.NVentas = 0 THEN N'SIN_VENTA'
               WHEN c.TieneCuotas = 1 THEN N'CUOTAS'
               WHEN c.TieneAnticipo = 1 THEN N'ANTICIPO'
               WHEN c.TieneCaja = 1 THEN N'CAJA'
               WHEN c.TieneFactura = 1 THEN N'FACTURA'
               WHEN c.TieneDevolucion = 1 THEN N'DEVOLUCION'
               WHEN c.Confirmada = 1 THEN N'CONFIRMADA'
               WHEN c.NVigentes > 1 THEN N'VARIAS_VENTAS'
               WHEN c.ContratoVigente = 1 THEN N'CONTRATO'
               WHEN c.ContratoSinEfecto = 1 THEN N'CONTRATO_SIN_EFECTO'
               WHEN c.Caso = N'Ninguno' THEN N'ESTADO'
               WHEN c.Actividad > @Limite THEN N'RECIENTE'
               ELSE N'VENCE'
           END AS Codigo
    FROM caso c
)
INSERT @d (Credito, NumeroCredito, ClienteId, Venta, NumeroVenta, VentaEliminada, EstadoVenta, TipoPago, EstadoCredito, Moneda,
           CupoPesos, CupoUsd, UltimaActividadUtc, DiasSinActividad, CierraAutorizacion, Caso, Codigo, Resultado)
SELECT d.Id, d.Numero, d.ClienteId, d.Venta, d.NumeroVenta, d.VentaEliminada, d.EstadoVenta, d.TipoPago, d.Estado,
       CASE WHEN d.Modalidad = 1 THEN N'Dolares' ELSE N'Pesos' END,
       CASE WHEN d.Modalidad = 1 THEN 0 ELSE d.SaldoPendiente END,
       CASE WHEN d.Modalidad = 1 THEN d.SaldoPendienteUsd END,
       d.Actividad,
       CASE WHEN d.Actividad >= @AhoraUtc THEN 0 ELSE DATEDIFF_BIG(millisecond, d.Actividad, @AhoraUtc) / 86400000 END,
       d.CierraAutorizacion, d.Caso, d.Codigo,
       CASE WHEN d.Codigo = N'VENCE' THEN N'Venceria'
            WHEN d.Codigo IN (N'SIN_VENTA', N'VARIAS_VENTAS', N'CONTRATO', N'CONTRATO_SIN_EFECTO', N'ESTADO') THEN N'Revisar a mano'
            ELSE N'No vence' END
FROM decision d;

PRINT N'Plazo: ' + CAST(@Dias AS nvarchar(10)) + N' dias sin movimiento. Ultimo movimiento anterior o igual a '
    + CONVERT(nvarchar(30), @Limite, 126) + N' (UTC) vence.';

SELECT r.Resultado, N'Resultado' AS Tipo, r.Descripcion, COUNT(d.Credito) AS Cantidad
FROM (VALUES (1, N'Venceria', N'Se cancelaria sola y liberaria el cupo'),
             (2, N'Revisar a mano', N'No vence sola: decidir a mano (sin venta, varias ventas, contrato o un paso que no vence)'),
             (3, N'No vence', N'Tiene una operacion real o un movimiento reciente')) r(Orden, Resultado, Descripcion)
LEFT JOIN @d d ON d.Resultado = r.Resultado
GROUP BY r.Orden, r.Resultado, r.Descripcion
ORDER BY r.Orden;

SELECT d.Credito, d.NumeroCredito, d.ClienteId, d.Venta, d.NumeroVenta, d.VentaEliminada, d.EstadoVenta, d.TipoPago, d.EstadoCredito,
       d.Moneda, d.CupoPesos, d.CupoUsd, d.UltimaActividadUtc, d.DiasSinActividad, d.CierraAutorizacion, d.Caso, d.Codigo, d.Resultado
FROM @d d
ORDER BY CASE d.Resultado WHEN N'Venceria' THEN 1 WHEN N'Revisar a mano' THEN 2 ELSE 3 END, d.UltimaActividadUtc, d.Credito;
