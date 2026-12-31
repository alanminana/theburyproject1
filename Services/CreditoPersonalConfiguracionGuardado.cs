using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using TheBuryProject.Data;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Services
{
    /// <summary>
    /// Guardado de Configuración → Crédito personal (DF-4 y U-R13). Antes la página se guardaba en seis pasos sueltos: si uno se
    /// rechazaba, los anteriores ya habían quedado. Ahora corren en una transacción. Ningún paso abre la suya: todos guardan sobre
    /// el mismo contexto de la petición, así que la de acá los abarca a todos.
    /// Sin contexto (pruebas del controlador con dobles) no hay transacción ni control del medio eliminado: cada paso guarda solo.
    /// </summary>
    public sealed class CreditoPersonalConfiguracionGuardado : ICreditoPersonalConfiguracionGuardado
    {
        // Mismo texto que el rechazo de los valores generales (ConfiguracionPagoService.GuardarCreditoPersonalAsync, CFG-UX-01).
        internal const string MedioEliminado =
            "El medio de pago Crédito personal está eliminado. Volvé a cargarlo en Medios de pago y después guardá esta configuración.";

        private readonly AppDbContext? _context;
        private readonly IConfiguracionPagoService _pago;
        private readonly IClienteAptitudService _aptitud;
        private readonly ICreditoDisponibleService _creditoDisponible;

        public CreditoPersonalConfiguracionGuardado(
            AppDbContext? context,
            IConfiguracionPagoService pago,
            IClienteAptitudService aptitud,
            ICreditoDisponibleService creditoDisponible)
        {
            _context = context;
            _pago = pago;
            _aptitud = aptitud;
            _creditoDisponible = creditoDisponible;
        }

        public async Task<RechazoCreditoPersonal?> GuardarAsync(CreditoPersonalConfigViewModel config, string usuario)
        {
            await using var transaccion = await AbrirAsync();

            try
            {
                await _pago.GuardarCreditoPersonalAsync(config);
            }
            catch (InvalidOperationException ex)
            {
                return await RechazarAsync(transaccion, nameof(config.DefaultsGlobales), [ex.Message]);
            }

            if (config.ScoringThresholds != null)
                await _aptitud.UpdateScoringThresholdsAsync(config.ScoringThresholds);

            if (config.MontosPorPuntaje is { Count: > 0 })
            {
                var (ok, errores) = await _pago.GuardarMontosPorPuntajeAsync(config.MontosPorPuntaje, usuario);
                if (!ok)
                    return await RechazarAsync(transaccion, nameof(config.MontosPorPuntaje), errores);
            }

            var (okCuotas, erroresCuotas) = await _pago.GuardarCuotasCreditoPersonalAsync(config.CuotasCreditoPersonal, usuario);
            if (!okCuotas)
                return await RechazarAsync(transaccion, nameof(config.CuotasCreditoPersonal), erroresCuotas);

            // CSR-ML5: solo los planes ya guardados (Id > 0) tienen dónde guardar sus cuotas sin recargo; uno recién agregado las
            // elige en el próximo GET. El controlador ya validó la regla; el servicio la vuelve a validar contra lo guardado.
            foreach (var cuota in config.CuotasCreditoPersonal.Where(c => c.Id > 0))
            {
                var (ok, errores) = await _pago.GuardarCuotasSinRecargoCreditoPersonalAsync(cuota.Id, cuota.CuotasSinRecargo, usuario);
                if (!ok)
                    return await RechazarAsync(transaccion, nameof(config.CuotasCreditoPersonal),
                        errores.Select(e => $"Cuotas sin recargo del plan de {cuota.CantidadCuotas} cuotas: {e}").ToList());
            }

            if (config.LimitesPorPuntaje.Count > 0)
            {
                var items = config.LimitesPorPuntaje.Select(i => (i.Puntaje, i.LimiteMonto, i.Activo)).ToList().AsReadOnly();
                var (ok, errores) = await _creditoDisponible.GuardarLimitesPorPuntajeAsync(items, usuario);
                if (!ok)
                    return await RechazarAsync(transaccion, nameof(config.LimitesPorPuntaje), errores);
            }

            if (config.SemaforoFinanciero != null)
                await _aptitud.UpdateSemaforoFinancieroAsync(config.SemaforoFinanciero);

            if (config.ReferenciasCredito != null)
                await _aptitud.UpdateReferenciasCreditoAsync(config.ReferenciasCredito);

            if (transaccion != null)
                await transaccion.CommitAsync();
            return null;
        }

        public async Task<RechazoCreditoPersonal?> AgregarPlanAsync(CuotaCreditoPersonalViewModel plan, string usuario)
        {
            const string campo = "nuevaCuotaCantidad";
            if (await MedioEliminadoAsync())
                return new(campo, [MedioEliminado]);

            // Sin esto, GuardarCuotasCreditoPersonalAsync trataría el alta como un cambio del plan que ya tiene esa cantidad.
            if ((await _pago.GetCuotasCreditoPersonalAsync()).Any(c => c.CantidadCuotas == plan.CantidadCuotas))
                return new(campo, [$"Ya hay un plan de {plan.CantidadCuotas} cuotas: cambialo en su renglón."]);

            var (ok, errores) = await _pago.GuardarCuotasCreditoPersonalAsync([plan], usuario);
            return ok ? null : new(campo, errores);
        }

        public async Task<RechazoCreditoPersonal?> AgregarPerfilAsync(PerfilCreditoViewModel perfil)
        {
            const string campo = "nuevoPerfilNombre";
            if (await MedioEliminadoAsync())
                return new(campo, [MedioEliminado]);

            // Sin esto, GuardarCreditoPersonalAsync cambiaría el perfil que ya tiene ese nombre.
            if ((await _pago.GetPerfilesCreditoAsync()).Any(p => string.Equals(p.Nombre?.Trim(), perfil.Nombre.Trim(), StringComparison.OrdinalIgnoreCase)))
                return new(campo, [$"Ya hay un perfil «{perfil.Nombre.Trim()}»: cambialo en su renglón."]);

            // Sin valores generales: solo se agrega el perfil.
            await _pago.GuardarCreditoPersonalAsync(new CreditoPersonalConfigViewModel { DefaultsGlobales = null, Perfiles = [perfil] });
            return null;
        }

        private async Task<IDbContextTransaction?> AbrirAsync() =>
            _context is null || _context.Database.CurrentTransaction != null
                ? null
                : await _context.Database.BeginTransactionAsync();

        // Lo que ya se escribió vuelve atrás, y el contexto olvida lo que tenía cargado: la pantalla que vuelve con el error
        // se dibuja con lo guardado y lo escrito por el usuario, no con entidades a medio cambiar.
        private async Task<RechazoCreditoPersonal> RechazarAsync(IDbContextTransaction? transaccion, string campo, IReadOnlyList<string> errores)
        {
            if (transaccion != null)
            {
                await transaccion.RollbackAsync();
                _context!.ChangeTracker.Clear();
            }

            return new(campo, errores);
        }

        private async Task<bool> MedioEliminadoAsync() =>
            _context != null && await _context.ConfiguracionesPago.AsNoTracking()
                .AnyAsync(c => c.TipoPago == TipoPago.CreditoPersonal && c.IsDeleted);
    }
}
