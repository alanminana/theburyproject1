using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Services.Moneda
{
    /// <summary>Estado monetario con el que se calculan y guardan los precios en este momento.</summary>
    public sealed record ReferenciaMonetaria(
        bool Dolarizado, decimal? Compra, int Epoca, int? CotizacionId, int UltimaConversionId = 0)
    {
        public static readonly ReferenciaMonetaria Pesos = new(false, null, 0, null);

        /// <summary>
        /// Lo que debe declarar quien ingresa un precio en pesos en modo dolarizado: identifica la cotización con la que
        /// se le mostraron los importes. Vacío en modo pesos. Incluye la última conversión registrada, que nunca
        /// retrocede: una recuperación repite cotización y período, pero no vuelve a aceptar formularios anteriores.
        /// </summary>
        public string Token => Dolarizado ? $"{Epoca}:{CotizacionId}:{UltimaConversionId}" : string.Empty;

        /// <summary>
        /// Referencia en USD de un importe en pesos; null en modo pesos. Parte de los pesos al centavo, igual que la
        /// proyección al guardar: los historiales tienen que coincidir exactamente con lo que quedó en el registro.
        /// </summary>
        public decimal? Usd(decimal pesos) => Dolarizado
            ? ConversionPrecios.AUsd(
                decimal.Round(pesos, ConversionPrecios.DecimalesPesos, MidpointRounding.AwayFromZero), Compra!.Value)
            : null;

        /// <summary>
        /// Referencia del valor nuevo de un precio existente: si el importe en pesos no cambió se conserva la referencia
        /// guardada (no se recalcula desde pesos).
        /// </summary>
        public decimal? UsdDe(decimal pesosNuevo, decimal pesosActual, decimal? usdActual) =>
            !Dolarizado ? null : pesosNuevo == pesosActual && usdActual.HasValue ? usdActual : Usd(pesosNuevo);

        /// <summary>
        /// Una reversión solo es válida dentro del período en que se hizo el cambio: activar o desactivar la
        /// dolarización cambia el significado de los importes guardados.
        /// </summary>
        public bool EsDeEstePeriodo(int? epoca) => (epoca ?? 0) == Epoca;

        public static async Task<ReferenciaMonetaria> LeerAsync(
            AppDbContext context, CancellationToken cancellationToken = default)
        {
            var fila = await context.ConfiguracionesMoneda
                .AsNoTracking()
                .Where(c => c.Id == ConfiguracionMoneda.IdUnico)
                .Select(c => new
                {
                    c.Modo, c.CompraAplicada, c.EpocaMonetaria, c.CotizacionAplicadaId,
                    UltimaConversionId = context.ConversionesMonetarias.IgnoreQueryFilters().Max(x => (int?)x.Id)
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (fila == null)
                return Pesos;

            if (fila.Modo != ModoMonetario.Dolarizado)
                return new ReferenciaMonetaria(false, null, fila.EpocaMonetaria, null);

            if (fila.CompraAplicada is not > 0m)
                throw new InvalidOperationException("El modo dolarizado no tiene una cotización aplicada. No se guardó nada.");

            return new ReferenciaMonetaria(
                true, fila.CompraAplicada, fila.EpocaMonetaria, fila.CotizacionAplicadaId, fila.UltimaConversionId ?? 0);
        }

        /// <summary>
        /// Para operaciones que leen precios, calculan y escriben: toma el bloqueo compartido ANTES de leer, de modo que
        /// ninguna conversión se intercale, y devuelve el estado vigente. Exige una transacción abierta.
        /// </summary>
        public static async Task<ReferenciaMonetaria> BloquearYLeerAsync(
            AppDbContext context, CancellationToken cancellationToken = default)
        {
            await MonedaBloqueo.TomarAsync(context, MonedaBloqueo.Precios, exclusivo: false, cancellationToken);
            return await LeerAsync(context, cancellationToken);
        }
    }
}
