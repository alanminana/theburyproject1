using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;
using TheBuryProject.Tests.Helpers;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// QA financiera (Agente 3): la baja lógica de un proveedor no puede esconder dinero. Un proveedor con deuda vigente
/// (comprobantes con saldo) o con anticipos con saldo a favor sin aplicar deja de aparecer en cuentas por pagar y ya no
/// admite pagos ni aplicaciones, por lo que su deuda/saldo queda huérfano. Misma lógica que H-24 en clientes.
/// Servicios reales sobre SQLite en memoria.
/// </summary>
public class ProveedorBajaConSaldoCxpTests : IDisposable
{
    private static readonly DateOnly Hoy = new(2026, 11, 14);
    private static long _seq = 30_000_000_000;

    private readonly SqliteConnection _connection;
    private readonly AppDbContext _context;
    private readonly ProveedorService _proveedores;
    private readonly CuentaPorPagarService _cxp;

    public ProveedorBajaConSaldoCxpTests()
    {
        _connection = new SqliteConnection($"DataSource={Guid.NewGuid():N};Mode=Memory;Cache=Shared");
        _connection.Open();
        _context = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options);
        _context.Database.EnsureCreated();
        _proveedores = new ProveedorService(_context, NullLogger<ProveedorService>.Instance);
        _cxp = new CuentaPorPagarService(_context, new RelojComercialFake(Hoy), NullLogger<CuentaPorPagarService>.Instance);
        _context.OrigenesFondos.Add(new OrigenFondos { Codigo = "EFE", Nombre = "Efectivo administrativo", Tipo = TipoOrigenFondos.Efectivo });
        _context.SaveChanges();
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    private async Task<Proveedor> SeedProveedorAsync()
    {
        var p = new Proveedor { Cuit = Interlocked.Increment(ref _seq).ToString(), RazonSocial = "Proveedor QA", Activo = true };
        _context.Proveedores.Add(p);
        await _context.SaveChangesAsync();
        return p;
    }

    private async Task<int> FacturaAsync(int proveedorId, decimal total)
    {
        var neto = Math.Round(total / 1.21m, 2);
        var r = await _cxp.RegistrarComprobanteAsync(new ComprobanteProveedorRequest
        {
            ProveedorId = proveedorId, Tipo = TipoComprobanteProveedor.Factura, NumeroComprobante = "A-0001-0001",
            FechaEmision = new DateTime(2026, 11, 1), FechaVencimiento = new DateTime(2026, 12, 1),
            ImporteNeto = neto, ImporteIva = total - neto, ImporteTotal = total
        }, "tester");
        Assert.True(r.Ok, r.Error);
        return r.Id!.Value;
    }

    private async Task<int> AnticipoAsync(int proveedorId, decimal monto)
    {
        var r = await _cxp.RegistrarAnticipoAsync(new AnticipoProveedorRequest
        {
            ProveedorId = proveedorId, Fecha = new DateTime(2026, 11, 10), Monto = monto, OrigenFondosId = 1,
            Medio = MedioPagoProveedor.Transferencia, Referencia = "TRF-1"
        }, "tester");
        Assert.True(r.Ok, r.Error);
        return r.Id!.Value;
    }

    private async Task<bool> EstaActivoAsync(int proveedorId) =>
        !await _context.Proveedores.IgnoreQueryFilters().AsNoTracking()
            .Where(p => p.Id == proveedorId).Select(p => p.IsDeleted).SingleAsync();

    [Fact]
    public async Task Baja_ConComprobanteConSaldoPendiente_SeRechazaYElProveedorSigueVigente()
    {
        var prov = await SeedProveedorAsync();
        await FacturaAsync(prov.Id, 1210m);

        await Assert.ThrowsAsync<InvalidOperationException>(() => _proveedores.DeleteAsync(prov.Id));

        Assert.True(await EstaActivoAsync(prov.Id));
        var pendientes = await _cxp.ObtenerPendientesAsync(prov.Id);
        Assert.Equal(1210m, pendientes.Sum(c => c.SaldoPendiente));
    }

    [Fact]
    public async Task Baja_ConAnticipoConSaldoSinAplicar_SeRechazaYElProveedorSigueVigente()
    {
        var prov = await SeedProveedorAsync();
        await AnticipoAsync(prov.Id, 500m);

        await Assert.ThrowsAsync<InvalidOperationException>(() => _proveedores.DeleteAsync(prov.Id));

        Assert.True(await EstaActivoAsync(prov.Id));
    }

