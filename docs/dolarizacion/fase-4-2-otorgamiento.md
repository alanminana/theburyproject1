# Fase 4.2 — Otorgamiento de créditos en dólares (solo laboratorio)

Estado: implementado y probado en la rama `task/dolarizacion-fase4-20261202`. **No habilita nada fuera del laboratorio**: la compuerta
`ICompuertaCreditosDolarizados` sigue cerrada mientras haya lectores de deuda pendientes (hoy los de cobranzas, mora, documentos, etc.; ver
`LectoresDeDeudaEnDolares`). Las pruebas del circuito reemplazan **solo** la compuerta y la cotización por dobles controlados; las barreras de guardado,
los filtros de consulta y los servicios financieros son los reales.

Decisiones pendientes que **siguen bloqueando** partes del circuito (no se inventó ninguna): C-00 (validación legal), C-07 (tasa de punitorios),
C-12 (contratos y pagarés), C-13 (tratamiento contable de la diferencia de cambio).

## 1. Flujo

1. La venta a crédito se crea como siempre: nace un crédito en pesos `PendienteConfiguracion`.
2. **Configurar** (`CreditoController.ConfigurarVenta` → `CreditoService.ConfigurarCreditoAsync`). El asistente muestra el selector «Moneda del crédito»
   (pesos fijos / dólares) **solo** si la compuerta está abierta y el usuario es SuperAdmin (`IOfertaCreditoDolaresService`, solo vista).
   - Simulación: `GET /Credito/SimularPlanVenta?modalidad=Dolares` (servicio `CreditoSimulacionVentaService`): el monto financiado en pesos
     (total de la venta − anticipo) se convierte **una vez** a la cotización vigente (C-02) y el plan se arma con el motor de siempre en dólares.
     Devuelve capital financiado, cuotas, intereses y totales en dólares, **más** su equivalente en pesos, el anticipo en pesos y `cotizacionId`.
   - Al guardar, el servidor exige: rol SuperAdmin del usuario autenticado, compuerta abierta, cotización **vigente**, sin gastos administrativos
     (pendiente del contador), aceptación expresa del cliente y que la cotización que se le mostró (`TipoCambioAceptadoId`) siga siendo la vigente.
     Si cambió: `CotizacionCambioDuranteOtorgamientoException`, HTTP 409 con la nueva cotización, **nada se guarda**, y el formulario pide aceptar de nuevo.
   - Se registran `Modalidad`, `MontoFinanciadoUsd`, `SaldoPendienteUsd`, `TipoCambioOrigen/Id/Fecha`, `AceptacionDolaresPor` (usuario autenticado del
     servidor, nunca un campo del formulario) y `AceptacionDolaresUtc`. `MontoAprobado` (pesos) sigue siendo el financiado en pesos: el **anticipo se
     paga en pesos y no se convierte**.
3. **Confirmar** (`VentaService.ConfirmarVentaCreditoAsync`, dentro de su transacción): vuelve a pasar por la compuerta, exige la aceptación registrada y
   compara la cotización de origen con la vigente; si cambió se rechaza y se revierte todo. Luego genera las cuotas en dólares
   (`SimularPlanCredito` sobre `MontoFinanciadoUsd`): Σ capital = capital financiado exacto, `MontoTotalUsd = capital + interés`, el residuo en la
   última cuota; las columnas en pesos de cada cuota son el equivalente congelado al origen (informativo, no deuda — ver diseño §6 ter).
4. El anticipo (pesos) se asienta en caja igual que siempre.

## 2. Garantías

| Garantía | Dónde |
|---|---|
| Modalidad inmutable | `ConfigurarCreditoAsync` rechaza cambiarla una vez configurada; `CreditosDolaresSaveGuard` solo admite pesos → dólares en el **primer** configurado (`PendienteConfiguracion`/`Solicitado`) y nunca después |
| Autorización de SuperAdmin en el servidor | `CreditoService.AutorizarConfiguracionEnDolaresAsync` (`ICurrentUserService.IsInRole`), `CreditoController` (403) y `IOfertaCreditoDolaresService` (solo vista) |
| Sin persistencia parcial | `ConfigurarCreditoAsync` y la confirmación validan antes de escribir; la confirmación corre en una transacción que se revierte entera |
| Doble envío | la confirmación ya rechaza una venta confirmada; la prueba verifica 1 solo juego de cuotas y 1 solo anticipo |
| Pesos sin cambios | sin `Modalidad=Dolares` ningún camino consulta la compuerta, el rol ni la cotización; las pruebas de pesos del repositorio no cambian |
| Contratos/documentos | C-12 pendiente: no se exige ni se emite contrato/documentos de un crédito en dólares (solo laboratorio) |
| Sin reversos | cancelar la venta de un crédito en dólares **ya otorgado** se rechaza (C-11); antes de otorgarlo se cancela con la compuerta abierta |
| Primera cuota | cobrar la primera cuota al confirmar se rechaza para dólares (cobranzas = 4.3) |

## 2 bis. Hallazgos de la revisión de Codex (corregidos)

1. `EditAjax` guardaba la venta y recién después rechazaba por compuerta cerrada → ahora la compuerta se comprueba **antes** de guardar (`VentaControllerEditAjaxDolaresTests`).
2. La cotización podía cambiar entre la validación y el commit → la configuración y la confirmación toman el bloqueo `MonedaBloqueo.CargaManual` (hasta el fin de la
   transacción, serializa con las cargas manuales) y la confirmación vuelve a comprobar la cotización justo antes del commit. **Límite conocido:** la actualización
   automática desde la fuente oficial no toma ese bloqueo; la segunda comprobación reduce la ventana a milisegundos pero no la elimina (se resolvería serializando
   también esa ruta, que pertenece a la fase 1).
3. Un crédito en pesos devuelto a `PendienteConfiguracion` podía pasar a dólares → la modalidad queda fijada desde la primera configuración (`MetodoCalculoAplicado`
   escrito), tanto en el servicio como en la barrera de guardado (dos pruebas).

## 3. Qué falta (no es 4.2)

4.3 cobranzas (pagos parciales, adelanto, caja, recibos, idempotencia), 4.4 mora/punitorios (necesita C-07)/reportes restantes, 4.5 permiso
`creditos.otorgardolarizado`, habilitación y documentos (necesita C-12). La compuerta no abre hasta que todos los lectores estén adaptados.

## 4. Pruebas

`OtorgamientoDolaresTests` (servicios reales sobre SQLite), `CreditoControllerConfigurarVentaTests` (autorización del servidor y cotización cambiada),
`CreditosDolaresCompuertaTests` (modalidad), `CreditoSimulacionVentaServiceTests` (`cotizacionId`), `ConfigurarVentaDolaresUiContractTests`
(accesibilidad e interfaz). **Limitación honesta:** como la compuerta está cerrada, la interfaz no se pudo renderizar en el navegador sin desactivar las
protecciones; se validó por contrato de marcado/JS y por las pruebas de servicio, no visualmente.
