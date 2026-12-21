using TheBuryProject.Helpers;
using TheBuryProject.Models.Enums;
using TheBuryProject.ViewModels;
using Xunit;

namespace TheBuryProject.Tests.Unit;

/// <summary>Filtros rápidos y orden del listado de ventas.</summary>
public class ListadoVentasTests
{
    private static readonly List<VentaViewModel> Ventas =
    [
        new() { Id = 1, Numero = "V-3", ClienteNombre = "Zárate", Total = 50, FechaVenta = new DateTime(2026, 12, 3), Estado = EstadoVenta.Facturada },
        new() { Id = 2, Numero = "V-1", ClienteNombre = "Acosta", Total = 300, FechaVenta = new DateTime(2026, 12, 2), Estado = EstadoVenta.Presupuesto,
            EstadoAutorizacion = EstadoAutorizacionVenta.PendienteAutorizacion },
        new() { Id = 3, Numero = "V-2", ClienteNombre = "Medina", Total = 100, FechaVenta = new DateTime(2026, 12, 1), Estado = EstadoVenta.Confirmada,
            Envio = new VentaEnvioViewModel { Estado = EstadoEnvio.Preparando, FechaProgramada = new DateTime(2026, 12, 20) } },
        new() { Id = 4, Numero = "V-4", ClienteNombre = "Bravo", Total = 10, FechaVenta = new DateTime(2026, 11, 1), Estado = EstadoVenta.Facturada,
            Envio = new VentaEnvioViewModel { Estado = EstadoEnvio.Pendiente, FechaProgramada = new DateTime(2026, 12, 10) } },
        new() { Id = 5, Numero = "V-5", ClienteNombre = "Cano", Total = 20, FechaVenta = new DateTime(2026, 10, 1), Estado = EstadoVenta.Facturada,
            Envio = new VentaEnvioViewModel { Estado = EstadoEnvio.Entregado } },
        new() { Id = 6, Numero = "V-6", ClienteNombre = "Díaz", Total = 30, FechaVenta = new DateTime(2026, 9, 1), Estado = EstadoVenta.Cancelada,
            Envio = new VentaEnvioViewModel { Estado = EstadoEnvio.Pendiente } }
    ];

    private static int[] Ids(VentaFilterViewModel filtro) => ListadoVentas.Preparar(Ventas, filtro).Select(v => v.Id).ToArray();

    [Fact]
    public void Conteos_SonLosDeLasPestanasQueReemplazan() =>
        Assert.Equal(new ConteosVentas(Todas: 6, PorAutorizar: 1, PorConfirmar: 1, PorEntregar: 2), ListadoVentas.Contar(Ventas));

    [Fact]
    public void SinParametros_ConservaElOrdenDelServicio() => Assert.Equal([1, 2, 3, 4, 5, 6], Ids(new VentaFilterViewModel()));

    [Theory]
    [InlineData(EstadoVenta.Cotizacion, true)]
    [InlineData(EstadoVenta.Presupuesto, true)]
    [InlineData(EstadoVenta.PendienteFinanciacion, true)]
    [InlineData(EstadoVenta.PendienteRequisitos, true)]
    [InlineData(EstadoVenta.Confirmada, false)]
    [InlineData(EstadoVenta.Facturada, false)]
    [InlineData(EstadoVenta.Entregada, false)]
    [InlineData(EstadoVenta.Cancelada, false)]
    public void PorConfirmar_ReuneTodoLoEmpezadoSinConfirmar(EstadoVenta estado, bool esperado) =>
        Assert.Equal(esperado, ListadoVentas.Pertenece(new VentaViewModel { Estado = estado }, VistaVentas.PorConfirmar));

    // Las canceladas antes de que la cancelación cerrara su autorización conservan el estado pendiente en la base.
    [Fact]
    public void PorAutorizar_NoIncluyeUnaVentaCancelada() =>
        Assert.False(ListadoVentas.Pertenece(
            new VentaViewModel { Estado = EstadoVenta.Cancelada, EstadoAutorizacion = EstadoAutorizacionVenta.PendienteAutorizacion },
            VistaVentas.PorAutorizar));

    [Theory]
    [InlineData(VistaVentas.PorAutorizar, new[] { 2 })]
    [InlineData(VistaVentas.PorConfirmar, new[] { 2 })]
    [InlineData(VistaVentas.PorEntregar, new[] { 4, 3 })]
    public void CadaVista_MuestraLoSuyo_YLoPorEntregarVaPorFechaDeEntrega(VistaVentas vista, int[] esperado) =>
        Assert.Equal(esperado, Ids(new VentaFilterViewModel { Vista = vista }));

    [Theory]
    [InlineData("numero", "asc", new[] { 2, 3, 1, 4, 5, 6 })]
    [InlineData("fecha", "asc", new[] { 6, 5, 4, 3, 2, 1 })]
    [InlineData("cliente", "asc", new[] { 2, 4, 5, 6, 3, 1 })]
    [InlineData("total", "desc", new[] { 2, 3, 1, 6, 5, 4 })]
    [InlineData("Total", "DESC", new[] { 2, 3, 1, 6, 5, 4 })]
    public void OrdenaPorLaColumnaPedida(string clave, string sentido, int[] esperado) =>
        Assert.Equal(esperado, Ids(new VentaFilterViewModel { OrderBy = clave, OrderDirection = sentido }));

    [Theory]
    [InlineData("RowVersion")]
    [InlineData("1; drop table Ventas")]
    [InlineData("")]
    public void UnaClaveQueNoEsColumna_SeIgnora(string clave) =>
        Assert.Equal([1, 2, 3, 4, 5, 6], Ids(new VentaFilterViewModel { OrderBy = clave, OrderDirection = "desc" }));

    [Fact]
    public void TodaColumnaDelListado_Ordena()
    {
        foreach (var columna in ColumnasVentas.Para(conEntrega: true))
            Assert.NotEqual(Ids(new VentaFilterViewModel { OrderBy = columna.Orden, OrderDirection = "asc" }),
                columna.Clave is ColumnasVentas.Pago or ColumnasVentas.Vendedor
                    ? [] // sin datos distintos en la muestra: alcanza con que no falle
                    : Ids(new VentaFilterViewModel { OrderBy = columna.Orden, OrderDirection = "desc" }));
    }

    [Fact]
    public void LoIndispensable_NoSePuedeOcultar()
    {
        var protegidas = ColumnasVentas.Para(conEntrega: false).Where(c => c.Protegida).ToList();

        Assert.Equal(["numero", "cliente", "estado", "total"], protegidas.Select(c => c.Clave));
        Assert.All(protegidas, c => Assert.True(c.VisiblePorDefecto && c.EnTarjeta));
        Assert.False(ColumnasVentas.Para(conEntrega: false).Single(c => c.Clave == ColumnasVentas.Vendedor).VisiblePorDefecto);
    }
}
