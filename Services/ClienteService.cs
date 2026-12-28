using TheBuryProject.Validation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Services
{
    public class ClienteService : IClienteService
    {
        private readonly AppDbContext _context;
        private readonly ILogger<ClienteService> _logger;

        public ClienteService(AppDbContext context, ILogger<ClienteService> logger)
        {
            _context = context;
            _logger = logger;
        }

        public async Task<IEnumerable<Cliente>> GetAllAsync()
        {
            // AppDbContext no aplica QueryFilter global para Cliente (por compatibilidad con otras entidades).
            return await _context.Clientes
                .AsNoTracking()
                .Where(c => !c.IsDeleted)
                .OrderByDescending(c => c.CreatedAt)
                .ToListAsync();
        }

        public async Task<Cliente?> GetByIdAsync(int id)
        {
            // Fase 4.4: la ficha del cliente ve también sus créditos en dólares (el filtro SoloPesosFijos los ocultaría).
            return await _context.Clientes
                .ConCreditosEnDolares()
                .AsNoTracking()
                .Include(c => c.Creditos.Where(cr => !cr.IsDeleted))
                .FirstOrDefaultAsync(c => c.Id == id && !c.IsDeleted);
        }

        public async Task<Cliente?> GetByDocumentoAsync(string tipoDocumento, string numeroDocumento)
        {
            return await MismoDocumento(_context.Clientes.AsNoTracking(), tipoDocumento, numeroDocumento)
                .FirstOrDefaultAsync(c => !c.IsDeleted);
        }

        public async Task<bool> ExisteDocumentoAsync(string tipoDocumento, string numeroDocumento, int? excludeId = null)
        {
            return await MismoDocumento(_context.Clientes.AsNoTracking(), tipoDocumento, numeroDocumento)
                .AnyAsync(c => !c.IsDeleted && (!excludeId.HasValue || c.Id != excludeId.Value));
        }

        /// <summary>
        /// Clientes con el mismo documento, comparando la forma normalizada (TiposDocumentoIdentidad.Normalizar): los números nuevos
        /// se guardan así, pero uno anterior puede tener puntos, guiones o minúsculas («20-12345678-6» es el mismo CUIT que «20123456786»).
        /// </summary>
        internal static IQueryable<Cliente> MismoDocumento(IQueryable<Cliente> clientes, string tipoDocumento, string numeroDocumento)
        {
            var tipo = TiposDocumentoIdentidad.NormalizarTipo(tipoDocumento) ?? string.Empty;
            // Un DNI, LE o LC pudo quedar guardado con ceros adelante («07123456»): se comparan todas sus formas.
            var formas = TiposDocumentoIdentidad.FormasGuardadas(tipo, TiposDocumentoIdentidad.NormalizarNumero(tipo, numeroDocumento)).ToArray();
            return clientes.Where(c =>
                c.TipoDocumento == tipo &&
                (formas.Contains(c.NumeroDocumento) ||
                 formas.Contains(c.NumeroDocumento.Replace(".", "").Replace("-", "").Replace(" ", "").Replace("/", "").Replace("_", "").ToUpper())));
        }

        private static readonly string[] TiposConNumeroDePersona = { TiposDocumentoIdentidad.Dni, TiposDocumentoIdentidad.Le, TiposDocumentoIdentidad.Lc };
        private static readonly string[] TiposClaveFiscal = { TiposDocumentoIdentidad.Cuit, TiposDocumentoIdentidad.Cuil, TiposDocumentoIdentidad.Cdi };
        private static readonly string[] TiposCuitCuil = { TiposDocumentoIdentidad.Cuit, TiposDocumentoIdentidad.Cuil };
        private static readonly string[] TiposConCuilLibre = { TiposDocumentoIdentidad.Ci, TiposDocumentoIdentidad.Pasaporte, TiposDocumentoIdentidad.Extranjero };

        /// <summary>
        /// Otro cliente con el mismo CUIL, CUIT o CDI cargado (<see cref="CuilHelper.Efectivo"/>): esa sí es la misma persona y no se
        /// guarda dos veces. El «00…0» de un CUIL sin cargar no cuenta. Un mismo número de persona sin el mismo CUIL no se rechaza:
        /// se marca como posible duplicado (<see cref="BuscarPosiblesDuplicadosAsync"/>), decisión del propietario 2026-12-23.
        /// Quien guarda toma antes <see cref="ClienteConcurrencia.SerializarPorCuilAsync"/>: dos guardados a la vez del mismo CUIL no
        /// pasan los dos este control.
        /// </summary>
        internal static Task<Cliente?> BuscarMismoCuilAsync(
            IQueryable<Cliente> clientes, string? tipoDocumento, string? numeroDocumento, string? cuilCuit, int? excluirId)
        {
            var tipo = TiposDocumentoIdentidad.NormalizarTipo(tipoDocumento) ?? TiposDocumentoIdentidad.Dni;
            var cuil = CuilHelper.Efectivo(tipo, TiposDocumentoIdentidad.NormalizarNumero(tipo, numeroDocumento), cuilCuit);
            if (cuil == null)
                return Task.FromResult<Cliente?>(null);

            return clientes
                .Where(c => !c.IsDeleted && (excluirId == null || c.Id != excluirId))
                .Where(c => c.CuilCuit == cuil || (TiposClaveFiscal.Contains(c.TipoDocumento) && c.NumeroDocumento == cuil))
                .OrderBy(c => c.Id)
                .FirstOrDefaultAsync();
        }

        internal static string MensajeMismoCuil(Cliente otro) =>
            $"Ya existe otro cliente con el mismo CUIL o CUIT: {otro.Apellido}, {otro.Nombre} " +
            $"({TiposDocumentoIdentidad.Texto(otro.TipoDocumento, otro.NumeroDocumento)}). Si es la misma persona, usá ese cliente.";

        /// <summary>
        /// Posibles duplicados de cada cliente pedido: otros clientes con el mismo número de persona (<see cref="NumeroDePersona"/>: el
        /// mismo DNI, LE o LC, o ese número dentro de un CUIT o CUIL, también el cargado junto a un pasaporte, una CI o un documento
        /// extranjero). Un número de documento es de una sola persona: dos clientes con el mismo quedan marcados aunque los dos tengan un
        /// CUIL válido y distinto (uno de los dos tiene el prefijo o el número mal). Con el mismo CUIL no se pueden guardar
        /// (<see cref="BuscarMismoCuilAsync"/>). La marca se va al corregir el documento que esté mal o al dar de baja la ficha repetida.
        /// No bloquea nada: solo marca. Busca por igualdad (con índice): los CUIT/CUIL candidatos se arman con
        /// <see cref="CuilHelper.CuilesDePersona"/> en lugar de recortar el número guardado.
        /// </summary>
        public async Task<IReadOnlyDictionary<int, IReadOnlyList<Cliente>>> BuscarPosiblesDuplicadosAsync(IReadOnlyCollection<int> clienteIds)
        {
            var resultado = new Dictionary<int, IReadOnlyList<Cliente>>();
            if (clienteIds.Count == 0)
                return resultado;

            var ids = clienteIds.Distinct().ToArray();
            var pedidos = (await _context.Clientes.AsNoTracking()
                    .Where(c => ids.Contains(c.Id) && !c.IsDeleted)
                    .Select(c => new { c.Id, c.TipoDocumento, c.NumeroDocumento, c.CuilCuit })
                    .ToListAsync())
                .Select(c => (c.Id, Numero: NumeroDePersona(c.TipoDocumento, c.NumeroDocumento, c.CuilCuit)))
                .Where(c => c.Numero != null)
                .ToList();
            if (pedidos.Count == 0)
                return resultado;

            var numeros = pedidos.Select(c => c.Numero!).Distinct().ToArray();
            // Un DNI, LE o LC anterior pudo quedar guardado con ceros adelante: se buscan todas sus formas.
            var formas = numeros
                .SelectMany(n => TiposDocumentoIdentidad.FormasGuardadas(TiposDocumentoIdentidad.Dni, n.TrimStart('0')))
                .Distinct()
                .ToArray();

            var cuiles = numeros.SelectMany(CuilHelper.CuilesDePersona).ToArray();

            var candidatos = (await _context.Clientes.AsNoTracking()
                    .Where(o => !o.IsDeleted &&
                        ((TiposConNumeroDePersona.Contains(o.TipoDocumento) && formas.Contains(o.NumeroDocumento)) ||
                         (TiposCuitCuil.Contains(o.TipoDocumento) && cuiles.Contains(o.NumeroDocumento)) ||
                         (TiposConCuilLibre.Contains(o.TipoDocumento) && cuiles.Contains(o.CuilCuit!))))
                    .Select(o => new Cliente
                    {
                        Id = o.Id, Nombre = o.Nombre, Apellido = o.Apellido,
                        TipoDocumento = o.TipoDocumento, NumeroDocumento = o.NumeroDocumento, CuilCuit = o.CuilCuit
                    })
                    .ToListAsync())
                .Select(o => (Cliente: o, Numero: NumeroDePersona(o.TipoDocumento, o.NumeroDocumento, o.CuilCuit)))
                .Where(o => o.Numero != null)
                .ToLookup(o => o.Numero!);

            foreach (var pedido in pedidos)
            {
                var otros = candidatos[pedido.Numero!]
                    .Where(o => o.Cliente.Id != pedido.Id)
                    .Select(o => o.Cliente)
                    .OrderBy(o => o.Id)
                    .ToList();
                if (otros.Count > 0)
                    resultado[pedido.Id] = otros;
            }

            return resultado;
        }

        /// <summary>
        /// Número de documento de la persona (8 dígitos): el del DNI, LE o LC, el que contiene un CUIT o CUIL de persona física, o el
        /// que contiene el CUIL cargado junto a un pasaporte, una CI o un documento extranjero. Null si no tiene (CDI, CUIT de empresa,
        /// pasaporte sin CUIL).
        /// </summary>
        private static string? NumeroDePersona(string? tipoDocumento, string? numeroDocumento, string? cuilCuit) =>
            TiposDocumentoIdentidad.NumeroDePersona(tipoDocumento, numeroDocumento)
            ?? (TiposConCuilLibre.Contains(TiposDocumentoIdentidad.NormalizarTipo(tipoDocumento))
                ? CuilHelper.DocumentoContenido(CuilHelper.Efectivo(tipoDocumento, numeroDocumento, cuilCuit))
                : null);

        public async Task<Cliente> CreateAsync(Cliente cliente)
        {
            NormalizarDocumentos(cliente);
            cliente.CuilCuit = NormalizeOptionalDigits(cliente.CuilCuit);
            // Dos altas a la vez con el mismo CUIL: la segunda espera a la primera y la ve en el control de abajo.
            await using var transaccionCuil = await ClienteConcurrencia.SerializarPorCuilAsync(
                _context, CuilHelper.Efectivo(cliente.TipoDocumento, cliente.NumeroDocumento, cliente.CuilCuit));

            if (await ExisteDocumentoAsync(cliente.TipoDocumento, cliente.NumeroDocumento))
                throw new InvalidOperationException("Ya existe un cliente con ese tipo y número de documento.");

            if (await BuscarMismoCuilAsync(_context.Clientes.AsNoTracking(), cliente.TipoDocumento, cliente.NumeroDocumento, cliente.CuilCuit, null) is { } mismoCuil)
                throw new InvalidOperationException(MensajeMismoCuil(mismoCuil));

            // Calcular PuntajeRiesgo basado en NivelRiesgo (1-5 → 2-10)
            cliente.PuntajeRiesgo = (int)cliente.NivelRiesgo * 2m;
            cliente.FechaUltimaActualizacionDatos = DateTime.UtcNow;

            ReiniciarCamposCalculadosPorElServidor(cliente);

            _context.Clientes.Add(cliente);
            await _context.SaveChangesAsync();
            if (transaccionCuil != null)
                await transaccionCuil.CommitAsync();

            // Sin el número de documento: el log no lleva datos personales.
            _logger.LogInformation("Cliente creado - Id {ClienteId} - Documento {TipoDocumento}", cliente.Id, cliente.TipoDocumento);

            return cliente;
        }

        /// <summary>
        /// El tipo se guarda con el código del catálogo y el número sin espacios, puntos ni guiones y en mayúsculas
        /// (TiposDocumentoIdentidad.Normalizar): así «30.123.456» y «30123456» son el mismo cliente para la unicidad.
        /// </summary>
        private static void NormalizarDocumentos(Cliente cliente)
        {
            // El código de área se guarda recortado y como texto (conserva los ceros de adelante y el «000»); vacío, sin dato.
            cliente.CodigoArea = string.IsNullOrWhiteSpace(cliente.CodigoArea) ? null : cliente.CodigoArea.Trim();
            cliente.CodigoAreaAlternativo = string.IsNullOrWhiteSpace(cliente.CodigoAreaAlternativo) ? null : cliente.CodigoAreaAlternativo.Trim();
            cliente.TipoDocumento = TiposDocumentoIdentidad.NormalizarTipo(cliente.TipoDocumento) ?? cliente.TipoDocumento;
            cliente.NumeroDocumento = TiposDocumentoIdentidad.NormalizarNumero(cliente.TipoDocumento, cliente.NumeroDocumento);
            var tipoConyuge = TiposDocumentoIdentidad.NormalizarTipo(cliente.ConyugeTipoDocumento);
            cliente.ConyugeNumeroDocumento = TiposDocumentoIdentidad.NormalizarNumeroOpcional(tipoConyuge, cliente.ConyugeNumeroDocumento);
            // Con número, el tipo vacío se guarda como DNI (así lo validó [DocumentoArgentino]); sin número, un tipo fuera del catálogo
            // no se guarda solo (no lo valida nadie).
            cliente.ConyugeTipoDocumento = cliente.ConyugeNumeroDocumento is not null
                ? tipoConyuge ?? TiposDocumentoIdentidad.Dni
                : TiposDocumentoIdentidad.Buscar(tipoConyuge) is null ? null : tipoConyuge;
        }

        /// <summary>
        /// COM-S-008: la situación crediticia (BCRA) y el scoring de comportamiento los calcula el servidor a partir de
        /// consultas y del historial real; un alta nunca los toma del formulario (el ViewModel los expone "solo lectura"
        /// pero el binder los aceptaba). Un cliente nuevo arranca sin consulta BCRA, sin historial y con el puntaje inicial.
        /// </summary>
        private static void ReiniciarCamposCalculadosPorElServidor(Cliente cliente)
        {
            cliente.SituacionCrediticiaBcra = null;
            cliente.SituacionCrediticiaDescripcion = null;
            cliente.SituacionCrediticiaPeriodo = null;
            cliente.SituacionCrediticiaUltimaConsultaUtc = null;
            cliente.SituacionCrediticiaConsultaOk = null;
            cliente.SituacionCrediticiaBcraUltimoExito = null;
            cliente.SituacionCrediticiaDescripcionUltimoExito = null;
            cliente.SituacionCrediticiaPeriodoUltimoExito = null;
            cliente.SituacionCrediticiaUltimoExitoUtc = null;

            // Puntaje 0 = cliente nuevo: el mismo que da el recálculo sin historial (PuntajeBase 0) y el que tiene cupo inicial
            // en la tabla de montos por puntaje.
            cliente.PuntajeCliente = 0;
            cliente.AntiguedadDias = 0;
            cliente.UltimaVentaFecha = null;
            cliente.CantidadComprasCliente = 0;
            cliente.CreditosEnTermino = 0;
            cliente.CreditosConAtraso = 0;
        }

        public Task<Cliente> UpdateAsync(Cliente cliente) => UpdateAsync(cliente, actualizarConfiguracionCredito: false);

        public async Task<Cliente> UpdateAsync(Cliente cliente, bool actualizarConfiguracionCredito)
        {
            // Escribir la configuración de crédito es una decisión financiera: sin la versión que el usuario vio, un
            // formulario abierto hace rato pisaría en silencio un cambio posterior de otro operador autorizado.
            if (actualizarConfiguracionCredito && (cliente.RowVersion == null || cliente.RowVersion.Length == 0))
                throw new InvalidOperationException("Falta información de concurrencia (RowVersion). Recargá el cliente e intentá nuevamente.");

            var clienteExistente = await _context.Clientes
                .FirstOrDefaultAsync(c => c.Id == cliente.Id && !c.IsDeleted);

            if (clienteExistente == null)
                throw new InvalidOperationException("Cliente no encontrado.");

            NormalizarDocumentos(cliente);

            // Sin cambio de documento (comparando la forma normalizada), el número queda como estaba guardado y no se vuelve a
            // controlar: dos fichas que ya existían con el mismo número escrito distinto («07123456» y «7123456») se siguen
            // pudiendo editar, y reescribirlo chocaría con la otra en el índice único.
            var documentoCambio = clienteExistente.TipoDocumento != cliente.TipoDocumento
                || TiposDocumentoIdentidad.NormalizarNumero(clienteExistente.TipoDocumento, clienteExistente.NumeroDocumento) != cliente.NumeroDocumento;
            if (!documentoCambio)
                cliente.NumeroDocumento = clienteExistente.NumeroDocumento;
            else if (await ExisteDocumentoAsync(cliente.TipoDocumento, cliente.NumeroDocumento, cliente.Id))
                throw new InvalidOperationException("Ya existe un cliente con ese tipo y número de documento.");

            // Mismo CUIL que otro cliente: solo si cambió el documento o el CUIL (dos fichas que ya estaban duplicadas se siguen
            // pudiendo editar).
            var cuilNuevo = NormalizeOptionalDigits(cliente.CuilCuit);
            var cuilEfectivoNuevo = CuilHelper.Efectivo(cliente.TipoDocumento, cliente.NumeroDocumento, cuilNuevo);
            var documentoOCuilCambio = documentoCambio
                || CuilHelper.Efectivo(clienteExistente.TipoDocumento, clienteExistente.NumeroDocumento, clienteExistente.CuilCuit)
                   != cuilEfectivoNuevo;
            // Dos ediciones o un alta a la vez con el mismo CUIL: la segunda espera y ve a la primera (ClienteConcurrencia).
            await using var transaccionCuil = documentoOCuilCambio
                ? await ClienteConcurrencia.SerializarPorCuilAsync(_context, cuilEfectivoNuevo)
                : null;
            if (documentoOCuilCambio &&
                await BuscarMismoCuilAsync(_context.Clientes.AsNoTracking(), cliente.TipoDocumento, cliente.NumeroDocumento, cuilNuevo, cliente.Id) is { } mismoCuil)
                throw new InvalidOperationException(MensajeMismoCuil(mismoCuil));

            // Datos personales
            clienteExistente.Nombre = cliente.Nombre;
            clienteExistente.Apellido = cliente.Apellido;
            clienteExistente.TipoDocumento = cliente.TipoDocumento;
            clienteExistente.NumeroDocumento = cliente.NumeroDocumento;
            clienteExistente.CuilCuit = NormalizeOptionalDigits(cliente.CuilCuit);
            clienteExistente.FechaNacimiento = cliente.FechaNacimiento;
            clienteExistente.EstadoCivil = cliente.EstadoCivil;

            // Datos de cónyuge (opcionales)
            clienteExistente.ConyugeNombreCompleto = cliente.ConyugeNombreCompleto;
            clienteExistente.ConyugeTipoDocumento = cliente.ConyugeTipoDocumento;
            clienteExistente.ConyugeNumeroDocumento = cliente.ConyugeNumeroDocumento;
            clienteExistente.ConyugeTelefono = cliente.ConyugeTelefono;
            clienteExistente.ConyugeSueldo = cliente.ConyugeSueldo;

            clienteExistente.CodigoArea = cliente.CodigoArea;
            clienteExistente.Telefono = cliente.Telefono;
            clienteExistente.CodigoAreaAlternativo = cliente.CodigoAreaAlternativo;
            clienteExistente.TelefonoAlternativo = cliente.TelefonoAlternativo;
            clienteExistente.Email = cliente.Email;
            clienteExistente.Domicilio = cliente.Domicilio;
            clienteExistente.Provincia = cliente.Provincia;
            clienteExistente.Localidad = cliente.Localidad;
            // COM-S-014: el formulario de edición los envía y antes se descartaban sin aviso.
            clienteExistente.CodigoPostal = cliente.CodigoPostal;
            clienteExistente.Observaciones = cliente.Observaciones;
            clienteExistente.CondicionIva = cliente.CondicionIva;

            // Datos laborales / financieros
            clienteExistente.TipoEmpleo = cliente.TipoEmpleo;
            clienteExistente.Sueldo = cliente.Sueldo;

            clienteExistente.TieneReciboSueldo = cliente.TieneReciboSueldo;
            clienteExistente.Empleador = cliente.Empleador;
            clienteExistente.TelefonoLaboral = cliente.TelefonoLaboral;
            clienteExistente.TiempoTrabajo = cliente.TiempoTrabajo;

            // Configuración personalizada de crédito: solo si el llamador lo pide (usuario con clientes.configurecredit).
            // Sin el pedido no se asigna ninguna de estas propiedades: no entran en el UPDATE y, por lo tanto, no pueden
            // pisar un cambio autorizado concurrente (copiar el valor "persistido" leído antes sí lo permitía).
            if (actualizarConfiguracionCredito)
            {
                clienteExistente.PerfilCreditoPreferidoId = cliente.PerfilCreditoPreferidoId;
                clienteExistente.TasaInteresMensualPersonalizada = cliente.TasaInteresMensualPersonalizada;
                clienteExistente.GastosAdministrativosPersonalizados = cliente.GastosAdministrativosPersonalizados;
                clienteExistente.CuotasMaximasPersonalizadas = cliente.CuotasMaximasPersonalizadas;
                clienteExistente.MontoMinimoPersonalizado = cliente.MontoMinimoPersonalizado;
                clienteExistente.MontoMaximoPersonalizado = cliente.MontoMaximoPersonalizado;

                // Calificación crediticia manual (NivelRiesgo 1-5): es parte de la configuración de crédito del cliente, así que
                // solo la cambia quien tiene clientes.configurecredit. El formulario de edición la lleva en un campo oculto, de
                // modo que sin el permiso el valor posteado nunca es una decisión del usuario. El PuntajeRiesgo se deriva.
                clienteExistente.NivelRiesgo = cliente.NivelRiesgo;
                clienteExistente.PuntajeRiesgo = (int)cliente.NivelRiesgo * 2m; // Convierte 1-5 a 2-10
            }

            // Estado
            clienteExistente.Activo = cliente.Activo;

            clienteExistente.UpdatedAt = DateTime.UtcNow;
            // Guardar el formulario de edición equivale a revisar los datos (aviso periódico).
            clienteExistente.FechaUltimaActualizacionDatos = clienteExistente.UpdatedAt;

            // Si el cliente enviado incluye RowVersion, usarlo para detectar conflictos de concurrencia
            if (cliente.RowVersion != null)
            {
                _context.Entry(clienteExistente).Property("RowVersion").OriginalValue = cliente.RowVersion;
            }

            try
            {
                await _context.SaveChangesAsync();
                if (transaccionCuil != null)
                    await transaccionCuil.CommitAsync();
            }
            catch (DbUpdateConcurrencyException ex)
            {
                _logger.LogWarning(ex, "Conflicto de concurrencia al actualizar cliente {ClienteId}", cliente.Id);
                throw new InvalidOperationException("Conflicto de concurrencia: el cliente fue modificado por otro usuario. Recargá e intentá nuevamente.");
            }

            _logger.LogInformation("Cliente actualizado - Id {ClienteId}", clienteExistente.Id);

            return clienteExistente;
        }

        public async Task CorregirUbicacionAsync(Cliente cliente)
        {
            var existente = await _context.Clientes.FirstOrDefaultAsync(c => c.Id == cliente.Id && !c.IsDeleted)
                ?? throw new InvalidOperationException("Cliente no encontrado.");

            existente.Localidad = cliente.Localidad;
            existente.Provincia = cliente.Provincia;
            existente.UpdatedAt = DateTime.UtcNow;
            if (cliente.RowVersion != null)
                _context.Entry(existente).Property("RowVersion").OriginalValue = cliente.RowVersion;

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException ex)
            {
                _logger.LogWarning(ex, "Conflicto de concurrencia al corregir la ubicación del cliente {ClienteId}", cliente.Id);
                throw new InvalidOperationException("Conflicto de concurrencia: el cliente fue modificado por otro usuario. Recargá e intentá nuevamente.");
            }
        }

        private static string? NormalizeOptionalDigits(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return null;

            var digits = new string(value.Where(char.IsDigit).ToArray());
            return string.IsNullOrWhiteSpace(digits) ? null : digits;
        }

        public async Task<bool> DeleteAsync(int id)
        {
            // H-24: regla aprobada. La baja se rechaza (validación del servidor) mientras el cliente tenga créditos
            // vigentes o deuda pendiente. Corre en una transacción con los locks de sus créditos y de la fila del
            // cliente: el alta de créditos toma el mismo lock del cliente (ClienteConcurrencia), así que no puede colarse un
            // crédito entre la comprobación y la baja. La baja es lógica: no toca ventas, créditos, cuotas ni documentos del cliente.
            await using var transaccionPropia = _context.Database.CurrentTransaction == null
                ? await _context.Database.BeginTransactionAsync()
                : null;

            // Orden de locks: Créditos del cliente (ascendente) -> Cliente. Es el mismo orden que cobros y punitorios (toman
            // el Crédito y luego actualizan el Cliente por scoring); el alta de crédito toma solo el Cliente. Un crédito creado
            // entre la lectura de los ids y el lock del cliente no se bloquea, pero la comprobación posterior lo ve y rechaza.
            // Fase 4: la baja del cliente también debe ver sus créditos en dólares (si no, se podría dar de baja con deuda vigente).
            var idsCreditos = await _context.Creditos.ConCreditosEnDolares().AsNoTracking()
                .Where(cr => cr.ClienteId == id && !cr.IsDeleted)
                .Select(cr => cr.Id)
                .ToListAsync();
            await CreditoConcurrencia.BloquearOrdenadosAsync(_context, idsCreditos);
            await ClienteConcurrencia.BloquearAsync(_context, id);

            var cliente = await _context.Clientes
                .FirstOrDefaultAsync(c => c.Id == id && !c.IsDeleted);

            if (cliente == null)
                return false;

            var motivo = await ObtenerMotivoBloqueoBajaInternoAsync(id);
            if (motivo != null)
                throw new InvalidOperationException(motivo);

            cliente.IsDeleted = true;
            cliente.UpdatedAt = DateTime.UtcNow;

            try
            {
                await _context.SaveChangesAsync();
            }
            catch
            {
                // Si no se guardó, la baja no queda pendiente en el contexto: la guardaría el próximo SaveChanges de la misma
                // solicitud (la auditoría de «Dar de baja» de los marcados), fuera de esta transacción y de sus locks.
                _context.Entry(cliente).State = EntityState.Detached;
                throw;
            }
            if (transaccionPropia != null)
                await transaccionPropia.CommitAsync();

            _logger.LogInformation("Cliente eliminado (soft-delete) - Id {ClienteId}", id);

            return true;
        }

        public Task<string?> ObtenerMotivoBloqueoBajaAsync(int id) => ObtenerMotivoBloqueoBajaInternoAsync(id);

        public async Task<int> CambiarActividadAsync(IReadOnlyCollection<int> ids, bool activo)
        {
            if (ids.Count == 0)
                return 0;

            // Lo mismo que «Cliente activo» del formulario de edición, sin otra regla. UpdatedAt y UpdatedBy los pone SaveChangesAsync.
            var clientes = await _context.Clientes
                .Where(c => ids.Contains(c.Id) && !c.IsDeleted && c.Activo != activo)
                .ToListAsync();
            foreach (var cliente in clientes)
                cliente.Activo = activo;

            await _context.SaveChangesAsync();
            _logger.LogInformation("Clientes {Accion} de una vez: {Cantidad} de {Marcados} marcados",
                activo ? "reactivados" : "desactivados", clientes.Count, ids.Count);
            return clientes.Count;
        }

        public async Task<CondicionIvaCliente?> ObtenerCondicionIvaPorDefectoAsync()
        {
            var texto = await _context.EmpresasConfiguracion.AsNoTracking()
                .OrderBy(e => e.Id)
                .Select(e => e.CondicionFiscalClientePorDefecto)
                .FirstOrDefaultAsync();
            return CondicionesIva.DesdeTexto(texto);
        }

        /// <summary>Motivo por el que NO se puede dar de baja al cliente (créditos vigentes o cuotas impagas); null si se puede.</summary>
        private async Task<string?> ObtenerMotivoBloqueoBajaInternoAsync(int id)
        {
            var creditos = await _context.Creditos
                .ConCreditosEnDolares()
                .AsNoTracking()
                .Where(cr => cr.ClienteId == id && !cr.IsDeleted)
                .Select(cr => new { cr.Numero, cr.Estado })
                .ToListAsync();

            var vigentes = creditos.Where(cr => !ClienteConcurrencia.EsCreditoCerrado(cr.Estado)).ToList();
            if (vigentes.Count > 0)
            {
                var detalle = string.Join(", ", vigentes.Take(3).Select(cr => cr.Numero));
                return $"No se puede dar de baja al cliente: tiene {vigentes.Count} crédito(s) vigente(s) o con deuda pendiente ({detalle}{(vigentes.Count > 3 ? ", …" : "")}). " +
                       "Finalizá o cancelá esos créditos antes de darlo de baja.";
            }

            var cuotasImpagas = await _context.Cuotas.ConCreditosEnDolares().AnyAsync(cu =>
                !cu.IsDeleted &&
                cu.Credito.ClienteId == id &&
                !cu.Credito.IsDeleted &&
                cu.Estado != EstadoCuota.Pagada &&
                cu.Estado != EstadoCuota.Cancelada &&
                cu.Credito.Estado != EstadoCredito.Cancelado &&
                cu.Credito.Estado != EstadoCredito.Rechazado);
            return cuotasImpagas
                ? "No se puede dar de baja al cliente: tiene cuotas pendientes de pago. Cobrá o cancelá esas cuotas antes de darlo de baja."
                : null;
        }

        public async Task<IEnumerable<Cliente>> SearchAsync(
            string? searchTerm,
            string? tipoDocumento,
            bool? soloActivos,
            bool? conCreditosActivos,
            decimal? puntajeMinimo,
            string? orderBy,
            string? orderDirection,
            string? nivelRiesgo = null)
        {
            var query = AplicarFiltrosBusqueda(
                BaseQuery(),
                searchTerm, tipoDocumento, soloActivos, conCreditosActivos, puntajeMinimo, nivelRiesgo);

            query = AplicarOrden(query, orderBy, orderDirection);

            return await query.ToListAsync();
        }

        public async Task<(List<Cliente> Items, int Total, int PageNumber)> SearchPagedAsync(
            string? searchTerm = null,
            string? tipoDocumento = null,
            bool? soloActivos = null,
            bool? conCreditosActivos = null,
            decimal? puntajeMinimo = null,
            string? nivelRiesgo = null,
            string? orderBy = null,
            string? orderDirection = null,
            int page = 1,
            int pageSize = 25)
        {
            var query = AplicarFiltrosBusqueda(
                BaseQuery(),
                searchTerm, tipoDocumento, soloActivos, conCreditosActivos, puntajeMinimo, nivelRiesgo);

            var total = await query.CountAsync();

            var pageSizeEfectivo = pageSize < 1 ? 25 : Math.Min(pageSize, 100);
            var totalPaginas = total == 0 ? 0 : (int)Math.Ceiling(total / (double)pageSizeEfectivo);

            var pageEfectiva = page < 1 ? 1 : page;
            if (totalPaginas == 0)
                pageEfectiva = 1;
            else if (pageEfectiva > totalPaginas)
                pageEfectiva = totalPaginas;

            query = AplicarOrden(query, orderBy, orderDirection);

            var items = await query
                .Skip((pageEfectiva - 1) * pageSizeEfectivo)
                .Take(pageSizeEfectivo)
                .ToListAsync();

            return (items, total, pageEfectiva);
        }

        // QueryFilter no aplica IsDeleted automáticamente.
        private IQueryable<Cliente> BaseQuery() =>
            _context.Clientes
                .ConCreditosEnDolares()   // Fase 4.4: el listado ve los créditos en dólares (cuenta créditos activos y separa su deuda)
                .AsNoTracking()
                .Where(c => !c.IsDeleted)
                // Necesario para que AutoMapper calcule correctamente CreditosActivos/MontoAdeudado en Index.
                .Include(c => c.Creditos.Where(cr => !cr.IsDeleted && cr.Estado == EstadoCredito.Activo))
                .AsQueryable();

        private static IQueryable<Cliente> AplicarFiltrosBusqueda(
            IQueryable<Cliente> query,
            string? searchTerm,
            string? tipoDocumento,
            bool? soloActivos,
            bool? conCreditosActivos,
            decimal? puntajeMinimo,
            string? nivelRiesgo)
        {
            if (!string.IsNullOrWhiteSpace(searchTerm))
            {
                var term = searchTerm.Trim();

                query = query.Where(c =>
                    (c.Nombre ?? string.Empty).Contains(term) ||
                    (c.Apellido ?? string.Empty).Contains(term) ||
                    (c.NumeroDocumento ?? string.Empty).Contains(term) ||
                    (c.Email ?? string.Empty).Contains(term) ||
                    (c.Telefono ?? string.Empty).Contains(term) ||
                    (c.TelefonoAlternativo ?? string.Empty).Contains(term) ||
                    // El área va en su propio campo: «2271 555123» o «2271555123» también encuentran al cliente.
                    ((c.CodigoArea ?? string.Empty) + " " + (c.Telefono ?? string.Empty)).Contains(term) ||
                    ((c.CodigoArea ?? string.Empty) + (c.Telefono ?? string.Empty)).Contains(term) ||
                    ((c.CodigoAreaAlternativo ?? string.Empty) + " " + (c.TelefonoAlternativo ?? string.Empty)).Contains(term) ||
                    ((c.CodigoAreaAlternativo ?? string.Empty) + (c.TelefonoAlternativo ?? string.Empty)).Contains(term) ||
                    (c.CuilCuit ?? string.Empty).Contains(term));
            }

            if (!string.IsNullOrWhiteSpace(tipoDocumento))
                query = query.Where(c => c.TipoDocumento == tipoDocumento);

            if (soloActivos.HasValue)
                query = query.Where(c => c.Activo == soloActivos.Value);

            if (conCreditosActivos.HasValue && conCreditosActivos.Value)
            {
                query = query.Where(c =>
                    c.Creditos.Any(cr => !cr.IsDeleted && cr.Estado == EstadoCredito.Activo));
            }

            if (puntajeMinimo.HasValue)
                query = query.Where(c => c.PuntajeRiesgo >= puntajeMinimo.Value);

            var nivelesBucket = ClienteHelper.NivelesRiesgoDeBucket(nivelRiesgo);
            if (nivelesBucket.Count > 0)
                query = query.Where(c => nivelesBucket.Contains(c.NivelRiesgo));

            return query;
        }

        private static IQueryable<Cliente> AplicarOrden(IQueryable<Cliente> query, string? orderBy, string? orderDirection)
        {
            var desc = string.Equals(orderDirection, "desc", StringComparison.OrdinalIgnoreCase);

            return (orderBy?.Trim().ToLowerInvariant()) switch
            {
                "documento" => desc
                    ? query.OrderByDescending(c => c.NumeroDocumento).ThenByDescending(c => c.TipoDocumento)
                    : query.OrderBy(c => c.NumeroDocumento).ThenBy(c => c.TipoDocumento),

                "nombre" => desc
                    ? query.OrderByDescending(c => c.Apellido).ThenByDescending(c => c.Nombre)
                    : query.OrderBy(c => c.Apellido).ThenBy(c => c.Nombre),

                "puntaje" => desc
                    ? query.OrderByDescending(c => c.PuntajeRiesgo)
                    : query.OrderBy(c => c.PuntajeRiesgo),

                "activo" => desc
                    ? query.OrderByDescending(c => c.Activo)
                    : query.OrderBy(c => c.Activo),

                _ => desc
                    ? query.OrderByDescending(c => c.CreatedAt)
                    : query.OrderBy(c => c.CreatedAt)
            };
        }

        public async Task ActualizarPuntajeRiesgoAsync(int clienteId, decimal nuevoPuntaje, string actualizadoPor)
        {
            var cliente = await _context.Clientes
                .FirstOrDefaultAsync(c => c.Id == clienteId && !c.IsDeleted);

            if (cliente == null)
                throw new InvalidOperationException("Cliente no encontrado.");

            var puntajeAnterior = cliente.PuntajeRiesgo;
            cliente.PuntajeRiesgo = nuevoPuntaje;
            cliente.UpdatedBy = actualizadoPor;
            cliente.UpdatedAt = DateTime.UtcNow;

            _context.ClientesPuntajeHistorial.Add(new ClientePuntajeHistorial
            {
                ClienteId = clienteId,
                Puntaje = nuevoPuntaje,
                NivelRiesgo = cliente.NivelRiesgo,
                Fecha = DateTime.UtcNow,
                Origen = "ActualizacionManual",
                Observacion = $"Puntaje actualizado de {puntajeAnterior} a {nuevoPuntaje}",
                RegistradoPor = actualizadoPor
            });

            await _context.SaveChangesAsync();

            _logger.LogInformation(
                "Puntaje de riesgo actualizado - ClienteId {ClienteId} - De {PuntajeAnterior} a {NuevoPuntaje} - Por {Usuario}",
                clienteId, puntajeAnterior, nuevoPuntaje, actualizadoPor);
        }

        public async Task<bool> AsignarNivelCreditoManualAsync(
            int clienteId,
            int nivel,
            string motivo,
            string usuario)
        {
            // VALID-L2: NivelCreditoManual es un puntaje de 0 a 5 (ver ClienteCreditoConfiguracion).
            if (nivel < 0 || nivel > 5)
            {
                throw new InvalidOperationException("El puntaje crediticio manual debe estar entre 0 y 5.");
            }
            LongitudTexto.Validar(motivo, 1000, "El motivo");

            var cliente = await _context.Clientes
                .FirstOrDefaultAsync(c => c.Id == clienteId && !c.IsDeleted);

            if (cliente == null)
                return false;

            if (string.IsNullOrWhiteSpace(motivo))
                throw new InvalidOperationException("El motivo del nivel manual es obligatorio.");

            var config = await _context.ClientesCreditoConfiguraciones
                .FirstOrDefaultAsync(c => c.ClienteId == clienteId);

            if (config == null)
            {
                config = new ClienteCreditoConfiguracion
                {
                    ClienteId = clienteId,
                    CreatedAt = DateTime.UtcNow
                };
                _context.ClientesCreditoConfiguraciones.Add(config);
            }

            var nivelAnterior = config.NivelCreditoManual;
            config.NivelCreditoManual = nivel;
            config.MotivoNivelCreditoManual = motivo.Trim();
            config.NivelCreditoManualAsignadoPor = usuario;
            config.NivelCreditoManualAsignadoEnUtc = DateTime.UtcNow;
            config.UpdatedAt = DateTime.UtcNow;

            _context.ClientesPuntajeHistorial.Add(new ClientePuntajeHistorial
            {
                ClienteId = clienteId,
                Puntaje = nivel,
                NivelRiesgo = cliente.NivelRiesgo,
                Fecha = DateTime.UtcNow,
                Origen = "PuntajeCreditoManual",
                Observacion = nivelAnterior.HasValue
                    ? $"Puntaje manual actualizado de {nivelAnterior.Value} a {nivel}. Motivo: {motivo.Trim()}"
                    : $"Puntaje manual asignado a {nivel}. Motivo: {motivo.Trim()}",
                RegistradoPor = usuario
            });

            await _context.SaveChangesAsync();

            _logger.LogInformation(
                "Nivel crediticio manual asignado - ClienteId {ClienteId} - Nivel {Nivel} - Usuario {Usuario}",
                clienteId, nivel, usuario);

            return true;
        }

        public async Task<bool> LimpiarNivelCreditoManualAsync(int clienteId, string motivo, string usuario)
        {
            LongitudTexto.Validar(motivo, 1000, "El motivo");

            var cliente = await _context.Clientes
                .FirstOrDefaultAsync(c => c.Id == clienteId && !c.IsDeleted);

            if (cliente == null)
                return false;

            if (string.IsNullOrWhiteSpace(motivo))
                throw new InvalidOperationException("El motivo para limpiar el nivel manual es obligatorio.");

            var config = await _context.ClientesCreditoConfiguraciones
                .FirstOrDefaultAsync(c => c.ClienteId == clienteId);

            if (config == null || !config.NivelCreditoManual.HasValue)
                return true;

            var nivelAnterior = config.NivelCreditoManual.Value;
            config.NivelCreditoManual = null;
            config.MotivoNivelCreditoManual = null;
            config.NivelCreditoManualAsignadoPor = null;
            config.NivelCreditoManualAsignadoEnUtc = null;
            config.UpdatedAt = DateTime.UtcNow;

            _context.ClientesPuntajeHistorial.Add(new ClientePuntajeHistorial
            {
                ClienteId = clienteId,
                Puntaje = cliente.PuntajeRiesgo,
                NivelRiesgo = cliente.NivelRiesgo,
                Fecha = DateTime.UtcNow,
                Origen = "PuntajeCreditoManualLimpio",
                Observacion = $"Puntaje manual {nivelAnterior} limpiado. Motivo: {motivo.Trim()}",
                RegistradoPor = usuario
            });

            await _context.SaveChangesAsync();

            _logger.LogInformation(
                "Nivel crediticio manual limpiado - ClienteId {ClienteId} - NivelAnterior {NivelAnterior} - Usuario {Usuario}",
                clienteId, nivelAnterior, usuario);

            return true;
        }

        /// <summary>
        /// Últimos N registros de ClientePuntajeHistorial para un cliente, ordenados por fecha
        /// descendente. PuntajeAnterior se deriva del registro cronológicamente previo (no es
        /// una columna persistida).
        /// </summary>
        public async Task<List<ClientePuntajeHistorialItemViewModel>> GetHistorialPuntajeAsync(int clienteId, int top = 5)
        {
            var registros = await _context.ClientesPuntajeHistorial
                .AsNoTracking()
                .Where(h => h.ClienteId == clienteId)
                .OrderByDescending(h => h.Fecha)
                .ThenByDescending(h => h.Id)
                .Take(top + 1)
                .ToListAsync();

            var resultado = new List<ClientePuntajeHistorialItemViewModel>();
            for (int i = 0; i < registros.Count && i < top; i++)
            {
                resultado.Add(new ClientePuntajeHistorialItemViewModel
                {
                    Fecha = registros[i].Fecha,
                    PuntajeNuevo = registros[i].Puntaje,
                    PuntajeAnterior = i + 1 < registros.Count ? registros[i + 1].Puntaje : null,
                    Origen = registros[i].Origen,
                    RegistradoPor = registros[i].RegistradoPor,
                    Observacion = registros[i].Observacion
                });
            }

            return resultado;
        }
    }
}
