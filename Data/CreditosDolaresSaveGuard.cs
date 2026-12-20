using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Moneda;

namespace TheBuryProject.Data
{
    /// <summary>Se intentó guardar algo de créditos en dólares sin que la compuerta lo haya habilitado.</summary>
    public sealed class CreditoDolarizadoNoHabilitadoException(string mensaje) : InvalidOperationException(mensaje);

    /// <summary>Se intentó guardar una mezcla de monedas (importes en dólares en un crédito en pesos o al revés) o cambiar la modalidad.</summary>
    public sealed class MezclaDeMonedasException(string mensaje) : InvalidOperationException(mensaje);

    /// <summary>
    /// Última barrera, en el punto único de guardado (<see cref="AppDbContext"/>): sin importar quién llame, nada que pertenezca a un crédito
    /// en dólares (el crédito, sus cuotas o sus cobros) se agrega ni se modifica —ni siquiera un estado o un campo en pesos— si el contexto no fue
    /// autorizado por <c>ICompuertaCreditosDolarizados</c>; nunca se guarda una mezcla de monedas ni un cambio de modalidad. La moneda de cada
    /// cuota y de cada cobro se resuelve SIEMPRE a partir de su crédito (rastreado o, si no, con una consulta en lote), de modo que un cobro sin
    /// ningún campo en dólares sobre una cuota en dólares tampoco pasa. Los créditos en pesos solo pagan esa consulta cuando tocan cuotas o cobros.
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

        private static readonly string[] PropiedadesUsdPago =
        {
            nameof(PagoCuota.TipoCambioCobro), nameof(PagoCuota.TipoCambioCobroId), nameof(PagoCuota.ImporteUsdAcreditado),
            nameof(PagoCuota.ImporteAplicadoCuotaUsd), nameof(PagoCuota.ImporteAplicadoPunitorioUsd),
            nameof(PagoCuota.TipoCambioVencidoAutorizadoPor), nameof(PagoCuota.TipoCambioVencidoMotivo), nameof(PagoCuota.TipoCambioVencidoAutorizadoUtc)
        };

        // «Anular» (cancelar un crédito ya existente) solo autoriza la transición de cancelación: estas propiedades y nada más (V-2, Codex #5).
        private static readonly HashSet<string> PropiedadesCancelacionCredito = new(StringComparer.Ordinal)
        {
            nameof(Credito.Estado), nameof(Credito.FechaFinalizacion), nameof(Credito.Observaciones),
            nameof(Credito.SaldoPendiente), nameof(Credito.SaldoPendienteUsd),
            nameof(Credito.UpdatedAt), nameof(Credito.UpdatedBy)
        };

        private static readonly HashSet<string> PropiedadesCancelacionCuota = new(StringComparer.Ordinal)
        {
            nameof(Cuota.Estado), nameof(Cuota.UpdatedAt), nameof(Cuota.UpdatedBy)
        };

        public static void Verificar(AppDbContext context)
        {
            if (!context.ChangeTracker.HasChanges())
                return;

            var autorizado = context.OperacionAutorizada;
            var entradas = context.ChangeTracker.Entries().Where(e => e.State is EntityState.Added or EntityState.Modified).ToList();

            var modalidades = ResolverModalidades(context, entradas);

            foreach (var entry in entradas)
            {
                switch (entry.Entity)
                {
                    case Credito credito:
                        VerificarCredito(entry, credito, autorizado);
                        break;
                    case Cuota cuota:
                        VerificarCuota(entry, cuota, autorizado, modalidades.DeCuota(cuota));
                        break;
                    case PagoCuota pago:
                        VerificarPago(entry, pago, autorizado, modalidades.DePago(pago));
                        break;
                }
            }
        }

