using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Tests de integración para ProveedorService.
/// Cubren CreateAsync (CUIT único, asociaciones), DeleteAsync (restricciones
/// por órdenes y cheques vigentes, soft-delete), ExistsCuitAsync y
/// GetProductosProveedorAsync.
/// </summary>
public class ProveedorServiceTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly AppDbContext _context;
    private readonly ProveedorService _service;

    public ProveedorServiceTests()
    {
        _connection = new SqliteConnection($"DataSource={Guid.NewGuid():N};Mode=Memory;Cache=Shared");
        _connection.Open();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;

        _context = new AppDbContext(options);
        _context.Database.EnsureCreated();

        _service = new ProveedorService(_context, NullLogger<ProveedorService>.Instance);
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    // -------------------------------------------------------------------------
    // Helpers
    // -------------------------------------------------------------------------

    private static long _cuitSeq;

    // CUIT único y con dígito verificador válido. Antes salía de un GUID hex: si los 11 caracteres
    // resultaban numéricos (~0,6 %), el validador real del servicio lo rechazaba y el test era intermitente.
    private static string UniqueCuit()
        => CuitValido("30" + Interlocked.Increment(ref _cuitSeq).ToString("D8"));

    private async Task<Proveedor> SeedProveedorAsync(string? cuit = null)
    {
        cuit ??= UniqueCuit();
        var proveedor = new Proveedor
        {
            Cuit = cuit,
            RazonSocial = "Proveedor-" + cuit,
            Activo = true
        };
        _context.Set<Proveedor>().Add(proveedor);
        await _context.SaveChangesAsync();
        await _context.Entry(proveedor).ReloadAsync();
        return proveedor;
    }

    private async Task<Producto> SeedProductoAsync()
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
            Activo = true
        };
        _context.Set<Producto>().Add(producto);
        await _context.SaveChangesAsync();
        return producto;
    }

    // -------------------------------------------------------------------------
    // CreateAsync
    // -------------------------------------------------------------------------

    [Fact]
    public async Task Create_ProveedorNuevo_Persiste()
    {
        var cuit = UniqueCuit();
        var proveedor = new Proveedor
        {
            Cuit = cuit,
            RazonSocial = "Test SA",
            Activo = true,
            ProveedorProductos = new List<ProveedorProducto>(),
            ProveedorMarcas = new List<ProveedorMarca>(),
            ProveedorCategorias = new List<ProveedorCategoria>()
        };

        await _service.CreateAsync(proveedor);

        Assert.True(proveedor.Id > 0);
        var bd = await _context.Set<Proveedor>().FirstOrDefaultAsync(p => p.Id == proveedor.Id);
        Assert.NotNull(bd);
        Assert.Equal(cuit, bd!.Cuit);
    }

    [Fact]
    public async Task Create_CuitDuplicado_LanzaExcepcion()
    {
        var cuit = UniqueCuit();
        await SeedProveedorAsync(cuit);

        var duplicado = new Proveedor
        {
            Cuit = cuit,
            RazonSocial = "Otro SA",
            Activo = true,
            ProveedorProductos = new List<ProveedorProducto>(),
            ProveedorMarcas = new List<ProveedorMarca>(),
            ProveedorCategorias = new List<ProveedorCategoria>()
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.CreateAsync(duplicado));
    }

    [Fact]
    public async Task Create_ConProductoAsociado_GuardaRelacion()
    {
        var producto = await SeedProductoAsync();
        var cuit = UniqueCuit();

        var proveedor = new Proveedor
        {
            Cuit = cuit,
            RazonSocial = "Proveedor con producto",
            Activo = true,
            ProveedorProductos = new List<ProveedorProducto>
            {
                new() { ProductoId = producto.Id }
            },
            ProveedorMarcas = new List<ProveedorMarca>(),
            ProveedorCategorias = new List<ProveedorCategoria>()
        };

        await _service.CreateAsync(proveedor);

        var relacion = await _context.Set<ProveedorProducto>()
            .FirstOrDefaultAsync(pp => pp.ProveedorId == proveedor.Id && pp.ProductoId == producto.Id);
        Assert.NotNull(relacion);
    }

    [Fact]
    public async Task Create_ProductoDuplicadoEnLista_DeduplicaAntesDePersistir()
    {
        var producto = await SeedProductoAsync();
        var cuit = UniqueCuit();

        // Mismo producto dos veces — PrepareAssociationsForCreate debe deduplicar
        var proveedor = new Proveedor
        {
            Cuit = cuit,
            RazonSocial = "Proveedor dup",
            Activo = true,
            ProveedorProductos = new List<ProveedorProducto>
            {
                new() { ProductoId = producto.Id },
                new() { ProductoId = producto.Id }
            },
            ProveedorMarcas = new List<ProveedorMarca>(),
            ProveedorCategorias = new List<ProveedorCategoria>()
        };

        await _service.CreateAsync(proveedor);

        var count = await _context.Set<ProveedorProducto>()
            .CountAsync(pp => pp.ProveedorId == proveedor.Id && pp.ProductoId == producto.Id);
        Assert.Equal(1, count);
    }

    // -------------------------------------------------------------------------
    // ExistsCuitAsync
    // -------------------------------------------------------------------------

    [Fact]
    public async Task ExistsCuit_CuitExistente_ReturnsTrue()
    {
        var proveedor = await SeedProveedorAsync();
        var existe = await _service.ExistsCuitAsync(proveedor.Cuit);
        Assert.True(existe);
    }

    [Fact]
    public async Task ExistsCuit_CuitNoExistente_ReturnsFalse()
    {
        var existe = await _service.ExistsCuitAsync("99999999999");
        Assert.False(existe);
    }

    [Fact]
    public async Task ExistsCuit_ExcluyendoMismoId_ReturnsFalse()
    {
        var proveedor = await SeedProveedorAsync();
        // Al actualizar el mismo registro, no debe considerarse duplicado
        var existe = await _service.ExistsCuitAsync(proveedor.Cuit, proveedor.Id);
        Assert.False(existe);
    }

    // -------------------------------------------------------------------------
    // DeleteAsync
    // -------------------------------------------------------------------------

    [Fact]
    public async Task Delete_ProveedorSinDependencias_SoftDelete()
    {
        var proveedor = await SeedProveedorAsync();

        var resultado = await _service.DeleteAsync(proveedor.Id);

        Assert.True(resultado);
        var bd = await _context.Set<Proveedor>()
            .IgnoreQueryFilters()
            .FirstAsync(p => p.Id == proveedor.Id);
        Assert.True(bd.IsDeleted);
    }

    [Fact]
    public async Task Delete_ProveedorNoExiste_RetornaFalse()
    {
        var resultado = await _service.DeleteAsync(99999);
        Assert.False(resultado);
    }

    [Fact]
    public async Task OrdenesAbiertas_CuentaLasNoRecibidasNiCanceladas_YEsperandoLasYaMandadas()
    {
        var uno = await SeedProveedorAsync();
        var dos = await SeedProveedorAsync();
        var sinAbiertas = await SeedProveedorAsync();
        var n = 0;
        void Orden(int proveedorId, EstadoOrdenCompra estado, bool eliminada = false) =>
            _context.Set<OrdenCompra>().Add(new OrdenCompra
            {
                Numero = $"OC-ABI-{++n:0000}",
                ProveedorId = proveedorId,
                Estado = estado,
                FechaEmision = DateTime.UtcNow,
                IsDeleted = eliminada
            });
        Orden(uno.Id, EstadoOrdenCompra.Borrador);
        Orden(uno.Id, EstadoOrdenCompra.Enviada);
        Orden(uno.Id, EstadoOrdenCompra.Confirmada);
        Orden(uno.Id, EstadoOrdenCompra.EnTransito);
        Orden(uno.Id, EstadoOrdenCompra.Recibida);
        Orden(uno.Id, EstadoOrdenCompra.Cancelada);
        Orden(uno.Id, EstadoOrdenCompra.Confirmada, eliminada: true);
        Orden(dos.Id, EstadoOrdenCompra.Borrador);
        Orden(sinAbiertas.Id, EstadoOrdenCompra.Recibida);
        await _context.SaveChangesAsync();

        var todas = await _service.ObtenerOrdenesAbiertasAsync();
        var pedidas = await _service.ObtenerOrdenesAbiertasAsync(new[] { dos.Id, sinAbiertas.Id });

        Assert.Equal(new OrdenesAbiertasProveedor(4, 3), todas[uno.Id]);
        Assert.Equal(new OrdenesAbiertasProveedor(1, 0), todas[dos.Id]);
        Assert.DoesNotContain(sinAbiertas.Id, todas.Keys);
        Assert.Equal(new[] { dos.Id }, pedidas.Keys);
        Assert.Empty(await _service.ObtenerOrdenesAbiertasAsync(Array.Empty<int>()));
    }

    [Fact]
    public async Task Delete_ConOrdenCompraAsociada_LanzaExcepcion()
    {
        var proveedor = await SeedProveedorAsync();

        _context.Set<OrdenCompra>().Add(new OrdenCompra
        {
            Numero = "OC-DEL-0001",
            ProveedorId = proveedor.Id,
            Estado = EstadoOrdenCompra.Borrador,
            FechaEmision = DateTime.UtcNow
        });
        await _context.SaveChangesAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.DeleteAsync(proveedor.Id));

        // El proveedor no debe haber sido eliminado
        var bd = await _context.Set<Proveedor>().FirstAsync(p => p.Id == proveedor.Id);
        Assert.False(bd.IsDeleted);
    }

    [Fact]
    public async Task Delete_ConChequeVigente_LanzaExcepcion()
    {
        var proveedor = await SeedProveedorAsync();

        _context.Set<Cheque>().Add(new Cheque
        {
            ProveedorId = proveedor.Id,
            Numero = "CHQ-0001",
            Banco = "Banco Test",
            Monto = 1000m,
            FechaEmision = TheBuryProject.Services.RelojComercial.Sistema.InicioDiaComercial,
            FechaVencimiento = TheBuryProject.Services.RelojComercial.Sistema.InicioDiaComercial.AddDays(30),
            Estado = EstadoCheque.Emitido // vigente (no Cobrado/Rechazado/Anulado)
        });
        await _context.SaveChangesAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.DeleteAsync(proveedor.Id));
    }

    [Fact]
    public async Task Delete_ConChequeCobrado_Permite()
    {
        var proveedor = await SeedProveedorAsync();

        _context.Set<Cheque>().Add(new Cheque
        {
            ProveedorId = proveedor.Id,
            Numero = "CHQ-0002",
            Banco = "Banco Test",
            Monto = 500m,
            FechaEmision = TheBuryProject.Services.RelojComercial.Sistema.InicioDiaComercial,
            FechaVencimiento = TheBuryProject.Services.RelojComercial.Sistema.InicioDiaComercial.AddDays(30),
            Estado = EstadoCheque.Cobrado // no vigente
        });
        await _context.SaveChangesAsync();

        var resultado = await _service.DeleteAsync(proveedor.Id);
        Assert.True(resultado);
    }

    // -------------------------------------------------------------------------
    // GetProductosProveedorAsync
    // -------------------------------------------------------------------------

    [Fact]
    public async Task GetProductosProveedor_SinRelaciones_RetornaVacio()
    {
        var proveedor = await SeedProveedorAsync();

        var productos = await _service.GetProductosProveedorAsync(proveedor.Id);

        Assert.Empty(productos);
    }

    [Fact]
    public async Task GetProductosProveedor_ConRelaciones_RetornaProductos()
    {
        var producto = await SeedProductoAsync();
        var cuit = UniqueCuit();

        var proveedor = new Proveedor
        {
            Cuit = cuit,
            RazonSocial = "Con productos",
            Activo = true,
            ProveedorProductos = new List<ProveedorProducto>
            {
                new() { ProductoId = producto.Id }
            },
            ProveedorMarcas = new List<ProveedorMarca>(),
            ProveedorCategorias = new List<ProveedorCategoria>()
        };

        await _service.CreateAsync(proveedor);

        var productos = await _service.GetProductosProveedorAsync(proveedor.Id);

        Assert.Single(productos);
        Assert.Equal(producto.Id, productos[0].ProductoId);
    }

    // -------------------------------------------------------------------------
    // GetByIdAsync
    // -------------------------------------------------------------------------

    [Fact]
    public async Task GetById_ProveedorExistente_RetornaProveedor()
    {
        var proveedor = await SeedProveedorAsync();

        var resultado = await _service.GetByIdAsync(proveedor.Id);

        Assert.NotNull(resultado);
        Assert.Equal(proveedor.Cuit, resultado!.Cuit);
    }

    [Fact]
    public async Task GetById_ProveedorNoExiste_RetornaNull()
    {
        var resultado = await _service.GetByIdAsync(99999);
        Assert.Null(resultado);
    }

    [Fact]
    public async Task GetById_ProveedorEliminado_RetornaNull()
    {
        var proveedor = await SeedProveedorAsync();
        await _service.DeleteAsync(proveedor.Id);

        var resultado = await _service.GetByIdAsync(proveedor.Id);
        Assert.Null(resultado);
    }

    // =========================================================================
    // GetAllAsync
    // =========================================================================

    [Fact]
    public async Task GetAll_SinProveedores_RetornaVacio()
    {
        var resultado = await _service.GetAllAsync();
        Assert.Empty(resultado);
    }

    [Fact]
    public async Task GetAll_ConProveedores_DevuelveTodos()
    {
        await SeedProveedorAsync();
        await SeedProveedorAsync();

        var resultado = await _service.GetAllAsync();

        Assert.Equal(2, resultado.Count());
    }

    [Fact]
    public async Task GetAll_ExcluyeEliminados()
    {
        var proveedor = await SeedProveedorAsync();
        await _service.DeleteAsync(proveedor.Id);

        var resultado = await _service.GetAllAsync();

        Assert.Empty(resultado);
    }

    // =========================================================================
    // UpdateAsync
    // =========================================================================

    [Fact]
    public async Task Update_SinRowVersion_LanzaExcepcion()
    {
        var proveedor = await SeedProveedorAsync();
        proveedor.RowVersion = null!;

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.UpdateAsync(proveedor));
    }

    [Fact]
    public async Task Update_HappyPath_ActualizaRazonSocial()
    {
        var proveedor = await SeedProveedorAsync();
        proveedor.RazonSocial = "Nuevo Nombre S.A.";

        await _service.UpdateAsync(proveedor);

        _context.ChangeTracker.Clear();
        var actualizado = await _context.Set<Proveedor>().FirstAsync(p => p.Id == proveedor.Id);
        Assert.Equal("Nuevo Nombre S.A.", actualizado.RazonSocial);
    }

    // =========================================================================
    // CambiarActividadAsync: Desactivar y Reactivar desde la ficha (S-01)
    // =========================================================================

    /// <summary>Un proveedor con un producto, una marca y una categoría asociados, como lo deja el alta.</summary>
    private async Task<Proveedor> SeedProveedorConAsociacionesAsync()
    {
        var producto = await SeedProductoAsync();
        var proveedor = new Proveedor
        {
            Cuit = UniqueCuit(),
            RazonSocial = "Con asociaciones",
            Activo = true,
            ProveedorProductos = new List<ProveedorProducto> { new() { ProductoId = producto.Id } },
            ProveedorMarcas = new List<ProveedorMarca> { new() { MarcaId = producto.MarcaId } },
            ProveedorCategorias = new List<ProveedorCategoria> { new() { CategoriaId = producto.CategoriaId } }
        };
        await _service.CreateAsync(proveedor);
        _context.ChangeTracker.Clear();
        return proveedor;
    }

    /// <summary>Las filas de asociación (con su Id): si se borraran y volvieran a crear, cambiarían los Id.</summary>
    private async Task<string> AsociacionesAsync(int proveedorId)
    {
        var productos = await _context.Set<ProveedorProducto>().AsNoTracking().IgnoreQueryFilters()
            .Where(x => x.ProveedorId == proveedorId).OrderBy(x => x.Id).Select(x => $"P{x.Id}:{x.ProductoId}:{x.IsDeleted}").ToListAsync();
        var marcas = await _context.Set<ProveedorMarca>().AsNoTracking().IgnoreQueryFilters()
            .Where(x => x.ProveedorId == proveedorId).OrderBy(x => x.Id).Select(x => $"M{x.Id}:{x.MarcaId}:{x.IsDeleted}").ToListAsync();
        var categorias = await _context.Set<ProveedorCategoria>().AsNoTracking().IgnoreQueryFilters()
            .Where(x => x.ProveedorId == proveedorId).OrderBy(x => x.Id).Select(x => $"C{x.Id}:{x.CategoriaId}:{x.IsDeleted}").ToListAsync();
        return string.Join(",", productos.Concat(marcas).Concat(categorias));
    }

    private async Task<Proveedor> LeerProveedorAsync(int id)
    {
        _context.ChangeTracker.Clear();
        return await _context.Set<Proveedor>().AsNoTracking().FirstAsync(p => p.Id == id);
    }

    [Fact]
    public async Task CambiarActividad_DesactivarYReactivar_NoTocaProductosMarcasNiCategorias()
    {
        var proveedor = await SeedProveedorConAsociacionesAsync();
        var antes = await AsociacionesAsync(proveedor.Id);
        Assert.Equal(3, antes.Split(',').Length);

        var desactivado = await _service.CambiarActividadAsync(proveedor.Id, false, (await LeerProveedorAsync(proveedor.Id)).RowVersion);

        Assert.Equal(new TheBuryProject.Services.Interfaces.ProveedorCambioActividad("Con asociaciones", true), desactivado);
        var leido = await LeerProveedorAsync(proveedor.Id);
        Assert.False(leido.Activo);
        Assert.NotNull(leido.UpdatedAt); // la auditoría del guardado (UpdatedAt y UpdatedBy)
        Assert.Equal(antes, await AsociacionesAsync(proveedor.Id));

        var reactivado = await _service.CambiarActividadAsync(proveedor.Id, true, leido.RowVersion);

        Assert.True(reactivado!.Cambio);
        Assert.True((await LeerProveedorAsync(proveedor.Id)).Activo);
        Assert.Equal(antes, await AsociacionesAsync(proveedor.Id));
    }

    [Fact]
    public async Task CambiarActividad_ConUnaVersionVieja_LoRechaza_YNoCambiaNada()
    {
        var proveedor = await SeedProveedorConAsociacionesAsync();
        var vieja = (await LeerProveedorAsync(proveedor.Id)).RowVersion;
        // Otra persona guardó el proveedor mientras tanto: la versión de la base ya no es la que vio quien desactiva.
        var nueva = vieja.Select(b => (byte)(b ^ 0xFF)).ToArray();
        await _context.Set<Proveedor>().Where(p => p.Id == proveedor.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.RowVersion, nueva));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CambiarActividadAsync(proveedor.Id, false, vieja));

        Assert.Contains("otra persona modificó a Con asociaciones", ex.Message);
        // El cambio rechazado no queda pendiente en el contexto.
        Assert.DoesNotContain(_context.ChangeTracker.Entries<Proveedor>(), e => e.State == EntityState.Modified);
        var leido = await LeerProveedorAsync(proveedor.Id);
        Assert.True(leido.Activo);
        Assert.Null(leido.UpdatedAt);
        Assert.Equal(3, (await AsociacionesAsync(proveedor.Id)).Split(',').Length);
    }

    [Fact]
    public async Task CambiarActividad_SiYaEstabaAsi_NoGuardaNada()
    {
        var proveedor = await SeedProveedorAsync();

        var resultado = await _service.CambiarActividadAsync(proveedor.Id, true, proveedor.RowVersion);

        Assert.False(resultado!.Cambio);
        var leido = await LeerProveedorAsync(proveedor.Id);
        Assert.True(leido.Activo);
        Assert.Null(leido.UpdatedAt);
    }

    [Fact]
    public async Task CambiarActividad_ProveedorInexistenteOEliminado_DevuelveNull()
    {
        var eliminado = await SeedProveedorAsync();
        await _service.DeleteAsync(eliminado.Id);

        Assert.Null(await _service.CambiarActividadAsync(99999, false, new byte[8]));
        Assert.Null(await _service.CambiarActividadAsync(eliminado.Id, false, eliminado.RowVersion));
    }

    [Fact]
    public async Task CambiarActividad_SinVersion_Lanza()
    {
        var proveedor = await SeedProveedorAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CambiarActividadAsync(proveedor.Id, false, Array.Empty<byte>()));
        Assert.True((await LeerProveedorAsync(proveedor.Id)).Activo);
    }

    [Fact]
    public async Task GetActividad_DevuelveElEstadoYLaVersion_YNullSiNoExiste()
    {
        var proveedor = await SeedProveedorAsync();

        var actividad = await _service.GetActividadAsync(proveedor.Id);

        Assert.True(actividad!.Activo);
        Assert.Equal(proveedor.RowVersion, actividad.RowVersion);
        Assert.Null(await _service.GetActividadAsync(99999));
    }

    // =========================================================================
    // Dígito verificador del CUIT: se exige al crear y cuando el CUIT cambia
    // =========================================================================

    private static string CuitValido(string primerosDiez)
    {
        int[] mult = { 5, 4, 3, 2, 7, 6, 5, 4, 3, 2 };
        var suma = 0;
        for (var i = 0; i < 10; i++) suma += (primerosDiez[i] - '0') * mult[i];
        var d = 11 - suma % 11;
        d = d == 11 ? 0 : d == 10 ? 9 : d;
        return primerosDiez + d;
    }

    private static string CuitConVerificadorIncorrecto(string primerosDiez)
        => primerosDiez + ((CuitValido(primerosDiez)[10] - '0' + 1) % 10);

    [Fact]
    public async Task Create_CuitConVerificadorIncorrecto_Lanza_IndicandoElCorrecto()
    {
        var invalido = CuitConVerificadorIncorrecto("3071442109");
        var correcto = CuitValido("3071442109")[10];

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.CreateAsync(new Proveedor { Cuit = invalido, RazonSocial = "X", Activo = true }));

        // Dice qué número cambiar y por cuál, no solo «el dígito verificador».
        Assert.Contains($"el último tendría que ser {correcto} y no {invalido[10]}", ex.Message);
        Assert.False(await _context.Set<Proveedor>().AnyAsync(p => p.Cuit == invalido));
    }

    [Fact]
    public async Task Create_CuitValido_Crea()
    {
        var cuit = CuitValido("3071442109");

        await _service.CreateAsync(new Proveedor { Cuit = cuit, RazonSocial = "X", Activo = true });

        Assert.True(await _context.Set<Proveedor>().AnyAsync(p => p.Cuit == cuit));
    }

    [Fact]
    public async Task Create_CuitDelExterior_PrefijoNoHabitual_SoloMiraElVerificador()
    {
        var cuit = CuitValido("5512345678"); // prefijo 55: CUIT país que AFIP emite a entidades del exterior

        await _service.CreateAsync(new Proveedor { Cuit = cuit, RazonSocial = "Exterior", Activo = true });

        Assert.True(await _context.Set<Proveedor>().AnyAsync(p => p.Cuit == cuit));
    }

    [Fact]
    public async Task Update_CuitAntiguoInvalido_SinCambiarElCuit_SigueEditable()
    {
        var antiguo = CuitConVerificadorIncorrecto("2222222222");
        var proveedor = await SeedProveedorAsync(antiguo);
        proveedor.RazonSocial = "Nombre corregido";

        await _service.UpdateAsync(proveedor);

        _context.ChangeTracker.Clear();
        Assert.Equal("Nombre corregido", (await _context.Set<Proveedor>().FirstAsync(p => p.Id == proveedor.Id)).RazonSocial);
    }

    [Fact]
    public async Task Update_CambiarElCuitAOtroInvalido_Lanza()
    {
        var proveedor = await SeedProveedorAsync(CuitConVerificadorIncorrecto("2222222222"));
        proveedor.Cuit = CuitConVerificadorIncorrecto("3071442109");

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.UpdateAsync(proveedor));
    }

    [Fact]
    public async Task Update_CambiarElCuitAUnoValido_Permite()
    {
        var proveedor = await SeedProveedorAsync(CuitConVerificadorIncorrecto("2222222222"));
        var nuevo = CuitValido("3071442109");
        proveedor.Cuit = nuevo;

        await _service.UpdateAsync(proveedor);

        _context.ChangeTracker.Clear();
        Assert.Equal(nuevo, (await _context.Set<Proveedor>().FirstAsync(p => p.Id == proveedor.Id)).Cuit);
    }

    // =========================================================================
    // SearchAsync
    // =========================================================================

    [Fact]
    public async Task Search_SinFiltros_DevuelveTodosLosProveedores()
    {
        await SeedProveedorAsync();
        await SeedProveedorAsync();

        var resultado = await _service.SearchAsync();

        Assert.Equal(2, resultado.Count());
    }

    [Fact]
    public async Task Search_SoloActivos_ExcluyeInactivos()
    {
        var activo = await SeedProveedorAsync();
        var inactivo = await SeedProveedorAsync();
        inactivo.Activo = false;
        _context.Set<Proveedor>().Update(inactivo);
        await _context.SaveChangesAsync();

        var resultado = await _service.SearchAsync(soloActivos: true);

        Assert.All(resultado, p => Assert.True(p.Activo));
        Assert.DoesNotContain(resultado, p => p.Id == inactivo.Id);
    }

    [Fact]
    public async Task Search_PorRazonSocial_FiltraCorrectamente()
    {
        var p1 = await SeedProveedorAsync();
        await SeedProveedorAsync();

        var resultado = await _service.SearchAsync(searchTerm: p1.RazonSocial);

        Assert.Single(resultado);
        Assert.Equal(p1.Id, resultado.First().Id);
    }

    [Fact]
    public async Task Search_PorCuitFormateadoConGuiones_EncuentraElProveedor()
    {
        var p1 = await SeedProveedorAsync("30502680478");
        await SeedProveedorAsync();

        // El listado muestra el CUIT como 30-12345678-9: buscar tal cual se ve debe encontrarlo.
        var resultado = await _service.SearchAsync(searchTerm: " 30-50268047-8 ");

        Assert.Single(resultado);
        Assert.Equal(p1.Id, resultado.First().Id);
    }

    [Fact]
    public async Task SearchPaged_DevuelveSoloLaPaginaPeroTotalesDelFiltroCompleto()
    {
        for (var i = 0; i < 7; i++)
        {
            var p = await SeedProveedorAsync();
            if (i % 2 == 1)
            {
                p.Activo = false;
                _context.Set<Proveedor>().Update(p);
            }
        }
        await _context.SaveChangesAsync();

        var pagina2 = await _service.SearchPagedAsync(null, null, "razonsocial", "asc", pageNumber: 2, pageSize: 3);

        Assert.Equal(3, pagina2.Items.Count);
        Assert.Equal(7, pagina2.Total);
        Assert.Equal(4, pagina2.TotalActivos);
        Assert.Equal(2, pagina2.PageNumber);
    }

    [Fact]
    public async Task SearchPaged_PaginaFueraDeRango_VuelveALaUltima()
    {
        for (var i = 0; i < 5; i++) await SeedProveedorAsync();

        var resultado = await _service.SearchPagedAsync(null, null, null, "asc", pageNumber: 99, pageSize: 2);

        Assert.Equal(3, resultado.PageNumber);
        Assert.Single(resultado.Items);
    }

    [Fact]
    public async Task SearchPaged_PaginasConsecutivas_NoRepitenNiOmiten()
    {
        for (var i = 0; i < 6; i++) await SeedProveedorAsync();

        var ids = new List<int>();
        for (var n = 1; n <= 3; n++)
            ids.AddRange((await _service.SearchPagedAsync(null, null, "cuit", "desc", n, 2)).Items.Select(p => p.Id));

        Assert.Equal(6, ids.Distinct().Count());
    }

    // =========================================================================
    // S-15: búsqueda por contacto y teléfono (P-21) y filtros rápidos del listado (idsPermitidos)
    // =========================================================================

    private async Task<Proveedor> SeedProveedorConContactoAsync(string? contacto, string? telefono)
    {
        var proveedor = await SeedProveedorAsync();
        proveedor.Contacto = contacto;
        proveedor.Telefono = telefono;
        await _context.SaveChangesAsync();
        return proveedor;
    }

    [Fact]
    public async Task Search_PorContacto_EncuentraElProveedor_SinImportarMayusculas()
    {
        var conMarta = await SeedProveedorConContactoAsync("Marta Gómez", null);
        await SeedProveedorConContactoAsync("Rubén Díaz", null);
        await SeedProveedorAsync();

        var resultado = await _service.SearchPagedAsync("  MARTA ", null, null, "asc", 1, 25);

        Assert.Equal(conMarta.Id, Assert.Single(resultado.Items).Id);
        Assert.Equal(1, resultado.Total);
    }

    [Theory]
    [InlineData("487-6543")]      // tal como se ve en el listado
    [InlineData("4876543")]       // sin separadores
    [InlineData("(0341) 487")]    // con la característica entre paréntesis
    [InlineData("0341 4876")]     // con otros espacios que los cargados
    public async Task Search_PorTelefono_EncuentraElProveedor_ConOSinSeparadores(string buscado)
    {
        var conTelefono = await SeedProveedorConContactoAsync(null, "(0341) 487-6543");
        await SeedProveedorConContactoAsync(null, "011 4000-0001");
        await SeedProveedorAsync();

        var pagina = await _service.SearchPagedAsync(buscado, null, null, "asc", 1, 25);
        // Exportar usa la misma búsqueda.
        var exportar = await _service.SearchAsync(buscado);

        Assert.Equal(conTelefono.Id, Assert.Single(pagina.Items).Id);
        Assert.Equal(conTelefono.Id, Assert.Single(exportar).Id);
    }

    [Fact]
    public async Task SearchPaged_ConIdsPermitidos_SoloEsos_YLosTotalesCuentanSoloAEsos()
    {
        var elegidos = new List<int>();
        for (var i = 0; i < 6; i++)
        {
            var p = await SeedProveedorAsync();
            if (i == 5)
            {
                p.Activo = false;
            }
            if (i is 1 or 3 or 5)
            {
                elegidos.Add(p.Id);
            }
        }
        await _context.SaveChangesAsync();

        var todos = await _service.SearchPagedAsync(null, null, "razonsocial", "asc", 1, 2, elegidos.ToHashSet());
        var activos = await _service.SearchPagedAsync(null, true, "razonsocial", "asc", 1, 25, elegidos.ToHashSet());

        // El filtro va sobre todas las páginas: la primera trae 2 de los 3 elegidos y el total es 3.
        Assert.Equal(3, todos.Total);
        Assert.Equal(2, todos.TotalActivos);
        Assert.Equal(2, todos.Items.Count);
        Assert.All(todos.Items, p => Assert.Contains(p.Id, elegidos));
        Assert.Equal(2, activos.Total);
        Assert.Equal(elegidos.Take(2).Order(), activos.Items.Select(p => p.Id).Order());
    }

    [Fact]
    public async Task SearchPaged_ConIdsPermitidosVacio_NoDevuelveNada_YSinIds_NoFiltra()
    {
        await SeedProveedorAsync();
        await SeedProveedorAsync();

        var ninguno = await _service.SearchPagedAsync(null, null, null, "asc", 1, 25, new HashSet<int>());
        var sinFiltro = await _service.SearchPagedAsync(null, null, null, "asc", 1, 25, idsPermitidos: null);

        Assert.Equal(0, ninguno.Total);
        Assert.Empty(ninguno.Items);
        Assert.Equal(2, sinFiltro.Total);
    }

    [Fact]
    public async Task Search_ConIdsPermitidos_YBusqueda_AplicaLasDosCosas()
    {
        var elegido = await SeedProveedorConContactoAsync("Marta Gómez", null);
        await SeedProveedorConContactoAsync("Marta Ruiz", null); // coincide con la búsqueda, pero no está entre los permitidos
        var elegidoSinMarta = await SeedProveedorAsync();

        var resultado = await _service.SearchAsync("marta", idsPermitidos: new[] { elegido.Id, elegidoSinMarta.Id });

        Assert.Equal(elegido.Id, Assert.Single(resultado).Id);
    }

    // =========================================================================
    // CUIT provisional 00000000000 (DEC-07): varios proveedores pueden tenerlo; los reales siguen únicos
    // =========================================================================

    [Fact]
    public async Task Create_VariosProveedoresConCuitProvisional_SeGraban()
    {
        await _service.CreateAsync(new Proveedor { Cuit = ValoresProvisionales.CuitProveedor, RazonSocial = "Sin CUIT Uno", Activo = true });
        await _service.CreateAsync(new Proveedor { Cuit = ValoresProvisionales.CuitProveedor, RazonSocial = "Sin CUIT Dos", Activo = true });

        _context.ChangeTracker.Clear();
        Assert.Equal(2, await _context.Set<Proveedor>().CountAsync(p => p.Cuit == ValoresProvisionales.CuitProveedor));
    }

    [Fact]
    public async Task ExistsCuit_CuitProvisional_NoCuentaComoDuplicado()
    {
        await SeedProveedorAsync(ValoresProvisionales.CuitProveedor);

        Assert.False(await _service.ExistsCuitAsync(ValoresProvisionales.CuitProveedor));
    }

    [Fact]
    public async Task Indice_CuitRealRepetido_LoRechazaLaBase_YElProvisionalNo()
    {
        var real = UniqueCuit();
        await SeedProveedorAsync(real);
        await SeedProveedorAsync(ValoresProvisionales.CuitProveedor);
        await SeedProveedorAsync(ValoresProvisionales.CuitProveedor);

        _context.Set<Proveedor>().Add(new Proveedor { Cuit = real, RazonSocial = "Duplicado real", Activo = true });
        await Assert.ThrowsAsync<DbUpdateException>(() => _context.SaveChangesAsync());
    }

    [Fact]
    public async Task Create_CuitRealRepetido_SigueRechazandose()
    {
        var real = UniqueCuit();
        await SeedProveedorAsync(real);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.CreateAsync(new Proveedor { Cuit = real, RazonSocial = "Otro", Activo = true }));
        Assert.Contains("Ya existe", ex.Message);
    }

    [Fact]
    public async Task Update_ProveedorConCuitProvisional_ConOtroProvisional_Permite()
    {
        await SeedProveedorAsync(ValoresProvisionales.CuitProveedor);
        var proveedor = await SeedProveedorAsync(ValoresProvisionales.CuitProveedor);
        proveedor.RazonSocial = "Editado sin CUIT";

        await _service.UpdateAsync(proveedor);

        _context.ChangeTracker.Clear();
        Assert.Equal("Editado sin CUIT", (await _context.Set<Proveedor>().FirstAsync(p => p.Id == proveedor.Id)).RazonSocial);
    }

    [Fact]
    public async Task Update_CompletarCuitReal_ReemplazaElProvisional()
    {
        var proveedor = await SeedProveedorAsync(ValoresProvisionales.CuitProveedor);
        var real = CuitValido("3071442109");
        proveedor.Cuit = real;

        await _service.UpdateAsync(proveedor);

        _context.ChangeTracker.Clear();
        Assert.Equal(real, (await _context.Set<Proveedor>().FirstAsync(p => p.Id == proveedor.Id)).Cuit);
    }
}
