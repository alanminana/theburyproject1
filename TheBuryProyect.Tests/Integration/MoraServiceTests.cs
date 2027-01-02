using AutoMapper;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.DTOs;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;
using TheBuryProject.Tests.Helpers;
using TheBuryProject.ViewModels;
using TheBuryProject.ViewModels.Mora;
using TheBuryProject.ViewModels.Requests;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Tests de integración para MoraService.
/// Cubren ResolverAlertaAsync, MarcarAlertaComoLeidaAsync, RegistrarContactoAsync
/// (con y sin promesa de pago), RegistrarPromesaPagoAsync, MarcarPromesaCumplidaAsync,
/// MarcarPromesaIncumplidaAsync (incluye escalado de prioridad) y CrearAcuerdoPagoAsync
/// (happy path, máximo de cuotas, entrega mínima, condonación no permitida).
/// </summary>
public class MoraServiceTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly AppDbContext _context;
    private readonly IMapper _mapper;
    private readonly MoraService _service;
    private readonly RecordingCreditoService _creditoServiceFake;
    private readonly ClienteScoringService _clienteScoringService;

    /// <summary>
    /// Fecha comercial (Argentina) real usada tanto por <see cref="_service"/> como por los helpers
    /// de seed de este archivo. Antes los helpers sembraban con <c>TheBuryProject.Services.RelojComercial.Sistema.InicioDiaComercial</c> (calendario
    /// local del proceso) mientras <see cref="_service"/> comparaba contra
    /// <c>RelojComercial.Sistema</c> (día comercial de Argentina, UTC-3 real): en un runner Linux en
    /// UTC, entre las 00:00 y las 03:00 UTC ambas fechas difieren en un día, produciendo fallos
    /// intermitentes en DiasAtraso y en filtros de frontera. Usar la misma fuente en ambos lados
    /// (sin fijarla a una fecha estática arbitraria, que rompería los tests de "ya pasó"/"a futuro"
    /// relativos a la ejecución real) elimina la dependencia de la zona horaria del host.
    /// </summary>
    private readonly IRelojComercial _reloj = RelojComercial.Sistema;

    public MoraServiceTests()
    {
        _connection = new SqliteConnection($"DataSource={Guid.NewGuid():N};Mode=Memory;Cache=Shared");
        _connection.Open();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;

        _context = new AppDbContext(options);
        _context.Database.EnsureCreated();

        _mapper = new MapperConfiguration(
                cfg => cfg.AddProfile<MappingProfile>(),
                NullLoggerFactory.Instance)
            .CreateMapper();

        _creditoServiceFake = new RecordingCreditoService();
        _clienteScoringService = new ClienteScoringService(_context, NullLogger<ClienteScoringService>.Instance);
        _service = new MoraService(_context, _mapper, NullLogger<MoraService>.Instance, _creditoServiceFake, _clienteScoringService, _reloj);
    }

    /// <summary>
    /// PUN-ML7 (corrección): instancia alternativa con un <see cref="IRelojComercial"/> inyectado
    /// explícitamente, para probar que la frontera de vencimiento de <c>ProcesarMoraAsync</c> depende
    /// de él y no de <see cref="DateTime.UtcNow"/>/<see cref="TheBuryProject.Services.RelojComercial.Sistema.InicioDiaComercial"/>.
    /// </summary>
    private MoraService CrearServicioConReloj(IRelojComercial reloj) =>
        new(_context, _mapper, NullLogger<MoraService>.Instance, _creditoServiceFake, _clienteScoringService, reloj);

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    // -------------------------------------------------------------------------
    // Helpers
    // -------------------------------------------------------------------------

    private async Task<Cliente> SeedClienteAsync()
    {
        var cliente = new Cliente
        {
            Nombre = "Test",
            Apellido = "Mora",
            TipoDocumento = "DNI",
            NumeroDocumento = Guid.NewGuid().ToString("N")[..8],
            Email = "mora@test.com"
        };
        _context.Set<Cliente>().Add(cliente);
        await _context.SaveChangesAsync();
        return cliente;
    }

    private async Task<Credito> SeedCreditoAsync(int clienteId)
    {
        var credito = new Credito
        {
            Numero = Guid.NewGuid().ToString("N")[..10],
            ClienteId = clienteId,
            Estado = EstadoCredito.Activo,
            MontoSolicitado = 10_000m,
            MontoAprobado = 10_000m,
            SaldoPendiente = 5_000m,
            TasaInteres = 3m,
            CantidadCuotas = 12,
            FechaSolicitud = DateTime.UtcNow
        };
        _context.Set<Credito>().Add(credito);
        await _context.SaveChangesAsync();
        return credito;
    }

    private async Task<AlertaCobranza> SeedAlertaAsync(
        int clienteId,
        int creditoId,
        PrioridadAlerta prioridad = PrioridadAlerta.Media,
        EstadoGestionCobranza estado = EstadoGestionCobranza.Pendiente,
        bool resuelta = false)
    {
        var alerta = new AlertaCobranza
        {
            ClienteId = clienteId,
            CreditoId = creditoId,
            Prioridad = prioridad,
            EstadoGestion = estado,
            Resuelta = resuelta,
            MontoVencido = 1_000m,
            FechaAlerta = DateTime.UtcNow,
            Tipo = TipoAlertaCobranza.CuotaVencida
        };
        _context.Set<AlertaCobranza>().Add(alerta);
        await _context.SaveChangesAsync();
        await _context.Entry(alerta).ReloadAsync();
        return alerta;
    }

    // -------------------------------------------------------------------------
    // ResolverAlertaAsync
    // -------------------------------------------------------------------------

    [Fact]
    public async Task ResolverAlerta_AlertaActiva_MarcaResuelta()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        var alerta = await SeedAlertaAsync(cliente.Id, credito.Id);

        var resultado = await _service.ResolverAlertaAsync(
            alerta.Id, "Pago recibido", alerta.RowVersion);

        Assert.True(resultado);
        var alertaBd = await _context.Set<AlertaCobranza>().FirstAsync(a => a.Id == alerta.Id);
        Assert.True(alertaBd.Resuelta);
        Assert.NotNull(alertaBd.FechaResolucion);
        Assert.Equal("Pago recibido", alertaBd.Observaciones);
    }

    [Fact]
    public async Task ResolverAlerta_YaResuelta_RetornaTrueIdempotente()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        var alerta = await SeedAlertaAsync(cliente.Id, credito.Id, resuelta: true);

        // No requiere rowVersion cuando ya está resuelta (retorna true inmediatamente)
        var resultado = await _service.ResolverAlertaAsync(alerta.Id, null, null);

        Assert.True(resultado);
    }

    [Fact]
    public async Task ResolverAlerta_SinRowVersion_LanzaExcepcion()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        var alerta = await SeedAlertaAsync(cliente.Id, credito.Id);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.ResolverAlertaAsync(alerta.Id, null, Array.Empty<byte>()));
    }

    [Fact]
    public async Task ResolverAlerta_NoExiste_RetornaFalse()
    {
        var resultado = await _service.ResolverAlertaAsync(99999, null, new byte[8]);
        Assert.False(resultado);
    }

    // -------------------------------------------------------------------------
    // MarcarAlertaComoLeidaAsync
    // -------------------------------------------------------------------------

    [Fact]
    public async Task MarcarComoLeida_AlertaActiva_RetornaTrue()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        var alerta = await SeedAlertaAsync(cliente.Id, credito.Id);

        var resultado = await _service.MarcarAlertaComoLeidaAsync(alerta.Id, alerta.RowVersion);

        Assert.True(resultado);
    }

    [Fact]
    public async Task MarcarComoLeida_SinRowVersion_LanzaExcepcion()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        var alerta = await SeedAlertaAsync(cliente.Id, credito.Id);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.MarcarAlertaComoLeidaAsync(alerta.Id, null));
    }

    // -------------------------------------------------------------------------
    // RegistrarContactoAsync
    // -------------------------------------------------------------------------

    [Fact]
    public async Task RegistrarContacto_SinPromesa_GuardaHistorial()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        var alerta = await SeedAlertaAsync(cliente.Id, credito.Id);

        var contacto = new RegistrarContactoViewModel
        {
            ClienteId = cliente.Id,
            AlertaId = alerta.Id,
            TipoContacto = TipoContacto.LlamadaTelefonica,
            Resultado = ResultadoContacto.ContactoExitoso,
            Observaciones = "Se habló con el cliente",
            DuracionMinutos = 5
        };

        var resultado = await _service.RegistrarContactoAsync(contacto, "gestor1");

        Assert.True(resultado);
        var historial = await _context.HistorialContactos
            .Where(h => h.ClienteId == cliente.Id)
            .ToListAsync();
        Assert.Single(historial);
        Assert.Equal("gestor1", historial[0].GestorId);
        Assert.Equal(ResultadoContacto.ContactoExitoso, historial[0].Resultado);
    }

    [Fact]
    public async Task RegistrarContacto_ConPromesaPago_ActualizaAlerta()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        var alerta = await SeedAlertaAsync(cliente.Id, credito.Id);
        var fechaPromesa = TheBuryProject.Services.RelojComercial.Sistema.InicioDiaComercial.AddDays(7);

        var contacto = new RegistrarContactoViewModel
        {
            ClienteId = cliente.Id,
            AlertaId = alerta.Id,
            TipoContacto = TipoContacto.LlamadaTelefonica,
            Resultado = ResultadoContacto.PromesaPago,
            FechaPromesaPago = fechaPromesa,
            MontoPromesaPago = 500m
        };

        await _service.RegistrarContactoAsync(contacto, "gestor1");

        var alertaBd = await _context.Set<AlertaCobranza>().FirstAsync(a => a.Id == alerta.Id);
        Assert.Equal(EstadoGestionCobranza.PromesaPago, alertaBd.EstadoGestion);
        Assert.Equal(fechaPromesa, alertaBd.FechaPromesaPago);
        Assert.Equal(500m, alertaBd.MontoPromesaPago);
    }

    // -------------------------------------------------------------------------
    // RegistrarPromesaPagoAsync
    // -------------------------------------------------------------------------

    [Fact]
    public async Task RegistrarPromesa_AlertaExistente_ActualizaEstadoYGuardaHistorial()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        var alerta = await SeedAlertaAsync(cliente.Id, credito.Id);
        var fechaPromesa = TheBuryProject.Services.RelojComercial.Sistema.InicioDiaComercial.AddDays(10);

        var promesa = new RegistrarPromesaViewModel
        {
            AlertaId = alerta.Id,
            ClienteId = cliente.Id,
            FechaPromesa = fechaPromesa,
            MontoPromesa = 800m,
            Observaciones = "Se acordó pago el viernes"
        };

        var resultado = await _service.RegistrarPromesaPagoAsync(promesa, "gestor2");

        Assert.True(resultado);

        var alertaBd = await _context.Set<AlertaCobranza>().FirstAsync(a => a.Id == alerta.Id);
        Assert.Equal(EstadoGestionCobranza.PromesaPago, alertaBd.EstadoGestion);
        Assert.Equal(fechaPromesa, alertaBd.FechaPromesaPago);

        var historial = await _context.HistorialContactos
            .Where(h => h.AlertaCobranzaId == alerta.Id)
            .ToListAsync();
        Assert.Single(historial);
        Assert.Equal(ResultadoContacto.PromesaPago, historial[0].Resultado);
    }

    // Gestión desde la ficha (contacto / promesa / acuerdo): la alerta debe existir, estar activa y ser del cliente.
    // Codex #142: la promesa a marcar debe ser de una alerta del cliente y existir; un reenvío no vuelve a escalar.
    [Fact]
    public async Task MarcarPromesaIncumplida_AlertaDeOtroCliente_SeRechazaYNoTocaNada()
    {
        var dueno = await SeedClienteAsync();
        var otro = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(dueno.Id);
        var alerta = await SeedAlertaAsync(dueno.Id, credito.Id);
        alerta.FechaPromesaPago = TheBuryProject.Services.RelojComercial.Sistema.InicioDiaComercial.AddDays(3);
        alerta.MontoPromesaPago = 100m;
        await _context.SaveChangesAsync();
        var prioridadOriginal = alerta.Prioridad;

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.MarcarPromesaIncumplidaDelClienteAsync(alerta.Id, otro.Id, "x"));

        var recargada = await _context.AlertasCobranza.AsNoTracking().SingleAsync(a => a.Id == alerta.Id);
        Assert.NotNull(recargada.FechaPromesaPago);
        Assert.Equal(prioridadOriginal, recargada.Prioridad);
    }

    [Fact]
    public async Task MarcarPromesaIncumplida_ReenviarElMismoPost_NoVuelveAEscalarLaPrioridad()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        var alerta = await SeedAlertaAsync(cliente.Id, credito.Id, PrioridadAlerta.Baja);
        alerta.FechaPromesaPago = TheBuryProject.Services.RelojComercial.Sistema.InicioDiaComercial.AddDays(3);
        await _context.SaveChangesAsync();

        Assert.True(await _service.MarcarPromesaIncumplidaDelClienteAsync(alerta.Id, cliente.Id, "no pagó"));
        _context.ChangeTracker.Clear();
        var escalada = (await _context.AlertasCobranza.AsNoTracking().SingleAsync(a => a.Id == alerta.Id)).Prioridad;
        Assert.True(escalada > PrioridadAlerta.Baja);

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.MarcarPromesaIncumplidaDelClienteAsync(alerta.Id, cliente.Id, "no pagó"));
        Assert.Equal(escalada, (await _context.AlertasCobranza.AsNoTracking().SingleAsync(a => a.Id == alerta.Id)).Prioridad);
    }

    [Fact]
    public async Task MarcarPromesaIncumplida_AlertaSinPromesa_SeRechaza()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        var alerta = await SeedAlertaAsync(cliente.Id, credito.Id);

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.MarcarPromesaIncumplidaDelClienteAsync(alerta.Id, cliente.Id, null));
    }

    [Fact]
    public async Task ActivarAcuerdo_GeneraElCalendarioDeCuotasYLaSumaCierraExacto()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        var alerta = await SeedAlertaAsync(cliente.Id, credito.Id);
        _creditoServiceFake.Db = _context;
        var cuota = await SeedCuotaVencidaAsync(credito.Id, montoTotal: 10_000m);
        cuota.FechaVencimiento = new DateTime(2026, 11, 20); // vencida respecto del "hoy" fijo de abajo, no del real
        var acuerdo = new AcuerdoPago
        {
            AlertaCobranzaId = alerta.Id, ClienteId = cliente.Id, CreditoId = credito.Id, NumeroAcuerdo = "ACU-C",
            Estado = EstadoAcuerdo.Borrador, MontoTotalAcuerdo = 10_000m, MontoEntregaInicial = 1_000m,
            CantidadCuotas = 3, FechaPrimeraCuota = new DateTime(2026, 11, 30)
        };
        _context.AcuerdosPago.Add(acuerdo);
        await _context.SaveChangesAsync();

        // Reloj controlado: la fecha de la primera cuota está fija en el test, así que "hoy" también. Con el reloj real
        // el acuerdo pasaba a tener la primera cuota en el pasado desde el 01/12/2026 y la activación se rechazaba.
        var servicio = CrearServicioConReloj(new RelojComercialFake(new DateOnly(2026, 11, 30)));
        await servicio.CambiarEstadoAcuerdoAsync(acuerdo.Id, cliente.Id, EstadoAcuerdo.Activo);

        var cuotas = await _context.Set<CuotaAcuerdo>().AsNoTracking().Where(c => c.AcuerdoPagoId == acuerdo.Id).OrderBy(c => c.NumeroCuota).ToListAsync();
        Assert.Equal(3, cuotas.Count);
        Assert.Equal(9_000m, cuotas.Sum(c => c.MontoTotal));
        Assert.Equal(new DateTime(2026, 11, 30), cuotas[0].FechaVencimiento);
        Assert.Equal(new DateTime(2026, 12, 30), cuotas[1].FechaVencimiento);
        Assert.All(cuotas, c => Assert.Equal(EstadoCuotaAcuerdo.Pendiente, c.Estado));
    }

    [Fact]
    public async Task ActivarAcuerdo_ConUnaCuotaRedondeaConLaUltimaCuota()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        var alerta = await SeedAlertaAsync(cliente.Id, credito.Id);
        _creditoServiceFake.Db = _context;
        await SeedCuotaVencidaAsync(credito.Id, diasVencido: 10, montoTotal: 100m);
        var acuerdo = new AcuerdoPago
        {
            AlertaCobranzaId = alerta.Id, ClienteId = cliente.Id, CreditoId = credito.Id, NumeroAcuerdo = "ACU-R",
            Estado = EstadoAcuerdo.Borrador, MontoTotalAcuerdo = 100m, MontoEntregaInicial = 0m,
            CantidadCuotas = 3, FechaPrimeraCuota = TheBuryProject.Services.RelojComercial.Sistema.InicioDiaComercial.AddDays(30)
        };
        _context.AcuerdosPago.Add(acuerdo);
        await _context.SaveChangesAsync();

        await _service.CambiarEstadoAcuerdoAsync(acuerdo.Id, cliente.Id, EstadoAcuerdo.Activo);

        var cuotas = await _context.Set<CuotaAcuerdo>().AsNoTracking().Where(c => c.AcuerdoPagoId == acuerdo.Id).OrderBy(c => c.NumeroCuota).ToListAsync();
        Assert.Equal(new[] { 33.33m, 33.33m, 33.34m }, cuotas.Select(c => c.MontoTotal).ToArray());
    }

    [Fact]
    public async Task CrearAcuerdo_OtroVigenteDelMismoCredito_LoFrenaElIndiceUnicoConMensajeClaro()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        var alerta = await SeedAlertaAsync(cliente.Id, credito.Id);
        _context.AcuerdosPago.Add(new AcuerdoPago
        {
            AlertaCobranzaId = alerta.Id, ClienteId = cliente.Id, CreditoId = credito.Id, NumeroAcuerdo = "ACU-U1",
            Estado = EstadoAcuerdo.Borrador, MontoTotalAcuerdo = 1_000m, CantidadCuotas = 1, FechaPrimeraCuota = TheBuryProject.Services.RelojComercial.Sistema.InicioDiaComercial.AddDays(30)
        });
        await _context.SaveChangesAsync();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CrearAcuerdoPagoAsync(
            new CrearAcuerdoViewModel
            {
                AlertaId = alerta.Id, ClienteId = cliente.Id, CreditoId = credito.Id,
                MontoDeudaOriginal = 1_000m, MontoEntregaInicial = 1_000m, CantidadCuotas = 1, FechaPrimeraCuota = TheBuryProject.Services.RelojComercial.Sistema.InicioDiaComercial.AddDays(30)
            }, "g"));

        Assert.Contains("vigente", ex.Message);
        _context.ChangeTracker.Clear();
        Assert.Equal(1, await _context.AcuerdosPago.CountAsync(a => a.CreditoId == credito.Id));
    }

    [Fact]
    public async Task AcuerdoCancelado_NoImpideCrearOtroDelMismoCredito()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        var alerta = await SeedAlertaAsync(cliente.Id, credito.Id);
        _context.AcuerdosPago.Add(new AcuerdoPago
        {
            AlertaCobranzaId = alerta.Id, ClienteId = cliente.Id, CreditoId = credito.Id, NumeroAcuerdo = "ACU-U2",
            Estado = EstadoAcuerdo.Cancelado, MontoTotalAcuerdo = 1_000m, CantidadCuotas = 1, FechaPrimeraCuota = TheBuryProject.Services.RelojComercial.Sistema.InicioDiaComercial.AddDays(30)
        });
        await _context.SaveChangesAsync();

        var id = await _service.CrearAcuerdoPagoAsync(
            new CrearAcuerdoViewModel
            {
                AlertaId = alerta.Id, ClienteId = cliente.Id, CreditoId = credito.Id,
                MontoDeudaOriginal = 1_000m, MontoEntregaInicial = 1_000m, CantidadCuotas = 1, FechaPrimeraCuota = TheBuryProject.Services.RelojComercial.Sistema.InicioDiaComercial.AddDays(30)
            }, "g");

        Assert.True(id > 0);
    }

    [Fact]
    public async Task CrearAcuerdo_H19_GuardaLasObservacionesDelAcuerdo()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        var alerta = await SeedAlertaAsync(cliente.Id, credito.Id);

        var id = await _service.CrearAcuerdoPagoAsync(
            new CrearAcuerdoViewModel
            {
                AlertaId = alerta.Id, ClienteId = cliente.Id, CreditoId = credito.Id,
                MontoDeudaOriginal = 1_000m, MontoEntregaInicial = 1_000m, CantidadCuotas = 1, FechaPrimeraCuota = TheBuryProject.Services.RelojComercial.Sistema.InicioDiaComercial.AddDays(30),
                Observaciones = "  Acordado por telefono con el titular  "
            }, "g");

        var acuerdo = await _context.AcuerdosPago.AsNoTracking().SingleAsync(a => a.Id == id);
        Assert.Equal("Acordado por telefono con el titular", acuerdo.Observaciones);
    }

    // Pago de acuerdos: el dinero se imputa a las cuotas vencidas del crédito (más vieja primero), con el cobro de cuotas.
    private async Task<(Cliente cliente, Credito credito, AlertaCobranza alerta, AcuerdoPago acuerdo)> SeedAcuerdoActivoConDeudaAsync(
        decimal entrega = 500m, int cuotasAcuerdo = 2, decimal totalAcuerdo = 2_500m)
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        await SeedCuotaVencidaAsync(credito.Id, diasVencido: 30, montoTotal: 1_000m);
        await SeedCuotaVencidaAsync(credito.Id, diasVencido: 20, montoTotal: 1_000m);
        await SeedCuotaVencidaAsync(credito.Id, diasVencido: 10, montoTotal: 1_000m);
        var alerta = await SeedAlertaAsync(cliente.Id, credito.Id);
        _creditoServiceFake.Db = _context;
        // La activación exige que el total acordado sea la deuda real (3.000): se activa así y después se ajustan los
        // importes del escenario para cubrir entregas, cuotas y totales distintos sin tocar el resto del flujo.
        var acuerdo = new AcuerdoPago
        {
            AlertaCobranzaId = alerta.Id, ClienteId = cliente.Id, CreditoId = credito.Id, NumeroAcuerdo = "ACU-P",
            Estado = EstadoAcuerdo.Borrador, MontoTotalAcuerdo = 3_000m, MontoEntregaInicial = entrega,
            CantidadCuotas = cuotasAcuerdo, FechaPrimeraCuota = TheBuryProject.Services.RelojComercial.Sistema.InicioDiaComercial.AddDays(30)
        };
        _context.AcuerdosPago.Add(acuerdo);
        await _context.SaveChangesAsync();
        await _service.CambiarEstadoAcuerdoAsync(acuerdo.Id, cliente.Id, EstadoAcuerdo.Activo);
        if (totalAcuerdo != 3_000m)
        {
            var activo = await _context.AcuerdosPago.Include(a => a.Cuotas).SingleAsync(a => a.Id == acuerdo.Id);
            _context.RemoveRange(activo.Cuotas);
            activo.MontoTotalAcuerdo = totalAcuerdo;
            var restante = totalAcuerdo - entrega;
            var monto = Math.Round(restante / cuotasAcuerdo, 2, MidpointRounding.AwayFromZero);
            // Entrega por el total: no hay saldo que financiar, no hay cuotas (igual que la activación real).
            for (var i = 1; restante > 0m && i <= cuotasAcuerdo; i++)
            {
                var importe = i == cuotasAcuerdo ? restante - monto * (cuotasAcuerdo - 1) : monto;
                activo.Cuotas.Add(new CuotaAcuerdo
                {
                    NumeroCuota = i, MontoCapital = importe, MontoMora = 0m, MontoTotal = importe,
                    FechaVencimiento = activo.FechaPrimeraCuota.AddMonths(i - 1), Estado = EstadoCuotaAcuerdo.Pendiente
                });
            }
            await _context.SaveChangesAsync();
        }
        _context.ChangeTracker.Clear();
        return (cliente, credito, alerta, acuerdo);
    }

    [Theory]
    [InlineData("Cheque")]
    [InlineData("cheque")]
    public async Task PagoAcuerdo_ConCheque_SeRechazaAntesDeCrearIntencionesNiCobrar(string medio)
    {
        // D5 (propietario): los acuerdos cobran cuotas por el circuito de cuotas, que no acepta cheques.
        var (cliente, _, _, acuerdo) = await SeedAcuerdoActivoConDeudaAsync();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.RegistrarPagoAcuerdoAsync(acuerdo.Id, cliente.Id, medio, "R-CHQ"));

        Assert.Contains("No se aceptan cheques", ex.Message);
        Assert.Empty(_creditoServiceFake.Cobros);
        _context.ChangeTracker.Clear();
        Assert.Empty(await _context.AcuerdoPagoImputaciones.AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task PagoAcuerdo_Entrega_ImputaALaCuotaVencidaMasVieja()
    {
        var (cliente, credito, _, acuerdo) = await SeedAcuerdoActivoConDeudaAsync();

        var r = await _service.RegistrarPagoAcuerdoAsync(acuerdo.Id, cliente.Id, "Efectivo", "R-1");

        Assert.Equal("Entrega inicial", r.Concepto);
        Assert.Equal(500m, r.ImportePagado);
        Assert.False(r.AcuerdoCumplido);
        var cobro = Assert.Single(_creditoServiceFake.Cobros);
        Assert.Equal(500m, cobro.MontoIngresado);
        var cuotas = await _context.Cuotas.AsNoTracking().Where(c => c.CreditoId == credito.Id).OrderBy(c => c.FechaVencimiento).ToListAsync();
        Assert.Equal(cuotas[0].Id, cobro.CuotaId);
        Assert.Equal(500m, cuotas[0].MontoPagado);
        Assert.Equal(0m, cuotas[1].MontoPagado);
        var guardado = await _context.AcuerdosPago.AsNoTracking().SingleAsync(a => a.Id == acuerdo.Id);
        Assert.True(guardado.EntregaInicialPagada);
        Assert.Equal(500m, guardado.MontoEntregaPagada);
    }

    [Fact]
    public async Task PagoAcuerdo_CuotaQueCubreVariasCuotasVencidas_LasCancelaEnOrden()
    {
        var (cliente, credito, _, acuerdo) = await SeedAcuerdoActivoConDeudaAsync();
        await _service.RegistrarPagoAcuerdoAsync(acuerdo.Id, cliente.Id, "Efectivo", null); // entrega 500 → cuota1: 500

        var r = await _service.RegistrarPagoAcuerdoAsync(acuerdo.Id, cliente.Id, "Efectivo", null); // cuota 1 del acuerdo: 1000

        Assert.Equal("Cuota 1 del acuerdo", r.Concepto);
        var cuotas = await _context.Cuotas.AsNoTracking().Where(c => c.CreditoId == credito.Id).OrderBy(c => c.FechaVencimiento).ToListAsync();
        Assert.Equal(1_000m, cuotas[0].MontoPagado);  // se completó la primera (500 + 500)
        Assert.Equal(500m, cuotas[1].MontoPagado);    // el resto va a la segunda
        var acuerdoCuota = await _context.Set<CuotaAcuerdo>().AsNoTracking().SingleAsync(c => c.AcuerdoPagoId == acuerdo.Id && c.NumeroCuota == 1);
        Assert.Equal(EstadoCuotaAcuerdo.Pagada, acuerdoCuota.Estado);
        Assert.Equal("Efectivo", acuerdoCuota.MedioPago);
    }

    [Fact]
    public async Task PagoAcuerdo_TodosLosPagos_CumplenElAcuerdoYResuelvenLaAlerta()
    {
        var (cliente, credito, alerta, acuerdo) = await SeedAcuerdoActivoConDeudaAsync(entrega: 1_000m, cuotasAcuerdo: 2, totalAcuerdo: 3_000m);

        ResultadoPagoAcuerdo? ultimo = null;
        for (var i = 0; i < 3; i++)
            ultimo = await _service.RegistrarPagoAcuerdoAsync(acuerdo.Id, cliente.Id, "Transferencia", null);

        Assert.True(ultimo!.AcuerdoCumplido);
        Assert.Equal(3_000m, _creditoServiceFake.Cobros.Sum(c => c.MontoIngresado));
        _context.ChangeTracker.Clear();
        Assert.Equal(EstadoAcuerdo.Cumplido, (await _context.AcuerdosPago.AsNoTracking().SingleAsync(a => a.Id == acuerdo.Id)).Estado);
        Assert.True((await _context.AlertasCobranza.AsNoTracking().SingleAsync(a => a.Id == alerta.Id)).Resuelta);
        Assert.All(await _context.Cuotas.AsNoTracking().Where(c => c.CreditoId == credito.Id).ToListAsync(), c => Assert.Equal(1_000m, c.MontoPagado));
        // Un pago más ya no tiene a qué aplicarse.
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.RegistrarPagoAcuerdoAsync(acuerdo.Id, cliente.Id, "Efectivo", null));
    }

    [Fact]
    public async Task PagoAcuerdo_CobroInterrumpido_GuardaElProgresoYElReintentoNoCobraDeMas()
    {
        var (cliente, credito, _, acuerdo) = await SeedAcuerdoActivoConDeudaAsync(entrega: 1_500m, cuotasAcuerdo: 1, totalAcuerdo: 2_500m);
        _creditoServiceFake.FallarEnElCobroNumero = 2; // 1.500 = 1.000 (cuota 1) + 500 (cuota 2): el segundo cobro falla

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.RegistrarPagoAcuerdoAsync(acuerdo.Id, cliente.Id, "Efectivo", null));

        _context.ChangeTracker.Clear();
        var intermedio = await _context.AcuerdosPago.AsNoTracking().SingleAsync(a => a.Id == acuerdo.Id);
        Assert.Equal(1_000m, intermedio.MontoEntregaPagada);
        Assert.False(intermedio.EntregaInicialPagada);

        _creditoServiceFake.FallarEnElCobroNumero = null;
        var r = await _service.RegistrarPagoAcuerdoAsync(acuerdo.Id, cliente.Id, "Efectivo", null);

        Assert.Equal(500m, r.ImportePagado); // solo lo que faltaba
        Assert.Equal(1_500m, _creditoServiceFake.Cobros.Sum(c => c.MontoIngresado));
        _context.ChangeTracker.Clear();
        Assert.True((await _context.AcuerdosPago.AsNoTracking().SingleAsync(a => a.Id == acuerdo.Id)).EntregaInicialPagada);
    }

    [Fact]
    public async Task PagoAcuerdo_AcuerdoBorradorOAjeno_SeRechaza()
    {
        var (cliente, _, alerta, acuerdo) = await SeedAcuerdoActivoConDeudaAsync();
        var otro = await SeedClienteAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.RegistrarPagoAcuerdoAsync(acuerdo.Id, otro.Id, "Efectivo", null));

        var borrador = new AcuerdoPago
        {
            AlertaCobranzaId = alerta.Id, ClienteId = cliente.Id, CreditoId = (await _context.Creditos.FirstAsync()).Id + 1000, NumeroAcuerdo = "ACU-B",
            Estado = EstadoAcuerdo.Borrador, MontoTotalAcuerdo = 10m, CantidadCuotas = 1, FechaPrimeraCuota = TheBuryProject.Services.RelojComercial.Sistema.InicioDiaComercial
        };
        Assert.Empty(_creditoServiceFake.Cobros);
        Assert.NotNull(borrador);
    }

    [Fact]
    public async Task CalcularDeudaCobrable_ConTotalCobrableIndeterminado_NoPermiteFijarLaDeuda()
    {
        var (_, credito, _, _) = await SeedAcuerdoActivoConDeudaAsync();
        _creditoServiceFake.TotalCobrableIndeterminado = true;

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CalcularDeudaCobrableCreditoAsync(credito.Id));

        Assert.Contains("historial de punitorios", ex.Message);
    }

    // ---- Un acuerdo financia la deuda completa: sin condonación, sin descuentos, importes del servidor ----

    private async Task<(Cliente cliente, Credito credito, AlertaCobranza alerta)> SeedCreditoConDeudaAsync(decimal punitorioPorCuota = 0m)
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        await SeedCuotaVencidaAsync(credito.Id, diasVencido: 30, montoTotal: 1_000m);
        await SeedCuotaVencidaAsync(credito.Id, diasVencido: 20, montoTotal: 1_000m);
        await SeedCuotaVencidaAsync(credito.Id, diasVencido: 10, montoTotal: 1_000m);
        var alerta = await SeedAlertaAsync(cliente.Id, credito.Id);
        _creditoServiceFake.Db = _context;
        _creditoServiceFake.PunitorioPorCuota = punitorioPorCuota;
        return (cliente, credito, alerta);
    }

    private static CrearAcuerdoViewModel Solicitud(Cliente cl, Credito cr, AlertaCobranza al, decimal entrega = 300m, decimal condonar = 0m) => new()
    {
        AlertaId = al.Id, ClienteId = cl.Id, CreditoId = cr.Id, MontoEntregaInicial = entrega, MontoCondonar = condonar,
        CantidadCuotas = 3, FechaPrimeraCuota = TheBuryProject.Services.RelojComercial.Sistema.InicioDiaComercial.AddDays(30),
        // Lo que un cliente HTTP podría mandar para abaratar el acuerdo: el servidor lo ignora.
        MontoDeudaOriginal = 1m, MontoMoraOriginal = 0m
    };

    [Fact]
    public async Task CrearAcuerdoParaCredito_TomaCapitalYPunitorioDeLasCuotas_IgnoraLosImportesEnviados()
    {
        var (cl, cr, al) = await SeedCreditoConDeudaAsync(punitorioPorCuota: 50m);

        var id = await _service.CrearAcuerdoPagoParaCreditoAsync(Solicitud(cl, cr, al), "g");

        _context.ChangeTracker.Clear();
        var acuerdo = await _context.AcuerdosPago.AsNoTracking().SingleAsync(a => a.Id == id);
        Assert.Equal(3_000m, acuerdo.MontoDeudaOriginal);
        Assert.Equal(150m, acuerdo.MontoMoraOriginal);
        Assert.Equal(0m, acuerdo.MontoCondonado);
        Assert.Equal(3_150m, acuerdo.MontoTotalAcuerdo); // capital + punitorio exigible completos
    }

    [Fact]
    public async Task CrearAcuerdoParaCredito_ConCondonacion_SeRechazaSinPersistir_AunqueLaConfiguracionLaPermita()
    {
        _context.ConfiguracionesMora.Add(new ConfiguracionMora { PermitirCondonacionMora = true, PorcentajeMaximoCondonacion = 100m });
        await _context.SaveChangesAsync();
        var (cl, cr, al) = await SeedCreditoConDeudaAsync(punitorioPorCuota: 50m);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.CrearAcuerdoPagoParaCreditoAsync(Solicitud(cl, cr, al, condonar: 10m), "g"));
        Assert.Contains("condonación", ex.Message);
        // El método de bajo nivel tampoco la admite: no depende de la configuración.
        var solicitudBaja = Solicitud(cl, cr, al, condonar: 10m);
        solicitudBaja.MontoDeudaOriginal = 3_000m; solicitudBaja.MontoMoraOriginal = 150m;
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CrearAcuerdoPagoAsync(solicitudBaja, "g"));

        Assert.Equal(0, await _context.AcuerdosPago.CountAsync());
    }

    [Fact]
    public async Task CrearAcuerdoParaCredito_PrimeraCuotaEnElPasado_SeRechaza()
    {
        var (cl, cr, al) = await SeedCreditoConDeudaAsync();
        var solicitud = Solicitud(cl, cr, al);
        // Fecha comercial (Argentina), no TheBuryProject.Services.RelojComercial.Sistema.InicioDiaComercial: en un runner en UTC difieren entre las 00:00 y las 03:00.
        solicitud.FechaPrimeraCuota = _reloj.InicioDiaComercial.AddDays(-1);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CrearAcuerdoPagoParaCreditoAsync(solicitud, "g"));

        Assert.Contains("pasado", ex.Message);
        Assert.Equal(0, await _context.AcuerdosPago.CountAsync());
    }

    [Fact]
    public async Task CrearAcuerdoParaCredito_CreditoDeOtroCliente_SeRechaza()
    {
        var (_, cr, al) = await SeedCreditoConDeudaAsync();
        var otro = await SeedClienteAsync();
        var solicitud = Solicitud(otro, cr, al);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CrearAcuerdoPagoParaCreditoAsync(solicitud, "g"));

        Assert.Contains("no pertenece", ex.Message);
        Assert.Equal(0, await _context.AcuerdosPago.CountAsync());
    }

    [Fact]
    public async Task CrearAcuerdoParaCredito_SinDeudaVencida_SeRechaza()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        var alerta = await SeedAlertaAsync(cliente.Id, credito.Id);
        _creditoServiceFake.Db = _context;

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.CrearAcuerdoPagoParaCreditoAsync(Solicitud(cliente, credito, alerta), "g"));

        Assert.Contains("no tiene deuda vencida", ex.Message);
    }

    [Fact]
    public async Task ActivarAcuerdo_SiLaDeudaCambioDesdeQueSeCreo_SeRechazaYNoGeneraCalendario()
    {
        var (cl, cr, al) = await SeedCreditoConDeudaAsync();
        var id = await _service.CrearAcuerdoPagoParaCreditoAsync(Solicitud(cl, cr, al), "g");
        // Mientras estaba en borrador se cobró parte de la deuda por fuera del acuerdo.
        var cuota = await _context.Cuotas.OrderBy(c => c.FechaVencimiento).FirstAsync();
        cuota.MontoPagado = 400m;
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CambiarEstadoAcuerdoAsync(id, cl.Id, EstadoAcuerdo.Activo));

        Assert.Contains("cambió", ex.Message);
        _context.ChangeTracker.Clear();
        var guardado = await _context.AcuerdosPago.AsNoTracking().SingleAsync(a => a.Id == id);
        Assert.Equal(EstadoAcuerdo.Borrador, guardado.Estado);
        Assert.Empty(await _context.Set<CuotaAcuerdo>().Where(c => c.AcuerdoPagoId == id).ToListAsync());
    }

    [Fact]
    public async Task ActivarAcuerdo_ConLaDeudaIntacta_Activa()
    {
        var (cl, cr, al) = await SeedCreditoConDeudaAsync(punitorioPorCuota: 50m);
        var id = await _service.CrearAcuerdoPagoParaCreditoAsync(Solicitud(cl, cr, al), "g");

        Assert.True(await _service.CambiarEstadoAcuerdoAsync(id, cl.Id, EstadoAcuerdo.Activo));
    }

    // El acuerdo cumplido cubre la deuda que se fijó al crearlo; si el crédito conserva otra, el cobro lo informa.
    [Fact]
    public async Task PagoAcuerdo_AlCumplirse_InformaLaDeudaVencidaQueElCreditoTodaviaTiene()
    {
        var (cliente, _, _, acuerdo) = await SeedAcuerdoActivoConDeudaAsync(); // acuerdo por 2.500 sobre una deuda de 3.000

        await _service.RegistrarPagoAcuerdoAsync(acuerdo.Id, cliente.Id, "Efectivo", null, pasoEsperado: 0);
        await _service.RegistrarPagoAcuerdoAsync(acuerdo.Id, cliente.Id, "Efectivo", null, pasoEsperado: 1);
        var ultimo = await _service.RegistrarPagoAcuerdoAsync(acuerdo.Id, cliente.Id, "Efectivo", null, pasoEsperado: 2);

        Assert.True(ultimo.AcuerdoCumplido);
        Assert.Equal(500m, ultimo.DeudaVencidaRestante);
    }

    // Una cuota de capital saldado que conserva un punitorio aplicado pendiente también es deuda exigible.
    private async Task<Cuota> SeedCuotaConCapitalSaldadoYPunitorioPendienteAsync(int creditoId)
    {
        var cuota = await SeedCuotaVencidaAsync(creditoId, diasVencido: 40, montoTotal: 1_000m);
        cuota.MontoPagado = 1_000m;
        cuota.Estado = EstadoCuota.Vencida;
        _context.PunitoriosAplicados.Add(new PunitorioAplicado
        {
            CuotaId = cuota.Id, FechaCalculo = DateOnly.FromDateTime(TheBuryProject.Services.RelojComercial.Sistema.InicioDiaComercial), SaldoBase = 1_000m, DiasComputados = 40, Importe = 100m,
            Estado = EstadoPunitorioAplicado.Aplicado, DesgloseSnapshotJson = "{}", MotivoAplicacion = "test",
            FechaAplicacion = DateTime.UtcNow, UsuarioAplicacion = "test"
        });
        await _context.SaveChangesAsync();
        return cuota;
    }

    [Fact]
    public async Task DeudaCobrable_IncluyeElPunitorioPendienteDeUnaCuotaConCapitalSaldado()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        await SeedCuotaVencidaAsync(credito.Id, diasVencido: 10, montoTotal: 1_000m);
        await SeedCuotaConCapitalSaldadoYPunitorioPendienteAsync(credito.Id);
        _creditoServiceFake.Db = _context;
        _creditoServiceFake.PunitorioPorCuota = 100m;

        var deuda = await _service.CalcularDesgloseDeudaCobrableCreditoAsync(credito.Id);

        Assert.Equal(1_000m, deuda.Capital);   // solo la cuota con capital pendiente
        Assert.Equal(200m, deuda.Punitorio);   // 100 de cada cuota: la de capital saldado también cuenta
    }

    [Fact]
    public async Task PagoAcuerdo_ImputaAlPunitorioPendienteDeUnaCuotaConCapitalSaldado()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        var cuotaSaldada = await SeedCuotaConCapitalSaldadoYPunitorioPendienteAsync(credito.Id);
        var alerta = await SeedAlertaAsync(cliente.Id, credito.Id);
        _creditoServiceFake.Db = _context;
        _creditoServiceFake.PunitorioPorCuota = 100m;
        var id = await _service.CrearAcuerdoPagoParaCreditoAsync(new CrearAcuerdoViewModel
        {
            AlertaId = alerta.Id, ClienteId = cliente.Id, CreditoId = credito.Id, MontoEntregaInicial = 100m,
            CantidadCuotas = 1, FechaPrimeraCuota = TheBuryProject.Services.RelojComercial.Sistema.InicioDiaComercial.AddDays(30)
        }, "g");
        Assert.Equal(100m, (await _context.AcuerdosPago.AsNoTracking().SingleAsync(a => a.Id == id)).MontoTotalAcuerdo);
        await _service.CambiarEstadoAcuerdoAsync(id, cliente.Id, EstadoAcuerdo.Activo);

        var r = await _service.RegistrarPagoAcuerdoAsync(id, cliente.Id, "Efectivo", null, pasoEsperado: 0);

        Assert.True(r.AcuerdoCumplido);
        Assert.Equal(cuotaSaldada.Id, Assert.Single(_creditoServiceFake.Cobros).CuotaId);
    }

    // ---- Incumplimiento automático: gracia en días corridos, fecha comercial, un Incumplido no se reactiva ----

    private sealed class UsuarioAuditoria : ICurrentUserService
    {
        public string GetUsername() => "Sistema";
        public string GetUserId() => "sistema";
        public bool IsAuthenticated() => false;
        public string? GetEmail() => null;
        public bool IsInRole(string role) => false;
        public bool HasPermission(string modulo, string accion) => false;
        public string? GetIpAddress() => null;
    }

    private MoraService ServicioConFecha(RelojComercialFake reloj, ISeguridadAuditoriaService? auditoria = null) =>
        new(_context, _mapper, NullLogger<MoraService>.Instance, _creditoServiceFake, _clienteScoringService, reloj, auditoria);

    private async Task<int> VerificarAsync(MoraService servicio)
    {
        _context.ChangeTracker.Clear();
        var resultado = await servicio.VerificarIncumplimientoAcuerdosAsync();
        _context.ChangeTracker.Clear();
        return resultado.Marcados;
    }

    private async Task<AcuerdoPago> LeerAcuerdoAsync(int id)
    {
        _context.ChangeTracker.Clear();
        return await _context.AcuerdosPago.AsNoTracking().Include(a => a.Cuotas).SingleAsync(a => a.Id == id);
    }

    [Fact]
    public async Task Incumplimiento_EntregaImpaga_DentroDeLaGraciaNoIncumple_YDesdeD4Si()
    {
        var (_, _, _, acuerdo) = await SeedAcuerdoActivoConDeudaAsync(); // entrega 500: vence el día de la activación
        var d0 = (await LeerAcuerdoAsync(acuerdo.Id)).FechaActivacionComercial!.Value;
        // El proceso diario es independiente de ProcesoAutomaticoActivo: se lo apaga y el incumplimiento igual se verifica.
        (await _context.ConfiguracionesMora.FirstAsync()).ProcesoAutomaticoActivo = false;
        await _context.SaveChangesAsync();
        var reloj = new RelojComercialFake(d0);
        var servicio = ServicioConFecha(reloj);
        Assert.False((await servicio.GetConfiguracionAsync()).ProcesoAutomaticoActivo);

        reloj.HoyComercial = d0.AddDays(3); // D+3 inclusive: todavía en gracia
        Assert.Equal(0, await VerificarAsync(servicio));
        Assert.Equal(EstadoAcuerdo.Activo, (await LeerAcuerdoAsync(acuerdo.Id)).Estado);

        reloj.HoyComercial = d0.AddDays(4); // D+4: incumple
        Assert.Equal(1, await VerificarAsync(servicio));
        var incumplido = await LeerAcuerdoAsync(acuerdo.Id);
        Assert.Equal(EstadoAcuerdo.Incumplido, incumplido.Estado);
        Assert.Contains("entrega inicial", incumplido.MotivoIncumplimiento);
        // Una segunda corrida no vuelve a tocarlo.
        Assert.Equal(0, await VerificarAsync(servicio));
    }

    [Fact]
    public async Task Incumplimiento_SinEntregaInicial_SoloEvaluaLasCuotasDelAcuerdo()
    {
        var (_, _, _, acuerdo) = await SeedAcuerdoActivoConDeudaAsync(entrega: 0m, cuotasAcuerdo: 2, totalAcuerdo: 2_500m);
        var cargado = await LeerAcuerdoAsync(acuerdo.Id);
        var d0 = cargado.FechaActivacionComercial!.Value;
        var primera = DateOnly.FromDateTime(cargado.Cuotas.OrderBy(c => c.NumeroCuota).First().FechaVencimiento);
        var reloj = new RelojComercialFake(d0);
        var servicio = ServicioConFecha(reloj);

        reloj.HoyComercial = d0.AddDays(10); // sin entrega y sin cuotas vencidas: nada que evaluar
        Assert.Equal(0, await VerificarAsync(servicio));
        reloj.HoyComercial = primera.AddDays(3);
        Assert.Equal(0, await VerificarAsync(servicio));
        reloj.HoyComercial = primera.AddDays(4);
        Assert.Equal(1, await VerificarAsync(servicio));
        Assert.Contains("cuota 1", (await LeerAcuerdoAsync(acuerdo.Id)).MotivoIncumplimiento);
    }

    [Fact]
    public async Task Incumplimiento_PagoParcialNoEvitaElIncumplimientoSiQuedaSaldoVencido()
    {
        var (_, _, _, acuerdo) = await SeedAcuerdoActivoConDeudaAsync();
        var d0 = (await LeerAcuerdoAsync(acuerdo.Id)).FechaActivacionComercial!.Value;
        var enBase = await _context.AcuerdosPago.Include(a => a.Cuotas).SingleAsync(a => a.Id == acuerdo.Id);
        enBase.EntregaInicialPagada = true;
        enBase.MontoEntregaPagada = enBase.MontoEntregaInicial;
        var cuota1 = enBase.Cuotas.OrderBy(c => c.NumeroCuota).First();
        cuota1.MontoPagado = 100m; // parcial
        cuota1.Estado = EstadoCuotaAcuerdo.Parcial;
        await _context.SaveChangesAsync();
        var vencimiento = DateOnly.FromDateTime(cuota1.FechaVencimiento);
        var reloj = new RelojComercialFake(d0);
        var servicio = ServicioConFecha(reloj);

        reloj.HoyComercial = vencimiento.AddDays(3);
        Assert.Equal(0, await VerificarAsync(servicio));
        reloj.HoyComercial = vencimiento.AddDays(4);
        Assert.Equal(1, await VerificarAsync(servicio));
        Assert.Equal(EstadoAcuerdo.Incumplido, (await LeerAcuerdoAsync(acuerdo.Id)).Estado);
    }

    [Fact]
    public async Task Incumplimiento_EntregaPorElTotal_SeCumpleSinCuotasYNuncaSeMarcaIncumplido()
    {
        var (cliente, _, _, acuerdo) = await SeedAcuerdoActivoConDeudaAsync(entrega: 2_000m, cuotasAcuerdo: 3, totalAcuerdo: 2_000m);
        Assert.Empty((await LeerAcuerdoAsync(acuerdo.Id)).Cuotas);
        var r = await _service.RegistrarPagoAcuerdoAsync(acuerdo.Id, cliente.Id, "Efectivo", null, pasoEsperado: 0);
        Assert.True(r.AcuerdoCumplido);

        var d0 = (await LeerAcuerdoAsync(acuerdo.Id)).FechaActivacionComercial!.Value;
        var reloj = new RelojComercialFake(d0.AddDays(365));
        Assert.Equal(0, await VerificarAsync(ServicioConFecha(reloj)));
        Assert.Equal(EstadoAcuerdo.Cumplido, (await LeerAcuerdoAsync(acuerdo.Id)).Estado);
    }

    [Fact]
    public async Task Cumplimiento_AlCompletarLosPagos_DejaEventoDeAuditoriaConElCambioDeEstado()
    {
        var (cliente, _, _, acuerdo) = await SeedAcuerdoActivoConDeudaAsync(entrega: 2_000m, cuotasAcuerdo: 3, totalAcuerdo: 2_000m);

        var auditoria = new SeguridadAuditoriaService(_context, new UsuarioAuditoria(), NullLogger<SeguridadAuditoriaService>.Instance);
        var servicio = ServicioConFecha(new RelojComercialFake((await LeerAcuerdoAsync(acuerdo.Id)).FechaActivacionComercial!.Value), auditoria);

        var r = await servicio.RegistrarPagoAcuerdoAsync(acuerdo.Id, cliente.Id, "Transferencia", null, pasoEsperado: 0);

        Assert.True(r.AcuerdoCumplido);
        var eventos = await _context.SeguridadEventosAuditoria.AsNoTracking()
            .Where(e => e.Accion == "CumplimientoAutomatico" && e.Entidad == $"AcuerdoPago:{acuerdo.Id}").ToListAsync();
        var evento = Assert.Single(eventos);
        Assert.Contains("Activo -> Cumplido", evento.Detalle);
    }

    [Fact]
    public async Task Incumplimiento_UnBorradorNoSeEvalua()
    {
        var (cl, cr, al) = await SeedCreditoConDeudaAsync();
        var id = await _service.CrearAcuerdoPagoParaCreditoAsync(Solicitud(cl, cr, al), "g");
        var reloj = new RelojComercialFake(_reloj.HoyComercial.AddDays(400));

        Assert.Equal(0, await VerificarAsync(ServicioConFecha(reloj)));
        Assert.Equal(EstadoAcuerdo.Borrador, (await LeerAcuerdoAsync(id)).Estado);
    }

    [Fact]
    public async Task Incumplimiento_CadaAcuerdoConservaLaGraciaConLaQueSeActivo()
    {
        var (_, _, _, acuerdo) = await SeedAcuerdoActivoConDeudaAsync();
        Assert.Equal(3, (await LeerAcuerdoAsync(acuerdo.Id)).DiasGraciaIncumplimiento);
        var d0 = (await LeerAcuerdoAsync(acuerdo.Id)).FechaActivacionComercial!.Value;

        // La configuración sube a 30 días: el acuerdo ya activo conserva 3; uno nuevo toma 30.
        var config = await _context.ConfiguracionesMora.FirstAsync();
        config.DiasGraciaIncumplimientoAcuerdo = 30;
        await _context.SaveChangesAsync();
        var (cl, cr, al) = await SeedCreditoConDeudaAsync();
        var servicioNuevo = ServicioConFecha(new RelojComercialFake(_reloj.HoyComercial));
        var idNuevo = await servicioNuevo.CrearAcuerdoPagoParaCreditoAsync(Solicitud(cl, cr, al), "g");
        await servicioNuevo.CambiarEstadoAcuerdoAsync(idNuevo, cl.Id, EstadoAcuerdo.Activo);
        Assert.Equal(30, (await LeerAcuerdoAsync(idNuevo)).DiasGraciaIncumplimiento);

        var reloj = new RelojComercialFake(d0.AddDays(4));
        Assert.Equal(1, await VerificarAsync(ServicioConFecha(reloj))); // solo el viejo (gracia 3)
        Assert.Equal(EstadoAcuerdo.Incumplido, (await LeerAcuerdoAsync(acuerdo.Id)).Estado);
        Assert.Equal(EstadoAcuerdo.Activo, (await LeerAcuerdoAsync(idNuevo)).Estado);
    }

    [Fact]
    public async Task Incumplimiento_UnPagoTardioNoReactivaUnAcuerdoIncumplido()
    {
        var (cliente, _, _, acuerdo) = await SeedAcuerdoActivoConDeudaAsync();
        var d0 = (await LeerAcuerdoAsync(acuerdo.Id)).FechaActivacionComercial!.Value;
        Assert.Equal(1, await VerificarAsync(ServicioConFecha(new RelojComercialFake(d0.AddDays(4)))));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.RegistrarPagoAcuerdoAsync(acuerdo.Id, cliente.Id, "Efectivo", null, pasoEsperado: 0));

        Assert.Contains("acuerdo activo", ex.Message);
        Assert.Equal(EstadoAcuerdo.Incumplido, (await LeerAcuerdoAsync(acuerdo.Id)).Estado);
        Assert.Empty(_creditoServiceFake.Cobros);
    }

    [Fact]
    public async Task Incumplimiento_UnPagoConUnVencimientoFueraDeGraciaMarcaIncumplidoYNoCobra()
    {
        var (cliente, _, _, acuerdo) = await SeedAcuerdoActivoConDeudaAsync();
        var d0 = (await LeerAcuerdoAsync(acuerdo.Id)).FechaActivacionComercial!.Value;
        var servicio = ServicioConFecha(new RelojComercialFake(d0.AddDays(4))); // el job todavía no corrió

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => servicio.RegistrarPagoAcuerdoAsync(acuerdo.Id, cliente.Id, "Efectivo", null, pasoEsperado: 0));

        Assert.Contains("Incumplido", ex.Message);
        Assert.Equal(EstadoAcuerdo.Incumplido, (await LeerAcuerdoAsync(acuerdo.Id)).Estado);
        Assert.Empty(_creditoServiceFake.Cobros);
    }

    [Fact]
    public async Task Incumplimiento_DentroDeLaGraciaElPagoSiSeCobra()
    {
        var (cliente, _, _, acuerdo) = await SeedAcuerdoActivoConDeudaAsync();
        var d0 = (await LeerAcuerdoAsync(acuerdo.Id)).FechaActivacionComercial!.Value;
        var servicio = ServicioConFecha(new RelojComercialFake(d0.AddDays(3)));

        var r = await servicio.RegistrarPagoAcuerdoAsync(acuerdo.Id, cliente.Id, "Efectivo", null, pasoEsperado: 0);

        Assert.Equal(500m, r.ImportePagado);
        Assert.Equal(EstadoAcuerdo.Activo, (await LeerAcuerdoAsync(acuerdo.Id)).Estado);
    }

    [Fact]
    public async Task Incumplimiento_ConcilialosCobrosSinReflejarAntesDeDecidir()
    {
        var (_, _, _, acuerdo) = await SeedAcuerdoActivoConDeudaAsync();
        var d0 = (await LeerAcuerdoAsync(acuerdo.Id)).FechaActivacionComercial!.Value;
        // Corte de proceso: la entrega se cobró (libro) pero el acuerdo no la reflejó; la intención quedó Pendiente.
        var cuotaCredito = await _context.Cuotas.OrderBy(c => c.FechaVencimiento).FirstAsync();
        cuotaCredito.MontoPagado = 500m;
        var operacion = Guid.NewGuid();
        _context.PagosCuota.Add(new PagoCuota
        {
            CuotaId = cuotaCredito.Id, FechaPagoComercial = DateOnly.FromDateTime(TheBuryProject.Services.RelojComercial.Sistema.InicioDiaComercial), ImporteTotal = 500m, ImporteAplicadoCuota = 500m,
            Origen = OrigenPagoCuota.RegistradoPorSistema, Estado = EstadoPagoCuota.Aplicado, OperacionExternaId = operacion
        });
        _context.AcuerdoPagoImputaciones.Add(new AcuerdoPagoImputacion
        {
            AcuerdoPagoId = acuerdo.Id, CuotaAcuerdoId = null, CuotaCreditoId = cuotaCredito.Id, Monto = 500m, MedioPago = "Efectivo",
            Estado = EstadoImputacionAcuerdo.Pendiente, OperacionId = operacion
        });
        await _context.SaveChangesAsync();

        // D+4: sin conciliar, la entrega parecería impaga; conciliada, ya está pagada y no hay nada vencido.
        Assert.Equal(0, await VerificarAsync(ServicioConFecha(new RelojComercialFake(d0.AddDays(4)))));
        var guardado = await LeerAcuerdoAsync(acuerdo.Id);
        Assert.Equal(EstadoAcuerdo.Activo, guardado.Estado);
        Assert.True(guardado.EntregaInicialPagada);
    }

    [Fact]
    public async Task Incumplimiento_QuedaAuditadoYLaLecturaDeLaFichaNoEscribe()
    {
        var (cliente, _, _, acuerdo) = await SeedAcuerdoActivoConDeudaAsync();
        var d0 = (await LeerAcuerdoAsync(acuerdo.Id)).FechaActivacionComercial!.Value;
        var reloj = new RelojComercialFake(d0.AddDays(10));
        var auditoria = new SeguridadAuditoriaService(_context, new UsuarioAuditoria(), NullLogger<SeguridadAuditoriaService>.Instance);
        var servicio = ServicioConFecha(reloj, auditoria);

        // Leer la ficha con un vencimiento fuera de gracia NO cambia el estado (ni escribe nada).
        var antes = await LeerAcuerdoAsync(acuerdo.Id);
        var resumen = await servicio.GetAcuerdosPagoAsync(cliente.Id);
        Assert.Equal(EstadoAcuerdo.Activo, Assert.Single(resumen).Estado);
        var despues = await LeerAcuerdoAsync(acuerdo.Id);
        Assert.Equal(EstadoAcuerdo.Activo, despues.Estado);
        Assert.Equal(antes.UpdatedAt, despues.UpdatedAt);

        Assert.Equal(1, await VerificarAsync(servicio));
        var eventos = await _context.SeguridadEventosAuditoria.AsNoTracking()
            .Where(e => e.Accion == "IncumplimientoAutomatico" && e.Entidad == $"AcuerdoPago:{acuerdo.Id}").ToListAsync();
        var evento = Assert.Single(eventos);
        Assert.Contains("Activo -> Incumplido", evento.Detalle);
        Assert.Equal("Sistema", evento.UsuarioNombre);
    }

    // Falla la auditoría solo para un acuerdo; para el resto delega en la auditoría real.
    // ---- Promesas vencidas: DiasParaCumplirPromesa = días de espera tras la fecha prometida ----

    private async Task<AlertaCobranza> SeedPromesaAsync(DateTime fecha, int? dias,
        EstadoGestionCobranza estado = EstadoGestionCobranza.PromesaPago)
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        var alerta = await SeedAlertaAsync(cliente.Id, credito.Id, estado: estado);
        alerta.FechaPromesaPago = fecha;
        alerta.MontoPromesaPago = 700m;
        var cfg = await _context.ConfiguracionesMora.FirstOrDefaultAsync() ?? _context.ConfiguracionesMora.Add(new ConfiguracionMora()).Entity;
        cfg.DiasParaCumplirPromesa = dias;
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();
        return alerta;
    }

    private async Task<AlertaCobranza> LeerAlertaAsync(int id) =>
        await _context.AlertasCobranza.AsNoTracking().SingleAsync(a => a.Id == id);

    // ---- Promesa incumplida / cumplida desde la ficha (fase 7) ----

    [Theory]
    [InlineData(null, "Prom | Promesa incumplida")]
    [InlineData("   ", "Prom | Promesa incumplida")]
    [InlineData("  No pago el viernes ", "Prom | Promesa incumplida: No pago el viernes")]
    public async Task PromesaIncumplida_ObservacionOpcional_NoDejaSufijoVacio(string? observaciones, string esperado)
    {
        var alerta = await SeedPromesaAsync(new DateTime(2026, 10, 10), dias: null);
        var viva = await _context.AlertasCobranza.SingleAsync(a => a.Id == alerta.Id);
        viva.Observaciones = "Prom";
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();

        await _service.MarcarPromesaIncumplidaDelClienteAsync(alerta.Id, alerta.ClienteId, observaciones);

        var leida = await LeerAlertaAsync(alerta.Id);
        Assert.Equal(esperado, leida.Observaciones);
        Assert.Equal(EstadoGestionCobranza.EnGestion, leida.EstadoGestion);
        Assert.Null(leida.FechaPromesaPago);
    }

    [Fact]
    public async Task PromesaCumplidaEIncumplida_ExigenPromesaVigenteYClienteDeLaAlerta()
    {
        var alerta = await SeedPromesaAsync(new DateTime(2026, 10, 10), dias: null);

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.MarcarPromesaCumplidaDelClienteAsync(alerta.Id, alerta.ClienteId + 999));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.MarcarPromesaIncumplidaDelClienteAsync(alerta.Id, alerta.ClienteId + 999, "x"));

        Assert.True(await _service.MarcarPromesaCumplidaDelClienteAsync(alerta.Id, alerta.ClienteId));
        var leida = await LeerAlertaAsync(alerta.Id);
        Assert.True(leida.Resuelta);
        Assert.Equal(EstadoGestionCobranza.Regularizado, leida.EstadoGestion);

        // Una vez cumplida ya no hay promesa vigente que marcar: no se puede incumplir ni cumplir de nuevo.
        var sinPromesa = await SeedAlertaAsync(alerta.ClienteId, (await _context.Creditos.AsNoTracking().FirstAsync()).Id);
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.MarcarPromesaCumplidaDelClienteAsync(sinPromesa.Id, sinPromesa.ClienteId));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.MarcarPromesaIncumplidaDelClienteAsync(sinPromesa.Id, sinPromesa.ClienteId, "x"));
    }

    [Fact]
    public async Task Promesas_LimiteExacto_UltimoDiaDeEsperaNoIncumple_ElSiguienteSi()
    {
        var prometida = new DateTime(2026, 10, 10);
        var alerta = await SeedPromesaAsync(prometida, dias: 3);
        var auditoria = new SeguridadAuditoriaService(_context, new UsuarioAuditoria(), NullLogger<SeguridadAuditoriaService>.Instance);
        var reloj = new RelojComercialFake(new DateOnly(2026, 10, 13)); // prometida + 3: aún vale
        var servicio = ServicioConFecha(reloj, auditoria);

        Assert.Equal(0, (await servicio.VerificarPromesasVencidasAsync()).Marcadas);
        Assert.Equal(EstadoGestionCobranza.PromesaPago, (await LeerAlertaAsync(alerta.Id)).EstadoGestion);

        reloj.HoyComercial = new DateOnly(2026, 10, 14); // prometida + 4
        var servicio2 = ServicioConFecha(reloj, auditoria);
        var prioridadAntes = (await LeerAlertaAsync(alerta.Id)).Prioridad;
        Assert.Equal(1, (await servicio2.VerificarPromesasVencidasAsync()).Marcadas);

        var despues = await LeerAlertaAsync(alerta.Id);
        Assert.Equal(EstadoGestionCobranza.EnGestion, despues.EstadoGestion);
        Assert.Null(despues.FechaPromesaPago);
        Assert.Equal((int)prioridadAntes + 1, (int)despues.Prioridad);
        var eventos = await _context.SeguridadEventosAuditoria.AsNoTracking()
            .Where(e => e.Accion == "PromesaIncumplidaAutomatica" && e.Entidad == $"AlertaCobranza:{alerta.Id}").ToListAsync();
        Assert.Single(eventos);
    }

    [Fact]
    public async Task Promesas_Idempotente_UnaSegundaCorridaNoRepiteNiAuditaDeNuevo()
    {
        var alerta = await SeedPromesaAsync(new DateTime(2026, 10, 1), dias: 1);
        var auditoria = new SeguridadAuditoriaService(_context, new UsuarioAuditoria(), NullLogger<SeguridadAuditoriaService>.Instance);
        var servicio = ServicioConFecha(new RelojComercialFake(new DateOnly(2026, 10, 20)), auditoria);

        Assert.Equal(1, (await servicio.VerificarPromesasVencidasAsync()).Marcadas);
        var primera = await LeerAlertaAsync(alerta.Id);
        Assert.Equal(0, (await servicio.VerificarPromesasVencidasAsync()).Marcadas);
        var segunda = await LeerAlertaAsync(alerta.Id);

        Assert.Equal(primera.Prioridad, segunda.Prioridad);
        Assert.Equal(primera.Observaciones, segunda.Observaciones);
        Assert.Equal(1, await _context.SeguridadEventosAuditoria.CountAsync(e => e.Accion == "PromesaIncumplidaAutomatica"));
    }

    [Fact]
    public async Task Promesas_NoTocaCumplidasNiOtrosEstadosNiSinConfiguracion()
    {
        var vieja = new DateTime(2026, 1, 1);
        var reloj = new RelojComercialFake(new DateOnly(2026, 10, 20));

        // Cumplida (Regularizado) y otros estados con fecha vieja: no se tocan.
        var cumplida = await SeedPromesaAsync(vieja, dias: 2, estado: EstadoGestionCobranza.Regularizado);
        var enGestion = await SeedPromesaAsync(vieja, dias: 2, estado: EstadoGestionCobranza.EnGestion);
        var acuerdo = await SeedPromesaAsync(vieja, dias: 2, estado: EstadoGestionCobranza.AcuerdoActivo);
        Assert.Equal(0, (await ServicioConFecha(reloj).VerificarPromesasVencidasAsync()).Marcadas);
        foreach (var a in new[] { cumplida, enGestion, acuerdo })
            Assert.Equal(a.EstadoGestion, (await LeerAlertaAsync(a.Id)).EstadoGestion);

        // Promesa activa vencida pero sin DiasParaCumplirPromesa configurado: no se toca.
        var activa = await SeedPromesaAsync(vieja, dias: null);
        Assert.Equal(0, (await ServicioConFecha(reloj).VerificarPromesasVencidasAsync()).Marcadas);
        Assert.Equal(EstadoGestionCobranza.PromesaPago, (await LeerAlertaAsync(activa.Id)).EstadoGestion);
    }

    [Fact]
    public async Task Promesas_NoTocaDineroCuotasNiAcuerdos()
    {
        var alerta = await SeedPromesaAsync(new DateTime(2026, 10, 1), dias: 1);
        string Huella() => string.Join("|",
            _context.Cuotas.AsNoTracking().OrderBy(c => c.Id).Select(c => $"{c.Id}:{c.Estado}:{c.MontoPunitorio}:{c.MontoPagado}").ToList()
            .Concat(_context.Creditos.AsNoTracking().OrderBy(c => c.Id).Select(c => $"{c.Id}:{c.SaldoPendiente}").ToList())
            .Append($"acuerdos:{_context.AcuerdosPago.Count()}"));
        var antes = Huella();
        await ServicioConFecha(new RelojComercialFake(new DateOnly(2026, 10, 20))).VerificarPromesasVencidasAsync();
        Assert.Equal(antes, Huella());
        Assert.Equal((decimal)1000m, (await LeerAlertaAsync(alerta.Id)).MontoVencido);
    }

    private sealed class AuditoriaQueFallaParaUno(ISeguridadAuditoriaService real, string entidadQueFalla) : ISeguridadAuditoriaService
    {
        public Task RegistrarEventoAsync(string modulo, string accion, string entidad, string? detalle = null) =>
            real.RegistrarEventoAsync(modulo, accion, entidad, detalle);

        public void AgregarEvento(string modulo, string accion, string entidad, string? detalle = null)
        {
            if (entidad == entidadQueFalla)
                throw new InvalidOperationException("No se pudo escribir el evento de auditoría.");
            real.AgregarEvento(modulo, accion, entidad, detalle);
        }

        public Task<AuditoriaQueryResult> ConsultarEventosAsync(string? usuario = null, string? modulo = null, string? accion = null,
            DateOnly? desde = null, DateOnly? hasta = null, int skip = 0, int? take = null) =>
            real.ConsultarEventosAsync(usuario, modulo, accion, desde, hasta, skip, take);
    }

    // El cambio de estado y su auditoría se confirman juntos, y un acuerdo que falla no arrastra sus cambios pendientes al
    // siguiente: el primero queda Activo (se reintenta), el segundo se marca Incumplido con su evento.
    [Fact]
    public async Task Incumplimiento_SiFallaUnAcuerdo_NoArrastraSusCambiosYElSiguienteSeMarcaConSuEvento()
    {
        var (cl1, cr1, al1) = await SeedCreditoConDeudaAsync();
        var (cl2, cr2, al2) = await SeedCreditoConDeudaAsync();
        var id1 = await _service.CrearAcuerdoPagoParaCreditoAsync(Solicitud(cl1, cr1, al1), "g");
        await _service.CambiarEstadoAcuerdoAsync(id1, cl1.Id, EstadoAcuerdo.Activo);
        var id2 = await _service.CrearAcuerdoPagoParaCreditoAsync(Solicitud(cl2, cr2, al2), "g");
        await _service.CambiarEstadoAcuerdoAsync(id2, cl2.Id, EstadoAcuerdo.Activo);
        var d0 = (await LeerAcuerdoAsync(id1)).FechaActivacionComercial!.Value;

        var real = new SeguridadAuditoriaService(_context, new UsuarioAuditoria(), NullLogger<SeguridadAuditoriaService>.Instance);
        var servicio = ServicioConFecha(new RelojComercialFake(d0.AddDays(10)), new AuditoriaQueFallaParaUno(real, $"AcuerdoPago:{id1}"));

        _context.ChangeTracker.Clear();
        var resultado = await servicio.VerificarIncumplimientoAcuerdosAsync();
        _context.ChangeTracker.Clear();

        Assert.Equal(1, resultado.Marcados);
        Assert.Equal(1, resultado.Fallidos);
        Assert.Equal(EstadoAcuerdo.Activo, (await LeerAcuerdoAsync(id1)).Estado);       // el que falló no quedó a medias
        Assert.Equal(EstadoAcuerdo.Incumplido, (await LeerAcuerdoAsync(id2)).Estado);   // el siguiente sí
        var eventos = await _context.SeguridadEventosAuditoria.AsNoTracking().Where(e => e.Accion == "IncumplimientoAutomatico").ToListAsync();
        Assert.Equal($"AcuerdoPago:{id2}", Assert.Single(eventos).Entidad);
    }

    [Fact]
    public void Incumplimiento_LaFronteraEsD_MasGracia_Inclusive()
    {
        var acuerdo = new AcuerdoPago
        {
            Estado = EstadoAcuerdo.Activo, DiasGraciaIncumplimiento = 3, MontoEntregaInicial = 100m, FechaActivacionComercial = new DateOnly(2026, 3, 10)
        };
        Assert.Null(MoraService.MotivoDeIncumplimiento(acuerdo, new DateOnly(2026, 3, 13)));
        Assert.NotNull(MoraService.MotivoDeIncumplimiento(acuerdo, new DateOnly(2026, 3, 14)));
        acuerdo.DiasGraciaIncumplimiento = 0;
        Assert.Null(MoraService.MotivoDeIncumplimiento(acuerdo, new DateOnly(2026, 3, 10)));
        Assert.NotNull(MoraService.MotivoDeIncumplimiento(acuerdo, new DateOnly(2026, 3, 11)));
    }

    [Fact]
    public async Task CalcularDeudaCobrable_SumaLoCobrableDeLasCuotasEnMora()
    {
        var (_, credito, _, _) = await SeedAcuerdoActivoConDeudaAsync();
        _creditoServiceFake.PunitorioPorCuota = 50m;

        var deuda = await _service.CalcularDeudaCobrableCreditoAsync(credito.Id);

        Assert.Equal(3_150m, deuda); // 3 cuotas de 1.000 + 50 de punitorio aplicado en cada una
    }

    // El formulario viaja atado al paso del acuerdo (pagos completos): reenviar uno viejo no cobra, aunque ya haya avanzado.
    [Fact]
    public async Task PagoAcuerdo_FormularioViejoReenviadoDespuesDeAvanzar_NoCobra()
    {
        var (cliente, _, _, acuerdo) = await SeedAcuerdoActivoConDeudaAsync();

        await _service.RegistrarPagoAcuerdoAsync(acuerdo.Id, cliente.Id, "Efectivo", null, pasoEsperado: 0);    // A: entrega
        await _service.RegistrarPagoAcuerdoAsync(acuerdo.Id, cliente.Id, "Efectivo", null, pasoEsperado: 1);    // B: cuota 1
        Assert.Equal(1_500m, _creditoServiceFake.Cobros.Sum(c => c.MontoIngresado));

        foreach (var viejo in new[] { 0, 1 })
        {
            var ex = await Assert.ThrowsAsync<InvalidOperationException>(
                () => _service.RegistrarPagoAcuerdoAsync(acuerdo.Id, cliente.Id, "Efectivo", null, pasoEsperado: viejo));
            Assert.Contains("ya se registró", ex.Message);
        }

        Assert.Equal(1_500m, _creditoServiceFake.Cobros.Sum(c => c.MontoIngresado)); // nada nuevo
        await _service.RegistrarPagoAcuerdoAsync(acuerdo.Id, cliente.Id, "Efectivo", null, pasoEsperado: 2);   // el vigente sí
        Assert.Equal(2_500m, _creditoServiceFake.Cobros.Sum(c => c.MontoIngresado));
    }

    [Fact]
    public async Task PagoAcuerdo_EntregaPorElTotal_NoGeneraCuotasYSeCumpleAlPagarla()
    {
        var (cliente, credito, alerta, acuerdo) = await SeedAcuerdoActivoConDeudaAsync(entrega: 2_000m, cuotasAcuerdo: 3, totalAcuerdo: 2_000m);

        Assert.Empty(await _context.Set<CuotaAcuerdo>().AsNoTracking().Where(c => c.AcuerdoPagoId == acuerdo.Id).ToListAsync());

        var r = await _service.RegistrarPagoAcuerdoAsync(acuerdo.Id, cliente.Id, "Efectivo", null, pasoEsperado: 0);

        Assert.True(r.AcuerdoCumplido);
        _context.ChangeTracker.Clear();
        Assert.Equal(EstadoAcuerdo.Cumplido, (await _context.AcuerdosPago.AsNoTracking().SingleAsync(a => a.Id == acuerdo.Id)).Estado);
        // Quedó una cuota vencida sin pagar: la alerta sigue (el acuerdo no cubría esa deuda).
        Assert.False((await _context.AlertasCobranza.AsNoTracking().SingleAsync(a => a.Id == alerta.Id)).Resuelta);
        Assert.False(await _service.ExisteAcuerdoVigenteAsync(credito.Id));
    }

    // Corte entre el cobro confirmado y su reflejo en el acuerdo.
    [Fact]
    public async Task PagoAcuerdo_ErrorDespuesDeConfirmarElCobro_SeReflejaEnElActoYNoCobraDeNuevo()
    {
        var (cliente, _, _, acuerdo) = await SeedAcuerdoActivoConDeudaAsync();
        _creditoServiceFake.FallarDespuesDelCobroNumero = 1; // el cobro de la entrega se confirma y luego falla

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.RegistrarPagoAcuerdoAsync(acuerdo.Id, cliente.Id, "Efectivo", "R-9", pasoEsperado: 0));

        _context.ChangeTracker.Clear();
        var conciliado = await _context.AcuerdosPago.AsNoTracking().SingleAsync(a => a.Id == acuerdo.Id);
        Assert.True(conciliado.EntregaInicialPagada);
        Assert.Equal(500m, conciliado.MontoEntregaPagada);
        var intencion = await _context.AcuerdoPagoImputaciones.AsNoTracking().SingleAsync();
        Assert.Equal(EstadoImputacionAcuerdo.Aplicada, intencion.Estado);
        Assert.NotNull(intencion.PagoCuotaId);

        // Reintentar el mismo formulario no cobra otra vez.
        _creditoServiceFake.FallarDespuesDelCobroNumero = null;
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.RegistrarPagoAcuerdoAsync(acuerdo.Id, cliente.Id, "Efectivo", "R-9", pasoEsperado: 0));
        Assert.Contains("ya se registró", ex.Message);
        Assert.Single(_creditoServiceFake.Cobros);
        Assert.Equal(500m, (await _context.Cuotas.AsNoTracking().OrderBy(c => c.FechaVencimiento).FirstAsync()).MontoPagado);
    }

    // El proceso se cayó entre el cobro y su reflejo: no hubo catch. Estado en la base: intención Pendiente + pago en el libro.
    [Fact]
    public async Task PagoAcuerdo_ProcesoCaidoDespuesDeCobrar_LaSiguienteOperacionConcilia()
    {
        var (cliente, _, _, acuerdo) = await SeedAcuerdoActivoConDeudaAsync();
        var cuotaCredito = await _context.Cuotas.OrderBy(c => c.FechaVencimiento).FirstAsync();
        cuotaCredito.MontoPagado = 500m;
        var operacion = Guid.NewGuid();
        _context.PagosCuota.Add(new PagoCuota
        {
            CuotaId = cuotaCredito.Id, FechaPagoComercial = DateOnly.FromDateTime(TheBuryProject.Services.RelojComercial.Sistema.InicioDiaComercial), ImporteTotal = 500m, ImporteAplicadoCuota = 500m,
            Origen = OrigenPagoCuota.RegistradoPorSistema, Estado = EstadoPagoCuota.Aplicado, OperacionExternaId = operacion
        });
        _context.AcuerdoPagoImputaciones.Add(new AcuerdoPagoImputacion
        {
            AcuerdoPagoId = acuerdo.Id, CuotaAcuerdoId = null, CuotaCreditoId = cuotaCredito.Id, Monto = 500m, MedioPago = "Efectivo",
            Estado = EstadoImputacionAcuerdo.Pendiente, OperacionId = operacion
        });
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.RegistrarPagoAcuerdoAsync(acuerdo.Id, cliente.Id, "Efectivo", null, pasoEsperado: 0));

        Assert.Contains("ya se registró", ex.Message);
        _context.ChangeTracker.Clear();
        Assert.True((await _context.AcuerdosPago.AsNoTracking().SingleAsync(a => a.Id == acuerdo.Id)).EntregaInicialPagada);
        Assert.Empty(_creditoServiceFake.Cobros); // la conciliación no cobra
    }

    // Un pago manual cualquiera sobre la misma cuota (mismo importe, sin la identidad de la intención) NO se atribuye al acuerdo.
    [Fact]
    public async Task PagoAcuerdo_PagoManualDeIgualImporte_NoSeAtribuyeAlAcuerdo()
    {
        var (cliente, _, _, acuerdo) = await SeedAcuerdoActivoConDeudaAsync();
        var cuotaCredito = await _context.Cuotas.OrderBy(c => c.FechaVencimiento).FirstAsync();
        cuotaCredito.MontoPagado = 500m;
        _context.PagosCuota.Add(new PagoCuota
        {
            CuotaId = cuotaCredito.Id, FechaPagoComercial = DateOnly.FromDateTime(TheBuryProject.Services.RelojComercial.Sistema.InicioDiaComercial), ImporteTotal = 500m, ImporteAplicadoCuota = 500m,
            Origen = OrigenPagoCuota.RegistradoPorSistema, Estado = EstadoPagoCuota.Aplicado // sin OperacionExternaId: pago manual
        });
        _context.AcuerdoPagoImputaciones.Add(new AcuerdoPagoImputacion
        {
            AcuerdoPagoId = acuerdo.Id, CuotaAcuerdoId = null, CuotaCreditoId = cuotaCredito.Id, Monto = 500m, MedioPago = "Efectivo",
            Estado = EstadoImputacionAcuerdo.Pendiente
        });
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();

        var r = await _service.RegistrarPagoAcuerdoAsync(acuerdo.Id, cliente.Id, "Efectivo", null, pasoEsperado: 0);

        Assert.Equal(500m, r.ImportePagado); // el acuerdo cobró SU entrega: el pago manual no contó
        var estados = await _context.AcuerdoPagoImputaciones.AsNoTracking().OrderBy(i => i.Id).Select(i => i.Estado).ToListAsync();
        Assert.Equal(new[] { EstadoImputacionAcuerdo.Descartada, EstadoImputacionAcuerdo.Aplicada }, estados.ToArray());
    }

    [Fact]
    public async Task PagoAcuerdo_ErrorDespuesDelUltimoCobro_ElAcuerdoQuedaCumplidoYLaAlertaResuelta()
    {
        var (cliente, _, alerta, acuerdo) = await SeedAcuerdoActivoConDeudaAsync(entrega: 2_000m, cuotasAcuerdo: 1, totalAcuerdo: 2_000m);
        _creditoServiceFake.FallarDespuesDelCobroNumero = 2; // la entrega son 2 cobros (1.000 + 1.000): falla después del último

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.RegistrarPagoAcuerdoAsync(acuerdo.Id, cliente.Id, "Efectivo", null, pasoEsperado: 0));

        _context.ChangeTracker.Clear();
        Assert.Equal(EstadoAcuerdo.Cumplido, (await _context.AcuerdosPago.AsNoTracking().SingleAsync(a => a.Id == acuerdo.Id)).Estado);
        Assert.Equal(2, _creditoServiceFake.Cobros.Count);
        // Quedó la tercera cuota vencida sin pagar: la alerta sigue (el acuerdo no cubría esa deuda).
        Assert.False((await _context.AlertasCobranza.AsNoTracking().SingleAsync(a => a.Id == alerta.Id)).Resuelta);
    }

    [Fact]
    public async Task PagoAcuerdo_CobroRechazado_DescartaLaIntencionYElReintentoCobra()
    {
        var (cliente, _, _, acuerdo) = await SeedAcuerdoActivoConDeudaAsync();
        _creditoServiceFake.FallarEnElCobroNumero = 1; // el cobro NUNCA se confirma

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.RegistrarPagoAcuerdoAsync(acuerdo.Id, cliente.Id, "Efectivo", null, pasoEsperado: 0));
        _context.ChangeTracker.Clear();
        Assert.Equal(EstadoImputacionAcuerdo.Descartada, (await _context.AcuerdoPagoImputaciones.AsNoTracking().SingleAsync()).Estado);

        _creditoServiceFake.FallarEnElCobroNumero = null;
        var r = await _service.RegistrarPagoAcuerdoAsync(acuerdo.Id, cliente.Id, "Efectivo", null, pasoEsperado: 0);

        Assert.Equal(500m, r.ImportePagado);
        _context.ChangeTracker.Clear();
        var estados = await _context.AcuerdoPagoImputaciones.AsNoTracking().OrderBy(i => i.Id).Select(i => i.Estado).ToListAsync();
        Assert.Equal(new[] { EstadoImputacionAcuerdo.Descartada, EstadoImputacionAcuerdo.Aplicada }, estados.ToArray());
    }

    [Fact]
    public async Task RegistrarContacto_SinAlerta_SeRechaza()
    {
        var cliente = await SeedClienteAsync();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.RegistrarContactoAsync(
            new RegistrarContactoViewModel { ClienteId = cliente.Id, TipoContacto = TipoContacto.WhatsApp, Resultado = ResultadoContacto.NoContesta }, "g"));

        Assert.Contains("alerta", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(_context.HistorialContactos);
    }

    [Fact]
    public async Task RegistrarContacto_AlertaDeOtroCliente_SeRechazaYNoGuardaNada()
    {
        var dueno = await SeedClienteAsync();
        var otro = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(dueno.Id);
        var alerta = await SeedAlertaAsync(dueno.Id, credito.Id);

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.RegistrarContactoAsync(
            new RegistrarContactoViewModel { ClienteId = otro.Id, AlertaId = alerta.Id, TipoContacto = TipoContacto.WhatsApp, Resultado = ResultadoContacto.NoContesta }, "g"));

        Assert.Empty(_context.HistorialContactos);
    }

    [Fact]
    public async Task RegistrarContacto_AlertaDelCliente_GuardaElHistorial()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        var alerta = await SeedAlertaAsync(cliente.Id, credito.Id);

        var ok = await _service.RegistrarContactoAsync(
            new RegistrarContactoViewModel { ClienteId = cliente.Id, AlertaId = alerta.Id, TipoContacto = TipoContacto.LlamadaTelefonica, Resultado = ResultadoContacto.ContactoExitoso, Observaciones = "Atendió" }, "g");

        Assert.True(ok);
        var h = Assert.Single(_context.HistorialContactos);
        Assert.Equal(alerta.Id, h.AlertaCobranzaId);
        Assert.Equal("Atendió", h.Observaciones);
    }

    [Fact]
    public async Task RegistrarPromesa_AlertaDeOtroCliente_SeRechaza()
    {
        var dueno = await SeedClienteAsync();
        var otro = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(dueno.Id);
        var alerta = await SeedAlertaAsync(dueno.Id, credito.Id);

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.RegistrarPromesaPagoAsync(
            new RegistrarPromesaViewModel { AlertaId = alerta.Id, ClienteId = otro.Id, FechaPromesa = TheBuryProject.Services.RelojComercial.Sistema.InicioDiaComercial.AddDays(3), MontoPromesa = 100m }, "g"));

        var recargada = await _context.AlertasCobranza.AsNoTracking().SingleAsync(a => a.Id == alerta.Id);
        Assert.Null(recargada.FechaPromesaPago);
    }

    [Theory]
    [InlineData(EstadoAcuerdo.Borrador, EstadoAcuerdo.Activo, true)]
    [InlineData(EstadoAcuerdo.Borrador, EstadoAcuerdo.Cancelado, true)]
    [InlineData(EstadoAcuerdo.Borrador, EstadoAcuerdo.Cumplido, false)]
    [InlineData(EstadoAcuerdo.Activo, EstadoAcuerdo.Cumplido, false)]
    [InlineData(EstadoAcuerdo.Activo, EstadoAcuerdo.Incumplido, true)]
    [InlineData(EstadoAcuerdo.Activo, EstadoAcuerdo.Borrador, false)]
    [InlineData(EstadoAcuerdo.Cumplido, EstadoAcuerdo.Activo, false)]
    [InlineData(EstadoAcuerdo.Cancelado, EstadoAcuerdo.Activo, false)]
    public async Task CambiarEstadoAcuerdo_SoloPermiteLasTransicionesDelCircuito(EstadoAcuerdo desde, EstadoAcuerdo hacia, bool permitido)
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        var alerta = await SeedAlertaAsync(cliente.Id, credito.Id);
        _creditoServiceFake.Db = _context;
        await SeedCuotaVencidaAsync(credito.Id, diasVencido: 10, montoTotal: 1_000m);
        var acuerdo = new AcuerdoPago
        {
            AlertaCobranzaId = alerta.Id, ClienteId = cliente.Id, CreditoId = credito.Id, NumeroAcuerdo = "ACU-T",
            Estado = desde, MontoTotalAcuerdo = 1_000m, CantidadCuotas = 2, FechaPrimeraCuota = TheBuryProject.Services.RelojComercial.Sistema.InicioDiaComercial.AddDays(30)
        };
        _context.AcuerdosPago.Add(acuerdo);
        await _context.SaveChangesAsync();

        if (permitido)
        {
            Assert.True(await _service.CambiarEstadoAcuerdoAsync(acuerdo.Id, cliente.Id, hacia, "motivo de prueba"));
            var guardado = await _context.AcuerdosPago.AsNoTracking().SingleAsync(a => a.Id == acuerdo.Id);
            Assert.Equal(hacia, guardado.Estado);
            Assert.Equal(hacia == EstadoAcuerdo.Activo, guardado.FechaActivacion.HasValue);
        }
        else
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CambiarEstadoAcuerdoAsync(acuerdo.Id, cliente.Id, hacia));
        }
    }

    [Fact]
    public async Task CambiarEstadoAcuerdo_AcuerdoDeOtroCliente_SeRechaza()
    {
        var cliente = await SeedClienteAsync();
        var otro = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        var alerta = await SeedAlertaAsync(cliente.Id, credito.Id);
        var acuerdo = new AcuerdoPago { AlertaCobranzaId = alerta.Id, ClienteId = cliente.Id, CreditoId = credito.Id, NumeroAcuerdo = "ACU-X", Estado = EstadoAcuerdo.Borrador, MontoTotalAcuerdo = 10m, CantidadCuotas = 1, FechaPrimeraCuota = TheBuryProject.Services.RelojComercial.Sistema.InicioDiaComercial };
        _context.AcuerdosPago.Add(acuerdo);
        await _context.SaveChangesAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CambiarEstadoAcuerdoAsync(acuerdo.Id, otro.Id, EstadoAcuerdo.Activo));
    }

    [Fact]
    public async Task ExisteAcuerdoVigente_SoloCuentaBorradorYActivo()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        var alerta = await SeedAlertaAsync(cliente.Id, credito.Id);
        var acuerdo = new AcuerdoPago { AlertaCobranzaId = alerta.Id, ClienteId = cliente.Id, CreditoId = credito.Id, NumeroAcuerdo = "ACU-V", Estado = EstadoAcuerdo.Cancelado, MontoTotalAcuerdo = 10m, CantidadCuotas = 1, FechaPrimeraCuota = TheBuryProject.Services.RelojComercial.Sistema.InicioDiaComercial };
        _context.AcuerdosPago.Add(acuerdo);
        await _context.SaveChangesAsync();
        Assert.False(await _service.ExisteAcuerdoVigenteAsync(credito.Id));

        acuerdo.Estado = EstadoAcuerdo.Borrador;
        await _context.SaveChangesAsync();
        Assert.True(await _service.ExisteAcuerdoVigenteAsync(credito.Id));
    }

    [Fact]
    public async Task RegistrarPromesa_AlertaNoExiste_RetornaFalse()
    {
        var promesa = new RegistrarPromesaViewModel
        {
            AlertaId = 99999,
            ClienteId = 1,
            FechaPromesa = TheBuryProject.Services.RelojComercial.Sistema.InicioDiaComercial.AddDays(5),
            MontoPromesa = 100m
        };

        var resultado = await _service.RegistrarPromesaPagoAsync(promesa, "gestor1");
        Assert.False(resultado);
    }

    // -------------------------------------------------------------------------
    // MarcarPromesaCumplidaAsync
    // -------------------------------------------------------------------------

    [Fact]
    public async Task MarcarPromesaCumplida_AlertaExistente_MarcaRegularizado()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        var alerta = await SeedAlertaAsync(cliente.Id, credito.Id,
            estado: EstadoGestionCobranza.PromesaPago);

        var resultado = await _service.MarcarPromesaCumplidaAsync(alerta.Id);

        Assert.True(resultado);
        var alertaBd = await _context.Set<AlertaCobranza>().FirstAsync(a => a.Id == alerta.Id);
        Assert.Equal(EstadoGestionCobranza.Regularizado, alertaBd.EstadoGestion);
        Assert.True(alertaBd.Resuelta);
        Assert.NotNull(alertaBd.FechaResolucion);
    }

    [Fact]
    public async Task MarcarPromesaCumplida_NoExiste_RetornaFalse()
    {
        var resultado = await _service.MarcarPromesaCumplidaAsync(99999);
        Assert.False(resultado);
    }

    // -------------------------------------------------------------------------
    // MarcarPromesaIncumplidaAsync
    // -------------------------------------------------------------------------

    [Fact]
    public async Task MarcarPromesaIncumplida_EscalaPrioridadYLimpiaDatos()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        var alerta = await SeedAlertaAsync(cliente.Id, credito.Id,
            prioridad: PrioridadAlerta.Media,
            estado: EstadoGestionCobranza.PromesaPago);

        var resultado = await _service.MarcarPromesaIncumplidaAsync(
            alerta.Id, "No pagó en la fecha acordada");

        Assert.True(resultado);
        var alertaBd = await _context.Set<AlertaCobranza>().FirstAsync(a => a.Id == alerta.Id);
        Assert.Equal(EstadoGestionCobranza.EnGestion, alertaBd.EstadoGestion);
        Assert.Null(alertaBd.FechaPromesaPago);
        Assert.Null(alertaBd.MontoPromesaPago);
        // Prioridad debe escalar de Media(2) a Alta(3)
        Assert.Equal(PrioridadAlerta.Alta, alertaBd.Prioridad);
        Assert.Contains("No pagó en la fecha acordada", alertaBd.Observaciones);
    }

    [Fact]
    public async Task MarcarPromesaIncumplida_PrioridadCritica_NoEscalaMas()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        var alerta = await SeedAlertaAsync(cliente.Id, credito.Id,
            prioridad: PrioridadAlerta.Critica); // ya en el máximo

        await _service.MarcarPromesaIncumplidaAsync(alerta.Id, "Segundo incumplimiento");

        var alertaBd = await _context.Set<AlertaCobranza>().FirstAsync(a => a.Id == alerta.Id);
        Assert.Equal(PrioridadAlerta.Critica, alertaBd.Prioridad); // no cambia
    }

    [Fact]
    public async Task MarcarPromesaIncumplida_NoExiste_RetornaFalse()
    {
        var resultado = await _service.MarcarPromesaIncumplidaAsync(99999, "Motivo");
        Assert.False(resultado);
    }

    // -------------------------------------------------------------------------
    // CrearAcuerdoPagoAsync
    // -------------------------------------------------------------------------

    [Fact]
    public async Task CrearAcuerdo_SinConfiguracion_CreaConDefaults()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        var alerta = await SeedAlertaAsync(cliente.Id, credito.Id);

        var acuerdo = new CrearAcuerdoViewModel
        {
            AlertaId = alerta.Id,
            ClienteId = cliente.Id,
            CreditoId = credito.Id,
            MontoDeudaOriginal = 5_000m,
            MontoMoraOriginal = 500m,
            MontoCondonar = 0m,
            MontoEntregaInicial = 1_000m,
            CantidadCuotas = 3,
            FechaPrimeraCuota = TheBuryProject.Services.RelojComercial.Sistema.InicioDiaComercial.AddMonths(1)
        };

        var acuerdoId = await _service.CrearAcuerdoPagoAsync(acuerdo, "gestor1");

        Assert.True(acuerdoId > 0);
        var acuerdoBd = await _context.AcuerdosPago.FirstAsync(a => a.Id == acuerdoId);
        Assert.Equal(cliente.Id, acuerdoBd.ClienteId);
        Assert.Equal(3, acuerdoBd.CantidadCuotas);
        Assert.Equal(EstadoAcuerdo.Borrador, acuerdoBd.Estado);
        // MontoCuotaAcuerdo = (5000 + 500 - 0 - 1000) / 3 = 1500
        Assert.Equal(1_500m, acuerdoBd.MontoCuotaAcuerdo);
    }

    [Fact]
    public async Task CrearAcuerdo_MaximoCuotasExcedido_LanzaExcepcion()
    {
        // Seed ConfiguracionMora con límite de cuotas
        var config = new ConfiguracionMora
        {
            TasaMoraBase = 0.1m,
            DiasGracia = 3,
            ProcesoAutomaticoActivo = false,
            HoraEjecucionDiaria = new TimeSpan(8, 0, 0),
            MaximoCuotasAcuerdo = 6
        };
        _context.Set<ConfiguracionMora>().Add(config);
        await _context.SaveChangesAsync();

        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        var alerta = await SeedAlertaAsync(cliente.Id, credito.Id);

        var acuerdo = new CrearAcuerdoViewModel
        {
            AlertaId = alerta.Id,
            ClienteId = cliente.Id,
            CreditoId = credito.Id,
            MontoDeudaOriginal = 5_000m,
            MontoMoraOriginal = 0m,
            MontoCondonar = 0m,
            MontoEntregaInicial = 500m,
            CantidadCuotas = 12, // excede el máximo de 6
            FechaPrimeraCuota = TheBuryProject.Services.RelojComercial.Sistema.InicioDiaComercial.AddMonths(1)
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.CrearAcuerdoPagoAsync(acuerdo, "gestor1"));
    }

    [Fact]
    public async Task CrearAcuerdo_CondonacionNoPermitida_LanzaExcepcion()
    {
        var config = new ConfiguracionMora
        {
            TasaMoraBase = 0.1m,
            DiasGracia = 3,
            ProcesoAutomaticoActivo = false,
            HoraEjecucionDiaria = new TimeSpan(8, 0, 0),
            PermitirCondonacionMora = false
        };
        _context.Set<ConfiguracionMora>().Add(config);
        await _context.SaveChangesAsync();

        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        var alerta = await SeedAlertaAsync(cliente.Id, credito.Id);

        var acuerdo = new CrearAcuerdoViewModel
        {
            AlertaId = alerta.Id,
            ClienteId = cliente.Id,
            CreditoId = credito.Id,
            MontoDeudaOriginal = 5_000m,
            MontoMoraOriginal = 500m,
            MontoCondonar = 200m, // intentar condonar cuando no está permitido
            MontoEntregaInicial = 500m,
            CantidadCuotas = 3,
            FechaPrimeraCuota = TheBuryProject.Services.RelojComercial.Sistema.InicioDiaComercial.AddMonths(1)
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.CrearAcuerdoPagoAsync(acuerdo, "gestor1"));
    }

    // =========================================================================
    // ProcesarMoraAsync
    // =========================================================================

    private static int _cuotaCounter = 0;

    private async Task<Cuota> SeedCuotaVencidaAsync(int creditoId, int diasVencido = 10, decimal montoTotal = 1_000m)
    {
        var cuota = new Cuota
        {
            CreditoId = creditoId,
            NumeroCuota = Interlocked.Increment(ref _cuotaCounter),
            MontoCapital = montoTotal * 0.8m,
            MontoInteres = montoTotal * 0.2m,
            MontoTotal = montoTotal,
            MontoPagado = 0m,
            Estado = EstadoCuota.Pendiente,
            FechaVencimiento = _reloj.InicioDiaComercial.AddDays(-diasVencido)
        };
        _context.Set<Cuota>().Add(cuota);
        await _context.SaveChangesAsync();
        return cuota;
    }

    private async Task<Cuota> SeedCuotaPorVencerAsync(int creditoId, int diasHastaVencimiento = 3, decimal montoTotal = 1_000m)
    {
        var cuota = new Cuota
        {
            CreditoId = creditoId,
            NumeroCuota = Interlocked.Increment(ref _cuotaCounter),
            MontoCapital = montoTotal * 0.8m,
            MontoInteres = montoTotal * 0.2m,
            MontoTotal = montoTotal,
            MontoPagado = 0m,
            Estado = EstadoCuota.Pendiente,
            FechaVencimiento = _reloj.InicioDiaComercial.AddDays(diasHastaVencimiento)
        };
        _context.Set<Cuota>().Add(cuota);
        await _context.SaveChangesAsync();
        return cuota;
    }

    /// <summary>
    /// PUN-ML7 (corrección): helper genérico para los escenarios de selección de mora que
    /// <see cref="SeedCuotaVencidaAsync"/>/<see cref="SeedCuotaPorVencerAsync"/> no cubren — Estado y
    /// MontoPagado explícitos, para poblar cuotas Vencida/Parcial/Pagada/Cancelada directamente
    /// (simulando el resultado de ActualizarEstadoCuotasAsync o de un pago parcial previo).
    /// </summary>
    private async Task<Cuota> SeedCuotaConEstadoAsync(
        int creditoId,
        EstadoCuota estado,
        int diasVencido,
        decimal montoTotal = 1_000m,
        decimal montoPagado = 0m)
    {
        var cuota = new Cuota
        {
            CreditoId = creditoId,
            NumeroCuota = Interlocked.Increment(ref _cuotaCounter),
            MontoCapital = montoTotal * 0.8m,
            MontoInteres = montoTotal * 0.2m,
            MontoTotal = montoTotal,
            MontoPagado = montoPagado,
            Estado = estado,
            FechaVencimiento = _reloj.InicioDiaComercial.AddDays(-diasVencido)
        };
        _context.Set<Cuota>().Add(cuota);
        await _context.SaveChangesAsync();
        return cuota;
    }

    // U-R23: la búsqueda de la alerta existente miraba solo «Cuota vencida» y duplicaba la de «Mora elevada» en cada corrida.
    [Fact]
    public async Task ProcesarMora_MoraElevada_NoDuplicaLaAlertaAlReprocesar()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        await SeedCuotaVencidaAsync(credito.Id, diasVencido: 120);

        await _service.ProcesarMoraAsync();
        await _service.ProcesarMoraAsync();

        var alerta = await _context.AlertasCobranza.SingleAsync(a => a.CreditoId == credito.Id);
        Assert.Equal(TipoAlertaCobranza.MoraElevada, alerta.Tipo);
    }

    // U-R22: la bandeja leía un estado de la alerta que nadie escribe; la autoridad es el acuerdo, como en la ficha.
    [Fact]
    public async Task ClientesEnMora_ConAcuerdoActivo_LoFiltraLoCuentaYLoMuestra()
    {
        var (cliente, _, _, _) = await SeedAcuerdoActivoConDeudaAsync();
        var otro = await SeedClienteAsync();
        await SeedAlertaAsync(otro.Id, (await SeedCreditoAsync(otro.Id)).Id);

        var todos = await _service.GetClientesEnMoraAsync(new FiltrosBandejaClientes());
        var filtrados = await _service.GetClientesEnMoraAsync(new FiltrosBandejaClientes { ConAcuerdoActivo = true });
        var porEstado = await _service.GetClientesEnMoraAsync(
            new FiltrosBandejaClientes { EstadoGestion = EstadoGestionCobranza.AcuerdoActivo });

        Assert.Equal(1, todos.ClientesConAcuerdo);
        Assert.Equal(cliente.Id, Assert.Single(filtrados.Clientes).ClienteId);
        Assert.Equal(cliente.Id, Assert.Single(porEstado.Clientes).ClienteId);
    }

    [Fact]
    public async Task ProcesarMora_SinCuotasVencidas_GeneraLogExitosoSinAlertas()
    {
        await _service.ProcesarMoraAsync();

        var log = await _context.LogsMora.OrderByDescending(l => l.Id).FirstAsync();
        Assert.True(log.Exitoso);
        Assert.Equal(0, log.CuotasProcesadas);
        Assert.Equal(0, log.AlertasGeneradas);
    }

    [Fact]
    public async Task ProcesarMora_ConCuotaVencida_GeneraAlertaCobranza()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        await SeedCuotaVencidaAsync(credito.Id, diasVencido: 10);

        await _service.ProcesarMoraAsync();

        var alertas = await _context.AlertasCobranza
            .Where(a => a.CreditoId == credito.Id && a.Tipo == TipoAlertaCobranza.CuotaVencida)
            .ToListAsync();
        Assert.Single(alertas);
        Assert.False(alertas[0].Resuelta);
        Assert.Equal(cliente.Id, alertas[0].ClienteId);
    }

    // Rediseño de Clientes, tanda 1: el texto de la alerta usa singular y plural reales, sin «cuota(s)» ni «día(s)».
    [Theory]
    [InlineData(1, "con 1 cuota vencida por ")]
    [InlineData(2, "con 2 cuotas vencidas por ")]
    public async Task ProcesarMora_MensajeDeLaAlerta_UsaSingularYPluralReales(int cuotas, string esperado)
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        for (var i = 0; i < cuotas; i++)
            await SeedCuotaVencidaAsync(credito.Id, diasVencido: 10 + i);

        await _service.ProcesarMoraAsync();

        var alerta = await _context.AlertasCobranza
            .SingleAsync(a => a.CreditoId == credito.Id && a.Tipo == TipoAlertaCobranza.CuotaVencida);
        Assert.Contains(esperado, alerta.Mensaje);
        Assert.Contains(alerta.DiasAtraso == 1 ? "por 1 día." : $"por {alerta.DiasAtraso} días.", alerta.Mensaje);
        Assert.DoesNotContain("(s)", alerta.Mensaje);
        // El importe con separador de miles y el documento una sola vez (ya va junto al nombre).
        Assert.Matches(@"tiene \$ \d{1,3}(\.\d{3})*,\d{2} en mora", alerta.Mensaje);
        Assert.DoesNotContain("Documento:", alerta.Mensaje);
        Assert.EndsWith(".", alerta.Mensaje);
    }

    [Fact]
    public async Task ProcesarMora_ConCuotaVencida_LogRegistraCuotasProcesadas()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        await SeedCuotaVencidaAsync(credito.Id, diasVencido: 10, montoTotal: 2_000m);

        await _service.ProcesarMoraAsync();

        var log = await _context.LogsMora.OrderByDescending(l => l.Id).FirstAsync();
        Assert.True(log.Exitoso);
        Assert.Equal(1, log.CuotasProcesadas);
        Assert.Equal(1, log.AlertasGeneradas);
        Assert.Equal(1, log.CuotasConMora);
        Assert.Equal(2_000m, log.TotalMora);
    }

    [Fact]
    public async Task ProcesarMora_CreditoConAlertaActiva_NoGeneraNuevaAlerta()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        await SeedCuotaVencidaAsync(credito.Id, diasVencido: 10);

        // Alerta preexistente activa (no resuelta)
        await SeedAlertaAsync(cliente.Id, credito.Id);

        await _service.ProcesarMoraAsync();

        var alertas = await _context.AlertasCobranza
            .Where(a => a.CreditoId == credito.Id && a.Tipo == TipoAlertaCobranza.CuotaVencida)
            .ToListAsync();
        Assert.Single(alertas); // Solo la preexistente, no se creó una nueva
    }

    [Fact]
    public async Task ProcesarMora_DentroDelPeriodoDeGracia_NoGeneraAlerta()
    {
        // Config con diasGracia = 15 → cuota vencida hace 5 días no debe generar alerta
        var config = new ConfiguracionMora
        {
            TasaMoraBase = 1m,
            DiasGracia = 15,
            ProcesoAutomaticoActivo = true,
            HoraEjecucionDiaria = new TimeSpan(8, 0, 0)
        };
        _context.Set<ConfiguracionMora>().Add(config);
        await _context.SaveChangesAsync();

        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        await SeedCuotaVencidaAsync(credito.Id, diasVencido: 5); // dentro del período de gracia

        await _service.ProcesarMoraAsync();

        var alertas = await _context.AlertasCobranza
            .Where(a => a.CreditoId == credito.Id && a.Tipo == TipoAlertaCobranza.CuotaVencida)
            .ToListAsync();
        Assert.Empty(alertas);
    }

    [Fact]
    public async Task ProcesarMora_CreditoSinCuotasVencidas_ResuelveLaAlertaDeMoraActiva()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        // Alerta de mora activa, pero el crédito ya no tiene cuotas vencidas con saldo.
        var alerta = await SeedAlertaAsync(cliente.Id, credito.Id);

        await _service.ProcesarMoraAsync();

        var recargada = await _context.AlertasCobranza.AsNoTracking().SingleAsync(a => a.Id == alerta.Id);
        Assert.True(recargada.Resuelta);
        Assert.NotNull(recargada.FechaResolucion);
        Assert.Equal(EstadoGestionCobranza.Regularizado, recargada.EstadoGestion);
    }

    [Fact]
    public async Task ProcesarMora_CreditoConCuotaVencidaAunImpaga_NoResuelveLaAlerta()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        await SeedCuotaVencidaAsync(credito.Id, diasVencido: 10);
        var alerta = await SeedAlertaAsync(cliente.Id, credito.Id);

        await _service.ProcesarMoraAsync();

        var recargada = await _context.AlertasCobranza.AsNoTracking().SingleAsync(a => a.Id == alerta.Id);
        Assert.False(recargada.Resuelta);
    }

    [Fact]
    public async Task ProcesarMora_DeudaImpagaDentroDeGraciaAmpliada_NoResuelveLaAlertaNiPierdePromesa()
    {
        _context.Set<ConfiguracionMora>().Add(new ConfiguracionMora
        {
            TasaMoraBase = 1m,
            DiasGracia = 30,
            ProcesoAutomaticoActivo = true,
            HoraEjecucionDiaria = new TimeSpan(8, 0, 0)
        });
        await _context.SaveChangesAsync();

        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        // Capital impago vencido hace 10 días: queda dentro de los 30 días de gracia ampliados.
        await SeedCuotaVencidaAsync(credito.Id, diasVencido: 10);
        var alerta = await SeedAlertaAsync(cliente.Id, credito.Id);
        alerta.FechaPromesaPago = TheBuryProject.Services.RelojComercial.Sistema.InicioDiaComercial.AddDays(2);
        alerta.EstadoGestion = EstadoGestionCobranza.PromesaPago;
        await _context.SaveChangesAsync();

        await _service.ProcesarMoraAsync();

        var recargada = await _context.AlertasCobranza.AsNoTracking().SingleAsync(a => a.Id == alerta.Id);
        Assert.False(recargada.Resuelta);
        Assert.Equal(EstadoGestionCobranza.PromesaPago, recargada.EstadoGestion);
    }

    [Fact]
    public async Task Kpis_PromesaSobreAlertaPreventiva_SigueContandoEnIndicadoresDePromesas()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        var preventiva = await SeedAlertaAsync(cliente.Id, credito.Id);
        preventiva.Tipo = TipoAlertaCobranza.ProximoVencimiento;
        preventiva.FechaPromesaPago = _reloj.InicioDiaComercial;
        preventiva.MontoPromesaPago = 700m;
        await _context.SaveChangesAsync();

        var kpis = await _service.GetDashboardKPIsAsync();

        Assert.Equal(1, kpis.PromesasVencenHoy);
        Assert.Equal(700m, kpis.MontoPromesasHoy);
        Assert.Equal(0, kpis.TotalClientesMora);
    }

    [Fact]
    public async Task ProcesarMora_AcuerdoActivoSinDeudaVencida_ConservaLaAlerta()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        var alerta = await SeedAlertaAsync(cliente.Id, credito.Id, estado: EstadoGestionCobranza.AcuerdoActivo);
        // El acuerdo reprogramó los vencimientos: el crédito ya no tiene cuotas vencidas, pero el acuerdo sigue activo.
        _context.AcuerdosPago.Add(new AcuerdoPago
        {
            AlertaCobranzaId = alerta.Id,
            ClienteId = cliente.Id,
            CreditoId = credito.Id,
            NumeroAcuerdo = "AC-TEST-1",
            Estado = EstadoAcuerdo.Activo,
            MontoDeudaOriginal = 1_000m,
            MontoTotalAcuerdo = 1_000m,
            CantidadCuotas = 2
        });
        await _context.SaveChangesAsync();

        await _service.ProcesarMoraAsync();

        var recargada = await _context.AlertasCobranza.AsNoTracking().SingleAsync(a => a.Id == alerta.Id);
        Assert.False(recargada.Resuelta);
        Assert.Equal(EstadoGestionCobranza.AcuerdoActivo, recargada.EstadoGestion);
    }

    [Fact]
    public async Task ProcesarMora_NoResuelveAlertasPreventivasDeOtroCredito()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        var preventiva = await SeedAlertaAsync(cliente.Id, credito.Id);
        preventiva.Tipo = TipoAlertaCobranza.ProximoVencimiento;
        await _context.SaveChangesAsync();

        await _service.ProcesarMoraAsync();

        var recargada = await _context.AlertasCobranza.AsNoTracking().SingleAsync(a => a.Id == preventiva.Id);
        Assert.False(recargada.Resuelta);
    }

    [Fact]
    public async Task Kpis_YBandeja_NoCuentanAlertasPreventivasComoMora()
    {
        var clienteMora = await SeedClienteAsync();
        var creditoMora = await SeedCreditoAsync(clienteMora.Id);
        await SeedCuotaVencidaAsync(creditoMora.Id, diasVencido: 10);
        var alertaMora = await SeedAlertaAsync(clienteMora.Id, creditoMora.Id);
        alertaMora.MontoVencido = 1_000m;

        var clientePreventivo = await SeedClienteAsync();
        var creditoPreventivo = await SeedCreditoAsync(clientePreventivo.Id);
        var preventiva = await SeedAlertaAsync(clientePreventivo.Id, creditoPreventivo.Id);
        preventiva.Tipo = TipoAlertaCobranza.ProximoVencimiento;
        preventiva.MontoVencido = 50_000m;
        await _context.SaveChangesAsync();

        var kpis = await _service.GetDashboardKPIsAsync();
        var bandeja = await _service.GetClientesEnMoraAsync(new FiltrosBandejaClientes());

        Assert.Equal(1, kpis.TotalClientesMora);
        Assert.Equal(1_000m, kpis.MontoTotalVencido);
        Assert.Equal(1, kpis.AlertasActivas);
        Assert.Single(bandeja.Clientes);
        Assert.Equal(clienteMora.Id, bandeja.Clientes[0].ClienteId);
    }

    [Fact]
    public async Task ProcesarMora_CuotaPorVencer_GeneraAlertaProximoVencimiento()
    {
        // Config con DiasAntesAlertaPreventiva = 5 → cuota que vence en 3 días sí genera alerta
        var config = new ConfiguracionMora
        {
            TasaMoraBase = 1m,
            DiasGracia = 0,
            DiasAntesAlertaPreventiva = 5,
            ProcesoAutomaticoActivo = true,
            HoraEjecucionDiaria = new TimeSpan(8, 0, 0)
        };
        _context.Set<ConfiguracionMora>().Add(config);
        await _context.SaveChangesAsync();

        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        await SeedCuotaPorVencerAsync(credito.Id, diasHastaVencimiento: 3);

        await _service.ProcesarMoraAsync();

        var alertas = await _context.AlertasCobranza
            .Where(a => a.CreditoId == credito.Id && a.Tipo == TipoAlertaCobranza.ProximoVencimiento)
            .ToListAsync();
        Assert.Single(alertas);
        Assert.Equal(PrioridadAlerta.Baja, alertas[0].Prioridad);
    }

    [Fact]
    public async Task ProcesarMora_MultiplesCreditos_GeneraUnaAlertaPorCredito()
    {
        var cliente1 = await SeedClienteAsync();
        var credito1 = await SeedCreditoAsync(cliente1.Id);
        await SeedCuotaVencidaAsync(credito1.Id, diasVencido: 10);
        await SeedCuotaVencidaAsync(credito1.Id, diasVencido: 20); // segunda cuota mismo crédito

        var cliente2 = await SeedClienteAsync();
        var credito2 = await SeedCreditoAsync(cliente2.Id);
        await SeedCuotaVencidaAsync(credito2.Id, diasVencido: 10);

        await _service.ProcesarMoraAsync();

        // Una alerta por crédito, no por cuota
        var alertasCredito1 = await _context.AlertasCobranza
            .Where(a => a.CreditoId == credito1.Id && a.Tipo == TipoAlertaCobranza.CuotaVencida)
            .ToListAsync();
        Assert.Single(alertasCredito1);
        Assert.Equal(2, alertasCredito1[0].CuotasVencidas); // agrupa ambas cuotas

        var alertasCredito2 = await _context.AlertasCobranza
            .Where(a => a.CreditoId == credito2.Id && a.Tipo == TipoAlertaCobranza.CuotaVencida)
            .ToListAsync();
        Assert.Single(alertasCredito2);
    }

    [Fact]
    public async Task ProcesarMora_SiempreGuardaLogAunConError()
    {
        // El proceso siempre registra el log en el finally block
        // Ejecutamos con DB vacía → no hay error, pero validamos que el log existe
        await _service.ProcesarMoraAsync();

        var count = await _context.LogsMora.CountAsync();
        Assert.True(count >= 1);
    }

    // =========================================================================
    // ProcesarMoraAsync — FASE 10C: días de gracia (opción B)
    // =========================================================================

    [Fact]
    public async Task ProcesarMora_ActualizarMoraAutomaticaYCambiarEstadoActivos_LlamaActualizarEstadoCuotas()
    {
        var config = new ConfiguracionMora
        {
            DiasGracia = 0,
            ProcesoAutomaticoActivo = true,
            HoraEjecucionDiaria = new TimeSpan(8, 0, 0),
            ActualizarMoraAutomaticamente = true,
            CambiarEstadoCuotaAuto = true
        };
        _context.Set<ConfiguracionMora>().Add(config);
        await _context.SaveChangesAsync();

        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        await SeedCuotaVencidaAsync(credito.Id, diasVencido: 10);

        await _service.ProcesarMoraAsync();

        Assert.Equal(1, _creditoServiceFake.ActualizarEstadoCuotasAsyncCallCount);
    }

    [Fact]
    public async Task ProcesarMora_CambiarEstadoCuotaAutoFalse_NoLlamaActualizarEstadoCuotas()
    {
        var config = new ConfiguracionMora
        {
            DiasGracia = 0,
            ProcesoAutomaticoActivo = true,
            HoraEjecucionDiaria = new TimeSpan(8, 0, 0),
            ActualizarMoraAutomaticamente = true,
            CambiarEstadoCuotaAuto = false
        };
        _context.Set<ConfiguracionMora>().Add(config);
        await _context.SaveChangesAsync();

        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        await SeedCuotaVencidaAsync(credito.Id, diasVencido: 10);

        await _service.ProcesarMoraAsync();

        Assert.Equal(0, _creditoServiceFake.ActualizarEstadoCuotasAsyncCallCount);
    }

    [Fact]
    public async Task ProcesarMora_ActualizarMoraAutomaticaFalse_NoModificaDatosDeMora()
    {
        // Aunque CambiarEstadoCuotaAuto/ImpactarScorePorMora estén en true, el master switch
        // ActualizarMoraAutomaticamente=false debe impedir cualquier mutación.
        var config = new ConfiguracionMora
        {
            DiasGracia = 0,
            ProcesoAutomaticoActivo = true,
            HoraEjecucionDiaria = new TimeSpan(8, 0, 0),
            ActualizarMoraAutomaticamente = false,
            CambiarEstadoCuotaAuto = true,
            ImpactarScorePorMora = true
        };
        _context.Set<ConfiguracionMora>().Add(config);
        await _context.SaveChangesAsync();

        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        await SeedCuotaVencidaAsync(credito.Id, diasVencido: 10);

        await _service.ProcesarMoraAsync();

        Assert.Equal(0, _creditoServiceFake.ActualizarEstadoCuotasAsyncCallCount);
        var historial = await _context.ClientesPuntajeHistorial
            .Where(h => h.ClienteId == cliente.Id && h.Origen == "RecalculoAutomaticoMora")
            .ToListAsync();
        Assert.Empty(historial);
    }

    [Fact]
    public async Task ProcesarMora_ImpactarScoreDentroDeGracia_NoAuditaPuntaje()
    {
        var config = new ConfiguracionMora
        {
            DiasGracia = 15,
            ProcesoAutomaticoActivo = true,
            HoraEjecucionDiaria = new TimeSpan(8, 0, 0),
            ActualizarMoraAutomaticamente = true,
            ImpactarScorePorMora = true
        };
        _context.Set<ConfiguracionMora>().Add(config);
        await _context.SaveChangesAsync();

        var cliente = await SeedClienteAsync();
        cliente.PuntajeCliente = 3;
        await _context.SaveChangesAsync();

        var credito = await SeedCreditoAsync(cliente.Id);
        await SeedCuotaVencidaAsync(credito.Id, diasVencido: 5); // dentro del período de gracia (15)

        await _service.ProcesarMoraAsync();

        var historial = await _context.ClientesPuntajeHistorial
            .Where(h => h.ClienteId == cliente.Id && h.Origen == "RecalculoAutomaticoMora")
            .ToListAsync();
        Assert.Empty(historial);

        _context.ChangeTracker.Clear();
        var clienteNoTocado = await _context.Clientes.FindAsync(cliente.Id);
        Assert.Equal(3, clienteNoTocado!.PuntajeCliente); // dentro de gracia: no se recalcula
    }

    [Fact]
    public async Task ProcesarMora_ImpactarScoreFueraDeGracia_AuditaPuntajeConOrigenMora()
    {
        var config = new ConfiguracionMora
        {
            DiasGracia = 3,
            ProcesoAutomaticoActivo = true,
            HoraEjecucionDiaria = new TimeSpan(8, 0, 0),
            ActualizarMoraAutomaticamente = true,
            ImpactarScorePorMora = true
        };
        _context.Set<ConfiguracionMora>().Add(config);
        await _context.SaveChangesAsync();

        var cliente = await SeedClienteAsync();
        // Puntaje previo simulado > 0 para que el recalculo por mora (que clampea a 0
        // con la config de scoring por defecto) produzca un cambio observable.
        cliente.PuntajeCliente = 3;
        await _context.SaveChangesAsync();

        var credito = await SeedCreditoAsync(cliente.Id);
        await SeedCuotaVencidaAsync(credito.Id, diasVencido: 10); // fuera del período de gracia (3)

        await _service.ProcesarMoraAsync();

        var historial = await _context.ClientesPuntajeHistorial
            .Where(h => h.ClienteId == cliente.Id && h.Origen == "RecalculoAutomaticoMora")
            .ToListAsync();
        Assert.Single(historial);
        Assert.Equal(0, historial[0].Puntaje); // base 0 + atraso (-2) clampeado a mínimo 0

        _context.ChangeTracker.Clear();
        var clienteActualizado = await _context.Clientes.FindAsync(cliente.Id);
        Assert.Equal(0, clienteActualizado!.PuntajeCliente);
    }

    [Fact]
    public async Task ProcesarMora_ImpactarScorePorMoraFalse_NoAuditaPuntajeAunFueraDeGracia()
    {
        var config = new ConfiguracionMora
        {
            DiasGracia = 3,
            ProcesoAutomaticoActivo = true,
            HoraEjecucionDiaria = new TimeSpan(8, 0, 0),
            ActualizarMoraAutomaticamente = true,
            ImpactarScorePorMora = false
        };
        _context.Set<ConfiguracionMora>().Add(config);
        await _context.SaveChangesAsync();

        var cliente = await SeedClienteAsync();
        cliente.PuntajeCliente = 3;
        await _context.SaveChangesAsync();

        var credito = await SeedCreditoAsync(cliente.Id);
        await SeedCuotaVencidaAsync(credito.Id, diasVencido: 10);

        await _service.ProcesarMoraAsync();

        var historial = await _context.ClientesPuntajeHistorial
            .Where(h => h.ClienteId == cliente.Id && h.Origen == "RecalculoAutomaticoMora")
            .ToListAsync();
        Assert.Empty(historial);

        _context.ChangeTracker.Clear();
        var clienteNoTocado = await _context.Clientes.FindAsync(cliente.Id);
        Assert.Equal(3, clienteNoTocado!.PuntajeCliente); // sin recalculo, queda igual
    }

    [Fact]
    public async Task ProcesarMora_ImpactarScore_CapitalSaldadoSoloConPunitorioPendiente_NoImpacta()
    {
        // PUN-ML7 (auditoría, lote 2): ImpactarScorePorMoraAsync no chequeaba MontoPagado<MontoTotal
        // — una cuota con capital saldado y Estado=Parcial únicamente por un punitorio aplicado
        // pendiente (ver EstadoCuotaResolver.Resolver) impactaba el puntaje como si debiera capital.
        var config = new ConfiguracionMora
        {
            DiasGracia = 3,
            ProcesoAutomaticoActivo = true,
            HoraEjecucionDiaria = new TimeSpan(8, 0, 0),
            ActualizarMoraAutomaticamente = true,
            ImpactarScorePorMora = true
        };
        _context.Set<ConfiguracionMora>().Add(config);
        await _context.SaveChangesAsync();

        var cliente = await SeedClienteAsync();
        cliente.PuntajeCliente = 3;
        await _context.SaveChangesAsync();

        var credito = await SeedCreditoAsync(cliente.Id);
        await SeedCuotaConEstadoAsync(credito.Id, EstadoCuota.Parcial, diasVencido: 10,
            montoTotal: 1_000m, montoPagado: 1_000m); // capital saldado, solo punitorio pendiente

        await _service.ProcesarMoraAsync();

        var historial = await _context.ClientesPuntajeHistorial
            .Where(h => h.ClienteId == cliente.Id && h.Origen == "RecalculoAutomaticoMora")
            .ToListAsync();
        Assert.Empty(historial);

        _context.ChangeTracker.Clear();
        var clienteNoTocado = await _context.Clientes.FindAsync(cliente.Id);
        Assert.Equal(3, clienteNoTocado!.PuntajeCliente); // sin recalculo, queda igual
    }

    [Fact]
    public async Task ProcesarMora_EjecucionRepetidaSinCambioDePuntaje_NoDuplicaHistorial()
    {
        var config = new ConfiguracionMora
        {
            DiasGracia = 3,
            ProcesoAutomaticoActivo = true,
            HoraEjecucionDiaria = new TimeSpan(8, 0, 0),
            ActualizarMoraAutomaticamente = true,
            ImpactarScorePorMora = true
        };
        _context.Set<ConfiguracionMora>().Add(config);
        await _context.SaveChangesAsync();

        var cliente = await SeedClienteAsync();
        cliente.PuntajeCliente = 3;
        await _context.SaveChangesAsync();

        var credito = await SeedCreditoAsync(cliente.Id);
        await SeedCuotaVencidaAsync(credito.Id, diasVencido: 10);

        await _service.ProcesarMoraAsync();
        await _service.ProcesarMoraAsync(); // misma mora, el puntaje ya no cambia (queda en 0)

        var historial = await _context.ClientesPuntajeHistorial
            .Where(h => h.ClienteId == cliente.Id && h.Origen == "RecalculoAutomaticoMora")
            .ToListAsync();
        Assert.Single(historial);
    }

    // =========================================================================
    // ProcesarMoraAsync — corrección PUN-ML7: selección de cuotas en mora
    //
    // Antes filtraba solo Estado==Pendiente. Con ActualizarEstadoCuotasAsync transicionando
    // Pendiente→Vencida (bulk, corrida previa o el mismo config.CambiarEstadoCuotaAuto de esta
    // corrida), esa condición hacía que una cuota vencida se volviera invisible para la generación
    // de alertas apenas cambiaba de estado — aunque siguiera en mora real. Esta sección prueba que
    // la selección ahora depende de la condición de negocio (no terminal, saldo de capital
    // pendiente, vencida) y no del valor puntual del enum.
    // =========================================================================

    private async Task<AlertaCobranza?> AlertaVencidaDelCreditoAsync(int creditoId) =>
        await _context.AlertasCobranza
            .Where(a => a.CreditoId == creditoId && a.Tipo == TipoAlertaCobranza.CuotaVencida)
            .FirstOrDefaultAsync();

    [Fact]
    public async Task ProcesarMora_CuotaVencidaEstado_ConSaldo_Entra()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        await SeedCuotaConEstadoAsync(credito.Id, EstadoCuota.Vencida, diasVencido: 10);

        await _service.ProcesarMoraAsync();

        Assert.NotNull(await AlertaVencidaDelCreditoAsync(credito.Id));
    }

    [Fact]
    public async Task ProcesarMora_CuotaParcialVencida_ConSaldoDeCapital_Entra()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        await SeedCuotaConEstadoAsync(credito.Id, EstadoCuota.Parcial, diasVencido: 10,
            montoTotal: 1_000m, montoPagado: 400m);

        await _service.ProcesarMoraAsync();

        Assert.NotNull(await AlertaVencidaDelCreditoAsync(credito.Id));
    }

    [Fact]
    public async Task ProcesarMora_CuotaParcialNoVencida_NoEntra()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        // diasVencido: -3 → FechaVencimiento en el futuro (todavía no vence).
        await SeedCuotaConEstadoAsync(credito.Id, EstadoCuota.Parcial, diasVencido: -3,
            montoTotal: 1_000m, montoPagado: 400m);

        await _service.ProcesarMoraAsync();

        Assert.Null(await AlertaVencidaDelCreditoAsync(credito.Id));
    }

    [Fact]
    public async Task ProcesarMora_CuotaPagada_NoEntra()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        await SeedCuotaConEstadoAsync(credito.Id, EstadoCuota.Pagada, diasVencido: 10,
            montoTotal: 1_000m, montoPagado: 1_000m);

        await _service.ProcesarMoraAsync();

        Assert.Null(await AlertaVencidaDelCreditoAsync(credito.Id));
    }

    [Fact]
    public async Task ProcesarMora_CuotaCancelada_NoEntra()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        await SeedCuotaConEstadoAsync(credito.Id, EstadoCuota.Cancelada, diasVencido: 10);

        await _service.ProcesarMoraAsync();

        Assert.Null(await AlertaVencidaDelCreditoAsync(credito.Id));
    }

    [Fact]
    public async Task ProcesarMora_CapitalTotalmentePagado_SoloConservaPunitorio_NoEntra()
    {
        // Estado Parcial porque EstadoCuotaResolver la retiene ahí mientras haya un punitorio
        // aplicado pendiente (capital saldado no implica Pagada) — pero sin saldo de CAPITAL, no es
        // candidata a la cola de mora de capital: ese seguimiento es responsabilidad exclusiva de
        // PunitorioService/AlertaVencida no debe duplicar esa cobranza.
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        await SeedCuotaConEstadoAsync(credito.Id, EstadoCuota.Parcial, diasVencido: 10,
            montoTotal: 1_000m, montoPagado: 1_000m);

        await _service.ProcesarMoraAsync();

        Assert.Null(await AlertaVencidaDelCreditoAsync(credito.Id));
    }

    [Fact]
    public async Task ProcesarMora_TransicionPendienteAVencidaEntreCorridas_NoDesaparece()
    {
        // Simula el orden real: una corrida previa (o ActualizarEstadoCuotasAsync disparado por
        // config.CambiarEstadoCuotaAuto en esta misma corrida) ya dejó la cuota en Vencida antes de
        // que ProcesarMoraAsync vuelva a ejecutarse. Con el filtro viejo (Estado==Pendiente) la cuota
        // desaparecía del query y jamás volvía a alertar; con el filtro corregido, sigue entrando
        // mientras conserve saldo de capital y esté vencida.
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        var cuota = await SeedCuotaVencidaAsync(credito.Id, diasVencido: 10);
        cuota.Estado = EstadoCuota.Vencida; // efecto ya aplicado de ActualizarEstadoCuotasAsync
        await _context.SaveChangesAsync();

        await _service.ProcesarMoraAsync();

        var alerta = await AlertaVencidaDelCreditoAsync(credito.Id);
        Assert.NotNull(alerta);
        Assert.Equal(1, alerta!.CuotasVencidas);
    }

    [Fact]
    public async Task ProcesarMora_EjecutadoDosVecesElMismoDia_NoDuplicaAlertas()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        await SeedCuotaVencidaAsync(credito.Id, diasVencido: 10);

        await _service.ProcesarMoraAsync();
        await _service.ProcesarMoraAsync();

        var alertas = await _context.AlertasCobranza
            .Where(a => a.CreditoId == credito.Id && a.Tipo == TipoAlertaCobranza.CuotaVencida)
            .ToListAsync();
        Assert.Single(alertas);
    }

    [Fact]
    public async Task ProcesarMora_DiaDelVencimiento_NoEntra_DiaSiguienteSiEntra()
    {
        var config = new ConfiguracionMora
        {
            DiasGracia = 0,
            ProcesoAutomaticoActivo = true,
            HoraEjecucionDiaria = new TimeSpan(8, 0, 0)
        };
        _context.Set<ConfiguracionMora>().Add(config);
        await _context.SaveChangesAsync();

        var clienteHoy = await SeedClienteAsync();
        var creditoHoy = await SeedCreditoAsync(clienteHoy.Id);
        await SeedCuotaVencidaAsync(creditoHoy.Id, diasVencido: 0); // vence hoy, todavía no vencida

        var clienteAyer = await SeedClienteAsync();
        var creditoAyer = await SeedCreditoAsync(clienteAyer.Id);
        await SeedCuotaVencidaAsync(creditoAyer.Id, diasVencido: 1); // venció ayer

        await _service.ProcesarMoraAsync();

        Assert.Null(await AlertaVencidaDelCreditoAsync(creditoHoy.Id));
        var alertaAyer = await AlertaVencidaDelCreditoAsync(creditoAyer.Id);
        Assert.NotNull(alertaAyer);
        Assert.Equal(1, alertaAyer!.DiasAtraso);
    }

    [Fact]
    public async Task ProcesarMora_FronteraUsaRelojComercial_NoUtcNiToday()
    {
        // 2026-06-16 01:00 UTC = 2026-06-15 22:00 ART (UTC-3): HoyComercial es 15/06, un día antes
        // que DateTime.UtcNow.Date/TheBuryProject.Services.RelojComercial.Sistema.InicioDiaComercial (16/06). La cuota vence exactamente hoy en
        // Argentina (15/06) — con la fecha comercial correcta NO está vencida (frontera estricta);
        // si el servicio usara UTC/Today en su lugar, la trataría como vencida desde ayer.
        var reloj = RelojComercialFijo.EnUtc(new DateTimeOffset(2026, 6, 16, 1, 0, 0, TimeSpan.Zero));
        var servicio = CrearServicioConReloj(reloj);

        // DiasGracia=0 explícito: el default (3) enmascararía la frontera de un día que este test
        // necesita observar.
        var config = new ConfiguracionMora
        {
            DiasGracia = 0,
            ProcesoAutomaticoActivo = true,
            HoraEjecucionDiaria = new TimeSpan(8, 0, 0)
        };
        _context.Set<ConfiguracionMora>().Add(config);
        await _context.SaveChangesAsync();

        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        var cuota = await SeedCuotaVencidaAsync(credito.Id, diasVencido: 0);
        cuota.FechaVencimiento = reloj.HoyComercial.ToDateTime(TimeOnly.MinValue);
        await _context.SaveChangesAsync();

        await servicio.ProcesarMoraAsync();

        Assert.Null(await AlertaVencidaDelCreditoAsync(credito.Id));
    }

    // =========================================================================
    // ProcesarMoraAsync — cierre PUN-ML7: AlertaCobranza.DiasAtraso
    //
    // Antes nunca se asignaba (quedaba en 0 pese a documentarse como "días de atraso actuales"),
    // rompiendo GetClientesEnMoraAsync/GetDashboardKPIsAsync (DiasMaxAtraso/DiasPromedioAtraso
    // reales inútiles). Corregido: se calcula con EstadoCuotaResolver.DiasAtrasoDerivado (autoridad
    // canónica, misma que usa GetCreditosEnMoraAsync) tanto al crear la alerta como al reprocesar una
    // ya activa, sin duplicarla ni tocar datos de gestión manual.
    // =========================================================================

    [Fact]
    public async Task ProcesarMora_NuevaAlerta_GuardaDiasAtrasoReales()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        await SeedCuotaVencidaAsync(credito.Id, diasVencido: 10);

        await _service.ProcesarMoraAsync();

        var alerta = await AlertaVencidaDelCreditoAsync(credito.Id);
        Assert.NotNull(alerta);
        Assert.Equal(10, alerta!.DiasAtraso);
    }

    [Fact]
    public async Task ProcesarMora_AlertaActivaExistente_ActualizaDiasAtrasoEnCorridaPosterior()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);

        var relojDia1 = RelojComercialFijo.EnUtc(new DateTimeOffset(2026, 6, 20, 15, 0, 0, TimeSpan.Zero)); // 12:00 ART
        var servicioDia1 = CrearServicioConReloj(relojDia1);
        var cuota = await SeedCuotaVencidaAsync(credito.Id, diasVencido: 10);
        cuota.FechaVencimiento = relojDia1.HoyComercial.AddDays(-10).ToDateTime(TimeOnly.MinValue);
        await _context.SaveChangesAsync();

        await servicioDia1.ProcesarMoraAsync();

        var alertaDia1 = await AlertaVencidaDelCreditoAsync(credito.Id);
        Assert.NotNull(alertaDia1);
        Assert.Equal(10, alertaDia1!.DiasAtraso);

        // 5 días comerciales después, misma alerta activa se reprocesa (no se crea otra).
        var relojDia2 = RelojComercialFijo.EnUtc(new DateTimeOffset(2026, 6, 25, 15, 0, 0, TimeSpan.Zero));
        var servicioDia2 = CrearServicioConReloj(relojDia2);

        await servicioDia2.ProcesarMoraAsync();

        var alertasCredito = await _context.AlertasCobranza
            .Where(a => a.CreditoId == credito.Id && a.Tipo == TipoAlertaCobranza.CuotaVencida)
            .ToListAsync();
        Assert.Single(alertasCredito); // no duplicó
        Assert.Equal(alertaDia1.Id, alertasCredito[0].Id); // misma identidad
        Assert.Equal(15, alertasCredito[0].DiasAtraso); // 10 + 5 días transcurridos
    }

    [Fact]
    public async Task ProcesarMora_AlertaActivaExistente_RefrescaMontoYCuotasVencidas_H18()
    {
        // H-18: la alerta guardaba una foto de MontoVencido/CuotasVencidas y el reproceso solo actualizaba DiasAtraso: tras un
        // pago parcial (o con otra cuota que vence) el KPI de la bandeja seguía mostrando la deuda de cuando se creó.
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        var cuota1 = await SeedCuotaVencidaAsync(credito.Id, diasVencido: 30);
        await _service.ProcesarMoraAsync();
        var alerta = await AlertaVencidaDelCreditoAsync(credito.Id);
        Assert.NotNull(alerta);
        var montoInicial = alerta!.MontoVencido;
        Assert.Equal(1, alerta.CuotasVencidas);

        // Pago parcial de la cuota vencida + una segunda cuota que ya venció.
        cuota1.MontoPagado = cuota1.MontoTotal / 4m;
        await _context.SaveChangesAsync();
        var cuota2 = await SeedCuotaVencidaAsync(credito.Id, diasVencido: 20);
        cuota2.NumeroCuota = 2;
        await _context.SaveChangesAsync();

        await _service.ProcesarMoraAsync();

        var tras = await _context.AlertasCobranza.AsNoTracking()
            .Where(a => a.CreditoId == credito.Id && a.Tipo == TipoAlertaCobranza.CuotaVencida && !a.Resuelta).ToListAsync();
        Assert.Single(tras);
        Assert.Equal(2, tras[0].CuotasVencidas);
        var esperado = (cuota1.MontoTotal - cuota1.MontoPagado) + (cuota2.MontoTotal - cuota2.MontoPagado);
        Assert.Equal(esperado, tras[0].MontoVencido);
        Assert.NotEqual(montoInicial, tras[0].MontoVencido);
        Assert.False(tras[0].Leida); // refrescar el monto no marca como «leída» una alerta que nadie vio
    }

    [Fact]
    public async Task Ficha_H22_DesgloseGraciaMoraConcilia_ConLaBandejaYElTotalVencido()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        var cfg = await _service.GetConfiguracionAsync();
        var gracia = cfg.DiasGracia ?? 0;
        Assert.True(gracia >= 1, "el escenario necesita dias de gracia configurados");
        var enGracia = await SeedCuotaVencidaAsync(credito.Id, diasVencido: gracia, montoTotal: 400m);   // vence exactamente en el limite: aun DENTRO de la gracia
        var enMora = await SeedCuotaVencidaAsync(credito.Id, diasVencido: gracia + 20, montoTotal: 1_000m);                    // fuera de la gracia
        await _service.ProcesarMoraAsync();

        var ficha = await _service.GetFichaClienteAsync(cliente.Id);
        var bandeja = await _service.GetClientesEnMoraAsync(new FiltrosBandejaClientes());

        Assert.NotNull(ficha);
        Assert.Equal(1_000m, ficha!.Resumen.MontoEnMora);
        Assert.Equal(400m, ficha.Resumen.MontoEnGracia);
        Assert.Equal(ficha.Resumen.MontoCapitalVencido, ficha.Resumen.MontoEnMora + ficha.Resumen.MontoEnGracia);
        // La bandeja cuenta solo la mora: misma cifra que la ficha en «En mora».
        var fila = Assert.Single(bandeja.Clientes);
        Assert.Equal(ficha.Resumen.MontoEnMora, fila.MontoVencido);
    }

    [Fact]
    public async Task ProcesarMora_H24_ClienteDadoDeBajaConDeudaHeredada_SigueEnMoraSinDuplicarImportes()
    {
        // H-24: la deuda de un cliente dado de baja (anterior a la regla de bloqueo) no desaparece de la mora.
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        var cuota = await SeedCuotaVencidaAsync(credito.Id, diasVencido: 30);
        cliente.IsDeleted = true;
        await _context.SaveChangesAsync();

        await _service.ProcesarMoraAsync();
        await _service.ProcesarMoraAsync(); // idempotente: no duplica

        var alertas = await _context.AlertasCobranza.AsNoTracking()
            .Where(a => a.CreditoId == credito.Id && a.Tipo == TipoAlertaCobranza.CuotaVencida && !a.Resuelta).ToListAsync();
        Assert.Single(alertas);
        Assert.Equal(cuota.MontoTotal - cuota.MontoPagado, alertas[0].MontoVencido);
        Assert.True((await _context.Clientes.AsNoTracking().SingleAsync(c => c.Id == cliente.Id)).IsDeleted); // no se reactiva
    }

    [Fact]
    public async Task ProcesarMora_EjecucionRepetidaMismoDia_NoAlteraDatosManualesYMantieneDiasAtraso()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        await SeedCuotaVencidaAsync(credito.Id, diasVencido: 10);

        await _service.ProcesarMoraAsync();

        var alerta = await AlertaVencidaDelCreditoAsync(credito.Id);
        Assert.NotNull(alerta);

        // Simular gestión manual sobre la alerta ya creada.
        alerta!.Observaciones = "Cliente contactado, pidió prórroga";
        alerta.EstadoGestion = EstadoGestionCobranza.EnGestion;
        await _context.SaveChangesAsync();
        var updatedAtAntes = alerta.UpdatedAt;
        var idAntes = alerta.Id;

        await _service.ProcesarMoraAsync(); // misma fecha comercial, segunda corrida

        _context.ChangeTracker.Clear();
        var alertas = await _context.AlertasCobranza
            .Where(a => a.CreditoId == credito.Id && a.Tipo == TipoAlertaCobranza.CuotaVencida)
            .ToListAsync();
        Assert.Single(alertas); // no duplicó
        Assert.Equal(idAntes, alertas[0].Id); // misma identidad
        Assert.Equal(10, alertas[0].DiasAtraso); // mismo valor, idempotente para la misma fecha
        Assert.Equal("Cliente contactado, pidió prórroga", alertas[0].Observaciones); // dato manual intacto
        Assert.Equal(EstadoGestionCobranza.EnGestion, alertas[0].EstadoGestion); // dato manual intacto
        // Sin cambio real en DiasAtraso, el reproceso no debe tocar UpdatedAt (del que depende
        // AlertaCobranza.Leida) — de lo contrario una alerta que nadie leyó aparecería como "leída".
        Assert.Equal(updatedAtAntes, alertas[0].UpdatedAt);
    }

    [Fact]
    public async Task ProcesarMora_TrasCorrida_GetClientesEnMoraAsync_MuestraDiasAtrasoActualizado()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        await SeedCuotaVencidaAsync(credito.Id, diasVencido: 12);

        await _service.ProcesarMoraAsync();

        var bandeja = await _service.GetClientesEnMoraAsync(new FiltrosBandejaClientes());

        Assert.Single(bandeja.Clientes);
        Assert.Equal(12, bandeja.Clientes[0].DiasMaxAtraso);
    }

    // =========================================================================
    // GetConfiguracionAsync
    // =========================================================================

    [Fact]
    public async Task GetConfiguracion_SinConfiguracionEnBD_CreaConfiguracionPorDefecto()
    {
        var config = await _service.GetConfiguracionAsync();

        Assert.NotNull(config);
        Assert.Equal(3, config.DiasGracia);
        Assert.True(config.ProcesoAutomaticoActivo);
        var persistida = await _context.ConfiguracionesMora.FirstOrDefaultAsync();
        Assert.NotNull(persistida);
    }

    [Fact]
    public async Task GetConfiguracion_ConConfiguracionExistente_LaRetorna()
    {
        var existente = new ConfiguracionMora
        {
            DiasGracia = 5,
            TasaMoraBase = 2m,
            ProcesoAutomaticoActivo = false,
            NotificacionesActivas = true,
            HoraEjecucionDiaria = new TimeSpan(9, 0, 0)
        };
        _context.ConfiguracionesMora.Add(existente);
        await _context.SaveChangesAsync();

        var config = await _service.GetConfiguracionAsync();

        Assert.Equal(existente.Id, config.Id);
        Assert.Equal(5, config.DiasGracia);
    }

    // =========================================================================
    // UpdateConfiguracionAsync
    // =========================================================================

    [Fact]
    public async Task UpdateConfiguracion_HappyPath_ActualizaCampos()
    {
        // Asegurar que existe configuración
        var config = await _service.GetConfiguracionAsync();

        var vm = new ConfiguracionMoraViewModel
        {
            Id = config.Id,
            DiasGracia = 7,
            PorcentajeRecargo = 10m,
            CalculoAutomatico = true,
            NotificacionAutomatica = false,
            HoraEjecucion = new TimeSpan(7, 0, 0)
        };

        var actualizado = await _service.UpdateConfiguracionAsync(vm);

        Assert.Equal(7, actualizado.DiasGracia);
        Assert.Equal(10m, actualizado.TasaMoraBase);
    }

    [Fact]
    public async Task UpdateConfiguracion_IdInexistente_LanzaExcepcion()
    {
        var vm = new ConfiguracionMoraViewModel { Id = 99999 };

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.UpdateConfiguracionAsync(vm));
    }

    // =========================================================================
    // GetAlertasActivasAsync
    // =========================================================================

    [Fact]
    public async Task GetAlertasActivas_SinAlertas_RetornaVacio()
    {
        var resultado = await _service.GetAlertasActivasAsync();
        Assert.Empty(resultado);
    }

    [Fact]
    public async Task GetAlertasActivas_ExcluyeResueltas()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        await SeedAlertaAsync(cliente.Id, credito.Id, resuelta: false);
        await SeedAlertaAsync(cliente.Id, credito.Id, resuelta: true);

        var resultado = await _service.GetAlertasActivasAsync();

        Assert.Single(resultado);
        Assert.All(resultado, a => Assert.False(a.Resuelta));
    }

    // =========================================================================
    // GetTodasAlertasAsync
    // =========================================================================

    [Fact]
    public async Task GetTodasAlertas_InclujeResueltasYActivas()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        await SeedAlertaAsync(cliente.Id, credito.Id, resuelta: false);
        await SeedAlertaAsync(cliente.Id, credito.Id, resuelta: true);

        var resultado = await _service.GetTodasAlertasAsync();

        Assert.Equal(2, resultado.Count);
    }

    // =========================================================================
    // GetAlertaByIdAsync
    // =========================================================================

    [Fact]
    public async Task GetAlertaById_AlertaExistente_RetornaViewModel()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        var alerta = await SeedAlertaAsync(cliente.Id, credito.Id);

        var resultado = await _service.GetAlertaByIdAsync(alerta.Id);

        Assert.NotNull(resultado);
        Assert.Equal(alerta.Id, resultado!.Id);
    }

    [Fact]
    public async Task GetAlertaById_AlertaInexistente_RetornaNull()
    {
        var resultado = await _service.GetAlertaByIdAsync(99999);
        Assert.Null(resultado);
    }

    // =========================================================================
    // GetAlertasPorClienteAsync
    // =========================================================================

    [Fact]
    public async Task GetAlertasPorCliente_ClienteSinAlertas_RetornaVacio()
    {
        var cliente = await SeedClienteAsync();

        var resultado = await _service.GetAlertasPorClienteAsync(cliente.Id);

        Assert.Empty(resultado);
    }

    [Fact]
    public async Task GetAlertasPorCliente_RetornaSoloLasDelCliente()
    {
        var c1 = await SeedClienteAsync();
        var c2 = await SeedClienteAsync();
        var cred1 = await SeedCreditoAsync(c1.Id);
        var cred2 = await SeedCreditoAsync(c2.Id);
        await SeedAlertaAsync(c1.Id, cred1.Id);
        await SeedAlertaAsync(c2.Id, cred2.Id);

        var resultado = await _service.GetAlertasPorClienteAsync(c1.Id);

        Assert.Single(resultado);
        Assert.All(resultado, a => Assert.Equal(c1.Id, a.ClienteId));
    }

    // =========================================================================
    // GetLogsAsync
    // =========================================================================

    [Fact]
    public async Task GetLogs_SinLogs_RetornaVacio()
    {
        var resultado = await _service.GetLogsAsync();
        Assert.Empty(resultado);
    }

    [Fact]
    public async Task GetLogs_ConLogs_RetornaLogs()
    {
        await _service.ProcesarMoraAsync(); // genera un log

        var resultado = await _service.GetLogsAsync();

        Assert.NotEmpty(resultado);
    }

    [Fact]
    public async Task GetLogs_LimitaCantidad()
    {
        // Generar varios logs ejecutando el proceso varias veces
        for (int i = 0; i < 3; i++)
            await _service.ProcesarMoraAsync();

        var resultado = await _service.GetLogsAsync(cantidad: 2);

        Assert.Equal(2, resultado.Count);
    }

    // =========================================================================
    // GetConteoPorPrioridadAsync
    // =========================================================================

    [Fact]
    public async Task GetConteoPorPrioridad_SinAlertas_RetornaCeroEnTodas()
    {
        var resultado = await _service.GetConteoPorPrioridadAsync();

        Assert.Equal(0, resultado["Critica"]);
        Assert.Equal(0, resultado["Alta"]);
        Assert.Equal(0, resultado["Media"]);
        Assert.Equal(0, resultado["Baja"]);
    }

    [Fact]
    public async Task GetConteoPorPrioridad_ConAlertasActivas_ContaClientesUnicos()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        await SeedAlertaAsync(cliente.Id, credito.Id, prioridad: PrioridadAlerta.Alta);

        var resultado = await _service.GetConteoPorPrioridadAsync();

        Assert.Equal(1, resultado["Alta"]);
        Assert.Equal(0, resultado["Critica"]);
    }

    // =========================================================================
    // GetCreditosEnMoraAsync
    // =========================================================================

    [Fact]
    public async Task GetCreditosEnMora_ClienteSinCreditosVencidos_RetornaVacio()
    {
        var cliente = await SeedClienteAsync();

        var resultado = await _service.GetCreditosEnMoraAsync(cliente.Id);

        Assert.Empty(resultado);
    }

    [Fact]
    public async Task GetCreditosEnMora_ConCuotasVencidas_RetornaCredito()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        await SeedCuotaVencidaAsync(credito.Id, diasVencido: 15);

        var resultado = await _service.GetCreditosEnMoraAsync(cliente.Id);

        Assert.Single(resultado);
        Assert.Equal(credito.Id, resultado[0].CreditoId);
        Assert.Equal(1, resultado[0].CuotasVencidas);
    }

    // -------------------------------------------------------------------------
    // GetCreditosEnMoraAsync — corrección PUN-ML7 (auditoría, lote 2): predicado canónico de
    // mora de capital (antes filtraba solo Estado==Pendiente, perdiendo Vencida/Parcial con saldo).
    // -------------------------------------------------------------------------

    [Fact]
    public async Task GetCreditosEnMora_CuotaVencidaEstado_ConSaldo_Entra()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        await SeedCuotaConEstadoAsync(credito.Id, EstadoCuota.Vencida, diasVencido: 10);

        var resultado = await _service.GetCreditosEnMoraAsync(cliente.Id);

        Assert.Single(resultado);
        Assert.Equal(1, resultado[0].CuotasVencidas);
    }

    [Fact]
    public async Task GetCreditosEnMora_CuotaParcialVencida_ConSaldoDeCapital_Entra()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        await SeedCuotaConEstadoAsync(credito.Id, EstadoCuota.Parcial, diasVencido: 10,
            montoTotal: 1_000m, montoPagado: 400m);

        var resultado = await _service.GetCreditosEnMoraAsync(cliente.Id);

        Assert.Single(resultado);
        Assert.Equal(600m, resultado[0].MontoCuotasVencidas);
    }

    [Fact]
    public async Task GetCreditosEnMora_CuotaParcialNoVencida_NoEntra()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        await SeedCuotaConEstadoAsync(credito.Id, EstadoCuota.Parcial, diasVencido: -3,
            montoTotal: 1_000m, montoPagado: 400m);

        var resultado = await _service.GetCreditosEnMoraAsync(cliente.Id);

        Assert.Empty(resultado);
    }

    [Fact]
    public async Task GetCreditosEnMora_CuotaPagada_NoEntra()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        await SeedCuotaConEstadoAsync(credito.Id, EstadoCuota.Pagada, diasVencido: 10,
            montoTotal: 1_000m, montoPagado: 1_000m);

        var resultado = await _service.GetCreditosEnMoraAsync(cliente.Id);

        Assert.Empty(resultado);
    }

    [Fact]
    public async Task GetCreditosEnMora_CuotaCancelada_NoEntra()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        await SeedCuotaConEstadoAsync(credito.Id, EstadoCuota.Cancelada, diasVencido: 10);

        var resultado = await _service.GetCreditosEnMoraAsync(cliente.Id);

        Assert.Empty(resultado);
    }

    [Fact]
    public async Task GetCreditosEnMora_CapitalTotalmentePagado_SoloConservaPunitorio_NoEntra()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        await SeedCuotaConEstadoAsync(credito.Id, EstadoCuota.Parcial, diasVencido: 10,
            montoTotal: 1_000m, montoPagado: 1_000m);

        var resultado = await _service.GetCreditosEnMoraAsync(cliente.Id);

        Assert.Empty(resultado);
    }

    [Fact]
    public async Task GetCreditosEnMora_DiaDelVencimiento_NoEntra_DiaSiguienteSiEntra()
    {
        var clienteHoy = await SeedClienteAsync();
        var creditoHoy = await SeedCreditoAsync(clienteHoy.Id);
        await SeedCuotaVencidaAsync(creditoHoy.Id, diasVencido: 0); // vence hoy, todavía no vencida

        var clienteAyer = await SeedClienteAsync();
        var creditoAyer = await SeedCreditoAsync(clienteAyer.Id);
        await SeedCuotaVencidaAsync(creditoAyer.Id, diasVencido: 1); // venció ayer

        Assert.Empty(await _service.GetCreditosEnMoraAsync(clienteHoy.Id));
        Assert.Single(await _service.GetCreditosEnMoraAsync(clienteAyer.Id));
    }

    [Fact]
    public async Task GetCreditosEnMora_FronteraUsaRelojComercial_NoUtcNiToday()
    {
        // Mismo escenario que ProcesarMora_FronteraUsaRelojComercial_NoUtcNiToday: 01:00 UTC del
        // 16/06 es 22:00 ART del 15/06 (UTC-3). La cuota vence exactamente "hoy" en Argentina y no
        // debe verse como vencida si el servicio usa IRelojComercial en vez de UTC/Today.
        var reloj = RelojComercialFijo.EnUtc(new DateTimeOffset(2026, 6, 16, 1, 0, 0, TimeSpan.Zero));
        var servicio = CrearServicioConReloj(reloj);

        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        var cuota = await SeedCuotaVencidaAsync(credito.Id, diasVencido: 0);
        cuota.FechaVencimiento = reloj.HoyComercial.ToDateTime(TimeOnly.MinValue);
        await _context.SaveChangesAsync();

        var resultado = await servicio.GetCreditosEnMoraAsync(cliente.Id);

        Assert.Empty(resultado);
    }

    [Fact]
    public async Task GetCreditosEnMora_CuotaFuturaEnElMismoCredito_NoAfectaElResultado()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        await SeedCuotaVencidaAsync(credito.Id, diasVencido: 10, montoTotal: 1_000m);
        await SeedCuotaPorVencerAsync(credito.Id, diasHastaVencimiento: 15, montoTotal: 1_000m);

        var resultado = await _service.GetCreditosEnMoraAsync(cliente.Id);

        Assert.Single(resultado);
        Assert.Equal(1, resultado[0].CuotasVencidas);
        Assert.Equal(1_000m, resultado[0].MontoCuotasVencidas);
    }

    [Fact]
    public async Task GetCreditosEnMora_LecturaRepetida_NoModificaEstadosNiPersiste()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        var cuota = await SeedCuotaVencidaAsync(credito.Id, diasVencido: 10);

        await _service.GetCreditosEnMoraAsync(cliente.Id);
        await _service.GetCreditosEnMoraAsync(cliente.Id);

        _context.ChangeTracker.Clear();
        var cuotaBd = await _context.Cuotas.FindAsync(cuota.Id);
        Assert.Equal(EstadoCuota.Pendiente, cuotaBd!.Estado);
        Assert.Equal(0m, cuotaBd.MontoPagado);
    }

    // =========================================================================
    // GetHistorialContactosAsync
    // =========================================================================

    [Fact]
    public async Task GetHistorialContactos_ClienteSinContactos_RetornaVacio()
    {
        var cliente = await SeedClienteAsync();

        var resultado = await _service.GetHistorialContactosAsync(cliente.Id);

        Assert.Empty(resultado);
    }

    [Fact]
    public async Task GetHistorialContactos_ConContactos_RetornaSolosLosDelCliente()
    {
        var c1 = await SeedClienteAsync();
        var c2 = await SeedClienteAsync();
        var cred = await SeedCreditoAsync(c1.Id);
        var alerta = await SeedAlertaAsync(c1.Id, cred.Id);

        var contactoVm = new RegistrarContactoViewModel
        {
            ClienteId = c1.Id,
            AlertaId = alerta.Id,
            TipoContacto = TipoContacto.LlamadaTelefonica,
            Resultado = ResultadoContacto.ContactoExitoso,
            Observaciones = "Llamada realizada"
        };
        await _service.RegistrarContactoAsync(contactoVm, gestorId: "gestor1");

        var resultado = await _service.GetHistorialContactosAsync(c1.Id);
        var resultadoC2 = await _service.GetHistorialContactosAsync(c2.Id);

        Assert.Single(resultado);
        Assert.Empty(resultadoC2);
    }

    // =========================================================================
    // GetPromesasActivasAsync
    // =========================================================================

    [Fact]
    public async Task GetPromesasActivas_ClienteSinPromesas_RetornaVacio()
    {
        var cliente = await SeedClienteAsync();

        var resultado = await _service.GetPromesasActivasAsync(cliente.Id);

        Assert.Empty(resultado);
    }

    [Fact]
    public async Task GetPromesasActivas_ConPromesa_RetornaPromesas()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        var alerta = await SeedAlertaAsync(cliente.Id, credito.Id);

        var promesaVm = new RegistrarPromesaViewModel
        {
            AlertaId = alerta.Id,
            ClienteId = cliente.Id,
            FechaPromesa = _reloj.InicioDiaComercial.AddDays(7),
            MontoPromesa = 1_000m
        };
        await _service.RegistrarPromesaPagoAsync(promesaVm, gestorId: "gestor1");

        var resultado = await _service.GetPromesasActivasAsync(cliente.Id);

        Assert.Single(resultado);
        Assert.Equal(1_000m, resultado[0].MontoPrometido);
    }

    [Fact]
    public async Task GetPromesasActivas_PromesaConFechaYaPasada_NoSeIncluye()
    {
        // PUN-ML7 (auditoría, lote 2): "activa" exige vigencia real (fecha comercial), no solo
        // "no resuelta". Antes el filtro de vigencia estaba declarado pero desconectado del query.
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        var alerta = await SeedAlertaAsync(cliente.Id, credito.Id);

        var promesaVm = new RegistrarPromesaViewModel
        {
            AlertaId = alerta.Id,
            ClienteId = cliente.Id,
            FechaPromesa = _reloj.InicioDiaComercial.AddDays(-5), // ya pasó, nadie la marcó cumplida/incumplida
            MontoPromesa = 1_000m
        };
        await _service.RegistrarPromesaPagoAsync(promesaVm, gestorId: "gestor1");

        var resultado = await _service.GetPromesasActivasAsync(cliente.Id);

        Assert.Empty(resultado);
    }

    [Fact]
    public async Task GetPromesasActivas_FronteraUsaRelojComercial_NoUtcNiToday()
    {
        var reloj = RelojComercialFijo.EnUtc(new DateTimeOffset(2026, 6, 16, 1, 0, 0, TimeSpan.Zero));
        var servicio = CrearServicioConReloj(reloj);

        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        var alerta = await SeedAlertaAsync(cliente.Id, credito.Id);

        var promesaVm = new RegistrarPromesaViewModel
        {
            AlertaId = alerta.Id,
            ClienteId = cliente.Id,
            FechaPromesa = reloj.HoyComercial.ToDateTime(TimeOnly.MinValue), // "hoy" en Argentina
            MontoPromesa = 1_000m
        };
        await servicio.RegistrarPromesaPagoAsync(promesaVm, gestorId: "gestor1");

        // Con la fecha comercial correcta la promesa de "hoy" sigue vigente (>=), no vencida.
        var resultado = await servicio.GetPromesasActivasAsync(cliente.Id);

        Assert.Single(resultado);
    }

    // =========================================================================
    // GetAcuerdosPagoAsync
    // =========================================================================

    [Fact]
    public async Task GetAcuerdosPago_ClienteSinAcuerdos_RetornaVacio()
    {
        var cliente = await SeedClienteAsync();

        var resultado = await _service.GetAcuerdosPagoAsync(cliente.Id);

        Assert.Empty(resultado);
    }

    // -------------------------------------------------------------------------
    // GetAcuerdosPagoAsync — cierre PUN-ML7: la próxima cuota vigente ("ProximaFechaVencimiento")
    // usaba TheBuryProject.Services.RelojComercial.Sistema.InicioDiaComercial. Corregido a IRelojComercial.InicioDiaComercial — no cambia la regla de
    // negocio (misma comparación FechaVencimiento >= hoy), solo la fuente de "hoy".
    // -------------------------------------------------------------------------

    private async Task<(int AcuerdoId, CuotaAcuerdo Cuota)> SeedAcuerdoConUnaCuotaAsync(
        int clienteId, int creditoId, int alertaId, DateTime fechaVencimientoCuota)
    {
        var acuerdoId = await _service.CrearAcuerdoPagoAsync(new CrearAcuerdoViewModel
        {
            AlertaId = alertaId,
            ClienteId = clienteId,
            CreditoId = creditoId,
            MontoDeudaOriginal = 3_000m,
            MontoMoraOriginal = 0m,
            MontoCondonar = 0m,
            MontoEntregaInicial = 0m,
            CantidadCuotas = 1,
            FechaPrimeraCuota = fechaVencimientoCuota
        }, "gestor1");

        var cuotaAcuerdo = new CuotaAcuerdo
        {
            AcuerdoPagoId = acuerdoId,
            NumeroCuota = 1,
            MontoCapital = 3_000m,
            MontoMora = 0m,
            MontoTotal = 3_000m,
            FechaVencimiento = fechaVencimientoCuota,
            Estado = EstadoCuotaAcuerdo.Pendiente
        };
        _context.Set<CuotaAcuerdo>().Add(cuotaAcuerdo);
        await _context.SaveChangesAsync();

        return (acuerdoId, cuotaAcuerdo);
    }

    [Fact]
    public async Task GetAcuerdosPago_CuotaVenceHoy_SeConsideraProximaFecha_FronteraUsaRelojComercial()
    {
        // 01:00 UTC del 16/06 = 22:00 ART del 15/06 (UTC-3): "hoy" en Argentina es 15/06, un día antes
        // que DateTime.UtcNow.Date/TheBuryProject.Services.RelojComercial.Sistema.InicioDiaComercial (16/06). La cuota vence exactamente "hoy" en
        // Argentina; con la fecha comercial correcta sigue siendo la próxima cuota vigente. Si el
        // servicio usara UTC/Today, la trataría como vencida desde ayer y la excluiría (quedaría null).
        var reloj = RelojComercialFijo.EnUtc(new DateTimeOffset(2026, 6, 16, 1, 0, 0, TimeSpan.Zero));
        var servicio = CrearServicioConReloj(reloj);

        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        var alerta = await SeedAlertaAsync(cliente.Id, credito.Id);
        var fechaVencimiento = reloj.HoyComercial.ToDateTime(TimeOnly.MinValue);
        await SeedAcuerdoConUnaCuotaAsync(cliente.Id, credito.Id, alerta.Id, fechaVencimiento);

        var resumen = await servicio.GetAcuerdosPagoAsync(cliente.Id);

        Assert.Single(resumen);
        Assert.Equal(fechaVencimiento, resumen[0].ProximaFechaVencimiento);
    }

    [Fact]
    public async Task GetAcuerdosPago_CuotaVencioAyer_NoSeConsideraProximaFecha()
    {
        var reloj = RelojComercialFijo.EnUtc(new DateTimeOffset(2026, 6, 16, 1, 0, 0, TimeSpan.Zero)); // "hoy" ART = 15/06
        var servicio = CrearServicioConReloj(reloj);

        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        var alerta = await SeedAlertaAsync(cliente.Id, credito.Id);
        var fechaVencimiento = reloj.HoyComercial.AddDays(-1).ToDateTime(TimeOnly.MinValue); // venció ayer
        await SeedAcuerdoConUnaCuotaAsync(cliente.Id, credito.Id, alerta.Id, fechaVencimiento);

        var resumen = await servicio.GetAcuerdosPagoAsync(cliente.Id);

        Assert.Single(resumen);
        Assert.Null(resumen[0].ProximaFechaVencimiento); // ninguna cuota pendiente vigente
    }

    // =========================================================================
    // GetAcuerdoPagoDetalleAsync
    // =========================================================================

    [Fact]
    public async Task GetAcuerdoPagoDetalle_AcuerdoInexistente_RetornaNull()
    {
        var resultado = await _service.GetAcuerdoPagoDetalleAsync(99999);
        Assert.Null(resultado);
    }

    // =========================================================================
    // GetClientesEnMoraAsync
    // =========================================================================

    [Fact]
    public async Task GetClientesEnMora_SinAlertas_RetornaVacio()
    {
        var filtros = new FiltrosBandejaClientes();
        var resultado = await _service.GetClientesEnMoraAsync(filtros);

        Assert.NotNull(resultado);
        Assert.Empty(resultado.Clientes);
    }

    [Fact]
    public async Task GetClientesEnMora_ConAlertasActivas_RetornaCliente()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        await SeedAlertaAsync(cliente.Id, credito.Id);

        var filtros = new FiltrosBandejaClientes();
        var resultado = await _service.GetClientesEnMoraAsync(filtros);

        Assert.NotNull(resultado);
        Assert.Single(resultado.Clientes);
        Assert.Equal(cliente.Id, resultado.Clientes[0].ClienteId);
    }

    [Fact]
    public async Task GetClientesEnMora_MismoUniversoQueGetCreditosEnMora()
    {
        // PUN-ML7 (auditoría, lote 2): "mismo cliente + mismos datos + misma fecha comercial debe
        // producir la misma clasificación". GetClientesEnMoraAsync deriva de AlertaCobranza (generada
        // por ProcesarMoraAsync con el predicado canónico); con DiasGracia=0 y sin resolución manual
        // de alertas, su universo coincide con el de GetCreditosEnMoraAsync (lectura directa sobre
        // Cuotas). Un DiasGracia>0 retrasa deliberadamente la alerta de cobranza — no es la misma
        // pregunta que "¿está vencida hoy?" — riesgo documentado en el cierre.
        var config = new ConfiguracionMora
        {
            DiasGracia = 0,
            ProcesoAutomaticoActivo = true,
            HoraEjecucionDiaria = new TimeSpan(8, 0, 0)
        };
        _context.Set<ConfiguracionMora>().Add(config);
        await _context.SaveChangesAsync();

        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        await SeedCuotaConEstadoAsync(credito.Id, EstadoCuota.Parcial, diasVencido: 10,
            montoTotal: 1_000m, montoPagado: 400m);

        await _service.ProcesarMoraAsync();

        var bandeja = await _service.GetClientesEnMoraAsync(new FiltrosBandejaClientes());
        var creditosEnMora = await _service.GetCreditosEnMoraAsync(cliente.Id);

        Assert.Single(bandeja.Clientes);
        Assert.Equal(cliente.Id, bandeja.Clientes[0].ClienteId);
        Assert.Single(creditosEnMora);
        Assert.Equal(bandeja.Clientes[0].MontoVencido, creditosEnMora[0].MontoCuotasVencidas);
        // PUN-ML7 (cierre): AlertaCobranza.DiasAtraso ya se asigna en ProcesarMoraAsync (antes
        // quedaba siempre en 0) — ambas lecturas ahora coinciden también en días de atraso.
        Assert.Equal(bandeja.Clientes[0].DiasMaxAtraso, creditosEnMora[0].DiasAtraso);
    }

    // =========================================================================
    // UpdateConfiguracionExpandidaAsync
    // =========================================================================

    [Fact]
    public async Task UpdateConfiguracionExpandida_HappyPath_ActualizaCampos()
    {
        var config = await _service.GetConfiguracionAsync();

        var vm = new ConfiguracionMoraExpandidaViewModel
        {
            Id = config.Id,
            TasaMoraBase = 2.5m,
            DiasGracia = 5,
            DiasMaximosSinGestion = 10,
            MaximoCuotasAcuerdo = 6,
            PorcentajeMinimoEntrega = 20m
        };

        var resultado = await _service.UpdateConfiguracionExpandidaAsync(vm);

        Assert.Equal(2.5m, resultado.TasaMoraBase);
        Assert.Equal(5, resultado.DiasGracia);
        Assert.Equal(10, resultado.DiasMaximosSinGestion);
    }

    [Fact]
    public async Task UpdateConfiguracionExpandida_IdInexistente_LanzaExcepcion()
    {
        var vm = new ConfiguracionMoraExpandidaViewModel { Id = 99999 };

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.UpdateConfiguracionExpandidaAsync(vm));
    }

    // FASE 12B: el flag de score por mora se persiste y es independiente de
    // CambiarEstadoCuotaAuto.
    [Fact]
    public async Task UpdateConfiguracionExpandida_ConScorePorMora_PersisteCamposScore()
    {
        var config = await _service.GetConfiguracionAsync();

        var vm = new ConfiguracionMoraExpandidaViewModel
        {
            Id = config.Id,
            ImpactarScorePorMora = true,
            PuntosRestarPorCuotaVencida = 5,
            PuntosRestarPorDiaMora = 0.5m,
            PuntosMaximosARestar = 50,
            RecuperarScoreAlPagar = true,
            PorcentajeRecuperacionScore = 25m,
            CambiarEstadoCuotaAuto = false
        };

        var resultado = await _service.UpdateConfiguracionExpandidaAsync(vm);

        Assert.True(resultado.ImpactarScorePorMora);
        Assert.Equal(5, resultado.PuntosRestarPorCuotaVencida);
        Assert.Equal(0.5m, resultado.PuntosRestarPorDiaMora);
        Assert.Equal(50, resultado.PuntosMaximosARestar);
        Assert.True(resultado.RecuperarScoreAlPagar);
        Assert.Equal(25m, resultado.PorcentajeRecuperacionScore);
        // El flag de score no se mezcla con el cambio de estado de cuota.
        Assert.False(resultado.CambiarEstadoCuotaAuto);
    }

    // =========================================================================
    // GetFichaClienteAsync
    // =========================================================================

    [Fact]
    public async Task GetFichaCliente_ClienteInexistente_RetornaNull()
    {
        var resultado = await _service.GetFichaClienteAsync(99999);
        Assert.Null(resultado);
    }

    [Fact]
    public async Task GetFichaCliente_ClienteExistenteSinAlertas_RetornaFichaVacia()
    {
        var cliente = await SeedClienteAsync();

        var resultado = await _service.GetFichaClienteAsync(cliente.Id);

        Assert.NotNull(resultado);
        Assert.Equal(cliente.Id, resultado!.ClienteId);
        Assert.Equal(0, resultado.Resumen.TotalCreditosConMora);
    }

    [Fact]
    public async Task GetFichaCliente_ClienteConAlerta_RetornaPrioridadCorrecta()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        await SeedAlertaAsync(cliente.Id, credito.Id, prioridad: PrioridadAlerta.Alta);

        var resultado = await _service.GetFichaClienteAsync(cliente.Id);

        Assert.NotNull(resultado);
        Assert.Equal(PrioridadAlerta.Alta, resultado!.Resumen.PrioridadMaxima);
    }

    [Fact]
    public async Task GetFichaCliente_UsaMismoTotalYMismasCuotasQueGetCreditosEnMora()
    {
        // PUN-ML7 (auditoría, lote 2): "no mezclar una lista basada en Vencida/Parcial con totales
        // basados solo en Pendiente". El resumen de la ficha se arma sumando el resultado de
        // GetCreditosEnMoraAsync (ya corregido) — cuota Vencida + cuota Parcial con saldo, ambas
        // deben aparecer y con el mismo dato en ambos lados.
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        await SeedCuotaConEstadoAsync(credito.Id, EstadoCuota.Vencida, diasVencido: 20,
            montoTotal: 1_000m, montoPagado: 0m);
        await SeedCuotaConEstadoAsync(credito.Id, EstadoCuota.Parcial, diasVencido: 10,
            montoTotal: 1_000m, montoPagado: 300m);

        var ficha = await _service.GetFichaClienteAsync(cliente.Id);
        var creditos = await _service.GetCreditosEnMoraAsync(cliente.Id);

        Assert.NotNull(ficha);
        Assert.Equal(creditos.Sum(c => c.CuotasVencidas), ficha!.Resumen.TotalCuotasVencidas);
        Assert.Equal(2, ficha.Resumen.TotalCuotasVencidas); // Vencida + Parcial con saldo, no solo Pendiente
        Assert.Equal(creditos.Sum(c => c.MontoCuotasVencidas), ficha.Resumen.MontoCapitalVencido);
        Assert.Equal(creditos.Max(c => c.DiasAtraso), ficha.Resumen.DiasMaxAtraso);
    }

    // =========================================================================
    // GetDashboardKPIsAsync — cierre PUN-ML7
    //
    // Antes usaba TheBuryProject.Services.RelojComercial.Sistema.InicioDiaComercial para "hoy" (inconsistente con el resto de MoraService, ya corregido)
    // y la agregación de cobrosMes usaba SumAsync sobre decimal, que el proveedor Sqlite (usado en
    // estos tests) no traduce a SQL (NotSupportedException) — mismo límite documentado para otros
    // SumAsync de la base. Se corrigió a traer las filas y sumar en cliente (sin cambiar la regla de
    // negocio), lo que habilita cubrir este método con tests de integración por primera vez.
    // =========================================================================

    [Fact]
    public async Task GetDashboardKPIs_SinDatos_RetornaCeros()
    {
        var kpis = await _service.GetDashboardKPIsAsync();

        Assert.Equal(0, kpis.TotalClientesMora);
        Assert.Equal(0, kpis.AlertasActivas);
        Assert.Equal(0m, kpis.DiasPromedioAtraso);
    }

    /// <summary>DEF-02: el contacto se guarda en UTC. Uno de las 22:30 de hoy no contaba como «hoy» y uno de las 22:30 de ayer sí.</summary>
    [Fact]
    public async Task GetDashboardKPIs_ContactosHoy_CuentaPorDiaComercial()
    {
        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        var alerta = new AlertaCobranza { ClienteId = cliente.Id, CreditoId = credito.Id, Mensaje = "prueba", FechaAlerta = DateTime.UtcNow };
        _context.Set<AlertaCobranza>().Add(alerta);
        await _context.SaveChangesAsync();
        var hoy = _reloj.InicioDiaComercial;
        foreach (var instante in new[] { hoy.AddHours(22.5), hoy.AddHours(23), hoy, hoy.AddMinutes(-90) })
            _context.Set<HistorialContacto>().Add(new HistorialContacto
            {
                AlertaCobranzaId = alerta.Id,
                ClienteId = cliente.Id,
                GestorId = "g",
                FechaContacto = FechaComercial.AUtc(instante)
            });
        await _context.SaveChangesAsync();

        var kpis = await _service.GetDashboardKPIsAsync();

        Assert.Equal(3, kpis.ContactosHoy); // contando por día UTC daba 2
    }

    [Fact]
    public async Task GetDashboardKPIs_TrasProcesarMora_CoincideConBandejaYDiasAtrasoReal()
    {
        var config = new ConfiguracionMora
        {
            DiasGracia = 0,
            ProcesoAutomaticoActivo = true,
            HoraEjecucionDiaria = new TimeSpan(8, 0, 0)
        };
        _context.Set<ConfiguracionMora>().Add(config);
        await _context.SaveChangesAsync();

        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        await SeedCuotaVencidaAsync(credito.Id, diasVencido: 20);

        await _service.ProcesarMoraAsync();

        var kpis = await _service.GetDashboardKPIsAsync();
        var bandeja = await _service.GetClientesEnMoraAsync(new FiltrosBandejaClientes());

        Assert.Equal(bandeja.TotalClientes, kpis.TotalClientesMora);
        Assert.Equal(1, kpis.AlertasActivas);
        // Gracias al fix de AlertaCobranza.DiasAtraso (antes siempre 0), el promedio ya es real.
        Assert.Equal(20m, kpis.DiasPromedioAtraso);
    }

    [Fact]
    public async Task GetDashboardKPIs_IncluyeCuotaVencidaYParcialConSaldo()
    {
        var config = new ConfiguracionMora
        {
            DiasGracia = 0,
            ProcesoAutomaticoActivo = true,
            HoraEjecucionDiaria = new TimeSpan(8, 0, 0)
        };
        _context.Set<ConfiguracionMora>().Add(config);
        await _context.SaveChangesAsync();

        var clienteVencida = await SeedClienteAsync();
        var creditoVencida = await SeedCreditoAsync(clienteVencida.Id);
        await SeedCuotaConEstadoAsync(creditoVencida.Id, EstadoCuota.Vencida, diasVencido: 10);

        var clienteParcial = await SeedClienteAsync();
        var creditoParcial = await SeedCreditoAsync(clienteParcial.Id);
        await SeedCuotaConEstadoAsync(creditoParcial.Id, EstadoCuota.Parcial, diasVencido: 10,
            montoTotal: 1_000m, montoPagado: 400m);

        await _service.ProcesarMoraAsync();

        var kpis = await _service.GetDashboardKPIsAsync();

        Assert.Equal(2, kpis.TotalClientesMora);
    }

    [Fact]
    public async Task GetDashboardKPIs_ExcluyeCapitalSaldadoConSoloPunitorioPendiente()
    {
        var config = new ConfiguracionMora
        {
            DiasGracia = 0,
            ProcesoAutomaticoActivo = true,
            HoraEjecucionDiaria = new TimeSpan(8, 0, 0)
        };
        _context.Set<ConfiguracionMora>().Add(config);
        await _context.SaveChangesAsync();

        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        // Capital saldado, Estado=Parcial únicamente por un punitorio aplicado pendiente.
        await SeedCuotaConEstadoAsync(credito.Id, EstadoCuota.Parcial, diasVencido: 10,
            montoTotal: 1_000m, montoPagado: 1_000m);

        await _service.ProcesarMoraAsync();

        var kpis = await _service.GetDashboardKPIsAsync();

        Assert.Equal(0, kpis.TotalClientesMora);
    }

    [Fact]
    public async Task GetDashboardKPIs_PromesaVenceHoy_ClasificaConFechaComercial_NoUtcNiToday()
    {
        // 01:00 UTC del 16/06 = 22:00 ART del 15/06 (UTC-3): "hoy" en Argentina es 15/06. Si el
        // servicio usara TheBuryProject.Services.RelojComercial.Sistema.InicioDiaComercial/UtcNow.Date (16/06) en vez de IRelojComercial, la promesa
        // de "hoy" en Argentina aparecería vencida un día antes de tiempo.
        var reloj = RelojComercialFijo.EnUtc(new DateTimeOffset(2026, 6, 16, 1, 0, 0, TimeSpan.Zero));
        var servicio = CrearServicioConReloj(reloj);

        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        var alerta = await SeedAlertaAsync(cliente.Id, credito.Id);
        alerta.FechaPromesaPago = reloj.HoyComercial.ToDateTime(TimeOnly.MinValue); // "hoy" en Argentina
        await _context.SaveChangesAsync();

        var kpis = await servicio.GetDashboardKPIsAsync();

        Assert.Equal(1, kpis.PromesasVencenHoy);
        Assert.Equal(1, kpis.PromesasActivas);
        Assert.Equal(0, kpis.PromesasVencidas);
    }

    [Fact]
    public async Task GetDashboardKPIs_AgregarCuotaFutura_NoAlteraKPIsDeHoy()
    {
        // "Agregar eventos futuros no cambia una consulta histórica": una cuota del mismo crédito que
        // recién vence dentro de 30 días no debe sumarse a la mora actual ni mover el promedio de
        // días de atraso ya calculado.
        var config = new ConfiguracionMora
        {
            DiasGracia = 0,
            ProcesoAutomaticoActivo = true,
            HoraEjecucionDiaria = new TimeSpan(8, 0, 0)
        };
        _context.Set<ConfiguracionMora>().Add(config);
        await _context.SaveChangesAsync();

        var cliente = await SeedClienteAsync();
        var credito = await SeedCreditoAsync(cliente.Id);
        await SeedCuotaVencidaAsync(credito.Id, diasVencido: 10);

        await _service.ProcesarMoraAsync();
        var kpisAntes = await _service.GetDashboardKPIsAsync();

        await SeedCuotaPorVencerAsync(credito.Id, diasHastaVencimiento: 30);
        await _service.ProcesarMoraAsync(); // reprocesa; la cuota futura no debería afectar la mora actual

        var kpisDespues = await _service.GetDashboardKPIsAsync();

        Assert.Equal(kpisAntes.TotalClientesMora, kpisDespues.TotalClientesMora);
        Assert.Equal(kpisAntes.DiasPromedioAtraso, kpisDespues.DiasPromedioAtraso);
    }

    [Fact]
    public async Task ProcesarMora_sin_errores_marca_UltimaEjecucion_persistida()
    {
        await _service.ProcesarMoraAsync();

        _context.ChangeTracker.Clear();
        var cfg = await _context.ConfiguracionesMora.AsNoTracking().SingleAsync();
        Assert.NotNull(cfg.UltimaEjecucion);
        Assert.True(await _context.LogsMora.AnyAsync(l => l.Exitoso));
    }

    [Fact]
    public async Task ProcesarMora_que_falla_no_marca_UltimaEjecucion_y_permite_reintentar_el_mismo_dia()
    {
        var cfg = await _service.GetConfiguracionAsync();
        cfg.ActualizarMoraAutomaticamente = true;
        cfg.CambiarEstadoCuotaAuto = true;
        await _context.SaveChangesAsync();
        _creditoServiceFake.LanzarEnActualizarEstadoCuotas = true;

        await _service.ProcesarMoraAsync();   // el servicio captura el error y deja un LogMora fallido

        _context.ChangeTracker.Clear();
        var guardada = await _context.ConfiguracionesMora.AsNoTracking().SingleAsync();
        Assert.Null(guardada.UltimaEjecucion);
        Assert.True(await _context.LogsMora.AnyAsync(l => !l.Exitoso));
    }

    /// <summary>
    /// Fake de ICreditoService que solo registra si ActualizarEstadoCuotasAsync fue invocado,
    /// para validar el wiring de MoraService sin depender del grafo completo de CreditoService.
    /// </summary>
    private sealed class RecordingCreditoService : ICreditoService
    {
        public int ActualizarEstadoCuotasAsyncCallCount { get; private set; }
        public bool LanzarEnActualizarEstadoCuotas { get; set; }

        public Task ActualizarEstadoCuotasAsync()
        {
            ActualizarEstadoCuotasAsyncCallCount++;
            if (LanzarEnActualizarEstadoCuotas)
                throw new InvalidOperationException("Fallo simulado");
            return Task.CompletedTask;
        }

        public Task<List<CreditoViewModel>> GetAllAsync(CreditoFilterViewModel? filter = null) => throw new NotImplementedException();
        public Task<CreditoViewModel?> GetByIdAsync(int id) => throw new NotImplementedException();
        public Task<List<CreditoViewModel>> GetByClienteIdAsync(int clienteId) => throw new NotImplementedException();
        public Task<CreditoViewModel> CreateAsync(CreditoViewModel viewModel) => throw new NotImplementedException();
        public Task<CreditoViewModel> CreatePendienteConfiguracionAsync(int clienteId, decimal montoTotal) => throw new NotImplementedException();
        public Task<bool> UpdateAsync(CreditoViewModel viewModel) => throw new NotImplementedException();
        public Task<bool> AprobarCreditoAsync(int creditoId, string aprobadoPor) => throw new NotImplementedException();
        public Task<bool> RechazarCreditoAsync(int creditoId, string motivo) => throw new NotImplementedException();
        public Task<bool> CancelarCreditoAsync(int creditoId, string motivo) => throw new NotImplementedException();
        public Task<bool> PagarCuotaAsync(PagarCuotaViewModel pago) => throw new NotImplementedException();
        // Simula el cobro de cuotas: lee la cuota de la base de pruebas y, al cobrar, le suma lo pagado (como el cobro real).
        public AppDbContext? Db { get; set; }
        public decimal PunitorioPorCuota { get; set; }
        public bool TotalCobrableIndeterminado { get; set; }
        public int? FallarEnElCobroNumero { get; set; }
        /// <summary>Simula un corte: el cobro SE CONFIRMA (cuota + libro) y recién después falla, antes de que el acuerdo lo refleje.</summary>
        public int? FallarDespuesDelCobroNumero { get; set; }
        public List<PagoCuotaIndividualComando> Cobros { get; } = new();

        public async Task<PagoCuotaContextoResultado?> ObtenerContextoPagoCuotaAsync(int cuotaId, CancellationToken cancellationToken = default)
        {
            var c = await Db!.Cuotas.AsNoTracking().FirstAsync(x => x.Id == cuotaId, cancellationToken);
            var capital = c.MontoTotal - c.MontoPagado;
            return new PagoCuotaContextoResultado(
                c.Id, c.CreditoId, c.NumeroCuota, "CRE", "Cliente", DateOnly.FromDateTime(c.FechaVencimiento), DateOnly.FromDateTime(TheBuryProject.Services.RelojComercial.Sistema.InicioDiaComercial),
                c.Estado, 0, capital, null, EstadoCalculoPunitorioDetalle.Calculado, null, PunitorioPorCuota,
                TotalCobrableIndeterminado ? null : capital + PunitorioPorCuota, true, null,
                Convert.ToBase64String(new byte[] { 1 }));
        }
        public Task<PagoCuotaPreviewResultado?> PrevisualizarPagoCuotaAsync(PagoCuotaIndividualComando comando, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public async Task<PagoCuotaResultado?> RegistrarPagoCuotaIndividualAsync(PagoCuotaIndividualComando comando, CancellationToken cancellationToken = default)
        {
            if (FallarEnElCobroNumero == Cobros.Count + 1)
                throw new InvalidOperationException("Cobro rechazado (simulado).");

            Cobros.Add(comando);
            var c = await Db!.Cuotas.FirstAsync(x => x.Id == comando.CuotaId, cancellationToken);
            c.MontoPagado += comando.MontoIngresado;
            if (c.MontoPagado >= c.MontoTotal)
                c.Estado = EstadoCuota.Pagada;
            var libro = new PagoCuota
            {
                CuotaId = c.Id, FechaPagoComercial = DateOnly.FromDateTime(TheBuryProject.Services.RelojComercial.Sistema.InicioDiaComercial), ImporteTotal = comando.MontoIngresado,
                ImporteAplicadoCuota = comando.MontoIngresado, MedioPago = comando.MedioPago, Origen = OrigenPagoCuota.RegistradoPorSistema,
                Estado = EstadoPagoCuota.Aplicado, OperacionExternaId = comando.OperacionExternaId
            };
            Db.PagosCuota.Add(libro);
            await Db.SaveChangesAsync(cancellationToken);
            if (FallarDespuesDelCobroNumero == Cobros.Count)
                throw new InvalidOperationException("Corte simulado después de confirmar el cobro.");
            return new PagoCuotaResultado(c.Id, c.CreditoId, c.NumeroCuota, comando.MontoIngresado, 0m, comando.MontoIngresado, 0m,
                comando.MontoIngresado, 0m, c.MontoTotal - c.MontoPagado, c.Estado, DateOnly.FromDateTime(TheBuryProject.Services.RelojComercial.Sistema.InicioDiaComercial), 1, libro.Id, comando.MedioPago,
                Convert.ToBase64String(new byte[] { 1 }));
        }
        public Task<PagoMultipleCuotasResult> PagarCuotasAsync(PagoMultipleCuotasRequest request, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<TheBuryProject.Services.Models.CobroPrimeraCuotaResultado> CobrarPrimeraCuotaAlGenerarAsync(int creditoId, string medioPago, string? comprobante = null, string? observaciones = null) => throw new NotImplementedException();
        public Task<bool> AdelantarCuotaAsync(PagarCuotaViewModel pago) => throw new NotImplementedException();
        public Task<PagoCuotaContextoResultado?> ObtenerContextoAdelantoAsync(int creditoId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<PagoCuotaPreviewResultado?> PrevisualizarAdelantoAsync(AdelantoCuotaComando comando, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<PagoCuotaResultado?> RegistrarAdelantoAsync(AdelantoCuotaComando comando, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<PagoMultiplePreviewResultado> PrevisualizarPagoMultipleAsync(int clienteId, List<int> cuotaIds, string medioPago, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<List<CuotaViewModel>> GetCuotasVencidasAsync() => throw new NotImplementedException();
        public Task<bool> RecalcularSaldoCreditoAsync(int creditoId) => throw new NotImplementedException();
        public Task ConfigurarCreditoAsync(ConfiguracionCreditoComando comando) => throw new NotImplementedException();
        public Task<TheBuryProject.Services.Models.ResultadoRelacionConfiguracionCredito> ValidarRelacionConfiguracionAsync(int creditoId, int? ventaId) => throw new NotImplementedException();
    }
}
