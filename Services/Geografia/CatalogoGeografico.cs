using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;

namespace TheBuryProject.Services.Geografia
{
    public sealed record ProvinciaCatalogo(string Codigo, string Nombre);

    public sealed record LocalidadSugerida(string Nombre, string Provincia, string? Departamento);

    /// <summary>Cómo se ubica en la lista oficial una localidad ya guardada.</summary>
    public enum ClasificacionLocalidad
    {
        /// <summary>Sin localidad, o con una provincia que no está en la lista: no hay nada que comparar.</summary>
        SinDato,
        /// <summary>No hay localidades descargadas para esa provincia (o para el país): no se opina.</summary>
        SinLista,
        /// <summary>Escrita como en la lista oficial.</summary>
        Oficial,
        /// <summary>Un único nombre oficial que difiere solo en mayúsculas, tildes, signos o abreviaturas.</summary>
        Escritura,
        /// <summary>Es el nombre de un partido o departamento de esa provincia, no de una localidad.</summary>
        Partido,
        /// <summary>El nombre existe, pero en otra provincia.</summary>
        OtraProvincia,
        /// <summary>No aparece en la lista oficial.</summary>
        SinCoincidencia,
        /// <summary>Sin provincia, y la localidad está en una sola provincia del país.</summary>
        CompletarProvincia,
        /// <summary>Sin provincia, y el nombre está en varias provincias: no se puede elegir una.</summary>
        Ambigua
    }

    /// <param name="Localidad">Nombre oficial propuesto (en <see cref="ClasificacionLocalidad.Escritura"/> y <see cref="ClasificacionLocalidad.CompletarProvincia"/>).</param>
    /// <param name="Provincia">Nombre oficial de la provincia guardada o, en <see cref="ClasificacionLocalidad.CompletarProvincia"/>, de la que corresponde.</param>
    /// <param name="Detalle">Partido o provincias donde figura, para explicar la observación.</param>
    public sealed record IdentificacionLocalidad(
        ClasificacionLocalidad Clasificacion, string? Localidad, string? Provincia, string? Detalle);

    /// <summary>
    /// Foto inmutable de la lista oficial (provincias y localidades) con las claves de comparación ya calculadas.
    /// La arma <see cref="CatalogoGeograficoCache"/> por revisión; nunca se modifica después.
    /// </summary>
    public sealed class CatalogoGeografico
    {
        public const int MinimoLetrasBusqueda = 2;
        public const int MaximoResultados = 20;

        private sealed record Entrada(string Nombre, string ProvinciaId, string? Departamento, string Clave, string[] Palabras);

        private readonly Dictionary<string, ProvinciaCatalogo> _provinciaPorCodigo;
        private readonly Dictionary<string, string> _codigoPorClave;
        private readonly Entrada[] _localidades;
        private readonly Dictionary<string, Entrada[]> _porClave;
        private readonly HashSet<(string ProvinciaId, string Clave)> _departamentos;
        private readonly HashSet<string> _provinciasConLista;

        public Guid? Revision { get; }
        public IReadOnlyList<ProvinciaCatalogo> Provincias { get; }
        public int CantidadLocalidades => _localidades.Length;
        public bool TieneLocalidades => _localidades.Length > 0;

        public CatalogoGeografico(Guid? revision, IEnumerable<ProvinciaCatalogo> provincias, IEnumerable<LocalidadOficial> localidades)
        {
            Revision = revision;
            Provincias = provincias
                .OrderBy(p => NombresGeograficos.Comparable(p.Nombre), StringComparer.Ordinal)
                .ToArray();
            _provinciaPorCodigo = Provincias.ToDictionary(p => p.Codigo, StringComparer.Ordinal);

            _codigoPorClave = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var (clave, codigo) in ProvinciasArgentinas.Equivalencias)
                if (_provinciaPorCodigo.ContainsKey(codigo))
                    _codigoPorClave[clave] = codigo;
            foreach (var provincia in Provincias)
            {
                _codigoPorClave[NombresGeograficos.Comparable(provincia.Nombre)] = provincia.Codigo;
                _codigoPorClave[provincia.Codigo] = provincia.Codigo;
            }

            _localidades = localidades
                .Where(l => _provinciaPorCodigo.ContainsKey(l.ProvinciaId))
                .Select(l =>
                {
                    var clave = NombresGeograficos.Comparable(l.Nombre);
                    return new Entrada(l.Nombre, l.ProvinciaId, string.IsNullOrWhiteSpace(l.Departamento) ? null : l.Departamento,
                        clave, clave.Split(' '));
                })
                .Where(e => e.Clave.Length > 0)
                .OrderBy(e => e.Clave, StringComparer.Ordinal)
                .ThenBy(e => e.ProvinciaId, StringComparer.Ordinal)
                .ToArray();
            _porClave = _localidades.GroupBy(e => e.Clave, StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.ToArray(), StringComparer.Ordinal);
            _departamentos = _localidades
                .Where(e => e.Departamento != null)
                .Select(e => (e.ProvinciaId, NombresGeograficos.Comparable(e.Departamento)))
                .ToHashSet();
            _provinciasConLista = _localidades.Select(e => e.ProvinciaId).ToHashSet(StringComparer.Ordinal);
        }

