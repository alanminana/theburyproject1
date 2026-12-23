using System.Globalization;
using Microsoft.EntityFrameworkCore;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Services;

/// <summary>
/// Diferencia de precio de un cambio por otro producto (criterio del propietario): lo que se lleva menos lo que devuelve, los dos a precio de hoy,
/// con el resolver de una venta nueva (lista predeterminada o precio del producto; sin descuentos ni recargos del medio de pago). Si cuesta más, el
/// cliente paga la diferencia en efectivo o por transferencia; si cuesta menos, se le devuelve el saldo (hasta lo que pagó) en efectivo o con nota de
/// crédito; si cuesta lo mismo, no se mueve dinero. El cambio por el mismo producto no tiene diferencia.
/// </summary>
public partial class DevolucionService
{
    /// <summary>Constancia de la diferencia en la auditoría (valores de hoy, diferencia y cómo se resolvió).</summary>
    private const string AccionCompletarCambio = "CompletarCambio";
    private const string PrecioCambiado = "El precio cambió: revisá la diferencia y confirmá de nuevo.";
    private const string DiferenciaSinRevisar = "Revisá la diferencia de precio y confirmá de nuevo.";
    private const string PactadaEnDolares =
        "En una venta pactada en dólares el cambio por otro producto solo se completa si cuesta lo mismo. Hacé la devolución y una venta nueva.";

    public async Task<CambioDiferencia?> ObtenerDiferenciaDeCambioAsync(Devolucion devolucion, IReadOnlyList<CambioEntregaRenglon>? seLleva)
    {
        ArgumentNullException.ThrowIfNull(devolucion);
        if (devolucion.TipoResolucion != TipoResolucionDevolucion.CambioOtroProducto)
            return null;

        // Mientras un renglón no tenga producto o cantidad, lo que se lleva todavía no tiene valor.
        var escritos = await RenglonesEscritosAsync(seLleva ?? []);
        var completos = escritos.Count > 0 && escritos.All(e => e.ProductoId > 0 && e.Renglon.Cantidad is > 0);
        var calculo = await CalcularDiferenciaAsync(
            devolucion, completos ? escritos.Select(e => (e.ProductoId, e.Renglon.Cantidad!.Value)).ToList() : null);

        // Lo que se le devolvería en dólares billete si el saldo sale de la caja: el mismo cálculo que al completar.
        return calculo.SaldoADevolver > 0m && calculo.AdmiteReembolso
            ? calculo with { SaldoEnDolares = await Moneda.ReembolsoDolares.CalcularAsync(_context, devolucion.VentaId, devolucion.Id, calculo.SaldoADevolver) }
            : calculo;
    }

    public async Task<CambioDinero?> ObtenerDineroDelCambioAsync(Devolucion devolucion)
    {
        ArgumentNullException.ThrowIfNull(devolucion);
        if (devolucion.TipoResolucion != TipoResolucionDevolucion.CambioOtroProducto || devolucion.Estado != EstadoDevolucion.Completada)
            return null;

        var clave = CajaService.ClaveCobroCambioProducto(devolucion.Id);
        var cobro = await _context.MovimientosCaja.AsNoTracking()
            .Where(m => !m.IsDeleted && m.IdempotencyKey == clave)
            .Select(m => new { m.Monto, m.TipoPago })
            .FirstOrDefaultAsync();
        var devueltoEnPesos = (await _context.MovimientosCaja.AsNoTracking()
                .Where(m => !m.IsDeleted && m.Tipo == TipoMovimientoCaja.Egreso && m.Concepto == ConceptoMovimientoCaja.DevolucionCliente
                    && m.ReferenciaId == devolucion.Id)
                .Select(m => m.Monto)
                .ToListAsync())
            .Sum();
        var claveDolares = Moneda.ReembolsoDolares.Clave(devolucion.Id);
        var devueltoEnDolares = await _context.MovimientosCajaDolares.AsNoTracking()
            .Where(m => m.IdempotencyKey == claveDolares && !m.IsDeleted && m.TipoCambio != null && m.EquivalentePesos != null)
            .Select(m => new Moneda.ReembolsoEnDolares(m.MontoUsd, m.EquivalentePesos!.Value, m.TipoCambio!.Value))
            .FirstOrDefaultAsync();
        var enNotaCredito = await _context.NotasCredito.AsNoTracking()
            .Where(nc => nc.DevolucionId == devolucion.Id && !nc.IsDeleted)
            .Select(nc => (decimal?)nc.MontoTotal)
            .FirstOrDefaultAsync();

        var dinero = new CambioDinero(cobro?.Monto ?? 0m, cobro?.TipoPago, devueltoEnPesos, devueltoEnDolares, enNotaCredito ?? 0m);
        if (dinero is not { Cobrado: 0m, DevueltoEnPesos: 0m, DevueltoEnDolares: null, EnNotaCredito: 0m })
            return dinero;

        // Sin dinero movido: si se completó con la diferencia de precio, quedó su constancia; un cambio anterior no la tiene y no se sabe.
        var entidad = $"Devolucion:{devolucion.Id}";
        return await _context.Set<SeguridadEventoAuditoria>().AsNoTracking()
            .AnyAsync(e => e.Modulo == "Devoluciones" && e.Accion == AccionCompletarCambio && e.Entidad == entidad)
            ? dinero
            : null;
    }

