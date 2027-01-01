# Matriz de permisos y roles (H2-B2 / P5)

Generada por reflexión sobre `main` 81ca0839 (tests `MatrizPermisosGeneradorTests` y `AutorizacionMatrizPorRolHttpTests`). Regenerar con las variables `BURY_MATRIZ_PERMISOS_OUT` y `BURY_MATRIZ_PERMISOS_ROLES_OUT` (ver el test). Los filtros de clase y de método **se acumulan (AND)**; `SuperAdmin` pasa todo `[PermisoRequerido]`.

## 1. Resultado de la verificación

- 610 acciones inventariadas (sección 5 regenerada el 2026-12-13 sobre `task/estabilizacion-integral`; la primera versión tenía 517). Ninguna acción de negocio queda sin `[PermisoRequerido]`/`[Authorize(Roles)]` salvo las de la sección 3 (por diseño).
- Verificación HTTP: para cada rol (Administrador, Gerente, Vendedor, Cajero, Repositor, Tecnico, Contador, un rol sin permisos y un rol con solo `*.view*`) se enviaron TODAS las acciones que sus permisos sembrados no cubren: todas responden 403/AccessDenied (`AutorizacionMatrizPorRolHttpTests`).
- Contrato: toda acción mutante (POST/PUT/PATCH/DELETE) exige un permiso que no sea de lectura, salvo la lista de la sección 3 (`AccionesMutantesTodosLosControllersContractTests`).
- Defecto corregido: `AlertaStock/{Resolver,Ignorar,MarcarEnProceso,GenerarAlertas}` solo exigían `stock.viewalerts` (permiso de lectura). Ahora exigen además `stock.adjust` y los botones se ocultan sin él. Ningún rol de sistema pierde acceso (solo Administrador, Gerente y Repositor tenían `viewalerts`, y los tres tienen `stock.adjust`). Roles personalizados con `viewalerts` sin `adjust` pasan a solo lectura: **decisión pendiente** si negocio prefiere un permiso propio (`stock.managealerts`) en vez de reutilizar `adjust`.

- Conciliación H9-M6 (barrido dinámico contra la app real en un clon, 10 identidades): la sección 5 se genera por **nombre de método**, pero 13 acciones se enrutan por `[ActionName]` (`*Controller.DeleteConfirmed` -> `/X/Delete` en 9 controllers; `Venta.AutorizarConfirmed/CancelarConfirmed/RechazarConfirmed` -> `Autorizar/Cancelar/Rechazar`; `Catalogo.AplicarCambioPrecioDirectoJson` comparte nombre `AplicarCambioPrecioDirecto` con la variante de formulario y se distingue por `[Consumes]`). Un parser que arme `/{Controller}/{Método}` no las resuelve (404) y las deja "no cubiertas". `VentaApi.NotasCreditoCliente` (GET) es posterior a la generación y falta en la sección 5. El test `AutorizacionMatrizPorRolHttpTests` parte de los descriptores del runtime y sí las cubre (test `ElDescubrimiento_IncluyeLasAccionesConActionNameDistintoDelMetodo`). Resultado del barrido: 0 defectos Medios o superiores.

- Tanda de permisos de dólares (2026-12-19, `task/dolar-permisos-integral`): se retiró `CreditosDolaresController` (la configuración de créditos en dólares pasó a `ConfiguracionPago/CreditosDolares{Global,Plan,Condiciones}`, con `configuracion.update`) y se agregaron `caja.dolares` (operar dólares billete) y `ventas.pactardolares` (pactar venta o presupuesto en dólares), sembrados solo en SuperAdmin. `CajaDolares/Descartar` no exige `caja.dolares`: quien cierra la caja siempre puede resolver un cobro pendiente. Las filas de `CajaDolares` y `ConfiguracionPago` de la sección 5 salen del generador sobre esa rama. Detalle: `docs/dolarizacion/permisos-y-configuracion.md`.

- Tanda de cierre funcional (2026-12-22, `task/cierre-funcional`, CFG-UX-01): se retiraron cinco acciones de `ConfiguracionPago` sin consumidores (`ListarTarjetasGlobales`, `ObtenerTarjetaGlobal`, `GetTarjetaConfig`, `CalcularCuotas` y el POST `EliminarTarjetaGlobal`; responden 404, `RutasSinVistaRetiradasHttpTests`). Ningún permiso cambia: la pantalla quita tarjetas con `CambiarEstadoTarjetaGlobal` y las cuotas de una venta con tarjeta se calculan en `VentaApi/CalcularCuotasTarjeta`.
- Tanda de cierre funcional (2026-12-23, VTA-UX-01): `Devolucion/CambioDiferencia` (GET, solo lectura) calcula la diferencia de precio de un cambio por otro producto para el diálogo de completar. Pide el mismo permiso que completarlo (`devoluciones.complete`) y no `ventas.view`: quien completa cambios sin ver ventas también ve la diferencia. Cobrarla o devolver el saldo sigue dentro de `Completar` (POST), que no cambia de permiso.
- Tanda de cierre funcional (2026-12-23, CRE-UX-01): nueva página `VencimientoCreditos` (Configuración › Créditos y mora › «Ventas a crédito sin confirmar»). El GET muestra el plazo, si el vencimiento automático está encendido en la instalación y la simulación de solo lectura, con `configuracion.view`; el POST guarda el plazo y pide además `configuracion.update`, con antiforgery. No hay acción para vencer a mano. Roles sembrados sin cambios.

- Importación de maestros y Calidad de datos (2026-12-24, `task/importacion-maestros`): módulo nuevo `calidaddatos` con `view` (ver la pantalla, Configuración › Datos y documentos › «Calidad de datos»), `revalidate` («Revisar todos», POST `Revisar`), `export` (GET `Exportar`, la lista en CSV) y `correct` (GET `Corregir` y `Correccion`, POST `Corregir`, `Aplicar` y `Descartar`, todos con antiforgery). Cada pestaña (y su descarga) exige además ver ese maestro (`clientes.view`, `proveedores.view`, `productos.view`, `categorias.view` o `marcas.view`), porque la lista muestra nombres, documentos y CUIT; sin ninguno, la pantalla da 403. La planilla para corregir exige además el permiso de edición del maestro (`clientes.edit`, `proveedores.update`, `productos.update`, `categorias.update` o `marcas.update`), y cambiar costos o precios, `precios.apply`. Sembrados solo en SuperAdmin y Administrador; a otros roles se les asignan en Seguridad. Una vista previa es de quien la subió: otro usuario recibe 404.
- Localidades oficiales (2026-12-28, `task/localidades-oficiales`, Q-44): dos POST nuevos en `CalidadDatos`, con antiforgery y sin permisos nuevos. `CorregirLocalidades` prepara la corrección automática con la lista oficial y pide `calidaddatos.correct` más `clientes.edit` (como la planilla de clientes); la vista previa, Aplicar y Descartar son las de siempre. `ActualizarLocalidades` descarga la lista y pide `calidaddatos.revalidate` («Revisar todos»). `LocalidadesApi/Buscar` (GET) es solo con sesión (sección 3). Roles sembrados sin cambios.
- Reevaluación de Configuración (2026-12-31, Bloque B, `task/config-b-varios`): se retiraron dos acciones sin consumidores en vistas, JavaScript, pruebas de navegador ni scripts: `ConfiguracionMoraController` entero (solo tenía el GET JSON `GetConfiguracion`, con `configuracion.managepunitorio`) y el POST `Mora/GuardarConfiguracion` (formulario legado sin pantalla; la configuración vigente se guarda con `Mora/GuardarConfiguracionExpandida`, `mora.config`). Las dos responden 404. Ningún permiso cambia: `configuracion.managepunitorio` y `mora.config` siguen en uso.

## 2. Roles de sistema (permisos sembrados)

Regenerada el 2026-12-13 con `BURY_MATRIZ_PERMISOS_ROLES_OUT`; P6 (2026-12-25) ajustó a mano las filas `clientes` y `documentos` del Vendedor. El seeder solo agrega: una base anterior puede conservar permisos que acá ya no figuran (por ejemplo `ventas.invoice` en Vendedor). `clientes.edit` y `clientes.update` valen lo mismo (`PermissionAliasHelper`). La sección 5 sigue siendo la de `81ca0839`: le faltan las acciones agregadas después y `Venta/Confirmar` hoy exige `ventas.confirm`.

