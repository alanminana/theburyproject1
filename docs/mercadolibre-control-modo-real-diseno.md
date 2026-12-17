# Mercado Libre — Control del modo real (diseño e implementación)

> Diseño para el propietario, 2026-12-17, sobre `main` 799e8f0a. «Runbook» = [mercadolibre-produccion.md](mercadolibre-produccion.md).
>
> **Estado: implementado en la tanda `task/ml-control-modo-real` (2026-12-17, sobre `main` c1a0988d)**, con las decisiones D1-D11 del
> §13 resueltas por el propietario. Sin migración. Probado solo con datos sintéticos y la API de Mercado Libre simulada: ninguna cuenta
> real conectada ni modo real activado fuera de las pruebas. Las secciones §2-§12 conservan el análisis previo; donde la implementación
> lo precisa, se indica. Lo implementado está en el §14.

---

## 1. Objetivo y alcance

Un control para cambiar `MercadoLibreConfiguracion.ModoSimulacion` entre simulación (`true`) y modo real (`false`), con permiso
propio, doble confirmación, prerrequisitos, auditoría, protección contra cambios concurrentes y reversión segura.

**No hace:** no toca otros flags; al activarse no escribe en Mercado Libre; no conecta cuentas ni reemplaza la autorización del
propietario para C5; no cambia la publicación de borradores.

---

## 2. Estado actual

- Fila única que nace en simulación; `GetAsync` la crea si falta, sin restricción que impida otra
  (`Models/Entities/MercadoLibreConfiguracion.cs:13,68`; `Services/MercadoLibreConfiguracionService.cs:25-54`).
- Guardar no escribe el flag (`MercadoLibreConfiguracionService.cs:178-181`); cambiarlo hoy es una operación sobre la base (runbook §7, líneas 238-244).
- Tiene `RowVersion` (`Models/Base/AuditableEntity.cs:17-18`; `Migrations/AppDbContextModelSnapshot.cs:6953-6957`), pero ningún
  formulario lo usa: Guardar es «el último gana» y no atrapa `DbUpdateConcurrencyException` (`Controllers/MercadoLibreController.cs:427-435`).
  En SQLite no cambia al actualizar (`Data/AppDbContext.cs:210-226`).
- Cada operación lee el flag al empezar, sin caché (`MercadoLibreConfiguracionService.cs:27-32`; `Services/MercadoLibreSyncService.cs:247-251`);
  los webhooks, una vez por pasada de hasta 50 eventos cada 30 s (`Services/MercadoLibreWebhookProcessor.cs:93`).
- En modo real el reencolado corre cada 5 min, 50 por cuenta (`MercadoLibreWebhookProcessor.cs:341-404`; `Services/MercadoLibreWebhookBackgroundService.cs:15,63`).
- Publicar un borrador depende de `confirmarReal` y `PermitirPublicacionDesdeErp`, no del flag (`Services/MercadoLibrePublicacionService.cs:376-381`):
  la fila «Publicar borrador real» del runbook §5 (línea 188) está desactualizada.
- Dashboard: chip «Sync automáticas» y alerta «Sincronización real activa» (`Views/MercadoLibre1/Dashboard.cshtml:56-66`; `Services/MercadoLibreDashboardService.cs:440-446`).
- Acciones del módulo: `view`, `connect`, `sync`, `link`, `config`, `orders`; SuperAdmin y Administrador tienen todas (`Data/Seeds/RolesPermisosSeeder.cs:409-417,523-545`).

---

## 3. Permiso

- Acción nueva del módulo `mercadolibre`: `("Activar o desactivar el modo real", "realmode", 7)`, claim `mercadolibre.realmode`
  (`RolesPermisosSeeder.cs:23-27`). El seeder corre en cada arranque y solo agrega (`Data/DbInitializer.cs:139`): sin migración.
- Por defecto solo SuperAdmin: agregarla a las `exceptoAcciones` de Administrador, como `moneda.activate` (`RolesPermisosSeeder.cs:531-545`).
- Seguridad > Roles la muestra sola (`Services/RolService.cs:411-429`); los claims se recalculan en cada autenticación
  (`Services/PermissionClaimsTransformation.cs:7-9,55`).
- `[PermisoRequerido(Modulo = "mercadolibre", Accion = "realmode")]` y antiforgery. La reversión podría admitir `config` con
  `AccionAlternativa` (`Filters/PermisoRequeridoAttribute.cs:35`): D1.
