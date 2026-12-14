using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TheBuryProject.Tests.Esquema;

internal enum EstadoDiferencia { Conocida, Nueva, Resuelta }

/// <summary>Una diferencia exacta: qué objeto, qué propiedad, qué se esperaba y qué hay. El valor forma parte de la identidad.</summary>
internal sealed record Diferencia(string Clase, string Objeto, string Propiedad, string Esperado, string Fisico)
{
    [JsonIgnore] public string Lugar => $"{Clase}|{Objeto}|{Propiedad}".ToLowerInvariant();
}

internal sealed record GrupoConocido(string Severidad, string Motivo, List<Diferencia> Diferencias);

internal sealed record LineaBase(string UltimaMigracion, List<GrupoConocido> Grupos)
{
    public static readonly LineaBase Vacia = new("", []);
    public static readonly JsonSerializerOptions Formato = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static LineaBase Leer(string ruta) => JsonSerializer.Deserialize<LineaBase>(File.ReadAllText(ruta), Formato)
        ?? throw new InvalidOperationException("La línea base está vacía.");
}

internal sealed record Hallazgo(Diferencia Diferencia, EstadoDiferencia Estado, string Severidad, string Motivo);

internal sealed record ResultadoComparacion(string Origen, IReadOnlyList<Hallazgo> Hallazgos, string? Aviso = null)
{
    public IReadOnlyList<Diferencia> De(EstadoDiferencia estado) => Hallazgos.Where(h => h.Estado == estado).Select(h => h.Diferencia).ToList();
    public IReadOnlyList<Diferencia> Nuevas => De(EstadoDiferencia.Nueva);
    public IReadOnlyList<Diferencia> Conocidas => De(EstadoDiferencia.Conocida);
    public IReadOnlyList<Diferencia> Resueltas => De(EstadoDiferencia.Resuelta);

    public string Informe()
    {
        var t = new StringBuilder();
        t.AppendLine($"Esquema de {Origen}: {Nuevas.Count} nuevas, {Resueltas.Count} resueltas, {Conocidas.Count} conocidas.");
        if (Aviso != null) t.AppendLine(Aviso);
        var pendientes = Nuevas.Count(d => d is { Clase: "MIGRACION", Fisico: ComparadorEsquema.NoAplicada });
        if (pendientes > 0)
            t.AppendLine($"ATENCIÓN: migraciones sin aplicar: {pendientes}. Lo que ellas crean o cambian también figura abajo como NUEVA: no es una divergencia aparte.");
        foreach (var estado in new[] { EstadoDiferencia.Nueva, EstadoDiferencia.Resuelta, EstadoDiferencia.Conocida })
            foreach (var grupo in Hallazgos.Where(h => h.Estado == estado).GroupBy(h => (h.Severidad, h.Motivo)))
            {
                t.AppendLine().AppendLine($"{estado.ToString().ToUpperInvariant()} · {grupo.Key.Severidad} · {grupo.Key.Motivo} ({grupo.Count()})");
                foreach (var d in grupo.Select(h => h.Diferencia))
                    t.AppendLine($"  {d.Clase} {d.Objeto} · {d.Propiedad}: esperado {d.Esperado} | en la base {d.Fisico}");
            }
        if (Nuevas.Count > 0)
            t.AppendLine().AppendLine("Las NUEVAS en el formato de la línea base:")
                .AppendJoin('\n', Nuevas.Select(d => JsonSerializer.Serialize(d, LineaBase.Formato))).AppendLine();
        return t.ToString();
    }
}

internal static class ComparadorEsquema
{
    public const string Existe = "existe";
    public const string NoExiste = "no existe";
    public const string NoAplicada = "no aplicada";

    /// <summary>Compara lo esperado (el modelo, u otra base de referencia) con lo que hay, y lo clasifica contra la línea base.</summary>
    public static ResultadoComparacion Comparar(EsquemaComparable esperado, EsquemaComparable fisico, LineaBase lineaBase)
    {
        var diferencias = CompararHistorial(esperado, fisico).Concat(CompararObjetos(esperado.Objetos, fisico.Objetos)).ToList();

        var conocidas = lineaBase.Grupos.SelectMany(g => g.Diferencias.Select(d => (Grupo: g, Diferencia: d))).ToDictionary(x => x.Diferencia.Lugar);
        var hallazgos = new List<Hallazgo>();
        foreach (var d in diferencias)
        {
            if (!conocidas.Remove(d.Lugar, out var c))
                hallazgos.Add(new(d, EstadoDiferencia.Nueva, Severidad(d), "no está en la línea base"));
            else if (c.Diferencia == d)
                hallazgos.Add(new(d, EstadoDiferencia.Conocida, c.Grupo.Severidad, c.Grupo.Motivo));
            else
                hallazgos.Add(new(d, EstadoDiferencia.Nueva, Severidad(d),
                    $"era conocida con otro valor (esperado {c.Diferencia.Esperado} | en la base {c.Diferencia.Fisico})"));
        }
        // Si falta la tabla o la columna entera, lo que se sabía de ella no está resuelto: ya se informó que falta.
        var faltantes = diferencias.Where(d => d is { Propiedad: "objeto", Fisico: NoExiste }).Select(d => d.Objeto).ToHashSet(StringComparer.OrdinalIgnoreCase);
        bool Falta(string objeto) => faltantes.Contains(objeto) || objeto.Contains('.') && faltantes.Contains(objeto[..objeto.LastIndexOf('.')]);
        // Las demás que quedan en la línea base ya no aparecen: si nadie la actualiza, taparían una regresión futura.
        hallazgos.AddRange(conocidas.Values.Where(c => !Falta(c.Diferencia.Objeto)).Select(c => new Hallazgo(c.Diferencia, EstadoDiferencia.Resuelta, c.Grupo.Severidad, "ya no aparece: quitarla de la línea base")));
        var ultima = esperado.Migraciones.Count > 0 ? esperado.Migraciones[^1] : "";
        return new(fisico.Origen, hallazgos, lineaBase.UltimaMigracion.Length == 0 || lineaBase.UltimaMigracion == ultima
            ? null : $"La línea base se tomó con {lineaBase.UltimaMigracion} y el código va por {ultima}: si hay novedades, puede faltar actualizarla.");
    }

