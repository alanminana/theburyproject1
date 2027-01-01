using TheBuryProject.Models.Enums;

namespace TheBuryProject.ViewModels
{
    /// <summary>
    /// Un comprobante vigente de Cuentas por pagar (ni anulado ni borrado) vinculado a una orden de compra
    /// (<c>ComprobanteProveedor.OrdenCompraId</c>). Lo lee <c>IOrdenCompraService.ObtenerComprobantesAsync</c>: la ficha y el listado de la
    /// orden muestran su factura, lo que se debe y si falta cargarla (S-05 de Proveedores). No cambia nada de Cuentas por pagar.
    /// </summary>
    public sealed record ComprobanteDeOrdenCompra(
        int Id,
        int OrdenCompraId,
        int ProveedorId,
        TipoComprobanteProveedor Tipo,
        string Numero,
        DateTime FechaEmision,
        decimal ImporteTotal,
        decimal SaldoPendiente,
        EstadoComprobanteProveedor Estado);

    /// <summary>
    /// Lo que la orden ya tiene en Cuentas por pagar. Solo se arma para quien ve Cuentas por pagar (<c>cuentasporpagar.view</c>); sin ese
    /// permiso la ficha dice «Lo carga Administración» y no muestra importes ni acciones.
    /// </summary>
    public sealed class FacturacionOrdenCompra
    {
        public FacturacionOrdenCompra(IEnumerable<ComprobanteDeOrdenCompra> comprobantes)
        {
            Comprobantes = comprobantes.OrderBy(c => c.FechaEmision).ThenBy(c => c.Id).ToList();
            // Una nota de crédito resta de lo facturado; su saldo es lo que queda por aplicar, no una deuda.
            Facturado = Comprobantes.Sum(c => c.Tipo == TipoComprobanteProveedor.NotaCredito ? -c.ImporteTotal : c.ImporteTotal);
            Saldo = Comprobantes.Where(c => c.Tipo != TipoComprobanteProveedor.NotaCredito).Sum(c => c.SaldoPendiente);
            APagar = Comprobantes.FirstOrDefault(c => c.Tipo != TipoComprobanteProveedor.NotaCredito && c.SaldoPendiente > 0);
        }

        public static FacturacionOrdenCompra Vacia { get; } = new([]);

        public IReadOnlyList<ComprobanteDeOrdenCompra> Comprobantes { get; }

        public bool TieneComprobante => Comprobantes.Count > 0;

        /// <summary>Lo que suman sus comprobantes: facturas y notas de débito, menos notas de crédito.</summary>
        public decimal Facturado { get; }

        /// <summary>Lo que falta pagar de sus facturas y notas de débito.</summary>
        public decimal Saldo { get; }

        /// <summary>El primero que tiene saldo: el que abre «Pagar» (la pantalla de pago deja sumar los demás del proveedor).</summary>
        public ComprobanteDeOrdenCompra? APagar { get; }

        /// <summary>Tiene comprobante y no se debe nada.</summary>
        public bool Pagada => TieneComprobante && Saldo <= 0m;
    }

    /// <summary>El CUIT y la dirección del proveedor que lleva la orden impresa (OC-19). Null en lo que no tiene cargado.</summary>
    public sealed record ProveedorImpresionOrden(string? Cuit, string? Direccion);

    /// <summary>
    /// Lo que dibuja el parcial del recorrido de la ficha (Views/OrdenCompra/_OcFichaRecorrido.cshtml). Los enlaces del paso se ofrecen
    /// solo cuando no son ya la acción principal de la ficha.
    /// </summary>
    public sealed record OcFichaRecorridoVista(
        RecorridoOrdenCompra Recorrido,
        FacturacionOrdenCompra? Facturacion,
        int OrdenId,
        string Numero,
        string Aqui,
        bool CargarFactura,
        bool Pagar);

    /// <summary>Cómo está cada paso del recorrido de la orden. Se dice con texto, no solo con color.</summary>
    public enum EstadoPasoOrdenCompra
    {
        Falta,
        Ahora,
        Hecho,
        Cancelado,
        /// <summary>Quien no ve Cuentas por pagar: «Lo carga Administración», sin importes ni acción.</summary>
        Administracion
    }

