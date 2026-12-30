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

    /// <summary>Guías de «Para empezar» que, por explicar algo común a varios listados, piden los permisos de ese algo.</summary>
    private static readonly HashSet<string> GuiasGeneralesConPermisos = ["planillas-importar-exportar"];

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
            // Solo las guías generales van sin permisos (las ve cualquiera con sesión); las de un módulo siempre piden alguno. La excepción
            // es una guía general común a varios módulos, que pide los permisos de lo que explica (planillas: quien ve «Importar / Exportar»).
            var sinPermisos = guia.Modulo == CatalogoAyuda.ModuloGeneral && !GuiasGeneralesConPermisos.Contains(guia.Clave);
            Assert.True(sinPermisos ? guia.Permisos.Count == 0 : guia.Permisos.Count > 0,
                $"{guia.Clave}: una guía de {guia.Modulo} {(sinPermisos ? "no lleva" : "necesita")} permisos");
            Assert.True(!GuiasGeneralesConPermisos.Contains(guia.Clave) || guia.Modulo == CatalogoAyuda.ModuloGeneral,
                $"{guia.Clave}: la excepción es solo para guías generales");
            Assert.NotEmpty(guia.Pantallas);
            Assert.All(guia.TodosLosRecorridos, r => Assert.True(CatalogoAyuda.Recorrido(r) is not null, $"{guia.Clave}: recorrido inexistente {r}"));
        }
    }

    [Fact]
    public void CadaRecorrido_PerteneceAUnaSolaGuia()
    {
        // Una sola: el aviso «No encuentro…» del recorrido ofrece su guía, y cada función del manual tiene su recorrido en su guía.
        Assert.All(CatalogoAyuda.Recorridos, r =>
            Assert.True(CatalogoAyuda.Guias.Count(g => g.TodosLosRecorridos.Contains(r.Clave)) == 1, $"{r.Clave}: debe estar en una sola guía"));
        Assert.All(CatalogoAyuda.Guias, g => Assert.Equal(g.TodosLosRecorridos.Count, g.TodosLosRecorridos.Distinct().Count()));
    }

    [Fact]
    public void CadaRequisito_DiceQueFaltaYOfreceUnRecorridoDeTareaQueExiste()
    {
        // El aviso arma «Para esto tiene que haber <Que>.» y, si hay, «Mostrame cómo: <título>» con el recorrido que lo crea.
        Assert.All(CatalogoAyuda.Recorridos.Where(r => r.Requisito is not null), r =>
        {
            var requisito = r.Requisito!;
            Assert.True(r.DeTarea, $"{r.Clave}: solo un recorrido de tarea tiene requisito");
            Assert.False(string.IsNullOrWhiteSpace(requisito.Que), $"{r.Clave}: el requisito dice qué falta");
            Assert.False(requisito.Que.TrimEnd().EndsWith('.'), $"{r.Clave}: el requisito va sin punto final");
            Assert.True(char.IsLower(requisito.Que[0]), $"{r.Clave}: el requisito sigue a «tiene que haber», en minúscula");
            if (requisito.Recorrido is null) return;
            var previo = CatalogoAyuda.Recorrido(requisito.Recorrido);
            Assert.True(previo is { DeTarea: true }, $"{r.Clave}: «{requisito.Recorrido}» no es un recorrido de tarea del catálogo");
            Assert.NotEqual(r.Clave, previo!.Clave);
        });
    }

    [Fact]
    public void UnaGuia_OfreceSoloLosRecorridosQueElUsuarioPuedeHacer()
    {
        // Una guía con varios recorridos: cada uno se ofrece según sus propios permisos de pantalla y de tarea.
        var guia = CatalogoAyuda.Guias.First(g => g.TodosLosRecorridos.Select(CatalogoAyuda.Recorrido).Any(r => r?.PermisosTarea is { Count: > 0 }));
        var conTarea = guia.TodosLosRecorridos.Select(CatalogoAyuda.Recorrido).First(r => r?.PermisosTarea is { Count: > 0 })!;
        var pantalla = conTarea.PermisosPantalla.Select(p => p.Clave);
        var deGuia = guia.Permisos.Select(p => p.Clave).Take(1);
        var sinTarea = Usuario([.. pantalla, .. deGuia]);
        var conPermiso = Usuario([.. pantalla, .. deGuia, .. conTarea.PermisosTarea!.Select(p => p.Clave)]);
        Assert.DoesNotContain(conTarea, CatalogoAyuda.RecorridosDe(sinTarea, guia));
        Assert.Contains(conTarea, CatalogoAyuda.RecorridosDe(conPermiso, guia));
    }

    [Fact]
    public void PermisosTarea_ExigeTodos_YUnPermisoAlternativoAlcanzaConCualquieraDeSusAcciones()
    {
        var cobrar = CatalogoAyuda.Recorrido("venta-cobrar")!;
        var cotizador = new[] { "ventas.view", "ventas.create", "cotizaciones.view", "cotizaciones.create", "cotizaciones.convert" };
        Assert.False(CatalogoAyuda.PuedeRecorrer(Usuario("ventas.view", "ventas.create", "ventas.confirm"), cobrar));
        Assert.True(CatalogoAyuda.PuedeRecorrer(Usuario([.. cotizador, "ventas.confirm"]), cobrar));

        var completar = CatalogoAyuda.Recorrido("venta-completar")!;
        Assert.True(CatalogoAyuda.PuedeRecorrer(Usuario("ventas.view", "ventas.update"), completar));
        Assert.True(CatalogoAyuda.PuedeRecorrer(Usuario("ventas.view", "ventas.editdraft"), completar));
        Assert.False(CatalogoAyuda.PuedeRecorrer(Usuario("ventas.view"), completar));
    }

    [Fact]
    public void UnPermisoAlternativo_SoloEnLosPermisosDeLaTarea()
    {
        // Las guías se ven con cualquiera de sus permisos y la pantalla exige todos los de [PermisoRequerido]: la alternativa no aplica ahí.
        Assert.All(CatalogoAyuda.Guias.SelectMany(g => g.Permisos), p => Assert.Null(p.AccionAlternativa));
        Assert.All(CatalogoAyuda.Recorridos.SelectMany(r => r.PermisosPantalla), p => Assert.Null(p.AccionAlternativa));
    }

    [Fact]
    public void CadaPermiso_ExisteEnElCatalogoDePermisos()
    {
        var catalogo = PermisosDelSeeder();
        var permisos = CatalogoAyuda.Guias.SelectMany(g => g.Permisos)
            .Concat(CatalogoAyuda.Recorridos.SelectMany(r => r.PermisosPantalla))
            .Concat(CatalogoAyuda.Recorridos.SelectMany(r => r.PermisosTarea ?? []))
            .Distinct();
        Assert.All(permisos, p => Assert.True(catalogo.Contains(p.Clave), $"El permiso {p.Clave} no está en RolesPermisosSeeder"));
        Assert.All(permisos.Where(p => p.AccionAlternativa is not null), p => Assert.True(catalogo.Contains($"{p.Modulo}.{p.AccionAlternativa}"),
            $"El permiso {p.Modulo}.{p.AccionAlternativa} no está en RolesPermisosSeeder"));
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
    public void CadaRecorrido_EmpiezaEnUnaPantallaQueSeAbreSinId()
    {
        // El centro de ayuda abre la pantalla del recorrido sin parámetros de ruta: si la tarea vive en una ficha, el recorrido empieza en
        // el listado y la abre con un paso «Tocar».
        foreach (var recorrido in CatalogoAyuda.Recorridos)
        {
            var controller = typeof(PermisoRequeridoAttribute).Assembly.GetTypes().Single(t => t.Name == recorrido.Pantalla.Controlador + "Controller");
            var accion = controller.GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .First(m => m.Name == recorrido.Pantalla.Accion && m.GetCustomAttribute<HttpPostAttribute>() is null);
            var obligatorios = accion.GetParameters()
                .Where(p => !p.HasDefaultValue && p.ParameterType.IsValueType && Nullable.GetUnderlyingType(p.ParameterType) is null)
                .Select(p => p.Name);
            Assert.True(!obligatorios.Any(), $"{recorrido.Clave}: {recorrido.Pantalla.Controlador}.{recorrido.Pantalla.Accion} pide {string.Join(", ", obligatorios)}");
        }
    }

    [Fact]
    public void CadaRecorrido_ExigeLosMismosPermisosQueSuPantalla()
    {
        foreach (var recorrido in CatalogoAyuda.Recorridos)
        {
            var controller = typeof(PermisoRequeridoAttribute).Assembly.GetTypes().Single(t => t.Name == recorrido.Pantalla.Controlador + "Controller");
            var accion = controller.GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .First(m => m.Name == recorrido.Pantalla.Accion && m.GetCustomAttribute<HttpPostAttribute>() is null);
            // El filtro corre una vez por atributo (controller y acción): hacen falta todos.
            var atributos = controller.GetCustomAttributes<PermisoRequeridoAttribute>(true).Concat(accion.GetCustomAttributes<PermisoRequeridoAttribute>(true)).ToList();
            Assert.All(atributos, a => Assert.True(string.IsNullOrEmpty(a.AccionAlternativa),
                $"{recorrido.Clave}: la pantalla acepta {a.Modulo}.{a.Accion} o {a.AccionAlternativa}; el catálogo no modela permisos alternativos"));
            var exigidos = atributos.Select(a => $"{a.Modulo}.{a.Accion}").ToHashSet();
            var declarados = recorrido.PermisosPantalla.Select(p => p.Clave).ToHashSet();
            Assert.True(exigidos.SetEquals(declarados),
                $"{recorrido.Clave}: la pantalla exige {string.Join(" y ", exigidos)} y el recorrido declara {string.Join(" y ", declarados)}");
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
    [InlineData("Views/Venta/_AyudaVenta.cshtml", "ventas", "Venta", "Details")]
    [InlineData("Views/Cotizacion/_AyudaCotizacion.cshtml", "ventas", "Cotizacion", "Detalles")]
    [InlineData("Views/Devolucion/_AyudaDevolucion.cshtml", "ventas", "Devolucion", "Detalles")]
    [InlineData("Views/ConfiguracionMoneda/_AyudaMoneda.cshtml", "moneda", "ConfiguracionMoneda", "Index")]
    [InlineData("Views/Proveedor/_AyudaProveedores.cshtml", "proveedores", "Proveedor", "Details")]
    [InlineData("Views/OrdenCompra/_AyudaOrdenCompra.cshtml", "proveedores", "OrdenCompra", "Details")]
    [InlineData("Views/CuentaPorPagar/_AyudaCuentasPorPagar.cshtml", "proveedores", "CuentaPorPagar", "Index")]
    [InlineData("Views/Tesoreria/_AyudaTesoreria.cshtml", "proveedores", "Tesoreria", "Index")]
    [InlineData("Views/Catalogo/_AyudaInventario.cshtml", "inventario", "Catalogo", "Index")]
    [InlineData("Views/Catalogo/_AyudaInventario.cshtml", "inventario", "Producto", "Unidades")]
    [InlineData("Views/Catalogo/_AyudaInventario.cshtml", "inventario", "CambiosPrecios", "Index")]
    [InlineData("Views/Catalogo/_AyudaInventario.cshtml", "inventario", "CambiosPrecios", "Simular")]
    [InlineData("Views/Seguridad/_AyudaSeguridad.cshtml", "seguridad", "Seguridad", "Index")]
    [InlineData("Views/Caja/_AyudaCaja.cshtml", "caja", "Caja", "Index")]
    [InlineData("Views/Documento/_AyudaDocumentos.cshtml", "documentos", "Documento", "Index")]
    [InlineData("Views/Ticket/_AyudaTickets.cshtml", "tablero", "Ticket", "Index")]
    [InlineData("Views/ConfiguracionPago/_AyudaConfiguracion.cshtml", "configuracion", "ConfiguracionPago", "MediosPago")]
    [InlineData("Views/Reporte/_AyudaReportes.cshtml", "reportes", "Reporte", "Index")]
    [InlineData("Views/MercadoLibre1/_AyudaMercadoLibre.cshtml", "mercadolibre", "MercadoLibre", "Orden")]
    [InlineData("Views/Cliente/_AyudaClientes.cshtml", "clientes", "Cliente", "Index")]
    public void ElDialogoDeUnaPantalla_MuestraLasGuiasDeSuModulo_SinTextoPropio(string dialogo, string modulo, string controlador, string accion)
    {
        var marcado = File.ReadAllText(Ruta(dialogo));
        var esperadas = CatalogoAyuda.Guias.Where(g => g.Modulo == modulo && g.Pantallas.Contains(new PantallaAyuda(controlador, accion)))
            .Select(g => g.Clave).ToHashSet();
        var pestanas = Regex.Matches(marcado, "new\\(\"(?<clave>[a-z0-9-]+)\", \"").Select(m => m.Groups["clave"].Value).ToList();

        Assert.NotEmpty(esperadas);
        Assert.Contains("~/Views/Ayuda/_DialogoGuias.cshtml", marcado);
        Assert.True(esperadas.IsSubsetOf(pestanas), $"{dialogo}: faltan las guías {string.Join(", ", esperadas.Except(pestanas))}");
        // Además de las de su módulo, puede sumar una guía general común a varios listados (la de planillas).
        Assert.All(pestanas, c => Assert.Contains(CatalogoAyuda.Guia(c)?.Modulo, new[] { modulo, CatalogoAyuda.ModuloGeneral }));
        Assert.DoesNotMatch("<(p|h3|table|ul|ol|section|div)[\\s>]", marcado);
    }

    [Fact]
    public void ElDialogoDeVentas_MuestraSoloLasGuiasQueElUsuarioPuedeVer()
    {
        PestanaAyuda[] pestanas = [new("hacer-una-venta", "Hacer una venta"), new("confirmar-cobrar-facturar", "Confirmar y cobrar"), new("cotizacion-a-venta", "De cotización a venta")];

        // Edita ventas pero no confirma, no factura ni crea: la guía de confirmar no se ve ni en el centro ni en el diálogo.
        var editor = CatalogoAyuda.GuiasDelDialogo(Usuario("ventas.view", "ventas.update"), pestanas).Select(x => x.Guia.Clave).ToList();
        Assert.Equal(["hacer-una-venta", "cotizacion-a-venta"], editor);
        Assert.Empty(CatalogoAyuda.GuiasDelDialogo(Usuario(), pestanas));
        Assert.Equal(3, CatalogoAyuda.GuiasDelDialogo(Usuario("ventas.view", "ventas.create"), pestanas).Count);
    }

    [Fact]
    public void ElDialogoDeInventario_MuestraSoloLasGuiasQueElUsuarioPuedeVer()
    {
        var marcado = File.ReadAllText(Ruta("Views/Catalogo/_AyudaInventario.cshtml"));
        var pestanas = Regex.Matches(marcado, "new\\(\"(?<clave>[a-z0-9-]+)\", \"(?<etiqueta>[^\"]+)\", \"(?<grupo>[^\"]+)\"\\)")
            .Select(m => new PestanaAyuda(m.Groups["clave"].Value, m.Groups["etiqueta"].Value, m.Groups["grupo"].Value)).ToList();
        Assert.Equal(13, pestanas.Count);
        Assert.Equal(["Productos", "Stock", "Precios"], pestanas.Select(p => p.Grupo).Distinct());

        // Un vendedor solo consulta: ve cómo buscar, no cómo cargar, ajustar el stock, atender alertas ni aumentar precios.
        Assert.Equal(["buscar-un-producto"], CatalogoAyuda.GuiasDelDialogo(Usuario("productos.view"), pestanas).Select(x => x.Guia.Clave));
        // Un repositor ajusta el stock y atiende alertas, pero no carga productos ni cambia precios. Ve la guía de planillas porque puede
        // subir el stock contado con una.
        Assert.Equal(["buscar-un-producto", "planillas-importar-exportar", "ajustar-stock", "alertas-de-stock"],
            CatalogoAyuda.GuiasDelDialogo(Usuario("productos.view", "movimientos.view", "movimientos.create", "stock.viewalerts"), pestanas).Select(x => x.Guia.Clave));
        Assert.Single(CatalogoAyuda.RecorridosDePantalla(Usuario("productos.view"), "Catalogo", "Index"));
        Assert.Empty(CatalogoAyuda.RecorridosDePantalla(Usuario("movimientos.view"), "Catalogo", "Index"));
        // El repositor también tiene «Mostrame cómo hacerlo» para cargar el stock contado con una planilla y para ajustar el stock, después
        // del recorrido de la pantalla.
        Assert.Equal(["inventario-productos", "planillas-stock", "inventario-ajustar-stock"],
            CatalogoAyuda.RecorridosDePantalla(Usuario("productos.view", "movimientos.view", "movimientos.create"), "Catalogo", "Index").Select(r => r.Clave));
    }

    [Fact]
    public void ElDialogoDeSeguridad_MuestraLaListaDeTareas_YSoloLoQueElUsuarioPuedeHacer()
    {
        var marcado = File.ReadAllText(Ruta("Views/Seguridad/_AyudaSeguridad.cshtml"));
        var pestanas = Regex.Matches(marcado, "new\\(\"(?<clave>[a-z0-9-]+)\", \"(?<etiqueta>[^\"]+)\", \"(?<grupo>[^\"]+)\"\\)")
            .Select(m => new PestanaAyuda(m.Groups["clave"].Value, m.Groups["etiqueta"].Value, m.Groups["grupo"].Value)).ToList();
        Assert.Equal(12, pestanas.Count);
        Assert.True(pestanas.Count > CatalogoAyuda.MaximoPestanas, "Seguridad tiene que mostrar la lista «¿Qué querés hacer?»");
        Assert.Equal(["Usuarios", "Roles y permisos"], pestanas.Select(p => p.Grupo).Distinct());

        // Quien atiende a los usuarios (ver y editar) no ve cómo crear usuarios, resetear contraseñas ni tocar roles.
        var supervisor = Usuario("usuarios.view", "usuarios.update");
        Assert.Equal(["seguridad-editar-usuario", "seguridad-bloquear-usuario", "seguridad-confirmar-email", "seguridad-varios-usuarios"],
            CatalogoAyuda.GuiasDelDialogo(supervisor, pestanas).Select(x => x.Guia.Clave));
        // De varios usuarios a la vez, bloquear, desmarcar y cambiar la sucursal: activar y desactivar piden además dar de baja. De la fila,
        // ver, confirmar el email y desbloquear; desactivar, reactivar y dar de baja también piden dar de baja, y los de roles, ver roles.
        Assert.Equal(["seguridad-editar-usuario", "seguridad-bloquear-usuario", "seguridad-varios-bloquear", "seguridad-varios-limpiar",
                "seguridad-varios-cambiar-sucursal", "seguridad-ver-usuario", "seguridad-confirmar-email", "seguridad-desbloquear-usuario"],
            CatalogoAyuda.RecorridosDePantalla(supervisor, "Seguridad", "Index").Select(r => r.Clave));
        // El recorrido de editar sigue en la página de edición.
        Assert.Equal(["seguridad-editar-usuario"], CatalogoAyuda.RecorridosDePantalla(supervisor, "Seguridad", "EditUsuario").Select(r => r.Clave));
        Assert.Empty(CatalogoAyuda.GuiasDelDialogo(Usuario("usuarios.view"), pestanas));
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
    public void SinPermisos_SoloVeLasGuiasGenerales_YNingunRecorrido()
    {
        var sinPermisos = Usuario();
        var visibles = CatalogoAyuda.GuiasVisibles(sinPermisos);

        Assert.Contains(visibles, g => g.Clave == "primeros-pasos");
        Assert.All(visibles, g => Assert.Equal(CatalogoAyuda.ModuloGeneral, g.Modulo));
        Assert.Empty(CatalogoAyuda.RecorridosDePantalla(sinPermisos, "Venta", "Create"));
    }

    [Fact]
    public void SinSesion_NoVeNingunaGuia_NiLasGenerales()
    {
        var anonimo = new ClaimsPrincipal(new ClaimsIdentity());
        Assert.Empty(CatalogoAyuda.GuiasVisibles(anonimo));
        Assert.Empty(CatalogoAyuda.GuiasDePantalla(anonimo, "Dashboard", "Index"));
    }

    [Fact]
    public void LaGuiaGeneral_SeOfreceEnElInicio()
    {
        Assert.Contains(CatalogoAyuda.GuiasDePantalla(Usuario(), "Dashboard", "Index"), g => g.Clave == "primeros-pasos");
        Assert.Equal(CatalogoAyuda.ModuloGeneral, CatalogoAyuda.Modulos[0].Clave);
    }

    [Fact]
    public void ElRecorridoDeNuevaVenta_ExigePoderCrearVentas()
    {
        Assert.Single(CatalogoAyuda.RecorridosDePantalla(
            Usuario("ventas.view", "ventas.create", "cotizaciones.view", "cotizaciones.create", "cotizaciones.convert"), "Venta", "Create"));
        // Sin los tres de cotizaciones, Nueva venta es el formulario por pasos, que no tiene las anclas del cotizador.
        Assert.Empty(CatalogoAyuda.RecorridosDePantalla(Usuario("ventas.view", "ventas.create", "cotizaciones.view"), "Venta", "Create"));
        // VentaController exige ventas.view en la clase: sin él, el enlace del recorrido daría acceso denegado.
        Assert.Empty(CatalogoAyuda.RecorridosDePantalla(Usuario("ventas.create"), "Venta", "Create"));
        Assert.Empty(CatalogoAyuda.RecorridosDePantalla(Usuario("ventas.editdraft"), "Venta", "Create"));
        Assert.Empty(CatalogoAyuda.RecorridosDePantalla(Usuario("ventas.create"), "Venta", "Index"));
    }

    [Fact]
    public void ElPanelDeUnaPantalla_SeparaGuiasDeLaPantallaYDelModulo()
    {
        var usuario = Usuario("ventas.view", "ventas.create", "ventas.confirm", "cotizaciones.view");

        // Una pantalla del módulo sin guías propias (desde la etapa 3, el listado de Ventas tiene las suyas).
        var dePantalla = CatalogoAyuda.GuiasDePantalla(usuario, "Venta", "Delete");
        var delModulo = CatalogoAyuda.GuiasDelModulo(usuario, "Venta", "Delete").Select(g => g.Clave).ToList();

        Assert.Empty(dePantalla);
        Assert.Contains("hacer-una-venta", delModulo);
        Assert.DoesNotContain("actualizar-cotizacion", delModulo);
        Assert.Contains(CatalogoAyuda.GuiasDePantalla(usuario, "Venta", "Index"), g => g.Clave == "buscar-ventas");
    }

    // ───────────────────────── Buscador ─────────────────────────

    [Theory]
    [InlineData("cotizacion del dolar", "actualizar-cotizacion")]
    [InlineData("COTIZACIÓN DÓLAR", "actualizar-cotizacion")]
    [InlineData("usd", "tres-monedas")]
    [InlineData("cobr", "confirmar-cobrar-facturar")]
    [InlineData("comprobante", "confirmar-cobrar-facturar")]
    [InlineData("presupuesto", "cotizacion-a-venta")]
    [InlineData("artículo", "buscar-un-producto")]
    [InlineData("existencias", "ajustar-stock")]
    [InlineData("inflación", "aumentar-precios")]
    [InlineData("cerrar sesión", "primeros-pasos")]
    [InlineData("imprimir manual", "primeros-pasos")]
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
        Assert.Equal("dolar 💵", AyudaBuscador.Normalizar("Dólar 💵"));
    }

    [Theory]
    [InlineData("dólar 💵")]
    [InlineData("💵💵💵")]
    public void Buscar_ConEmojis_NoFalla(string consulta)
    {
        var resultados = AyudaBuscador.Buscar(CatalogoAyuda.Guias, consulta);
        if (consulta.StartsWith('d'))
            Assert.NotEmpty(resultados);

        // El recorte a LargoMaximoConsulta puede partir un emoji por la mitad.
        var larga = new string('a', AyudaBuscador.LargoMaximoConsulta - 1) + "💵";
        Assert.Empty(AyudaBuscador.Buscar(CatalogoAyuda.Guias, larga));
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
