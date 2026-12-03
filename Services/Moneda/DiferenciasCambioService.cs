using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Interfaces;

namespace TheBuryProject.Services.Moneda
{
    public sealed record FiltroDiferenciasCambio(DateOnly? Desde, DateOnly? Hasta, int? ClienteId, string? Credito);

    public sealed record ComprobanteVinculado(
        int Id, TipoComprobanteDiferenciaCambio Tipo, string Numero, DateOnly Fecha, decimal? Importe, string? Observaciones, string? Usuario, DateTime RegistradoUtc);

    /// <summary>
    /// Una fila por cobro en dólares. La parte de cuota cobrada se informa a la cotización de origen separada en capital, interés y gastos (proporcional a la
    /// composición de la cuota, que no cambia) y, aparte, la diferencia de cambio, el punitorio y el ajuste del medio de pago: nada de eso se mezcla.
    /// </summary>
    public sealed record FilaDiferenciaCambio(
        int PagoCuotaId, DateOnly Fecha, int CreditoId, string CreditoNumero, int ClienteId, string Cliente, int NumeroCuota, string? MedioPago,
        decimal TipoCambioOrigen, decimal TipoCambioCobro, decimal UsdCuota,
        decimal CapitalAOrigen, decimal InteresAOrigen, decimal GastosAOrigen, decimal CuotaAOrigen,
        decimal PesosCuota, decimal DiferenciaCambio, decimal UsdPunitorio, decimal PesosPunitorio, decimal AjusteMedioPago, decimal Cobrado,
        IReadOnlyList<ComprobanteVinculado> Comprobantes);

    public sealed record SubtotalDiferencia(string Clave, string Etiqueta, int Cobros, decimal Positivas, decimal Negativas)
    {
        public decimal Neto => Positivas + Negativas;
    }

    public sealed record ReporteDiferenciasCambio(
        FiltroDiferenciasCambio Filtro, IReadOnlyList<FilaDiferenciaCambio> Filas,
        IReadOnlyList<SubtotalDiferencia> PorCliente, IReadOnlyList<SubtotalDiferencia> PorCredito, IReadOnlyList<SubtotalDiferencia> PorMes)
    {
        public decimal Positivas => Filas.Where(f => f.DiferenciaCambio > 0m).Sum(f => f.DiferenciaCambio);
        public decimal Negativas => Filas.Where(f => f.DiferenciaCambio < 0m).Sum(f => f.DiferenciaCambio);
        public decimal Neto => Positivas + Negativas;
        public decimal TotalPunitorios => Filas.Sum(f => f.PesosPunitorio);
        public decimal TotalAjustes => Filas.Sum(f => f.AjusteMedioPago);
        public decimal TotalCobrado => Filas.Sum(f => f.Cobrado);

        /// <summary>
        /// Cierre de la 4.7: cobros en dólares del mismo filtro registrados ANTES de la 4.7 (sin diferencia de cambio guardada). No se recalculan ni se incluyen
        /// en los totales: se informan aparte para que el reporte no parezca completo cuando no lo es.
        /// </summary>
        public int CobrosSinDiferenciaRegistrada { get; init; }
    }

    public sealed record VinculacionComprobante(int PagoCuotaId, TipoComprobanteDiferenciaCambio Tipo, string Numero, DateOnly Fecha, decimal? Importe, string? Observaciones);

    /// <summary>
    /// Fase 4.7 (C-13, opción B): diferencias de cambio de los cobros en dólares. Solo lectura de lo registrado en cada cobro (no recalcula ni modifica
    /// cobros, facturas ni importes históricos) y vinculación MANUAL de comprobantes emitidos por fuera. No emite notas ni decide tratamiento fiscal o IVA.
    /// </summary>
    public interface IDiferenciasCambioService
    {
        Task<ReporteDiferenciasCambio> ConsultarAsync(FiltroDiferenciasCambio filtro, CancellationToken cancellationToken = default);
        Task<ComprobanteDiferenciaCambio> VincularComprobanteAsync(VinculacionComprobante datos, CancellationToken cancellationToken = default);
        Task QuitarComprobanteAsync(int comprobanteId, string motivo, CancellationToken cancellationToken = default);
    }

    public sealed class DiferenciasCambioService(AppDbContext context, ISeguridadAuditoriaService auditoria, ICurrentUserService usuario) : IDiferenciasCambioService
    {
        public const string ModuloAuditoria = "creditos";
        public const string AccionVincular = "ComprobanteDiferenciaCambio";
        public const string AccionQuitar = "ComprobanteDiferenciaCambioQuitado";

