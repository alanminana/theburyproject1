using System.Security.Claims;
using TheBuryProject.Helpers;
using TheBuryProject.Helpers.Ayuda;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Moneda;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// Configuración → Inicio: cada faltante sale solo si el usuario puede ver su sección, y «Configurar» solo con el permiso que
/// exige la pantalla donde se arregla. Lo que el usuario no ve ni se consulta.
/// </summary>
public class ConfiguracionInicioUiTests
{
    private static ClaimsPrincipal Con(params string[] permisos) =>
        new(new ClaimsIdentity(permisos.Select(p => new Claim("Permission", p)), "test"));

    private static readonly ClaimsPrincipal SuperAdmin = new(new ClaimsIdentity([new Claim(ClaimTypes.Role, "SuperAdmin")], "test"));

    private static EstadoDolar Dolar(decimal? compra) => new()
    {
        Configuracion = new ConfiguracionMoneda { HorasVigenciaDato = 96 },
        Efectiva = compra is { } c
            ? new CotizacionEfectiva(new DolarCotizacion
            {
                Tipo = TipoDolar.Oficial, Compra = c, Venta = c + 50, FechaDatoUtc = DateTime.UtcNow.AddHours(-1),
                Origen = OrigenCotizacionDolar.Automatica, Fuente = FuenteCotizacionDolar.DolarApi
            }, EstadoCotizacionDolar.Vigente)
            : new CotizacionEfectiva(null, EstadoCotizacionDolar.SinCotizacion)
    };

    private static readonly ResumenConfiguracion TodoFalta = new(true, true, true, Dolar(null), 2, 12);

    [Fact]
    public void Pedido_SoloConsultaLoQueElUsuarioVe()
    {
        var todo = ConfiguracionInicioUi.Pedido(SuperAdmin);
        Assert.Equal((true, true, true), (todo.CreditoPersonal, todo.Dolar, todo.Servicios));
        Assert.Equal(CalidadDatosUi.Entidades, todo.CalidadDatos);
        // Documentos y dólar: ni el crédito, ni los envíos, ni Calidad de datos.
        var pocos = ConfiguracionInicioUi.Pedido(Con("moneda.view", "documentos.managerules"));
        Assert.Equal((false, true, false), (pocos.CreditoPersonal, pocos.Dolar, pocos.Servicios));
        Assert.Empty(pocos.CalidadDatos);
    }

    // Calidad de datos cuenta solo los maestros que la pantalla le muestra al usuario (cada pestaña pide además ver ese maestro).
    [Fact]
    public void Pedido_CalidadDatos_SoloLosMaestrosQueElUsuarioVe()
    {
        var pedido = ConfiguracionInicioUi.Pedido(Con("calidaddatos.view", "clientes.view"));
        Assert.Equal([EntidadMaestra.Cliente], pedido.CalidadDatos);
    }

    // Con secciones de un solo grupo la entrada lleva directo a ellas: no se ofrece la guía de una pantalla que no ve.
    [Fact]
    public void GuiaDeInicio_SoloParaQuienLlegaAInicio()
    {
        var guia = CatalogoAyuda.Guia("configuracion-inicio")!;
        Assert.True(CatalogoAyuda.PuedeVer(SuperAdmin, guia));
        Assert.True(CatalogoAyuda.PuedeVer(Con("moneda.view", "documentos.managerules"), guia));
        Assert.False(CatalogoAyuda.PuedeVer(Con("moneda.view"), guia));
    }

    [Fact]
    public void ConTodosLosPermisos_CadaFaltanteLlevaASuLugar()
    {
        var vm = ConfiguracionInicioUi.Armar(SuperAdmin, TodoFalta);

        Assert.Collection(vm.Faltantes,
            f => { Assert.Contains("recargo general", f.Texto); Assert.Equal(("CreditoPersonal", "recargo-general"), (f.Destino.Accion, f.Fragmento)); },
            f => { Assert.Contains("plantilla del contrato", f.Texto); Assert.Equal("ConfiguracionContratoCredito", f.Destino.Controlador); },
            f => { Assert.Contains("recargo por atraso", f.Texto); Assert.Equal("s7", f.Fragmento); },
            f => { Assert.Contains("valor del dólar", f.Texto); Assert.Equal("hoy", f.Destino.Tab); });
        Assert.All(vm.Faltantes, f => Assert.True(f.PuedeArreglar));
        var dolarHoy = vm.Grupos.SelectMany(g => g.Secciones).Single(s => s.Titulo == "Dólar de hoy");
        Assert.Equal("Sin cotización", dolarHoy.Insignia);
        Assert.Null(dolarHoy.Nota);
    }

