using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// DEF-02: los instantes guardados en UTC se muestran en hora comercial argentina. Instante sembrado: 2026-11-11 01:30 UTC, que en
/// Argentina es todavía el 10/11 a las 22:30. Sin conversión la pantalla muestra «11/11/2026 01:30»; convertido dos veces, «19:30».
/// </summary>
[Collection("HttpIntegration.3")]
public class FechasHoraComercialPantallasHttpTests(CustomWebApplicationFactory factory)
    : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    private static readonly DateTime Instante = new(2026, 11, 11, 1, 30, 0, DateTimeKind.Utc);
    private const string Dia = "10/11/2026";
    private const string DiaHora = "10/11/2026 22:30";

    public Task InitializeAsync() => factory.SeedTestUserAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    // ───────────── Mora ─────────────

    [Fact]
    public async Task Mora_PanelAlertasBandejaFichaYLogs_MuestranLaHoraComercial()
    {
        var clienteId = await SembrarMoraAsync();

        var panel = await HtmlAsync("/Mora/Index");
        Assert.Equal(2, Cuenta(panel, DiaHora));                           // última ejecución del proceso y fila de ejecuciones
        Assert.Contains($">{Dia}</td>", panel);                            // alerta reciente
        SinUtc(panel);

        var logs = await HtmlAsync("/Mora/Logs");
        Assert.Contains($">{DiaHora}</td>", logs);
        SinUtc(logs);

        var alertas = await HtmlAsync("/Mora/Alertas");
        Assert.Equal(2, Cuenta(alertas, $">{Dia}</td>"));                  // fecha de las dos alertas
        Assert.Contains($"text-slate-500\">{Dia}</span>", alertas);        // resolución
        SinUtc(alertas);

        var bandeja = await HtmlAsync("/Mora/ClientesMora");
        Assert.Contains($"Último contacto: {Dia}", bandeja);
        SinUtc(bandeja);

        var ficha = await HtmlAsync($"/Mora/FichaCliente/{clienteId}");
        Assert.Contains($"Último: {Dia}", ficha);
        Assert.Contains($"Otorgado {Dia}", ficha);
        Assert.Contains($">{DiaHora}</span>", ficha);                      // historial de contactos
        Assert.Contains($"registrada {Dia}", ficha);                       // promesa
        Assert.Matches($@"<option value=""\d+"">[^<]*{Dia}</option>", ficha);
        SinUtc(ficha);
    }

    // ───────────── Seguridad y usuarios ─────────────

    [Fact]
    public async Task Seguridad_UltimoAccesoYAuditoria_MuestranLaHoraComercial()
    {
        var (userId, nombre, rolId) = await SembrarUsuarioConRolAsync();
        string[] acciones = ["Desactivar", "Reactivar", "Activar", "Confirmar email"];
        await ConContextoAsync(ctx =>
        {
            ctx.SeguridadEventosAuditoria.AddRange(acciones.Select(a => new SeguridadEventoAuditoria
                { FechaEvento = Instante, UsuarioNombre = nombre, Modulo = "Usuarios", Accion = a, Entidad = $"Usuario \"{nombre}\"" }));
            return ctx.SaveChangesAsync();
        });

        var rol = await HtmlAsync($"/Seguridad/RolDetails/{rolId}");
        Assert.Contains(DiaHora, rol);
        SinUtc(rol);

        var usuarios = await HtmlAsync("/Seguridad?tab=usuarios&mostrarInactivos=true");
        Assert.Contains("Último acceso: 10/11/26 22:30", usuarios);
        Assert.Contains($"title=\"{DiaHora}\"", usuarios);
        SinUtc(usuarios);

        var auditoria = await HtmlAsync($"/Seguridad?tab=auditoria&usuario={nombre}");
        var diaCorto = new DateTime(2026, 11, 10).ToString("dd MMM yyyy", CultureInfo.GetCultureInfo("es-AR"));
        Assert.Equal(4, Cuenta(auditoria, $">{diaCorto}</div>"));
        Assert.Equal(4, Cuenta(auditoria, ">22:30:00</div>"));
        // Las acciones de activación usan los colores ya existentes de sus equivalentes.
        Assert.Matches(@"text-rose-400[^>]*>\s*Desactivar\s*<", auditoria);
        foreach (var accion in acciones[1..])
            Assert.Matches($@"text-emerald-400[^>]*>\s*{accion}\s*<", auditoria);

        var ficha = await HtmlAsync($"/Usuarios/Details/{userId}");
        Assert.Equal(3, Cuenta(ficha, DiaHora));                           // alta, último acceso y desactivación
        SinUtc(ficha);
    }

    [Fact]
    public async Task Auditoria_FiltrarPorDia_UsaElDiaComercial()
    {
        var marca = $"aud{Corto()}";
        await ConContextoAsync(ctx =>
        {
            ctx.SeguridadEventosAuditoria.Add(new SeguridadEventoAuditoria
                { FechaEvento = Instante, UsuarioNombre = marca, Modulo = "Usuarios", Accion = "Editar", Entidad = $"Ent {marca}" });
            return ctx.SaveChangesAsync();
        });

        Assert.Contains($"Ent {marca}", await HtmlAsync($"/Seguridad?tab=auditoria&usuario={marca}&desde=2026-11-10&hasta=2026-11-10"));
        Assert.DoesNotContain($"Ent {marca}", await HtmlAsync($"/Seguridad?tab=auditoria&usuario={marca}&desde=2026-11-11&hasta=2026-11-11"));
    }

    [Fact]
    public async Task Bloqueo_LaHoraElegidaEsComercial_EnElFormularioAlGuardarYEnLaFicha()
    {
        var (userId, nombre, _) = await SembrarUsuarioConRolAsync(activo: true);
        using var client = factory.CreateAuthenticatedClient();

        var antes = RelojComercial.Sistema.AhoraComercial;
        var modal = WebUtility.HtmlDecode(await client.GetStringAsync($"/Usuarios/Bloquear?id={userId}"));
        var input = Regex.Match(modal, "<input[^>]*type=\"datetime-local\"[^>]*>", RegexOptions.Singleline).Value;
        DateTime Limite(string atributo) =>
            DateTime.Parse(Regex.Match(input, atributo + "=\"([^\"]+)\"").Groups[1].Value, CultureInfo.InvariantCulture);
        Assert.InRange(Limite("min"), antes.AddMinutes(-1), antes.AddMinutes(5));
        Assert.InRange(Limite("max"), antes.AddYears(10).AddMinutes(-1), antes.AddYears(10).AddMinutes(5));

        var elegida = RelojComercial.Sistema.HoyComercial.AddDays(5).ToDateTime(new TimeOnly(14, 0));
        var respuesta = await PostAsync(client, "/Usuarios/Bloquear",
            ("UserId", userId), ("UserName", nombre), ("MotivoBloqueo", "prueba"), ("BloqueadoHasta", elegida.ToString("yyyy-MM-ddTHH:mm")));
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);

        var fin = await ConContextoAsync(ctx => ctx.Users.AsNoTracking().Where(u => u.Id == userId).Select(u => u.LockoutEnd).SingleAsync());
        Assert.Equal(elegida.AddHours(3), fin!.Value.UtcDateTime);         // 14:00 de Argentina = 17:00 UTC

        var ficha = await HtmlAsync($"/Usuarios/Details/{userId}");
        Assert.Contains(elegida.ToString("dd/MM/yyyy HH:mm"), ficha);
        Assert.DoesNotContain(elegida.AddHours(3).ToString("dd/MM/yyyy HH:mm"), ficha);
    }

    // SQL Server devuelve el datetimeoffset con el desplazamiento con que se guardó (0 si lo escribió un servidor en UTC).
    [Fact]
    public async Task UsuarioDetails_BloqueoConDesplazamientoCero_SeMuestraEnHoraComercial()
    {
        var (userId, _, _) = await SembrarUsuarioConRolAsync(activo: true, bloqueo: new DateTimeOffset(2030, 1, 2, 1, 30, 0, TimeSpan.Zero));

        var ficha = await HtmlAsync($"/Usuarios/Details/{userId}");

        Assert.Contains("01/01/2030 22:30", ficha);
        Assert.DoesNotContain("02/01/2030 01:30", ficha);
    }

    // ───────────── Tickets ─────────────

    [Fact]
    public async Task Ticket_DetalleYLista_MuestranLaHoraComercial()
    {
        var id = await ConContextoAsync(async ctx =>
        {
            var ticket = new Ticket
            {
                Titulo = "Ticket fechas", Descripcion = "x", Tipo = TipoTicket.Otro, Estado = EstadoTicket.Resuelto,
                Resolucion = "Listo", ResueltoPor = "testuser", FechaResolucion = Instante, CreatedAt = Instante, UpdatedAt = Instante
            };
            ctx.Set<Ticket>().Add(ticket);
            await ctx.SaveChangesAsync();
            return ticket.Id;
        });

        var detalle = await HtmlAsync($"/Ticket/Details/{id}");
        Assert.Contains($"<time datetime=\"2026-11-11T01:30:00Z\">{DiaHora}</time>", detalle);
        Assert.Equal(2, Cuenta(detalle, DiaHora));                         // alta y resolución
        Assert.Equal(2, Cuenta(detalle, "10/11/26 22:30"));                // ficha lateral: creado y actualizado
        SinUtc(detalle);

        var lista = await HtmlAsync("/Ticket");
        Assert.Contains("10/11/26 22:30", lista);
        SinUtc(lista);
    }

    // ───────────── Ventas ─────────────

    [Fact]
    public async Task Venta_DetalleAutorizacionYComprobanteAnulado_MuestranLaHoraComercial()
    {
        var (ventaId, facturaId) = await ConContextoAsync(async ctx =>
        {
            var venta = NuevaVenta(await NuevoClienteAsync(ctx), EstadoVenta.Confirmada, new DateTime(2026, 11, 5, 15, 0, 0, DateTimeKind.Utc));
            venta.CreatedAt = Instante;
            venta.RequiereAutorizacion = true;
            venta.EstadoAutorizacion = EstadoAutorizacionVenta.Autorizada;
            venta.UsuarioAutoriza = "jefa";
            venta.FechaAutorizacion = Instante;
            venta.MotivoAutorizacion = $"EXCEPCION_DOC|{Instante:O}|jefa|Falta recibo de sueldo";
            ctx.Ventas.Add(venta);
            await ctx.SaveChangesAsync();
            var factura = new Factura
            {
                VentaId = venta.Id, Numero = $"F-{venta.Numero}", Tipo = TipoFactura.B, FechaEmision = new DateTime(2026, 11, 5),
                Subtotal = 100m, IVA = 21m, Total = 121m, Anulada = true, FechaAnulacion = Instante, MotivoAnulacion = "prueba"
            };
            ctx.Facturas.Add(factura);
            await ctx.SaveChangesAsync();
            return (venta.Id, factura.Id);
        });

        var detalle = await HtmlAsync($"/Venta/Details/{ventaId}");
        Assert.Contains($"anulada el {Dia}", detalle);
        Assert.Equal(2, Cuenta(detalle, $"jefa el {DiaHora}"));            // autorización y excepción documental
        Assert.Matches($@"<strong>Venta creada</strong>\s*<span>{System.Text.RegularExpressions.Regex.Escape(DiaHora)}</span>", detalle); // historial
        SinUtc(detalle);

        var comprobante = await HtmlAsync($"/Venta/ComprobanteFactura?facturaId={facturaId}");
        Assert.Contains($"<strong>Anulada:</strong> {DiaHora} prueba", comprobante);
        SinUtc(comprobante);
    }

    // ───────────── Devoluciones ─────────────

    [Fact]
    public async Task Devolucion_DetalleYNotasDeCredito_MuestranElDiaComercial()
    {
        var (devolucionId, clienteId) = await ConContextoAsync(async ctx =>
        {
            var cliente = await NuevoClienteAsync(ctx);
            var venta = NuevaVenta(cliente, EstadoVenta.Entregada, new DateTime(2026, 11, 5, 15, 0, 0, DateTimeKind.Utc));
            ctx.Ventas.Add(venta);
            await ctx.SaveChangesAsync();
            async Task<int> DevolverAsync(DateTime emision, DateTime vence)
            {
                var devolucion = new Devolucion
                {
                    VentaId = venta.Id, ClienteId = cliente, NumeroDevolucion = $"DEV-{Corto()}", FechaDevolucion = Instante,
                    Descripcion = "x", Estado = EstadoDevolucion.Aprobada, TotalDevolucion = 100m, AprobadoPor = "jefa", FechaAprobacion = Instante
                };
                ctx.Devoluciones.Add(devolucion);
                await ctx.SaveChangesAsync();
                ctx.NotasCredito.Add(new NotaCredito
                {
                    DevolucionId = devolucion.Id, ClienteId = cliente, NumeroNotaCredito = $"NC-{Corto()}", MontoTotal = 100m,
                    FechaEmision = emision, FechaVencimiento = vence, Estado = EstadoNotaCredito.Vigente
                });
                await ctx.SaveChangesAsync();
                return devolucion.Id;
            }
            await DevolverAsync(Instante.AddYears(-2), Instante.AddYears(-1)); // vencida: va al historial
            return (await DevolverAsync(Instante, Instante.AddYears(20)), cliente);
        });

        var detalle = await HtmlAsync($"/Devolucion/Detalles/{devolucionId}");
        Assert.Contains($"<dt>Fecha</dt><dd>{Dia}</dd>", detalle);
        Assert.Contains($"<span>{DiaHora} · jefa</span>", detalle);        // aprobación, en el historial
        Assert.Contains("<dt>Vence</dt><dd>10/11/2046</dd>", detalle);
        SinUtc(detalle);

        var notas = await HtmlAsync($"/Devolucion/NotasCredito?clienteId={clienteId}");
        Assert.Contains($"Emitida el {Dia} ", notas);
        Assert.Contains("<td data-col=\"vence\"><span class=\"erp-listado__solo-tarjeta\">Vence el </span>10/11/2046</td>", notas);
        Assert.Contains("Emitida el 10/11/2024 ", notas);
        Assert.Contains("Venció el 10/11/2025", notas);
        SinUtc(notas);
    }

    // ───────────── Punitorios, valoración, compras, créditos y clientes ─────────────

    [Fact]
    public async Task Punitorios_HistorialDeVersiones_MuestraLaHoraComercial()
    {
        await ConContextoAsync(ctx =>
        {
            ctx.Set<ConfiguracionPunitorio>().Add(new ConfiguracionPunitorio
                { Porcentaje = 1m, PeriodoDias = 30, VigenteDesde = new DateOnly(2026, 11, 2), CreatedAt = Instante, MotivoCambio = "prueba" });
            return ctx.SaveChangesAsync();
        });

        var html = await HtmlAsync("/ConfiguracionPago/CreditoPersonal");

        Assert.Contains($">{DiaHora}</td>", html);
        SinUtc(html);
    }

    [Fact]
    public async Task ValoracionYOrdenDeCompra_MuestranElDiaComercial()
    {
        var (ordenId, codigo) = await ConContextoAsync(async ctx =>
        {
            var sufijo = Corto();
            var proveedor = new Proveedor { Cuit = sufijo + "123", RazonSocial = "Proveedor-" + sufijo, Activo = true };
            var categoria = new Categoria { Codigo = sufijo, Nombre = "Cat-" + sufijo, Activo = true };
            var marca = new Marca { Codigo = sufijo, Nombre = "Marca-" + sufijo, Activo = true };
            ctx.AddRange(proveedor, categoria, marca);
            await ctx.SaveChangesAsync();
            var producto = new Producto
            {
                Codigo = sufijo, Nombre = "Prod-" + sufijo, CategoriaId = categoria.Id, MarcaId = marca.Id,
                PrecioCompra = 10m, PrecioVenta = 20m, PorcentajeIVA = 21m, StockActual = 5m, Activo = true
            };
            ctx.Productos.Add(producto);
            await ctx.SaveChangesAsync();
            var orden = new OrdenCompra
            {
                Numero = $"OC-{sufijo}", ProveedorId = proveedor.Id, Estado = EstadoOrdenCompra.Recibida,
                FechaEmision = new DateTime(2026, 11, 5), FechaRecepcion = Instante,
                Detalles = [new OrdenCompraDetalle { ProductoId = producto.Id, Cantidad = 5, PrecioUnitario = 10m, Subtotal = 50m, CantidadRecibida = 5 }]
            };
            ctx.OrdenesCompra.Add(orden);
            await ctx.SaveChangesAsync();
            ctx.MovimientosStock.Add(new MovimientoStock
            {
                ProductoId = producto.Id, Tipo = TipoMovimiento.Entrada, Cantidad = 5m, StockAnterior = 0m, StockNuevo = 5m,
                CostoUnitarioAlMomento = 10m, CostoTotalAlMomento = 50m, FuenteCosto = "OrdenCompraDetalle", OrdenCompraId = orden.Id,
                CreatedAt = Instante
            });
            await ctx.SaveChangesAsync();
            return (orden.Id, sufijo);
        });

        var compra = await HtmlAsync($"/OrdenCompra/Details/{ordenId}");
        // La ficha de la orden (tanda 4 de Proveedores) dice la fecha de recepción en sus datos, como día comercial.
        Assert.Contains($"<dt>Fecha de recepción</dt><dd>{Dia}</dd>", compra);
        SinUtc(compra);

        var antes = RelojComercial.Sistema.AhoraComercial;
        var valoracion = await HtmlAsync("/ValoracionStock");
        Assert.Contains(codigo, valoracion);
        Assert.Contains($"rep-sub\">{Dia}</span>", valoracion);            // última compra
        SinUtc(valoracion);
        AssertAhora(antes, Regex.Match(valoracion, @"Calculado al (\d\d/\d\d/\d{4} \d\d:\d\d)").Groups[1].Value);
        Assert.DoesNotMatch(@"Calculado al [\d/: ]+UTC", valoracion);
    }

    [Fact]
    public async Task CreditoYFichaDelCliente_MuestranElDiaComercial()
    {
        var (clienteId, creditoId) = await ConContextoAsync(async ctx =>
        {
            var garanteId = await NuevoClienteAsync(ctx);
            var cliente = await NuevoClienteAsync(ctx, c => c.UltimaVentaFecha = Instante);
            var garante = new Garante { ClienteId = cliente, GaranteClienteId = garanteId, CreatedAt = Instante };
            ctx.Garantes.Add(garante);
            var credito = new Credito
            {
                Numero = Corto(), ClienteId = cliente, Estado = EstadoCredito.Solicitado, MontoSolicitado = 1_000m, TasaInteres = 3m,
                CantidadCuotas = 1, FechaSolicitud = Instante
            };
            ctx.Creditos.Add(credito);
            await ctx.SaveChangesAsync();
            await ctx.Clientes.Where(c => c.Id == cliente).ExecuteUpdateAsync(s => s.SetProperty(c => c.GaranteId, garante.Id));
            return (cliente, credito.Id);
        });

        var detalle = await HtmlAsync($"/Credito/Details/{creditoId}");
        Assert.Contains($"Solicitado {Dia}", detalle);
        SinUtc(detalle);

        var ficha = await HtmlAsync($"/Cliente/Details/{clienteId}");
        Assert.Contains($"mt-1\">{Dia}</div>", ficha);                     // última venta
        Assert.Contains($"Alta {Dia}", ficha);                             // garante
        Assert.Contains($"<td>{Dia}</td>", ficha);                         // crédito
        SinUtc(ficha);
    }

    [Fact]
    public async Task Cliente_ActualizarBcra_DevuelveLaHoraComercialDeLaConsulta()
    {
        var clienteId = await ConContextoAsync(ctx => NuevoClienteAsync(ctx)); // sin CUIL: no llama a ningún servicio externo
        using var client = factory.CreateAuthenticatedClient();

        var antes = RelojComercial.Sistema.AhoraComercial;
        var respuesta = await PostAsync(client, "/Cliente/ActualizarBcra", ("clienteId", clienteId.ToString(CultureInfo.InvariantCulture)));

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        using var json = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        AssertAhora(antes, json.RootElement.GetProperty("ultimaConsulta").GetString()!);
    }

    // ───────────── Doble conversión: estas fechas llegan a la vista ya en hora comercial ─────────────

    [Fact]
    public async Task Caja_DetalleDeAperturaYCierre_NoConvierteDosVeces()
    {
        var (aperturaId, cierreId) = await ConContextoAsync(async ctx =>
        {
            var caja = new Caja { Codigo = $"CF{Corto()}", Nombre = "Caja fechas" };
            ctx.Cajas.Add(caja);
            await ctx.SaveChangesAsync();
            var turno = new AperturaCaja { CajaId = caja.Id, UsuarioApertura = "testuser", FechaApertura = Instante, Cerrada = true };
            ctx.AperturasCaja.Add(turno);
            await ctx.SaveChangesAsync();
            var arqueo = new CierreCaja { AperturaCajaId = turno.Id, FechaCierre = Instante.AddHours(1), UsuarioCierre = "testuser" };
            ctx.CierresCaja.Add(arqueo);
            await ctx.SaveChangesAsync();
            return (turno.Id, arqueo.Id);
        });

        var apertura = await HtmlAsync($"/Caja/DetallesApertura/{aperturaId}");
        Assert.Equal(2, Cuenta(apertura, DiaHora));
        Assert.DoesNotContain("10/11/2026 19:30", apertura);
        SinUtc(apertura);

        var cierre = await HtmlAsync($"/Caja/DetallesCierre/{cierreId}");
        Assert.Equal(2, Cuenta(cierre, "10/11/2026 23:30"));
        Assert.DoesNotContain("10/11/2026 20:30", cierre);
        SinUtc(cierre);
    }

    [Fact]
    public async Task Cliente_VentasPendientesDeAutorizacion_NoConvierteDosVeces()
    {
        // 04:30 UTC = 01:30 del mismo día en Argentina; convertida dos veces retrocedía a las 22:30 del día anterior.
        var (clienteId, numero) = await ConContextoAsync(async ctx =>
        {
            var cliente = await NuevoClienteAsync(ctx);
            var venta = NuevaVenta(cliente, EstadoVenta.PendienteRequisitos, Instante.AddHours(3));
            venta.RequiereAutorizacion = true;
            venta.EstadoAutorizacion = EstadoAutorizacionVenta.PendienteAutorizacion;
            ctx.Ventas.Add(venta);
            await ctx.SaveChangesAsync();
            return (cliente, venta.Numero);
        });

        var ficha = await HtmlAsync($"/Cliente/Details/{clienteId}");

        Assert.Matches($@"{numero}</span>\s*<span class=""muted-2""> · </span>11/11/2026", ficha);
    }

    // ───────────── Auxiliares ─────────────

    private static string Corto() => Guid.NewGuid().ToString("N")[..8];

    private static int Cuenta(string html, string texto) => Regex.Count(html, Regex.Escape(texto));

    /// <summary>Ningún texto quedó con el día UTC (el atributo datetime de &lt;time&gt; lleva el instante ISO y no coincide).</summary>
    private static void SinUtc(string html)
    {
        Assert.DoesNotContain("11/11/2026", html);
        Assert.DoesNotContain("11/11/26", html);
    }

    private static void AssertAhora(DateTime antes, string mostrado) =>
        Assert.InRange(DateTime.ParseExact(mostrado, "dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture), antes.AddMinutes(-1), antes.AddMinutes(5));

    private async Task<string> HtmlAsync(string url)
    {
        using var client = factory.CreateAuthenticatedClient();
        var respuesta = await client.GetAsync(url);
        var html = WebUtility.HtmlDecode(await respuesta.Content.ReadAsStringAsync());
        Assert.True(respuesta.StatusCode == HttpStatusCode.OK, $"GET {url} → {(int)respuesta.StatusCode} {respuesta.Headers.Location}");
        return html;
    }

    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string ruta, params (string Clave, string Valor)[] campos)
    {
        var datos = campos.ToDictionary(c => c.Clave, c => c.Valor);
        var login = await client.GetStringAsync("/Identity/Account/Login");
        datos["__RequestVerificationToken"] = Regex.Match(login, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
        return await client.PostAsync(ruta, new FormUrlEncodedContent(datos));
    }

    private async Task<T> ConContextoAsync<T>(Func<AppDbContext, Task<T>> accion)
    {
        using var scope = factory.Services.CreateScope();
        await using var ctx = await scope.ServiceProvider.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContextAsync();
        return await accion(ctx);
    }

    private static async Task<int> NuevoClienteAsync(AppDbContext ctx, Action<Cliente>? ajustar = null)
    {
        var cliente = new Cliente
        {
            Nombre = "Fecha", Apellido = "Comercial", TipoDocumento = "DNI", NumeroDocumento = Corto(), Telefono = "3511234567",
            Email = "fechas@example.invalid"
        };
        ajustar?.Invoke(cliente);
        ctx.Clientes.Add(cliente);
        await ctx.SaveChangesAsync();
        return cliente.Id;
    }

    private static Venta NuevaVenta(int clienteId, EstadoVenta estado, DateTime fechaUtc) => new()
    {
        ClienteId = clienteId, Numero = $"VF-{Corto()}", Estado = estado, FechaVenta = fechaUtc, TipoPago = TipoPago.Efectivo,
        Subtotal = 100m, IVA = 21m, Total = 121m
    };

    private async Task<(string UserId, string Nombre, string RolId)> SembrarUsuarioConRolAsync(bool activo = false, DateTimeOffset? bloqueo = null)
    {
        using var scope = factory.Services.CreateScope();
        var nombre = $"fechas{Corto()}";
        var user = new ApplicationUser
        {
            UserName = nombre, Email = $"{nombre}@example.invalid", EmailConfirmed = true, Nombre = "N", Apellido = "A", Activo = activo,
            FechaCreacion = Instante, UltimoAcceso = Instante, FechaDesactivacion = activo ? null : Instante
        };
        var rol = new IdentityRole($"Rol{nombre}");
        Assert.True((await scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>().CreateAsync(rol)).Succeeded);
        var um = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        Assert.True((await um.CreateAsync(user, "Test123!")).Succeeded);
        Assert.True((await um.AddToRoleAsync(user, rol.Name!)).Succeeded);
        if (bloqueo.HasValue)
            Assert.True((await um.SetLockoutEndDateAsync(user, bloqueo)).Succeeded);
        return (user.Id, nombre, rol.Id);
    }

    private Task<int> SembrarMoraAsync() => ConContextoAsync(async ctx =>
    {
        var clienteId = await NuevoClienteAsync(ctx);
        var credito = new Credito
        {
            Numero = Corto(), ClienteId = clienteId, Estado = EstadoCredito.Activo, MontoSolicitado = 10_000m, MontoAprobado = 10_000m,
            SaldoPendiente = 5_000m, TasaInteres = 3m, CantidadCuotas = 12, FechaSolicitud = Instante
        };
        ctx.Creditos.Add(credito);
        ctx.Set<LogMora>().Add(new LogMora { FechaEjecucion = Instante, Exitoso = true, CuotasProcesadas = 1, Mensaje = "ok" });
        ctx.ConfiguracionesMora.Add(new ConfiguracionMora { DiasGracia = 3, ProcesoAutomaticoActivo = true, UltimaEjecucion = Instante });
        await ctx.SaveChangesAsync();
        ctx.Set<Cuota>().Add(new Cuota
        {
            CreditoId = credito.Id, NumeroCuota = 1, MontoCapital = 800m, MontoInteres = 200m, MontoTotal = 1_000m,
            FechaVencimiento = new DateTime(2026, 10, 20), Estado = EstadoCuota.Pendiente
        });
        AlertaCobranza Alerta(bool resuelta) => new()
        {
            ClienteId = clienteId, CreditoId = credito.Id, Prioridad = PrioridadAlerta.Alta, Tipo = TipoAlertaCobranza.CuotaVencida,
            Mensaje = "Cuota vencida", MontoVencido = 1_000m, CuotasVencidas = 1, DiasAtraso = 20, FechaAlerta = Instante, CreatedAt = Instante,
            Resuelta = resuelta, FechaResolucion = resuelta ? Instante : null,
            FechaPromesaPago = resuelta ? null : new DateTime(2099, 12, 30), MontoPromesaPago = resuelta ? null : 1_000m,
            EstadoGestion = resuelta ? EstadoGestionCobranza.Pendiente : EstadoGestionCobranza.PromesaPago
        };
        var abierta = Alerta(false);
        ctx.Set<AlertaCobranza>().AddRange(abierta, Alerta(true));
        await ctx.SaveChangesAsync();
        ctx.Set<HistorialContacto>().Add(new HistorialContacto
        {
            AlertaCobranzaId = abierta.Id, ClienteId = clienteId, GestorId = "gestor", FechaContacto = Instante,
            TipoContacto = TipoContacto.LlamadaTelefonica, Resultado = ResultadoContacto.NoContesta
        });
        await ctx.SaveChangesAsync();
        return clienteId;
    });
}
