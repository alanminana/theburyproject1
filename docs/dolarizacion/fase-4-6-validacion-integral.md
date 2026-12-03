# Fase 4.6 — Validación integral y cierre técnico del laboratorio

Estado: **cierre técnico del laboratorio**. Rama `task/dolarizacion-fase4-20261202` (sin PR, sin fusionar). El cierre técnico **no** autoriza el uso comercial:
C-00 (legal), C-07 (tasa de punitorios), C-12 (cláusulas de contratos, pagarés y recibos) y C-13 (diferencia de cambio) siguen pendientes.

## 1. Preparación (solo `TheBuryDolar_f4`, datos sintéticos, compuerta real)

- **Aislamiento**: el marcador `.laboratorio-dolarizacion` declara `TheBuryDolar_f4`; la app corre en Development contra `(localdb)\MSSQLLocalDB`. La pantalla
  «Créditos en dólares» informa «Laboratorio de la fase 4».
- **Respaldo previo**: `C:\Users\c0sm3\lab-f4-backups\TheBuryDolar_f4_pre46.bak` (COPY_ONLY, antes de cualquier cambio).
- **Permisos**: el seeder creó `creditos.otorgardolarizado` (solo SuperAdmin). Durante la validación se asignó y revocó **por la interfaz** (Seguridad → Roles).
- **Datos sintéticos creados por la interfaz**: clientes «Cliente Lab A…E» (DNI 30222333–30222337) con documentación sintética verificada; planes de crédito personal de
  3, 6 y 12 cuotas con recargo 0 % (no se inventaron tasas); límites de cupo por puntaje; una caja adicional («LAB46»). Productos: los sintéticos existentes.
- **Configuración del laboratorio** (no aplica a ninguna base real): punitorio de pesos al **0 %** (la plantilla de contrato en pesos exige una versión vigente; no se
  habilitan punitorios), «referencias verificadas mínimas» = 0.
- **Cotización**: carga manual vigente (1.950, luego 2.000 para el cambio de cotización).
- **Habilitación**: un SuperAdmin habilitó el otorgamiento y los planes de 3 y 6 cuotas **desde la interfaz**, con motivo (auditado). El plan de 12 cuotas quedó sin dólares
  a propósito. La compuerta real pasó a «Abierta». Nada de SQL directo ni dobles de la compuerta.
- **Única manipulación directa de datos**: para observar mora se corrieron **75 días hacia atrás los vencimientos** de las tres primeras cuotas de dos créditos
  sintéticos (CRE-202612-000004 en dólares y CRE-202612-000006 en pesos), solo en `TheBuryDolar_f4`. Simula el paso del tiempo; no toca importes ni la compuerta.

Usuarios de prueba. Las contraseñas **no se versionan**: se rotaron al cierre (2026-12-02) por la pantalla de Seguridad (reseteo auditado) y se entregan al
propietario fuera del repositorio (archivo local del equipo del laboratorio, con acceso restringido al usuario de Windows). Las usadas durante la validación ya no
son válidas.

| Usuario | Rol | Para qué |
|---|---|---|
| `admin` | SuperAdmin | Habilitación, otorgamiento, cobro con cotización vencida |
| `gerente` | Gerente + `creditos.otorgardolarizado` | Autoriza ventas (BCRA sin CUIL); permiso de otorgar asignado por la interfaz |
| `administrador` | Administrador (permiso asignado y luego **revocado**) | Usuario autorizado no SuperAdmin; prueba de revocación |
| `vendedor` | Vendedor (sin el permiso) | Usuario sin permiso de otorgamiento |
| `cajero` | Cajero | Cobranza (sin caja propia en el laboratorio) |

## 2. Matriz de aceptación

Evidencia: «BD» = consulta a `TheBuryDolar_f4`; «Captura» = `capturas-4-6/`; «Prueba» = prueba automatizada.

### 2.1 Circuitos funcionales (navegador, compuerta real)

