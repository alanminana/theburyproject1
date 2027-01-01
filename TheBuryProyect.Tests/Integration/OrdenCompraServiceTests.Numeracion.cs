using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Tests.Helpers;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// B-5 (P-43): sin número, el alta lo asigna al guardar, con el formato de siempre. B-10 (P-45): el año sale de la fecha comercial y la
/// secuencia es el mayor sufijo numérico (ordenados como texto, «…-10000» quedaba antes que «…-9999»). Las dos altas a la vez, con el
/// lock de la numeración, se prueban en SQL Server (OrdenCompraIntegridadSqlServerTests, OC-NUM-01).
/// </summary>
public partial class OrdenCompraServiceTests
{
    private static readonly int AnioComercial = RelojComercial.Sistema.HoyComercial.Year;

    private static OrdenCompra OrdenSinNumero(int proveedorId, int productoId, string? numero) => new()
    {
        Numero = numero!, ProveedorId = proveedorId, Estado = EstadoOrdenCompra.Borrador, FechaEmision = DateTime.UtcNow,
        Detalles = [new() { ProductoId = productoId, Cantidad = 1, PrecioUnitario = 10m }]
    };

    /// <summary>El mismo servicio con un reloj fijo; el alta y la numeración no usan el stock ni el usuario.</summary>
    private OrdenCompraService ServicioConReloj(DateTimeOffset instanteUtc) =>
        new(_context, NullLogger<OrdenCompraService>.Instance, null!, null!, null, RelojComercialFijo.EnUtc(instanteUtc));

    private async Task SeedNumerosAsync(int proveedorId, params string[] numeros)
    {
        foreach (var numero in numeros)
        {
            _context.OrdenesCompra.Add(new OrdenCompra
            {
                Numero = numero, ProveedorId = proveedorId, Estado = EstadoOrdenCompra.Borrador, FechaEmision = DateTime.UtcNow
            });
        }
        await _context.SaveChangesAsync();
    }

    // ------------------------------------------------------------------ B-5: el número al guardar

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task Create_SinNumero_LoAsignaAlGuardar_ConElFormatoDeSiempre(string? numero)
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();

        var primera = await _service.CreateAsync(OrdenSinNumero(proveedor.Id, producto.Id, numero));
        var segunda = await _service.CreateAsync(OrdenSinNumero(proveedor.Id, producto.Id, numero));

