using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Exceptions;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// B-9: guardar un presupuesto en dólares sin cotización del dólar vigente se rechaza con el mensaje de siempre y dice qué falta (el dólar
/// de hoy), para que el cotizador ofrezca «Configurar el dólar de hoy». Un rechazo por otra causa no lo dice; con cotización vigente se guarda.
/// </summary>
public sealed partial class CotizacionServicePersistenceTests
{
    private const string MotivoSinVigente = "no hay una cotización del dólar vigente.";

    [Fact]
    public async Task PresupuestoUsd_SinCotizacionVigente_ElCalculoLoRechaza_MismoMensaje_YDiceQueFaltaElDolarDeHoy()
    {
        var servicio = ConSimulacion(new CotizacionSimulacionResultado
        {
            Exitoso = false,
            Errores = { "No se puede calcular el presupuesto en dólares: " + MotivoSinVigente },
            Moneda = new CotizacionSimulacionMoneda { Moneda = CodigoMoneda.USD, Disponible = false, Motivo = MotivoSinVigente },
            Falta = FaltaConfiguracion.CotizacionDolar
        });

        var ex = await Assert.ThrowsAsync<ConfiguracionFaltanteException>(() => servicio.CrearAsync(PedidoUsd(), "carlos"));

        Assert.Equal("No se puede calcular el presupuesto en dólares: no hay una cotización del dólar vigente.", ex.Message);
        Assert.Equal(FaltaConfiguracion.CotizacionDolar, ex.Falta);
        Assert.Equal(0, await _context.Cotizaciones.CountAsync());
    }

    // El cálculo salió, pero sin una cotización para pactar (guarda del pacto): mismo tratamiento si la causa es que no hay vigente.
    [Fact]
    public async Task PresupuestoUsd_SinCotizacionParaPactar_MismoMensaje_YDiceQueFaltaElDolarDeHoy()
    {
        var servicio = ConSimulacion(SimulacionUsd(
            new CotizacionSimulacionMoneda { Moneda = CodigoMoneda.USD, Disponible = false, Motivo = MotivoSinVigente }, FaltaConfiguracion.CotizacionDolar));

        var ex = await Assert.ThrowsAsync<ConfiguracionFaltanteException>(() => servicio.CrearAsync(PedidoUsd(), "carlos"));

        Assert.Equal("No se puede guardar el presupuesto en dólares: no hay una cotización del dólar vigente.", ex.Message);
        Assert.Equal(FaltaConfiguracion.CotizacionDolar, ex.Falta);
        Assert.Equal(0, await _context.Cotizaciones.CountAsync());
    }

    [Fact]
    public async Task PresupuestoUsd_RechazadoPorOtraCausa_NoDiceQueFalteConfigurar()
    {
        const string motivo = "No se puede calcular el presupuesto en dólares: no tenés permiso para pactar ventas en dólares.";
        var calculo = ConSimulacion(new CotizacionSimulacionResultado { Exitoso = false, Errores = { motivo } });
        var pacto = ConSimulacion(SimulacionUsd(
            new CotizacionSimulacionMoneda { Moneda = CodigoMoneda.USD, Disponible = false, Motivo = "no tenés permiso para pactar ventas en dólares." }, null));

        // ThrowsAsync exige el tipo exacto: una InvalidOperationException común, no el rechazo por configuración faltante.
        var exCalculo = await Assert.ThrowsAsync<InvalidOperationException>(() => calculo.CrearAsync(PedidoUsd(), "carlos"));
        var exPacto = await Assert.ThrowsAsync<InvalidOperationException>(() => pacto.CrearAsync(PedidoUsd(), "carlos"));

        Assert.Equal(motivo, exCalculo.Message);
        Assert.Equal("No se puede guardar el presupuesto en dólares: no tenés permiso para pactar ventas en dólares.", exPacto.Message);
        Assert.Null(ConfiguracionFaltanteException.De(exCalculo));
        Assert.Null(ConfiguracionFaltanteException.De(exPacto));
    }

