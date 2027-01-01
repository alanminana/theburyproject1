using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Constants;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Exceptions;
using TheBuryProject.Services.Moneda;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;
using TheBuryProject.Validation;

namespace TheBuryProject.Services;

public sealed class CotizacionService : ICotizacionService
{
    private static readonly SemaphoreSlim _semaphore = new(1, 1);

    private readonly AppDbContext _context;
    private readonly ICotizacionPagoCalculator _calculator;
    private readonly ICurrentUserService _currentUserService;
    private readonly ILogger<CotizacionService> _logger;
    private readonly IRelojComercial _reloj;

    public CotizacionService(
        AppDbContext context,
        ICotizacionPagoCalculator calculator,
        ICurrentUserService currentUserService,
        ILogger<CotizacionService> logger,
        IRelojComercial? reloj = null)
    {
        _context = context;
        _calculator = calculator;
        _currentUserService = currentUserService;
        _logger = logger;
        _reloj = reloj ?? RelojComercial.Sistema;
    }

    public async Task<CotizacionResultado> CrearAsync(
        CotizacionCrearRequest request,
        string usuario,
        CancellationToken cancellationToken = default)
    {
        await using var precios = await Moneda.MonedaBloqueo.AsegurarPreciosAsync(_context);

        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Simulacion);

        if (request.Simulacion.Productos.Count == 0)
            throw new InvalidOperationException("Debe agregar al menos un producto para guardar la cotizacion.");

        // DESCUENTO-PERMISO-01: una cotización con descuento manual termina convirtiéndose en una
        // venta con descuento; sin ventas.discount no puede ser el atajo para otorgarlo.
        if (request.Simulacion.TieneDescuentosManuales()
            && !_currentUserService.HasPermission(
                VentaConstants.PermisoDescuento.Modulo, VentaConstants.PermisoDescuento.Accion))
        {
            _logger.LogWarning(
                "Cotización con descuentos rechazada: falta el permiso {Permiso}. Usuario:{Usuario}",
                VentaConstants.PermisoDescuento.Claim,
                _currentUserService.GetUsername());
            throw new DescuentoNoAutorizadoException(VentaConstants.PermisoDescuento.MensajeSinPermiso);
        }

        if (request.Simulacion.ClienteId.HasValue)
        {
            var clienteExiste = await _context.Clientes
                .AsNoTracking()
                .AnyAsync(c => c.Id == request.Simulacion.ClienteId.Value && !c.IsDeleted, cancellationToken);

            if (!clienteExiste)
                throw new InvalidOperationException("El cliente seleccionado no existe o esta eliminado.");
        }

        // DEC-13 y DEC-04: un cliente o producto inactivo no inicia una cotización nueva.
        await CalidadDatos.RestriccionesOperativas.ExigirClienteActivoAsync(
            _context, request.Simulacion.ClienteId, "guardar una cotización nueva", cancellationToken);
        await CalidadDatos.RestriccionesOperativas.ExigirProductosActivosAsync(
            _context, request.Simulacion.Productos.Select(p => p.ProductoId), "guardar una cotización nueva", cancellationToken);

        // El envío es un servicio con precio global fijado por su tipo (Ciudad/Rural): tildar "envío" sin
        // tipo, o mandar un tipo sin tildarlo, es un pedido inconsistente y no se adivina.
        if (request.TieneEnvio && request.Simulacion.TipoEnvio is null)
            throw new InvalidOperationException("Seleccioná el tipo de envío (Ciudad o Rural).");
        if (!request.TieneEnvio && request.Simulacion.TipoEnvio is not null)
            throw new InvalidOperationException("Se indicó un tipo de envío pero la cotización no tiene envío.");

        // El documento del contacto sin registrar es opcional al cotizar (se exige al pasar a venta), pero si viene tiene
        // que cumplir la regla de su tipo: sin tipo vale como DNI. Con un cliente registrado no se usa (tampoco pasa a la
        // venta): se descarta sin validar, así un número a medio escribir en el panel no impide guardar.
        var dniLibre = request.Simulacion.ClienteId.HasValue ? null : VentaContactoLibre.NormalizarDocumento(request.TipoDocumentoClienteLibre, request.DniClienteLibre);
        var tipoDocumentoLibre = dniLibre is null ? null : VentaContactoLibre.NormalizarTipo(request.TipoDocumentoClienteLibre);
        if (dniLibre is not null && TiposDocumentoIdentidad.Validar(tipoDocumentoLibre, dniLibre, "documento del cliente") is { } errorDocumento)
            throw new InvalidOperationException(errorDocumento);

        ValidarCamposLibres(request, _reloj.AhoraUtc);

        // Fase 4.9 (Codex N2, F3): un presupuesto en USD se calcula y se guarda con la cotización que estaba vigente AL GUARDAR. El bloqueo de
        // cargas manuales (que también toma la publicación automática) se pide antes de resolver la cotización y dura hasta el commit, igual que
        // al convertir o al configurar el crédito: ninguna cotización nueva se publica entre la simulación y el guardado.
        // R-D2: el reemplazo de la cotización del intento anterior va en la misma transacción que la nueva.
        await using var transaccionPacto = request.Simulacion.MonedaComercial == CodigoMoneda.USD
                                           || (request.ReemplazaCotizacionId.HasValue && _context.Database.CurrentTransaction is null)
            ? await _context.Database.BeginTransactionAsync(cancellationToken)
            : null;
        if (transaccionPacto is not null)
            await Moneda.MonedaBloqueo.TomarAsync(_context, Moneda.MonedaBloqueo.CargaManual, cancellationToken: cancellationToken);

