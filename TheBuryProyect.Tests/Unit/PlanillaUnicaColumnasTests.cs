using TheBuryProject.Models.Base;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.CalidadDatos;
using TheBuryProject.Services.Planillas;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// Q-43, la planilla única «Subir planilla»: sus columnas por maestro, en el orden Id | claves | editables | solo al crear | Estado |
/// Control, salen de la planilla de altas y de las columnas que se pueden cambiar sin copiar ninguna definición. «Estado» (Activo o
/// Inactivo, también SI o NO) reemplaza a «Activo». La corrección de Calidad y «Cambiar datos» no cambian.
/// </summary>
public class PlanillaUnicaColumnasTests
{
    public static TheoryData<EntidadMaestra> Maestros()
    {
        var datos = new TheoryData<EntidadMaestra>();
        foreach (var entidad in PlanillaUnica.Entidades)
            datos.Add(entidad);
        return datos;
    }

    private static List<string> ClavesCon(EntidadMaestra entidad, PapelColumnaUnica papel) =>
        PlanillaUnica.Columnas(entidad).Where(c => c.Papel == papel).Select(c => c.Clave).ToList();

    [Fact]
    public void ElTipoDeLote_EsUnValorNuevo_QueSeGuardaComoEntero()
    {
        Assert.Equal(8, (int)TipoImportacionLote.Planilla);
        Assert.Equal(TipoImportacionLote.Planilla, PerfilPlanilla.Unica.TipoLote);
    }

    [Fact]
    public void ElPerfil_TieneSuFirma_LosCincoMaestros_Y5MB()
    {
        var perfil = PerfilPlanilla.Unica;
        Assert.Equal(ModoPlanilla.Unica, perfil.Modo);
        Assert.Equal("TheBuryProject.Planillas.Unica.v1", perfil.PropositoFirma);
        Assert.Equal(PerfilPlanilla.MaximoBytesDatos, perfil.MaximoBytes);
        Assert.Equal(
            [EntidadMaestra.Categoria, EntidadMaestra.Marca, EntidadMaestra.Proveedor, EntidadMaestra.Producto, EntidadMaestra.Cliente],
            perfil.Entidades);
        Assert.Contains(perfil, PerfilPlanilla.Todos);
        // Cada tipo de planilla firma con su propio propósito: una fila de una no vale en otra.
        Assert.Equal(PerfilPlanilla.Todos.Count, PerfilPlanilla.Todos.Select(p => p.PropositoFirma).Distinct().Count());
        Assert.Equal(PerfilPlanilla.Todos.Count, PerfilPlanilla.Todos.Select(p => p.Modo).Distinct().Count());
    }

    [Theory]
    [MemberData(nameof(Maestros))]
    public void LasColumnas_VanEnOrden_ConIdAdelante_YControlAlFinal(EntidadMaestra entidad)
    {
        var columnas = PlanillaUnica.Columnas(entidad);

        Assert.Equal(PapelColumnaUnica.Id, columnas[0].Papel);
        Assert.Equal("Id", columnas[0].Encabezado);
        Assert.Equal(PapelColumnaUnica.Control, columnas[^1].Papel);
        Assert.Equal(PerfilPlanilla.EncabezadoControl, columnas[^1].Encabezado);
        // Id | claves | editables | solo al crear | Estado | Control.
        Assert.Equal(columnas.Select(c => c.Papel).Order(), columnas.Select(c => c.Papel));
        var estado = Assert.Single(columnas, c => c.Papel == PapelColumnaUnica.Estado);
        Assert.Equal((PlantillaCorreccion.ClaveEstado, "Estado", PlantillaCorreccion.ListaEstado), (estado.Clave, estado.Encabezado, estado.Lista));
        Assert.Equal(columnas.Count, columnas.Select(c => c.Encabezado).Distinct().Count());
        Assert.Equal(columnas.Count, columnas.Select(c => c.Clave).Distinct().Count());
        // «Estado» reemplaza a «Activo» de «Cambiar datos».
        Assert.DoesNotContain(columnas, c => c.Clave == "Activo" || c.Encabezado == "Activo");
        Assert.Equal(PlanillaUnica.ClavesNaturales(entidad), ClavesCon(entidad, PapelColumnaUnica.Clave));
    }

