using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;
using TheBuryProject.Services.Moneda;

namespace TheBuryProject.Services.Documentos
{
    /// <summary>
    /// Traduce las entidades internas (venta, crédito, cuotas, pago, cotización) al contexto plano
    /// que consumen plantillas y reglas. Es el único lugar que conoce el modelo de dominio.
    /// </summary>
    public class DocumentoContextoBuilder : IDocumentoContextoBuilder, IDocumentoPruebaDolaresBuilder
    {
        public const string MotivoC12 =
            "Los documentos de un crédito en dólares (contrato, pagaré, recibo) no pueden emitirse: sus textos legales no están aprobados (C-12). Solo hay vistas previas de prueba en el laboratorio.";
        public const string LeyendaPrueba =
            "DOCUMENTO DE PRUEBA — LABORATORIO — SIN VALIDEZ LEGAL NI FISCAL. Los textos de los créditos en dólares no están aprobados (C-12).";

        /// <summary>Solo mientras se arma el contexto de un crédito en dólares: las consultas ven los créditos en dólares.</summary>
        private bool _pruebaDolares;
        private readonly ICriteriosDolares? _criterios;

        private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-AR");
        private readonly AppDbContext _context;
        private readonly IPlanCuotasProyector? _proyector;
        private readonly IRelojComercial _reloj;

        public DocumentoContextoBuilder(AppDbContext context, IPlanCuotasProyector? proyector = null, IRelojComercial? reloj = null,
            ICriteriosDolares? criterios = null)
        {
            _context = context;
            _proyector = proyector;
            _reloj = reloj ?? RelojComercial.Sistema;
            _criterios = criterios;
        }

        /// <summary>
        /// Etapa 2 (C-12): los documentos de un crédito en dólares se emiten donde su criterio está abierto (laboratorio, o resuelto por el asesor
        /// legal). Sin instalación conocida, cerrado: es lo seguro.
        /// </summary>
        public static bool DocumentosEnDolaresHabilitados(ICriteriosDolares? criterios)
            => criterios is not null && criterios.MotivoCriterioPendiente(CriterioPendienteDolares.ContratosYPagares) is null;

        public async Task<DocumentoContexto> ConstruirAsync(string evento, DocumentoOrigen origen)
        {
            var info = EventosDocumentales.Obtener(evento)
                ?? throw new DocumentoException(DocumentoErrores.ContextoIncompleto, $"Evento documental desconocido: {evento}.");

            // Fase 4.5 (C-12): sin esta comprobación el filtro SoloPesosFijos haría que el crédito en dólares de la venta «desaparezca» y el documento
            // saliera como si fuera una venta sin crédito. Etapa 2: donde el criterio está abierto se arma el contexto en dólares; si no, se rechaza.
            if (!_pruebaDolares && await EsOperacionEnDolaresAsync(origen))
            {
                if (!DocumentosEnDolaresHabilitados(_criterios))
                    throw new DocumentoException(DocumentoErrores.CreditoEnDolares, MotivoC12);
                return await ConstruirConDolaresAsync(evento, origen, prueba: false);
            }

            var ctx = new DocumentoContexto { Ancla = info.Ancla };
            var empresa = await AplicarEmpresaAsync(ctx);

            switch (info.Ancla)
            {
                case AnclaDocumento.Pago:
                    var ids = origen.PagoCuotaIds is { Count: > 0 } lista
                        ? lista
                        : origen.PagoCuotaId is int unico ? new[] { unico } : throw new DocumentoException(DocumentoErrores.ContextoIncompleto, "El evento requiere un pago de cuota.");
                    await CargarPagoAsync(ctx, ids, empresa);
                    break;
                case AnclaDocumento.Cotizacion:
                    if (origen.CotizacionId is not int cotId)
                        throw new DocumentoException(DocumentoErrores.ContextoIncompleto, "El evento requiere una cotización.");
                    await CargarCotizacionAsync(ctx, cotId, empresa);
                    break;
                default:
                    if (origen.VentaId is not int ventaId)
                        throw new DocumentoException(DocumentoErrores.ContextoIncompleto, "El evento requiere una venta.");
                    await CargarVentaAsync(ctx, ventaId, empresa);
                    break;
            }

            return ctx;
        }

        /// <summary>
        /// Datos de la empresa: salen de su configuración propia (Configuración → Documentos → Empresa). Si todavía no
        /// existe se usa la plantilla de contrato vigente, que era la única fuente antes.
        /// </summary>
        private async Task<EmpresaConfiguracion?> AplicarEmpresaAsync(DocumentoContexto ctx)
        {
            var empresa = await _context.EmpresasConfiguracion.AsNoTracking().OrderBy(e => e.Id).FirstOrDefaultAsync();
            if (empresa != null)
            {
                AplicarEmpresa(ctx, empresa, null);
                await AplicarInteresMoraAsync(ctx);
                return empresa;
            }

            var plantilla = await _context.PlantillasContratoCredito
                .AsNoTracking()
                .EnUsoAl(_reloj.InicioDiaComercial)
                .FirstOrDefaultAsync();

            AplicarEmpresa(ctx, plantilla);
            await AplicarInteresMoraAsync(ctx);
            return null;
        }

        /// <summary>
        /// El interés por mora impreso sale de la configuración de punitorios vigente (la misma que devenga la deuda real),
        /// nunca de la empresa, la plantilla ni <c>ConfiguracionMora.TasaMoraBase</c>. Sin configuración activa las
        /// variables quedan vacías y las plantillas que las requieren no se emiten.
        /// </summary>
        private async Task AplicarInteresMoraAsync(DocumentoContexto ctx)
        {
            var interes = await InteresMoraContractual.ResolverAsync(_context, _reloj);
            interes.AplicarA(ctx);
        }

        public static void AplicarEmpresa(DocumentoContexto ctx, EmpresaConfiguracion? empresa, PlantillaContratoCredito? respaldo)
        {
            if (empresa == null)
            {
                AplicarEmpresa(ctx, respaldo);
                return;
            }

            ctx.Set("empresa.nombre", empresa.Nombre);
            ctx.Set("empresa.cuit", empresa.Cuit);
            ctx.Set("empresa.dni", empresa.Dni);
            ctx.Set("empresa.direccion", empresa.Domicilio);
            ctx.Set("empresa.ciudad", empresa.Ciudad);
            ctx.Set("empresa.jurisdiccion", empresa.Jurisdiccion);
            ctx.Set("empresa.nombreComercial", string.IsNullOrWhiteSpace(empresa.NombreComercial) ? empresa.Nombre : empresa.NombreComercial);
            ctx.Set("empresa.titular", empresa.Nombre);
            ctx.Set("empresa.titularDni", NumeroDocumentoTexto(empresa.TipoDocumento, empresa.Dni)); // se guarda sin puntos y se imprime como el del comprador
            ctx.Set("empresa.titularTipoDocumento", TipoDocumentoTitular(empresa.TipoDocumento));
            ctx.Set("empresa.direccionCompleta", string.IsNullOrWhiteSpace(empresa.DomicilioCompleto) ? empresa.Domicilio : empresa.DomicilioCompleto);
            ctx.Set("empresa.localidad", empresa.Ciudad);
            // Datos de empresa que no son variables de plantilla pero que el contexto necesita más adelante.
            ctx.Valores["_condicionFiscalCliente"] = empresa.CondicionFiscalClientePorDefecto;
            ctx.Valores["_pagareModo"] = empresa.PagareVencimientoModo;
            ctx.Valores["_pagareDias"] = empresa.PagareVencimientoDias;
        }

