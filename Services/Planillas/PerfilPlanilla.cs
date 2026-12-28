using System.Globalization;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.CalidadDatos;

namespace TheBuryProject.Services.Planillas
{
    public enum ModoPlanilla
    {
        /// <summary>Corrección de Calidad de datos: solo los datos a completar o revisar, con la columna que dice qué falta.</summary>
        Calidad = 1,
        /// <summary>«Cambiar datos» de un maestro: los registros filtrados con todas las columnas que se pueden cambiar.</summary>
        Datos = 2,
        /// <summary>
        /// «Subir planilla» de un maestro (la planilla única, <see cref="PlanillaUnica"/>): cada fila modifica un registro (por su Id
        /// firmado o por su clave natural) o crea uno nuevo.
        /// </summary>
        Unica = 3,
    }

    /// <summary>Columna de referencia de una planilla (no se modifica): Id, código, nombre, documento.</summary>
    public sealed record ColumnaIdentificacion(string Encabezado, Func<RegistroCorregible, string> Valor, TipoColumnaPlanilla Tipo = TipoColumnaPlanilla.Texto);

    /// <summary>
    /// Cada tipo de planilla para modificar registros existentes: qué columnas lleva, con qué firma, qué tipo de lote guarda y
    /// cuánto puede pesar el archivo. Comparten el motor (<see cref="PlanillaService"/>): vista previa, firma por fila, guardado
    /// con el servicio de cada maestro y traza en <c>ImportacionLotes</c>. La planilla única (<see cref="Unica"/>) además crea
    /// registros: sus filas sin Id se leen con el alta de cada maestro.
    /// </summary>
    public sealed class PerfilPlanilla
    {
        public const string EncabezadoControl = "Control (no modificar)";
        public const string EncabezadoProblemas = "Qué falta o hay que revisar";
        public const long MaximoBytesCalidad = 2 * 1024 * 1024;
        public const long MaximoBytesDatos = 5 * 1024 * 1024;

        private PerfilPlanilla(ModoPlanilla modo, string propositoFirma, TipoImportacionLote tipoLote, long maximoBytes, IReadOnlyList<EntidadMaestra> entidades)
        {
            Modo = modo;
            PropositoFirma = propositoFirma;
            TipoLote = tipoLote;
            MaximoBytes = maximoBytes;
            Entidades = entidades;
        }

        public ModoPlanilla Modo { get; }
        public string PropositoFirma { get; }
        public TipoImportacionLote TipoLote { get; }
        public long MaximoBytes { get; }
        public IReadOnlyList<EntidadMaestra> Entidades { get; }

        // v2: la firma lleva la huella de los valores editables, no la RowVersion (un movimiento de stock no invalida la fila).
        public static readonly PerfilPlanilla Calidad = new(
            ModoPlanilla.Calidad, "TheBuryProject.CalidadDatos.CorreccionCsv.v2", TipoImportacionLote.Correccion,
            MaximoBytesCalidad, CalidadDatosUi.Entidades);

        public static readonly PerfilPlanilla Datos = new(
            ModoPlanilla.Datos, "TheBuryProject.Planillas.Datos.v1", TipoImportacionLote.Modificacion,
            MaximoBytesDatos, [EntidadMaestra.Cliente, EntidadMaestra.Proveedor, EntidadMaestra.Producto]);

        /// <summary>
        /// «Subir planilla» (la planilla única): los cinco maestros, con sus columnas de <see cref="PlanillaUnica"/>. La firma de
        /// cada fila que modifica identifica el registro por su Id, con la huella de lo que se puede cambiar.
        /// </summary>
        public static readonly PerfilPlanilla Unica = new(
            ModoPlanilla.Unica, "TheBuryProject.Planillas.Unica.v1", TipoImportacionLote.Planilla,
            MaximoBytesDatos, PlanillaUnica.Entidades);

        public static IReadOnlyList<PerfilPlanilla> Todos { get; } = [Calidad, Datos, Unica];

        public string MaximoEnTexto => $"{MaximoBytes / (1024 * 1024)} MB";

        /// <summary>Columnas que se pueden cambiar en esta planilla (en la única, las que modifican un registro existente).</summary>
        public IReadOnlyList<CampoCorreccion> Campos(EntidadMaestra entidad) => Modo switch
        {
            ModoPlanilla.Datos => PlantillaCorreccion.De(entidad).CamposDatos,
            ModoPlanilla.Unica => PlanillaUnica.CamposModificables(entidad),
            _ => PlantillaCorreccion.De(entidad).Campos,
        };

