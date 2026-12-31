using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Services.Documentos;

namespace TheBuryProject.Tests.Unit;

/// <summary>Frases de Configuración → Documentos: condiciones, consecuencias de desactivar y a qué campo va cada rechazo del servicio.</summary>
public class DocumentosConfigUiTests
{
    private static string Condicion(string campo, string operador, string valor)
        => $$"""{"op":"todas","condiciones":[{"campo":"{{campo}}","operador":"{{operador}}","valor":{{valor}}}]}""";

    [Fact]
    public void Condicion_SeLeeComoFrase()
    {
        Assert.Equal("la forma de pago de la venta es Crédito personal", DocumentosConfigUi.Condicion(Condicion("venta.tipoPago", "igual", "\"CreditoPersonal\"")));
        Assert.Equal("el importe cobrado es mayor que 1.500,5", DocumentosConfigUi.Condicion(Condicion("pago.importe", "mayor", "1500.5")));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Condicion_Vacia_EsSiempre(string? json) => Assert.Null(DocumentosConfigUi.Condicion(json));

    [Fact]
    public void Condicion_IlegibleNoSeOculta() => Assert.Contains("no se pueden leer", DocumentosConfigUi.Condicion("{esto no es json"));

    [Fact]
    public void Eventos_TodosTienenSuMomentoSinMostrarElCodigo()
        => Assert.All(EventosDocumentales.Todos, e => Assert.DoesNotContain(e.Codigo, DocumentosConfigUi.Momento(e.Codigo)));

    [Fact]
    public void CuandoSale_DependeDeLaPlantillaYDeSusReglas()
    {
        var pago = Regla(EventosDocumentales.PagoRegistrado);

        Assert.Equal("Cuando se registra un pago", DocumentosConfigUi.CuandoSale(true, [pago]));
        Assert.Equal("No se genera mientras esté inactiva", DocumentosConfigUi.CuandoSale(false, [pago]));
        Assert.Equal("Ninguna regla activa la usa", DocumentosConfigUi.CuandoSale(true, [Regla(EventosDocumentales.PagoRegistrado, activa: false)]));
    }

    [Fact]
    public void AlDesactivar_DistingueLoObligatorioDeLoOpcional()
    {
        var opcional = DocumentosConfigUi.AlDesactivar("Recibo", [Regla(EventosDocumentales.PagoRegistrado)]);
        var obligatorio = DocumentosConfigUi.AlDesactivar("Contrato", [Regla(EventosDocumentales.ContratoCreditoSolicitado, obligatoria: true)]);
        var sinUso = DocumentosConfigUi.AlDesactivar("Nota", []);

        Assert.StartsWith("Deja de generarse «Recibo» cuando se registra un pago.", opcional);
        Assert.Contains("no se va a poder preparar el contrato", obligatorio);
        Assert.StartsWith("Hoy ninguna regla activa lo usa", sinUso);
        Assert.All(new[] { opcional, obligatorio, sinUso }, t => Assert.EndsWith("Los documentos ya emitidos no cambian.", t));
    }

    [Theory]
    [InlineData("El nombre es obligatorio.", "Nombre")]
    [InlineData("El nombre comercial no puede superar 200 caracteres.", "NombreComercial")]
    [InlineData("Variable desconocida: '{{x}}'.", "Contenido")]
    [InlineData("El prefijo debe tener entre 2 y 10 letras o números.", "Prefijo")]
    [InlineData("El prefijo REC ya lo usa el tipo «Recibo». Elegí otro: con el mismo prefijo, los dos tipos darían los mismos números.", "Prefijo")]
    [InlineData("Algo que no está previsto.", "")]
    public void Rechazo_VaASuCampo_YLoNoPrevistoArriba(string mensaje, string campo)
    {
        var rechazo = DocumentosConfigUi.Rechazo(mensaje);

        Assert.Equal(campo, rechazo.Campo);
        Assert.Equal(mensaje, rechazo.Texto);
    }

    private static ReglaDocumento Regla(string evento, bool activa = true, bool obligatoria = false)
        => new() { Nombre = "Regla", EventoCodigo = evento, Activa = activa, Obligatoria = obligatoria };
}
