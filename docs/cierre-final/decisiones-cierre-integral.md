# Registro de decisiones del cierre integral (2026-12-25)

El 2026-12-25 el propietario delegó las decisiones del requerimiento maestro de cierre integral: se toma la opción más recomendada y el
informe final indica qué opciones había, cuál se tomó y por qué. Este registro es la fuente única de esas decisiones (DOC-005). Las
decisiones anteriores siguen en sus documentos. Acá solo se citan para no volver a preguntarlas.

Quedan **fuera de esta delegación** las respuestas de terceros (abogado, contador), lo que exige hardware o personas (servidor, dispositivos,
lector de pantalla, aceptación), la cuenta real de Mercado Libre y el borrado de la base actual.

## Ya decididas antes (no se reabren)

DEC-006 (#433), DEC-008 / P5 (licencias, 2026-12-15), DEC-010 / O-1 (2026-12-18), DEC-01..DEC-14 de la importación (2026-12-23), DEC-02 PREC05
(2026-12-24), D1–D6 de Planillas (2026-12-24), las decisiones del dólar, D1–D4 de la Ayuda, R-03 (costo de ficha manual), A1/A2, P9-A, 2FA
«por ahora no», sin recuperación de contraseña por email y una sola instancia.

## Seguridad y permisos

| # | Tema | Opciones | Elegida | Motivo |
|---|---|---|---|---|
| Q-01 | SEG-003, Excel de movimientos valorizados | A: exigir `reportes.export` y `reportes.stock` · B: dejarlo y documentarlo · C: permiso nuevo | **A** | Cierra el acceso por dirección directa sin cambiar nada para los roles sembrados. C agrega un permiso sin beneficio |
| Q-02 | SEG-004, vista previa de plantillas con datos reales | Solo datos de ejemplo · permiso del recurso y auditoría · dejarla | **Permiso del recurso y auditoría**; sin id, datos de ejemplo | Conserva la utilidad de diseñar con un caso real sin abrir datos personales a quien no puede ver ese recurso |
| Q-03 | N-01, contrato firmado cancelado al reconfigurar el crédito | Bloquear siempre · exigir `documentos.regeneratesigned` y auditar · dejarlo | **Exigir `regeneratesigned` y auditar** cada documento cancelado | Mismo criterio que la regeneración de firmados. Bloquear siempre impediría corregir una venta mal cargada |
| Q-04 | P6 y P6 bis | Vendedor con o sin `verifydocs`, `rejectdocs`, `deletedocs` y `regeneratesigned` · rechazar o no un documento ya verificado | **Vendedor sin esos cuatro** en instalaciones nuevas; **se puede rechazar uno verificado**, queda auditado con el estado previo | Separación de funciones: quien vende no aprueba la documentación de su propio crédito. Un documento verificado puede resultar falso |
| Q-05 | SEG-005, cuentas con 2FA | Habilitar 2FA · mantenerlo deshabilitado y avisar · deshabilitarlo en las cuentas | **Mantenerlo deshabilitado**, con mensaje y evento propios | La consulta del 2026-12-25 sobre la base local dio 0 cuentas. La base productiva nace nueva. PR-07 la repite antes de desplegar |
| Q-06 | DEF-011, motivo al desbloquear | Obligatorio · opcional | **Obligatorio** | Deja constancia de quién y por qué devolvió el acceso |
| Q-07 | DEF-006, baja de créditos `Credito/Delete` | Retirarla · dejarla oculta · exponerla | **Retirarla** (salvo que un flujo real la use) | Es una baja sin auditoría y sin acceso desde la interfaz. Ningún flujo crea créditos en «Solicitado» |
| Q-31 | SEG-002, contrato con firmas parciales (observación de la revisión del 2026-12-25) | A: «firmado» es el documento con todas las firmas, como en DEF-01 · B: cualquier firma registrada exige `regeneratesigned`, también al regenerar · C: solo en la invalidación | **A** | Un único criterio para regenerar e invalidar. B cambia una regla cerrada (DEF-01) y su interfaz por un riesgo bajo: el documento a medio firmar no es todavía un contrato firmado y su cancelación queda auditada con `EstadoPrevio=PendienteFirma`. C dejaría dos criterios distintos |
| Q-34 | SEG-002 y SEG-004, hallazgos de la revisión propia de la PR #442 (2026-12-25) | Cancelar un documento firmado: A: exigir `regeneratesigned`, como regenerarlo o invalidarlo · B: dejarlo con `documentos.cancel` y la auditoría. Vista previa con una operación con descuentos: C: exigir `ventas.discount` · D: dejarla | **A y C** | A cierra la única vía que dejaba la operación sin su documento firmado sin ese permiso; con los roles sembrados no cambia nada (Gerente y Administrador tienen los dos). C aplica el mismo criterio que el contrato y los documentos de esa operación, que ya responden 403 sin `ventas.discount`: el Gerente por defecto no tiene ese permiso |

## Dinero, inventario y operación

| # | Tema | Opciones | Elegida | Motivo |
|---|---|---|---|---|
| — | N-02 / N-03 / N-04, lotes de precios | Corregir · dejar | **Corregir** | Deshacer o aplicar un lote viejo no puede pisar un precio cargado después |
| Q-08 | N-05, autoaprobación de un lote de precios | Prohibirla · permitirla con auditoría | **Permitirla, con el actor de cada paso auditado** | En un negocio chico puede haber un solo responsable de precios. Prohibirla dejaría la función sin uso |
| Q-09 | DEF-009, qué cuenta como error en Mercado Libre | Todo lo no procesado · solo fallas reales | **Solo fallas reales**, incluidos los reintentos agotados; notas sin acción y retenidos por simulación aparte | Un contador de errores inflado deja de mirarse |
| Q-10 | N-12, salida manual del Kardex frente a stock no trazado | Cambiar la regla · dejar el diseño | **Dejar el diseño** documentado | Cambiarlo es una regla de inventario sin un defecto que la justifique |
| Q-22 | DEC-007, vencimiento automático de borradores de crédito | Encenderlo en producción · apagado | **Apagado al instalar**; se evalúa después del piloto. Ya es el valor por defecto (`BorradoresCredito:VencimientoAutomaticoHabilitado=false` en `appsettings.json`, sin cambio en `docker-compose.yml`) | Cancela ventas sin intervención y no se puede deshacer |
| Q-23 | DEC-004, cancelar una orden de compra con recepciones | Opción 1 (conservar lo recibido) · 2 · 3 | **Opción 1**, que es la vigente | Lo recibido ya está en stock y en la deuda con el proveedor |
| Q-24 | DEC-001 / DEC-002 / DEC-003, Mora | — | DEC-001: la confirmación del pago en tono principal y sin «Ojo:» · DEC-002: «Activar» pregunta antes · DEC-003: aclarar que el pendiente no incluye el recargo del medio de pago | Registrar un pago no es destructivo; activar sí es irreversible; calcular el recargo en la pantalla llevaría una regla al cliente |
| Q-26 | QA-004, órdenes abiertas de un proveedor inactivo | Bloquearlas · que sigan | **Que sigan** (recibir y pagar), con el aviso de proveedor inactivo | Lo pedido ya está en camino; desactivar al proveedor solo impide pedirle de nuevo |
| Q-35 | N-04, deshacer dos cambios directos seguidos sobre una lista, del último al primero (revisión propia de la PR #442) | A: dejar el rechazo («el precio de la lista cambió después de este evento») · B: guardar de qué evento viene la fila restaurada para aceptarlo | **A** | El rechazo es conservador: no pisa ningún precio y el mensaje dice qué hacer. En dólares ya era así. B suma un dato nuevo a la fila de precio (migración) por un caso poco frecuente |

## Planillas

| # | Tema | Opciones | Elegida | Motivo |
|---|---|---|---|---|
| — | PLA-001, contradicción con el plan B.1 | Aplicar directo · lote con aprobación | **Lote con aprobación** (requerimiento maestro, más nuevo) | El cambio de costo y precio es sensible y masivo |
| Q-11 | PLA-001, decimales, deshacer y la planilla de Calidad de datos | Redondear · rechazar · quitar o no el costo y el precio de la planilla de corrección | **Rechazar más de 2 decimales** con error por celda · **deshacer restaura también el costo**, con control de cambios posteriores · **costo y precio salen de la planilla de Calidad de datos** | Ningún importe se cambia en silencio. Queda un solo camino para los precios, con aprobación |
| Q-12 | PLA-002, agregar o quitar productos de una lista | Directo · por lote con aprobación | **Por lote con aprobación** | El mismo control que el resto de los cambios de una lista |
| Q-13 | PLA-007, el Gerente y el Catálogo | Ver y bajar productos · solo precios | **Ver y bajar** (`productos.view` y `productos.export`, sin `update`) en instalaciones nuevas | Hoy aprueba precios sin poder ver el producto que cambia |
| Q-32 | PLA-001: aplicar la planilla de costos y precios de productos (aclara el «con aprobación» de Q-11) | **A.** Vista previa y «Aplicar» con confirmación explícita, como el cambio directo del precio base · **B.** Un lote de precios con aprobación, como las listas | **A**, con `precios.importar` (solo SuperAdmin y Administrador), un evento de precios auditado, historial de costo y precio por producto, y deshacer | El precio base y el costo ya se cambian directo desde el Catálogo con `precios.apply`. Exigir un lote solo a la planilla sería un segundo criterio para el mismo cambio. Como Q-08 permite autoaprobar, el lote agregaría un paso, no un control. Las listas siguen por lote con aprobación (Q-12) |
| Q-33 | D5 con la dolarización activa: alcance del bloqueo | **A.** Bloquear solo la planilla de productos · **B.** Bloquear también la de una lista | **B**: el servidor rechaza bajar, subir, aplicar, deshacer y armar el lote, y la pantalla lleva a `ConfiguracionMoneda` | Los precios de las listas son en pesos y se recalculan desde la cotización. Cargarlos a mano dejaría dos fuentes para el mismo importe |
| Q-14 | PLA-004, deshacer un alta ya usada | Bloquear todo el deshacer · deshacer parcial · baja lógica | **Todo o nada**: si algún registro creado ya tiene uso, se rechaza y se listan los bloqueantes | Un deshacer parcial deja lotes a medias; lo usado se da de baja por pantalla |
| Q-15 | PLA-003, proveedor sin CUIT en altas masivas | Clave por nombre · exigir CUIT real | **Exigir CUIT real**; el provisional solo por pantalla o por el importador | Sin clave natural, subir dos veces la planilla duplica proveedores |
| Q-36 | PLA-004, deshacer una planilla de «Cambiar datos» (T6) | A: todo o nada, como Q-11 y Q-14 · B: restaurar solo las filas que nadie tocó, como decía el plan del 2026-12-24 | **A** | Un solo criterio en las tres planillas (precios, altas y cambios). B deja el lote a medias y el estado «Deshecha» sería ambiguo; las filas cambiadas después se listan y se corrigen a mano |

## Importación de maestros

| # | Tema | Elegida | Motivo |
|---|---|---|---|
| Q-16 | Regla 21, documento faltante | **No se completa con «000»**: siguen rechazados y listados para cargarlos a mano | Un documento inventado rompe la unicidad, la búsqueda y las consultas del BCRA |
| Q-17 | Regla 2 / D-14, código alternativo | **Ya decidido en DEC-01** (2026-12-23): `ARTI05` queda como identificador de origen (en `RegistrosOrigen`) y el código de barras se carga como característica, que el Catálogo ya busca | No se reabre una decisión del propietario |
| Q-18 | N-15, N-16, D-24, D-25, P5, P6 | **Revisión manual**, fuera de la primera carga: documentos de 6 dígitos, documento repetido, personas jurídicas, CUIT sin DNI, alícuota en duda y los 4 productos en dólares | Son datos fiscales o de identidad que no se pueden adivinar. Ninguno bloquea al resto |
| Q-19 | N-20, N-21, N-22, D-19, N-25, D-27, P9, P10, P13, tercer teléfono y zona de cobranza | Mapa de localidades: **sí** · segunda persona: **no** · notas sensibles, referencias y ocupación: **no** (tampoco en `RegistrosOrigen.DatosOrigen`) · mayúsculas: **se mantienen** · garantes: **no** · P9, P10, tercer teléfono y zona de cobranza: **no** · nombre del rubro: **tal cual** · personas jurídicas (D-24): **excluir y listar** · celular, condiciones y observaciones de 55 proveedores (D-19): **no en la primera carga**, se cargan a mano desde la lista del paquete | Las recomendaciones del análisis, con minimización de datos personales. D-19 recomendaba pasarlos a Aclaraciones, pero el contrato del paquete y el importador no tienen esa columna: agregarla cambia el contrato y el importador por 55 registros |
| Q-20 | Grilla de cupos por puntaje 1 a 5 | **Cargar $200.000 en cada puntaje** antes de importar, hasta que el propietario defina una escala | Con 0, a los 12 meses el cupo de los clientes importados cae a 0. Es configuración, no código |
| Q-21 | Base destino, modo y datos sembrados | **Base nueva del servidor definitivo, en modo pesos**, con `ELEC` y `FRIO` dados de baja antes, y la regla de precio irrisorio (≤ 10 → inactivo) documentada | Es el escenario ensayado; la base actual no se borra |

## Infraestructura y seguimiento

| # | Tema | Elegida | Motivo |
|---|---|---|---|
| Q-27 | INF-002, copia fuera del local | **Dos discos USB cifrados, alternados semanalmente, uno siempre fuera del local**, con las contraseñas en un gestor y dos custodios | Protege de robo e incendio sin un segundo sitio ni un servicio pago. Lo ejecuta el propietario |
| — | N-17, horario y retención de Ruta N | **Valores por defecto** (02:30 y 30 días en la copia externa) | Las 03:00 y los 14 días eran del piloto con la PC como destino |
| Q-37 | N-39, matrices de anchos de pantalla que no coinciden (STANDARD §15, `ui-responsive-protocolo` y C1-b) | **Una sola matriz en STANDARD §15, por nivel, y las demás la citan** (las otras opciones eran dejar las tres o probar siempre los nueve anchos) | Nivel 1 (pantalla completa) con los anchos del protocolo más 1366 y 1920; nivel 2 (ajuste acotado o cierre de tanda) en Chromium a 390, 768, 1366 y 1920, la regla del propietario del 2026-12-19; la aceptación conserva sus cuatro anchos. Probar siempre los nueve repite trabajo que el propietario pidió no repetir |
| Q-29 | INF-005, `ERP_MIGRACIONES_TOLERADAS` | **Vacía por defecto**; solo durante un rollback planificado, con la lista exacta de migraciones posteriores aditivas | Tolerar por defecto deja escribir código viejo sobre un esquema que no conoce |
| Q-25 | UX-001, propuesta de Proveedores, Compras, Cuentas por pagar y Tesorería | **Rehacerla sobre `main`** | La del 2026-11-28 está desactualizada (F6 y F9 ya corregidos) |
| Q-28 | INF-001, equipo servidor | Bloqueada: depende del equipo físico | — |
| Q-30 | DOC-004, Notion | Bloqueada: la sesión no tiene conector | El seguimiento queda en este registro y en `docs/agentes/STATE.md` |
