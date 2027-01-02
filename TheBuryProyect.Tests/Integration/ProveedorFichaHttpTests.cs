using System.Net;
using System.Reflection;
using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// S-01 (tanda 6 de Proveedores, PRV-13..PRV-19): la ficha del proveedor como lugar de trabajo. El encabezado común lleva el contacto y
/// tres cifras antes de las pestañas («Le debés», «Vencido», «Órdenes abiertas»), cada una solo con el permiso de su módulo; una sola
/// acción principal por pestaña (P-25); en Resumen, «Pendiente con este proveedor» antes de «Qué le compramos»; y el aviso de Calidad de
/// datos abre la edición en la sección del dato que falta (P-09), sin cambiar el de Clientes.
/// </summary>
[Collection("HttpIntegration.3")]
public class ProveedorFichaHttpTests(CustomWebApplicationFactory factory) : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    private static long _cuit = 30_710_000_000;

    private const string RecibirLaOrden = "Recibir<span class=\"sr-only\"> la orden";

    private static readonly string[] Todo =
    [
        "proveedores.view", "proveedores.update", "ordenescompra.view", "ordenescompra.create", "ordenescompra.receive",
        "cuentasporpagar.view", "cuentasporpagar.pay", "cuentasporpagar.createinvoice"
    ];

    public Task InitializeAsync() => factory.SembrarPermisosAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    private sealed record Datos(int Proveedor, int FacturaVencida, int Orden);

    /// <summary>
    /// Un proveedor con contacto, una factura vencida y una orden confirmada (se puede recibir). Opcionalmente, inactivo o sin
    /// dirección.
    /// </summary>
    private async Task<Datos> ProveedorConMovimientosAsync(bool activo = true)
    {
        using var scope = factory.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var proveedor = new Proveedor
        {
            Cuit = Interlocked.Increment(ref _cuit).ToString(), RazonSocial = $"Proveedor ficha {_cuit}", Activo = activo,
            Telefono = "011 4555-0101", Email = "compras@proveedor.invalid", Contacto = "Marta Gómez", Direccion = "Av. Siempreviva 742"
        };
        ctx.Proveedores.Add(proveedor);
        await ctx.SaveChangesAsync();
        var factura = new ComprobanteProveedor
        {
            ProveedorId = proveedor.Id, Tipo = TipoComprobanteProveedor.Factura, NumeroComprobante = $"FC-FICHA-{proveedor.Id}",
            FechaEmision = DateTime.Today.AddDays(-60), FechaVencimiento = DateTime.Today.AddDays(-30),
            ImporteNeto = 8_765.43m, ImporteIva = 0m, ImporteTotal = 8_765.43m, SaldoPendiente = 8_765.43m,
            Estado = EstadoComprobanteProveedor.Pendiente
        };
        var orden = new OrdenCompra
        {
            Numero = $"OC-FICHA-{proveedor.Id}", ProveedorId = proveedor.Id, Estado = EstadoOrdenCompra.Confirmada,
            FechaEmision = DateTime.Today.AddDays(-5), FechaEntregaEstimada = DateTime.Today.AddDays(10), Total = 1_000m
        };
        ctx.AddRange(factura, orden);
        await ctx.SaveChangesAsync();
        return new Datos(proveedor.Id, factura.Id, orden.Id);
    }

    private static async Task<string> LeerAsync(HttpClient client, string ruta)
    {
        var respuesta = await client.GetAsync(ruta);
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        return WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());
    }

    private static string Encabezado(string html)
    {
        var encabezado = Regex.Match(html, "<section class=\"proveedor-contexto.*?</section>", RegexOptions.Singleline);
        Assert.True(encabezado.Success, "falta el encabezado común del proveedor");
        return encabezado.Value;
    }

    /// <summary>Lo que hay en la barra de acciones antes de «Más»: la acción principal.</summary>
    private static string Principal(string encabezado)
    {
        var barra = encabezado[encabezado.IndexOf("data-proveedor-acciones", StringComparison.Ordinal)..];
        var mas = barra.IndexOf("popovertarget=\"proveedor-contexto-mas\"", StringComparison.Ordinal);
        return mas < 0 ? barra[..barra.IndexOf("</div>", StringComparison.Ordinal)] : barra[..mas];
    }

    private static string Menu(string encabezado)
    {
        var menu = Regex.Match(encabezado, "<div id=\"proveedor-contexto-mas\".*?</div>", RegexOptions.Singleline);
        Assert.True(menu.Success, "falta el menú «Más»");
        return menu.Value;
    }

    private static string? Enlace(string html, string texto) =>
        Regex.Match(html, $"<a\\s[^>]*href=\"([^\"]*)\"[^>]*>\\s*{Regex.Escape(texto)}") is { Success: true } m ? m.Groups[1].Value : null;

    private static void EnOrden(string html, params string[] partes)
    {
        var desde = 0;
        foreach (var parte in partes)
        {
            var i = html.IndexOf(parte, desde, StringComparison.Ordinal);
            Assert.True(i >= 0, $"falta «{parte}» (o está antes de lo anterior)");
            desde = i + parte.Length;
        }
    }

    [Fact]
    public async Task ConTodosLosPermisos_LasTresCifrasVanAntesDeLasPestanas_YLoPendienteAntesDeQueLeCompramos()
    {
        var d = await ProveedorConMovimientosAsync();
        using var client = await factory.ClienteConPermisosAsync(Todo);
        var html = await LeerAsync(client, $"/Proveedor/Details/{d.Proveedor}");
        var encabezado = Encabezado(html);

        EnOrden(encabezado, "data-proveedor-datos", "data-prov-indicador=\"saldo\"", "data-prov-indicador=\"vencido\"",
            "data-prov-indicador=\"abiertas\"", "data-modulo-tabs");
        EnOrden(html, "data-proveedor-contexto", "Pendiente con este proveedor", "Qué le compramos", "Dirección y notas");

        // El renglón de contacto, con el teléfono y el correo para tocar.
        Assert.Contains("href=\"tel:01145550101\"", encabezado);
        Assert.Contains("href=\"mailto:compras@proveedor.invalid\"", encabezado);
        Assert.Contains("Contacto: Marta Gómez", encabezado);

        // Vencido: en una factura, con «Pagar lo vencido» que la trae elegida, y la antigüedad de la deuda a su lado (PRV-16).
        Assert.Contains("En 1 factura.", encabezado);
        var pagarVencido = Enlace(encabezado, "Pagar lo vencido");
        Assert.NotNull(pagarVencido);
        Assert.StartsWith($"/CuentaPorPagar/Pagar?proveedorId={d.Proveedor}&comprobanteId={d.FacturaVencida}&returnUrl=", pagarVencido);
        Assert.StartsWith($"/CuentaPorPagar/Antiguedad?proveedorId={d.Proveedor}&returnUrl=", Enlace(encabezado, "Ver por antigüedad"));

        // Órdenes abiertas: una sola que se puede recibir, así que «Recibir» abre su recepción.
        Assert.Contains("1 esperando mercadería.", encabezado);
        Assert.Contains($"OC-FICHA-{d.Proveedor} · llega el", encabezado);
        var recibir = Enlace(encabezado, RecibirLaOrden);
        Assert.NotNull(recibir);
        Assert.Matches($"^/OrdenCompra/Details/{d.Orden}\\?returnUrl=[^#]+#recibir$", recibir);

        // Pendiente: la factura con «Pagar» y la orden con «Recibir»; abajo, la cuenta corriente.
        Assert.Contains("data-pendiente=\"factura\"", html);
        Assert.Contains("data-pendiente=\"orden\"", html);
        Assert.Contains("proveedor-pendiente__item--vencida", html);
        Assert.Contains($"venció el {DateTime.Today.AddDays(-30).ToString("dd'/'MM'/'yyyy")}", html);
        Assert.Contains("Ver todo en Cuenta corriente ›", html);

        // «+ Agregar productos» abre el panel de edición en su sección; las categorías y las marcas, en un renglón.
        Assert.Matches($"data-proveedor-modal=\"edit\"\\s+data-proveedor-id=\"{d.Proveedor}\" data-proveedor-modal-seccion=\"productos\"", html);
        Assert.Contains("Agregar productos", html);
        Assert.Contains("Sin categorías asignadas", html);
        Assert.Matches("<details class=\"erp-seccion proveedor-ficha__direccion\" data-proveedor-direccion>", html);
        Assert.Contains("Av. Siempreviva 742", html);
    }

    [Fact]
    public async Task SoloConVerProveedores_NoHayCifrasNiPendiente_NiAgregarProductos()
    {
        var d = await ProveedorConMovimientosAsync();
        using var client = await factory.ClienteConPermisosAsync("proveedores.view");
        var html = await LeerAsync(client, $"/Proveedor/Details/{d.Proveedor}");

        Assert.DoesNotContain("data-proveedor-cifras", html);
        Assert.DoesNotContain("data-prov-indicador=\"vencido\"", html);
        Assert.DoesNotContain("data-prov-indicador=\"abiertas\"", html);
        // Por el atributo y no por el título: el diálogo de ayuda de la página describe la sección con ese nombre.
        Assert.DoesNotContain("data-proveedor-pendiente", html);
        Assert.DoesNotContain("8.765,43", html);
        Assert.DoesNotContain($"OC-FICHA-{d.Proveedor}", html);
        Assert.DoesNotContain("data-proveedor-modal-seccion", html);
        // El contacto no depende de otro módulo.
        Assert.Contains("data-proveedor-datos", html);
    }

    [Fact]
    public async Task ConOrdenesSinCuentaCorriente_SoloLaCifraDeOrdenes_YSinRecibirSinElPermiso()
    {
        var d = await ProveedorConMovimientosAsync();
        using var client = await factory.ClienteConPermisosAsync("proveedores.view", "ordenescompra.view");
        var html = await LeerAsync(client, $"/Proveedor/Details/{d.Proveedor}");
        var encabezado = Encabezado(html);

        Assert.Contains("data-prov-indicador=\"abiertas\"", encabezado);
        Assert.DoesNotContain("data-prov-indicador=\"saldo\"", encabezado);
        Assert.DoesNotContain("data-prov-indicador=\"vencido\"", encabezado);
        Assert.DoesNotContain("8.765,43", html);
        Assert.Null(Enlace(html, RecibirLaOrden));
        // En lo pendiente, la orden se puede ver; la factura no aparece.
        Assert.Contains("data-pendiente=\"orden\"", html);
        Assert.DoesNotContain("data-pendiente=\"factura\"", html);
        Assert.Matches($"^/OrdenCompra/Details/{d.Orden}\\?returnUrl=", Enlace(html, "Ver<span class=\"sr-only\"> la orden") ?? "");
        // «Total en órdenes» sigue a la vista con solo ordenescompra.view.
        Assert.Contains("class=\"proveedor-ficha__principal\" data-prov-indicador=\"total-ordenes\"", html);
    }

    [Fact]
    public async Task UnaSolaAccionPrincipalPorPestana_YElMenuMasEnSuOrden()
    {
        var d = await ProveedorConMovimientosAsync();
        using var client = await factory.ClienteConPermisosAsync(Todo);

        // Resumen: «Nueva orden»; en «Más», del pago a los datos.
        var resumen = Encabezado(await LeerAsync(client, $"/Proveedor/Details/{d.Proveedor}"));
        Assert.Contains("Nueva orden", Principal(resumen));
        Assert.DoesNotContain("Registrar pago", Principal(resumen));
        var menu = Menu(resumen);
        EnOrden(menu, "Registrar pago", "Cargar factura o nota", "Adelantar dinero", "<hr", "Editar datos", "Desactivar");
        Assert.DoesNotContain("Nueva orden", menu);
        Assert.DoesNotContain("antigüedad", menu, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Nuevo comprobante", menu);
        Assert.DoesNotContain("Imprimir", menu);

        // Órdenes de compra: también «Nueva orden».
        var ordenes = Encabezado(await LeerAsync(client, $"/OrdenCompra?ProveedorId={d.Proveedor}&FichaProveedor=true"));
        Assert.Contains("Nueva orden", Principal(ordenes));
        Assert.Contains("data-prov-indicador=\"saldo\"", ordenes);

        // Cuenta corriente: «Registrar pago», con «Nueva orden» primera en «Más»; «Le debés» no se repite (está en sus saldos).
        var cuenta = Encabezado(await LeerAsync(client, $"/CuentaPorPagar/EstadoCuenta?proveedorId={d.Proveedor}"));
        Assert.Contains("Registrar pago", Principal(cuenta));
        Assert.DoesNotContain("Nueva orden", Principal(cuenta));
        EnOrden(Menu(cuenta), "Nueva orden", "Cargar factura o nota", "Adelantar dinero");
        Assert.DoesNotContain("Registrar pago", Menu(cuenta));
        Assert.DoesNotContain("data-prov-indicador=\"saldo\"", cuenta);
        Assert.Contains("data-prov-indicador=\"vencido\"", cuenta);
        Assert.Contains("data-prov-indicador=\"abiertas\"", cuenta);
    }

    [Fact]
    public async Task ProveedorInactivo_ReactivarEsLaPrincipal_YLaFranjaDiceQueLoPendienteSigue()
    {
        var d = await ProveedorConMovimientosAsync(activo: false);
        using var client = await factory.ClienteConPermisosAsync(Todo);

        foreach (var ruta in new[]
                 {
                     $"/Proveedor/Details/{d.Proveedor}", $"/OrdenCompra?ProveedorId={d.Proveedor}&FichaProveedor=true",
                     $"/CuentaPorPagar/EstadoCuenta?proveedorId={d.Proveedor}"
                 })
        {
            var encabezado = Encabezado(await LeerAsync(client, ruta));
            Assert.Contains("Reactivar", Principal(encabezado));
            Assert.Contains("no se le pueden hacer órdenes de compra nuevas. Lo pendiente se sigue recibiendo y pagando.", encabezado);
            Assert.DoesNotContain("Nueva orden", encabezado);
        }
    }

    [Fact]
    public async Task Pendiente_HastaCincoRenglones_PrimeroUnoDeCadaTipo_ConSuAccion()
    {
        int proveedorId, notaId, adelantoId;
        using (var scope = factory.Services.CreateScope())
        {
            var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var cxp = scope.ServiceProvider.GetRequiredService<ICuentaPorPagarService>();
            var proveedor = new Proveedor { Cuit = Interlocked.Increment(ref _cuit).ToString(), RazonSocial = $"Proveedor pendiente {_cuit}", Activo = true };
            var origen = new OrigenFondos { Codigo = "PEN-" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant(), Nombre = "Origen pendiente", Tipo = TipoOrigenFondos.Efectivo };
            ctx.AddRange(proveedor, origen);
            await ctx.SaveChangesAsync();
            proveedorId = proveedor.Id;

            async Task<int> ComprobanteAsync(TipoComprobanteProveedor tipo, string numero, decimal total)
            {
                var r = await cxp.RegistrarComprobanteAsync(new ComprobanteProveedorRequest
                {
                    ProveedorId = proveedorId, Tipo = tipo, NumeroComprobante = numero, FechaEmision = DateTime.Today.AddDays(-3),
                    FechaVencimiento = DateTime.Today.AddDays(30), ImporteNeto = total, ImporteIva = 0m, ImporteTotal = total
                }, "tester");
                Assert.True(r.Ok, r.Error);
                return r.Id!.Value;
            }

            for (var i = 1; i <= 6; i++)
                await ComprobanteAsync(TipoComprobanteProveedor.Factura, $"A-0002-{proveedorId:D4}{i:D4}", 1_000m + i);
            notaId = await ComprobanteAsync(TipoComprobanteProveedor.NotaCredito, $"NC-0002-{proveedorId:D8}", 150m);
            var anticipo = await cxp.RegistrarAnticipoAsync(new AnticipoProveedorRequest
            {
                ProveedorId = proveedorId, Fecha = DateTime.Today.AddDays(-2), Monto = 75m, OrigenFondosId = origen.Id,
                Medio = MedioPagoProveedor.Transferencia, Referencia = "TRF-PEN-ANT"
            }, "tester");
            Assert.True(anticipo.Ok, anticipo.Error);
            adelantoId = anticipo.Id!.Value;
            ctx.OrdenesCompra.Add(new OrdenCompra
            {
                Numero = $"OC-PEN-{proveedorId}", ProveedorId = proveedorId, Estado = EstadoOrdenCompra.Confirmada,
                FechaEmision = DateTime.Today.AddDays(-1), Total = 500m
            });
            await ctx.SaveChangesAsync();
        }

        using var client = await factory.ClienteConPermisosAsync(Todo);
        var html = await LeerAsync(client, $"/Proveedor/Details/{proveedorId}");

        var tipos = Regex.Matches(html, "data-pendiente=\"([a-z]+)\"").Select(m => m.Groups[1].Value).ToList();
        Assert.Equal(["factura", "factura", "orden", "notacredito", "adelanto"], tipos);
        Assert.StartsWith($"/CuentaPorPagar/ImputarNotaCredito/{notaId}?returnUrl=", Enlace(html, "Usar<span class=\"sr-only\"> en sus facturas la nota") ?? "");
        Assert.StartsWith($"/CuentaPorPagar/AplicarAnticipo/{adelantoId}?returnUrl=", Enlace(html, "Usar<span class=\"sr-only\"> en sus facturas el adelanto") ?? "");
        Assert.Equal(2, Regex.Matches(html, "href=\"/CuentaPorPagar/Pagar\\?proveedorId=\\d+&comprobanteId=\\d+&returnUrl=[^\"]*\"[^>]*>\\s*Pagar<").Count);
        Assert.Contains("Ver todo en Cuenta corriente ›", html);
        Assert.Contains("data-ayuda-ancla=\"proveedores-ver-cuenta\"", html);
    }

    [Fact]
    public async Task SinNadaPendiente_LoDice()
    {
        using (var scope = factory.Services.CreateScope())
        {
            var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var proveedor = new Proveedor { Cuit = Interlocked.Increment(ref _cuit).ToString(), RazonSocial = $"Proveedor al día {_cuit}", Activo = true };
            ctx.Proveedores.Add(proveedor);
            await ctx.SaveChangesAsync();
            using var client = await factory.ClienteConPermisosAsync("proveedores.view", "ordenescompra.view", "cuentasporpagar.view");
            var html = await LeerAsync(client, $"/Proveedor/Details/{proveedor.Id}");

            Assert.Contains("No hay nada pendiente con este proveedor.", html);
            Assert.DoesNotContain("data-pendiente=", html);
            Assert.Contains("No hay facturas vencidas.", html);
            Assert.Contains("No hay órdenes esperando mercadería.", html);
        }
    }

    [Fact]
    public async Task CalidadDeDatos_ConPermisoDeEditar_LoQueFaltaAbreLaEdicionEnSuSeccion()
    {
        int id;
        using (var scope = factory.Services.CreateScope())
        {
            var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var proveedor = new Proveedor
            {
                Cuit = Interlocked.Increment(ref _cuit).ToString(), RazonSocial = $"Proveedor sin dirección {_cuit}", Activo = true,
                Email = "esto-no-es-un-correo"
            };
            ctx.Proveedores.Add(proveedor);
            await ctx.SaveChangesAsync();
            id = proveedor.Id;
        }

        using (var client = await factory.ClienteConPermisosAsync("proveedores.view", "proveedores.update"))
        {
            var html = await LeerAsync(client, $"/Proveedor/Details/{id}");
            var aviso = Regex.Match(html, "<div class=\"alert-erp alert-erp-warning[^\"]*\" data-calidad-aviso-registro=\"Proveedor\">.*?</ul>",
                RegexOptions.Singleline);
            Assert.True(aviso.Success, "falta el aviso de Calidad de datos");
            Assert.Matches($"data-proveedor-modal=\"edit\"\\s+data-proveedor-id=\"{id}\" data-proveedor-modal-seccion=\"direccion\">Cargar la dirección</button>",
                aviso.Value);
            Assert.Matches($"data-proveedor-id=\"{id}\" data-proveedor-modal-seccion=\"contacto\">Cargar el contacto</button>", aviso.Value);
            // La acción sugerida que dice lo mismo que el botón no se repite.
            Assert.DoesNotContain("Cargar la dirección.", aviso.Value);
            // El CUIT no se carga en esas secciones: sin botón.
            Assert.Equal(2, Regex.Matches(aviso.Value, "data-proveedor-modal-seccion=").Count);
        }

        using (var client = await factory.ClienteConPermisosAsync("proveedores.view"))
        {
            var html = await LeerAsync(client, $"/Proveedor/Details/{id}");
            Assert.Contains("data-calidad-aviso-registro=\"Proveedor\"", html);
            Assert.Contains("Cargar la dirección.", html);
            Assert.DoesNotContain("data-proveedor-modal-seccion", html);
        }
    }

    [Fact]
    public async Task CalidadDeDatos_EnLaEdicionDelCliente_NoCambia()
    {
        int id;
        using (var scope = factory.Services.CreateScope())
        {
            var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var sufijo = Guid.NewGuid().ToString("N")[..8];
            var cliente = new Cliente { Nombre = "Cliente", Apellido = $"Ficha-{sufijo}", NumeroDocumento = $"9{Random.Shared.Next(1_000_000, 9_999_999)}" };
            ctx.Clientes.Add(cliente);
            await ctx.SaveChangesAsync();
            id = cliente.Id;
        }

        using var client = await factory.ClienteConPermisosAsync("clientes.view", "clientes.update", "proveedores.update");
        var html = await LeerAsync(client, $"/Cliente/Edit/{id}");

        Assert.Contains("data-calidad-aviso-registro=\"Cliente\"", html);
        Assert.DoesNotContain("data-proveedor-modal", html);
    }
}

