using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Controllers;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Tests.Infrastructure;
using TheBuryProject.ViewModels;
using Xunit;
using Xunit.Abstractions;

namespace TheBuryProject.Tests.Concurrency;

public sealed class BajasConcSqlHostFixture : ConcSqlHostFixture
{
    protected override string SufijoCatalogo => "_bajas";
}

/// <summary>
/// DEF-18 / DEF-22 contra SQL Server real, con el solapamiento forzado por compuerta: baja de crédito contra pago de cuota
/// (mismo lock de la fila del crédito) y dos bajas simultáneas del mismo usuario (ConcurrencyStamp de Identity).
/// </summary>
public class BajasSimultaneasSqlServerTests : IClassFixture<BajasConcSqlHostFixture>
{
    private static readonly TimeSpan Observacion = TimeSpan.FromSeconds(3);

    private readonly BajasConcSqlHostFixture _fx;
    private readonly ITestOutputHelper _out;

    public BajasSimultaneasSqlServerTests(BajasConcSqlHostFixture fx, ITestOutputHelper output)
    {
        _fx = fx;
        _out = output;
    }

    private async Task<string> EnScopeAsync(GatePlan? plan, Func<IServiceProvider, Task<string>> operacion)
    {
        try
        {
            ConcGateInterceptor.Plan.Value = plan;
            using var scope = _fx.Services.CreateScope();
            return await operacion(scope.ServiceProvider);
        }
        catch (Exception ex)
        {
            return $"{ex.GetType().Name}: {ex.Message}";
        }
        finally
        {
            ConcGateInterceptor.Plan.Value = null;
        }
    }

    private Task<string> EliminarAsync(int creditoId, GatePlan? plan = null) => Task.Run(() => EnScopeAsync(plan,
        async sp => "OK " + await sp.GetRequiredService<ICreditoService>().DeleteAsync(creditoId)));

    private Task<string> PagarAsync(EscenarioSembrado s, GatePlan? plan = null) => Task.Run(() => EnScopeAsync(plan,
        async sp => "OK " + await sp.GetRequiredService<ICreditoService>().PagarCuotaAsync(new PagarCuotaViewModel
        {
            CreditoId = s.CreditoId,
            CuotaId = s.CuotaIds[0],
            MontoPagado = 100m,
            MedioPago = "Efectivo"
        })));

    private async Task<EscenarioSembrado> SembrarCreditoSolicitadoAsync()
    {
        using var scope = _fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var s = await ConcSeed.SembrarAsync(ctx, _fx.AperturaCajaId, conIngresoDeVenta: false);
        var credito = await ctx.Creditos.FirstAsync(c => c.Id == s.CreditoId);
        credito.Estado = EstadoCredito.Solicitado;
        await ctx.SaveChangesAsync();
        return s;
    }

    private async Task<(bool Eliminado, int Pagos, int Cobros, decimal Pagado)> FotoAsync(EscenarioSembrado s)
    {
        using var scope = _fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var credito = await ctx.Creditos.IgnoreQueryFilters().AsNoTracking().FirstAsync(c => c.Id == s.CreditoId);
        var pagos = await ctx.PagosCuota.IgnoreQueryFilters().CountAsync(p => p.Cuota.CreditoId == s.CreditoId);
        var cobros = await ctx.MovimientosCaja.CountAsync(m => m.Concepto == ConceptoMovimientoCaja.CobroCuota
            && m.ReferenciaId != null && s.CuotaIds.Contains(m.ReferenciaId.Value));
        var pagado = await ctx.Cuotas.IgnoreQueryFilters().Where(c => c.CreditoId == s.CreditoId).SumAsync(c => c.MontoPagado);
        return (credito.IsDeleted, pagos, cobros, pagado);
    }

    private static async Task LlegarAsync(GatePlan plan, Task<string> operacion)
    {
        Assert.True(await Task.WhenAny(plan.Reached.Task, operacion) == plan.Reached.Task,
            "No llegó a la compuerta: " + (operacion.IsCompleted ? operacion.Result : "?"));
    }

