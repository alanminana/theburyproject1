# Piloto «Usuarios y Seguridad»: ficha de las guías y pasos de los recorridos

> Ficha de trabajo del piloto (2026-12-29). Ya está cargada: el texto vigente es el de los parciales y el de
> `Helpers/Ayuda/Modulos/AyudaSeguridad.cs`. Si esta ficha y el código difieren, vale el código. Correcciones posteriores a la ficha:
> los recorridos de fila empiezan por el buscador, y el escudo de un rol se nombra «Configurar permisos».

Fuente para cargar las 12 guías en `Helpers/Ayuda/CatalogoAyuda.cs` y sus recorridos. Los artículos están en
`Views/Ayuda/Guias/Seguridad/`. Problemas de uso encontrados al escribirlos: `piloto-seguridad-notas.md`.

## Criterios comunes

- **Permisos.** Todo lo de usuarios exige además `usuarios.view`: lo pide la clase `UsuariosController` (L18) y la pestaña
  Usuarios (`SeguridadController.TabPermissions`, L17-23). Lo de roles, `roles.view`, por la pestaña. En cada guía figura solo el
  permiso que habilita la tarea, porque el catálogo muestra la guía con cualquiera de los listados.
- **Botones de las filas.** Desde 640 px de ancho son solo íconos y el texto queda en el `title`
  (`wwwroot/css/shared-components.css:604-612`). Los artículos nombran el botón con el texto del código y agregan el ícono entre
  paréntesis («el candado», «el lápiz»). El de la contraseña tiene dos textos: `title` «Resetear contraseña» y rótulo «Contraseña»
  (`_SeguridadUsuariosTab.cshtml:432-437`). El artículo nombra los dos.
- **Mensajes en «Si algo no sale».** Van entre «» sin `<strong>`, así la prueba de rótulos no los toma. Las partes variables
  (nombre, lista de permisos) se escriben `'…'` o `(…)`.
- **Ejemplos.** Solo «vendedor2», «Cajero», «ventas» y «fin de contrato». Ninguno va en `<strong>` con «».
- **Títulos.** No hizo falta cambiar ninguno de los 12.

## Guías

### 1. `seguridad-crear-usuario`: Crear un usuario

- **Parcial:** `Guias/Seguridad/_CrearUsuario`. **Recorrido:** `seguridad-crear-usuario`.
- **Resumen:** Dar de alta a una persona con su usuario, email, contraseña, roles y sucursal.
- **Palabras clave:** usuario, alta, nuevo usuario, cuenta, contrasena, email, roles, sucursal, empleado, acceso.
- **Permisos:** `usuarios.create`.
- **Pantallas:** Seguridad/Index.
- **Fuentes:** `Views/Shared/_SeguridadUsuariosTab.cshtml`, `Views/Usuarios/_CreateModal_tw.cshtml`, `wwwroot/js/seguridad-index.js`,
  `Controllers/UsuariosController.cs` (Create, L131-239), `ViewModels/UsuarioViewModel.cs` (CrearUsuarioViewModel),
  `Services/UsuarioService.cs` (ValidarUnicidadUsuarioAsync, L240-257), `Services/GuardiaPrivilegiosService.cs`, `Program.cs` (política de
  contraseña), `Areas/Identity/Pages/Account/ForgotPassword.cshtml.cs` (deshabilitada).
- **Sin «»:** el menú del usuario (es un ícono con el nombre de la persona, sin texto fijo). «Nombre», «Apellido» y «Teléfono» se
  nombran sin comillas, como un paso opcional. El título de la ventana («Nuevo Usuario») no se cita.
- **Para elegir los roles** hace falta `usuarios.assignroles`, salvo que sea SuperAdmin (GuardiaPrivilegiosService.ValidarCambioRolesAsync,
  llamada en `UsuariosController.cs:170`). Como el alta exige al menos un rol, sin ese permiso no se puede crear ningún usuario. El
  artículo lo dice en una nota.
- **Sin confirmar:** nada.

### 2. `seguridad-editar-usuario`: Cambiar los datos, los roles o la sucursal de un usuario

- **Parcial:** `Guias/Seguridad/_EditarUsuario`. **Recorrido:** `seguridad-editar-usuario`.
- **Resumen:** Corregir el nombre de ingreso, el email, los roles, la sucursal o el estado de una cuenta.
- **Palabras clave:** editar usuario, modificar, roles, sucursal, email, nombre de usuario, datos, asignar rol, quitar rol.
- **Permisos:** `usuarios.update`.
- **Pantallas:** Seguridad/Index, Seguridad/EditUsuario, Usuarios/Details.
- **Fuentes:** `Views/Shared/_SeguridadUsuariosTab.cshtml` (L370-375), `Views/Usuarios/Details_tw.cshtml` (L112-119),
  `Views/Seguridad/EditUsuario_tw.cshtml`, `Controllers/SeguridadController.cs` (EditUsuario, L111-315), `Services/UsuarioService.cs`
  (L106-160), `Services/Interfaces/IUsuarioService.cs` (mensajes de conflicto), `Areas/Identity/Pages/Account/Login.cshtml.cs:191`
  (el ingreso es por nombre de usuario).