    [Fact]
    public void Cliente_SeIdentificaPorTipoYNumeroDeDocumento_YElCuilSoloAlCrear()
    {
        Assert.Equal(["TipoDocumento", "NumeroDocumento"], ClavesCon(EntidadMaestra.Cliente, PapelColumnaUnica.Clave));
        Assert.Equal(
            ["Apellido", "Nombre", "Domicilio", "Localidad", "Provincia", "CodigoPostal", "CodigoArea", "Telefono",
             "CodigoAreaAlternativo", "TelefonoAlternativo", "Email",
             "CondicionIva", "FechaNacimiento", "Empleador", "TelefonoLaboral", "Observaciones"],
            ClavesCon(EntidadMaestra.Cliente, PapelColumnaUnica.Editable));
        Assert.Equal(["CuilCuit"], ClavesCon(EntidadMaestra.Cliente, PapelColumnaUnica.SoloAlta));
        // El documento identifica: con Id no se cambia.
        Assert.All(PlanillaUnica.Columnas(EntidadMaestra.Cliente).Where(c => c.Papel == PapelColumnaUnica.Clave), c => Assert.False(c.Modifica));
    }

    [Fact]
    public void Cliente_LaPlanillaDeAntesDeLasColumnasDeArea_SeSigueReconociendo()
    {
        // El encabezado exacto de la planilla de clientes bajada el 27/12/2026 (antes de separar el código de área).
        const string deAntes = "Id;Tipo de documento;Número de documento;Apellido;Nombre;Domicilio;Localidad;Provincia;Código postal;Teléfono;"
            + "Teléfono alternativo;Email;Condición frente al IVA;Fecha de nacimiento;Empleador;Teléfono laboral;Observaciones;CUIL/CUIT;"
            + "Estado;Control (no modificar)";
        var anterior = deAntes.Split(';');

        Assert.Equal(anterior, PerfilPlanilla.Unica.EncabezadosAnteriores(EntidadMaestra.Cliente));
        Assert.True(PerfilPlanilla.Unica.EsEncabezado(EntidadMaestra.Cliente, anterior));
        Assert.Equal(
            ["Código de área", "Teléfono", "Código de área alternativo", "Teléfono alternativo"],
            PlanillaUnica.Encabezados(EntidadMaestra.Cliente).Where(e => e.StartsWith("Código de área") || e.StartsWith("Teléfono") && e != "Teléfono laboral"));
        // Los demás maestros no sumaron columnas.
        Assert.Null(PerfilPlanilla.Unica.EncabezadosAnteriores(EntidadMaestra.Proveedor));
    }

    [Fact]
    public void Proveedor_SeIdentificaPorElCuit_QueConIdSeCorrige()
    {
        var cuit = Assert.Single(PlanillaUnica.Columnas(EntidadMaestra.Proveedor), c => c.Papel == PapelColumnaUnica.Clave);
        Assert.Equal("Cuit", cuit.Clave);
        Assert.True(cuit.Modifica);
        Assert.False(cuit.ObligatoriaAlCrear); // vacío, se completa con el provisional
        Assert.Equal(
            ["RazonSocial", "NombreFantasia", "Telefono", "Email", "Direccion", "Ciudad", "Provincia", "CodigoPostal", "Contacto", "Aclaraciones"],
            ClavesCon(EntidadMaestra.Proveedor, PapelColumnaUnica.Editable));
        Assert.Empty(ClavesCon(EntidadMaestra.Proveedor, PapelColumnaUnica.SoloAlta));
    }

