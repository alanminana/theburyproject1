namespace TheBuryProject.ViewModels
{
    /// <summary>
    /// Una columna de una tabla configurable (erp-tabla-columnas.js). Solo presentación: el encabezado, las celdas y el panel
    /// «Columnas» se arman con la misma lista, así no puede haber un encabezado sin su celda.
    /// </summary>
    /// <param name="Clave">Valor de <c>data-col</c> en el encabezado, en cada celda y en el panel; también la clave de la preferencia guardada.</param>
    /// <param name="Titulo">Texto del encabezado y del panel. Es también el <c>data-label</c> de la celda en tarjetas.</param>
    /// <param name="Orden">Clave de <c>orderBy</c> que ordena por esta columna, o null si no ordena.</param>
    /// <param name="Numerica">Importe o porcentaje: alineado a la derecha y con cifras tabulares.</param>
    /// <param name="VisiblePorDefecto">Visible sin preferencia guardada.</param>
    /// <param name="EnTarjeta">Forma parte de la tarjeta de pantallas angostas (composición fija: no la cambian las preferencias).</param>
    /// <param name="ParEnPesos">En una columna en dólares, la clave de su par en pesos: va después de ella y se mueven juntas.</param>
    /// <param name="Protegida">Indispensable: se puede mover y ensanchar, pero no ocultar.</param>
    public sealed record ColumnaTabla(
        string Clave,
        string Titulo,
        string? Orden,
        bool Numerica,
        bool VisiblePorDefecto,
        bool EnTarjeta,
        string? ParEnPesos = null,
        bool Protegida = false)
    {
        public bool EnDolares => ParEnPesos is not null;
    }

    /// <summary>Encabezado de una columna configurable (<c>Shared/_TablaColumnaEncabezado</c>).</summary>
    /// <param name="Href">Enlace que ordena por la columna; null si no ordena.</param>
    /// <param name="Descendente">Sentido actual si la tabla está ordenada por esta columna; null si no lo está.</param>
    /// <param name="Clase">Clases propias de la tabla (alineación, etc.).</param>
    /// <param name="ResultadosParciales">El enlace lo intercepta la pantalla para pedir solo los resultados (Inventario).</param>
    public sealed record EncabezadoColumna(
        ColumnaTabla Columna,
        string? Href,
        bool? Descendente,
        string? Clase = null,
        bool ResultadosParciales = false);

    /// <summary>Botón «Columnas» en el último encabezado de la tabla (<c>Shared/_TablaColumnasBoton</c>).</summary>
    /// <param name="PanelId"><see cref="PanelColumnas.Id"/> del panel que abre.</param>
    /// <param name="ConAcciones">Si esa columna lleva los botones de cada fila.</param>
    public sealed record BotonColumnas(string PanelId, bool ConAcciones = true);

    /// <summary>Panel «Columnas» de una tabla configurable (<c>Shared/_TablaColumnasPanel</c>).</summary>
    /// <param name="Id">Id del panel; el botón «Columnas» lo abre con <c>popovertarget</c>.</param>
    /// <param name="Pantalla">Identifica la preferencia guardada (<c>erp:&lt;pantalla&gt;:columnas:v1:&lt;usuario&gt;</c>). No cambiarla: se perdería lo guardado.</param>
    /// <param name="Tabla">Selector CSS de la tabla.</param>
    /// <param name="Ayuda">Qué está siempre a la vista en esta tabla.</param>
    /// <param name="Evento">Evento del documento que avisa que la tabla se reemplazó; null si no se reemplaza.</param>
    /// <param name="Principal">Columna fija que ocupa el espacio libre de la tabla (Producto en Inventario), o null. No se mueve ni
    /// se oculta, pero se le puede dar un ancho, más angosto o más ancho, desde su borde o desde el panel. La pantalla decide adónde
    /// va el espacio que deja.</param>
    public sealed record PanelColumnas(
        string Id,
        string Pantalla,
        string Tabla,
        IReadOnlyList<ColumnaTabla> Columnas,
        string Ayuda,
        string? Evento = null,
        ColumnaPrincipal? Principal = null);

    /// <summary>Columna fija con ancho elegible (<see cref="PanelColumnas.Principal"/>).</summary>
    /// <param name="Clave">Valor de <c>data-col</c> de su encabezado; también la clave de su ancho en la preferencia guardada.</param>
    /// <param name="Titulo">Texto del panel.</param>
    public sealed record ColumnaPrincipal(string Clave, string Titulo);
}
