using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.ImportacionMaestros;
using TheBuryProject.Tests.Helpers;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Importador de maestros sobre SQLite con un paquete sintético: validar y simular no escriben, aplicar crea con los
/// servicios canónicos y deja trazabilidad, y una segunda corrida no duplica ni pisa lo corregido en el ERP.
/// </summary>
[Collection("HttpIntegration")]
public sealed class ImportadorMaestrosTests : IAsyncLifetime
{
    private readonly CustomWebApplicationFactory _factory = new();
    private readonly PaqueteMaestrosSintetico _paquete = PaqueteMaestrosSintetico.Basico();

    public async Task InitializeAsync()
    {
        _ = _factory.Services;
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        // Las marcas sembradas vienen de la migración inicial; EnsureCreated (SQLite) no las crea.
        if (!await db.Marcas.AnyAsync(m => m.Codigo == "SAM"))
        {
            db.Marcas.Add(new Marca { Codigo = "SAM", Nombre = "Samsung", Activo = true });
            await db.SaveChangesAsync();
        }
    }

    public async Task DisposeAsync()
    {
        _paquete.Dispose();
        await _factory.DisposeAsync();
    }

    private async Task<InformeImportacionMaestros> EjecutarAsync(
        ModoImportacion modo, string? baseEsperada = "main", string? confirmacion = null, string[]? entidades = null)
    {
        var carpeta = _paquete.Escribir();
        using var scope = _factory.Services.CreateScope();
        var importador = scope.ServiceProvider.GetRequiredService<ImportadorMaestrosService>();
        return await importador.EjecutarAsync(new OpcionesImportacionMaestros(
            carpeta, modo, baseEsperada, confirmacion ?? (modo == ModoImportacion.Aplicar ? _paquete.HashManifiesto() : null), TamanioLote: 2,
            Entidades: entidades));
    }

