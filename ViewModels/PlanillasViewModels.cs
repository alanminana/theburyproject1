using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.CalidadDatos;
using TheBuryProject.Services.Planillas;

namespace TheBuryProject.ViewModels
{
    /// <summary>
    /// «Importar / Exportar» de un listado (Clientes, Proveedores y Catálogo: productos, categorías y marcas), el ViewComponent
    /// <c>PlanillasMenu</c>: el menú (exportar lo que muestra el listado e importar planillas), el botón «?» con la explicación y las
    /// ventanas para importar. Cada parte aparece solo con su permiso (<see cref="PlanillasUi"/>).
    /// </summary>
    public sealed class PlanillasMenuVista
    {
        public required EntidadMaestra Entidad { get; init; }

        /// <summary>El aspecto del botón del menú: el de los botones secundarios de ese listado.</summary>
        public required string Clase { get; init; }

        /// <summary>El filtro del listado como parámetros de dirección (vacío si el listado no filtra): lo llevan las descargas.</summary>
        public required IReadOnlyDictionary<string, string?> Ruta { get; init; }

        /// <summary>El listado filtra (<see cref="PlanillasUi.ListadoFiltra"/>): sus enlaces llevan el filtro y se ponen al día con él.</summary>
        public required bool LlevaFiltro { get; init; }

        /// <summary>Bajar la lista para consultar (<see cref="PlanillasUi.PuedeBajar"/>): «Exportar» si no puede modificar.</summary>
        public required bool PuedeBajar { get; init; }

        /// <summary>
        /// Modificar con «Importar planilla» (<see cref="PlanillasUi.PuedeModificar"/>): «Exportar» baja la planilla que se vuelve a
        /// subir.
        /// </summary>
        public required bool PuedeModificar { get; init; }

        /// <summary>Crear con «Importar planilla» (<see cref="PlanillasUi.PuedeDarDeAlta"/>), con la dolarización o sin ella.</summary>
        public required bool PuedeCrear { get; init; }

        /// <summary>D5: con la dolarización activa los productos no se crean por planilla (sí se cambian).</summary>
        public required bool AltaDolarizada { get; init; }

        /// <summary>Productos: «Importar precios» (<see cref="PlanillasUi.PuedeCambiarPrecios"/>).</summary>
        public required bool Precios { get; init; }

        /// <summary>Productos: «Importar stock contado» (<see cref="PlanillasUi.PuedeCargarStock"/>).</summary>
        public required bool Stock { get; init; }

        /// <summary>D5: con la dolarización activa la planilla de precios (en pesos) no se ofrece.</summary>
        public required bool Dolarizado { get; init; }

        /// <summary>Las columnas que cambian un registro que ya existe (vacía si no puede modificar).</summary>
        public required IReadOnlyList<string> Columnas { get; init; }

        /// <summary>Las columnas sin las que no se crea un registro (vacía si no crea por planilla).</summary>
        public required IReadOnlyList<string> ObligatoriasAlCrear { get; init; }

        /// <summary>Las últimas planillas del usuario: las del maestro, las de precios y las de stock.</summary>
        public required IReadOnlyList<ImportacionLote> Anteriores { get; init; }
        public required IReadOnlyList<ImportacionLote> AnterioresPrecios { get; init; }
        public required IReadOnlyList<ImportacionLote> AnterioresStock { get; init; }

        /// <summary>
        /// La ventana que se abre al cargar el listado (<see cref="PlanillasUi.VentanaImportar"/>, <see cref="PlanillasUi.VentanaPrecios"/>
        /// o <see cref="PlanillasUi.VentanaStock"/>): la subida se rechazó, o se llegó por la dirección de la pantalla de antes.
        /// </summary>
        public string? Abrir { get; init; }

        /// <summary>Por qué se rechazó la planilla subida: va junto al campo de archivo de la ventana que se abre.</summary>
        public string? ErrorArchivo { get; init; }

        /// <summary>Crea por planilla: puede crear y la dolarización no lo impide.</summary>
        public bool CreaPorPlanilla => PuedeCrear && !AltaDolarizada;

        /// <summary>«Importar planilla»: la ventana tiene algo para hacer (crear o modificar).</summary>
        public bool Importa => CreaPorPlanilla || PuedeModificar;

        /// <summary>Hay algo para exportar: la planilla que se vuelve a subir o la lista para consultar.</summary>
        public bool Exporta => PuedeModificar || PuedeBajar;

