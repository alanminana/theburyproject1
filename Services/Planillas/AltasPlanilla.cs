using TheBuryProject.Helpers;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.CalidadDatos;

namespace TheBuryProject.Services.Planillas
{
    /// <summary>
    /// Una columna de la planilla de altas. La misma definición arma la plantilla vacía (hoja «Datos», «Instrucciones» y «Listas
    /// válidas»), la lee al subirla y arma el diccionario de columnas (<c>docs/planillas/diccionario-columnas.md</c>).
    /// </summary>
    /// <param name="Clave">Nombre interno (la propiedad del formulario del maestro, salvo las referencias por código).</param>
    /// <param name="Formato">Qué se escribe, en una frase sin punto final.</param>
    /// <param name="Notas">Lo que hay que saber además del formato (puede estar vacío).</param>
    public sealed record ColumnaAlta(
        string Clave,
        string Encabezado,
        bool Obligatoria,
        string Formato,
        string Notas = "",
        TipoColumnaPlanilla Tipo = TipoColumnaPlanilla.Texto,
        string? Lista = null);

    /// <summary>
    /// PLA-003, las planillas de altas: qué columnas tiene la de cada maestro, en orden. Una planilla por maestro; se dan de alta
    /// en este orden (las referencias van por código del ERP): categorías y marcas, proveedores, productos y clientes.
    /// <list type="bullet">
    /// <item>No hay columna «Activo»: todo se crea activo, como en el formulario.</item>
    /// <item>Producto: sin stock (D4, arranca en 0) ni costo de envío, percepciones u otros costos. Categoría, subcategoría, marca
    /// y alícuota de IVA, por su código.</item>
    /// <item>Proveedor: el CUIT tiene que ser real (Q-15). El provisional, solo por su pantalla o la importación inicial.</item>
    /// <item>Cliente: sin límites de crédito ni datos laborales, del cónyuge o del garante (se cargan en su ficha).</item>
    /// </list>
    /// </summary>
    public static class AltasPlanilla
    {
        /// <summary>Columna que se agrega a la planilla con las filas rechazadas. Se puede dejar al volver a subirla: no se lee.</summary>
        public const string EncabezadoCorregir = "Qué hay que corregir";

        public const string ListaTiposDocumento = "Tipos de documento";
        public const string ListaAlicuotas = "Alícuotas de IVA";

        public static readonly IReadOnlyList<EntidadMaestra> Entidades =
            [EntidadMaestra.Categoria, EntidadMaestra.Marca, EntidadMaestra.Proveedor, EntidadMaestra.Producto, EntidadMaestra.Cliente];

        private const string Codigo20 =
            "Hasta 20 letras sin tilde o números; puede llevar espacios simples, punto, guion o guion bajo (por ejemplo CAT-01)";
        private const string Importe = "Importe con hasta 2 decimales, sin separador de miles (por ejemplo 15000 o 15000,50)";

        private static readonly ColumnaAlta[] Categoria =
        [
            new("Codigo", "Código", true, Codigo20, "No se puede repetir: si ya hay una categoría con ese código, la fila no se crea."),
            new("Nombre", "Nombre", true, "Texto de hasta 100 caracteres"),
            new("Descripcion", "Descripción", false, "Texto de hasta 500 caracteres"),
            new("Padre", "Categoría padre (código)", false, "El código de una categoría principal",
                "Vacía: es una categoría principal. Con un código: es una subcategoría de esa categoría, que ya tiene que estar en el ERP "
                + "o en otra fila de esta planilla.", Lista: PlantillaProducto.ListaCategorias),
        ];

        private static readonly ColumnaAlta[] Marca =
        [
            new("Codigo", "Código", true, Codigo20, "No se puede repetir: si ya hay una marca con ese código, la fila no se crea."),
            new("Nombre", "Nombre", true, "Texto de hasta 100 caracteres"),
            new("Descripcion", "Descripción", false, "Texto de hasta 500 caracteres"),
            new("PaisOrigen", "País de origen", false, "Texto de hasta 100 caracteres"),
        ];

        private static readonly ColumnaAlta[] Proveedor =
        [
            new("Cuit", "CUIT", true, "11 números, con o sin guiones",
                "Tiene que ser un CUIT real, con su dígito verificador correcto: el provisional (00000000000) no se acepta en la planilla "
                + "(ese proveedor se da de alta desde su pantalla). No se puede repetir: si ya hay un proveedor con ese CUIT, la fila no se crea."),
            new("RazonSocial", "Razón social", true, "Texto de hasta 200 caracteres"),
            new("NombreFantasia", "Nombre de fantasía", false, "Texto de hasta 200 caracteres"),
            new("Email", "Email", false, "Una dirección de email, de hasta 100 caracteres"),
            new("Telefono", "Teléfono", false, "Con código de área, por ejemplo 011 4567-8900"),
            new("Direccion", "Dirección", false, "Texto de hasta 300 caracteres"),
            new("Ciudad", "Ciudad", false, "Texto de hasta 100 caracteres"),
            new("Provincia", "Provincia", false, "Texto de hasta 100 caracteres, por ejemplo Buenos Aires o Córdoba"),
            new("CodigoPostal", "Código postal", false, "Cuatro números o el código nuevo (por ejemplo B1638)"),
            new("Contacto", "Contacto", false, "El nombre de la persona de contacto, solo letras"),
            new("Aclaraciones", "Aclaraciones", false, "Texto de hasta 2.000 caracteres"),
        ];

