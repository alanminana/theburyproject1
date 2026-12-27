using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.CalidadDatos;
using TheBuryProject.Services.Planillas;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Helpers;

/// <summary>
/// Q-43: lo común de las pruebas de servicio de la planilla única (SQLite, datos sintéticos). Arma los archivos (el CSV del ERP, con
/// las celdas por su clave), baja, sube, aplica y lee, cada paso en su propio scope (como un pedido web), y crea los registros de
/// partida directo en la base. Con <paramref name="servicios"/> sirve también para el host de SQL Server de las pruebas de concurrencia.
/// </summary>
internal sealed class PlanillaUnicaPrueba(Func<IServiceProvider> servicios)
{
    public PlanillaUnicaPrueba(CustomWebApplicationFactory factory) : this(() => factory.Services)
    {
    }

    public const string Usuario = "planilla-unica";
    public static readonly PermisosPlanillaUnica Todos = new(Crear: true, Editar: true);
    private static int _seq;

    public static string Codigo(string prefijo) => prefijo + Interlocked.Increment(ref _seq);

    public static string Documento() => (45_000_000 + Interlocked.Increment(ref _seq)).ToString();

    /// <summary>Un CUIT de persona jurídica con el dígito verificador correcto, distinto en cada llamada.</summary>
    public static string CuitValido()
    {
        int[] pesos = [5, 4, 3, 2, 7, 6, 5, 4, 3, 2];
        while (true)
        {
            var cuerpo = "30" + (72_000_000 + Interlocked.Increment(ref _seq)).ToString("D8");
            var resto = 11 - cuerpo.Select((c, i) => (c - '0') * pesos[i]).Sum() % 11;
            if (resto == 10)
                continue;
            return cuerpo + (resto == 11 ? 0 : resto);
        }
    }

    // ---- Archivos ---------------------------------------------------------------------------------------------------------

    /// <summary>Una fila nueva: las celdas por su clave (<see cref="PlanillaUnica.Claves"/>); lo que no se nombra, vacío.</summary>
    public static string[] Fila(EntidadMaestra entidad, params (string Clave, string Valor)[] valores) =>
        PlanillaUnica.Claves(entidad).Select(c => valores.LastOrDefault(v => v.Clave == c).Valor ?? string.Empty).ToArray();

    /// <summary>Una fila bajada, con esas celdas cambiadas.</summary>
    public static string[] Con(EntidadMaestra entidad, IReadOnlyList<string> fila, params (string Clave, string Valor)[] valores)
    {
        var claves = PlanillaUnica.Claves(entidad).ToList();
        var celdas = fila.ToArray();
        foreach (var (clave, valor) in valores)
            celdas[claves.IndexOf(clave)] = valor;
        return celdas;
    }

    public static string Celda(EntidadMaestra entidad, IReadOnlyList<string> fila, string clave) =>
        fila[PlanillaUnica.Claves(entidad).ToList().IndexOf(clave)];

    public static byte[] Csv(IReadOnlyList<string> encabezado, IEnumerable<IReadOnlyList<string>> filas)
    {
        var texto = new StringBuilder();
        texto.Append(string.Join(CsvErp.Separador, encabezado.Select(CsvErp.Celda))).Append("\r\n");
        foreach (var fila in filas)
            texto.Append(string.Join(CsvErp.Separador, fila.Select(CsvErp.Celda))).Append("\r\n");
        return CsvErp.ConBom(texto.ToString());
    }

    public static byte[] Csv(EntidadMaestra entidad, params IReadOnlyList<string>[] filas) => Csv(PlanillaUnica.Encabezados(entidad), filas);

    // ---- El servicio, un scope por paso -----------------------------------------------------------------------------------

    public async Task<T> ConServicioAsync<T>(Func<PlanillaService, Task<T>> paso)
    {
        using var scope = servicios().CreateScope();
        return await paso(scope.ServiceProvider.GetRequiredService<PlanillaService>());
    }

