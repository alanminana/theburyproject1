using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage;

namespace TheBuryProject.Tests.Esquema;

/// <summary>Un objeto de la base (tabla, columna, índice…) con sus propiedades ya normalizadas. Sin propiedades que dependan del orden físico.</summary>
internal sealed record ObjetoEsquema(string Clase, string Tabla, string Nombre, bool NombreAutomatico, SortedDictionary<string, string> Propiedades)
{
    public string Ruta => Nombre.Length == 0 ? Tabla : Tabla.Length == 0 ? Nombre : $"{Tabla}.{Nombre}";
    public string Huella => string.Join("; ", Propiedades.Select(p => $"{p.Key}: {p.Value}"));
}

/// <summary>
/// Foto de un esquema en un formato común, para comparar el modelo de EF con el catálogo físico (o dos catálogos entre sí).
/// </summary>
internal sealed class EsquemaComparable
{
    public const string SinDefault = "(sin DEFAULT)";
    public const string SinFiltro = "(sin filtro)";

    public string Origen { get; private init; } = "";
    public bool TieneHistorial { get; private init; } = true;
    public IReadOnlyList<string> Migraciones { get; private init; } = [];
    public List<ObjetoEsquema> Objetos { get; } = [];

    private void Agregar(string clase, string tabla, string nombre, bool automatico, params (string Clave, string Valor)[] propiedades) =>
        Objetos.Add(new(clase, tabla, nombre, automatico, new(propiedades.ToDictionary(p => p.Clave, p => p.Valor), StringComparer.Ordinal)));

    /// <summary>El mismo esquema con otra lista de objetos o de migraciones: sirve para provocar divergencias en memoria.</summary>
    public EsquemaComparable Copiar(Action<List<ObjetoEsquema>>? cambiar = null, IReadOnlyList<string>? migraciones = null)
    {
        var copia = new EsquemaComparable { Origen = Origen, TieneHistorial = TieneHistorial, Migraciones = migraciones ?? Migraciones };
        copia.Objetos.AddRange(Objetos);
        cambiar?.Invoke(copia.Objetos);
        return copia;
    }

    // ---------------------------------------------------------------- modelo de EF

    /// <summary>Lo que EF crearía hoy en SQL Server. No abre ninguna conexión.</summary>
    public static EsquemaComparable DesdeModelo(DbContext context)
    {
        var modelo = context.GetService<IDesignTimeModel>().Model;
        var tipos = context.GetService<IRelationalTypeMappingSource>();
        var esquema = new EsquemaComparable { Origen = "modelo", Migraciones = context.Database.GetMigrations().ToList() };

        foreach (var tabla in modelo.GetRelationalModel().Tables.Where(t => !t.IsExcludedFromMigrations))
        {
            var nombre = Calificar(tabla.Schema, tabla.Name);
            esquema.Agregar("TABLA", nombre, "", false);

            foreach (var c in tabla.Columns)
            {
                var tipo = Tipo(c.StoreType);
                var valor = SinDefault;
                if (c.DefaultValueSql != null) valor = ExpresionSql.NormalizarDefault(c.DefaultValueSql, tipo);
                else if (c.TryGetDefaultValue(out var literal) && literal is not null and not DBNull)
                    valor = ExpresionSql.NormalizarDefault(
                        (tipos.FindMapping(literal.GetType(), c.StoreType) ?? tipos.GetMapping(literal.GetType())).GenerateSqlLiteral(literal), tipo);
                esquema.AgregarColumna(nombre, c.Name, tipo, c.IsNullable, (c["SqlServer:Identity"] as string)?.Replace(" ", ""),
                    c.Collation, valor, c.ComputedColumnSql, c.IsStored == true);
            }

            foreach (var u in tabla.UniqueConstraints)
            {
                var pk = u == tabla.PrimaryKey;
                esquema.Agregar(pk ? "PK" : "UNIQUE", nombre, u.Name, false,
                    ("columnas", Columnas(u.Columns.Select(c => (c.Name, false)))),
                    ("clase", u["SqlServer:Clustered"] as bool? ?? pk ? "CLUSTERED" : "NONCLUSTERED"),
                    ("estado", "habilitado"), ("IGNORE_DUP_KEY", "no"));
            }

            foreach (var i in tabla.Indexes)
                esquema.Agregar("INDICE", nombre, i.Name, false, PropiedadesIndice(
                    i.Columns.Select((c, n) => (c.Name, i.IsDescending is { } d && (d.Count == 0 || d[n]))),
                    i["SqlServer:Include"] as IEnumerable<string> ?? [], i.IsUnique, i.Filter,
                    i["SqlServer:Clustered"] as bool? == true ? "CLUSTERED" : "NONCLUSTERED", deshabilitado: false, ignoraDuplicados: false));

            foreach (var k in tabla.CheckConstraints)
                esquema.Agregar("CHECK", nombre, k.Name!, false, ("expresión", ExpresionSql.Normalizar(k.Sql)), ("estado", "confiable"));

            foreach (var f in tabla.ForeignKeyConstraints)
                esquema.Agregar("FK", nombre, f.Name, false,
                    ("columnas", Relacion(f.Columns.Zip(f.PrincipalColumns, (a, b) => (a.Name, b.Name)), Calificar(f.PrincipalTable.Schema, f.PrincipalTable.Name))),
                    ("ON DELETE", Accion(f.OnDeleteAction)), ("ON UPDATE", "NO ACTION"), ("estado", "confiable"));

            foreach (var t in tabla.Triggers)
                esquema.Agregar("OBJETO", "", $"{nombre}.{t.ModelName}", false, ("clase", "SQL_TRIGGER"), ("estado", "habilitado"));
        }
        return esquema;
    }

