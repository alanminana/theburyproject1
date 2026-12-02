using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Services;

public class CreditoUiQueryService : ICreditoUiQueryService
{
    public virtual List<CreditoClienteIndexViewModel> AgruparCreditosPorCliente(IEnumerable<CreditoViewModel> creditos)
    {
        return creditos
            .Where(c => c.ClienteId > 0)
            .GroupBy(c => c.ClienteId)
            .Select(grupo =>
            {
                var creditosCliente = grupo
                    .OrderByDescending(c => c.FechaSolicitud)
                    .ThenByDescending(c => c.Id)
                    .ToList();

                var cliente = creditosCliente.First().Cliente;
                var cuotas = creditosCliente
                    .SelectMany(c => c.Cuotas ?? Enumerable.Empty<CuotaViewModel>())
                    .ToList();

                var cuotasVencidas = cuotas.Count(c => c.EstaVencida);

                // PUN-ML10-G: mora de CAPITAL únicamente — predicado canónico único (EstadoCuotaResolver,
                // PUN-ML7), nunca Cuota.MontoPunitorio ni CuotaViewModel.SaldoPendiente (que lo mezcla).
                // Reutiliza los datos ya cargados en memoria, sin consulta adicional.
                var hoyComercial = RelojComercial.Sistema.HoyComercial;
                // Fase 4.3: las cuotas en dólares no suman a los pesos: su saldo y su mora se informan aparte, en dólares (C-14). Para las de pesos, igual que siempre.
                var cuotasPesos = cuotas.Where(c => c.Modalidad == ModalidadCredito.PesosFijos).ToList();
                var cuotasDolares = cuotas.Where(c => c.Modalidad == ModalidadCredito.Dolares).ToList();
                var montoMoraCapital = cuotasPesos
                    .Where(c => EstadoCuotaResolver.EstaEnMoraCapitalDerivado(
                        c.Estado, c.MontoPagado, c.MontoTotal, c.FechaVencimiento, hoyComercial))
                    .Sum(c => Math.Max(0m, c.MontoTotal - c.MontoPagado));
                var montoMoraCapitalUsd = cuotasDolares
                    .Where(c => EstadoCuotaResolver.EstaEnMoraCapitalDerivado(
                        c.Estado, c.MontoPagadoUsd ?? 0m, c.MontoTotalUsd ?? 0m, c.FechaVencimiento, hoyComercial))
                    .Sum(c => Math.Max(0m, (c.MontoTotalUsd ?? 0m) - (c.MontoPagadoUsd ?? 0m)));

                return new CreditoClienteIndexViewModel
                {
                    Cliente = cliente,
                    Documento = !string.IsNullOrWhiteSpace(cliente.NumeroDocumento)
                        ? cliente.NumeroDocumento
                        : $"Cliente #{cliente.Id}",
                    CantidadCreditos = creditosCliente.Count,
                    SaldoPendienteTotal = creditosCliente.Where(c => c.Modalidad == ModalidadCredito.PesosFijos).Sum(c => c.SaldoPendiente),
                    SaldoPendienteUsdTotal = creditosCliente.Where(c => c.Modalidad == ModalidadCredito.Dolares).Sum(c => c.SaldoPendienteUsd ?? 0m),
                    MontoMoraCapitalUsd = montoMoraCapitalUsd,
                    CuotasVencidas = cuotasVencidas,
                    MontoMoraCapital = montoMoraCapital,
                    ProximoVencimiento = ObtenerProximoVencimiento(cuotas),
                    EstadoConsolidado = ResolverEstadoConsolidado(creditosCliente, cuotasVencidas),
                    Creditos = creditosCliente
                };
            })
            .OrderByDescending(c => c.CuotasVencidas > 0)
            .ThenBy(c => c.ProximoVencimiento ?? DateTime.MaxValue)
            .ThenBy(c => c.Cliente.NombreCompleto)
            .ToList();
    }

    public virtual string ResolverEstadoConsolidado(IReadOnlyCollection<CreditoViewModel> creditos, int cuotasVencidas)
    {
        if (cuotasVencidas > 0)
            return "En mora";

        if (creditos.Any(c => c.Estado == EstadoCredito.Activo || c.Estado == EstadoCredito.Generado))
            return "Activo";

        if (creditos.Any(c => c.Estado == EstadoCredito.Solicitado || c.Estado == EstadoCredito.PendienteConfiguracion))
            return "Pendiente";

        if (creditos.Any(c => c.Estado == EstadoCredito.Aprobado || c.Estado == EstadoCredito.Configurado))
            return "Aprobado";

        if (creditos.All(c => c.Estado == EstadoCredito.Finalizado))
            return "Finalizado";

        if (creditos.All(c => c.Estado == EstadoCredito.Rechazado))
            return "Rechazado";

        if (creditos.All(c => c.Estado == EstadoCredito.Cancelado))
            return "Cancelado";

        return "Mixto";
    }

    private static DateTime? ObtenerProximoVencimiento(IEnumerable<CuotaViewModel> cuotas) =>
        cuotas
            .Where(c => c.Estado == EstadoCuota.Pendiente || c.Estado == EstadoCuota.Vencida || c.Estado == EstadoCuota.Parcial)
            .OrderBy(c => c.FechaVencimiento)
            .Select(c => (DateTime?)c.FechaVencimiento)
            .FirstOrDefault();
}
