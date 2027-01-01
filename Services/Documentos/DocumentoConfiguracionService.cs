using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Services.Interfaces;

namespace TheBuryProject.Services.Documentos
{
    /// <summary>
    /// Administración del sistema documental: tipos, plantillas (con versionado inmutable), reglas,
    /// paquetes y vista previa. Valida todo lo que el usuario configura (contenido, condiciones,
    /// variables) y deja traza de auditoría de cada cambio.
    /// </summary>
    public class DocumentoConfiguracionService : IDocumentoConfiguracionService
    {
        private const int MaxContenido = 100_000;
        private static readonly Regex CodigoRegex = new(@"^[A-Z0-9_]{2,50}$", RegexOptions.Compiled);
        private static readonly Regex PrefijoRegex = new(@"^[A-Z0-9]{2,10}$", RegexOptions.Compiled);

        private readonly AppDbContext _context;
        private readonly IDocumentoContextoBuilder _contextoBuilder;
        private readonly ISeguridadAuditoriaService _auditoria;
        private readonly ILogger<DocumentoConfiguracionService> _logger;
        private readonly IDocumentoPruebaDolaresBuilder? _pruebaDolares;
        private readonly TheBuryProject.Services.Moneda.ICriteriosDolares? _laboratorio;

        public DocumentoConfiguracionService(
            AppDbContext context,
            IDocumentoContextoBuilder contextoBuilder,
            ISeguridadAuditoriaService auditoria,
            ILogger<DocumentoConfiguracionService> logger,
            IDocumentoPruebaDolaresBuilder? pruebaDolares = null,
            TheBuryProject.Services.Moneda.ICriteriosDolares? laboratorio = null)
        {
            _pruebaDolares = pruebaDolares;
            _laboratorio = laboratorio;
            _context = context;
            _contextoBuilder = contextoBuilder;
            _auditoria = auditoria;
            _logger = logger;
        }

        private static DocumentoException Invalido(string mensaje) => new(DocumentoErrores.Operacion, mensaje);

        // VALID-L5: tope de longitud alineado con la columna. SQLite no lo hace cumplir; SQL Server falla al guardar por truncamiento.
        private static void Largo(string? valor, int maximo, string campo)
        {
            if (valor != null && valor.Trim().Length > maximo)
                throw Invalido($"{campo} no puede superar los {maximo} caracteres.");
        }

        // ------------------------------------------------------------------ Empresa

        private static readonly Regex IdentificadorFiscalRegex = new(@"^[0-9\-\.]{0,20}$", RegexOptions.Compiled);

        /// <summary>Datos de la empresa (sin interés por mora: ese valor sale de los punitorios vigentes).</summary>
        public async Task<EmpresaConfiguracion?> ObtenerEmpresaAsync()
        {
            // El interés por mora no es un dato de la empresa: se toma de los punitorios vigentes al emitir (InteresMoraContractual).
            return await _context.EmpresasConfiguracion.AsNoTracking().OrderBy(e => e.Id).FirstOrDefaultAsync();
        }

