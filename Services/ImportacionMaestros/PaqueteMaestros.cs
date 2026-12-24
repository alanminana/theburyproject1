using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using TheBuryProject.Helpers;

namespace TheBuryProject.Services.ImportacionMaestros
{
    /// <summary>Una fila de un CSV del paquete, por nombre de columna. Vacío = sin dato.</summary>
    public sealed class FilaPaquete
    {
        private readonly Dictionary<string, string> _valores;

        public FilaPaquete(int numero, Dictionary<string, string> valores)
        {
            Numero = numero;
            _valores = valores;
        }

        /// <summary>Número de fila en el archivo, contando el encabezado como 1.</summary>
        public int Numero { get; }

        public string? this[string columna] =>
            _valores.TryGetValue(columna, out var v) && v.Length > 0 ? v : null;

        public string Requerido(string columna) =>
            this[columna] ?? throw new FormatException($"Fila {Numero}: falta el valor de «{columna}».");

        public bool Si(string columna) => string.Equals(this[columna], "SI", StringComparison.Ordinal);

        public string ClaveOrigen => Requerido("clave_origen");

        /// <summary>Columnas origen_* (valores originales), sin el prefijo.</summary>
        public SortedDictionary<string, string?> Origen() =>
            new(_valores.Where(kv => kv.Key.StartsWith("origen_", StringComparison.Ordinal))
                .ToDictionary(kv => kv.Key["origen_".Length..], kv => kv.Value.Length > 0 ? (string?)kv.Value : null), StringComparer.Ordinal);

        /// <summary>Columnas normalizadas (sin trazabilidad ni origen_*), tal como se importan.</summary>
        public SortedDictionary<string, string?> Normalizadas() =>
            new(_valores.Where(kv => !kv.Key.StartsWith("origen_", StringComparison.Ordinal)
                    && kv.Key is not ("clave_origen" or "hash_origen" or "hash_normalizado"))
                .ToDictionary(kv => kv.Key, kv => kv.Value.Length > 0 ? (string?)kv.Value : null), StringComparer.Ordinal);
    }

    public sealed record InconsistenciaEsperada(string Entidad, string ClaveOrigen, string Regla, string Campo);

    /// <summary>
    /// Paquete de importación de maestros (contrato <c>esquemas/paquete-1.0.0.json</c>). Abrirlo verifica el formato, la
    /// versión y el sha256 de cada archivo contra <c>checksums.sha256</c>: un paquete alterado no se importa.
    /// </summary>
    public sealed class PaqueteMaestros
    {
        public const string Formato = "paquete-importacion-maestros";
        public const string VersionSoportada = "1.0.0";

        public static readonly IReadOnlyList<string> Archivos = new[]
        {
            "categorias", "subcategorias", "marcas", "proveedores", "productos", "productos_caracteristicas", "clientes"
        };

        public string Directorio { get; private init; } = string.Empty;
        public string Version { get; private init; } = string.Empty;
        public string SistemaOrigen { get; private init; } = string.Empty;
        public string HashFuncional { get; private init; } = string.Empty;
        /// <summary>sha256 del manifest.json: lo que se confirma con <c>--confirmar</c>.</summary>
        public string HashManifiesto { get; private init; } = string.Empty;
        public string FechaCorte { get; private init; } = string.Empty;
        public IReadOnlyDictionary<string, IReadOnlyList<FilaPaquete>> Normalizados { get; private init; } =
            new Dictionary<string, IReadOnlyList<FilaPaquete>>();
        public IReadOnlyList<InconsistenciaEsperada> Esperadas { get; private init; } = Array.Empty<InconsistenciaEsperada>();

