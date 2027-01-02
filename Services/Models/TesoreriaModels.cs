using TheBuryProject.Models.Enums;

namespace TheBuryProject.Services.Models
{
    /// <summary>
    /// «Pagos hechos» (tanda 7 de Proveedores, P-22): qué lista pedir. El período se completa como el del resumen
    /// (<see cref="Interfaces.ITesoreriaService.ObtenerResumenAsync"/>): sin fechas, del primero del mes al día comercial de hoy.
    /// </summary>
    public sealed class PagosHechosFiltro
    {
        public DateTime? Desde { get; set; }
        public DateTime? Hasta { get; set; }

        /// <summary>La cuenta de pago (origen de fondos): su id, <see cref="SinCuenta"/> para los pagos sin cuenta, o null para todas.</summary>
        public int? Cuenta { get; set; }

        /// <summary>Parte del nombre del proveedor, de la referencia o el número del pago o del adelanto.</summary>
        public string? Busqueda { get; set; }

        public int Pagina { get; set; } = 1;
        public int TamanoPagina { get; set; } = 25;

        /// <summary>El valor de <see cref="Cuenta"/> que pide los pagos sin cuenta (anteriores a las cuentas de pago).</summary>
        public const int SinCuenta = 0;
    }

    /// <summary>Un pago o un adelanto a un proveedor del período, anulado o no.</summary>
    public sealed class PagoHechoItem
    {
        /// <summary>Cómo se llaman, en el resumen y en la lista, los pagos anteriores a las cuentas de pago (sin cuenta).</summary>
        public const string NombreSinCuenta = "Sin cuenta (pagos anteriores)";

        public bool EsAdelanto { get; set; }
        public int Id { get; set; }
        public DateTime Fecha { get; set; }
        public int ProveedorId { get; set; }
        public string ProveedorNombre { get; set; } = string.Empty;
        /// <summary>Null solo en pagos anteriores a las cuentas de pago.</summary>
        public int? OrigenFondosId { get; set; }
        public string? CuentaNombre { get; set; }
        public MedioPagoProveedor Medio { get; set; }
        public string? Referencia { get; set; }
        public decimal Monto { get; set; }
        /// <summary>Se lista marcado y no suma (el mismo criterio que el resumen).</summary>
        public bool Anulado { get; set; }
    }

    /// <summary>Una página de «Pagos hechos» y lo que suma todo lo que coincide (sin los anulados), no solo la página.</summary>
    public sealed class PagosHechosPagina
    {
        public DateTime Desde { get; set; }
        public DateTime Hasta { get; set; }
        public List<PagoHechoItem> Items { get; set; } = new();
        /// <summary>Todo lo que coincide, anulados incluidos.</summary>
        public int Total { get; set; }
        /// <summary>Lo que coincide sin los anulados: con una cuenta y sin búsqueda, es el total de esa cuenta en el resumen.</summary>
        public decimal Suma { get; set; }
        public int Anulados { get; set; }
        public int Pagina { get; set; } = 1;
        public int TamanoPagina { get; set; } = 25;
        public int TotalPaginas => TamanoPagina <= 0 ? 1 : Math.Max(1, (int)Math.Ceiling(Total / (double)TamanoPagina));
    }
}
