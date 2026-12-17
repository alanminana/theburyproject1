using System.Net;
using System.Text;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Services;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Tests de integración para SituacionCrediticiaBcraService.
/// Cubren CUIL inválido (null, vacío, largo incorrecto, no numérico),
/// cache vigente (no reconsulta), forzar actualización ignora cache,
/// respuesta BCRA: sin resultados, sin períodos (sin deudas),
/// peor situación extraída correctamente, errores HTTP (4xx/5xx),
/// timeout y JSON inválido.
/// </summary>
public class SituacionCrediticiaBcraServiceTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly AppDbContext _context;
    private readonly FakeHttpHandlerBcra _fakeHttp;
    private readonly SituacionCrediticiaBcraService _service;
    private readonly DbContextOptions<AppDbContext> _options;

    public SituacionCrediticiaBcraServiceTests()
    {
        _connection = new SqliteConnection($"DataSource={Guid.NewGuid():N};Mode=Memory;Cache=Shared");
        _connection.Open();

        _options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;

        _context = new AppDbContext(_options);
        _context.Database.EnsureCreated();

        _fakeHttp = new FakeHttpHandlerBcra();
        var httpClient = new HttpClient(_fakeHttp) { BaseAddress = new Uri("https://api.bcra.gob.ar/") };
        var factory = new SingletonDbContextFactoryBcra(_options);

        _service = new SituacionCrediticiaBcraService(
            httpClient, factory, NullLogger<SituacionCrediticiaBcraService>.Instance);
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    // -------------------------------------------------------------------------
    // Helpers
    // -------------------------------------------------------------------------

    private async Task<Cliente> SeedClienteAsync(
        string? cuil = "20123456789",
        int? situacionBcra = null,
        string? descripcion = null,
        DateTime? ultimaConsulta = null,
        bool? consultaOk = null,
        int? situacionUltimoExito = null,
        string? descripcionUltimoExito = null,
        DateTime? ultimoExitoUtc = null)
    {
        var doc = Guid.NewGuid().ToString("N")[..8];
        var cliente = new Cliente
        {
            Nombre = "Test", Apellido = "BCRA",
            TipoDocumento = "DNI", NumeroDocumento = doc,
            Email = $"{doc}@test.com", Activo = true,
            CuilCuit = cuil,
            SituacionCrediticiaBcra = situacionBcra,
            SituacionCrediticiaDescripcion = descripcion,
            SituacionCrediticiaUltimaConsultaUtc = ultimaConsulta,
            SituacionCrediticiaConsultaOk = consultaOk,
            SituacionCrediticiaBcraUltimoExito = situacionUltimoExito,
            SituacionCrediticiaDescripcionUltimoExito = descripcionUltimoExito,
            SituacionCrediticiaUltimoExitoUtc = ultimoExitoUtc
        };
        _context.Clientes.Add(cliente);
        await _context.SaveChangesAsync();
        return cliente;
    }

    private static string BcraJson(params int[] situaciones)
    {
        var entidades = string.Join(",", situaciones.Select(s => $@"{{""situacion"":{s}}}"));
        return $$"""
        {
          "results": {
            "periodos": [
              {
                "periodo": "202412",
                "entidades": [{{entidades}}]
              }
            ]
          }
        }
        """;
    }

    private static string BcraSinDeudasJson() => """
        {
          "results": {
            "periodos": []
          }
        }
        """;

    private static string BcraSinResultadosJson() => """{ "status": 200 }""";

    // -------------------------------------------------------------------------
    // CUIL inválido
    // -------------------------------------------------------------------------

    [Fact]
    public async Task ConsultarYActualizar_CuilNull_MarcaNoConsultable()
    {
        var cliente = await SeedClienteAsync(cuil: null);

        await _service.ConsultarYActualizarAsync(cliente.Id);

        _context.ChangeTracker.Clear();
        var bd = await _context.Clientes.FindAsync(cliente.Id);
        Assert.False(bd!.SituacionCrediticiaConsultaOk);
        Assert.Equal("CUIL/CUIT no cargado", bd.SituacionCrediticiaDescripcion);
        Assert.Equal(0, _fakeHttp.CallCount); // no llamó HTTP
    }

    [Fact]
    public async Task ConsultarYActualizar_CuilVacio_MarcaNoConsultable()
    {
        var cliente = await SeedClienteAsync(cuil: "");

        await _service.ConsultarYActualizarAsync(cliente.Id);

        _context.ChangeTracker.Clear();
        var bd = await _context.Clientes.FindAsync(cliente.Id);
        Assert.False(bd!.SituacionCrediticiaConsultaOk);
        Assert.Equal(0, _fakeHttp.CallCount);
    }

    [Fact]
    public async Task ConsultarYActualizar_CuilLargoCorrecto_PeroNoNumerico_MarcaNoConsultable()
    {
        // 11 chars pero con letras
        var cliente = await SeedClienteAsync(cuil: "2012345678A");

        await _service.ConsultarYActualizarAsync(cliente.Id);

        _context.ChangeTracker.Clear();
        var bd = await _context.Clientes.FindAsync(cliente.Id);
        Assert.False(bd!.SituacionCrediticiaConsultaOk);
        Assert.Equal(0, _fakeHttp.CallCount);
    }

    [Fact]
    public async Task ConsultarYActualizar_CuilCorto_MarcaNoConsultable()
    {
        // 10 dígitos, falta uno
        var cliente = await SeedClienteAsync(cuil: "2012345678");

        await _service.ConsultarYActualizarAsync(cliente.Id);

        _context.ChangeTracker.Clear();
        var bd = await _context.Clientes.FindAsync(cliente.Id);
        Assert.False(bd!.SituacionCrediticiaConsultaOk);
        Assert.Equal(0, _fakeHttp.CallCount);
    }

    [Fact]
    public async Task ConsultarYActualizar_CuilConCeroInicial_NoConsultaBcraNiRegistraError400()
    {
        // CuilHelper.Componer completa con ceros un prefijo vacio ("00" + DNI + "0").
        // BCRA real responde HTTP 400 a cualquier identificador con cero inicial (V-01).
        var cliente = await SeedClienteAsync(cuil: "00123456780");

        await _service.ConsultarYActualizarAsync(cliente.Id);

        _context.ChangeTracker.Clear();
        var bd = await _context.Clientes.FindAsync(cliente.Id);
        Assert.False(bd!.SituacionCrediticiaConsultaOk);
        Assert.Equal("CUIL/CUIT no cargado", bd.SituacionCrediticiaDescripcion);
        Assert.Equal(0, _fakeHttp.CallCount);
    }

    // -------------------------------------------------------------------------
    // Cache vigente — no reconsulta
    // -------------------------------------------------------------------------

    [Fact]
    public async Task ConsultarYActualizar_CacheVigente_NoLlamaHttp()
    {
        // Consulta exitosa hace 2 días, cache default es 7 días
        var cliente = await SeedClienteAsync(
            cuil: "20123456789",
            situacionBcra: 1,
            consultaOk: true,
            ultimaConsulta: DateTime.UtcNow.AddDays(-2));

        await _service.ConsultarYActualizarAsync(cliente.Id, cacheDias: 7);

        Assert.Equal(0, _fakeHttp.CallCount);
    }

    [Fact]
    public async Task ConsultarYActualizar_CacheVencido_LlamaHttp()
    {
        _fakeHttp.SetResponse(HttpStatusCode.OK, BcraJson(1));

        // Consulta exitosa hace 10 días, cache de 7 días → vencido
        var cliente = await SeedClienteAsync(
            cuil: "20123456789",
            situacionBcra: 1,
            consultaOk: true,
            ultimaConsulta: DateTime.UtcNow.AddDays(-10));

        await _service.ConsultarYActualizarAsync(cliente.Id, cacheDias: 7);

        Assert.Equal(1, _fakeHttp.CallCount);
    }

    [Fact]
    public async Task ForzarActualizacion_CacheVigente_IgualLlamaHttp()
    {
        _fakeHttp.SetResponse(HttpStatusCode.OK, BcraJson(1));

        // Cache fresco, pero ForzarActualizacion debe ignorarlo
        var cliente = await SeedClienteAsync(
            cuil: "20123456789",
            consultaOk: true,
            ultimaConsulta: DateTime.UtcNow.AddDays(-1));

        await _service.ForzarActualizacionAsync(cliente.Id);

        Assert.Equal(1, _fakeHttp.CallCount);
    }

    // -------------------------------------------------------------------------
    // Respuesta BCRA — sin resultados
    // -------------------------------------------------------------------------

    [Fact]
    public async Task ConsultarYActualizar_RespuestaSinResultados_MarcaError()
    {
        _fakeHttp.SetResponse(HttpStatusCode.OK, BcraSinResultadosJson());

        var cliente = await SeedClienteAsync(cuil: "20123456789");

        await _service.ConsultarYActualizarAsync(cliente.Id);

        _context.ChangeTracker.Clear();
        var bd = await _context.Clientes.FindAsync(cliente.Id);
        Assert.False(bd!.SituacionCrediticiaConsultaOk);
        Assert.Equal("Respuesta sin resultados", bd.SituacionCrediticiaDescripcion);
    }

    // -------------------------------------------------------------------------
    // Respuesta BCRA — sin deudas (períodos vacíos)
    // -------------------------------------------------------------------------

    [Fact]
    public async Task ConsultarYActualizar_SinDeudas_MarcaSituacionCero()
    {
        _fakeHttp.SetResponse(HttpStatusCode.OK, BcraSinDeudasJson());

        var cliente = await SeedClienteAsync(cuil: "20123456789");

        await _service.ConsultarYActualizarAsync(cliente.Id);

        _context.ChangeTracker.Clear();
        var bd = await _context.Clientes.FindAsync(cliente.Id);
        Assert.True(bd!.SituacionCrediticiaConsultaOk);
        Assert.Equal(0, bd.SituacionCrediticiaBcra);
        Assert.Equal("Sin deudas registradas", bd.SituacionCrediticiaDescripcion);
    }

    [Fact]
    public async Task ConsultarYActualizar_PeriodosNull_NoLanzaYMarcaSinDeudas()
    {
        // Respuesta 200 con "periodos": null (no es un arreglo): no debe lanzar InvalidOperationException.
        _fakeHttp.SetResponse(HttpStatusCode.OK, """{"status":200,"results":{"identificacion":20123456789,"periodos":null}}""");

        var cliente = await SeedClienteAsync(cuil: "20123456789");

        await _service.ConsultarYActualizarAsync(cliente.Id);

        _context.ChangeTracker.Clear();
        var bd = await _context.Clientes.FindAsync(cliente.Id);
        Assert.True(bd!.SituacionCrediticiaConsultaOk);
        Assert.Equal(0, bd.SituacionCrediticiaBcra);
    }

    // -------------------------------------------------------------------------
    // Respuesta BCRA — peor situación
    // -------------------------------------------------------------------------

    [Fact]
    public async Task ConsultarYActualizar_MultipleEntidades_UsaPeorSituacion()
    {
        // Entidades con situaciones 1, 3, 2 → peor = 3
        _fakeHttp.SetResponse(HttpStatusCode.OK, BcraJson(1, 3, 2));

        var cliente = await SeedClienteAsync(cuil: "20123456789");

        await _service.ConsultarYActualizarAsync(cliente.Id);

        _context.ChangeTracker.Clear();
        var bd = await _context.Clientes.FindAsync(cliente.Id);
        Assert.True(bd!.SituacionCrediticiaConsultaOk);
        Assert.Equal(3, bd.SituacionCrediticiaBcra);
        Assert.Equal("Con problemas", bd.SituacionCrediticiaDescripcion);
    }

    [Fact]
    public async Task ConsultarYActualizar_Situacion1_DescripcionNormal()
    {
        _fakeHttp.SetResponse(HttpStatusCode.OK, BcraJson(1));

        var cliente = await SeedClienteAsync(cuil: "20123456789");

        await _service.ConsultarYActualizarAsync(cliente.Id);

        _context.ChangeTracker.Clear();
        var bd = await _context.Clientes.FindAsync(cliente.Id);
        Assert.Equal(1, bd!.SituacionCrediticiaBcra);
        Assert.Equal("Normal", bd.SituacionCrediticiaDescripcion);
    }

    [Fact]
    public async Task ConsultarYActualizar_Situacion5_DescripcionIrrecuperable()
    {
        _fakeHttp.SetResponse(HttpStatusCode.OK, BcraJson(5));

        var cliente = await SeedClienteAsync(cuil: "20123456789");

        await _service.ConsultarYActualizarAsync(cliente.Id);

        _context.ChangeTracker.Clear();
        var bd = await _context.Clientes.FindAsync(cliente.Id);
        Assert.Equal(5, bd!.SituacionCrediticiaBcra);
        Assert.Equal("Irrecuperable", bd.SituacionCrediticiaDescripcion);
    }

    // -------------------------------------------------------------------------
    // Errores HTTP
    // -------------------------------------------------------------------------

    [Fact]
    public async Task ConsultarYActualizar_Http404_MarcaSinDeudas()
    {
        // La Central de Deudores responde 404 cuando la identificación no tiene
        // registros: debe interpretarse como "sin deudas", no como error.
        _fakeHttp.SetResponse(HttpStatusCode.NotFound, """{ "status": 404, "errorMessages": ["No existe registro"] }""");

        var cliente = await SeedClienteAsync(cuil: "20123456789");

        await _service.ConsultarYActualizarAsync(cliente.Id);

        _context.ChangeTracker.Clear();
        var bd = await _context.Clientes.FindAsync(cliente.Id);
        Assert.True(bd!.SituacionCrediticiaConsultaOk);
        Assert.Equal(0, bd.SituacionCrediticiaBcra);
        Assert.Equal("Sin registro en BCRA (no encontrado)", bd.SituacionCrediticiaDescripcion);
    }

    [Fact]
    public async Task ConsultarYActualizar_ErrorHttp500_MarcaError()
    {
        _fakeHttp.SetResponse(HttpStatusCode.InternalServerError, "");

        var cliente = await SeedClienteAsync(cuil: "20123456789");

        await _service.ConsultarYActualizarAsync(cliente.Id);

        _context.ChangeTracker.Clear();
        var bd = await _context.Clientes.FindAsync(cliente.Id);
        Assert.False(bd!.SituacionCrediticiaConsultaOk);
        Assert.Contains("500", bd.SituacionCrediticiaDescripcion);
    }

    [Fact]
    public async Task ConsultarYActualizar_Http503EnMantenimiento_MarcaErrorYConservaElUltimoExito()
    {
        // Lo que contesta la Central de Deudores cuando está en mantenimiento (visto el 2026-12-17).
        _fakeHttp.SetResponse(HttpStatusCode.ServiceUnavailable,
            """{ "status": 503, "errorMessages": ["El servicio se encuentra en mantenimiento"] }""");
        var exitoAnterior = DateTime.UtcNow.AddDays(-10);
        var cliente = await SeedClienteAsync(cuil: "20123456789", situacionUltimoExito: 1,
            descripcionUltimoExito: "Normal", ultimoExitoUtc: exitoAnterior);

        await _service.ConsultarYActualizarAsync(cliente.Id);

        _context.ChangeTracker.Clear();
        var bd = await _context.Clientes.FindAsync(cliente.Id);
        Assert.False(bd!.SituacionCrediticiaConsultaOk);
        Assert.Equal("Error API (503)", bd.SituacionCrediticiaDescripcion);
        Assert.Null(bd.SituacionCrediticiaBcra);
        Assert.Equal(1, bd.SituacionCrediticiaBcraUltimoExito);
        Assert.Equal("Normal", bd.SituacionCrediticiaDescripcionUltimoExito);
        Assert.Equal(1, _fakeHttp.CallCount);
    }

    [Fact]
    public async Task ConsultarYActualizar_ConsultaLaCentralDeDeudoresRealConElCuil()
    {
        _fakeHttp.SetResponse(HttpStatusCode.NotFound, """{ "status": 404, "errorMessages": ["No existe registro"] }""");
        var cliente = await SeedClienteAsync(cuil: "20123456789");

        await _service.ConsultarYActualizarAsync(cliente.Id);

        Assert.Equal(new Uri("https://api.bcra.gob.ar/CentralDeDeudores/v1.0/Deudas/20123456789"), _fakeHttp.UltimaUri);
    }

    [Fact]
    public async Task ConsultarYActualizar_Http429_MarcaRateLimit()
    {
        _fakeHttp.SetResponse(HttpStatusCode.TooManyRequests, """{ "status": 429 }""");

        var cliente = await SeedClienteAsync(cuil: "20123456789");

        await _service.ConsultarYActualizarAsync(cliente.Id);

        _context.ChangeTracker.Clear();
        var bd = await _context.Clientes.FindAsync(cliente.Id);
        Assert.False(bd!.SituacionCrediticiaConsultaOk);
        Assert.Equal("BCRA limitó las consultas (429)", bd.SituacionCrediticiaDescripcion);
        Assert.Equal(1, _fakeHttp.CallCount);
    }

    [Fact]
    public async Task ConsultarYActualizar_ErrorRedTransitorio_ReintentaYActualiza()
    {
        _fakeHttp.EnqueueException(new HttpRequestException("connection reset"));
        _fakeHttp.EnqueueResponse(HttpStatusCode.OK, BcraJson(2));

        var cliente = await SeedClienteAsync(cuil: "20123456789");

        await _service.ConsultarYActualizarAsync(cliente.Id);

        _context.ChangeTracker.Clear();
        var bd = await _context.Clientes.FindAsync(cliente.Id);
        Assert.True(bd!.SituacionCrediticiaConsultaOk);
        Assert.Equal(2, bd.SituacionCrediticiaBcra);
        Assert.Equal(2, _fakeHttp.CallCount);
    }

    [Fact]
    public async Task ConsultarYActualizar_ErrorTransitorioReciente_NoReconsulta()
    {
        var cliente = await SeedClienteAsync(
            cuil: "20123456789",
            descripcion: "Error de conexión con BCRA",
            ultimaConsulta: DateTime.UtcNow.AddMinutes(-10),
            consultaOk: false);

        await _service.ConsultarYActualizarAsync(cliente.Id);

        Assert.Equal(0, _fakeHttp.CallCount);
    }

    [Fact]
    public async Task ForzarActualizacion_ErrorTransitorioReciente_IgualReconsulta()
    {
        _fakeHttp.SetResponse(HttpStatusCode.OK, BcraJson(1));

        var cliente = await SeedClienteAsync(
            cuil: "20123456789",
            descripcion: "Error de conexión con BCRA",
            ultimaConsulta: DateTime.UtcNow.AddMinutes(-10),
            consultaOk: false);

        await _service.ForzarActualizacionAsync(cliente.Id);

        Assert.Equal(1, _fakeHttp.CallCount);
    }

    [Fact]
    public async Task ConsultarYActualizar_JsonInvalido_MarcaError()
    {
        _fakeHttp.SetResponse(HttpStatusCode.OK, "{ invalid json");

        var cliente = await SeedClienteAsync(cuil: "20123456789");

        await _service.ConsultarYActualizarAsync(cliente.Id);

        _context.ChangeTracker.Clear();
        var bd = await _context.Clientes.FindAsync(cliente.Id);
        Assert.False(bd!.SituacionCrediticiaConsultaOk);
        Assert.Equal("Respuesta BCRA inválida", bd.SituacionCrediticiaDescripcion);
    }

    // -------------------------------------------------------------------------
    // FASE 11C — último intento vs. última consulta exitosa
    // -------------------------------------------------------------------------

    [Fact]
    public async Task ConsultarYActualizar_ConsultaExitosa_ActualizaUltimoIntentoYUltimoExito()
    {
        _fakeHttp.SetResponse(HttpStatusCode.OK, BcraJson(2));

        var cliente = await SeedClienteAsync(cuil: "20123456789");

        await _service.ConsultarYActualizarAsync(cliente.Id);

        _context.ChangeTracker.Clear();
        var bd = await _context.Clientes.FindAsync(cliente.Id);

        Assert.True(bd!.SituacionCrediticiaConsultaOk);
        Assert.Equal(2, bd.SituacionCrediticiaBcra);
        Assert.NotNull(bd.SituacionCrediticiaUltimaConsultaUtc);

        Assert.Equal(2, bd.SituacionCrediticiaBcraUltimoExito);
        Assert.Equal(bd.SituacionCrediticiaDescripcion, bd.SituacionCrediticiaDescripcionUltimoExito);
        Assert.Equal(bd.SituacionCrediticiaPeriodo, bd.SituacionCrediticiaPeriodoUltimoExito);
        Assert.Equal(bd.SituacionCrediticiaUltimaConsultaUtc, bd.SituacionCrediticiaUltimoExitoUtc);
    }

    [Fact]
    public async Task ConsultarYActualizar_ErrorHttp500ConUltimoExitoPrevio_NoBorraUltimoExito()
    {
        _fakeHttp.SetResponse(HttpStatusCode.InternalServerError, "");

        var cliente = await SeedClienteAsync(
            cuil: "20123456789",
            situacionBcra: 1,
            descripcion: "Normal",
            consultaOk: true,
            ultimaConsulta: DateTime.UtcNow.AddDays(-10), // cache vencido: fuerza reconsulta
            situacionUltimoExito: 1,
            descripcionUltimoExito: "Normal",
            ultimoExitoUtc: DateTime.UtcNow.AddDays(-10));

        await _service.ConsultarYActualizarAsync(cliente.Id);

        _context.ChangeTracker.Clear();
        var bd = await _context.Clientes.FindAsync(cliente.Id);

        Assert.False(bd!.SituacionCrediticiaConsultaOk); // último intento: falló
        Assert.Equal(1, bd.SituacionCrediticiaBcraUltimoExito); // último éxito: intacto
        Assert.Equal("Normal", bd.SituacionCrediticiaDescripcionUltimoExito);
    }

    [Fact]
    public async Task ConsultarYActualizar_Http429ConUltimoExitoPrevio_NoBorraUltimoExito()
    {
        _fakeHttp.SetResponse(HttpStatusCode.TooManyRequests, """{ "status": 429 }""");

        var cliente = await SeedClienteAsync(
            cuil: "20123456789",
            situacionBcra: 3,
            descripcion: "Con problemas",
            consultaOk: true,
            ultimaConsulta: DateTime.UtcNow.AddDays(-10),
            situacionUltimoExito: 3,
            descripcionUltimoExito: "Con problemas",
            ultimoExitoUtc: DateTime.UtcNow.AddDays(-10));

        await _service.ConsultarYActualizarAsync(cliente.Id);

        _context.ChangeTracker.Clear();
        var bd = await _context.Clientes.FindAsync(cliente.Id);

        Assert.False(bd!.SituacionCrediticiaConsultaOk);
        Assert.Equal(3, bd.SituacionCrediticiaBcraUltimoExito);
        Assert.Equal("Con problemas", bd.SituacionCrediticiaDescripcionUltimoExito);
    }

    [Fact]
    public async Task ConsultarYActualizar_JsonInvalidoConUltimoExitoPrevio_NoBorraUltimoExito()
    {
        _fakeHttp.SetResponse(HttpStatusCode.OK, "{ invalid json");

        var cliente = await SeedClienteAsync(
            cuil: "20123456789",
            situacionBcra: 0,
            descripcion: "Sin deudas registradas",
            consultaOk: true,
            ultimaConsulta: DateTime.UtcNow.AddDays(-10),
            situacionUltimoExito: 0,
            descripcionUltimoExito: "Sin deudas registradas",
            ultimoExitoUtc: DateTime.UtcNow.AddDays(-10));

        await _service.ConsultarYActualizarAsync(cliente.Id);

        _context.ChangeTracker.Clear();
        var bd = await _context.Clientes.FindAsync(cliente.Id);

        Assert.False(bd!.SituacionCrediticiaConsultaOk);
        Assert.Equal(0, bd.SituacionCrediticiaBcraUltimoExito);
        Assert.Equal("Sin deudas registradas", bd.SituacionCrediticiaDescripcionUltimoExito);
    }

    [Fact]
    public async Task ConsultarYActualizar_Timeout_ReintentaUnaVezYActualiza()
    {
        // 1 timeout + 1 éxito: el retry único debe recuperar la consulta.
        _fakeHttp.EnqueueException(new TaskCanceledException());
        _fakeHttp.EnqueueResponse(HttpStatusCode.OK, BcraJson(1));

        var cliente = await SeedClienteAsync(cuil: "20123456789");

        await _service.ConsultarYActualizarAsync(cliente.Id);

        _context.ChangeTracker.Clear();
        var bd = await _context.Clientes.FindAsync(cliente.Id);

        Assert.True(bd!.SituacionCrediticiaConsultaOk);
        Assert.Equal(1, bd.SituacionCrediticiaBcra);
        Assert.Equal(2, _fakeHttp.CallCount);
    }

    [Fact]
    public async Task ConsultarYActualizar_TimeoutPersistente_MaximoDosIntentosYMarcaError()
    {
        // 2 timeouts consecutivos: máximo 2 intentos totales (1 retry), luego marca error.
        _fakeHttp.EnqueueException(new TaskCanceledException());
        _fakeHttp.EnqueueException(new TaskCanceledException());

        var cliente = await SeedClienteAsync(cuil: "20123456789");

        await _service.ConsultarYActualizarAsync(cliente.Id);

        _context.ChangeTracker.Clear();
        var bd = await _context.Clientes.FindAsync(cliente.Id);

        Assert.False(bd!.SituacionCrediticiaConsultaOk);
        Assert.Equal("Timeout al consultar BCRA", bd.SituacionCrediticiaDescripcion);
        Assert.Equal(2, _fakeHttp.CallCount);
    }

    [Fact]
    public async Task ConsultarYActualizar_BcraNoResponde_RespetaElPresupuestoTotalYNoCuelgaLaPantalla()
    {
        // Regresion del colgado de Cliente/Details en CI: api.bcra.gob.ar sin responder dejaba el request
        // 2 x HttpClient.Timeout (15 s en produccion). Aca el HttpClient no tiene timeout propio y el handler
        // nunca responde: solo el presupuesto total (300 ms) puede terminar la consulta, y sin reintentar.
        // No se mide el tiempo transcurrido (inestable con la suite en paralelo): si el presupuesto no se
        // respeta, la consulta no termina y la guarda de 60 s falla la prueba.
        _fakeHttp.EnqueueHang();
        _fakeHttp.EnqueueHang();
        var httpClient = new HttpClient(_fakeHttp) { Timeout = Timeout.InfiniteTimeSpan };
        var service = new SituacionCrediticiaBcraService(
            httpClient,
            new SingletonDbContextFactoryBcra(_options),
            NullLogger<SituacionCrediticiaBcraService>.Instance,
            TimeSpan.FromMilliseconds(300));

        var cliente = await SeedClienteAsync(cuil: "20123456789");

        var consulta = service.ConsultarYActualizarAsync(cliente.Id);
        var terminoAntesDeLaGuarda = await Task.WhenAny(consulta, Task.Delay(TimeSpan.FromSeconds(60))) == consulta;
        Assert.True(terminoAntesDeLaGuarda, "La consulta BCRA no respeta el presupuesto total: sigue colgada.");
        await consulta;
        Assert.Equal(1, _fakeHttp.CallCount);

        _context.ChangeTracker.Clear();
        var bd = await _context.Clientes.FindAsync(cliente.Id);
        Assert.False(bd!.SituacionCrediticiaConsultaOk);
        Assert.Equal("Timeout al consultar BCRA", bd.SituacionCrediticiaDescripcion);
    }

    // -------------------------------------------------------------------------
    // Cliente inexistente — no lanza
    // -------------------------------------------------------------------------

    [Fact]
    public async Task ConsultarYActualizar_ClienteInexistente_NoLanza()
    {
        await _service.ConsultarYActualizarAsync(99999); // no debe lanzar
    }
}

