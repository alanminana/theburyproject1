using Microsoft.EntityFrameworkCore;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.CalidadDatos;
using TheBuryProject.Services.Planillas;
using TheBuryProject.Tests.Helpers;
using TheBuryProject.ViewModels;
using static TheBuryProject.Tests.Helpers.PlanillaUnicaPrueba;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Q-43, L3: la vista previa de la planilla única contra la base (SQLite, datos sintéticos). Cómo se identifica cada fila (Id
/// firmado, clave natural o alta), lo que se lee al modificar y al crear, los controles entre filas, los permisos por fila y el
/// rechazo de las planillas de antes. La vista previa no cambia ningún maestro.
/// </summary>
[Collection("HttpIntegration")]
public class PlanillaUnicaVistaPreviaTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly PlanillaUnicaPrueba _p;

    public PlanillaUnicaVistaPreviaTests(CustomWebApplicationFactory factory) => _p = new PlanillaUnicaPrueba(factory);

    private static FilaCorreccionVista Modifica(LotePlanillaViewModel vista, int fila) => vista.Modificaciones.Single(f => f.Fila == fila);

    private static FilaAltaVista Crea(LotePlanillaViewModel vista, int fila) => vista.Altas.Single(f => f.Fila == fila);

    private static string Errores(FilaAltaVista fila) => string.Join(" | ", fila.Errores.Select(e => e.Texto));

    // ---- §1.1: con Id, por su clave o nueva ---------------------------------------------------------------------------------

    [Theory]
    [InlineData(EntidadMaestra.Cliente)]
    [InlineData(EntidadMaestra.Proveedor)]
    [InlineData(EntidadMaestra.Producto)]
    [InlineData(EntidadMaestra.Categoria)]
    [InlineData(EntidadMaestra.Marca)]
    public async Task CadaFila_ModificaPorSuId_PorSuClave_OCrea_SinCambiarNadaEnLaVistaPrevia(EntidadMaestra entidad)
    {
        var e = await _p.EscenarioAsync(entidad);
        var bajada = Assert.Single(await _p.BajarAsync(entidad, e.IdA));
        // El nombre de un cliente lleva solo letras; el de los demás, un número para no repetirse.
        string Sufijo() => entidad == EntidadMaestra.Cliente ? string.Empty : " " + Codigo("");
        var conId = Con(entidad, bajada, (e.Campo, "Cambiado por Id" + Sufijo()));
        var porClave = Fila(entidad, [.. e.ClaveB, (e.Campo, "Cambiado por clave" + Sufijo())]);
        var nueva = Fila(entidad, e.Nueva);

        var vista = await _p.PrepararAsync(entidad, conId, porClave, nueva);

        Assert.Equal(EstadoImportacionLote.Simulado, vista.Lote.Estado);
        Assert.Equal(TipoImportacionLote.Planilla, vista.Lote.Tipo);
        var porId = Modifica(vista, 2);
        Assert.True(porId.Accion == AccionImportacionItem.Modificar, porId.Mensaje);
        Assert.Equal(e.IdA, porId.EntidadId);
        Assert.Equal(e.Campo, Assert.Single(porId.Cambios).Clave);
        var encontrada = Modifica(vista, 3);
        Assert.True(encontrada.Accion == AccionImportacionItem.Modificar, encontrada.Mensaje);
        Assert.Equal(e.IdB, encontrada.EntidadId);
        Assert.Equal(e.Campo, Assert.Single(encontrada.Cambios).Clave);
        var alta = Crea(vista, 4);
        Assert.True(alta.Accion == AccionImportacionItem.Crear, Errores(alta));
        Assert.Null(alta.EntidadId);
        Assert.Equal((1, 2, 0), (vista.Lote.Creados, vista.Lote.Modificados, vista.Rechazadas));
        Assert.True(vista.SePuedeAplicar);

        // La vista previa no cambia nada: la prueba se revierte.
        var clave = e.Nueva.First(v => v.Clave is "Codigo" or "Cuit" or "NumeroDocumento").Valor;
        var creados = await _p.LeerAsync(db => entidad switch
        {
            EntidadMaestra.Cliente => db.Clientes.CountAsync(c => c.NumeroDocumento == clave),
            EntidadMaestra.Proveedor => db.Proveedores.CountAsync(p => p.Cuit == clave),
            EntidadMaestra.Producto => db.Productos.CountAsync(p => p.Codigo == clave),
            EntidadMaestra.Categoria => db.Categorias.CountAsync(c => c.Codigo == clave),
            _ => db.Marcas.CountAsync(m => m.Codigo == clave),
        });
        Assert.Equal(0, creados);
        var nombres = await _p.LeerAsync(db => entidad switch
        {
            EntidadMaestra.Cliente => db.Clientes.Where(c => c.Id == e.IdA || c.Id == e.IdB).Select(c => c.Nombre).ToListAsync(),
            EntidadMaestra.Proveedor => db.Proveedores.Where(c => c.Id == e.IdA || c.Id == e.IdB).Select(c => c.RazonSocial).ToListAsync(),
            EntidadMaestra.Producto => db.Productos.Where(c => c.Id == e.IdA || c.Id == e.IdB).Select(c => c.Nombre).ToListAsync(),
            EntidadMaestra.Categoria => db.Categorias.Where(c => c.Id == e.IdA || c.Id == e.IdB).Select(c => c.Nombre).ToListAsync(),
            _ => db.Marcas.Where(c => c.Id == e.IdA || c.Id == e.IdB).Select(c => c.Nombre).ToListAsync(),
        });
        Assert.DoesNotContain(nombres, n => n.StartsWith("Cambiado", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Cliente_SeEncuentraPorTipoYNumeroDeDocumento_EscritoDeOtraForma()
    {
        var cliente = await _p.ClienteAsync();
        var conPuntos = $"{cliente.NumeroDocumento[..2]}.{cliente.NumeroDocumento[2..5]}.{cliente.NumeroDocumento[5..]}";

        var vista = await _p.PrepararAsync(EntidadMaestra.Cliente,
            Fila(EntidadMaestra.Cliente, ("TipoDocumento", "dni"), ("NumeroDocumento", conPuntos), ("Localidad", "Otra localidad")),
            // Mismo número con otro tipo de documento: es otra persona, se crea.
            Fila(EntidadMaestra.Cliente, [.. Nuevo(EntidadMaestra.Cliente), ("TipoDocumento", "LE"), ("NumeroDocumento", cliente.NumeroDocumento)]));

        var encontrada = Modifica(vista, 2);
        Assert.Equal((AccionImportacionItem.Modificar, cliente.Id), (encontrada.Accion, encontrada.EntidadId));
        Assert.Equal("Localidad", Assert.Single(encontrada.Cambios).Clave);
        Assert.Equal(AccionImportacionItem.Crear, Crea(vista, 3).Accion);
    }

    // ---- Proveedores: el CUIT provisional nunca es clave; el real, sí ---------------------------------------------------

    [Fact]
    public async Task Proveedor_SinCuitOConElProvisional_SiempreCrea_YAvisaElPosibleDuplicado()
    {
        var razon = "Ferretería Sur " + Codigo("") + " SA";
        var existente = await _p.ProveedorAsync(razon, ValoresProvisionales.CuitProveedor);
        var otra = "Pinturas Norte " + Codigo("") + " SRL";

        var vista = await _p.PrepararAsync(EntidadMaestra.Proveedor,
            Fila(EntidadMaestra.Proveedor, ("RazonSocial", razon.ToUpperInvariant().Replace("Í", "I"))),
            Fila(EntidadMaestra.Proveedor, ("Cuit", ValoresProvisionales.CuitProveedor), ("RazonSocial", otra)),
            Fila(EntidadMaestra.Proveedor, ("RazonSocial", otra)),
            Fila(EntidadMaestra.Proveedor, ("RazonSocial", "Sin parecido " + Codigo("") + " SA")));

        Assert.Empty(vista.Modificaciones);
        Assert.All(vista.Altas, f => Assert.True(f.Accion == AccionImportacionItem.Crear, Errores(f)));
        Assert.Contains(Crea(vista, 2).Avisos!, a => a.Texto.Contains($"Posible duplicado de «{razon}»", StringComparison.Ordinal));
        Assert.Contains(Crea(vista, 3).Avisos!, a => a.Texto.Contains("Posible duplicado de la fila 4", StringComparison.Ordinal));
        Assert.Contains(Crea(vista, 4).Avisos!, a => a.Texto.Contains("Posible duplicado de la fila 3", StringComparison.Ordinal));
        Assert.DoesNotContain(Crea(vista, 5).Avisos ?? [], a => a.Texto.Contains("duplicado", StringComparison.Ordinal));
        Assert.True(vista.SePuedeAplicar);
        Assert.Equal(existente.Id, (await _p.LeerAsync(db => db.Proveedores.Where(p => p.RazonSocial == razon).Select(p => p.Id).ToListAsync())).Single());
    }

    [Fact]
    public async Task Proveedor_ConUnCuitRealQueYaExiste_Modifica_YElMismoCuitEnDosFilas_EsError()
    {
        var existente = await _p.ProveedorAsync("Existente " + Codigo("") + " SA");
        var otro = await _p.ProveedorAsync("Otro " + Codigo("") + " SA");
        var repetido = CuitValido();
        var conGuiones = $"{existente.Cuit[..2]}-{existente.Cuit[2..10]}-{existente.Cuit[10]}";
        var cambiado = CuitValido();
        var bajada = Assert.Single(await _p.BajarAsync(EntidadMaestra.Proveedor, otro.Id));

        var vista = await _p.PrepararAsync(EntidadMaestra.Proveedor,
            Fila(EntidadMaestra.Proveedor, ("Cuit", conGuiones), ("Ciudad", "Ciudad nueva")),
            Fila(EntidadMaestra.Proveedor, ("Cuit", repetido), ("RazonSocial", "Repetido Uno SA")),
            Fila(EntidadMaestra.Proveedor, ("Cuit", repetido), ("RazonSocial", "Repetido Dos SA")),
            // Una fila que le pone a un proveedor el CUIT con el que otra fila crea uno nuevo.
            Con(EntidadMaestra.Proveedor, bajada, ("Cuit", cambiado)),
            Fila(EntidadMaestra.Proveedor, ("Cuit", cambiado), ("RazonSocial", "Choca SA")));

        var encontrada = Modifica(vista, 2);
        Assert.Equal((AccionImportacionItem.Modificar, existente.Id), (encontrada.Accion, encontrada.EntidadId));
        Assert.Equal("Ciudad", Assert.Single(encontrada.Cambios).Clave);
        Assert.All(new[] { Crea(vista, 3), Crea(vista, 4) }, f => Assert.Equal(AccionImportacionItem.Error, f.Accion));
        Assert.Equal(AccionImportacionItem.Error, Modifica(vista, 5).Accion);
        Assert.Contains("filas 5, 6", Modifica(vista, 5).Mensaje);
        Assert.Contains("filas 5, 6", Errores(Crea(vista, 6)));
        Assert.False(vista.SePuedeAplicar);
    }

    [Fact]
    public async Task ElMismoRegistro_EnDosFilas_PorIdYPorClave_EsError()
    {
        var categoria = await _p.CategoriaAsync();
        var bajada = Assert.Single(await _p.BajarAsync(EntidadMaestra.Categoria, categoria.Id));

        var vista = await _p.PrepararAsync(EntidadMaestra.Categoria,
            Con(EntidadMaestra.Categoria, bajada, ("Nombre", "Uno")),
            Fila(EntidadMaestra.Categoria, ("Codigo", categoria.Codigo.ToLowerInvariant()), ("Nombre", "Dos")));

        Assert.All(vista.Modificaciones, f =>
        {
            Assert.Equal(AccionImportacionItem.Error, f.Accion);
            Assert.Contains("más de una vez en la planilla (filas 2, 3)", f.Mensaje);
        });
    }

    // ---- Regla 3: los provisionales al modificar ------------------------------------------------------------------------

    [Fact]
    public async Task AlModificar_UnProvisionalSobreUnDatoReal_EsError_YSobreOtroProvisional_NoCambiaNada()
    {
        var proveedor = await _p.ProveedorAsync("Con CUIT real " + Codigo("") + " SA");
        var real = await _p.ClienteAsync();
        var provisional = await _p.ClienteAsync(c =>
        {
            c.Domicilio = ValoresProvisionales.DomicilioCliente;
            c.Telefono = "000 4111111";
            c.CondicionIva = CondicionIvaCliente.PendienteDeterminar;
        });
        var bajadaProveedor = Assert.Single(await _p.BajarAsync(EntidadMaestra.Proveedor, proveedor.Id));
        var bajadas = await _p.BajarAsync(EntidadMaestra.Cliente, real.Id, provisional.Id);
        var pendiente = CondicionesIva.Texto(CondicionIvaCliente.PendienteDeterminar);

        var vistaProveedor = await _p.PrepararAsync(EntidadMaestra.Proveedor,
            Con(EntidadMaestra.Proveedor, bajadaProveedor, ("Cuit", ValoresProvisionales.CuitProveedor)));
        var vista = await _p.PrepararAsync(EntidadMaestra.Cliente,
            Con(EntidadMaestra.Cliente, bajadas[1], ("Domicilio", ValoresProvisionales.DomicilioCliente.ToLowerInvariant()),
                ("Telefono", "000 4222222"), ("CondicionIva", pendiente)));

        Assert.Equal(AccionImportacionItem.Error, Assert.Single(vistaProveedor.Modificaciones).Accion);
        // Cada provisional sobre un dato real, en su propio archivo (dos filas del mismo cliente serían un error por repetidas).
        foreach (var (clave, valor) in new[] { ("Domicilio", ValoresProvisionales.DomicilioCliente), ("Telefono", "000 4222222"), ("CondicionIva", pendiente) })
        {
            var sola = await _p.PrepararAsync(EntidadMaestra.Cliente, Con(EntidadMaestra.Cliente, bajadas[0], (clave, valor)));
            var fila = Assert.Single(sola.Modificaciones);
            Assert.True(fila.Accion == AccionImportacionItem.Error, $"{clave}: {fila.Accion} {fila.Mensaje}");
        }
        var sinCambios = Modifica(vista, 2);
        Assert.True(sinCambios.Accion == AccionImportacionItem.SinCambios, sinCambios.Mensaje);
        Assert.Empty(sinCambios.Cambios);
    }

    // ---- Estado ---------------------------------------------------------------------------------------------------------

    [Fact]
    public async Task Estado_AlCrear_YAlModificar_VacioNoCambiaNada()
    {
        var (activa, otra) = (await _p.MarcaAsync(), await _p.MarcaAsync());
        var bajadas = await _p.BajarAsync(EntidadMaestra.Marca, activa.Id, otra.Id);
        Assert.All(bajadas, f => Assert.Equal(PlantillaCorreccion.EstadoActivo, Celda(EntidadMaestra.Marca, f, PlantillaCorreccion.ClaveEstado)));

        var vista = await _p.PrepararAsync(EntidadMaestra.Marca,
            Con(EntidadMaestra.Marca, bajadas[0], (PlantillaCorreccion.ClaveEstado, "Inactivo")),
            Con(EntidadMaestra.Marca, bajadas[1], (PlantillaCorreccion.ClaveEstado, "")),
            Fila(EntidadMaestra.Marca, [.. Nuevo(EntidadMaestra.Marca), (PlantillaCorreccion.ClaveEstado, "Inactivo")]),
            Fila(EntidadMaestra.Marca, [.. Nuevo(EntidadMaestra.Marca), (PlantillaCorreccion.ClaveEstado, "Archivado")]));

        var cambio = Assert.Single(Modifica(vista, 2).Cambios);
        Assert.Equal((PlantillaCorreccion.ClaveEstado, PlantillaCorreccion.EstadoActivo, PlantillaCorreccion.EstadoInactivo),
            (cambio.Clave, cambio.Antes, cambio.Despues));
        Assert.Equal((1, 0), vista.Estado);
        Assert.Equal(AccionImportacionItem.SinCambios, Modifica(vista, 3).Accion);
        Assert.Equal(AccionImportacionItem.Crear, Crea(vista, 4).Accion);
        Assert.Equal(AccionImportacionItem.Error, Crea(vista, 5).Accion);
    }

    // ---- Productos ------------------------------------------------------------------------------------------------------

    [Fact]
    public async Task Producto_InactivoSinPrecio_SeCrea_YActivoSinPrecio_EsError()
    {
        var (categoria, marca) = (await _p.CategoriaAsync(), await _p.MarcaAsync());
        (string, string)[] SinPrecio() => Nuevo(EntidadMaestra.Producto, categoria, marca).Where(v => v.Clave != "PrecioVenta").ToArray();

        var vista = await _p.PrepararAsync(EntidadMaestra.Producto,
            Fila(EntidadMaestra.Producto, [.. SinPrecio(), (PlantillaCorreccion.ClaveEstado, "Inactivo")]),
            Fila(EntidadMaestra.Producto, SinPrecio()));

        Assert.True(Crea(vista, 2).Accion == AccionImportacionItem.Crear, Errores(Crea(vista, 2)));
        Assert.Equal(AccionImportacionItem.Error, Crea(vista, 3).Accion);
    }

    [Fact]
    public async Task Producto_AlModificar_ElCostoElPrecioYLoQueSoloVaAlCrear_AvisanYNoCambian()
    {
        var (categoria, marca) = (await _p.CategoriaAsync(), await _p.MarcaAsync());
        var producto = await _p.ProductoAsync(categoria, marca);
        var bajada = Assert.Single(await _p.BajarAsync(EntidadMaestra.Producto, producto.Id));
        // Bajada, la planilla no muestra el costo ni el precio ni la alícuota: son solo al crear.
        Assert.All(new[] { "Alicuota", "CostoConIva", "PrecioVenta", "RequiereNumeroSerie" },
            clave => Assert.Equal(string.Empty, Celda(EntidadMaestra.Producto, bajada, clave)));
        Assert.DoesNotContain(PlanillaUnica.Encabezados(EntidadMaestra.Producto), e => e.StartsWith("Stock", StringComparison.Ordinal) && e != "Stock mínimo");

        var vista = await _p.PrepararAsync(EntidadMaestra.Producto,
            Con(EntidadMaestra.Producto, bajada, ("PrecioVenta", "2.500,00"), ("CostoConIva", "900,00"), ("Alicuota", "IVA_105"),
                ("RequiereNumeroSerie", "SI")));
        var igual = await _p.PrepararAsync(EntidadMaestra.Producto,
            Con(EntidadMaestra.Producto, bajada, ("PrecioVenta", "1.000,00"), ("CostoConIva", "500,00"), ("Alicuota", "IVA_21"),
                ("RequiereNumeroSerie", "NO")));

        var fila = Assert.Single(vista.Modificaciones);
        Assert.Equal(AccionImportacionItem.SinCambios, fila.Accion);
        Assert.Empty(fila.Cambios);
        Assert.Equal(1, CuantasVeces(fila.Mensaje!, PlanillaService.MensajeSoloAlCrearPrecios));
        Assert.Contains("Requiere número de serie: solo se usa al crear", fila.Mensaje);
        Assert.Equal(1, vista.ConAviso);
        var sinAviso = Assert.Single(igual.Modificaciones);
        Assert.Equal(AccionImportacionItem.SinCambios, sinAviso.Accion);
        Assert.Null(sinAviso.Mensaje);
    }

    private static int CuantasVeces(string texto, string parte) => (texto.Length - texto.Replace(parte, string.Empty).Length) / parte.Length;

    // ---- §1.6: el Id, su firma y la clave -------------------------------------------------------------------------------

    [Fact]
    public async Task ConId_SinControl_ConLaFirmaDeOtro_ODeOtraPlanilla_OConOtroCodigo_EsError()
    {
        var (categoria, marca) = (await _p.CategoriaAsync(), await _p.MarcaAsync());
        var (a, b) = (await _p.ProductoAsync(categoria, marca), await _p.ProductoAsync(categoria, marca));
        var bajadas = await _p.BajarAsync(EntidadMaestra.Producto, a.Id, b.Id);
        var firmaDatos = (await _p.ConServicioAsync(s => s.ArmarAsync(PerfilPlanilla.Datos, EntidadMaestra.Producto, [a.Id], null))).Filas[0][^1];
        var control = PlanillaUnica.ClaveControl;

        var vista = await _p.PrepararAsync(EntidadMaestra.Producto,
            Con(EntidadMaestra.Producto, bajadas[0], (control, ""), ("Nombre", "Sin control")),
            Con(EntidadMaestra.Producto, bajadas[0], (control, Celda(EntidadMaestra.Producto, bajadas[1], control))),
            Con(EntidadMaestra.Producto, bajadas[0], (control, firmaDatos)),
            Con(EntidadMaestra.Producto, bajadas[1], ("Codigo", Codigo("OTRO"))));

        Assert.All(vista.Modificaciones, f => Assert.Equal(AccionImportacionItem.Error, f.Accion));
        Assert.Contains($"«{PerfilPlanilla.EncabezadoControl}» falta o fue modificada", Modifica(vista, 2).Mensaje);
        Assert.Contains("El Id no coincide", Modifica(vista, 3).Mensaje);
        Assert.Contains("falta o fue modificada", Modifica(vista, 4).Mensaje);
        Assert.Contains("Código: no es el del registro", Modifica(vista, 5).Mensaje);
    }

    [Fact]
    public async Task Categoria_ElPadreSoloSeUsaAlCrear()
    {
        var principal = await _p.CategoriaAsync();
        var otraPrincipal = await _p.CategoriaAsync();
        var sub = await _p.CategoriaAsync(principal.Id);
        var bajada = Assert.Single(await _p.BajarAsync(EntidadMaestra.Categoria, sub.Id));
        var nuevaPrincipal = Codigo("UCP");

        var vista = await _p.PrepararAsync(EntidadMaestra.Categoria,
            Con(EntidadMaestra.Categoria, bajada, ("Padre", otraPrincipal.Codigo)),
            Fila(EntidadMaestra.Categoria, ("Codigo", Codigo("UCS")), ("Nombre", "Sub de una existente"), ("Padre", principal.Codigo)),
            Fila(EntidadMaestra.Categoria, ("Codigo", Codigo("UCS")), ("Nombre", "Sub de una fila"), ("Padre", nuevaPrincipal)),
            Fila(EntidadMaestra.Categoria, ("Codigo", nuevaPrincipal), ("Nombre", "Principal nueva")));

        var modificada = Modifica(vista, 2);
        Assert.Equal(AccionImportacionItem.SinCambios, modificada.Accion);
        Assert.Contains("Categoría padre (código): solo se usa al crear, así que no cambia en una categoría que ya existe", modificada.Mensaje);
        Assert.All(vista.Altas, f => Assert.True(f.Accion == AccionImportacionItem.Crear, Errores(f)));
    }

    [Fact]
    public async Task Marca_ElPaisDeOrigenSeModifica()
    {
        var marca = await _p.MarcaAsync();
        var bajada = Assert.Single(await _p.BajarAsync(EntidadMaestra.Marca, marca.Id));

        var vista = await _p.PrepararAsync(EntidadMaestra.Marca, Con(EntidadMaestra.Marca, bajada, ("PaisOrigen", "Italia")));

        var cambio = Assert.Single(Assert.Single(vista.Modificaciones).Cambios);
        Assert.Equal(("PaisOrigen", "Italia"), (cambio.Clave, cambio.Despues));
    }

    // ---- §1.11: permisos por fila -----------------------------------------------------------------------------------------

    [Fact]
    public async Task Permisos_SinCrear_LaFilaNuevaEsError_YSinEditar_LaQueCambiaEsError()
    {
        var (marca, otra) = (await _p.MarcaAsync(), await _p.MarcaAsync());
        var bajadas = await _p.BajarAsync(EntidadMaestra.Marca, marca.Id, otra.Id);
        string[][] filas =
        [
            Con(EntidadMaestra.Marca, bajadas[0], ("Nombre", "Cambiada " + Codigo(""))),
            bajadas[1].ToArray(),
            Fila(EntidadMaestra.Marca, Nuevo(EntidadMaestra.Marca)),
        ];

        var sinCrear = await _p.PrepararAsync(EntidadMaestra.Marca, new PermisosPlanillaUnica(Crear: false, Editar: true), filas);
        var sinEditar = await _p.PrepararAsync(EntidadMaestra.Marca, new PermisosPlanillaUnica(Crear: true, Editar: false), filas);
        var (lote, error) = await _p.SubirAsync(EntidadMaestra.Marca, Csv(EntidadMaestra.Marca, filas), new PermisosPlanillaUnica(false, false));

        Assert.Equal(AccionImportacionItem.Modificar, Modifica(sinCrear, 2).Accion);
        Assert.Contains("Tu rol no permite crear marcas", Errores(Crea(sinCrear, 4)));
        Assert.Contains("Tu rol no permite editar marcas", Modifica(sinEditar, 2).Mensaje);
        Assert.Equal(AccionImportacionItem.Error, Modifica(sinEditar, 2).Accion);
        Assert.Equal(AccionImportacionItem.SinCambios, Modifica(sinEditar, 3).Accion);
        Assert.Equal(AccionImportacionItem.Crear, Crea(sinEditar, 4).Accion);
        Assert.Null(lote);
        Assert.Contains("no permite crear ni editar", error);
    }

    // ---- §1.12: la planilla de antes y otros archivos ---------------------------------------------------------------------

    [Fact]
    public async Task LaPlanillaDeAntes_YLaDeOtroMaestro_SeRechazan()
    {
        var fila = new[] { "x" };
        async Task<string?> ErrorAsync(IReadOnlyList<string> encabezado) =>
            (await _p.SubirAsync(EntidadMaestra.Cliente, Csv(encabezado, [fila]))).Error;

        Assert.Equal(PlanillaService.MensajePlanillaDeAntes, await ErrorAsync(AltasPlanilla.Encabezados(EntidadMaestra.Cliente)));
        Assert.Equal(PlanillaService.MensajePlanillaDeAntes, await ErrorAsync([.. AltasPlanilla.Encabezados(EntidadMaestra.Cliente), AltasPlanilla.EncabezadoCorregir]));
        Assert.Equal(PlanillaService.MensajePlanillaDeAntes, await ErrorAsync(PerfilPlanilla.Datos.Encabezados(EntidadMaestra.Cliente)));
        Assert.Contains("de proveedores", await ErrorAsync(AltasPlanilla.Encabezados(EntidadMaestra.Proveedor)));
        Assert.Equal("Esta planilla es de proveedores: subila desde Proveedores › Importar / Exportar › Importar planilla.",
            await ErrorAsync(PlanillaUnica.Encabezados(EntidadMaestra.Proveedor)));
        Assert.Contains("Las columnas no coinciden", await ErrorAsync(["A", "B"]));
    }

    // ---- Bajar y las filas para corregir ------------------------------------------------------------------------------------

    [Fact]
    public async Task Bajar_ConRegistrosFirmados_OVaciaSinProteger()
    {
        var cliente = await _p.ClienteAsync();

        var conRegistros = await _p.ConServicioAsync(s => s.ArmarUnicaAsync(EntidadMaestra.Cliente, [cliente.Id, -1], vacia: false));
        var vacia = await _p.ConServicioAsync(s => s.ArmarUnicaAsync(EntidadMaestra.Cliente, null, vacia: true));
        var porPerfil = await _p.ConServicioAsync(s => s.ArmarAsync(PerfilPlanilla.Unica, EntidadMaestra.Cliente, [cliente.Id], null));

        var fila = Assert.Single(conRegistros.Filas);
        Assert.Equal(PlanillaUnica.Encabezados(EntidadMaestra.Cliente), conRegistros.Columnas.Select(c => c.Encabezado));
        Assert.Equal(cliente.Id.ToString(), Celda(EntidadMaestra.Cliente, fila, PlanillaUnica.ClaveId));
        Assert.Equal((TiposDocumentoIdentidad.Dni, cliente.NumeroDocumento),
            (Celda(EntidadMaestra.Cliente, fila, "TipoDocumento"), Celda(EntidadMaestra.Cliente, fila, "NumeroDocumento")));
        Assert.NotEmpty(Celda(EntidadMaestra.Cliente, fila, PlanillaUnica.ClaveControl));
        Assert.Equal(string.Empty, Celda(EntidadMaestra.Cliente, fila, "CuilCuit"));
        Assert.True(conRegistros.Proteger);
        Assert.Equal(PlanillaUnica.Titulo(EntidadMaestra.Cliente), conRegistros.Titulo);
        Assert.Contains(conRegistros.Listas[PlantillaCorreccion.ListaCondicionIva], v => v.Valor == CondicionesIva.Texto(CondicionIvaCliente.PendienteDeterminar));
        Assert.Empty(vacia.Filas);
        Assert.False(vacia.Proteger);
        Assert.Equal(fila.Take(fila.Count - 1), Assert.Single(porPerfil.Filas).Take(fila.Count - 1));
        // La lista de «Cambiar datos» no suma «Pendiente de determinar».
        var datos = await _p.ConServicioAsync(s => s.ArmarAsync(PerfilPlanilla.Datos, EntidadMaestra.Cliente, [cliente.Id], null));
        Assert.DoesNotContain(datos.Listas[PlantillaCorreccion.ListaCondicionIva], v => v.Valor == CondicionesIva.Texto(CondicionIvaCliente.PendienteDeterminar));
    }

    [Fact]
    public async Task LasFilasConError_SeBajanConQueCorregir_YSeVuelvenASubir()
    {
        var marca = await _p.MarcaAsync();
        var bajada = Assert.Single(await _p.BajarAsync(EntidadMaestra.Marca, marca.Id));
        var sinNombre = Codigo("UN");
        var vista = await _p.PrepararAsync(EntidadMaestra.Marca,
            Con(EntidadMaestra.Marca, bajada, (PlantillaCorreccion.ClaveEstado, "Archivado")),
            Fila(EntidadMaestra.Marca, ("Codigo", sinNombre)),
            Fila(EntidadMaestra.Marca, Nuevo(EntidadMaestra.Marca)));
        Assert.Equal(2, vista.Rechazadas);

        var errores = await _p.ConServicioAsync(s => s.ErroresUnicaAsync(vista.Lote.Id, Usuario));

        Assert.NotNull(errores);
        Assert.Equal(AltasPlanilla.EncabezadoCorregir, errores!.Columnas[^1].Encabezado);
        Assert.Equal(2, errores.Filas.Count);
        Assert.Equal(marca.Id.ToString(), Celda(EntidadMaestra.Marca, errores.Filas[0], PlanillaUnica.ClaveId));
        Assert.Equal(Celda(EntidadMaestra.Marca, bajada, PlanillaUnica.ClaveControl), Celda(EntidadMaestra.Marca, errores.Filas[0], PlanillaUnica.ClaveControl));
        Assert.All(errores.Filas, f => Assert.NotEmpty(f[^1]));
        Assert.Null(await _p.ConServicioAsync(s => s.ErroresUnicaAsync(vista.Lote.Id, "otro-usuario")));

        // Corregidas, se suben tal cual (con la columna «Qué hay que corregir», que no se lee).
        var corregidas = errores.Filas.Select(f => f.ToArray()).ToList();
        corregidas[0] = Con(EntidadMaestra.Marca, corregidas[0], (PlantillaCorreccion.ClaveEstado, "Inactivo"));
        corregidas[1] = Con(EntidadMaestra.Marca, corregidas[1], ("Nombre", "Con nombre"));
        var (lote, error) = await _p.SubirAsync(EntidadMaestra.Marca, Csv(errores.Columnas.Select(c => c.Encabezado).ToList(), corregidas));
        Assert.True(lote != null, error);
        var otraVez = await _p.VerAsync(lote!.Value);
        Assert.Equal(0, otraVez.Rechazadas);
        Assert.Equal((1, 1), (otraVez.ParaCrear.Count, otraVez.ACambiar.Count));
    }
}