- El servicio vuelve a verificar con `ICurrentUserService.HasPermission`, como `InstalacionDolares` el rol
  (`Services/Moneda/InstalacionDolares.cs:263-271`): el atributo se omite con `Seguridad:OmitirPermisosEnDev` (`PermisoRequeridoAttribute.cs:61-79`).

---

## 4. Activación (simulación → real)

Precedentes: vista previa de la dolarización (`Controllers/ConversionMonedaController.cs:24-46,166-194`) y autorización de la
instalación en dólares con palabra escrita y declaración (`Controllers/CreditosDolaresController.cs:23-39`;
`Views/CreditosDolares/Index_tw.cshtml:89-104`).

1. **`GET /MercadoLibre/ModoReal`.** Evalúa los prerrequisitos (§5) y resume cuenta (nickname, `user_id`), flags, notificaciones
   a reencolar, lotes `Simulado` y órdenes operativas simuladas sin liquidar. Lleva el `RowVersion` en base64, como
   `GuardarRevaluacion` (`ConversionMonedaController.cs:99-112,196-203`).
2. **Formulario.** Motivo (5 a 300 caracteres), declaraciones O1-O4 y «Para confirmar, escribí MODO REAL». El botón queda
   deshabilitado con bloqueos, con el motivo escrito.
3. **Diálogo.** El confirmador global `<dialog>` (`data-confirm`, `data-confirm-title`, `data-confirm-label`;
   `wwwroot/js/csp-actions.js:7-10`) repite el resumen, en tono de peligro y con el foco en «Cancelar»
   (`wwwroot/js/shared-ui.js:68-71,110-112`; `docs/ui/ERP-UI-STANDARD.md:159-166`). Con `data-prevent-double-submit`.
4. **`POST /MercadoLibre/ActivarModoReal`.** Valida frase, motivo y declaraciones, vuelve a evaluar todos los prerrequisitos
   automáticos y aplica el cambio (§6). Si falla, vuelve a la vista previa con el motivo conservado (`ConversionMonedaController.cs:188-193`).

El servidor exige la frase y el `RowVersion` de la vista previa; el diálogo es la segunda barrera. El ERP no pedía la contraseña
fuera del ingreso (`Areas/Identity/Pages/Account/Login.cshtml.cs:224-225`). **Implementado (D3):** activar pide siempre la contraseña
del usuario (`type=password`, `autocomplete=current-password`) y la verifica con `UserManager.CheckPasswordAsync` respetando el
bloqueo de Identity: un error cuenta como intento fallido (`AccessFailedAsync`), un acierto reinicia la cuenta y un usuario bloqueado
no activa (el aviso de bloqueo se muestra solo con la contraseña correcta, como el ingreso, R-D4). La contraseña nunca se registra ni
vuelve a la vista. Volver a simulación no la pide.

---

## 5. Prerrequisitos

Evaluador puro, como `ReglaInstalacionDolares.Evaluar` (`InstalacionDolares.cs:89-105`).

| # | Bloquea | Fuente |
|---|---|---|
| P1 | Credenciales de la aplicación cargadas | `Helpers/MercadoLibreOptions.cs:45-48` |
| P2 | Cuenta de la configuración activa y con tokens | `Models/Entities/MercadoLibreAccount.cs:34-56` |
| P3 | Prueba de conexión correcta en los últimos 60 min (D5); «Probar conexión» solo lee y exige `connect` | `MercadoLibreAccount.cs:61-66`; `MercadoLibreController.cs:222-223` |
| P4 | `SyncAutomaticaStock` y `SyncAutomaticaPrecio` apagados: si no, la primera notificación `items` empuja real | `MercadoLibreWebhookProcessor.cs:284-299`; runbook §6 y §10 |
| P5 | El estado vigente es simulación | §6 |
| P6 | Sin órdenes operativas simuladas **con venta** y sin liquidar (sale de A2 por D6, ver abajo) | `Services/MercadoLibreOrderService.cs:1017-1019,1385-1386` |

| # | Advierte (hay que marcarla leída; D6) |
|---|---|
| A1 | `PermitirPublicacionDesdeErp` encendido: no depende del flag, pero el runbook lo pide apagado el primer día |
| A2 | Órdenes operativas simuladas **sin venta** y sin liquidar: en real se pueden ignorar, pero si se les crea la venta ya no se liquidan |
| A3 | Lotes `Simulado`: en real piden `confirmarReal` (`Services/MercadoLibrePriceBatchService.cs:222-248`) |
| A4 | `MercadoLibre:Webhook:Enabled` apagado: sin procesamiento ni reencolado (`Helpers/MercadoLibreWebhookSwitch.cs:10`) |
| A5 | Ninguna notificación de la cuenta en 7 días: señal de que el webhook no llega |
| A6 | Más de una cuenta activa; cantidad de notificaciones a reencolar (informativa) |

