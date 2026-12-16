using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;
using TheBuryProject.Services.Moneda;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Services;

public sealed class CreditoSimulacionVentaService : ICreditoSimulacionVentaService
{
    private const string TasaGlobalNoConfigurada = CreditoConfiguracionVentaService.TasaGlobalNoConfigurada;

    // ML6.1 — Contrato congelado: el plan de cuotas es la ÚNICA fuente del porcentaje que este
    // servicio reporta. Nunca "Producto"/"Perfil"/"Cliente"/"Manual"/"Global": esas etiquetas
    // describían de dónde salía la DISPONIBILIDAD de cantidades (Origen), no de dónde salía el %,
    // que siempre resuelve ResolverTasaDelPlanOTasaGlobalAsync contra el mismo plan.
    private const string FuentePorcentajePlan = "Plan";

    private readonly IFinancialCalculationService _financialService;
    private readonly IConfiguracionPagoService? _configuracionPagoService;
    private readonly IClienteAptitudService? _aptitudService;
    private readonly IVentaService? _ventaService;
    private readonly ICreditoRangoProductoService? _creditoRangoProductoService;
    private readonly ICompuertaCreditosDolarizados? _compuerta;
    private readonly ICotizacionDeudaProvider? _cotizaciones;
    private readonly IHabilitacionCreditosDolares? _habilitacionDolares;

    public CreditoSimulacionVentaService(
        IFinancialCalculationService financialService,
        IConfiguracionPagoService? configuracionPagoService,
        IClienteAptitudService? aptitudService = null,
        IVentaService? ventaService = null,
        ICreditoRangoProductoService? creditoRangoProductoService = null,
        ICompuertaCreditosDolarizados? compuerta = null,
        ICotizacionDeudaProvider? cotizaciones = null,
        IHabilitacionCreditosDolares? habilitacionDolares = null)
    {
        _habilitacionDolares = habilitacionDolares;
        _compuerta = compuerta;
        _cotizaciones = cotizaciones;
        _financialService = financialService;
        _configuracionPagoService = configuracionPagoService;
        _aptitudService = aptitudService;
        _ventaService = ventaService;
        _creditoRangoProductoService = creditoRangoProductoService;
    }

