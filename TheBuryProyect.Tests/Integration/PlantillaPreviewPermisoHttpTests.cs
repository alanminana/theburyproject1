using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Controllers;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Documentos;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// SEG-004: la vista previa de una plantilla (en pantalla y en PDF) con una operación real muestra sus datos (cliente, importes,
/// cuotas). Además de <c>documentos.managetemplates</c> exige el permiso de la pantalla de detalle de esa operación: venta →
/// <c>ventas.view</c>, pago de cuota → <c>creditos.view</c>, presupuesto → <c>cotizaciones.view</c>; sin él, 403 sin datos.
/// Sin operación, datos de ejemplo como siempre. Cada vista previa que mostró datos reales queda auditada (quién, plantilla, operación);
/// una operación inexistente cae en los datos de ejemplo y no deja auditoría (las acciones con ids inexistentes no escriben).
/// </summary>
[Collection("HttpIntegration.1")]
public class PlantillaPreviewPermisoHttpTests(CustomWebApplicationFactory factory)
    : IClassFixture<CustomWebApplicationFactory>, IAsyncLifetime
{
    private const string Plantilla = "managetemplates";
    private const string Contenido = "Hola {{cliente.nombre}}";

    public Task InitializeAsync() => factory.SembrarPermisosAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    public static TheoryData<string, string, string> Operaciones => new()
    {
        { "ventaId", "ventas.view", EventosDocumentales.ContratoCreditoSolicitado },
        { "pagoCuotaId", "creditos.view", EventosDocumentales.PagoRegistrado },
        { "cotizacionId", "cotizaciones.view", EventosDocumentales.PresupuestoGenerado },
    };

    private static string RecursoDe(string parametro) => parametro switch
    {
        "ventaId" => "Venta",
        "pagoCuotaId" => "PagoCuota",
        _ => "Cotizacion"
    };

    private static int IdUnico() => Random.Shared.Next(5_000_000, 9_000_000);
    private static int _contador;

    /// <summary>
    /// Una venta a crédito en pesos con un pago de su cuota y un presupuesto: lo mínimo para que la vista previa use datos reales.
    /// Con <paramref name="conDescuento"/>, la operación (o la venta del crédito del pago) tiene un descuento comercial.
    /// </summary>
    private async Task<int> SembrarOperacionAsync(string parametro, bool conDescuento = false)
    {
        using var scope = factory.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var n = Interlocked.Increment(ref _contador);
        var cliente = new Cliente { TipoDocumento = "DNI", NumeroDocumento = $"7741{n:D4}", Nombre = "Vista", Apellido = $"Previa{n}", Telefono = "0", Domicilio = "QA" };
        var producto = new Producto
        {
            Codigo = $"SEG004-{n}", Nombre = $"Heladera {n}", PrecioCompra = 10m, PrecioVenta = 20m, Activo = true,
            Categoria = new Categoria { Codigo = $"S4{n}", Nombre = $"Seg004 {n}" }, Marca = new Marca { Codigo = $"S4{n}", Nombre = $"Seg004 {n}" }
        };
        ctx.AddRange(cliente, producto);
        await ctx.SaveChangesAsync();

        switch (parametro)
        {
            case "ventaId":
                var venta = new Venta
                {
                    Numero = $"VTS4{n}", ClienteId = cliente.Id, Estado = EstadoVenta.Presupuesto, TipoPago = TipoPago.Efectivo,
                    FechaVenta = DateTime.UtcNow, Subtotal = 900m, Total = 900m, VendedorNombre = "Vendedor QA", Descuento = conDescuento ? 50m : 0m,
                    Detalles = [new VentaDetalle { ProductoId = producto.Id, Cantidad = 1, PrecioUnitario = 900m, Subtotal = 900m, SubtotalFinal = 900m }]
                };
                ctx.Ventas.Add(venta);
                await ctx.SaveChangesAsync();
                return venta.Id;
            case "pagoCuotaId":
                var credito = new Credito
                {
                    ClienteId = cliente.Id, Numero = $"CRS4{n}", Estado = EstadoCredito.Activo, MontoSolicitado = 900m, MontoAprobado = 900m,
                    SaldoPendiente = 800m, CantidadCuotas = 1, FechaSolicitud = DateTime.UtcNow
                };
                credito.Cuotas.Add(new Cuota
                {
                    NumeroCuota = 1, MontoCapital = 900m, MontoTotal = 900m, MontoPagado = 100m, Estado = EstadoCuota.Parcial,
                    FechaVencimiento = DateTime.UtcNow.AddMonths(1)
                });
                ctx.Creditos.Add(credito);
                await ctx.SaveChangesAsync();
                if (conDescuento)
                {
                    ctx.Ventas.Add(new Venta
                    {
                        Numero = $"VTC4{n}", ClienteId = cliente.Id, Estado = EstadoVenta.Confirmada, TipoPago = TipoPago.CreditoPersonal,
                        FechaVenta = DateTime.UtcNow, Subtotal = 950m, Descuento = 50m, Total = 900m, VendedorNombre = "Vendedor QA", CreditoId = credito.Id,
                        Detalles = [new VentaDetalle { ProductoId = producto.Id, Cantidad = 1, PrecioUnitario = 950m, Subtotal = 950m, SubtotalFinal = 950m }]
                    });
                    await ctx.SaveChangesAsync();
                }
                var pago = new PagoCuota
                {
                    CuotaId = credito.Cuotas.Single().Id, FechaPagoComercial = DateOnly.FromDateTime(DateTime.UtcNow), ImporteTotal = 100m,
                    MedioPago = "Efectivo", Estado = EstadoPagoCuota.Aplicado
                };
                ctx.PagosCuota.Add(pago);
                await ctx.SaveChangesAsync();
                return pago.Id;
            default:
                var cotizacion = new Cotizacion
                {
                    Numero = $"COTS4{n}", Fecha = DateTime.UtcNow, Estado = EstadoCotizacion.Emitida, ClienteId = cliente.Id,
                    Subtotal = 900m, TotalBase = 900m, TotalSeleccionado = 900m, DescuentoTotal = conDescuento ? 50m : 0m,
                    Detalles = { new CotizacionDetalle { ProductoId = producto.Id, CodigoProductoSnapshot = producto.Codigo, NombreProductoSnapshot = producto.Nombre, Cantidad = 1, PrecioUnitarioSnapshot = 900m, Subtotal = 900m } }
                };
                ctx.Cotizaciones.Add(cotizacion);
                await ctx.SaveChangesAsync();
                return cotizacion.Id;
        }
    }

    private static (string, string)[] Campos(string evento, string? parametro = null, int id = 0, int plantillaId = 0)
    {
        var campos = new List<(string, string)> { ("contenido", Contenido), ("evento", evento), ("plantillaId", $"{plantillaId}") };
        if (parametro != null) campos.Add((parametro, $"{id}"));
        return campos.ToArray();
    }

    private async Task<List<SeguridadEventoAuditoria>> EventosAsync(string usuarioId)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Set<SeguridadEventoAuditoria>().AsNoTracking()
            .Where(e => e.UsuarioId == usuarioId && e.Modulo == "documentos"
                        && (e.Accion == DocumentosConfigController.AccionAuditoriaVistaPrevia || e.Accion == DocumentosConfigController.AccionAuditoriaVistaPreviaPdf))
            .ToListAsync();
    }

    [Theory]
    [MemberData(nameof(Operaciones))]
    public async Task VistaPrevia_ConOperacionReal_SinElPermisoDeSuPantalla_Devuelve403YNoAudita(string parametro, string permisoPantalla, string evento)
    {
        _ = permisoPantalla;
        var (usuario, client) = await factory.UsuarioConPermisosAsync($"documentos.{Plantilla}");
        using (client)
        {
            var json = await client.PostFormularioAsync("/DocumentosConfig/PlantillaPreview", Campos(evento, parametro, IdUnico()));
            var pdf = await client.PostFormularioAsync("/DocumentosConfig/PlantillaPreviewPdf", Campos(evento, parametro, IdUnico()));

            Assert.Equal(HttpStatusCode.Forbidden, json.StatusCode);
            using var cuerpo = JsonDocument.Parse(await json.Content.ReadAsStringAsync());
            Assert.False(cuerpo.RootElement.GetProperty("success").GetBoolean());
            Assert.Contains("datos de ejemplo", cuerpo.RootElement.GetProperty("message").GetString());
            Assert.False(cuerpo.RootElement.TryGetProperty("texto", out _));
            Assert.Equal(HttpStatusCode.Forbidden, pdf.StatusCode);
            Assert.NotEqual("application/pdf", pdf.Content.Headers.ContentType?.MediaType);
            Assert.Empty(await EventosAsync(usuario.Id));
        }
    }

    [Theory]
    [MemberData(nameof(Operaciones))]
    public async Task VistaPrevia_ConOperacionReal_ConElPermisoDeSuPantalla_Responde_YAuditaQuienPlantillaYOperacion(
        string parametro, string permisoPantalla, string evento)
    {
        var (usuario, client) = await factory.UsuarioConPermisosAsync($"documentos.{Plantilla}", permisoPantalla);
        using (client)
        {
            var idJson = await SembrarOperacionAsync(parametro);
            var idPdf = await SembrarOperacionAsync(parametro);
            var json = await client.PostFormularioAsync("/DocumentosConfig/PlantillaPreview", Campos(evento, parametro, idJson, plantillaId: 42));
            var json2 = await client.PostFormularioAsync("/DocumentosConfig/PlantillaPreview", Campos(evento, parametro, idJson, plantillaId: 42));
            var pdf = await client.PostFormularioAsync("/DocumentosConfig/PlantillaPreviewPdf", Campos(evento, parametro, idPdf));

            Assert.Equal(HttpStatusCode.OK, json.StatusCode);
            Assert.Equal(HttpStatusCode.OK, json2.StatusCode);
            var textoJson = await json.Content.ReadAsStringAsync();
            using var cuerpo = JsonDocument.Parse(textoJson);
            Assert.True(cuerpo.RootElement.GetProperty("success").GetBoolean());
            Assert.True(cuerpo.RootElement.GetProperty("datosReales").GetBoolean(), textoJson);
            Assert.Equal(HttpStatusCode.OK, pdf.StatusCode);
            Assert.Equal("application/pdf", pdf.Content.Headers.ContentType?.MediaType);

            var eventos = await EventosAsync(usuario.Id);
            var recurso = RecursoDe(parametro);
            // La vista previa en vivo se pide al escribir: dos pedidos seguidos dejan un solo evento.
            var enVivo = Assert.Single(eventos, e => e.Accion == DocumentosConfigController.AccionAuditoriaVistaPrevia);
            Assert.Contains($"{recurso}:{idJson}", enVivo.Entidad);
            Assert.Contains("Plantilla=42;", enVivo.Detalle);
            Assert.Contains($"Evento={evento};", enVivo.Detalle);
            Assert.Contains($"Operacion={recurso}:{idJson};", enVivo.Detalle);
            Assert.Contains("Actor=", enVivo.Detalle);
            var impreso = Assert.Single(eventos, e => e.Accion == DocumentosConfigController.AccionAuditoriaVistaPreviaPdf);
            Assert.Contains($"{recurso}:{idPdf}", impreso.Entidad);
            Assert.Contains("Plantilla=nueva (sin guardar);", impreso.Detalle);
        }
    }

    [Theory]
    [MemberData(nameof(Operaciones))]
    public async Task VistaPrevia_DeUnaOperacionConDescuentos_ExigeVerDescuentos_ComoSuContratoOSusDocumentos(
        string parametro, string permisoPantalla, string evento)
    {
        // Sin ventas.discount, el contrato o los documentos de una operación con descuentos comerciales responden 403
        // (IDescuentoVisibilidadService): la vista previa de una plantilla con esa operación no los muestra por otra vía.
        var (usuario, client) = await factory.UsuarioConPermisosAsync($"documentos.{Plantilla}", permisoPantalla);
        var (conDescuentos, clientDescuentos) = await factory.UsuarioConPermisosAsync($"documentos.{Plantilla}", permisoPantalla, "ventas.discount");
        using (client)
        using (clientDescuentos)
        {
            var id = await SembrarOperacionAsync(parametro, conDescuento: true);
            var json = await client.PostFormularioAsync("/DocumentosConfig/PlantillaPreview", Campos(evento, parametro, id));
            var pdf = await client.PostFormularioAsync("/DocumentosConfig/PlantillaPreviewPdf", Campos(evento, parametro, id));
            var permitido = await clientDescuentos.PostFormularioAsync("/DocumentosConfig/PlantillaPreview", Campos(evento, parametro, id));

            Assert.Equal(HttpStatusCode.Forbidden, json.StatusCode);
            using var cuerpo = JsonDocument.Parse(await json.Content.ReadAsStringAsync());
            Assert.Contains("descuentos comerciales", cuerpo.RootElement.GetProperty("message").GetString());
            Assert.False(cuerpo.RootElement.TryGetProperty("texto", out _));
            Assert.Equal(HttpStatusCode.Forbidden, pdf.StatusCode);
            Assert.NotEqual("application/pdf", pdf.Content.Headers.ContentType?.MediaType);
            Assert.Empty(await EventosAsync(usuario.Id));

            var textoPermitido = await permitido.Content.ReadAsStringAsync();
            Assert.Equal(HttpStatusCode.OK, permitido.StatusCode);
            using var cuerpoPermitido = JsonDocument.Parse(textoPermitido);
            Assert.True(cuerpoPermitido.RootElement.GetProperty("datosReales").GetBoolean(), textoPermitido);
            Assert.Single(await EventosAsync(conDescuentos.Id));
        }
    }

    [Theory]
    [MemberData(nameof(Operaciones))]
    public async Task VistaPrevia_ConUnaOperacionInexistente_CaeEnLosDatosDeEjemplo_YNoAudita(string parametro, string permisoPantalla, string evento)
    {
        var (usuario, client) = await factory.UsuarioConPermisosAsync($"documentos.{Plantilla}", permisoPantalla);
        using (client)
        {
            var json = await client.PostFormularioAsync("/DocumentosConfig/PlantillaPreview", Campos(evento, parametro, IdUnico()));
            var pdf = await client.PostFormularioAsync("/DocumentosConfig/PlantillaPreviewPdf", Campos(evento, parametro, IdUnico()));

            Assert.Equal(HttpStatusCode.OK, json.StatusCode);
            using var cuerpo = JsonDocument.Parse(await json.Content.ReadAsStringAsync());
            Assert.True(cuerpo.RootElement.GetProperty("success").GetBoolean());
            Assert.False(cuerpo.RootElement.GetProperty("datosReales").GetBoolean());
            Assert.Equal(HttpStatusCode.OK, pdf.StatusCode);
            Assert.Empty(await EventosAsync(usuario.Id));
        }
    }

    [Fact]
    public async Task VistaPrevia_SinOperacion_SoloConGestionarPlantillas_UsaDatosDeEjemploYNoAudita()
    {
        var (usuario, client) = await factory.UsuarioConPermisosAsync($"documentos.{Plantilla}");
        using (client)
        {
            var json = await client.PostFormularioAsync("/DocumentosConfig/PlantillaPreview", Campos(EventosDocumentales.ContratoCreditoSolicitado));
            var pdf = await client.PostFormularioAsync("/DocumentosConfig/PlantillaPreviewPdf", Campos(EventosDocumentales.ContratoCreditoSolicitado));

            Assert.Equal(HttpStatusCode.OK, json.StatusCode);
            using var cuerpo = JsonDocument.Parse(await json.Content.ReadAsStringAsync());
            Assert.True(cuerpo.RootElement.GetProperty("success").GetBoolean());
            Assert.False(cuerpo.RootElement.GetProperty("datosReales").GetBoolean());
            Assert.Equal(HttpStatusCode.OK, pdf.StatusCode);
            Assert.Empty(await EventosAsync(usuario.Id));
        }
    }

    [Fact]
    public async Task VistaPrevia_SinGestionarPlantillas_Devuelve403AunqueVeaLaVenta()
    {
        using var client = await factory.ClienteConPermisosAsync("ventas.view");

        var json = await client.PostFormularioAsync("/DocumentosConfig/PlantillaPreview", Campos(EventosDocumentales.ContratoCreditoSolicitado, "ventaId", IdUnico()));

        Assert.Equal(HttpStatusCode.Forbidden, json.StatusCode);
    }
}
