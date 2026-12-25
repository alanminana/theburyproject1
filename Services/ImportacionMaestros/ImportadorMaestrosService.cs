using System.Data.Common;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text.Json;
using AutoMapper;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.CalidadDatos;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Services.ImportacionMaestros
{
    public enum ModoImportacion
    {
        /// <summary>Verifica el paquete y el entorno sin escribir nada.</summary>
        Validar,
        /// <summary>Ejecuta toda la importación dentro de una transacción que siempre se revierte.</summary>
        Simular,
        /// <summary>Importa: exige el catálogo esperado y la confirmación con el sha256 del manifiesto.</summary>
        Aplicar
    }

    /// <param name="Entidades">
    /// Qué archivos del paquete se importan (<see cref="ImportadorMaestrosService.EntidadesImportables"/>); vacío o null = todos.
    /// Sirve para importar de a partes con el mismo paquete: lo ya importado se reconoce después como «sin cambios».
    /// </param>
    public sealed record OpcionesImportacionMaestros(
        string Paquete, ModoImportacion Modo, string? BaseEsperada = null, string? Confirmacion = null, int TamanioLote = 100,
        IReadOnlyCollection<string>? Entidades = null);

    public sealed class ConteoEntidad
    {
        public int Filas { get; set; }
        public int Creados { get; set; }
        public int Vinculados { get; set; }
        public int SinCambios { get; set; }
        public int OrigenModificado { get; set; }
        public int Conflictos { get; set; }
        public int Errores { get; set; }
        public int Activos { get; set; }
        public int Inactivos { get; set; }

        public bool Concilia => Filas == Creados + Vinculados + SinCambios + OrigenModificado + Conflictos + Errores;

        internal void Sumar(ConteoEntidad otro)
        {
            Creados += otro.Creados;
            Vinculados += otro.Vinculados;
            SinCambios += otro.SinCambios;
            OrigenModificado += otro.OrigenModificado;
            Conflictos += otro.Conflictos;
            Errores += otro.Errores;
            Activos += otro.Activos;
            Inactivos += otro.Inactivos;
        }
    }

    public sealed class ConciliacionRegla
    {
        public int Esperadas { get; set; }
        public int Detectadas { get; set; }
        public int SoloEsperadas { get; set; }
        public int SoloDetectadas { get; set; }
    }

    /// <summary>Resultado de una corrida. Sin datos personales: claves de origen, códigos de regla y cantidades.</summary>
    public sealed class InformeImportacionMaestros
    {
        public string Modo { get; set; } = string.Empty;
        public string Base { get; set; } = string.Empty;
        public string PaqueteHashFuncional { get; set; } = string.Empty;
        public string PaqueteHashManifiesto { get; set; } = string.Empty;
        /// <summary>Las entidades que procesó esta corrida, en el orden de importación.</summary>
        public List<string> Entidades { get; } = new();
        public int? LoteId { get; set; }
        public bool Exito { get; set; }
        public DateTime Inicio { get; set; }
        public DateTime Fin { get; set; }
        public List<string> Errores { get; } = new();
        public List<string> Avisos { get; } = new();
        public SortedDictionary<string, ConteoEntidad> PorEntidad { get; } = new(StringComparer.Ordinal);
        public SortedDictionary<string, ConciliacionRegla> Inconsistencias { get; } = new(StringComparer.Ordinal);
        /// <summary>Hasta 50 filas no importadas por entidad (clave de origen y motivo), para revisarlas.</summary>
        public List<string> Detalle { get; } = new();

        public string Serializar() => JsonSerializer.Serialize(this, new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        });
    }

    /// <summary>
    /// Importador inicial de maestros desde un paquete (decisiones DEC-01 a DEC-14). Idempotente: una clave de origen ya
    /// vinculada no se vuelve a crear y una reimportación nunca pisa lo corregido en el ERP. Crea con los servicios
    /// canónicos y valida cada fila con el ViewModel del formulario, igual que un alta manual.
    /// </summary>
    public sealed class ImportadorMaestrosService
    {
        private const string RecursoBloqueo = "importacion-maestros";
        private static readonly string[] MarcasSembradas = { "SAM", "LG", "WHI" };

        /// <summary>Lo que se puede elegir con <see cref="OpcionesImportacionMaestros.Entidades"/>, en el orden de importación.</summary>
        public static readonly IReadOnlyList<string> EntidadesImportables =
            new[] { "categorias", "subcategorias", "marcas", "proveedores", "productos", "clientes" };

        /// <summary>
        /// Lo que una entidad necesita importado en la misma corrida. Incluir algo ya importado no cuesta nada (queda «sin
        /// cambios»), y así una fila nunca falla porque falta su categoría o su marca.
        /// </summary>
        private static readonly Dictionary<string, string[]> Dependencias = new(StringComparer.Ordinal)
        {
            ["subcategorias"] = new[] { "categorias" },
            ["productos"] = new[] { "categorias", "subcategorias", "marcas" },
        };

        private readonly AppDbContext _db;
        private readonly ICategoriaService _categorias;
        private readonly IMarcaService _marcas;
        private readonly IProveedorService _proveedores;
        private readonly IProductoService _productos;
        private readonly IClienteService _clientes;
        private readonly IMapper _mapper;
        private readonly ILogger<ImportadorMaestrosService> _logger;

        public ImportadorMaestrosService(
            AppDbContext db,
            ICategoriaService categorias,
            IMarcaService marcas,
            IProveedorService proveedores,
            IProductoService productos,
            IClienteService clientes,
            IMapper mapper,
            ILogger<ImportadorMaestrosService> logger)
        {
            _db = db;
            _categorias = categorias;
            _marcas = marcas;
            _proveedores = proveedores;
            _productos = productos;
            _clientes = clientes;
            _mapper = mapper;
            _logger = logger;
        }

        private sealed class Corrida
        {
            public required PaqueteMaestros Paquete { get; init; }
            public required InformeImportacionMaestros Informe { get; init; }
            public required ImportacionLote Lote { get; init; }
            public required string Usuario { get; init; }
            public required bool Simular { get; init; }
            public required int TamanioLote { get; init; }
            public required IReadOnlySet<string> Entidades { get; init; }
            /// <summary>(entidad, clave de origen) → Id del ERP: lo creado o vinculado antes, en esta corrida o en otra.</summary>
            public Dictionary<(EntidadMaestra, string), int> Ids { get; } = new();
            public Dictionary<(EntidadMaestra, string), string> Hashes { get; } = new();
            public Dictionary<(EntidadMaestra, string), string?> HashesNormalizados { get; } = new();
            public Dictionary<string, List<string>> ReglasOrigenPorClave { get; } = new(StringComparer.Ordinal);
            public Dictionary<string, int> AlicuotasPorCodigo { get; } = new(StringComparer.OrdinalIgnoreCase);
            public Dictionary<int, decimal> PorcentajePorAlicuota { get; } = new();
        }

        public async Task<InformeImportacionMaestros> EjecutarAsync(OpcionesImportacionMaestros opciones, CancellationToken ct = default)
        {
            var informe = new InformeImportacionMaestros { Modo = opciones.Modo.ToString(), Inicio = DateTime.UtcNow };
            var entidades = ElegirEntidades(opciones.Entidades, informe);
            if (informe.Errores.Count > 0)
                return Terminar(informe);

            PaqueteMaestros paquete;
            try
            {
                paquete = await PaqueteMaestros.AbrirAsync(opciones.Paquete, ct);
                informe.PaqueteHashFuncional = paquete.HashFuncional;
                informe.PaqueteHashManifiesto = paquete.HashManifiesto;
            }
            catch (Exception ex) when (ex is InvalidOperationException or FormatException or JsonException or IOException)
            {
                informe.Errores.Add("Paquete inválido: " + ex.Message);
                return Terminar(informe);
            }

            informe.Base = _db.Database.IsRelational() ? _db.Database.GetDbConnection().Database : "(no relacional)";
            try
            {
                await VerificarEntornoAsync(paquete, opciones, entidades, informe, ct);
            }
            catch (FormatException ex)
            {
                informe.Errores.Add("Paquete inválido: " + ex.Message);
            }
            if (informe.Errores.Count > 0 || opciones.Modo == ModoImportacion.Validar)
                return Terminar(informe, exito: informe.Errores.Count == 0);

            var relacional = _db.Database.IsRelational();
            if (relacional)
                await _db.Database.OpenConnectionAsync(ct);
            var bloqueado = false;
            try
            {
                if (!await TomarBloqueoAsync(ct))
                {
                    informe.Errores.Add("Otra importación de maestros está en curso sobre esta base.");
                    return Terminar(informe);
                }
                bloqueado = true;

                _db.RevalidacionCalidadSuspendida = true;
                return opciones.Modo == ModoImportacion.Simular
                    ? await SimularAsync(paquete, opciones, entidades, informe, ct)
                    : await AplicarAsync(paquete, opciones, entidades, informe, ct);
            }
            finally
            {
                _db.RevalidacionCalidadSuspendida = false;
                _db.ChangeTracker.Clear();
                if (bloqueado)
                    await LiberarBloqueoAsync();
                if (relacional)
                    await _db.Database.CloseConnectionAsync();
            }
        }

        // ------------------------------------------------------------------ verificaciones previas

        /// <summary>
        /// Las entidades de la corrida: todas, o las pedidas si están completas (un nombre desconocido o una dependencia que
        /// falta frenan la corrida antes de abrir el paquete, sin escribir nada).
        /// </summary>
        private static IReadOnlySet<string> ElegirEntidades(IReadOnlyCollection<string>? pedidas, InformeImportacionMaestros informe)
        {
            var elegidas = pedidas == null || pedidas.Count == 0
                ? EntidadesImportables.ToHashSet(StringComparer.Ordinal)
                : pedidas.Select(e => e.Trim().ToLowerInvariant()).Where(e => e.Length > 0).ToHashSet(StringComparer.Ordinal);
            if (elegidas.Count == 0)
                informe.Errores.Add("No se eligió ninguna entidad para importar.");
            foreach (var desconocida in elegidas.Where(e => !EntidadesImportables.Contains(e)).Order(StringComparer.Ordinal))
                informe.Errores.Add($"«{desconocida}» no es una entidad del paquete. Se puede elegir: {string.Join(", ", EntidadesImportables)}.");
            foreach (var (entidad, necesita) in Dependencias.Where(d => elegidas.Contains(d.Key)))
            {
                var faltan = necesita.Where(n => !elegidas.Contains(n)).ToList();
                if (faltan.Count > 0)
                    informe.Errores.Add($"{entidad} necesita {string.Join(", ", faltan)} en la misma corrida: agregalas (lo ya importado queda sin cambios).");
            }

            informe.Entidades.AddRange(EntidadesImportables.Where(elegidas.Contains));
            if (informe.Errores.Count == 0 && informe.Entidades.Count < EntidadesImportables.Count)
                informe.Avisos.Add($"Solo se procesan: {string.Join(", ", informe.Entidades)}. El resto del paquete queda para otra " +
                                   "corrida con el mismo paquete; lo ya importado se reconoce sin cambios.");
            return elegidas;
        }

        private async Task VerificarEntornoAsync(
            PaqueteMaestros paquete, OpcionesImportacionMaestros opciones, IReadOnlySet<string> entidades,
            InformeImportacionMaestros informe, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(paquete.SistemaOrigen))
                informe.Errores.Add("El manifiesto no indica el sistema de origen.");

            if (opciones.Modo == ModoImportacion.Aplicar)
            {
                if (string.IsNullOrWhiteSpace(opciones.BaseEsperada) || !string.Equals(opciones.BaseEsperada, informe.Base, StringComparison.OrdinalIgnoreCase))
                    informe.Errores.Add($"Aplicar exige --base con el nombre de la base conectada ({informe.Base}).");
                if (!string.Equals(opciones.Confirmacion, paquete.HashManifiesto, StringComparison.OrdinalIgnoreCase))
                    informe.Errores.Add($"Aplicar exige --confirmar con el sha256 del manifest.json ({paquete.HashManifiesto}).");
            }

            // Las migraciones son de SQL Server; las pruebas sobre SQLite crean el esquema con EnsureCreated.
            if (_db.Database.IsSqlServer())
            {
                var pendientes = (await _db.Database.GetPendingMigrationsAsync(ct)).Count();
                if (pendientes > 0)
                    informe.Errores.Add($"La base tiene {pendientes} migraciones pendientes: aplicalas (--migrate) antes de importar.");
            }
            if (informe.Errores.Count > 0)
                return;

            // Cada dato sembrado se exige solo si la corrida importa la entidad que lo usa.
            if (entidades.Contains("productos"))
            {
                var codigosAlicuota = paquete.Normalizados["productos"].Select(f => f["alicuota_iva_codigo"]).Where(c => c != null).Distinct().ToList();
                var alicuotas = await _db.AlicuotasIVA.AsNoTracking().Where(a => !a.IsDeleted && a.Activa).ToListAsync(ct);
                foreach (var codigo in codigosAlicuota.Where(c => alicuotas.All(a => !string.Equals(a.Codigo, c, StringComparison.OrdinalIgnoreCase))))
                    informe.Errores.Add($"Falta la alícuota sembrada {codigo}: corré los seeds del ERP antes de importar.");
            }

            if (entidades.Contains("marcas"))
            {
                var sembradasUsadas = paquete.Normalizados["marcas"].Where(f => f.Si("reutiliza_sembrada")).Select(f => f.Requerido("codigo_erp")).ToHashSet();
                var sembradasExistentes = await _db.Marcas.AsNoTracking().Where(m => !m.IsDeleted && MarcasSembradas.Contains(m.Codigo))
                    .Select(m => m.Codigo).ToListAsync(ct);
                foreach (var codigo in sembradasUsadas.Where(c => !sembradasExistentes.Contains(c)))
                    informe.Errores.Add($"Falta la marca sembrada {codigo}: el paquete la reutiliza.");
            }

            if (entidades.Contains("clientes") && !await _db.PuntajesCreditoLimite.AsNoTracking().AnyAsync(p => p.Puntaje == 0 && p.Activo, ct))
                informe.Errores.Add("Falta el límite de crédito del puntaje 0 (DEC-13): corré los seeds del ERP antes de importar.");
        }

        private async Task<bool> TomarBloqueoAsync(CancellationToken ct)
        {
            if (!_db.Database.IsSqlServer())
                return true;
            var resultado = new SqlParameter("@rc", System.Data.SqlDbType.Int) { Direction = System.Data.ParameterDirection.Output };
            await _db.Database.ExecuteSqlRawAsync(
                "EXEC @rc = sp_getapplock @Resource = @r, @LockMode = 'Exclusive', @LockOwner = 'Session', @LockTimeout = 0",
                new object[] { resultado, new SqlParameter("@r", RecursoBloqueo) }, ct);
            return resultado.Value is int rc && rc >= 0;
        }

        /// <summary>El bloqueo es de sesión: se libera explícitamente (con pooling, cerrar la conexión no termina la sesión).</summary>
        private async Task LiberarBloqueoAsync()
        {
            if (!_db.Database.IsSqlServer())
                return;
            try
            {
                await _db.Database.ExecuteSqlRawAsync(
                    "EXEC sp_releaseapplock @Resource = @r, @LockOwner = 'Session'",
                    new object[] { new SqlParameter("@r", RecursoBloqueo) }, CancellationToken.None);
            }
            catch (Exception ex) when (ex is DbException or InvalidOperationException)
            {
                // Una conexión caída ya no tiene el bloqueo.
                _logger.LogWarning(ex, "No se pudo liberar el bloqueo de la importación de maestros");
            }
        }

        // ------------------------------------------------------------------ simular y aplicar

        private async Task<InformeImportacionMaestros> SimularAsync(
            PaqueteMaestros paquete, OpcionesImportacionMaestros opciones, IReadOnlySet<string> entidades,
            InformeImportacionMaestros informe, CancellationToken ct)
        {
            await using var tx = await _db.Database.BeginTransactionAsync(ct);
            try
            {
                var corrida = await IniciarCorridaAsync(paquete, informe, entidades, simular: true, opciones.TamanioLote, ct);
                await ProcesarTodoAsync(corrida, ct);
                await ConciliarInconsistenciasAsync(corrida, ct);
                informe.Exito = informe.Errores.Count == 0;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Simulación de importación de maestros fallida");
                informe.Errores.Add("La simulación falló: " + ex.Message);
            }
            finally
            {
                // Simular nunca escribe: todo se revierte, también el lote.
                await tx.RollbackAsync(CancellationToken.None);
                informe.LoteId = null;
            }
            return Terminar(informe, informe.Exito);
        }

        private async Task<InformeImportacionMaestros> AplicarAsync(
            PaqueteMaestros paquete, OpcionesImportacionMaestros opciones, IReadOnlySet<string> entidades,
            InformeImportacionMaestros informe, CancellationToken ct)
        {
            var corrida = await IniciarCorridaAsync(paquete, informe, entidades, simular: false, opciones.TamanioLote, ct);
            try
            {
                await ProcesarTodoAsync(corrida, ct);
                await ConciliarInconsistenciasAsync(corrida, ct);
                informe.Exito = informe.Errores.Count == 0;
            }
            catch (OperationCanceledException)
            {
                informe.Errores.Add("La importación se canceló. El lote en curso se revirtió; lo anterior quedó importado y se puede " +
                    "reintentar (sigue donde quedó).");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Importación de maestros fallida (lote {Lote})", corrida.Lote.Id);
                informe.Errores.Add("La importación se detuvo: " + ex.Message +
                    " El lote en curso se revirtió; lo anterior quedó importado y se puede reintentar (sigue donde quedó).");
            }

            // El estado del lote se cierra siempre (también si se canceló): nunca queda «en curso».
            _db.ChangeTracker.Clear();
            var lote = await _db.ImportacionLotes.FirstAsync(l => l.Id == corrida.Lote.Id, CancellationToken.None);
            lote.Estado = informe.Exito ? EstadoImportacionLote.Aplicado : EstadoImportacionLote.Fallido;
            lote.Fin = DateTime.UtcNow;
            ResumirLote(lote, informe);
            await _db.SaveChangesAsync(CancellationToken.None);
            return Terminar(informe, informe.Exito);
        }

        private async Task<Corrida> IniciarCorridaAsync(
            PaqueteMaestros paquete, InformeImportacionMaestros informe, IReadOnlySet<string> entidades, bool simular, int tamanioLote,
            CancellationToken ct)
        {
            var lote = new ImportacionLote
            {
                Tipo = TipoImportacionLote.MaestrosInicial,
                Estado = EstadoImportacionLote.EnCurso,
                SistemaOrigen = paquete.SistemaOrigen,
                PaqueteHash = paquete.HashFuncional,
                PaqueteVersion = paquete.Version,
                Usuario = "importacion-maestros",
                Inicio = DateTime.UtcNow,
                TotalFilas = PaqueteMaestros.Archivos.Where(entidades.Contains).Sum(a => paquete.Normalizados[a].Count),
            };
            _db.ImportacionLotes.Add(lote);
            await _db.SaveChangesAsync(ct);
            informe.LoteId = lote.Id;

            var corrida = new Corrida
            {
                Paquete = paquete,
                Informe = informe,
                Lote = lote,
                Usuario = $"importacion:{lote.Id}",
                Simular = simular,
                TamanioLote = Math.Clamp(tamanioLote, 1, 1000),
                Entidades = entidades,
            };

            foreach (var r in await _db.RegistrosOrigen.AsNoTracking().Where(r => r.SistemaOrigen == paquete.SistemaOrigen)
                         .Select(r => new { r.EntidadTipo, r.ClaveOrigen, r.EntidadId, r.HashOrigen, r.HashNormalizado }).ToListAsync(ct))
            {
                corrida.Ids[(r.EntidadTipo, r.ClaveOrigen)] = r.EntidadId;
                corrida.Hashes[(r.EntidadTipo, r.ClaveOrigen)] = r.HashOrigen;
                corrida.HashesNormalizados[(r.EntidadTipo, r.ClaveOrigen)] = r.HashNormalizado;
            }

            foreach (var e in paquete.Esperadas)
            {
                var definicion = CatalogoReglasCalidad.Buscar(e.Regla);
                if (definicion is not { DeOrigen: true })
                    continue;
                if (!corrida.ReglasOrigenPorClave.TryGetValue(e.ClaveOrigen, out var reglas))
                    corrida.ReglasOrigenPorClave[e.ClaveOrigen] = reglas = new List<string>();
                if (!reglas.Contains(definicion.Codigo))
                    reglas.Add(definicion.Codigo);
            }

            foreach (var a in await _db.AlicuotasIVA.AsNoTracking().Where(a => !a.IsDeleted && a.Activa).ToListAsync(ct))
            {
                corrida.AlicuotasPorCodigo[a.Codigo] = a.Id;
                corrida.PorcentajePorAlicuota[a.Id] = a.Porcentaje;
            }
            return corrida;
        }

        private async Task ProcesarTodoAsync(Corrida corrida, CancellationToken ct)
        {
            var p = corrida.Paquete.Normalizados;
            var e = corrida.Entidades;
            if (e.Contains("categorias"))
                await ProcesarAsync(corrida, "categorias", EntidadMaestra.Categoria, p["categorias"], CrearCategoriaAsync, ct);
            if (e.Contains("subcategorias"))
                await ProcesarAsync(corrida, "subcategorias", EntidadMaestra.Categoria, p["subcategorias"], CrearCategoriaAsync, ct);
            if (e.Contains("marcas"))
                await ProcesarAsync(corrida, "marcas", EntidadMaestra.Marca, p["marcas"], CrearMarcaAsync, ct);
            if (e.Contains("proveedores"))
                await ProcesarAsync(corrida, "proveedores", EntidadMaestra.Proveedor, p["proveedores"], CrearProveedorAsync, ct);

            if (e.Contains("productos"))
            {
                var caracteristicas = p["productos_caracteristicas"]
                    .GroupBy(f => f.Requerido("producto_clave_origen"), StringComparer.Ordinal)
                    .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);
                await ProcesarAsync(corrida, "productos", EntidadMaestra.Producto, p["productos"],
                    (c, f, token) => CrearProductoAsync(c, f, caracteristicas.GetValueOrDefault(f.ClaveOrigen), token), ct);
            }

            if (e.Contains("clientes"))
                await ProcesarAsync(corrida, "clientes", EntidadMaestra.Cliente, p["clientes"], CrearClienteAsync, ct);
        }

        private sealed record ResultadoFila(
            AccionImportacionItem Accion, int? EntidadId, string? Mensaje, bool Vinculado = false, bool DelServicio = false);

        /// <summary>EF envuelve las fallas transitorias de SQL Server (deadlock, conexión) en InvalidOperationException.</summary>
        internal static bool EsFallaDeBase(Exception ex)
        {
            for (var interna = ex.InnerException; interna != null; interna = interna.InnerException)
                if (interna is DbException or DbUpdateException)
                    return true;
            return false;
        }

        /// <summary>Estado del contrato: SI o NO, nada más (un valor raro no puede dejar activo lo que era inactivo).</summary>
        private static bool Activo(FilaPaquete fila) => fila.Requerido("activo") switch
        {
            "SI" => true,
            "NO" => false,
            var otro => throw new FormatException($"Fila {fila.Numero}: «activo» tiene que ser SI o NO, no «{otro}»."),
        };

        private delegate Task<ResultadoFila> CrearFila(Corrida corrida, FilaPaquete fila, CancellationToken ct);

        /// <summary>
        /// Procesa un archivo por lotes. En aplicar, cada lote es una transacción: las altas, sus registros de origen y su
        /// revalidación se confirman juntos; si algo falla, el lote se revierte y la corrida se detiene.
        /// </summary>
        private async Task ProcesarAsync(
            Corrida corrida, string archivo, EntidadMaestra entidad, IReadOnlyList<FilaPaquete> filas, CrearFila crear, CancellationToken ct)
        {
            var conteo = new ConteoEntidad { Filas = filas.Count };
            corrida.Informe.PorEntidad[archivo] = conteo;
            var detalle = 0;

            foreach (var bloque in filas.Chunk(corrida.TamanioLote))
            {
                await using var tx = corrida.Simular ? null : await _db.Database.BeginTransactionAsync(ct);
                var creados = new List<int>();
                var nuevosIds = new List<((EntidadMaestra, string) Clave, int Id, string Hash, string? HashNormalizado)>();
                // Se suma al total recién confirmado el bloque: uno revertido no cuenta como creado.
                var delBloque = new ConteoEntidad();
                foreach (var fila in bloque)
                {
                    var clave = (entidad, fila.ClaveOrigen);
                    ResultadoFila resultado;
                    if (corrida.Hashes.TryGetValue(clave, out var hashPrevio))
                    {
                        var mismoOrigen = string.Equals(hashPrevio, fila.Requerido("hash_origen"), StringComparison.OrdinalIgnoreCase);
                        var mismaForma = corrida.HashesNormalizados.GetValueOrDefault(clave) is not { } previoNormalizado
                            || string.Equals(previoNormalizado, fila["hash_normalizado"], StringComparison.OrdinalIgnoreCase);
                        resultado = mismoOrigen && mismaForma
                            ? new ResultadoFila(AccionImportacionItem.SinCambios, corrida.Ids[clave], null)
                            : new ResultadoFila(AccionImportacionItem.OrigenModificado, corrida.Ids[clave], mismoOrigen
                                ? "El paquete cambió cómo se importa este registro (una decisión nueva): no se pisa lo que hay en el ERP."
                                : "El origen cambió desde la importación anterior: no se pisa lo que hay en el ERP.");
                    }
                    else
                    {
                        try
                        {
                            resultado = await crear(corrida, fila, ct);
                        }
                        catch (InvalidOperationException ex) when (!EsFallaDeBase(ex))
                        {
                            // Rechazo de una regla del servicio canónico antes de guardar (p. ej. el mismo CUIL en otro cliente):
                            // la fila no se crea y la corrida sigue. Una falla de la base (deadlock, conexión caída, que EF
                            // también envuelve en InvalidOperationException) no: pudo dejar la transacción revertida en el
                            // servidor, así que se propaga, se revierte el lote y la corrida se detiene.
                            DescartarAltaPendiente();
                            resultado = Error(ex.Message, delServicio: true);
                        }
                        catch (FormatException ex)
                        {
                            // Un dato fuera del contrato (falta un obligatorio, un importe o un estado inválido): esa fila no
                            // se importa y la corrida sigue.
                            DescartarAltaPendiente();
                            resultado = Error(ex.Message);
                        }
                    }

                    switch (resultado.Accion)
                    {
                        case AccionImportacionItem.Crear:
                            if (resultado.Vinculado) delBloque.Vinculados++; else delBloque.Creados++;
                            await RegistrarOrigenAsync(corrida, entidad, fila, resultado.EntidadId!.Value, ct);
                            nuevosIds.Add((clave, resultado.EntidadId.Value, fila.Requerido("hash_origen"), fila["hash_normalizado"]));
                            creados.Add(resultado.EntidadId.Value);
                            if (Activo(fila)) delBloque.Activos++; else delBloque.Inactivos++;
                            break;
                        case AccionImportacionItem.SinCambios:
                            delBloque.SinCambios++;
                            break;
                        case AccionImportacionItem.OrigenModificado:
                            delBloque.OrigenModificado++;
                            break;
                        case AccionImportacionItem.Conflicto:
                            delBloque.Conflictos++;
                            break;
                        default:
                            delBloque.Errores++;
                            break;
                    }

                    if (resultado.Accion != AccionImportacionItem.Crear)
                    {
                        _db.ImportacionLoteItems.Add(new ImportacionLoteItem
                        {
                            ImportacionLoteId = corrida.Lote.Id,
                            Fila = fila.Numero,
                            EntidadTipo = entidad,
                            EntidadId = resultado.EntidadId,
                            ClaveOrigen = fila.ClaveOrigen,
                            Accion = resultado.Accion,
                            Mensaje = Recortar(resultado.Mensaje, 1000),
                            CreatedBy = corrida.Usuario,
                        });
                        // El mensaje de un servicio puede nombrar a otro cliente (el mismo CUIL): el informe no lleva datos
                        // personales, así que muestra solo la acción; el mensaje completo queda en el ítem del lote.
                        if (resultado.Accion is not (AccionImportacionItem.SinCambios) && detalle++ < 50)
                            corrida.Informe.Detalle.Add(resultado.DelServicio
                                ? $"{archivo} {fila.ClaveOrigen}: {resultado.Accion} — rechazado por una regla del ERP (detalle en el lote {corrida.Lote.Id}, fila {fila.Numero})."
                                : $"{archivo} {fila.ClaveOrigen}: {resultado.Accion} — {resultado.Mensaje}");
                    }
                }

                await _db.SaveChangesAsync(ct);
                if (creados.Count > 0)
                    await RevalidadorCalidad.RevalidarAsync(_db, entidad, creados, OrigenInconsistencia.Importacion, corrida.Usuario, ct);

                if (tx != null)
                    await tx.CommitAsync(ct);

                // Recién confirmado el lote se dan por buenos sus ids (un lote revertido no deja referencias).
                foreach (var (clave, id, hash, hashNormalizado) in nuevosIds)
                {
                    corrida.Ids[clave] = id;
                    corrida.Hashes[clave] = hash;
                    corrida.HashesNormalizados[clave] = hashNormalizado;
                }
                conteo.Sumar(delBloque);
                // Lo guardado (confirmado o, al simular, dentro de la transacción) no se sigue rastreando.
                _db.ChangeTracker.Clear();
            }

            if (!conteo.Concilia)
                corrida.Informe.Errores.Add($"{archivo}: las filas no concilian con los resultados.");
        }

        /// <summary>Quita del contexto lo agregado por una fila rechazada; lo de filas anteriores (origen, ítems) se conserva.</summary>
        private void DescartarAltaPendiente()
        {
            foreach (var entrada in _db.ChangeTracker.Entries()
                         .Where(e => e.State == EntityState.Added
                                     && e.Entity is not (RegistroOrigen or ImportacionLoteItem or ImportacionLote or InconsistenciaDato))
                         .ToList())
                entrada.State = EntityState.Detached;
        }

        private async Task RegistrarOrigenAsync(Corrida corrida, EntidadMaestra entidad, FilaPaquete fila, int entidadId, CancellationToken ct)
        {
            // Minimización de datos personales (N-22, decisión del 2026-12-25): de clientes y proveedores no se guardan los valores
            // originales ni los normalizados. Los originales pueden traer notas comerciales, referencias del domicilio u
            // ocupación, que no se migran. Los normalizados (contactos y domicilio) ya están en la ficha: guardarlos acá dejaría una
            // copia que no se corrige con ella. La trazabilidad queda en ClaveOrigen, los hashes y MotivosEstado.
            var esPersona = entidad is EntidadMaestra.Cliente or EntidadMaestra.Proveedor;
            var datos = new DatosOrigenRegistro
            {
                Origen = esPersona ? new SortedDictionary<string, string?>(StringComparer.Ordinal) : fila.Origen(),
                Importado = esPersona ? new SortedDictionary<string, string?>(StringComparer.Ordinal) : fila.Normalizadas(),
                Reglas = corrida.ReglasOrigenPorClave.GetValueOrDefault(fila.ClaveOrigen) ?? new List<string>(),
            };
            _db.RegistrosOrigen.Add(new RegistroOrigen
            {
                SistemaOrigen = corrida.Paquete.SistemaOrigen,
                EntidadTipo = entidad,
                ClaveOrigen = fila.ClaveOrigen,
                EntidadId = entidadId,
                CodigoAsignado = fila["codigo_erp"],
                HashOrigen = fila.Requerido("hash_origen"),
                HashNormalizado = fila.Requerido("hash_normalizado"),
                DatosOrigen = datos.Serializar(),
                MotivosEstado = Recortar(fila["motivos_estado"], 500),
                ImportacionLoteId = corrida.Lote.Id,
                FechaImportacion = DateTime.UtcNow,
                CreatedBy = corrida.Usuario,
            });
            await Task.CompletedTask;
        }

        // ------------------------------------------------------------------ altas por entidad

        private static ResultadoFila Error(string mensaje, bool delServicio = false) =>
            new(AccionImportacionItem.Error, null, mensaje, DelServicio: delServicio);
        private static ResultadoFila Conflicto(string mensaje, int? id = null) => new(AccionImportacionItem.Conflicto, id, mensaje);

        private static string? Validar(object viewModel, params string[] ignorar)
        {
            var errores = new List<ValidationResult>();
            Validator.TryValidateObject(viewModel, new ValidationContext(viewModel), errores, validateAllProperties: true);
            var relevantes = errores.Where(e => !e.MemberNames.Any(m => ignorar.Contains(m))).ToList();
            return relevantes.Count == 0
                ? null
                : string.Join(" ", relevantes.Select(e => $"[{string.Join(",", e.MemberNames)}] {e.ErrorMessage}"));
        }

        private async Task<ResultadoFila> CrearCategoriaAsync(Corrida corrida, FilaPaquete fila, CancellationToken ct)
        {
            var codigo = fila.Requerido("codigo_erp");
            int? padre = null;
            if (fila["categoria_clave_origen"] is { } clavePadre)
            {
                if (!corrida.Ids.TryGetValue((EntidadMaestra.Categoria, clavePadre), out var idPadre))
                    return Error($"La categoría padre {clavePadre} no está importada.");
                padre = idPadre;
            }

            var vm = new CategoriaViewModel
            {
                Codigo = codigo, Nombre = fila.Requerido("nombre"), Descripcion = fila["descripcion"], ParentId = padre,
                Activo = Activo(fila),
            };
            if (Validar(vm) is { } error)
                return Error(error);
            if (await _db.Categorias.AnyAsync(c => c.Codigo == codigo && !c.IsDeleted, ct))
                return Conflicto($"Ya existe una categoría con el código {codigo} sin vínculo de origen.");

            // Igual que CategoriaController.Create: el formulario se copia campo a campo.
            var categoria = new Categoria
            {
                Codigo = vm.Codigo, Nombre = vm.Nombre, Descripcion = vm.Descripcion, ParentId = vm.ParentId, Activo = vm.Activo,
                CreatedBy = corrida.Usuario,
            };
            await _categorias.CreateAsync(categoria);
            return new ResultadoFila(AccionImportacionItem.Crear, categoria.Id, null);
        }

        private async Task<ResultadoFila> CrearMarcaAsync(Corrida corrida, FilaPaquete fila, CancellationToken ct)
        {
            var codigo = fila.Requerido("codigo_erp");
            if (fila.Si("reutiliza_sembrada"))
            {
                // D-08: equivalencia declarada en el paquete con el nombre sembrado; se vincula, no se crea ni se modifica.
                var sembrada = await _db.Marcas.AsNoTracking().FirstOrDefaultAsync(m => m.Codigo == codigo && !m.IsDeleted, ct);
                if (sembrada == null)
                    return Error($"No existe la marca sembrada {codigo}.");
                if (await _db.RegistrosOrigen.AnyAsync(r => r.EntidadTipo == EntidadMaestra.Marca && r.EntidadId == sembrada.Id, ct))
                    return Conflicto($"La marca sembrada {codigo} ya está vinculada a otra clave de origen.", sembrada.Id);
                return new ResultadoFila(AccionImportacionItem.Crear, sembrada.Id, "Vinculada a la marca sembrada.", Vinculado: true);
            }

            var vm = new MarcaViewModel
            {
                Codigo = codigo, Nombre = fila.Requerido("nombre"), Descripcion = fila["descripcion"], PaisOrigen = fila["pais_origen"],
                Activo = Activo(fila),
            };
            if (Validar(vm) is { } error)
                return Error(error);
            if (await _db.Marcas.AnyAsync(m => m.Codigo == codigo && !m.IsDeleted, ct))
                return Conflicto($"Ya existe una marca con el código {codigo} sin vínculo de origen.");

            // Igual que MarcaController.Create: el formulario se copia campo a campo.
            var marca = new Marca
            {
                Codigo = vm.Codigo, Nombre = vm.Nombre, Descripcion = vm.Descripcion, PaisOrigen = vm.PaisOrigen, Activo = vm.Activo,
                CreatedBy = corrida.Usuario,
            };
            await _marcas.CreateAsync(marca);
            return new ResultadoFila(AccionImportacionItem.Crear, marca.Id, null);
        }

        private async Task<ResultadoFila> CrearProveedorAsync(Corrida corrida, FilaPaquete fila, CancellationToken ct)
        {
            var vm = new ProveedorViewModel
            {
                Cuit = fila.Requerido("cuit"),
                RazonSocial = fila.Requerido("razon_social"),
                NombreFantasia = fila["nombre_fantasia"],
                Email = fila["email"],
                Telefono = fila["telefono"],
                Direccion = fila["direccion"],
                Ciudad = fila["ciudad"],
                Provincia = fila["provincia"],
                CodigoPostal = fila["codigo_postal"],
                Contacto = fila["contacto"],
                Activo = Activo(fila),
            };
            if (fila.Si("cuit_provisional") != ValoresProvisionales.EsCuitProvisional(vm.Cuit))
                return Error("La marca cuit_provisional no coincide con el CUIT.");
            if (Validar(vm) is { } error)
                return Error(error);
            if (await _proveedores.ExistsCuitAsync(vm.Cuit))
                return Conflicto("Ya existe un proveedor con ese CUIT sin vínculo de origen.");

            var proveedor = _mapper.Map<Proveedor>(vm);
            proveedor.CreatedBy = corrida.Usuario;
            await _proveedores.CreateAsync(proveedor);
            return new ResultadoFila(AccionImportacionItem.Crear, proveedor.Id, null);
        }

        private async Task<ResultadoFila> CrearProductoAsync(
            Corrida corrida, FilaPaquete fila, List<FilaPaquete>? caracteristicas, CancellationToken ct)
        {
            var codigo = fila.Requerido("codigo_erp");
            if (!corrida.Ids.TryGetValue((EntidadMaestra.Categoria, fila.Requerido("categoria_clave_origen")), out var categoriaId))
                return Error("La categoría del producto no está importada.");
            int? subcategoriaId = null;
            if (fila["subcategoria_clave_origen"] is { } claveSub)
            {
                if (!corrida.Ids.TryGetValue((EntidadMaestra.Categoria, claveSub), out var idSub))
                    return Error("La subcategoría del producto no está importada.");
                subcategoriaId = idSub;
            }
            if (!corrida.Ids.TryGetValue((EntidadMaestra.Marca, fila.Requerido("marca_clave_origen")), out var marcaId))
                return Error("La marca del producto no está importada.");
            if (!corrida.AlicuotasPorCodigo.TryGetValue(fila.Requerido("alicuota_iva_codigo"), out var alicuotaId))
                return Error($"No existe la alícuota {fila["alicuota_iva_codigo"]}.");

            var precioVenta = Decimal(fila.Requerido("precio_venta"));
            var motivos = (fila["motivos_estado"] ?? string.Empty).Split('|', StringSplitOptions.RemoveEmptyEntries);
            var activo = Activo(fila);
            var vm = new ProductoViewModel
            {
                Codigo = codigo,
                Nombre = fila.Requerido("nombre"),
                Descripcion = fila["descripcion"],
                CategoriaId = categoriaId,
                SubcategoriaId = subcategoriaId,
                MarcaId = marcaId,
                PrecioCompra = Decimal(fila.Requerido("costo_compra_con_iva")),
                PrecioVenta = precioVenta,
                AlicuotaIVAId = alicuotaId,
                PorcentajeIVA = corrida.PorcentajePorAlicuota[alicuotaId],
                StockMinimo = Decimal(fila["stock_minimo"] ?? "0"),
                StockActual = 0m,
                Activo = activo,
                RequiereNumeroSerie = fila.Si("requiere_numero_serie"),
                Caracteristicas = (caracteristicas ?? new List<FilaPaquete>())
                    .Select(c => new ProductoCaracteristicaViewModel { Nombre = c.Requerido("nombre"), Valor = c.Requerido("valor") })
                    .ToList(),
            };

            // DEC-04: un producto sin precio se importa inactivo y con su motivo; el formulario exige precio para vender.
            var precioFaltanteAutorizado = precioVenta == 0m && !activo && motivos.Contains("PRD_PRECIO_FALTANTE");
            if (precioVenta == 0m && !precioFaltanteAutorizado)
                return Error("Precio de venta 0 sin el motivo PRD_PRECIO_FALTANTE en un producto inactivo.");
            if (Validar(vm, precioFaltanteAutorizado ? new[] { nameof(ProductoViewModel.PrecioVenta) } : Array.Empty<string>()) is { } error)
                return Error(error);
            if (await _productos.ExistsCodigoAsync(codigo))
                return Conflicto($"Ya existe un producto con el código {codigo} sin vínculo de origen.");

            var producto = _mapper.Map<Producto>(vm);
            producto.UnidadMedida = fila["unidad_medida"] ?? producto.UnidadMedida;
            producto.CreatedBy = corrida.Usuario;
            await _productos.ResolverIvaVentaAsync(producto);
            await _productos.CreateAsync(producto);
            return new ResultadoFila(AccionImportacionItem.Crear, producto.Id, null);
        }

        private async Task<ResultadoFila> CrearClienteAsync(Corrida corrida, FilaPaquete fila, CancellationToken ct)
        {
            if (!Enum.TryParse<CondicionIvaCliente>(PascalCase(fila.Requerido("condicion_iva")), out var condicion) || !Enum.IsDefined(condicion))
                return Error($"Condición frente al IVA desconocida: {fila["condicion_iva"]}.");

            var vm = new ClienteViewModel
            {
                TipoDocumento = fila.Requerido("tipo_documento"),
                NumeroDocumento = fila.Requerido("numero_documento"),
                Apellido = fila.Requerido("apellido"),
                Nombre = fila.Requerido("nombre"),
                Telefono = fila["telefono"],
                TelefonoAlternativo = fila["telefono_alternativo"],
                Email = fila["email"],
                Domicilio = fila.Requerido("domicilio"),
                Localidad = fila["localidad"],
                Provincia = fila["provincia"],
                CodigoPostal = fila["codigo_postal"],
                CondicionIva = condicion,
                Activo = Activo(fila),
            };
            vm.CuilCuit = fila["cuil_cuit"];

            if (fila.Si("domicilio_provisional") != ValoresProvisionales.EsDomicilioProvisional(vm.Domicilio))
                return Error("La marca domicilio_provisional no coincide con el domicilio.");
            if (fila.Si("telefono_provisional") != ValoresProvisionales.TieneAreaProvisional(vm.Telefono)
                || fila.Si("telefono_alternativo_provisional") != ValoresProvisionales.TieneAreaProvisional(vm.TelefonoAlternativo))
                return Error("La marca de teléfono provisional no coincide con el teléfono.");
            if (Validar(vm) is { } error)
                return Error(error);

            var tipo = TiposDocumentoIdentidad.NormalizarTipo(vm.TipoDocumento) ?? vm.TipoDocumento;
            var numero = TiposDocumentoIdentidad.NormalizarNumero(tipo, vm.NumeroDocumento);
            var formas = TiposDocumentoIdentidad.FormasGuardadas(tipo, numero).ToList();
            if (await _db.Clientes.AnyAsync(c => !c.IsDeleted && c.TipoDocumento == tipo && formas.Contains(c.NumeroDocumento), ct))
                return Conflicto("Ya existe un cliente con ese tipo y número de documento sin vínculo de origen.");

            var cliente = _mapper.Map<Cliente>(vm);
            cliente.CreatedBy = corrida.Usuario;
            // DEC-13: el alta canónica fija el puntaje 0, que da el límite inicial configurado; no se toca ningún límite.
            await _clientes.CreateAsync(cliente);
            return new ResultadoFila(AccionImportacionItem.Crear, cliente.Id, null);
        }

        // ------------------------------------------------------------------ conciliación y cierre

        /// <summary>
        /// Compara las inconsistencias abiertas de lo importado con <c>inconsistencias/esperadas.csv</c>, por regla. Una
        /// diferencia no es un error: el ERP es la autoridad; se informa para revisar el paquete o la regla.
        /// </summary>
        private async Task ConciliarInconsistenciasAsync(Corrida corrida, CancellationToken ct)
        {
            var esperadas = new HashSet<(EntidadMaestra, int, string)>();
            foreach (var e in corrida.Paquete.Esperadas)
            {
                var entidad = EntidadDe(e.Entidad);
                if (entidad is { } ent && corrida.Ids.TryGetValue((ent, e.ClaveOrigen), out var id))
                    esperadas.Add((ent, id, e.Regla));
            }

            var ids = corrida.Ids.Values.ToHashSet();
            var abiertas = new HashSet<(EntidadMaestra, int, string)>();
            foreach (var grupo in corrida.Ids.GroupBy(kv => kv.Key.Item1))
            {
                var lista = grupo.Select(kv => kv.Value).Distinct().ToList();
                foreach (var parte in lista.Chunk(2000))
                {
                    var filas = await _db.InconsistenciasDatos.AsNoTracking()
                        .Where(i => i.EntidadTipo == grupo.Key && i.Estado == EstadoInconsistencia.Abierta && parte.Contains(i.EntidadId))
                        .Select(i => new { i.EntidadId, i.Regla })
                        .ToListAsync(ct);
                    foreach (var f in filas)
                        abiertas.Add((grupo.Key, f.EntidadId, f.Regla));
                }
            }

            foreach (var regla in esperadas.Select(e => e.Item3).Concat(abiertas.Select(a => a.Item3)).Distinct().Order())
            {
                var esp = esperadas.Where(e => e.Item3 == regla).ToHashSet();
                var det = abiertas.Where(a => a.Item3 == regla).ToHashSet();
                corrida.Informe.Inconsistencias[regla] = new ConciliacionRegla
                {
                    Esperadas = esp.Count,
                    Detectadas = det.Count,
                    SoloEsperadas = esp.Except(det).Count(),
                    SoloDetectadas = det.Except(esp).Count(),
                };
            }
            if (corrida.Informe.Inconsistencias.Values.Any(c => c.SoloEsperadas > 0 || c.SoloDetectadas > 0))
                corrida.Informe.Avisos.Add("Hay diferencias entre las inconsistencias esperadas por el paquete y las que detectó el ERP (ver Inconsistencias).");
        }

        private static EntidadMaestra? EntidadDe(string texto) =>
            EvaluadorCalidad.TextoComparable(texto) switch
            {
                "CLIENTE" => EntidadMaestra.Cliente,
                "PROVEEDOR" => EntidadMaestra.Proveedor,
                "PRODUCTO" => EntidadMaestra.Producto,
                "CATEGORIA" or "SUBCATEGORIA" => EntidadMaestra.Categoria,
                "MARCA" => EntidadMaestra.Marca,
                _ => null
            };

        private static void ResumirLote(ImportacionLote lote, InformeImportacionMaestros informe)
        {
            lote.Creados = informe.PorEntidad.Values.Sum(c => c.Creados + c.Vinculados);
            lote.SinCambios = informe.PorEntidad.Values.Sum(c => c.SinCambios + c.OrigenModificado);
            lote.Conflictos = informe.PorEntidad.Values.Sum(c => c.Conflictos);
            lote.Errores = informe.PorEntidad.Values.Sum(c => c.Errores) + informe.Errores.Count;
            lote.Resumen = JsonSerializer.Serialize(new
            {
                informe.Entidades, informe.PorEntidad, informe.Inconsistencias, informe.Errores, informe.Avisos
            });
        }

        private static InformeImportacionMaestros Terminar(InformeImportacionMaestros informe, bool exito = false)
        {
            informe.Exito = exito && informe.Errores.Count == 0;
            informe.Fin = DateTime.UtcNow;
            return informe;
        }

        /// <summary>Importe del contrato: punto decimal y sin separador de miles («15000,50» no es 1500050, es un error).</summary>
        private static decimal Decimal(string valor) =>
            decimal.Parse(valor, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);

        private static string? Recortar(string? texto, int maximo) =>
            texto is { Length: > 0 } t && t.Length > maximo ? t[..maximo] : texto;

        /// <summary>CONSUMIDOR_FINAL → ConsumidorFinal (enumeraciones del contrato del paquete).</summary>
        private static string PascalCase(string valor) =>
            string.Concat(valor.Split('_', StringSplitOptions.RemoveEmptyEntries)
                .Select(p => p.Length == 0 ? p : char.ToUpperInvariant(p[0]) + p[1..].ToLowerInvariant()));
    }
}
