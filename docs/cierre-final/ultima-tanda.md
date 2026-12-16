# Última tanda: decisiones tomadas y su implementación

Lo que entra en la última tanda de desarrollo antes de producción. Todo está **decidido**: no se vuelve a consultar al propietario.
Los siete puntos están **implementados** en la rama `task/ultima-tanda-correcciones`, sobre `5ef4f0a2`. Cada uno tiene una prueba que fallaba antes del arreglo y pasa después. El resultado está en «[Resultado](#resultado)». La publicación espera la autorización del propietario.

## Decisiones del cierre residual (confirmadas por el propietario el 2026-12-15)

| ID | Tema | Decisión del propietario | Qué cambia | Lo que no cambia |
|---|---|---|---|---|
| R-D1 | Límite de crédito por puntaje con la validación de cupo desactivada | «Si la validación del límite de crédito está desactivada, permitir operar sin límite configurado, conservando los demás controles crediticios.» | Con «Validar límite de crédito» desactivado, la validación de venta y la confirmación dejan de exigir un límite configurado para el puntaje del cliente. El Cotizador ya muestra lo mismo que exige la venta, así que reflejará el cambio solo | Mora, situación BCRA, documentación, referencias y autorizaciones siguen igual. Con la validación activada, todo sigue igual |
| R-D2 | Reintentos de pasar una cotización a venta | «No otorgar automáticamente al Vendedor el permiso cotizaciones.cancel. Resolver los reintentos sin ampliar privilegios.» | Si el vendedor cambia algo entre dos intentos, no debe quedar otra cotización «Emitida» por cada cambio. Por ejemplo, el intento siguiente actualiza la misma cotización del intento anterior (si sigue emitida, sin convertir y es del mismo usuario) en lugar de guardar otra | Los permisos del rol Vendedor. Una cotización ya convertida en venta no se modifica ni se cancela. No se borra ninguna cotización |
| R-D3 | Vincular Mercado Libre sin permiso para conectar | «Revalidar el permiso de conexión de Mercado Libre al completar la autorización.» | La vuelta de la autorización de Mercado Libre vuelve a verificar el permiso para conectar. Si la persona ya no lo tiene, no se vincula la cuenta y se le avisa | El flujo con permiso sigue igual. El estado de la autorización sigue atado al usuario que la inició |
| R-D4 | Contraseña incorrecta durante un bloqueo | «Mostrar un mensaje genérico ante credenciales incorrectas, sin revelar la existencia de la cuenta. Mantener el bloqueo y la auditoría.» | Con una contraseña incorrecta, el ingreso muestra el mismo mensaje genérico («Usuario o contraseña incorrectos») aunque la cuenta esté bloqueada | El bloqueo (duración y conteo de intentos) y su registro en la auditoría |

## Decisiones y defectos anteriores que también entran

Están documentados en [criterios-operativos.md](criterios-operativos.md), [estado-cierre-definitivo.md](estado-cierre-definitivo.md) y la ficha de O-1 en [aceptacion-propietario.md](aceptacion-propietario.md). Esos documentos se integran en esta misma tanda.

| ID | Tema | Estado |
|---|---|---|
| P9-A | El detalle de la venta muestra el recargo que realmente integra el total, una sola vez. No cambia ningún importe guardado ni cobrado | Corregido (ver «Resultado») |
| P11-A | Una orden de compra con factura o cheque sin anular no puede cambiar de proveedor: antes hay que anular la factura o el cheque | Corregido (ver «Resultado») |
| O-1 | Con una tarjeta «con interés» sin tasa y con planes, la venta en cuotas no se confirma | Corregido (ver «Resultado»). Igual se verifica con las tarjetas reales antes de producción |

## Resultado

| ID | Qué hace ahora el sistema | Pruebas de regresión | Commit |
|---|---|---|---|
| R-D1 | Con «Validar límite de crédito» desactivado, un puntaje sin límite configurado (su cupo está desactivado en la configuración y el cliente no tiene un límite propio) ya no bloquea la venta. Un cupo de $0 sigue cerrando el crédito como decidió el propietario el 2026-11-22, con la casilla en cualquier estado. Un límite mayor a $0 se sigue controlando, con el mismo motivo en la venta y en la conversión. Un puntaje sin fila de cupo, o un límite propio que no se puede calcular, se rechazan como antes. BCRA, documentación, mora y referencias siguen igual | Conversión HTTP de la cotización y validación de la venta, cupo desactivado con la casilla en los dos estados, 5 casos de límites que no se pueden calcular (también en la confirmación), y las dos pruebas del cierre de cupos en $0 tal como están en main | `6e050b6f`, `92af10cf`, `817870f7` |
| R-D2 | Un reintento con cambios guarda la cotización nueva y el sistema cancela la anterior, con el motivo «Reemplazada por COT-… en un nuevo intento de pasarla a venta». Solo lo hace si la anterior es del mismo usuario y del mismo cliente, y sigue emitida. Sin cliente registrado, «mismo cliente» significa el mismo DNI; sin cliente ni DNI no se reemplaza nada. Las dos cosas van en una transacción: si la cancelación falla, tampoco queda la nueva. Quedan el motivo, el usuario y la fecha, como en la cancelación manual. El vendedor sigue sin `cotizaciones.cancel` y no se borra ninguna cotización. Si el reintento choca con la conversión de la anterior, gana una sola: si la conversión escribe primero, la anterior queda convertida con su venta y el reemplazo no la toca; si el reemplazo escribe primero, la versión de la fila hace fallar la conversión entera y no queda venta | 9 casos HTTP: «ajena», «de otro cliente», «otro DNI o sin DNI», «ya convertida o vencida», rastro y reversión si falla; la carrera [CAR-53] contra SQL Server en los tres órdenes y con RCSI 0 y 1; y el arnés del Cotizador | `147fe758`, `ec79bded`, `7d373098`, `86bdd340` |
| R-D3 | La vuelta de la autorización exige el permiso para conectar. Sin ese permiso, responde «sin permiso» y no vincula la cuenta | 2 casos HTTP con el simulador | `210be758` |
| R-D4 | Con una contraseña incorrecta, una cuenta bloqueada muestra el mismo «Usuario o contraseña incorrectos.» que un usuario inexistente. El aviso de bloqueo aparece solo con la contraseña correcta, y aun así no entra. El bloqueo y su registro de auditoría no cambian | 1 caso HTTP nuevo y el existente adaptado | `531f3c85` |
| P11-A | El cambio de proveedor se rechaza si la orden tiene un cheque sin anular o un comprobante del proveedor sin anular, sea factura, nota de débito o nota de crédito. El mensaje pide anularlos antes. Se decide con los dos proveedores bloqueados. La eliminación de la orden toma el mismo candado | 11 casos en SQLite. En SQL Server, CAR-13 y CAR-17 adaptadas y CAR-49 a CAR-52 nuevas, en RCSI 0 y 1 | `c689f85b` |
| O-1 | Con un plan elegido, el recargo, el total y la cuota salen del plan y la tasa de la tarjeta no se exige. Sin plan, una tarjeta «con interés» sin tasa se sigue rechazando: no se inventa ninguna tasa | Conversión HTTP completa (confirma, factura y caja), edición de la venta y guardado de los datos de tarjeta | `5f0fe947` |
| P9-A | El detalle de la venta muestra el mismo recargo que el comprobante, una sola vez. Con envío o armado va en el desglose y el renglón del plan indica solo el porcentaje. No cambia ningún importe guardado | Conversión HTTP con y sin envío, comparando el detalle con el comprobante. Revisado en pantalla a 1280 y 375 px | `7f879720` |

Efectos que el propietario debe conocer:

- **R-D1 no abre el crédito cerrado del 2026-11-22.** Los cupos en $0 siguen cerrando el crédito personal con la casilla en cualquier estado. R-D1 solo actúa cuando el cupo de un puntaje está **desactivado** en Configuración de pago → Crédito personal y la casilla está apagada: ese puntaje se opera sin límite. El control 1b de `scripts/sql/p07-verificar-credito-cerrado.sql` marca FALLA en ese caso, y [cierre-credito-cupos-cero-20261122.md](../cierre-credito-cupos-cero-20261122.md) lo explica. Como en main, el cupo se evalúa al crear la venta: una venta a crédito ya configurada se confirma sin volver a mirar el cupo aunque después se cierre (punto 7 de esa decisión).
- **P11-A.** La regla alcanza a los cheques en cualquier estado salvo «Anulado», incluidos los rechazados. También alcanza a las notas de débito y de crédito del proveedor vinculadas a la orden, no solo a las facturas: todas quedarían sobre una orden de otro proveedor.

## Fuera de la última tanda

- Detalles de impacto bajo del cierre residual que no se decidieron: el código de autorización de Mercado Libre en la dirección de retorno ([aceptacion-propietario.md](aceptacion-propietario.md), cuadro de abiertos). Las dos fechas que el navegador proponía en UTC y el año del pie de la pantalla de ingreso se corrigieron después, en el cierre funcional del 2026-12-16.
- Producción: no se interviene desde esta tanda.
