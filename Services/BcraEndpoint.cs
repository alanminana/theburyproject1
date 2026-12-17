namespace TheBuryProject.Services
{
    /// <summary>
    /// Dirección de la Central de Deudores del BCRA que consulta <see cref="SituacionCrediticiaBcraService"/>.
    /// Sin configuración es siempre la API real. La única alternativa admitida es el simulador de las regresiones
    /// (scripts/qa/bcra-sim, servicio <c>bcra-sim</c> del overlay de QA): <c>E2E:BcraBaseUrl</c> (variable
    /// <c>E2E__BcraBaseUrl</c>) igual a <see cref="SimuladorRegresion"/>. Cualquier otro valor impide el arranque, para
    /// que nadie pueda desviar las consultas (y los CUIL) a otro destino.
    /// </summary>
    public sealed class BcraEndpoint
    {
        public const string ClaveConfiguracion = "E2E:BcraBaseUrl";

        public static readonly Uri ApiReal = new("https://api.bcra.gob.ar/CentralDeDeudores/v1.0/Deudas/");

        /// <summary>Simulador de las regresiones: nombre de servicio que solo existe en la red de la pila de QA.</summary>
        public static readonly Uri SimuladorRegresion = new("http://bcra-sim:8080/CentralDeDeudores/v1.0/Deudas/");

        public static BcraEndpoint Produccion { get; } = new(ApiReal);

        private BcraEndpoint(Uri baseUri) => BaseUri = baseUri;

        public Uri BaseUri { get; }

        public bool EsSimulador => BaseUri == SimuladorRegresion;

        /// <summary>
        /// Devuelve la API real salvo que <c>E2E:BcraBaseUrl</c> nombre exactamente al simulador de las regresiones.
        /// </summary>
        /// <exception cref="InvalidOperationException">La clave tiene cualquier otro valor.</exception>
        public static BcraEndpoint Resolver(IConfiguration configuration)
        {
            var valor = configuration[ClaveConfiguracion];
            if (string.IsNullOrWhiteSpace(valor))
                return Produccion;

            if (string.Equals(valor.Trim(), SimuladorRegresion.OriginalString, StringComparison.Ordinal))
                return new BcraEndpoint(SimuladorRegresion);

            throw new InvalidOperationException(
                $"{ClaveConfiguracion} solo admite el simulador de las regresiones ({SimuladorRegresion.OriginalString}). " +
                "En una instalación real no se define: la aplicación consulta siempre la Central de Deudores del BCRA.");
        }
    }
}
