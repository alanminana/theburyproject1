using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.CalidadDatos;
using TheBuryProject.Services.Planillas;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Q-43, la planilla única contra la base (SQLite, datos sintéticos): lo que cada maestro muestra en sus columnas nuevas («Estado»,
/// «País de origen») tal como lo compara la planilla al modificar, y cómo quedan las filas nuevas al crearlas.
/// </summary>
[Collection("HttpIntegration")]
public class PlanillaUnicaIntegracionTests : IClassFixture<CustomWebApplicationFactory>
{
    private static int _seq;
    private readonly CustomWebApplicationFactory _factory;

    public PlanillaUnicaIntegracionTests(CustomWebApplicationFactory factory) => _factory = factory;

    private static string Codigo(string prefijo) => prefijo + Interlocked.Increment(ref _seq);

    /// <summary>Un CUIT de persona jurídica con el dígito verificador correcto, distinto en cada llamada.</summary>
    private static string CuitValido()
    {
        int[] pesos = [5, 4, 3, 2, 7, 6, 5, 4, 3, 2];
        while (true)
        {
            var cuerpo = "30" + (71_000_000 + Interlocked.Increment(ref _seq)).ToString("D8");
            var resto = 11 - cuerpo.Select((c, i) => (c - '0') * pesos[i]).Sum() % 11;
            if (resto == 10)
                continue;
            return cuerpo + (resto == 11 ? 0 : resto);
        }
    }

    private static PlanillaService.FilaAlta Fila(EntidadMaestra entidad, int numero, params (string Clave, string Valor)[] valores) => new()
    {
        Numero = numero,
        Celdas = PlanillaUnica.Claves(entidad)
            .Select(c => valores.Where(v => v.Clave == c).Select(v => v.Valor).FirstOrDefault() ?? string.Empty).ToArray(),
    };

    /// <summary>
    /// L2: las filas nuevas de la planilla única se crean con el alta de siempre (<c>CrearFilasAltaAsync</c>) y quedan como las
    /// escribió la planilla: inactivas, sin precio, con los valores provisionales, el código de barras, la comisión y los datos
    /// laborales. Todo dentro de una transacción que se revierte (como la vista previa): la base de la clase queda igual.
    /// </summary>
    [Fact]
    public async Task LasFilasNuevas_SeCreanConElAltaDeSiempre_ConEstadoYProvisionales()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var servicio = scope.ServiceProvider.GetRequiredService<PlanillaService>();
        var ct = CancellationToken.None;
        db.RevalidacionCalidadSuspendida = true;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        try
        {
            var categoria = new Categoria { Codigo = Codigo("UCA"), Nombre = "Categoría alta única", Activo = true };
            var marca = new Marca { Codigo = Codigo("UMA"), Nombre = "Marca alta única", Activo = true };
            db.AddRange(categoria, marca);
            await db.SaveChangesAsync(ct);
            db.ChangeTracker.Clear();

            async Task<PlanillaService.FilaAlta[]> CrearAsync(EntidadMaestra entidad, params PlanillaService.FilaAlta[] filas)
            {
                var refs = await servicio.ReferenciasAltaAsync(entidad, ct);
                PlanillaService.InterpretarFilasAlta(entidad, filas, refs, OpcionesAlta.Unica(entidad));
                Assert.All(filas, f => Assert.True(f.Errores.Count == 0, string.Join(" | ", f.Errores.Select(e => e.Texto))));
                await servicio.CrearFilasAltaAsync(entidad, filas, refs, "planilla", ct);
                Assert.All(filas, f =>
                {
                    Assert.True(f.Errores.Count == 0, string.Join(" | ", f.Errores.Select(e => e.Texto)));
                    Assert.Equal(AccionImportacionItem.Crear, f.Accion);
                    Assert.NotNull(f.EntidadId);
                });
                db.ChangeTracker.Clear();
                return filas;
            }

            // Producto inactivo sin precio, con código de barras y comisión; y uno activo con precio.
            var productos = await CrearAsync(EntidadMaestra.Producto,
                Fila(EntidadMaestra.Producto, 2, ("Codigo", Codigo("UPI")), ("Nombre", "Sin precio"), ("Categoria", categoria.Codigo),
                    ("Marca", marca.Codigo), ("Alicuota", "IVA_21"), ("CodigoBarras", "7791234567898"), ("ComisionPorcentaje", "2,5"),
                    (PlantillaCorreccion.ClaveEstado, "Inactivo")),
                Fila(EntidadMaestra.Producto, 3, ("Codigo", Codigo("UPA")), ("Nombre", "Con precio"), ("Categoria", categoria.Codigo),
                    ("Marca", marca.Codigo), ("Alicuota", "IVA_21"), ("PrecioVenta", "1500,00")));
            var inactivo = await db.Productos.AsNoTracking().Include(p => p.Caracteristicas).SingleAsync(p => p.Id == productos[0].EntidadId, ct);
            Assert.False(inactivo.Activo);
            Assert.Equal(0m, inactivo.PrecioVenta);
            Assert.Equal(2.5m, inactivo.ComisionPorcentaje);
            Assert.Equal(["7791234567898"], inactivo.Caracteristicas.Where(c => !c.IsDeleted).Select(c => c.Valor));
            var activo = await db.Productos.AsNoTracking().SingleAsync(p => p.Id == productos[1].EntidadId, ct);
            Assert.True(activo.Activo);
            Assert.Equal(1500m, activo.PrecioVenta);

            // Dos proveedores sin CUIT: los dos con el provisional (no es una clave).
            var proveedores = await CrearAsync(EntidadMaestra.Proveedor,
                Fila(EntidadMaestra.Proveedor, 2, ("RazonSocial", "Sin CUIT Uno SA")),
                Fila(EntidadMaestra.Proveedor, 3, ("RazonSocial", "Sin CUIT Dos SA"), (PlantillaCorreccion.ClaveEstado, "Inactivo")));
            var ids = proveedores.Select(f => f.EntidadId!.Value).ToList();
            var creados = await db.Proveedores.AsNoTracking().Where(p => ids.Contains(p.Id)).OrderBy(p => p.Id).ToListAsync(ct);
            Assert.All(creados, p => Assert.Equal(ValoresProvisionales.CuitProveedor, p.Cuit));
            Assert.Equal([true, false], creados.Select(p => p.Activo));

            // Cliente sin domicilio ni condición: los provisionales; con sus datos laborales e inactivo.
            var documento = (44_000_000 + Interlocked.Increment(ref _seq)).ToString();
            var clientes = await CrearAsync(EntidadMaestra.Cliente,
                Fila(EntidadMaestra.Cliente, 2, ("TipoDocumento", "DNI"), ("NumeroDocumento", documento), ("Apellido", "Gómez"),
                    ("Nombre", "Luis"), ("Empleador", "Taller Norte"), ("TelefonoLaboral", "011 4567-8900"),
                    (PlantillaCorreccion.ClaveEstado, "Inactivo")));
            Assert.Equal(2, clientes[0].Avisos.Count);
            var cliente = await db.Clientes.AsNoTracking().SingleAsync(c => c.Id == clientes[0].EntidadId, ct);
            Assert.Equal(ValoresProvisionales.DomicilioCliente, cliente.Domicilio);
            Assert.Equal(CondicionIvaCliente.PendienteDeterminar, cliente.CondicionIva);
            Assert.Equal("Taller Norte", cliente.Empleador);
            Assert.Equal("011 4567-8900", cliente.TelefonoLaboral);
            Assert.False(cliente.Activo);

            // Marca y categoría inactivas.
            var marcas = await CrearAsync(EntidadMaestra.Marca,
                Fila(EntidadMaestra.Marca, 2, ("Codigo", Codigo("UMI")), ("Nombre", "Marca inactiva"), ("PaisOrigen", "Chile"),
                    (PlantillaCorreccion.ClaveEstado, "NO")));
            var marcaCreada = await db.Marcas.AsNoTracking().SingleAsync(m => m.Id == marcas[0].EntidadId, ct);
            Assert.False(marcaCreada.Activo);
            Assert.Equal("Chile", marcaCreada.PaisOrigen);
            var categorias = await CrearAsync(EntidadMaestra.Categoria,
                Fila(EntidadMaestra.Categoria, 2, ("Codigo", Codigo("UCI")), ("Nombre", "Categoría inactiva"),
                    (PlantillaCorreccion.ClaveEstado, "Inactivo")));
            Assert.False(await db.Categorias.AsNoTracking().Where(c => c.Id == categorias[0].EntidadId).Select(c => c.Activo).SingleAsync(ct));
        }
        finally
        {
            await tx.RollbackAsync(ct);
            db.ChangeTracker.Clear();
            db.RevalidacionCalidadSuspendida = false;
        }
    }

    [Fact]
    public async Task ElRegistroVigente_MuestraSuEstado_YLaMarcaSuPaisDeOrigen()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var marca = new Marca { Codigo = Codigo("UM"), Nombre = "Marca única", PaisOrigen = "Brasil", Activo = false };
        var categoria = new Categoria { Codigo = Codigo("UC"), Nombre = "Categoría única", Activo = true };
        db.AddRange(marca, categoria);
        await db.SaveChangesAsync();
        var producto = new Producto
        {
            Codigo = Codigo("UP"), Nombre = "Producto único", CategoriaId = categoria.Id, MarcaId = marca.Id,
            PrecioVenta = 0m, PorcentajeIVA = 21m, Activo = false,
        };
        var proveedor = new Proveedor { Cuit = CuitValido(), RazonSocial = "Única SA", Activo = true };
        var cliente = new Cliente
        {
            TipoDocumento = "DNI", NumeroDocumento = (43_000_000 + Interlocked.Increment(ref _seq)).ToString(),
            Apellido = "Unica", Nombre = "Ana", Domicilio = "Calle 1 100", Telefono = "02226 401234",
            CondicionIva = CondicionIvaCliente.ConsumidorFinal, Activo = true,
        };
        db.AddRange(producto, proveedor, cliente);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        async Task<RegistroCorregible> CargarAsync(EntidadMaestra entidad, int id) =>
            (await PlantillaCorreccion.De(entidad).CargarAsync(db, [id], CancellationToken.None))[id];
        var registros = new Dictionary<EntidadMaestra, RegistroCorregible>
        {
            [EntidadMaestra.Marca] = await CargarAsync(EntidadMaestra.Marca, marca.Id),
            [EntidadMaestra.Categoria] = await CargarAsync(EntidadMaestra.Categoria, categoria.Id),
            [EntidadMaestra.Producto] = await CargarAsync(EntidadMaestra.Producto, producto.Id),
            [EntidadMaestra.Proveedor] = await CargarAsync(EntidadMaestra.Proveedor, proveedor.Id),
            [EntidadMaestra.Cliente] = await CargarAsync(EntidadMaestra.Cliente, cliente.Id),
        };

        Assert.Equal("Inactivo", registros[EntidadMaestra.Marca].Valores[PlantillaCorreccion.ClaveEstado]);
        Assert.Equal("Brasil", registros[EntidadMaestra.Marca].Valores["PaisOrigen"]);
        Assert.Equal("Activo", registros[EntidadMaestra.Categoria].Valores[PlantillaCorreccion.ClaveEstado]);
        Assert.Equal("Inactivo", registros[EntidadMaestra.Producto].Valores[PlantillaCorreccion.ClaveEstado]);
        Assert.Equal("Activo", registros[EntidadMaestra.Proveedor].Valores[PlantillaCorreccion.ClaveEstado]);
        Assert.Equal("Activo", registros[EntidadMaestra.Cliente].Valores[PlantillaCorreccion.ClaveEstado]);
        // Cada campo que la planilla única modifica tiene su valor para compararlo y firmarlo (la huella de la fila).
        foreach (var (entidad, registro) in registros)
            Assert.All(PlanillaUnica.CamposModificables(entidad), c => Assert.True(registro.Valores.ContainsKey(c.Clave), $"{entidad}: {c.Clave}"));
    }
}
