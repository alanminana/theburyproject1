using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Controllers;
using TheBuryProject.Services.Documentos;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Moneda;

namespace TheBuryProject.Tests.Unit;

/// <summary>Fase 4.5 (C-12): la vista previa de prueba de un crédito en dólares solo existe en el laboratorio; en cualquier otra instalación responde 404.</summary>
public class CreditoControllerDocumentoPruebaDolaresTests
{
    private static IInstalacionDolares Laboratorio(bool es) => new TheBuryProject.Tests.Helpers.InstalacionDolaresDePrueba(es);

    private sealed class Prueba : IDocumentoPruebaDolaresBuilder
    {
        public int Llamadas { get; private set; }
        public Task<DocumentoContexto> ConstruirPruebaDolaresAsync(string evento, DocumentoOrigen origen) => throw new NotSupportedException();
        public Task<bool> EsOperacionEnDolaresAsync(DocumentoOrigen origen) => Task.FromResult(true);
        public Task<DocumentoContexto?> ConstruirPruebaDolaresDeCreditoAsync(int creditoId)
        {
            Llamadas++;
            return Task.FromResult<DocumentoContexto?>(new DocumentoContexto());
        }
    }

    private static CreditoController Controlador(bool laboratorio, Prueba prueba) => new(
        null!, null!, null!, null!, null!, NullLogger<CreditoController>.Instance, null!, null!, null!,
        pruebaDolares: prueba, laboratorio: Laboratorio(laboratorio));

    [Fact]
    public async Task FueraDelLaboratorio_Responde404_SinConstruirNada()
    {
        var prueba = new Prueba();

        var resultado = await Controlador(false, prueba).DocumentoPruebaDolares(7);

        Assert.IsType<NotFoundResult>(resultado);
        Assert.Equal(0, prueba.Llamadas);
    }

    [Fact]
    public async Task EnElLaboratorio_MuestraLaVistaDePrueba()
    {
        var resultado = await Controlador(true, new Prueba()).DocumentoPruebaDolares(7);

        Assert.Equal("DocumentoPruebaDolares_tw", Assert.IsType<ViewResult>(resultado).ViewName);
    }
}
