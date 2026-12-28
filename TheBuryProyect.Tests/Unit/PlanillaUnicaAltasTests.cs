using System.Text.Json;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.CalidadDatos;
using TheBuryProject.Services.Planillas;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// Q-43, la planilla única al crear (L2): las filas nuevas se leen con el alta de siempre (<c>InterpretarFilasAlta</c>) y las opciones
/// de la planilla única (<see cref="OpcionesAlta.Unica"/>): acepta los valores provisionales y completa con ellos los obligatorios vacíos
/// que los tienen (con un aviso en la fila), lee «Estado» y deja crear un producto inactivo sin precio. «Dar de alta con una planilla»
/// (<see cref="OpcionesAlta.Altas"/>) sigue igual. Sin base: las referencias del catálogo se arman en memoria.
/// </summary>
public class PlanillaUnicaAltasTests
{
    private const string Ean1 = "7791234567898";
    private const string Ean2 = "7790001001238";

    // ── Armado de filas ───────────────────────────────────────────

    private static IReadOnlyList<string> ClavesUnica(EntidadMaestra entidad) => PlanillaUnica.Claves(entidad);

    private static IReadOnlyList<string> ClavesAltas(EntidadMaestra entidad) => AltasPlanilla.Columnas(entidad).Select(c => c.Clave).ToList();

    /// <summary>Una fila con las celdas en el orden de <paramref name="claves"/>; lo que no se nombra va vacío.</summary>
    private static PlanillaService.FilaAlta Fila(IReadOnlyList<string> claves, int numero, params (string Clave, string Valor)[] valores) => new()
    {
        Numero = numero,
        Celdas = claves.Select(c => valores.Where(v => v.Clave == c).Select(v => v.Valor).FirstOrDefault() ?? string.Empty).ToArray(),
    };

    /// <summary>Lo mínimo para crear un registro de cada maestro (sin los obligatorios que tienen provisional).</summary>
    private static (string Clave, string Valor)[] Minimo(EntidadMaestra entidad) => entidad switch
    {
        EntidadMaestra.Categoria => [("Codigo", "CAT-U1"), ("Nombre", "Categoría única")],
        EntidadMaestra.Marca => [("Codigo", "MAR-U1"), ("Nombre", "Marca única")],
        EntidadMaestra.Proveedor => [("RazonSocial", "Proveedor Único SA")],
        EntidadMaestra.Producto =>
        [
            ("Codigo", "PRD-U1"), ("Nombre", "Producto único"), ("Categoria", "CAT"), ("Marca", "MAR"), ("Alicuota", "IVA_21"),
            ("PrecioVenta", "1500,00"),
        ],
        _ => [("TipoDocumento", "DNI"), ("NumeroDocumento", "30123456"), ("Apellido", "Pérez"), ("Nombre", "Ana")],
    };

    private static (string Clave, string Valor)[] Con((string Clave, string Valor)[] valores, params (string Clave, string Valor)[] cambios) =>
        [.. valores.Where(v => cambios.All(c => c.Clave != v.Clave)), .. cambios];

    /// <summary>El catálogo de referencia de los productos, en memoria: la categoría CAT, la marca MAR y la alícuota IVA_21.</summary>
    private static PlanillaService.ReferenciasAlta Referencias()
    {
        var refs = new PlanillaService.ReferenciasAlta();
        refs.Catalogo.CategoriaPorCodigo["CAT"] = (10, true, "Categoría");
        refs.Catalogo.MarcaPorCodigo["MAR"] = (20, true, "Marca");
        refs.Alicuotas = new Dictionary<string, AlicuotaIVA>(StringComparer.OrdinalIgnoreCase)
        {
            ["IVA_21"] = new AlicuotaIVA { Id = 30, Codigo = "IVA_21", Nombre = "IVA 21%", Porcentaje = 21m },
        };
        return refs;
    }

    private static PlanillaService.FilaAlta Unica(EntidadMaestra entidad, params (string Clave, string Valor)[] valores)
    {
        var fila = Fila(ClavesUnica(entidad), 2, valores);
        PlanillaService.InterpretarFilasAlta(entidad, [fila], Referencias(), OpcionesAlta.Unica(entidad));
        return fila;
    }

    private static PlanillaService.FilaAlta Altas(EntidadMaestra entidad, params (string Clave, string Valor)[] valores)
    {
        var fila = Fila(ClavesAltas(entidad), 2, valores);
        PlanillaService.InterpretarFilasAlta(entidad, [fila], Referencias(), OpcionesAlta.Altas);
        return fila;
    }

