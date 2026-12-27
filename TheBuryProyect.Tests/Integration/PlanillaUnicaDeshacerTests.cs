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
/// Q-43, L5: «Deshacer» de la planilla única contra la base (SQLite, datos sintéticos). Todo junto o nada: vuelve lo modificado a sus
/// datos de antes y da de baja lo creado, salvo que algo creado ya se haya usado o algo modificado haya cambiado después. Calidad de
/// datos queda al día al confirmar.
/// </summary>
[Collection("HttpIntegration")]
public class PlanillaUnicaDeshacerTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly PlanillaUnicaPrueba _p;

    public PlanillaUnicaDeshacerTests(CustomWebApplicationFactory factory) => _p = new PlanillaUnicaPrueba(factory);

    /// <summary>Sube las filas, comprueba que se puedan aplicar, la aplica y devuelve el resultado.</summary>
    private async Task<LotePlanillaViewModel> AplicadaAsync(EntidadMaestra entidad, params IReadOnlyList<string>[] filas)
    {
        var vista = await _p.PrepararAsync(entidad, filas);
        Assert.True(vista.SePuedeAplicar, string.Join(" | ", vista.Altas.SelectMany(a => a.Errores).Select(e => e.Texto)
            .Concat(vista.Modificaciones.Select(m => m.Mensaje ?? string.Empty))));
        var (lote, error) = await _p.AplicarAsync(vista.Lote.Id);
        Assert.True(lote != null, error);
        return await _p.VerAsync(vista.Lote.Id);
    }

    private async Task<string> DeshechaAsync(int loteId, PermisosDeshacerUnica? permisos = null)
    {
        var (exitoso, mensaje) = await _p.DeshacerAsync(loteId, permisos);
        Assert.True(exitoso, mensaje);
        return mensaje;
    }

    private static int Creado(LotePlanillaViewModel vista, int fila) => vista.Altas.Single(a => a.Fila == fila).EntidadId!.Value;

    private Task<EstadoImportacionLote> EstadoAsync(int loteId) =>
        _p.LeerAsync(db => db.ImportacionLotes.Where(l => l.Id == loteId).Select(l => l.Estado).SingleAsync());

    private Task<string> NombreAsync(EntidadMaestra entidad, int id) => _p.LeerAsync(db => entidad switch
    {
        EntidadMaestra.Cliente => db.Clientes.IgnoreQueryFilters().Where(c => c.Id == id).Select(c => c.Nombre).SingleAsync(),
        EntidadMaestra.Proveedor => db.Proveedores.IgnoreQueryFilters().Where(c => c.Id == id).Select(c => c.RazonSocial).SingleAsync(),
        EntidadMaestra.Producto => db.Productos.IgnoreQueryFilters().Where(c => c.Id == id).Select(c => c.Nombre).SingleAsync(),
        EntidadMaestra.Categoria => db.Categorias.IgnoreQueryFilters().Where(c => c.Id == id).Select(c => c.Nombre).SingleAsync(),
        _ => db.Marcas.IgnoreQueryFilters().Where(c => c.Id == id).Select(c => c.Nombre).SingleAsync(),
    });

    private Task<bool> DadoDeBajaAsync(EntidadMaestra entidad, int id) => _p.LeerAsync(db => entidad switch
    {
        EntidadMaestra.Cliente => db.Clientes.IgnoreQueryFilters().Where(c => c.Id == id).Select(c => c.IsDeleted).SingleAsync(),
        EntidadMaestra.Proveedor => db.Proveedores.IgnoreQueryFilters().Where(c => c.Id == id).Select(c => c.IsDeleted).SingleAsync(),
        EntidadMaestra.Producto => db.Productos.IgnoreQueryFilters().Where(c => c.Id == id).Select(c => c.IsDeleted).SingleAsync(),
        EntidadMaestra.Categoria => db.Categorias.IgnoreQueryFilters().Where(c => c.Id == id).Select(c => c.IsDeleted).SingleAsync(),
        _ => db.Marcas.IgnoreQueryFilters().Where(c => c.Id == id).Select(c => c.IsDeleted).SingleAsync(),
    });

    private Task<List<string>> AbiertasAsync(EntidadMaestra entidad, int id) =>
        _p.LeerAsync(db => db.InconsistenciasDatos.AsNoTracking()
            .Where(i => i.EntidadTipo == entidad && i.EntidadId == id && i.Estado == EstadoInconsistencia.Abierta)
            .Select(i => i.Regla).ToListAsync());

    // ---- Deshacer todo junto ----------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(EntidadMaestra.Cliente)]
    [InlineData(EntidadMaestra.Proveedor)]
    [InlineData(EntidadMaestra.Producto)]
    [InlineData(EntidadMaestra.Categoria)]
    [InlineData(EntidadMaestra.Marca)]
    public async Task Deshacer_VuelveLoModificadoASusDatosDeAntes_YDaDeBajaLoCreado_UnaSolaVez(EntidadMaestra entidad)
    {
        var e = await _p.EscenarioAsync(entidad);
        var (antesA, antesB) = (await NombreAsync(entidad, e.IdA), await NombreAsync(entidad, e.IdB));
        var bajada = Assert.Single(await _p.BajarAsync(entidad, e.IdA));
        var (nombreA, nombreB) = entidad == EntidadMaestra.Cliente
            ? ("Deshecho Porid", "Deshecho Porclave")
            : ("Deshecho por Id " + Codigo(""), "Deshecho por clave " + Codigo(""));
        var aplicada = await AplicadaAsync(entidad,
            Con(entidad, bajada, (e.Campo, nombreA)),
            Fila(entidad, [.. e.ClaveB, (e.Campo, nombreB)]),
            Fila(entidad, e.Nueva));
        var creado = Creado(aplicada, 4);
        Assert.Equal(nombreA, await NombreAsync(entidad, e.IdA));

        // Solo quien la subió.
        Assert.Equal((false, "No se encontró la planilla."), await _p.DeshacerAsync(aplicada.Lote.Id, usuario: "otro-usuario"));

        var mensaje = await DeshechaAsync(aplicada.Lote.Id);

        Assert.Equal($"Se deshizo la planilla: {CalidadDatosUi.Cantidad(entidad, 1)} {CalidadDatosUi.Concordar(entidad, "dado", "dada")} de baja "
                     + $"y {CalidadDatosUi.Cantidad(entidad, 2)} {CalidadDatosUi.Concordar(entidad, "vueltos", "vueltas")} a sus datos de antes.", mensaje);
        Assert.Equal(antesA, await NombreAsync(entidad, e.IdA));
        Assert.Equal(antesB, await NombreAsync(entidad, e.IdB));
        Assert.True(await DadoDeBajaAsync(entidad, creado));
        Assert.False(await DadoDeBajaAsync(entidad, e.IdA));
        var deshecha = await _p.VerAsync(aplicada.Lote.Id);
        Assert.Equal(EstadoImportacionLote.Deshecho, deshecha.Lote.Estado);
        Assert.NotNull(deshecha.Deshacer?.Deshecha);
        Assert.Equal(0, deshecha.Deshacer!.TotalBloqueos);

        // Un segundo «Deshacer» no hace nada.
        Assert.Equal((false, "Esta planilla ya se deshizo."), await _p.DeshacerAsync(aplicada.Lote.Id));
        Assert.Equal(antesA, await NombreAsync(entidad, e.IdA));
    }

    [Fact]
    public async Task Deshacer_UnaPrincipalYSusSubcategoriasCreadasJuntas_DaDeBajaPrimeroLasSubcategorias()
    {
        var existente = await _p.CategoriaAsync();
        var principal = Codigo("UCP");
        var aplicada = await AplicadaAsync(EntidadMaestra.Categoria,
            Fila(EntidadMaestra.Categoria, ("Codigo", principal), ("Nombre", "Principal " + principal)),
            Fila(EntidadMaestra.Categoria, ("Codigo", Codigo("UCS")), ("Nombre", "Sub uno " + principal), ("Padre", principal)),
            Fila(EntidadMaestra.Categoria, ("Codigo", Codigo("UCS")), ("Nombre", "Sub dos " + principal), ("Padre", principal)),
            Fila(EntidadMaestra.Categoria, ("Codigo", existente.Codigo), ("Descripcion", "De la planilla")));
        var creadas = aplicada.Altas.Select(a => a.EntidadId!.Value).ToList();
        Assert.Equal(3, creadas.Count);
        // La principal es la de Id más chico: darla de baja primero fallaría (el servicio no da de baja una categoría con subcategorías).
        Assert.Equal(creadas.Min(), Creado(aplicada, 2));

        var mensaje = await DeshechaAsync(aplicada.Lote.Id);

        Assert.Equal("Se deshizo la planilla: 3 categorías dadas de baja y 1 categoría vuelta a sus datos de antes.", mensaje);
        foreach (var id in creadas)
            Assert.True(await DadoDeBajaAsync(EntidadMaestra.Categoria, id));
        Assert.True(string.IsNullOrEmpty(await _p.LeerAsync(db => db.Categorias.Where(c => c.Id == existente.Id).Select(c => c.Descripcion).SingleAsync())));
    }

    /// <summary>
    /// Los códigos de barras de un producto creado por la planilla se guardan como características suyas: no son un uso, así que no
    /// impiden deshacer. Lo encontró la revisión del código: antes contaban como «producto caracteristica» y bloqueaban el deshacer
    /// entero.
    /// </summary>
    [Fact]
    public async Task Deshacer_UnProductoCreadoConCodigoDeBarras_SeDaDeBaja()
    {
        var (categoria, marca) = (await _p.CategoriaAsync(), await _p.MarcaAsync());
        await _p.AlicuotaAsync();
        var ean = Ean13("779" + (100_000_000 + int.Parse(Codigo(""))).ToString()[^9..]);
        var aplicada = await AplicadaAsync(EntidadMaestra.Producto,
            Fila(EntidadMaestra.Producto, [.. Nuevo(EntidadMaestra.Producto, categoria, marca), ("CodigoBarras", ean)]));
        var creado = Creado(aplicada, 2);
        Assert.Equal(1, await _p.LeerAsync(db => db.Set<ProductoCaracteristica>().CountAsync(c => c.ProductoId == creado)));

        var mensaje = await DeshechaAsync(aplicada.Lote.Id);

        Assert.Equal("Se deshizo la planilla: 1 producto dado de baja.", mensaje);
        Assert.True(await DadoDeBajaAsync(EntidadMaestra.Producto, creado));
    }

    /// <summary>EAN-13 con su dígito verificador, a partir de 12 dígitos.</summary>
    private static string Ean13(string doce)
    {
        var suma = doce.Select((c, i) => (c - '0') * (i % 2 == 0 ? 1 : 3)).Sum();
        return doce + ((10 - suma % 10) % 10);
    }

    // ---- Lo que lo impide: no se deshace nada ----------------------------------------------------------------------------

    [Fact]
    public async Task Deshacer_ConAlgoCreadoQueYaSeUso_NoDeshaceNada_YDiceQueFilaLoImpide()
    {
        // Categorías: una que cambia, una nueva que después recibe un producto activo y otra nueva sin uso.
        var (existente, marca) = (await _p.CategoriaAsync(), await _p.MarcaAsync());
        var cambiada = "Cambiada " + Codigo("");
        var (usada, libre) = (Codigo("UCU"), Codigo("UCL"));
        var categorias = await AplicadaAsync(EntidadMaestra.Categoria,
            Fila(EntidadMaestra.Categoria, ("Codigo", existente.Codigo), ("Nombre", cambiada)),
            Fila(EntidadMaestra.Categoria, ("Codigo", usada), ("Nombre", "Usada " + usada)),
            Fila(EntidadMaestra.Categoria, ("Codigo", libre), ("Nombre", "Libre " + libre)));
        var (idUsada, idLibre) = (Creado(categorias, 3), Creado(categorias, 4));
        await _p.ProductoAsync(await _p.LeerAsync(db => db.Categorias.AsNoTracking().SingleAsync(c => c.Id == idUsada)), marca);

        // Productos: uno que cambia y uno nuevo que después tiene un movimiento de stock.
        var existenteProducto = await _p.ProductoAsync(existente, marca);
        var productoCambiado = "Producto cambiado " + Codigo("");
        var productos = await AplicadaAsync(EntidadMaestra.Producto,
            Fila(EntidadMaestra.Producto, ("Codigo", existenteProducto.Codigo), ("Nombre", productoCambiado)),
            Fila(EntidadMaestra.Producto, Nuevo(EntidadMaestra.Producto, existente, marca)));
        var idProducto = Creado(productos, 3);
        await _p.CambiarAsync(db =>
        {
            db.Set<MovimientoStock>().Add(new MovimientoStock { ProductoId = idProducto, Tipo = TipoMovimiento.Entrada, Cantidad = 5m, Motivo = "Recepción de prueba" });
            return Task.CompletedTask;
        });

        foreach (var (lote, fila, motivo) in new[]
                 {
                     (categorias.Lote.Id, 3, "Ya se usó: tiene productos."),
                     (productos.Lote.Id, 3, "Ya se usó: tiene movimientos de stock."),
                 })
        {
            var (exitoso, mensaje) = await _p.DeshacerAsync(lote);
            Assert.False(exitoso);
            Assert.StartsWith("No se deshizo: una fila no se puede deshacer y la planilla se deshace toda junta o nada.", mensaje);
            Assert.Equal(EstadoImportacionLote.Aplicado, await EstadoAsync(lote));
            var resumen = (await _p.VerAsync(lote)).Deshacer!;
            Assert.Null(resumen.Deshecha);
            var bloqueo = Assert.Single(resumen.Bloqueos);
            Assert.Equal((fila, motivo), (bloqueo.Fila, bloqueo.Motivo));
        }

        // Todo o nada: lo modificado sigue como lo dejó la planilla y lo creado sin uso no se dio de baja.
        Assert.Equal(cambiada, await NombreAsync(EntidadMaestra.Categoria, existente.Id));
        Assert.Equal(productoCambiado, await NombreAsync(EntidadMaestra.Producto, existenteProducto.Id));
        Assert.False(await DadoDeBajaAsync(EntidadMaestra.Categoria, idLibre));
        Assert.False(await DadoDeBajaAsync(EntidadMaestra.Categoria, idUsada));
        Assert.False(await DadoDeBajaAsync(EntidadMaestra.Producto, idProducto));
    }

    [Fact]
    public async Task Deshacer_ConAlgoModificadoQueCambioDespues_NoDeshaceNada_YConElDatoComoLoDejoSeDeshace()
    {
        var marca = await _p.MarcaAsync();
        var bajada = Assert.Single(await _p.BajarAsync(EntidadMaestra.Marca, marca.Id));
        var dePlanilla = "De la planilla " + Codigo("");
        var aplicada = await AplicadaAsync(EntidadMaestra.Marca,
            Con(EntidadMaestra.Marca, bajada, ("Nombre", dePlanilla)),
            Fila(EntidadMaestra.Marca, Nuevo(EntidadMaestra.Marca)));
        var creada = Creado(aplicada, 3);
        async Task NombrarAsync(string nombre) =>
            await _p.CambiarAsync(async db => (await db.Marcas.SingleAsync(m => m.Id == marca.Id)).Nombre = nombre);

        await NombrarAsync("Cambiada a mano " + Codigo(""));
        var (exitoso, mensaje) = await _p.DeshacerAsync(aplicada.Lote.Id);

        Assert.False(exitoso);
        Assert.StartsWith("No se deshizo: una fila no se puede deshacer", mensaje);
        var bloqueo = Assert.Single((await _p.VerAsync(aplicada.Lote.Id)).Deshacer!.Bloqueos);
        Assert.Equal((2, "Se cambió después de aplicar la planilla: Nombre."), (bloqueo.Fila, bloqueo.Motivo));
        Assert.False(await DadoDeBajaAsync(EntidadMaestra.Marca, creada));
        Assert.Equal(EstadoImportacionLote.Aplicado, await EstadoAsync(aplicada.Lote.Id));

        // Con el dato otra vez como lo dejó la planilla, se deshace.
        await NombrarAsync(dePlanilla);
        await DeshechaAsync(aplicada.Lote.Id);
        Assert.Equal(marca.Nombre, await NombreAsync(EntidadMaestra.Marca, marca.Id));
        Assert.True(await DadoDeBajaAsync(EntidadMaestra.Marca, creada));
        var resumen = (await _p.VerAsync(aplicada.Lote.Id)).Deshacer!;
        Assert.NotNull(resumen.Deshecha);
        Assert.Empty(resumen.Bloqueos);
    }

    // ---- Permisos y qué planilla ------------------------------------------------------------------------------------------

    [Fact]
    public async Task Deshacer_PideEliminarSiCreoYEditarSiModifico()
    {
        var (marca, otra) = (await _p.MarcaAsync(), await _p.MarcaAsync());
        var mixta = await AplicadaAsync(EntidadMaestra.Marca,
            Fila(EntidadMaestra.Marca, ("Codigo", marca.Codigo), ("Descripcion", "Mixta " + Codigo(""))),
            Fila(EntidadMaestra.Marca, Nuevo(EntidadMaestra.Marca)));
        var creada = Creado(mixta, 3);

        Assert.Equal((false, "Tu rol no permite dar de baja marcas: deshacer esta planilla da de baja lo que creó."),
            await _p.DeshacerAsync(mixta.Lote.Id, new PermisosDeshacerUnica(Eliminar: false, Editar: true)));
        Assert.Equal((false, "Tu rol no permite editar marcas: deshacer esta planilla vuelve a sus datos de antes lo que cambió."),
            await _p.DeshacerAsync(mixta.Lote.Id, new PermisosDeshacerUnica(Eliminar: true, Editar: false)));
        Assert.Equal(EstadoImportacionLote.Aplicado, await EstadoAsync(mixta.Lote.Id));
        Assert.Null((await _p.VerAsync(mixta.Lote.Id)).Deshacer);
        Assert.False(await DadoDeBajaAsync(EntidadMaestra.Marca, creada));

        // Solo lo que hace falta: la que solo cambió no pide «Eliminar»; la que solo creó no pide editar.
        var soloCambia = await AplicadaAsync(EntidadMaestra.Marca, Fila(EntidadMaestra.Marca, ("Codigo", otra.Codigo), ("Descripcion", "Solo cambia")));
        await DeshechaAsync(soloCambia.Lote.Id, new PermisosDeshacerUnica(Eliminar: false, Editar: true));
        var soloCrea = await AplicadaAsync(EntidadMaestra.Marca, Fila(EntidadMaestra.Marca, Nuevo(EntidadMaestra.Marca)));
        await DeshechaAsync(soloCrea.Lote.Id, new PermisosDeshacerUnica(Eliminar: true, Editar: false));
        await DeshechaAsync(mixta.Lote.Id);
        Assert.True(await DadoDeBajaAsync(EntidadMaestra.Marca, creada));
    }

    [Fact]
    public async Task Deshacer_SoloUnaPlanillaUnicaAplicada_YLosDeshacerDeAntesNoLaToman()
    {
        var marca = await _p.MarcaAsync();
        var previa = await _p.PrepararAsync(EntidadMaestra.Marca, Fila(EntidadMaestra.Marca, ("Codigo", marca.Codigo), ("Descripcion", "Sin aplicar")));
        Assert.Equal((false, "Esta planilla no se aplicó: no hay nada para deshacer."), await _p.DeshacerAsync(previa.Lote.Id));
        Assert.True(await _p.ConServicioAsync(s => s.DescartarAsync(PerfilPlanilla.Unica, previa.Lote.Id, Usuario)));
        Assert.Equal((false, "Esta planilla no se aplicó: no hay nada para deshacer."), await _p.DeshacerAsync(previa.Lote.Id));

        // Un lote aplicado de «Dar de alta» o de «Cambiar datos» no se deshace con este.
        foreach (var tipo in new[] { TipoImportacionLote.Alta, TipoImportacionLote.Modificacion })
        {
            var otro = await _p.GuardarAsync(new ImportacionLote
            {
                Tipo = tipo, Estado = EstadoImportacionLote.Aplicado, Entidad = EntidadMaestra.Marca, Usuario = Usuario, Inicio = DateTime.UtcNow,
            });
            Assert.Equal((false, "No se encontró la planilla."), await _p.DeshacerAsync(otro.Id));
        }

        // Y al revés: los deshacer de «Dar de alta» y de «Cambiar datos» no toman una planilla única.
        var aplicada = await AplicadaAsync(EntidadMaestra.Marca, Fila(EntidadMaestra.Marca, Nuevo(EntidadMaestra.Marca)));
        Assert.Equal((false, "No se encontró la planilla."), await _p.ConServicioAsync(s => s.DeshacerAltaAsync(aplicada.Lote.Id, Usuario)));
        Assert.Equal((false, "No se encontró la planilla."),
            await _p.ConServicioAsync(s => s.DeshacerDatosAsync(aplicada.Lote.Id, Usuario, new PermisosCorreccion(EditarEntidad: true, CambiarImportes: true))));
        Assert.Equal(EstadoImportacionLote.Aplicado, await EstadoAsync(aplicada.Lote.Id));
        Assert.False(await DadoDeBajaAsync(EntidadMaestra.Marca, Creado(aplicada, 2)));
    }

    // ---- Calidad de datos ---------------------------------------------------------------------------------------------------

    [Fact]
    public async Task TrasDeshacer_LoDadoDeBajaNoQuedaPendiente_YLoVueltoAtrasVuelveASusInconsistencias()
    {
        // Clientes: uno con los provisionales, que la planilla corrige, y uno nuevo sin domicilio ni condición.
        var provisional = await _p.ClienteAsync(c =>
        {
            c.Domicilio = ValoresProvisionales.DomicilioCliente;
            c.CondicionIva = CondicionIvaCliente.PendienteDeterminar;
            c.Telefono = "000 4555555";
        });
        string[] reglasCliente = ["CLI-DOM-PROVISIONAL", "CLI-IVA-PENDIENTE", "CLI-TEL-AREA-PROVISIONAL"];
        var abiertas = await AbiertasAsync(EntidadMaestra.Cliente, provisional.Id);
        Assert.All(reglasCliente, r => Assert.Contains(r, abiertas));
        var clientes = await AplicadaAsync(EntidadMaestra.Cliente,
            Fila(EntidadMaestra.Cliente, ("TipoDocumento", "DNI"), ("NumeroDocumento", provisional.NumeroDocumento),
                ("Domicilio", "San Martín 450"), ("CondicionIva", "Consumidor Final"), ("Telefono", "02226 401111")),
            Fila(EntidadMaestra.Cliente, ("TipoDocumento", "DNI"), ("NumeroDocumento", Documento()), ("Apellido", "Deshacer"), ("Nombre", "Provisional")));
        var nuevo = Creado(clientes, 3);
        Assert.Empty((await AbiertasAsync(EntidadMaestra.Cliente, provisional.Id)).Intersect(reglasCliente));
        Assert.Contains("CLI-DOM-PROVISIONAL", await AbiertasAsync(EntidadMaestra.Cliente, nuevo));

        // Proveedores: uno provisional que la planilla duplica con uno nuevo, y otro provisional al que le carga el CUIT real.
        var razon = "Duplicado deshacer " + Codigo("") + " SA";
        var duplicado = await _p.ProveedorAsync(razon, ValoresProvisionales.CuitProveedor);
        var sinCuit = await _p.ProveedorAsync("Sin CUIT deshacer " + Codigo("") + " SA", ValoresProvisionales.CuitProveedor);
        Assert.Contains("PRV-CUIT-PROVISIONAL", await AbiertasAsync(EntidadMaestra.Proveedor, sinCuit.Id));
        var bajada = Assert.Single(await _p.BajarAsync(EntidadMaestra.Proveedor, sinCuit.Id));
        var proveedores = await AplicadaAsync(EntidadMaestra.Proveedor,
            Fila(EntidadMaestra.Proveedor, ("RazonSocial", razon)),
            Con(EntidadMaestra.Proveedor, bajada, ("Cuit", CuitValido())));
        var nuevoProveedor = Creado(proveedores, 2);
        Assert.Contains("PRV-POSIBLE-DUPLICADO", await AbiertasAsync(EntidadMaestra.Proveedor, duplicado.Id));
        Assert.Contains("PRV-POSIBLE-DUPLICADO", await AbiertasAsync(EntidadMaestra.Proveedor, nuevoProveedor));
        Assert.DoesNotContain("PRV-CUIT-PROVISIONAL", await AbiertasAsync(EntidadMaestra.Proveedor, sinCuit.Id));

        await DeshechaAsync(clientes.Lote.Id);
        await DeshechaAsync(proveedores.Lote.Id);

        // Lo vuelto atrás tiene otra vez sus provisionales (Q-43: vuelven tal cual) y Calidad de datos los vuelve a marcar.
        var vuelto = await _p.LeerAsync(db => db.Clientes.AsNoTracking().SingleAsync(c => c.Id == provisional.Id));
        Assert.Equal((ValoresProvisionales.DomicilioCliente, CondicionIvaCliente.PendienteDeterminar, "000 4555555"),
            (vuelto.Domicilio, vuelto.CondicionIva, vuelto.Telefono));
        abiertas = await AbiertasAsync(EntidadMaestra.Cliente, provisional.Id);
        Assert.All(reglasCliente, r => Assert.Contains(r, abiertas));
        Assert.Equal(ValoresProvisionales.CuitProveedor,
            await _p.LeerAsync(db => db.Proveedores.Where(p => p.Id == sinCuit.Id).Select(p => p.Cuit).SingleAsync()));
        Assert.Contains("PRV-CUIT-PROVISIONAL", await AbiertasAsync(EntidadMaestra.Proveedor, sinCuit.Id));

        // Lo dado de baja no queda pendiente, ni el posible duplicado que causaba en el otro proveedor.
        Assert.True(await DadoDeBajaAsync(EntidadMaestra.Cliente, nuevo));
        Assert.Empty(await AbiertasAsync(EntidadMaestra.Cliente, nuevo));
        Assert.Empty(await AbiertasAsync(EntidadMaestra.Proveedor, nuevoProveedor));
        var delDuplicado = await AbiertasAsync(EntidadMaestra.Proveedor, duplicado.Id);
        Assert.DoesNotContain("PRV-POSIBLE-DUPLICADO", delDuplicado);
        Assert.Contains("PRV-CUIT-PROVISIONAL", delDuplicado);
    }
}
