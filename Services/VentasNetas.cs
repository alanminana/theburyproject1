using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;

namespace TheBuryProject.Services
{
    /// <summary>
    /// H10 (decisiones D3 y D5 de docs/iva-recargos-verificacion.md): fuente única de las devoluciones que restan de las
    /// ventas en Reportes y Dashboard, y de la base neta (sin IVA) de la ganancia. Fórmulas y casos borde en
    /// docs/reportes-ganancia-devoluciones.md. No modifica registros: solo lee.
    /// </summary>
    internal static class VentasNetas
    {
        /// <summary>P-02 / C13: desde esta versión fiscal de la venta la devolución se imputa a su fecha de aprobación.</summary>
        private const int VersionConFechaDeAprobacion = CriterioFiscalRegistry.VersionDosRedondeoComercial;

        /// <summary>
        /// Devoluciones que cuentan: Aprobada (genera la nota de crédito o el reintegro) y Completada (stock/caja
        /// procesados). Pendiente, En revisión, Rechazada y Cancelada no restan. Un mismo registro no se cuenta dos veces:
        /// pasa de Aprobada a Completada sin duplicarse.
        /// </summary>
        public static readonly EstadoDevolucion[] EstadosDevolucionQueRestan =
        {
            EstadoDevolucion.Aprobada,
            EstadoDevolucion.Completada
        };

        /// <summary>Misma definición de venta comercial que los reportes y el Dashboard.</summary>
        public static readonly EstadoVenta[] EstadosVentaComerciales =
        {
            EstadoVenta.Confirmada,
            EstadoVenta.Facturada,
            EstadoVenta.Entregada
        };

        /// <summary>
        /// Ventas que cuentan en Reportes y Dashboard (única definición): comerciales y no eliminadas, sin importar si el
        /// cliente fue dado de baja (H-24: el histórico y sus importes se conservan). Las devoluciones restan solo de estas ventas.
        /// </summary>
        public static IQueryable<Venta> Comerciales(this IQueryable<Venta> ventas) =>
            ventas.Where(v => !v.IsDeleted &&
                              EstadosVentaComerciales.Contains(v.Estado));

        /// <summary>
        /// Ticket promedio del período (única definición para Dashboard y Reportes): (ventas brutas del período − devoluciones
        /// de ESAS mismas ventas) ÷ cantidad de ventas del período; sin ventas, 0. Las devoluciones que se pasan ya vienen
        /// acotadas por fecha de devolución dentro del período; las de ventas de otros períodos no deforman el ticket.
        /// No es un criterio fiscal: usa el total cobrado (con IVA), igual que «Ventas del mes».
        /// </summary>
        public static decimal CalcularTicketPromedio(
            decimal ventasBrutas, int cantidadVentas, IEnumerable<DevolucionNeta> devolucionesDelPeriodo, IReadOnlySet<int> ventaIdsDelPeriodo)
        {
            if (cantidadVentas <= 0) return 0m;
            var devueltoDeEstasVentas = devolucionesDelPeriodo.Where(d => ventaIdsDelPeriodo.Contains(d.VentaId)).Sum(d => d.Bruto);
            return (ventasBrutas - devueltoDeEstasVentas) / cantidadVentas;
        }

        /// <summary>
        /// P-02 / C13: fecha de efecto de una devolución ya cargada en memoria (misma definición que la de las consultas de
        /// <see cref="ObtenerDevolucionesAsync"/>): con V2 en la venta original y devolución aprobada es <c>FechaAprobacion</c>
        /// (emisión de la NC); en cualquier otro caso, <c>FechaDevolucion</c>. Requiere la <c>Venta</c> cargada; sin ella (null)
        /// se conserva <c>FechaDevolucion</c>.
        /// </summary>
        public static DateTime FechaDeEfecto(Devolucion devolucion) =>
            devolucion.Venta?.CriterioFiscalVersion >= VersionConFechaDeAprobacion && devolucion.FechaAprobacion != null
                ? devolucion.FechaAprobacion.Value
                : devolucion.FechaDevolucion;