**Justificación de D6 (una por una, con el código):**

- **A1 queda como advertencia.** Publicar un borrador en real depende de la casilla «Publicación REAL» (`confirmarReal`), de
  `PermitirPublicacionDesdeErp` y de la cuenta, no de `ModoSimulacion` (`Services/MercadoLibrePublicacionService.cs:376-409`): sin
  `confirmarReal` simula siempre, y con él publica aunque el modo sea simulación. Bloquear la activación por A1 no protegería nada que
  el modo controle; el riesgo real lo cubre el runbook (apagado el primer día) y la advertencia lo recuerda.
- **A2 se divide.** Una orden operativa simulada con venta interna y sin liquidar queda varada en modo real: liquidarla exige modo
  simulación (`MercadoLibreOrderService.cs:1017-1019`, «requiere ModoSimulacion=true») e ignorarla está prohibido para las que tienen
  venta (`MarcarIgnoradaAsync`, `MercadoLibreOrderService.cs:1385-1386`). Eso deja venta y stock locales sin cierre posible: pasa a
  **bloquear (P6)**. Las que no tienen venta sí se pueden ignorar en real, así que siguen como advertencia A2.
- **A4 queda como advertencia.** Con `MercadoLibre:Webhook:Enabled=false` el endpoint responde 404
  (`Controllers/MercadoLibreWebhookController.cs:46-47`) y el servicio en segundo plano no arranca
  (`Services/MercadoLibreWebhookBackgroundService.cs:37-41`): no se procesa ni se reencola nada, y por lo tanto tampoco se escribe
  en Mercado Libre por notificaciones. Es un arranque más conservador, no más riesgoso; la advertencia avisa que las notificaciones
  retenidas quedan en espera.

Declaraciones del operador, que quedan en la auditoría:

- O1. Copia de seguridad hecha (runbook §10).
- O2. El propietario autorizó operar en real con esta cuenta. No se exige «C5 aprobado»: C5 incluye ver entrar una pregunta, y eso
  solo pasa en modo real (`docs/cierre-final/aceptacion-propietario.md:108-117`).
- O3. Leyó los §5, §6 y §8 del runbook y la limitación de los packs de varias órdenes (§4, líneas 152-154).
- O4. Webhook configurado en Mercado Libre Developers con la dirección productiva (el ERP no puede verificarlo).

---

## 6. Concurrencia

**Activación, estricta** (un `SaveChanges`): leer con seguimiento la fila de menor `Id`; si ya está en real, no hacer nada (un
segundo POST es inocuo); fijar el `OriginalValue` del `RowVersion` con el de la vista previa, como
`Services/Moneda/ConversionMonetariaService.cs:208-228`; volver a evaluar, cambiar el flag y agregar la auditoría con
`AgregarEvento`, que se guarda junto con el cambio (`Services/Interfaces/ISeguridadAuditoriaService.cs:7-12`). Si la fila cambió:
«Otro usuario cambió la configuración de Mercado Libre mientras confirmabas. No se activó nada: revisá la vista previa.»

Evaluar los prerrequisitos y guardar ocurren en **una transacción serializable** (revisión de Codex ML-01): la versión de la fila solo
protege la configuración, y entre contar P6 y guardar otra sesión podía asignar una venta a una orden operativa simulada
(`CrearVentaInternaAsync`) o desconectar la cuenta (P2). Con `Serializable`, las lecturas de P1-P6 toman locks de rango hasta el commit
(también con `READ_COMMITTED_SNAPSHOT`, que solo cambia `READ COMMITTED`): o la otra sesión confirmó antes y la activación la ve y se
rechaza, o espera a que la activación termine y ocurre ya en modo real. En SQL Server la fila de configuración se toma primero con
`UPDLOCK, HOLDLOCK, ROWLOCK`, como `VentaConcurrencia.BloquearYObtenerEstadoAsync`, para que dos activaciones (o activación y Guardar) se
ordenen en vez de interbloquearse. Un interbloqueo o un conflicto de snapshot que igual ocurra se reconoce con
`VentaConcurrencia.EsCarreraConOtraOperacion`, se audita como rechazo y muestra el mismo aviso de concurrencia, nunca un 500.

