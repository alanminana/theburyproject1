using System.Reflection;
using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using TheBuryProject.Filters;
using TheBuryProject.Helpers.Ayuda;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// Red de mantenimiento del centro de ayuda (ERP-UI-STANDARD §15 bis): cuando cambia el ERP, estas pruebas fallan si una guía apunta a un parcial,
/// un permiso, una pantalla, un ancla de recorrido o una captura que ya no existen. También fijan el buscador y el filtro por permisos.
/// </summary>
public class AyudaCatalogoTests
{
    private static readonly string Raiz = BuscarRaiz();

    private static string Ruta(string relativa) => Path.Combine(Raiz, relativa.TrimStart('~', '/').Replace('/', Path.DirectorySeparatorChar));

    private static ClaimsPrincipal Usuario(params string[] permisos) =>
        new(new ClaimsIdentity(permisos.Select(p => new Claim("Permission", p)), "test"));

    // ───────────────────────── Integridad del catálogo ─────────────────────────

    [Fact]
    public void Claves_SonUnicasYEnMinusculas()
    {
        foreach (var claves in new[] { CatalogoAyuda.Guias.Select(g => g.Clave), CatalogoAyuda.Recorridos.Select(r => r.Clave), CatalogoAyuda.Modulos.Select(m => m.Clave) })
        {
            var lista = claves.ToList();
            Assert.Equal(lista.Count, lista.Distinct().Count());
            Assert.All(lista, c => Assert.Matches("^[a-z]+(-[a-z]+)*$", c));
        }
    }

    [Fact]
    public void CadaGuia_TieneModuloParcialYPermisos()
    {
        foreach (var guia in CatalogoAyuda.Guias)
        {
            Assert.NotNull(CatalogoAyuda.Modulo(guia.Modulo));
            Assert.True(File.Exists(Ruta(guia.Parcial)), $"{guia.Clave}: falta el parcial {guia.Parcial}");
            Assert.NotEmpty(guia.Permisos);
            Assert.NotEmpty(guia.Pantallas);
            Assert.True(guia.Recorrido is null || CatalogoAyuda.Recorrido(guia.Recorrido) is not null, $"{guia.Clave}: recorrido inexistente");
        }
    }

    [Fact]
    public void CadaRecorrido_PerteneceAUnaGuia()
    {
        Assert.All(CatalogoAyuda.Recorridos, r => Assert.Contains(CatalogoAyuda.Guias, g => g.Recorrido == r.Clave));
    }

    [Fact]
    public void CadaPermiso_ExisteEnElCatalogoDePermisos()
    {
        var catalogo = PermisosDelSeeder();
        var permisos = CatalogoAyuda.Guias.SelectMany(g => g.Permisos).Concat(CatalogoAyuda.Recorridos.Select(r => r.PermisoPantalla)).Distinct();
        Assert.All(permisos, p => Assert.True(catalogo.Contains(p.Clave), $"El permiso {p.Clave} no está en RolesPermisosSeeder"));
    }

    [Fact]
    public void CadaPantalla_EsUnaAccionGetDeUnController()
    {
        var pantallas = CatalogoAyuda.Guias.SelectMany(g => g.Pantallas).Concat(CatalogoAyuda.Recorridos.Select(r => r.Pantalla)).Distinct();
        foreach (var pantalla in pantallas)
        {
            var controller = typeof(PermisoRequeridoAttribute).Assembly.GetTypes()
                .SingleOrDefault(t => typeof(ControllerBase).IsAssignableFrom(t) && t.Name == pantalla.Controlador + "Controller");
            Assert.True(controller is not null, $"No existe {pantalla.Controlador}Controller");
            Assert.True(controller!.GetMethods(BindingFlags.Public | BindingFlags.Instance).Any(m => m.Name == pantalla.Accion),
                $"No existe la acción {pantalla.Controlador}.{pantalla.Accion}");
        }
    }

    [Fact]
    public void CadaRecorrido_ExigeElMismoPermisoQueSuPantalla()
    {
        foreach (var recorrido in CatalogoAyuda.Recorridos)
        {
            var controller = typeof(PermisoRequeridoAttribute).Assembly.GetTypes().Single(t => t.Name == recorrido.Pantalla.Controlador + "Controller");
            var accion = controller.GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .First(m => m.Name == recorrido.Pantalla.Accion && m.GetCustomAttribute<HttpPostAttribute>() is null);
            var exigidos = controller.GetCustomAttributes<PermisoRequeridoAttribute>(true).Concat(accion.GetCustomAttributes<PermisoRequeridoAttribute>(true))
                .Select(p => $"{p.Modulo}.{p.Accion}").ToList();
            var propio = exigidos.LastOrDefault();
            Assert.True(propio == recorrido.PermisoPantalla.Clave,
                $"{recorrido.Clave}: la pantalla exige {string.Join(" y ", exigidos)} y el recorrido declara {recorrido.PermisoPantalla.Clave}");
        }
    }

