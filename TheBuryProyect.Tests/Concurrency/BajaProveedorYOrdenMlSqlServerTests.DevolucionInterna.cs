using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using Xunit;

namespace TheBuryProject.Tests.Concurrency;

/// <summary>
/// P13 bis: la misma venta de Mercado Libre se devuelve a la vez desde Mercado Libre y desde Devoluciones. El stock vuelve una sola vez, gane quien gane,
/// y una devolución interrumpida no deja nada a medias.
/// </summary>
public partial class BajaProveedorYOrdenMlSqlServerTests
{
    private const string ConstanciaStock = "Mercado Libre ya había reingresado el stock de esta venta";

    [SqlServerConcFact(DisplayName = "[CAR-44] se carga una devolución interna mientras Mercado Libre reingresa el stock por su devolución: se completa y el stock vuelve una sola vez")]
    public Task ReingresoMlYDevolucionInternaSimultaneos() => ReingresoMlYDevolucionInternaAsync(porDevolucion: true);

    [SqlServerConcFact(DisplayName = "[CAR-45] se carga una devolución interna mientras Mercado Libre reingresa el stock por un reclamo: se completa y el stock vuelve una sola vez")]
    public Task ReclamoMlYDevolucionInternaSimultaneos() => ReingresoMlYDevolucionInternaAsync(porDevolucion: false);

    [SqlServerConcFact(DisplayName = "[CAR-46] Mercado Libre reingresa el stock mientras se completa una devolución interna: se rechaza y el stock vuelve una sola vez")]
    public async Task DevolucionInternaYReingresoMlSimultaneos()
    {
        var (ordenId, productoId) = await SembrarOrdenMlVendidaAsync();
        var id = await CrearYAprobarInternaAsync(ordenId, productoId);

        var r = await EnCarreraAsync(Commit, s => CompletarInternaAsync(s, id), s => DevolverAsync(s, ordenId));

        Assert.Equal("OK", r.Primera);
        Assert.StartsWith("La venta de esta orden ya tiene una devolución registrada en Devoluciones", r.Segunda);
        Assert.Equal((MercadoLibreDevolucionEstado.Ninguna, 10m, 1, 0), await FotoDevolucionAsync(ordenId, productoId));
        Assert.Equal((EstadoDevolucion.Completada, 1, false, 0), await FotoInternaAsync(id));
    }

    [SqlServerConcFact(DisplayName = "[CAR-47] la misma devolución interna se completa dos veces a la vez con el stock ya reingresado desde Mercado Libre: una sola vez y sin sumar")]
    public async Task DosCompletadosConElStockYaReingresado()
    {
        var (ordenId, productoId) = await SembrarOrdenMlVendidaAsync();
        Assert.Equal("OK", await EjecutarAsync(s => DevolverAsync(s, ordenId)));
        var id = await CrearYAprobarInternaAsync(ordenId, productoId);

        var r = await EnCarreraAsync(Commit, s => CompletarInternaAsync(s, id), s => CompletarInternaAsync(s, id));

        Assert.Equal("OK", r.Primera);
        Assert.Contains(r.Segunda, new[]
        {
            "Solo se pueden completar devoluciones aprobadas", "La devolución fue modificada por otro usuario. Recargá los datos e intentá nuevamente."
        });
        await AsegurarCompletadaSinSumarAsync(ordenId, productoId, id);
    }

    [SqlServerConcFact(DisplayName = "[CAR-48] completar la devolución interna falla con el stock ya reingresado desde Mercado Libre: no queda nada, y el reintento completa sin sumar")]
    public async Task CompletadoInterrumpidoConElStockYaReingresado()
    {
        var (ordenId, productoId) = await SembrarOrdenMlVendidaAsync();
        Assert.Equal("OK", await EjecutarAsync(s => DevolverAsync(s, ordenId)));
        var id = await CrearYAprobarInternaAsync(ordenId, productoId);

        // El estado, la constancia y la auditoría viajan juntos: la falla llega con todo enviado y sin confirmar.
        Assert.Contains("Falla inyectada", await EjecutarAsync(s => CompletarInternaAsync(s, id),
            new GatePlan("completar interrumpido", sql => sql == Commit) { FallarAlDisparar = true }));
        Assert.Equal((EstadoDevolucion.Aprobada, 1, false, 0), await FotoInternaAsync(id));
        await AsegurarUnReingresoAsync(ordenId, productoId);

        Assert.Equal("OK", await EjecutarAsync(s => CompletarInternaAsync(s, id)));
        await AsegurarCompletadaSinSumarAsync(ordenId, productoId, id);
    }