    /// <summary>
    /// La diferencia con lo que se lleva (<paramref name="seLleva"/> null: todavía falta cargarlo). Lee lo devuelto de la base, con los productos dados
    /// de baja: sin precio de hoy de los dos lados no hay diferencia que calcular y el cambio no se completa.
    /// </summary>
    private async Task<CambioDiferencia> CalcularDiferenciaAsync(Devolucion devolucion, IReadOnlyList<(int ProductoId, int Cantidad)>? seLleva)
    {
        var devuelto = (await _context.DevolucionDetalles
                .AsNoTracking()
                .IgnoreQueryFilters()
                .Where(d => d.DevolucionId == devolucion.Id && !d.IsDeleted)
                .OrderBy(d => d.Id)
                .Select(d => new { d.ProductoId, d.Cantidad })
                .ToListAsync())
            .Select(d => (d.ProductoId, d.Cantidad))
            .ToList();
        var lleva = seLleva ?? [];
        var ids = devuelto.Select(d => d.ProductoId).Concat(lleva.Select(l => l.ProductoId)).Distinct().ToList();

        var productos = await _context.Productos
            .AsNoTracking()
            .IgnoreQueryFilters()
            .Where(p => ids.Contains(p.Id))
            .Select(p => new { p.Id, p.Nombre, p.Activo, p.IsDeleted })
            .ToDictionaryAsync(p => p.Id);
        var precios = await _precios.ResolverBatchAsync(ids);
        var venta = devolucion.Venta is { } cargada
            ? new { cargada.TipoPago, cargada.MonedaComercial }
            : await _context.Ventas.AsNoTracking().IgnoreQueryFilters()
                .Where(v => v.Id == devolucion.VentaId)
                .Select(v => new { v.TipoPago, v.MonedaComercial })
                .SingleAsync();

        // Lo mismo que se le puede vender hoy: un producto activo, con su precio de la lista predeterminada o, sin ella, el del producto.
        decimal? Hoy(int productoId) =>
            productos.TryGetValue(productoId, out var producto) && producto.Activo && !producto.IsDeleted
            && precios.TryGetValue(productoId, out var precio) && precio.PrecioFinalConIva > 0m
                ? precio.PrecioFinalConIva
                : null;
        decimal? Valor(IReadOnlyList<(int ProductoId, int Cantidad)> renglones) =>
            renglones.All(r => Hoy(r.ProductoId) is not null)
                ? renglones.Sum(r => Math.Round(Hoy(r.ProductoId)!.Value * r.Cantidad, 2, MidpointRounding.AwayFromZero))
                : null;

        var resultado = new CambioDiferencia
        {
            ValorDevuelto = Valor(devuelto),
            ValorSeLleva = seLleva is null ? null : Valor(lleva),
            TotalDevolucion = devolucion.TotalDevolucion,
            AdmiteReembolso = PermiteImpactoCaja(venta.TipoPago)
        };

        var sinPrecio = devuelto.Select(d => d.ProductoId).Concat(lleva.Select(l => l.ProductoId)).FirstOrDefault(id => Hoy(id) is null);
        if (sinPrecio != 0)
        {
            var nombre = productos.TryGetValue(sinPrecio, out var producto) ? producto.Nombre : "Un producto";
            return resultado with { Bloqueo = $"{nombre} no tiene precio vigente: hacé la devolución y una venta nueva." };
        }

        // Una venta pactada en dólares no tiene cómo cobrar ni devolver una diferencia en pesos: solo se cambia por lo que vale lo mismo.
        if (resultado.Diferencia is { } diferencia && diferencia != 0m && venta.MonedaComercial == CodigoMoneda.USD)
            return resultado with { Bloqueo = PactadaEnDolares };

        return resultado;
    }

