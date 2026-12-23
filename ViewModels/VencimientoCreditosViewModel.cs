using System.ComponentModel.DataAnnotations;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;

namespace TheBuryProject.ViewModels
{
    /// <summary>
    /// Configuración → Créditos y mora → «Ventas a crédito sin confirmar»: el plazo (lo único que se edita), el interruptor de la
    /// instalación (solo se muestra) y la simulación de solo lectura con la misma regla que la corrida diaria.
    /// </summary>
    public class VencimientoCreditosViewModel
    {
        public const int DiasMaximo = 90;

        /// <summary>Días sin movimiento; vacío o 0 = no vence ninguna.</summary>
        [Display(Name = "Días sin movimiento")]
        [Range(0, DiasMaximo, ErrorMessage = "Ingresá una cantidad de días entre 1 y {2}, o dejalo vacío para que no venza ninguna.")]
        public int? Dias { get; set; }

        /// <summary>Plazo guardado con el que se hizo la simulación (null = desactivado).</summary>
        public int? PlazoGuardado { get; set; }

        public bool VencimientoAutomaticoEncendido { get; set; }

        public DateTime RevisadoUtc { get; set; }

        public List<VencimientoCreditoFilaViewModel> Filas { get; set; } = [];

        public int Vencerian => Filas.Count(f => f.Resultado == ResultadoVencimientoCredito.Venceria);
        public int NoVencen => Filas.Count(f => f.Resultado == ResultadoVencimientoCredito.NoVence);
        public int ARevisar => Filas.Count(f => f.Resultado == ResultadoVencimientoCredito.RevisarAMano);

        /// <summary>Cupo que quedaría libre si vencieran hoy, por moneda.</summary>
        public decimal CupoPesosQueSeLibera => Filas.Where(f => f.Resultado == ResultadoVencimientoCredito.Venceria).Sum(f => f.CupoPesos);
        public decimal CupoDolaresQueSeLibera => Filas.Where(f => f.Resultado == ResultadoVencimientoCredito.Venceria).Sum(f => f.CupoDolares ?? 0m);
    }

    public class VencimientoCreditoFilaViewModel
    {
        public int CreditoId { get; set; }
        public string CreditoNumero { get; set; } = string.Empty;
        public int ClienteId { get; set; }
        public string ClienteNombre { get; set; } = string.Empty;
        public int? VentaId { get; set; }
        public string? VentaNumero { get; set; }
        public bool VentaEliminada { get; set; }
        public string EstadoVentaTexto { get; set; } = string.Empty;
        public string EstadoCreditoTexto { get; set; } = string.Empty;
        public bool EnDolares { get; set; }
        public decimal CupoPesos { get; set; }
        public decimal? CupoDolares { get; set; }
        public DateTime UltimaActividadUtc { get; set; }
        public int DiasSinActividad { get; set; }
        public bool CierraAutorizacion { get; set; }
        public DateTime? AutorizacionPedidaUtc { get; set; }
        public ResultadoVencimientoCredito Resultado { get; set; }
        public string Codigo { get; set; } = string.Empty;
        public string Motivo { get; set; } = string.Empty;

        /// <summary>«Vencería», «No vence» o «Revisar a mano».</summary>
        public string ResultadoTexto => Resultado switch
        {
            ResultadoVencimientoCredito.Venceria => "Vencería",
            ResultadoVencimientoCredito.NoVence => "No vence",
            _ => "Revisar a mano"
        };

        public string ResultadoClase => "badge-erp " + Resultado switch
        {
            ResultadoVencimientoCredito.Venceria => "badge-erp-warning",
            ResultadoVencimientoCredito.NoVence => "badge-erp-neutral",
            _ => "badge-erp-info"
        };

        public static string TextoEstadoCredito(EstadoCredito estado) => estado switch
        {
            EstadoCredito.Solicitado => "Solicitado",
            EstadoCredito.PendienteConfiguracion => "Falta el plan",
            EstadoCredito.Configurado => "Plan elegido",
            _ => estado.ToString()
        };
    }
}
