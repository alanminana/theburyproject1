using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Services.Interfaces;

namespace TheBuryProject.Services;

public class SeguridadAuditoriaService : ISeguridadAuditoriaService
{
    private readonly AppDbContext _context;
    private readonly ICurrentUserService _currentUserService;
    private readonly ILogger<SeguridadAuditoriaService> _logger;

    public SeguridadAuditoriaService(
        AppDbContext context,
        ICurrentUserService currentUserService,
        ILogger<SeguridadAuditoriaService> logger)
    {
        _context = context;
        _currentUserService = currentUserService;
        _logger = logger;
    }

    private SeguridadEventoAuditoria CrearEvento(string modulo, string accion, string entidad, string? detalle) => new()
    {
        FechaEvento = DateTime.UtcNow,
        UsuarioId = _currentUserService.GetUserId(),
        UsuarioNombre = _currentUserService.GetUsername(),
        Modulo = string.IsNullOrWhiteSpace(modulo) ? "Seguridad" : modulo.Trim(),
        Accion = accion.Trim(),
        Entidad = entidad.Trim(),
        Detalle = string.IsNullOrWhiteSpace(detalle) ? null : detalle.Trim(),
        DireccionIp = _currentUserService.GetIpAddress()
    };

    public void AgregarEvento(string modulo, string accion, string entidad, string? detalle = null) =>
        _context.Set<SeguridadEventoAuditoria>().Add(CrearEvento(modulo, accion, entidad, detalle));

    public async Task<bool> RegistrarEventoAgrupadoAsync(string modulo, string accion, string entidad, string? detalle, TimeSpan ventana)
    {
        try
        {
            var ip = _currentUserService.GetIpAddress();
            var desde = DateTime.UtcNow - ventana;
            var moduloN = string.IsNullOrWhiteSpace(modulo) ? "Seguridad" : modulo.Trim();
            var accionN = accion.Trim();
            var entidadN = entidad.Trim();

            var yaExiste = await _context.Set<SeguridadEventoAuditoria>()
                .AsNoTracking()
                .AnyAsync(e => e.Modulo == moduloN && e.Accion == accionN && e.Entidad == entidadN
                               && e.DireccionIp == ip && e.FechaEvento >= desde);
            if (yaExiste)
                return false;

            _context.Set<SeguridadEventoAuditoria>().Add(CrearEvento(modulo, accion, entidad, detalle));
            await _context.SaveChangesAsync();
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "No se pudo registrar evento agrupado de auditoría {Modulo}/{Accion}", modulo, accion);
            return false;
        }
    }

    public async Task RegistrarEventoAsync(string modulo, string accion, string entidad, string? detalle = null)
    {
        try
        {
            _context.Set<SeguridadEventoAuditoria>().Add(CrearEvento(modulo, accion, entidad, detalle));
            await _context.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "No se pudo registrar evento de auditoría de seguridad {Modulo}/{Accion} sobre {Entidad}",
                modulo, accion, entidad);
        }
    }

    public async Task<AuditoriaQueryResult> ConsultarEventosAsync(
        string? usuario = null,
        string? modulo = null,
        string? accion = null,
        DateOnly? desde = null,
        DateOnly? hasta = null,
        int skip = 0,
        int? take = null)
    {
        var query = _context.SeguridadEventosAuditoria
            .AsNoTracking()
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(usuario))
            query = query.Where(r => r.UsuarioNombre == usuario);

        if (!string.IsNullOrWhiteSpace(modulo))
            query = query.Where(r => r.Modulo == modulo);

        if (!string.IsNullOrWhiteSpace(accion))
            query = query.Where(r => r.Accion == accion);

        // Desde/hasta son días comerciales elegidos por la persona; FechaEvento es un instante UTC.
        if (desde.HasValue)
        {
            var desdeUtc = FechaComercial.InicioDiaUtc(desde.Value.ToDateTime(TimeOnly.MinValue));
            query = query.Where(r => r.FechaEvento >= desdeUtc);
        }

        if (hasta.HasValue && hasta.Value < DateOnly.MaxValue)
        {
            var hastaExclusivoUtc = FechaComercial.InicioDiaUtc(hasta.Value.AddDays(1).ToDateTime(TimeOnly.MinValue));
            query = query.Where(r => r.FechaEvento < hastaExclusivoUtc);
        }

        var totalRegistros = await query.CountAsync();

        var ordered = query.OrderByDescending(r => r.FechaEvento).AsQueryable();
        if (skip > 0)
            ordered = ordered.Skip(skip);
        if (take.HasValue)
            ordered = ordered.Take(take.Value);

        var registros = await ordered
            .Select(r => new AuditoriaRegistro
            {
                FechaHora = r.FechaEvento,
                Usuario = r.UsuarioNombre,
                Accion = r.Accion,
                Modulo = r.Modulo,
                Entidad = r.Entidad,
                Detalle = r.Detalle ?? string.Empty
            })
            .ToListAsync();

        var allEvents = _context.SeguridadEventosAuditoria.AsNoTracking();

        return new AuditoriaQueryResult
        {
            Registros = registros,
            TotalRegistros = totalRegistros,
            Usuarios = await allEvents.Select(r => r.UsuarioNombre).Distinct().OrderBy(u => u).ToListAsync(),
            Modulos = await allEvents.Select(r => r.Modulo).Distinct().OrderBy(m => m).ToListAsync(),
            Acciones = await allEvents.Select(r => r.Accion).Distinct().OrderBy(a => a).ToListAsync()
        };
    }
}
