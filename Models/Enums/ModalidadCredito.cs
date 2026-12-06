namespace TheBuryProject.Models.Enums
{
    /// <summary>
    /// Unidad de cuenta de un crédito. Se fija al otorgarlo y no cambia nunca (dolarización fase 4, C-15).
    /// Los cobros son SIEMPRE en pesos; en <see cref="Dolares"/> la deuda se expresa en USD y se cobra al dólar oficial
    /// comprador del momento del cobro.
    /// </summary>
    public enum ModalidadCredito
    {
        /// <summary>Cuotas fijas en pesos: el crédito de siempre. Valor por defecto.</summary>
        PesosFijos = 0,

        /// <summary>Deuda referenciada en dólares, cobrada en pesos. Deshabilitada fuera del laboratorio (C-00 y C-13 pendientes).</summary>
        Dolares = 1
    }
}