        /// <summary>Solo las provincias sembradas, sin localidades: lo que hay antes de la primera descarga.</summary>
        public static CatalogoGeografico Inicial { get; } = new(
            null,
            ProvinciasArgentinas.Oficiales.Select(p => new ProvinciaCatalogo(p.Codigo, p.Nombre)),
            []);

        /// <summary>Provincia por código, nombre oficial o un nombre equivalente («CABA», «Tierra del Fuego»).</summary>
        public ProvinciaCatalogo? ResolverProvincia(string? texto)
        {
            var clave = NombresGeograficos.Comparable(texto);
            return clave.Length > 0 && _codigoPorClave.TryGetValue(clave, out var codigo) ? _provinciaPorCodigo[codigo] : null;
        }

        /// <summary>
        /// Sugerencias para lo que se va escribiendo. Con provincia, solo las de esa provincia; si ahí no hay ninguna, las del país
        /// (al elegir una, la pantalla cambia la provincia). Orden: nombre igual, empieza igual, una palabra empieza igual,
        /// contiene el texto y, por último, todas las palabras escritas empiezan alguna palabra del nombre.
        /// </summary>
        public IReadOnlyList<LocalidadSugerida> Buscar(string? texto, string? provincia, int cantidad)
        {
            var clave = NombresGeograficos.Comparable(texto);
            if (clave.Replace(" ", string.Empty, StringComparison.Ordinal).Length < MinimoLetrasBusqueda || _localidades.Length == 0)
                return [];
            cantidad = Math.Clamp(cantidad, 1, MaximoResultados);

            var codigo = ResolverProvincia(provincia)?.Codigo;
            var resultados = codigo == null ? [] : Ordenar(clave, codigo, cantidad);
            if (resultados.Count == 0)
                resultados = Ordenar(clave, null, cantidad);

            return resultados
                .Select(e => new LocalidadSugerida(e.Nombre, _provinciaPorCodigo[e.ProvinciaId].Nombre, e.Departamento))
                .ToArray();
        }

        private List<Entrada> Ordenar(string clave, string? provinciaId, int cantidad)
        {
            var palabras = clave.Split(' ');
            var conPuntaje = new List<(int Puntaje, Entrada Entrada)>();
            foreach (var entrada in _localidades)
            {
                if (provinciaId != null && entrada.ProvinciaId != provinciaId)
                    continue;
                var puntaje = Puntaje(entrada, clave, palabras);
                if (puntaje >= 0)
                    conPuntaje.Add((puntaje, entrada));
            }

            return conPuntaje
                .OrderBy(x => x.Puntaje)
                .ThenBy(x => x.Entrada.Clave, StringComparer.Ordinal)
                .ThenBy(x => x.Entrada.ProvinciaId, StringComparer.Ordinal)
                .ThenBy(x => x.Entrada.Departamento, StringComparer.Ordinal)
                .Select(x => x.Entrada)
                .DistinctBy(e => (e.Nombre, e.ProvinciaId, e.Departamento))
                .Take(cantidad)
                .ToList();
        }

        private static int Puntaje(Entrada entrada, string clave, string[] palabras)
        {
            if (entrada.Clave == clave)
                return 0;
            if (entrada.Clave.StartsWith(clave, StringComparison.Ordinal))
                return 1;
            var posicion = entrada.Clave.IndexOf(clave, StringComparison.Ordinal);
            if (posicion > 0 && entrada.Clave[posicion - 1] == ' ')
                return 2;
            if (posicion > 0)
                return 3;
            if (palabras.Length > 1
                && palabras.All(p => entrada.Palabras.Any(w => w.StartsWith(p, StringComparison.Ordinal))))
                return 4;
            return -1;
        }

