using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Moneda;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// La pantalla del dólar cuenta una sola situación aunque el estado traiga varias a la vez: antes podía decir «Vigente» y
/// «No se aplicó» juntos. El orden es sin cotización, valor por revisar, consulta fallida, dato viejo, al día.
/// </summary>
public class DolarHoyUiTests
{
    // 21/12/2026 10:00 en Argentina.
    private static readonly DateTime Ahora = new(2026, 12, 21, 13, 0, 0, DateTimeKind.Utc);

    private static DolarCotizacion Cotizacion(decimal compra, bool manual = false, int horas = 1) => new()
    {
        Tipo = TipoDolar.Oficial, Compra = compra, Venta = compra + 50, FechaDatoUtc = Ahora.AddHours(-horas),
        Origen = manual ? OrigenCotizacionDolar.Manual : OrigenCotizacionDolar.Automatica,
        Fuente = manual ? FuenteCotizacionDolar.Manual : FuenteCotizacionDolar.DolarApi
    };

    private static DolarActualizacionIntento Fallido() => new()
    {
        Resultado = ResultadoActualizacionDolar.Error, FechaUtc = Ahora,
        Mensaje = "No se pudo conectar con DolarApi. Se conserva la última cotización válida."
    };

    private static DolarActualizacionIntento Retenido(decimal compra = 1520m) => new()
    {
        Resultado = ResultadoActualizacionDolar.Rechazada, FechaUtc = Ahora, CompraRecibida = compra, VentaRecibida = compra + 50,
        VariacionPorcentaje = 22.09m, Mensaje = "Supera el límite de 15 %. No se aplicó: requiere confirmación."
    };

    private static EstadoDolar Estado(DolarCotizacion? enUso, bool vieja = false, DolarActualizacionIntento? intento = null,
        bool confirmable = false, DolarCotizacion? oficial = null) => new()
    {
        Configuracion = new ConfiguracionMoneda { HorasVigenciaDato = 96 },
        Oficial = oficial ?? (enUso?.Origen == OrigenCotizacionDolar.Automatica ? enUso : null),
        Efectiva = new CotizacionEfectiva(enUso, enUso is null ? EstadoCotizacionDolar.SinCotizacion
            : vieja ? EstadoCotizacionDolar.Desactualizada : EstadoCotizacionDolar.Vigente),
        UltimoIntento = intento,
        RechazoConfirmable = confirmable ? intento : null
    };

    [Fact]
    public void AlDia_NoAvisaNada()
    {
        var ui = DolarHoyUi.Resolver(Estado(Cotizacion(1245m)));

        Assert.Equal((SituacionDolar.AlDia, "Al día", null), (ui.Situacion, ui.Insignia, ui.Aviso));
    }

    [Fact]
    public void ValorPorRevisar_MandaSobreElDatoViejo_YDiceElSentido()
    {
        var sube = DolarHoyUi.Resolver(Estado(Cotizacion(1245m, horas: 200), vieja: true, Retenido(), confirmable: true));

        Assert.Equal(SituacionDolar.PorRevisar, sube.Situacion);
        Assert.Equal("Llegó $ 1.520,00, un 22,09 % más que el último ($ 1.245,00). No se usa hasta que alguien lo revise. "
            + "El valor en uso tiene más de 96 horas (4 días).", sube.Aviso);

        var baja = DolarHoyUi.Resolver(Estado(Cotizacion(1245m), intento: Retenido(970m), confirmable: true));
        Assert.Contains("menos que el último", baja.Aviso);
    }

    [Fact]
    public void ConCargaManual_AclaraQueSigueRigiendo()
    {
        var manual = Cotizacion(1260m, manual: true);

        var retenida = DolarHoyUi.Resolver(Estado(manual, intento: Retenido(), confirmable: true, oficial: Cotizacion(1245m)));
        Assert.EndsWith("Mientras tanto sigue el valor cargado a mano.", retenida.Aviso);

        var fallida = DolarHoyUi.Resolver(Estado(manual, intento: Fallido()));
        Assert.Equal(SituacionDolar.ConsultaFallida, fallida.Situacion);
        Assert.EndsWith("Sigue el valor cargado a mano.", fallida.Aviso);
    }

