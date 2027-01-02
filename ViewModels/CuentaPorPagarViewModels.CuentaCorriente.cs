using TheBuryProject.Services.Models;

namespace TheBuryProject.ViewModels
{
    /// <summary>S-12: qué movimientos muestra la cuenta corriente. Sin elegir, los últimos 3 meses.</summary>
    public enum PeriodoCuentaCorriente
    {
        TresMeses = 0,
        EsteAnio = 1,
        Todo = 2,
        /// <summary>Desde y Hasta escritos por la persona.</summary>
        Otro = 3
    }

    // Tanda 7 de Proveedores (S-12): lo que la pantalla de la cuenta corriente suma (período, páginas) va en este archivo.
    public partial class EstadoCuentaViewModel
    {
        /// <summary>Movimientos por página: el estado de cuenta de un proveedor rara vez pasa de 50 en 3 meses.</summary>
        public const int MovimientosPorPagina = 50;

        public PeriodoCuentaCorriente Periodo { get; set; }

        /// <summary>El período entero en una sola página: para imprimirlo completo.</summary>
        public bool EnUnaPagina { get; set; }

        /// <summary>El día comercial de hoy, para decir «a hoy» y para el pie del papel.</summary>
        public DateTime Hoy { get; set; }

        /// <summary>Notas de crédito vigentes con saldo sin usar (las mismas que resta «Le debés»).</summary>
        public List<ComprobanteProveedorItem> NotasCreditoAFavor { get; set; } = new();

        /// <summary>Adelantos vigentes con saldo sin usar (las mismas que resta «Le debés»).</summary>
        public List<AnticipoProveedorItem> AdelantosAFavor { get; set; } = new();

        /// <summary>
        /// El período pedido en la dirección: <paramref name="desde"/> o <paramref name="hasta"/> escritos valen más que un botón; si
        /// vienen al revés se dan vuelta. «anio» es desde el 1 de enero y «todo», sin límites; cualquier otra cosa, los últimos 3 meses
        /// hasta el último movimiento (también los fechados después de hoy: así la última fila da el saldo de hoy).
        /// </summary>
        public static (PeriodoCuentaCorriente Periodo, DateTime? Desde, DateTime? Hasta) ResolverPeriodo(
            string? periodo, DateTime? desde, DateTime? hasta, DateTime hoy)
        {
            if (desde.HasValue || hasta.HasValue)
            {
                var (d, h) = (desde?.Date, hasta?.Date);
                return d > h ? (PeriodoCuentaCorriente.Otro, h, d) : (PeriodoCuentaCorriente.Otro, d, h);
            }

            return periodo switch
            {
                ValorEsteAnio => (PeriodoCuentaCorriente.EsteAnio, new DateTime(hoy.Year, 1, 1), null),
                ValorTodo => (PeriodoCuentaCorriente.Todo, null, null),
                _ => (PeriodoCuentaCorriente.TresMeses, hoy.Date.AddMonths(-3), null)
            };
        }

        public const string ValorEsteAnio = "anio";
        public const string ValorTodo = "todo";

        /// <summary>El valor de «periodo» en la dirección (null: el de siempre, los últimos 3 meses; «Otro» va con desde y hasta).</summary>
        public string? ValorPeriodo => Periodo switch
        {
            PeriodoCuentaCorriente.EsteAnio => ValorEsteAnio,
            PeriodoCuentaCorriente.Todo => ValorTodo,
            _ => null
        };

        /// <summary>Qué período se ve, en palabras: «Desde el 01/10/2026», «Del 01/10/2026 al 31/12/2026», «Todos los movimientos».</summary>
        public string TextoPeriodo
        {
            get
            {
                var (desde, hasta) = (Cuenta.Desde, Cuenta.Hasta);
                if (desde is null && hasta is null)
                    return "Todos los movimientos";
                if (hasta is null)
                    return "Desde el " + Helpers.CuentaPorPagarUiHelper.Fecha(desde);
                if (desde is null)
                    return "Hasta el " + Helpers.CuentaPorPagarUiHelper.Fecha(hasta);
                return "Del " + Helpers.CuentaPorPagarUiHelper.Fecha(desde) + " al " + Helpers.CuentaPorPagarUiHelper.Fecha(hasta);
            }
        }

        /// <summary>Hay algo a favor para listar en «A favor sin usar».</summary>
        public bool HayAFavor => NotasCreditoAFavor.Count > 0 || AdelantosAFavor.Count > 0;

        /// <summary>«Usar en facturas» solo con cuentasporpagar.pay y alguna factura con saldo en qué usarlo.</summary>
        public bool PuedeUsarAFavor => PuedeRegistrarPagos && Deuda.FacturasSinPagarCantidad > 0;
    }
}