        /// <summary>
        /// Una devolución valuada: <see cref="Bruto"/> = lo realmente cobrado por lo devuelto (con IVA, incluida su parte del
        /// recargo/descuento del medio de pago; es <c>Devolucion.TotalDevolucion</c>), <see cref="Neto"/> = esa misma
        /// porción sin IVA y <see cref="Costo"/> = costo de la venta original de las unidades devueltas.
        /// </summary>
        public sealed record DevolucionNeta(
            int DevolucionId, int VentaId, DateTime Fecha, decimal Bruto, decimal Neto, decimal Costo,
            decimal NetoSinCosto = 0m);

        /// <summary>
        /// D-09: una línea sin costo congelado (unitario y total en cero) es una línea «sin costo registrado». No se le
        /// estima ninguno con el costo actual del producto: se identifica y queda fuera de la ganancia.
        /// </summary>
        public static bool TieneCostoRegistrado(decimal costoTotal, decimal costoUnitario) =>
            costoTotal > 0m || costoUnitario > 0m;

        /// <summary>
        /// Devoluciones que restan cuya FECHA DE EFECTO cae en [<paramref name="desde"/>, <paramref name="hastaExclusivo"/>),
        /// de ventas comerciales vigentes (una venta cancelada no suma, así que su devolución tampoco resta).
        /// P-02 / C13: con criterio fiscal V2 en la venta original la fecha de efecto es la de la APROBACIÓN (<c>FechaAprobacion</c>,
        /// el mismo instante en que se emite la nota de crédito o se decide el reintegro): una devolución dada de alta el 30/09 y
        /// aprobada el 02/10 resta en octubre y nunca modifica a posteriori un período ya informado. Con V1 (operaciones previas a
        /// la puesta en marcha de V2, o V2 no vigente) y sin fecha de aprobación se conserva <c>FechaDevolucion</c>, así que ningún
        /// período histórico se reimputa. Nunca se imputa al mes de la venta original.
        /// <paramref name="ventaIds"/> restringe a las ventas que pasaron los filtros del reporte (cliente, vendedor, medio de pago…).
        /// </summary>
        public static async Task<List<DevolucionNeta>> ObtenerDevolucionesAsync(
            AppDbContext context, DateTime desde, DateTime? hastaExclusivo, IQueryable<int>? ventaIds = null)
        {
            var query = context.Devoluciones
                .AsNoTracking()
                .Where(d => !d.IsDeleted &&
                            EstadosDevolucionQueRestan.Contains(d.Estado) &&
                            (d.Venta.CriterioFiscalVersion >= VersionConFechaDeAprobacion && d.FechaAprobacion != null ? d.FechaAprobacion.Value : d.FechaDevolucion) >= desde &&
                            context.Ventas.Comerciales().Any(v => v.Id == d.VentaId));

            if (hastaExclusivo.HasValue)
                query = query.Where(d => (d.Venta.CriterioFiscalVersion >= VersionConFechaDeAprobacion && d.FechaAprobacion != null ? d.FechaAprobacion.Value : d.FechaDevolucion) < hastaExclusivo.Value);

            if (ventaIds != null)
                query = query.Where(d => ventaIds.Contains(d.VentaId));

            var devoluciones = await query
                .Select(d => new
                {
                    d.Id,
                    d.VentaId,
                    Fecha = (d.Venta.CriterioFiscalVersion >= VersionConFechaDeAprobacion && d.FechaAprobacion != null ? d.FechaAprobacion.Value : d.FechaDevolucion),
                    d.TotalDevolucion,
                    Detalles = d.Detalles
                        .Where(x => !x.IsDeleted)
                        .Select(x => new { x.ProductoId, x.Cantidad, x.Subtotal })
                        .ToList()
                })
                .ToListAsync();

            if (devoluciones.Count == 0)
                return new List<DevolucionNeta>();

            var ventaIdsConDevolucion = devoluciones.Select(d => d.VentaId).Distinct().ToList();
            var lineas = await context.VentaDetalles
                .AsNoTracking()
                .Where(vd => !vd.IsDeleted && ventaIdsConDevolucion.Contains(vd.VentaId))
                .Select(vd => new LineaVenta(
                    vd.VentaId, vd.ProductoId, vd.Cantidad, vd.PorcentajeIVA, vd.SubtotalFinal, vd.SubtotalFinalNeto,
                    vd.CostoTotalAlMomento, vd.CostoUnitarioAlMomento))
                .ToListAsync();
            var lineasPorVentaProducto = lineas
                .GroupBy(l => (l.VentaId, l.ProductoId))
                .ToDictionary(g => g.Key, g => g.ToList());

            // Fallback si la devolución no trae detalles (no debería ocurrir): proporción neto/bruto de toda la venta.
            var ventas = await context.Ventas
                .AsNoTracking()
                .Where(v => ventaIdsConDevolucion.Contains(v.Id))
                .Select(v => new { v.Id, v.Total, v.IVA, v.CriterioFiscalVersion, v.AlicuotaServiciosSnapshot })
                .ToDictionaryAsync(v => v.Id);

            // El recargo de débito se excluye del ingreso de la venta (ver CalcularIngresoNeto): su parte proporcional
            // también debe excluirse de lo devuelto, para que devolver todo deje la ganancia en cero.
            var recargosDebito = (await context.DatosTarjeta
                    .AsNoTracking()
                    .Where(dt => !dt.IsDeleted && dt.TipoTarjeta == TipoTarjeta.Debito && dt.RecargoAplicado > 0m &&
                                 ventaIdsConDevolucion.Contains(dt.VentaId))
                    .Select(dt => new { dt.VentaId, Recargo = dt.RecargoAplicado!.Value })
                    .ToListAsync())
                .GroupBy(x => x.VentaId)
                .ToDictionary(g => g.Key, g => g.Max(x => x.Recargo));

            var resultado = new List<DevolucionNeta>(devoluciones.Count);
            foreach (var d in devoluciones)
            {
                decimal neto = 0m, costo = 0m, netoSinCosto = 0m;
                foreach (var det in d.Detalles)
                {
                    lineasPorVentaProducto.TryGetValue((d.VentaId, det.ProductoId), out var lineasProducto);
                    var netoDetalle = NetoDeImporte(det.Subtotal, lineasProducto);
                    neto += netoDetalle;
                    netoSinCosto += Math.Round(
                        netoDetalle * ProporcionSinCosto(lineasProducto), 2, MidpointRounding.AwayFromZero);
                    costo += CostoDeDevolucion(
                        (lineasProducto ?? [])
                            .Select(l => (l.Cantidad, l.CostoTotalAlMomento, l.CostoUnitarioAlMomento)).ToList(),
                        det.Cantidad).Total;
                }

                if (d.Detalles.Count == 0 && ventas.TryGetValue(d.VentaId, out var venta) && venta.Total > 0m)
                    neto = Math.Round(d.TotalDevolucion * Math.Max(0m, venta.Total - Math.Max(0m, venta.IVA)) / venta.Total, 2, MidpointRounding.AwayFromZero);

                var netoDeLineas = neto;

                if (recargosDebito.TryGetValue(d.VentaId, out var recargo))
                {
                    var lineasVenta = lineas.Where(l => l.VentaId == d.VentaId).ToList();
                    var base_ = lineasVenta.Sum(l => l.SubtotalFinal) + recargo;
                    var fraccion = base_ > 0m ? Math.Min(1m, d.TotalDevolucion / base_) : 0m;
                    // P-02 / P5: el reparto del recargo usa el criterio fiscal de la venta original.
                    var criterioVenta = ventas.TryGetValue(d.VentaId, out var ventaDev)
                        ? CriterioFiscalRegistry.Resolver(ventaDev.CriterioFiscalVersion, ventaDev.AlicuotaServiciosSnapshot)
                        : CriterioFiscalRegistry.Resolver(CriterioFiscalRegistry.VersionInicial);
                    var netoRecargo = criterioVenta
                        .Repartir(lineasVenta.Select(l => (l.PorcentajeIVA, l.SubtotalFinal)), recargo)
                        .Sum(p => p.Neto);
                    if (netoRecargo <= 0m) netoRecargo = recargo;
                    neto -= Math.Round(netoRecargo * fraccion, 2, MidpointRounding.AwayFromZero);
                }

                // El ajuste del recargo se reparte en la misma proporción entre lo que tiene costo y lo que no.
                if (netoSinCosto != 0m && netoDeLineas != 0m && neto != netoDeLineas)
                    netoSinCosto = Math.Round(neto * netoSinCosto / netoDeLineas, 2, MidpointRounding.AwayFromZero);

                resultado.Add(new DevolucionNeta(d.Id, d.VentaId, d.Fecha, d.TotalDevolucion, neto, costo, netoSinCosto));
            }

            return resultado;
        }

