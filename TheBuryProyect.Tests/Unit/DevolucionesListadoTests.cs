using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Services.Moneda;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Unit;

/// <summary>Próximo paso, filtros y orden de la portada de Devoluciones: salen de los estados guardados, sin agregar ninguno.</summary>
public sealed class DevolucionesListadoTests
{
    private static readonly DateTime Hoy = new(2026, 12, 21);

    private static Devolucion Dev(EstadoDevolucion estado, TipoResolucionDevolucion resolucion = TipoResolucionDevolucion.NotaCredito,
        AccionProducto accion = AccionProducto.ReintegrarStock, bool conReclamo = false, decimal total = 2000m) => new()
        {
            Estado = estado,
            TipoResolucion = resolucion,
            TotalDevolucion = total,
            RequiereRMA = conReclamo,
            Detalles = [new DevolucionDetalle { AccionRecomendada = accion }]
        };

    [Theory]
    [InlineData(EstadoDevolucion.Pendiente, TipoResolucionDevolucion.NotaCredito, AccionProducto.ReintegrarStock, false, "Falta aprobar")]
    [InlineData(EstadoDevolucion.EnRevision, TipoResolucionDevolucion.NotaCredito, AccionProducto.ReintegrarStock, false, "En revisión: falta aprobar")]
    [InlineData(EstadoDevolucion.Aprobada, TipoResolucionDevolucion.NotaCredito, AccionProducto.ReintegrarStock, false, "Falta completarla")]
    [InlineData(EstadoDevolucion.Aprobada, TipoResolucionDevolucion.NotaCredito, AccionProducto.DevolverProveedor, false, "Falta el reclamo al proveedor")]
    [InlineData(EstadoDevolucion.Aprobada, TipoResolucionDevolucion.NotaCredito, AccionProducto.DevolverProveedor, true, "Falta completarla")]
    [InlineData(EstadoDevolucion.Completada, TipoResolucionDevolucion.ReembolsoDinero, AccionProducto.DevolverProveedor, false, "Terminada")]
    [InlineData(EstadoDevolucion.Rechazada, TipoResolucionDevolucion.ReembolsoDinero, AccionProducto.ReintegrarStock, false, "Rechazada")]
    [InlineData(EstadoDevolucion.Cancelada, TipoResolucionDevolucion.ReembolsoDinero, AccionProducto.ReintegrarStock, false, "Cancelada")]
    public void ProximoPaso_SaleDelEstadoGuardado(EstadoDevolucion estado, TipoResolucionDevolucion resolucion, AccionProducto accion, bool conReclamo, string esperado) =>
        Assert.Equal(esperado, DevolucionEstadoUi.Texto(Dev(estado, resolucion, accion, conReclamo)));

    [Fact]
    public void Reembolso_DiceLoQueSaleDeCaja_EnLaMonedaEnQueSePago()
    {
        var devolucion = Dev(EstadoDevolucion.Aprobada, TipoResolucionDevolucion.ReembolsoDinero);
        string Texto(ReembolsoEnDolares? dolares) => DevolucionEstadoUi.Texto(devolucion, dolares).Replace('\u00a0', ' ');

        Assert.Equal($"Falta que caja devuelva {2000m:C2}", Texto(null).Replace('\u00a0', ' '));
        Assert.Equal("Falta que caja devuelva US$ 1,38", Texto(new ReembolsoEnDolares(1.38m, 2000m, 1449.2754m)));
        // Pagada una parte en dólares: se devuelven los dólares y el resto en pesos.
        Assert.Equal($"Falta que caja devuelva US$ 1,00 y {550m:C2}", Texto(new ReembolsoEnDolares(1m, 1450m, 1450m)));
    }

