using TheBuryProject.Services.Models;

namespace TheBuryProject.ViewModels.Shared
{
    /// <summary>
    /// S-03: «+ Crear otra cuenta» y su diálogo (Tesoreria/_NuevoOrigenDialogo), para crear una cuenta de pago (origen de fondos) sin
    /// salir del formulario. Al guardar, la cuenta nueva queda como opción elegida del &lt;select&gt; con id <paramref name="SelectId"/>; si
    /// ese select no existe (el pago sin cuentas activas), se va a <see cref="Volver"/> o, sin ella, se recarga la página. El parcial
    /// decide solo si se muestra: hace falta
    /// tesoreria.view y tesoreria.configure, los mismos permisos de Tesoreria/Guardar.
    /// Tanda 7 de Proveedores: el mismo diálogo da de alta y edita en «Cuentas de pago» (Tesoreria/Index): <see cref="Nueva"/> y
    /// <see cref="Editar"/>.
    /// </summary>
    public sealed record NuevoOrigenDialogoVista(string SelectId)
    {
        /// <summary>
        /// El estado vacío «No hay orígenes de fondos activos»: el botón dice «Crear una cuenta» (no hay otra) y es la acción principal.
        /// </summary>
        public bool SinCuentas { get; init; }

        /// <summary>
        /// Sin select: la dirección (GET, del mismo sitio) de la pantalla, adonde se va después de crear la cuenta. Recargar no alcanza:
        /// si la página es la respuesta a un POST rechazado, el navegador ofrecería reenviar el pago.
        /// En «Cuentas de pago» es el <c>returnUrl</c> del envío: la pantalla con la lista de cuentas abierta.
        /// </summary>
        public string? Volver { get; init; }

        /// <summary>
        /// En «Cuentas de pago»: el formulario completo (también el orden, la descripción y «Activa»), sin select que reciba la cuenta. Se
        /// envía como una página: el servidor vuelve a <see cref="Volver"/> con el aviso o reabre la ventana con lo escrito y el error.
        /// </summary>
        public bool EnLaLista { get; init; }

        /// <summary>La cuenta que se edita; null, una nueva.</summary>
        public OrigenFondosItem? Cuenta { get; init; }

        /// <summary>Lo escrito en un envío que el servidor rechazó; null, los datos de la cuenta (o vacío, una nueva).</summary>
        public OrigenFondosRequest? Datos { get; init; }

        /// <summary>Los mensajes del rechazo por campo (<c>{ Campo: [...], "": [...] }</c>, como el JSON de Guardar).</summary>
        public IReadOnlyDictionary<string, string[]>? Errores { get; init; }

        /// <summary>La ventana se abre sola al cargar la página (data-dialogo-al-cargar).</summary>
        public bool AbrirAlCargar { get; init; }

        public bool EsEdicion => Cuenta is not null;

        /// <summary>El id del &lt;dialog&gt;: también lo que pide <c>?cuentas=</c> para abrirlo al cargar.</summary>
        public string DialogoId => Cuenta is { } c ? IdEditar(c.Id) : EnLaLista ? IdNueva : $"tes-nueva-cuenta-{SelectId}";

        public const string IdNueva = "tes-nueva-cuenta";
        public static string IdEditar(int cuentaId) => $"tes-editar-cuenta-{cuentaId}";

        /// <summary>«Nueva cuenta» en «Cuentas de pago».</summary>
        public static NuevoOrigenDialogoVista Nueva(string volver) => new(string.Empty) { EnLaLista = true, Volver = volver };

        /// <summary>«Editar» de una cuenta en «Cuentas de pago».</summary>
        public static NuevoOrigenDialogoVista Editar(OrigenFondosItem cuenta, string volver) =>
            new(string.Empty) { EnLaLista = true, Cuenta = cuenta, Volver = volver };
    }
}