        public static void AplicarEmpresa(DocumentoContexto ctx, PlantillaContratoCredito? p)
        {
            ctx.Set("empresa.nombre", p?.NombreVendedor);
            ctx.Set("empresa.cuit", p?.CuitVendedor);
            ctx.Set("empresa.dni", p?.DniVendedor);
            ctx.Set("empresa.direccion", p?.DomicilioVendedor);
            ctx.Set("empresa.ciudad", p?.CiudadFirma);
            ctx.Set("empresa.jurisdiccion", p?.Jurisdiccion);
            ctx.Set("empresa.nombreComercial", p?.NombreVendedor);
            ctx.Set("empresa.titular", p?.NombreVendedor);
            ctx.Set("empresa.titularDni", NumeroDocumentoTexto(p?.TipoDocumentoVendedor, p?.DniVendedor));
            ctx.Set("empresa.titularTipoDocumento", TipoDocumentoTitular(p?.TipoDocumentoVendedor));
            ctx.Set("empresa.direccionCompleta", p?.DomicilioVendedor);
            ctx.Set("empresa.localidad", p?.CiudadFirma);
        }

        public static void AplicarCliente(DocumentoContexto ctx, Cliente? c)
        {
            ctx.ClienteId = c?.Id;
            var condicionFiscal = ctx.Valores.TryGetValue("_condicionFiscalCliente", out var cf) ? cf as string : null;

            ctx.Set("cliente.nombre", c?.Nombre);
            ctx.Set("cliente.apellido", c?.Apellido);
            ctx.Set("cliente.nombreCompleto", c == null ? null : NombreParaDocumento(c.Apellido, c.Nombre));
            ctx.Set("cliente.tipoDocumento", c == null ? null : TipoDocumentoTexto(c.TipoDocumento));
            ctx.Set("cliente.dni", c?.NumeroDocumento);
            ctx.Set("cliente.numeroDocumento", c == null ? null : NumeroDocumentoTexto(c.TipoDocumento, c.NumeroDocumento));
            ctx.Set("cliente.cuit", CuilHelper.Efectivo(c?.TipoDocumento, c?.NumeroDocumento, c?.CuilCuit));
            ctx.Set("cliente.direccion", c?.Domicilio);
            ctx.Set("cliente.direccionCompleta", c == null ? null : DireccionCompleta(c.Domicilio, c.Localidad, c.CodigoPostal));
            ctx.Set("cliente.localidad", c?.Localidad);
            ctx.Set("cliente.codigoPostal", c?.CodigoPostal);
            ctx.Set("cliente.telefono", c == null ? null : TelefonoCliente.Completo(c.CodigoArea, c.Telefono));
            ctx.Set("cliente.email", c?.Email);
            ctx.Set("cliente.codigo", c == null ? null : FormatoArgentino.Codigo(c.Id));
            // La condición es la del cliente (DEC-12); la de la empresa solo queda para un documento sin cliente.
            // Una condición pendiente no se imprime.
            ctx.Set("cliente.condicionFiscal", c == null ? condicionFiscal : CondicionesIva.TextoParaDocumento(c.CondicionIva));
        }

        /// <summary>"Apellido Nombre", como se imprime en los comprobantes (sin el documento que agrega ToDisplayName).</summary>
        public static string NombreParaDocumento(string? apellido, string? nombre)
            => string.Join(' ', new[] { apellido, nombre }.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x!.Trim()));

        /// <summary>«D.N.I.», «L.E.», «L.C.», «C.I.», «Pasaporte», «Documento extranjero», «CUIT», «CUIL» o «CDI» (vacío = D.N.I.);
        /// un tipo fuera del catálogo se imprime tal cual.</summary>
        public static string TipoDocumentoTexto(string? tipo) => TiposDocumentoIdentidad.TextoImpreso(tipo);

        /// <summary>
        /// Titular de la empresa o vendedor: un DNI (o sin tipo) se sigue imprimiendo «DNI», como antes de los tipos de documento;
        /// los demás, igual que el del comprador («L.E.», «Pasaporte», «Documento extranjero»).
        /// </summary>
        private static string TipoDocumentoTitular(string? tipo) =>
            TiposDocumentoIdentidad.BuscarODni(tipo)?.Codigo == TiposDocumentoIdentidad.Dni ? "DNI" : TiposDocumentoIdentidad.TextoImpreso(tipo);

        /// <summary>DNI, LE y LC de solo dígitos se imprimen con puntos (7.701.419); cualquier otro documento, tal cual.</summary>
        public static string NumeroDocumentoTexto(string? tipo, string? numero) => TiposDocumentoIdentidad.NumeroParaMostrar(tipo, numero);

        /// <summary>"9 DE JULIO SEC QUINTAS N°: S/N - ABBOTT (7228)": domicilio, localidad y código postal cuando existen.</summary>
        public static string DireccionCompleta(string? domicilio, string? localidad, string? codigoPostal)
        {
            var texto = (domicilio ?? string.Empty).Trim();
            if (!string.IsNullOrWhiteSpace(localidad))
                texto = texto.Length == 0 ? localidad.Trim() : $"{texto} - {localidad.Trim()}";
            if (!string.IsNullOrWhiteSpace(codigoPostal))
                texto = $"{texto} ({codigoPostal.Trim()})".Trim();
            return texto;
        }

        public static void AplicarFiador(DocumentoContexto ctx, Garante? g)
        {
            var gc = g?.GaranteCliente;
            var tipo = gc?.TipoDocumento ?? g?.TipoDocumento;
            var numero = gc?.NumeroDocumento ?? g?.NumeroDocumento;
            var domicilio = gc?.Domicilio ?? g?.Domicilio;

            ctx.Set("fiador.existe", g != null);
            ctx.Set("fiador.nombreCompleto", g == null ? null : (gc != null ? NombreParaDocumento(gc.Apellido, gc.Nombre) : NombreParaDocumento(g.Apellido, g.Nombre)));
            ctx.Set("fiador.dni", g == null ? null : numero);
            // Un fiador que no es cliente puede no tener tipo (la columna lo admite): se imprime como lo hacía el contrato por
            // defecto, «D.N.I.» con el número tal cual, para que el texto con {{fiador.tipoDocumento}} no quede «y  N° …».
            var sinTipo = string.IsNullOrWhiteSpace(tipo);
            ctx.Set("fiador.tipoDocumento", g == null ? null : sinTipo ? "D.N.I." : TipoDocumentoTexto(tipo));
            ctx.Set("fiador.numeroDocumento", g == null ? null : sinTipo ? (numero ?? string.Empty).Trim() : NumeroDocumentoTexto(tipo, numero));
            ctx.Set("fiador.direccion", g == null ? null : domicilio);
            ctx.Set("fiador.direccionCompleta", g == null ? null : DireccionCompleta(domicilio, gc?.Localidad, gc?.CodigoPostal));
            ctx.Set("fiador.relacion", g?.Relacion);
        }

