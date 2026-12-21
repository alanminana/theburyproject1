using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Documentos;
using TheBuryProject.Services.Interfaces;
using TheBuryProject.Services.Models;
using static TheBuryProject.Tests.Integration.CotizacionImpresaHttpTests;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// El presupuesto numerado que se emite desde una cotización dice lo mismo que la hoja y el PDF de esa cotización: el día argentino y, si se
/// pactó en dólares, los dólares, con el total en pesos aparte. Las plantillas las escribe cada negocio y no se tocan: lo resuelven los datos.
/// </summary>
public sealed class DocumentoPresupuestoCotizacionTests : DocumentoTestBase
{
    private const string EnPesos = """


        En pesos
        Total en pesos: $ 547.383,10
        Dólar: $ 1.590,00 (Dólar oficial comprador · DolarApi, 20/12/2026 10:30)
        La factura se emite en pesos con esa cotización. Si el dólar cambia antes de la venta, se actualiza el importe en pesos.
        """;

    [Fact]
    public async Task DeNoche_LlevaElDiaArgentino_TambienEnElEncabezado()
    {
        await SembrarConfiguracionInicialAsync();
        var cotizacion = Completa("COT-DOC-NOCHE", CodigoMoneda.ARS);
        cotizacion.Fecha = new DateTime(2026, 12, 21, 1, 30, 0); // 20/12 a las 22:30 en Argentina

        var documento = await EmitirAsync(cotizacion);
        Assert.Contains("Fecha: 20/12/2026 ", documento.ContenidoRenderizado);

        documento.FechaGeneracionUtc = new DateTime(2026, 12, 21, 1, 45, 0);
        var papel = Pegado(TextoDelPdf(DocumentoPdfService.CrearDocumento([documento]).GeneratePdf()));
        Assert.Contains(Pegado("20/12/2026 22:45"), papel);
        Assert.DoesNotContain("21/12/2026", papel);
    }

    [Fact]
    public async Task EnPesos_SaleComoSiempre()
    {
        await SembrarConfiguracionInicialAsync();

        var documento = await EmitirAsync(Completa("COT-DOC-ARS", CodigoMoneda.ARS));

        AssertTexto("""
            PRESUPUESTO N.º COT-DOC-ARS

            Fecha: 21/12/2026    Válido hasta: 28/12/2026

            Cliente: Ana Martínez — Documento: 27111222

            Productos:
            - $ 2,00 x Calefactor (CAL-1) — $ 273.321,00
            - $ 1,00 x Calefactor (CAL-1) — $ 190.800,00

            Total: $ 547.383,10
            """, documento.ContenidoRenderizado);
    }

    [Fact]
    public async Task EnDolares_LaPlantillaDeSiempre_MuestraLosDolaresPactados_YLosPesosAparte()
    {
        await SembrarConfiguracionInicialAsync();

        var documento = await EmitirAsync(Completa("COT-DOC-USD", CodigoMoneda.USD));

        AssertTexto("""
            PRESUPUESTO N.º COT-DOC-USD

            Fecha: 21/12/2026    Válido hasta: 28/12/2026

            Cliente: Ana Martínez — Documento: 27111222

            Productos:
            - $ 2,00 x Calefactor (CAL-1) — US$ 171,90
            - $ 1,00 x Calefactor (CAL-1) — US$ 120,00

            Total: US$ 344,27
            """ + EnPesos, documento.ContenidoRenderizado);
    }

    [Fact]
    public async Task EnDolares_UnaPlantillaPropia_TambienMuestraLosDolares_SinTocarla()
    {
        const string propia = """
            @@admin
            ** Presupuesto {{cotizacion.numero}}
            {{#productos}}
            {{cantidadTexto}} {{descripcion|upper}} a {{precio}}
            {{/productos}}
            {{venta.productosDetalle}}
            {{credito.cantidadCuotas}} cuotas de {{credito.importeCuota}}
            TOTAL {{cotizacion.total|upper}}
            """;
        await UsarPlantillaAsync(propia);

        var documento = await EmitirAsync(Completa("COT-DOC-PROPIA", CodigoMoneda.USD));

        AssertTexto("""
            @@admin
            ** Presupuesto COT-DOC-PROPIA
            2 CALEFACTOR a US$ 95,50
            1 CALEFACTOR a US$ 120,00
            2 x Calefactor (CAL-1) - US$ 171,90
            1 x Calefactor (CAL-1) - US$ 120,00
            3 cuotas de US$ 114,76 aprox.
            TOTAL US$ 344,27
            """ + EnPesos, documento.ContenidoRenderizado);

        // La vista previa de Configuración muestra lo mismo que sale al emitir.
        var previa = await Config.PrevisualizarAsync(propia, null, EventosDocumentales.PresupuestoGenerado, cotizacionId: documento.CotizacionId);
        AssertTexto(documento.ContenidoRenderizado, previa.Texto);
    }

