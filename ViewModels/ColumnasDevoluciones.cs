namespace TheBuryProject.ViewModels
{
    /// <summary>
    /// Columnas configurables de las dos tablas de Devoluciones. Usan las mismas claves que <see cref="ColumnasVentas"/> donde el dato es
    /// el mismo: la tarjeta de teléfono del listado (ventas-index.css) se arma con ellas.
    /// </summary>
    public static class ColumnasDevoluciones
    {
        public const string Numero = "numero";
        public const string Fecha = "fecha";
        public const string Cliente = "cliente";
        public const string Venta = "venta";
        public const string Producto = "producto";
        public const string Motivo = "motivo";
        public const string Resolucion = "resolucion";
        public const string Estado = "estado";
        public const string Total = "total";
        public const string Vence = "vence";
        public const string Inicio = "inicio";
        public const string Cobertura = "cobertura";

        public static readonly IReadOnlyList<ColumnaTabla> Devoluciones =
        [
            new(Numero, "Devolución", Numero, Numerica: false, VisiblePorDefecto: true, EnTarjeta: true, Protegida: true),
            new(Fecha, "Fecha", Fecha, Numerica: false, VisiblePorDefecto: true, EnTarjeta: true),
            new(Cliente, "Cliente", Cliente, Numerica: false, VisiblePorDefecto: true, EnTarjeta: true, Protegida: true),
            new(Venta, "Venta", Venta, Numerica: false, VisiblePorDefecto: true, EnTarjeta: false),
            new(Producto, "Producto", null, Numerica: false, VisiblePorDefecto: false, EnTarjeta: false),
            new(Motivo, "Por qué", Motivo, Numerica: false, VisiblePorDefecto: false, EnTarjeta: false),
            new(Resolucion, "Cómo se resuelve", Resolucion, Numerica: false, VisiblePorDefecto: true, EnTarjeta: true),
            new(Estado, "Estado", Estado, Numerica: false, VisiblePorDefecto: true, EnTarjeta: true, Protegida: true),
            new(Total, "Total", Total, Numerica: true, VisiblePorDefecto: true, EnTarjeta: true, Protegida: true)
        ];

        public static readonly IReadOnlyList<ColumnaTabla> Garantias =
        [
            new(Numero, "Garantía", Numero, Numerica: false, VisiblePorDefecto: true, EnTarjeta: true, Protegida: true),
            new(Cliente, "Cliente", Cliente, Numerica: false, VisiblePorDefecto: true, EnTarjeta: true, Protegida: true),
            new(Producto, "Producto", Producto, Numerica: false, VisiblePorDefecto: true, EnTarjeta: true),
            new(Cobertura, "Cobertura", null, Numerica: false, VisiblePorDefecto: true, EnTarjeta: true),
            new(Inicio, "Desde", Inicio, Numerica: false, VisiblePorDefecto: false, EnTarjeta: false),
            new(Vence, "Vence", Vence, Numerica: false, VisiblePorDefecto: true, EnTarjeta: true, Protegida: true),
            new(Estado, "Estado", Estado, Numerica: false, VisiblePorDefecto: true, EnTarjeta: true, Protegida: true)
        ];
    }
}
