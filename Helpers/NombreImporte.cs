namespace TheBuryProject.Helpers
{
    /// <summary>Nombre visible de cada importe convertido.</summary>
    public static class NombreImporte
    {
        public static string De(string campo) => campo switch
        {
            "PrecioCompra" or "Costo" => "Costo",
            "CostoEnvio" => "Costo de envío",
            "PercepcionesCompra" => "Percepciones",
            "OtrosCostosCompra" => "Otros costos",
            "PrecioVenta" => "Precio de venta",
            "Precio" => "Precio",
            _ => campo
        };

        public static string Operacion(Models.Enums.TipoConversionMonetaria tipo) => tipo switch
        {
            Models.Enums.TipoConversionMonetaria.Activacion => "Activación",
            Models.Enums.TipoConversionMonetaria.Revaluacion => "Revaluación",
            Models.Enums.TipoConversionMonetaria.Reversion => "Reversión",
            _ => "Recuperación"
        };
    }
}
