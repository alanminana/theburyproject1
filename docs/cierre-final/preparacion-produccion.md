# Preparación para producción (D1 a D7)

**Solo planificación.** Nada de esto se ejecutó: no hubo despliegue, migración real, cambio de infraestructura, acceso a producción, activación del dólar ni cambio de cálculos fiscales o textos contractuales. Cada paso que toca el servidor o la base real requiere una autorización específica del propietario.

Estado de partida (verificado el 2026-12-12 en solo lectura): la instalación `theburyproject-prov` corre la imagen de `1ba62e7a` (#374) con 145 migraciones y .NET 10.0.13, sin datos comerciales. `main` tiene 164 migraciones y .NET 10.0.16.

## D1. Decisiones fiscales

Fuente única: [iva-decisiones-contador.md](../iva-decisiones-contador.md). El ERP aplica criterios provisionales y conservadores; ninguno está validado por un contador.

| Tema | Estado | Qué hace el ERP hoy | Quién decide |
|---|---|---|---|
| Decisiones comerciales (§1: recargos, descuentos, cuotas) | Confirmadas por el propietario | Implementadas | — |
| Respuestas C1–C15 (2026-11-19), Fiscal V2 | Respondidas | `CriterioFiscalV2` vigente desde la fecha de instalación | — |
| 2.1 Intereses del crédito personal: factura e IVA | Pendiente | Criterio provisional | Contador |
| 2.2 Costo con IVA y ganancia | Pendiente | Criterio provisional | Contador |
| 2.3 Recargos por tarjeta y transferencia | Pendiente | Se cobran según configuración | Contador |
| 2.4 3 % cobrado en cuotas | Pendiente | Desglosado en el recibo | Contador |
| 2.5 IVA de devoluciones y notas de crédito | Pendiente (criterio interno del 2026-11-25, informativo) | El reporte netea de forma informativa | Contador |
| 2.6 IVA de envíos y armados | Pendiente | Criterio provisional | Contador |
| 2.7 Descuento en efectivo y base imponible | Pendiente de validación | Criterio provisional | Contador |
| 2.8 Redondeos y devoluciones | Pendiente de validación | Criterio provisional | Contador |

Antes de operar: llevar §3 y §5-a de ese documento a la reunión con el contador. Cada respuesta que cambie un cálculo es un cambio de código aparte, con pruebas y autorización; no se activan criterios nuevos por configuración.

## D2. Consultas legales

| Tema | Estado | Fuente |
|---|---|---|
| Cláusula de mora y punitorios en el contrato | Implementada; validación legal pendiente | `docs/aceptacion-final-20261123.md` §1 |
| Textos de contrato y pagaré (plantillas I-12, I-14) | Editables por plantilla (Configuración → Documentos); no se cambian sin aprobación | PR #407 |
| Viabilidad legal del crédito en dólares (C-00) | Abierta: bloquea el dólar | [dolarizacion/decisiones-pendientes.md](../dolarizacion/decisiones-pendientes.md) |
| Contrato y pagaré en dólares (C-12, textos) | Abierta | Ídem |
| Diferencia de cambio y tratamiento fiscal (C-13, VP-06) | Abierta | Ídem |
| Preguntas al abogado L1 a L8 | Abiertas | Cuestionario depurado del 2026-12-14 (evidencia de QA, fuera del repositorio) |
| Licencia de AutoMapper (RPL-1.5 o Community) | Community elegida; falta registrar la clave | [aceptacion-propietario.md](aceptacion-propietario.md) C6 |

## D3. Servidor, SQL Server, firewall y monitoreo

| Componente | Estado | Documentación | Pendiente |
|---|---|---|---|
| Equipo | Notebook de laboratorio (la VM `tbp` quedó fuera del plan el 2026-11-24). Servidor definitivo diferido (P-04) | [operacion-servidor-ubuntu.md](../operacion-servidor-ubuntu.md), [instalacion-servidor.md](../instalacion-servidor.md) | Decidir el equipo definitivo; alimentación estable (hubo cortes y batería baja el 2026-12-12) |
| Sistema y contenedores | Ubuntu + Docker Compose; imagen de `1ba62e7a` | [docker-produccion.md](../docker-produccion.md) | Actualizar a la versión aceptada (D5); runtime 10.0.16 ([redespliegue-net-10016.md](../redespliegue-net-10016.md)) |
| SQL Server | Contenedor con credenciales separadas para app y migraciones | [despliegue-produccion.md](../despliegue-produccion.md) | — |
| Firewall | Cierre por defecto y vigilancia con Docker (#382, #383 fusionadas) | [actualizacion-notebook-firewall.md](../actualizacion-notebook-firewall.md) | Verificar en el equipo definitivo |
| Acceso remoto | Tailscale | [p05-tailscale-acceso-remoto.md](../p05-tailscale-acceso-remoto.md) | Confirmar la política real |
| Monitoreo y alertas | Implementado (P-08) | [monitoreo-alertas.md](../monitoreo-alertas.md) | Seguimientos diferidos de P-08 |

## D4. Respaldo, recuperación y reversión

Fuente: [backup-restore.md](../backup-restore.md) y [deploy-rollback.md](../deploy-rollback.md).

| Paso | Cuándo | Verificación |
|---|---|---|
| Respaldo completo (SQL + archivos, `all`) | Antes de cada despliegue y de cada migración | `.sha256` y manifiesto del par |
| Copia fuera del equipo | Diaria (PC administradora, #379) | Último archivo con fecha del día |
| Prueba de restauración | Antes del despliegue, en una carpeta aparte | `restore-test.sh` en verde |
| Reversión de imagen | Si la app falla y la migración es aditiva | `rollback.sh` (§16); si la migración no es reversible, restaurar el respaldo (requiere autorización) |
| Diagnóstico de documentos y unidades | Después de restaurar | `docs/documentos-cliente-diagnostico.md` y `scripts/sql/diagnostico-unidades-serie.sql`, solo lectura |

## D5. Migraciones pendientes

Respecto de la instalación actual (145 aplicadas) faltan **19**, todas del módulo de moneda y dolarización. La dolarización sigue desactivada: estas migraciones crean estructura y no la activan.

```
20261128180309_Moneda_CotizacionesDolar
20261128210433_Moneda_ReferenciasUsd
20261129003348_Moneda_RecuperacionConversiones
20261129015937_Moneda_TrazabilidadOperaciones
20261202144545_Credito_Dolarizacion_Fase4_Modelo
20261203002237_Credito_Dolarizacion_Fase45_Habilitacion
20261203131743_Credito_Dolarizacion_Fase47_Complementos
20261203183231_Moneda_Fase48_Visualizacion
20261203184710_Moneda_Fase48_CajaDolares
20261203191131_Moneda_Fase48_RecepcionDolares
20261203203528_Moneda_Fase48_CobroPendienteYVuelto
20261204162705_Moneda_Fase48_TrasladosDolares
20261205070544_Moneda_Fase49_ConfirmacionIdempotente
20261205072327_Moneda_Fase49_VentaComercialUsd
20261205154502_Moneda_Fase49_FinanciacionUsd
20261205160114_Moneda_Fase49_PresupuestoUsd
20261205171959_Moneda_Fase49_PactoUsdSinNulos
20261205212802_Moneda_Fase49_AutorizacionCreditoDolares
20261209164330_Moneda_A10_AutorizacionInstalacionDolares
```

El cierre integral final no agrega migraciones. Los permisos documentales nuevos (A6) se cargan en una base existente con `scripts/sql/def01-permisos-documentales.sql` (ensayo con `DryRun = 1` primero; requiere autorización).

Ensayo ya documentado: 145 → 164 sobre copia restaurada, `migrate` con salida 0 y repetido sin pendientes ([dolarizacion/activacion-comercial-a10.md](../dolarizacion/activacion-comercial-a10.md)). Antes de producción: repetirlo sobre una copia del respaldo más reciente, con la imagen exacta a desplegar, y conservar el informe. Reversión: clasificar cada migración según [deploy-rollback.md](../deploy-rollback.md) §14 antes de desplegar; si alguna no admite volver a la imagen anterior, la reversión es restaurar el respaldo previo (requiere autorización).

## D6. Despliegue y piloto

Checklist (en orden; cada línea con su autorización):

1. Versión aceptada: commit de `main` con los seis workflows en verde y la aceptación C1–C6 registrada.
2. Respaldo completo y prueba de restauración (D4).
3. Ensayo de migraciones sobre copia (D5).
4. **Cuentas con doble factor.** El propietario decidió no usar 2FA por ahora: la función se conserva y no se modifica ninguna cuenta automáticamente. Una cuenta con 2FA activo hoy no puede ingresar («Usuario o contraseña incorrectos»). Antes de desplegar, correr en la base real la consulta de solo lectura `scripts/sql/consulta-cuentas-2fa.sql`. Cero filas: nada que hacer. Con filas: el propietario decide cuenta por cuenta.
5. Clave de AutoMapper cargada en el `.env` (C6).
6. Preflight y despliegue con `scripts/deploy/deploy.sh` ([deploy-rollback.md](../deploy-rollback.md)).
7. Permisos documentales: ensayo y aplicación de `def01-permisos-documentales.sql` (A6).
8. Verificación posterior: login, Dashboard, una venta de prueba anulada, documentos, respaldo nocturno.
9. Piloto de 30 días: [piloto-30-dias-preparacion.md](../piloto-30-dias-preparacion.md).

## D7. Bloqueos de la dolarización

La activación requiere una autorización independiente. Fuente: [dolarizacion/decisiones-pendientes.md](../dolarizacion/decisiones-pendientes.md) y [activacion-comercial-pendientes-tecnicos.md](../dolarizacion/activacion-comercial-pendientes-tecnicos.md).

| Bloqueo | Tipo | Estado |
|---|---|---|
| C-00 viabilidad legal | Legal | Abierto |
| C-12 contrato y pagaré en dólares | Legal y código | Abierto: hoy un crédito en dólares se confirmaría sin ellos; una prueba impide habilitarlo así |
| C-13 y VP-06 diferencia de cambio | Fiscal | Abierto |
| VP-05 | Comercial | Abierto |
| Pagos mixtos (decisión 4) | Código | Falta programar (un solo medio por venta) |
| Devolución en la moneda pagada (decisión 5) | Código, después del contador | Falta programar; `DevolucionService` rechaza devolver ventas en dólares |
| Devolución con crédito en dólares sin saldar (P8) | Código | Arreglo probado y sin aplicar; no ocurre mientras esos créditos estén cerrados |
| Compuerta «solo laboratorio» | Código | Activa: fuera del laboratorio se rechaza |
| Sincronización de precios con Mercado Libre | Código | Bloqueada |

## Fuera del alcance del cierre (solo se listan)

| Punto | Qué es | Estado |
|---|---|---|
| P8 | Devolver una venta con crédito en dólares sin saldar | Ver D7; arreglo probado sin aplicar |
| P11 | Una orden de compra con factura o cheque puede cambiar de proveedor | Arreglo probado para cheques; para facturas falta. Pregunta comercial abierta |
| P13 bis | Stock que vuelve dos veces (Mercado Libre y Devoluciones) | Contestada; la cancelación está corregida |
| T2-06 | Actualizaciones de dependencias (`jquery-validation`, paquetes, acciones de GitHub) | Requieren autorización |
| T2-07 | Deriva física del esquema (índices y claves en la base que el modelo no tiene) | Riesgo bajo; afecta a migraciones futuras |