/// <summary>
/// S-01: sin el permiso de su módulo, las cifras del proveedor ni consultan el dato (<see cref="ProveedorCifrasViewModel.CargarAsync"/>).
/// Los servicios son dobles que fallan ante cualquier llamada que no se les haya preparado, y registran las que reciben.
/// </summary>
public class ProveedorCifrasConsultaPorPermisoTests
{
    private const int Id = 7;
    private static readonly DateTime Hoy = new(2027, 1, 1);

    private static ClaimsPrincipal Usuario(params string[] permisos) =>
        new(new ClaimsIdentity(permisos.Select(p => new Claim("Permission", p)), "Prueba"));

    private static (ICuentaPorPagarService Servicio, ServicioVigilado Vigia) Cuentas(DeudaConProveedor? deuda = null)
    {
        var (servicio, vigia) = ServicioVigilado.Crear<ICuentaPorPagarService>();
        if (deuda is not null)
        {
            vigia.Responde(nameof(ICuentaPorPagarService.ObtenerDeudaAsync), Task.FromResult(deuda));
            vigia.Responde(nameof(ICuentaPorPagarService.ObtenerPendientesAsync), Task.FromResult(new List<ComprobanteProveedorItem>()));
            vigia.Responde(nameof(ICuentaPorPagarService.ObtenerNotasCreditoConSaldoAsync), Task.FromResult(new List<ComprobanteProveedorItem>()));
            vigia.Responde(nameof(ICuentaPorPagarService.ObtenerAnticiposConSaldoAsync), Task.FromResult(new List<AnticipoProveedorItem>()));
        }
        return (servicio, vigia);
    }

