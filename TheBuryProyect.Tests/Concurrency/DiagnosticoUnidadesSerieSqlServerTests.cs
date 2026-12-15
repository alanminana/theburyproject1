using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using Xunit;
using Xunit.Abstractions;

namespace TheBuryProject.Tests.Concurrency;

// ---------------------------------------------------------------------------------------------
// B5 (cierre integral final) — diagnóstico de unidades con número de serie (scripts/sql/diagnostico-unidades-serie.sql).
//
// El script es de solo lectura y se corre sobre bases reales o copias. Esta prueba lo ejecuta contra un catálogo SQL Server
// descartable: primero recién migrado (ninguna inconsistencia), después con un caso sintético por control y con unidades sanas
// (vendida, en stock, devuelta y reintegrada) que no deben aparecer. También comprueba que el script no escribe.
//
// Mismo gate que las demás pruebas de SQL Server: QA_RELEASE_TURNO=1 + QA_FIN_CONC_SQL (catálogo "qa_fin_conc*").
// ---------------------------------------------------------------------------------------------

public sealed class DiagnosticoUnidadesSqlHostFixture : ConcSqlHostFixture
{
    protected override string SufijoCatalogo => "_diagunid";
}

public class DiagnosticoUnidadesSerieSqlServerTests : IClassFixture<DiagnosticoUnidadesSqlHostFixture>
{
    private readonly DiagnosticoUnidadesSqlHostFixture _fx;
    private readonly ITestOutputHelper _out;

    public DiagnosticoUnidadesSerieSqlServerTests(DiagnosticoUnidadesSqlHostFixture fx, ITestOutputHelper output)
    {
        _fx = fx;
        _out = output;
    }

    private sealed record FilaResumen(string Control, string Tipo, int Hallazgos);
    private sealed record FilaDetalle(string Control, int? UnidadId, int? ProductoId, int? VentaId);
    private sealed record Resultado(List<FilaResumen> Resumen, List<FilaDetalle> Detalle, string Mensajes);

    private sealed class Casos
    {
        public int SanaVendida, SanaEnStock, DevueltaYReintegrada;
        public int VentaEliminada, LineaEliminada, Cancelada, SinConfirmar, SinLinea, DisponibleVendida,
            LineaSinUnidad, UnidadBorrada, MovimientoDistinto, Reservada, EnStockConRestos;
        public int ProductoSobrante, ProductoConStockSinUnidad;
    }

    [SqlServerConcFact(DisplayName = "B5 [DIAG-UNI-01] el diagnóstico de unidades con serie marca cada caso sintético, no marca las sanas y no escribe")]
    public async Task Diagnostico_MarcaCadaCaso_NoMarcaLasSanas_NoEscribe()
    {
        // 1. Catálogo recién migrado: ninguna inconsistencia.
        var inicial = await EjecutarScriptAsync();
        Assert.All(inicial.Resumen.Where(r => r.Tipo == "INCONSISTENCIA"), r => Assert.Equal(0, r.Hallazgos));
        Assert.Contains("RESULTADO: sin inconsistencias.", inicial.Mensajes);
        Assert.Equal(13, inicial.Resumen.Count);

        // 2. Un caso por control, más unidades sanas.
        var c = await SembrarCasosAsync();
        var huellaAntes = await HuellaAsync();
        var r = await EjecutarScriptAsync();
        Assert.Equal(huellaAntes, await HuellaAsync());

        foreach (var fila in r.Resumen)
            _out.WriteLine($"{fila.Control} {fila.Tipo} {fila.Hallazgos}");

        void Marca(string control, int unidadId) =>
            Assert.True(r.Detalle.Any(d => d.Control == control && d.UnidadId == unidadId),
                $"{control} no marcó la unidad {unidadId}");

        Marca("UNI-01", c.VentaEliminada);
        Marca("UNI-05", c.VentaEliminada);
        Marca("UNI-01", c.LineaEliminada);
        Marca("UNI-02", c.Cancelada);
        Marca("UNI-03", c.SinConfirmar);
        Marca("UNI-04", c.SinLinea);
        Marca("UNI-06", c.DisponibleVendida);
        Marca("UNI-07", c.LineaSinUnidad);
        Marca("UNI-08", c.UnidadBorrada);
        Marca("UNI-09", c.MovimientoDistinto);
        Marca("UNI-10", c.Reservada);
        Marca("UNI-12", c.EnStockConRestos);
        Assert.Contains(r.Detalle, d => d.Control == "UNI-11" && d.ProductoId == c.ProductoSobrante);
        Assert.Contains(r.Detalle, d => d.Control == "UNI-13" && d.ProductoId == c.ProductoConStockSinUnidad);

        foreach (var sana in new[] { c.SanaVendida, c.SanaEnStock, c.DevueltaYReintegrada })
            Assert.DoesNotContain(r.Detalle, d => d.UnidadId == sana);

        Assert.Contains("hallazgo(s) de tipo INCONSISTENCIA", r.Mensajes);
    }

