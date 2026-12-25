using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Controllers;
using TheBuryProject.Models.DTOs;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;
using TheBuryProject.Services.Moneda;
using TheBuryProject.ViewModels;
using TheBuryProject.ViewModels.Requests;
using TheBuryProject.ViewModels.Responses;

namespace TheBuryProject.Tests.Unit;

public class CreditoControllerConfigurarVentaTests
{
    [Fact]
    public async Task ConfigurarVentaGet_ConservaMontoDesdeCreditoOSobrescribeConTotalVenta()
    {
        var creditoService = new RecordingCreditoService(CreditoBase(montoAprobado: 12_000m, montoSolicitado: 9_000m));
        var configService = ConfigService(tasaGlobal: 4m);
        var contratoService = new StubContratoVentaCreditoService(existeContrato: true, existePlantilla: true);

        var sinVenta = await CrearController(
            creditoService,
            configService,
            ventaService: new StubVentaService())
            .ConfigurarVenta(id: 10, ventaId: null);

        var modeloSinVenta = AssertViewModel(sinVenta);
        Assert.Equal(12_000m, modeloSinVenta.Monto);
        Assert.False(modeloSinVenta.ContratoGenerado);

        var conVenta = await CrearController(
            creditoService,
            configService,
            ventaService: new StubVentaService(totalVenta: 15_500m),
            contratoService: contratoService)
            .ConfigurarVenta(id: 10, ventaId: 99);

        var modeloConVenta = AssertViewModel(conVenta);
        Assert.Equal(15_500m, modeloConVenta.Monto);
        Assert.True(modeloConVenta.ContratoGenerado);
        Assert.True(modeloConVenta.PlantillaActivaDisponible);
    }

    [Fact]
    public async Task ConfigurarVentaGet_CreditoYaConfigurado_ReabreConAnticipoYGastosPersistidos()
    {
        // Total de la venta 15.500; plan guardado con anticipo 3.500 => monto financiado 12.000 y gastos 6.
        var credito = CreditoBase(montoAprobado: 12_000m, montoSolicitado: 12_000m);
        credito.Estado = EstadoCredito.Configurado;
        credito.GastosAdministrativos = 6m;

        var resultado = await CrearController(
            new RecordingCreditoService(credito),
            ConfigService(tasaGlobal: 4m),
            ventaService: new StubVentaService(totalVenta: 15_500m))
            .ConfigurarVenta(id: 10, ventaId: 99);

        var modelo = AssertViewModel(resultado);
        Assert.True(modelo.CreditoEstaConfigurado);
        Assert.Equal(3_500m, modelo.Anticipo);
        Assert.Equal(6m, modelo.GastosAdministrativos);
    }

    [Fact]
    public async Task ConfigurarVentaGet_ConservaClienteConfigPersonalizadaYPerfilesActivosTipados()
    {
        var configService = ConfigService(
            tasaGlobal: 6m,
            parametros: new ParametrosCreditoCliente
            {
                Fuente = FuenteConfiguracionCredito.PorCliente,
                TieneTasaPersonalizada = true,
                TasaPersonalizada = 7.5m,
                GastosPersonalizados = 125m,
                CuotasMinimas = 3,
                CuotasMaximas = 18,
                TasaMensual = 7.5m,
                GastosAdministrativos = 125m,
                TieneConfiguracionPersonalizada = true,
                PerfilPreferidoId = 2,
                PerfilPreferidoNombre = "Preferente",
                MontoMinimo = 1_000m,
                MontoMaximo = 90_000m
            },
            perfiles: new List<PerfilCreditoViewModel>
            {
                new() { Id = 2, Nombre = "Preferente", TasaMensual = 7.5m, GastosAdministrativos = 125m, MinCuotas = 3, MaxCuotas = 18 }
            });

        var controller = CrearController(new RecordingCreditoService(CreditoBase()), configService);

        var result = await controller.ConfigurarVenta(id: 10, ventaId: null);

        var model = AssertViewModel(result);
        var clienteConfig = model.ClienteConfigPersonalizada;
        Assert.True(clienteConfig.TieneConfiguracionCliente);
        Assert.True(clienteConfig.TieneTasaPersonalizada);
        Assert.Equal(7.5m, clienteConfig.TasaPersonalizada);
        Assert.Equal(18, clienteConfig.CuotasMaximas);
        Assert.Equal(6m, clienteConfig.TasaGlobal);
        Assert.Equal(2, clienteConfig.PerfilPreferidoId);
        Assert.Equal(120, clienteConfig.MaxCuotasBase);

        var perfil = Assert.Single(model.PerfilesActivos);
        Assert.Equal("Preferente", perfil.Nombre);
        Assert.Equal(7.5m, perfil.TasaMensual);
        Assert.Equal(125m, perfil.GastosAdministrativos);
    }

    // ML6 — Fase 3, test obligatorio: el GET no debe presentar ninguna tasa legacy (cliente,
    // perfil o global) como si fuera el porcentaje financiero; Método/Fuente quedan fijos en
    // Global, sin autoridad, sólo por compatibilidad de binding con el POST.
    [Fact]
    public async Task ConfigurarVentaGet_NoPrecargaTasaLegacyYFijaMetodoFuenteEnGlobal()
    {
        var configService = ConfigService(
            tasaGlobal: 6m,
            parametros: new ParametrosCreditoCliente
            {
                Fuente = FuenteConfiguracionCredito.PorCliente,
                TieneTasaPersonalizada = true,
                TasaPersonalizada = 7.5m,
                TasaMensual = 7.5m,
                GastosAdministrativos = 125m,
                TieneConfiguracionPersonalizada = true,
                PerfilPreferidoId = 2
            });
        var controller = CrearController(new RecordingCreditoService(CreditoBase()), configService);

        var result = await controller.ConfigurarVenta(id: 10, ventaId: null);

        var model = AssertViewModel(result);
        Assert.Null(model.TasaMensual);
        Assert.Equal(FuenteConfiguracionCredito.Global, model.FuenteConfiguracion);
        Assert.Equal(MetodoCalculoCredito.Global, model.MetodoCalculo);
        Assert.Null(model.PerfilCreditoSeleccionadoId);
    }

    [Fact]
    public async Task ConfigurarVentaPost_RechazaTasaGlobalAusente()
    {
        var controller = CrearController(
            new RecordingCreditoService(CreditoBase()),
            ConfigService(tasaGlobal: null));

        var result = await controller.ConfigurarVenta(ModeloPost(FuenteConfiguracionCredito.Global, MetodoCalculoCredito.Global));

        AssertViewWithModelError(result, controller, string.Empty, "tasa de inter");
    }

    [Fact]
    public async Task ConfigurarVentaPost_RechazaMetodoCalculoAusente()
    {
        var controller = CrearController(new RecordingCreditoService(CreditoBase()), ConfigService(tasaGlobal: 5m));
        var modelo = ModeloPost(FuenteConfiguracionCredito.Global, metodo: null);

        var result = await controller.ConfigurarVenta(modelo);

        AssertViewWithModelError(result, controller, nameof(modelo.MetodoCalculo), "Debe seleccionar");
    }