    private static string Errores(PlanillaService.FilaAlta fila) => string.Join(" | ", fila.Errores.Select(e => e.Texto));

    private static bool Activo(object? formulario) => formulario switch
    {
        CategoriaViewModel c => c.Activo,
        MarcaViewModel m => m.Activo,
        ProveedorViewModel p => p.Activo,
        ProductoViewModel p => p.Activo,
        ClienteViewModel c => c.Activo,
        _ => throw new InvalidOperationException("Sin formulario."),
    };

    public static TheoryData<EntidadMaestra> Maestros()
    {
        var datos = new TheoryData<EntidadMaestra>();
        foreach (var entidad in PlanillaUnica.Entidades)
            datos.Add(entidad);
        return datos;
    }

    // ── Opciones ──────────────────────────────────────────────────

    [Fact]
    public void Opciones_DarDeAlta_VanApagadas_YLaUnica_UsaSusColumnas()
    {
        Assert.False(OpcionesAlta.Altas.PermitirProvisionales);
        Assert.False(OpcionesAlta.Altas.LeerEstado);
        Assert.Null(OpcionesAlta.Altas.Columnas);

        var unica = OpcionesAlta.Unica(EntidadMaestra.Cliente);
        Assert.True(unica.PermitirProvisionales);
        Assert.True(unica.LeerEstado);
        Assert.Equal(PlanillaUnica.Claves(EntidadMaestra.Cliente), unica.Columnas!.Select(c => c.Clave));
        Assert.Equal(PlanillaUnica.Encabezados(EntidadMaestra.Cliente), unica.Columnas!.Select(c => c.Encabezado));
    }

    [Theory]
    [MemberData(nameof(Maestros))]
    public void Unica_LoMinimo_CreaUnRegistroActivo(EntidadMaestra entidad)
    {
        var fila = Unica(entidad, Minimo(entidad));

        Assert.True(fila.Errores.Count == 0, Errores(fila));
        Assert.NotNull(fila.Formulario);
        Assert.True(Activo(fila.Formulario));
    }

    // ── Estado ────────────────────────────────────────────────────

    [Theory]
    [MemberData(nameof(Maestros))]
    public void Estado_Inactivo_CreaElRegistroInactivo(EntidadMaestra entidad)
    {
        var fila = Unica(entidad, Con(Minimo(entidad), (PlantillaCorreccion.ClaveEstado, "Inactivo")));

        Assert.True(fila.Errores.Count == 0, Errores(fila));
        Assert.False(Activo(fila.Formulario));
    }

    [Theory]
    [InlineData("Activo", true)]
    [InlineData("SI", true)]
    [InlineData("no", false)]
    [InlineData("INACTIVA", false)]
    public void Estado_SeLeeComoAlModificar(string celda, bool esperado)
    {
        var fila = Unica(EntidadMaestra.Marca, Con(Minimo(EntidadMaestra.Marca), (PlantillaCorreccion.ClaveEstado, celda)));

        Assert.True(fila.Errores.Count == 0, Errores(fila));
        Assert.Equal(esperado, Activo(fila.Formulario));
    }

    [Fact]
    public void Estado_UnValorQueNoEsDeLaLista_EsUnErrorEnSuColumna()
    {
        var fila = Unica(EntidadMaestra.Categoria, Con(Minimo(EntidadMaestra.Categoria), (PlantillaCorreccion.ClaveEstado, "quizás")));

        var error = Assert.Single(fila.Errores);
        Assert.Equal("Estado", error.Columna);
        Assert.Equal(PlantillaCorreccion.MensajeEstadoInvalido, error.Mensaje);
        Assert.Equal(AccionImportacionItem.Error, fila.Accion);
    }

    // ── Producto: precio, código de barras y comisión ─────────────

