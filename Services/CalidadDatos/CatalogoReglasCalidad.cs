using TheBuryProject.Models.Enums;

namespace TheBuryProject.Services.CalidadDatos
{
    /// <summary>
    /// Una regla de Calidad de datos. El código es estable: lo usan las inconsistencias guardadas, el paquete de
    /// importación (inconsistencias/esperadas.csv) y los filtros de los listados.
    /// </summary>
    /// <param name="Restringe">Operaciones que el servidor rechaza mientras la inconsistencia siga (null = ninguna).</param>
    public sealed record ReglaCalidad(
        string Codigo,
        EntidadMaestra Entidad,
        string Campo,
        GravedadInconsistencia Gravedad,
        string Descripcion,
        string AccionSugerida,
        string? Restringe = null,
        bool DeOrigen = false);

    /// <summary>
    /// Catálogo de reglas. Las de origen (<see cref="ReglaCalidad.DeOrigen"/>) solo las marca la importación: siguen abiertas
    /// mientras el campo conserve el valor importado.
    /// </summary>
    public static class CatalogoReglasCalidad
    {
        private const GravedadInconsistencia Bloqueante = GravedadInconsistencia.Bloqueante;
        private const GravedadInconsistencia Advertencia = GravedadInconsistencia.Advertencia;
        private const GravedadInconsistencia Pendiente = GravedadInconsistencia.PendienteCompletar;
        private const GravedadInconsistencia Informativa = GravedadInconsistencia.Informativa;

