using TheBuryProject.Helpers;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.CalidadDatos;

namespace TheBuryProject.Services.Planillas
{
    /// <summary>Qué hace una columna de la planilla única con el registro de la fila.</summary>
    public enum PapelColumnaUnica
    {
        /// <summary>El Id del registro: vacío en una fila nueva; con su «Control» firmado, la fila modifica ese registro.</summary>
        Id = 1,
        /// <summary>
        /// La clave natural (código; tipo y número de documento; CUIT real). Sin Id, si ya existe, la fila modifica ese registro; si
        /// no, lo crea. Con Id no se cambia, salvo el CUIT del proveedor (tiene <see cref="ColumnaUnica.Campo"/>).
        /// </summary>
        Clave = 2,
        /// <summary>Se lee al crear y al modificar (al modificar, vacía no cambia).</summary>
        Editable = 3,
        /// <summary>Solo al crear: al modificar no cambia lo que ya existe.</summary>
        SoloAlta = 4,
        /// <summary>Activo o Inactivo: al crear, vacía es Activo; al modificar, vacía no cambia.</summary>
        Estado = 5,
        /// <summary>La firma de la fila (oculta y bloqueada en Excel).</summary>
        Control = 6,
    }

    /// <summary>
    /// Una columna de la planilla única: su papel y las definiciones que la leen, sin copiarlas.
    /// </summary>
    /// <param name="Clave">Nombre interno: la clave de <see cref="ColumnaAlta"/> o de <see cref="CampoCorreccion"/>.</param>
    /// <param name="Alta">Cómo se lee al crear con la planilla de altas (<see cref="AltasPlanilla"/>); null si esa planilla no la
    /// tenía (Id, Estado, Control y las que se suman al crear: código de barras, comisión, empleador, teléfono laboral).</param>
    /// <param name="Campo">Cómo se lee al modificar (<see cref="PlantillaCorreccion"/>); null si no modifica lo que ya existe.</param>
    /// <param name="ObligatoriaAlCrear">Una fila nueva no se crea sin ella (las que tienen valor provisional se completan con él).</param>
    public sealed record ColumnaUnica(
        string Clave, string Encabezado, PapelColumnaUnica Papel, ColumnaAlta? Alta, CampoCorreccion? Campo, bool ObligatoriaAlCrear)
    {
        /// <summary>Al modificar un registro existente, esta columna lo cambia.</summary>
        public bool Modifica => Campo != null;

        /// <summary>La lista de valores válidos (hoja «Listas válidas» y desplegable de Excel), si tiene.</summary>
        public string? Lista => Campo?.Lista ?? Alta?.Lista;
    }

    /// <summary>
    /// «Subir planilla», la planilla única de cada maestro: una fila por registro, que lo modifica si ya existe o lo crea si no (Q-43).
    /// Las columnas salen de la planilla de altas (<see cref="AltasPlanilla.Columnas"/>) y de las que se pueden cambiar
    /// (<see cref="PlantillaCorreccion.CamposDatos"/>, sin «Activo», que reemplaza <see cref="PlantillaCorreccion.CampoEstado"/>),
    /// tomadas por su clave: el mismo objeto define la columna en las tres planillas. El orden es
    /// <c>Id | claves | editables | solo al crear | Estado | Control</c>.
    /// <list type="bullet">
    /// <item>Cliente: clave tipo y número de documento; el CUIL/CUIT, solo al crear.</item>
    /// <item>Proveedor: clave el CUIT real (el provisional no identifica: siempre crea); con Id, el CUIT se corrige.</item>
    /// <item>Producto: clave el código; alícuota, costo, precio de venta y número de serie, solo al crear (el costo y el precio se
    /// cambian con la planilla de precios); el stock nunca.</item>
    /// <item>Categoría: clave el código; la categoría padre, solo al crear. Marca: clave el código.</item>
    /// </list>
    /// </summary>
    public static class PlanillaUnica
    {
        public const string ClaveId = "Id";
        public const string ClaveControl = "Control";

        /// <summary>Los maestros que tienen planilla única, en el orden de una carga inicial.</summary>
        public static IReadOnlyList<EntidadMaestra> Entidades => AltasPlanilla.Entidades;

        private static readonly IReadOnlyDictionary<EntidadMaestra, IReadOnlyList<ColumnaUnica>> PorEntidad =
            AltasPlanilla.Entidades.ToDictionary(e => e, Armar);

        public static IReadOnlyList<ColumnaUnica> Columnas(EntidadMaestra entidad) =>
            PorEntidad.TryGetValue(entidad, out var columnas)
                ? columnas
                : throw new ArgumentOutOfRangeException(nameof(entidad), entidad, "Este maestro no tiene planilla única.");

