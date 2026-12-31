using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Decisión del propietario (2026-11-22): condición inicial de una instalación operativa = cupo $0 en TODOS los
/// puntajes. Contrato verificado con los servicios REALES (cupo + aptitud + validación de venta), sin stubs:
/// con todos los cupos en $0 ningún cliente, de cualquier puntaje, puede validar una venta a crédito personal,
/// exista o no un plan de cuotas activo y esté o no activada la «validación de límite» de la configuración.
/// La decisión posterior R-D1 (2026-12-15) no cambia este contrato: con la casilla apagada solo opera sin límite el puntaje
/// cuyo cupo está desactivado en la configuración («sin límite configurado»); un cupo explícito de $0 sigue cerrando.
/// La contraprueba (cupo &gt; 0 ⇒ viable) evita que la prueba pase por un motivo ajeno al cupo.
/// No cubre la excepción explícita de un usuario con <c>ventas.authorize</c> ni el límite manual por cliente:
/// son autorizaciones deliberadas, documentadas en docs/cierre-credito-cupos-cero-20261122.md.
/// </summary>
public class CreditoCuposEnCeroNoFinancianTests
{
    private static (AppDbContext ctx, SqliteConnection conn) CreateContext()
    {
        var conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();
        var ctx = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options);
        ctx.Database.EnsureCreated();
        return (ctx, conn);
    }

    private static Cliente ClienteConPuntaje(int id, int puntaje) => new()
    {
        Id = id,
        Nombre = "Test",
        Apellido = "Cliente",
        TipoDocumento = "DNI",
        NumeroDocumento = $"1000000{id}",
        NivelRiesgo = NivelRiesgoCredito.AprobadoTotal,
        IsDeleted = false,
        RowVersion = new byte[8],
        CuilCuit = "20123456786",
        SituacionCrediticiaBcra = 1,
        SituacionCrediticiaConsultaOk = true,
        SituacionCrediticiaUltimaConsultaUtc = DateTime.UtcNow.AddDays(-1),
        PuntajeCliente = puntaje
    };

    private static ConfiguracionCredito Config(bool validarLimite) => new()
    {
        ReferenciasVerificadasMinimas = 0,
        ValidarDocumentacion = false,
        ValidarLimiteCredito = validarLimite,
        ValidarMora = false
    };

    private static ValidacionVentaService BuildService(AppDbContext ctx)
    {
        var creditoDisponible = new CreditoDisponibleService(ctx, NullLogger<CreditoDisponibleService>.Instance);
        var garanteService = new GaranteService(ctx, NullLogger<GaranteService>.Instance);
        var aptitud = new ClienteAptitudService(
            ctx, NullLogger<ClienteAptitudService>.Instance, creditoDisponible, garanteService);
        return new ValidacionVentaService(
            ctx, aptitud, new FakeSituacionCrediticiaBcraService(), NullLogger<ValidacionVentaService>.Instance);
    }

    private static async Task PonerTodosLosCuposEnCeroAsync(AppDbContext ctx)
    {
        foreach (var preset in await ctx.PuntajesCreditoLimite.ToListAsync())
            preset.LimiteMonto = 0m;
        await ctx.SaveChangesAsync();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TodosLosCuposEnCero_NingunPuntajeObtieneCupoNiValidaVentaACredito(bool validarLimite)
    {
        var (ctx, conn) = CreateContext();
        await using (ctx) using (conn)
        {
            await PonerTodosLosCuposEnCeroAsync(ctx);
            ctx.Set<ConfiguracionCredito>().Add(Config(validarLimite));
            // Un plan de cuotas activo NO habilita financiación por sí solo.
            ctx.ConfiguracionCreditoPersonalCuotas.Add(new ConfiguracionCreditoPersonalCuota
            {
                CantidadCuotas = 6, TasaMensual = 0m, Activo = true, Orden = 1
            });
            for (var puntaje = 0; puntaje <= 10; puntaje++)
                ctx.Clientes.Add(ClienteConPuntaje(puntaje + 1, puntaje));
            await ctx.SaveChangesAsync();

            var cupo = new CreditoDisponibleService(ctx, NullLogger<CreditoDisponibleService>.Instance);
            var service = BuildService(ctx);

            for (var puntaje = 0; puntaje <= 10; puntaje++)
            {
                var clienteId = puntaje + 1;

                // La semilla solo trae cupo para los puntajes 0-5. Sin cupo configurado (6-10) el cálculo lanza
                // CreditoDisponibleException y los consumidores lo toman como $0 (falla cerrado).
                if (puntaje <= 5)
                {
                    var disponible = await cupo.CalcularDisponibleAsync(clienteId);
                    Assert.Equal(0m, disponible.Limite);
                    Assert.Equal(0m, disponible.Disponible);
                }
                else
                {
                    await Assert.ThrowsAsync<TheBuryProject.Services.Exceptions.CreditoDisponibleException>(
                        () => cupo.CalcularDisponibleAsync(clienteId));
                }

                var result = await service.ValidarVentaCreditoPersonalAsync(clienteId, montoVenta: 1m);

                Assert.True(result.NoViable, $"puntaje {puntaje}: debe ser NoViable con cupo $0");
                Assert.False(result.PuedeProceeder, $"puntaje {puntaje}: no debe poder proceder");
            }
        }
    }

    // R-D1 (2026-12-15): con la validación del límite desactivada, un puntaje sin límite configurado (su cupo está
    // desactivado en la configuración) ya no impide la venta. Con la casilla activada sigue cerrado.
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task CupoDelPuntajeDesactivado_SoloConLaValidacionDesactivadaSeVendeSinLimite_R_D1(bool validarLimite, bool viable)
    {
        var (ctx, conn) = CreateContext();
        await using (ctx) using (conn)
        {
            await PonerTodosLosCuposEnCeroAsync(ctx);
            (await ctx.PuntajesCreditoLimite.FirstAsync(p => p.Puntaje == 2)).Activo = false;
            ctx.Set<ConfiguracionCredito>().Add(Config(validarLimite));
            ctx.Clientes.Add(ClienteConPuntaje(1, puntaje: 2));
            await ctx.SaveChangesAsync();

            var result = await BuildService(ctx).ValidarVentaCreditoPersonalAsync(1, montoVenta: 500m);

            Assert.Equal(!viable, result.NoViable);
            if (viable)
                Assert.DoesNotContain(result.RequisitosPendientes, r => r.Tipo == TipoRequisitoPendiente.SinLimiteCredito);
        }
    }

    [Fact]
    public async Task ValidacionDeLimiteDesactivada_UnLimiteConfiguradoSeSigueControlando_R_D1()
    {
        var (ctx, conn) = CreateContext();
        await using (ctx) using (conn)
        {
            await PonerTodosLosCuposEnCeroAsync(ctx);
            (await ctx.PuntajesCreditoLimite.FirstAsync(p => p.Puntaje == 4)).LimiteMonto = 100m;
            ctx.Set<ConfiguracionCredito>().Add(Config(validarLimite: false));
            ctx.Clientes.Add(ClienteConPuntaje(1, puntaje: 4));
            await ctx.SaveChangesAsync();

            var result = await BuildService(ctx).ValidarVentaCreditoPersonalAsync(1, montoVenta: 500m);

            Assert.True(result.NoViable);
            Assert.Contains(result.RequisitosPendientes, r => r.Descripcion.StartsWith("Excede el crédito disponible por puntaje", StringComparison.Ordinal));
        }
    }

    // Revisión de Codex sobre R-D1: si falta el cupo activo (el del puntaje o el preset asignado), el límite no se puede
    // calcular. Un cliente con un límite propio (override, incluso de $0, límite manual o monto máximo) no queda «sin límite
    // configurado» aunque el cupo de su puntaje esté desactivado: se rechaza como antes de R-D1, en la validación de la venta
    // y en la de su confirmación. Lo mismo un puntaje que no tiene fila de cupo (falla cerrado, decisión 2026-11-22).
    [Theory]
    [InlineData("override con el preset asignado inactivo")]
    [InlineData("override de $0")]
    [InlineData("límite manual")]
    [InlineData("monto máximo")]
    [InlineData("puntaje sin fila de cupo")]
    public async Task ValidacionDeLimiteDesactivada_LimitePropioConElPresetFaltante_NoSeVendeSinLimite_R_D1(string caso)
    {
        var (ctx, conn) = CreateContext();
        await using (ctx) using (conn)
        {
            ctx.Set<ConfiguracionCredito>().Add(Config(validarLimite: false));
            // El cupo del puntaje 2 está desactivado: sin un límite propio, el cliente operaría sin límite (R-D1).
            (await ctx.PuntajesCreditoLimite.FirstAsync(p => p.Puntaje == 2)).Activo = false;
            var cliente = ClienteConPuntaje(1, puntaje: 2);
            switch (caso)
            {
                case "override con el preset asignado inactivo":
                    var inactivo = await ctx.PuntajesCreditoLimite.FirstAsync(p => p.Puntaje == 4);
                    inactivo.LimiteMonto = 50_000m;
                    inactivo.Activo = false;
                    ctx.ClientesCreditoConfiguraciones.Add(new ClienteCreditoConfiguracion
                    {
                        ClienteId = 1, CreditoPresetId = inactivo.Id, LimiteOverride = 300m
                    });
                    break;
                case "override de $0":
                    ctx.ClientesCreditoConfiguraciones.Add(new ClienteCreditoConfiguracion { ClienteId = 1, LimiteOverride = 0m });
                    break;
                case "límite manual":
                    cliente.LimiteCredito = 300m;
                    break;
                case "monto máximo":
                    cliente.MontoMaximoPersonalizado = 300m;
                    break;
                default:
                    cliente.PuntajeCliente = 8; // la base solo admite cupos para los puntajes 0 a 5
                    break;
            }
            ctx.Clientes.Add(cliente);
            ctx.Ventas.Add(new Venta
            {
                Id = 1, Numero = "V-RD1-1", ClienteId = 1, Estado = EstadoVenta.Presupuesto,
                TipoPago = TipoPago.CreditoPersonal, FechaVenta = RelojComercial.Sistema.InicioDiaComercial,
                Subtotal = 500m, Total = 500m
            });
            await ctx.SaveChangesAsync();
            var service = BuildService(ctx);

            var venta = await service.ValidarVentaCreditoPersonalAsync(1, montoVenta: 500m);
            var confirmacion = await service.ValidarConfirmacionVentaAsync(1);

            Assert.True(venta.NoViable, $"{caso}: la venta no debe quedar sin límite");
            Assert.True(confirmacion.NoViable, $"{caso}: la confirmación no debe quedar sin límite");
        }
    }

    [Fact]
    public async Task Contraprueba_ConCupoPositivoLaMismaVentaEsViable()
    {
        var (ctx, conn) = CreateContext();
        await using (ctx) using (conn)
        {
            await PonerTodosLosCuposEnCeroAsync(ctx);
            (await ctx.PuntajesCreditoLimite.FirstAsync(p => p.Puntaje == 4)).LimiteMonto = 100_000m;
            ctx.Set<ConfiguracionCredito>().Add(Config(validarLimite: false));
            ctx.Clientes.Add(ClienteConPuntaje(1, puntaje: 4));
            await ctx.SaveChangesAsync();

            var result = await BuildService(ctx).ValidarVentaCreditoPersonalAsync(1, montoVenta: 500m);

            Assert.False(result.NoViable);
            Assert.True(result.PuedeProceeder);
        }
    }

    [Fact]
    public async Task SemillaActual_Puntaje0TraeCupoYPorEsoLaInstalacionDebeVerificarloEnCero()
    {
        // Documenta el hecho que motiva el control previo a operar (scripts/sql/p07-verificar-credito-cerrado.sql):
        // la semilla de las migraciones deja el puntaje 0 con $200.000 y el resto en $0. El arranque de una base NUEVA lo lleva
        // a $0 (DbInitializer.PonerCuposInicialesEnCeroAsync, CuposInicialesBaseNuevaTests); una base existente lo conserva.
        var (ctx, conn) = CreateContext();
        await using (ctx) using (conn)
        {
            var presets = await ctx.PuntajesCreditoLimite.ToDictionaryAsync(p => p.Puntaje, p => p.LimiteMonto);
            Assert.Equal(200_000m, presets[0]);
            Assert.All(presets.Where(p => p.Key >= 1), p => Assert.Equal(0m, p.Value));
        }
    }
}