        Assert.Equal(($"OC-{AnioComercial}-0001", $"OC-{AnioComercial}-0002"), (primera.Numero, segunda.Numero));
        _context.ChangeTracker.Clear();
        Assert.Equal(new[] { $"OC-{AnioComercial}-0001", $"OC-{AnioComercial}-0002" },
            await _context.OrdenesCompra.AsNoTracking().OrderBy(o => o.Id).Select(o => o.Numero).ToListAsync());
    }

    [Fact]
    public async Task Create_SinNumero_SigueAlMayorDelAnio_YNoCuentaLosEliminados()
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();
        await SeedNumerosAsync(proveedor.Id, $"OC-{AnioComercial}-0041", $"OC-{AnioComercial - 1}-0900");
        _context.OrdenesCompra.Add(new OrdenCompra
        {
            Numero = $"OC-{AnioComercial}-0077", ProveedorId = proveedor.Id, Estado = EstadoOrdenCompra.Borrador, FechaEmision = DateTime.UtcNow,
            IsDeleted = true
        });
        await _context.SaveChangesAsync();

        var creada = await _service.CreateAsync(OrdenSinNumero(proveedor.Id, producto.Id, ""));

        Assert.Equal($"OC-{AnioComercial}-0042", creada.Numero);
    }

    [Fact]
    public async Task Create_SinNumero_RechazadaPorElProveedor_NoGuardaNiConsumeElNumero()
    {
        var producto = await SeedProductoAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CreateAsync(OrdenSinNumero(99999, producto.Id, "")));

        Assert.Empty(await _context.OrdenesCompra.AsNoTracking().ToListAsync());
        Assert.Equal($"OC-{AnioComercial}-0001", await _service.GenerarNumeroOrdenAsync());
    }

    [Fact]
    public async Task Create_ConNumeroExplicito_LoConserva_YSigueControlandoElRepetido()
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();

        var creada = await _service.CreateAsync(OrdenSinNumero(proveedor.Id, producto.Id, "OC-MANUAL-0001"));
        var repetida = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.CreateAsync(OrdenSinNumero(proveedor.Id, producto.Id, "OC-MANUAL-0001")));

        Assert.Equal("OC-MANUAL-0001", creada.Numero);
        Assert.Equal("Ya existe una orden con el número OC-MANUAL-0001", repetida.Message);
    }

    // Después el controlador manda el número vacío; en la edición, el número vacío no borra el que la orden ya tiene.
    [Fact]
    public async Task Update_SinNumero_ConservaElQueTiene()
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();
        var orden = await SeedOrdenAsync(proveedor.Id, producto.Id);
        var numero = orden.Numero;

        var editada = await _service.UpdateAsync(new OrdenCompra
        {
            Id = orden.Id, RowVersion = orden.RowVersion, Numero = "", ProveedorId = proveedor.Id, FechaEmision = orden.FechaEmision,
            Observaciones = "sin número", Detalles = [new() { Id = orden.Detalles.Single().Id, ProductoId = producto.Id, Cantidad = 2, PrecioUnitario = 10m }]
        });

        Assert.Equal(numero, editada.Numero);
        _context.ChangeTracker.Clear();
        Assert.Equal(numero, (await _context.OrdenesCompra.AsNoTracking().SingleAsync(o => o.Id == orden.Id)).Numero);
    }

    // ------------------------------------------------------------------ B-10: el año de la fecha comercial

    // 01/01 a la 01:00 UTC es todavía el 31/12 a las 22:00 en Argentina: la orden es del año que termina, no del siguiente.
    [Fact]
    public async Task Numero_ElAnioEsElDeLaFechaComercial_NoElDeLaHoraUtc()
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();
        var servicio = ServicioConReloj(new DateTimeOffset(2027, 1, 1, 1, 0, 0, TimeSpan.Zero));

        var sugerido = await servicio.GenerarNumeroOrdenAsync();
        var creada = await servicio.CreateAsync(OrdenSinNumero(proveedor.Id, producto.Id, ""));

        Assert.Equal(("OC-2026-0001", "OC-2026-0001"), (sugerido, creada.Numero));
        // Pasada la medianoche de Argentina, ya es 2027.
        Assert.Equal("OC-2027-0001", await ServicioConReloj(new DateTimeOffset(2027, 1, 1, 3, 0, 0, TimeSpan.Zero)).GenerarNumeroOrdenAsync());
    }

    [Fact]
    public void Raiz_TomaElAnioDeLaFechaQueRecibe()
    {
        Assert.Equal("OC-2026-", OrdenCompraNumeracion.Raiz("OC", new DateOnly(2026, 12, 31)));
        Assert.Equal("COMPRA-SUC1-2027-", OrdenCompraNumeracion.Raiz("COMPRA-SUC1", new DateOnly(2027, 1, 1)));
    }

    // ------------------------------------------------------------------ B-10: la secuencia numérica

    [Fact]
    public async Task Numero_DespuesDe9999Y10000_Sigue10001()
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();
        await SeedNumerosAsync(proveedor.Id, $"OC-{AnioComercial}-9998", $"OC-{AnioComercial}-10000", $"OC-{AnioComercial}-9999");

        var sugerido = await _service.GenerarNumeroOrdenAsync();
        var creada = await _service.CreateAsync(OrdenSinNumero(proveedor.Id, producto.Id, ""));

        Assert.Equal(($"OC-{AnioComercial}-10001", $"OC-{AnioComercial}-10001"), (sugerido, creada.Numero));
    }

    [Fact]
    public void Siguiente_ElMayorNumerico_IgnorandoOtrosFormatosYOtrosAnios()
    {
        var siguiente = OrdenCompraNumeracion.Siguiente("OC-2027-",
            ["OC-2027-0003", "oc-2027-0004", "OC-2027-ABCD", "OC-2027-0007-B", "OC-2027- 12", "OC-2027-+9", "OC-2026-0050", "OC-2027-12345678901"]);

        Assert.Equal("OC-2027-0005", siguiente);
        Assert.Equal("OC-2027-0001", OrdenCompraNumeracion.Siguiente("OC-2027-", []));
        Assert.Equal("OC-2027-10000", OrdenCompraNumeracion.Siguiente("OC-2027-", ["OC-2027-9999"]));
    }
}