    // ------------------------------------------------------------------ escenarios, operaciones y fotos

    private async Task ReingresoMlYDevolucionInternaAsync(bool porDevolucion)
    {
        var (ordenId, productoId) = await SembrarOrdenMlVendidaAsync();
        var reclamo = await SembrarReclamoAsync(ordenId);
        var ventaId = await VentaDeAsync(ordenId);

        var r = await EnCarreraAsync(Commit,
            porDevolucion ? s => DevolverAsync(s, ordenId) : s => ResolverAsync(s, reclamo),
            s => CrearInternaAsync(s, ventaId, productoId));

        Assert.Equal(("OK", true), (r.Primera, r.SegundaEspero));
        var id = int.Parse(r.Segunda);
        Assert.Equal("OK", await EjecutarAsync(s => AprobarInternaAsync(s, id)));
        Assert.Equal("OK", await EjecutarAsync(s => CompletarInternaAsync(s, id)));
        await AsegurarCompletadaSinSumarAsync(ordenId, productoId, id);
    }

    private async Task<int> CrearYAprobarInternaAsync(int ordenId, int productoId)
    {
        var ventaId = await VentaDeAsync(ordenId);
        var id = int.Parse(await EjecutarAsync(s => CrearInternaAsync(s, ventaId, productoId)));
        Assert.Equal("OK", await EjecutarAsync(s => AprobarInternaAsync(s, id)));
        return id;
    }

    private static async Task<string> CrearInternaAsync(IServiceProvider s, int ventaId, int productoId)
    {
        var clienteId = await s.GetRequiredService<AppDbContext>().Ventas.Where(v => v.Id == ventaId).Select(v => v.ClienteId).SingleAsync();
        var creada = await s.GetRequiredService<IDevolucionService>().CrearDevolucionAsync(
            new Devolucion { VentaId = ventaId, ClienteId = clienteId!.Value, Descripcion = "QA", TipoResolucion = TipoResolucionDevolucion.NotaCredito },
            [new DevolucionDetalle { ProductoId = productoId, Cantidad = 1, AccionRecomendada = AccionProducto.ReintegrarStock }]);
        return creada.Id.ToString();
    }

    private static async Task<string> AprobarInternaAsync(IServiceProvider s, int id)
    {
        await s.GetRequiredService<IDevolucionService>().AprobarDevolucionAsync(id, ConcCurrentUser.Usuario, await VersionAsync(s, id));
        return "OK";
    }

    private static async Task<string> CompletarInternaAsync(IServiceProvider s, int id)
    {
        await s.GetRequiredService<IDevolucionService>().CompletarDevolucionAsync(id, await VersionAsync(s, id));
        return "OK";
    }

    private static Task<byte[]> VersionAsync(IServiceProvider s, int id) =>
        s.GetRequiredService<AppDbContext>().Devoluciones.Where(d => d.Id == id).Select(d => d.RowVersion).SingleAsync();

    private async Task AsegurarCompletadaSinSumarAsync(int ordenId, int productoId, int id)
    {
        Assert.Equal((EstadoDevolucion.Completada, 1, true, 1), await FotoInternaAsync(id));
        await AsegurarUnReingresoAsync(ordenId, productoId);
    }

    private async Task<(EstadoDevolucion Estado, int NotasDeCredito, bool ConConstancia, int Auditorias)> FotoInternaAsync(int id)
    {
        using var scope = fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var d = await ctx.Devoluciones.AsNoTracking().SingleAsync(x => x.Id == id);
        return (d.Estado, await ctx.NotasCredito.CountAsync(n => n.DevolucionId == id),
            (d.ObservacionesInternas ?? "").Contains(ConstanciaStock),
            await ctx.SeguridadEventosAuditoria.CountAsync(e => e.Modulo == "Devoluciones" && e.Entidad == "Devolucion:" + id));
    }
}