        private sealed class Modalidades(
            Dictionary<int, ModalidadCredito> porCredito, Dictionary<int, ModalidadCredito> porCuota)
        {
            public ModalidadCredito? DeCuota(Cuota cuota)
            {
                if (cuota.Credito != null) return cuota.Credito.Modalidad;
                return porCredito.TryGetValue(cuota.CreditoId, out var m) ? m : null;
            }

            public ModalidadCredito? DePago(PagoCuota pago)
            {
                if (pago.Cuota?.Credito != null) return pago.Cuota.Credito.Modalidad;
                return porCuota.TryGetValue(pago.CuotaId, out var m) ? m : null;
            }
        }

        /// <summary>Resuelve la moneda de los créditos y cuotas implicados: primero lo rastreado, el resto en una consulta por tipo.</summary>
        private static Modalidades ResolverModalidades(AppDbContext context, List<EntityEntry> entradas)
        {
            var porCredito = new Dictionary<int, ModalidadCredito>();
            var porCuota = new Dictionary<int, ModalidadCredito>();

            foreach (var e in context.ChangeTracker.Entries<Credito>().Where(e => e.State != EntityState.Detached && e.Entity.Id != 0))
                porCredito[e.Entity.Id] = e.Entity.Modalidad;
            foreach (var e in context.ChangeTracker.Entries<Cuota>().Where(e => e.State != EntityState.Detached && e.Entity.Id != 0))
            {
                if (e.Entity.Credito != null) porCuota[e.Entity.Id] = e.Entity.Credito.Modalidad;
                else if (porCredito.TryGetValue(e.Entity.CreditoId, out var m)) porCuota[e.Entity.Id] = m;
            }

            var creditosFaltan = entradas.Select(e => e.Entity).OfType<Cuota>()
                .Where(c => c.Credito == null && c.CreditoId != 0 && !porCredito.ContainsKey(c.CreditoId))
                .Select(c => c.CreditoId).Distinct().ToList();
            if (creditosFaltan.Count > 0)
            {
                foreach (var c in context.Creditos.ConCreditosEnDolares().AsNoTracking()
                             .Where(c => creditosFaltan.Contains(c.Id)).Select(c => new { c.Id, c.Modalidad }).ToList())
                    porCredito[c.Id] = c.Modalidad;
            }

            var cuotasFaltan = entradas.Select(e => e.Entity).OfType<PagoCuota>()
                .Where(p => p.Cuota?.Credito == null && p.CuotaId != 0 && !porCuota.ContainsKey(p.CuotaId))
                .Select(p => p.CuotaId).Distinct().ToList();
            if (cuotasFaltan.Count > 0)
            {
                foreach (var c in context.Cuotas.ConCreditosEnDolares().AsNoTracking()
                             .Where(c => cuotasFaltan.Contains(c.Id)).Select(c => new { c.Id, c.Credito.Modalidad }).ToList())
                    porCuota[c.Id] = c.Modalidad;
            }

            return new Modalidades(porCredito, porCuota);
        }

