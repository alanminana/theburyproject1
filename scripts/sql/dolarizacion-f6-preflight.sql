/*
  Dolarización, fase 6 — Preflight de producción (SOLO LECTURA).

  Ejecutar con:  sqlcmd -S <servidor> -d <base> -E -C -I -b -f 65001 -i dolarizacion-f6-preflight.sql
  (-I es obligatorio por los índices filtrados del esquema; en el contenedor usar la credencial de migraciones, no la de la app.)

  No modifica nada: solo SELECT / PRINT. Sirve antes de la ventana B-1 (esquema de la rama de dolarización todavía NO aplicado)
  y después (esquema aplicado): cada control comprueba primero que la tabla exista.

  Resultado: lista de BLOQUEO (impiden la ventana), ADVERTENCIA (decisión del propietario) e INFO (huella para comparar antes/después).
  Los umbrales de espacio se parametrizan abajo. Las decisiones sobre lotes, permisos y plantillas son del propietario: este script no las toma.
*/
SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON;

DECLARE @FactorEspacio decimal(4,1) = 2.5;      -- libre requerido = tamaño de la base x factor (migración + respaldo previo + respaldo posterior)
DECLARE @MargenMinimoMB int        = 2048;      -- y nunca menos de este margen
DECLARE @LimiteExpressMB int       = 10240;     -- límite de datos por base de la edición Express

CREATE TABLE #R (Nivel varchar(12), Control varchar(60), Detalle nvarchar(400));

------------------------------------------------------------------ 1. Servidor y base
DECLARE @ver nvarchar(40)  = CAST(SERVERPROPERTY('ProductVersion') AS nvarchar(40));
DECLARE @ed  nvarchar(80)  = CAST(SERVERPROPERTY('Edition') AS nvarchar(80));
DECLARE @mayor int = TRY_CAST(PARSENAME(@ver, 4) AS int);
DECLARE @col nvarchar(128), @compat int, @recov nvarchar(20), @rcsi bit, @estado nvarchar(20);
SELECT @col = collation_name, @compat = compatibility_level, @recov = recovery_model_desc,
       @rcsi = is_read_committed_snapshot_on, @estado = state_desc
FROM sys.databases WHERE database_id = DB_ID();

INSERT #R VALUES ('INFO', 'Servidor',
  CONCAT(N'SQL Server ', @ver, N' · ', @ed, N' · base ', DB_NAME(), N' · estado ', @estado, N' · compat ', @compat,
         N' · recuperación ', @recov, N' · RCSI ', @rcsi, N' · ', @col));
IF @mayor IS NOT NULL AND @mayor < 15
  INSERT #R VALUES ('BLOQUEO', 'Versión de SQL Server', N'Versión anterior a SQL Server 2019 (15.x): el esquema no se ensayó ahí.');
IF @mayor = 16
  INSERT #R VALUES ('INFO', 'Versión de SQL Server', N'SQL Server 2022 (16.x): coincide con el motor de producción documentado. El ensayo F5 se hizo en 17.x (LocalDB).');
IF @mayor >= 17
  INSERT #R VALUES ('ADVERTENCIA', 'Versión de SQL Server', N'Motor 17.x o posterior: el ensayo F5 se hizo en 17.x (LocalDB). Verificar contra el motor de producción (16.x) antes de la ventana.');
IF @compat < 150
  INSERT #R VALUES ('ADVERTENCIA', 'Nivel de compatibilidad', CONCAT(N'Nivel ', @compat, N' (<150): el ensayo se hizo con nivel >= 160.'));
IF @col <> N'Modern_Spanish_CI_AS' AND @col <> N'SQL_Latin1_General_CP1_CI_AS'
  INSERT #R VALUES ('ADVERTENCIA', 'Collation', CONCAT(N'Collation ', @col, N' distinta de las ensayadas.'));