    // Quien solo ve (el Administrador sembrado) se entera de lo que falta, pero no se le ofrece un botón que le negarían.
    [Fact]
    public void SoloLectura_VeLoQueFalta_SinConfigurar()
    {
        var vm = ConfiguracionInicioUi.Armar(Con("configuracion.view", "moneda.view"), TodoFalta);

        Assert.Equal(4, vm.Faltantes.Count);
        Assert.All(vm.Faltantes, f => Assert.False(f.PuedeArreglar));
    }

    // El recargo por atraso se ve con viewpunitorio y se guarda con managepunitorio: con uno solo, «Configurar» terminaba sin poder guardar.
    [Fact]
    public void CadaArreglo_PideElPermisoDeSuPantalla()
    {
        var vm = ConfiguracionInicioUi.Armar(Con("configuracion.view", "configuracion.viewpunitorio", "configuracion.managepunitorio",
            "moneda.view", "moneda.updaterate"), TodoFalta);
        Assert.Equal([false, false, true, true], vm.Faltantes.Select(f => f.PuedeArreglar));

        var sinVerPunitorio = ConfiguracionInicioUi.Armar(Con("configuracion.view", "configuracion.managepunitorio"), TodoFalta);
        Assert.False(sinVerPunitorio.Faltantes.Single(f => f.Fragmento == "s7").PuedeArreglar);
    }

    // Uno solo: el inicio y los rechazos de ventas, crédito y contrato llevan al mismo lugar con el mismo permiso.
    [Fact]
    public void LosFaltantes_SalenDelCatalogoDeDestinos()
    {
        var vm = ConfiguracionInicioUi.Armar(SuperAdmin, TodoFalta);
        var faltas = new[] { FaltaConfiguracion.RecargoGeneral, FaltaConfiguracion.PlantillaContrato, FaltaConfiguracion.RecargoAtraso, FaltaConfiguracion.CotizacionDolar };

        Assert.Equal(faltas.Select(f => (DestinosConfiguracion.De(f).Destino, DestinosConfiguracion.De(f).Fragmento)),
            vm.Faltantes.Select(f => (f.Destino, f.Fragmento)));
    }

    [Fact]
    public void ConTodoConfigurado_NoHayFaltantes_YElDolarDiceSuValor()
    {
        var vm = ConfiguracionInicioUi.Armar(SuperAdmin, new ResumenConfiguracion(false, false, false, Dolar(1245m), 0, 0));

        Assert.Empty(vm.Faltantes);
        var secciones = vm.Grupos.SelectMany(g => g.Secciones).ToList();
        var dolarHoy = secciones.Single(s => s.Titulo == "Dólar de hoy");
        Assert.Equal(("$ 1.245,00", "Al día"), (dolarHoy.Nota, dolarHoy.Insignia));
        Assert.All(secciones.Where(s => s != dolarHoy), s => Assert.Null(s.Nota));
    }

    [Fact]
    public void LasNotas_DicenCuantosEnviosSinPrecioYDatosPorRevisar()
    {
        var secciones = ConfiguracionInicioUi.Armar(SuperAdmin, new ResumenConfiguracion(false, false, false, Dolar(1245m), 1, 12))
            .Grupos.SelectMany(g => g.Secciones).ToDictionary(s => s.Titulo, s => s.Nota);

        Assert.Equal("1 se ofrece sin precio", secciones["Envíos y armados"]);
        Assert.Equal("12 datos por revisar", secciones["Calidad de datos"]);
        Assert.Null(secciones["Medios de pago"]);
    }
}