    [Fact]
    public async Task ConfigurarVentaPost_RechazaUsarClienteSinConfiguracionPersonalizada()
    {
        var controller = CrearController(
            new RecordingCreditoService(CreditoBase()),
            ConfigService(tasaGlobal: 5m, parametros: new ParametrosCreditoCliente
            {
                TieneConfiguracionPersonalizada = false,
                TasaMensual = 5m
            }));
        var modelo = ModeloPost(FuenteConfiguracionCredito.PorCliente, MetodoCalculoCredito.UsarCliente);

        var result = await controller.ConfigurarVenta(modelo);

        AssertViewWithModelError(result, controller, nameof(modelo.MetodoCalculo), "no tiene configuraci");
    }

    [Fact]
    public async Task ConfigurarVentaPost_RechazaTasaManualNegativa()
    {
        var controller = CrearController(new RecordingCreditoService(CreditoBase()), ConfigService(tasaGlobal: 5m));
        var modelo = ModeloPost(FuenteConfiguracionCredito.Manual, MetodoCalculoCredito.Manual);
        modelo.TasaMensual = -1m;

        var result = await controller.ConfigurarVenta(modelo);

        AssertViewWithModelError(result, controller, nameof(modelo.TasaMensual), "negativa");
    }

    // ML2.1: 0% sigue siendo un porcentaje valido y explicito — pero la autoridad es siempre el
    // plan, tambien en modo Manual. El plan de la cantidad elegida (6, la default de ModeloPost)
    // declara 0% explicito para que el resultado coincida con lo cargado por el operador porque
    // el plan tambien vale 0%, no porque Manual "gane".
    [Fact]
    public async Task ConfigurarVentaPost_AceptaTasaManualCero()
    {
        var creditoService = new RecordingCreditoService(CreditoBase());
        var controller = CrearController(
            creditoService,
            ConfigService(
                tasaGlobal: 5m,
                cuotas: new List<CuotaCreditoPersonalViewModel>
                {
                    new() { CantidadCuotas = 6, TasaMensual = 0m, Activo = true }
                }));
        var modelo = ModeloPost(FuenteConfiguracionCredito.Manual, MetodoCalculoCredito.Manual);
        modelo.TasaMensual = 0m;

        var result = await controller.ConfigurarVenta(modelo);

        Assert.IsType<RedirectToActionResult>(result);
        Assert.NotNull(creditoService.LastCommand);
        Assert.Equal(0m, creditoService.LastCommand!.TasaMensual);
    }

    // ML6 — Fase 5, test obligatorio: "Payload 99% + plan 8% => resultado 8%". El payload es el
    // peor caso posible (Manual/Manual, la única combinación con la que el service llegaría a
    // mirar modelo.TasaMensual): aun así el plan de la cantidad elegida manda siempre.
    [Fact]
    public async Task ConfigurarVentaPost_PayloadManipuladoConTasaDelPlan_IgnoraLaTasaEnviadaYUsaElPlan()
    {
        var creditoService = new RecordingCreditoService(CreditoBase());
        var controller = CrearController(
            creditoService,
            ConfigService(
                tasaGlobal: 5m,
                cuotas: new List<CuotaCreditoPersonalViewModel>
                {
                    new() { CantidadCuotas = 6, TasaMensual = 8m, Activo = true }
                }));
        var modelo = ModeloPost(FuenteConfiguracionCredito.Manual, MetodoCalculoCredito.Manual);
        modelo.TasaMensual = 99m; // el operador (o un DevTools) intenta pisar el 8% del plan

        var result = await controller.ConfigurarVenta(modelo);

        Assert.IsType<RedirectToActionResult>(result);
        Assert.NotNull(creditoService.LastCommand);
        Assert.NotEqual(99m, creditoService.LastCommand!.TasaMensual);
        Assert.Equal(8m, creditoService.LastCommand.TasaMensual);
    }

    // ML6 — test obligatorio: variar Manual/PorCliente/Perfil sin cambiar el plan da el mismo
    // resultado financiero — el método/fuente nunca deciden el porcentaje.
    [Theory]
    [InlineData(FuenteConfiguracionCredito.Global, MetodoCalculoCredito.Global)]
    [InlineData(FuenteConfiguracionCredito.Manual, MetodoCalculoCredito.Manual)]
    [InlineData(FuenteConfiguracionCredito.PorCliente, MetodoCalculoCredito.Global)]
    public async Task ConfigurarVentaPost_VariarMetodoFuenteSinCambiarPlan_ResultadoIdentico(
        FuenteConfiguracionCredito fuente, MetodoCalculoCredito metodo)
    {
        var creditoService = new RecordingCreditoService(CreditoBase());
        var controller = CrearController(
            creditoService,
            ConfigService(
                tasaGlobal: 5m,
                cuotas: new List<CuotaCreditoPersonalViewModel>
                {
                    new() { CantidadCuotas = 6, TasaMensual = 8m, Activo = true }
                }));
        var modelo = ModeloPost(fuente, metodo);
        modelo.TasaMensual = fuente == FuenteConfiguracionCredito.Manual ? 99m : modelo.TasaMensual;

        var result = await controller.ConfigurarVenta(modelo);

        Assert.IsType<RedirectToActionResult>(result);
        Assert.NotNull(creditoService.LastCommand);
        Assert.Equal(8m, creditoService.LastCommand!.TasaMensual);
    }

    [Fact]
    public async Task ConfigurarVentaPost_RechazaCuotasFueraDeRangoBase()
    {
        var controller = CrearController(
            new RecordingCreditoService(CreditoBase()),
            ConfigService(tasaGlobal: 5m, rango: (3, 12, "Global", null)));
        var modelo = ModeloPost(FuenteConfiguracionCredito.Global, MetodoCalculoCredito.Global);
        modelo.CantidadCuotas = 13;

        var result = await controller.ConfigurarVenta(modelo);

        AssertViewWithModelError(result, controller, nameof(modelo.CantidadCuotas), "entre 3 y 12");
    }

    [Fact]
    public async Task ConfigurarVentaPost_RechazaCuotasFueraDeRangoPorProducto()
    {
        var controller = CrearController(
            new RecordingCreditoService(CreditoBase()),
            ConfigService(tasaGlobal: 5m, rango: (1, 24, "Global", null)),
            ventaService: new StubVentaService(venta: VentaConProducto()),
            productoCreditoRestriccionService: new StubProductoCreditoRestriccionService(new ProductoCreditoRestriccionResultado
            {
                Permitido = true,
                MaxCuotasCredito = 6,
                ProductoIdsRestrictivos = new[] { 7 }
            }));
        var modelo = ModeloPost(FuenteConfiguracionCredito.Global, MetodoCalculoCredito.Global, ventaId: 99);
        modelo.CantidadCuotas = 7;

        var result = await controller.ConfigurarVenta(modelo);

        AssertViewWithModelError(result, controller, nameof(modelo.CantidadCuotas), "entre 1 y 6");
        Assert.Equal(24, modelo.MaxCuotasBase);
        Assert.Equal(6, modelo.MaxCuotasCreditoProducto);
        Assert.Equal(7, modelo.ProductoIdRestrictivo);
    }

