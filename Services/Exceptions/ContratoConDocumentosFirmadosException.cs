namespace TheBuryProject.Services.Exceptions
{
    /// <summary>
    /// SEG-002 / N-01: invalidar el contrato de una venta a crédito cancela sus documentos vigentes. Si alguno ya está Firmado, quien
    /// dispara la invalidación (reconfigurar el crédito, cambiar la forma de pago, regenerar el contrato) necesita
    /// <c>documentos.regeneratesigned</c>, el mismo criterio que regenerar un documento firmado. Sin el permiso la operación se rechaza
    /// entera, sin cambios. Hereda de <see cref="InvalidOperationException"/> para que los llamadores que ya muestran ese tipo como regla
    /// de negocio muestren el mensaje tal cual.
    /// </summary>
    public sealed class ContratoConDocumentosFirmadosException : InvalidOperationException
    {
        public ContratoConDocumentosFirmadosException(IReadOnlyList<string> numerosFirmados)
            : base(Mensaje(numerosFirmados))
        {
            NumerosFirmados = numerosFirmados;
        }

        public IReadOnlyList<string> NumerosFirmados { get; }

        private static string Mensaje(IReadOnlyList<string> numeros) =>
            $"El contrato de esta venta tiene {(numeros.Count == 1 ? "un documento firmado" : "documentos firmados")} " +
            $"({string.Join(", ", numeros)}). Para anularlo hace falta el permiso «Regenerar firmados». No se guardó ningún cambio.";
    }
}
