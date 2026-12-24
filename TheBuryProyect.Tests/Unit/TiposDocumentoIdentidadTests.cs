using System.ComponentModel.DataAnnotations;
using AutoMapper;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.Documentos;
using TheBuryProject.Validation;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// Tipos de documento de identidad (DNI, LE, LC, CI, Pasaporte, Documento extranjero, CUIT, CUIL y CDI): la regla de cada
/// uno (tabla del propietario, 2026-12-23), la normalización con la que se guardan, el CUIL del cliente según el tipo y los
/// textos con los que se muestran e imprimen. Un DNI y un tipo vacío siguen dando exactamente lo mismo que antes.
/// </summary>
public class TiposDocumentoIdentidadTests
{
    // ---- Regla de cada tipo (sobre el número normalizado) ----

    [Theory]
    [InlineData("DNI", "30123456", true)]
    [InlineData("DNI", "1234567", true)]
    [InlineData("DNI", "123456", false)]
    [InlineData("DNI", "123456789", false)]
    [InlineData("DNI", "1234567A", false)]
    [InlineData("LE", "5234567", true)]
    [InlineData("LE", "1", true)]
    [InlineData("LE", "123456789", false)]
    [InlineData("LC", "3456789", true)]
    [InlineData("LC", "3456A89", false)]
    [InlineData("CI", "1234567", true)]
    [InlineData("CI", "X", true)]
    [InlineData("CI", "ABCDEFGHIJ1234567890", true)]
    [InlineData("CI", "ABCDEFGHIJ12345678901", false)]
    [InlineData("PASAPORTE", "AAA123456", true)]
    [InlineData("PASAPORTE", "AB1", true)]
    [InlineData("PASAPORTE", "A1", false)]
    [InlineData("PASAPORTE", "AAA-123", true)]      // el guion se quita al normalizar
    [InlineData("PASAPORTE", "AAA#123", false)]
    [InlineData("EXTRANJERO", "AB1234567", true)]
    [InlineData("EXTRANJERO", "AB", false)]
    [InlineData("CUIT", "20123456786", true)]
    [InlineData("CUIT", "20-12345678-6", true)]
    [InlineData("CUIT", "20123456780", false)]       // verificador incorrecto
    [InlineData("CUIL", "20123456786", true)]
    [InlineData("CUIL", "2012345678", false)]
    [InlineData("CDI", "20123456780", true)]         // CDI: solo 11 números, sin verificador
    [InlineData("CDI", "2012345678A", false)]
    [InlineData(null, "30123456", true)]             // sin tipo = DNI
    [InlineData("", "123", false)]
    public void Validar_AplicaLaReglaDeCadaTipo(string? tipo, string numero, bool valido)
    {
        Assert.Equal(valido, TiposDocumentoIdentidad.Validar(tipo, numero) is null);
    }

    [Fact]
    public void Validar_EnMinusculas_EsElMismoTipo_YUnTipoDesconocidoSeRechaza()
    {
        Assert.Null(TiposDocumentoIdentidad.Validar("pasaporte", "aaa123456"));
        Assert.Contains("no es válido", TiposDocumentoIdentidad.Validar("XYZ", "123"));
    }

    [Fact]
    public void Validar_ElMensajeDiceLaReglaYUnEjemplo()
    {
        Assert.Equal("El número de documento (DNI) debe tener 7 u 8 números. Ejemplo: 30123456.",
            TiposDocumentoIdentidad.Validar("DNI", "123"));
        Assert.Equal("El documento del titular (Pasaporte) debe tener de 3 a 20 letras o números. Ejemplo: AAA123456.",
            TiposDocumentoIdentidad.Validar("PASAPORTE", "A", "documento del titular"));
    }

    [Theory]
    [InlineData("30.123.456", "30123456")]
    [InlineData(" aaa 123 ", "AAA123")]
    [InlineData("20-12345678-6", "20123456786")]
    [InlineData("ab/12_3", "AB123")]
    [InlineData(null, "")]
    public void Normalizar_QuitaSeparadoresYPasaAMayusculas(string? numero, string esperado)
    {
        Assert.Equal(esperado, TiposDocumentoIdentidad.Normalizar(numero));
    }

