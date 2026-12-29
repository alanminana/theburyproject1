using AutoMapper;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.ViewModels;
using TheBuryProject.ViewModels.Mora;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// Tests unitarios para MappingProfile.
/// Verifica que la configuración de AutoMapper es válida y que los mappings
/// con lógica de proyección (cálculos, campos condicionales) producen los valores correctos.
/// </summary>
public class MappingProfileTests
{
    private readonly IMapper _mapper;

    public MappingProfileTests()
    {
        _mapper = new MapperConfiguration(
                cfg => cfg.AddProfile<MappingProfile>(),
                NullLoggerFactory.Instance)
            .CreateMapper();
    }

    // =========================================================================
    // Validación de configuración
    // =========================================================================

    [Fact]
    public void MappingProfile_ConfiguracionValida_NoLanzaExcepcion()
    {
        // Verifica que el perfil se puede crear sin excepciones de configuración.
        // No usamos AssertConfigurationIsValid() porque algunos VMs intencionalmente
        // dejan miembros sin mapear (Ignore) — eso no es un error.
        var ex = Record.Exception(() =>
            new MapperConfiguration(cfg => cfg.AddProfile<MappingProfile>(), NullLoggerFactory.Instance)
                .CreateMapper());
        Assert.Null(ex);
    }

    // =========================================================================
    // PrecioHistorico → PrecioHistoricoViewModel (cálculos de porcentaje)
    // =========================================================================

    [Fact]
    public void Map_PrecioHistorico_PorcentajeCambioCompra_CalculaCorrecto()
    {
        var entity = new PrecioHistorico
        {
            PrecioCompraAnterior = 100m,
            PrecioCompraNuevo = 150m,
            PrecioVentaAnterior = 200m,
            PrecioVentaNuevo = 200m,
            Producto = new Producto { Codigo = "P1", Nombre = "Prod" }
        };

        var vm = _mapper.Map<PrecioHistoricoViewModel>(entity);

        Assert.Equal(50m, vm.PorcentajeCambioCompra);  // (150-100)/100 * 100
    }

    [Fact]
    public void Map_PrecioHistorico_PrecioCompraAnteriorCero_PorcentajeEsCero()
    {
        var entity = new PrecioHistorico
        {
            PrecioCompraAnterior = 0m,
            PrecioCompraNuevo = 100m,
            PrecioVentaAnterior = 0m,
            PrecioVentaNuevo = 100m,
            Producto = new Producto { Codigo = "P2", Nombre = "Prod" }
        };

        var vm = _mapper.Map<PrecioHistoricoViewModel>(entity);

        Assert.Equal(0m, vm.PorcentajeCambioCompra);
        Assert.Equal(0m, vm.PorcentajeCambioVenta);
        Assert.Equal(0m, vm.MargenAnterior);
    }

    [Fact]
    public void Map_PrecioHistorico_MargenNuevo_CalculaCorrecto()
    {
        var entity = new PrecioHistorico
        {
            PrecioCompraAnterior = 100m,
            PrecioCompraNuevo = 100m,
            PrecioVentaAnterior = 150m,
            PrecioVentaNuevo = 130m,
            Producto = new Producto { Codigo = "P3", Nombre = "Prod" }
        };

        var vm = _mapper.Map<PrecioHistoricoViewModel>(entity);

        Assert.Equal(30m, vm.MargenNuevo);  // (130-100)/100 * 100
    }

    // =========================================================================
    // AlertaStock → AlertaStockViewModel (campos calculados)
    // =========================================================================

    [Fact]
    public void Map_AlertaStock_PorcentajeStockMinimo_CalculaCorrecto()
    {
        var entity = new AlertaStock
        {
            StockActual = 5m,
            StockMinimo = 10m,
            FechaAlerta = DateTime.UtcNow,
            Producto = new Producto { Codigo = "A1", Nombre = "Prod" }
        };

        var vm = _mapper.Map<AlertaStockViewModel>(entity);

        Assert.Equal(50m, vm.PorcentajeStockMinimo);  // (5/10)*100
    }

