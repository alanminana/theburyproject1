namespace TheBuryProject.Helpers.Ayuda
{
    /// <summary>
    /// Guías del ingreso y de «Mi perfil» (Areas/Identity), en el módulo general «Para empezar»: no piden permisos. Sin sesión la ayuda no se
    /// muestra, así que la del ingreso sirve para el centro de ayuda y el manual impreso. Las pantallas de Identity son páginas Razor, sin
    /// controller: las guías se asocian al Inicio, como «Primeros pasos». El catálogo de recorridos solo admite pantallas MVC: el de «Mi
    /// perfil» empieza en el centro de ayuda y llega hasta el enlace del menú del usuario, como el de cerrar sesión. Matriz:
    /// <c>docs/ui/ayuda/manual-usuario/cobertura.md</c>, sección 14.
    /// </summary>
    internal static class AyudaCuenta
    {
        private static readonly PantallaAyuda Inicio = new("Dashboard", "Index");
        private static readonly PantallaAyuda CentroDeAyuda = new("Ayuda", "Index");

        public static readonly IReadOnlyList<RecorridoAyuda> Recorridos =
        [
            new("cuenta-mi-perfil", "Abrir Mi perfil",
                "Te acompaño sobre la pantalla: vos tocás, y el recorrido no guarda nada. Salís con Esc cuando quieras.",
                CentroDeAyuda, [], ["Views/Shared/_Layout.cshtml"],
                [
                    new("[data-user-menu-toggle]", "Tu nombre", "Tocá tu nombre, arriba a la derecha.", AccionPaso.Tocar),
                    new("[data-ayuda-ancla=\"cuenta-mi-perfil\"]", "Mi perfil",
                        "«Mi perfil» muestra tu usuario y te deja cambiar el teléfono: escribís el número nuevo y tocás «Guardar». La contraseña la cambia quien administra los usuarios. El recorrido termina acá.")
                ])
        ];

        public static readonly IReadOnlyList<GuiaAyuda> Guias =
        [
            new("cuenta-no-puedo-entrar", CatalogoAyuda.ModuloGeneral, "Si no podés entrar al sistema",
                "Qué hacer con «Usuario o contraseña incorrectos», el acceso bloqueado por intentos fallidos y la contraseña olvidada.",
                ["no puedo entrar", "no puedo ingresar", "contrasena incorrecta", "usuario incorrecto", "olvide la contrasena", "bloqueado",
                 "acceso bloqueado", "intentos fallidos", "iniciar sesion", "login", "mantener sesion iniciada"],
                [], [Inicio],
                "~/Views/Ayuda/Guias/Inicio/_NoPuedoEntrar.cshtml", null, [],
                ["Areas/Identity/Pages/Account/Login.cshtml", "Areas/Identity/Pages/Account/Login.cshtml.cs",
                 "Areas/Identity/Pages/Account/Lockout.cshtml", "Services/ActiveUserSignInManager.cs", "Program.cs (Lockout)"]),
            new("cuenta-acceso-denegado", CatalogoAyuda.ModuloGeneral, "Si el sistema dice que no tenés permiso",
                "Por qué aparece la pantalla «No tenés permiso para esto» y cómo pedir el permiso que falta.",
                ["acceso denegado", "403", "sin permiso", "no tengo permiso", "no tenes permiso", "no me deja", "prohibido", "volver atras", "ir al inicio"],
                [], [Inicio],
                "~/Views/Ayuda/Guias/Inicio/_AccesoDenegado.cshtml", null, [],
                ["Areas/Identity/Pages/Account/AccessDenied.cshtml"]),
            new("cuenta-mi-perfil", CatalogoAyuda.ModuloGeneral, "Cambiar tu teléfono en Mi perfil",
                "Ver tu usuario y cambiar el teléfono. La contraseña la cambia quien administra los usuarios.",
                ["mi perfil", "perfil", "telefono", "mis datos", "cambiar telefono", "cambiar contrasena", "usuario"],
                [], [Inicio],
                "~/Views/Ayuda/Guias/Inicio/_MiPerfil.cshtml", "cuenta-mi-perfil", [],
                ["Areas/Identity/Pages/Account/Manage/Index.cshtml", "Areas/Identity/Pages/Account/Manage/Index.cshtml.cs",
                 "Views/Shared/_Layout.cshtml (menú del usuario)"])
        ];
    }
}
