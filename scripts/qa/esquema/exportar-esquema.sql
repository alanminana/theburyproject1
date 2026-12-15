-- Exporta el CATÁLOGO de la base (tablas, columnas, restricciones, índices) y el historial de migraciones, para compararlo con el modelo.
-- SOLO LECTURA: un único lote de SELECT sobre sys.* y __EFMigrationsHistory. No lee ninguna fila de negocio y no crea nada, ni temporales.
-- Permisos que necesita: VIEW DEFINITION en la base y SELECT sobre dbo.__EFMigrationsHistory.
-- Salida: un objeto JSON por fila (base, historial, una por tabla y una por objeto programable).
SET NOCOUNT ON;
SET LOCK_TIMEOUT 5000;
SET TRANSACTION ISOLATION LEVEL READ UNCOMMITTED;

SELECT (SELECT N'base' AS tipo, 1 AS formato, DB_NAME() AS nombre,
               CONVERT(nvarchar(40), SERVERPROPERTY('ProductVersion')) AS version,
               CONVERT(nvarchar(128), DATABASEPROPERTYEX(DB_NAME(), 'Collation')) AS intercalacion,
               CONVERT(bit, ISNULL(HAS_PERMS_BY_NAME(DB_NAME(), 'DATABASE', 'VIEW DEFINITION'), 0)) AS verDefiniciones,
               (SELECT COUNT(*) FROM sys.tables WHERE is_ms_shipped = 0) AS tablas
        FOR JSON PATH, WITHOUT_ARRAY_WRAPPER) AS esquema;

-- Sin la tabla de historial se informa «existe: false»; si existe y no se puede leer, el error corta el lote (no se confunde con vacía).
IF OBJECT_ID(N'dbo.__EFMigrationsHistory', N'U') IS NULL
    SELECT N'{"tipo":"historial","existe":false}' AS esquema;
ELSE
    SELECT (SELECT N'historial' AS tipo, CONVERT(bit, 1) AS existe,
                   (SELECT MigrationId AS id FROM dbo.__EFMigrationsHistory ORDER BY MigrationId FOR JSON PATH) AS migraciones
            FOR JSON PATH, WITHOUT_ARRAY_WRAPPER) AS esquema;

