using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.CalidadDatos;
using TheBuryProject.Tests.Helpers;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// Reglas de Calidad de datos sobre registros sintéticos: cada regla en su caso positivo y negativo, y el catálogo
/// coherente con lo que el evaluador puede producir.
/// </summary>
public class EvaluadorCalidadTests
{
    private static Cliente ClienteCompleto() => new()
    {
        Id = 1, TipoDocumento = "DNI", NumeroDocumento = "30123456", Apellido = "Perez", Nombre = "Ana",
        Domicilio = "Belgrano 123", Localidad = "Ciudad", Provincia = "Buenos Aires", CodigoPostal = "1740",
        CodigoArea = "2226", Telefono = "401234", Email = "ana@example.com", CondicionIva = CondicionIvaCliente.ConsumidorFinal,
    };

    private static List<string> Reglas(IEnumerable<HallazgoCalidad> hallazgos) => hallazgos.Select(h => h.Regla).ToList();

    [Fact]
    public void Cliente_Completo_NoTieneHallazgos() =>
        Assert.Empty(EvaluadorCalidad.Cliente(ClienteCompleto(), new ContextoEvaluacion()));

    [Fact]
    public void Cliente_ConValoresProvisionales_LosMarcaTodos()
    {
        var c = ClienteCompleto();
        c.Domicilio = ValoresProvisionales.DomicilioCliente;
        // Formato de antes (el 000 dentro del número) en el principal y el área 000 nueva en el alternativo.
        c.CodigoArea = null;
        c.Telefono = "000 401234";
        c.CodigoAreaAlternativo = "000";
        c.TelefonoAlternativo = "405678";
        c.CondicionIva = CondicionIvaCliente.PendienteDeterminar;

        var hallazgos = EvaluadorCalidad.Cliente(c, new ContextoEvaluacion()).ToList();

        Assert.Contains(hallazgos, h => h is { Regla: "CLI-DOM-PROVISIONAL", Campo: "Domicilio" });
        Assert.Contains(hallazgos, h => h is { Regla: "CLI-TEL-AREA-PROVISIONAL", Campo: "Telefono" });
        Assert.Contains(hallazgos, h => h is { Regla: "CLI-TEL-AREA-PROVISIONAL", Campo: "CodigoAreaAlternativo" });
        Assert.Contains(hallazgos, h => h is { Regla: "CLI-IVA-PENDIENTE", Campo: "CondicionIva" });
        Assert.DoesNotContain(hallazgos, h => h.Regla == "CLI-TEL-INVALIDO");
    }

    [Fact]
    public void Cliente_DatosFaltantesOInvalidos()
    {
        var c = ClienteCompleto();
        c.Localidad = " ";
        c.Provincia = "Narnia";
        c.CodigoPostal = "17";
        c.Telefono = null!;
        c.CodigoArea = null;
        c.CodigoAreaAlternativo = "11";
        c.TelefonoAlternativo = "12";
        c.Email = "sin-arroba";
        c.NumeroDocumento = "12";
        c.CuilCuit = "20123456780";

        var hallazgos = EvaluadorCalidad.Cliente(c, new ContextoEvaluacion()).ToList();
        var reglas = Reglas(hallazgos);

        Assert.Contains("CLI-LOC-FALTANTE", reglas);
        Assert.Contains("CLI-PROV-DESCONOCIDA", reglas);
        Assert.Contains("CLI-CP-INVALIDO", reglas);
        Assert.Contains("CLI-TEL-FALTANTE", reglas);
        Assert.Contains(hallazgos, h => h is { Regla: "CLI-TEL-LONGITUD", Campo: "TelefonoAlternativo" });
        Assert.DoesNotContain("CLI-TEL-INVALIDO", reglas);
        Assert.Contains("CLI-EMAIL-INVALIDO", reglas);
        Assert.Contains("CLI-DOC-INVALIDO", reglas);
        Assert.Contains("CLI-CUIL-INVALIDO", reglas);
    }

