using System.Data;
using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;

namespace TheBuryProject.Services
{
    // Tanda 7 de Proveedores: las lecturas de la cuenta corriente, del pago y del adelanto viven en este archivo (S-12: período,
    // páginas, saldo anterior y los datos para imprimir).
    public partial class CuentaPorPagarService
    {
        public async Task<PagoProveedorItem?> ObtenerPagoAsync(int pagoId)
        {
            var p = await _context.PagosProveedor.AsNoTracking()
                .Include(x => x.Proveedor).Include(x => x.Cheque).Include(x => x.OrigenFondos)
                .FirstOrDefaultAsync(x => x.Id == pagoId);
            if (p is null)
                return null;

            // La orden de pago impresa lleva el CUIT y la dirección del proveedor (P-27).
            var item = await ToPagoItemAsync(p);
            item.ProveedorCuit = CuitParaImprimir(p.Proveedor.Cuit);
            item.ProveedorDireccion = DireccionEnUnRenglon(p.Proveedor.Direccion, p.Proveedor.Ciudad, p.Proveedor.Provincia, p.Proveedor.CodigoPostal);
            return item;
        }

        /// <summary>
        /// El saldo corrido sale de todos los movimientos del proveedor en orden: el saldo anterior al período y el inicial de cada página
        /// son el saldo corrido del movimiento de antes, con la misma regla que el saldo de hoy (S-12). Los movimientos se arman en memoria,
        /// con solo las columnas que hacen falta: son los de un proveedor (decenas o cientos por año), el orden y las anulaciones (que van en
        /// la fecha en que se anularon) se deciden acá, y una suma en la base no serviría en SQLite, que no suma decimales.
        /// </summary>
        public async Task<EstadoCuentaProveedor?> ObtenerEstadoCuentaAsync(int proveedorId, ConsultaEstadoCuenta? consulta = null)
        {
            var proveedor = await _context.Proveedores.AsNoTracking()
                .Where(p => p.Id == proveedorId)
                .Select(p => new { p.Id, p.RazonSocial, p.Cuit, p.Direccion, p.Ciudad, p.Provincia, p.CodigoPostal })
                .FirstOrDefaultAsync();
            if (proveedor is null)
                return null;

            var comprobantes = await _context.ComprobantesProveedor.AsNoTracking()
                .Where(c => c.ProveedorId == proveedorId)
                .Select(c => new { c.Id, c.Tipo, c.NumeroComprobante, c.FechaEmision, c.ImporteTotal, c.SaldoPendiente, c.Estado, c.FechaAnulacion })
                .ToListAsync();
            var pagos = await _context.PagosProveedor.AsNoTracking()
                .Where(p => p.ProveedorId == proveedorId)
                .Select(p => new { p.Id, p.Fecha, p.Medio, p.Referencia, p.Monto, p.Anulado, p.FechaAnulacion })
                .ToListAsync();
            var anticipos = await _context.AnticiposProveedor.AsNoTracking()
                .Where(a => a.ProveedorId == proveedorId)
                .Select(a => new { a.Id, a.Fecha, a.Medio, a.Referencia, a.Monto, a.Anulado, a.FechaAnulacion })
                .ToListAsync();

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
                        Fecha = DiaDeLaAnulacion(c.FechaAnulacion, c.FechaEmision),
                        Tipo = TipoMovimientoCuentaPorPagar.AnulacionComprobante,
                        Descripcion = $"Anulación de {NombreTipo(c.Tipo).ToLowerInvariant()} {c.NumeroComprobante}",
                        Debe = esNc ? c.ImporteTotal : 0m,
                        Haber = esNc ? 0m : c.ImporteTotal,
                        ComprobanteId = c.Id
                    });
                }
            }

            // P-22: el pago y el adelanto se nombran por su número («Pago n.º 12»); cómo se pagaron va debajo.
            foreach (var p in pagos)
            {
                movimientos.Add(new MovimientoCuentaPorPagar
                {
                    Fecha = p.Fecha,
                    Tipo = TipoMovimientoCuentaPorPagar.Pago,
                    Descripcion = CuentaPorPagarUiHelper.NumeroPago(p.Id),
                    Detalle = ComoSePago(p.Medio, p.Referencia),
                    Haber = p.Monto,
                    PagoId = p.Id
                });
                if (p.Anulado)
                {
                    movimientos.Add(new MovimientoCuentaPorPagar
                    {
                        Fecha = DiaDeLaAnulacion(p.FechaAnulacion, p.Fecha),
                        Tipo = TipoMovimientoCuentaPorPagar.AnulacionPago,
                        Descripcion = "Anulación del " + EnMinuscula(CuentaPorPagarUiHelper.NumeroPago(p.Id)),
                        Detalle = NombreMedio(p.Medio),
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
                    Descripcion = CuentaPorPagarUiHelper.NumeroAdelanto(a.Id),
                    Detalle = ComoSePago(a.Medio, a.Referencia),
                    Haber = a.Monto,
                    AnticipoId = a.Id
                });
                if (a.Anulado)
                {
                    movimientos.Add(new MovimientoCuentaPorPagar
                    {
                        Fecha = DiaDeLaAnulacion(a.FechaAnulacion, a.Fecha),
                        Tipo = TipoMovimientoCuentaPorPagar.AnulacionAnticipo,
                        Descripcion = "Anulación del " + EnMinuscula(CuentaPorPagarUiHelper.NumeroAdelanto(a.Id)),
                        Detalle = NombreMedio(a.Medio),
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
            var estado = new EstadoCuentaProveedor
            {
                ProveedorId = proveedor.Id,
                ProveedorNombre = proveedor.RazonSocial,
                ProveedorCuit = proveedor.Cuit,
                ProveedorDireccion = DireccionEnUnRenglon(proveedor.Direccion, proveedor.Ciudad, proveedor.Provincia, proveedor.CodigoPostal),
                Movimientos = ordenados,
                SaldoNeto = corrido,
                SaldoComprobantes = vigentes.Where(c => c.Tipo != TipoComprobanteProveedor.NotaCredito).Sum(c => c.SaldoPendiente),
                NotasCreditoSinAplicar = vigentes.Where(c => c.Tipo == TipoComprobanteProveedor.NotaCredito).Sum(c => c.SaldoPendiente),
                AnticiposSinAplicar = await CalcularAnticiposSinAplicarAsync(proveedorId),
                TieneMovimientos = ordenados.Count > 0,
                SaldoFinalPeriodo = corrido,
                MovimientosEnPeriodo = ordenados.Count,
                PrimerMovimientoPagina = ordenados.Count > 0 ? 1 : 0
            };
            if (consulta is not null)
                RecortarAlPeriodo(estado, ordenados, consulta);
            return estado;
        }

        public async Task<AnticipoProveedorItem?> ObtenerAnticipoAsync(int anticipoId)
        {
            var a = await _context.AnticiposProveedor.AsNoTracking()
                .Include(x => x.Proveedor).Include(x => x.OrigenFondos).Include(x => x.Cheque)
                .FirstOrDefaultAsync(x => x.Id == anticipoId);
            return a is null ? null : (await ToAnticipoItemsAsync(new[] { a })).Single();
        }

        /// <summary>
        /// Deja en <paramref name="estado"/> los movimientos del período y de la página pedidos. Como la lista está ordenada por fecha, lo
        /// anterior al período es su principio y lo posterior su final: el período es un tramo seguido y cada saldo es el corrido de la fila
        /// de antes. Las páginas se cortan desde el final, para que la última (la de entrada) tenga los movimientos más recientes completos;
        /// una página fuera de rango se lleva a la primera o a la última (STANDARD §9).
        /// </summary>
        private static void RecortarAlPeriodo(EstadoCuentaProveedor estado, List<MovimientoCuentaPorPagar> ordenados, ConsultaEstadoCuenta consulta)
        {
            var desde = consulta.Desde?.Date;
            var hasta = consulta.Hasta?.Date;

            var inicio = 0;
            while (inicio < ordenados.Count && desde.HasValue && ordenados[inicio].Fecha.Date < desde.Value)
                inicio++;
            var fin = inicio;
            while (fin < ordenados.Count && (!hasta.HasValue || ordenados[fin].Fecha.Date <= hasta.Value))
                fin++;

            var saldoAnterior = inicio == 0 ? 0m : ordenados[inicio - 1].SaldoCorrido;
            var periodo = ordenados.GetRange(inicio, fin - inicio);
            var tamano = consulta.TamanoPagina > 0 ? consulta.TamanoPagina : Math.Max(1, periodo.Count);
            var totalPaginas = Math.Max(1, (periodo.Count + tamano - 1) / tamano);
            var pagina = Math.Clamp(consulta.Pagina ?? totalPaginas, 1, totalPaginas);
            var despues = periodo.Count - (totalPaginas - pagina) * tamano;
            var primera = Math.Max(0, despues - tamano);
            var filas = periodo.GetRange(primera, despues - primera);

            estado.Desde = desde;
            estado.Hasta = hasta;
            estado.SaldoAnterior = saldoAnterior;
            estado.SaldoInicialPagina = primera == 0 ? saldoAnterior : periodo[primera - 1].SaldoCorrido;
            estado.SaldoFinalPeriodo = periodo.Count == 0 ? saldoAnterior : periodo[^1].SaldoCorrido;
            estado.Pagina = pagina;
            estado.TotalPaginas = totalPaginas;
            estado.MovimientosEnPeriodo = periodo.Count;
            estado.PrimerMovimientoPagina = filas.Count == 0 ? 0 : primera + 1;
            estado.Movimientos = filas;
        }

        // La anulación se guarda en UTC (_reloj.AhoraUtc) y las demás fechas son días comerciales. Con el día UTC, lo que se anula
        // el 31/12 a las 22 quedaba en el 01/01: fuera del período «Del 01/12 al 31/12» y dentro del saldo anterior del año siguiente.
        private DateTime DiaDeLaAnulacion(DateTime? anulacionUtc, DateTime respaldo) =>
            anulacionUtc is { } utc
                ? TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), _reloj.ZonaComercial).Date
                : respaldo.Date;

        private static string ComoSePago(MedioPagoProveedor medio, string? referencia) =>
            NombreMedio(medio) + (string.IsNullOrWhiteSpace(referencia) ? "" : $" ({referencia})");

        private static string EnMinuscula(string texto) =>
            texto.Length == 0 ? texto : char.ToLowerInvariant(texto[0]) + texto[1..];

        // Lo mismo que imprime la orden de compra (OrdenCompraController.DatosDelProveedorParaImprimir, OC-19): con el CUIT provisional de
        // la importación, «pendiente»; la dirección, en un renglón.
        private static string? CuitParaImprimir(string? cuit) =>
            string.IsNullOrWhiteSpace(cuit) ? null : ValoresProvisionales.CuitParaMostrar(cuit);

        private static string? DireccionEnUnRenglon(params string?[] partes)
        {
            var direccion = string.Join(", ", partes.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p!.Trim()));
            return direccion.Length == 0 ? null : direccion;
        }
    }
}