- **Sin «»:**
  - el buscador: su placeholder («Buscar por nombre, usuario o correo...») es largo;
  - el primer campo, rotulado «Username» (término en inglés): el artículo dice «el nombre de usuario del primer campo».
- **Permisos de una parte:** cambiar roles pide `usuarios.assignroles` (L205-215). Cambiar «Usuario activo» pide `usuarios.delete`
  (`EditUsuario_tw.cshtml:194-216`).
- **Sin confirmar:** nada.

### 3. `seguridad-bloquear-usuario`: Bloquear o desbloquear un usuario

- **Parcial:** `Guias/Seguridad/_BloquearUsuario`. **Recorrido:** `seguridad-bloquear-usuario` (solo la parte Bloquear).
- **Resumen:** Impedir que alguien entre por un tiempo o hasta desbloquearlo, con un motivo, y volver a habilitarlo.
- **Palabras clave:** bloquear, desbloquear, bloqueo, acceso, candado, intentos fallidos, suspender, motivo.
- **Permisos:** `usuarios.update`.
- **Pantallas:** Seguridad/Index.
- **Fuentes:** `Views/Shared/_SeguridadUsuariosTab.cshtml` (L409-428), `Views/Usuarios/_BloquearUsuarioModal_tw.cshtml`,
  `Views/Usuarios/_DesbloquearUsuarioModal_tw.cshtml`, `Helpers/BloqueoUsuario.cs`, `Controllers/UsuariosController.cs`
  (Bloquear L727-823, Desbloquear L828-900), `ViewModels/UsuarioViewModel.cs`, `Services/ActiveUserSignInManager.cs`
  (ActiveUserCookieValidator: el bloqueo corta la sesión en el siguiente pedido), `Program.cs:125-128` (5 intentos, 5 minutos).
- **Sin «»:**
  - «Bloqueado hasta (opcional)»: el código separa «(opcional)» en otro `<span>` (L52-54), así que se cita «Bloqueado hasta»;
  - el texto con el estado del bloqueo sale del servidor (`BloqueoUsuario.cs`) y se describe sin citar.
- **Sin confirmar:** nada.

### 4. `seguridad-resetear-contrasena`: Resetear la contraseña de un usuario

- **Parcial:** `Guias/Seguridad/_ResetearContrasena`. **Recorrido:** `seguridad-resetear-contrasena`.
- **Resumen:** Ponerle una contraseña nueva a quien se olvidó la suya.
- **Palabras clave:** contrasena, resetear, clave, olvido, cambiar contrasena, password, acceso, nueva contrasena.
- **Permisos:** `usuarios.resetpassword`.
- **Pantallas:** Seguridad/Index.
- **Fuentes:** `Views/Shared/_SeguridadUsuariosTab.cshtml` (L429-438), `Views/Usuarios/_CambiarPasswordModal_tw.cshtml`,
  `wwwroot/js/seguridad-index.js` (L293-386), `Controllers/UsuariosController.cs` (CambiarPassword, L521-605), `Services/ActiveUserSignInManager.cs`.
- **Sin «»:** los requisitos de la lista. El largo mínimo depende de la configuración (6, o 10 en producción) y por eso no se cita
  ninguno.
- **Sin confirmar:** que resetear no levante un bloqueo por intentos fallidos. `ResetPasswordAsync` no toca `LockoutEnd`, pero eso
  es comportamiento de Identity y no está en el código del ERP. No se menciona.

### 5. `seguridad-baja-usuario`: Dar de baja o reactivar un usuario

- **Parcial:** `Guias/Seguridad/_BajaUsuario`. **Recorrido:** ninguno (baja).
- **Resumen:** Dejar una cuenta inactiva sin borrar su historial, y volver a habilitarla cuando haga falta.
- **Palabras clave:** baja, desactivar, eliminar usuario, reactivar, inactivo, despido, fin de contrato, historial.
- **Permisos:** `usuarios.delete`.
- **Pantallas:** Seguridad/Index, Usuarios/Delete, Usuarios/Details, Seguridad/EditUsuario.
- **Fuentes:** `Views/Shared/_SeguridadUsuariosTab.cshtml` (L377-406, L439-446, L491-501), `Views/Usuarios/Delete_tw.cshtml`,
  `Controllers/UsuariosController.cs` (Desactivar L251-313, Delete L318-442, Reactivar L447-512), `Services/UsuarioService.cs` (L137-152),
  `wwwroot/js/seguridad-index.js` (L488-497, el estado «Inactivo» recarga con los inactivos).
