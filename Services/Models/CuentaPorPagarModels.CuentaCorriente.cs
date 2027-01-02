using TheBuryProject.Models.Enums;

namespace TheBuryProject.Services.Models
{
    /// <summary>
    /// Tanda 7 de Proveedores (S-12): qué parte de la cuenta corriente se pide. <paramref name="Desde"/> y <paramref name="Hasta"/> son
    /// días comerciales, los dos incluidos; sin <paramref name="Desde"/> empieza en el primer movimiento y sin <paramref name="Hasta"/>
    /// llega al último (también los fechados después de hoy). <paramref name="TamanoPagina"/> 0 o menos: el período en una sola página.
    /// Las páginas van en orden de fecha y se cortan desde el final: la última tiene los movimientos más recientes, completa, y la primera
    /// lo que sobra. Sin <paramref name="Pagina"/>, la última: al entrar se ve lo más reciente, terminando en el saldo de hoy.
    /// </summary>
    public sealed record ConsultaEstadoCuenta(DateTime? Desde = null, DateTime? Hasta = null, int? Pagina = null, int TamanoPagina = 50);

    // Tanda 7 de Proveedores (S-12): lo que la cuenta corriente, el pago y el adelanto suman para el período, las páginas, el saldo
    // anterior y la impresión va en este archivo (un solo escritor en la tanda). Las propiedades de siempre siguen en
    // CuentaPorPagarModels.cs.
    public partial class EstadoCuentaProveedor
    {
        /// <summary>Calle, ciudad, provincia y código postal en un renglón, para el papel. Null si no tiene ninguno.</summary>
        public string? ProveedorDireccion { get; set; }

        /// <summary>El período pedido (null en los dos: todos los movimientos).</summary>
        public DateTime? Desde { get; set; }
        public DateTime? Hasta { get; set; }

        /// <summary>El saldo antes del primer movimiento del período: el saldo corrido del último movimiento anterior (0 si no hay).</summary>
        public decimal SaldoAnterior { get; set; }

        /// <summary>El saldo antes del primer movimiento de esta página: el saldo anterior en la primera, el último de la anterior en las demás.</summary>
        public decimal SaldoInicialPagina { get; set; }

        /// <summary>El saldo después del último movimiento del período. Sin «hasta», es el saldo de hoy (<see cref="SaldoNeto"/>).</summary>
        public decimal SaldoFinalPeriodo { get; set; }

        public int Pagina { get; set; } = 1;
        public int TotalPaginas { get; set; } = 1;

        /// <summary>Cuántos movimientos tiene el período (todas sus páginas).</summary>
        public int MovimientosEnPeriodo { get; set; }

        /// <summary>El lugar del primer movimiento de la página dentro del período, contando desde 1 (0 si el período no tiene).</summary>
        public int PrimerMovimientoPagina { get; set; }

        /// <summary>Si el proveedor tiene algún movimiento, en cualquier fecha (un período vacío no es un proveedor sin movimientos).</summary>
        public bool TieneMovimientos { get; set; }
    }

    public partial class MovimientoCuentaPorPagar
    {
        /// <summary>Cómo se pagó y la referencia («por transferencia (TR-55)»), para el pago y el adelanto; null en los comprobantes.</summary>
        public string? Detalle { get; set; }
    }

    public partial class PagoProveedorItem
    {
        /// <summary>CUIT para mostrar (con el provisional de la importación, «pendiente»), para imprimir la orden de pago.</summary>
        public string? ProveedorCuit { get; set; }

        /// <summary>Dirección del proveedor en un renglón, para imprimir la orden de pago.</summary>
        public string? ProveedorDireccion { get; set; }
    }

    public partial class AnticipoProveedorItem
    {
    }
}