    public async Task<T> LeerAsync<T>(Func<AppDbContext, Task<T>> consulta)
    {
        using var scope = servicios().CreateScope();
        return await consulta(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    /// <summary>Las filas de la planilla bajada con esos registros (con su Id y su «Control»).</summary>
    public async Task<IReadOnlyList<IReadOnlyList<string>>> BajarAsync(EntidadMaestra entidad, params int[] ids) =>
        (await ConServicioAsync(s => s.ArmarUnicaAsync(entidad, ids, vacia: false))).Filas;

    public Task<(int? LoteId, string? Error)> SubirAsync(EntidadMaestra entidad, byte[] archivo, PermisosPlanillaUnica? permisos = null,
        string usuario = Usuario) =>
        ConServicioAsync(s => s.PrepararUnicaAsync(entidad, "planilla.csv", new MemoryStream(archivo), usuario, permisos ?? Todos));

    /// <summary>Sube esas filas y devuelve la vista previa (falla si el archivo no se pudo leer).</summary>
    public async Task<LotePlanillaViewModel> PrepararAsync(EntidadMaestra entidad, params IReadOnlyList<string>[] filas) =>
        await PrepararAsync(entidad, Todos, filas);

    public async Task<LotePlanillaViewModel> PrepararAsync(EntidadMaestra entidad, PermisosPlanillaUnica permisos, params IReadOnlyList<string>[] filas)
    {
        var (loteId, error) = await SubirAsync(entidad, Csv(entidad, filas), permisos);
        Assert.True(loteId != null, error);
        return await VerAsync(loteId!.Value);
    }

    public async Task<LotePlanillaViewModel> VerAsync(int loteId, string usuario = Usuario) =>
        await ConServicioAsync(s => s.ObtenerUnicaAsync(loteId, usuario)) ?? throw new InvalidOperationException("No está la vista previa.");

    public Task<(ImportacionLote? Lote, string? Error)> AplicarAsync(int loteId, PermisosPlanillaUnica? permisos = null, string usuario = Usuario) =>
        ConServicioAsync(s => s.AplicarUnicaAsync(loteId, usuario, permisos ?? Todos));

    /// <summary>Para deshacer: dar de baja y editar.</summary>
    public static readonly PermisosDeshacerUnica DeshacerTodo = new(Eliminar: true, Editar: true);

    public Task<(bool Exitoso, string Mensaje)> DeshacerAsync(int loteId, PermisosDeshacerUnica? permisos = null, string usuario = Usuario) =>
        ConServicioAsync(s => s.DeshacerUnicaAsync(loteId, usuario, permisos ?? DeshacerTodo));

    /// <summary>Un cambio hecho a mano (como desde la pantalla del maestro), en su propio scope.</summary>
    public async Task CambiarAsync(Func<AppDbContext, Task> cambio)
    {
        using var scope = servicios().CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await cambio(db);
        await db.SaveChangesAsync();
    }

    // ---- Registros de partida ---------------------------------------------------------------------------------------------

    public async Task<T> GuardarAsync<T>(T registro) where T : class
    {
        using var scope = servicios().CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Add(registro);
        await db.SaveChangesAsync();
        return registro;
    }

    public Task<Cliente> ClienteAsync(Action<Cliente>? ajustar = null)
    {
        var cliente = new Cliente
        {
            TipoDocumento = TiposDocumentoIdentidad.Dni, NumeroDocumento = Documento(),
            Apellido = "Prueba", Nombre = "Ana", Domicilio = "Calle 1 100", Localidad = "Ciudad", Telefono = "02226 401234",
            CondicionIva = CondicionIvaCliente.ConsumidorFinal, Activo = true,
        };
        ajustar?.Invoke(cliente);
        return GuardarAsync(cliente);
    }

    public Task<Proveedor> ProveedorAsync(string razonSocial, string? cuit = null) => GuardarAsync(new Proveedor
    {
        Cuit = cuit ?? CuitValido(), RazonSocial = razonSocial, Telefono = "02226 401234", Activo = true,
    });

    public Task<Categoria> CategoriaAsync(int? padre = null) =>
        GuardarAsync(new Categoria { Codigo = Codigo("UC"), Nombre = "Categoría " + Interlocked.Increment(ref _seq), ParentId = padre, Activo = true });

    public Task<Marca> MarcaAsync() => GuardarAsync(new Marca { Codigo = Codigo("UM"), Nombre = "Marca " + Interlocked.Increment(ref _seq), Activo = true });

    public Task<int> AlicuotaAsync(string codigo = "IVA_21") =>
        LeerAsync(db => db.AlicuotasIVA.Where(a => a.Codigo == codigo).Select(a => a.Id).FirstAsync());

    public async Task<Producto> ProductoAsync(Categoria categoria, Marca marca, Action<Producto>? ajustar = null)
    {
        var producto = new Producto
        {
            Codigo = Codigo("UP"), Nombre = "Producto " + Interlocked.Increment(ref _seq), CategoriaId = categoria.Id, MarcaId = marca.Id,
            AlicuotaIVAId = await AlicuotaAsync(), PorcentajeIVA = 21m, PrecioCompra = 500m, PrecioVenta = 1000m, Activo = true,
        };
        ajustar?.Invoke(producto);
        return await GuardarAsync(producto);
    }

    /// <summary>Lo mínimo para crear un registro nuevo de cada maestro con la planilla.</summary>
    public static (string Clave, string Valor)[] Nuevo(EntidadMaestra entidad, Categoria? categoria = null, Marca? marca = null) => entidad switch
    {
        EntidadMaestra.Cliente =>
            [("TipoDocumento", "DNI"), ("NumeroDocumento", Documento()), ("Apellido", "Nueva"), ("Nombre", "Persona"),
             ("Domicilio", "Mitre 200"), ("Localidad", "Ciudad"), ("Telefono", "02226 409999"), ("CondicionIva", "Consumidor Final")],
        EntidadMaestra.Proveedor => [("Cuit", CuitValido()), ("RazonSocial", "Proveedor nuevo " + Interlocked.Increment(ref _seq) + " SA")],
        EntidadMaestra.Producto =>
            [("Codigo", Codigo("UN")), ("Nombre", "Producto nuevo"), ("Categoria", categoria!.Codigo), ("Marca", marca!.Codigo),
             ("Alicuota", "IVA_21"), ("PrecioVenta", "1500,00")],
        _ => [("Codigo", Codigo("UN")), ("Nombre", "Nueva " + Interlocked.Increment(ref _seq))],
    };

    /// <summary>Dos registros de partida del maestro (con su clave natural real) y lo necesario para una fila que crea.</summary>
    public async Task<Escenario> EscenarioAsync(EntidadMaestra entidad)
    {
        var categoria = await CategoriaAsync();
        var marca = await MarcaAsync();
        switch (entidad)
        {
            case EntidadMaestra.Cliente:
            {
                var (a, b) = (await ClienteAsync(), await ClienteAsync());
                return new(a.Id, b.Id, [("TipoDocumento", "DNI"), ("NumeroDocumento", b.NumeroDocumento)], "Nombre", Nuevo(entidad));
            }
            case EntidadMaestra.Proveedor:
            {
                var (a, b) = (await ProveedorAsync("Proveedor A " + Codigo("")), await ProveedorAsync("Proveedor B " + Codigo("")));
                return new(a.Id, b.Id, [("Cuit", b.Cuit)], "RazonSocial", Nuevo(entidad));
            }
            case EntidadMaestra.Producto:
            {
                var (a, b) = (await ProductoAsync(categoria, marca), await ProductoAsync(categoria, marca));
                return new(a.Id, b.Id, [("Codigo", b.Codigo)], "Nombre", Nuevo(entidad, categoria, marca));
            }
            case EntidadMaestra.Categoria:
            {
                var b = await CategoriaAsync();
                return new(categoria.Id, b.Id, [("Codigo", b.Codigo)], "Nombre", Nuevo(entidad));
            }
            default:
            {
                var b = await MarcaAsync();
                return new(marca.Id, b.Id, [("Codigo", b.Codigo)], "Nombre", Nuevo(entidad));
            }
        }
    }

    /// <param name="IdA">El registro que la planilla trae con su Id.</param>
    /// <param name="IdB">El registro que la planilla trae sin Id, por su clave (<paramref name="ClaveB"/>).</param>
    /// <param name="Campo">Una columna que se puede cambiar.</param>
    /// <param name="Nueva">Una fila que crea.</param>
    public sealed record Escenario(int IdA, int IdB, (string Clave, string Valor)[] ClaveB, string Campo, (string Clave, string Valor)[] Nueva);
}