        private static void VerificarCredito(EntityEntry entry, Credito credito, OperacionCreditoDolares autorizado)
        {
            if (entry.State == EntityState.Modified)
            {
                var modalidad = entry.Property(nameof(Credito.Modalidad));
                if (modalidad.IsModified && !Equals(modalidad.OriginalValue, modalidad.CurrentValue))
                {
                    // La modalidad se fija UNA vez, al configurar el crédito que todavía no tiene plan (pesos -> dólares); después es inmutable.
                    var estadoOriginal = entry.Property(nameof(Credito.Estado)).OriginalValue as EstadoCredito?;
                    var nuncaConfigurado = entry.Property(nameof(Credito.MetodoCalculoAplicado)).OriginalValue is null;
                    var primeraConfiguracion = Equals(modalidad.OriginalValue, ModalidadCredito.PesosFijos)
                        && Equals(modalidad.CurrentValue, ModalidadCredito.Dolares)
                        && nuncaConfigurado
                        && estadoOriginal is EstadoCredito.PendienteConfiguracion or EstadoCredito.Solicitado;
                    if (!primeraConfiguracion)
                        throw new MezclaDeMonedasException("La modalidad de un crédito no se puede cambiar una vez otorgado.");
                }
            }

            // Todo cambio de un crédito en dólares (también un estado) pasa por la compuerta.
            var tocaDolares = credito.Modalidad == ModalidadCredito.Dolares
                || (entry.State == EntityState.Modified && TocaUsd(entry, PropiedadesUsdCredito));
            // Un crédito nuevo solo lo da de alta la operación «otorgar»; cambiarlo (saldo, estado) también lo hace un cobro o una cancelación.
            var necesaria = entry.State == EntityState.Added
                ? OperacionCreditoDolares.Otorgar
                : OperacionCreditoDolares.Otorgar | OperacionCreditoDolares.Cobrar | OperacionCreditoDolares.Anular;
            if (tocaDolares && (autorizado & necesaria) == 0)
                throw NoHabilitado(entry.State == EntityState.Added ? "otorgar un crédito en dólares" : "modificar un crédito en dólares");
            if (tocaDolares && entry.State == EntityState.Modified && SoloAnular(autorizado)
                && !EsCancelacion(entry, EstadoCredito.Cancelado, PropiedadesCancelacionCredito))
                throw NoHabilitado("modificar un crédito en dólares fuera de su cancelación");

            var tieneDatosUsd = credito.MontoFinanciadoUsd != null || credito.TipoCambioOrigen != null || credito.SaldoPendienteUsd != null;
            if (credito.Modalidad == ModalidadCredito.PesosFijos && tieneDatosUsd)
                throw new MezclaDeMonedasException("Un crédito en pesos fijos no puede tener importes ni cotización en dólares.");
            if (credito.Modalidad == ModalidadCredito.Dolares && (credito.MontoFinanciadoUsd is null || credito.TipoCambioOrigen is null))
                throw new MezclaDeMonedasException("Un crédito en dólares necesita el capital financiado en dólares y la cotización de origen.");
        }

        private static void VerificarCuota(EntityEntry entry, Cuota cuota, OperacionCreditoDolares autorizado, ModalidadCredito? modalidad)
        {
            var tieneUsd = cuota.MontoTotalUsd != null || cuota.MontoCapitalUsd != null || cuota.MontoInteresUsd != null
                           || cuota.MontoPagadoUsd != null || cuota.MontoPunitorioUsd != null;
            var tocaUsd = entry.State == EntityState.Added
                ? tieneUsd
                : TocaUsd(entry, PropiedadesUsdCuota);

            // Cualquier alta o modificación de una cuota de un crédito en dólares —estado, campos en pesos o en dólares— necesita autorización:
            // las cuotas nuevas las crea «otorgar»; modificarlas (cobros, estado) puede ser «otorgar», «cobrar» o «anular» (cancelación).
            var necesaria = entry.State == EntityState.Added
                ? OperacionCreditoDolares.Otorgar
                : OperacionCreditoDolares.Otorgar | OperacionCreditoDolares.Cobrar | OperacionCreditoDolares.Anular;
            if ((tocaUsd || modalidad == ModalidadCredito.Dolares) && (autorizado & necesaria) == 0)
                throw NoHabilitado(modalidad == ModalidadCredito.Dolares && !tocaUsd
                    ? "modificar una cuota de un crédito en dólares"
                    : "registrar importes en dólares en una cuota");
            if ((tocaUsd || modalidad == ModalidadCredito.Dolares) && entry.State == EntityState.Modified && SoloAnular(autorizado)
                && !EsCancelacion(entry, EstadoCuota.Cancelada, PropiedadesCancelacionCuota))
                throw NoHabilitado("modificar una cuota de un crédito en dólares fuera de su cancelación");

            if (modalidad == ModalidadCredito.PesosFijos && tieneUsd)
                throw new MezclaDeMonedasException($"La cuota {cuota.NumeroCuota} tiene importes en dólares pero su crédito es en pesos fijos.");
            if (modalidad == ModalidadCredito.Dolares
                && (cuota.MontoCapitalUsd is null || cuota.MontoInteresUsd is null || cuota.MontoTotalUsd is null || cuota.MontoPagadoUsd is null))
                throw new MezclaDeMonedasException($"La cuota {cuota.NumeroCuota} de un crédito en dólares debe tener todos sus importes en dólares.");
        }