**Reversión, tolerante:** sin `RowVersion`, para que un formulario viejo no trabe el botón de pánico. `ExecuteUpdateAsync` con
`WHERE Id = @id AND ModoSimulacion = 0` en una transacción con su evento, como el reencolado (`MercadoLibreWebhookProcessor.cs:374-382`).
Con 0 filas: «Ya estaba en modo simulación.»

**Puerta única:** un guard en `SaveChanges` rechaza cambiar el flag salvo con un flag del contexto que fija solo el servicio nuevo,
y acepta las altas con `true`, como `CreditosDolaresSaveGuard` (`Data/CreditosDolaresSaveGuard.cs:83-100`;
`Data/AppDbContext.cs:3753-3758`). Para `ExecuteUpdate`, una prueba de arquitectura por texto
(`TheBuryProyect.Tests/Architecture/CreditosDolarizadosArquitecturaTests.cs:212`). `GuardarAsync` debe convertir la
`DbUpdateConcurrencyException` en un mensaje: hoy daría un 500. El guard también cubre una entidad desconectada (`AsNoTracking` +
`Update()`, o `Attach()` + `IsModified`), donde el valor original es el actual: si el flag figura modificado y no cambió en memoria, lo
compara con el valor de la base (`GetDatabaseValues`/`GetDatabaseValuesAsync`, este último en `SaveChangesAsync`) (ML-02).

**Lo que queda en vuelo (ML-01 b):** `CrearVentaInternaAsync` no mira el modo, así que una orden operativa simulada puede recibir su
venta ya en real (por ejemplo una A2 que alguien convierte después de activar). La liquidación (`RegistrarLiquidacionAsync`) lee el
modo antes de su transacción: si leyó simulación, termina `Liquidada` y la orden queda resuelta; si leyó real, la rechaza. Ignorar no
mira el modo y rechaza las órdenes con venta. Bloquear la venta en real cambiaría una regla de negocio, así que en su lugar la orden
varada se **detecta**: en real, `ContarOrdenesSimuladasSinResolverAsync` (la misma consulta que P6) alimenta un aviso en la tarjeta
«Modo de operación» y una alerta del Panel, con el camino de salida (volver a simulación, liquidar y volver a activar).

---

## 7. Auditoría

Sin estructuras nuevas:

- **`SeguridadEventosAuditoria`** (`AgregarEvento`, mismo guardado): módulo `mercadolibre`, acción `ActivarModoReal` o
  `VolverASimulacion`. Usuario, fecha UTC e IP los pone el servicio (`Services/SeguridadAuditoriaService.cs:24-34`). Detalle (hasta
  1000 caracteres): de qué a qué, motivo, cuenta, P1-P5, advertencias aceptadas, O1-O4 y navegador (`GetUserAgent`).
- **Rechazos:** `RegistrarEventoAsync` aparte, acción `ActivarModoRealRechazado`.
- **`MercadoLibreSyncLogs`:** línea `CambioModo` con `Exito = true`. Los rechazos no van acá: el Dashboard muestra el último
  `Exito = false` como «Último error API/sync» (`MercadoLibreDashboardService.cs:96-101`).
- Historial desde la auditoría, como `InstalacionDolares.cs:256-261`. La sesión no se registra: el ERP no la guarda.

---

## 8. Reversión (real → simulación)

- **Siempre permitida:** sin prerrequisitos; funciona con la cuenta desconectada, el token vencido o Mercado Libre caído.
- **Menos fricción:** motivo (D7) y un diálogo en tono `primary`, sin frase.
- **Inmediata** para lo que empiece después; lo que ya leyó `false` (una pasada de webhooks, un sync, un lote) termina así.
- **Auditada** como la activación. Reemplaza la operación «sobre la base» del runbook §7.
- **No deshace** lo enviado a Mercado Libre: precios, stock, respuestas, mensajes y cambios de publicaciones.
- **Lotes reales:** revertirlos exige modo real (`MercadoLibrePriceBatchService.cs:302-303`). Si el problema es un lote,
  revertirlo antes. El diálogo avisa si hay lotes reales aplicados en las últimas 24 h.

---

## 9. Efectos en webhooks y operaciones

