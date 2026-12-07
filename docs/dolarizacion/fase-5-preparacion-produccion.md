# Fase 5: preparación de producción (controles previos)

Alcance: lista de controles que deben cumplirse **antes** de pasar la dolarización (fases 1 a 4.9) a la instalación real. Este documento no ejecuta nada: no cancela lotes, no cambia permisos ni migra bases reales. Resultados del ensayo en `fase-5-integracion-ensayo.md`.

## 1. Lotes de precios pendientes que pueden impedir la activación

- La activación de la dolarización se bloquea si hay lotes de cambio de precios sin resolver (en el clon de la línea base había 12).
- Control: listar en `/CambiosPrecios` los lotes en estado pendiente de la instalación real, con su autor y antigüedad.
- Decisión del propietario, lote por lote: aplicar, cancelar con motivo o conservar y postergar la activación. **No cancelar lotes en masa ni como paso del despliegue.**
- Cancelar un lote queda auditado (acción "Cancelar el lote" con motivo).

## 2. Permisos personalizados existentes

- El circuito definitivo: `ventas.confirm` es el único permiso que confirma; `Venta/Confirmar` exige confirmar **y** crear; la conversión del cotizador exige `ventas.confirm`; `ventas.discount` es independiente.
- En la línea base hay roles con permisos personalizados (por ejemplo Vendedor con `ventas.update` y `ventas.invoice`; Cajero sin confirmar/facturar). Antes de aplicar nada: ejecutar `scripts/ops/permisos-circuito-venta.ps1 -Modo Preflight` sobre la base real; solo lee y lista qué cambiaría.
- Respeta las bajas manuales; no reactiva lo que un administrador desactivó a propósito.

## 3. Procedimiento B-1 (migraciones de F4 sobre una base con datos)

1. Verificar que la instalación apunta a la base correcta y que no es una base de laboratorio.
2. Respaldo completo previo (sección 4) y restauración verificada en un catálogo aparte.
3. Autorizar explícitamente la migración de F4 con `Database:AllowDolarizacionFase4=true` solo durante esa ventana; `AllowMigrations` o `--migrate` por sí solos **no** levantan el bloqueo (es intencional).
4. Aplicar las 18 migraciones (todas aditivas; en `Up` solo reemplazan CHECK/índices propios) y verificar el historial de migraciones.
5. Retirar la autorización explícita y volver a arrancar con la configuración normal.
6. El guard (`MigracionesGuard`, `GuardDdlFase4Interceptor`) no se modifica.

## 4. Respaldo y restauración

- Respaldo completo (`.bak`) de la base antes de migrar y otro después; guardarlos fuera del disco del sistema (en el ensayo: unidad D:).
- Restauración probada en un catálogo con otro nombre: contar filas de tablas clave y arrancar la aplicación contra la copia.
- Si la verificación falla: restaurar el respaldo previo; no hay reversión por `Down` ensayada sobre datos con USD.
- Confirmar espacio libre en disco antes de migrar (la migración y el respaldo duplican temporalmente el tamaño).

## 5. Actualización y rollback de permisos

- Modos del script: `Preflight`, `Respaldo`, `Aplicar`, `Verificar`, `Rollback`.
- `Aplicar` exige el token `PERM49-AAAAMMDD` del día y, sobre `TheBuryProjectDb`, `-ConfirmarBaseReal`; es idempotente.
- Todo cambio queda marcado en la base (`UpdatedBy`/`CreatedBy` = `permisos-circuito-4.9`). El `Rollback` se basa en esas marcas y no en el archivo de diario, y devuelve exactamente lo cambiado.
- Orden: `Preflight` → `Respaldo` → `Aplicar` → `Verificar`; si algo no cierra, `Rollback`.

## 6. Plantillas de contrato y datos del vendedor

- Con un punitorio mayor que 0 %, las plantillas que usan el interés diario antiguo (`{{INTERES_MORA}}`, `{{contrato.interesMoraDiario}}`) **bloquean** la generación del contrato ARS. Hay que usar `{{INTERES_MORA_TEXTO}}` / `{{contrato.interesMoraTexto}}`. El texto legal definitivo lo decide el propietario.
- El DNI del vendedor de la plantilla debe guardarse sin puntos (7 u 8 dígitos): con puntos el formulario no deja guardar.
- Los contratos y pagarés de créditos en dólares siguen sin emitirse (C-12 pendiente): la operación del laboratorio se confirma sin contrato.

## 7. Diferencias entre el entorno ensayado y la instalación real

| Aspecto | Ensayo | Instalación real |
|---|---|---|
| Base | LocalDB, catálogo `TheBuryDolar_f5`, datos sintéticos | SQL Server (Express 2022, límite 10 GB por base) con datos reales |
| Marca de laboratorio | `LaboratorioGuard` habilita la base y rotula "Laboratorio de la fase 4" | No es laboratorio: rige B-1 completo |
| Créditos en dólares | Habilitados en laboratorio | Deshabilitados hasta decisión; C-12 sin contrato |
| Cotización | Carga manual de prueba | Fuente y política definidas por el propietario |
| Compilación | Debug, laboratorio en la misma máquina | Release, equipo destino |
| Clientes | Un cliente sintético sin CUIL (por eso exige autorización) | Clientes reales con BCRA/Veraz |
| Plantillas de contrato | Editadas en el laboratorio | Revisar el texto legal antes de generar |
| Rendimiento | Medido en Debug (ver 6b del ensayo) | Repetir `QA_DOLAR_PERF=1` en Release en destino |

## 8. Pendientes que no son técnicos

Criterios fiscales y contables sin definir y que no se asumieron: VP-06 (diferencia de cambio), VP-07 (devoluciones USD, bloqueadas), factura *quote*, pagos mixtos, mención fiscal, C-00, C-12, C-13.

## 9. Continuación

El procedimiento ordenado de integración, despliegue, B-1, respaldo/rollback y las autorizaciones necesarias está en `fase-6-procedimiento-produccion.md`; el preflight de solo lectura, en `scripts/sql/dolarizacion-f6-preflight.sql`.
