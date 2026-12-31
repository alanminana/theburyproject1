using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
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

    /// <summary>Los eventos de esta operación; uno llegó a guardarse cuando la base le dio su número.</summary>
    private readonly List<SeguridadEventoAuditoria> _eventosDeEstaOperacion = new();

    /// <summary>
    /// Eventos que son consecuencia de otra acción (lo que hace un módulo al guardar una venta, editar una plantilla o negar un
    /// permiso): no describen lo que hizo la persona, así que no reemplazan al registro automático de la acción.
    /// </summary>
    private static readonly HashSet<string> AccionesQueSonConsecuencia = new(StringComparer.OrdinalIgnoreCase)
    {
        "LiberarCredito", "CerrarAutorizacionPendiente", "InvalidarAutorizacionRazonNueva", "InvalidarExcepcionReferencias",
        "RetirarAutorizacionAnterior", "CancelarPorInvalidacionContrato", "Denegado",
    };

    public async Task<bool> RegistroEventoDelModuloAsync(string modulo)
    {
        var ids = _eventosDeEstaOperacion
            .Where(e => e.Id > 0 && !AccionesQueSonConsecuencia.Contains(e.Accion)
                        && string.Equals(RotulosAuditoria.Modulo(e.Modulo), modulo, StringComparison.OrdinalIgnoreCase))
            .Select(e => e.Id)
            .ToList();
        if (ids.Count == 0)
            return false;
        try
        {
            // Con el contexto de la petición: ve lo suyo sin esperar bloqueos y no ve lo que se revirtió.
            return await _context.Set<SeguridadEventoAuditoria>().AsNoTracking().AnyAsync(e => ids.Contains(e.Id));
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "No se pudo comprobar el evento propio de {Modulo}; se registra también el automático", modulo);
            return false;
        }
    }

    private SeguridadEventoAuditoria CrearEvento(string modulo, string accion, string entidad, string? detalle,
        string? usuarioId = null, string? usuarioNombre = null)
    {
        var evento = new SeguridadEventoAuditoria
        {
            FechaEvento = DateTime.UtcNow,
            UsuarioId = usuarioId ?? _currentUserService.GetUserId(),
            UsuarioNombre = usuarioNombre ?? _currentUserService.GetUsername(),
            Modulo = string.IsNullOrWhiteSpace(modulo) ? "Seguridad" : modulo.Trim(),
            Accion = accion.Trim(),
            Entidad = entidad.Trim(),
            Detalle = string.IsNullOrWhiteSpace(detalle) ? null : detalle.Trim(),
            DireccionIp = _currentUserService.GetIpAddress()
        };
        _eventosDeEstaOperacion.Add(evento);
        return evento;
    }

    public void AgregarEvento(string modulo, string accion, string entidad, string? detalle = null) =>
        _context.Set<SeguridadEventoAuditoria>().Add(CrearEvento(modulo, accion, entidad, detalle));

    public async Task RegistrarEventoDeAsync(string usuarioId, string usuarioNombre, string modulo, string accion, string entidad, string? detalle = null)
    {
        try
        {
            _context.Set<SeguridadEventoAuditoria>().Add(CrearEvento(modulo, accion, entidad, detalle, usuarioId, usuarioNombre));
            await _context.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "No se pudo registrar evento de auditoría de seguridad {Modulo}/{Accion} sobre {Entidad}",
                modulo, accion, entidad);
        }
    }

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
        var allEvents = _context.SeguridadEventosAuditoria.AsNoTracking();
        var modulosGuardados = await allEvents.Select(r => r.Modulo).Distinct().ToListAsync();
        var accionesGuardadas = await allEvents.Select(r => r.Accion).Distinct().ToListAsync();

        var query = allEvents.AsQueryable();

        if (!string.IsNullOrWhiteSpace(usuario))
            query = query.Where(r => r.UsuarioNombre == usuario);

        // Un mismo nombre puede venir de códigos de distintas épocas («clientes» y «Clientes»): se busca por todos.
        if (!string.IsNullOrWhiteSpace(modulo))
        {
            var modulos = DelMismoNombre(modulosGuardados, modulo, RotulosAuditoria.Modulo);
            query = query.Where(r => modulos.Contains(r.Modulo));
        }

        if (!string.IsNullOrWhiteSpace(accion))
        {
            var acciones = DelMismoNombre(accionesGuardadas, accion, RotulosAuditoria.Accion);
            query = query.Where(r => acciones.Contains(r.Accion));
        }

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

        var filas = await ordered
            .Select(r => new { r.FechaEvento, r.UsuarioNombre, r.Accion, r.Modulo, r.Entidad, r.Detalle })
            .ToListAsync();

        // «Usuario:<id>» (entrada y salida del sistema) se muestra con el nombre de la cuenta, no con su id interno.
        var idsUsuario = filas.Select(f => RotulosAuditoria.IdUsuarioDeEntidad(f.Entidad)).OfType<string>().Distinct().ToList();
        var nombres = idsUsuario.Count == 0
            ? new Dictionary<string, string>()
            : await _context.Users.AsNoTracking().Where(u => idsUsuario.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.UserName ?? u.Id);

        var registros = filas.Select(r => new AuditoriaRegistro
        {
            FechaHora = r.FechaEvento,
            Usuario = r.UsuarioNombre,
            Accion = r.Accion,
            Modulo = r.Modulo,
            Entidad = r.Entidad,
            Detalle = r.Detalle ?? string.Empty,
            UsuarioTexto = RotulosAuditoria.Usuario(r.UsuarioNombre, r.Accion),
            AccionTexto = RotulosAuditoria.Accion(r.Accion),
            ModuloTexto = RotulosAuditoria.Modulo(r.Modulo),
            EntidadTexto = RotulosAuditoria.Entidad(r.Entidad, nombres),
        }).ToList();

        return new AuditoriaQueryResult
        {
            Registros = registros,
            TotalRegistros = totalRegistros,
            Usuarios = await allEvents.Select(r => r.UsuarioNombre).Distinct().OrderBy(u => u).ToListAsync(),
            Modulos = UnoPorNombre(modulosGuardados, RotulosAuditoria.Modulo),
            Acciones = UnoPorNombre(accionesGuardadas, RotulosAuditoria.Accion)
        };
    }

    /// <summary>Los códigos guardados que se muestran con el mismo nombre que <paramref name="elegido"/> (él incluido).</summary>
    private static List<string> DelMismoNombre(IEnumerable<string> guardados, string elegido, Func<string?, string> nombre)
    {
        var buscado = nombre(elegido);
        return guardados.Where(c => string.Equals(nombre(c), buscado, StringComparison.CurrentCultureIgnoreCase))
            .Append(elegido).Distinct().ToList();
    }

    /// <summary>Un código por nombre para los filtros, ordenados por código (el nombre lo pone la vista).</summary>
    private static List<string> UnoPorNombre(IEnumerable<string> guardados, Func<string?, string> nombre)
        => guardados.OrderBy(c => c, StringComparer.Ordinal)
            .GroupBy(c => nombre(c), StringComparer.CurrentCultureIgnoreCase)
            .Select(g => g.First())
            .OrderBy(c => c, StringComparer.Ordinal)
            .ToList();
}