    [Fact]
    public void Producto_CostoPrecioAlicuotaYSerie_SoloAlCrear_YNuncaElStock()
    {
        Assert.Equal(["Codigo"], ClavesCon(EntidadMaestra.Producto, PapelColumnaUnica.Clave));
        Assert.Equal(
            ["Nombre", "Descripcion", "Categoria", "Subcategoria", "Marca", "CodigoBarras", "StockMinimo", "ComisionPorcentaje"],
            ClavesCon(EntidadMaestra.Producto, PapelColumnaUnica.Editable));
        Assert.Equal(["Alicuota", "CostoConIva", "PrecioVenta", "RequiereNumeroSerie"], ClavesCon(EntidadMaestra.Producto, PapelColumnaUnica.SoloAlta));
        Assert.DoesNotContain(PlanillaUnica.Columnas(EntidadMaestra.Producto), c => c.Clave is "StockActual" or "Stock");
        // Lo que no modifica no entra en la firma de la fila.
        Assert.DoesNotContain(PlanillaUnica.CamposModificables(EntidadMaestra.Producto), c => c.Clave is "Codigo" or "PrecioVenta" or "CostoConIva" or "Alicuota");
    }

    [Fact]
    public void Categoria_ElPadreSoloAlCrear_YMarca_ConPaisDeOrigen()
    {
        Assert.Equal(["Codigo"], ClavesCon(EntidadMaestra.Categoria, PapelColumnaUnica.Clave));
        Assert.Equal(["Nombre", "Descripcion"], ClavesCon(EntidadMaestra.Categoria, PapelColumnaUnica.Editable));
        Assert.Equal(["Padre"], ClavesCon(EntidadMaestra.Categoria, PapelColumnaUnica.SoloAlta));

        Assert.Equal(["Codigo"], ClavesCon(EntidadMaestra.Marca, PapelColumnaUnica.Clave));
        Assert.Equal(["Nombre", "Descripcion", "PaisOrigen"], ClavesCon(EntidadMaestra.Marca, PapelColumnaUnica.Editable));
        Assert.Empty(ClavesCon(EntidadMaestra.Marca, PapelColumnaUnica.SoloAlta));
    }

    [Theory]
    [MemberData(nameof(Maestros))]
    public void NoSeCopiaNingunaDefinicion_YNoSePierdeNingunaColumna(EntidadMaestra entidad)
    {
        var columnas = PlanillaUnica.Columnas(entidad);
        var plantilla = PlantillaCorreccion.De(entidad);

        // Cada columna de la planilla de altas está, con el mismo objeto.
        foreach (var alta in AltasPlanilla.Columnas(entidad))
            Assert.Same(alta, Assert.Single(columnas, c => c.Clave == alta.Clave).Alta);
        // Cada columna que se puede cambiar (salvo «Activo») está, con el mismo objeto.
        foreach (var campo in plantilla.CamposDatos.Where(c => c.Clave != "Activo"))
            Assert.Same(campo, Assert.Single(columnas, c => c.Clave == campo.Clave).Campo);
        Assert.Same(plantilla.CampoEstado, Assert.Single(columnas, c => c.Papel == PapelColumnaUnica.Estado).Campo);
        // Una columna que se lee al crear y al modificar se llama igual en las dos definiciones.
        Assert.All(columnas.Where(c => c.Alta != null && c.Campo != null), c =>
        {
            Assert.Equal(c.Alta!.Encabezado, c.Campo!.Encabezado);
            Assert.Equal(c.Encabezado, c.Alta.Encabezado);
        });
        // Al crear se leen todas salvo Id y Control; al modificar, las que tienen campo.
        Assert.All(columnas.Where(c => c.Papel is PapelColumnaUnica.Editable or PapelColumnaUnica.Estado), c => Assert.True(c.Modifica));
        Assert.All(columnas.Where(c => c.Papel is PapelColumnaUnica.SoloAlta or PapelColumnaUnica.Id or PapelColumnaUnica.Control), c => Assert.False(c.Modifica));
    }

