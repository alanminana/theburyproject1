using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text.RegularExpressions;

namespace TheBuryProject.Validation
{
    /// <summary>
    /// Atributos de validación específicos para datos argentinos (DNI, CUIL/CUIT,
    /// teléfono, código postal y nombres de persona).
    /// Reglas acordadas con el negocio:
    ///  - DNI: 7 u 8 dígitos numéricos (los DNI antiguos tienen 7).
    ///  - CUIL/CUIT: 11 dígitos con dígito verificador válido (módulo 11). Formato XX-DNI-X,
    ///    donde los 8 del medio son el mismo DNI de la persona.
    ///  - Nombre/Apellido: solo letras (acentos, ñ, espacios, apóstrofo, guion), mínimo configurable,
    ///    hasta 20 letras por palabra y hasta 6 palabras (nombres compuestos).
    ///  - Montos/precios: solo números, entre 0 y 20.000.000, hasta 2 decimales.
    /// Todos consideran null/vacío como válido para no pisar a [Required]; usar [Required]
    /// cuando el campo sea obligatorio. El backend es la autoridad: validación server-side.
    /// </summary>
    internal static class ValidationHelpers
    {
        public const int DniMinDigitos = 7;
        public const int DniMaxDigitos = 8;

        public static bool EsDniValido(string? value) =>
            !string.IsNullOrEmpty(value)
            && value.Length is >= DniMinDigitos and <= DniMaxDigitos
            && value.All(c => c is >= '0' and <= '9');

        public static string OnlyDigits(string value) =>
            new string(value.Where(char.IsDigit).ToArray());

        public static ValidationResult Fail(string message, ValidationContext ctx) =>
            string.IsNullOrEmpty(ctx.MemberName)
                ? new ValidationResult(message)
                : new ValidationResult(message, new[] { ctx.MemberName! });
    }

    /// <summary>
    /// Solo letras (incluye acentos y ñ), espacios internos, apóstrofo, punto y guion.
    /// Debe empezar y terminar con letra. Mínimo configurable (default 2).
    /// Pensado para nombres y apellidos de PERSONAS (no para razón social ni nombres de catálogo).
    /// </summary>
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
    public sealed class SoloLetrasAttribute : ValidationAttribute
    {
        public int MinLength { get; set; } = 2;

        /// <summary>Máximo de letras por palabra (separadas por espacio, guion, apóstrofo o punto).</summary>
        public int MaxWordLength { get; set; } = 20;

        /// <summary>Máximo de palabras separadas por espacio (nombres compuestos).</summary>
        public int MaxWords { get; set; } = 6;

        /// <summary>Permite dígitos (ej. localidad "9 de Julio"); por defecto solo letras.</summary>
        public bool PermitirDigitos { get; set; }