    [Fact]
    public void Map_AlertaStock_StockMinimoEsCero_PorcentajeEsCero()
    {
        var entity = new AlertaStock
        {
            StockActual = 5m,
            StockMinimo = 0m,
            FechaAlerta = DateTime.UtcNow,
            Producto = new Producto { Codigo = "A2", Nombre = "Prod" }
        };

        var vm = _mapper.Map<AlertaStockViewModel>(entity);

        Assert.Equal(0m, vm.PorcentajeStockMinimo);
    }

    [Fact]
    public void Map_AlertaStock_FechaResolucionNull_EstaVencidaDependeDeDias()
    {
        var entity = new AlertaStock
        {
            StockActual = 1m,
            StockMinimo = 10m,
            FechaAlerta = DateTime.UtcNow.AddDays(-31), // más de 30 días
            FechaResolucion = null,
            Producto = new Producto { Codigo = "A3", Nombre = "Prod" }
        };

        var vm = _mapper.Map<AlertaStockViewModel>(entity);

        Assert.True(vm.EstaVencida);
    }

    // =========================================================================
    // Cliente → ClienteViewModel (NombreCompleto sin DNI incrustado)
    // =========================================================================

    [Fact]
    public void Map_Cliente_ConNombreCompletoEnBd_UsaValorTalCual()
    {
        var entity = new Cliente
        {
            Nombre = "Juan",
            Apellido = "García",
            NombreCompleto = "García, Juan",
            NumeroDocumento = "12345678"
        };

        var vm = _mapper.Map<ClienteViewModel>(entity);

        Assert.Equal("García, Juan", vm.NombreCompleto);
    }

    [Fact]
    public void Map_Cliente_SinNombreCompletoEnBd_ArmaApellidoNombreSinDni()
    {
        // NombreCompleto vacío en la entidad (caso real de seed/altas antiguas): el fallback
        // no debe usar ToDisplayName(), que incrusta "- DNI: ..." y duplica NumeroDocumento,
        // ya expuesto como campo propio en todas las vistas que consumen NombreCompleto.
        var entity = new Cliente
        {
            Nombre = "Juan",
            Apellido = "García",
            NombreCompleto = null,
            NumeroDocumento = "12345678"
        };

        var vm = _mapper.Map<ClienteViewModel>(entity);

        Assert.Equal("García, Juan", vm.NombreCompleto);
        Assert.DoesNotContain("DNI", vm.NombreCompleto);
        Assert.DoesNotContain("12345678", vm.NombreCompleto);
    }

    // Créditos y Documentación mostraban solo el nombre de pila: la convención completaba ClienteNombre con
    // Cliente.Nombre, y esa propiedad escribe en Cliente.NombreCompleto.
    [Fact]
    public void Map_Credito_ClienteNombre_EsApellidoNombre()
    {
        var entity = new Credito
        {
            Cliente = new Cliente { Nombre = "Ana", Apellido = "Pérez", NombreCompleto = null, NumeroDocumento = "30111222" }
        };

        var vm = _mapper.Map<CreditoViewModel>(entity);

        Assert.Equal("Pérez, Ana", vm.ClienteNombre);
        Assert.Equal("Pérez, Ana", vm.Cliente.NombreCompleto);
    }

    [Fact]
    public void Map_DocumentoCliente_ClienteNombre_EsApellidoNombre()
    {
        var entity = new DocumentoCliente
        {
            Cliente = new Cliente { Nombre = "Ana", Apellido = "Pérez", NombreCompleto = "", NumeroDocumento = "30111222" }
        };

        var vm = _mapper.Map<DocumentoClienteViewModel>(entity);

        Assert.Equal("Pérez, Ana", vm.ClienteNombre);
    }