        public static async Task<PaqueteMaestros> AbrirAsync(string directorio, CancellationToken ct = default)
        {
            var raiz = Path.GetFullPath(directorio);
            if (!Directory.Exists(raiz))
                throw new InvalidOperationException("No existe la carpeta del paquete.");

            var manifiestoRuta = Path.Combine(raiz, "manifest.json");
            if (!File.Exists(manifiestoRuta))
                throw new InvalidOperationException("El paquete no tiene manifest.json.");
            var manifiestoBytes = await File.ReadAllBytesAsync(manifiestoRuta, ct);
            using var manifiesto = JsonDocument.Parse(manifiestoBytes);
            var m = manifiesto.RootElement;

            var formato = Texto(m, "formato");
            var version = Texto(m, "version_esquema");
            if (formato != Formato)
                throw new InvalidOperationException($"El paquete no es un paquete de importación de maestros (formato «{formato}»).");
            if (version != VersionSoportada)
                throw new InvalidOperationException($"Versión de esquema {version} no soportada: este ERP lee la {VersionSoportada}.");

            var verificados = await VerificarChecksumsAsync(raiz, ct);
            // checksums.sha256 se puede regenerar con sha256sum después de editar un CSV; el manifiesto (lo que se confirma
            // con --confirmar) fija el contenido con hash_funcional, así que se recalcula y tiene que coincidir.
            var hashFuncional = Texto(m, "hash_funcional");
            if (hashFuncional.Length == 0 || !string.Equals(HashFuncionalDe(verificados), hashFuncional, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Los archivos no coinciden con el hash_funcional del manifiesto: el paquete fue alterado.");

            var normalizados = new Dictionary<string, IReadOnlyList<FilaPaquete>>(StringComparer.Ordinal);
            foreach (var archivo in Archivos)
                normalizados[archivo] = await LeerCsvAsync(Path.Combine(raiz, "normalizados", archivo + ".csv"), ct);
            VerificarClaves(normalizados);

            var esperadas = (await LeerCsvAsync(Path.Combine(raiz, "inconsistencias", "esperadas.csv"), ct))
                .Select(f => new InconsistenciaEsperada(f.Requerido("entidad"), f.ClaveOrigen, f.Requerido("regla"), f.Requerido("campo")))
                .ToList();

            return new PaqueteMaestros
            {
                Directorio = raiz,
                Version = version,
                SistemaOrigen = m.TryGetProperty("origen", out var origen) ? Texto(origen, "sistema") : string.Empty,
                HashFuncional = hashFuncional,
                HashManifiesto = Convert.ToHexStringLower(SHA256.HashData(manifiestoBytes)),
                FechaCorte = Texto(m, "fecha_corte"),
                Normalizados = normalizados,
                Esperadas = esperadas,
            };
        }

        private static string Texto(JsonElement e, string propiedad) =>
            e.TryGetProperty(propiedad, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? string.Empty : string.Empty;

        /// <summary>
        /// Definición del contrato: sha256 de las líneas «ruta&lt;TAB&gt;sha256\n» (orden ordinal) de todos los archivos salvo
        /// manifest.json, checksums.sha256 y README.md.
        /// </summary>
        private static string HashFuncionalDe(IEnumerable<(string Ruta, string Sha)> archivos)
        {
            var lineas = archivos
                .Where(a => a.Ruta is not ("manifest.json" or "checksums.sha256" or "README.md"))
                .OrderBy(a => a.Ruta, StringComparer.Ordinal)
                .Select(a => $"{a.Ruta}\t{a.Sha.ToLowerInvariant()}\n");
            return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(string.Concat(lineas))));
        }

        /// <summary>
        /// La clave de origen identifica el registro: repetida en un archivo, la segunda fila se tomaría por ya importada (o
        /// trabaría el lote por el índice único). También los largos de las columnas de trazabilidad y que una marca sembrada
        /// se vincule a una sola clave.
        /// </summary>
        private static void VerificarClaves(Dictionary<string, IReadOnlyList<FilaPaquete>> normalizados)
        {
            foreach (var (archivo, filas) in normalizados.Where(n => n.Key != "productos_caracteristicas"))
            {
                var vistas = new Dictionary<string, int>(StringComparer.Ordinal);
                foreach (var fila in filas)
                {
                    var clave = fila.ClaveOrigen;
                    if (clave.Length > 100)
                        throw new InvalidOperationException($"{archivo}.csv, fila {fila.Numero}: la clave de origen pasa de 100 caracteres.");
                    if (fila["codigo_erp"] is { Length: > 50 })
                        throw new InvalidOperationException($"{archivo}.csv, fila {fila.Numero}: el código pasa de 50 caracteres.");
                    if (!vistas.TryAdd(clave, fila.Numero))
                        throw new InvalidOperationException(
                            $"{archivo}.csv: la clave de origen {clave} está en las filas {vistas[clave]} y {fila.Numero}.");
                }
            }
            var sembradas = normalizados["marcas"].Where(f => f.Si("reutiliza_sembrada")).GroupBy(f => f.Requerido("codigo_erp"))
                .FirstOrDefault(g => g.Count() > 1);
            if (sembradas != null)
                throw new InvalidOperationException($"marcas.csv: la marca sembrada {sembradas.Key} se reutiliza en más de una fila.");
        }

        /// <summary>Cada línea «sha256  ruta» debe coincidir; las rutas no pueden salir del paquete. Devuelve lo verificado.</summary>
        private static async Task<List<(string Ruta, string Sha)>> VerificarChecksumsAsync(string raiz, CancellationToken ct)
        {
            var verificados = new List<(string Ruta, string Sha)>();
            var ruta = Path.Combine(raiz, "checksums.sha256");
            if (!File.Exists(ruta))
                throw new InvalidOperationException("El paquete no tiene checksums.sha256.");

            var requeridos = Archivos.Select(a => $"normalizados/{a}.csv").Append("inconsistencias/esperadas.csv").Append("manifest.json")
                .ToHashSet(StringComparer.Ordinal);
            foreach (var linea in await File.ReadAllLinesAsync(ruta, ct))
            {
                if (string.IsNullOrWhiteSpace(linea))
                    continue;
                var partes = linea.Split("  ", 2);
                if (partes.Length != 2 || partes[0].Length != 64)
                    throw new InvalidOperationException("checksums.sha256 tiene una línea con formato inválido.");
                var relativa = partes[1].Trim();
                var completa = Path.GetFullPath(Path.Combine(raiz, relativa));
                if (!completa.StartsWith(raiz + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("checksums.sha256 nombra un archivo fuera del paquete.");
                if (!File.Exists(completa))
                    throw new InvalidOperationException($"Falta el archivo {relativa} del paquete.");
                await using var flujo = File.OpenRead(completa);
                var hash = Convert.ToHexStringLower(await SHA256.HashDataAsync(flujo, ct));
                if (!string.Equals(hash, partes[0], StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException($"El archivo {relativa} no coincide con su checksum: el paquete fue alterado.");
                requeridos.Remove(relativa.Replace('\\', '/'));
                verificados.Add((relativa.Replace('\\', '/'), hash));
            }
            if (requeridos.Count > 0)
                throw new InvalidOperationException($"checksums.sha256 no cubre: {string.Join(", ", requeridos.Order())}.");
            return verificados;
        }

        private static async Task<IReadOnlyList<FilaPaquete>> LeerCsvAsync(string ruta, CancellationToken ct)
        {
            if (!File.Exists(ruta))
                throw new InvalidOperationException($"Falta el archivo {Path.GetFileName(ruta)} del paquete.");
            using var lector = new StreamReader(ruta, new UTF8Encoding(false), detectEncodingFromByteOrderMarks: true);
            var texto = await lector.ReadToEndAsync(ct);
            var registros = CsvErp.Leer(new StringReader(texto)).ToList();
            if (registros.Count == 0)
                throw new InvalidOperationException($"{Path.GetFileName(ruta)} está vacío.");
            var encabezado = registros[0];
            var filas = new List<FilaPaquete>(registros.Count - 1);
            for (var i = 1; i < registros.Count; i++)
            {
                var r = registros[i];
                if (r.Length == 1 && r[0].Length == 0)
                    continue;
                if (r.Length != encabezado.Length)
                    throw new InvalidOperationException(
                        $"{Path.GetFileName(ruta)}, fila {i + 1}: tiene {r.Length} columnas y el encabezado {encabezado.Length}.");
                var valores = new Dictionary<string, string>(encabezado.Length, StringComparer.Ordinal);
                for (var j = 0; j < encabezado.Length; j++)
                    valores[encabezado[j]] = r[j];
                filas.Add(new FilaPaquete(i + 1, valores));
            }
            return filas;
        }
    }
}