    [Theory]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("0,00")]
    public void Producto_Inactivo_SinPrecio_SeCrea(string precio)
    {
        var fila = Unica(EntidadMaestra.Producto,
            Con(Minimo(EntidadMaestra.Producto), ("PrecioVenta", precio), (PlantillaCorreccion.ClaveEstado, "Inactivo")));

        Assert.True(fila.Errores.Count == 0, Errores(fila));
        var producto = Assert.IsType<ProductoViewModel>(fila.Formulario);
        Assert.False(producto.Activo);
        Assert.Equal(0m, producto.PrecioVenta);
        // El alta del producto tampoco lo valida (como la importación inicial, DEC-04).
        Assert.Equal([nameof(ProductoViewModel.PrecioVenta)], fila.IgnorarEnFormulario);
    }

    [Fact]
    public void Producto_Activo_SinPrecio_EsUnError_QueDiceComoCrearloSinPrecio()
    {
        var fila = Unica(EntidadMaestra.Producto, Con(Minimo(EntidadMaestra.Producto), ("PrecioVenta", "")));

        var error = Assert.Single(fila.Errores);
        Assert.Equal("Precio de venta", error.Columna);
        Assert.Contains("producto activo", error.Mensaje);
        Assert.Contains("Inactivo", error.Mensaje);
        Assert.Empty(fila.IgnorarEnFormulario);
    }

    [Fact]
    public void Producto_Activo_ConPrecioCero_EsUnError_DelFormulario()
    {
        var fila = Unica(EntidadMaestra.Producto, Con(Minimo(EntidadMaestra.Producto), ("PrecioVenta", "0")));

        var error = Assert.Single(fila.Errores);
        Assert.Equal("Precio de venta", error.Columna);
        Assert.Empty(fila.IgnorarEnFormulario);
    }

    [Fact]
    public void Producto_Inactivo_ConPrecio_SeValidaComoSiempre()
    {
        var fila = Unica(EntidadMaestra.Producto,
            Con(Minimo(EntidadMaestra.Producto), ("PrecioVenta", "1200,50"), (PlantillaCorreccion.ClaveEstado, "Inactivo")));

        Assert.True(fila.Errores.Count == 0, Errores(fila));
        Assert.Equal(1200.50m, Assert.IsType<ProductoViewModel>(fila.Formulario).PrecioVenta);
        Assert.Empty(fila.IgnorarEnFormulario);
    }

    [Fact]
    public void Producto_LeeElCodigoDeBarras_YLaComision()
    {
        var fila = Unica(EntidadMaestra.Producto,
            Con(Minimo(EntidadMaestra.Producto), ("CodigoBarras", $"{Ean1} | {Ean2} | {Ean1}"), ("ComisionPorcentaje", "5,5")));

        Assert.True(fila.Errores.Count == 0, Errores(fila));
        var producto = Assert.IsType<ProductoViewModel>(fila.Formulario);
        Assert.Equal(5.5m, producto.ComisionPorcentaje);
        Assert.Equal([Ean1, Ean2], producto.Caracteristicas.Select(c => c.Valor));
        Assert.All(producto.Caracteristicas, c => Assert.Equal(CodigoBarras.NombreCaracteristica, c.Nombre));
    }

    [Fact]
    public void Producto_CodigoDeBarrasInvalido_YComisionFueraDeRango_SonErroresEnSusColumnas()
    {
        var fila = Unica(EntidadMaestra.Producto,
            Con(Minimo(EntidadMaestra.Producto), ("CodigoBarras", "123"), ("ComisionPorcentaje", "150")));

        var columnas = fila.Errores.Select(e => e.Columna).ToList();
        Assert.Contains("Código de barras", columnas);
        Assert.Contains("Comisión del vendedor (%)", columnas);
        Assert.Contains(fila.Errores, e => e.Columna == "Código de barras" && e.Mensaje.Contains("123"));
    }

    [Fact]
    public void Producto_CodigoDeBarrasEnNotacionCientifica_EsUnError()
    {
        var fila = Unica(EntidadMaestra.Producto, Con(Minimo(EntidadMaestra.Producto), ("CodigoBarras", "7,79123E+12")));

        var error = Assert.Single(fila.Errores);
        Assert.Equal("Código de barras", error.Columna);
        Assert.Contains("notación científica", error.Mensaje);
    }

    // ── Proveedor: CUIT y teléfono provisionales ──────────────────

    [Fact]
    public void Proveedor_SinCuit_SeCompletaConElProvisional_YLaFilaLoAvisa()
    {
        var fila = Unica(EntidadMaestra.Proveedor, Minimo(EntidadMaestra.Proveedor));

        Assert.True(fila.Errores.Count == 0, Errores(fila));
        Assert.Equal(ValoresProvisionales.CuitProveedor, Assert.IsType<ProveedorViewModel>(fila.Formulario).Cuit);
        var aviso = Assert.Single(fila.Avisos);
        Assert.Equal("CUIT", aviso.Columna);
        Assert.Contains(ValoresProvisionales.CuitProveedor, aviso.Mensaje);
        // El CUIT provisional no identifica a nadie: no es una clave para encontrar repetidos.
        Assert.Null(fila.ClaveUnica);
    }

    [Fact]
    public void Proveedor_ElCuitProvisionalEscrito_YElTelefonoCon000_SeAceptan_SinAviso()
    {
        var fila = Unica(EntidadMaestra.Proveedor,
            Con(Minimo(EntidadMaestra.Proveedor), ("Cuit", "00-00000000-0"), ("Telefono", "000 4567-8900")));

        Assert.True(fila.Errores.Count == 0, Errores(fila));
        Assert.Empty(fila.Avisos);
        Assert.Equal(ValoresProvisionales.CuitProveedor, Assert.IsType<ProveedorViewModel>(fila.Formulario).Cuit);
    }

    [Fact]
    public void Proveedor_DosFilasConElCuitProvisional_NoSonRepetidas_PeroDosConElMismoCuitReal_Si()
    {
        var claves = ClavesUnica(EntidadMaestra.Proveedor);
        var filas = new[]
        {
            Fila(claves, 2, ("RazonSocial", "Uno SA")),
            Fila(claves, 3, ("RazonSocial", "Dos SA"), ("Cuit", ValoresProvisionales.CuitProveedor)),
            Fila(claves, 4, ("RazonSocial", "Tres SA"), ("Cuit", "30-71234567-1")),
            Fila(claves, 5, ("RazonSocial", "Cuatro SA"), ("Cuit", "30712345671")),
        };

        PlanillaService.InterpretarFilasAlta(EntidadMaestra.Proveedor, filas, Referencias(), OpcionesAlta.Unica(EntidadMaestra.Proveedor));

        Assert.True(filas[0].Errores.Count == 0, Errores(filas[0]));
        Assert.True(filas[1].Errores.Count == 0, Errores(filas[1]));
        Assert.Contains(filas[2].Errores, e => e.Mensaje.Contains("más de una vez"));
        Assert.Contains(filas[3].Errores, e => e.Mensaje.Contains("más de una vez"));
    }

    [Fact]
    public void Proveedor_UnCuitMalEscrito_SigueSiendoUnError()
    {
        var fila = Unica(EntidadMaestra.Proveedor, Con(Minimo(EntidadMaestra.Proveedor), ("Cuit", "30-71234567-2")));

        var error = Assert.Single(fila.Errores);
        Assert.Equal("CUIT", error.Columna);
        Assert.Contains("dígito verificador", error.Mensaje);
        Assert.Empty(fila.Avisos);
    }

    // ── Cliente: domicilio, condición frente al IVA y datos laborales ──

    [Fact]
    public void Cliente_SinDomicilioNiCondicion_SeCompletanConLosProvisionales_YLaFilaLoAvisa()
    {
        var fila = Unica(EntidadMaestra.Cliente, Minimo(EntidadMaestra.Cliente));

        Assert.True(fila.Errores.Count == 0, Errores(fila));
        var cliente = Assert.IsType<ClienteViewModel>(fila.Formulario);
        Assert.Equal(ValoresProvisionales.DomicilioCliente, cliente.Domicilio);
        Assert.Equal(CondicionIvaCliente.PendienteDeterminar, cliente.CondicionIva);
        Assert.Equal(["Domicilio", "Condición frente al IVA"], fila.Avisos.Select(a => a.Columna));
    }

    [Fact]
    public void Cliente_LosProvisionalesEscritos_SeAceptan_SinAviso()
    {
        var fila = Unica(EntidadMaestra.Cliente, Con(Minimo(EntidadMaestra.Cliente),
            ("Domicilio", "sin domicilio"),
            ("CondicionIva", CondicionesIva.Texto(CondicionIvaCliente.PendienteDeterminar)),
            ("Telefono", "000 4567-8900"),
            ("TelefonoAlternativo", "000 4567-8901")));

        Assert.True(fila.Errores.Count == 0, Errores(fila));
        Assert.Empty(fila.Avisos);
        var cliente = Assert.IsType<ClienteViewModel>(fila.Formulario);
        Assert.Equal(CondicionIvaCliente.PendienteDeterminar, cliente.CondicionIva);
        // Los espacios y guiones se quitan solos; el 000 del formato de antes queda y lo marca Calidad de datos.
        Assert.Equal("00045678900", cliente.Telefono);
    }

    [Fact]
    public void Cliente_AlCrear_ElAreaQuedaTalCual_YAlNumeroSoloSeLeQuitanEspaciosYGuiones()
    {
        var fila = Unica(EntidadMaestra.Cliente, Con(Minimo(EntidadMaestra.Cliente),
            ("Domicilio", "Calle 1 100"), ("CondicionIva", CondicionesIva.Texto(CondicionIvaCliente.ConsumidorFinal)),
            ("CodigoArea", "0221"), ("Telefono", "15 5551-2345"),
            ("CodigoAreaAlternativo", "000"), ("TelefonoAlternativo", "555-123")));

        Assert.True(fila.Errores.Count == 0, Errores(fila));
        var cliente = Assert.IsType<ClienteViewModel>(fila.Formulario);
        // Ni ceros de más ni de menos, el 15 se conserva y el área no se deduce del número.
        Assert.Equal("0221", cliente.CodigoArea);
        Assert.Equal("1555512345", cliente.Telefono);
        Assert.Equal("000", cliente.CodigoAreaAlternativo);
        Assert.Equal("555123", cliente.TelefonoAlternativo);
    }

    [Fact]
    public void Cliente_AlCrear_SinArea_ElAreaQuedaVacia()
    {
        var fila = Unica(EntidadMaestra.Cliente, Con(Minimo(EntidadMaestra.Cliente),
            ("Domicilio", "Calle 1 100"), ("CondicionIva", CondicionesIva.Texto(CondicionIvaCliente.ConsumidorFinal)),
            ("Telefono", "555123")));

        Assert.True(fila.Errores.Count == 0, Errores(fila));
        var cliente = Assert.IsType<ClienteViewModel>(fila.Formulario);
        Assert.Null(cliente.CodigoArea);
        Assert.Equal("555123", cliente.Telefono);
    }

    [Fact]
    public void Cliente_UnaCondicionQueNoEsDeLaLista_EsUnError_QueDiceQueVaciaQuedaPendiente()
    {
        var fila = Unica(EntidadMaestra.Cliente, Con(Minimo(EntidadMaestra.Cliente), ("CondicionIva", "Monotributo social")));

        var error = Assert.Single(fila.Errores);
        Assert.Equal("Condición frente al IVA", error.Columna);
        Assert.Contains("dejala vacía", error.Mensaje);
    }

    [Fact]
    public void Cliente_LeeElEmpleador_YElTelefonoLaboral()
    {
        var fila = Unica(EntidadMaestra.Cliente, Con(Minimo(EntidadMaestra.Cliente),
            ("Domicilio", "Calle 1 100"), ("CondicionIva", CondicionesIva.Texto(CondicionIvaCliente.ConsumidorFinal)),
            ("Empleador", "Fábrica Sur"), ("TelefonoLaboral", "011 4567-8900")));

        Assert.True(fila.Errores.Count == 0, Errores(fila));
        Assert.Empty(fila.Avisos);
        var cliente = Assert.IsType<ClienteViewModel>(fila.Formulario);
        Assert.Equal("Fábrica Sur", cliente.Empleador);
        Assert.Equal("011 4567-8900", cliente.TelefonoLaboral);
        Assert.Equal(CondicionIvaCliente.ConsumidorFinal, cliente.CondicionIva);
    }

    [Fact]
    public void Cliente_UnTelefonoLaboralQueNoEsTelefono_EsUnErrorEnSuColumna()
    {
        var fila = Unica(EntidadMaestra.Cliente, Con(Minimo(EntidadMaestra.Cliente), ("TelefonoLaboral", "12")));

        Assert.Contains(fila.Errores, e => e.Columna == "Teléfono laboral");
    }

    // ── «Dar de alta con una planilla» no cambia ─────────────────

    [Fact]
    public void DarDeAlta_Proveedor_SigueExigiendoElCuitReal_YElTelefonoReal()
    {
        var sinCuit = Altas(EntidadMaestra.Proveedor, Minimo(EntidadMaestra.Proveedor));
        var provisional = Altas(EntidadMaestra.Proveedor, Con(Minimo(EntidadMaestra.Proveedor), ("Cuit", ValoresProvisionales.CuitProveedor)));
        var telefono = Altas(EntidadMaestra.Proveedor,
            Con(Minimo(EntidadMaestra.Proveedor), ("Cuit", "30-71234567-1"), ("Telefono", "000 4567-8900")));

        Assert.Contains(sinCuit.Errores, e => e is { Columna: "CUIT", Mensaje: "Es obligatoria." });
        Assert.Contains(provisional.Errores, e => e.Columna == "CUIT" && e.Mensaje.StartsWith("Es el CUIT provisional", StringComparison.Ordinal));
        Assert.Contains(telefono.Errores, e => e.Columna == "Teléfono" && e.Mensaje.Contains("000"));
        Assert.All([sinCuit, provisional, telefono], f => Assert.Empty(f.Avisos));
    }

    [Fact]
    public void DarDeAlta_Cliente_SigueExigiendoDomicilioYCondicion_YRechazaLosProvisionales()
    {
        var vacios = Altas(EntidadMaestra.Cliente, Minimo(EntidadMaestra.Cliente));
        var provisionales = Altas(EntidadMaestra.Cliente, Con(Minimo(EntidadMaestra.Cliente),
            ("Domicilio", ValoresProvisionales.DomicilioCliente),
            ("CondicionIva", CondicionesIva.Texto(CondicionIvaCliente.PendienteDeterminar)),
            ("Telefono", "000 4567-8900")));

        Assert.Contains(vacios.Errores, e => e is { Columna: "Domicilio", Mensaje: "Es obligatoria." });
        Assert.Contains(vacios.Errores, e => e is { Columna: "Condición frente al IVA", Mensaje: "Es obligatoria." });
        Assert.Contains(provisionales.Errores, e => e.Columna == "Domicilio" && e.Mensaje.Contains("es provisional"));
        Assert.Contains(provisionales.Errores, e => e.Columna == "Condición frente al IVA" && !e.Mensaje.Contains("dejala vacía"));
        Assert.Contains(provisionales.Errores, e => e.Columna == "Teléfono" && e.Mensaje.Contains("000"));
        Assert.All([vacios, provisionales], f => Assert.Empty(f.Avisos));
    }

    [Fact]
    public void DarDeAlta_Producto_SinPrecio_SigueSiendoObligatorio_YSiempreCreaActivo()
    {
        var fila = Altas(EntidadMaestra.Producto, Con(Minimo(EntidadMaestra.Producto), ("PrecioVenta", "")));

        var error = Assert.Single(fila.Errores);
        Assert.Equal(("Precio de venta", "Es obligatoria."), (error.Columna, error.Mensaje));
        Assert.True(Activo(fila.Formulario));
        Assert.Empty(fila.IgnorarEnFormulario);
    }

    [Theory]
    [MemberData(nameof(Maestros))]
    public void DarDeAlta_LoMinimoConSusObligatorios_CreaActivo_SinAvisos(EntidadMaestra entidad)
    {
        var valores = entidad switch
        {
            EntidadMaestra.Proveedor => Con(Minimo(entidad), ("Cuit", "30-71234567-1")),
            EntidadMaestra.Cliente => Con(Minimo(entidad),
                ("Domicilio", "Calle 1 100"), ("CondicionIva", CondicionesIva.Texto(CondicionIvaCliente.ConsumidorFinal))),
            _ => Minimo(entidad),
        };

        var fila = Altas(entidad, valores);

        Assert.True(fila.Errores.Count == 0, Errores(fila));
        Assert.True(Activo(fila.Formulario));
        Assert.Empty(fila.Avisos);
        Assert.Empty(fila.IgnorarEnFormulario);
    }

    // ── Dónde quedan los avisos ───────────────────────────────────

    [Fact]
    public void ElDetalleDeLaFila_SinAvisos_SeGuardaComoAntes_YConAvisos_LosGuarda()
    {
        ErrorAlta[] errores = [new("CUIT", "Es obligatoria.")];
        var sinAvisos = JsonSerializer.Serialize(new DetalleAltaPlanilla("Uno", null, ["a"], errores));
        var conAvisos = JsonSerializer.Serialize(new DetalleAltaPlanilla("Uno", null, ["a"], [], [new ErrorAlta("CUIT", "Vacía: provisional.")]));

        Assert.DoesNotContain("Avisos", sinAvisos);
        Assert.Contains("Avisos", conAvisos);
        // Un detalle guardado antes (sin avisos) se sigue leyendo.
        var viejo = JsonSerializer.Deserialize<DetalleAltaPlanilla>(sinAvisos)!;
        Assert.Null(viejo.Avisos);
        Assert.Equal("Es obligatoria.", Assert.Single(viejo.Errores).Mensaje);
        var nuevo = JsonSerializer.Deserialize<DetalleAltaPlanilla>(conAvisos)!;
        Assert.Equal("Vacía: provisional.", Assert.Single(nuevo.Avisos!).Mensaje);
    }
}