    /// <summary>Restrict, ClientSetNull y NoAction son distintos para EF, pero en SQL Server los tres crean NO ACTION.</summary>
    private static string Accion(ReferentialAction accion) => accion switch
    {
        ReferentialAction.Cascade => "CASCADE",
        ReferentialAction.SetNull => "SET NULL",
        ReferentialAction.SetDefault => "SET DEFAULT",
        _ => "NO ACTION",
    };

    // ---------------------------------------------------------------- catálogo exportado

    /// <summary>Lee lo que devuelve <c>scripts/qa/esquema/exportar-esquema.sql</c>: un objeto JSON por fila.</summary>
    public static EsquemaComparable DesdeCatalogo(IEnumerable<string> filas, string origen)
    {
        var documentos = new List<JsonElement>();
        foreach (var fila in filas.Select(f => f.Trim().TrimStart('\uFEFF')).Where(f => f.StartsWith('{')))
        {
            try { documentos.Add(JsonDocument.Parse(fila).RootElement); }
            catch (JsonException e) { throw new EsquemaNoVerificableException($"Hay una fila cortada o ilegible en {origen}: {e.Message}"); }
        }

        var cabecera = documentos.Where(d => Texto(d, "tipo") == "base").ToList();
        if (cabecera.Count != 1 || cabecera[0].GetProperty("formato").GetInt32() != 1)
            throw new EsquemaNoVerificableException($"{origen} no es una exportación de exportar-esquema.sql (falta la fila «base» o hay más de una).");
        // Sin VIEW DEFINITION el catálogo devuelve menos filas y expresiones nulas SIN error: se leería como una base rota.
        if (!Si(cabecera[0], "verDefiniciones"))
            throw new EsquemaNoVerificableException("El usuario que exportó no tiene VIEW DEFINITION: el catálogo llega incompleto y no se puede comparar.");
        var tablas = documentos.Where(d => Texto(d, "tipo") == "tabla").ToList();
        if (tablas.Count != cabecera[0].GetProperty("tablas").GetInt32())
            throw new EsquemaNoVerificableException($"Exportación incompleta: {tablas.Count} tablas de {cabecera[0].GetProperty("tablas")}.");
        var historial = documentos.SingleOrDefault(d => Texto(d, "tipo") == "historial");
        if (historial.ValueKind != JsonValueKind.Object)
            throw new EsquemaNoVerificableException("Exportación incompleta: falta la fila del historial de migraciones.");

        var deLaBase = Texto(cabecera[0], "intercalacion");
        var esquema = new EsquemaComparable
        {
            Origen = origen,
            TieneHistorial = Si(historial, "existe"),
            Migraciones = Lista(historial, "migraciones").Select(m => Texto(m, "id")).ToList(),
        };

        foreach (var t in tablas)
        {
            var nombre = Calificar(Texto(t, "esquema"), Texto(t, "nombre"));
            if (nombre == "__EFMigrationsHistory" || Si(t, "deHerramienta")) continue;
            esquema.Agregar("TABLA", nombre, "", false);

            foreach (var c in Lista(t, "columnas"))
            {
                var tipo = Tipo(Texto(c, "tipo"), Entero(c, "largo"), Entero(c, "precision"), Entero(c, "escala"));
                var colacion = TextoONulo(c, "intercalacion");
                var calculo = TextoONulo(c, "calculo");
                var valor = TextoONulo(c, "valorPorDefecto");
                esquema.AgregarColumna(nombre, Texto(c, "nombre"), tipo, Si(c, "nulos"),
                    TextoONulo(c, "semilla") is { } semilla ? $"{semilla},{Texto(c, "incremento")}" : null,
                    string.Equals(colacion, deLaBase, StringComparison.OrdinalIgnoreCase) ? null : colacion,
                    valor == null ? SinDefault : ExpresionSql.NormalizarDefault(valor, tipo), calculo, Si(c, "persistida"));
            }

            foreach (var i in Lista(t, "indices"))
            {
                var columnas = Lista(i, "columnas").ToList();
                var claves = columnas.Where(c => !Si(c, "incluida")).Select(c => (Texto(c, "nombre"), Si(c, "descendente")));
                if (Si(i, "esPk") || Si(i, "esUnique"))
                    esquema.Agregar(Si(i, "esPk") ? "PK" : "UNIQUE", nombre, Texto(i, "nombre"), Si(i, "nombreAutomatico"),
                        ("columnas", Columnas(claves)), ("clase", Texto(i, "clase")), ("estado", Si(i, "deshabilitado") ? "deshabilitado" : "habilitado"),
                        ("IGNORE_DUP_KEY", Si(i, "ignoraDuplicados") ? "sí" : "no"));
                else
                    esquema.Agregar("INDICE", nombre, Texto(i, "nombre"), false, PropiedadesIndice(claves,
                        columnas.Where(c => Si(c, "incluida")).Select(c => Texto(c, "nombre")), Si(i, "unico"), TextoONulo(i, "filtro"),
                        Texto(i, "clase"), Si(i, "deshabilitado"), Si(i, "ignoraDuplicados")));
            }

            foreach (var k in Lista(t, "checks"))
                esquema.Agregar("CHECK", nombre, Texto(k, "nombre"), Si(k, "nombreAutomatico"),
                    ("expresión", ExpresionSql.Normalizar(Texto(k, "expresion"))), ("estado", Estado(k)));

            foreach (var f in Lista(t, "foraneas"))
                esquema.Agregar("FK", nombre, Texto(f, "nombre"), Si(f, "nombreAutomatico"),
                    ("columnas", Relacion(Lista(f, "columnas").Select(c => (Texto(c, "origen"), Texto(c, "destino"))),
                        Calificar(Texto(f, "esquemaDestino"), Texto(f, "tablaDestino")))),
                    ("ON DELETE", Texto(f, "alBorrar").Replace('_', ' ')), ("ON UPDATE", Texto(f, "alActualizar").Replace('_', ' ')), ("estado", Estado(f)));
        }

        foreach (var o in documentos.Where(d => Texto(d, "tipo") == "objeto"))
            esquema.Agregar("OBJETO", "", Calificar(Texto(o, "esquema"), Texto(o, "nombre")), false,
                ("clase", Texto(o, "clase")), ("estado", Si(o, "deshabilitado") ? "deshabilitado" : "habilitado"));
        return esquema;
    }

