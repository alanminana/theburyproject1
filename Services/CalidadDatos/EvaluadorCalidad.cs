using System.ComponentModel.DataAnnotations;
using System.Globalization;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Geografia;
using TheBuryProject.Validation;

namespace TheBuryProject.Services.CalidadDatos
{
    /// <summary>Lo que una regla encontró en un registro.</summary>
    public sealed record HallazgoCalidad(string Regla, string Campo, string? Detalle = null);

    /// <summary>
    /// Datos que una regla necesita más allá del propio registro: los conjuntos de duplicados, las características y el
    /// vínculo de origen. Los arma <see cref="RevalidadorCalidad"/> con una consulta por conjunto, no por registro.
    /// </summary>
    public sealed class ContextoEvaluacion
    {
        public Dictionary<int, DatosOrigenRegistro> OrigenPorId { get; } = new();
        public HashSet<int> Duplicados { get; } = new();
        public HashSet<int> CodigoBarrasDuplicado { get; } = new();
        public Dictionary<int, List<string>> CodigosBarrasPorProducto { get; } = new();
        public Dictionary<int, bool> CategoriaActivaPorId { get; } = new();

        /// <summary>Lista oficial de provincias y localidades. Sin ella se usan solo las provincias sembradas.</summary>
        public CatalogoGeografico? Geografia { get; set; }
    }

    /// <summary>
    /// Predicados de las reglas de <see cref="CatalogoReglasCalidad"/>. Reutilizan los validadores del ERP (mismos criterios
    /// que los formularios); no deciden nada que el formulario no decida ya.
    /// </summary>
    public static class EvaluadorCalidad
    {
        private static readonly TelefonoArgentinoAttribute Telefono = new();
        private static readonly CodigoPostalArgentinoAttribute CodigoPostal = new();
        private static readonly EmailAddressAttribute Email = new();