------------------------------------------------------------------ 2. Capacidad
DECLARE @datosMB bigint = (SELECT SUM(CAST(size AS bigint)) * 8 / 1024 FROM sys.database_files WHERE type = 0);
DECLARE @logMB   bigint = (SELECT SUM(CAST(size AS bigint)) * 8 / 1024 FROM sys.database_files WHERE type = 1);
DECLARE @usadoMB decimal(18,1) = (SELECT SUM(CAST(FILEPROPERTY(name, 'SpaceUsed') AS bigint)) * 8 / 1024.0 FROM sys.database_files WHERE type = 0);
DECLARE @libreVolMB bigint = (SELECT MIN(vs.available_bytes / 1048576)
                              FROM sys.database_files f CROSS APPLY sys.dm_os_volume_stats(DB_ID(), f.file_id) vs);
DECLARE @requerido bigint = CASE WHEN @datosMB * @FactorEspacio > @MargenMinimoMB THEN CAST(@datosMB * @FactorEspacio AS bigint) ELSE @MargenMinimoMB END;

INSERT #R VALUES ('INFO', 'Tamaño de la base',
  CONCAT(N'datos ', @datosMB, N' MB (usados ', CAST(@usadoMB AS int), N' MB) · log ', @logMB, N' MB · libre en el volumen ', @libreVolMB, N' MB · requerido ', @requerido, N' MB'));
IF @libreVolMB IS NOT NULL AND @libreVolMB < @requerido
  INSERT #R VALUES ('BLOQUEO', 'Espacio libre en disco', CONCAT(N'Libre ', @libreVolMB, N' MB < requerido ', @requerido, N' MB (', @FactorEspacio, N' x tamaño, mínimo ', @MargenMinimoMB, N' MB).'));
IF @ed LIKE N'%Express%' AND @usadoMB > @LimiteExpressMB * 0.7
  INSERT #R VALUES ('ADVERTENCIA', 'Límite Express', CONCAT(N'Datos usados ', CAST(@usadoMB AS int), N' MB de ', @LimiteExpressMB, N' MB (>70 %): la migración agrega tablas e índices.'));

------------------------------------------------------------------ 3. Historial de migraciones
DECLARE @nMig int = NULL, @ultima nvarchar(150) = NULL, @fase4 int = 0, @fase1 int = 0;
IF OBJECT_ID(N'dbo.__EFMigrationsHistory') IS NOT NULL
BEGIN
  SELECT @nMig = COUNT(*), @ultima = MAX(MigrationId) FROM dbo.__EFMigrationsHistory;
  SELECT @fase4 = COUNT(*) FROM dbo.__EFMigrationsHistory WHERE MigrationId LIKE N'%Credito_Dolarizacion_Fase4_Modelo';
  SELECT @fase1 = COUNT(*) FROM dbo.__EFMigrationsHistory WHERE MigrationId LIKE N'%Moneda_CotizacionesDolar';
  INSERT #R VALUES ('INFO', 'Historial de migraciones',
    CONCAT(@nMig, N' migraciones · última ', @ultima, N' · Moneda_CotizacionesDolar=', @fase1, N' · Credito_Dolarizacion_Fase4_Modelo=', @fase4));
  IF @fase1 = 0 AND @nMig <> 145
    INSERT #R VALUES ('ADVERTENCIA', 'Línea base de main', CONCAT(N'Esquema previo con ', @nMig, N' migraciones; la línea base ensayada (main 5823ce82) tiene 145. Reconciliar antes de la ventana.'));
END
ELSE INSERT #R VALUES ('BLOQUEO', 'Historial de migraciones', N'No existe __EFMigrationsHistory: no es una base de la aplicación.');

