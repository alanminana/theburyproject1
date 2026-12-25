using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// DEF-007: «Venció sin actividad» se reconoce por el evento de auditoría del vencimiento (Ventas/VencimientoSinActividad,
/// entidad Venta:{id}, casos que cancelan la venta), no por el texto del motivo. El formato del evento lo fijan las pruebas de
/// VentaServiceCancelarCreditoLiberaCupoTests (entidad y «Caso=…»).
/// </summary>
public sealed class VencimientoSinActividadConsultaTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly AppDbContext _context;

    public VencimientoSinActividadConsultaTests()
    {
        _connection = new SqliteConnection($"DataSource={Guid.NewGuid():N};Mode=Memory;Cache=Shared");
        _connection.Open();
        _context = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options);
        _context.Database.EnsureCreated();
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    private void Evento(int ventaId, CasoVencimientoCredito caso, string modulo = "Ventas", string accion = "VencimientoSinActividad") =>
        _context.SeguridadEventosAuditoria.Add(new SeguridadEventoAuditoria
        {
            UsuarioNombre = "Sistema",
            Modulo = modulo,
            Accion = accion,
            Entidad = $"Venta:{ventaId}",
            // Mismo formato que VentaService.AuditarVencimiento.
            Detalle = $"Caso={caso}; Credito=9; Venta={ventaId} (V-{ventaId}); Plazo=7 días; DiasSinActividad=8; CupoLiberado=100.00"
        });

    private static VentaViewModel Cancelada(int id, string? motivo = null) => new()
    {
        Id = id,
        Estado = EstadoVenta.Cancelada,
        MotivoCancelacion = motivo ?? VencimientoSinActividadTexto.MotivoVenta(7)
    };

    [Theory]
    [InlineData(CasoVencimientoCredito.BorradorSinPlan)]
    [InlineData(CasoVencimientoCredito.PlanSinContrato)]
    public async Task ConElEventoDelVencimiento_LaEtiquetaComoVencida(CasoVencimientoCredito caso)
    {
        Evento(10, caso);
        await _context.SaveChangesAsync();
        var venta = Cancelada(10);

        await VencimientoSinActividadConsulta.MarcarAsync(_context, [venta]);

        Assert.True(venta.VencidaSinActividad);
        Assert.Equal("Venció sin actividad (7 días)", VentaEstadoUi.Texto(venta));
    }

    [Fact]
    public async Task UnMotivoManualConElMismoTexto_SinEvento_NoEsVencida()
    {
        var manual = Cancelada(11);

        await VencimientoSinActividadConsulta.MarcarAsync(_context, [manual]);

        Assert.False(manual.VencidaSinActividad);
        Assert.Equal("Cancelada", VentaEstadoUi.Texto(manual));
    }

    [Theory]
    [InlineData(CasoVencimientoCredito.VentaCancelada)]
    [InlineData(CasoVencimientoCredito.VentaConOtroMedio)]
    public async Task UnEventoQueSoloLiberoElCreditoDeLaVenta_NoLaEtiqueta(CasoVencimientoCredito caso)
    {
        // La venta ya estaba cancelada a mano (o cambió de medio): el vencimiento liberó el crédito, no canceló la venta.
        Evento(12, caso);
        await _context.SaveChangesAsync();
        var venta = Cancelada(12, "Se arrepintió");

        await VencimientoSinActividadConsulta.MarcarAsync(_context, [venta]);

        Assert.False(venta.VencidaSinActividad);
    }

    [Fact]
    public async Task OtroModuloOAccion_OtraVenta_NoCuentan()
    {
        Evento(13, CasoVencimientoCredito.BorradorSinPlan, modulo: "Creditos");
        Evento(13, CasoVencimientoCredito.BorradorSinPlan, accion: "VencimientoSinActividadCorrida");
        Evento(130, CasoVencimientoCredito.BorradorSinPlan);
        await _context.SaveChangesAsync();
        var venta = Cancelada(13);

        await VencimientoSinActividadConsulta.MarcarAsync(_context, [venta]);

        Assert.False(venta.VencidaSinActividad);
    }

    [Fact]
    public async Task SinVentasCanceladas_NoConsultaLaBase()
    {
        var vigente = new VentaViewModel { Id = 14, Estado = EstadoVenta.Presupuesto };

        // Contexto nulo: si consultara, fallaría.
        await VencimientoSinActividadConsulta.MarcarAsync(null!, [vigente]);

        Assert.False(vigente.VencidaSinActividad);
    }

    [Fact]
    public async Task MasVentasQueUnLote_MarcaTambienLasDelSegundoLote()
    {
        var ventas = Enumerable.Range(1_000, 501).Select(id => Cancelada(id)).ToList();
        Evento(1_500, CasoVencimientoCredito.BorradorSinPlan);
        await _context.SaveChangesAsync();

        await VencimientoSinActividadConsulta.MarcarAsync(_context, ventas);

        Assert.Equal(new[] { 1_500 }, ventas.Where(v => v.VencidaSinActividad).Select(v => v.Id));
    }
}
