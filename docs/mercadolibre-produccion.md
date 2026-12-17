# Mercado Libre — Runbook de producción segura (Fase 20)

> Objetivo: salida productiva controlada del canal Mercado Libre **sin activar
> escrituras reales por defecto**. El ERP arranca en modo simulación: calcula y
> registra lo que enviaría, pero no llama a la API de ML para escribir.
>
> Regla de oro: **ninguna acción real ocurre sin decisión explícita** (flag de
> configuración + confirmación por acción). El backend es el guardián, no la UI.

---

## 1. Modelo de seguridad (cómo está construido)

- **Tokens cifrados** con ASP.NET Data Protection (`MercadoLibreTokenProtector`,
  purpose versionado `...Tokens.v1`). Nunca se persisten en claro.
- **Refresh token rotado**: ML invalida el refresh anterior en cada uso; el ERP
  guarda siempre el nuevo (`AuthService.AplicarTokens`). Los refresh se serializan
  con un `SemaphoreSlim` para evitar dos refresh concurrentes.
- **Sin tokens en logs**: el body de `/oauth/token` nunca se loguea; los headers
  `Authorization` nunca se loguean; los logs solo registran `user_id`, `nickname`,
  `accountId` y vencimientos.
- **Backend gate, no solo UI**: cada acción real está bloqueada en el servicio por
  `ModoSimulacion` (+ confirmación explícita para preguntas/mensajes/precios). La UI
  solo refleja el estado; aunque alguien fuerce el POST, el servicio corta.
- **Antiforgery + permisos por acción**: todos los POST llevan
  `[ValidateAntiForgeryToken]` y `[PermisoRequerido(Modulo="mercadolibre", Accion=...)]`.
- **Idempotencia en DB**: índices únicos sobre `ItemId`, `(ListingId,VariationId)`,
  `MeliOrderId`, `QuestionId`, `MessageId`. Los webhooks se deduplican por
  `(topic, resource, user_id)` y los reintentos están acotados (`MaxIntentos = 5`). El `user_id` es
  parte de la clave para que una notificación ajena o sin `user_id` del mismo recurso no arrastre al
  rechazo a la de la cuenta propia. Una notificación repetida después de procesada vuelve a pedir el
  recurso y no duplica nada (pruebas de OP-11).
- **Fotos bajo la CSP**: `img-src` admite solo `https://http2.mlstatic.com` (host exacto, sin comodines ni `http:`; una foto que ML entrega en http se muestra por https, cualquier otro host sigue bloqueado con «Sin vista previa») y las imágenes que sube el ERP (máx. 5 MB, el aviso dice cuánto pesa la que sobra) se sirven desde el propio ERP.

---

## 2. Configurar credenciales (NUNCA hardcodear)

`ClientId`, `ClientSecret` y `RedirectUri` van en **UserSecrets (dev)** o
**variables de entorno (prod)**, sección `MercadoLibre`. En `appsettings.json` se
dejan vacíos a propósito.

Dev (UserSecrets):

```bash
dotnet user-secrets set "MercadoLibre:ClientId" "<APP_ID>"
dotnet user-secrets set "MercadoLibre:ClientSecret" "<SECRET>"
dotnet user-secrets set "MercadoLibre:RedirectUri" "https://<host>/MercadoLibre/OAuthCallback"
```

Producción (variables de entorno, doble guion bajo = jerarquía):

```
MercadoLibre__ClientId=<APP_ID>
MercadoLibre__ClientSecret=<SECRET>
MercadoLibre__RedirectUri=https://<dominio-productivo>/MercadoLibre/OAuthCallback
```

Validación rápida: si falta cualquiera de los tres, `EstaConfigurado` es `false` y
el botón de conexión muestra el motivo. No se puede iniciar OAuth sin las tres.

---

## 3. RedirectUri productiva (no ngrok)

- `RedirectUri` debe coincidir **exactamente** con la registrada en Mercado Libre
  Developers (mismo esquema, host y path).
