using TheBuryProject.Models.DTOs;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Services;

public sealed class CreditoConfiguracionVentaService : ICreditoConfiguracionVentaService
{
    internal const string TasaGlobalNoConfigurada =
        "Falta cargar el recargo general del crédito personal. " +
        "Cargalo en Configuración → Créditos y mora → Crédito personal → Recargo general y gastos (puede ser 0 %).";

    private readonly IConfiguracionPagoService _configuracionPagoService;
    private readonly ICreditoRangoProductoService? _creditoRangoProductoService;
    private readonly ILogger<CreditoConfiguracionVentaService> _logger;
    private readonly IRelojComercial _reloj;

    public CreditoConfiguracionVentaService(
        IConfiguracionPagoService configuracionPagoService,
        ILogger<CreditoConfiguracionVentaService> logger,
        ICreditoRangoProductoService? creditoRangoProductoService = null,
        IRelojComercial? reloj = null)
    {
        _configuracionPagoService = configuracionPagoService;
        _logger = logger;
        _creditoRangoProductoService = creditoRangoProductoService;
        _reloj = reloj ?? RelojComercial.Sistema;
    }

    public async Task<CreditoConfiguracionVentaResultado> ResolverAsync(
        ConfiguracionCreditoVentaViewModel modelo,
        VentaViewModel? venta,
        CancellationToken cancellationToken = default)
    {
        if (!modelo.MetodoCalculo.HasValue)
        {
            return CreditoConfiguracionVentaResultado.Invalido(
                nameof(modelo.MetodoCalculo),
                "Debe seleccionar un método de cálculo.");
        }

        decimal? tasaGlobal = null;
        ParametrosCreditoCliente? parametrosCliente = null;

        if (modelo.MetodoCalculo == MetodoCalculoCredito.UsarCliente ||
            !modelo.TasaMensual.HasValue ||
            modelo.FuenteConfiguracion != FuenteConfiguracionCredito.Manual)
        {
            tasaGlobal = await _configuracionPagoService.ObtenerTasaInteresMensualCreditoPersonalAsync();
            if (tasaGlobal == null)
            {
                return CreditoConfiguracionVentaResultado.Invalido(string.Empty, TasaGlobalNoConfigurada, falta: FaltaConfiguracion.RecargoGeneral);
            }
        }

        if (modelo.MetodoCalculo == MetodoCalculoCredito.UsarCliente)
        {
            parametrosCliente = await _configuracionPagoService.ObtenerParametrosCreditoClienteAsync(
                modelo.ClienteId,
                tasaGlobal!.Value);

            if (!parametrosCliente.TieneConfiguracionPersonalizada)
            {
                return CreditoConfiguracionVentaResultado.Invalido(
                    nameof(modelo.MetodoCalculo),
                    "El cliente no tiene configuración de crédito personal. " +
                    "Configure el cliente con valores personalizados o seleccione otro método.");
            }
        }

        var anticipo = modelo.Anticipo ?? 0m;
        var gastosAdministrativos = modelo.GastosAdministrativos ?? 0m;
        var tasaMensual = modelo.TasaMensual;

        // Autoridad del monto: con venta asociada, su total real (leído de BD por el controller)
        // manda siempre sobre modelo.Monto, que llega desde un hidden manipulable en el navegador.
        // Sin venta (crédito standalone) se preserva el único escenario legítimo demostrado hoy:
        // el monto lo define el formulario.
        var montoAutoritativo = venta is not null ? venta.Total : modelo.Monto;

        // Fase 4.9 (D49-P1): en una venta pactada en USD el anticipo puede pagarse en dólares billete; su equivalente en pesos sale de la
        // cotización del pacto (una sola conversión). El servidor del crédito vuelve a calcularlo todo sobre la venta bloqueada.
        // Etapa 2 (decisión 4): anticipo mixto, la parte en pesos del formulario MÁS los billetes; el comando lleva la parte en pesos.
        var anticipoTotal = anticipo;
        if (modelo.AnticipoBilleteUsd is > 0m || modelo.AnticipoMixto)
        {
            if (venta?.MonedaComercial != CodigoMoneda.USD || venta.CotizacionPactada is not { } cotizacionPacto)
                return CreditoConfiguracionVentaResultado.Invalido(
                    nameof(modelo.AnticipoBilleteUsd),
                    "El anticipo en dólares billete solo corresponde a una venta pactada en dólares.");
            try
            {
                var billete = modelo.AnticipoBilleteUsd is > 0m ? modelo.AnticipoBilleteUsd : null;
                anticipoTotal = Moneda.PactoVentaUsd.CalcularAnticipo(anticipo, billete, cotizacionPacto, modelo.AnticipoMixto).Pesos;
                if (!modelo.AnticipoMixto)
                    anticipo = anticipoTotal;
            }
            catch (InvalidOperationException ex)
            {
                return CreditoConfiguracionVentaResultado.Invalido(nameof(modelo.AnticipoBilleteUsd), ex.Message);
            }
        }

        if (anticipoTotal > montoAutoritativo)
        {
            return CreditoConfiguracionVentaResultado.Invalido(
                nameof(modelo.Anticipo),
                "El anticipo no puede superar el total real de la venta.");
        }

        // Planes de la venta: resolucion canonica unica (personalizada del producto reemplaza a
        // la global; con varios productos rige la interseccion). Se resuelve para TODOS los
        // metodos de calculo porque la restriccion es del producto, no del origen de la tasa.
        var planesVenta = await _configuracionPagoService.ResolverPlanesCreditoPersonalAsync(
            venta?.Detalles?.Select(d => d.ProductoId) ?? Enumerable.Empty<int>());

        if (!planesVenta.EsValido)
        {
            return CreditoConfiguracionVentaResultado.Invalido(
                nameof(modelo.CantidadCuotas),
                planesVenta.MensajeRechazo!,
                motivo: MotivoRechazoConfiguracionCredito.Conflicto,
                falta: planesVenta.Falta);
        }

        // Plan de la cantidad de cuotas pedida (lookup puro; null si no esta habilitada).
        var planSeleccionado = planesVenta.BuscarPlan(modelo.CantidadCuotas);

        // La fuente Manual solo es legitima con el metodo Manual: de lo contrario un POST podria
        // declarar Manual para que se acepte la tasa que envia el navegador.
        var fuenteManualValida = modelo.FuenteConfiguracion == FuenteConfiguracionCredito.Manual &&
                                 modelo.MetodoCalculo == MetodoCalculoCredito.Manual;

        if (!tasaMensual.HasValue || !fuenteManualValida)
        {
            if (tasaGlobal == null)
            {
                tasaGlobal = await _configuracionPagoService.ObtenerTasaInteresMensualCreditoPersonalAsync();
                if (tasaGlobal == null)
                {
                    return CreditoConfiguracionVentaResultado.Invalido(string.Empty, TasaGlobalNoConfigurada, falta: FaltaConfiguracion.RecargoGeneral);
                }
            }

            if (modelo.FuenteConfiguracion == FuenteConfiguracionCredito.PorCliente)
            {
                parametrosCliente ??= await _configuracionPagoService.ObtenerParametrosCreditoClienteAsync(
                    modelo.ClienteId,
                    tasaGlobal.Value);

                // ML2: el cliente ya no es autoridad del porcentaje (Fase 4 del contrato congelado).
                // Sigue aportando el resto de los parametros no financieros (gastos administrativos);
                // el porcentaje sale siempre del plan de cuotas resuelto, igual que en la rama global.
                tasaMensual = planesVenta.RigeConfiguracionUnicaGlobal
                    ? tasaGlobal.Value
                    : planSeleccionado?.TasaMensual;
                gastosAdministrativos = modelo.GastosAdministrativos ?? parametrosCliente.GastosAdministrativos;
                _logger.LogInformation(
                    "Crédito {CreditoId}: Usando configuración del cliente {ClienteId} - Tasa: {Tasa}%, Gastos: ${Gastos}",
                    modelo.CreditoId, modelo.ClienteId, tasaMensual, gastosAdministrativos);
            }
            else
            {
                // Sin tabla de planes rige la tasa unica global (compatibilidad con dobles de test;
                // el resolutor productivo no emite este caso). Con planes, la tasa la decide el
                // servidor a partir del plan resuelto: nunca el navegador.
                if (planesVenta.RigeConfiguracionUnicaGlobal)
                {
                    tasaMensual = tasaGlobal.Value;
                }
                else
                {
                    // BuscarPlan ya trae el porcentaje resuelto por ConfiguracionPagoService, incluido
                    // el fallback al recargo global legacy cuando la fila global no tiene porcentaje
                    // propio. Si aun asi es null, es porque no hay fila global para esa cantidad (o
                    // tampoco hay recargo legacy configurado): configuracion invalida de verdad.
                    tasaMensual = planSeleccionado?.TasaMensual;
                }

                gastosAdministrativos = modelo.GastosAdministrativos ?? 0m;
                _logger.LogInformation(
                    "Crédito {CreditoId}: Usando configuración global - Tasa: {Tasa}%",
                    modelo.CreditoId, tasaMensual);
            }
        }
        else
        {
            if (modelo.MetodoCalculo == MetodoCalculoCredito.Manual &&
                (!tasaMensual.HasValue || tasaMensual.Value < 0))
            {
                return CreditoConfiguracionVentaResultado.Invalido(
                    nameof(modelo.TasaMensual),
                    "La tasa de interés no puede ser negativa en modo Manual.");
            }

            // El plan de cuotas es la autoridad del porcentaje, tambien en modo Manual. Sin tabla de
            // planes en absoluto (legado, solo dobles de test) se conserva la tasa que cargo el
            // operador: no hay otra autoridad a la que recurrir. Con tabla de planes, el porcentaje
            // SIEMPRE sale del plan resuelto (que ya incluye el fallback al recargo global legacy
            // cuando corresponde): el valor manual nunca actua como rescate, se descarta aunque el
            // plan no resuelva nada (ni porcentaje propio ni recargo legacy configurado).
            tasaMensual = planesVenta.RigeConfiguracionUnicaGlobal
                ? tasaMensual
                : planSeleccionado?.TasaMensual;

            _logger.LogInformation(
                "Crédito {CreditoId}: Configuración manual - Tasa: {Tasa}%, Gastos: ${Gastos}",
                modelo.CreditoId, tasaMensual, gastosAdministrativos);
        }

        var (cuotasMinPermitidas, cuotasMaxPermitidas, descripcionMetodo, perfilNombre) =
            await _configuracionPagoService.ResolverRangoCuotasAsync(
                modelo.MetodoCalculo.Value,
                modelo.PerfilCreditoSeleccionadoId,
                modelo.ClienteId);

        var rangoEfectivo = await ResolverRangoCreditoProductoAsync(
            venta,
            cuotasMinPermitidas,
            cuotasMaxPermitidas,
            cancellationToken);

        if (rangoEfectivo.Error is not null)
        {
            return CreditoConfiguracionVentaResultado.Invalido(
                nameof(modelo.CantidadCuotas),
                rangoEfectivo.Error,
                rangoEfectivo,
                MotivoRechazoConfiguracionCredito.Conflicto);
        }

        cuotasMinPermitidas = rangoEfectivo.Min;
        cuotasMaxPermitidas = rangoEfectivo.Max;

        var errorPlan = ValidarPlanSeleccionado(modelo, planesVenta, planSeleccionado, rangoEfectivo);
        if (errorPlan is not null)
        {
            return errorPlan;
        }

        if (modelo.CantidadCuotas < cuotasMinPermitidas || modelo.CantidadCuotas > cuotasMaxPermitidas)
        {
            // Si el tope lo impuso un producto es un conflicto con la venta; si es el rango propio
            // del metodo de calculo, es un dato mal elegido en el formulario.
            return CreditoConfiguracionVentaResultado.Invalido(
                nameof(modelo.CantidadCuotas),
                $"La cantidad de cuotas debe estar entre {cuotasMinPermitidas} y {cuotasMaxPermitidas} " +
                $"según el método '{descripcionMetodo}'.",
                rangoEfectivo,
                rangoEfectivo.ProductoIdRestrictivo.HasValue
                    ? MotivoRechazoConfiguracionCredito.Conflicto
                    : MotivoRechazoConfiguracionCredito.SolicitudInvalida);
        }

        // La 1ª cuota no puede vencer en el pasado (nacería vencida) ni a más de ~13 meses (error de tipeo de año).
        var errorFechaPrimeraCuota = ErrorFechaPrimeraCuota(modelo.FechaPrimeraCuota, _reloj.HoyComercial);
        if (errorFechaPrimeraCuota is not null)
        {
            return CreditoConfiguracionVentaResultado.Invalido(
                nameof(modelo.FechaPrimeraCuota),
                errorFechaPrimeraCuota,
                rangoEfectivo,
                MotivoRechazoConfiguracionCredito.SolicitudInvalida);
        }

        // F2: la decisión de cobrar la primera cuota solo es legítima si la 1ª cuota vence en la
        // fecha comercial actual (Argentina) y el medio es válido. El servidor NO confía en el
        // payload: si no vence hoy o el medio es inválido, la opción se descarta (no se persiste).
        // D5: el cheque no se acepta para cobrar cuotas; se rechaza explícito en vez de descartarlo en silencio.
        if (modelo.CobrarPrimeraCuota && MediosPagoCredito.EsCheque(modelo.MedioPagoPrimeraCuota))
        {
            return CreditoConfiguracionVentaResultado.Invalido(
                nameof(modelo.MedioPagoPrimeraCuota),
                MediosPagoCredito.MensajeChequeNoAdmitido,
                rangoEfectivo,
                MotivoRechazoConfiguracionCredito.SolicitudInvalida);
        }

        // Fase 4 (C-02): los gastos administrativos de un crédito en dólares no están definidos (pendiente del contador): se rechazan si se piden y no se
        // arrastran los de la configuración. El resto del circuito (planes, rango, anticipo en pesos) es el de siempre.
        if (modelo.Modalidad == ModalidadCredito.Dolares)
        {
            if (modelo.GastosAdministrativos is > 0m)
                return CreditoConfiguracionVentaResultado.Invalido(
                    nameof(modelo.GastosAdministrativos),
                    "Los gastos administrativos de un crédito en dólares todavía no están definidos (pendiente del contador).",
                    rangoEfectivo,
                    MotivoRechazoConfiguracionCredito.SolicitudInvalida);
            gastosAdministrativos = 0m;

            // Cobrar es la etapa 4.3: la primera cuota de un crédito en dólares no se cobra al confirmar.
            if (modelo.CobrarPrimeraCuota)
                return CreditoConfiguracionVentaResultado.Invalido(
                    nameof(modelo.CobrarPrimeraCuota),
                    "El cobro de la primera cuota al confirmar todavía no está disponible para créditos en dólares.",
                    rangoEfectivo,
                    MotivoRechazoConfiguracionCredito.SolicitudInvalida);
        }

        var (cobrarPrimeraCuota, medioPrimeraCuota) = ResolverDecisionPrimeraCuota(modelo);

        var comando = new ConfiguracionCreditoComando
        {
            CreditoId                   = modelo.CreditoId,
            VentaId                     = modelo.VentaId,
            Monto                       = montoAutoritativo,
            Anticipo                    = anticipo,
            CantidadCuotas              = modelo.CantidadCuotas,
            // ML2.1: a esta altura ya se rechazo toda combinacion con porcentaje invalido (Fase 5,
            // gate arriba). Nunca coalesce a 0 en silencio: si esta invariante se rompiera, el
            // comando debe fallar ruidosamente en vez de persistir un 0% no configurado.
            TasaMensual                 = tasaMensual ?? throw new InvalidOperationException(
                "TasaMensual no deberia ser null luego de validar el plan de cuotas."),
            GastosAdministrativos       = gastosAdministrativos,
            FechaPrimeraCuota           = modelo.FechaPrimeraCuota,
            MetodoCalculo               = modelo.MetodoCalculo.Value,
            FuenteConfiguracion         = modelo.FuenteConfiguracion,
            PerfilCreditoAplicadoId     = modelo.PerfilCreditoSeleccionadoId,
            PerfilCreditoAplicadoNombre = perfilNombre,
            CuotasMinPermitidas         = cuotasMinPermitidas,
            CuotasMaxPermitidas         = cuotasMaxPermitidas,
            FuenteRestriccionCuotasSnap = rangoEfectivo.ProductoIdRestrictivo.HasValue ? "Producto" : "Global",
            ProductoIdRestrictivoSnap   = rangoEfectivo.ProductoIdRestrictivo,
            MaxCuotasBaseSnap           = rangoEfectivo.MaxBase,
            CobrarPrimeraCuota          = cobrarPrimeraCuota,
            MedioPagoPrimeraCuota       = medioPrimeraCuota,
            Modalidad                   = modelo.Modalidad,
            AceptaDolares               = modelo.AceptaDolares,
            TipoCambioAceptadoId        = modelo.TipoCambioAceptadoId,
            AnticipoBilleteUsd          = modelo.AnticipoBilleteUsd is > 0m ? modelo.AnticipoBilleteUsd : null,
            AnticipoMixto               = modelo.AnticipoMixto,
            CotizacionPactoMostradaId   = modelo.CotizacionPactoMostradaId
        };

        return CreditoConfiguracionVentaResultado.Valido(comando, rangoEfectivo);
    }

