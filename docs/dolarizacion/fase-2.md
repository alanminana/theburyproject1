# Fase 2 — dolarización de precios y costos

Fecha: 2026-11-28 · Rama: `task/dolarizacion-fase2-20261128` (apilada sobre la fase 1) · Migraciones, solo
aditivas: `Moneda_ReferenciasUsd` (columnas y dos tablas) y `Moneda_RecuperacionConversiones` (columnas y un índice).

**La activación y la revaluación solo funcionan en el laboratorio.** `CompuertaSoloLaboratorio` exige Development y la
base `TheBuryDolar_dev` en LocalDB. Está en el código: ningún permiso ni configuración lo habilita en otra
instalación. Sigue bloqueada hasta la aprobación integral de la fase 3. La reversión no pasa por la compuerta.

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

La declaración la agrega `token-monetario.js` a cada envío de formulario en modo dolarizado. Identifica período,
cotización y última conversión (que nunca retrocede). Sin ella, o con una anterior, no se guarda: un formulario abierto antes de una revaluación o de una reversión no se convierte en un precio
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

## Recuperación de una conversión confirmada por error

No es la reversión: no convierte con ninguna cotización. Devuelve importes, referencias en USD, márgenes de lista,
modo, cotización aplicada y período a como estaban antes de la **última** conversión (desde su detalle,
«Recuperar el estado anterior»). Tiene vista previa, huella, motivo, clave de operación, auditoría propia, bloqueo
exclusivo y verificación de integridad. Solo SuperAdmin.

Se rechaza entera si desde la conversión:

- cambió, se agregó o se dio de baja cualquier producto, precio de lista vigente o servicio (también un cambio de
  importes que la conversión no había tocado);
- se registró cualquier cambio de precio, historial o lote, aunque los importes hayan vuelto al mismo valor;
- hubo otra conversión. Una recuperación no se puede recuperar.

Ventas y cotizaciones posteriores **no** la bloquean: se informan y conservan sus importes. Al recuperar se desactiva
la aplicación automática, para que la misma cotización no vuelva a aplicarse sola.

Fuera del laboratorio permite volver a pesos (recuperar una activación), pero no recuperar una revaluación ni una
reversión, porque eso dejaría precios dolarizados.

El período vuelve al anterior, así los historiales previos recuperan su validez; las conversiones siguientes toman
siempre un número nunca usado. Las conversiones registradas antes de esta función no se pueden recuperar. Las fechas
de última modificación de los registros no se restauran.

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

`moneda.activate` (activar, revertir y recuperar) y `moneda.revalue` (aplicar la cotización a mano): sembrados solo
para SuperAdmin, y el servicio exige además ese rol. La aplicación automática no necesita usuario. Elegir la aplicación automática: `moneda.configure`. Editar en dólares:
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
- Los importes de la auditoría identifican cada registro por su número interno.
- La auditoría guarda una fila por importe que cambia en cada revaluación: con revaluaciones automáticas frecuentes,
  la tabla crece en proporción a la cantidad de precios.
- Créditos referenciados en USD: no implementados (C-00 a C-15 pendientes).