- **ngrok es solo para desarrollo.** En producción usar el dominio real con HTTPS:
  `https://<dominio-productivo>/MercadoLibre/OAuthCallback`.
- Si se cambia el host, actualizar **ambos lados** (ML Developers y la variable de
  entorno) o el callback fallará por `redirect_uri` mismatch.
- La conexión la completa el mismo usuario que apretó «Conectar», en el mismo navegador y una sola vez: abrir el ERP
  con la misma dirección registrada en Mercado Libre.

---

## 4. Webhook productivo

- Endpoint: `POST /api/mercadolibre/webhook` (controller `MercadoLibreWebhookController`,
  `[AllowAnonymous]` porque ML no envía credenciales).
- Contrato: **persistir el evento crudo y responder 200 lo más rápido posible.** El
  procesamiento real corre después, idempotente, en `MercadoLibreWebhookBackgroundService`
  (cada 30 s).
- Nunca devuelve 5xx evitable: si falla la persistencia, loguea y responde 200 igual
  (ML reintenta y deshabilita webhooks con muchos fallos).
- Configurar en ML Developers la URL productiva (no ngrok) y los topics:
  `orders_v2`, `items`, `shipments`, `questions`, `messages`, `claims`.
- Topics desconocidos se guardan y se marcan procesados sin acción (no rompen la cola).

**Autenticidad (OP-11, 2026-12-16).** Las notificaciones de ventas de Mercado Libre **no traen firma**: la
cabecera `x-signature` con HMAC es de los webhooks de Mercado Pago, no de estos. Mercado Libre recomienda no
confiar en el contenido y volver a pedir el recurso a su API, y publica direcciones de origen que pueden
cambiar. El ERP aplica estos controles:

| Control | Qué hace |
|---|---|
| Cuenta propia | El evento se procesa solo si su `user_id` es el de una cuenta conectada y activa. Sin `user_id`, o con el de otro vendedor, queda procesado sin ninguna acción («Sin cuenta ML activa que coincida con el user_id del evento»). Antes caía en la cuenta de la configuración |
| Recurso consultado | Órdenes, publicaciones y envíos se vuelven a pedir a la API con el token propio; el cuerpo solo aporta el id |
| Preguntas y mensajes verificados | Desde la consolidación del 2026-12-16 (hallazgo CONS-1 de Codex), una pregunta o un mensaje entra a la bandeja solo si la API, con el token de la cuenta notificada, confirma que existe y es suyo. Detalle abajo |
| Reintentos | Un error temporal se reintenta hasta 5 veces, con esperas de 1, 5, 15 y 60 minutos: cubre una caída de hasta ~1 h 20 min sin perder la notificación. Después queda procesado con el error a la vista en el tablero |
| Superficie | Tope de 64 KB por cuerpo, límite de pedidos `mercadolibre-webhook`, nunca un 5xx evitable y el interruptor `MercadoLibre:Webhook:Enabled` |
| Retención | Los eventos ya procesados se borran a los `MercadoLibre:Webhook:RetencionDias` días (90 por defecto; 0 no borra nada), en lotes de 500 y una vez por día, desde el mismo servicio. Un evento pendiente no se borra nunca |

**Documentación oficial, verificada el 2026-12-16** («Recibe notificaciones», developers.mercadolibre.com.ar):

- No menciona firma, HMAC ni clave secreta. La firma `x-signature` es de los webhooks de **Mercado Pago**, que el ERP no integra.
- Pide responder 200 en 500 ms; si no, puede desactivar los tópicos. El endpoint cumple por diseño: guarda el evento crudo y responde, y el
  procesamiento corre después. Medirlo con la cuenta real (C5 de la aceptación).
- Reintenta durante una hora y después descarta la notificación. `missed_feeds` guarda las perdidas de los últimos dos días. Después de una
  caída de más de una hora, recuperar las órdenes con la importación manual de órdenes recientes.