| Elemento | Al pasar a real | Al volver a simulación |
|---|---|---|
| Preguntas y mensajes notificados | Se verifican; los descartados vuelven a la cola | Se descartan con la nota de simulación (`MercadoLibreQuestionService.cs:218-219`). Un reencolado procesado después vuelve a tenerla (`MercadoLibreWebhookProcessor.cs:111-113,206-218`) y regresa en la próxima activación: no se pierde nada retenido |
| Órdenes, publicaciones y envíos | Se leen de la API, como antes | Igual |
| Sync por `items`; lotes de precio | Bloqueada por P4; un lote `Simulado` pide `confirmarReal` y uno aplicado en simulación no se reaplica | Simulados |
| Preguntas y mensajes simulados locales | Nunca se envían (`MercadoLibreQuestionService.cs:176-180`) | — |
| Órdenes operativas simuladas | No se liquidan (A2) | Se liquidan |

---

## 10. Interfaz

- **Configuración:** tarjeta «Modo de operación» junto a «Publicación real» (`Views/MercadoLibre1/Configuracion.cshtml:25-28`),
  fuera del formulario de Guardar: pill con texto («Modo real desde dd/MM HH:mm, por X»), botón e historial plegable. Sin permiso,
  solo el estado y la explicación (`docs/ui/ERP-UI-STANDARD.md:134`).
- **Vista previa:** P, A y O con su estado en texto, motivo, frase y botón; revisada a 320, 768, 1024 y 1440 px.
- **Dashboard:** el chip pasa a «Modo: Simulación / Real» y la alerta enlaza al control. Chip en el encabezado del módulo: D10.

---

## 11. Plan de pruebas

- **Unitarias** (SQLite, `TheBuryProyect.Tests/Unit/MercadoLibre/`): cada P bloquea y cada A advierte; sin frase, motivo,
  declaración o permiso no cambia nada y queda el rechazo; activar dos veces no repite; flag, evento y línea se guardan juntos;
  revertir funciona con la cuenta inactiva; el guard frena a `GuardarAsync`; prueba de arquitectura.
- **HTTP** (`CustomWebApplicationFactory`): 403 sin el permiso, también Administrador; SuperAdmin pasa; antiforgery. Actualizar
  el inventario de acciones mutantes y la matriz de permisos.
- **SQL Server** (`TheBuryProyect.Tests/Concurrency/`): dos activaciones con el mismo `RowVersion` dejan una y un evento;
  activación contra reversión y contra Guardar terminan coherentes y sin 500; una venta sin confirmar antes de contar P6 hace esperar
  a la activación, que se rechaza por P6; una activación detenida después de contar P6 hace esperar a la venta, que queda avisada en
  real; un Guardar abierto antes de volver a simulación se rechaza (en SQLite el `ExecuteUpdate` no rota el `RowVersion`). Corre en
  `fin-dev-sqlserver.yml` con `READ_COMMITTED_SNAPSHOT` en OFF y en ON.
- **E2E:** harness sin app, como `e2e-js/mercadolibre-ui2.spec.js` (foco en «Cancelar», Escape no envía, un solo POST), en
  `e2e-js/expected-tests.json`; con la app y la API simulada, en las cuatro viewports. Nunca con una cuenta real.

---

## 12. Riesgos

- Lo que ya estaba corriendo termina con el valor anterior (una pasada). Todo SuperAdmin pasa el atributo (auditoría, D9).
- Volver a simulación impide revertir un lote real (§8); las órdenes operativas simuladas quedan varadas (A2). Si una recibe su venta
  en real, el aviso de órdenes simuladas sin resolver lo muestra (§6).
- La activación serializable toma locks de rango sobre órdenes, cuentas, lotes y notificaciones mientras dura (milisegundos): una
  importación o un webhook que escriba esas tablas en ese momento espera, o pierde un interbloqueo y reintenta según su propio flujo.
- El reencolado gasta lecturas de la API (hasta 90 días de notificaciones), ya acotado. Responder un pack de varias órdenes (O3).
- El runbook §5 atribuye la publicación real a este flag: corregirlo. La fila única no tiene restricción: usar la de menor `Id`.

---

## 13. Decisiones del propietario (resueltas)

- **D1.** Volver a simulación acepta `realmode` **o** `mercadolibre.config` (`AccionAlternativa`); activar, solo `realmode`.
- **D2.** Acción nueva `realmode`, por defecto solo SuperAdmin: Administrador la tiene excluida (`exceptoAcciones`). Sin exigir además
  el rol; el servicio vuelve a verificar el permiso con `HasPermission`.