    [SqlServerConcFact]
    public async Task PagoEnVuelo_LaBajaEsperaYSeRechaza()
    {
        var s = await SembrarCreditoSolicitadoAsync();
        var plan = new GatePlan("pago/en-vuelo", sql => sql.Contains("INSERT INTO [PagosCuota]", StringComparison.Ordinal));
        var pagar = PagarAsync(s, plan);
        await LlegarAsync(plan, pagar);

        var eliminar = EliminarAsync(s.CreditoId);
        await Task.WhenAny(eliminar, Task.Delay(Observacion));
        var esperaba = !eliminar.IsCompleted;
        plan.Release.TrySetResult();

        var (pago, baja) = (await pagar, await eliminar);
        _out.WriteLine($"pago: {pago}\nbaja: {baja}");
        Assert.True(esperaba, "La baja no esperó al pago en vuelo.");
        Assert.Equal("OK True", pago);
        Assert.Contains("pagos registrados", baja);
        Assert.Equal((false, 1, 1, 100m), await FotoAsync(s));
    }

    [SqlServerConcFact]
    public async Task BajaEnVuelo_ElPagoEsperaYNoCobra()
    {
        var s = await SembrarCreditoSolicitadoAsync();
        var plan = new GatePlan("baja/antes-de-escribir", sql => sql.Contains("UPDATE [Cre", StringComparison.Ordinal)
                                                              || sql.Contains("UPDATE [Cuotas]", StringComparison.Ordinal));
        var eliminar = EliminarAsync(s.CreditoId, plan);
        await LlegarAsync(plan, eliminar);

        var pagar = PagarAsync(s);
        await Task.WhenAny(pagar, Task.Delay(Observacion));
        var esperaba = !pagar.IsCompleted;
        plan.Release.TrySetResult();

        var (baja, pago) = (await eliminar, await pagar);
        _out.WriteLine($"baja: {baja}\npago: {pago}");
        Assert.True(esperaba, "El pago no esperó a la baja en vuelo.");
        Assert.Equal("OK True", baja);
        Assert.NotEqual("OK True", pago);
        Assert.Equal((true, 0, 0, 0m), await FotoAsync(s));
    }

    private Task<string> BajaDeUsuarioAsync(string id, string motivo, GatePlan? plan = null) => Task.Run(() => EnScopeAsync(plan, async sp =>
    {
        var controller = ActivatorUtilities.CreateInstance<UsuariosController>(sp);
        var http = new DefaultHttpContext { RequestServices = sp };
        controller.ControllerContext = new ControllerContext { HttpContext = http };
        controller.TempData = new TempDataDictionary(http, sp.GetRequiredService<ITempDataProvider>());
        controller.Url = new Microsoft.AspNetCore.Mvc.Routing.UrlHelper(
            new ActionContext(http, new Microsoft.AspNetCore.Routing.RouteData(), new Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor()));
        await controller.DeleteConfirmed(id, null, motivo);
        return string.Join(" | ", controller.TempData.Keys.Select(k => $"{k}={controller.TempData.Peek(k)}"));
    }));

    [SqlServerConcFact]
    public async Task DosBajasSimultaneasDeUsuario_SoloRegistraLaPrimera()
    {
        string id;
        using (var scope = _fx.Services.CreateScope())
        {
            var usuarios = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var nombre = "qa_conc_" + Guid.NewGuid().ToString("N")[..8];
            var user = new ApplicationUser { UserName = nombre, Email = nombre + "@example.invalid", Activo = true };
            Assert.True((await usuarios.CreateAsync(user, "Abcdef1!")).Succeeded);
            id = user.Id;
        }

        // La primera se detiene justo antes de escribir; la segunda ya leyó el usuario como activo.
        var plan = new GatePlan("usuario/antes-de-escribir", sql => sql.Contains("UPDATE [AspNetUsers]", StringComparison.Ordinal));
        var primera = BajaDeUsuarioAsync(id, "Primera", plan);
        await LlegarAsync(plan, primera);
        var segunda = BajaDeUsuarioAsync(id, "Segunda");
        await Task.WhenAny(segunda, Task.Delay(Observacion));
        plan.Release.TrySetResult();

        var (r1, r2) = (await primera, await segunda);
        _out.WriteLine($"primera: {r1}\nsegunda: {r2}");
        Assert.Contains("Success=", r1);
        Assert.Contains("Warning=", r2);
        using var check = _fx.Services.CreateScope();
        var despues = await check.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>().FindByIdAsync(id);
        Assert.False(despues!.Activo);
        Assert.Equal("Primera", despues.MotivoDesactivacion);
    }
}