    private static string Severidad(Diferencia d) => d.Clase switch
    {
        "MIGRACION" or "TABLA" or "PK" or "UNIQUE" or "CHECK" or "FK" or "OBJETO" => "integridad",
        "COLUMNA" when d.Propiedad is "objeto" or "tipo" or "nulabilidad" or "identidad" or "cálculo" => "integridad",
        "INDICE" when d.Propiedad == "único" || (d.Esperado + d.Fisico).Contains("único: sí") => "integridad",
        "INDICE" when d.Propiedad is "objeto" or "INCLUDE" or "clase" => "rendimiento",
        _ => "a clasificar",
    };

    private static IEnumerable<Diferencia> CompararHistorial(EsquemaComparable esperado, EsquemaComparable fisico)
    {
        if (!fisico.TieneHistorial)
        {
            yield return new("MIGRACION", "__EFMigrationsHistory", "tabla", Existe, NoExiste);
            yield break;
        }
        var ultima = fisico.Migraciones.Intersect(esperado.Migraciones, StringComparer.OrdinalIgnoreCase).Max(StringComparer.OrdinalIgnoreCase);
        foreach (var m in esperado.Migraciones.Except(fisico.Migraciones, StringComparer.OrdinalIgnoreCase))
            // El orden: una que falta ANTES de la última aplicada es un hueco, no una actualización sin terminar.
            yield return new("MIGRACION", m, string.Compare(m, ultima, StringComparison.OrdinalIgnoreCase) < 0 ? "hueco en el historial" : "pendiente", "aplicada", NoAplicada);
        foreach (var m in fisico.Migraciones.Except(esperado.Migraciones, StringComparer.OrdinalIgnoreCase))
            yield return new("MIGRACION", m, "desconocida para este código", "no figura", "aplicada");
    }

    private static IEnumerable<Diferencia> CompararObjetos(IReadOnlyList<ObjetoEsquema> esperados, IReadOnlyList<ObjetoEsquema> fisicos)
    {
        static string Clave(ObjetoEsquema o) => $"{o.Clase}|{o.Ruta}".ToLowerInvariant();
        var tablasEsperadas = esperados.Where(o => o.Clase == "TABLA").Select(o => o.Tabla).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var tablasFisicas = fisicos.Where(o => o.Clase == "TABLA").Select(o => o.Tabla).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var porNombre = fisicos.ToDictionary(Clave);
        var faltan = new List<ObjetoEsquema>();
        foreach (var e in esperados)
        {
            if (!porNombre.Remove(Clave(e), out var f)) { faltan.Add(e); continue; }
            foreach (var d in Propiedades(e, f)) yield return d;
        }
        var sobran = porNombre.Values.ToList();

        // Mismo objeto con otro nombre: una sola diferencia en lugar de «falta uno y sobra otro». Los nombres que inventa SQL Server no cuentan.
        foreach (var e in faltan.Where(o => o.Clase is not ("TABLA" or "COLUMNA" or "OBJETO")).ToList())
        {
            var par = sobran.FirstOrDefault(f => f.Clase == e.Clase && f.Tabla.Equals(e.Tabla, StringComparison.OrdinalIgnoreCase)
                && !Propiedades(e, f).Any());
            if (par == null) continue;
            faltan.Remove(e);
            sobran.Remove(par);
            if (!par.NombreAutomatico && !e.NombreAutomatico) yield return new(e.Clase, e.Ruta, "nombre", e.Nombre, par.Nombre);
        }

        // De una tabla que falta o sobra se informa la tabla, no cada una de sus columnas.
        foreach (var e in faltan.Where(o => o.Clase is "TABLA" or "OBJETO" || tablasFisicas.Contains(o.Tabla)))
            yield return new(e.Clase, e.Ruta, "objeto", Describir(e), NoExiste);
        foreach (var f in sobran.Where(o => o.Clase is "TABLA" or "OBJETO" || tablasEsperadas.Contains(o.Tabla)))
            yield return new(f.Clase, f.Ruta, "objeto", NoExiste, Describir(f));
    }

    /// <summary>Los nombres no distinguen mayúsculas; dentro de una expresión los nombres ya están en minúsculas y los textos literales sí distinguen.</summary>
    private static StringComparison Comparacion(string propiedad) =>
        propiedad is "expresión" or "filtro" or "DEFAULT" or "cálculo" ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;

    private static string Describir(ObjetoEsquema o) => o.Huella.Length == 0 ? Existe : o.Huella;

    private static IEnumerable<Diferencia> Propiedades(ObjetoEsquema e, ObjetoEsquema f)
    {
        // Una columna que pasó a ser calculada (o dejó de serlo) no tiene las mismas propiedades: se informa solo eso.
        var claves = e.Propiedades.Count == f.Propiedades.Count ? e.Propiedades.Keys.AsEnumerable() : ["cálculo"];
        foreach (var clave in claves)
            if (!e.Propiedades[clave].Equals(f.Propiedades[clave], Comparacion(clave)))
                yield return new(e.Clase, e.Ruta, clave, e.Propiedades[clave], f.Propiedades[clave]);
    }
}
