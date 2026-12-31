using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Services.Auditoria;
using TheBuryProject.Services.Interfaces;

namespace TheBuryProject.Services
{
    public class ConfiguracionRentabilidadService : IConfiguracionRentabilidadService
    {
        private readonly AppDbContext _context;
        private readonly ISeguridadAuditoriaService? _auditoria;

        public ConfiguracionRentabilidadService(AppDbContext context, ISeguridadAuditoriaService? auditoria = null)
        {
            _context = context;
            _auditoria = auditoria;
        }

        // B-6 (R10): el cambio de los márgenes deja el valor de antes y el de después.
        public const string ModuloAuditoria = "configuracion";
        public const string AccionAuditoria = "MargenesRentabilidad";

        private static readonly CampoAuditado[] Campos =
        [
            new(nameof(ConfiguracionRentabilidad.MargenBajoMax), "Margen bajo: menos de", FormatoAuditoria.Porcentaje),
            new(nameof(ConfiguracionRentabilidad.MargenAltoMin), "Margen alto: desde", FormatoAuditoria.Porcentaje),
        ];

        public async Task<ConfiguracionRentabilidad> GetConfiguracionAsync()
        {
            var config = await _context.ConfiguracionesRentabilidad
                .AsNoTracking()
                .OrderByDescending(c => c.Id)
                .FirstOrDefaultAsync(c => !c.IsDeleted);

            return config ?? new ConfiguracionRentabilidad();
        }

        public async Task<ConfiguracionRentabilidad> SaveConfiguracionAsync(decimal margenBajoMax, decimal margenAltoMin)
        {
            Validar(margenBajoMax, margenAltoMin);

            var config = await _context.ConfiguracionesRentabilidad
                .OrderByDescending(c => c.Id)
                .FirstOrDefaultAsync(c => !c.IsDeleted);

            if (config == null)
            {
                config = new ConfiguracionRentabilidad
                {
                    CreatedAt = DateTime.UtcNow
                };
                _context.ConfiguracionesRentabilidad.Add(config);
            }

            config.MargenBajoMax = margenBajoMax;
            config.MargenAltoMin = margenAltoMin;
            config.UpdatedAt = DateTime.UtcNow;

            if (_auditoria != null && DiferenciasAuditoria.Cambios(_context.Entry(config), Campos, new ConfiguracionRentabilidad()) is { } cambios)
                _auditoria.AgregarEvento(ModuloAuditoria, AccionAuditoria, nameof(ConfiguracionRentabilidad),
                    DiferenciasAuditoria.Detalle("Cambió los márgenes de rentabilidad", cambios));

            await _context.SaveChangesAsync();
            return config;
        }

        private static void Validar(decimal margenBajoMax, decimal margenAltoMin)
        {
            if (margenBajoMax < 0 || margenBajoMax > 100)
                throw new ArgumentOutOfRangeException(nameof(margenBajoMax), "El margen bajo debe estar entre 0 y 100.");

            if (margenAltoMin < 0 || margenAltoMin > 100)
                throw new ArgumentOutOfRangeException(nameof(margenAltoMin), "El margen alto debe estar entre 0 y 100.");

            if (margenBajoMax >= margenAltoMin)
                throw new ArgumentException("El margen bajo debe ser menor al margen alto.");
        }
    }
}
