using System.Globalization;
using System.Text.RegularExpressions;
using TheBuryProject.Validation;

namespace TheBuryProject.Helpers
{
    /// <summary>Cómo se obtiene el CUIL/CUIT de una persona según su tipo de documento.</summary>
    public enum ModoCuilDocumento
    {
        /// <summary>DNI, LE y LC: el CUIL se arma por partes, prefijo + número del documento (8 dígitos) + verificador.</summary>
        Partes,

        /// <summary>CUIT, CUIL y CDI: el número de documento ya es la clave fiscal.</summary>
        Numero,

        /// <summary>CI, Pasaporte y Documento extranjero: el CUIL/CUIT/CDI se carga aparte, completo (11 dígitos).</summary>
        Libre
    }

    /// <summary>
    /// Catálogo único de los documentos de identidad que acepta el ERP (clientes, cónyuges, contacto sin registrar,
    /// titular de la empresa y vendedor del contrato). Reglas acordadas con el negocio (2026-12-23):
    /// <list type="bullet">
    /// <item>DNI 7 u 8 dígitos; LE y LC de 1 a 8 dígitos.</item>
    /// <item>CI hasta 20 letras o dígitos; Pasaporte y Documento extranjero de 3 a 20.</item>
    /// <item>CUIT y CUIL: 11 dígitos con dígito verificador válido; CDI: 11 dígitos.</item>
    /// </list>
    /// Las reglas se aplican sobre el número normalizado (<see cref="Normalizar"/>): sin espacios, puntos ni guiones y en
    /// mayúsculas. El servidor es la autoridad; las opciones de los formularios llevan estos datos para que el filtro de tecleo
    /// (input-rules.js) los use sin repetirlos.
    /// </summary>
    public static class TiposDocumentoIdentidad
    {
        public const string Dni = "DNI";
        public const string Le = "LE";
        public const string Lc = "LC";
        public const string Ci = "CI";
        public const string Pasaporte = "PASAPORTE";
        public const string Extranjero = "EXTRANJERO";
        public const string Cuit = "CUIT";
        public const string Cuil = "CUIL";
        public const string Cdi = "CDI";

        /// <summary>Largo máximo del número guardado (columna nvarchar(20)).</summary>
        public const int LargoMaximo = 20;

        public sealed record Tipo(
            string Codigo,
            string Nombre,
            string Abreviatura,
            string TextoImpreso,
            bool Numerico,
            int Minimo,
            int Maximo,
            string Ejemplo,
            string Regla,
            ModoCuilDocumento ModoCuil,
            bool ExigeVerificador = false)
        {
            private readonly Regex _patron = new(
                $@"\A[{(Numerico ? "0-9" : "A-Z0-9")}]{{{Minimo},{Maximo}}}\z",
                RegexOptions.CultureInvariant);

            /// <summary>Patrón HTML (atributo pattern, implícitamente anclado) equivalente a la regla del servidor.</summary>
            public string PatronHtml => $"[{(Numerico ? "0-9" : "A-Z0-9")}]{{{Minimo},{Maximo}}}";

            /// <summary>Ayuda visible junto al número («DNI: 7 u 8 números.»); input-rules.js la arma igual al cambiar el tipo.</summary>
            public string Ayuda => $"{Abreviatura}: {Regla}.";

            /// <summary>Valida un número ya normalizado.</summary>
            public bool EsValido(string numeroNormalizado) =>
                _patron.IsMatch(numeroNormalizado)
                && (!ExigeVerificador || CuilCuitArgentinoAttribute.EsValido(numeroNormalizado));
        }