        private static readonly ColumnaAlta[] Producto =
        [
            new("Codigo", "Código", true,
                "Hasta 50 letras sin tilde o números; puede llevar espacios simples, punto, guion o guion bajo",
                "No se puede repetir: si ya hay un producto con ese código, la fila no se crea."),
            new("Nombre", "Nombre", true, "Texto de hasta 200 caracteres"),
            new("Descripcion", "Descripción", false, "Texto de hasta 1.000 caracteres"),
            new("Categoria", "Categoría (código)", true, "El código de una categoría principal activa",
                $"Lista «{PlantillaProducto.ListaCategorias}».", Lista: PlantillaProducto.ListaCategorias),
            new("Subcategoria", "Subcategoría (código)", false, "El código de una subcategoría de la categoría de la fila",
                $"Lista «{PlantillaProducto.ListaSubcategorias}».", Lista: PlantillaProducto.ListaSubcategorias),
            new("Marca", "Marca (código)", true, "El código de una marca activa", $"Lista «{PlantillaProducto.ListaMarcas}».",
                Lista: PlantillaProducto.ListaMarcas),
            new("Alicuota", "Alícuota de IVA (código)", true, "El código de una alícuota activa (por ejemplo IVA_21)",
                $"Lista «{ListaAlicuotas}».", Lista: ListaAlicuotas),
            new("CostoConIva", "Costo con IVA", false, Importe,
                "Lo que se le paga al proveedor, con IVA. Vacía: 0 (se carga después con la planilla de precios o en la pantalla del producto).",
                TipoColumnaPlanilla.Numero),
            new("PrecioVenta", "Precio de venta", true, Importe + ", mayor que cero", "El precio de venta base, con IVA.",
                TipoColumnaPlanilla.Numero),
            new("StockMinimo", "Stock mínimo", false, "Un número entre 0 y 999999,99",
                "Vacía: 0. El stock arranca en 0: se carga después con una compra o un ajuste de stock.", TipoColumnaPlanilla.Numero),
            new("RequiereNumeroSerie", "Requiere número de serie", false, "SI o NO", "Vacía: NO.", Lista: PlantillaCorreccion.ListaSiNo),
        ];

        private static readonly ColumnaAlta[] Cliente =
        [
            new("TipoDocumento", "Tipo de documento", true, "Uno de la lista: "
                + string.Join(", ", TiposDocumentoIdentidad.Todos.Select(t => t.Codigo)), $"Lista «{ListaTiposDocumento}».",
                Lista: ListaTiposDocumento),
            new("NumeroDocumento", "Número de documento", true, "Según el tipo: "
                + string.Join("; ", TiposDocumentoIdentidad.Todos.Select(t => $"{t.Abreviatura}, {t.Regla}")),
                "Con o sin puntos. No se puede repetir con su tipo: si ya hay un cliente con ese documento, la fila no se crea."),
            new("CuilCuit", "CUIL/CUIT", false, "11 números con su dígito verificador",
                "Con DNI, LE o LC tiene que contener el número de documento. Con CUIT, CUIL o CDI como tipo de documento, dejala vacía: es el mismo número."),
            new("Apellido", "Apellido", true, "Solo letras, hasta 100 caracteres"),
            new("Nombre", "Nombre", true, "Solo letras, hasta 100 caracteres"),
            new("Domicilio", "Domicilio", true, "Calle y número, hasta 200 caracteres"),
            new("Localidad", "Localidad", false, "Texto de hasta 100 caracteres, como en la lista oficial (por ejemplo San Miguel del Monte)"),
            new("Provincia", "Provincia", false, "Texto de hasta 100 caracteres (por ejemplo Buenos Aires, Ciudad Autónoma de Buenos Aires, Córdoba)"),
            new("CodigoPostal", "Código postal", false, "Cuatro números o el código nuevo (por ejemplo B1638)"),
            new("Telefono", "Teléfono", false, "Con código de área, por ejemplo 011 4567-8900"),
            new("TelefonoAlternativo", "Teléfono alternativo", false, "Con código de área"),
            new("Email", "Email", false, "Una dirección de email, de hasta 100 caracteres"),
            new("CondicionIva", "Condición frente al IVA", true, "Una de la lista: "
                + string.Join(", ", CondicionesIva.Elegibles.Select(CondicionesIva.Texto)), $"Lista «{PlantillaCorreccion.ListaCondicionIva}».",
                Lista: PlantillaCorreccion.ListaCondicionIva),
            new("FechaNacimiento", "Fecha de nacimiento", false, "Día/mes/año, por ejemplo 25/05/1965", "Entre el 01/01/1900 y hoy.",
                TipoColumnaPlanilla.Fecha),
            new("Observaciones", "Observaciones", false, "Texto de hasta 500 caracteres"),
        ];