    [Fact]
    public async Task PresupuestoUsd_ConCotizacionVigente_SeGuardaPactadoComoSiempre()
    {
        var registro = new DolarCotizacion
        {
            Tipo = TipoDolar.Oficial, Fuente = FuenteCotizacionDolar.DolarApi, Origen = OrigenCotizacionDolar.Automatica,
            Compra = 1_000m, Venta = 1_040m, FechaDatoUtc = DateTime.UtcNow, RegistradaUtc = DateTime.UtcNow, UltimaVerificacionUtc = DateTime.UtcNow
        };
        _context.CotizacionesDolar.Add(registro);
        await _context.SaveChangesAsync();
        var servicio = ConSimulacion(SimulacionUsd(new CotizacionSimulacionMoneda
        {
            Moneda = CodigoMoneda.USD, Disponible = true, Cotizacion = 1_000m, CotizacionId = registro.Id, Fuente = "Dólar oficial comprador · DolarApi",
            FechaUtc = DateTime.UtcNow
        }, null));

        var resultado = await servicio.CrearAsync(PedidoUsd(mostrada: registro.Id), "carlos");

        var guardada = await _context.Cotizaciones.AsNoTracking().SingleAsync(c => c.Id == resultado.Id);
        Assert.Equal((CodigoMoneda.USD, (decimal?)1_000m, (int?)registro.Id), (guardada.MonedaComercial, guardada.CotizacionPactada, guardada.CotizacionPactadaId));
    }

    private CotizacionService ConSimulacion(CotizacionSimulacionResultado simulacion) =>
        new(_context, new CalculadoraFija(simulacion), PermisosCurrentUserService.ConDescuentos(), NullLogger<CotizacionService>.Instance);

    private CotizacionCrearRequest PedidoUsd(int? mostrada = null) => new()
    {
        Simulacion = new CotizacionSimulacionRequest
        {
            ClienteId = _cliente.Id,
            MonedaComercial = CodigoMoneda.USD,
            Productos = { new CotizacionProductoRequest { ProductoId = _producto.Id, Cantidad = 1 } }
        },
        OpcionSeleccionada = new CotizacionOpcionPagoSeleccionadaRequest { MedioPago = CotizacionMedioPagoTipo.Efectivo, Plan = "1 pago", CantidadCuotas = 1 },
        CotizacionPactoMostradaId = mostrada
    };

    /// <summary>Un cálculo exitoso de $ 100 (US$ 0,10 a $ 1.000) con la moneda y la falta indicadas.</summary>
    private CotizacionSimulacionResultado SimulacionUsd(CotizacionSimulacionMoneda moneda, FaltaConfiguracion? falta) => new()
    {
        Exitoso = true,
        FechaCalculo = RelojComercial.Sistema.InicioDiaComercial,
        Subtotal = 100m,
        TotalBase = 100m,
        TotalProductos = 100m,
        Moneda = moneda,
        Falta = falta,
        Productos =
        {
            new CotizacionProductoResultado
            {
                ProductoId = _producto.Id, Codigo = "P-COT", Nombre = "Producto cotizado", Cantidad = 1, PrecioUnitario = 100m, Subtotal = 100m,
                PrecioUnitarioUsd = moneda.Cotizacion is null ? null : 0.10m
            }
        },
        OpcionesPago =
        {
            new CotizacionMedioPagoResultado
            {
                MedioPago = CotizacionMedioPagoTipo.Efectivo, NombreMedioPago = "Efectivo", Disponible = true, Estado = CotizacionOpcionPagoEstado.Disponible,
                Planes = { new CotizacionPlanPagoResultado { Plan = "1 pago", CantidadCuotas = 1, Total = 100m, ValorCuota = 100m, Recomendado = true } }
            }
        }
    };

    private sealed class CalculadoraFija(CotizacionSimulacionResultado resultado) : ICotizacionPagoCalculator
    {
        public Task<CotizacionSimulacionResultado> SimularAsync(CotizacionSimulacionRequest request, CancellationToken cancellationToken = default) =>
            Task.FromResult(resultado);
    }
}