| Módulo | SuperAdmin | Administrador | Gerente | Vendedor | Cajero | Repositor | Tecnico | Contador |
|---|---|---|---|---|---|---|---|---|
| `acciones` (4) | todo | todo | - | - | - | - | - | - |
| `autorizaciones` (4) | todo | todo | todo | - | - | - | - | - |
| `caja` (9) | todo | todo salvo `dolares` | - | - | close, history, movements, open, view | - | - | - |
| `calidaddatos` (4) | todo | todo | - | - | - | - | - | - |
| `categorias` (4) | todo | todo | - | view | - | - | - | - |
| `cheques` (6) | todo | todo | - | - | - | - | - | - |
| `clientes` (13) | todo | todo | configurecredit, consultbcra, create, deletedocs, export, managecreditlimits, rejectdocs, update, uploaddocs, verifydocs, view, viewdocs | create, update, uploaddocs, view, viewdocs | view | - | - | view |
| `cobranzas` (6) | todo | todo | todo | - | payinstallment, view, viewalerts, viewarrears | - | - | view, viewalerts, viewarrears |
| `configuracion` (6) | todo | view, viewpunitorio | - | - | - | - | - | - |
| `cotizaciones` (5) | todo | todo | todo | convert, create, update, view | - | - | - | - |
| `creditos` (9) | todo | approve, configure, create, delete, reschedule, simulate, view, viewinstallments | approve, configure, create, delete, reschedule, simulate, view, viewinstallments | configure, view, viewinstallments | view | - | - | view, viewinstallments |
| `cuentasporpagar` (4) | todo | todo | - | - | - | - | - | view |
| `dashboard` (1) | todo | todo | todo | todo | todo | todo | todo | todo |
| `devoluciones` (5) | todo | todo | todo | - | - | view | todo | - |
| `documentos` (9) | todo | todo | cancel, generate, managerules, managetemplates, regeneratesigned, reprint, sign, view | generate, reprint, sign, view | reprint, view | - | - | - |
| `evaluacioncredito` (4) | todo | todo | todo | - | - | - | - | - |
| `garantias` (3) | todo | todo | todo | - | - | - | todo | - |
| `marcas` (4) | todo | todo | - | view | - | - | - | - |
| `mercadolibre` (7) | todo | config, connect, link, orders, sync, view | - | - | - | - | - | - |
| `modulos` (4) | todo | todo | - | - | - | - | - | - |
| `moneda` (5) | todo | updaterate, view | - | - | - | - | - | - |
| `mora` (3) | todo | todo | manage, view | - | view | - | - | view |
| `movimientos` (2) | todo | todo | todo | - | - | todo | - | - |
| `notascredito` (4) | todo | todo | apply, cancel, view | - | - | - | view | - |
| `notificaciones` (3) | todo | todo | todo | todo | todo | todo | todo | todo |
| `ordenescompra` (5) | todo | todo | todo | - | - | - | - | view |
| `precios` (9) | todo | todo | apply, approve, history, revert, simulate, view | - | - | - | - | - |
| `productos` (6) | todo | todo | - | view | - | view | view | - |
| `proveedores` (4) | todo | todo | todo | - | - | - | - | view |
| `reportes` (7) | todo | todo | todo | - | - | - | - | todo |
| `rmas` (3) | todo | todo | todo | - | - | - | todo | - |
| `roles` (5) | todo | assignpermissions, create, update, view | - | - | - | - | - | - |
| `stock` (5) | todo | todo | todo | view | - | todo | view, viewkardex | - |
| `tesoreria` (2) | todo | todo | - | - | - | - | - | view |
| `tickets` (6) | todo | todo | changestatus, create, update, view | changestatus, create, update, view | changestatus, create, update, view | changestatus, create, update, view | changestatus, create, update, view | changestatus, create, update, view |
| `usuarios` (6) | todo | assignroles, create, resetpassword, update, view | - | - | - | - | - | - |
| `valoracionstock` (1) | todo | todo | - | - | - | - | - | todo |
| `ventas` (14) | todo | todo salvo `pactardolares` | authorize, cancel, confirm, create, delete, editdraft, export, invoice, reject, requestexception, update, view | create, editdraft, requestexception, view | confirm, invoice, view | - | - | view |

Administrador recibe todo menos `usuarios.delete, roles.delete, configuracion.update, configuracion.managepunitorio, configuracion.retroactivepunitorio, configuracion.recalcularscoringglobal, moneda.configure/activate/revalue, creditos.otorgardolarizado, mercadolibre.realmode`. Gerente, en los módulos que recibe en bloque, no recibe `ventas.discount`, `mora.config`, `precios.create/update/delete`, `clientes.delete`, `notascredito.linkfiscal`, `creditos.otorgardolarizado`. Resolver y eliminar tickets: solo SuperAdmin y Administrador. `ventas.discount` solo SuperAdmin hasta que se asigne a mano (decisión previa).

**DEF-01 (permisos documentales, 2026-12-15).** Verificar, rechazar y eliminar documentos de cliente ya no dependen de `clientes.edit`: exigen (además de `clientes.viewdocs` de la clase) `clientes.verifydocs` («Verificar documentos»: Verificar, VerificarTodos, VerificarBatch), `clientes.rejectdocs` («Rechazar documentos»: Rechazar, RechazarBatch) y `clientes.deletedocs` («Eliminar documentos»: Delete). Regenerar un documento emitido **Firmado** exige además de `documentos.generate` el permiso `documentos.regeneratesigned` («Regenerar firmados»); el control está en el motor documental (`DocumentoService.RegenerarAsync`), no solo en la vista, y regenerar uno no firmado sigue igual. Asignación inicial por equivalencia, para que nadie gane ni pierda acceso el día del cambio: quien tenía `clientes.update` (o `clientes.edit`) recibe los tres de documentos de cliente y quien tenía `documentos.generate` recibe «Regenerar firmados» (SuperAdmin y Administrador por el grant general, Gerente por el grant en bloque de `clientes` y su lista de `documentos`). Después cada rol se ajusta desde Seguridad > Roles. En una base existente se aplica con el script de la sección 6.

**P6 (decisión del propietario, cierre integral 2026-12-25).** El rol del sistema **Vendedor** no recibe `clientes.verifydocs`, `clientes.rejectdocs`, `clientes.deletedocs` ni `documentos.regeneratesigned` en una instalación nueva, aunque tenga `clientes.update` y `documentos.generate`: verificar, rechazar y eliminar documentos de cliente y regenerar firmados quedan para Gerente y Administrador. El sembrador y el script de la sección 6 excluyen al Vendedor de la equivalencia; los dos solo agregan, así que en una base donde el Vendedor ya los tiene no se le quitan (se ajusta desde Seguridad > Roles). Un rol propio creado desde Seguridad sigue recibiéndolos por equivalencia.

**Reemplazar un documento de cliente** (decisión del propietario, 2026-12-15) sube el nuevo y da de baja el anterior, así que exige `clientes.uploaddocs` **y** `clientes.deletedocs`. La acción `Upload` mantiene su atributo (`uploaddocs`); cuando la pantalla o el envío piden reemplazar (`replaceId`, o `ReemplazarExistente` con `DocumentoAReemplazarId`), el controlador exige además `deletedocs` y responde 403 sin guardar nada. Las vistas ofrecen «Reemplazar» con la misma regla. Una carga nueva sigue exigiendo solo `uploaddocs`. Ningún rol sembrado cambia: los que tienen `uploaddocs` también tienen `deletedocs`; un rol creado a mano con `uploaddocs` y sin `deletedocs` ya no puede reemplazar. El documento anterior sigue en la base, dado de baja y con quién y cuándo lo reemplazó.

**Modo real de Mercado Libre** (control del modo de operación, 2026-12-17; diseño en `docs/mercadolibre-control-modo-real-diseno.md`). Permiso nuevo `mercadolibre.realmode` («Activar o desactivar el modo real»): por defecto solo SuperAdmin; Administrador queda excluido y se asigna a mano desde Seguridad > Roles. Ver la vista previa (`ModoReal`) y activar (`ActivarModoReal`) exigen `realmode`; volver a simulación (`VolverASimulacion`) acepta `realmode` **o** `mercadolibre.config` (`AccionAlternativa`), para que quien administra el canal pueda frenarlo. El servicio vuelve a verificar el permiso aunque `Seguridad:OmitirPermisosEnDev` omita el atributo, y activar pide además la contraseña del usuario.

## 3. Acciones sin permiso granular (por diseño)

| Acción | Motivo |
|---|---|
| NotaRapidaApi.* (6) | notas personales: solo el dueño las ve y modifica (filtro por `UsuarioId` en cada consulta) |
| LocalidadesApi.Buscar (GET) | lista oficial de localidades (datos públicos del Estado, Q-44): solo sesión, porque la usan cliente, proveedor, venta, cotizador y «Completar datos del cliente». No escribe nada |
| Home.* (Index, Privacy, Error, Estado) | públicas |
| MercadoLibreWebhook.Recibir | webhook externo anónimo; Mercado Libre no firma: se procesa solo con el `user_id` de una cuenta propia activa y los eventos procesados se borran a los 90 días (OP-11) |
| Diagnostico.* (11) | `[Authorize(Roles=SuperAdmin)]` y 404 fuera de Development |
| Ticket.CambiarEstado | exige `tickets.changestatus` o `tickets.resolve` dentro del handler según el estado destino |
| CotizacionApi.Simular, VentaApi.CalcularTotalesVenta, Reporte.Ventas (POST) | solo `*.view`: cálculo/lectura, no persisten |
| Credito.Create/Edit (POST) | retirados: solo redirigen |

## 4. Permisos del catálogo sin ningún uso en servidor ni en vistas

Sembrados y asignables desde Seguridad > Roles, pero ningún `[PermisoRequerido]` ni `TienePermiso` los consulta (otorgarlos no concede nada; el riesgo es de confusión). **Decisión pendiente** (limpiar catálogo o implementar el control):

- `acciones`: create, delete, update
- `autorizaciones`: approve, reject, view
- `caja`: history
- `cheques`: cancel, create, delete, deposit, update (`view` se consulta desde DEF-008: «Cheques vigentes» en el detalle del proveedor)
- `clientes`: export
- `cobranzas`: viewalerts
- `cotizaciones`: update
- `creditos`: create, delete (sin uso desde que se retiró la baja de créditos, DEF-006), reschedule, simulate, viewinstallments
- `evaluacioncredito`: approve, evaluate, reject, view
- `garantias`: create, update, view
- `modulos`: create, delete, update
- `notascredito`: cancel
- `productos`: export
- `reportes`: arrears, margins, sales
- `rmas`: updatestatus, view
- `stock`: transfer, view, viewkardex
- `ventas`: export, requestexception

(`autorizaciones.*` y `cheques.*` pertenecen a circuitos retirados: ver `docs/autorizaciones-circuito-generico-retirado.md` y `docs/cheques-modulo-retirado.md`. Nota: `ventas.requestexception` figura asignado a Vendedor y no se consulta; `VentaService` indica que ya no alcanza para autorizar.)

## 5. Matriz acción → permiso efectivo

`C:` = permiso de clase, `M:` = de método (se exigen ambos). `-` = solo autenticación. `GET*` = sin atributo HTTP explícito (acepta cualquier verbo).


### AlertaStockController