        private static void VerificarPago(EntityEntry entry, PagoCuota pago, OperacionCreditoDolares autorizado, ModalidadCredito? modalidad)
        {
            var tieneUsd = pago.TipoCambioCobro != null || pago.ImporteUsdAcreditado != null
                           || pago.ImporteAplicadoCuotaUsd != null || pago.ImporteAplicadoPunitorioUsd != null;
            var tocaUsd = entry.State == EntityState.Added
                ? tieneUsd
                : TocaUsd(entry, PropiedadesUsdPago);

            // Un cobro de una cuota en dólares —sea cual sea el campo que cambie— necesita la operación «cobrar» y datos en dólares completos.
            if ((tocaUsd || modalidad == ModalidadCredito.Dolares) && (autorizado & OperacionCreditoDolares.Cobrar) == 0)
                throw NoHabilitado("cobrar o modificar el cobro de una cuota de un crédito en dólares");

            if (modalidad == ModalidadCredito.PesosFijos && tieneUsd)
                throw new MezclaDeMonedasException("Un cobro con importes en dólares no puede aplicarse a una cuota de un crédito en pesos fijos.");
            if ((modalidad == ModalidadCredito.Dolares || tieneUsd) && (pago.TipoCambioCobro is null || pago.ImporteUsdAcreditado is null))
                throw new MezclaDeMonedasException(modalidad == ModalidadCredito.Dolares
                    ? "Un cobro de una cuota en dólares necesita la cotización del cobro y los dólares acreditados."
                    : "Un cobro en dólares necesita la cotización del cobro y los dólares acreditados.");
        }

        /// <summary>La única operación autorizada es «anular» (sin otorgar ni cobrar en la misma unidad de trabajo).</summary>
        private static bool SoloAnular(OperacionCreditoDolares autorizado) =>
            (autorizado & OperacionCreditoDolares.Anular) != 0
            && (autorizado & (OperacionCreditoDolares.Otorgar | OperacionCreditoDolares.Cobrar)) == 0;

        /// <summary>
        /// La fila PASA al estado cancelado (no lo estaba: «anular» no reescribe una fila ya cancelada) y solo cambian las propiedades de la
        /// cancelación. Una propiedad marcada como modificada sin cambio real de valor (un <c>Update()</c> completo) no cuenta.
        /// </summary>
        private static bool EsCancelacion(EntityEntry entry, object estadoCancelado, HashSet<string> permitidas) =>
            Equals(entry.Property("Estado").CurrentValue, estadoCancelado)
            && !Equals(entry.Property("Estado").OriginalValue, estadoCancelado)
            && entry.Properties.Where(p => p.IsModified && !MismoValor(p.OriginalValue, p.CurrentValue))
                .All(p => permitidas.Contains(p.Metadata.Name));

        private static bool MismoValor(object? original, object? actual) =>
            original is byte[] a && actual is byte[] b ? a.AsSpan().SequenceEqual(b) : Equals(original, actual);

        /// <summary>
        /// ¿Se está escribiendo algún dato en dólares? Una propiedad marcada como modificada solo cuenta si tiene o tenía un valor: un <c>Update()</c>
        /// completo de una entidad en pesos marca todas las columnas pero las de dólares siguen en null y no es un cambio.
        /// </summary>
        private static bool TocaUsd(EntityEntry entry, string[] propiedades) =>
            propiedades.Any(p =>
            {
                var propiedad = entry.Property(p);
                return propiedad.IsModified && (propiedad.CurrentValue != null || propiedad.OriginalValue != null);
            });

        private static CreditoDolarizadoNoHabilitadoException NoHabilitado(string accion) =>
            new($"No se puede {accion}: la operación no pasó por la compuerta de créditos en dólares " +
                "(criterios pendientes, habilitación y cotización).");
    }
}