        public static readonly IReadOnlyList<Tipo> Todos = new[]
        {
            new Tipo(Dni, "DNI", "DNI", "D.N.I.", true, 7, 8, "30123456", "7 u 8 números", ModoCuilDocumento.Partes),
            new Tipo(Le, "Libreta de Enrolamiento (LE)", "LE", "L.E.", true, 1, 8, "5234567", "de 1 a 8 números", ModoCuilDocumento.Partes),
            new Tipo(Lc, "Libreta Cívica (LC)", "LC", "L.C.", true, 1, 8, "3456789", "de 1 a 8 números", ModoCuilDocumento.Partes),
            new Tipo(Ci, "Cédula de Identidad (CI)", "CI", "C.I.", false, 1, 20, "1234567", "hasta 20 letras o números", ModoCuilDocumento.Libre),
            new Tipo(Pasaporte, "Pasaporte", "Pasaporte", "Pasaporte", false, 3, 20, "AAA123456", "de 3 a 20 letras o números", ModoCuilDocumento.Libre),
            new Tipo(Extranjero, "Documento extranjero", "Doc. extranjero", "Documento extranjero", false, 3, 20, "AB1234567", "de 3 a 20 letras o números", ModoCuilDocumento.Libre),
            new Tipo(Cuit, "CUIT", "CUIT", "CUIT", true, 11, 11, "20123456786", "11 números con el dígito verificador correcto", ModoCuilDocumento.Numero, ExigeVerificador: true),
            new Tipo(Cuil, "CUIL", "CUIL", "CUIL", true, 11, 11, "20123456786", "11 números con el dígito verificador correcto", ModoCuilDocumento.Numero, ExigeVerificador: true),
            new Tipo(Cdi, "CDI", "CDI", "CDI", true, 11, 11, "20123456786", "11 números", ModoCuilDocumento.Numero),
        };

        private static readonly Dictionary<string, Tipo> PorCodigo =
            Todos.ToDictionary(t => t.Codigo, StringComparer.OrdinalIgnoreCase);

        /// <summary>El tipo del catálogo con ese código (sin distinguir mayúsculas ni espacios), o null.</summary>
        public static Tipo? Buscar(string? codigo) =>
            string.IsNullOrWhiteSpace(codigo) ? null : PorCodigo.GetValueOrDefault(codigo.Trim());

        /// <summary>Un tipo vacío vale como DNI: así se guardaron siempre el contacto sin registrar y la empresa.</summary>
        public static Tipo? BuscarODni(string? codigo) =>
            string.IsNullOrWhiteSpace(codigo) ? PorCodigo[Dni] : Buscar(codigo);

        /// <summary>Código canónico del tipo (el del catálogo si existe; si no, el valor recortado). Null si viene vacío.</summary>
        public static string? NormalizarTipo(string? codigo) =>
            string.IsNullOrWhiteSpace(codigo) ? null : Buscar(codigo)?.Codigo ?? codigo.Trim();

        /// <summary>
        /// Forma en que se guarda y se compara el número: sin espacios, puntos, guiones ni barras, y en mayúsculas
        /// («30.123.456» → «30123456», «aaa 123» → «AAA123»). No depende del tipo. Null o vacío devuelve "".
        /// </summary>
        public static string Normalizar(string? numero)
        {
            if (string.IsNullOrWhiteSpace(numero))
                return string.Empty;

            var limpio = new string(numero.Where(c => !char.IsWhiteSpace(c) && c is not ('.' or '-' or '/' or '_')).ToArray());
            return limpio.ToUpperInvariant();
        }

        /// <summary>Normalizar, pero null cuando no queda nada (campos opcionales).</summary>
        public static string? NormalizarOpcional(string? numero)
        {
            var n = Normalizar(numero);
            return n.Length == 0 ? null : n;
        }

        /// <summary>
        /// Número en la forma en que se guarda según su tipo: <see cref="Normalizar"/> y, en un DNI, LE o LC de solo números, sin
        /// ceros adelante, sin bajar del mínimo del tipo («07123456» y «7123456» son el mismo DNI; el CUIL los vuelve a completar
        /// hasta 8). Nunca vuelve válido un número inválido: no agrega ceros a uno corto ni recorta uno más largo que el máximo
        /// («0012345678» sigue así y lo rechaza la validación).
        /// </summary>
        public static string NormalizarNumero(string? tipo, string? numero)
        {
            var n = Normalizar(numero);
            var regla = BuscarODni(tipo);
            if (ModoCuil(tipo) != ModoCuilDocumento.Partes || !n.All(char.IsDigit) || n.Length > (regla?.Maximo ?? 8))
                return n;

            var minimo = Math.Max(1, regla?.Minimo ?? 1);
            var quitar = 0;
            while (quitar < n.Length - minimo && n[quitar] == '0')
                quitar++;
            return n[quitar..];
        }

        public static string? NormalizarNumeroOpcional(string? tipo, string? numero)
        {
            var n = NormalizarNumero(tipo, numero);
            return n.Length == 0 ? null : n;
        }

