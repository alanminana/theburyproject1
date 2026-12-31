namespace TheBuryProject.Helpers.Ayuda
{
    /// <summary>
    /// Guías y recorridos de Usuarios y permisos (pantalla Seguridad y sus ventanas). <see cref="CatalogoAyuda"/> los junta con los demás
    /// módulos. Seguridad/Index no pide permisos (cada pestaña pide el suyo): los recorridos piden en <c>PermisosTarea</c> el de la pestaña y
    /// el de la tarea. Matriz y lo que todavía no tiene recorrido: <c>docs/ui/ayuda/manual-usuario/cobertura.md</c>.
    /// </summary>
    internal static class AyudaSeguridad
    {
        public const string Clave = "seguridad";

        private static readonly PermisoAyuda UsuariosVer = new("usuarios", "view");
        private static readonly PermisoAyuda UsuariosCrear = new("usuarios", "create");
        private static readonly PermisoAyuda UsuariosEditar = new("usuarios", "update");
        private static readonly PermisoAyuda UsuariosBaja = new("usuarios", "delete");
        private static readonly PermisoAyuda UsuariosClave = new("usuarios", "resetpassword");
        private static readonly PermisoAyuda UsuariosRoles = new("usuarios", "assignroles");
        private static readonly PermisoAyuda RolesVer = new("roles", "view");
        private static readonly PermisoAyuda RolesCrear = new("roles", "create");
        private static readonly PermisoAyuda RolesEditar = new("roles", "update");
        private static readonly PermisoAyuda RolesBorrar = new("roles", "delete");
        private static readonly PermisoAyuda RolesPermisos = new("roles", "assignpermissions");

        private static readonly PantallaAyuda SeguridadIndex = new("Seguridad", "Index");
        private static readonly PantallaAyuda EditUsuario = new("Seguridad", "EditUsuario");
        private static readonly PantallaAyuda UsuarioDetalle = new("Usuarios", "Details");
        private static readonly PantallaAyuda UsuarioBaja = new("Usuarios", "Delete");

        private const string VistaUsuarios = "Views/Shared/_SeguridadUsuariosTab.cshtml";
        private const string VistaRoles = "Views/Shared/_SeguridadRolesTab.cshtml";
        private const string VistaPermisos = "Views/Shared/_SeguridadPermisosRolTab.cshtml";
        private const string VistaPestanas = "Views/Shared/_SeguridadTabNav.cshtml";
        private const string Introduccion =
            "Te acompaño sobre la pantalla: vos tocás y escribís, y el recorrido no guarda nada. Salís con Esc cuando quieras.";

        private static string Ancla(string nombre) => $"[data-ayuda-ancla=\"seguridad-{nombre}\"]";

        // Los botones de una fila se repiten en cada fila: primero se busca a la persona, y el recorrido señala la primera fila que se ve.
        // En el celular los filtros empiezan plegados detrás de «Filtros» (en pantallas anchas ese botón no se ve y el paso se saltea). Es
        // «Completar» y no «Tocar»: si ya están abiertos, tocarlo los cerraría.
        private static readonly PasoRecorrido AbrirFiltros = new(Ancla("filtros"), "Filtros",
            "Si no ves el «Estado», tocá «Filtros» para abrirlos.", AccionPaso.Completar, Opcional: true);

        private static readonly PasoRecorrido BuscarUsuario = new("#searchUsuarios", "Buscá a la persona",
            "Escribí su nombre, su usuario o su email. La lista se achica mientras escribís.", AccionPaso.Completar);

        // Varios usuarios a la vez: se busca o se filtra, se marcan y aparece la barra con las acciones, que piden confirmar.
        private static readonly PasoRecorrido BuscarVarios = new("#searchUsuarios", "Buscá o filtrá",
            "Dejá en la lista a las personas que querés cambiar: buscá por nombre o usá los filtros de rol, sucursal y estado.",
            AccionPaso.Completar);
        private static readonly PasoRecorrido MarcarTodos = new("#selectAll", "Marcalas",
            "Tocá la casilla de arriba de la lista para marcar a todos los que se ven. También podés marcar uno por uno en su fila.",
            AccionPaso.Tocar);
        private static readonly PasoRecorrido BarraVarios = new("#bulkBar", "Los marcados",
            "Arriba aparece una barra con cuántos marcaste y lo que podés hacer con ellos.");
        private static readonly PasoRecorrido ConfirmarVarios = new("#confirmModalAction", "Confirmar",
            "Revisá a cuántos se aplica y tocá «Confirmar». El recorrido termina acá: lo confirmás vos.");

        private static readonly string[] VistasVarios = [VistaUsuarios, "Views/Shared/_ConfirmModal.cshtml"];

        // Seguridad/Index sin «?tab» abre «Usuarios» a quien la puede ver: los recorridos de las otras pestañas empiezan tocándola.
        private static readonly PasoRecorrido PestanaRoles = new(Ancla("tab-roles"), "Roles", "Tocá la pestaña «Roles».",
            AccionPaso.Tocar, Navega: true);
        private static readonly PasoRecorrido BuscarRol = new("#searchRoles", "Buscá el rol", "Escribí su nombre.", AccionPaso.Completar);

        public static readonly ModuloAyuda Modulo = new(Clave, "Usuarios y permisos", "admin_panel_settings",
            "Cómo dar de alta a una persona, qué puede hacer cada rol, cómo bloquear o dar de baja una cuenta y quién cambió qué.");

        public static readonly IReadOnlyList<RecorridoAyuda> Recorridos =
        [
            new("seguridad-crear-usuario", "Crear un usuario", Introduccion, SeguridadIndex, [],
                [VistaUsuarios, "Views/Usuarios/_CreateModal_tw.cshtml"],
                [
                    new(Ancla("nuevo-usuario"), "Abrí la ventana", "Tocá «Nuevo usuario».", AccionPaso.Tocar),
                    new(Ancla("usuario-acceso"), "Datos de acceso",
                        "Escribí el usuario con el que va a entrar, su email y la contraseña dos veces. Debajo de cada campo dice qué acepta.",
                        AccionPaso.Completar),
                    new(Ancla("usuario-roles"), "Roles",
                        "Marcá al menos un rol. La persona va a poder hacer lo que permiten los roles marcados.", AccionPaso.Completar),
                    new(Ancla("usuario-sucursal"), "Sucursal y estado",
                        "Elegí su sucursal, si corresponde. Sin «Usuario activo», la cuenta se crea pero no puede entrar.", AccionPaso.Completar),
                    new("#submitCreateUser", "Guardar",
                        "Revisá los datos y tocá «Guardar Usuario». El recorrido termina acá: guardás vos.")
                ],
                PermisosTarea: [UsuariosVer, UsuariosCrear]),
            new("seguridad-editar-usuario", "Cambiar los datos de un usuario", Introduccion, SeguridadIndex, [],
                [VistaUsuarios, "Views/Seguridad/EditUsuario_tw.cshtml"],
                [
                    BuscarUsuario,
                    new(Ancla("editar"), "Abrí su página", "Tocá «Editar» (el lápiz) en su fila.", AccionPaso.Tocar),
                    new(Ancla("editar-acceso"), "Datos de acceso", "Acá cambiás el usuario con el que entra y su email.",
                        AccionPaso.Completar, Pantalla: EditUsuario),
                    new(Ancla("editar-asignacion"), "Roles, sucursal y estado",
                        "Marcá o desmarcá roles y cambiá la sucursal. «Usuario activo» solo se puede cambiar con permiso para dar de baja.",
                        AccionPaso.Completar, Pantalla: EditUsuario),
                    new(Ancla("editar-guardar"), "Guardar",
                        "Tocá «Guardar cambios» cuando esté todo. El recorrido termina acá.", Pantalla: EditUsuario)
                ],
                PermisosTarea: [UsuariosVer, UsuariosEditar]),
            new("seguridad-bloquear-usuario", "Bloquear un usuario", Introduccion, SeguridadIndex, [],
                [VistaUsuarios, "Views/Usuarios/_BloquearUsuarioModal_tw.cshtml"],
                [
                    BuscarUsuario,
                    new(Ancla("bloquear"), "Abrí la ventana",
                        "Tocá «Bloquear» (el candado) en su fila. Si no está, la cuenta ya está bloqueada o dada de baja.", AccionPaso.Tocar),
                    new(Ancla("bloqueo-motivo"), "El motivo",
                        "Escribí por qué la bloqueás. Es obligatorio y queda en la auditoría.", AccionPaso.Completar),
                    new(Ancla("bloqueo-hasta"), "Hasta cuándo",
                        "Si es por un tiempo, elegí la fecha y la hora. Vacío, queda bloqueada hasta que alguien la desbloquee.", AccionPaso.Completar),
                    new("#submitBlockUser", "Confirmar", "Tocá «Confirmar bloqueo» cuando esté todo. El recorrido termina acá.")
                ],
                PermisosTarea: [UsuariosVer, UsuariosEditar]),
            new("seguridad-resetear-contrasena", "Resetear la contraseña", Introduccion, SeguridadIndex, [],
                [VistaUsuarios, "Views/Usuarios/_CambiarPasswordModal_tw.cshtml"],
                [
                    BuscarUsuario,
                    new(Ancla("contrasena"), "Abrí la ventana",
                        "Tocá el candado con una flecha en su fila. En el celular dice «Contraseña».", AccionPaso.Tocar),
                    new(Ancla("clave-nueva"), "La contraseña nueva",
                        "Escribila. Abajo se marcan los requisitos a medida que los cumplís.", AccionPaso.Completar),
                    new(Ancla("clave-confirmar"), "Repetila", "Escribila otra vez, igual.", AccionPaso.Completar),
                    new("#submitChangePass", "Confirmar",
                        "Tocá «Resetear contraseña» cuando esté todo. El recorrido termina acá.")
                ],
                PermisosTarea: [UsuariosVer, UsuariosClave]),
            new("seguridad-crear-rol", "Crear un rol", Introduccion, SeguridadIndex, [],
                [VistaPestanas, VistaRoles, "Views/Seguridad/_CreateRoleModal_tw.cshtml"],
                [
                    PestanaRoles,
                    new(Ancla("nuevo-rol"), "Abrí la ventana", "Tocá «Nuevo rol».", AccionPaso.Tocar),
                    new(Ancla("rol-nombre"), "El nombre",
                        "Escribí un nombre que diga qué hace quien lo tiene, por ejemplo Cajero de la tarde.", AccionPaso.Completar),
                    new(Ancla("rol-descripcion"), "Para qué sirve",
                        "Una línea que explique cuándo usarlo ayuda a elegir el rol correcto después.", AccionPaso.Completar),
                    new("#submitCreateRole", "Guardar",
                        "Tocá «Guardar rol». El rol nace sin permisos: después se los das con el escudo de su fila. El recorrido termina acá.")
                ],
                PermisosTarea: [RolesVer, RolesCrear]),
            new("seguridad-permisos-rol", "Elegir qué puede hacer un rol", Introduccion, SeguridadIndex, [],
                [VistaPestanas, VistaRoles, VistaPermisos],
                [
                    PestanaRoles,
                    BuscarRol,
                    new(Ancla("rol-permisos"), "Abrí sus permisos", "Tocá «Configurar permisos» (el escudo) en su fila. En el celular dice «Permisos».", AccionPaso.Tocar, Navega: true),
                    new(Ancla("permisos-rol"), "El rol", "Estás cambiando los permisos de este rol. Para pasar a otro, elegilo en la lista."),
                    new("#permissionsGroups", "Qué puede hacer",
                        "Cada módulo tiene sus permisos. Marcá lo que el rol puede hacer y desmarcá lo que no.", AccionPaso.Completar),
                    new("#permissionsSaveBar", "Guardar",
                        "Acá dice si quedaron cambios sin guardar. Tocá «Guardar permisos» para aplicarlos o «Descartar» para dejarlos como estaban. El recorrido termina acá.")
                ],
                PermisosTarea: [RolesVer, RolesPermisos]),

            // ── Varios usuarios a la vez (la barra aparece con usuarios.update; cada acción pide además el suyo, UsuariosController.BulkAction) ──
            new("seguridad-varios-activar", "Activar varios usuarios", Introduccion, SeguridadIndex, [], VistasVarios,
                [
                    BuscarVarios,
                    MarcarTodos,
                    BarraVarios,
                    new("[data-seguridad-bulk-action=\"activar\"]", "Activar",
                        "«Activar» se aplica en el acto, sin preguntar: los marcados vuelven a poder entrar. El recorrido termina acá: lo tocás vos.")
                ],
                PermisosTarea: [UsuariosVer, UsuariosEditar, UsuariosBaja]),
            new("seguridad-varios-desactivar", "Desactivar varios usuarios", Introduccion, SeguridadIndex, [], VistasVarios,
                [
                    BuscarVarios,
                    MarcarTodos,
                    BarraVarios,
                    new("[data-seguridad-bulk-action=\"desactivar\"]", "Desactivar",
                        "Tocá «Desactivar»: dejan de poder entrar y su historial queda. Se abre una confirmación con cuántos cambian.",
                        AccionPaso.Tocar),
                    ConfirmarVarios
                ],
                PermisosTarea: [UsuariosVer, UsuariosEditar, UsuariosBaja]),
            new("seguridad-varios-bloquear", "Bloquear varios usuarios", Introduccion, SeguridadIndex, [], VistasVarios,
                [
                    BuscarVarios,
                    MarcarTodos,
                    BarraVarios,
                    new("[data-seguridad-bulk-action=\"bloquear\"]", "Bloquear",
                        "Tocá «Bloquear»: no pueden entrar hasta que alguien los desbloquee, uno por uno. Se abre una confirmación con cuántos cambian.",
                        AccionPaso.Tocar),
                    ConfirmarVarios
                ],
                PermisosTarea: [UsuariosVer, UsuariosEditar]),
            new("seguridad-varios-asignar-rol", "Asignar un rol a varios usuarios", Introduccion, SeguridadIndex, [], VistasVarios,
                [
                    BuscarVarios,
                    MarcarTodos,
                    new("[data-seguridad-bulk-modal]", "Asignar rol", "Tocá «Asignar rol».", AccionPaso.Tocar),
                    new("#bulkRoleSelect", "Rol a asignar",
                        "Elegí el rol. Se suma a los que ya tienen: no les saca ninguno.", AccionPaso.Completar),
                    new("#submitBulkConfig", "Aplicar",
                        "El botón de abajo repite el nombre de la acción y la aplica a todos los marcados, sin otra pregunta. El recorrido termina acá: lo tocás vos.")
                ],
                PermisosTarea: [UsuariosVer, UsuariosEditar, UsuariosRoles]),
            new("seguridad-varios-limpiar", "Desmarcar a todos", Introduccion, SeguridadIndex, [], VistasVarios,
                [
                    MarcarTodos,
                    new("#clearSelection", "Limpiar selección",
                        "Si te equivocaste, «Limpiar selección» desmarca a todos. No cambia nada de los usuarios. El recorrido termina acá.")
                ],
                PermisosTarea: [UsuariosVer, UsuariosEditar]),
            new("seguridad-varios-cambiar-sucursal", "Cambiar la sucursal de varios usuarios", Introduccion, SeguridadIndex, [],
                VistasVarios,
                [
                    BuscarVarios,
                    MarcarTodos,
                    new(Ancla("cambiar-sucursal"), "Cambiar sucursal", "Tocá «Cambiar sucursal».", AccionPaso.Tocar),
                    new("#bulkSucursalSelect", "Sucursal destino", "Elegí la sucursal a la que pasan todos los marcados.",
                        AccionPaso.Completar),
                    new("#submitBulkConfig", "Aplicar",
                        "El botón de abajo repite el nombre de la acción y la aplica a todos los marcados, sin otra pregunta. El recorrido termina acá: lo tocás vos.")
                ],
                PermisosTarea: [UsuariosVer, UsuariosEditar]),

            // ── Las acciones de la fila de un usuario ──
            new("seguridad-ver-usuario", "Ver el detalle de un usuario", Introduccion, SeguridadIndex, [],
                [VistaUsuarios, "Views/Usuarios/Details_tw.cshtml"],
                [
                    BuscarUsuario,
                    new(Ancla("ver"), "Ver", "Tocá «Ver» (el ojo) en su fila.", AccionPaso.Tocar),
                    new(Ancla("detalle-roles"), "Sus roles",
                        "Los roles que tiene. Lo que puede hacer sale solo de estos roles.", Pantalla: UsuarioDetalle),
                    new(Ancla("detalle-permisos"), "Lo que puede hacer",
                        "«Permisos efectivos» suma los permisos de todos sus roles, por módulo. El recorrido termina acá.", Pantalla: UsuarioDetalle)
                ],
                PermisosTarea: [UsuariosVer]),
            new("seguridad-confirmar-email", "Confirmar el email de un usuario", Introduccion, SeguridadIndex, [],
                [VistaUsuarios, "Views/Usuarios/Details_tw.cshtml"],
                [
                    AbrirFiltros,
                    new("#filterEstado", "Los que faltan",
                        "Elegí «Sin confirmar» en el estado: quedan en la lista los que todavía no confirmaron su email.", AccionPaso.Completar),
                    new(Ancla("ver"), "Ver", "Tocá «Ver» (el ojo) en la fila de la persona.", AccionPaso.Tocar),
                    new(Ancla("confirmar-email"), "Confirmar email",
                        "Si su email es el correcto, tocá «Confirmar email». El recorrido termina acá: lo confirmás vos.", Pantalla: UsuarioDetalle)
                ],
                PermisosTarea: [UsuariosVer, UsuariosEditar],
                Requisito: new("un usuario con el email sin confirmar")),
            new("seguridad-desbloquear-usuario", "Desbloquear un usuario", Introduccion, SeguridadIndex, [],
                [VistaUsuarios, "Views/Usuarios/_DesbloquearUsuarioModal_tw.cshtml"],
                [
                    AbrirFiltros,
                    new("#filterEstado", "Los bloqueados", "Elegí «Bloqueado» en el estado, o buscá a la persona por su nombre.",
                        AccionPaso.Completar),
                    new(Ancla("desbloquear"), "Desbloquear", "Tocá «Desbloquear» (el candado abierto) en su fila.", AccionPaso.Tocar),
                    new("#unlockMotivo", "El motivo", "Escribí por qué la desbloqueás. Es obligatorio y queda en la auditoría.",
                        AccionPaso.Completar),
                    new("#submitUnlockUser", "Confirmar",
                        "Tocá «Confirmar desbloqueo» cuando esté todo: vuelve a poder entrar. El recorrido termina acá: lo confirmás vos.")
                ],
                PermisosTarea: [UsuariosVer, UsuariosEditar],
                Requisito: new("un usuario bloqueado", "seguridad-bloquear-usuario")),
            new("seguridad-desactivar-usuario", "Desactivar un usuario", Introduccion, SeguridadIndex, [], [VistaUsuarios],
                [
                    BuscarUsuario,
                    new(Ancla("desactivar"), "Desactivar",
                        "«Desactivar» se aplica en el acto, sin preguntar: deja de poder entrar y su historial queda. Se vuelve atrás con «Reactivar». El recorrido termina acá: lo tocás vos.")
                ],
                PermisosTarea: [UsuariosVer, UsuariosBaja]),
            new("seguridad-reactivar-usuario", "Reactivar un usuario", Introduccion, SeguridadIndex, [], [VistaUsuarios],
                [
                    new(Ancla("mostrar-inactivos"), "Mostrar inactivos",
                        "Los desactivados no están en la lista. Tocá «Mostrar inactivos», abajo de todo.", AccionPaso.Tocar, Navega: true),
                    BuscarUsuario,
                    new(Ancla("reactivar"), "Reactivar",
                        "«Reactivar» se aplica en el acto: vuelve a poder entrar, con los mismos roles. El recorrido termina acá: lo tocás vos.")
                ],
                PermisosTarea: [UsuariosVer, UsuariosBaja],
                Requisito: new("un usuario desactivado", "seguridad-desactivar-usuario")),
            new("seguridad-eliminar-usuario", "Dar de baja un usuario", Introduccion, SeguridadIndex, [],
                [VistaUsuarios, "Views/Usuarios/Delete_tw.cshtml"],
                [
                    BuscarUsuario,
                    new(Ancla("eliminar"), "Eliminar", "Tocá «Eliminar» (el tacho) en su fila. Se abre una página para confirmar.",
                        AccionPaso.Tocar),
                    new("#motivo", "El motivo",
                        "Si querés, escribí por qué se va. Se muestra en el detalle del usuario.", AccionPaso.Completar, Pantalla: UsuarioBaja),
                    new(Ancla("baja-confirmar"), "Confirmar",
                        "«Confirmar baja lógica» desactiva la cuenta y la saca de la lista; su historial queda. El recorrido termina acá: lo confirmás vos.",
                        Pantalla: UsuarioBaja)
                ],
                PermisosTarea: [UsuariosVer, UsuariosBaja]),

            // ── Las acciones de la fila de un rol ──
            new("seguridad-editar-rol", "Editar un rol", Introduccion, SeguridadIndex, [],
                [VistaPestanas, VistaRoles, "Views/Seguridad/_EditRoleModal_tw.cshtml"],
                [
                    PestanaRoles,
                    BuscarRol,
                    new(Ancla("editar-rol"), "Editar", "Tocá «Editar» (el lápiz) en su fila.", AccionPaso.Tocar),
                    new(Ancla("editar-rol-datos"), "Los datos",
                        "Cambiá el nombre o la descripción. Sin «Rol activo», sigue marcado en sus usuarios pero no les da permisos.", AccionPaso.Completar),
                    new("#submitEditRole", "Guardar", "Tocá «Guardar cambios» cuando esté todo. El recorrido termina acá: guardás vos.")
                ],
                PermisosTarea: [RolesVer, RolesEditar]),
            new("seguridad-duplicar-rol", "Duplicar un rol", Introduccion, SeguridadIndex, [],
                [VistaPestanas, VistaRoles, "Views/Seguridad/_DuplicateRoleModal_tw.cshtml"],
                [
                    PestanaRoles,
                    BuscarRol,
                    new(Ancla("duplicar-rol"), "Duplicar", "Tocá «Duplicar» en la fila del rol que querés copiar.", AccionPaso.Tocar),
                    new(Ancla("duplicar-rol-datos"), "El rol nuevo",
                        "Revisá el nombre del rol nuevo: propone el del original con la palabra Copia. Nace con todos los permisos del de «Rol origen».", AccionPaso.Completar),
                    new("#submitDuplicateRole", "Duplicar",
                        "Tocá «Duplicar rol» cuando esté todo. El recorrido termina acá: guardás vos.")
                ],
                PermisosTarea: [RolesVer, RolesCrear]),
            new("seguridad-estado-rol", "Activar o desactivar un rol", Introduccion, SeguridadIndex, [], [VistaPestanas, VistaRoles],
                [
                    PestanaRoles,
                    BuscarRol,
                    new(Ancla("rol-estado"), "Activar o desactivar",
                        "«Desactivar» pide confirmar y dice cuántos usuarios lo tienen: mientras esté inactivo, no les da permisos. «Activar» se aplica en el acto. El recorrido termina acá: lo tocás vos.")
                ],
                PermisosTarea: [RolesVer, RolesEditar]),
            new("seguridad-eliminar-rol", "Eliminar un rol", Introduccion, SeguridadIndex, [], [VistaPestanas, VistaRoles],
                [
                    PestanaRoles,
                    BuscarRol,
                    new(Ancla("eliminar-rol"), "Eliminar",
                        "Solo se elimina un rol que nadie tiene: si alguien lo tiene, primero sacáselo. Pide confirmar y no se deshace. El recorrido termina acá: lo confirmás vos.")
                ],
                PermisosTarea: [RolesVer, RolesBorrar]),

            // ── Permisos de Rol y Auditoría ──
            new("seguridad-copiar-permisos", "Copiar los permisos de otro rol", Introduccion, SeguridadIndex, [],
                [VistaPestanas, VistaRoles, VistaPermisos, "Views/Seguridad/_CopyPermisosRolModal_tw.cshtml"],
                [
                    PestanaRoles,
                    new("#searchRoles", "Buscá el rol", "Escribí el nombre del rol que va a recibir los permisos.", AccionPaso.Completar),
                    new(Ancla("rol-permisos"), "Abrí sus permisos", "Tocá «Configurar permisos» (el escudo) en su fila. En el celular dice «Permisos».", AccionPaso.Tocar, Navega: true),
                    new("#btnCopyPermissions", "Copiar", "Tocá «Copiar permisos desde otro rol».", AccionPaso.Tocar),
                    new(Ancla("copiar-origen"), "Rol origen", "Elegí el rol del que se copian los permisos.", AccionPaso.Completar),
                    new("#submitCopyPermissions", "Copiar permisos",
                        "«Copiar permisos» reemplaza todos los permisos de este rol por los del otro, y no se deshace. El recorrido termina acá: lo tocás vos.")
                ],
                PermisosTarea: [RolesVer, RolesPermisos]),
            new("seguridad-comparar-roles", "Comparar los permisos de dos roles", Introduccion, SeguridadIndex, [], [VistaPestanas, VistaPermisos],
                [
                    new(Ancla("tab-permisos-rol"), "Permisos de Rol", "Tocá la pestaña «Permisos de Rol».", AccionPaso.Tocar, Navega: true),
                    new("#compareRolesPanel", "Comparar roles", "Tocá «Comparar roles» para abrirlo.", AccionPaso.Tocar),
                    new("#compareRolesPanel", "Elegí los roles",
                        "Marcá dos o más roles y, si querés, «Mostrar solo diferencias». Después tocá «Comparar»: abajo aparece en qué permisos difieren. No cambia nada. El recorrido termina acá.",
                        AccionPaso.Completar)
                ],
                PermisosTarea: [RolesVer]),
            new("seguridad-auditoria", "Buscar quién cambió qué", Introduccion, SeguridadIndex, [],
                [VistaPestanas, "Views/Shared/_SeguridadAuditoriaTab.cshtml"],
                [
                    new(Ancla("tab-auditoria"), "Auditoría", "Tocá la pestaña «Auditoría».", AccionPaso.Tocar, Navega: true),
                    new("#usuario", "Quién", "En «Usuario», elegí quién hizo el cambio, o dejá todos.", AccionPaso.Completar),
                    new("#modulo", "Qué", "En «Módulo» y «Acción» achicás la lista a un tipo de cambio.", AccionPaso.Completar),
                    new("#desde", "Cuándo",
                        "Con «Desde» y «Hasta» elegís las fechas. Tocá «Buscar»: abajo aparece cada cambio con quién y cuándo, y «Anterior» y «Siguiente» pasan de página. El recorrido termina acá.",
                        AccionPaso.Completar)
                ],
                PermisosTarea: [RolesVer])
        ];

        public static readonly IReadOnlyList<GuiaAyuda> Guias =
        [
            new("seguridad-crear-usuario", Clave, "Crear un usuario",
                "Dar de alta a una persona: su usuario, su contraseña y los roles que deciden qué puede hacer.",
                ["usuario nuevo", "alta", "crear usuario", "empleado", "cuenta", "contrasena", "rol", "acceso", "entrar"],
                [UsuariosCrear], [SeguridadIndex],
                "~/Views/Ayuda/Guias/Seguridad/_CrearUsuario.cshtml", "seguridad-crear-usuario",
                [new("seguridad/crear-usuario/listado", "Pestaña Usuarios de Seguridad, con el buscador, los filtros y cada cuenta con sus roles y su estado")],
                [VistaUsuarios, "Views/Usuarios/_CreateModal_tw.cshtml", "Controllers/UsuariosController.cs (Create)"]),
            new("seguridad-editar-usuario", Clave, "Cambiar los datos, los roles o la sucursal de un usuario",
                "Corregir el usuario o el email de una persona, cambiarle los roles o la sucursal.",
                ["editar usuario", "modificar", "cambiar rol", "sucursal", "email", "datos", "roles"],
                [UsuariosEditar], [SeguridadIndex, EditUsuario, UsuarioDetalle],
                "~/Views/Ayuda/Guias/Seguridad/_EditarUsuario.cshtml", "seguridad-editar-usuario", [],
                [VistaUsuarios, "Views/Seguridad/EditUsuario_tw.cshtml", "Controllers/SeguridadController.cs (EditUsuario)"]),
            new("seguridad-bloquear-usuario", Clave, "Bloquear o desbloquear un usuario",
                "Impedir por un tiempo que una persona entre, con un motivo, y volver a habilitarla.",
                ["bloquear", "desbloquear", "suspender", "impedir", "acceso", "bloqueado", "motivo"],
                [UsuariosEditar], [SeguridadIndex, UsuarioDetalle],
                "~/Views/Ayuda/Guias/Seguridad/_BloquearUsuario.cshtml", "seguridad-bloquear-usuario", [],
                [VistaUsuarios, "Views/Usuarios/_BloquearUsuarioModal_tw.cshtml", "Views/Usuarios/_DesbloquearUsuarioModal_tw.cshtml"],
                OtrosRecorridos: ["seguridad-desbloquear-usuario"]),
            new("seguridad-resetear-contrasena", Clave, "Resetear la contraseña de un usuario",
                "Darle una contraseña nueva a alguien que se olvidó la suya.",
                ["contrasena", "clave", "olvide", "olvido", "resetear", "cambiar contrasena", "password"],
                [UsuariosClave], [SeguridadIndex, UsuarioDetalle],
                "~/Views/Ayuda/Guias/Seguridad/_ResetearContrasena.cshtml", "seguridad-resetear-contrasena", [],
                [VistaUsuarios, "Views/Usuarios/_CambiarPasswordModal_tw.cshtml", "Controllers/UsuariosController.cs (CambiarPassword)"]),
            new("seguridad-confirmar-email", Clave, "Confirmar el email de un usuario",
                "Qué significa «Sin confirmar» y cómo se confirma el email de una cuenta.",
                ["email", "correo", "confirmar", "sin confirmar", "verificar"],
                [UsuariosEditar], [SeguridadIndex, UsuarioDetalle],
                "~/Views/Ayuda/Guias/Seguridad/_ConfirmarEmail.cshtml", "seguridad-confirmar-email", [],
                [VistaUsuarios, "Views/Usuarios/Details_tw.cshtml", "Controllers/UsuariosController.cs (ConfirmarEmail)"],
                OtrosRecorridos: ["seguridad-ver-usuario"]),
            new("seguridad-baja-usuario", Clave, "Dar de baja o reactivar un usuario",
                "Cuando alguien deja de trabajar: desactivar su cuenta sin borrar su historial, y cómo volver a activarla.",
                ["baja", "desactivar", "reactivar", "eliminar usuario", "inactivo", "dejo de trabajar", "borrar"],
                [UsuariosBaja], [SeguridadIndex, UsuarioDetalle],
                "~/Views/Ayuda/Guias/Seguridad/_BajaUsuario.cshtml", "seguridad-eliminar-usuario", [],
                [VistaUsuarios, "Views/Usuarios/Delete_tw.cshtml", "Controllers/UsuariosController.cs (Desactivar, Delete, Reactivar)"],
                OtrosRecorridos: ["seguridad-desactivar-usuario", "seguridad-reactivar-usuario"]),
            new("seguridad-varios-usuarios", Clave, "Hacer un cambio a varios usuarios a la vez",
                "Marcar varias personas y activarlas, desactivarlas, bloquearlas o cambiarles el rol o la sucursal de una vez.",
                ["varios", "masivo", "lote", "seleccionar", "marcar", "todos", "en bloque"],
                [UsuariosEditar], [SeguridadIndex],
                "~/Views/Ayuda/Guias/Seguridad/_VariosUsuarios.cshtml", "seguridad-varios-bloquear", [],
                [VistaUsuarios, "Controllers/UsuariosController.cs (BulkAction)"],
                OtrosRecorridos: ["seguridad-varios-activar", "seguridad-varios-desactivar", "seguridad-varios-asignar-rol", "seguridad-varios-cambiar-sucursal",
                    "seguridad-varios-limpiar"]),
            new("seguridad-crear-rol", Clave, "Crear, editar o duplicar un rol",
                "Armar un rol nuevo, cambiarle el nombre o copiar uno que ya existe para empezar desde ahí.",
                ["rol", "crear rol", "nuevo rol", "duplicar", "copiar rol", "perfil", "puesto"],
                [RolesCrear, RolesEditar], [SeguridadIndex],
                "~/Views/Ayuda/Guias/Seguridad/_CrearRol.cshtml", "seguridad-crear-rol",
                [new("seguridad/crear-rol/listado", "Pestaña Roles de Seguridad, con cada rol, su estado, cuántos usuarios lo tienen y sus acciones")],
                [VistaRoles, "Views/Seguridad/_CreateRoleModal_tw.cshtml", "Views/Seguridad/_EditRoleModal_tw.cshtml", "Views/Seguridad/_DuplicateRoleModal_tw.cshtml"],
                OtrosRecorridos: ["seguridad-editar-rol", "seguridad-duplicar-rol"]),
            new("seguridad-permisos-rol", Clave, "Elegir qué puede hacer un rol",
                "Marcar los permisos de un rol: qué pantallas ve y qué puede hacer en cada una quien lo tiene.",
                ["permisos", "que puede hacer", "acceso", "habilitar", "rol", "no puede", "no ve"],
                [RolesPermisos], [SeguridadIndex],
                "~/Views/Ayuda/Guias/Seguridad/_PermisosRol.cshtml", "seguridad-permisos-rol", [],
                [VistaRoles, VistaPermisos, "Controllers/SeguridadController.cs (SavePermisosRol)"]),
            new("seguridad-copiar-comparar", Clave, "Copiar o comparar los permisos de dos roles",
                "Ver en qué se diferencian dos roles, o dejar uno con los mismos permisos que otro.",
                ["copiar permisos", "comparar", "diferencias", "igual que", "mismo permiso"],
                [RolesVer, RolesPermisos], [SeguridadIndex],
                "~/Views/Ayuda/Guias/Seguridad/_CopiarCompararPermisos.cshtml", "seguridad-copiar-permisos", [],
                [VistaPermisos, "Views/Seguridad/_CopyPermisosRolModal_tw.cshtml", "Controllers/SeguridadController.cs (CopyPermisosRol)"],
                OtrosRecorridos: ["seguridad-comparar-roles"]),
            new("seguridad-estado-rol", Clave, "Activar, desactivar o eliminar un rol",
                "Dejar de usar un rol por un tiempo o borrarlo cuando ya nadie lo tiene.",
                ["desactivar rol", "activar rol", "eliminar rol", "borrar rol", "rol inactivo"],
                [RolesEditar, RolesBorrar], [SeguridadIndex],
                "~/Views/Ayuda/Guias/Seguridad/_EstadoRol.cshtml", "seguridad-estado-rol", [],
                [VistaRoles, "Controllers/SeguridadController.cs (ToggleRolActivo, DeleteRol)"],
                OtrosRecorridos: ["seguridad-eliminar-rol"]),
            new("seguridad-auditoria", Clave, "Ver quién cambió qué",
                "Buscar en la auditoría quién hizo cada cambio, en cualquier módulo, y cuándo; también quién entró y salió.",
                ["auditoria", "historial", "quien", "cambios", "registro", "cuando"],
                [RolesVer], [SeguridadIndex],
                "~/Views/Ayuda/Guias/Seguridad/_Auditoria.cshtml", "seguridad-auditoria", [],
                ["Views/Shared/_SeguridadAuditoriaTab.cshtml", "Controllers/SeguridadController.cs (Auditoria)", "Filters/RegistroAccionesFilter.cs", "Helpers/RotulosAuditoria.cs"])
        ];
    }
}
