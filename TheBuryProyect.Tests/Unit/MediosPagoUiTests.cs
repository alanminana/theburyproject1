using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Enums;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Unit;

public sealed class MediosPagoUiTests
{
    private static readonly IUrlHelper Url = new UrlFalsa();

    [Theory]
    [InlineData("10", "Recargo 10 %")]
    [InlineData("22.5", "Recargo 22,5 %")]
    [InlineData("-7.25", "Descuento 7,25 %")]
    [InlineData("0", "Sin recargo")]
    public void Ajuste_DiceElSentidoConLaPalabraYNoConElSigno(string porcentaje, string esperado) =>
        Assert.Equal(esperado, MediosPagoUi.Ajuste(decimal.Parse(porcentaje, System.Globalization.CultureInfo.InvariantCulture)));

    [Fact]
    public void CambiarPlan_LlevaLosValoresTalComoEstanGuardados()
    {
        var medio = Credito();
        var plan = medio.Planes.Single(p => p.Id == 22);

        var dialogo = Leer(MediosPagoUi.CambiarPlan(Url, medio, plan));
        var valores = dialogo.GetProperty("valores");

        Assert.Equal("plan", dialogo.GetProperty("tipo").GetString());
        Assert.Equal("Editar 6 cuotas de Visa", dialogo.GetProperty("titulo").GetString());
        Assert.Equal("EditarPlanGlobal/22", dialogo.GetProperty("accion").GetString());
        Assert.Equal("CambiarEstadoPlanGlobal/22?medioId=5", dialogo.GetProperty("quitar").GetString());
        Assert.Equal("-7.25", valores.GetProperty("AjustePorcentaje").GetString()); // con signo y punto: lo que recibe el servidor
        Assert.Equal("8", valores.GetProperty("ConfiguracionTarjetaId").GetString());
        Assert.Equal("Porcentaje", valores.GetProperty("TipoAjuste").GetString());
        Assert.Equal("Promo", valores.GetProperty("Etiqueta").GetString());
        Assert.Equal("4", valores.GetProperty("Orden").GetString());
        Assert.Equal("true", valores.GetProperty("Activo").GetString());
    }

    [Fact]
    public void LosCamposDeCadaDialogo_SonLosQueRecibeElServidor()
    {
        var medio = Credito();
        Assert.Equal(Propiedades<PlanPagoGlobalCommandViewModel>(), MediosPagoUi.Valores(medio.Planes[0]).Keys.Order());
        Assert.Equal(Propiedades<TarjetaGlobalCommandViewModel>(), MediosPagoUi.Valores(medio, medio.Tarjetas[0]).Keys.Order());
        Assert.Equal(Propiedades<MedioPagoGlobalEditViewModel>(), MediosPagoUi.Valores(medio).Keys.Order());
    }

    [Fact]
    public void UnPlanNuevo_NoRepiteElDeUnPagoYVaAlFinal()
    {
        var valores = MediosPagoUi.ValoresPlanNuevo(Credito(), 8);

        Assert.Null(valores["CantidadCuotas"]); // Visa ya tiene el de 1 pago: se elige otro
        Assert.Equal("5", valores["Orden"]);
        Assert.Equal("8", valores["ConfiguracionTarjetaId"]);
    }

    [Fact]
    public void Reabrir_VuelveConLoEscritoYElMotivo()
    {
        var borrador = MediosPagoUi.LeerBorrador("""{"dialogo":"plan","error":"Ya existe","campos":{"id":"22","CantidadCuotas":"seis","AjustePorcentaje":"-3"}}""")!;

        var dialogo = MediosPagoUi.Reabrir(Url, Credito(), borrador)!;

        Assert.Equal("Editar 6 cuotas de Visa", dialogo.Titulo);
        Assert.Equal("Ya existe", dialogo.Error);
        Assert.Equal("seis", dialogo.Valores["CantidadCuotas"]);
        Assert.False(dialogo.Alta);
    }

    [Fact]
    public void Reabrir_SiLoQueSeCambiabaYaNoEsta_NoAbreNada() =>
        Assert.Null(MediosPagoUi.Reabrir(Url, Credito(), new("plan", "Ya existe", new() { ["id"] = "999" })));

    [Fact]
    public void AjusteEnCuotas_UsaElPlanDeUnPagoSinTarjeta_YNadaSiElMedioNoLoAplica()
    {
        var medio = Credito();
        Assert.Equal("recargo 5 %", MediosPagoUi.AjusteEnCuotas(medio));
        medio.AplicaAjusteEnCobroCuotas = false;
        Assert.Equal("sin recargo ni descuento", MediosPagoUi.AjusteEnCuotas(medio));
    }

