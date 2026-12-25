using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text.Json;
using TheBuryProject.Models.Enums;
using TheBuryProject.Validation;

namespace TheBuryProject.ViewModels
{
    public class VentaViewModel
    {
        public int Id { get; set; }

        /// <summary>
        /// RowVersion para control de concurrencia optimista.
        /// Debe enviarse en POST para detectar conflictos.
        /// </summary>
        public byte[]? RowVersion { get; set; }

        /// <summary>D-06: huella de la comparación de importes que el usuario aceptó. Solo la usa la edición.</summary>
        public string? ConfirmacionImportes { get; set; }

        /// <summary>
        /// Precios de armado y envío que el formulario tenía en pantalla ("tipo:precio;..."). Solo se compara con los
        /// vigentes en modo dolarizado; nunca se usa para calcular un importe.
        /// </summary>
        public string? PreciosServiciosMostrados { get; set; }

        /// <summary>D-06: comparación pendiente de confirmar al volver a mostrar el formulario.</summary>
        [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever]
        public ComparacionImportesViewModel? ImportesAConfirmar { get; set; }

        /// <summary>
        /// FIN-S-018: la emite el formulario de alta (GET) y es obligatoria en el POST de alta; el servicio la usa para que un
        /// reintento o doble envío devuelva la venta ya creada. Nunca se aplica en la edición.
        /// </summary>
        public Guid? IdempotencyKey { get; set; }

        /// <summary>Fase 4.9: clave del envío que confirmó la venta (solo lectura: la fija el servidor).</summary>
        public Guid? ClaveConfirmacion { get; set; }

        /// <summary>Fase 4.9: moneda comercial elegida por el vendedor (ARS por defecto; la sugerencia sale del selector global solo en ventas nuevas).</summary>
        public TheBuryProject.Models.Enums.CodigoMoneda MonedaComercial { get; set; } = TheBuryProject.Models.Enums.CodigoMoneda.ARS;

        /// <summary>Fase 4.9: registro de la cotización con la que el vendedor vio los importes en USD. Si al guardar o confirmar la vigente es otra, se pide reconfirmar.</summary>
        public int? CotizacionPactoMostradaId { get; set; }

        // Fase 4.9: pacto en USD (solo lectura: lo calcula y lo fija el servidor).
        public decimal? TotalPactadoUsd { get; set; }
        public decimal? CotizacionPactada { get; set; }
        public int? CotizacionPactadaId { get; set; }
        public string? CotizacionPactadaFuente { get; set; }
        public DateTime? CotizacionPactadaFechaUtc { get; set; }

        /// <summary>
        /// FIN-S-018: huella del formulario enviado, calculada por el controlador (HuellaFormulario). No se enlaza desde el
        /// cliente. Si es null (llamadores directos del servicio) se usa una huella derivada de este modelo.
        /// </summary>
        [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever]
        public string? HuellaSolicitud { get; set; }

        /// <summary>
        /// P-02 / P5: versión de criterio fiscal de la venta (solo lectura: la fija el servidor al crearla; nunca se enlaza
        /// desde el cliente ni se mapea de vuelta a la entidad).
        /// </summary>
        [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever]
        public int CriterioFiscalVersion { get; set; } = Helpers.CriterioFiscalRegistry.VersionInicial;

        /// <summary>P-02: alícuota de servicios congelada en la venta (solo lectura; no se bindea ni se mapea de vuelta).</summary>
        [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever]
        public decimal? AlicuotaServiciosSnapshot { get; set; }

        [Display(Name = "Número")]
        public string Numero { get; set; } = string.Empty;

        /// <summary>Cotización guardada de la que nació la venta (solo lectura; sin equivalente con ese nombre en la entidad).</summary>
        public int? CotizacionGuardadaId { get; set; }

        /// <summary>H-01: «COT-…» original cuando la venta fue renumerada a «VTA-…» (solo lectura).</summary>
        [Display(Name = "Número de cotización de origen")]
        public string? NumeroOrigen { get; set; }

        [Display(Name = "Cliente")]
        [Required(ErrorMessage = "El cliente es requerido")]
        public int ClienteId { get; set; }

