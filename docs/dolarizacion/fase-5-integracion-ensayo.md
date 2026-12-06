# Fase 5: ensayo de integración de la dolarización

Rama: `task/dolarizacion-fase5-integracion-20261206` (sobre `main` 5823ce82). Resultado: **ensayo hecho, sin fusionar, sin tocar bases reales**. Estado final: ver la última sección.

## 1. Qué se integró y en qué orden

Pila lineal de ramas, fusionadas con *merge commit* en este orden: #385 (fase 1) → #386 (fase 2) → #387 (fase 3) → F4 → F47 → F48 → F49 (tip 2e26d41d).
- Conflictos: **ninguno**. El árbol de la rama de integración es idéntico al de F49.
- Alcance: `LaboratorioGuard` suma el catálogo `TheBuryDolar_f5` a la lista cerrada de bases de laboratorio. No hay otro cambio de código sobre F49.
- No se tocaron Proveedores, #383 ni las ramas/laboratorios congelados (f4, f47, f48, f49).

## 2. Migraciones (18, todas aditivas)

| # | Migración |
|---|---|
| 1-4 | Moneda_CotizacionesDolar, Moneda_ReferenciasUsd, Moneda_RecuperacionConversiones, Moneda_TrazabilidadOperaciones |
| 5-7 | Credito_Dolarizacion_Fase4_Modelo, _Fase45_Habilitacion, _Fase47_Complementos |
| 8-12 | Moneda_Fase48_Visualizacion, _CajaDolares, _RecepcionDolares, _CobroPendienteYVuelto, _TrasladosDolares |
| 13-18 | Moneda_Fase49_ConfirmacionIdempotente, _VentaComercialUsd, _FinanciacionUsd, _PresupuestoUsd, _PactoUsdSinNulos, _AutorizacionCreditoDolares |

Revisión: solo agregan tablas/columnas/índices; en `Up` únicamente reemplazan CHECK/índices propios. Ninguna migración reescribe datos existentes.

### B-1 (guard de migraciones de F4 sobre una base con datos)

`MigracionesGuard`/`GuardDdlFase4Interceptor` bloquean las migraciones de F4 en una base con datos salvo `Database:AllowDolarizacionFase4=true` o que la base sea de laboratorio (lista cerrada en `LaboratorioGuard`, solo en `(localdb)\MSSQLLocalDB`). `AllowMigrations` y `--migrate` solos **no** lo levantan. Se resolvió como **procedimiento de autorización explícita**, sin cambiar el guard. Se ensayó sobre un clon migrado de la línea base de `main` (`TheBuryInt_b1`): migró sin errores y con datos conservados.

## 3. Respaldo, restauración y permisos

- Respaldo `.bak` de la base antes de migrar, restauración verificada en un catálogo aparte y migración sobre el clon.
- Permisos de circuito de venta: `scripts/ops/permisos-circuito-venta.ps1` (modos Preflight, Respaldo, Aplicar, Verificar, Rollback; token `PERM49-yyyyMMdd`; `-ConfirmarBaseReal` para `TheBuryProjectDb`). El Rollback se basa en las marcas de la base (`UpdatedBy`/`CreatedBy` = `permisos-circuito-4.9`), respeta las bajas manuales y es idempotente. Se ejercitó sobre un clon en estado "legacy" (Vendedor con facturar activo, Cajero sin confirmar/facturar, una baja manual de `editdraft`).
- `ventas.confirm` es el único permiso que confirma. `Venta/Confirmar` exige confirmar y crear. La conversión del cotizador exige `ventas.confirm`.

## 4. Pruebas automáticas

- Suite completa sobre el código integrado: **10.045 superadas, 0 con error, 307 omitidas** (14 min).
- Pruebas SQL Server por clase (harnesses `QA_*`): todas OK salvo `CancelarVsPagoLockModel` I4, que es un "FAIL esperado" conocido. Las clases de seguridad/RCSI dieron 34/34 con RCSI 0 y 1.
- Nota: correr todo el *namespace* `Concurrency` en un proceso se colgó (testhost sin actividad SQL); se corrió por clase con `--blame-hang-timeout`.
- `DolarizacionRendimiento` (`QA_DOLAR_PERF=1`) **no se ejecutó**.

## 5. Verificación en navegador (laboratorio :5250, base `TheBuryDolar_f5`)

Todo con operaciones sintéticas creadas desde la interfaz.

**Validado (con verificación en base):** activación de la dolarización (cotización manual, vista previa, activación con motivo), habilitación de créditos USD, lotes de precios (cancelar lote), apertura de caja, movimiento de stock, alta de cliente sintético con referencia verificada y tres documentos (subida y verificación desde la interfaz), venta ARS completa y venta comercial USD completa.

**NO VALIDADO en navegador:**
- Venta a **crédito USD** hasta la confirmación, cobro de cuota USD, crédito ARS, presupuesto → conversión del circuito de crédito, caja/inventario/reportes derivados del crédito. La venta de prueba quedó bloqueada: el cliente sin CUIL no puede validarse en BCRA/Veraz y aparece una razón de autorización nueva ("Cliente requiere autorización") que el gerente debe autorizar con la venta de nuevo en estado pendiente de autorización; el guardado del asistente no la reabrió. Hay que rehacer la venta en el orden correcto (asistente → excepción documental → autorización → configurar crédito → confirmar) o usar un cliente con CUIL.
- Aviso temprano de autorización USD invalidada y verificación de doble envío en navegador (el doble envío ya existe por `data-prevent-double-submit`; no se probó el aviso temprano en la interfaz).
- 768 px y 390 px.
- Esas superficies están cubiertas solo por pruebas automáticas; no se declaran validadas.

## 6. Observaciones

- El rótulo de la pantalla dice "Laboratorio de la fase 4" también en el catálogo f5.
- 12 lotes de precios de la línea base bloquean la activación de la dolarización en el clon y hubo que cancelarlos.
- El rol Vendedor de la base legacy tiene `ventas.update`/`ventas.invoice` personalizados: el procedimiento de permisos los reporta.
- El cliente sin CUIL exige autorización de un segundo usuario para crédito.

## 7. Pendientes legales/contables (sin asumir reglas nuevas)

VP-06 diferencia de cambio, VP-07 devoluciones USD (bloqueadas), factura *quote*, pagos mixtos, mención fiscal, C-00/C-12/C-13.

## 8. Riesgos y rollback

- Riesgo principal: migrar una base real sin el procedimiento B-1. Mitigación: respaldo previo + autorización explícita + permisos con token.
- Rollback del código: no fusionar (esta rama es un ensayo). Rollback de datos: restaurar el `.bak` previo a la migración; los permisos se revierten con `permisos-circuito-venta.ps1 -Modo Rollback`.
- Las migraciones son aditivas, pero la reversión por `Down` no está ensayada sobre datos de USD: usar la restauración del respaldo.

## 9. Estado

**REQUIERE AJUSTE**: faltan las verificaciones en navegador listadas como NO VALIDADO en la sección 5 (crédito USD/ARS y derivados, aviso temprano, 768/390 px) y la corrida de `DolarizacionRendimiento`.
