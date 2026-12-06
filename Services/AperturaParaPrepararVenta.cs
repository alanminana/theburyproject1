using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Services.Interfaces;

namespace TheBuryProject.Services
{
    /// <summary>
    /// Fase 4.9 (circuito vendedor / cajero): caja en la que un usuario PREPARA una venta (alta y edición, sin cobrar).
    /// <list type="number">
    /// <item>Su propio turno abierto hoy, como siempre.</item>
    /// <item>Si no tiene turno propio (el vendedor del seed no tiene <c>caja.open</c>): el turno abierto hoy de una caja de cuyo padrón forma
    /// parte, abierto por otro usuario (el cajero). Si hay varias, la apertura más reciente.</item>
    /// </list>
    /// No amplía permisos ni toca dinero: confirmar, cobrar, facturar y anular siguen exigiendo el turno PROPIO de quien lo hace
    /// (<c>ObtenerAperturaActivaParaUsuarioAsync</c>), y la confirmación reasigna la venta a esa caja. El padrón se sigue exigiendo al vender.
    /// </summary>
    public static class AperturaParaPrepararVenta
    {
        public static async Task<AperturaCaja?> ResolverAsync(
            AppDbContext context, ICajaService cajaService, IRelojComercial reloj, string? userName, string? userId,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(userName))
                return null;
            var propia = await cajaService.ObtenerAperturaActivaParaUsuarioAsync(userName);
            if (propia is not null || string.IsNullOrWhiteSpace(userId))
                return propia;

            var inicioDiaUtc = TimeZoneInfo.ConvertTimeToUtc(
                DateTime.SpecifyKind(reloj.InicioDiaComercial, DateTimeKind.Unspecified), reloj.ZonaComercial);
            return await context.AperturasCaja
                .Include(a => a.Caja)
                .Where(a => !a.Cerrada && !a.IsDeleted && a.FechaApertura >= inicioDiaUtc
                            && context.CajaVendedores.Any(cv => cv.CajaId == a.CajaId && cv.VendedorUserId == userId && !cv.IsDeleted))
                .OrderByDescending(a => a.FechaApertura)
                .FirstOrDefaultAsync(cancellationToken);
        }
    }
}
