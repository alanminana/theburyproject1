# Fase 4 — Excepción conocida de las pruebas y defectos preexistentes fuera de alcance

Registro previo al congelamiento de la fase 4 (2026-12-02). Nada de lo que figura aquí se corrigió en la rama de dolarización: no pertenece a su alcance y
corregirlo ampliaría el cambio. Cada punto queda para una tarea propia, a decisión del propietario.

## 1. Excepción conocida: `CancelarVsPagoLockModelSqlServerTests.I4`

| Campo | Detalle |
|---|---|
| Prueba | `I4_GuardiaPasaYElPagoConfirmaAntesDeLaCargaDeCuotas_NoDebeQuedarPagoEnCreditoCancelado` (`TheBuryProyect.Tests/Concurrency/CancelarVsPagoLockModelSqlServerTests.cs`) |
| Qué es | Un **modelo** de los bloqueos de «cancelar venta» contra «registrar pago» escrito con SQL directo sobre el esquema descartable `[qaconc]`. No ejecuta los servicios reales. |
| Resultado | **Falla**, y así está declarado en el propio código: «I-4 (FAIL esperado — TOCTOU)». Modela el orden de bloqueos **sin** la mitigación, para documentar la carrera que existía. |
| Desde cuándo | Falla igual en la base de la fase 3 (`cb53d883`). No la introduce ni la modifica la dolarización. |
| Por qué no es un defecto del producto | La misma carrera contra los **servicios reales** está cubierta por `CancelarVsPagoServiciosRealesSqlServerTests.I4_PagoIntercaladoTrasLaGuardia_…` y `I4_PagoMultiple_…`, que **pasan** (9/9 en la clase): ninguna venta cancelada queda con un pago aplicado. |
| Tratamiento | Se informa siempre como **1 fallida (esperada)** en el gate SQL Server; no se omite, no se marca como `Skip`, no se cambia su aserción ni se excluye del conteo. |
| Requisito de infraestructura | Abre directamente la base `qa_fin_conc_f4` (la del gate); si no existe en el LocalDB, toda la clase falla por infraestructura: crearla vacía antes de correr el gate. |

## 2. Defectos preexistentes observados durante la validación 4.6 (fuera de alcance)

Se vieron en el laboratorio porque las pantallas también muestran datos en pesos. Ninguno es de dolarización: aparecen igual con créditos y ventas solo en pesos.

| # | Defecto | Dónde | Impacto | Severidad sugerida |
|---|---|---|---|---|
| P-1 | Horarios en UTC en mora: «Última ejecución», pie del PDF de morosidad y nombre del archivo exportado | `Views/Mora/Index.cshtml`, exportación del reporte de morosidad | La hora informada difiere 3 h de la hora comercial; puede confundir al operador | Baja |
| P-2 | El total de una venta a crédito personal se trunca a pesos enteros mientras el cotizador muestra centavos | `VentaService.TruncarAPesos` (regla existente) | Diferencia de centavos entre cotizador y venta; es una regla vigente, no un error de cálculo, pero la presentación es inconsistente | Baja (decisión de negocio) |
| P-3 | La tabla «Detalle por cuota» del resumen lateral se desplaza horizontalmente a 1366 px | Resumen lateral de la venta a crédito | Hay que desplazar para ver todas las columnas; no se pierden datos | Baja |
| P-4 | Al rechazar un cobro, el mismo mensaje aparece tres veces (resumen de validación, alerta y campo) | Pantalla de pago de cuota | Ruido visual; el mensaje es correcto | Baja |
| P-5 | Tablas con encabezados `th` sin `scope` | Dashboard, reporte de morosidad, plan de cuotas | Accesibilidad: los lectores de pantalla asocian peor encabezados y celdas | Baja |

### 2.1 Fragilidad de una prueba ante la medianoche real

| # | Defecto | Dónde | Impacto | Severidad sugerida |
|---|---|---|---|---|
| P-6 | `H10-B13 [B13m]` (cancelación tras la medianoche comercial) falló una vez en la corrida del 2026-12-02/03 que **cruzó la medianoche real de Argentina**; aislada a las 00:02 y en la repetición completa (110/110) pasa | `FinResidualSqlServerTests.ChequesCajaCerrada.cs` (`B13m_…`) | Falso negativo intermitente del gate SQL Server si la corrida atraviesa las 00:00 comerciales; no afecta al producto | Baja (prueba) |

Ya registrados antes y diferidos por decisión del propietario (no se repiten): fechas en UTC de Movimientos valorizados y tamaño del cartel de error de la edición
de venta ([decisiones-pendientes.md](decisiones-pendientes.md)).
