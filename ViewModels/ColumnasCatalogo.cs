namespace TheBuryProject.ViewModels
{
    /// <summary>
    /// Una columna configurable de la tabla de Productos de Inventario. Solo presentación: el encabezado, las celdas y el panel
    /// «Columnas» se arman con la misma lista, así no puede haber un encabezado sin su celda.
    /// </summary>
    /// <param name="Clave">Valor de <c>data-col</c> en el encabezado, en cada celda y en el panel; también la clave de la preferencia guardada.</param>
    /// <param name="Titulo">Texto del encabezado y del panel. Es también el <c>data-label</c> de la celda en tarjetas.</param>
    /// <param name="Orden">Clave de <c>orderBy</c> que ordena por esta columna, o null si no ordena.</param>
    /// <param name="Numerica">Importe o porcentaje: alineado a la derecha y con cifras tabulares.</param>
    /// <param name="VisiblePorDefecto">Visible sin preferencia guardada.</param>
    /// <param name="EnTarjeta">Forma parte de la tarjeta de pantallas angostas (composición fija: no la cambian las preferencias).</param>
    /// <param name="ParEnPesos">En una columna en dólares, la clave de su par en pesos; con «Ver en USD» el dólar va antes.</param>
    public sealed record ColumnaCatalogo(
        string Clave,
        string Titulo,
        string? Orden,
        bool Numerica,
        bool VisiblePorDefecto,
        bool EnTarjeta,
        string? ParEnPesos = null)
    {
        public bool EnDolares => ParEnPesos is not null;
    }

    public static class ColumnasCatalogo
    {
        public const string Stock = "stock";
        public const string Precio = "precio";
        public const string PrecioUsd = "precio-usd";
        public const string Costo = "costo";
        public const string Margen = "margen";
        public const string Comision = "comision";

        /// <summary>
        /// Columnas configurables en su orden por defecto. Las fijas (selección, producto y acciones) no están en la lista.
        /// </summary>
        /// <param name="conEquivalente">Hay cotización publicada: existen las columnas en dólares (D-5).</param>
        /// <param name="usdPrimero">La moneda visible del usuario es USD: cada importe en dólares va antes que su par en pesos.</param>
        /// <param name="puedeVerCosto">El usuario puede editar productos (decisión del propietario del 2026-12-20).</param>
        public static IReadOnlyList<ColumnaCatalogo> Para(bool conEquivalente, bool usdPrimero, bool puedeVerCosto)
        {
            var columnas = new List<ColumnaCatalogo>
            {
                new("codigo", "Código", "codigo", Numerica: false, VisiblePorDefecto: false, EnTarjeta: false),
                new("categoria", "Categoría", "categoria", Numerica: false, VisiblePorDefecto: false, EnTarjeta: false),
                new("marca", "Marca", "marca", Numerica: false, VisiblePorDefecto: false, EnTarjeta: false),
                new(Stock, "Stock", "stock", Numerica: false, VisiblePorDefecto: true, EnTarjeta: true)
            };

            void Par(ColumnaCatalogo pesos, ColumnaCatalogo? dolares)
            {
                if (dolares is null) { columnas.Add(pesos); return; }
                columnas.AddRange(usdPrimero ? [dolares, pesos] : [pesos, dolares]);
            }

            Par(new(Precio, "Precio vigente", "precio", Numerica: true, VisiblePorDefecto: true, EnTarjeta: true),
                conEquivalente ? new(PrecioUsd, "Equivalente US$", "precio-usd", Numerica: true, VisiblePorDefecto: true, EnTarjeta: true, ParEnPesos: Precio) : null);
            Par(new("base", "Precio base", "precioventa", Numerica: true, VisiblePorDefecto: false, EnTarjeta: false),
                conEquivalente ? new("base-usd", "Precio base US$", "base-usd", Numerica: true, VisiblePorDefecto: false, EnTarjeta: false, ParEnPesos: "base") : null);
            if (puedeVerCosto)
            {
                Par(new(Costo, "Costo", "preciocompra", Numerica: true, VisiblePorDefecto: false, EnTarjeta: false),
                    conEquivalente ? new("costo-usd", "Costo US$", "costo-usd", Numerica: true, VisiblePorDefecto: false, EnTarjeta: false, ParEnPesos: Costo) : null);
            }

            columnas.Add(new(Margen, "Margen", "margen", Numerica: true, VisiblePorDefecto: true, EnTarjeta: false));
            columnas.Add(new(Comision, "Comisión", "comision", Numerica: true, VisiblePorDefecto: true, EnTarjeta: true));
            return columnas;
        }
    }
}
