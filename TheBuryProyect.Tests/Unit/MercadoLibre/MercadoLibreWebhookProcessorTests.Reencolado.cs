using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Services;

namespace TheBuryProject.Tests.Unit.MercadoLibre;

/// <summary>
/// Preguntas y mensajes que llegaron en modo simulación: se guardaron sin verificar con la nota de simulación. Con el modo real
/// activo vuelven a la cola, una vez cada uno, por cuenta propia activa y en lotes, y se verifican contra Mercado Libre como una
/// notificación nueva. Con el modo simulación no se tocan; tampoco los de cuentas ajenas o inactivas.
/// </summary>
public partial class MercadoLibreWebhookProcessorTests
{
    private const string IdMensaje = "5f6da1e35ac84f70a24af7360d24c7bc";

    /// <summary>Recibe una notificación en modo simulación (la configuración nace así) y la descarta como en producción.</summary>
    private async Task<int> DescartarEnSimulacionAsync(string topic, string resource, long meliUserId)
    {
        var id = await SembrarEventoAsync(topic, resource, meliUserId);
        await _processor.ProcesarPendientesAsync();
        var evento = await _context.MercadoLibreWebhookEvents.AsNoTracking().SingleAsync(e => e.Id == id);
        Assert.True(evento.Procesado);
        Assert.Equal(MercadoLibreVerificacionWebhook.NotaModoSimulacion, evento.ErrorProcesamiento);
        return id;
    }

    /// <summary>Evento ya descartado en simulación, sembrado directo (para lotes grandes).</summary>
    private async Task<int> SembrarDescartadoAsync(string topic, string resource, long? meliUserId, DateTime recibidoUtc)
    {
        var evento = new MercadoLibreWebhookEvent
        {
            Topic = topic, Resource = resource, MeliUserId = meliUserId, RawBody = "{}", RecibidoUtc = recibidoUtc,
            Procesado = true, ProcesadoUtc = recibidoUtc, ErrorProcesamiento = MercadoLibreVerificacionWebhook.NotaModoSimulacion
        };
        _context.MercadoLibreWebhookEvents.Add(evento);
        await _context.SaveChangesAsync();
        return evento.Id;
    }

    [Theory]
    [InlineData("questions", "/questions/4103")]
    [InlineData("messages", IdMensaje)]
    public async Task ConModoSimulacion_LosDescartadosNoVuelvenALaCola(string topic, string resource)
    {
        await SembrarCuentaAsync(777);
        var id = await DescartarEnSimulacionAsync(topic, resource, 777);

        Assert.Equal(0, await _processor.ReencolarDescartadosEnSimulacionAsync());

        var evento = await _context.MercadoLibreWebhookEvents.AsNoTracking().SingleAsync(e => e.Id == id);
        Assert.True(evento.Procesado);
        Assert.Equal(MercadoLibreVerificacionWebhook.NotaModoSimulacion, evento.ErrorProcesamiento);
        Assert.Equal(0, _api.GetQuestionCalls + _api.GetMessageCalls);
        Assert.False(await _context.MercadoLibreSyncLogs.AnyAsync());
    }

    [Fact]
    public async Task AlPasarAModoReal_LaPreguntaDescartadaSeVerificaYEntraALaBandeja()
    {
        var cuenta = await SembrarCuentaAsync(777);
        _api.Preguntas[4103] = PreguntaMl(4103);
        var id = await DescartarEnSimulacionAsync("questions", "/questions/4103", 777);
        await DesactivarSimulacionAsync();

        Assert.Equal(1, await _processor.ReencolarDescartadosEnSimulacionAsync());

        _context.ChangeTracker.Clear();
        var evento = await _context.MercadoLibreWebhookEvents.AsNoTracking().SingleAsync(e => e.Id == id);
        Assert.False(evento.Procesado);
        Assert.Null(evento.ProcesadoUtc);
        Assert.Equal(0, evento.IntentosProcesamiento);
        Assert.Equal(MercadoLibreWebhookProcessor.NotaReencolado, evento.ErrorProcesamiento);
        Assert.Equal(MercadoLibreWebhookProcessor.UsuarioReencolado, evento.UpdatedBy);
        var auditoria = await _context.MercadoLibreSyncLogs.SingleAsync();
        Assert.Equal(cuenta.Id, auditoria.AccountId);
        Assert.Equal(MercadoLibreWebhookProcessor.OperacionReencolado, auditoria.Operacion);
        Assert.True(auditoria.Exito);
        Assert.Contains(id.ToString(), auditoria.Detalle);

        Assert.Equal(1, await _processor.ProcesarPendientesAsync());

        Assert.Equal(1, _api.GetQuestionCalls); // verificada con el token de la cuenta
        Assert.Equal("¿Tiene stock?", (await _context.MercadoLibreQuestions.SingleAsync()).TextoPregunta);
        evento = await _context.MercadoLibreWebhookEvents.AsNoTracking().SingleAsync(e => e.Id == id);
        Assert.True(evento.Procesado);
        Assert.Null(evento.ErrorProcesamiento);
    }

