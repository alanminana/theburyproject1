using System.Net;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// 2026-12-24, pedido del propietario: los listados de clientes y de proveedores muestran por defecto solo los activos, con
/// el filtro «Estado» para ver los inactivos o todos; el estado elegido se conserva en los enlaces y, si solo quedan inactivos,
/// el listado vacío lo dice en lugar de «no hay». Y una orden de compra ya hecha conserva su proveedor aunque esté inactivo.
/// Datos sintéticos; cada prueba busca por un nombre propio.
/// </summary>
[Collection("HttpIntegration.3")]
public class ListadosEstadoActividadHttpTests : IClassFixture<CustomWebApplicationFactory>
{
    private static int _seq;
    private readonly CustomWebApplicationFactory _factory;

    public ListadosEstadoActividadHttpTests(CustomWebApplicationFactory factory) => _factory = factory;

    private async Task ClientesAsync(params (string Apellido, bool Activo)[] clientes)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.RevalidacionCalidadSuspendida = true;
        foreach (var (apellido, activo) in clientes)
        {
            db.Clientes.Add(new Cliente
            {
                TipoDocumento = "DNI",
                NumeroDocumento = (33_000_000 + Interlocked.Increment(ref _seq)).ToString(),
                Apellido = apellido, Nombre = "Ana", Domicilio = "Calle 1", Activo = activo,
                CondicionIva = CondicionIvaCliente.ConsumidorFinal,
            });
        }
        await db.SaveChangesAsync();
    }

    private async Task<List<Proveedor>> ProveedoresAsync(params (string RazonSocial, bool Activo)[] proveedores)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.RevalidacionCalidadSuspendida = true;
        var creados = proveedores.Select(p => new Proveedor
        {
            Cuit = ValoresProvisionales.CuitProveedor, RazonSocial = p.RazonSocial, Activo = p.Activo,
        }).ToList();
        db.Proveedores.AddRange(creados);
        await db.SaveChangesAsync();
        return creados;
    }

    private async Task<string> GetAsync(string url)
    {
        await _factory.SeedTestUserAsync();
        var respuesta = await _factory.CreateAuthenticatedClient().GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        return WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());
    }

    private static string EnlaceVerInactivos(string html)
    {
        var enlace = Regex.Match(html, "<a[^>]*href=\"([^\"]*)\"[^>]*>\\s*<span[^>]*>\\s*visibility\\s*</span>\\s*Ver los inactivos");
        Assert.True(enlace.Success, "falta «Ver los inactivos»");
        return enlace.Groups[1].Value;
    }

    [Fact]
    public async Task Clientes_PorDefectoSoloActivos_YElEstadoSeEligeYSeConserva()
    {
        await ClientesAsync(("Estadocliqa Visible", true), ("Estadocliqa Oculto", false));

        // El estado se elige en «Más filtros» («Mostrar»), cada opción con su cantidad para la misma búsqueda.
        var porDefecto = await GetAsync("/Cliente?SearchTerm=Estadocliqa");
        Assert.Contains("Estadocliqa Visible", porDefecto);
        Assert.DoesNotContain("Estadocliqa Oculto", porDefecto);
        Assert.Matches(@"<strong>1</strong> cliente activo\b", porDefecto);
        Assert.Matches(@"<option value=""activos"" selected=""selected""[^>]*>Activos \(1\)</option>", porDefecto);
        Assert.Matches(@"<option value=""inactivos""[^>]*>Inactivos \(1\)</option>", porDefecto);
        Assert.Matches(@"<option value=""todos""[^>]*>Activos e inactivos \(2\)</option>", porDefecto);
        Assert.DoesNotContain("Quitar filtro de estado", porDefecto); // solo activos es lo normal: no se muestra como filtro

        var inactivos = await GetAsync("/Cliente?SearchTerm=Estadocliqa&Estado=inactivos");
        Assert.Contains("Estadocliqa Oculto", inactivos);
        Assert.DoesNotContain("Estadocliqa Visible", inactivos);
        Assert.Matches(@"<strong>1</strong> cliente inactivo\b", inactivos);
        // La búsqueda en vivo conserva el estado elegido (viaja en el formulario) y se puede quitar desde el conteo.
        Assert.Matches(@"<option value=""inactivos"" selected=""selected""", inactivos);
        Assert.Contains("Quitar filtro de estado inactivos", inactivos);

        var todos = await GetAsync("/Cliente?SearchTerm=Estadocliqa&Estado=todos");
        Assert.Contains("Estadocliqa Visible", todos);
        Assert.Contains("Estadocliqa Oculto", todos);
        Assert.Matches(@"<option value=""todos"" selected=""selected""", todos);
        Assert.Matches(@"<strong>2</strong> clientes\s*</span>", todos);
        // Ordenar conserva «Todos»: sin el parámetro, el enlace volvería a solo activos.
        Assert.Matches("href=\"/Cliente\\?[^\"]*Estado=todos[^\"]*OrderBy=", todos);
    }

    // La búsqueda en vivo (erp-listado.js) pide solo la región de resultados, con la misma búsqueda.
    [Fact]
    public async Task Clientes_BusquedaEnVivo_DevuelveSoloLaRegionDeResultados()
    {
        await ClientesAsync(("Parcialcliqa Uno", true));

        var html = await GetAsync("/Cliente?SearchTerm=Parcialcliqa&parcial=true");

        Assert.StartsWith("<div id=\"clientes-resultados\"", html.TrimStart());
        Assert.Contains("Parcialcliqa Uno", html);
        Assert.DoesNotContain("<html", html);
        Assert.DoesNotContain("cliente-filter-form", html);
    }

    [Fact]
    public async Task Clientes_SoloInactivosCoinciden_ElVacioLoDiceYOfreceVerlos()
    {
        await ClientesAsync(("Ocultocliqa Uno", false), ("Ocultocliqa Dos", false));

        var html = await GetAsync("/Cliente?SearchTerm=Ocultocliqa");

        Assert.Contains("No hay clientes activos con esta búsqueda", html);
        Assert.Contains("Hay 2 clientes inactivos que coinciden.", html);
        var enlace = EnlaceVerInactivos(html);
        Assert.StartsWith("/Cliente?", enlace);
        Assert.Contains("SearchTerm=Ocultocliqa", enlace);
        Assert.Contains("Estado=inactivos", enlace);
        Assert.DoesNotContain("No encontramos clientes con esta búsqueda", html);
        Assert.DoesNotContain("No hay clientes registrados", html);
    }

    [Fact]
    public async Task Proveedores_PorDefectoSoloActivos_YElEstadoSeEligeYSeConserva()
    {
        await ProveedoresAsync(("Estadoprovqa Visible", true), ("Estadoprovqa Oculto", false));

        var porDefecto = await GetAsync("/Proveedor?searchTerm=Estadoprovqa");
        Assert.Contains("Estadoprovqa Visible", porDefecto);
        Assert.DoesNotContain("Estadoprovqa Oculto", porDefecto);
        // Como Clientes: el conteo siempre a la vista y el estado elegido en «Mostrar» (Más filtros).
        Assert.Matches(@"<strong>1</strong> proveedor activo\b", porDefecto);
        Assert.Matches(@"<option value=""activos"" selected=""selected""[^>]*>Activos \(1\)</option>", porDefecto);

        var inactivos = await GetAsync("/Proveedor?searchTerm=Estadoprovqa&estado=inactivos");
        Assert.Contains("Estadoprovqa Oculto", inactivos);
        Assert.DoesNotContain("Estadoprovqa Visible", inactivos);
        Assert.Matches(@"<strong>1</strong> proveedor inactivo\b", inactivos);
        Assert.Matches(@"<option value=""inactivos"" selected=""selected""", inactivos);

        var todos = await GetAsync("/Proveedor?searchTerm=Estadoprovqa&estado=todos");
        Assert.Contains("Estadoprovqa Visible", todos);
        Assert.Contains("Estadoprovqa Oculto", todos);
        Assert.Contains("· 1 activo", todos);
        Assert.Matches(@"<option value=""todos"" selected=""selected""", todos);
    }

    [Fact]
    public async Task Proveedores_SoloInactivosCoinciden_ElVacioLoDiceYConservaElAlta()
    {
        await ProveedoresAsync(("Ocultoprovqa Uno", false));

        var html = await GetAsync("/Proveedor?searchTerm=Ocultoprovqa");

        Assert.Contains("No hay proveedores activos con esta búsqueda", html);
        Assert.Contains("Hay 1 proveedor inactivo que coincide.", html);
        var enlace = EnlaceVerInactivos(html);
        Assert.StartsWith("/Proveedor?", enlace);
        Assert.Contains("searchTerm=Ocultoprovqa", enlace);
        Assert.Contains("estado=inactivos", enlace);
        Assert.Contains("data-proveedor-modal-action=\"open\" data-proveedor-modal=\"create\"", html);
        Assert.DoesNotContain("Ningún proveedor coincide", html);
        Assert.DoesNotContain("Todavía no cargaste proveedores", html);
    }

    [Fact]
    public async Task Catalogo_PorDefectoSoloActivos_YSiSoloCoincidenInactivosLoDice()
    {
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.RevalidacionCalidadSuspendida = true;
            var n = Interlocked.Increment(ref _seq);
            var categoria = new Categoria { Codigo = $"CQA{n}", Nombre = $"Categoria QA {n}" };
            var marca = new Marca { Codigo = $"MQA{n}", Nombre = $"Marca QA {n}" };
            db.AddRange(categoria, marca);
            await db.SaveChangesAsync();
            db.Productos.AddRange(
                new Producto { Codigo = $"EQA{n}A", Nombre = "Estadoprodqa Visible", CategoriaId = categoria.Id, MarcaId = marca.Id, PrecioVenta = 10m, Activo = true },
                new Producto { Codigo = $"EQA{n}B", Nombre = "Estadoprodqa Oculto", CategoriaId = categoria.Id, MarcaId = marca.Id, PrecioVenta = 10m, Activo = false },
                new Producto { Codigo = $"EQA{n}C", Nombre = "Ocultoprodqa Uno", CategoriaId = categoria.Id, MarcaId = marca.Id, PrecioVenta = 10m, Activo = false });
            await db.SaveChangesAsync();
        }

        var porDefecto = await GetAsync("/Catalogo?searchTerm=Estadoprodqa");
        Assert.Contains("Estadoprodqa Visible", porDefecto);
        Assert.DoesNotContain("Estadoprodqa Oculto", porDefecto);
        Assert.Matches(@"de <strong>1</strong> producto activo", porDefecto);
        Assert.Contains("<option value=\"activos\" selected", porDefecto);

        var inactivos = await GetAsync("/Catalogo?searchTerm=Estadoprodqa&estado=inactivos");
        Assert.Contains("Estadoprodqa Oculto", inactivos);
        Assert.DoesNotContain("Estadoprodqa Visible", inactivos);

        var todos = await GetAsync("/Catalogo?searchTerm=Estadoprodqa&estado=todos");
        Assert.Contains("Estadoprodqa Visible", todos);
        Assert.Contains("Estadoprodqa Oculto", todos);

        var oculto = await GetAsync("/Catalogo?searchTerm=Ocultoprodqa");
        Assert.Contains("No hay productos activos que coincidan", oculto);
        Assert.Contains("Hay 1 producto inactivo que coincide.", oculto);
        Assert.Matches("href=\"/Catalogo\\?[^\"]*estado=inactivos[^\"]*\">Ver los inactivos</a>", oculto);
        Assert.DoesNotContain("Todavía no hay productos", oculto);
    }

    // Rediseño de Inventario (2026-12-27): filtros rápidos con su cantidad (Activos · Stock bajo · Agotados · Inactivos), calculada
    // sobre la misma búsqueda. «Agotados» es stock en cero o menos; «Stock bajo» incluye a los agotados, como siempre.
    [Fact]
    public async Task Catalogo_FiltrosRapidos_CuentanSobreLaBusqueda_YAgotadosTraeSoloLosDeStockCero()
    {
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.RevalidacionCalidadSuspendida = true;
            var n = Interlocked.Increment(ref _seq);
            var categoria = new Categoria { Codigo = $"CRQ{n}", Nombre = $"Categoria RQ {n}" };
            var marca = new Marca { Codigo = $"MRQ{n}", Nombre = $"Marca RQ {n}" };
            db.AddRange(categoria, marca);
            await db.SaveChangesAsync();
            Producto Nuevo(string sufijo, decimal stock, decimal minimo, bool activo = true) => new()
            {
                Codigo = $"RQ{n}{sufijo}", Nombre = $"Rapidoprodqa {sufijo}", CategoriaId = categoria.Id, MarcaId = marca.Id,
                PrecioVenta = 10m, StockActual = stock, StockMinimo = minimo, Activo = activo,
            };
            db.Productos.AddRange(Nuevo("Agotado", 0m, 2m), Nuevo("Bajo", 1m, 3m), Nuevo("Normal", 10m, 2m), Nuevo("Inactivo", 0m, 2m, activo: false));
            await db.SaveChangesAsync();
        }

        static string Cantidad(string texto, int cantidad) => $"{texto} <span class=\"erp-filtros-rapidos__cantidad\">{cantidad}</span>";
        static string Marcado(string html) =>
            Regex.Match(html, "aria-current=\"true\">\\s*([^<]+?) <span class=\"erp-filtros-rapidos__cantidad\">").Groups[1].Value;

        var porDefecto = await GetAsync("/Catalogo?searchTerm=Rapidoprodqa");
        Assert.Contains(Cantidad("Activos", 3), porDefecto);
        Assert.Contains(Cantidad("Stock bajo", 2), porDefecto);
        Assert.Contains(Cantidad("Agotados", 1), porDefecto);
        Assert.Contains(Cantidad("Inactivos", 1), porDefecto);
        Assert.Equal("Activos", Marcado(porDefecto));

        var agotados = await GetAsync("/Catalogo?searchTerm=Rapidoprodqa&agotados=true");
        Assert.Contains("Rapidoprodqa Agotado", agotados);
        Assert.DoesNotContain("Rapidoprodqa Bajo", agotados);
        Assert.DoesNotContain("Rapidoprodqa Normal", agotados);
        Assert.DoesNotContain("Rapidoprodqa Inactivo", agotados);
        Assert.Equal("Agotados", Marcado(agotados));
        // La cantidad de cada filtro no depende del filtro rápido elegido.
        Assert.Contains(Cantidad("Activos", 3), agotados);
        // El formulario conserva el filtro para la próxima búsqueda (y para «Exportar»).
        Assert.Matches("<input type=\"hidden\" name=\"agotados\" value=\"true\" />", agotados);

        var bajo = await GetAsync("/Catalogo?searchTerm=Rapidoprodqa&stockBajo=true");
        Assert.Contains("Rapidoprodqa Agotado", bajo);
        Assert.Contains("Rapidoprodqa Bajo", bajo);
        Assert.DoesNotContain("Rapidoprodqa Normal", bajo);
        Assert.Equal("Stock bajo", Marcado(bajo));
    }

    [Fact]
    public async Task OrdenDeCompra_DeUnProveedorQueQuedoInactivo_ElFormularioConservaSuProveedor()
    {
        var proveedor = (await ProveedoresAsync(("Ordenprovqa Inactivo", false))).Single();
        int ordenId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var orden = new OrdenCompra
            {
                Numero = $"OC-QA-{Interlocked.Increment(ref _seq):D4}", ProveedorId = proveedor.Id,
                Estado = EstadoOrdenCompra.Borrador, FechaEmision = DateTime.UtcNow,
            };
            db.OrdenesCompra.Add(orden);
            await db.SaveChangesAsync();
            ordenId = orden.Id;
        }

        var html = await GetAsync($"/OrdenCompra/Edit/{ordenId}");

        // Tanda 4: el proveedor se elige con el buscador (Shared/_BuscadorProveedor). El oculto conserva el id, el texto el nombre y
        // la ayuda del campo dice que está inactivo (antes, la opción del desplegable decía «(inactivo)»).
        Assert.Matches($"<input type=\"hidden\" id=\"ProveedorId\" name=\"ProveedorId\" value=\"{proveedor.Id}\"", html);
        Assert.Matches("id=\"ProveedorId-buscar\"[^>]*value=\"Ordenprovqa Inactivo\"", html);
        Assert.Contains("Este proveedor está inactivo: la orden lo conserva", html);
    }
}