    private async Task<T> ConDbAsync<T>(Func<AppDbContext, Task<T>> consulta)
    {
        using var scope = _factory.Services.CreateScope();
        return await consulta(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    private Task<int[]> ConteosAsync() => ConDbAsync(async db => new[]
    {
        await db.Clientes.CountAsync(), await db.Proveedores.CountAsync(), await db.Productos.CountAsync(),
        await db.Categorias.CountAsync(), await db.Marcas.CountAsync(), await db.RegistrosOrigen.CountAsync(),
        await db.ImportacionLotes.CountAsync(), await db.InconsistenciasDatos.CountAsync(),
    });

    [Fact]
    public async Task Validar_NoEscribeNada()
    {
        var antes = await ConteosAsync();
        var informe = await EjecutarAsync(ModoImportacion.Validar);

        Assert.True(informe.Exito, string.Join(" | ", informe.Errores));
        Assert.Equal(antes, await ConteosAsync());
    }

    [Fact]
    public async Task Simular_RecorreTodo_YNoEscribeNada()
    {
        var antes = await ConteosAsync();
        var informe = await EjecutarAsync(ModoImportacion.Simular);

        Assert.True(informe.Exito, string.Join(" | ", informe.Errores.Concat(informe.Detalle)));
        Assert.Equal(2, informe.PorEntidad["clientes"].Creados);
        Assert.Equal(2, informe.PorEntidad["productos"].Creados);
        Assert.Null(informe.LoteId);
        Assert.Equal(antes, await ConteosAsync());
    }

    [Fact]
    public async Task Aplicar_SinBaseOSinConfirmacion_NoEscribe()
    {
        var antes = await ConteosAsync();

        var sinBase = await EjecutarAsync(ModoImportacion.Aplicar, baseEsperada: null);
        var otraConfirmacion = await EjecutarAsync(ModoImportacion.Aplicar, confirmacion: new string('0', 64));

        Assert.False(sinBase.Exito);
        Assert.Contains(sinBase.Errores, e => e.Contains("--base"));
        Assert.False(otraConfirmacion.Exito);
        Assert.Contains(otraConfirmacion.Errores, e => e.Contains("--confirmar"));
        Assert.Equal(antes, await ConteosAsync());
    }

    [Fact]
    public async Task Aplicar_CreaConRelacionesCodigosEstadosYTrazabilidad()
    {
        var informe = await EjecutarAsync(ModoImportacion.Aplicar);
        Assert.True(informe.Exito, string.Join(" | ", informe.Errores.Concat(informe.Detalle)));

        await ConDbAsync(async db =>
        {
            var rubro = await db.Categorias.SingleAsync(c => c.Codigo == "CAT0001");
            var subrubro = await db.Categorias.SingleAsync(c => c.Codigo == "CAT0002");
            Assert.Equal(rubro.Id, subrubro.ParentId);

            var uno = await db.Productos.Include(p => p.Caracteristicas).SingleAsync(p => p.Codigo == "PRD000001");
            Assert.Equal(rubro.Id, uno.CategoriaId);
            Assert.Equal(subrubro.Id, uno.SubcategoriaId);
            Assert.True(uno.Activo);
            Assert.Equal(0m, uno.PrecioCompra);
            Assert.Equal(15000m, uno.PrecioVenta);
            Assert.Equal(0m, uno.StockActual);
            Assert.Contains(uno.Caracteristicas, c => CodigoBarras.EsNombreCaracteristica(c.Nombre) && c.Valor == "7790001000019");

            var dos = await db.Productos.SingleAsync(p => p.Codigo == "PRD000002");
            var sam = await db.Marcas.SingleAsync(m => m.Codigo == "SAM");
            Assert.False(dos.Activo);
            Assert.Null(dos.SubcategoriaId);
            Assert.Equal(sam.Id, dos.MarcaId);
            Assert.Equal(1, await db.Marcas.CountAsync(m => m.Codigo == "SAM"));

            var proveedores = await db.Proveedores.Where(p => p.Cuit == ValoresProvisionales.CuitProveedor).ToListAsync();
            Assert.Equal(2, proveedores.Count);
            Assert.Single(proveedores, p => !p.Activo);

            var clientes = await db.Clientes.Where(c => c.Apellido == "SINTETICO").ToListAsync();
            Assert.Equal(2, clientes.Count);
            Assert.All(clientes, c => Assert.Equal(0, c.PuntajeCliente));
            Assert.All(clientes, c => Assert.Null(c.LimiteCredito));
            Assert.Single(clientes, c => c.Activo);
            Assert.Contains(clientes, c => c.CondicionIva == CondicionIvaCliente.PendienteDeterminar && !c.Activo);
            Assert.All(clientes, c => Assert.StartsWith("importacion:", c.CreatedBy));

            Assert.Equal(10, await db.RegistrosOrigen.CountAsync(r => r.SistemaOrigen == "SINTETICO"));
            var origenProducto = await db.RegistrosOrigen.SingleAsync(r => r.ClaveOrigen == "SINT_ART:0002");
            Assert.Equal(dos.Id, origenProducto.EntidadId);
            Assert.Equal("PRD000002", origenProducto.CodigoAsignado);
            Assert.Contains("PRD_DISCONTINUADO_B", origenProducto.MotivosEstado);
            Assert.Contains("500.00", origenProducto.DatosOrigen);

            // N-22 (2026-12-25): de clientes y proveedores no se guardan valores originales ni normalizados (datos personales).
            var origenesPersonas = await db.RegistrosOrigen
                .Where(r => r.SistemaOrigen == "SINTETICO" && (r.EntidadTipo == EntidadMaestra.Cliente || r.EntidadTipo == EntidadMaestra.Proveedor))
                .ToListAsync();
            Assert.NotEmpty(origenesPersonas);
            Assert.All(origenesPersonas, r =>
            {
                var datos = TheBuryProject.Services.CalidadDatos.DatosOrigenRegistro.Leer(r.DatosOrigen);
                Assert.NotNull(datos);
                Assert.Empty(datos!.Origen);
                Assert.Empty(datos.Importado);
                Assert.DoesNotContain("SINTETICO", r.DatosOrigen);
            });

            var lote = await db.ImportacionLotes.SingleAsync();
            Assert.Equal(EstadoImportacionLote.Aplicado, lote.Estado);
            return 0;
        });

        Assert.All(informe.Inconsistencias, kv =>
        {
            Assert.Equal(0, kv.Value.SoloEsperadas);
            Assert.Equal(0, kv.Value.SoloDetectadas);
        });
        Assert.Equal(2, informe.Inconsistencias["PRV-CUIT-PROVISIONAL"].Detectadas);
        Assert.Equal(1, informe.Inconsistencias["PRD-SUBCAT-FALTANTE"].Detectadas);
        Assert.Equal(1, informe.Inconsistencias["CLI-DOM-PROVISIONAL"].Detectadas);
        var abiertas = await ConDbAsync(db => db.InconsistenciasDatos.Where(i => i.Estado == EstadoInconsistencia.Abierta).ToListAsync());
        Assert.All(abiertas, i => Assert.Equal(OrigenInconsistencia.Importacion, i.Origen));
    }

    [Fact]
    public async Task SegundaCorrida_NoDuplica_NiPisaLoCorregidoEnElErp()
    {
        Assert.True((await EjecutarAsync(ModoImportacion.Aplicar)).Exito);

        // Corrección hecha en el ERP: el domicilio provisional se completa.
        await ConDbAsync(async db =>
        {
            var cliente = await db.Clientes.SingleAsync(c => c.NumeroDocumento == "30111222");
            cliente.Domicilio = "AVENIDA SINTETICA 456";
            await db.SaveChangesAsync();
            return 0;
        });
        var antes = await ConteosAsync();

        var segunda = await EjecutarAsync(ModoImportacion.Aplicar);

        Assert.True(segunda.Exito, string.Join(" | ", segunda.Errores));
        Assert.All(segunda.PorEntidad.Values, c => Assert.Equal(c.Filas, c.SinCambios));
        var despues = await ConteosAsync();
        Assert.Equal(antes[..6], despues[..6]);
        Assert.Equal("AVENIDA SINTETICA 456", await ConDbAsync(db => db.Clientes.Where(c => c.NumeroDocumento == "30111222").Select(c => c.Domicilio).SingleAsync()));
        Assert.Equal(0, segunda.Inconsistencias.GetValueOrDefault("CLI-DOM-PROVISIONAL")?.Detectadas ?? 0);
    }

    [Fact]
    public async Task SoloProveedoresYClientes_ImportaEsaParte_YElRestoEntraDespuesConElMismoPaquete()
    {
        var informe = await EjecutarAsync(ModoImportacion.Aplicar, entidades: new[] { "clientes", "proveedores" });

        Assert.True(informe.Exito, string.Join(" | ", informe.Errores.Concat(informe.Detalle)));
        Assert.Equal(new[] { "proveedores", "clientes" }, informe.Entidades);
        Assert.Equal(new[] { "clientes", "proveedores" }, informe.PorEntidad.Keys);
        Assert.Contains(informe.Avisos, a => a.Contains("Solo se procesan: proveedores, clientes"));
        Assert.Equal(2, informe.PorEntidad["proveedores"].Creados);
        Assert.Equal(2, informe.PorEntidad["clientes"].Creados);
        // Las inconsistencias se concilian solo con lo importado: nada de productos ni de catálogo.
        Assert.All(informe.Inconsistencias, kv =>
        {
            Assert.Equal(0, kv.Value.SoloEsperadas);
            Assert.Equal(0, kv.Value.SoloDetectadas);
        });
        Assert.DoesNotContain(informe.Inconsistencias.Keys, r => r.StartsWith("PRD-", StringComparison.Ordinal));
        Assert.Equal(2, informe.Inconsistencias["PRV-CUIT-PROVISIONAL"].Detectadas);
        Assert.Equal(1, informe.Inconsistencias["CLI-DOM-PROVISIONAL"].Detectadas);
        await ConDbAsync(async db =>
        {
            Assert.Equal(0, await db.Productos.CountAsync());
            Assert.False(await db.Categorias.AnyAsync(c => c.Codigo == "CAT0001"));
            Assert.Equal(4, await db.RegistrosOrigen.CountAsync(r => r.SistemaOrigen == "SINTETICO"));
            var lote = await db.ImportacionLotes.SingleAsync();
            Assert.Equal(4, lote.TotalFilas);
            Assert.Contains("\"Entidades\":[\"proveedores\",\"clientes\"]", lote.Resumen);
            return 0;
        });

        // El resto, con el mismo paquete: lo ya importado queda sin cambios y entra el catálogo.
        var resto = await EjecutarAsync(ModoImportacion.Aplicar);

        Assert.True(resto.Exito, string.Join(" | ", resto.Errores.Concat(resto.Detalle)));
        Assert.Equal(2, resto.PorEntidad["proveedores"].SinCambios);
        Assert.Equal(2, resto.PorEntidad["clientes"].SinCambios);
        Assert.Equal(2, resto.PorEntidad["productos"].Creados);
        Assert.DoesNotContain(resto.Avisos, a => a.StartsWith("Solo se procesan", StringComparison.Ordinal));
        Assert.Equal(10, await ConDbAsync(db => db.RegistrosOrigen.CountAsync(r => r.SistemaOrigen == "SINTETICO")));
        Assert.Equal(2, await ConDbAsync(db => db.Clientes.CountAsync(c => c.Apellido == "SINTETICO")));
    }

    [Fact]
    public async Task ProductosSinSuCatalogo_NoSeImportan_YNoSeEscribeNada()
    {
        var antes = await ConteosAsync();

        var informe = await EjecutarAsync(ModoImportacion.Aplicar, entidades: new[] { "productos", "marcas" });

        Assert.False(informe.Exito);
        Assert.Contains(informe.Errores, e => e.Contains("productos necesita categorias, subcategorias"));
        Assert.Empty(informe.PorEntidad);
        Assert.Equal(antes, await ConteosAsync());
    }

    [Fact]
    public async Task EntidadDesconocida_NoSeImporta_YNoSeEscribeNada()
    {
        var antes = await ConteosAsync();

        var informe = await EjecutarAsync(ModoImportacion.Aplicar, entidades: new[] { "clientes", "ventas" });
        var vacia = await EjecutarAsync(ModoImportacion.Simular, entidades: new[] { " ", "" });

        Assert.False(informe.Exito);
        Assert.Contains(informe.Errores, e => e.Contains("«ventas» no es una entidad del paquete"));
        Assert.False(vacia.Exito);
        Assert.Contains(vacia.Errores, e => e.Contains("No se eligió ninguna entidad"));
        Assert.Equal(antes, await ConteosAsync());
    }

    [Fact]
    public async Task OrigenModificado_SeInforma_YNoSePisa()
    {
        Assert.True((await EjecutarAsync(ModoImportacion.Aplicar)).Exito);
        _paquete.Productos[0]["precio_venta"] = "99999.00";
        _paquete.Productos[0]["origen_PRE205"] = "99999.00";

        var segunda = await EjecutarAsync(ModoImportacion.Aplicar);

        Assert.Equal(1, segunda.PorEntidad["productos"].OrigenModificado);
        Assert.Equal(15000m, await ConDbAsync(db => db.Productos.Where(p => p.Codigo == "PRD000001").Select(p => p.PrecioVenta).SingleAsync()));
        Assert.Equal(1, await ConDbAsync(db => db.ImportacionLoteItems.CountAsync(i => i.Accion == AccionImportacionItem.OrigenModificado)));
    }

    [Fact]
    public async Task CodigoYaUsadoSinVinculo_EsConflicto_YNoSeCrea()
    {
        await ConDbAsync(async db =>
        {
            var categoria = await db.Categorias.FirstAsync();
            var marca = await db.Marcas.FirstAsync();
            db.Productos.Add(new Producto
            {
                Codigo = "PRD000001", Nombre = "Cargado a mano", CategoriaId = categoria.Id, MarcaId = marca.Id, PrecioVenta = 10m,
            });
            await db.SaveChangesAsync();
            return 0;
        });

        var informe = await EjecutarAsync(ModoImportacion.Aplicar);

        Assert.Equal(1, informe.PorEntidad["productos"].Conflictos);
        Assert.Equal(1, await ConDbAsync(db => db.Productos.CountAsync(p => p.Codigo == "PRD000001")));
        Assert.Equal("Cargado a mano", await ConDbAsync(db => db.Productos.Where(p => p.Codigo == "PRD000001").Select(p => p.Nombre).SingleAsync()));
        Assert.False(await ConDbAsync(db => db.RegistrosOrigen.AnyAsync(r => r.ClaveOrigen == "SINT_ART:0001")));
    }

    [Fact]
    public async Task FallaAMitadDeUnLote_RevierteEseLote_YElReintentoCompletaSinHuerfanos()
    {
        // Falla de base inyectada al guardar el segundo cliente (mismo lote que el primero).
        await ConDbAsync(db => db.Database.ExecuteSqlRawAsync(
            "CREATE TRIGGER falla_inyectada BEFORE INSERT ON Clientes WHEN NEW.NumeroDocumento = '4555666' " +
            "BEGIN SELECT RAISE(ABORT, 'falla inyectada'); END;"));

        var fallida = await EjecutarAsync(ModoImportacion.Aplicar);

        Assert.False(fallida.Exito);
        Assert.Contains(fallida.Errores, e => e.Contains("se revirtió"));
        await ConDbAsync(async db =>
        {
            // Lo de lotes anteriores quedó; del lote que falló, nada (ni el primer cliente ni su registro de origen).
            Assert.Equal(2, await db.Productos.CountAsync(p => p.Codigo.StartsWith("PRD")));
            Assert.Equal(0, await db.Clientes.CountAsync(c => c.Apellido == "SINTETICO"));
            Assert.Equal(0, await db.RegistrosOrigen.CountAsync(r => r.EntidadTipo == EntidadMaestra.Cliente));
            Assert.Equal(EstadoImportacionLote.Fallido, (await db.ImportacionLotes.SingleAsync()).Estado);
            return 0;
        });

        await ConDbAsync(db => db.Database.ExecuteSqlRawAsync("DROP TRIGGER falla_inyectada;"));
        var reintento = await EjecutarAsync(ModoImportacion.Aplicar);

        Assert.True(reintento.Exito, string.Join(" | ", reintento.Errores));
        Assert.Equal(2, reintento.PorEntidad["clientes"].Creados);
        Assert.Equal(2, reintento.PorEntidad["productos"].SinCambios);
        await ConDbAsync(async db =>
        {
            Assert.Equal(2, await db.Clientes.CountAsync(c => c.Apellido == "SINTETICO"));
            Assert.Equal(10, await db.RegistrosOrigen.CountAsync());
            Assert.False(await db.RegistrosOrigen.AnyAsync(r =>
                r.EntidadTipo == EntidadMaestra.Cliente && !db.Clientes.Any(c => c.Id == r.EntidadId)));
            return 0;
        });
    }

    [Fact]
    public async Task CsvEditadoConChecksumsRegenerados_NoSeImporta()
    {
        var carpeta = _paquete.Escribir();
        var clientes = Path.Combine(carpeta, "normalizados", "clientes.csv");
        File.WriteAllText(clientes, File.ReadAllText(clientes).Replace("SINTETICO", "EDITADO"), new System.Text.UTF8Encoding(true));
        // Como haría sha256sum: checksums.sha256 vuelve a coincidir con los archivos, pero el manifiesto no.
        var lineas = File.ReadAllLines(Path.Combine(carpeta, "checksums.sha256")).Where(l => l.Length > 0).Select(l =>
        {
            var ruta = l.Split("  ", 2)[1];
            var sha = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(Path.Combine(carpeta, ruta))));
            return $"{sha}  {ruta}\n";
        });
        File.WriteAllText(Path.Combine(carpeta, "checksums.sha256"), string.Concat(lineas));
        var antes = await ConteosAsync();

        using var scope = _factory.Services.CreateScope();
        var informe = await scope.ServiceProvider.GetRequiredService<ImportadorMaestrosService>()
            .EjecutarAsync(new OpcionesImportacionMaestros(carpeta, ModoImportacion.Validar));

        Assert.False(informe.Exito);
        Assert.Contains(informe.Errores, e => e.Contains("hash_funcional"));
        Assert.Equal(antes, await ConteosAsync());
    }