    [Fact]
    public void Catalogo_TieneLosNueveTipos_YLosCodigosAnterioresNoCambian()
    {
        Assert.Equal(new[] { "DNI", "LE", "LC", "CI", "PASAPORTE", "EXTRANJERO", "CUIT", "CUIL", "CDI" },
            TiposDocumentoIdentidad.Todos.Select(t => t.Codigo));
        Assert.All(TiposDocumentoIdentidad.Todos, t => Assert.True(t.Codigo.Length <= TiposDocumentoIdentidad.LargoMaximo));
        Assert.All(TiposDocumentoIdentidad.Todos, t => Assert.True(t.EsValido(t.Ejemplo), $"El ejemplo de {t.Codigo} no cumple su regla."));
    }

    // ---- Textos ----

    [Theory]
    [InlineData("DNI", "30123456", "DNI", "D.N.I.", "30.123.456")]
    [InlineData(null, "30123456", "DNI", "D.N.I.", "30.123.456")]
    [InlineData("LE", "5234567", "LE", "L.E.", "5.234.567")]
    [InlineData("LC", "345", "LC", "L.C.", "345")]
    [InlineData("CI", "1234567", "CI", "C.I.", "1234567")]
    [InlineData("PASAPORTE", "AAA123456", "Pasaporte", "Pasaporte", "AAA123456")]
    [InlineData("EXTRANJERO", "AB1234567", "Doc. extranjero", "Documento extranjero", "AB1234567")]
    [InlineData("CUIT", "20123456786", "CUIT", "CUIT", "20123456786")]
    [InlineData("CDI", "20123456780", "CDI", "CDI", "20123456780")]
    [InlineData("OTRO", "X1", "OTRO", "OTRO", "X1")]  // un tipo viejo fuera de la lista se muestra tal cual
    public void Textos_SegunElTipo(string? tipo, string numero, string abreviatura, string impreso, string paraMostrar)
    {
        Assert.Equal(abreviatura, TiposDocumentoIdentidad.Abreviatura(tipo));
        Assert.Equal(impreso, DocumentoContextoBuilder.TipoDocumentoTexto(tipo));
        Assert.Equal(paraMostrar, DocumentoContextoBuilder.NumeroDocumentoTexto(tipo, numero));
    }

    [Fact]
    public void ToDisplayName_UsaLaAbreviaturaDelTipo_YQuitarSufijoLoSaca()
    {
        var pasaporte = new Cliente { Apellido = "Smith", Nombre = "John", TipoDocumento = "PASAPORTE", NumeroDocumento = "AAA123456" };
        var dni = new Cliente { Apellido = "Pérez", Nombre = "Juan", TipoDocumento = "DNI", NumeroDocumento = "30123456" };

        Assert.Equal("Smith, John - Pasaporte: AAA123456", pasaporte.ToDisplayName());
        Assert.Equal("Pérez, Juan - DNI: 30123456", dni.ToDisplayName());
        Assert.Equal("Smith, John", ClienteFormatting.QuitarSufijoDocumento(pasaporte.ToDisplayName(), "AAA123456"));
        Assert.Equal("Pérez, Juan", ClienteFormatting.QuitarSufijoDocumento(dni.ToDisplayName(), "30123456"));
    }

    // ---- CUIL/CUIT del cliente según el tipo ----