        public string ClienteNombre { get; set; } = string.Empty;
        public string ClienteDocumento { get; set; } = string.Empty;
        /// <summary>Tipo de <see cref="ClienteDocumento"/> (TiposDocumentoIdentidad); vacío = DNI. Solo lectura.</summary>
        public string? ClienteTipoDocumento { get; set; }

        // Sólo lectura, para precargar el paso Envío del wizard al tildar "Tiene envío"
        // con un cliente ya seleccionado (no viajan de vuelta al servidor).
        public string? ClienteTelefono { get; set; }
        public string? ClienteDomicilio { get; set; }
        public string? ClienteLocalidad { get; set; }
        public string? ClienteProvincia { get; set; }
        public string? ClienteCodigoPostal { get; set; }

        [Display(Name = "Fecha de Venta")]
        [Required]
        [DataType(DataType.Date)]
        public DateTime FechaVenta { get; set; } = DateTime.UtcNow;

        [Display(Name = "Estado")]
        public EstadoVenta Estado { get; set; } = EstadoVenta.Cotizacion;

        [Display(Name = "Tipo de Pago")]
        [Required(ErrorMessage = "El tipo de pago es requerido")]
        public TipoPago TipoPago { get; set; } = TipoPago.Efectivo;

        /// <summary>
        /// H4-E2: nota de crédito del cliente que paga la venta. Solo aplica con TipoPago = NotaCredito; con cualquier
        /// otro medio el servidor la descarta. El backend revalida cliente, estado, vencimiento y saldo.
        /// </summary>
        public int? NotaCreditoId { get; set; }

        [Display(Name = "Subtotal")]
        [DisplayFormat(DataFormatString = "{0:C2}")]
        public decimal Subtotal { get; set; }

        [Display(Name = "Descuento")]
        [DisplayFormat(DataFormatString = "{0:C2}")]
        public decimal Descuento { get; set; }

        /// <summary>El formulario mostró los descuentos en solo lectura (sin ventas.discount): los que tenga la venta se conservan al guardar.</summary>
        public bool DescuentosSoloLectura { get; set; }

        [Display(Name = "IVA")]
        [DisplayFormat(DataFormatString = "{0:C2}")]
        public decimal IVA { get; set; }

        [Display(Name = "Total")]
        [DisplayFormat(DataFormatString = "{0:C2}")]
        public decimal Total { get; set; }

        /// <summary>
        /// Fase 4.8: cotización del dólar registrada en la operación (Venta.CotizacionAplicada), solo para mostrarla en la moneda de
        /// visualización con SU cotización. Null = operación en pesos sin cotización: se muestra en pesos. Nunca se lee del formulario.
        /// </summary>
        [Microsoft.AspNetCore.Mvc.ModelBinding.BindNever]
        public decimal? CotizacionOperacion { get; set; }

        [Display(Name = "Crédito Personal")]
        public int? CreditoId { get; set; }
        public string? CreditoNumero { get; set; }

        public int? AperturaCajaId { get; set; }

        [Display(Name = "Vendedor")]
        public string? VendedorUserId { get; set; }

        // Autorización
        [Display(Name = "Estado Autorización")]
        public EstadoAutorizacionVenta EstadoAutorizacion { get; set; } = EstadoAutorizacionVenta.NoRequiere;

        public bool RequiereAutorizacion { get; set; } = false;
        public string? UsuarioSolicita { get; set; }
        public DateTime? FechaSolicitudAutorizacion { get; set; }
        public string? UsuarioAutoriza { get; set; }
        public DateTime? FechaAutorizacion { get; set; }
        public string? MotivoAutorizacion { get; set; }
        public string? MotivoRechazo { get; set; }
        public string? RazonesAutorizacionJson { get; set; }

