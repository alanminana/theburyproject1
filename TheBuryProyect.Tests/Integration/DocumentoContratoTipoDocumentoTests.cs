using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using TheBuryProject.Models.Entities;
using TheBuryProject.Services.Documentos;

namespace TheBuryProject.Tests.Integration;

/// <summary>
/// Una base configurada con un texto por defecto anterior del contrato (tipo de documento fijo: «DNI» del titular y «D.N.I.» del
/// comprador y del fiador) pasa al texto con el tipo en variables al volver a correr la configuración documental. Un texto
/// editado no se toca, la versión anterior queda como estaba y una segunda corrida no cambia nada.
/// </summary>
public class DocumentoContratoTipoDocumentoTests : DocumentoTestBase
{
    private static readonly (string Fijo, string ConTipo)[] Reemplazos =
    {
        ("DNI {{empresa.titularDni}}", "{{empresa.titularTipoDocumento}} {{empresa.titularDni}}"),
        ("D.N.I. N° {{cliente.numeroDocumento}}", "{{cliente.tipoDocumento}} N° {{cliente.numeroDocumento}}"),
        ("D.N.I. N° {{fiador.numeroDocumento}}", "{{fiador.tipoDocumento}} N° {{fiador.numeroDocumento}}"),
    };

    private static string Deshacer(string texto)
    {
        foreach (var (fijo, conTipo) in Reemplazos)
            texto = texto.Replace(conTipo, fijo, StringComparison.Ordinal);
        return texto;
    }

    /// <summary>
    /// El texto por defecto del contrato de cada versión anterior, rearmado desde el actual. Si no coincidiera exactamente con el
    /// de esa versión (git show &lt;commit&gt;:Services/Documentos/DocumentoConfiguracionCredito.cs), no se reconocería y la prueba fallaría.
    /// </summary>
    private static string TextoAnterior(string version)
    {
        // 5e10ae46 a 03328098: créditos en dólares.
        var texto = Deshacer(DocumentoSeeder.NormalizarTexto(DocumentoConfiguracionCredito.TextoContrato));
        if (version == "dolares")
            return texto;

        // 579c10e1: la cláusula SEGUNDA solo en pesos.
        texto = texto.Replace("** SEGUNDA\n{{^credito.enDolares}}\n", "** SEGUNDA\n", StringComparison.Ordinal);
        var inicio = texto.IndexOf("{{/credito.enDolares}}\n{{#credito.enDolares}}\nEl saldo deudor", StringComparison.Ordinal);
        texto = texto[..inicio] + texto[texto.IndexOf("El lugar de pago", StringComparison.Ordinal)..];
        if (version == "mora")
            return texto;

        // d4d7fd50: versión inicial, con el interés por mora diario.
        return texto.Replace(
            "Sin perjuicio de lo anteriormente expresado respecto de la falta de pago en término del importe adeudado: {{contrato.interesMoraTexto}}.",
            "Sin perjuicio de lo anteriormente expresado la falta de pago en término del importe adeudado determinará que se devengue un interés diario a favor del vendedor del {{contrato.interesMoraDiario}} sobre las cuotas adeudadas y/o el saldo del precio adeudado.",
            StringComparison.Ordinal);
    }

    /// <summary>Configuración inicial con la versión 1 del contrato guardada con <paramref name="contenido"/>, como en una base configurada antes.</summary>
    private async Task<PlantillaDocumento> ConfigurarConTextoAsync(string contenido)
    {
        await DocumentoConfiguracionCredito.ConfigurarAsync(Context, NullLogger.Instance);
        var plantilla = await PlantillaAsync();
        var v1 = await VersionAsync(plantilla.Id, 1);
        v1.Contenido = contenido;
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();
        return plantilla;
    }

    private Task<PlantillaDocumento> PlantillaAsync() =>
        Context.PlantillasDocumento.SingleAsync(p => p.Codigo == DocumentoConfiguracionCredito.CodContrato);

    private Task<PlantillaDocumentoVersion> VersionAsync(int plantillaId, int numero) =>
        Context.PlantillasDocumentoVersion.SingleAsync(v => v.PlantillaDocumentoId == plantillaId && v.Numero == numero);

