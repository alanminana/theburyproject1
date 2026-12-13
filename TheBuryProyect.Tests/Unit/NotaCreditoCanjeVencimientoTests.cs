using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;

namespace TheBuryProject.Tests.Unit;

/// <summary>DEF-02: el aviso de nota vencida nombra el mismo día que muestran las pantallas (hora argentina), no el de UTC.</summary>
public class NotaCreditoCanjeVencimientoTests
{
    [Fact]
    public void NotaVencida_ElAvisoUsaElDiaComercial()
    {
        var nota = new NotaCredito
        {
            NumeroNotaCredito = "NC-1",
            ClienteId = 1,
            Estado = EstadoNotaCredito.Vigente,
            MontoTotal = 100m,
            FechaVencimiento = new DateTime(2026, 12, 11, 1, 30, 0) // 10/12 22:30 en Argentina
        };

        Assert.Contains("venció el 10/12/2026", NotaCreditoCanje.MotivoRechazo(nota, 1, 50m, new DateTime(2026, 12, 12)));
        // La regla no cambia: hasta el instante guardado la nota sirve.
        Assert.Null(NotaCreditoCanje.MotivoRechazo(nota, 1, 50m, new DateTime(2026, 12, 11, 1, 30, 0)));
    }
}
