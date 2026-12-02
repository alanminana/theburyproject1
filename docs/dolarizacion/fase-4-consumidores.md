# Fase 4 — consumidores de cuotas y saldos

> **Fuente de verdad ejecutable:** `Services/Moneda/LectoresDeDeudaEnDolares.cs` (estado por archivo: PendienteUsd / Adaptado /
> SoloPesosPorDiseno / NoAplica). Una prueba de arquitectura exige que coincida con el código y la compuerta de créditos en dólares
> no abre mientras haya lectores pendientes. Estado actual (2026-12-02): 6 lectores **adaptados y probados** (cupo, validación de ventas, simulación, proyección del plan, mapeos, reporte de morosidad),
> 1 **rechaza expresamente** (punitorios), varios **parciales** (Dashboard, Mora, baja de clientes, `CreditoService`) y el resto pendiente. Los pendientes quedan
> protegidos de forma central por el filtro `SoloPesosFijos` (no ven créditos en dólares) y el cobro se rechaza explícitamente. Ver §6 quater del diseño.

Fecha: 2026-12-02 · Inventario por búsqueda en código (`Cuota`, `Cuotas`, `PagoCuota`, `_context.Cuotas`) sobre
Services, Controllers, Data, Helpers, ViewModels y Views. **No asume que los 37 archivos del relevamiento previo sean
todos**: se encontraron 63 archivos que nombran la entidad; los que realmente leen importes están en las categorías A–C.
Las cuotas de **tarjeta** (`ConfiguracionTarjeta`, `DatosTarjeta`, `CalcularCuotasTarjeta`) son otro concepto y no se tocan.

Regla: ningún lector decide deuda con `Cuota.Monto*` de un crédito `Dolares`. Todos pasan por `IDeudaCreditoService` o
rechazan por modalidad (`ExigirPesosFijos`). Hasta migrarlos, **no existe camino para crear un crédito en dólares**.

## A. Deben migrar a `IDeudaCreditoService` (leen saldo/deuda como pesos)

| Archivo | Uso | Etapa |
|---|---|---|
| `Services/CreditoService.cs` | cobro (`CalcularSaldoPendienteCuota`), adelanto de última cuota, `Credito.SaldoPendiente`, capital pendiente, tolerancia 0,01 | 4.3 |
| `Services/PunitorioService.cs`, `PunitorioCalculator.cs`, `Interfaces/IPunitorioService.cs` | base de punitorio y pendiente aplicado | 4.4 |
| `Services/MoraService.cs` (+ `ConfiguracionMoraService`) | monto vencido, prioridad, bloqueos, acuerdos | 4.4 |
| `Services/CreditoDisponibleService.cs` | cupo disponible | 4.4 |
| `Services/ClienteAptitudService.cs`, `ClienteScoringService/Calculator.cs`, `ClienteService.cs` | mora y cuotas impagas para aptitud/scoring | 4.4 |
| `Services/DashboardService.cs` | monto vencido y por vencer | 4.4 |
| `Services/ReporteService.cs` | reportes de cuotas con saldo | 4.4 |
| `Controllers/CajaController.cs`, `Services/CajaService.Cheques.cs` | cuotas a cobrar/cobradas en caja | 4.3 |
| `Services/CreditoUiQueryService.cs`, `PlanCuotasProyector.cs`, `EstadoCuotaResolver.cs` | proyección y estado de cuotas | 4.1–4.3 |
| `Services/ValidacionVentaService.cs` | `VerificarCupoUnificado` y `ObtenerSaldoCreditoPropioAsync` leen `Credito.SaldoPendiente` (hallazgo de Codex) | 4.4 |
| Filtros SQL en `MoraService` (proceso de mora e impacto en puntaje) | excluyen cuotas por `MontoTotal − MontoPagado` | 4.4 |
| `Services/PagoCuotaBackfillService.cs` | backfill del ledger (solo créditos en pesos) | 4.1 (guarda) |

## B. Documentos y vistas (importes mostrados)

`ContratoVentaCreditoService`, `Documentos/DocumentoContextoBuilder` (+ `DocumentoCatalogo`, `DocumentoConfiguracion*`,
`DocumentoSeeder`), `PlantillaContratoCredito/CreateEdit`, `Views/Credito/*` (Details, Index, PagarCuota, AdelantarCuota,
CuotasVencidas, Delete, ConfigurarVenta, `_ConfigurarVentaEmbebida`, `_PanelClientePartial`), `Views/Mora/*`,
`Views/Dashboard/Index`, `Views/Venta/_VentaWizardForm`, `Views/Cotizacion/_CotizadorForm`, ViewModels de crédito, cuota,
mora y pago. Etapa 4.2/4.5: muestran USD + equivalente + cotización; contratos y recibos esperan textos del asesor.

## C. Operaciones que rechazan créditos en dólares (fail-closed)

| Operación | Archivo | Decisión |
|---|---|---|
| Acuerdos de pago / refinanciación | `MoraService`, `AcuerdoPagoCobertura` | C-09: rechazo |
| Cancelar venta con cuotas cobradas | `VentaService` | C-11: se mantiene el rechazo actual |
| Devolución de venta financiada en USD con cobros | `DevolucionService`, `NotaCreditoCanje` | C-11/D-14: rechazo hasta criterio contable |
| Reverso de cobros | (no existe) | C-11: no se agrega |
| Cancelación anticipada | (no existe) | C-06: no se agrega |

## D. Sin cambios

Configuración de planes y tasas (`ConfiguracionPago*`, `ProductoCreditoPersonalConfigService`), seeds
(`RolesPermisosSeeder`: permiso nuevo en 4.5), `AutoMapperProfile` (mapear columnas nuevas solo en 4.2), `AppDbContext`
(columnas y CHECK en 4.1).

## Garantía automática

Prueba de arquitectura (4.1): las columnas `*Usd`, `CotizacionOrigen`, `CotizacionCobro` y `Modalidad` solo pueden
referenciarse desde los archivos de las categorías A–C y desde la migración; un archivo nuevo que las use falla el CI.