        /// <summary>
        /// Ingreso neto sin IVA de una venta, sin el recargo de débito (que se informa aparte): <c>Total - IVA - neto del
        /// recargo de débito</c>. Incluye envío y armados (servicios) y el ajuste (recargo/descuento) de los demás medios de
        /// pago, igual que antes de H10 pero sin IVA. Con IVA no persistido (venta legacy) el neto es el total.
        /// </summary>
        public static decimal CalcularIngresoNeto(Venta venta, decimal recargoDebitoAplicado, IEnumerable<VentaDetalle> detallesValidos)
        {
            var neto = Math.Max(0m, venta.Total - Math.Max(0m, venta.IVA));
            if (recargoDebitoAplicado <= 0m)
                return neto;

            var netoRecargo = CriterioFiscalRegistry.Resolver(venta)
                .Repartir(detallesValidos.Select(d => (d.PorcentajeIVA, d.SubtotalFinal > 0m ? d.SubtotalFinal : d.Subtotal)), recargoDebitoAplicado)
                .Sum(p => p.Neto);
            if (netoRecargo <= 0m)
                netoRecargo = recargoDebitoAplicado;
            return neto - netoRecargo;
        }

        /// <summary>Neto (sin IVA) de una línea ya valuada: <c>SubtotalFinalNeto</c> o, sin snapshot, bruto / (1 + alícuota).</summary>
        public static decimal NetoDeLinea(VentaDetalle detalle)
        {
            if (detalle.SubtotalFinalNeto > 0m)
                return detalle.SubtotalFinalNeto;
            var bruto = detalle.SubtotalFinal > 0m ? detalle.SubtotalFinal : detalle.Subtotal;
            return SinIva(bruto, detalle.PorcentajeIVA);
        }