    [Fact]
    public void RetenidaQueYaNoSePuedeAceptar_NoPideConfirmar()
    {
        var ui = DolarHoyUi.Resolver(Estado(Cotizacion(1245m), intento: Retenido()));

        Assert.Equal(SituacionDolar.ConsultaFallida, ui.Situacion);
        Assert.DoesNotContain("requiere confirmación", ui.Aviso);
        Assert.Contains("se descartó", ui.Aviso);
    }

    [Fact]
    public void ConsultaConfirmada_YaNoEsUnProblema()
    {
        var confirmado = Retenido();
        confirmado.ConfirmadoUtc = Ahora;

        Assert.Equal(SituacionDolar.AlDia, DolarHoyUi.Resolver(Estado(Cotizacion(1520m), intento: confirmado)).Situacion);
    }

    [Fact]
    public void DatoViejo_YSinCotizacion_DicenQueHacer()
    {
        var viejo = DolarHoyUi.Resolver(Estado(Cotizacion(1245m, horas: 200), vieja: true));
        Assert.Equal(SituacionDolar.DatoViejo, viejo.Situacion);
        Assert.Contains("cargá el valor de hoy a mano", viejo.Aviso);

        var vencida = DolarHoyUi.Resolver(Estado(Cotizacion(1260m, manual: true), vieja: true));
        Assert.StartsWith("El valor cargado a mano ya venció.", vencida.Aviso);

        var nada = DolarHoyUi.Resolver(Estado(null, intento: Fallido()));
        Assert.Equal(SituacionDolar.SinCotizacion, nada.Situacion);
        Assert.Contains("No se pudo conectar", nada.Aviso);
    }

    /// <summary>«Los precios usan otro dólar» (Dólar de hoy) y «Distinto del que usan los precios» (Precios en dólares): una regla.</summary>
    [Fact]
    public void DolarDeLosPrecios_SoloSiSiguenAlDolarYEsOtroQueElDeHoy()
    {
        static EstadoDolar Con(ModoMonetario modo, decimal? aplicada, DolarCotizacion? enUso)
        {
            var estado = Estado(enUso);
            estado.Configuracion.Modo = modo;
            estado.Configuracion.CompraAplicada = aplicada;
            return estado;
        }

        Assert.Equal(1200m, DolarHoyUi.DolarDeLosPreciosSiEsOtro(Con(ModoMonetario.Dolarizado, 1200m, Cotizacion(1245m))));
        // Un valor cargado a mano también es el dólar de hoy.
        Assert.Equal(1200m, DolarHoyUi.DolarDeLosPreciosSiEsOtro(Con(ModoMonetario.Dolarizado, 1200m, Cotizacion(1260m, manual: true))));
        Assert.Null(DolarHoyUi.DolarDeLosPreciosSiEsOtro(Con(ModoMonetario.Dolarizado, 1245m, Cotizacion(1245m))));
        Assert.Null(DolarHoyUi.DolarDeLosPreciosSiEsOtro(Con(ModoMonetario.Dolarizado, 1200m, null)));
        // Con los precios en pesos, el último dólar aplicado no cuenta.
        Assert.Null(DolarHoyUi.DolarDeLosPreciosSiEsOtro(Con(ModoMonetario.Pesos, 1200m, Cotizacion(1245m))));
    }

    [Theory]
    [InlineData(60, "cada hora")]
    [InlineData(180, "cada 3 horas")]
    [InlineData(1440, "una vez por día")]
    [InlineData(90, "cada 90 minutos")]
    public void Frecuencia_SeLeeComoFrase(int minutos, string texto) => Assert.Equal(texto, DolarHoyUi.Frecuencia(minutos));

    [Theory]
    [InlineData(1, "1 hora")]
    [InlineData(24, "24 horas (1 día)")]
    [InlineData(96, "96 horas (4 días)")]
    [InlineData(30, "30 horas")]
    public void Horas_DiceTambienLosDias(int horas, string texto) => Assert.Equal(texto, DolarHoyUi.Horas(horas));
}
