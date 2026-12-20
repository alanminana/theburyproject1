using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Services.Moneda
{
    public sealed record ResultadoOperacionDolar(bool Exitoso, string Mensaje)
    {
        /// <summary>La carga manual se rechazó solo porque supera la variación máxima: se puede repetir confirmándola.</summary>
        public bool RequiereConfirmarVariacion { get; init; }

        public static ResultadoOperacionDolar Ok(string mensaje) => new(true, mensaje);
        public static ResultadoOperacionDolar Falla(string mensaje) => new(false, mensaje);
        public static ResultadoOperacionDolar FallaPorVariacion(string mensaje) => new(false, mensaje) { RequiereConfirmarVariacion = true };
    }

    /// <summary>Foto del estado cambiario para el Dashboard y la pantalla de configuración. Solo lee la base.</summary>
    public sealed class EstadoDolar
    {
        public required ConfiguracionMoneda Configuracion { get; init; }

        /// <summary>Último oficial automático de la fuente configurada.</summary>
        public DolarCotizacion? Oficial { get; init; }

        /// <summary>Último blue automático de la fuente configurada. Informativo: no entra en ningún cálculo.</summary>
        public DolarCotizacion? Blue { get; init; }

        /// <summary>Oficial comprador que usa el ERP (manual vigente o última automática).</summary>
        public required CotizacionEfectiva Efectiva { get; init; }

        public EstadoCotizacionDolar EstadoBlue { get; init; }

        public DolarActualizacionIntento? UltimoIntento { get; init; }

        /// <summary>Rechazo por variación que todavía puede confirmarse (es el último intento y es reciente).</summary>
        public DolarActualizacionIntento? RechazoConfirmable { get; init; }

        public bool UltimoIntentoFallido =>
            UltimoIntento is { Resultado: ResultadoActualizacionDolar.Error or ResultadoActualizacionDolar.Rechazada, ConfirmadoUtc: null };
    }

    public sealed record CargaManualDolar(
        decimal Compra,
        decimal? Venta,
        DateTime? HastaUtc,
        string Motivo,
        bool ConfirmaVariacion);

    public sealed record ConfiguracionMonedaCambios(
        bool ActualizacionAutomatica,
        FuenteCotizacionDolar FuenteAutomatica,
        int FrecuenciaMinutos,
        int HorasVigenciaDato,
        decimal VariacionMaximaPorcentaje,
        byte[]? RowVersion);

    public sealed record PaginaHistorialDolar(
        IReadOnlyList<DolarCotizacion> Cotizaciones,
        int Total,
        int Pagina,
        int TamanoPagina)
    {
        public int TotalPaginas => Math.Max(1, (int)Math.Ceiling(Total / (double)TamanoPagina));
    }
}
