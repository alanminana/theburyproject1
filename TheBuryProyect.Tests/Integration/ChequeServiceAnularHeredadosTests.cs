using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// B-6 (P-44): la acción única y auditada que anula los cheques emitidos heredados vigentes de un proveedor. Anula solo los de ese
/// proveedor y solo los vigentes (ni cobrados, ni rechazados, ni anulados), deja un evento por cheque y el motivo en sus
/// observaciones, no toca los que respaldan un pago o un anticipo vigente y exige el motivo. La baja del proveedor procede después.
/// </summary>
public class ChequeServiceAnularHeredadosTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly AppDbContext _context;
    private readonly AuditoriaGrabada _auditoria = new();
    private readonly ChequeService _service;

    public ChequeServiceAnularHeredadosTests()
    {
        _connection = new SqliteConnection($"DataSource={Guid.NewGuid():N};Mode=Memory;Cache=Shared");
        _connection.Open();
        _context = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options);
        _context.Database.EnsureCreated();
        _service = new ChequeService(_context, NullLogger<ChequeService>.Instance, _auditoria);
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    private async Task<Proveedor> ProveedorAsync()
    {
        var cuit = Guid.NewGuid().ToString("N")[..11];
        var proveedor = new Proveedor { Cuit = cuit, RazonSocial = "Prov-" + cuit, Activo = true };
        _context.Proveedores.Add(proveedor);
        await _context.SaveChangesAsync();
        return proveedor;
    }

    private async Task<Cheque> ChequeAsync(int proveedorId, string numero, EstadoCheque estado = EstadoCheque.Emitido, string? observaciones = null)
    {
        var cheque = new Cheque
        {
            Numero = numero, Banco = "Banco Test", Monto = 1000m, Estado = estado, ProveedorId = proveedorId, Observaciones = observaciones,
            FechaEmision = RelojComercial.Sistema.InicioDiaComercial
        };
        _context.Cheques.Add(cheque);
        await _context.SaveChangesAsync();
        return cheque;
    }

    private async Task<EstadoCheque> EstadoAsync(int id) =>
        await _context.Cheques.AsNoTracking().Where(c => c.Id == id).Select(c => c.Estado).SingleAsync();

    [Fact]
    public async Task AnulaSoloLosVigentesDeEseProveedorYDejaUnEventoPorCheque()
    {
        var proveedor = await ProveedorAsync();
        var otro = await ProveedorAsync();
        var emitido = await ChequeAsync(proveedor.Id, "H-1", observaciones: "del sistema anterior");
        var entregado = await ChequeAsync(proveedor.Id, "H-2", EstadoCheque.Entregado);
        var cobrado = await ChequeAsync(proveedor.Id, "H-3", EstadoCheque.Cobrado);
        var rechazado = await ChequeAsync(proveedor.Id, "H-4", EstadoCheque.Rechazado);
        var deOtro = await ChequeAsync(otro.Id, "H-5");

        var resultado = await _service.AnularHeredadosVigentesAsync(proveedor.Id, "  cheques del sistema viejo, nunca se entregaron ", "admin");

        Assert.Equal(new[] { "H-1", "H-2" }, resultado.Anulados);
        Assert.Empty(resultado.EnUso);
        _context.ChangeTracker.Clear();
        Assert.Equal(EstadoCheque.Anulado, await EstadoAsync(emitido.Id));
        Assert.Equal(EstadoCheque.Anulado, await EstadoAsync(entregado.Id));
        Assert.Equal(EstadoCheque.Cobrado, await EstadoAsync(cobrado.Id));
        Assert.Equal(EstadoCheque.Rechazado, await EstadoAsync(rechazado.Id));
        Assert.Equal(EstadoCheque.Emitido, await EstadoAsync(deOtro.Id));

        var observaciones = await _context.Cheques.AsNoTracking().Where(c => c.Id == emitido.Id).Select(c => c.Observaciones).SingleAsync();
        Assert.Equal("del sistema anterior | Anulado por admin: cheques del sistema viejo, nunca se entregaron", observaciones);

        Assert.Equal(2, _auditoria.Eventos.Count);
        Assert.All(_auditoria.Eventos, e => Assert.Equal(("Cheques", "AnularChequeHeredado"), (e.Modulo, e.Accion)));
        Assert.Equal($"Cheque:{emitido.Id}", _auditoria.Eventos[0].Entidad);
        Assert.Contains("EstadoPrevio=Emitido", _auditoria.Eventos[0].Detalle);
        Assert.Contains("Motivo=cheques del sistema viejo, nunca se entregaron", _auditoria.Eventos[0].Detalle);
        Assert.Contains("EstadoPrevio=Entregado", _auditoria.Eventos[1].Detalle);
    }

    [Fact]
    public async Task NoTocaElChequeQueRespaldaUnPagoOUnAnticipoVigente()
    {
        var proveedor = await ProveedorAsync();
        var origen = new OrigenFondos { Codigo = "BCO", Nombre = "Banco", Tipo = TipoOrigenFondos.CuentaBancaria };
        _context.OrigenesFondos.Add(origen);
        await _context.SaveChangesAsync();
        var enPago = await ChequeAsync(proveedor.Id, "P-1");
        var enAnticipo = await ChequeAsync(proveedor.Id, "A-1");
        var enPagoAnulado = await ChequeAsync(proveedor.Id, "P-2");
        var suelto = await ChequeAsync(proveedor.Id, "S-1");
        _context.PagosProveedor.AddRange(
            new PagoProveedor { ProveedorId = proveedor.Id, Fecha = DateTime.UtcNow.Date, Medio = MedioPagoProveedor.Cheque, Monto = 1000m, ChequeId = enPago.Id, OrigenFondosId = origen.Id },
            new PagoProveedor { ProveedorId = proveedor.Id, Fecha = DateTime.UtcNow.Date, Medio = MedioPagoProveedor.Cheque, Monto = 1000m, ChequeId = enPagoAnulado.Id, OrigenFondosId = origen.Id, Anulado = true });
        _context.AnticiposProveedor.Add(new AnticipoProveedor
        {
            ProveedorId = proveedor.Id, Fecha = DateTime.UtcNow.Date, Medio = MedioPagoProveedor.Cheque, Monto = 1000m, ChequeId = enAnticipo.Id, OrigenFondosId = origen.Id
        });
        await _context.SaveChangesAsync();

        var resultado = await _service.AnularHeredadosVigentesAsync(proveedor.Id, "limpieza", "admin");

        Assert.Equal(new[] { "P-2", "S-1" }, resultado.Anulados);
        Assert.Equal(new[] { "P-1", "A-1" }, resultado.EnUso);
        _context.ChangeTracker.Clear();
        Assert.Equal(EstadoCheque.Emitido, await EstadoAsync(enPago.Id));
        Assert.Equal(EstadoCheque.Emitido, await EstadoAsync(enAnticipo.Id));
        Assert.Equal(EstadoCheque.Anulado, await EstadoAsync(suelto.Id));
        Assert.Equal(2, _auditoria.Eventos.Count);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public async Task SinMotivo_SeRechazaYNoAnulaNada(string? motivo)
    {
        var proveedor = await ProveedorAsync();
        var cheque = await ChequeAsync(proveedor.Id, "M-1");

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.AnularHeredadosVigentesAsync(proveedor.Id, motivo, "admin"));

        Assert.Equal("Escribí el motivo por el que anulás los cheques.", error.Message);
        _context.ChangeTracker.Clear();
        Assert.Equal(EstadoCheque.Emitido, await EstadoAsync(cheque.Id));
        Assert.Empty(_auditoria.Eventos);
    }

    [Fact]
    public async Task MotivoDemasiadoLargo_SinAuditoriaOProveedorInexistente_SeRechaza()
    {
        var proveedor = await ProveedorAsync();
        await ChequeAsync(proveedor.Id, "L-1");

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.AnularHeredadosVigentesAsync(proveedor.Id, new string('x', ChequeService.MotivoAnulacionMaximo + 1), "admin"));
        var sinAuditoria = new ChequeService(_context, NullLogger<ChequeService>.Instance);
        await Assert.ThrowsAsync<InvalidOperationException>(() => sinAuditoria.AnularHeredadosVigentesAsync(proveedor.Id, "limpieza", "admin"));
        var inexistente = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.AnularHeredadosVigentesAsync(99_999, "limpieza", "admin"));
        Assert.Equal("El proveedor no existe.", inexistente.Message);
        Assert.Empty(_auditoria.Eventos);
    }

    [Fact]
    public async Task SinChequesVigentes_NoHaceNada()
    {
        var proveedor = await ProveedorAsync();
        await ChequeAsync(proveedor.Id, "C-1", EstadoCheque.Cobrado);

        var resultado = await _service.AnularHeredadosVigentesAsync(proveedor.Id, "limpieza", "admin");

        Assert.Empty(resultado.Anulados);
        Assert.Empty(resultado.EnUso);
        Assert.Empty(_auditoria.Eventos);
    }

    private sealed class AuditoriaGrabada : ISeguridadAuditoriaService
    {
        public List<(string Modulo, string Accion, string Entidad, string? Detalle)> Eventos { get; } = new();
        public Task RegistrarEventoAsync(string modulo, string accion, string entidad, string? detalle = null)
        {
            Eventos.Add((modulo, accion, entidad, detalle));
            return Task.CompletedTask;
        }
        public void AgregarEvento(string modulo, string accion, string entidad, string? detalle = null) => Eventos.Add((modulo, accion, entidad, detalle));
        public Task<AuditoriaQueryResult> ConsultarEventosAsync(string? usuario = null, string? modulo = null, string? accion = null,
            DateOnly? desde = null, DateOnly? hasta = null, int skip = 0, int? take = null) => Task.FromResult(new AuditoriaQueryResult());
    }
}