    private static (IProveedorService Servicio, ServicioVigilado Vigia) Proveedores(int abiertas = 0)
    {
        var (servicio, vigia) = ServicioVigilado.Crear<IProveedorService>();
        IReadOnlyDictionary<int, OrdenesAbiertasProveedor> porProveedor = abiertas == 0
            ? new Dictionary<int, OrdenesAbiertasProveedor>()
            : new Dictionary<int, OrdenesAbiertasProveedor> { [Id] = new(abiertas, abiertas) };
        vigia.Responde(nameof(IProveedorService.ObtenerOrdenesAbiertasAsync), Task.FromResult(porProveedor));
        return (servicio, vigia);
    }

    private static (IOrdenCompraService Servicio, ServicioVigilado Vigia) Ordenes()
    {
        var (servicio, vigia) = ServicioVigilado.Crear<IOrdenCompraService>();
        vigia.Responde(nameof(IOrdenCompraService.GetByProveedorIdAsync), Task.FromResult<IEnumerable<OrdenCompra>>(
        [
            new OrdenCompra { Id = 11, Numero = "OC-11", ProveedorId = Id, Estado = EstadoOrdenCompra.Confirmada, FechaEmision = Hoy }
        ]));
        return (servicio, vigia);
    }

    [Fact]
    public async Task SinPermisos_NoConsultaNada()
    {
        var (cuentas, vCuentas) = ServicioVigilado.Crear<ICuentaPorPagarService>();
        var (proveedores, vProveedores) = ServicioVigilado.Crear<IProveedorService>();
        var (ordenes, vOrdenes) = ServicioVigilado.Crear<IOrdenCompraService>();

        var cifras = await ProveedorCifrasViewModel.CargarAsync(Usuario("proveedores.view"), Id, PestanaProveedor.Resumen, Hoy,
            cuentas, proveedores, ordenes);

        Assert.Empty(vCuentas.Llamadas);
        Assert.Empty(vProveedores.Llamadas);
        Assert.Empty(vOrdenes.Llamadas);
        Assert.Null(cifras.Deuda);
        Assert.Null(cifras.Ordenes);
        Assert.Empty(cifras.Pendiente);
    }

