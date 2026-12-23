using Microsoft.EntityFrameworkCore;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Services;

/// <summary>Cambios de producto: lo que el cliente se lleva sale del stock al completar la devolución.</summary>
public partial class DevolucionService
{
    /// <summary>Un renglón de la entrega con el producto que le corresponde; sin producto si el código no existe o no está activo.</summary>
    private sealed record EntregaDeCambio(CambioEntregaRenglon Renglon, int ProductoId, CambioEntregaProducto? Producto);

    private const string UnidadYaUsada = "Otra operación acaba de usar una de las unidades elegidas. Elegí otra.";

    // El mismo origen con que se guardan los movimientos de las unidades devueltas.
    private static string OrigenDeUnidades(Devolucion devolucion) => $"Devolucion:{devolucion.Id}";

    public async Task<IReadOnlyList<CambioEntregaProducto>> ObtenerEntregaDeCambioAsync(
        Devolucion devolucion, IReadOnlyList<CambioEntregaRenglon>? seLleva = null) =>
        (await ResolverEntregaAsync(devolucion, seLleva, paraEntregar: false)).Select(e => e.Producto).OfType<CambioEntregaProducto>().ToList();

    public async Task<IReadOnlyList<CambioEntregado>> ObtenerEntregadoEnCambioAsync(Devolucion devolucion)
    {
        if (!DevolucionEstadoUi.EsCambio(devolucion.TipoResolucion) || devolucion.Estado != EstadoDevolucion.Completada)
            return [];

        // Sin filtros globales: un producto dado de baja después sigue siendo lo que se llevó.
        var salidas = await _context.MovimientosStock
            .AsNoTracking()
            .IgnoreQueryFilters()
            .Where(m => !m.IsDeleted && m.Tipo == TipoMovimiento.Salida && m.Referencia == devolucion.NumeroDevolucion)
            .OrderBy(m => m.Id)
            .Select(m => new { m.ProductoId, m.Producto.Codigo, m.Producto.Nombre, m.Cantidad })
            .ToListAsync();
        var origen = OrigenDeUnidades(devolucion);
        var unidades = (await _context.ProductoUnidadMovimientos
                .AsNoTracking()
                .IgnoreQueryFilters()
                .Where(m => !m.IsDeleted && m.EstadoNuevo == EstadoUnidad.Vendida && m.OrigenReferencia == origen)
                .OrderBy(m => m.Id)
                .Select(m => new { m.ProductoUnidad.ProductoId, m.ProductoUnidadId, m.ProductoUnidad.CodigoInternoUnidad, m.ProductoUnidad.NumeroSerie })
                .ToListAsync())
            .ToLookup(u => u.ProductoId, u => new CambioEntregaUnidad(u.ProductoUnidadId, u.CodigoInternoUnidad, u.NumeroSerie));

        return salidas.Select(s => new CambioEntregado(s.Codigo, s.Nombre, s.Cantidad, unidades[s.ProductoId].ToList())).ToList();
    }

    /// <summary>
    /// Saca del stock lo que el cliente se lleva, dentro de la transacción de <see cref="CompletarDevolucionAsync"/> y con la devolución ya
    /// marcada como completada: un segundo envío choca antes de llegar acá. <paramref name="antesDeEntregar"/> valida lo que depende de lo que se
    /// lleva (la diferencia de precio) antes de mover nada.
    /// </summary>
    private async Task EntregarCambioAsync(
        Devolucion devolucion, IReadOnlyList<CambioEntregaRenglon>? seLleva, ILookup<int, VentaDetalle> lineasVenta, string usuario,
        Func<IReadOnlyList<EntregaDeCambio>, Task> antesDeEntregar)
    {
        // Mueve stock: los precios quedan asegurados. CompletarDevolucionAsync ya los aseguró al empezar, así que acá no pide nada nuevo.
        await using var precios = await Moneda.MonedaBloqueo.AsegurarPreciosAsync(_context);

        if (!DevolucionEstadoUi.EsCambio(devolucion.TipoResolucion))
            return;

        var entrega = await ResolverEntregaAsync(devolucion, seLleva, paraEntregar: true);
        ValidarEntrega(devolucion, entrega);
        await antesDeEntregar(entrega);

        var motivo = $"Entrega por cambio, devolución {devolucion.NumeroDevolucion}";
        await MarcarUnidadesEntregadasAsync(devolucion, entrega.SelectMany(UnidadesElegidas).ToList(), lineasVenta, motivo, usuario);

        // Sin costo informado, la salida toma el costo actual del producto: el mismo que registra una venta.
        await _movimientoStockService.RegistrarSalidasAsync(
            entrega.Select(e => (e.ProductoId, (decimal)e.Renglon.Cantidad!.Value, (string?)devolucion.NumeroDevolucion)).ToList(),
            motivo,
            usuario);
    }

