using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.CalidadDatos;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Consulta de Calidad de datos (SQLite, datos sintéticos): agrupa por registro, cuenta por maestro, filtra y pagina, y la
/// revisión integral abre lo que falta y resuelve lo corregido o dado de baja sin tocar los datos.
/// </summary>
public class CalidadDatosServiceTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly AppDbContext _context;
    private readonly CalidadDatosService _servicio;
    private static int _seq;

    public CalidadDatosServiceTests()
    {
        _connection = new SqliteConnection($"DataSource={Guid.NewGuid():N};Mode=Memory;Cache=Shared");
        _connection.Open();
        _context = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options);
        _context.Database.EnsureCreated();
        _servicio = new CalidadDatosService(_context);
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    private static Cliente NuevoCliente(string apellido, string? domicilio = "Belgrano 123") => new()
    {
        TipoDocumento = "DNI",
        NumeroDocumento = (31_000_000 + Interlocked.Increment(ref _seq)).ToString(),
        Apellido = apellido, Nombre = "Ana",
        Domicilio = domicilio!, Localidad = "Ciudad", CodigoArea = "2226", Telefono = "401234",
        CondicionIva = CondicionIvaCliente.ConsumidorFinal,
    };

    private async Task<Cliente> GuardarAsync(Cliente cliente)
    {
        _context.Clientes.Add(cliente);
        await _context.SaveChangesAsync();
        return cliente;
    }

    [Fact]
    public async Task Listar_AgrupaPorRegistro_DeLoMasGraveALoMasLeve_YCuentaRegistrosPorMaestro()
    {
        var dosProblemas = NuevoCliente("Acosta", ValoresProvisionales.DomicilioCliente);
        dosProblemas.CodigoArea = null;
        dosProblemas.Telefono = "";
        await GuardarAsync(dosProblemas);
        await GuardarAsync(NuevoCliente("Benitez", ValoresProvisionales.DomicilioCliente));
        await GuardarAsync(NuevoCliente("Correcto"));

        var listado = await _servicio.ListarAsync(new FiltroCalidadDatos { Entidad = EntidadMaestra.Cliente });

        Assert.Equal(2, listado.Pagina.TotalRecords);
        Assert.Equal(2, listado.PorEntidad[EntidadMaestra.Cliente]);
        Assert.Equal(0, listado.PorEntidad[EntidadMaestra.Proveedor]);
        var primero = listado.Pagina.Items[0];
        Assert.Equal("Acosta, Ana", primero.Nombre);
        Assert.Equal(["CLI-DOM-PROVISIONAL", "CLI-TEL-FALTANTE"], primero.Inconsistencias.Select(i => i.Regla));
        Assert.Equal("Facturación, contrato, pagaré y envío", primero.Inconsistencias[0].Restringe);
        Assert.DoesNotContain(listado.Pagina.Items, r => r.Nombre.StartsWith("Correcto"));
        // El filtro por problema ofrece solo los que hay, con cuántos registros los tienen.
        Assert.Equal(2, listado.Reglas.Single(r => r.Regla.Codigo == "CLI-DOM-PROVISIONAL").Cantidad);
        Assert.Equal(1, listado.Reglas.Single(r => r.Regla.Codigo == "CLI-TEL-FALTANTE").Cantidad);
        Assert.DoesNotContain(listado.Reglas, r => r.Regla.Codigo == "CLI-IVA-PENDIENTE");
    }

    [Fact]
    public async Task Listar_FiltraPorProblema_EstadoDelRegistro_YBusqueda()
    {
        var iva = NuevoCliente("Iva");
        iva.CondicionIva = CondicionIvaCliente.PendienteDeterminar;
        await GuardarAsync(iva);
        var inactivo = NuevoCliente("Inactivo", ValoresProvisionales.DomicilioCliente);
        inactivo.Activo = false;
        await GuardarAsync(inactivo);

        var porRegla = await _servicio.ListarAsync(new FiltroCalidadDatos { Entidad = EntidadMaestra.Cliente, Regla = "cli-iva-pendiente" });
        Assert.Equal("CLI-IVA-PENDIENTE", porRegla.Filtro.Regla);
        Assert.Equal(iva.Id, Assert.Single(porRegla.Pagina.Items).Id);

        var soloInactivos = await _servicio.ListarAsync(new FiltroCalidadDatos { Entidad = EntidadMaestra.Cliente, Activo = false });
        Assert.Equal(inactivo.Id, Assert.Single(soloInactivos.Pagina.Items).Id);

        var porDocumento = await _servicio.ListarAsync(new FiltroCalidadDatos { Entidad = EntidadMaestra.Cliente, Buscar = iva.NumeroDocumento });
        Assert.Equal(iva.Id, Assert.Single(porDocumento.Pagina.Items).Id);

        // Una regla de otro maestro no filtra (se ignora).
        var otraEntidad = await _servicio.ListarAsync(new FiltroCalidadDatos { Entidad = EntidadMaestra.Cliente, Regla = "PRV-CUIT-PROVISIONAL" });
        Assert.Null(otraEntidad.Filtro.Regla);
        Assert.Equal(2, otraEntidad.Pagina.TotalRecords);
    }

    [Fact]
    public async Task BuscarProductos_PorNombreOCodigo_SinDocumento()
    {
        // Productos, categorías y marcas no tienen documento: la búsqueda tiene que poder traducirse igual.
        var categoria = new Categoria { Codigo = "CBQ1", Nombre = "Heladeras", Activo = true };
        var marca = new Marca { Codigo = "MBQ1", Nombre = "Marca de prueba", Activo = true };
        _context.AddRange(categoria, marca);
        await _context.SaveChangesAsync();
        _context.Productos.AddRange(
            new Producto { Codigo = "PBQ1", Nombre = "Heladera cíclica", CategoriaId = categoria.Id, MarcaId = marca.Id, PrecioVenta = 10m, PorcentajeIVA = 21m },
            new Producto { Codigo = "PBQ2", Nombre = "Lavarropas", CategoriaId = categoria.Id, MarcaId = marca.Id, PrecioVenta = 10m, PorcentajeIVA = 21m });
        await _context.SaveChangesAsync();

        var porNombre = await _servicio.ListarAsync(new FiltroCalidadDatos { Entidad = EntidadMaestra.Producto, Buscar = "cíclica" });
        var porCodigo = await _servicio.TodosAsync(new FiltroCalidadDatos { Entidad = EntidadMaestra.Producto, Buscar = "PBQ2" }, 10);
        var marcas = await _servicio.ListarAsync(new FiltroCalidadDatos { Entidad = EntidadMaestra.Marca, Buscar = "MBQ" });

        Assert.Equal("PBQ1", Assert.Single(porNombre.Pagina.Items).Codigo);
        Assert.Equal("PBQ2", Assert.Single(porCodigo.Registros).Codigo);
        Assert.Equal(0, marcas.Pagina.TotalRecords);
    }

    [Fact]
    public async Task Listar_Resueltas_MuestraLoCorregido_YYaNoEstaEntreLoQueFalta()
    {
        var cliente = await GuardarAsync(NuevoCliente("Corregido", ValoresProvisionales.DomicilioCliente));
        cliente.Domicilio = "San Martín 456";
        await _context.SaveChangesAsync();

        var abiertas = await _servicio.ListarAsync(new FiltroCalidadDatos { Entidad = EntidadMaestra.Cliente });
        Assert.Equal(0, abiertas.Pagina.TotalRecords);

        var resueltas = await _servicio.ListarAsync(new FiltroCalidadDatos
        {
            Entidad = EntidadMaestra.Cliente, Estado = EstadoInconsistencia.Resuelta
        });
        var resuelto = Assert.Single(Assert.Single(resueltas.Pagina.Items).Inconsistencias);
        Assert.Equal("CLI-DOM-PROVISIONAL", resuelto.Regla);
        Assert.NotNull(resuelto.ResueltaEn);
    }

    [Fact]
    public async Task Listar_PaginaDeAVeinticinco_YUnaPaginaFueraDeRangoMuestraLaUltima()
    {
        for (var i = 0; i < CalidadDatosService.TamanioPagina + 5; i++)
            _context.Clientes.Add(NuevoCliente($"Cliente{i:00}", ValoresProvisionales.DomicilioCliente));
        await _context.SaveChangesAsync();

        var segunda = await _servicio.ListarAsync(new FiltroCalidadDatos { Entidad = EntidadMaestra.Cliente, Pagina = 9 });

        Assert.Equal(CalidadDatosService.TamanioPagina + 5, segunda.Pagina.TotalRecords);
        Assert.Equal(2, segunda.Filtro.Pagina);
        Assert.Equal(5, segunda.Pagina.Items.Count);
    }

    [Fact]
    public async Task RevisarTodo_AbreLoQueNoSeHabiaDetectado_YResuelveLoDadoDeBaja_SinCambiarDatosNiEstado()
    {
        // Guardado sin revalidar (como un dato que llegó antes de que existiera la regla).
        _context.RevalidacionCalidadSuspendida = true;
        var sinDetectar = NuevoCliente("SinDetectar", ValoresProvisionales.DomicilioCliente);
        sinDetectar.Activo = false;
        await GuardarAsync(sinDetectar);
        _context.RevalidacionCalidadSuspendida = false;
        var deBaja = await GuardarAsync(NuevoCliente("DeBaja", ValoresProvisionales.DomicilioCliente));
        _context.RevalidacionCalidadSuspendida = true;
        deBaja.IsDeleted = true;
        await _context.SaveChangesAsync();
        _context.RevalidacionCalidadSuspendida = false;
        _context.ChangeTracker.Clear();

        var resultado = await _servicio.RevisarTodoAsync(EntidadMaestra.Cliente, "revisor");

        Assert.Equal(1, resultado.Nuevas);
        Assert.Equal(1, resultado.Resueltas);
        var nueva = await _context.InconsistenciasDatos.AsNoTracking()
            .SingleAsync(i => i.EntidadId == sinDetectar.Id && i.Estado == EstadoInconsistencia.Abierta);
        Assert.Equal(OrigenInconsistencia.RevisionIntegral, nueva.Origen);
        var resuelta = await _context.InconsistenciasDatos.AsNoTracking().SingleAsync(i => i.EntidadId == deBaja.Id);
        Assert.Equal(EstadoInconsistencia.Resuelta, resuelta.Estado);
        Assert.Equal("revisor", resuelta.ResueltaPor);

        var guardado = await _context.Clientes.AsNoTracking().SingleAsync(c => c.Id == sinDetectar.Id);
        Assert.False(guardado.Activo);
        Assert.Equal(ValoresProvisionales.DomicilioCliente, guardado.Domicilio);

        // Repetirla no duplica nada.
        var otraVez = await _servicio.RevisarTodoAsync(EntidadMaestra.Cliente, "revisor");
        Assert.Equal(0, otraVez.Nuevas);
        Assert.Equal(0, otraVez.Resueltas);
    }
}