- **Sin «»:** «Es una baja lógica» (`Delete_tw.cshtml:23`) se explica con palabras simples. «Confirmar baja lógica» se cita igual porque es el
  botón.
- **Sin confirmar:** nada. «Desactivar» y «Eliminar» no tocan roles ni contraseña, y «Reactivar» tampoco. El motivo de la baja se
  borra al reactivar y queda en la auditoría.

### 6. `seguridad-confirmar-email`: Confirmar el email de un usuario

- **Parcial:** `Guias/Seguridad/_ConfirmarEmail`. **Recorrido:** ninguno.
- **Resumen:** Marcar como confirmado el email de una cuenta que figura sin confirmar.
- **Palabras clave:** email, correo, confirmar, sin confirmar, verificar, cuenta, detalle usuario, estado.
- **Permisos:** `usuarios.update`.
- **Pantallas:** Seguridad/Index, Usuarios/Details.
- **Fuentes:** `Views/Shared/_SeguridadUsuariosTab.cshtml` (L153-161, L223), `Views/Usuarios/Details_tw.cshtml` (L186-202),
  `Controllers/UsuariosController.cs` (ConfirmarEmail, L649-718), `ViewModels/UsuarioViewModel.cs:80`, `Views/Usuarios/_CreateModal_tw.cshtml:153`,
  `Program.cs:134-135`.
- **Sin «»:** el texto del aviso («El email de esta cuenta todavía no está confirmado.») se describe sin citar. El filtro de estado
  no tiene rótulo visible (solo `aria-label`), así que se lo nombra por su primera opción, «Cualquier estado».
- **Duda:** el artículo dice que hoy el ERP deja entrar también a las cuentas sin confirmar (`Program.cs:134`,
  `RequireConfirmedEmail = false`, con el comentario «útil para testing»). Si el propietario piensa exigirlo en producción, hay que
  sacar esa frase.

### 7. `seguridad-varios-usuarios`: Hacer un cambio a varios usuarios a la vez

- **Parcial:** `Guias/Seguridad/_VariosUsuarios`. **Recorrido:** ninguno (lote).
- **Resumen:** Activar, desactivar, bloquear, sumar un rol o cambiar la sucursal de muchos usuarios juntos.
- **Palabras clave:** lote, masivo, varios usuarios, seleccionar, asignar rol, cambiar sucursal, activar, desactivar, bloquear.
- **Permisos:** `usuarios.update`.
- **Pantallas:** Seguridad/Index.
- **Fuentes:** `Views/Shared/_SeguridadUsuariosTab.cshtml` (L59-104, L199-203, L257-261, L510-571), `wwwroot/js/seguridad-index.js`
  (L222-238, L507-560), `wwwroot/js/shared-ui.js` (confirmador), `Controllers/UsuariosController.cs` (BulkAction, L927-1230).
- **Sin «»:**
  - el texto de la barra («N usuarios seleccionados»), porque lleva un número;
  - el título de la ventana: el HTML dice «Acción masiva» y el JS lo cambia por «Asignar rol en lote» o «Cambiar sucursal en lote».
    Se describe como «la ventana»;
  - el botón que confirma en esa ventana: el HTML dice «Confirmar» y el JS lo cambia por el nombre de la acción. Se describe como
    «el botón de abajo, que repite el nombre de la acción».
- **Permisos de una parte:** activar y desactivar piden `usuarios.delete`; asignar rol, `usuarios.assignroles` (L944-956).
- **Sin confirmar:** nada.

### 8. `seguridad-crear-rol`: Crear, editar o duplicar un rol

- **Parcial:** `Guias/Seguridad/_CrearRol`. **Recorrido:** `seguridad-crear-rol` (solo la parte Crear).
- **Resumen:** Armar un rol nuevo, cambiarle el nombre o la descripción, o copiar uno existente con sus permisos.
- **Palabras clave:** rol, nuevo rol, crear rol, editar rol, duplicar, copia, puesto, perfil.
- **Permisos:** `roles.create`, `roles.update`.
- **Pantallas:** Seguridad/Index.
- **Fuentes:** `Views/Shared/_SeguridadRolesTab.cshtml`, `Views/Seguridad/_CreateRoleModal_tw.cshtml`, `_EditRoleModal_tw.cshtml`,
  `_DuplicateRoleModal_tw.cshtml`, `wwwroot/js/seguridad-roles.js`, `Controllers/SeguridadController.cs` (CreateRol, EditRol,
  DuplicateRol; nombre de la copia en L1314-1330), `ViewModels/RolViewModel.cs`, `Services/GuardiaPrivilegiosService.cs:17`.
- **Sin «»:**
  - «Nombre del Rol» y «Descripción»: los rótulos los arma el `asp-for` con el atributo `Display` del ViewModel, que la prueba de
    rótulos quizá no lee;
  - el placeholder «Ej: Supervisor Comercial».