        public async Task<EmpresaConfiguracion> GuardarEmpresaAsync(EmpresaInput input)
        {
            string Requerido(string? valor, string campo)
                => string.IsNullOrWhiteSpace(valor) ? throw Invalido($"{campo} es obligatorio.") : valor.Trim();

            var nombre = Requerido(input.Nombre, "El nombre o razón social");
            var domicilio = Requerido(input.Domicilio, "El domicilio");
            var ciudad = Requerido(input.Ciudad, "La ciudad de firma");
            var jurisdiccion = Requerido(input.Jurisdiccion, "La jurisdicción");
            var cuit = string.IsNullOrWhiteSpace(input.Cuit) ? null : input.Cuit.Trim();
            // Documento del titular: cualquiera del catálogo (vacío = DNI), validado con la regla de su tipo y guardado sin espacios,
            // puntos ni guiones. Es la única fuente: la plantilla de contrato en uso lo copia de acá y no lo vuelve a validar.
            // El tipo solo se guarda si hay número.
            var dni = TiposDocumentoIdentidad.NormalizarOpcional(input.Dni);
            var tipoDocumento = dni == null ? null : TiposDocumentoIdentidad.NormalizarTipo(input.TipoDocumento) ?? TiposDocumentoIdentidad.Dni;

            if (cuit != null && !IdentificadorFiscalRegex.IsMatch(cuit))
                throw Invalido("El CUIT solo admite números, puntos y guiones.");

            // Forma del CUIT (11 dígitos, se admiten guiones).
            static int Digitos(string valor) => valor.Count(char.IsDigit);
            if (cuit != null && Digitos(cuit) != 11)
                throw Invalido("El CUIT debe tener 11 dígitos (se admiten guiones).");
            if (dni != null && TiposDocumentoIdentidad.Validar(tipoDocumento, dni, "documento del titular") is { } errorDocumento)
                throw Invalido(errorDocumento);

            Largo(nombre, 200, "El nombre o razón social");
            Largo(domicilio, 300, "El domicilio");
            Largo(ciudad, 120, "La ciudad de firma");
            Largo(jurisdiccion, 200, "La jurisdicción");
            Largo(input.NombreComercial, 200, "El nombre comercial");
            Largo(input.DomicilioCompleto, 300, "El domicilio completo");
            Largo(input.CondicionFiscalClientePorDefecto, 60, "La condición fiscal");

            string? Opcional(string? valor) => string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();
            var modoPagare = Opcional(input.PagareVencimientoModo);
            if (modoPagare != null && !PagareVencimientoModos.Todos.Contains(modoPagare))
                throw Invalido("El modo de vencimiento del pagaré no es válido.");
            if (modoPagare == PagareVencimientoModos.DiasDesdeOperacion && input.PagareVencimientoDias is null or <= 0)
                throw Invalido("Indique los días desde la operación (mayor a cero) para el vencimiento del pagaré.");
            if (input.PagareVencimientoDias is > 3650)
                throw Invalido("Los días de vencimiento del pagaré no pueden superar 3650.");

            await using var tx = await _context.Database.BeginTransactionAsync();
            try
            {
                await _context.ReservarPlantillasDeContratoAsync();
                var empresa = await _context.EmpresasConfiguracion.OrderBy(e => e.Id).FirstOrDefaultAsync();
                var esNueva = empresa == null;
                if (empresa == null)
                {
                    empresa = new EmpresaConfiguracion();
                    _context.EmpresasConfiguracion.Add(empresa);
                }

                empresa.Nombre = nombre;
                empresa.Cuit = cuit;
                empresa.Dni = dni;
                empresa.TipoDocumento = tipoDocumento;
                empresa.Domicilio = domicilio;
                empresa.Ciudad = ciudad;
                empresa.Jurisdiccion = jurisdiccion;
                // El interés por mora no se edita ni se copia acá: sale de los punitorios vigentes al emitir.
                empresa.NombreComercial = Opcional(input.NombreComercial);
                empresa.DomicilioCompleto = Opcional(input.DomicilioCompleto);
                empresa.CondicionFiscalClientePorDefecto = Opcional(input.CondicionFiscalClientePorDefecto);
                empresa.PagareVencimientoModo = modoPagare;
                empresa.PagareVencimientoDias = modoPagare == PagareVencimientoModos.DiasDesdeOperacion ? input.PagareVencimientoDias : null;

                // El contrato anterior valida y snapshotea estos datos desde su plantilla vigente.
                foreach (var legada in await _context.PlantillasContratoCredito.Where(p => p.Activa).ToListAsync())
                {
                    legada.NombreVendedor = nombre;
                    legada.CuitVendedor = cuit;
                    legada.DniVendedor = dni;
                    legada.TipoDocumentoVendedor = tipoDocumento;
                    legada.DomicilioVendedor = domicilio;
                    legada.CiudadFirma = ciudad;
                    legada.Jurisdiccion = jurisdiccion;
                }

                await _context.SaveChangesAsync();
                await tx.CommitAsync();
                await _auditoria.RegistrarEventoAsync("documentos", esNueva ? "crear-empresa" : "modificar-empresa", nameof(EmpresaConfiguracion), nombre);
                return empresa;
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }

        // ------------------------------------------------------------------ Tipos

        public Task<List<TipoDocumento>> ListarTiposAsync()
            => _context.TiposDocumento.AsNoTracking().OrderBy(t => t.Nombre).ToListAsync();

        public async Task<TipoDocumento> GuardarTipoAsync(TipoDocumentoInput input)
        {
            var codigo = (input.Codigo ?? string.Empty).Trim().ToUpperInvariant();
            var prefijo = (input.Prefijo ?? string.Empty).Trim().ToUpperInvariant();

            if (string.IsNullOrWhiteSpace(input.Nombre))
                throw Invalido("El nombre del tipo es obligatorio.");
            Largo(input.Nombre, 150, "El nombre del tipo");
            Largo(input.Descripcion, 500, "La descripción");
            if (!PrefijoRegex.IsMatch(prefijo))
                throw Invalido("El prefijo debe tener entre 2 y 10 letras o números (ej. REC).");

            TipoDocumento tipo;
            var esNuevo = input.Id == 0;
            if (esNuevo)
            {
                if (!CodigoRegex.IsMatch(codigo))
                    throw Invalido("El código debe tener entre 2 y 50 caracteres: letras mayúsculas, números o guion bajo.");
                if (await _context.TiposDocumento.AnyAsync(t => t.Codigo == codigo))
                    throw Invalido($"Ya existe un tipo con el código {codigo}.");
                await ValidarPrefijoLibreAsync(prefijo, idPropio: 0);

                tipo = new TipoDocumento { Codigo = codigo };
                _context.TiposDocumento.Add(tipo);
            }
            else
            {
                tipo = await _context.TiposDocumento.FirstOrDefaultAsync(t => t.Id == input.Id)
                    ?? throw Invalido("El tipo de documento no existe.");
                // Solo al cambiar el prefijo: una pareja que ya estaba repetida no impide editar otra cosa del tipo.
                if (NormalizarPrefijo(tipo.Prefijo) != prefijo)
                    await ValidarPrefijoLibreAsync(prefijo, tipo.Id);
            }

            tipo.Nombre = input.Nombre.Trim();
            tipo.Descripcion = string.IsNullOrWhiteSpace(input.Descripcion) ? null : input.Descripcion.Trim();
            tipo.Categoria = input.Categoria;
            tipo.Activo = input.Activo;
            tipo.PermiteMultiples = input.PermiteMultiples;
            tipo.RequiereFirma = input.RequiereFirma;
            tipo.Prefijo = prefijo;

            await _context.SaveChangesAsync();
            await _auditoria.RegistrarEventoAsync("documentos", esNuevo ? "crear-tipo" : "modificar-tipo", nameof(TipoDocumento), tipo.Codigo);
            return tipo;
        }

        private static string NormalizarPrefijo(string? prefijo) => (prefijo ?? string.Empty).Trim().ToUpperInvariant();

        /// <summary>
        /// B-3: los prefijos que ya comparten dos o más tipos (de antes de DF-10, que solo rechaza los nuevos) con los nombres de esos
        /// tipos, para avisarlo en la lista de tipos. No cambia nada: el prefijo lo corrige una persona con «Editar».
        /// </summary>
        public static IReadOnlyList<(string Prefijo, IReadOnlyList<string> Tipos)> PrefijosRepetidos(IEnumerable<TipoDocumento> tipos)
            => tipos
                .GroupBy(t => NormalizarPrefijo(t.Prefijo))
                .Where(g => g.Key.Length > 0 && g.Count() > 1)
                .OrderBy(g => g.Key, StringComparer.Ordinal)
                .Select(g => (g.Key, (IReadOnlyList<string>)g.Select(t => t.Nombre).OrderBy(n => n, StringComparer.CurrentCulture).ToList()))
                .ToList();

        /// <summary>
        /// DF-10: el número es «prefijo-período-contador» con un contador por tipo (<see cref="DocumentoNumeracionService"/>), así que
        /// dos tipos con el mismo prefijo darían los mismos números. Cuentan los demás tipos no eliminados, activos o inactivos.
        /// Los prefijos de numeración de ventas y otros comprobantes (<c>PrefijosNumeracion</c>) son otra numeración y no se comparan.
        /// </summary>
        private async Task ValidarPrefijoLibreAsync(string prefijo, int idPropio)
        {
            // Son pocos tipos: se normalizan en memoria para no depender de la intercalación de la base.
            var otros = await _context.TiposDocumento.AsNoTracking()
                .Where(t => t.Id != idPropio)
                .Select(t => new { t.Nombre, t.Prefijo })
                .ToListAsync();
            var enUso = otros.FirstOrDefault(t => NormalizarPrefijo(t.Prefijo) == prefijo);
            if (enUso != null)
                throw Invalido($"El prefijo {prefijo} ya lo usa el tipo «{enUso.Nombre}». Elegí otro: con el mismo prefijo, los dos tipos darían los mismos números.");
        }

        // ------------------------------------------------------------------ Plantillas

        public Task<List<PlantillaDocumento>> ListarPlantillasAsync(int? tipoDocumentoId = null)
            => _context.PlantillasDocumento.AsNoTracking()
                .Include(p => p.TipoDocumento)
                .Where(p => tipoDocumentoId == null || p.TipoDocumentoId == tipoDocumentoId)
                .OrderBy(p => p.TipoDocumento.Nombre).ThenBy(p => p.Nombre)
                .ToListAsync();

        public Task<PlantillaDocumento?> ObtenerPlantillaAsync(int id)
            => _context.PlantillasDocumento.AsNoTracking()
                .Include(p => p.TipoDocumento)
                .Include(p => p.Versiones.OrderByDescending(v => v.Numero))
                .FirstOrDefaultAsync(p => p.Id == id);

        public async Task<PlantillaDocumentoVersion?> ObtenerVersionVigenteAsync(int plantillaId)
        {
            var actual = await _context.PlantillasDocumento.AsNoTracking()
                .Where(p => p.Id == plantillaId).Select(p => p.VersionActual).FirstOrDefaultAsync();
            return await _context.PlantillasDocumentoVersion.AsNoTracking()
                .FirstOrDefaultAsync(v => v.PlantillaDocumentoId == plantillaId && v.Numero == actual);
        }

        public async Task<PlantillaDocumento> GuardarPlantillaAsync(PlantillaDocumentoInput input)
        {
            var codigo = (input.Codigo ?? string.Empty).Trim().ToUpperInvariant();
            var contenido = DocumentoSeeder.NormalizarTexto(input.Contenido);
            var requeridas = NormalizarLista(input.VariablesRequeridas);
            var firmantes = NormalizarLista(input.FirmantesRequeridos, minusculas: true);

            if (string.IsNullOrWhiteSpace(input.Nombre))
                throw Invalido("El nombre de la plantilla es obligatorio.");
            Largo(input.Nombre, 150, "El nombre de la plantilla");
            Largo(input.Descripcion, 500, "La descripción");
            Largo(input.FirmantesRequeridos, 200, "Los firmantes requeridos");
            Largo(input.VariablesRequeridas, 1000, "Las variables requeridas");
            Largo(input.ComentarioVersion, 300, "El comentario de versión");
            if (input.Copias is < 1 or > 5)
                throw Invalido("Las copias deben estar entre 1 y 5.");
            if (input.VigenteHasta.HasValue && input.VigenteHasta.Value.Date < input.VigenteDesde.Date)
                throw Invalido("La vigencia hasta no puede ser anterior a la vigencia desde.");

            var erroresContenido = ValidarContenido(contenido, requeridas);
            if (erroresContenido.Count > 0)
                throw Invalido(string.Join(" ", erroresContenido));

            if (!await _context.TiposDocumento.AnyAsync(t => t.Id == input.TipoDocumentoId))
                throw Invalido("El tipo de documento no existe.");

            await using var tx = await _context.Database.BeginTransactionAsync();
            try
            {
                PlantillaDocumento plantilla;
                var esNueva = input.Id == 0;
                string accion;

                if (esNueva)
                {
                    if (!CodigoRegex.IsMatch(codigo))
                        throw Invalido("El código debe tener entre 2 y 50 caracteres: letras mayúsculas, números o guion bajo.");
                    if (await _context.PlantillasDocumento.AnyAsync(p => p.Codigo == codigo))
                        throw Invalido($"Ya existe una plantilla con el código {codigo}.");

                    plantilla = new PlantillaDocumento { Codigo = codigo, TipoDocumentoId = input.TipoDocumentoId };
                    _context.PlantillasDocumento.Add(plantilla);
                    accion = "crear-plantilla";
                }
                else
                {
                    plantilla = await _context.PlantillasDocumento.FirstOrDefaultAsync(p => p.Id == input.Id)
                        ?? throw Invalido("La plantilla no existe.");
                    accion = "modificar-plantilla";
                }

                plantilla.Nombre = input.Nombre.Trim();
                plantilla.Descripcion = string.IsNullOrWhiteSpace(input.Descripcion) ? null : input.Descripcion.Trim();
                plantilla.Activa = input.Activa;
                plantilla.VigenteDesde = DateTime.SpecifyKind(input.VigenteDesde.Date, DateTimeKind.Utc);
                plantilla.VigenteHasta = input.VigenteHasta.HasValue ? DateTime.SpecifyKind(input.VigenteHasta.Value.Date, DateTimeKind.Utc) : null;
                plantilla.RequiereFirma = input.RequiereFirma;
                plantilla.FirmantesRequeridos = string.IsNullOrEmpty(firmantes) ? null : firmantes;
                plantilla.Copias = input.Copias;

                var versionActual = esNueva
                    ? null
                    : await _context.PlantillasDocumentoVersion.AsNoTracking()
                        .FirstOrDefaultAsync(v => v.PlantillaDocumentoId == plantilla.Id && v.Numero == plantilla.VersionActual);

                var cambioContenido = versionActual == null
                    || DocumentoSeeder.NormalizarTexto(versionActual.Contenido) != contenido
                    || (versionActual.VariablesRequeridas ?? string.Empty) != requeridas;

                await _context.SaveChangesAsync();

                if (cambioContenido)
                {
                    var siguiente = (await _context.PlantillasDocumentoVersion.IgnoreQueryFilters()
                        .Where(v => v.PlantillaDocumentoId == plantilla.Id)
                        .MaxAsync(v => (int?)v.Numero) ?? 0) + 1;

                    _context.PlantillasDocumentoVersion.Add(new PlantillaDocumentoVersion
                    {
                        PlantillaDocumentoId = plantilla.Id,
                        Numero = siguiente,
                        Contenido = contenido,
                        VariablesRequeridas = string.IsNullOrEmpty(requeridas) ? null : requeridas,
                        Comentario = string.IsNullOrWhiteSpace(input.ComentarioVersion) ? null : input.ComentarioVersion.Trim()
                    });
                    plantilla.VersionActual = siguiente;
                    await _context.SaveChangesAsync();
                    if (!esNueva) accion = "nueva-version-plantilla";
                }

                await tx.CommitAsync();
                await _auditoria.RegistrarEventoAsync("documentos", accion, nameof(PlantillaDocumento),
                    $"{plantilla.Codigo} v{plantilla.VersionActual}");
                return plantilla;
            }
            catch (DbUpdateException ex)
            {
                await tx.RollbackAsync();
                _logger.LogWarning(ex, "Conflicto al guardar la plantilla {Codigo}", codigo);
                throw Invalido("No se pudo guardar la plantilla: otra persona la modificó al mismo tiempo. Recargue e intente de nuevo.");
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }

        public async Task SetPlantillaActivaAsync(int id, bool activa)
        {
            var plantilla = await _context.PlantillasDocumento.FirstOrDefaultAsync(p => p.Id == id)
                ?? throw Invalido("La plantilla no existe.");
            plantilla.Activa = activa;
            await _context.SaveChangesAsync();
            await _auditoria.RegistrarEventoAsync("documentos", activa ? "activar-plantilla" : "desactivar-plantilla",
                nameof(PlantillaDocumento), plantilla.Codigo);
        }

        public async Task<PlantillaDocumento> RestaurarVersionAsync(int plantillaId, int numeroVersion)
        {
            var plantilla = await _context.PlantillasDocumento.AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == plantillaId) ?? throw Invalido("La plantilla no existe.");
            var version = await _context.PlantillasDocumentoVersion.AsNoTracking()
                .FirstOrDefaultAsync(v => v.PlantillaDocumentoId == plantillaId && v.Numero == numeroVersion)
                ?? throw Invalido("La versión indicada no existe.");

            return await GuardarPlantillaAsync(new PlantillaDocumentoInput
            {
                Id = plantilla.Id,
                TipoDocumentoId = plantilla.TipoDocumentoId,
                Codigo = plantilla.Codigo,
                Nombre = plantilla.Nombre,
                Descripcion = plantilla.Descripcion,
                Activa = plantilla.Activa,
                VigenteDesde = plantilla.VigenteDesde,
                VigenteHasta = plantilla.VigenteHasta,
                RequiereFirma = plantilla.RequiereFirma,
                FirmantesRequeridos = plantilla.FirmantesRequeridos,
                Copias = plantilla.Copias,
                Contenido = version.Contenido,
                VariablesRequeridas = version.VariablesRequeridas,
                ComentarioVersion = $"Restaurada desde la versión {numeroVersion}"
            });
        }

        /// <summary>Errores del contenido de una plantilla (sintaxis, variables, requeridas, contenido peligroso).</summary>
        public static List<string> ValidarContenido(string contenido, string? requeridas)
        {
            var errores = new List<string>();
            if (string.IsNullOrWhiteSpace(contenido))
                errores.Add("El contenido de la plantilla es obligatorio.");
            if (contenido.Length > MaxContenido)
                errores.Add($"El contenido supera el máximo de {MaxContenido} caracteres.");
            if (Regex.IsMatch(contenido, @"<\s*(script|iframe|object|embed)\b", RegexOptions.IgnoreCase) ||
                Regex.IsMatch(contenido, @"javascript\s*:", RegexOptions.IgnoreCase))
                errores.Add("El contenido no puede incluir scripts ni elementos activos.");

            errores.AddRange(PlantillaRenderer.Validar(contenido));

            foreach (var req in (requeridas ?? string.Empty).Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
                if (!CatalogoDocumento.EsTokenConocido(req))
                    errores.Add($"La variable requerida '{req}' no existe.");

            return errores;
        }

        private static string NormalizarLista(string? valor, bool minusculas = false)
        {
            var items = (valor ?? string.Empty)
                .Split(new[] { ',', ';' }, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .Select(x => minusculas ? x.ToLowerInvariant() : x)
                .Distinct(StringComparer.OrdinalIgnoreCase);
            return string.Join(",", items);
        }

        // ------------------------------------------------------------------ Reglas

        public Task<List<ReglaDocumento>> ListarReglasAsync()
            => _context.ReglasDocumento.AsNoTracking()
                .Include(r => r.PlantillaDocumento)
                .Include(r => r.PaqueteDocumental)
                .OrderBy(r => r.EventoCodigo).ThenByDescending(r => r.Prioridad).ThenBy(r => r.Id)
                .ToListAsync();

        public Task<ReglaDocumento?> ObtenerReglaAsync(int id)
            => _context.ReglasDocumento.AsNoTracking()
                .Include(r => r.PlantillaDocumento).Include(r => r.PaqueteDocumental)
                .FirstOrDefaultAsync(r => r.Id == id);

        public async Task<ReglaDocumento> GuardarReglaAsync(ReglaDocumentoInput input)
        {
            if (string.IsNullOrWhiteSpace(input.Nombre))
                throw Invalido("El nombre de la regla es obligatorio.");
            Largo(input.Nombre, 150, "El nombre de la regla");
            Largo(input.EventoCodigo, 50, "El evento");
            Largo(input.GrupoExclusion, 50, "El grupo de exclusión");

            var evento = EventosDocumentales.Obtener(input.EventoCodigo)
                ?? throw Invalido("El evento indicado no existe.");

            if (input.Prioridad is < 0 or > 10000)
                throw Invalido("La prioridad debe estar entre 0 y 10000.");

            if ((input.PlantillaDocumentoId == null) == (input.PaqueteDocumentalId == null))
                throw Invalido("Indique una plantilla o un paquete documental (solo uno de los dos).");

            if (input.PlantillaDocumentoId is int pid && !await _context.PlantillasDocumento.AnyAsync(p => p.Id == pid))
                throw Invalido("La plantilla indicada no existe.");
            if (input.PaqueteDocumentalId is int qid && !await _context.PaquetesDocumentales.AnyAsync(p => p.Id == qid))
                throw Invalido("El paquete indicado no existe.");

            var condicionJson = string.IsNullOrWhiteSpace(input.CondicionJson) ? null : input.CondicionJson.Trim();
            var parse = CondicionDocumentoParser.Parsear(condicionJson);
            if (!parse.EsValida)
                throw Invalido("Condiciones inválidas: " + string.Join(" ", parse.Errores));

            // Los campos de la condición deben estar disponibles en el contexto de ese evento; si no,
            // la condición evaluaría siempre contra un valor vacío sin avisar.
            foreach (var campo in CamposUsados(parse.Condicion))
            {
                var info = CatalogoDocumento.Buscar(campo)!;
                if (info.Anclas != null && !info.Anclas.Contains(evento.Ancla))
                    throw Invalido($"El campo '{info.Etiqueta}' no está disponible para el evento '{evento.Nombre}'.");
            }

            ReglaDocumento regla;
            var esNueva = input.Id == 0;
            if (esNueva)
            {
                regla = new ReglaDocumento();
                _context.ReglasDocumento.Add(regla);
            }
            else
            {
                regla = await _context.ReglasDocumento.FirstOrDefaultAsync(r => r.Id == input.Id)
                    ?? throw Invalido("La regla no existe.");
            }

            regla.Nombre = input.Nombre.Trim();
            regla.EventoCodigo = evento.Codigo;
            regla.CondicionJson = condicionJson;
            regla.PlantillaDocumentoId = input.PlantillaDocumentoId;
            regla.PaqueteDocumentalId = input.PaqueteDocumentalId;
            regla.Prioridad = input.Prioridad;
            regla.Activa = input.Activa;
            regla.Obligatoria = input.Obligatoria;
            regla.GrupoExclusion = string.IsNullOrWhiteSpace(input.GrupoExclusion) ? null : input.GrupoExclusion.Trim();
            regla.ExigeFirmaParaContinuar = input.ExigeFirmaParaContinuar;

            await _context.SaveChangesAsync();
            await _auditoria.RegistrarEventoAsync("documentos", esNueva ? "crear-regla" : "modificar-regla",
                nameof(ReglaDocumento), $"{regla.Nombre} ({regla.EventoCodigo}) id={regla.Id}");
            return regla;
        }

        private static IEnumerable<string> CamposUsados(CondicionDocumento? c)
        {
            if (c == null) yield break;
            if (c.EsGrupo)
            {
                foreach (var h in c.Hijos)
                    foreach (var campo in CamposUsados(h))
                        yield return campo;
            }
            else if (c.Campo != null)
            {
                yield return c.Campo;
            }
        }

        public async Task SetReglaActivaAsync(int id, bool activa)
        {
            var regla = await _context.ReglasDocumento.FirstOrDefaultAsync(r => r.Id == id)
                ?? throw Invalido("La regla no existe.");
            regla.Activa = activa;
            await _context.SaveChangesAsync();
            await _auditoria.RegistrarEventoAsync("documentos", activa ? "activar-regla" : "desactivar-regla",
                nameof(ReglaDocumento), $"{regla.Nombre} id={regla.Id}");
        }

        public async Task EliminarReglaAsync(int id)
        {
            var regla = await _context.ReglasDocumento.FirstOrDefaultAsync(r => r.Id == id)
                ?? throw Invalido("La regla no existe.");
            regla.IsDeleted = true;
            regla.Activa = false;
            await _context.SaveChangesAsync();
            await _auditoria.RegistrarEventoAsync("documentos", "eliminar-regla", nameof(ReglaDocumento), $"{regla.Nombre} id={regla.Id}");
        }

        // ------------------------------------------------------------------ Paquetes

        public Task<List<PaqueteDocumental>> ListarPaquetesAsync()
            => _context.PaquetesDocumentales.AsNoTracking()
                .Include(p => p.Items.OrderBy(i => i.Orden)).ThenInclude(i => i.PlantillaDocumento)
                .OrderBy(p => p.Nombre).ToListAsync();

        public Task<PaqueteDocumental?> ObtenerPaqueteAsync(int id)
            => _context.PaquetesDocumentales.AsNoTracking()
                .Include(p => p.Items.OrderBy(i => i.Orden)).ThenInclude(i => i.PlantillaDocumento)
                .FirstOrDefaultAsync(p => p.Id == id);

        public async Task<PaqueteDocumental> GuardarPaqueteAsync(PaqueteDocumentalInput input)
        {
            var codigo = (input.Codigo ?? string.Empty).Trim().ToUpperInvariant();
            if (string.IsNullOrWhiteSpace(input.Nombre))
                throw Invalido("El nombre del paquete es obligatorio.");
            Largo(input.Nombre, 150, "El nombre del paquete");
            Largo(input.Descripcion, 500, "La descripción");

            var ids = input.PlantillaIds.Distinct().ToList();
            if (ids.Count == 0)
                throw Invalido("El paquete debe incluir al menos una plantilla.");

            var existentes = await _context.PlantillasDocumento.Where(p => ids.Contains(p.Id)).Select(p => p.Id).ToListAsync();
            if (existentes.Count != ids.Count)
                throw Invalido("Alguna de las plantillas del paquete no existe.");

            await using var tx = await _context.Database.BeginTransactionAsync();
            try
            {
                PaqueteDocumental paquete;
                var esNuevo = input.Id == 0;
                if (esNuevo)
                {
                    if (!CodigoRegex.IsMatch(codigo))
                        throw Invalido("El código debe tener entre 2 y 50 caracteres: letras mayúsculas, números o guion bajo.");
                    if (await _context.PaquetesDocumentales.AnyAsync(p => p.Codigo == codigo))
                        throw Invalido($"Ya existe un paquete con el código {codigo}.");
                    paquete = new PaqueteDocumental { Codigo = codigo };
                    _context.PaquetesDocumentales.Add(paquete);
                }
                else
                {
                    paquete = await _context.PaquetesDocumentales.Include(p => p.Items)
                        .FirstOrDefaultAsync(p => p.Id == input.Id) ?? throw Invalido("El paquete no existe.");
                    foreach (var item in paquete.Items.ToList())
                        _context.PaquetesDocumentalesItems.Remove(item);
                }

                paquete.Nombre = input.Nombre.Trim();
                paquete.Descripcion = string.IsNullOrWhiteSpace(input.Descripcion) ? null : input.Descripcion.Trim();
                paquete.Activo = input.Activo;
                await _context.SaveChangesAsync();

                var orden = 1;
                foreach (var plantillaId in ids)
                    _context.PaquetesDocumentalesItems.Add(new PaqueteDocumentalItem
                    {
                        PaqueteDocumentalId = paquete.Id,
                        PlantillaDocumentoId = plantillaId,
                        Orden = orden++
                    });

                await _context.SaveChangesAsync();
                await tx.CommitAsync();
                await _auditoria.RegistrarEventoAsync("documentos", esNuevo ? "crear-paquete" : "modificar-paquete",
                    nameof(PaqueteDocumental), paquete.Codigo);
                return paquete;
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }

        // ------------------------------------------------------------------ Vista previa

        public async Task<OperacionesParaVistaPrevia> ListarOperacionesRecientesAsync(int cantidad = 15)
        {
            // Fase 4.5: en el laboratorio también las operaciones de créditos en dólares, marcadas (su vista previa es solo de prueba, C-12). Fuera del
            // laboratorio no se listan (revisión de Codex): ni siquiera sus datos de cliente o importes llegan al selector.
            var enLaboratorio = _laboratorio is not null && _laboratorio.MotivoCriterioPendiente(TheBuryProject.Services.Moneda.CriterioPendienteDolares.ContratosYPagares) is null;
            var ventas = await (enLaboratorio ? _context.Ventas.ConCreditosEnDolares() : _context.Ventas.Where(v => v.Credito != null)).AsNoTracking()
                .Where(v => !v.IsDeleted && v.TipoPago == TheBuryProject.Models.Enums.TipoPago.CreditoPersonal && v.CreditoId != null)
                .OrderByDescending(v => v.Id)
                .Take(cantidad)
                .Select(v => new { v.Id, v.Numero, Cliente = v.Cliente!.Apellido + " " + v.Cliente.Nombre, v.Total,
                                   EnDolares = v.Credito != null && v.Credito.Modalidad == TheBuryProject.Models.Enums.ModalidadCredito.Dolares })
                .ToListAsync();

            var cobros = await (enLaboratorio ? _context.PagosCuota.ConCreditosEnDolares() : _context.PagosCuota).AsNoTracking()
                .Where(p => !p.IsDeleted)
                .OrderByDescending(p => p.Id)
                .Take(cantidad)
                .Select(p => new { p.Id, Cliente = p.Cuota.Credito.Cliente.Apellido + " " + p.Cuota.Credito.Cliente.Nombre, p.ImporteTotal, Cuota = p.Cuota.NumeroCuota,
                                   EnDolares = p.Cuota.Credito.Modalidad == TheBuryProject.Models.Enums.ModalidadCredito.Dolares })
                .ToListAsync();

            const string marcaUsd = " · crédito en dólares (solo vista de prueba)";
            return new OperacionesParaVistaPrevia
            {
                Ventas = ventas.Select(v => new OperacionVistaPrevia(v.Id, $"{v.Numero} · {v.Cliente.Trim()} · {FormatoArgentino.Importe(v.Total)}{(v.EnDolares ? marcaUsd : "")}")).ToList(),
                Cobros = cobros.Select(p => new OperacionVistaPrevia(p.Id, $"Pago {p.Id} · cuota {p.Cuota} · {p.Cliente.Trim()} · {FormatoArgentino.Importe(p.ImporteTotal)} cobrados{(p.EnDolares ? marcaUsd : "")}")).ToList()
            };
        }

        public async Task<DocumentoPreviewResultado> PrevisualizarAsync(
            string contenido, string? variablesRequeridas, string evento,
            int? ventaId = null, int? pagoCuotaId = null, int? cotizacionId = null)
        {
            var info = EventosDocumentales.Obtener(evento) ?? throw Invalido("El evento indicado no existe.");
            var errores = ValidarContenido(contenido ?? string.Empty, variablesRequeridas);

            var real = ventaId != null || pagoCuotaId != null || cotizacionId != null;
            var esPrueba = false;
            DocumentoContexto ctx;
            var origenReal = new DocumentoOrigen { VentaId = ventaId, PagoCuotaId = pagoCuotaId, CotizacionId = cotizacionId };
            if (real && _pruebaDolares != null && await _pruebaDolares.EsOperacionEnDolaresAsync(origenReal))
            {
                // Fase 4.5 (C-12): un crédito en dólares solo tiene vista previa DE PRUEBA, y solo en el laboratorio. Fuera de él no se muestra ningún dato.
                if (_laboratorio is not null && _laboratorio.MotivoCriterioPendiente(TheBuryProject.Services.Moneda.CriterioPendienteDolares.ContratosYPagares) is null)
                {
                    ctx = await _pruebaDolares.ConstruirPruebaDolaresAsync(info.Codigo, origenReal);
                    esPrueba = true;
                }
                else
                {
                    errores.Add(DocumentoContextoBuilder.MotivoC12);
                    ctx = DocumentoEjemplo.Construir(info.Ancla);
                    real = false;
                }
            }
            else if (real)
            {
                try
                {
                    ctx = await _contextoBuilder.ConstruirAsync(info.Codigo, origenReal);
                }
                catch (DocumentoException ex)
                {
                    errores.Add(ex.Message);
                    ctx = DocumentoEjemplo.Construir(info.Ancla);
                    real = false;
                }
            }
            else
            {
                ctx = DocumentoEjemplo.Construir(info.Ancla);
            }

            ctx.Set("documento.numero", "(sin asignar)");
            ctx.Set("recibo.numero", "(sin asignar)");
            ctx.Set("documento.fecha", RelojComercial.Sistema.InicioDiaComercial);
            ctx.Set("documento.fechaHora", RelojComercial.Sistema.AhoraComercial.ToString("dd/MM/yyyy HH:mm"));
            ctx.Set("documento.tipo", "(vista previa)");

            if (esPrueba)
                ctx.Set("documento.tipo", "(DOCUMENTO DE PRUEBA)");

            var render = PlantillaRenderer.Renderizar(contenido ?? string.Empty, ctx);
            return new DocumentoPreviewResultado
            {
                Texto = esPrueba
                    ? DocumentoContextoBuilder.LeyendaPrueba + Environment.NewLine + Environment.NewLine + render.Texto
                      + Environment.NewLine + Environment.NewLine + DocumentoContextoBuilder.LeyendaPrueba
                    : DocumentoDolares.ConPesosDeLaCotizacion(render.Texto, ctx),
                EsDocumentoDePrueba = esPrueba,
                ErroresPlantilla = errores,
                VariablesVacias = render.Vacias,
                VariablesNoResueltas = render.NoResueltas,
                RequeridasFaltantes = DocumentoService.VariablesFaltantes(variablesRequeridas, contenido, ctx),
                UsaDatosReales = real
            };
        }
    }
}