        /// <summary>
        /// Formas en que pudo quedar guardado un DNI, LE o LC (ya normalizado): sin ceros adelante y con ceros hasta 8 dígitos.
        /// Para los demás tipos, solo el número.
        /// </summary>
        public static IReadOnlyList<string> FormasGuardadas(string? tipo, string numeroNormalizado)
        {
            if (ModoCuil(tipo) != ModoCuilDocumento.Partes || numeroNormalizado.Length is 0 or > 8 || !numeroNormalizado.All(char.IsDigit))
                return new[] { numeroNormalizado };

            var sinCeros = numeroNormalizado.TrimStart('0');
            if (sinCeros.Length == 0)
                return new[] { numeroNormalizado };

            return Enumerable.Range(sinCeros.Length, 9 - sinCeros.Length)
                .Select(largo => sinCeros.PadLeft(largo, '0'))
                .ToArray();
        }

        /// <summary>
        /// Número de persona (8 dígitos, con ceros a la izquierda) con que se avisa de un posible cliente duplicado: el de un DNI, LE
        /// o LC (comparten la numeración) o el que va dentro de un CUIT o CUIL de persona física (20, 23, 24, 27). Null para los
        /// demás documentos: los números del medio de un CDI no son un DNI.
        /// </summary>
        public static string? NumeroDePersona(string? tipo, string? numero)
        {
            var t = NormalizarTipo(tipo);
            var n = NormalizarNumero(t, numero);
            if (ModoCuil(t) == ModoCuilDocumento.Partes)
                return n.Length is >= 1 and <= 8 && n.All(char.IsDigit) && n.Any(ch => ch != '0') ? n.PadLeft(8, '0') : null;
            return t == Cuit || t == Cuil ? CuilHelper.DocumentoContenido(n) : null;
        }

        /// <summary>
        /// Valida el número contra el tipo (vacío = DNI). Devuelve null si es válido o el mensaje para el usuario.
        /// <paramref name="campo"/> es el nombre del dato en el mensaje («número de documento», «documento del titular»).
        /// </summary>
        public static string? Validar(string? codigo, string? numero, string campo = "número de documento")
        {
            var tipo = BuscarODni(codigo);
            if (tipo == null)
                return $"El tipo de documento «{codigo?.Trim()}» no es válido: elegí uno de la lista.";

            var n = Normalizar(numero);
            return tipo.EsValido(n)
                ? null
                : $"El {campo} ({tipo.Abreviatura}) debe tener {tipo.Regla}. Ejemplo: {tipo.Ejemplo}.";
        }

        public static ModoCuilDocumento ModoCuil(string? codigo) =>
            BuscarODni(codigo)?.ModoCuil ?? ModoCuilDocumento.Libre;

        /// <summary>Abreviatura para listados y fichas («DNI», «LE», «Pasaporte»). Vacío = DNI; un tipo fuera del catálogo se muestra tal cual.</summary>
        public static string Abreviatura(string? codigo) =>
            BuscarODni(codigo)?.Abreviatura ?? codigo!.Trim();

        /// <summary>Como se imprime en contratos y comprobantes («D.N.I.», «L.E.», «Pasaporte»). Vacío = D.N.I.</summary>
        public static string TextoImpreso(string? codigo) =>
            BuscarODni(codigo)?.TextoImpreso ?? codigo!.Trim();

        /// <summary>
        /// Número para mostrar: DNI, LE y LC de solo dígitos van con puntos de miles (7.701.419); cualquier otro, tal cual.
        /// </summary>
        public static string NumeroParaMostrar(string? codigo, string? numero)
        {
            var n = (numero ?? string.Empty).Trim();
            var tipo = BuscarODni(codigo);
            if (tipo?.ModoCuil == ModoCuilDocumento.Partes && n.Length is >= 1 and <= 9 && n.All(char.IsAsciiDigit))
                return long.Parse(n, CultureInfo.InvariantCulture).ToString("#,##0", CultureInfo.GetCultureInfo("es-AR"));
            return n;
        }

        /// <summary>«DNI 30123456», «Pasaporte AAA123456»: abreviatura y número tal como está guardado.</summary>
        public static string Texto(string? codigo, string? numero) =>
            $"{Abreviatura(codigo)} {(numero ?? string.Empty).Trim()}".Trim();
    }
}