    [Fact]
    public void LosPlanesDeUnaTarjetaQuitada_VuelvenConElla_YNoSeListanSueltos()
    {
        var medio = Credito();
        Assert.Equal(["Cabal"], MediosPagoUi.TarjetasQuitadas(medio).Select(t => t.Nombre));
        Assert.Equal([23], MediosPagoUi.PlanesQuitados(medio).Select(p => p.Id));
        Assert.Equal(["Visa", "Todas las tarjetas"], MediosPagoUi.Grupos(medio, true).Select(g => g.Nombre));
    }

    // La lista muestra todos los medios sin abrir ninguno: ninguno puede quedar sin renglón.
    [Theory]
    [MemberData(nameof(Tipos))]
    public void TodoMedio_TieneSuRenglon_YSeSabeQuePuedeHacerse(TipoPago tipo)
    {
        var grupos = MediosPagoUi.Grupos(new() { Id = 1, Nombre = "Un medio", TipoPago = tipo }, puedeEditar: true);

        var grupo = Assert.Single(grupos);
        Assert.Equal(MediosPagoUi.LlevaTarjetas(tipo) ? "Todas las tarjetas" : "Un medio", grupo.Nombre);
        Assert.NotEmpty(grupo.SinPlanes);
        Assert.Equal(MediosPagoUi.LlevaPlanes(tipo), grupo.TextoAgregar != null);
    }

    public static IEnumerable<object[]> Tipos => Enum.GetValues<TipoPago>().Distinct().Select(t => new object[] { t });

    [Fact]
    public void ElRenglonQueSeUsaAlCobrarCuotas_LoDice_YLosDemasNo()
    {
        var medio = Credito();
        string? Nota(int plan) => MediosPagoUi.NotaEnCuotas(medio, medio.Planes.Single(p => p.Id == plan));

        Assert.Equal("También al cobrar cuotas y moras de crédito", Nota(20));
        Assert.Null(Nota(21));
        Assert.Null(Nota(22));
        medio.AplicaAjusteEnCobroCuotas = false;
        Assert.Equal("No se aplica al cobrar cuotas y moras de crédito", Nota(20));
        medio.Activo = false;
        Assert.Null(Nota(20));
    }

    [Fact]
    public void ElRecargoPropioDelMedio_SeDiceSoloSiNoHayUnRenglonQueLoMuestre()
    {
        var medio = Credito();
        (medio.TieneRecargo, medio.PorcentajeRecargo) = (true, 8m);
        Assert.Empty(MediosPagoUi.Notas(medio));

        medio.Planes.RemoveAll(p => p.Id == 20);
        Assert.Equal(["Al cobrar cuotas y moras de crédito: recargo 8 %."], MediosPagoUi.Notas(medio));
    }

    private static JsonElement Leer(string json) => JsonDocument.Parse(json).RootElement;

    private static IOrderedEnumerable<string> Propiedades<T>() => typeof(T).GetProperties().Select(p => p.Name).Order();

    private static MedioPagoGlobalAdminViewModel Credito()
    {
        PlanPagoGlobalAdminViewModel Plan(int id, int? tarjeta, int cuotas, decimal ajuste, int orden = 0, bool activo = true, string? etiqueta = null) => new()
        {
            Id = id, ConfiguracionPagoId = 5, ConfiguracionTarjetaId = tarjeta, CantidadCuotas = cuotas, AjustePorcentaje = ajuste, Orden = orden, Activo = activo,
            Etiqueta = etiqueta, TipoAjuste = TipoAjustePagoPlan.Porcentaje
        };
        return new()
        {
            Id = 5, Nombre = "Tarjeta de crédito", TipoPago = TipoPago.TarjetaCredito, Activo = true, AplicaAjusteEnCobroCuotas = true,
            Tarjetas = [new() { Id = 8, Nombre = "Visa", Activa = true }, new() { Id = 9, Nombre = "Cabal", Activa = false }],
            Planes =
            [
                Plan(20, null, 1, 5m), Plan(21, 8, 1, 0m, 1), Plan(22, 8, 6, -7.25m, 4, etiqueta: "Promo"),
                Plan(23, 8, 12, 48m, activo: false), Plan(24, 9, 3, 10m, activo: false)
            ]
        };
    }

    private sealed class UrlFalsa : IUrlHelper
    {
        public ActionContext ActionContext { get; } = new();

        public string? Action(UrlActionContext contexto)
        {
            var valores = new Microsoft.AspNetCore.Routing.RouteValueDictionary(contexto.Values);
            return contexto.Action + (valores["id"] is { } id ? $"/{id}" : null) + (valores["medioId"] is { } medio ? $"?medioId={medio}" : null);
        }

        public string? Content(string? ruta) => ruta;
        public bool IsLocalUrl(string? url) => true;
        public string? Link(string? nombre, object? valores) => null;
        public string? RouteUrl(UrlRouteContext contexto) => null;
    }
}
