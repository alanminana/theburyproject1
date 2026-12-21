using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;

namespace TheBuryProject.Services.Moneda
{
    /// <summary>Decisiones fiscales, contables o legales que NO tomó nadie todavía. Mientras estén pendientes su superficie sigue cerrada fuera del laboratorio.</summary>
    public enum CriterioPendienteDolares
    {
        /// <summary>C-12 (asesor legal): cláusulas del contrato y del pagaré de un crédito en dólares. Cierra otorgar créditos en dólares.</summary>
        ContratosYPagares,

        /// <summary>C-13 / VP-05 (contador): cotización y mención fiscal de la factura de una venta pactada en dólares. Cierra las ventas en dólares.</summary>
        FacturacionDeVentasEnDolares,

        /// <summary>C-13 / VP-06 (contador): tratamiento contable y fiscal de la diferencia de cambio. Cierra sus pantallas y reportes.</summary>
        DiferenciaDeCambio
    }

    public sealed record CriterioDolaresInfo(string Codigo, string Descripcion, string Decide, bool Resuelto);

    /// <summary>
    /// A10 (T7): registro único, en código, de los criterios fiscales, contables y legales pendientes. Todos nacen sin resolver. Cuando el propietario, el
    /// contador o el asesor legal decidan, una PR pone <c>Resuelto = true</c> citando la decisión: ninguna configuración ni permiso de usuario lo hace.
    /// Hasta entonces la superficie queda abierta solo en el laboratorio. Ya bloqueadas por código aparte, sin depender de este registro:
    /// cuenta corriente, cheques y notas de crédito como medio de pago de una venta en dólares, cancelación anticipada (C-06), acuerdos de pago y
    /// refinanciaciones (C-09). Etapa 2: los pagos mixtos y las devoluciones de ventas en dólares (VP-07) ya no están bloqueados (decisiones 4 y 5).
    /// </summary>
    public static class CriteriosPendientesDolares
    {
        public static readonly IReadOnlyDictionary<CriterioPendienteDolares, CriterioDolaresInfo> Registro =
            new Dictionary<CriterioPendienteDolares, CriterioDolaresInfo>
            {
                [CriterioPendienteDolares.ContratosYPagares] = new("C-12", "contratos y pagarés de créditos en dólares", "asesor legal", false),
                [CriterioPendienteDolares.FacturacionDeVentasEnDolares] = new("C-13/VP-05", "factura y mención fiscal de ventas en dólares", "contador", false),
                [CriterioPendienteDolares.DiferenciaDeCambio] = new("C-13/VP-06", "diferencia de cambio", "contador", false)
            };

        /// <summary>Lo que ve quien vende cuando el criterio VP-05 sigue pendiente: qué puede hacer y por qué, sin códigos internos.</summary>
        public const string VentaEnDolaresPendiente =
            "Por ahora se vende en pesos: falta que el contador defina cómo se factura una venta en dólares.";

        /// <summary>Lo que ve quien vende cuando no hay una cotización vigente para pactar.</summary>
        public const string SinCotizacionAlDia = "Falta una cotización del dólar al día. Actualizala para vender en dólares.";

        /// <summary>Null si la superficie puede abrirse (laboratorio o criterio resuelto); si no, el motivo para mostrar.</summary>
        public static string? Motivo(CriterioPendienteDolares criterio, bool laboratorio)
        {
            if (laboratorio)
                return null;
            var info = Registro[criterio];
            return info.Resuelto
                ? null
                : $"Bloqueado hasta que el {info.Decide} defina el criterio de {info.Descripcion} ({info.Codigo}). Ningún permiso de usuario lo habilita.";
        }

        /// <summary>Null si se puede vender en dólares en esta instalación; si no, el motivo en palabras de quien vende.</summary>
        public static string? MotivoVentaEnDolares(this ICriteriosDolares criterios) =>
            criterios.MotivoCriterioPendiente(CriterioPendienteDolares.FacturacionDeVentasEnDolares) is null ? null : VentaEnDolaresPendiente;
    }

    /// <summary>
    /// Criterios fiscales, contables y legales pendientes de las operaciones en dólares, evaluados en esta instalación. Desde la integración con
    /// los permisos (2026-12) ya no existe una autorización general de la instalación: cada operación exige el permiso de su módulo
    /// (<see cref="PermisosDolares"/>) y, además, que su criterio esté resuelto o que se trate del laboratorio.
    /// </summary>
    public interface ICriteriosDolares
    {
        /// <summary>¿Es el laboratorio de dolarización (Development + base exclusiva de LocalDB)? No consulta la base.</summary>
        bool EsLaboratorio();

        /// <summary>Null si la superficie del <paramref name="criterio"/> puede abrirse; si no, el motivo.</summary>
        string? MotivoCriterioPendiente(CriterioPendienteDolares criterio);
    }

    public sealed class CriteriosDolares(IHostEnvironment entorno, AppDbContext context) : ICriteriosDolares
    {
        public bool EsLaboratorio() => CompuertaCreditosDolarizados.EsLaboratorioFase4(
            entorno.EnvironmentName, context.Database.IsSqlServer(), context.Database.GetConnectionString());

        public string? MotivoCriterioPendiente(CriterioPendienteDolares criterio) => CriteriosPendientesDolares.Motivo(criterio, EsLaboratorio());
    }
}