    [Fact]
    public async Task ConfigurarVentaPost_RechazaProductoBloqueanteParaCreditoPersonal()
    {
        var controller = CrearController(
            new RecordingCreditoService(CreditoBase()),
            ConfigService(tasaGlobal: 5m),
            ventaService: new StubVentaService(venta: VentaConProducto()),
            productoCreditoRestriccionService: new StubProductoCreditoRestriccionService(new ProductoCreditoRestriccionResultado
            {
                Permitido = false,
                ProductoIdsBloqueantes = new[] { 7 }
            }));
        var modelo = ModeloPost(FuenteConfiguracionCredito.Global, MetodoCalculoCredito.Global, ventaId: 99);

        var result = await controller.ConfigurarVenta(modelo);

        AssertViewWithModelError(result, controller, nameof(modelo.CantidadCuotas), "bloquea el medio de pago");
        // Los productos impiden la operación: es conflicto, no un formulario mal completado.
        Assert.Equal(StatusCodes.Status409Conflict, controller.Response.StatusCode);
    }

    [Fact]
    public async Task ConfigurarVentaPost_RechazoPorDatosDelFormulario_Devuelve400()
    {
        var controller = CrearController(new RecordingCreditoService(CreditoBase()), ConfigService(tasaGlobal: 5m));
        var modelo = ModeloPost(FuenteConfiguracionCredito.Global, metodo: null);

        await controller.ConfigurarVenta(modelo);

        Assert.Equal(StatusCodes.Status400BadRequest, controller.Response.StatusCode);
    }

    [Fact]
    public async Task ConfigurarVentaPost_CuotasFueraDelRangoPorProducto_Devuelve409()
    {
        var controller = CrearController(
            new RecordingCreditoService(CreditoBase()),
            ConfigService(tasaGlobal: 5m, rango: (1, 24, "Global", null)),
            ventaService: new StubVentaService(venta: VentaConProducto()),
            productoCreditoRestriccionService: new StubProductoCreditoRestriccionService(new ProductoCreditoRestriccionResultado
            {
                Permitido = true,
                MaxCuotasCredito = 6,
                ProductoIdsRestrictivos = new[] { 7 }
            }));
        var modelo = ModeloPost(FuenteConfiguracionCredito.Global, MetodoCalculoCredito.Global, ventaId: 99);
        modelo.CantidadCuotas = 7;

        await controller.ConfigurarVenta(modelo);

        // El rango lo reduce el producto, no el método: la respuesta es conflicto.
        Assert.Equal(StatusCodes.Status409Conflict, controller.Response.StatusCode);
    }

    [Fact]
    public async Task ConfigurarVentaPost_ConProductoRestrictivo_ConservaSnapshotsDelComando()
    {
        var creditoService = new RecordingCreditoService(CreditoBase());
        var controller = CrearController(
            creditoService,
            ConfigService(tasaGlobal: 5m, rango: (1, 24, "Global", null)),
            ventaService: new StubVentaService(venta: VentaConProducto()),
            productoCreditoRestriccionService: new StubProductoCreditoRestriccionService(new ProductoCreditoRestriccionResultado
            {
                Permitido = true,
                MaxCuotasCredito = 6,
                ProductoIdsRestrictivos = new[] { 7 }
            }));
        var modelo = ModeloPost(FuenteConfiguracionCredito.Global, MetodoCalculoCredito.Global, ventaId: 99);
        modelo.CantidadCuotas = 6;

        var result = await controller.ConfigurarVenta(modelo);

        Assert.IsType<RedirectToActionResult>(result);
        Assert.NotNull(creditoService.LastCommand);
        Assert.Equal("Producto", creditoService.LastCommand!.FuenteRestriccionCuotasSnap);
        Assert.Equal(7, creditoService.LastCommand.ProductoIdRestrictivoSnap);
        Assert.Equal(24, creditoService.LastCommand.MaxCuotasBaseSnap);
        Assert.Equal(6, creditoService.LastCommand.CuotasMaxPermitidas);
    }

    [Fact]
    public async Task ConfigurarVentaPost_MontoManipuladoEnHidden_UsaTotalRealDeLaVenta()
    {
        // Tests obligatorios #1/#2: modelo.Monto llega desde el hidden #hdn-monto-venta, editable
        // en DevTools. Con venta asociada el crédito debe configurarse con el total real.
        var creditoService = new RecordingCreditoService(CreditoBase());
        var controller = CrearController(
            creditoService,
            ConfigService(tasaGlobal: 5m, rango: (1, 24, "Global", null)),
            ventaService: new StubVentaService(venta: VentaConProducto()));
        var modelo = ModeloPost(FuenteConfiguracionCredito.Global, MetodoCalculoCredito.Global, ventaId: 99);
        modelo.Monto = 999_999m;

        var result = await controller.ConfigurarVenta(modelo);

        Assert.IsType<RedirectToActionResult>(result);
        Assert.NotNull(creditoService.LastCommand);
        Assert.Equal(10_000m, creditoService.LastCommand!.Monto);
    }

    [Fact]
    public async Task ConfigurarVentaPost_AnticipoSuperaTotalRealDeLaVenta_Rechaza()
    {
        var controller = CrearController(
            new RecordingCreditoService(CreditoBase()),
            ConfigService(tasaGlobal: 5m, rango: (1, 24, "Global", null)),
            ventaService: new StubVentaService(venta: VentaConProducto()));
        var modelo = ModeloPost(FuenteConfiguracionCredito.Global, MetodoCalculoCredito.Global, ventaId: 99);
        modelo.Anticipo = 10_001m;

        var result = await controller.ConfigurarVenta(modelo);

        AssertViewWithModelError(result, controller, nameof(modelo.Anticipo), "anticipo no puede superar");
    }

    [Fact]
    public async Task ConfigurarVentaGet_BloqueaVentaPendienteAutorizacion()
    {
        var controller = CrearController(
            new RecordingCreditoService(CreditoBase()),
            ConfigService(tasaGlobal: 5m),
            ventaService: new StubVentaService(venta: VentaConEstadoAutorizacion(EstadoAutorizacionVenta.PendienteAutorizacion)));

        var result = await controller.ConfigurarVenta(id: 10, ventaId: 99);

        AssertRedirectAVentaDetails(result, 99);
        Assert.Equal("La venta requiere autorización antes de configurar el crédito.", controller.TempData["Error"]);
    }

    [Fact]
    public async Task ConfigurarVentaPost_BloqueaVentaPendienteAutorizacionYNoConfiguraCredito()
    {
        var creditoService = new RecordingCreditoService(CreditoBase());
        var controller = CrearController(
            creditoService,
            ConfigService(tasaGlobal: 5m),
            ventaService: new StubVentaService(venta: VentaConEstadoAutorizacion(EstadoAutorizacionVenta.PendienteAutorizacion)));
        var modelo = ModeloPost(FuenteConfiguracionCredito.Global, MetodoCalculoCredito.Global, ventaId: 99);

        var result = await controller.ConfigurarVenta(modelo);

        AssertRedirectAVentaDetails(result, 99);
        Assert.Null(creditoService.LastCommand);
        Assert.Equal("La venta requiere autorización antes de configurar el crédito.", controller.TempData["Error"]);
    }

