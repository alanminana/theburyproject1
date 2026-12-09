using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Validation;

namespace TheBuryProject.Services.Moneda
{
    public sealed record ValoresProductoUsd(
        decimal Venta, decimal Compra, decimal CostoEnvio, decimal Percepciones, decimal OtrosCostos);

    public sealed record PaginaProductosUsd(
        IReadOnlyList<Producto> Productos, int Total, int Pagina, int TamanoPagina)
    {
        public int TotalPaginas => Math.Max(1, (int)Math.Ceiling(Total / (double)TamanoPagina));
    }

    /// <summary>
    /// Edición directa de las referencias en dólares (solo en modo dolarizado). Los pesos se derivan a la cotización
    /// aplicada; el historial queda igual que en cualquier cambio de precio.
    /// </summary>
    public sealed class ReferenciaPreciosService : IReferenciaPreciosService
    {
        public const int TamanoPagina = 20;
        private const string ModuloAuditoria = "Moneda";

        private readonly AppDbContext _context;
        private readonly ISeguridadAuditoriaService _auditoria;

        public ReferenciaPreciosService(AppDbContext context, ISeguridadAuditoriaService auditoria)
        {
            _context = context;
            _auditoria = auditoria;
        }

        public async Task<PaginaProductosUsd> ListarProductosAsync(
            string? busqueda, int pagina, CancellationToken cancellationToken = default)
        {
            var consulta = _context.Productos.AsNoTracking().Where(p => !p.IsDeleted);
            if (!string.IsNullOrWhiteSpace(busqueda))
            {
                var texto = busqueda.Trim();
                consulta = consulta.Where(p => p.Codigo.Contains(texto) || p.Nombre.Contains(texto));
            }

            var total = await consulta.CountAsync(cancellationToken);
            var totalPaginas = Math.Max(1, (int)Math.Ceiling(total / (double)TamanoPagina));
            pagina = Math.Clamp(pagina, 1, totalPaginas);
            var productos = await consulta.OrderBy(p => p.Nombre).ThenBy(p => p.Id)
                .Skip((pagina - 1) * TamanoPagina).Take(TamanoPagina)
                .ToListAsync(cancellationToken);
            return new PaginaProductosUsd(productos, total, pagina, TamanoPagina);
        }

        public Task<Producto?> ObtenerProductoAsync(int id, CancellationToken cancellationToken = default) =>
            _context.Productos.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id && !p.IsDeleted, cancellationToken);

        public async Task<IReadOnlyList<ProductoPrecioLista>> ObtenerPreciosDeListaAsync(
            int productoId, CancellationToken cancellationToken = default) =>
            await _context.ProductosPrecios.AsNoTracking()
                .Include(p => p.Lista)
                .Where(p => p.ProductoId == productoId && p.EsVigente && !p.IsDeleted && !p.Lista.IsDeleted)
                .OrderBy(p => p.Lista.Nombre)
                .ToListAsync(cancellationToken);

        public async Task<IReadOnlyList<ServicioVentaPrecio>> ObtenerServiciosAsync(CancellationToken cancellationToken = default) =>
            await _context.ServiciosVentaPrecios.AsNoTracking()
                .Where(s => !s.IsDeleted)
                .OrderBy(s => s.Tipo)
                .ToListAsync(cancellationToken);