- **Sin confirmar:** nada.

### 9. `seguridad-estado-rol`: Activar, desactivar o eliminar un rol

- **Parcial:** `Guias/Seguridad/_EstadoRol`. **Recorrido:** ninguno (eliminar es irreversible).
- **Resumen:** Apagar un rol sin borrarlo, volver a prenderlo o eliminarlo para siempre con sus permisos.
- **Palabras clave:** rol, desactivar rol, activar rol, eliminar rol, borrar rol, inactivo, estado.
- **Permisos:** `roles.update`, `roles.delete`.
- **Pantallas:** Seguridad/Index.
- **Fuentes:** `Views/Shared/_SeguridadRolesTab.cshtml` (L158-201), `wwwroot/js/seguridad-roles.js` (L240-250), `wwwroot/js/csp-actions.js`,
  `wwwroot/js/shared-ui.js`, `Controllers/SeguridadController.cs` (ToggleRolActivo L600-663, DeleteRol L665-711), `Services/RolService.cs`
  (DeleteRoleAsync L76-125; permisos efectivos L382-403), `Services/PermissionClaimsTransformation.cs` (sin caché: vale en el siguiente
  pedido).
- **Sin «»:** el texto de las confirmaciones, porque lleva el nombre del rol y la cantidad de usuarios.
- **«Desactivar»/«Activar»:** el texto cambia según el estado. Los dos están literales en el código (L173-175), por eso se citan.
- **Sin confirmar:** nada.

### 10. `seguridad-permisos-rol`: Elegir qué puede hacer un rol

- **Parcial:** `Guias/Seguridad/_PermisosRol`. **Recorrido:** `seguridad-permisos-rol`.
- **Resumen:** Marcar qué puede hacer cada rol en cada módulo del ERP y guardar el cambio.
- **Palabras clave:** permisos, rol, accesos, que puede hacer, modulos, habilitar, restringir, acciones, guardar permisos.
- **Permisos:** `roles.assignpermissions`.
- **Pantallas:** Seguridad/Index, Seguridad/RolDetails (tiene «Configurar permisos»).
- **Fuentes:** `Views/Shared/_SeguridadRolesTab.cshtml` (L179-184), `Views/Shared/_SeguridadPermisosRolTab.cshtml`,
  `wwwroot/js/seguridad-permisos-rol.js`, `Controllers/SeguridadController.cs` (SavePermisosRol, L717-773),
  `Services/GuardiaPrivilegiosService.cs` (L150-175).
- **Sin «»:**
  - los nombres de los grupos y de las acciones, que salen de la base (`RolesPermisosSeeder`);
  - el texto «N cambios sin guardar», porque lleva un número;
  - el placeholder «Ej: usuarios, ventas, caja...».
- **Sin confirmar:** nada.

### 11. `seguridad-copiar-comparar`: Copiar o comparar los permisos de dos roles

- **Parcial:** `Guias/Seguridad/_CopiarCompararPermisos`. **Recorrido:** ninguno (copiar reemplaza todo).
- **Resumen:** Pasarle a un rol los permisos de otro, o ver en qué se diferencian dos o más roles.
- **Palabras clave:** copiar permisos, comparar roles, diferencias, rol origen, permisos, igualar, rol.
- **Permisos:** `roles.assignpermissions`, `roles.view` (comparar solo pide ver).
- **Pantallas:** Seguridad/Index.
- **Fuentes:** `Views/Shared/_SeguridadPermisosRolTab.cshtml` (L155-316), `Views/Seguridad/_CopyPermisosRolModal_tw.cshtml`,
  `Controllers/SeguridadController.cs` (CopyPermisosRol, L775-867), `Services/RolService.cs` (CopyPermisosFromRoleAsync, L782-815),
  `Services/GuardiaPrivilegiosService.cs` (L177-195).
- **Sin «»:** «Rol destino», porque la ventana lo muestra como recuadro con el nombre del rol y no como campo. Las marcas de la tabla
  («Tiene», «No tiene», «Difiere») se describen sin citar.
- **Sin confirmar:** nada.

### 12. `seguridad-auditoria`: Ver quién cambió qué

- **Parcial:** `Guias/Seguridad/_Auditoria`. **Recorrido:** ninguno.
- **Resumen:** Buscar quién hizo cada cambio de usuarios, roles y permisos, y cuándo.
- **Palabras clave:** auditoria, historial, quien, cambios, registro, eventos, seguridad, ingresos fallidos.
- **Permisos:** `roles.view`.
- **Pantallas:** Seguridad/Index.
- **Fuentes:** `Views/Shared/_SeguridadAuditoriaTab.cshtml`, `Controllers/SeguridadController.cs` (L17-23, L70-89),
  `Services/SeguridadAuditoriaService.cs` (L39-64, L81-130), `Areas/Identity/Pages/Account/Login.cshtml.cs:260-275`,
  `Areas/Identity/Pages/Account/Logout.cshtml.cs:113`.
