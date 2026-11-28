# Fase 2 — dolarización de precios y costos

Fecha: 2026-11-28 · Rama: `task/dolarizacion-fase2-20261128` (apilada sobre la fase 1) · Migración:
`Moneda_ReferenciasUsd` (solo agrega columnas y dos tablas).

**La activación y la revaluación solo funcionan en el laboratorio.** `CompuertaSoloLaboratorio` exige Development y la
base `TheBuryDolar_dev` en LocalDB. Está en el código: ningún permiso ni configuración lo habilita en otra
instalación. Se quita en la fase 3. La reversión no pasa por la compuerta.

## Modelo

- Referencias `decimal(19,8)` en producto (venta, costo y sus tres componentes), precio de lista y envío/armado.
- `USD = redondear(ARS / cotización, 8)` · `ARS = redondear(USD × cotización, 2)`. Los pesos se calculan siempre
  desde el USD: no hay acumulación.
- La configuración guarda la **cotización aplicada** (distinta de la consultada) y el **período monetario**, que
  aumenta en cada activación y reversión.
- `ConversionesMonetarias` + `ConversionesMonetariasItems`: auditoría de cada operación con antes y después.

En modo pesos las referencias son nulas y ningún cálculo cambia.

## Escritura de precios

Toda escritura con EF pasa por `Data/ProyeccionPrecios.cs` al guardar:

| Qué cambia | Resultado |
|---|---|
| la referencia en USD | los pesos se derivan de ella |
| solo los pesos (pantallas actuales) | se deriva el USD, **si** el formulario declara la cotización aplicada |
| ninguno | la referencia se conserva |
| los dos y no coinciden | se rechaza |

La declaración la agrega `token-monetario.js` a cada envío de formulario en modo dolarizado. Sin ella, o con una
anterior, no se guarda: un formulario abierto antes de una revaluación o de una reversión no se convierte en un precio
nuevo en silencio.

Las operaciones que leen, calculan y escriben toman el bloqueo compartido `moneda:precios` **antes de leer**; las
conversiones, el exclusivo. Una prueba de arquitectura prohíbe `ExecuteUpdate` y SQL directo sobre columnas de precio.

## Conversiones

Una transacción con bloqueo exclusivo: vista previa con huella → confirmación (motivo, casilla, clave de operación
única) → recálculo bajo el bloqueo → aplicación → relectura y verificación → commit. Si algo falla no queda nada.

Alcance: productos no eliminados, precios de lista vigentes, envío y armado. No toca el historial de listas cerrado,
ventas, deudas, caja ni comprobantes.

| Bloquea | Activar | Aplicar cotización | Revertir |
|---|---|---|---|
| Fuera del laboratorio | sí | sí | no |
| Sin cotización válida | sí | sí | sí |
| Cotización desactualizada | sí | pide aceptación (la automática no corre) | pide aceptación |
| Lotes simulados o aprobados; vigencias futuras o vencidas marcadas como vigentes | sí | no | sí |
| Mercado Libre con precio automático | sí | sí | sí |
| Algún importe cambiaría al activar / quedaría en $ 0 | sí | sí | sí |

La reversión usa la cotización **actual**: no restaura los pesos anteriores a la activación.

La aplicación automática (opcional, desactivada) corre solo con una cotización vigente, tras la tarea programada o una
acción manual sobre la cotización. Si queda bloqueada, lo registra y avisa a SuperAdmin una vez mientras el aviso no
se lea.

## Cambios directos, lotes e historiales

- Una reversión solo vale dentro del período en que se hizo el cambio: activar o desactivar la bloquea, en cualquier
  sentido.
- En modo dolarizado se compara y restaura la referencia en USD, así una revaluación no impide revertir; además el
  registro tiene que seguir siendo exactamente el que dejó el cambio.
- Cambio directo sobre una lista: guarda el precio base y la fila anterior, y al revertir restaura ambos. Su
  historial por producto queda como no reversible (se revierte desde el evento).
- Lote: se aplica desde el USD simulado, no desde los pesos de la cotización vieja. No admite vigencia futura.

En modo pesos estos flujos se comportan como antes (salvo el bloqueo entre períodos, que no existe hasta la primera
activación).

## Mercado Libre

No se puede activar, aplicar ni revertir con el precio automático habilitado; mientras el modo sea dolarizado no se
puede habilitar y el webhook no publica precios. Las publicaciones manuales revisadas no cambian.

## Permisos

`moneda.activate` (activar y revertir; además exige el rol SuperAdmin) y `moneda.revalue` (aplicar la cotización):
sembrados solo para SuperAdmin. Elegir la aplicación automática: `moneda.configure`. Editar en dólares:
`precios.apply` (productos y listas) y `configuracion.update` (envío y armado).

## Límites conocidos

- Las pantallas actuales de Inventario siguen mostrando y aceptando pesos (se deriva el USD). La carga directa en USD
  está en **Precios en dólares**.
- **Ventas sin costo registrado:** se cuentan y muestran en la vista previa, sin modificarlas. El reporte de
  rentabilidad todavía usa para ellas el costo actual: **hay que corregirlo en la fase 3, antes de habilitar fuera
  del laboratorio.**
- Editar una venta sin confirmar recalcula sus precios con la cotización aplicada, sin pedir confirmación (D-06, fase 3).
- Una revaluación cambia la versión de fila de los productos: una operación en curso que guarde el mismo producto
  (por ejemplo, confirmar una venta que descuenta stock) puede fallar por concurrencia y haber que reintentarla. No
  hay prueba específica de ese cruce; se aborda en la fase 3.
- La recuperación técnica de una conversión ya confirmada (restaurar los valores exactos del registro) no está
  implementada. Un fallo durante la conversión no deja efecto porque es una sola transacción.
- Los importes de la auditoría identifican cada registro por su número interno.
- La auditoría guarda una fila por importe que cambia en cada revaluación: con revaluaciones automáticas frecuentes,
  la tabla crece en proporción a la cantidad de precios.
- Créditos referenciados en USD: no implementados (C-00 a C-15 pendientes).