        /// <summary>
        /// Ingreso neto de algunas líneas de la venta, incluida su parte del recargo o descuento del medio de pago, que la
        /// venta discrimina solo en la cabecera. Se reparte como al guardar la venta: por alícuota y por importe, con el
        /// criterio fiscal de la venta (en V2 un descuento no alcanza a los servicios). El recargo de débito queda fuera,
        /// igual que en <see cref="CalcularIngresoNeto"/>.
        /// </summary>
        public static decimal IngresoNetoDeLineas(
            Venta venta, decimal recargoDebitoAplicado,
            IReadOnlyCollection<VentaDetalle> todas, IReadOnlyCollection<VentaDetalle> seleccion)
        {
            static decimal Bruto(VentaDetalle d) => d.SubtotalFinal > 0m ? d.SubtotalFinal : d.Subtotal;

            var netoDeLineas = seleccion.Sum(NetoDeLinea);
            var envio = venta.Envio is { IsDeleted: false, IncluidoEnTotal: true } e ? e.CostoEnvio ?? 0m : 0m;
            var servicios = todas.Sum(d => d.ArmadoSubtotal) + envio;
            var ajuste = venta.Total - recargoDebitoAplicado - todas.Sum(Bruto) - servicios;
            if (Math.Abs(ajuste) < 0.005m)
                return netoDeLineas;

            var criterio = CriterioFiscalRegistry.Resolver(venta);
            var bases = todas.Select(d => (d.PorcentajeIVA, Bruto: Bruto(d))).ToList();
            if (servicios > 0m && !(ajuste < 0m && criterio.DescuentoDeMedioSoloSobreProductos))
                bases.Add((criterio.AlicuotaServicios, servicios));

            var parte = criterio.Repartir(bases, Math.Abs(ajuste)).Sum(p =>
            {
                var baseDeLaAlicuota = bases.Where(b => b.PorcentajeIVA == p.Porcentaje).Sum(b => b.Bruto);
                return baseDeLaAlicuota > 0m
                    ? p.Neto * seleccion.Where(d => d.PorcentajeIVA == p.Porcentaje).Sum(Bruto) / baseDeLaAlicuota
                    : 0m;
            });

            return Math.Round(netoDeLineas + Math.Sign(ajuste) * parte, 2, MidpointRounding.AwayFromZero);
        }

