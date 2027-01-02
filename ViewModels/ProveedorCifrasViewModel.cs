using System.Security.Claims;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;

namespace TheBuryProject.ViewModels;

/// <summary>Qué es un renglón de «Pendiente con este proveedor».</summary>
public enum TipoPendienteProveedor
{
    Factura,
    Orden,
    NotaCredito,
    Adelanto
}

/// <summary>La acción de un renglón pendiente (o de una cifra); la vista la convierte en su enlace.</summary>
public enum AccionPendienteProveedor
{
    /// <summary>«Registrar pago» con esa factura primera (CuentaPorPagar/Pagar).</summary>
    Pagar,
    /// <summary>La recepción de la orden (OrdenCompra/Details, #recibir).</summary>
    Recibir,
    /// <summary>La ficha de la orden.</summary>
    Ver,
    /// <summary>«Usar la nota de crédito» (CuentaPorPagar/ImputarNotaCredito).</summary>
    UsarNotaCredito,
    /// <summary>«Usar el adelanto» (CuentaPorPagar/AplicarAnticipo).</summary>
    UsarAdelanto
}

/// <summary>
/// Un renglón de «Pendiente con este proveedor»: qué es (<paramref name="Titulo"/>), su estado y su importe (<paramref name="Detalle"/>) y
/// la acción que se ofrece, solo si el usuario tiene su permiso (null: ninguna).
/// </summary>
public sealed record PendienteProveedorLinea(
    TipoPendienteProveedor Tipo,
    int Id,
    string Titulo,
    string Detalle,
    AccionPendienteProveedor? Accion,
    bool Vencida = false);

/// <summary>Lo que está a favor y se usa en facturas desde «Le debés»: la nota de crédito más vieja o, si no hay, el adelanto más viejo.</summary>
public sealed record SaldoAFavorParaUsar(AccionPendienteProveedor Accion, int Id, string Nombre);

/// <summary>La orden abierta que se muestra en la cifra «Órdenes abiertas»: la que espera mercadería con la entrega más cercana.</summary>
public sealed record OrdenAbiertaResumen(int Id, string Numero, DateTime? FechaEntregaEstimada, bool EntregaVencida);

/// <summary>
/// S-01 (PRV-13, PRV-15): las tres cifras del encabezado común del proveedor («Le debés», «Vencido» y «Órdenes abiertas») y, en la ficha,
/// «Pendiente con este proveedor». No decide reglas: junta lo que ya calculan Cuentas por pagar (<see cref="ICuentaPorPagarService"/>) y
/// Órdenes de compra. Lo de Cuentas por pagar solo se consulta con <c>cuentasporpagar.view</c> y lo de las órdenes solo con
/// <c>ordenescompra.view</c>: sin el permiso, el dato ni se lee. Las acciones que se ofrecen siguen cada una su permiso.
/// </summary>
public sealed class ProveedorCifrasViewModel
{
    /// <summary>Hasta cuántos renglones muestra «Pendiente con este proveedor»; el resto, en la cuenta corriente y en las órdenes.</summary>
    public const int RenglonesPendiente = 5;

    public int ProveedorId { get; init; }

    public PestanaProveedor Pestana { get; init; }

    /// <summary>«Le debés» con su desglose (la misma cifra que la cuenta corriente); null sin <c>cuentasporpagar.view</c>.</summary>
    public DeudaConProveedor? Deuda { get; init; }

    /// <summary>En cuántas facturas está lo vencido.</summary>
    public int VencidasCantidad { get; init; }

    /// <summary>La factura vencida, si es una sola: «Pagar lo vencido» la trae ya elegida.</summary>
    public int? UnicaVencidaId { get; init; }

    /// <summary>Lo que se usa desde «Le debés»; null si no hay nada a favor, facturas en qué usarlo o permiso para registrar pagos.</summary>
    public SaldoAFavorParaUsar? UsarAFavor { get; init; }