    [Fact]
    public async Task AlPasarAModoReal_ElMensajeDescartadoSeVerificaYSeIncorpora()
    {
        await SembrarCuentaAsync(777);
        _api.MensajesPorId[IdMensaje] = MensajeMl(IdMensaje);
        await DescartarEnSimulacionAsync("messages", IdMensaje, 777);
        await DesactivarSimulacionAsync();

        await _processor.ReencolarDescartadosEnSimulacionAsync();
        await _processor.ProcesarPendientesAsync();

        Assert.Equal(1, _api.GetMessageCalls);
        Assert.Equal("¿Cuándo llega?", (await _context.MercadoLibreMessages.SingleAsync()).Texto);
    }

    [Fact]
    public async Task LaVerificacionNoCambia_UnaPreguntaDeOtroVendedorNoEntraALaBandeja()
    {
        await SembrarCuentaAsync(777);
        _api.Preguntas[4104] = PreguntaMl(4104, sellerId: 999);
        var id = await DescartarEnSimulacionAsync("questions", "/questions/4104", 777);
        await DesactivarSimulacionAsync();

        await _processor.ReencolarDescartadosEnSimulacionAsync();
        await _processor.ProcesarPendientesAsync();

        Assert.False(await _context.MercadoLibreQuestions.AnyAsync());
        var evento = await _context.MercadoLibreWebhookEvents.AsNoTracking().SingleAsync(e => e.Id == id);
        Assert.Contains("no es de la cuenta notificada", evento.ErrorProcesamiento);
        Assert.Equal(0, await _processor.ReencolarDescartadosEnSimulacionAsync()); // el rechazo no es la nota de simulación: no vuelve
    }

    [Fact]
    public async Task CadaDescartadoVuelveUnaSolaVez()
    {
        await SembrarCuentaAsync(777);
        _api.Preguntas[4105] = PreguntaMl(4105);
        await DescartarEnSimulacionAsync("questions", "/questions/4105", 777);
        await DesactivarSimulacionAsync();

        Assert.Equal(1, await _processor.ReencolarDescartadosEnSimulacionAsync());
        Assert.Equal(0, await _processor.ReencolarDescartadosEnSimulacionAsync()); // ya está en la cola
        await _processor.ProcesarPendientesAsync();
        Assert.Equal(0, await _processor.ReencolarDescartadosEnSimulacionAsync()); // ya se verificó

        Assert.Equal(1, _api.GetQuestionCalls);
        Assert.Equal(1, await _context.MercadoLibreSyncLogs.CountAsync());
    }

    [Fact]
    public async Task SoloVuelvenLosDeUnaCuentaPropiaActiva()
    {
        await SembrarCuentaAsync(777);
        var inactiva = await SembrarCuentaAsync(555);
        inactiva.Activa = false;
        await _context.SaveChangesAsync();
        await DesactivarSimulacionAsync();
        var propia = await SembrarDescartadoAsync("questions", "/questions/1", 777, DateTime.UtcNow.AddDays(-3));
        var deInactiva = await SembrarDescartadoAsync("questions", "/questions/2", 555, DateTime.UtcNow.AddDays(-3));
        var ajena = await SembrarDescartadoAsync("questions", "/questions/3", 999, DateTime.UtcNow.AddDays(-3));
        var sinUsuario = await SembrarDescartadoAsync("messages", IdMensaje, null, DateTime.UtcNow.AddDays(-3));

        Assert.Equal(1, await _processor.ReencolarDescartadosEnSimulacionAsync());

        var pendientes = await _context.MercadoLibreWebhookEvents.AsNoTracking().Where(e => !e.Procesado).Select(e => e.Id).ToListAsync();
        Assert.Equal([propia], pendientes);
        Assert.DoesNotContain(deInactiva, pendientes);
        Assert.DoesNotContain(ajena, pendientes);
        Assert.DoesNotContain(sinUsuario, pendientes);
    }