    [Theory]
    [MemberData(nameof(Maestros))]
    public void ElPerfilYElEscritor_UsanLasMismasColumnas(EntidadMaestra entidad)
    {
        var encabezados = PlanillaUnica.Encabezados(entidad);

        Assert.Equal(encabezados, PerfilPlanilla.Unica.Encabezados(entidad));
        Assert.Equal(PlanillaUnica.CamposModificables(entidad), PerfilPlanilla.Unica.Campos(entidad));
        Assert.Contains(PerfilPlanilla.Unica.Campos(entidad), c => c.Clave == PlantillaCorreccion.ClaveEstado);
        var escritas = PlanillaService.Columnas(PerfilPlanilla.Unica, entidad);
        Assert.Equal(encabezados, escritas.Select(c => c.Encabezado));
        // Id y Control quedan bloqueados; lo demás se completa también en filas nuevas.
        Assert.False(escritas[0].Editable);
        Assert.Equal(TipoColumnaPlanilla.Control, escritas[^1].Tipo);
        Assert.All(escritas.Skip(1).SkipLast(1), c => Assert.True(c.Editable));
        Assert.All(escritas.Skip(1).SkipLast(1), c => Assert.False(string.IsNullOrWhiteSpace(c.Ayuda)));
        Assert.Equal(PlanillaUnica.Claves(entidad).Count, encabezados.Count);
    }

    [Fact]
    public void LosObligatoriosConProvisional_NoSonObligatoriosAlCrear()
    {
        Assert.False(Columna(EntidadMaestra.Cliente, "Domicilio").ObligatoriaAlCrear);
        Assert.False(Columna(EntidadMaestra.Cliente, "CondicionIva").ObligatoriaAlCrear);
        Assert.True(Columna(EntidadMaestra.Cliente, "NumeroDocumento").ObligatoriaAlCrear);
        Assert.True(Columna(EntidadMaestra.Producto, "PrecioVenta").ObligatoriaAlCrear);
        Assert.Contains("sin precio", PlanillaService.Columnas(PerfilPlanilla.Unica, EntidadMaestra.Producto)
            .Single(c => c.Encabezado == "Precio de venta").Ayuda);
        Assert.False(Columna(EntidadMaestra.Producto, "Descripcion").ObligatoriaAlCrear);
    }

    private static ColumnaUnica Columna(EntidadMaestra entidad, string clave) =>
        PlanillaUnica.Columnas(entidad).Single(c => c.Clave == clave);

    [Fact]
    public void LaCorreccionDeCalidad_YCambiarDatos_NoCambian()
    {
        // La corrección de Calidad no trae el estado ni el país de origen.
        Assert.Equal(["Nombre", "Descripcion"], PerfilPlanilla.Calidad.Campos(EntidadMaestra.Categoria).Select(c => c.Clave));
        Assert.Equal(["Nombre", "Descripcion"], PerfilPlanilla.Calidad.Campos(EntidadMaestra.Marca).Select(c => c.Clave));
        foreach (var entidad in PerfilPlanilla.Calidad.Entidades)
            Assert.DoesNotContain(PerfilPlanilla.Calidad.Campos(entidad), c => c.Clave == PlantillaCorreccion.ClaveEstado);
        foreach (var entidad in PerfilPlanilla.Datos.Entidades)
            Assert.DoesNotContain(PerfilPlanilla.Datos.Campos(entidad), c => c.Clave == PlantillaCorreccion.ClaveEstado);
    }

    // ---- La columna «Estado» -------------------------------------------------------------------------------------------

    [Theory]
    [InlineData("Activo", true)]
    [InlineData("activa", true)]
    [InlineData(" SI ", true)]
    [InlineData("sí", true)]
    [InlineData("Inactivo", false)]
    [InlineData("INACTIVA", false)]
    [InlineData("no", false)]
    [InlineData("quizás", null)]
    [InlineData("", null)]
    public void Estado_AceptaActivoOInactivo_YTambienSiONo(string celda, bool? esperado) =>
        Assert.Equal(esperado, PlantillaCorreccion.LeerEstado(celda));

    public static TheoryData<EntidadMaestra, AuditableEntity> Registros() => new()
    {
        { EntidadMaestra.Cliente, new Cliente { Activo = true } },
        { EntidadMaestra.Proveedor, new Proveedor { Activo = true, RazonSocial = "Acme SA", Cuit = "30123456781" } },
        { EntidadMaestra.Producto, new Producto { Activo = true, PrecioVenta = 100m } },
        { EntidadMaestra.Categoria, new Categoria { Activo = true, Nombre = "Electro" } },
        { EntidadMaestra.Marca, new Marca { Activo = true, Nombre = "Acme" } },
    };

