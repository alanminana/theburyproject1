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

        /// <summary>
        /// Un nombre por operación: el del botón que la empieza en Precios en dólares. Lo repiten el título de la vista previa, su botón
        /// final, la tabla de cambios y el detalle. Solo es el texto visible: el valor guardado sigue siendo el del enum.
        /// </summary>
        public static string Operacion(Models.Enums.TipoConversionMonetaria tipo) => tipo switch
        {
            Models.Enums.TipoConversionMonetaria.Activacion => "Pasar los precios a dólares",
            Models.Enums.TipoConversionMonetaria.Revaluacion => "Actualizar los precios al dólar de hoy",
            Models.Enums.TipoConversionMonetaria.Reversion => "Volver a precios en pesos",
            _ => "Recuperar el estado anterior"
        };
    }
}
