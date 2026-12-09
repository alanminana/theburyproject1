# Fase 4.5 — Documentos de prueba, permisos y habilitación de los créditos en dólares (solo laboratorio)

Estado: implementado y probado en la rama `task/dolarizacion-fase4-20261202`. Con esta etapa el inventario ejecutable `LectoresDeDeudaEnDolares` queda **sin
lectores pendientes** (una prueba de arquitectura lo exige). Eso **no** habilita nada fuera del laboratorio: la compuerta sigue cableada por código a
Development + LocalDB + base `TheBuryDolar_f4`.

Siguen pendientes, sin inventar nada: C-00 (legal), C-07 (tasa de punitorios), C-12 (cláusulas de contratos, pagarés y recibos), C-13 (diferencia de cambio).

## 1. Documentos (C-12)

- **No se emite ningún documento definitivo** de un crédito en dólares (contrato, pagaré, recibo):
  - `DocumentoContextoBuilder.ConstruirAsync` lo rechaza con `DocumentoErrores.CreditoEnDolares` (antes, el filtro `SoloPesosFijos` hacía que el crédito «desapareciera»
    y el documento saliera como si fuera una venta sin crédito).
  - `DocumentoService` registra el evento como documento **no emitido y nunca obligatorio**: no revierte el cobro ni el otorgamiento.
  - `ContratoVentaCreditoService` rechaza con `MotivoContratoDolares` (y no con un engañoso «la venta no tiene crédito»).
- **Soporte técnico** (estructura seleccionada en C-12): `DocumentoContextoBuilder.ConstruirPruebaDolaresAsync` arma el contexto con capital y plan en dólares
  (`credito.capitalUsd`, colección `cuotasUsd`), anticipo en pesos (`credito.entregaInicial`), cotización de origen y su fecha, equivalente **informativo** en pesos a la
  cotización de origen (con la leyenda «no es una deuda en pesos») y, por cada cobro (colección `cobrosDolares`), los pesos efectivamente cobrados, los dólares
  cancelados y la cotización de ese cobro. Los importes en pesos congelados del crédito se vacían para que ninguna plantilla los lea como deuda.
- **Vistas previas de prueba, solo en el laboratorio** e identificadas como tales (`documento.esPrueba`, leyenda «DOCUMENTO DE PRUEBA — LABORATORIO — SIN VALIDEZ LEGAL
  NI FISCAL»):
  - `/Credito/DocumentoPruebaDolares/{id}`: datos que llevaría el contrato, sin cláusulas, sin numerar ni guardar. Fuera del laboratorio responde 404.
  - Configuración → Documentos → vista previa con una operación real: si es de un crédito en dólares, en el laboratorio se muestra como documento de prueba
    (nunca «generable»); fuera de él se rechaza con el motivo C-12 y no se muestra ningún dato.

## 2. Permisos y habilitación (C-15)

| Control | Quién lo cambia | Qué controla |
|---|---|---|
| Permiso `creditos.otorgardolarizado` («Créditos → Otorgar en dólares») | Seguridad → Roles (asignar / revocar) | Otorgar créditos nuevos en dólares. Por defecto solo SuperAdmin (excluido de los grants en bloque de Administrador y Gerente). |
| Habilitación global (`ConfiguracionMoneda.CreditosEnDolaresHabilitados`) | Solo SuperAdmin, con motivo, auditado | Otorgar créditos nuevos. Nace desactivada. |
| Habilitación por plan (`ConfiguracionCreditoPersonalCuota.PermiteDolares`) | Solo SuperAdmin, con motivo, auditado | Con qué cantidad de cuotas se puede otorgar. Nace desactivada en todos los planes. |

- Pantalla: Configuración → **Créditos en dólares** (`/Configuracion/CreditosDolares`). Ver exige `creditos.configure`; cambiar, el rol SuperAdmin (en el controlador y
  en el servicio). Muestra el estado real de la compuerta y los últimos cambios auditados.