    public async Task<CreditoSimulacionVentaResultado> SimularAsync(
        CreditoSimulacionVentaRequest request,
        CancellationToken cancellationToken = default)
    {
        var anticipoVal = request.Anticipo ?? 0m;
        var gastosVal = request.GastosAdministrativos ?? 0m;

        // Validaciones baratas primero: no dependen de la venta ni de config (evita resolver
        // la tasa/plan solo para descartar el resultado por un dato de entrada inválido).
        if (anticipoVal < 0)
            return CreditoSimulacionVentaResultado.Invalido("El anticipo no puede ser negativo.");
        if (request.Cuotas <= 0)
            return CreditoSimulacionVentaResultado.Invalido("Ingresá una cantidad de cuotas mayor a cero.");
        if (gastosVal < 0)
            return CreditoSimulacionVentaResultado.Invalido("Los gastos administrativos no pueden ser negativos.");

        // Fase 4: un plan en dólares solo se simula con la compuerta abierta y una cotización vigente; los gastos administrativos en dólares
        // esperan la definición del contador (C-02) y por ahora no se admiten (no se inventa su conversión).
        CotizacionDeuda? cotizacionUsd = null;
        CondicionesPlanDolares? condicionesUsd = null;
        if (request.Modalidad == TheBuryProject.Models.Enums.ModalidadCredito.Dolares)
        {
            if (gastosVal != 0m)
                return CreditoSimulacionVentaResultado.Invalido(
                    "Los gastos administrativos de un crédito en dólares salen de la configuración del plan, no del formulario.");
            if (_compuerta is null || _cotizaciones is null)
                return CreditoSimulacionVentaResultado.Invalido(ReglaInstalacionDolares.MotivoNoAutorizada);

            var motivo = await _compuerta.MotivoDeBloqueoAsync(OperacionCreditoDolares.Otorgar, null, cancellationToken);
            if (motivo is not null)
                return CreditoSimulacionVentaResultado.Invalido(motivo);

            // C-15 (revisión de Codex): no se ofrecen condiciones que no se pueden contratar: el plan elegido debe admitir dólares (y el usuario tener el permiso).
            if (_habilitacionDolares is null)
                return CreditoSimulacionVentaResultado.Invalido(ReglaInstalacionDolares.MotivoNoAutorizada);
            if (await _habilitacionDolares.MotivoParaOtorgarAsync(request.Cuotas, cancellationToken) is { } motivoHabilitacion)
                return CreditoSimulacionVentaResultado.Invalido(motivoHabilitacion);

            cotizacionUsd = await _cotizaciones.ObtenerAsync(cancellationToken);
            if (cotizacionUsd is null || cotizacionUsd.Estado != EstadoCotizacionDolar.Vigente)
                return CreditoSimulacionVentaResultado.Invalido(CompuertaCreditosDolarizados.MotivoSinCotizacionVigente);

            // 4.7: condiciones propias de dólares del plan (tasa y gastos), las mismas que aplicará el otorgamiento.
            condicionesUsd = await _habilitacionDolares.ObtenerCondicionesAsync(request.Cuotas, cancellationToken);
            if (condicionesUsd is null)
                return CreditoSimulacionVentaResultado.Invalido(PermisoCreditosDolares.MotivoPlanSinTasa(request.Cuotas));
        }

        // Autoridad del monto: con VentaId, el total real de la venta manda siempre sobre
        // cualquier totalVenta que haya mandado el navegador (hidden manipulado, DevTools, etc.).
        // Sin VentaId se preserva el único escenario legítimo demostrado hoy: el total lo manda
        // el caller directamente (no hay venta contra la que verificarlo).
        VentaViewModel? venta = null;
        decimal totalVentaVal;
        if (request.VentaId.HasValue)
        {
            venta = _ventaService is null ? null : await _ventaService.GetByIdAsync(request.VentaId.Value);
            if (venta is null)
                return CreditoSimulacionVentaResultado.Invalido("No se encontró la venta indicada.");

            totalVentaVal = venta.Total;
        }
        else
        {
            totalVentaVal = request.TotalVenta;
        }

        // Fase 4.9 (D49-P1): venta pactada en USD. El anticipo (pesos o billetes) se convierte una vez a la cotización del pacto, que es también la
        // de origen de un crédito en dólares; el capital en US$ es el total pactado menos el anticipo en US$ (misma aritmética que la configuración).
        PactoVentaUsd.AnticipoPacto? anticipoPacto = null;
        decimal? totalPactadoUsd = null;
        if (venta is { MonedaComercial: CodigoMoneda.USD, CotizacionPactada: { } cotizacionPacto, CotizacionPactadaId: { } cotizacionPactoId, TotalPactadoUsd: { } pactado })
        {
            try
            {
                anticipoPacto = PactoVentaUsd.CalcularAnticipo(anticipoVal, request.AnticipoBilleteUsd, cotizacionPacto, request.AnticipoMixto);
            }
            catch (InvalidOperationException ex)
            {
                return CreditoSimulacionVentaResultado.Invalido(ex.Message);
            }
            if (anticipoPacto.Usd > pactado || PactoVentaUsd.CapitalUsd(pactado, anticipoPacto) < 0.01m)
                return CreditoSimulacionVentaResultado.Invalido("El anticipo cubre todo el total pactado: no queda capital para financiar.");
            anticipoVal = anticipoPacto.Pesos;
            totalPactadoUsd = pactado;
            if (cotizacionUsd is not null)
            {
                if (cotizacionUsd.Id != cotizacionPactoId)
                    return CreditoSimulacionVentaResultado.Invalido(
                        "La cotización del dólar cambió desde que se pactó la venta: abrí la venta, revisá los importes y guardala otra vez.");
            }
        }
        else if (request.AnticipoBilleteUsd is not null || request.AnticipoMixto)
        {
            return CreditoSimulacionVentaResultado.Invalido("El anticipo en dólares billete solo corresponde a una venta pactada en dólares.");
        }

        // Resolución de planes sin venta persistida (p. ej. Cotización): mismos productos/cliente
        // que usaría una venta real, para no reconstruir la precedencia plan/cliente/global en un
        // calculator paralelo. Solo aplica cuando el caller no tiene aún una venta contra la cual
        // resolver (con VentaId, venta.Detalles/venta.ClienteId ya cubren este rol).
        var productoIdsEfectivos = venta is not null
            ? venta.Detalles?.Select(d => d.ProductoId) ?? Enumerable.Empty<int>()
            : request.ProductoIds ?? Enumerable.Empty<int>();
        var productoIdsLista = productoIdsEfectivos as IReadOnlyCollection<int> ?? productoIdsEfectivos.ToList();
        var clienteIdEfectivo = venta?.ClienteId ?? request.ClienteId;
        var hayContextoDeProductos = venta is not null || productoIdsLista.Count > 0;

        if (totalVentaVal <= 0)
            return CreditoSimulacionVentaResultado.Invalido("El monto total de la venta debe ser mayor a cero.");
        if (anticipoVal > totalVentaVal)
            return CreditoSimulacionVentaResultado.Invalido("El anticipo no puede superar el total de la venta.");

        // ML6.1 — Contrato congelado (Fase 3): el plan de cuotas es la ÚNICA fuente del porcentaje,
        // siempre. request.TasaMensual/MetodoCalculo/FuenteConfiguracion nunca vuelven a pisarlo —
        // ni siquiera con FuenteConfiguracion+MetodoCalculo ambos Manual (contrato previo a ML6.1,
        // ya inalcanzable desde la UI real de Configurar Venta desde ML6). MetodoCalculo/
        // FuenteConfiguracion siguen decidiendo SOLO qué validación de contexto aplica (p. ej. si
        // hace falta un cliente), nunca de dónde sale la tasa.
        decimal tasaVal;
        // CSR-ML4: mismo criterio que tasaVal — sale del plan resuelto server-side, nunca del
        // request/browser (no hay ningún campo de request que lo transporte: ver P10).
        IReadOnlyList<int> cuotasSinRecargoVal;

        if (hayContextoDeProductos)
        {
            if (_configuracionPagoService is null)
                return CreditoSimulacionVentaResultado.Invalido(TasaGlobalNoConfigurada);

            var planesVenta = await _configuracionPagoService.ResolverPlanesCreditoPersonalAsync(productoIdsLista);

            if (!planesVenta.EsValido)
            {
                return CreditoSimulacionVentaResultado.Invalido(
                    planesVenta.MensajeRechazo ??
                    "No hay planes de Crédito Personal disponibles para los productos de esta venta.");
            }

            if (!planesVenta.RigeConfiguracionUnicaGlobal && planesVenta.BuscarPlan(request.Cuotas) is null)
            {
                return CreditoSimulacionVentaResultado.Invalido(
                    $"La cantidad de cuotas {request.Cuotas} no está habilitada para Crédito personal " +
                    "con los productos de esta venta.");
            }

            // El rango por cantidad de unidades pedidas solo aplica cuando hay una venta real
            // (usa VentaDetalle.Cantidad). Sin venta (p. ej. Cotización) el propio caller ya validó
            // el producto bloqueante/tope de cuotas contra IProductoCreditoRestriccionService.
            if (venta is not null && _creditoRangoProductoService is not null)
            {
                var rango = await _creditoRangoProductoService.ResolverAsync(
                    venta, TipoPago.CreditoPersonal, 1, 120, cancellationToken);
                if (rango.Error is not null)
                    return CreditoSimulacionVentaResultado.Invalido(rango.Error);
            }

            // El plan de cuotas resuelto es la autoridad primaria del porcentaje, tambien en
            // simulacion (misma regla que CreditoConfiguracionVentaService.ResolverAsync).
            // Cliente/Perfil/Producto no aportan ni sustituyen el porcentaje: todos los orígenes
            // (Cliente/Producto-Mixto/Global) usan exactamente el mismo resolutor
            // (ResolverTasaDelPlanOTasaGlobalAsync) contra el mismo plan de cuotas — Origen
            // (Cliente/Producto/Mixto/Global) es la disponibilidad de cantidades, NUNCA la fuente
            // financiera. Sin tabla de planes en absoluto (legado RigeConfiguracionUnicaGlobal,
            // solo dobles de test) rige la tasa unica global directamente; con tabla de planes, el
            // porcentaje sale de BuscarPlan (que ya intento el fallback al recargo global legacy
            // dentro de ConfiguracionPagoService) — null a esta altura es configuracion invalida
            // de verdad, ni propia ni heredada.
            if ((request.MetodoCalculo == MetodoCalculoCredito.UsarCliente ||
                 request.FuenteConfiguracion == FuenteConfiguracionCredito.PorCliente) &&
                !clienteIdEfectivo.HasValue)
            {
                return CreditoSimulacionVentaResultado.Invalido(
                    "Se requiere un cliente para resolver la configuración de Crédito personal por cliente.");
            }

            var (tasaPlan, errorPlan) = await ResolverTasaDelPlanOTasaGlobalAsync(planesVenta, request.Cuotas);
            if (errorPlan is not null)
                return CreditoSimulacionVentaResultado.Invalido(errorPlan);

            tasaVal = tasaPlan!.Value;

            // CSR-ML4: la lista viaja junto al mismo plan ya resuelto arriba (planesVenta) — no se
            // vuelve a consultar la configuracion. RigeConfiguracionUnicaGlobal (legado, sin tabla
            // de planes) nunca tiene exclusiones: BuscarPlan da null y cae al default vacio.
            cuotasSinRecargoVal = planesVenta.BuscarPlan(request.Cuotas)?.CuotasSinRecargo ?? Array.Empty<int>();
        }
        else
        {
            // ML8 — Sin venta y sin ProductoIds: no hay contexto de productos contra el cual
            // resolver un plan. Auditado (ML8/Fase 1): el único caller histórico de este fallback
            // era GET /Credito/Simular, retirado antes de ML8 (hoy solo redirige a Index, ya no
            // llama a este service); CreditoController.SimularPlanVenta siempre llega con ventaId
            // desde toda navegación real (Venta/Details, VentaController); CotizacionPagoCalculator
            // siempre pasa ProductoIds. Sin caller productivo, este fallback ya no resuelve nada:
            // devuelve inválido en vez de usar el escalar global legacy
            // (ConfiguracionPago.TasaInteresMensualCreditoPersonal) como si fuera el porcentaje
            // vigente (contrato ML2.1/ML6.1: el plan de cuotas es la única autoridad).
            return CreditoSimulacionVentaResultado.Invalido(
                "No hay contexto suficiente para calcular Crédito Personal: se requiere una venta " +
                "o los productos de la operación.");
        }

        if (tasaVal < 0)
            return CreditoSimulacionVentaResultado.Invalido("La tasa mensual no puede ser negativa.");

        var fecha = DateTime.TryParse(request.FechaPrimeraCuota, out var parsed)
            ? parsed
            : RelojComercial.Sistema.InicioDiaComercial.AddMonths(1);

        cancellationToken.ThrowIfCancellationRequested();

        var semaforo = _aptitudService != null
            ? await _aptitudService.GetSemaforoFinancieroAsync()
            : new SemaforoFinancieroViewModel();

        // Pesos: exactamente como siempre. Dólares (C-02): el monto financiado en pesos se convierte UNA vez y el mismo motor arma el plan en USD
        // (anticipo ya descontado, sin gastos); las cuotas y totales quedan en dólares y se informa su equivalente en pesos.
        var esDolares = cotizacionUsd is not null;
        var financiadoPesos = totalVentaVal - anticipoVal;
        if (esDolares)
            tasaVal = condicionesUsd!.TasaMensualUsd;
        // 4.7: los gastos financiados se convierten UNA vez a la cotización (la misma que acepta el cliente y queda como origen) y van aparte.
        var gastosUsd = esDolares && condicionesUsd!.FinanciarGastos
            ? CreditoDolaresCalculador.ConvertirFinanciadoAUsd(condicionesUsd.GastosAdministrativosPesos, cotizacionUsd!.Compra)
            : 0m;
        var capitalUsdPlan = esDolares
            ? anticipoPacto is not null
                ? PactoVentaUsd.CapitalUsd(totalPactadoUsd!.Value, anticipoPacto)
                : CreditoDolaresCalculador.ConvertirFinanciadoAUsd(financiadoPesos, cotizacionUsd!.Compra)
            : 0m;
        var plan = esDolares
            ? _financialService.SimularPlanCredito(
                capitalUsdPlan,
                0m, request.Cuotas, tasaVal, 0m, fecha, semaforo.RatioVerdeMax, semaforo.RatioAmarilloMax, cuotasSinRecargoVal)
            : _financialService.SimularPlanCredito(
                totalVentaVal,
                anticipoVal,
                request.Cuotas,
                tasaVal,
                gastosVal,
                fecha,
                semaforo.RatioVerdeMax,
                semaforo.RatioAmarilloMax,
                cuotasSinRecargoVal);

        var cuotasUsd = esDolares
            ? CreditoDolaresCalculador.PlanConGastos(plan.Cuotas.Select(c => (c.NumeroCuota, c.Capital, c.Interes)), gastosUsd)
            : null;
        var totalPlanUsd = cuotasUsd?.Sum(c => c.Total);

        return CreditoSimulacionVentaResultado.Valido(new CreditoSimulacionVentaJson
        {
            moneda                = esDolares ? "USD" : null,
            cotizacion            = esDolares ? cotizacionUsd!.Compra : null,
            cotizacionId          = esDolares ? cotizacionUsd!.Id : null,
            montoFinanciadoPesos  = esDolares ? financiadoPesos : null,
            // 4.6: el equivalente informado es el de la PRIMERA cuota real del plan (la estimada redondea el promedio y puede no coincidir con ninguna cuota).
            cuotaEstimadaEquivalentePesos = esDolares ? CreditoDolaresCalculador.ImporteEnPesos(cuotasUsd!.FirstOrDefault()?.Total ?? plan.CuotaEstimada, cotizacionUsd!.Compra) : null,
            totalAPagarEquivalentePesos   = esDolares ? CreditoDolaresCalculador.ImporteEnPesos(totalPlanUsd!.Value, cotizacionUsd!.Compra) : null,
            gastosAdministrativosDeclaradosPesos = esDolares ? condicionesUsd!.GastosAdministrativosPesos : null,
            gastosFinanciados     = esDolares ? condicionesUsd!.FinanciarGastos : null,
            totalPactadoUsd       = totalPactadoUsd,
            anticipoUsd           = anticipoPacto?.Usd,
            anticipoBilleteUsd    = anticipoPacto?.Billete,
            capitalPactoUsd       = anticipoPacto is null ? null : PactoVentaUsd.CapitalUsd(totalPactadoUsd!.Value, anticipoPacto),
            cotizacionPacto       = venta?.CotizacionPactada is { } qPacto && anticipoPacto is not null ? qPacto : null,
            cotizacionPactoId     = anticipoPacto is not null ? venta?.CotizacionPactadaId : null,
            totalVenta            = totalVentaVal,
            anticipo              = anticipoVal,
            montoFinanciado       = plan.MontoFinanciado,
            // Cierre 4.7: en dólares la cuota informada es la PRIMERA real del plan, con los gastos financiados (antes el resumen mostraba la cuota sin gastos).
            cuotaEstimada         = esDolares ? cuotasUsd!.FirstOrDefault()?.Total ?? plan.CuotaEstimada : plan.CuotaEstimada,
            tasaAplicada          = plan.TasaAplicada,
            interesTotal          = plan.InteresTotal,
            totalAPagar           = plan.TotalAPagar,
            gastosAdministrativos = esDolares ? gastosUsd : plan.GastosAdministrativos,
            totalPlan             = esDolares ? totalPlanUsd!.Value : plan.TotalPlan,
            fechaPrimerPago       = plan.FechaPrimerPago.ToString("yyyy-MM-dd"),
            fuentePorcentaje      = FuentePorcentajePlan,
            cuotas                = esDolares
                ? cuotasUsd!.Select(c => new CreditoSimulacionCuotaJson
                {
                    numeroCuota = c.NumeroCuota,
                    capital     = c.Capital,
                    interes     = c.Interes,
                    gastos      = c.Gastos,
                    total       = c.Total
                }).ToArray()
                : plan.Cuotas.Select(c => new CreditoSimulacionCuotaJson
                {
                    numeroCuota = c.NumeroCuota,
                    capital     = c.Capital,
                    interes     = c.Interes,
                    total       = c.Total
                }).ToArray(),
            // CSR-ML6: metadata del plan (qué cuotas se configuraron sin recargo), no inferida del
            // vector. Viaja tal cual la resolvió el plan de cuotas más arriba (cuotasSinRecargoVal).
            cuotasSinRecargo      = cuotasSinRecargoVal,
            semaforoEstado        = plan.SemaforoEstado,
            semaforoMensaje       = plan.SemaforoMensaje,
            mostrarMsgIngreso     = plan.MostrarMsgIngreso,
            mostrarMsgAntiguedad  = plan.MostrarMsgAntiguedad
        });
    }

