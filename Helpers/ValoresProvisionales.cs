namespace TheBuryProject.Helpers
{
    /// <summary>
    /// Valores provisionales que el propietario autorizó para la importación de maestros (decisiones DEC-07, DEC-10 y
    /// DEC-11 del 2026-12-23). Cada uno vale solo en su campo: marca un dato pendiente de completar, lo detecta Calidad de
    /// datos y no sirve para las operaciones que exigen el dato real. No se extienden a otros campos ni entidades.
    /// </summary>
    public static class ValoresProvisionales
    {
        /// <summary>CUIT de un proveedor sin CUIT verificable. Varios proveedores pueden tenerlo: no cuenta para la unicidad.</summary>
        public const string CuitProveedor = "00000000000";

        /// <summary>Domicilio de un cliente sin domicilio. No vale como domicilio real (contrato, pagaré, envío).</summary>
        public const string DomicilioCliente = "SIN DOMICILIO";

        /// <summary>Prefijo de un teléfono cuyo código de área no se pudo verificar. No es un código de área real.</summary>
        public const string PrefijoAreaTelefono = "000";

        public static bool EsCuitProvisional(string? cuit) =>
            string.Equals(cuit?.Trim(), CuitProveedor, StringComparison.Ordinal);

        public static bool EsDomicilioProvisional(string? domicilio) =>
            string.Equals(domicilio?.Trim(), DomicilioCliente, StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Código de área del cliente cargado como «000»: pendiente de corregir (el área va en su propio campo desde el
        /// 2026-12-28). Se acepta al cargar y al importar, y lo marca Calidad de datos.
        /// </summary>
        public static bool EsCodigoAreaProvisional(string? codigoArea) =>
            string.Equals(codigoArea?.Trim(), PrefijoAreaTelefono, StringComparison.Ordinal);

        /// <summary>
        /// Formato de antes, con el área dentro del número: un teléfono real nunca empieza con 000 (el acceso internacional
        /// es 00 seguido del código de país).
        /// </summary>
        public static bool TieneAreaProvisional(string? telefono)
        {
            if (string.IsNullOrWhiteSpace(telefono))
                return false;
            var digitos = new string(telefono.Where(char.IsDigit).ToArray());
            return digitos.StartsWith(PrefijoAreaTelefono, StringComparison.Ordinal);
        }

        /// <summary>CUIT para mostrar: «pendiente» si es el provisional; si no, con guiones (20-12345678-9).</summary>
        public static string CuitParaMostrar(string? cuit)
        {
            if (EsCuitProvisional(cuit))
                return "pendiente";
            if (cuit is { Length: 11 } c)
                return $"{c[..2]}-{c[2..10]}-{c[10]}";
            return cuit ?? string.Empty;
        }
    }
}
