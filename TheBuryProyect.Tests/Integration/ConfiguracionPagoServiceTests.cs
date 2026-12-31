using AutoMapper;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Models;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Integration;

public class ConfiguracionPagoServiceTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly AppDbContext _context;
    private readonly ConfiguracionPagoService _service;

    public ConfiguracionPagoServiceTests()
    {
        _connection = new SqliteConnection($"DataSource={Guid.NewGuid():N};Mode=Memory;Cache=Shared");
        _connection.Open();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;

        _context = new AppDbContext(options);
        _context.Database.EnsureCreated();

        var mapper = new MapperConfiguration(
                cfg => cfg.AddProfile<MappingProfile>(),
                NullLoggerFactory.Instance)
            .CreateMapper();

        _service = new ConfiguracionPagoService(
            _context,
            mapper,
            NullLogger<ConfiguracionPagoService>.Instance);
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    [Fact]
    public async Task ObtenerAdminGlobal_IncluyeMediosTarjetasYPlanesActivosEInactivos()
    {
        var medio = await SeedConfigPago(TipoPago.TarjetaCredito);
        medio.Activo = false;

        var tarjetaActiva = new ConfiguracionTarjeta
        {
            ConfiguracionPagoId = medio.Id,
            NombreTarjeta = "Visa",
            TipoTarjeta = TipoTarjeta.Credito,
            Activa = true,
            PermiteCuotas = true,
            CantidadMaximaCuotas = 12,
            TipoCuota = TipoCuotaTarjeta.SinInteres
        };

        var tarjetaInactiva = new ConfiguracionTarjeta
        {
            ConfiguracionPagoId = medio.Id,
            NombreTarjeta = "Mastercard",
            TipoTarjeta = TipoTarjeta.Credito,
            Activa = false,
            PermiteCuotas = true,
            CantidadMaximaCuotas = 6,
            TipoCuota = TipoCuotaTarjeta.ConInteres,
            TasaInteresesMensual = 5m
        };

        _context.ConfiguracionesTarjeta.AddRange(tarjetaActiva, tarjetaInactiva);
        await _context.SaveChangesAsync();

        _context.ConfiguracionPagoPlanes.AddRange(
            new ConfiguracionPagoPlan
            {
                ConfiguracionPagoId = medio.Id,
                TipoPago = medio.TipoPago,
                CantidadCuotas = 3,
                Activo = true,
                AjustePorcentaje = 10m,
                Orden = 2
            },
            new ConfiguracionPagoPlan
            {
                ConfiguracionPagoId = medio.Id,
                ConfiguracionTarjetaId = tarjetaInactiva.Id,
                TipoPago = medio.TipoPago,
                CantidadCuotas = 6,
                Activo = false,
                AjustePorcentaje = -5m,
                Orden = 1
            });
        await _context.SaveChangesAsync();

        var resultado = await _service.ObtenerAdminGlobalAsync();

        var medioVm = Assert.Single(resultado.Medios);
        Assert.False(medioVm.Activo);
        Assert.Contains(medioVm.Tarjetas, t => t.Id == tarjetaActiva.Id && t.Activa);
        Assert.Contains(medioVm.Tarjetas, t => t.Id == tarjetaInactiva.Id && !t.Activa);
        Assert.Equal(new[] { 6, 3 }, medioVm.Planes.Select(p => p.CantidadCuotas).ToArray());
        Assert.Contains(medioVm.Planes, p => p.ConfiguracionTarjetaId == tarjetaInactiva.Id && !p.Activo);
        Assert.Equal(3, resultado.TotalInactivos);
    }

    // -------------------------------------------------------------------------
    // Helpers
    // -------------------------------------------------------------------------

    private async Task<Cliente> SeedCliente(
        decimal? tasaPersonalizada = null,
        decimal? gastosPersonalizados = null,
        int? cuotasMaxPersonalizadas = null,
        decimal? montoMinimo = null,
        decimal? montoMaximo = null,
        int? perfilPreferidoId = null)
    {
        var cliente = new Cliente
        {
            Nombre = "Test",
            Apellido = "Cliente",
            TipoDocumento = "DNI",
            NumeroDocumento = Guid.NewGuid().ToString("N")[..10],
            Telefono = "1234567890",
            Domicilio = "Calle 123",
            TasaInteresMensualPersonalizada = tasaPersonalizada,
            GastosAdministrativosPersonalizados = gastosPersonalizados,
            CuotasMaximasPersonalizadas = cuotasMaxPersonalizadas,
            MontoMinimoPersonalizado = montoMinimo,
            MontoMaximoPersonalizado = montoMaximo,
            PerfilCreditoPreferidoId = perfilPreferidoId
        };
        _context.Clientes.Add(cliente);
        await _context.SaveChangesAsync();
        return cliente;
    }

    private async Task<PerfilCredito> SeedPerfil(
        decimal tasaMensual = 5m,
        decimal gastos = 100m,
        int minCuotas = 3,
        int maxCuotas = 18)
    {
        var perfil = new PerfilCredito
        {
            Nombre = "TestPerfil",
            TasaMensual = tasaMensual,
            GastosAdministrativos = gastos,
            MinCuotas = minCuotas,
            MaxCuotas = maxCuotas,
            Activo = true
        };
        _context.PerfilesCredito.Add(perfil);
        await _context.SaveChangesAsync();
        return perfil;
    }

    private async Task<ConfiguracionPago> SeedConfigPago(
        TipoPago tipo,
        bool permiteDescuento = false,
        decimal? maxDescuento = null,
        bool tieneRecargo = false,
        decimal? porcentajeRecargo = null)
    {
        var config = new ConfiguracionPago
        {
            TipoPago = tipo,
            Nombre = tipo.ToString(),
            Activo = true,
            PermiteDescuento = permiteDescuento,
            PorcentajeDescuentoMaximo = maxDescuento,
            TieneRecargo = tieneRecargo,
            PorcentajeRecargo = porcentajeRecargo
        };
        _context.ConfiguracionesPago.Add(config);
        await _context.SaveChangesAsync();
        return config;
    }

    // =========================================================================
    // ObtenerPorcentajeAjusteUnPagoAsync (recargo del medio para cobros en un pago)
    // =========================================================================

    [Fact]
    public async Task AjusteUnPago_ConPlanGeneralUnaCuota_UsaAjusteDelPlan()
    {
        var medio = await SeedConfigPago(TipoPago.Transferencia, tieneRecargo: true, porcentajeRecargo: 1m);
        _context.ConfiguracionPagoPlanes.Add(new ConfiguracionPagoPlan
        {
            ConfiguracionPagoId = medio.Id,
            TipoPago = TipoPago.Transferencia,
            CantidadCuotas = 1,
            Activo = true,
            AjustePorcentaje = 3m,
            Orden = 1
        });
        await _context.SaveChangesAsync();

        var ajuste = await _service.ObtenerPorcentajeAjusteUnPagoAsync(TipoPago.Transferencia);

        Assert.Equal(3m, ajuste);
    }

    [Fact]
    public async Task AjusteUnPago_SinPlan_CaeAlRecargoGlobalDelMedio()
    {
        await SeedConfigPago(TipoPago.Transferencia, tieneRecargo: true, porcentajeRecargo: 2.5m);

        var ajuste = await _service.ObtenerPorcentajeAjusteUnPagoAsync(TipoPago.Transferencia);

        Assert.Equal(2.5m, ajuste);
    }

    [Fact]
    public async Task AjusteUnPago_SinConfiguracion_RetornaCero()
    {
        var ajuste = await _service.ObtenerPorcentajeAjusteUnPagoAsync(TipoPago.Efectivo);

        Assert.Equal(0m, ajuste);
    }

    [Fact]
    public async Task AplicaAjusteEnCobroCuotas_PorDefectoYSinConfiguracion_EsTrue()
    {
        Assert.True(await _service.AplicaAjusteEnCobroCuotasAsync(TipoPago.Efectivo));

        await SeedConfigPago(TipoPago.Transferencia);

        Assert.True(await _service.AplicaAjusteEnCobroCuotasAsync(TipoPago.Transferencia));
    }

    [Fact]
    public async Task EditarMedioPago_DesmarcarAjusteEnCobroCuotas_LoPersisteYLoLeeElServicio()
    {
        var medio = await SeedConfigPago(TipoPago.Efectivo);

        await _service.EditarMedioPagoAsync(medio.Id, new MedioPagoGlobalEditViewModel
        {
            Nombre = medio.Nombre,
            Activo = true,
            AplicaAjusteEnCobroCuotas = false
        });

        Assert.False(await _service.AplicaAjusteEnCobroCuotasAsync(TipoPago.Efectivo));

        await _service.EditarMedioPagoAsync(medio.Id, new MedioPagoGlobalEditViewModel
        {
            Nombre = medio.Nombre,
            Activo = true,
            AplicaAjusteEnCobroCuotas = true
        });

        Assert.True(await _service.AplicaAjusteEnCobroCuotasAsync(TipoPago.Efectivo));
    }

    // =========================================================================
    // ObtenerParametrosCreditoClienteAsync — cadena de prioridad
    // =========================================================================

    // -------------------------------------------------------------------------
    // 1. Cliente sin personalización y sin perfil → usa tasaGlobal, defaults hardcoded
    // -------------------------------------------------------------------------

    [Fact]
    public async Task ObtenerParametros_SinPersonalizacion_UsaTasaGlobal()
    {
        var cliente = await SeedCliente();

        var result = await _service.ObtenerParametrosCreditoClienteAsync(cliente.Id, tasaGlobal: 3.5m);

        Assert.Equal(3.5m, result.TasaMensual);
        Assert.Equal(FuenteConfiguracionCredito.Global, result.Fuente);
        Assert.False(result.TieneConfiguracionPersonalizada);
    }

    // -------------------------------------------------------------------------
    // 2. Cliente sin personalización → el cap de cuotas es el tope técnico.
    //    Micro-lote 4: la disponibilidad la deciden los planes activos, no un rango default.
    // -------------------------------------------------------------------------

    [Fact]
    public async Task ObtenerParametros_SinPersonalizacion_UsaTopeTecnico()
    {
        var cliente = await SeedCliente();

        var result = await _service.ObtenerParametrosCreditoClienteAsync(cliente.Id, tasaGlobal: 2m);

        // Sin cliente/perfil que fijen un máximo propio, el cap es el tope técnico (120), no un
        // rango legacy: las cantidades disponibles las deciden los planes globales activos.
        Assert.Equal(120, result.CuotasMaximas);
        Assert.Equal(1, result.CuotasMinimas);
    }

    [Fact]
    public async Task ObtenerParametros_RangoLegacyNoAfectaCuotas_SoloGastos()
    {
        var config = await SeedConfigPago(TipoPago.CreditoPersonal);
        config.GastosAdministrativosDefaultCreditoPersonal = 350m;
        config.MinCuotasDefaultCreditoPersonal = 2;   // columnas legacy inertes (Micro-lote 4):
        config.MaxCuotasDefaultCreditoPersonal = 36;  // ya no alimentan la disponibilidad de cuotas.
        await _context.SaveChangesAsync();
        var cliente = await SeedCliente();

        var result = await _service.ObtenerParametrosCreditoClienteAsync(cliente.Id, tasaGlobal: 2m);

        // Gastos SÍ se siguen leyendo del default; el rango legacy NO cambia el cap resuelto.
        Assert.Equal(350m, result.GastosAdministrativos);
        Assert.Equal(1, result.CuotasMinimas);
        Assert.Equal(120, result.CuotasMaximas);
    }

    // -------------------------------------------------------------------------
    // 3. Cliente con tasa personalizada → fuente PorCliente y el dato queda expuesto en
    // TasaPersonalizada/TieneTasaPersonalizada (informativo), pero ML2.1 (Fase 3) ya no lo usa
    // como autoridad del porcentaje resuelto.
    // -------------------------------------------------------------------------

    [Fact]
    public async Task ObtenerParametros_TasaPersonalizada_NoAlteraLaTasaResuelta()
    {
        var cliente = await SeedCliente(tasaPersonalizada: 8m);

        var result = await _service.ObtenerParametrosCreditoClienteAsync(cliente.Id, tasaGlobal: 3m);

        Assert.Equal(3m, result.TasaMensual);
        Assert.Equal(FuenteConfiguracionCredito.PorCliente, result.Fuente);
        Assert.True(result.TieneConfiguracionPersonalizada);
        Assert.True(result.TieneTasaPersonalizada);
        Assert.Equal(8m, result.TasaPersonalizada);
    }

    // -------------------------------------------------------------------------
    // 4. Cliente con gastos personalizados → usa gastos del cliente
    // -------------------------------------------------------------------------

    [Fact]
    public async Task ObtenerParametros_GastosPersonalizados_UsaGastosCliente()
    {
        var cliente = await SeedCliente(gastosPersonalizados: 250m);

        var result = await _service.ObtenerParametrosCreditoClienteAsync(cliente.Id, tasaGlobal: 3m);

        Assert.Equal(250m, result.GastosAdministrativos);
        Assert.Equal(FuenteConfiguracionCredito.PorCliente, result.Fuente);
    }

    // -------------------------------------------------------------------------
    // 5. Cliente con cuotas máximas personalizadas → usa cuotas del cliente
    // -------------------------------------------------------------------------

    [Fact]
    public async Task ObtenerParametros_CuotasMaxPersonalizadas_UsaCuotasCliente()
    {
        var cliente = await SeedCliente(cuotasMaxPersonalizadas: 12);

        var result = await _service.ObtenerParametrosCreditoClienteAsync(cliente.Id, tasaGlobal: 3m);

        Assert.Equal(12, result.CuotasMaximas);
        Assert.Equal(FuenteConfiguracionCredito.PorCliente, result.Fuente);
    }

    // -------------------------------------------------------------------------
    // 6. Cliente con perfil preferido → cuotas min/max SI vienen del perfil (no financiero); la
    // tasa NO (ML2.1 — Fase 3 del contrato congelado: el perfil no es autoridad del porcentaje).
    // -------------------------------------------------------------------------

    [Fact]
    public async Task ObtenerParametros_ConPerfil_SinPersonalizacion_NoUsaLaTasaDelPerfil()
    {
        // Un perfil no activa la ruta "personalizado" — la prioridad personalizado
        // requiere campos propios del cliente
        var perfil = await SeedPerfil(tasaMensual: 6m, minCuotas: 3, maxCuotas: 18);
        var cliente = await SeedCliente(perfilPreferidoId: perfil.Id);

        var result = await _service.ObtenerParametrosCreditoClienteAsync(cliente.Id, tasaGlobal: 3m);

        // Sin configuración personalizada → fuente Global. ML2.1: la tasa del perfil (6 %) queda
        // sin efecto sobre este campo informativo/legado; refleja la tasa global tal cual.
        Assert.Equal(FuenteConfiguracionCredito.Global, result.Fuente);
        Assert.Equal(3m, result.TasaMensual);
        // Pero cuotas mínimas/máximas (no financieras) SI vienen del perfil.
        Assert.Equal(3, result.CuotasMinimas);
        Assert.Equal(18, result.CuotasMaximas);
        Assert.Equal(100m, result.GastosAdministrativos);
        Assert.Equal(perfil.Id, result.PerfilPreferidoId);
        Assert.Equal("TestPerfil", result.PerfilPreferidoNombre);
    }

    // -------------------------------------------------------------------------
    // 7. Cliente con tasa personalizada y perfil → ML2.1: ni la personalizacion (9 %) ni el
    // perfil (6 %) alteran la tasa resuelta (Fase 3 del contrato congelado).
    // -------------------------------------------------------------------------

    [Fact]
    public async Task ObtenerParametros_TasaPersonalizadaYPerfil_NingunaAlteraLaTasaResuelta()
    {
        var perfil = await SeedPerfil(tasaMensual: 6m);
        var cliente = await SeedCliente(tasaPersonalizada: 9m, perfilPreferidoId: perfil.Id);

        var result = await _service.ObtenerParametrosCreditoClienteAsync(cliente.Id, tasaGlobal: 3m);

        Assert.Equal(3m, result.TasaMensual);
        Assert.Equal(FuenteConfiguracionCredito.PorCliente, result.Fuente);
    }

    // -------------------------------------------------------------------------
    // 8. Cliente con monto min/max personalizados — se exponen correctamente
    // -------------------------------------------------------------------------

    [Fact]
    public async Task ObtenerParametros_MontoPersonalizado_SeExpone()
    {
        var cliente = await SeedCliente(montoMinimo: 5000m, montoMaximo: 50000m);

        var result = await _service.ObtenerParametrosCreditoClienteAsync(cliente.Id, tasaGlobal: 3m);

        Assert.Equal(5000m, result.MontoMinimo);
        Assert.Equal(50000m, result.MontoMaximo);
    }

    // -------------------------------------------------------------------------
    // 9. Cliente inexistente → valores globales por defecto
    // -------------------------------------------------------------------------

    [Fact]
    public async Task ObtenerParametros_ClienteNoExiste_UsaGlobal()
    {
        var result = await _service.ObtenerParametrosCreditoClienteAsync(
            clienteId: 99999, tasaGlobal: 4m);

        Assert.Equal(4m, result.TasaMensual);
        Assert.Equal(FuenteConfiguracionCredito.Global, result.Fuente);
        Assert.False(result.TieneConfiguracionPersonalizada);
        // Micro-lote 4: sin cliente/perfil el cap es el tope técnico (120), no el rango legacy.
        Assert.Equal(120, result.CuotasMaximas);
        Assert.Equal(1, result.CuotasMinimas);
    }

    // -------------------------------------------------------------------------
    // ML2.1 — T5 (cerrado): Perfil no altera el porcentaje. Frente al MISMO escenario financiero
    // (misma tasa global, ningún dato propio del cliente), la única diferencia entre estos dos
    // clientes es tener o no un perfil preferido; el porcentaje resuelto no depende de esa
    // elección.
    // -------------------------------------------------------------------------

    [Fact]
    public async Task ObtenerParametros_MismoEscenario_ConYSinPerfilPreferido_DebeResolverElMismoPorcentaje()
    {
        var perfil = await SeedPerfil(tasaMensual: 6m);
        var clienteSinPerfil = await SeedCliente();
        var clienteConPerfil = await SeedCliente(perfilPreferidoId: perfil.Id);

        var resultSinPerfil = await _service.ObtenerParametrosCreditoClienteAsync(clienteSinPerfil.Id, tasaGlobal: 3m);
        var resultConPerfil = await _service.ObtenerParametrosCreditoClienteAsync(clienteConPerfil.Id, tasaGlobal: 3m);

        // Contrato congelado: mismo escenario (misma tasa global, sin config propia) ⇒ mismo
        // porcentaje, tenga o no el cliente un perfil preferido.
        Assert.Equal(3m, resultSinPerfil.TasaMensual);
        Assert.Equal(3m, resultConPerfil.TasaMensual);
        Assert.Equal(resultSinPerfil.TasaMensual, resultConPerfil.TasaMensual);
    }

    // =========================================================================
    // ValidarDescuento
    // =========================================================================

    // -------------------------------------------------------------------------
    // 10. Sin configuración para el tipo de pago → permite cualquier descuento
    // -------------------------------------------------------------------------

    [Fact]
    public async Task ValidarDescuento_SinConfig_Permite()
    {
        var result = await _service.ValidarDescuento(TipoPago.Efectivo, 50m);

        Assert.True(result);
    }

    // -------------------------------------------------------------------------
    // 11. Config sin descuento → solo permite descuento 0
    // -------------------------------------------------------------------------

    [Fact]
    public async Task ValidarDescuento_NoPermiteDescuento_SoloAceptaCero()
    {
        await SeedConfigPago(TipoPago.Efectivo, permiteDescuento: false);

        Assert.True(await _service.ValidarDescuento(TipoPago.Efectivo, 0m));
        Assert.False(await _service.ValidarDescuento(TipoPago.Efectivo, 1m));
    }

    // -------------------------------------------------------------------------
    // 12. Config con descuento máximo → rechaza si supera el límite
    // -------------------------------------------------------------------------

    [Fact]
    public async Task ValidarDescuento_ConMaximo_RechazaSiSupera()
    {
        await SeedConfigPago(TipoPago.Efectivo, permiteDescuento: true, maxDescuento: 10m);

        Assert.True(await _service.ValidarDescuento(TipoPago.Efectivo, 10m));
        Assert.False(await _service.ValidarDescuento(TipoPago.Efectivo, 10.01m));
    }

    // -------------------------------------------------------------------------
    // 13. Config con descuento permitido sin máximo → acepta cualquier valor
    // -------------------------------------------------------------------------

    [Fact]
    public async Task ValidarDescuento_PermitidoSinMaximo_AceptaCualquiera()
    {
        await SeedConfigPago(TipoPago.Efectivo, permiteDescuento: true, maxDescuento: null);

        Assert.True(await _service.ValidarDescuento(TipoPago.Efectivo, 99m));
    }

    // =========================================================================
    // CalcularRecargo
    // =========================================================================

    // -------------------------------------------------------------------------
    // 14. Sin configuración → recargo 0
    // -------------------------------------------------------------------------

    [Fact]
    public async Task CalcularRecargo_SinConfig_RetornaCero()
    {
        var result = await _service.CalcularRecargo(TipoPago.Efectivo, 1000m);

        Assert.Equal(0m, result);
    }

    // -------------------------------------------------------------------------
    // 15. Config sin recargo → recargo 0
    // -------------------------------------------------------------------------

    [Fact]
    public async Task CalcularRecargo_SinRecargo_RetornaCero()
    {
        await SeedConfigPago(TipoPago.Efectivo, tieneRecargo: false, porcentajeRecargo: 5m);

        var result = await _service.CalcularRecargo(TipoPago.Efectivo, 1000m);

        Assert.Equal(0m, result);
    }

    // -------------------------------------------------------------------------
    // 16. Config con recargo 10% sobre $2000 → $200
    // -------------------------------------------------------------------------

    [Fact]
    public async Task CalcularRecargo_ConRecargo_CalculaCorrectamente()
    {
        await SeedConfigPago(TipoPago.Efectivo, tieneRecargo: true, porcentajeRecargo: 10m);

        var result = await _service.CalcularRecargo(TipoPago.Efectivo, 2000m);

        Assert.Equal(200m, result);
    }

    // =========================================================================
    // ObtenerTasaInteresMensualCreditoPersonalAsync
    // =========================================================================

    // -------------------------------------------------------------------------
    // 17. Sin configuración existente → retorna null, NO crea registro en DB
    // -------------------------------------------------------------------------

    [Fact]
    public async Task ObtenerTasa_SinConfig_RetornaNull_SinCrearRegistro()
    {
        var result = await _service.ObtenerTasaInteresMensualCreditoPersonalAsync();

        Assert.Null(result);

        var enDb = await _context.ConfiguracionesPago
            .FirstOrDefaultAsync(c => c.TipoPago == TipoPago.CreditoPersonal);
        Assert.Null(enDb);
    }

    // -------------------------------------------------------------------------
    // 18. Con configuración con tasa NULL → retorna null
    // -------------------------------------------------------------------------

    [Fact]
    public async Task ObtenerTasa_TasaNull_RetornaNull()
    {
        _context.ConfiguracionesPago.Add(new ConfiguracionPago
        {
            TipoPago = TipoPago.CreditoPersonal,
            Nombre = "CreditoPersonal",
            Activo = true,
            TasaInteresMensualCreditoPersonal = null
        });
        await _context.SaveChangesAsync();

        var result = await _service.ObtenerTasaInteresMensualCreditoPersonalAsync();

        Assert.Null(result);
    }

    // -------------------------------------------------------------------------
    // 19. Con configuración con recargo 0 % explícito → retorna 0, NO null (Micro-lote 5:
    // un recargo total de 0 % es un valor configurado y válido, distinto de "no configurado").
    // -------------------------------------------------------------------------

    [Fact]
    public async Task ObtenerTasa_RecargoCeroExplicito_RetornaCero()
    {
        _context.ConfiguracionesPago.Add(new ConfiguracionPago
        {
            TipoPago = TipoPago.CreditoPersonal,
            Nombre = "CreditoPersonal",
            Activo = true,
            TasaInteresMensualCreditoPersonal = 0m
        });
        await _context.SaveChangesAsync();

        var result = await _service.ObtenerTasaInteresMensualCreditoPersonalAsync();

        Assert.NotNull(result);
        Assert.Equal(0m, result);
    }

    // -------------------------------------------------------------------------
    // 20. Con configuración con tasa válida → retorna tasa registrada
    // -------------------------------------------------------------------------

    [Fact]
    public async Task ObtenerTasa_TasaValida_RetornaTasa()
    {
        _context.ConfiguracionesPago.Add(new ConfiguracionPago
        {
            TipoPago = TipoPago.CreditoPersonal,
            Nombre = "CreditoPersonal",
            Activo = true,
            TasaInteresMensualCreditoPersonal = 7.5m
        });
        await _context.SaveChangesAsync();

        var result = await _service.ObtenerTasaInteresMensualCreditoPersonalAsync();

        Assert.Equal(7.5m, result);
    }

    // =========================================================================
    // GuardarCreditoPersonalAsync — batch update de perfiles
    // =========================================================================

    // -------------------------------------------------------------------------
    // 21. Actualiza defaults globales cuando existe ConfiguracionPago CreditoPersonal
    // -------------------------------------------------------------------------

    [Fact]
    public async Task GuardarCreditoPersonal_DefaultsGlobales_ActualizaConfigPago()
    {
        _context.ConfiguracionesPago.Add(new ConfiguracionPago
        {
            TipoPago = TipoPago.CreditoPersonal,
            Nombre = "CreditoPersonal",
            Activo = true,
            TasaInteresMensualCreditoPersonal = 3m
        });
        await _context.SaveChangesAsync();

        var config = new CreditoPersonalConfigViewModel
        {
            DefaultsGlobales = new DefaultsGlobalesViewModel
            {
                TasaMensual = 6m,
                GastosAdministrativos = 200m,
                MinCuotas = 2,
                MaxCuotas = 36
            }
        };

        await _service.GuardarCreditoPersonalAsync(config);

        var enDb = await _context.ConfiguracionesPago
            .FirstAsync(c => c.TipoPago == TipoPago.CreditoPersonal);
        Assert.Equal(6m, enDb.TasaInteresMensualCreditoPersonal);
        Assert.Equal(200m, enDb.GastosAdministrativosDefaultCreditoPersonal);
        // Micro-lote 4: el rango legacy Min/MaxCuotasDefaultCreditoPersonal ya NO se escribe.
        // Aunque el VM traiga MinCuotas=2/MaxCuotas=36, las columnas quedan como estaban (null).
        Assert.Null(enDb.MinCuotasDefaultCreditoPersonal);
        Assert.Null(enDb.MaxCuotasDefaultCreditoPersonal);
    }

    // -------------------------------------------------------------------------
    // 20. Actualiza perfil existente (batch load — un solo hit a BD por todos)
    // -------------------------------------------------------------------------

    [Fact]
    public async Task GuardarCreditoPersonal_PerfilExistente_ActualizaDatos()
    {
        var perfil = await SeedPerfil(tasaMensual: 5m, maxCuotas: 12);

        var config = new CreditoPersonalConfigViewModel
        {
            Perfiles = new List<PerfilCreditoViewModel>
            {
                new()
                {
                    Id = perfil.Id,
                    Nombre = perfil.Nombre,
                    TasaMensual = 9m,
                    GastosAdministrativos = 300m,
                    MinCuotas = 1,
                    MaxCuotas = 24,
                    Activo = true
                }
            }
        };

        await _service.GuardarCreditoPersonalAsync(config);

        var enDb = await _context.PerfilesCredito.FindAsync(perfil.Id);
        Assert.Equal(9m, enDb!.TasaMensual);
        Assert.Equal(24, enDb.MaxCuotas);
    }

    [Fact]
    public async Task GuardarCreditoPersonal_PerfilConIdCeroYNombreExistente_ActualizaEnVezDeDuplicar()
    {
        var perfil = await SeedPerfil(tasaMensual: 5m, maxCuotas: 12);

        var config = new CreditoPersonalConfigViewModel
        {
            Perfiles = new List<PerfilCreditoViewModel>
            {
                new()
                {
                    Id = 0,
                    Nombre = perfil.Nombre,
                    TasaMensual = 7m,
                    MinCuotas = 1,
                    MaxCuotas = 18,
                    Activo = true
                }
            }
        };

        await _service.GuardarCreditoPersonalAsync(config);

        var perfiles = await _context.PerfilesCredito.Where(p => p.Nombre == perfil.Nombre).ToListAsync();
        var unico = Assert.Single(perfiles);
        Assert.Equal(perfil.Id, unico.Id);
        Assert.Equal(7m, unico.TasaMensual);
        Assert.Equal(18, unico.MaxCuotas);
    }

    // -------------------------------------------------------------------------
    // 21. Crea perfil nuevo (Id == 0)
    // -------------------------------------------------------------------------

    [Fact]
    public async Task GuardarCreditoPersonal_PerfilNuevo_CreaRegistro()
    {
        var config = new CreditoPersonalConfigViewModel
        {
            Perfiles = new List<PerfilCreditoViewModel>
            {
                new()
                {
                    Id = 0,
                    Nombre = "Conservador",
                    TasaMensual = 4m,
                    GastosAdministrativos = 50m,
                    MinCuotas = 1,
                    MaxCuotas = 12,
                    Activo = true
                }
            }
        };

        await _service.GuardarCreditoPersonalAsync(config);

        var enDb = await _context.PerfilesCredito
            .FirstOrDefaultAsync(p => p.Nombre == "Conservador");
        Assert.NotNull(enDb);
        Assert.Equal(4m, enDb.TasaMensual);
    }

    // -------------------------------------------------------------------------
    // 22. Mezcla de nuevos y existentes — batch resuelve todo en una query
    // -------------------------------------------------------------------------

    [Fact]
    public async Task GuardarCreditoPersonal_MezclaNuevosYExistentes_TodosPersisten()
    {
        var perfilExistente = await SeedPerfil(tasaMensual: 5m);

        var config = new CreditoPersonalConfigViewModel
        {
            Perfiles = new List<PerfilCreditoViewModel>
            {
                new()
                {
                    Id = perfilExistente.Id,
                    Nombre = perfilExistente.Nombre,
                    TasaMensual = 7m,
                    GastosAdministrativos = 0m,
                    MinCuotas = 1,
                    MaxCuotas = 24,
                    Activo = true
                },
                new()
                {
                    Id = 0,
                    Nombre = "Riesgoso",
                    TasaMensual = 12m,
                    GastosAdministrativos = 500m,
                    MinCuotas = 1,
                    MaxCuotas = 6,
                    Activo = true
                }
            }
        };

        await _service.GuardarCreditoPersonalAsync(config);

        var totalPerfiles = await _context.PerfilesCredito.CountAsync(p => !p.IsDeleted);
        Assert.Equal(2, totalPerfiles);

        var actualizado = await _context.PerfilesCredito.FindAsync(perfilExistente.Id);
        Assert.Equal(7m, actualizado!.TasaMensual);

        var nuevo = await _context.PerfilesCredito
            .FirstOrDefaultAsync(p => p.Nombre == "Riesgoso");
        Assert.NotNull(nuevo);
    }

    // -------------------------------------------------------------------------
    // 23. ID inexistente en lista — se ignora sin lanzar excepción
    // -------------------------------------------------------------------------

    [Fact]
    public async Task GuardarCreditoPersonal_IdInexistente_SeIgnora()
    {
        var config = new CreditoPersonalConfigViewModel
        {
            Perfiles = new List<PerfilCreditoViewModel>
            {
                new()
                {
                    Id = 99999,
                    Nombre = "Fantasma",
                    TasaMensual = 5m,
                    GastosAdministrativos = 0m,
                    MinCuotas = 1,
                    MaxCuotas = 12,
                    Activo = true
                }
            }
        };

        // No debe lanzar excepción
        await _service.GuardarCreditoPersonalAsync(config);

        var count = await _context.PerfilesCredito.CountAsync();
        Assert.Equal(0, count);
    }

    // =========================================================================
    // GetAllAsync / GetByIdAsync / GetByTipoPagoAsync
    // =========================================================================

    [Fact]
    public async Task GetAll_SinConfigs_RetornaVacio()
    {
        var resultado = await _service.GetAllAsync();

        Assert.Empty(resultado);
    }

    [Fact]
    public async Task GetAll_ConConfigs_RetornaTodasActivas()
    {
        await SeedConfigPago(TipoPago.Efectivo);
        await SeedConfigPago(TipoPago.Transferencia);

        var resultado = await _service.GetAllAsync();

        Assert.True(resultado.Count >= 2);
    }

    [Fact]
    public async Task GetById_Existente_RetornaViewModel()
    {
        var config = await SeedConfigPago(TipoPago.Transferencia);

        var resultado = await _service.GetByIdAsync(config.Id);

        Assert.NotNull(resultado);
        Assert.Equal(config.Id, resultado!.Id);
        Assert.Equal(TipoPago.Transferencia, resultado.TipoPago);
    }

    [Fact]
    public async Task GetById_Inexistente_RetornaNull()
    {
        var resultado = await _service.GetByIdAsync(99999);

        Assert.Null(resultado);
    }

    [Fact]
    public async Task GetByTipoPago_Existente_RetornaViewModel()
    {
        await SeedConfigPago(TipoPago.Cheque, permiteDescuento: true);

        var resultado = await _service.GetByTipoPagoAsync(TipoPago.Cheque);

        Assert.NotNull(resultado);
        Assert.Equal(TipoPago.Cheque, resultado!.TipoPago);
        Assert.True(resultado.PermiteDescuento);
    }

    [Fact]
    public async Task GetByTipoPago_Inexistente_RetornaNull()
    {
        var resultado = await _service.GetByTipoPagoAsync(TipoPago.Cheque);

        Assert.Null(resultado);
    }

    // =========================================================================
    // CreateAsync / UpdateAsync / DeleteAsync
    // =========================================================================

    [Fact]
    public async Task Create_Persiste_RetornaViewModel()
    {
        var vm = new ConfiguracionPagoViewModel
        {
            TipoPago = TipoPago.Transferencia,
            Nombre = "Transferencia Bancaria",
            Activo = true,
            PermiteDescuento = true,
            PorcentajeDescuentoMaximo = 5m
        };

        var resultado = await _service.CreateAsync(vm);

        Assert.True(resultado.Id > 0);
        Assert.Equal(TipoPago.Transferencia, resultado.TipoPago);
        var enDb = await _context.ConfiguracionesPago.FindAsync(resultado.Id);
        Assert.NotNull(enDb);
    }

    [Fact]
    public async Task Create_TipoPagoTarjetaHistorico_RechazaConfiguracionNueva()
    {
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.CreateAsync(new ConfiguracionPagoViewModel
            {
                TipoPago = TipoPago.Tarjeta,
                Nombre = "Tarjeta",
                Activo = true
            }));

        Assert.Contains("ya no se usa", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(await _context.ConfiguracionesPago.ToListAsync());
    }

    [Fact]
    public async Task Update_Existente_ActualizaCampos()
    {
        var config = await SeedConfigPago(TipoPago.Efectivo, tieneRecargo: false);

        var vm = new ConfiguracionPagoViewModel
        {
            Id = config.Id,
            TipoPago = TipoPago.Efectivo,
            Nombre = "Efectivo Actualizado",
            Activo = true,
            TieneRecargo = true,
            PorcentajeRecargo = 3m
        };

        var resultado = await _service.UpdateAsync(config.Id, vm);

        Assert.NotNull(resultado);
        Assert.Equal("Efectivo Actualizado", resultado!.Nombre);
        Assert.True(resultado.TieneRecargo);
        Assert.Equal(3m, resultado.PorcentajeRecargo);
    }

    [Fact]
    public async Task Update_Inexistente_RetornaNull()
    {
        var vm = new ConfiguracionPagoViewModel
        {
            TipoPago = TipoPago.Efectivo,
            Nombre = "X",
            Activo = true
        };

        var resultado = await _service.UpdateAsync(99999, vm);

        Assert.Null(resultado);
    }

    [Fact]
    public async Task Delete_Existente_RetornaTrue_YSoftDelete()
    {
        var config = await SeedConfigPago(TipoPago.Efectivo);

        var resultado = await _service.DeleteAsync(config.Id);

        Assert.True(resultado);
        _context.ChangeTracker.Clear();
        var enDb = await _context.ConfiguracionesPago
            .IgnoreQueryFilters()
            .FirstAsync(c => c.Id == config.Id);
        Assert.True(enDb.IsDeleted);
    }

    [Fact]
    public async Task Delete_Inexistente_RetornaFalse()
    {
        var resultado = await _service.DeleteAsync(99999);

        Assert.False(resultado);
    }

    // =========================================================================
    // GetTarjetasActivasAsync / GetTarjetaByIdAsync
    // =========================================================================

    private async Task<ConfiguracionTarjeta> SeedTarjetaAsync(
        int configPagoId,
        bool activa = true,
        string? nombre = null,
        TipoTarjeta tipoTarjeta = TipoTarjeta.Credito,
        bool permiteCuotas = false,
        int? cantidadMaximaCuotas = null,
        TipoCuotaTarjeta? tipoCuota = null,
        decimal? tasaInteresesMensual = null,
        bool tieneRecargoDebito = false,
        decimal? porcentajeRecargoDebito = null)
    {
        var t = new ConfiguracionTarjeta
        {
            ConfiguracionPagoId = configPagoId,
            NombreTarjeta = nombre ?? "Visa-" + Guid.NewGuid().ToString("N")[..4],
            TipoTarjeta = tipoTarjeta,
            Activa = activa,
            PermiteCuotas = permiteCuotas,
            CantidadMaximaCuotas = cantidadMaximaCuotas,
            TipoCuota = tipoCuota,
            TasaInteresesMensual = tasaInteresesMensual,
            TieneRecargoDebito = tieneRecargoDebito,
            PorcentajeRecargoDebito = porcentajeRecargoDebito
        };
        _context.ConfiguracionesTarjeta.Add(t);
        await _context.SaveChangesAsync();
        return t;
    }

    [Fact]
    public async Task GetTarjetasActivas_SinTarjetas_RetornaVacio()
    {
        var resultado = await _service.GetTarjetasActivasAsync();

        Assert.Empty(resultado);
    }

    [Fact]
    public async Task GetTarjetasActivas_FiltroActiva_ExcluyeInactivas()
    {
        var config = await SeedConfigPago(TipoPago.Tarjeta);
        var activa = await SeedTarjetaAsync(config.Id, activa: true);
        var inactiva = await SeedTarjetaAsync(config.Id, activa: false);

        var resultado = await _service.GetTarjetasActivasAsync();

        Assert.Contains(resultado, t => t.Id == activa.Id);
        Assert.DoesNotContain(resultado, t => t.Id == inactiva.Id);
    }

    [Fact]
    public async Task GetTarjetasActivasParaVenta_FiltroActiva_ExcluyeInactivas()
    {
        var config = await SeedConfigPago(TipoPago.Tarjeta);
        var activa = await SeedTarjetaAsync(config.Id, activa: true);
        var inactiva = await SeedTarjetaAsync(config.Id, activa: false);

        var resultado = await _service.GetTarjetasActivasParaVentaAsync();

        Assert.Contains(resultado, t => t.Id == activa.Id);
        Assert.DoesNotContain(resultado, t => t.Id == inactiva.Id);
    }

    [Fact]
    public async Task GetTarjetasActivasParaVenta_DevuelveCamposEsperados()
    {
        var config = await SeedConfigPago(TipoPago.Tarjeta);
        var tarjeta = await SeedTarjetaAsync(
            config.Id,
            nombre: "Visa Venta",
            tipoTarjeta: TipoTarjeta.Credito,
            permiteCuotas: true,
            cantidadMaximaCuotas: 12,
            tipoCuota: TipoCuotaTarjeta.ConInteres,
            tasaInteresesMensual: 5.5m,
            tieneRecargoDebito: true,
            porcentajeRecargoDebito: 2.25m);

        var resultado = await _service.GetTarjetasActivasParaVentaAsync();

        var dto = Assert.Single(resultado);
        Assert.Equal(tarjeta.Id, dto.Id);
        Assert.Equal("Visa Venta", dto.Nombre);
        Assert.Equal(TipoTarjeta.Credito, dto.Tipo);
        Assert.True(dto.PermiteCuotas);
        Assert.Equal(12, dto.CantidadMaximaCuotas);
        Assert.Equal(TipoCuotaTarjeta.ConInteres, dto.TipoCuota);
        Assert.Equal(5.5m, dto.TasaInteres);
        Assert.True(dto.TieneRecargo);
        Assert.Equal(2.25m, dto.PorcentajeRecargo);
    }

    [Fact]
    public async Task GetTarjetasActivasParaVenta_MantieneOrdenPorTipoYNombre()
    {
        var config = await SeedConfigPago(TipoPago.Tarjeta);
        var creditoZ = await SeedTarjetaAsync(config.Id, nombre: "Zeta", tipoTarjeta: TipoTarjeta.Credito);
        var debitoA = await SeedTarjetaAsync(config.Id, nombre: "Alfa", tipoTarjeta: TipoTarjeta.Debito);
        var creditoA = await SeedTarjetaAsync(config.Id, nombre: "Alfa", tipoTarjeta: TipoTarjeta.Credito);

        var resultado = await _service.GetTarjetasActivasParaVentaAsync();

        Assert.Equal(new[] { debitoA.Id, creditoA.Id, creditoZ.Id }, resultado.Select(t => t.Id).ToArray());
    }

    [Fact]
    public async Task GetTarjetaById_Existente_RetornaViewModel()
    {
        var config = await SeedConfigPago(TipoPago.Tarjeta);
        var tarjeta = await SeedTarjetaAsync(config.Id);

        var resultado = await _service.GetTarjetaByIdAsync(tarjeta.Id);

        Assert.NotNull(resultado);
        Assert.Equal(tarjeta.Id, resultado!.Id);
    }

    [Fact]
    public async Task GetTarjetaById_Inexistente_RetornaNull()
    {
        var resultado = await _service.GetTarjetaByIdAsync(99999);

        Assert.Null(resultado);
    }

    // =========================================================================
    // GetPerfilesCreditoAsync / GetPerfilesCreditoActivosAsync
    // =========================================================================

    [Fact]
    public async Task GetPerfilesCredito_SinPerfiles_RetornaVacio()
    {
        var resultado = await _service.GetPerfilesCreditoAsync();

        Assert.Empty(resultado);
    }

    [Fact]
    public async Task GetPerfilesCredito_RetornaTodosNoEliminados()
    {
        var baseCount = (await _service.GetPerfilesCreditoAsync()).Count;
        var p1 = new PerfilCredito { Nombre = "Perfil-A", TasaMensual = 5m, GastosAdministrativos = 0m, MinCuotas = 1, MaxCuotas = 12, Activo = true };
        var p2 = new PerfilCredito { Nombre = "Perfil-B", TasaMensual = 7m, GastosAdministrativos = 0m, MinCuotas = 1, MaxCuotas = 24, Activo = true };
        _context.PerfilesCredito.AddRange(p1, p2);
        await _context.SaveChangesAsync();

        var resultado = await _service.GetPerfilesCreditoAsync();

        Assert.Equal(baseCount + 2, resultado.Count);
    }

    [Fact]
    public async Task GetPerfilesCreditoActivos_FiltraInactivos()
    {
        var activo = await SeedPerfil();
        var inactivo = new PerfilCredito
        {
            Nombre = "Inactivo", TasaMensual = 5m, GastosAdministrativos = 0m,
            MinCuotas = 1, MaxCuotas = 12, Activo = false
        };
        _context.PerfilesCredito.Add(inactivo);
        await _context.SaveChangesAsync();

        var resultado = await _service.GetPerfilesCreditoActivosAsync();

        Assert.Contains(resultado, p => p.Id == activo.Id);
        Assert.DoesNotContain(resultado, p => p.Id == inactivo.Id);
    }

    // =========================================================================
    // ResolverRangoCuotasAsync
    // =========================================================================

    [Fact]
    public async Task ResolverRangoCuotas_UsarPerfil_RetornaRangoDePerfil()
    {
        var perfil = await SeedPerfil(minCuotas: 3, maxCuotas: 18);

        var (min, max, desc, nombre) = await _service.ResolverRangoCuotasAsync(
            MetodoCalculoCredito.UsarPerfil, perfil.Id, null);

        Assert.Equal(3, min);
        Assert.Equal(18, max);
        Assert.Equal("TestPerfil", nombre);
    }

    [Fact]
    public async Task ResolverRangoCuotas_UsarCliente_RetornaRangoDeCliente()
    {
        var cliente = await SeedCliente(cuotasMaxPersonalizadas: 6);

        var (min, max, desc, nombre) = await _service.ResolverRangoCuotasAsync(
            MetodoCalculoCredito.UsarCliente, null, cliente.Id);

        Assert.True(max <= 6);
    }

    [Fact]
    public async Task ResolverRangoCuotas_Global_RetornaRangoActualBase()
    {
        var (min, max, desc, nombre) = await _service.ResolverRangoCuotasAsync(
            MetodoCalculoCredito.Global, null, null);

        // Micro-lote 4: sin planes activos el "rango" Global es el tope técnico (1..120), que solo
        // actúa como cap; la disponibilidad real la deciden los planes.
        Assert.Equal(1, min);
        Assert.Equal(120, max);
        Assert.Equal("Global", desc);
        Assert.Null(nombre);
    }

    [Fact]
    public async Task ResolverRangoCuotas_Global_RangoLegacyNoAfectaResultado()
    {
        var config = await SeedConfigPago(TipoPago.CreditoPersonal);
        config.MinCuotasDefaultCreditoPersonal = 2;   // columnas legacy inertes (Micro-lote 4):
        config.MaxCuotasDefaultCreditoPersonal = 36;  // no cambian el rango resuelto.
        await _context.SaveChangesAsync();

        var (min, max, desc, nombre) = await _service.ResolverRangoCuotasAsync(
            MetodoCalculoCredito.Global, null, null);

        // El rango legacy ya no se lee: el resultado es el tope técnico, no (2, 36).
        Assert.Equal(1, min);
        Assert.Equal(120, max);
        Assert.Equal("Global", desc);
        Assert.Null(nombre);
    }

    [Fact]
    public async Task ResolverRangoCuotas_Global_ConPlanesActivos_DerivaRangoDePlanes()
    {
        _context.ConfiguracionCreditoPersonalCuotas.AddRange(
            new ConfiguracionCreditoPersonalCuota { CantidadCuotas = 4, TasaMensual = 8m, Activo = true },
            new ConfiguracionCreditoPersonalCuota { CantidadCuotas = 6, TasaMensual = 10m, Activo = true },
            new ConfiguracionCreditoPersonalCuota { CantidadCuotas = 12, TasaMensual = 15m, Activo = false });
        await _context.SaveChangesAsync();

        var (min, max, desc, nombre) = await _service.ResolverRangoCuotasAsync(
            MetodoCalculoCredito.Global, null, null);

        Assert.Equal(4, min);
        Assert.Equal(6, max);
        Assert.Equal("Planes de cuotas", desc);
        Assert.Null(nombre);
    }

    // =========================================================================
    // ResolverPlanesCreditoPersonalAsync (planes por producto)
    // =========================================================================

    private async Task<Producto> SeedProductoSimple()
    {
        var producto = new Producto
        {
            Codigo = Guid.NewGuid().ToString("N")[..10],
            Nombre = "Producto test",
            Categoria = new Categoria { Nombre = $"Cat {Guid.NewGuid():N}", Codigo = Guid.NewGuid().ToString("N")[..10] },
            Marca = new Marca { Nombre = $"Marca {Guid.NewGuid():N}", Codigo = Guid.NewGuid().ToString("N")[..10] },
            PrecioCompra = 0m,
            PrecioVenta = 100m,
            PorcentajeIVA = 21m
        };
        _context.Productos.Add(producto);
        await _context.SaveChangesAsync();
        return producto;
    }

    private async Task SeedCuotasGlobales(params (int Cuotas, decimal Tasa)[] planes)
    {
        foreach (var (cuotas, tasa) in planes)
        {
            _context.ConfiguracionCreditoPersonalCuotas.Add(new ConfiguracionCreditoPersonalCuota
            {
                CantidadCuotas = cuotas,
                TasaMensual = tasa,
                Activo = true
            });
        }
        await _context.SaveChangesAsync();
    }

    private async Task SeedCuotasProducto(int productoId, params (int Cuotas, decimal Tasa)[] planes)
    {
        foreach (var (cuotas, tasa) in planes)
        {
            _context.ProductoCreditoPersonalCuotas.Add(new ProductoCreditoPersonalCuota
            {
                ProductoId = productoId,
                CantidadCuotas = cuotas,
                TasaMensual = tasa,
                Activo = true
            });
        }
        await _context.SaveChangesAsync();
    }

    [Fact]
    public async Task CuotasEfectivas_SinPlanesDeProducto_DevuelveGlobal()
    {
        await SeedCuotasGlobales((1, 5m), (6, 10m));
        var producto = await SeedProductoSimple();

        var efectivas = (await _service.ResolverPlanesCreditoPersonalAsync(new[] { producto.Id })).Planes;

        Assert.Equal(new[] { 1, 6 }, efectivas.Select(c => c.CantidadCuotas).ToArray());
        Assert.Equal(5m, efectivas.First(c => c.CantidadCuotas == 1).TasaMensual);
    }

    // ML2.1 — corrige la expectativa pre-ML2.1 ("el producto sobrescribe la global"): el producto
    // sigue decidiendo QUE cantidades ofrece (1 y 3, reemplazando 4/6 de la global), pero el
    // porcentaje de cada cantidad sale del plan global cuando existe (1 cuota: 5 %, no el 0 %
    // propio del producto) y es inválido (null) cuando no existe (3 cuotas: sin plan global
    // equivalente, no el 10 % propio del producto).
    [Fact]
    public async Task CuotasEfectivas_ProductoDecideCantidades_PeroElPlanGlobalSigueSiendoAutoridadDeLaTasa()
    {
        await SeedCuotasGlobales((1, 5m), (4, 8m), (6, 10m));
        var producto = await SeedProductoSimple();
        await SeedCuotasProducto(producto.Id, (1, 0m), (3, 10m));

        var efectivas = (await _service.ResolverPlanesCreditoPersonalAsync(new[] { producto.Id })).Planes;

        Assert.Equal(new[] { 1, 3 }, efectivas.Select(c => c.CantidadCuotas).ToArray());
        Assert.Equal(5m, efectivas.First(c => c.CantidadCuotas == 1).TasaMensual);
        Assert.Null(efectivas.First(c => c.CantidadCuotas == 3).TasaMensual);
    }

    // ML3 — renombrado (era "...HeredaTasaGlobalDeLaCuota"): no hay herencia ni fallback. El campo
    // TasaMensual del producto ya no es fuente de porcentaje bajo ningún valor (null o no): el
    // resultado siempre es el TasaMensual de la cuota global para esa cantidad, tal cual.
    [Fact]
    public async Task CuotasEfectivas_ProductoConTasaNull_TasaSaleDeLaCuotaGlobalNoDelProducto()
    {
        await SeedCuotasGlobales((6, 12m));
        var producto = await SeedProductoSimple();
        _context.ProductoCreditoPersonalCuotas.Add(new ProductoCreditoPersonalCuota
        {
            ProductoId = producto.Id,
            CantidadCuotas = 6,
            TasaMensual = null, // irrelevante para el porcentaje: el producto no es autoridad de tasa
            Activo = true
        });
        await _context.SaveChangesAsync();

        var efectivas = (await _service.ResolverPlanesCreditoPersonalAsync(new[] { producto.Id })).Planes;

        // La tasa resuelta es la de la cuota global (12 %), independientemente de lo que declare el
        // producto: no es "herencia" de un null, es que el producto nunca decide el porcentaje.
        Assert.Equal(12m, efectivas.First(c => c.CantidadCuotas == 6).TasaMensual);
    }

    [Fact]
    public async Task CuotasEfectivas_Multiproducto_IntersecaYAplicaTasaMasAlta()
    {
        await SeedCuotasGlobales((1, 5m), (6, 12m));
        var conPlanes = await SeedProductoSimple();
        var sinPlanes = await SeedProductoSimple();
        await SeedCuotasProducto(conPlanes.Id, (1, 2m), (3, 7m), (6, 9m));

        var efectivas = (await _service.ResolverPlanesCreditoPersonalAsync(
            new[] { conPlanes.Id, sinPlanes.Id })).Planes;

        // 3 cuotas queda afuera: el producto sin planes hereda global y global no la habilita.
        Assert.Equal(new[] { 1, 6 }, efectivas.Select(c => c.CantidadCuotas).ToArray());
        Assert.Equal(5m, efectivas.First(c => c.CantidadCuotas == 1).TasaMensual);
        Assert.Equal(12m, efectivas.First(c => c.CantidadCuotas == 6).TasaMensual);
    }

    [Fact]
    public async Task ResolverRangoCuotas_Manual_RetornaRangoActualAmplio()
    {
        var perfil = await SeedPerfil(minCuotas: 6, maxCuotas: 18);
        var cliente = await SeedCliente(cuotasMaxPersonalizadas: 9);

        var (min, max, desc, nombre) = await _service.ResolverRangoCuotasAsync(
            MetodoCalculoCredito.Manual, perfil.Id, cliente.Id);

        Assert.Equal(1, min);
        Assert.Equal(120, max);
        Assert.Equal("Manual", desc);
        Assert.Null(nombre);
    }

    // =========================================================================
    // ObtenerMaxCuotasSinInteresEfectivoAsync
    // =========================================================================

    private async Task<ConfiguracionTarjeta> SeedTarjetaSinInteres(int maxCuotas = 12)
    {
        var config = await SeedConfigPago(TipoPago.TarjetaCredito);
        var tarjeta = new ConfiguracionTarjeta
        {
            ConfiguracionPagoId = config.Id,
            NombreTarjeta = "Visa-Test",
            TipoTarjeta = TipoTarjeta.Credito,
            Activa = true,
            PermiteCuotas = true,
            CantidadMaximaCuotas = maxCuotas,
            TipoCuota = TipoCuotaTarjeta.SinInteres
        };
        _context.ConfiguracionesTarjeta.Add(tarjeta);
        await _context.SaveChangesAsync();
        return tarjeta;
    }

    private async Task<ConfiguracionTarjeta> SeedTarjetaConInteres(int maxCuotas = 12)
    {
        var config = await SeedConfigPago(TipoPago.TarjetaCredito);
        var tarjeta = new ConfiguracionTarjeta
        {
            ConfiguracionPagoId = config.Id,
            NombreTarjeta = "Visa-ConInteres-Test",
            TipoTarjeta = TipoTarjeta.Credito,
            Activa = true,
            PermiteCuotas = true,
            CantidadMaximaCuotas = maxCuotas,
            TipoCuota = TipoCuotaTarjeta.ConInteres,
            TasaInteresesMensual = 3m
        };
        _context.ConfiguracionesTarjeta.Add(tarjeta);
        await _context.SaveChangesAsync();
        return tarjeta;
    }

    private async Task<Producto> SeedProductoConMaxCuotas(int? maxCuotas)
    {
        var codigo = Guid.NewGuid().ToString("N")[..8];
        var cat = new Categoria { Codigo = codigo, Nombre = "Cat-" + codigo, Activo = true };
        var marca = new Marca { Codigo = codigo, Nombre = "Marca-" + codigo, Activo = true };
        _context.Categorias.Add(cat);
        _context.Marcas.Add(marca);
        await _context.SaveChangesAsync();

        var producto = new Producto
        {
            Codigo = Guid.NewGuid().ToString("N")[..8],
            Nombre = "Prod-Test",
            CategoriaId = cat.Id,
            MarcaId = marca.Id,
            PrecioCompra = 10m,
            PrecioVenta = 50m,
            PorcentajeIVA = 21m,
            Activo = true,
            MaxCuotasSinInteresPermitidas = maxCuotas
        };
        _context.Productos.Add(producto);
        await _context.SaveChangesAsync();
        return producto;
    }

    [Fact]
    public async Task MaxCuotasEfectivo_SinProductosRestringidos_DevuelveMaxTarjeta()
    {
        var tarjeta = await SeedTarjetaSinInteres(maxCuotas: 12);
        var prod = await SeedProductoConMaxCuotas(null);

        var resultado = await _service.ObtenerMaxCuotasSinInteresEfectivoAsync(tarjeta.Id, new[] { prod.Id });

        Assert.NotNull(resultado);
        Assert.Equal(12, resultado.MaxCuotas);
        Assert.False(resultado.LimitadoPorProducto);
    }

    [Fact]
    public async Task MaxCuotasEfectivo_ProductoMax6TarjetaMax12_Devuelve6()
    {
        var tarjeta = await SeedTarjetaSinInteres(maxCuotas: 12);
        var prod = await SeedProductoConMaxCuotas(6);

        var resultado = await _service.ObtenerMaxCuotasSinInteresEfectivoAsync(tarjeta.Id, new[] { prod.Id });

        Assert.NotNull(resultado);
        Assert.Equal(6, resultado.MaxCuotas);
        Assert.True(resultado.LimitadoPorProducto);
    }

    [Fact]
    public async Task MaxCuotasEfectivo_VariosProductos_DevuelveMinimoComun()
    {
        var tarjeta = await SeedTarjetaSinInteres(maxCuotas: 12);
        var prod6 = await SeedProductoConMaxCuotas(6);
        var prod3 = await SeedProductoConMaxCuotas(3);

        var resultado = await _service.ObtenerMaxCuotasSinInteresEfectivoAsync(
            tarjeta.Id, new[] { prod6.Id, prod3.Id });

        Assert.NotNull(resultado);
        Assert.Equal(3, resultado.MaxCuotas);
        Assert.True(resultado.LimitadoPorProducto);
    }

    [Fact]
    public async Task MaxCuotasEfectivo_ProductoNullSeIgnora()
    {
        var tarjeta = await SeedTarjetaSinInteres(maxCuotas: 12);
        var prodSinRestr = await SeedProductoConMaxCuotas(null);
        var prodConRestr = await SeedProductoConMaxCuotas(6);

        var resultado = await _service.ObtenerMaxCuotasSinInteresEfectivoAsync(
            tarjeta.Id, new[] { prodSinRestr.Id, prodConRestr.Id });

        Assert.NotNull(resultado);
        Assert.Equal(6, resultado.MaxCuotas);
        Assert.True(resultado.LimitadoPorProducto);
    }

    [Fact]
    public async Task MaxCuotasEfectivo_TarjetaMax3ProductoMax6_DevuelveTarjetaGana()
    {
        var tarjeta = await SeedTarjetaSinInteres(maxCuotas: 3);
        var prod = await SeedProductoConMaxCuotas(6);

        var resultado = await _service.ObtenerMaxCuotasSinInteresEfectivoAsync(tarjeta.Id, new[] { prod.Id });

        Assert.NotNull(resultado);
        Assert.Equal(3, resultado.MaxCuotas);
        Assert.False(resultado.LimitadoPorProducto);
    }

    [Fact]
    public async Task MaxCuotasEfectivo_TarjetaConInteres_DevuelveNull()
    {
        var tarjeta = await SeedTarjetaConInteres(maxCuotas: 12);
        var prod = await SeedProductoConMaxCuotas(6);

        var resultado = await _service.ObtenerMaxCuotasSinInteresEfectivoAsync(tarjeta.Id, new[] { prod.Id });

        Assert.Null(resultado);
    }

    [Fact]
    public async Task MaxCuotasEfectivo_TarjetaSinCantidadMaxima_DevuelveNull()
    {
        var config = await SeedConfigPago(TipoPago.TarjetaCredito);
        var tarjeta = new ConfiguracionTarjeta
        {
            ConfiguracionPagoId = config.Id,
            NombreTarjeta = "Visa-Sin-Max-Test",
            TipoTarjeta = TipoTarjeta.Credito,
            Activa = true,
            PermiteCuotas = true,
            CantidadMaximaCuotas = null,
            TipoCuota = TipoCuotaTarjeta.SinInteres
        };
        _context.ConfiguracionesTarjeta.Add(tarjeta);
        await _context.SaveChangesAsync();

        var prod = await SeedProductoConMaxCuotas(6);

        var resultado = await _service.ObtenerMaxCuotasSinInteresEfectivoAsync(tarjeta.Id, new[] { prod.Id });

        Assert.Null(resultado);
    }

    [Fact]
    public async Task MaxCuotasEfectivo_TarjetaInactiva_DevuelveNull()
    {
        var config = await SeedConfigPago(TipoPago.TarjetaCredito);
        var tarjeta = new ConfiguracionTarjeta
        {
            ConfiguracionPagoId = config.Id,
            NombreTarjeta = "Visa-Inactiva-Test",
            TipoTarjeta = TipoTarjeta.Credito,
            Activa = false,
            PermiteCuotas = true,
            CantidadMaximaCuotas = 12,
            TipoCuota = TipoCuotaTarjeta.SinInteres
        };
        _context.ConfiguracionesTarjeta.Add(tarjeta);
        await _context.SaveChangesAsync();

        var prod = await SeedProductoConMaxCuotas(6);

        var resultado = await _service.ObtenerMaxCuotasSinInteresEfectivoAsync(tarjeta.Id, new[] { prod.Id });

        Assert.Null(resultado);
    }

    [Fact]
    public async Task MaxCuotasEfectivo_ProductoMaxCero_ClampeaAMinimoUno()
    {
        var tarjeta = await SeedTarjetaSinInteres(maxCuotas: 12);
        var prod = await SeedProductoConMaxCuotas(0);

        var resultado = await _service.ObtenerMaxCuotasSinInteresEfectivoAsync(tarjeta.Id, new[] { prod.Id });

        Assert.NotNull(resultado);
        Assert.Equal(1, resultado.MaxCuotas);
        Assert.True(resultado.LimitadoPorProducto);
    }

    [Fact]
    public async Task MaxCuotasEfectivo_TarjetaInexistente_DevuelveNull()
    {
        var resultado = await _service.ObtenerMaxCuotasSinInteresEfectivoAsync(int.MaxValue, Array.Empty<int>());

        Assert.Null(resultado);
    }

    [Fact]
    public async Task MaxCuotasEfectivo_SinProductos_DevuelveMaxTarjeta()
    {
        var tarjeta = await SeedTarjetaSinInteres(maxCuotas: 9);

        var resultado = await _service.ObtenerMaxCuotasSinInteresEfectivoAsync(tarjeta.Id, Array.Empty<int>());

        Assert.NotNull(resultado);
        Assert.Equal(9, resultado.MaxCuotas);
        Assert.False(resultado.LimitadoPorProducto);
    }

    [Fact]
    public async Task MaxCuotasEfectivo_TarjetaMax1ProductoMax1_DevuelveMin1()
    {
        var tarjeta = await SeedTarjetaSinInteres(maxCuotas: 1);
        var prod = await SeedProductoConMaxCuotas(1);

        var resultado = await _service.ObtenerMaxCuotasSinInteresEfectivoAsync(tarjeta.Id, new[] { prod.Id });

        Assert.NotNull(resultado);
        Assert.Equal(1, resultado.MaxCuotas);
    }

    [Fact]
    public async Task MaxCuotasEfectivo_ProductoIdInexistente_SeIgnoraYUsaMaxTarjeta()
    {
        var tarjeta = await SeedTarjetaSinInteres(maxCuotas: 12);

        var resultado = await _service.ObtenerMaxCuotasSinInteresEfectivoAsync(
            tarjeta.Id, new[] { int.MaxValue });

        Assert.NotNull(resultado);
        Assert.Equal(12, resultado.MaxCuotas);
        Assert.False(resultado.LimitadoPorProducto);
    }
}
