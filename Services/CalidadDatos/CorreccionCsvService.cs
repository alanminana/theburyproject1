using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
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
    /// Descarga de Calidad de datos en CSV (diagnóstico de solo lectura y planilla de corrección) y la reimportación de la
    /// planilla: vista previa (lote <see cref="EstadoImportacionLote.Simulado"/>), confirmación y aplicación fila por fila.
    /// <list type="bullet">
    /// <item>Cada fila de la planilla lleva una firma (Data Protection) con el maestro, el Id y la versión (<c>RowVersion</c>) del
    /// registro al descargarla: una fila alterada, de otro maestro o de un registro que cambió después no se aplica.</item>
    /// <item>Una celda vacía no cambia nada. Solo hay columnas de datos de contacto, fiscales y de catálogo: nunca el estado
    /// activo, límites, saldos ni permisos. No crea registros.</item>
    /// <item>Cada fila se guarda con el servicio del maestro (<see cref="PlantillaCorreccion"/>), con su control de versión: la
    /// corrección pasa por las mismas reglas que la edición en pantalla, y al guardar se revalidan sus inconsistencias.</item>
    /// </list>
    /// </summary>
    public sealed class CorreccionCsvService
    {
        public const int MaximoFilas = 5000;
        public const long MaximoBytes = 2 * 1024 * 1024;
        /// <summary>El diagnóstico es de solo lectura: el tope solo evita una descarga desmedida.</summary>
        public const int MaximoRegistrosDiagnostico = 50_000;
        public const string EncabezadoControl = "Control (no modificar)";
        private const int MaximoLargoCelda = 2000;
        // v2: la firma lleva la huella de los valores editables, no la RowVersion (un movimiento de stock no invalida la fila).
        private const string Proposito = "TheBuryProject.CalidadDatos.CorreccionCsv.v2";
        private const int LoteCarga = 1000;
        private const int LargoMensaje = 1000;

        private static readonly JsonSerializerOptions Json = new() { WriteIndented = false };

        private readonly AppDbContext _db;
        private readonly CalidadDatosService _calidad;
        private readonly IDataProtector _firma;
        private readonly IServiceProvider _servicios;
        private readonly ISeguridadAuditoriaService _auditoria;
        private readonly ILogger<CorreccionCsvService> _logger;

        public CorreccionCsvService(
            AppDbContext db, CalidadDatosService calidad, IDataProtectionProvider dataProtection, IServiceProvider servicios,
            ISeguridadAuditoriaService auditoria, ILogger<CorreccionCsvService> logger)
        {
            _db = db;
            _calidad = calidad;
            _firma = dataProtection.CreateProtector(Proposito);
            _servicios = servicios;
            _auditoria = auditoria;
            _logger = logger;
        }

        // ---- Columnas -----------------------------------------------------------------------------------------------------

        private sealed record ColumnaIdentificacion(string Encabezado, Func<RegistroCorregible, string> Valor);

        private static IReadOnlyList<ColumnaIdentificacion> Identificacion(EntidadMaestra entidad)
        {
            var columnas = new List<ColumnaIdentificacion> { new("Id", r => r.Id.ToString(System.Globalization.CultureInfo.InvariantCulture)) };
            if (entidad is EntidadMaestra.Producto or EntidadMaestra.Categoria or EntidadMaestra.Marca)
                columnas.Add(new("Código", r => r.Codigo ?? string.Empty));
            columnas.Add(new(CalidadDatosUi.Singular(entidad), r => r.Nombre));
            if (entidad == EntidadMaestra.Cliente)
                columnas.Add(new("Documento", r => r.Documento ?? string.Empty));
            if (entidad == EntidadMaestra.Producto)
                columnas.Add(new("Categoría", r => r.Documento ?? string.Empty));
            columnas.Add(new("Estado", r => r.Activo ? "Activo" : "Inactivo"));
            return columnas;
        }

        private const string EncabezadoProblemas = "Qué falta o hay que revisar";

        /// <summary>Encabezado exacto de la planilla de corrección del maestro.</summary>
        public static IReadOnlyList<string> Encabezados(EntidadMaestra entidad) =>
            Identificacion(entidad).Select(c => c.Encabezado)
                .Append(EncabezadoProblemas)
                .Concat(PlantillaCorreccion.De(entidad).Campos.Select(c => c.Encabezado))
                .Append(EncabezadoControl)
                .ToList();

        // ---- Descargas ----------------------------------------------------------------------------------------------------

        /// <summary>Diagnóstico de lo filtrado: una fila por dato a completar o revisar. Null si son demasiados registros.</summary>
        public async Task<ArchivoCsv?> ExportarDiagnosticoAsync(FiltroCalidadDatos filtro, CancellationToken ct = default)
        {
            var (total, registros) = await _calidad.TodosAsync(filtro, MaximoRegistrosDiagnostico, ct);
            if (total > MaximoRegistrosDiagnostico)
                return null;

            var sb = new StringBuilder();
            Linea(sb, ["Id", "Código", CalidadDatosUi.Singular(filtro.Entidad), "Documento", "Estado", "Problema", "Importancia",
                EncabezadoProblemas, "Detalle", "Qué hacer", "Mientras tanto no se puede", "Detectado el", "Resuelto el"]);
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
        /// null si pasa de <see cref="MaximoFilas"/> (no se podría volver a subir entera).
        /// </summary>
        public async Task<(ArchivoCsv? Archivo, int Total)> ExportarCorreccionAsync(FiltroCalidadDatos filtro, CancellationToken ct = default)
        {
            var (total, registros) = await _calidad.TodosAsync(filtro, MaximoFilas, ct);
            if (total > MaximoFilas)
                return (null, total);

            var plantilla = PlantillaCorreccion.De(filtro.Entidad);
            var actuales = await CargarAsync(plantilla, registros.Select(r => r.Id).ToList(), ct);
            var identificacion = Identificacion(filtro.Entidad);

            var sb = new StringBuilder();
            Linea(sb, Encabezados(filtro.Entidad));
            foreach (var r in registros)
            {
                if (!actuales.TryGetValue(r.Id, out var actual))
                    continue;
                var celdas = identificacion.Select(c => c.Valor(actual)).ToList();
                celdas.Add(CalidadDatosUi.ListaEnFrase(r.Inconsistencias.Select(i => i.Descripcion)));
                celdas.AddRange(plantilla.Campos.Select(c => actual.Valores[c.Clave]));
                celdas.Add(Firmar(filtro.Entidad, plantilla, actual));
                Linea(sb, celdas);
            }

            return (new ArchivoCsv(CsvErp.ConBom(sb.ToString()), NombreArchivo(filtro.Entidad, "para-corregir")), total);
        }

        // ---- Vista previa ---------------------------------------------------------------------------------------------------

        /// <summary>
        /// Lee la planilla y arma la vista previa sin cambiar ningún maestro: guarda el lote en estado
        /// <see cref="EstadoImportacionLote.Simulado"/> con una fila por renglón. Devuelve el Id del lote o el motivo por el que
        /// el archivo no se pudo leer (en ese caso no se guarda nada).
        /// </summary>
        public async Task<(int? LoteId, string? Error)> PrepararAsync(
            EntidadMaestra entidad, string? nombreArchivo, Stream contenido, string? usuario, PermisosCorreccion permisos,
            CancellationToken ct = default)
        {
            if (!permisos.EditarEntidad)
                return (null, $"Tu rol no permite editar {CalidadDatosUi.Plural(entidad).ToLowerInvariant()}.");

            var bytes = await LeerHastaAsync(contenido, MaximoBytes, ct);
            if (bytes == null)
                return (null, "El archivo pasa de 2 MB. Descargá una planilla más chica (filtrá antes) y volvé a subirla.");

            List<string[]> filas;
            var (texto, esAnsi) = Decodificar(bytes);
            try
            {
                filas = CsvErp.Leer(new StringReader(texto))
                    .Select(RecortarVacias)
                    .Where(f => f.Length > 0)
                    .ToList();
            }
            catch (FormatException)
            {
                return (null, "El archivo no se pudo leer: tiene una celda con comillas sin cerrar. Guardalo de nuevo como CSV.");
            }

            if (filas.Count == 0)
                return (null, "El archivo está vacío.");

            var encabezado = filas[0].Select(c => c.Trim()).ToList();
            var esperado = Encabezados(entidad);
            if (!encabezado.SequenceEqual(esperado, StringComparer.Ordinal))
            {
                var otro = CalidadDatosUi.Entidades
                    .Where(e => e != entidad && encabezado.SequenceEqual(Encabezados(e), StringComparer.Ordinal))
                    .Cast<EntidadMaestra?>()
                    .FirstOrDefault();
                return (null, otro is { } deOtro
                    ? $"Esta planilla es de {CalidadDatosUi.Plural(deOtro).ToLowerInvariant()}: subila desde la pestaña {CalidadDatosUi.Plural(deOtro)}."
                    : "Las columnas no coinciden con la planilla descargada. Descargala de nuevo y no agregues, quites ni muevas columnas "
                      + "(guardala como CSV separado por punto y coma).");
            }

            var datos = filas.Skip(1).ToList();
            if (datos.Count == 0)
                return (null, "La planilla no tiene filas.");
            if (datos.Count > MaximoFilas)
                return (null, $"La planilla tiene {datos.Count:N0} filas; el máximo es {MaximoFilas:N0}. Filtrá antes de descargarla.");

            var plantilla = PlantillaCorreccion.De(entidad);
            var ctx = new ContextoCorreccion();
            await plantilla.CargarContextoAsync(_db, ctx, ct);

            var filasLeidas = datos.Select((celdas, i) => LeerFila(entidad, esperado.Count, i + 2, celdas)).ToList();

            // Un registro una sola vez: dos filas del mismo registro no se aplican (no se sabe cuál vale).
            foreach (var grupo in filasLeidas.Where(f => f.Id != null).GroupBy(f => f.Id!.Value).Where(g => g.Count() > 1))
            {
                var numeros = string.Join(", ", grupo.Select(f => f.Numero));
                foreach (var f in grupo)
                    f.Errores.Add($"El registro está más de una vez en la planilla (filas {numeros}).");
            }

            var ids = filasLeidas.Where(f => f.Id != null).Select(f => f.Id!.Value).Distinct().ToList();
            var actuales = await CargarAsync(plantilla, ids, ct);

            var items = new List<ImportacionLoteItem>();
            var nuevosCuit = new Dictionary<string, List<FilaLeida>>(StringComparer.Ordinal);
            foreach (var fila in filasLeidas)
            {
                if (fila.Id is not { } id || fila.Errores.Count > 0)
                    continue;
                if (!actuales.TryGetValue(id, out var actual))
                {
                    fila.Accion = AccionImportacionItem.NoEncontrado;
                    fila.Errores.Add("El registro ya no existe o fue dado de baja.");
                    continue;
                }
                fila.Nombre = actual.Nombre;
                if (!Huella(plantilla, actual).AsSpan().SequenceEqual(fila.Version))
                {
                    fila.Accion = AccionImportacionItem.ConflictoVersion;
                    fila.Errores.Add("Se modificó después de descargar la planilla: descargala de nuevo y volvé a cargar este cambio.");
                    continue;
                }

                var desde = Identificacion(entidad).Count + 1;
                for (var k = 0; k < plantilla.Campos.Count; k++)
                {
                    var campo = plantilla.Campos[k];
                    var celda = (CsvErp.QuitarNeutralizacion(fila.Celdas[desde + k]) ?? string.Empty).Trim();
                    if (celda.Length == 0)
                        continue;
                    var valorActual = actual.Valores[campo.Clave];
                    // Guardada por Excel en ANSI, una celda que nadie tocó vuelve con «?» en lugar de lo que no entra en 1252.
                    if (esAnsi && celda == ComoAnsi(valorActual).Trim())
                        continue;
                    if (campo.Tipo == TipoCampoCorreccion.Numero && PlantillaCorreccion.EsNotacionCientifica(celda))
                    {
                        fila.Avisos.Add($"{campo.Encabezado}: la planilla lo trae como número en notación científica («{celda}»), así que se dejó como estaba.");
                        continue;
                    }
                    if (plantilla.Igual(campo, celda, valorActual))
                        continue;

                    var leido = plantilla.Interpretar(campo, celda, actual, ctx);
                    if (leido.Error != null)
                    {
                        fila.Errores.Add($"{campo.Encabezado}: {leido.Error}");
                        continue;
                    }
                    if (leido.Aviso != null)
                        fila.Avisos.Add($"{campo.Encabezado}: {leido.Aviso}");
                    if (leido.Valor == null || plantilla.Igual(campo, leido.Valor, valorActual))
                        continue;
                    if (campo.EsImporte && !permisos.CambiarImportes)
                    {
                        fila.Errores.Add($"{campo.Encabezado}: tu rol no permite cambiar costos ni precios (permiso «Aplicar cambio» de Precios).");
                        continue;
                    }
                    fila.Cambios.Add(new CambioCampo(campo.Clave, campo.Encabezado, valorActual, leido.Valor));
                    if (campo.Clave == "Cuit")
                    {
                        if (!nuevosCuit.TryGetValue(leido.Valor, out var conEseCuit))
                            nuevosCuit[leido.Valor] = conEseCuit = new List<FilaLeida>();
                        conEseCuit.Add(fila);
                    }
                }
            }

            foreach (var (cuit, conEseCuit) in nuevosCuit.Where(p => p.Value.Count > 1))
                foreach (var f in conEseCuit)
                    f.Errores.Add($"CUIT: el mismo CUIT ({ValoresProvisionales.CuitParaMostrar(cuit)}) está en las filas {string.Join(", ", conEseCuit.Select(x => x.Numero))}.");

            var aModificar = filasLeidas.Where(f => f.Errores.Count == 0 && f.Cambios.Count > 0).ToList();
            await PreverAsync(entidad, plantilla, ctx, actuales, aModificar, ct);

            foreach (var fila in filasLeidas)
            {
                var accion = fila.Errores.Count > 0
                    ? fila.Accion ?? AccionImportacionItem.Error
                    : fila.Cambios.Count > 0 ? AccionImportacionItem.Modificar : AccionImportacionItem.SinCambios;
                items.Add(new ImportacionLoteItem
                {
                    Fila = fila.Numero,
                    EntidadTipo = entidad,
                    EntidadId = fila.Id,
                    Accion = accion,
                    Mensaje = Mensaje(fila.Errores.Concat(fila.Avisos)),
                    CambiosJson = JsonSerializer.Serialize(
                        new DetalleFilaCorreccion(fila.Nombre ?? string.Empty, accion == AccionImportacionItem.Modificar ? fila.Cambios : [],
                            fila.Resuelve, fila.Aparece), Json),
                    VersionEsperada = fila.Version.Length > 0 ? fila.Version : null,
                });
            }

            var ahora = DateTime.UtcNow;
            var lote = new ImportacionLote
            {
                Tipo = TipoImportacionLote.Correccion,
                Estado = EstadoImportacionLote.Simulado,
                Entidad = entidad,
                ArchivoNombre = Recortar(Path.GetFileName(nombreArchivo ?? string.Empty), 260),
                ArchivoHash = Convert.ToHexStringLower(SHA256.HashData(bytes)),
                Usuario = usuario,
                Inicio = ahora,
                Fin = ahora,
                TotalFilas = items.Count,
                Modificados = items.Count(i => i.Accion == AccionImportacionItem.Modificar),
                SinCambios = items.Count(i => i.Accion == AccionImportacionItem.SinCambios),
                Conflictos = items.Count(i => i.Accion is AccionImportacionItem.ConflictoVersion or AccionImportacionItem.NoEncontrado),
                Errores = items.Count(i => i.Accion == AccionImportacionItem.Error),
                Items = items,
            };
            _db.ImportacionLotes.Add(lote);
            await _db.SaveChangesAsync(ct);
            _logger.LogInformation(
                "Vista previa de corrección {LoteId} ({Entidad}): {Filas} filas, {Modificar} a modificar, {Errores} con error, {Conflictos} con conflicto",
                lote.Id, entidad, lote.TotalFilas, lote.Modificados, lote.Errores, lote.Conflictos);
            return (lote.Id, null);
        }

        /// <summary>Con los cambios aplicados en memoria, qué datos a completar se resolverían y cuáles aparecerían.</summary>
        private async Task PreverAsync(
            EntidadMaestra entidad, PlantillaCorreccion plantilla, ContextoCorreccion ctx,
            IReadOnlyDictionary<int, RegistroCorregible> actuales, IReadOnlyList<FilaLeida> filas, CancellationToken ct)
        {
            if (filas.Count == 0)
                return;
            var ids = filas.Select(f => f.Id!.Value).ToList();
            var abiertas = new Dictionary<int, HashSet<string>>();
            foreach (var tanda in ids.Chunk(LoteCarga))
            {
                var lista = await _db.InconsistenciasDatos.AsNoTracking()
                    .Where(i => i.EntidadTipo == entidad && i.Estado == EstadoInconsistencia.Abierta && tanda.Contains(i.EntidadId))
                    .Select(i => new { i.EntidadId, i.Regla })
                    .ToListAsync(ct);
                foreach (var i in lista)
                {
                    if (!abiertas.TryGetValue(i.EntidadId, out var reglas))
                        abiertas[i.EntidadId] = reglas = new HashSet<string>(StringComparer.Ordinal);
                    reglas.Add(i.Regla);
                }
            }

            var evaluacion = new ContextoEvaluacion();
            await RevalidadorCalidad.CargarContextoAsync(_db, entidad, ids.ToHashSet(), evaluacion, ct);
            foreach (var fila in filas)
            {
                var actual = actuales[fila.Id!.Value];
                plantilla.Asignar(actual.Entidad, fila.Cambios, ctx);
                var despues = plantilla.Evaluar(actual.Entidad, evaluacion).Select(h => h.Regla).ToHashSet(StringComparer.Ordinal);
                var antes = abiertas.GetValueOrDefault(actual.Id) ?? [];
                fila.Resuelve.AddRange(antes.Where(r => !despues.Contains(r)).Order(StringComparer.Ordinal));
                fila.Aparece.AddRange(despues.Where(r => !antes.Contains(r)).Order(StringComparer.Ordinal));
            }
        }

        // ---- Aplicar y descartar ------------------------------------------------------------------------------------------

        /// <summary>
        /// Aplica la vista previa: una sola vez (el lote pasa de Simulado a En curso de forma atómica) y solo quien la preparó.
        /// Cada fila vuelve a controlar la versión del registro y se guarda con el servicio del maestro; una fila que falla no
        /// frena a las demás. Devuelve el resultado o el motivo por el que no se aplicó nada.
        /// </summary>
        public async Task<(ImportacionLote? Lote, string? Error)> AplicarAsync(
            int loteId, string? usuario, PermisosCorreccion permisos, CancellationToken ct = default)
        {
            var lote = await BuscarLoteAsync(loteId, usuario, ct);
            if (lote?.Entidad is not { } entidad)
                return (null, "No se encontró la vista previa.");
            if (!permisos.EditarEntidad)
                return (null, $"Tu rol no permite editar {CalidadDatosUi.Plural(entidad).ToLowerInvariant()}.");

            var tomado = await _db.ImportacionLotes
                .Where(l => l.Id == loteId && l.Estado == EstadoImportacionLote.Simulado)
                .ExecuteUpdateAsync(s => s.SetProperty(l => l.Estado, EstadoImportacionLote.EnCurso), ct);
            if (tomado == 0)
                return (null, "Esta vista previa ya se aplicó o se descartó.");

            // Tomado el lote, se termina aunque se cierre la pestaña: los servicios no se cancelan a mitad de una fila y un
            // corte acá dejaría filas guardadas sin marcar o el lote «aplicándose» para siempre.
            var sinCorte = CancellationToken.None;
            var plantilla = PlantillaCorreccion.De(entidad);
            var filas = await _db.ImportacionLoteItems.AsNoTracking()
                .Where(i => i.ImportacionLoteId == loteId && i.Accion == AccionImportacionItem.Modificar)
                .OrderBy(i => i.Fila)
                .ToListAsync(sinCorte);

            var aplicados = new HashSet<int>();
            var estado = EstadoImportacionLote.Aplicado;
            // Cada guardado no revalida por su cuenta (con 5000 filas serían 5000 lecturas del maestro): se revalida una vez
            // al final, solo lo aplicado.
            _db.RevalidacionCalidadSuspendida = true;
            try
            {
                var ctx = new ContextoCorreccion();
                await plantilla.CargarContextoAsync(_db, ctx, sinCorte);
                foreach (var item in filas)
                {
                    var (accion, mensaje) = await AplicarFilaAsync(entidad, plantilla, ctx, item, permisos, sinCorte);
                    _db.ChangeTracker.Clear();
                    if (accion == AccionImportacionItem.Modificar && item.EntidadId is { } aplicado)
                        aplicados.Add(aplicado);
                    await _db.ImportacionLoteItems
                        .Where(i => i.Id == item.Id)
                        .ExecuteUpdateAsync(s => s
                            .SetProperty(i => i.Accion, accion)
                            .SetProperty(i => i.Aplicado, accion == AccionImportacionItem.Modificar)
                            .SetProperty(i => i.Mensaje, mensaje ?? item.Mensaje), sinCorte);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "La corrección {LoteId} se interrumpió", loteId);
                _db.ChangeTracker.Clear();
                estado = EstadoImportacionLote.Fallido;
                throw;
            }
            finally
            {
                _db.RevalidacionCalidadSuspendida = false;
                await RevalidarAplicadosAsync(entidad, aplicados, usuario);
                var cerrado = await CerrarLoteAsync(loteId, estado, usuario, sinCorte);
                await _auditoria.RegistrarEventoAsync("calidaddatos", "correct", entidad.ToString(),
                    $"lote={loteId} estado={estado} modificados={cerrado.Modificados} conflictos={cerrado.Conflictos} errores={cerrado.Errores}");
            }

            return (await _db.ImportacionLotes.AsNoTracking().FirstAsync(l => l.Id == loteId, sinCorte), null);
        }

        private async Task RevalidarAplicadosAsync(EntidadMaestra entidad, HashSet<int> aplicados, string? usuario)
        {
            if (aplicados.Count == 0)
                return;
            try
            {
                await RevalidadorCalidad.RevalidarAsync(_db, entidad, aplicados, OrigenInconsistencia.Edicion, usuario, CancellationToken.None);
            }
            catch (Exception ex)
            {
                // Lo corregido ya quedó guardado: la revisión integral pone las inconsistencias al día.
                _logger.LogWarning(ex, "No se pudo revalidar lo aplicado por una corrección de {Entidad}", entidad);
                _db.ChangeTracker.Clear();
            }
        }

        private async Task<(AccionImportacionItem Accion, string? Mensaje)> AplicarFilaAsync(
            EntidadMaestra entidad, PlantillaCorreccion plantilla, ContextoCorreccion ctx, ImportacionLoteItem item,
            PermisosCorreccion permisos, CancellationToken ct)
        {
            _db.ChangeTracker.Clear();
            var detalle = Detalle(item);
            if (item.EntidadId is not { } id || detalle.Cambios.Count == 0)
                return (AccionImportacionItem.SinCambios, null);

            var campos = plantilla.Campos.ToDictionary(c => c.Clave);
            if (detalle.Cambios.Any(c => campos.TryGetValue(c.Clave, out var campo) && campo.EsImporte) && !permisos.CambiarImportes)
                return (AccionImportacionItem.Error, "Tu rol no permite cambiar costos ni precios (permiso «Aplicar cambio» de Precios).");

            var actuales = await plantilla.CargarAsync(_db, [id], ct);
            if (!actuales.TryGetValue(id, out var actual))
                return (AccionImportacionItem.NoEncontrado, "El registro ya no existe o fue dado de baja.");
            if (item.VersionEsperada == null || !Huella(plantilla, actual).AsSpan().SequenceEqual(item.VersionEsperada))
                return (AccionImportacionItem.ConflictoVersion, "Se modificó después de descargar la planilla: no se aplicó.");

            // Lo que valía en la vista previa se vuelve a controlar contra los datos de ahora (otro proveedor pudo tomar el CUIT).
            var errores = new List<string>();
            foreach (var cambio in detalle.Cambios)
            {
                if (!campos.TryGetValue(cambio.Clave, out var campo))
                {
                    errores.Add($"Columna desconocida: {cambio.Encabezado}.");
                    continue;
                }
                var leido = plantilla.Interpretar(campo, cambio.Despues, actual, ctx);
                if (leido.Error != null)
                    errores.Add($"{campo.Encabezado}: {leido.Error}");
            }
            if (errores.Count > 0)
                return (AccionImportacionItem.Error, Mensaje(errores));

            try
            {
                plantilla.Asignar(actual.Entidad, detalle.Cambios, ctx);
                await plantilla.GuardarAsync(_servicios, actual.Entidad);
                return (AccionImportacionItem.Modificar, null);
            }
            catch (DbUpdateConcurrencyException)
            {
                return (AccionImportacionItem.ConflictoVersion, "Se modificó mientras se aplicaba la planilla: no se aplicó.");
            }
            catch (InvalidOperationException ex)
            {
                return (AccionImportacionItem.Error, Recortar(ex.Message, LargoMensaje));
            }
            catch (DbUpdateException ex)
            {
                _logger.LogWarning(ex, "La fila {Fila} de la corrección {LoteId} no se pudo guardar", item.Fila, item.ImportacionLoteId);
                return (AccionImportacionItem.Error, "No se pudo guardar este registro. Revisá los datos y probá de nuevo desde su pantalla.");
            }
        }

        private async Task<ImportacionLote> CerrarLoteAsync(int loteId, EstadoImportacionLote estado, string? usuario, CancellationToken ct)
        {
            var conteos = await _db.ImportacionLoteItems.AsNoTracking()
                .Where(i => i.ImportacionLoteId == loteId)
                .GroupBy(i => new { i.Accion, i.Aplicado })
                .Select(g => new { g.Key.Accion, g.Key.Aplicado, Cantidad = g.Count() })
                .ToListAsync(ct);
            var lote = await _db.ImportacionLotes.FirstAsync(l => l.Id == loteId, ct);
            lote.Estado = estado;
            lote.Fin = DateTime.UtcNow;
            lote.Modificados = conteos.Where(c => c.Aplicado).Sum(c => c.Cantidad);
            lote.SinCambios = conteos.Where(c => c.Accion == AccionImportacionItem.SinCambios).Sum(c => c.Cantidad);
            lote.Conflictos = conteos.Where(c => c.Accion is AccionImportacionItem.ConflictoVersion or AccionImportacionItem.NoEncontrado).Sum(c => c.Cantidad);
            lote.Errores = conteos.Where(c => c.Accion == AccionImportacionItem.Error).Sum(c => c.Cantidad);
            await _db.SaveChangesAsync(ct);
            return lote;
        }

        /// <summary>Descarta una vista previa sin aplicar. False si no es de este usuario o ya no está pendiente.</summary>
        public async Task<bool> DescartarAsync(int loteId, string? usuario, CancellationToken ct = default)
        {
            if (await BuscarLoteAsync(loteId, usuario, ct) == null)
                return false;
            return await _db.ImportacionLotes
                .Where(l => l.Id == loteId && l.Estado == EstadoImportacionLote.Simulado)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(l => l.Estado, EstadoImportacionLote.Descartado)
                    .SetProperty(l => l.Fin, DateTime.UtcNow), ct) > 0;
        }

        // ---- Consulta -----------------------------------------------------------------------------------------------------

        /// <summary>El lote con sus filas, si es una corrección de este usuario.</summary>
        public async Task<CorreccionCalidadViewModel?> ObtenerAsync(int loteId, string? usuario, CancellationToken ct = default)
        {
            var lote = await BuscarLoteAsync(loteId, usuario, ct);
            if (lote?.Entidad is not { } entidad)
                return null;
            var items = await _db.ImportacionLoteItems.AsNoTracking()
                .Where(i => i.ImportacionLoteId == loteId)
                .OrderBy(i => i.Fila)
                .ToListAsync(ct);
            return new CorreccionCalidadViewModel
            {
                Lote = lote,
                Entidad = entidad,
                Filas = items.Select(i =>
                {
                    var d = Detalle(i);
                    return new FilaCorreccionVista(i.Fila ?? 0, i.EntidadId, d.Nombre, i.Accion, i.Aplicado, d.Cambios,
                        d.Resuelve, d.Aparece, i.Mensaje);
                }).ToList(),
            };
        }

        /// <summary>Últimas correcciones del usuario en ese maestro (para retomarlas o ver su resultado).</summary>
        public async Task<IReadOnlyList<ImportacionLote>> UltimasAsync(EntidadMaestra entidad, string? usuario, int cantidad, CancellationToken ct = default) =>
            await _db.ImportacionLotes.AsNoTracking()
                .Where(l => l.Tipo == TipoImportacionLote.Correccion && l.Entidad == entidad && l.Usuario == usuario)
                .OrderByDescending(l => l.Id)
                .Take(cantidad)
                .ToListAsync(ct);

        private Task<ImportacionLote?> BuscarLoteAsync(int loteId, string? usuario, CancellationToken ct) =>
            _db.ImportacionLotes.AsNoTracking()
                .FirstOrDefaultAsync(l => l.Id == loteId && l.Tipo == TipoImportacionLote.Correccion && l.Usuario == usuario, ct);

        // ---- Filas de la planilla -----------------------------------------------------------------------------------------

        private sealed class FilaLeida
        {
            public required int Numero { get; init; }
            public required string[] Celdas { get; init; }
            public int? Id { get; set; }
            public byte[] Version { get; set; } = [];
            public string? Nombre { get; set; }
            public AccionImportacionItem? Accion { get; set; }
            public List<string> Errores { get; } = new();
            public List<string> Avisos { get; } = new();
            public List<CambioCampo> Cambios { get; } = new();
            public List<string> Resuelve { get; } = new();
            public List<string> Aparece { get; } = new();
        }

        private FilaLeida LeerFila(EntidadMaestra entidad, int columnas, int numero, string[] celdas)
        {
            if (celdas.Any(c => c.Length > MaximoLargoCelda))
            {
                // Ningún campo editable llega a este largo: no se procesa (ni se le quita la neutralización) lo que no se va a usar.
                var larga = new FilaLeida { Numero = numero, Celdas = celdas };
                larga.Errores.Add($"La fila tiene una celda de más de {MaximoLargoCelda:N0} caracteres.");
                return larga;
            }
            var fila = new FilaLeida { Numero = numero, Celdas = celdas.Length < columnas ? [.. celdas, .. new string[columnas - celdas.Length].Select(_ => string.Empty)] : celdas };
            // Para ubicar la fila si tiene un error; si el registro se encuentra, se muestra su nombre actual.
            var columnaNombre = Encabezados(entidad).ToList().IndexOf(CalidadDatosUi.Singular(entidad));
            if (columnaNombre >= 0 && columnaNombre < fila.Celdas.Length)
                fila.Nombre = Recortar(CsvErp.QuitarNeutralizacion(fila.Celdas[columnaNombre])?.Trim() ?? string.Empty, 200) is { Length: > 0 } n ? n : null;
            if (celdas.Length > columnas)
            {
                fila.Errores.Add("La fila tiene más columnas que el encabezado.");
                return fila;
            }

            var control = LeerFirma(fila.Celdas[^1].Trim());
            if (control == null)
            {
                fila.Errores.Add($"La columna «{EncabezadoControl}» falta o fue modificada: descargá la planilla de nuevo.");
                return fila;
            }
            var (entidadFirmada, id, version) = control.Value;
            if (entidadFirmada != entidad)
            {
                fila.Errores.Add($"La fila es de {CalidadDatosUi.Plural(entidadFirmada).ToLowerInvariant()}, no de {CalidadDatosUi.Plural(entidad).ToLowerInvariant()}.");
                return fila;
            }
            if (fila.Celdas[0].Trim() != id.ToString(System.Globalization.CultureInfo.InvariantCulture))
            {
                fila.Errores.Add($"El Id no coincide con la columna «{EncabezadoControl}»: no cambies el Id.");
                return fila;
            }
            fila.Id = id;
            fila.Version = version;
            return fila;
        }

        private string Firmar(EntidadMaestra entidad, PlantillaCorreccion plantilla, RegistroCorregible registro) =>
            _firma.Protect($"{(int)entidad}|{registro.Id}|{Convert.ToBase64String(Huella(plantilla, registro))}");

        /// <summary>
        /// Huella de los valores editables tal como se exportan: la fila sigue valiendo mientras nadie cambie esos campos,
        /// aunque el registro cambie por otro motivo (stock, puntaje, cotización). Al guardar, el servicio vuelve a controlar
        /// la RowVersion del registro recién leído.
        /// </summary>
        private static byte[] Huella(PlantillaCorreccion plantilla, RegistroCorregible registro) =>
            SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\u001F', plantilla.Campos.Select(c => registro.Valores[c.Clave]))));

        private (EntidadMaestra Entidad, int Id, byte[] Version)? LeerFirma(string firma)
        {
            if (firma.Length == 0)
                return null;
            try
            {
                var partes = _firma.Unprotect(firma).Split('|');
                if (partes.Length == 3
                    && int.TryParse(partes[0], out var entidad) && Enum.IsDefined((EntidadMaestra)entidad)
                    && int.TryParse(partes[1], out var id))
                    return ((EntidadMaestra)entidad, id, Convert.FromBase64String(partes[2]));
            }
            catch (System.Security.Cryptography.CryptographicException)
            {
            }
            catch (FormatException)
            {
            }
            return null;
        }

        // ---- Auxiliares ---------------------------------------------------------------------------------------------------

        private static async Task<Dictionary<int, RegistroCorregible>> CargarEnTandasAsync(
            AppDbContext db, PlantillaCorreccion plantilla, IReadOnlyList<int> ids, CancellationToken ct)
        {
            var todos = new Dictionary<int, RegistroCorregible>();
            foreach (var tanda in ids.Chunk(LoteCarga))
                foreach (var (id, registro) in await plantilla.CargarAsync(db, tanda, ct))
                    todos[id] = registro;
            return todos;
        }

        private Task<Dictionary<int, RegistroCorregible>> CargarAsync(PlantillaCorreccion plantilla, IReadOnlyList<int> ids, CancellationToken ct) =>
            CargarEnTandasAsync(_db, plantilla, ids, ct);

        private static DetalleFilaCorreccion Detalle(ImportacionLoteItem item) =>
            (item.CambiosJson == null ? null : JsonSerializer.Deserialize<DetalleFilaCorreccion>(item.CambiosJson, Json))
            ?? new DetalleFilaCorreccion(string.Empty, [], [], []);

        private static void Linea(StringBuilder sb, IEnumerable<string> celdas) =>
            sb.Append(string.Join(CsvErp.Separador, celdas.Select(CsvErp.Celda))).Append("\r\n");

        private static string Fecha(DateTime utc) => utc.AHoraComercial().ToString("dd/MM/yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture);

        private static string NombreArchivo(EntidadMaestra entidad, string tipo) =>
            $"calidad-{CalidadDatosUi.Plural(entidad).ToLowerInvariant().Replace('í', 'i')}-{tipo}-{DateTime.UtcNow.AHoraComercial():yyyyMMdd-HHmm}.csv";

        private static string? Mensaje(IEnumerable<string> partes)
        {
            var texto = string.Join(" ", partes);
            return texto.Length == 0 ? null : Recortar(texto, LargoMensaje);
        }

        private static string Recortar(string texto, int largo) => texto.Length <= largo ? texto : texto[..(largo - 1)] + "…";

        private static string[] RecortarVacias(string[] celdas)
        {
            var fin = celdas.Length;
            while (fin > 0 && string.IsNullOrWhiteSpace(celdas[fin - 1]))
                fin--;
            return fin == celdas.Length ? celdas : celdas[..fin];
        }

        /// <summary>Windows-1252: la página de códigos con que Excel en español guarda «CSV (delimitado por comas)».</summary>
        private static readonly Encoding Ansi = CodePagesEncodingProvider.Instance.GetEncoding(1252)!;

        /// <summary>
        /// UTF-8 (con o sin BOM); si no es UTF-8 válido, Windows-1252 (no Latin-1: en Latin-1 las comillas tipográficas, la
        /// raya o el «…» de Excel serían caracteres de control invisibles y contarían como un cambio).
        /// </summary>
        private static (string Texto, bool Ansi) Decodificar(byte[] bytes)
        {
            var inicio = bytes.AsSpan().StartsWith(Encoding.UTF8.Preamble) ? Encoding.UTF8.Preamble.Length : 0;
            try
            {
                return (new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes, inicio, bytes.Length - inicio), false);
            }
            catch (DecoderFallbackException)
            {
                return (Ansi.GetString(bytes), true);
            }
        }

        private static string ComoAnsi(string texto) => Ansi.GetString(Ansi.GetBytes(texto));

        private static async Task<byte[]?> LeerHastaAsync(Stream contenido, long maximo, CancellationToken ct)
        {
            using var memoria = new MemoryStream();
            var buffer = new byte[81920];
            int leidos;
            while ((leidos = await contenido.ReadAsync(buffer, ct)) > 0)
            {
                if (memoria.Length + leidos > maximo)
                    return null;
                memoria.Write(buffer, 0, leidos);
            }
            return memoria.ToArray();
        }
    }
}
