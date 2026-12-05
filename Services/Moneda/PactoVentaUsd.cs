using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Services.Moneda
{
    /// <summary>Cotización con la que se pacta una venta en USD: dólar oficial comprador VIGENTE (VP-04), con su registro, fuente y fecha.</summary>
    public sealed record CotizacionPacto(decimal Valor, int Id, string Fuente, DateTime FechaDatoUtc);

    /// <summary>Se intentó operar una venta en dólares con una cotización distinta de la que se mostró (o sin cotización vigente).</summary>
    public sealed class CotizacionPactoCambiadaException(string mensaje, CotizacionPacto? vigente) : InvalidOperationException(mensaje)
    {
        public CotizacionPacto? Vigente { get; } = vigente;
    }

    public interface ICotizacionPactoProvider
    {
        /// <summary>La cotización vigente para pactar, o null si no hay una VIGENTE (una desactualizada no sirve para pactar).</summary>
        Task<CotizacionPacto?> ObtenerVigenteAsync(CancellationToken cancellationToken = default);
    }

    public sealed class CotizacionPactoProvider(AppDbContext context, ICotizacionDeudaProvider cotizaciones) : ICotizacionPactoProvider
    {
        public async Task<CotizacionPacto?> ObtenerVigenteAsync(CancellationToken cancellationToken = default)
        {
            var efectiva = await cotizaciones.ObtenerAsync(cancellationToken);
            if (efectiva is null || efectiva.Estado != EstadoCotizacionDolar.Vigente || efectiva.Compra <= 0m)
                return null;
            var registro = await context.CotizacionesDolar.AsNoTracking()
                .Where(c => c.Id == efectiva.Id)
                .Select(c => new { c.Fuente, c.Origen })
                .FirstOrDefaultAsync(cancellationToken);
            return new CotizacionPacto(efectiva.Compra, efectiva.Id, PactoVentaUsd.DescribirFuente(registro?.Fuente, registro?.Origen), efectiva.FechaDatoUtc);
        }
    }

    /// <summary>
    /// Fase 4.9: matemática y reglas del pacto de una venta en USD (VP-02 a VP-04).
    /// <list type="bullet">
    /// <item>Los importes se calculan como siempre, en pesos (descuentos, recargos, envío, armado): no cambia ninguna regla de precios (VP-03 a).</item>
    /// <item>Con el catálogo dolarizado, el precio unitario de un producto con precio publicado en USD es ESE precio (al centavo) y sus pesos son su
    /// equivalente a la cotización pactada: una diferencia entre la cotización aplicada a los precios y la vigente no cambia el precio en USD
    /// publicado, y el catálogo no se toca (sin revaluación). Los productos sin precio en USD y los servicios se convierten desde pesos.</item>
    /// <item>Total pactado = total a cobrar ÷ cotización pactada, al centavo (redondeo comercial habitual).</item>
    /// </list>
    /// </summary>
    public static class PactoVentaUsd
    {
        public const int DecimalesUsd = 2;

        /// <summary>Medios de cobro inmediato admitidos en la primera versión (VP-01 a). Crédito, cuenta corriente, cheque y nota de crédito: no.</summary>
        public static readonly IReadOnlySet<TipoPago> MediosPermitidos = new HashSet<TipoPago>
        {
            TipoPago.Efectivo, TipoPago.Transferencia, TipoPago.TarjetaDebito, TipoPago.TarjetaCredito, TipoPago.MercadoPago
        };

        public static string? MotivoMedioNoPermitido(TipoPago tipoPago) => MediosPermitidos.Contains(tipoPago)
            ? null
            : tipoPago == TipoPago.CreditoPersonal
                ? "Una venta en dólares todavía no se puede financiar con crédito personal."
                : $"Una venta en dólares se cobra completa al confirmarla: el medio «{tipoPago}» no está admitido (reglas de cuenta corriente, cheques y notas de crédito en dólares sin definir).";

        public static decimal TotalUsd(decimal totalPesos, decimal cotizacion)
        {
            if (cotizacion <= 0m)
                throw new ArgumentOutOfRangeException(nameof(cotizacion), "La cotización debe ser mayor que cero.");
            return decimal.Round(totalPesos / cotizacion, DecimalesUsd, MidpointRounding.AwayFromZero);
        }

        /// <summary>Precio en pesos de un precio publicado en USD (al centavo de dólar) a la cotización pactada.</summary>
        public static decimal PesosDesdeUsdPublicado(decimal usdPublicado, decimal cotizacion) =>
            ConversionPrecios.APesos(decimal.Round(usdPublicado, DecimalesUsd, MidpointRounding.AwayFromZero), cotizacion);

        public static void FijarCotizacion(Venta venta, CotizacionPacto cotizacion)
        {
            venta.CotizacionPactada = cotizacion.Valor;
            venta.CotizacionPactadaId = cotizacion.Id;
            venta.CotizacionPactadaFuente = cotizacion.Fuente;
            venta.CotizacionPactadaFechaUtc = cotizacion.FechaDatoUtc;
        }

        /// <summary>Total pactado desde el total a cobrar ya calculado (exige la cotización fijada).</summary>
        public static void CompletarTotal(Venta venta)
        {
            if (venta.MonedaComercial != CodigoMoneda.USD)
            {
                Limpiar(venta);
                return;
            }
            if (venta.CotizacionPactada is not { } q)
                throw new InvalidOperationException("La venta en dólares no tiene cotización pactada.");
            venta.TotalPactadoUsd = venta.TotalACobrar > 0m ? TotalUsd(venta.TotalACobrar, q) : null;
        }

        public static void Limpiar(Venta venta)
        {
            venta.TotalPactadoUsd = null;
            venta.CotizacionPactada = null;
            venta.CotizacionPactadaId = null;
            venta.CotizacionPactadaFuente = null;
            venta.CotizacionPactadaFechaUtc = null;
        }

        public static string DescribirFuente(FuenteCotizacionDolar? fuente, OrigenCotizacionDolar? origen) =>
            "Dólar oficial comprador · " + (fuente switch
            {
                FuenteCotizacionDolar.DolarApi => "DolarApi",
                FuenteCotizacionDolar.Bluelytics => "Bluelytics",
                FuenteCotizacionDolar.Manual => "carga manual",
                _ => "fuente no registrada"
            }) + (origen == OrigenCotizacionDolar.Manual && fuente != FuenteCotizacionDolar.Manual ? " (manual)" : "");
    }
}
