using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Geografia;
using TheBuryProject.Tests.Helpers;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Q-44: descarga de la lista oficial sobre SQLite con una API falsa. Primera carga, descarga igual que no reescribe, cambio que
/// reemplaza, falla y respuesta incompleta que conservan lo anterior, cuándo corresponde descargar y una sola descarga a la vez.
/// </summary>
public class CatalogoGeograficoServiceTests : IDisposable
{
    private static readonly DateTime Ahora = new(2026, 12, 27, 15, 0, 0, DateTimeKind.Utc);

    private readonly SqliteConnection _connection;
    private readonly AppDbContext _context;
    private readonly GeorefFalso _georef = new();
    private readonly RelojComercialFake _reloj = new(new DateOnly(2026, 12, 27)) { AhoraUtc = Ahora };
    private readonly CatalogoGeograficoCandado _candado = new();
    private readonly CatalogoGeograficoService _service;

    public CatalogoGeograficoServiceTests()
    {
        _connection = new SqliteConnection($"DataSource={Guid.NewGuid():N};Mode=Memory;Cache=Shared");
        _connection.Open();
        _context = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options);
        _context.Database.EnsureCreated();
        _service = new CatalogoGeograficoService(_context, _georef, _reloj, _candado, NullLogger<CatalogoGeograficoService>.Instance);
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    private sealed class GeorefFalso : IGeorefCliente
    {
        public Func<DescargaGeoref> Respuesta { get; set; } = () => Descarga();
        public int Pedidos { get; private set; }

        public Task<DescargaGeoref> DescargarAsync(CancellationToken cancellationToken)
        {
            Pedidos++;
            return Task.FromResult(Respuesta());
        }
    }

    /// <summary>Las 24 provincias y <paramref name="localidades"/> localidades de Buenos Aires (la API real trae 4.037).</summary>
    private static DescargaGeoref Descarga(int localidades = CatalogoGeograficoService.MinimoLocalidades, string primera = "Lanús Este") =>
        new(
            ProvinciasArgentinas.Oficiales.Select(p => new ProvinciaGeoref(p.Codigo, p.Nombre)).ToList(),
            Enumerable.Range(1, localidades)
                .Select(i => new LocalidadGeoref($"06{i:D8}", "06", i == 1 ? primera : $"Localidad {i:D4}", "Lanús", "Entidad"))
                .ToList());

    private Task<CatalogoGeograficoEstado> EstadoAsync() =>
        _context.CatalogoGeograficoEstado.AsNoTracking().SingleAsync(e => e.Id == CatalogoGeograficoEstado.IdUnico);

    [Fact]
    public async Task AntesDeDescargar_HayProvinciasSembradasYNingunaLocalidad()
    {
        var catalogo = await _service.ObtenerCatalogoAsync();

        Assert.Equal(24, await _context.ProvinciasOficiales.CountAsync());
        Assert.Equal(24, catalogo.Provincias.Count);
        Assert.False(catalogo.TieneLocalidades);
        Assert.Null((await EstadoAsync()).Revision);
        Assert.Empty(await _service.BuscarAsync("lanus", null, 10));
    }

    [Fact]
    public async Task PrimeraDescarga_GuardaLaLista_YLaBusquedaLaUsa()
    {
        var resultado = await _service.ActualizarAsync(DisparadorActualizacionCatalogo.Usuario, "prueba");

        Assert.True(resultado.Exitoso);
        Assert.Equal(ResultadoActualizacionCatalogo.Correcto, resultado.Resultado);
        Assert.Equal(CatalogoGeograficoService.MinimoLocalidades, await _context.LocalidadesOficiales.CountAsync());
        var estado = await EstadoAsync();
        Assert.NotNull(estado.Revision);
        Assert.Equal(CatalogoGeograficoService.MinimoLocalidades, estado.CantidadLocalidades);
        Assert.Equal(64, estado.Huella?.Length);
        Assert.Equal(Ahora, estado.UltimaActualizacionUtc);
        Assert.Equal(ResultadoActualizacionCatalogo.Correcto, estado.UltimoResultado);

        var sugerida = Assert.Single(await _service.BuscarAsync("lanus", "Buenos Aires", 10));
        Assert.Equal(("Lanús Este", "Buenos Aires", "Lanús"), (sugerida.Nombre, sugerida.Provincia, sugerida.Departamento));
    }

