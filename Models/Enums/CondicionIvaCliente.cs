namespace TheBuryProject.Models.Enums
{
    /// <summary>
    /// Condición del cliente frente al IVA (DEC-12 del 2026-12-23). Se guarda como entero: no cambiar los valores.
    /// </summary>
    public enum CondicionIvaCliente
    {
        ConsumidorFinal = 1,
        ResponsableInscripto = 2,
        Monotributista = 3,
        Exento = 4,

        /// <summary>
        /// Condición desconocida (por ejemplo, un valor de origen que no se pudo traducir). Es un estado interno
        /// provisional: no se imprime como consumidor final y no permite emitir un comprobante fiscal hasta completarla.
        /// </summary>
        PendienteDeterminar = 9
    }
}