        public static void AplicarOperacion(DocumentoContexto ctx, string? numero, DateTime fecha)
        {
            ctx.Set("operacion.numero", numero);
            ctx.Set("operacion.fecha", fecha.Date);
            ctx.Set("operacion.fechaTexto", FormatoArgentino.FechaTexto(fecha));
            ctx.Set("operacion.dia", fecha.Day);
            ctx.Set("operacion.mesTexto", FormatoArgentino.MesTexto(fecha.Month));
            ctx.Set("operacion.anio", fecha.Year);
        }

        public static void AplicarProductos(DocumentoContexto ctx, IEnumerable<Dictionary<string, object?>> productos)
        {
            var lista = productos.ToList();
            ctx.Colecciones["productos"] = lista;
            ctx.Set("venta.cantidadProductos", lista.Count);
            ctx.Set("venta.productosDetalle", string.Join(Environment.NewLine,
                lista.Select(p => $"{p["cantidadTexto"]} x {p["descripcion"]} ({p["codigo"]}) - {PlantillaRenderer.Formatear(p["subtotal"])}")));
        }

        public static void AplicarCuotas(DocumentoContexto ctx, IEnumerable<Dictionary<string, object?>> cuotas)
        {
            var lista = cuotas.ToList();
            ctx.Colecciones["cuotas"] = lista;
            ctx.Set("credito.planCuotasDetalle", string.Join(Environment.NewLine,
                lista.Select(c => $"Cuota {c["numero"]}: vence {PlantillaRenderer.Formatear(c["vencimiento"])} - {PlantillaRenderer.Formatear(c["importe"])}")));
        }

        /// <summary>
        /// Saldo financiado, entrega inicial y vencimiento del pagaré a partir de las cuotas YA cargadas (llamar después de
        /// <see cref="AplicarCuotas"/>). El saldo financiado es la suma de las cuotas del crédito; la entrega es el anticipo
        /// (venta menos monto financiado) y nunca se cuenta como deuda ni se mezcla con las cuotas.
        /// </summary>
        public static void AplicarFinanciacion(DocumentoContexto ctx, decimal entrega, DateTime fechaOperacion)
        {
            var cuotas = ctx.Colecciones.TryGetValue("cuotas", out var c) ? c : new List<Dictionary<string, object?>>();
            var saldo = cuotas.Sum(x => (decimal)x["importe"]!);

            entrega = Math.Max(0m, entrega);
            ctx.Set("credito.entregaInicial", entrega);
            ctx.Set("credito.entregaInicialFormato", FormatoArgentino.Importe(entrega));
            ctx.Set("credito.tieneEntrega", entrega > 0m);

            ctx.Set("credito.saldoFinanciado", cuotas.Count == 0 ? null : saldo);
            ctx.Set("credito.saldoFinanciadoFormato", cuotas.Count == 0 ? null : FormatoArgentino.Importe(saldo));
            ctx.Set("credito.saldoFinanciadoLetras", cuotas.Count == 0 ? null : NumeroALetras.Importe(saldo));

            var modo = ctx.Valores.TryGetValue("_pagareModo", out var m) ? m as string : null;
            var dias = ctx.Valores.TryGetValue("_pagareDias", out var d) ? d as int? : null;
            var vence = ResolverVencimientoPagare(modo, dias, cuotas, fechaOperacion);
            ctx.Set("pagare.fechaDefinida", vence != null);
            ctx.Set("pagare.fechaVencimiento", vence);
            ctx.Set("pagare.fechaVencimientoTexto", vence == null ? null : FormatoArgentino.FechaTexto(vence.Value));
        }

        /// <summary>
        /// Vencimiento del pagaré según la estrategia configurada en la empresa. Sin estrategia definida devuelve null:
        /// nunca se supone primera cuota, última cuota ni un plazo fijo.
        /// </summary>
        public static DateTime? ResolverVencimientoPagare(string? modo, int? dias, IReadOnlyList<Dictionary<string, object?>> cuotas, DateTime fechaOperacion)
        {
            switch (modo)
            {
                case PagareVencimientoModos.PrimeraCuota when cuotas.Count > 0:
                    return cuotas.Min(x => (DateTime)x["vencimiento"]!).Date;
                case PagareVencimientoModos.UltimaCuota when cuotas.Count > 0:
                    return cuotas.Max(x => (DateTime)x["vencimiento"]!).Date;
                case PagareVencimientoModos.DiasDesdeOperacion when dias is > 0:
                    return fechaOperacion.Date.AddDays(dias.Value);
                default:
                    return null;
            }
        }

        public static Dictionary<string, object?> ItemProducto(
            string? codigo, string? marca, string descripcion, decimal cantidad, decimal precio, decimal subtotal,
            int? productoId = null, string? subRubro = null)
            => new(StringComparer.OrdinalIgnoreCase)
            {
                ["codigo"] = codigo ?? string.Empty,
                ["codigoNumerico"] = productoId?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
                ["codigoAlfa"] = codigo ?? string.Empty,
                ["marca"] = marca ?? string.Empty,
                ["subRubro"] = subRubro ?? string.Empty,
                ["descripcion"] = descripcion,
                ["detalle"] = string.IsNullOrWhiteSpace(marca) ? descripcion : $"{marca.Trim()} - {descripcion}",
                // Como texto: un número con decimales se escribe como plata y las plantillas de presupuesto y remito decían «$ 2,00 x …».
                ["cantidad"] = CantidadTexto(cantidad),
                ["cantidadTexto"] = CantidadTexto(cantidad),
                ["precio"] = precio,
                ["subtotal"] = subtotal
            };

        /// <summary>2 (no "$ 2,00"): entero si es entero, con decimales solo si los tiene.</summary>
        public static string CantidadTexto(decimal cantidad)
            => cantidad == Math.Truncate(cantidad) ? ((long)cantidad).ToString(CultureInfo.InvariantCulture) : cantidad.ToString("0.##", Cultura);

        public static Dictionary<string, object?> ItemCuota(int numero, decimal importe, decimal capital, decimal interes, DateTime vencimiento, string estado)
            => new(StringComparer.OrdinalIgnoreCase)
            {
                ["numero"] = numero,
                ["numeroFormateado"] = FormatoArgentino.NumeroDosDigitos(numero),
                ["importe"] = importe,
                ["importeFormato"] = FormatoArgentino.Importe(importe),
                ["capital"] = capital,
                ["interes"] = interes,
                ["vencimiento"] = vencimiento.Date,
                ["estado"] = estado
            };