    // ---------------------------------------------------------------- formas comunes

    private void AgregarColumna(string tabla, string nombre, string tipo, bool nulos, string? identidad, string? colacion, string valor, string? calculo, bool persistida)
    {
        // Una columna calculada hereda tipo y nulabilidad de su expresión: solo se compara la expresión.
        if (calculo != null)
            Agregar("COLUMNA", tabla, nombre, false, ("cálculo", ExpresionSql.Normalizar(calculo) + (persistida ? " PERSISTED" : "")));
        else
            Agregar("COLUMNA", tabla, nombre, false, ("tipo", tipo), ("nulabilidad", nulos ? "NULL" : "NOT NULL"),
                ("identidad", identidad ?? "(no)"), ("colación", colacion ?? "(la de la base)"), ("DEFAULT", valor), ("cálculo", "(no)"));
    }

    private static (string, string)[] PropiedadesIndice(IEnumerable<(string, bool)> claves, IEnumerable<string> incluidas, bool unico, string? filtro,
        string clase, bool deshabilitado, bool ignoraDuplicados) =>
    [
        ("columnas", Columnas(claves)),
        ("INCLUDE", Columnas(incluidas.Order(StringComparer.OrdinalIgnoreCase).Select(c => (c, false))) is { Length: > 0 } i ? i : "(no)"),
        ("único", unico ? "sí" : "no"), ("filtro", filtro == null ? SinFiltro : ExpresionSql.Normalizar(filtro)), ("clase", clase),
        ("estado", deshabilitado ? "deshabilitado" : "habilitado"), ("IGNORE_DUP_KEY", ignoraDuplicados ? "sí" : "no"),
    ];

