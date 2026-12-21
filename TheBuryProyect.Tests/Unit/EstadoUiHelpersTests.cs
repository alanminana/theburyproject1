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
    [InlineData(EstadoCotizacion.Borrador, null, "badge-erp-neutral", "Borrador", null)]
    [InlineData(EstadoCotizacion.Emitida, null, "badge-erp-info", "Vigente", null)]
    [InlineData(EstadoCotizacion.Emitida, "2026-12-25", "badge-erp-info", "Vigente", "Vence el 25/12/2026")]
    [InlineData(EstadoCotizacion.Emitida, "2026-12-24", "badge-erp-warning", "Por vencer", "Vence en 3 días")]
    [InlineData(EstadoCotizacion.Emitida, "2026-12-22", "badge-erp-warning", "Por vencer", "Vence mañana")]
    [InlineData(EstadoCotizacion.Emitida, "2026-12-21", "badge-erp-danger", "Vencida", "Vencía el 21/12/2026")]
    [InlineData(EstadoCotizacion.Emitida, "2026-12-20", "badge-erp-danger", "Vencida", "Venció el 20/12/2026")]
    [InlineData(EstadoCotizacion.Vencida, "2026-12-15", "badge-erp-danger", "Vencida", "Venció el 15/12/2026")]
    [InlineData(EstadoCotizacion.ConvertidaAVenta, "2026-12-15", "badge-erp-success", "Pasada a venta", null)]
    [InlineData(EstadoCotizacion.Cancelada, "2026-12-15", "badge-erp-neutral", "Cancelada", null)]
    public void CotizacionEstadoUi_EstadoYVencimientoEnPalabras(EstadoCotizacion estado, string? vence, string clase, string texto, string? vencimiento)
    {
        var ahora = new DateTime(2026, 12, 21, 15, 0, 0, DateTimeKind.Utc); // 12:00 en el negocio
        DateTime? fecha = vence is null ? null : DateTime.Parse(vence, System.Globalization.CultureInfo.InvariantCulture);

        Assert.Equal("badge-erp " + clase, CotizacionEstadoUi.Clase(estado, fecha, ahora));
        Assert.Equal(texto, CotizacionEstadoUi.Texto(estado, fecha, ahora));
        Assert.Equal(vencimiento, CotizacionEstadoUi.Vencimiento(estado, fecha, ahora));
    }

    [Fact]
    public void CotizacionEstadoUi_VencidaSegunLaReglaDeLaConversion_QueComparaEnUtc()
    {
        // 21/12 a las 22:00 en el negocio: la conversión ya rechaza la que vence el 22/12.
        var ahora = new DateTime(2026, 12, 22, 1, 0, 0, DateTimeKind.Utc);
        var vence = new DateTime(2026, 12, 22);

        Assert.True(CotizacionEstadoUi.EstaVencida(EstadoCotizacion.Emitida, vence, ahora));
        Assert.False(CotizacionEstadoUi.PorVencer(EstadoCotizacion.Emitida, vence, ahora));
        Assert.Equal("Vencía el 22/12/2026", CotizacionEstadoUi.Vencimiento(EstadoCotizacion.Emitida, vence, ahora));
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
