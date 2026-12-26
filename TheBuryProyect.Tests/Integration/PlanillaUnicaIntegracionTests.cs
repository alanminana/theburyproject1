using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.CalidadDatos;
using TheBuryProject.Services.Planillas;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Q-43, la planilla única contra la base (SQLite, datos sintéticos): lo que cada maestro muestra en sus columnas nuevas («Estado»,
/// «País de origen») tal como lo compara la planilla al modificar.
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