- El `user_id` aparece como número en la mayoría de los ejemplos y como texto en otros (`questions`, `price_to_win`). Desde la consolidación
  del 2026-12-16 el endpoint acepta los dos, solo si es un entero sin signo; antes esas notificaciones de la cuenta propia quedaban sin procesar.
- Publica la lista de IP de origen para quien filtre.

Preguntas y mensajes (hallazgo CONS-1 de Codex en la consolidación del 2026-12-16, severidad media, **corregido** con
autorización del propietario). Antes, una notificación de `questions` o `messages` con el `user_id` de una cuenta propia, que es
público, dejaba una entrada en la bandeja sin verificar el recurso, y si anticipaba el id de una legítima la dejaba sin texto.
Ahora:

| Caso | Qué hace el ERP |
|---|---|
| Pregunta | `GET /questions/{id}` con el token de la cuenta. Entra solo si existe y su `seller_id` es la cuenta notificada |
| Mensaje | `GET /messages/{id}?tag=post_sale` con el token de la cuenta. Entra solo si existe y la cuenta es emisora, destinataria o el vendedor de sus recursos. La orden sale de los recursos del mensaje verificado, nunca de la notificación: un recurso `orders` es la orden; un `packs` es el paquete de compra, que agrupa una orden por ítem. Siempre se consulta `GET /packs/{id}`, porque el id de un pack puede coincidir con el de otra orden: con 200 se usan sus órdenes, y con 404 la compra no tiene pack y el id es el de la orden. El mensaje se vincula a la orden importada; si todavía no lo está, se guarda el id de la orden y se vincula al importarla. También se vincula cuando la notificación se repite, o si la orden se importa mientras el mensaje se procesa. El id se acepta solo (formato oficial) o como `/messages/{id}`, con letras, números, `-` y `_` y hasta 80 caracteres. El cliente lee los dos formatos de respuesta que documenta Mercado Libre |
| No existe, es ajeno o la API lo rechaza (4xx salvo 401, 408 y 429) | No se crea nada. El evento queda procesado con la nota del motivo |
| Error temporal (5xx, 401, 408, 429, red o tiempo agotado) | No se crea nada y el evento se reintenta con espera (ver «Reintentos» arriba) |
| Ya está en la bandeja con texto | No se vuelve a consultar (idempotencia por id) |
| Quedó sin texto (fila de la versión anterior) | Se completa cuando la notificación vuelve a llegar y la API la confirma. Si la API no la confirma, no se toca |
| Modo simulación activo | No se llama a la API, ni siquiera para leer, y la notificación no se incorpora: queda procesada con la nota «Modo simulación…». Las preguntas y los mensajes de QA se crean con la simulación local, que no pasa por el webhook. Al pasar a modo real esas notificaciones vuelven a la cola y se verifican como nuevas (ver abajo) |

**Notificaciones recibidas en modo simulación (resuelto en la estabilización residual del 2026-12-17; antes, pendiente funcional
del 2026-12-16).** Con una cuenta real conectada y el modo simulación activo, las preguntas y los mensajes que se notifican en ese
lapso se guardan sin verificar y quedan procesados con la nota «Modo simulación…». Con el modo real activo, el servicio de webhooks
los vuelve a poner en la cola cada 5 minutos y se verifican con el token de la cuenta como cualquier notificación nueva (la tabla
de arriba no cambia: lo ajeno, inexistente o rechazado no entra):

- solo los de una cuenta propia activa (el `user_id` del evento); los de cuentas ajenas, inactivas o sin `user_id` no se tocan;
- en lotes de 50 por cuenta y por pasada, los más viejos primero;
- una vez cada uno: el reencolado es una actualización condicional y atómica sobre el estado guardado (procesado y con la nota de
  simulación), así que si dos procesos lo intentan a la vez, o el evento ya cambió, no se repite. Mientras espera, el evento dice
  «Reencolada al pasar a modo real…»;
- cada evento reencolado empieza sus reintentos de cero, con la espera escalonada de «Reintentos»;
- cada cuenta deja una línea en `MercadoLibreSyncLogs` con la operación `ReencolarWebhooksSimulacion`, la cantidad y los ids de los
  eventos; el evento queda con `UpdatedBy` «Sistema (webhooks ML)».