    [Fact]
    public async Task ConfigurarVentaGet_BloqueaVentaPendienteAutorizacion_MuestraMotivoRealNoGenerico()
    {
        // VENTA-CREDITO-AUTORIZACION-MOTIVO-REAL-01: cuando la venta trae razones reales
        // persistidas (RazonesAutorizacionJson, lo que hace ValidacionVentaService en
        // producción) el mensaje de bloqueo debe citarlas, no quedarse en el texto genérico.
        var venta = VentaConEstadoAutorizacion(EstadoAutorizacionVenta.PendienteAutorizacion);
        venta.RazonesAutorizacionJson = System.Text.Json.JsonSerializer.Serialize(new List<RazonAutorizacion>
        {
            new()
            {
                Tipo = TipoRazonAutorizacion.MoraActiva,
                Descripcion = "Cliente en mora",
                DetalleAdicional = "50 días de mora"
            }
        });
        var controller = CrearController(
            new RecordingCreditoService(CreditoBase()),
            ConfigService(tasaGlobal: 5m),
            ventaService: new StubVentaService(venta: venta));

        var result = await controller.ConfigurarVenta(id: 10, ventaId: 99);

        AssertRedirectAVentaDetails(result, 99);
        var mensaje = Assert.IsType<string>(controller.TempData["Error"]);
        Assert.Contains("Mora activa", mensaje);
        Assert.Contains("Cliente en mora", mensaje);
        Assert.Contains("50 días de mora", mensaje);
    }

    [Fact]
    public async Task ConfigurarVentaPost_VentaAutorizadaPermiteConfigurarCredito()
    {
        var creditoService = new RecordingCreditoService(CreditoBase());
        var controller = CrearController(
            creditoService,
            ConfigService(tasaGlobal: 5m),
            ventaService: new StubVentaService(venta: VentaConEstadoAutorizacion(EstadoAutorizacionVenta.Autorizada)));
        var modelo = ModeloPost(FuenteConfiguracionCredito.Global, MetodoCalculoCredito.Global, ventaId: 99);

        var result = await controller.ConfigurarVenta(modelo);

        Assert.IsType<RedirectToActionResult>(result);
        Assert.NotNull(creditoService.LastCommand);
    }

    [Fact]
    public async Task ConfigurarVentaGet_VentaRechazadaBloqueaConfiguracion()
    {
        var controller = CrearController(
            new RecordingCreditoService(CreditoBase()),
            ConfigService(tasaGlobal: 5m),
            ventaService: new StubVentaService(venta: VentaConEstadoAutorizacion(EstadoAutorizacionVenta.Rechazada)));

        var result = await controller.ConfigurarVenta(id: 10, ventaId: 99);

        AssertRedirectAVentaDetails(result, 99);
        Assert.Equal("La venta requiere autorización antes de configurar el crédito.", controller.TempData["Error"]);
    }

    // PROMPT 90 — ConfigurarVenta: crédito, venta y cliente deben ser consistentes y la acción
    // exige creditos.configure (creditos.view es solo lectura).

    [Fact]
    public void ConfigurarVenta_GetYPost_RequierenPermisoCreditosConfigure()
    {
        var acciones = typeof(CreditoController).GetMethods()
            .Where(m => m.Name == nameof(CreditoController.ConfigurarVenta))
            .ToList();

        Assert.Equal(2, acciones.Count);
        foreach (var accion in acciones)
        {
            var permisos = accion
                .GetCustomAttributes(typeof(TheBuryProject.Filters.PermisoRequeridoAttribute), inherit: false)
                .Cast<TheBuryProject.Filters.PermisoRequeridoAttribute>()
                .ToList();

            Assert.Contains(permisos, p => p.Modulo == "creditos" && p.Accion == "configure");
        }
    }

    [Fact]
    public async Task ConfigurarVentaGet_VentaAjenaAlCredito_NoLeeTotalNiDevuelveFormulario()
    {
        var creditoService = new RecordingCreditoService(CreditoBase())
        {
            Relacion = ResultadoRelacionConfiguracionCredito.Invalida(
                TheBuryProject.Services.Exceptions.MotivoRechazoConfiguracionCreditoServicio.Conflicto,
                "La venta indicada no corresponde a este crédito.")
        };
        var controller = CrearController(creditoService, ConfigService(tasaGlobal: 4m),
            ventaService: new StubVentaService(totalVenta: 999_999m));

        var result = await controller.ConfigurarVenta(id: 10, ventaId: 77);

        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal("Index", redirect.ActionName);
        Assert.Equal((10, (int?)77), creditoService.UltimaRelacionConsultada);
        Assert.Contains("no corresponde", controller.TempData["Error"]!.ToString());
    }

    [Theory]
    [InlineData(TheBuryProject.Services.Exceptions.MotivoRechazoConfiguracionCreditoServicio.Conflicto, 409)]
    [InlineData(TheBuryProject.Services.Exceptions.MotivoRechazoConfiguracionCreditoServicio.NoEncontrado, 404)]
    public async Task ConfigurarVentaGetEmbebido_RelacionInvalida_DevuelveJsonConStatusDelMotivo(
        TheBuryProject.Services.Exceptions.MotivoRechazoConfiguracionCreditoServicio motivo, int status)
    {
        var creditoService = new RecordingCreditoService(CreditoBase())
        {
            Relacion = ResultadoRelacionConfiguracionCredito.Invalida(motivo, "rechazo")
        };
        var controller = CrearController(creditoService, ConfigService(tasaGlobal: 4m));

        var result = await controller.ConfigurarVenta(id: 10, ventaId: 77, embedded: true);

        Assert.IsType<JsonResult>(result);
        Assert.Equal(status, controller.Response.StatusCode);
    }

    [Fact]
    public async Task ConfigurarVentaPost_VentaOCreditoCruzados_NoConfiguraNada()
    {
        var creditoService = new RecordingCreditoService(CreditoBase())
        {
            Relacion = ResultadoRelacionConfiguracionCredito.Invalida(
                TheBuryProject.Services.Exceptions.MotivoRechazoConfiguracionCreditoServicio.Conflicto,
                "La venta indicada no corresponde a este crédito.")
        };
        var controller = CrearController(creditoService, ConfigService(tasaGlobal: 4m),
            ventaService: new StubVentaService(venta: VentaConProducto()));

        var result = await controller.ConfigurarVenta(ModeloPost(FuenteConfiguracionCredito.Global, MetodoCalculoCredito.Global, ventaId: 99));

        AssertViewWithModelError(result, controller, string.Empty, "no corresponde");
        Assert.Equal(StatusCodes.Status409Conflict, controller.Response.StatusCode);
        Assert.Null(creditoService.LastCommand);
    }

    [Fact]
    public async Task ConfigurarVentaPost_ClienteIdManipulado_SeReemplazaPorElDelCreditoPersistido()
    {
        // Falla temprano (sin tasa global) para poder inspeccionar el modelo devuelto.
        var controller = CrearController(new RecordingCreditoService(CreditoBase()), ConfigService(tasaGlobal: null));
        var modelo = ModeloPost(FuenteConfiguracionCredito.PorCliente, MetodoCalculoCredito.UsarCliente);
        modelo.ClienteId = 999;

        var result = await controller.ConfigurarVenta(modelo);

        Assert.Equal(20, AssertViewModel(result).ClienteId);
    }

    [Fact]
    public async Task ConfigurarVentaPost_ServicioRechazaPorEstadoConcurrente_Devuelve409SinExcepcion()
    {
        var creditoService = new RecordingCreditoService(CreditoBase())
        {
            ConfigurarThrows = new TheBuryProject.Services.Exceptions.ConfiguracionCreditoRechazadaException(
                TheBuryProject.Services.Exceptions.MotivoRechazoConfiguracionCreditoServicio.Conflicto,
                "El crédito no puede configurarse en estado Generado.")
        };
        var controller = CrearController(creditoService, ConfigService(tasaGlobal: 5m));

        var result = await controller.ConfigurarVenta(
            ModeloPost(FuenteConfiguracionCredito.Global, MetodoCalculoCredito.Global), embedded: true);

        Assert.IsType<JsonResult>(result);
        Assert.Equal(StatusCodes.Status409Conflict, controller.Response.StatusCode);
    }