    /// <summary>
    /// Valida la decisión de cobro inmediato de la primera cuota contra la fecha comercial actual
    /// (Argentina) y la lista de medios permitidos. Server-authoritative: el payload no puede forzar
    /// la opción si la primera cuota no vence hoy o el medio no es válido.
    /// </summary>
    private (bool Cobrar, string? Medio) ResolverDecisionPrimeraCuota(ConfiguracionCreditoVentaViewModel modelo)
    {
        if (!modelo.CobrarPrimeraCuota)
            return (false, null);

        if (!modelo.FechaPrimeraCuota.HasValue ||
            DateOnly.FromDateTime(modelo.FechaPrimeraCuota.Value) != _reloj.HoyComercial)
            return (false, null);

        var medio = modelo.MedioPagoPrimeraCuota?.Trim();
        if (!MediosPagoCredito.TryNormalizar(medio, out var canonico))
            return (false, null);

        return (true, canonico);
    }

    /// <summary>
    /// Gates sobre el plan de la cantidad de cuotas pedida. Devuelve null si el plan es utilizable.
    /// </summary>
    internal static string? ErrorFechaPrimeraCuota(DateTime? fecha, DateOnly hoyComercial)
    {
        if (!fecha.HasValue)
            return "Debe indicar la fecha de la primera cuota.";

        var dia = DateOnly.FromDateTime(fecha.Value);
        if (dia < hoyComercial)
            return "La fecha de la primera cuota no puede ser anterior a hoy.";
        if (dia > hoyComercial.AddDays(400))
            return "La fecha de la primera cuota no puede superar los 400 días desde hoy.";

        return null;
    }

