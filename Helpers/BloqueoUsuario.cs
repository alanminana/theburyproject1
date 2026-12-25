using System.Globalization;
using TheBuryProject.Services;

namespace TheBuryProject.Helpers;

/// <summary>DEF-011: por qué una cuenta no puede iniciar sesión.</summary>
public enum TipoBloqueoUsuario
{
    Ninguno,
    /// <summary>Identity la bloqueó sola tras los intentos fallidos (<c>MaxFailedAccessAttempts</c>).</summary>
    PorIntentos,
    /// <summary>Un administrador la bloqueó desde Seguridad > Usuarios (individual o masivo).</summary>
    Administrativo
}

/// <summary>
/// DEF-011: distingue el bloqueo automático por intentos del administrativo sin guardar nada nuevo. Identity bloquea por intentos
/// con <c>LockoutEnd = ahora + DefaultLockoutTimeSpan</c>; el bloqueo administrativo es indefinido (<see cref="DateTimeOffset.MaxValue"/>)
/// o hasta la fecha elegida. Un fin de bloqueo más lejano que esa duración (más un minuto de margen por la demora entre el bloqueo y
/// la lectura) es administrativo. Límite conocido: un bloqueo administrativo que vence dentro de esos minutos se informa como por intentos.
/// </summary>
internal static class BloqueoUsuario
{
    internal static readonly TimeSpan Margen = TimeSpan.FromMinutes(1);

    internal static TipoBloqueoUsuario Clasificar(DateTimeOffset? fin, DateTimeOffset ahora, TimeSpan duracionPorIntentos)
    {
        if (fin is not { } hasta || hasta <= ahora)
            return TipoBloqueoUsuario.Ninguno;
        return hasta - ahora > duracionPorIntentos + Margen ? TipoBloqueoUsuario.Administrativo : TipoBloqueoUsuario.PorIntentos;
    }

    /// <summary>«indefinida» o «hasta dd/MM/yyyy HH:mm» en hora comercial; «sin bloqueo» si no hay fin.</summary>
    internal static string Vigencia(DateTimeOffset? fin) => fin switch
    {
        null => "sin bloqueo",
        { } hasta when hasta == DateTimeOffset.MaxValue => "indefinida",
        { } hasta => "hasta " + FechaComercial.AComercial(hasta.UtcDateTime).ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture)
    };

    /// <summary>Texto para la persona que desbloquea: qué bloqueo tiene la cuenta.</summary>
    internal static string Descripcion(TipoBloqueoUsuario tipo, DateTimeOffset? fin) => tipo switch
    {
        TipoBloqueoUsuario.PorIntentos => $"Bloqueado por intentos fallidos de ingreso, {Vigencia(fin)}.",
        TipoBloqueoUsuario.Administrativo when fin == DateTimeOffset.MaxValue => "Bloqueado por un administrador, sin fecha de fin.",
        TipoBloqueoUsuario.Administrativo => $"Bloqueado por un administrador, {Vigencia(fin)}.",
        _ => "No tiene un bloqueo vigente."
    };
}