    /// <summary>
    /// Resuelve el porcentaje financiero desde el plan de cuotas (autoridad primaria). Sin tabla
    /// de planes en absoluto (legado, solo dobles de test) usa la tasa unica global directamente.
    /// Con tabla de planes, el porcentaje sale de BuscarPlan — que ya intento el fallback al
    /// recargo global legacy dentro de ConfiguracionPagoService cuando la fila global no tenia
    /// porcentaje propio; un null a esta altura es configuracion invalida de verdad.
    /// </summary>
    private async Task<(decimal? Tasa, string? Error)> ResolverTasaDelPlanOTasaGlobalAsync(
        PlanesCreditoPersonalResultado planesVenta,
        int cuotas)
    {
        if (planesVenta.RigeConfiguracionUnicaGlobal)
        {
            var tasaGlobal = await _configuracionPagoService!.ObtenerTasaInteresMensualCreditoPersonalAsync();
            return tasaGlobal is null ? (null, TasaGlobalNoConfigurada) : (tasaGlobal.Value, null);
        }

        var tasaPlan = planesVenta.BuscarPlan(cuotas)?.TasaMensual;
        return tasaPlan.HasValue
            ? (tasaPlan.Value, null)
            : (null, $"El plan de cuotas para {cuotas} cuotas no tiene un porcentaje financiero configurado.");
    }
}