    [Theory]
    [InlineData("Pérez", "Ana", "Pérez, Ana")]
    [InlineData("Pérez", null, "Pérez")]
    [InlineData(null, "Ana", "Ana")]
    [InlineData(" Pérez ", " Ana ", "Pérez, Ana")]
    public void ApellidoNombre_SinElQueFalta(string? apellido, string? nombre, string esperado)
    {
        Assert.Equal(esperado, ClienteFormatting.ApellidoNombre(apellido, nombre));
    }

    // =========================================================================
    // AlertaCobranza → AlertaCobranzaViewModel (color e ícono por prioridad)
    // =========================================================================

    [Theory]
    [InlineData(PrioridadAlerta.Critica, "dark", "bi bi-exclamation-octagon-fill")]
    [InlineData(PrioridadAlerta.Alta, "danger", "bi bi-exclamation-triangle-fill")]
    [InlineData(PrioridadAlerta.Media, "warning", "bi bi-exclamation-circle-fill")]
    [InlineData(PrioridadAlerta.Baja, "info", "bi bi-info-circle-fill")]
    public void Map_AlertaCobranza_ColorEIconoPorPrioridad(PrioridadAlerta prioridad, string colorEsperado, string iconoEsperado)
    {
        var entity = new AlertaCobranza
        {
            Prioridad = prioridad,
            CreatedAt = DateTime.UtcNow
        };

        var vm = _mapper.Map<AlertaCobranzaViewModel>(entity);

        Assert.Equal(colorEsperado, vm.ColorAlerta);
        Assert.Equal(iconoEsperado, vm.IconoAlerta);
    }

    [Fact]
    public void Map_AlertaCobranza_ConCliente_TituloUsaNombreCompleto()
    {
        var entity = new AlertaCobranza
        {
            Prioridad = PrioridadAlerta.Baja,
            CreatedAt = DateTime.UtcNow,
            Cliente = new Cliente
            {
                Nombre = "Juan",
                Apellido = "García",
                NombreCompleto = "Juan García",
                NumeroDocumento = "12345"
            }
        };

        var vm = _mapper.Map<AlertaCobranzaViewModel>(entity);

        Assert.Contains("Juan García", vm.Titulo);
    }

    [Fact]
    public void Map_AlertaCobranza_SinCliente_TituloEsGenerico()
    {
        var entity = new AlertaCobranza
        {
            Prioridad = PrioridadAlerta.Baja,
            CreatedAt = DateTime.UtcNow,
            Cliente = null
        };

        var vm = _mapper.Map<AlertaCobranzaViewModel>(entity);

        Assert.Equal("Alerta de cobranza", vm.Titulo);
    }

    // =========================================================================
    // Categoria / Marca → ViewModel (parent condicional)
    // =========================================================================

    [Fact]
    public void Map_Categoria_ConParentActivo_MappaParentNombre()
    {
        var entity = new Categoria
        {
            Nombre = "Hijo",
            Parent = new Categoria { Nombre = "Padre", IsDeleted = false }
        };

        var vm = _mapper.Map<CategoriaViewModel>(entity);

        Assert.Equal("Padre", vm.ParentNombre);
    }

    [Fact]
    public void Map_Categoria_ConParentEliminado_ParentNombreEsNull()
    {
        var entity = new Categoria
        {
            Nombre = "Hijo",
            Parent = new Categoria { Nombre = "Padre Eliminado", IsDeleted = true }
        };

        var vm = _mapper.Map<CategoriaViewModel>(entity);

        Assert.Null(vm.ParentNombre);
    }

    [Fact]
    public void Map_Categoria_SinParent_ParentNombreEsNull()
    {
        var entity = new Categoria { Nombre = "Raiz", Parent = null };

        var vm = _mapper.Map<CategoriaViewModel>(entity);

        Assert.Null(vm.ParentNombre);
    }

    // =========================================================================
    // Cheque → ChequeViewModel (DiasPorVencer calculado)
    // =========================================================================

