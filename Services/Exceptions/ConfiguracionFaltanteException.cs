using TheBuryProject.Models.Enums;

namespace TheBuryProject.Services.Exceptions
{
    /// <summary>
    /// Un rechazo que se resuelve configurando algo: dice qué (<see cref="Falta"/>) para que la pantalla ofrezca «Configurar…» junto al
    /// mensaje (B-9). Lo implementan las excepciones de rechazo que ya existían, así sus <c>catch</c> siguen igual.
    /// </summary>
    public interface IRechazoPorConfiguracion
    {
        FaltaConfiguracion? Falta { get; }
    }

    /// <summary>
    /// Rechazo por configuración faltante (recargo general, dólar del día, créditos en dólares…). Es una
    /// <see cref="InvalidOperationException"/> con el MISMO mensaje de siempre: los <c>catch</c> existentes la siguen atrapando y las
    /// pruebas que buscan el texto no cambian. Solo suma el código de lo que falta.
    /// </summary>
    public sealed class ConfiguracionFaltanteException : InvalidOperationException, IRechazoPorConfiguracion
    {
        public ConfiguracionFaltanteException(FaltaConfiguracion falta, string mensaje)
            : base(mensaje)
        {
            Falta = falta;
        }

        public FaltaConfiguracion Falta { get; }

        FaltaConfiguracion? IRechazoPorConfiguracion.Falta => Falta;

        /// <summary>Lo que falta configurar para resolver <paramref name="ex"/>, si es un rechazo de ese tipo; si no, null.</summary>
        public static FaltaConfiguracion? De(Exception? ex) => (ex as IRechazoPorConfiguracion)?.Falta;
    }
}
