using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Services.Moneda
{
    /// <summary>Reglas puras de validación y vigencia de cotizaciones (sin base de datos ni reloj propio).</summary>
    public static class DolarReglas
    {
        public const decimal ValorMinimo = 1m;
        public const decimal ValorMaximo = 10_000_000m;

        /// <summary>Margen para relojes desfasados: una fecha de dato más adelantada que esto es inválida.</summary>
        public static readonly TimeSpan ToleranciaFechaFutura = TimeSpan.FromHours(2);

        /// <summary>Devuelve el motivo de invalidez de una lectura de proveedor, o null si es utilizable.</summary>
        public static string? ValidarLectura(LecturaDolar lectura, DateTime ahoraUtc)
        {
            if (lectura.Compra < ValorMinimo || lectura.Compra > ValorMaximo)
                return "el valor comprador está fuera de rango o es nulo";
            if (lectura.Venta < ValorMinimo || lectura.Venta > ValorMaximo)
                return "el valor vendedor está fuera de rango o es nulo";
            if (lectura.Venta < lectura.Compra)
                return "el valor vendedor es menor que el comprador";
            if (lectura.FechaDatoUtc == default)
                return "no informa la fecha del dato";
            if (lectura.FechaDatoUtc > ahoraUtc + ToleranciaFechaFutura)
                return "la fecha del dato está en el futuro";
            return null;
        }

        public static decimal VariacionPorcentaje(decimal anterior, decimal nuevo) =>
            anterior <= 0m ? 0m : Math.Round(Math.Abs(nuevo - anterior) / anterior * 100m, 2, MidpointRounding.AwayFromZero);

        public static bool TienePrioridadManual(DolarCotizacion manual, DateTime ahoraUtc) =>
            manual.Origen == OrigenCotizacionDolar.Manual
            && manual.ManualFinalizadaUtc == null
            && (manual.ManualHastaUtc == null || manual.ManualHastaUtc > ahoraUtc);

        /// <summary>
        /// Política de prioridad: una carga manual vigente manda sobre cualquier automática; al vencer o quitarse, vuelve la
        /// última automática de la fuente configurada. Si no hay ninguna automática, se conserva la última manual vencida
        /// por fecha, marcada como desactualizada; una carga quitada por un usuario no vuelve a usarse.
        /// Nunca se toma otra fuente automática por cuenta propia.
        /// </summary>
        /// <param name="ultimaManual">Última carga manual oficial (vigente o no).</param>
        /// <param name="ultimaAutomatica">Última automática oficial aceptada de la fuente configurada.</param>
        public static CotizacionEfectiva ResolverEfectiva(
            DolarCotizacion? ultimaManual,
            DolarCotizacion? ultimaAutomatica,
            DateTime ahoraUtc,
            int horasVigenciaDato)
        {
            if (ultimaManual != null && TienePrioridadManual(ultimaManual, ahoraUtc))
                return new CotizacionEfectiva(ultimaManual, EstadoCotizacionDolar.Vigente);

            if (ultimaAutomatica != null)
                return new CotizacionEfectiva(ultimaAutomatica,
                    EstadoPorAntiguedad(ultimaAutomatica.FechaDatoUtc, ahoraUtc, horasVigenciaDato));

            return ultimaManual is { ManualFinalizadaUtc: null }
                ? new CotizacionEfectiva(ultimaManual, EstadoCotizacionDolar.Desactualizada)
                : new CotizacionEfectiva(null, EstadoCotizacionDolar.SinCotizacion);
        }

        public static EstadoCotizacionDolar EstadoPorAntiguedad(DateTime fechaDatoUtc, DateTime ahoraUtc, int horasVigenciaDato) =>
            ahoraUtc - fechaDatoUtc > TimeSpan.FromHours(horasVigenciaDato)
                ? EstadoCotizacionDolar.Desactualizada
                : EstadoCotizacionDolar.Vigente;
    }

    public sealed record CotizacionEfectiva(DolarCotizacion? Cotizacion, EstadoCotizacionDolar Estado)
    {
        public bool EsManual => Cotizacion?.Origen == OrigenCotizacionDolar.Manual;
    }
}
