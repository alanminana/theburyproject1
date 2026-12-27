using TheBuryProject.Models.Entities;
using TheBuryProject.Services.CalidadDatos;

namespace TheBuryProject.Services.Planillas
{
    /// <summary>
    /// Lo que puede hacer con las filas de la planilla única quien la sube (Q-43, §1.11): crear (el «Crear» del maestro) y modificar (su
    /// edición, el permiso de su pantalla). Una fila que crea sin <see cref="Crear"/>, o que cambia un registro sin <see cref="Editar"/>,
    /// es un error de esa fila.
    /// </summary>
    public sealed record PermisosPlanillaUnica(bool Crear, bool Editar);

    /// <summary>
    /// Lo que hace falta para deshacer una planilla única aplicada (Q-43, §1.10): si creó algo, el «Eliminar» del maestro (deshacer da de
    /// baja lo creado); si cambió algo, su edición (deshacer vuelve los datos de antes). Sin el que hace falta, no se deshace nada.
    /// </summary>
    public sealed record PermisosDeshacerUnica(bool Eliminar, bool Editar);

    /// <summary>
    /// Lo que se guarda de cada fila de la planilla única (en <see cref="ImportacionLoteItem.CambiosJson"/>). Su JSON contiene el de una
    /// fila que modifica (<see cref="DetalleFilaCorreccion"/>: Nombre, Cambios, Resuelve, Aparece) y el de una fila de altas
    /// (<see cref="DetalleAltaPlanilla"/>: Nombre, Clave, Celdas, Errores, Avisos), así los mismos lectores de «Cambiar datos» y de
    /// «Dar de alta» (aplicar una modificación, deshacer) lo leen sin cambios.
    /// <list type="bullet">
    /// <item><see cref="Crea"/>: la fila crea un registro (sin Id y su clave no existe); si no, modifica uno existente (por su Id
    /// firmado o por su clave natural).</item>
    /// <item><see cref="Celdas"/>: las celdas como vinieron, en el orden de <see cref="PlanillaUnica.Columnas"/>. Al aplicar, las de una
    /// fila que crea se vuelven a leer con los datos de ese momento; las de una fila con error vuelven en la planilla para corregir.</item>
    /// <item><see cref="Errores"/> y <see cref="Avisos"/>: los de la fila (en una que modifica, sin columna: el texto ya la nombra).</item>
    /// </list>
    /// </summary>
    internal sealed record DetalleFilaUnica(
        bool Crea,
        string Nombre,
        string? Clave,
        string[] Celdas,
        IReadOnlyList<CambioCampo> Cambios,
        IReadOnlyList<string> Resuelve,
        IReadOnlyList<string> Aparece,
        IReadOnlyList<ErrorAlta> Errores,
        IReadOnlyList<ErrorAlta> Avisos);
}