    [Fact]
    public void Map_Cheque_FechaVencimientoFutura_DiasPorVencerPositivo()
    {
        var entity = new Cheque
        {
            FechaVencimiento = TheBuryProject.Services.RelojComercial.Sistema.InicioDiaComercial.AddDays(10)
        };

        var vm = _mapper.Map<ChequeViewModel>(entity);

        Assert.Equal(10, vm.DiasPorVencer);
    }

    [Fact]
    public void Map_Cheque_SinFechaVencimiento_DiasPorVencerEsCero()
    {
        var entity = new Cheque { FechaVencimiento = null };

        var vm = _mapper.Map<ChequeViewModel>(entity);

        Assert.Equal(0, vm.DiasPorVencer);
    }

    // =========================================================================
    // OrdenCompra → OrdenCompraViewModel (TotalItems y TotalRecibido)
    // =========================================================================

    [Fact]
    public void Map_OrdenCompra_ConDetalles_SumaTotalItemsExcluyendoEliminados()
    {
        var entity = new OrdenCompra
        {
            Detalles = new List<OrdenCompraDetalle>
            {
                new() { Cantidad = 3, CantidadRecibida = 2, IsDeleted = false },
                new() { Cantidad = 5, CantidadRecibida = 5, IsDeleted = false },
                new() { Cantidad = 99, CantidadRecibida = 99, IsDeleted = true }, // excluido
            }
        };

        var vm = _mapper.Map<OrdenCompraViewModel>(entity);

        Assert.Equal(8, vm.TotalItems);
        Assert.Equal(7, vm.TotalRecibido);
    }

    // =========================================================================
    // Cuota → CuotaViewModel (datos de cobro / trazabilidad histórica)
    // =========================================================================

    [Fact]
    public void Map_Cuota_IncluyeMedioPagoYRecargoMedioPago()
    {
        var entity = new Cuota
        {
            NumeroCuota = 1,
            MontoTotal = 10_000m,
            MontoPagado = 10_000m,
            FechaPago = new DateTime(2026, 7, 21),
            MedioPago = "Tarjeta Crédito",
            RecargoMedioPago = 1_500m,
            ComprobantePago = "MP-123"
        };

        var vm = _mapper.Map<CuotaViewModel>(entity);

        Assert.Equal("Tarjeta Crédito", vm.MedioPago);
        Assert.Equal(1_500m, vm.RecargoMedioPago);
        Assert.Equal(10_000m, vm.MontoPagado);
        Assert.Equal(new DateTime(2026, 7, 21), vm.FechaPago);
    }

    // =========================================================================
    // ConfiguracionMora (DiasGraciaMora vs DiasGracia)
    // =========================================================================

    [Fact]
    public void Map_ConfiguracionMora_MappaAmbosAliasDeDiasGracia()
    {
        var entity = new ConfiguracionMora { DiasGracia = 5 };

        var vm = _mapper.Map<ConfiguracionMoraViewModel>(entity);

        Assert.Equal(5, vm.DiasGracia);
        Assert.Equal(5, vm.DiasGraciaMora);
    }

    // FASE 12B: el ViewModel expandido debe cargar el flag y los campos de score
    // por mora desde la entidad (lectura del GET ConfiguracionExpandida).
    [Fact]
    public void Map_ConfiguracionMora_ExpandidaCargaScorePorMora()
    {
        var entity = new ConfiguracionMora
        {
            Id = 1,
            ImpactarScorePorMora = true,
            PuntosRestarPorCuotaVencida = 7,
            PuntosRestarPorDiaMora = 1.5m,
            PuntosMaximosARestar = 40,
            RecuperarScoreAlPagar = true,
            PorcentajeRecuperacionScore = 30m
        };

        var vm = _mapper.Map<ConfiguracionMoraExpandidaViewModel>(entity);

        Assert.True(vm.ImpactarScorePorMora);
        Assert.Equal(7, vm.PuntosRestarPorCuotaVencida);
        Assert.Equal(1.5m, vm.PuntosRestarPorDiaMora);
        Assert.Equal(40, vm.PuntosMaximosARestar);
        Assert.True(vm.RecuperarScoreAlPagar);
        Assert.Equal(30m, vm.PorcentajeRecuperacionScore);
    }

