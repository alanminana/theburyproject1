using TheBuryProject.Helpers;

namespace TheBuryProject.Tests.Unit;

/// <summary>DEF-011: el tipo de bloqueo sale del fin del bloqueo comparado con la duración del bloqueo por intentos.</summary>
public class BloqueoUsuarioTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 25, 15, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan PorIntentos = TimeSpan.FromMinutes(5);

    public static TheoryData<DateTimeOffset?, TipoBloqueoUsuario> Casos => new()
    {
        { null, TipoBloqueoUsuario.Ninguno },
        { Ahora.AddSeconds(-1), TipoBloqueoUsuario.Ninguno },
        { Ahora, TipoBloqueoUsuario.Ninguno },
        { Ahora.AddMinutes(5), TipoBloqueoUsuario.PorIntentos },              // recién bloqueada por Identity
        { Ahora.AddMinutes(6), TipoBloqueoUsuario.PorIntentos },              // margen de un minuto
        { Ahora.AddMinutes(6).AddSeconds(1), TipoBloqueoUsuario.Administrativo },
        { Ahora.AddDays(2), TipoBloqueoUsuario.Administrativo },              // hasta una fecha elegida
        { DateTimeOffset.MaxValue, TipoBloqueoUsuario.Administrativo },       // indefinido (individual o masivo)
    };

    [Theory]
    [MemberData(nameof(Casos))]
    public void Clasificar_SegunElFinDelBloqueo(DateTimeOffset? fin, TipoBloqueoUsuario esperado) =>
        Assert.Equal(esperado, BloqueoUsuario.Clasificar(fin, Ahora, PorIntentos));

    [Fact]
    public void Vigencia_IndefinidaOEnHoraComercial()
    {
        Assert.Equal("indefinida", BloqueoUsuario.Vigencia(DateTimeOffset.MaxValue));
        Assert.Equal("sin bloqueo", BloqueoUsuario.Vigencia(null));
        Assert.Equal("hasta 25/12/2026 12:00", BloqueoUsuario.Vigencia(Ahora));   // 15:00 UTC = 12:00 en Argentina
    }

    [Fact]
    public void Descripcion_DiceQuienBloqueo()
    {
        Assert.Equal("Bloqueado por un administrador, sin fecha de fin.", BloqueoUsuario.Descripcion(TipoBloqueoUsuario.Administrativo, DateTimeOffset.MaxValue));
        Assert.Equal("Bloqueado por un administrador, hasta 25/12/2026 12:00.", BloqueoUsuario.Descripcion(TipoBloqueoUsuario.Administrativo, Ahora));
        Assert.Equal("Bloqueado por intentos fallidos de ingreso, hasta 25/12/2026 12:00.", BloqueoUsuario.Descripcion(TipoBloqueoUsuario.PorIntentos, Ahora));
        Assert.Equal("No tiene un bloqueo vigente.", BloqueoUsuario.Descripcion(TipoBloqueoUsuario.Ninguno, null));
    }
}
