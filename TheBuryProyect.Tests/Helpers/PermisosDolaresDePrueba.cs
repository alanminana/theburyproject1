using TheBuryProject.Services.Moneda;

namespace TheBuryProject.Tests.Helpers;

/// <summary>Doble de <see cref="IPermisosDolares"/>: decide si el usuario tiene caja.dolares y ventas.pactardolares.</summary>
internal sealed class PermisosDolaresDePrueba(bool cajaDolares = true, bool pactar = true) : IPermisosDolares
{
    public string? MotivoSinCajaDolares() => cajaDolares ? null : PermisosDolares.MotivoSinCajaDolares;

    public string? MotivoSinPactarDolares() => pactar ? null : PermisosDolares.MotivoSinPactarDolares;
}
