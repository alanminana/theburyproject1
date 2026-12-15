using System.Globalization;
using System.Text;

namespace TheBuryProject.Tests.Esquema;

/// <summary>
/// Lleva una expresión de T-SQL (CHECK, filtro de índice, DEFAULT, columna computada) a una forma única. SQL Server reescribe lo que recibe:
/// <c>[X] IN (0, 1)</c> queda como <c>([X]=(1) OR [X]=(0))</c>, <c>BETWEEN</c> como dos comparaciones y <c>CAST</c> como <c>CONVERT</c>.
/// Se interpreta la expresión en lugar de borrarle paréntesis: <c>A AND (B OR C)</c> y <c>A AND B OR C</c> NO son iguales.
/// Lo que no se sabe interpretar se compara como texto y queda marcado, nunca se da por igual en silencio.
/// </summary>
internal static class ExpresionSql
{
    public const string SinInterpretar = "sin interpretar: ";

    public static string Normalizar(string expresion)
    {
        try
        {
            return new Lector(expresion).Leer();
        }
        catch (FormatException)
        {
            return SinInterpretar + string.Join(' ', expresion.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        }
    }

    /// <summary>
    /// Un DEFAULT que es solo un literal se compara por valor según el tipo de la columna: <c>CAST(1 AS bit)</c>, <c>((1))</c> y <c>1</c> guardan
    /// lo mismo en un <c>bit</c>, y <c>0</c> y <c>0.0</c> en un <c>decimal</c>. No tener DEFAULT es otra cosa y se trata aparte.
    /// </summary>
    public static string NormalizarDefault(string expresion, string tipoColumna)
    {
        var normal = Normalizar(expresion);
        var tipo = tipoColumna.Split('(')[0];
        if (tipo == "bit" && normal.StartsWith("convert([bit],", StringComparison.Ordinal))
            normal = normal["convert([bit],".Length..^1];
        var numerico = tipo is "bit" or "tinyint" or "smallint" or "int" or "bigint" or "decimal" or "money" or "smallmoney" or "float" or "real";
        return numerico && decimal.TryParse(normal, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var valor)
            ? (valor / 1.0000000000000000000000000000m).ToString(CultureInfo.InvariantCulture)
            : normal;
    }

    // Precedencia de T-SQL, de la que menos liga a la que más.
    private enum Nivel { O, Y, No, Predicado, Suma, Producto, Unario, Atomo }

    private readonly record struct Nodo(string Texto, Nivel Nivel, IReadOnlyList<string>? Terminos = null);

    private sealed class Lector(string texto)
    {
        private readonly List<string> _fichas = Separar(texto);
        private int _i;

        private string Actual => _i < _fichas.Count ? _fichas[_i] : "";
        private bool Es(string palabra) => Actual.Equals(palabra, StringComparison.OrdinalIgnoreCase);
        private bool Tomar(string palabra) { if (!Es(palabra)) return false; _i++; return true; }
        private void Exigir(string palabra) { if (!Tomar(palabra)) throw new FormatException($"Se esperaba «{palabra}» y vino «{Actual}»."); }
        private string Siguiente() => _i < _fichas.Count ? _fichas[_i++] : throw new FormatException("Expresión incompleta.");

        public string Leer()
        {
            var n = LeerO();
            return _i == _fichas.Count ? n.Texto : throw new FormatException($"Sobra «{Actual}».");
        }

        private Nodo LeerO() => Cadena("OR", Nivel.O, LeerY);
        private Nodo LeerY() => Cadena("AND", Nivel.Y, LeerNo);

        private Nodo Cadena(string operador, Nivel nivel, Func<Nodo> parte)
        {
            var partes = new List<Nodo> { parte() };
            while (Tomar(operador)) partes.Add(parte());
            return partes.Count == 1 ? partes[0] : Unir(nivel, partes);
        }

        /// <summary>AND y OR son conmutativos y asociativos: se aplanan y se ordenan (SQL Server invierte la lista de un IN).</summary>
        private static Nodo Unir(Nivel nivel, IEnumerable<Nodo> partes)
        {
            var terminos = partes.SelectMany(p => p.Nivel == nivel && p.Terminos != null ? p.Terminos : [Envolver(p, nivel + 1)])
                .Order(StringComparer.Ordinal).ToList();
            return new Nodo(string.Join(nivel == Nivel.O ? " or " : " and ", terminos), nivel, terminos);
        }

        private static string Envolver(Nodo n, Nivel minimo) => n.Nivel < minimo ? $"({n.Texto})" : n.Texto;

        private Nodo LeerNo() => Tomar("NOT") ? new Nodo("not " + Envolver(LeerNo(), Nivel.No), Nivel.No) : LeerPredicado();

        private Nodo LeerPredicado()
        {
            var izquierda = LeerSuma();
            if (Actual is "=" or "<>" or "!=" or "<" or "<=" or ">" or ">=")
            {
                var op = Siguiente();
                return Comparar(izquierda, op == "!=" ? "<>" : op, LeerSuma());
            }
            if (Tomar("IS"))
            {
                var no = Tomar("NOT");
                Exigir("NULL");
                return new Nodo(Envolver(izquierda, Nivel.Suma) + (no ? " is not null" : " is null"), Nivel.Predicado);
            }
            var negado = Tomar("NOT");
            if (Tomar("IN"))
            {
                Exigir("(");
                var opciones = new List<Nodo>();
                do opciones.Add(Comparar(izquierda, negado ? "<>" : "=", LeerSuma())); while (Tomar(","));
                Exigir(")");
                return opciones.Count == 1 ? opciones[0] : Unir(negado ? Nivel.Y : Nivel.O, opciones);
            }
            if (Tomar("BETWEEN"))
            {
                var desde = LeerSuma();
                Exigir("AND");
                var hasta = LeerSuma();
                return negado
                    ? Unir(Nivel.O, [Comparar(izquierda, "<", desde), Comparar(izquierda, ">", hasta)])
                    : Unir(Nivel.Y, [Comparar(izquierda, ">=", desde), Comparar(izquierda, "<=", hasta)]);
            }
            if (Tomar("LIKE"))
                return new Nodo($"{Envolver(izquierda, Nivel.Suma)}{(negado ? " not" : "")} like {Envolver(LeerSuma(), Nivel.Suma)}", Nivel.Predicado);
            return negado ? throw new FormatException("NOT sin predicado.") : izquierda;
        }

        private static Nodo Comparar(Nodo a, string op, Nodo b) => new(Envolver(a, Nivel.Suma) + op + Envolver(b, Nivel.Suma), Nivel.Predicado);

        private Nodo LeerSuma()
        {
            var n = LeerProducto();
            while (Actual is "+" or "-")
                n = new Nodo($"{Envolver(n, Nivel.Suma)}{Siguiente()}{Envolver(LeerProducto(), Nivel.Producto)}", Nivel.Suma);
            return n;
        }

        private Nodo LeerProducto()
        {
            var n = LeerUnario();
            while (Actual is "*" or "/" or "%")
                n = new Nodo($"{Envolver(n, Nivel.Producto)}{Siguiente()}{Envolver(LeerUnario(), Nivel.Unario)}", Nivel.Producto);
            return n;
        }

        private Nodo LeerUnario()
        {
            if (Tomar("+")) return LeerUnario();
            return Tomar("-") ? new Nodo("-" + Envolver(LeerUnario(), Nivel.Atomo), Nivel.Unario) : LeerAtomo();
        }

        private Nodo LeerAtomo()
        {
            if (Tomar("("))
            {
                var dentro = LeerO();
                Exigir(")");
                return dentro;
            }
            var ficha = Siguiente();
            if (ficha[0] == '\'' || ficha.StartsWith("N'", StringComparison.OrdinalIgnoreCase))
                return new Nodo(ficha[0] == '\'' ? ficha : "N" + ficha[1..], Nivel.Atomo);
            if (char.IsDigit(ficha[0]) || ficha[0] == '.' && ficha.Length > 1) return new Nodo(ficha.ToLowerInvariant(), Nivel.Atomo);
            if (ficha[0] != '[' && !char.IsLetter(ficha[0]) && ficha[0] != '_') throw new FormatException($"Inesperado «{ficha}».");
            if (ficha.Equals("CASE", StringComparison.OrdinalIgnoreCase)) throw new FormatException("CASE no se interpreta.");
            if (ficha.Equals("NULL", StringComparison.OrdinalIgnoreCase)) return new Nodo("null", Nivel.Atomo);

            if (ficha.Equals("CAST", StringComparison.OrdinalIgnoreCase) && Tomar("("))
            {
                var valor = LeerO();
                Exigir("AS");
                var tipo = LeerTipo();
                Exigir(")");
                return new Nodo($"convert({tipo},{valor.Texto})", Nivel.Atomo);
            }
            if (ficha.Equals("CONVERT", StringComparison.OrdinalIgnoreCase) && Tomar("("))
            {
                var tipo = LeerTipo();
                Exigir(",");
                var resto = LeerO().Texto;
                if (Tomar(",")) resto += "," + LeerO().Texto;
                Exigir(")");
                return new Nodo($"convert({tipo},{resto})", Nivel.Atomo);
            }

            var nombre = new StringBuilder(Nombre(ficha));
            while (Tomar(".")) nombre.Append('.').Append(Nombre(Siguiente()));
            if (!Tomar("(")) return new Nodo(nombre.ToString(), Nivel.Atomo);
            var argumentos = new List<string>();
            if (!Es(")"))
                do argumentos.Add(LeerO().Texto); while (Tomar(","));
            Exigir(")");
            return new Nodo($"{nombre.ToString().Replace("[", "").Replace("]", "")}({string.Join(",", argumentos)})", Nivel.Atomo);
        }

        private static string Nombre(string ficha) => (ficha[0] == '[' ? ficha : $"[{ficha}]").ToLowerInvariant();

        private string LeerTipo()
        {
            var tipo = Nombre(Siguiente()) switch { "[numeric]" => "[decimal]", "[timestamp]" => "[rowversion]", var t => t };
            if (!Tomar("(")) return tipo;
            var medidas = new List<string>();
            do medidas.Add(Siguiente().ToLowerInvariant()); while (Tomar(","));
            Exigir(")");
            return $"{tipo}({string.Join(",", medidas)})";
        }

        private static List<string> Separar(string t)
        {
            var fichas = new List<string>();
            for (var i = 0; i < t.Length;)
            {
                var c = t[i];
                var inicio = i;
                if (char.IsWhiteSpace(c)) { i++; continue; }
                if (c == '\'' || c is 'N' or 'n' && i + 1 < t.Length && t[i + 1] == '\'')
                {
                    i += c == '\'' ? 1 : 2;
                    while (true)
                    {
                        if (i >= t.Length) throw new FormatException("Texto sin cerrar.");
                        if (t[i] != '\'') { i++; continue; }
                        if (i + 1 < t.Length && t[i + 1] == '\'') { i += 2; continue; }
                        i++;
                        break;
                    }
                }
                else if (c == '[')
                {
                    while (++i < t.Length && (t[i] != ']' || i + 1 < t.Length && t[i + 1] == ']')) if (t[i] == ']') i++;
                    if (i++ >= t.Length) throw new FormatException("Nombre sin cerrar.");
                }
                else if (char.IsDigit(c) || c == '.' && i + 1 < t.Length && char.IsDigit(t[i + 1]))
                    while (i < t.Length && (char.IsLetterOrDigit(t[i]) || t[i] == '.' || t[i] is '+' or '-' && t[i - 1] is 'e' or 'E')) i++;
                else if (char.IsLetter(c) || c is '_' or '@')
                    while (i < t.Length && (char.IsLetterOrDigit(t[i]) || t[i] is '_' or '@' or '$')) i++;
                else if (i + 1 < t.Length && t.Substring(i, 2) is "<>" or "!=" or "<=" or ">=") i += 2;
                else if ("()=<>+-*/%,.".Contains(c)) i++;
                else throw new FormatException($"Carácter «{c}» no contemplado.");
                fichas.Add(t[inicio..i]);
            }
            return fichas;
        }
    }
}