SELECT (SELECT N'tabla' AS tipo, SCHEMA_NAME(t.schema_id) AS esquema, t.name AS nombre,
               -- Tablas de apoyo del diseñador de diagramas de SSMS: no son del ERP.
               CONVERT(bit, CASE WHEN EXISTS (SELECT 1 FROM sys.extended_properties ep WHERE ep.class = 1 AND ep.major_id = t.object_id
                                               AND ep.name = N'microsoft_database_tools_support') THEN 1 ELSE 0 END) AS deHerramienta,
               (SELECT c.name AS nombre, TYPE_NAME(c.user_type_id) AS tipo, CONVERT(int, c.max_length) AS largo,
                       CONVERT(int, c.precision) AS precision, CONVERT(int, c.scale) AS escala, c.is_nullable AS nulos,
                       c.collation_name AS intercalacion,
                       CONVERT(nvarchar(40), ic.seed_value) AS semilla, CONVERT(nvarchar(40), ic.increment_value) AS incremento,
                       dc.definition AS valorPorDefecto, cc.definition AS calculo, cc.is_persisted AS persistida
                FROM sys.columns c
                LEFT JOIN sys.identity_columns ic ON ic.object_id = c.object_id AND ic.column_id = c.column_id
                LEFT JOIN sys.default_constraints dc ON dc.object_id = c.default_object_id
                LEFT JOIN sys.computed_columns cc ON cc.object_id = c.object_id AND cc.column_id = c.column_id
                WHERE c.object_id = t.object_id ORDER BY c.column_id FOR JSON PATH) AS columnas,
               (SELECT k.name AS nombre, k.definition AS expresion, k.is_disabled AS deshabilitada, k.is_not_trusted AS noConfiable,
                       k.is_system_named AS nombreAutomatico
                FROM sys.check_constraints k WHERE k.parent_object_id = t.object_id ORDER BY k.name FOR JSON PATH) AS checks,
               (SELECT i.name AS nombre, i.type_desc AS clase, i.is_unique AS unico, i.is_primary_key AS esPk, i.is_unique_constraint AS esUnique,
                       i.is_disabled AS deshabilitado, i.ignore_dup_key AS ignoraDuplicados, i.filter_definition AS filtro,
                       ISNULL(kc.is_system_named, 0) AS nombreAutomatico,
                       (SELECT COL_NAME(x.object_id, x.column_id) AS nombre, x.is_descending_key AS descendente, x.is_included_column AS incluida
                        FROM sys.index_columns x WHERE x.object_id = i.object_id AND x.index_id = i.index_id
                        ORDER BY x.is_included_column, x.key_ordinal, x.index_column_id FOR JSON PATH) AS columnas
                FROM sys.indexes i
                LEFT JOIN sys.key_constraints kc ON kc.parent_object_id = i.object_id AND kc.unique_index_id = i.index_id
                WHERE i.object_id = t.object_id AND i.type > 0 AND i.is_hypothetical = 0 ORDER BY i.name FOR JSON PATH) AS indices,
               (SELECT f.name AS nombre, SCHEMA_NAME(r.schema_id) AS esquemaDestino, r.name AS tablaDestino,
                       f.delete_referential_action_desc AS alBorrar, f.update_referential_action_desc AS alActualizar,
                       f.is_disabled AS deshabilitada, f.is_not_trusted AS noConfiable, f.is_system_named AS nombreAutomatico,
                       (SELECT COL_NAME(x.parent_object_id, x.parent_column_id) AS origen, COL_NAME(x.referenced_object_id, x.referenced_column_id) AS destino
                        FROM sys.foreign_key_columns x WHERE x.constraint_object_id = f.object_id ORDER BY x.constraint_column_id FOR JSON PATH) AS columnas
                FROM sys.foreign_keys f JOIN sys.tables r ON r.object_id = f.referenced_object_id
                WHERE f.parent_object_id = t.object_id ORDER BY f.name FOR JSON PATH) AS foraneas
        FOR JSON PATH, WITHOUT_ARRAY_WRAPPER) AS esquema
FROM sys.tables t WHERE t.is_ms_shipped = 0 ORDER BY SCHEMA_NAME(t.schema_id), t.name;

-- Objetos programables: el ERP no usa ninguno, así que cualquiera que aparezca es una diferencia.
SELECT (SELECT N'objeto' AS tipo, o.clase, o.esquema, o.nombre, o.deshabilitado FOR JSON PATH, WITHOUT_ARRAY_WRAPPER) AS esquema
FROM (SELECT s.type_desc COLLATE DATABASE_DEFAULT AS clase, SCHEMA_NAME(s.schema_id) AS esquema,
             CASE WHEN s.parent_object_id <> 0 THEN OBJECT_NAME(s.parent_object_id) + N'.' ELSE N'' END + s.name AS nombre,
             CONVERT(bit, ISNULL((SELECT tr.is_disabled FROM sys.triggers tr WHERE tr.object_id = s.object_id), 0)) AS deshabilitado
      FROM sys.objects s
      WHERE s.is_ms_shipped = 0 AND s.type IN ('V', 'P', 'PC', 'FN', 'IF', 'TF', 'FS', 'FT', 'AF', 'TR', 'TA', 'SO', 'SN', 'R', 'SQ')
        AND NOT EXISTS (SELECT 1 FROM sys.extended_properties ep WHERE ep.class = 1 AND ep.major_id = s.object_id
                        AND ep.name = N'microsoft_database_tools_support')
      UNION ALL
      SELECT N'DDL_TRIGGER', N'', tr.name, tr.is_disabled FROM sys.triggers tr WHERE tr.parent_class = 0 AND tr.is_ms_shipped = 0
      UNION ALL
      SELECT N'USER_TYPE', SCHEMA_NAME(ty.schema_id), ty.name, CONVERT(bit, 0) FROM sys.types ty WHERE ty.is_user_defined = 1) o
ORDER BY o.clase, o.esquema, o.nombre;
