using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;

namespace TheBuryProject.Tests.Integration;

public sealed partial class CotizacionServicePersistenceTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly AppDbContext _context;
    private readonly StubCotizacionPagoCalculator _calculator;
    private readonly CotizacionService _service;
    private readonly Producto _producto;
    private readonly Cliente _cliente;

    public CotizacionServicePersistenceTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;

        _context = new AppDbContext(options);
        _context.Database.EnsureCreated();

        var categoria = new Categoria { Codigo = "CAT-COT", Nombre = "Categoria cotizacion" };
        var marca = new Marca { Codigo = "MAR-COT", Nombre = "Marca cotizacion" };
        _context.Categorias.Add(categoria);
        _context.Marcas.Add(marca);
        _context.SaveChanges();

        _producto = new Producto
        {
            Codigo = "P-COT",
            Nombre = "Producto cotizado",
            CategoriaId = categoria.Id,
            MarcaId = marca.Id,
            PrecioCompra = 50m,
            PrecioVenta = 100m,
            StockActual = 10m,
            StockMinimo = 1m,
            Activo = true
        };

        _cliente = new Cliente
        {
            TipoDocumento = "DNI",
            NumeroDocumento = "123",
            Apellido = "Cliente",
            Nombre = "Cotizacion",
            Telefono = "111",
            Domicilio = "Calle 1"
        };

        _context.Productos.Add(_producto);
        _context.Clientes.Add(_cliente);
        _context.SaveChanges();

        _calculator = new StubCotizacionPagoCalculator(_producto.Id);
        _service = new CotizacionService(_context, _calculator, PermisosCurrentUserService.ConDescuentos(), NullLogger<CotizacionService>.Instance);
    }

    [Fact]
    public async Task Cotizacion_PersisteConDetallesYOpciones()
    {
        var resultado = await _service.CrearAsync(Request(clienteId: _cliente.Id), "carlos");

        var entity = await _context.Cotizaciones
            .Include(c => c.Detalles)
            .Include(c => c.OpcionesPago)
            .SingleAsync(c => c.Id == resultado.Id);

        Assert.Equal(EstadoCotizacion.Emitida, entity.Estado);
        Assert.Single(entity.Detalles);
        Assert.Equal("P-COT", entity.Detalles.Single().CodigoProductoSnapshot);
        Assert.Contains(entity.OpcionesPago, p => p.Seleccionado);
        Assert.Equal(1, _calculator.CallCount);
    }

    [Fact]
    public async Task Cotizacion_ClienteNullablePermitido()
    {
        var resultado = await _service.CrearAsync(Request(clienteId: null), "carlos");

        Assert.Null(resultado.ClienteId);
        Assert.Equal("Mostrador", resultado.NombreClienteLibre);
    }

    [Fact]
    public async Task CrearCotizacion_ContactoLibre_PersisteDniNormalizadoSinCrearCliente()
    {
        var baseRequest = Request(clienteId: null);
        var clientesAntes = await _context.Clientes.CountAsync();
        var resultado = await _service.CrearAsync(new CotizacionCrearRequest
        {
            Simulacion = baseRequest.Simulacion, OpcionSeleccionada = baseRequest.OpcionSeleccionada,
            NombreClienteLibre = "Ana Libre", DniClienteLibre = "30.111.222", TelefonoClienteLibre = "1122334455"
        }, "carlos");
        _context.ChangeTracker.Clear();
        var guardada = await _service.ObtenerAsync(resultado.Id);
        Assert.Equal("30111222", guardada!.DniClienteLibre);
        Assert.Equal("Ana Libre", guardada.NombreClienteLibre);
        Assert.Equal("1122334455", guardada.TelefonoClienteLibre);
        Assert.Null(guardada.ClienteId);
        Assert.Equal(clientesAntes, await _context.Clientes.CountAsync());
    }

    [Fact]
    public async Task CrearCotizacion_ContactoLibreConPasaporte_PersisteTipoYNumeroNormalizado()
    {
        var baseRequest = Request(clienteId: null);
        var resultado = await _service.CrearAsync(new CotizacionCrearRequest
        {
            Simulacion = baseRequest.Simulacion, OpcionSeleccionada = baseRequest.OpcionSeleccionada,
            NombreClienteLibre = "John Smith", TipoDocumentoClienteLibre = "pasaporte", DniClienteLibre = "aaa 123456",
            TelefonoClienteLibre = "1122334455"
        }, "carlos");
        _context.ChangeTracker.Clear();
        var guardada = await _service.ObtenerAsync(resultado.Id);
        Assert.Equal("AAA123456", guardada!.DniClienteLibre);
        Assert.Equal("PASAPORTE", guardada.TipoDocumentoClienteLibre);
    }

    [Theory]
    [InlineData(null, "123")]              // sin tipo = DNI: 7 u 8 números
    [InlineData("DNI", "AAA123456")]
    [InlineData("PASAPORTE", "A1")]
    [InlineData("CUIT", "20123456780")]    // verificador incorrecto
    [InlineData("XYZ", "123456")]
    public async Task CrearCotizacion_ContactoLibre_DocumentoFueraDeRegla_SeRechaza(string? tipo, string numero)
    {
        var baseRequest = Request(clienteId: null);
        var antes = await _context.Cotizaciones.CountAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CrearAsync(new CotizacionCrearRequest
        {
            Simulacion = baseRequest.Simulacion, OpcionSeleccionada = baseRequest.OpcionSeleccionada,
            NombreClienteLibre = "Ana", TipoDocumentoClienteLibre = tipo, DniClienteLibre = numero, TelefonoClienteLibre = "1122334455"
        }, "carlos"));
        Assert.Equal(antes, await _context.Cotizaciones.CountAsync());
    }

    [Fact]
    public async Task CrearCotizacion_ConClienteRegistrado_DescartaElDocumentoAMedioEscribirDelContactoLibre()
    {
        // Revisión: el vendedor empezó a escribir el documento del contacto sin registrar y después eligió un cliente.
        var baseRequest = Request(clienteId: _cliente.Id);
        var resultado = await _service.CrearAsync(new CotizacionCrearRequest
        {
            Simulacion = baseRequest.Simulacion, OpcionSeleccionada = baseRequest.OpcionSeleccionada,
            TipoDocumentoClienteLibre = "PASAPORTE", DniClienteLibre = "30"
        }, "carlos");
        _context.ChangeTracker.Clear();
        var guardada = await _service.ObtenerAsync(resultado.Id);
        Assert.Equal(_cliente.Id, guardada!.ClienteId);
        Assert.Null(guardada.DniClienteLibre);
        Assert.Null(guardada.TipoDocumentoClienteLibre);
    }

    [Fact]
    public async Task CrearCotizacion_ContactoLibreConDni_NoGuardaTipo()
    {
        // Un DNI se guarda sin tipo, como siempre: así la huella de la venta no cambia para lo existente.
        var baseRequest = Request(clienteId: null);
        var resultado = await _service.CrearAsync(new CotizacionCrearRequest
        {
            Simulacion = baseRequest.Simulacion, OpcionSeleccionada = baseRequest.OpcionSeleccionada,
            NombreClienteLibre = "Ana", TipoDocumentoClienteLibre = "DNI", DniClienteLibre = "30111222", TelefonoClienteLibre = "1122334455"
        }, "carlos");
        _context.ChangeTracker.Clear();
        Assert.Null((await _service.ObtenerAsync(resultado.Id))!.TipoDocumentoClienteLibre);
    }

    [Fact]
    public async Task Cotizacion_NumeroUnico()
    {
        _context.Cotizaciones.Add(new Cotizacion
        {
            Numero = "COT-DUP",
            Fecha = DateTime.UtcNow,
            Estado = EstadoCotizacion.Emitida
        });
        _context.Cotizaciones.Add(new Cotizacion
        {
            Numero = "COT-DUP",
            Fecha = DateTime.UtcNow,
            Estado = EstadoCotizacion.Emitida
        });

        await Assert.ThrowsAsync<DbUpdateException>(() => _context.SaveChangesAsync());
    }

    [Fact]
    public async Task CrearCotizacion_RecalculaYGuardaSnapshot()
    {
        var resultado = await _service.CrearAsync(Request(clienteId: _cliente.Id), "carlos");

        Assert.Equal(100m, resultado.Subtotal);
        Assert.Equal(100m, resultado.TotalBase);
        Assert.Equal(110m, resultado.TotalSeleccionado);
        Assert.Equal("Producto cotizado", resultado.Detalles.Single().NombreProductoSnapshot);
        Assert.Equal(1, _calculator.CallCount);
    }

    [Fact]
    public async Task CrearCotizacion_ConCreditoPersonalSeleccionado_PersisteAnticipoComoIntencion()
    {
        var calculator = new StubCotizacionPagoCalculatorCreditoPersonal(_producto.Id, anticipo: 20m);
        var service = new CotizacionService(_context, calculator, PermisosCurrentUserService.ConDescuentos(), NullLogger<CotizacionService>.Instance);
        var request = new CotizacionCrearRequest
        {
            Simulacion = new CotizacionSimulacionRequest
            {
                ClienteId = _cliente.Id,
                Anticipo = 20m,
                Productos = { new CotizacionProductoRequest { ProductoId = _producto.Id, Cantidad = 1 } }
            },
            OpcionSeleccionada = new CotizacionOpcionPagoSeleccionadaRequest
            {
                MedioPago = CotizacionMedioPagoTipo.CreditoPersonal,
                Plan = "3 cuota(s)",
                CantidadCuotas = 3
            }
        };

        var resultado = await service.CrearAsync(request, "carlos");

        Assert.Equal(20m, resultado.Anticipo);
        var entity = await _context.Cotizaciones.SingleAsync(c => c.Id == resultado.Id);
        Assert.Equal(20m, entity.Anticipo);
    }

    [Fact]
    public async Task CrearCotizacion_SinCreditoPersonalSeleccionado_AnticipoQuedaEnCero()
    {
        // El anticipo solo tiene sentido para Credito personal: si se selecciona otro medio
        // (Efectivo en el stub por defecto), no debe persistirse ningun valor.
        var resultado = await _service.CrearAsync(Request(clienteId: _cliente.Id), "carlos");

        Assert.Equal(0m, resultado.Anticipo);
    }

    // VENTA-SERVICIOS-01: el envío se fija por tipo contra la tabla global y entra en el total base y
    // en el de cada opción (el recargo del plan lo alcanza); no se suma aparte.
    [Fact]
    public async Task CrearCotizacion_ConEnvio_PersisteTipoEImporteDentroDelTotal()
    {
        var baseRequest = Request(_cliente.Id);
        var request = new CotizacionCrearRequest
        {
            Simulacion = new CotizacionSimulacionRequest
            {
                Productos = baseRequest.Simulacion.Productos,
                ClienteId = baseRequest.Simulacion.ClienteId,
                TipoEnvio = TipoServicioVenta.EnvioCiudad
            },
            OpcionSeleccionada = baseRequest.OpcionSeleccionada,
            TieneEnvio = true
        };

        var resultado = await _service.CrearAsync(request, "carlos");

        Assert.True(resultado.TieneEnvio);
        Assert.Equal(TipoServicioVenta.EnvioCiudad, resultado.TipoEnvio);
        Assert.Equal(1000m, resultado.ImporteEnvio);
        Assert.True(resultado.EnvioIncluidoEnTotal);
        Assert.Equal(1100m, resultado.TotalBase);          // 100 + 1000
        Assert.Equal(1210m, resultado.TotalSeleccionado);  // el recargo (10%) alcanza al envío
        Assert.Equal(1210m, resultado.TotalACobrar);       // no se vuelve a sumar el envío

        var entity = await _context.Cotizaciones.AsNoTracking().SingleAsync(c => c.Id == resultado.Id);
        Assert.Equal(1000m, entity.CostoEnvio);
        Assert.Equal(TipoServicioVenta.EnvioCiudad, entity.TipoEnvio);
        Assert.True(entity.EnvioIncluidoEnTotal);
    }

    [Fact]
    public async Task CrearCotizacion_ConArmados_PersisteSnapshotPorLineaYSuma()
    {
        var baseRequest = Request(_cliente.Id);
        var request = new CotizacionCrearRequest
        {
            Simulacion = new CotizacionSimulacionRequest
            {
                Productos = baseRequest.Simulacion.Productos
                    .Select(p => new CotizacionProductoRequest
                    {
                        ProductoId = p.ProductoId,
                        Cantidad = p.Cantidad,
                        TipoArmado = TipoServicioVenta.Armado3
                    }).ToList(),
                ClienteId = baseRequest.Simulacion.ClienteId
            },
            OpcionSeleccionada = baseRequest.OpcionSeleccionada
        };

        var resultado = await _service.CrearAsync(request, "carlos");

        Assert.Equal(50m, resultado.ImporteArmados);   // el stub fija Armado N.º 3 = 50 por unidad
        Assert.Equal(150m, resultado.TotalBase);
        var detalle = resultado.Detalles.Single();
        Assert.Equal(TipoServicioVenta.Armado3, detalle.TipoArmado);
        Assert.Equal(50m, detalle.ArmadoSubtotal);
    }

    [Fact]
    public async Task CrearCotizacion_ConEnvioSinTipo_Rechaza()
    {
        var baseRequest = Request(_cliente.Id);
        var request = new CotizacionCrearRequest
        {
            Simulacion = baseRequest.Simulacion,
            OpcionSeleccionada = baseRequest.OpcionSeleccionada,
            TieneEnvio = true
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CrearAsync(request, "carlos"));
    }

    [Fact]
    public async Task CrearCotizacion_TipoEnvioSinTildarEnvio_Rechaza()
    {
        var baseRequest = Request(_cliente.Id);
        var request = new CotizacionCrearRequest
        {
            Simulacion = new CotizacionSimulacionRequest
            {
                Productos = baseRequest.Simulacion.Productos,
                ClienteId = baseRequest.Simulacion.ClienteId,
                TipoEnvio = TipoServicioVenta.EnvioRural
            },
            OpcionSeleccionada = baseRequest.OpcionSeleccionada,
            TieneEnvio = false
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CrearAsync(request, "carlos"));
    }

    [Fact]
    public async Task CrearCotizacion_NoCreaVentaNiTocaStockCaja()
    {
        var stockAntes = _producto.StockActual;

        await _service.CrearAsync(Request(clienteId: _cliente.Id), "carlos");

        Assert.Equal(0, await _context.Ventas.CountAsync());
        Assert.Equal(0, await _context.MovimientosCaja.CountAsync());
        Assert.Equal(0, await _context.MovimientosStock.CountAsync());
        Assert.Equal(stockAntes, await _context.Productos.Where(p => p.Id == _producto.Id).Select(p => p.StockActual).SingleAsync());
    }

    [Fact]
    public async Task ObtenerCotizacion_DevuelveDetalleCompleto()
    {
        var creada = await _service.CrearAsync(Request(clienteId: _cliente.Id), "carlos");

        var detalle = await _service.ObtenerAsync(creada.Id);

        Assert.NotNull(detalle);
        Assert.Single(detalle.Detalles);
        Assert.NotEmpty(detalle.OpcionesPago);
        Assert.Equal("Cliente, Cotizacion", detalle.ClienteNombre);
    }

    [Fact]
    public async Task ListarCotizaciones_FiltraPorClienteYEstado()
    {
        await _service.CrearAsync(Request(clienteId: _cliente.Id), "carlos");
        await _service.CrearAsync(Request(clienteId: null), "carlos");

        var listado = await _service.ListarAsync(new CotizacionFiltros
        {
            ClienteId = _cliente.Id,
            Estado = EstadoCotizacion.Emitida
        });

        Assert.Single(listado.Items);
        Assert.Equal("Cliente, Cotizacion", listado.Items.Single().Cliente);
    }

    [Fact]
    public async Task ListarCotizaciones_FiltrosRapidos_UsanLaReglaDeVencimientoDeLaConversion()
    {
        var hoy = DateTime.UtcNow.AHoraComercial().Date;
        await SembrarListadoAsync(hoy);

        var todas = await _service.ListarAsync(new CotizacionFiltros { ConConteos = true });
        Assert.Equal(new ConteosCotizaciones(Todas: 8, Vigentes: 3, PorVencer: 1, Vencidas: 2, PasadasAVenta: 1, Canceladas: 1), todas.Conteos);

        async Task<string[]> En(VistaCotizaciones vista) =>
            (await _service.ListarAsync(new CotizacionFiltros { Vista = vista })).Items.Select(i => i.Numero).ToArray();
        Assert.Equal(["SIN-VENC", "LEJOS", "CERCA"], await En(VistaCotizaciones.Vigentes));
        Assert.Equal(["CERCA"], await En(VistaCotizaciones.PorVencer));
        Assert.Equal(["PASO", "VENCIDA"], await En(VistaCotizaciones.Vencidas)); // también la emitida que la corrida diaria no marcó
        Assert.Equal(["VENDIDA"], await En(VistaCotizaciones.PasadasAVenta));
        Assert.Equal(["CANCELADA"], await En(VistaCotizaciones.Canceladas));

        // Los contadores respetan la búsqueda y no cambian al elegir un filtro rápido.
        var buscada = await _service.ListarAsync(new CotizacionFiltros { Busqueda = "VENC", Vista = VistaCotizaciones.Vencidas, ConConteos = true });
        Assert.Equal(new ConteosCotizaciones(2, 1, 0, 1, 0, 0), buscada.Conteos);
        Assert.Equal(1, buscada.Total);
    }

    [Fact]
    public async Task ListarCotizaciones_SinParametros_MantieneElOrdenYNoCuenta_YOrdenaPorColumna()
    {
        var hoy = DateTime.UtcNow.AHoraComercial().Date;
        await SembrarListadoAsync(hoy);

        async Task<string[]> Orden(string? orden, bool descendente = false) =>
            (await _service.ListarAsync(new CotizacionFiltros { Orden = orden, Descendente = descendente })).Items.Select(i => i.Numero).ToArray();

        string[] masNuevas = ["SIN-VENC", "LEJOS", "CERCA", "PASO", "VENCIDA", "VENDIDA", "CANCELADA", "BORRADOR"];
        Assert.Null((await _service.ListarAsync(new CotizacionFiltros())).Conteos);
        Assert.Equal(masNuevas, await Orden(null));
        Assert.Equal(masNuevas, await Orden("Estado; DROP TABLE")); // lista cerrada: una clave que no existe no ordena
        Assert.Equal(masNuevas.Reverse(), await Orden("fecha"));
        Assert.Equal(["BORRADOR", "CANCELADA", "CERCA", "LEJOS", "PASO", "SIN-VENC", "VENCIDA", "VENDIDA"], await Orden("NUMERO"));
        Assert.Equal("PASO", (await Orden("total", descendente: true))[0]); // total elegido + envío que se cobra aparte
        Assert.Equal("CERCA", (await Orden("cliente", descendente: true))[0]);

        var porVencimiento = await Orden("vence");
        Assert.Equal(["VENCIDA", "PASO", "CERCA", "LEJOS"], porVencimiento[..4]); // las que no muestran fecha, al final
        Assert.Equal(["LEJOS", "CERCA", "PASO", "VENCIDA"], (await Orden("vence", descendente: true))[..4]);
    }

    [Fact]
    public async Task ListarCotizaciones_InformaElMismoTotalQueElDetalle()
    {
        await SembrarListadoAsync(DateTime.UtcNow.AHoraComercial().Date);

        var item = (await _service.ListarAsync(new CotizacionFiltros { Busqueda = "PASO" })).Items.Single();
        var detalle = await _service.ObtenerAsync(item.Id);

        Assert.Equal(1150m, item.TotalACobrar); // 1100 de la opción elegida + 50 de envío aparte
        Assert.Equal(detalle!.TotalACobrar, item.TotalACobrar);
    }

    private async Task SembrarListadoAsync(DateTime hoy)
    {
        var minutos = 0;
        Cotizacion Nueva(string numero, EstadoCotizacion estado, DateTime? vence, decimal total = 100m) => new()
        {
            Numero = numero, Estado = estado, FechaVencimiento = vence, Fecha = DateTime.UtcNow.AddMinutes(-minutos++),
            NombreClienteLibre = numero == "CERCA" ? "Zulema" : "Ana", Subtotal = total, TotalBase = total
        };
        Cotizacion[] filas =
        [
            Nueva("SIN-VENC", EstadoCotizacion.Emitida, null),
            Nueva("LEJOS", EstadoCotizacion.Emitida, hoy.AddDays(CotizacionEstadoUi.DiasPorVencer + 1)),
            Nueva("CERCA", EstadoCotizacion.Emitida, hoy.AddDays(CotizacionEstadoUi.DiasPorVencer)),
            Nueva("PASO", EstadoCotizacion.Emitida, hoy.AddDays(-1), 1000m),
            Nueva("VENCIDA", EstadoCotizacion.Vencida, hoy.AddDays(-9)),
            Nueva("VENDIDA", EstadoCotizacion.ConvertidaAVenta, hoy.AddDays(30)),
            Nueva("CANCELADA", EstadoCotizacion.Cancelada, hoy.AddDays(-30)),
            Nueva("BORRADOR", EstadoCotizacion.Borrador, null)
        ];
        var paso = filas.Single(c => c.Numero == "PASO");
        paso.TotalSeleccionado = 1100m;
        paso.TieneEnvio = true;
        paso.CostoEnvio = 50m;
        paso.EnvioIncluidoEnTotal = false;
        _context.Cotizaciones.AddRange(filas);
        await _context.SaveChangesAsync();
    }

    // ─── COTIZ-QA-2: persistencia de descuentos ──────────────────────────────

    [Fact]
    public async Task CrearCotizacion_ConDescuentoPorcentaje_PersistSnapshotEnDetalle()
    {
        var request = RequestConDescuento(descuentoPorcentaje: 10m, descuentoImporte: null);
        var resultado = await _service.CrearAsync(request, "kira");

        var entity = await _context.Cotizaciones
            .Include(c => c.Detalles)
            .SingleAsync(c => c.Id == resultado.Id);

        var detalle = entity.Detalles.Single();
        Assert.Equal(10m, detalle.DescuentoPorcentajeSnapshot);
        Assert.Null(detalle.DescuentoImporteSnapshot);
    }

    [Fact]
    public async Task CrearCotizacion_ConDescuentoImporte_PersistSnapshotEnDetalle()
    {
        var request = RequestConDescuento(descuentoPorcentaje: null, descuentoImporte: 5m);
        var resultado = await _service.CrearAsync(request, "kira");

        var entity = await _context.Cotizaciones
            .Include(c => c.Detalles)
            .SingleAsync(c => c.Id == resultado.Id);

        var detalle = entity.Detalles.Single();
        Assert.Null(detalle.DescuentoPorcentajeSnapshot);
        Assert.Equal(5m, detalle.DescuentoImporteSnapshot);
    }

    [Fact]
    public async Task CrearCotizacion_SinDescuento_SnapshotsNulos()
    {
        var resultado = await _service.CrearAsync(Request(clienteId: _cliente.Id), "kira");

        var entity = await _context.Cotizaciones
            .Include(c => c.Detalles)
            .SingleAsync(c => c.Id == resultado.Id);

        var detalle = entity.Detalles.Single();
        Assert.Null(detalle.DescuentoPorcentajeSnapshot);
        Assert.Null(detalle.DescuentoImporteSnapshot);
    }

    [Fact]
    public async Task CrearCotizacion_ConDescuentoGeneral_DescuentoTotalReflejaCalculatorResult()
    {
        // El DescuentoGeneralPorcentaje se procesa en el calculator.
        // El resultado se persiste en Cotizacion.DescuentoTotal.
        // No existe campo separado por descuento general en la entidad.
        var calculatorConDescuento = new StubCotizacionPagoCalculatorConDescuentoTotal(
            _producto.Id, descuentoTotal: 10m, totalBase: 90m);
        var service = new CotizacionService(
            _context, calculatorConDescuento, PermisosCurrentUserService.ConDescuentos(), NullLogger<CotizacionService>.Instance);

        var request = new CotizacionCrearRequest
        {
            Simulacion = new CotizacionSimulacionRequest
            {
                ClienteId = _cliente.Id,
                DescuentoGeneralPorcentaje = 10m,
                Productos =
                {
                    new CotizacionProductoRequest { ProductoId = _producto.Id, Cantidad = 1 }
                }
            },
            OpcionSeleccionada = new CotizacionOpcionPagoSeleccionadaRequest
            {
                MedioPago = CotizacionMedioPagoTipo.Efectivo,
                Plan = "1 pago",
                CantidadCuotas = 1
            }
        };

        var resultado = await service.CrearAsync(request, "kira");

        Assert.Equal(10m, resultado.DescuentoTotal);
        Assert.Equal(90m, resultado.TotalBase);
    }

    // ── DESCUENTO-PERMISO-01 ─────────────────────────────────────────────
    // Una cotización con descuento manual termina en una venta con descuento: guardarla exige
    // ventas.discount (independiente de cotizaciones.create).

    private CotizacionService ServicioSinPermisoDescuento() =>
        new(_context, _calculator, PermisosCurrentUserService.SinDescuentos(), NullLogger<CotizacionService>.Instance);

    [Theory]
    [InlineData(10, null)]
    [InlineData(null, 15)]
    public async Task CrearCotizacion_SinPermisoDescuento_DescuentoDeLinea_EsRechazadaYNoPersiste(int? porcentaje, int? importe)
    {
        await Assert.ThrowsAsync<TheBuryProject.Services.Exceptions.DescuentoNoAutorizadoException>(() =>
            ServicioSinPermisoDescuento().CrearAsync(RequestConDescuento(porcentaje, importe), "carlos"));

        Assert.Equal(0, await _context.Cotizaciones.CountAsync());
        Assert.Equal(0, _calculator.CallCount);
    }

    [Theory]
    [InlineData(10, null)]
    [InlineData(null, 15)]
    public async Task CrearCotizacion_SinPermisoDescuento_DescuentoGeneral_EsRechazadaYNoPersiste(int? porcentaje, int? importe)
    {
        var request = new CotizacionCrearRequest
        {
            Simulacion = new CotizacionSimulacionRequest
            {
                ClienteId = _cliente.Id,
                DescuentoGeneralPorcentaje = porcentaje,
                DescuentoGeneralImporte = importe,
                Productos = { new CotizacionProductoRequest { ProductoId = _producto.Id, Cantidad = 1 } }
            }
        };

        await Assert.ThrowsAsync<TheBuryProject.Services.Exceptions.DescuentoNoAutorizadoException>(() =>
            ServicioSinPermisoDescuento().CrearAsync(request, "carlos"));

        Assert.Equal(0, await _context.Cotizaciones.CountAsync());
    }

    [Fact]
    public async Task CrearCotizacion_SinPermisoDescuento_SinDescuentos_SePersisteNormalmente()
    {
        var resultado = await ServicioSinPermisoDescuento().CrearAsync(Request(clienteId: _cliente.Id), "carlos");

        Assert.Equal(1, await _context.Cotizaciones.CountAsync());
        Assert.Null(resultado.Detalles.Single().DescuentoPorcentajeSnapshot);
        Assert.Null(resultado.Detalles.Single().DescuentoImporteSnapshot);
    }

    [Fact]
    public void SimulacionRequest_TieneDescuentosManuales_DetectaGeneralYPorLinea_YNoElCeroNiNull()
    {
        Assert.False(new CotizacionSimulacionRequest().TieneDescuentosManuales());
        Assert.False(new CotizacionSimulacionRequest
        {
            DescuentoGeneralPorcentaje = 0m,
            DescuentoGeneralImporte = 0m,
            Productos = { new CotizacionProductoRequest { ProductoId = 1, Cantidad = 1, DescuentoPorcentaje = 0m, DescuentoImporte = 0m } }
        }.TieneDescuentosManuales());

        Assert.True(new CotizacionSimulacionRequest { DescuentoGeneralPorcentaje = 1m }.TieneDescuentosManuales());
        Assert.True(new CotizacionSimulacionRequest { DescuentoGeneralImporte = 1m }.TieneDescuentosManuales());
        Assert.True(new CotizacionSimulacionRequest
        {
            Productos = { new CotizacionProductoRequest { ProductoId = 1, Cantidad = 1, DescuentoPorcentaje = 5m } }
        }.TieneDescuentosManuales());
        Assert.True(new CotizacionSimulacionRequest
        {
            Productos = { new CotizacionProductoRequest { ProductoId = 1, Cantidad = 1, DescuentoImporte = 5m } }
        }.TieneDescuentosManuales());
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    [Fact]
    public async Task Cotizacion_ConClienteInactivo_SeRechaza_SinGuardar()
    {
        _cliente.Activo = false;
        await _context.SaveChangesAsync();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CrearAsync(Request(clienteId: _cliente.Id), "carlos"));

        Assert.Contains("inactivo", ex.Message);
        Assert.False(await _context.Cotizaciones.AnyAsync());
    }

    [Fact]
    public async Task Cotizacion_ConProductoInactivo_SeRechaza_SinGuardar()
    {
        _producto.Activo = false;
        await _context.SaveChangesAsync();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CrearAsync(Request(clienteId: _cliente.Id), "carlos"));

        Assert.Contains("P-COT", ex.Message);
        Assert.False(await _context.Cotizaciones.AnyAsync());
    }

    private static CotizacionCrearRequest Request(int? clienteId) =>
        new()
        {
            Simulacion = new CotizacionSimulacionRequest
            {
                ClienteId = clienteId,
                NombreClienteLibre = clienteId.HasValue ? null : "Mostrador",
                Productos =
                {
                    new CotizacionProductoRequest
                    {
                        ProductoId = 1,
                        Cantidad = 1
                    }
                }
            },
            OpcionSeleccionada = new CotizacionOpcionPagoSeleccionadaRequest
            {
                MedioPago = CotizacionMedioPagoTipo.Efectivo,
                Plan = "1 pago",
                CantidadCuotas = 1
            }
        };

    private CotizacionCrearRequest RequestConDescuento(decimal? descuentoPorcentaje, decimal? descuentoImporte) =>
        new()
        {
            Simulacion = new CotizacionSimulacionRequest
            {
                ClienteId = _cliente.Id,
                Productos =
                {
                    new CotizacionProductoRequest
                    {
                        ProductoId = _producto.Id,
                        Cantidad = 1,
                        DescuentoPorcentaje = descuentoPorcentaje,
                        DescuentoImporte = descuentoImporte
                    }
                }
            },
            OpcionSeleccionada = new CotizacionOpcionPagoSeleccionadaRequest
            {
                MedioPago = CotizacionMedioPagoTipo.Efectivo,
                Plan = "1 pago",
                CantidadCuotas = 1
            }
        };

    private sealed class StubCotizacionPagoCalculatorConDescuentoTotal : ICotizacionPagoCalculator
    {
        private readonly int _productoId;
        private readonly decimal _descuentoTotal;
        private readonly decimal _totalBase;

        public StubCotizacionPagoCalculatorConDescuentoTotal(int productoId, decimal descuentoTotal, decimal totalBase)
        {
            _productoId = productoId;
            _descuentoTotal = descuentoTotal;
            _totalBase = totalBase;
        }

        public Task<CotizacionSimulacionResultado> SimularAsync(
            CotizacionSimulacionRequest request,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(new CotizacionSimulacionResultado
            {
                Exitoso = true,
                FechaCalculo = TheBuryProject.Services.RelojComercial.Sistema.InicioDiaComercial,
                Subtotal = 100m,
                DescuentoTotal = _descuentoTotal,
                TotalBase = _totalBase,
                Productos =
                {
                    new CotizacionProductoResultado
                    {
                        ProductoId = _productoId,
                        Codigo = "P-COT",
                        Nombre = "Producto cotizado",
                        Cantidad = 1,
                        PrecioUnitario = 100m,
                        Subtotal = _totalBase
                    }
                },
                OpcionesPago =
                {
                    new CotizacionMedioPagoResultado
                    {
                        MedioPago = CotizacionMedioPagoTipo.Efectivo,
                        NombreMedioPago = "Efectivo",
                        Disponible = true,
                        Estado = CotizacionOpcionPagoEstado.Disponible,
                        Planes =
                        {
                            new CotizacionPlanPagoResultado
                            {
                                Plan = "1 pago",
                                CantidadCuotas = 1,
                                RecargoPorcentaje = 0m,
                                Total = _totalBase,
                                ValorCuota = _totalBase,
                                Recomendado = true
                            }
                        }
                    }
                }
            });
        }
    }

    private sealed class StubCotizacionPagoCalculator : ICotizacionPagoCalculator
    {
        private readonly int _productoId;

        public StubCotizacionPagoCalculator(int productoId)
        {
            _productoId = productoId;
        }

        public int CallCount { get; private set; }

        public Task<CotizacionSimulacionResultado> SimularAsync(
            CotizacionSimulacionRequest request,
            CancellationToken cancellationToken = default)
        {
            CallCount++;
            // Precios globales simulados: Envío Ciudad = 1000, Armado N.º 3 = 50 por unidad.
            var envio = request.TipoEnvio.HasValue ? 1000m : 0m;
            var armadoTipo = request.Productos.FirstOrDefault()?.TipoArmado;
            var armado = armadoTipo.HasValue ? 50m : 0m;
            var totalBase = 100m + envio + armado;
            var totalConRecargo = totalBase * 1.1m;
            return Task.FromResult(new CotizacionSimulacionResultado
            {
                Exitoso = true,
                FechaCalculo = TheBuryProject.Services.RelojComercial.Sistema.InicioDiaComercial,
                Subtotal = 100m,
                DescuentoTotal = 0m,
                TotalBase = totalBase,
                TotalProductos = 100m,
                TotalArmados = armado,
                ImporteEnvio = envio,
                TipoEnvio = request.TipoEnvio,
                Productos =
                {
                    new CotizacionProductoResultado
                    {
                        ProductoId = _productoId,
                        Codigo = "P-COT",
                        Nombre = "Producto cotizado",
                        Cantidad = 1,
                        PrecioUnitario = 100m,
                        Subtotal = 100m,
                        TipoArmado = armadoTipo,
                        ArmadoPrecioUnitario = armado,
                        ArmadoSubtotal = armado
                    }
                },
                OpcionesPago =
                {
                    new CotizacionMedioPagoResultado
                    {
                        MedioPago = CotizacionMedioPagoTipo.Efectivo,
                        NombreMedioPago = "Efectivo",
                        Disponible = true,
                        Estado = CotizacionOpcionPagoEstado.Disponible,
                        Planes =
                        {
                            new CotizacionPlanPagoResultado
                            {
                                Plan = "1 pago",
                                CantidadCuotas = 1,
                                RecargoPorcentaje = 10m,
                                Total = totalConRecargo,
                                ValorCuota = totalConRecargo,
                                Recomendado = true
                            }
                        }
                    }
                }
            });
        }
    }

    private sealed class StubCotizacionPagoCalculatorCreditoPersonal : ICotizacionPagoCalculator
    {
        private readonly int _productoId;
        private readonly decimal _anticipo;

        public StubCotizacionPagoCalculatorCreditoPersonal(int productoId, decimal anticipo)
        {
            _productoId = productoId;
            _anticipo = anticipo;
        }

        public Task<CotizacionSimulacionResultado> SimularAsync(
            CotizacionSimulacionRequest request,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(new CotizacionSimulacionResultado
            {
                Exitoso = true,
                FechaCalculo = TheBuryProject.Services.RelojComercial.Sistema.InicioDiaComercial,
                Subtotal = 100m,
                DescuentoTotal = 0m,
                TotalBase = 100m,
                Productos =
                {
                    new CotizacionProductoResultado
                    {
                        ProductoId = _productoId,
                        Codigo = "P-COT",
                        Nombre = "Producto cotizado",
                        Cantidad = 1,
                        PrecioUnitario = 100m,
                        Subtotal = 100m
                    }
                },
                OpcionesPago =
                {
                    new CotizacionMedioPagoResultado
                    {
                        MedioPago = CotizacionMedioPagoTipo.CreditoPersonal,
                        NombreMedioPago = "Credito personal",
                        Disponible = true,
                        Estado = CotizacionOpcionPagoEstado.Disponible,
                        Planes =
                        {
                            new CotizacionPlanPagoResultado
                            {
                                Plan = "3 cuota(s)",
                                CantidadCuotas = 3,
                                TasaMensual = 10m,
                                Total = 99m, // saldo (100 - anticipo) + recargo, redondo p/test
                                ValorCuota = 33m,
                                Anticipo = _anticipo,
                                SaldoAFinanciar = 100m - _anticipo,
                                TotalFinanciado = 99m,
                                FuentePorcentaje = "Global"
                            }
                        }
                    }
                }
            });
        }
    }
}