Límites: solo se recupera lo que la retención (`MercadoLibre:Webhook:RetencionDias`, 90 días por defecto, sin cambios) todavía
conserva, y solo lo que llegó al ERP: una notificación que Mercado Libre no pudo entregar (webhook apagado o servidor caído) no está
en la tabla. El modo real se activa desde `MercadoLibre > Configuración > Modo de operación` (ver §7). Falta probarlo con la cuenta
real (C5, PR-21).

Una notificación falsa ya no crea registros ni ocupa el id de una legítima. Las pruebas usan respuestas simuladas de la API
(cliente falso), con los ejemplos de la documentación oficial y sin cuentas reales. Falta probarlo con la cuenta real (C5, PR-21).

Limitación anterior, sin cambios: la respuesta desde el ERP se envía a `/messages/packs/{id de la orden}`. En una compra con pack de
varias órdenes Mercado Libre espera el id del pack; el ERP no lo guarda en la orden. Verificarlo con la cuenta real (C5) antes de
responder desde el ERP una compra de varios ítems.

Riesgo residual, anterior a esta corrección y común a todos los tópicos: una inundación de notificaciones falsas con el `user_id`
propio no crea nada, pero cada una de preguntas o mensajes gasta una lectura de la API, y todas ocupan la cola. El límite
`mercadolibre-webhook` admite 1000 pedidos por minuto y el procesador atiende 100 eventos por minuto (50 cada 30 segundos), así que
una inundación sostenida demora también las notificaciones legítimas. Lo corta el filtro por dirección de origen en el proxy.

Un filtro por dirección de origen tendría que hacerse en el proxy, con la lista vigente de Mercado Libre.

---

## 5. Flags de configuración — matriz de seguridad

Configuración en `MercadoLibre > Configuración` (entidad `MercadoLibreConfiguracion`,
fila única `GetOrCreate`).

| Flag | Dev | Prod inicial | Riesgo si se activa | Validar antes de activar |
|------|-----|--------------|---------------------|--------------------------|
| `ModoSimulacion` | `true` | **`true`** | Las acciones impactan ML real (precio, stock, respuestas y mensajes; la publicación no depende de este flag, ver abajo) | No se edita en esta pantalla: se cambia solo desde «Modo de operación» (§7), que exige los prerrequisitos, la contraseña y deja auditoría |
| `PermitirPublicacionDesdeErp` | `false` | **`false`** | Crea publicaciones reales en ML | Borradores validados; mapeo categoría/atributos correcto; 1 publicación piloto |
| `SyncAutomaticaStock` | `false` | **`false`** | Webhook `items` re-empuja stock ERP→ML automáticamente | Vínculo publicación↔producto correcto; origen de stock revisado |
| `SyncAutomaticaPrecio` | `false` | **`false`** | Webhook `items` re-empuja precio ERP→ML automáticamente | Lista de precios + ajuste de canal + redondeo revisados |
| `CrearVentaAutomatica` | `false` | **`false`** | Importar una orden paga crea Venta interna y **descuenta stock** | Cliente ML, sucursal y mapeo de items validados; conciliación caja revisada |
| `ImportacionAutomaticaOrdenes` | `true` | `true` (lectura) | Importa órdenes ML→ERP al recibir webhook. **Solo lectura/persistencia local**, no escribe a ML ni crea Venta (eso depende de `CrearVentaAutomatica`) | Aceptable en primera salida; revisar que el cliente/cuenta default exista |
| `PoliticaDevolucion` | `PendienteRevision` | `PendienteRevision` | — (es sugerencia; la decisión es manual) | — |

Acciones reales sin flag persistente (gate por acción; todas salvo publicar requieren `ModoSimulacion=false`
**y** confirmación explícita en el momento):

