using System.Data;
using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;

namespace TheBuryProject.Services
{
    // Tanda 7 de Proveedores: las lecturas de la cuenta corriente, del pago y del adelanto viven en este archivo (S-12: período,
    // páginas, saldo anterior y los datos para imprimir). Movidas sin cambios desde CuentaPorPagarService.cs y .Anticipos.cs.
    public partial class CuentaPorPagarService
    {
        public async Task<PagoProveedorItem?> ObtenerPagoAsync(int pagoId)
        {
            var p = await _context.PagosProveedor.AsNoTracking()
                .Include(x => x.Proveedor).Include(x => x.Cheque).Include(x => x.OrigenFondos)
                .FirstOrDefaultAsync(x => x.Id == pagoId);
            return p is null ? null : await ToPagoItemAsync(p);
        }

        public async Task<EstadoCuentaProveedor?> ObtenerEstadoCuentaAsync(int proveedorId)
        {
            var proveedor = await _context.Proveedores.AsNoTracking().FirstOrDefaultAsync(p => p.Id == proveedorId);
            if (proveedor is null)
                return null;

            var comprobantes = await _context.ComprobantesProveedor.AsNoTracking()
                .Where(c => c.ProveedorId == proveedorId).ToListAsync();
            var pagos = await _context.PagosProveedor.AsNoTracking()
                .Where(p => p.ProveedorId == proveedorId).ToListAsync();

            var anticipos = await _context.AnticiposProveedor.AsNoTracking()
                .Where(a => a.ProveedorId == proveedorId).ToListAsync();

            var movimientos = new List<MovimientoCuentaPorPagar>();
            foreach (var c in comprobantes)
            {
                var esNc = c.Tipo == TipoComprobanteProveedor.NotaCredito;
                movimientos.Add(new MovimientoCuentaPorPagar
                {
                    Fecha = c.FechaEmision,
                    Tipo = c.Tipo switch
                    {
                        TipoComprobanteProveedor.NotaCredito => TipoMovimientoCuentaPorPagar.NotaCredito,
                        TipoComprobanteProveedor.NotaDebito => TipoMovimientoCuentaPorPagar.NotaDebito,
                        _ => TipoMovimientoCuentaPorPagar.Factura
                    },
                    Descripcion = $"{NombreTipo(c.Tipo)} {c.NumeroComprobante}",
                    Debe = esNc ? 0m : c.ImporteTotal,
                    Haber = esNc ? c.ImporteTotal : 0m,
                    ComprobanteId = c.Id
                });
                if (c.Estado == EstadoComprobanteProveedor.Anulado)
                {
                    movimientos.Add(new MovimientoCuentaPorPagar
                    {
                        Fecha = (c.FechaAnulacion ?? c.FechaEmision).Date,
                        Tipo = TipoMovimientoCuentaPorPagar.AnulacionComprobante,
                        Descripcion = $"Anulación de {NombreTipo(c.Tipo).ToLowerInvariant()} {c.NumeroComprobante}",
                        Debe = esNc ? c.ImporteTotal : 0m,
                        Haber = esNc ? 0m : c.ImporteTotal,
                        ComprobanteId = c.Id
                    });
                }
            }
            foreach (var p in pagos)
            {
                movimientos.Add(new MovimientoCuentaPorPagar
                {
                    Fecha = p.Fecha,
                    Tipo = TipoMovimientoCuentaPorPagar.Pago,
                    Descripcion = $"Pago {NombreMedio(p.Medio)}" + (string.IsNullOrWhiteSpace(p.Referencia) ? "" : $" ({p.Referencia})"),
                    Haber = p.Monto,
                    PagoId = p.Id
                });
                if (p.Anulado)
                {
                    movimientos.Add(new MovimientoCuentaPorPagar
                    {
                        Fecha = (p.FechaAnulacion ?? p.Fecha).Date,
                        Tipo = TipoMovimientoCuentaPorPagar.AnulacionPago,
                        Descripcion = $"Anulación de pago {NombreMedio(p.Medio)}",
                        Debe = p.Monto,
                        PagoId = p.Id
                    });
                }
            }

            foreach (var a in anticipos)
            {
                movimientos.Add(new MovimientoCuentaPorPagar
                {
                    Fecha = a.Fecha,
                    Tipo = TipoMovimientoCuentaPorPagar.Anticipo,
                    Descripcion = $"Anticipo {NombreMedio(a.Medio)}" + (string.IsNullOrWhiteSpace(a.Referencia) ? "" : $" ({a.Referencia})"),
                    Haber = a.Monto,
                    AnticipoId = a.Id
                });
                if (a.Anulado)
                {
                    movimientos.Add(new MovimientoCuentaPorPagar
                    {
                        Fecha = (a.FechaAnulacion ?? a.Fecha).Date,
                        Tipo = TipoMovimientoCuentaPorPagar.AnulacionAnticipo,
                        Descripcion = $"Anulación de anticipo {NombreMedio(a.Medio)}",
                        Debe = a.Monto,
                        AnticipoId = a.Id
                    });
                }
            }

            // Orden cronológico estable; las anulaciones van después de lo que anulan en el mismo día.
            var ordenados = movimientos
                .OrderBy(m => m.Fecha)
                .ThenBy(m => m.Tipo is TipoMovimientoCuentaPorPagar.AnulacionPago or TipoMovimientoCuentaPorPagar.AnulacionComprobante or TipoMovimientoCuentaPorPagar.AnulacionAnticipo ? 1 : 0)
                .ThenBy(m => m.ComprobanteId ?? int.MaxValue).ThenBy(m => m.PagoId ?? int.MaxValue).ThenBy(m => m.AnticipoId ?? int.MaxValue)
                .ToList();
            var corrido = 0m;
            foreach (var m in ordenados)
            {
                corrido += m.Debe - m.Haber;
                m.SaldoCorrido = corrido;
            }

            var vigentes = comprobantes.Where(c => c.Estado != EstadoComprobanteProveedor.Anulado).ToList();
            return new EstadoCuentaProveedor
            {
                ProveedorId = proveedor.Id,
                ProveedorNombre = proveedor.RazonSocial,
                ProveedorCuit = proveedor.Cuit,
                Movimientos = ordenados,
                SaldoNeto = corrido,
                SaldoComprobantes = vigentes.Where(c => c.Tipo != TipoComprobanteProveedor.NotaCredito).Sum(c => c.SaldoPendiente),
                NotasCreditoSinAplicar = vigentes.Where(c => c.Tipo == TipoComprobanteProveedor.NotaCredito).Sum(c => c.SaldoPendiente),
                AnticiposSinAplicar = await CalcularAnticiposSinAplicarAsync(proveedorId)
            };
        }

        public async Task<AnticipoProveedorItem?> ObtenerAnticipoAsync(int anticipoId)
        {
            var a = await _context.AnticiposProveedor.AsNoTracking()
                .Include(x => x.Proveedor).Include(x => x.OrigenFondos).Include(x => x.Cheque)
                .FirstOrDefaultAsync(x => x.Id == anticipoId);
            return a is null ? null : (await ToAnticipoItemsAsync(new[] { a })).Single();
        }
    }
}
