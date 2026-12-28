using TheBuryProject.Helpers;
using TheBuryProject.Models.Base;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.CalidadDatos;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// Lectura de las celdas de una planilla de corrección: importes con las reglas del formulario, números que Excel deforma,
/// celdas iguales a lo cargado (que no son un cambio) y los valores provisionales, que no se aceptan como corrección.
/// </summary>
public class PlantillasCorreccionTests
{
    private static CampoCorreccion Campo(EntidadMaestra entidad, string clave) =>
        PlantillaCorreccion.De(entidad).Campos.Single(c => c.Clave == clave);

    private static RegistroCorregible Registro(AuditableEntity entidad) => new()
    {
        Id = 1, Version = [1], Nombre = "Registro", Activo = true,
        Valores = new Dictionary<string, string>(), Entidad = entidad,
    };

    private static Interpretacion Interpretar(EntidadMaestra entidad, string clave, string celda, AuditableEntity actual, ContextoCorreccion? ctx = null) =>
        PlantillaCorreccion.De(entidad).Interpretar(Campo(entidad, clave), celda, Registro(actual), ctx ?? new ContextoCorreccion());

    [Theory]
    [InlineData("1500", 1500)]
    [InlineData("1500,50", 1500.50)]
    [InlineData("1.500,50", 1500.50)]
    [InlineData("$ 2.000,00", 2000)]
    public void LeerImporte_AceptaLoMismoQueElFormulario(string celda, double esperado)
    {
        Assert.Null(PlantillaCorreccion.LeerImporte(celda, out var valor));
        Assert.Equal((decimal)esperado, valor);
    }

    [Theory]
    [InlineData("1.500", "ambiguo")]
    [InlineData("1,500", "ambiguo")]
    [InlineData("mil", "no es un importe")]
    public void LeerImporte_RechazaLoAmbiguoOLoQueNoEsUnImporte(string celda, string mensaje) =>
        Assert.Contains(mensaje, PlantillaCorreccion.LeerImporte(celda, out _));

    [Theory]
    [InlineData("7,79123E+12", true)]
    [InlineData("2.0401E+10", true)]
    [InlineData("7791234567898", false)]
    [InlineData("20-40000007-1", false)]
    public void NotacionCientifica_SeReconoce(string celda, bool esperado) =>
        Assert.Equal(esperado, PlantillaCorreccion.EsNotacionCientifica(celda));

    [Fact]
    public void Igual_NoCuentaComoCambio_LoQueSoloCambiaDeFormato()
    {
        var proveedores = PlantillaCorreccion.De(EntidadMaestra.Proveedor);
        var productos = PlantillaCorreccion.De(EntidadMaestra.Producto);

        // Excel pierde los ceros de adelante y los guiones: sigue siendo el mismo número.
        Assert.True(proveedores.Igual(Campo(EntidadMaestra.Proveedor, "Cuit"), "0", "00-00000000-0"));
        Assert.True(proveedores.Igual(Campo(EntidadMaestra.Proveedor, "Email"), "VENTAS@EJEMPLO.COM", "ventas@ejemplo.com"));
        Assert.True(productos.Igual(new CampoCorreccion("Importe", "Importe", TipoCampoCorreccion.Importe), "1500,00", "1500"));
        Assert.True(productos.Igual(Campo(EntidadMaestra.Producto, "CodigoBarras"),
            "7791234567898 | 7790001001238", "7790001001238 | 7791234567898"));

        Assert.False(proveedores.Igual(Campo(EntidadMaestra.Proveedor, "Cuit"), "20-40000007-1", "00-00000000-0"));
        Assert.False(proveedores.Igual(Campo(EntidadMaestra.Proveedor, "RazonSocial"), "acme sa", "ACME SA"));
        Assert.False(productos.Igual(Campo(EntidadMaestra.Producto, "CodigoBarras"), "7791234567898", "7790001001238 | 7791234567898"));
    }

    [Fact]
    public void QuitarElAreaProvisional_DeUnTelefono_EsUnCambio()
    {
        var clientes = PlantillaCorreccion.De(EntidadMaestra.Cliente);
        var telefono = Campo(EntidadMaestra.Cliente, "Telefono");

        Assert.False(clientes.Igual(telefono, "401234", "000 401234"));
        Assert.True(clientes.Igual(telefono, "000 401234", "000401234"));
        // Fuera del área provisional, los ceros que Excel saca siguen sin ser un cambio.
        Assert.True(clientes.Igual(telefono, "2226401234", "02226 401234"));
    }