- **Sin «»:**
  - los valores de «Módulo» y «Acción», que salen de los datos;
  - «Ver completo», que lo dibuja el CSS (`seguridad-module.css`, `content:`) y no está en vistas ni scripts: el artículo dice
    «tocalo para leerlo completo»;
  - los encabezados de la tabla, salvo «Entidad»; se los describe («cuándo, quién, qué y sobre qué»).
- **Sin confirmar:** nada.

## Recorridos

Reglas que siguen todos:

- Ninguno envía un formulario. El último paso señala el botón de guardar.
- Las anclas nuevas van con `data-ayuda-ancla`. Los `id` que genera `asp-for` (`UserName`, `Email`, `Password`, `ConfirmPassword`,
  `SucursalId`, `MotivoBloqueo`, `BloqueadoHasta`, `Nombre`, `Descripcion`) no aparecen literales en el código, así que
  `AyudaCatalogoTests.CadaAncla_TieneFormaPermitidaYExisteEnSusVistas` no los encontraría.
- **Anclas de fila.** Se repiten en cada fila y el motor tiene que tomar la primera visible. `applyFilters`
  (`seguridad-index.js:164-174`) oculta filas y reordena las visibles al final del `tbody`, así que `querySelector` puede devolver una oculta.
  Por eso los recorridos de fila empiezan con «Completar» en el buscador.

### `seguridad-crear-usuario`

- **Pantalla:** Seguridad/Index (pestaña Usuarios). **Permisos de pantalla:** `usuarios.view` + `usuarios.create`.
- **Vistas:** `Views/Shared/_SeguridadUsuariosTab.cshtml`, `Views/Usuarios/_CreateModal_tw.cshtml`.
- **Introducción:** Te muestro cómo dar de alta a una persona. No se guarda nada hasta que toques «Guardar Usuario».

| # | Elemento | Ancla propuesta | Acción | Esperar | Opcional | Título | Texto |
|---|---|---|---|---|---|---|---|
| 1 | `_SeguridadUsuariosTab.cshtml:128`, botón `.btn-open-create-user` (sin id; hay otro igual en la lista vacía, L469) | `[data-ayuda-ancla="seguridad-nuevo-usuario"]` en los dos botones | Tocar | `#createUserCard` (se carga por AJAX) | sí: solo con `usuarios.create` | Nuevo usuario | Tocá «Nuevo usuario» para abrir la ventana del alta. |
| 2 | `_CreateModal_tw.cshtml:63`, `div` del campo Usuario | `[data-ayuda-ancla="seguridad-crear-usuario-nombre"]` | Completar | — | no | Usuario | Escribí el nombre con el que va a entrar, por ejemplo vendedor2. Sin espacios ni tildes. |
| 3 | `_CreateModal_tw.cshtml:72`, `div` del campo Email | `[data-ayuda-ancla="seguridad-crear-usuario-email"]` | Completar | — | no | Email | Escribí su email. No puede estar usado en otra cuenta. |
| 4 | `_CreateModal_tw.cshtml:79`, `div` del campo Contraseña (con la ayuda `#createPasswordHelp`) | `[data-ayuda-ancla="seguridad-crear-usuario-contrasena"]` | Completar | — | no | Contraseña | Escribí la contraseña. Debajo dice qué tiene que tener. |
| 5 | `_CreateModal_tw.cshtml:88`, `div` de Confirmar contraseña | `[data-ayuda-ancla="seguridad-crear-usuario-confirmar"]` | Completar | — | no | Repetila | Escribí la misma contraseña otra vez. |
| 6 | `_CreateModal_tw.cshtml:121`, `fieldset` de Roles | `[data-ayuda-ancla="seguridad-crear-usuario-roles"]` | Completar | — | no | Roles | Marcá al menos un rol. La persona va a poder hacer lo que permite cada uno. |
| 7 | `_CreateModal_tw.cshtml:141`, `div` con Sucursal y «Usuario activo» | `[data-ayuda-ancla="seguridad-crear-usuario-asignacion"]` | Completar | — | no | Sucursal y estado | Elegí la sucursal si corresponde. Con «Usuario activo» marcado, puede entrar desde ya. |
| 8 | `_CreateModal_tw.cshtml:172`, `#submitCreateUser` | `#submitCreateUser` (ya existe) | Mirar | — | no | Guardar | Cuando esté todo, tocá «Guardar Usuario». El recorrido termina acá. |

### `seguridad-editar-usuario`

- **Pantallas:** Seguridad/Index (pestaña Usuarios) y, desde el paso 3, Seguridad/EditUsuario. **Permisos de pantalla:**
  `usuarios.view` + `usuarios.update`.