    [Fact]
    public async Task ConCuentaCorrienteSinOrdenes_NoConsultaLasOrdenes()
    {
        var (cuentas, vCuentas) = Cuentas(new DeudaConProveedor { FacturasSinPagar = 100m, FacturasSinPagarCantidad = 1, Vencido = 100m });
        var (proveedores, vProveedores) = ServicioVigilado.Crear<IProveedorService>();
        var (ordenes, vOrdenes) = ServicioVigilado.Crear<IOrdenCompraService>();

        var cifras = await ProveedorCifrasViewModel.CargarAsync(Usuario("cuentasporpagar.view"), Id, PestanaProveedor.Resumen, Hoy,
            cuentas, proveedores, ordenes);

        Assert.Contains(nameof(ICuentaPorPagarService.ObtenerDeudaAsync), vCuentas.Llamadas);
        Assert.Empty(vProveedores.Llamadas);
        Assert.Empty(vOrdenes.Llamadas);
        Assert.NotNull(cifras.Deuda);
        Assert.Null(cifras.Ordenes);
    }

    [Fact]
    public async Task ConOrdenesSinCuentaCorriente_NoConsultaLaCuenta()
    {
        var (cuentas, vCuentas) = ServicioVigilado.Crear<ICuentaPorPagarService>();
        var (proveedores, vProveedores) = Proveedores(abiertas: 1);
        var (ordenes, vOrdenes) = Ordenes();

        var cifras = await ProveedorCifrasViewModel.CargarAsync(Usuario("ordenescompra.view"), Id, PestanaProveedor.Resumen, Hoy,
            cuentas, proveedores, ordenes);

        Assert.Empty(vCuentas.Llamadas);
        Assert.Equal([nameof(IProveedorService.ObtenerOrdenesAbiertasAsync)], vProveedores.Llamadas);
        Assert.Equal([nameof(IOrdenCompraService.GetByProveedorIdAsync)], vOrdenes.Llamadas);
        Assert.Null(cifras.Deuda);
        Assert.Equal(1, cifras.Ordenes!.Abiertas);
        // Sin ordenescompra.receive la orden se ve, no se recibe.
        Assert.Equal(0, cifras.Recibibles);
        Assert.Equal(AccionPendienteProveedor.Ver, Assert.Single(cifras.Pendiente).Accion);
    }

