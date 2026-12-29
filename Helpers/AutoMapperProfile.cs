using TheBuryProject.Services;
using AutoMapper;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.ViewModels;
using TheBuryProject.ViewModels.Mora;
using TheBuryProject.ViewModels.Requests;

namespace TheBuryProject.Helpers
{
    public class MappingProfile : Profile
    {
        public MappingProfile()
        {
            // =======================
            // Categoria
            // =======================
            CreateMap<Categoria, CategoriaViewModel>()
                .ForMember(d => d.ParentNombre, o => o.MapFrom(s => s.Parent != null && !s.Parent.IsDeleted ? s.Parent.Nombre : null))
                .ForMember(d => d.AlicuotaIVANombre, o => o.MapFrom(s => s.AlicuotaIVA != null && !s.AlicuotaIVA.IsDeleted ? s.AlicuotaIVA.Nombre : null));

            // =======================
            // Marca
            // =======================
            CreateMap<Marca, MarcaViewModel>()
                .ForMember(d => d.ParentNombre, o => o.MapFrom(s => s.Parent != null && !s.Parent.IsDeleted ? s.Parent.Nombre : null));

            // =======================
            // Producto
            // =======================
            CreateMap<Producto, ProductoViewModel>()
                .ForMember(d => d.CategoriaNombre, o => o.MapFrom(s => s.Categoria != null ? s.Categoria.Nombre : null))
                .ForMember(d => d.MarcaNombre, o => o.MapFrom(s => s.Marca != null ? s.Marca.Nombre : null))
                .ForMember(d => d.AlicuotaIVANombre, o => o.MapFrom(s => s.AlicuotaIVA != null && !s.AlicuotaIVA.IsDeleted ? s.AlicuotaIVA.Nombre : null))
                .ForMember(d => d.CreditoPersonal, o => o.Ignore())
                .ForMember(d => d.PrecioCompraTotalConIva, o => o.Ignore());

            CreateMap<ProductoViewModel, Producto>()
                .ForMember(d => d.Categoria, o => o.Ignore())
                .ForMember(d => d.AlicuotaIVA, o => o.Ignore())
                .ForMember(d => d.Marca, o => o.Ignore())
                .ForMember(d => d.CreatedAt, o => o.Ignore())
                .ForMember(d => d.CreatedBy, o => o.Ignore())
                .ForMember(d => d.IsDeleted, o => o.Ignore())
                .ForMember(d => d.CreditoPersonalCuotas, o => o.Ignore());

            CreateMap<ProductoCaracteristica, ProductoCaracteristicaViewModel>();

            CreateMap<ProductoCaracteristicaViewModel, ProductoCaracteristica>()
                .ForMember(d => d.Producto, o => o.Ignore())
                .ForMember(d => d.ProductoId, o => o.Ignore())
                .ForMember(d => d.CreatedAt, o => o.Ignore())
                .ForMember(d => d.CreatedBy, o => o.Ignore())
                .ForMember(d => d.UpdatedAt, o => o.Ignore())
                .ForMember(d => d.UpdatedBy, o => o.Ignore())
                .ForMember(d => d.IsDeleted, o => o.Ignore())
                .ForMember(d => d.RowVersion, o => o.Ignore());

            // =======================
            // Proveedor
            // =======================
            CreateMap<Proveedor, ProveedorViewModel>()
                .ForMember(d => d.TotalOrdenesCompra, o => o.MapFrom(s => s.OrdenesCompra != null ? s.OrdenesCompra.Count(oc => !oc.IsDeleted) : 0))
                .ForMember(d => d.ChequesVigentes, o => o.MapFrom(s => s.Cheques != null ? s.Cheques.Count(c =>
                    !c.IsDeleted &&
                    c.Estado != EstadoCheque.Cobrado &&
                    c.Estado != EstadoCheque.Rechazado &&
                    c.Estado != EstadoCheque.Anulado) : 0))
                .ForMember(d => d.TotalDeuda, o => o.MapFrom(s => s.OrdenesCompra != null ? s.OrdenesCompra
                    .Where(oc => !oc.IsDeleted && oc.Estado != EstadoOrdenCompra.Cancelada)
                    .Sum(oc => oc.Total) : 0))
                .ForMember(d => d.ProductosSeleccionados, o => o.MapFrom(s => s.ProveedorProductos != null ? s.ProveedorProductos
                    .Where(pp => !pp.IsDeleted)
                    .Select(pp => pp.ProductoId) : Enumerable.Empty<int>()))
                .ForMember(d => d.MarcasSeleccionadas, o => o.MapFrom(s => s.ProveedorMarcas != null ? s.ProveedorMarcas
                    .Where(pm => !pm.IsDeleted)
                    .Select(pm => pm.MarcaId) : Enumerable.Empty<int>()))
                .ForMember(d => d.CategoriasSeleccionadas, o => o.MapFrom(s => s.ProveedorCategorias != null ? s.ProveedorCategorias
                    .Where(pc => !pc.IsDeleted)
                    .Select(pc => pc.CategoriaId) : Enumerable.Empty<int>()))
                .ForMember(d => d.ProductosAsociados, o => o.MapFrom(s => s.ProveedorProductos != null ? s.ProveedorProductos
                    .Where(pp => !pp.IsDeleted && pp.Producto != null && !pp.Producto.IsDeleted)
                    .Select(pp => pp.Producto!.Nombre) : Enumerable.Empty<string>()))
                .ForMember(d => d.MarcasAsociadas, o => o.MapFrom(s => s.ProveedorMarcas != null ? s.ProveedorMarcas
                    .Where(pm => !pm.IsDeleted && pm.Marca != null && !pm.Marca.IsDeleted)
                    .Select(pm => pm.Marca!.Nombre) : Enumerable.Empty<string>()))
                .ForMember(d => d.CategoriasAsociadas, o => o.MapFrom(s => s.ProveedorCategorias != null ? s.ProveedorCategorias
                    .Where(pc => !pc.IsDeleted && pc.Categoria != null && !pc.Categoria.IsDeleted)
                    .Select(pc => pc.Categoria!.Nombre) : Enumerable.Empty<string>()));

            CreateMap<ProveedorViewModel, Proveedor>()
                .ForMember(d => d.ProveedorProductos, o => o.MapFrom(s => (s.ProductosSeleccionados ?? new List<int>())
                    .Select(id => new ProveedorProducto { ProductoId = id })))
                .ForMember(d => d.ProveedorMarcas, o => o.MapFrom(s => (s.MarcasSeleccionadas ?? new List<int>())
                    .Select(id => new ProveedorMarca { MarcaId = id })))
                .ForMember(d => d.ProveedorCategorias, o => o.MapFrom(s => (s.CategoriasSeleccionadas ?? new List<int>())
                    .Select(id => new ProveedorCategoria { CategoriaId = id })))
                .ForMember(d => d.OrdenesCompra, o => o.Ignore())
                .ForMember(d => d.Cheques, o => o.Ignore());

            // =======================
            // OrdenCompra
            // =======================
            CreateMap<OrdenCompra, OrdenCompraViewModel>()
                .ForMember(d => d.ProveedorNombre, o => o.MapFrom(s => s.Proveedor != null ? s.Proveedor.RazonSocial : null))
                .ForMember(d => d.EstadoNombre, o => o.MapFrom(s => s.Estado.ToString()))
                .ForMember(d => d.TotalItems, o => o.MapFrom(s => s.Detalles != null ? s.Detalles.Where(d => !d.IsDeleted).Sum(d => d.Cantidad) : 0))
                .ForMember(d => d.TotalRecibido, o => o.MapFrom(s => s.Detalles != null ? s.Detalles.Where(d => !d.IsDeleted).Sum(d => d.CantidadRecibida) : 0))
                .ForMember(d => d.MarcasResumen, o => o.MapFrom(s => s.Detalles == null ? null : string.Join(", ", s.Detalles
                    .Where(d => !d.IsDeleted && d.Producto != null && d.Producto.Marca != null)
                    .Select(d => d.Producto!.Marca.Nombre.Trim())
                    .Distinct()
                    .OrderBy(n => n))))
                .ForMember(d => d.Detalles, o => o.MapFrom(s => s.Detalles != null ? s.Detalles.Where(d => !d.IsDeleted) : Enumerable.Empty<OrdenCompraDetalle>()));

            CreateMap<OrdenCompraViewModel, OrdenCompra>()
                .ForMember(d => d.Proveedor, o => o.Ignore())
                .ForMember(d => d.Detalles, o => o.MapFrom(s => s.Detalles));

            // =======================
            // OrdenCompraDetalle
            // =======================
            CreateMap<OrdenCompraDetalle, OrdenCompraDetalleViewModel>()
                .ForMember(d => d.ProductoNombre, o => o.MapFrom(s => s.Producto != null ? s.Producto.Nombre : null))
                .ForMember(d => d.ProductoCodigo, o => o.MapFrom(s => s.Producto != null ? s.Producto.Codigo : null));

            CreateMap<OrdenCompraDetalleViewModel, OrdenCompraDetalle>()
                .ForMember(d => d.Producto, o => o.Ignore())
                .ForMember(d => d.OrdenCompra, o => o.Ignore());

            // =======================
            // Cheques
            // =======================
            CreateMap<Cheque, ChequeViewModel>()
                .ForMember(d => d.ProveedorNombre, o => o.MapFrom(s => s.Proveedor != null ? s.Proveedor.RazonSocial : null))
                .ForMember(d => d.OrdenCompraNumero, o => o.MapFrom(s => s.OrdenCompra != null ? s.OrdenCompra.Numero : null))
                .ForMember(d => d.EstadoNombre, o => o.MapFrom(s => s.Estado.ToString()))
                .ForMember(d => d.DiasPorVencer, o => o.MapFrom(s =>
                    s.FechaVencimiento.HasValue
                        ? (int)(s.FechaVencimiento.Value - RelojComercial.Sistema.InicioDiaComercial).TotalDays
                        : 0));

            CreateMap<ChequeViewModel, Cheque>()
                .ForMember(d => d.Proveedor, o => o.Ignore())
                .ForMember(d => d.OrdenCompra, o => o.Ignore());

            // Mappings para MovimientoStock
            CreateMap<MovimientoStock, MovimientoStockViewModel>()
                .ForMember(d => d.ProductoNombre, o => o.MapFrom(s => s.Producto != null ? s.Producto.Nombre : null))
                .ForMember(d => d.ProductoCodigo, o => o.MapFrom(s => s.Producto != null ? s.Producto.Codigo : null))
                .ForMember(d => d.TipoNombre, o => o.MapFrom(s => s.Tipo.ToString()))
                .ForMember(d => d.OrdenCompraNumero, o => o.MapFrom(s => s.OrdenCompra != null ? s.OrdenCompra.Numero : null))
                .ForMember(d => d.Fecha, o => o.MapFrom(s => s.CreatedAt));

            // =======================
            // Cliente
            // =======================
            // El teléfono que se muestra lleva el código de área, que se guarda en su propio campo.
            CreateMap<Cliente, ClienteResumenViewModel>()
                .ForMember(d => d.NombreCompleto, o => o.MapFrom(s =>
                    !string.IsNullOrWhiteSpace(s.NombreCompleto)
                        ? s.NombreCompleto
                        : s.ToDisplayName()))
                .ForMember(d => d.Telefono, o => o.MapFrom(s => TelefonoCliente.Completo(s.CodigoArea, s.Telefono)));

            CreateMap<Garante, ClienteResumenViewModel>()
                .ForMember(d => d.Id, o => o.MapFrom(s => s.GaranteClienteId ?? 0))
                .ForMember(d => d.NombreCompleto, o => o.MapFrom(s =>
                    s.GaranteCliente != null
                        ? (!string.IsNullOrWhiteSpace(s.GaranteCliente.NombreCompleto)
                            ? s.GaranteCliente.NombreCompleto
                            : s.GaranteCliente.ToDisplayName())
                        : s.ToDisplayName()))
                .ForMember(d => d.NumeroDocumento, o => o.MapFrom(s =>
                    s.GaranteCliente != null ? s.GaranteCliente.NumeroDocumento : s.NumeroDocumento ?? string.Empty))
                .ForMember(d => d.TipoDocumento, o => o.MapFrom(s =>
                    s.GaranteCliente != null ? s.GaranteCliente.TipoDocumento : s.TipoDocumento))
                .ForMember(d => d.Telefono, o => o.MapFrom(s =>
                    s.GaranteCliente != null
                        ? TelefonoCliente.Completo(s.GaranteCliente.CodigoArea, s.GaranteCliente.Telefono)
                        : s.Telefono ?? string.Empty))
                .ForMember(d => d.Email, o => o.MapFrom(s => s.GaranteCliente != null ? s.GaranteCliente.Email : null))
                .ForMember(d => d.Domicilio, o => o.MapFrom(s => s.GaranteCliente != null ? s.GaranteCliente.Domicilio : s.Domicilio))
                .ForMember(d => d.PuntajeRiesgo, o => o.MapFrom(s => s.GaranteCliente != null ? s.GaranteCliente.PuntajeRiesgo :
 0))
                .ForMember(d => d.Sueldo, o => o.MapFrom(s => s.GaranteCliente != null ? s.GaranteCliente.Sueldo : (decimal?)null));

            CreateMap<Cliente, ClienteViewModel>()
                // Mismo criterio que VENTA-DETAILS-DUPLICACION-01 (H11): ToDisplayName()
                // incrusta "- DNI: ..." en el nombre para desambiguar en listas sin columna de
                // documento propia. ClienteViewModel ya expone NumeroDocumento como campo
                // separado en todas las vistas que consumen NombreCompleto (Index, Edit,
                // Delete, modal Crear/Editar) — el sufijo quedaba duplicado contra ese campo.
                .ForMember(d => d.NombreCompleto, o => o.MapFrom(s => s.NombreParaMostrar()))
                .ForMember(d => d.Edad, o => o.MapFrom(s => ClienteHelper.CalcularEdad(s.FechaNacimiento)))
                .ForMember(d => d.CreditosActivos, o => o.MapFrom(s => s.Creditos.Count(c =>
                    !c.IsDeleted && c.Estado == EstadoCredito.Activo)))
                // Fase 4.4 (C-14): MontoAdeudado es SOLO deuda fija en pesos. Un crédito en dólares tiene en SaldoPendiente un equivalente congelado que
                // NO es deuda: su deuda va aparte, en dólares (MontoAdeudadoUsd), sin mezclarla ni revaluarla acá.
                .ForMember(d => d.MontoAdeudado, o => o.MapFrom(s => s.Creditos
                    .Where(c => !c.IsDeleted && c.Estado == EstadoCredito.Activo && c.Modalidad == ModalidadCredito.PesosFijos)
                    .Sum(c => c.SaldoPendiente)))
                .ForMember(d => d.MontoAdeudadoUsd, o => o.MapFrom(s => s.Creditos
                    .Where(c => !c.IsDeleted && c.Estado == EstadoCredito.Activo && c.Modalidad == ModalidadCredito.Dolares)
                    .Sum(c => c.SaldoPendienteUsd ?? 0m)));

            CreateMap<ClienteViewModel, Cliente>()
                // Sin condición elegida (no debería pasar la validación) queda pendiente: nunca consumidor final por omisión.
                .ForMember(d => d.CondicionIva, o => o.MapFrom(s => s.CondicionIva ?? CondicionIvaCliente.PendienteDeterminar))
                .ForMember(d => d.Telefono, o => o.MapFrom(s => s.Telefono ?? string.Empty))
                .ForMember(d => d.Domicilio, o => o.MapFrom(s => s.Domicilio ?? string.Empty))
                .ForMember(d => d.Creditos, o => o.Ignore())
                .ForMember(d => d.ComoGarante, o => o.Ignore())
                .ForMember(d => d.EstadoCrediticio, o => o.Ignore());

            // =======================
            // Credito
            // =======================
            CreateMap<Credito, CreditoViewModel>()
                .ForMember(d => d.Cliente, o => o.MapFrom(s => s.Cliente))
                // ClienteNombre escribe en Cliente.NombreCompleto: sin esta línea la convención lo completaba
                // con Cliente.Nombre (el nombre de pila solo) y pisaba el nombre que arma el mapa del cliente.
                .ForMember(d => d.ClienteNombre, o => o.MapFrom(s => s.Cliente != null ? s.Cliente.NombreParaMostrar() : string.Empty))
                .ForMember(d => d.Garante, o => o.MapFrom(s => s.Garante))
                .ForMember(d => d.Cuotas, o => o.MapFrom(s => s.Cuotas != null ? s.Cuotas.Where(cu => !cu.IsDeleted) : Enumerable.Empty<Cuota>()))
                .ForMember(d => d.ProductosAsociados, o => o.Ignore());

            CreateMap<CreditoViewModel, Credito>()
                // Fase 4: la modalidad y los datos en dólares los fija solo el servidor al otorgar (nunca el formulario).
                .ForMember(d => d.Modalidad, o => o.Ignore())
                .ForMember(d => d.MontoFinanciadoUsd, o => o.Ignore())
                .ForMember(d => d.SaldoPendienteUsd, o => o.Ignore())
                .ForMember(d => d.TipoCambioOrigen, o => o.Ignore())
                .ForMember(d => d.FechaTipoCambioOrigenUtc, o => o.Ignore())
                .ForMember(d => d.GastosAdministrativos, o => o.Ignore())
                // Fase 4.9: el anticipo del pacto en USD lo fija solo la configuración del crédito.
                .ForMember(d => d.AnticipoPactoUsd, o => o.Ignore())
                .ForMember(d => d.AnticipoBilletePactoUsd, o => o.Ignore())
                .ForMember(d => d.CotizacionPactoVentaId, o => o.Ignore())
                .ForMember(d => d.Cliente, o => o.Ignore())
                .ForMember(d => d.Garante, o => o.Ignore())
                .ForMember(d => d.Cuotas, o => o.Ignore());

            // =======================
            // Cuota
            // =======================
            CreateMap<Cuota, CuotaViewModel>()
                .ForMember(d => d.Modalidad, o => o.MapFrom(s => s.Credito != null ? s.Credito.Modalidad : ModalidadCredito.PesosFijos))
                .ForMember(d => d.SaldoEquivalentePesos, o => o.Ignore())
                .ForMember(d => d.CotizacionEquivalente, o => o.Ignore())
                .ForMember(d => d.CreditoNumero, o => o.MapFrom(s => s.Credito != null ? s.Credito.Numero : string.Empty))
                .ForMember(d => d.ClienteNombre, o => o.MapFrom(s => s.Credito != null && s.Credito.Cliente != null ? s.Credito.Cliente.ToDisplayName() : string.Empty))
                .ForMember(d => d.CuotaRowVersionBase64, o => o.MapFrom(s => Convert.ToBase64String(s.RowVersion ?? Array.Empty<byte>())));

            CreateMap<CuotaViewModel, Cuota>()
                // Fase 4: los importes en dólares de una cuota nunca vuelven desde un formulario.
                .ForMember(d => d.MontoCapitalUsd, o => o.Ignore())
                .ForMember(d => d.MontoInteresUsd, o => o.Ignore())
                .ForMember(d => d.MontoTotalUsd, o => o.Ignore())
                .ForMember(d => d.MontoPagadoUsd, o => o.Ignore())
                .ForMember(d => d.MontoPunitorioUsd, o => o.Ignore())
                .ForMember(d => d.Credito, o => o.Ignore());

            // =======================
            // Mappings para Ventas
            // =======================
            CreateMap<Venta, VentaViewModel>()
                .ForMember(dest => dest.CotizacionOperacion, opt => opt.MapFrom(src => src.CotizacionAplicada))
                .ForMember(dest => dest.CotizacionGuardadaId, opt => opt.MapFrom(src => src.CotizacionOrigenId))
                // P-02 / C15: FechaVenta se guarda como instante UTC; las pantallas (y el formulario de edición) usan la hora comercial argentina.
                .ForMember(dest => dest.FechaVenta, opt => opt.MapFrom(src => FechaComercial.AComercial(src.FechaVenta)))
                // VENTA-DETAILS-DUPLICACION-01 (H11): ToDisplayName() incrusta "- DNI: ..."
                // en el nombre para desambiguar en listas sin columna de documento propia.
                // VentaViewModel ya expone ClienteDocumento como campo separado en todas las
                // vistas que lo consumen (Details, Index) — el sufijo quedaba duplicado contra
                // ese campo. Mismo criterio ya aplicado en cotizacion-simulador.js.
                .ForMember(dest => dest.ClienteNombre, opt => opt.MapFrom(src =>
                    src.Cliente != null ? $"{src.Cliente.Apellido}, {src.Cliente.Nombre}" : src.NombreClienteLibre ?? string.Empty))
                .ForMember(dest => dest.ClienteDocumento, opt => opt.MapFrom(src => src.Cliente != null ? src.Cliente.NumeroDocumento : src.DniClienteLibre ?? string.Empty))
                .ForMember(dest => dest.ClienteTipoDocumento, opt => opt.MapFrom(src => src.Cliente != null ? src.Cliente.TipoDocumento : src.TipoDocumentoClienteLibre))
                .ForMember(dest => dest.ClienteTelefono, opt => opt.MapFrom(src => src.Cliente != null
                    ? TelefonoCliente.Completo(src.Cliente.CodigoArea, src.Cliente.Telefono)
                    : src.TelefonoClienteLibre))
                .ForMember(dest => dest.ClienteDomicilio, opt => opt.MapFrom(src => src.Cliente != null ? src.Cliente.Domicilio : null))
                .ForMember(dest => dest.ClienteLocalidad, opt => opt.MapFrom(src => src.Cliente != null ? src.Cliente.Localidad : null))
                .ForMember(dest => dest.ClienteProvincia, opt => opt.MapFrom(src => src.Cliente != null ? src.Cliente.Provincia : null))
                .ForMember(dest => dest.ClienteCodigoPostal, opt => opt.MapFrom(src => src.Cliente != null ? src.Cliente.CodigoPostal : null))
                .ForMember(dest => dest.CreditoNumero, opt => opt.MapFrom(src => src.Credito != null ? src.Credito.Numero : null))
                .ForMember(dest => dest.Detalles, opt => opt.MapFrom(src => src.Detalles != null ? src.Detalles.Where(d => !d.IsDeleted) : Enumerable.Empty<VentaDetalle>()))
                .ForMember(dest => dest.Facturas, opt => opt.MapFrom(src => src.Facturas != null ? src.Facturas.Where(f => !f.IsDeleted) : Enumerable.Empty<Factura>()))
                .ForMember(dest => dest.RecargoDebitoAplicado, opt => opt.MapFrom(src =>
                    src.DatosTarjeta != null &&
                    src.DatosTarjeta.TipoTarjeta == TipoTarjeta.Debito &&
                    src.DatosTarjeta.RecargoAplicado.HasValue
                        ? src.DatosTarjeta.RecargoAplicado.Value
                        : 0m))
                .ForMember(dest => dest.TieneEnvio, opt => opt.MapFrom(src => src.Envio != null));

            CreateMap<VentaViewModel, Venta>()
                // P-02 / P5: la versión de criterio fiscal la fija solo el servidor (VentaService.CreateAsync); nunca viene del formulario.
                .ForMember(dest => dest.CriterioFiscalVersion, opt => opt.Ignore())
                .ForMember(dest => dest.AlicuotaServiciosSnapshot, opt => opt.Ignore())
                .ForMember(dest => dest.ClienteId, opt => opt.MapFrom(src => src.ClienteId > 0 ? (int?)src.ClienteId : null))
                // H-01: el número de origen lo fija solo el servidor al renumerar; nunca viene del formulario.
                .ForMember(dest => dest.NumeroOrigen, opt => opt.Ignore())
                // Fase 4.9: la clave de confirmación la fija solo el servidor al confirmar; nunca viene del formulario.
                .ForMember(dest => dest.ClaveConfirmacion, opt => opt.Ignore())
                // Fase 4.9: el pacto en USD lo calcula y lo fija solo el servidor (la moneda comercial sí la elige el vendedor).
                .ForMember(dest => dest.TotalPactadoUsd, opt => opt.Ignore())
                .ForMember(dest => dest.CotizacionPactada, opt => opt.Ignore())
                .ForMember(dest => dest.CotizacionPactadaId, opt => opt.Ignore())
                .ForMember(dest => dest.CotizacionPactadaFuente, opt => opt.Ignore())
                .ForMember(dest => dest.CotizacionPactadaFechaUtc, opt => opt.Ignore())
                .ForMember(dest => dest.NombreClienteLibre, opt => opt.Ignore())
                .ForMember(dest => dest.DniClienteLibre, opt => opt.Ignore())
                .ForMember(dest => dest.TipoDocumentoClienteLibre, opt => opt.Ignore())
                .ForMember(dest => dest.TelefonoClienteLibre, opt => opt.Ignore())
                // Un alta nunca puede adoptar la clave que el navegador conserve de
                // una operación anterior. UpdateAsync carga la entidad canónica por
                // ruta y aplica sus campos explícitamente, por lo que tampoco debe
                // cambiar la PK por AutoMapper.
                // FIN-S-018: la clave la fija CreateAsync explícitamente; el mapeo jamás debe tocarla (Update incluido).
                .ForMember(dest => dest.IdempotencyKey, opt => opt.Ignore())
                .ForMember(dest => dest.Id, opt => opt.Ignore())
                .ForMember(dest => dest.Cliente, opt => opt.Ignore())
                .ForMember(dest => dest.Credito, opt => opt.Ignore())
                .ForMember(dest => dest.NotaCredito, opt => opt.Ignore())
                .ForMember(dest => dest.Detalles, opt => opt.Ignore())
                .ForMember(dest => dest.Facturas, opt => opt.Ignore())
                .ForMember(dest => dest.DatosCheque, opt => opt.Ignore())
                .ForMember(dest => dest.DatosTarjeta, opt => opt.Ignore())
                .ForMember(dest => dest.Envio, opt => opt.Ignore())
                // FIN-S-002: el cliente nunca controla el estado de workflow ni la asociación
                // de crédito. CreateAsync los fija o calcula; UpdateAsync los escribe
                // explícitamente a través de ActualizarDatosVenta.
                .ForMember(dest => dest.Estado, opt => opt.Ignore())
                .ForMember(dest => dest.Numero, opt => opt.Ignore())
                .ForMember(dest => dest.AperturaCajaId, opt => opt.Ignore())
                .ForMember(dest => dest.VendedorUserId, opt => opt.Ignore())
                .ForMember(dest => dest.VendedorNombre, opt => opt.Ignore())
                .ForMember(dest => dest.CreditoId, opt => opt.Ignore())
                // FIN-S-002 (F2/F3): FechaConfiguracionCredito la fija sólo el servidor al
                // configurar el financiamiento (habilita confirmar crédito); CreatedAt es
                // auditoría de servidor (AppDbContext sólo lo completa si viene en default).
                .ForMember(dest => dest.FechaConfiguracionCredito, opt => opt.Ignore())
                .ForMember(dest => dest.CreatedAt, opt => opt.Ignore())
                .ForMember(dest => dest.EstadoAutorizacion, opt => opt.Ignore())
                .ForMember(dest => dest.RequiereAutorizacion, opt => opt.Ignore())
                .ForMember(dest => dest.UsuarioSolicita, opt => opt.Ignore())
                .ForMember(dest => dest.FechaSolicitudAutorizacion, opt => opt.Ignore())
                .ForMember(dest => dest.UsuarioAutoriza, opt => opt.Ignore())
                .ForMember(dest => dest.FechaAutorizacion, opt => opt.Ignore())
                .ForMember(dest => dest.MotivoAutorizacion, opt => opt.Ignore())
                .ForMember(dest => dest.MotivoRechazo, opt => opt.Ignore())
                .ForMember(dest => dest.RazonesAutorizacionJson, opt => opt.Ignore())
                .ForMember(dest => dest.FechaConfirmacion, opt => opt.Ignore())
                .ForMember(dest => dest.FechaFacturacion, opt => opt.Ignore())
                .ForMember(dest => dest.FechaEntrega, opt => opt.Ignore())
                .ForMember(dest => dest.FechaCancelacion, opt => opt.Ignore())
                .ForMember(dest => dest.MotivoCancelacion, opt => opt.Ignore());

            CreateMap<VentaDetalle, VentaDetalleViewModel>()
                // Identidad histórica: snapshot al momento de la venta → relación viva sólo para filas
                // legacy sin snapshot → "Producto #<id>". Micro-lote 5.
                .ForMember(dest => dest.ProductoNombre, opt => opt.MapFrom(src => VentaDetalleProductoSnapshot.ResolverNombre(src)))
                .ForMember(dest => dest.ProductoCodigo, opt => opt.MapFrom(src => VentaDetalleProductoSnapshot.ResolverCodigo(src)))
                .ForMember(dest => dest.StockDisponible, opt => opt.MapFrom(src => src.Producto != null ? src.Producto.StockActual : 0))
                .ForMember(dest => dest.RequiereNumeroSerie, opt => opt.MapFrom(src => src.Producto != null && src.Producto.RequiereNumeroSerie))
                .ForMember(dest => dest.ProductoUnidadCodigoInterno, opt => opt.MapFrom(src => src.ProductoUnidad != null ? src.ProductoUnidad.CodigoInternoUnidad : null))
                .ForMember(dest => dest.ProductoUnidadNumeroSerie, opt => opt.MapFrom(src => src.ProductoUnidad != null ? src.ProductoUnidad.NumeroSerie : null))
                .ForMember(dest => dest.ResumenFormaPago, opt => opt.MapFrom(src =>
                    BuildResumenFormaPagoItem(src.TipoPago, src.ProductoCondicionPagoPlanId,
                        src.PorcentajeAjustePlanAplicado, src.MontoAjustePlanAplicado)));

            CreateMap<VentaDetalleViewModel, VentaDetalle>()
                .ForMember(dest => dest.Id, opt => opt.Ignore())
                .ForMember(dest => dest.CreatedAt, opt => opt.Ignore())
                .ForMember(dest => dest.UpdatedAt, opt => opt.Ignore())
                .ForMember(dest => dest.CreatedBy, opt => opt.Ignore())
                .ForMember(dest => dest.UpdatedBy, opt => opt.Ignore())
                .ForMember(dest => dest.IsDeleted, opt => opt.Ignore())
                .ForMember(dest => dest.RowVersion, opt => opt.Ignore())
                .ForMember(dest => dest.Producto, opt => opt.Ignore())
                // Snapshot histórico: se captura SIEMPRE server-side (VentaDetalleProductoSnapshot),
                // nunca desde el payload del cliente. Micro-lote 5.
                .ForMember(dest => dest.ProductoNombreAlMomento, opt => opt.Ignore())
                .ForMember(dest => dest.ProductoCodigoAlMomento, opt => opt.Ignore())
                .ForMember(dest => dest.Venta, opt => opt.Ignore())
                .ForMember(dest => dest.ComisionPorcentajeAplicada, opt => opt.Ignore())
                .ForMember(dest => dest.ComisionMonto, opt => opt.Ignore())
                .ForMember(dest => dest.PorcentajeIVA, opt => opt.Ignore())
                .ForMember(dest => dest.AlicuotaIVAId, opt => opt.Ignore())
                .ForMember(dest => dest.AlicuotaIVANombre, opt => opt.Ignore())
                .ForMember(dest => dest.PrecioUnitarioNeto, opt => opt.Ignore())
                .ForMember(dest => dest.IVAUnitario, opt => opt.Ignore())
                .ForMember(dest => dest.SubtotalNeto, opt => opt.Ignore())
                .ForMember(dest => dest.SubtotalIVA, opt => opt.Ignore())
                .ForMember(dest => dest.DescuentoGeneralProrrateado, opt => opt.Ignore())
                .ForMember(dest => dest.SubtotalFinalNeto, opt => opt.Ignore())
                .ForMember(dest => dest.SubtotalFinalIVA, opt => opt.Ignore())
                .ForMember(dest => dest.SubtotalFinal, opt => opt.Ignore())
                .ForMember(dest => dest.CostoUnitarioAlMomento, opt => opt.Ignore())
                .ForMember(dest => dest.CostoTotalAlMomento, opt => opt.Ignore())
                .ForMember(dest => dest.ProductoCondicionPagoPlan, opt => opt.Ignore());

            CreateMap<Factura, FacturaViewModel>();

            CreateMap<FacturaViewModel, Factura>()
                .ForMember(dest => dest.Id, opt => opt.Ignore())
                .ForMember(dest => dest.Venta, opt => opt.Ignore());

            // =======================
            // ConfiguracionPago
            // =======================
            CreateMap<ConfiguracionPago, ConfiguracionPagoViewModel>()
                .ForMember(d => d.ConfiguracionesTarjeta, o => o.MapFrom(s => s.ConfiguracionesTarjeta));

            CreateMap<ConfiguracionPagoViewModel, ConfiguracionPago>()
                .ForMember(d => d.ConfiguracionesTarjeta, o => o.Ignore());

            // =======================
            // ConfiguracionTarjeta
            // =======================
            CreateMap<ConfiguracionTarjeta, ConfiguracionTarjetaViewModel>();

            CreateMap<ConfiguracionTarjetaViewModel, ConfiguracionTarjeta>()
                .ForMember(d => d.ConfiguracionPago, o => o.Ignore());

            // PerfilCredito
            CreateMap<PerfilCredito, PerfilCreditoViewModel>().ReverseMap();

            // =======================
            // DatosTarjeta
            // =======================
            CreateMap<DatosTarjeta, DatosTarjetaViewModel>();

            CreateMap<DatosTarjetaViewModel, DatosTarjeta>()
                .ForMember(d => d.Venta, o => o.Ignore())
                .ForMember(d => d.ConfiguracionTarjeta, o => o.Ignore())
                .ForMember(d => d.ConfiguracionPagoPlan, o => o.Ignore())
                .ForMember(d => d.ProductoCondicionPagoPlan, o => o.Ignore())
                .ForMember(d => d.PorcentajeAjustePlanAplicado, o => o.Ignore())
                .ForMember(d => d.MontoAjustePlanAplicado, o => o.Ignore())
                .ForMember(d => d.PorcentajeAjustePagoAplicado, o => o.Ignore())
                .ForMember(d => d.MontoAjustePagoAplicado, o => o.Ignore())
                .ForMember(d => d.NombrePlanPagoSnapshot, o => o.Ignore());

            // =======================
            // DatosCheque
            // =======================
            CreateMap<DatosCheque, DatosChequeViewModel>();

            // Banco y número se guardan normalizados (trim, espacios colapsados, mayúsculas): base de la detección de duplicados.
            CreateMap<DatosChequeViewModel, DatosCheque>()
                .ForMember(d => d.Venta, o => o.Ignore())
                .ForMember(d => d.Banco, o => o.MapFrom(s => TheBuryProject.Services.ChequeDuplicados.Normalizar(s.Banco)))
                .ForMember(d => d.NumeroCheque, o => o.MapFrom(s => TheBuryProject.Services.ChequeDuplicados.Normalizar(s.NumeroCheque)));

            // =======================
            // VentaEnvio
            // =======================
            CreateMap<VentaEnvio, VentaEnvioViewModel>();

            CreateMap<VentaEnvioViewModel, VentaEnvio>()
                // Costos de servicio: los resuelve el servidor (estándar congelado) o se cargan aparte (real); nunca del formulario.
                .ForMember(d => d.CostoEstandarServicio, o => o.Ignore())
                .ForMember(d => d.CostoRealServicio, o => o.Ignore())
                // Un envío nunca resta del total a cobrar: importe negativo se guarda como 0.
                .ForMember(d => d.CostoEnvio, o => o.MapFrom(s => s.CostoEnvio.HasValue
                    ? Math.Max(0m, s.CostoEnvio.Value)
                    : (decimal?)null))
                .ForMember(d => d.Id, o => o.Ignore())
                .ForMember(d => d.VentaId, o => o.Ignore())
                .ForMember(d => d.Estado, o => o.Ignore())
                // Auditoría: sólo lectura en el VM (historial de la venta), nunca se pisa desde el form.
                .ForMember(d => d.CreatedAt, o => o.Ignore())
                .ForMember(d => d.UpdatedAt, o => o.Ignore())
                .ForMember(d => d.NumeroSeguimiento, o => o.Ignore())
                .ForMember(d => d.FechaDespacho, o => o.Ignore())
                .ForMember(d => d.FechaEntregaReal, o => o.Ignore())
                .ForMember(d => d.MotivoNoEntrega, o => o.Ignore())
                .ForMember(d => d.Venta, o => o.Ignore());

            // =======================
            // DocumentoCliente
            // =======================
            CreateMap<DocumentoCliente, DocumentoClienteViewModel>()
                .ForMember(dest => dest.Cliente, opt => opt.MapFrom(src => src.Cliente))
                // Igual que en Credito: sin esto la convención lo llena con el nombre de pila (Cliente.Nombre).
                .ForMember(dest => dest.ClienteNombre, opt => opt.MapFrom(src => src.Cliente != null ? src.Cliente.NombreParaMostrar() : string.Empty))
                .ForMember(dest => dest.Archivo, opt => opt.Ignore());

            CreateMap<DocumentoClienteViewModel, DocumentoCliente>()
                .ForMember(dest => dest.Cliente, opt => opt.Ignore())
                .ForMember(dest => dest.NombreArchivo, opt => opt.Ignore())
                .ForMember(dest => dest.RutaArchivo, opt => opt.Ignore())
                .ForMember(dest => dest.TipoMIME, opt => opt.Ignore())
                .ForMember(dest => dest.TamanoBytes, opt => opt.Ignore());
            // Mora
            CreateMap<ConfiguracionMora, ConfiguracionMoraViewModel>()
                .ForMember(d => d.DiasGracia,                  o => o.MapFrom(s => s.DiasGracia ?? 0))
                .ForMember(d => d.DiasGraciaMora,              o => o.MapFrom(s => s.DiasGracia ?? 0))
                .ForMember(d => d.TasaMoraDiaria,              o => o.MapFrom(s => s.TasaMoraBase ?? 0))
                .ForMember(d => d.PorcentajeRecargo,           o => o.MapFrom(s => s.TasaMoraBase ?? 0))
                .ForMember(d => d.PorcentajeRecargoPrimerMes,  o => o.MapFrom(s => s.TasaPrimerMes ?? 0))
                .ForMember(d => d.PorcentajeRecargoSegundoMes, o => o.MapFrom(s => s.TasaSegundoMes ?? 0))
                .ForMember(d => d.PorcentajeRecargoTercerMes,  o => o.MapFrom(s => s.TasaTercerMesEnAdelante ?? 0))
                // Campos sin equivalente en la entidad — quedan en default
                .ForMember(d => d.DiasAntesAlertaVencimiento,  o => o.Ignore())
                .ForMember(d => d.CalculoAutomatico,            o => o.Ignore())
                .ForMember(d => d.NotificacionAutomatica,       o => o.Ignore())
                .ForMember(d => d.JobActivo,                    o => o.Ignore())
                .ForMember(d => d.HoraEjecucion,                o => o.Ignore())
                .ForMember(d => d.UltimaEjecucion,              o => o.Ignore());

            CreateMap<ConfiguracionMoraViewModel, ConfiguracionMora>()
                .ForMember(d => d.DiasGracia,                    o => o.MapFrom(s => s.DiasGraciaMora != 0 ? s.DiasGraciaMora : s.DiasGracia))
                .ForMember(d => d.TasaMoraBase,                  o => o.MapFrom(s => s.TasaMoraDiaria != 0 ? (decimal?)s.TasaMoraDiaria : (s.PorcentajeRecargo != 0 ? (decimal?)s.PorcentajeRecargo : null)))
                .ForMember(d => d.TasaPrimerMes,                 o => o.MapFrom(s => s.PorcentajeRecargoPrimerMes != 0 ? (decimal?)s.PorcentajeRecargoPrimerMes : null))
                .ForMember(d => d.TasaSegundoMes,                o => o.MapFrom(s => s.PorcentajeRecargoSegundoMes != 0 ? (decimal?)s.PorcentajeRecargoSegundoMes : null))
                .ForMember(d => d.TasaTercerMesEnAdelante,       o => o.MapFrom(s => s.PorcentajeRecargoTercerMes != 0 ? (decimal?)s.PorcentajeRecargoTercerMes : null))
                // Propiedades de la entidad sin equivalente en este ViewModel simplificado
                .ForMember(d => d.TipoTasaMora,                  o => o.Ignore())
                .ForMember(d => d.BaseCalculoMora,               o => o.Ignore())
                .ForMember(d => d.EscalonamientoActivo,          o => o.Ignore())
                .ForMember(d => d.TopeMaximoMoraActivo,          o => o.Ignore())
                .ForMember(d => d.TipoTopeMora,                  o => o.Ignore())
                .ForMember(d => d.ValorTopeMora,                 o => o.Ignore())
                .ForMember(d => d.MoraMinima,                    o => o.Ignore())
                .ForMember(d => d.DiasParaPrioridadMedia,        o => o.Ignore())
                .ForMember(d => d.DiasParaPrioridadAlta,         o => o.Ignore())
                .ForMember(d => d.DiasParaPrioridadCritica,      o => o.Ignore())
                .ForMember(d => d.MontoParaPrioridadMedia,       o => o.Ignore())
                .ForMember(d => d.MontoParaPrioridadAlta,        o => o.Ignore())
                .ForMember(d => d.MontoParaPrioridadCritica,     o => o.Ignore())
                .ForMember(d => d.ProcesoAutomaticoActivo,       o => o.Ignore())
                .ForMember(d => d.HoraEjecucionDiaria,           o => o.Ignore())
                .ForMember(d => d.AlertasPreventivasActivas,     o => o.Ignore())
                .ForMember(d => d.DiasAntesAlertaPreventiva,     o => o.Ignore())
                .ForMember(d => d.CambiarEstadoCuotaAuto,        o => o.Ignore())
                .ForMember(d => d.ActualizarMoraAutomaticamente, o => o.Ignore())
                .ForMember(d => d.UltimaEjecucion,               o => o.Ignore())
                .ForMember(d => d.NotificacionesActivas,         o => o.Ignore())
                .ForMember(d => d.WhatsAppActivo,                o => o.Ignore())
                .ForMember(d => d.EmailActivo,                   o => o.Ignore())
                .ForMember(d => d.CanalPreferido,                o => o.Ignore())
                .ForMember(d => d.NotificarProximoVencimiento,   o => o.Ignore())
                .ForMember(d => d.DiasAntesNotificacionPreventiva, o => o.Ignore())
                .ForMember(d => d.NotificarCuotaVencida,         o => o.Ignore())
                .ForMember(d => d.NotificarMoraAcumulada,        o => o.Ignore())
                .ForMember(d => d.FrecuenciaRecordatorioMora,    o => o.Ignore())
                .ForMember(d => d.MaximoNotificacionesDiarias,   o => o.Ignore())
                .ForMember(d => d.MaximoNotificacionesPorCuota,  o => o.Ignore())
                .ForMember(d => d.HoraInicioEnvio,               o => o.Ignore())
                .ForMember(d => d.HoraFinEnvio,                  o => o.Ignore())
                .ForMember(d => d.EnviarFinDeSemana,             o => o.Ignore())
                .ForMember(d => d.DiasMaximosSinGestion,         o => o.Ignore())
                .ForMember(d => d.DiasParaCumplirPromesa,        o => o.Ignore())
                .ForMember(d => d.MaximoCuotasAcuerdo,           o => o.Ignore())
                .ForMember(d => d.DiasGraciaIncumplimientoAcuerdo, o => o.Ignore())
                .ForMember(d => d.PorcentajeMinimoEntrega,       o => o.Ignore())
                .ForMember(d => d.PermitirCondonacionMora,       o => o.Ignore())
                .ForMember(d => d.PorcentajeMaximoCondonacion,   o => o.Ignore())
                .ForMember(d => d.BloqueoAutomaticoActivo,       o => o.Ignore())
                .ForMember(d => d.DiasParaBloquear,              o => o.Ignore())
                .ForMember(d => d.CuotasVencidasParaBloquear,    o => o.Ignore())
                .ForMember(d => d.MontoMoraParaBloquear,         o => o.Ignore())
                .ForMember(d => d.TipoBloqueo,                   o => o.Ignore())
                .ForMember(d => d.DesbloqueoAutomatico,          o => o.Ignore())
                .ForMember(d => d.ImpactarScorePorMora,          o => o.Ignore())
                .ForMember(d => d.PuntosRestarPorCuotaVencida,   o => o.Ignore())
                .ForMember(d => d.PuntosRestarPorDiaMora,        o => o.Ignore())
                .ForMember(d => d.PuntosMaximosARestar,          o => o.Ignore())
                .ForMember(d => d.RecuperarScoreAlPagar,         o => o.Ignore())
                .ForMember(d => d.PorcentajeRecuperacionScore,   o => o.Ignore());

            // ConfiguracionExpandida (lectura): la entidad completa hacia el ViewModel
            // expandido. Los campos de Tramos no existen en la entidad y quedan en default.
            CreateMap<ConfiguracionMora, ConfiguracionMoraExpandidaViewModel>();

            // Mapeo para AlertaMora
            CreateMap<AlertaMora, AlertaMoraViewModel>().ReverseMap();
            
            CreateMap<AlertaCobranza, AlertaCobranzaViewModel>()
                .ForMember(dest => dest.ClienteNombre, opt => opt.MapFrom(src =>
                    src.Cliente != null ? src.Cliente.ToDisplayName() : string.Empty))
                .ForMember(dest => dest.ClienteDocumento, opt => opt.MapFrom(src =>
                    src.Cliente != null ? src.Cliente.NumeroDocumento : string.Empty))
                .ForMember(dest => dest.TipoNombre, opt => opt.MapFrom(src => src.Tipo.ToString()))
                .ForMember(dest => dest.RowVersion, opt => opt.MapFrom(src => src.RowVersion))
                .ForMember(dest => dest.CreatedAt, opt => opt.MapFrom(src => src.CreatedAt))
                .ForMember(dest => dest.Leida, opt => opt.MapFrom(src => src.UpdatedAt != null && src.UpdatedAt > src.CreatedAt))
                .ForMember(dest => dest.Titulo, opt => opt.MapFrom(src =>
                    src.Cliente != null ? $"Alerta: {src.Cliente.NombreCompleto}" : "Alerta de cobranza"))
                .ForMember(dest => dest.ColorAlerta, opt => opt.MapFrom(src => GetColorAlerta(src.Prioridad)))
                .ForMember(dest => dest.IconoAlerta, opt => opt.MapFrom(src => GetIconoAlerta(src.Prioridad)));
            CreateMap<AlertaCobranzaViewModel, AlertaCobranza>();

            // =======================
            // AlertaStock
            // =======================
            CreateMap<AlertaStock, AlertaStockViewModel>()
                .ForMember(dest => dest.ProductoCodigo, opt => opt.MapFrom(src => src.Producto != null ? src.Producto.Codigo : string.Empty))
                .ForMember(dest => dest.ProductoNombre, opt => opt.MapFrom(src => src.Producto != null ? src.Producto.Nombre : string.Empty))
                .ForMember(dest => dest.CategoriaNombre, opt => opt.MapFrom(src => src.Producto != null && src.Producto.Categoria != null ? src.Producto.Categoria.Nombre : string.Empty))
                .ForMember(dest => dest.MarcaNombre, opt => opt.MapFrom(src => src.Producto != null && src.Producto.Marca != null ? src.Producto.Marca.Nombre : string.Empty))
                .ForMember(dest => dest.PorcentajeStockMinimo, opt => opt.MapFrom(src =>
                    src.StockMinimo == 0 ? 0 : (src.StockActual / src.StockMinimo) * 100))
                .ForMember(dest => dest.DiasDesdeAlerta, opt => opt.MapFrom(src =>
                    (int)(DateTime.UtcNow - src.FechaAlerta).TotalDays))
                .ForMember(dest => dest.EstaVencida, opt => opt.MapFrom(src =>
                    src.FechaResolucion == null && (DateTime.UtcNow - src.FechaAlerta).TotalDays > 30));

            CreateMap<AlertaStockViewModel, AlertaStock>()
                .ForMember(dest => dest.Producto, opt => opt.Ignore());

            // =======================
            // PrecioHistorico
            // =======================
            CreateMap<PrecioHistorico, PrecioHistoricoViewModel>()
                .ForMember(dest => dest.ProductoCodigo, opt => opt.MapFrom(src => src.Producto != null ? src.Producto.Codigo : string.Empty))
                .ForMember(dest => dest.ProductoNombre, opt => opt.MapFrom(src => src.Producto != null ? src.Producto.Nombre : string.Empty))
                .ForMember(dest => dest.PorcentajeCambioCompra, opt => opt.MapFrom(src =>
                    src.PrecioCompraAnterior == 0 ? 0 : ((src.PrecioCompraNuevo - src.PrecioCompraAnterior) / src.PrecioCompraAnterior) * 100))
                .ForMember(dest => dest.PorcentajeCambioVenta, opt => opt.MapFrom(src =>
                    src.PrecioVentaAnterior == 0 ? 0 : ((src.PrecioVentaNuevo - src.PrecioVentaAnterior) / src.PrecioVentaAnterior) * 100))
                .ForMember(dest => dest.MargenAnterior, opt => opt.MapFrom(src =>
                    src.PrecioCompraAnterior == 0 ? 0 : ((src.PrecioVentaAnterior - src.PrecioCompraAnterior) / src.PrecioCompraAnterior) * 100))
                .ForMember(dest => dest.MargenNuevo, opt => opt.MapFrom(src =>
                    src.PrecioCompraNuevo == 0 ? 0 : ((src.PrecioVentaNuevo - src.PrecioCompraNuevo) / src.PrecioCompraNuevo) * 100));

            CreateMap<PrecioHistoricoViewModel, PrecioHistorico>()
                .ForMember(dest => dest.Producto, opt => opt.Ignore());

            // =======================
            // Caja
            // =======================
            CreateMap<Caja, CajaViewModel>();

            CreateMap<CajaViewModel, Caja>()
                .ForMember(dest => dest.Aperturas, opt => opt.Ignore())
                .ForMember(dest => dest.CreatedAt, opt => opt.Ignore())
                .ForMember(dest => dest.UpdatedAt, opt => opt.Ignore())
                .ForMember(dest => dest.CreatedBy, opt => opt.Ignore())
                .ForMember(dest => dest.UpdatedBy, opt => opt.Ignore())
                .ForMember(dest => dest.IsDeleted, opt => opt.Ignore())
                .ForMember(dest => dest.RowVersion, opt => opt.Ignore());

            // =======================
            // Autorizaciones
            // =======================
            CreateMap<UmbralAutorizacion, UmbralAutorizacionViewModel>().ReverseMap();

            CreateMap<SolicitudAutorizacion, GestionarSolicitudViewModel>();

            CreateMap<GestionarSolicitudViewModel, SolicitudAutorizacion>()
                .ForMember(dest => dest.UsuarioAutorizador, opt => opt.Ignore())
                .ForMember(dest => dest.FechaResolucion, opt => opt.Ignore());

            // =======================
            // Devoluciones y Garantías
            // =======================
            CreateMap<Garantia, CrearGarantiaViewModel>();

            CreateMap<CrearGarantiaViewModel, Garantia>()
                .ForMember(dest => dest.VentaDetalle, opt => opt.Ignore())
                .ForMember(dest => dest.Producto, opt => opt.Ignore())
                .ForMember(dest => dest.Cliente, opt => opt.Ignore())
                .ForMember(dest => dest.NumeroGarantia, opt => opt.Ignore())
                .ForMember(dest => dest.FechaVencimiento, opt => opt.Ignore())
                .ForMember(dest => dest.Estado, opt => opt.Ignore());

            CreateMap<RMA, CrearRMAViewModel>();

            CreateMap<CrearRMAViewModel, RMA>()
                .ForMember(dest => dest.Devolucion, opt => opt.Ignore())
                .ForMember(dest => dest.Proveedor, opt => opt.Ignore())
                .ForMember(dest => dest.NumeroRMA, opt => opt.Ignore())
                .ForMember(dest => dest.FechaSolicitud, opt => opt.Ignore())
                .ForMember(dest => dest.Estado, opt => opt.Ignore());

            CreateMap<RMA, GestionarRMAViewModel>()
                .ForMember(dest => dest.RMA, opt => opt.MapFrom(src => src));

            CreateMap<GestionarRMAViewModel, RMA>()
                .ForMember(dest => dest.Devolucion, opt => opt.Ignore())
                .ForMember(dest => dest.Proveedor, opt => opt.Ignore());

            // =======================
            // Ticket
            // =======================
            CreateMap<Ticket, TicketViewModel>()
                .ForMember(d => d.TipoNombre,   o => o.MapFrom(s => s.Tipo.GetDisplayName()))
                .ForMember(d => d.EstadoNombre, o => o.MapFrom(s => s.Estado.GetDisplayName()));

            CreateMap<Ticket, TicketDetalleViewModel>()
                .ForMember(d => d.TipoNombre,   o => o.MapFrom(s => s.Tipo.GetDisplayName()))
                .ForMember(d => d.EstadoNombre, o => o.MapFrom(s => s.Estado.GetDisplayName()));

            CreateMap<CreateTicketRequest, Ticket>()
                .ForMember(d => d.UrlOrigen,       o => o.MapFrom(s => UrlOrigenSegura.Normalizar(s.UrlOrigen)))
                .ForMember(d => d.Id,              o => o.Ignore())
                .ForMember(d => d.Estado,          o => o.Ignore())
                .ForMember(d => d.Resolucion,      o => o.Ignore())
                .ForMember(d => d.ResueltoPor,     o => o.Ignore())
                .ForMember(d => d.FechaResolucion, o => o.Ignore())
                .ForMember(d => d.Adjuntos,        o => o.Ignore())
                .ForMember(d => d.ChecklistItems,  o => o.Ignore())
                .ForMember(d => d.CreatedAt,       o => o.Ignore())
                .ForMember(d => d.CreatedBy,       o => o.Ignore())
                .ForMember(d => d.UpdatedAt,       o => o.Ignore())
                .ForMember(d => d.UpdatedBy,       o => o.Ignore())
                .ForMember(d => d.IsDeleted,       o => o.Ignore())
                .ForMember(d => d.RowVersion,      o => o.Ignore());

            CreateMap<UpdateTicketRequest, Ticket>()
                .ForMember(d => d.Id,              o => o.Ignore())
                .ForMember(d => d.Estado,          o => o.Ignore())
                .ForMember(d => d.ModuloOrigen,    o => o.Ignore())
                .ForMember(d => d.VistaOrigen,     o => o.Ignore())
                .ForMember(d => d.UrlOrigen,       o => o.Ignore())
                .ForMember(d => d.ContextKey,      o => o.Ignore())
                .ForMember(d => d.Resolucion,      o => o.Ignore())
                .ForMember(d => d.ResueltoPor,     o => o.Ignore())
                .ForMember(d => d.FechaResolucion, o => o.Ignore())
                .ForMember(d => d.Adjuntos,        o => o.Ignore())
                .ForMember(d => d.ChecklistItems,  o => o.Ignore())
                .ForMember(d => d.CreatedAt,       o => o.Ignore())
                .ForMember(d => d.CreatedBy,       o => o.Ignore())
                .ForMember(d => d.UpdatedAt,       o => o.Ignore())
                .ForMember(d => d.UpdatedBy,       o => o.Ignore())
                .ForMember(d => d.IsDeleted,       o => o.Ignore())
                .ForMember(d => d.RowVersion,      o => o.Ignore());

            CreateMap<TicketAdjunto, TicketAdjuntoViewModel>();

            CreateMap<TicketChecklistItem, TicketChecklistItemViewModel>();

        }

