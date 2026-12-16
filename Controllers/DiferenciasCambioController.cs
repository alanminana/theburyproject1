using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TheBuryProject.Filters;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Services.Moneda;

namespace TheBuryProject.Controllers
{
    /// <summary>
    /// Fase 4.7 (C-13 B): reporte de diferencias de cambio de los cobros en dólares y vinculación manual de comprobantes. Solo existe en el laboratorio de
    /// créditos en dólares. Ver exige el permiso de reportes; vincular o quitar un comprobante, el de configurar créditos. Nada se emite ni se recalcula.
    /// </summary>
    [Authorize]
    [PermisoRequerido(Modulo = "reportes", Accion = "view")]
    [Route("Reporte/DiferenciasCambio")]
    public class DiferenciasCambioController(IDiferenciasCambioService diferencias, IInstalacionDolares laboratorio) : Controller
    {
        private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-AR");

        [HttpGet("")]
        public async Task<IActionResult> Index(DateOnly? desde, DateOnly? hasta, int? clienteId, string? credito, CancellationToken cancellationToken)
        {
            if (laboratorio.MotivoCriterioPendiente(CriterioPendienteDolares.DiferenciaDeCambio) is not null)
                return NotFound();
            if (desde is { } d && hasta is { } h && d > h)
            {
                TempData["Error"] = "La fecha «desde» no puede ser posterior a «hasta».";
                (desde, hasta) = (hasta, desde);
            }
            return View("Index_tw", await diferencias.ConsultarAsync(new FiltroDiferenciasCambio(desde, hasta, clienteId, credito), cancellationToken));
        }

        [HttpGet("Csv")]
        [PermisoRequerido(Modulo = "reportes", Accion = "export")]
        public async Task<IActionResult> Csv(DateOnly? desde, DateOnly? hasta, int? clienteId, string? credito, CancellationToken cancellationToken)
        {
            if (laboratorio.MotivoCriterioPendiente(CriterioPendienteDolares.DiferenciaDeCambio) is not null)
                return NotFound();
            var reporte = await diferencias.ConsultarAsync(new FiltroDiferenciasCambio(desde, hasta, clienteId, credito), cancellationToken);
            var sb = new StringBuilder();
            sb.AppendLine("Fecha;Crédito;Cliente;Cuota;Cobro;Medio;Cotización origen;Cotización cobro;US$ a cuota;Capital a origen;Interés a origen;Gastos a origen;" +
                          "Cuota a origen;Pesos cobrados por la cuota;Diferencia de cambio;US$ a punitorio;Pesos a punitorio;Ajuste medio de pago;Total cobrado;Comprobantes");
            string N(decimal v) => v.ToString("0.00", CultureInfo.InvariantCulture);
            // Inyección de fórmulas (CWE-1236), la misma regla que el CSV de Devoluciones: Excel y LibreOffice evalúan una celda que empieza con
            // = + - @ (o tab/CR) aunque vaya entre comillas. Al texto (cliente, medio de pago, comprobantes) se le antepone un apóstrofo; los importes
            // van por N() y siguen siendo números.
            string T(string? v)
            {
                var texto = v ?? string.Empty;
                if (texto.Length > 0 && texto[0] is '=' or '+' or '-' or '@' or '\t' or '\r'
                    && !decimal.TryParse(texto, NumberStyles.Number, CultureInfo.InvariantCulture, out _))
                    texto = "'" + texto;
                return "\"" + texto.Replace("\"", "\"\"") + "\"";
            }
            foreach (var f in reporte.Filas)
                sb.AppendLine(string.Join(';', f.Fecha.ToString("yyyy-MM-dd"), T(f.CreditoNumero), T(f.Cliente), f.NumeroCuota, f.PagoCuotaId, T(f.MedioPago),
                    f.TipoCambioOrigen.ToString("0.####", CultureInfo.InvariantCulture), f.TipoCambioCobro.ToString("0.####", CultureInfo.InvariantCulture),
                    N(f.UsdCuota), N(f.CapitalAOrigen), N(f.InteresAOrigen), N(f.GastosAOrigen), N(f.CuotaAOrigen), N(f.PesosCuota), N(f.DiferenciaCambio),
                    N(f.UsdPunitorio), N(f.PesosPunitorio), N(f.AjusteMedioPago), N(f.Cobrado),
                    T(string.Join(" | ", f.Comprobantes.Select(c => $"{c.Tipo} {c.Numero} {c.Fecha:yyyy-MM-dd}")))));
            var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
            return File(bytes, "text/csv; charset=utf-8", $"diferencias-de-cambio-{DateTime.UtcNow.AHoraComercial():yyyyMMdd-HHmm}.csv");
        }

        [HttpPost("Vincular")]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "creditos", Accion = "configure")]
        public async Task<IActionResult> Vincular(int pagoCuotaId, TipoComprobanteDiferenciaCambio tipo, string? numero, DateOnly? fecha, string? importe,
            string? observaciones, string? volverA, CancellationToken cancellationToken)
        {
            if (laboratorio.MotivoCriterioPendiente(CriterioPendienteDolares.DiferenciaDeCambio) is not null)
                return NotFound();
            try
            {
                decimal? monto = null;
                if (!string.IsNullOrWhiteSpace(importe))
                {
                    var texto = importe.Trim().Replace(" ", string.Empty);
                    if (texto.Contains(',') && texto.Contains('.')) texto = texto.Replace(".", string.Empty);
                    if (!decimal.TryParse(texto.Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out var leido))
                        throw new ArgumentException("El importe no es un número válido.");
                    monto = leido;
                }
                await diferencias.VincularComprobanteAsync(
                    new VinculacionComprobante(pagoCuotaId, tipo, numero ?? string.Empty, fecha ?? TheBuryProject.Services.RelojComercial.Sistema.HoyComercial, monto, observaciones),
                    cancellationToken);
                TempData["Success"] = "Comprobante vinculado. Es un registro manual: el ERP no lo emite ni define su tratamiento fiscal.";
            }
            catch (Exception ex) when (ex is ArgumentException or KeyNotFoundException)
            {
                TempData["Error"] = ex.Message;
            }
            return VolverAlReporte(volverA);
        }

        [HttpPost("Quitar/{id:int}")]
        [ValidateAntiForgeryToken]
        [PermisoRequerido(Modulo = "creditos", Accion = "configure")]
        public async Task<IActionResult> Quitar(int id, string? motivo, string? volverA, CancellationToken cancellationToken)
        {
            if (laboratorio.MotivoCriterioPendiente(CriterioPendienteDolares.DiferenciaDeCambio) is not null)
                return NotFound();
            try
            {
                await diferencias.QuitarComprobanteAsync(id, motivo ?? string.Empty, cancellationToken);
                TempData["Success"] = "Se quitó la vinculación del comprobante.";
            }
            catch (Exception ex) when (ex is ArgumentException or KeyNotFoundException)
            {
                TempData["Error"] = ex.Message;
            }
            return VolverAlReporte(volverA);
        }

        private IActionResult VolverAlReporte(string? volverA) =>
            !string.IsNullOrWhiteSpace(volverA) && Url.IsLocalUrl(volverA) && volverA.StartsWith("/Reporte/DiferenciasCambio", StringComparison.OrdinalIgnoreCase)
                ? LocalRedirect(volverA)
                : RedirectToAction(nameof(Index));

        internal static string Pesos(decimal v) => (v < 0m ? "−$ " : "$ ") + Math.Abs(v).ToString("N2", Cultura);
    }
}