| Acción | HTTP | Permisos | Auth |
|---|---|---|---|
| Criticos | GET* | C:stock.viewalerts | Authorize() |
| Details | GET* | C:stock.viewalerts | Authorize() |
| Estadisticas | GET* | C:stock.viewalerts | Authorize() |
| GenerarAlertas | POST | C:stock.viewalerts & M:stock.adjust | Authorize() |
| Ignorar | POST | C:stock.viewalerts & M:stock.adjust | Authorize() |
| Index | GET* | C:stock.viewalerts | Authorize() |
| MarcarEnProceso | POST | C:stock.viewalerts & M:stock.adjust | Authorize() |
| Pendientes | GET* | C:stock.viewalerts | Authorize() |
| PorProducto | GET* | C:stock.viewalerts | Authorize() |
| Resolver | POST | C:stock.viewalerts & M:stock.adjust | Authorize() |

### CajaController

| Acción | HTTP | Permisos | Auth |
|---|---|---|---|
| Abrir | GET* | C:caja.view & M:caja.open | Authorize() |
| Abrir | POST | C:caja.view & M:caja.open | Authorize() |
| AcreditarMovimiento | POST | C:caja.view & M:caja.edit | Authorize() |
| Cerrar | GET* | C:caja.view & M:caja.close | Authorize() |
| Cerrar | POST | C:caja.view & M:caja.close | Authorize() |
| Cheques | GET* | C:caja.view | Authorize() |
| Create | GET* | C:caja.view & M:caja.create | Authorize() |
| Create | POST | C:caja.view & M:caja.create | Authorize() |
| CreatePartial | GET* | C:caja.view & M:caja.create | Authorize() |
| Delete | POST | C:caja.view & M:caja.delete | Authorize() |
| DetallesApertura | GET* | C:caja.view | Authorize() |
| DetallesCierre | GET* | C:caja.view | Authorize() |
| Edit | GET* | C:caja.view & M:caja.update | Authorize() |
| Edit | POST | C:caja.view & M:caja.update | Authorize() |
| EditPartial | GET* | C:caja.view & M:caja.update | Authorize() |
| Historial | GET* | C:caja.view | Authorize() |
| Index | GET* | C:caja.view | Authorize() |
| RegistrarMovimiento | GET* | C:caja.view & M:caja.movements | Authorize() |
| RegistrarMovimiento | POST | C:caja.view & M:caja.movements | Authorize() |
| UltimoEfectivoCierre | GET | C:caja.view | Authorize() |

### CajaDolaresController

| Acción | HTTP | Permisos | Auth |
|---|---|---|---|
| AnularTraslado | POST | C:caja.view & M:caja.movements & M:caja.dolares | Authorize() |
| Declarar | POST | C:caja.view & M:caja.movements & M:caja.dolares | Authorize() |
| Descartar | POST | C:caja.view & M:caja.movements | Authorize() |
| Recibir | GET | C:caja.view & M:caja.movements & M:caja.dolares | Authorize() |
| Recibir | POST | C:caja.view & M:caja.movements & M:caja.dolares | Authorize() |
| RecibirTraslado | POST | C:caja.view & M:caja.movements & M:caja.dolares | Authorize() |
| RegistrarMovimiento | GET | C:caja.view & M:caja.movements & M:caja.dolares | Authorize() |
| RegistrarMovimiento | POST | C:caja.view & M:caja.movements & M:caja.dolares | Authorize() |
| Trasladar | GET | C:caja.view & M:caja.movements & M:caja.dolares | Authorize() |
| Trasladar | POST | C:caja.view & M:caja.movements & M:caja.dolares | Authorize() |

### CambiosPreciosController

| Acción | HTTP | Permisos | Auth |
|---|---|---|---|
| Aplicar | GET | C:precios.view & M:precios.apply | Authorize() |
| AplicarConfirmed | POST | C:precios.view & M:precios.apply | Authorize() |
| AplicarRapido | POST | C:precios.view & M:precios.apply | Authorize() |
| Aprobar | POST | C:precios.view & M:precios.approve | Authorize() |
| Autorizar | GET | C:precios.view & M:precios.approve | Authorize() |
| Cancelar | POST | C:precios.view & M:precios.approve | Authorize() |
| ExportarHistorial | GET | C:precios.view & M:precios.history | Authorize() |
| GetBatchParaRevertirApi | GET | C:precios.view & M:precios.revert | Authorize() |
| Historial | GET | C:precios.view | Authorize() |
| HistorialApi | GET | C:precios.view & M:precios.view | Authorize() |
| Index | GET* | C:precios.view & M:precios.view | Authorize() |
| Preview | GET | C:precios.view | Authorize() |
| Rechazar | POST | C:precios.view & M:precios.approve | Authorize() |
| Revertir | GET | C:precios.view & M:precios.revert | Authorize() |
| RevertirApi | POST | C:precios.view & M:precios.revert | Authorize() |
| RevertirConfirmed | POST | C:precios.view & M:precios.revert | Authorize() |
| RevertirPost | POST | C:precios.view & M:precios.revert | Authorize() |
| Simular | GET | C:precios.view & M:precios.simulate | Authorize() |
| Simular | POST | C:precios.view & M:precios.simulate | Authorize() |
| SimularCambioRapido | POST | C:precios.view & M:precios.simulate | Authorize() |
| SimularDesdeCatalogo | POST | C:precios.view & M:precios.simulate | Authorize() |

### CatalogoController

| Acción | HTTP | Permisos | Auth |
|---|---|---|---|
| AplicarCambioPrecioDirecto | POST | C:productos.view & M:precios.apply | Authorize() |
| AplicarCambioPrecioDirectoJson | POST | C:productos.view & M:precios.apply | Authorize() |
| AplicarCambioPrecios | POST | C:productos.view & M:precios.apply | Authorize() |
| DetalleCambioPrecio | GET | C:productos.view | Authorize() |
| HistorialCambiosPrecio | GET | C:productos.view | Authorize() |
| HistorialPrecioProductoApi | GET | C:productos.view & M:precios.view | Authorize() |
| Index | GET* | C:productos.view | Authorize() |
| Resumen | GET* | C:productos.view | Authorize() |
| RevertirCambioPrecio | POST | C:productos.view & M:precios.revert | Authorize() |
| RevertirCambioPrecioApi | POST | C:productos.view & M:precios.revert | Authorize() |
| SimularCambioPrecios | POST | C:productos.view & M:precios.simulate | Authorize() |
| ToggleDestacado | POST | C:productos.view & M:productos.update | Authorize() |

### CategoriaController

| Acción | HTTP | Permisos | Auth |
|---|---|---|---|
| CreateAjax | POST | C:categorias.view & M:categorias.create | Authorize() |
| DeleteConfirmed | POST | C:categorias.view & M:categorias.delete | Authorize() |
| EditAjax | POST | C:categorias.view & M:categorias.update | Authorize() |
| GetJson | GET | C:categorias.view & M:categorias.update | Authorize() |
| Index | GET* | C:categorias.view | Authorize() |

### ClienteController

| Acción | HTTP | Permisos | Auth |
|---|---|---|---|
| ActualizarBcra | POST | C:clientes.view & M:clientes.consultbcra | Authorize() |
| AsignarGarante | POST | C:clientes.view & M:clientes.edit | Authorize() |
| AsignarLimiteCredito | POST | C:clientes.view & M:clientes.managecreditlimits | Authorize() |
| AsignarNivelCreditoManual | POST | C:clientes.view & M:clientes.managecreditlimits | Authorize() |
| BuscarPosiblesGarantes | GET | C:clientes.view & M:clientes.view | Authorize() |
| Create | GET* | C:clientes.view & M:clientes.create | Authorize() |
| Create | POST | C:clientes.view & M:clientes.create | Authorize() |
| CreateAjax | POST | C:clientes.view & M:clientes.create | Authorize() |
| Delete | GET* | C:clientes.view & M:clientes.delete | Authorize() |
| DeleteConfirmed | POST | C:clientes.view & M:clientes.delete | Authorize() |
| Details | GET* | C:clientes.view | Authorize() |
| Edit | GET* | C:clientes.view & M:clientes.edit | Authorize() |
| Edit | POST | C:clientes.view & M:clientes.edit | Authorize() |
| EditAjax | POST | C:clientes.view & M:clientes.edit | Authorize() |
| Index | GET* | C:clientes.view | Authorize() |
| LimitesPorPuntajeGuardar | POST | C:clientes.view & M:clientes.managecreditlimits | Authorize() |
| LimitesPorPuntajePartial | GET | C:clientes.view | Authorize() |
| LimpiarNivelCreditoManual | POST | C:clientes.view & M:clientes.managecreditlimits | Authorize() |
| ModalCreate | GET | C:clientes.view | Authorize() |
| ModalEdit | GET | C:clientes.view | Authorize() |
| RecalcularAptitud | POST | C:clientes.view & M:clientes.edit | Authorize() |
| RecalcularPuntaje | POST | C:clientes.view & M:clientes.edit | Authorize() |
| RemoverGarante | POST | C:clientes.view & M:clientes.edit | Authorize() |

### ClienteDatosContractualesController

| Acción | HTTP | Permisos | Auth |
|---|---|---|---|
| Guardar | POST | M:clientes.edit | Authorize() |
| Obtener | GET | M:clientes.view | Authorize() |

### ClienteReferenciaController

| Acción | HTTP | Permisos | Auth |
|---|---|---|---|
| Baja | POST | C:clientes.view & M:clientes.edit | Authorize() |
| Crear | POST | C:clientes.view & M:clientes.edit | Authorize() |
| Editar | POST | C:clientes.view & M:clientes.edit | Authorize() |
| Lista | GET | C:clientes.view | Authorize() |
| Verificar | POST | C:clientes.view & M:clientes.edit | Authorize() |

### ConfiguracionClienteController

| Acción | HTTP | Permisos | Auth |
|---|---|---|---|
| Index | GET | C:configuracion.view | Authorize() |
| Index | POST | C:configuracion.view & M:configuracion.update | Authorize() |

### ConfiguracionContratoCreditoController

| Acción | HTTP | Permisos | Auth |
|---|---|---|---|
| Index | GET | C:configuracion.view | Authorize() |
| Index | POST | C:configuracion.view & M:configuracion.update | Authorize() |

### ConfiguracionMonedaController