// ---------------------------------------------------------------------------
// Fake HTTP handler
// ---------------------------------------------------------------------------

internal sealed class FakeHttpHandlerBcra : HttpMessageHandler
{
    private readonly Queue<object> _queue = new();
    private HttpStatusCode _statusCode = HttpStatusCode.OK;
    private string _content = "{}";
    public int CallCount { get; private set; }
    public Uri? UltimaUri { get; private set; }

    public void SetResponse(HttpStatusCode statusCode, string content)
    {
        _queue.Clear();
        _statusCode = statusCode;
        _content = content;
    }

    public void EnqueueResponse(HttpStatusCode statusCode, string content)
    {
        _queue.Enqueue(new FakeBcraResponse(statusCode, content));
    }

    public void EnqueueException(Exception exception)
    {
        _queue.Enqueue(exception);
    }

    /// <summary>Simula un servidor que acepta la conexion y nunca responde (solo termina por cancelacion).</summary>
    public void EnqueueHang()
    {
        _queue.Enqueue(HangMarker);
    }

    private static readonly object HangMarker = new();

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        CallCount++;
        UltimaUri = request.RequestUri;

        if (_queue.Count > 0)
        {
            var next = _queue.Dequeue();
            if (ReferenceEquals(next, HangMarker))
                return HangAsync(cancellationToken);

            if (next is Exception exception)
                return Task.FromException<HttpResponseMessage>(exception);

            var queued = (FakeBcraResponse)next;
            return Task.FromResult(CreateResponse(queued.StatusCode, queued.Content));
        }

        return Task.FromResult(CreateResponse(_statusCode, _content));
    }

    private static async Task<HttpResponseMessage> HangAsync(CancellationToken cancellationToken)
    {
        await Task.Delay(Timeout.Infinite, cancellationToken);
        throw new InvalidOperationException("inalcanzable");
    }

    private static HttpResponseMessage CreateResponse(HttpStatusCode statusCode, string content)
    {
        return new HttpResponseMessage(statusCode)
        {
            Content = new StringContent(content, Encoding.UTF8, "application/json")
        };
    }

    private readonly record struct FakeBcraResponse(HttpStatusCode StatusCode, string Content);
}

// ---------------------------------------------------------------------------
// IDbContextFactory<AppDbContext> wrapper over a single shared context
// ---------------------------------------------------------------------------

internal sealed class SingletonDbContextFactoryBcra : IDbContextFactory<AppDbContext>
{
    private readonly DbContextOptions<AppDbContext> _options;
    public SingletonDbContextFactoryBcra(DbContextOptions<AppDbContext> options) => _options = options;
    public AppDbContext CreateDbContext() => new AppDbContext(_options);
    public Task<AppDbContext> CreateDbContextAsync(CancellationToken ct = default) => Task.FromResult(new AppDbContext(_options));
}
