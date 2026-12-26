using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.CalidadDatos;
using TheBuryProject.Services.Planillas;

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
    /// Vista previa (o resultado) de «Subir planilla», la planilla única de un maestro (Q-43): lo que se crea, lo que cambia, lo que
    /// queda igual y lo que no se puede aplicar. Se aplica toda junta o nada: con una sola fila rechazada no se aplica ninguna.
    /// </summary>
    /// <remarks>
    /// Las filas que crean van como en «Dar de alta» (<see cref="FilaAltaVista"/>, con sus avisos); las que modifican, como en «Cambiar
    /// datos» (<see cref="FilaCorreccionVista"/>: antes → después, lo que resuelve o suma en Calidad de datos y el mensaje, que en una
    /// fila sin error son sus avisos), así se muestran con <c>_PlanillaFilas</c> (<see cref="FilasQueCambian"/>).
    /// </remarks>
    public sealed class LotePlanillaViewModel
    {
        public required ImportacionLote Lote { get; init; }
        public required EntidadMaestra Entidad { get; init; }

        /// <summary>Las filas que crean un registro (o lo crearían), en el orden de la planilla.</summary>
        public required IReadOnlyList<FilaAltaVista> Altas { get; init; }

        /// <summary>Las filas que modifican un registro existente (o lo modificarían), en el orden de la planilla.</summary>
        public required IReadOnlyList<FilaCorreccionVista> Modificaciones { get; init; }

        /// <summary>El último intento de deshacerla (null si nunca se intentó).</summary>
        public ResumenDeshacer? Deshacer { get; init; }

        /// <summary>Todavía no se aplicó ni se descartó.</summary>
        public bool Pendiente => Lote.Estado == EstadoImportacionLote.Simulado;

        public IReadOnlyList<FilaAltaVista> ParaCrear => Altas.Where(f => f.Accion == AccionImportacionItem.Crear).ToList();

        public IReadOnlyList<FilaCorreccionVista> ACambiar => Modificaciones.Where(f => f.Accion == AccionImportacionItem.Modificar).ToList();

        public IReadOnlyList<FilaCorreccionVista> SinCambios => Modificaciones.Where(f => f.Accion == AccionImportacionItem.SinCambios).ToList();

        /// <summary>Filas que crearían y no se pueden crear (con error, o su clave ya existe al aplicar).</summary>
        public IReadOnlyList<FilaAltaVista> AltasRechazadas =>
            Altas.Where(f => f.Accion is AccionImportacionItem.Error or AccionImportacionItem.Conflicto).ToList();

        /// <summary>Filas que modificarían y no se pueden aplicar (con error, el registro cambió o ya no existe).</summary>
        public IReadOnlyList<FilaCorreccionVista> ModificacionesRechazadas =>
            Modificaciones.Where(f => f.Accion is AccionImportacionItem.Error or AccionImportacionItem.ConflictoVersion or AccionImportacionItem.NoEncontrado).ToList();

        /// <summary>Cuántas filas no se pueden aplicar: con una sola, «Aplicar» no aplica nada.</summary>
        public int Rechazadas => AltasRechazadas.Count + ModificacionesRechazadas.Count;

        /// <summary>Cuántas filas que se aplican tienen algo que saber (no las frena).</summary>
        public int ConAviso =>
            Altas.Count(f => f.Accion == AccionImportacionItem.Crear && f.Avisos is { Count: > 0 })
            + Modificaciones.Count(f => f.Accion is AccionImportacionItem.Modificar or AccionImportacionItem.SinCambios && f.Mensaje != null);

        /// <summary>Se puede aplicar: pendiente, sin filas rechazadas y con algo para crear o cambiar.</summary>
        public bool SePuedeAplicar => Pendiente && Rechazadas == 0 && (ParaCrear.Count > 0 || ACambiar.Count > 0);

        /// <summary>
        /// Lo que cambia «Estado» en las filas que modifican: cuántos dejan de usarse y cuántos vuelven a habilitarse (se cuentan
        /// aparte porque desactivar saca el registro de las búsquedas y de las ventas).
        /// </summary>
        public (int Desactiva, int Reactiva) Estado
        {
            get
            {
                var cambios = ACambiar.SelectMany(f => f.Cambios).Where(c => c.Clave == PlantillaCorreccion.ClaveEstado).ToList();
                return (cambios.Count(c => c.Despues == PlantillaCorreccion.EstadoInactivo), cambios.Count(c => c.Despues == PlantillaCorreccion.EstadoActivo));
            }
        }

        /// <summary>Las filas que modifican, para <c>Planillas/_PlanillaFilas</c>.</summary>
        public PlanillaFilasVista FilasQueCambian => new(Entidad, Lote.Estado, Modificaciones, SiempreConCalidad: false);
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
