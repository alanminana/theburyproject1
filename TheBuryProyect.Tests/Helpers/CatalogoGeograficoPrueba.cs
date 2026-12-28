using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Geografia;

namespace TheBuryProject.Tests.Helpers;

/// <summary>
/// Una lista oficial chica con los casos que importan (nombres de la API Georef, verificados el 2026-12-27): nombres repetidos en
/// dos partidos (Gerli), un partido que no es localidad (Monte), un barrio de la Ciudad (Palermo), una localidad en dos provincias
/// (Concepción) y una con paréntesis. Mendoza queda sin localidades: sirve para «sin lista».
/// </summary>
internal static class CatalogoGeograficoPrueba
{
    public static IReadOnlyList<LocalidadOficial> Localidades() =>
    [
        L("0649007001", "06", "Lanús Este", "Lanús"),
        L("0649007002", "06", "Lanús Oeste", "Lanús"),
        L("0649007003", "06", "Gerli", "Lanús"),
        L("0602805002", "06", "Gerli", "Avellaneda"),
        L("0649007004", "06", "Remedios de Escalada", "Lanús"),
        L("0649007005", "06", "Monte Chingolo", "Lanús"),
        L("0656707001", "06", "San Miguel del Monte", "Monte"),
        L("0649707001", "06", "Lobos", "Lobos"),
        L("0630007001", "06", "General Belgrano", "General Belgrano"),
        L("0201401001", "02", "Palermo", "Comuna 14"),
        L("1401401001", "14", "Villa General Belgrano", "Calamuchita"),
        L("1809801001", "18", "Concepción", "Concepción"),
        L("9002101001", "90", "Concepción", "Chicligasta"),
        L("8604901001", "86", "Villa San Martín (Est. Loreto)", "Loreto"),
    ];

    public static CatalogoGeografico Catalogo(Guid? revision = null) => new(
        revision ?? Guid.NewGuid(),
        ProvinciasArgentinas.Oficiales.Select(p => new ProvinciaCatalogo(p.Codigo, p.Nombre)),
        Localidades());

    /// <summary>Guarda la lista en la base, como una descarga correcta, con una revisión nueva (el caché la lee de cero).</summary>
    public static async Task SembrarAsync(AppDbContext db)
    {
        await db.LocalidadesOficiales.ExecuteDeleteAsync();
        db.LocalidadesOficiales.AddRange(Localidades().Select(l => new LocalidadOficial
        {
            Id = l.Id, ProvinciaId = l.ProvinciaId, Nombre = l.Nombre, Departamento = l.Departamento, Categoria = l.Categoria,
        }));
        var estado = await db.CatalogoGeograficoEstado.SingleAsync(e => e.Id == CatalogoGeograficoEstado.IdUnico);
        estado.Revision = Guid.NewGuid();
        estado.CantidadLocalidades = Localidades().Count;
        estado.UltimaActualizacionUtc = DateTime.UtcNow;
        estado.UltimoIntentoUtc = DateTime.UtcNow;
        estado.UltimoResultado = ResultadoActualizacionCatalogo.Correcto;
        estado.UltimoMensaje = $"{Localidades().Count} localidades.";
        estado.Huella = "prueba";
        await db.SaveChangesAsync();
    }

    private static LocalidadOficial L(string id, string provincia, string nombre, string departamento) => new()
    {
        Id = id, ProvinciaId = provincia, Nombre = nombre, Departamento = departamento, Categoria = "Localidad simple",
    };
}
