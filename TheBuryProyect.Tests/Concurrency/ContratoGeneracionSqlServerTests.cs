using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using Xunit;
using Xunit.Abstractions;

namespace TheBuryProject.Tests.Concurrency;

public sealed class ContratoGeneracionSqlHostFixture : ConcSqlHostFixture
{
    protected override string SufijoCatalogo => "_contrato_gen";
}

/// <summary>
/// Revisión de Codex (etapa 2 de dolarización): generar el contrato leía la venta, el crédito y las cuotas sin bloquear nada, antes de abrir su
/// transacción. Una reconfiguración simultánea (que bloquea el crédito y después la venta) podía guardar el plan nuevo sin encontrar todavía el
/// contrato que invalidar, y el contrato quedaba emitido con el plan anterior. Ahora la generación toma los mismos locks, en el mismo orden
/// (Crédito -> Venta), antes de leer: si la reconfiguración llega primero, se generan sus condiciones; si llega después, encuentra el contrato y
/// lo invalida. Esta prueba fija la parte observable: con el crédito bloqueado por otra sesión, la generación espera antes de leer.
/// Mismo gate que el resto de las pruebas SQL: QA_RELEASE_TURNO=1 + QA_FIN_CONC_SQL con catálogo «qa_fin_conc*».
/// </summary>
public class ContratoGeneracionSqlServerTests(ContratoGeneracionSqlHostFixture fx, ITestOutputHelper salida)
    : IClassFixture<ContratoGeneracionSqlHostFixture>
{
    private static readonly TimeSpan EsperaObservacion = TimeSpan.FromSeconds(6);

    [SqlServerConcFact(DisplayName = "Etapa 2 [CTR-GEN-01] Generar el contrato espera el lock del crédito que tiene una reconfiguración en curso")]
    public async Task Generar_ConElCreditoBloqueadoPorUnaReconfiguracion_EsperaAntesDeLeerLasCondiciones()
    {
        var (ventaId, creditoId) = await SembrarAsync();

        // La «reconfiguración»: otra sesión con el lock de actualización del crédito, el mismo que toma ConfigurarCreditoAsync.
        await using var conexion = new SqlConnection(fx.ConnectionString);
        await conexion.OpenAsync();
        await using var reconfiguracion = (SqlTransaction)await conexion.BeginTransactionAsync();
        await using (var bloqueo = new SqlCommand(
                         "SELECT [Id] FROM [Creditos] WITH (UPDLOCK, HOLDLOCK, ROWLOCK) WHERE [Id] = @id", conexion, reconfiguracion))
        {
            bloqueo.Parameters.AddWithValue("@id", creditoId);
            await bloqueo.ExecuteScalarAsync();
        }

        var generar = Task.Run(async () =>
        {
            using var scope = fx.Services.CreateScope();
            try
            {
                await scope.ServiceProvider.GetRequiredService<IContratoVentaCreditoService>().GenerarAsync(ventaId, "qa");
                return "OK";
            }
            catch (Exception ex)
            {
                // Los datos sembrados no alcanzan para un contrato completo: lo que importa es CUÁNDO lee, no si lo emite.
                return ex.GetType().Name;
            }
        });

        var termino = await Task.WhenAny(generar, Task.Delay(EsperaObservacion)) == generar;
        await reconfiguracion.RollbackAsync();
        var resultado = await generar.WaitAsync(TimeSpan.FromSeconds(60));
        salida.WriteLine($"generar: {resultado} (terminó con el crédito bloqueado: {termino})");

        Assert.False(termino, "Generar no esperó el lock del crédito: leyó las condiciones mientras otra sesión las estaba reconfigurando.");
        Assert.DoesNotContain("SqlException", resultado);   // sin deadlock ni timeout: esperó y siguió
    }

    private async Task<(int VentaId, int CreditoId)> SembrarAsync()
    {
        using var scope = fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var sufijo = Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();

        var cliente = new Cliente
        {
            TipoDocumento = "DNI", NumeroDocumento = sufijo, Nombre = "Ctr", Apellido = "QA" + sufijo,
            Telefono = "0000000000", Domicilio = "QA 123"
        };
        ctx.Clientes.Add(cliente);
        await ctx.SaveChangesAsync();

        var credito = new Credito
        {
            ClienteId = cliente.Id, Numero = "CRG" + sufijo, Estado = EstadoCredito.Configurado,
            TasaInteres = 3m, MontoSolicitado = 8_000m, MontoAprobado = 8_000m, SaldoPendiente = 8_000m,
            CantidadCuotas = 12, FechaPrimeraCuota = DateTime.UtcNow.AddMonths(1)
        };
        ctx.Creditos.Add(credito);
        await ctx.SaveChangesAsync();

        var venta = new Venta
        {
            ClienteId = cliente.Id, CreditoId = credito.Id, Numero = "VCG" + sufijo, Estado = EstadoVenta.Presupuesto,
            TipoPago = TipoPago.CreditoPersonal, Total = 10_000m, Subtotal = 10_000m, FechaVenta = DateTime.UtcNow,
            FechaConfiguracionCredito = DateTime.UtcNow
        };
        ctx.Ventas.Add(venta);
        await ctx.SaveChangesAsync();
        return (venta.Id, credito.Id);
    }
}