------------------------------------------------------------------ 4. Lotes de precios sin resolver (impiden activar)
IF OBJECT_ID(N'dbo.PriceChangeBatches') IS NOT NULL
BEGIN
  DECLARE @lotes int, @loteViejo datetime2;
  SELECT @lotes = COUNT(*), @loteViejo = MIN(CreatedAt)
  FROM dbo.PriceChangeBatches WHERE IsDeleted = 0 AND Estado IN (1, 2);   -- 1 = Simulado, 2 = Aprobado
  INSERT #R VALUES (CASE WHEN @lotes > 0 THEN 'ADVERTENCIA' ELSE 'INFO' END, 'Lotes de precios sin resolver',
    CONCAT(@lotes, N' lote(s) Simulado/Aprobado', CASE WHEN @lotes > 0 THEN CONCAT(N' · el más antiguo ', CONVERT(varchar(10), @loteViejo, 120), N' · IMPIDEN LA ACTIVACIÓN (no el despliegue): decisión del propietario lote por lote') ELSE N'' END));
END;
IF OBJECT_ID(N'dbo.ProductosPrecios') IS NOT NULL
BEGIN
  DECLARE @incomp int;
  SELECT @incomp = COUNT(*) FROM dbo.ProductosPrecios
  WHERE IsDeleted = 0 AND EsVigente = 1 AND (VigenciaDesde > SYSUTCDATETIME() OR (VigenciaHasta IS NOT NULL AND VigenciaHasta < SYSUTCDATETIME()));
  INSERT #R VALUES (CASE WHEN @incomp > 0 THEN 'ADVERTENCIA' ELSE 'INFO' END, 'Precios de lista con vigencia incompatible',
    CONCAT(@incomp, N' marcados vigentes con vigencia futura o vencida (impiden activar).'));
END;
IF OBJECT_ID(N'dbo.MercadoLibreConfiguraciones') IS NOT NULL
BEGIN
  DECLARE @ml int;
  SELECT @ml = COUNT(*) FROM dbo.MercadoLibreConfiguraciones WHERE IsDeleted = 0 AND SyncAutomaticaPrecio = 1;
  INSERT #R VALUES (CASE WHEN @ml > 0 THEN 'ADVERTENCIA' ELSE 'INFO' END, 'Mercado Libre: sync automática de precios',
    CONCAT(@ml, N' configuración(es) con sincronización automática (impide activar).'));
END;

------------------------------------------------------------------ 5. Permisos (solo informativo; el procedimiento de permisos tiene su propio Preflight)
IF OBJECT_ID(N'dbo.RolPermisos') IS NOT NULL AND OBJECT_ID(N'dbo.AspNetRoles') IS NOT NULL
BEGIN
  DECLARE @inv int, @conf int, @edit int;
  SELECT @inv  = SUM(CASE WHEN r.Name = N'Vendedor' AND p.ClaimValue = N'ventas.invoice'   AND p.IsDeleted = 0 THEN 1 ELSE 0 END),
         @conf = SUM(CASE WHEN r.Name = N'Cajero'   AND p.ClaimValue = N'ventas.confirm'   AND p.IsDeleted = 0 THEN 1 ELSE 0 END),
         @edit = SUM(CASE WHEN r.Name = N'Vendedor' AND p.ClaimValue = N'ventas.editdraft' AND p.IsDeleted = 0 THEN 1 ELSE 0 END)
  FROM dbo.RolPermisos p JOIN dbo.AspNetRoles r ON r.Id = p.RoleId;
  INSERT #R VALUES ('INFO', 'Permisos del circuito de venta',
    CONCAT(N'Vendedor con ventas.invoice=', ISNULL(@inv,0), N' (modelo: 0) · Cajero con ventas.confirm=', ISNULL(@conf,0), N' (modelo: 1) · Vendedor con ventas.editdraft=', ISNULL(@edit,0), N' (modelo: 1). Detalle y cambio: scripts/ops/permisos-circuito-venta.ps1 -Modo Preflight.'));
  IF ISNULL(@inv,0) > 0 OR ISNULL(@conf,0) = 0 OR ISNULL(@edit,0) = 0
    INSERT #R VALUES ('ADVERTENCIA', 'Permisos personalizados', N'La base no coincide con el circuito definitivo: requiere el procedimiento de permisos (decisión del propietario; respeta bajas manuales).');
  DECLARE @roles nvarchar(400) = (SELECT STRING_AGG(CONCAT(r.Name, N'=', x.n), N', ') FROM (SELECT RoleId, COUNT(*) n FROM dbo.RolPermisos WHERE IsDeleted = 0 GROUP BY RoleId) x JOIN dbo.AspNetRoles r ON r.Id = x.RoleId);
  INSERT #R VALUES ('INFO', 'Permisos por rol (cantidad activa)', ISNULL(@roles, N'(sin filas)'));
