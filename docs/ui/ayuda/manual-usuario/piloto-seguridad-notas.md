# Piloto «Usuarios y Seguridad»: problemas de uso encontrados al escribir las guías

Informados, no corregidos. Completan los 15 del relevamiento. Cuando uno amplía o corrige un punto de esa lista, lo dice.
Los artículos describen la pantalla tal como está hoy.

## Usuarios

1. **Los botones de las filas son solo íconos.** Desde 640 px el texto se oculta y queda solo en el `title`
   (`wwwroot/css/shared-components.css:604-612`). La fila de un usuario puede tener siete íconos, y tres son candados: bloquear,
   desbloquear y resetear la contraseña (`Views/Shared/_SeguridadUsuariosTab.cshtml:360-447`). Amplía el punto 4 del relevamiento:
   el mismo botón dice «Resetear contraseña» en el `title` y «Contraseña» en el rótulo, que solo se ve en el celular (L432-437).
2. **Resetear la contraseña no muestra ningún mensaje.** El servidor contesta éxito sin `TempData` (`Controllers/UsuariosController.cs:595`)
   y el script cierra la ventana y recarga la lista (`wwwroot/js/seguridad-index.js:382-385`). Quien la resetea no sabe si
   funcionó. Bloquear y desbloquear sí avisan (`UsuariosController.cs:815`, `:892`).
3. **«Confirmar email» promete algo que no cambia.** El mensaje de éxito dice «Ahora puede iniciar sesión.»
   (`UsuariosController.cs:695`), pero el ingreso no exige el email confirmado (`Program.cs:133-135`). Además, las cuentas nuevas
   nacen confirmadas (`ViewModels/UsuarioViewModel.cs:80`, `Views/Usuarios/_CreateModal_tw.cshtml:153`), y cambiar el email en la
   edición no las vuelve a «Sin confirmar» (`Services/UsuarioService.cs:128-129`). El estado y el botón casi no tienen uso.
4. **«Nuevo usuario» se ofrece a quien no puede terminar el alta.** El botón aparece con `usuarios.create`
   (`_SeguridadUsuariosTab.cshtml:126-131`). Pero el alta exige al menos un rol, y marcar cualquier rol exige `usuarios.assignroles`
   (`UsuariosController.cs:170`, `Services/GuardiaPrivilegiosService.cs:15`). Sin ese permiso la persona completa todo y el error
   aparece recién al guardar.
5. **Las casillas de roles de la edición se ven habilitadas sin permiso para cambiarlas.** Se muestran a quien tiene
   `usuarios.update` (`Views/Seguridad/EditUsuario_tw.cshtml:151-176`). Sin `usuarios.assignroles`, el servidor rechaza el guardado
   con 403 (`Controllers/SeguridadController.cs:205-215`). «Usuario activo», en cambio, sí se deshabilita y explica por qué
   (L206-216).
6. **La barra de lote muestra acciones que el servidor después rechaza.** Con `usuarios.update` se ven las cinco acciones
   (`_SeguridadUsuariosTab.cshtml:59-97`), pero activar y desactivar piden `usuarios.delete` y asignar rol pide
   `usuarios.assignroles` (`UsuariosController.cs:944-956`). El rechazo llega como «No tenés permisos para ejecutar esta acción
   masiva.».
7. **«Baja lógica» es un término técnico.** Aparece en la página de baja: «Es una baja lógica…» y el botón «Confirmar baja
   lógica» (`Views/Usuarios/Delete_tw.cshtml:23`, `:84-88`). Se suma al punto 7 del relevamiento.
8. **Los filtros de la lista no tienen rótulo visible.** Rol, sucursal, estado y orden tienen solo `aria-label`
   (`_SeguridadUsuariosTab.cshtml:135-175`). La guía tiene que nombrar el filtro de estado por su primera opción, «Cualquier
   estado».