    [Fact]
    public async Task ConfigurarVentaPost_ServicioRechazaPorDocumentosFirmadosSinPermiso_Devuelve403ConElMensaje()
    {
        // SEG-002: reconfigurar anularía un documento firmado del contrato y falta «Regenerar firmados».
        var creditoService = new RecordingCreditoService(CreditoBase())
        {
            ConfigurarThrows = new TheBuryProject.Services.Exceptions.ConfiguracionCreditoRechazadaException(
                TheBuryProject.Services.Exceptions.MotivoRechazoConfiguracionCreditoServicio.SinPermiso,
                "El contrato de esta venta tiene un documento firmado (PAG-1). Para anularlo hace falta el permiso «Regenerar firmados».")
        };
        var controller = CrearController(creditoService, ConfigService(tasaGlobal: 5m));

        var embebido = await controller.ConfigurarVenta(
            ModeloPost(FuenteConfiguracionCredito.Global, MetodoCalculoCredito.Global), embedded: true);
        Assert.IsType<JsonResult>(embebido);
        Assert.Equal(StatusCodes.Status403Forbidden, controller.Response.StatusCode);

        var pantalla = await controller.ConfigurarVenta(ModeloPost(FuenteConfiguracionCredito.Global, MetodoCalculoCredito.Global));
        AssertViewWithModelError(pantalla, controller, string.Empty, "Regenerar firmados");
        Assert.Equal(StatusCodes.Status403Forbidden, controller.Response.StatusCode);
    }

    // ---- Fase 4.2: crédito en dólares en el asistente de ventas (la autorización sale del usuario autenticado en el servidor) ----

    [Fact]
    public async Task ConfigurarVentaPost_EnDolares_ConUnUsuarioQueNoEsSuperAdmin_Rechaza403SinLlamarAlServicio()
    {
        var creditoService = new RecordingCreditoService(CreditoBase());
        var controller = CrearController(creditoService, ConfigService(tasaGlobal: 5m), currentUser: new UsuarioFalso(superAdmin: false));
        var modelo = ModeloPost(FuenteConfiguracionCredito.Global, MetodoCalculoCredito.Global);
        modelo.Modalidad = ModalidadCredito.Dolares;
        modelo.AceptaDolares = true; // lo que diga el formulario no autoriza nada

        var result = await controller.ConfigurarVenta(modelo, embedded: true);

        Assert.IsType<JsonResult>(result);
        Assert.Equal(StatusCodes.Status403Forbidden, controller.Response.StatusCode);
        Assert.Null(creditoService.LastCommand);
    }

    [Fact]
    public async Task ConfigurarVentaPost_EnDolares_SuperAdmin_LlevaModalidadAceptacionYCotizacionVistaAlComando()
    {
        var creditoService = new RecordingCreditoService(CreditoBase());
        var controller = CrearController(creditoService, ConfigService(tasaGlobal: 5m), currentUser: new UsuarioFalso(superAdmin: true));
        var modelo = ModeloPost(FuenteConfiguracionCredito.Global, MetodoCalculoCredito.Global);
        modelo.Modalidad = ModalidadCredito.Dolares;
        modelo.AceptaDolares = true;
        modelo.TipoCambioAceptadoId = 42;

        await controller.ConfigurarVenta(modelo, embedded: true);

        Assert.NotNull(creditoService.LastCommand);
        Assert.Equal(ModalidadCredito.Dolares, creditoService.LastCommand!.Modalidad);
        Assert.True(creditoService.LastCommand.AceptaDolares);
        Assert.Equal(42, creditoService.LastCommand.TipoCambioAceptadoId);
        Assert.Equal(0m, creditoService.LastCommand.GastosAdministrativos);
    }

    [Fact]
    public async Task ConfigurarVentaPost_EnDolares_ConGastosAdministrativos_SeRechaza()
    {
        var creditoService = new RecordingCreditoService(CreditoBase());
        var controller = CrearController(creditoService, ConfigService(tasaGlobal: 5m), currentUser: new UsuarioFalso(superAdmin: true));
        var modelo = ModeloPost(FuenteConfiguracionCredito.Global, MetodoCalculoCredito.Global);
        modelo.Modalidad = ModalidadCredito.Dolares;
        modelo.GastosAdministrativos = 100m;

        var result = await controller.ConfigurarVenta(modelo, embedded: true);

        Assert.IsType<JsonResult>(result);
        Assert.Null(creditoService.LastCommand);
    }

    [Fact]
    public async Task ConfigurarVentaPost_EnDolares_ConCobroDePrimeraCuota_SeRechazaHastaLaEtapaDeCobranzas()
    {
        var creditoService = new RecordingCreditoService(CreditoBase());
        var controller = CrearController(creditoService, ConfigService(tasaGlobal: 5m), currentUser: new UsuarioFalso(superAdmin: true));
        var modelo = ModeloPost(FuenteConfiguracionCredito.Global, MetodoCalculoCredito.Global);
        modelo.Modalidad = ModalidadCredito.Dolares;
        modelo.CobrarPrimeraCuota = true;
        modelo.MedioPagoPrimeraCuota = "Efectivo";

        await controller.ConfigurarVenta(modelo, embedded: true);

        Assert.Null(creditoService.LastCommand);
    }

    [Fact]
    public async Task ConfigurarVentaPost_SiCambioLaCotizacion_Devuelve409ConLaNuevaParaQueElClienteVuelvaAAceptar()
    {
        var creditoService = new RecordingCreditoService(CreditoBase())
        {
            ConfigurarThrows = new CotizacionCambioDuranteOtorgamientoException("Cambió", 1_100m, 9)
        };
        var controller = CrearController(creditoService, ConfigService(tasaGlobal: 5m), currentUser: new UsuarioFalso(superAdmin: true));
        var modelo = ModeloPost(FuenteConfiguracionCredito.Global, MetodoCalculoCredito.Global);
        modelo.Modalidad = ModalidadCredito.Dolares;
        modelo.AceptaDolares = true;

        var result = await controller.ConfigurarVenta(modelo, embedded: true);

        var json = Assert.IsType<JsonResult>(result);
        Assert.Equal(StatusCodes.Status409Conflict, controller.Response.StatusCode);
        var texto = System.Text.Json.JsonSerializer.Serialize(json.Value);
        Assert.Contains("\"cotizacionCambio\":true", texto);
        Assert.Contains("1100", texto);
    }

    [Fact]
    public async Task ConfigurarVentaPost_PesosFijos_NoConsultaRolesNiOferta_ComoSiempre()
    {
        var creditoService = new RecordingCreditoService(CreditoBase());
        var controller = CrearController(creditoService, ConfigService(tasaGlobal: 5m), currentUser: null);

        await controller.ConfigurarVenta(ModeloPost(FuenteConfiguracionCredito.Global, MetodoCalculoCredito.Global), embedded: true);

        Assert.Equal(ModalidadCredito.PesosFijos, creditoService.LastCommand!.Modalidad);
    }