    private static List<ValidationResult> Validar(object model)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true);
        return results;
    }

    /// <summary>Errores del documento y del CUIL (los demás campos obligatorios del cliente no hacen a estas pruebas).</summary>
    private static List<ValidationResult> ErroresDeDocumento(ClienteViewModel vm) =>
        Validar(vm).Where(r => r.MemberNames.Any(m => m is nameof(ClienteViewModel.NumeroDocumento) or nameof(ClienteViewModel.TipoDocumento)
            or nameof(ClienteViewModel.CuilPrefijo) or nameof(ClienteViewModel.CuilVerificador) or nameof(ClienteViewModel.CuilCuitLibre))).ToList();

    private static ClienteViewModel Cliente(string tipo, string numero) => new()
    {
        TipoDocumento = tipo,
        NumeroDocumento = numero,
        Apellido = "Pérez",
        Nombre = "Juan",
        Domicilio = "Calle 1",   // obligatorio: sin él DataAnnotations no llega a Validate() (el CUIL)
        CondicionIva = CondicionIvaCliente.ConsumidorFinal,   // ídem
    };

    [Fact]
    public void Cuil_DeUnaLE_SeArmaPorPartesConCerosAdelante()
    {
        var vm = Cliente("LE", "5234567");
        vm.CuilPrefijo = "20";
        vm.CuilVerificador = "9";

        Assert.Equal("20052345679", vm.CuilCuit);
    }

    [Fact]
    public void Cuil_DeUnCuit_EsElMismoNumero_YNoSePierdeAlEditar()
    {
        // Defecto D4: un cliente con tipo CUIT perdía el CUIL al editarse (se armaba con el DNI) y no se le consultaba el BCRA.
        var entidad = new Cliente
        {
            Apellido = "Pérez", Nombre = "Juan", TipoDocumento = "CUIT", NumeroDocumento = "20123456786", CuilCuit = "20123456786",
            Domicilio = "Calle 1"
        };
        var mapper = new MapperConfiguration(cfg => cfg.AddProfile<MappingProfile>(), NullLoggerFactory.Instance).CreateMapper();

        var vm = mapper.Map<ClienteViewModel>(entidad);
        var deVuelta = mapper.Map<Cliente>(vm);

        Assert.Equal("20123456786", vm.CuilCuit);
        Assert.Equal("20123456786", deVuelta.CuilCuit);
        Assert.Empty(ErroresDeDocumento(vm));
    }

    [Fact]
    public void Cuil_DeUnPasaporte_EsElCampoLibreOpcional()
    {
        var sinCuil = Cliente("PASAPORTE", "AAA123456");
        Assert.Null(sinCuil.CuilCuit);
        Assert.Empty(ErroresDeDocumento(sinCuil));

        var conCdi = Cliente("PASAPORTE", "AAA123456");
        conCdi.CuilCuitLibre = "20-12345678-6";
        Assert.Equal("20123456786", conCdi.CuilCuit);
        Assert.Empty(ErroresDeDocumento(conCdi));

        // Si se carga, se controla el verificador: con un número mal tipeado se consultaría al BCRA por otra persona.
        var malVerificador = Cliente("PASAPORTE", "AAA123456");
        malVerificador.CuilCuitLibre = "20123456780";
        Assert.Contains(ErroresDeDocumento(malVerificador), r => r.MemberNames.Contains(nameof(ClienteViewModel.CuilCuitLibre))
            && r.ErrorMessage!.Contains("debería ser 6"));

        var malPrefijo = Cliente("PASAPORTE", "AAA123456");
        malPrefijo.CuilCuitLibre = "11123456786";
        Assert.Contains(ErroresDeDocumento(malPrefijo), r => r.MemberNames.Contains(nameof(ClienteViewModel.CuilCuitLibre)));

        var corto = Cliente("PASAPORTE", "AAA123456");
        corto.CuilCuitLibre = "2012345";
        Assert.Contains(ErroresDeDocumento(corto), r => r.MemberNames.Contains(nameof(ClienteViewModel.CuilCuitLibre)));
    }

    [Theory]
    [InlineData("PASAPORTE", "aaa123456", false)]
    [InlineData("LE", "12345", false)]
    [InlineData("CDI", "20123456780", false)]
    [InlineData("CUIT", "20123456780", true)]
    [InlineData("CI", "1234567#", true)]
    public void Cliente_NumeroDeDocumento_SeValidaSegunSuTipo(string tipo, string numero, bool invalido)
    {
        var vm = Cliente(tipo, numero);
        Assert.Equal(invalido, ErroresDeDocumento(vm).Any(r => r.MemberNames.Contains(nameof(ClienteViewModel.NumeroDocumento))));
    }

    [Fact]
    public void Cliente_NumeroDeDocumentoInvalido_ElMensajeNombraElCampoYElTipo()
    {
        var vm = Cliente("DNI", "QAZ987654");

        var error = Assert.Single(ErroresDeDocumento(vm), r => r.MemberNames.Contains(nameof(ClienteViewModel.NumeroDocumento)));

        Assert.Equal("El número de documento (DNI) debe tener 7 u 8 números. Ejemplo: 30123456.", error.ErrorMessage);
    }

    // ---- Contacto sin registrar (Cotizador y su venta) ----

    [Theory]
    [InlineData(null, "30111222", true)]
    [InlineData("DNI", "30.111.222", true)]
    [InlineData(null, "123", false)]
    [InlineData("PASAPORTE", "AAA123456", true)]
    [InlineData("PASAPORTE", "A", false)]
    [InlineData("CUIL", "20123456786", true)]
    public void ContactoLibre_ValidaElDocumentoSegunSuTipo(string? tipo, string numero, bool valido)
    {
        Assert.Equal(valido, VentaContactoLibre.Validar(true, "Juan", tipo, numero, "3415551234") is null);
    }

    [Fact]
    public void ContactoLibre_SinDocumento_PideCompletarlo()
    {
        Assert.Equal("Para vender sin registrar cliente completá nombre, documento y teléfono.",
            VentaContactoLibre.Validar(true, "Juan", null, null, "3415551234"));
    }

    [Fact]
    public void ContactoLibre_ElDniSeGuardaSinTipo_ParaQueLoAnteriorNoCambie()
    {
        Assert.Null(VentaContactoLibre.NormalizarTipo(null));
        Assert.Null(VentaContactoLibre.NormalizarTipo("dni"));
        Assert.Equal("PASAPORTE", VentaContactoLibre.NormalizarTipo("pasaporte"));
    }

    [Theory]
    [InlineData("CUIT", "20123456786", null, "20123456786")]          // cliente guardado antes: CuilCuit vacío
    [InlineData("CUIL", "20-12345678-6", "20123456786", "20123456786")]
    [InlineData("CDI", "20123456786", null, "20123456786")]
    [InlineData("DNI", "12345678", "20123456786", "20123456786")]     // DNI, LE y LC: el guardado
    [InlineData("DNI", "12345678", null, null)]
    [InlineData("PASAPORTE", "AAA123456", "27111222333", "27111222333")]
    [InlineData(null, null, null, null)]
    [InlineData("DNI", "12345678", "00123456780", null)]              // el 00…0 con que se guarda un CUIL sin cargar
    [InlineData("LE", "5234567", "00052345670", null)]
    [InlineData("DNI", "12345678", "20-12345678-6", "20123456786")]   // guardado con guiones: solo los números
    public void CuilEfectivo_ConCuitCuilOCdiEsElNumero_ConLosDemasElGuardado(string? tipo, string? numero, string? guardado, string? esperado)
    {
        Assert.Equal(esperado, CuilHelper.Efectivo(tipo, numero, guardado));
    }

    [Fact]
    public void Huella_DniOSinTipo_NoCambia_YOtroTipoSiCambia()
    {
        static Venta Venta(string? tipo) => new()
        {
            Id = 7, NombreClienteLibre = "Juan", DniClienteLibre = "30111222", TipoDocumentoClienteLibre = tipo
        };

        var sinTipo = VentaHuellaCondiciones.Calcular(Venta(null), null, null);

        // Valor fijo: el mismo que da el código anterior a los tipos de documento (03328098). Si cambia, se invalidan las
        // autorizaciones en curso de las ventas a contacto sin registrar.
        Assert.Equal("9bf56ca69028594a06e65fc16740acc5ff4a0f94d34c34bb34af3344d061a1f7", sinTipo);

        Assert.Equal(sinTipo, VentaHuellaCondiciones.Calcular(Venta("DNI"), null, null));
        Assert.NotEqual(sinTipo, VentaHuellaCondiciones.Calcular(Venta("PASAPORTE"), null, null));
    }

    // ---- Contrato de la interfaz ----

    [Fact]
    public void LasOpcionesDelTipo_NoUsanLosAtributosDelModuloDocumentos()
    {
        // data-doc-* es de Documentos: documentos-config.js busca [data-doc-ejemplo] en toda la página, y una opción con ese
        // atributo cortaba la inicialización de Configuración › Documentos › Empresa.
        var parcial = File.ReadAllText(Path.Combine(FindRepoRoot(), "Views", "Shared", "_TipoDocumentoOpciones.cshtml"));

        Assert.DoesNotContain("data-doc-", parcial);
        Assert.Contains("data-ident-ejemplo", parcial);
    }

    private static string FindRepoRoot()
    {
        var current = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (current != null)
        {
            if (File.Exists(Path.Combine(current.FullName, "TheBuryProyect.csproj")))
                return current.FullName;
            current = current.Parent;
        }

        throw new DirectoryNotFoundException("No se encontró la raíz del repositorio.");
    }
    [Theory]
    [InlineData("20123456786", true)]
    [InlineData("20-12345678-6", true)]
    [InlineData("00123456780", false)]   // CUIL sin cargar
    [InlineData("2012345678", false)]
    [InlineData(null, false)]
    public void CuilCargado_SoloOnceNumerosQueNoEmpiezanConCero(string? cuil, bool cargado)
    {
        Assert.Equal(cargado, CuilHelper.EstaCargado(cuil));
    }

    [Theory]
    [InlineData("20123456786", "12345678")]
    [InlineData("27-05234567-0", "05234567")]
    [InlineData("30712345675", null)]    // persona jurídica: no tiene documento adentro
    [InlineData("00123456780", null)]
    public void DocumentoContenido_EnElCuilDeUnaPersona(string cuil, string? documento)
    {
        Assert.Equal(documento, CuilHelper.DocumentoContenido(cuil));
    }

    [Theory]
    [InlineData("DNI", "07123456", "7123456")]
    [InlineData("DNI", "7.123.456", "7123456")]
    [InlineData("DNI", "00123456", "0123456")]   // no queda por debajo del mínimo del DNI (7)
    [InlineData("DNI", "123", "123")]            // ni agrega ceros: un número corto lo rechaza la validación
    [InlineData("DNI", "0012345678", "0012345678")]   // ni recorta uno más largo que el máximo: sigue inválido
    [InlineData("LE", "00523456", "523456")]
    [InlineData(null, "07123456", "7123456")]    // sin tipo = DNI
    [InlineData("PASAPORTE", "0ab123", "0AB123")]
    [InlineData("CUIT", "20-12345678-6", "20123456786")]
    public void NormalizarNumero_DniLeYLcSinCerosAdelante(string? tipo, string numero, string esperado)
    {
        Assert.Equal(esperado, TiposDocumentoIdentidad.NormalizarNumero(tipo, numero));
    }

    [Fact]
    public void FormasGuardadas_DeUnDni_IncluyeLasConCerosAdelante()
    {
        Assert.Equal(new[] { "7123456", "07123456" }, TiposDocumentoIdentidad.FormasGuardadas("DNI", "7123456"));
        Assert.Equal(new[] { "AB123" }, TiposDocumentoIdentidad.FormasGuardadas("PASAPORTE", "AB123"));
    }

    [Theory]
    [InlineData("DNI", "30.123.456", "30123456")]
    [InlineData("LE", "123", "00000123")]
    [InlineData("LC", "0712345", "00712345")]
    [InlineData("CUIL", "20-30123456-3", "30123456")]
    [InlineData("CUIT", "30712345671", null)]        // empresa: no lleva DNI
    [InlineData("CDI", "20301234563", null)]         // los números del medio de un CDI no son un DNI
    [InlineData("PASAPORTE", "AB123456", null)]
    [InlineData("LE", "0", null)]
    public void NumeroDePersona_SegunElTipo(string tipo, string numero, string? esperado)
        => Assert.Equal(esperado, TiposDocumentoIdentidad.NumeroDePersona(tipo, numero));

    [Fact]
    public void CuilesDePersona_SonLosCuatroPrefijosConSuVerificadorYContienenElNumero()
    {
        var cuiles = CuilHelper.CuilesDePersona("30123456").ToArray();

        Assert.Equal(new[] { "20301234563", "23301234562", "24301234569", "27301234568" }, cuiles);
        Assert.All(cuiles, c => Assert.True(CuilCuitArgentinoAttribute.EsValido(c)));
        Assert.All(cuiles, c => Assert.Equal("30123456", CuilHelper.DocumentoContenido(c)));
        Assert.Empty(CuilHelper.CuilesDePersona("3012345"));
    }
}