    [Fact]
    public async Task SinOrdenesAbiertas_NoLeeLasOrdenes()
    {
        var (cuentas, _) = ServicioVigilado.Crear<ICuentaPorPagarService>();
        var (proveedores, _) = Proveedores(abiertas: 0);
        var (ordenes, vOrdenes) = ServicioVigilado.Crear<IOrdenCompraService>();

        var cifras = await ProveedorCifrasViewModel.CargarAsync(Usuario("ordenescompra.view"), Id, PestanaProveedor.Ordenes, Hoy,
            cuentas, proveedores, ordenes);

        Assert.Empty(vOrdenes.Llamadas);
        Assert.Equal(0, cifras.Ordenes!.Abiertas);
    }

    [Fact]
    public async Task EnLaCuentaCorriente_SinVencido_SoloLeeLaDeuda()
    {
        // En la cuenta corriente no hay «Pendiente» ni «Usar» en el encabezado (sus saldos están debajo): no hace falta la lista de
        // facturas ni lo a favor.
        var (cuentas, vCuentas) = Cuentas(new DeudaConProveedor
        {
            FacturasSinPagar = 100m, FacturasSinPagarCantidad = 1, NotasCreditoSinUsar = 20m, AnticiposSinUsar = 10m
        });
        var (proveedores, _) = Proveedores();
        var (ordenes, _) = ServicioVigilado.Crear<IOrdenCompraService>();

        var cifras = await ProveedorCifrasViewModel.CargarAsync(Usuario("cuentasporpagar.view", "cuentasporpagar.pay"), Id,
            PestanaProveedor.Cuenta, Hoy, cuentas, proveedores, ordenes);

        Assert.Equal([nameof(ICuentaPorPagarService.ObtenerDeudaAsync)], vCuentas.Llamadas);
        Assert.Null(cifras.UsarAFavor);
        Assert.Empty(cifras.Pendiente);
    }