    /// <summary>Las órdenes abiertas (la misma cuenta que el listado de proveedores); null sin <c>ordenescompra.view</c>.</summary>
    public OrdenesAbiertasProveedor? Ordenes { get; init; }

    /// <summary>La orden que espera mercadería con la entrega más cercana.</summary>
    public OrdenAbiertaResumen? Proxima { get; init; }

    /// <summary>Cuántas órdenes abiertas puede recibir este usuario (su estado y <c>ordenescompra.receive</c>).</summary>
    public int Recibibles { get; init; }

    /// <summary>La orden que se puede recibir, si es una sola: «Recibir» abre su recepción; con varias, va a la pestaña de órdenes.</summary>
    public OrdenAbiertaResumen? UnicaRecibible { get; init; }

    /// <summary>Solo en la ficha: hasta <see cref="RenglonesPendiente"/> renglones, agrupados por tipo.</summary>
    public IReadOnlyList<PendienteProveedorLinea> Pendiente { get; init; } = [];

    /// <summary>Cuántos pendientes hay en total (los renglones pueden ser menos).</summary>
    public int PendienteTotal { get; init; }

    /// <summary>
    /// Lee las cifras de <paramref name="proveedorId"/> para la pestaña <paramref name="pestana"/>. En Resumen arma además «Pendiente con este
    /// proveedor». Solo consulta lo que se va a mostrar: las facturas, si hay algo vencido o hace falta la lista; lo a favor, si hay y se lo
    /// puede usar o listar; las órdenes, si hay alguna abierta.
    /// </summary>
    public static async Task<ProveedorCifrasViewModel> CargarAsync(
        ClaimsPrincipal usuario,
        int proveedorId,
        PestanaProveedor pestana,
        DateTime hoy,
        ICuentaPorPagarService cuentas,
        IProveedorService proveedores,
        IOrdenCompraService ordenesCompra)
    {
        var conPendiente = pestana == PestanaProveedor.Resumen;
        var veCuenta = usuario.TienePermiso("cuentasporpagar", "view");
        var registraPagos = veCuenta && usuario.TienePermiso("cuentasporpagar", "pay");

        DeudaConProveedor? deuda = null;
        List<ComprobanteProveedorItem> facturas = [];
        List<ComprobanteProveedorItem> notas = [];
        List<AnticipoProveedorItem> adelantos = [];
        var usaAFavor = false;
        if (veCuenta)
        {
            deuda = await cuentas.ObtenerDeudaAsync(proveedorId);
            if (deuda.Vencido > 0m || (conPendiente && deuda.FacturasSinPagarCantidad > 0))
                facturas = (await cuentas.ObtenerPendientesAsync(proveedorId)).Where(f => f.SaldoPendiente > 0m).ToList();
            // Lo a favor se usa en facturas (ImputarNotaCredito y AplicarAnticipo piden cuentasporpagar.pay): sin facturas no hay en qué.
            // En la cuenta corriente «Le debés» no va en el encabezado (está en sus saldos, justo debajo).
            usaAFavor = registraPagos && deuda.FacturasSinPagarCantidad > 0;
            var usaDesdeLeDebes = usaAFavor && pestana != PestanaProveedor.Cuenta;
            if (deuda.NotasCreditoSinUsar > 0m && (conPendiente || usaDesdeLeDebes))
                notas = await cuentas.ObtenerNotasCreditoConSaldoAsync(proveedorId);
            if (deuda.AnticiposSinUsar > 0m && (conPendiente || (usaDesdeLeDebes && notas.Count == 0)))
                adelantos = (await cuentas.ObtenerAnticiposConSaldoAsync(proveedorId))
                    .OrderBy(a => a.Fecha).ThenBy(a => a.Id).ToList();
        }

        OrdenesAbiertasProveedor? abiertas = null;
        List<OrdenCompra> ordenes = [];
        if (usuario.TienePermiso("ordenescompra", "view"))
        {
            abiertas = (await proveedores.ObtenerOrdenesAbiertasAsync([proveedorId])).GetValueOrDefault(proveedorId)
                       ?? new OrdenesAbiertasProveedor(0, 0);
            if (abiertas.Abiertas > 0)
                ordenes = (await ordenesCompra.GetByProveedorIdAsync(proveedorId))
                    .Where(o => o.Estado is not (EstadoOrdenCompra.Recibida or EstadoOrdenCompra.Cancelada))
                    // Primero las que esperan mercadería, por la entrega más cercana; los borradores al final.
                    .OrderBy(o => o.Estado == EstadoOrdenCompra.Borrador)
                    .ThenBy(o => o.FechaEntregaEstimada ?? DateTime.MaxValue)
                    .ThenBy(o => o.FechaEmision).ThenBy(o => o.Id)
                    .ToList();
        }

        var permisosOrden = PermisosOrdenCompraUi.De(usuario);
        bool SeRecibe(OrdenCompra o) => OrdenCompraAccionesUi.Para(o.Estado, permisosOrden).Ofrece(AccionOrdenCompra.Recibir);
        OrdenAbiertaResumen Resumen(OrdenCompra o) =>
            new(o.Id, o.Numero, o.FechaEntregaEstimada, OrdenCompraUiHelper.EntregaVencida(o.Estado, o.FechaEntregaEstimada, hoy));
        var recibibles = ordenes.Where(SeRecibe).ToList();
        var proxima = ordenes.FirstOrDefault(o => o.Estado != EstadoOrdenCompra.Borrador);

        var vencidas = facturas.Where(f => f.DiasVencido > 0).ToList();
        SaldoAFavorParaUsar? usar = null;
        if (usaAFavor && pestana != PestanaProveedor.Cuenta)
        {
            if (notas.FirstOrDefault() is { } nota)
                usar = new(AccionPendienteProveedor.UsarNotaCredito, nota.Id, $"la nota de crédito {nota.NumeroComprobante}");
            else if (adelantos.FirstOrDefault() is { } adelanto)
                usar = new(AccionPendienteProveedor.UsarAdelanto, adelanto.Id, $"el {CuentaPorPagarUiHelper.NumeroAdelanto(adelanto.Id).ToLowerInvariant()} del {CuentaPorPagarUiHelper.Fecha(adelanto.Fecha)}");
        }

        IReadOnlyList<PendienteProveedorLinea> pendiente = [];
        var pendienteTotal = 0;
        if (conPendiente)
        {
            List<PendienteProveedorLinea>[] grupos =
            [
                facturas.Select(f => Factura(f, registraPagos)).ToList(),
                ordenes.Select(o => Orden(o, SeRecibe(o), hoy)).ToList(),
                notas.Select(n => new PendienteProveedorLinea(TipoPendienteProveedor.NotaCredito, n.Id,
                    $"Nota de crédito {n.NumeroComprobante}", $"{CuentaPorPagarUiHelper.Moneda(n.SaldoPendiente)} sin usar",
                    usaAFavor ? AccionPendienteProveedor.UsarNotaCredito : null)).ToList(),
                adelantos.Select(a => new PendienteProveedorLinea(TipoPendienteProveedor.Adelanto, a.Id,
                    $"{CuentaPorPagarUiHelper.NumeroAdelanto(a.Id)} del {CuentaPorPagarUiHelper.Fecha(a.Fecha)}", $"{CuentaPorPagarUiHelper.Moneda(a.SaldoSinAplicar)} sin usar",
                    usaAFavor ? AccionPendienteProveedor.UsarAdelanto : null)).ToList()
            ];
            pendiente = Repartir(grupos, RenglonesPendiente);
            pendienteTotal = grupos.Sum(g => g.Count);
        }

        return new ProveedorCifrasViewModel
        {
            ProveedorId = proveedorId,
            Pestana = pestana,
            Deuda = deuda,
            VencidasCantidad = vencidas.Count,
            UnicaVencidaId = vencidas.Count == 1 ? vencidas[0].Id : null,
            UsarAFavor = usar,
            Ordenes = abiertas,
            Proxima = proxima is null ? null : Resumen(proxima),
            Recibibles = recibibles.Count,
            UnicaRecibible = recibibles.Count == 1 ? Resumen(recibibles[0]) : null,
            Pendiente = pendiente,
            PendienteTotal = pendienteTotal
        };
    }

