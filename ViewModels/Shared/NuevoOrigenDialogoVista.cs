namespace TheBuryProject.ViewModels.Shared
{
    /// <summary>
    /// S-03: «+ Crear otra cuenta» y su diálogo (Tesoreria/_NuevoOrigenDialogo), para crear una cuenta de pago (origen de fondos) sin
    /// salir del formulario. Al guardar, la cuenta nueva queda como opción elegida del &lt;select&gt; con id <paramref name="SelectId"/>; si
    /// ese select no existe (el pago sin cuentas activas), se recarga la página. El parcial decide solo si se muestra: hace falta
    /// tesoreria.view y tesoreria.configure, los mismos permisos de Tesoreria/Guardar.
    /// </summary>
    public sealed record NuevoOrigenDialogoVista(string SelectId)
    {
        /// <summary>
        /// El estado vacío «No hay orígenes de fondos activos»: el botón dice «Crear una cuenta» (no hay otra) y es la acción principal.
        /// </summary>
        public bool SinCuentas { get; init; }
    }
}
