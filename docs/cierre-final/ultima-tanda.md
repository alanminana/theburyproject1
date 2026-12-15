# Última tanda: decisiones tomadas, pendientes de implementar

Lo que entra en la última tanda de desarrollo antes de producción. Todo está **decidido**: no se vuelve a consultar al propietario.
Nada de esto está implementado todavía. Cada punto se implementa con una prueba que falle antes del arreglo y pase después, y con la revisión independiente de Codex.

## Decisiones del cierre residual (confirmadas por el propietario el 2026-12-15)

| ID | Tema | Decisión del propietario | Qué cambia | Lo que no cambia |
|---|---|---|---|---|
| R-D1 | Límite de crédito por puntaje con la validación de cupo desactivada | «Si la validación del límite de crédito está desactivada, permitir operar sin límite configurado, conservando los demás controles crediticios.» | Con «Validar límite de crédito» desactivado, la validación de venta y la confirmación dejan de exigir un límite configurado para el puntaje del cliente. El Cotizador ya muestra lo mismo que exige la venta, así que reflejará el cambio solo | Mora, situación BCRA, documentación, referencias y autorizaciones siguen igual. Con la validación activada, todo sigue igual |
| R-D2 | Reintentos de pasar una cotización a venta | «No otorgar automáticamente al Vendedor el permiso cotizaciones.cancel. Resolver los reintentos sin ampliar privilegios.» | Si el vendedor cambia algo entre dos intentos, no debe quedar otra cotización «Emitida» por cada cambio. Por ejemplo, el intento siguiente actualiza la misma cotización del intento anterior (si sigue emitida, sin convertir y es del mismo usuario) en lugar de guardar otra | Los permisos del rol Vendedor. Una cotización ya convertida en venta no se modifica ni se cancela. No se borra ninguna cotización |
| R-D3 | Vincular Mercado Libre sin permiso para conectar | «Revalidar el permiso de conexión de Mercado Libre al completar la autorización.» | La vuelta de la autorización de Mercado Libre vuelve a verificar el permiso para conectar. Si la persona ya no lo tiene, no se vincula la cuenta y se le avisa | El flujo con permiso sigue igual. El estado de la autorización sigue atado al usuario que la inició |
| R-D4 | Contraseña incorrecta durante un bloqueo | «Mostrar un mensaje genérico ante credenciales incorrectas, sin revelar la existencia de la cuenta. Mantener el bloqueo y la auditoría.» | Con una contraseña incorrecta, el ingreso muestra el mismo mensaje genérico («Usuario o contraseña incorrectos») aunque la cuenta esté bloqueada | El bloqueo (duración y conteo de intentos) y su registro en la auditoría |

## Decisiones y defectos anteriores que también entran

Están documentados en la rama `task/cierre-preparacion-definitiva` (`criterios-operativos.md`, `estado-cierre-definitivo.md` y la ficha de O-1 en `aceptacion-propietario.md`), que todavía no se integró.

| ID | Tema | Estado |
|---|---|---|
| P9-A | El detalle de la venta muestra el recargo que realmente integra el total, una sola vez. No cambia ningún importe guardado ni cobrado | Decidido; corrección pendiente de implementación y verificación |
| P11-A | Una orden de compra con factura o cheque sin anular no puede cambiar de proveedor: antes hay que anular la factura o el cheque | Decidido; corrección pendiente. Ya hay una demostración solo para cheques; falta la de facturas |
| O-1 | Con una tarjeta «con interés» sin tasa y con planes, la venta en cuotas no se confirma | Defecto pendiente; verificarlo con las tarjetas reales. Si falla con ellas, corregirlo es requisito del despliegue |

## Fuera de la última tanda

- Detalles de impacto bajo del cierre residual que no se decidieron: el código de autorización de Mercado Libre en la dirección de retorno, las dos fechas que el navegador propone en UTC y el año del pie de la pantalla de ingreso ([aceptacion-propietario.md](aceptacion-propietario.md), cuadro de abiertos).
- Producción: no se interviene desde esta tanda.