        /// <summary>El sufijo de los ids de este listado: «cliente», «producto»…</summary>
        public string Sufijo => Entidad.ToString().ToLowerInvariant();
    }

    /// <summary>
    /// Los tres pasos de una planilla para cambiar datos (descargar, completar y subir), comunes a Calidad de datos y a Planillas.
    /// Sin <see cref="UrlExcel"/> no hay descarga de lo filtrado y se muestra <see cref="SinDescarga"/> (si hay).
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
        string Id)
    {
        /// <summary>«Bajar la planilla vacía», para cargar registros nuevos («Subir planilla»). Null: no se ofrece.</summary>
        public PlanillaDescargaVista? DescargaVacia { get; init; }

        /// <summary>
        /// «Subir planilla» (Q-43): la planilla crea lo que no existe y cambia lo que ya existe. Los pasos lo explican con
        /// <see cref="Columnas"/> (lo que cambia; vacía si no puede modificar) y <see cref="ObligatoriasAlCrear"/> (vacía si no puede crear).
        /// </summary>
        public bool CreaYCambia { get; init; }

        /// <summary>
        /// La descarga trae todos los registros porque el listado no filtra (categorías y marcas, <c>PlanillasUi.ListadoFiltra</c>): el
        /// botón dice «Bajar todas en Excel» en lugar de «Bajar lo filtrado en Excel».
        /// </summary>
        public bool TraeTodos { get; init; }

        /// <summary>Con <see cref="CreaYCambia"/>: las columnas sin las que no se crea un registro.</summary>
        public IReadOnlyList<string> ObligatoriasAlCrear { get; init; } = [];

        /// <summary>El error del campo de archivo que devolvió el servidor (por ejemplo, se envió sin archivo). Null: sin error.</summary>
        public string? ErrorArchivo { get; init; }

        /// <summary>
        /// En una ventana de «Importar / Exportar»: el id de la ventana «?». Los pasos se acortan (qué columnas completar lo explica
        /// esa ventana, que se abre desde el paso 2) y el botón de subir es el principal. Null: los pasos completos de una pantalla.
        /// </summary>
        public string? AyudaId { get; init; }

        /// <summary>
        /// Con <see cref="AyudaId"/>: los parámetros del filtro que llevan <see cref="UrlExcel"/> y <see cref="UrlCsv"/>
        /// (<c>data-planillas-filtro</c>), así se ponen al día cuando el listado filtra sin recargar (<c>planillas-menu.js</c>).
        /// </summary>
        public string? FiltroDeLaDescarga { get; init; }
    }

    /// <summary>Un enlace para bajar una planilla en Excel y, al lado, en CSV.</summary>
    public sealed record PlanillaDescargaVista(string UrlExcel, string UrlCsv);

    /// <summary>Las filas de una vista previa (o de su resultado): lo que cambia, lo que no se aplica y los avisos.</summary>
    /// <remarks>
    /// Pendiente o descartada: nada se aplicó y se muestra lo que la planilla cambiaría. Aplicada (o interrumpida): lo que se aplicó
    /// de verdad, fila por fila; lo que no llegó a aplicarse va con lo que no se aplicó. <paramref name="Automatica"/>: la armó el
    /// sistema (corrección con la lista oficial de localidades), sin planilla: las filas no llevan número de fila.
    /// </remarks>
    public sealed record PlanillaFilasVista(
        EntidadMaestra Entidad,
        EstadoImportacionLote Estado,
        IReadOnlyList<FilaCorreccionVista> Filas,
        bool SiempreConCalidad,
        bool Automatica = false)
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
    /// Lista «Tus planillas anteriores», con el enlace a cada una. Con <paramref name="AccionAlta"/> (la ventana «Importar planilla»
    /// de un maestro) suma la columna «Planilla» y las planillas de altas (PLA-003) abren esa acción.
    /// </summary>
    /// <param name="Id">El id de su título: una página con varias listas (el listado de productos) les da uno distinto a cada una.</param>
    /// <param name="EnVentana">Dentro de una ventana de «Importar / Exportar»: un desplegable cerrado, sin la tarjeta.</param>
    public sealed record PlanillasAnterioresVista(
        IReadOnlyList<ImportacionLote> Lotes,
        string Controlador,
        string Accion,
        string? AccionAlta = null,
        string Id = "planillas-anteriores",
        bool EnVentana = false);
}
