using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using Xunit;

namespace TheBuryProject.Tests.Infrastructure;

/// <summary>
/// Deja la base en modo dolarizado sin pasar por la conversión: para probar lo que hacen las operaciones mientras rige
/// ese modo. La conversión en sí se prueba en DolarizacionTests.
/// </summary>
internal static class ModoDolarizadoDePrueba
{
    public static async Task PonerAsync(AppDbContext context, decimal compra) =>
        Assert.Equal(1, await context.ConfiguracionesMoneda
            .Where(c => c.Id == ConfiguracionMoneda.IdUnico)
            .ExecuteUpdateAsync(c => c
                .SetProperty(x => x.Modo, ModoMonetario.Dolarizado)
                .SetProperty(x => x.CompraAplicada, compra)
                .SetProperty(x => x.EpocaMonetaria, 1)));
}
