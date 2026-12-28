using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.CalidadDatos;
using TheBuryProject.Services.Planillas;
using TheBuryProject.Tests.Helpers;
using static TheBuryProject.Tests.Helpers.PlanillaUnicaPrueba;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Teléfono del cliente con el área en su propia columna, con «Subir planilla» (SQLite, datos sintéticos): corrige solo esas cuatro
/// columnas, no agrega ni quita dígitos, volver a subir lo mismo no cambia nada, deshacer vuelve a lo de antes y una planilla bajada
/// antes de existir las columnas de área se sigue subiendo sin tocarlas.
/// </summary>
[Collection("HttpIntegration")]
public class PlanillaUnicaTelefonosTests : IClassFixture<CustomWebApplicationFactory>
{
    private const EntidadMaestra C = EntidadMaestra.Cliente;
    private static readonly string[] Telefonicas = ["CodigoArea", "Telefono", "CodigoAreaAlternativo", "TelefonoAlternativo"];

    // Lo único que, además de las cuatro columnas, cambia al guardar: los datos de auditoría.
    private static readonly HashSet<string> Auditoria =
        ["UpdatedAt", "UpdatedBy", "RowVersion", "FechaUltimaActualizacionDatos"];

    private readonly CustomWebApplicationFactory _factory;
    private readonly PlanillaUnicaPrueba _p;

    public PlanillaUnicaTelefonosTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
        _p = new PlanillaUnicaPrueba(factory);
    }

    private Task<Cliente> LeidoAsync(int id) => _p.LeerAsync(db => db.Clientes.AsNoTracking().SingleAsync(c => c.Id == id));

    private Task<int> CantidadAsync() => _p.LeerAsync(db => db.Clientes.CountAsync());

    /// <summary>Todos los datos del cliente (texto, números, fechas, enums) salvo los que se nombran: para ver que nada más cambió.</summary>
    private static Dictionary<string, string?> Datos(Cliente c, IEnumerable<string> salvo)
    {
        var fuera = salvo.Concat(Auditoria).ToHashSet();
        return typeof(Cliente).GetProperties()
            .Where(p => p.CanRead && !fuera.Contains(p.Name)
                && (p.PropertyType == typeof(string) || p.PropertyType.IsValueType || Nullable.GetUnderlyingType(p.PropertyType) != null))
            .ToDictionary(p => p.Name, p => p.GetValue(c)?.ToString());
    }

    private static int Indice(string clave) => PlanillaUnica.Claves(C).ToList().IndexOf(clave);

    [Fact]
    public async Task FormatoNuevo_CorrigeAreaYNumero_SoloEsasColumnas_SinDuplicar_ReimportarNoCambia_YDeshacerVuelve()
    {
        var cliente = await _p.ClienteAsync(c =>
        {
            c.CodigoArea = null;
            c.Telefono = "000 555123";
            c.CodigoAreaAlternativo = null;
            c.TelefonoAlternativo = "420-111";
        });
        var antes = await LeidoAsync(cliente.Id);
        var cantidad = await CantidadAsync();
        var bajada = (await _p.BajarAsync(C, cliente.Id)).Single();

        // Lo bajado, tal cual: nada que cambiar.
        var igual = await _p.PrepararAsync(C, bajada);
        Assert.Empty(igual.ACambiar);
        Assert.Single(igual.SinCambios);

        var corregida = Con(C, bajada,
            ("CodigoArea", "2271"), ("Telefono", "555-123"), ("CodigoAreaAlternativo", "0221"), ("TelefonoAlternativo", "15 5551 2345"));
        var vista = await _p.PrepararAsync(C, corregida);
        var cambios = Assert.Single(vista.ACambiar).Cambios;
        Assert.Equal(Telefonicas, cambios.Select(c => c.Clave));
        Assert.Equal("555123", cambios.Single(c => c.Clave == "Telefono").Despues);
        Assert.Equal("1555512345", cambios.Single(c => c.Clave == "TelefonoAlternativo").Despues);
        var (lote, error) = await _p.AplicarAsync(vista.Lote.Id);
        Assert.True(lote != null, error);

        var despues = await LeidoAsync(cliente.Id);
        // Ni ceros de más ni de menos; el 15 queda; el 000 del formato de antes no se pasa solo al área.
        Assert.Equal("2271", despues.CodigoArea);
        Assert.Equal("555123", despues.Telefono);
        Assert.Equal("0221", despues.CodigoAreaAlternativo);
        Assert.Equal("1555512345", despues.TelefonoAlternativo);
        Assert.Equal(Datos(antes, Telefonicas), Datos(despues, Telefonicas));
        Assert.Equal(cantidad, await CantidadAsync());

        // Volver a subir el mismo archivo no cambia nada (ni marca un conflicto).
        var otraVez = await _p.PrepararAsync(C, corregida);
        Assert.Empty(otraVez.ACambiar);
        Assert.Empty(otraVez.ModificacionesRechazadas);
        Assert.Single(otraVez.SinCambios);

        var (deshecha, mensaje) = await _p.DeshacerAsync(lote!.Id);
        Assert.True(deshecha, mensaje);
        var deshecho = await LeidoAsync(cliente.Id);
        Assert.Null(deshecho.CodigoArea);
        Assert.Equal("000 555123", deshecho.Telefono);
        Assert.Null(deshecho.CodigoAreaAlternativo);
        Assert.Equal("420-111", deshecho.TelefonoAlternativo);
        Assert.Equal(Datos(antes, []).Where(d => !Telefonicas.Contains(d.Key)), Datos(deshecho, []).Where(d => !Telefonicas.Contains(d.Key)));
    }

    [Fact]
    public async Task CeldasDeTelefonoVacias_NoBorranNada()
    {
        var cliente = await _p.ClienteAsync(c => { c.CodigoArea = "2271"; c.Telefono = "555123"; c.CodigoAreaAlternativo = "000"; c.TelefonoAlternativo = "405678"; });
        var bajada = (await _p.BajarAsync(C, cliente.Id)).Single();

        var vacias = Con(C, bajada, ("CodigoArea", ""), ("Telefono", ""), ("CodigoAreaAlternativo", ""), ("TelefonoAlternativo", ""));
        var vista = await _p.PrepararAsync(C, vacias);

        Assert.Empty(vista.ACambiar);
        Assert.Single(vista.SinCambios);
    }

    [Fact]
    public async Task El000_NoReemplazaUnAreaReal_YVaEnSuColumna()
    {
        var cliente = await _p.ClienteAsync(c => { c.CodigoArea = "2271"; c.Telefono = "555123"; });
        var bajada = (await _p.BajarAsync(C, cliente.Id)).Single();

        var area = await _p.PrepararAsync(C, Con(C, bajada, ("CodigoArea", "000")));
        var numero = await _p.PrepararAsync(C, Con(C, bajada, ("Telefono", "000 555123")));

        Assert.Contains("Ya tiene el código de área 2271", Assert.Single(area.ModificacionesRechazadas).Mensaje);
        Assert.Contains("va en la columna del código de área", Assert.Single(numero.ModificacionesRechazadas).Mensaje);
        Assert.Equal("2271", (await LeidoAsync(cliente.Id)).CodigoArea);
    }

    [Fact]
    public async Task UnNumeroConMasDe10Numeros_SeAcepta_YLoMarcaCalidadDeDatos()
    {
        var cliente = await _p.ClienteAsync(c => { c.CodigoArea = "2271"; c.Telefono = "555123"; });
        var bajada = (await _p.BajarAsync(C, cliente.Id)).Single();

        var vista = await _p.PrepararAsync(C, Con(C, bajada, ("Telefono", "12345678901")));
        var (lote, error) = await _p.AplicarAsync(vista.Lote.Id);

        Assert.True(lote != null, error);
        Assert.Equal("12345678901", (await LeidoAsync(cliente.Id)).Telefono);
        Assert.Contains("CLI-TEL-LONGITUD", await _p.LeerAsync(db => db.InconsistenciasDatos.AsNoTracking()
            .Where(i => i.EntidadTipo == C && i.EntidadId == cliente.Id && i.Estado == EstadoInconsistencia.Abierta)
            .Select(i => i.Regla).ToListAsync()));
    }

    // ---- Planilla bajada antes de las columnas de área -------------------------------------------------------------------

    /// <summary>
    /// La fila como la bajaba la versión anterior: sin las dos columnas de área y con la firma de las columnas de entonces.
    /// </summary>
    private async Task<string[]> FilaDeAntesAsync(int id)
    {
        var actual = (await _p.BajarAsync(C, id)).Single();
        var quitar = new[] { Indice("CodigoArea"), Indice("CodigoAreaAlternativo") };
        var celdas = actual.Where((_, i) => !quitar.Contains(i)).ToArray();

        var anteriores = PerfilPlanilla.Unica.CamposAnteriores(C)!;
        var registro = await _p.LeerAsync(db => PlantillaCorreccion.De(C).CargarAsync(db, [id], CancellationToken.None));
        var huella = SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\u001F', anteriores.Select(c => registro[id].Valores[c.Clave]))));
        var firma = _factory.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector(PerfilPlanilla.Unica.PropositoFirma)
            .Protect($"{(int)C}|{id}|{Convert.ToBase64String(huella)}");
        celdas[^1] = firma;
        return celdas;
    }

    private byte[] CsvDeAntes(params IReadOnlyList<string>[] filas) => Csv(PerfilPlanilla.Unica.EncabezadosAnteriores(C)!, filas);

    [Fact]
    public async Task FormatoAnterior_SinLasColumnasDeArea_SeSube_CambiaLoQueTrae_YNoTocaLasAreas()
    {
        var cambia = await _p.ClienteAsync(c => { c.CodigoArea = "2271"; c.Telefono = "555123"; c.CodigoAreaAlternativo = "000"; c.TelefonoAlternativo = "405678"; });
        var queda = await _p.ClienteAsync(c => { c.CodigoArea = "11"; c.Telefono = "45678900"; });
        var antes = await LeidoAsync(cambia.Id);

        var fila = await FilaDeAntesAsync(cambia.Id);
        var claves = PlanillaUnica.Claves(C).Where(k => k is not ("CodigoArea" or "CodigoAreaAlternativo")).ToList();
        fila[claves.IndexOf("Email")] = "nueva@example.com";
        var (loteId, error) = await _p.SubirAsync(C, CsvDeAntes(fila, await FilaDeAntesAsync(queda.Id)));
        Assert.True(loteId != null, error);
        var vista = await _p.VerAsync(loteId!.Value);

        Assert.Empty(vista.ModificacionesRechazadas);
        Assert.Equal(["Email"], Assert.Single(vista.ACambiar).Cambios.Select(c => c.Clave));
        Assert.Single(vista.SinCambios);
        var (lote, errorAplicar) = await _p.AplicarAsync(loteId.Value);
        Assert.True(lote != null, errorAplicar);

        var despues = await LeidoAsync(cambia.Id);
        Assert.Equal("nueva@example.com", despues.Email);
        Assert.Equal("2271", despues.CodigoArea);
        Assert.Equal("555123", despues.Telefono);
        Assert.Equal("000", despues.CodigoAreaAlternativo);
        Assert.Equal("405678", despues.TelefonoAlternativo);
        Assert.Equal(Datos(antes, ["Email"]), Datos(despues, ["Email"]));
        Assert.Equal("11", (await LeidoAsync(queda.Id)).CodigoArea);
    }

    [Fact]
    public async Task FormatoAnterior_ConUnRegistroQueCambioDespues_EsConflicto_ComoSiempre()
    {
        var cliente = await _p.ClienteAsync(c => { c.CodigoArea = null; c.Telefono = "000 555123"; });
        var fila = await FilaDeAntesAsync(cliente.Id);
        await _p.CambiarAsync(async db => (await db.Clientes.SingleAsync(c => c.Id == cliente.Id)).Email = "otro@example.com");
        var claves = PlanillaUnica.Claves(C).Where(k => k is not ("CodigoArea" or "CodigoAreaAlternativo")).ToList();
        fila[claves.IndexOf("Email")] = "planilla@example.com";

        var (loteId, error) = await _p.SubirAsync(C, CsvDeAntes(fila));
        Assert.True(loteId != null, error);
        var vista = await _p.VerAsync(loteId!.Value);

        Assert.Equal(AccionImportacionItem.ConflictoVersion, Assert.Single(vista.ModificacionesRechazadas).Accion);
    }
}
