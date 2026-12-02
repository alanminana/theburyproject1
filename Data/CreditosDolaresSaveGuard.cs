using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Data
{
    /// <summary>Se intentó guardar algo de créditos en dólares sin que la compuerta lo haya habilitado.</summary>
    public sealed class CreditoDolarizadoNoHabilitadoException(string mensaje) : InvalidOperationException(mensaje);

    /// <summary>Se intentó guardar una mezcla de monedas (importes en dólares en un crédito en pesos o al revés) o cambiar la modalidad.</summary>
    public sealed class MezclaDeMonedasException(string mensaje) : InvalidOperationException(mensaje);

    /// <summary>
    /// Última barrera, en el punto único de guardado (<see cref="AppDbContext"/>): sin importar quién llame, no se puede guardar un
    /// crédito, cuota o cobro en dólares si el contexto no fue autorizado por <c>ICompuertaCreditosDolarizados</c>, y nunca se guarda una
    /// mezcla de monedas ni un cambio de modalidad. Los créditos en pesos no activan ninguna de las ramas (no tienen datos en dólares).
    /// </summary>
    public static class CreditosDolaresSaveGuard
    {
        private static readonly string[] PropiedadesUsdCredito =
        {
            nameof(Credito.MontoFinanciadoUsd), nameof(Credito.TipoCambioOrigen), nameof(Credito.TipoCambioOrigenId),
            nameof(Credito.FechaTipoCambioOrigenUtc), nameof(Credito.SaldoPendienteUsd),
            nameof(Credito.AceptacionDolaresPor), nameof(Credito.AceptacionDolaresUtc)
        };

        private static readonly string[] PropiedadesUsdCuota =
        {
            nameof(Cuota.MontoCapitalUsd), nameof(Cuota.MontoInteresUsd), nameof(Cuota.MontoTotalUsd),
            nameof(Cuota.MontoPagadoUsd), nameof(Cuota.MontoPunitorioUsd)
        };

        public static void Verificar(AppDbContext context)
        {
            if (!context.ChangeTracker.HasChanges())
                return;

            var autorizado = context.CreditosEnDolaresAutorizados;
            var modalidadPorCredito = new Dictionary<int, ModalidadCredito>();
            var modalidadPorCuota = new Dictionary<int, ModalidadCredito>();
            foreach (var e in context.ChangeTracker.Entries<Credito>().Where(e => e.State != EntityState.Detached && e.Entity.Id != 0))
                modalidadPorCredito[e.Entity.Id] = e.Entity.Modalidad;

            foreach (var entry in context.ChangeTracker.Entries().Where(e => e.State is EntityState.Added or EntityState.Modified).ToList())
            {
                switch (entry.Entity)
                {
                    case Credito credito:
                        VerificarCredito(entry, credito, autorizado);
                        break;
                    case Cuota cuota:
                        VerificarCuota(context, entry, cuota, autorizado, modalidadPorCredito);
                        break;
                    case PagoCuota pago:
                        VerificarPago(context, entry, pago, autorizado, modalidadPorCuota);
                        break;
                }
            }
        }

        private static void VerificarCredito(EntityEntry entry, Credito credito, bool autorizado)
        {
            if (entry.State == EntityState.Modified)
            {
                var modalidad = entry.Property(nameof(Credito.Modalidad));
                if (modalidad.IsModified && !Equals(modalidad.OriginalValue, modalidad.CurrentValue))
                    throw new MezclaDeMonedasException("La modalidad de un crédito no se puede cambiar una vez otorgado.");
            }

            var tocaDolares = credito.Modalidad == ModalidadCredito.Dolares
                || (entry.State == EntityState.Modified && PropiedadesUsdCredito.Any(p => entry.Property(p).IsModified));
            if (tocaDolares && !autorizado)
                throw NoHabilitado("otorgar o modificar un crédito en dólares");

            var tieneDatosUsd = credito.MontoFinanciadoUsd != null || credito.TipoCambioOrigen != null || credito.SaldoPendienteUsd != null;
            if (credito.Modalidad == ModalidadCredito.PesosFijos && tieneDatosUsd)
                throw new MezclaDeMonedasException("Un crédito en pesos fijos no puede tener importes ni cotización en dólares.");
            if (credito.Modalidad == ModalidadCredito.Dolares && (credito.MontoFinanciadoUsd is null || credito.TipoCambioOrigen is null))
                throw new MezclaDeMonedasException("Un crédito en dólares necesita el capital financiado en dólares y la cotización de origen.");
        }

        private static void VerificarCuota(
            AppDbContext context, EntityEntry entry, Cuota cuota, bool autorizado, Dictionary<int, ModalidadCredito> modalidadPorCredito)
        {
            var tieneUsd = cuota.MontoTotalUsd != null || cuota.MontoCapitalUsd != null || cuota.MontoInteresUsd != null
                           || cuota.MontoPagadoUsd != null || cuota.MontoPunitorioUsd != null;
            var toca = entry.State == EntityState.Added
                ? tieneUsd
                : PropiedadesUsdCuota.Any(p => entry.Property(p).IsModified);

            if (toca && !autorizado)
                throw NoHabilitado("registrar importes en dólares en una cuota");

            ModalidadCredito? modalidad = null;
            if (cuota.Credito != null)
                modalidad = cuota.Credito.Modalidad;
            else if (modalidadPorCredito.TryGetValue(cuota.CreditoId, out var m))
                modalidad = m;
            else if (cuota.CreditoId != 0)
            {
                // El crédito padre no está rastreado: se consulta (sin el filtro SoloPesosFijos). Es raro y se guarda por crédito.
                modalidad = context.Creditos.ConCreditosEnDolares().AsNoTracking()
                    .Where(c => c.Id == cuota.CreditoId).Select(c => (ModalidadCredito?)c.Modalidad).FirstOrDefault();
                if (modalidad != null) modalidadPorCredito[cuota.CreditoId] = modalidad.Value;
            }

            if (modalidad == ModalidadCredito.PesosFijos && tieneUsd)
                throw new MezclaDeMonedasException($"La cuota {cuota.NumeroCuota} tiene importes en dólares pero su crédito es en pesos fijos.");
            if (modalidad == ModalidadCredito.Dolares && entry.State == EntityState.Added && !autorizado)
                throw NoHabilitado("agregar una cuota a un crédito en dólares");
            if (modalidad == ModalidadCredito.Dolares && entry.State == EntityState.Added
                && (cuota.MontoCapitalUsd is null || cuota.MontoInteresUsd is null || cuota.MontoTotalUsd is null || cuota.MontoPagadoUsd is null))
                throw new MezclaDeMonedasException($"La cuota {cuota.NumeroCuota} de un crédito en dólares debe tener todos sus importes en dólares.");
        }

        private static readonly string[] PropiedadesUsdPago =
        {
            nameof(PagoCuota.TipoCambioCobro), nameof(PagoCuota.TipoCambioCobroId), nameof(PagoCuota.ImporteUsdAcreditado),
            nameof(PagoCuota.ImporteAplicadoCuotaUsd), nameof(PagoCuota.ImporteAplicadoPunitorioUsd),
            nameof(PagoCuota.TipoCambioVencidoAutorizadoPor), nameof(PagoCuota.TipoCambioVencidoMotivo), nameof(PagoCuota.TipoCambioVencidoAutorizadoUtc)
        };

        private static void VerificarPago(
            AppDbContext context, EntityEntry entry, PagoCuota pago, bool autorizado, Dictionary<int, ModalidadCredito> modalidadPorCuota)
        {
            var tieneUsd = pago.TipoCambioCobro != null || pago.ImporteUsdAcreditado != null
                           || pago.ImporteAplicadoCuotaUsd != null || pago.ImporteAplicadoPunitorioUsd != null;
            var toca = entry.State == EntityState.Added
                ? tieneUsd
                : PropiedadesUsdPago.Any(p => entry.Property(p).IsModified);
            if (!tieneUsd && !toca)
                return;

            if (toca && !autorizado)
                throw NoHabilitado("cobrar una cuota de un crédito en dólares");
            if (tieneUsd && (pago.TipoCambioCobro is null || pago.ImporteUsdAcreditado is null))
                throw new MezclaDeMonedasException("Un cobro en dólares necesita la cotización del cobro y los dólares acreditados.");

            // El cobro en dólares solo puede ser de una cuota de un crédito en dólares.
            ModalidadCredito? modalidad = pago.Cuota?.Credito?.Modalidad;
            if (modalidad is null && modalidadPorCuota.TryGetValue(pago.CuotaId, out var conocida))
                modalidad = conocida;
            if (modalidad is null && pago.CuotaId != 0)
            {
                modalidad = context.Cuotas.ConCreditosEnDolares().AsNoTracking()
                    .Where(c => c.Id == pago.CuotaId).Select(c => (ModalidadCredito?)c.Credito.Modalidad).FirstOrDefault();
                if (modalidad != null) modalidadPorCuota[pago.CuotaId] = modalidad.Value;
            }

            if (tieneUsd && modalidad == ModalidadCredito.PesosFijos)
                throw new MezclaDeMonedasException("Un cobro con importes en dólares no puede aplicarse a una cuota de un crédito en pesos fijos.");
        }

        private static CreditoDolarizadoNoHabilitadoException NoHabilitado(string accion) =>
            new($"No se puede {accion}: los créditos en dólares no están habilitados en esta instalación " +
                "(solo el laboratorio de la fase 4, con la compuerta abierta).");
    }
}
