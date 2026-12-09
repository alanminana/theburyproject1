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
- `DolarizacionRendimiento` (`QA_DOLAR_PERF=1`): ejecutada en la ronda de cierre; ver sección 6b.
- Ronda de cierre: se repitió solo `VentaReferenciasCreditoServiceTests` (64/64) tras el cambio del circuito de autorización; no se repitió el resto porque el cambio no toca otro código.

## 5. Verificación en navegador (laboratorio :5250, base `TheBuryDolar_f5`)

Todo con operaciones sintéticas creadas desde la interfaz y contrastado con la base del laboratorio (cliente sintético 1005, sin datos de terceros).

### 5.1 Defecto confirmado y corregido: autorización que no volvía a pendiente

Síntoma: una venta a crédito ya **Autorizada** (por la excepción documental) a la que aparece una causal nueva (BCRA/Veraz no validable del cliente sin CUIL) quedaba bloqueada: el servidor respondía "Guardá la venta de nuevo para pedir la autorización", pero el paso "Estado del crédito" del asistente no tiene botón de guardar y `asegurarBorradorPersistido` no volvía a guardar cuando el crédito ya existía. Callejón sin salida.

Causa: la transición `Autorizada → PendienteAutorizacion` (`ReconciliarRazonesVigentesEnEdicion`) existía y era correcta, pero solo corre al **guardar** la venta; ningún camino la disparaba desde el configurador del crédito.

Corrección (mínima, sin relajar ningún control):
- `VentaService`: los gates `ExigirAutorizacionDeReferencias` / `ExigirTodasLasRazonesAutorizadas` siguen lanzando la misma `InvalidOperationException` (mismo tipo y mensaje), y agregan la marca `Exception.Data["AutorizacionDesactualizada"]` solo cuando la venta figura Autorizada.
- `CreditoController.ConfigurarVenta` (GET embebido): devuelve `guardarVentaDeNuevo=true` junto al 409.
- `venta-credito-embebido.js`: ante esa marca reintenta **una sola vez** guardando el borrador (`EditAjax`), lo que invalida la autorización anterior (limpia autorizador, fecha y motivo), deja la venta pendiente y conserva las razones ya autorizadas.
- El gate sigue cerrado: tras el reintento la venta queda en Pendiente y hace falta la autorización de un segundo usuario con permiso. BCRA/Veraz no se omite.

Comprobado en navegador: la venta 2049 pasó de Autorizada a Pendiente (estado 1, autorizador nulo), el gerente autorizó la razón nueva, se configuró el crédito y se confirmó. Prueba automática agregada en `VentaReferenciasCreditoServiceTests` (marca solo con estado Autorizada; sin marca con la venta ya pendiente). Revisión de Codex (adversarial, N2): **approve, sin hallazgos**; hash del worktree idéntico antes y después.

### 5.2 Circuitos validados (con verificación en base)

| Circuito | Resultado | Verificación en base |
|---|---|---|
| Venta a crédito en dólares, 3 cuotas (VTA-3, crédito 1029) desde un presupuesto convertido | OK | capital US$7,72 = $12.278 − anticipo $2.000; 3 cuotas $4.324,80 / $4.324,80 / $4.356,60 = total a pagar $13.006,20 |
| Venta a crédito en pesos, 4 cuotas fijas (VTA-4, crédito 1030) | OK (con contrato) | 4 × $3.046,14 = $12.184,56; anticipo $3.000 en caja |
| Anticipo en pesos | OK | ingreso de caja $2.000 / $3.000 |
| Anticipo en dólares billete (VTA-5, US$1,50) | OK | capital $11.893 = $14.278 − US$1,50 × 1.590; caja USD +1,50 (equiv. $2.385), caja pesos ingreso/egreso $2.385 |
| Cobranza de cuota en dólares (cuota 1, US$2,72 en billetes) | OK | 1 pago, caja pesos ingreso/egreso $4.324,80, movimiento USD 2,72 a $1.590 |
| Facturación y comprobante (FA-B-202612-000003) | OK | total $14.278,00 en pesos; leyenda "documento no válido como factura" |
| Inventario | OK | una salida de stock por venta confirmada, stock coherente |
| Conciliación de caja | OK | esperado $80.678,50 y US$4,22 = suma de movimientos; cierre "Exacto, sin diferencias" |
| Dashboard | OK | 6 ventas del día, USD pactado, cobranza $4.324,80, saldo USD = capital pendiente |
| Reportes (ventas, IVA, morosidad, márgenes) | OK | ventas $68.516,50 / por tipo de pago; IVA solo de ventas facturadas |
| Aviso anticipado de autorización invalidada | OK | al cambiar el plan (gastos US$5→6) la pantalla de confirmación (solo lectura) avisa y no ofrece confirmar; al restaurar el valor vuelve a valer la huella |
| Prevención de doble envío | OK | doble clic en "Confirmar y generar cuotas" y en "Confirmar pago": 1 movimiento de stock, 3 cuotas, 1 pago |
| Aviso de cambio de precios (D-06) | OK | "Aceptar los importes nuevos" antes de guardar |
| 768 px y 390 px | OK | sin desborde de página en 9 pantallas; inspección visual de Detalle de crédito (la tabla de cuotas se desliza dentro de su contenedor, con el texto guía), Pagar cuota y Confirmación |

### 5.3 Hallazgos del ensayo (no son defectos de la integración)

