using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.CalidadDatos;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Detección continua de Calidad de datos (SQLite, datos sintéticos): guardar un maestro abre o resuelve sus
/// inconsistencias, por cualquier camino, sin bloquear el guardado.
/// </summary>
public class CalidadDatosRevalidacionTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly AppDbContext _context;
    private static int _seq;

    public CalidadDatosRevalidacionTests()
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

    private static Cliente NuevoCliente(string? domicilio = "Belgrano 123") => new()
    {
        TipoDocumento = "DNI",
        NumeroDocumento = (30_000_000 + Interlocked.Increment(ref _seq)).ToString(),
        Apellido = "Perez", Nombre = "Ana",
        Domicilio = domicilio!, Localidad = "Ciudad", CodigoArea = "2226", Telefono = "401234",
        CondicionIva = CondicionIvaCliente.ConsumidorFinal,
    };

    private Task<List<InconsistenciaDato>> AbiertasAsync(EntidadMaestra entidad, int id) =>
        _context.InconsistenciasDatos.AsNoTracking()
            .Where(i => i.EntidadTipo == entidad && i.EntidadId == id && i.Estado == EstadoInconsistencia.Abierta)
            .ToListAsync();

    [Fact]
    public async Task Alta_ConDomicilioProvisional_AbreLaInconsistencia_YCorregirlaLaResuelve()
    {
        var cliente = NuevoCliente(ValoresProvisionales.DomicilioCliente);
        _context.Clientes.Add(cliente);
        await _context.SaveChangesAsync();

        var abierta = Assert.Single(await AbiertasAsync(EntidadMaestra.Cliente, cliente.Id));
        Assert.Equal("CLI-DOM-PROVISIONAL", abierta.Regla);
        Assert.Equal(OrigenInconsistencia.Edicion, abierta.Origen);
        Assert.Equal(GravedadInconsistencia.Bloqueante, abierta.Gravedad);

        cliente.Domicilio = "Belgrano 123";
        await _context.SaveChangesAsync();

        Assert.Empty(await AbiertasAsync(EntidadMaestra.Cliente, cliente.Id));
        var resuelta = await _context.InconsistenciasDatos.AsNoTracking().SingleAsync(i => i.EntidadId == cliente.Id);
        Assert.Equal(EstadoInconsistencia.Resuelta, resuelta.Estado);
        Assert.NotNull(resuelta.ResueltaEn);
    }

    [Fact]
    public async Task Corregir_UnDato_DejaAbiertoLoQueSigueMal_YAbreLoNuevo()
    {
        var cliente = NuevoCliente(ValoresProvisionales.DomicilioCliente);
        cliente.CondicionIva = CondicionIvaCliente.PendienteDeterminar;
        _context.Clientes.Add(cliente);
        await _context.SaveChangesAsync();
        Assert.Equal(2, (await AbiertasAsync(EntidadMaestra.Cliente, cliente.Id)).Count);

        cliente.Domicilio = "Belgrano 123";
        cliente.Email = "sin-arroba";
        await _context.SaveChangesAsync();

        var reglas = (await AbiertasAsync(EntidadMaestra.Cliente, cliente.Id)).Select(i => i.Regla).OrderBy(r => r).ToList();
        Assert.Equal(new[] { "CLI-EMAIL-INVALIDO", "CLI-IVA-PENDIENTE" }, reglas);
    }

    [Fact]
    public async Task GuardarDosVeces_NoDuplicaLaInconsistenciaAbierta()
    {
        var cliente = NuevoCliente(ValoresProvisionales.DomicilioCliente);
        _context.Clientes.Add(cliente);
        await _context.SaveChangesAsync();
        cliente.Nombre = "Ana Maria";
        await _context.SaveChangesAsync();

        Assert.Single(await _context.InconsistenciasDatos.AsNoTracking().Where(i => i.EntidadId == cliente.Id).ToListAsync());
    }

    [Fact]
    public async Task Baja_ResuelveTodasLasDelRegistro()
    {
        var cliente = NuevoCliente(ValoresProvisionales.DomicilioCliente);
        _context.Clientes.Add(cliente);
        await _context.SaveChangesAsync();

        cliente.IsDeleted = true;
        await _context.SaveChangesAsync();

        Assert.Empty(await AbiertasAsync(EntidadMaestra.Cliente, cliente.Id));
    }

    [Fact]
    public async Task Duplicado_SeAbreEnLosDos_YSeResuelveEnLosDosAlDiferenciar()
    {
        var categoria = new Categoria { Codigo = "C1", Nombre = "Cat", Activo = true };
        var marca = new Marca { Codigo = "M1", Nombre = "Marca", Activo = true };
        _context.AddRange(categoria, marca);
        await _context.SaveChangesAsync();

        Producto Nuevo(string codigo) => new()
        {
            Codigo = codigo, Nombre = "Heladera Gafa", CategoriaId = categoria.Id, MarcaId = marca.Id,
            PrecioCompra = 10m, PrecioVenta = 15m, PorcentajeIVA = 21m, Activo = true
        };
        var a = Nuevo("P1");
        _context.Productos.Add(a);
        await _context.SaveChangesAsync();
        Assert.Empty(await AbiertasAsync(EntidadMaestra.Producto, a.Id));

        var b = Nuevo("P2");
        b.Nombre = "heladera  gafa";
        _context.Productos.Add(b);
        await _context.SaveChangesAsync();
        Assert.Contains(await AbiertasAsync(EntidadMaestra.Producto, a.Id), i => i.Regla == "PRD-NOMBRE-REPETIDO");
        Assert.Contains(await AbiertasAsync(EntidadMaestra.Producto, b.Id), i => i.Regla == "PRD-NOMBRE-REPETIDO");

        b.Nombre = "Heladera Gafa 2 puertas";
        await _context.SaveChangesAsync();
        Assert.Empty(await AbiertasAsync(EntidadMaestra.Producto, a.Id));
        Assert.Empty(await AbiertasAsync(EntidadMaestra.Producto, b.Id));
    }

    // ---- PRV-POSIBLE-DUPLICADO: «un posible duplicado se guarda y se marca; solo el mismo CUIT real se rechaza» ----------

    private const string CuitRealA = "30123456781";
    private const string CuitRealB = "20123456786";

    private async Task<Proveedor> ProveedorAsync(string cuit, string razonSocial)
    {
        var proveedor = new Proveedor { Cuit = cuit, RazonSocial = razonSocial, Direccion = "Calle 1", Activo = true };
        await new ProveedorService(_context, NullLogger<ProveedorService>.Instance).CreateAsync(proveedor);
        return proveedor;
    }

    private async Task<bool> PosibleDuplicadoAsync(int proveedorId) =>
        (await AbiertasAsync(EntidadMaestra.Proveedor, proveedorId)).Any(i => i.Regla == "PRV-POSIBLE-DUPLICADO");

    [Fact]
    public async Task ProveedorConCuitProvisional_YLaMismaRazonSocial_SeGuarda_YQuedanMarcadosLosDos()
    {
        var real = await ProveedorAsync(CuitRealA, "Ferretería del Sur SA");
        var otro = await ProveedorAsync(ValoresProvisionales.CuitProveedor, "Ferretería del Norte SA");
        Assert.False(await PosibleDuplicadoAsync(real.Id));

        var provisional = await ProveedorAsync(ValoresProvisionales.CuitProveedor, "  FERRETERIA del  sur sa ");

        Assert.True(provisional.Id > 0);
        Assert.True(await PosibleDuplicadoAsync(real.Id));
        Assert.True(await PosibleDuplicadoAsync(provisional.Id));
        Assert.False(await PosibleDuplicadoAsync(otro.Id));
        var marcada = (await AbiertasAsync(EntidadMaestra.Proveedor, provisional.Id)).Single(i => i.Regla == "PRV-POSIBLE-DUPLICADO");
        Assert.Equal(GravedadInconsistencia.Advertencia, marcada.Gravedad);
        Assert.Equal("RazonSocial", marcada.Campo);

        // Es una advertencia: el proveedor marcado sigue operando.
        await RestriccionesOperativas.ExigirProveedorActivoAsync(_context, provisional.Id, "crearle una orden de compra");
    }

    [Fact]
    public async Task ProveedoresConCuitRealDistinto_YLaMismaRazonSocial_NoSeMarcan()
    {
        var a = await ProveedorAsync(CuitRealA, "Distribuidora Oeste SA");
        var b = await ProveedorAsync(CuitRealB, "distribuidora oeste sa");

        Assert.False(await PosibleDuplicadoAsync(a.Id));
        Assert.False(await PosibleDuplicadoAsync(b.Id));
    }

    [Fact]
    public async Task CorregirLaRazonSocialDeUno_DesmarcaALosDos()
    {
        var real = await ProveedorAsync(CuitRealA, "Electro Centro SRL");
        var provisional = await ProveedorAsync(ValoresProvisionales.CuitProveedor, "Electro Centro SRL");
        Assert.True(await PosibleDuplicadoAsync(real.Id));

        provisional.RazonSocial = "Electro Centro Sucursal Junín SRL";
        await _context.SaveChangesAsync();

        Assert.False(await PosibleDuplicadoAsync(real.Id));
        Assert.False(await PosibleDuplicadoAsync(provisional.Id));
        var resueltas = await _context.InconsistenciasDatos.AsNoTracking()
            .Where(i => i.Regla == "PRV-POSIBLE-DUPLICADO" && i.Estado == EstadoInconsistencia.Resuelta)
            .Select(i => i.EntidadId).OrderBy(id => id).ToListAsync();
        Assert.Equal(new[] { real.Id, provisional.Id }, resueltas);
    }

    [Fact]
    public async Task CargarElCuitRealDelProvisional_DesmarcaALosDos()
    {
        var real = await ProveedorAsync(CuitRealA, "Muebles Lopez SA");
        var provisional = await ProveedorAsync(ValoresProvisionales.CuitProveedor, "Muebles López SA");
        Assert.True(await PosibleDuplicadoAsync(provisional.Id));

        provisional.Cuit = CuitRealB;
        await _context.SaveChangesAsync();

        Assert.False(await PosibleDuplicadoAsync(real.Id));
        Assert.False(await PosibleDuplicadoAsync(provisional.Id));
    }

    [Fact]
    public async Task CambiarUnDatoQueNingunaReglaMira_NoRevalida()
    {
        _context.RevalidacionCalidadSuspendida = true;
        var cliente = NuevoCliente(ValoresProvisionales.DomicilioCliente);
        _context.Clientes.Add(cliente);
        await _context.SaveChangesAsync();
        _context.RevalidacionCalidadSuspendida = false;

        cliente.Nombre = "Otra";
        await _context.SaveChangesAsync();
        Assert.Empty(await AbiertasAsync(EntidadMaestra.Cliente, cliente.Id));

        cliente.Localidad = "Otra ciudad";
        await _context.SaveChangesAsync();
        Assert.Equal("CLI-DOM-PROVISIONAL", Assert.Single(await AbiertasAsync(EntidadMaestra.Cliente, cliente.Id)).Regla);
    }

    [Fact]
    public async Task DentroDeUnaTransaccion_SeRevalidaAlConfirmar_YNadaSiSeRevierte()
    {
        await using (var tx = await _context.Database.BeginTransactionAsync())
        {
            _context.Clientes.Add(NuevoCliente(ValoresProvisionales.DomicilioCliente));
            await _context.SaveChangesAsync();
            await tx.RollbackAsync();
        }
        _context.ChangeTracker.Clear();
        Assert.Empty(await _context.InconsistenciasDatos.AsNoTracking().ToListAsync());

        var cliente = NuevoCliente(ValoresProvisionales.DomicilioCliente);
        await using (var tx = await _context.Database.BeginTransactionAsync())
        {
            _context.Clientes.Add(cliente);
            await _context.SaveChangesAsync();
            // Todavía no: la revalidación no corre (ni bloquea) dentro de la transacción del llamador.
            Assert.Empty(await AbiertasAsync(EntidadMaestra.Cliente, cliente.Id));
            await tx.CommitAsync();
        }
        Assert.Equal("CLI-DOM-PROVISIONAL", Assert.Single(await AbiertasAsync(EntidadMaestra.Cliente, cliente.Id)).Regla);
    }

    [Fact]
    public async Task Suspendida_NoRevalida()
    {
        _context.RevalidacionCalidadSuspendida = true;
        var cliente = NuevoCliente(ValoresProvisionales.DomicilioCliente);
        _context.Clientes.Add(cliente);
        await _context.SaveChangesAsync();
        Assert.Empty(await AbiertasAsync(EntidadMaestra.Cliente, cliente.Id));

        var resultado = await RevalidadorCalidad.RevalidarAsync(_context, EntidadMaestra.Cliente, new[] { cliente.Id },
            OrigenInconsistencia.Importacion, "prueba");
        Assert.Equal(1, resultado.Nuevas);
        Assert.Equal(OrigenInconsistencia.Importacion, Assert.Single(await AbiertasAsync(EntidadMaestra.Cliente, cliente.Id)).Origen);
    }

    [Fact]
    public async Task SiLaRevalidacionFalla_ElGuardadoDelMaestroSigue()
    {
        await _context.Database.ExecuteSqlRawAsync("DROP TABLE InconsistenciasDatos");

        var cliente = NuevoCliente(ValoresProvisionales.DomicilioCliente);
        _context.Clientes.Add(cliente);
        await _context.SaveChangesAsync();

        Assert.True(cliente.Id > 0);
        Assert.Empty(_context.ChangeTracker.Entries<InconsistenciaDato>());
        cliente.Nombre = "Otra";
        await _context.SaveChangesAsync();
        Assert.Equal("Otra", (await _context.Clientes.AsNoTracking().SingleAsync(c => c.Id == cliente.Id)).Nombre);
    }
}
