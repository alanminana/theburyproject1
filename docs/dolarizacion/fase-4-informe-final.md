# Fase 4 — Informe final: créditos referenciados en dólares

Fecha de cierre técnico: 2026-12-02. Rama `task/dolarizacion-fase4-20261202` (apilada sobre la fase 3, sin PR, sin fusionar).

**Resultado:** la funcionalidad está construida y validada de punta a punta **solo en el laboratorio** (`TheBuryDolar_f4`, datos sintéticos, compuerta real).
Fuera del laboratorio sigue cerrada por código. **El cierre técnico no autoriza el uso comercial.**

## 1. Qué hace

- **Otorgamiento** (4.2): un crédito puede expresarse en dólares. El saldo a financiar en pesos se convierte una sola vez al dólar oficial comprador vigente que el cliente
  acepta expresamente; el plan de cuotas queda en dólares (Σ cuotas = capital, al centavo); el anticipo se cobra en pesos y no se convierte.
- **Cobranza** (4.3): cada cobro se hace en pesos a la cotización del día; se acreditan dólares al centavo y no se cobra lo que no se aplica. Cobro total, parcial y
  adelanto de la última cuota. Cotización vencida solo con autorización de un SuperAdmin y motivo; sin cotización, no se cobra. Idempotencia por operación.
  Caja siempre en pesos, con los dólares en la descripción.
- **Lectores** (4.4/4.5): mora, aptitud, scoring, cupo, clientes, dashboard, reportes y exportaciones entienden la deuda en dólares sin mezclarla con la de pesos.
  Todo equivalente en pesos dice de qué cotización sale (vigente, vencida u origen). Inventario de lectores: **0 pendientes**.
- **Habilitación** (4.5, C-15): permiso `creditos.otorgardolarizado`, habilitación global y por plan, solo SuperAdmin y auditadas. Otorgar ≠ cobrar: deshabilitar nunca
  impide cobrar lo ya otorgado.
- **Documentos** (4.5/4.6, C-12): no se emite ningún contrato, pagaré ni recibo legal de un crédito en dólares; hay vista previa y comprobante **de prueba** solo en
  el laboratorio. En el laboratorio el crédito se confirma sin contrato con la compuerta real abierta.

## 2. Validación integral (4.6)

Detalle y matriz de aceptación: [fase-4-6-validacion-integral.md](fase-4-6-validacion-integral.md). Capturas: `capturas-4-6/`.

- 19 circuitos funcionales en navegador (contado, pesos, dólares, simulación y aceptación, anticipo, cuotas, cobro parcial, cambio de cotización, saldo, adelanto,
  finalización, conciliación de caja, mora, aptitud, cupo, dashboard, reportes, documentos de prueba, cancelaciones permitidas y rechazadas): **aprobados**, con
  importes verificados contra la base y los movimientos de caja (cierre de caja **exacto**).
- 11 casos de seguridad: **aprobados**, salvo «cotización inexistente», que no puede reproducirse en el laboratorio sin borrar historial (cubierto por prueba en SQL Server).
- Revisión visual a 1440, 1366 y 390 px de 13 pantallas: sin desbordes del documento.
- 9 defectos encontrados y corregidos (2 altos: el otorgamiento no podía confirmarse en el navegador por C-12, y números de crédito repetidos; 2 medios de la revisión
  de Codex: posible deadlock cobro/cierre de caja y cobros viejos omitidos en el dashboard; el resto de presentación).

## 3. Pruebas automatizadas sobre el código final

| Conjunto | Aprobadas | Fallidas | Omitidas |
|---|---|---|---|
| Suite completa (sin gate SQL Server) | 9.833 | 0 | 281 (requieren SQL Server) |
| Gate SQL Server (`QA_RELEASE_TURNO=1`, LocalDB, todas las clases `*SqlServer*`) | 238 | 1 (esperada, preexistente) | 31 |

### 3.1 Gate SQL Server

Corrida completa (16 min) y luego dos clases por separado:

- `CancelarVsPagoLockModelSqlServerTests` falló entera en la primera corrida por infraestructura: abre la base `qa_fin_conc_f4` directamente y no existía en este
  LocalDB. Creada vacía, pasan 6 de 7. La que falla, `I4_GuardiaPasaYElPagoConfirmaAntesDeLaCargaDeCuotas…`, está documentada en el propio código como
  **«FAIL esperado — TOCTOU»** (modela el orden de bloqueos sin mitigación) y falla igual en la base de la fase 3 (`cb53d883`).
- `CancelarVsPagoServiciosRealesSqlServerTests`: 3 pruebas fallaban desde la fase 4 (también en `542f1243`) porque su punto de intercepción buscaba un SQL de texto
  exacto y la fase 4 agregó columnas a `Credito` que cambiaron el orden de la proyección. Se ajustó el disparador (sin tocar código de producción): **9 de 9**, y el
  invariante «ninguna venta cancelada con un pago aplicado» se cumple.
- Familia de dólares (`CreditosDolaresSqlServerTests`, `CobranzaDolaresSqlServerTests`): sin fallas.

## 4. Revisión independiente (Codex)

Revisión final sobre toda la fase (`cb53d883..HEAD` + cambios de 4.6), limitada a integridad monetaria, concurrencia, idempotencia, permisos, caja, aislamiento y
regresiones en pesos: 2 hallazgos medios, confirmados y corregidos (ver la validación §3). Una segunda revisión adversarial del diff de 4.6: sin hallazgos materiales.
Codex hace revisión estática; no ejecuta pruebas.

## 5. Lo que falta para usarlo fuera del laboratorio (no técnico)

| Decisión | Responsable | Efecto mientras siga pendiente |
|---|---|---|
| C-00 viabilidad legal | Asesor legal | Compuerta cerrada fuera del laboratorio |
| C-07 tasa de punitorios en dólares | Asesor / contador | Sin punitorio en créditos en dólares (soporte técnico listo, `TasaAprobada = false`) |
| C-12 cláusulas de contrato, pagaré y recibo | Asesor legal | Sin documentos legales; solo vistas de prueba en el laboratorio |
| C-13 diferencia de cambio | Contador | Sin tratamiento fiscal ni asientos; solo se registran los datos |

Pasos técnicos que quedarían después de esas decisiones (no realizados): cargar las plantillas legales, abrir la compuerta para la instalación real con su
procedimiento, aplicar la migración a la base real con autorización del propietario y respaldo, y repetir la validación en un clon de la base real.

## 6. Restricciones respetadas

No se fusionó ni se abrió PR, no se migró ninguna base real, no se desplegó, no se tocaron Proveedores, infraestructura ni #383. No se inventaron tasas, cláusulas ni
criterios fiscales.