END;
IF OBJECT_ID(N'dbo.AspNetUserClaims') IS NOT NULL
BEGIN
  DECLARE @uc int; SELECT @uc = COUNT(*) FROM dbo.AspNetUserClaims;
  INSERT #R VALUES (CASE WHEN @uc > 0 THEN 'ADVERTENCIA' ELSE 'INFO' END, 'Claims asignados a nivel de usuario', CONCAT(@uc, N' fila(s): revisar con el propietario; el procedimiento de permisos no las toca.'));
END;

------------------------------------------------------------------ 6. Plantillas de contrato
IF OBJECT_ID(N'dbo.PlantillasContratoCredito') IS NOT NULL
BEGIN
  DECLARE @pm int, @pdni int, @pact int;
  SELECT @pact = COUNT(*) FROM dbo.PlantillasContratoCredito WHERE IsDeleted = 0 AND Activa = 1;
  SELECT @pm = COUNT(*) FROM dbo.PlantillasContratoCredito
  WHERE IsDeleted = 0 AND (TextoContrato LIKE N'%{{INTERES_MORA}}%' OR TextoPagare LIKE N'%{{INTERES_MORA}}%'
                        OR TextoContrato LIKE N'%interesMoraDiario%' OR TextoPagare LIKE N'%interesMoraDiario%');
  SELECT @pdni = COUNT(*) FROM dbo.PlantillasContratoCredito WHERE IsDeleted = 0 AND DniVendedor LIKE N'%[^0-9]%';
  INSERT #R VALUES ('INFO', 'Plantillas de contrato', CONCAT(@pact, N' activa(s)'));
  IF @pm > 0 INSERT #R VALUES ('ADVERTENCIA', 'Plantilla con interés de mora diario', CONCAT(@pm, N' plantilla(s) usan {{INTERES_MORA}} / interesMoraDiario: con punitorio > 0 el contrato en pesos se BLOQUEA. Usar INTERES_MORA_TEXTO / contrato.interesMoraTexto (texto legal: propietario).'));
  IF @pdni > 0 INSERT #R VALUES ('ADVERTENCIA', 'DNI del vendedor con caracteres no numéricos', CONCAT(@pdni, N' plantilla(s): el formulario exige 7 u 8 dígitos sin puntos para volver a guardar.'));
END;

------------------------------------------------------------------ 7. Estado de la dolarización (después de aplicar el esquema)
IF OBJECT_ID(N'dbo.ConfiguracionesMoneda') IS NOT NULL
BEGIN
  DECLARE @cfg nvarchar(400);
  SELECT @cfg = CONCAT(N'Modo=', Modo, N' · EpocaMonetaria=', EpocaMonetaria, N' · CreditosEnDolaresHabilitados=', CAST(CreditosEnDolaresHabilitados AS int), N' · ActualizacionAutomatica=', CAST(ActualizacionAutomatica AS int), N' · RevaluacionAutomatica=', CAST(RevaluacionAutomatica AS int))
  FROM dbo.ConfiguracionesMoneda WHERE Id = 1;
  INSERT #R VALUES ('INFO', 'Configuración de moneda', ISNULL(@cfg, N'(sin fila)'));
  DECLARE @act int; SELECT @act = COUNT(*) FROM dbo.ConfiguracionesMoneda WHERE Id = 1 AND (Modo <> 0 OR CreditosEnDolaresHabilitados = 1);
  IF @act > 0 INSERT #R VALUES ('BLOQUEO', 'Dolarización ya activa', N'La configuración ya está activada (Modo<>0 o créditos en dólares habilitados): el despliegue de software NO debe activarla; verificar quién lo hizo.');
