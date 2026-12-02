using System.Globalization;
using System.Net;
using System.Text.Json;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Services.Moneda
{
    public sealed record LecturaDolar(TipoDolar Tipo, decimal Compra, decimal Venta, DateTime FechaDatoUtc);

    public sealed class ProveedorDolarException : Exception
    {
        public bool EsTransitorio { get; }

        public ProveedorDolarException(string mensaje, bool esTransitorio, Exception? interna = null)
            : base(mensaje, interna)
        {
            EsTransitorio = esTransitorio;
        }
    }

    public interface IProveedorDolar
    {
        FuenteCotizacionDolar Fuente { get; }

        /// <summary>
        /// Devuelve las series que el proveedor informó. Una serie ausente o con campos faltantes no se incluye.
        /// Lanza <see cref="ProveedorDolarException"/> si no hay respuesta utilizable.
        /// </summary>
        Task<IReadOnlyList<LecturaDolar>> ObtenerAsync(CancellationToken cancellationToken);
    }

    /// <summary>
    /// Base HTTP: una sola petición por consulta, timeout por intento y un único reintento ante fallas transitorias
    /// (red, timeout, 5xx). Un 4xx o un 429 no se reintentan.
    /// </summary>
    public abstract class ProveedorDolarHttp : IProveedorDolar
    {
        private const int MaximoIntentos = 2;
        private readonly HttpClient _http;
        private readonly TimeSpan _demoraReintento;

        protected ProveedorDolarHttp(HttpClient http, TimeSpan? demoraReintento = null)
        {
            _http = http;
            _demoraReintento = demoraReintento ?? TimeSpan.FromSeconds(1);
        }

        public abstract FuenteCotizacionDolar Fuente { get; }

        protected abstract string Ruta { get; }

        protected abstract IReadOnlyList<LecturaDolar> Interpretar(JsonElement raiz);

        public async Task<IReadOnlyList<LecturaDolar>> ObtenerAsync(CancellationToken cancellationToken)
        {
            for (var intento = 1; ; intento++)
            {
                try
                {
                    return await ConsultarAsync(cancellationToken);
                }
                catch (ProveedorDolarException ex) when (ex.EsTransitorio && intento < MaximoIntentos)
                {
                    await Task.Delay(_demoraReintento, cancellationToken);
                }
            }
        }

        private async Task<IReadOnlyList<LecturaDolar>> ConsultarAsync(CancellationToken cancellationToken)
        {
            try
            {
                using var respuesta = await _http.GetAsync(Ruta, cancellationToken);
                if (!respuesta.IsSuccessStatusCode)
                {
                    var codigo = (int)respuesta.StatusCode;
                    throw new ProveedorDolarException(
                        respuesta.StatusCode == HttpStatusCode.TooManyRequests
                            ? "El proveedor limitó las consultas (429)."
                            : $"El proveedor respondió HTTP {codigo}.",
                        esTransitorio: codigo >= 500);
                }

                using var documento = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync(cancellationToken));
                return Interpretar(documento.RootElement);
            }
            catch (HttpRequestException ex)
            {
                throw new ProveedorDolarException("No se pudo conectar con el proveedor.", esTransitorio: true, ex);
            }
            catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
            {
                throw new ProveedorDolarException("El proveedor no respondió a tiempo.", esTransitorio: true, ex);
            }
            catch (JsonException ex)
            {
                throw new ProveedorDolarException("La respuesta del proveedor no es JSON válido.", esTransitorio: false, ex);
            }
        }

        protected static bool TryLeerDecimal(JsonElement objeto, string propiedad, out decimal valor)
        {
            valor = 0m;
            return objeto.ValueKind == JsonValueKind.Object
                && objeto.TryGetProperty(propiedad, out var elemento)
                && elemento.ValueKind == JsonValueKind.Number
                && elemento.TryGetDecimal(out valor);
        }

        protected static bool TryLeerFechaUtc(JsonElement objeto, string propiedad, out DateTime fechaUtc)
        {
            fechaUtc = default;
            if (objeto.ValueKind != JsonValueKind.Object
                || !objeto.TryGetProperty(propiedad, out var elemento)
                || elemento.ValueKind != JsonValueKind.String
                || !DateTimeOffset.TryParse(elemento.GetString(), CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal, out var fecha))
                return false;

            fechaUtc = fecha.UtcDateTime;
            return true;
        }
    }

    /// <summary>https://dolarapi.com — <c>/v1/dolares</c> trae oficial y blue en una sola petición.</summary>
    public sealed class DolarApiProveedor : ProveedorDolarHttp
    {
        public static readonly Uri BaseUri = new("https://dolarapi.com/");

        public DolarApiProveedor(HttpClient http) : base(http) { }

        internal DolarApiProveedor(HttpClient http, TimeSpan demoraReintento) : base(http, demoraReintento) { }

        public override FuenteCotizacionDolar Fuente => FuenteCotizacionDolar.DolarApi;

        protected override string Ruta => "v1/dolares";

        protected override IReadOnlyList<LecturaDolar> Interpretar(JsonElement raiz)
        {
            if (raiz.ValueKind != JsonValueKind.Array)
                throw new ProveedorDolarException("La respuesta de DolarAPI no tiene el formato esperado.", false);

            var lecturas = new List<LecturaDolar>(2);
            foreach (var item in raiz.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object
                    || !item.TryGetProperty("casa", out var casa)
                    || casa.ValueKind != JsonValueKind.String)
                    continue;

                TipoDolar? tipo = casa.GetString() switch
                {
                    "oficial" => TipoDolar.Oficial,
                    "blue" => TipoDolar.Blue,
                    _ => null
                };

                if (tipo is { } t
                    && TryLeerDecimal(item, "compra", out var compra)
                    && TryLeerDecimal(item, "venta", out var venta)
                    && TryLeerFechaUtc(item, "fechaActualizacion", out var fecha))
                    lecturas.Add(new LecturaDolar(t, compra, venta, fecha));
            }

            return lecturas;
        }
    }

    /// <summary>https://bluelytics.com.ar — <c>/v2/latest</c>; una sola fecha para todas las series.</summary>
    public sealed class BluelyticsProveedor : ProveedorDolarHttp
    {
        public static readonly Uri BaseUri = new("https://api.bluelytics.com.ar/");

        public BluelyticsProveedor(HttpClient http) : base(http) { }

        internal BluelyticsProveedor(HttpClient http, TimeSpan demoraReintento) : base(http, demoraReintento) { }

        public override FuenteCotizacionDolar Fuente => FuenteCotizacionDolar.Bluelytics;

        protected override string Ruta => "v2/latest";

        protected override IReadOnlyList<LecturaDolar> Interpretar(JsonElement raiz)
        {
            if (raiz.ValueKind != JsonValueKind.Object || !TryLeerFechaUtc(raiz, "last_update", out var fecha))
                throw new ProveedorDolarException("La respuesta de Bluelytics no tiene el formato esperado.", false);

            var lecturas = new List<LecturaDolar>(2);
            foreach (var (propiedad, tipo) in new[] { ("oficial", TipoDolar.Oficial), ("blue", TipoDolar.Blue) })
            {
                if (raiz.TryGetProperty(propiedad, out var serie)
                    && TryLeerDecimal(serie, "value_buy", out var compra)
                    && TryLeerDecimal(serie, "value_sell", out var venta))
                    lecturas.Add(new LecturaDolar(tipo, compra, venta, fecha));
            }

            return lecturas;
        }
    }
}
