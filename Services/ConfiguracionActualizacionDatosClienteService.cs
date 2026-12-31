using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Services.Auditoria;
using TheBuryProject.Services.Interfaces;

namespace TheBuryProject.Services
{
    public class ConfiguracionActualizacionDatosClienteService : IConfiguracionActualizacionDatosClienteService
    {
        private readonly AppDbContext _context;
        private readonly ISeguridadAuditoriaService? _auditoria;

        public ConfiguracionActualizacionDatosClienteService(AppDbContext context, ISeguridadAuditoriaService? auditoria = null)
        {
            _context = context;
            _auditoria = auditoria;
        }

        // B-6 (R10): el cambio del aviso deja el valor de antes y el de después.
        public const string ModuloAuditoria = "configuracion";
        public const string AccionAuditoria = "AvisoDatosCliente";

        private static readonly CampoAuditado[] Campos =
        [
            new(nameof(ConfiguracionActualizacionDatosCliente.Activa), "Avisar cuando los datos de un cliente llevan mucho tiempo sin revisarse",
                FormatoAuditoria.SiNo),
            new(nameof(ConfiguracionActualizacionDatosCliente.DiasRevision), "Avisar cada (días)"),
        ];

        public async Task<ConfiguracionActualizacionDatosCliente> GetConfiguracionAsync()
        {
            var config = await _context.ConfiguracionesActualizacionDatosCliente
                .AsNoTracking()
                .OrderByDescending(c => c.Id)
                .FirstOrDefaultAsync(c => !c.IsDeleted);

            return config ?? ConfiguracionActualizacionDatosCliente.CrearDefault();
        }

        public async Task<ConfiguracionActualizacionDatosCliente> SaveConfiguracionAsync(bool activa, int diasRevision)
        {
            if (diasRevision < ConfiguracionActualizacionDatosCliente.DiasRevisionMinimo
                || diasRevision > ConfiguracionActualizacionDatosCliente.DiasRevisionMaximo)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(diasRevision),
                    $"Los días deben estar entre {ConfiguracionActualizacionDatosCliente.DiasRevisionMinimo} y {ConfiguracionActualizacionDatosCliente.DiasRevisionMaximo}.");
            }

            var config = await _context.ConfiguracionesActualizacionDatosCliente
                .OrderByDescending(c => c.Id)
                .FirstOrDefaultAsync(c => !c.IsDeleted);

            if (config == null)
            {
                config = new ConfiguracionActualizacionDatosCliente { CreatedAt = DateTime.UtcNow };
                _context.ConfiguracionesActualizacionDatosCliente.Add(config);
            }

            config.Activa = activa;
            config.DiasRevision = diasRevision;
            config.UpdatedAt = DateTime.UtcNow;

            if (_auditoria != null
                && DiferenciasAuditoria.Cambios(_context.Entry(config), Campos, ConfiguracionActualizacionDatosCliente.CrearDefault()) is { } cambios)
                _auditoria.AgregarEvento(ModuloAuditoria, AccionAuditoria, nameof(ConfiguracionActualizacionDatosCliente),
                    DiferenciasAuditoria.Detalle("Cambió el aviso de datos desactualizados", cambios));

            await _context.SaveChangesAsync();
            return config;
        }

        public async Task<ActualizacionDatosClienteEstado> EvaluarClienteAsync(int clienteId)
        {
            var config = await GetConfiguracionAsync();
            if (!config.Activa)
                return ActualizacionDatosClienteEstado.NoRequiere;

            var cliente = await _context.Clientes
                .AsNoTracking()
                .Where(c => c.Id == clienteId && !c.IsDeleted && c.Activo)
                .Select(c => new { c.FechaUltimaActualizacionDatos, c.CreatedAt })
                .FirstOrDefaultAsync();

            if (cliente == null)
                return ActualizacionDatosClienteEstado.NoRequiere;

            var requiere = config.RequiereActualizacion(
                cliente.FechaUltimaActualizacionDatos, cliente.CreatedAt, DateTime.UtcNow, out var dias);

            return new ActualizacionDatosClienteEstado(requiere, dias, config.DiasRevision);
        }
    }
}
