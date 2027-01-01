using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Models;

namespace TheBuryProject.Services
{
    /// <summary>
    /// Lecturas del formulario del comprobante (tanda 5 de Proveedores): el proveedor con su CUIT para el título, el aviso de factura
    /// repetida (B-3) y el panel de la orden de compra (S-05). Solo leen: el alta, sus validaciones y la unicidad por texto
    /// (AC-03-1) siguen en <see cref="RegistrarComprobanteAsync"/> sin cambios.
    /// </summary>
    public partial class CuentaPorPagarService
    {
        /// <summary>Cuántos comprobantes parecidos se avisan como máximo.</summary>
        public const int MaximoComprobantesParecidos = 3;

        private static readonly Regex TramoDeDigitos = new(@"\d+", RegexOptions.Compiled | RegexOptions.CultureInvariant);

        /// <summary>
        /// B-3: los dígitos significativos de un número de comprobante, por tramo y sin ceros a la izquierda, unidos con guion. Las
        /// letras, los espacios y los guiones no cuentan: «A-0001-00001234», «a 1 1234» y «A-1-1234» dan «1-1234». Sin dígitos, vacío.
        /// </summary>
        public static string DigitosSignificativos(string? numero)
        {
            if (string.IsNullOrWhiteSpace(numero))
                return string.Empty;
            var tramos = TramoDeDigitos.Matches(numero)
                .Select(m => m.Value.TrimStart('0'))
                .Select(t => t.Length == 0 ? "0" : t);
            return string.Join("-", tramos);
        }

        public async Task<ProveedorDelComprobante?> ObtenerProveedorDelComprobanteAsync(int proveedorId) =>
            await _context.Proveedores.AsNoTracking().Where(p => p.Id == proveedorId && !p.IsDeleted)
                .Select(p => new ProveedorDelComprobante(p.Id, p.RazonSocial, p.Cuit, p.Activo)).FirstOrDefaultAsync();

        /// <summary>
        /// B-3: los comprobantes vigentes (no anulados, el mismo criterio que la unicidad) del proveedor y del tipo cuyo número tiene los
        /// mismos dígitos significativos que <paramref name="numero"/>, del más nuevo al más viejo. Es para avisar, no bloquea nada. La
        /// base acota por el último tramo (todo número parecido lo contiene tal cual) y la comparación exacta se hace acá.
        /// </summary>
        public async Task<List<ComprobanteParecido>> BuscarComprobantesParecidosAsync(int proveedorId, TipoComprobanteProveedor tipo, string? numero)
        {
            var clave = DigitosSignificativos(numero);
            if (clave.Length == 0 || proveedorId <= 0 || !Enum.IsDefined(tipo))
                return new List<ComprobanteParecido>();

            var ultimoTramo = clave[(clave.LastIndexOf('-') + 1)..];
            var candidatos = await _context.ComprobantesProveedor.AsNoTracking()
                .Where(c => c.ProveedorId == proveedorId && c.Tipo == tipo && c.Estado != EstadoComprobanteProveedor.Anulado
                    && c.NumeroComprobante.Contains(ultimoTramo))
                .OrderByDescending(c => c.FechaEmision).ThenByDescending(c => c.Id)
                .Select(c => new { c.Id, c.NumeroComprobante, c.FechaEmision, c.ImporteTotal })
                .ToListAsync();

            return candidatos
                .Where(c => DigitosSignificativos(c.NumeroComprobante) == clave)
                .Take(MaximoComprobantesParecidos)
                .Select(c => new ComprobanteParecido(c.Id, c.NumeroComprobante, c.FechaEmision, c.ImporteTotal))
                .ToList();
        }