        private static string? BuildResumenFormaPagoItem(
            TipoPago? tipoPago,
            int? planId,
            decimal? pct,
            decimal? monto)
        {
            if (tipoPago == null && planId == null) return null;

            var partes = new List<string>();
            if (tipoPago.HasValue)
            {
                partes.Add(tipoPago.Value switch
                {
                    TipoPago.Efectivo        => "Efectivo",
                    TipoPago.Transferencia   => "Transferencia",
                    TipoPago.TarjetaDebito   => "Tarjeta Débito",
                    TipoPago.TarjetaCredito  => "Tarjeta Crédito",
                    TipoPago.Cheque          => "Cheque",
                    TipoPago.CreditoPersonal => "Crédito Personal",
                    TipoPago.MercadoPago     => "Mercado Pago",
                    TipoPago.CuentaCorriente => "Cuenta Corriente",
                    TipoPago.NotaCredito => "Nota de crédito",
                    _                        => tipoPago.Value.ToString()
                });
            }
            if (planId.HasValue && pct.HasValue)
            {
                var signo = pct.Value > 0 ? "+" : string.Empty;
                var ajusteLabel = monto.HasValue && monto.Value > 0 ? "Recargo"
                    : monto.HasValue && monto.Value < 0 ? "Descuento"
                    : "Sin ajuste";
                partes.Add($"{ajusteLabel} {signo}{pct.Value:0.##}%");
            }
            return partes.Count > 0 ? string.Join(" — ", partes) : null;
        }

        private static string GetColorAlerta(PrioridadAlerta prioridad)
        {
            return prioridad switch
            {
                PrioridadAlerta.Critica => "dark",
                PrioridadAlerta.Alta => "danger",
                PrioridadAlerta.Media => "warning",
                PrioridadAlerta.Baja => "info",
                _ => "secondary"
            };
        }

        private static string GetIconoAlerta(PrioridadAlerta prioridad)
        {
            return prioridad switch
            {
                PrioridadAlerta.Critica => "bi bi-exclamation-octagon-fill",
                PrioridadAlerta.Alta => "bi bi-exclamation-triangle-fill",
                PrioridadAlerta.Media => "bi bi-exclamation-circle-fill",
                PrioridadAlerta.Baja => "bi bi-info-circle-fill",
                _ => "bi bi-bell"
            };
        }
    }
}
