-- Huella del CONTENIDO de todas las tablas (solo lectura). Una linea por tabla: tabla|filas|sha256, y una linea TOTAL.
-- Dos corridas con la misma salida = ningun dato se inserto, modifico ni borro entre ambas.
-- La usa scripts/deploy/escrituras.sh para probar que nada se escribio entre el respaldo definitivo y la migracion.
-- FOR JSON (y no FOR XML) porque admite cualquier caracter de control; los binarios salen en base64.
SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON;

DECLARE @r TABLE (tabla nvarchar(300) NOT NULL, filas bigint NOT NULL, huella char(64) NOT NULL);
DECLARE @obj int, @tabla nvarchar(300), @orden nvarchar(max), @sql nvarchar(max), @n bigint, @h char(64);

DECLARE tablas CURSOR LOCAL FAST_FORWARD FOR
    SELECT t.object_id, QUOTENAME(s.name) + N'.' + QUOTENAME(t.name)
    FROM sys.tables t JOIN sys.schemas s ON s.schema_id = t.schema_id
    WHERE t.is_ms_shipped = 0
    ORDER BY 2;
OPEN tablas;
FETCH NEXT FROM tablas INTO @obj, @tabla;
WHILE @@FETCH_STATUS = 0
BEGIN
    -- Orden estable: la clave primaria; sin clave primaria, todas las columnas.
    SELECT @orden = STRING_AGG(CAST(QUOTENAME(c.name) AS nvarchar(max)), N',') WITHIN GROUP (ORDER BY ic.key_ordinal)
    FROM sys.indexes i
    JOIN sys.index_columns ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id
    JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
    WHERE i.object_id = @obj AND i.is_primary_key = 1;
    IF @orden IS NULL
        SELECT @orden = STRING_AGG(CAST(QUOTENAME(name) AS nvarchar(max)), N',') WITHIN GROUP (ORDER BY column_id)
        FROM sys.columns WHERE object_id = @obj;

    SET @sql = N'SELECT @n = COUNT_BIG(*) FROM ' + @tabla + N';'
             + N' SELECT @h = CONVERT(char(64), HASHBYTES(''SHA2_256'', ISNULL((SELECT * FROM ' + @tabla
             + N' ORDER BY ' + @orden + N' FOR JSON PATH, INCLUDE_NULL_VALUES), N'''')), 2);';
    EXEC sys.sp_executesql @sql, N'@n bigint OUTPUT, @h char(64) OUTPUT', @n = @n OUTPUT, @h = @h OUTPUT;
    INSERT INTO @r VALUES (@tabla, @n, @h);
    FETCH NEXT FROM tablas INTO @obj, @tabla;
END
CLOSE tablas;
DEALLOCATE tablas;

SELECT tabla + N'|' + CAST(filas AS nvarchar(20)) + N'|' + huella FROM @r ORDER BY tabla;
SELECT N'TOTAL|' + CAST(COUNT(*) AS nvarchar(20)) + N'|' + CONVERT(char(64), HASHBYTES('SHA2_256',
       STRING_AGG(CAST(tabla + N':' + CAST(filas AS nvarchar(20)) + N':' + huella AS nvarchar(max)), N';') WITHIN GROUP (ORDER BY tabla)), 2)
FROM @r;