        /// <summary>
        /// Deserializa RazonesAutorizacionJson de forma segura. Vacío si no hay datos
        /// persistidos o el JSON está corrupto (ventas guardadas antes de esta trazabilidad).
        /// </summary>
        public IReadOnlyList<RazonAutorizacion> RazonesAutorizacion
        {
            get
            {
                if (string.IsNullOrWhiteSpace(RazonesAutorizacionJson))
                {
                    return Array.Empty<RazonAutorizacion>();
                }

                try
                {
                    var razones = JsonSerializer.Deserialize<List<RazonAutorizacion>>(RazonesAutorizacionJson);
                    return razones ?? (IReadOnlyList<RazonAutorizacion>)Array.Empty<RazonAutorizacion>();
                }
                catch (JsonException)
                {
                    return Array.Empty<RazonAutorizacion>();
                }
            }
        }

        [Display(Name = "Vendedor")]
        [StringLength(200)]
        public string? VendedorNombre { get; set; }

        [Display(Name = "Observaciones")]
        [DataType(DataType.MultilineText)]
        [StringLength(500)]
        public string? Observaciones { get; set; }

        public DateTime? FechaConfirmacion { get; set; }
        public DateTime? FechaFacturacion { get; set; }
        public DateTime? FechaEntrega { get; set; }
        public DateTime? FechaCancelacion { get; set; }
        public string? MotivoCancelacion { get; set; }

        [Display(Name = "Detalles de la Venta")]
        public List<VentaDetalleViewModel> Detalles { get; set; } = new List<VentaDetalleViewModel>();

        public List<FacturaViewModel> Facturas { get; set; } = new List<FacturaViewModel>();

        public List<FacturaAlicuotaResumenViewModel> ResumenAlicuotasFactura { get; set; } = new();

        // Datos adicionales según tipo de pago
        public DatosTarjetaViewModel? DatosTarjeta { get; set; }
        public DatosChequeViewModel? DatosCheque { get; set; }
        public DatosCreditoPersonallViewModel? DatosCreditoPersonall { get; set; }

        /// <summary>
        /// Checkbox del wizard ("Esta venta tiene envío"). La fila VentaEnvio sólo
        /// existe si esto está en true: es la autoridad para crear/editar/borrar,
        /// igual que TipoPago decide DatosTarjeta/DatosCheque.
        /// </summary>
        [Display(Name = "Tiene envío")]
        public bool TieneEnvio { get; set; }

        public VentaEnvioViewModel? Envio { get; set; }

        [Display(Name = "Recargo debito")]
        [DisplayFormat(DataFormatString = "{0:C2}")]
        public decimal RecargoDebitoAplicado { get; set; }

        /// <summary>Descuento/recargo de Efectivo/Transferencia aplicado (ver Venta.AjusteMedioPagoMonto).</summary>
        public decimal? AjusteMedioPagoPorcentaje { get; set; }
        public decimal? AjusteMedioPagoMonto { get; set; }

        // Datos de financiamiento
        [Display(Name = "Anticipo"), DataType(DataType.Currency)]
        [MontoArgentino]
        public decimal? Anticipo { get; set; }

        public DateTime CreatedAt { get; set; }

        /// <summary>
        /// Permite forzar excepción documental en create cuando el usuario tiene permiso de autorización.
        /// </summary>
        public bool AplicarExcepcionDocumental { get; set; }

        /// <summary>
        /// Motivo obligatorio para la excepción documental en create.
        /// </summary>
        [StringLength(500)]
        public string? MotivoExcepcionDocumentalCreate { get; set; }

        #region Presentación

        public string EstadoDisplay => Helpers.EnumHelper.GetDisplayName(Estado);

        /// <summary>
        /// DEF-007: la venta se canceló sola por falta de movimiento. Lo marca <see cref="Services.VencimientoSinActividadConsulta"/>
        /// desde el evento de auditoría del vencimiento, nunca desde el texto del motivo.
        /// </summary>
        public bool VencidaSinActividad { get; set; }

        /// <summary>
        /// «Venció sin actividad (N días)» si la venta se canceló sola por falta de movimiento; null en cualquier otro caso. Un motivo
        /// manual con el mismo texto no basta (DEF-007): hace falta <see cref="VencidaSinActividad"/>. El plazo sale del motivo que
        /// escribió el vencimiento; si no se puede leer, queda solo «Venció sin actividad».
        /// </summary>
        public string? VencioSinActividad =>
            Estado == EstadoVenta.Cancelada && VencidaSinActividad
                ? Helpers.VencimientoSinActividadTexto.Etiqueta(MotivoCancelacion) ?? Helpers.VencimientoSinActividadTexto.Prefijo
                : null;