        /// <summary>
        /// S-05: la orden de compra pedida y, después, las otras órdenes del mismo proveedor a las que todavía se les puede cargar la
        /// factura (ni borrador ni cancelada, sin una factura vigente). Cada una con su total, el IVA incluido y lo recibido (unidades e
        /// importe). Vacía si la orden no existe. El importe recibido se calcula como el total de la orden: precio con IVA por cantidad
        /// recibida, con el descuento de la orden prorrateado por línea; con todo recibido es el total.
        /// </summary>
        public async Task<List<OrdenParaFacturar>> ObtenerOrdenesParaFacturarAsync(int ordenCompraId)
        {
            var proveedorId = await ObtenerProveedorDeOrdenCompraAsync(ordenCompraId);
            if (proveedorId is null)
                return new List<OrdenParaFacturar>();

            var ordenes = await _context.OrdenesCompra.AsNoTracking()
                .Where(o => o.ProveedorId == proveedorId && !o.IsDeleted
                    && (o.Id == ordenCompraId
                        || (o.Estado != EstadoOrdenCompra.Borrador && o.Estado != EstadoOrdenCompra.Cancelada
                            && !_context.ComprobantesProveedor.Any(c => c.OrdenCompraId == o.Id && c.Tipo == TipoComprobanteProveedor.Factura
                                && c.Estado != EstadoComprobanteProveedor.Anulado))))
                .OrderByDescending(o => o.FechaEmision).ThenByDescending(o => o.Id)
                .Select(o => new { o.Id, o.Numero, o.ProveedorId, o.Subtotal, o.Total, o.Iva })
                .ToListAsync();

            var ids = ordenes.Select(o => o.Id).ToList();
            // SQLite no suma decimales: las líneas se traen y se suman acá.
            var lineas = (await _context.OrdenCompraDetalles.AsNoTracking()
                    .Where(d => ids.Contains(d.OrdenCompraId) && !d.IsDeleted)
                    .Select(d => new { d.OrdenCompraId, d.Cantidad, d.CantidadRecibida, d.PrecioUnitario })
                    .ToListAsync())
                .ToLookup(d => d.OrdenCompraId);
            var conFactura = await _context.ComprobantesProveedor.AsNoTracking()
                .Where(c => c.OrdenCompraId == ordenCompraId && c.Tipo == TipoComprobanteProveedor.Factura
                    && c.Estado != EstadoComprobanteProveedor.Anulado)
                .AnyAsync();

            return ordenes
                .OrderBy(o => o.Id == ordenCompraId ? 0 : 1)
                .Select(o =>
                {
                    var detalle = lineas[o.Id].ToList();
                    var pedidas = detalle.Sum(d => d.Cantidad);
                    var recibidas = detalle.Sum(d => Math.Min(d.CantidadRecibida, d.Cantidad));
                    var factor = o.Subtotal > 0 ? o.Total / o.Subtotal : 0m;
                    var todoRecibido = detalle.Count > 0 && detalle.All(d => d.CantidadRecibida >= d.Cantidad);
                    var importeRecibido = todoRecibido
                        ? o.Total
                        : detalle.Sum(d => Math.Round(Math.Min(d.CantidadRecibida, d.Cantidad) * d.PrecioUnitario * factor, 2,
                            MidpointRounding.AwayFromZero));
                    return new OrdenParaFacturar(o.Id, o.Numero, o.ProveedorId, o.Total, o.Iva, pedidas, recibidas, importeRecibido,
                        o.Id == ordenCompraId && conFactura);
                })
                .ToList();
        }
    }
}

namespace TheBuryProject.Services.Models
{
    /// <summary>El proveedor del comprobante: el nombre y el CUIT del título, y si está inactivo (igual se le cargan facturas).</summary>
    public sealed record ProveedorDelComprobante(int Id, string Nombre, string? Cuit, bool Activo);

    /// <summary>B-3: un comprobante vigente del mismo proveedor y tipo con los mismos dígitos significativos.</summary>
    public sealed record ComprobanteParecido(int Id, string NumeroComprobante, DateTime FechaEmision, decimal ImporteTotal);

    /// <summary>
    /// S-05: una orden de compra a la que se le carga la factura, con lo que muestra el panel del comprobante. <see cref="Neto"/> es
    /// el total menos el IVA incluido (lo que completa «Usar los importes de la orden»). <see cref="TieneFactura"/>: ya tiene una
    /// factura vigente (solo se informa para la orden pedida; las otras se listan si no tienen).
    /// </summary>
    public sealed record OrdenParaFacturar(int Id, string Numero, int ProveedorId, decimal Total, decimal Iva, int UnidadesPedidas,
        int UnidadesRecibidas, decimal ImporteRecibido, bool TieneFactura)
    {
        public decimal Neto => Total - Iva;
    }
}
