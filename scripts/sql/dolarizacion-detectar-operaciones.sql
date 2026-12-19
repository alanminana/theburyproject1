-- A10 (T5): ¿la base ya tiene operaciones en dólares? Solo lectura. Una linea por señal "clave|filas" y una linea final "TOTAL|n".
-- La usa scripts/deploy/rollback.sh: si TOTAL > 0, no se vuelve a una imagen que no declara soporte de dólares (etiqueta de imagen
-- com.theburyproject.dolares.soporte). Funciona sobre cualquier version del esquema: una columna o tabla que no existe cuenta 0.
-- NO cuenta la sola autorizacion de la instalacion (InstalacionDolaresAutorizada): sin operaciones no hay nada que una imagen vieja pueda leer mal.
SET NOCOUNT ON;

DECLARE @r TABLE (clave nvarchar(60) NOT NULL, n bigint NOT NULL);
DECLARE @n bigint, @sql nvarchar(max);

-- (clave, tabla, columna exigida, condicion). La condicion solo se evalua si la tabla y la columna existen.
DECLARE @s TABLE (clave nvarchar(60), tabla nvarchar(128), columna nvarchar(128), condicion nvarchar(400));
INSERT @s VALUES
 (N'precios-dolarizados',        N'ConfiguracionesMoneda',  N'Modo',                  N'[Modo] <> 0'),
 (N'conversiones-monetarias',    N'ConversionesMonetarias', N'Id',                    N'1 = 1'),
 (N'creditos-en-dolares',        N'Creditos',               N'Modalidad',             N'[Modalidad] = 1'),
 (N'cobros-en-dolares',          N'PagosCuota',             N'ImporteUsdAcreditado',  N'[ImporteUsdAcreditado] IS NOT NULL'),
 (N'ventas-en-dolares',          N'Ventas',                 N'MonedaComercial',       N'[MonedaComercial] = 1'),
 (N'presupuestos-en-dolares',    N'Cotizaciones',           N'MonedaComercial',       N'[MonedaComercial] = 1'),
 (N'movimientos-caja-dolares',   N'MovimientosCajaDolares', N'Id',                    N'1 = 1'),
 (N'fondos-caja-dolares',        N'AperturasCaja',          N'MontoInicialUsd',       N'[MontoInicialUsd] <> 0'),
 (N'cobros-dolares-pendientes',  N'CobrosDolaresPendientes', N'Id',                   N'1 = 1'),
 (N'arqueos-caja-dolares',       N'CierresCaja',            N'ArqueoDolaresContado',  N'[ArqueoDolaresContado] IS NOT NULL'),
 (N'traslados-dolares',          N'TrasladosDolares',       N'Id',                    N'1 = 1');

DECLARE @clave nvarchar(60), @tabla nvarchar(128), @col nvarchar(128), @cond nvarchar(400);
DECLARE c CURSOR LOCAL FAST_FORWARD FOR SELECT clave, tabla, columna, condicion FROM @s;
OPEN c;
FETCH NEXT FROM c INTO @clave, @tabla, @col, @cond;
WHILE @@FETCH_STATUS = 0
BEGIN
    SET @n = 0;
    IF COL_LENGTH(N'dbo.' + @tabla, @col) IS NOT NULL
    BEGIN
        SET @sql = N'SELECT @n = COUNT_BIG(*) FROM dbo.' + QUOTENAME(@tabla) + N' WHERE ' + @cond;
        EXEC sys.sp_executesql @sql, N'@n bigint OUTPUT', @n = @n OUTPUT;
    END
    INSERT @r VALUES (@clave, @n);
    FETCH NEXT FROM c INTO @clave, @tabla, @col, @cond;
END
CLOSE c;
DEALLOCATE c;

SELECT clave + N'|' + CAST(n AS nvarchar(20)) FROM @r ORDER BY clave;
SELECT N'TOTAL|' + CAST(COALESCE(SUM(n), 0) AS nvarchar(20)) FROM @r;