- **Vistas:** `Views/Shared/_SeguridadUsuariosTab.cshtml`, `Views/Seguridad/EditUsuario_tw.cshtml`.
- **Introducción:** Te muestro cómo cambiar los datos, los roles o la sucursal de un usuario.
- **Cambio de pantalla:** en el paso 2 (el enlace «Editar» navega con GET). Del paso 3 en adelante, `Pantalla` = Seguridad/EditUsuario.

| # | Elemento | Ancla propuesta | Acción | Esperar | Opcional | Título | Texto |
|---|---|---|---|---|---|---|---|
| 1 | `_SeguridadUsuariosTab.cshtml:113`, `#searchUsuarios` | `#searchUsuarios` (ya existe) | Completar | — | no | Buscá al usuario | Escribí su nombre, su usuario o su email. La lista se achica mientras escribís. |
| 2 | `_SeguridadUsuariosTab.cshtml:370`, enlace «Editar» de la fila (sin id) | `[data-ayuda-ancla="seguridad-fila-editar"]` en el `<a>`, en cada fila | Tocar | cambio de pantalla a Seguridad/EditUsuario | sí: solo con `usuarios.update` | Editar | Tocá «Editar» (el lápiz) en la fila del usuario. Se abre su página de edición. |
| 3 | `EditUsuario_tw.cshtml:89`, `section` «Datos de acceso» | `[data-ayuda-ancla="seguridad-editar-acceso"]` | Completar | — | no | Datos de acceso | Acá están el nombre con el que entra y su email. Si cambiás el nombre, tiene que entrar con el nuevo. |
| 4 | `EditUsuario_tw.cshtml:149`, `div` de Roles | `[data-ayuda-ancla="seguridad-editar-roles"]` | Completar | — | sí: cambiarlos pide `usuarios.assignroles` (las casillas se ven igual) | Roles | Marcá los roles que tiene que tener y desmarcá los que ya no. |
| 5 | `EditUsuario_tw.cshtml:180`, `div` de Sucursal | `[data-ayuda-ancla="seguridad-editar-sucursal"]` | Completar | — | no | Sucursal | Elegí la sucursal donde trabaja. |
| 6 | `EditUsuario_tw.cshtml:193`, `div` de «Usuario activo» (las dos ramas) | `[data-ayuda-ancla="seguridad-editar-activo"]` | Mirar | — | no (sin `usuarios.delete` se ve deshabilitada) | Usuario activo | Si lo desmarcás, la cuenta queda dada de baja y no puede entrar. |
| 7 | `EditUsuario_tw.cshtml:223`, `#edit-user-footer-actions` | `#edit-user-footer-actions` (ya existe) | Mirar | — | no | Guardar | Cuando esté todo, tocá «Guardar cambios». El recorrido termina acá. |

### `seguridad-bloquear-usuario`

- **Pantalla:** Seguridad/Index (pestaña Usuarios). **Permisos de pantalla:** `usuarios.view` + `usuarios.update`.
- **Vistas:** `Views/Shared/_SeguridadUsuariosTab.cshtml`, `Views/Usuarios/_BloquearUsuarioModal_tw.cshtml`.
- **Introducción:** Te muestro cómo bloquear a un usuario. Para desbloquear, mirá el artículo.
- **Elegir la fila:** primero el buscador. «Bloquear» solo aparece en cuentas activas que no están bloqueadas. Si no hay ninguna
  visible, el paso 2 falta y el motor muestra el globo final.

| # | Elemento | Ancla propuesta | Acción | Esperar | Opcional | Título | Texto |
|---|---|---|---|---|---|---|---|
| 1 | `_SeguridadUsuariosTab.cshtml:113`, `#searchUsuarios` | `#searchUsuarios` (ya existe) | Completar | — | no | Buscá al usuario | Escribí su nombre, su usuario o su email. |
| 2 | `_SeguridadUsuariosTab.cshtml:422`, botón `.btn-block-user` de la fila | `[data-ayuda-ancla="seguridad-fila-bloquear"]` en el botón, en cada fila | Tocar | `#blockUserCard` (AJAX) | sí: `usuarios.update` y una cuenta activa sin bloqueo | Bloquear | Tocá «Bloquear» (el candado) en la fila del usuario. |
| 3 | `_BloquearUsuarioModal_tw.cshtml:41`, `div` del motivo | `[data-ayuda-ancla="seguridad-bloquear-motivo"]` | Completar | — | no | Motivo | Escribí por qué lo bloqueás. Es obligatorio y queda en la auditoría. |
| 4 | `_BloquearUsuarioModal_tw.cshtml:51`, `div` de «Bloqueado hasta» | `[data-ayuda-ancla="seguridad-bloquear-hasta"]` | Completar | — | no | Hasta cuándo | Elegí la fecha y la hora de fin. Si lo dejás vacío, dura hasta que lo desbloquees. |
| 5 | `_BloquearUsuarioModal_tw.cshtml:70`, `#submitBlockUser` | `#submitBlockUser` (ya existe) | Mirar | — | no | Confirmar | Cuando esté todo, tocá «Confirmar bloqueo». El recorrido termina acá. |