    [Fact]
    public async Task Baja_ConNotaCreditoConSaldoSinAplicar_SeRechazaYElProveedorSigueVigente()
    {
        var prov = await SeedProveedorAsync();
        var neto = Math.Round(300m / 1.21m, 2);
        var nc = await _cxp.RegistrarComprobanteAsync(new ComprobanteProveedorRequest
        {
            ProveedorId = prov.Id, Tipo = TipoComprobanteProveedor.NotaCredito, NumeroComprobante = "NC-0001-0001",
            FechaEmision = new DateTime(2026, 11, 1), ImporteNeto = neto, ImporteIva = 300m - neto, ImporteTotal = 300m
        }, "tester");
        Assert.True(nc.Ok, nc.Error);

        await Assert.ThrowsAsync<InvalidOperationException>(() => _proveedores.DeleteAsync(prov.Id));

        Assert.True(await EstaActivoAsync(prov.Id));
    }

    [Fact]
    public async Task Baja_ConTodoSaldado_SigueSiendoPosible()
    {
        var prov = await SeedProveedorAsync();
        var facturaId = await FacturaAsync(prov.Id, 1000m);
        var anticipoId = await AnticipoAsync(prov.Id, 1000m);
        var aplicar = await _cxp.AplicarAnticipoAsync(anticipoId,
            new[] { new ImputacionRequest { ComprobanteId = facturaId, Monto = 1000m } }, null, "tester");
        Assert.True(aplicar.Ok, aplicar.Error);

        Assert.True(await _proveedores.DeleteAsync(prov.Id));
        Assert.False(await EstaActivoAsync(prov.Id));
    }

    [Fact]
    public async Task Baja_ConComprobanteAnuladoYAnticipoAnulado_SigueSiendoPosible()
    {
        var prov = await SeedProveedorAsync();
        var facturaId = await FacturaAsync(prov.Id, 1000m);
        var anticipoId = await AnticipoAsync(prov.Id, 200m);
        Assert.True((await _cxp.AnularComprobanteAsync(facturaId, "carga errónea", "tester")).Ok);
        Assert.True((await _cxp.AnularAnticipoAsync(anticipoId, "carga errónea", "tester")).Ok);

        Assert.True(await _proveedores.DeleteAsync(prov.Id));
    }

    // ── S-13: el listado no ofrece «Eliminar» si la baja lo rechazaría. La lectura por lote y la baja usan las mismas condiciones ──

    /// <summary>Lo que tiene el proveedor antes de intentar darlo de baja.</summary>
    public enum Historia
    {
        Nada, OrdenBorrador, OrdenCancelada, OrdenEliminada, ChequeVigente, ChequeCobrado, ChequeAnulado, FacturaConSaldo,
        NotaCreditoSinAplicar, FacturaAnulada, AnticipoSinAplicar, AnticipoAplicadoEntero, AnticipoAnulado, Todo,
        ReclamoPendiente, ReclamoEnEvaluacion, ReclamoResuelto, ReclamoRechazado
    }

    // Los textos de siempre de la baja: los comparan tal cual las pruebas de concurrencia (BajaProveedorYOrdenMlSqlServerTests).
    private static readonly Dictionary<MotivoNoEliminarProveedor, string> RechazoDeSiempre = new()
    {
        [MotivoNoEliminarProveedor.OrdenesDeCompra] = "No se puede eliminar el proveedor porque tiene órdenes de compra asociadas",
        [MotivoNoEliminarProveedor.ChequesVigentes] = "No se puede eliminar el proveedor porque tiene cheques vigentes asociados",
        [MotivoNoEliminarProveedor.SaldoEnComprobantes] =
            "No se puede eliminar el proveedor porque tiene comprobantes con saldo pendiente o notas de crédito sin aplicar. Cancelá o aplicá esos saldos primero.",
        [MotivoNoEliminarProveedor.AnticiposSinAplicar] =
            "No se puede eliminar el proveedor porque tiene anticipos con saldo a favor sin aplicar. Aplicalos o anulalos primero.",
        [MotivoNoEliminarProveedor.ReclamosSinResolver] =
            "No se puede eliminar el proveedor porque tiene reclamos al proveedor sin resolver. Cerralos desde la devolución que los originó.",
    };