        public async Task<ReporteDiferenciasCambio> ConsultarAsync(FiltroDiferenciasCambio filtro, CancellationToken cancellationToken = default)
        {
            var consulta = context.PagosCuota.ConCreditosEnDolares().AsNoTracking()
                .Where(p => !p.IsDeleted && p.Estado == EstadoPagoCuota.Aplicado
                            && p.Cuota.Credito.Modalidad == ModalidadCredito.Dolares);
            if (filtro.Desde is { } desde) consulta = consulta.Where(p => p.FechaPagoComercial >= desde);
            if (filtro.Hasta is { } hasta) consulta = consulta.Where(p => p.FechaPagoComercial <= hasta);
            if (filtro.ClienteId is { } clienteId) consulta = consulta.Where(p => p.Cuota.Credito.ClienteId == clienteId);
            if (!string.IsNullOrWhiteSpace(filtro.Credito))
            {
                var numero = filtro.Credito.Trim();
                consulta = consulta.Where(p => p.Cuota.Credito.Numero.Contains(numero));
            }

            // Los cobros anteriores a la 4.7 no tienen la diferencia registrada: se cuentan aparte y no se recalculan.
            var sinDiferencia = await consulta.CountAsync(p => p.DiferenciaCambio == null, cancellationToken);
            consulta = consulta.Where(p => p.DiferenciaCambio != null);

            var datos = await consulta
                .OrderBy(p => p.FechaPagoComercial).ThenBy(p => p.Id)
                .Select(p => new
                {
                    Pago = p,
                    p.Cuota.NumeroCuota, p.Cuota.MontoCapitalUsd, p.Cuota.MontoInteresUsd, p.Cuota.MontoGastosUsd, p.Cuota.MontoTotalUsd,
                    p.Cuota.CreditoId, CreditoNumero = p.Cuota.Credito.Numero, p.Cuota.Credito.ClienteId, p.Cuota.Credito.TipoCambioOrigen,
                    ClienteNombre = p.Cuota.Credito.Cliente.Nombre, ClienteApellido = p.Cuota.Credito.Cliente.Apellido
                })
                .ToListAsync(cancellationToken);

            var ids = datos.Select(d => d.Pago.Id).ToList();
            var comprobantes = ids.Count == 0
                ? new List<ComprobanteDiferenciaCambio>()
                : await context.ComprobantesDiferenciaCambio.AsNoTracking()
                    .Where(c => !c.IsDeleted && ids.Contains(c.PagoCuotaId))
                    .OrderBy(c => c.Fecha).ThenBy(c => c.Id)
                    .ToListAsync(cancellationToken);

            var filas = datos.Select(d =>
            {
                var aOrigen = d.Pago.ImporteCuotaAOrigen ?? 0m;
                var total = d.MontoTotalUsd ?? 0m;
                // Proporcional a la composición de la cuota (inmutable). El resto (centavos) va al capital para que las tres partes sumen exacto.
                var interes = total > 0m ? Math.Round(aOrigen * (d.MontoInteresUsd ?? 0m) / total, 2, MidpointRounding.AwayFromZero) : 0m;
                var gastos = total > 0m ? Math.Round(aOrigen * (d.MontoGastosUsd ?? 0m) / total, 2, MidpointRounding.AwayFromZero) : 0m;
                var capital = aOrigen - interes - gastos;
                return new FilaDiferenciaCambio(
                    d.Pago.Id, d.Pago.FechaPagoComercial, d.CreditoId, d.CreditoNumero, d.ClienteId,
                    string.Join(' ', new[] { d.ClienteApellido, d.ClienteNombre }.Where(v => !string.IsNullOrWhiteSpace(v))),
                    d.NumeroCuota, d.Pago.MedioPago, d.TipoCambioOrigen ?? 0m, d.Pago.TipoCambioCobro ?? 0m, d.Pago.ImporteAplicadoCuotaUsd ?? 0m,
                    capital, interes, gastos, aOrigen,
                    d.Pago.ImporteAplicadoCuota ?? 0m, d.Pago.DiferenciaCambio ?? 0m,
                    d.Pago.ImporteAplicadoPunitorioUsd ?? 0m, d.Pago.ImporteAplicadoPunitorio ?? 0m, d.Pago.ImporteAjusteMedioPago ?? 0m,
                    d.Pago.ImporteCobrado ?? d.Pago.ImporteTotal,
                    comprobantes.Where(c => c.PagoCuotaId == d.Pago.Id)
                        .Select(c => new ComprobanteVinculado(c.Id, c.Tipo, c.Numero, c.Fecha, c.Importe, c.Observaciones, c.CreatedBy, c.CreatedAt))
                        .ToList());
            }).ToList();

            static SubtotalDiferencia Subtotal(string clave, string etiqueta, IEnumerable<FilaDiferenciaCambio> grupo)
            {
                var lista = grupo.ToList();
                return new SubtotalDiferencia(clave, etiqueta, lista.Count,
                    lista.Where(f => f.DiferenciaCambio > 0m).Sum(f => f.DiferenciaCambio),
                    lista.Where(f => f.DiferenciaCambio < 0m).Sum(f => f.DiferenciaCambio));
            }

            return new ReporteDiferenciasCambio(
                filtro, filas,
                filas.GroupBy(f => (f.ClienteId, f.Cliente)).Select(g => Subtotal(g.Key.ClienteId.ToString(), g.Key.Cliente, g)).OrderBy(s => s.Etiqueta).ToList(),
                filas.GroupBy(f => (f.CreditoId, f.CreditoNumero)).Select(g => Subtotal(g.Key.CreditoId.ToString(), g.Key.CreditoNumero, g)).OrderBy(s => s.Etiqueta).ToList(),
                filas.GroupBy(f => new DateOnly(f.Fecha.Year, f.Fecha.Month, 1)).OrderBy(g => g.Key)
                    .Select(g => Subtotal(g.Key.ToString("yyyy-MM"), g.Key.ToString("MM/yyyy"), g)).ToList())
            {
                CobrosSinDiferenciaRegistrada = sinDiferencia
            };
        }

