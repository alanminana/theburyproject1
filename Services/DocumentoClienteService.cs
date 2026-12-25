using TheBuryProject.Validation;
using AutoMapper;
using Microsoft.EntityFrameworkCore;
using System.IO;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Services
{
    public class DocumentoClienteService : IDocumentoClienteService
    {
        #region Constructor y dependencias

        private readonly AppDbContext _context;
        private readonly IMapper _mapper;
        private readonly ILogger<DocumentoClienteService> _logger;
        private readonly IWebHostEnvironment _environment;
        private readonly IRelojComercial _reloj;
        private readonly ISeguridadAuditoriaService? _auditoria;
        private const string UPLOAD_FOLDER = "uploads/documentos-clientes";

        /// <summary>Marca en <see cref="Exception.Data"/> de los mensajes redactados para mostrarse al usuario.</summary>
        public const string MensajeParaUsuario = "MensajeParaUsuario";

        // Conserva el tipo InvalidOperationException: solo agrega la marca que lee el controller.
        private static InvalidOperationException ErrorParaUsuario(string mensaje, Exception? causa = null)
        {
            var error = new InvalidOperationException(mensaje, causa);
            error.Data[MensajeParaUsuario] = true;
            return error;
        }

        public DocumentoClienteService(
            AppDbContext context,
            IMapper mapper,
            ILogger<DocumentoClienteService> logger,
            IWebHostEnvironment environment,
            IRelojComercial? reloj = null,
            ISeguridadAuditoriaService? auditoria = null)
        {
            _context = context;
            _mapper = mapper;
            _logger = logger;
            _environment = environment;
            _reloj = reloj ?? RelojComercial.Sistema;
            _auditoria = auditoria;
        }

        // SEG-001 / N-06 (P6 bis): se verifica un documento pendiente o rechazado y se rechaza uno pendiente o verificado. Un vencido
        // se reemplaza subiendo uno nuevo. Las vistas usan las mismas reglas para ofrecer los botones.
        public static bool PuedeVerificarse(EstadoDocumento estado) => estado is EstadoDocumento.Pendiente or EstadoDocumento.Rechazado;
        public static bool PuedeRechazarse(EstadoDocumento estado) => estado is EstadoDocumento.Pendiente or EstadoDocumento.Verificado;

        public const string AccionAuditoriaVerificar = "VerificarDocumento";
        public const string AccionAuditoriaRechazar = "RechazarDocumento";

        private static string Estado(EstadoDocumento estado) => estado switch
        {
            EstadoDocumento.Pendiente => "pendiente",
            EstadoDocumento.Verificado => "verificado",
            EstadoDocumento.Rechazado => "rechazado",
            EstadoDocumento.Vencido => "vencido",
            _ => estado.ToString()
        };

        // Un evento por documento en el mismo SaveChanges que el cambio (si el guardado falla, no queda ninguno de los dos). El rechazo
        // ya no pisa VerificadoPor: quién lo rechazó y cuándo queda acá.
        private void AuditarRevision(DocumentoCliente documento, string accion, EstadoDocumento previo, string actor, string? motivo)
        {
            var detalle = $"Cliente={documento.ClienteId}; Tipo={documento.TipoDocumento}; EstadoPrevio={previo}; EstadoNuevo={documento.Estado}; " +
                          $"Actor={actor}; Motivo={motivo}";
            _auditoria?.AgregarEvento("clientes", accion, $"DocumentoCliente:{documento.Id}", detalle.Length <= 1000 ? detalle : detalle[..1000]);
        }

        #endregion

        #region Consultas

        public async Task<List<DocumentoClienteViewModel>> GetAllAsync()
        {
            var documentos = await _context.Set<DocumentoCliente>()
                .AsNoTracking()
                .Include(d => d.Cliente)
                .Where(d => !d.IsDeleted && d.Cliente != null && !d.Cliente.IsDeleted)
                .OrderByDescending(d => d.FechaSubida)
                .ToListAsync();

            return _mapper.Map<List<DocumentoClienteViewModel>>(documentos);
        }

        public async Task<DocumentoClienteViewModel?> GetByIdAsync(int id)
        {
            var documento = await _context.Set<DocumentoCliente>()
                .AsNoTracking()
                .Include(d => d.Cliente)
                .FirstOrDefaultAsync(d => d.Id == id && !d.IsDeleted && d.Cliente != null && !d.Cliente.IsDeleted);

            return documento != null ? _mapper.Map<DocumentoClienteViewModel>(documento) : null;
        }

        public async Task<List<DocumentoClienteViewModel>> GetByClienteIdAsync(int clienteId)
        {
            var documentos = await _context.Set<DocumentoCliente>()
                .AsNoTracking()
                .Include(d => d.Cliente)
                .Where(d => d.ClienteId == clienteId && !d.IsDeleted && d.Cliente != null && !d.Cliente.IsDeleted)
                .OrderByDescending(d => d.FechaSubida)
                .ToListAsync();

            return _mapper.Map<List<DocumentoClienteViewModel>>(documentos);
        }

        #endregion

        #region Carga y descarga de archivos

        public async Task<DocumentoClienteViewModel> UploadAsync(DocumentoClienteViewModel viewModel)
        {
            try
            {
                LongitudTexto.Validar(viewModel.Observaciones, 1000, "Las observaciones");
            }
            catch (InvalidOperationException ex)
            {
                throw ErrorParaUsuario(ex.Message);
            }

            if (viewModel.FechaVencimiento.HasValue
                && (viewModel.FechaVencimiento.Value.Date < new DateTime(1900, 1, 1) || viewModel.FechaVencimiento.Value.Date > new DateTime(2100, 12, 31)))
            {
                throw ErrorParaUsuario("La fecha de vencimiento del documento no es válida.");
            }

            try
            {
                if (viewModel.Archivo == null || viewModel.Archivo.Length == 0)
                    throw new ArgumentException("Debe seleccionar un archivo");

                var (isValid, errorMessage) = DocumentoValidationHelper.ValidateFile(viewModel.Archivo);
                if (!isValid)
                    throw new ArgumentException(errorMessage);

                DocumentoCliente? documentoAnterior = null;
                if (viewModel.ReemplazarExistente && viewModel.DocumentoAReemplazarId.HasValue)
                {
                    documentoAnterior = await _context.Set<DocumentoCliente>()
                        .FirstOrDefaultAsync(d =>
                            d.Id == viewModel.DocumentoAReemplazarId.Value &&
                            d.ClienteId == viewModel.ClienteId);

                    if (documentoAnterior == null)
                        throw ErrorParaUsuario("El documento a reemplazar no existe o pertenece a otro cliente");
                }

                var uploadPath = Path.Combine(_environment.WebRootPath, UPLOAD_FOLDER);
                var extension = Path.GetExtension(viewModel.Archivo.FileName).ToLowerInvariant();
                // El identificador único es lo que impide que dos cargas compartan archivo; el resto solo ayuda a leerlo.
                var nombreArchivo = $"{viewModel.ClienteId}_{viewModel.TipoDocumento}_{DateTime.UtcNow:yyyyMMddHHmmss}_{Guid.NewGuid():N}{extension}";

                var (pathValid, rutaCompleta, pathError) = DocumentoValidationHelper.NormalizePath(uploadPath, nombreArchivo);
                if (!pathValid)
                    throw new ArgumentException(pathError);

                await GuardarArchivoNuevoAsync(viewModel.Archivo, uploadPath, rutaCompleta);

                _logger.LogInformation("Archivo guardado: {Ruta}", rutaCompleta);

                var documento = new DocumentoCliente
                {
                    ClienteId = viewModel.ClienteId,
                    TipoDocumento = viewModel.TipoDocumento,
                    NombreArchivo = DocumentoValidationHelper.NombreParaMostrar(viewModel.Archivo.FileName),
                    RutaArchivo = Path.Combine(UPLOAD_FOLDER, nombreArchivo).Replace('\\', '/'),
                    TipoMIME = DocumentoValidationHelper.MimeAcotado(viewModel.Archivo.ContentType),
                    TamanoBytes = viewModel.Archivo.Length,
                    Estado = EstadoDocumento.Pendiente,
                    FechaSubida = DateTime.UtcNow,
                    FechaVencimiento = viewModel.FechaVencimiento,
                    Observaciones = viewModel.Observaciones
                };

                _context.Set<DocumentoCliente>().Add(documento);

                if (documentoAnterior != null)
                    documentoAnterior.IsDeleted = true;

                try
                {
                    await _context.SaveChangesAsync();
                }
                catch
                {
                    await DeshacerCargaFallidaAsync(documento, documentoAnterior, rutaCompleta);
                    throw;
                }

                if (documentoAnterior != null)
                    await EliminarArchivoSinReferenciasAsync(documentoAnterior);

                viewModel.Id = documento.Id;
                viewModel.NombreArchivo = documento.NombreArchivo;
                viewModel.RutaArchivo = documento.RutaArchivo;
                viewModel.TamanoBytes = documento.TamanoBytes;
                viewModel.FechaSubida = documento.FechaSubida;
                viewModel.Estado = documento.Estado;

                _logger.LogInformation("Documento {Id} subido exitosamente para cliente {ClienteId}", documento.Id, viewModel.ClienteId);

                return viewModel;
            }
            catch (ArgumentException ex)
            {
                _logger.LogWarning(
                    "Validacion de carga de documento para cliente {ClienteId}: {Message}",
                    viewModel.ClienteId,
                    ex.Message);
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al subir documento");
                throw;
            }
        }

        #endregion

        #region Validación y verificación

        public async Task<DocumentacionClienteEstadoViewModel> ValidarDocumentacionObligatoriaAsync(
            int clienteId,
            IEnumerable<TipoDocumentoCliente>? requeridos = null)
        {
            var tiposRequeridos = requeridos?.ToList() 
                ?? DropdownConstants.DocumentosClienteRequeridos.ToList();

            var documentosCliente = await _context.Set<DocumentoCliente>()
                .Where(d => d.ClienteId == clienteId && !d.IsDeleted)
                .ToListAsync();

            var faltantes = new List<TipoDocumentoCliente>();

            foreach (var tipo in tiposRequeridos)
            {
                var tieneDocumento = documentosCliente.Any(d =>
                    d.TipoDocumento == tipo &&
                    d.Estado == EstadoDocumento.Verificado);

                if (!tieneDocumento)
                    faltantes.Add(tipo);
            }

            return new DocumentacionClienteEstadoViewModel
            {
                Completa = !faltantes.Any(),
                Faltantes = faltantes
            };
        }

        public async Task<bool> VerificarAsync(int id, string verificadoPor, string? observaciones = null)
        {
            LongitudTexto.Validar(observaciones, 1000, "Las observaciones");

            try
            {
                var documento = await _context.Set<DocumentoCliente>()
                    .FirstOrDefaultAsync(d => d.Id == id && !d.IsDeleted);

                if (documento == null)
                    return false;
                if (!PuedeVerificarse(documento.Estado))
                    throw ErrorParaUsuario($"No se puede verificar un documento {Estado(documento.Estado)}: solo uno pendiente o rechazado.");

                var previo = documento.Estado;
                documento.Estado = EstadoDocumento.Verificado;
                documento.FechaVerificacion = DateTime.UtcNow;
                documento.VerificadoPor = verificadoPor;
                documento.MotivoRechazo = null; // el de un rechazo anterior ya no describe su estado
                if (!string.IsNullOrEmpty(observaciones))
                    documento.Observaciones = observaciones;
                AuditarRevision(documento, AccionAuditoriaVerificar, previo, verificadoPor, observaciones);

                await _context.SaveChangesAsync();

                _logger.LogInformation("Documento {Id} verificado por {Usuario}", id, verificadoPor);

                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al verificar documento {Id}", id);
                throw;
            }
        }

        public async Task<bool> RechazarAsync(int id, string motivo, string rechazadoPor)
        {
            LongitudTexto.Validar(motivo, 500, "El motivo del rechazo");

            try
            {
                var documento = await _context.Set<DocumentoCliente>()
                    .FirstOrDefaultAsync(d => d.Id == id && !d.IsDeleted);

                if (documento == null)
                    return false;
                if (!PuedeRechazarse(documento.Estado))
                    throw ErrorParaUsuario($"No se puede rechazar un documento {Estado(documento.Estado)}: solo uno pendiente o verificado.");

                // SEG-001: el rechazo no pisa VerificadoPor ni la fecha de verificación (siguen siendo los de la última verificación, si la
                // hubo); quién rechazó y cuándo queda en la auditoría.
                var previo = documento.Estado;
                documento.Estado = EstadoDocumento.Rechazado;
                documento.MotivoRechazo = motivo;
                AuditarRevision(documento, AccionAuditoriaRechazar, previo, rechazadoPor, motivo);

                await _context.SaveChangesAsync();

                _logger.LogInformation("Documento {Id} rechazado por {Usuario}. Motivo: {Motivo}", id, rechazadoPor, motivo);

                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al rechazar documento {Id}", id);
                throw;
            }
        }

        public async Task<bool> DeleteAsync(int id)
        {
            try
            {
                var documento = await _context.Set<DocumentoCliente>()
                    .FirstOrDefaultAsync(d => d.Id == id && !d.IsDeleted);

                if (documento == null)
                    return false;

                documento.IsDeleted = true;
                await _context.SaveChangesAsync();

                await EliminarArchivoSinReferenciasAsync(documento);

                _logger.LogInformation("Documento {Id} eliminado", id);

                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al eliminar documento {Id}", id);
                throw;
            }
        }

        public async Task<byte[]> DescargarArchivoAsync(int id)
        {
            try
            {
                var documento = await _context.Set<DocumentoCliente>()
                    .FirstOrDefaultAsync(d => d.Id == id && !d.IsDeleted);

                if (documento == null)
                    throw new InvalidOperationException("Documento no encontrado");

                // La ruta la genera el servidor; aun así, un valor manipulado en la base no puede leer fuera de wwwroot.
                var (rutaValida, rutaCompleta, _) = DocumentoValidationHelper.NormalizePath(
                    _environment.WebRootPath, ResolverRutaArchivo(documento.RutaArchivo));

                if (!rutaValida || !File.Exists(rutaCompleta))
                    throw new InvalidOperationException("Archivo no encontrado en el servidor");

                return await File.ReadAllBytesAsync(rutaCompleta);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al descargar documento {Id}", id);
                throw;
            }
        }

        #endregion

        #region Archivos físicos

        private async Task GuardarArchivoNuevoAsync(IFormFile archivo, string carpeta, string rutaCompleta)
        {
            var creado = false;
            try
            {
                Directory.CreateDirectory(carpeta);
                await using var stream = new FileStream(rutaCompleta, FileMode.CreateNew);
                creado = true;
                await archivo.CopyToAsync(stream);
                await stream.FlushAsync();
            }
            catch (Exception ex)
            {
                // Solo se borra lo que creó esta carga: si CreateNew falló, el archivo es de otro.
                if (creado)
                    IntentarBorrar(rutaCompleta);

                if (ex is IOException or UnauthorizedAccessException)
                {
                    _logger.LogError(ex, "No se pudo escribir el archivo {Ruta}", rutaCompleta);
                    // El mensaje original incluye la ruta del servidor y el controlador lo muestra al usuario.
                    throw ErrorParaUsuario("No se pudo guardar el archivo en el servidor. Intente nuevamente.", ex);
                }

                throw;
            }
        }

        private async Task DeshacerCargaFallidaAsync(
            DocumentoCliente nuevo,
            DocumentoCliente? anterior,
            string rutaCompletaNueva)
        {
            var guardado = true;
            var confirmado = false;
            try
            {
                guardado = await _context.Set<DocumentoCliente>()
                    .AsNoTracking()
                    .IgnoreQueryFilters()
                    .AnyAsync(d => d.RutaArchivo == nuevo.RutaArchivo);
                confirmado = guardado;
            }
            catch (Exception ex)
            {
                // Sin saber si el registro quedó guardado, un huérfano es preferible a un documento sin archivo.
                _logger.LogError(ex, "No se pudo confirmar la carga; se conserva el archivo {Ruta}", rutaCompletaNueva);
            }

            // El contexto no debe reintentar en un guardado posterior lo que acaba de fallar.
            _context.Entry(nuevo).State = EntityState.Detached;
            if (anterior != null)
                _context.Entry(anterior).State = EntityState.Detached;

            if (!guardado)
                IntentarBorrar(rutaCompletaNueva);
            else if (confirmado && anterior != null)
                await EliminarArchivoSinReferenciasAsync(anterior); // se confirmó pese al error
        }

        // Se llama después de confirmar la baja: ningún fallo acá puede convertir la operación en error.
        private async Task EliminarArchivoSinReferenciasAsync(DocumentoCliente documento)
        {
            if (string.IsNullOrWhiteSpace(documento.RutaArchivo))
                return;

            try
            {
                var ruta = Path.GetFullPath(ResolverRutaArchivo(documento.RutaArchivo));
                var nombre = Path.GetFileName(ruta).ToLower();

                // Cargas anteriores podían compartir archivo, con separadores o segmentos escritos de otra forma.
                var candidatas = await _context.Set<DocumentoCliente>()
                    .AsNoTracking()
                    .Where(d => d.Id != documento.Id && !d.IsDeleted && d.RutaArchivo.ToLower().EndsWith(nombre))
                    .Select(d => d.RutaArchivo)
                    .ToListAsync();

                if (candidatas.Any(c => string.Equals(
                        Path.GetFullPath(ResolverRutaArchivo(c)), ruta, StringComparison.OrdinalIgnoreCase)))
                {
                    _logger.LogWarning(
                        "Documento {Id}: se conserva {Ruta} porque otro documento activo usa el mismo archivo",
                        documento.Id, ruta);
                    return;
                }

                IntentarBorrar(ruta);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Documento {Id}: no se pudo revisar su archivo; se conserva", documento.Id);
            }
        }

        private void IntentarBorrar(string rutaCompleta)
        {
            try
            {
                if (!File.Exists(rutaCompleta))
                    return;

                File.Delete(rutaCompleta);
                _logger.LogInformation("Archivo físico eliminado: {Ruta}", rutaCompleta);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _logger.LogError(ex, "Quedó un archivo sin eliminar: {Ruta}", rutaCompleta);
            }
        }

        #endregion

        // La DB puede contener rutas guardadas por Windows antes de trasladar los
        // archivos a Linux. Ambos separadores representan el mismo directorio.
        private string ResolverRutaArchivo(string rutaRelativa) =>
            Path.Combine(_environment.WebRootPath,
                rutaRelativa.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar));

        #region Búsqueda

        public async Task<(List<DocumentoClienteViewModel> Documentos, int Total)> BuscarAsync(DocumentoClienteFilterViewModel filtro)
        {
            try
            {
                var query = _context.Set<DocumentoCliente>()
                    .Include(d => d.Cliente)
                    .Where(d => !d.IsDeleted && d.Cliente != null && !d.Cliente.IsDeleted)
                    .AsQueryable();

                if (filtro.ClienteId.HasValue)
                    query = query.Where(d => d.ClienteId == filtro.ClienteId.Value);

                if (filtro.TipoDocumento.HasValue)
                    query = query.Where(d => d.TipoDocumento == (TipoDocumentoCliente)filtro.TipoDocumento.Value);

                if (filtro.Estado.HasValue)
                    query = query.Where(d => d.Estado == filtro.Estado.Value);

                if (filtro.SoloPendientes)
                    query = query.Where(d => d.Estado == EstadoDocumento.Pendiente);

                if (filtro.SoloVencidos)
                {
                    var hoyComercial = _reloj.InicioDiaComercial;
                    query = query.Where(d =>
                        d.Estado == EstadoDocumento.Vencido ||
                        (d.FechaVencimiento.HasValue && d.FechaVencimiento.Value < hoyComercial));
                }

                var total = await query.CountAsync();

                var pageNumber = filtro.PageNumber > 0 ? filtro.PageNumber : 1;
                var pageSize = filtro.PageSize > 0 ? filtro.PageSize : 10;

                var documentos = await query
                    .OrderByDescending(d => d.FechaSubida)
                    .Skip((pageNumber - 1) * pageSize)
                    .Take(pageSize)
                    .ToListAsync();

                filtro.TotalResultados = total;

                return (_mapper.Map<List<DocumentoClienteViewModel>>(documentos), total);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al buscar documentos");
                throw;
            }
        }

        public async Task<(List<DocumentoClienteClienteResumenViewModel> Grupos, int TotalClientes)> BuscarAgrupadoPorClienteAsync(DocumentoClienteFilterViewModel filtro)
        {
            try
            {
                var query = _context.Set<DocumentoCliente>()
                    .Include(d => d.Cliente)
                    .Where(d => !d.IsDeleted && d.Cliente != null && !d.Cliente.IsDeleted)
                    .AsQueryable();

                if (filtro.TipoDocumento.HasValue)
                    query = query.Where(d => d.TipoDocumento == (TipoDocumentoCliente)filtro.TipoDocumento.Value);

                if (filtro.Estado.HasValue)
                    query = query.Where(d => d.Estado == filtro.Estado.Value);

                if (filtro.SoloPendientes)
                    query = query.Where(d => d.Estado == EstadoDocumento.Pendiente);

                if (filtro.SoloVencidos)
                {
                    var hoyComercial = _reloj.InicioDiaComercial;
                    query = query.Where(d =>
                        d.Estado == EstadoDocumento.Vencido ||
                        (d.FechaVencimiento.HasValue && d.FechaVencimiento.Value < hoyComercial));
                }

                var entidades = await query
                    .OrderByDescending(d => d.FechaSubida)
                    .ToListAsync();

                var viewModels = _mapper.Map<List<DocumentoClienteViewModel>>(entidades);
                var todosGrupos = DocumentoClienteClienteResumenViewModel.FromDocumentos(viewModels);

                var totalClientes = todosGrupos.Count;

                var pageNumber = filtro.PageNumber > 0 ? filtro.PageNumber : 1;
                var pageSize = filtro.PageSize > 0 ? filtro.PageSize : 10;

                var gruposPagina = todosGrupos
                    .Skip((pageNumber - 1) * pageSize)
                    .Take(pageSize)
                    .ToList();

                return (gruposPagina, totalClientes);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al buscar documentos agrupados por cliente");
                throw;
            }
        }

        public async Task<int> VerificarTodosAsync(int clienteId, string verificadoPor, string? observaciones = null)
        {
            LongitudTexto.Validar(observaciones, 1000, "Las observaciones");

            try
            {
                var documentosPendientes = await _context.Set<DocumentoCliente>()
                    .Where(d => d.ClienteId == clienteId 
                             && !d.IsDeleted 
                             && d.Estado == EstadoDocumento.Pendiente)
                    .ToListAsync();

                if (!documentosPendientes.Any())
                    return 0;

                var ahora = DateTime.UtcNow;
                foreach (var documento in documentosPendientes)
                {
                    documento.Estado = EstadoDocumento.Verificado;
                    documento.FechaVerificacion = ahora;
                    documento.VerificadoPor = verificadoPor;
                    if (!string.IsNullOrEmpty(observaciones))
                        documento.Observaciones = observaciones;
                    AuditarRevision(documento, AccionAuditoriaVerificar, EstadoDocumento.Pendiente, verificadoPor, observaciones);
                }

                await _context.SaveChangesAsync();

                _logger.LogInformation(
                    "Se verificaron {Cantidad} documentos del cliente {ClienteId} por {Usuario}",
                    documentosPendientes.Count, clienteId, verificadoPor);

                return documentosPendientes.Count;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al verificar todos los documentos del cliente {ClienteId}", clienteId);
                throw;
            }
        }

        public async Task MarcarVencidosAsync(CancellationToken ct = default)
        {
            try
            {
                var today = _reloj.InicioDiaComercial;
                var now = DateTime.UtcNow;

                var updated = await _context.Set<DocumentoCliente>()
                    .Where(d => !d.IsDeleted
                             && d.Estado == EstadoDocumento.Verificado
                             && d.FechaVencimiento.HasValue
                             && d.FechaVencimiento.Value < today)
                    .ExecuteUpdateAsync(setters => setters
                        .SetProperty(d => d.Estado, EstadoDocumento.Vencido)
                        .SetProperty(d => d.UpdatedAt, now), ct);

                _logger.LogInformation("Se marcaron {Count} documentos como vencidos", updated);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al marcar documentos vencidos");
                throw;
            }
        }

        #endregion

        #region Operaciones batch

        /// <inheritdoc/>
        public async Task<BatchOperacionResultado> VerificarBatchAsync(
            IEnumerable<int> ids, 
            string verificadoPor, 
            string? observaciones = null)
        {
            var resultado = new BatchOperacionResultado();
            var idsList = ids.Distinct().ToList();
            
            if (!idsList.Any())
                return resultado;

            try
            {
                var documentos = await _context.Set<DocumentoCliente>()
                    .Where(d => idsList.Contains(d.Id) && !d.IsDeleted)
                    .ToListAsync();

                var ahora = DateTime.UtcNow;
                
                foreach (var id in idsList)
                {
                    var doc = documentos.FirstOrDefault(d => d.Id == id);
                    
                    if (doc == null)
                    {
                        resultado.Fallidos++;
                        resultado.Errores.Add(new BatchItemError 
                        { 
                            Id = id, 
                            Mensaje = "Documento no encontrado" 
                        });
                        continue;
                    }

                    if (!PuedeVerificarse(doc.Estado))
                    {
                        resultado.Fallidos++;
                        resultado.Errores.Add(new BatchItemError 
                        { 
                            Id = id, 
                            Mensaje = $"No se puede verificar: el documento está {Estado(doc.Estado)} (solo uno pendiente o rechazado)"
                        });
                        continue;
                    }

                    var previo = doc.Estado;
                    doc.Estado = EstadoDocumento.Verificado;
                    doc.FechaVerificacion = ahora;
                    doc.VerificadoPor = verificadoPor;
                    doc.MotivoRechazo = null; // como en la verificación individual
                    if (!string.IsNullOrEmpty(observaciones))
                        doc.Observaciones = observaciones;
                    AuditarRevision(doc, AccionAuditoriaVerificar, previo, verificadoPor, observaciones);

                    resultado.Exitosos++;
                }

                if (resultado.Exitosos > 0)
                {
                    await _context.SaveChangesAsync();
                    _logger.LogInformation(
                        "Se verificaron {Exitosos} documentos en batch por {Usuario}. Fallidos: {Fallidos}",
                        resultado.Exitosos, verificadoPor, resultado.Fallidos);
                }

                return resultado;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al verificar documentos en batch");
                throw;
            }
        }

        /// <inheritdoc/>
        public async Task<BatchOperacionResultado> RechazarBatchAsync(
            IEnumerable<int> ids, 
            string motivo, 
            string rechazadoPor)
        {
            var resultado = new BatchOperacionResultado();
            var idsList = ids.Distinct().ToList();
            
            if (!idsList.Any())
                return resultado;

            if (string.IsNullOrWhiteSpace(motivo))
            {
                foreach (var id in idsList)
                {
                    resultado.Fallidos++;
                    resultado.Errores.Add(new BatchItemError 
                    { 
                        Id = id, 
                        Mensaje = "Debe especificar el motivo del rechazo" 
                    });
                }
                return resultado;
            }

            try
            {
                var documentos = await _context.Set<DocumentoCliente>()
                    .Where(d => idsList.Contains(d.Id) && !d.IsDeleted)
                    .ToListAsync();

                foreach (var id in idsList)
                {
                    var doc = documentos.FirstOrDefault(d => d.Id == id);
                    
                    if (doc == null)
                    {
                        resultado.Fallidos++;
                        resultado.Errores.Add(new BatchItemError 
                        { 
                            Id = id, 
                            Mensaje = "Documento no encontrado" 
                        });
                        continue;
                    }

                    if (!PuedeRechazarse(doc.Estado))
                    {
                        resultado.Fallidos++;
                        resultado.Errores.Add(new BatchItemError 
                        { 
                            Id = id, 
                            Mensaje = $"No se puede rechazar: el documento está {Estado(doc.Estado)} (solo uno pendiente o verificado)"
                        });
                        continue;
                    }

                    // SEG-001: como en el rechazo individual, no pisa VerificadoPor ni la fecha de verificación.
                    var previo = doc.Estado;
                    doc.Estado = EstadoDocumento.Rechazado;
                    doc.MotivoRechazo = motivo;
                    AuditarRevision(doc, AccionAuditoriaRechazar, previo, rechazadoPor, motivo);

                    resultado.Exitosos++;
                }

                if (resultado.Exitosos > 0)
                {
                    await _context.SaveChangesAsync();
                    _logger.LogInformation(
                        "Se rechazaron {Exitosos} documentos en batch por {Usuario}. Motivo: {Motivo}. Fallidos: {Fallidos}",
                        resultado.Exitosos, rechazadoPor, motivo, resultado.Fallidos);
                }

                return resultado;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al rechazar documentos en batch");
                throw;
            }
        }

        #endregion
    }
}