        public static IReadOnlyList<ColumnaAlta> Columnas(EntidadMaestra entidad) => entidad switch
        {
            EntidadMaestra.Categoria => Categoria,
            EntidadMaestra.Marca => Marca,
            EntidadMaestra.Proveedor => Proveedor,
            EntidadMaestra.Producto => Producto,
            EntidadMaestra.Cliente => Cliente,
            _ => throw new ArgumentOutOfRangeException(nameof(entidad), entidad, null),
        };

        public static IReadOnlyList<string> Encabezados(EntidadMaestra entidad) => Columnas(entidad).Select(c => c.Encabezado).ToList();

        /// <summary>Lo que dice la hoja «Instrucciones» de la columna.</summary>
        public static string Ayuda(ColumnaAlta columna) =>
            $"{(columna.Obligatoria ? "Obligatoria" : "Opcional")}. {columna.Formato}." + (columna.Notas.Length > 0 ? " " + columna.Notas : string.Empty);

        public static string Titulo(EntidadMaestra entidad) => $"Dar de alta {CalidadDatosUi.Plural(entidad).ToLowerInvariant()}";

        public static IReadOnlyList<string> Pasos(EntidadMaestra entidad)
        {
            var pasos = new List<string>
            {
                "1. En la hoja «Datos», escribí un registro por fila, desde la fila 2. No cambies, quites ni muevas los títulos de las columnas.",
                "2. Las columnas obligatorias lo dicen abajo, en «Qué escribir». Las demás se pueden dejar vacías.",
                "3. Esta planilla solo crea registros nuevos: si un código, CUIT o documento ya está en el ERP, esa fila no se crea (para cambiar "
                + "datos de lo que ya existe está «Cambiar datos»).",
                "4. Guardá el archivo (Excel o CSV) y subilo en la misma pantalla. Vas a ver qué se crea y qué hay que corregir: se crea todo junto "
                + "o nada, y se puede deshacer mientras nadie haya usado lo creado.",
            };
            pasos.Add(entidad switch
            {
                EntidadMaestra.Producto =>
                    "5. Categoría, subcategoría, marca y alícuota de IVA van por su código (están en la hoja «Listas válidas»). El stock arranca en 0.",
                EntidadMaestra.Categoria =>
                    "5. Para una subcategoría, escribí en «Categoría padre (código)» el código de su categoría principal (puede estar en otra fila).",
                EntidadMaestra.Proveedor =>
                    "5. El CUIT tiene que ser real: el provisional no se acepta en la planilla. Ese proveedor se da de alta desde su pantalla.",
                EntidadMaestra.Cliente =>
                    "5. Los límites de crédito, los datos laborales y los del cónyuge se cargan después, en la ficha del cliente.",
                _ => "5. La marca se crea activa, como en su pantalla.",
            });
            return pasos;
        }

        /// <summary>
        /// La columna de cada propiedad del formulario del maestro (para ubicar un error de validación en la planilla). Null si la
        /// propiedad no es de ninguna columna.
        /// </summary>
        public static string? ColumnaDe(EntidadMaestra entidad, string propiedad)
        {
            var clave = ClaveDe(entidad, propiedad);
            return Columnas(entidad).FirstOrDefault(c => c.Clave == clave)?.Encabezado;
        }

        /// <summary>La clave de la columna que lee cada propiedad del formulario del maestro (la misma propiedad si no tiene otra).</summary>
        public static string ClaveDe(EntidadMaestra entidad, string propiedad) => (entidad, propiedad) switch
        {
            (EntidadMaestra.Producto, "PrecioCompra" or "PrecioCompraTotalConIva") => "CostoConIva",
            (EntidadMaestra.Producto, "CategoriaId") => "Categoria",
            (EntidadMaestra.Producto, "SubcategoriaId") => "Subcategoria",
            (EntidadMaestra.Producto, "MarcaId") => "Marca",
            (EntidadMaestra.Producto, "AlicuotaIVAId" or "PorcentajeIVA") => "Alicuota",
            (EntidadMaestra.Producto, "Caracteristicas") => "CodigoBarras",
            (EntidadMaestra.Categoria, "ParentId") => "Padre",
            (EntidadMaestra.Cliente, "CuilPrefijo" or "CuilVerificador" or "CuilCuitLibre") => "CuilCuit",
            _ => propiedad,
        };

        /// <summary>
        /// Q-43, planilla única: las columnas obligatorias que tienen un valor provisional (<see cref="ValoresProvisionales"/> y la
        /// condición frente al IVA pendiente). Vacías, al crear se completan con él y la fila lo avisa; Calidad de datos lo marca.
        /// La planilla de altas de antes no las completa: las exige.
        /// </summary>
        public static bool SeCompletaConProvisional(EntidadMaestra entidad, string clave) => (entidad, clave) is
            (EntidadMaestra.Proveedor, "Cuit") or (EntidadMaestra.Cliente, "Domicilio") or (EntidadMaestra.Cliente, "CondicionIva");
    }
}
