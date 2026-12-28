using System.Globalization;
using System.Text;

namespace TheBuryProject.Helpers.Ayuda
{
    /// <summary>Tramo de un texto, marcado si coincide con la búsqueda. La vista y el JS lo muestran como texto (nunca como HTML).</summary>
    public sealed record TramoAyuda(string Texto, bool Marca);

    public sealed record ResultadoAyuda(GuiaAyuda Guia, int Puntaje, IReadOnlyList<TramoAyuda> Titulo, IReadOnlyList<TramoAyuda> Resumen);

    /// <summary>
    /// Buscador del centro de ayuda: local, sin servicios externos y con una sola implementación (la usan la página <c>/Ayuda?q=</c> y el panel
    /// «¿Cómo funciona?» por <c>/Ayuda/Buscar</c>). Ignora mayúsculas y tildes, admite el comienzo de una palabra («cobr» encuentra «cobrar»),
    /// exige todas las palabras de la consulta y entiende sinónimos del ERP («dólar» encuentra «USD»).
    /// </summary>
    public static class AyudaBuscador
    {
        public const int LargoMaximoConsulta = 100;

        private static readonly HashSet<string> Vacias =
        [
            "a", "al", "como", "con", "de", "del", "el", "en", "es", "hago", "hacer", "la", "las", "lo", "los", "me", "mi", "para", "por",
            "que", "se", "su", "un", "una", "y", "o", "puedo", "quiero", "cual", "donde", "cuando"
        ];

        // Cada grupo se busca como una sola idea. Formas ya normalizadas (minúsculas, sin tildes).
        private static readonly string[][] Sinonimos =
        [
            ["dolar", "dolares", "usd", "divisa", "us$"],
            ["peso", "pesos", "ars"],
            ["cotizacion", "cotizaciones", "presupuesto", "presupuestos", "cot"],
            ["cobrar", "cobro", "cobranza", "caja", "turno"],
            ["factura", "facturar", "facturacion", "comprobante"],
            ["venta", "ventas", "vender", "vta"],
            ["vuelto", "cambio"],
            ["envio", "entrega", "domicilio", "flete"],
            ["descuento", "descuentos", "rebaja"],
            ["recorrido", "tour", "guia", "tutorial"],
            ["producto", "productos", "articulo", "articulos"],
            ["stock", "existencia", "existencias"]
        ];

        /// <summary>Minúsculas y sin tildes, carácter por carácter: el resultado tiene el mismo largo que el original.</summary>
        public static string Normalizar(string? texto)
        {
            if (string.IsNullOrEmpty(texto))
                return string.Empty;

            var resultado = new StringBuilder(texto.Length);
            foreach (var caracter in texto)
            {
                // Las dos mitades de un carácter fuera del plano básico (un emoji) no se normalizan por separado: Normalize las rechaza.
                if (char.IsSurrogate(caracter))
                {
                    resultado.Append(caracter);
                    continue;
                }

                var descompuesto = caracter.ToString().Normalize(NormalizationForm.FormD);
                var baseChar = descompuesto.FirstOrDefault(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark);
                resultado.Append(char.ToLowerInvariant(baseChar == default ? caracter : baseChar));
            }
            return resultado.ToString();
        }

        /// <summary>Palabras de la consulta, sin las vacías, cada una con sus sinónimos.</summary>
        public static IReadOnlyList<IReadOnlyList<string>> Terminos(string? consulta)
        {
            if (string.IsNullOrWhiteSpace(consulta))
                return [];

            var texto = Normalizar(consulta.Length > LargoMaximoConsulta ? consulta[..LargoMaximoConsulta] : consulta);
            return Palabras(texto)
                .Where(p => p.Length >= 2 && !Vacias.Contains(p))
                .Distinct()
                .Select(p => (IReadOnlyList<string>)(Sinonimos.FirstOrDefault(g => g.Contains(p)) is { } grupo
                    ? grupo.Prepend(p).Distinct().ToList()
                    : [p]))
                .ToList();
        }

        private static IEnumerable<string> Palabras(string normalizado)
        {
            var actual = new StringBuilder();
            foreach (var c in normalizado)
            {
                if (char.IsLetterOrDigit(c) || c == '$')
                {
                    actual.Append(c);
                }
                else if (actual.Length > 0)
                {
                    yield return actual.ToString();
                    actual.Clear();
                }
            }
            if (actual.Length > 0)
                yield return actual.ToString();
        }

        private static bool Contiene(string normalizado, IReadOnlyList<string> formas) =>
            Palabras(normalizado).Any(palabra => formas.Any(f => palabra.StartsWith(f, StringComparison.Ordinal)));

        public static IReadOnlyList<ResultadoAyuda> Buscar(IEnumerable<GuiaAyuda> guias, string? consulta)
        {
            var terminos = Terminos(consulta);
            if (terminos.Count == 0)
                return [];

            var resultados = new List<ResultadoAyuda>();
            foreach (var guia in guias)
            {
                var titulo = Normalizar(guia.Titulo);
                var claves = Normalizar(string.Join(' ', guia.PalabrasClave) + " " + (CatalogoAyuda.Modulo(guia.Modulo)?.Titulo ?? ""));
                var resumen = Normalizar(guia.Resumen);
                var puntaje = 0;
                var todos = true;
                foreach (var formas in terminos)
                {
                    var p = (Contiene(titulo, formas) ? 3 : 0) + (Contiene(claves, formas) ? 2 : 0) + (Contiene(resumen, formas) ? 1 : 0);
                    if (p == 0)
                    {
                        todos = false;
                        break;
                    }
                    puntaje += p;
                }
                if (todos)
                    resultados.Add(new ResultadoAyuda(guia, puntaje, Resaltar(guia.Titulo, terminos), Resaltar(guia.Resumen, terminos)));
            }

            return resultados
                .OrderByDescending(r => r.Puntaje)
                .ThenBy(r => r.Guia.Titulo, StringComparer.CurrentCulture)
                .ToList();
        }

        /// <summary>Parte el texto en tramos y marca el comienzo de palabra que coincide con algún término.</summary>
        public static IReadOnlyList<TramoAyuda> Resaltar(string texto, IReadOnlyList<IReadOnlyList<string>> terminos)
        {
            var normalizado = Normalizar(texto);
            var marcas = new bool[texto.Length];
            var formas = terminos.SelectMany(t => t).Distinct().OrderByDescending(f => f.Length).ToList();

            for (var i = 0; i < normalizado.Length; i++)
            {
                var inicioDePalabra = (char.IsLetterOrDigit(normalizado[i]) || normalizado[i] == '$')
                    && (i == 0 || !(char.IsLetterOrDigit(normalizado[i - 1]) || normalizado[i - 1] == '$'));
                if (!inicioDePalabra)
                    continue;
                var forma = formas.FirstOrDefault(f => string.CompareOrdinal(normalizado, i, f, 0, f.Length) == 0);
                if (forma is null)
                    continue;
                for (var j = i; j < i + forma.Length; j++)
                    marcas[j] = true;
            }

            var tramos = new List<TramoAyuda>();
            var desde = 0;
            for (var i = 1; i <= texto.Length; i++)
            {
                if (i == texto.Length || marcas[i] != marcas[desde])
                {
                    tramos.Add(new TramoAyuda(texto[desde..i], marcas[desde]));
                    desde = i;
                }
            }
            return tramos;
        }
    }
}