    /// <summary>
    /// Dentro de la transacción de <see cref="CompletarDevolucionAsync"/>, con lo que se entrega ya validado: la diferencia de hoy, que tiene que ser
    /// la que vio quien completa, y la elección que le corresponde. Null si no es un cambio por otro producto.
    /// </summary>
    private async Task<CambioDiferencia?> ValidarDiferenciaDeCambioAsync(
        Devolucion devolucion, IReadOnlyList<EntregaDeCambio> entrega, CambioDiferenciaEleccion? eleccion, string usuario)
    {
        if (devolucion.TipoResolucion != TipoResolucionDevolucion.CambioOtroProducto)
            return null;

        var calculo = await CalcularDiferenciaAsync(devolucion, entrega.Select(e => (e.ProductoId, e.Renglon.Cantidad!.Value)).ToList());
        if (calculo.Bloqueo is { } bloqueo)
            throw new InvalidOperationException(bloqueo);

        // Nunca se cobra ni se devuelve un importe que no se vio: si el precio cambió desde que se mostró, se confirma de nuevo.
        var vista = eleccion?.VistaCentavos;
        if (vista is null ? calculo.Diferencia != 0m : vista != calculo.Centavos)
            throw new InvalidOperationException(vista is null ? DiferenciaSinRevisar : PrecioCambiado);

        var cobra = calculo.ACobrar > 0m;
        if (cobra && eleccion!.Medio is not (TipoPago.Efectivo or TipoPago.Transferencia))
            throw new InvalidOperationException("Elegí cómo paga el cliente la diferencia: en efectivo o por transferencia.");

        var reembolsa = false;
        if (calculo.SaldoADevolver > 0m)
        {
            if (eleccion!.Saldo is not (SaldoDeCambio.Reembolso or SaldoDeCambio.NotaCredito))
                throw new InvalidOperationException("Elegí cómo se le devuelve el saldo: en efectivo o con nota de crédito.");
            // H-04: lo que no entró por caja no se devuelve en efectivo.
            if (eleccion.Saldo == SaldoDeCambio.Reembolso && !calculo.AdmiteReembolso)
                throw new InvalidOperationException("Esta venta no se cobró por caja: el saldo se devuelve con nota de crédito.");
            reembolsa = eleccion.Saldo == SaldoDeCambio.Reembolso;
        }

        if (cobra || reembolsa)
        {
            if (_cajaService is null)
                throw new InvalidOperationException("No hay servicio de caja configurado para registrar la diferencia.");
            if (await _cajaService.ObtenerAperturaActivaParaUsuarioAsync(usuario) is null)
                throw new InvalidOperationException(cobra ? "Abrí tu caja para cobrar la diferencia." : "Abrí tu caja para devolver el saldo.");
        }

        return calculo;
    }

    /// <summary>
    /// Cobra la diferencia o devuelve el saldo, con la devolución ya completada (un segundo envío no llega acá) y en su misma transacción. La
    /// constancia (valores de hoy, diferencia, cómo se resolvió) queda en la auditoría con el mismo guardado.
    /// </summary>
    private async Task ResolverDiferenciaDeCambioAsync(
        Devolucion devolucion, CambioDiferencia calculo, CambioDiferenciaEleccion? eleccion, string usuario)
    {
        var (resolucion, medio, importe) =
            calculo.ACobrar > 0m ? ("Cobro", eleccion!.Medio!.Value.ToString(), calculo.ACobrar)
            : calculo.SaldoADevolver > 0m && eleccion!.Saldo == SaldoDeCambio.Reembolso ? ("Reembolso", nameof(TipoPago.Efectivo), calculo.SaldoADevolver)
            : calculo.SaldoADevolver > 0m ? ("NotaCredito", "-", calculo.SaldoADevolver)
            : ("SinDiferencia", "-", 0m);

        _auditoria?.AgregarEvento("Devoluciones", AccionCompletarCambio, $"Devolucion:{devolucion.Id}", string.Create(CultureInfo.InvariantCulture,
            $"ValorDevueltoHoy={calculo.ValorDevuelto!.Value:0.00}; ValorSeLlevaHoy={calculo.ValorSeLleva!.Value:0.00}; Diferencia={calculo.Diferencia!.Value:0.00}; Resolucion={resolucion}; Medio={medio}; Importe={importe:0.00}"));

        switch (resolucion)
        {
            case "Cobro":
                await _cajaService!.RegistrarCobroCambioProductoAsync(devolucion.Id, devolucion.NumeroDevolucion, devolucion.VentaId,
                    devolucion.Venta.Numero, importe, eleccion!.Medio!.Value, usuario);
                break;
            case "Reembolso":
                devolucion.RegistrarEgresoCaja = true;
                await ReembolsarEnCajaAsync(devolucion, importe, usuario);
                break;
            case "NotaCredito":
                // Mismo armado y numeración que la nota de crédito que nace al aprobar; una sola por devolución (índice único).
                if (await _context.NotasCredito.AnyAsync(nc => nc.DevolucionId == devolucion.Id && !nc.IsDeleted))
                    throw new InvalidOperationException("La nota de crédito ya fue generada para esta devolución");
                var notaCredito = await AgregarNotaCreditoAsync(devolucion, importe, DateTime.UtcNow);
                await _context.SaveChangesAsync();
                await NumerarNotaCreditoAsync(devolucion, notaCredito);
                break;
        }

        await _context.SaveChangesAsync();
    }

