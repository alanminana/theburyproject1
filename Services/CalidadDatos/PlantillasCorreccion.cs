using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Validation;
using TheBuryProject.Models.Base;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Planillas;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Services.CalidadDatos
{
    /// <summary>Cómo se compara una celda con el valor guardado.</summary>
    public enum TipoCampoCorreccion
    {
        Texto,
        /// <summary>Sin distinguir mayúsculas.</summary>
        Email,
        /// <summary>
        /// Teléfono, CUIT, código postal o de barras: Excel quita ceros adelante y escribe los números largos en notación
        /// científica. Mismos dígitos (sin ceros adelante) = sin cambio; notación científica = sin cambio, con aviso.
        /// </summary>
        Numero,
        Importe,
        Opcion,
        /// <summary>Cantidad o porcentaje (stock mínimo, comisión): se compara como número, igual que un importe.</summary>
        Cantidad,
        /// <summary>Fecha dd/mm/aaaa.</summary>
        Fecha,
    }

    /// <summary>
    /// Columna que se puede cambiar en una planilla. <paramref name="Lista"/> nombra la lista de valores válidos (hoja «Listas
    /// válidas» y desplegable en Excel); <paramref name="Ayuda"/> es lo que dice la hoja «Instrucciones».
    /// </summary>
    public sealed record CampoCorreccion(
        string Clave, string Encabezado, TipoCampoCorreccion Tipo, bool EsImporte = false, string? Lista = null, string? Ayuda = null);

    /// <summary>Un valor válido de una lista, con el nombre que lo explica (por ejemplo el código de una categoría y su nombre).</summary>
    public sealed record ValorLista(string Valor, string? Detalle = null);

    /// <summary>Cambio de una celda: el texto guardado antes y el normalizado que se guarda.</summary>
    public sealed record CambioCampo(string Clave, string Encabezado, string Antes, string Despues);

    /// <summary>Lo que resultó de leer una celda distinta del valor guardado.</summary>
    public readonly record struct Interpretacion(string? Valor, string? Error, string? Aviso = null)
    {
        public static Interpretacion Ok(string valor) => new(valor, null);
        public static Interpretacion Falla(string error) => new(null, error);
        public static Interpretacion SinCambio(string aviso) => new(null, null, aviso);
    }

    /// <summary>Registro vigente tal como lo muestra el CSV, con la entidad leída sin seguimiento.</summary>
    public sealed class RegistroCorregible
    {
        public required int Id { get; init; }
        public required byte[] Version { get; init; }
        public string? Codigo { get; init; }
        public required string Nombre { get; init; }
        public string? Documento { get; init; }
        public required bool Activo { get; init; }
        /// <summary>Texto de cada campo editable (por <see cref="CampoCorreccion.Clave"/>), como sale en el CSV.</summary>
        public required IReadOnlyDictionary<string, string> Valores { get; init; }
        public required AuditableEntity Entidad { get; init; }
    }

    /// <summary>Datos de referencia de una corrección (se leen una vez por archivo).</summary>
    public sealed class ContextoCorreccion
    {
        /// <summary>Subcategorías vigentes por código: (Id, categoría padre).</summary>
        public Dictionary<string, (int Id, int? PadreId)> SubcategoriaPorCodigo { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<int, string> CodigoCategoriaPorId { get; } = new();
        /// <summary>CUIT reales de los proveedores vigentes, con el proveedor que lo tiene.</summary>
        public Dictionary<string, int> ProveedorPorCuit { get; } = new(StringComparer.Ordinal);
        /// <summary>Categorías principales vigentes por código.</summary>
        public Dictionary<string, (int Id, bool Activo, string Nombre)> CategoriaPorCodigo { get; } = new(StringComparer.OrdinalIgnoreCase);
        /// <summary>Marcas principales vigentes por código.</summary>
        public Dictionary<string, (int Id, bool Activo, string Nombre)> MarcaPorCodigo { get; } = new(StringComparer.OrdinalIgnoreCase);
        /// <summary>Nombre de cada subcategoría por código (para la hoja «Listas válidas»).</summary>
        public Dictionary<string, string> NombreSubcategoria { get; } = new(StringComparer.OrdinalIgnoreCase);
        /// <summary>
        /// Los cambios ya leídos de la fila que se está interpretando (en el orden de las columnas): una columna puede depender
        /// de otra anterior de la misma fila (la subcategoría, de la categoría nueva).
        /// </summary>
        public IReadOnlyList<CambioCampo> CambiosFila { get; set; } = [];

        /// <summary>
        /// Corrección automática con la lista oficial de localidades: guarda solo la ubicación y no cuenta como revisión de los
        /// datos del cliente (no reinicia su aviso periódico).
        /// </summary>
        public bool SoloUbicacion { get; set; }
    }

    /// <summary>
    /// Qué columnas se cambian de cada maestro, cómo se lee cada celda y cómo se guarda. Los valores se validan con los mismos
    /// atributos del formulario de cada maestro (sus ViewModels) y se guardan con su servicio (<c>UpdateAsync</c>): un cambio por
    /// planilla pasa por las mismas reglas que una edición en pantalla. Nunca cambia límites, saldos, stock ni permisos: no son
    /// columnas.
    /// <list type="bullet">
    /// <item><see cref="Campos"/>: la corrección de Calidad de datos (datos de contacto, fiscales y de catálogo; nunca el estado).
    /// Q-11.3: tampoco el costo ni el precio del producto, que se cambian con la planilla de precios
    /// (<c>Services/Planillas/PlanillaService.Precios.cs</c>), con su vista previa, su evento de precios y su
    /// deshacer.</item>
    /// <item><see cref="CamposDatos"/>: la planilla «Cambiar datos», que suma más datos y el estado «Activo». No incluye el
    /// documento ni el CUIL del cliente, el código del producto, la alícuota de IVA ni los precios (D3). Categorías y marcas no
    /// tienen «Cambiar datos»: sus <see cref="CamposDatos"/> son las columnas que modifica la planilla única (Nombre, Descripción
    /// y, en marcas, País de origen).</item>
    /// <item><see cref="CampoEstado"/>: la columna «Estado» de la planilla única (<see cref="Planillas.PlanillaUnica"/>), con su
    /// propia clave: Activo o Inactivo (también SI o NO). Reemplaza a «Activo» en esa planilla; la corrección no la tiene.</item>
    /// </list>
    /// </summary>
    public abstract class PlantillaCorreccion
    {
        public const string SeparadorValores = " | ";
        public const string ListaSiNo = "SI o NO";
        public const string ListaCondicionIva = "Condición frente al IVA";
        public const string ListaEstado = "Activo o Inactivo";
        public const string AyudaActivo = "SI: se puede usar. NO: deja de usarse (no se borra y se puede volver a habilitar).";
        public const string ClaveEstado = "Estado";
        public const string EstadoActivo = "Activo";
        public const string EstadoInactivo = "Inactivo";

        public abstract EntidadMaestra Entidad { get; }
        public abstract IReadOnlyList<CampoCorreccion> Campos { get; }

        /// <summary>Columnas de la planilla «Cambiar datos» (por omisión, las mismas de la corrección).</summary>
        public virtual IReadOnlyList<CampoCorreccion> CamposDatos => Campos;

        /// <summary>
        /// Columnas editables que se sumaron después: una planilla bajada antes no las trae. Se sube igual, como si esas celdas
        /// estuvieran vacías (no cambian nada), y su firma se controla con las columnas que tenía (<c>PlanillaService</c>).
        /// </summary>
        public virtual IReadOnlySet<string> ColumnasNuevas { get; } = new HashSet<string>();

        private static readonly CampoCorreccion EstadoComun = new(ClaveEstado, "Estado", TipoCampoCorreccion.Opcion, Lista: ListaEstado,
            Ayuda: "Activo o Inactivo (también SI o NO). Inactivo deja de usarse: no se borra y se puede volver a habilitar.");

        /// <summary>La columna «Estado» de la planilla única: Activo o Inactivo, también SI o NO (<see cref="LeerEstado"/>).</summary>
        public virtual CampoCorreccion CampoEstado => EstadoComun;

        public abstract Task<Dictionary<int, RegistroCorregible>> CargarAsync(
            AppDbContext db, IReadOnlyCollection<int> ids, CancellationToken ct);

        public virtual Task CargarContextoAsync(AppDbContext db, ContextoCorreccion ctx, CancellationToken ct) => Task.CompletedTask;

        /// <summary>Interpreta una celda que no coincide con el valor guardado (ya sin la neutralización y recortada).</summary>
        public abstract Interpretacion Interpretar(CampoCorreccion campo, string celda, RegistroCorregible actual, ContextoCorreccion ctx);

        /// <summary>
        /// Reglas que dependen de varias columnas de la fila (se controlan después de leer cada celda, en la vista previa y otra
        /// vez al aplicar). Devuelve los errores.
        /// </summary>
        public virtual IEnumerable<string> RevisarFila(RegistroCorregible actual, IReadOnlyList<CambioCampo> cambios, ContextoCorreccion ctx) => [];

        /// <summary>Valores válidos de una lista (<see cref="CampoCorreccion.Lista"/>).</summary>
        public virtual IReadOnlyList<ValorLista> ValoresLista(string lista, ContextoCorreccion ctx) => lista switch
        {
            ListaSiNo => [new("SI"), new("NO")],
            ListaCondicionIva => CondicionesIva.Elegibles.Select(c => new ValorLista(CondicionesIva.Texto(c))).ToList(),
            ListaEstado => [new(EstadoActivo), new(EstadoInactivo)],
            _ => [],
        };

        /// <summary>Asigna los cambios a la entidad (sin seguimiento) de <paramref name="actual"/>.</summary>
        public abstract void Asignar(AuditableEntity entidad, IReadOnlyList<CambioCampo> cambios, ContextoCorreccion ctx);

        /// <summary>Guarda la entidad ya modificada con el servicio del maestro.</summary>
        public abstract Task GuardarAsync(IServiceProvider servicios, AuditableEntity entidad);

        /// <summary>Como <see cref="GuardarAsync(IServiceProvider, AuditableEntity)"/>, con lo que el contexto pida del guardado.</summary>
        public virtual Task GuardarAsync(IServiceProvider servicios, AuditableEntity entidad, ContextoCorreccion ctx) =>
            GuardarAsync(servicios, entidad);

        /// <summary>Lo que las reglas encontrarían en la entidad (para la vista previa).</summary>
        public abstract IEnumerable<HallazgoCalidad> Evaluar(AuditableEntity entidad, ContextoEvaluacion ctx);

        public virtual bool Igual(CampoCorreccion campo, string celda, string actual) => campo.Tipo switch
        {
            TipoCampoCorreccion.Email or TipoCampoCorreccion.Opcion => string.Equals(celda, actual, StringComparison.OrdinalIgnoreCase),
            TipoCampoCorreccion.Numero => MismoNumero(celda, actual, esTelefono: campo.Clave.StartsWith("Telefono", StringComparison.Ordinal)),
            TipoCampoCorreccion.Importe or TipoCampoCorreccion.Cantidad =>
                LeerImporte(celda, out var a) == null && LeerImporte(actual, out var b) == null && a == b,
            TipoCampoCorreccion.Fecha => string.Equals(celda, actual, StringComparison.Ordinal)
                || (LeerFecha(celda) is { } f1 && LeerFecha(actual) is { } f2 && f1 == f2),
            _ => string.Equals(celda, actual, StringComparison.Ordinal),
        };

        public static PlantillaCorreccion De(EntidadMaestra entidad) => entidad switch
        {
            EntidadMaestra.Cliente => Clientes,
            EntidadMaestra.Proveedor => Proveedores,
            EntidadMaestra.Producto => Productos,
            EntidadMaestra.Categoria => Categorias,
            EntidadMaestra.Marca => Marcas,
            _ => throw new ArgumentOutOfRangeException(nameof(entidad), entidad, null)
        };

        private static readonly PlantillaCorreccion Clientes = new PlantillaCliente();
        private static readonly PlantillaCorreccion Proveedores = new PlantillaProveedor();
        private static readonly PlantillaCorreccion Productos = new PlantillaProducto();
        private static readonly PlantillaCorreccion Categorias = new PlantillaCategoria();
        private static readonly PlantillaCorreccion Marcas = new PlantillaMarca();

        // ---- Lectura de celdas -------------------------------------------------------------------------------------------

        private static readonly Regex Cientifica = new(@"^\d+([.,]\d+)?[eE][+-]?\d+$", RegexOptions.CultureInvariant);
        private static readonly Regex SoloNumerico = new(@"^[\d\s\-.()+/]+$", RegexOptions.CultureInvariant);
        private static readonly CultureInfo EsAr = CultureInfo.GetCultureInfo("es-AR");

        public static bool EsNotacionCientifica(string celda) => Cientifica.IsMatch(celda.Trim());

        public static string Digitos(string? texto) => new((texto ?? string.Empty).Where(char.IsDigit).ToArray());

        private static bool MismoNumero(string celda, string actual, bool esTelefono)
        {
            if (string.Equals(celda, actual, StringComparison.OrdinalIgnoreCase))
                return true;
            if (!SoloNumerico.IsMatch(celda) || !SoloNumerico.IsMatch(actual))
                return false;
            var (a, b) = (Digitos(celda), Digitos(actual));
            // Los ceros iniciales que Excel le saca a una celda numérica no son un cambio; pero sacarle el «000» provisional
            // a un teléfono sí lo es (es la corrección que se busca).
            if (esTelefono && ValoresProvisionales.TieneAreaProvisional(actual))
                return a == b;
            return a.Length > 0 && b.Length > 0 && a.TrimStart('0') == b.TrimStart('0');
        }

        /// <summary>
        /// El número de un teléfono del cliente, sin el código de área. Los espacios y guiones no cuentan (se quitan al guardar), ni
        /// los ceros de adelante que Excel le saca a una celda numérica. Sí es un cambio quitarle a lo guardado un separador o un
        /// carácter que no es número (así se corrige) y sacarle el «000» del formato de antes.
        /// </summary>
        protected static bool MismoNumeroSinArea(string celda, string actual)
        {
            if (string.Equals(celda, actual, StringComparison.Ordinal))
                return true;
            var c = TelefonoCliente.QuitarSeparadores(celda);
            if (c == actual)
                return true;
            if (!TelefonoCliente.SoloDigitos(c) || !SoloNumerico.IsMatch(actual))
                return false;
            var b = Digitos(actual);
            if (ValoresProvisionales.TieneAreaProvisional(actual))
                return c == b;
            return b.Length > c.Length && b.TrimStart('0') == c.TrimStart('0') && b.TrimStart('0').Length > 0
                && TelefonoCliente.QuitarSeparadores(actual).All(char.IsAsciiDigit);
        }

        /// <summary>Importe con las mismas reglas que el formulario (DecimalModelBinder): sin ambigüedad de miles.</summary>
        public static string? LeerImporte(string texto, out decimal valor)
        {
            valor = 0m;
            if (DecimalParsingHelper.EsMontoAmbiguo(texto))
                return $"El importe «{texto}» es ambiguo: escribilo sin separador de miles (por ejemplo 1500 o 1500,00) o con ambos (1.500,00).";
            if (!DecimalParsingHelper.TryParseFlexibleDecimal(texto.Replace("$", string.Empty).Trim(), out valor, NumberStyles.Any, allowMixedSeparators: true))
                return $"«{texto}» no es un importe.";
            return null;
        }

        /// <summary>Importe con dos decimales y sin separador de miles (lo lee igual Excel en cualquier configuración).</summary>
        public static string Importe(decimal valor) => valor.ToString("0.00", EsAr);

        /// <summary>Cantidad o porcentaje sin decimales de más (5, 2,5).</summary>
        public static string Cantidad(decimal valor) => valor.ToString("0.##", EsAr);

        public static string SiNo(bool valor) => valor ? "SI" : "NO";

        /// <summary>SI o NO (también Sí, S, 1, Verdadero y sus contrarios).</summary>
        public static bool? LeerSiNo(string celda) => celda.Trim().ToUpperInvariant() switch
        {
            "SI" or "SÍ" or "S" or "1" or "VERDADERO" or "TRUE" => true,
            "NO" or "N" or "0" or "FALSO" or "FALSE" => false,
            _ => null,
        };

        protected static Interpretacion InterpretarSiNo(string celda) =>
            LeerSiNo(celda) is { } valor ? Interpretacion.Ok(SiNo(valor)) : Interpretacion.Falla("Escribí SI o NO.");

        /// <summary>El texto de la columna «Estado»: Activo o Inactivo.</summary>
        public static string Estado(bool activo) => activo ? EstadoActivo : EstadoInactivo;

        /// <summary>Activo o Inactivo (también Activa, Inactiva y lo que acepta <see cref="LeerSiNo"/>: SI, NO, S, N, 1, 0…).</summary>
        public static bool? LeerEstado(string celda) => celda.Trim().ToUpperInvariant() switch
        {
            "ACTIVO" or "ACTIVA" => true,
            "INACTIVO" or "INACTIVA" => false,
            var otro => LeerSiNo(otro),
        };

        public const string MensajeEstadoInvalido = "Escribí Activo o Inactivo (también SI o NO).";

        protected static Interpretacion InterpretarEstado(string celda) =>
            LeerEstado(celda) is { } activo ? Interpretacion.Ok(Estado(activo)) : Interpretacion.Falla(MensajeEstadoInvalido);

        /// <summary>El estado que deja la fila, si cambia la columna «Estado».</summary>
        protected static bool? EstadoNuevo(IReadOnlyList<CambioCampo> cambios) =>
            Cambia(cambios, ClaveEstado) ? LeerEstado(Valor(cambios, ClaveEstado, string.Empty)) : null;

        public static string Fecha(DateTime? fecha) => fecha?.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) ?? string.Empty;

        private static readonly string[] FormatosFecha = ["dd/MM/yyyy", "d/M/yyyy", "dd-MM-yyyy", "d-M-yyyy", "yyyy-MM-dd"];

        public static DateTime? LeerFecha(string celda) =>
            DateTime.TryParseExact(celda.Trim(), FormatosFecha, CultureInfo.InvariantCulture, DateTimeStyles.None, out var fecha)
                ? fecha.Date
                : null;

        /// <summary>Cantidad o porcentaje con los atributos del formulario.</summary>
        protected static Interpretacion Cantidad<TFormulario>(string propiedad, string celda) where TFormulario : new()
        {
            if (LeerImporte(celda, out var valor) is { } error)
                return Interpretacion.Falla(error.Replace("importe", "número", StringComparison.Ordinal));
            return ValidarComo<TFormulario>(propiedad, valor) is { } invalido ? Interpretacion.Falla(invalido) : Interpretacion.Ok(Cantidad(valor));
        }

        /// <summary>Valida un valor con los atributos de la propiedad del formulario (ViewModel) del maestro.</summary>
        protected static string? ValidarComo<TFormulario>(string propiedad, object? valor) where TFormulario : new()
        {
            var resultados = new List<ValidationResult>();
            var contexto = new ValidationContext(new TFormulario()) { MemberName = propiedad };
            return Validator.TryValidateProperty(valor, contexto, resultados)
                ? null
                : resultados.FirstOrDefault()?.ErrorMessage ?? "Valor inválido.";
        }

        protected static Interpretacion Texto<TFormulario>(string propiedad, string celda) where TFormulario : new() =>
            ValidarComo<TFormulario>(propiedad, celda) is { } error ? Interpretacion.Falla(error) : Interpretacion.Ok(celda);

        protected static string Valor(IReadOnlyList<CambioCampo> cambios, string clave, string actual) =>
            cambios.FirstOrDefault(c => c.Clave == clave)?.Despues ?? actual;

        protected static bool Cambia(IReadOnlyList<CambioCampo> cambios, string clave) => cambios.Any(c => c.Clave == clave);

        /// <summary>Un teléfono corregido no puede volver al código de área provisional (DEC-11).</summary>
        protected static Interpretacion Telefono<TFormulario>(string propiedad, string celda) where TFormulario : new() =>
            ValoresProvisionales.TieneAreaProvisional(celda)
                ? Interpretacion.Falla($"El código de área {ValoresProvisionales.PrefijoAreaTelefono} es provisional: escribí el teléfono con su código de área real.")
                : Texto<TFormulario>(propiedad, celda);

        protected static string Texto(string? valor) => valor?.Trim() ?? string.Empty;

        protected static string? Opcional(string valor) => string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();
    }

    internal sealed class PlantillaCliente : PlantillaCorreccion
    {
        private static readonly CampoCorreccion[] CamposCliente =
        {
            new("Domicilio", "Domicilio", TipoCampoCorreccion.Texto),
            new("Localidad", "Localidad", TipoCampoCorreccion.Texto),
            new("Provincia", "Provincia", TipoCampoCorreccion.Texto),
            new("CodigoPostal", "Código postal", TipoCampoCorreccion.Numero),
            new("CodigoArea", "Código de área", TipoCampoCorreccion.Numero, Ayuda: AyudaArea),
            new("Telefono", "Teléfono", TipoCampoCorreccion.Numero, Ayuda: AyudaNumero),
            new("CodigoAreaAlternativo", "Código de área alternativo", TipoCampoCorreccion.Numero, Ayuda: AyudaArea),
            new("TelefonoAlternativo", "Teléfono alternativo", TipoCampoCorreccion.Numero, Ayuda: AyudaNumero),
            new("Email", "Email", TipoCampoCorreccion.Email),
            new("CondicionIva", "Condición frente al IVA", TipoCampoCorreccion.Opcion),
        };

        /// <summary>Columnas que se sumaron el 2026-12-28: una planilla de antes no las trae (<see cref="ColumnasNuevas"/>).</summary>
        public static readonly IReadOnlySet<string> ColumnasArea = new HashSet<string>(StringComparer.Ordinal) { "CodigoArea", "CodigoAreaAlternativo" };

        private const string AyudaArea = "De 2 a 4 números, por ejemplo 11, 221 o 2271. 000 si todavía no se sabe (Calidad de datos lo marca).";
        private const string AyudaNumero = "Sin el código de área: de 6 a 10 números, con el 15 si lo tiene. Los espacios y guiones se quitan solos.";

        private static readonly CampoCorreccion[] DatosCliente =
        {
            new("Apellido", "Apellido", TipoCampoCorreccion.Texto, Ayuda: "Solo letras."),
            new("Nombre", "Nombre", TipoCampoCorreccion.Texto, Ayuda: "Solo letras."),
            new("Domicilio", "Domicilio", TipoCampoCorreccion.Texto, Ayuda: "Calle y número."),
            new("Localidad", "Localidad", TipoCampoCorreccion.Texto, Ayuda: "Como en la lista oficial, por ejemplo San Miguel del Monte."),
            new("Provincia", "Provincia", TipoCampoCorreccion.Texto, Ayuda: "Por ejemplo: Buenos Aires, Ciudad Autónoma de Buenos Aires, Córdoba, Santa Fe."),
            new("CodigoPostal", "Código postal", TipoCampoCorreccion.Numero, Ayuda: "Cuatro números o el código nuevo (por ejemplo B1638)."),
            new("CodigoArea", "Código de área", TipoCampoCorreccion.Numero, Ayuda: AyudaArea),
            new("Telefono", "Teléfono", TipoCampoCorreccion.Numero, Ayuda: AyudaNumero),
            new("CodigoAreaAlternativo", "Código de área alternativo", TipoCampoCorreccion.Numero, Ayuda: AyudaArea),
            new("TelefonoAlternativo", "Teléfono alternativo", TipoCampoCorreccion.Numero, Ayuda: AyudaNumero),
            new("Email", "Email", TipoCampoCorreccion.Email),
            new("CondicionIva", "Condición frente al IVA", TipoCampoCorreccion.Opcion, Lista: ListaCondicionIva,
                Ayuda: $"Una de la lista «{ListaCondicionIva}»."),
            new("FechaNacimiento", "Fecha de nacimiento", TipoCampoCorreccion.Fecha, Ayuda: "Día/mes/año, por ejemplo 25/05/1965."),
            new("Empleador", "Empleador", TipoCampoCorreccion.Texto),
            new("TelefonoLaboral", "Teléfono laboral", TipoCampoCorreccion.Numero),
            new("Observaciones", "Observaciones", TipoCampoCorreccion.Texto, Ayuda: "Hasta 500 caracteres."),
            new("Activo", "Activo", TipoCampoCorreccion.Opcion, Lista: ListaSiNo, Ayuda: AyudaActivo),
        };

        public override EntidadMaestra Entidad => EntidadMaestra.Cliente;
        public override IReadOnlyList<CampoCorreccion> Campos => CamposCliente;
        public override IReadOnlyList<CampoCorreccion> CamposDatos => DatosCliente;
        public override IReadOnlySet<string> ColumnasNuevas => ColumnasArea;

        public override bool Igual(CampoCorreccion campo, string celda, string actual) => campo.Clave is "Telefono" or "TelefonoAlternativo"
            ? MismoNumeroSinArea(celda, actual)
            : base.Igual(campo, celda, actual);

        public override async Task<Dictionary<int, RegistroCorregible>> CargarAsync(
            AppDbContext db, IReadOnlyCollection<int> ids, CancellationToken ct)
        {
            var lista = ids.ToList();
            var clientes = await db.Clientes.AsNoTracking().Where(c => !c.IsDeleted && lista.Contains(c.Id)).ToListAsync(ct);
            return clientes.ToDictionary(c => c.Id, c => new RegistroCorregible
            {
                Id = c.Id,
                Version = c.RowVersion,
                Nombre = $"{c.Apellido}, {c.Nombre}",
                Documento = $"{TiposDocumentoIdentidad.Buscar(c.TipoDocumento)?.Abreviatura ?? c.TipoDocumento} {c.NumeroDocumento}".Trim(),
                Activo = c.Activo,
                Entidad = c,
                Valores = new Dictionary<string, string>
                {
                    ["Domicilio"] = Texto(c.Domicilio),
                    ["Localidad"] = Texto(c.Localidad),
                    ["Provincia"] = Texto(c.Provincia),
                    ["CodigoPostal"] = Texto(c.CodigoPostal),
                    ["CodigoArea"] = Texto(c.CodigoArea),
                    ["Telefono"] = Texto(c.Telefono),
                    ["CodigoAreaAlternativo"] = Texto(c.CodigoAreaAlternativo),
                    ["TelefonoAlternativo"] = Texto(c.TelefonoAlternativo),
                    ["Email"] = Texto(c.Email),
                    ["CondicionIva"] = CondicionesIva.Texto(c.CondicionIva),
                    ["Apellido"] = Texto(c.Apellido),
                    ["Nombre"] = Texto(c.Nombre),
                    ["FechaNacimiento"] = Fecha(c.FechaNacimiento),
                    ["Empleador"] = Texto(c.Empleador),
                    ["TelefonoLaboral"] = Texto(c.TelefonoLaboral),
                    ["Observaciones"] = Texto(c.Observaciones),
                    ["Activo"] = SiNo(c.Activo),
                    [ClaveEstado] = Estado(c.Activo),
                },
            });
        }

        public override Interpretacion Interpretar(CampoCorreccion campo, string celda, RegistroCorregible actual, ContextoCorreccion ctx)
        {
            switch (campo.Clave)
            {
                case "Domicilio":
                    return ValoresProvisionales.EsDomicilioProvisional(celda)
                        ? Interpretacion.Falla($"«{ValoresProvisionales.DomicilioCliente}» es provisional: escribí el domicilio real.")
                        : Texto<ClienteViewModel>(nameof(ClienteViewModel.Domicilio), celda);
                case "CodigoArea":
                case "CodigoAreaAlternativo":
                    return CodigoArea(campo.Clave, celda, actual);
                case "Telefono":
                case "TelefonoAlternativo":
                    return NumeroSinArea(campo.Clave, celda);
                case "TelefonoLaboral":
                    return Telefono<ClienteViewModel>(campo.Clave, celda);
                case "FechaNacimiento":
                    // La misma regla que el formulario (ClienteViewModel.Validate).
                    if (LeerFecha(celda) is not { } fecha)
                        return Interpretacion.Falla($"«{celda}» no es una fecha: escribila como día/mes/año (por ejemplo 25/05/1965).");
                    return fecha < new DateTime(1900, 1, 1) || fecha > DateTime.UtcNow.Date
                        ? Interpretacion.Falla("La fecha de nacimiento debe estar entre el 01/01/1900 y hoy.")
                        : Interpretacion.Ok(Fecha(fecha));
                case "Activo":
                    return InterpretarSiNo(celda);
                case ClaveEstado:
                    return InterpretarEstado(celda);
                case "CondicionIva":
                    var condicion = CondicionesIva.DesdeTexto(celda);
                    return condicion is { } c && CondicionesIva.Elegibles.Contains(c)
                        ? Interpretacion.Ok(CondicionesIva.Texto(c))
                        : Interpretacion.Falla("Escribí una de estas condiciones: "
                            + string.Join(", ", CondicionesIva.Elegibles.Select(CondicionesIva.Texto)) + ".");
                default:
                    return Texto<ClienteViewModel>(campo.Clave, celda);
            }
        }

        // Una celda con solo espacios o guiones no se toma como «borrar»: una celda vacía no cambia nada.
        private const string SoloSeparadores = "Tiene solo espacios o guiones: escribí los números o dejá la celda vacía para no cambiarlo.";

        /// <summary>
        /// El área como texto, sin espacios ni guiones: conserva el «000» y los ceros de adelante (no se convierte a número ni se
        /// completa). Lo que no tenga 2 a 4 números se acepta igual y lo marca Calidad de datos. Lo único que no se acepta es
        /// reemplazar un área real por el «000» provisional.
        /// </summary>
        private static Interpretacion CodigoArea(string clave, string celda, RegistroCorregible actual)
        {
            var area = TelefonoCliente.QuitarSeparadores(celda);
            if (area.Length == 0)
                return Interpretacion.Falla(SoloSeparadores);
            var guardada = actual.Valores.GetValueOrDefault(clave, string.Empty);
            if (ValoresProvisionales.EsCodigoAreaProvisional(area) && guardada.Length > 0 && !ValoresProvisionales.EsCodigoAreaProvisional(guardada))
                return Interpretacion.Falla($"Ya tiene el código de área {guardada}: el {ValoresProvisionales.PrefijoAreaTelefono} provisional no lo reemplaza.");
            return Texto<ClienteViewModel>(clave, area);
        }

        /// <summary>
        /// El número sin el código de área: se quitan los espacios y los guiones (nada más; el 15 y los demás dígitos quedan). Se
        /// controla con el mismo atributo que el formulario: caracteres permitidos y cantidad de dígitos.
        /// </summary>
        private static Interpretacion NumeroSinArea(string clave, string celda)
        {
            var numero = TelefonoCliente.QuitarSeparadores(celda);
            if (numero.Length == 0)
                return Interpretacion.Falla(SoloSeparadores);
            if (ValoresProvisionales.TieneAreaProvisional(numero))
                return Interpretacion.Falla($"El {ValoresProvisionales.PrefijoAreaTelefono} provisional va en la columna del código de área, no en el teléfono.");
            return ValidarComo<ClienteViewModel>(clave, numero) is { } error ? Interpretacion.Falla(error) : Interpretacion.Ok(numero);
        }

        public override void Asignar(AuditableEntity entidad, IReadOnlyList<CambioCampo> cambios, ContextoCorreccion ctx)
        {
            var c = (Cliente)entidad;
            // Solo vienen las celdas que cambian (una celda vacía no cambia nada).
            if (Cambia(cambios, "Domicilio")) c.Domicilio = Valor(cambios, "Domicilio", c.Domicilio);
            if (Cambia(cambios, "Localidad")) c.Localidad = Valor(cambios, "Localidad", string.Empty);
            if (Cambia(cambios, "Provincia")) c.Provincia = Valor(cambios, "Provincia", string.Empty);
            if (Cambia(cambios, "CodigoPostal")) c.CodigoPostal = Valor(cambios, "CodigoPostal", string.Empty);
            if (Cambia(cambios, "CodigoArea")) c.CodigoArea = Opcional(Valor(cambios, "CodigoArea", string.Empty));
            if (Cambia(cambios, "Telefono")) c.Telefono = Valor(cambios, "Telefono", c.Telefono);
            if (Cambia(cambios, "CodigoAreaAlternativo")) c.CodigoAreaAlternativo = Opcional(Valor(cambios, "CodigoAreaAlternativo", string.Empty));
            if (Cambia(cambios, "TelefonoAlternativo")) c.TelefonoAlternativo = Valor(cambios, "TelefonoAlternativo", string.Empty);
            if (Cambia(cambios, "Email")) c.Email = Valor(cambios, "Email", string.Empty);
            if (Cambia(cambios, "CondicionIva") && LeerCondicionIva(Valor(cambios, "CondicionIva", string.Empty)) is { } condicion)
                c.CondicionIva = condicion;
            if (Cambia(cambios, "Apellido")) c.Apellido = Valor(cambios, "Apellido", c.Apellido);
            if (Cambia(cambios, "Nombre")) c.Nombre = Valor(cambios, "Nombre", c.Nombre);
            if (Cambia(cambios, "FechaNacimiento") && LeerFecha(Valor(cambios, "FechaNacimiento", string.Empty)) is { } nacimiento)
                c.FechaNacimiento = nacimiento;
            if (Cambia(cambios, "Empleador")) c.Empleador = Valor(cambios, "Empleador", string.Empty);
            if (Cambia(cambios, "TelefonoLaboral")) c.TelefonoLaboral = Valor(cambios, "TelefonoLaboral", string.Empty);
            if (Cambia(cambios, "Observaciones")) c.Observaciones = Valor(cambios, "Observaciones", string.Empty);
            if (Cambia(cambios, "Activo") && LeerSiNo(Valor(cambios, "Activo", string.Empty)) is { } activo)
                c.Activo = activo;
            if (EstadoNuevo(cambios) is { } estado)
                c.Activo = estado;
        }

        /// <summary>
        /// La condición tal como la muestra la planilla (<see cref="CondicionesIva.Texto"/>). «Pendiente de determinar» solo llega al
        /// deshacer una planilla única (vuelve el provisional que tenía el cliente): la lectura de una celda la rechaza antes
        /// (<see cref="Interpretar"/>).
        /// </summary>
        private static CondicionIvaCliente? LeerCondicionIva(string texto) =>
            CondicionesIva.DesdeTexto(texto)
            ?? (string.Equals(texto.Trim(), CondicionesIva.Texto(CondicionIvaCliente.PendienteDeterminar), StringComparison.OrdinalIgnoreCase)
                ? CondicionIvaCliente.PendienteDeterminar
                : null);

        public override Task GuardarAsync(IServiceProvider servicios, AuditableEntity entidad) =>
            servicios.GetRequiredService<IClienteService>().UpdateAsync((Cliente)entidad);

        public override Task GuardarAsync(IServiceProvider servicios, AuditableEntity entidad, ContextoCorreccion ctx) =>
            ctx.SoloUbicacion
                ? servicios.GetRequiredService<IClienteService>().CorregirUbicacionAsync((Cliente)entidad)
                : GuardarAsync(servicios, entidad);

        public override IEnumerable<HallazgoCalidad> Evaluar(AuditableEntity entidad, ContextoEvaluacion ctx) =>
            EvaluadorCalidad.Cliente((Cliente)entidad, ctx);
    }

    internal sealed class PlantillaProveedor : PlantillaCorreccion
    {
        private static readonly CampoCorreccion[] CamposProveedor =
        {
            new("Cuit", "CUIT", TipoCampoCorreccion.Numero),
            new("RazonSocial", "Razón social", TipoCampoCorreccion.Texto),
            new("Telefono", "Teléfono", TipoCampoCorreccion.Numero),
            new("Email", "Email", TipoCampoCorreccion.Email),
            new("Direccion", "Dirección", TipoCampoCorreccion.Texto),
            new("Ciudad", "Ciudad", TipoCampoCorreccion.Texto),
            new("Provincia", "Provincia", TipoCampoCorreccion.Texto),
            new("CodigoPostal", "Código postal", TipoCampoCorreccion.Numero),
            new("Contacto", "Contacto", TipoCampoCorreccion.Texto),
        };

        private static readonly CampoCorreccion[] DatosProveedor =
        {
            new("Cuit", "CUIT", TipoCampoCorreccion.Numero, Ayuda: "Los 11 números, con o sin guiones (por ejemplo 30-12345678-1). Se controla el dígito verificador y que no lo tenga otro proveedor."),
            new("RazonSocial", "Razón social", TipoCampoCorreccion.Texto),
            new("NombreFantasia", "Nombre de fantasía", TipoCampoCorreccion.Texto),
            new("Telefono", "Teléfono", TipoCampoCorreccion.Numero, Ayuda: "Con código de área, por ejemplo 011 4567-8900."),
            new("Email", "Email", TipoCampoCorreccion.Email),
            new("Direccion", "Dirección", TipoCampoCorreccion.Texto),
            new("Ciudad", "Ciudad", TipoCampoCorreccion.Texto),
            new("Provincia", "Provincia", TipoCampoCorreccion.Texto, Ayuda: "Por ejemplo: Buenos Aires, Ciudad Autónoma de Buenos Aires, Córdoba, Santa Fe."),
            new("CodigoPostal", "Código postal", TipoCampoCorreccion.Numero),
            new("Contacto", "Contacto", TipoCampoCorreccion.Texto, Ayuda: "Nombre de la persona de contacto."),
            new("Aclaraciones", "Aclaraciones", TipoCampoCorreccion.Texto, Ayuda: "Hasta 2.000 caracteres."),
            new("Activo", "Activo", TipoCampoCorreccion.Opcion, Lista: ListaSiNo, Ayuda: AyudaActivo),
        };

        public override EntidadMaestra Entidad => EntidadMaestra.Proveedor;
        public override IReadOnlyList<CampoCorreccion> Campos => CamposProveedor;
        public override IReadOnlyList<CampoCorreccion> CamposDatos => DatosProveedor;

        public override async Task<Dictionary<int, RegistroCorregible>> CargarAsync(
            AppDbContext db, IReadOnlyCollection<int> ids, CancellationToken ct)
        {
            var lista = ids.ToList();
            // Con sus asociaciones vigentes: UpdateAsync reemplaza las asociaciones por las que recibe, igual que el formulario.
            var proveedores = await db.Proveedores.AsNoTracking()
                .Include(p => p.ProveedorProductos.Where(x => !x.IsDeleted))
                .Include(p => p.ProveedorMarcas.Where(x => !x.IsDeleted))
                .Include(p => p.ProveedorCategorias.Where(x => !x.IsDeleted))
                .Where(p => !p.IsDeleted && lista.Contains(p.Id))
                .ToListAsync(ct);
            return proveedores.ToDictionary(p => p.Id, p => new RegistroCorregible
            {
                Id = p.Id,
                Version = p.RowVersion,
                Nombre = p.RazonSocial,
                Documento = "CUIT " + ValoresProvisionales.CuitParaMostrar(p.Cuit),
                Activo = p.Activo,
                Entidad = p,
                Valores = new Dictionary<string, string>
                {
                    // Con guiones: Excel lo deja como texto (sin guiones lo convierte en número).
                    ["Cuit"] = p.Cuit is { Length: 11 } c ? ConGuiones(c) : Texto(p.Cuit),
                    ["RazonSocial"] = Texto(p.RazonSocial),
                    ["Telefono"] = Texto(p.Telefono),
                    ["Email"] = Texto(p.Email),
                    ["Direccion"] = Texto(p.Direccion),
                    ["Ciudad"] = Texto(p.Ciudad),
                    ["Provincia"] = Texto(p.Provincia),
                    ["CodigoPostal"] = Texto(p.CodigoPostal),
                    ["Contacto"] = Texto(p.Contacto),
                    ["NombreFantasia"] = Texto(p.NombreFantasia),
                    ["Aclaraciones"] = Texto(p.Aclaraciones),
                    ["Activo"] = SiNo(p.Activo),
                    [ClaveEstado] = Estado(p.Activo),
                },
            });
        }

        public override async Task CargarContextoAsync(AppDbContext db, ContextoCorreccion ctx, CancellationToken ct)
        {
            var cuits = await db.Proveedores.AsNoTracking()
                .Where(p => !p.IsDeleted && p.Cuit != ValoresProvisionales.CuitProveedor)
                .Select(p => new { p.Id, p.Cuit })
                .ToListAsync(ct);
            foreach (var p in cuits)
                ctx.ProveedorPorCuit.TryAdd(p.Cuit, p.Id);
        }

        private static string ConGuiones(string cuit) => $"{cuit[..2]}-{cuit[2..10]}-{cuit[10]}";

        public override Interpretacion Interpretar(CampoCorreccion campo, string celda, RegistroCorregible actual, ContextoCorreccion ctx)
        {
            switch (campo.Clave)
            {
                case "Cuit":
                    var cuit = Digitos(celda);
                    if (ValidarComo<ProveedorViewModel>(nameof(ProveedorViewModel.Cuit), cuit) is { } error)
                        return Interpretacion.Falla(error);
                    if (ValoresProvisionales.EsCuitProvisional(cuit))
                        return Interpretacion.Falla("El CUIT 00000000000 es provisional: escribí el CUIT real.");
                    if (!EvaluadorCalidad.CuitConVerificadorValido(cuit))
                        return Interpretacion.Falla($"El CUIT {celda} no es válido: el dígito verificador no corresponde.");
                    if (ctx.ProveedorPorCuit.TryGetValue(cuit, out var otro) && otro != actual.Id)
                        return Interpretacion.Falla($"Otro proveedor ya tiene el CUIT {celda}.");
                    // Se muestra igual que en la planilla; al guardar quedan solo los dígitos.
                    return Interpretacion.Ok(ConGuiones(cuit));
                case "Telefono":
                    return Telefono<ProveedorViewModel>(campo.Clave, celda);
                case "Activo":
                    return InterpretarSiNo(celda);
                case ClaveEstado:
                    return InterpretarEstado(celda);
                default:
                    return Texto<ProveedorViewModel>(campo.Clave, celda);
            }
        }

        public override void Asignar(AuditableEntity entidad, IReadOnlyList<CambioCampo> cambios, ContextoCorreccion ctx)
        {
            var p = (Proveedor)entidad;
            if (Cambia(cambios, "Cuit"))
                p.Cuit = Digitos(Valor(cambios, "Cuit", p.Cuit));
            p.RazonSocial = Valor(cambios, "RazonSocial", p.RazonSocial);
            if (Cambia(cambios, "Telefono")) p.Telefono = Valor(cambios, "Telefono", string.Empty);
            if (Cambia(cambios, "Email")) p.Email = Valor(cambios, "Email", string.Empty);
            if (Cambia(cambios, "Direccion")) p.Direccion = Valor(cambios, "Direccion", string.Empty);
            if (Cambia(cambios, "Ciudad")) p.Ciudad = Valor(cambios, "Ciudad", string.Empty);
            if (Cambia(cambios, "Provincia")) p.Provincia = Valor(cambios, "Provincia", string.Empty);
            if (Cambia(cambios, "CodigoPostal")) p.CodigoPostal = Valor(cambios, "CodigoPostal", string.Empty);
            if (Cambia(cambios, "Contacto")) p.Contacto = Valor(cambios, "Contacto", string.Empty);
            if (Cambia(cambios, "NombreFantasia")) p.NombreFantasia = Valor(cambios, "NombreFantasia", string.Empty);
            if (Cambia(cambios, "Aclaraciones")) p.Aclaraciones = Valor(cambios, "Aclaraciones", string.Empty);
            if (Cambia(cambios, "Activo") && LeerSiNo(Valor(cambios, "Activo", string.Empty)) is { } activo)
                p.Activo = activo;
            if (EstadoNuevo(cambios) is { } estado)
                p.Activo = estado;
        }

        public override Task GuardarAsync(IServiceProvider servicios, AuditableEntity entidad) =>
            servicios.GetRequiredService<IProveedorService>().UpdateAsync((Proveedor)entidad);

        public override IEnumerable<HallazgoCalidad> Evaluar(AuditableEntity entidad, ContextoEvaluacion ctx) =>
            EvaluadorCalidad.Proveedor((Proveedor)entidad, ctx);
    }

    internal sealed class PlantillaProducto : PlantillaCorreccion
    {
        // Q-11.3: el costo y el precio de venta salieron de esta corrección; se cambian con la planilla de precios.
        private static readonly CampoCorreccion[] CamposProducto =
        {
            new("Subcategoria", "Subcategoría (código)", TipoCampoCorreccion.Opcion),
            new("CodigoBarras", "Código de barras", TipoCampoCorreccion.Numero),
        };

        public const string ListaCategorias = "Categorías";
        public const string ListaSubcategorias = "Subcategorías";
        public const string ListaMarcas = "Marcas";

        private static readonly CampoCorreccion[] DatosProducto =
        {
            new("Nombre", "Nombre", TipoCampoCorreccion.Texto, Ayuda: "Hasta 200 caracteres."),
            new("Descripcion", "Descripción", TipoCampoCorreccion.Texto, Ayuda: "Hasta 1.000 caracteres."),
            new("Categoria", "Categoría (código)", TipoCampoCorreccion.Opcion, Lista: ListaCategorias,
                Ayuda: $"El código de una categoría de la lista «{ListaCategorias}». Si el producto tiene subcategoría, cambiala también."),
            new("Subcategoria", "Subcategoría (código)", TipoCampoCorreccion.Opcion, Lista: ListaSubcategorias,
                Ayuda: $"El código de una subcategoría de la categoría del producto (lista «{ListaSubcategorias}»)."),
            new("Marca", "Marca (código)", TipoCampoCorreccion.Opcion, Lista: ListaMarcas,
                Ayuda: $"El código de una marca de la lista «{ListaMarcas}»."),
            new("CodigoBarras", "Código de barras", TipoCampoCorreccion.Numero,
                Ayuda: "EAN o UPC con su dígito verificador. Varios, separados por « | »."),
            new("StockMinimo", "Stock mínimo", TipoCampoCorreccion.Cantidad, Ayuda: "Cantidad desde la que avisa que hay poco stock."),
            new("ComisionPorcentaje", "Comisión del vendedor (%)", TipoCampoCorreccion.Cantidad, Ayuda: "Entre 0 y 100."),
            new("Activo", "Activo", TipoCampoCorreccion.Opcion, Lista: ListaSiNo,
                Ayuda: "SI: se vende. NO: deja de venderse (no se borra). Para volver a venderlo necesita un precio de venta."),
        };

        private static readonly CampoCorreccion EstadoProducto = new(ClaveEstado, "Estado", TipoCampoCorreccion.Opcion, Lista: ListaEstado,
            Ayuda: "Activo: se vende. Inactivo: deja de venderse (no se borra). Para venderlo necesita un precio de venta.");

        public override EntidadMaestra Entidad => EntidadMaestra.Producto;
        public override IReadOnlyList<CampoCorreccion> Campos => CamposProducto;
        public override IReadOnlyList<CampoCorreccion> CamposDatos => DatosProducto;
        public override CampoCorreccion CampoEstado => EstadoProducto;

        public override async Task<Dictionary<int, RegistroCorregible>> CargarAsync(
            AppDbContext db, IReadOnlyCollection<int> ids, CancellationToken ct)
        {
            var lista = ids.ToList();
            var productos = await db.Productos.AsNoTracking()
                .Include(p => p.Caracteristicas.Where(c => !c.IsDeleted))
                .Where(p => !p.IsDeleted && lista.Contains(p.Id))
                .ToListAsync(ct);
            var categoriaIds = productos.Select(p => p.CategoriaId)
                .Concat(productos.Where(p => p.SubcategoriaId != null).Select(p => p.SubcategoriaId!.Value))
                .Distinct().ToList();
            var categorias = await db.Categorias.AsNoTracking()
                .Where(c => categoriaIds.Contains(c.Id))
                .Select(c => new { c.Id, c.Codigo, c.Nombre })
                .ToDictionaryAsync(c => c.Id, ct);
            var marcaIds = productos.Select(p => p.MarcaId).Distinct().ToList();
            var marcas = await db.Marcas.AsNoTracking()
                .Where(m => marcaIds.Contains(m.Id))
                .Select(m => new { m.Id, m.Codigo })
                .ToDictionaryAsync(m => m.Id, m => m.Codigo, ct);

            return productos.ToDictionary(p => p.Id, p => new RegistroCorregible
            {
                Id = p.Id,
                Version = p.RowVersion,
                Codigo = p.Codigo,
                Nombre = p.Nombre,
                Documento = categorias.TryGetValue(p.CategoriaId, out var cat) ? $"{cat.Codigo} {cat.Nombre}" : null,
                Activo = p.Activo,
                Entidad = p,
                Valores = new Dictionary<string, string>
                {
                    ["Subcategoria"] = p.SubcategoriaId is { } sub && categorias.TryGetValue(sub, out var s) ? s.Codigo : string.Empty,
                    ["CodigoBarras"] = string.Join(SeparadorValores, CodigosBarras(p)),
                    ["Nombre"] = Texto(p.Nombre),
                    ["Descripcion"] = Texto(p.Descripcion),
                    ["Categoria"] = categorias.TryGetValue(p.CategoriaId, out var principal) ? principal.Codigo : string.Empty,
                    ["Marca"] = marcas.GetValueOrDefault(p.MarcaId) ?? string.Empty,
                    ["StockMinimo"] = Cantidad(p.StockMinimo),
                    ["ComisionPorcentaje"] = Cantidad(p.ComisionPorcentaje),
                    ["Activo"] = SiNo(p.Activo),
                    [ClaveEstado] = Estado(p.Activo),
                },
            });
        }

        public override async Task CargarContextoAsync(AppDbContext db, ContextoCorreccion ctx, CancellationToken ct)
        {
            var categorias = await db.Categorias.AsNoTracking()
                .Where(c => !c.IsDeleted)
                .Select(c => new { c.Id, c.Codigo, c.Nombre, c.ParentId, c.Activo })
                .ToListAsync(ct);
            var codigoPorId = categorias.ToDictionary(c => c.Id, c => c.Codigo.Trim());
            foreach (var c in categorias)
            {
                if (c.ParentId == null)
                {
                    ctx.CategoriaPorCodigo.TryAdd(c.Codigo.Trim(), (c.Id, c.Activo, c.Nombre));
                    continue;
                }
                ctx.SubcategoriaPorCodigo.TryAdd(c.Codigo.Trim(), (c.Id, c.ParentId));
                ctx.NombreSubcategoria.TryAdd(c.Codigo.Trim(),
                    codigoPorId.TryGetValue(c.ParentId.Value, out var padre) ? $"{c.Nombre} (de {padre})" : c.Nombre);
            }
            var marcas = await db.Marcas.AsNoTracking()
                .Where(m => !m.IsDeleted && m.ParentId == null)
                .Select(m => new { m.Id, m.Codigo, m.Nombre, m.Activo })
                .ToListAsync(ct);
            foreach (var m in marcas)
                ctx.MarcaPorCodigo.TryAdd(m.Codigo.Trim(), (m.Id, m.Activo, m.Nombre));
        }

        public override IReadOnlyList<ValorLista> ValoresLista(string lista, ContextoCorreccion ctx) => lista switch
        {
            ListaCategorias => ctx.CategoriaPorCodigo.Where(c => c.Value.Activo).OrderBy(c => c.Key, StringComparer.OrdinalIgnoreCase)
                .Select(c => new ValorLista(c.Key, c.Value.Nombre)).ToList(),
            ListaSubcategorias => ctx.NombreSubcategoria.OrderBy(c => c.Key, StringComparer.OrdinalIgnoreCase)
                .Select(c => new ValorLista(c.Key, c.Value)).ToList(),
            ListaMarcas => ctx.MarcaPorCodigo.Where(m => m.Value.Activo).OrderBy(m => m.Key, StringComparer.OrdinalIgnoreCase)
                .Select(m => new ValorLista(m.Key, m.Value.Nombre)).ToList(),
            _ => base.ValoresLista(lista, ctx),
        };

        /// <summary>La categoría que queda en la fila: la nueva si la fila la cambia.</summary>
        private static int? CategoriaNueva(IReadOnlyList<CambioCampo> cambios, ContextoCorreccion ctx) =>
            cambios.FirstOrDefault(c => c.Clave == "Categoria") is { } cambio && ctx.CategoriaPorCodigo.TryGetValue(cambio.Despues, out var categoria)
                ? categoria.Id
                : null;

        public override IEnumerable<string> RevisarFila(RegistroCorregible actual, IReadOnlyList<CambioCampo> cambios, ContextoCorreccion ctx)
        {
            var p = (Producto)actual.Entidad;
            if (CategoriaNueva(cambios, ctx) is { } categoria && categoria != p.CategoriaId && p.SubcategoriaId != null && !Cambia(cambios, "Subcategoria"))
                yield return "Categoría (código): el producto tiene una subcategoría de la categoría actual. Escribí también una subcategoría "
                             + "de la categoría nueva, o cambiá la categoría desde la pantalla del producto.";
            if (Cambia(cambios, "Marca") && p.SubmarcaId != null)
                yield return "Marca (código): el producto tiene una submarca de la marca actual. Cambiá la marca desde la pantalla del producto.";
            if (Cambia(cambios, "Activo") && LeerSiNo(Valor(cambios, "Activo", string.Empty)) == true && !p.Activo && p.PrecioVenta <= 0)
                yield return "Activo: el producto no tiene precio de venta. Cargale el precio antes de volver a venderlo.";
            if (EstadoNuevo(cambios) == true && !p.Activo && p.PrecioVenta <= 0)
                yield return "Estado: el producto no tiene precio de venta. Cargale el precio antes de volver a venderlo.";
        }

        /// <summary>Los códigos de barras se comparan como conjunto de dígitos (sin ceros adelante, en cualquier orden).</summary>
        public override bool Igual(CampoCorreccion campo, string celda, string actual)
        {
            if (campo.Clave != "CodigoBarras")
                return base.Igual(campo, celda, actual);
            if (string.Equals(celda, actual, StringComparison.Ordinal))
                return true;
            var nuevos = Lista(celda).Select(c => Digitos(c).TrimStart('0')).ToList();
            return nuevos.All(c => c.Length > 0)
                && nuevos.Order().SequenceEqual(Lista(actual).Select(c => Digitos(c).TrimStart('0')).Order());
        }

        public override Interpretacion Interpretar(CampoCorreccion campo, string celda, RegistroCorregible actual, ContextoCorreccion ctx)
        {
            var producto = (Producto)actual.Entidad;
            switch (campo.Clave)
            {
                case "Subcategoria":
                    if (!ctx.SubcategoriaPorCodigo.TryGetValue(celda, out var sub))
                        return Interpretacion.Falla($"No hay una subcategoría con el código «{celda}».");
                    if (sub.PadreId != (CategoriaNueva(ctx.CambiosFila, ctx) ?? producto.CategoriaId))
                        return Interpretacion.Falla($"La subcategoría «{celda}» no es de la categoría del producto.");
                    return Interpretacion.Ok(celda.ToUpperInvariant());
                case "Categoria":
                    if (!ctx.CategoriaPorCodigo.TryGetValue(celda, out var categoria))
                        return Interpretacion.Falla($"No hay una categoría con el código «{celda}» (los códigos están en la hoja «{EscritorPlanilla.HojaListas}» de la planilla de Excel, columna «{ListaCategorias}»).");
                    return categoria.Activo
                        ? Interpretacion.Ok(celda.ToUpperInvariant())
                        : Interpretacion.Falla($"La categoría «{celda}» está inactiva.");
                case "Marca":
                    if (!ctx.MarcaPorCodigo.TryGetValue(celda, out var marca))
                        return Interpretacion.Falla($"No hay una marca con el código «{celda}» (los códigos están en la hoja «{EscritorPlanilla.HojaListas}» de la planilla de Excel, columna «{ListaMarcas}»).");
                    return marca.Activo
                        ? Interpretacion.Ok(celda.ToUpperInvariant())
                        : Interpretacion.Falla($"La marca «{celda}» está inactiva.");
                case "Nombre":
                case "Descripcion":
                    return Texto<ProductoViewModel>(campo.Clave, celda);
                case "StockMinimo":
                case "ComisionPorcentaje":
                    return Cantidad<ProductoViewModel>(campo.Clave, celda);
                case "Activo":
                    return InterpretarSiNo(celda);
                case ClaveEstado:
                    return InterpretarEstado(celda);
                case "CodigoBarras":
                    var (codigos, error) = LeerCodigosBarras(celda);
                    return error != null ? Interpretacion.Falla(error) : Interpretacion.Ok(string.Join(SeparadorValores, codigos));
                default:
                    return Interpretacion.Falla("Columna desconocida.");
            }
        }

        /// <summary>
        /// Los códigos de barras de una celda (varios, separados por «|»): solo los dígitos, sin repetidos, cada uno un EAN o UPC con su
        /// dígito verificador. La misma lectura al modificar y al crear (planilla única).
        /// </summary>
        public static (IReadOnlyList<string> Codigos, string? Error) LeerCodigosBarras(string celda)
        {
            var codigos = Lista(celda).Select(Digitos).ToList();
            var invalidos = codigos.Where(c => !CodigoBarras.EsValido(c)).ToList();
            return invalidos.Count > 0
                ? ([], $"Código de barras inválido: {string.Join(", ", invalidos)} (tiene que ser un EAN o UPC con su dígito verificador).")
                : (codigos.Distinct().ToList(), null);
        }

        public override void Asignar(AuditableEntity entidad, IReadOnlyList<CambioCampo> cambios, ContextoCorreccion ctx)
        {
            var p = (Producto)entidad;
            if (Cambia(cambios, "Subcategoria") && ctx.SubcategoriaPorCodigo.TryGetValue(Valor(cambios, "Subcategoria", string.Empty), out var sub))
                p.SubcategoriaId = sub.Id;
            if (Cambia(cambios, "Nombre")) p.Nombre = Valor(cambios, "Nombre", p.Nombre);
            if (Cambia(cambios, "Descripcion")) p.Descripcion = Valor(cambios, "Descripcion", string.Empty);
            if (CategoriaNueva(cambios, ctx) is { } categoria) p.CategoriaId = categoria;
            if (Cambia(cambios, "Marca") && ctx.MarcaPorCodigo.TryGetValue(Valor(cambios, "Marca", string.Empty), out var marca))
                p.MarcaId = marca.Id;
            if (Cambia(cambios, "StockMinimo") && LeerImporte(Valor(cambios, "StockMinimo", "0"), out var stockMinimo) == null)
                p.StockMinimo = stockMinimo;
            if (Cambia(cambios, "ComisionPorcentaje") && LeerImporte(Valor(cambios, "ComisionPorcentaje", "0"), out var comision) == null)
                p.ComisionPorcentaje = comision;
            if (Cambia(cambios, "Activo") && LeerSiNo(Valor(cambios, "Activo", string.Empty)) is { } activo)
                p.Activo = activo;
            if (EstadoNuevo(cambios) is { } estado)
                p.Activo = estado;
            if (Cambia(cambios, "CodigoBarras"))
            {
                var nuevos = Lista(Valor(cambios, "CodigoBarras", string.Empty)).ToList();
                var otras = p.Caracteristicas.Where(c => !CodigoBarras.EsNombreCaracteristica(c.Nombre)).ToList();
                var existentes = p.Caracteristicas.Where(c => CodigoBarras.EsNombreCaracteristica(c.Nombre)).ToList();
                // Conserva la característica (y su Id) de los códigos que siguen; agrega los nuevos.
                var siguen = existentes.Where(c => nuevos.Contains(Digitos(c.Valor))).ToList();
                var agregados = nuevos.Where(n => siguen.All(c => Digitos(c.Valor) != n))
                    .Select(n => new ProductoCaracteristica { ProductoId = p.Id, Nombre = CodigoBarras.NombreCaracteristica, Valor = n });
                p.Caracteristicas = otras.Concat(siguen).Concat(agregados).ToList();
            }
        }

        public override Task GuardarAsync(IServiceProvider servicios, AuditableEntity entidad) =>
            servicios.GetRequiredService<IProductoService>().UpdateAsync((Producto)entidad);

        public override IEnumerable<HallazgoCalidad> Evaluar(AuditableEntity entidad, ContextoEvaluacion ctx)
        {
            var p = (Producto)entidad;
            var codigos = CodigosBarras(p).ToList();
            if (codigos.Count > 0)
                ctx.CodigosBarrasPorProducto[p.Id] = codigos;
            else
                ctx.CodigosBarrasPorProducto.Remove(p.Id);
            return EvaluadorCalidad.Producto(p, ctx);
        }

        private static IEnumerable<string> CodigosBarras(Producto p) =>
            p.Caracteristicas.Where(c => CodigoBarras.EsNombreCaracteristica(c.Nombre)).Select(c => c.Valor.Trim());

        private static IEnumerable<string> Lista(string texto) =>
            texto.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    internal sealed class PlantillaCategoria : PlantillaCorreccion
    {
        private static readonly CampoCorreccion[] CamposCategoria =
        {
            new("Nombre", "Nombre", TipoCampoCorreccion.Texto),
            new("Descripcion", "Descripción", TipoCampoCorreccion.Texto),
        };

        public override EntidadMaestra Entidad => EntidadMaestra.Categoria;
        public override IReadOnlyList<CampoCorreccion> Campos => CamposCategoria;

        /// <summary>La planilla única modifica lo mismo que la corrección: la categoría padre se elige solo al crear.</summary>
        public override IReadOnlyList<CampoCorreccion> CamposDatos => CamposCategoria;

        public override async Task<Dictionary<int, RegistroCorregible>> CargarAsync(
            AppDbContext db, IReadOnlyCollection<int> ids, CancellationToken ct)
        {
            var lista = ids.ToList();
            var categorias = await db.Categorias.AsNoTracking().Where(c => !c.IsDeleted && lista.Contains(c.Id)).ToListAsync(ct);
            return categorias.ToDictionary(c => c.Id, c => new RegistroCorregible
            {
                Id = c.Id,
                Version = c.RowVersion,
                Codigo = c.Codigo,
                Nombre = c.Nombre,
                Activo = c.Activo,
                Entidad = c,
                Valores = new Dictionary<string, string>
                {
                    ["Nombre"] = Texto(c.Nombre), ["Descripcion"] = Texto(c.Descripcion), [ClaveEstado] = Estado(c.Activo),
                },
            });
        }

        public override Interpretacion Interpretar(CampoCorreccion campo, string celda, RegistroCorregible actual, ContextoCorreccion ctx) =>
            campo.Clave == ClaveEstado ? InterpretarEstado(celda) : Texto<CategoriaViewModel>(campo.Clave, celda);

        public override void Asignar(AuditableEntity entidad, IReadOnlyList<CambioCampo> cambios, ContextoCorreccion ctx)
        {
            var c = (Categoria)entidad;
            c.Nombre = Valor(cambios, "Nombre", c.Nombre);
            if (Cambia(cambios, "Descripcion")) c.Descripcion = Valor(cambios, "Descripcion", string.Empty);
            if (EstadoNuevo(cambios) is { } estado)
                c.Activo = estado;
        }

        public override async Task GuardarAsync(IServiceProvider servicios, AuditableEntity entidad) =>
            await servicios.GetRequiredService<ICategoriaService>().UpdateAsync((Categoria)entidad);

        public override IEnumerable<HallazgoCalidad> Evaluar(AuditableEntity entidad, ContextoEvaluacion ctx) =>
            EvaluadorCalidad.Categoria((Categoria)entidad, ctx);
    }

    internal sealed class PlantillaMarca : PlantillaCorreccion
    {
        private static readonly CampoCorreccion[] CamposMarca =
        {
            new("Nombre", "Nombre", TipoCampoCorreccion.Texto),
            new("Descripcion", "Descripción", TipoCampoCorreccion.Texto),
        };

        /// <summary>La planilla única suma el país de origen (la corrección de Calidad no lo tiene).</summary>
        private static readonly CampoCorreccion[] DatosMarca =
        [
            .. CamposMarca,
            new("PaisOrigen", "País de origen", TipoCampoCorreccion.Texto, Ayuda: "Hasta 100 caracteres."),
        ];

        public override EntidadMaestra Entidad => EntidadMaestra.Marca;
        public override IReadOnlyList<CampoCorreccion> Campos => CamposMarca;
        public override IReadOnlyList<CampoCorreccion> CamposDatos => DatosMarca;

        public override async Task<Dictionary<int, RegistroCorregible>> CargarAsync(
            AppDbContext db, IReadOnlyCollection<int> ids, CancellationToken ct)
        {
            var lista = ids.ToList();
            var marcas = await db.Marcas.AsNoTracking().Where(m => !m.IsDeleted && lista.Contains(m.Id)).ToListAsync(ct);
            return marcas.ToDictionary(m => m.Id, m => new RegistroCorregible
            {
                Id = m.Id,
                Version = m.RowVersion,
                Codigo = m.Codigo,
                Nombre = m.Nombre,
                Activo = m.Activo,
                Entidad = m,
                Valores = new Dictionary<string, string>
                {
                    ["Nombre"] = Texto(m.Nombre), ["Descripcion"] = Texto(m.Descripcion), ["PaisOrigen"] = Texto(m.PaisOrigen),
                    [ClaveEstado] = Estado(m.Activo),
                },
            });
        }

        public override Interpretacion Interpretar(CampoCorreccion campo, string celda, RegistroCorregible actual, ContextoCorreccion ctx) =>
            campo.Clave == ClaveEstado ? InterpretarEstado(celda) : Texto<MarcaViewModel>(campo.Clave, celda);

        public override void Asignar(AuditableEntity entidad, IReadOnlyList<CambioCampo> cambios, ContextoCorreccion ctx)
        {
            var m = (Marca)entidad;
            m.Nombre = Valor(cambios, "Nombre", m.Nombre);
            if (Cambia(cambios, "Descripcion")) m.Descripcion = Valor(cambios, "Descripcion", string.Empty);
            if (Cambia(cambios, "PaisOrigen")) m.PaisOrigen = Valor(cambios, "PaisOrigen", string.Empty);
            if (EstadoNuevo(cambios) is { } estado)
                m.Activo = estado;
        }

        public override async Task GuardarAsync(IServiceProvider servicios, AuditableEntity entidad) =>
            await servicios.GetRequiredService<IMarcaService>().UpdateAsync((Marca)entidad);

        public override IEnumerable<HallazgoCalidad> Evaluar(AuditableEntity entidad, ContextoEvaluacion ctx) =>
            EvaluadorCalidad.Marca((Marca)entidad, ctx);
    }
}