    private async Task<List<EntregaDeCambio>> ResolverEntregaAsync(
        Devolucion devolucion, IReadOnlyList<CambioEntregaRenglon>? seLleva, bool paraEntregar)
    {
        var renglones = devolucion.TipoResolucion switch
        {
            TipoResolucionDevolucion.CambioMismoProducto => await RenglonesDeLoDevueltoAsync(devolucion, seLleva),
            TipoResolucionDevolucion.CambioOtroProducto => await RenglonesEscritosAsync(seLleva ?? []),
            _ => []
        };

        var ids = renglones.Select(r => r.ProductoId).ToList();
        // En seguimiento desde antes de validar, como en una venta: si otra caja mueve ese stock mientras tanto, la salida se rechaza.
        if (paraEntregar)
            await _context.Productos.IgnoreQueryFilters().Where(p => ids.Contains(p.Id)).LoadAsync();

        var productos = await _context.Productos
            .AsNoTracking()
            .IgnoreQueryFilters()
            .Where(p => ids.Contains(p.Id))
            .Select(p => new { p.Id, p.Codigo, p.Nombre, p.StockActual, p.RequiereNumeroSerie })
            .ToDictionaryAsync(p => p.Id);
        var enStock = (await _context.ProductoUnidades
                .AsNoTracking()
                .Where(u => ids.Contains(u.ProductoId) && u.Estado == EstadoUnidad.EnStock && !u.IsDeleted)
                .OrderBy(u => u.Id)
                .Select(u => new { u.ProductoId, u.Id, u.CodigoInternoUnidad, u.NumeroSerie })
                .ToListAsync())
            .ToLookup(u => u.ProductoId);
        // La que el cliente devuelve puede figurar en stock si Mercado Libre ya la reingresó: no es la que se lleva.
        var devueltas = devolucion.Detalles.Select(d => d.ProductoUnidadId).ToHashSet();

        return renglones.Select(r =>
        {
            if (!productos.TryGetValue(r.ProductoId, out var producto))
                return new EntregaDeCambio(r.Renglon, 0, null);

            var unidades = enStock[producto.Id].ToList();
            return new EntregaDeCambio(r.Renglon, producto.Id, new CambioEntregaProducto(
                producto.Codigo,
                producto.Nombre,
                r.Renglon.Cantidad,
                producto.StockActual,
                producto.RequiereNumeroSerie,
                // Mismo criterio que una venta: lo que queda del stock después de las unidades identificadas.
                producto.RequiereNumeroSerie ? 0m : Math.Max(0m, producto.StockActual - unidades.Count),
                unidades.Where(u => !devueltas.Contains(u.Id))
                    .Select(u => new CambioEntregaUnidad(u.Id, u.CodigoInternoUnidad, u.NumeroSerie))
                    .ToList()));
        }).ToList();
    }

    /// <summary>
    /// Cambio por el mismo producto: cuál y cuántos salen de lo devuelto; del formulario solo se toma qué unidades. Incluye los productos dados
    /// de baja, que la devolución no carga: sin stock, el cambio se rechaza en vez de completarse sin entregar nada.
    /// </summary>
    private async Task<List<(CambioEntregaRenglon Renglon, int ProductoId)>> RenglonesDeLoDevueltoAsync(
        Devolucion devolucion, IReadOnlyList<CambioEntregaRenglon>? seLleva) =>
        (await _context.DevolucionDetalles
            .AsNoTracking()
            .IgnoreQueryFilters()
            .Where(d => d.DevolucionId == devolucion.Id && !d.IsDeleted)
            .OrderBy(d => d.Id)
            .Select(d => new { d.ProductoId, d.Producto.Codigo, d.Cantidad })
            .ToListAsync())
        .GroupBy(d => (d.ProductoId, d.Codigo))
        .Select(g => (new CambioEntregaRenglon
        {
            Codigo = g.Key.Codigo,
            Cantidad = g.Sum(d => d.Cantidad),
            Unidades = seLleva?.FirstOrDefault(r => r.Codigo == g.Key.Codigo)?.Unidades ?? []
        }, g.Key.ProductoId))
        .ToList();

    /// <summary>Cambio por otro producto: los renglones cargados, con su producto si el código es de uno activo.</summary>
    private async Task<List<(CambioEntregaRenglon Renglon, int ProductoId)>> RenglonesEscritosAsync(IReadOnlyList<CambioEntregaRenglon> seLleva)
    {
        var escritos = seLleva.Where(r => !string.IsNullOrWhiteSpace(r.Codigo) || r.Cantidad.HasValue).ToList();
        var codigos = escritos.Select(r => r.Codigo?.Trim()).Distinct().ToList();
        var productos = (await _context.Productos
                .AsNoTracking()
                .Where(p => p.Activo && !p.IsDeleted && codigos.Contains(p.Codigo))
                .Select(p => new { p.Id, p.Codigo })
                .ToListAsync())
            .ToDictionary(p => p.Codigo, p => p.Id, StringComparer.OrdinalIgnoreCase);
        return escritos.Select(r => (r, productos.GetValueOrDefault(r.Codigo?.Trim() ?? ""))).ToList();
    }