        // \p{L} = letra Unicode (incluye acentos y ñ), \p{M} = marcas diacríticas combinantes.
        private static readonly Regex Pattern = new(
            @"^\p{L}[\p{L}\p{M}\s'’.\-]*\p{L}$",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        // Con dígitos: puede empezar o terminar con número ("9 de Julio", "Ruta 8"), pero debe tener al menos una letra.
        private static readonly Regex PatternConDigitos = new(
            @"^[\p{L}\d][\p{L}\p{M}\d\s'’.\-]*[\p{L}\d]$",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        public SoloLetrasAttribute()
            : base("El campo {0} solo puede contener letras (hasta {2} por palabra y hasta {3} palabras) y debe tener al menos {1} caracteres.")
        {
        }

        protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
        {
            if (value is not string raw || string.IsNullOrWhiteSpace(raw))
                return ValidationResult.Success;

            var s = raw.Trim();
            var formato = PermitirDigitos ? PatternConDigitos.IsMatch(s) && s.Any(char.IsLetter) : Pattern.IsMatch(s);
            if (s.Length < MinLength || !formato || ExcedeLimites(s))
                return ValidationHelpers.Fail(FormatErrorMessage(validationContext.DisplayName), validationContext);

            return ValidationResult.Success;
        }

        private bool ExcedeLimites(string s)
        {
            var palabras = s.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (palabras.Length > MaxWords)
                return true;

            return s.Split(new[] { ' ', '\t', '-', '\'', '\u2019', '.' }, StringSplitOptions.RemoveEmptyEntries)
                .Any(t => t.Count(char.IsLetter) > MaxWordLength);
        }

        public override string FormatErrorMessage(string name) =>
            PermitirDigitos
                ? $"El campo {name} solo puede contener letras y números (hasta {MaxWordLength} por palabra y hasta {MaxWords} palabras) y debe tener al menos {MinLength} caracteres."
                : string.Format(ErrorMessageString, name, MinLength, MaxWordLength, MaxWords);
    }

    /// <summary>
    /// Nombre de un lugar (localidad, ciudad o provincia) tal como lo escribe la lista oficial de Georef: letras, números,
    /// espacios y los signos <c>' ’ . , - ( ) °</c> («1° de Mayo», «Villa San Martín (Est. Loreto)», «Tierra del Fuego,
    /// Antártida e Islas del Atlántico Sur»). Empieza con letra o número, termina con letra, número, «)» o «.», y tiene al
    /// menos una letra. Sigue rechazando cualquier otro signo («Córdoba &lt;123&gt;»). Las provincias no llevan números:
    /// <see cref="PermitirDigitos"/> en falso.
    /// </summary>
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
    public sealed class NombreLugarAttribute : ValidationAttribute
    {
        public const int MinLength = 2;
        public const int MaxWordLength = 30;
        public const int MaxWords = 12;

        /// <summary>Localidades sí («9 de Julio»); provincias no.</summary>
        public bool PermitirDigitos { get; set; } = true;

        private static readonly Regex Pattern = new(
            @"^[\p{L}\d][\p{L}\p{M}\d\s'’.,()°\-]*[\p{L}\d).]$",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        private static readonly char[] Separadores = { ' ', '\t', '-', '\'', '\u2019', '.', ',', '(', ')', '°' };

        protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
        {
            if (value is not string raw || string.IsNullOrWhiteSpace(raw))
                return ValidationResult.Success;

            var s = raw.Trim();
            var valido = s.Length >= MinLength
                && Pattern.IsMatch(s)
                && s.Any(char.IsLetter)
                && (PermitirDigitos || !s.Any(char.IsDigit))
                && s.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length <= MaxWords
                && s.Split(Separadores, StringSplitOptions.RemoveEmptyEntries).All(t => t.Count(char.IsLetter) <= MaxWordLength);
            return valido
                ? ValidationResult.Success
                : ValidationHelpers.Fail(FormatErrorMessage(validationContext.DisplayName), validationContext);
        }

        public override string FormatErrorMessage(string name) =>
            $"El campo {name} solo puede contener letras{(PermitirDigitos ? ", números" : "")} y los signos . , ' - ( ) ° (hasta {MaxWordLength} letras seguidas y hasta {MaxWords} palabras) y debe tener al menos {MinLength} caracteres.";
    }

    /// <summary>
    /// CUIL/CUIT argentino: 11 dígitos con dígito verificador válido (módulo 11).
    /// Acepta entrada con o sin guiones/espacios (se normaliza a dígitos).
    /// </summary>
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
    public sealed class CuilCuitArgentinoAttribute : ValidationAttribute
    {
        private static readonly string[] PrefijosValidos = { "20", "23", "24", "27", "30", "33", "34" };
        private static readonly int[] Multiplicadores = { 5, 4, 3, 2, 7, 6, 5, 4, 3, 2 };

        public CuilCuitArgentinoAttribute()
            : base("El campo {0} no es un CUIL/CUIT válido: deben ser 11 dígitos con dígito verificador correcto.")
        {
        }

        protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
        {
            if (value is not string raw || string.IsNullOrWhiteSpace(raw))
                return ValidationResult.Success;

            return EsValido(ValidationHelpers.OnlyDigits(raw))
                ? ValidationResult.Success
                : ValidationHelpers.Fail(FormatErrorMessage(validationContext.DisplayName), validationContext);
        }

        /// <summary>
        /// Valida 11 dígitos, prefijo de tipo conocido y dígito verificador (módulo 11).
        /// </summary>
        public static bool EsValido(string? soloDigitos)
        {
            if (string.IsNullOrEmpty(soloDigitos) || soloDigitos.Length != 11 || !soloDigitos.All(char.IsDigit))
                return false;

            if (!PrefijosValidos.Contains(soloDigitos.Substring(0, 2)))
                return false;

            return CalcularVerificador(soloDigitos) == (soloDigitos[10] - '0');
        }

        public static bool PrefijoValido(string? prefijo) =>
            prefijo != null && PrefijosValidos.Contains(prefijo);

        /// <summary>Dígito verificador (módulo 11) a partir de los primeros 10 dígitos del CUIL/CUIT.</summary>
        public static int CalcularVerificador(string primerosDiez)
        {
            int suma = 0;
            for (int i = 0; i < 10; i++)
                suma += (primerosDiez[i] - '0') * Multiplicadores[i];

            int verificador = 11 - (suma % 11);
            if (verificador == 11) verificador = 0;
            else if (verificador == 10) verificador = 9;
            return verificador;
        }
    }

    /// <summary>
    /// Valida que el CUIL/CUIT contenga al DNI de la persona en el medio (formato XX-DNI-X).
    /// Solo se aplica cuando el campo referenciado es un DNI de 7 u 8 dígitos (se completa con 0 a la izquierda).
    /// </summary>
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
    public sealed class CuilCoincideConDniAttribute : ValidationAttribute
    {
        private readonly string _dniPropertyName;

        public CuilCoincideConDniAttribute(string dniPropertyName)
            : base("El CUIL/CUIT debe contener el DNI en el medio (formato XX-DNI-X).")
        {
            _dniPropertyName = dniPropertyName;
        }

        protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
        {
            if (value is not string rawCuil || string.IsNullOrWhiteSpace(rawCuil))
                return ValidationResult.Success;

            var cuilDigits = ValidationHelpers.OnlyDigits(rawCuil);
            if (cuilDigits.Length != 11)
                return ValidationResult.Success; // el formato lo valida CuilCuitArgentino

            var dniProperty = validationContext.ObjectType.GetProperty(_dniPropertyName);
            if (dniProperty?.GetValue(validationContext.ObjectInstance) is not string rawDni
                || string.IsNullOrWhiteSpace(rawDni))
                return ValidationResult.Success;

            var dniDigits = ValidationHelpers.OnlyDigits(rawDni);
            if (dniDigits.Length is < ValidationHelpers.DniMinDigitos or > ValidationHelpers.DniMaxDigitos)
                return ValidationResult.Success; // solo aplica cuando hay un DNI real de 7 u 8 dígitos
            dniDigits = dniDigits.PadLeft(8, '0'); // en el CUIL el DNI de 7 dígitos va con cero adelante

            return cuilDigits.Substring(2, 8) == dniDigits
                ? ValidationResult.Success
                : ValidationHelpers.Fail(FormatErrorMessage(validationContext.DisplayName), validationContext);
        }
    }

    /// <summary>
    /// Valida un número de documento de identidad según el tipo indicado en otra propiedad, con las reglas del catálogo
    /// <see cref="TheBuryProject.Helpers.TiposDocumentoIdentidad"/> (DNI, LE, LC, CI, Pasaporte, Documento extranjero, CUIT,
    /// CUIL y CDI). El número se normaliza antes (sin espacios, puntos ni guiones y en mayúsculas). Un tipo vacío vale
    /// como DNI; un tipo que no está en la lista se rechaza.
    /// </summary>
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
    public sealed class DocumentoArgentinoAttribute : ValidationAttribute
    {
        private readonly string _tipoDocumentoPropertyName;

        public DocumentoArgentinoAttribute(string tipoDocumentoPropertyName)
        {
            _tipoDocumentoPropertyName = tipoDocumentoPropertyName;
        }

        protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
        {
            if (value is not string rawNumero || string.IsNullOrWhiteSpace(rawNumero))
                return ValidationResult.Success;

            var tipoProperty = validationContext.ObjectType.GetProperty(_tipoDocumentoPropertyName);
            var tipo = tipoProperty?.GetValue(validationContext.ObjectInstance) as string;

            // «Número de documento» → «El número de documento (DNI) debe tener…»; una sigla («CUIT…») queda igual.
            // Sin [Display] el nombre es el de la propiedad («NumeroDocumento»), que no se muestra.
            var nombre = validationContext.DisplayName;
            var campo = string.IsNullOrWhiteSpace(nombre) || nombre == validationContext.MemberName
                ? "número de documento"
                : nombre.Length > 1 && char.IsLower(nombre[1])
                    ? char.ToLowerInvariant(nombre[0]) + nombre[1..]
                    : nombre;
            var error = TheBuryProject.Helpers.TiposDocumentoIdentidad.Validar(tipo, rawNumero, campo);
            return error == null
                ? ValidationResult.Success
                : ValidationHelpers.Fail(error, validationContext);
        }
    }

    /// <summary>
    /// Teléfono argentino: solo dígitos, espacios, +, guiones y paréntesis,
    /// con una cantidad de dígitos dentro de un rango razonable.
    /// </summary>
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
    public sealed class TelefonoArgentinoAttribute : ValidationAttribute
    {
        private static readonly Regex FormatoPermitido = new(@"^[\d\s+().\-]+$", RegexOptions.Compiled);

        public int MinDigits { get; set; } = 7;
        public int MaxDigits { get; set; } = 14;

        public TelefonoArgentinoAttribute()
            : base("El campo {0} debe ser un teléfono válido (entre {1} y {2} dígitos, solo números y los símbolos + - ( ) ).")
        {
        }

        protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
        {
            if (value is not string raw || string.IsNullOrWhiteSpace(raw))
                return ValidationResult.Success;

            var s = raw.Trim();
            var cantidadDigitos = s.Count(char.IsDigit);
            if (!FormatoPermitido.IsMatch(s) || cantidadDigitos < MinDigits || cantidadDigitos > MaxDigits)
                return ValidationHelpers.Fail(FormatErrorMessage(validationContext.DisplayName), validationContext);

            return ValidationResult.Success;
        }

        public override string FormatErrorMessage(string name) =>
            string.Format(ErrorMessageString, name, MinDigits, MaxDigits);
    }

    /// <summary>
    /// DEC-10: rechaza el domicilio provisional «SIN DOMICILIO» donde hace falta un domicilio real (entrega).
    /// </summary>
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
    public sealed class DomicilioRealAttribute : ValidationAttribute
    {
        public DomicilioRealAttribute()
            : base("El {0} es provisional («SIN DOMICILIO»): cargá el domicilio real.")
        {
        }

        protected override ValidationResult? IsValid(object? value, ValidationContext validationContext) =>
            value is string s && TheBuryProject.Helpers.ValoresProvisionales.EsDomicilioProvisional(s)
                ? ValidationHelpers.Fail(FormatErrorMessage(validationContext.DisplayName.ToLowerInvariant()), validationContext)
                : ValidationResult.Success;
    }

    /// <summary>
    /// Código postal argentino: 4 dígitos (formato viejo) o CPA
    /// (1 letra + 4 dígitos + 3 letras, ej. C1234ABC).
    /// </summary>
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
    public sealed class CodigoPostalArgentinoAttribute : ValidationAttribute
    {
        private static readonly Regex Pattern = new(
            @"^(\d{4}|[A-Za-z]\d{4}[A-Za-z]{3})$", RegexOptions.Compiled);

        public CodigoPostalArgentinoAttribute()
            : base("El campo {0} debe ser un código postal válido: 4 dígitos o formato CPA (ej. C1234ABC).")
        {
        }

        protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
        {
            if (value is not string raw || string.IsNullOrWhiteSpace(raw))
                return ValidationResult.Success;

            return Pattern.IsMatch(raw.Trim())
                ? ValidationResult.Success
                : ValidationHelpers.Fail(FormatErrorMessage(validationContext.DisplayName), validationContext);
        }
    }

    /// <summary>
    /// Monto o precio ingresado por el usuario: solo valores numéricos entre
    /// <see cref="Minimo"/> (default 0) y <see cref="Maximo"/> (20.000.000),
    /// con hasta 2 decimales. Acepta decimal/double/int y sus nullable.
    /// Null se considera válido (usar [Required] si el campo es obligatorio).
    /// </summary>
    [AttributeUsage(AttributeTargets.Property | AttributeTargets.Parameter, AllowMultiple = false)]
    public sealed class MontoArgentinoAttribute : ValidationAttribute
    {
        public const decimal Maximo = 20_000_000m;

        private static readonly System.Globalization.CultureInfo EsAr = System.Globalization.CultureInfo.GetCultureInfo("es-AR");

        public double Minimo { get; set; } = 0;

        public MontoArgentinoAttribute()
            : base("El campo {0} debe ser un monto numérico entre {1} y {2}, con hasta 2 decimales.")
        {
        }

        protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
        {
            if (value is null)
                return ValidationResult.Success;

            decimal monto;
            try { monto = Convert.ToDecimal(value, System.Globalization.CultureInfo.InvariantCulture); }
            catch (Exception ex) when (ex is FormatException or InvalidCastException or OverflowException)
            {
                return ValidationHelpers.Fail(FormatErrorMessage(validationContext.DisplayName), validationContext);
            }

            if (monto < (decimal)Minimo || monto > Maximo || decimal.Round(monto, 2) != monto)
                return ValidationHelpers.Fail(FormatErrorMessage(validationContext.DisplayName), validationContext);

            return ValidationResult.Success;
        }

        public override string FormatErrorMessage(string name) =>
            string.Format(EsAr, ErrorMessageString, name, ((decimal)Minimo).ToString(Minimo % 1 == 0 ? "N0" : "N2", EsAr), Maximo.ToString("N0", EsAr));
    }

    /// <summary>
    /// Alícuota de IVA argentina: 0, 2,5, 5, 10,5, 21 o 27 %. Null/vacío es válido (usar [Required] si es obligatoria).
    /// </summary>
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
    public sealed class AlicuotaIvaArgentinaAttribute : ValidationAttribute
    {
        private static readonly decimal[] Alicuotas = { 0m, 2.5m, 5m, 10.5m, 21m, 27m };

        public AlicuotaIvaArgentinaAttribute()
            : base("El campo {0} debe ser una alícuota de IVA válida en Argentina: 0, 2,5, 5, 10,5, 21 o 27 %.")
        {
        }

        protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
        {
            if (value is null)
                return ValidationResult.Success;

            decimal alicuota;
            try { alicuota = Convert.ToDecimal(value, System.Globalization.CultureInfo.InvariantCulture); }
            catch (Exception ex) when (ex is FormatException or InvalidCastException or OverflowException)
            {
                return ValidationHelpers.Fail(FormatErrorMessage(validationContext.DisplayName), validationContext);
            }

            return Alicuotas.Contains(alicuota)
                ? ValidationResult.Success
                : ValidationHelpers.Fail(FormatErrorMessage(validationContext.DisplayName), validationContext);
        }
    }
}