    [Theory]
    [MemberData(nameof(Registros))]
    public void Estado_SeLeeYSeAsigna_EnLosCincoMaestros(EntidadMaestra entidad, AuditableEntity registro)
    {
        var plantilla = PlantillaCorreccion.De(entidad);
        var campo = plantilla.CampoEstado;
        var actual = new RegistroCorregible
        {
            Id = 1, Version = [1], Nombre = "Registro", Activo = true, Valores = new Dictionary<string, string>(), Entidad = registro,
        };
        var ctx = new ContextoCorreccion();

        Assert.Equal("Inactivo", plantilla.Interpretar(campo, "no", actual, ctx).Valor);
        Assert.Equal("Activo", plantilla.Interpretar(campo, "activa", actual, ctx).Valor);
        Assert.Equal(PlantillaCorreccion.MensajeEstadoInvalido, plantilla.Interpretar(campo, "quizás", actual, ctx).Error);
        Assert.Equal(["Activo", "Inactivo"], plantilla.ValoresLista(PlantillaCorreccion.ListaEstado, ctx).Select(v => v.Valor));

        plantilla.Asignar(registro, [new CambioCampo(PlantillaCorreccion.ClaveEstado, "Estado", "Activo", "Inactivo")], ctx);
        Assert.False(ActivoDe(registro));
        plantilla.Asignar(registro, [new CambioCampo(PlantillaCorreccion.ClaveEstado, "Estado", "Inactivo", "Activo")], ctx);
        Assert.True(ActivoDe(registro));
        // Sin la columna, el estado no cambia.
        plantilla.Asignar(registro, [], ctx);
        Assert.True(ActivoDe(registro));
    }

    private static bool ActivoDe(AuditableEntity entidad) => entidad switch
    {
        Cliente c => c.Activo,
        Proveedor p => p.Activo,
        Producto p => p.Activo,
        Categoria c => c.Activo,
        Marca m => m.Activo,
        _ => throw new ArgumentOutOfRangeException(nameof(entidad)),
    };

    [Fact]
    public void Producto_ActivarloPorEstado_SinPrecio_EsUnError()
    {
        var plantilla = PlantillaCorreccion.De(EntidadMaestra.Producto);
        var producto = new Producto { Id = 1, Activo = false, PrecioVenta = 0m };
        var registro = new RegistroCorregible
        {
            Id = 1, Version = [1], Nombre = "Registro", Activo = false, Valores = new Dictionary<string, string>(), Entidad = producto,
        };
        var activar = new List<CambioCampo> { new(PlantillaCorreccion.ClaveEstado, "Estado", "Inactivo", "Activo") };

        Assert.Contains(plantilla.RevisarFila(registro, activar, new ContextoCorreccion()), e => e.StartsWith("Estado:") && e.Contains("precio de venta"));
        producto.PrecioVenta = 10m;
        Assert.Empty(plantilla.RevisarFila(registro, activar, new ContextoCorreccion()));
    }

    [Fact]
    public void Marca_ElPaisDeOrigen_SeLeeConElFormulario_YSeAsigna()
    {
        var plantilla = PlantillaCorreccion.De(EntidadMaestra.Marca);
        var campo = plantilla.CamposDatos.Single(c => c.Clave == "PaisOrigen");
        var marca = new Marca { Nombre = "Acme", PaisOrigen = "China" };
        var registro = new RegistroCorregible
        {
            Id = 1, Version = [1], Nombre = "Acme", Activo = true, Valores = new Dictionary<string, string>(), Entidad = marca,
        };

        Assert.Equal("Argentina", plantilla.Interpretar(campo, "Argentina", registro, new ContextoCorreccion()).Valor);
        Assert.NotNull(plantilla.Interpretar(campo, new string('x', 101), registro, new ContextoCorreccion()).Error);
        plantilla.Asignar(marca, [new CambioCampo("PaisOrigen", "País de origen", "China", "Argentina")], new ContextoCorreccion());
        Assert.Equal("Argentina", marca.PaisOrigen);
    }
}
