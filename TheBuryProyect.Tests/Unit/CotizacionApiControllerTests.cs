using System.Reflection;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Controllers;
using TheBuryProject.Filters;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;
using TheBuryProject.Tests.Integration;

namespace TheBuryProject.Tests.Unit;

public sealed class CotizacionApiControllerTests
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    [Fact]
    public async Task Simular_RequestNull_DevuelveBadRequest()
    {
        var controller = CreateController();

        var result = await controller.Simular(null);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);
        var json = ToJson(badRequest.Value);
        Assert.Equal("El request de cotizacion es obligatorio.", json.RootElement.GetProperty("error").GetString());
    }

    [Fact]
    public async Task Simular_RequestValido_LlamaCalculatorYDevuelveOk()
    {
        var calculator = new StubCotizacionPagoCalculator
        {
            Resultado = ResultadoExitoso()
        };
        var request = RequestValido();
        var controller = CreateController(calculator);

        var result = await controller.Simular(request);

        var ok = Assert.IsType<OkObjectResult>(result);
        var resultado = Assert.IsType<CotizacionSimulacionResultado>(ok.Value);
        Assert.True(resultado.Exitoso);
        Assert.Same(request, calculator.UltimoRequest);
        Assert.Equal(1, calculator.CallCount);
    }

    [Fact]
    public async Task Simular_ResultadoConAdvertencias_DevuelveOkConAdvertencias()
    {
        var controller = CreateController(new StubCotizacionPagoCalculator
        {
            Resultado = ResultadoExitoso(advertencia: "MercadoPago pendiente de mapeo en configuracion de pagos.")
        });

        var result = await controller.Simular(RequestValido());

        var ok = Assert.IsType<OkObjectResult>(result);
        var json = ToJson(ok.Value);
        Assert.True(json.RootElement.GetProperty("exitoso").GetBoolean());
        Assert.Contains(
            "MercadoPago pendiente",
            json.RootElement.GetProperty("advertencias")[0].GetString(),
            StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Simular_ResultadoNoExitosoFuncional_DevuelveOkConResultado()
    {
        var controller = CreateController(new StubCotizacionPagoCalculator
        {
            Resultado = new CotizacionSimulacionResultado
            {
                Exitoso = false,
                Errores = { "El producto 99 no tiene precio vigente para venta." }
            }
        });

        var result = await controller.Simular(RequestValido());

        var ok = Assert.IsType<OkObjectResult>(result);
        var resultado = Assert.IsType<CotizacionSimulacionResultado>(ok.Value);
        Assert.False(resultado.Exitoso);
        Assert.Contains(resultado.Errores, e => e.Contains("precio vigente", StringComparison.OrdinalIgnoreCase));
    }

    // B-9: el rechazo por falta del dólar de hoy trae «Configurar…» solo para quien puede cargarlo; qué falta no viaja.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Simular_SinDolarDeHoy_ConfigurarSoloConElPermisoDeCargarlo(bool puedeCargar)
    {
        var controller = CreateController(new StubCotizacionPagoCalculator
        {
            Resultado = new CotizacionSimulacionResultado
            {
                Exitoso = false,
                Errores = { "No se puede calcular el presupuesto en dólares: no hay una cotización del dólar vigente." },
                Falta = TheBuryProject.Models.Enums.FaltaConfiguracion.CotizacionDolar
            }
        });
        var permisos = puedeCargar ? new[] { "moneda.view", "moneda.updaterate", "cotizaciones.view" } : new[] { "cotizaciones.view" };
        var http = new Microsoft.AspNetCore.Http.DefaultHttpContext
        {
            User = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity(
                permisos.Select(p => new System.Security.Claims.Claim("Permission", p)), "test"))
        };
        controller.ControllerContext = new ControllerContext { HttpContext = http };
        controller.Url = new UrlDeConfigurar();

        var json = ToJson(Assert.IsType<OkObjectResult>(await controller.Simular(RequestValido())).Value).RootElement;

        Assert.False(json.TryGetProperty("falta", out _));
        var configurar = json.GetProperty("configurar");
        if (!puedeCargar)
        {
            Assert.Equal(JsonValueKind.Null, configurar.ValueKind);
            return;
        }
        Assert.Equal("Configurar el dólar de hoy", configurar.GetProperty("texto").GetString());
        Assert.Equal("/ConfiguracionMoneda?tab=hoy", configurar.GetProperty("url").GetString());
    }

    private sealed class UrlDeConfigurar : Microsoft.AspNetCore.Mvc.Routing.UrlHelperBase
    {
        public UrlDeConfigurar() : base(new ActionContext(new Microsoft.AspNetCore.Http.DefaultHttpContext(), new Microsoft.AspNetCore.Routing.RouteData(),
            new Microsoft.AspNetCore.Mvc.Abstractions.ActionDescriptor())) { }

        public override string? Action(Microsoft.AspNetCore.Mvc.Routing.UrlActionContext c) =>
            $"/{c.Controller}?{string.Join("&", new Microsoft.AspNetCore.Routing.RouteValueDictionary(c.Values).Select(v => $"{v.Key}={v.Value}"))}";

        public override string? RouteUrl(Microsoft.AspNetCore.Mvc.Routing.UrlRouteContext routeContext) => null;
    }

    [Fact]
    public async Task Simular_ResultadoCreditoPersonal_SerializaCamposDePlanReadonly()
    {
        var controller = CreateController(new StubCotizacionPagoCalculator
        {
            Resultado = ResultadoExitosoConCreditoPersonal()
        });

        var result = await controller.Simular(RequestValido());

        var ok = Assert.IsType<OkObjectResult>(result);
        var json = ToJson(ok.Value);
        var credito = json.RootElement.GetProperty("opcionesPago")
            .EnumerateArray()
            .Single(o => o.GetProperty("medioPago").GetInt32() == (int)CotizacionMedioPagoTipo.CreditoPersonal);
        var plan = credito.GetProperty("planes")[0];

        Assert.Equal(6, plan.GetProperty("cantidadCuotas").GetInt32());
        Assert.Equal(5m, plan.GetProperty("tasaMensual").GetDecimal());
        Assert.Equal(40_000m, plan.GetProperty("costoFinancieroTotal").GetDecimal());
        Assert.Equal("CreditoPersonalReadOnly", plan.GetProperty("tipoCalculo").GetString());
    }

    [Fact]
    public void Simular_NoTocaVentaNiCajaNiStock()
    {
        var constructor = Assert.Single(typeof(CotizacionApiController).GetConstructors());
        var parameterTypes = constructor.GetParameters().Select(p => p.ParameterType).ToArray();

        Assert.Contains(typeof(ICotizacionPagoCalculator), parameterTypes);
        Assert.DoesNotContain(parameterTypes, t => t.Name.Contains("Venta", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(parameterTypes, t => t.Name.Contains("Caja", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(parameterTypes, t => t.Name.Contains("Stock", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Simular_RutaEndpoint_PostApiCotizacionSimular()
    {
        var controllerRoute = typeof(CotizacionApiController).GetCustomAttribute<RouteAttribute>();
        var method = typeof(CotizacionApiController).GetMethod(nameof(CotizacionApiController.Simular));
        var post = method?.GetCustomAttribute<HttpPostAttribute>();

        Assert.Equal("api/cotizacion", controllerRoute?.Template);
        Assert.Equal("simular", post?.Template);
    }

    [Fact]
    public void CotizacionApiController_RequiereAutorizacionYPermisoVentasView()
    {
        Assert.Contains(
            typeof(CotizacionApiController).GetCustomAttributes<AuthorizeAttribute>(),
            a => a.GetType() == typeof(AuthorizeAttribute));

        var permiso = typeof(CotizacionApiController).GetCustomAttribute<PermisoRequeridoAttribute>();
        Assert.NotNull(permiso);
        Assert.Equal("cotizaciones", permiso.Modulo);
        Assert.Equal("view", permiso.Accion);
    }

    private static CotizacionApiController CreateController(
        StubCotizacionPagoCalculator? calculator = null, StubCotizacionService? servicio = null, StubCotizacionConversionService? conversion = null) =>
        new(calculator ?? new StubCotizacionPagoCalculator(), servicio ?? new StubCotizacionService(), conversion ?? new StubCotizacionConversionService(),
            new StubClienteAptitudService(), NullLogger<CotizacionApiController>.Instance);

    // ---------------------------------------------------------------- B-9: guardar y pasar a venta un presupuesto en dólares sin dólar de hoy
    // El rechazo trae «Configurar el dólar de hoy» solo para quien puede cargarlo (moneda.view + moneda.updaterate); el mensaje es el de
    // siempre y qué falta no viaja al navegador.
    private const string SinDolarAlGuardar = "No se puede calcular el presupuesto en dólares: no hay una cotización del dólar vigente.";
    private const string SinDolarAlConvertir =
        "No hay una cotización del dólar vigente: el presupuesto en dólares no se puede convertir. Actualizá la cotización y volvé a intentar.";

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Guardar_SinDolarDeHoy_MismoMensaje_YConfigurarSoloConElPermisoDeCargarlo(bool puedeCargar)
    {
        var controller = ConUsuario(CreateController(servicio: new StubCotizacionService
        {
            ErrorAlCrear = new TheBuryProject.Services.Exceptions.ConfiguracionFaltanteException(
                TheBuryProject.Models.Enums.FaltaConfiguracion.CotizacionDolar, SinDolarAlGuardar)
        }), puedeCargar);

        var result = await controller.Guardar(new CotizacionCrearRequest { Simulacion = RequestValido() });

        var json = ToJson(Assert.IsType<BadRequestObjectResult>(result).Value).RootElement;
        Assert.Equal(SinDolarAlGuardar, json.GetProperty("error").GetString());
        AssertConfigurarDolarDeHoy(json, puedeCargar);
    }

    [Fact]
    public async Task Guardar_OtroRechazo_NoOfreceConfigurar_AunqueElUsuarioPuedaCargarElDolar()
    {
        var controller = ConUsuario(CreateController(servicio: new StubCotizacionService
        {
            ErrorAlCrear = new InvalidOperationException("Seleccioná el tipo de envío (Ciudad o Rural).")
        }), puedeCargar: true);

        var json = ToJson(Assert.IsType<BadRequestObjectResult>(
            await controller.Guardar(new CotizacionCrearRequest { Simulacion = RequestValido() })).Value).RootElement;

        Assert.Equal("Seleccioná el tipo de envío (Ciudad o Rural).", json.GetProperty("error").GetString());
        Assert.Equal(JsonValueKind.Null, json.GetProperty("configurar").ValueKind);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ConversionPreview_SinDolarDeHoy_MismoMensaje_YConfigurarSoloConElPermisoDeCargarlo(bool puedeCargar)
    {
        var controller = ConUsuario(CreateController(conversion: new StubCotizacionConversionService
        {
            PreviewResultado = new CotizacionConversionPreviewResultado
            {
                Convertible = false, CotizacionId = 1, Errores = { SinDolarAlConvertir },
                Falta = TheBuryProject.Models.Enums.FaltaConfiguracion.CotizacionDolar
            }
        }), puedeCargar);

        var json = ToJson(Assert.IsType<OkObjectResult>(await controller.ConversionPreview(1)).Value).RootElement;

        Assert.Equal(SinDolarAlConvertir, Assert.Single(json.GetProperty("errores").EnumerateArray()).GetString());
        AssertConfigurarDolarDeHoy(json, puedeCargar);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Convertir_SinDolarDeHoy_MismoMensaje_YConfigurarSoloConElPermisoDeCargarlo(bool puedeCargar)
    {
        var controller = ConUsuario(CreateController(conversion: new StubCotizacionConversionService
        {
            ConversionResultado = new CotizacionConversionResultado
            {
                Exitoso = false, CotizacionId = 1, Errores = { SinDolarAlConvertir },
                Falta = TheBuryProject.Models.Enums.FaltaConfiguracion.CotizacionDolar
            }
        }), puedeCargar);

        var json = ToJson(Assert.IsType<BadRequestObjectResult>(await controller.Convertir(1, new CotizacionConversionRequest())).Value).RootElement;

        Assert.Equal(SinDolarAlConvertir, Assert.Single(json.GetProperty("errores").EnumerateArray()).GetString());
        AssertConfigurarDolarDeHoy(json, puedeCargar);
    }

    // Con cotización vigente no falta configurar nada: la vista previa y un rechazo por otra causa (el dólar cambió) quedan como siempre.
    [Fact]
    public async Task Conversion_ConCotizacionVigente_NoOfreceConfigurar()
    {
        var controller = ConUsuario(CreateController(conversion: new StubCotizacionConversionService
        {
            PreviewResultado = new CotizacionConversionPreviewResultado { Convertible = true, CotizacionId = 1 },
            ConversionResultado = new CotizacionConversionResultado
            {
                Exitoso = false, CotizacionId = 1, CotizacionDolarCambio = true, CotizacionVigenteId = 2, Errores = { "La cotización del dólar cambió." }
            }
        }), puedeCargar: true);

        var preview = ToJson(Assert.IsType<OkObjectResult>(await controller.ConversionPreview(1)).Value).RootElement;
        var rechazo = ToJson(Assert.IsType<BadRequestObjectResult>(await controller.Convertir(1, new CotizacionConversionRequest())).Value).RootElement;

        Assert.Equal(JsonValueKind.Null, preview.GetProperty("configurar").ValueKind);
        Assert.Equal(JsonValueKind.Null, rechazo.GetProperty("configurar").ValueKind);
        Assert.Equal(2, rechazo.GetProperty("cotizacionVigenteId").GetInt32());
    }

    private static void AssertConfigurarDolarDeHoy(JsonElement json, bool puedeCargar)
    {
        Assert.False(json.TryGetProperty("falta", out _));
        var configurar = json.GetProperty("configurar");
        if (!puedeCargar)
        {
            Assert.Equal(JsonValueKind.Null, configurar.ValueKind);
            return;
        }
        Assert.Equal("Configurar el dólar de hoy", configurar.GetProperty("texto").GetString());
        Assert.Equal("/ConfiguracionMoneda?tab=hoy", configurar.GetProperty("url").GetString());
    }

    /// <summary>Usuario con (o sin) el permiso de cargar el dólar de hoy, y direcciones armadas por <see cref="UrlDeConfigurar"/>.</summary>
    private static CotizacionApiController ConUsuario(CotizacionApiController controller, bool puedeCargar)
    {
        var permisos = puedeCargar ? new[] { "moneda.view", "moneda.updaterate", "cotizaciones.view" } : new[] { "cotizaciones.view" };
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext
            {
                User = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity(
                    permisos.Select(p => new System.Security.Claims.Claim("Permission", p)), "test"))
            }
        };
        controller.Url = new UrlDeConfigurar();
        return controller;
    }

    // A7: cada cotización vence por separado. Si alguna quedó pendiente, la respuesta dice cuántas vencieron, cuáles quedaron y por qué.
    [Fact]
    public async Task VencerExpiradas_ConPendientes_DevuelveConflictoConLasVencidasYLasPendientes()
    {
        var controller = CreateController(servicio: new StubCotizacionService
        {
            Vencimiento = new CotizacionVencimientoResultado
            {
                Exitoso = false,
                CantidadEvaluadas = 3,
                CantidadVencidas = 2,
                CotizacionesVencidasIds = [1, 3],
                CantidadPendientes = 1,
                Pendientes = [new CotizacionVencimientoPendiente { CotizacionId = 2, Numero = "COT-2", Motivo = "Cambió mientras se vencía." }],
                Errores = ["Se vencieron 2 de 3 cotizaciones; quedó 1 pendiente para la próxima corrida."]
            }
        });

        var result = await controller.VencerExpiradas();

        var conflicto = Assert.IsType<ConflictObjectResult>(result);
        var json = ToJson(conflicto.Value).RootElement;
        Assert.Equal((2, 1), (json.GetProperty("cantidadVencidas").GetInt32(), json.GetProperty("cantidadPendientes").GetInt32()));
        Assert.Equal("COT-2", json.GetProperty("pendientes")[0].GetProperty("numero").GetString());
        Assert.Equal("Cambió mientras se vencía.", json.GetProperty("pendientes")[0].GetProperty("motivo").GetString());
        Assert.Equal("Se vencieron 2 de 3 cotizaciones; quedó 1 pendiente para la próxima corrida.", json.GetProperty("errores")[0].GetString());
    }

    [Fact]
    public async Task VencerExpiradas_FalloSinVencerNinguna_ConservaElErrorInterno()
    {
        var controller = CreateController(servicio: new StubCotizacionService
        {
            Vencimiento = CotizacionVencimientoResultado.Fallido(["Ocurrió un error interno al vencer cotizaciones."])
        });

        var result = await controller.VencerExpiradas();

        var error = Assert.IsType<ObjectResult>(result);
        Assert.Equal(500, error.StatusCode);
        var json = ToJson(error.Value).RootElement;
        Assert.Equal("Ocurrió un error interno al vencer cotizaciones.", json.GetProperty("errores")[0].GetString());
        Assert.False(json.TryGetProperty("cantidadPendientes", out _));
    }

    private static CotizacionSimulacionRequest RequestValido() =>
        new()
        {
            Productos =
            {
                new CotizacionProductoRequest
                {
                    ProductoId = 1,
                    Cantidad = 1
                }
            }
        };

    private static CotizacionSimulacionResultado ResultadoExitoso(string? advertencia = null)
    {
        var resultado = new CotizacionSimulacionResultado
        {
            Exitoso = true,
            TotalBase = 100_000m,
            Productos =
            {
                new CotizacionProductoResultado
                {
                    ProductoId = 1,
                    Codigo = "P-1",
                    Nombre = "Producto",
                    Cantidad = 1,
                    PrecioUnitario = 100_000m,
                    Subtotal = 100_000m
                }
            }
        };

        if (!string.IsNullOrWhiteSpace(advertencia))
            resultado.Advertencias.Add(advertencia);

        return resultado;
    }

    private static CotizacionSimulacionResultado ResultadoExitosoConCreditoPersonal()
    {
        var resultado = ResultadoExitoso();
        resultado.OpcionesPago.Add(new CotizacionMedioPagoResultado
        {
            MedioPago = CotizacionMedioPagoTipo.CreditoPersonal,
            NombreMedioPago = "Credito personal",
            Disponible = true,
            Estado = CotizacionOpcionPagoEstado.Disponible,
            Planes =
            {
                new CotizacionPlanPagoResultado
                {
                    Plan = "6 cuotas",
                    CantidadCuotas = 6,
                    TasaMensual = 5m,
                    CostoFinancieroTotal = 40_000m,
                    TipoCalculo = "CreditoPersonalReadOnly",
                    Total = 240_000m,
                    ValorCuota = 40_000m
                }
            }
        });
        return resultado;
    }

    private static JsonDocument ToJson(object? value)
    {
        var json = JsonSerializer.Serialize(value, JsonOptions);
        return JsonDocument.Parse(json);
    }

    private sealed class StubCotizacionPagoCalculator : ICotizacionPagoCalculator
    {
        public CotizacionSimulacionResultado Resultado { get; init; } = ResultadoExitoso();
        public CotizacionSimulacionRequest? UltimoRequest { get; private set; }
        public int CallCount { get; private set; }

        public Task<CotizacionSimulacionResultado> SimularAsync(
            CotizacionSimulacionRequest request,
            CancellationToken cancellationToken = default)
        {
            UltimoRequest = request;
            CallCount++;
            return Task.FromResult(Resultado);
        }
    }

    private sealed class StubCotizacionService : ICotizacionService
    {
        /// <summary>Si se indica, el guardado lo lanza (un rechazo del servicio).</summary>
        public Exception? ErrorAlCrear { get; init; }

        public Task<CotizacionResultado> CrearAsync(CotizacionCrearRequest request, string usuario, CancellationToken cancellationToken = default) =>
            ErrorAlCrear is { } error
                ? Task.FromException<CotizacionResultado>(error)
                : Task.FromResult(new CotizacionResultado { Id = 1, Numero = "COT-TEST" });

        public Task<CotizacionResultado?> ObtenerAsync(int id, CancellationToken cancellationToken = default) =>
            Task.FromResult<CotizacionResultado?>(null);

        public Task<CotizacionListadoResultado> ListarAsync(CotizacionFiltros filtros, CancellationToken cancellationToken = default) =>
            Task.FromResult(new CotizacionListadoResultado());

        public Task<CotizacionCancelacionResultado> CancelarAsync(int id, CotizacionCancelacionRequest request, string usuario, CancellationToken cancellationToken = default) =>
            Task.FromResult(new CotizacionCancelacionResultado { Exitoso = true, CotizacionId = id });

        public CotizacionVencimientoResultado Vencimiento { get; init; } = new() { Exitoso = true };

        public Task<CotizacionVencimientoResultado> VencerEmitidasAsync(DateTime fechaReferenciaUtc, string usuario, CancellationToken cancellationToken = default) =>
            Task.FromResult(Vencimiento);
    }

    private sealed class StubCotizacionConversionService : ICotizacionConversionService
    {
        public CotizacionConversionPreviewResultado PreviewResultado { get; init; } =
            new() { Convertible = true, CotizacionId = 1 };

        public CotizacionConversionResultado ConversionResultado { get; init; } =
            new() { Exitoso = true, CotizacionId = 1, VentaId = 10, NumeroVenta = "COT-202501-1" };

        public Task<CotizacionConversionPreviewResultado> PreviewConversionAsync(int cotizacionId, CancellationToken cancellationToken = default) =>
            Task.FromResult(PreviewResultado);

        public Task<CotizacionConversionResultado> ConvertirAVentaAsync(int cotizacionId, CotizacionConversionRequest request, string usuario, CancellationToken cancellationToken = default) =>
            Task.FromResult(ConversionResultado);

        public CotizacionMiVentaPreflightResultado PreflightResultado { get; init; } =
            new() { Listo = true };

        public CotizacionFacturaPreviewResultado FacturaPreviewResultado { get; init; } =
            new() { Exitoso = true };

        public Task<CotizacionMiVentaPreflightResultado> PreflightConversionAsync(int cotizacionId, CotizacionConversionRequest request, string usuario, CancellationToken cancellationToken = default) =>
            Task.FromResult(PreflightResultado);

        public Task<CotizacionFacturaPreviewResultado> PreviewFacturaAsync(int cotizacionId, CancellationToken cancellationToken = default) =>
            Task.FromResult(FacturaPreviewResultado);
    }
}
