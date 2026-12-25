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
/// DEF-22 contra SQL Server real, con el solapamiento forzado por compuerta: dos bajas simultáneas del mismo usuario
/// (ConcurrencyStamp de Identity). Los casos de DEF-18 (baja de crédito contra pago de cuota) se retiraron con la baja de créditos
/// (DEF-006): ya no hay baja de crédito que pueda competir con un cobro.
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

    private static async Task LlegarAsync(GatePlan plan, Task<string> operacion)
    {
        Assert.True(await Task.WhenAny(plan.Reached.Task, operacion) == plan.Reached.Task,
            "No llegó a la compuerta: " + (operacion.IsCompleted ? operacion.Result : "?"));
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
        Assert.Contains("Error=", r2);
        using var check = _fx.Services.CreateScope();
        var despues = await check.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>().FindByIdAsync(id);
        Assert.False(despues!.Activo);
        Assert.Equal("Primera", despues.MotivoDesactivacion);
    }
}
