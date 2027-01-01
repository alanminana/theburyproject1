using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Integration;

// ---------------------------------------------------------------------------
// Stubs internos — sin dependencia de Moq
// ---------------------------------------------------------------------------
file sealed class StubCurrentUserService : ICurrentUserService
{
    public string GetUsername() => "testuser";
    public string GetUserId() => "user-001";
    public string GetEmail() => "test@test.com";
    public bool IsAuthenticated() => true;
    public bool IsInRole(string role) => false;
    public bool HasPermission(string modulo, string accion) => true;
    public string GetIpAddress() => "127.0.0.1";
}

/// <summary>
/// Tests de integración para OrdenCompraService.
/// Cubren CreateAsync (validaciones de proveedor, número duplicado),
/// GenerarNumeroOrdenAsync (secuencia anual), CambiarEstadoAsync,
/// CalcularTotalOrdenAsync y RecepcionarAsync (estado, cantidades, stock).
/// </summary>
public partial class OrdenCompraServiceTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly AppDbContext _context;
    private readonly OrdenCompraService _service;

    public OrdenCompraServiceTests()
    {
        _connection = new SqliteConnection($"DataSource={Guid.NewGuid():N};Mode=Memory;Cache=Shared");
        _connection.Open();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;

        _context = new AppDbContext(options);
        _context.Database.EnsureCreated();

        var movimientoStockService = new MovimientoStockService(
            _context,
            NullLogger<MovimientoStockService>.Instance);

        _service = new OrdenCompraService(
            _context,
            NullLogger<OrdenCompraService>.Instance,
            movimientoStockService,
            new StubCurrentUserService());
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    // -------------------------------------------------------------------------
    // Helpers
    // -------------------------------------------------------------------------

    private async Task<Proveedor> SeedProveedorAsync()
    {
        var cuit = Guid.NewGuid().ToString("N")[..11];
        var proveedor = new Proveedor
        {
            Cuit = cuit,
            RazonSocial = "Proveedor-" + cuit,
            Activo = true
        };
        _context.Set<Proveedor>().Add(proveedor);
        await _context.SaveChangesAsync();
        return proveedor;
    }

    private async Task<Producto> SeedProductoAsync(decimal stockInicial = 0m)
    {
        var codigo = Guid.NewGuid().ToString("N")[..8];

        var categoria = new Categoria { Codigo = codigo, Nombre = "Cat-" + codigo, Activo = true };
        _context.Set<Categoria>().Add(categoria);
        var marca = new Marca { Codigo = codigo, Nombre = "Marca-" + codigo, Activo = true };
        _context.Set<Marca>().Add(marca);
        await _context.SaveChangesAsync();

        var producto = new Producto
        {
            Codigo = codigo,
            Nombre = "Prod-" + codigo,
            CategoriaId = categoria.Id,
            MarcaId = marca.Id,
            PrecioCompra = 10m,
            PrecioVenta = 15m,
            PorcentajeIVA = 21m,
            StockActual = stockInicial,
            Activo = true
        };
        _context.Set<Producto>().Add(producto);
        await _context.SaveChangesAsync();
        return producto;
    }

    private async Task<OrdenCompra> SeedOrdenAsync(
        int proveedorId,
        int productoId,
        int cantidad = 10,
        decimal precioUnitario = 100m,
        EstadoOrdenCompra estado = EstadoOrdenCompra.Borrador)
    {
        var numero = $"OC-{DateTime.UtcNow.Year}-{Guid.NewGuid().ToString("N")[..4]}";
        var orden = new OrdenCompra
        {
            Numero = numero,
            ProveedorId = proveedorId,
            Estado = estado,
            FechaEmision = DateTime.UtcNow,
            Detalles = new List<OrdenCompraDetalle>
            {
                new()
                {
                    ProductoId = productoId,
                    Cantidad = cantidad,
                    PrecioUnitario = precioUnitario,
                    Subtotal = cantidad * precioUnitario,
                    CantidadRecibida = 0
                }
            }
        };
        _context.Set<OrdenCompra>().Add(orden);
        await _context.SaveChangesAsync();

        // Reload para que EF rellene RowVersion generado por SQLite
        await _context.Entry(orden).ReloadAsync();
        return orden;
    }

    // -------------------------------------------------------------------------
    // GenerarNumeroOrdenAsync
    // -------------------------------------------------------------------------

    // B-10: el año es el de la fecha comercial (Argentina), no el de la hora UTC.
    [Fact]
    public async Task GenerarNumero_SinOrdenesExistentes_RetornaPrimero()
    {
        var numero = await _service.GenerarNumeroOrdenAsync();
        var anio = RelojComercial.Sistema.HoyComercial.Year;
        Assert.Equal($"OC-{anio}-0001", numero);
    }

    [Fact]
    public async Task GenerarNumero_ConOrdenExistente_IncrementaSecuencia()
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();

        var anio = RelojComercial.Sistema.HoyComercial.Year;

        // Insertar directamente una orden con número conocido
        _context.Set<OrdenCompra>().Add(new OrdenCompra
        {
            Numero = $"OC-{anio}-0005",
            ProveedorId = proveedor.Id,
            Estado = EstadoOrdenCompra.Borrador,
            FechaEmision = DateTime.UtcNow
        });
        await _context.SaveChangesAsync();

        var siguiente = await _service.GenerarNumeroOrdenAsync();
        Assert.Equal($"OC-{anio}-0006", siguiente);
    }

    // -------------------------------------------------------------------------
    // CreateAsync
    // -------------------------------------------------------------------------

    [Fact]
    public async Task Create_ProveedorSinProductosAsociados_PermiteCrear()
    {
        // Cuando el proveedor no tiene ProveedorProductos, no se valida asociación
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();

        var orden = new OrdenCompra
        {
            Numero = "OC-TEST-0001",
            ProveedorId = proveedor.Id,
            Estado = EstadoOrdenCompra.Borrador,
            FechaEmision = DateTime.UtcNow,
            Detalles = new List<OrdenCompraDetalle>
            {
                new() { ProductoId = producto.Id, Cantidad = 5, PrecioUnitario = 20m }
            }
        };

        var resultado = await _service.CreateAsync(orden);

        Assert.True(resultado.Id > 0);
        Assert.Equal("OC-TEST-0001", resultado.Numero);
        // Precios con IVA incluido: Subtotal=100, Total=100 (el IVA no se vuelve a sumar),
        // IVA incluido = 100 − 100/1.21 = 17.36 (desglose por diferencia).
        Assert.Equal(100m, resultado.Subtotal);
        Assert.Equal(17.36m, resultado.Iva);
        Assert.Equal(100m, resultado.Total);

        var detalle = Assert.Single(resultado.Detalles);
        Assert.Equal(21m, detalle.PorcentajeIVA);
        Assert.Equal(17.36m, detalle.IvaImporte);
    }

    [Fact]
    public async Task Create_ConDescuento_ProrrateaDescuentoEnDesgloseSinModificarTotal()
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();

        // 5 x $20 = $100 con IVA; descuento $10 → Total=90; IVA incluido = 90 − 90/1.21 = 15.62
        var resultado = await _service.CreateAsync(new OrdenCompra
        {
            Numero = "OC-DESC-0001",
            ProveedorId = proveedor.Id,
            Estado = EstadoOrdenCompra.Borrador,
            FechaEmision = DateTime.UtcNow,
            Descuento = 10m,
            Detalles = new List<OrdenCompraDetalle>
            {
                new() { ProductoId = producto.Id, Cantidad = 5, PrecioUnitario = 20m }
            }
        });

        Assert.Equal(100m, resultado.Subtotal);
        Assert.Equal(90m, resultado.Total);
        Assert.Equal(15.62m, resultado.Iva);
        Assert.Equal(resultado.Total, (resultado.Total - resultado.Iva) + resultado.Iva);
    }

    [Fact]
    public async Task Create_ProductoConAlicuotaReducida_DesglosaConAlicuotaDelProducto()
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();
        producto.PorcentajeIVA = 10.5m;
        await _context.SaveChangesAsync();

        // $100 con IVA 10.5% → IVA incluido = 100 − 100/1.105 = 100 − 90.50 = 9.50
        var resultado = await _service.CreateAsync(new OrdenCompra
        {
            Numero = "OC-ALIC-0001",
            ProveedorId = proveedor.Id,
            Estado = EstadoOrdenCompra.Borrador,
            FechaEmision = DateTime.UtcNow,
            Detalles = new List<OrdenCompraDetalle>
            {
                new() { ProductoId = producto.Id, Cantidad = 5, PrecioUnitario = 20m }
            }
        });

        var detalle = Assert.Single(resultado.Detalles);
        Assert.Equal(10.5m, detalle.PorcentajeIVA);
        Assert.Equal(9.50m, detalle.IvaImporte);
        Assert.Equal(9.50m, resultado.Iva);
        Assert.Equal(100m, resultado.Total);
    }

    [Fact]
    public async Task Create_NumeroDuplicado_LanzaExcepcion()
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();

        _context.Set<OrdenCompra>().Add(new OrdenCompra
        {
            Numero = "OC-DUP-0001",
            ProveedorId = proveedor.Id,
            Estado = EstadoOrdenCompra.Borrador,
            FechaEmision = DateTime.UtcNow
        });
        await _context.SaveChangesAsync();

        var ordenDup = new OrdenCompra
        {
            Numero = "OC-DUP-0001",
            ProveedorId = proveedor.Id,
            Estado = EstadoOrdenCompra.Borrador,
            FechaEmision = DateTime.UtcNow,
            Detalles = new List<OrdenCompraDetalle>()
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.CreateAsync(ordenDup));
    }

    [Fact]
    public async Task Create_ProveedorNoExiste_LanzaExcepcion()
    {
        var orden = new OrdenCompra
        {
            Numero = "OC-TEST-0002",
            ProveedorId = 99999,
            Estado = EstadoOrdenCompra.Borrador,
            FechaEmision = DateTime.UtcNow,
            Detalles = new List<OrdenCompraDetalle>()
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.CreateAsync(orden));
    }

    // -------------------------------------------------------------------------
    // CambiarEstadoAsync
    // -------------------------------------------------------------------------

    [Fact]
    public async Task CambiarEstado_OrdenExistente_ActualizaEstado()
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();
        var orden = await SeedOrdenAsync(proveedor.Id, producto.Id, estado: EstadoOrdenCompra.Borrador);

        var resultado = await _service.CambiarEstadoAsync(orden.Id, EstadoOrdenCompra.Enviada);

        Assert.True(resultado);
        var ordenBd = await _context.Set<OrdenCompra>().FirstAsync(o => o.Id == orden.Id);
        Assert.Equal(EstadoOrdenCompra.Enviada, ordenBd.Estado);
    }

    [Fact]
    public async Task CambiarEstado_OrdenNoExiste_RetornaFalse()
    {
        var resultado = await _service.CambiarEstadoAsync(99999, EstadoOrdenCompra.Enviada);
        Assert.False(resultado);
    }

    [Fact]
    public async Task CambiarEstado_ARecibida_SeRechaza_PorqueLaRecepcionEsLaQueIngresaElStock()
    {
        // Antes quedaba Recibida con FechaRecepcion pero SIN stock ingresado ni CantidadRecibida: inventario incoherente.
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();
        var stockAntes = (await _context.Set<Producto>().AsNoTracking().FirstAsync(p => p.Id == producto.Id)).StockActual;
        var orden = await SeedOrdenAsync(proveedor.Id, producto.Id, estado: EstadoOrdenCompra.EnTransito);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.CambiarEstadoAsync(orden.Id, EstadoOrdenCompra.Recibida));

        Assert.Contains("Recepcionar", ex.Message);
        var ordenBd = await _context.Set<OrdenCompra>().AsNoTracking().FirstAsync(o => o.Id == orden.Id);
        Assert.Equal(EstadoOrdenCompra.EnTransito, ordenBd.Estado);
        Assert.Null(ordenBd.FechaRecepcion);
        Assert.Equal(stockAntes, (await _context.Set<Producto>().AsNoTracking().FirstAsync(p => p.Id == producto.Id)).StockActual);
    }

    [Theory]
    [InlineData(EstadoOrdenCompra.Recibida, EstadoOrdenCompra.Borrador)]
    [InlineData(EstadoOrdenCompra.Recibida, EstadoOrdenCompra.Cancelada)]
    [InlineData(EstadoOrdenCompra.Enviada, EstadoOrdenCompra.Borrador)]
    [InlineData(EstadoOrdenCompra.EnTransito, EstadoOrdenCompra.Borrador)]
    [InlineData(EstadoOrdenCompra.Cancelada, EstadoOrdenCompra.Borrador)]
    public async Task CambiarEstado_TransicionInvalida_LanzaYNoCambia(EstadoOrdenCompra origen, EstadoOrdenCompra destino)
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();
        var orden = await SeedOrdenAsync(proveedor.Id, producto.Id, estado: origen);

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CambiarEstadoAsync(orden.Id, destino));

        var ordenBd = await _context.Set<OrdenCompra>().AsNoTracking().FirstAsync(o => o.Id == orden.Id);
        Assert.Equal(origen, ordenBd.Estado);
    }

    // -------------------------------------------------------------------------
    // NumeroOrdenExisteAsync
    // -------------------------------------------------------------------------

    [Fact]
    public async Task NumeroOrdenExiste_NumeroExistente_ReturnsTrue()
    {
        var proveedor = await SeedProveedorAsync();
        _context.Set<OrdenCompra>().Add(new OrdenCompra
        {
            Numero = "OC-EXIST",
            ProveedorId = proveedor.Id,
            Estado = EstadoOrdenCompra.Borrador,
            FechaEmision = DateTime.UtcNow
        });
        await _context.SaveChangesAsync();

        var existe = await _service.NumeroOrdenExisteAsync("OC-EXIST");
        Assert.True(existe);
    }

    [Fact]
    public async Task NumeroOrdenExiste_NumeroNoExistente_ReturnsFalse()
    {
        var existe = await _service.NumeroOrdenExisteAsync("OC-NOEXISTE");
        Assert.False(existe);
    }

    // -------------------------------------------------------------------------
    // CalcularTotalOrdenAsync
    // -------------------------------------------------------------------------

    [Fact]
    public async Task CalcularTotal_ConDetalles_RetornaTotalCorrecto()
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();

        // Crear via service para que CalcularTotales se ejecute
        // 5 unidades x $20 = $100 con IVA incluido; Total = $100 (no se suma IVA)
        var orden = await _service.CreateAsync(new OrdenCompra
        {
            Numero = "OC-CALC-0001",
            ProveedorId = proveedor.Id,
            Estado = EstadoOrdenCompra.Borrador,
            FechaEmision = DateTime.UtcNow,
            Detalles = new List<OrdenCompraDetalle>
            {
                new() { ProductoId = producto.Id, Cantidad = 5, PrecioUnitario = 20m }
            }
        });

        // CalcularTotalOrdenAsync retorna orden.Total — el valor persiste en CreateAsync
        Assert.Equal(100m, orden.Total);

        // Verificar también via el método público (re-lee de BD)
        // Detach para forzar lectura real desde BD
        _context.ChangeTracker.Clear();
        var total = await _service.CalcularTotalOrdenAsync(orden.Id);
        Assert.Equal(100m, total);
    }

    [Fact]
    public async Task CalcularTotal_OrdenNoExiste_RetornaCero()
    {
        var total = await _service.CalcularTotalOrdenAsync(99999);
        Assert.Equal(0m, total);
    }

    // -------------------------------------------------------------------------
    // RecepcionarAsync
    // -------------------------------------------------------------------------

    [Fact]
    public async Task Recepcionar_DosProductos_CompletarSoloUno_NoCierraLaOrden_YLaSegundaRecepcionLaCierra()
    {
        // Antes se cerraba como Recibida al completar un producto y dejar el otro en cero: la mercaderia pendiente no se
        // podia ingresar nunca (una orden Recibida ya no admite recepciones).
        var proveedor = await SeedProveedorAsync();
        var p1 = await SeedProductoAsync(stockInicial: 0m);
        var p2 = await SeedProductoAsync(stockInicial: 0m);
        var orden = await SeedOrdenAsync(proveedor.Id, p1.Id, cantidad: 5, estado: EstadoOrdenCompra.Confirmada);
        _context.Set<OrdenCompraDetalle>().Add(new OrdenCompraDetalle
        {
            OrdenCompraId = orden.Id, ProductoId = p2.Id, Cantidad = 3, PrecioUnitario = 100m, Subtotal = 300m, CantidadRecibida = 0
        });
        await _context.SaveChangesAsync();
        await _context.Entry(orden).ReloadAsync();
        var detalles = await _context.Set<OrdenCompraDetalle>().Where(d => d.OrdenCompraId == orden.Id).OrderBy(d => d.Id).ToListAsync();

        var primera = await _service.RecepcionarAsync(orden.Id, orden.RowVersion, new List<RecepcionDetalleViewModel>
        {
            new() { DetalleId = detalles[0].Id, ProductoId = p1.Id, CantidadARecepcionar = 5 }
        });

        Assert.Equal(EstadoOrdenCompra.EnTransito, primera.Estado);
        Assert.Null(primera.FechaRecepcion);

        var segunda = await _service.RecepcionarAsync(orden.Id, primera.RowVersion, new List<RecepcionDetalleViewModel>
        {
            new() { DetalleId = detalles[1].Id, ProductoId = p2.Id, CantidadARecepcionar = 3 }
        });

        Assert.Equal(EstadoOrdenCompra.Recibida, segunda.Estado);
        Assert.NotNull(segunda.FechaRecepcion);
        Assert.Equal(5m, (await _context.Set<Producto>().AsNoTracking().FirstAsync(p => p.Id == p1.Id)).StockActual);
        Assert.Equal(3m, (await _context.Set<Producto>().AsNoTracking().FirstAsync(p => p.Id == p2.Id)).StockActual);
    }

    [Fact]
    public async Task Recepcionar_SinNingunaCantidad_SeRechaza_YNoCierraLaOrden()
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync(stockInicial: 0m);
        var orden = await SeedOrdenAsync(proveedor.Id, producto.Id, cantidad: 4, estado: EstadoOrdenCompra.Confirmada);
        var detalle = await _context.Set<OrdenCompraDetalle>().FirstAsync(d => d.OrdenCompraId == orden.Id);

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.RecepcionarAsync(orden.Id, orden.RowVersion,
            new List<RecepcionDetalleViewModel> { new() { DetalleId = detalle.Id, ProductoId = producto.Id, CantidadARecepcionar = 0 } }));

        var ordenBd = await _context.Set<OrdenCompra>().AsNoTracking().FirstAsync(o => o.Id == orden.Id);
        Assert.Equal(EstadoOrdenCompra.Confirmada, ordenBd.Estado);
        Assert.Null(ordenBd.FechaRecepcion);
    }

    [Fact]
    public async Task Recepcionar_OrdenConfirmada_TotalRecibido_EstadoRecibida()
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync(stockInicial: 0m);
        var orden = await SeedOrdenAsync(proveedor.Id, producto.Id,
            cantidad: 10, estado: EstadoOrdenCompra.Confirmada);

        var detalle = await _context.Set<OrdenCompraDetalle>()
            .FirstAsync(d => d.OrdenCompraId == orden.Id);

        var recepcion = new List<RecepcionDetalleViewModel>
        {
            new() { DetalleId = detalle.Id, ProductoId = producto.Id, CantidadARecepcionar = 10 }
        };

        var ordenActualizada = await _service.RecepcionarAsync(orden.Id, orden.RowVersion, recepcion);

        Assert.Equal(EstadoOrdenCompra.Recibida, ordenActualizada.Estado);
        Assert.NotNull(ordenActualizada.FechaRecepcion);

        var stockBd = (await _context.Set<Producto>().FirstAsync(p => p.Id == producto.Id)).StockActual;
        Assert.Equal(10m, stockBd);

        var movimiento = await _context.Set<MovimientoStock>()
            .AsNoTracking()
            .SingleAsync(m => m.OrdenCompraId == orden.Id && m.ProductoId == producto.Id);
        Assert.Equal(100m, movimiento.CostoUnitarioAlMomento);
        Assert.Equal(1_000m, movimiento.CostoTotalAlMomento);
        Assert.Equal("OrdenCompraDetalle", movimiento.FuenteCosto);
    }

    [Fact]
    public async Task Recepcionar_RecepcionParcial_EstadoEnTransito()
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync(stockInicial: 0m);
        var orden = await SeedOrdenAsync(proveedor.Id, producto.Id,
            cantidad: 10, estado: EstadoOrdenCompra.Confirmada);

        var detalle = await _context.Set<OrdenCompraDetalle>()
            .FirstAsync(d => d.OrdenCompraId == orden.Id);

        var recepcion = new List<RecepcionDetalleViewModel>
        {
            new() { DetalleId = detalle.Id, ProductoId = producto.Id, CantidadARecepcionar = 6 }
        };

        var ordenActualizada = await _service.RecepcionarAsync(orden.Id, orden.RowVersion, recepcion);

        Assert.Equal(EstadoOrdenCompra.EnTransito, ordenActualizada.Estado);

        var stockBd = (await _context.Set<Producto>().FirstAsync(p => p.Id == producto.Id)).StockActual;
        Assert.Equal(6m, stockBd);
    }

    [Fact]
    public async Task Recepcionar_EstadoBorrador_LanzaExcepcion()
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();
        var orden = await SeedOrdenAsync(proveedor.Id, producto.Id,
            estado: EstadoOrdenCompra.Borrador); // estado inválido

        var detalle = await _context.Set<OrdenCompraDetalle>()
            .FirstAsync(d => d.OrdenCompraId == orden.Id);

        var recepcion = new List<RecepcionDetalleViewModel>
        {
            new() { DetalleId = detalle.Id, ProductoId = producto.Id, CantidadARecepcionar = 5 }
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.RecepcionarAsync(orden.Id, orden.RowVersion, recepcion));
    }

    [Fact]
    public async Task Recepcionar_CantidadSuperaSolicitada_LanzaExcepcion()
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();
        var orden = await SeedOrdenAsync(proveedor.Id, producto.Id,
            cantidad: 5, estado: EstadoOrdenCompra.Confirmada);

        var detalle = await _context.Set<OrdenCompraDetalle>()
            .FirstAsync(d => d.OrdenCompraId == orden.Id);

        var recepcion = new List<RecepcionDetalleViewModel>
        {
            new() { DetalleId = detalle.Id, ProductoId = producto.Id, CantidadARecepcionar = 6 } // excede 5
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.RecepcionarAsync(orden.Id, orden.RowVersion, recepcion));
    }

    [Fact]
    public async Task Recepcionar_RowVersionNulo_LanzaExcepcion()
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();
        var orden = await SeedOrdenAsync(proveedor.Id, producto.Id,
            estado: EstadoOrdenCompra.Confirmada);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.RecepcionarAsync(orden.Id, Array.Empty<byte>(), new List<RecepcionDetalleViewModel>()));
    }

    [Fact]
    public async Task Recepcionar_OrdenNoExiste_LanzaExcepcion()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.RecepcionarAsync(99999, new byte[8], new List<RecepcionDetalleViewModel>()));
    }

    // =========================================================================
    // GetAllAsync
    // =========================================================================

    [Fact]
    public async Task GetAll_SinOrdenes_RetornaVacio()
    {
        var resultado = await _service.GetAllAsync();
        Assert.Empty(resultado);
    }

    [Fact]
    public async Task GetAll_ConOrdenes_DevuelveTodas()
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();
        await SeedOrdenAsync(proveedor.Id, producto.Id);
        await SeedOrdenAsync(proveedor.Id, producto.Id);

        var resultado = await _service.GetAllAsync();

        Assert.Equal(2, resultado.Count());
    }

    // =========================================================================
    // GetByIdAsync
    // =========================================================================

    [Fact]
    public async Task GetById_OrdenExistente_RetornaOrden()
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();
        var orden = await SeedOrdenAsync(proveedor.Id, producto.Id);

        var resultado = await _service.GetByIdAsync(orden.Id);

        Assert.NotNull(resultado);
        Assert.Equal(orden.Id, resultado!.Id);
    }

    [Fact]
    public async Task GetById_OrdenInexistente_RetornaNull()
    {
        var resultado = await _service.GetByIdAsync(99999);
        Assert.Null(resultado);
    }

    // =========================================================================
    // DeleteAsync
    // =========================================================================

    [Fact]
    public async Task Delete_OrdenEnBorrador_RetornaTrue()
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();
        var orden = await SeedOrdenAsync(proveedor.Id, producto.Id, estado: EstadoOrdenCompra.Borrador);

        var resultado = await _service.DeleteAsync(orden.Id);

        Assert.True(resultado);
        var ordenBd = await _context.OrdenesCompra.IgnoreQueryFilters().FirstAsync(o => o.Id == orden.Id);
        Assert.True(ordenBd.IsDeleted);
    }

    [Fact]
    public async Task Delete_OrdenRecibida_LanzaExcepcion()
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();
        var orden = await SeedOrdenAsync(proveedor.Id, producto.Id, estado: EstadoOrdenCompra.Recibida);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.DeleteAsync(orden.Id));
    }

    [Fact]
    public async Task Delete_OrdenInexistente_RetornaFalse()
    {
        var resultado = await _service.DeleteAsync(99999);
        Assert.False(resultado);
    }

    // =========================================================================
    // UpdateAsync
    // =========================================================================

    [Fact]
    public async Task Update_SinRowVersion_LanzaExcepcion()
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();
        var orden = await SeedOrdenAsync(proveedor.Id, producto.Id);

        orden.RowVersion = null!;
        orden.Detalles ??= new List<OrdenCompraDetalle>();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.UpdateAsync(orden));
    }

    [Fact]
    public async Task Update_HappyPath_ActualizaObservaciones()
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();
        var orden = await SeedOrdenAsync(proveedor.Id, producto.Id);

        orden.Observaciones = "Actualizado";
        orden.Detalles ??= new List<OrdenCompraDetalle>();

        var resultado = await _service.UpdateAsync(orden);

        Assert.Equal("Actualizado", resultado.Observaciones);
    }

    // =========================================================================
    // Transacción del guardado (el candado del proveedor se prueba en SQL Server: BajaProveedorYOrdenMlSqlServerTests)
    // =========================================================================

    [Fact]
    public async Task Guardar_DentroDeLaTransaccionDelLlamador_NoLaConfirma()
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();
        var existente = await SeedOrdenAsync(proveedor.Id, producto.Id);
        var numero = existente.Numero;

        await using (var ambiente = await _context.Database.BeginTransactionAsync())
        {
            await _service.CreateAsync(DatosDeOrden(proveedor.Id, producto.Id));
            await _service.UpdateAsync(DatosDeOrden(proveedor.Id, producto.Id, existente));

            Assert.Same(ambiente, _context.Database.CurrentTransaction);
            await ambiente.RollbackAsync();
        }

        _context.ChangeTracker.Clear();
        Assert.Equal(numero, (await _context.OrdenesCompra.SingleAsync()).Numero);
    }

    [Fact]
    public async Task Guardar_ProveedorDadoDeBaja_SeRechaza_SinEscribirNiDejarTransaccionAbierta()
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();
        var existente = await SeedOrdenAsync((await SeedProveedorAsync()).Id, producto.Id);
        proveedor.IsDeleted = true;
        await _context.SaveChangesAsync();

        var alta = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CreateAsync(DatosDeOrden(proveedor.Id, producto.Id)));
        var edicion = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.UpdateAsync(DatosDeOrden(proveedor.Id, producto.Id, existente)));

        Assert.Equal(("El proveedor especificado no existe", "El proveedor especificado no existe"), (alta.Message, edicion.Message));
        Assert.Null(_context.Database.CurrentTransaction);
        await _context.SaveChangesAsync();
        Assert.Equal(existente.Numero, (await _context.OrdenesCompra.AsNoTracking().SingleAsync()).Numero);
    }

    private static OrdenCompra DatosDeOrden(int proveedorId, int productoId, OrdenCompra? existente = null) => new()
    {
        Id = existente?.Id ?? 0, RowVersion = existente?.RowVersion!, Numero = "OC-" + Guid.NewGuid().ToString("N")[..8], ProveedorId = proveedorId,
        Estado = EstadoOrdenCompra.Borrador, FechaEmision = DateTime.UtcNow, Detalles = [new() { ProductoId = productoId, Cantidad = 1, PrecioUnitario = 10m }]
    };

    // =========================================================================
    // GetByProveedorIdAsync
    // =========================================================================

    [Fact]
    public async Task GetByProveedor_FiltraPorProveedor()
    {
        var p1 = await SeedProveedorAsync();
        var p2 = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();
        await SeedOrdenAsync(p1.Id, producto.Id);
        await SeedOrdenAsync(p2.Id, producto.Id);

        var resultado = await _service.GetByProveedorIdAsync(p1.Id);

        Assert.Single(resultado);
        Assert.All(resultado, o => Assert.Equal(p1.Id, o.ProveedorId));
    }

    // =========================================================================
    // SearchAsync
    // =========================================================================

    [Fact]
    public async Task Search_PorEstado_FiltraCorrectamente()
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();
        await SeedOrdenAsync(proveedor.Id, producto.Id, estado: EstadoOrdenCompra.Borrador);
        await SeedOrdenAsync(proveedor.Id, producto.Id, estado: EstadoOrdenCompra.Confirmada);

        var resultado = await _service.SearchAsync(new OrdenCompraFilterViewModel { Estado = EstadoOrdenCompra.Borrador });

        Assert.Single(resultado.Items);
        Assert.All(resultado.Items, o => Assert.Equal(EstadoOrdenCompra.Borrador, o.Estado));
    }

    [Fact]
    public async Task Search_SinFiltros_DevuelveTodasLasOrdenes()
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();
        await SeedOrdenAsync(proveedor.Id, producto.Id);
        await SeedOrdenAsync(proveedor.Id, producto.Id);

        var resultado = await _service.SearchAsync();

        Assert.Equal(2, resultado.Items.Count);
        Assert.Equal(2, resultado.Total);
    }

    [Fact]
    public async Task Search_PorMarca_DevuelveSoloOrdenesConProductosDeEsaMarca()
    {
        var proveedor = await SeedProveedorAsync();
        var productoA = await SeedProductoAsync();
        var productoB = await SeedProductoAsync();
        var ordenA = await SeedOrdenAsync(proveedor.Id, productoA.Id);
        await SeedOrdenAsync(proveedor.Id, productoB.Id);

        var resultado = (await _service.SearchAsync(new OrdenCompraFilterViewModel { MarcaId = productoA.MarcaId })).Items;

        Assert.Single(resultado);
        Assert.Equal(ordenA.Id, resultado[0].Id);
    }

    [Fact]
    public async Task Search_PorProducto_BuscaPorNombreOCodigo()
    {
        var proveedor = await SeedProveedorAsync();
        var productoA = await SeedProductoAsync();
        var productoB = await SeedProductoAsync();
        var ordenA = await SeedOrdenAsync(proveedor.Id, productoA.Id);
        await SeedOrdenAsync(proveedor.Id, productoB.Id);

        var porNombre = (await _service.SearchAsync(new OrdenCompraFilterViewModel { ProductoTerm = productoA.Nombre })).Items;
        var porCodigo = (await _service.SearchAsync(new OrdenCompraFilterViewModel { ProductoTerm = productoA.Codigo })).Items;

        Assert.Equal(ordenA.Id, Assert.Single(porNombre).Id);
        Assert.Equal(ordenA.Id, Assert.Single(porCodigo).Id);
    }

    // D8 y D2: el listado va de a 25, los conteos de los filtros rápidos no dependen de la vista elegida y el total suma
    // todo lo filtrado (no solo la página) sin las canceladas.
    [Fact]
    public async Task Search_PaginaDeA25_ConConteosYTotalSinCanceladas()
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();
        var estados = Enumerable.Repeat(EstadoOrdenCompra.Borrador, 26)
            .Concat([EstadoOrdenCompra.Enviada, EstadoOrdenCompra.Confirmada, EstadoOrdenCompra.EnTransito,
                     EstadoOrdenCompra.Recibida, EstadoOrdenCompra.Cancelada, EstadoOrdenCompra.Cancelada])
            .ToList();
        for (var i = 0; i < estados.Count; i++)
        {
            _context.Set<OrdenCompra>().Add(new OrdenCompra
            {
                Numero = $"OC-PAG-{i:D3}", ProveedorId = proveedor.Id, Estado = estados[i],
                FechaEmision = DateTime.UtcNow.AddMinutes(-i), Total = 100m,
                Detalles = [new() { ProductoId = producto.Id, Cantidad = 1, PrecioUnitario = 100m, Subtotal = 100m }]
            });
        }
        await _context.SaveChangesAsync();

        var primera = await _service.SearchAsync();
        var segunda = await _service.SearchAsync(new OrdenCompraFilterViewModel { PageNumber = 2 });
        var fueraDeRango = await _service.SearchAsync(new OrdenCompraFilterViewModel { PageNumber = 99 });
        var esperando = await _service.SearchAsync(new OrdenCompraFilterViewModel { Vista = VistaOrdenesCompra.Esperando });
        var canceladas = await _service.SearchAsync(new OrdenCompraFilterViewModel { Vista = VistaOrdenesCompra.Canceladas });

        Assert.Equal(OrdenCompraService.TamanoPaginaListado, primera.Items.Count);
        Assert.Equal(32, primera.Total);
        Assert.Equal(7, segunda.Items.Count);
        Assert.Equal(2, fueraDeRango.Pagina);
        Assert.Equal("OC-PAG-000", primera.Items[0].Numero); // la más nueva primero
        // La recibida no tiene comprobante: cuenta «Para facturar» (OC-01).
        Assert.Equal(new ConteosOrdenesCompra(32, 26, 3, 1, 2, ParaFacturar: 1), primera.Conteos);
        Assert.Equal(primera.Conteos, esperando.Conteos);
        Assert.Equal(30 * 100m, primera.TotalSinCanceladas);
        Assert.Equal(3, esperando.Total);
        Assert.Equal(300m, esperando.TotalSinCanceladas);
        Assert.Equal(0m, canceladas.TotalSinCanceladas);
    }

    // -------------------------------------------------------------------------
    // UpdateAsync (edición de órdenes)
    // -------------------------------------------------------------------------

    [Fact]
    public async Task Update_Borrador_ActualizaDetallesTotalesYConservaEstado()
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();
        var otroProducto = await SeedProductoAsync();
        var orden = await SeedOrdenAsync(proveedor.Id, producto.Id, cantidad: 10, precioUnitario: 100m);
        var detalleId = orden.Detalles.Single().Id;

        var resultado = await _service.UpdateAsync(new OrdenCompra
        {
            Id = orden.Id,
            RowVersion = orden.RowVersion,
            Numero = orden.Numero,
            ProveedorId = proveedor.Id,
            FechaEmision = orden.FechaEmision,
            Estado = EstadoOrdenCompra.Recibida, // el formulario no puede cambiar el estado
            Observaciones = "editada",
            Detalles = new List<OrdenCompraDetalle>
            {
                new() { Id = detalleId, ProductoId = producto.Id, Cantidad = 20, PrecioUnitario = 50m },
                new() { ProductoId = otroProducto.Id, Cantidad = 2, PrecioUnitario = 10m }
            }
        });

        Assert.Equal(EstadoOrdenCompra.Borrador, resultado.Estado);
        Assert.Equal("editada", resultado.Observaciones);
        Assert.Equal(1020m, resultado.Total); // 20 x 50 + 2 x 10
        Assert.Equal(2, resultado.Detalles.Count(d => !d.IsDeleted));
        Assert.Equal(20, resultado.Detalles.Single(d => d.Id == detalleId).Cantidad);
    }

    [Fact]
    public async Task Update_QuitarProducto_LoMarcaComoEliminado()
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();
        var otroProducto = await SeedProductoAsync();
        var orden = await SeedOrdenAsync(proveedor.Id, producto.Id, estado: EstadoOrdenCompra.Enviada);
        var detalleOriginalId = orden.Detalles.Single().Id;

        var resultado = await _service.UpdateAsync(new OrdenCompra
        {
            Id = orden.Id,
            RowVersion = orden.RowVersion,
            Numero = orden.Numero,
            ProveedorId = proveedor.Id,
            FechaEmision = orden.FechaEmision,
            Detalles = new List<OrdenCompraDetalle>
            {
                new() { ProductoId = otroProducto.Id, Cantidad = 1, PrecioUnitario = 10m }
            }
        });

        Assert.Equal(EstadoOrdenCompra.Enviada, resultado.Estado);
        Assert.True(resultado.Detalles.Single(d => d.Id == detalleOriginalId).IsDeleted);
        Assert.Equal(10m, resultado.Total);
    }

    [Theory]
    [InlineData(EstadoOrdenCompra.Confirmada)]
    [InlineData(EstadoOrdenCompra.EnTransito)]
    [InlineData(EstadoOrdenCompra.Recibida)]
    [InlineData(EstadoOrdenCompra.Cancelada)]
    public async Task Update_EstadoNoEditable_LanzaExcepcion(EstadoOrdenCompra estado)
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();
        var orden = await SeedOrdenAsync(proveedor.Id, producto.Id, estado: estado);

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.UpdateAsync(new OrdenCompra
        {
            Id = orden.Id,
            RowVersion = orden.RowVersion,
            Numero = orden.Numero,
            ProveedorId = proveedor.Id,
            FechaEmision = orden.FechaEmision,
            Detalles = new List<OrdenCompraDetalle>
            {
                new() { ProductoId = producto.Id, Cantidad = 1, PrecioUnitario = 10m }
            }
        }));
    }

    [Fact]
    public async Task Update_SinDetalles_LanzaExcepcion()
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();
        var orden = await SeedOrdenAsync(proveedor.Id, producto.Id);

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.UpdateAsync(new OrdenCompra
        {
            Id = orden.Id,
            RowVersion = orden.RowVersion,
            Numero = orden.Numero,
            ProveedorId = proveedor.Id,
            FechaEmision = orden.FechaEmision,
            Detalles = new List<OrdenCompraDetalle>()
        }));
    }

    [Fact]
    public async Task Update_NumeroDeOtraOrden_LanzaExcepcion()
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();
        var ordenA = await SeedOrdenAsync(proveedor.Id, producto.Id);
        var ordenB = await SeedOrdenAsync(proveedor.Id, producto.Id);

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.UpdateAsync(new OrdenCompra
        {
            Id = ordenB.Id,
            RowVersion = ordenB.RowVersion,
            Numero = ordenA.Numero,
            ProveedorId = proveedor.Id,
            FechaEmision = ordenB.FechaEmision,
            Detalles = new List<OrdenCompraDetalle>
            {
                new() { ProductoId = producto.Id, Cantidad = 1, PrecioUnitario = 10m }
            }
        }));
    }

    // =========================================================================
    // Backlog de la auditoria QA: COM-S-006 (alta de OC con estado/recepcion/importes manipulados)
    // =========================================================================

    private static OrdenCompra NuevaOrden(int proveedorId, int productoId, EstadoOrdenCompra estado = EstadoOrdenCompra.Borrador,
        int cantidad = 5, decimal precio = 100m, decimal descuento = 0m, int cantidadRecibida = 0) => new()
    {
        Numero = $"OC-{DateTime.UtcNow.Year}-{Guid.NewGuid().ToString("N")[..6]}",
        ProveedorId = proveedorId,
        Estado = estado,
        FechaEmision = DateTime.UtcNow,
        Descuento = descuento,
        Detalles = new List<OrdenCompraDetalle>
        {
            new() { ProductoId = productoId, Cantidad = cantidad, PrecioUnitario = precio, CantidadRecibida = cantidadRecibida }
        }
    };

    // D3: una orden nueva nace en Borrador o Enviada; confirmarla, ponerla en tránsito, recibirla o cancelarla se hace después.
    [Theory]
    [InlineData(EstadoOrdenCompra.Confirmada)]
    [InlineData(EstadoOrdenCompra.EnTransito)]
    [InlineData(EstadoOrdenCompra.Recibida)]
    [InlineData(EstadoOrdenCompra.Cancelada)]
    public async Task Create_EstadoInicialQueSoloSeAlcanzaPorElCircuito_Rechaza(EstadoOrdenCompra estado)
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.CreateAsync(NuevaOrden(proveedor.Id, producto.Id, estado)));

        Assert.Empty(await _context.Set<OrdenCompra>().ToListAsync());
    }

    [Theory]
    [InlineData(EstadoOrdenCompra.Borrador)]
    [InlineData(EstadoOrdenCompra.Enviada)]
    public async Task Create_EstadosInicialesQueOfreceElFormulario_SePermiten(EstadoOrdenCompra estado)
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();

        var creada = await _service.CreateAsync(NuevaOrden(proveedor.Id, producto.Id, estado));

        Assert.Equal(estado, creada.Estado);
    }

    [Fact]
    public async Task Create_CantidadRecibidaYFechaRecepcionDelCliente_SeIgnoran()
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();
        var orden = NuevaOrden(proveedor.Id, producto.Id, cantidadRecibida: 5);
        orden.FechaRecepcion = DateTime.UtcNow;

        var creada = await _service.CreateAsync(orden);

        var bd = await _context.Set<OrdenCompra>().Include(o => o.Detalles).AsNoTracking().FirstAsync(o => o.Id == creada.Id);
        Assert.Null(bd.FechaRecepcion);
        Assert.All(bd.Detalles, d => Assert.Equal(0, d.CantidadRecibida));
    }

    [Theory]
    [InlineData(0, 100, 0)]
    [InlineData(-3, 100, 0)]
    [InlineData(5, -100, 0)]
    [InlineData(5, 100, -500)]
    [InlineData(5, 100, 501)]
    public async Task Create_CantidadPrecioODescuentoIncoherentes_Rechaza(int cantidad, decimal precio, decimal descuento)
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.CreateAsync(NuevaOrden(proveedor.Id, producto.Id, cantidad: cantidad, precio: precio, descuento: descuento)));

        Assert.Empty(await _context.Set<OrdenCompra>().ToListAsync());
    }

    [Fact]
    public async Task Create_DescuentoIgualAlSubtotal_Permite_YElTotalEsCero()
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();

        var creada = await _service.CreateAsync(NuevaOrden(proveedor.Id, producto.Id, cantidad: 5, precio: 100m, descuento: 500m));

        Assert.Equal(0m, creada.Total);
    }

    [Fact]
    public async Task Update_DetalleNuevoConCantidadRecibida_SeIgnora()
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();
        var otro = await SeedProductoAsync();
        var orden = await SeedOrdenAsync(proveedor.Id, producto.Id);
        var detalleExistente = orden.Detalles!.Single();

        // Entidad entrante separada de la rastreada, como la que arma el controller desde el ViewModel.
        var entrante = new OrdenCompra
        {
            Id = orden.Id, RowVersion = orden.RowVersion, Numero = orden.Numero, ProveedorId = proveedor.Id,
            Estado = orden.Estado, FechaEmision = orden.FechaEmision,
            Detalles = new List<OrdenCompraDetalle>
            {
                new() { Id = detalleExistente.Id, ProductoId = producto.Id, Cantidad = 10, PrecioUnitario = 100m },
                new() { ProductoId = otro.Id, Cantidad = 3, PrecioUnitario = 10m, CantidadRecibida = 3 }
            }
        };

        await _service.UpdateAsync(entrante);

        var detalles = await _context.Set<OrdenCompraDetalle>().AsNoTracking().Where(d => d.OrdenCompraId == orden.Id).ToListAsync();
        Assert.Equal(2, detalles.Count);
        Assert.All(detalles, d => Assert.Equal(0, d.CantidadRecibida));
    }

    [Fact]
    public async Task Update_DescuentoNegativoOCantidadNoPositiva_Rechaza()
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();
        var orden = await SeedOrdenAsync(proveedor.Id, producto.Id);
        orden.Descuento = -100m;

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.UpdateAsync(orden));

        orden.Descuento = 0m;
        orden.Detalles!.First().Cantidad = 0;
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.UpdateAsync(orden));
    }

    // -------------------------------------------------------------------------
    // H9-M6: cancelación / baja de una orden con recepción parcial
    // -------------------------------------------------------------------------

    [Fact]
    public async Task Cancelar_ConRecepcionParcial_ConservaStockYMovimientos()
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();
        var orden = await SeedOrdenAsync(proveedor.Id, producto.Id, cantidad: 10, estado: EstadoOrdenCompra.Confirmada);
        var detalleId = orden.Detalles.Single().Id;
        await _service.RecepcionarAsync(orden.Id, orden.RowVersion,
            new List<RecepcionDetalleViewModel> { new() { DetalleId = detalleId, CantidadARecepcionar = 4 } });

        Assert.True(await _service.CambiarEstadoAsync(orden.Id, EstadoOrdenCompra.Cancelada));

        _context.ChangeTracker.Clear();
        var final = await _context.OrdenesCompra.Include(o => o.Detalles).SingleAsync(o => o.Id == orden.Id);
        Assert.Equal(EstadoOrdenCompra.Cancelada, final.Estado);
        Assert.Equal(4, final.Detalles.Single().CantidadRecibida);
        Assert.Null(final.FechaRecepcion);
        Assert.Equal(4m, (await _context.Productos.SingleAsync(p => p.Id == producto.Id)).StockActual);
        Assert.Single(await _context.MovimientosStock.Where(m => m.OrdenCompraId == orden.Id).ToListAsync());
        // Cancelada es terminal: no admite nuevas recepciones.
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.RecepcionarAsync(orden.Id, final.RowVersion,
            new List<RecepcionDetalleViewModel> { new() { DetalleId = detalleId, CantidadARecepcionar = 1 } }));
    }

    // B-2 (P-41): ahora la rechaza primero la regla «solo Borrador» (antes, el control de la mercadería recepcionada). El número
    // sigue sin liberarse.
    [Fact]
    public async Task Eliminar_OrdenCanceladaConRecepcionParcial_SeRechazaYElNumeroNoSeLibera()
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();
        var orden = await SeedOrdenAsync(proveedor.Id, producto.Id, cantidad: 10, estado: EstadoOrdenCompra.Confirmada);
        await _service.RecepcionarAsync(orden.Id, orden.RowVersion,
            new List<RecepcionDetalleViewModel> { new() { DetalleId = orden.Detalles.Single().Id, CantidadARecepcionar = 4 } });
        await _service.CambiarEstadoAsync(orden.Id, EstadoOrdenCompra.Cancelada);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.DeleteAsync(orden.Id));
        Assert.Contains("solo se eliminan las órdenes en Borrador", ex.Message);

        Assert.True(await _service.NumeroOrdenExisteAsync(orden.Numero));
    }

    // B-2 (P-41): antes una cancelada sin recepción se podía eliminar. Ahora solo se elimina un borrador, lo mismo que ofrece la
    // pantalla; la cancelada queda en el historial.
    [Fact]
    public async Task Eliminar_OrdenCanceladaSinRecepcion_SeRechaza_QuedaEnElHistorial()
    {
        var proveedor = await SeedProveedorAsync();
        var producto = await SeedProductoAsync();
        var orden = await SeedOrdenAsync(proveedor.Id, producto.Id, estado: EstadoOrdenCompra.Borrador);
        await _service.CambiarEstadoAsync(orden.Id, EstadoOrdenCompra.Cancelada);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.DeleteAsync(orden.Id));

        Assert.Equal($"La orden {orden.Numero} está Cancelada: solo se eliminan las órdenes en Borrador. Queda en el historial.", ex.Message);
        Assert.True(await _service.NumeroOrdenExisteAsync(orden.Numero));
    }
}