| Funcionalidad | Esperado | Obtenido | Evidencia | Estado |
|---|---|---|---|---|
| Venta de contado | Confirma y suma a caja | VTA-202612-000002, $ 51.338,81, movimiento de caja 1 | BD | Aprobado |
| Venta con crédito en pesos | Igual que siempre (contrato, cuotas en pesos) | VTA-…03 / CRE-…02: 3 cuotas $ 99.829,33/33/34, contrato en pesos generado | BD | Aprobado |
| Venta con crédito en dólares | Otorga con la cotización aceptada | VTA-…04 / CRE-…03: US$ 127,94 a $ 1.950 (cotización 54) | BD, captura 02/03 | Aprobado (tras la corrección 3.1) |
| Simulación y aceptación del cliente | Sin aceptación no se otorga | Botón deshabilitado; POST sin aceptación → 409 con el motivo | Captura 02 | Aprobado |
| Anticipo en pesos | Se cobra en pesos, no se convierte | Movimiento de caja $ 50.000 «Anticipo de crédito CRE-…03» | BD | Aprobado |
| Cuotas en dólares | Σ cuotas = capital | 42,64 + 42,64 + 42,66 = 127,94; equivalentes 83.148/83.148/83.187 | BD | Aprobado |
| Cobro parcial | Acredita al centavo; no cobra lo que no aplica | $ 40.000 → US$ 20,51; cobrados $ 39.994,50; $ 5,50 no aplicados | BD, captura 06 | Aprobado |
| Cambio de cotización | El formulario viejo se rechaza | Cotización 1.950 → 2.000: POST con la vieja → 409 «La cotización del dólar cambió» | — | Aprobado |
| Cobro del saldo pendiente | Saldo USD a la cotización nueva | US$ 22,13 × 2.000 = $ 44.260 | BD, captura 07 | Aprobado |
| Adelanto de última cuota | Cuota completa, sin quita | Cuota 3: US$ 42,66 × 2.000 = $ 85.320 | BD | Aprobado |
| Finalización del crédito | Saldo 0 en USD y en pesos | CRE-…03 Finalizado; Σ USD acreditados = 127,94 | BD | Aprobado |
| Conciliación de caja | Cobros = pagos = movimientos; arqueo exacto | Σ pagos $ 371.577,76 = Σ cobros de caja; cierre **Exacto** $ 482.916,57 | BD, captura 16 | Aprobado |
| Mora y alertas | Mora por días y saldo en USD | 2 alertas críticas: US$ 12,96 (≈ $ 25.920) y $ 25.668,99; 75 días | Captura 09 | Aprobado (fechas desplazadas, §1) |
| Aptitud y scoring | La mora en USD cuenta | «Requiere autorización» por mora de 75 días; puntaje mostrado | Captura 11 | Aprobado (recálculo global de puntajes: solo pruebas 4.4) |
| Cupo crediticio | Consume el equivalente actual | $ 3.000.000 − (US$ 25,92 × 2.000) = $ 2.948.160 | Captura 11 | Aprobado |
| Dashboard | USD aparte, sin mezclar | Sección «Créditos en dólares»; KPI vencido con la nota de conversión | Captura 12 | Aprobado (tras la corrección 3.4) |
| Reportes y exportaciones | USD en vista, Excel y PDF | Tarjeta e «incl. US$ 12,96»; Excel columna K; PDF con la línea de dólares | Excel/PDF descargados | Aprobado |
| Documentos informativos de prueba | Solo en el laboratorio, rotulados | Vista de prueba del crédito; comprobante informativo de cada cobro | Captura 04 | Aprobado (tras la corrección 3.5) |
| Cancelación permitida | Crédito en USD configurado sin confirmar | VTA-…07 cancelada, CRE-…07 cancelado, sin movimientos de caja | BD | Aprobado |
| Cancelación rechazada | Con anticipo/cobros no se anula | VTA-…04: «tiene un anticipo cobrado de $ 50.000,00» | — | Aprobado |
| Créditos en pesos (regresión) | Sin cambios | Cobros de CRE-…02 y CRE-…06 en pesos, sin menciones a dólares | BD | Aprobado |

### 2.2 Seguridad y permisos

| Caso | Esperado | Obtenido | Estado |
|---|---|---|---|
| Usuario sin permiso de otorgamiento (`vendedor`, `administrador` antes de asignar) | No ve la opción; el servidor rechaza | Sin radios de moneda; POST forzado → 403 «No tenés el permiso…» | Aprobado |
| Usuario autorizado no SuperAdmin (`administrador` con permiso) | Puede otorgar | Otorgó CRE-202612-000004 (US$ 25,92, 6 cuotas) | Aprobado |
| Plan no habilitado (12 cuotas) | Rechazo | 403 «El plan de 12 cuotas no admite créditos en dólares» | Aprobado |
| Habilitación global desactivada | No se otorga; se sigue cobrando | Otorgar → 403; cobro de CRE-…03 registrado y crédito finalizado | Aprobado |
| Revocación del permiso | Efecto inmediato | Sin volver a iniciar sesión: opción oculta y 403 | Aprobado |
| Cotización vencida sin autorización | Rechazo | SuperAdmin sin motivo → 400; `administrador` con motivo → 400 | Aprobado |
| Cotización vencida con autorización | Cobra y deja constancia | SuperAdmin + motivo: US$ 4,32 a $ 1.930, «vencida, autorizada por un SuperAdmin» | Aprobado |
| Cotización inexistente | Bloquea | No reproducible en el laboratorio sin borrar el historial de cotizaciones | Prueba SQL Server (`CobranzaDolaresSqlServerTests`); **no validado en navegador** |
| Doble envío | Un solo pago | Dos POST simultáneos con el mismo `OperacionExternaId` → 1 pago, 1 movimiento de caja | Aprobado |
| Fuera del laboratorio | No opera | Entorno Staging: la copia **no arranca** (`LaboratorioBaseNoPermitidaException`); Development contra otra base: no arranca y no abre la conexión | Aprobado |
| Documentos legales no aprobados | No se emiten | Contrato/pagaré en USD: «no pueden generarse (C-12)»; solo vista de prueba | Aprobado |

### 2.3 Validación visual (1440, 1366 y 390 px)