| Acción | Gate |
|--------|------|
| Responder pregunta real | `ModoSimulacion=false` **Y** `confirmarReal=true` (doble cerrojo) |
| Responder mensaje real | `ModoSimulacion=false` **Y** orden no simulada |
| Aplicar lote de precios real | `ModoSimulacion=false` **Y** `confirmarReal=true` |
| Publicar borrador real | `confirmarReal=true` (casilla «Publicación REAL» del borrador) **Y** `PermitirPublicacionDesdeErp=true` **Y** borrador validado **Y** cuenta configurada. **No depende de `ModoSimulacion`**: con el modo simulación activo también se publica en real si se cumplen esas condiciones (`MercadoLibrePublicacionService`, Checkpoint 2). Por eso `PermitirPublicacionDesdeErp` sigue en `false` el primer día |
| Push stock/precio (sync) real | `ModoSimulacion=false` **Y** `confirmarReal=true` |
| Liquidación | Acción manual (operador ingresa neto real); ordenes simuladas locales exigen `ModoSimulacion=true` |

> No existen flags separados `ResponderPreguntasReal` / `ResponderMensajesReal` /
> `LiquidacionAutomatica` / `ProcesarWebhooksAutomatico`: el envío real de
> preguntas/mensajes está protegido por el doble cerrojo por acción, la liquidación
> es siempre manual, y el procesamiento de webhooks nunca escribe a ML salvo que los
> flags de sync estén activos.

---

## 6. Orden de activación segura (gradual)

1. **Día 0 — solo lectura.** `ModoSimulacion=true`. Conectar cuenta (OAuth), probar
   conexión, importar publicaciones, revisar Dashboard. Nada se escribe a ML.
2. **Importación de órdenes.** `ImportacionAutomaticaOrdenes=true` (default). Verificar
   que las órdenes entran al ERP correctamente. Sigue sin crear Venta ni tocar stock.
3. **Venta interna controlada.** Si se desea automatizar la Venta: activar
   `CrearVentaAutomatica` solo tras validar cliente ML, sucursal, mapeo de items y
   conciliación de caja. (Alternativa: dejar manual y crear la Venta desde la orden.)
4. **Precios.** Probar un lote de precios en simulación, revisar el payload, luego
   aplicar real con confirmación explícita (sin activar `SyncAutomaticaPrecio` todavía).
5. **Sync automático.** Activar `SyncAutomaticaStock` / `SyncAutomaticaPrecio` solo
   cuando el vínculo publicación↔producto esté validado en todas las publicaciones.
6. **Publicación desde ERP.** Activar `PermitirPublicacionDesdeErp` al final, con
   borradores validados y una publicación piloto.

> En cada paso: salir de `ModoSimulacion` impacta **todo** el canal a la vez. No
> apagar simulación "para probar una sola cosa": probar primero con la acción
> simulada o en Development.

---

## 7. Operación diaria

- **Probar conexión:** `MercadoLibre > Index > Probar conexión` (hace `GET /users/me`,
  no escribe nada).
- **Importar publicaciones:** `MercadoLibre > Publicaciones > Importar` (lectura ML→ERP,
  idempotente por `ItemId`).
- **Dashboard:** `MercadoLibre > Dashboard` (solo lectura; muestra banner cuando
  `ModoSimulacion` está desactivado).
- **Revisar SyncLogs:** cada acción (real o simulada) queda en `MercadoLibreSyncLogs`
  con operación, fecha y resultado. Filtrar por operación/fecha para auditar. Las
  notificaciones recibidas en modo simulación que vuelven a la cola al pasar a modo real
  quedan como `ReencolarWebhooksSimulacion`, una línea por cuenta y por lote.
- **Revisar webhooks:** `MercadoLibreWebhookEvents` guarda el `RawBody` crudo, `Topic`,
  `Procesado`, `IntentosProcesamiento`. Eventos agotados (`Procesado=true` con error)
  quedan auditados sin bloquear la cola.

### Modo de operación: pasar a modo real y volver a simulación (botón de pánico)

