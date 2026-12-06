using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using TheBuryProject.Data;
using Xunit;

namespace TheBuryProject.Tests.Unit;

public sealed class LaboratorioGuardTests : IDisposable
{
    // La base admitida depende del marcador local de cada copia (TheBuryDolar_dev en las fases 1 a 3, TheBuryDolar_f4 en la fase 4).
    private static string Permitida =>
        @"Server=(localdb)\MSSQLLocalDB;Database=" + LaboratorioGuard.BaseActiva + ";Trusted_Connection=True;TrustServerCertificate=True";

    private readonly DirectoryInfo _raiz = Directory.CreateTempSubdirectory("lab-guard-");

    public void Dispose() => _raiz.Delete(recursive: true);

    [Fact]
    public void SoloAdmiteLaBaseExclusiva()
    {
        LaboratorioGuard.VerificarArranque("Development", Permitida);
        Assert.True(LaboratorioGuard.EsBaseDeLaboratorio(
            @"Data Source=(LocalDB)\mssqllocaldb;Initial Catalog=" + LaboratorioGuard.BaseActiva.ToUpperInvariant() + ";Integrated Security=True"));
    }

    [Theory]
    [InlineData(@"Server=(localdb)\MSSQLLocalDB;Database=TheBuryProjectDb;Trusted_Connection=True")]
    [InlineData(@"Server=(localdb)\MSSQLLocalDB;Database=TheBuryDolar_dev2;Trusted_Connection=True")]
    [InlineData(@"Server=(localdb)\MSSQLLocalDB;Database=master;Trusted_Connection=True")]
    [InlineData(@"Server=(localdb)\MSSQLLocalDB;Trusted_Connection=True")]
    [InlineData(@"Server=192.168.50.162;Database=TheBuryDolar_dev;User Id=a;Password=b")]
    [InlineData(@"Server=.;Database=TheBuryDolar_dev;Trusted_Connection=True")]
    [InlineData(@"Server=(localdb)\MSSQLLocalDB;Database=TheBuryDolar_dev;AttachDbFilename=C:\datos\real.mdf")]
    [InlineData(@"Server=(localdb)\MSSQLLocalDB;Database=TheBuryDolar_dev;Failover Partner=otro")]
    [InlineData("esto no es una cadena")]
    [InlineData("")]
    [InlineData(null)]
    public void RechazaCualquierOtroDestino(string? cadena)
    {
        Assert.Throws<LaboratorioBaseNoPermitidaException>(
            () => LaboratorioGuard.VerificarArranque("Development", cadena));
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public void SoloArrancaEnDevelopment(string entorno)
    {
        Assert.Throws<LaboratorioBaseNoPermitidaException>(() => LaboratorioGuard.VerificarArranque(entorno, Permitida));
    }

    [Fact]
    public void ElMensajeNoFiltraCredenciales()
    {
        var error = Assert.Throws<LaboratorioBaseNoPermitidaException>(() => LaboratorioGuard.VerificarArranque(
            "Development", "Server=srv;Database=otra;User Id=usuarioSecreto;Password=claveSecreta"));

        Assert.DoesNotContain("claveSecreta", error.Message);
        Assert.DoesNotContain("usuarioSecreto", error.Message);
    }

    [Fact]
    public void SeActivaPorMarcadorEnUnDirectorioSuperiorOPorConfiguracion()
    {
        var sinConfiguracion = new ConfigurationBuilder().Build();
        var interno = _raiz.CreateSubdirectory("bin").CreateSubdirectory("Debug").FullName;
        Assert.False(LaboratorioGuard.TieneMarcador(interno));

        File.WriteAllText(Path.Combine(_raiz.FullName, LaboratorioGuard.ArchivoMarcador), string.Empty);

        Assert.True(LaboratorioGuard.EsLaboratorio(sinConfiguracion, null, interno));
        Assert.True(LaboratorioGuard.EsLaboratorio(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { [LaboratorioGuard.ClaveConfiguracion] = "true" })
            .Build()));
    }

    [Theory]
    [InlineData("NoExiste_laboratorio")]
    [InlineData("master")]
    public async Task ElInterceptorRechazaAbrirOtraBase(string baseDestino)
    {
        var opciones = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer($@"Server=(localdb)\MSSQLLocalDB;Database={baseDestino};Trusted_Connection=True")
            .AddInterceptors(LaboratorioGuard.Interceptor)
            .Options;
        await using var contexto = new AppDbContext(opciones);

        await Assert.ThrowsAsync<LaboratorioBaseNoPermitidaException>(() => contexto.Database.OpenConnectionAsync());
        Assert.Throws<LaboratorioBaseNoPermitidaException>(() => contexto.Database.OpenConnection());
    }
}