    [Fact]
    public async Task ConfigurarVentaGet_OfreceDolaresSoloSiLaOfertaLoPermite()
    {
        var oferta = new OfertaFalsa(new OfertaCreditoDolares(true, null, new CotizacionDeuda(1_000m, 7, DateTime.UtcNow, EstadoCotizacionDolar.Vigente)));
        var controller = CrearController(
            new RecordingCreditoService(CreditoBase()), ConfigService(tasaGlobal: 4m),
            currentUser: new UsuarioFalso(superAdmin: true), ofertaDolares: oferta);

        var modelo = AssertViewModel(await controller.ConfigurarVenta(id: 10, ventaId: null));

        Assert.True(modelo.DolaresDisponibles);
        Assert.Equal(1_000m, modelo.TipoCambioMostrado);
        Assert.Equal(7, modelo.TipoCambioAceptadoId);
        Assert.Equal(ModalidadCredito.PesosFijos, modelo.Modalidad);

        var cerrada = CrearController(
            new RecordingCreditoService(CreditoBase()), ConfigService(tasaGlobal: 4m),
            currentUser: new UsuarioFalso(superAdmin: false),
            ofertaDolares: new OfertaFalsa(new OfertaCreditoDolares(false, "cerrada", null)));
        Assert.False(AssertViewModel(await cerrada.ConfigurarVenta(id: 10, ventaId: null)).DolaresDisponibles);
    }

    private sealed class UsuarioFalso(bool superAdmin) : ICurrentUserService
    {
        public string GetUsername() => "usuario";
        public string GetUserId() => "1";
        public bool IsAuthenticated() => true;
        public string? GetEmail() => null;
        public bool IsInRole(string role) => superAdmin && role == "SuperAdmin";
        public bool HasPermission(string modulo, string accion) => false;
        public string? GetIpAddress() => null;
    }

    private sealed class OfertaFalsa(OfertaCreditoDolares oferta) : IOfertaCreditoDolaresService
    {
        public Task<OfertaCreditoDolares> ObtenerAsync(bool esSuperAdmin, CancellationToken cancellationToken = default) => Task.FromResult(oferta);
    }

    private static CreditoController CrearController(
        RecordingCreditoService creditoService,
        StubConfiguracionPagoService configuracionPagoService,
        IVentaService? ventaService = null,
        IContratoVentaCreditoService? contratoService = null,
        IProductoCreditoRestriccionService? productoCreditoRestriccionService = null,
        ICurrentUserService? currentUser = null,
        IOfertaCreditoDolaresService? ofertaDolares = null)
    {
        var controller = new CreditoController(
            creditoService: creditoService,
            financialService: null!,
            configuracionPagoService: configuracionPagoService,
            configuracionMoraService: null!,
            ventaService: ventaService ?? new StubVentaService(),
            logger: NullLogger<CreditoController>.Instance,
            creditoDisponibleService: null!,
            currentUser: currentUser!,
            contratoVentaCreditoService: contratoService ?? new StubContratoVentaCreditoService(),
            aptitudService: null,
            productoCreditoRestriccionService: productoCreditoRestriccionService,
            ofertaDolares: ofertaDolares);
        // ConfigurarVenta fija Response.StatusCode al rechazar: el controller necesita HttpContext.
        var httpContext = TheBuryProject.Tests.Helpers.EdicionVentaPermitida.En(new DefaultHttpContext());
        controller.ControllerContext = new ControllerContext { HttpContext = httpContext };
        controller.TempData = new TempDataDictionary(httpContext, new InMemoryTempDataProvider());
        return controller;
    }

    private static StubConfiguracionPagoService ConfigService(
        decimal? tasaGlobal,
        ParametrosCreditoCliente? parametros = null,
        List<PerfilCreditoViewModel>? perfiles = null,
        (int Min, int Max, string Descripcion, string? PerfilNombre)? rango = null,
        List<CuotaCreditoPersonalViewModel>? cuotas = null)
    {
        return new StubConfiguracionPagoService
        {
            TasaGlobal = tasaGlobal,
            Parametros = parametros ?? new ParametrosCreditoCliente
            {
                Fuente = FuenteConfiguracionCredito.Global,
                TasaMensual = tasaGlobal ?? 0m,
                GastosAdministrativos = 0m
            },
            Perfiles = perfiles ?? new List<PerfilCreditoViewModel>(),
            Rango = rango ?? (1, 120, "Manual", null),
            CuotasCreditoPersonal = cuotas ?? PlanesGlobalesPorDefecto(tasaGlobal ?? 0m)
        };
    }

    // ML2.1: cada cantidad trae un porcentaje EXPLICITO (igual a tasaGlobal, valor de conveniencia
    // del fixture) — un plan con TasaMensual null es "configuracion invalida" bajo el contrato
    // nuevo, no un default neutro. Los tests que necesitan ejercer ese caso puntual pasan su
    // propio `cuotas` con TasaMensual = null explicito.
    private static List<CuotaCreditoPersonalViewModel> PlanesGlobalesPorDefecto(decimal tasa) =>
        Enumerable.Range(1, 24)
            .Select(n => new CuotaCreditoPersonalViewModel { CantidadCuotas = n, TasaMensual = tasa, Activo = true })
            .ToList();

    private static CreditoViewModel CreditoBase(decimal montoAprobado = 0m, decimal montoSolicitado = 10_000m) =>
        new()
        {
            Id = 10,
            ClienteId = 20,
            ClienteNombre = "Cliente Test",
            Numero = "CR-10",
            Estado = EstadoCredito.PendienteConfiguracion,
            MontoAprobado = montoAprobado,
            MontoSolicitado = montoSolicitado,
            FechaPrimeraCuota = TheBuryProject.Services.RelojComercial.Sistema.InicioDiaComercial.AddDays(30)
        };

    private static ConfiguracionCreditoVentaViewModel ModeloPost(
        FuenteConfiguracionCredito fuente,
        MetodoCalculoCredito? metodo,
        int? ventaId = null) =>
        new()
        {
            CreditoId = 10,
            VentaId = ventaId,
            ClienteId = 20,
            Monto = 10_000m,
            Anticipo = 0m,
            CantidadCuotas = 6,
            TasaMensual = fuente == FuenteConfiguracionCredito.Manual ? 5m : null,
            GastosAdministrativos = 0m,
            FechaPrimeraCuota = TheBuryProject.Services.RelojComercial.Sistema.InicioDiaComercial.AddDays(30),
            FuenteConfiguracion = fuente,
            MetodoCalculo = metodo
        };

    private static VentaViewModel VentaConProducto() =>
        new()
        {
            Id = 99,
            Total = 10_000m,
            Detalles = new List<VentaDetalleViewModel>
            {
                new() { ProductoId = 7, ProductoNombre = "Producto restrictivo" }
            }
        };

    private static VentaViewModel VentaConEstadoAutorizacion(EstadoAutorizacionVenta estado, bool requiereAutorizacion = true) =>
        new()
        {
            Id = 99,
            Total = 10_000m,
            RequiereAutorizacion = requiereAutorizacion,
            EstadoAutorizacion = estado
        };

    private static ConfiguracionCreditoVentaViewModel AssertViewModel(IActionResult result)
    {
        var view = Assert.IsType<ViewResult>(result);
        Assert.Equal("ConfigurarVenta_tw", view.ViewName);
        return Assert.IsType<ConfiguracionCreditoVentaViewModel>(view.Model);
    }