        /// <summary>
        /// Columnas de referencia. En «Cambiar datos» no va el nombre (es una columna que se puede cambiar) ni el estado (lo
        /// reemplaza la columna «Activo»). En la planilla única, solo el Id: las claves (código, documento, CUIT) se escriben
        /// para crear, y el orden de sus columnas lo da <see cref="PlanillaUnica"/>.
        /// </summary>
        public IReadOnlyList<ColumnaIdentificacion> Identificacion(EntidadMaestra entidad)
        {
            var columnas = new List<ColumnaIdentificacion> { new("Id", r => r.Id.ToString(CultureInfo.InvariantCulture), TipoColumnaPlanilla.Entero) };
            if (Modo == ModoPlanilla.Unica)
                return columnas;
            if (entidad is EntidadMaestra.Producto or EntidadMaestra.Categoria or EntidadMaestra.Marca)
                columnas.Add(new("Código", r => r.Codigo ?? string.Empty));
            if (Modo == ModoPlanilla.Calidad)
                columnas.Add(new(CalidadDatosUi.Singular(entidad), r => r.Nombre));
            if (entidad == EntidadMaestra.Cliente)
                columnas.Add(new("Documento", r => r.Documento ?? string.Empty));
            if (Modo == ModoPlanilla.Calidad)
            {
                if (entidad == EntidadMaestra.Producto)
                    columnas.Add(new("Categoría", r => r.Documento ?? string.Empty));
                columnas.Add(new("Estado", r => r.Activo ? "Activo" : "Inactivo"));
            }
            return columnas;
        }

        /// <summary>Encabezado exacto de la planilla del maestro.</summary>
        public IReadOnlyList<string> Encabezados(EntidadMaestra entidad)
        {
            if (Modo == ModoPlanilla.Unica)
                return PlanillaUnica.Encabezados(entidad);
            var encabezados = Identificacion(entidad).Select(c => c.Encabezado).ToList();
            if (Modo == ModoPlanilla.Calidad)
                encabezados.Add(EncabezadoProblemas);
            encabezados.AddRange(Campos(entidad).Select(c => c.Encabezado));
            encabezados.Add(EncabezadoControl);
            return encabezados;
        }

        /// <summary>
        /// Columnas editables de una planilla bajada antes de sumarse <see cref="PlantillaCorreccion.ColumnasNuevas"/> (las de hoy sin
        /// ellas), o null si el maestro no sumó columnas. Con ellas se controla la firma de esa planilla.
        /// </summary>
        public IReadOnlyList<CampoCorreccion>? CamposAnteriores(EntidadMaestra entidad)
        {
            var nuevas = PlantillaCorreccion.De(entidad).ColumnasNuevas;
            var campos = Campos(entidad);
            return campos.Any(c => nuevas.Contains(c.Clave)) ? campos.Where(c => !nuevas.Contains(c.Clave)).ToList() : null;
        }

        /// <summary>Encabezado exacto de la planilla bajada antes de sumarse columnas (el de hoy sin ellas), o null.</summary>
        public IReadOnlyList<string>? EncabezadosAnteriores(EntidadMaestra entidad)
        {
            if (CamposAnteriores(entidad) == null)
                return null;
            var nuevas = PlantillaCorreccion.De(entidad).ColumnasNuevas;
            var quitar = Campos(entidad).Where(c => nuevas.Contains(c.Clave)).Select(c => c.Encabezado).ToHashSet(StringComparer.Ordinal);
            return Encabezados(entidad).Where(e => !quitar.Contains(e)).ToList();
        }

        /// <summary>Si el encabezado es el de esta planilla del maestro, la de hoy o la bajada antes de sumarse columnas.</summary>
        public bool EsEncabezado(EntidadMaestra entidad, IReadOnlyList<string> encabezado) =>
            encabezado.SequenceEqual(Encabezados(entidad), StringComparer.Ordinal)
            || (EncabezadosAnteriores(entidad) is { } anterior && encabezado.SequenceEqual(anterior, StringComparer.Ordinal));

        /// <summary>Columnas con el nombre del registro (para ubicar una fila con error aunque el registro no se encuentre).</summary>
        public IReadOnlyList<string> ColumnasNombre(EntidadMaestra entidad) => Modo == ModoPlanilla.Calidad
            ? [CalidadDatosUi.Singular(entidad)]
            : entidad switch
            {
                EntidadMaestra.Cliente => ["Apellido", "Nombre"],
                EntidadMaestra.Proveedor => ["Razón social"],
                _ => ["Nombre"],
            };

        /// <summary>Dónde se sube una planilla de este tipo (para el aviso cuando se sube en otra pantalla).</summary>
        public string DondeSeSube(EntidadMaestra entidad) => Modo switch
        {
            ModoPlanilla.Calidad => $"Configuración › Calidad de datos, pestaña {CalidadDatosUi.Plural(entidad)}",
            // «Cambiar datos» ya no se sube (Q-43): su lugar es el de la planilla única.
            _ => PlanillasUi.DondeSeImporta(entidad),
        };

        /// <summary>Evento de auditoría al aplicar: módulo y acción.</summary>
        public (string Modulo, string Accion) Auditoria(EntidadMaestra entidad) => Modo == ModoPlanilla.Calidad
            ? ("calidaddatos", "correct")
            : (CalidadDatosUi.PermisoVer(entidad).Modulo, "importar");
    }
}