    private async Task<int> ProveedorConAsync(Historia historia)
    {
        var prov = await SeedProveedorAsync();
        var hoy = Hoy.ToDateTime(TimeOnly.MinValue);

        async Task OrdenAsync(EstadoOrdenCompra estado, bool eliminada = false)
        {
            _context.OrdenesCompra.Add(new OrdenCompra
            {
                Numero = $"OC-S13-{prov.Id}-{estado}", ProveedorId = prov.Id, Estado = estado, FechaEmision = hoy, IsDeleted = eliminada
            });
            await _context.SaveChangesAsync();
        }

        async Task ChequeAsync(EstadoCheque estado)
        {
            _context.Cheques.Add(new Cheque
            {
                ProveedorId = prov.Id, Numero = $"CH-S13-{prov.Id}-{estado}", Banco = "Banco S13", Monto = 100m, FechaEmision = hoy,
                FechaVencimiento = hoy.AddDays(30), Estado = estado
            });
            await _context.SaveChangesAsync();
        }

        // B-10: un reclamo al proveedor cuelga de una devolución, que pide una venta y un cliente; para leer solo el reclamo, la prueba
        // los guarda sin esas filas (solo en esta base en memoria).
        async Task ReclamoAsync(EstadoRMA estado)
        {
            await _context.Database.ExecuteSqlRawAsync("PRAGMA foreign_keys = OFF");
            var devolucion = new Devolucion
            {
                VentaId = 900_001, ClienteId = 900_001, NumeroDevolucion = $"DEV-S13-{prov.Id}-{estado}", Descripcion = "QA",
                Motivo = default, FechaDevolucion = hoy
            };
            _context.Devoluciones.Add(devolucion);
            await _context.SaveChangesAsync();
            _context.RMAs.Add(new RMA
            {
                ProveedorId = prov.Id, DevolucionId = devolucion.Id, NumeroRMA = $"RMA-S13-{prov.Id}-{estado}", Estado = estado,
                MotivoSolicitud = "QA"
            });
            await _context.SaveChangesAsync();
            await _context.Database.ExecuteSqlRawAsync("PRAGMA foreign_keys = ON");
        }

        switch (historia)
        {
            case Historia.ReclamoPendiente: await ReclamoAsync(EstadoRMA.Pendiente); break;
            case Historia.ReclamoEnEvaluacion: await ReclamoAsync(EstadoRMA.EnEvaluacion); break;
            case Historia.ReclamoResuelto: await ReclamoAsync(EstadoRMA.Resuelto); break;
            case Historia.ReclamoRechazado: await ReclamoAsync(EstadoRMA.Rechazado); break;
            case Historia.OrdenBorrador: await OrdenAsync(EstadoOrdenCompra.Borrador); break;
            case Historia.OrdenCancelada: await OrdenAsync(EstadoOrdenCompra.Cancelada); break;
            case Historia.OrdenEliminada: await OrdenAsync(EstadoOrdenCompra.Borrador, eliminada: true); break;
            case Historia.ChequeVigente: await ChequeAsync(EstadoCheque.Emitido); break;
            case Historia.ChequeCobrado: await ChequeAsync(EstadoCheque.Cobrado); break;
            case Historia.ChequeAnulado: await ChequeAsync(EstadoCheque.Anulado); break;
            case Historia.FacturaConSaldo: await FacturaAsync(prov.Id, 1210m); break;
            case Historia.NotaCreditoSinAplicar:
                var neto = Math.Round(300m / 1.21m, 2);
                Assert.True((await _cxp.RegistrarComprobanteAsync(new ComprobanteProveedorRequest
                {
                    ProveedorId = prov.Id, Tipo = TipoComprobanteProveedor.NotaCredito, NumeroComprobante = "NC-0001-0001",
                    FechaEmision = new DateTime(2026, 11, 1), ImporteNeto = neto, ImporteIva = 300m - neto, ImporteTotal = 300m
                }, "tester")).Ok);
                break;
            case Historia.FacturaAnulada:
                Assert.True((await _cxp.AnularComprobanteAsync(await FacturaAsync(prov.Id, 1000m), "carga errónea", "tester")).Ok);
                break;
            case Historia.AnticipoSinAplicar: await AnticipoAsync(prov.Id, 500m); break;
            case Historia.AnticipoAplicadoEntero:
                var factura = await FacturaAsync(prov.Id, 1000m);
                var anticipo = await AnticipoAsync(prov.Id, 1000m);
                Assert.True((await _cxp.AplicarAnticipoAsync(anticipo,
                    new[] { new ImputacionRequest { ComprobanteId = factura, Monto = 1000m } }, null, "tester")).Ok);
                break;
            case Historia.AnticipoAnulado:
                Assert.True((await _cxp.AnularAnticipoAsync(await AnticipoAsync(prov.Id, 200m), "carga errónea", "tester")).Ok);
                break;
            case Historia.Todo:
                await AnticipoAsync(prov.Id, 500m);
                await FacturaAsync(prov.Id, 1210m);
                await ChequeAsync(EstadoCheque.Emitido);
                await OrdenAsync(EstadoOrdenCompra.Confirmada);
                break;
        }
        _context.ChangeTracker.Clear();
        return prov.Id;
    }

