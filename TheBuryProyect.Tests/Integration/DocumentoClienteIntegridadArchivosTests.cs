using AutoMapper;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Integridad de los archivos de documentos de cliente: ninguna carga, reemplazo o eliminación puede
/// pisar o borrar el archivo de otro registro, y una operación fallida no deja archivos huérfanos.
/// Usa una base SQLite en archivo (una conexión por contexto) y una carpeta propia por prueba.
/// </summary>
public sealed class DocumentoClienteIntegridadArchivosTests : IDisposable
{
    private const string Carpeta = "uploads/documentos-clientes";

    private readonly string _raiz = Directory.CreateTempSubdirectory("doccli-").FullName;
    private readonly string _cadenaConexion;
    private readonly IMapper _mapper;
    private readonly int _clienteId;

    public DocumentoClienteIntegridadArchivosTests()
    {
        _cadenaConexion = $"DataSource={Path.Combine(_raiz, "pruebas.db")}";
        _mapper = new MapperConfiguration(
                cfg => cfg.AddProfile<MappingProfile>(),
                NullLoggerFactory.Instance)
            .CreateMapper();

        using var context = Contexto();
        context.Database.EnsureCreated();
        var cliente = new Cliente { Nombre = "Sintético", Apellido = "Integridad", NumeroDocumento = "90000001" };
        context.Clientes.Add(cliente);
        context.SaveChanges();
        _clienteId = cliente.Id;
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_raiz, recursive: true);
    }

    [Fact]
    public async Task CargasSimultaneas_MismoClienteTipoYExtension_ConservanLosDosArchivos()
    {
        // Las dos copias se esperan entre sí: ambas ya eligieron nombre y abrieron su archivo antes de escribir.
        var llegadas = 0;
        var ambasAbiertas = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task Esperar()
        {
            if (Interlocked.Increment(ref llegadas) == 2)
                ambasAbiertas.SetResult();
            await ambasAbiertas.Task.WaitAsync(TimeSpan.FromSeconds(10));
        }

        var uno = Pdf("contenido-uno");
        var dos = Pdf("contenido-dos");

        var cargas = await Task.WhenAll(
            Task.Run(() => SubirAsync(uno, antesDeCopiar: Esperar)),
            Task.Run(() => SubirAsync(dos, antesDeCopiar: Esperar)));

        Assert.NotEqual(cargas[0].RutaArchivo, cargas[1].RutaArchivo);
        Assert.Equal(uno, await DescargarAsync(cargas[0].Id));
        Assert.Equal(dos, await DescargarAsync(cargas[1].Id));
        Assert.Equal("dni.pdf", cargas[0].NombreArchivo);
        Assert.Equal(2, Archivos().Length);
    }

    [Fact]
    public async Task EliminarUna_NoAfectaLaOtra()
    {
        var primera = await SubirAsync(Pdf("primera"));
        var segunda = await SubirAsync(Pdf("segunda"));

        using (var context = Contexto())
            Assert.True(await Servicio(context).DeleteAsync(primera.Id));

        Assert.Equal(Pdf("segunda"), await DescargarAsync(segunda.Id));
        Assert.Single(Archivos());
    }

    [Fact]
    public async Task ReemplazarUna_NoAfectaLaOtra()
    {
        var primera = await SubirAsync(Pdf("primera"));
        var segunda = await SubirAsync(Pdf("segunda"));

        var nueva = await SubirAsync(Pdf("nueva"), reemplaza: primera.Id);

        Assert.Equal(Pdf("nueva"), await DescargarAsync(nueva.Id));
        Assert.Equal(Pdf("segunda"), await DescargarAsync(segunda.Id));
        Assert.Equal(2, Archivos().Length);
    }

    [Theory]
    [InlineData("uploads/documentos-clientes/compartido.pdf")]
    [InlineData("uploads\\documentos-clientes\\compartido.pdf")]
    [InlineData("uploads/documentos-clientes/./compartido.pdf")]
    public async Task RutaCompartida_Eliminar_ConservaElArchivoMientrasQuedeOtroRegistroActivo(string otraForma)
    {
        var ruta = CrearArchivo("compartido.pdf", Pdf("compartido"));
        var a = await SembrarAsync($"{Carpeta}/compartido.pdf");
        var b = await SembrarAsync(otraForma);

        using (var context = Contexto())
            Assert.True(await Servicio(context).DeleteAsync(a));

        Assert.Equal(Pdf("compartido"), await DescargarAsync(b));

        using (var context = Contexto())
            Assert.True(await Servicio(context).DeleteAsync(b));

        Assert.False(File.Exists(ruta));
    }

    [Fact]
    public async Task RutaCompartida_Reemplazar_ConservaElArchivoDelOtroRegistro()
    {
        CrearArchivo("compartido.pdf", Pdf("compartido"));
        var a = await SembrarAsync($"{Carpeta}/compartido.pdf");
        var b = await SembrarAsync($"{Carpeta}/compartido.pdf");

        var nueva = await SubirAsync(Pdf("nueva"), reemplaza: a);

        Assert.Equal(Pdf("compartido"), await DescargarAsync(b));
        Assert.Equal(Pdf("nueva"), await DescargarAsync(nueva.Id));
    }

    [Fact]
    public async Task FalloAlCopiar_NoDejaArchivoNiRegistro()
    {
        await Assert.ThrowsAnyAsync<Exception>(() => SubirAsync(
            Pdf("parcial"),
            antesDeCopiar: () => throw new IOException("disco lleno")));

        Assert.Empty(Archivos());
        using var context = Contexto();
        Assert.Empty(context.DocumentosCliente);
    }

    [Fact]
    public async Task FalloDeCarpeta_NoExponeLaRutaDelServidor()
    {
        File.WriteAllText(Path.Combine(_raiz, "uploads"), "un archivo donde debería ir la carpeta");

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => SubirAsync(Pdf("x")));

        Assert.DoesNotContain(_raiz, error.Message);
    }

    [Fact]
    public async Task FalloAlGuardarEnLaBase_NoDejaHuerfanoYConservaElDocumentoAReemplazar()
    {
        var anterior = await SubirAsync(Pdf("anterior"));

        await Assert.ThrowsAnyAsync<Exception>(() => SubirAsync(
            Pdf("nueva"),
            reemplaza: anterior.Id,
            interceptor: new FallaAlGuardar(despuesDeConfirmar: false)));

        Assert.Single(Archivos());
        Assert.Equal(Pdf("anterior"), await DescargarAsync(anterior.Id));
    }

    [Fact]
    public async Task FalloAlGuardarEnLaBase_ElContextoNoReintentaLoQueFallo()
    {
        var anterior = await SubirAsync(Pdf("anterior"));
        var interceptor = new FallaAlGuardar(despuesDeConfirmar: false);
        await using var context = Contexto(interceptor);

        await Assert.ThrowsAnyAsync<Exception>(() => Servicio(context).UploadAsync(new DocumentoClienteViewModel
        {
            ClienteId = _clienteId,
            TipoDocumento = TipoDocumentoCliente.DNI,
            Archivo = new ArchivoSintetico("dni.pdf", Pdf("nueva"), null),
            ReemplazarExistente = true,
            DocumentoAReemplazarId = anterior.Id
        }));

        Assert.False(context.ChangeTracker.HasChanges());
    }

    [Fact]
    public async Task FalloPosteriorAlCommit_AlReemplazar_NoDejaHuerfanoElArchivoAnterior()
    {
        var anterior = await SubirAsync(Pdf("anterior"));

        await Assert.ThrowsAnyAsync<Exception>(() => SubirAsync(
            Pdf("nueva"),
            reemplaza: anterior.Id,
            interceptor: new FallaAlGuardar(despuesDeConfirmar: true)));

        Assert.Equal(Pdf("nueva"), File.ReadAllBytes(Assert.Single(Archivos())));
    }

    [Fact]
    public async Task FalloPosteriorAlCommit_ConservaElArchivoDelRegistroGuardado()
    {
        await Assert.ThrowsAnyAsync<Exception>(() => SubirAsync(
            Pdf("confirmado"),
            interceptor: new FallaAlGuardar(despuesDeConfirmar: true)));

        int id;
        using (var context = Contexto())
            id = Assert.Single(context.DocumentosCliente.ToList()).Id;
        Assert.Equal(Pdf("confirmado"), await DescargarAsync(id));
    }

    [FactBorradoBloqueable]
    public async Task FalloAlBorrarElArchivo_NoConvierteEnErrorUnaOperacionYaAplicada()
    {
        // Cada archivo en su carpeta: en Linux se bloquea la carpeta y la carga nueva debe poder escribirse.
        var rutaEliminar = CrearArchivo("bloqueado/eliminar.pdf", Pdf("eliminar"));
        var rutaReemplazar = CrearArchivo("bloqueado/reemplazar.pdf", Pdf("reemplazar"));
        var aEliminar = await SembrarAsync($"{Carpeta}/bloqueado/eliminar.pdf");
        var aReemplazar = await SembrarAsync($"{Carpeta}/bloqueado/reemplazar.pdf");

        using (BloquearBorrado(rutaEliminar, rutaReemplazar))
        {
            using (var context = Contexto())
                Assert.True(await Servicio(context).DeleteAsync(aEliminar));
            var nueva = await SubirAsync(Pdf("nueva"), reemplaza: aReemplazar);

            Assert.Equal(Pdf("nueva"), await DescargarAsync(nueva.Id));
        }

        // Sin esto la prueba pasaría aunque el borrado no hubiera fallado.
        Assert.True(File.Exists(rutaEliminar));
        Assert.True(File.Exists(rutaReemplazar));
        using var verificacion = Contexto();
        Assert.Single(verificacion.DocumentosCliente.Where(d => !d.IsDeleted));
    }

    // ---------------------------------------------------------------- Helpers

    private AppDbContext Contexto(IInterceptor? interceptor = null)
    {
        var builder = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_cadenaConexion);
        if (interceptor != null)
            builder.AddInterceptors(interceptor);
        return new AppDbContext(builder.Options);
    }

    private DocumentoClienteService Servicio(AppDbContext context) => new(
        context, _mapper, NullLogger<DocumentoClienteService>.Instance, new EntornoDePrueba(_raiz));

    private async Task<DocumentoClienteViewModel> SubirAsync(
        byte[] contenido,
        int? reemplaza = null,
        Func<Task>? antesDeCopiar = null,
        IInterceptor? interceptor = null)
    {
        await using var context = Contexto(interceptor);
        return await Servicio(context).UploadAsync(new DocumentoClienteViewModel
        {
            ClienteId = _clienteId,
            TipoDocumento = TipoDocumentoCliente.DNI,
            Archivo = new ArchivoSintetico("dni.pdf", contenido, antesDeCopiar),
            ReemplazarExistente = reemplaza.HasValue,
            DocumentoAReemplazarId = reemplaza
        });
    }

    private async Task<byte[]> DescargarAsync(int id)
    {
        await using var context = Contexto();
        return await Servicio(context).DescargarArchivoAsync(id);
    }

    private async Task<int> SembrarAsync(string ruta)
    {
        await using var context = Contexto();
        var documento = new DocumentoCliente
        {
            ClienteId = _clienteId,
            TipoDocumento = TipoDocumentoCliente.DNI,
            NombreArchivo = "antiguo.pdf",
            RutaArchivo = ruta,
            FechaSubida = DateTime.UtcNow
        };
        context.DocumentosCliente.Add(documento);
        await context.SaveChangesAsync();
        return documento.Id;
    }

    private string Fisica(string rutaRelativa) => Path.Combine(_raiz, rutaRelativa);

    // Windows impide borrar un archivo abierto sin compartir; Linux, borrar dentro de una carpeta sin escritura.
    private static IDisposable BloquearBorrado(params string[] rutas)
    {
        if (OperatingSystem.IsWindows())
            return new Liberar([.. rutas.Select(r => (IDisposable)new FileStream(r, FileMode.Open, FileAccess.Read, FileShare.None))]);

        var carpetas = rutas.Select(r => Path.GetDirectoryName(r)!).Distinct().ToList();
        var modos = carpetas.Select(c => (Carpeta: c, Modo: File.GetUnixFileMode(c))).ToList();
        foreach (var c in carpetas)
            File.SetUnixFileMode(c, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        return new Liberar([new AlLiberar(() =>
        {
            foreach (var (carpeta, modo) in modos)
                if (!OperatingSystem.IsWindows())
                    File.SetUnixFileMode(carpeta, modo);
        })]);
    }

    private string CrearArchivo(string nombre, byte[] contenido)
    {
        var ruta = Path.Combine(Fisica(Carpeta), nombre);
        Directory.CreateDirectory(Path.GetDirectoryName(ruta)!);
        File.WriteAllBytes(ruta, contenido);
        return ruta;
    }

    private string[] Archivos() => Directory.Exists(Fisica(Carpeta))
        ? Directory.GetFiles(Fisica(Carpeta))
        : [];

    private static byte[] Pdf(string marca) => System.Text.Encoding.ASCII.GetBytes($"%PDF-1.4 {marca}");

    private sealed class FactBorradoBloqueableAttribute : FactAttribute
    {
        public FactBorradoBloqueableAttribute()
        {
            if (!OperatingSystem.IsWindows() && Environment.IsPrivilegedProcess)
                Skip = "Como root los permisos no impiden borrar: no hay fallo que simular.";
        }
    }

    private sealed class Liberar(IDisposable[] recursos) : IDisposable
    {
        public void Dispose()
        {
            foreach (var recurso in recursos)
                recurso.Dispose();
        }
    }

    private sealed class AlLiberar(Action accion) : IDisposable
    {
        public void Dispose() => accion();
    }

    private sealed class FallaAlGuardar(bool despuesDeConfirmar) : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
            => despuesDeConfirmar
                ? base.SavingChangesAsync(eventData, result, cancellationToken)
                : throw new DbUpdateException("base no disponible");

        public override ValueTask<int> SavedChangesAsync(
            SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
            => throw new DbUpdateException("conexión cortada después de confirmar");
    }

    private sealed class ArchivoSintetico(string nombre, byte[] contenido, Func<Task>? antesDeCopiar) : IFormFile
    {
        public string ContentType => "application/pdf";
        public string ContentDisposition => $"form-data; name=\"file\"; filename=\"{nombre}\"";
        public IHeaderDictionary Headers => new HeaderDictionary();
        public long Length => contenido.Length;
        public string Name => "file";
        public string FileName => nombre;
        public void CopyTo(Stream target) => target.Write(contenido);
        public Stream OpenReadStream() => new MemoryStream(contenido);

        public async Task CopyToAsync(Stream target, CancellationToken cancellationToken = default)
        {
            if (antesDeCopiar != null)
                await antesDeCopiar();
            await target.WriteAsync(contenido, cancellationToken);
        }
    }

    private sealed class EntornoDePrueba(string raiz) : IWebHostEnvironment
    {
        public string WebRootPath { get; set; } = raiz;
        public string ContentRootPath { get; set; } = raiz;
        public string EnvironmentName { get; set; } = "Test";
        public string ApplicationName { get; set; } = "TestApp";
        public Microsoft.Extensions.FileProviders.IFileProvider WebRootFileProvider { get; set; } = null!;
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = null!;
    }
}