    [Theory]
    [InlineData("inicial")]
    [InlineData("mora")]
    [InlineData("dolares")]
    public async Task UnContratoConUnTextoPorDefectoAnterior_PasaAlTipoDeDocumentoEnVariables(string version)
    {
        var anterior = TextoAnterior(version);
        var guardado = anterior.Replace("\n", "\r\n"); // como lo guardó un binario compilado en Windows
        var plantilla = await ConfigurarConTextoAsync(guardado);
        var requeridas = (await VersionAsync(plantilla.Id, 1)).VariablesRequeridas;

        var resultado = await DocumentoConfiguracionCredito.ConfigurarAsync(Context, NullLogger.Instance);

        Assert.Equal(new[] { "plantilla CONTRATO_VENTA_CREDITO v2" }, resultado.Actualizado);
        Context.ChangeTracker.Clear();
        Assert.Equal(2, (await PlantillaAsync()).VersionActual);
        var v2 = await VersionAsync(plantilla.Id, 2);
        Assert.Equal(DocumentoConfiguracionCredito.ComentarioTipoDocumento, v2.Comentario);
        Assert.Equal(requeridas, v2.VariablesRequeridas);
        Assert.DoesNotContain("D.N.I.", v2.Contenido);
        Assert.DoesNotContain("DNI {{", v2.Contenido);
        Assert.Empty(PlantillaRenderer.Validar(v2.Contenido));
        Assert.Equal(anterior, Deshacer(v2.Contenido)); // solo cambia el tipo de documento
        if (version == "dolares")
            Assert.Equal(DocumentoSeeder.NormalizarTexto(DocumentoConfiguracionCredito.TextoContrato), v2.Contenido);
        Assert.Equal(guardado, (await VersionAsync(plantilla.Id, 1)).Contenido); // la versión anterior no se toca

        var otra = await DocumentoConfiguracionCredito.ConfigurarAsync(Context, NullLogger.Instance);

        Assert.Empty(otra.Actualizado);
        Assert.Equal(2, (await PlantillaAsync()).VersionActual);
        Assert.Equal(2, await Context.PlantillasDocumentoVersion.CountAsync(v => v.PlantillaDocumentoId == plantilla.Id));
    }

    [Theory]
    [InlineData("D.N.I. N° {{cliente.numeroDocumento}}", "Documento N° {{cliente.numeroDocumento}}")]
    [InlineData("@@firmas", "Cláusula agregada por el comercio.\n@@firmas")]
    public async Task UnContratoEditado_NoSeToca(string original, string editado)
    {
        var texto = TextoAnterior("dolares").Replace(original, editado, StringComparison.Ordinal);
        var plantilla = await ConfigurarConTextoAsync(texto);

        var resultado = await DocumentoConfiguracionCredito.ConfigurarAsync(Context, NullLogger.Instance);

        Assert.Empty(resultado.Actualizado);
        Context.ChangeTracker.Clear();
        Assert.Equal(1, (await PlantillaAsync()).VersionActual);
        Assert.Equal(1, await Context.PlantillasDocumentoVersion.CountAsync(v => v.PlantillaDocumentoId == plantilla.Id));
        Assert.Equal(texto, (await VersionAsync(plantilla.Id, 1)).Contenido);
    }

    [Fact]
    public async Task SiDespuesSeRestauraLaVersionAnterior_NoSeVuelveAActualizar()
    {
        var plantilla = await ConfigurarConTextoAsync(TextoAnterior("dolares"));
        await DocumentoConfiguracionCredito.ConfigurarAsync(Context, NullLogger.Instance);
        Context.ChangeTracker.Clear();
        await Config.RestaurarVersionAsync(plantilla.Id, 1);
        Context.ChangeTracker.Clear();

        var resultado = await DocumentoConfiguracionCredito.ConfigurarAsync(Context, NullLogger.Instance);

        Assert.Empty(resultado.Actualizado);
        Context.ChangeTracker.Clear();
        Assert.Equal(3, (await PlantillaAsync()).VersionActual);
    }

    [Fact]
    public void ConDni_SeImprimeLoMismoQueConElTextoAnterior_YConPasaporteSeImprimeSuTipo()
    {
        var anterior = TextoAnterior("dolares");
        var nuevo = DocumentoConfiguracionCredito.ContratoConTipoDeDocumento(anterior);
        Assert.NotNull(nuevo);

        static string Imprimir(string texto, string tipo, string numero)
        {
            var ctx = new DocumentoContexto();
            DocumentoContextoBuilder.AplicarEmpresa(ctx, new EmpresaConfiguracion { Nombre = "Javier Martinez", Dni = "37898524" }, null);
            DocumentoContextoBuilder.AplicarCliente(ctx, new Cliente { Apellido = "Fucillo", Nombre = "Omar", TipoDocumento = tipo, NumeroDocumento = numero });
            DocumentoContextoBuilder.AplicarFiador(ctx, new Garante { Apellido = "Perez", Nombre = "Ana", TipoDocumento = "DNI", NumeroDocumento = "20111222" });
            return PlantillaRenderer.Renderizar(texto, ctx).Texto;
        }

        Assert.Equal(Imprimir(anterior, "DNI", "7701419"), Imprimir(nuevo!, "DNI", "7701419"));
        var pasaporte = Imprimir(nuevo!, "PASAPORTE", "AAA123456");
        Assert.Contains("DNI 37.898.524 (CUIT", pasaporte);
        Assert.Contains("y Pasaporte N° AAA123456 en adelante denominado EL COMPRADOR", pasaporte);
        Assert.Contains("y D.N.I. N° 20.111.222 se constituye en fiador", pasaporte);
    }
}