        public string EstadoBadgeClass => Estado switch
        {
            EstadoVenta.Cotizacion => "badge bg-secondary",
            EstadoVenta.Presupuesto => "badge bg-info text-dark",
            EstadoVenta.Confirmada => "badge bg-primary",
            EstadoVenta.Facturada => "badge bg-success",
            EstadoVenta.Entregada => "badge bg-dark text-light",
            EstadoVenta.Cancelada => "badge bg-danger",
            EstadoVenta.PendienteRequisitos => "badge bg-warning text-dark",
            EstadoVenta.PendienteFinanciacion => "badge bg-info",
            _ => "badge bg-secondary"
        };

        public string EstadoAutorizacionDisplay => EstadoAutorizacion switch
        {
            EstadoAutorizacionVenta.NoRequiere => "No Requiere",
            EstadoAutorizacionVenta.PendienteAutorizacion => "Pendiente",
            EstadoAutorizacionVenta.Autorizada => "Autorizada",
            EstadoAutorizacionVenta.Rechazada => "Rechazada",
            _ => EstadoAutorizacion.ToString()
        };

        #endregion

        #region Estado del Crédito (para ventas con TipoPago = CreditoPersonal)

        /// <summary>
        /// Estado del crédito asociado a la venta.
        /// Se usa para determinar botones en la vista.
        /// </summary>
        public EstadoCredito? CreditoEstado { get; set; }

        /// <summary>
        /// Fecha en que se configuró el financiamiento.
        /// Se usa como flag persistente para evitar redireccionamientos repetidos.
        /// </summary>
        public DateTime? FechaConfiguracionCredito { get; set; }

        /// <summary>
        /// Indica si el financiamiento ya fue configurado (flag persistente).
        /// </summary>
        public bool FinanciamientoConfigurado => FechaConfiguracionCredito.HasValue;

        /// <summary>
        /// Indica si el crédito está pendiente de configuración del plan
        /// </summary>
        public bool CreditoPendienteConfiguracion =>
            TipoPago == TipoPago.CreditoPersonal &&
            CreditoId.HasValue &&
            CreditoEstado == EstadoCredito.PendienteConfiguracion &&
            !FinanciamientoConfigurado; // Si ya está configurado, no mostrar como pendiente

        /// <summary>
        /// Indica si el crédito ya fue configurado y está listo para confirmar.
        /// Usa tanto el estado del crédito como el flag persistente.
        /// </summary>
        public bool CreditoConfigurado =>
            TipoPago == TipoPago.CreditoPersonal &&
            CreditoId.HasValue &&
            (CreditoEstado == EstadoCredito.Configurado || FinanciamientoConfigurado);

        /// <summary>
        /// Indica si el crédito ya fue generado (cuotas creadas)
        /// </summary>
        public bool CreditoGenerado =>
            TipoPago == TipoPago.CreditoPersonal &&
            CreditoId.HasValue &&
            (CreditoEstado == EstadoCredito.Generado ||
             CreditoEstado == EstadoCredito.Activo ||
             CreditoEstado == EstadoCredito.Finalizado);

        #endregion

        #region Permisos de acción

        public bool PuedeEditar => Estado == EstadoVenta.Cotizacion || 
                                   Estado == EstadoVenta.Presupuesto || 
                                   Estado == EstadoVenta.PendienteRequisitos ||
                                   Estado == EstadoVenta.PendienteFinanciacion;