        var simulacion = await _calculator.SimularAsync(request.Simulacion, cancellationToken);
        if (!simulacion.Exitoso)
        {
            var error = simulacion.Errores.FirstOrDefault() ?? "La cotizacion no pudo ser recalculada.";
            // B-9: en dólares sin cotización vigente el cálculo ya lo dijo (es su primer error: la moneda se resuelve antes que todo lo
            // demás). Mismo texto; solo suma qué falta para que la pantalla ofrezca «Configurar el dólar de hoy».
            if (simulacion.Falta is { } falta)
                throw new ConfiguracionFaltanteException(falta, error);
            throw new InvalidOperationException(error);
        }

        if ((await Moneda.ReferenciaMonetaria.LeerAsync(_context, cancellationToken)).Dolarizado
            && request.TotalMostrado != simulacion.TotalBase)
        {
            throw new Exceptions.CotizacionPreciosCambiadosException(simulacion.TotalBase);
        }

        if (simulacion.TotalBase > MontoArgentinoAttribute.Maximo)
            throw new InvalidOperationException("El total de la cotización no puede superar $20.000.000.");

        var seleccion = ResolverSeleccion(simulacion, request.OpcionSeleccionada);
        var pactoUsd = ExigirPactoPresupuestoUsd(request, simulacion);
        var cotizacion = new Cotizacion
        {
            Numero = await GenerarNumeroAsync(cancellationToken),
            Fecha = _reloj.AhoraUtc,
            Estado = EstadoCotizacion.Emitida,
            ClienteId = request.Simulacion.ClienteId,
            NombreClienteLibre = NormalizarTexto(request.NombreClienteLibre ?? request.Simulacion.NombreClienteLibre, 200),
            DniClienteLibre = dniLibre,
            TipoDocumentoClienteLibre = tipoDocumentoLibre,
            TelefonoClienteLibre = NormalizarTexto(request.TelefonoClienteLibre, 30),
            Observaciones = NormalizarTexto(request.Observaciones, 1000),
            Subtotal = simulacion.Subtotal,
            DescuentoTotal = simulacion.DescuentoTotal,
            TotalBase = simulacion.TotalBase,
            MedioPagoSeleccionado = seleccion?.Opcion.MedioPago,
            PlanSeleccionado = NormalizarTexto(seleccion?.Plan?.Plan, 200),
            CantidadCuotasSeleccionada = seleccion?.Plan?.CantidadCuotas,
            TotalSeleccionado = seleccion?.Plan?.Total,
            ValorCuotaSeleccionada = seleccion?.Plan?.ValorCuota,
            // Solo los planes de Credito personal traen Anticipo (el resto de los medios no
            // financian en cuotas con recargo): si se seleccionó otro medio, no hay anticipo.
            Anticipo = seleccion?.Plan?.Anticipo ?? 0m,
            FechaVencimiento = request.FechaVencimiento,
            TieneEnvio = request.TieneEnvio,
            // Envío y armados ya vienen resueltos por el calculador (precios globales) y están dentro
            // de TotalBase y de los totales de cada opción de pago.
            TipoEnvio = request.TieneEnvio ? simulacion.TipoEnvio : null,
            CostoEnvio = request.TieneEnvio && simulacion.ImporteEnvio > 0m ? simulacion.ImporteEnvio : null,
            ImporteArmados = simulacion.TotalArmados,
            EnvioIncluidoEnTotal = true,
            CreatedBy = string.IsNullOrWhiteSpace(usuario) ? "System" : usuario.Trim()
        };

        foreach (var producto in simulacion.Productos)
        {
            var original = request.Simulacion.Productos.FirstOrDefault(p => p.ProductoId == producto.ProductoId);
            cotizacion.Detalles.Add(new CotizacionDetalle
            {
                ProductoId = producto.ProductoId,
                CodigoProductoSnapshot = producto.Codigo,
                NombreProductoSnapshot = producto.Nombre,
                Cantidad = producto.Cantidad,
                PrecioUnitarioSnapshot = producto.PrecioUnitario,
                PrecioUnitarioPactadoUsd = pactoUsd is null ? null : producto.PrecioUnitarioUsd,
                DescuentoPorcentajeSnapshot = original?.DescuentoPorcentaje,
                DescuentoImporteSnapshot = original?.DescuentoImporte,
                Subtotal = producto.Subtotal,
                TipoArmado = producto.TipoArmado,
                EntregaCajaCerrada = producto.EntregaCajaCerrada,
                ArmadoPrecioUnitario = producto.ArmadoPrecioUnitario,
                ArmadoSubtotal = producto.ArmadoSubtotal,
                ProductoUnidadId = producto.ProductoUnidadId
            });
        }

