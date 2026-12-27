using Microsoft.EntityFrameworkCore;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services;
using TheBuryProject.Services.CalidadDatos;
using TheBuryProject.Services.Planillas;
using TheBuryProject.Tests.Helpers;
using TheBuryProject.ViewModels;
using static TheBuryProject.Tests.Helpers.PlanillaUnicaPrueba;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Q-43, L4: «Aplicar» de la planilla única contra la base (SQLite, datos sintéticos). Todo junto o nada, una sola vez, solo quien la
/// subió y con los datos de ese momento; lo creado y lo modificado quedan revisados por Calidad de datos.
/// </summary>
[Collection("HttpIntegration")]
public class PlanillaUnicaAplicarTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly PlanillaUnicaPrueba _p;

    public PlanillaUnicaAplicarTests(CustomWebApplicationFactory factory) => _p = new PlanillaUnicaPrueba(factory);

    private static FilaCorreccionVista Modifica(LotePlanillaViewModel vista, int fila) => vista.Modificaciones.Single(f => f.Fila == fila);

    private static FilaAltaVista Crea(LotePlanillaViewModel vista, int fila) => vista.Altas.Single(f => f.Fila == fila);

    private async Task<ImportacionLote> AplicadaAsync(int loteId, PermisosPlanillaUnica? permisos = null)
    {
        var (lote, error) = await _p.AplicarAsync(loteId, permisos);
        Assert.True(lote != null, error);
        return lote!;
    }

    private Task<List<string>> AbiertasAsync(EntidadMaestra entidad, int id) =>
        _p.LeerAsync(db => db.InconsistenciasDatos.AsNoTracking()
            .Where(i => i.EntidadTipo == entidad && i.EntidadId == id && i.Estado == EstadoInconsistencia.Abierta)
            .Select(i => i.Regla).ToListAsync());

    private Task<string> NombreAsync(EntidadMaestra entidad, int id) => _p.LeerAsync(db => entidad switch
    {
        EntidadMaestra.Cliente => db.Clientes.Where(c => c.Id == id).Select(c => c.Nombre).SingleAsync(),
        EntidadMaestra.Proveedor => db.Proveedores.Where(c => c.Id == id).Select(c => c.RazonSocial).SingleAsync(),
        EntidadMaestra.Producto => db.Productos.Where(c => c.Id == id).Select(c => c.Nombre).SingleAsync(),
        EntidadMaestra.Categoria => db.Categorias.Where(c => c.Id == id).Select(c => c.Nombre).SingleAsync(),
        _ => db.Marcas.Where(c => c.Id == id).Select(c => c.Nombre).SingleAsync(),
    });

    // ---- Aplicar: todo junto, una vez, solo quien la subió ---------------------------------------------------------------

    [Theory]
    [InlineData(EntidadMaestra.Cliente)]
    [InlineData(EntidadMaestra.Proveedor)]
    [InlineData(EntidadMaestra.Producto)]
    [InlineData(EntidadMaestra.Categoria)]
    [InlineData(EntidadMaestra.Marca)]
    public async Task Aplicar_ModificaLoDeIdYLoDeClave_YCrea_UnaSolaVez(EntidadMaestra entidad)
    {
        var e = await _p.EscenarioAsync(entidad);
        var bajada = Assert.Single(await _p.BajarAsync(entidad, e.IdA));
        var (nombreA, nombreB) = entidad == EntidadMaestra.Cliente
            ? ("Aplicado Porid", "Aplicado Porclave")
            : ("Aplicado por Id " + Codigo(""), "Aplicado por clave " + Codigo(""));
        var vista = await _p.PrepararAsync(entidad,
            Con(entidad, bajada, (e.Campo, nombreA)),
            Fila(entidad, [.. e.ClaveB, (e.Campo, nombreB)]),
            Fila(entidad, e.Nueva));
        Assert.True(vista.SePuedeAplicar);

        Assert.Equal("No se encontró la vista previa.", (await _p.AplicarAsync(vista.Lote.Id, usuario: "otro-usuario")).Error);
        var lote = await AplicadaAsync(vista.Lote.Id);

        Assert.Equal(EstadoImportacionLote.Aplicado, lote.Estado);
        Assert.Equal((1, 2, 0, 0, 0), (lote.Creados, lote.Modificados, lote.SinCambios, lote.Conflictos, lote.Errores));
        Assert.Equal(nombreA, await NombreAsync(entidad, e.IdA));
        Assert.Equal(nombreB, await NombreAsync(entidad, e.IdB));
        var resultado = await _p.VerAsync(vista.Lote.Id);
        Assert.False(resultado.Pendiente);
        Assert.All(resultado.Modificaciones, f => Assert.True(f.Aplicado));
        var creada = Assert.Single(resultado.Altas);
        Assert.True(creada.Aplicado);
        Assert.NotNull(creada.EntidadId);
        Assert.Equal(PrecioService.MensajePlanillaYaUsada, (await _p.AplicarAsync(vista.Lote.Id)).Error);
    }

    [Fact]
    public async Task LaMismaPlanilla_SubidaDosVeces_NoCambiaNada_SalvoElProveedorSinCuit()
    {
        var (categoria, marca) = (await _p.CategoriaAsync(), await _p.MarcaAsync());
        var principal = Codigo("UCP");
        var archivos = new (EntidadMaestra Entidad, string[][] Filas)[]
        {
            (EntidadMaestra.Categoria,
            [
                Fila(EntidadMaestra.Categoria, ("Codigo", principal), ("Nombre", "Principal dos veces " + principal)),
                Fila(EntidadMaestra.Categoria, ("Codigo", Codigo("UCS")), ("Nombre", "Sub dos veces"), ("Padre", principal)),
            ]),
            (EntidadMaestra.Producto,
            [
                Fila(EntidadMaestra.Producto, [.. Nuevo(EntidadMaestra.Producto, categoria, marca), ("CostoConIva", "800,00"),
                    ("RequiereNumeroSerie", "NO"), ("Descripcion", "Dos veces")]),
            ]),
            (EntidadMaestra.Cliente,
            [
                Fila(EntidadMaestra.Cliente, [.. Nuevo(EntidadMaestra.Cliente), ("CuilCuit", "")]),
                // Sin domicilio ni condición: quedan los provisionales, y al subirla otra vez siguen igual.
                Fila(EntidadMaestra.Cliente, ("TipoDocumento", "DNI"), ("NumeroDocumento", Documento()), ("Apellido", "Sin"), ("Nombre", "Datos")),
            ]),
            (EntidadMaestra.Proveedor,
            [
                Fila(EntidadMaestra.Proveedor, Nuevo(EntidadMaestra.Proveedor)),
                Fila(EntidadMaestra.Proveedor, ("RazonSocial", "Sin CUIT dos veces " + Codigo("") + " SA")),
            ]),
        };

        foreach (var (entidad, filas) in archivos)
        {
            var primera = await _p.PrepararAsync(entidad, filas);
            Assert.True(primera.SePuedeAplicar, entidad.ToString());
            await AplicadaAsync(primera.Lote.Id);

            var segunda = await _p.PrepararAsync(entidad, filas);

            Assert.Equal(0, segunda.Rechazadas);
            if (entidad == EntidadMaestra.Proveedor)
            {
                // El CUIT provisional no identifica: esa fila vuelve a crear, con el aviso del posible duplicado.
                var sinCuit = Crea(segunda, 3);
                Assert.Equal(AccionImportacionItem.Crear, sinCuit.Accion);
                Assert.Contains(sinCuit.Avisos!, a => a.Texto.Contains("Posible duplicado", StringComparison.Ordinal));
                Assert.Equal(AccionImportacionItem.SinCambios, Modifica(segunda, 2).Accion);
                continue;
            }
            Assert.Empty(segunda.Altas);
            Assert.All(segunda.Modificaciones, f =>
            {
                Assert.True(f.Accion == AccionImportacionItem.SinCambios, $"{entidad} fila {f.Fila}: {f.Accion} {f.Mensaje}");
                Assert.Null(f.Mensaje);
            });
            Assert.False(segunda.SePuedeAplicar);
            Assert.Equal("La planilla no trae nada para crear ni para cambiar.", (await _p.AplicarAsync(segunda.Lote.Id)).Error);
        }
    }

    // ---- Calidad de datos revisa lo aplicado ----------------------------------------------------------------------------

    [Fact]
    public async Task AlAplicar_CalidadDeDatosMarcaLosProvisionales_YLosPosiblesDuplicados_YResuelveLoCorregido()
    {
        var razon = "Duplicado provisional " + Codigo("") + " SA";
        var aCorregir = await _p.ClienteAsync(c => c.Domicilio = ValoresProvisionales.DomicilioCliente);
        Assert.Contains("CLI-DOM-PROVISIONAL", await AbiertasAsync(EntidadMaestra.Cliente, aCorregir.Id));
        var bajada = Assert.Single(await _p.BajarAsync(EntidadMaestra.Cliente, aCorregir.Id));

        var proveedores = await _p.PrepararAsync(EntidadMaestra.Proveedor,
            Fila(EntidadMaestra.Proveedor, ("RazonSocial", razon)),
            Fila(EntidadMaestra.Proveedor, ("RazonSocial", razon.ToUpperInvariant())));
        var clientes = await _p.PrepararAsync(EntidadMaestra.Cliente,
            Fila(EntidadMaestra.Cliente, ("TipoDocumento", "DNI"), ("NumeroDocumento", Documento()), ("Apellido", "Provisional"),
                ("Nombre", "Todo"), ("Telefono", "000 4555555")),
            Con(EntidadMaestra.Cliente, bajada, ("Domicilio", "San Martín 450")));
        Assert.True(proveedores.SePuedeAplicar);
        Assert.True(clientes.SePuedeAplicar, string.Join(" | ", clientes.Altas.SelectMany(a => a.Errores).Select(e => e.Texto)));

        await AplicadaAsync(proveedores.Lote.Id);
        await AplicadaAsync(clientes.Lote.Id);

        var idsProveedores = (await _p.VerAsync(proveedores.Lote.Id)).Altas.Select(a => a.EntidadId!.Value).ToList();
        Assert.Equal(2, idsProveedores.Count);
        foreach (var id in idsProveedores)
        {
            var reglas = await AbiertasAsync(EntidadMaestra.Proveedor, id);
            Assert.Contains("PRV-CUIT-PROVISIONAL", reglas);
            Assert.Contains("PRV-POSIBLE-DUPLICADO", reglas);
        }
        var creado = Assert.Single((await _p.VerAsync(clientes.Lote.Id)).Altas).EntidadId!.Value;
        var delCliente = await AbiertasAsync(EntidadMaestra.Cliente, creado);
        Assert.Contains("CLI-DOM-PROVISIONAL", delCliente);
        Assert.Contains("CLI-IVA-PENDIENTE", delCliente);
        Assert.Contains("CLI-TEL-AREA-PROVISIONAL", delCliente);
        Assert.DoesNotContain("CLI-DOM-PROVISIONAL", await AbiertasAsync(EntidadMaestra.Cliente, aCorregir.Id));
    }

    // ---- Todo o nada ----------------------------------------------------------------------------------------------------

    [Fact]
    public async Task ConUnaFilaRechazada_NoSeAplicaNinguna()
    {
        var marca = await _p.MarcaAsync();
        var bajada = Assert.Single(await _p.BajarAsync(EntidadMaestra.Marca, marca.Id));
        var nueva = Nuevo(EntidadMaestra.Marca);
        var vista = await _p.PrepararAsync(EntidadMaestra.Marca,
            Con(EntidadMaestra.Marca, bajada, ("Nombre", "No se aplica " + Codigo(""))),
            Fila(EntidadMaestra.Marca, nueva),
            Fila(EntidadMaestra.Marca, ("Codigo", Codigo("UN"))));
        Assert.Equal(1, vista.Rechazadas);
        Assert.False(vista.SePuedeAplicar);

        var (lote, error) = await _p.AplicarAsync(vista.Lote.Id);

        Assert.Null(lote);
        Assert.StartsWith("Una fila no se puede aplicar", error);
        Assert.Equal(marca.Nombre, await NombreAsync(EntidadMaestra.Marca, marca.Id));
        Assert.Equal(0, await _p.LeerAsync(db => db.Marcas.CountAsync(m => m.Codigo == nueva[0].Valor)));
        Assert.True((await _p.VerAsync(vista.Lote.Id)).Pendiente);
    }

    [Fact]
    public async Task SiCambioAlgoDesdeLaVistaPrevia_NoSeAplicaNada_YCadaFilaDiceElMotivo()
    {
        var (marca, porClave, otra) = (await _p.MarcaAsync(), await _p.MarcaAsync(), await _p.MarcaAsync());
        var bajada = Assert.Single(await _p.BajarAsync(EntidadMaestra.Marca, marca.Id));
        var nueva = Nuevo(EntidadMaestra.Marca);
        var codigoNuevo = nueva[0].Valor;
        var porId = await _p.PrepararAsync(EntidadMaestra.Marca,
            Con(EntidadMaestra.Marca, bajada, ("Nombre", "Por Id " + Codigo(""))),
            Fila(EntidadMaestra.Marca, nueva));
        var conClave = await _p.PrepararAsync(EntidadMaestra.Marca,
            Fila(EntidadMaestra.Marca, ("Codigo", porClave.Codigo), ("Nombre", "Por clave " + Codigo(""))),
            Fila(EntidadMaestra.Marca, ("Codigo", otra.Codigo), ("Descripcion", "Se aplicaría")));
        Assert.True(porId.SePuedeAplicar && conClave.SePuedeAplicar);

        // Después de la vista previa, alguien cambia dos marcas y crea una con el código que la planilla iba a crear.
        await _p.LeerAsync(async db =>
        {
            await db.Marcas.Where(m => m.Id == marca.Id || m.Id == porClave.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(m => m.Descripcion, "Cambiada a mano"));
            db.Marcas.Add(new Marca { Codigo = codigoNuevo, Nombre = "Creada a mano " + codigoNuevo, Activo = true });
            return await db.SaveChangesAsync();
        });

        var (lotePorId, errorPorId) = await _p.AplicarAsync(porId.Lote.Id);
        var (loteConClave, errorConClave) = await _p.AplicarAsync(conClave.Lote.Id);

        Assert.Null(lotePorId);
        Assert.StartsWith("Desde la vista previa cambió algo: 2 filas ya no se pueden aplicar", errorPorId);
        Assert.Null(loteConClave);
        Assert.StartsWith("Desde la vista previa cambió algo: una fila ya no se puede aplicar", errorConClave);
        Assert.Equal(marca.Nombre, await NombreAsync(EntidadMaestra.Marca, marca.Id));
        Assert.Equal(porClave.Nombre, await NombreAsync(EntidadMaestra.Marca, porClave.Id));
        Assert.Null(await _p.LeerAsync(db => db.Marcas.Where(m => m.Id == otra.Id).Select(m => m.Descripcion).SingleAsync()));

        var vistaPorId = await _p.VerAsync(porId.Lote.Id);
        Assert.True(vistaPorId.Pendiente);
        Assert.False(vistaPorId.SePuedeAplicar);
        Assert.Equal(AccionImportacionItem.ConflictoVersion, Modifica(vistaPorId, 2).Accion);
        Assert.Contains("descargala de nuevo", Modifica(vistaPorId, 2).Mensaje);
        var alta = Crea(vistaPorId, 3);
        Assert.Equal(AccionImportacionItem.Conflicto, alta.Accion);
        Assert.Contains(alta.Errores, e => e.Texto.Contains(PlanillaService.MensajeCambioDesdeVistaPrevia, StringComparison.Ordinal));
        var vistaConClave = await _p.VerAsync(conClave.Lote.Id);
        Assert.Equal("Cambió desde la vista previa: subila de nuevo.", Modifica(vistaConClave, 2).Mensaje);
        Assert.Equal(AccionImportacionItem.Modificar, Modifica(vistaConClave, 3).Accion);
        Assert.Equal((1, 1), (vistaConClave.Lote.Modificados, vistaConClave.Lote.Conflictos));

        // Para corregir se bajan solo las filas que ya no se aplican.
        var errores = await _p.ConServicioAsync(s => s.ErroresUnicaAsync(porId.Lote.Id, Usuario));
        Assert.Equal(2, errores!.Filas.Count);
    }

    /// <summary>
    /// Una fila encontrada por su código (sin Id) no escribe sobre un registro que ya no tiene ese código. La huella no incluye el
    /// código, así que hay que volver a buscarlo al aplicar. Lo encontró la revisión del código: antes, si alguien le cambiaba el
    /// código a la marca después de la vista previa, la fila se aplicaba igual sobre ella.
    /// </summary>
    [Fact]
    public async Task SiAlRegistroEncontradoPorSuClaveLeCambiaronLaClave_NoSeAplicaNada()
    {
        var marca = await _p.MarcaAsync();
        var vista = await _p.PrepararAsync(EntidadMaestra.Marca,
            Fila(EntidadMaestra.Marca, ("Codigo", marca.Codigo), ("Descripcion", "De la planilla")));
        Assert.True(vista.SePuedeAplicar);

        // Después de la vista previa alguien le cambia el código; el nombre, la descripción y el país (lo que mira la huella) quedan.
        var codigoNuevo = Codigo("UMX");
        await _p.LeerAsync(db => db.Marcas.Where(m => m.Id == marca.Id).ExecuteUpdateAsync(s => s.SetProperty(m => m.Codigo, codigoNuevo)));

        var (lote, error) = await _p.AplicarAsync(vista.Lote.Id);

        Assert.Null(lote);
        Assert.StartsWith("Desde la vista previa cambió algo: una fila ya no se puede aplicar", error);
        Assert.Null(await _p.LeerAsync(db => db.Marcas.Where(m => m.Id == marca.Id).Select(m => m.Descripcion).SingleAsync()));
        var despues = await _p.VerAsync(vista.Lote.Id);
        Assert.Equal(AccionImportacionItem.ConflictoVersion, Modifica(despues, 2).Accion);
        Assert.Equal("Cambió desde la vista previa: subila de nuevo.", Modifica(despues, 2).Mensaje);
    }

    /// <summary>
    /// L9: una fila que crea y está bien no cuenta como rechazada cuando otra fila (una que modifica) frena la planilla: sigue para
    /// crear, sin motivo, y no baja entre las filas con error. Antes quedaba como error, sin mensaje.
    /// </summary>
    [Fact]
    public async Task SiUnaModificacionCambioDesdeLaVistaPrevia_LaFilaQueCreaYEstaBien_SigueParaCrear()
    {
        var marca = await _p.MarcaAsync();
        var bajada = Assert.Single(await _p.BajarAsync(EntidadMaestra.Marca, marca.Id));
        var nueva = Nuevo(EntidadMaestra.Marca);
        var vista = await _p.PrepararAsync(EntidadMaestra.Marca,
            Con(EntidadMaestra.Marca, bajada, ("Nombre", "Por Id " + Codigo(""))),
            Fila(EntidadMaestra.Marca, nueva));
        Assert.True(vista.SePuedeAplicar);
        await _p.CambiarAsync(async db => (await db.Marcas.SingleAsync(m => m.Id == marca.Id)).Descripcion = "Cambiada a mano");

        var (lote, error) = await _p.AplicarAsync(vista.Lote.Id);

        Assert.Null(lote);
        Assert.Equal("Desde la vista previa cambió algo: una fila ya no se puede aplicar. No se aplicó nada: abajo está el motivo de cada una.", error);
        Assert.Equal(0, await _p.LeerAsync(db => db.Marcas.CountAsync(m => m.Codigo == nueva[0].Valor)));
        var despues = await _p.VerAsync(vista.Lote.Id);
        Assert.Equal(AccionImportacionItem.ConflictoVersion, Modifica(despues, 2).Accion);
        var alta = Crea(despues, 3);
        Assert.Equal(AccionImportacionItem.Crear, alta.Accion);
        Assert.Empty(alta.Errores);
        Assert.False(alta.Aplicado);
        Assert.Equal((1, 1, 0), (despues.Lote.Creados, despues.Lote.Conflictos, despues.Lote.Errores));
        var errores = await _p.ConServicioAsync(s => s.ErroresUnicaAsync(vista.Lote.Id, Usuario));
        Assert.Single(errores!.Filas);
    }

    // ---- Permisos, Estado, precios y stock ------------------------------------------------------------------------------

    [Fact]
    public async Task AlAplicar_LosPermisosSeVuelvenAControlar()
    {
        var marca = await _p.MarcaAsync();
        var bajada = Assert.Single(await _p.BajarAsync(EntidadMaestra.Marca, marca.Id));
        var vista = await _p.PrepararAsync(EntidadMaestra.Marca,
            Con(EntidadMaestra.Marca, bajada, ("Nombre", "Con permisos " + Codigo(""))),
            Fila(EntidadMaestra.Marca, Nuevo(EntidadMaestra.Marca)));

        Assert.Contains("no permite crear", (await _p.AplicarAsync(vista.Lote.Id, new PermisosPlanillaUnica(Crear: false, Editar: true))).Error);
        Assert.Contains("no permite editar", (await _p.AplicarAsync(vista.Lote.Id, new PermisosPlanillaUnica(Crear: true, Editar: false))).Error);
        Assert.Equal(marca.Nombre, await NombreAsync(EntidadMaestra.Marca, marca.Id));
        await AplicadaAsync(vista.Lote.Id);
    }

    [Fact]
    public async Task AlAplicar_ElEstadoCambia_ElPaisDeOrigenSeModifica_YLaAltaInactivaQuedaInactiva()
    {
        var marca = await _p.MarcaAsync();
        var bajada = Assert.Single(await _p.BajarAsync(EntidadMaestra.Marca, marca.Id));
        var nueva = Nuevo(EntidadMaestra.Marca);
        var vista = await _p.PrepararAsync(EntidadMaestra.Marca,
            Con(EntidadMaestra.Marca, bajada, (PlantillaCorreccion.ClaveEstado, "Inactivo"), ("PaisOrigen", "Japón")),
            Fila(EntidadMaestra.Marca, [.. nueva, (PlantillaCorreccion.ClaveEstado, "Inactivo")]));

        await AplicadaAsync(vista.Lote.Id);

        var modificada = await _p.LeerAsync(db => db.Marcas.AsNoTracking().SingleAsync(m => m.Id == marca.Id));
        Assert.False(modificada.Activo);
        Assert.Equal("Japón", modificada.PaisOrigen);
        Assert.False(await _p.LeerAsync(db => db.Marcas.Where(m => m.Codigo == nueva[0].Valor).Select(m => m.Activo).SingleAsync()));
    }

    [Fact]
    public async Task AlAplicar_ElPrecioDeUnProductoQueExisteNoCambia_YElStockNoSeMueve()
    {
        var (categoria, marca) = (await _p.CategoriaAsync(), await _p.MarcaAsync());
        var producto = await _p.ProductoAsync(categoria, marca, p => p.StockActual = 7m);
        var bajada = Assert.Single(await _p.BajarAsync(EntidadMaestra.Producto, producto.Id));
        var nueva = Nuevo(EntidadMaestra.Producto, categoria, marca);
        var movimientos = await _p.LeerAsync(db => db.MovimientosStock.CountAsync());
        var vista = await _p.PrepararAsync(EntidadMaestra.Producto,
            Con(EntidadMaestra.Producto, bajada, ("Nombre", "Con otro precio " + Codigo("")), ("PrecioVenta", "9.999,00"), ("CostoConIva", "1,00")),
            Fila(EntidadMaestra.Producto, nueva));
        Assert.Contains(PlanillaService.MensajeSoloAlCrearPrecios, Modifica(vista, 2).Mensaje);

        await AplicadaAsync(vista.Lote.Id);

        var despues = await _p.LeerAsync(db => db.Productos.AsNoTracking().SingleAsync(p => p.Id == producto.Id));
        Assert.StartsWith("Con otro precio", despues.Nombre);
        Assert.Equal((1000m, 500m, 7m), (despues.PrecioVenta, despues.PrecioCompra, despues.StockActual));
        Assert.Equal(0m, await _p.LeerAsync(db => db.Productos.Where(p => p.Codigo == nueva[0].Valor).Select(p => p.StockActual).SingleAsync()));
        Assert.Equal(movimientos, await _p.LeerAsync(db => db.MovimientosStock.CountAsync()));
    }
}