    [Fact]
    public async Task LaMismaLista_NoSeReescribe_PeroCuentaComoAlDia()
    {
        await _service.ActualizarAsync(DisparadorActualizacionCatalogo.Usuario, "prueba");
        var antes = await EstadoAsync();
        _reloj.AhoraUtc = Ahora.AddDays(31);

        var resultado = await _service.ActualizarAsync(DisparadorActualizacionCatalogo.Programada, "Sistema");

        Assert.True(resultado.Exitoso);
        Assert.Equal(ResultadoActualizacionCatalogo.SinCambios, resultado.Resultado);
        var despues = await EstadoAsync();
        Assert.Equal(antes.Revision, despues.Revision);
        Assert.Equal(Ahora.AddDays(31), despues.UltimaActualizacionUtc);
        Assert.False(CatalogoGeograficoService.CorrespondeDescargar(despues, Ahora.AddDays(32)));
    }

    [Fact]
    public async Task UnaListaDistinta_ReemplazaLaAnterior_ConOtraRevision()
    {
        await _service.ActualizarAsync(DisparadorActualizacionCatalogo.Usuario, "prueba");
        var antes = await EstadoAsync();
        Assert.Single(await _service.BuscarAsync("lanus este", null, 10));
        _georef.Respuesta = () => Descarga(CatalogoGeograficoService.MinimoLocalidades + 1, primera: "Remedios de Escalada");

        var resultado = await _service.ActualizarAsync(DisparadorActualizacionCatalogo.Usuario, "prueba");

        Assert.Equal(ResultadoActualizacionCatalogo.Correcto, resultado.Resultado);
        var despues = await EstadoAsync();
        Assert.NotEqual(antes.Revision, despues.Revision);
        Assert.Equal(CatalogoGeograficoService.MinimoLocalidades + 1, await _context.LocalidadesOficiales.CountAsync());
        Assert.Empty(await _service.BuscarAsync("lanus este", null, 10));
        Assert.Single(await _service.BuscarAsync("remedios", null, 10));
    }

    [Fact]
    public async Task UnaFallaDeLaApi_ConservaLaListaAnterior_YLaAnota()
    {
        await _service.ActualizarAsync(DisparadorActualizacionCatalogo.Usuario, "prueba");
        var antes = await EstadoAsync();
        _reloj.AhoraUtc = Ahora.AddHours(2);
        _georef.Respuesta = () => throw new GeorefException("No se pudo conectar con la API Georef.", esTransitorio: true);

        var resultado = await _service.ActualizarAsync(DisparadorActualizacionCatalogo.Usuario, "prueba");

        Assert.False(resultado.Exitoso);
        Assert.Equal(ResultadoActualizacionCatalogo.Error, resultado.Resultado);
        var despues = await EstadoAsync();
        Assert.Equal(antes.Revision, despues.Revision);
        Assert.Equal(antes.UltimaActualizacionUtc, despues.UltimaActualizacionUtc);
        Assert.Equal(Ahora.AddHours(2), despues.UltimoIntentoUtc);
        Assert.Equal("No se pudo conectar con la API Georef.", despues.UltimoMensaje);
        Assert.Equal(CatalogoGeograficoService.MinimoLocalidades, await _context.LocalidadesOficiales.CountAsync());
        Assert.True((await _service.ObtenerCatalogoAsync()).TieneLocalidades);
    }

    [Fact]
    public async Task UnaRespuestaIncompleta_NoReemplazaNada()
    {
        _georef.Respuesta = () => Descarga(localidades: 120);

        var resultado = await _service.ActualizarAsync(DisparadorActualizacionCatalogo.Usuario, "prueba");

        Assert.False(resultado.Exitoso);
        Assert.Contains("Se conserva la lista anterior", resultado.Mensaje);
        Assert.Equal(0, await _context.LocalidadesOficiales.CountAsync());
        Assert.Null((await EstadoAsync()).Revision);
    }

