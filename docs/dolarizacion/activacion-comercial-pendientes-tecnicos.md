# Activación comercial de la dolarización: pendientes técnicos

> **Actualización A10 (2026-12-09):** T1 a T7 están implementados en la rama `task/dolarizacion-a10-activacion-20261209` y **desactivados por defecto**. Qué se hizo, cómo se autoriza y qué decisiones siguen abiertas: [activacion-comercial-a10.md](activacion-comercial-a10.md). La tabla de §1 describe el estado **anterior** a A10 y se conserva como referencia.

**No es parte del despliegue y nada de esto está autorizado (A10).** Lista el trabajo técnico que hizo falta para poder activar con las aprobaciones. No define criterios fiscales ni legales.

## 1. Qué la bloquea hoy en el código

| Pieza | Efecto | Archivo |
|---|---|---|
| `CompuertaSoloLaboratorio` | No se puede activar ni revaluar precios fuera de Development + LocalDB de laboratorio | `Services/Moneda/CompuertaDolarizacion.cs` |
| `CompuertaCreditosDolarizados.EsLaboratorioFase4` | No se otorga ni cobra ningún crédito en dólares | `Services/Moneda/CompuertaCreditosDolarizados.cs` |
| `ILaboratorioDolares` | Oculta o bloquea superficies en configuración de crédito, contratos, crédito, diferencias de cambio, documentos y habilitación | mismo archivo; lo consumen 5 controllers/servicios |
| `CreditosDolaresSaveGuard` | Rechaza guardar dólares sin autorización de la compuerta. **Se mantiene** | `Data/CreditosDolaresSaveGuard.cs` |

Ninguna configuración, variable ni permiso las abre: hace falta una PR de código.

## 2. Trabajo de la PR de activación

| # | Tarea | Depende de |
|---|---|---|
| T1 | Definir cómo se autoriza una instalación de producción (propuesta: autorización explícita por instalación, cerrada por defecto, auditada; nunca solo `Environment`) | Propietario |
| T2 | Reemplazar las dos compuertas y `ILaboratorioDolares` por esa regla, en un solo lugar | T1 |
| T3 | Actualizar las pruebas que hoy exigen que esté cerrado (`CreditosDolarizadosArquitecturaTests`, `CreditosDolaresCompuertaTests`, `DolarizacionTests`, `LaboratorioGuardTests`) | T2 |
| T4 | Actualizar el mensaje de `CompuertaSoloLaboratorio`, que aún habla de una integración pendiente | T2 |
| T5 | Guarda en `rollback.sh`: rechazar la vuelta a una imagen que no entiende dólares si la base ya los tiene. Hoy **nada lo impide** | T2 |
| T6 | Revisión de seguridad y de dinero (nivel N2), suite completa, pruebas SQL de dolarización | T2–T5 |
| T7 | Abrir solo lo aprobado: lo que siga sin criterio (§4) se queda bloqueado | Aprobaciones |

## 3. Preparación operativa (sin código)

| # | Tarea | Cómo se verifica |
|---|---|---|
| O1 | Salida HTTPS desde el contenedor `app` a `dolarapi.com` y `api.bluelytics.com.ar` (solo si se usa actualización automática; viene desactivada) | Consulta manual desde la pantalla de cotización en la notebook |
| O2 | Fuente, vigencia (hoy 96 h), variación máxima (15 %) y vuelto máximo (US$ 100): confirmar los valores por defecto | Configuración de moneda |
| O3 | Resolver cada lote de precios Simulado/Aprobado (A8) | Preflight SQL, control C4 |
| O4 | Texto legal de plantillas y DNI del vendedor sin puntos (A9) | Preflight SQL, control C6 |
| O5 | Sincronización automática de precios de Mercado Libre desactivada | Preflight SQL, control C4 |
| O6 | Permisos `moneda.*` y `creditos.otorgardolarizado`: quién los tiene | Seguridad → Roles |
| O7 | Medir la activación en la notebook con el catálogo real; hacerla sin ventas en curso | `DolarizacionRendimientoSqlServerTests` |
| O8 | Respaldo completo y restauración probada inmediatamente antes | `backup.sh all`, `restore-test.sh` |

## 4. Decisiones que no son técnicas (siguen abiertas)

C-00 viabilidad legal; C-12 contratos y pagarés en dólares; C-13 y VP-06 diferencia de cambio y tratamiento fiscal; VP-07 devoluciones y notas de crédito (bloqueadas en `DevolucionService`); factura *quote* y mención fiscal; pagos mixtos, cuenta corriente y cheques en USD; cancelación anticipada, acuerdos y refinanciaciones en USD. Detalle en el procedimiento §11 y en `decisiones-pendientes.md`.