    // Teléfono del cliente con el área en su propia columna: el número solo pierde espacios y guiones; el área queda tal cual.
    private static Interpretacion InterpretarTelefono(string clave, string celda, string? areaGuardada = null)
    {
        var plantilla = PlantillaCorreccion.De(EntidadMaestra.Cliente);
        var registro = new RegistroCorregible
        {
            Id = 1, Version = [1], Nombre = "Registro", Activo = true, Entidad = new Cliente { CodigoArea = areaGuardada },
            Valores = new Dictionary<string, string>
            {
                ["CodigoArea"] = areaGuardada ?? string.Empty,
                ["CodigoAreaAlternativo"] = areaGuardada ?? string.Empty,
            },
        };
        return plantilla.Interpretar(Campo(EntidadMaestra.Cliente, clave), celda, registro, new ContextoCorreccion());
    }

    [Theory]
    [InlineData("Telefono", "555-123", "555123")]
    [InlineData("Telefono", "15 5551 2345", "1555512345")]
    [InlineData("Telefono", "1555512345", "1555512345")]
    [InlineData("TelefonoAlternativo", "5551 23", "555123")]
    [InlineData("Telefono", "12345678901", "12345678901")]
    [InlineData("CodigoArea", "000", "000")]
    [InlineData("CodigoArea", "0221", "0221")]
    [InlineData("CodigoArea", "11", "11")]
    [InlineData("CodigoArea", "02226", "02226")]
    [InlineData("CodigoAreaAlternativo", "2 271", "2271")]
    public void Telefono_DelCliente_SoloSeLeQuitanEspaciosYGuiones(string clave, string celda, string esperado)
    {
        var lectura = InterpretarTelefono(clave, celda);

        Assert.Null(lectura.Error);
        Assert.Equal(esperado, lectura.Valor);
    }

    [Theory]
    [InlineData("Telefono", "ABC123456")]
    [InlineData("Telefono", "12345")]
    [InlineData("Telefono", "000 555123")]
    [InlineData("Telefono", "-")]
    [InlineData("CodigoArea", "-")]
    public void Telefono_DelCliente_LoQueNoSePuedeLeer_SeRechazaEnSuColumna(string clave, string celda) =>
        Assert.NotNull(InterpretarTelefono(clave, celda).Error);

    [Fact]
    public void CodigoArea_El000NoReemplazaUnAreaReal_PeroSiCompletaUnaVaciaOUnaPendiente()
    {
        Assert.Contains("2226", InterpretarTelefono("CodigoArea", "000", areaGuardada: "2226").Error);
        Assert.Null(InterpretarTelefono("CodigoArea", "000", areaGuardada: null).Error);
        Assert.Null(InterpretarTelefono("CodigoArea", "2226", areaGuardada: "000").Error);
    }

    [Fact]
    public void Telefono_DelCliente_LoMismoConOtroFormato_NoEsUnCambio_YNormalizarSeparadoresSi()
    {
        var clientes = PlantillaCorreccion.De(EntidadMaestra.Cliente);
        var telefono = Campo(EntidadMaestra.Cliente, "Telefono");
        var area = Campo(EntidadMaestra.Cliente, "CodigoArea");

        // Volver a subir lo que se exportó no cambia nada.
        Assert.True(clientes.Igual(telefono, "555-123", "555-123"));
        Assert.True(clientes.Igual(telefono, "555123", "555123"));
        Assert.True(clientes.Igual(area, "000", "000"));
        // Excel le saca los ceros de adelante a un área: no es un cambio.
        Assert.True(clientes.Igual(area, "0", "000"));
        Assert.True(clientes.Igual(area, "221", "0221"));
        // Quitar los separadores guardados sí es un cambio, para poder corregirlos con la planilla.
        Assert.False(clientes.Igual(telefono, "555123", "555-123"));
        Assert.False(clientes.Igual(area, "2226", "000"));
    }