El modo se cambia solo desde `MercadoLibre > Configuración > Modo de operación` (diseño:
`docs/mercadolibre-control-modo-real-diseno.md`). Guardar la configuración nunca lo toca, y
cualquier otro guardado que intente cambiarlo se rechaza (`MercadoLibreModoSaveGuard`). Ya no
hace falta, ni corresponde, tocar la base. El chip «Modo: Simulación / Real» del encabezado del
módulo y del Panel muestra el modo vigente.

**Pasar a modo real** (permiso `mercadolibre.realmode`, por defecto solo SuperAdmin):

1. «Revisar y pasar a modo real» abre la vista previa. Muestra la cuenta (nickname y user_id), los
   prerrequisitos P1-P6 (credenciales, cuenta activa con tokens, prueba de conexión correcta en los
   últimos 60 minutos, sincronizaciones automáticas de stock y precio apagadas, modo vigente
   simulación, sin órdenes operativas simuladas con venta y sin liquidar) y las advertencias vigentes
   (A1-A6). Mientras falte un prerrequisito el botón queda deshabilitado.
2. Marcar cada advertencia como leída y las cuatro declaraciones (copia de seguridad, autorización del
   propietario para esa cuenta, lectura de §5, §6 y §8, webhook productivo), escribir el motivo, la
   contraseña propia y la frase `MODO REAL`, y confirmar en el diálogo.
3. El servidor vuelve a verificar todo: permiso, contraseña (un error cuenta para el bloqueo del
   usuario), prerrequisitos y que nadie haya cambiado la configuración desde la vista previa, todo en
   una transacción serializable: una venta o una desconexión que llegue al mismo tiempo, o queda vista
   y rechaza la activación, o espera y ocurre ya en real. Si algo falla (incluido un choque con otra
   operación simultánea) no cambia nada y el rechazo queda auditado.

Activar **no envía nada** a Mercado Libre: habilita los envíos que alguien confirme después, y las
notificaciones retenidas en simulación vuelven a la cola (§4).

**Órdenes simuladas sin resolver en real.** Crear la venta de una orden operativa simulada no depende
del modo, así que una puede recibir su venta después de activar. En real esa orden no se liquida ni se
ignora: la tarjeta «Modo de operación» y el Panel muestran «N órdenes simuladas sin resolver». Para
resolverla, volver a simulación, liquidarla desde Órdenes y volver a pasar a modo real.

**Volver a simulación** (permiso `mercadolibre.realmode` **o** `mercadolibre.config`): en la misma
tarjeta, con un motivo de al menos 5 caracteres y la confirmación del diálogo. No pide contraseña ni
frase, no llama a Mercado Libre y funciona con la cuenta inactiva, el token vencido o la API caída.
Desde ese momento ninguna acción vuelve a escribir a ML; lo ya enviado no se deshace. Si hay aumentos
masivos aplicados en real en las últimas 24 h, la tarjeta lo avisa: revertir un lote exige modo real,
así que conviene revertirlo antes.

Cada cambio queda en la auditoría de seguridad (`ActivarModoReal` / `VolverASimulacion`, con motivo,
cuenta, prerrequisitos, advertencias leídas y declaraciones; los rechazos como
`ActivarModoRealRechazado`), en `MercadoLibreSyncLogs` (operación `CambioModo`) y en el historial de la
tarjeta, y se avisa a los SuperAdmin.

### Detectar tokens filtrados

- Buscar en logs cualquier ocurrencia de `access_token`, `refresh_token`, `Bearer ` o
  el body de `/oauth/token`. **No debe haber ninguna.** Si aparece, es un bug: cortar
  y corregir antes de continuar.
- Test de regresión que cubre esto: los servicios de preguntas/mensajes en simulación
  no llaman a la API (los contadores del fake quedan en 0); ver
  `MercadoLibreQuestionMessageServiceTests` y `MercadoLibreProductionDefaultsTests`.

---

## 8. Qué NO hacer en la primera salida