    public sealed record PasoOrdenCompra(int Numero, string Titulo, EstadoPasoOrdenCompra Estado, string Detalle)
    {
        /// <summary>El estado en palabras, junto al título del paso; null en «Lo carga Administración», que ya lo dice el detalle.</summary>
        public string? EstadoTexto => Estado switch
        {
            EstadoPasoOrdenCompra.Hecho => "Hecho",
            EstadoPasoOrdenCompra.Ahora => "Ahora",
            EstadoPasoOrdenCompra.Falta => "Falta",
            EstadoPasoOrdenCompra.Cancelado => "Cancelada",
            _ => null
        };
    }

    /// <summary>
    /// El recorrido de la compra en la ficha de la orden (S-05, OC-15): Pedida, Mercadería, Factura y Pago, con el paso actual. Un solo
    /// paso está «Ahora»; una orden pagada o cancelada no tiene paso actual.
    /// </summary>
    public sealed class RecorridoOrdenCompra
    {
        private static readonly System.Globalization.CultureInfo Ar = System.Globalization.CultureInfo.GetCultureInfo("es-AR");

        private RecorridoOrdenCompra(IReadOnlyList<PasoOrdenCompra> pasos)
        {
            Pasos = pasos;
            Actual = pasos.FirstOrDefault(p => p.Estado == EstadoPasoOrdenCompra.Ahora)?.Numero;
        }

        public IReadOnlyList<PasoOrdenCompra> Pasos { get; }

        /// <summary>El número del paso actual (aria-current="step"), o null.</summary>
        public int? Actual { get; }

        public PasoOrdenCompra Paso(int numero) => Pasos[numero - 1];

        public static string Pesos(decimal importe) => "$ " + importe.ToString("N2", Ar);

        /// <param name="fechaRecepcion">La que pone el servidor cuando llegó todo, en la fecha comercial.</param>
        /// <param name="facturacion">Null para quien no ve Cuentas por pagar.</param>
        public static RecorridoOrdenCompra De(EstadoOrdenCompra estado, DateTime emision, DateTime? fechaRecepcion, int recibidas, int pedidas,
            FacturacionOrdenCompra? facturacion)
        {
            var cancelada = estado == EstadoOrdenCompra.Cancelada;
            var emitida = $"Emitida el {emision:dd/MM/yyyy}.";

            var pedida = estado switch
            {
                EstadoOrdenCompra.Borrador => new PasoOrdenCompra(1, "Pedida", EstadoPasoOrdenCompra.Ahora, $"{emitida} Falta mandársela al proveedor."),
                EstadoOrdenCompra.Confirmada => new PasoOrdenCompra(1, "Pedida", EstadoPasoOrdenCompra.Hecho, $"{emitida} El proveedor la confirmó."),
                EstadoOrdenCompra.Cancelada => new PasoOrdenCompra(1, "Pedida", EstadoPasoOrdenCompra.Hecho, emitida),
                _ => new PasoOrdenCompra(1, "Pedida", EstadoPasoOrdenCompra.Hecho, $"{emitida} Se la mandaste al proveedor.")
            };

            var mercaderia = new PasoOrdenCompra(2, "Mercadería", estado switch
            {
                EstadoOrdenCompra.Borrador => EstadoPasoOrdenCompra.Falta,
                EstadoOrdenCompra.Recibida => EstadoPasoOrdenCompra.Hecho,
                EstadoOrdenCompra.Cancelada => recibidas >= pedidas && pedidas > 0 ? EstadoPasoOrdenCompra.Hecho : EstadoPasoOrdenCompra.Cancelado,
                _ => EstadoPasoOrdenCompra.Ahora
            }, TextoMercaderia(estado, recibidas, pedidas, fechaRecepcion));

            PasoOrdenCompra factura, pago;
            if (facturacion is null)
            {
                factura = new PasoOrdenCompra(3, "Factura", EstadoPasoOrdenCompra.Administracion, "Lo carga Administración.");
                pago = new PasoOrdenCompra(4, "Pago", EstadoPasoOrdenCompra.Administracion, "Lo carga Administración.");
            }
            else if (!facturacion.TieneComprobante && cancelada)
            {
                // Una orden cancelada no ofrece cargar la factura: «Todavía no…» prometería un paso que ya no viene.
                factura = new PasoOrdenCompra(3, "Factura", EstadoPasoOrdenCompra.Cancelado,
                    recibidas > 0 ? "No se cargó la factura." : "No lleva: no llegó nada.");
                pago = new PasoOrdenCompra(4, "Pago", EstadoPasoOrdenCompra.Cancelado,
                    recibidas > 0 ? "No hay factura para pagar." : "No hay nada que pagar.");
            }
            else if (!facturacion.TieneComprobante)
            {
                factura = new PasoOrdenCompra(3, "Factura",
                    estado == EstadoOrdenCompra.Recibida ? EstadoPasoOrdenCompra.Ahora : EstadoPasoOrdenCompra.Falta,
                    "Todavía no se cargó la factura.");
                pago = new PasoOrdenCompra(4, "Pago", EstadoPasoOrdenCompra.Falta, "Se paga cuando esté cargada la factura.");
            }
            else
            {
                var cuantos = facturacion.Comprobantes.Count;
                factura = new PasoOrdenCompra(3, "Factura", EstadoPasoOrdenCompra.Hecho,
                    cuantos == 1 ? "Cargada." : $"{cuantos} comprobantes cargados.");
                pago = facturacion.Pagada
                    ? new PasoOrdenCompra(4, "Pago", EstadoPasoOrdenCompra.Hecho, "Pagada: no se debe nada.")
                    : new PasoOrdenCompra(4, "Pago", estado == EstadoOrdenCompra.Recibida ? EstadoPasoOrdenCompra.Ahora : EstadoPasoOrdenCompra.Falta,
                        $"Se deben {Pesos(facturacion.Saldo)}.");
            }

            return new RecorridoOrdenCompra([pedida, mercaderia, factura, pago]);
        }