    private static void ValidarEntrega(Devolucion devolucion, List<EntregaDeCambio> entrega)
    {
        var esOtro = devolucion.TipoResolucion == TipoResolucionDevolucion.CambioOtroProducto;
        if (esOtro && entrega.Count == 0)
            throw new InvalidOperationException("Falta decir qué producto se lleva el cliente.");

        foreach (var (renglon, productoId, producto) in entrega)
        {
            if (string.IsNullOrWhiteSpace(renglon.Codigo))
                throw new InvalidOperationException("Falta decir qué producto se lleva el cliente.");
            if (producto is null)
                throw new InvalidOperationException($"No hay un producto activo con el código «{renglon.Codigo.Trim()}». Buscalo y elegilo de la lista.");
            if (renglon.Cantidad is not > 0)
                throw new InvalidOperationException($"Escribí cuántos se lleva de {producto.Nombre}: un número entero, desde 1.");
            if (esOtro && devolucion.Detalles.Any(d => d.ProductoId == productoId))
                throw new InvalidOperationException($"{producto.Nombre} es lo que el cliente devuelve. Elegí el producto distinto que se lleva.");
            if (entrega.Count(e => e.ProductoId == productoId) > 1)
                throw new InvalidOperationException($"{producto.Nombre} está en dos renglones. Cargalo en uno solo, con la cantidad total.");
            if (producto.Falta is { } falta)
                throw new InvalidOperationException(falta);

            ValidarUnidadesElegidas(renglon, producto);
        }
    }

    /// <summary>Si el producto tiene unidades en stock, hay que decir cuál sale por cada una que se lleva.</summary>
    private static void ValidarUnidadesElegidas(CambioEntregaRenglon renglon, CambioEntregaProducto producto)
    {
        var elegidas = renglon.Unidades.OfType<int>().ToList();
        var conNumero = elegidas.Where(id => id != CambioEntregaRenglon.SinNumero).ToList();
        if (producto.Unidades.Count == 0 && conNumero.Count == 0)
            return;

        if (elegidas.Count != renglon.Cantidad)
            throw new InvalidOperationException(renglon.Cantidad == 1
                ? $"Elegí qué unidad de {producto.Nombre} se lleva."
                : $"Elegí las {renglon.Cantidad} unidades de {producto.Nombre} que se lleva.");
        if (conNumero.Distinct().Count() != conNumero.Count)
            throw new InvalidOperationException($"Elegiste dos veces la misma unidad de {producto.Nombre}.");
        if (conNumero.Except(producto.Unidades.Select(u => u.Id)).Any())
            throw new InvalidOperationException($"Una de las unidades elegidas de {producto.Nombre} ya no está en stock. Elegí otra.");
        if (elegidas.Count - conNumero.Count > producto.SinNumero)
            throw new InvalidOperationException($"De {producto.Nombre} hay {producto.SinNumero:0.##} sin número de unidad. Elegí una unidad de la lista.");
    }

    private static IEnumerable<int> UnidadesElegidas(EntregaDeCambio entrega) =>
        entrega.Renglon.Unidades.OfType<int>().Where(id => id != CambioEntregaRenglon.SinNumero);

    /// <summary>
    /// Las unidades quedan vendidas al cliente. El modelo liga cada unidad vendida a una línea de venta y un cambio no agrega líneas: se usa la
    /// de lo devuelto, que lleva a la venta de origen; el movimiento de la unidad dice que salió por la devolución.
    /// </summary>
    private async Task MarcarUnidadesEntregadasAsync(
        Devolucion devolucion, List<int> unidadIds, ILookup<int, VentaDetalle> lineasVenta, string motivo, string usuario)
    {
        if (unidadIds.Count == 0)
            return;

        var ahora = DateTime.UtcNow;
        foreach (var unidad in await _context.ProductoUnidades.Where(u => unidadIds.Contains(u.Id)).ToListAsync())
        {
            // Otra operación pudo usarla después de validar la entrega.
            if (unidad.Estado != EstadoUnidad.EnStock)
                throw new InvalidOperationException(UnidadYaUsada);

            _context.ProductoUnidadMovimientos.Add(new ProductoUnidadMovimiento
            {
                ProductoUnidadId = unidad.Id,
                EstadoAnterior = unidad.Estado,
                EstadoNuevo = EstadoUnidad.Vendida,
                Motivo = motivo,
                OrigenReferencia = OrigenDeUnidades(devolucion),
                UsuarioResponsable = usuario,
                FechaCambio = ahora
            });
            unidad.Estado = EstadoUnidad.Vendida;
            unidad.ClienteId = devolucion.ClienteId;
            unidad.FechaVenta = ahora;
            unidad.UpdatedAt = ahora;
            unidad.VentaDetalleId = devolucion.Detalles
                .OrderByDescending(d => d.ProductoId == unidad.ProductoId)
                .SelectMany(d => lineasVenta[d.ProductoId].OrderByDescending(l => l.ProductoUnidadId == d.ProductoUnidadId))
                .Select(l => (int?)l.Id)
                .FirstOrDefault();
        }

        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new InvalidOperationException(UnidadYaUsada);
        }
    }
}