| Acción | HTTP | Permisos | Auth |
|---|---|---|---|
| Actualizar | POST | C:moneda.view & M:moneda.updaterate | Authorize() |
| CargarManual | POST | C:moneda.view & M:moneda.updaterate | Authorize() |
| ConfirmarRechazada | POST | C:moneda.view & M:moneda.updaterate | Authorize() |
| FinalizarManual | POST | C:moneda.view & M:moneda.updaterate | Authorize() |
| GuardarConfiguracion | POST | C:moneda.view & M:moneda.configure | Authorize() |
| GuardarVueltoDolares | POST | C:moneda.view & M:moneda.configure | Authorize() |
| Index | GET | C:moneda.view | Authorize() |

### ConfiguracionPagoController

| Acción | HTTP | Permisos | Auth |
|---|---|---|---|
| CambiarEstadoPlanGlobal | POST | C:configuracion.view & M:configuracion.update | Authorize() |
| CambiarEstadoTarjetaGlobal | POST | C:configuracion.view & M:configuracion.update | Authorize() |
| CrearMedioPagoGlobal | POST | C:configuracion.view & M:configuracion.update | Authorize() |
| CrearPlanGlobal | POST | C:configuracion.view & M:configuracion.update | Authorize() |
| CrearTarjetaGlobal | POST | C:configuracion.view & M:configuracion.update | Authorize() |
| CrearVersionPunitorio | POST | C:configuracion.view & M:configuracion.managepunitorio & M:configuracion.viewpunitorio | Authorize() |
| CreditoPersonal | GET | C:configuracion.view | Authorize() |
| CreditoPersonal | POST | C:configuracion.view & M:configuracion.update | Authorize() |
| CreditosDolaresCondiciones | POST | C:configuracion.view & M:configuracion.update | Authorize() |
| CreditosDolaresGlobal | POST | C:configuracion.view & M:configuracion.update | Authorize() |
| CreditosDolaresPlan | POST | C:configuracion.view & M:configuracion.update | Authorize() |
| EditarMedioPagoGlobal | POST | C:configuracion.view & M:configuracion.update | Authorize() |
| EditarPlanGlobal | POST | C:configuracion.view & M:configuracion.update | Authorize() |
| EditarTarjetaGlobal | POST | C:configuracion.view & M:configuracion.update | Authorize() |
| EliminarMedioPagoGlobal | POST | C:configuracion.view & M:configuracion.update | Authorize() |
| Index | GET* | C:configuracion.view | Authorize() |
| MediosPago | GET* | C:configuracion.view | Authorize() |
| PreviewPunitorio | GET | C:configuracion.view & M:configuracion.viewpunitorio | Authorize() |
| PreviewRecargoCreditoPersonal | GET | C:configuracion.view | Authorize() |

### ConfiguracionRentabilidadController

| Acción | HTTP | Permisos | Auth |
|---|---|---|---|
| Index | GET | C:configuracion.view | Authorize() |
| Index | POST | C:configuracion.view & M:configuracion.update | Authorize() |

### ContratoVentaCreditoController

| Acción | HTTP | Permisos | Auth |
|---|---|---|---|
| Generar | POST | C:ventas.view & M:creditos.configure | Authorize() |
| Preparar | GET | C:ventas.view | Authorize() |
| Ver | GET | C:ventas.view | Authorize() |

### ConversionMonedaController

| Acción | HTTP | Permisos | Auth |
|---|---|---|---|
| Activar | POST | C:moneda.view & M:moneda.activate | Authorize() |
| AplicarCotizacion | POST | C:moneda.view & M:moneda.revalue | Authorize() |
| Detalle | GET | C:moneda.view | Authorize() |
| GuardarRevaluacion | POST | C:moneda.view & M:moneda.configure | Authorize() |
| Recuperar | GET | C:moneda.view & M:moneda.activate | Authorize() |
| Recuperar | POST | C:moneda.view & M:moneda.activate | Authorize() |
| Revertir | POST | C:moneda.view & M:moneda.activate | Authorize() |
| VistaPrevia | GET | C:moneda.view | Authorize() |

### CotizacionApiController

| Acción | HTTP | Permisos | Auth |
|---|---|---|---|
| AptitudCredito | GET | C:cotizaciones.view | Authorize() |
| Cancelar | POST | C:cotizaciones.view & M:cotizaciones.cancel | Authorize() |
| ConversionPreflight | POST | C:cotizaciones.view & M:cotizaciones.convert | Authorize() |
| ConversionPreview | POST | C:cotizaciones.view & M:cotizaciones.convert | Authorize() |
| Convertir | POST | C:cotizaciones.view & M:cotizaciones.convert | Authorize() |
| FacturaPreview | GET | C:cotizaciones.view & M:cotizaciones.convert | Authorize() |
| Guardar | POST | C:cotizaciones.view & M:cotizaciones.create | Authorize() |
| Simular | POST | C:cotizaciones.view | Authorize() |
| VencerExpiradas | POST | C:cotizaciones.view & M:cotizaciones.expire | Authorize() |

### CotizacionController

| Acción | HTTP | Permisos | Auth |
|---|---|---|---|
| BuscarClientes | GET | C:cotizaciones.view | Authorize() |
| BuscarProductos | GET | C:cotizaciones.view | Authorize() |
| DescargarPdf | GET | C:cotizaciones.view | Authorize() |
| Detalles | GET | C:cotizaciones.view | Authorize() |
| Imprimir | GET | C:cotizaciones.view | Authorize() |
| Index | GET | C:cotizaciones.view | Authorize() |
| Listado | GET | C:cotizaciones.view | Authorize() |
| ProductoResumen | GET | C:cotizaciones.view | Authorize() |

### CreditoController

| Acción | HTTP | Permisos | Auth |
|---|---|---|---|
| AdelantarCuota | GET | C:creditos.view & M:cobranzas.payinstallment | Authorize() |
| AdelantarCuota | POST | C:creditos.view & M:cobranzas.payinstallment | Authorize() |
| AnularPunitorioCuota | POST | C:creditos.view & M:cobranzas.revertfine | Authorize() |
| AplicarPunitorioCuota | POST | C:creditos.view & M:cobranzas.applyfine | Authorize() |
| Aprobar | POST | C:creditos.view & M:creditos.approve | Authorize() |
| Cancelar | POST | C:creditos.view & M:creditos.approve | Authorize() |
| ConfigurarVenta | GET | C:creditos.view & M:creditos.configure | Authorize() |
| ConfigurarVenta | POST | C:creditos.view & M:creditos.configure | Authorize() |
| Create | GET | C:creditos.view | Authorize() |
| Create | POST | C:creditos.view | Authorize() |
| CuotasVencidas | GET | C:creditos.view | Authorize() |
| Details | GET* | C:creditos.view | Authorize() |
| DetallePunitorioCuota | GET | C:creditos.view | Authorize() |
| DocumentoPruebaDolares | GET | C:creditos.view & M:documentos.view | Authorize() |
| Edit | GET | C:creditos.view | Authorize() |
| Edit | POST | C:creditos.view | Authorize() |
| Index | GET* | C:creditos.view | Authorize() |
| PagarCuota | GET | C:creditos.view & M:cobranzas.payinstallment | Authorize() |
| PagarCuota | POST | C:creditos.view & M:cobranzas.payinstallment | Authorize() |
| PanelCliente | GET | C:creditos.view | Authorize() |
| PreviewPagoMultiple | POST | C:creditos.view & M:cobranzas.payinstallment | Authorize() |
| PrevisualizarAdelanto | POST | C:creditos.view & M:cobranzas.payinstallment | Authorize() |
| PrevisualizarPagoCuota | POST | C:creditos.view & M:cobranzas.payinstallment | Authorize() |
| Rechazar | POST | C:creditos.view & M:creditos.approve | Authorize() |
| ReciboDolares | GET | C:creditos.view & M:cobranzas.view | Authorize() |
| RegistrarPagoMultiple | POST | C:creditos.view & M:cobranzas.payinstallment | Authorize() |
| Simular | GET | C:creditos.view | Authorize() |
| SimularPlanVenta | GET | C:creditos.view | Authorize() |

### CuentaPorPagarController

| Acción | HTTP | Permisos | Auth |
|---|---|---|---|
| Anticipar | GET | C:cuentasporpagar.view & M:cuentasporpagar.pay | Authorize() |
| Anticipar | POST | C:cuentasporpagar.view & M:cuentasporpagar.pay | Authorize() |
| Anticipo | GET | C:cuentasporpagar.view | Authorize() |
| Antiguedad | GET | C:cuentasporpagar.view | Authorize() |
| Anular | POST | C:cuentasporpagar.view & M:cuentasporpagar.cancel | Authorize() |
| AnularAnticipo | POST | C:cuentasporpagar.view & M:cuentasporpagar.cancel | Authorize() |
| AnularAplicacionAnticipo | POST | C:cuentasporpagar.view & M:cuentasporpagar.cancel | Authorize() |
| AnularImputacionNotaCredito | POST | C:cuentasporpagar.view & M:cuentasporpagar.cancel | Authorize() |
| AnularPago | POST | C:cuentasporpagar.view & M:cuentasporpagar.cancel | Authorize() |
| AplicarAnticipo | GET | C:cuentasporpagar.view & M:cuentasporpagar.pay | Authorize() |
| AplicarAnticipo | POST | C:cuentasporpagar.view & M:cuentasporpagar.pay | Authorize() |
| Crear | GET | C:cuentasporpagar.view & M:cuentasporpagar.createinvoice | Authorize() |
| Crear | POST | C:cuentasporpagar.view & M:cuentasporpagar.createinvoice | Authorize() |
| Detalle | GET | C:cuentasporpagar.view | Authorize() |
| EstadoCuenta | GET | C:cuentasporpagar.view | Authorize() |
| ImputarNotaCredito | GET | C:cuentasporpagar.view & M:cuentasporpagar.pay | Authorize() |
| ImputarNotaCredito | POST | C:cuentasporpagar.view & M:cuentasporpagar.pay | Authorize() |
| Index | GET | C:cuentasporpagar.view | Authorize() |
| Pagar | GET | C:cuentasporpagar.view & M:cuentasporpagar.pay | Authorize() |
| Pagar | POST | C:cuentasporpagar.view & M:cuentasporpagar.pay | Authorize() |
| Pago | GET | C:cuentasporpagar.view | Authorize() |