        /// <summary>
        /// Para ventas con crédito personal:
        /// - PendienteFinanciacion: NO puede confirmar (debe configurar primero)
        /// - Con financiación configurada (FechaConfiguracionCredito): PUEDE confirmar
        /// Para ventas sin crédito, usa la lógica original. Una venta en Cotización
        /// (típicamente convertida desde el módulo Cotizacion) puede confirmarse en
        /// forma directa: el paso intermedio "Preparar venta" (Cotización→Presupuesto)
        /// no aporta lógica de negocio y se omite para los medios sin crédito.
        /// </summary>
        public bool PuedeConfirmar
        {
            get
            {
                // No se puede confirmar si está en PendienteFinanciacion
                if (Estado == EstadoVenta.PendienteFinanciacion)
                    return false;

                var estadoValido = Estado == EstadoVenta.Cotizacion
                    || Estado == EstadoVenta.Presupuesto
                    || Estado == EstadoVenta.PendienteRequisitos;
                var autorizacionOk = !RequiereAutorizacion || EstadoAutorizacion == EstadoAutorizacionVenta.Autorizada;

                if (TipoPago == TipoPago.CreditoPersonal)
                {
                    // Solo puede confirmar si crédito está Configurado
                    return estadoValido && autorizacionOk && CreditoConfigurado;
                }

                return estadoValido && autorizacionOk;
            }
        }

        /// <summary>
        /// Muestra botón "Configurar Crédito" si:
        /// - Es crédito personal Y
        /// - Está en PendienteFinanciacion O tiene crédito PendienteConfiguracion
        /// </summary>
        public bool PuedeConfigurarCredito =>
            TipoPago == TipoPago.CreditoPersonal &&
            CreditoId.HasValue &&
            (Estado == EstadoVenta.PendienteFinanciacion || CreditoPendienteConfiguracion);

        /// <summary>
        /// "Preparar venta" (Cotización→Presupuesto) solo sobrevive para crédito
        /// personal, donde la venta convertida desde Cotización aún no tiene crédito
        /// asociado y debe pasar por el flujo de configuración. Para el resto de los
        /// medios de pago se confirma directamente desde Cotización.
        /// </summary>
        public bool PuedePrepararVenta =>
            Estado == EstadoVenta.Cotizacion && TipoPago == TipoPago.CreditoPersonal;

        public bool PuedeFacturar =>
            Estado == EstadoVenta.Confirmada && (!RequiereAutorizacion || EstadoAutorizacion == EstadoAutorizacionVenta.Autorizada);

        /// <summary>
        /// Habilita la acción combinada "Confirmar y facturar" (un solo paso) para el
        /// caso de mostrador: la venta puede confirmarse y no usa crédito personal
        /// (el crédito requiere contrato/configuración y no es facturable en un click).
        /// </summary>
        public bool PuedeConfirmarYFacturar =>
            PuedeConfirmar && TipoPago != TipoPago.CreditoPersonal;

        public bool PuedeCancelar => Estado != EstadoVenta.Cancelada;

        // Una venta cancelada antes de que la cancelación cerrara su autorización conserva el estado pendiente: ya no hay qué autorizar.
        public bool PuedeAutorizar => EstadoAutorizacion == EstadoAutorizacionVenta.PendienteAutorizacion && Estado != EstadoVenta.Cancelada;

        public bool PuedeCrearDevolucion =>
            Estado == EstadoVenta.Confirmada || Estado == EstadoVenta.Facturada || Estado == EstadoVenta.Entregada;

        // Montos derivados en backend (fórmula única en VentaMontos): Total = productos; el envío es
        // un concepto separado; TotalACobrar = lo que el cliente entrega; TotalFacturable = lo que cubre
        // el comprobante (hoy = Total, sin envío).
        public decimal ImporteEnvio => Helpers.VentaMontos.NormalizarImporteEnvio(Envio?.CostoEnvio);

        /// <summary>Envío cobrado aparte de Total (sólo envíos legacy); el envío nuevo ya está dentro de Total.</summary>
        public decimal ImporteEnvioFueraDelTotal => Helpers.VentaMontos.NormalizarImporteEnvio(Envio?.CostoFueraDelTotal);

        public decimal TotalACobrar => Helpers.VentaMontos.CalcularTotalACobrar(Total, Envio?.CostoFueraDelTotal);

        /// <summary>Armados (por unidad × cantidad) incluidos en Total, sin recargo.</summary>
        public decimal TotalArmados => Detalles?.Sum(d => d.ArmadoSubtotal) ?? 0m;