    // Cada teléfono se revisa por separado: área y número en sus campos (Helpers/TelefonoCliente). «c» es el campo del área y
    // «n» el del número; la misma tabla vale para el principal y para el alternativo.
    [Theory]
    [InlineData("2226", "401234", "")]
    [InlineData("11", "1555512345", "")]
    [InlineData("000", "401234", "CLI-TEL-AREA-PROVISIONAL:c")]
    [InlineData(null, "000 401234", "CLI-TEL-AREA-PROVISIONAL:n")]
    [InlineData(null, "401234", "CLI-TEL-AREA-FALTANTE:c")]
    [InlineData("2226", null, "CLI-TEL-NUMERO-FALTANTE:n")]
    [InlineData("22a6", "401234", "CLI-TEL-AREA-CARACTERES:c")]
    [InlineData("2", "401234", "CLI-TEL-AREA-LONGITUD:c")]
    [InlineData("02226", "401234", "CLI-TEL-AREA-LONGITUD:c")]
    [InlineData("2226", "401234A", "CLI-TEL-CARACTERES:n")]
    [InlineData("2226", "555-123", "CLI-TEL-SEPARADORES:n")]
    [InlineData("2226", "15 5551 2345", "CLI-TEL-SEPARADORES:n")]
    [InlineData("2226", "12345", "CLI-TEL-LONGITUD:n")]
    [InlineData("2226", "12345678901", "CLI-TEL-LONGITUD:n")]
    [InlineData(null, "02226-15551234", "CLI-TEL-AREA-FALTANTE:c,CLI-TEL-SEPARADORES:n,CLI-TEL-LONGITUD:n")]
    public void Cliente_CadaTelefono_SeRevisaPorSeparado(string? area, string? numero, string esperado)
    {
        foreach (var alternativo in new[] { false, true })
        {
            var c = ClienteCompleto();
            if (alternativo) { c.CodigoAreaAlternativo = area; c.TelefonoAlternativo = numero; }
            else { c.CodigoArea = area; c.Telefono = numero!; }
            var (campoArea, campoNumero) = alternativo ? ("CodigoAreaAlternativo", "TelefonoAlternativo") : ("CodigoArea", "Telefono");

            var telefonos = EvaluadorCalidad.Cliente(c, new ContextoEvaluacion())
                .Where(h => h.Regla.StartsWith("CLI-TEL-", StringComparison.Ordinal) && h.Regla != "CLI-TEL-FALTANTE")
                .Select(h => $"{h.Regla}:{(h.Campo == campoArea ? "c" : h.Campo == campoNumero ? "n" : h.Campo)}")
                .ToList();

            var esperadas = esperado.Length == 0 ? new List<string>() : esperado.Split(',').ToList();
            Assert.Equal(esperadas, telefonos);
        }
    }

    [Fact]
    public void Cliente_SinNingunTelefono_SoloFaltaElTelefono_YElAlternativoVacioNoEsInconsistencia()
    {
        var c = ClienteCompleto();
        c.CodigoArea = null;
        c.Telefono = null!;

        var reglas = Reglas(EvaluadorCalidad.Cliente(c, new ContextoEvaluacion()));

        Assert.Equal(new[] { "CLI-TEL-FALTANTE" }, reglas.Where(r => r.StartsWith("CLI-TEL-", StringComparison.Ordinal)));
    }

    [Fact]
    public void Cliente_SoloElArea_NoEsFaltaDeTelefono_SinoNumeroFaltante()
    {
        var c = ClienteCompleto();
        c.Telefono = null!;

        var reglas = Reglas(EvaluadorCalidad.Cliente(c, new ContextoEvaluacion()));

        Assert.DoesNotContain("CLI-TEL-FALTANTE", reglas);
        Assert.Contains("CLI-TEL-NUMERO-FALTANTE", reglas);
    }

    [Fact]
    public void Cliente_CuilSinCargar_NoEsInvalido()
    {
        var c = ClienteCompleto();
        c.CuilCuit = "00" + c.NumeroDocumento.PadLeft(8, '0') + "0";
        Assert.DoesNotContain("CLI-CUIL-INVALIDO", Reglas(EvaluadorCalidad.Cliente(c, new ContextoEvaluacion())));
    }

    [Theory]
    [InlineData("Juan 4012345", true)]
    [InlineData("Ferretería 12345", true)]
    [InlineData("Suc. 12 Local 345", false)]
    [InlineData("Proveedor 2000 SA", false)]
    public void Proveedor_RazonSocialConNumeroDeCincoDigitosSeguidos_EsSospechosa(string razon, bool sospechosa)
    {
        var p = new Proveedor { Id = 1, Cuit = ValoresProvisionales.CuitProveedor, RazonSocial = razon, Direccion = "Calle 1" };
        var reglas = Reglas(EvaluadorCalidad.Proveedor(p, new ContextoEvaluacion()));
        Assert.Equal(sospechosa, reglas.Contains("PRV-RAZON-INVALIDA"));
    }

    [Fact]
    public void Cliente_ProvinciaSinTilde_EsConocida()
    {
        var c = ClienteCompleto();
        c.Provincia = "cordoba";
        Assert.DoesNotContain("CLI-PROV-DESCONOCIDA", Reglas(EvaluadorCalidad.Cliente(c, new ContextoEvaluacion())));
    }

    // ---- Q-44: localidad y provincia contra la lista oficial ----

