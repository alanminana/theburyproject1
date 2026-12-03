using TheBuryProject.Models.Base;

namespace TheBuryProject.Models.Entities
{
    public enum TipoComprobanteDiferenciaCambio
    {
        NotaDebito = 1,
        NotaCredito = 2,
        Otro = 3
    }

    /// <summary>
    /// Fase 4.7 (C-13 B): comprobante emitido FUERA del ERP (o a mano) que alguien vincula con la diferencia de cambio de un cobro en dólares.
    /// El ERP no emite notas fiscales ni decide su IVA: solo registra la vinculación para la trazabilidad.
    /// </summary>
    public class ComprobanteDiferenciaCambio : AuditableEntity
    {
        public int PagoCuotaId { get; set; }
        public TipoComprobanteDiferenciaCambio Tipo { get; set; }
        public string Numero { get; set; } = string.Empty;
        public DateOnly Fecha { get; set; }
        public decimal? Importe { get; set; }
        public string? Observaciones { get; set; }

        public virtual PagoCuota PagoCuota { get; set; } = null!;
    }
}