### DashboardController

| Acción | HTTP | Permisos | Auth |
|---|---|---|---|
| Index | GET* | C:dashboard.view | Authorize() |

### DevolucionController

| Acción | HTTP | Permisos | Auth |
|---|---|---|---|
| Aprobar | POST | C:devoluciones.view & M:devoluciones.approve | Authorize() |
| CambioDiferencia | GET | C:devoluciones.view & M:devoluciones.complete | Authorize() |
| Cancelar | POST | C:devoluciones.view & M:devoluciones.reject | Authorize() |
| Completar | POST | C:devoluciones.view & M:devoluciones.complete | Authorize() |
| CrearRMA | POST | C:devoluciones.view & M:rmas.create | Authorize() |
| Create | GET | C:devoluciones.view | Authorize() |
| Detalles | GET* | C:devoluciones.view | Authorize() |
| Estadisticas | GET* | C:devoluciones.view | Authorize() |
| Garantias | GET* | C:devoluciones.view | Authorize() |
| GetQuickCreateContext | GET | C:devoluciones.view & M:devoluciones.create | Authorize() |
| Index | GET* | C:devoluciones.view | Authorize() |
| NotasCredito | GET* | C:devoluciones.view & M:notascredito.view | Authorize() |
| QuickCreate | POST | C:devoluciones.view & M:devoluciones.create | Authorize() |
| RMAs | GET* | C:devoluciones.view | Authorize() |
| Rechazar | POST | C:devoluciones.view & M:devoluciones.reject | Authorize() |
| VincularNcFiscal | POST | C:devoluciones.view & M:notascredito.linkfiscal | Authorize() |

### DiagnosticoController

| Acción | HTTP | Permisos | Auth |
|---|---|---|---|
| AuditoriaPermisos | GET | - | Authorize(SuperAdmin) |
| CrearUsuarioPrueba | POST | - | Authorize(SuperAdmin) |
| ForcePasswordReset | POST | - | Authorize(SuperAdmin) |
| Index | GET* | - | Authorize(SuperAdmin) |
| MisPermisos | GET | - | Authorize(SuperAdmin) |
| PermisosDelRol | GET | - | Authorize(SuperAdmin) |
| RefreshPermisos | POST | - | Authorize(SuperAdmin) |
| ResetPassword | GET | - | Authorize(SuperAdmin) |
| ResetPassword | POST | - | Authorize(SuperAdmin) |
| TestLogin | POST | - | Authorize(SuperAdmin) |

### DiferenciasCambioController

| Acción | HTTP | Permisos | Auth |
|---|---|---|---|
| Csv | GET | C:reportes.view & M:reportes.export | Authorize() |
| Index | GET | C:reportes.view | Authorize() |
| Quitar | POST | C:reportes.view & M:creditos.configure | Authorize() |
| Vincular | POST | C:reportes.view & M:creditos.configure | Authorize() |

### DocumentoClienteController

| Acción | HTTP | Permisos | Auth |
|---|---|---|---|
| Delete | POST | C:clientes.viewdocs & M:clientes.deletedocs | Authorize() |
| Descargar | GET* | C:clientes.viewdocs | Authorize() |
| Details | GET* | C:clientes.viewdocs | Authorize() |
| GetDocumentosByCliente | GET | C:clientes.viewdocs | Authorize() |
| GetDocumentosPartial | GET | C:clientes.viewdocs | Authorize() |
| Index | GET* | C:clientes.viewdocs | Authorize() |
| Rechazar | POST | C:clientes.viewdocs & M:clientes.rejectdocs | Authorize() |
| RechazarBatch | POST | C:clientes.viewdocs & M:clientes.rejectdocs | Authorize() |
| Upload | GET* | C:clientes.viewdocs & M:clientes.uploaddocs | Authorize() |
| Upload | POST | C:clientes.viewdocs & M:clientes.uploaddocs | Authorize() |
| Verificar | POST | C:clientes.viewdocs & M:clientes.verifydocs | Authorize() |
| VerificarBatch | POST | C:clientes.viewdocs & M:clientes.verifydocs | Authorize() |
| VerificarTodos | POST | C:clientes.viewdocs & M:clientes.verifydocs | Authorize() |
| VistaPrevia | GET | C:clientes.viewdocs | Authorize() |

### DocumentoController

| Acción | HTTP | Permisos | Auth |
|---|---|---|---|
| Cancelar | POST | M:documentos.cancel | Authorize() |
| Firmar | POST | M:documentos.sign | Authorize() |
| GenerarPendientes | POST | M:documentos.generate | Authorize() |
| GenerarPresupuesto | POST | M:documentos.generate | Authorize() |
| Index | GET | M:documentos.view | Authorize() |
| Regenerar | POST | M:documentos.generate (+ `documentos.regeneratesigned` en el servicio si el documento está Firmado) | Authorize() |
| Reimprimir | POST | M:documentos.reprint | Authorize() |
| Ver | GET | M:documentos.view | Authorize() |
| VerGrupo | GET | M:documentos.view | Authorize() |
| VerPorPago | GET | M:documentos.view | Authorize() |
| VerVarios | GET | M:documentos.view | Authorize() |

### DocumentosConfigController

| Acción | HTTP | Permisos | Auth |
|---|---|---|---|
| Empresa | GET | M:documentos.managetemplates | Authorize() |
| Empresa | POST | M:documentos.managetemplates | Authorize() |
| Index | GET | - | Authorize() |
| PaqueteEdit | GET | M:documentos.managerules | Authorize() |
| PaqueteEdit | POST | M:documentos.managerules | Authorize() |
| PaqueteVistaPreviaPdf | GET | M:documentos.managetemplates | Authorize() |
| Paquetes | GET | M:documentos.managerules | Authorize() |
| PlantillaActivar | POST | M:documentos.managetemplates | Authorize() |
| PlantillaEdit | GET | M:documentos.managetemplates | Authorize() |
| PlantillaEdit | POST | M:documentos.managetemplates | Authorize() |
| PlantillaPreview | POST | M:documentos.managetemplates (+ con una operación real, `ventas.view`, `creditos.view` o `cotizaciones.view` según el id: SEG-004) | Authorize() |
| PlantillaPreviewPdf | POST | M:documentos.managetemplates (+ el mismo permiso de la operación que PlantillaPreview: SEG-004) | Authorize() |
| PlantillaRestaurar | POST | M:documentos.managetemplates | Authorize() |
| PlantillaVistaPreviaPdf | GET | M:documentos.managetemplates | Authorize() |
| Plantillas | GET | M:documentos.managetemplates | Authorize() |
| ReglaActivar | POST | M:documentos.managerules | Authorize() |
| ReglaEdit | GET | M:documentos.managerules | Authorize() |
| ReglaEdit | POST | M:documentos.managerules | Authorize() |
| ReglaEliminar | POST | M:documentos.managerules | Authorize() |
| ReglaVistaPreviaPdf | GET | M:documentos.managerules | Authorize() |
| Reglas | GET | M:documentos.managerules | Authorize() |
| TipoEdit | GET | M:documentos.managetypes | Authorize() |
| TipoEdit | POST | M:documentos.managetypes | Authorize() |
| Tipos | GET | M:documentos.managetypes | Authorize() |
| Variables | GET | M:documentos.managetemplates | Authorize() |

### HomeController

| Acción | HTTP | Permisos | Auth |
|---|---|---|---|
| Error | GET* | - |  |
| Estado | GET* | - |  |
| Index | GET* | - |  |
| Privacy | GET* | - |  |

### ListaPrecioController

| Acción | HTTP | Permisos | Auth |
|---|---|---|---|
| Baja | POST | C:precios.view & M:precios.delete | Authorize() |
| Crear | GET | C:precios.view & M:precios.create | Authorize() |
| Crear | POST | C:precios.view & M:precios.create | Authorize() |
| Editar | GET | C:precios.view & M:precios.update | Authorize() |
| Editar | POST | C:precios.view & M:precios.update | Authorize() |
| FijarPrecio | GET | C:precios.view & M:precios.apply | Authorize() |
| FijarPrecio | POST | C:precios.view & M:precios.apply | Authorize() |
| Index | GET | C:precios.view | Authorize() |
| Precios | GET | C:precios.view | Authorize() |
| Simular | GET | C:precios.view | Authorize() |

### MantenimientoController

| Acción | HTTP | Permisos | Auth |
|---|---|---|---|
| RecalcularScoringGlobal | POST | C:configuracion.recalcularscoringglobal |  |
| ScoringGlobal | GET | C:configuracion.recalcularscoringglobal |  |

### MarcaController

| Acción | HTTP | Permisos | Auth |
|---|---|---|---|
| CreateAjax | POST | C:marcas.view & M:marcas.create | Authorize() |
| DeleteConfirmed | POST | C:marcas.view & M:marcas.delete | Authorize() |
| EditAjax | POST | C:marcas.view & M:marcas.edit | Authorize() |
| GetJson | GET | C:marcas.view | Authorize() |
| Index | GET* | C:marcas.view | Authorize() |

### MercadoLibreController