    [Fact]
    public void Producto_LaCorreccionNoTraeCostoNiPrecio()
    {
        // Q-11.3 (T5): el costo y el precio de venta se cambian con la planilla de precios (vista previa, evento de precios y deshacer).
        var claves = PlantillaCorreccion.De(EntidadMaestra.Producto).Campos.Select(c => c.Clave).ToList();

        Assert.DoesNotContain("PrecioCompra", claves);
        Assert.DoesNotContain("PrecioVenta", claves);
        Assert.DoesNotContain(PlantillaCorreccion.De(EntidadMaestra.Producto).Campos, c => c.EsImporte);
        Assert.Equal(new[] { "Subcategoria", "CodigoBarras" }, claves);
    }

    [Fact]
    public void Cliente_RechazaLosValoresProvisionales_YLaCondicionSinDeterminar()
    {
        var cliente = new Cliente { Domicilio = ValoresProvisionales.DomicilioCliente };

        Assert.Contains("provisional", Interpretar(EntidadMaestra.Cliente, "Domicilio", "Sin Domicilio", cliente).Error);
        Assert.Contains("000", Interpretar(EntidadMaestra.Cliente, "Telefono", "000 401234", cliente).Error);
        Assert.NotNull(Interpretar(EntidadMaestra.Cliente, "CondicionIva", "Pendiente de determinar", cliente).Error);
        Assert.Equal("Belgrano 742", Interpretar(EntidadMaestra.Cliente, "Domicilio", "Belgrano 742", cliente).Valor);
        Assert.Equal("Responsable Inscripto", Interpretar(EntidadMaestra.Cliente, "CondicionIva", "responsable inscripto", cliente).Valor);
    }

    [Fact]
    public void Proveedor_ValidaElCuit_ConSuDigitoVerificador_YQueNoLoTengaOtro()
    {
        var proveedor = new Proveedor { Id = 1, Cuit = ValoresProvisionales.CuitProveedor, RazonSocial = "Acme SA" };
        var ctx = new ContextoCorreccion();
        ctx.ProveedorPorCuit["20123456786"] = 99;

        Assert.Contains("provisional", Interpretar(EntidadMaestra.Proveedor, "Cuit", "00-00000000-0", proveedor, ctx).Error);
        Assert.Contains("dígito verificador", Interpretar(EntidadMaestra.Proveedor, "Cuit", "20-12345678-0", proveedor, ctx).Error);
        Assert.Contains("Otro proveedor", Interpretar(EntidadMaestra.Proveedor, "Cuit", "20-12345678-6", proveedor, ctx).Error);
        Assert.Equal("30-12345678-1", Interpretar(EntidadMaestra.Proveedor, "Cuit", "30123456781", proveedor, ctx).Valor);
    }

    [Fact]
    public void Producto_ExigeEanValido_YUnaSubcategoriaDeSuCategoria()
    {
        var producto = new Producto { Id = 1, CategoriaId = 10 };
        var ctx = new ContextoCorreccion();
        ctx.SubcategoriaPorCodigo["CAT0002"] = (2, 10);
        ctx.SubcategoriaPorCodigo["CAT0009"] = (9, 20);

        Assert.Contains("inválido", Interpretar(EntidadMaestra.Producto, "CodigoBarras", "7791234567890", producto, ctx).Error);
        Assert.Equal("7791234567898 | 7790001001238",
            Interpretar(EntidadMaestra.Producto, "CodigoBarras", "7791234567898|7790001001238|7791234567898", producto, ctx).Valor);
        Assert.Equal("CAT0002", Interpretar(EntidadMaestra.Producto, "Subcategoria", "cat0002", producto, ctx).Valor);
        Assert.Contains("no es de la categoría", Interpretar(EntidadMaestra.Producto, "Subcategoria", "CAT0009", producto, ctx).Error);
        Assert.Contains("No hay una subcategoría", Interpretar(EntidadMaestra.Producto, "Subcategoria", "CAT9999", producto, ctx).Error);
    }

    [Fact]
    public void Encabezados_NoIncluyenEstadoNiLimites_SoloLasColumnasDeCorreccion()
    {
        foreach (var entidad in Enum.GetValues<EntidadMaestra>())
        {
            var encabezados = CorreccionCsvService.Encabezados(entidad);
            Assert.Equal("Id", encabezados[0]);
            Assert.Equal(CorreccionCsvService.EncabezadoControl, encabezados[^1]);
            Assert.DoesNotContain(encabezados, e => e.Contains("Límite", StringComparison.OrdinalIgnoreCase)
                || e.Contains("Activo", StringComparison.OrdinalIgnoreCase) || e.Contains("Saldo", StringComparison.OrdinalIgnoreCase));
        }
    }
}