    private static string Columnas(IEnumerable<(string Nombre, bool Descendente)> columnas) =>
        string.Join(", ", columnas.Select(c => c.Nombre + (c.Descendente ? " DESC" : "")));

    /// <summary>Los pares de una FK compuesta se ordenan: SQL Server puede devolverlos en otro orden sin que cambie la relación.</summary>
    private static string Relacion(IEnumerable<(string Origen, string Destino)> pares, string destino)
    {
        var ordenados = pares.OrderBy(p => p.Origen, StringComparer.OrdinalIgnoreCase).ToList();
        return $"{string.Join(", ", ordenados.Select(p => p.Origen))} -> {destino}({string.Join(", ", ordenados.Select(p => p.Destino))})";
    }

    private static string Estado(JsonElement e) => Si(e, "deshabilitada") ? "deshabilitada" : Si(e, "noConfiable") ? "no confiable (WITH NOCHECK)" : "confiable";
    private static string Calificar(string? esquema, string nombre) => string.IsNullOrEmpty(esquema) || esquema == "dbo" ? nombre : $"{esquema}.{nombre}";

    /// <summary>Tipo tal como lo escribe EF («decimal(18,2)», «datetime2») llevado a la misma forma que el catálogo.</summary>
    private static string Tipo(string declarado)
    {
        var partes = declarado.ToLowerInvariant().Split('(', ')');
        var medidas = partes.Length > 1 ? partes[1].Replace(" ", "") : null;
        return partes[0].Trim() switch
        {
            "timestamp" or "rowversion" => "rowversion",
            "numeric" or "decimal" => $"decimal({medidas switch { null => "18,0", var m when m.Contains(',') => m, var m => m + ",0" }})",
            "datetime2" or "time" or "datetimeoffset" => $"{partes[0].Trim()}({medidas ?? "7"})",
            "float" => $"float({medidas ?? "53"})",
            "char" or "nchar" or "varchar" or "nvarchar" or "binary" or "varbinary" => $"{partes[0].Trim()}({medidas ?? "1"})",
            var simple => simple,
        };
    }

    private static string Tipo(string tipo, int largo, int precision, int escala) => tipo.ToLowerInvariant() switch
    {
        "timestamp" => "rowversion",
        "numeric" or "decimal" => $"decimal({precision},{escala})",
        "datetime2" or "time" or "datetimeoffset" => $"{tipo.ToLowerInvariant()}({escala})",
        "float" => $"float({precision})",
        "char" or "varchar" or "binary" or "varbinary" => $"{tipo.ToLowerInvariant()}({(largo < 0 ? "max" : largo.ToString(CultureInfo.InvariantCulture))})",
        // El catálogo mide nchar y nvarchar en bytes.
        "nchar" or "nvarchar" => $"{tipo.ToLowerInvariant()}({(largo < 0 ? "max" : (largo / 2).ToString(CultureInfo.InvariantCulture))})",
        var simple => simple,
    };

    private static string? TextoONulo(JsonElement e, string clave) => e.TryGetProperty(clave, out var v) && v.ValueKind != JsonValueKind.Null ? v.GetString() : null;
    private static string Texto(JsonElement e, string clave) => TextoONulo(e, clave) ?? throw new EsquemaNoVerificableException($"Falta «{clave}» en la exportación.");
    private static bool Si(JsonElement e, string clave) => e.TryGetProperty(clave, out var v) && v.ValueKind == JsonValueKind.True;
    private static int Entero(JsonElement e, string clave) => e.GetProperty(clave).GetInt32();
    private static IEnumerable<JsonElement> Lista(JsonElement e, string clave) => e.TryGetProperty(clave, out var v) && v.ValueKind == JsonValueKind.Array ? v.EnumerateArray() : [];
}

/// <summary>No se pudo leer el catálogo completo. Nunca se informa como «sin diferencias» ni como una lista de objetos faltantes.</summary>
internal sealed class EsquemaNoVerificableException(string mensaje) : Exception(mensaje);
