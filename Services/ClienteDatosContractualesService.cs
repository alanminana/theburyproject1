using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;

namespace TheBuryProject.Services
{
    public class ClienteDatosContractualesService : IClienteDatosContractualesService
    {
        // Mismos topes que Cliente (StringLength) y mismos campos que ContratoVentaCreditoService.ValidarCliente.
        private static readonly (string Propiedad, string Etiqueta, int Max, Func<ClienteDatosContractualesDto, string> Leer)[] Campos =
        {
            (nameof(ClienteDatosContractualesDto.Nombre), "Nombre", 100, d => d.Nombre),
            (nameof(ClienteDatosContractualesDto.Apellido), "Apellido", 100, d => d.Apellido),
            (nameof(ClienteDatosContractualesDto.TipoDocumento), "Tipo de documento", 20, d => d.TipoDocumento),
            (nameof(ClienteDatosContractualesDto.NumeroDocumento), "Número de documento", 20, d => d.NumeroDocumento),
            (nameof(ClienteDatosContractualesDto.Domicilio), "Domicilio", 200, d => d.Domicilio),
            (nameof(ClienteDatosContractualesDto.Localidad), "Localidad", 100, d => d.Localidad),
            (nameof(ClienteDatosContractualesDto.Telefono), "Teléfono", 20, d => d.Telefono),
        };

        private readonly AppDbContext _context;
        private readonly ILogger<ClienteDatosContractualesService> _logger;

        public ClienteDatosContractualesService(AppDbContext context, ILogger<ClienteDatosContractualesService> logger)
        {
            _context = context;
            _logger = logger;
        }

        public async Task<ClienteDatosContractualesEstado?> ObtenerAsync(int clienteId)
        {
            var cliente = await _context.Clientes
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == clienteId && !c.IsDeleted);

            if (cliente == null)
                return null;

            var datos = new ClienteDatosContractualesDto
            {
                ClienteId = cliente.Id,
                Nombre = cliente.Nombre ?? string.Empty,
                Apellido = cliente.Apellido ?? string.Empty,
                TipoDocumento = cliente.TipoDocumento ?? string.Empty,
                NumeroDocumento = cliente.NumeroDocumento ?? string.Empty,
                Domicilio = cliente.Domicilio ?? string.Empty,
                Localidad = cliente.Localidad ?? string.Empty,
                CodigoArea = cliente.CodigoArea ?? string.Empty,
                Telefono = cliente.Telefono ?? string.Empty,
            };

            return new ClienteDatosContractualesEstado
            {
                Datos = datos,
                Faltantes = Campos
                    .Where(c => string.IsNullOrWhiteSpace(c.Leer(datos)))
                    .Select(c => c.Propiedad)
                    .ToList()
            };
        }