    [Fact]
    public async Task VuelvenEnLotesPorCuenta_LosMasViejosPrimero()
    {
        var cuenta = await SembrarCuentaAsync(777);
        await SembrarCuentaAsync(778);
        await DesactivarSimulacionAsync();
        var total = MercadoLibreWebhookProcessor.LoteReencoladoPorCuenta + 10;
        var ids = new List<int>();
        for (var i = 0; i < total; i++)
            ids.Add(await SembrarDescartadoAsync("questions", $"/questions/{5000 + i}", 777, DateTime.UtcNow.AddDays(-30).AddMinutes(i)));
        await SembrarDescartadoAsync("questions", "/questions/6000", 778, DateTime.UtcNow.AddDays(-1));

        // Un lote por cuenta: la otra cuenta no espera a que se vacíe la primera.
        Assert.Equal(MercadoLibreWebhookProcessor.LoteReencoladoPorCuenta + 1, await _processor.ReencolarDescartadosEnSimulacionAsync());
        var primerLote = await _context.MercadoLibreWebhookEvents.AsNoTracking()
            .Where(e => !e.Procesado && e.MeliUserId == 777).Select(e => e.Id).ToListAsync();
        Assert.Equal(ids.Take(MercadoLibreWebhookProcessor.LoteReencoladoPorCuenta).OrderBy(x => x), primerLote.OrderBy(x => x));

        Assert.Equal(10, await _processor.ReencolarDescartadosEnSimulacionAsync());
        Assert.Equal(0, await _processor.ReencolarDescartadosEnSimulacionAsync());
        Assert.Equal(2, await _context.MercadoLibreSyncLogs.CountAsync(l => l.AccountId == cuenta.Id));
    }

    [Fact]
    public async Task ConError_TemporalDeLaApi_ElReencoladoReintentaConLaEsperaDeSiempre()
    {
        await SembrarCuentaAsync(777);
        _api.Preguntas[4106] = PreguntaMl(4106);
        var id = await DescartarEnSimulacionAsync("questions", "/questions/4106", 777);
        await DesactivarSimulacionAsync();
        _api.ErroresLectura.Enqueue(new TheBuryProject.Services.Exceptions.MercadoLibreApiException(
            "caída", System.Net.HttpStatusCode.ServiceUnavailable));

        await _processor.ReencolarDescartadosEnSimulacionAsync();
        await _processor.ProcesarPendientesAsync();

        var evento = await _context.MercadoLibreWebhookEvents.AsNoTracking().SingleAsync(e => e.Id == id);
        Assert.False(evento.Procesado);
        Assert.Equal(1, evento.IntentosProcesamiento);
        Assert.Equal(0, await _processor.ReencolarDescartadosEnSimulacionAsync()); // sigue en la cola: no se reencola dos veces

        await EnvejecerReintentosAsync();
        await _processor.ProcesarPendientesAsync();

        Assert.Equal("¿Tiene stock?", (await _context.MercadoLibreQuestions.SingleAsync()).TextoPregunta);
    }

    [Fact]
    public async Task DosProcesosALaVez_CadaDescartadoVuelveUnaSolaVez()
    {
        await SembrarCuentaAsync(777);
        await DesactivarSimulacionAsync();
        for (var i = 0; i < 3; i++)
            await SembrarDescartadoAsync("questions", $"/questions/{7000 + i}", 777, DateTime.UtcNow.AddDays(-2).AddMinutes(i));

        // El segundo proceso ya eligió los mismos eventos; justo antes de su actualización, el primero los reencola.
        var primero = CrearProcesador(_factory.CreateDbContext());
        var antesDeActualizar = new AntesDeActualizarEventos(() => primero.ReencolarDescartadosEnSimulacionAsync());
        await using var contextoSegundo = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection).AddInterceptors(antesDeActualizar).Options);
        var segundo = CrearProcesador(contextoSegundo);

        var delSegundo = await segundo.ReencolarDescartadosEnSimulacionAsync();

        Assert.True(antesDeActualizar.Ejecutado);
        Assert.Equal(0, delSegundo);
        Assert.Equal(3, await _context.MercadoLibreWebhookEvents.CountAsync(e => !e.Procesado));
        var auditoria = await _context.MercadoLibreSyncLogs.SingleAsync();
        Assert.Contains("3 notificaciones", auditoria.Detalle);
    }

    /// <summary>Ejecuta una acción una sola vez, justo antes de la primera actualización de MercadoLibreWebhookEvents.</summary>
    private sealed class AntesDeActualizarEventos(Func<Task<int>> accion) : DbCommandInterceptor
    {
        public bool Ejecutado { get; private set; }

        public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (!Ejecutado && command.CommandText.TrimStart().StartsWith("UPDATE", StringComparison.OrdinalIgnoreCase)
                && command.CommandText.Contains("MercadoLibreWebhookEvents", StringComparison.Ordinal))
            {
                Ejecutado = true;
                await accion();
            }

            return result;
        }
    }
}