    private static void AssertRedirectAVentaDetails(IActionResult result, int ventaId)
    {
        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal("Details", redirect.ActionName);
        Assert.Equal("Venta", redirect.ControllerName);
        Assert.Equal(ventaId, redirect.RouteValues!["id"]);
    }

    private static void AssertViewWithModelError(
        IActionResult result,
        CreditoController controller,
        string key,
        string expectedFragment)
    {
        AssertViewModel(result);
        Assert.False(controller.ModelState.IsValid);
        Assert.Contains(controller.ModelState[key]!.Errors, e =>
            e.ErrorMessage.Contains(expectedFragment, StringComparison.OrdinalIgnoreCase));
    }

    private sealed class RecordingCreditoService : ICreditoService
    {
        private readonly CreditoViewModel? _credito;

        public RecordingCreditoService(CreditoViewModel? credito)
        {
            _credito = credito;
        }

        public ConfiguracionCreditoComando? LastCommand { get; private set; }

        // Por defecto la relación es consistente y el cliente sale del crédito persistido;
        // los tests de seguridad la reemplazan por una inválida o por un rechazo del servicio.
        public ResultadoRelacionConfiguracionCredito? Relacion { get; set; }
        public Exception? ConfigurarThrows { get; set; }
        public (int CreditoId, int? VentaId)? UltimaRelacionConsultada { get; private set; }

        public Task<ResultadoRelacionConfiguracionCredito> ValidarRelacionConfiguracionAsync(int creditoId, int? ventaId)
        {
            UltimaRelacionConsultada = (creditoId, ventaId);
            return Task.FromResult(Relacion ?? ResultadoRelacionConfiguracionCredito.Valida(_credito?.ClienteId ?? 0));
        }

        public Task<CreditoViewModel?> GetByIdAsync(int id) => Task.FromResult(_credito);
        public Task ConfigurarCreditoAsync(ConfiguracionCreditoComando comando)
        {
            if (ConfigurarThrows != null) throw ConfigurarThrows;
            LastCommand = comando;
            return Task.CompletedTask;
        }

