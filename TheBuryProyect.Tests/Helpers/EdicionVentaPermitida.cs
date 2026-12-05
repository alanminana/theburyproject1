using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Services;

namespace TheBuryProject.Tests.Helpers;

/// <summary>
/// Fase 4.9 (circuito de permisos): los controllers resuelven <see cref="IVentaEdicionAutorizacion"/> desde RequestServices y, sin él, solo
/// dejan pasar ventas.update (fail-closed). Las pruebas unitarias de controllers que no miden permisos registran este doble, que permite
/// modificar cualquier venta; la propiedad de los borradores se prueba en VentaCircuitoPermisosHttpTests.
/// </summary>
public sealed class EdicionVentaPermitida : IVentaEdicionAutorizacion
{
    public bool TieneEdicionGeneral() => true;

    public Task<string?> MotivoParaNoEditarAsync(int ventaId, CancellationToken cancellationToken = default) =>
        Task.FromResult<string?>(null);

    public Task<string?> MotivoParaNoEditarCreditoAsync(int creditoId, int? ventaId, CancellationToken cancellationToken = default) =>
        Task.FromResult<string?>(null);

    public Task<string?> MotivoParaNoEditarCreditoDeVentaAsync(int ventaId, CancellationToken cancellationToken = default) =>
        Task.FromResult<string?>(null);

    /// <summary>Registra el doble en los RequestServices del contexto (y devuelve el mismo contexto).</summary>
    public static DefaultHttpContext En(DefaultHttpContext httpContext)
    {
        httpContext.RequestServices = new ServiceCollection()
            .AddSingleton<IVentaEdicionAutorizacion, EdicionVentaPermitida>()
            // Con RequestServices presente, Controller.Url resuelve la fábrica; se conserva el comportamiento previo (sin servicios, Url quedaba
            // null) salvo que la prueba fije su propio Url.
            .AddSingleton<IUrlHelperFactory, SinUrlHelper>()
            .BuildServiceProvider();
        return httpContext;
    }

    private sealed class SinUrlHelper : IUrlHelperFactory
    {
        public Microsoft.AspNetCore.Mvc.IUrlHelper GetUrlHelper(Microsoft.AspNetCore.Mvc.ActionContext context) => null!;
    }
}