    [Theory]
    [InlineData(Historia.Nada, null)]
    [InlineData(Historia.OrdenBorrador, MotivoNoEliminarProveedor.OrdenesDeCompra)]
    [InlineData(Historia.OrdenCancelada, MotivoNoEliminarProveedor.OrdenesDeCompra)]
    [InlineData(Historia.OrdenEliminada, null)]
    [InlineData(Historia.ChequeVigente, MotivoNoEliminarProveedor.ChequesVigentes)]
    [InlineData(Historia.ChequeCobrado, null)]
    [InlineData(Historia.ChequeAnulado, null)]
    [InlineData(Historia.FacturaConSaldo, MotivoNoEliminarProveedor.SaldoEnComprobantes)]
    [InlineData(Historia.NotaCreditoSinAplicar, MotivoNoEliminarProveedor.SaldoEnComprobantes)]
    [InlineData(Historia.FacturaAnulada, null)]
    [InlineData(Historia.AnticipoSinAplicar, MotivoNoEliminarProveedor.AnticiposSinAplicar)]
    [InlineData(Historia.AnticipoAplicadoEntero, null)]
    [InlineData(Historia.AnticipoAnulado, null)]
    [InlineData(Historia.Todo, MotivoNoEliminarProveedor.OrdenesDeCompra)] // con varios, el primero que controla la baja
    [InlineData(Historia.ReclamoPendiente, MotivoNoEliminarProveedor.ReclamosSinResolver)]
    [InlineData(Historia.ReclamoEnEvaluacion, MotivoNoEliminarProveedor.ReclamosSinResolver)]
    [InlineData(Historia.ReclamoResuelto, null)]
    [InlineData(Historia.ReclamoRechazado, null)]
    public async Task LecturaPorLote_DiceLoMismoQueLaBaja(Historia historia, MotivoNoEliminarProveedor? esperado)
    {
        var id = await ProveedorConAsync(historia);

        var motivos = await _proveedores.MotivosParaNoEliminarAsync([id]);

        if (esperado is { } motivo)
        {
            Assert.Equal(motivo, Assert.Single(motivos).Value);
            var rechazo = await Assert.ThrowsAsync<InvalidOperationException>(() => _proveedores.DeleteAsync(id));
            Assert.Equal(RechazoDeSiempre[motivo], rechazo.Message);
            Assert.True(await EstaActivoAsync(id));

            // La baja del listado devuelve el mismo motivo, con el nombre para el aviso, y tampoco elimina.
            _context.ChangeTracker.Clear();
            var baja = await _proveedores.EliminarAsync(id);
            Assert.Equal(new ProveedorBaja("Proveedor QA", motivo), baja);
            Assert.False(baja!.Eliminado);
            Assert.True(await EstaActivoAsync(id));
        }
        else
        {
            Assert.Empty(motivos);
            Assert.True(await _proveedores.DeleteAsync(id));
            Assert.False(await EstaActivoAsync(id));
        }
    }

    [Fact]
    public async Task LecturaPorLote_DeUnaPagina_DaElMotivoDeCadaUno_YSoloDeLosQueNoSePueden()
    {
        var casos = new[]
        {
            Historia.Nada, Historia.OrdenBorrador, Historia.ChequeVigente, Historia.FacturaConSaldo, Historia.AnticipoSinAplicar,
            Historia.ChequeCobrado, Historia.Todo
        };
        var ids = new List<int>();
        foreach (var caso in casos)
            ids.Add(await ProveedorConAsync(caso));

        var motivos = await _proveedores.MotivosParaNoEliminarAsync([.. ids, ids[1], 999_999]); // repetido e inexistente: no molestan

        Assert.Equal(
            new[]
            {
                (ids[1], MotivoNoEliminarProveedor.OrdenesDeCompra),
                (ids[2], MotivoNoEliminarProveedor.ChequesVigentes),
                (ids[3], MotivoNoEliminarProveedor.SaldoEnComprobantes),
                (ids[4], MotivoNoEliminarProveedor.AnticiposSinAplicar),
                (ids[6], MotivoNoEliminarProveedor.OrdenesDeCompra),
            },
            motivos.OrderBy(m => m.Key).Select(m => (m.Key, m.Value)).ToArray());
        Assert.Empty(await _proveedores.MotivosParaNoEliminarAsync([]));
    }

