using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Exceptions;

namespace TheBuryProject.Services.Moneda
{
    /// <summary>Cotización con la que se pacta una venta en USD: dólar oficial comprador VIGENTE (VP-04), con su registro, fuente y fecha.</summary>
    public sealed record CotizacionPacto(decimal Valor, int Id, string Fuente, DateTime FechaDatoUtc);

    /// <summary>Se intentó operar una venta en dólares con una cotización distinta de la que se mostró (o sin cotización vigente).</summary>
    public sealed class CotizacionPactoCambiadaException(string mensaje, CotizacionPacto? vigente) : InvalidOperationException(mensaje),
        IRechazoPorConfiguracion
    {
        public CotizacionPacto? Vigente { get; } = vigente;

        /// <summary>B-9: sin cotización vigente, se arregla cargando el dólar de hoy; si solo cambió, no falta configurar nada.</summary>
        public FaltaConfiguracion? Falta => Vigente is null ? FaltaConfiguracion.CotizacionDolar : null;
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
            // Kind Utc: EF la lee como Unspecified y el JSON salía sin «Z» (el navegador la tomaba como hora local).
            return new CotizacionPacto(efectiva.Compra, efectiva.Id, PactoVentaUsd.DescribirFuente(registro?.Fuente, registro?.Origen),
                DateTime.SpecifyKind(efectiva.FechaDatoUtc, DateTimeKind.Utc));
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

        /// <summary>
        /// Medios admitidos: los de cobro inmediato y, desde D49-P1, el crédito personal (financiación con el motor de créditos). Cuenta corriente,
        /// cheques y notas de crédito en dólares siguen sin reglas definidas.
        /// </summary>
        public static string? MotivoMedioNoPermitido(TipoPago tipoPago) => MediosPermitidos.Contains(tipoPago) || tipoPago == TipoPago.CreditoPersonal
            ? null
            : $"Una venta en dólares no se puede cobrar con {tipoPago.GetDisplayName().ToLowerInvariant()}. Elegí otra forma de pago o pasala a pesos.";

        /// <summary>
        /// D49-P1: anticipo de una venta pactada en USD convertido UNA vez a la cotización del pacto. <paramref name="Pesos"/> es lo que ingresa en la
        /// caja en pesos; <paramref name="Usd"/> lo que descuenta del total pactado; <paramref name="Billete"/> los dólares billete, si se paga así.
        /// </summary>
        public sealed record AnticipoPacto(decimal Pesos, decimal Usd, decimal? Billete);

        /// <summary>
        /// Anticipo en pesos (<c>Usd = round2(pesos ÷ q)</c>) o en dólares billete (<c>Pesos = round2(billete × q)</c>, <c>Usd = billete</c>).
        /// Cada moneda cierra por su lado: pesos de la venta = anticipo en pesos + financiado en pesos; US$ pactados = anticipo en US$ + capital en US$.
        /// Etapa 2 (decisión 4, pagos mixtos): con <paramref name="mixto"/> el anticipo es una parte en pesos (<paramref name="anticipoPesos"/>) más
        /// dólares billete; cada parte se convierte por su lado: <c>Pesos = pesos + round2(billete × q)</c>, <c>Usd = round2(pesos ÷ q) + billete</c>.
        /// Sin <paramref name="mixto"/>, con billetes, <paramref name="anticipoPesos"/> no cuenta (el formulario manda ahí el equivalente mostrado).
        /// </summary>
        public static AnticipoPacto CalcularAnticipo(decimal anticipoPesos, decimal? billeteUsd, decimal cotizacion, bool mixto = false)
        {
            if (cotizacion <= 0m)
                throw new ArgumentOutOfRangeException(nameof(cotizacion), "La cotización debe ser mayor que cero.");
            if (mixto && billeteUsd is null)
                throw new InvalidOperationException("Ingresá los dólares billete del anticipo, o elegí «Anticipo en pesos».");
            if (billeteUsd is { } billete)
            {
                if (billete <= 0m || decimal.Round(billete, DecimalesUsd) != billete)
                    throw new InvalidOperationException("Ingresá los dólares billete del anticipo: mayor a cero, con hasta dos decimales.");
                var equivalente = decimal.Round(billete * cotizacion, 2, MidpointRounding.AwayFromZero);
                if (!mixto)
                    return new AnticipoPacto(equivalente, billete, billete);
                // La parte en pesos tiene que valer al menos US$ 0,01: si no, el anticipo no se distingue de uno solo en billetes.
                if (anticipoPesos <= 0m || decimal.Round(anticipoPesos, 2) != anticipoPesos || TotalUsd(anticipoPesos, cotizacion) < 0.01m)
                    throw new InvalidOperationException(
                        "Ingresá la parte del anticipo que se paga en pesos (al menos el equivalente a US$ 0,01), o elegí «Anticipo en dólares billete».");
                return new AnticipoPacto(anticipoPesos + equivalente, TotalUsd(anticipoPesos, cotizacion) + billete, billete);
            }
            if (anticipoPesos < 0m)
                throw new InvalidOperationException("El anticipo no puede ser negativo.");
            return new AnticipoPacto(anticipoPesos, TotalUsd(anticipoPesos, cotizacion), null);
        }

        /// <summary>
        /// Anticipo de un crédito ya configurado, desde lo persistido: <paramref name="anticipoPesosTotal"/> (total de la venta menos el financiado o
        /// el ingreso en pesos asentado), los billetes y el anticipo en US$ guardados. Es mixto solo si el anticipo en US$ supera a los billetes; si no,
        /// es el de siempre (y la comprobación del llamador exige que los pesos sean exactamente el equivalente de los billetes).
        /// </summary>
        public static AnticipoPacto ReconstruirAnticipo(decimal anticipoPesosTotal, decimal? billeteUsd, decimal anticipoUsdGuardado, decimal cotizacion)
        {
            if (billeteUsd is not { } billete || anticipoUsdGuardado <= billete)
                return CalcularAnticipo(anticipoPesosTotal, billeteUsd, cotizacion);
            var parteEnPesos = anticipoPesosTotal - decimal.Round(billete * cotizacion, 2, MidpointRounding.AwayFromZero);
            return CalcularAnticipo(parteEnPesos, billete, cotizacion, mixto: true);
        }

        /// <summary>Capital en dólares de la financiación: total pactado menos el anticipo en US$. Nunca se reconvierte desde pesos.</summary>
        public static decimal CapitalUsd(decimal totalPactadoUsd, AnticipoPacto anticipo) => totalPactadoUsd - anticipo.Usd;

        public static decimal TotalUsd(decimal totalPesos, decimal cotizacion)
        {
            if (cotizacion <= 0m)
                throw new ArgumentOutOfRangeException(nameof(cotizacion), "La cotización debe ser mayor que cero.");
            return decimal.Round(totalPesos / cotizacion, DecimalesUsd, MidpointRounding.AwayFromZero);
        }

        /// <summary>
        /// Precio publicado en USD de un producto (VP-03): el de su lista de precios vigente o, si no tiene lista propia, el del producto. Null o
        /// cero: no tiene precio en dólares y se convierte desde pesos. Lo usan la venta y el presupuesto en USD (mismo criterio).
        /// </summary>
        public static decimal? UsdPublicado(TheBuryProject.Services.Models.PrecioVigenteResultado? precioVigente, decimal? precioVentaUsdProducto)
        {
            var usd = precioVigente is { EsFallbackProductoBase: false, PrecioListaUsd: { } usdLista } ? usdLista : precioVentaUsdProducto;
            return usd is > 0m ? usd : null;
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