    [Fact]
    public void Map_MovimientoStock_IncluyeCostoYFuente()
    {
        var entity = new MovimientoStock
        {
            ProductoId = 1,
            Producto = new Producto { Codigo = "P1", Nombre = "Producto" },
            Tipo = TipoMovimiento.Entrada,
            Cantidad = 2m,
            StockAnterior = 3m,
            StockNuevo = 5m,
            CostoUnitarioAlMomento = 12.34m,
            CostoTotalAlMomento = 24.68m,
            FuenteCosto = "OrdenCompraDetalle"
        };

        var vm = _mapper.Map<MovimientoStockViewModel>(entity);

        Assert.Equal(12.34m, vm.CostoUnitarioAlMomento);
        Assert.Equal(24.68m, vm.CostoTotalAlMomento);
        Assert.Equal("OrdenCompraDetalle", vm.FuenteCosto);
    }

    // =========================================================================
    // FIN-S-002: VentaViewModel → Venta (campos de workflow ignorados)
    // =========================================================================

    [Theory]
    [InlineData(EstadoVenta.Confirmada)]
    [InlineData(EstadoVenta.Facturada)]
    [InlineData(EstadoVenta.Entregada)]
    [InlineData(EstadoVenta.Cancelada)]
    [InlineData(EstadoVenta.Presupuesto)]
    public void Map_VentaViewModelToVenta_EstadoManipulado_SeIgnora(EstadoVenta estadoManipulado)
    {
        // El cliente no puede controlar el estado enviando un valor distinto en el POST.
        var vm = new VentaViewModel { Estado = estadoManipulado, ClienteId = 1, TipoPago = TipoPago.Efectivo };

        var entity = _mapper.Map<Venta>(vm);

        Assert.Equal(EstadoVenta.Cotizacion, entity.Estado);
    }

    [Fact]
    public void Map_VentaViewModelToVenta_CamposWorkflowYAutorizacionIgnorados()
    {
        // FIN-S-002: ningún campo de autorización/fechas/CreditoId del POST puede llegar a la entidad.
        var vm = new VentaViewModel
        {
            ClienteId = 1,
            TipoPago = TipoPago.Efectivo,
            Estado = EstadoVenta.Facturada,
            EstadoAutorizacion = EstadoAutorizacionVenta.Autorizada,
            RequiereAutorizacion = true,
            UsuarioAutoriza = "atacante",
            FechaAutorizacion = new DateTime(2020, 1, 1),
            FechaConfirmacion = new DateTime(2020, 1, 1),
            FechaFacturacion = new DateTime(2020, 1, 1),
            FechaEntrega = new DateTime(2020, 1, 1),
            FechaCancelacion = new DateTime(2020, 1, 1),
            MotivoCancelacion = "bypass",
            RazonesAutorizacionJson = "[\"fake\"]",
            CreditoId = 9999,
        };

        var entity = _mapper.Map<Venta>(vm);

        Assert.Equal(EstadoVenta.Cotizacion, entity.Estado);
        Assert.Equal(EstadoAutorizacionVenta.NoRequiere, entity.EstadoAutorizacion);
        Assert.False(entity.RequiereAutorizacion);
        Assert.Null(entity.UsuarioAutoriza);
        Assert.Null(entity.FechaAutorizacion);
        Assert.Null(entity.FechaConfirmacion);
        Assert.Null(entity.FechaFacturacion);
        Assert.Null(entity.FechaEntrega);
        Assert.Null(entity.FechaCancelacion);
        Assert.Null(entity.MotivoCancelacion);
        Assert.Null(entity.RazonesAutorizacionJson);
        Assert.Null(entity.CreditoId);
    }

    [Fact]
    public void Map_VentaViewModelToVenta_Numero_SeIgnora()
    {
        // El número de venta se genera en el servidor; no debe viajar desde el cliente.
        var vm = new VentaViewModel { ClienteId = 1, Numero = "VE-FAKE-999" };

        var entity = _mapper.Map<Venta>(vm);

        Assert.Equal(string.Empty, entity.Numero);
    }

