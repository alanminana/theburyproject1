using System.Collections.Concurrent;
using System.Net;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Tests.Helpers;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// S-15 (tanda 6 de Proveedores): el listado de proveedores.
/// <list type="bullet">
/// <item>«Le debés» y el filtro «Con deuda vencida» solo con <c>cuentasporpagar.view</c>; sin el permiso el servidor ni consulta la deuda
/// (se cuenta cada llamada a <see cref="ICuentaPorPagarService.ObtenerDeudaPorProveedorAsync"/>).</item>
/// <item>«Órdenes abiertas» y «Con órdenes esperando» solo con <c>ordenescompra.view</c>.</item>
/// <item>Los filtros rápidos filtran en el servidor sobre todas las páginas y muestran su cantidad.</item>
/// <item>La búsqueda también encuentra por contacto y por teléfono (P-21).</item>
/// <item>«Más» de la fila: Nueva orden, Registrar pago, Editar datos, Desactivar o Reactivar y Eliminar, cada una con su permiso.</item>
/// </list>
/// </summary>
[Collection("HttpIntegration.3")]
public class ProveedorListadoHttpTests(ProveedorListadoHttpTests.FabricaQueCuentaLecturas factory)
    : IClassFixture<ProveedorListadoHttpTests.FabricaQueCuentaLecturas>, IAsyncLifetime
{
    private const string LeerDeuda = nameof(ICuentaPorPagarService.ObtenerDeudaPorProveedorAsync);
    private const string LeerOrdenes = nameof(IProveedorService.ObtenerOrdenesAbiertasAsync);

    /// <summary>Más proveedores con deuda vencida que los de una página (25): el filtro y su cantidad tienen que ir sobre todas.</summary>
    private const int ConVencido = 26;

    private static readonly string[] TodosLosPermisos =
    [
        "proveedores.view", "proveedores.update", "proveedores.delete", "ordenescompra.view", "ordenescompra.create",
        "cuentasporpagar.view", "cuentasporpagar.pay"
    ];

    private Datos _datos = null!;

    /// <summary>La aplicación de siempre, con las dos lecturas del listado contadas (envuelven al servicio real).</summary>
    public sealed class FabricaQueCuentaLecturas : CustomWebApplicationFactory
    {
        public ConcurrentDictionary<string, int> Lecturas { get; } = new();

        internal Datos? Datos { get; set; }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.ConfigureTestServices(s =>
            {
                s.AddScoped<CuentaPorPagarService>();
                s.AddScoped<ProveedorService>();
                s.AddScoped<ICuentaPorPagarService>(sp => LecturasContadas<ICuentaPorPagarService>.Envolver(sp.GetRequiredService<CuentaPorPagarService>(), Lecturas));
                s.AddScoped<IProveedorService>(sp => LecturasContadas<IProveedorService>.Envolver(sp.GetRequiredService<ProveedorService>(), Lecturas));
            });
        }
    }

    /// <summary>Los proveedores sembrados, con una marca propia en la razón social para buscar solo a ellos.</summary>
    internal sealed record Datos(string Marca, IReadOnlyList<int> Vencidos, int AlDia, int AFavor, int Esperando, int Borrador, int Contacto,
        int Telefono, int Inactivo)
    {
        /// <summary>Los activos sembrados (el inactivo no entra en el listado por defecto).</summary>
        public int Activos => Vencidos.Count + 6;
    }

    public async Task InitializeAsync()
    {
        await factory.SembrarPermisosAsync();
        _datos = factory.Datos ??= await SembrarAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<Datos> SembrarAsync()
    {
        using var scope = factory.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var marca = $"S15L{Guid.NewGuid():N}"[..12];
        // La base es de esta clase (una fábrica por clase) y se siembra una vez: los CUIT no chocan con nada.
        var cuit = 30_800_000_000L;

        Proveedor Nuevo(string nombre, bool activo = true, string? contacto = null, string? telefono = null)
        {
            var p = new Proveedor
            {
                Cuit = (cuit++).ToString(), RazonSocial = $"{marca} {nombre}", Activo = activo, Contacto = contacto, Telefono = telefono
            };
            ctx.Proveedores.Add(p);
            return p;
        }

        var vencidos = Enumerable.Range(1, ConVencido).Select(n => Nuevo($"Vencido {n:D2}")).ToList();
        var alDia = Nuevo("Al dia");
        var aFavor = Nuevo("A favor");
        var esperando = Nuevo("Esperando");
        var borrador = Nuevo("Borrador");
        var contacto = Nuevo("Contacto", contacto: "Eulalia Quintana");
        var telefono = Nuevo("Telefono", telefono: "(0299) 443-8871");
        var inactivo = Nuevo("Inactivo", activo: false);
        await ctx.SaveChangesAsync();

        var hoy = DateTime.UtcNow.Date;
        void Comprobante(Proveedor p, TipoComprobanteProveedor tipo, decimal saldo, DateTime? vence) =>
            ctx.ComprobantesProveedor.Add(new ComprobanteProveedor
            {
                ProveedorId = p.Id, Tipo = tipo, NumeroComprobante = $"S15-{p.Id}-{tipo}", FechaEmision = hoy.AddDays(-40),
                FechaVencimiento = vence, ImporteNeto = saldo, ImporteIva = 0m, ImporteTotal = saldo, SaldoPendiente = saldo,
                Estado = EstadoComprobanteProveedor.Pendiente
            });
        foreach (var p in vencidos.Append(inactivo))
            Comprobante(p, TipoComprobanteProveedor.Factura, 1_234.56m, hoy.AddDays(-10));
        Comprobante(alDia, TipoComprobanteProveedor.Factura, 5_432.10m, hoy.AddDays(20));
        Comprobante(aFavor, TipoComprobanteProveedor.NotaCredito, 777.77m, null);

        void Orden(Proveedor p, EstadoOrdenCompra estado) =>
            ctx.OrdenesCompra.Add(new OrdenCompra
            {
                Numero = $"OC-S15-{p.Id}-{estado}", ProveedorId = p.Id, Estado = estado, FechaEmision = DateTime.UtcNow, Total = 100m
            });
        Orden(esperando, EstadoOrdenCompra.Confirmada);
        Orden(esperando, EstadoOrdenCompra.Borrador);
        Orden(borrador, EstadoOrdenCompra.Borrador);
        await ctx.SaveChangesAsync();

        return new Datos(marca, vencidos.Select(p => p.Id).ToList(), alDia.Id, aFavor.Id, esperando.Id, borrador.Id, contacto.Id,
            telefono.Id, inactivo.Id);
    }

    /// <summary>La página y cuántas veces se leyó la deuda y las órdenes abiertas para armarla.</summary>
    private async Task<(string Html, int Deuda, int Ordenes)> ListadoAsync(string query, params string[] permisos)
    {
        using var client = await factory.ClienteConPermisosAsync(permisos);
        var deuda = factory.Lecturas.GetValueOrDefault(LeerDeuda);
        var ordenes = factory.Lecturas.GetValueOrDefault(LeerOrdenes);
        var respuesta = await client.GetAsync("/Proveedor?" + query);
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        // Los textos con tilde salen codificados («deb&#xE9;s»): se comparan ya decodificados.
        var html = WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());
        return (html, factory.Lecturas.GetValueOrDefault(LeerDeuda) - deuda, factory.Lecturas.GetValueOrDefault(LeerOrdenes) - ordenes);
    }

    private string Buscar => "searchTerm=" + Uri.EscapeDataString(_datos.Marca);

    private static string Texto(string html) => Regex.Replace(Regex.Replace(html, "<[^>]+>", " "), @"\s+", " ");

    private static string Fila(string html, int id)
    {
        var fila = Regex.Match(html, $"<tr data-proveedor-row-id=\"{id}\".*?</tr>", RegexOptions.Singleline);
        Assert.True(fila.Success, $"falta la fila del proveedor {id}");
        return fila.Value;
    }

    private static string Tbody(string html) => Regex.Match(html, "(?s)<tbody id=\"proveedores-tbody\">.*?</tbody>").Value;

    private static int[] Filas(string html) =>
        Regex.Matches(html, "<tr data-proveedor-row-id=\"(\\d+)\"").Select(m => int.Parse(m.Groups[1].Value)).ToArray();

    private static string? Chip(string html, string texto) =>
        Regex.Match(html, "<nav class=\"erp-filtros-rapidos\".*?</nav>", RegexOptions.Singleline) is { Success: true } nav
        && Regex.Match(nav.Value, $"<a [^>]*>\\s*{Regex.Escape(texto)}.*?</a>", RegexOptions.Singleline) is { Success: true } chip
            ? chip.Value
            : null;

    // ---------------------------------------------------------------------------------------------------------------------------------
    // Columnas y filtros según los permisos
    // ---------------------------------------------------------------------------------------------------------------------------------

    [Fact]
    public async Task SoloConVerProveedores_SinDeudaNiOrdenes_YElServidorNoLasConsulta()
    {
        var (html, deuda, ordenes) = await ListadoAsync(Buscar, "proveedores.view");

        Assert.Equal(0, deuda);
        Assert.Equal(0, ordenes);
        Assert.DoesNotContain("data-col=\"deuda\"", html);
        Assert.DoesNotContain("data-col=\"ordenes\"", html);
        Assert.DoesNotContain("erp-filtros-rapidos", html);
        // El filtro y no su texto: la guía de la página nombra los dos.
        Assert.Null(Chip(html, "Con deuda vencida"));
        Assert.Null(Chip(html, "Con órdenes esperando"));
        Assert.DoesNotContain("1.234,56", html);
        // Lo del propio módulo sigue: nombre, teléfono y «Ver». «Qué le compramos» ya no es una columna del listado.
        Assert.Contains("<th scope=\"col\" data-col=\"telefono\">Teléfono</th>", html);
        Assert.DoesNotContain("data-col=\"compra\"", html);
        Assert.Contains("(0299) 443-8871", Fila(html, _datos.Telefono));
        Assert.Contains("Contacto: Eulalia Quintana", Fila(html, _datos.Contacto));
        // Con solo lectura la fila queda con «Ver»: no hay nada que ofrecer en «Más».
        Assert.Contains(">Ver</a>", Fila(html, _datos.AlDia));
        Assert.DoesNotContain("popovertarget=\"proveedor-mas-", html);
    }

    [Fact]
    public async Task ConVerCuentasPorPagar_LeDebes_SinDeuda_TenesAFavor_YVencido_ConUnaSolaLectura()
    {
        var (html, deuda, ordenes) = await ListadoAsync(Buscar, "proveedores.view", "cuentasporpagar.view");

        Assert.Equal(1, deuda);
        Assert.Equal(0, ordenes);
        Assert.Contains("<th scope=\"col\" data-col=\"deuda\">Le debés</th>", html);
        Assert.DoesNotContain("data-col=\"ordenes\"", html);

        var alDia = Texto(Fila(html, _datos.AlDia));
        Assert.Contains("Le debés $ 5.432,10", alDia);
        Assert.DoesNotContain("vencido", alDia);
        Assert.Contains("Tenés a favor $ 777,77", Texto(Fila(html, _datos.AFavor)));
        Assert.Contains("Sin deuda", Texto(Fila(html, _datos.Contacto)));
        Assert.Contains("Le debés $ 1.234,56 · vencido $ 1.234,56", Texto(Fila(html, _datos.Vencidos[0])));

        // El filtro con la cantidad de todos los que tienen deuda vencida (más de una página), y sin el de órdenes.
        var chip = Chip(html, "Con deuda vencida");
        Assert.NotNull(chip);
        Assert.Contains($"<span class=\"erp-filtros-rapidos__cantidad\">{ConVencido}</span>", chip);
        Assert.DoesNotContain("aria-current", chip);
        Assert.Contains("conDeudaVencida=true", chip);
        Assert.Null(Chip(html, "Con órdenes esperando"));
    }

    [Fact]
    public async Task ConVerOrdenes_OrdenesAbiertas_EsperandoOEnBorrador_SinLeerLaDeuda()
    {
        var (html, deuda, ordenes) = await ListadoAsync(Buscar, "proveedores.view", "ordenescompra.view");

        Assert.Equal(0, deuda);
        Assert.Equal(1, ordenes);
        Assert.Contains("<th scope=\"col\" data-col=\"ordenes\">Órdenes abiertas</th>", html);
        Assert.DoesNotContain("data-col=\"deuda\"", html);
        Assert.Null(Chip(html, "Con deuda vencida"));

        // «Esperando» tiene una mandada y un borrador: cuenta la que espera mercadería.
        Assert.Contains("1 orden esperando mercadería", Texto(Fila(html, _datos.Esperando)));
        Assert.Contains("1 orden en borrador", Texto(Fila(html, _datos.Borrador)));
        Assert.Contains("Ninguna", Texto(Fila(html, _datos.AlDia)));

        var chip = Chip(html, "Con órdenes esperando");
        Assert.NotNull(chip);
        Assert.Contains("<span class=\"erp-filtros-rapidos__cantidad\">1</span>", chip);
    }

    // ---------------------------------------------------------------------------------------------------------------------------------
    // Filtros rápidos
    // ---------------------------------------------------------------------------------------------------------------------------------

    [Fact]
    public async Task ConDeudaVencida_FiltraSobreTodasLasPaginas_ConSuCantidad_YSeConserva()
    {
        var permisos = new[] { "proveedores.view", "cuentasporpagar.view" };
        var (pagina1, _, _) = await ListadoAsync(Buscar + "&conDeudaVencida=true", permisos);
        var (pagina2, _, _) = await ListadoAsync(Buscar + "&conDeudaVencida=true&pageNumber=2", permisos);

        var filas = Filas(pagina1).Concat(Filas(pagina2)).ToArray();
        Assert.Equal(25, Filas(pagina1).Length);
        Assert.Equal(_datos.Vencidos.Order(), filas.Order());
        Assert.Contains($"1–25 de {ConVencido} proveedores activos", Texto(pagina1));

        // El elegido se marca y, tocado de nuevo, se quita; el conteo ofrece quitarlo y la búsqueda en vivo lo conserva.
        var chip = Chip(pagina1, "Con deuda vencida");
        Assert.NotNull(chip);
        Assert.Contains("aria-current=\"true\"", chip);
        Assert.Contains($"<span class=\"erp-filtros-rapidos__cantidad\">{ConVencido}</span>", chip);
        Assert.DoesNotContain("conDeudaVencida", Regex.Match(chip, "href=\"([^\"]*)\"").Groups[1].Value);
        Assert.Contains("aria-label=\"Quitar el filtro «Con deuda vencida»\"", pagina1);
        Assert.Contains("<input type=\"hidden\" name=\"conDeudaVencida\" value=\"true\" />", pagina1);
        Assert.Matches("rel=\"next\" href=\"[^\"]*conDeudaVencida=true[^\"]*pageNumber=2", pagina1);
    }

    [Fact]
    public async Task ConOrdenesEsperando_SoloLosQueEsperanMercaderia_NoLosBorradores()
    {
        var (html, _, _) = await ListadoAsync(Buscar + "&conOrdenesEsperando=true", "proveedores.view", "ordenescompra.view");

        Assert.Equal(new[] { _datos.Esperando }, Filas(html));
        Assert.Contains("aria-current=\"true\"", Chip(html, "Con órdenes esperando") ?? "");
    }

    [Fact]
    public async Task SinElPermiso_ElFiltroRapidoDeLaDireccionSeIgnora_YNoConsulta()
    {
        var (html, deuda, ordenes) = await ListadoAsync(Buscar + "&conDeudaVencida=true&conOrdenesEsperando=true", "proveedores.view");

        Assert.Equal(0, deuda);
        Assert.Equal(0, ordenes);
        Assert.Contains($"de {_datos.Activos} proveedores activos", Texto(html));
        Assert.DoesNotContain("name=\"conDeudaVencida\"", html);
        Assert.DoesNotContain("name=\"conOrdenesEsperando\"", html);
        Assert.DoesNotContain("conDeudaVencida=true", html);
    }

    [Fact]
    public async Task UnFiltroRapidoSinResultados_NoEsElListadoVacio_YOfreceQuitarlo()
    {
        var (html, _, _) = await ListadoAsync("searchTerm=Eulalia&conDeudaVencida=true", "proveedores.view", "cuentasporpagar.view");

        Assert.Empty(Filas(html));
        Assert.Contains("Ningún proveedor activo de esta búsqueda tiene deuda vencida", Texto(html));
        Assert.DoesNotContain("Todavía no cargaste proveedores", html);
        Assert.Matches("<a href=\"/Proveedor\\?searchTerm=Eulalia\" class=\"btn-erp-secondary no-underline\">Quitar el filtro</a>", html);
    }

    // ---------------------------------------------------------------------------------------------------------------------------------
    // Búsqueda (P-21) y búsqueda en vivo
    // ---------------------------------------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData("eulalia", "Contacto")]
    [InlineData("QUINTANA", "Contacto")]
    [InlineData("443-8871", "Telefono")]
    [InlineData("4438871", "Telefono")]
    [InlineData("(0299) 443", "Telefono")]
    public async Task LaBusqueda_EncuentraPorContactoYPorTelefono(string buscado, string cual)
    {
        var (html, _, _) = await ListadoAsync("searchTerm=" + Uri.EscapeDataString(buscado), "proveedores.view");

        Assert.Equal(new[] { cual == "Contacto" ? _datos.Contacto : _datos.Telefono }, Filas(html));
        Assert.Contains("placeholder=\"Nombre, CUIT, contacto o teléfono\"", html);
    }

    [Fact]
    public async Task LaBusquedaEnVivo_DevuelveSoloLaRegion_ConLosFiltrosRapidos()
    {
        var (html, deuda, _) = await ListadoAsync(Buscar + "&conDeudaVencida=true&parcial=true", "proveedores.view", "cuentasporpagar.view");

        Assert.StartsWith("<div id=\"proveedores-resultados\"", html.TrimStart());
        Assert.DoesNotContain("id=\"form-filtros\"", html);
        Assert.Equal(1, deuda);
        Assert.Contains("aria-current=\"true\"", Chip(html, "Con deuda vencida") ?? "");
        Assert.Equal(25, Filas(html).Length);
    }

    // ---------------------------------------------------------------------------------------------------------------------------------
    // Exportar (Planillas/Bajar) con los filtros rápidos
    // ---------------------------------------------------------------------------------------------------------------------------------

    [Fact]
    public async Task Exportar_SinElPermiso_NiLeeLaDeudaNiLasOrdenes_YConElPermisoLasLeeUnaVez()
    {
        async Task<(int[] Ids, int Deuda, int Ordenes)> BajarAsync(string filtro, params string[] permisos)
        {
            using var client = await factory.ClienteConPermisosAsync(permisos);
            var deuda = factory.Lecturas.GetValueOrDefault(LeerDeuda);
            var ordenes = factory.Lecturas.GetValueOrDefault(LeerOrdenes);
            var respuesta = await client.GetAsync($"/Planillas/Bajar?entidad=Proveedor&formato=Csv&{Buscar}{filtro}");
            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            var filas = CsvErp.Leer(new StringReader((await respuesta.Content.ReadAsStringAsync()).TrimStart('\uFEFF'))).Skip(1);
            return (filas.Select(f => int.Parse(f[0])).Order().ToArray(),
                factory.Lecturas.GetValueOrDefault(LeerDeuda) - deuda, factory.Lecturas.GetValueOrDefault(LeerOrdenes) - ordenes);
        }

        var (sinPermiso, deudaSin, ordenesSin) = await BajarAsync("&conDeudaVencida=true&conOrdenesEsperando=true",
            "proveedores.view", "proveedores.export");
        Assert.Equal(0, deudaSin);
        Assert.Equal(0, ordenesSin);
        Assert.Equal(_datos.Activos, sinPermiso.Length);

        var (conPermiso, deudaCon, ordenesCon) = await BajarAsync("&conDeudaVencida=true",
            "proveedores.view", "proveedores.export", "cuentasporpagar.view", "ordenescompra.view");
        Assert.Equal(1, deudaCon);
        Assert.Equal(0, ordenesCon);
        Assert.Equal(_datos.Vencidos.Order(), conPermiso);
    }

    // ---------------------------------------------------------------------------------------------------------------------------------
    // «Más» de la fila
    // ---------------------------------------------------------------------------------------------------------------------------------

    [Fact]
    public async Task MasDeLaFila_ConTodosLosPermisos_OfreceCadaAccion_YVuelveAlListado()
    {
        var (html, _, _) = await ListadoAsync(Buscar + "&estado=todos", TodosLosPermisos);
        var vuelta = "returnUrl=" + Uri.EscapeDataString($"/Proveedor?{Buscar}&estado=todos");

        // Con historia (órdenes): todo menos Eliminar.
        var esperando = Fila(html, _datos.Esperando);
        Assert.Contains($"popovertarget=\"proveedor-mas-{_datos.Esperando}\"", esperando);
        Assert.Matches($"(?s)href=\"/OrdenCompra/Create\\?proveedorId={_datos.Esperando}&{Regex.Escape(vuelta)}\"[^>]*>.*?Nueva orden", esperando);
        Assert.Matches($"(?s)href=\"/CuentaPorPagar/Pagar\\?proveedorId={_datos.Esperando}&{Regex.Escape(vuelta)}\"[^>]*>.*?Registrar pago", esperando);
        Assert.Contains($"data-proveedor-modal-action=\"open\" data-proveedor-modal=\"edit\" data-proveedor-id=\"{_datos.Esperando}\"", esperando);
        Assert.Contains("Editar datos", esperando);
        Assert.Matches($"action=\"/Proveedor/CambiarActividad/{_datos.Esperando}\"", esperando);
        Assert.Contains("name=\"activo\" value=\"false\"", esperando);
        Assert.Matches("name=\"rowVersion\" value=\"[A-Za-z0-9+/=]+\"", esperando);
        Assert.Contains("data-confirm-title=\"Desactivar el proveedor\"", esperando);
        Assert.DoesNotContain("data-proveedor-delete-form", esperando);
        Assert.DoesNotContain("Reactivar", esperando);

        // Sin historia: Desactivar y, separado al final, Eliminar.
        var contacto = Fila(html, _datos.Contacto);
        Assert.Contains("Desactivar", contacto);
        Assert.Matches("(?s)Desactivar.*?<hr aria-hidden=\"true\" />.*?data-proveedor-delete-form", contacto);

        // Inactivo: Reactivar sin confirmación y sin «Nueva orden»; el pago sigue.
        var inactivo = Fila(html, _datos.Inactivo);
        Assert.Contains("Reactivar", inactivo);
        Assert.Contains("name=\"activo\" value=\"true\"", inactivo);
        Assert.DoesNotContain("data-confirm", inactivo);
        Assert.DoesNotContain("Nueva orden", inactivo);
        Assert.Contains("Registrar pago", inactivo);

        // «Editar» ya no es un botón suelto de la fila: está en «Más» como «Editar datos».
        var tbody = Tbody(html);
        Assert.Contains("data-proveedor-modal=\"edit\"", tbody);
        Assert.DoesNotMatch("class=\"btn-erp-[^\"]*\"[^>]*data-proveedor-modal=\"edit\"", tbody);
    }

    [Fact]
    public async Task MasDeLaFila_SoloConEditar_EditarDatosYDesactivar_SinOrdenPagoNiEliminar()
    {
        var (html, deuda, ordenes) = await ListadoAsync(Buscar, "proveedores.view", "proveedores.update");

        var fila = Fila(html, _datos.Contacto);
        Assert.Contains("Editar datos", fila);
        Assert.Contains("Desactivar", fila);
        Assert.DoesNotContain("Nueva orden", fila);
        Assert.DoesNotContain("Registrar pago", fila);
        Assert.DoesNotContain("data-proveedor-delete-form", fila);
        Assert.DoesNotContain("<hr", fila);
        Assert.Equal(0, deuda);
        Assert.Equal(0, ordenes);
    }

    [Fact]
    public async Task MasDeLaFila_ConCrearOrdenesSinVerlas_NoOfreceNuevaOrden()
    {
        // Como el encabezado de la ficha: «Nueva orden» exige ver y crear órdenes; «Registrar pago», ver y pagar la cuenta.
        var (html, _, _) = await ListadoAsync(Buscar, "proveedores.view", "ordenescompra.create", "cuentasporpagar.pay");
        var filas = Tbody(html);

        Assert.Contains($"data-proveedor-row-id=\"{_datos.AlDia}\"", filas);
        Assert.DoesNotContain("Nueva orden", filas);
        Assert.DoesNotContain("Registrar pago", filas);
    }
}

/// <summary>Envuelve un servicio real y cuenta cada llamada por nombre de método.</summary>
public class LecturasContadas<T> : DispatchProxy where T : class
{
    private T _real = null!;
    private ConcurrentDictionary<string, int> _lecturas = null!;

    public static T Envolver(T real, ConcurrentDictionary<string, int> lecturas)
    {
        var proxy = Create<T, LecturasContadas<T>>();
        var envoltorio = (LecturasContadas<T>)(object)proxy;
        envoltorio._real = real;
        envoltorio._lecturas = lecturas;
        return proxy;
    }

    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        ArgumentNullException.ThrowIfNull(targetMethod);
        _lecturas.AddOrUpdate(targetMethod.Name, 1, (_, n) => n + 1);
        try
        {
            return targetMethod.Invoke(_real, args);
        }
        catch (TargetInvocationException e) when (e.InnerException is not null)
        {
            ExceptionDispatchInfo.Capture(e.InnerException).Throw();
            throw;
        }
    }
}