    [Fact]
    public void CadaAncla_TieneFormaPermitidaYExisteEnSusVistas()
    {
        var forma = new Regex("^(#[A-Za-z][\\w-]*|\\[data-[a-z-]+(=\"[a-z0-9-]+\")?\\])$");
        foreach (var recorrido in CatalogoAyuda.Recorridos)
        {
            Assert.All(recorrido.Vistas, v => Assert.True(File.Exists(Ruta(v)), $"{recorrido.Clave}: no existe la vista {v}"));
            var marcado = string.Concat(recorrido.Vistas.Select(v => File.ReadAllText(Ruta(v))));
            foreach (var paso in recorrido.Pasos)
            {
                Assert.Matches(forma, paso.Ancla);
                var buscado = paso.Ancla.StartsWith('#')
                    ? $"id=\"{paso.Ancla[1..]}\""
                    : paso.Ancla.Trim('[', ']');
                Assert.True(marcado.Contains(buscado, StringComparison.Ordinal),
                    $"{recorrido.Clave}: el ancla {paso.Ancla} ya no está en {string.Join(", ", recorrido.Vistas)}");
            }
        }
    }

    [Fact]
    public void Capturas_ExistenYNoHayHuerfanas()
    {
        var carpeta = Ruta("wwwroot/ayuda/capturas");
        var declaradas = CatalogoAyuda.Guias.SelectMany(g => g.Capturas)
            .SelectMany(c => new[] { $"{c.Archivo}-1366.png", $"{c.Archivo}-390.png" })
            .Select(a => a.Replace('/', Path.DirectorySeparatorChar))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var existentes = Directory.Exists(carpeta)
            ? Directory.EnumerateFiles(carpeta, "*.png", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(carpeta, f)).ToHashSet(StringComparer.OrdinalIgnoreCase)
            : [];

        Assert.All(declaradas, d => Assert.True(existentes.Contains(d), $"Falta la captura {d}: generarla con npm run ayuda:capturas"));
        Assert.All(existentes, e => Assert.True(declaradas.Contains(e), $"Captura huérfana {e}: no la declara ninguna guía"));
        Assert.All(CatalogoAyuda.Guias.SelectMany(g => g.Capturas), c => Assert.False(string.IsNullOrWhiteSpace(c.Descripcion)));
    }

    [Theory]
    [InlineData("Views/Venta/_AyudaVenta.cshtml", "ventas", "Venta", "Create")]
    [InlineData("Views/ConfiguracionMoneda/_AyudaMoneda.cshtml", "moneda", "ConfiguracionMoneda", "Index")]
    public void ElDialogoDeUnaPantalla_MuestraLasGuiasDeSuModulo_SinTextoPropio(string dialogo, string modulo, string controlador, string accion)
    {
        var marcado = File.ReadAllText(Ruta(dialogo));
        var guias = CatalogoAyuda.Guias.Where(g => g.Modulo == modulo && g.Pantallas.Contains(new PantallaAyuda(controlador, accion))).ToList();

        Assert.NotEmpty(guias);
        Assert.All(guias, g => Assert.Contains($"<partial name=\"{g.Parcial}\" />", marcado));
        var paneles = Regex.Matches(marcado, "<section[^>]*role=\"tabpanel\"[^>]*>(?<cuerpo>[\\s\\S]*?)</section>");
        Assert.All(paneles, p => Assert.Matches("^\\s*<partial name=\"~/Views/Ayuda/Guias/[^\"]+\" />\\s*$", p.Groups["cuerpo"].Value));
    }

    // ───────────────────────── Permisos ─────────────────────────

    [Fact]
    public void UnVendedorConCrear_VeLasGuiasDeVenta_YNoLasDeMoneda()
    {
        var vendedor = Usuario("ventas.view", "ventas.create");
        var visibles = CatalogoAyuda.GuiasVisibles(vendedor).Select(g => g.Clave).ToList();

        Assert.Contains("hacer-una-venta", visibles);
        Assert.Contains("tres-monedas", visibles);
        Assert.DoesNotContain("actualizar-cotizacion", visibles);
        Assert.DoesNotContain("automatica-y-vuelto", visibles);
    }

    [Fact]
    public void SinPermisos_NoVeNingunaGuia_NiRecorridos()
    {
        var sinPermisos = Usuario();
        Assert.Empty(CatalogoAyuda.GuiasVisibles(sinPermisos));
        Assert.Empty(CatalogoAyuda.RecorridosDePantalla(sinPermisos, "Venta", "Create"));
    }

    [Fact]
    public void ElRecorridoDeNuevaVenta_ExigePoderCrearVentas()
    {
        Assert.Single(CatalogoAyuda.RecorridosDePantalla(Usuario("ventas.create"), "Venta", "Create"));
        Assert.Empty(CatalogoAyuda.RecorridosDePantalla(Usuario("ventas.editdraft"), "Venta", "Create"));
        Assert.Empty(CatalogoAyuda.RecorridosDePantalla(Usuario("ventas.create"), "Venta", "Index"));
    }

