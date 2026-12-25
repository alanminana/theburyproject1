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

------------------------------------------------------------------ 3. Historial de migraciones (comparado nombre por nombre; cualquier discrepancia BLOQUEA)
-- Fase 0 = linea base de main (145). Fase 1 = dolarizacion (18, hasta 163). Fase 2 = A10, autorizacion de la instalacion (1, hasta 164).
-- Estados admitidos: exactamente la linea base (145), linea base + dolarizacion completa (163) o ese esquema + A10 (164). Regenerar esta lista si main o la rama agregan migraciones.
-- Fase 3 = posteriores a A10 en main (conocidas, no bloquean): tipos de documento de identidad y antigüedad laboral del cliente (2026-12-23);
-- CUIT provisional del proveedor, condición frente al IVA del cliente e importación de maestros con calidad de datos (2026-12-24).
CREATE TABLE #M (Id nvarchar(150) COLLATE DATABASE_DEFAULT PRIMARY KEY, Fase int NOT NULL);
INSERT #M VALUES (N'20251227061658_InitialCreate', 0), (N'20251228083000_AddDefaultsMarcaProducto', 0), (N'20251229042000_AddUniqueVigenteIndexProductosPrecios', 0), (N'20251230062944_AddConyugeToCliente', 0);
INSERT #M VALUES (N'20251230145224_AddMoraModuleEntities', 0), (N'20251230200000_AddClienteAptitudCredito', 0), (N'20251230210000_AddVentaValidacionUnificada', 0), (N'20251231014751_AddVentaDatosCreditoPersonallJson', 0);
INSERT #M VALUES (N'20260103055614_AddFechaConfiguracionCreditoToVenta', 0), (N'20260104053100_AddSoftDeleteFilterToFacturaNumeroIndex', 0), (N'20260104065515_AddNivelRiesgoToCliente', 0), (N'20260104071646_AddSubcategoriaSubmarcaToProducto', 0);
INSERT #M VALUES (N'20260105074823_AddBatchPadreIdToReversion', 0), (N'20260106043601_FixDecimalPrecision', 0), (N'20260106160520_AddCambioPrecioEventos', 0), (N'20260106215438_AddVentaCajaVendedor', 0);
INSERT #M VALUES (N'20260109211408_AddTasaInteresMensualCreditoPersonalToConfiguracionPago', 0), (N'20260208225726_AddAlertaMora', 0), (N'20260208232407_AddConfiguracionCreditoPersonalizadaCliente', 0), (N'20260208233717_AddPerfilesCreditoYDefaultsGlobales', 0);
INSERT #M VALUES (N'20260208234350_AddPerfilCreditoPreferidoToCliente', 0), (N'20260209001536_AddAuditabilidadMetodoCalculoCredito', 0), (N'20260209004007_AddTasaInteresAplicadaAudit', 0), (N'20260209193239_AddSoftDeleteToUsers', 0);
INSERT #M VALUES (N'20260209235308_AddPorcentajeIVAToProducto', 0), (N'20260213061047_AddProductoCaracteristicasEtapa2', 0), (N'20260214055512_AddPuntajeCreditoLimites', 0), (N'20260217200247_AddClienteCreditoConfiguracionEtapa2LimiteEfectivo', 0);
INSERT #M VALUES (N'20260313073317_AddCuilCuitAndBcraFields', 0), (N'20260315005618_AddUsuarioNombreSucursalAcceso', 0), (N'20260315010817_SplitNombreApellidoTelefono', 0), (N'20260315164453_AddRoleMetadataForSecurityModule', 0);
INSERT #M VALUES (N'20260315170342_AddSeguridadAuditoriaEvents', 0), (N'20260316171645_AddRowVersionToApplicationUser', 0), (N'20260316174143_AddUserSucursalRelationAndPermissionAliases', 0), (N'20260317034424_AddQuickDevolucionResolutionFlow', 0);
INSERT #M VALUES (N'20260328072035_MakeEvaluacionCreditoCreditoIdNullable', 0), (N'20260414182706_AddTicketModule', 0), (N'20260426214719_AddContratosVentaCredito', 0), (N'20260427015225_AddSellerCommissionFields', 0);
INSERT #M VALUES (N'20260429000000_AddScoringThresholdsToConfiguracionCredito', 0), (N'20260429000001_AddScoringBandsToConfiguracionCredito', 0), (N'20260429000002_AddSemaforoFinancieroThresholdsToConfiguracionCredito', 0), (N'20260429000003_AddConfiguracionRentabilidad', 0);
INSERT #M VALUES (N'20260429212459_AddAlicuotaIVA', 0), (N'20260429224713_AddVentaDetalleIvaSnapshots', 0), (N'20260430020647_AddVentaDetalleDescuentoGeneralProrrateado', 0), (N'20260430030000_AddVentaDetalleCostoSnapshots', 0);
INSERT #M VALUES (N'20260430033000_AddMovimientoStockCostoSnapshots', 0), (N'20260502073010_AddProductoMaxCuotasSinInteres', 0), (N'20260502082719_AddDatosTarjetaMaxCuotasSnapshot', 0), (N'20260506072108_AddMovimientoCajaPagoEstructurado', 0);
INSERT #M VALUES (N'20260506202529_AddProductoCondicionesPago', 0), (N'20260507000000_AddCreditoRestriccionCuotasSnap', 0), (N'20260507232606_AddProductoCondicionPagoPlan', 0), (N'20260508012116_AddDatosTarjetaProductoCondicionPagoPlanId', 0);
INSERT #M VALUES (N'20260508045350_AddDatosTarjetaAjustePlanAplicado', 0), (N'20260508072305_AddVentaDetallePagoPorItem', 0), (N'20260512211213_AddConfiguracionPagoPlan', 0), (N'20260513011030_AddDatosTarjetaPagoGlobalSnapshot', 0);
INSERT #M VALUES (N'20260513154151_AddProductoCreditoRestriccion', 0), (N'20260513170000_BackfillProductoCreditoRestriccionesFromCondicionesPago', 0), (N'20260514034159_AddProductoUnidades', 0), (N'20260514051004_AddVentaDetalleProductoUnidad', 0);
INSERT #M VALUES (N'20260515152426_AddEstadoAcreditacionMovimientoCaja', 0), (N'20260515165759_AddProductoUnidadToDevolucionDetalle', 0), (N'20260515194116_AddCotizaciones', 0), (N'20260515234236_AddCotizacionOrigenToVenta', 0);
INSERT #M VALUES (N'20260516174350_AddCotizacionMotivoCancelacion', 0), (N'20260603182000_AddCreditoMontoPorPuntajeConfig', 0), (N'20260615012502_AddMercadoLibreModule', 0), (N'20260615174953_AddProductoEsDestacado', 0);
INSERT #M VALUES (N'20260616164527_AddBorradorCategoriaSnapshot', 0), (N'20260617020659_AddBorradorImagenes', 0), (N'20260617060432_AddMercadoLibreCategoryCatalog', 0), (N'20260617063221_AddBorradorAtributosCompletados', 0);
INSERT #M VALUES (N'20260619140000_AddAuditColumnsToConfiguracionesCredito', 0), (N'20260622211826_AddPuntajeClienteScoring', 0), (N'20260622213600_AddConfiguracionScoringCliente', 0), (N'20260623153000_AddNivelCreditoManualCliente', 0);
INSERT #M VALUES (N'20260625042903_AddCajaVendedor', 0), (N'20260630120000_AddCantidadComprasClienteScoring', 0), (N'20260701010417_AlterPuntajeClienteDefaultCero', 0), (N'20260701043907_AlterCupoPorPuntajeInterno', 0);
INSERT #M VALUES (N'20260701155943_AddGaranteFechaBajaMotivo', 0), (N'20260703161937_AgregarUltimoExitoBcraCliente', 0), (N'20260703201835_EliminarEvaluacionesCreditoLegacy', 0), (N'20260711050449_AgregarIvaCompraPorLineaYCostosCompraProducto', 0);
INSERT #M VALUES (N'20260713221407_AddConfiguracionCreditoPersonalCuota', 0), (N'20260719075831_AddTerminosCondicionesAceptacion', 0), (N'20260719120000_AddDesafioALosDiosesAFlags', 0), (N'20260720100000_AddProductoCreditoPersonalCuota', 0);
INSERT #M VALUES (N'20260720110000_AddRecargoMedioPagoCobros', 0), (N'20260722120000_MakeCreditoPersonalCuotaTasaNullable', 0), (N'20260723213000_VentaDetalleSnapshotProducto', 0), (N'20260723220000_CreditoCobroPrimeraCuotaDecision', 0);
INSERT #M VALUES (N'20260730233422_ML8_CotizacionAnticipoYCreditoAnticipoPreseleccionado', 0), (N'20260731211649_AddPagoCuotaLedger', 0), (N'20260801020228_AddConfiguracionPunitorio', 0), (N'20260801061625_AddPunitorioAplicado', 0);
INSERT #M VALUES (N'20260801175306_AddPunitorioAplicadoIdToPagoCuota', 0), (N'20260807212501_NormalizarPlanCreditoPersonalCuotaNullHistorico', 0), (N'20260808155800_AddConfiguracionCreditoPersonalCuotaSinRecargo', 0), (N'20260913155532_AddVentaEnvio', 0);
INSERT #M VALUES (N'20260916162948_EliminarCaeFactura', 0), (N'20260920175040_AddCotizacionCostoEnvio', 0), (N'20260926194022_AddServiciosVentaEnvioArmado', 0), (N'20260926211626_AddServiciosCotizacion', 0);
INSERT #M VALUES (N'20260926225923_AddVentaContactoLibre', 0), (N'20260930053635_AddCotizacionDetalleProductoUnidad', 0), (N'20260930151318_AddConfiguracionPagoAplicaAjusteCobroCuotas', 0), (N'20261001160221_AddProductoPorcentajeIVACompra', 0);
INSERT #M VALUES (N'20261001201632_VentaDetalleEnviarADomicilio', 0), (N'20261002185713_AddNotasRapidas', 0), (N'20261002191443_NotasRapidasTipoEItems', 0), (N'20261004053859_AddMotorDocumental', 0);
INSERT #M VALUES (N'20261004065604_AddEmpresaConfiguracion', 0), (N'20261004074614_EmpresaPresentacionDocumentos', 0), (N'20261006054105_AddActualizacionDatosCliente', 0), (N'20261006155700_DropVentaCreditoCuotasLegacy', 0);
INSERT #M VALUES (N'20261010181838_DropColumnasCreditoSinUso', 0), (N'20261014175359_QaPrdP1MovimientoStockRequestId', 0), (N'20261017043435_FinIdemP0MovimientoCajaIdempotencyKey', 0), (N'20261025025053_FinS018VentaIdempotencyKey', 0);
INSERT #M VALUES (N'20261026061459_NumeracionVentaContador', 0), (N'20261026225333_PrefijosNumeracion', 0), (N'20261027004351_AjusteMedioPagoVentaYAcuerdoVigenteUnico', 0), (N'20261027014633_AcuerdoPagoMontoEntregaPagada', 0);
INSERT #M VALUES (N'20261027032606_AcuerdoPagoImputaciones', 0), (N'20261028013804_AcuerdoPagoDeudaCongelada', 0), (N'20261028021207_AcuerdoPagoIncumplimientoAutomatico', 0), (N'20261028172934_BorradorCreditoVencimientoConfig', 0);
INSERT #M VALUES (N'20261029012048_H4E2NotaCreditoCanje', 0), (N'20261030030301_H10ChequesRecibidos', 0), (N'20261105142232_H12CostoServiciosVenta', 0), (N'20261106072023_H01NumeroOrigenVenta', 0);
INSERT #M VALUES (N'20261108185231_D04AperturaCajaUnicaAbierta', 0), (N'20261112160856_P02CriterioFiscalVersion', 0), (N'20261113215926_P02AlicuotaServiciosSnapshot', 0), (N'20261114233056_AddClienteReferencia', 0);
INSERT #M VALUES (N'20261114235500_AddCuentasPorPagar', 0), (N'20261115005149_D01_ListaPrecioPredeterminadaUnica', 0), (N'20261115035751_D02_ReferenciasVerificadasMinimasCredito', 0), (N'20261118172846_D03_TesoreriaOrigenesAnticipos', 0);
INSERT #M VALUES (N'20261120015427_P02NotaCreditoFiscalExterna', 0);
INSERT #M VALUES (N'20261128180309_Moneda_CotizacionesDolar', 1), (N'20261128210433_Moneda_ReferenciasUsd', 1), (N'20261129003348_Moneda_RecuperacionConversiones', 1), (N'20261129015937_Moneda_TrazabilidadOperaciones', 1);
INSERT #M VALUES (N'20261202144545_Credito_Dolarizacion_Fase4_Modelo', 1), (N'20261203002237_Credito_Dolarizacion_Fase45_Habilitacion', 1), (N'20261203131743_Credito_Dolarizacion_Fase47_Complementos', 1), (N'20261203183231_Moneda_Fase48_Visualizacion', 1);
INSERT #M VALUES (N'20261203184710_Moneda_Fase48_CajaDolares', 1), (N'20261203191131_Moneda_Fase48_RecepcionDolares', 1), (N'20261203203528_Moneda_Fase48_CobroPendienteYVuelto', 1), (N'20261204162705_Moneda_Fase48_TrasladosDolares', 1);
INSERT #M VALUES (N'20261205070544_Moneda_Fase49_ConfirmacionIdempotente', 1), (N'20261205072327_Moneda_Fase49_VentaComercialUsd', 1), (N'20261205154502_Moneda_Fase49_FinanciacionUsd', 1), (N'20261205160114_Moneda_Fase49_PresupuestoUsd', 1);
INSERT #M VALUES (N'20261205171959_Moneda_Fase49_PactoUsdSinNulos', 1), (N'20261205212802_Moneda_Fase49_AutorizacionCreditoDolares', 1);
INSERT #M VALUES (N'20261209164330_Moneda_A10_AutorizacionInstalacionDolares', 2);
INSERT #M VALUES (N'20261223155445_AddTiposDocumentoIdentidad', 3), (N'20261223181742_AddClienteTiempoTrabajo', 3);
INSERT #M VALUES (N'20261224024936_ProveedorCuitProvisional', 3), (N'20261224025613_ClienteCondicionIva', 3), (N'20261224030518_ImportacionMaestrosYCalidadDatos', 3);
IF OBJECT_ID(N'dbo.__EFMigrationsHistory') IS NOT NULL
BEGIN
  DECLARE @nMig int, @ultima nvarchar(150), @faltanBase int, @aplNuevas int, @aplA10 int, @ajenas int, @detalle nvarchar(300);
  SELECT @nMig = COUNT(*), @ultima = MAX(MigrationId) FROM dbo.__EFMigrationsHistory;
  SELECT @faltanBase = COUNT(*) FROM #M m WHERE m.Fase = 0 AND NOT EXISTS (SELECT 1 FROM dbo.__EFMigrationsHistory h WHERE h.MigrationId = m.Id);
  SELECT @aplNuevas  = COUNT(*) FROM #M m WHERE m.Fase = 1 AND EXISTS (SELECT 1 FROM dbo.__EFMigrationsHistory h WHERE h.MigrationId = m.Id);
  SELECT @aplA10     = COUNT(*) FROM #M m WHERE m.Fase = 2 AND EXISTS (SELECT 1 FROM dbo.__EFMigrationsHistory h WHERE h.MigrationId = m.Id);
  SELECT @ajenas     = COUNT(*) FROM dbo.__EFMigrationsHistory h WHERE NOT EXISTS (SELECT 1 FROM #M m WHERE m.Id = h.MigrationId);
  INSERT #R VALUES ('INFO', 'Historial de migraciones',
    CONCAT(@nMig, N' aplicadas · ultima ', @ultima, N' · faltan de la linea base ', @faltanBase, N' · de dolarizacion aplicadas ', @aplNuevas, N'/18 · A10 aplicada ', @aplA10, N'/1 · desconocidas ', @ajenas));
  IF @faltanBase > 0
  BEGIN
    SELECT @detalle = STRING_AGG(CAST(x.Id AS nvarchar(max)), N', ') WITHIN GROUP (ORDER BY x.Id)
    FROM (SELECT TOP 5 m.Id FROM #M m WHERE m.Fase = 0 AND NOT EXISTS (SELECT 1 FROM dbo.__EFMigrationsHistory h WHERE h.MigrationId = m.Id) ORDER BY m.Id) x;
    INSERT #R VALUES ('BLOQUEO', 'Migraciones: faltan de la linea base', CONCAT(@faltanBase, N' sin aplicar (', @detalle, N'...). Reconciliar y ensayar antes de abrir la ventana.'));
  END;
  IF @ajenas > 0
    INSERT #R VALUES ('BLOQUEO', 'Migraciones: desconocidas en la base', CONCAT(@ajenas, N' aplicadas que no existen en el codigo a desplegar.'));
  IF @aplNuevas > 0 AND @aplNuevas < 18
    INSERT #R VALUES ('BLOQUEO', 'Migraciones: dolarizacion incompleta', CONCAT(@aplNuevas, N' de 18 aplicadas: secuencia interrumpida. Restaurar el respaldo previo.'));
  IF @aplA10 > 0 AND @aplNuevas < 18
    INSERT #R VALUES ('BLOQUEO', 'Migraciones: A10 sin la dolarizacion completa', CONCAT(N'A10 aplicada con ', @aplNuevas, N' de 18 migraciones de dolarizacion: secuencia inconsistente. Restaurar el respaldo previo.'));
END
ELSE INSERT #R VALUES ('BLOQUEO', 'Historial de migraciones', N'No existe __EFMigrationsHistory: no es una base de la aplicacion.');
DROP TABLE #M;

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
  -- Desde los tipos de documento, el número del vendedor puede tener letras (Pasaporte, CI, Documento extranjero) y el servidor
  -- quita puntos, espacios, guiones, barras y guiones bajos: solo se avisa lo que ningún tipo admite.
  SELECT @pdni = COUNT(*) FROM dbo.PlantillasContratoCredito WHERE IsDeleted = 0 AND DniVendedor LIKE N'%[^0-9A-Za-z. /_-]%';
  INSERT #R VALUES ('INFO', 'Plantillas de contrato', CONCAT(@pact, N' activa(s)'));
  IF @pm > 0 INSERT #R VALUES ('ADVERTENCIA', 'Plantilla con interés de mora diario', CONCAT(@pm, N' plantilla(s) usan {{INTERES_MORA}} / interesMoraDiario: con punitorio > 0 el contrato en pesos se BLOQUEA. Usar INTERES_MORA_TEXTO / contrato.interesMoraTexto (texto legal: propietario).'));
  IF @pdni > 0 INSERT #R VALUES ('ADVERTENCIA', 'Documento del vendedor con caracteres no admitidos', CONCAT(@pdni, N' plantilla(s): el formulario no lo deja volver a guardar hasta corregir el número.'));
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

------------------------------------------------------------------ 9. Ventana limpia (BLOQUEA: ejecutar con la aplicacion detenida, antes y despues de migrar)
IF OBJECT_ID(N'dbo.AperturasCaja') IS NOT NULL
BEGIN
  DECLARE @cajas int; SELECT @cajas = COUNT(*) FROM dbo.AperturasCaja WHERE Cerrada = 0 AND IsDeleted = 0;
  INSERT #R VALUES (CASE WHEN @cajas > 0 THEN 'BLOQUEO' ELSE 'INFO' END, 'Cajas abiertas', CONCAT(@cajas, N' turno(s) abierto(s): la ventana exige cerrar todas las cajas.'));
END;
-- Sin VIEW SERVER STATE la vista de sesiones solo muestra la propia: no se puede afirmar que no haya otras (falla cerrada).
IF ISNULL(HAS_PERMS_BY_NAME(NULL, NULL, 'VIEW SERVER STATE'), 0) = 0
  INSERT #R VALUES ('BLOQUEO', 'Sesiones activas', N'Este login no tiene VIEW SERVER STATE: no puede ver las sesiones ajenas. Ejecutar el preflight con un login administrador.');
ELSE
BEGIN
  -- Cuentan las sesiones paradas en la base y también las que, desde OTRA base, tienen bloqueos o una transacción sobre ella (nombres de tres partes).
  DECLARE @aj int = (
    SELECT COUNT(*) FROM sys.dm_exec_sessions s
    WHERE s.is_user_process = 1 AND s.session_id <> @@SPID
      AND (s.database_id = DB_ID()
           OR EXISTS (SELECT 1 FROM sys.dm_tran_locks l WHERE l.request_session_id = s.session_id AND l.resource_database_id = DB_ID())
           OR EXISTS (SELECT 1 FROM sys.dm_tran_session_transactions st
                      JOIN sys.dm_tran_database_transactions dt ON dt.transaction_id = st.transaction_id
                      WHERE st.session_id = s.session_id AND dt.database_id = DB_ID())));
  INSERT #R VALUES (CASE WHEN @aj > 0 THEN 'BLOQUEO' ELSE 'INFO' END, 'Sesiones activas', CONCAT(@aj, N' sesion(es) ajena(s) en la base: la ventana exige la aplicacion y otros clientes detenidos.'));
END;

------------------------------------------------------------------ Resultado
SELECT Nivel, Control, Detalle FROM #R ORDER BY CASE Nivel WHEN 'BLOQUEO' THEN 0 WHEN 'ADVERTENCIA' THEN 1 ELSE 2 END, Control;
DECLARE @bl int = (SELECT COUNT(*) FROM #R WHERE Nivel = 'BLOQUEO'), @ad int = (SELECT COUNT(*) FROM #R WHERE Nivel = 'ADVERTENCIA');
PRINT CONCAT(N'RESULTADO: ', CASE WHEN @bl > 0 THEN N'NO-GO' ELSE N'GO' END, N' · bloqueos=', @bl, N' · advertencias=', @ad);
DROP TABLE #R;
IF @bl > 0 RAISERROR(N'NO-GO: hay bloqueos', 11, 1);