        public Task<List<CreditoViewModel>> GetAllAsync(CreditoFilterViewModel? filter = null) => throw new NotImplementedException();
        public Task<List<CreditoViewModel>> GetByClienteIdAsync(int clienteId) => throw new NotImplementedException();
        public Task<CreditoViewModel> CreateAsync(CreditoViewModel viewModel) => throw new NotImplementedException();
        public Task<CreditoViewModel> CreatePendienteConfiguracionAsync(int clienteId, decimal montoTotal) => throw new NotImplementedException();
        public Task<bool> UpdateAsync(CreditoViewModel viewModel) => throw new NotImplementedException();
        public Task<bool> DeleteAsync(int id) => throw new NotImplementedException();
        public Task<string?> ObtenerMotivoBajaNoPermitidaAsync(int id) => throw new NotImplementedException();
        public Task<bool> AprobarCreditoAsync(int creditoId, string aprobadoPor) => throw new NotImplementedException();
        public Task<bool> RechazarCreditoAsync(int creditoId, string motivo) => throw new NotImplementedException();
        public Task<bool> CancelarCreditoAsync(int creditoId, string motivo) => throw new NotImplementedException();
        public Task<bool> PagarCuotaAsync(PagarCuotaViewModel pago) => throw new NotImplementedException();
        public Task<PagoCuotaContextoResultado?> ObtenerContextoPagoCuotaAsync(int cuotaId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<PagoCuotaPreviewResultado?> PrevisualizarPagoCuotaAsync(PagoCuotaIndividualComando comando, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<PagoCuotaResultado?> RegistrarPagoCuotaIndividualAsync(PagoCuotaIndividualComando comando, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<PagoMultipleCuotasResult> PagarCuotasAsync(PagoMultipleCuotasRequest request, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<TheBuryProject.Services.Models.CobroPrimeraCuotaResultado> CobrarPrimeraCuotaAlGenerarAsync(int creditoId, string medioPago, string? comprobante = null, string? observaciones = null) => throw new NotImplementedException();
        public Task<bool> AdelantarCuotaAsync(PagarCuotaViewModel pago) => throw new NotImplementedException();
        public Task<PagoCuotaContextoResultado?> ObtenerContextoAdelantoAsync(int creditoId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<PagoCuotaPreviewResultado?> PrevisualizarAdelantoAsync(AdelantoCuotaComando comando, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<PagoCuotaResultado?> RegistrarAdelantoAsync(AdelantoCuotaComando comando, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<PagoMultiplePreviewResultado> PrevisualizarPagoMultipleAsync(int clienteId, List<int> cuotaIds, string medioPago, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<List<CuotaViewModel>> GetCuotasVencidasAsync() => throw new NotImplementedException();
        public Task ActualizarEstadoCuotasAsync() => throw new NotImplementedException();
        public Task<bool> RecalcularSaldoCreditoAsync(int creditoId) => throw new NotImplementedException();
    }

    private sealed class StubConfiguracionPagoService : IConfiguracionPagoService
    {
        public decimal? TasaGlobal { get; init; }
        public ParametrosCreditoCliente Parametros { get; init; } = new();
        public List<PerfilCreditoViewModel> Perfiles { get; init; } = new();
        public (int Min, int Max, string Descripcion, string? PerfilNombre) Rango { get; init; } = (1, 120, "Manual", null);

        // Micro-lote 4: los planes globales activos son la unica fuente de cantidades. En
        // produccion siempre existen; ConfigService() ofrece 1..24 salvo que el test seedee otra
        // cosa, para que la configuracion no sea rechazada por "sin planes globales". ML2.1: cada
        // plan trae un porcentaje EXPLICITO (nunca null aqui — ver PlanesGlobalesPorDefecto): un
        // plan con TasaMensual null es "configuracion invalida" bajo el contrato nuevo, no un
        // default neutro.
        public List<CuotaCreditoPersonalViewModel> CuotasCreditoPersonal { get; init; } = new();

        public Task<decimal?> ObtenerTasaInteresMensualCreditoPersonalAsync() => Task.FromResult(TasaGlobal);
        public Task<List<PerfilCreditoViewModel>> GetPerfilesCreditoActivosAsync() => Task.FromResult(Perfiles);
        public Task<ParametrosCreditoCliente> ObtenerParametrosCreditoClienteAsync(int clienteId, decimal tasaGlobal) => Task.FromResult(Parametros);
        public Task<(int Min, int Max, string Descripcion, string? PerfilNombre)> ResolverRangoCuotasAsync(MetodoCalculoCredito metodo, int? perfilId, int? clienteId) => Task.FromResult(Rango);

        public Task<List<ConfiguracionPagoViewModel>> GetAllAsync() => throw new NotImplementedException();
        public Task<ConfiguracionPagoViewModel?> GetByIdAsync(int id) => throw new NotImplementedException();
        public Task<ConfiguracionPagoViewModel?> GetByTipoPagoAsync(TipoPago tipoPago) => throw new NotImplementedException();
        public Task<ConfiguracionPagoViewModel> CreateAsync(ConfiguracionPagoViewModel viewModel) => throw new NotImplementedException();
        public Task<ConfiguracionPagoViewModel?> UpdateAsync(int id, ConfiguracionPagoViewModel viewModel) => throw new NotImplementedException();
        public Task<bool> DeleteAsync(int id) => throw new NotImplementedException();
        public Task<List<ConfiguracionTarjetaViewModel>> GetTarjetasActivasAsync() => throw new NotImplementedException();
        public Task<List<TarjetaActivaVentaResultado>> GetTarjetasActivasParaVentaAsync() => throw new NotImplementedException();
        public Task<ConfiguracionTarjetaViewModel?> GetTarjetaByIdAsync(int id) => throw new NotImplementedException();
        public Task<bool> ValidarDescuento(TipoPago tipoPago, decimal descuento) => throw new NotImplementedException();
        public Task<decimal> CalcularRecargo(TipoPago tipoPago, decimal monto) => throw new NotImplementedException();
        public Task<List<PerfilCreditoViewModel>> GetPerfilesCreditoAsync() => throw new NotImplementedException();
        public Task GuardarCreditoPersonalAsync(CreditoPersonalConfigViewModel config) => throw new NotImplementedException();
        public Task<MaxCuotasSinInteresResultado?> ObtenerMaxCuotasSinInteresEfectivoAsync(int tarjetaId, IEnumerable<int> productoIds) => throw new NotImplementedException();
        public Task<List<MontoPorPuntajeCreditoViewModel>> GetMontosPorPuntajeAsync() => Task.FromResult(new List<MontoPorPuntajeCreditoViewModel>());
        public Task<(bool Ok, List<string> Errores)> GuardarMontosPorPuntajeAsync(List<MontoPorPuntajeCreditoViewModel> items, string usuario) => Task.FromResult((true, new List<string>()));
        public Task<List<CuotaCreditoPersonalViewModel>> GetCuotasCreditoPersonalAsync() => Task.FromResult(CuotasCreditoPersonal);
        public Task<List<CuotaCreditoPersonalViewModel>> GetCuotasCreditoPersonalActivasAsync() => Task.FromResult(CuotasCreditoPersonal.Where(c => c.Activo).ToList());
        public async Task<PlanesCreditoPersonalResultado> ResolverPlanesCreditoPersonalAsync(IEnumerable<int> productoIds) => PlanesCreditoPersonalStub.DesdeGlobales(await GetCuotasCreditoPersonalActivasAsync());
        public Task<(bool Ok, List<string> Errores)> GuardarCuotasCreditoPersonalAsync(List<CuotaCreditoPersonalViewModel> items, string usuario) => Task.FromResult((true, new List<string>()));
    }

    private sealed class StubVentaService : IVentaService
    {
        private readonly decimal? _totalVenta;
        private readonly VentaViewModel? _venta;

        public StubVentaService(decimal? totalVenta = null, VentaViewModel? venta = null)
        {
            _totalVenta = totalVenta;
            _venta = venta;
        }

        public Task<decimal?> GetTotalVentaAsync(int ventaId) => Task.FromResult(_totalVenta);
        public Task<VentaViewModel?> GetByIdAsync(int id) => Task.FromResult(_venta);

        public Task<List<VentaViewModel>> GetAllAsync(VentaFilterViewModel? filter = null) => throw new NotImplementedException();
        public Task<VentaViewModel> CreateAsync(VentaViewModel viewModel) => throw new NotImplementedException();
        public Task<VentaViewModel?> UpdateAsync(int id, VentaViewModel viewModel) => throw new NotImplementedException();
        public Task<bool> DeleteAsync(int id) => throw new NotImplementedException();
        public Task<bool> ConfirmarVentaAsync(int id) => throw new NotImplementedException();
        public Task<bool> ConfirmarVentaCreditoAsync(int id) => throw new NotImplementedException();
        public Task<bool> CancelarVentaAsync(int id, string motivo) => throw new NotImplementedException();
        public Task AsociarCreditoAVentaAsync(int ventaId, int creditoId) => throw new NotImplementedException();
        public Task<bool> FacturarVentaAsync(int id, FacturaViewModel facturaViewModel) => throw new NotImplementedException();
        public Task<int?> AnularFacturaAsync(int facturaId, string motivo) => throw new NotImplementedException();
        public Task<bool> AutorizarVentaAsync(int id, string usuarioAutoriza, string motivo) => throw new NotImplementedException();
        public Task<bool> RechazarVentaAsync(int id, string usuarioAutoriza, string motivo) => throw new NotImplementedException();
        public Task<bool> RegistrarExcepcionDocumentalAsync(int id, string usuarioAutoriza, string motivo) => throw new NotImplementedException();
        public Task<bool> GuardarDatosTarjetaAsync(int ventaId, DatosTarjetaViewModel datosTarjeta) => throw new NotImplementedException();
        public Task<bool> GuardarDatosChequeAsync(int ventaId, DatosChequeViewModel datosCheque) => throw new NotImplementedException();
        public Task<DatosTarjetaViewModel> CalcularCuotasTarjetaAsync(int tarjetaId, decimal monto, int cuotas) => throw new NotImplementedException();
        public Task<DatosCreditoPersonallViewModel?> ObtenerDatosCreditoVentaAsync(int ventaId) => throw new NotImplementedException();
        public Task<CalculoTotalesVentaResponse> CalcularTotalesPreviewAsync(List<DetalleCalculoVentaRequest> detalles, decimal descuentoGeneral, bool descuentoEsPorcentaje) => throw new NotImplementedException();
    }

    private sealed class StubContratoVentaCreditoService : IContratoVentaCreditoService
    {
        private readonly bool _existeContrato;
        private readonly bool _existePlantilla;
        private readonly ContratoVentaCreditoValidacionResult _validacion;

        public StubContratoVentaCreditoService(
            bool existeContrato = false,
            bool existePlantilla = false,
            ContratoVentaCreditoValidacionResult? validacion = null)
        {
            _existeContrato = existeContrato;
            _existePlantilla = existePlantilla;
            _validacion = validacion ?? new ContratoVentaCreditoValidacionResult();
        }

        public Task<bool> ExisteContratoGeneradoAsync(int ventaId) => Task.FromResult(_existeContrato);
        public Task<bool> ExistePlantillaActivaAsync() => Task.FromResult(_existePlantilla);

        public Task<ContratoVentaCreditoValidacionResult> ValidarDatosParaGenerarAsync(int ventaId) => Task.FromResult(_validacion);
        public ContratoVentaCreditoValidacionResult ValidarDatosClienteParaContrato(Cliente? cliente) => _validacion;
        public Task<ContratoVentaCredito> GenerarAsync(int ventaId, string usuario) => throw new NotImplementedException();
        public Task<ContratoVentaCredito> GenerarPdfAsync(int ventaId, string usuario) => throw new NotImplementedException();
        public Task<ContratoVentaCreditoPdfArchivo?> ObtenerPdfAsync(int ventaId) => throw new NotImplementedException();
        public Task<ContratoVentaCredito?> ObtenerContratoPorVentaAsync(int ventaId) => throw new NotImplementedException();
        public Task<ContratoVentaCredito?> ObtenerContratoPorCreditoAsync(int creditoId) => throw new NotImplementedException();
    }

    private sealed class StubProductoCreditoRestriccionService : IProductoCreditoRestriccionService
    {
        private readonly ProductoCreditoRestriccionResultado _resultado;

        public StubProductoCreditoRestriccionService(ProductoCreditoRestriccionResultado resultado)
        {
            _resultado = resultado;
        }

        public Task<ProductoCreditoRestriccionResultado> ResolverAsync(
            IEnumerable<int> productoIds,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(_resultado);
    }

    private sealed class InMemoryTempDataProvider : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values)
        {
        }
    }
}