    // ------------------------------------------------------------------ siembra

    private async Task<Casos> SembrarCasosAsync()
    {
        using var scope = _fx.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var s = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();

        var cliente = new Cliente
        {
            TipoDocumento = "DNI",
            NumeroDocumento = "DU" + s,
            Nombre = "Diag",
            Apellido = "Unidades" + s,
            Telefono = "0000000000",
            Domicilio = "QA 123",
            PuntajeCliente = 5,
            NivelRiesgo = NivelRiesgoCredito.AprobadoTotal
        };
        var producto = NuevoProducto(s + "P", stock: 0);
        var sobrante = NuevoProducto(s + "S", stock: 0);
        var conStockSinUnidad = NuevoProducto(s + "F", stock: 5);
        ctx.AddRange(cliente, producto, sobrante, conStockSinUnidad);
        await ctx.SaveChangesAsync();

        var n = 0;
        async Task<int> Unidad(int productoId)
        {
            var u = new ProductoUnidad
            {
                ProductoId = productoId,
                CodigoInternoUnidad = $"DU-{s}-{++n:00}",
                NumeroSerie = $"SN-{s}-{n:00}",
                Estado = EstadoUnidad.EnStock
            };
            ctx.ProductoUnidades.Add(u);
            await ctx.SaveChangesAsync();
            return u.Id;
        }

        var v = 0;
        async Task<(int VentaId, int LineaId)> VentaConLinea(EstadoVenta estado, int? unidadId)
        {
            var venta = new Venta
            {
                ClienteId = cliente.Id,
                Numero = $"VDU{s}{++v:00}",
                Estado = estado,
                TipoPago = TipoPago.Efectivo,
                Total = 100m,
                Subtotal = 100m,
                FechaVenta = DateTime.UtcNow
            };
            ctx.Ventas.Add(venta);
            await ctx.SaveChangesAsync();
            var linea = new VentaDetalle
            {
                VentaId = venta.Id,
                ProductoId = producto.Id,
                Cantidad = 1,
                PrecioUnitario = 100m,
                Subtotal = 100m,
                ProductoUnidadId = unidadId
            };
            ctx.VentaDetalles.Add(linea);
            await ctx.SaveChangesAsync();
            return (venta.Id, linea.Id);
        }

        var c = new Casos
        {
            SanaVendida = await Unidad(producto.Id),
            SanaEnStock = await Unidad(producto.Id),
            DevueltaYReintegrada = await Unidad(producto.Id),
            VentaEliminada = await Unidad(producto.Id),
            LineaEliminada = await Unidad(producto.Id),
            Cancelada = await Unidad(producto.Id),
            SinConfirmar = await Unidad(producto.Id),
            SinLinea = await Unidad(producto.Id),
            DisponibleVendida = await Unidad(producto.Id),
            LineaSinUnidad = await Unidad(producto.Id),
            UnidadBorrada = await Unidad(producto.Id),
            MovimientoDistinto = await Unidad(producto.Id),
            Reservada = await Unidad(producto.Id),
            EnStockConRestos = await Unidad(producto.Id),
            ProductoSobrante = sobrante.Id,
            ProductoConStockSinUnidad = conStockSinUnidad.Id
        };
        var unidadSobrante = await Unidad(sobrante.Id);
        var unidadConStock = await Unidad(conStockSinUnidad.Id);

        var sana = await VentaConLinea(EstadoVenta.Confirmada, c.SanaVendida);
        var devuelta = await VentaConLinea(EstadoVenta.Confirmada, c.DevueltaYReintegrada);
        var eliminada = await VentaConLinea(EstadoVenta.Confirmada, c.VentaEliminada);
        var lineaEliminada = await VentaConLinea(EstadoVenta.Confirmada, c.LineaEliminada);
        var cancelada = await VentaConLinea(EstadoVenta.Cancelada, null);
        var sinConfirmar = await VentaConLinea(EstadoVenta.PendienteRequisitos, c.SinConfirmar);
        var disponible = await VentaConLinea(EstadoVenta.Confirmada, c.DisponibleVendida);
        var sinUnidad = await VentaConLinea(EstadoVenta.Facturada, null);
        var borrada = await VentaConLinea(EstadoVenta.Confirmada, c.UnidadBorrada);

        // Movimientos: toda unidad nace con uno inicial (EnStock -> EnStock), como ProductoUnidadService.CrearUnidadAsync.
        var t0 = DateTime.UtcNow.AddHours(-2);
        var todas = new[]
        {
            c.SanaVendida, c.SanaEnStock, c.DevueltaYReintegrada, c.VentaEliminada, c.LineaEliminada, c.Cancelada, c.SinConfirmar,
            c.SinLinea, c.DisponibleVendida, c.LineaSinUnidad, c.UnidadBorrada, c.MovimientoDistinto, c.Reservada, c.EnStockConRestos,
            unidadSobrante, unidadConStock
        };
        foreach (var id in todas)
            Movimiento(ctx, id, EstadoUnidad.EnStock, EstadoUnidad.EnStock, t0);

        foreach (var id in new[] { c.SanaVendida, c.DevueltaYReintegrada, c.VentaEliminada, c.LineaEliminada, c.Cancelada,
                     c.SinConfirmar, c.SinLinea, c.LineaSinUnidad, c.UnidadBorrada, c.MovimientoDistinto })
            Movimiento(ctx, id, EstadoUnidad.EnStock, EstadoUnidad.Vendida, t0.AddMinutes(10));
        Movimiento(ctx, c.DevueltaYReintegrada, EstadoUnidad.Vendida, EstadoUnidad.Devuelta, t0.AddMinutes(20));
        Movimiento(ctx, c.DevueltaYReintegrada, EstadoUnidad.Devuelta, EstadoUnidad.EnStock, t0.AddMinutes(30));
        Movimiento(ctx, c.Reservada, EstadoUnidad.EnStock, EstadoUnidad.Reservada, t0.AddMinutes(10));
        await ctx.SaveChangesAsync();

        // Estados finales. Algunos son, a propósito, estados que ningún flujo vigente produce: se escriben con SQL directo.
        var vendida = (int)EstadoUnidad.Vendida;
        var fecha = DateTime.UtcNow.AddHours(-1);
        async Task Vendida(int unidadId, int? lineaId) =>
            await ctx.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE ProductoUnidades SET Estado = {vendida}, VentaDetalleId = {lineaId}, ClienteId = {cliente.Id}, FechaVenta = {fecha} WHERE Id = {unidadId}");

        await Vendida(c.SanaVendida, sana.LineaId);
        await Vendida(c.VentaEliminada, eliminada.LineaId);
        await Vendida(c.LineaEliminada, lineaEliminada.LineaId);
        await Vendida(c.Cancelada, cancelada.LineaId);
        await Vendida(c.SinConfirmar, sinConfirmar.LineaId);
        await Vendida(c.SinLinea, null);
        await Vendida(c.LineaSinUnidad, sinUnidad.LineaId);
        await Vendida(c.UnidadBorrada, borrada.LineaId);

        await ctx.Database.ExecuteSqlInterpolatedAsync($"UPDATE Ventas SET IsDeleted = 1 WHERE Id = {eliminada.VentaId}");
        await ctx.Database.ExecuteSqlInterpolatedAsync($"UPDATE VentaDetalles SET IsDeleted = 1 WHERE Id = {lineaEliminada.LineaId}");
        await ctx.Database.ExecuteSqlInterpolatedAsync($"UPDATE ProductoUnidades SET IsDeleted = 1 WHERE Id = {c.UnidadBorrada}");
        await ctx.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE ProductoUnidades SET Estado = {(int)EstadoUnidad.Reservada} WHERE Id = {c.Reservada}");
        await ctx.Database.ExecuteSqlInterpolatedAsync($"UPDATE ProductoUnidades SET FechaVenta = {fecha} WHERE Id = {c.EnStockConRestos}");
        // MovimientoDistinto queda EnStock aunque su último movimiento diga Vendida.

        _out.WriteLine($"Sembrado: ventas {sana.VentaId}..{borrada.VentaId}, devuelta en venta {devuelta.VentaId}, disponible en {disponible.VentaId}");
        return c;
    }