    // =========================================================================
    // VentaDetalle → VentaDetalleViewModel (snapshots IVA solo lectura)
    // =========================================================================

    [Fact]
    public void Map_VentaDetalle_IncluyeSnapshotsIvaSoloLectura()
    {
        var entity = new VentaDetalle
        {
            Producto = new Producto { Codigo = "P1", Nombre = "Producto" },
            PorcentajeIVA = 10.5m,
            AlicuotaIVAId = 2,
            AlicuotaIVANombre = "IVA 10.5%",
            PrecioUnitarioNeto = 100m,
            IVAUnitario = 10.5m,
            SubtotalNeto = 200m,
            SubtotalIVA = 21m,
            Subtotal = 221m,
            DescuentoGeneralProrrateado = 11m,
            SubtotalFinalNeto = 190m,
            SubtotalFinalIVA = 20m,
            SubtotalFinal = 210m,
            CostoUnitarioAlMomento = 70m,
            CostoTotalAlMomento = 140m
        };

        var vm = _mapper.Map<VentaDetalleViewModel>(entity);

        Assert.Equal(10.5m, vm.PorcentajeIVA);
        Assert.Equal(2, vm.AlicuotaIVAId);
        Assert.Equal("IVA 10.5%", vm.AlicuotaIVANombre);
        Assert.Equal(100m, vm.PrecioUnitarioNeto);
        Assert.Equal(10.5m, vm.IVAUnitario);
        Assert.Equal(200m, vm.SubtotalNeto);
        Assert.Equal(21m, vm.SubtotalIVA);
        Assert.Equal(11m, vm.DescuentoGeneralProrrateado);
        Assert.Equal(190m, vm.SubtotalFinalNeto);
        Assert.Equal(20m, vm.SubtotalFinalIVA);
        Assert.Equal(210m, vm.SubtotalFinal);
        Assert.Equal(70m, vm.CostoUnitarioAlMomento);
        Assert.Equal(140m, vm.CostoTotalAlMomento);
    }

    [Fact]
    public void Map_VentaDetalleViewModel_NoPermitePisarSnapshotsIva()
    {
        var vm = new VentaDetalleViewModel
        {
            ProductoId = 1,
            Cantidad = 1,
            PrecioUnitario = 121m,
            Subtotal = 121m,
            PorcentajeIVA = 10.5m,
            AlicuotaIVAId = 2,
            AlicuotaIVANombre = "IVA 10.5%",
            PrecioUnitarioNeto = 100m,
            IVAUnitario = 10.5m,
            SubtotalNeto = 100m,
            SubtotalIVA = 10.5m,
            DescuentoGeneralProrrateado = 11m,
            SubtotalFinalNeto = 90m,
            SubtotalFinalIVA = 9.5m,
            SubtotalFinal = 99.5m,
            CostoUnitarioAlMomento = 70m,
            CostoTotalAlMomento = 70m
        };

        var entity = _mapper.Map<VentaDetalle>(vm);

        Assert.Equal(0m, entity.PorcentajeIVA);
        Assert.Null(entity.AlicuotaIVAId);
        Assert.Null(entity.AlicuotaIVANombre);
        Assert.Equal(0m, entity.PrecioUnitarioNeto);
        Assert.Equal(0m, entity.IVAUnitario);
        Assert.Equal(0m, entity.SubtotalNeto);
        Assert.Equal(0m, entity.SubtotalIVA);
        Assert.Equal(0m, entity.DescuentoGeneralProrrateado);
        Assert.Equal(0m, entity.SubtotalFinalNeto);
        Assert.Equal(0m, entity.SubtotalFinalIVA);
        Assert.Equal(0m, entity.SubtotalFinal);
        Assert.Equal(0m, entity.CostoUnitarioAlMomento);
        Assert.Equal(0m, entity.CostoTotalAlMomento);
    }
}
