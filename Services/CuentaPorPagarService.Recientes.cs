using Microsoft.EntityFrameworkCore;
using TheBuryProject.Services.Models;

namespace TheBuryProject.Services
{
    /// <summary>
    /// B-1 (P-40): lecturas para avisar, al abrir un formulario de dinero, que hace poco se registró una operación igual. La
    /// idempotencia por clave cubre el doble clic y el reenvío de la misma página; esto cubre el caso que no cubre: volver a abrir
    /// el formulario (otra clave) y cargar lo mismo. Solo informan, no bloquean nada. Una consulta acotada por operación, sin N+1.
    /// La ventana se mide por la fecha de alta del registro (<c>CreatedAt</c>, UTC), no por la fecha que se le puso al pago.
    /// </summary>
    public partial class CuentaPorPagarService
    {
        /// <summary>Cuánto tiempo después de registrada una operación se avisa al abrir otra igual.</summary>
        public static readonly TimeSpan VentanaOperacionReciente = TimeSpan.FromMinutes(15);

        /// <summary>
        /// El pago o el anticipo no anulado más reciente del proveedor registrado dentro de <see cref="VentanaOperacionReciente"/>;
        /// null si no hay ninguno. Los dos son dinero que sale hacia el proveedor: el aviso de «Registrar pago» y el de «Registrar
        /// anticipo» miran los dos.
        /// </summary>
        public async Task<OperacionRecienteCxp?> ObtenerEgresoRecienteAsync(int proveedorId)
        {
            var desde = _reloj.AhoraUtc - VentanaOperacionReciente;
            var pago = await _context.PagosProveedor.AsNoTracking()
                .Where(p => p.ProveedorId == proveedorId && !p.Anulado && !p.IsDeleted && p.CreatedAt >= desde)
                .OrderByDescending(p => p.CreatedAt).ThenByDescending(p => p.Id)
                .Select(p => new { p.Id, p.Monto, p.CreatedAt, p.CreatedBy })
                .FirstOrDefaultAsync();
            var anticipo = await _context.AnticiposProveedor.AsNoTracking()
                .Where(a => a.ProveedorId == proveedorId && !a.Anulado && !a.IsDeleted && a.CreatedAt >= desde)
                .OrderByDescending(a => a.CreatedAt).ThenByDescending(a => a.Id)
                .Select(a => new { a.Id, a.Monto, a.CreatedAt, a.CreatedBy })
                .FirstOrDefaultAsync();

            if (pago is not null && (anticipo is null || pago.CreatedAt >= anticipo.CreatedAt))
                return Reciente(TipoOperacionRecienteCxp.Pago, pago.Id, pago.Monto, pago.CreatedAt, pago.CreatedBy, Array.Empty<string>());
            return anticipo is null
                ? null
                : Reciente(TipoOperacionRecienteCxp.Anticipo, anticipo.Id, anticipo.Monto, anticipo.CreatedAt, anticipo.CreatedBy, Array.Empty<string>());
        }

        /// <summary>
        /// La última aplicación no anulada de un anticipo dentro de <see cref="VentanaOperacionReciente"/>, con todas las facturas de
        /// ese mismo envío (las filas de un envío comparten la clave del formulario); null si no hay.
        /// </summary>
        public async Task<OperacionRecienteCxp?> ObtenerAplicacionRecienteDeAnticipoAsync(int anticipoId)
        {
            var desde = _reloj.AhoraUtc - VentanaOperacionReciente;
            var filas = await _context.AnticipoAplicaciones.AsNoTracking()
                .Where(a => a.AnticipoProveedorId == anticipoId && !a.Anulada && !a.IsDeleted && a.CreatedAt >= desde)
                .OrderByDescending(a => a.CreatedAt).ThenByDescending(a => a.Id)
                .Select(a => new FilaAplicacion(a.Id, a.Monto, a.CreatedAt, a.CreatedBy, a.ClaveIdempotencia, a.Comprobante.NumeroComprobante))
                .ToListAsync();
            return Envio(TipoOperacionRecienteCxp.AplicacionAnticipo, anticipoId, filas);
        }

        /// <summary>Lo mismo que <see cref="ObtenerAplicacionRecienteDeAnticipoAsync"/>, para una nota de crédito.</summary>
        public async Task<OperacionRecienteCxp?> ObtenerAplicacionRecienteDeNotaCreditoAsync(int notaCreditoId)
        {
            var desde = _reloj.AhoraUtc - VentanaOperacionReciente;
            var filas = await _context.ImputacionesNotaCredito.AsNoTracking()
                .Where(i => i.NotaCreditoId == notaCreditoId && !i.Anulada && !i.IsDeleted && i.CreatedAt >= desde)
                .OrderByDescending(i => i.CreatedAt).ThenByDescending(i => i.Id)
                .Select(i => new FilaAplicacion(i.Id, i.Monto, i.CreatedAt, i.CreatedBy, i.ClaveIdempotencia, i.Comprobante.NumeroComprobante))
                .ToListAsync();
            return Envio(TipoOperacionRecienteCxp.AplicacionNotaCredito, notaCreditoId, filas);
        }

        private sealed record FilaAplicacion(int Id, decimal Monto, DateTime CreatedAt, string? CreatedBy, string? Clave, string Numero);

        /// <summary>
        /// El último envío: la fila más nueva y las que comparten su clave; los comprobantes, en el orden en que se cargaron. Los montos
        /// se suman en memoria (SQLite no suma decimales).
        /// </summary>
        private OperacionRecienteCxp? Envio(TipoOperacionRecienteCxp tipo, int id, List<FilaAplicacion> filas)
        {
            if (filas.Count == 0)
                return null;
            var ultima = filas[0];
            var envio = ultima.Clave is null ? new List<FilaAplicacion> { ultima } : filas.Where(f => f.Clave == ultima.Clave).ToList();
            return Reciente(tipo, id, envio.Sum(f => f.Monto), ultima.CreatedAt, ultima.CreatedBy,
                envio.OrderBy(f => f.Id).Select(f => f.Numero).Distinct().ToList());
        }

        private OperacionRecienteCxp Reciente(
            TipoOperacionRecienteCxp tipo, int id, decimal monto, DateTime creadoUtc, string? creadoPor, IReadOnlyList<string> comprobantes)
        {
            var minutos = (int)Math.Max(0, Math.Floor((_reloj.AhoraUtc - creadoUtc).TotalMinutes));
            return new OperacionRecienteCxp(tipo, id, monto, minutos, creadoPor, comprobantes);
        }
    }
}

namespace TheBuryProject.Services.Models
{
    /// <summary>Qué se registró hace poco (B-1): define el texto y el destino del enlace del aviso.</summary>
    public enum TipoOperacionRecienteCxp
    {
        Pago = 1,
        Anticipo = 2,
        AplicacionAnticipo = 3,
        AplicacionNotaCredito = 4
    }

    /// <summary>
    /// B-1 (P-40): una operación de dinero registrada hace poco. <see cref="Id"/> es el registro al que lleva el enlace: el pago, el
    /// anticipo (también para sus aplicaciones) o la nota de crédito. <see cref="Minutos"/>: minutos enteros desde el alta.
    /// <see cref="Comprobantes"/>: los números de las facturas de una aplicación (vacío en pagos y anticipos).
    /// </summary>
    public sealed record OperacionRecienteCxp(
        TipoOperacionRecienteCxp Tipo, int Id, decimal Monto, int Minutos, string? CreadoPor, IReadOnlyList<string> Comprobantes);
}