    [Fact]
    public void FiltrosDeDevoluciones_CuentanCadaEstadoUnaSolaVez()
    {
        var todas = Enum.GetValues<EstadoDevolucion>().Select(e => Dev(e)).ToList();
        int Cuantas(VistaDevoluciones vista) => todas.Count(d => ListadoDevoluciones.Pertenece(d, vista));

        Assert.Equal(todas.Count, Cuantas(VistaDevoluciones.Todas));
        Assert.Equal(2, Cuantas(VistaDevoluciones.PorAprobar));      // sin revisar y en revisión
        Assert.Equal(1, Cuantas(VistaDevoluciones.PorCompletar));
        Assert.Equal(1, Cuantas(VistaDevoluciones.Terminadas));      // rechazadas y canceladas no cuentan como terminadas
    }

    [Theory]
    [InlineData(EstadoGarantia.Vigente, 0, "Vence hoy", VistaGarantias.Proximas)]
    [InlineData(EstadoGarantia.Vigente, 1, "Vence mañana", VistaGarantias.Proximas)]
    [InlineData(EstadoGarantia.Vigente, 30, "Vence en 30 días", VistaGarantias.Proximas)]
    [InlineData(EstadoGarantia.Vigente, 31, "Vigente", null)]
    [InlineData(EstadoGarantia.Vigente, -1, "Vencida", VistaGarantias.Vencidas)]
    [InlineData(EstadoGarantia.EnUso, 5, "En uso", VistaGarantias.EnUso)]
    [InlineData(EstadoGarantia.Utilizada, 5, "Utilizada", null)]
    [InlineData(EstadoGarantia.Cancelada, 5, "Cancelada", null)]
    public void Garantia_LaPastillaYElFiltroUsanLaMismaCondicion(EstadoGarantia estado, int dias, string texto, VistaGarantias? filtro)
    {
        var garantia = new Garantia { Estado = estado, FechaVencimiento = Hoy.AddDays(dias) };

        Assert.Equal(texto, DevolucionEstadoUi.Texto(garantia, Hoy));
        var enFiltros = new[] { VistaGarantias.Proximas, VistaGarantias.EnUso, VistaGarantias.Vencidas }
            .Where(v => ListadoDevoluciones.Pertenece(garantia, v, Hoy)).ToList();
        Assert.Equal(filtro is { } esperado ? [esperado] : [], enFiltros);
    }

    [Fact]
    public void Orden_PorEstadoVaDeLoQueFaltaMasALoTerminado_YUnaColumnaDesconocidaNoReordena()
    {
        var lista = new[] { Dev(EstadoDevolucion.Completada), Dev(EstadoDevolucion.Aprobada), Dev(EstadoDevolucion.Pendiente) };

        Assert.Equal(new[] { EstadoDevolucion.Pendiente, EstadoDevolucion.Aprobada, EstadoDevolucion.Completada },
            ListadoDevoluciones.Ordenar(lista, ColumnasDevoluciones.Estado, descendente: false).Select(d => d.Estado));
        Assert.Equal(lista, ListadoDevoluciones.Ordenar(lista, "loquesea", descendente: true));
    }

    [Theory]
    [InlineData(EstadoNotaCredito.Vigente, 1, "Sin usar")]
    [InlineData(EstadoNotaCredito.UtilizadaParcialmente, 1, "Usada en parte")]
    [InlineData(EstadoNotaCredito.Vigente, -1, "Vencida")]
    [InlineData(EstadoNotaCredito.UtilizadaParcialmente, -1, "Vencida")]
    [InlineData(EstadoNotaCredito.UtilizadaTotalmente, -1, "Usada")]
    [InlineData(EstadoNotaCredito.Cancelada, -1, "Cancelada")]
    public void NotaDeCredito_VencidaSoloSiTodaviaSePodiaUsar(EstadoNotaCredito estado, int dias, string texto)
    {
        var nota = new NotaCredito { Estado = estado, FechaVencimiento = Hoy.AddDays(dias) };
        Assert.Equal(texto, NotaCreditoUi.Texto(NotaCreditoUi.Estado(nota, Hoy)));
    }
}