        /// <summary>
        /// El paso «Mercadería» en palabras. OC-15: lo que ya llegó nunca se lee «Todavía no se recibió»; la fecha de recepción la pone
        /// el servidor solo cuando llegó todo (OrdenCompraService.RecepcionarAsync).
        /// </summary>
        public static string TextoMercaderia(EstadoOrdenCompra estado, int recibidas, int pedidas, DateTime? fechaRecepcion)
        {
            if (estado == EstadoOrdenCompra.Cancelada)
                return recibidas > 0 ? $"{Llegaron(recibidas)} {recibidas} de {pedidas} antes de cancelarla; lo demás ya no se recibe." : "Se canceló sin recibir nada.";
            if (estado == EstadoOrdenCompra.Recibida || (pedidas > 0 && recibidas >= pedidas))
                return fechaRecepcion is { } fecha ? $"Llegó todo ({pedidas} de {pedidas}) el {fecha:dd/MM/yyyy}." : $"Llegó todo ({pedidas} de {pedidas}).";
            if (recibidas > 0)
                return $"{Llegaron(recibidas)} {recibidas} de {pedidas}; {(pedidas - recibidas == 1 ? "falta" : "faltan")} {pedidas - recibidas}.";
            return estado == EstadoOrdenCompra.Borrador ? $"{(pedidas == 1 ? "Se pidió" : "Se pidieron")} {pedidas}." : $"Falta todo (0 de {pedidas}).";
        }

        private static string Llegaron(int recibidas) => recibidas == 1 ? "Llegó" : "Llegaron";

        /// <summary>
        /// El aviso de la ficha cuando lo facturado no coincide con la orden ni con lo recibido (no bloquea nada). Sin el permiso de ver
        /// el costo (A-4), el aviso no dice el importe de la orden. Null si coincide o si no hay comprobantes.
        /// </summary>
        public static string? AvisoComparacion(FacturacionOrdenCompra? facturacion, decimal totalOrden, decimal importeRecibido, bool verCosto)
        {
            if (facturacion is not { TieneComprobante: true }) return null;
            static bool Igual(decimal a, decimal b) => Math.Abs(Math.Round(a, 2) - Math.Round(b, 2)) < 0.01m;
            if (Igual(facturacion.Facturado, totalOrden) || Igual(facturacion.Facturado, importeRecibido)) return null;

            var suma = facturacion.Comprobantes.Count == 1 ? "La factura suma" : "Los comprobantes suman";
            return verCosto
                ? $"{suma} {Pesos(facturacion.Facturado)} y la orden {Pesos(totalOrden)}. Revisá si corresponde a esta orden."
                : $"{suma} {Pesos(facturacion.Facturado)} y no coincide con el total de la orden. Revisá si corresponde a esta orden.";
        }
    }
}