    /// <summary>
    /// Los renglones a la vista: primero uno de cada tipo que haya (así se ve que hay facturas, órdenes y saldos a favor), después se
    /// completa en orden. Quedan agrupados por tipo y, dentro de cada uno, en el orden en que llegaron.
    /// </summary>
    internal static IReadOnlyList<PendienteProveedorLinea> Repartir(IReadOnlyList<IReadOnlyList<PendienteProveedorLinea>> grupos, int tope)
    {
        var cupo = new int[grupos.Count];
        var quedan = tope;
        for (var i = 0; i < grupos.Count && quedan > 0; i++)
        {
            if (grupos[i].Count == 0) continue;
            cupo[i] = 1;
            quedan--;
        }
        for (var i = 0; i < grupos.Count && quedan > 0; i++)
        {
            var mas = Math.Min(grupos[i].Count - cupo[i], quedan);
            cupo[i] += mas;
            quedan -= mas;
        }
        return grupos.SelectMany((g, i) => g.Take(cupo[i])).ToList();
    }

    private static PendienteProveedorLinea Factura(ComprobanteProveedorItem f, bool registraPagos)
    {
        var vence = f.FechaVencimiento is null
            ? "sin vencimiento"
            : f.DiasVencido > 0
                ? $"venció el {CuentaPorPagarUiHelper.Fecha(f.FechaVencimiento)}"
                : $"vence el {CuentaPorPagarUiHelper.Fecha(f.FechaVencimiento)}";
        return new PendienteProveedorLinea(TipoPendienteProveedor.Factura, f.Id,
            $"{CuentaPorPagarUiHelper.NombreTipo(f.Tipo)} {f.NumeroComprobante}",
            $"{vence} · saldo {CuentaPorPagarUiHelper.Moneda(f.SaldoPendiente)}",
            registraPagos ? AccionPendienteProveedor.Pagar : null,
            Vencida: f.DiasVencido > 0);
    }