- No apagar `ModoSimulacion` el primer día.
- No activar `PermitirPublicacionDesdeErp`, `SyncAutomaticaStock`, `SyncAutomaticaPrecio`
  ni `CrearVentaAutomatica` sin validación previa por flag (ver §5/§6).
- No usar ngrok como `RedirectUri` ni como webhook productivo.
- No publicar productos reales, cambiar precio/stock real ni enviar mensajes reales
  como "prueba". Para probar, usar la acción **simulada** o el entorno Development.
- No desplegar sin backup de la base.

---

## 9. Deuda / endurecimiento recomendado (no bloqueante)

- **Persistencia de claves de Data Protection.** Los tokens se cifran con Data
  Protection. Si las claves no se persisten en una ubicación estable (hoy se usa el
  default del host), un reinicio/redeploy puede invalidar la clave y obligar a
  **re-autorizar la cuenta** (OAuth de nuevo). No hay pérdida de datos, pero conviene
  configurar `PersistKeysToFileSystem` (o key ring compartido) en producción. Cambio
  transversal a toda la app → decidir con criterio de infraestructura.
- **Seguridad del webhook.** El `user_id` y la retención quedaron resueltos en OP-11 (ver §4). Queda
  opcional un filtro por dirección de origen en el proxy.
- **Índice por `Resource` en `MercadoLibreWebhookEvents`** (hoy hay índice por `Topic`,
  `Procesado`, `RecibidoUtc`). No crítico al volumen esperado. Nota: la deduplicación
  por `(Topic, Resource, MeliUserId)` se resuelve **en memoria** (`GroupBy` tras `ToListAsync`), no
  con un `WHERE`/`JOIN` por `Resource`, así que un índice sobre `Resource` no acelera
  el camino actual; agregarlo solo tendría sentido si se introduce una consulta que
  filtre por `Resource` en DB.
- **Cosmético — detalle ABM a 1 columna en desktop.** Las vistas de detalle ML
  (`Listing`, `Orden`, `Configuracion`, `Borrador`, `AumentoNuevo`, `ListingCrearProducto`)
  usan `xl:grid-cols-2`, clase que **no está compilada** en `wwwroot/css/tailwind.css`
  (solo existen `xl:grid-cols-3/4` y `lg:grid-cols-2`). Resultado: el contenedor de dos
  paneles queda en 1 columna también en pantallas anchas. No afecta funcionalidad ni
  produce overflow (la base es `grid-cols-1`). Resolución segura sin recompilar Tailwind:
  cambiar `xl:grid-cols-2` → `lg:grid-cols-2` (clase ya compilada) y validar la matriz de
  viewports con browser real. Se deja como deuda cosmética no bloqueante.

---

## 10. Checklist go / no-go

**GO** si todo esto se cumple:

- [ ] `dotnet build -c Release` OK.
- [ ] Tests ML OK (`--filter FullyQualifiedName~MercadoLibre`).
- [ ] Dashboard carga OK.
- [ ] `ModoSimulacion = true`.
- [ ] `PermitirPublicacionDesdeErp = false`.
- [ ] `SyncAutomaticaStock = false` y `SyncAutomaticaPrecio = false`.
- [ ] No hay tokens en logs.
- [ ] Webhook productivo configurado (URL real, no ngrok).
- [ ] Backup de DB realizado.
- [ ] El operador entiende los flags y el botón de pánico: «Volver a simulación» en `Configuración > Modo de operación` (§7).
- [ ] Primer día: solo lectura / importación.

**NO-GO** si ocurre cualquiera de esto:

- [ ] Tokens expuestos en logs o respuestas.
- [ ] Errores de OAuth / refresh sin resolver.
- [ ] Sync de stock/precio automático activo sin validación.
- [ ] Publicaciones sin vínculo a producto cuando se va a sincronizar.
- [ ] Órdenes reales podrían crear Venta automáticamente sin revisión
      (`CrearVentaAutomatica=true` sin validar conciliación).
- [ ] Webhooks fallan o duplican.
- [ ] No hay backup de DB.