    private static HallazgoCalidad? Ubicacion(string? localidad, string? provincia, bool conLista = true)
    {
        var c = ClienteCompleto();
        c.Localidad = localidad;
        c.Provincia = provincia;
        var ctx = new ContextoEvaluacion { Geografia = conLista ? CatalogoGeograficoPrueba.Catalogo() : null };
        return EvaluadorCalidad.Cliente(c, ctx).SingleOrDefault(h => h.Regla.StartsWith("CLI-LOC-") || h.Regla == "CLI-PROV-DESCONOCIDA");
    }

    [Fact]
    public void Localidad_EscritaComoEnLaLista_NoTieneHallazgos()
    {
        Assert.Null(Ubicacion("San Miguel del Monte", "Buenos Aires"));
        Assert.Null(Ubicacion("Palermo", "CABA"));
    }

    [Fact]
    public void Localidad_EscritaDistinto_EsUnAvisoConElNombreOficial()
    {
        var h = Ubicacion("SAN MIGUEL DEL MONTE", "Buenos Aires");

        Assert.Equal("CLI-LOC-ESCRITURA", h?.Regla);
        Assert.Equal("Localidad", h?.Campo);
        Assert.Contains("«San Miguel del Monte»", h?.Detalle);
    }

    [Theory]
    [InlineData("MONTE", "Buenos Aires", "partido")]
    [InlineData("Palermo", "Buenos Aires", "Ciudad Autónoma de Buenos Aires")]
    [InlineData("Udaondo", "Buenos Aires", "lista oficial de Buenos Aires")]
    [InlineData("Concepción", null, "más de una provincia")]
    public void Localidad_QueNoFiguraAsi_EsParaRevisar_SinRepetirLoCargado(string localidad, string? provincia, string detalle)
    {
        var h = Ubicacion(localidad, provincia);

        Assert.Equal("CLI-LOC-NO-OFICIAL", h?.Regla);
        Assert.Contains(detalle, h?.Detalle);
        Assert.DoesNotContain(localidad, h?.Detalle ?? "", StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void SinLista_LasReglasDeLocalidadNoOpinan()
    {
        Assert.Null(Ubicacion("SAN MIGUEL DEL MONTE", "Buenos Aires", conLista: false));
        Assert.Null(Ubicacion("Godoy Cruz", "Mendoza"));
        // Una localidad única en el país sin provincia se corrige sola: no es un hallazgo.
        Assert.Null(Ubicacion("Lobos", null));
    }

    [Theory]
    [InlineData("CABA", false)]
    [InlineData("Capital Federal", false)]
    [InlineData("Tierra del Fuego", false)]
    [InlineData("Narnia", true)]
    public void Provincia_ConOtroNombreConocido_NoEsDesconocida(string provincia, bool desconocida)
    {
        var c = ClienteCompleto();
        c.Provincia = provincia;
        Assert.Equal(desconocida, Reglas(EvaluadorCalidad.Cliente(c, new ContextoEvaluacion())).Contains("CLI-PROV-DESCONOCIDA"));
    }

    [Fact]
    public void Proveedor_CuitProvisional_NoSeInformaComoInvalido()
    {
        var p = new Proveedor { Id = 1, Cuit = ValoresProvisionales.CuitProveedor, RazonSocial = "Proveedor SA", Direccion = "Calle 1" };
        var reglas = Reglas(EvaluadorCalidad.Proveedor(p, new ContextoEvaluacion()));
        Assert.Equal(new[] { "PRV-CUIT-PROVISIONAL" }, reglas);
    }

    [Fact]
    public void Proveedor_CuitConVerificadorMal_RazonConNumeros_SinDireccion()
    {
        var p = new Proveedor { Id = 1, Cuit = "20123456780", RazonSocial = "Juan 4012345", Telefono = "000 401234", Email = "x" };
        var reglas = Reglas(EvaluadorCalidad.Proveedor(p, new ContextoEvaluacion()));
        Assert.Contains("PRV-CUIT-INVALIDO", reglas);
        Assert.Contains("PRV-RAZON-INVALIDA", reglas);
        Assert.Contains("PRV-DIR-FALTANTE", reglas);
        Assert.Contains("PRV-TEL-AREA-PROVISIONAL", reglas);
        Assert.Contains("PRV-EMAIL-INVALIDO", reglas);
    }

    [Fact]
    public void Proveedor_EnUnGrupoDeDuplicados_EsPosibleDuplicado_YSoloAdvierte()
    {
        var p = new Proveedor { Id = 1, Cuit = "30123456781", RazonSocial = "Proveedor SA", Direccion = "Calle 1" };
        var ctx = new ContextoEvaluacion();
        Assert.Empty(EvaluadorCalidad.Proveedor(p, ctx));

        ctx.Duplicados.Add(1);
        Assert.Equal(new[] { "PRV-POSIBLE-DUPLICADO" }, Reglas(EvaluadorCalidad.Proveedor(p, ctx)));

        // «Un posible duplicado se guarda y se marca»: no restringe ninguna operación.
        var regla = CatalogoReglasCalidad.Buscar("PRV-POSIBLE-DUPLICADO");
        Assert.NotNull(regla);
        Assert.Equal(EntidadMaestra.Proveedor, regla.Entidad);
        Assert.Equal("RazonSocial", regla.Campo);
        Assert.Equal(GravedadInconsistencia.Advertencia, regla.Gravedad);
        Assert.Null(regla.Restringe);
        Assert.False(regla.DeOrigen);
    }

    [Fact]
    public void Producto_ReglasDeOrigen_SiguenMientrasElPrecioNoCambie()
    {
        var p = new Producto { Id = 7, Nombre = "Heladera", PrecioCompra = 0m, PrecioVenta = 100m };
        var ctx = new ContextoEvaluacion();
        ctx.OrigenPorId[7] = new DatosOrigenRegistro
        {
            Importado = { ["precio_venta"] = "100.00" },
            Reglas = { "PRD-PRECIO-DESACTUALIZADO", "PRD-SUBCAT-FALTANTE" },
        };

        var reglas = Reglas(EvaluadorCalidad.Producto(p, ctx));
        Assert.Contains("PRD-COSTO-PENDIENTE", reglas);
        Assert.Contains("PRD-PRECIO-DESACTUALIZADO", reglas);
        Assert.Contains("PRD-SUBCAT-FALTANTE", reglas);
        Assert.DoesNotContain("PRD-PRECIO-ANOMALO-ORIGEN", reglas);

        p.PrecioVenta = 120m;
        p.SubcategoriaId = 3;
        p.PrecioCompra = 80m;
        Assert.Empty(EvaluadorCalidad.Producto(p, ctx));
    }

    [Fact]
    public void Producto_SinVinculoDeOrigen_NoTieneReglasDeOrigen()
    {
        var p = new Producto { Id = 7, Nombre = "Heladera", PrecioCompra = 50m, PrecioVenta = 100m };
        Assert.Empty(EvaluadorCalidad.Producto(p, new ContextoEvaluacion()));
    }

    [Fact]
    public void Producto_CodigoDeBarras_InvalidoYDuplicado()
    {
        var p = new Producto { Id = 7, Nombre = "Heladera", PrecioCompra = 50m, PrecioVenta = 100m };
        var ctx = new ContextoEvaluacion();
        ctx.CodigosBarrasPorProducto[7] = new List<string> { "7790001000019" };
        Assert.Empty(EvaluadorCalidad.Producto(p, ctx));

        ctx.CodigosBarrasPorProducto[7] = new List<string> { "7790001000014" };
        ctx.CodigoBarrasDuplicado.Add(7);
        var reglas = Reglas(EvaluadorCalidad.Producto(p, ctx));
        Assert.Contains("PRD-CODBARRAS-INVALIDO", reglas);
        Assert.Contains("PRD-CODBARRAS-DUPLICADO", reglas);
    }

    [Theory]
    [InlineData("7790001000019", true)]
    [InlineData("7790001000014", false)]
    [InlineData("036000291452", true)]
    [InlineData("96385074", true)]
    [InlineData("12345", false)]
    [InlineData("779000100001X", false)]
    public void CodigoBarras_Verificador(string codigo, bool valido) =>
        Assert.Equal(valido, CodigoBarras.EsValido(codigo));

    [Fact]
    public void Categoria_ActivaConPadreInactivo()
    {
        var ctx = new ContextoEvaluacion();
        ctx.CategoriaActivaPorId[1] = false;
        var hija = new Categoria { Id = 2, Nombre = "Hija", ParentId = 1, Activo = true };
        Assert.Contains("CAT-PADRE-INACTIVO", Reglas(EvaluadorCalidad.Categoria(hija, ctx)));
        hija.Activo = false;
        Assert.Empty(EvaluadorCalidad.Categoria(hija, ctx));
    }

    [Fact]
    public void Catalogo_CodigosUnicos_YCadaReglaEsDeSuEntidad()
    {
        Assert.Equal(CatalogoReglasCalidad.Todas.Count, CatalogoReglasCalidad.Todas.Select(r => r.Codigo).Distinct().Count());
        foreach (var r in CatalogoReglasCalidad.Todas)
        {
            var prefijo = r.Entidad switch
            {
                EntidadMaestra.Cliente => "CLI-", EntidadMaestra.Proveedor => "PRV-", EntidadMaestra.Producto => "PRD-",
                EntidadMaestra.Categoria => "CAT-", EntidadMaestra.Marca => "MAR-", _ => "?"
            };
            Assert.StartsWith(prefijo, r.Codigo);
        }
    }
}