### `seguridad-resetear-contrasena`

- **Pantalla:** Seguridad/Index (pestaña Usuarios). **Permisos de pantalla:** `usuarios.view` + `usuarios.resetpassword`.
- **Vistas:** `Views/Shared/_SeguridadUsuariosTab.cshtml`, `Views/Usuarios/_CambiarPasswordModal_tw.cshtml`.
- **Introducción:** Te muestro cómo ponerle una contraseña nueva a un usuario.

| # | Elemento | Ancla propuesta | Acción | Esperar | Opcional | Título | Texto |
|---|---|---|---|---|---|---|---|
| 1 | `_SeguridadUsuariosTab.cshtml:113`, `#searchUsuarios` | `#searchUsuarios` (ya existe) | Completar | — | no | Buscá al usuario | Escribí su nombre, su usuario o su email. |
| 2 | `_SeguridadUsuariosTab.cshtml:432`, botón `.btn-change-pass` de la fila | `[data-ayuda-ancla="seguridad-fila-contrasena"]` en el botón, en cada fila | Tocar | `#changePassCard` (AJAX) | sí: solo con `usuarios.resetpassword` | Resetear contraseña | Tocá el candado con una flecha en la fila del usuario. En el celular dice «Contraseña». |
| 3 | `_CambiarPasswordModal_tw.cshtml:60`, `#newPasswordInput` | `#newPasswordInput` (ya existe) | Completar | — | no | Nueva contraseña | Escribí la contraseña nueva. El ojo de la derecha la muestra. |
| 4 | `_CambiarPasswordModal_tw.cshtml:74`, `#passwordRequirements` | `#passwordRequirements` (ya existe) | Mirar | — | no | Requisitos | Cada requisito se marca cuando la contraseña lo cumple. |
| 5 | `_CambiarPasswordModal_tw.cshtml:118`, `#confirmPasswordInput` | `#confirmPasswordInput` (ya existe) | Completar | — | no | Repetila | Escribila otra vez. Debajo te dice si coinciden. |
| 6 | `_CambiarPasswordModal_tw.cshtml:133`, `#submitChangePass` | `#submitChangePass` (ya existe) | Mirar | — | no | Resetear | Cuando esté todo, tocá «Resetear contraseña». El recorrido termina acá. |

### `seguridad-crear-rol`

- **Pantalla:** Seguridad/Index (pestaña Roles). **Permisos de pantalla:** `roles.view` + `roles.create`.
- **Vistas:** `Views/Shared/_SeguridadRolesTab.cshtml`, `Views/Seguridad/_CreateRoleModal_tw.cshtml`.
- **Introducción:** Te muestro cómo crear un rol. Los permisos se eligen después.

| # | Elemento | Ancla propuesta | Acción | Esperar | Opcional | Título | Texto |
|---|---|---|---|---|---|---|---|
| 1 | `_SeguridadRolesTab.cshtml:64`, botón `.btn-open-create-role` (sin id; otro igual en la lista vacía, L224) | `[data-ayuda-ancla="seguridad-nuevo-rol"]` en los dos botones | Tocar | `#createRoleCard` (AJAX) | sí: solo con `roles.create` | Nuevo rol | Tocá «Nuevo rol» para abrir la ventana. |
| 2 | `_CreateRoleModal_tw.cshtml:34`, `div` del nombre | `[data-ayuda-ancla="seguridad-crear-rol-nombre"]` | Completar | — | no | Nombre | Escribí el nombre del rol, por ejemplo Cajero. |
| 3 | `_CreateRoleModal_tw.cshtml:41`, `div` de la descripción | `[data-ayuda-ancla="seguridad-crear-rol-descripcion"]` | Completar | — | no | Descripción | Si querés, contá para quién es el rol. |
| 4 | `_CreateRoleModal_tw.cshtml:48`, `label` de «Rol activo» | `[data-ayuda-ancla="seguridad-crear-rol-activo"]` | Mirar | — | no | Rol activo | Un rol inactivo no da ningún permiso. Dejalo marcado. |
| 5 | `_CreateRoleModal_tw.cshtml:62`, `#submitCreateRole` | `#submitCreateRole` (ya existe) | Mirar | — | no | Guardar | Cuando esté todo, tocá «Guardar rol». El recorrido termina acá. |

### `seguridad-permisos-rol`

- **Pantalla:** Seguridad/Index, pestaña Roles en los pasos 1-2 y pestaña Permisos de Rol desde el 3. **Permisos de pantalla:**
  `roles.view`.
