namespace TheBuryProject.Helpers.Ayuda
{
    /// <summary>
    /// Guías del ingreso y de «Mi perfil» (Areas/Identity), en el módulo general «Para empezar»: no piden permisos. Sin sesión la ayuda no se
    /// muestra, así que la del ingreso sirve para el centro de ayuda y el manual impreso. Las pantallas de Identity son páginas Razor, sin
    /// controller: las guías se asocian al Inicio, como «Primeros pasos». Sin recorridos (la matriz dice «No requiere» en todas). Matriz:
    /// <c>docs/ui/ayuda/manual-usuario/cobertura.md</c>, sección 14.
    /// </summary>
    internal static class AyudaCuenta
    {
        private static readonly PantallaAyuda Inicio = new("Dashboard", "Index");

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
            new("cuenta-acceso-denegado", CatalogoAyuda.ModuloGeneral, "Si el sistema dice «Acceso denegado»",
                "Por qué aparece la pantalla de acceso denegado y cómo pedir el permiso que falta.",
                ["acceso denegado", "403", "sin permiso", "no tengo permiso", "no me deja", "prohibido", "volver atras"],
                [], [Inicio],
                "~/Views/Ayuda/Guias/Inicio/_AccesoDenegado.cshtml", null, [],
                ["Areas/Identity/Pages/Account/AccessDenied.cshtml"]),
            new("cuenta-mi-perfil", CatalogoAyuda.ModuloGeneral, "Cambiar tu teléfono en Mi perfil",
                "Ver tu usuario y cambiar el teléfono. La contraseña la cambia quien administra los usuarios.",
                ["mi perfil", "perfil", "telefono", "mis datos", "cambiar telefono", "cambiar contrasena", "usuario"],
                [], [Inicio],
                "~/Views/Ayuda/Guias/Inicio/_MiPerfil.cshtml", null, [],
                ["Areas/Identity/Pages/Account/Manage/Index.cshtml", "Areas/Identity/Pages/Account/Manage/Index.cshtml.cs",
                 "Views/Shared/_Layout.cshtml (menú del usuario)"])
        ];
    }
}