        public static readonly IReadOnlyList<ReglaCalidad> Todas = new ReglaCalidad[]
        {
            // Clientes
            new("CLI-DOM-PROVISIONAL", EntidadMaestra.Cliente, "Domicilio", Bloqueante,
                "Domicilio provisional «SIN DOMICILIO».", "Cargar el domicilio real.", "Facturación, contrato, pagaré y envío"),
            new("CLI-LOC-FALTANTE", EntidadMaestra.Cliente, "Localidad", Pendiente,
                "Falta la localidad.", "Cargar la localidad.", null),
            new("CLI-PROV-DESCONOCIDA", EntidadMaestra.Cliente, "Provincia", Advertencia,
                "La provincia no es una de la lista.", "Elegir la provincia de la lista."),
            // Las dos de la lista oficial de localidades solo opinan si esa lista ya se descargó para la provincia.
            new("CLI-LOC-ESCRITURA", EntidadMaestra.Cliente, "Localidad", Informativa,
                "La localidad está escrita distinto que en la lista oficial.",
                "Corregirla con «Corregir localidades con la lista oficial» o elegirla en el buscador."),
            new("CLI-LOC-NO-OFICIAL", EntidadMaestra.Cliente, "Localidad", Advertencia,
                "La localidad no figura así en la lista oficial.",
                "Elegir la localidad en el buscador o revisar la provincia."),
            new("CLI-CP-INVALIDO", EntidadMaestra.Cliente, "CodigoPostal", Advertencia,
                "El código postal no tiene un formato válido.", "Corregir el código postal (4 dígitos o CPA)."),
            new("CLI-TEL-FALTANTE", EntidadMaestra.Cliente, "Telefono", Pendiente,
                "Falta el teléfono.", "Cargar un teléfono."),
            new("CLI-TEL-AREA-PROVISIONAL", EntidadMaestra.Cliente, "Telefono", Pendiente,
                "Teléfono con código de área provisional 000: no sirve para comunicarse.", "Cargar el código de área real.",
                "Mensajería"),
            new("CLI-TEL-INVALIDO", EntidadMaestra.Cliente, "Telefono", Advertencia,
                "El teléfono no tiene un formato válido.", "Corregir el teléfono."),
            new("CLI-EMAIL-INVALIDO", EntidadMaestra.Cliente, "Email", Advertencia,
                "El email no tiene un formato válido.", "Corregir el email."),
            new("CLI-IVA-PENDIENTE", EntidadMaestra.Cliente, "CondicionIva", Bloqueante,
                "La condición frente al IVA está pendiente de determinar.", "Elegir la condición frente al IVA.",
                "Facturación"),
            new("CLI-DOC-INVALIDO", EntidadMaestra.Cliente, "NumeroDocumento", Advertencia,
                "El número no cumple el formato de su tipo de documento.", "Corregir el tipo o el número de documento."),
            new("CLI-DOC-POSIBLE-DUPLICADO", EntidadMaestra.Cliente, "NumeroDocumento", Advertencia,
                "Otro cliente tiene el mismo número de persona.", "Revisar si son la misma persona."),
            new("CLI-CUIL-INVALIDO", EntidadMaestra.Cliente, "CuilCuit", Advertencia,
                "El CUIL/CUIT no tiene un dígito verificador o prefijo válido.", "Corregir el CUIL/CUIT."),

            // Proveedores
            new("PRV-CUIT-PROVISIONAL", EntidadMaestra.Proveedor, "Cuit", Pendiente,
                "CUIT provisional 00000000000: no es un CUIT fiscal válido.", "Cargar el CUIT real.",
                "Operaciones que exigen un CUIT fiscal"),
            new("PRV-CUIT-INVALIDO", EntidadMaestra.Proveedor, "Cuit", Advertencia,
                "El CUIT no tiene un dígito verificador válido.", "Corregir el CUIT."),
            new("PRV-RAZON-INVALIDA", EntidadMaestra.Proveedor, "RazonSocial", Advertencia,
                "La razón social parece contener un número de teléfono o documento.", "Revisar la razón social."),
            new("PRV-POSIBLE-DUPLICADO", EntidadMaestra.Proveedor, "RazonSocial", Advertencia,
                "Otro proveedor tiene la misma razón social y alguno de los dos tiene el CUIT provisional.",
                "Revisar si son el mismo proveedor: cargar el CUIT real o diferenciar la razón social."),
            new("PRV-DIR-FALTANTE", EntidadMaestra.Proveedor, "Direccion", Pendiente,
                "Falta la dirección.", "Cargar la dirección."),
            new("PRV-TEL-AREA-PROVISIONAL", EntidadMaestra.Proveedor, "Telefono", Pendiente,
                "Teléfono con código de área provisional 000.", "Cargar el código de área real.", "Mensajería"),
            new("PRV-TEL-INVALIDO", EntidadMaestra.Proveedor, "Telefono", Advertencia,
                "El teléfono no tiene un formato válido.", "Corregir el teléfono."),
            new("PRV-EMAIL-INVALIDO", EntidadMaestra.Proveedor, "Email", Advertencia,
                "El email no tiene un formato válido.", "Corregir el email."),

            // Productos
            new("PRD-COSTO-PENDIENTE", EntidadMaestra.Producto, "PrecioCompra", Pendiente,
                "Sin costo cargado: no entra en márgenes ni en reportes de rentabilidad.", "Cargar el costo con IVA."),
            new("PRD-PRECIO-FALTANTE", EntidadMaestra.Producto, "PrecioVenta", Pendiente,
                "Sin precio de venta.", "Cargar el precio de venta."),
            new("PRD-PRECIO-DESACTUALIZADO", EntidadMaestra.Producto, "PrecioVenta", Advertencia,
                "El precio importado no se actualizaba desde antes de 2025.", "Revisar y actualizar el precio.",
                DeOrigen: true),
            new("PRD-PRECIO-ANOMALO-ORIGEN", EntidadMaestra.Producto, "PrecioVenta", Advertencia,
                "El precio importado era anómalo en el origen (contado mayor que lista, menor que el costo o irrisorio).",
                "Revisar el precio.", DeOrigen: true),
            new("PRD-SUBCAT-FALTANTE", EntidadMaestra.Producto, "SubcategoriaId", Pendiente,
                "El subrubro de origen no existía: el producto quedó sin subcategoría.", "Elegir la subcategoría.",
                DeOrigen: true),
            new("PRD-CODBARRAS-INVALIDO", EntidadMaestra.Producto, "CodigoBarras", Advertencia,
                "El código de barras no es un EAN/UPC válido.", "Corregir el código de barras."),
            new("PRD-CODBARRAS-DUPLICADO", EntidadMaestra.Producto, "CodigoBarras", Advertencia,
                "Otro producto tiene el mismo código de barras.", "Revisar cuál es el correcto."),
            new("PRD-NOMBRE-REPETIDO", EntidadMaestra.Producto, "Nombre", Informativa,
                "Otro producto tiene el mismo nombre.", "Revisar si es el mismo producto o diferenciar el nombre."),

            // Categorías y marcas
            new("CAT-NOMBRE-DUPLICADO", EntidadMaestra.Categoria, "Nombre", Advertencia,
                "Otra categoría con el mismo padre tiene el mismo nombre.", "Revisar si son la misma categoría."),
            new("CAT-PADRE-INACTIVO", EntidadMaestra.Categoria, "ParentId", Advertencia,
                "La categoría está activa pero su categoría padre no.", "Revisar el estado de la categoría o de su padre."),
            new("MAR-NOMBRE-DUPLICADO", EntidadMaestra.Marca, "Nombre", Advertencia,
                "Otra marca con el mismo padre tiene el mismo nombre.", "Revisar si son la misma marca."),
        };

        private static readonly Dictionary<string, ReglaCalidad> PorCodigo =
            Todas.ToDictionary(r => r.Codigo, StringComparer.OrdinalIgnoreCase);

        public static ReglaCalidad? Buscar(string? codigo) =>
            codigo != null && PorCodigo.TryGetValue(codigo.Trim(), out var regla) ? regla : null;

        public static IEnumerable<ReglaCalidad> De(EntidadMaestra entidad) => Todas.Where(r => r.Entidad == entidad);
    }
}