- **Vistas:** `Views/Shared/_SeguridadRolesTab.cshtml`, `Views/Shared/_SeguridadPermisosRolTab.cshtml`.
- **Introducción:** Te muestro cómo elegir qué puede hacer un rol. Nada cambia hasta que toques «Guardar permisos».
- **Cambio de pantalla:** en el paso 2 (enlace GET a `?tab=permisos-rol&roleId=…`). Las dos pantallas son Seguridad/Index, así que
  el motor necesita algo más que Controlador/Acción para saber que llegó (ver «Dudas para el coordinador», 1).

| # | Elemento | Ancla propuesta | Acción | Esperar | Opcional | Título | Texto |
|---|---|---|---|---|---|---|---|
| 1 | `_SeguridadRolesTab.cshtml:42`, `#searchRoles` | `#searchRoles` (ya existe) | Completar | — | no | Buscá el rol | Escribí el nombre del rol. |
| 2 | `_SeguridadRolesTab.cshtml:179`, enlace «Permisos» de la fila (sin id) | `[data-ayuda-ancla="seguridad-fila-permisos"]` en el `<a>`, en cada fila | Tocar | cambio de pantalla; esperar `#permissionsGroups` | no | Permisos | Tocá «Permisos» (el escudo) en la fila del rol. Se abren sus permisos. |
| 3 | `_SeguridadPermisosRolTab.cshtml:124`, `#searchPermissionModules` | `#searchPermissionModules` (ya existe) | Completar | — | no | Buscá un módulo | Escribí el módulo que querés cambiar, por ejemplo ventas. |
| 4 | `_SeguridadPermisosRolTab.cshtml:360`, `#permissionsGroups` | `#permissionsGroups` (ya existe) | Completar | — | no | Marcá lo que puede hacer | Cada casilla es una acción del módulo. Marcá las que el rol puede hacer y desmarcá las otras. |
| 5 | `_SeguridadPermisosRolTab.cshtml:398`, `div` con «Todo» y «Ninguno» del módulo | `[data-ayuda-ancla="seguridad-permisos-todo"]`, en cada módulo | Mirar | — | sí: solo con `roles.assignpermissions` | Todo o nada | «Todo» marca todas las acciones del módulo y «Ninguno» las desmarca. |
| 6 | `_SeguridadPermisosRolTab.cshtml:445`, `#permissionsSaveBar` | `#permissionsSaveBar` (ya existe) | Mirar | — | sí: solo con `roles.assignpermissions` | Cambios sin guardar | Acá ves cuántos cambios hiciste. «Descartar» los deshace. |
| 7 | `_SeguridadPermisosRolTab.cshtml:454`, `#permissionsSave` | `#permissionsSave` (ya existe) | Mirar | — | sí: solo con `roles.assignpermissions` | Guardar | Cuando esté todo, tocá «Guardar permisos». El recorrido termina acá. |

Alternativa sin cambio de pantalla: empezar en la pestaña Permisos de Rol con un paso «Completar» en `#permissionRoleSelect`
(L108). No la recomiendo, porque elegir el rol envía el formulario GET (`seguridad-permisos-rol.js:216-231`, `requestSubmit`) y
recarga la página en medio del paso.

## Dudas para el coordinador

1. **Pantalla por pestaña.** En `seguridad-permisos-rol` las dos pantallas son Seguridad/Index. Para retomar el recorrido después
   de navegar, el motor tiene que distinguir la pestaña: el parámetro `tab` o que aparezca el `Esperar` del paso siguiente.
2. **Esc cierra también la ventana.** `bindEscapeToState` (`seguridad-module.js:186-194`) cierra cualquier ventana de Seguridad con
   Esc, a nivel `document`. Si el recorrido termina con Esc, además se cierra la ventana y se pierde lo escrito. Hace falta que el
   motor frene la propagación o que lo tolere.
3. **Foco atrapado.** Las ventanas de Usuarios (`data-modal-foco`: alta, bloqueo, desbloqueo, contraseña) atrapan el Tab
   (`seguridad-module.js:111-138`). Si el foco está afuera, Tab lo devuelve al primer campo de la ventana, así que con teclado no se
   llega a los botones del globo. Las ventanas de Roles no tienen esa marca.
4. **Clic en el fondo.** Tocar el fondo de una ventana la cierra (`bindModalFrame`, `seguridad-module.js:172`). Si la capa del recorrido deja pasar ese
   clic, la ventana se cierra a mitad del recorrido.
5. **Anclas de fila.** El motor tiene que tomar la primera coincidencia visible, no la primera del DOM (ver «Reglas que siguen
   todos»).
6. **Confirmar email.** ¿Se mantiene la frase «Hoy el ERP deja entrar también a las cuentas sin confirmar»? Depende de si
   `RequireConfirmedEmail` va a seguir en `false` en producción.