        /// <summary>Condición de pago en texto para comprobantes: "Crédito", "Efectivo", "Tarjeta Débito"…</summary>
        public static string CondicionPagoTexto(TipoPago tipo)
        {
            if (tipo == TipoPago.CreditoPersonal)
                return "Crédito";

            var display = typeof(TipoPago).GetField(tipo.ToString())?.GetCustomAttribute<DisplayAttribute>()?.Name;
            return display ?? tipo.ToString();
        }

        private IQueryable<Venta> VentaCompleta()
            => (_pruebaDolares ? _context.Ventas.ConCreditosEnDolares() : _context.Ventas)
                .AsNoTracking()
                .Include(v => v.Cliente)
                .Include(v => v.Credito).ThenInclude(c => c!.Garante).ThenInclude(g => g!.GaranteCliente)
                .Include(v => v.Credito).ThenInclude(c => c!.Cuotas.Where(cu => !cu.IsDeleted).OrderBy(cu => cu.NumeroCuota))
                .Include(v => v.Detalles.Where(d => !d.IsDeleted)).ThenInclude(d => d.Producto).ThenInclude(p => p!.Marca)
                .Include(v => v.Detalles.Where(d => !d.IsDeleted)).ThenInclude(d => d.Producto).ThenInclude(p => p!.Subcategoria)
                .Include(v => v.Detalles.Where(d => !d.IsDeleted)).ThenInclude(d => d.Producto).ThenInclude(p => p!.Categoria)
                .Include(v => v.AperturaCaja).ThenInclude(a => a!.Caja)
                .Include(v => v.VendedorUser)
                .AsSplitQuery();

        private async Task CargarVentaAsync(DocumentoContexto ctx, int ventaId, EmpresaConfiguracion? empresa)
        {
            var venta = await VentaCompleta().FirstOrDefaultAsync(v => v.Id == ventaId && !v.IsDeleted)
                ?? throw new DocumentoException(DocumentoErrores.ContextoIncompleto, $"No existe la venta {ventaId}.");

            ctx.VentaId = venta.Id;
            ctx.ClaveAncla = $"venta:{venta.Id}";
            ctx.CreditoId = venta.CreditoId;

            await AplicarVentaAsync(ctx, venta);
        }

        /// <summary>Cliente, venta, productos, envío y crédito de una venta (también lo usa el contexto de un pago).</summary>
        private async Task AplicarVentaAsync(DocumentoContexto ctx, Venta venta)
        {
            AplicarCliente(ctx, venta.Cliente);
            AplicarOperacion(ctx, venta.Numero, FechaComercial.AComercial(venta.FechaVenta));

            ctx.Set("venta.numero", venta.Numero);
            ctx.Set("venta.fecha", FechaComercial.DiaComercial(venta.FechaVenta));
            ctx.Set("venta.total", venta.Total);
            ctx.Set("venta.subtotal", venta.Subtotal);
            ctx.Set("venta.tipoPago", venta.TipoPago.ToString());
            ctx.Set("venta.condicionPago", CondicionPagoTexto(venta.TipoPago));
            ctx.Set("venta.sucursal", venta.VendedorUser?.Sucursal);
            ctx.Set("venta.caja", venta.AperturaCaja?.Caja?.Nombre);

            AplicarProductos(ctx, venta.Detalles.OrderBy(d => d.Id).Select(d => ItemProducto(
                VentaDetalleProductoSnapshot.ResolverCodigo(d),
                d.Producto?.Marca?.Nombre,
                VentaDetalleProductoSnapshot.ResolverNombre(d),
                d.Cantidad,
                d.PrecioUnitario,
                d.SubtotalFinal > 0m ? d.SubtotalFinal : d.Subtotal,
                d.ProductoId,
                d.Producto?.Subcategoria?.Nombre ?? d.Producto?.Categoria?.Nombre)));

            var envio = await _context.VentaEnvios.AsNoTracking().FirstOrDefaultAsync(e => e.VentaId == venta.Id && !e.IsDeleted);
            ctx.Set("venta.conEnvio", envio != null);
            ctx.Set("entrega.fecha", envio?.FechaEntregaReal?.Date);
            ctx.Set("entrega.direccion", envio == null ? null : string.Join(", ", new[] { envio.Domicilio, envio.Localidad, envio.Provincia }.Where(x => !string.IsNullOrWhiteSpace(x))));
            ctx.Set("entrega.destinatario", envio?.Destinatario);

            await AplicarCreditoAsync(ctx, venta);
        }

        private async Task AplicarCreditoAsync(DocumentoContexto ctx, Venta venta)
        {
            var credito = venta.Credito;
            var plan = credito == null ? Array.Empty<PlanCuotaProyectada>() as IReadOnlyList<PlanCuotaProyectada>
                : _proyector != null ? await _proyector.ObtenerPlanAsync(venta, credito)
                : credito.Cuotas.Where(c => !c.IsDeleted).OrderBy(c => c.NumeroCuota)
                    .Select(c => new PlanCuotaProyectada(c.NumeroCuota, c.MontoCapital, c.MontoInteres, c.MontoTotal, c.FechaVencimiento, c.Estado.ToString())).ToList();

            AplicarDatosCredito(ctx, credito, plan);
            AplicarFinanciacion(ctx, credito == null ? 0m : venta.Total - credito.MontoAprobado, FechaComercial.AComercial(venta.FechaVenta));
        }

        public static void AplicarDatosCredito(DocumentoContexto ctx, Credito? credito, IEnumerable<PlanCuotaProyectada> plan)
        {
            ctx.Set(DocumentoDolares.Marca, false);   // un crédito en dólares lo pone en true después (AplicarDolaresAsync)
            ctx.Set("credito.numero", credito?.Numero);
            ctx.Set("credito.total", credito?.TotalAPagar);
            ctx.Set("credito.saldo", credito?.SaldoPendiente);
            ctx.Set("credito.montoFinanciado", credito?.MontoAprobado);
            ctx.Set("credito.cantidadCuotas", credito?.CantidadCuotas);
            ctx.Set("credito.importeCuota", credito?.MontoCuota);
            ctx.Set("credito.fechaPrimeraCuota", credito?.FechaPrimeraCuota?.Date);
            ctx.Set("credito.requiereFiador", credito?.RequiereGarante ?? false);

            AplicarFiador(ctx, credito?.Garante);
            AplicarCuotas(ctx, plan.Select(c => ItemCuota(c.Numero, c.Total, c.Capital, c.Interes, c.Vencimiento, c.Estado)));
        }

