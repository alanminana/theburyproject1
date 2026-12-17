# Mercado Libre — Control del modo real (diseño, sin implementar)

> Diseño para el propietario, 2026-12-17, sobre `main` 799e8f0a. Sin cambios de código, migraciones, vistas, pruebas ni
> configuración; ninguna cuenta conectada ni nada activado. «Runbook» = [mercadolibre-produccion.md](mercadolibre-produccion.md).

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

El servidor exige la frase y el `RowVersion` de la vista previa; el diálogo es la segunda barrera. El ERP no pide la contraseña
fuera del ingreso (`Areas/Identity/Pages/Account/Login.cshtml.cs:224-225`): la reautenticación queda como opción (D3).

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

| # | Advierte (hay que marcarla leída; D6) |
|---|---|
| A1 | `PermitirPublicacionDesdeErp` encendido: no depende del flag, pero el runbook lo pide apagado el primer día |
| A2 | Órdenes operativas simuladas sin liquidar: en real ya no se liquidan (`Services/MercadoLibreOrderService.cs:1016-1018`) |
| A3 | Lotes `Simulado`: en real piden `confirmarReal` (`Services/MercadoLibrePriceBatchService.cs:222-248`) |
| A4 | `MercadoLibre:Webhook:Enabled` apagado: sin procesamiento ni reencolado (`Helpers/MercadoLibreWebhookSwitch.cs:10`) |
| A5 | Ninguna notificación de la cuenta en 7 días: señal de que el webhook no llega |
| A6 | Más de una cuenta activa; cantidad de notificaciones a reencolar (informativa) |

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

**Reversión, tolerante:** sin `RowVersion`, para que un formulario viejo no trabe el botón de pánico. `ExecuteUpdateAsync` con
`WHERE Id = @id AND ModoSimulacion = 0` en una transacción con su evento, como el reencolado (`MercadoLibreWebhookProcessor.cs:374-382`).
Con 0 filas: «Ya estaba en modo simulación.»

**Puerta única:** un guard en `SaveChanges` rechaza cambiar el flag salvo con un flag del contexto que fija solo el servicio nuevo,
y acepta las altas con `true`, como `CreditosDolaresSaveGuard` (`Data/CreditosDolaresSaveGuard.cs:83-100`;
`Data/AppDbContext.cs:3753-3758`). Para `ExecuteUpdate`, una prueba de arquitectura por texto
(`TheBuryProyect.Tests/Architecture/CreditosDolarizadosArquitecturaTests.cs:212`). `GuardarAsync` debe convertir la
`DbUpdateConcurrencyException` en un mensaje: hoy daría un 500.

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
  activación contra reversión y contra Guardar terminan coherentes y sin 500.
- **E2E:** harness sin app, como `e2e-js/mercadolibre-ui2.spec.js` (foco en «Cancelar», Escape no envía, un solo POST), en
  `e2e-js/expected-tests.json`; con la app y la API simulada, en las cuatro viewports. Nunca con una cuenta real.

---

## 12. Riesgos

- Lo que ya estaba corriendo termina con el valor anterior (una pasada). Todo SuperAdmin pasa el atributo (auditoría, D9).
- Volver a simulación impide revertir un lote real (§8); las órdenes operativas simuladas quedan varadas (A2).
- El reencolado gasta lecturas de la API (hasta 90 días de notificaciones), ya acotado. Responder un pack de varias órdenes (O3).
- El runbook §5 atribuye la publicación real a este flag: corregirlo. La fila única no tiene restricción: usar la de menor `Id`.

---

## 13. Decisiones abiertas para el propietario

- **D1.** ¿La reversión admite también `mercadolibre.config` o solo `realmode`?
- **D2.** ¿Solo SuperAdmin por defecto (propuesto)? ¿Exigir además el rol, como `moneda.activate`?
- **D3.** ¿Pedir la contraseña al activar? Habría que construirlo.
- **D4.** Frase fija «MODO REAL» (propuesto) o el nickname de la cuenta.
- **D5.** Ventana de la prueba de conexión: 60 min (propuesto).
- **D6.** ¿A1, A2 o A4 pasan a bloquear?
- **D7.** ¿Motivo obligatorio para volver a simulación? Propuesto: sí, mínimo 5 caracteres.
- **D8.** Historial desde la auditoría (propuesto, sin migración) o columnas propias (con migración).
- **D9.** ¿Avisar a los SuperAdmin en cada cambio? Precedente: `ConversionMonetariaService.cs:190-206`.
- **D10.** ¿Chip del modo en todo el módulo?
- **D11.** ¿Llevar el `RowVersion` también al formulario de Guardar?

---

## 14. Estimación por archivo (no implementada)

- `Data/Seeds/RolesPermisosSeeder.cs`: acción `realmode` y excepción para Administrador.
- Nuevos: `Services/MercadoLibreModoService.cs` con su interfaz (~300 líneas), `Data/MercadoLibreModoSaveGuard.cs`,
  `ViewModels/MercadoLibreModoViewModels.cs`, `Views/MercadoLibre1/ModoReal.cshtml`.
- `Data/AppDbContext.cs` (flag y guard), `Program.cs` (registro), `Controllers/MercadoLibreController.cs` (tres acciones y
  concurrencia en Guardar), `Services/MercadoLibreConfiguracionService.cs` (concurrencia y comentario de las líneas 178-181).
- `Views/MercadoLibre1/Configuracion.cshtml`, `Dashboard.cshtml` y `Services/MercadoLibreDashboardService.cs`: tarjeta, chip y alerta.
- Pruebas del §11. Documentación: runbook §5, §7 y §10, `docs/permisos-matriz-roles.md` y C5 de `docs/cierre-final/aceptacion-propietario.md`.

Sin migración ni cambios en webhooks, reencolado, publicación, precios u órdenes.
