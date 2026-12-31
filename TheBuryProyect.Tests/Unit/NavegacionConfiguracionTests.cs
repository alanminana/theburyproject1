using System.Security.Claims;
using TheBuryProject.Helpers;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// Configuración en Inicio y cuatro grupos: agrupar las secciones no puede quitar ni inventar accesos. Cada permiso que abre una
/// sección conserva un camino visible y nunca se ofrece una pantalla que el controller rechazaría.
/// </summary>
public class NavegacionConfiguracionTests
{
    private static ClaimsPrincipal Con(params string[] permisos) =>
        new(new ClaimsIdentity(permisos.Select(p => new Claim("Permission", p)), "test"));

    private static readonly ClaimsPrincipal SuperAdmin = new(new ClaimsIdentity([new Claim(ClaimTypes.Role, "SuperAdmin")], "test"));

    private static string Ruta(DestinoNav d) => $"{d.Controlador}/{d.Accion}" + (d.Tab is null ? "" : $"?tab={d.Tab}");

    [Theory]
    [InlineData(NavegacionConfiguracion.Medios, "Ventas y cobros", "Medios de pago|Envíos y armados|Rentabilidad")]
    [InlineData(NavegacionConfiguracion.DolarHoy, "Dólar", "Dólar de hoy|Ajustes|Precios en dólares|Historial")]
    [InlineData(NavegacionConfiguracion.Mora, "Créditos y mora", "Crédito personal|Ventas a crédito sin confirmar|Mora|Recálculo de puntajes")]
    [InlineData(NavegacionConfiguracion.CreditoSinConfirmar, "Créditos y mora", "Crédito personal|Ventas a crédito sin confirmar|Mora|Recálculo de puntajes")]
    [InlineData(NavegacionConfiguracion.Documentos, "Datos y documentos", "Datos de la empresa|Datos de cliente|Prefijos|Documentos|Calidad de datos")]
    [InlineData(NavegacionConfiguracion.CalidadDatos, "Datos y documentos", "Datos de la empresa|Datos de cliente|Prefijos|Documentos|Calidad de datos")]
    public void SuperAdmin_VeInicioYLosCuatroGrupos_YLasSeccionesDelActual(string seccion, string grupo, string secciones)
    {
        var barra = NavegacionConfiguracion.Barra(SuperAdmin, seccion)!;

        Assert.Equal(["Inicio", "Ventas y cobros", "Dólar", "Créditos y mora", "Datos y documentos"], barra.Pestanas.Select(p => p.Titulo));
        Assert.Equal(grupo, Assert.Single(barra.Pestanas, p => p.Activa).Titulo);
        Assert.Equal(secciones.Split('|'), barra.SubPestanas.Select(p => p.Titulo));
        Assert.Equal(seccion, Assert.Single(barra.SubPestanas, p => p.Activa).Clave);
    }

    [Fact]
    public void LasDieciseisSecciones_ConservanSuPantalla()
    {
        string[] unaPorGrupo = [NavegacionConfiguracion.Medios, NavegacionConfiguracion.DolarHoy, NavegacionConfiguracion.Credito, NavegacionConfiguracion.Cliente];

        var rutas = unaPorGrupo.SelectMany(s => NavegacionConfiguracion.Barra(SuperAdmin, s)!.SubPestanas).Select(p => Ruta(p.Destino));

        Assert.Equal(
        [
            "ConfiguracionPago/MediosPago", "ServiciosVenta/Index", "ConfiguracionRentabilidad/Index",
            "ConfiguracionMoneda/Index?tab=hoy", "ConfiguracionMoneda/Index?tab=ajustes", "ConfiguracionMoneda/Index?tab=precios", "ConfiguracionMoneda/Index?tab=historial",
            "ConfiguracionPago/CreditoPersonal", "VencimientoCreditos/Index", "Mora/ConfiguracionExpandida", "Mantenimiento/ScoringGlobal",
            "DocumentosConfig/Empresa", "ConfiguracionCliente/Index", "PrefijosNumeracion/Index", "DocumentosConfig/Index", "CalidadDatos/Index"
        ], rutas);
    }

    // El grupo abre la primera sección que el usuario puede ver, no una que le daría «Acceso denegado».
    [Theory]
    [InlineData("mora.config|cobranzas.viewarrears", "Mora/ConfiguracionExpandida")]
    [InlineData("configuracion.recalcularscoringglobal", "Mantenimiento/ScoringGlobal")]
    public void ElGrupo_AbreLaPrimeraSeccionPermitida(string permisos, string destino)
    {
        var barra = NavegacionConfiguracion.Barra(Con([.. permisos.Split('|'), "moneda.view"]), NavegacionConfiguracion.DolarHoy)!;

        Assert.Equal(destino, Ruta(Assert.Single(barra.Pestanas, p => p.Clave == "creditos-mora").Destino));
        Assert.DoesNotContain(barra.Pestanas, p => p.Clave is "ventas-cobros" or "datos-documentos");
    }

    // MoraController exige los dos permisos: con uno solo no se ofrece.
    [Theory]
    [InlineData("mora.config")]
    [InlineData("cobranzas.viewarrears")]
    public void Mora_ExigeLosDosPermisosDelController(string permiso)
    {
        var barra = NavegacionConfiguracion.Barra(Con(permiso, "configuracion.view"), NavegacionConfiguracion.Credito)!;

        Assert.DoesNotContain(barra.SubPestanas, p => p.Clave == NavegacionConfiguracion.Mora);
    }

