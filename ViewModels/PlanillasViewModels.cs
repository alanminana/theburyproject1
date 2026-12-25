using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.ViewModels
{
    /// <summary>
    /// Pantalla «Planillas» de un maestro (se abre con el botón «Planillas» de su listado): bajar lo filtrado, cambiar datos con
    /// una planilla y las planillas anteriores del usuario.
    /// </summary>
    public sealed class PlanillasViewModel
    {
        public required EntidadMaestra Entidad { get; init; }

        /// <summary>El filtro del listado como parámetros de dirección: lo llevan las descargas.</summary>
        public required IReadOnlyDictionary<string, string?> Ruta { get; init; }

        /// <summary>El filtro en palabras («solo activos», «de una categoría»…).</summary>
        public required IReadOnlyList<string> Filtrado { get; init; }

        /// <summary>Cuántos registros trae lo filtrado.</summary>
        public required int Registros { get; init; }

        public required bool PuedeBajar { get; init; }

        /// <summary>Cambiar datos: el maestro la admite y el usuario tiene «Planillas» y la edición del maestro.</summary>
        public required bool PuedeCambiar { get; init; }

        /// <summary>Las columnas que se pueden cambiar en la planilla.</summary>
        public required IReadOnlyList<string> Columnas { get; init; }

        public required IReadOnlyList<ImportacionLote> Anteriores { get; init; }

        public required string VolverUrl { get; init; }
        public required string VolverTexto { get; init; }
    }

    /// <summary>
    /// Los tres pasos de una planilla para cambiar datos (descargar, completar y subir), comunes a Calidad de datos y a Planillas.
    /// Sin <see cref="UrlExcel"/> no hay descarga y se muestra <see cref="SinDescarga"/>.
    /// </summary>
    public sealed record PlanillaPasosVista(
        EntidadMaestra Entidad,
        string? UrlExcel,
        string? UrlCsv,
        string? SinDescarga,
        string TituloCambiar,
        string Verbo,
        IReadOnlyList<string> Columnas,
        string Controlador,
        string AccionSubir,
        string MaximoEnTexto,
        string Id);

    /// <summary>Las filas de una vista previa (o de su resultado): lo que cambia, lo que no se aplica y los avisos.</summary>
    /// <remarks>
    /// Pendiente o descartada: nada se aplicó y se muestra lo que la planilla cambiaría. Aplicada (o interrumpida): lo que se aplicó
    /// de verdad, fila por fila; lo que no llegó a aplicarse va con lo que no se aplicó.
    /// </remarks>
    public sealed record PlanillaFilasVista(
        EntidadMaestra Entidad,
        EstadoImportacionLote Estado,
        IReadOnlyList<FilaCorreccionVista> Filas,
        bool SiempreConCalidad)
    {
        public bool Pendiente => Estado == EstadoImportacionLote.Simulado;
        public bool Descartada => Estado == EstadoImportacionLote.Descartado;
        public bool Previa => Pendiente || Descartada;

        public IReadOnlyList<FilaCorreccionVista> ACambiar =>
            Filas.Where(x => x.Accion == AccionImportacionItem.Modificar && (Previa || x.Aplicado)).ToList();

        public IReadOnlyList<FilaCorreccionVista> NoSeAplican =>
            Filas.Where(x => x.Accion is AccionImportacionItem.Error or AccionImportacionItem.ConflictoVersion or AccionImportacionItem.NoEncontrado
                || (!Previa && x.Accion == AccionImportacionItem.Modificar && !x.Aplicado)).ToList();

        public IReadOnlyList<FilaCorreccionVista> ConAviso =>
            Filas.Where(x => x.Accion == AccionImportacionItem.SinCambios && x.Mensaje != null).ToList();

        public int SinCambios => Filas.Count(x => x.Accion == AccionImportacionItem.SinCambios);

        /// <summary>
        /// Lo que cambia «Activo» en las filas a cambiar: cuántos dejan de usarse y cuántos vuelven a habilitarse. Se cuentan aparte
        /// porque desactivar saca el registro de las búsquedas y de las ventas.
        /// </summary>
        public (int Desactiva, int Reactiva) Activo
        {
            get
            {
                var cambios = ACambiar.SelectMany(f => f.Cambios).Where(c => c.Clave == "Activo").ToList();
                return (cambios.Count(c => c.Despues == "NO"), cambios.Count(c => c.Despues == "SI"));
            }
        }

        /// <summary>La columna «Datos por completar»: siempre en Calidad de datos; en las demás, solo si alguna fila resuelve o suma uno.</summary>
        public bool ConCalidad => SiempreConCalidad || ACambiar.Any(f => f.Resuelve.Count > 0 || f.Aparece.Count > 0);
    }

    /// <summary>
    /// Lista «Tus planillas anteriores», con el enlace a cada una. Con <paramref name="AccionAlta"/> (pantalla Planillas de un
    /// maestro) suma la columna «Planilla» y las planillas de altas (PLA-003) abren esa acción.
    /// </summary>
    public sealed record PlanillasAnterioresVista(
        IReadOnlyList<ImportacionLote> Lotes,
        string Controlador,
        string Accion,
        string? AccionAlta = null);

    /// <summary>
    /// Botón «Planillas» de un listado (<c>Shared/_PlanillasBoton</c>). <paramref name="Clase"/> y <paramref name="ClaseIcono"/>:
    /// los del botón secundario de ese listado, para que se vea como sus demás acciones.
    /// </summary>
    public sealed record PlanillasBotonVista(EntidadMaestra Entidad, string Clase, string? ClaseIcono = null);
}
