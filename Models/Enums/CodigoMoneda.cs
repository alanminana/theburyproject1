using System.ComponentModel.DataAnnotations;

namespace TheBuryProject.Models.Enums
{
    /// <summary>
    /// Fase 4.8: moneda de un importe. Se usa para cosas distintas que NO se mezclan:
    /// la moneda comercial de una operación (en qué moneda se pactó) y la moneda efectivamente cobrada o pagada
    /// (qué entró o salió de la caja). La moneda de visualización por usuario se retiró el 2026-12-29 (su tabla queda sin uso).
    /// Los valores se guardan en la base: no renumerar.
    /// </summary>
    public enum CodigoMoneda
    {
        [Display(Name = "Pesos (ARS)")]
        ARS = 0,

        [Display(Name = "Dólares (USD)")]
        USD = 1
    }
}