| Acción | HTTP | Permisos | Auth |
|---|---|---|---|
| ActivarModoReal | POST | C:mercadolibre.view & M:mercadolibre.realmode | Authorize() |
| Aumento | GET* | C:mercadolibre.view & M:mercadolibre.sync | Authorize() |
| AumentoAplicar | POST | C:mercadolibre.view & M:mercadolibre.sync | Authorize() |
| AumentoCancelar | POST | C:mercadolibre.view & M:mercadolibre.sync | Authorize() |
| AumentoNuevo | GET* | C:mercadolibre.view & M:mercadolibre.sync | Authorize() |
| AumentoRevertir | POST | C:mercadolibre.view & M:mercadolibre.sync | Authorize() |
| AumentoSimular | POST | C:mercadolibre.view & M:mercadolibre.sync | Authorize() |
| Aumentos | GET* | C:mercadolibre.view & M:mercadolibre.sync | Authorize() |
| Borrador | GET* | C:mercadolibre.view | Authorize() |
| BorradorActualizar | POST | C:mercadolibre.view & M:mercadolibre.sync | Authorize() |
| BorradorCrear | POST | C:mercadolibre.view & M:mercadolibre.sync | Authorize() |
| BorradorDescartar | POST | C:mercadolibre.view & M:mercadolibre.sync | Authorize() |
| BorradorPublicar | POST | C:mercadolibre.view & M:mercadolibre.sync | Authorize() |
| BorradorSubirImagen | POST | C:mercadolibre.view & M:mercadolibre.sync | Authorize() |
| BorradorValidar | POST | C:mercadolibre.view & M:mercadolibre.sync | Authorize() |
| Borradores | GET* | C:mercadolibre.view | Authorize() |
| CategoriaAtributos | GET | C:mercadolibre.view & M:mercadolibre.sync | Authorize() |
| CategoriaHijos | GET | C:mercadolibre.view & M:mercadolibre.sync | Authorize() |
| CategoriaResolver | GET | C:mercadolibre.view & M:mercadolibre.sync | Authorize() |
| CategoriaSugerencias | GET | C:mercadolibre.view & M:mercadolibre.sync | Authorize() |
| Conectar | POST | C:mercadolibre.view & M:mercadolibre.connect | Authorize() |
| Configuracion | GET* | C:mercadolibre.view & M:mercadolibre.config | Authorize() |
| Configuracion | POST | C:mercadolibre.view & M:mercadolibre.config | Authorize() |
| Dashboard | GET* | C:mercadolibre.view | Authorize() |
| Desconectar | POST | C:mercadolibre.view & M:mercadolibre.connect | Authorize() |
| Desvincular | POST | C:mercadolibre.view & M:mercadolibre.link | Authorize() |
| ImportarCatalogo | POST | C:mercadolibre.view & M:mercadolibre.config | Authorize() |
| ImportarListings | POST | C:mercadolibre.view & M:mercadolibre.sync | Authorize() |
| Index | GET* | C:mercadolibre.view | Authorize() |
| Listing | GET* | C:mercadolibre.view | Authorize() |
| ListingCambiarEstado | POST | C:mercadolibre.view & M:mercadolibre.sync | Authorize() |
| ListingCrearProducto | GET* | C:mercadolibre.view & M:mercadolibre.link | Authorize() |
| ListingCrearProducto | POST | C:mercadolibre.view & M:mercadolibre.link | Authorize() |
| ListingEditar | POST | C:mercadolibre.view & M:mercadolibre.sync | Authorize() |
| ListingEditarCategoria | POST | C:mercadolibre.view & M:mercadolibre.sync | Authorize() |
| ListingEditarDescripcion | POST | C:mercadolibre.view & M:mercadolibre.sync | Authorize() |
| ListingEditarImagenes | POST | C:mercadolibre.view & M:mercadolibre.sync | Authorize() |
| ListingOrigenStock | POST | C:mercadolibre.view & M:mercadolibre.sync | Authorize() |
| ListingSubirImagen | POST | C:mercadolibre.view & M:mercadolibre.sync | Authorize() |
| ListingVariacionVinculo | POST | C:mercadolibre.view & M:mercadolibre.sync | Authorize() |
| Listings | GET* | C:mercadolibre.view | Authorize() |
| MensajeResponder | POST | C:mercadolibre.view & M:mercadolibre.orders | Authorize() |
| MensajeSimular | POST | C:mercadolibre.view & M:mercadolibre.orders | Authorize() |
| Mensajes | GET* | C:mercadolibre.view & M:mercadolibre.orders | Authorize() |
| ModoReal | GET* | C:mercadolibre.view & M:mercadolibre.realmode | Authorize() |
| OAuthCallback | GET | C:mercadolibre.view & M:mercadolibre.connect | Authorize() |
| Orden | GET* | C:mercadolibre.view & M:mercadolibre.orders | Authorize() |
| OrdenActualizarEnvio | POST | C:mercadolibre.view & M:mercadolibre.orders | Authorize() |
| OrdenAsignarUnidades | POST | C:mercadolibre.view & M:mercadolibre.orders | Authorize() |
| OrdenCrearVenta | POST | C:mercadolibre.view & M:mercadolibre.orders | Authorize() |
| OrdenDevolucion | POST | C:mercadolibre.view & M:mercadolibre.orders | Authorize() |
| OrdenGenerarOperativaSimulada | POST | C:mercadolibre.view & M:mercadolibre.orders | Authorize() |
| OrdenGenerarSimulada | POST | C:mercadolibre.view & M:mercadolibre.orders | Authorize() |
| OrdenIgnorar | POST | C:mercadolibre.view & M:mercadolibre.orders | Authorize() |
| OrdenLiquidar | POST | C:mercadolibre.view & M:mercadolibre.orders | Authorize() |
| OrdenResolverClaim | POST | C:mercadolibre.view & M:mercadolibre.orders | Authorize() |
| OrdenSimularClaim | POST | C:mercadolibre.view & M:mercadolibre.orders | Authorize() |
| OrdenSimularEnvio | POST | C:mercadolibre.view & M:mercadolibre.orders | Authorize() |
| Ordenes | GET* | C:mercadolibre.view & M:mercadolibre.orders | Authorize() |
| OrdenesImportarRecientes | POST | C:mercadolibre.view & M:mercadolibre.orders | Authorize() |
| Pregunta | GET* | C:mercadolibre.view & M:mercadolibre.orders | Authorize() |
| PreguntaResponder | POST | C:mercadolibre.view & M:mercadolibre.orders | Authorize() |
| PreguntaSimular | POST | C:mercadolibre.view & M:mercadolibre.orders | Authorize() |
| Preguntas | GET* | C:mercadolibre.view & M:mercadolibre.orders | Authorize() |
| ProbarConexion | POST | C:mercadolibre.view & M:mercadolibre.connect | Authorize() |
| SyncAplicar | POST | C:mercadolibre.view & M:mercadolibre.sync | Authorize() |
| SyncPreview | POST | C:mercadolibre.view & M:mercadolibre.sync | Authorize() |
| Vincular | POST | C:mercadolibre.view & M:mercadolibre.link | Authorize() |
| VolverASimulacion | POST | C:mercadolibre.view & M:mercadolibre.realmode (o mercadolibre.config) | Authorize() |

### MercadoLibreWebhookController

| Acción | HTTP | Permisos | Auth |
|---|---|---|---|
| Recibir | POST | - |  |

### MoraController

| Acción | HTTP | Permisos | Auth |
|---|---|---|---|
| Alertas | GET | C:cobranzas.viewarrears & M:mora.view | Authorize() |
| CambiarEstadoAcuerdo | POST | C:cobranzas.viewarrears & M:mora.manage | Authorize() |
| ClientesMora | GET* | C:cobranzas.viewarrears & M:mora.view | Authorize() |
| Configuracion | GET | C:cobranzas.viewarrears & M:mora.config | Authorize() |
| ConfiguracionExpandida | GET | C:cobranzas.viewarrears & M:mora.config | Authorize() |
| CrearAcuerdo | GET | C:cobranzas.viewarrears & M:mora.manage | Authorize() |
| CrearAcuerdo | POST | C:cobranzas.viewarrears & M:mora.manage | Authorize() |
| EjecutarJob | POST | C:cobranzas.viewarrears & M:mora.manage | Authorize() |
| FichaCliente | GET* | C:cobranzas.viewarrears & M:mora.view | Authorize() |
| GuardarConfiguracionExpandida | POST | C:cobranzas.viewarrears & M:mora.config | Authorize() |
| Index | GET* | C:cobranzas.viewarrears & M:mora.view | Authorize() |
| Logs | GET* | C:cobranzas.viewarrears & M:mora.view | Authorize() |
| MarcarLeida | GET | C:cobranzas.viewarrears | Authorize() |
| MarcarLeida | POST | C:cobranzas.viewarrears & M:mora.manage | Authorize() |
| MarcarPromesaCumplida | POST | C:cobranzas.viewarrears & M:mora.manage | Authorize() |
| MarcarPromesaIncumplida | POST | C:cobranzas.viewarrears & M:mora.manage | Authorize() |
| ProcesarMora | POST | C:cobranzas.viewarrears & M:mora.manage | Authorize() |
| RegistrarContacto | GET | C:cobranzas.viewarrears & M:mora.manage | Authorize() |
| RegistrarContacto | POST | C:cobranzas.viewarrears & M:mora.manage | Authorize() |
| RegistrarPagoAcuerdo | POST | C:cobranzas.viewarrears & M:mora.manage | Authorize() |
| RegistrarPromesa | GET | C:cobranzas.viewarrears & M:mora.manage | Authorize() |
| RegistrarPromesa | POST | C:cobranzas.viewarrears & M:mora.manage | Authorize() |
| Resolver | GET | C:cobranzas.viewarrears | Authorize() |
| Resolver | POST | C:cobranzas.viewarrears & M:mora.manage | Authorize() |
| ResolverAlerta | POST | C:cobranzas.viewarrears & M:mora.manage | Authorize() |

### MovimientoStockController

| Acción | HTTP | Permisos | Auth |
|---|---|---|---|
| BuscarProductos | GET | C:movimientos.view | Authorize() |
| Create | GET* | C:movimientos.view & M:movimientos.create | Authorize() |
| Create | POST | C:movimientos.view & M:movimientos.create | Authorize() |
| GetProductoInfo | GET | C:movimientos.view | Authorize() |
| Index | GET* | C:movimientos.view | Authorize() |
| Kardex | GET* | C:movimientos.view | Authorize() |
| ListJson | GET | C:movimientos.view | Authorize() |

### NotaRapidaApiController

