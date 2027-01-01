using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Models;
using TheBuryProject.Tests.Helpers;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Tanda 5 de Proveedores: las lecturas del formulario del comprobante, sobre SQLite en memoria con el servicio real. B-3 (el aviso
/// de factura repetida por dígitos significativos, que no cambia la unicidad por texto de AC-03-1) y S-05 (los importes de la orden
/// y de lo recibido, calculados en el servidor, y las otras órdenes del proveedor sin factura).
/// </summary>
public class CuentaPorPagarComprobanteServiceTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly AppDbContext _context;
    private readonly CuentaPorPagarService _service;
    private static long _seq = 21_000_000_000;

    public CuentaPorPagarComprobanteServiceTests()
    {
        _connection = new SqliteConnection($"DataSource={Guid.NewGuid():N};Mode=Memory;Cache=Shared");
        _connection.Open();
        _context = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options);
        _context.Database.EnsureCreated();
        _service = new CuentaPorPagarService(_context, new RelojComercialFake(new DateOnly(2026, 11, 14)), NullLogger<CuentaPorPagarService>.Instance);
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    private async Task<Proveedor> ProveedorAsync(bool activo = true)
    {
        var p = new Proveedor { Cuit = Interlocked.Increment(ref _seq).ToString(), RazonSocial = "Proveedor " + _seq, Activo = activo };
        _context.Proveedores.Add(p);
        await _context.SaveChangesAsync();
        return p;
    }

    private async Task<int> ComprobanteAsync(int proveedorId, string numero, decimal total = 100m,
        TipoComprobanteProveedor tipo = TipoComprobanteProveedor.Factura, int? ordenCompraId = null)
    {
        var r = await _service.RegistrarComprobanteAsync(new ComprobanteProveedorRequest
        {
            ProveedorId = proveedorId, OrdenCompraId = ordenCompraId, Tipo = tipo, NumeroComprobante = numero,
            FechaEmision = new DateTime(2026, 11, 1), ImporteNeto = total, ImporteIva = 0m, ImporteTotal = total
        }, "tester");
        Assert.True(r.Ok, r.Error);
        return r.Id!.Value;
    }

    private async Task<Producto> ProductoAsync()
    {
        var codigo = Guid.NewGuid().ToString("N")[..8];
        var categoria = new Categoria { Codigo = codigo, Nombre = "Cat-" + codigo, Activo = true };
        var marca = new Marca { Codigo = codigo, Nombre = "Marca-" + codigo, Activo = true };
        _context.AddRange(categoria, marca);
        await _context.SaveChangesAsync();
        var producto = new Producto
        {
            Codigo = codigo, Nombre = "Prod-" + codigo, CategoriaId = categoria.Id, MarcaId = marca.Id,
            PrecioCompra = 10m, PrecioVenta = 15m, PorcentajeIVA = 21m, Activo = true
        };
        _context.Productos.Add(producto);
        await _context.SaveChangesAsync();
        return producto;
    }

    /// <summary>Una orden con sus líneas (cantidad, recibida, precio con IVA) y los totales ya calculados, como los deja la orden.</summary>
    private async Task<OrdenCompra> OrdenAsync(int proveedorId, EstadoOrdenCompra estado, decimal descuento, decimal iva,
        params (int Cantidad, int Recibida, decimal Precio)[] lineas)
    {
        var producto = await ProductoAsync();
        var subtotal = lineas.Sum(l => l.Cantidad * l.Precio);
        var orden = new OrdenCompra
        {
            Numero = "OC-T5-" + Interlocked.Increment(ref _seq), ProveedorId = proveedorId, Estado = estado, FechaEmision = new DateTime(2026, 11, 2),
            Subtotal = subtotal, Descuento = descuento, Total = subtotal - descuento, Iva = iva,
            Detalles = lineas.Select(l => new OrdenCompraDetalle
            {
                ProductoId = producto.Id, Cantidad = l.Cantidad, CantidadRecibida = l.Recibida, PrecioUnitario = l.Precio, Subtotal = l.Cantidad * l.Precio
            }).ToList()
        };
        _context.OrdenesCompra.Add(orden);
        await _context.SaveChangesAsync();
        return orden;
    }

    // ── B-3: el aviso de factura repetida ──────────────────────────────────

    [Theory]
    [InlineData("A-0001-00001234", "1-1234")]
    [InlineData("A-1-1234", "1-1234")]
    [InlineData("  a 0001 1234 ", "1-1234")]
    [InlineData("B-0000-0001", "0-1")]
    [InlineData("00001234", "1234")]
    [InlineData("sin dígitos", "")]
    [InlineData(null, "")]
    public void DigitosSignificativos_SinLetrasNiGuionesNiCerosALaIzquierdaPorTramo(string? numero, string esperado) =>
        Assert.Equal(esperado, CuentaPorPagarService.DigitosSignificativos(numero));

    [Fact]
    public async Task Parecidos_AvisaLaMismaFacturaEscritaDeOtraForma_SoloDelMismoProveedorYTipoYVigente()
    {
        var prov = await ProveedorAsync();
        var otro = await ProveedorAsync();
        var cargada = await ComprobanteAsync(prov.Id, "A-0001-00001234", 9000m);
        await ComprobanteAsync(prov.Id, "A-0001-00001235");                                    // otro número
        await ComprobanteAsync(prov.Id, "A-0001-00001234", tipo: TipoComprobanteProveedor.NotaCredito); // otro tipo
        await ComprobanteAsync(otro.Id, "A-0001-00001234");                                    // otro proveedor
        var anulada = await ComprobanteAsync(prov.Id, "A-01-01234");                           // mismos dígitos, pero anulada
        Assert.True((await _service.AnularComprobanteAsync(anulada, "carga errónea", "tester")).Ok);

        var parecidos = await _service.BuscarComprobantesParecidosAsync(prov.Id, TipoComprobanteProveedor.Factura, "A-1-1234");

        var unico = Assert.Single(parecidos);
        Assert.Equal((cargada, "A-0001-00001234", 9000m, new DateTime(2026, 11, 1)), (unico.Id, unico.NumeroComprobante, unico.ImporteTotal, unico.FechaEmision));
        Assert.Empty(await _service.BuscarComprobantesParecidosAsync(prov.Id, TipoComprobanteProveedor.Factura, "A-2-1234"));
        Assert.Empty(await _service.BuscarComprobantesParecidosAsync(prov.Id, TipoComprobanteProveedor.Factura, "sin número"));
        Assert.Empty(await _service.BuscarComprobantesParecidosAsync(0, TipoComprobanteProveedor.Factura, "A-1-1234"));
    }

    [Fact]
    public async Task Parecidos_EsSoloUnAviso_LaUnicidadSigueSiendoPorTextoYElAltaNoCambia()
    {
        var prov = await ProveedorAsync();
        await ComprobanteAsync(prov.Id, "A-0001-00001234");

        // Con los mismos dígitos y otro texto se registra (AC-03-1 no cambia); con el mismo texto, como siempre, no.
        Assert.NotEmpty(await _service.BuscarComprobantesParecidosAsync(prov.Id, TipoComprobanteProveedor.Factura, "A-1-1234"));
        await ComprobanteAsync(prov.Id, "A-1-1234");
        var repetida = await _service.RegistrarComprobanteAsync(new ComprobanteProveedorRequest
        {
            ProveedorId = prov.Id, Tipo = TipoComprobanteProveedor.Factura, NumeroComprobante = "a-1-1234",
            FechaEmision = new DateTime(2026, 11, 1), ImporteNeto = 100m, ImporteIva = 0m, ImporteTotal = 100m
        }, "tester");
        Assert.False(repetida.Ok);
        Assert.Contains("Ya existe", repetida.Error);
        Assert.Equal(2, (await _service.BuscarComprobantesParecidosAsync(prov.Id, TipoComprobanteProveedor.Factura, "A-0001-1234")).Count);
    }

    [Fact]
    public async Task Parecidos_AvisaComoMaximoTres_DelMasNuevoAlMasViejo()
    {
        var prov = await ProveedorAsync();
        foreach (var numero in new[] { "A-1-77", "A-01-77", "A-001-77", "A-0001-77", "A-00001-77" })
            await ComprobanteAsync(prov.Id, numero);

        var parecidos = await _service.BuscarComprobantesParecidosAsync(prov.Id, TipoComprobanteProveedor.Factura, "1-77");

        Assert.Equal(CuentaPorPagarService.MaximoComprobantesParecidos, parecidos.Count);
        Assert.Equal(new[] { "A-00001-77", "A-0001-77", "A-001-77" }, parecidos.Select(p => p.NumeroComprobante));
    }

    // ── S-05: los importes de la orden y de lo recibido ────────────────────

    [Fact]
    public async Task OrdenParaFacturar_TraeTotalIvaYLoRecibido_ConElDescuentoProrrateado()
    {
        var prov = await ProveedorAsync();
        // 10 × $ 121 + 5 × $ 242 = $ 2.420; descuento $ 242 (10 %): total $ 2.178. Llegaron 4 de la primera y 5 de la segunda.
        var orden = await OrdenAsync(prov.Id, EstadoOrdenCompra.EnTransito, 242m, 378m, (10, 4, 121m), (5, 5, 242m));

        var orden0 = Assert.Single(await _service.ObtenerOrdenesParaFacturarAsync(orden.Id));

        Assert.Equal((orden.Id, orden.Numero, prov.Id), (orden0.Id, orden0.Numero, orden0.ProveedorId));
        Assert.Equal((2178m, 378m, 1800m), (orden0.Total, orden0.Iva, orden0.Neto));
        Assert.Equal((15, 9), (orden0.UnidadesPedidas, orden0.UnidadesRecibidas));
        // (4 × 121 + 5 × 242) × 0,9 = 1.524,60
        Assert.Equal(1524.60m, orden0.ImporteRecibido);
        Assert.False(orden0.TieneFactura);
    }

    [Fact]
    public async Task OrdenParaFacturar_TodoRecibidoEsElTotal_YNadaRecibidoEsCero()
    {
        var prov = await ProveedorAsync();
        var completa = await OrdenAsync(prov.Id, EstadoOrdenCompra.Recibida, 0.01m, 0m, (3, 3, 33.33m));
        var sinRecibir = await OrdenAsync(prov.Id, EstadoOrdenCompra.Confirmada, 0m, 0m, (2, 0, 50m));

        Assert.Equal(99.98m, (await _service.ObtenerOrdenesParaFacturarAsync(completa.Id))[0].ImporteRecibido);
        var nada = (await _service.ObtenerOrdenesParaFacturarAsync(sinRecibir.Id))[0];
        Assert.Equal((0m, 0), (nada.ImporteRecibido, nada.UnidadesRecibidas));
    }

    [Fact]
    public async Task OrdenParaFacturar_LaPedidaPrimero_YLasOtrasDelProveedorSinFacturaNiBorradorNiCancelada()
    {
        var prov = await ProveedorAsync();
        var otro = await ProveedorAsync();
        var pedida = await OrdenAsync(prov.Id, EstadoOrdenCompra.Recibida, 0m, 0m, (1, 1, 100m));
        var libre = await OrdenAsync(prov.Id, EstadoOrdenCompra.Confirmada, 0m, 0m, (1, 0, 100m));
        var facturada = await OrdenAsync(prov.Id, EstadoOrdenCompra.Recibida, 0m, 0m, (1, 1, 100m));
        var conFacturaAnulada = await OrdenAsync(prov.Id, EstadoOrdenCompra.Recibida, 0m, 0m, (1, 1, 100m));
        await OrdenAsync(prov.Id, EstadoOrdenCompra.Borrador, 0m, 0m, (1, 0, 100m));
        await OrdenAsync(prov.Id, EstadoOrdenCompra.Cancelada, 0m, 0m, (1, 0, 100m));
        await OrdenAsync(otro.Id, EstadoOrdenCompra.Confirmada, 0m, 0m, (1, 0, 100m));
        await ComprobanteAsync(prov.Id, "F-FACT", ordenCompraId: facturada.Id);
        var anulada = await ComprobanteAsync(prov.Id, "F-ANUL", ordenCompraId: conFacturaAnulada.Id);
        Assert.True((await _service.AnularComprobanteAsync(anulada, "mal cargada", "tester")).Ok);

        var ordenes = await _service.ObtenerOrdenesParaFacturarAsync(pedida.Id);

        Assert.Equal(pedida.Id, ordenes[0].Id);
        Assert.Equal(new[] { pedida.Id, libre.Id, conFacturaAnulada.Id }.Order(), ordenes.Select(o => o.Id).Order());

        // La pedida viene aunque ya tenga factura, y lo dice.
        var yaFacturada = await _service.ObtenerOrdenesParaFacturarAsync(facturada.Id);
        Assert.Equal(facturada.Id, yaFacturada[0].Id);
        Assert.True(yaFacturada[0].TieneFactura);
        Assert.Empty(await _service.ObtenerOrdenesParaFacturarAsync(999_999));
    }

    [Fact]
    public async Task ProveedorDelComprobante_TraeElCuitYSiEstaInactivo()
    {
        var inactivo = await ProveedorAsync(activo: false);

        var p = await _service.ObtenerProveedorDelComprobanteAsync(inactivo.Id);

        Assert.NotNull(p);
        Assert.Equal((inactivo.RazonSocial, inactivo.Cuit, false), (p!.Nombre, p.Cuit, p.Activo));
        Assert.Null(await _service.ObtenerProveedorDelComprobanteAsync(999_999));
    }
}