    [Fact]
    public void Validar_RechazaProvinciasDeMenos_IdsRepetidos_YProvinciasDesconocidas()
    {
        var buena = Descarga();
        Assert.Null(CatalogoGeograficoService.Validar(buena));

        Assert.NotNull(CatalogoGeograficoService.Validar(buena with { Provincias = buena.Provincias.Take(10).ToList() }));
        Assert.NotNull(CatalogoGeograficoService.Validar(buena with { Localidades = [.. buena.Localidades, buena.Localidades[0]] }));
        Assert.NotNull(CatalogoGeograficoService.Validar(
            buena with { Localidades = [.. buena.Localidades, new LocalidadGeoref("9999999999", "99", "Narnia", null, null)] }));
        Assert.NotNull(CatalogoGeograficoService.Validar(
            buena with { Localidades = [.. buena.Localidades, new LocalidadGeoref("0699999999", "06", "", null, null)] }));
    }

    [Fact]
    public void LaHuella_NoDependeDelOrden()
    {
        var descarga = Descarga();
        var invertida = new DescargaGeoref(descarga.Provincias.Reverse().ToList(), descarga.Localidades.Reverse().ToList());

        Assert.Equal(CatalogoGeograficoService.CalcularHuella(descarga), CatalogoGeograficoService.CalcularHuella(invertida));
        Assert.NotEqual(CatalogoGeograficoService.CalcularHuella(descarga), CatalogoGeograficoService.CalcularHuella(Descarga(primera: "Gerli")));
    }

    public static TheoryData<int?, int?, ResultadoActualizacionCatalogo, bool> Casos() => new()
    {
        // Horas desde el último intento, días desde la última descarga correcta, resultado del último intento, ¿descarga?
        { null, null, ResultadoActualizacionCatalogo.Ninguno, true },
        { 2, null, ResultadoActualizacionCatalogo.Error, false },
        { 7, null, ResultadoActualizacionCatalogo.Error, true },
        { 0, 0, ResultadoActualizacionCatalogo.Correcto, false },
        { 240, 10, ResultadoActualizacionCatalogo.Correcto, false },
        { 744, 31, ResultadoActualizacionCatalogo.Correcto, true },
        { 3, 40, ResultadoActualizacionCatalogo.Error, false },
    };

    [Theory]
    [MemberData(nameof(Casos))]
    public void CorrespondeDescargar_SegunLoGuardado(int? horasIntento, int? diasDescarga, ResultadoActualizacionCatalogo ultimo, bool descarga)
    {
        var estado = new CatalogoGeograficoEstado
        {
            UltimoIntentoUtc = horasIntento is { } h ? Ahora.AddHours(-h) : null,
            UltimaActualizacionUtc = diasDescarga is { } d ? Ahora.AddDays(-d) : null,
            UltimoResultado = ultimo,
        };

        Assert.Equal(descarga, CatalogoGeograficoService.CorrespondeDescargar(estado, Ahora));
    }

    [Fact]
    public async Task LaTareaProgramada_NoConsultaSiLaListaEstaAlDia()
    {
        await _service.ActualizarAsync(DisparadorActualizacionCatalogo.Usuario, "prueba");
        _reloj.AhoraUtc = Ahora.AddDays(3);

        await _service.ActualizarSiCorrespondeAsync();

        Assert.Equal(1, _georef.Pedidos);
    }

    [Fact]
    public async Task ConOtraDescargaEnCurso_NoSeDescargaDeNuevo()
    {
        Assert.True(_candado.IntentarTomar());
        try
        {
            var resultado = await _service.ActualizarAsync(DisparadorActualizacionCatalogo.Usuario, "prueba");

            Assert.False(resultado.Exitoso);
            Assert.Contains("en curso", resultado.Mensaje);
            Assert.Equal(0, _georef.Pedidos);
        }
        finally
        {
            _candado.Liberar();
        }
    }
}