    [Fact]
    public async Task ClaveDeOrigenRepetida_NoSeImporta()
    {
        _paquete.Clientes[1]["clave_origen"] = _paquete.Clientes[0]["clave_origen"];

        var informe = await EjecutarAsync(ModoImportacion.Validar);

        Assert.False(informe.Exito);
        Assert.Contains(informe.Errores, e => e.Contains("está en las filas"));
    }

    [Fact]
    public async Task FilasFueraDelContrato_SeRechazan_YElRestoSeImporta()
    {
        _paquete.Productos[0]["precio_venta"] = "15,000.00"; // con separador de miles: no es el formato del contrato
        _paquete.Clientes[0]["activo"] = "si";

        var informe = await EjecutarAsync(ModoImportacion.Aplicar);

        Assert.True(informe.Exito, string.Join(" | ", informe.Errores));
        Assert.Equal(1, informe.PorEntidad["productos"].Errores);
        Assert.Equal(1, informe.PorEntidad["productos"].Creados);
        Assert.Equal(1, informe.PorEntidad["clientes"].Errores);
        Assert.Equal(1, informe.PorEntidad["clientes"].Creados);
        Assert.Contains(informe.Detalle, d => d.Contains("SI o NO"));
        Assert.False(await ConDbAsync(db => db.Productos.AnyAsync(p => p.Codigo == "PRD000001")));
    }

