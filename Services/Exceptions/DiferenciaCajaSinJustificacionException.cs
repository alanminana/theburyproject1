namespace TheBuryProject.Services.Exceptions;

/// <summary>
/// Excepcion de dominio para un arqueo de cierre incompleto: diferencia sin justificar (en pesos o en dólares) o dólares billete sin contar.
/// Es un rechazo de validacion esperado, no un fallo del sistema. <see cref="Errores"/> trae cada problema pegado a su campo del formulario,
/// todos a la vez (tanda de permisos de dólares, L6).
/// </summary>
public sealed class DiferenciaCajaSinJustificacionException : InvalidOperationException
{
    // L8: misma voz que el mensaje de dólares y que la validación del cliente (caja-cerrar.js).
    public const string MensajePesos = "Justificá la diferencia en pesos para cerrar la caja.";
    private const string CampoPesos = "JustificacionDiferencia";
    private const string CampoDolares = "JustificacionDiferenciaDolares";

    public DiferenciaCajaSinJustificacionException()
        : this(new Dictionary<string, string> { [CampoPesos] = MensajePesos })
    {
    }

    /// <summary>Fase 4.8: diferencia en el arqueo de dólares billete.</summary>
    public DiferenciaCajaSinJustificacionException(string mensaje)
        : this(new Dictionary<string, string> { [CampoDolares] = mensaje })
    {
    }

    /// <param name="errores">Campo del formulario de cierre → mensaje.</param>
    public DiferenciaCajaSinJustificacionException(IReadOnlyDictionary<string, string> errores)
        : base(string.Join(" ", errores.Values))
    {
        Errores = errores;
    }

    public IReadOnlyDictionary<string, string> Errores { get; }
}