        public async Task<ComprobanteDiferenciaCambio> VincularComprobanteAsync(VinculacionComprobante datos, CancellationToken cancellationToken = default)
        {
            var numero = datos.Numero?.Trim() ?? string.Empty;
            if (numero.Length is < 1 or > 60)
                throw new ArgumentException("Indicá el número del comprobante (hasta 60 caracteres).");
            if (!Enum.IsDefined(datos.Tipo))
                throw new ArgumentException("Elegí el tipo de comprobante.");
            if (datos.Importe is < 0m)
                throw new ArgumentException("El importe no puede ser negativo.");
            var observaciones = string.IsNullOrWhiteSpace(datos.Observaciones) ? null : datos.Observaciones.Trim();
            if (observaciones?.Length > 500)
                throw new ArgumentException("Las observaciones no pueden superar los 500 caracteres.");

            var pago = await context.PagosCuota.ConCreditosEnDolares().AsNoTracking()
                .Where(p => p.Id == datos.PagoCuotaId && !p.IsDeleted && p.DiferenciaCambio != null)
                .Select(p => new { p.Id, p.DiferenciaCambio, CreditoNumero = p.Cuota.Credito.Numero, p.Cuota.NumeroCuota })
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new KeyNotFoundException("El cobro indicado no es un cobro en dólares con diferencia de cambio registrada.");

            var comprobante = new ComprobanteDiferenciaCambio
            {
                PagoCuotaId = pago.Id, Tipo = datos.Tipo, Numero = numero, Fecha = datos.Fecha, Importe = datos.Importe, Observaciones = observaciones,
                CreatedBy = usuario.GetUsername()
            };
            context.ComprobantesDiferenciaCambio.Add(comprobante);
            auditoria.AgregarEvento(ModuloAuditoria, AccionVincular, nameof(ComprobanteDiferenciaCambio),
                $"Vinculó {datos.Tipo} {numero} del {datos.Fecha:dd/MM/yyyy} al cobro {pago.Id} (crédito {pago.CreditoNumero}, cuota {pago.NumeroCuota}, " +
                $"diferencia {pago.DiferenciaCambio:N2}). Registro manual: el ERP no emite el comprobante ni define su tratamiento fiscal.");
            await context.SaveChangesAsync(cancellationToken);
            return comprobante;
        }

        public async Task QuitarComprobanteAsync(int comprobanteId, string motivo, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(motivo) || motivo.Trim().Length < 5)
                throw new ArgumentException("Indicá el motivo (al menos 5 caracteres).");
            var comprobante = await context.ComprobantesDiferenciaCambio.FirstOrDefaultAsync(c => c.Id == comprobanteId && !c.IsDeleted, cancellationToken)
                ?? throw new KeyNotFoundException("No existe el comprobante indicado.");
            comprobante.IsDeleted = true;
            comprobante.UpdatedBy = usuario.GetUsername();
            comprobante.UpdatedAt = DateTime.UtcNow;
            auditoria.AgregarEvento(ModuloAuditoria, AccionQuitar, nameof(ComprobanteDiferenciaCambio),
                $"Quitó la vinculación del comprobante {comprobante.Tipo} {comprobante.Numero} del cobro {comprobante.PagoCuotaId}. Motivo: {motivo.Trim()}.");
            await context.SaveChangesAsync(cancellationToken);
        }
    }
}