    [Fact]
    public void LasFallasDeLaBase_NoSeTomanPorUnRechazoDeLaFila()
    {
        var deadlock = new InvalidOperationException("Transient failure.", new Microsoft.Data.Sqlite.SqliteException("deadlock", 5));
        Assert.True(ImportadorMaestrosService.EsFallaDeBase(deadlock));
        Assert.True(ImportadorMaestrosService.EsFallaDeBase(new InvalidOperationException("x", new DbUpdateException("y"))));
        Assert.False(ImportadorMaestrosService.EsFallaDeBase(new InvalidOperationException("Ya existe otro cliente con ese CUIL.")));
    }

    [Fact]
    public async Task PaqueteAlterado_NoSeImporta()
    {
        var carpeta = _paquete.Escribir();
        File.AppendAllText(Path.Combine(carpeta, "normalizados", "clientes.csv"), "x");
        var antes = await ConteosAsync();

        using var scope = _factory.Services.CreateScope();
        var informe = await scope.ServiceProvider.GetRequiredService<ImportadorMaestrosService>()
            .EjecutarAsync(new OpcionesImportacionMaestros(carpeta, ModoImportacion.Validar));

        Assert.False(informe.Exito);
        Assert.Contains(informe.Errores, e => e.Contains("checksum"));
        Assert.Equal(antes, await ConteosAsync());
    }
}