| Acción | HTTP | Permisos | Auth |
|---|---|---|---|
| AgregarItem | POST | - | Authorize() |
| CompletarItem | PATCH | - | Authorize() |
| Crear | POST | - | Authorize() |
| Editar | PUT | - | Authorize() |
| Eliminar | DELETE | - | Authorize() |
| EliminarItem | DELETE | - | Authorize() |
| Listar | GET | - | Authorize() |

### NotificacionController

| Acción | HTTP | Permisos | Auth |
|---|---|---|---|
| EliminarNotificacion | DELETE | C:notificaciones.view & M:notificaciones.delete | Authorize() |
| MarcarComoLeida | POST | C:notificaciones.view & M:notificaciones.update | Authorize() |
| MarcarTodasComoLeidas | POST | C:notificaciones.view & M:notificaciones.update | Authorize() |
| ObtenerCantidadNoLeidas | GET | C:notificaciones.view | Authorize() |
| ObtenerNotificaciones | GET | C:notificaciones.view | Authorize() |

### OrdenCompraController

| Acción | HTTP | Permisos | Auth |
|---|---|---|---|
| CambiarEstado | POST | C:ordenescompra.view & M:ordenescompra.update | Authorize() |
| Create | GET* | C:ordenescompra.view & M:ordenescompra.create | Authorize() |
| Create | POST | C:ordenescompra.view & M:ordenescompra.create | Authorize() |
| Delete | GET* | C:ordenescompra.view & M:ordenescompra.cancel | Authorize() |
| DeleteConfirmed | POST | C:ordenescompra.view & M:ordenescompra.cancel | Authorize() |
| Details | GET* | C:ordenescompra.view & M:ordenescompra.view | Authorize() |
| Edit | GET* | C:ordenescompra.view & M:ordenescompra.update | Authorize() |
| Edit | POST | C:ordenescompra.view & M:ordenescompra.update | Authorize() |
| Index | GET* | C:ordenescompra.view & M:ordenescompra.view | Authorize() |
| Recepcionar | GET* | C:ordenescompra.view & M:ordenescompra.receive | Authorize() |
| Recepcionar | POST | C:ordenescompra.view & M:ordenescompra.receive | Authorize() |

### PlantillaContratoCreditoController

| Acción | HTTP | Permisos | Auth |
|---|---|---|---|
| AplicarAlImpreso | POST | C:configuracion.view & M:configuracion.update | Authorize() |
| Create | GET | C:configuracion.view & M:configuracion.update | Authorize() |
| Create | POST | C:configuracion.view & M:configuracion.update | Authorize() |
| Edit | GET | C:configuracion.view & M:configuracion.update | Authorize() |
| Edit | POST | C:configuracion.view & M:configuracion.update | Authorize() |
| Index | GET* | C:configuracion.view | Authorize() |
| ToggleActiva | POST | C:configuracion.view & M:configuracion.update | Authorize() |

### PreciosDolaresController

| Acción | HTTP | Permisos | Auth |
|---|---|---|---|
| GuardarPrecioLista | POST | C:precios.view & M:precios.apply | Authorize() |
| GuardarProducto | POST | C:precios.view & M:precios.apply | Authorize() |
| GuardarServicio | POST | C:precios.view & M:configuracion.update | Authorize() |
| Index | GET | C:precios.view | Authorize() |
| Producto | GET | C:precios.view | Authorize() |

### PrefijosNumeracionController

| Acción | HTTP | Permisos | Auth |
|---|---|---|---|
| Guardar | POST | C:configuracion.view & M:configuracion.update | Authorize() |
| Index | GET | C:configuracion.view | Authorize() |

### ProductoApiController

| Acción | HTTP | Permisos | Auth |
|---|---|---|---|
| GetUnidadesDisponibles | GET | M:ventas.view | Authorize() |

### ProductoController

| Acción | HTTP | Permisos | Auth |
|---|---|---|---|
| ActivarTrazabilidad | POST | C:productos.view & M:productos.edit | Authorize() |
| ActualizarComisionVendedor | POST | C:productos.view & M:productos.edit | Authorize() |
| AgregarUnidadesFisicasInline | POST | C:productos.view & M:productos.edit | Authorize() |
| AjustarStockAgregadoAUnidadesFisicas | POST | C:productos.view & M:productos.edit & M:movimientos.create | Authorize() |
| AjustarStockAgregadoHaciaAbajo | POST | C:productos.view & M:productos.edit & M:movimientos.create | Authorize() |
| ConciliarStockUnidades | POST | C:productos.view & M:productos.edit | Authorize() |
| CrearUnidad | POST | C:productos.view & M:productos.edit | Authorize() |
| CrearUnidadesMasivas | POST | C:productos.view & M:productos.edit | Authorize() |
| CreateAjax | POST | C:productos.view & M:productos.create | Authorize() |
| CreditoPersonalCandidatosJson | GET | C:productos.view | Authorize() |
| DarUnidadBaja | POST | C:productos.view & M:productos.edit | Authorize() |
| DeleteConfirmed | POST | C:productos.view & M:productos.delete | Authorize() |
| DesactivarTrazabilidad | POST | C:productos.view & M:productos.edit | Authorize() |
| EditAjax | POST | C:productos.view & M:productos.edit | Authorize() |
| FinalizarReparacionUnidad | POST | C:productos.view & M:productos.edit | Authorize() |
| GetJson | GET | C:productos.view & M:productos.view | Authorize() |
| GetSubcategorias | GET | C:productos.view | Authorize() |
| GetSubmarcas | GET | C:productos.view | Authorize() |
| Index | GET* | C:productos.view | Authorize() |
| Inventario | GET | C:productos.view | Authorize() |
| MarcarUnidadFaltante | POST | C:productos.view & M:productos.edit | Authorize() |
| PreviewRecargoCreditoPersonal | GET | C:productos.view | Authorize() |
| ReintegrarUnidadAStock | POST | C:productos.view & M:productos.edit | Authorize() |
| UnidadHistorial | GET | C:productos.view | Authorize() |
| Unidades | GET | C:productos.view | Authorize() |
| UnidadesGlobal | GET | C:productos.view | Authorize() |

### ProveedorController

| Acción | HTTP | Permisos | Auth |
|---|---|---|---|
| Create | GET* | C:proveedores.view | Authorize() |
| CreateAjax | POST | C:proveedores.view & M:proveedores.create | Authorize() |
| Delete | GET* | C:proveedores.view | Authorize() |
| DeleteConfirmed | POST | C:proveedores.view & M:proveedores.delete | Authorize() |
| Details | GET* | C:proveedores.view | Authorize() |
| Edit | GET* | C:proveedores.view | Authorize() |
| EditAjax | POST | C:proveedores.view & M:proveedores.update | Authorize() |
| GetEditData | GET | C:proveedores.view & M:proveedores.update | Authorize() |
| GetProductos | GET | C:proveedores.view | Authorize() |
| Index | GET* | C:proveedores.view | Authorize() |

### ReporteController

| Acción | HTTP | Permisos | Auth |
|---|---|---|---|
| ComisionesVendedores | GET | C:reportes.view | Authorize() |
| ExportarMargenesExcel | GET* | C:reportes.view & M:reportes.export | Authorize() |
| ExportarMorosidadExcel | GET* | C:reportes.view & M:reportes.export | Authorize() |
| ExportarMorosidadPdf | GET* | C:reportes.view & M:reportes.export | Authorize() |
| ExportarMovimientosValorizadosExcel | GET* | C:reportes.view & M:reportes.export & M:reportes.stock (SEG-003) | Authorize() |
| ExportarVentasExcel | GET* | C:reportes.view & M:reportes.export | Authorize() |
| ExportarVentasPdf | GET* | C:reportes.view & M:reportes.export | Authorize() |
| Index | GET* | C:reportes.view | Authorize() |
| Iva | GET* | C:reportes.view | Authorize() |
| Margenes | GET* | C:reportes.view | Authorize() |
| Morosidad | GET* | C:reportes.view | Authorize() |
| MovimientosValorizados | GET | C:reportes.view & M:reportes.stock | Authorize() |
| MovimientosValorizados | POST | C:reportes.view & M:reportes.stock | Authorize() |
| Ventas | GET* | C:reportes.view | Authorize() |
| Ventas | POST | C:reportes.view | Authorize() |
| VentasAgrupadas | GET | C:reportes.view | Authorize() |

### SeguridadController

| Acción | HTTP | Permisos | Auth |
|---|---|---|---|
| Auditoria | GET | M:roles.view | Authorize() |
| CopyPermisosRol | GET | M:roles.assignpermissions | Authorize() |
| CopyPermisosRol | POST | M:roles.assignpermissions | Authorize() |
| CreateRol | GET | M:roles.create | Authorize() |
| CreateRol | POST | M:roles.create | Authorize() |
| DeleteRol | POST | M:roles.delete | Authorize() |
| DuplicateRol | GET | M:roles.create | Authorize() |
| DuplicateRol | POST | M:roles.create | Authorize() |
| EditRol | GET | M:roles.update | Authorize() |
| EditRol | POST | M:roles.update | Authorize() |
| EditUsuario | GET | M:usuarios.update | Authorize() |
| EditUsuario | POST | M:usuarios.update | Authorize() |
| Index | GET | - | Authorize() |
| RolDetails | GET | M:roles.view | Authorize() |
| SavePermisosRol | POST | M:roles.assignpermissions | Authorize() |
| ToggleRolActivo | POST | M:roles.update | Authorize() |

### ServiciosVentaController

| Acción | HTTP | Permisos | Auth |
|---|---|---|---|
| Guardar | POST | C:configuracion.view & M:configuracion.update | Authorize() |
| Index | GET | C:configuracion.view | Authorize() |

### TesoreriaController

| Acción | HTTP | Permisos | Auth |
|---|---|---|---|
| Crear | GET | C:tesoreria.view & M:tesoreria.configure | Authorize() |
| Editar | GET | C:tesoreria.view & M:tesoreria.configure | Authorize() |
| Eliminar | POST | C:tesoreria.view & M:tesoreria.configure | Authorize() |
| Guardar | POST | C:tesoreria.view & M:tesoreria.configure | Authorize() |
| Index | GET | C:tesoreria.view | Authorize() |