    [Fact]
    public void Repartir_PrimeroUnoDeCadaTipo_DespuesCompletaEnOrden()
    {
        static List<PendienteProveedorLinea> De(TipoPendienteProveedor tipo, int cantidad) =>
            Enumerable.Range(1, cantidad).Select(i => new PendienteProveedorLinea(tipo, i, $"{tipo} {i}", "", null)).ToList();

        var renglones = ProveedorCifrasViewModel.Repartir(
            [De(TipoPendienteProveedor.Factura, 6), De(TipoPendienteProveedor.Orden, 3), De(TipoPendienteProveedor.NotaCredito, 0),
             De(TipoPendienteProveedor.Adelanto, 1)], ProveedorCifrasViewModel.RenglonesPendiente);

        Assert.Equal(
            ["Factura 1", "Factura 2", "Factura 3", "Orden 1", "Adelanto 1"],
            renglones.Select(r => r.Titulo));
    }
}

/// <summary>Un doble de un servicio: responde solo lo que se le preparó, registra cada llamada y falla ante cualquier otra.</summary>
public class ServicioVigilado : DispatchProxy
{
    private readonly Dictionary<string, object?> _respuestas = new(StringComparer.Ordinal);

    public List<string> Llamadas { get; } = [];

    public static (T Servicio, ServicioVigilado Vigia) Crear<T>() where T : class
    {
        var servicio = DispatchProxy.Create<T, ServicioVigilado>();
        return (servicio, (ServicioVigilado)(object)servicio);
    }

    public void Responde(string metodo, object? respuesta) => _respuestas[metodo] = respuesta;

    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        var nombre = targetMethod?.Name ?? "?";
        Llamadas.Add(nombre);
        return _respuestas.TryGetValue(nombre, out var respuesta)
            ? respuesta
            : throw new InvalidOperationException($"{nombre}: esta prueba no esperaba que se consultara.");
    }
}
