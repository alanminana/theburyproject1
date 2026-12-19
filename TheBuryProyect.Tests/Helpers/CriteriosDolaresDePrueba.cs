using TheBuryProject.Services.Moneda;

namespace TheBuryProject.Tests.Helpers;

/// <summary>
/// Doble de <see cref="ICriteriosDolares"/>: <paramref name="laboratorio"/> abre todas las superficies con criterio pendiente;
/// <paramref name="criteriosResueltos"/> abre solo esos criterios.
/// </summary>
internal sealed class CriteriosDolaresDePrueba(
    bool laboratorio = true, params CriterioPendienteDolares[] criteriosResueltos) : ICriteriosDolares
{
    public bool EsLaboratorio() => laboratorio;

    public string? MotivoCriterioPendiente(CriterioPendienteDolares criterio) =>
        laboratorio || criteriosResueltos.Contains(criterio) ? null : CriteriosPendientesDolares.Motivo(criterio, false);
}