END;
IF OBJECT_ID(N'dbo.CotizacionesDolar') IS NOT NULL
BEGIN
  DECLARE @cot nvarchar(200);
  SELECT TOP 1 @cot = CONCAT(N'última cotización id ', Id, N' · ', CONVERT(varchar(19), CreatedAt, 120)) FROM dbo.CotizacionesDolar ORDER BY Id DESC;
  INSERT #R VALUES ('INFO', 'Cotizaciones del dólar', ISNULL(@cot, N'sin cotizaciones'));
END;

------------------------------------------------------------------ 8. Huella de conteos (comparar antes/después de migrar: debe ser idéntica)
DECLARE @t sysname, @sql nvarchar(max), @huella nvarchar(max) = N'';
DECLARE c CURSOR LOCAL FAST_FORWARD FOR
  SELECT name FROM sys.tables WHERE name IN (N'Clientes', N'Productos', N'Ventas', N'Creditos', N'Cuotas', N'PagosCuota', N'MovimientosCaja', N'AperturasCaja')
  ORDER BY name;
OPEN c; FETCH NEXT FROM c INTO @t;
WHILE @@FETCH_STATUS = 0
BEGIN
  DECLARE @n bigint;
  SET @sql = N'SELECT @n = COUNT_BIG(*) FROM dbo.' + QUOTENAME(@t);
  EXEC sp_executesql @sql, N'@n bigint OUTPUT', @n = @n OUTPUT;
  SET @huella += CONCAT(@t, N'=', @n, N'; ');
  FETCH NEXT FROM c INTO @t;
END
CLOSE c; DEALLOCATE c;
INSERT #R VALUES ('INFO', 'Huella de conteos', @huella);

IF OBJECT_ID(N'dbo.AperturasCaja') IS NOT NULL
BEGIN
  DECLARE @cajas int; SELECT @cajas = COUNT(*) FROM dbo.AperturasCaja WHERE Cerrada = 0 AND IsDeleted = 0;
  INSERT #R VALUES (CASE WHEN @cajas > 0 THEN 'ADVERTENCIA' ELSE 'INFO' END, 'Cajas abiertas', CONCAT(@cajas, N' turno(s) abierto(s): la ventana debe hacerse sin turno de caja en curso.'));
END;
DECLARE @aj int = (SELECT COUNT(*) FROM sys.dm_exec_sessions WHERE database_id = DB_ID() AND session_id <> @@SPID AND is_user_process = 1);
INSERT #R VALUES (CASE WHEN @aj > 0 THEN 'ADVERTENCIA' ELSE 'INFO' END, 'Conexiones ajenas', CONCAT(@aj, N' sesión(es) de usuario en la base (la ventana exige la aplicación detenida).'));

------------------------------------------------------------------ Resultado
SELECT Nivel, Control, Detalle FROM #R ORDER BY CASE Nivel WHEN 'BLOQUEO' THEN 0 WHEN 'ADVERTENCIA' THEN 1 ELSE 2 END, Control;
DECLARE @bl int = (SELECT COUNT(*) FROM #R WHERE Nivel = 'BLOQUEO'), @ad int = (SELECT COUNT(*) FROM #R WHERE Nivel = 'ADVERTENCIA');
PRINT CONCAT(N'RESULTADO: ', CASE WHEN @bl > 0 THEN N'NO-GO' ELSE N'GO' END, N' · bloqueos=', @bl, N' · advertencias=', @ad);
DROP TABLE #R;
IF @bl > 0 RAISERROR(N'NO-GO: hay bloqueos', 11, 1);