    [Fact]
    public async Task Eliminar_DejaUnEventoDeAuditoria_YSiSeRechazaNoDejaNinguno()
    {
        // B-10 (P-45): la baja dejaba el proveedor borrado sin rastro de quién ni cuándo.
        var auditoria = new AuditoriaGrabada();
        var proveedores = new ProveedorService(_context, NullLogger<ProveedorService>.Instance, auditoria);
        var libre = await ProveedorConAsync(Historia.Nada);
        var conOrden = await ProveedorConAsync(Historia.OrdenBorrador);

        Assert.True((await proveedores.EliminarAsync(libre))!.Eliminado);
        Assert.False((await proveedores.EliminarAsync(conOrden))!.Eliminado);

        var evento = Assert.Single(auditoria.Eventos);
        Assert.Equal(("Proveedores", "EliminarProveedor", $"Proveedor:{libre}"), (evento.Modulo, evento.Accion, evento.Entidad));
        Assert.StartsWith("RazonSocial=Proveedor QA; Cuit=", evento.Detalle);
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

    [Fact]
    public async Task Eliminar_UnProveedorQueNoExiste_DevuelveNull()
    {
        var id = await ProveedorConAsync(Historia.Nada);
        Assert.True(await _proveedores.DeleteAsync(id));

        Assert.Null(await _proveedores.EliminarAsync(id));
        Assert.False(await _proveedores.DeleteAsync(id));
    }

    [Theory]
    [InlineData(MotivoNoEliminarProveedor.OrdenesDeCompra, "No se puede eliminar a «Gómez SRL» porque tiene órdenes de compra asociadas.")]
    [InlineData(MotivoNoEliminarProveedor.ChequesVigentes, "No se puede eliminar a «Gómez SRL» porque tiene cheques vigentes asociados.")]
    [InlineData(MotivoNoEliminarProveedor.SaldoEnComprobantes,
        "No se puede eliminar a «Gómez SRL» porque tiene comprobantes con saldo pendiente o notas de crédito sin aplicar. Cancelá o aplicá esos saldos primero.")]
    [InlineData(MotivoNoEliminarProveedor.AnticiposSinAplicar,
        "No se puede eliminar a «Gómez SRL» porque tiene anticipos con saldo a favor sin aplicar. Aplicalos o anulalos primero.")]
    public void ElRechazoConNombre_NombraAlProveedor_YSinNombreEsElDeSiempre(MotivoNoEliminarProveedor motivo, string conNombre)
    {
        Assert.Equal(conNombre, ProveedorBaja.Rechazo(motivo, "Gómez SRL"));
        Assert.Equal(RechazoDeSiempre[motivo], ProveedorBaja.Rechazo(motivo));
    }

    [Fact]
    public async Task Anulacion_PosteriorALaBaja_NoReabreDeudaNiSaldoSobreProveedorEliminado()
    {
        var prov = await SeedProveedorAsync();
        var facturaId = await FacturaAsync(prov.Id, 1000m);
        var anticipoId = await AnticipoAsync(prov.Id, 1000m);
        Assert.True((await _cxp.AplicarAnticipoAsync(anticipoId,
            new[] { new ImputacionRequest { ComprobanteId = facturaId, Monto = 1000m } }, null, "tester")).Ok);
        Assert.True(await _proveedores.DeleteAsync(prov.Id));
        var aplicacionId = await _context.AnticipoAplicaciones.AsNoTracking()
            .Where(a => a.AnticipoProveedorId == anticipoId).Select(a => a.Id).SingleAsync();

        var r = await _cxp.AnularAplicacionAnticipoAsync(aplicacionId, "intento posterior a la baja", "tester");

        Assert.False(r.Ok);
        Assert.Contains("dado de baja", r.Error);
        var saldo = await _context.ComprobantesProveedor.AsNoTracking()
            .Where(c => c.Id == facturaId).Select(c => c.SaldoPendiente).SingleAsync();
        Assert.Equal(0m, saldo);
        Assert.False(await _context.AnticipoAplicaciones.AsNoTracking().Where(a => a.Id == aplicacionId).Select(a => a.Anulada).SingleAsync());
    }
}
