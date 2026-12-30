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

        private const string VistaUsuarios = "Views/Shared/_SeguridadUsuariosTab.cshtml";
        private const string VistaRoles = "Views/Shared/_SeguridadRolesTab.cshtml";
        private const string VistaPermisos = "Views/Shared/_SeguridadPermisosRolTab.cshtml";
        private const string Introduccion =
            "Te acompaño sobre la pantalla: vos tocás y escribís, y el recorrido no guarda nada. Salís con Esc cuando quieras.";

        private static string Ancla(string nombre) => $"[data-ayuda-ancla=\"seguridad-{nombre}\"]";

        // Los botones de una fila se repiten en cada fila: primero se busca a la persona, y el recorrido señala la primera fila que se ve.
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
                [VistaRoles, "Views/Seguridad/_CreateRoleModal_tw.cshtml"],
                [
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
                [VistaRoles, VistaPermisos],
                [
                    new("#searchRoles", "Buscá el rol", "Escribí su nombre.", AccionPaso.Completar),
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
                PermisosTarea: [UsuariosVer, UsuariosEditar])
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
                [VistaUsuarios, "Views/Usuarios/_BloquearUsuarioModal_tw.cshtml", "Views/Usuarios/_DesbloquearUsuarioModal_tw.cshtml"]),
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
                "~/Views/Ayuda/Guias/Seguridad/_ConfirmarEmail.cshtml", null, [],
                [VistaUsuarios, "Views/Usuarios/Details_tw.cshtml", "Controllers/UsuariosController.cs (ConfirmarEmail)"]),
            new("seguridad-baja-usuario", Clave, "Dar de baja o reactivar un usuario",
                "Cuando alguien deja de trabajar: desactivar su cuenta sin borrar su historial, y cómo volver a activarla.",
                ["baja", "desactivar", "reactivar", "eliminar usuario", "inactivo", "dejo de trabajar", "borrar"],
                [UsuariosBaja], [SeguridadIndex, UsuarioDetalle],
                "~/Views/Ayuda/Guias/Seguridad/_BajaUsuario.cshtml", null, [],
                [VistaUsuarios, "Views/Usuarios/Delete_tw.cshtml", "Controllers/UsuariosController.cs (Desactivar, Delete, Reactivar)"]),
            new("seguridad-varios-usuarios", Clave, "Hacer un cambio a varios usuarios a la vez",
                "Marcar varias personas y activarlas, desactivarlas, bloquearlas o cambiarles el rol o la sucursal de una vez.",
                ["varios", "masivo", "lote", "seleccionar", "marcar", "todos", "en bloque"],
                [UsuariosEditar], [SeguridadIndex],
                "~/Views/Ayuda/Guias/Seguridad/_VariosUsuarios.cshtml", "seguridad-varios-bloquear", [],
                [VistaUsuarios, "Controllers/UsuariosController.cs (BulkAction)"],
                OtrosRecorridos: ["seguridad-varios-activar", "seguridad-varios-desactivar", "seguridad-varios-asignar-rol", "seguridad-varios-limpiar"]),
            new("seguridad-crear-rol", Clave, "Crear, editar o duplicar un rol",
                "Armar un rol nuevo, cambiarle el nombre o copiar uno que ya existe para empezar desde ahí.",
                ["rol", "crear rol", "nuevo rol", "duplicar", "copiar rol", "perfil", "puesto"],
                [RolesCrear, RolesEditar], [SeguridadIndex],
                "~/Views/Ayuda/Guias/Seguridad/_CrearRol.cshtml", "seguridad-crear-rol",
                [new("seguridad/crear-rol/listado", "Pestaña Roles de Seguridad, con cada rol, su estado, cuántos usuarios lo tienen y sus acciones")],
                [VistaRoles, "Views/Seguridad/_CreateRoleModal_tw.cshtml", "Views/Seguridad/_EditRoleModal_tw.cshtml", "Views/Seguridad/_DuplicateRoleModal_tw.cshtml"]),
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
                "~/Views/Ayuda/Guias/Seguridad/_CopiarCompararPermisos.cshtml", null, [],
                [VistaPermisos, "Views/Seguridad/_CopyPermisosRolModal_tw.cshtml", "Controllers/SeguridadController.cs (CopyPermisosRol)"]),
            new("seguridad-estado-rol", Clave, "Activar, desactivar o eliminar un rol",
                "Dejar de usar un rol por un tiempo o borrarlo cuando ya nadie lo tiene.",
                ["desactivar rol", "activar rol", "eliminar rol", "borrar rol", "rol inactivo"],
                [RolesEditar, RolesBorrar], [SeguridadIndex],
                "~/Views/Ayuda/Guias/Seguridad/_EstadoRol.cshtml", null, [],
                [VistaRoles, "Controllers/SeguridadController.cs (ToggleRolActivo, DeleteRol)"]),
            new("seguridad-auditoria", Clave, "Ver quién cambió qué",
                "Buscar en la auditoría quién creó, bloqueó o cambió un usuario o un rol, y cuándo.",
                ["auditoria", "historial", "quien", "cambios", "registro", "cuando"],
                [RolesVer], [SeguridadIndex],
                "~/Views/Ayuda/Guias/Seguridad/_Auditoria.cshtml", null, [],
                ["Views/Shared/_SeguridadAuditoriaTab.cshtml", "Controllers/SeguridadController.cs (Auditoria)"])
        ];
    }
}