        /// <summary>Encabezado exacto de la planilla (al subirla, solo vale este).</summary>
        public static IReadOnlyList<string> Encabezados(EntidadMaestra entidad) => Columnas(entidad).Select(c => c.Encabezado).ToList();

        /// <summary>Las claves de las columnas, en el orden de las celdas de una fila.</summary>
        public static IReadOnlyList<string> Claves(EntidadMaestra entidad) => Columnas(entidad).Select(c => c.Clave).ToList();

        /// <summary>
        /// Lo que se puede cambiar de un registro existente, en el orden de las columnas: lo que firma la huella de una fila que
        /// modifica (<see cref="PerfilPlanilla.Campos"/>) y lo que se compara con el registro al subirla.
        /// </summary>
        public static IReadOnlyList<CampoCorreccion> CamposModificables(EntidadMaestra entidad) =>
            Columnas(entidad).Where(c => c.Campo != null).Select(c => c.Campo!).ToList();

        /// <summary>Las claves naturales del maestro, en el orden de sus columnas.</summary>
        public static IReadOnlyList<string> ClavesNaturales(EntidadMaestra entidad) => entidad switch
        {
            EntidadMaestra.Cliente => ["TipoDocumento", "NumeroDocumento"],
            EntidadMaestra.Proveedor => ["Cuit"],
            _ => ["Codigo"],
        };

        /// <summary>
        /// Las columnas para el escritor y el diccionario: Id y Control bloqueados; el resto, libre (también para sumar filas nuevas).
        /// </summary>
        public static IReadOnlyList<ColumnaPlanilla> ColumnasPlanilla(EntidadMaestra entidad) => Columnas(entidad).Select(c => c.Papel switch
        {
            PapelColumnaUnica.Id => new ColumnaPlanilla(c.Encabezado, TipoColumnaPlanilla.Entero, Ayuda: AyudaId),
            PapelColumnaUnica.Control => new ColumnaPlanilla(c.Encabezado, TipoColumnaPlanilla.Control),
            _ => new ColumnaPlanilla(c.Encabezado, c.Alta?.Tipo ?? PlanillaService.TipoColumna(c.Campo!), Editable: true, c.Lista,
                Ayuda(entidad, c)),
        }).ToList();

        /// <summary>El título de la planilla (hoja «Instrucciones»).</summary>
        public static string Titulo(EntidadMaestra entidad) => $"Planilla de {CalidadDatosUi.Plural(entidad).ToLowerInvariant()}: crear o cambiar";

        /// <summary>Qué hacer con la planilla (hoja «Instrucciones»).</summary>
        public static IReadOnlyList<string> Pasos(EntidadMaestra entidad)
        {
            var pasos = new List<string>
            {
                "1. En la hoja «Datos», cada fila es un registro. Con Id, la fila cambia ese registro. Sin Id, si el código, documento o CUIT "
                + "ya está en el ERP, la fila cambia ese registro; si no, lo crea.",
                "2. En un registro que ya existe, una celda vacía no cambia nada. Para crear, las columnas obligatorias lo dicen en «Qué escribir».",
                "3. No agregues, quites ni muevas columnas, y no cambies el Id ni «Control». Para sumar registros, escribilos en filas nuevas, "
                + "con el Id vacío. Podés borrar las filas que no vas a cambiar.",
                "4. Las columnas «solo al crear» no cambian lo que ya existe. El stock nunca se carga con esta planilla.",
                $"5. Guardá el archivo (Excel o CSV) y subilo desde {PlanillasUi.DondeSeImporta(entidad)}. Vas a ver qué se crea y qué "
                + "cambia: se aplica todo junto o nada.",
                "6. Si alguien cambió un registro después de que descargaste la planilla, esa fila no se aplica: descargala de nuevo.",
            };
            pasos.Add(entidad switch
            {
                EntidadMaestra.Proveedor =>
                    $"7. Sin CUIT, el proveedor se crea con el CUIT provisional ({ValoresProvisionales.CuitProveedor}) y Calidad de datos lo marca. "
                    + "El provisional no identifica a ninguno: esa fila siempre crea un proveedor (si la razón social se repite, se avisa).",
                EntidadMaestra.Cliente =>
                    $"7. Sin domicilio, el cliente se crea con «{ValoresProvisionales.DomicilioCliente}»; sin condición frente al IVA, queda "
                    + "«Pendiente de determinar». Calidad de datos los marca para completarlos.",
                EntidadMaestra.Producto =>
                    "7. Categoría, subcategoría, marca y alícuota de IVA van por su código (hoja «Listas válidas»). El costo, el precio y la "
                    + "alícuota se cargan al crear; después se cambian con la planilla de costos y precios. Un producto inactivo se puede crear sin precio.",
                EntidadMaestra.Categoria =>
                    "7. Para crear una subcategoría, escribí en «Categoría padre (código)» el código de su categoría principal (puede estar en otra fila).",
                _ => "7. En «Estado», Inactivo deja de usar el registro: no se borra y se puede volver a habilitar.",
            });
            return pasos;
        }