    private static PendienteProveedorLinea Orden(OrdenCompra o, bool seRecibe, DateTime hoy)
    {
        var pedidas = o.Detalles.Sum(d => d.Cantidad);
        var recibidas = o.Detalles.Sum(d => d.CantidadRecibida);
        var partes = new List<string> { OrdenCompraUiHelper.EstadoTexto(o.Estado, recibidas, pedidas) };
        if (o.Estado == EstadoOrdenCompra.Borrador)
        {
            partes.Add("sin mandar al proveedor");
        }
        else
        {
            var faltan = pedidas - recibidas;
            if (faltan > 0 && !OrdenCompraUiHelper.RecibidaEnParte(o.Estado, recibidas, pedidas))
                partes.Add(faltan == 1 ? "falta 1 unidad" : $"faltan {faltan} unidades");
            if (o.FechaEntregaEstimada is { } entrega)
                partes.Add(OrdenCompraUiHelper.EntregaVencida(o.Estado, entrega, hoy)
                    ? $"tenía que llegar el {CuentaPorPagarUiHelper.Fecha(entrega)}"
                    : $"llega el {CuentaPorPagarUiHelper.Fecha(entrega)}");
        }
        return new PendienteProveedorLinea(TipoPendienteProveedor.Orden, o.Id, o.Numero, string.Join(" · ", partes),
            seRecibe ? AccionPendienteProveedor.Recibir : AccionPendienteProveedor.Ver);
    }
}