        private static readonly System.Text.RegularExpressions.Regex NumeroLargo =
            new(@"\d{5,}", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

        public static IEnumerable<HallazgoCalidad> Cliente(Cliente c, ContextoEvaluacion ctx)
        {
            if (ValoresProvisionales.EsDomicilioProvisional(c.Domicilio))
                yield return new("CLI-DOM-PROVISIONAL", "Domicilio");
            var geografia = ctx.Geografia ?? CatalogoGeografico.Inicial;
            if (string.IsNullOrWhiteSpace(c.Localidad))
                yield return new("CLI-LOC-FALTANTE", "Localidad");
            if (!string.IsNullOrWhiteSpace(c.Provincia) && geografia.ResolverProvincia(c.Provincia) == null)
                yield return new("CLI-PROV-DESCONOCIDA", "Provincia");
            if (Localidad(geografia.Identificar(c.Localidad, c.Provincia)) is { } localidad)
                yield return localidad;
            if (!string.IsNullOrWhiteSpace(c.CodigoPostal) && !Valido(CodigoPostal, c.CodigoPostal, c))
                yield return new("CLI-CP-INVALIDO", "CodigoPostal");

            if (string.IsNullOrWhiteSpace(c.Telefono) && string.IsNullOrWhiteSpace(c.CodigoArea))
                yield return new("CLI-TEL-FALTANTE", "Telefono");
            foreach (var h in TelefonoDeCliente(c.CodigoArea, c.Telefono, "CodigoArea", "Telefono"))
                yield return h;
            foreach (var h in TelefonoDeCliente(c.CodigoAreaAlternativo, c.TelefonoAlternativo, "CodigoAreaAlternativo", "TelefonoAlternativo"))
                yield return h;

            if (!string.IsNullOrWhiteSpace(c.Email) && !Email.IsValid(c.Email.Trim()))
                yield return new("CLI-EMAIL-INVALIDO", "Email");
            if (c.CondicionIva == CondicionIvaCliente.PendienteDeterminar || !Enum.IsDefined(c.CondicionIva))
                yield return new("CLI-IVA-PENDIENTE", "CondicionIva");
            if (TiposDocumentoIdentidad.Validar(c.TipoDocumento, c.NumeroDocumento) != null)
                yield return new("CLI-DOC-INVALIDO", "NumeroDocumento");
            if (ctx.Duplicados.Contains(c.Id))
                yield return new("CLI-DOC-POSIBLE-DUPLICADO", "NumeroDocumento");

            // El «00» + DNI + «0» con que se guarda un CUIL sin cargar no es un CUIL inválido (CuilHelper.EstaCargado).
            if (CuilHelper.EstaCargado(c.CuilCuit)
                && !CuilCuitArgentinoAttribute.EsValido(new string(c.CuilCuit!.Where(char.IsDigit).ToArray())))
                yield return new("CLI-CUIL-INVALIDO", "CuilCuit");
        }

        public static IEnumerable<HallazgoCalidad> Proveedor(Proveedor p, ContextoEvaluacion ctx)
        {
            if (ValoresProvisionales.EsCuitProvisional(p.Cuit))
                yield return new("PRV-CUIT-PROVISIONAL", "Cuit");
            else if (!CuitConVerificadorValido(p.Cuit))
                yield return new("PRV-CUIT-INVALIDO", "Cuit");

            // Contrato del paquete: un número de 5 dígitos o más seguidos (p. ej. un teléfono pegado al nombre).
            if (NumeroLargo.IsMatch(p.RazonSocial ?? string.Empty))
                yield return new("PRV-RAZON-INVALIDA", "RazonSocial");
            if (ctx.Duplicados.Contains(p.Id))
                yield return new("PRV-POSIBLE-DUPLICADO", "RazonSocial");
            if (string.IsNullOrWhiteSpace(p.Direccion))
                yield return new("PRV-DIR-FALTANTE", "Direccion");
            foreach (var h in Telefonos("PRV", p.Telefono, "Telefono", p))
                yield return h;
            if (!string.IsNullOrWhiteSpace(p.Email) && !Email.IsValid(p.Email.Trim()))
                yield return new("PRV-EMAIL-INVALIDO", "Email");
        }

        public static IEnumerable<HallazgoCalidad> Producto(Producto p, ContextoEvaluacion ctx)
        {
            if (p.PrecioCompra <= 0)
                yield return new("PRD-COSTO-PENDIENTE", "PrecioCompra");
            if (p.PrecioVenta <= 0)
                yield return new("PRD-PRECIO-FALTANTE", "PrecioVenta");

            if (ctx.OrigenPorId.TryGetValue(p.Id, out var origen))
            {
                var precioSinCambios = origen.Importado.TryGetValue("precio_venta", out var importado)
                    && decimal.TryParse(importado, NumberStyles.Number, CultureInfo.InvariantCulture, out var precioImportado)
                    && p.PrecioVenta == precioImportado;
                if (precioSinCambios && origen.Reglas.Contains("PRD-PRECIO-DESACTUALIZADO"))
                    yield return new("PRD-PRECIO-DESACTUALIZADO", "PrecioVenta");
                if (precioSinCambios && origen.Reglas.Contains("PRD-PRECIO-ANOMALO-ORIGEN"))
                    yield return new("PRD-PRECIO-ANOMALO-ORIGEN", "PrecioVenta");
                if (p.SubcategoriaId == null && origen.Reglas.Contains("PRD-SUBCAT-FALTANTE"))
                    yield return new("PRD-SUBCAT-FALTANTE", "SubcategoriaId");
            }

            if (ctx.CodigosBarrasPorProducto.TryGetValue(p.Id, out var codigos))
            {
                if (codigos.Any(cb => !CodigoBarras.EsValido(cb)))
                    yield return new("PRD-CODBARRAS-INVALIDO", "CodigoBarras");
                if (ctx.CodigoBarrasDuplicado.Contains(p.Id))
                    yield return new("PRD-CODBARRAS-DUPLICADO", "CodigoBarras");
            }

            if (ctx.Duplicados.Contains(p.Id))
                yield return new("PRD-NOMBRE-REPETIDO", "Nombre");
        }

        public static IEnumerable<HallazgoCalidad> Categoria(Categoria c, ContextoEvaluacion ctx)
        {
            if (ctx.Duplicados.Contains(c.Id))
                yield return new("CAT-NOMBRE-DUPLICADO", "Nombre");
            if (c.Activo && c.ParentId is { } padre && ctx.CategoriaActivaPorId.TryGetValue(padre, out var padreActivo) && !padreActivo)
                yield return new("CAT-PADRE-INACTIVO", "ParentId");
        }

        public static IEnumerable<HallazgoCalidad> Marca(Marca m, ContextoEvaluacion ctx)
        {
            if (ctx.Duplicados.Contains(m.Id))
                yield return new("MAR-NOMBRE-DUPLICADO", "Nombre");
        }

        /// <summary>El detalle no repite lo cargado (puede ser un dato personal): dice qué hay en la lista oficial.</summary>
        private static HallazgoCalidad? Localidad(IdentificacionLocalidad identificacion) => identificacion.Clasificacion switch
        {
            ClasificacionLocalidad.Escritura =>
                new("CLI-LOC-ESCRITURA", "Localidad", $"En la lista oficial: «{identificacion.Localidad}»."),
            ClasificacionLocalidad.Partido =>
                new("CLI-LOC-NO-OFICIAL", "Localidad", "Es el nombre de un partido o departamento: elegí la localidad."),
            ClasificacionLocalidad.OtraProvincia =>
                new("CLI-LOC-NO-OFICIAL", "Localidad",
                    $"No figura en {identificacion.Provincia}; figura en {identificacion.Detalle}. Revisá la provincia."),
            ClasificacionLocalidad.SinCoincidencia =>
                new("CLI-LOC-NO-OFICIAL", "Localidad", identificacion.Provincia == null
                    ? "No figura en la lista oficial de localidades."
                    : $"No figura en la lista oficial de {identificacion.Provincia}."),
            ClasificacionLocalidad.Ambigua =>
                new("CLI-LOC-NO-OFICIAL", "Localidad", identificacion.Provincia == null
                    ? "Hay localidades con ese nombre en más de una provincia: elegila en el buscador."
                    : "Coincide con más de una localidad: elegila en el buscador."),
            _ => null
        };

        /// <summary>Clave para comparar nombres: sin tildes, mayúsculas y espacios colapsados.</summary>
        public static string TextoComparable(string? texto)
        {
            if (string.IsNullOrWhiteSpace(texto))
                return string.Empty;
            var sb = new System.Text.StringBuilder();
            foreach (var ch in texto.Trim().Normalize(System.Text.NormalizationForm.FormD))
            {
                if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
                    sb.Append(char.ToUpperInvariant(ch));
            }
            return string.Join(' ', sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
        }

        /// <summary>Mismo control que el alta de proveedores: 11 dígitos y verificador correcto (no el prefijo).</summary>
        public static bool CuitConVerificadorValido(string? cuit)
        {
            var digitos = new string((cuit ?? string.Empty).Where(char.IsDigit).ToArray());
            return digitos.Length == 11
                && CuilCuitArgentinoAttribute.CalcularVerificador(digitos[..10]) == digitos[10] - '0';
        }

        /// <summary>
        /// Un teléfono del cliente: código de área y número en campos separados, cada problema por su lado. Los dos vacíos
        /// no son una inconsistencia (que falte el principal lo dice CLI-TEL-FALTANTE). No deduce ni corrige nada.
        /// </summary>
        private static IEnumerable<HallazgoCalidad> TelefonoDeCliente(string? area, string? numero, string campoArea, string campoNumero)
        {
            var a = area?.Trim() ?? string.Empty;
            var n = numero?.Trim() ?? string.Empty;
            if (a.Length == 0 && n.Length == 0)
                yield break;

            if (a.Length == 0)
            {
                // Formato de antes: el «000» provisional dentro del número. Hasta que el área se separe, el número no se
                // revisa (su espacio y su largo incluyen el área): queda una sola inconsistencia, la de siempre.
                if (ValoresProvisionales.TieneAreaProvisional(n))
                {
                    yield return new("CLI-TEL-AREA-PROVISIONAL", campoNumero);
                    yield break;
                }
                yield return new("CLI-TEL-AREA-FALTANTE", campoArea);
            }
            else if (ValoresProvisionales.EsCodigoAreaProvisional(a))
            {
                yield return new("CLI-TEL-AREA-PROVISIONAL", campoArea);
            }
            else
            {
                if (!TelefonoCliente.SoloDigitos(a))
                    yield return new("CLI-TEL-AREA-CARACTERES", campoArea);
                var digitosArea = TelefonoCliente.CantidadDigitos(a);
                if (digitosArea is < TelefonoCliente.AreaMinDigitos or > TelefonoCliente.AreaMaxDigitos)
                    yield return new("CLI-TEL-AREA-LONGITUD", campoArea);
            }

            if (n.Length == 0)
            {
                yield return new("CLI-TEL-NUMERO-FALTANTE", campoNumero);
                yield break;
            }
            var sinSeparadores = TelefonoCliente.QuitarSeparadores(n);
            if (!sinSeparadores.All(char.IsAsciiDigit))
                yield return new("CLI-TEL-CARACTERES", campoNumero);
            if (TelefonoCliente.TieneSeparadores(n))
                yield return new("CLI-TEL-SEPARADORES", campoNumero);
            var digitos = TelefonoCliente.CantidadDigitos(n);
            if (digitos is < TelefonoCliente.NumeroMinDigitos or > TelefonoCliente.NumeroMaxDigitos)
                yield return new("CLI-TEL-LONGITUD", campoNumero);
        }

        private static IEnumerable<HallazgoCalidad> Telefonos(string prefijo, string? telefono, string campo, object entidad)
        {
            if (string.IsNullOrWhiteSpace(telefono))
                yield break;
            if (ValoresProvisionales.TieneAreaProvisional(telefono))
                yield return new($"{prefijo}-TEL-AREA-PROVISIONAL", campo);
            else if (!Valido(Telefono, telefono, entidad))
                yield return new($"{prefijo}-TEL-INVALIDO", campo);
        }

        private static bool Valido(ValidationAttribute atributo, string valor, object entidad) =>
            atributo.GetValidationResult(valor, new ValidationContext(entidad) { MemberName = "Valor", DisplayName = "Valor" })
                == ValidationResult.Success;
    }
}
