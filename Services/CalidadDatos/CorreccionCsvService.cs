using System.Text;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Planillas;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Services.CalidadDatos
{
    public sealed record ArchivoCsv(byte[] Contenido, string Nombre);

    /// <summary>Lo que el usuario puede corregir: el maestro (su permiso de edición) y, en productos, costos y precios.</summary>
    public sealed record PermisosCorreccion(bool EditarEntidad, bool CambiarImportes);

    /// <summary>Detalle guardado en <see cref="ImportacionLoteItem.CambiosJson"/> de una fila de corrección.</summary>
    public sealed record DetalleFilaCorreccion(
        string Nombre,
        IReadOnlyList<CambioCampo> Cambios,
        IReadOnlyList<string> Resuelve,
        IReadOnlyList<string> Aparece);

    /// <summary>
    /// Calidad de datos sobre el motor de planillas (<see cref="PlanillaService"/>, perfil <see cref="PerfilPlanilla.Calidad"/>):
    /// el diagnóstico en CSV (solo lectura), la planilla de corrección de lo filtrado y su reimportación con vista previa.
    /// <list type="bullet">
    /// <item>Cada fila de la planilla lleva una firma (Data Protection) con el maestro, el Id y la huella de los valores
    /// editables: una fila alterada, de otro maestro o de un registro que cambió después no se aplica.</item>
    /// <item>Una celda vacía no cambia nada. Solo hay columnas de datos de contacto, fiscales y de catálogo: nunca el estado
    /// activo, límites, saldos ni permisos. No crea registros.</item>
    /// <item>Cada fila se guarda con el servicio del maestro (<see cref="PlantillaCorreccion"/>), con su control de versión: la
    /// corrección pasa por las mismas reglas que la edición en pantalla, y al guardar se revalidan sus inconsistencias.</item>
    /// </list>
    /// </summary>
    public sealed class CorreccionCsvService
    {
        public const int MaximoFilas = PlanillaService.MaximoFilas;
        public const long MaximoBytes = PerfilPlanilla.MaximoBytesCalidad;
        /// <summary>El diagnóstico es de solo lectura: el tope solo evita una descarga desmedida.</summary>
        public const int MaximoRegistrosDiagnostico = 50_000;
        public const string EncabezadoControl = PerfilPlanilla.EncabezadoControl;

        private static PerfilPlanilla Perfil => PerfilPlanilla.Calidad;

        private readonly CalidadDatosService _calidad;
        private readonly PlanillaService _planillas;

        public CorreccionCsvService(CalidadDatosService calidad, PlanillaService planillas)
        {
            _calidad = calidad;
            _planillas = planillas;
        }

        /// <summary>Encabezado exacto de la planilla de corrección del maestro.</summary>
        public static IReadOnlyList<string> Encabezados(EntidadMaestra entidad) => Perfil.Encabezados(entidad);

        // ---- Descargas ----------------------------------------------------------------------------------------------------

        /// <summary>Diagnóstico de lo filtrado: una fila por dato a completar o revisar. Null si son demasiados registros.</summary>
        public async Task<ArchivoCsv?> ExportarDiagnosticoAsync(FiltroCalidadDatos filtro, CancellationToken ct = default)
        {
            var (total, registros) = await _calidad.TodosAsync(filtro, MaximoRegistrosDiagnostico, ct);
            if (total > MaximoRegistrosDiagnostico)
                return null;

            var sb = new StringBuilder();
            Linea(sb, ["Id", "Código", CalidadDatosUi.Singular(filtro.Entidad), "Documento", "Estado", "Problema", "Importancia",
                PerfilPlanilla.EncabezadoProblemas, "Detalle", "Qué hacer", "Mientras tanto no se puede", "Detectado el", "Resuelto el"]);
            foreach (var r in registros)
                foreach (var i in r.Inconsistencias)
                    Linea(sb, [r.Id.ToString(System.Globalization.CultureInfo.InvariantCulture), r.Codigo ?? string.Empty, r.Nombre,
                        $"{r.TipoDocumento} {r.Documento}".Trim(), r.Activo ? "Activo" : "Inactivo", i.Regla,
                        CalidadDatosUi.Gravedad(i.Gravedad), i.Descripcion, i.Detalle ?? string.Empty, i.AccionSugerida ?? string.Empty,
                        i.Restringe ?? string.Empty, Fecha(i.DetectadaEn), i.ResueltaEn is { } resuelta ? Fecha(resuelta) : string.Empty]);

            return new ArchivoCsv(CsvErp.ConBom(sb.ToString()), NombreArchivo(filtro.Entidad, "datos-a-revisar"));
        }

        /// <summary>
        /// Planilla de corrección de lo filtrado: una fila por registro con sus datos editables y la firma. Devuelve el total y
        /// null si pasa de <see cref="MaximoFilas"/> (no se podría volver a subir entera) o si no hubo turno para armar el Excel
        /// (<see cref="EscritorPlanilla.SinTurno"/>).
        /// </summary>
        public async Task<(ArchivoPlanilla? Archivo, int Total)> ExportarCorreccionAsync(
            FiltroCalidadDatos filtro, FormatoPlanilla formato = FormatoPlanilla.Csv, CancellationToken ct = default)
        {
            var (total, registros) = await _calidad.TodosAsync(filtro, MaximoFilas, ct);
            if (total > MaximoFilas)
                return (null, total);

            var problemas = registros.ToDictionary(r => r.Id, r => CalidadDatosUi.ListaEnFrase(r.Inconsistencias.Select(i => i.Descripcion)));
            var contenido = await _planillas.ArmarAsync(Perfil, filtro.Entidad, registros.Select(r => r.Id).ToList(), problemas, ct);
            return (await EscritorPlanilla.EscribirAsync(formato, $"calidad-{Plural(filtro.Entidad)}-para-corregir", contenido, ct), total);
        }

        // ---- Vista previa, aplicar y descartar ------------------------------------------------------------------------------

        /// <summary>
        /// Lee la planilla (CSV o Excel) y arma la vista previa sin cambiar ningún maestro. Devuelve el Id del lote o el motivo
        /// por el que el archivo no se pudo leer (en ese caso no se guarda nada).
        /// </summary>
        public Task<(int? LoteId, string? Error)> PrepararAsync(
            EntidadMaestra entidad, string? nombreArchivo, Stream contenido, string? usuario, PermisosCorreccion permisos,
            CancellationToken ct = default) =>
            _planillas.PrepararAsync(Perfil, entidad, nombreArchivo, contenido, usuario, permisos, ct);

        /// <summary>Vista previa de la corrección automática de localidades con la lista oficial (no cambia ningún cliente).</summary>
        public Task<(int? LoteId, string? Error)> PrepararCorreccionLocalidadesAsync(
            string? usuario, PermisosCorreccion permisos, CancellationToken ct = default) =>
            _planillas.PrepararCorreccionLocalidadesAsync(usuario, permisos, ct);

        /// <summary>Aplica la vista previa una sola vez y solo quien la preparó.</summary>
        public Task<(ImportacionLote? Lote, string? Error)> AplicarAsync(
            int loteId, string? usuario, PermisosCorreccion permisos, CancellationToken ct = default) =>
            _planillas.AplicarAsync(Perfil, loteId, usuario, permisos, ct);

        /// <summary>Descarta una vista previa sin aplicar. False si no es de este usuario o ya no está pendiente.</summary>
        public Task<bool> DescartarAsync(int loteId, string? usuario, CancellationToken ct = default) =>
            _planillas.DescartarAsync(Perfil, loteId, usuario, ct);

        // ---- Consulta -----------------------------------------------------------------------------------------------------

        /// <summary>El lote con sus filas, si es una corrección de este usuario.</summary>
        public Task<CorreccionCalidadViewModel?> ObtenerAsync(int loteId, string? usuario, CancellationToken ct = default) =>
            _planillas.ObtenerAsync(Perfil, loteId, usuario, ct);

        /// <summary>Últimas correcciones del usuario en ese maestro (para retomarlas o ver su resultado).</summary>
        public Task<IReadOnlyList<ImportacionLote>> UltimasAsync(EntidadMaestra entidad, string? usuario, int cantidad, CancellationToken ct = default) =>
            _planillas.UltimasAsync(Perfil, entidad, usuario, cantidad, ct);

        // ---- Auxiliares ---------------------------------------------------------------------------------------------------

        private static void Linea(StringBuilder sb, IEnumerable<string> celdas) =>
            sb.Append(string.Join(CsvErp.Separador, celdas.Select(CsvErp.Celda))).Append("\r\n");

        private static string Fecha(DateTime utc) => utc.AHoraComercial().ToString("dd/MM/yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture);

        private static string NombreArchivo(EntidadMaestra entidad, string tipo) =>
            $"calidad-{Plural(entidad)}-{tipo}-{DateTime.UtcNow.AHoraComercial():yyyyMMdd-HHmm}.csv";

        private static string Plural(EntidadMaestra entidad) => CalidadDatosUi.Plural(entidad).ToLowerInvariant().Replace('í', 'i');
    }
}