### TicketApiController

| Acción | HTTP | Permisos | Auth |
|---|---|---|---|
| Actualizar | PUT | C:tickets.view & M:tickets.update | Authorize() |
| AgregarChecklistItem | POST | C:tickets.view & M:tickets.update | Authorize() |
| CambiarEstado | PATCH | C:tickets.view & M:tickets.changestatus | Authorize() |
| Crear | POST | C:tickets.view & M:tickets.create | Authorize() |
| Detalle | GET | C:tickets.view | Authorize() |
| EliminarAdjunto | DELETE | C:tickets.view & M:tickets.update | Authorize() |
| EliminarChecklistItem | DELETE | C:tickets.view & M:tickets.update | Authorize() |
| Listar | GET | C:tickets.view | Authorize() |
| MarcarChecklistItem | PATCH | C:tickets.view & M:tickets.update | Authorize() |
| RegistrarResolucion | PATCH | C:tickets.view & M:tickets.resolve | Authorize() |
| SubirAdjunto | POST | C:tickets.view & M:tickets.update | Authorize() |

### TicketController

| Acción | HTTP | Permisos | Auth |
|---|---|---|---|
| CambiarEstado | POST | C:tickets.view | Authorize() |
| DescargarAdjunto | GET | C:tickets.view | Authorize() |
| Details | GET* | C:tickets.view | Authorize() |
| Eliminar | POST | C:tickets.view & M:tickets.delete | Authorize() |
| Index | GET* | C:tickets.view | Authorize() |

### UsuariosController

| Acción | HTTP | Permisos | Auth |
|---|---|---|---|
| Bloquear | GET | C:usuarios.view & M:usuarios.update | Authorize() |
| Bloquear | POST | C:usuarios.view & M:usuarios.update | Authorize() |
| BulkAction | POST | C:usuarios.view & M:usuarios.update | Authorize() |
| CambiarPassword | GET | C:usuarios.view & M:usuarios.resetpassword | Authorize() |
| CambiarPassword | POST | C:usuarios.view & M:usuarios.resetpassword | Authorize() |
| ConfirmarEmail | POST | C:usuarios.view & M:usuarios.update | Authorize() |
| Create | GET | C:usuarios.view & M:usuarios.create | Authorize() |
| Create | POST | C:usuarios.view & M:usuarios.create | Authorize() |
| Delete | GET | C:usuarios.view & M:usuarios.delete | Authorize() |
| DeleteConfirmed | POST | C:usuarios.view & M:usuarios.delete | Authorize() |
| Desactivar | POST | C:usuarios.view & M:usuarios.delete | Authorize() |
| Desbloquear | GET | C:usuarios.view & M:usuarios.update | Authorize() |
| DesbloquearConfirmado | POST | C:usuarios.view & M:usuarios.update | Authorize() |
| Details | GET | C:usuarios.view | Authorize() |
| Reactivar | POST | C:usuarios.view & M:usuarios.delete | Authorize() |

### ValoracionStockController

| Acción | HTTP | Permisos | Auth |
|---|---|---|---|
| Exportar | GET | C:valoracionstock.view | Authorize() |
| Index | GET | C:valoracionstock.view | Authorize() |
| Simular | GET | C:valoracionstock.view | Authorize() |

### VencimientoCreditosController

| Acción | HTTP | Permisos | Auth |
|---|---|---|---|
| Index | GET | C:configuracion.view | Authorize() |
| Index | POST | C:configuracion.view & M:configuracion.update | Authorize() |

### VentaApiController

| Acción | HTTP | Permisos | Auth |
|---|---|---|---|
| BuscarClientes | GET | C:ventas.view | Authorize() |
| BuscarProductos | GET | C:ventas.view | Authorize() |
| CalcularCuotasTarjeta | GET | C:ventas.view | Authorize() |
| CalcularTotalesVenta | POST | C:ventas.view | Authorize() |
| ConfiguracionPagosGlobal | GET | C:ventas.view | Authorize() |
| EstadoActualizacionDatosCliente | GET | C:ventas.view | Authorize() |
| GetTarjetasActivas | GET | C:ventas.view | Authorize() |
| NotasCreditoCliente | GET | C:ventas.view | Authorize() |
| PrevalidarCredito | GET | C:ventas.view | Authorize() |

### VentaController

| Acción | HTTP | Permisos | Auth |
|---|---|---|---|
| AnularFactura | POST | C:ventas.view & M:ventas.invoice | Authorize() |
| Autorizar | GET* | C:ventas.view & M:ventas.authorize | Authorize() |
| AutorizarConfirmed | POST | C:ventas.view & M:ventas.authorize | Authorize() |
| CambiarEstadoEnvio | POST | C:ventas.view & M:ventas.update | Authorize() |
| Cancelar | GET* | C:ventas.view & M:ventas.cancel | Authorize() |
| CancelarConfirmed | POST | C:ventas.view & M:ventas.cancel | Authorize() |
| ComprobanteFactura | GET | C:ventas.view | Authorize() |
| Confirmacion | GET | C:ventas.view & M:ventas.confirm | Authorize() |
| Confirmacion | POST | C:ventas.view & M:ventas.confirm | Authorize() |
| Confirmar | POST | C:ventas.view & M:ventas.confirm & M:ventas.create | Authorize() |
| Create | GET | C:ventas.view & M:ventas.create | Authorize() |
| Create | POST | C:ventas.view & M:ventas.create | Authorize() |
| CreateAjax | POST | C:ventas.view & M:ventas.create | Authorize() |
| Delete | GET* | C:ventas.view | Authorize() |
| DeleteConfirmed | POST | C:ventas.view & M:ventas.delete | Authorize() |
| Details | GET* | C:ventas.view | Authorize() |
| Edit | GET* | C:ventas.view & M:ventas.update | Authorize() |
| Edit | POST | C:ventas.view & M:ventas.update | Authorize() |
| EditAjax | POST | C:ventas.view & M:ventas.update | Authorize() |
| Facturar | GET* | C:ventas.view & M:ventas.invoice | Authorize() |
| Facturar | POST | C:ventas.view & M:ventas.invoice | Authorize() |
| Index | GET* | C:ventas.view | Authorize() |
| PrepararVenta | POST | C:ventas.view & M:ventas.update | Authorize() |
| Rechazar | GET* | C:ventas.view & M:ventas.reject | Authorize() |
| RechazarConfirmed | POST | C:ventas.view & M:ventas.reject | Authorize() |

### VentaCostoServiciosController

| Acción | HTTP | Permisos | Auth |
|---|---|---|---|
| Guardar | POST | M:ventas.update | Authorize() |

## 6. Aplicar DEF-01 en una base existente

Las bases reales arrancan con `Database:InitializeOnStartup=false`: el sembrador no corre al iniciar la app y las acciones nuevas no existen hasta que se aplica `scripts/sql/def01-permisos-documentales.sql`. Sin él, al desplegar esta versión nadie (salvo SuperAdmin) puede verificar, rechazar ni eliminar documentos de cliente ni regenerar documentos firmados. El script crea las 4 acciones si faltan (mismos datos que el sembrador) y las otorga por equivalencia a **cualquier** rol, del sistema o creado desde Seguridad, que en esa base tenga vigente `clientes.update`/`clientes.edit` (→ `verifydocs`, `rejectdocs`, `deletedocs`) o `documentos.generate` (→ `regeneratesigned`), salvo al rol del sistema Vendedor (P6). No quita nada, no toca usuarios ni otros permisos y no revive una asignación que el propietario haya quitado. Aborta sin cambios si una acción nueva ya existe dada de baja, inactiva o repetida.

1. **Respaldo verificado** de la base antes de tocarla: `BACKUP DATABASE … WITH CHECKSUM` y `RESTORE VERIFYONLY … WITH CHECKSUM` sobre ese archivo (o el procedimiento de respaldo vigente del servidor). Sin respaldo verificado no se sigue.
2. **Ensayo** (no deja cambios, revierte todo): `sqlcmd -S <servidor> -d <base> -I -b -i scripts/sql/def01-permisos-documentales.sql -v DryRun=1`. Revisar las cuatro salidas: asignaciones que otorgaría (rol y permiso), asignaciones omitidas porque el rol ya tenía el permiso nuevo quitado, roles con un permiso nuevo **sin** su equivalente (para revisar en Seguridad) y el resumen. Debe terminar con `DryRun=1: se revirtio todo (ensayo).`
3. **Aplicación**: el mismo comando con `-v DryRun=0`, en la misma ventana de mantenimiento del despliegue (antes de que los usuarios vuelvan a operar). Debe terminar con `DryRun=0: cambios confirmados.` Volver a correrlo no inserta nada (resumen con `AccionesCreadas = 0` y `AsignacionesInsertadas = 0`).
4. **Re-login**: los permisos se recalculan en cada pedido (`PermissionClaimsTransformation`), pero conviene que los usuarios afectados cierren sesión y vuelvan a entrar para que el menú y los botones queden al día.
5. **Ajuste por rol**: desde Seguridad > Roles, el propietario quita a cada rol los permisos nuevos que no deba tener. No volver a correr el script después de ese ajuste si entretanto se le dio `clientes.update` o `documentos.generate` a un rol que no tenía ninguna fila del permiso nuevo: el script se lo otorgaría por equivalencia (lo que ya fue quitado no se revive).

Notas:

- Si el despliegue usa el servicio `migrate` (Docker), el sembrador corre ahí, crea las acciones y las otorga con la misma regla de equivalencia que el script, a cualquier rol (del sistema o propio) con el equivalente vigente: un rol al que el propietario le quitó `clientes.update` o `documentos.generate` no recibe la acción nueva. Correr el script después no cambia nada (resumen en cero). El sembrador no revive lo quitado.
- Ensayo de referencia (SQL Server descartable, base reconstruida al estado anterior con roles propios): `Def01PermisosDocumentalesSqlServerTests` y la salida de `sqlcmd` guardada en `QA-AUDITORIA/cierre-final-20261215/permisos-doc/`.