        /// <summary>Envío incluido en Total (sin recargo). 0 en envíos legacy.</summary>
        public decimal ImporteEnvioIncluido => Envio is { IncluidoEnTotal: true } ? ImporteEnvio : 0m;

        /// <summary>Recargo por forma de pago sobre productos + armados + envío (el ajuste global de pago/débito).</summary>
        public decimal RecargoFormaPago
        {
            get
            {
                var recargo = DatosTarjeta?.MontoAjustePagoAplicado ?? DatosTarjeta?.RecargoAplicado ?? 0m;
                return recargo > 0m ? recargo : 0m;
            }
        }

        public decimal TotalFacturable => Helpers.VentaMontos.CalcularTotalFacturable(Total);

        /// <summary>
        /// P9-A (decisión del propietario, 2026-12-15): ajuste del medio de pago (recargo o descuento del plan, recargo de débito o
        /// ajuste de Efectivo/Transferencia) que integra <see cref="Total"/>: el mismo importe que informa el comprobante
        /// (<see cref="Helpers.FacturaComprobanteBuilder"/>), calculado igual (lo que suman productos, armados y envío incluido, con el
        /// redondeo a pesos del criterio fiscal de la venta). El monto guardado del plan puede tener centavos que el total no incluye;
        /// este no cambia ningún importe guardado. null sin detalle (no hay contra qué medirlo).
        /// </summary>
        public decimal? AjusteMedioPagoIntegradoEnTotal()
        {
            if (Detalles == null || Detalles.Count == 0)
                return null;

            var criterio = Helpers.CriterioFiscalRegistry.Resolver(CriterioFiscalVersion, AlicuotaServiciosSnapshot);
            var lineas = FacturaAlicuotaResumenBuilder.Build(Detalles, ImporteEnvioIncluido, criterio)
                .Select(r => (r.PorcentajeIVA, r.Total, r.BaseImponible, r.IVA))
                .ToList();
            var discriminacion = criterio.Discriminar(
                Total,
                lineas,
                new Helpers.RecargoMedioPagoIva.AjusteMedioContexto(
                    DatosTarjeta == null ? AjusteMedioPagoMonto : null,
                    criterio.DescuentoDeMedioSoloSobreProductos ? TotalArmados + ImporteEnvioIncluido : 0m,
                    criterio.AlicuotaServicios));
            return discriminacion.Partes.Sum(p => p.Bruto);
        }

        public bool PuedeCambiarEstadoEnvio =>
            Envio != null && !Envio.EsTerminal && Estado != EstadoVenta.Cancelada;

        public bool TieneExcepcionDocumentalRegistrada => TryGetUltimaExcepcionDocumental(out _, out _, out _);

        public DateTime? FechaExcepcionDocumental
        {
            get
            {
                return TryGetUltimaExcepcionDocumental(out var fecha, out _, out _)
                    ? fecha
                    : null;
            }
        }

        public string? UsuarioExcepcionDocumental
        {
            get
            {
                return TryGetUltimaExcepcionDocumental(out _, out var usuario, out _)
                    ? usuario
                    : null;
            }
        }

        public string? MotivoExcepcionDocumental
        {
            get
            {
                return TryGetUltimaExcepcionDocumental(out _, out _, out var motivo)
                    ? motivo
                    : null;
            }
        }

        private bool TryGetUltimaExcepcionDocumental(out DateTime fecha, out string usuario, out string motivo)
        {
            fecha = default;
            usuario = string.Empty;
            motivo = string.Empty;

            if (string.IsNullOrWhiteSpace(MotivoAutorizacion))
            {
                return false;
            }

            var lineas = MotivoAutorizacion
                .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);

            foreach (var linea in lineas.Reverse())
            {
                if (!linea.StartsWith("EXCEPCION_DOC|", StringComparison.Ordinal))
                {
                    continue;
                }

                var partes = linea.Split('|', 4, StringSplitOptions.None);
                if (partes.Length != 4)
                {
                    continue;
                }

                if (!DateTime.TryParse(
                        partes[1],
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.RoundtripKind,
                        out fecha))
                {
                    continue;
                }

                usuario = partes[2];
                motivo = partes[3];
                return true;
            }

            return false;
        }

        #endregion
    }
}
