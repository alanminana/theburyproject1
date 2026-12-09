using System.ComponentModel.DataAnnotations;

namespace TheBuryProject.Models.Entities
{
    /// <summary>
    /// Recargo TOTAL del plan (no tasa mensual ni compuesta) y disponibilidad de Crédito
    /// Personal por cantidad de cuotas. El nombre de la propiedad (<c>TasaMensual</c>) es
    /// legacy y se conserva por compatibilidad de columna/binding; el valor representa un
    /// porcentaje de recargo único aplicado una sola vez sobre el saldo financiado.
    /// Si no hay registros activos, Crédito Personal no ofrece cuotas (sin fallback a rango).
    /// </summary>
    public class ConfiguracionCreditoPersonalCuota
    {
        public int Id { get; set; }

        [Range(1, 120)]
        public int CantidadCuotas { get; set; }

        /// <summary>
        /// Porcentaje de recargo TOTAL propio de esta cantidad de cuotas (no mensual, no
        /// compuesto) — autoridad primaria del porcentaje financiero. null = sin porcentaje
        /// propio: al resolverse contra una venta hereda el recargo único global de
        /// <see cref="ConfiguracionPago.TasaInteresMensualCreditoPersonal"/> (fallback); solo si
        /// ese valor tampoco está configurado el plan queda sin porcentaje válido.
        /// 0 = sin recargo (0 % explícito, válido y distinto de "no configurado"); X = recargo.
        /// </summary>
        [Range(0, 100)]
        public decimal? TasaMensual { get; set; }

        public bool Activo { get; set; } = true;

        /// <summary>
        /// Fase 4.5 (C-15): este plan admite otorgar créditos referenciados en dólares. Desactivado por defecto; solo un SuperAdmin lo cambia (auditado).
        /// Desactivarlo no altera los créditos en dólares ya otorgados con este plan: se siguen cobrando.
        /// </summary>
        public bool PermiteDolares { get; set; }

        /// <summary>
        /// Fase 4.7: porcentaje de recargo total del plan para créditos en DÓLARES (misma fórmula que <see cref="TasaMensual"/>, sobre el capital en US$).
        /// Independiente de la tasa en pesos. <c>null</c> = no configurada: el plan no otorga en dólares (nunca se toma la de pesos ni un valor inventado).
        /// </summary>
        public decimal? TasaMensualUsd { get; set; }

        /// <summary>Fase 4.7: gastos administrativos en PESOS de los créditos en dólares de este plan. <c>null</c> = sin gastos.</summary>
        public decimal? GastosAdministrativosDolares { get; set; }

        /// <summary>
        /// Fase 4.7: si se financian, los gastos se convierten UNA vez a dólares con la cotización de origen y se distribuyen en las cuotas como un
        /// componente aparte (ni capital ni interés). Si no, quedan declarados como en los créditos en pesos.
        /// </summary>
        public bool FinanciarGastosDolares { get; set; }

        public int Orden { get; set; }

        public DateTime FechaActualizacion { get; set; } = DateTime.UtcNow;

        [StringLength(100)]
        public string? UsuarioActualizacion { get; set; }

        /// <summary>
        /// Números de cuota de este plan marcados como "sin recargo comercial" (CSR-ML2). Vacía
        /// por defecto — comportamiento actual preservado — hasta que se guarde una selección
        /// explícita vía <see cref="Services.ConfiguracionPagoService.GuardarCuotasSinRecargoCreditoPersonalAsync"/>.
        /// </summary>
        public virtual ICollection<ConfiguracionCreditoPersonalCuotaSinRecargo> CuotasSinRecargo { get; set; } =
            new List<ConfiguracionCreditoPersonalCuotaSinRecargo>();
    }
}