    private static Producto NuevoProducto(string codigo, decimal stock) => new()
    {
        Codigo = codigo,
        Nombre = "Diag-" + codigo,
        PrecioCompra = 10m,
        PrecioVenta = 100m,
        PorcentajeIVA = 21m,
        StockActual = stock,
        Activo = true,
        RequiereNumeroSerie = true,
        Categoria = new Categoria { Codigo = codigo, Nombre = "Cat-" + codigo, Activo = true },
        Marca = new Marca { Codigo = codigo, Nombre = "Marca-" + codigo, Activo = true }
    };

    private static void Movimiento(AppDbContext ctx, int unidadId, EstadoUnidad anterior, EstadoUnidad nuevo, DateTime fecha) =>
        ctx.ProductoUnidadMovimientos.Add(new ProductoUnidadMovimiento
        {
            ProductoUnidadId = unidadId,
            EstadoAnterior = anterior,
            EstadoNuevo = nuevo,
            Motivo = "Siembra del diagnóstico B5",
            OrigenReferencia = "QA:B5",
            UsuarioResponsable = ConcCurrentUser.Usuario,
            FechaCambio = fecha
        });

    // ------------------------------------------------------------------ ejecución

    private static string RutaScript()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "TheBuryProyect.csproj")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "scripts", "sql", "diagnostico-unidades-serie.sql");
    }

    private async Task<Resultado> EjecutarScriptAsync()
    {
        var mensajes = new List<string>();
        await using var cn = new SqlConnection(_fx.ConnectionString);
        cn.InfoMessage += (_, e) => mensajes.Add(e.Message);
        await cn.OpenAsync();
        await using var cmd = new SqlCommand(await File.ReadAllTextAsync(RutaScript()), cn) { CommandTimeout = 120 };
        await using var rd = await cmd.ExecuteReaderAsync();

        var resumen = new List<FilaResumen>();
        while (await rd.ReadAsync())
            resumen.Add(new FilaResumen(rd.GetString(0), rd.GetString(1), rd.GetInt32(3)));

        Assert.True(await rd.NextResultAsync(), "el script no devolvió el detalle");
        var detalle = new List<FilaDetalle>();
        while (await rd.ReadAsync())
            detalle.Add(new FilaDetalle(
                rd.GetString(0),
                rd.IsDBNull(1) ? null : rd.GetInt32(1),
                rd.IsDBNull(3) ? null : rd.GetInt32(3),
                rd.IsDBNull(6) ? null : rd.GetInt32(6)));
        while (await rd.NextResultAsync()) { }
        await rd.CloseAsync();

        return new Resultado(resumen, detalle, string.Join("\n", mensajes));
    }

    private async Task<string> HuellaAsync()
    {
        await using var cn = new SqlConnection(_fx.ConnectionString);
        await cn.OpenAsync();
        var partes = new List<string>();
        foreach (var tabla in new[] { "ProductoUnidades", "ProductoUnidadMovimientos", "VentaDetalles", "Ventas", "Productos" })
        {
            await using var cmd = new SqlCommand($"SELECT COUNT_BIG(*), CHECKSUM_AGG(BINARY_CHECKSUM(*)) FROM [{tabla}]", cn);
            await using var rd = await cmd.ExecuteReaderAsync();
            await rd.ReadAsync();
            partes.Add($"{tabla}:{rd.GetInt64(0)}:{(rd.IsDBNull(1) ? 0 : rd.GetInt32(1))}");
        }
        return string.Join("|", partes);
    }
}