        /// <summary>Ubica en la lista oficial una localidad y una provincia ya guardadas.</summary>
        public IdentificacionLocalidad Identificar(string? localidad, string? provincia)
        {
            var provinciaGuardada = string.IsNullOrWhiteSpace(provincia) ? null : provincia.Trim();
            var provinciaOficial = ResolverProvincia(provinciaGuardada);
            var clave = NombresGeograficos.Comparable(localidad);

            if (clave.Length == 0 || (provinciaGuardada != null && provinciaOficial == null))
                return new(ClasificacionLocalidad.SinDato, null, provinciaOficial?.Nombre, null);

            if ((provinciaOficial != null && !_provinciasConLista.Contains(provinciaOficial.Codigo))
                || (provinciaOficial == null && _localidades.Length == 0))
                return new(ClasificacionLocalidad.SinLista, null, provinciaOficial?.Nombre, null);

            var candidatas = _porClave.GetValueOrDefault(clave) ?? [];
            var escrita = localidad!.Trim();

            if (provinciaOficial == null)
            {
                var provincias = candidatas.Select(e => e.ProvinciaId).Distinct().ToArray();
                if (provincias.Length == 0)
                    return new(ClasificacionLocalidad.SinCoincidencia, null, null, null);
                var nombres = candidatas.Select(e => e.Nombre).Distinct(StringComparer.Ordinal).ToArray();
                if (provincias.Length > 1 || nombres.Length > 1)
                    return new(ClasificacionLocalidad.Ambigua, null, null, NombresDeProvincias(provincias));
                return new(ClasificacionLocalidad.CompletarProvincia, nombres[0], _provinciaPorCodigo[provincias[0]].Nombre, null);
            }

            var enLaProvincia = candidatas.Where(e => e.ProvinciaId == provinciaOficial.Codigo).ToArray();
            if (enLaProvincia.Length > 0)
            {
                if (enLaProvincia.Any(e => e.Nombre == escrita))
                    return new(ClasificacionLocalidad.Oficial, escrita, provinciaOficial.Nombre, null);
                var nombres = enLaProvincia.Select(e => e.Nombre).Distinct(StringComparer.Ordinal).ToArray();
                return nombres.Length == 1
                    ? new(ClasificacionLocalidad.Escritura, nombres[0], provinciaOficial.Nombre, null)
                    : new(ClasificacionLocalidad.Ambigua, null, provinciaOficial.Nombre, null);
            }

            if (_departamentos.Contains((provinciaOficial.Codigo, clave)))
                return new(ClasificacionLocalidad.Partido, null, provinciaOficial.Nombre, escrita);

            if (candidatas.Length > 0)
                return new(ClasificacionLocalidad.OtraProvincia, null, provinciaOficial.Nombre,
                    NombresDeProvincias(candidatas.Select(e => e.ProvinciaId).Distinct()));

            return new(ClasificacionLocalidad.SinCoincidencia, null, provinciaOficial.Nombre, null);
        }

        private string NombresDeProvincias(IEnumerable<string> codigos)
            => string.Join(", ", codigos.Select(c => _provinciaPorCodigo[c].Nombre).Order(StringComparer.Ordinal));
    }

    /// <summary>
    /// Foto del catálogo por revisión. Es estática porque la usan también Calidad de datos, que corre sin inyección de
    /// dependencias. Guarda dos revisiones como máximo: la vigente y, durante el cambio, la anterior.
    /// </summary>
    public static class CatalogoGeograficoCache
    {
        private const int MaximoRevisiones = 2;
        private static readonly object Candado = new();
        private static readonly List<CatalogoGeografico> Fotos = [];

        public static async Task<CatalogoGeografico> ObtenerAsync(AppDbContext context, CancellationToken cancellationToken = default)
        {
            var revision = await LeerRevisionAsync(context, cancellationToken);
            if (revision == null)
                return CatalogoGeografico.Inicial;

            lock (Candado)
            {
                var guardada = Fotos.Find(f => f.Revision == revision);
                if (guardada != null)
                    return guardada;
            }

            var provincias = await context.ProvinciasOficiales.AsNoTracking()
                .Select(p => new ProvinciaCatalogo(p.Id, p.Nombre))
                .ToListAsync(cancellationToken);
            var localidades = await context.LocalidadesOficiales.AsNoTracking().ToListAsync(cancellationToken);
            var foto = new CatalogoGeografico(revision, provincias, localidades);

            // Si entre las dos lecturas terminó una descarga, la foto puede mezclar versiones: se usa y no se guarda.
            if (await LeerRevisionAsync(context, cancellationToken) != revision)
                return foto;

            lock (Candado)
            {
                if (Fotos.Find(f => f.Revision == revision) is { } otra)
                    return otra;
                Fotos.Add(foto);
                if (Fotos.Count > MaximoRevisiones)
                    Fotos.RemoveAt(0);
            }
            return foto;
        }

        private static Task<Guid?> LeerRevisionAsync(AppDbContext context, CancellationToken cancellationToken)
            => context.CatalogoGeograficoEstado.AsNoTracking()
                .Where(e => e.Id == CatalogoGeograficoEstado.IdUnico)
                .Select(e => e.Revision)
                .FirstOrDefaultAsync(cancellationToken);
    }
}