- Se verifica en el servidor (nunca un valor del formulario) en: configurar el crédito (`CreditoService`), confirmar el otorgamiento (`VentaService`), el asistente y la
  simulación (`CreditoController`) y la oferta (`OfertaCreditoDolaresService`).
- **Otorgar ≠ cobrar.** La habilitación (global y por plan) y el permiso de otorgar solo controlan créditos **nuevos**. Cobrar un crédito ya otorgado exige el permiso de cobro
  de siempre y la compuerta de laboratorio; deshabilitar no lo impide (probado en SQLite y en SQL Server). Desactivar la dolarización del catálogo tampoco lo altera.
- Migración `Credito_Dolarizacion_Fase45_Habilitacion` (solo la columna `PermiteDolares`): protegida por `GuardDdlFase4Interceptor` como la de 4.1. Aplicada **solo** a
  `TheBuryDolar_f4`.

## 3. Revisión de Codex (corregida, cada punto con su prueba)

1. **Traslado de la habilitación al cambiar la cantidad de cuotas** (alto): un administrador podía editar un plan habilitado por un SuperAdmin y cambiarle la cantidad de cuotas
   conservando `PermiteDolares`. Ahora, si cambia la cantidad, la habilitación se quita y hay que volver a pedirla (auditada).
2. **Selector de la vista previa documental fuera del laboratorio** (medio): listaba operaciones de créditos en dólares con sus datos. Ahora fuera del laboratorio no se listan.
3. **Simulación con un plan sin dólares** (medio): ofrecía condiciones que después no se podían contratar. Ahora la simulación exige el permiso y el plan habilitado.

## 4. Correcciones pedidas

- **Cotizaciones identificadas** (`ReferenciaCotizacion`): todo equivalente en pesos dice si sale de la cotización **vigente** (actual), de la última **vencida** (no actual,
  con la fecha del dato) o de la de **origen** del crédito (histórica, cuando nunca hubo cotización). Detalle del crédito, cuotas vencidas, panel por cliente, ficha de mora,
  dashboard y reporte de morosidad. Ninguna cotización histórica se presenta como equivalente actual. En la bandeja y el tablero de mora, el equivalente se aclara como
  «calculado en el último proceso de mora».
- **Dashboard:** los importes en dólares de 4.4 ahora se ven: sección «Créditos en dólares» (saldo, vencido, efectividad del mes en dólares, cobranza mensual con los pesos
  efectivamente cobrados, créditos por estado), nota en el KPI de monto vencido y saldo en US$ en las listas de cuotas.
- **Reportes y exportaciones:** el reporte de morosidad muestra la parte en dólares (tarjeta y columna) y su Excel y PDF la exportan con la etiqueta de la cotización.
- Inventario: la nota de `VentaService` refleja C-11 revisada (un crédito otorgado sin cobros se cancela; con cobros, anticipo o devoluciones se rechaza).

## 5. Laboratorio para la validación integral 4.6

Ver [fase-4-laboratorio.md](fase-4-laboratorio.md). Estado al cerrar 4.5: `TheBuryDolar_f4` con datos sintéticos, migración 4.5 aplicada, permiso sembrado (solo SuperAdmin),
compuerta **real** reconocida como laboratorio y cerrada solo porque falta la habilitación de un SuperAdmin («Un SuperAdmin todavía no habilitó los créditos en dólares»).
Condiciones para empezar 4.6 en §5 del procedimiento.

## 6. Pruebas

- SQLite: `OtorgamientoDolaresTests.Habilitacion` (permiso, plan, global, continuidad de cobros, auditoría, documentos, vista previa, contrato, etiquetas),
  `CreditoControllerDocumentoPruebaDolaresTests`, `ListadosDolaresUiContractTests`, `CreditosDolaresCompuertaTests`, pruebas de arquitectura (sin pendientes; fuera del
  laboratorio la compuerta no abre aun sin pendientes).
- SQL Server real: `Etapa45_DeshabilitarElOtorgamiento_NoImpideCobrar_YElPlanSinDolaresRechazaOtorgar` y el resto de `CobranzaDolaresSqlServerTests` con la habilitación real.
