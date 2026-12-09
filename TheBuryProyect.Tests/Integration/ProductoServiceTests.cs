using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Tests de integración para ProductoService.
/// Cubren CreateAsync (código único, crea MovimientoStock si stock inicial > 0,
/// validaciones), UpdateAsync (RowVersion, código duplicado, registra historial
/// si precios cambian, no modifica StockActual), DeleteAsync (soft-delete),
/// ActualizarStockAsync (entrada/salida/cero/stock insuficiente),
/// ExistsCodigoAsync y GetProductosConStockBajoAsync.
/// </summary>
public class ProductoServiceTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly AppDbContext _context;
    private readonly ProductoService _service;

    public ProductoServiceTests()
    {
        _connection = new SqliteConnection($"DataSource={Guid.NewGuid():N};Mode=Memory;Cache=Shared");
        _connection.Open();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;

        _context = new AppDbContext(options);
        _context.Database.EnsureCreated();

        _service = new ProductoService(
            _context,
            NullLogger<ProductoService>.Instance,
            new StubPrecioHistoricoServiceProd(),
            new StubCurrentUserServiceProd(),
            new PrecioVigenteResolver(_context));
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    // -------------------------------------------------------------------------
    // Helpers
    // -------------------------------------------------------------------------

    private async Task<(Categoria cat, Marca marca)> SeedCategoriaMarcaAsync()
    {
        var codigo = Guid.NewGuid().ToString("N")[..8];
        var cat = new Categoria { Codigo = codigo, Nombre = "Cat-" + codigo, Activo = true };
        var marca = new Marca { Codigo = codigo, Nombre = "Marca-" + codigo, Activo = true };
        _context.Categorias.Add(cat);
        _context.Marcas.Add(marca);
        await _context.SaveChangesAsync();
        return (cat, marca);
    }

    private async Task<Producto> SeedProductoAsync(
        decimal stockActual = 10m,
        decimal stockMinimo = 5m,
        decimal precioCompra = 10m,
        decimal precioVenta = 50m)
    {
        var (cat, marca) = await SeedCategoriaMarcaAsync();
        var codigo = Guid.NewGuid().ToString("N")[..8];
        var producto = new Producto
        {
            Codigo = codigo,
            Nombre = "Prod-" + codigo,
            CategoriaId = cat.Id,
            MarcaId = marca.Id,
            PrecioCompra = precioCompra,
            PrecioVenta = precioVenta,
            PorcentajeIVA = 21m,
            StockActual = stockActual,
            StockMinimo = stockMinimo,
            Activo = true
        };
        _context.Productos.Add(producto);
        await _context.SaveChangesAsync();
        await _context.Entry(producto).ReloadAsync();
        return producto;
    }

    private async Task<ListaPrecio> SeedListaAsync(bool esPredeterminada = true)
    {
        var codigo = Guid.NewGuid().ToString("N")[..8];
        var lista = new ListaPrecio
        {
            Codigo = codigo,
            Nombre = "Lista-" + codigo,
            Tipo = TipoListaPrecio.Contado,
            Activa = true,
            EsPredeterminada = esPredeterminada,
            Orden = 1
        };

        _context.ListasPrecios.Add(lista);
        await _context.SaveChangesAsync();
        return lista;
    }

    private async Task<ProductoPrecioLista> SeedPrecioListaAsync(
        int productoId,
        int listaId,
        decimal precio,
        decimal costo)
    {
        var precioLista = new ProductoPrecioLista
        {
            ProductoId = productoId,
            ListaId = listaId,
            Precio = precio,
            Costo = costo,
            MargenValor = precio - costo,
            MargenPorcentaje = costo > 0 ? ((precio - costo) / costo) * 100 : 0,
            VigenciaDesde = DateTime.UtcNow.AddDays(-1),
            EsVigente = true,
            EsManual = true,
            CreadoPor = "test"
        };

        _context.ProductosPrecios.Add(precioLista);
        await _context.SaveChangesAsync();
        return precioLista;
    }

    private async Task<AlicuotaIVA> SeedAlicuotaIVAAsync(decimal porcentaje, bool activa = true)
    {
        var code = Guid.NewGuid().ToString("N")[..8];
        var alicuota = new AlicuotaIVA
        {
            Codigo = "IVA" + code,
            Nombre = $"IVA {porcentaje}",
            Porcentaje = porcentaje,
            Activa = activa,
            IsDeleted = false
        };

        _context.AlicuotasIVA.Add(alicuota);
        await _context.SaveChangesAsync();
        return alicuota;
    }

    private ProductoService BuildServiceConResolver()
    {
        return new ProductoService(
            _context,
            NullLogger<ProductoService>.Instance,
            new StubPrecioHistoricoServiceProd(),
            new StubCurrentUserServiceProd(),
            new PrecioVigenteResolver(_context));
    }

    private ProductoService BuildServiceConResolver(IPrecioVigenteResolver resolver)
    {
        return new ProductoService(
            _context,
            NullLogger<ProductoService>.Instance,
            new StubPrecioHistoricoServiceProd(),
            new StubCurrentUserServiceProd(),
            resolver);
    }

    private Producto BuildProducto(int categoriaId, int marcaId,
        string? codigo = null, decimal stockActual = 0m)
    {
        var cod = codigo ?? Guid.NewGuid().ToString("N")[..8];
        return new Producto
        {
            Codigo = cod,
            Nombre = "Prod-" + cod,
            CategoriaId = categoriaId,
            MarcaId = marcaId,
            PrecioCompra = 10m,
            PrecioVenta = 50m,
            PorcentajeIVA = 21m,
            StockActual = stockActual,
            StockMinimo = 5m,
            Activo = true
        };
    }

    // -------------------------------------------------------------------------
    // CreateAsync
    // -------------------------------------------------------------------------

    [Fact]
    public async Task Create_DatosValidos_Persiste()
    {
        var (cat, marca) = await SeedCategoriaMarcaAsync();
        var producto = BuildProducto(cat.Id, marca.Id);

        var resultado = await _service.CreateAsync(producto);

        Assert.True(resultado.Id > 0);
        var bd = await _context.Productos.FirstOrDefaultAsync(p => p.Id == resultado.Id);
        Assert.NotNull(bd);
    }

    [Fact]
    public async Task Create_SinAsignarPorcentajeIva_UsaDefaultDelModelo()
    {
        var (cat, marca) = await SeedCategoriaMarcaAsync();
        var codigo = Guid.NewGuid().ToString("N")[..8];
        var producto = new Producto
        {
            Codigo = codigo,
            Nombre = "Prod-" + codigo,
            CategoriaId = cat.Id,
            MarcaId = marca.Id,
            PrecioCompra = 10m,
            PrecioVenta = 121m,
            StockActual = 0m,
            StockMinimo = 5m,
            Activo = true
        };

        var resultado = await _service.CreateAsync(producto);

        _context.ChangeTracker.Clear();
        var bd = await _context.Productos.FirstAsync(p => p.Id == resultado.Id);
        Assert.Equal(21m, bd.PorcentajeIVA);
    }

    [Fact]
    public async Task Create_ConStockInicial_CreaMovimientoStock()
    {
        var (cat, marca) = await SeedCategoriaMarcaAsync();
        var producto = BuildProducto(cat.Id, marca.Id, stockActual: 15m);

        await _service.CreateAsync(producto);

        var movimiento = await _context.MovimientosStock
            .FirstOrDefaultAsync(m => m.ProductoId == producto.Id);
        Assert.NotNull(movimiento);
        Assert.Equal(TipoMovimiento.Entrada, movimiento!.Tipo);
        Assert.Equal(15m, movimiento.Cantidad);
        Assert.Equal(0m, movimiento.StockAnterior);
        Assert.Equal(15m, movimiento.StockNuevo);
    }

    [Fact]
    public async Task Create_SinStockInicial_NoCreaMovimiento()
    {
        var (cat, marca) = await SeedCategoriaMarcaAsync();
        var producto = BuildProducto(cat.Id, marca.Id, stockActual: 0m);

        await _service.CreateAsync(producto);

        var movimientos = await _context.MovimientosStock
            .Where(m => m.ProductoId == producto.Id)
            .ToListAsync();
        Assert.Empty(movimientos);
    }

    [Fact]
    public async Task Create_CodigoDuplicado_LanzaExcepcion()
    {
        var existente = await SeedProductoAsync();
        var (cat, marca) = await SeedCategoriaMarcaAsync();
        var duplicado = BuildProducto(cat.Id, marca.Id, codigo: existente.Codigo);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.CreateAsync(duplicado));
    }

    [Fact]
    public async Task Create_CodigoVacio_LanzaExcepcion()
    {
        var (cat, marca) = await SeedCategoriaMarcaAsync();
        var producto = BuildProducto(cat.Id, marca.Id);
        producto.Codigo = "  ";

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.CreateAsync(producto));
    }

    [Fact]
    public async Task Create_StockNegativo_LanzaExcepcion()
    {
        var (cat, marca) = await SeedCategoriaMarcaAsync();
        var producto = BuildProducto(cat.Id, marca.Id);
        producto.StockActual = -1m;

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.CreateAsync(producto));
    }

    [Fact]
    public async Task Create_SubcategoriaHijaDeLaCategoria_Persiste()
    {
        var (cat, marca) = await SeedCategoriaMarcaAsync();
        var codigoHija = Guid.NewGuid().ToString("N")[..8];
        var hija = new Categoria { Codigo = codigoHija, Nombre = "Sub-" + codigoHija, Activo = true, ParentId = cat.Id };
        _context.Categorias.Add(hija);
        await _context.SaveChangesAsync();

        var producto = BuildProducto(cat.Id, marca.Id);
        producto.SubcategoriaId = hija.Id;

        var resultado = await _service.CreateAsync(producto);

        Assert.Equal(hija.Id, resultado.SubcategoriaId);
    }

    [Fact]
    public async Task Create_SubcategoriaNoHijaDeLaCategoria_LanzaExcepcion()
    {
        // Dos categorías raíz sin relación entre sí: elegir una como "categoría" y la otra
        // como "subcategoría" es exactamente el bug que no distinguía ambos niveles.
        var (cat, marca) = await SeedCategoriaMarcaAsync();
        var (otraCat, _) = await SeedCategoriaMarcaAsync();

        var producto = BuildProducto(cat.Id, marca.Id);
        producto.SubcategoriaId = otraCat.Id;

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.CreateAsync(producto));
    }

    [Fact]
    public async Task Create_SubcategoriaInexistente_LanzaExcepcion()
    {
        var (cat, marca) = await SeedCategoriaMarcaAsync();
        var producto = BuildProducto(cat.Id, marca.Id);
        producto.SubcategoriaId = 999999;

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.CreateAsync(producto));
    }

    // -------------------------------------------------------------------------
    // UpdateAsync
    // -------------------------------------------------------------------------

    [Fact]
    public async Task Update_SinRowVersion_LanzaExcepcion()
    {
        var producto = await SeedProductoAsync();

        var update = new Producto
        {
            Id = producto.Id,
            Codigo = producto.Codigo,
            Nombre = "Modificado",
            CategoriaId = producto.CategoriaId,
            MarcaId = producto.MarcaId,
            PrecioCompra = producto.PrecioCompra,
            PrecioVenta = producto.PrecioVenta,
            StockActual = producto.StockActual,
            StockMinimo = producto.StockMinimo,
            Activo = true
            // RowVersion = null → debe lanzar
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.UpdateAsync(update));
    }

    [Fact]
    public async Task Update_CodigoDuplicadoDeOtroProducto_LanzaExcepcion()
    {
        var prod1 = await SeedProductoAsync();
        var prod2 = await SeedProductoAsync();

        var update = new Producto
        {
            Id = prod2.Id,
            Codigo = prod1.Codigo, // código de otro producto
            Nombre = prod2.Nombre,
            CategoriaId = prod2.CategoriaId,
            MarcaId = prod2.MarcaId,
            PrecioCompra = prod2.PrecioCompra,
            PrecioVenta = prod2.PrecioVenta,
            StockActual = prod2.StockActual,
            StockMinimo = prod2.StockMinimo,
            Activo = true,
            RowVersion = prod2.RowVersion
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.UpdateAsync(update));
    }

    [Fact]
    public async Task Update_NoModificaStockActualViaUpdate()
    {
        var producto = await SeedProductoAsync(stockActual: 10m);

        var update = new Producto
        {
            Id = producto.Id,
            Codigo = producto.Codigo,
            Nombre = producto.Nombre,
            CategoriaId = producto.CategoriaId,
            MarcaId = producto.MarcaId,
            PrecioCompra = producto.PrecioCompra,
            PrecioVenta = producto.PrecioVenta,
            StockActual = 999m, // intentamos cambiar el stock
            StockMinimo = producto.StockMinimo,
            Activo = true,
            RowVersion = producto.RowVersion
        };

        await _service.UpdateAsync(update);

        _context.ChangeTracker.Clear();
        var bd = await _context.Productos.FirstAsync(p => p.Id == producto.Id);
        Assert.Equal(10m, bd.StockActual); // no cambió
    }

    [Fact]
    public async Task Update_ConservaUnidadMedida_CuandoElFormularioNoLaEdita()
    {
        // Ninguna UI de producto edita la unidad de medida: el ViewModel no la trae y el mapeo
        // deja el default "UN". Editar un producto no debe pisar la unidad que ya tiene.
        var producto = await SeedProductoAsync();
        var seed = await _context.Productos.FirstAsync(p => p.Id == producto.Id);
        seed.UnidadMedida = "KG";
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();
        var rowVersion = (await _context.Productos.AsNoTracking().FirstAsync(p => p.Id == producto.Id)).RowVersion;

        var update = new Producto
        {
            Id = producto.Id,
            Codigo = producto.Codigo,
            Nombre = "Nombre editado",
            CategoriaId = producto.CategoriaId,
            MarcaId = producto.MarcaId,
            PrecioCompra = producto.PrecioCompra,
            PrecioVenta = producto.PrecioVenta,
            StockMinimo = producto.StockMinimo,
            Activo = true,
            RowVersion = rowVersion
        };

        await _service.UpdateAsync(update);

        _context.ChangeTracker.Clear();
        var bd = await _context.Productos.FirstAsync(p => p.Id == producto.Id);
        Assert.Equal("Nombre editado", bd.Nombre);
        Assert.Equal("KG", bd.UnidadMedida);
    }

    [Fact]
    public async Task Update_GuardaPorcentajeIVACompra_YNoLoPisaCuandoNoSeEnvia()
    {
        var producto = await SeedProductoAsync();

        async Task<Producto> Editar(decimal? ivaCompra)
        {
            _context.ChangeTracker.Clear();
            var actual = await _context.Productos.AsNoTracking().FirstAsync(p => p.Id == producto.Id);
            await _service.UpdateAsync(new Producto
            {
                Id = producto.Id,
                Codigo = producto.Codigo,
                Nombre = producto.Nombre,
                CategoriaId = producto.CategoriaId,
                MarcaId = producto.MarcaId,
                PrecioCompra = producto.PrecioCompra,
                PrecioVenta = producto.PrecioVenta,
                StockMinimo = producto.StockMinimo,
                Activo = true,
                PorcentajeIVACompra = ivaCompra,
                RowVersion = actual.RowVersion
            });
            _context.ChangeTracker.Clear();
            return await _context.Productos.AsNoTracking().FirstAsync(p => p.Id == producto.Id);
        }

        Assert.Null((await Editar(null)).PorcentajeIVACompra);
        Assert.Equal(10.5m, (await Editar(10.5m)).PorcentajeIVACompra);
        // Un flujo que no envía la alícuota (página Edit huérfana) no debe borrarla.
        Assert.Equal(10.5m, (await Editar(null)).PorcentajeIVACompra);
        Assert.Equal(0m, (await Editar(0m)).PorcentajeIVACompra);
    }

    [Fact]
    public async Task Update_NoResetea_RequiereNumeroSerie()
    {
        var (cat, marca) = await SeedCategoriaMarcaAsync();
        var producto = new Producto
        {
            Codigo = "TRAZ-" + Guid.NewGuid().ToString("N")[..6],
            Nombre = "Trazable",
            CategoriaId = cat.Id,
            MarcaId = marca.Id,
            PrecioCompra = 100m,
            PrecioVenta = 150m,
            PorcentajeIVA = 21m,
            StockActual = 5m,
            RequiereNumeroSerie = true
        };
        _context.Productos.Add(producto);
        await _context.SaveChangesAsync();

        var update = new Producto
        {
            Id = producto.Id,
            Codigo = producto.Codigo,
            Nombre = "Trazable editado",
            CategoriaId = producto.CategoriaId,
            MarcaId = producto.MarcaId,
            PrecioCompra = producto.PrecioCompra,
            PrecioVenta = producto.PrecioVenta,
            StockActual = producto.StockActual,
            RequiereNumeroSerie = false, // simula form sin checkbox
            RowVersion = producto.RowVersion
        };

        await _service.UpdateAsync(update);

        _context.ChangeTracker.Clear();
        var bd = await _context.Productos.FirstAsync(p => p.Id == producto.Id);
        Assert.True(bd.RequiereNumeroSerie); // no debe resetear
    }

    [Fact]
    public async Task Update_PreciosCambian_RegistraHistorico()
    {
        var producto = await SeedProductoAsync(precioCompra: 10m, precioVenta: 50m);

        var update = new Producto
        {
            Id = producto.Id,
            Codigo = producto.Codigo,
            Nombre = producto.Nombre,
            CategoriaId = producto.CategoriaId,
            MarcaId = producto.MarcaId,
            PrecioCompra = 15m, // cambió
            PrecioVenta = 60m,  // cambió
            StockActual = producto.StockActual,
            StockMinimo = producto.StockMinimo,
            Activo = true,
            RowVersion = producto.RowVersion
        };

        await _service.UpdateAsync(update);

        var historial = await _context.PreciosHistoricos.AsNoTracking().SingleAsync(h => h.ProductoId == producto.Id);
        Assert.Equal((10m, 15m, 50m, 60m),
            (historial.PrecioCompraAnterior, historial.PrecioCompraNuevo,
             historial.PrecioVentaAnterior, historial.PrecioVentaNuevo));
    }

    [Fact]
    public async Task Update_PreciosSinCambio_NoRegistraHistorico()
    {
        var producto = await SeedProductoAsync(precioCompra: 10m, precioVenta: 50m);

        var update = new Producto
        {
            Id = producto.Id,
            Codigo = producto.Codigo,
            Nombre = "Nombre Modificado",
            CategoriaId = producto.CategoriaId,
            MarcaId = producto.MarcaId,
            PrecioCompra = 10m, // igual
            PrecioVenta = 50m,  // igual
            StockActual = producto.StockActual,
            StockMinimo = producto.StockMinimo,
            Activo = true,
            RowVersion = producto.RowVersion
        };

        await _service.UpdateAsync(update);

        Assert.False(await _context.PreciosHistoricos.AnyAsync(h => h.ProductoId == producto.Id));
    }

    [Fact]
    public async Task Update_PersistePorcentajeIva()
    {
        var producto = await SeedProductoAsync(precioCompra: 10m, precioVenta: 121m);

        var update = new Producto
        {
            Id = producto.Id,
            Codigo = producto.Codigo,
            Nombre = producto.Nombre,
            CategoriaId = producto.CategoriaId,
            MarcaId = producto.MarcaId,
            PrecioCompra = producto.PrecioCompra,
            PrecioVenta = 110.50m,
            PorcentajeIVA = 10.5m,
            StockActual = producto.StockActual,
            StockMinimo = producto.StockMinimo,
            Activo = true,
            RowVersion = producto.RowVersion
        };

        await _service.UpdateAsync(update);

        _context.ChangeTracker.Clear();
        var bd = await _context.Productos.FirstAsync(p => p.Id == producto.Id);
        Assert.Equal(10.5m, bd.PorcentajeIVA);
        Assert.Equal(110.50m, bd.PrecioVenta);
    }

    [Fact]
    public async Task Update_PorcentajeIvaCero_SePermiteComoExentoExplicito()
    {
        var producto = await SeedProductoAsync(precioCompra: 10m, precioVenta: 121m);

        var update = new Producto
        {
            Id = producto.Id,
            Codigo = producto.Codigo,
            Nombre = producto.Nombre,
            CategoriaId = producto.CategoriaId,
            MarcaId = producto.MarcaId,
            PrecioCompra = producto.PrecioCompra,
            PrecioVenta = 100m,
            PorcentajeIVA = 0m,
            StockActual = producto.StockActual,
            StockMinimo = producto.StockMinimo,
            Activo = true,
            RowVersion = producto.RowVersion
        };

        await _service.UpdateAsync(update);

        _context.ChangeTracker.Clear();
        var bd = await _context.Productos.FirstAsync(p => p.Id == producto.Id);
        Assert.Equal(0m, bd.PorcentajeIVA);
        Assert.Equal(100m, bd.PrecioVenta);
    }

    // -------------------------------------------------------------------------
    // UpdateAsync: Subcategoría y Submarca (RESCATE-PRODUCTO-P0)
    // -------------------------------------------------------------------------

    private sealed record Jerarquia(
        Categoria Cat, Categoria SubA, Categoria SubB, Categoria OtraCat, Categoria SubDeOtra,
        Marca Marca, Marca SubmarcaA, Marca SubmarcaB, Marca OtraMarca, Marca SubmarcaDeOtra,
        Producto Producto);

    /// <summary>Producto con Subcategoría A y Submarca A, más alternativas B (válidas) y ajenas.</summary>
    private async Task<Jerarquia> SeedProductoConJerarquiaAsync()
    {
        static string Cod() => Guid.NewGuid().ToString("N")[..8];
        static Categoria Cat(string n, int? parent = null) => new() { Codigo = Cod(), Nombre = n + Cod(), Activo = true, ParentId = parent };
        static Marca Mar(string n, int? parent = null) => new() { Codigo = Cod(), Nombre = n + Cod(), Activo = true, ParentId = parent };

        var cat = Cat("Cat-");
        var otraCat = Cat("OtraCat-");
        var marca = Mar("Marca-");
        var otraMarca = Mar("OtraMarca-");
        _context.Categorias.AddRange(cat, otraCat);
        _context.Marcas.AddRange(marca, otraMarca);
        await _context.SaveChangesAsync();

        var subA = Cat("SubA-", cat.Id);
        var subB = Cat("SubB-", cat.Id);
        var subDeOtra = Cat("SubOtra-", otraCat.Id);
        var submarcaA = Mar("SubmarcaA-", marca.Id);
        var submarcaB = Mar("SubmarcaB-", marca.Id);
        var submarcaDeOtra = Mar("SubmarcaOtra-", otraMarca.Id);
        _context.Categorias.AddRange(subA, subB, subDeOtra);
        _context.Marcas.AddRange(submarcaA, submarcaB, submarcaDeOtra);
        await _context.SaveChangesAsync();

        var codigo = Cod();
        var producto = new Producto
        {
            Codigo = codigo, Nombre = "Prod-" + codigo,
            CategoriaId = cat.Id, SubcategoriaId = subA.Id,
            MarcaId = marca.Id, SubmarcaId = submarcaA.Id,
            PrecioCompra = 10m, PrecioVenta = 50m, PorcentajeIVA = 21m,
            StockActual = 10m, StockMinimo = 5m, Activo = true
        };
        _context.Productos.Add(producto);
        await _context.SaveChangesAsync();
        await _context.Entry(producto).ReloadAsync();

        return new Jerarquia(cat, subA, subB, otraCat, subDeOtra, marca, submarcaA, submarcaB, otraMarca, submarcaDeOtra, producto);
    }

    private static Producto BuildEdicion(Producto p, int? subcategoriaId, int? submarcaId, byte[]? rowVersion = null) => new()
    {
        Id = p.Id, Codigo = p.Codigo, Nombre = p.Nombre,
        CategoriaId = p.CategoriaId, SubcategoriaId = subcategoriaId,
        MarcaId = p.MarcaId, SubmarcaId = submarcaId,
        PrecioCompra = p.PrecioCompra, PrecioVenta = p.PrecioVenta, PorcentajeIVA = p.PorcentajeIVA,
        StockActual = p.StockActual, StockMinimo = p.StockMinimo, Activo = true,
        RowVersion = rowVersion ?? p.RowVersion
    };

    /// <summary>Relee el producto con un DbContext nuevo sobre la misma base (sin cache del tracker).</summary>
    private async Task<Producto> LeerConContextoNuevoAsync(int id)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options;
        await using var fresco = new AppDbContext(options);
        return await fresco.Productos.AsNoTracking().FirstAsync(p => p.Id == id);
    }

    [Fact]
    public async Task PROD01_Update_CambiaSubcategoriaYSubmarca_PersisteEnContextoNuevo()
    {
        var j = await SeedProductoConJerarquiaAsync();

        await _service.UpdateAsync(BuildEdicion(j.Producto, j.SubB.Id, j.SubmarcaB.Id));

        var bd = await LeerConContextoNuevoAsync(j.Producto.Id);
        Assert.Equal(j.SubB.Id, bd.SubcategoriaId);
        Assert.Equal(j.SubmarcaB.Id, bd.SubmarcaId);
    }

    [Fact]
    public async Task PROD02_Update_QuitaSubcategoriaYSubmarca_PersisteNull()
    {
        var j = await SeedProductoConJerarquiaAsync();

        await _service.UpdateAsync(BuildEdicion(j.Producto, null, null));

        var bd = await LeerConContextoNuevoAsync(j.Producto.Id);
        Assert.Null(bd.SubcategoriaId);
        Assert.Null(bd.SubmarcaId);
    }

    [Fact]
    public async Task PROD03_Update_SubcategoriaDeOtraCategoria_RechazaSinCambiosParciales()
    {
        var j = await SeedProductoConJerarquiaAsync();
        var edicion = BuildEdicion(j.Producto, j.SubDeOtra.Id, j.SubmarcaB.Id);
        edicion.Nombre = "Nombre que no debe guardarse";

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.UpdateAsync(edicion));

        var bd = await LeerConContextoNuevoAsync(j.Producto.Id);
        Assert.Equal(j.SubA.Id, bd.SubcategoriaId);
        Assert.Equal(j.SubmarcaA.Id, bd.SubmarcaId);
        Assert.Equal(j.Producto.Nombre, bd.Nombre);
    }

    [Fact]
    public async Task PROD04_Update_SubmarcaDeOtraMarca_RechazaSinCambiosParciales()
    {
        var j = await SeedProductoConJerarquiaAsync();
        var edicion = BuildEdicion(j.Producto, j.SubB.Id, j.SubmarcaDeOtra.Id);
        edicion.Nombre = "Nombre que no debe guardarse";

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.UpdateAsync(edicion));

        var bd = await LeerConContextoNuevoAsync(j.Producto.Id);
        Assert.Equal(j.SubA.Id, bd.SubcategoriaId);
        Assert.Equal(j.SubmarcaA.Id, bd.SubmarcaId);
        Assert.Equal(j.Producto.Nombre, bd.Nombre);
    }

    [Fact]
    public async Task PROD04_Update_MarcaRaizComoSubmarca_Rechaza()
    {
        var j = await SeedProductoConJerarquiaAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.UpdateAsync(BuildEdicion(j.Producto, j.SubA.Id, j.OtraMarca.Id)));
    }

    [Fact]
    public async Task PROD05_Update_SubmarcaYSubcategoriaInexistentesOEliminadas_Rechaza()
    {
        var j = await SeedProductoConJerarquiaAsync();

        // Inexistentes.
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.UpdateAsync(BuildEdicion(j.Producto, j.SubA.Id, 999999)));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.UpdateAsync(BuildEdicion(j.Producto, 999999, j.SubmarcaA.Id)));

        // Eliminadas (soft-delete).
        j.SubmarcaB.IsDeleted = true;
        j.SubB.IsDeleted = true;
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.UpdateAsync(BuildEdicion(j.Producto, j.SubA.Id, j.SubmarcaB.Id)));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.UpdateAsync(BuildEdicion(j.Producto, j.SubB.Id, j.SubmarcaA.Id)));

        var bd = await LeerConContextoNuevoAsync(j.Producto.Id);
        Assert.Equal(j.SubA.Id, bd.SubcategoriaId);
        Assert.Equal(j.SubmarcaA.Id, bd.SubmarcaId);
    }

    [Fact]
    public async Task PROD05_Update_SubmarcaInactivaNueva_Rechaza_PeroLaYaAsignadaSeConserva()
    {
        var j = await SeedProductoConJerarquiaAsync();
        j.SubmarcaA.Activo = false;
        j.SubmarcaB.Activo = false;
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();

        // El selector de submarcas solo ofrece activas: asignar una inactiva distinta es inválido.
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.UpdateAsync(BuildEdicion(j.Producto, j.SubA.Id, j.SubmarcaB.Id)));

        // Editar otros campos de un producto cuya submarca ya asignada se dio de baja no debe quedar bloqueado.
        var edicion = BuildEdicion(j.Producto, j.SubA.Id, j.SubmarcaA.Id);
        edicion.Nombre = "Renombrado";
        await _service.UpdateAsync(edicion);

        var bd = await LeerConContextoNuevoAsync(j.Producto.Id);
        Assert.Equal(j.SubmarcaA.Id, bd.SubmarcaId);
        Assert.Equal("Renombrado", bd.Nombre);
    }

    [Fact]
    public async Task PROD06_Update_RowVersionObsoleto_NoPermiteActualizacionPerdida()
    {
        var j = await SeedProductoConJerarquiaAsync();
        var versionLeida = j.Producto.RowVersion;

        // Otra sesión guarda primero.
        await _service.UpdateAsync(BuildEdicion(j.Producto, j.SubB.Id, j.SubmarcaB.Id));
        _context.ChangeTracker.Clear();
        // SQL Server rota rowversion en cada UPDATE; SQLite no lo hace solo, así que se emula.
        await _context.Database.ExecuteSqlInterpolatedAsync($"UPDATE Productos SET RowVersion = randomblob(8) WHERE Id = {j.Producto.Id}");

        // La segunda edición parte de la versión vieja.
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.UpdateAsync(BuildEdicion(j.Producto, j.SubA.Id, j.SubmarcaA.Id, versionLeida)));

        var bd = await LeerConContextoNuevoAsync(j.Producto.Id);
        Assert.Equal(j.SubB.Id, bd.SubcategoriaId);
        Assert.Equal(j.SubmarcaB.Id, bd.SubmarcaId);
    }

    [Fact]
    public async Task PROD06_Update_SinRowVersion_RechazaYNoGuardaRelaciones()
    {
        var j = await SeedProductoConJerarquiaAsync();
        var edicion = BuildEdicion(j.Producto, j.SubB.Id, j.SubmarcaB.Id);
        edicion.RowVersion = null!;

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.UpdateAsync(edicion));

        var bd = await LeerConContextoNuevoAsync(j.Producto.Id);
        Assert.Equal(j.SubA.Id, bd.SubcategoriaId);
        Assert.Equal(j.SubmarcaA.Id, bd.SubmarcaId);
    }

    [Fact]
    public async Task PROD07_Update_CambiaRelacionesSinPermitirModificarStockActual()
    {
        var j = await SeedProductoConJerarquiaAsync();
        var edicion = BuildEdicion(j.Producto, j.SubB.Id, j.SubmarcaB.Id);
        edicion.StockActual = 999m;

        await _service.UpdateAsync(edicion);

        var bd = await LeerConContextoNuevoAsync(j.Producto.Id);
        Assert.Equal(10m, bd.StockActual);
        Assert.Equal(j.SubB.Id, bd.SubcategoriaId);
    }

    [Fact]
    public async Task PROD08_Update_CambiaRelacionesYPrecio_RegistraHistorialDePrecio()
    {
        var j = await SeedProductoConJerarquiaAsync();
        var edicion = BuildEdicion(j.Producto, j.SubB.Id, j.SubmarcaB.Id);
        edicion.PrecioVenta = 80m;

        await _service.UpdateAsync(edicion);

        var bd = await LeerConContextoNuevoAsync(j.Producto.Id);
        Assert.Equal(80m, bd.PrecioVenta);
        Assert.Equal(j.SubB.Id, bd.SubcategoriaId);
        var historial = await _context.PreciosHistoricos.AsNoTracking().SingleAsync(h => h.ProductoId == j.Producto.Id);
        Assert.Equal(80m, historial.PrecioVentaNuevo);
        Assert.Equal(1, await _context.CambioPrecioEventos.CountAsync());
    }

    // -------------------------------------------------------------------------
    // DeleteAsync
    // -------------------------------------------------------------------------

    private async Task SinStockAsync(int productoId)
    {
        var p = await _context.Productos.FirstAsync(x => x.Id == productoId);
        p.StockActual = 0m;
        await _context.SaveChangesAsync();
    }

    [Fact]
    public async Task Delete_ProductoExistente_SoftDelete()
    {
        var producto = await SeedProductoAsync();

        await SinStockAsync(producto.Id);
        var resultado = await _service.DeleteAsync(producto.Id);

        Assert.True(resultado);
        var bd = await _context.Productos
            .IgnoreQueryFilters()
            .FirstAsync(p => p.Id == producto.Id);
        Assert.True(bd.IsDeleted);
    }

    [Fact]
    public async Task Delete_ProductoNoExiste_RetornaFalse()
    {
        var resultado = await _service.DeleteAsync(99999);

        Assert.False(resultado);
    }

    // -------------------------------------------------------------------------
    // ActualizarStockAsync
    // -------------------------------------------------------------------------

    [Fact]
    public async Task ActualizarStock_EntradaPositiva_IncrementaStock()
    {
        var producto = await SeedProductoAsync(stockActual: 10m);

        var resultado = await _service.ActualizarStockAsync(producto.Id, 5m);

        Assert.Equal(15m, resultado.StockActual);

        var movimiento = await _context.MovimientosStock
            .Where(m => m.ProductoId == producto.Id)
            .OrderByDescending(m => m.Id)
            .FirstAsync();
        Assert.Equal(TipoMovimiento.Entrada, movimiento.Tipo);
        Assert.Equal(5m, movimiento.Cantidad);
        Assert.Equal(10m, movimiento.StockAnterior);
        Assert.Equal(15m, movimiento.StockNuevo);
    }

    [Fact]
    public async Task ActualizarStock_SalidaNegativa_ReduceStock()
    {
        var producto = await SeedProductoAsync(stockActual: 10m);

        var resultado = await _service.ActualizarStockAsync(producto.Id, -3m);

        Assert.Equal(7m, resultado.StockActual);

        var movimiento = await _context.MovimientosStock
            .Where(m => m.ProductoId == producto.Id)
            .OrderByDescending(m => m.Id)
            .FirstAsync();
        Assert.Equal(TipoMovimiento.Salida, movimiento.Tipo);
        Assert.Equal(3m, movimiento.Cantidad);
    }

    [Fact]
    public async Task ActualizarStock_CantidadCero_NoModifica()
    {
        var producto = await SeedProductoAsync(stockActual: 10m);

        var resultado = await _service.ActualizarStockAsync(producto.Id, 0m);

        Assert.Equal(10m, resultado.StockActual);
        var movimientos = await _context.MovimientosStock
            .Where(m => m.ProductoId == producto.Id)
            .ToListAsync();
        Assert.Empty(movimientos);
    }

    [Fact]
    public async Task ActualizarStock_StockInsuficiente_LanzaExcepcion()
    {
        var producto = await SeedProductoAsync(stockActual: 3m);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.ActualizarStockAsync(producto.Id, -10m));
    }

    [Fact]
    public async Task ActualizarStock_ProductoNoExiste_LanzaExcepcion()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.ActualizarStockAsync(99999, 5m));
    }

    // -------------------------------------------------------------------------
    // ExistsCodigoAsync
    // -------------------------------------------------------------------------

    [Fact]
    public async Task ExistsCodigo_CodigoExistente_ReturnsTrue()
    {
        var producto = await SeedProductoAsync();

        var existe = await _service.ExistsCodigoAsync(producto.Codigo);

        Assert.True(existe);
    }

    [Fact]
    public async Task ExistsCodigo_CodigoNoExistente_ReturnsFalse()
    {
        var existe = await _service.ExistsCodigoAsync("CODIGO-NOEXISTE");

        Assert.False(existe);
    }

    [Fact]
    public async Task ExistsCodigo_ExcluyendoMismoId_ReturnsFalse()
    {
        var producto = await SeedProductoAsync();

        var existe = await _service.ExistsCodigoAsync(producto.Codigo, producto.Id);

        Assert.False(existe);
    }

    // -------------------------------------------------------------------------
    // GetProductosConStockBajoAsync
    // -------------------------------------------------------------------------

    [Fact]
    public async Task GetProductosConStockBajo_ProductoConStockBajo_Incluido()
    {
        await SeedProductoAsync(stockActual: 2m, stockMinimo: 10m); // bajo

        var resultado = await _service.GetProductosConStockBajoAsync();

        Assert.Single(resultado);
    }

    [Fact]
    public async Task GetProductosConStockBajo_ProductoConStockSuficiente_NoIncluido()
    {
        await SeedProductoAsync(stockActual: 20m, stockMinimo: 10m); // suficiente

        var resultado = await _service.GetProductosConStockBajoAsync();

        Assert.Empty(resultado);
    }

    [Fact]
    public async Task GetProductosConStockBajo_StockExactoMinimo_Incluido()
    {
        // Stock == mínimo → se considera bajo (<=)
        await SeedProductoAsync(stockActual: 10m, stockMinimo: 10m);

        var resultado = await _service.GetProductosConStockBajoAsync();

        Assert.Single(resultado);
    }

    // =========================================================================
    // GetAllAsync
    // =========================================================================

    [Fact]
    public async Task GetAll_SinProductos_RetornaVacio()
    {
        var resultado = await _service.GetAllAsync();
        Assert.Empty(resultado);
    }

    [Fact]
    public async Task GetAll_ConProductos_DevuelveTodos()
    {
        await SeedProductoAsync();
        await SeedProductoAsync();

        var resultado = await _service.GetAllAsync();

        Assert.Equal(2, resultado.Count());
    }

    [Fact]
    public async Task GetAll_ExcluyeEliminados()
    {
        var producto = await SeedProductoAsync();
        await SinStockAsync(producto.Id);
        await _service.DeleteAsync(producto.Id);

        var resultado = await _service.GetAllAsync();

        Assert.Empty(resultado);
    }

    // =========================================================================
    // GetByIdAsync
    // =========================================================================

    [Fact]
    public async Task GetById_ProductoExistente_RetornaProducto()
    {
        var producto = await SeedProductoAsync();

        var resultado = await _service.GetByIdAsync(producto.Id);

        Assert.NotNull(resultado);
        Assert.Equal(producto.Id, resultado!.Id);
        Assert.Equal(producto.Codigo, resultado.Codigo);
    }

    [Fact]
    public async Task GetById_ProductoInexistente_RetornaNull()
    {
        var resultado = await _service.GetByIdAsync(99999);
        Assert.Null(resultado);
    }

    // =========================================================================
    // GetByCategoriaAsync
    // =========================================================================

    [Fact]
    public async Task GetByCategoria_FiltraPorCategoria()
    {
        var p1 = await SeedProductoAsync(); // tiene su propia categoría
        var p2 = await SeedProductoAsync(); // categoría diferente

        var resultado = await _service.GetByCategoriaAsync(p1.CategoriaId);

        var lista = resultado.ToList();
        Assert.Single(lista);
        Assert.Equal(p1.Id, lista[0].Id);
    }

    [Fact]
    public async Task GetByCategoria_CategoriaInexistente_RetornaVacio()
    {
        var resultado = await _service.GetByCategoriaAsync(99999);
        Assert.Empty(resultado);
    }

    // =========================================================================
    // GetByMarcaAsync
    // =========================================================================

    [Fact]
    public async Task GetByMarca_FiltraPorMarca()
    {
        var p1 = await SeedProductoAsync();
        var p2 = await SeedProductoAsync();

        var resultado = await _service.GetByMarcaAsync(p1.MarcaId);

        var lista = resultado.ToList();
        Assert.Single(lista);
        Assert.Equal(p1.Id, lista[0].Id);
    }

    [Fact]
    public async Task GetByMarca_MarcaInexistente_RetornaVacio()
    {
        var resultado = await _service.GetByMarcaAsync(99999);
        Assert.Empty(resultado);
    }

    // =========================================================================
    // SearchAsync
    // =========================================================================

    [Fact]
    public async Task Search_SinFiltros_DevuelveTodosLosProductos()
    {
        await SeedProductoAsync();
        await SeedProductoAsync();

        var resultado = await _service.SearchAsync();

        Assert.Equal(2, resultado.Count());
    }

    [Fact]
    public async Task Search_PorNombre_FiltraCorrectamente()
    {
        var p1 = await SeedProductoAsync();
        await SeedProductoAsync();

        // SearchAsync filtra por Nombre.Contains(term)
        var resultado = await _service.SearchAsync(searchTerm: p1.Nombre);

        Assert.All(resultado, p => Assert.Contains(p1.Nombre, p.Nombre));
    }

    [Fact]
    public async Task Search_SoloActivos_ExcluyeInactivos()
    {
        var activo = await SeedProductoAsync();
        var inactivo = await SeedProductoAsync();
        // Desactivar el segundo
        inactivo.Activo = false;
        _context.Set<Producto>().Update(inactivo);
        await _context.SaveChangesAsync();

        var resultado = await _service.SearchAsync(soloActivos: true);

        Assert.All(resultado, p => Assert.True(p.Activo));
    }

    [Fact]
    public async Task ObtenerPrecioVigenteParaVentaAsync_ProductoInexistente_DevuelveNull()
    {
        var service = BuildServiceConResolver();

        var resultado = await service.ObtenerPrecioVigenteParaVentaAsync(99_999);

        Assert.Null(resultado);
    }

    [Fact]
    public async Task ObtenerPrecioVigenteParaVentaAsync_ConListaPredeterminadaVigente_UsaPrecioLista()
    {
        var producto = await SeedProductoAsync(precioCompra: 60m, precioVenta: 100m);
        var lista = await SeedListaAsync(esPredeterminada: true);
        await SeedPrecioListaAsync(producto.Id, lista.Id, precio: 150m, costo: 60m);
        var service = BuildServiceConResolver();

        var resultado = await service.ObtenerPrecioVigenteParaVentaAsync(producto.Id);

        Assert.NotNull(resultado);
        Assert.Equal(producto.Id, resultado!.ProductoId);
        Assert.Equal(150m, resultado.PrecioVenta);
        Assert.Equal(FuentePrecioVigente.ProductoPrecioLista, resultado.FuentePrecio);
        Assert.Equal(producto.Codigo, resultado.Codigo);
        Assert.Equal(producto.Nombre, resultado.Nombre);
        Assert.Equal(producto.StockActual, resultado.StockActual);
    }

    [Fact]
    public async Task ObtenerPrecioVigenteParaVentaAsync_SinPrecioListaVigente_UsaPrecioVentaProducto()
    {
        var producto = await SeedProductoAsync(precioCompra: 60m, precioVenta: 100m);
        await SeedListaAsync(esPredeterminada: true);
        var service = BuildServiceConResolver();

        var resultado = await service.ObtenerPrecioVigenteParaVentaAsync(producto.Id);

        Assert.NotNull(resultado);
        Assert.Equal(producto.Id, resultado!.ProductoId);
        Assert.Equal(100m, resultado.PrecioVenta);
        Assert.Equal(FuentePrecioVigente.ProductoPrecioBase, resultado.FuentePrecio);
    }

    [Fact]
    public async Task BuscarParaVentaAsync_ConResolverYListaPredeterminadaVigente_UsaPrecioLista()
    {
        var producto = await SeedProductoAsync(precioCompra: 60m, precioVenta: 100m);
        var lista = await SeedListaAsync(esPredeterminada: true);
        await SeedPrecioListaAsync(producto.Id, lista.Id, precio: 150m, costo: 60m);
        var service = BuildServiceConResolver();

        var resultado = await service.BuscarParaVentaAsync(producto.Codigo, soloConStock: false);

        var dto = Assert.Single(resultado);
        Assert.Equal(producto.Id, dto.Id);
        Assert.Equal(150m, dto.PrecioVenta);
    }

    [Fact]
    public async Task BuscarParaVentaAsync_ExponeRequiereNumeroSerieParaSelectorUnidad()
    {
        var producto = await SeedProductoAsync(precioCompra: 60m, precioVenta: 100m);
        producto.RequiereNumeroSerie = true;
        await _context.SaveChangesAsync();
        var service = BuildServiceConResolver();

        var resultado = await service.BuscarParaVentaAsync(producto.Codigo, soloConStock: false);

        var dto = Assert.Single(resultado);
        Assert.True(dto.RequiereNumeroSerie);
    }

    [Fact]
    public async Task BuscarParaVentaAsync_ConResolverSinPrecioListaVigente_UsaPrecioVentaProducto()
    {
        var producto = await SeedProductoAsync(precioCompra: 60m, precioVenta: 100m);
        await SeedListaAsync(esPredeterminada: true);
        var service = BuildServiceConResolver();

        var resultado = await service.BuscarParaVentaAsync(producto.Codigo, soloConStock: false);

        var dto = Assert.Single(resultado);
        Assert.Equal(producto.Id, dto.Id);
        Assert.Equal(100m, dto.PrecioVenta);
    }

    [Fact]
    public async Task BuscarParaVentaAsync_SiResolverBatchOmiteProducto_UsaPrecioVentaProducto()
    {
        var producto = await SeedProductoAsync(precioCompra: 60m, precioVenta: 77m);
        var service = BuildServiceConResolver(new ResolverBatchVacio());

        var resultado = await service.BuscarParaVentaAsync(producto.Codigo, soloConStock: false);

        var dto = Assert.Single(resultado);
        Assert.Equal(producto.Id, dto.Id);
        Assert.Equal(77m, dto.PrecioVenta);
    }

    [Fact]
    public async Task BuscarParaVentaAsync_MatchPorCaracteristica_LaPriorizaEnElResumen()
    {
        // El producto no coincide por nombre/código/marca; sólo por el valor de
        // una característica ("Blanco"), que además no es la primera cargada.
        var producto = await SeedProductoAsync();
        _context.ProductosCaracteristicas.AddRange(
            new ProductoCaracteristica { ProductoId = producto.Id, Nombre = "Tamaño", Valor = "1L" },
            new ProductoCaracteristica { ProductoId = producto.Id, Nombre = "Material", Valor = "Acero" },
            new ProductoCaracteristica { ProductoId = producto.Id, Nombre = "Color", Valor = "Blanco" });
        await _context.SaveChangesAsync();
        var service = BuildServiceConResolver();

        var resultado = await service.BuscarParaVentaAsync("blanco", soloConStock: false);

        var dto = Assert.Single(resultado);
        Assert.Equal(producto.Id, dto.Id);
        Assert.Equal("Color: Blanco · Tamaño: 1L · Material: Acero", dto.CaracteristicasResumen);
    }

    // =========================================================================
    // SearchIdsAsync
    // =========================================================================

    [Fact]
    public async Task SearchIds_SinFiltros_DevuelveIdsDeProductos()
    {
        var p1 = await SeedProductoAsync();
        var p2 = await SeedProductoAsync();

        var ids = await _service.SearchIdsAsync();

        Assert.Contains(p1.Id, ids);
        Assert.Contains(p2.Id, ids);
    }

    [Fact]
    public async Task SearchIds_PorCategoria_DevuelveSolosDeEsaCategoria()
    {
        var p1 = await SeedProductoAsync();
        await SeedProductoAsync();

        var ids = await _service.SearchIdsAsync(categoriaId: p1.CategoriaId);

        Assert.Single(ids);
        Assert.Equal(p1.Id, ids[0]);
    }

    // =========================================================================
    // AlicuotaIVA
    // =========================================================================

    [Fact]
    public async Task ResolverIvaVentaAsync_CreateConAlicuotaIVAId_ResuelvePorcentajeSinModificarPrecio()
    {
        var (cat, marca) = await SeedCategoriaMarcaAsync();
        var alicuota = await SeedAlicuotaIVAAsync(10.5m);
        var producto = BuildProducto(cat.Id, marca.Id);
        producto.PrecioVenta = 100m;
        producto.PorcentajeIVA = 21m;
        producto.AlicuotaIVAId = alicuota.Id;

        await _service.ResolverIvaVentaAsync(producto);
        await _service.CreateAsync(producto);

        _context.ChangeTracker.Clear();
        var bd = await _context.Productos.FirstAsync(p => p.Id == producto.Id);
        Assert.Equal(10.5m, bd.PorcentajeIVA);
        Assert.Equal(100m, bd.PrecioVenta);
    }

    [Fact]
    public async Task ResolverIvaVentaAsync_CreateSinAlicuotaIVAId_UsaPorcentajeManualSinModificarPrecio()
    {
        var (cat, marca) = await SeedCategoriaMarcaAsync();
        var producto = BuildProducto(cat.Id, marca.Id);
        producto.PrecioVenta = 100m;
        producto.PorcentajeIVA = 27m;
        producto.AlicuotaIVAId = null;

        await _service.ResolverIvaVentaAsync(producto);
        await _service.CreateAsync(producto);

        _context.ChangeTracker.Clear();
        var bd = await _context.Productos.FirstAsync(p => p.Id == producto.Id);
        Assert.Equal(27m, bd.PorcentajeIVA);
        Assert.Equal(100m, bd.PrecioVenta);
    }

    [Fact]
    public async Task ResolverIvaVentaAsync_EditConAlicuotaIVAId_ResuelvePorcentajeSinModificarPrecio()
    {
        var producto = await SeedProductoAsync(precioCompra: 60m, precioVenta: 121m);
        var alicuota = await SeedAlicuotaIVAAsync(10.5m);

        var update = new Producto
        {
            Id = producto.Id,
            Codigo = producto.Codigo,
            Nombre = producto.Nombre,
            CategoriaId = producto.CategoriaId,
            MarcaId = producto.MarcaId,
            PrecioCompra = 60m,
            PrecioVenta = 100m,
            PorcentajeIVA = 21m,
            AlicuotaIVAId = alicuota.Id,
            StockActual = producto.StockActual,
            StockMinimo = producto.StockMinimo,
            Activo = true,
            RowVersion = producto.RowVersion
        };

        await _service.ResolverIvaVentaAsync(update);
        await _service.UpdateAsync(update);

        _context.ChangeTracker.Clear();
        var bd = await _context.Productos.FirstAsync(p => p.Id == producto.Id);
        Assert.Equal(10.5m, bd.PorcentajeIVA);
        Assert.Equal(100m, bd.PrecioVenta);
    }

    [Fact]
    public async Task ResolverIvaVentaAsync_EditSinAlicuotaIVAId_UsaPorcentajeManualSinModificarPrecio()
    {
        var producto = await SeedProductoAsync(precioCompra: 60m, precioVenta: 121m);

        var update = new Producto
        {
            Id = producto.Id,
            Codigo = producto.Codigo,
            Nombre = producto.Nombre,
            CategoriaId = producto.CategoriaId,
            MarcaId = producto.MarcaId,
            PrecioCompra = 60m,
            PrecioVenta = 100m,
            PorcentajeIVA = 27m,
            AlicuotaIVAId = null,
            StockActual = producto.StockActual,
            StockMinimo = producto.StockMinimo,
            Activo = true,
            RowVersion = producto.RowVersion
        };

        await _service.ResolverIvaVentaAsync(update);
        await _service.UpdateAsync(update);

        _context.ChangeTracker.Clear();
        var bd = await _context.Productos.FirstAsync(p => p.Id == producto.Id);
        Assert.Equal(27m, bd.PorcentajeIVA);
        Assert.Equal(100m, bd.PrecioVenta);
    }

    [Fact]
    public async Task Create_SinAlicuotaIVAId_PersistePorcentajeIVAManual()
    {
        var (cat, marca) = await SeedCategoriaMarcaAsync();
        var producto = BuildProducto(cat.Id, marca.Id);
        producto.PorcentajeIVA = 10.5m;
        producto.AlicuotaIVAId = null;

        await _service.CreateAsync(producto);

        _context.ChangeTracker.Clear();
        var bd = await _context.Productos.FirstAsync(p => p.Id == producto.Id);
        Assert.Equal(10.5m, bd.PorcentajeIVA);
        Assert.Null(bd.AlicuotaIVAId);
    }

    [Fact]
    public async Task Update_PersisTeAlicuotaIVAId()
    {
        var alicuota = new AlicuotaIVA
        {
            Codigo = "IVA_TEST",
            Nombre = "IVA Test 21%",
            Porcentaje = 21m,
            Activa = true,
            IsDeleted = false
        };
        _context.AlicuotasIVA.Add(alicuota);
        await _context.SaveChangesAsync();
        await _context.Entry(alicuota).ReloadAsync();

        var producto = await SeedProductoAsync(precioCompra: 10m, precioVenta: 121m);

        var update = new Producto
        {
            Id = producto.Id,
            Codigo = producto.Codigo,
            Nombre = producto.Nombre,
            CategoriaId = producto.CategoriaId,
            MarcaId = producto.MarcaId,
            PrecioCompra = producto.PrecioCompra,
            PrecioVenta = producto.PrecioVenta,
            PorcentajeIVA = 21m,
            AlicuotaIVAId = alicuota.Id,
            StockActual = producto.StockActual,
            StockMinimo = producto.StockMinimo,
            Activo = true,
            RowVersion = producto.RowVersion
        };

        await _service.UpdateAsync(update);

        _context.ChangeTracker.Clear();
        var bd = await _context.Productos.FirstAsync(p => p.Id == producto.Id);
        Assert.Equal(alicuota.Id, bd.AlicuotaIVAId);
    }

    [Fact]
    public async Task Create_ConAlicuotaIVAActiva_PersistAlicuotaIVAId()
    {
        var alicuota = new AlicuotaIVA
        {
            Codigo = "IVA_ACT",
            Nombre = "IVA Activo 21%",
            Porcentaje = 21m,
            Activa = true,
            IsDeleted = false
        };
        _context.AlicuotasIVA.Add(alicuota);
        await _context.SaveChangesAsync();
        await _context.Entry(alicuota).ReloadAsync();

        var (cat, marca) = await SeedCategoriaMarcaAsync();
        var producto = BuildProducto(cat.Id, marca.Id);
        producto.AlicuotaIVAId = alicuota.Id;

        await _service.CreateAsync(producto);

        _context.ChangeTracker.Clear();
        var bd = await _context.Productos.FirstAsync(p => p.Id == producto.Id);
        Assert.Equal(alicuota.Id, bd.AlicuotaIVAId);
    }

    [Fact]
    public async Task Create_ConAlicuotaIVAInactiva_LanzaExcepcion()
    {
        var alicuota = new AlicuotaIVA
        {
            Codigo = "IVA_INACT",
            Nombre = "IVA Inactivo",
            Porcentaje = 21m,
            Activa = false,
            IsDeleted = false
        };
        _context.AlicuotasIVA.Add(alicuota);
        await _context.SaveChangesAsync();
        await _context.Entry(alicuota).ReloadAsync();

        var (cat, marca) = await SeedCategoriaMarcaAsync();
        var producto = BuildProducto(cat.Id, marca.Id);
        producto.AlicuotaIVAId = alicuota.Id;

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.CreateAsync(producto));
    }

    [Fact]
    public async Task Update_AlicuotaIVANull_LimpiaPreviaAsignacion()
    {
        var alicuota = new AlicuotaIVA
        {
            Codigo = "IVA_CLR",
            Nombre = "IVA a Borrar",
            Porcentaje = 21m,
            Activa = true,
            IsDeleted = false
        };
        _context.AlicuotasIVA.Add(alicuota);
        await _context.SaveChangesAsync();
        await _context.Entry(alicuota).ReloadAsync();

        // Crear con alícuota asignada
        var producto = await SeedProductoAsync(precioCompra: 10m, precioVenta: 121m);
        producto.AlicuotaIVAId = alicuota.Id;
        _context.Productos.Update(producto);
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();
        producto = await _context.Productos.FirstAsync(p => p.Id == producto.Id);

        // Limpiar la alícuota vía UpdateAsync
        var update = new Producto
        {
            Id = producto.Id,
            Codigo = producto.Codigo,
            Nombre = producto.Nombre,
            CategoriaId = producto.CategoriaId,
            MarcaId = producto.MarcaId,
            PrecioCompra = producto.PrecioCompra,
            PrecioVenta = producto.PrecioVenta,
            PorcentajeIVA = 21m,
            AlicuotaIVAId = null,
            StockActual = producto.StockActual,
            StockMinimo = producto.StockMinimo,
            Activo = true,
            RowVersion = producto.RowVersion
        };

        await _service.UpdateAsync(update);

        _context.ChangeTracker.Clear();
        var bd = await _context.Productos.FirstAsync(p => p.Id == producto.Id);
        Assert.Null(bd.AlicuotaIVAId);
    }

    // -------------------------------------------------------------------------
    // MaxCuotasSinInteresPermitidas
    // -------------------------------------------------------------------------

    [Fact]
    public async Task Create_ConMaxCuotas_Persiste()
    {
        var (cat, marca) = await SeedCategoriaMarcaAsync();
        var producto = BuildProducto(cat.Id, marca.Id);
        producto.MaxCuotasSinInteresPermitidas = 6;

        var resultado = await _service.CreateAsync(producto);

        _context.ChangeTracker.Clear();
        var bd = await _context.Productos.FirstAsync(p => p.Id == resultado.Id);
        Assert.Equal(6, bd.MaxCuotasSinInteresPermitidas);
    }

    [Fact]
    public async Task Create_SinMaxCuotas_PersistNull()
    {
        var (cat, marca) = await SeedCategoriaMarcaAsync();
        var producto = BuildProducto(cat.Id, marca.Id);

        var resultado = await _service.CreateAsync(producto);

        _context.ChangeTracker.Clear();
        var bd = await _context.Productos.FirstAsync(p => p.Id == resultado.Id);
        Assert.Null(bd.MaxCuotasSinInteresPermitidas);
    }

    [Fact]
    public async Task Update_MaxCuotasNuevo_Persiste()
    {
        var producto = await SeedProductoAsync();

        var update = new Producto
        {
            Id = producto.Id,
            Codigo = producto.Codigo,
            Nombre = producto.Nombre,
            CategoriaId = producto.CategoriaId,
            MarcaId = producto.MarcaId,
            PrecioCompra = producto.PrecioCompra,
            PrecioVenta = producto.PrecioVenta,
            PorcentajeIVA = producto.PorcentajeIVA,
            StockActual = producto.StockActual,
            StockMinimo = producto.StockMinimo,
            Activo = producto.Activo,
            MaxCuotasSinInteresPermitidas = 12,
            RowVersion = producto.RowVersion
        };

        await _service.UpdateAsync(update);

        _context.ChangeTracker.Clear();
        var bd = await _context.Productos.FirstAsync(p => p.Id == producto.Id);
        Assert.Equal(12, bd.MaxCuotasSinInteresPermitidas);
    }

    [Fact]
    public async Task Update_MaxCuotasANull_BorraRestriccion()
    {
        var (cat, marca) = await SeedCategoriaMarcaAsync();
        var codigo = Guid.NewGuid().ToString("N")[..8];
        var productoConRestriccion = new Producto
        {
            Codigo = codigo,
            Nombre = "Prod-" + codigo,
            CategoriaId = cat.Id,
            MarcaId = marca.Id,
            PrecioCompra = 10m,
            PrecioVenta = 50m,
            PorcentajeIVA = 21m,
            StockActual = 0m,
            StockMinimo = 5m,
            Activo = true,
            MaxCuotasSinInteresPermitidas = 6
        };
        _context.Productos.Add(productoConRestriccion);
        await _context.SaveChangesAsync();
        await _context.Entry(productoConRestriccion).ReloadAsync();

        var update = new Producto
        {
            Id = productoConRestriccion.Id,
            Codigo = productoConRestriccion.Codigo,
            Nombre = productoConRestriccion.Nombre,
            CategoriaId = productoConRestriccion.CategoriaId,
            MarcaId = productoConRestriccion.MarcaId,
            PrecioCompra = productoConRestriccion.PrecioCompra,
            PrecioVenta = productoConRestriccion.PrecioVenta,
            PorcentajeIVA = productoConRestriccion.PorcentajeIVA,
            StockActual = productoConRestriccion.StockActual,
            StockMinimo = productoConRestriccion.StockMinimo,
            Activo = productoConRestriccion.Activo,
            MaxCuotasSinInteresPermitidas = null,
            RowVersion = productoConRestriccion.RowVersion
        };

        await _service.UpdateAsync(update);

        _context.ChangeTracker.Clear();
        var bd = await _context.Productos.FirstAsync(p => p.Id == productoConRestriccion.Id);
        Assert.Null(bd.MaxCuotasSinInteresPermitidas);
    }

    // -------------------------------------------------------------------------
    // CambiarTrazabilidadIndividualAsync
    // -------------------------------------------------------------------------

    [Fact]
    public async Task CambiarTrazabilidad_Activar_Setea_RequiereNumeroSerie()
    {
        var producto = await SeedProductoAsync();
        Assert.False(producto.RequiereNumeroSerie);

        await _service.CambiarTrazabilidadIndividualAsync(producto.Id, true);

        _context.ChangeTracker.Clear();
        var bd = await _context.Productos.FirstAsync(p => p.Id == producto.Id);
        Assert.True(bd.RequiereNumeroSerie);
    }

    [Fact]
    public async Task CambiarTrazabilidad_Desactivar_SinUnidades_Permitido()
    {
        var producto = await SeedProductoAsync();
        producto.RequiereNumeroSerie = true;
        await _context.SaveChangesAsync();

        await _service.CambiarTrazabilidadIndividualAsync(producto.Id, false);

        _context.ChangeTracker.Clear();
        var bd = await _context.Productos.FirstAsync(p => p.Id == producto.Id);
        Assert.False(bd.RequiereNumeroSerie);
    }

    [Fact]
    public async Task CambiarTrazabilidad_Desactivar_ConUnidadEnStock_Bloqueado()
    {
        var producto = await SeedProductoAsync();
        producto.RequiereNumeroSerie = true;
        await _context.SaveChangesAsync();

        _context.ProductoUnidades.Add(new ProductoUnidad
        {
            ProductoId = producto.Id,
            CodigoInternoUnidad = "U-001",
            Estado = EstadoUnidad.EnStock,
            FechaIngreso = DateTime.UtcNow
        });
        await _context.SaveChangesAsync();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.CambiarTrazabilidadIndividualAsync(producto.Id, false));
        Assert.Contains("unidades físicas registradas", ex.Message);
    }

    [Fact]
    public async Task CambiarTrazabilidad_Desactivar_ConUnidadVendida_Bloqueado()
    {
        var producto = await SeedProductoAsync();
        producto.RequiereNumeroSerie = true;
        await _context.SaveChangesAsync();

        _context.ProductoUnidades.Add(new ProductoUnidad
        {
            ProductoId = producto.Id,
            CodigoInternoUnidad = "U-002",
            Estado = EstadoUnidad.Vendida,
            FechaIngreso = DateTime.UtcNow
        });
        await _context.SaveChangesAsync();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.CambiarTrazabilidadIndividualAsync(producto.Id, false));
        Assert.Contains("unidades físicas registradas", ex.Message);
    }

    [Fact]
    public async Task CambiarTrazabilidad_ProductoInexistente_LanzaExcepcion()
    {
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.CambiarTrazabilidadIndividualAsync(999999, true));
        Assert.Contains("999999", ex.Message);
    }

    [Fact]
    public async Task UpdateAsync_NoReset_RequiereNumeroSerie()
    {
        var producto = await SeedProductoAsync();
        producto.RequiereNumeroSerie = true;
        await _context.SaveChangesAsync();
        await _context.Entry(producto).ReloadAsync();

        var update = new Producto
        {
            Id = producto.Id,
            Codigo = producto.Codigo,
            Nombre = producto.Nombre + " editado",
            CategoriaId = producto.CategoriaId,
            MarcaId = producto.MarcaId,
            PrecioCompra = producto.PrecioCompra,
            PrecioVenta = producto.PrecioVenta,
            PorcentajeIVA = producto.PorcentajeIVA,
            StockActual = producto.StockActual,
            StockMinimo = producto.StockMinimo,
            Activo = producto.Activo,
            RequiereNumeroSerie = false,
            RowVersion = producto.RowVersion
        };

        await _service.UpdateAsync(update);

        _context.ChangeTracker.Clear();
        var bd = await _context.Productos.FirstAsync(p => p.Id == producto.Id);
        Assert.True(bd.RequiereNumeroSerie);
    }

    // -------------------------------------------------------------------------
    // Regresión: DeleteAsync no debe borrar MovimientoStock
    // -------------------------------------------------------------------------

    [Fact]
    public async Task Delete_ConMovimientoStock_PreservaMovimientos()
    {
        var producto = await SeedProductoAsync(stockActual: 20m);
        _context.MovimientosStock.AddRange(
            new MovimientoStock { ProductoId = producto.Id, Tipo = TipoMovimiento.Entrada, Cantidad = 10m, Motivo = "Entrada inicial" },
            new MovimientoStock { ProductoId = producto.Id, Tipo = TipoMovimiento.Salida, Cantidad = 5m, Motivo = "Salida" }
        );
        await _context.SaveChangesAsync();

        await SinStockAsync(producto.Id);
        await _service.DeleteAsync(producto.Id);

        _context.ChangeTracker.Clear();
        var movimientos = await _context.MovimientosStock
            .Where(m => m.ProductoId == producto.Id && !m.IsDeleted)
            .ToListAsync();

        Assert.Equal(2, movimientos.Count);
    }

    [Fact]
    public async Task Delete_ConMovimientoStock_ProductoMarcadoIsDeleted()
    {
        var producto = await SeedProductoAsync(stockActual: 10m);
        _context.MovimientosStock.Add(
            new MovimientoStock { ProductoId = producto.Id, Tipo = TipoMovimiento.Entrada, Cantidad = 10m, Motivo = "Historial" }
        );
        await _context.SaveChangesAsync();

        await SinStockAsync(producto.Id);
        await _service.DeleteAsync(producto.Id);

        _context.ChangeTracker.Clear();
        var bd = await _context.Productos.IgnoreQueryFilters().FirstAsync(p => p.Id == producto.Id);
        Assert.True(bd.IsDeleted);

        var movimientos = await _context.MovimientosStock
            .Where(m => m.ProductoId == producto.Id && !m.IsDeleted)
            .ToListAsync();
        Assert.Single(movimientos);
    }

    [Fact]
    public async Task GetByIdParaHistorial_ProductoActivo_RetornaProducto()
    {
        var producto = await SeedProductoAsync();

        var resultado = await _service.GetByIdParaHistorialAsync(producto.Id);

        Assert.NotNull(resultado);
        Assert.Equal(producto.Id, resultado.Id);
        Assert.False(resultado.IsDeleted);
    }

    [Fact]
    public async Task GetByIdParaHistorial_ProductoEliminado_RetornaProducto()
    {
        var producto = await SeedProductoAsync();
        await SinStockAsync(producto.Id);
        await _service.DeleteAsync(producto.Id);

        var resultado = await _service.GetByIdParaHistorialAsync(producto.Id);

        Assert.NotNull(resultado);
        Assert.Equal(producto.Id, resultado.Id);
        Assert.True(resultado.IsDeleted);
    }

    [Fact]
    public async Task GetByIdParaHistorial_ProductoInexistente_RetornaNull()
    {
        var resultado = await _service.GetByIdParaHistorialAsync(99999);
        Assert.Null(resultado);
    }
}