        private const string AyudaId = "Vacía en una fila nueva: la fila crea el registro. Con Id, la fila modifica ese registro: no lo cambies.";

        private static string Ayuda(EntidadMaestra entidad, ColumnaUnica c)
        {
            var formato = Frase(c.Campo?.Ayuda ?? c.Alta?.Formato ?? string.Empty);
            var obligatoria = c.ObligatoriaAlCrear ? "Obligatoria al crear. " : string.Empty;
            var texto = c.Papel switch
            {
                PapelColumnaUnica.Clave => $"{obligatoria}{Frase(c.Alta!.Formato)} Identifica el registro: si ya existe, la fila lo modifica; si no, lo crea."
                    + (c.Modifica ? " Con Id, se puede corregir." : " Con Id, no se cambia."),
                PapelColumnaUnica.SoloAlta => $"{obligatoria}{Frase(c.Alta!.Formato)} Solo al crear: no cambia lo que ya existe.",
                PapelColumnaUnica.Estado => $"{formato} Al crear, vacía: Activo. Al modificar, vacía: no cambia.",
                _ => $"{obligatoria}{formato} Al modificar, vacía: no cambia.",
            };
            if ((entidad, c.Clave) == (EntidadMaestra.Proveedor, "Cuit"))
                texto += $" El CUIT provisional ({ValoresProvisionales.CuitProveedor}) no identifica a ninguno: esa fila siempre crea un proveedor.";
            if (AltasPlanilla.SeCompletaConProvisional(entidad, c.Clave))
                texto += " Al crear, vacía: se completa con el valor provisional y Calidad de datos lo marca.";
            if ((entidad, c.Clave) == (EntidadMaestra.Producto, "PrecioVenta"))
                texto += " Un producto inactivo se puede crear sin precio.";
            return texto.Trim();
        }

        private static string Frase(string texto) =>
            texto.Length == 0 || texto.EndsWith('.') ? texto : texto + ".";

        private static IReadOnlyList<ColumnaUnica> Armar(EntidadMaestra entidad)
        {
            var plantilla = PlantillaCorreccion.De(entidad);
            var altas = AltasPlanilla.Columnas(entidad);
            var altaPorClave = altas.ToDictionary(c => c.Clave, StringComparer.Ordinal);
            // «Estado» reemplaza a «Activo» de «Cambiar datos».
            var datos = plantilla.CamposDatos.Where(c => c.Clave != "Activo").ToList();
            var datoPorClave = datos.ToDictionary(c => c.Clave, StringComparer.Ordinal);
            var claves = ClavesNaturales(entidad);

            ColumnaUnica Columna(string clave, string encabezado, PapelColumnaUnica papel, ColumnaAlta? alta, CampoCorreccion? campo) =>
                new(clave, encabezado, papel, alta, campo,
                    ObligatoriaAlCrear: alta is { Obligatoria: true } && !AltasPlanilla.SeCompletaConProvisional(entidad, clave));

            var columnas = new List<ColumnaUnica> { Columna(ClaveId, "Id", PapelColumnaUnica.Id, null, null) };
            columnas.AddRange(claves.Select(k => Columna(k, altaPorClave[k].Encabezado, PapelColumnaUnica.Clave, altaPorClave[k], datoPorClave.GetValueOrDefault(k))));
            columnas.AddRange(datos.Where(c => !claves.Contains(c.Clave))
                .Select(c => Columna(c.Clave, c.Encabezado, PapelColumnaUnica.Editable, altaPorClave.GetValueOrDefault(c.Clave), c)));
            columnas.AddRange(altas.Where(a => !claves.Contains(a.Clave) && !datoPorClave.ContainsKey(a.Clave))
                .Select(a => Columna(a.Clave, a.Encabezado, PapelColumnaUnica.SoloAlta, a, null)));
            var estado = plantilla.CampoEstado;
            columnas.Add(Columna(estado.Clave, estado.Encabezado, PapelColumnaUnica.Estado, null, estado));
            columnas.Add(Columna(ClaveControl, PerfilPlanilla.EncabezadoControl, PapelColumnaUnica.Control, null, null));
            return columnas;
        }
    }
}
