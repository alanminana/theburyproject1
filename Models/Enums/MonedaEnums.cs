namespace TheBuryProject.Models.Enums
{
    /// <summary>Modo monetario del ERP. Las operaciones (ventas, cobros, caja, facturación) son SIEMPRE en pesos.</summary>
    public enum ModoMonetario
    {
        Pesos = 0,
        Dolarizado = 1
    }

    /// <summary>Series de dólar que el ERP registra. Solo <see cref="Oficial"/> puede usarse en cálculos; Blue es informativo.</summary>
    public enum TipoDolar
    {
        Oficial = 1,
        Blue = 2
    }

    public enum FuenteCotizacionDolar
    {
        DolarApi = 1,
        Bluelytics = 2,
        Manual = 3
    }

    public enum OrigenCotizacionDolar
    {
        Automatica = 1,
        Manual = 2
    }

    public enum DisparadorActualizacionDolar
    {
        Programada = 1,
        Usuario = 2
    }

    public enum ResultadoActualizacionDolar
    {
        /// <summary>Se registró al menos una cotización oficial nueva.</summary>
        Exitosa = 1,
        /// <summary>El proveedor confirmó el dato ya registrado.</summary>
        SinCambios = 2,
        /// <summary>No se obtuvo una respuesta utilizable (red, timeout, HTTP, formato o valores inválidos).</summary>
        Error = 3,
        /// <summary>El dato llegó bien formado pero la variación supera el límite: requiere confirmación de un usuario.</summary>
        Rechazada = 4
    }

    public enum TipoConversionMonetaria
    {
        Activacion = 1,
        Revaluacion = 2,
        Reversion = 3,

        /// <summary>Restaura exactamente el estado anterior a una conversión confirmada por error.</summary>
        Recuperacion = 4
    }

    public enum EntidadConvertida
    {
        Producto = 1,
        PrecioLista = 2,
        ServicioVenta = 3
    }

    public enum EstadoCotizacionDolar
    {
        SinCotizacion = 0,
        Vigente = 1,
        Desactualizada = 2
    }
}