// ---------------------------------------------------------------------------
// Stubs
// ---------------------------------------------------------------------------
file sealed class ResolverBatchVacio : IPrecioVigenteResolver
{
    public Task<PrecioVigenteResultado?> ResolverAsync(
        int productoId,
        int? listaId = null,
        DateTime? fecha = null)
    {
        return Task.FromResult<PrecioVigenteResultado?>(null);
    }

    public Task<IReadOnlyDictionary<int, PrecioVigenteResultado>> ResolverBatchAsync(
        IEnumerable<int> productoIds,
        int? listaId = null,
        DateTime? fecha = null,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult<IReadOnlyDictionary<int, PrecioVigenteResultado>>(
            new Dictionary<int, PrecioVigenteResultado>());
    }
}

file sealed class StubCurrentUserServiceProd : ICurrentUserService
{
    public string GetUsername() => "testuser";
    public string GetUserId() => "user-test";
    public string GetEmail() => "test@test.com";
    public bool IsAuthenticated() => true;
    public bool IsInRole(string role) => false;
    public bool HasPermission(string modulo, string accion) => true;
    public string GetIpAddress() => "127.0.0.1";
}

file sealed class StubPrecioHistoricoServiceProd : IPrecioHistoricoService
{
    public static int LlamadasRegistrar { get; set; }

    public Task<PrecioHistorico> RegistrarCambioAsync(
        int productoId, decimal precioCompraAnterior, decimal precioCompraNuevo,
        decimal precioVentaAnterior, decimal precioVentaNuevo,
        string? motivoCambio, string usuarioModificacion)
    {
        LlamadasRegistrar++;
        return Task.FromResult(new PrecioHistorico
        {
            ProductoId = productoId,
            PrecioCompraAnterior = precioCompraAnterior,
            PrecioCompraNuevo = precioCompraNuevo,
            PrecioVentaAnterior = precioVentaAnterior,
            PrecioVentaNuevo = precioVentaNuevo
        });
    }

    public Task<List<PrecioHistorico>> GetHistorialByProductoIdAsync(int productoId)
        => Task.FromResult(new List<PrecioHistorico>());

    public Task<PrecioHistorico?> GetUltimoCambioAsync(int productoId)
        => Task.FromResult<PrecioHistorico?>(null);

    public Task<bool> RevertirCambioAsync(int historialId)
        => Task.FromResult(false);

    public Task<PrecioHistoricoEstadisticasViewModel> GetEstadisticasAsync(
        DateTime? fechaDesde, DateTime? fechaHasta)
        => Task.FromResult(new PrecioHistoricoEstadisticasViewModel());

    public Task<PaginatedResult<PrecioHistoricoViewModel>> BuscarAsync(
        PrecioHistoricoFiltroViewModel filtro)
        => Task.FromResult(new PaginatedResult<PrecioHistoricoViewModel>());

    public Task<PrecioSimulacionViewModel> SimularCambioAsync(
        int productoId, decimal precioCompraNuevo, decimal precioVentaNuevo)
        => Task.FromResult(new PrecioSimulacionViewModel());

    public Task MarcarComoNoReversibleAsync(int historialId)
        => Task.CompletedTask;
}