9. **Al desbloquear no se ve el motivo del bloqueo.** La ventana muestra el tipo y la fecha
   (`Views/Usuarios/_DesbloquearUsuarioModal_tw.cshtml:34`, `Helpers/BloqueoUsuario.cs`), pero el motivo solo queda en la auditoría
   (`UsuariosController.cs:796`, `AgregarEventoBloqueo`).

## Roles y permisos

10. **Corrige el punto 6 del relevamiento.**
    - Desactivar un rol confirma en azul (`data-confirm-tone="primary"`, `Views/Shared/_SeguridadRolesTab.cshtml:162-163`), no en
      rojo, con el título genérico «Confirmar acción» y el botón «Confirmar» (`wwwroot/js/shared-ui.js:225`, `:241`).
    - Eliminar un rol, que no se puede deshacer, usa el mismo botón genérico «Confirmar», en rojo (`wwwroot/js/seguridad-roles.js:249`).
    - El título «Acción masiva» de la ventana de lote lo reemplaza el script (`seguridad-index.js:226`, `:232`): solo se ve si el
      script falla.
11. **Copiar permisos reemplaza todo sin una segunda confirmación.** El único aviso es el texto «Se reemplazarán los permisos
    actuales del rol destino.» (`Views/Seguridad/_CopyPermisosRolModal_tw.cshtml:17`). El servidor borra los permisos del destino y
    copia los del origen (`Services/RolService.cs:802-803`). Afecta a todos los usuarios del rol y no se puede deshacer.
12. **Textos técnicos en las ventanas de rol.**
    - «Si queda inactivo, deja de ser utilizable en el flujo operativo y no debe aportar permisos efectivos.»
      (`_CreateRoleModal_tw.cshtml:52`).
    - «El estado del rol impacta su disponibilidad y el cálculo de permisos efectivos.» (`_EditRoleModal_tw.cshtml:51`).
    - El placeholder «Alcance funcional y criterio de uso del rol.» (`_CreateRoleModal_tw.cshtml:45`).
13. **Los mensajes de rechazo muestran claves técnicas.** La guardia agrega entre paréntesis las claves de los permisos, como
    `ventas.view` (`Services/GuardiaPrivilegiosService.cs:89`, `:125`, `:138`, `:174`, `:194`, `:206`). Se suma al punto 7 del
    relevamiento, que las señalaba en la matriz.

## Auditoría

14. **No se puede buscar lo que le hicieron a una cuenta.** El filtro «Usuario» busca a quien hizo la acción
    (`Services/SeguridadAuditoriaService.cs:94-95`). La cuenta afectada va en «Entidad», que no tiene filtro.
15. **Datos técnicos en la tabla.**
    - Acciones con códigos internos o en inglés: «LoginFallido», «Reset Password», «fijar-precio».
    - Módulos escritos de dos formas: «Seguridad» y otros en minúscula, como «precios» o «documentos».
    - Las entradas y salidas ponen como entidad `Usuario:<id interno>` (`Areas/Identity/Pages/Account/Login.cshtml.cs:275`,
      `Logout.cshtml.cs:113`), mientras que el resto pone el nombre.
    - Las denegaciones al activar, desactivar o eliminar un rol, y el detalle de un rol duplicado, guardan el id del rol en lugar del
      nombre (`SeguridadController.cs:610`, `:677`, `:585`).
16. **Los intentos de ingreso fallidos se agrupan.** Si se repiten desde la misma IP dentro de la ventana de tiempo, la auditoría
    los anota una sola vez (`SeguridadAuditoriaService.cs:39-58`). Quien la mira no puede saber cuántos fueron.
17. **La auditoría depende del permiso de ver roles.** La pestaña se ve con `roles.view` (`SeguridadController.cs:17-23`,
    `Views/Shared/_SeguridadTabNav.cshtml:16-24`). No se puede dar acceso a la auditoría sin dar acceso a los roles, ni al revés.