        private async Task CargarPagoAsync(DocumentoContexto ctx, IReadOnlyList<int> pagoCuotaIds, EmpresaConfiguracion? empresa)
        {
            var ids = pagoCuotaIds.Distinct().OrderBy(i => i).ToList();
            var pagos = await (_pruebaDolares ? _context.PagosCuota.ConCreditosEnDolares() : _context.PagosCuota)
                .AsNoTracking()
                .Where(p => ids.Contains(p.Id) && !p.IsDeleted)
                .OrderBy(p => p.Id)
                .ToListAsync();
            if (pagos.Count != ids.Count)
                throw new DocumentoException(DocumentoErrores.ContextoIncompleto, $"No existe el pago {string.Join(", ", ids.Except(pagos.Select(p => p.Id)))}.");

            var pago = pagos[0];   // el pago ancla da la identidad (idempotencia) y la operación principal del recibo

            var cuotaIds = pagos.Select(p => p.CuotaId).Distinct().ToList();
            var cuotas = await (_pruebaDolares ? _context.Cuotas.ConCreditosEnDolares() : _context.Cuotas).AsNoTracking().Where(c => cuotaIds.Contains(c.Id)).ToListAsync();
            var cuota = cuotas.FirstOrDefault(c => c.Id == pago.CuotaId)
                ?? throw new DocumentoException(DocumentoErrores.ContextoIncompleto, $"El pago {pago.Id} no tiene cuota.");

            // El crédito se carga aparte: Cuota→Credito→Cuotas sería un ciclo (no admitido en consultas sin tracking).
            var creditoIds = cuotas.Select(c => c.CreditoId).Distinct().ToList();
            var creditos = await (_pruebaDolares ? _context.Creditos.ConCreditosEnDolares() : _context.Creditos)
                .AsNoTracking()
                .Include(c => c.Cliente)
                .Include(c => c.Garante).ThenInclude(g => g!.GaranteCliente)
                .Include(c => c.Cuotas.Where(cu => !cu.IsDeleted).OrderBy(cu => cu.NumeroCuota))
                .Where(c => creditoIds.Contains(c.Id))
                .AsSplitQuery()
                .ToListAsync();
            var credito = creditos.FirstOrDefault(c => c.Id == cuota.CreditoId)
                ?? throw new DocumentoException(DocumentoErrores.ContextoIncompleto, $"La cuota {cuota.Id} no tiene crédito.");

            var numerosOperacion = await _context.Ventas.AsNoTracking()
                .Where(v => v.CreditoId != null && creditoIds.Contains(v.CreditoId.Value) && !v.IsDeleted)
                .Select(v => new { CreditoId = v.CreditoId!.Value, v.Numero })
                .ToListAsync();

            var venta = await VentaCompleta().FirstOrDefaultAsync(v => v.CreditoId == credito.Id && !v.IsDeleted);

            ctx.PagoCuotaId = pago.Id;
            ctx.PagoCuotaIds.AddRange(ids);
            ctx.CuotaId = cuota.Id;
            ctx.CreditoId = credito.Id;
            ctx.VentaId = venta?.Id;
            ctx.ClaveAncla = $"pago:{pago.Id}";

            // La operación completa está disponible para el recibo y para las condiciones (venta.*, credito.*, fiador.*, cuotas).
            if (venta != null)
            {
                await AplicarVentaAsync(ctx, venta);
            }
            else
            {
                AplicarCliente(ctx, credito.Cliente);
                AplicarDatosCredito(ctx, credito, credito.Cuotas.Where(c => !c.IsDeleted).OrderBy(c => c.NumeroCuota)
                    .Select(c => new PlanCuotaProyectada(c.NumeroCuota, c.MontoCapital, c.MontoInteres, c.MontoTotal, c.FechaVencimiento, c.Estado.ToString())));
                AplicarFinanciacion(ctx, 0m, credito.FechaSolicitud);
            }

            var total = pagos.Sum(p => p.ImporteTotal);
            ctx.Set("pago.numero", pago.Id.ToString(CultureInfo.InvariantCulture));
            ctx.Set("pago.fecha", pago.FechaPagoComercial.ToDateTime(TimeOnly.MinValue));
            ctx.Set("pago.confirmado", pagos.All(p => p.Estado == EstadoPagoCuota.Aplicado));
            ctx.Set("pago.importe", total);
            ctx.Set("pago.importeTotal", total);
            ctx.Set("pago.importeTotalFormato", FormatoArgentino.Importe(total));
            ctx.Set("pago.importeTotalLetras", NumeroALetras.Importe(total));
            ctx.Set("pago.importeEnLetras", NumeroALetras.Importe(total));
            ctx.Set("pago.medioPago", string.Join(", ", pagos.Select(p => p.MedioPago).Where(m => !string.IsNullOrWhiteSpace(m)).Distinct()));
            // Recargo/descuento del medio de pago: se lee del movimiento de caja que registró el cobro
            // (no se recalcula). ImporteTotal del pago es siempre el importe base, sin el recargo.
            var movimientoIds = pagos.Where(p => p.MovimientoCajaId.HasValue).Select(p => p.MovimientoCajaId!.Value).Distinct().ToList();
            var recargoMedio = movimientoIds.Count == 0
                ? 0m
                : (await _context.MovimientosCaja.AsNoTracking()
                    .Where(m => movimientoIds.Contains(m.Id))
                    .Select(m => (m.RecargoMedioPago ?? 0m) - (m.DescuentoMedioPago ?? 0m))
                    .ToListAsync()).Sum();
            var totalCobrado = total + recargoMedio;
            ctx.Set("pago.tieneRecargo", recargoMedio > 0m);
            ctx.Set("pago.recargoMedioPago", recargoMedio);
            ctx.Set("pago.recargoMedioPagoFormato", FormatoArgentino.Importe(recargoMedio));
            var porcentajeAjuste = total > 0m ? Math.Round(recargoMedio * 100m / total, 2, MidpointRounding.AwayFromZero) : 0m;
            ctx.Set("pago.recargoPorcentajeFormato", recargoMedio > 0m
                ? porcentajeAjuste.ToString("0.##", new CultureInfo("es-AR"))
                : string.Empty);
            // Ajuste del medio de pago con signo: recargo (+) o descuento (-). Lo usa la plantilla para no ocultar descuentos.
            ctx.Set("pago.tieneAjusteMedioPago", recargoMedio != 0m);
            ctx.Set("pago.ajusteMedioPagoEtiqueta", TheBuryProject.ViewModels.PagoCuota.PagoCuotaAjusteTexto.Etiqueta(porcentajeAjuste, recargoMedio));
            ctx.Set("pago.ajusteMedioPagoFormato", FormatoArgentino.Importe(Math.Abs(recargoMedio)));
            ctx.Set("pago.totalCobrado", totalCobrado);
            ctx.Set("pago.totalCobradoFormato", FormatoArgentino.Importe(totalCobrado));
            ctx.Set("pago.totalCobradoLetras", NumeroALetras.Importe(totalCobrado));
            ctx.Set("pago.importeCuota", pagos.Sum(p => p.ImporteAplicadoCuota ?? 0m));
            ctx.Set("pago.importePunitorio", pagos.Sum(p => p.ImporteAplicadoPunitorio ?? 0m));
            ctx.Set("cuota.numero", cuota.NumeroCuota);
            ctx.Set("cuota.vencimiento", cuota.FechaVencimiento.Date);
            ctx.Set("cuota.estado", cuota.Estado.ToString());

            // Valores recibidos: un renglón por medio de pago realmente registrado (el ERP no guarda datos de cheque).
            ctx.Colecciones["medios"] = pagos
                .GroupBy(p => string.IsNullOrWhiteSpace(p.MedioPago) ? "Sin especificar" : p.MedioPago!.Trim())
                .Select(g => new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase)
                {
                    ["descripcion"] = g.Key,
                    ["numeroCheque"] = string.Empty,
                    ["banco"] = string.Empty,
                    ["observaciones"] = string.Empty,
                    ["fechaVencimiento"] = string.Empty,
                    ["importeFormato"] = FormatoArgentino.Importe(g.Sum(p => p.ImporteTotal))
                })
                .ToList();