    private static CreditoConfiguracionVentaResultado? ValidarPlanSeleccionado(
        ConfiguracionCreditoVentaViewModel modelo,
        PlanesCreditoPersonalResultado planesVenta,
        PlanCuotaCreditoPersonal? planSeleccionado,
        CreditoRangoProductoResultado rangoEfectivo)
    {
        // Gate de planes: la cantidad debe pertenecer a la interseccion real de los productos.

        // Se aplica a todos los metodos de calculo, incluido el Manual, y ANTES del rango min/max:

        // cuando rige una tabla de planes el conjunto discreto manda sobre el intervalo continuo,

        // y el rechazo es siempre "cuota no disponible para estos productos" (conflicto).

        if (!planesVenta.RigeConfiguracionUnicaGlobal &&

            planSeleccionado is null)

        {

            var habilitadas = string.Join(", ", planesVenta.Planes.Select(p => p.CantidadCuotas));

            return CreditoConfiguracionVentaResultado.Invalido(

                nameof(modelo.CantidadCuotas),

                $"La cantidad de cuotas {modelo.CantidadCuotas} no esta habilitada para Credito personal " +

                $"con los productos de esta venta. Cantidades disponibles: {habilitadas}.",

                rangoEfectivo,

                MotivoRechazoConfiguracionCredito.Conflicto);

        }



        // Un plan activo sin porcentaje resuelto (ni propio ni heredado del recargo global legacy —

        // BuscarPlan ya intento ambos en ConfiguracionPagoService) es configuracion invalida, nunca

        // "0% silencioso". Se valida el plan en si (no la variable tasaMensual ya resuelta arriba)

        // para cubrir los tres metodos de calculo por igual.

        if (!planesVenta.RigeConfiguracionUnicaGlobal &&

            planSeleccionado!.TasaMensual is null)

        {

            return CreditoConfiguracionVentaResultado.Invalido(

                nameof(modelo.CantidadCuotas),

                $"El plan de {modelo.CantidadCuotas} cuotas no tiene recargo propio y tampoco hay recargo general. " +

                "Cargá uno de los dos en Configuración → Créditos y mora → Crédito personal antes de vender en esa cantidad de cuotas.",

                rangoEfectivo,

                MotivoRechazoConfiguracionCredito.Conflicto);

        }

        return null;
    }

    private async Task<CreditoRangoProductoResultado> ResolverRangoCreditoProductoAsync(
        VentaViewModel? venta,
        int minBase,
        int maxBase,
        CancellationToken cancellationToken)
    {
        if (venta is null || _creditoRangoProductoService is null)
        {
            return CreditoRangoProductoResultado.SinRestriccion(minBase, maxBase);
        }

        return await _creditoRangoProductoService.ResolverAsync(
            venta,
            TipoPago.CreditoPersonal,
            minBase,
            maxBase,
            cancellationToken);
    }
}
