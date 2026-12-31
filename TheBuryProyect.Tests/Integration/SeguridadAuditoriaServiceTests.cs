using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Tests de integración para SeguridadAuditoriaService.
/// Cubren RegistrarEventoAsync (persistencia, modulo vacío usa "Seguridad", trim detalle,
/// detalle null queda null) y ConsultarEventosAsync (base vacía, sin filtros retorna todo,
/// filtro por usuario, por módulo, por acción, por rango de fechas desde/hasta,
/// dropdowns de valores distintos).
/// </summary>
public class SeguridadAuditoriaServiceTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly AppDbContext _context;
    private readonly SeguridadAuditoriaService _service;

    public SeguridadAuditoriaServiceTests()
    {
        _connection = new SqliteConnection($"DataSource={Guid.NewGuid():N};Mode=Memory;Cache=Shared");
        _connection.Open();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;

        _context = new AppDbContext(options);
        _context.Database.EnsureCreated();

        _service = new SeguridadAuditoriaService(_context, new StubCurrentUserServiceAuditoria(), NullLogger<SeguridadAuditoriaService>.Instance);
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    // -------------------------------------------------------------------------
    // Helper
    // -------------------------------------------------------------------------

    private async Task SeedEventoAsync(
        string usuario = "user1", string modulo = "Seguridad",
        string accion = "Login", string entidad = "Usuario",
        string? detalle = null, DateTime? fecha = null)
    {
        var evento = new SeguridadEventoAuditoria
        {
            UsuarioNombre = usuario,
            UsuarioId = "uid-" + usuario,
            Modulo = modulo,
            Accion = accion,
            Entidad = entidad,
            Detalle = detalle,
            FechaEvento = fecha ?? DateTime.UtcNow,
            DireccionIp = "127.0.0.1"
        };
        _context.SeguridadEventosAuditoria.Add(evento);
        await _context.SaveChangesAsync();
    }

    // -------------------------------------------------------------------------
    // RegistroEventoDelModuloAsync (registro automático de acciones)
    // -------------------------------------------------------------------------

    [Fact]
    public async Task RegistroEventoDelModulo_SoloUnEventoPropioGuardadoDelMismoModulo()
    {
        Assert.False(await _service.RegistroEventoDelModuloAsync("Ventas"));

        // Lo que es consecuencia de la acción (liberar el crédito al guardar la venta) no la reemplaza.
        await _service.RegistrarEventoAsync("Ventas", "LiberarCredito", "Venta:1");
        Assert.False(await _service.RegistroEventoDelModuloAsync("Ventas"));

        // Agregado pero sin guardar todavía: no cuenta.
        _service.AgregarEvento("Ventas", "CancelarVenta", "Venta:1");
        Assert.False(await _service.RegistroEventoDelModuloAsync("Ventas"));

        await _context.SaveChangesAsync();
        Assert.True(await _service.RegistroEventoDelModuloAsync("Ventas"));
        // Por el nombre en pantalla: «ventas» y «Ventas» son el mismo módulo; otro módulo no.
        Assert.False(await _service.RegistroEventoDelModuloAsync("Inventario"));
    }

    // -------------------------------------------------------------------------
    // RegistrarEventoAsync
    // -------------------------------------------------------------------------

    [Fact]
    public async Task RegistrarEvento_DatosValidos_Persiste()
    {
        await _service.RegistrarEventoAsync("Ventas", "Crear", "Venta", "detalle test");

        var evento = await _context.SeguridadEventosAuditoria
            .FirstOrDefaultAsync(e => e.Modulo == "Ventas" && e.Accion == "Crear");
        Assert.NotNull(evento);
        Assert.Equal("Venta", evento!.Entidad);
        Assert.Equal("detalle test", evento.Detalle);
    }

    [Fact]
    public async Task RegistrarEvento_ModuloVacio_UsaSeguridad()
    {
        await _service.RegistrarEventoAsync("", "Login", "Usuario");

        var evento = await _context.SeguridadEventosAuditoria.FirstOrDefaultAsync();
        Assert.NotNull(evento);
        Assert.Equal("Seguridad", evento!.Modulo);
    }

    [Fact]
    public async Task RegistrarEvento_ModuloWhitespace_UsaSeguridad()
    {
        await _service.RegistrarEventoAsync("   ", "Login", "Usuario");

        var evento = await _context.SeguridadEventosAuditoria.FirstOrDefaultAsync();
        Assert.NotNull(evento);
        Assert.Equal("Seguridad", evento!.Modulo);
    }

    [Fact]
    public async Task RegistrarEvento_DetalleNull_QuedaNull()
    {
        await _service.RegistrarEventoAsync("Ventas", "Eliminar", "Producto", null);

        var evento = await _context.SeguridadEventosAuditoria
            .FirstOrDefaultAsync(e => e.Accion == "Eliminar");
        Assert.NotNull(evento);
        Assert.Null(evento!.Detalle);
    }

    [Fact]
    public async Task RegistrarEvento_DetalleConEspacios_SeHaceTrim()
    {
        await _service.RegistrarEventoAsync("Ventas", "Actualizar", "Producto", "  valor  ");

        var evento = await _context.SeguridadEventosAuditoria
            .FirstOrDefaultAsync(e => e.Accion == "Actualizar");
        Assert.NotNull(evento);
        Assert.Equal("valor", evento!.Detalle);
    }

    [Fact]
    public async Task RegistrarEvento_UsaUsernameDelCurrentUser()
    {
        await _service.RegistrarEventoAsync("Seguridad", "Login", "Usuario");

        var evento = await _context.SeguridadEventosAuditoria.FirstOrDefaultAsync();
        Assert.NotNull(evento);
        Assert.Equal("testuser", evento!.UsuarioNombre);
    }

    // -------------------------------------------------------------------------
    // ConsultarEventosAsync — base vacía
    // -------------------------------------------------------------------------

    [Fact]
    public async Task ConsultarEventos_BaseVacia_RetornaVacio()
    {
        var resultado = await _service.ConsultarEventosAsync();

        Assert.Empty(resultado.Registros);
        Assert.Empty(resultado.Usuarios);
        Assert.Empty(resultado.Modulos);
        Assert.Empty(resultado.Acciones);
    }

    // -------------------------------------------------------------------------
    // ConsultarEventosAsync — sin filtros retorna todos
    // -------------------------------------------------------------------------

    [Fact]
    public async Task ConsultarEventos_SinFiltros_RetornaTodos()
    {
        await SeedEventoAsync(usuario: "user1", modulo: "Ventas");
        await SeedEventoAsync(usuario: "user2", modulo: "Creditos");

        var resultado = await _service.ConsultarEventosAsync();

        Assert.Equal(2, resultado.Registros.Count);
    }

    // -------------------------------------------------------------------------
    // ConsultarEventosAsync — filtros individuales
    // -------------------------------------------------------------------------

    [Fact]
    public async Task ConsultarEventos_FiltroUsuario_RetornaSoloEseUsuario()
    {
        await SeedEventoAsync(usuario: "ana");
        await SeedEventoAsync(usuario: "bob");

        var resultado = await _service.ConsultarEventosAsync(usuario: "ana");

        Assert.Single(resultado.Registros);
        Assert.Equal("ana", resultado.Registros[0].Usuario);
    }

    [Fact]
    public async Task ConsultarEventos_FiltroModulo_RetornaSoloEseModulo()
    {
        await SeedEventoAsync(modulo: "Ventas");
        await SeedEventoAsync(modulo: "Creditos");

        var resultado = await _service.ConsultarEventosAsync(modulo: "Ventas");

        Assert.Single(resultado.Registros);
        Assert.Equal("Ventas", resultado.Registros[0].Modulo);
    }

    [Fact]
    public async Task ConsultarEventos_FiltroAccion_RetornaSoloEsaAccion()
    {
        await SeedEventoAsync(accion: "Login");
        await SeedEventoAsync(accion: "Logout");

        var resultado = await _service.ConsultarEventosAsync(accion: "Login");

        Assert.Single(resultado.Registros);
        Assert.Equal("Login", resultado.Registros[0].Accion);
    }

    // -------------------------------------------------------------------------
    // ConsultarEventosAsync — filtros de fecha
    // -------------------------------------------------------------------------

    [Fact]
    public async Task ConsultarEventos_FiltroDesdeFecha_ExcluyeAnteriores()
    {
        var ayer = DateTime.UtcNow.AddDays(-1);
        var semanaAtras = DateTime.UtcNow.AddDays(-7);

        await SeedEventoAsync(fecha: semanaAtras); // debe quedar excluido
        await SeedEventoAsync(fecha: ayer);        // debe incluirse

        var desde = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-2));
        var resultado = await _service.ConsultarEventosAsync(desde: desde);

        Assert.Single(resultado.Registros);
    }

    [Fact]
    public async Task ConsultarEventos_FiltroHastaFecha_ExcluyePosteriores()
    {
        var ayer = DateTime.UtcNow.AddDays(-1);
        var manana = DateTime.UtcNow.AddDays(1);

        await SeedEventoAsync(fecha: ayer);    // debe incluirse
        await SeedEventoAsync(fecha: manana);  // debe quedar excluido

        var hasta = RelojComercial.Sistema.HoyComercial; // el filtro es por día comercial
        var resultado = await _service.ConsultarEventosAsync(hasta: hasta);

        Assert.Single(resultado.Registros);
    }

    // DEF-02: el día elegido es el comercial argentino (de 03:00 UTC a 03:00 UTC del día siguiente).
    [Fact]
    public async Task ConsultarEventos_FiltroPorDia_CubreElDiaComercialCompletoYNadaMas()
    {
        await SeedEventoAsync(entidad: "dia-09-2359", fecha: new DateTime(2026, 11, 10, 2, 59, 59, DateTimeKind.Utc));
        await SeedEventoAsync(entidad: "dia-10-0000", fecha: new DateTime(2026, 11, 10, 3, 0, 0, DateTimeKind.Utc));
        await SeedEventoAsync(entidad: "dia-10-2359", fecha: new DateTime(2026, 11, 11, 2, 59, 59, 999, DateTimeKind.Utc));
        await SeedEventoAsync(entidad: "dia-11-0000", fecha: new DateTime(2026, 11, 11, 3, 0, 0, DateTimeKind.Utc));
        var dia = new DateOnly(2026, 11, 10);

        var delDia = await _service.ConsultarEventosAsync(desde: dia, hasta: dia);
        var desde = await _service.ConsultarEventosAsync(desde: dia);
        var hasta = await _service.ConsultarEventosAsync(hasta: dia);

        Assert.Equal(["dia-10-0000", "dia-10-2359"], delDia.Registros.Select(r => r.Entidad).Order());
        Assert.Equal(["dia-10-0000", "dia-10-2359", "dia-11-0000"], desde.Registros.Select(r => r.Entidad).Order());
        Assert.Equal(["dia-09-2359", "dia-10-0000", "dia-10-2359"], hasta.Registros.Select(r => r.Entidad).Order());
    }

    [Fact]
    public async Task ConsultarEventos_FechasExtremas_NoDesbordan()
    {
        await SeedEventoAsync(fecha: new DateTime(2026, 11, 10, 12, 0, 0, DateTimeKind.Utc));

        var resultado = await _service.ConsultarEventosAsync(desde: DateOnly.MinValue, hasta: DateOnly.MaxValue);

        Assert.Single(resultado.Registros);
    }

    // -------------------------------------------------------------------------
    // ConsultarEventosAsync — dropdowns de valores distintos
    // -------------------------------------------------------------------------

    [Fact]
    public async Task ConsultarEventos_Dropdowns_ContienenValoresDistintos()
    {
        await SeedEventoAsync(usuario: "ana", modulo: "Ventas", accion: "Crear");
        await SeedEventoAsync(usuario: "bob", modulo: "Creditos", accion: "Login");
        await SeedEventoAsync(usuario: "ana", modulo: "Ventas", accion: "Crear"); // duplicado

        var resultado = await _service.ConsultarEventosAsync();

        Assert.Equal(2, resultado.Usuarios.Count);   // ana, bob
        Assert.Equal(2, resultado.Modulos.Count);    // Ventas, Creditos
        Assert.Equal(2, resultado.Acciones.Count);   // Crear, Login
    }

    [Fact]
    public async Task ConsultarEventos_Dropdowns_EstaenOrdenAlfabetico()
    {
        await SeedEventoAsync(usuario: "zeta");
        await SeedEventoAsync(usuario: "alfa");

        var resultado = await _service.ConsultarEventosAsync();

        Assert.Equal("alfa", resultado.Usuarios[0]);
        Assert.Equal("zeta", resultado.Usuarios[1]);
    }

    // -------------------------------------------------------------------------
    // ConsultarEventosAsync — paginación (skip/take)
    // -------------------------------------------------------------------------

    private async Task SeedEventosNumeradosAsync(int cantidad, string usuario = "user1")
    {
        // Entidad "E00".."E{n}": el más nuevo es el de número más alto, así el orden esperado es descendente.
        var baseFecha = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        for (var i = 0; i < cantidad; i++)
        {
            await SeedEventoAsync(usuario: usuario, entidad: $"E{i:00}", fecha: baseFecha.AddMinutes(i));
        }
    }

    [Fact]
    public async Task ConsultarEventos_SinTake_DevuelveTodosYTotalCoincide()
    {
        await SeedEventosNumeradosAsync(7);

        var resultado = await _service.ConsultarEventosAsync();

        Assert.Equal(7, resultado.Registros.Count);
        Assert.Equal(7, resultado.TotalRegistros);
    }

    [Fact]
    public async Task ConsultarEventos_ConTake_DevuelvePaginaOrdenadaDescYTotalCompleto()
    {
        await SeedEventosNumeradosAsync(7);

        var pagina1 = await _service.ConsultarEventosAsync(skip: 0, take: 3);
        var pagina2 = await _service.ConsultarEventosAsync(skip: 3, take: 3);
        var pagina3 = await _service.ConsultarEventosAsync(skip: 6, take: 3);

        Assert.Equal(new[] { "E06", "E05", "E04" }, pagina1.Registros.Select(r => r.Entidad));
        Assert.Equal(new[] { "E03", "E02", "E01" }, pagina2.Registros.Select(r => r.Entidad));
        Assert.Equal(new[] { "E00" }, pagina3.Registros.Select(r => r.Entidad));
        Assert.All(new[] { pagina1, pagina2, pagina3 }, p => Assert.Equal(7, p.TotalRegistros));
    }

    [Fact]
    public async Task ConsultarEventos_ConFiltroYTake_TotalEsElDelFiltro()
    {
        await SeedEventosNumeradosAsync(5, usuario: "ana");
        await SeedEventosNumeradosAsync(4, usuario: "bob");

        var resultado = await _service.ConsultarEventosAsync(usuario: "ana", skip: 0, take: 2);

        Assert.Equal(2, resultado.Registros.Count);
        Assert.All(resultado.Registros, r => Assert.Equal("ana", r.Usuario));
        Assert.Equal(5, resultado.TotalRegistros);
    }

    [Fact]
    public async Task ConsultarEventos_SkipMasAllaDelTotal_DevuelveVacioConTotal()
    {
        await SeedEventosNumeradosAsync(3);

        var resultado = await _service.ConsultarEventosAsync(skip: 10, take: 5);

        Assert.Empty(resultado.Registros);
        Assert.Equal(3, resultado.TotalRegistros);
    }

    [Fact]
    public async Task ConsultarEventos_ConTake_DropdownsNoDependenDeLaPagina()
    {
        await SeedEventoAsync(usuario: "ana", modulo: "Ventas");
        await SeedEventoAsync(usuario: "bob", modulo: "Creditos");

        var resultado = await _service.ConsultarEventosAsync(skip: 0, take: 1);

        Assert.Single(resultado.Registros);
        Assert.Equal(2, resultado.Usuarios.Count);
        Assert.Equal(2, resultado.Modulos.Count);
    }
}

file sealed class StubCurrentUserServiceAuditoria : ICurrentUserService
{
    public string GetUsername() => "testuser";
    public string GetUserId() => "user-test";
    public string GetEmail() => "test@test.com";
    public bool IsAuthenticated() => true;
    public bool IsInRole(string role) => false;
    public bool HasPermission(string modulo, string accion) => true;
    public string GetIpAddress() => "127.0.0.1";
}