            // Aplicado a: una línea por cuota cobrada, con su número real sobre el total de su crédito.
            ctx.Colecciones["imputaciones"] = pagos.Select(p =>
            {
                var c = cuotas.First(x => x.Id == p.CuotaId);
                var cr = creditos.First(x => x.Id == c.CreditoId);
                return new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase)
                {
                    ["fecha"] = p.FechaPagoComercial.ToDateTime(TimeOnly.MinValue),
                    ["cuotaNumero"] = c.NumeroCuota,
                    ["cuotasTotal"] = cr.CantidadCuotas,
                    ["operacionNumero"] = numerosOperacion.FirstOrDefault(n => n.CreditoId == cr.Id)?.Numero ?? cr.Numero,
                    ["importeFormato"] = FormatoArgentino.Importe(p.ImporteTotal)
                };
            }).ToList();
        }

        // ------------------------------------------------------------------ fase 4.5: créditos en dólares

        public async Task<bool> EsOperacionEnDolaresAsync(DocumentoOrigen origen)
        {
            if (origen.VentaId is int ventaId)
            {
                var creditoId = await _context.Ventas.AsNoTracking().Where(v => v.Id == ventaId).Select(v => v.CreditoId).FirstOrDefaultAsync();
                if (creditoId is int id && await _context.Creditos.ConCreditosEnDolares().AsNoTracking()
                        .AnyAsync(c => c.Id == id && c.Modalidad == ModalidadCredito.Dolares))
                    return true;
            }

            var pagoIds = origen.PagoCuotaIds is { Count: > 0 } lista ? lista.ToList()
                : origen.PagoCuotaId is int unico ? new List<int> { unico } : new List<int>();
            return pagoIds.Count > 0 && await _context.PagosCuota.ConCreditosEnDolares().AsNoTracking()
                .AnyAsync(p => pagoIds.Contains(p.Id) && p.Cuota.Credito.Modalidad == ModalidadCredito.Dolares);
        }

        public async Task<DocumentoContexto?> ConstruirPruebaDolaresDeCreditoAsync(int creditoId)
        {
            var ventaId = await _context.Ventas.ConCreditosEnDolares().AsNoTracking()
                .Where(v => v.CreditoId == creditoId && !v.IsDeleted && v.Credito!.Modalidad == ModalidadCredito.Dolares)
                .Select(v => (int?)v.Id)
                .FirstOrDefaultAsync();
            return ventaId is int id
                ? await ConstruirPruebaDolaresAsync(EventosDocumentales.ContratoCreditoSolicitado, new DocumentoOrigen { VentaId = id })
                : null;
        }

        public async Task<DocumentoContexto> ConstruirPruebaDolaresAsync(string evento, DocumentoOrigen origen)
        {
            if (!await EsOperacionEnDolaresAsync(origen))
                throw new DocumentoException(DocumentoErrores.Operacion, "La vista previa de prueba en dólares es solo para operaciones de créditos en dólares.");

            return await ConstruirConDolaresAsync(evento, origen, prueba: true);
        }

        private async Task<DocumentoContexto> ConstruirConDolaresAsync(string evento, DocumentoOrigen origen, bool prueba)
        {
            _pruebaDolares = true;
            try
            {
                var ctx = await ConstruirAsync(evento, origen);
                if (ctx.CreditoId is int creditoId)
                    await AplicarDolaresAsync(ctx, creditoId, prueba, await PlanProyectadoAsync(ctx, creditoId));
                return ctx;
            }
            finally
            {
                _pruebaDolares = false;
            }
        }

        /// <summary>Antes de confirmar la venta el crédito todavía no tiene cuotas: el plan en dólares es el proyectado (el mismo que luego se persiste).</summary>
        private async Task<IReadOnlyList<PlanCuotaProyectada>?> PlanProyectadoAsync(DocumentoContexto ctx, int creditoId)
        {
            if (_proyector is null || ctx.VentaId is not int ventaId
                || await _context.Cuotas.ConCreditosEnDolares().AnyAsync(c => c.CreditoId == creditoId && !c.IsDeleted))
                return null;
            var venta = await VentaCompleta().FirstOrDefaultAsync(v => v.Id == ventaId && !v.IsDeleted);
            return venta?.Credito is { } credito ? await _proyector.ObtenerPlanAsync(venta, credito) : null;
        }

        /// <summary>
        /// Etapa 2 (C-12): datos en dólares sobre un contexto ya armado en pesos (lo usa el contrato, que arma el suyo desde su snapshot y le pasa el
        /// plan del snapshot: el documento muestra exactamente lo que el contrato registró).
        /// </summary>
        public Task AplicarCreditoEnDolaresAsync(DocumentoContexto ctx, int creditoId, IReadOnlyList<PlanCuotaProyectada> plan)
            => AplicarDolaresAsync(ctx, creditoId, prueba: false, plan);

        /// <summary>
        /// Datos en dólares de un documento de prueba (C-12, estructura seleccionada): capital y plan en US$, anticipo en pesos (ya cargado como entrega inicial),
        /// cotización de origen con su fecha, equivalente INFORMATIVO en pesos a esa cotización (no es deuda en pesos) y, por cada cobro, los pesos efectivamente
        /// cobrados, los dólares cancelados y la cotización de ese cobro. Los importes en pesos congelados del crédito se vacían para que nadie los lea como deuda.
        /// </summary>
        private async Task AplicarDolaresAsync(DocumentoContexto ctx, int creditoId, bool prueba, IReadOnlyList<PlanCuotaProyectada>? planProyectado)
        {
            var credito = await _context.Creditos.ConCreditosEnDolares().AsNoTracking()
                .Include(c => c.Cuotas.Where(cu => !cu.IsDeleted).OrderBy(cu => cu.NumeroCuota)).ThenInclude(cu => cu.Pagos)
                .AsSplitQuery()
                .FirstAsync(c => c.Id == creditoId);
            var cuotas = credito.Cuotas.Where(c => !c.IsDeleted).OrderBy(c => c.NumeroCuota).ToList();
            // Etapa 2: sin cuotas todavía (contrato antes de confirmar), el plan proyectado hace de cuotas pendientes.
            var proyectadas = cuotas.Count == 0 && planProyectado is { Count: > 0 }
                ? planProyectado.Select(p => new Cuota
                {
                    NumeroCuota = p.Numero, FechaVencimiento = p.Vencimiento, Estado = EstadoCuota.Pendiente,
                    MontoCapitalUsd = p.Capital, MontoInteresUsd = p.Interes, MontoGastosUsd = p.Gastos, MontoTotalUsd = p.Total, MontoPagadoUsd = 0m
                }).ToList()
                : null;
            if (proyectadas is not null)
                cuotas = proyectadas;
            var origen = credito.TipoCambioOrigen ?? 0m;
            var capitalUsd = credito.MontoFinanciadoUsd ?? 0m;
            var equivalenteOrigen = origen > 0m ? CreditoDolaresCalculador.ImporteEnPesos(capitalUsd, origen) : (decimal?)null;
            // Mientras C-12 no esté resuelto, todo documento de un crédito en dólares es provisorio (y la vista previa, además, de prueba).
            var provisorio = prueba || !CriteriosPendientesDolares.Registro[CriterioPendienteDolares.ContratosYPagares].Resuelto;
            var totalUsd = cuotas.Sum(c => c.MontoTotalUsd ?? 0m);

            ctx.Set("documento.esPrueba", prueba);
            ctx.Set("documento.leyendaPrueba", prueba ? LeyendaPrueba : null);
            ctx.Set(DocumentoDolares.MarcaProvisoria, !prueba && provisorio);
            ctx.Set("documento.leyendaProvisoria", !prueba && provisorio ? DocumentoDolares.LeyendaProvisoria : null);
            ctx.Set(DocumentoDolares.Marca, true);
            ctx.Set("credito.modalidad", "Dólares");
            ctx.Set("credito.capitalUsd", capitalUsd);
            ctx.Set("credito.capitalUsdFormato", FormatoUsd.Texto(capitalUsd));
            ctx.Set("credito.totalUsd", totalUsd);
            ctx.Set("credito.totalUsdFormato", FormatoUsd.Texto(totalUsd));
            ctx.Set("credito.totalUsdLetras", NumeroALetras.ImporteDolares(totalUsd));
            ctx.Set("credito.importeCuotaUsd", cuotas.FirstOrDefault()?.MontoTotalUsd);
            ctx.Set("credito.importeCuotaUsdFormato", cuotas.FirstOrDefault()?.MontoTotalUsd is { } primera ? FormatoUsd.Texto(primera) : null);
            ctx.Set("credito.fechaPrimeraCuota", cuotas.FirstOrDefault()?.FechaVencimiento.Date ?? credito.FechaPrimeraCuota?.Date);
            ctx.Set("credito.saldoUsd", credito.SaldoPendienteUsd ?? 0m);
            ctx.Set("credito.saldoUsdFormato", FormatoUsd.Texto(credito.SaldoPendienteUsd ?? 0m));
            // Cierre 4.7: SaldoPendienteUsd es el capital pendiente; lo que resta pagar de las cuotas incluye interés y gastos financiados.
            var saldoCuotasUsd = cuotas.Where(c => c.Estado != EstadoCuota.Cancelada).Sum(c => Math.Max(0m, (c.MontoTotalUsd ?? 0m) - (c.MontoPagadoUsd ?? 0m)));
            ctx.Set("credito.saldoCuotasUsd", saldoCuotasUsd);
            ctx.Set("credito.saldoCuotasUsdFormato", FormatoUsd.Texto(saldoCuotasUsd));
            // 4.7: componentes del plan en dólares por separado (capital, interés y gastos financiados) y condiciones de pago, para las plantillas.
            var interesUsd = cuotas.Sum(c => c.MontoInteresUsd ?? 0m);
            // Cierre 4.7 (navegador): antes de confirmar todavía no hay cuotas; los gastos financiados son los del crédito (convertidos una vez al configurarlo).
            var gastosUsd = cuotas.Count > 0 ? cuotas.Sum(c => c.MontoGastosUsd ?? 0m) : credito.GastosAdministrativosUsd ?? 0m;
            ctx.Set("credito.interesUsd", interesUsd);
            ctx.Set("credito.interesUsdFormato", FormatoUsd.Texto(interesUsd));
            ctx.Set("credito.gastosUsd", gastosUsd);
            ctx.Set("credito.gastosUsdFormato", FormatoUsd.Texto(gastosUsd));
            ctx.Set("credito.gastosDeclaradosPesos", credito.GastosAdministrativos);
            ctx.Set("credito.gastosDeclaradosFormato", FormatoArgentino.Importe(credito.GastosAdministrativos));
            ctx.Set("credito.gastosFinanciados", credito.GastosAdministrativosUsd is > 0m);
            ctx.Set("credito.tasaUsd", credito.TasaInteresAplicada);
            ctx.Set("credito.cantidadCuotas", credito.CantidadCuotas);
            ctx.Set("credito.condicionesPago",
                $"{credito.CantidadCuotas} cuota{(credito.CantidadCuotas == 1 ? "" : "s")} mensual{(credito.CantidadCuotas == 1 ? "" : "es")} en dólares estadounidenses, " +
                "pagaderas en pesos al dólar oficial comprador vigente el día de cada pago; cada pago cancela primero los punitorios aplicados y después la cuota." +
                (provisorio ? " Texto PROVISORIO: no es una cláusula aprobada (C-12)." : ""));
            ctx.Set("credito.cotizacionOrigen", origen);
            ctx.Set("credito.cotizacionOrigenFormato", origen.ToString("N4", Cultura));
            // 4.6: la fecha del dato se guarda en UTC; el documento la muestra en el día comercial (Argentina).
            ctx.Set("credito.fechaCotizacionOrigen", credito.FechaTipoCambioOrigenUtc is { } fOrigen
                ? TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(fOrigen, DateTimeKind.Utc), RelojComercial.Sistema.ZonaComercial)
                : (DateTime?)null);
            ctx.Set("credito.equivalenteInformativoPesos", equivalenteOrigen);
            ctx.Set("credito.equivalenteInformativoFormato", equivalenteOrigen is { } eq ? FormatoArgentino.Importe(eq) : null);
            ctx.Set("credito.equivalenteInformativoLeyenda", origen > 0m
                ? $"Equivalente informativo a la cotización de origen ($ {origen.ToString("N4", Cultura)} del {(credito.FechaTipoCambioOrigenUtc is { } fLeyenda ? ReferenciaCotizacion.FechaComercial(fLeyenda) : "—")}); no es una deuda en pesos."
                : "Sin cotización de origen registrada.");

            // Los importes en pesos del crédito en dólares son un equivalente congelado: no se ofrecen como deuda.
            foreach (var clave in new[] { "credito.total", "credito.saldo", "credito.montoFinanciado", "credito.importeCuota",
                                          "credito.saldoFinanciado", "credito.saldoFinanciadoFormato", "credito.saldoFinanciadoLetras" })
                ctx.Set(clave, null);

            ctx.Colecciones["cuotasUsd"] = cuotas.Select(c => new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase)
            {
                ["numero"] = c.NumeroCuota,
                ["vencimiento"] = c.FechaVencimiento.Date,
                ["capitalUsd"] = c.MontoCapitalUsd ?? 0m,
                ["interesUsd"] = c.MontoInteresUsd ?? 0m,
                ["gastosUsd"] = c.MontoGastosUsd ?? 0m,
                ["totalUsd"] = c.MontoTotalUsd ?? 0m,
                ["totalUsdFormato"] = FormatoUsd.Texto(c.MontoTotalUsd ?? 0m),
                ["pagadoUsd"] = c.MontoPagadoUsd ?? 0m,
                ["saldoUsd"] = Math.Max(0m, (c.MontoTotalUsd ?? 0m) - (c.MontoPagadoUsd ?? 0m)),
                ["estado"] = c.Estado.ToString()
            }).ToList();
            ctx.Colecciones["cuotas"] = new List<Dictionary<string, object?>>();   // el plan en pesos no existe para un crédito en dólares

            var cobros = cuotas
                .SelectMany(c => c.Pagos.Where(p => !p.IsDeleted && p.Estado == EstadoPagoCuota.Aplicado).Select(p => (Cuota: c, Pago: p)))
                .OrderBy(x => x.Pago.FechaPagoComercial).ThenBy(x => x.Pago.Id)
                .ToList();
            ctx.Colecciones["cobrosDolares"] = cobros.Select(x => new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase)
            {
                ["fecha"] = x.Pago.FechaPagoComercial.ToDateTime(TimeOnly.MinValue),
                ["cuotaNumero"] = x.Cuota.NumeroCuota,
                ["pesosCobrados"] = x.Pago.ImporteTotal,
                ["pesosCobradosFormato"] = FormatoArgentino.Importe(x.Pago.ImporteTotal),
                ["usdCancelados"] = x.Pago.ImporteUsdAcreditado ?? 0m,
                ["usdCanceladosFormato"] = FormatoUsd.Texto(x.Pago.ImporteUsdAcreditado ?? 0m),
                // 4.7: desglose del cobro; el ajuste del medio y el total cobrado van aparte de la deuda cancelada.
                ["usdACuota"] = x.Pago.ImporteAplicadoCuotaUsd ?? x.Pago.ImporteUsdAcreditado ?? 0m,
                ["usdAPunitorio"] = x.Pago.ImporteAplicadoPunitorioUsd ?? 0m,
                ["ajusteMedioPago"] = x.Pago.ImporteAjusteMedioPago ?? 0m,
                ["ajusteMedioPagoFormato"] = FormatoArgentino.Importe(x.Pago.ImporteAjusteMedioPago ?? 0m),
                ["totalCobrado"] = x.Pago.ImporteCobrado ?? x.Pago.ImporteTotal,
                ["totalCobradoFormato"] = FormatoArgentino.Importe(x.Pago.ImporteCobrado ?? x.Pago.ImporteTotal),
                ["medioPago"] = x.Pago.MedioPago,
                ["cotizacion"] = x.Pago.TipoCambioCobro,
                ["cotizacionFormato"] = x.Pago.TipoCambioCobro?.ToString("N4", Cultura),
                ["cotizacionVencidaAutorizada"] = x.Pago.TipoCambioVencidoAutorizadoPor != null
            }).ToList();
            ctx.Set("credito.pesosCobradosTotal", cobros.Sum(x => x.Pago.ImporteTotal));
            ctx.Set("credito.usdCanceladosTotal", cobros.Sum(x => x.Pago.ImporteUsdAcreditado ?? 0m));

            if (ctx.PagoCuotaIds.Count > 0)
            {
                var delRecibo = cobros.Where(x => ctx.PagoCuotaIds.Contains(x.Pago.Id)).ToList();
                ctx.Set("pago.usdCancelados", delRecibo.Sum(x => x.Pago.ImporteUsdAcreditado ?? 0m));
                ctx.Set("pago.usdCanceladosFormato", FormatoUsd.Texto(delRecibo.Sum(x => x.Pago.ImporteUsdAcreditado ?? 0m)));
                ctx.Set("pago.cotizacion", delRecibo.FirstOrDefault().Pago?.TipoCambioCobro);
            }
        }

        private async Task CargarCotizacionAsync(DocumentoContexto ctx, int cotizacionId, EmpresaConfiguracion? empresa)
        {
            var cot = await _context.Cotizaciones
                .AsNoTracking()
                .Include(c => c.Cliente)
                .Include(c => c.Detalles.Where(d => !d.IsDeleted))
                .FirstOrDefaultAsync(c => c.Id == cotizacionId && !c.IsDeleted)
                ?? throw new DocumentoException(DocumentoErrores.ContextoIncompleto, $"No existe la cotización {cotizacionId}.");

            ctx.CotizacionId = cot.Id;
            ctx.ClaveAncla = $"cotizacion:{cot.Id}";

            if (cot.Cliente != null)
            {
                AplicarCliente(ctx, cot.Cliente);
            }
            else
            {
                ctx.Set("cliente.nombreCompleto", cot.NombreClienteLibre);
                ctx.Set("cliente.tipoDocumento", cot.DniClienteLibre == null ? null : TipoDocumentoTexto(cot.TipoDocumentoClienteLibre));
                ctx.Set("cliente.dni", cot.DniClienteLibre);
                ctx.Set("cliente.numeroDocumento", cot.DniClienteLibre);
                ctx.Set("cliente.telefono", cot.TelefonoClienteLibre);
            }

            // Sin nombrar descuentos, como hasta ahora: los renglones van netos.
            var usd = CotizacionImpresaUsd.De(CotizacionService.MapDetalle(cot), incluirDescuentos: false);
            if (usd is not null)
                DocumentoDolares.AplicarCotizacion(ctx, usd);

            ctx.Set("cotizacion.numero", cot.Numero);
            ctx.Set("cotizacion.fecha", FechaComercial.DiaComercial(cot.Fecha));
            ctx.Set("cotizacion.total", Importe(cot.TotalSeleccionado ?? cot.TotalBase, usd?.Total));
            ctx.Set("cotizacion.vigencia", cot.FechaVencimiento?.Date);

            AplicarProductos(ctx, cot.Detalles.OrderBy(d => d.Id).Select((d, i) =>
            {
                var producto = ItemProducto(d.CodigoProductoSnapshot, null, d.NombreProductoSnapshot, d.Cantidad, d.PrecioUnitarioSnapshot, d.Subtotal);
                producto["precio"] = Importe(d.PrecioUnitarioSnapshot, usd?.Renglones[i].Precio);
                // La hoja quita la columna cuando los subtotales redondeados no suman el total; acá la plantilla la tiene escrita y se aclara.
                producto["subtotal"] = Importe(d.Subtotal, usd is { ConSubtotales: false } ? usd.Renglones[i].Subtotal + " aprox." : usd?.Renglones[i].Subtotal);
                return producto;
            }));

            ctx.Set("credito.cantidadCuotas", cot.CantidadCuotasSeleccionada);
            ctx.Set("credito.importeCuota", cot.ValorCuotaSeleccionada is { } cuota ? Importe(cuota, usd?.ValorCuota) : null);
        }

        /// <summary>En pesos, el importe de siempre; pactado en dólares, el texto en dólares que muestran la hoja y el PDF.</summary>
        private static object Importe(decimal pesos, string? dolares) => dolares is null ? pesos : new ImportePactado(pesos, dolares);
    }
}
