using System.Net;
using System.Text.Json;

namespace TheBuryProject.Services.Geografia
{
    public sealed record ProvinciaGeoref(string Id, string Nombre);

    public sealed record LocalidadGeoref(string Id, string ProvinciaId, string Nombre, string? Departamento, string? Categoria);

    public sealed record DescargaGeoref(IReadOnlyList<ProvinciaGeoref> Provincias, IReadOnlyList<LocalidadGeoref> Localidades);

    public sealed class GeorefException : Exception
    {
        public bool EsTransitorio { get; }

        public GeorefException(string mensaje, bool esTransitorio, Exception? interna = null)
            : base(mensaje, interna)
        {
            EsTransitorio = esTransitorio;
        }
    }

    public interface IGeorefCliente
    {
        /// <summary>Descarga provincias y localidades. Lanza <see cref="GeorefException"/> si no hay respuesta utilizable.</summary>
        Task<DescargaGeoref> DescargarAsync(CancellationToken cancellationToken);
    }

    /// <summary>
    /// API Georef del Estado (<c>apis.datos.gob.ar/georef</c>): pública y sin clave. Las localidades se piden de a
    /// <see cref="TamanoPagina"/>, el tope de la API, y se pagina con <c>inicio</c> por si la lista crece. No se usan los
    /// asentamientos: son más de diez mil parajes que ensuciarían la búsqueda.
    /// </summary>
    public sealed class GeorefCliente : IGeorefCliente
    {
        public static readonly Uri BaseUri = new("https://apis.datos.gob.ar/georef/api/");
        public const int TamanoPagina = 5000;
        private const int MaximoPaginas = 10;
        private const int MaximoIntentos = 2;

        private readonly HttpClient _http;
        private readonly TimeSpan _demoraReintento;

        public GeorefCliente(HttpClient http) : this(http, null) { }

        internal GeorefCliente(HttpClient http, TimeSpan? demoraReintento)
        {
            _http = http;
            _demoraReintento = demoraReintento ?? TimeSpan.FromSeconds(2);
        }

        public async Task<DescargaGeoref> DescargarAsync(CancellationToken cancellationToken)
        {
            var provincias = new List<ProvinciaGeoref>();
            using (var documento = await ConsultarAsync("provincias?campos=id,nombre&max=100&orden=id", cancellationToken))
            {
                foreach (var item in Lista(documento.RootElement, "provincias"))
                    provincias.Add(new ProvinciaGeoref(Texto(item, "id") ?? string.Empty, Texto(item, "nombre") ?? string.Empty));
            }

            var localidades = new List<LocalidadGeoref>();
            for (var pagina = 0; ; pagina++)
            {
                if (pagina == MaximoPaginas)
                    throw new GeorefException("La lista de localidades tiene más páginas de las esperadas.", esTransitorio: false);

                using var documento = await ConsultarAsync(
                    "localidades?campos=id,nombre,categoria,provincia.id,departamento.nombre&aplanar=true&orden=id" +
                    $"&max={TamanoPagina}&inicio={pagina * TamanoPagina}",
                    cancellationToken);
                var raiz = documento.RootElement;
                var recibidas = 0;
                foreach (var item in Lista(raiz, "localidades"))
                {
                    recibidas++;
                    localidades.Add(new LocalidadGeoref(
                        Texto(item, "id") ?? string.Empty,
                        Texto(item, "provincia_id") ?? string.Empty,
                        Texto(item, "nombre") ?? string.Empty,
                        Texto(item, "departamento_nombre"),
                        Texto(item, "categoria")));
                }

                if (!raiz.TryGetProperty("total", out var total) || !total.TryGetInt32(out var cantidadTotal))
                    throw new GeorefException("La respuesta de localidades no informa el total.", esTransitorio: false);
                if (recibidas == 0 || localidades.Count >= cantidadTotal)
                    break;
            }

            return new DescargaGeoref(provincias, localidades);
        }

        private async Task<JsonDocument> ConsultarAsync(string ruta, CancellationToken cancellationToken)
        {
            for (var intento = 1; ; intento++)
            {
                try
                {
                    return await ConsultarUnaVezAsync(ruta, cancellationToken);
                }
                catch (GeorefException ex) when (ex.EsTransitorio && intento < MaximoIntentos)
                {
                    await Task.Delay(_demoraReintento, cancellationToken);
                }
            }
        }

        private async Task<JsonDocument> ConsultarUnaVezAsync(string ruta, CancellationToken cancellationToken)
        {
            try
            {
                using var respuesta = await _http.GetAsync(ruta, cancellationToken);
                if (!respuesta.IsSuccessStatusCode)
                {
                    var codigo = (int)respuesta.StatusCode;
                    throw new GeorefException(
                        respuesta.StatusCode == HttpStatusCode.TooManyRequests
                            ? "La API Georef limitó las consultas (429)."
                            : $"La API Georef respondió HTTP {codigo}.",
                        esTransitorio: codigo >= 500);
                }

                return JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync(cancellationToken));
            }
            catch (HttpRequestException ex)
            {
                throw new GeorefException("No se pudo conectar con la API Georef.", esTransitorio: true, ex);
            }
            catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
            {
                throw new GeorefException("La API Georef no respondió a tiempo.", esTransitorio: true, ex);
            }
            catch (JsonException ex)
            {
                throw new GeorefException("La respuesta de la API Georef no es JSON válido.", esTransitorio: false, ex);
            }
        }

        private static JsonElement.ArrayEnumerator Lista(JsonElement raiz, string propiedad)
        {
            if (raiz.ValueKind != JsonValueKind.Object
                || !raiz.TryGetProperty(propiedad, out var lista)
                || lista.ValueKind != JsonValueKind.Array)
                throw new GeorefException($"La respuesta de la API Georef no trae «{propiedad}».", esTransitorio: false);
            return lista.EnumerateArray();
        }

        private static string? Texto(JsonElement objeto, string propiedad)
            => objeto.ValueKind == JsonValueKind.Object
               && objeto.TryGetProperty(propiedad, out var valor)
               && valor.ValueKind == JsonValueKind.String
                ? valor.GetString()?.Trim()
                : null;
    }
}