        public Task<ResultadoOperacionDolar> GuardarProductoAsync(
            int id, ValoresProductoUsd valores, bool puedeEditarCostoEnvio, byte[] rowVersion, string token, string usuario,
            CancellationToken cancellationToken = default) =>
            EnTransaccionAsync(token, async referencia =>
            {
                var importes = new[]
                {
                    valores.Venta, valores.Compra, valores.CostoEnvio, valores.Percepciones, valores.OtrosCostos
                };
                if (Validar(importes, referencia) is { } error)
                    return ResultadoOperacionDolar.Falla(error);

                var producto = await _context.Productos
                    .FirstOrDefaultAsync(p => p.Id == id && !p.IsDeleted, cancellationToken);
                if (producto == null)
                    return ResultadoOperacionDolar.Falla("El producto no existe.");
                _context.Entry(producto).Property(p => p.RowVersion).OriginalValue = rowVersion;

                var envio = Redondear(valores.CostoEnvio);
                if (!puedeEditarCostoEnvio && envio != producto.CostoEnvioUsd)
                    return ResultadoOperacionDolar.Falla("No tenés permiso para cambiar el costo de envío.");

                var compraAnterior = (Ars: producto.PrecioCompra, Usd: producto.PrecioCompraUsd);
                var ventaAnterior = (Ars: producto.PrecioVenta, Usd: producto.PrecioVentaUsd);

                (producto.PrecioVentaUsd, producto.PrecioVenta) = Proyectar(valores.Venta, referencia);
                (producto.PrecioCompraUsd, producto.PrecioCompra) = Proyectar(valores.Compra, referencia);
                (producto.CostoEnvioUsd, producto.CostoEnvio) = Proyectar(valores.CostoEnvio, referencia);
                (producto.PercepcionesCompraUsd, producto.PercepcionesCompra) = Proyectar(valores.Percepciones, referencia);
                (producto.OtrosCostosCompraUsd, producto.OtrosCostosCompra) = Proyectar(valores.OtrosCostos, referencia);

                var cambioVenta = producto.PrecioVentaUsd != ventaAnterior.Usd;
                if (cambioVenta || producto.PrecioCompraUsd != compraAnterior.Usd)
                {
                    var ahora = DateTime.UtcNow;
                    _context.PreciosHistoricos.Add(new PrecioHistorico
                    {
                        ProductoId = producto.Id,
                        PrecioCompraAnterior = compraAnterior.Ars,
                        PrecioCompraNuevo = producto.PrecioCompra,
                        PrecioVentaAnterior = ventaAnterior.Ars,
                        PrecioVentaNuevo = producto.PrecioVenta,
                        PrecioCompraAnteriorUsd = compraAnterior.Usd,
                        PrecioCompraNuevoUsd = producto.PrecioCompraUsd,
                        PrecioVentaAnteriorUsd = ventaAnterior.Usd,
                        PrecioVentaNuevoUsd = producto.PrecioVentaUsd,
                        MotivoCambio = "Edición de precios en dólares",
                        FechaCambio = ahora,
                        UsuarioModificacion = usuario,
                        PuedeRevertirse = true
                    });

                    if (cambioVenta)
                    {
                        _context.CambioPrecioEventos.Add(new CambioPrecioEvento
                        {
                            Fecha = ahora,
                            Usuario = Recortar(usuario, 100),
                            Alcance = "individual",
                            ValorPorcentaje = ventaAnterior.Ars > 0
                                ? Math.Round((producto.PrecioVenta - ventaAnterior.Ars) / ventaAnterior.Ars * 100m, 2)
                                : 0m,
                            Motivo = "Edición de precios en dólares",
                            CantidadProductos = 1,
                            Detalles =
                            [
                                new CambioPrecioDetalle
                                {
                                    ProductoId = producto.Id,
                                    PrecioAnterior = ventaAnterior.Ars,
                                    PrecioNuevo = producto.PrecioVenta,
                                    PrecioAnteriorUsd = ventaAnterior.Usd,
                                    PrecioNuevoUsd = producto.PrecioVentaUsd,
                                    PrecioBaseAnteriorUsd = ventaAnterior.Usd
                                }
                            ]
                        });
                    }
                }

                await _context.SaveChangesAsync(cancellationToken);
                return ResultadoOperacionDolar.Ok($"Precios en dólares de {producto.Codigo} guardados.");
            }, cancellationToken);

        public Task<ResultadoOperacionDolar> GuardarPrecioListaAsync(
            int filaId, decimal precioUsd, decimal costoUsd, byte[] rowVersion, string token, string usuario,
            CancellationToken cancellationToken = default) =>
            EnTransaccionAsync(token, async referencia =>
            {
                if (Validar([precioUsd, costoUsd], referencia) is { } error)
                    return ResultadoOperacionDolar.Falla(error);
                if (precioUsd <= 0m)
                    return ResultadoOperacionDolar.Falla("El precio de lista debe ser mayor que cero.");

                var actual = await _context.ProductosPrecios
                    .FirstOrDefaultAsync(p => p.Id == filaId && p.EsVigente && !p.IsDeleted, cancellationToken);
                if (actual == null || !actual.RowVersion.AsSpan().SequenceEqual(rowVersion))
                    return ResultadoOperacionDolar.Falla("Ese precio de lista cambió. Recargá la página.");

                var ahora = DateTime.UtcNow;
                actual.EsVigente = false;
                actual.VigenciaHasta = ahora;
                // Se cierra antes de insertar: la base admite un solo precio vigente por producto y lista.
                await _context.SaveChangesAsync(cancellationToken);

                var (nuevoPrecioUsd, precio) = Proyectar(precioUsd, referencia);
                var (nuevoCostoUsd, costo) = Proyectar(costoUsd, referencia);
                _context.ProductosPrecios.Add(new ProductoPrecioLista
                {
                    ProductoId = actual.ProductoId,
                    ListaId = actual.ListaId,
                    VigenciaDesde = ahora,
                    Precio = precio,
                    Costo = costo,
                    PrecioUsd = nuevoPrecioUsd,
                    CostoUsd = nuevoCostoUsd,
                    MargenValor = precio - costo,
                    MargenPorcentaje = Margen(precio, costo),
                    EsManual = true,
                    EsVigente = true,
                    CreadoPor = Recortar(usuario, 50),
                    Notas = "Edición de precios en dólares"
                });
                await _context.SaveChangesAsync(cancellationToken);
                return ResultadoOperacionDolar.Ok("Precio de lista en dólares guardado.");
            }, cancellationToken);

