using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;

namespace TheBuryProject.Services.Moneda
{
    /// <summary>
    /// Situación del punitorio de una cuota respecto de la moneda en que se debe (fase 4.4, C-07).
    /// Distingue lo que NO EXISTE de lo que TODAVÍA NO PUEDE CALCULARSE, que no son lo mismo: el primero vale cero; el segundo es desconocido.
    /// </summary>
    public enum SituacionPunitorioDolares
    {
        /// <summary>La cuota es de un crédito en pesos fijos: rige el motor de siempre (<c>PunitorioService</c>).</summary>
        NoEsDeDolares = 0,

        /// <summary>Crédito en dólares sin mora de capital: no corrió ningún día de punitorio, así que NO existe (vale US$ 0).</summary>
        Inexistente = 1,

        /// <summary>Crédito en dólares con mora de capital: el punitorio existiría pero NO PUEDE CALCULARSE hasta que se apruebe la tasa y la cláusula (C-07). No es cero.</summary>
        NoCalculableTasaPendiente = 2,

        /// <summary>Con una configuración en dólares aprobada y habilitada: calculado por el motor existente sobre los importes en dólares.</summary>
        Calculado = 3
    }

    /// <param name="Situacion">Ver <see cref="SituacionPunitorioDolares"/>.</param>
    /// <param name="SaldoImpagoUsd">Capital impago de la cuota en US$ (el punitorio, cuando se habilite, se devenga sobre este saldo).</param>
    /// <param name="PunitorioUsd">Importe en US$: 0 si <see cref="SituacionPunitorioDolares.Inexistente"/>, <c>null</c> si <see cref="SituacionPunitorioDolares.NoCalculableTasaPendiente"/>, el calculado si <see cref="SituacionPunitorioDolares.Calculado"/>.</param>
    public sealed record EvaluacionPunitorioDolares(
        SituacionPunitorioDolares Situacion, decimal SaldoImpagoUsd, decimal? PunitorioUsd, string? Motivo);

    /// <summary>
    /// Soporte técnico para calcular punitorios sobre deuda en dólares reutilizando <see cref="IPunitorioCalculator"/> (fase 4.4).
    /// <para>
    /// <b>No habilita nada:</b> la tasa del punitorio en dólares NO está aprobada (C-07: depende del asesor legal y del contador), así que
    /// <see cref="TasaAprobada"/> es <c>false</c> y no existe ninguna configuración en dólares. Nunca se reutiliza la tasa de los créditos en pesos ni
    /// se inventa una. Cuando C-07 se resuelva alcanza con cargar la configuración y activar la bandera: el motor ya recibe los importes en dólares.
    /// </para>
    /// </summary>
    public static class PunitorioDolares
    {
        /// <summary>
        /// Fase 4.7: C-07 aprobada (la decisión es del propietario; la TASA la carga un usuario autorizado en la configuración de punitorios en dólares).
        /// No hay ninguna tasa predeterminada: sin una versión en dólares cargada el punitorio sigue sin poder calcularse.
        /// </summary>
        public const bool TasaAprobada = true;

        public const string MotivoTasaPendiente =
            "El punitorio de este crédito en dólares no puede calcularse: no hay una configuración de punitorios en dólares cargada.";

        /// <summary>Arma la entrada del motor con los importes en DÓLARES de la cuota y de sus cobros (nunca los pesos cobrados).</summary>
        public static PunitorioCalculoEntrada ConstruirEntrada(
            Cuota cuota, IReadOnlyList<ConfiguracionPunitorioEntrada> configuracionesEnDolares, DateOnly fechaCalculo, bool graciaRetroactiva = false)
        {
            ArgumentNullException.ThrowIfNull(cuota);
            return new PunitorioCalculoEntrada
            {
                GraciaRetroactiva = graciaRetroactiva,
                MontoOriginalCuota = cuota.MontoTotalUsd ?? throw new InvalidOperationException(
                    $"La cuota {cuota.NumeroCuota} de un crédito en dólares no tiene importe en dólares."),
                FechaVencimiento = DateOnly.FromDateTime(cuota.FechaVencimiento),
                FechaCalculo = fechaCalculo,
                PagosAplicados = cuota.Pagos
                    .Select(p => new PagoAplicadoPunitorioEntrada
                    {
                        FechaPagoComercial = p.FechaPagoComercial,
                        // En dólares: lo cancelado de capital. Si el cobro no lo trae, queda null y el motor lo trata como historial incompleto: no se infiere.
                        ImporteAplicadoCuota = p.ImporteAplicadoCuotaUsd,
                        Estado = p.Estado,
                        HistorialCompleto = p.HistorialCompleto && p.ImporteAplicadoCuotaUsd is not null
                    })
                    .ToList(),
                Configuraciones = configuracionesEnDolares
            };
        }

        /// <summary>
        /// Evalúa el punitorio de una cuota. <paramref name="configuracionesEnDolares"/> son las configuraciones APROBADAS para créditos en dólares:
        /// hoy no existe ninguna. <paramref name="tasaAprobada"/> solo se sobrescribe en pruebas del motor.
        /// </summary>
        internal static EvaluacionPunitorioDolares Evaluar(
            Cuota cuota, ModalidadCredito modalidad, DateOnly hoy, IPunitorioCalculator calculador,
            IReadOnlyList<ConfiguracionPunitorioEntrada>? configuracionesEnDolares = null, bool tasaAprobada = TasaAprobada)
        {
            ArgumentNullException.ThrowIfNull(cuota);
            ArgumentNullException.ThrowIfNull(calculador);

            if (modalidad != ModalidadCredito.Dolares)
                return new EvaluacionPunitorioDolares(SituacionPunitorioDolares.NoEsDeDolares, 0m, null, null);

            var saldoUsd = SaldoCuotaDolares.SaldoUsd(cuota, modalidad);
            if (!SaldoCuotaDolares.EstaEnMoraCapital(cuota, modalidad, hoy))
                return new EvaluacionPunitorioDolares(SituacionPunitorioDolares.Inexistente, saldoUsd, 0m, null);

            if (!tasaAprobada || configuracionesEnDolares is not { Count: > 0 })
                return new EvaluacionPunitorioDolares(SituacionPunitorioDolares.NoCalculableTasaPendiente, saldoUsd, null, MotivoTasaPendiente);

            var resultado = calculador.Calcular(ConstruirEntrada(cuota, configuracionesEnDolares, hoy));
            return resultado.EstadoResultado == EstadoResultadoPunitorio.Calculado && resultado.PunitorioRedondeado is { } importe
                ? new EvaluacionPunitorioDolares(SituacionPunitorioDolares.Calculado, resultado.SaldoFinal, importe, null)
                : new EvaluacionPunitorioDolares(SituacionPunitorioDolares.NoCalculableTasaPendiente, saldoUsd, null, resultado.Motivo ?? MotivoTasaPendiente);
        }
    }
}