- **Plantillas de contrato heredadas de la base de `main`.** La plantilla "Plantilla base" usaba `{{INTERES_MORA}}` (interés diario) y la plantilla documental `CONTRATO_VENTA_CREDITO` v1 usaba `{{contrato.interesMoraDiario}}`: con un punitorio positivo el sistema bloquea la generación del contrato ARS (validación existente en `main`, `VariablesInteresDiarioAntiguas`). Además, el DNI del vendedor de la plantilla estaba guardado con puntos ("37.898.524") y el formulario no deja guardar. En el laboratorio se normalizó el DNI sin puntos, se reemplazó la frase por `{{INTERES_MORA_TEXTO}}` y se publicó la versión 2 de la plantilla documental con `{{contrato.interesMoraTexto}}`. **El texto legal definitivo lo decide el propietario**; ver controles previos.
- Consola: un 400 de la vista previa de "Pagar cuota" al elegir dólares billete antes de ingresar los dólares (validación esperada, sin efecto).
- Un aviso residual "Debe generar e imprimir el contrato…" se mostró una vez junto al cartel de confirmación (TempData de un intento previo); el estado final de la venta es correcto.
- La cotización manual del laboratorio quedó en $1.600 / $1.640 (se cargó para la prueba del aviso; no afecta ningún criterio).
- Resumen por alícuota del comprobante: la línea suma $14.278,20 y el resumen $14.278,00 (redondeo conocido; criterio fiscal pendiente).

## 6. Observaciones

- El rótulo de la pantalla dice "Laboratorio de la fase 4" también en el catálogo f5.
- 12 lotes de precios de la línea base bloquean la activación de la dolarización en el clon y hubo que cancelarlos (en el laboratorio; en producción **no se cancela nada** sin decisión del propietario, ver controles previos).
- El rol Vendedor de la base legacy tiene `ventas.update`/`ventas.invoice` personalizados: el procedimiento de permisos los reporta.
- El cliente sin CUIL exige autorización de un segundo usuario para crédito.

## 6b. Rendimiento (`DolarizacionRendimiento`, `QA_DOLAR_PERF=1`)

Previo: disco C: 6,3 GB libres, D: 143 GB; la prueba crea un catálogo descartable chico. Compilación Debug, LocalDB, con el laboratorio corriendo en la misma máquina (la referencia de la fase 3 fue Release): sirve de tendencia, no de dimensionamiento del servidor.

| Productos | Operación | Filas de auditoría | Espacio | Bytes/fila | Vista previa | Aplicación | Referencia fase 3 (aplicación) |
|---|---|---|---|---|---|---|---|
| 1.000 | activar | 6.000 | 0,7 MB | 129 | 0,4 s | 3,0 s | 3,9 s |
| 1.000 | revaluar | 6.000 | 0,7 MB | 121 | 0,1 s | 2,3 s | 3,5 s |
| 5.000 | revaluar | 30.000 | 3,5 MB | 122 | 0,2 s | 8,4 s | 5,4 s |
| 20.000 | revaluar | 120.000 | 14,1 MB | 122 | 0,9 s | 38,8 s | 31,0 s |

Umbrales de aceptación propuestos (medición, no regresión): bytes por fila ≤ 151 (cumple: 122); aplicación con 1.000 productos ≤ 5 s (cumple); con 5.000 ≤ 15 s (cumple); con 20.000 el resultado supera los 20 s de espera de las ventas, como ya documentó la fase 3: con catálogos de ese tamaño la aplicación debe hacerse fuera de horario comercial. La vista previa se mantiene bajo 1 s en todos los tamaños. La diferencia contra la referencia (más lenta en 5.000 y 20.000) es compatible con Debug y con el laboratorio en ejecución; para decidir sobre un catálogo real, repetir en Release en el equipo destino.

## 6c. Matriz de aceptación

| Criterio | Estado |
|---|---|
| Integración en orden, sin conflictos, árbol idéntico a F49 | Cumplido |
| 18 migraciones aditivas; B-1 resuelto como procedimiento | Cumplido |
| Respaldo, restauración y permisos con rollback ensayados (clon) | Cumplido |
| Suite completa y SQL Server por clase | Cumplido (I4 esperado) |
| Defecto de autorización corregido y revisado por Codex | Cumplido |
| Circuitos de crédito ARS/USD, anticipos, cobranza USD, caja, inventario, dashboard, reportes, comprobante | Cumplido (sección 5.2) |
| Aviso anticipado, doble envío, 768/390 px | Cumplido |
| Rendimiento medido y documentado | Cumplido (Debug; repetir en Release en destino) |
| Criterios fiscales y contables (VP-06, VP-07, factura quote, pagos mixtos, mención fiscal, C-00/C-12/C-13) | **Pendientes del propietario; no se asumió ninguna regla** |
| Controles previos de producción | Documentados en `fase-5-preparacion-produccion.md`; ninguno ejecutado sobre datos reales |

## 7. Pendientes legales/contables (sin asumir reglas nuevas)

VP-06 diferencia de cambio, VP-07 devoluciones USD (bloqueadas), factura *quote*, pagos mixtos, mención fiscal, C-00/C-12/C-13.

## 8. Riesgos y rollback

- Riesgo principal: migrar una base real sin el procedimiento B-1. Mitigación: respaldo previo + autorización explícita + permisos con token.
- Rollback del código: no fusionar (esta rama es un ensayo). Rollback de datos: restaurar el `.bak` previo a la migración; los permisos se revierten con `permisos-circuito-venta.ps1 -Modo Rollback`.
- Las migraciones son aditivas, pero la reversión por `Down` no está ensayada sobre datos de USD: usar la restauración del respaldo.

## 9. Estado

**LISTO PARA COMMIT** respecto de lo técnico del ensayo. Siguen abiertos, fuera de este alcance: los criterios fiscales y contables y los controles previos de producción (documento aparte), más el texto legal de las plantillas de contrato.