        public Task<ResultadoOperacionDolar> GuardarServicioAsync(
            int id, decimal precioUsd, decimal costoUsd, byte[] rowVersion, string token,
            CancellationToken cancellationToken = default) =>
            EnTransaccionAsync(token, async referencia =>
            {
                if (Validar([precioUsd, costoUsd], referencia) is { } error)
                    return ResultadoOperacionDolar.Falla(error);

                var servicio = await _context.ServiciosVentaPrecios
                    .FirstOrDefaultAsync(s => s.Id == id && !s.IsDeleted, cancellationToken);
                if (servicio == null)
                    return ResultadoOperacionDolar.Falla("El servicio no existe.");
                _context.Entry(servicio).Property(s => s.RowVersion).OriginalValue = rowVersion;

                var antes = $"USD {servicio.PrecioUsd} / costo USD {servicio.CostoUsd}";
                (servicio.PrecioUsd, servicio.Precio) = Proyectar(precioUsd, referencia);
                (servicio.CostoUsd, servicio.Costo) = Proyectar(costoUsd, referencia);
                _auditoria.AgregarEvento(ModuloAuditoria, "PrecioServicioUsd", servicio.Tipo.ToString(),
                    $"Antes: {antes}. Después: USD {servicio.PrecioUsd} / costo USD {servicio.CostoUsd}.");

                await _context.SaveChangesAsync(cancellationToken);
                return ResultadoOperacionDolar.Ok("Precio del servicio en dólares guardado.");
            }, cancellationToken);

        private async Task<ResultadoOperacionDolar> EnTransaccionAsync(
            string token, Func<ReferenciaMonetaria, Task<ResultadoOperacionDolar>> operacion,
            CancellationToken cancellationToken)
        {
            try
            {
                await using var transaccion = await _context.Database.BeginTransactionAsync(cancellationToken);
                var referencia = await ReferenciaMonetaria.BloquearYLeerAsync(_context, cancellationToken);
                if (!referencia.Dolarizado)
                    return ResultadoOperacionDolar.Falla("Los precios en dólares solo se editan con la dolarización activa.");
                if (!string.Equals(token, referencia.Token, StringComparison.Ordinal))
                    return ResultadoOperacionDolar.Falla(
                        "La cotización aplicada cambió desde que abriste la pantalla. Revisá los importes y volvé a guardar.");

                var resultado = await operacion(referencia);
                if (resultado.Exitoso)
                    await transaccion.CommitAsync(cancellationToken);
                else
                    _context.ChangeTracker.Clear();
                return resultado;
            }
            catch (MonedaOcupadaException ex)
            {
                return ResultadoOperacionDolar.Falla(ex.Message);
            }
            catch (DbUpdateException)
            {
                // Incluye el conflicto de concurrencia (RowVersion) y el índice de precio vigente.
                _context.ChangeTracker.Clear();
                return ResultadoOperacionDolar.Falla("El registro cambió mientras lo editabas. Recargá la página.");
            }
        }

        private static string? Validar(IEnumerable<decimal> importes, ReferenciaMonetaria referencia)
        {
            foreach (var usd in importes)
            {
                if (usd < 0m)
                    return "Un precio o costo en dólares no puede ser negativo.";
                if (decimal.Round(usd, ConversionPrecios.DecimalesUsd) != usd)
                    return "Los importes en dólares admiten hasta 8 decimales.";
                if (usd > MontoArgentinoAttribute.Maximo / referencia.Compra!.Value)
                    return $"El equivalente en pesos supera el máximo de $ {MontoArgentinoAttribute.Maximo:N0}.";
                if (usd > 0m && ConversionPrecios.APesos(usd, referencia.Compra.Value) == 0m)
                    return "El importe es tan chico que equivale a $ 0.";
            }

            return null;
        }

        private static decimal Redondear(decimal usd) =>
            decimal.Round(usd, ConversionPrecios.DecimalesUsd, MidpointRounding.AwayFromZero);

        private static (decimal? Usd, decimal Pesos) Proyectar(decimal usd, ReferenciaMonetaria referencia) =>
            (Redondear(usd), ConversionPrecios.APesos(Redondear(usd), referencia.Compra!.Value));

        private static decimal Margen(decimal precio, decimal costo) =>
            costo > 0 ? Math.Clamp(Math.Round((precio - costo) / costo * 100m, 2), -999.99m, 999.99m) : 0m;

        private static string Recortar(string texto, int maximo) => texto.Length <= maximo ? texto : texto[..maximo];
    }
}