- **D3.** Activar pide **siempre** la contraseña, con el bloqueo de Identity (ver §4). Volver a simulación no la pide.
- **D4.** Frase fija «MODO REAL». El diálogo y la declaración O2 muestran el nickname y el `user_id` de la cuenta.
- **D5.** Prueba de conexión válida por 60 minutos (y no más de 5 minutos en el futuro, por relojes desfasados).
- **D6.** A1 y A4 siguen como advertencias; A2 se divide y la parte «con venta» pasa a bloquear como P6 (justificación en el §5).
- **D7.** Volver a simulación exige un motivo de al menos 5 caracteres (máximo 300, igual que al activar).
- **D8.** Historial desde la auditoría de seguridad, sin migración.
- **D9.** Se avisa a los SuperAdmin en cada cambio (notificación de prioridad alta con enlace a la tarjeta); si el aviso falla, el
  cambio ya guardado no se deshace.
- **D10.** Chip «Modo: Simulación / Real» en el encabezado de todo el módulo, además del Panel.
- **D11.** Guardar lleva el `RowVersion`: si otro usuario cambió la configuración (incluido el modo) no pisa nada y avisa, sin 500.

---

## 14. Implementación (tanda `task/ml-control-modo-real`)

- **Permiso:** `Data/Seeds/RolesPermisosSeeder.cs` (acción `realmode` y excepción de Administrador).
- **Servicio:** `Services/MercadoLibreModoService.cs` con `Services/Interfaces/IMercadoLibreModoService.cs`: la regla pura
  `ReglaModoRealMercadoLibre` (P1-P6, A1-A6), la vista previa, la activación estricta (permiso, frase, motivo, O1-O4, versión,
  contraseña, prerrequisitos y advertencias leídas; evaluación, flag, evento y línea `CambioModo` en una transacción serializable), la reversión tolerante
  (`ExecuteUpdate … WHERE ModoSimulacion = 0` en una transacción con su evento), el historial y los avisos. No recibe el cliente de la API.
- **Puerta única:** `Data/MercadoLibreModoSaveGuard.cs`, llamado desde las dos sobrecargas de guardado de `Data/AppDbContext.cs`
  (flag `CambioModoMercadoLibrePermitido`, que fija solo el servicio). Prueba de arquitectura:
  `TheBuryProyect.Tests/Architecture/MercadoLibreModoArquitecturaTests.cs` (llave del guard, `ExecuteUpdate` y SQL crudo sobre el modo).
- **Controlador:** `GET ModoReal`, `POST ActivarModoReal` y `POST VolverASimulacion` con antiforgery en `Controllers/MercadoLibreController.cs`.
- **Guardar (D11):** `RowVersion` en `ViewModels/MercadoLibreConfiguracionViewModel.cs` y en el formulario; `MercadoLibreConfiguracionService`
  compara la versión y convierte `DbUpdateConcurrencyException` (o un interbloqueo) en un mensaje.
- **Interfaz:** `Views/MercadoLibre1/_MlModoOperacion.cshtml` (tarjeta en Configuración, fuera del formulario de Guardar),
  `ModoReal.cshtml` (vista previa y formulario), `_MlVolverSimulacion.cshtml` (reversión), chip en `_MercadoLibre1Layout.cshtml` y en
  `Dashboard.cshtml`, alerta del Panel que enlaza al control, aviso de órdenes simuladas sin resolver en la tarjeta y en el Panel
  (`MercadoLibreDashboardService`), estilos en `wwwroot/css/mercadolibre1-module.css`.
- **Pruebas:** `Unit/MercadoLibre/MercadoLibreModoServiceTests.cs`, `Integration/MercadoLibreModoRealHttpTests.cs` (API de Mercado Libre
  reemplazada por un manejador que falla ante cualquier pedido), `Concurrency/MercadoLibreModoSqlServerTests.cs` (con el gate
  `QA_RELEASE_TURNO` + `QA_FIN_CONC_SQL`, paso propio en `.github/workflows/fin-dev-sqlserver.yml`), `e2e-js/mercadolibre-modo-real.spec.js`, inventario de acciones mutantes, matriz de permisos
  y perfiles por rol.
- **Documentación:** runbook §4, §5, §7 y §10; `docs/permisos-matriz-roles.md`; C5 de `docs/cierre-final/aceptacion-propietario.md`.

Sin migración ni cambios en webhooks, reencolado, publicación, precios u órdenes.