        /// <summary>
        /// Costo de lo devuelto de un producto. La devolución no dice de qué línea salió cada unidad, así que el costo
        /// REGISTRADO se reparte entre todas las unidades vendidas; las líneas sin costo registrado no suman costo y no se
        /// les estima ninguno. Es el único criterio de la rentabilidad y del kardex.
        /// </summary>
        public sealed record CostoDevuelto(decimal Unitario, decimal Total, OrigenCostoDevuelto Origen)
        {
            public MovimientoStockCostoLinea ComoLineaDeMovimiento(int productoId, decimal cantidad, string? referencia) =>
                new(productoId, cantidad, referencia,
                    Math.Round(Unitario, 2, MidpointRounding.AwayFromZero),
                    Origen == OrigenCostoDevuelto.Parcial
                        ? MovimientoStockCostoLinea.FuenteCostoParcial
                        : MovimientoStockCostoLinea.FuenteSnapshotDeVenta,
                    Math.Round(Total, 2, MidpointRounding.AwayFromZero));
        }

        public enum OrigenCostoDevuelto
        {
            Registrado,
            Parcial,
            SinRegistro
        }

        public static CostoDevuelto CostoDeDevolucion(IEnumerable<VentaDetalle> lineasProducto, decimal cantidad) =>
            CostoDeDevolucion(
                lineasProducto.Select(d => (d.Cantidad, d.CostoTotalAlMomento, d.CostoUnitarioAlMomento)).ToList(),
                cantidad);

        private static CostoDevuelto CostoDeDevolucion(
            IReadOnlyCollection<(int Cantidad, decimal Total, decimal Unitario)> lineas, decimal cantidad)
        {
            var unidades = lineas.Sum(l => l.Cantidad);
            var conCosto = lineas.Count(l => TieneCostoRegistrado(l.Total, l.Unitario));
            if (unidades <= 0 || conCosto == 0)
                return new CostoDevuelto(0m, 0m, OrigenCostoDevuelto.SinRegistro);

            var registrado = lineas.Sum(l => l.Total > 0m ? l.Total : l.Unitario * l.Cantidad);
            return new CostoDevuelto(
                registrado / unidades, registrado * cantidad / unidades,
                conCosto == lineas.Count ? OrigenCostoDevuelto.Registrado : OrigenCostoDevuelto.Parcial);
        }

        public static decimal SinIva(decimal bruto, decimal porcentajeIva) =>
            porcentajeIva > 0m
                ? Math.Round(bruto / (1m + porcentajeIva / 100m), 2, MidpointRounding.AwayFromZero)
                : bruto;

        private sealed record LineaVenta(
            int VentaId, int ProductoId, int Cantidad, decimal PorcentajeIVA, decimal SubtotalFinal, decimal SubtotalFinalNeto,
            decimal CostoTotalAlMomento, decimal CostoUnitarioAlMomento);

        /// <summary>
        /// Parte de lo devuelto de un producto que corresponde a líneas sin costo registrado (por importe vendido). La
        /// devolución no dice de qué línea salió cada unidad, así que se reparte igual que el costo promedio.
        /// </summary>
        private static decimal ProporcionSinCosto(List<LineaVenta>? lineasProducto)
        {
            if (lineasProducto == null || lineasProducto.Count == 0)
                return 0m;

            var sin = lineasProducto.Where(l => !TieneCostoRegistrado(l.CostoTotalAlMomento, l.CostoUnitarioAlMomento)).ToList();
            if (sin.Count == 0)
                return 0m;

            var total = lineasProducto.Sum(l => l.SubtotalFinal);
            return total > 0m
                ? sin.Sum(l => l.SubtotalFinal) / total
                : (decimal)sin.Sum(l => l.Cantidad) / Math.Max(1, lineasProducto.Sum(l => l.Cantidad));
        }

        /// <summary>Neto de un importe devuelto con la proporción neto/bruto de las líneas de ese producto en la venta original.</summary>
        private static decimal NetoDeImporte(decimal importe, List<LineaVenta>? lineasProducto)
        {
            if (lineasProducto == null || lineasProducto.Count == 0)
                return importe;

            var bruto = lineasProducto.Sum(l => l.SubtotalFinal);
            var neto = lineasProducto.Sum(l => l.SubtotalFinalNeto);
            if (bruto > 0m && neto > 0m)
                return Math.Round(importe * neto / bruto, 2, MidpointRounding.AwayFromZero);

            return SinIva(importe, lineasProducto[0].PorcentajeIVA);
        }
    }
}
