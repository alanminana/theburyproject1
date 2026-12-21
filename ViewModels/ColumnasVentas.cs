namespace TheBuryProject.ViewModels
{
    /// <summary>Columnas configurables del listado de ventas. Las acciones no están en la lista: son fijas.</summary>
    public static class ColumnasVentas
    {
        public const string Numero = "numero";
        public const string Fecha = "fecha";
        public const string Cliente = "cliente";
        public const string Estado = "estado";
        public const string Pago = "pago";
        public const string Entrega = "entrega";
        public const string Vendedor = "vendedor";
        public const string Total = "total";

        /// <param name="conEntrega">Vista «Por entregar»: el estado y la fecha del envío son el dato que se busca.</param>
        public static IReadOnlyList<ColumnaTabla> Para(bool conEntrega) =>
        [
            new(Numero, "Venta", Numero, Numerica: false, VisiblePorDefecto: true, EnTarjeta: true, Protegida: true),
            new(Fecha, "Fecha", Fecha, Numerica: false, VisiblePorDefecto: true, EnTarjeta: true),
            new(Cliente, "Cliente", Cliente, Numerica: false, VisiblePorDefecto: true, EnTarjeta: true, Protegida: true),
            new(Estado, "Estado", Estado, Numerica: false, VisiblePorDefecto: true, EnTarjeta: true, Protegida: true),
            new(Entrega, "Entrega", Entrega, Numerica: false, VisiblePorDefecto: conEntrega, EnTarjeta: conEntrega),
            new(Pago, "Forma de pago", Pago, Numerica: false, VisiblePorDefecto: !conEntrega, EnTarjeta: !conEntrega),
            new(Vendedor, "Vendedor", Vendedor, Numerica: false, VisiblePorDefecto: false, EnTarjeta: false),
            new(Total, "Total", Total, Numerica: true, VisiblePorDefecto: true, EnTarjeta: true, Protegida: true)
        ];
    }
}