    [Fact]
    public async Task EnDolares_SiLosRenglonesRedondeadosNoSumanElTotal_LoDice()
    {
        await SembrarConfiguracionInicialAsync();
        var cotizacion = Base("COT-DOC-CENTAVO", CodigoMoneda.USD);
        (cotizacion.Subtotal, cotizacion.TotalBase, cotizacion.TotalPactadoUsd) = (30_000m, 30_000m, 18.87m);
        for (var i = 0; i < 3; i++) // US$ 6,29 + 6,29 + 6,30 = 18,88
            cotizacion.Detalles.Add(Renglon(1, 10_000m, 6.29m, i == 2 ? 10_010m : 9_995m));

        var documento = await EmitirAsync(cotizacion);

        Assert.Equal(3, documento.ContenidoRenderizado.Split(" aprox.").Length - 1);
    }

    [Fact]
    public async Task EnDolares_UnDocumentoSinImportes_NoAgregaNada()
    {
        await UsarPlantillaAsync("Condiciones de entrega de {{cotizacion.numero}}");

        var documento = await EmitirAsync(Completa("COT-DOC-COND", CodigoMoneda.USD));

        Assert.Equal("Condiciones de entrega de COT-DOC-COND", documento.ContenidoRenderizado);
    }

    /// <summary>Una regla «si el total es mayor que…» ya cargada está escrita en pesos: sigue comparando pesos.</summary>
    [Theory]
    [InlineData(547_000, true)]
    [InlineData(548_000, false)]
    public async Task EnDolares_LasReglasPorTotal_SiguenComparandoPesos(int minimo, bool aplica)
    {
        await UsarPlantillaAsync("Total {{cotizacion.total}}",
            $$"""{"op":"todas","condiciones":[{"campo":"cotizacion.total","operador":"mayor","valor":{{minimo}}}]}""");
        var id = await SembrarAsync(Context, Completa("COT-DOC-REGLA", CodigoMoneda.USD));

        var resultado = await PedirAsync(id);

        Assert.Empty(resultado.Errores);
        Assert.Equal(aplica ? 1 : 0, resultado.Generados.Count);
    }

    [Fact]
    public async Task ElYaEmitido_NoCambia()
    {
        await SembrarConfiguracionInicialAsync();
        var documento = await EmitirAsync(Completa("COT-DOC-VIEJO", CodigoMoneda.USD));
        await Context.DocumentosGenerados.ExecuteUpdateAsync(d => d.SetProperty(x => x.ContenidoRenderizado, "Total: $ 547.383,10"));
        Context.ChangeTracker.Clear();

        var otraVez = await PedirAsync(documento.CotizacionId!.Value);

        Assert.Empty(otraVez.Generados);
        Assert.Equal((documento.Id, "Total: $ 547.383,10"), (Assert.Single(otraVez.YaExistentes).Id, otraVez.YaExistentes[0].ContenidoRenderizado));
    }

    // ── Apoyo ─────────────────────────────────────────────────────────────

    private async Task<DocumentoGenerado> EmitirAsync(Cotizacion cotizacion)
    {
        (cotizacion.DniClienteLibre, cotizacion.FechaVencimiento) = ("27111222", new DateTime(2026, 12, 28));
        var resultado = await PedirAsync(await SembrarAsync(Context, cotizacion));
        Assert.Empty(resultado.Errores);
        return Assert.Single(resultado.Generados);
    }

    private Task<DocumentoEventoResultado> PedirAsync(int cotizacionId) => Motor.ProcesarEventoAsync(new DocumentoEventoRequest
    {
        Evento = EventosDocumentales.PresupuestoGenerado, Origen = new DocumentoOrigen { CotizacionId = cotizacionId }
    });

    private async Task UsarPlantillaAsync(string contenido, string? condicion = null)
    {
        await SembrarConfiguracionInicialAsync();
        await DesactivarReglasSembradasAsync(EventosDocumentales.PresupuestoGenerado);
        var plantilla = await Config.GuardarPlantillaAsync(new PlantillaDocumentoInput
        {
            TipoDocumentoId = (await PlantillaAsync(DocumentoSeeder.CodPresupuestoEstandar)).TipoDocumentoId,
            Codigo = "PRESUPUESTO_PROPIO", Nombre = "Presupuesto propio", Contenido = contenido
        });
        await CrearReglaAsync("Presupuesto propio", EventosDocumentales.PresupuestoGenerado, condicion, plantilla);
    }

    // Los importes llevan un espacio que no se corta y las plantillas guardan el fin de línea de quien las escribió.
    private static void AssertTexto(string esperado, string texto) => Assert.Equal(Llano(esperado), Llano(texto));

    private static string Llano(string texto) => texto.Replace('\u00a0', ' ').ReplaceLineEndings("\n");
}
