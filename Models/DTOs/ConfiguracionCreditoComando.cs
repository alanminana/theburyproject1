using TheBuryProject.Models.Enums;

namespace TheBuryProject.Models.DTOs
{
    /// <summary>
    /// Parámetros ya resueltos para configurar un crédito.
    /// El servicio de configuración valida y resuelve la fuente (Manual/PorCliente/Global/Perfil);
    /// este comando contiene los valores finales a persistir.
    /// </summary>
    public class ConfiguracionCreditoComando
    {
        public int CreditoId { get; init; }
        public int? VentaId { get; init; }
        public decimal Monto { get; init; }
        public decimal Anticipo { get; init; }
        public int CantidadCuotas { get; init; }
        public decimal TasaMensual { get; init; }
        public decimal GastosAdministrativos { get; init; }
        public DateTime? FechaPrimeraCuota { get; init; }
        public MetodoCalculoCredito MetodoCalculo { get; init; }
        public FuenteConfiguracionCredito FuenteConfiguracion { get; init; }
        public int? PerfilCreditoAplicadoId { get; init; }
        public string? PerfilCreditoAplicadoNombre { get; init; }
        public int CuotasMinPermitidas { get; init; }
        public int CuotasMaxPermitidas { get; init; }

        /// <summary>Fuente que originó la restricción efectiva: "Producto" o "Global".</summary>
        public string? FuenteRestriccionCuotasSnap { get; init; }

        /// <summary>ID del producto que impuso el límite más restrictivo (snapshot, sin FK).</summary>
        public int? ProductoIdRestrictivoSnap { get; init; }

        /// <summary>Máximo de cuotas global antes de aplicar restricción por producto.</summary>
        public int? MaxCuotasBaseSnap { get; init; }

        /// <summary>
        /// Micro-lote 6 (F2): el operador decidió cobrar la primera cuota al confirmar la venta.
        /// Ya validado por el servidor (solo puede ser true si la 1ª cuota vence hoy y el medio es válido).
        /// </summary>
        public bool CobrarPrimeraCuota { get; init; }

        /// <summary>Medio de pago del cobro inmediato de la primera cuota (null si no se cobra).</summary>
        public string? MedioPagoPrimeraCuota { get; init; }

        /// <summary>
        /// Fase 4: unidad de cuenta del crédito. Por defecto pesos fijos (comportamiento de siempre). En dólares el monto financiado se convierte una sola vez
        /// con la cotización vigente que el cliente aceptó (<see cref="TipoCambioAceptadoId"/>), sin gastos administrativos (pendientes del contador, C-02).
        /// </summary>
        public ModalidadCredito Modalidad { get; init; } = ModalidadCredito.PesosFijos;

        /// <summary>Aceptación expresa del cliente a deber dólares y pagar en pesos a la cotización del día de cobro (C-15). Sin ella no se otorga.</summary>
        public bool AceptaDolares { get; init; }

        /// <summary>Id de la cotización que se le mostró al cliente. El servidor la compara con la vigente: si cambió, pide una nueva aceptación.</summary>
        public int? TipoCambioAceptadoId { get; init; }

        /// <summary>Fase 4.9 (D49-P1): dólares billete del anticipo de una venta pactada en USD (null: anticipo en pesos).</summary>
        public decimal? AnticipoBilleteUsd { get; init; }

        /// <summary>
        /// Etapa 2 (decisión 4, pagos mixtos): el anticipo es <see cref="Anticipo"/> en pesos MÁS <see cref="AnticipoBilleteUsd"/> en billetes. Sin esto,
        /// con billetes, <see cref="Anticipo"/> es solo el equivalente mostrado y no cuenta.
        /// </summary>
        public bool AnticipoMixto { get; init; }

        /// <summary>Fase 4.9: cotización del pacto con la que se mostraron los importes de la financiación.</summary>
        public int? CotizacionPactoMostradaId { get; init; }
    }
}