    [Fact]
    public void ElPanelDeUnaPantalla_SeparaGuiasDeLaPantallaYDelModulo()
    {
        var usuario = Usuario("ventas.view", "ventas.create", "ventas.confirm", "cotizaciones.view");

        var dePantalla = CatalogoAyuda.GuiasDePantalla(usuario, "Venta", "Index");
        var delModulo = CatalogoAyuda.GuiasDelModulo(usuario, "Venta", "Index").Select(g => g.Clave).ToList();

        Assert.Empty(dePantalla);
        Assert.Contains("hacer-una-venta", delModulo);
        Assert.DoesNotContain("actualizar-cotizacion", delModulo);
    }

    // ───────────────────────── Buscador ─────────────────────────

    [Theory]
    [InlineData("cotizacion del dolar", "actualizar-cotizacion")]
    [InlineData("COTIZACIÓN DÓLAR", "actualizar-cotizacion")]
    [InlineData("usd", "tres-monedas")]
    [InlineData("cobr", "confirmar-cobrar-facturar")]
    [InlineData("comprobante", "confirmar-cobrar-facturar")]
    [InlineData("presupuesto", "cotizacion-a-venta")]
    public void Buscar_IgnoraTildesMayusculasYEntiendeSinonimos(string consulta, string esperada)
    {
        var resultados = AyudaBuscador.Buscar(CatalogoAyuda.Guias, consulta);
        Assert.Contains(resultados, r => r.Guia.Clave == esperada);
    }

    [Fact]
    public void Buscar_ExigeTodasLasPalabras_YOrdenaPorTitulo()
    {
        Assert.Empty(AyudaBuscador.Buscar(CatalogoAyuda.Guias, "vuelto factura"));
        Assert.Equal("actualizar-cotizacion", AyudaBuscador.Buscar(CatalogoAyuda.Guias, "cargar a mano").First().Guia.Clave);
        Assert.Empty(AyudaBuscador.Buscar(CatalogoAyuda.Guias, "  "));
        Assert.Empty(AyudaBuscador.Buscar(CatalogoAyuda.Guias, "de la"));
    }

    [Fact]
    public void Resaltar_MarcaElComienzoDeLaPalabra_ConservandoElTextoOriginal()
    {
        var tramos = AyudaBuscador.Resaltar("Actualizar o cargar a mano la cotización", AyudaBuscador.Terminos("cotizacion"));

        Assert.Equal("Actualizar o cargar a mano la cotización", string.Concat(tramos.Select(t => t.Texto)));
        Assert.Equal("cotización", Assert.Single(tramos, t => t.Marca).Texto);
    }

    [Fact]
    public void Normalizar_ConservaElLargo()
    {
        Assert.Equal("cotizacion del dolar n", AyudaBuscador.Normalizar("Cotización del DÓLAR ñ"));
    }

    // ───────────────────────── Simulador de conversión ─────────────────────────

    [Fact]
    public void SimuladorDeConversion_UsaLaReglaUnicaDeConversionPrecios()
    {
        var simulacion = AyudaMonedaSimulador.Conversion(250000m, 1250m);

        Assert.Equal("US$ 200,00", simulacion.Usd);
        Assert.Equal("$ 250.000,00", simulacion.PesosDeNuevo);
        Assert.True(simulacion.SeReconstruye);
        Assert.Equal(TheBuryProject.Services.Moneda.ConversionPrecios.SeReconstruye(250000m, 1250m), simulacion.SeReconstruye);
    }

    private static HashSet<string> PermisosDelSeeder()
    {
        var fuente = File.ReadAllText(Ruta("Data/Seeds/RolesPermisosSeeder.cs"));
        var modulo = new Regex("\\(\\s*\"[^\"]+\",\\s*\"(?<modulo>[a-z]+)\",\\s*\"[^\"]+\",\\s*\"[^\"]*\",\\s*\\d+,\\s*new List<\\(string, string, int\\)>\\s*\\{(?<acciones>.*?)\\}\\)",
            RegexOptions.Singleline);
        var accion = new Regex("\\(\\s*\"[^\"]+\",\\s*\"(?<accion>[a-z]+)\",\\s*\\d+\\s*\\)");
        var permisos = modulo.Matches(fuente)
            .SelectMany(m => accion.Matches(m.Groups["acciones"].Value).Select(a => $"{m.Groups["modulo"].Value}.{a.Groups["accion"].Value}"))
            .ToHashSet();
        Assert.Contains("ventas.view", permisos);
        Assert.Contains("moneda.updaterate", permisos);
        return permisos;
    }

    private static string BuscarRaiz()
    {
        var actual = new DirectoryInfo(AppContext.BaseDirectory);
        while (actual != null && !File.Exists(Path.Combine(actual.FullName, "TheBuryProyect.csproj")))
            actual = actual.Parent;
        return actual?.FullName ?? throw new InvalidOperationException("No se encontró la raíz del repositorio.");
    }
}