13 pantallas (habilitación, configuración en USD, detalle de crédito con mora y finalizado, pago, adelanto, preparación del contrato, documento de prueba, dashboard,
mora, reporte de morosidad, cliente, listado de créditos, cuotas vencidas) en los tres anchos: **ninguna desborda el documento**; las tablas anchas se desplazan dentro
de su contenedor («Deslizá»). Controles y botones de las pantallas de dólares con nombre accesible; avisos con `role`. Capturas en `capturas-4-6/`.

## 3. Defectos encontrados en el laboratorio y corregidos

1. **Un crédito en dólares no se podía confirmar en el navegador** (alto): la confirmación exigía el contrato y C-12 impide generarlo. Las pruebas de 4.2 no lo
   veían porque simulan el contrato. Ahora `VentaController` confirma sin contrato **solo** si la compuerta real está abierta para otorgar (laboratorio + habilitación);
   fuera, error. `Preparar` muestra en el laboratorio «Sin contrato ni pagaré (C-12 pendiente)», la vista de prueba y «Confirmar operación». Pesos: sin cambios.
2. **Número de crédito repetido** (alto): el número salía del último Id **visible** y el filtro `SoloPesosFijos` ocultaba el crédito en dólares, de modo que la venta
   siguiente repetía `CRE-…-000003` y fallaba contra `IX_Creditos_Numero`. `CreditoService` y `VentaService` ahora usan `ConEliminadosYCreditosEnDolares`.
3. **Simulación en dólares**: «Cuota estimada» (promedio redondeado) no coincidía con la primera cuota real; «Equivalente en pesos hoy» mostraba el saldo en pesos sin
   convertir. Ahora «Primera cuota» y «Saldo en pesos que se convierte»; filas con formato (`kv`); la unidad US$ va en el título de la tabla de cuotas.
4. **Dashboard**: la efectividad en dólares mostraba 0 % en un mes sin cuotas en dólares vencidas (cobros adelantados). Ahora «—» con la aclaración.
5. **Documento de prueba**: anticipo y equivalente sin formato monetario («50000,00»), «Total del plan US$ 0,00» antes de generar cuotas y la fecha de la cotización en
   día UTC («03/12» para una carga del 02/12 a las 22:15). Corregido (también en las etiquetas de equivalentes: `ReferenciaCotizacion.FechaComercial`).
6. **Detalle del crédito**: los indicadores redondeaban a dólares enteros («US$ 128» por US$ 127,94) y el CFTEA salía negativo al comparar equivalentes en pesos.
   Ahora con centavos y «No aplica a créditos en dólares».
7. **Detalles visuales**: «US$» separado del importe a 390 px; aviso de cotización vencida partido en columnas; título de la tabla de cobranza USD cortado a 390 px.

Revisión independiente de Codex (final, sobre `cb53d883..HEAD` más los cambios de 4.6, centrada en integridad monetaria, concurrencia, idempotencia, permisos,
caja, aislamiento y regresiones en pesos). Dos hallazgos medios, confirmados en el código y corregidos:

8. **Posible deadlock cobro en dólares vs. cierre de caja** (medio): la apertura se consultaba dentro de la transacción serializable antes del `UPDLOCK`; el cierre
   podía cruzarse (el mismo patrón que el circuito en pesos ya había resuelto como H-CAJA-4). Ahora la apertura candidata se resuelve fuera de la transacción y
   `RegistrarMovimientoCuotaAsync` la revalida bajo su bloqueo; el reintento idempotente se sigue reconociendo con la caja cerrada. Prueba concurrente dedicada
   en SQL Server con arnés aislado (`CobranzaDolaresVsCierreCajaSqlServerTests`, catálogo propio `…_usdcaja`, una apertura por prueba): cierre primero (el cobro
   espera y se rechaza sin efectos), cobro primero (el cierre espera e incorpora los pesos, diferencia 0) y apertura cerrada después de elegirla (rechazo sin efectos).
   **Verificada contra el código anterior**: con la apertura leída dentro de la transacción, «cierre primero» termina en deadlock con el cierre como víctima y el
   cobro confirmado, y en el tercer caso el cobro cae en otra caja; con la corrección, 3 de 3 pasan.
9. **Dashboard omitía cobros de deudas viejas** (medio): la cobranza mensual en dólares filtraba los cobros por vencimiento. En el laboratorio se ve: diciembre pasó de
   US$ 127,94 a US$ 132,26 (incluye la cuota de septiembre cobrada hoy). Prueba nueva.

Cada corrección tiene su prueba (controlador, servicio, numeración, dashboard, contratos de vista, concurrencia en SQL Server).

## 4. Observaciones que no son de la fase 4 (no se corrigieron)

Registradas como defectos preexistentes P-1 a P-5, con ubicación, impacto y severidad sugerida, en
[fase-4-excepciones-y-defectos-preexistentes.md](fase-4-excepciones-y-defectos-preexistentes.md). Ahí también está la excepción conocida `I4` del gate SQL Server.

## 5. Pruebas automatizadas y revisión independiente

Ver el informe final de la fase: [fase-4-informe-final.md](fase-4-informe-final.md).
