namespace TheBuryProject.Helpers
{
    /// <summary>
    /// Teléfono del cliente con el código de área en su propio campo (<c>Cliente.CodigoArea</c> + <c>Telefono</c> y
    /// <c>CodigoAreaAlternativo</c> + <c>TelefonoAlternativo</c>). Los dos se guardan como texto: el área conserva sus ceros
    /// de adelante y el «000» provisional. Nada de acá completa, recorta ni deduce dígitos.
    /// Para comparar teléfonos está <see cref="TelefonoNormalizador"/>.
    /// </summary>
    public static class TelefonoCliente
    {
        public const int AreaMinDigitos = 2;
        public const int AreaMaxDigitos = 4;
        public const int NumeroMinDigitos = 6;
        public const int NumeroMaxDigitos = 10;

        /// <summary>«área número» para mostrar o imprimir; sin área, el número tal cual; sin número, vacío.</summary>
        public static string Completo(string? area, string? numero)
        {
            var n = numero?.Trim() ?? string.Empty;
            if (n.Length == 0)
                return string.Empty;
            var a = area?.Trim() ?? string.Empty;
            return a.Length == 0 ? n : $"{a} {n}";
        }

        /// <summary>
        /// Quita los espacios y los guiones, los únicos separadores que se limpian solos. Conserva todo lo demás, incluido
        /// el «15» y cualquier carácter que no sea un separador (eso lo marca Calidad de datos, no se borra en silencio).
        /// </summary>
        public static string QuitarSeparadores(string? numero) =>
            new((numero ?? string.Empty).Where(ch => ch != '-' && !char.IsWhiteSpace(ch)).ToArray());

        /// <summary>
        /// El área de ese teléfono todavía no se sabe: es «000», o está vacía y el número trae el «000» adelante (formato de
        /// antes). Sin número no hay nada pendiente que mostrar.
        /// </summary>
        public static bool AreaPendiente(string? area, string? numero)
        {
            if (string.IsNullOrWhiteSpace(numero))
                return false;
            return string.IsNullOrWhiteSpace(area)
                ? ValoresProvisionales.TieneAreaProvisional(numero)
                : ValoresProvisionales.EsCodigoAreaProvisional(area);
        }

        /// <summary>
        /// En cuál de los dos teléfonos está un dato por completar del cliente (reglas <c>CLI-TEL-*</c>): la misma regla
        /// puede estar en los dos y la descripción no lo dice. Null para cualquier otra regla o campo.
        /// </summary>
        public static string? Donde(string? regla, string? campo)
        {
            if (regla == null || !regla.StartsWith("CLI-TEL-", StringComparison.Ordinal))
                return null;
            return campo switch
            {
                "CodigoArea" or "Telefono" => "En el teléfono principal.",
                "CodigoAreaAlternativo" or "TelefonoAlternativo" => "En el teléfono alternativo.",
                _ => null
            };
        }

        public static bool TieneSeparadores(string? numero) =>
            (numero ?? string.Empty).Trim().Any(ch => ch == '-' || char.IsWhiteSpace(ch));

        public static bool SoloDigitos(string? valor) => !string.IsNullOrEmpty(valor) && valor.All(char.IsAsciiDigit);

        /// <summary>Área de 2 a 4 números; «000» (pendiente) también es un área bien escrita.</summary>
        public static bool AreaValida(string? area)
        {
            var a = area?.Trim() ?? string.Empty;
            return SoloDigitos(a) && a.Length is >= AreaMinDigitos and <= AreaMaxDigitos;
        }

        /// <summary>Número de 6 a 10 números, sin contar espacios ni guiones.</summary>
        public static bool NumeroValido(string? numero)
        {
            var n = QuitarSeparadores(numero);
            return SoloDigitos(n) && n.Length is >= NumeroMinDigitos and <= NumeroMaxDigitos;
        }

        public static int CantidadDigitos(string? valor) => (valor ?? string.Empty).Count(char.IsAsciiDigit);
    }
}
