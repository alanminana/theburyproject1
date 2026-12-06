using System.ComponentModel.DataAnnotations;

namespace TheBuryProject.Models.Enums
{
    /// <summary>
    /// Fase 4.8: moneda de un importe. Se usa para tres cosas distintas que NO se mezclan:
    /// la moneda de visualización (preferencia de cada usuario, solo cambia cómo se muestra),
    /// la moneda comercial de una operación (en qué moneda se pactó) y la moneda efectivamente cobrada o pagada
    /// (qué entró o salió de la caja). Los valores se guardan en la base: no renumerar.
    /// </summary>
    public enum CodigoMoneda
    {
        [Display(Name = "Pesos (ARS)")]
        ARS = 0,

        [Display(Name = "Dólares (USD)")]
        USD = 1
    }
}