    // Datos de la empresa exige lo mismo que su pantalla (documentos.managetemplates); Documentos se ve con cualquiera de sus permisos.
    [Theory]
    [InlineData("documentos.managetemplates", "DocumentosConfig/Empresa", "Datos de la empresa|Documentos")]
    [InlineData("documentos.managerules", "DocumentosConfig/Index", "")]
    [InlineData("documentos.managetypes", "DocumentosConfig/Index", "")]
    public void Documentos_SeVeConCualquieraDeSusPermisos(string permiso, string destino, string secciones)
    {
        var barra = NavegacionConfiguracion.Barra(Con(permiso, "moneda.view"), NavegacionConfiguracion.Documentos)!;

        Assert.Equal(destino, Ruta(Assert.Single(barra.Pestanas, p => p.Clave == "datos-documentos").Destino));
        Assert.Equal(secciones.Split('|', StringSplitOptions.RemoveEmptyEntries), barra.SubPestanas.Select(p => p.Titulo));
    }

    // La entrada del menú: Inicio con secciones de dos grupos o más; con un solo grupo, su primera sección; sin ninguna, no hay entrada.
    [Theory]
    [InlineData("moneda.view", "ConfiguracionMoneda/Index?tab=hoy")]
    [InlineData("documentos.managerules", "DocumentosConfig/Index")]
    [InlineData("documentos.managetemplates", "DocumentosConfig/Empresa")]
    [InlineData("mora.config|cobranzas.viewarrears", "Mora/ConfiguracionExpandida")]
    [InlineData("configuracion.recalcularscoringglobal", "Mantenimiento/ScoringGlobal")]
    [InlineData("moneda.view|documentos.managerules", "Configuracion/Index")]
    [InlineData("configuracion.view", "Configuracion/Index")]
    public void LaEntrada_LlevaAInicioOALaUnicaArea(string permisos, string destino)
    {
        Assert.Equal(destino, Ruta(NavegacionConfiguracion.Entrada(Con(permisos.Split('|')))!));
    }

    [Theory]
    [InlineData("")]
    [InlineData("ventas.view")]
    [InlineData("mora.config")]
    public void SinNingunaSeccion_NoHayEntrada(string permisos)
    {
        Assert.Null(NavegacionConfiguracion.Entrada(Con(permisos.Split('|', StringSplitOptions.RemoveEmptyEntries))));
    }

    // Inicio lista las mismas secciones que ofrece la barra, sin grupos vacíos ni Inicio dentro de sí mismo.
    [Fact]
    public void ElMapa_TieneLasSeccionesPermitidas_SinGruposVacios()
    {
        var mapa = NavegacionConfiguracion.Mapa(Con("moneda.view", "documentos.managerules"));

        Assert.Equal(["Dólar", "Datos y documentos"], mapa.Select(g => g.Titulo));
        Assert.Equal(["Documentos"], mapa[1].Secciones.Select(s => s.Titulo));
        Assert.Equal(16, NavegacionConfiguracion.Mapa(SuperAdmin).Sum(g => g.Secciones.Count));
        Assert.DoesNotContain(NavegacionConfiguracion.Mapa(SuperAdmin).SelectMany(g => g.Secciones), s => s.Clave == NavegacionConfiguracion.Inicio);
    }

    // Una barra con una sola opción no navega a ningún lado: no se dibuja.
    [Fact]
    public void ConUnaSolaOpcion_NoHayBarra()
    {
        Assert.Null(NavegacionConfiguracion.Barra(Con("configuracion.recalcularscoringglobal"), NavegacionConfiguracion.Puntajes));
        Assert.Null(NavegacionConfiguracion.Barra(SuperAdmin, "no-existe"));

        var soloMoneda = NavegacionConfiguracion.Barra(Con("moneda.view"), NavegacionConfiguracion.DolarHoy)!;
        Assert.Empty(soloMoneda.Pestanas);
        Assert.Equal(4, soloMoneda.SubPestanas.Count);
    }

    // Al cambiar de solapa no se mueve nada: ninguna sección angosta su formulario ni pone texto entre el título y el primer bloque.
    [Fact]
    public void LasSecciones_CompartenAnchoYAlturaDeInicio()
    {
        var raiz = new DirectoryInfo(AppContext.BaseDirectory);
        while (raiz != null && !File.Exists(Path.Combine(raiz.FullName, "TheBuryProyect.csproj")))
            raiz = raiz.Parent;

        var secciones = Directory.EnumerateFiles(Path.Combine(raiz!.FullName, "Views"), "*.cshtml", SearchOption.AllDirectories)
            .Select(ruta => (Nombre: Path.GetFileName(ruta), Texto: File.ReadAllText(ruta)))
            .Where(v => v.Texto.Contains("_EncabezadoConfiguracion") && v.Texto.Contains("cfg-page"))
            .ToList();

        Assert.True(secciones.Count >= 14);
        Assert.Contains(secciones, v => v.Nombre == "Index_tw.cshtml" && v.Texto.Contains("data-vencimiento-creditos"));
        Assert.All(secciones, v => Assert.DoesNotMatch("<(form|section|details|ol)[^>]*class=\"[^\"]*cfg-angosto", v.Texto));
        Assert.All(secciones, v => Assert.DoesNotMatch("_EncabezadoConfiguracion\\.cshtml\"[^>]*/>\\s*<p[ >]", v.Texto));
        // Los editores sí lo usan: dice cuándo sale el documento que se está editando.
        Assert.All(secciones.Where(v => !v.Nombre.Contains("Edit")), v => Assert.DoesNotContain("CfgSubtitulo", v.Texto));
    }
}