        public async Task<ClienteDatosContractualesResultado> ActualizarAsync(ClienteDatosContractualesDto datos)
        {
            var limpio = new ClienteDatosContractualesDto
            {
                ClienteId = datos.ClienteId,
                Nombre = (datos.Nombre ?? string.Empty).Trim(),
                Apellido = (datos.Apellido ?? string.Empty).Trim(),
                // Mismo criterio que ClienteService: código del catálogo y número sin espacios, puntos ni guiones.
                TipoDocumento = TiposDocumentoIdentidad.NormalizarTipo(datos.TipoDocumento) ?? string.Empty,
                NumeroDocumento = TiposDocumentoIdentidad.NormalizarNumero(TiposDocumentoIdentidad.NormalizarTipo(datos.TipoDocumento), datos.NumeroDocumento),
                Domicilio = (datos.Domicilio ?? string.Empty).Trim(),
                Localidad = (datos.Localidad ?? string.Empty).Trim(),
                CodigoArea = (datos.CodigoArea ?? string.Empty).Trim(),
                Telefono = (datos.Telefono ?? string.Empty).Trim(),
            };

            var cliente = await _context.Clientes
                .FirstOrDefaultAsync(c => c.Id == limpio.ClienteId && !c.IsDeleted);

            if (cliente == null)
                return new ClienteDatosContractualesResultado { Errores = { "Cliente no encontrado." } };

            // El documento es la identidad del cliente (y de él se arma el CUIL): si ya está cargado
            // no se modifica desde acá, sólo se completa cuando falta. Se cambia en la edición del cliente.
            var conservaDocumento = !string.IsNullOrWhiteSpace(cliente.TipoDocumento)
                && !string.IsNullOrWhiteSpace(cliente.NumeroDocumento);
            if (conservaDocumento)
            {
                limpio.TipoDocumento = cliente.TipoDocumento;
                limpio.NumeroDocumento = cliente.NumeroDocumento;
            }

            var errores = new List<string>();
            foreach (var campo in Campos)
            {
                var valor = campo.Leer(limpio);
                if (string.IsNullOrWhiteSpace(valor))
                    errores.Add($"{campo.Etiqueta} es obligatorio.");
                else if (valor.Length > campo.Max)
                    errores.Add($"{campo.Etiqueta} no puede superar {campo.Max} caracteres.");
            }

            // Formato: las mismas reglas que el formulario completo de Cliente (nombre, documento, teléfono).
            if (errores.Count == 0)
            {
                var formato = new List<ValidationResult>();
                Validator.TryValidateObject(limpio, new ValidationContext(limpio), formato, validateAllProperties: true);
                errores.AddRange(formato
                    .Where(r => !(conservaDocumento && r.MemberNames.Contains(nameof(limpio.NumeroDocumento))))
                    .Select(r => r.ErrorMessage ?? "Dato inválido."));
            }

            if (errores.Count > 0)
                return new ClienteDatosContractualesResultado { Errores = errores };

            // Un documento ya cargado no cambia desde acá (queda tal como está guardado, con sus ceros o puntos): no se vuelve a
            // controlar, así una ficha gemela ya existente («07123456» y «7123456») se sigue pudiendo completar.
            var documentoCambio = !conservaDocumento && (cliente.TipoDocumento != limpio.TipoDocumento
                || TiposDocumentoIdentidad.NormalizarNumero(cliente.TipoDocumento, cliente.NumeroDocumento) != limpio.NumeroDocumento);

            // Al completar el documento, dos guardados a la vez con el mismo CUIL se serializan como en el alta y la edición.
            await using var transaccionCuil = documentoCambio
                ? await ClienteConcurrencia.SerializarPorCuilAsync(
                    _context, CuilHelper.Efectivo(limpio.TipoDocumento, limpio.NumeroDocumento, cliente.CuilCuit))
                : null;

            // Mismo criterio que el alta y la edición: compara contra la forma normalizada de lo ya guardado.
            if (documentoCambio && await ClienteService.MismoDocumento(_context.Clientes, limpio.TipoDocumento, limpio.NumeroDocumento)
                    .AnyAsync(c => c.Id != cliente.Id && !c.IsDeleted))
            {
                return new ClienteDatosContractualesResultado
                {
                    Errores = { "Ya existe otro cliente con ese tipo y número de documento." }
                };
            }

            if (documentoCambio && await ClienteService.BuscarMismoCuilAsync(
                    _context.Clientes.AsNoTracking(), limpio.TipoDocumento, limpio.NumeroDocumento, cliente.CuilCuit, cliente.Id) is { } mismoCuil)
            {
                return new ClienteDatosContractualesResultado { Errores = { ClienteService.MensajeMismoCuil(mismoCuil) } };
            }

            cliente.Nombre = limpio.Nombre;
            cliente.Apellido = limpio.Apellido;
            if (documentoCambio)
            {
                cliente.TipoDocumento = limpio.TipoDocumento;
                cliente.NumeroDocumento = limpio.NumeroDocumento;
            }
            // Con CUIT, CUIL o CDI el CUIL es el mismo número (como al guardar desde el formulario del cliente).
            if (TiposDocumentoIdentidad.ModoCuil(limpio.TipoDocumento) == ModoCuilDocumento.Numero)
                cliente.CuilCuit = CuilHelper.Efectivo(limpio.TipoDocumento, limpio.NumeroDocumento, cliente.CuilCuit);
            cliente.Domicilio = limpio.Domicilio;
            cliente.Localidad = limpio.Localidad;
            cliente.CodigoArea = limpio.CodigoArea.Length == 0 ? null : limpio.CodigoArea;
            cliente.Telefono = limpio.Telefono;
            cliente.UpdatedAt = DateTime.UtcNow;
            // Completar estos datos equivale a revisarlos (aviso periódico de actualización).
            cliente.FechaUltimaActualizacionDatos = cliente.UpdatedAt;

            try
            {
                await _context.SaveChangesAsync();
                if (transaccionCuil != null)
                    await transaccionCuil.CommitAsync();
            }
            catch (DbUpdateConcurrencyException ex)
            {
                _logger.LogWarning(ex, "Conflicto de concurrencia al completar datos contractuales del cliente {ClienteId}", cliente.Id);
                return new ClienteDatosContractualesResultado
                {
                    Errores = { "El cliente fue modificado por otro usuario. Volvé a abrir el formulario e intentá de nuevo." }
                };
            }

            _logger.LogInformation("Datos contractuales completados - Cliente {ClienteId}", cliente.Id);
            return new ClienteDatosContractualesResultado { Exito = true };
        }
    }
}
