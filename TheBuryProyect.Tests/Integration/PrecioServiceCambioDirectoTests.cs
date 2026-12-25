using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Tests de integración para PrecioService.AplicarCambioPrecioDirectoAsync.
/// Cubren guards de entrada (model null, porcentaje cero, alcance inválido, sin
/// productos en filtro, filtros JSON inválido), happy path con alcance "seleccionados",
/// actualización de Producto.PrecioVenta, creación de PrecioHistorico y CambioPrecioEvento,
/// y precio resultante negativo.
/// </summary>
public class PrecioServiceCambioDirectoTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly AppDbContext _context;
    private readonly PrecioService _service;

    public PrecioServiceCambioDirectoTests()
    {
        _connection = new SqliteConnection($"DataSource={Guid.NewGuid():N};Mode=Memory;Cache=Shared");
        _connection.Open();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;

        _context = new AppDbContext(options);
        _context.Database.EnsureCreated();

        var config = new ConfigurationBuilder().Build();
        _service = new PrecioService(_context, NullLogger<PrecioService>.Instance,
            new StubCurrentUserServiceCambioDirecto(), config);
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    // -------------------------------------------------------------------------
    // Helpers
    // -------------------------------------------------------------------------

    private async Task<Producto> SeedProductoAsync(decimal precioVenta = 100m)
    {
        var code = Guid.NewGuid().ToString("N")[..8];
        var cat = new Categoria { Codigo = code, Nombre = "Cat-" + code, Activo = true };
        var marca = new Marca { Codigo = code, Nombre = "Marca-" + code, Activo = true };
        _context.Categorias.Add(cat);
        _context.Marcas.Add(marca);
        await _context.SaveChangesAsync();

        var prod = new Producto
        {
            Codigo = code, Nombre = "Prod-" + code,
            CategoriaId = cat.Id, MarcaId = marca.Id,
            PrecioCompra = 60m, PrecioVenta = precioVenta,
            PorcentajeIVA = 21m, StockActual = 5m, Activo = true
        };
        _context.Productos.Add(prod);
        await _context.SaveChangesAsync();
        return prod;
    }

    // -------------------------------------------------------------------------
    // Guards de entrada
    // -------------------------------------------------------------------------

    [Fact]
    public async Task AplicarCambioDirecto_ModelNull_RetornaNoExitoso()
    {
        var resultado = await _service.AplicarCambioPrecioDirectoAsync(null!);

        Assert.False(resultado.Exitoso);
    }

    [Fact]
    public async Task AplicarCambioDirecto_PorcentajeCero_RetornaNoExitoso()
    {
        var resultado = await _service.AplicarCambioPrecioDirectoAsync(
            new AplicarCambioPrecioDirectoViewModel
            {
                Alcance = "seleccionados",
                ValorPorcentaje = 0,
                ProductoIdsText = "1"
            });

        Assert.False(resultado.Exitoso);
    }

    [Fact]
    public async Task AplicarCambioDirecto_AlcanceInvalido_RetornaNoExitoso()
    {
        var resultado = await _service.AplicarCambioPrecioDirectoAsync(
            new AplicarCambioPrecioDirectoViewModel
            {
                Alcance = "invalido",
                ValorPorcentaje = 10
            });

        Assert.False(resultado.Exitoso);
    }

    [Fact]
    public async Task AplicarCambioDirecto_SeleccionadosSinIds_RetornaNoExitoso()
    {
        var resultado = await _service.AplicarCambioPrecioDirectoAsync(
            new AplicarCambioPrecioDirectoViewModel
            {
                Alcance = "seleccionados",
                ValorPorcentaje = 10,
                ProductoIdsText = ""
            });

        Assert.False(resultado.Exitoso);
    }

    [Fact]
    public async Task AplicarCambioDirecto_FiltradosSinFiltrosJson_RetornaNoExitoso()
    {
        var resultado = await _service.AplicarCambioPrecioDirectoAsync(
            new AplicarCambioPrecioDirectoViewModel
            {
                Alcance = "filtrados",
                ValorPorcentaje = 10,
                FiltrosJson = null
            });

        Assert.False(resultado.Exitoso);
    }

    [Fact]
    public async Task AplicarCambioDirecto_FiltradosFiltrosJsonInvalido_RetornaNoExitoso()
    {
        var resultado = await _service.AplicarCambioPrecioDirectoAsync(
            new AplicarCambioPrecioDirectoViewModel
            {
                Alcance = "filtrados",
                ValorPorcentaje = 10,
                FiltrosJson = "{ invalid json"
            });

        Assert.False(resultado.Exitoso);
    }

    [Fact]
    public async Task AplicarCambioDirecto_ProductoIdInexistente_RetornaNoExitoso()
    {
        var resultado = await _service.AplicarCambioPrecioDirectoAsync(
            new AplicarCambioPrecioDirectoViewModel
            {
                Alcance = "seleccionados",
                ValorPorcentaje = 10,
                ProductoIdsText = "99999"
            });

        Assert.False(resultado.Exitoso);
    }

    // -------------------------------------------------------------------------
    // Happy path
    // -------------------------------------------------------------------------

    [Fact]
    public async Task AplicarCambioDirecto_Seleccionados10Pct_ActualizaPrecioVenta()
    {
        var prod = await SeedProductoAsync(precioVenta: 100m);

        var resultado = await _service.AplicarCambioPrecioDirectoAsync(
            new AplicarCambioPrecioDirectoViewModel
            {
                Alcance = "seleccionados",
                ValorPorcentaje = 10m,
                ProductoIdsText = prod.Id.ToString(),
                Motivo = "test aumento"
            });

        Assert.True(resultado.Exitoso);
        Assert.Equal(1, resultado.ProductosActualizados);

        _context.ChangeTracker.Clear();
        var prodBd = await _context.Productos.FirstAsync(p => p.Id == prod.Id);
        Assert.Equal(110m, prodBd.PrecioVenta); // 100 * 1.10
    }

    [Fact]
    public async Task AplicarCambioDirecto_CreaHistoricoYEvento()
    {
        var prod = await SeedProductoAsync(precioVenta: 100m);

        await _service.AplicarCambioPrecioDirectoAsync(
            new AplicarCambioPrecioDirectoViewModel
            {
                Alcance = "seleccionados",
                ValorPorcentaje = 10m,
                ProductoIdsText = prod.Id.ToString()
            });

        var historico = await _context.PreciosHistoricos
            .FirstOrDefaultAsync(h => h.ProductoId == prod.Id);
        Assert.NotNull(historico);
        Assert.Equal(100m, historico!.PrecioVentaAnterior);
        Assert.Equal(110m, historico.PrecioVentaNuevo);

        var evento = await _context.CambioPrecioEventos.FirstOrDefaultAsync();
        Assert.NotNull(evento);
        Assert.Equal(1, evento!.CantidadProductos);
    }

    [Fact]
    public async Task AplicarCambioDirecto_PrecioNegativo_RetornaNoExitoso()
    {
        var prod = await SeedProductoAsync(precioVenta: 100m);

        // -200% → precio negativo
        var resultado = await _service.AplicarCambioPrecioDirectoAsync(
            new AplicarCambioPrecioDirectoViewModel
            {
                Alcance = "seleccionados",
                ValorPorcentaje = -200m,
                ProductoIdsText = prod.Id.ToString()
            });

        Assert.False(resultado.Exitoso);
    }

    // Backlog de la auditoria QA: el cambio directo del catalogo solo rechazaba precios NEGATIVOS; un -100 % dejaba
    // el producto en cero y lo publicaba.
    [Fact]
    public async Task AplicarCambioDirecto_PrecioResultanteCero_RetornaNoExitoso_YNoCambiaNada()
    {
        var prod = await SeedProductoAsync(precioVenta: 100m);

        var resultado = await _service.AplicarCambioPrecioDirectoAsync(
            new AplicarCambioPrecioDirectoViewModel
            {
                Alcance = "seleccionados",
                ValorPorcentaje = -100m,
                ProductoIdsText = prod.Id.ToString()
            });

        Assert.False(resultado.Exitoso);
        Assert.Contains("cero o negativos", resultado.Mensaje);
        _context.ChangeTracker.Clear();
        Assert.Equal(100m, (await _context.Productos.AsNoTracking().SingleAsync(p => p.Id == prod.Id)).PrecioVenta);
        Assert.Empty(await _context.Set<PrecioHistorico>().AsNoTracking().Where(h => h.ProductoId == prod.Id).ToListAsync());
    }

    [Fact]
    public async Task AplicarCambioDirecto_DisminucionLegitima_SigueFuncionando()
    {
        var prod = await SeedProductoAsync(precioVenta: 100m);

        var resultado = await _service.AplicarCambioPrecioDirectoAsync(
            new AplicarCambioPrecioDirectoViewModel
            {
                Alcance = "seleccionados",
                ValorPorcentaje = -99m,
                ProductoIdsText = prod.Id.ToString()
            });

        Assert.True(resultado.Exitoso);
        _context.ChangeTracker.Clear();
        Assert.Equal(1m, (await _context.Productos.AsNoTracking().SingleAsync(p => p.Id == prod.Id)).PrecioVenta);
    }

    [Fact]
    public async Task AplicarCambioDirecto_Disminucion_ActualizaCorrectamente()
    {
        var prod = await SeedProductoAsync(precioVenta: 200m);

        var resultado = await _service.AplicarCambioPrecioDirectoAsync(
            new AplicarCambioPrecioDirectoViewModel
            {
                Alcance = "seleccionados",
                ValorPorcentaje = -10m,
                ProductoIdsText = prod.Id.ToString()
            });

        Assert.True(resultado.Exitoso);
        _context.ChangeTracker.Clear();
        var prodBd = await _context.Productos.FirstAsync(p => p.Id == prod.Id);
        Assert.Equal(180m, prodBd.PrecioVenta); // 200 * (1 + (-10/100)) = 200 * 0.9 = 180
    }

    [Theory]
    [InlineData("porcentaje", 10, "none", 100, 110)]
    [InlineData("porcentaje", 10, "entero", 103.4, 114)]       // 113.74 -> 114
    [InlineData("porcentaje", 10, "99", 100, 110.99)]            // 110.00 -> 110.99
    [InlineData("montofijo", 50, "none", 100, 150)]
    [InlineData("MontoFijo", 100, "99", 12500, 12600.99)]
    public void CalcularPrecioBase_AplicaTipoYRedondeo(string tipo, decimal valor, string redondeo, decimal anterior, decimal esperado)
    {
        Assert.Equal(esperado, PrecioService.CalcularPrecioBase(anterior, tipo, valor, redondeo));
    }

    [Fact]
    public async Task AplicarCambioDirecto_MontoFijoConRedondeo_CoincideConLaVistaPrevia()
    {
        var prod = await SeedProductoAsync(precioVenta: 12500m);

        var filas = await _service.SimularCambioPrecioBaseAsync("montofijo", 100m, "99", productoIds: new List<int> { prod.Id });
        var fila = Assert.Single(filas);
        Assert.Equal(12600.99m, fila.PrecioNuevo);

        var resultado = await _service.AplicarCambioPrecioDirectoAsync(
            new AplicarCambioPrecioDirectoViewModel
            {
                Alcance = "seleccionados",
                ValorPorcentaje = 100m,
                TipoCambio = "montofijo",
                Redondeo = "99",
                ProductoIdsText = prod.Id.ToString()
            });

        Assert.True(resultado.Exitoso);
        _context.ChangeTracker.Clear();
        var prodBd = await _context.Productos.FirstAsync(p => p.Id == prod.Id);
        Assert.Equal(fila.PrecioNuevo, prodBd.PrecioVenta);

        // El evento no guarda "100" como si fuera un porcentaje: guarda el % efectivo.
        var evento = await _context.CambioPrecioEventos.FirstAsync();
        Assert.Equal(Math.Round((12600.99m - 12500m) / 12500m * 100m, 2), evento.ValorPorcentaje);
    }

    // -------------------------------------------------------------------------
    // N-04: cambio directo sobre una lista (solo esa lista; deshacerlo la restaura)
    // -------------------------------------------------------------------------

    private async Task<int> SeedListaAsync(Producto? conFila = null, decimal precio = 90m, decimal costo = 60m)
    {
        var lista = new ListaPrecio { Codigo = Guid.NewGuid().ToString("N")[..6], Nombre = "Mayorista", Activa = true };
        _context.ListasPrecios.Add(lista);
        await _context.SaveChangesAsync();
        if (conFila != null)
        {
            _context.ProductosPrecios.Add(new ProductoPrecioLista
            {
                ProductoId = conFila.Id, ListaId = lista.Id, Precio = precio, Costo = costo,
                MargenValor = precio - costo, MargenPorcentaje = 50m, EsManual = false, EsVigente = true,
                VigenciaDesde = DateTime.UtcNow.AddDays(-1), CreadoPor = "seed"
            });
            await _context.SaveChangesAsync();
        }
        _context.ChangeTracker.Clear();
        return lista.Id;
    }

    private async Task<ResultadoAplicacionPrecios> CambioSobreListaAsync(int productoId, int listaId, decimal porcentaje = 10m)
    {
        _context.ChangeTracker.Clear();
        var r = await _service.AplicarCambioPrecioDirectoAsync(new AplicarCambioPrecioDirectoViewModel
        {
            Alcance = "seleccionados", ProductoIdsText = productoId.ToString(), ValorPorcentaje = porcentaje,
            ListaPrecioId = listaId, Motivo = "N-04"
        });
        _context.ChangeTracker.Clear();
        return r;
    }

    private Task<List<ProductoPrecioLista>> VigentesListaAsync(int productoId, int listaId) =>
        _context.ProductosPrecios.AsNoTracking()
            .Where(p => p.ProductoId == productoId && p.ListaId == listaId && p.EsVigente && !p.IsDeleted).ToListAsync();

    private Task<Producto> ProductoAsync(int id) => _context.Productos.AsNoTracking().SingleAsync(p => p.Id == id);

    [Fact]
    public async Task N04_CambioSobreLista_CambiaSoloLaFilaDeEsaLista_NoElPrecioBase()
    {
        var prod = await SeedProductoAsync(precioVenta: 100m);
        var lista = await SeedListaAsync(prod, precio: 90m);

        var r = await CambioSobreListaAsync(prod.Id, lista);

        Assert.True(r.Exitoso, r.Mensaje);
        Assert.Equal(1, r.ProductosActualizados);
        Assert.Equal(99m, Assert.Single(await VigentesListaAsync(prod.Id, lista)).Precio);
        Assert.Equal(100m, (await ProductoAsync(prod.Id)).PrecioVenta);
        // El historial es del precio base: un cambio de la lista no lo toca (ni lo deja revertible desde ahí).
        Assert.Empty(await _context.PreciosHistoricos.AsNoTracking().ToListAsync());
        var evento = await _context.CambioPrecioEventos.AsNoTracking().Include(e => e.Detalles).SingleAsync();
        Assert.Equal(lista, evento.ListaPrecioId);
        Assert.Equal((90m, 99m), (evento.Detalles.Single().PrecioAnterior, evento.Detalles.Single().PrecioNuevo));
    }

    [Fact]
    public async Task N04_CambioSinLista_SigueCambiandoElPrecioBaseYSuHistorial()
    {
        var prod = await SeedProductoAsync(precioVenta: 100m);
        var lista = await SeedListaAsync(prod, precio: 90m);

        var r = await _service.AplicarCambioPrecioDirectoAsync(new AplicarCambioPrecioDirectoViewModel
        {
            Alcance = "seleccionados", ProductoIdsText = prod.Id.ToString(), ValorPorcentaje = 10m
        });

        Assert.True(r.Exitoso, r.Mensaje);
        _context.ChangeTracker.Clear();
        Assert.Equal(110m, (await ProductoAsync(prod.Id)).PrecioVenta);
        Assert.True(Assert.Single(await _context.PreciosHistoricos.AsNoTracking().ToListAsync()).PuedeRevertirse);
        Assert.Equal(90m, Assert.Single(await VigentesListaAsync(prod.Id, lista)).Precio);
    }

    [Fact]
    public async Task N04_DeshacerCambioSobreLista_EnPesos_RestauraLaFilaAnterior_YNoTocaElBase()
    {
        var prod = await SeedProductoAsync(precioVenta: 100m);
        var lista = await SeedListaAsync(prod, precio: 90m, costo: 60m);
        var evento = (await CambioSobreListaAsync(prod.Id, lista)).CambioPrecioEventoId!.Value;

        var (exitoso, mensaje, reversionId) = await _service.RevertirCambioPrecioEventoAsync(evento);

        Assert.True(exitoso, mensaje);
        _context.ChangeTracker.Clear();
        var fila = Assert.Single(await VigentesListaAsync(prod.Id, lista));
        Assert.Equal((90m, 60m, 30m), (fila.Precio, fila.Costo, fila.MargenValor));
        Assert.Equal(100m, (await ProductoAsync(prod.Id)).PrecioVenta);
        Assert.Empty(await _context.PreciosHistoricos.AsNoTracking().ToListAsync());
        var reversion = await _context.CambioPrecioEventos.AsNoTracking().Include(e => e.Detalles).SingleAsync(e => e.Id == reversionId);
        Assert.Equal(lista, reversion.ListaPrecioId);
        Assert.Equal((99m, 90m), (reversion.Detalles.Single().PrecioAnterior, reversion.Detalles.Single().PrecioNuevo));
        Assert.NotNull((await _context.CambioPrecioEventos.AsNoTracking().SingleAsync(e => e.Id == evento)).RevertidoEn);
    }

    [Fact]
    public async Task N04_ProductoQueNoEstabaEnLaLista_DeshacerCierraSuFila_YRigeOtraVezElBase()
    {
        var prod = await SeedProductoAsync(precioVenta: 100m);
        var lista = await SeedListaAsync();
        var evento = (await CambioSobreListaAsync(prod.Id, lista)).CambioPrecioEventoId!.Value;
        Assert.Equal(110m, Assert.Single(await VigentesListaAsync(prod.Id, lista)).Precio);   // parte del precio base

        var (exitoso, mensaje, _) = await _service.RevertirCambioPrecioEventoAsync(evento);

        Assert.True(exitoso, mensaje);
        _context.ChangeTracker.Clear();
        Assert.Empty(await VigentesListaAsync(prod.Id, lista));
        Assert.Equal(100m, (await ProductoAsync(prod.Id)).PrecioVenta);
    }

    [Fact]
    public async Task N04_DeshacerCambioSobreLista_EnPesos_ConUnPrecioPosterior_NoPisaNada()
    {
        var prod = await SeedProductoAsync(precioVenta: 100m);
        var lista = await SeedListaAsync(prod, precio: 90m);
        var evento = (await CambioSobreListaAsync(prod.Id, lista)).CambioPrecioEventoId!.Value;
        await _service.SetPrecioManualAsync(prod.Id, lista, 140m, 60m);
        _context.ChangeTracker.Clear();

        var (exitoso, mensaje, _) = await _service.RevertirCambioPrecioEventoAsync(evento);

        Assert.False(exitoso);
        Assert.Contains("el precio de la lista cambió", mensaje);
        _context.ChangeTracker.Clear();
        Assert.Equal(140m, Assert.Single(await VigentesListaAsync(prod.Id, lista)).Precio);
        Assert.Null((await _context.CambioPrecioEventos.AsNoTracking().SingleAsync(e => e.Id == evento)).RevertidoEn);
    }

    [Fact]
    public async Task N04_EventoSobreListaAnteriorALaCorreccion_EnPesos_NoSeDeshace()
    {
        // Lo que dejaba el código anterior: lista y base con el precio nuevo, e historial del base en el instante del evento.
        var prod = await SeedProductoAsync(precioVenta: 100m);
        var lista = await SeedListaAsync(prod, precio: 90m);
        var evento = (await CambioSobreListaAsync(prod.Id, lista)).CambioPrecioEventoId!.Value;
        var e = await _context.CambioPrecioEventos.AsNoTracking().SingleAsync(x => x.Id == evento);
        await _context.Productos.Where(p => p.Id == prod.Id).ExecuteUpdateAsync(s => s.SetProperty(p => p.PrecioVenta, 99m));
        _context.PreciosHistoricos.Add(new PrecioHistorico
        {
            ProductoId = prod.Id, PrecioCompraAnterior = 60m, PrecioCompraNuevo = 60m, PrecioVentaAnterior = 90m, PrecioVentaNuevo = 99m,
            MotivoCambio = e.Motivo, FechaCambio = e.Fecha, UsuarioModificacion = "testuser", PuedeRevertirse = true
        });
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();

        var (exitoso, mensaje, _) = await _service.RevertirCambioPrecioEventoAsync(evento);

        Assert.False(exitoso);
        Assert.Equal(PrecioService.MensajeEventoListaSinBase, mensaje);
        _context.ChangeTracker.Clear();
        Assert.Equal(99m, (await ProductoAsync(prod.Id)).PrecioVenta);
        Assert.Equal(99m, Assert.Single(await VigentesListaAsync(prod.Id, lista)).Precio);
    }

    [Fact]
    public async Task SimularCambioPrecioBase_PorMarca_SoloActivosDeEsaMarca()
    {
        var a = await SeedProductoAsync(precioVenta: 100m);
        var b = await SeedProductoAsync(precioVenta: 200m);
        var inactivo = await SeedProductoAsync(precioVenta: 300m);
        inactivo.MarcaId = a.MarcaId;
        inactivo.Activo = false;
        await _context.SaveChangesAsync();

        var filas = await _service.SimularCambioPrecioBaseAsync("porcentaje", 10m, "none",
            marcaIds: new List<int> { a.MarcaId });

        var fila = Assert.Single(filas);
        Assert.Equal(a.Id, fila.ProductoId);
        Assert.Equal(110m, fila.PrecioNuevo);
        Assert.DoesNotContain(filas, f => f.ProductoId == b.Id || f.ProductoId == inactivo.Id);
    }
}

file sealed class StubCurrentUserServiceCambioDirecto : ICurrentUserService
{
    public string GetUsername() => "testuser";
    public string GetUserId() => "user-test";
    public string GetEmail() => "test@test.com";
    public bool IsAuthenticated() => true;
    public bool IsInRole(string role) => false;
    public bool HasPermission(string modulo, string accion) => true;
    public string GetIpAddress() => "127.0.0.1";
}