    /// <summary>
    /// Devuelve <paramref name="importe"/> en efectivo desde la caja abierta de quien completa. Etapa 2 (decisión 5): lo que la venta cobró en dólares
    /// billete se devuelve en dólares, a la cotización con que entró; el resto, en pesos. Sin dólares recibidos es el reembolso en pesos de siempre.
    /// Se calcula bajo el lock de la venta que toma <see cref="CompletarDevolucionAsync"/>.
    /// </summary>
    private async Task ReembolsarEnCajaAsync(Devolucion devolucion, decimal importe, string usuario)
    {
        if (_cajaService == null)
            throw new InvalidOperationException("No hay servicio de caja configurado para registrar el reembolso.");

        var enDolares = await Moneda.ReembolsoDolares.CalcularAsync(_context, devolucion.VentaId, devolucion.Id, importe);
        var pesos = importe - (enDolares?.EquivalentePesos ?? 0m);
        // Sin parte en dólares, la caja valida el importe como siempre (un reembolso de $0 se rechaza); solo se omite el egreso en
        // pesos cuando los dólares cubren todo el reembolso.
        if (pesos > 0m || enDolares is null)
        {
            await _cajaService.RegistrarMovimientoDevolucionAsync(
                devolucion.Id,
                devolucion.VentaId,
                devolucion.Venta.Numero,
                devolucion.NumeroDevolucion,
                pesos,
                usuario);
        }

        if (enDolares is not null)
        {
            if (_cajaDolares is null)
                throw new InvalidOperationException(
                    "La venta se cobró en dólares billete y la caja en dólares no está disponible en esta instalación: no se puede devolver en la moneda pagada.");
            var apertura = await _cajaService.ObtenerAperturaActivaParaUsuarioAsync(usuario)
                ?? throw new InvalidOperationException("No hay una caja abierta para registrar el reembolso.");
            await _cajaDolares.ReembolsarDevolucionAsync(apertura.Id, devolucion.Id, devolucion.NumeroDevolucion,
                devolucion.VentaId, devolucion.Venta.Numero, enDolares, usuario);
        }
    }

    /// <summary>La nota de crédito en pesos de una devolución, con número provisorio; <see cref="NumerarNotaCreditoAsync"/> le da el definitivo.</summary>
    private async Task<NotaCredito> AgregarNotaCreditoAsync(Devolucion devolucion, decimal monto, DateTime emision)
    {
        var notaCredito = new NotaCredito
        {
            DevolucionId = devolucion.Id,
            ClienteId = devolucion.ClienteId,
            NumeroNotaCredito = await GenerarNumeroNotaCreditoAsync(),
            FechaEmision = emision,
            MontoTotal = monto,
            Estado = EstadoNotaCredito.Vigente,
            FechaVencimiento = DateTime.UtcNow.AddYears(1)
        };

        _context.NotasCredito.Add(notaCredito);
        devolucion.NotaCreditoGenerada = true;
        return notaCredito;
    }

    /// <summary>
    /// Número definitivo desde el Id real (ver FormatearNumero) y columna denormalizada: la FK del vínculo vive en NotaCredito.DevolucionId, por lo
    /// que NotaCreditoId no se completa sola.
    /// </summary>
    private async Task NumerarNotaCreditoAsync(Devolucion devolucion, NotaCredito notaCredito)
    {
        notaCredito.NumeroNotaCredito = await FormatearNumeroAsync(TipoPrefijoNumeracion.NotaCreditoDevolucion, notaCredito.Id);
        devolucion.NotaCreditoId = notaCredito.Id;
        await _context.SaveChangesAsync();
    }
}
