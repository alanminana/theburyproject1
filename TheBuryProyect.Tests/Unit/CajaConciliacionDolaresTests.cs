using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Controllers;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// Fase 4.3: la conciliación de caja vincula cada cobro de cuota con su crédito y su cliente. Los cobros de créditos en dólares (asentados en pesos)
/// tienen que seguir apareciendo vinculados: el filtro SoloPesosFijos no puede dejarlos como «cobros sin crédito».
/// </summary>
public sealed class CajaConciliacionDolaresTests : IDisposable
{
    private readonly SqliteConnection _conn = new("DataSource=:memory:");
    private readonly AppDbContext _ctx;

    public CajaConciliacionDolaresTests()
    {
        _conn.Open();
        _ctx = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conn).Options);
        _ctx.Database.EnsureCreated();
        _ctx.Database.ExecuteSqlRaw("PRAGMA foreign_keys = OFF");
        _ctx.Database.ExecuteSqlRaw("PRAGMA ignore_check_constraints = ON");
    }

    public void Dispose()
    {
        _ctx.Dispose();
        _conn.Dispose();
    }

    private CajaController Controlador() => new(
        null!, null!, null!, NullLogger<CajaController>.Instance, null!, _ctx, null!);

    private async Task<(MovimientoCaja Movimiento, Credito Credito)> SembrarCobroAsync(ModalidadCredito modalidad)
    {
        var cliente = new Cliente { Nombre = "Ana", Apellido = "Cobro" + modalidad, NumeroDocumento = Guid.NewGuid().ToString("N")[..8] };
        _ctx.Clientes.Add(cliente);
        await _ctx.SaveChangesAsync();
        _ctx.CreditosEnDolaresAutorizados = true; // solo para sembrar el escenario
        var credito = new Credito { ClienteId = cliente.Id, Numero = "C-" + Guid.NewGuid().ToString("N")[..6], Estado = EstadoCredito.Generado, Modalidad = modalidad };
        if (modalidad == ModalidadCredito.Dolares)
        {
            credito.MontoFinanciadoUsd = 100m;
            credito.TipoCambioOrigen = 1_000m;
        }
        _ctx.Creditos.Add(credito);
        await _ctx.SaveChangesAsync();
        var cuota = new Cuota { CreditoId = credito.Id, NumeroCuota = 1, FechaVencimiento = DateTime.UtcNow.Date, MontoTotal = 100m };
        if (modalidad == ModalidadCredito.Dolares)
        {
            cuota.MontoCapitalUsd = 100m;
            cuota.MontoInteresUsd = 0m;
            cuota.MontoTotalUsd = 100m;
            cuota.MontoPagadoUsd = 50m;
        }
        _ctx.Cuotas.Add(cuota);
        await _ctx.SaveChangesAsync();
        var movimiento = new MovimientoCaja
        {
            AperturaCajaId = 1, Tipo = TipoMovimientoCaja.Ingreso, Concepto = ConceptoMovimientoCaja.CobroCuota, Monto = 80_000m,
            ReferenciaId = cuota.Id, Usuario = "x", FechaMovimiento = DateTime.UtcNow
        };
        _ctx.MovimientosCaja.Add(movimiento);
        await _ctx.SaveChangesAsync();
        _ctx.ChangeTracker.Clear();
        return (movimiento, credito);
    }

    [Fact]
    public async Task ElCobroDeUnCreditoEnDolares_QuedaVinculadoASuCreditoYSuCliente()
    {
        var (movimiento, credito) = await SembrarCobroAsync(ModalidadCredito.Dolares);
        var controlador = Controlador();

        var creditos = await controlador.ObtenerMapaCuotaCreditoAsync(new[] { movimiento });
        var clientes = await controlador.ObtenerMapaCuotaClienteAsync(new[] { movimiento });

        Assert.Equal(credito.Id, Assert.Single(creditos).Value);
        Assert.Contains("Cobro", Assert.Single(clientes).Value);
    }

    [Fact]
    public async Task ElCobroDeUnCreditoEnPesos_SigueVinculadoComoSiempre()
    {
        var (movimiento, credito) = await SembrarCobroAsync(ModalidadCredito.PesosFijos);

        var creditos = await Controlador().ObtenerMapaCuotaCreditoAsync(new[] { movimiento });

        Assert.Equal(credito.Id, Assert.Single(creditos).Value);
    }
}
