using TheBuryProject.Services;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.ViewModels.Mora
{
    /// <summary>
    /// ViewModel para la ficha completa de mora de un cliente
    /// </summary>
    public class FichaMoraViewModel
    {
        // Datos del cliente
        public int ClienteId { get; set; }
        public string NombreCliente { get; set; } = string.Empty;
        public string DocumentoCliente { get; set; } = string.Empty;
        public string? Telefono { get; set; }
        public string? TelefonoLaboral { get; set; }
        public string? Email { get; set; }
        public string? Direccion { get; set; }
        
        // Resumen de mora
        public ResumenMoraViewModel Resumen { get; set; } = new();
        
        // Créditos en mora
        public List<CreditoMoraViewModel> Creditos { get; set; } = new();

        /// <summary>
        /// Créditos con deuda cobrable para financiar en un acuerdo: mora de capital y también deuda solo de punitorio
        /// aplicado. No cambia la clasificación de mora de capital (<see cref="Creditos"/>, PUN-ML7).
        /// </summary>
        public List<CreditoAcuerdoViewModel> CreditosParaAcuerdo { get; set; } = new();
        
        // Alertas activas
        public List<AlertaCobranzaViewModel> AlertasActivas { get; set; } = new();
        
        // Historial de contactos
        public List<HistorialContactoViewModel> HistorialContactos { get; set; } = new();
        
        // Promesas de pago activas
        public List<PromesaPagoViewModel> PromesasPago { get; set; } = new();
        
        // Acuerdos de pago
        public List<AcuerdoPagoResumenViewModel> Acuerdos { get; set; } = new();
    }

    /// <summary>
    /// Resumen de mora del cliente
    /// </summary>
    public class ResumenMoraViewModel
    {
        public int TotalCreditosConMora { get; set; }
        public int TotalCuotasVencidas { get; set; }
        public int DiasMaxAtraso { get; set; }
        public decimal MontoCapitalVencido { get; set; }
        /// <summary>Fase 4.4: parte del capital vencido que se debe en dólares (US$); <see cref="MontoCapitalVencido"/> la incluye convertida a la cotización de hoy.</summary>
        public decimal MontoCapitalVencidoUsd { get; set; }
        /// <summary>Fase 4.5: de qué cotización sale el equivalente en pesos de la parte en dólares (vigente, vencida u origen). Null sin deuda en dólares.</summary>
        public string? EtiquetaCotizacionEquivalente { get; set; }
        public decimal MontoEnGraciaUsd { get; set; }
        public decimal MontoEnMoraUsd { get; set; }
        /// <summary>Capital pendiente vencido (sin importe de mora estimado).</summary>
        public decimal MontoTotal => MontoCapitalVencido;
        /// <summary>H-22: parte del capital vencido DENTRO de los dias de gracia (todavia no es mora; no esta en la bandeja).</summary>
        public decimal MontoEnGracia { get; set; }
        /// <summary>H-22: parte del capital vencido FUERA de la gracia (la misma deuda que cuenta la bandeja de cobranza).</summary>
        public decimal MontoEnMora { get; set; }
        public int DiasGracia { get; set; }
        public PrioridadAlerta PrioridadMaxima { get; set; }
        public EstadoGestionCobranza EstadoGestion { get; set; }
        public int ContactosRealizados { get; set; }
        public DateTime? UltimoContacto { get; set; }
        public DateTime? ProximoContacto { get; set; }
        public bool PromesaActiva { get; set; }
        public bool AcuerdoActivo { get; set; }
    }

    /// <summary>
    /// Crédito con mora
    /// </summary>
    public class CreditoMoraViewModel
    {
        public int CreditoId { get; set; }
        public string NumeroCredito { get; set; } = string.Empty;
        public DateTime FechaOtorgamiento { get; set; }
        public decimal MontoOriginal { get; set; }
        public decimal SaldoActual { get; set; }
        public int TotalCuotas { get; set; }
        public int CuotasPagadas { get; set; }
        public int CuotasVencidas { get; set; }
        public int DiasAtraso { get; set; }
        public decimal MontoCuotasVencidas { get; set; }
        /// <summary>Fase 4.4: crédito en dólares. Sus importes en dólares son la deuda; los de pesos son el equivalente a la cotización de hoy.</summary>
        public bool EsEnDolares { get; set; }
        public decimal MontoOriginalUsd { get; set; }
        public decimal SaldoActualUsd { get; set; }
        public decimal MontoCuotasVencidasUsd { get; set; }

        public List<CuotaVencidaViewModel> CuotasDetalle { get; set; } = new();
    }

    /// <summary>
    /// Cuota vencida
    /// </summary>
    public class CuotaVencidaViewModel
    {
        public int CuotaId { get; set; }
        public int NumeroCuota { get; set; }
        public DateTime FechaVencimiento { get; set; }
        public decimal MontoCapital { get; set; }
        public decimal MontoInteres { get; set; }
        public decimal MontoTotal { get; set; }
        public decimal MontoPagado { get; set; }
        public int DiasAtraso { get; set; }
        /// <summary>Fase 4.4: cuota de un crédito en dólares: la deuda es MontoTotalUsd − MontoPagadoUsd; MontoPagado son los pesos efectivamente cobrados (historia).</summary>
        public bool EsEnDolares { get; set; }
        public decimal MontoTotalUsd { get; set; }
        public decimal MontoPagadoUsd { get; set; }
        /// <summary>Saldo de la cuota en su moneda: pesos para un crédito en pesos, US$ para uno en dólares.</summary>
        public decimal SaldoEnPesos { get; set; }
        /// <summary>Fase 4.4 (C-07): para una cuota en dólares en mora, el punitorio NO puede calcularse todavía (no es cero); para una sin mora, no existe.</summary>
        public TheBuryProject.Services.Moneda.SituacionPunitorioDolares SituacionPunitorio { get; set; }
        public string? MotivoPunitorio { get; set; }
        public decimal Saldo => EsEnDolares ? Math.Max(0m, MontoTotalUsd - MontoPagadoUsd) : MontoTotal - MontoPagado;
    }

    /// <summary>
    /// Historial de contacto
    /// </summary>
    public class HistorialContactoViewModel
    {
        public int Id { get; set; }
        public DateTime FechaContacto { get; set; }
        public TipoContacto TipoContacto { get; set; }
        public ResultadoContacto Resultado { get; set; }
        public string? Observaciones { get; set; }
        public string? GestorNombre { get; set; }
        public string? Telefono { get; set; }
        public string? Email { get; set; }
        public int? DuracionMinutos { get; set; }
        public DateTime? FechaPromesaPago { get; set; }
        public decimal? MontoPromesaPago { get; set; }
        public DateTime? ProximoContacto { get; set; }
        
        public string TipoContactoNombre => TipoContacto switch
        {
            TipoContacto.LlamadaTelefonica => "Llamada Telefónica",
            TipoContacto.WhatsApp => "WhatsApp",
            TipoContacto.Email => "Email",
            TipoContacto.VisitaPresencial => "Visita Presencial",
            TipoContacto.SMS => "SMS",
            TipoContacto.NotaInterna => "Nota Interna",
            _ => "Otro"
        };

        public string ResultadoNombre => Resultado switch
        {
            ResultadoContacto.ContactoExitoso => "Contacto Exitoso",
            ResultadoContacto.NoContesta => "No Contesta",
            ResultadoContacto.NumeroEquivocado => "Número Equivocado",
            ResultadoContacto.PromesaPago => "Promesa de Pago",
            ResultadoContacto.RechazaPagar => "Rechaza Pagar",
            ResultadoContacto.SolicitaAcuerdo => "Solicita Acuerdo",
            ResultadoContacto.MensajeDejado => "Mensaje Dejado",
            ResultadoContacto.PromesaIncumplida => "Promesa Incumplida",
            ResultadoContacto.PagoRealizado => "Pago Realizado",
            _ => "Otro"
        };

        public string ResultadoColor => Resultado switch
        {
            ResultadoContacto.ContactoExitoso => "success",
            ResultadoContacto.PromesaPago => "primary",
            ResultadoContacto.PagoRealizado => "success",
            ResultadoContacto.NoContesta => "warning",
            ResultadoContacto.NumeroEquivocado => "danger",
            ResultadoContacto.RechazaPagar => "danger",
            ResultadoContacto.PromesaIncumplida => "danger",
            _ => "secondary"
        };
    }

    /// <summary>
    /// Promesa de pago
    /// </summary>
    public class PromesaPagoViewModel
    {
        public int AlertaId { get; set; }
        public DateTime FechaPromesa { get; set; }
        public decimal MontoPrometido { get; set; }
        public DateTime FechaRegistro { get; set; }
        public bool Vencida => FechaPromesa.Date < RelojComercial.Sistema.InicioDiaComercial;
        public int DiasRestantes => (FechaPromesa.Date - RelojComercial.Sistema.InicioDiaComercial).Days;
        public string EstadoPromesa => Vencida ? "Vencida" : DiasRestantes switch
        {
            0 => "Vence hoy",
            1 => "Falta 1 día",
            _ => $"Faltan {DiasRestantes} días"
        };
    }

    /// <summary>
    /// Resumen de acuerdo de pago
    /// </summary>
    /// <summary>Qué financiaría un acuerdo hoy sobre un crédito, y qué punitorio calculado queda afuera.</summary>
    public class CreditoAcuerdoViewModel
    {
        public int CreditoId { get; set; }
        public string NumeroCredito { get; set; } = string.Empty;

        /// <summary>Capital pendiente a financiar; null si no se pudo determinar (historial de punitorios incompleto).</summary>
        public decimal? Capital { get; set; }

        /// <summary>Punitorio aplicado pendiente a financiar; null si no se pudo determinar.</summary>
        public decimal? Punitorio { get; set; }

        /// <summary>Punitorio calculado pero NO aplicado: informativo, no entra al acuerdo ni se aplica solo.</summary>
        public decimal PunitorioCalculadoSinAplicar { get; set; }

        public decimal? Total => Capital.HasValue && Punitorio.HasValue ? Capital + Punitorio : null;

        /// <summary>Sin capital en mora: la deuda es solo punitorio aplicado.</summary>
        public bool SoloPunitorio => Capital.HasValue && Capital.Value <= 0m;
    }

    public class AcuerdoPagoResumenViewModel
    {
        public int AcuerdoId { get; set; }
        public string NumeroAcuerdo { get; set; } = string.Empty;
        public DateTime FechaCreacion { get; set; }
        public EstadoAcuerdo Estado { get; set; }
        public decimal MontoTotal { get; set; }
        public decimal MontoPagado { get; set; }
        public decimal MontoCondonado { get; set; }
        public int TotalCuotas { get; set; }
        public int CuotasPagadas { get; set; }
        public DateTime? ProximaFechaVencimiento { get; set; }

        /// <summary>Días corridos de gracia con los que se activó el acuerdo antes de marcarlo incumplido.</summary>
        public int DiasGraciaIncumplimiento { get; set; }

        /// <summary>Por qué quedó Incumplido (automático o manual); null si no lo está.</summary>
        public string? MotivoIncumplimiento { get; set; }

        /// <summary>Solo en borrador: punitorio calculado y no aplicado al día de hoy; no está incluido en el total del acuerdo.</summary>
        public decimal? PunitorioCalculadoSinAplicar { get; set; }

        /// <summary>Próximo pago a registrar ("Entrega inicial", "Cuota 2 del acuerdo") y lo que falta de él; null si no hay.</summary>
        public string? ProximoPagoConcepto { get; set; }
        public decimal ProximoPagoPendiente { get; set; }

        /// <summary>Cantidad de pagos del acuerdo ya completos (entrega inicial + cuotas): ata el formulario de pago al avance del acuerdo.</summary>
        public int ProximoPagoPaso { get; set; }
        
        public string EstadoNombre => Estado switch
        {
            EstadoAcuerdo.Borrador => "Borrador",
            EstadoAcuerdo.Activo => "Activo",
            EstadoAcuerdo.Cumplido => "Cumplido",
            EstadoAcuerdo.Incumplido => "Incumplido",
            EstadoAcuerdo.Cancelado => "Cancelado",
            _ => "Desconocido"
        };
        
        public string EstadoColor => Estado switch
        {
            EstadoAcuerdo.Activo => "primary",
            EstadoAcuerdo.Cumplido => "success",
            EstadoAcuerdo.Incumplido => "danger",
            EstadoAcuerdo.Cancelado => "secondary",
            _ => "warning"
        };
    }
}
