using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// Mapeos de estado a clase y texto que antes se repetían como funciones locales en varias vistas (Mora, Devolución,
/// Cotización y Documentos) y ahora viven en Helpers/*Ui.cs. Fijan cada valor de los enums para que el HTML siga
/// igual en todas las vistas que los importan con @using static.
/// </summary>
public class EstadoUiHelpersTests
{
    [Theory]
    [InlineData(PrioridadAlerta.Critica, "badge-erp-danger", "Crítica")]
    [InlineData(PrioridadAlerta.Alta, "badge-erp-warning", "Alta")]
    [InlineData(PrioridadAlerta.Media, "badge-erp-info", "Media")]
    [InlineData(PrioridadAlerta.Baja, "badge-erp-neutral", "Baja")]
    public void MoraUi_Prioridad(PrioridadAlerta prioridad, string clase, string nombre)
    {
        Assert.Equal(clase, MoraUi.ClasePrioridad(prioridad));
        Assert.Equal(nombre, MoraUi.NombrePrioridad(prioridad));
    }

    [Theory]
    [InlineData(TipoAlertaCobranza.CuotaVencida, "Cuota vencida")]
    [InlineData(TipoAlertaCobranza.ProximoVencimiento, "Próximo vencimiento")]
    [InlineData(TipoAlertaCobranza.MoraElevada, "Mora elevada")]
    [InlineData(TipoAlertaCobranza.ClienteRiesgo, "Cliente en riesgo")]
    public void MoraUi_NombreTipo(TipoAlertaCobranza tipo, string nombre) => Assert.Equal(nombre, MoraUi.NombreTipo(tipo));

    [Theory]
    [InlineData(EstadoNotaCredito.Vigente, "badge-erp-success")]
    [InlineData(EstadoNotaCredito.UtilizadaParcialmente, "badge-erp-warning")]
    [InlineData(EstadoNotaCredito.Vencida, "badge-erp-danger")]
    [InlineData(EstadoNotaCredito.UtilizadaTotalmente, "badge-erp-neutral")]
    [InlineData(EstadoNotaCredito.Cancelada, "badge-erp-neutral")]
    public void NotaCreditoUi_EstadoNCClass(EstadoNotaCredito estado, string clase) => Assert.Equal(clase, NotaCreditoUi.EstadoNCClass(estado));

    [Theory]
    [InlineData(EstadoCotizacion.Borrador, "quote-state-badge", "Borrador", "fiber_manual_record")]
    [InlineData(EstadoCotizacion.Emitida, "quote-state-badge quote-state-badge--emitida", "Emitida", "pending")]
    [InlineData(EstadoCotizacion.Vencida, "quote-state-badge quote-state-badge--vencida", "Vencida", "schedule")]
    [InlineData(EstadoCotizacion.ConvertidaAVenta, "quote-state-badge quote-state-badge--convertida", "Convertida", "check_circle")]
    [InlineData(EstadoCotizacion.Cancelada, "quote-state-badge quote-state-badge--cancelada", "Cancelada", "cancel")]
    public void CotizacionEstadoUi_Badge(EstadoCotizacion estado, string clase, string texto, string icono)
    {
        Assert.Equal(clase, CotizacionEstadoUi.QuoteBadgeClass(estado));
        Assert.Equal(texto, CotizacionEstadoUi.QuoteBadgeLabel(estado));
        Assert.Equal(icono, CotizacionEstadoUi.QuoteBadgeIcon(estado));
    }

    [Theory]
    [InlineData(EstadoDocumentoGenerado.Generado, "doc-chip doc-chip-ok", "Generado")]
    [InlineData(EstadoDocumentoGenerado.Firmado, "doc-chip doc-chip-ok", "Firmado")]
    [InlineData(EstadoDocumentoGenerado.PendienteFirma, "doc-chip doc-chip-warn", "Pendiente de firma")]
    [InlineData(EstadoDocumentoGenerado.Cancelado, "doc-chip doc-chip-off", "Cancelado")]
    [InlineData(EstadoDocumentoGenerado.Reemplazado, "doc-chip doc-chip-off", "Reemplazado")]
    public void DocumentoGeneradoUi_Chip(EstadoDocumentoGenerado estado, string clase, string texto)
    {
        Assert.Equal(clase, DocumentoGeneradoUi.ChipClase(estado));
        Assert.Equal(texto, DocumentoGeneradoUi.EstadoTexto(estado));
    }
}