        foreach (var opcion in simulacion.OpcionesPago)
        {
            if (opcion.Planes.Count == 0)
            {
                cotizacion.OpcionesPago.Add(CrearPagoSimulado(opcion, null, seleccion));
                continue;
            }

            foreach (var plan in opcion.Planes)
            {
                cotizacion.OpcionesPago.Add(CrearPagoSimulado(opcion, plan, seleccion));
            }
        }

        (await Moneda.ReferenciaMonetaria.LeerAsync(_context, cancellationToken)).Sellar(cotizacion);
        if (pactoUsd is not null)
        {
            cotizacion.MonedaComercial = CodigoMoneda.USD;
            cotizacion.CotizacionPactada = pactoUsd.Valor;
            cotizacion.CotizacionPactadaId = pactoUsd.Id;
            cotizacion.CotizacionPactadaFuente = pactoUsd.Fuente;
            cotizacion.CotizacionPactadaFechaUtc = pactoUsd.FechaDatoUtc;
            cotizacion.TotalPactadoUsd = Moneda.PactoVentaUsd.TotalUsd(cotizacion.TotalSeleccionado ?? cotizacion.TotalBase, pactoUsd.Valor);
        }

        _context.Cotizaciones.Add(cotizacion);

        const int maxReintentos = 3;
        for (var intento = 0; intento < maxReintentos; intento++)
        {
            try
            {
                await _context.SaveChangesAsync(cancellationToken);
                break;
            }
            catch (DbUpdateException ex) when (EsColisionNumeroUnico(ex) && intento < maxReintentos - 1)
            {
                _logger.LogWarning(
                    "Colisión de número de cotización {Numero} en intento {Intento}. Reintentando.",
                    cotizacion.Numero, intento + 1);
                cotizacion.Numero = await GenerarNumeroAsync(cancellationToken);
            }
        }

        if (request.ReemplazaCotizacionId is int reemplazadaId && reemplazadaId != cotizacion.Id && !string.IsNullOrWhiteSpace(usuario))
            await MarcarReemplazadaAsync(reemplazadaId, cotizacion, cancellationToken);

        if (transaccionPacto is not null)
            await transaccionPacto.CommitAsync(cancellationToken);

        _logger.LogInformation(
            "Cotizacion {Numero} guardada por {Usuario} sin crear venta.",
            cotizacion.Numero,
            cotizacion.CreatedBy);

        return (await ObtenerAsync(cotizacion.Id, cancellationToken))!;
    }

    /// <summary>
    /// R-D2 (decisión del propietario, 2026-12-15): la cotización del intento anterior de pasar a venta queda cancelada como
    /// reemplazada por la nueva, sin pedir <c>cotizaciones.cancel</c> y sin dar ese permiso: solo la que sigue emitida, guardó
    /// el mismo usuario (identificado) y es del mismo cliente que la nueva: el mismo cliente registrado o, sin cliente registrado,
    /// el mismo DNI. Si la nueva no tiene ni cliente ni DNI, no se reemplaza nada. La condición va en el propio UPDATE, así que una que se
    /// convirtió en venta o se canceló mientras tanto no se toca. No se borra ni se reescribe: conserva su contenido, el motivo
    /// nombra a la nueva y quedan la fecha y el usuario de la modificación, como en la cancelación manual. Corre en la misma
    /// transacción que el guardado de la nueva: si falla, no queda ninguna de las dos cosas.
    /// </summary>
    private async Task MarcarReemplazadaAsync(int reemplazadaId, Cotizacion nueva, CancellationToken cancellationToken)
    {
        var usuario = nueva.CreatedBy;
        var motivo = $"Reemplazada por {nueva.Numero} en un nuevo intento de pasarla a venta";
        var ahora = DateTime.UtcNow;

        var candidata = _context.Cotizaciones
            .Where(c => c.Id == reemplazadaId && !c.IsDeleted && c.Estado == EstadoCotizacion.Emitida && c.CreatedBy == usuario);
        if (nueva.ClienteId is int clienteId)
            candidata = candidata.Where(c => c.ClienteId == clienteId);
        else if (!string.IsNullOrWhiteSpace(nueva.DniClienteLibre))
        {
            var dni = nueva.DniClienteLibre;
            var tipo = nueva.TipoDocumentoClienteLibre;
            candidata = candidata.Where(c => c.ClienteId == null && c.DniClienteLibre == dni && c.TipoDocumentoClienteLibre == tipo);
        }
        else
        {
            _logger.LogInformation(
                "Cotizacion {Id} no se marcó como reemplazada por {Numero}: la nueva no identifica al cliente.", reemplazadaId, nueva.Numero);
            return;
        }

        var marcadas = await candidata
            .ExecuteUpdateAsync(s => s
                .SetProperty(c => c.Estado, EstadoCotizacion.Cancelada)
                .SetProperty(c => c.MotivoCancelacion, motivo)
                .SetProperty(c => c.UpdatedAt, ahora)
                .SetProperty(c => c.UpdatedBy, usuario), cancellationToken);

        if (marcadas == 1)
            _logger.LogInformation("Cotizacion {Id} reemplazada por {Numero} ({Usuario}).", reemplazadaId, nueva.Numero, usuario);
        else
            _logger.LogInformation(
                "Cotizacion {Id} no se marcó como reemplazada por {Numero}: no está emitida, la guardó otro usuario o es de otro cliente.",
                reemplazadaId, nueva.Numero);
    }

    /// <summary>
    /// Fase 4.9: presupuesto en USD. La simulación del guardado ya calculó con la cotización VIGENTE; si no es la que se le mostró al vendedor
    /// no se guarda y se pide reconfirmar (mismo contrato que la venta). Null para un presupuesto en pesos.
    /// </summary>
    private static Moneda.CotizacionPacto? ExigirPactoPresupuestoUsd(CotizacionCrearRequest request, CotizacionSimulacionResultado simulacion)
    {
        if (request.Simulacion.MonedaComercial != CodigoMoneda.USD)
            return null;
        if (simulacion.Moneda is not { Disponible: true, Cotizacion: { } q, CotizacionId: { } id } moneda)
        {
            var mensaje = "No se puede guardar el presupuesto en dólares: " + (simulacion.Moneda?.Motivo ?? "no hay una cotización vigente.");
            // B-9: si la causa es que no hay cotización vigente (el cálculo lo marca), se ofrece «Configurar el dólar de hoy».
            if (simulacion.Falta is { } falta)
                throw new ConfiguracionFaltanteException(falta, mensaje);
            throw new InvalidOperationException(mensaje);
        }
        var vigente = new Moneda.CotizacionPacto(q, id, moneda.Fuente ?? string.Empty, moneda.FechaUtc ?? DateTime.UtcNow);
        if (request.CotizacionPactoMostradaId != id)
            throw new Moneda.CotizacionPactoCambiadaException(
                $"La cotización del dólar cambió (ahora $ {q:N2}): los importes del presupuesto en dólares se recalcularon. Revisalos y volvé a guardar.",
                vigente);
        return vigente;
    }

    public async Task<CotizacionResultado?> ObtenerAsync(int id, CancellationToken cancellationToken = default)
    {
        var cotizacion = await _context.Cotizaciones
            .AsNoTracking()
            .Include(c => c.Cliente)
            .Include(c => c.Detalles.Where(d => !d.IsDeleted))
                .ThenInclude(d => d.ProductoUnidad)
            .Include(c => c.OpcionesPago.Where(o => !o.IsDeleted))
            .FirstOrDefaultAsync(c => c.Id == id && !c.IsDeleted, cancellationToken);

        if (cotizacion is null)
            return null;

        // Resolver venta generada por conversión si corresponde
        int? ventaConvertidaId = null;
        string? numeroVentaConvertida = null;
        if (cotizacion.Estado == EstadoCotizacion.ConvertidaAVenta)
        {
            var ventaLink = await _context.Ventas
                .AsNoTracking()
                .Where(v => v.CotizacionOrigenId == id && !v.IsDeleted)
                .Select(v => new { v.Id, v.Numero })
                .FirstOrDefaultAsync(cancellationToken);

            ventaConvertidaId = ventaLink?.Id;
            numeroVentaConvertida = ventaLink?.Numero;
        }

        return MapDetalle(cotizacion, ventaConvertidaId, numeroVentaConvertida);
    }

    public async Task<CotizacionListadoResultado> ListarAsync(
        CotizacionFiltros filtros,
        CancellationToken cancellationToken = default)
    {
        filtros ??= new CotizacionFiltros();

        var query = _context.Cotizaciones
            .AsNoTracking()
            .Include(c => c.Cliente)
            .Where(c => !c.IsDeleted);

        if (filtros.ClienteId.HasValue)
            query = query.Where(c => c.ClienteId == filtros.ClienteId.Value);

        if (filtros.Estado.HasValue)
            query = query.Where(c => c.Estado == filtros.Estado.Value);

        // Fecha se guarda en UTC; el día elegido es el día argentino.
        if (filtros.FechaDesde.HasValue)
        {
            var desdeUtc = FechaComercial.InicioDiaUtc(filtros.FechaDesde.Value);
            query = query.Where(c => c.Fecha >= desdeUtc);
        }

        if (filtros.FechaHasta.HasValue)
        {
            var hastaExclusivoUtc = FechaComercial.InicioDiaUtc(filtros.FechaHasta.Value.Date.AddDays(1));
            query = query.Where(c => c.Fecha < hastaExclusivoUtc);
        }

        if (!string.IsNullOrWhiteSpace(filtros.Busqueda))
        {
            var term = filtros.Busqueda.Trim();
            query = query.Where(c =>
                c.Numero.Contains(term) ||
                (c.NombreClienteLibre != null && c.NombreClienteLibre.Contains(term)) ||
                (c.Cliente != null && (c.Cliente.Nombre.Contains(term) || c.Cliente.Apellido.Contains(term))));
        }

        // Filtros rápidos y orden: ListadoCotizaciones. Los contadores salen antes de elegir uno, con lo demás ya filtrado.
        var hoy = _reloj.InicioDiaComercial;
        var conteos = filtros.ConConteos ? await ContarPorVistaAsync(query, hoy, cancellationToken) : null;
        if (filtros.Vista != VistaCotizaciones.Todas)
            query = query.Where(ListadoCotizaciones.EnVista(filtros.Vista, hoy));

        var total = await query.CountAsync(cancellationToken);
        var page = Math.Max(filtros.Page, 1);
        var pageSize = Math.Clamp(filtros.PageSize, 1, 100);

        var items = await ListadoCotizaciones.Ordenar(query, filtros)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(c => new CotizacionListadoItem
            {
                Id = c.Id,
                Numero = c.Numero,
                Fecha = c.Fecha,
                Estado = c.Estado,
                Cliente = c.Cliente != null
                    ? (c.Cliente.Apellido + ", " + c.Cliente.Nombre)
                    : (c.NombreClienteLibre ?? "Cliente mostrador"),
                TotalBase = c.TotalBase,
                TotalSeleccionado = c.TotalSeleccionado,
                TotalACobrar = c.TotalACobrar,
                FechaVencimiento = c.FechaVencimiento,
                MedioPagoSeleccionado = c.MedioPagoSeleccionado,
                PlanSeleccionado = c.PlanSeleccionado,
                MonedaComercial = c.MonedaComercial,
                TotalPactadoUsd = c.TotalPactadoUsd
            })
            .ToListAsync(cancellationToken);

        return new CotizacionListadoResultado
        {
            Conteos = conteos,
            Items = items,
            Total = total,
            Page = page,
            PageSize = pageSize
        };
    }

    private static async Task<ConteosCotizaciones> ContarPorVistaAsync(
        IQueryable<Cotizacion> cotizaciones, DateTime hoy, CancellationToken cancellationToken)
    {
        var vigentes = ListadoCotizaciones.EnVista(VistaCotizaciones.Vigentes, hoy);
        var porVencer = ListadoCotizaciones.EnVista(VistaCotizaciones.PorVencer, hoy);
        var vencidas = ListadoCotizaciones.EnVista(VistaCotizaciones.Vencidas, hoy);
        var pasadas = ListadoCotizaciones.EnVista(VistaCotizaciones.PasadasAVenta, hoy);
        var canceladas = ListadoCotizaciones.EnVista(VistaCotizaciones.Canceladas, hoy);

        return await cotizaciones
            .GroupBy(_ => 1)
            .Select(g => new ConteosCotizaciones(
                g.Count(),
                g.AsQueryable().Count(vigentes),
                g.AsQueryable().Count(porVencer),
                g.AsQueryable().Count(vencidas),
                g.AsQueryable().Count(pasadas),
                g.AsQueryable().Count(canceladas)))
            .FirstOrDefaultAsync(cancellationToken)
            ?? new ConteosCotizaciones(0, 0, 0, 0, 0, 0);
    }

    public async Task<CotizacionCancelacionResultado> CancelarAsync(
        int id,
        CotizacionCancelacionRequest request,
        string usuario,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var motivo = request.Motivo?.Trim();
        if (string.IsNullOrWhiteSpace(motivo))
            return CotizacionCancelacionResultado.Fallido(id, ["El motivo de cancelación es obligatorio."]);

        if (motivo.Length > 500)
            motivo = motivo[..500];

        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var cotizacion = await _context.Cotizaciones
                .FirstOrDefaultAsync(c => c.Id == id && !c.IsDeleted, cancellationToken);

            if (cotizacion is null)
                return CotizacionCancelacionResultado.Fallido(id, [$"La cotización {id} no existe."]);

            var error = ValidarEstadoCancelable(cotizacion);
            if (error is not null)
                return CotizacionCancelacionResultado.Fallido(id, [error]);

            cotizacion.Estado = EstadoCotizacion.Cancelada;
            cotizacion.MotivoCancelacion = motivo;

            await _context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            _logger.LogInformation(
                "Cotizacion {Id} cancelada por {Usuario}. Motivo: {Motivo}",
                id, usuario, motivo);

            return new CotizacionCancelacionResultado
            {
                Exitoso = true,
                CotizacionId = id,
                MotivoCancelacion = motivo
            };
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await transaction.RollbackAsync(cancellationToken);
            _logger.LogError(ex, "Error al cancelar cotización {Id}", id);
            return CotizacionCancelacionResultado.Fallido(id, ["Ocurrió un error interno al cancelar la cotización."]);
        }
    }

    private const string MotivoPendientePorCambio =
        "Cambió mientras se vencía (por ejemplo, se convirtió en venta o se canceló). No se venció; la próxima corrida la vuelve a evaluar.";

    private const string MotivoPendientePorError =
        "No se pudo vencer por un error interno. La próxima corrida la vuelve a evaluar.";

    /// <summary>
    /// A7 (decisión del propietario, 2026-12-15): cada cotización vence por separado, en su propia unidad de trabajo. La que cambió
    /// entre la lectura y su guardado (se convirtió, se canceló o la venció otra corrida) se saltea y queda pendiente, con su motivo,
    /// para la corrida siguiente; un error inesperado en una tampoco deshace las ya vencidas. La cancelación se respeta: lo ya
    /// vencido queda vencido.
    /// Vence la que terminó su día en Argentina antes de <paramref name="fechaReferenciaUtc"/>: a las 00:00 del 22 vencen las del 21 y
    /// siguen vigentes las del 22.
    /// </summary>
    public async Task<CotizacionVencimientoResultado> VencerEmitidasAsync(
        DateTime fechaReferenciaUtc,
        string usuario,
        CancellationToken cancellationToken = default)
    {
        var hoy = FechaComercial.DiaComercial(fechaReferenciaUtc);
        List<Cotizacion> candidatas;
        try
        {
            // Se leen con su versión de fila. Esa versión protege a cada una al guardarla: si otra operación la cambió después de esta
            // lectura, el UPDATE no encuentra la fila y no se vence (nunca queda convertida, o cancelada, y vencida a la vez).
            candidatas = await _context.Cotizaciones
                .Where(c => !c.IsDeleted
                    && c.Estado == EstadoCotizacion.Emitida
                    && c.FechaVencimiento < hoy)
                .OrderBy(c => c.Id)
                .ToListAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Error en VencerEmitidasAsync al buscar las cotizaciones a vencer");
            return CotizacionVencimientoResultado.Fallido(["Ocurrió un error interno al vencer cotizaciones."]);
        }

        var vencidas = new List<int>(candidatas.Count);
        var pendientes = new List<CotizacionVencimientoPendiente>();
        foreach (var cotizacion in candidatas)
        {
            cancellationToken.ThrowIfCancellationRequested();
            cotizacion.Estado = EstadoCotizacion.Vencida;
            try
            {
                // Solo esta cotización tiene cambios: SaveChanges la guarda en su propia transacción.
                await _context.SaveChangesAsync(cancellationToken);
                vencidas.Add(cotizacion.Id);
            }
            catch (Exception ex) when (ex is DbUpdateConcurrencyException || EsConflictoTransitorioDeBase(ex))
            {
                // Se suelta para que el guardado de la siguiente no la vuelva a intentar.
                _context.Entry(cotizacion).State = EntityState.Detached;
                pendientes.Add(Pendiente(cotizacion, MotivoPendientePorCambio));
                _logger.LogWarning(
                    "Cotización {Id} ({Numero}) no vencida: cambió mientras se vencía. Queda para la próxima corrida.",
                    cotizacion.Id, cotizacion.Numero);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _context.Entry(cotizacion).State = EntityState.Detached;
                pendientes.Add(Pendiente(cotizacion, MotivoPendientePorError));
                _logger.LogError(ex, "Error al vencer la cotización {Id} ({Numero}). Queda para la próxima corrida.", cotizacion.Id, cotizacion.Numero);
            }
        }

        _logger.LogInformation(
            "VencerEmitidasAsync ejecutado por {Usuario}: {CantidadEvaluadas} evaluadas, {CantidadVencidas} vencidas, {CantidadPendientes} pendientes.",
            usuario, candidatas.Count, vencidas.Count, pendientes.Count);

        return new CotizacionVencimientoResultado
        {
            Exitoso = pendientes.Count == 0,
            CantidadEvaluadas = candidatas.Count,
            CantidadVencidas = vencidas.Count,
            CotizacionesVencidasIds = vencidas,
            CantidadPendientes = pendientes.Count,
            Pendientes = pendientes,
            Errores = pendientes.Count == 0
                ? []
                : [$"Se vencieron {vencidas.Count} de {candidatas.Count} cotizaciones; "
                   + (pendientes.Count == 1 ? "quedó 1 pendiente" : $"quedaron {pendientes.Count} pendientes")
                   + " para la próxima corrida."]
        };
    }

    private static CotizacionVencimientoPendiente Pendiente(Cotizacion cotizacion, string motivo) =>
        new() { CotizacionId = cotizacion.Id, Numero = cotizacion.Numero, Motivo = motivo };

    /// <summary>
    /// Interbloqueo (1205), conflicto bajo instantáneas (3960) o falla transitoria del motor: «reintentá», no error interno. Mismo
    /// criterio que <c>CreditoService.EsConflictoTransitorioDeBase</c> y su copia en <c>PunitorioService</c> (privados). EF lo
    /// envuelve en una <see cref="InvalidOperationException"/>, por eso se recorre la cadena interna.
    /// </summary>
    private static bool EsConflictoTransitorioDeBase(Exception excepcion)
    {
        for (Exception? actual = excepcion; actual != null; actual = actual.InnerException)
        {
            if (actual is Microsoft.Data.SqlClient.SqlException sql
                && sql.Errors.Cast<Microsoft.Data.SqlClient.SqlError>().Any(e => e.Number is 1205 or 3960))
                return true;

            if (actual is System.Data.Common.DbException { IsTransient: true })
                return true;
        }

        return false;
    }

    private static string? ValidarEstadoCancelable(Cotizacion cotizacion) =>
        cotizacion.Estado switch
        {
            EstadoCotizacion.Cancelada => "La cotización ya está cancelada.",
            EstadoCotizacion.ConvertidaAVenta => "La cotización ya fue convertida a venta y no puede cancelarse.",
            EstadoCotizacion.Borrador => "Los borradores no pueden cancelarse.",
            _ => null
        };

    private async Task<string> GenerarNumeroAsync(CancellationToken cancellationToken)
    {
        await _semaphore.WaitAsync(cancellationToken);
        try
        {
            var today = _reloj.HoyComercial; // el mismo día que se muestra en Fecha
            var prefijo = await PrefijosNumeracion.ObtenerAsync(_context, TipoPrefijoNumeracion.Cotizacion);
            var prefix = $"{prefijo}-{today:yyyyMMdd}-";
            var last = await _context.Cotizaciones
                .AsNoTracking()
                .Where(c => c.Numero.StartsWith(prefix))
                .OrderByDescending(c => c.Numero)
                .Select(c => c.Numero)
                .FirstOrDefaultAsync(cancellationToken);

            var next = 1;
            if (!string.IsNullOrWhiteSpace(last) &&
                int.TryParse(last[(last.LastIndexOf('-') + 1)..], out var parsed))
            {
                next = parsed + 1;
            }

            return $"{prefix}{next:0000}";
        }
        finally
        {
            _semaphore.Release();
        }
    }

    private static bool EsColisionNumeroUnico(DbUpdateException ex)
    {
        var msg = ex.InnerException?.Message ?? ex.Message;
        return msg.Contains("UNIQUE", StringComparison.OrdinalIgnoreCase);
    }

    private static (CotizacionMedioPagoResultado Opcion, CotizacionPlanPagoResultado? Plan)? ResolverSeleccion(
        CotizacionSimulacionResultado simulacion,
        CotizacionOpcionPagoSeleccionadaRequest? request)
    {
        if (request is null)
            return null;

        foreach (var opcion in simulacion.OpcionesPago.Where(o => o.MedioPago == request.MedioPago))
        {
            var plan = opcion.Planes.FirstOrDefault(p =>
                string.Equals(p.Plan, request.Plan, StringComparison.OrdinalIgnoreCase) &&
                p.CantidadCuotas == request.CantidadCuotas);

            if (plan is not null)
                return (opcion, plan);
        }

        throw new InvalidOperationException("La opcion de pago seleccionada no coincide con la simulacion recalculada.");
    }

    private static CotizacionPagoSimulado CrearPagoSimulado(
        CotizacionMedioPagoResultado opcion,
        CotizacionPlanPagoResultado? plan,
        (CotizacionMedioPagoResultado Opcion, CotizacionPlanPagoResultado? Plan)? seleccion)
    {
        var advertencias = new List<string>();
        if (!string.IsNullOrWhiteSpace(opcion.MotivoNoDisponible))
            advertencias.Add(opcion.MotivoNoDisponible);
        if (plan?.Advertencias.Count > 0)
            advertencias.AddRange(plan.Advertencias);

        return new CotizacionPagoSimulado
        {
            MedioPago = opcion.MedioPago,
            NombreMedioPago = opcion.NombreMedioPago,
            Estado = opcion.Estado,
            Plan = NormalizarTexto(plan?.Plan, 200),
            CantidadCuotas = plan?.CantidadCuotas,
            RecargoPorcentaje = plan?.RecargoPorcentaje ?? 0m,
            DescuentoPorcentaje = plan?.DescuentoPorcentaje ?? 0m,
            InteresPorcentaje = plan?.InteresPorcentaje ?? 0m,
            TasaMensual = plan?.TasaMensual,
            CostoFinancieroTotal = plan?.CostoFinancieroTotal,
            Total = plan?.Total ?? 0m,
            ValorCuota = plan?.ValorCuota,
            Recomendado = plan?.Recomendado ?? false,
            Seleccionado = seleccion.HasValue &&
                seleccion.Value.Opcion.MedioPago == opcion.MedioPago &&
                string.Equals(seleccion.Value.Plan?.Plan, plan?.Plan, StringComparison.OrdinalIgnoreCase) &&
                seleccion.Value.Plan?.CantidadCuotas == plan?.CantidadCuotas,
            AdvertenciasJson = advertencias.Count == 0 ? null : JsonSerializer.Serialize(advertencias)
        };
    }

    internal static CotizacionResultado MapDetalle(
        Cotizacion cotizacion,
        int? ventaConvertidaId = null,
        string? numeroVentaConvertida = null)
    {
        var clienteNombre = cotizacion.Cliente is null
            ? null
            : $"{cotizacion.Cliente.Apellido}, {cotizacion.Cliente.Nombre}";

        return new CotizacionResultado
        {
            Id = cotizacion.Id,
            Numero = cotizacion.Numero,
            Fecha = cotizacion.Fecha,
            Estado = cotizacion.Estado,
            ClienteId = cotizacion.ClienteId,
            ClienteNombre = clienteNombre,
            NombreClienteLibre = cotizacion.NombreClienteLibre,
            DniClienteLibre = cotizacion.DniClienteLibre,
            TipoDocumentoClienteLibre = cotizacion.TipoDocumentoClienteLibre,
            TelefonoClienteLibre = cotizacion.TelefonoClienteLibre,
            Observaciones = cotizacion.Observaciones,
            CotizacionAplicada = cotizacion.CotizacionAplicada,
            MonedaComercial = cotizacion.MonedaComercial,
            CotizacionPactada = cotizacion.CotizacionPactada,
            CotizacionPactadaId = cotizacion.CotizacionPactadaId,
            CotizacionPactadaFuente = cotizacion.CotizacionPactadaFuente,
            CotizacionPactadaFechaUtc = cotizacion.CotizacionPactadaFechaUtc,
            TotalPactadoUsd = cotizacion.TotalPactadoUsd,
            Subtotal = cotizacion.Subtotal,
            DescuentoTotal = cotizacion.DescuentoTotal,
            TotalBase = cotizacion.TotalBase,
            MedioPagoSeleccionado = cotizacion.MedioPagoSeleccionado,
            PlanSeleccionado = cotizacion.PlanSeleccionado,
            CantidadCuotasSeleccionada = cotizacion.CantidadCuotasSeleccionada,
            TotalSeleccionado = cotizacion.TotalSeleccionado,
            ValorCuotaSeleccionada = cotizacion.ValorCuotaSeleccionada,
            Anticipo = cotizacion.Anticipo,
            FechaVencimiento = cotizacion.FechaVencimiento,
            TieneEnvio = cotizacion.TieneEnvio,
            ImporteEnvio = cotizacion.ImporteEnvio,
            TotalACobrar = cotizacion.TotalACobrar,
            TipoEnvio = cotizacion.TipoEnvio,
            ImporteArmados = cotizacion.ImporteArmados,
            EnvioIncluidoEnTotal = cotizacion.EnvioIncluidoEnTotal,
            MotivoCancelacion = cotizacion.MotivoCancelacion,
            VentaConvertidaId = ventaConvertidaId,
            NumeroVentaConvertida = numeroVentaConvertida,
            Detalles = cotizacion.Detalles
                .OrderBy(d => d.Id)
                .Select(d => new CotizacionDetalleResultado
                {
                    ProductoId = d.ProductoId,
                    CodigoProductoSnapshot = d.CodigoProductoSnapshot,
                    NombreProductoSnapshot = d.NombreProductoSnapshot,
                    Cantidad = d.Cantidad,
                    PrecioUnitarioSnapshot = d.PrecioUnitarioSnapshot,
                    PrecioUnitarioPactadoUsd = d.PrecioUnitarioPactadoUsd,
                    DescuentoPorcentajeSnapshot = d.DescuentoPorcentajeSnapshot,
                    DescuentoImporteSnapshot = d.DescuentoImporteSnapshot,
                    Subtotal = d.Subtotal,
                    TipoArmado = d.TipoArmado,
                    EntregaCajaCerrada = d.EntregaCajaCerrada,
                    ArmadoPrecioUnitario = d.ArmadoPrecioUnitario,
                    ArmadoSubtotal = d.ArmadoSubtotal,
                    ProductoUnidadId = d.ProductoUnidadId,
                    ProductoUnidadEtiqueta = d.ProductoUnidad == null
                        ? null
                        : string.IsNullOrWhiteSpace(d.ProductoUnidad.NumeroSerie)
                            ? d.ProductoUnidad.CodigoInternoUnidad
                            : $"{d.ProductoUnidad.CodigoInternoUnidad} · NS {d.ProductoUnidad.NumeroSerie}"
                })
                .ToList(),
            OpcionesPago = cotizacion.OpcionesPago
                .OrderByDescending(o => o.Seleccionado)
                .ThenBy(o => o.MedioPago)
                .ThenBy(o => o.CantidadCuotas)
                .Select(o => new CotizacionPagoSimuladoResultado
                {
                    MedioPago = o.MedioPago,
                    NombreMedioPago = o.NombreMedioPago,
                    Estado = o.Estado,
                    Plan = o.Plan,
                    CantidadCuotas = o.CantidadCuotas,
                    RecargoPorcentaje = o.RecargoPorcentaje,
                    DescuentoPorcentaje = o.DescuentoPorcentaje,
                    InteresPorcentaje = o.InteresPorcentaje,
                    TasaMensual = o.TasaMensual,
                    CostoFinancieroTotal = o.CostoFinancieroTotal,
                    Total = o.Total,
                    ValorCuota = o.ValorCuota,
                    Recomendado = o.Recomendado,
                    Seleccionado = o.Seleccionado,
                    AdvertenciasJson = o.AdvertenciasJson
                })
                .ToList()
        };
    }

    // Texto libre que se recortaba en silencio al guardar (observaciones 1000, nombre 200, teléfono 30) y una
    // fecha de vencimiento sin ningún control (pasada, o en el año 9999).
    internal static void ValidarCamposLibres(CotizacionCrearRequest request, DateTime ahoraUtc)
    {
        if (request.Observaciones?.Trim().Length > 1000)
            throw new InvalidOperationException("Las observaciones no pueden superar los 1000 caracteres.");

        var nombre = request.NombreClienteLibre ?? request.Simulacion.NombreClienteLibre;
        if (nombre?.Trim().Length > 200)
            throw new InvalidOperationException("El nombre del cliente no puede superar los 200 caracteres.");

        var telefono = request.TelefonoClienteLibre?.Trim();
        if (!string.IsNullOrEmpty(telefono))
        {
            if (telefono.Length > 30 || !telefono.Any(char.IsDigit) || telefono.Any(c => !(char.IsDigit(c) || "+()- .".Contains(c))))
                throw new InvalidOperationException("El teléfono solo admite números, espacios y + ( ) - . (hasta 30 caracteres).");
        }

        if (request.FechaVencimiento.HasValue)
        {
            var hoy = FechaComercial.DiaComercial(ahoraUtc);
            var vence = request.FechaVencimiento.Value.Date;
            if (vence < hoy || vence > hoy.AddYears(2))
                throw new InvalidOperationException("La fecha de vencimiento debe estar entre hoy y los próximos 2 años.");
        }
    }

    private static string? NormalizarTexto(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }
}
