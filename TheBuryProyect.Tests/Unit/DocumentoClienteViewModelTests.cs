using TheBuryProject.Models.Enums;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Unit;

/// <summary>Textos de presentación del documento de un cliente (tanda 1 del rediseño de Clientes).</summary>
public class DocumentoClienteViewModelTests
{
    // El detalle mostraba el tipo MIME («image/jpeg»). Manda la extensión del archivo guardado: el MIME lo declara el navegador.
    [Theory]
    [InlineData("uploads/documentos-clientes/a.pdf", "dni.pdf", "application/pdf", "PDF")]
    [InlineData("uploads/documentos-clientes/a.JPG", "dni.jpg", "image/jpeg", "Imagen JPG")]
    [InlineData("uploads/documentos-clientes/a.jpeg", "dni.jpeg", "image/jpeg", "Imagen JPG")]
    [InlineData("uploads/documentos-clientes/a.png", "dni.png", "image/png", "Imagen PNG")]
    [InlineData("uploads/documentos-clientes/a.doc", "recibo.doc", "application/msword", "Documento de Word")]
    [InlineData("uploads/documentos-clientes/a.docx", "recibo.docx", "application/pdf", "Documento de Word")]
    [InlineData("uploads/documentos-clientes/a.pdf", "dni.html", "text/html", "PDF")]
    [InlineData(null, "dni.png", null, "Imagen PNG")]
    [InlineData("uploads/documentos-clientes/sin-extension", null, "image/png; charset=binary", "Imagen PNG")]
    [InlineData("uploads/documentos-clientes/a.txt", "nota.txt", "text/plain", "text/plain")]
    [InlineData(null, null, null, null)]
    public void FormatoNombre_EnPalabras(string? ruta, string? nombre, string? mime, string? esperado)
    {
        var documento = new DocumentoClienteViewModel { RutaArchivo = ruta, NombreArchivo = nombre, TipoMIME = mime };

        Assert.Equal(esperado, documento.FormatoNombre);
    }

    // El filtro de estados del listado usa EstadoNombre: ningún estado sale como el identificador del código.
    [Fact]
    public void EstadoNombre_TodosLosEstados_EnPalabras()
    {
        foreach (var estado in Enum.GetValues<EstadoDocumento>())
        {
            var nombre = new DocumentoClienteViewModel { Estado = estado }.EstadoNombre;
            Assert.NotEqual("Desconocido", nombre);
            Assert.DoesNotMatch("[a-zá-ú][A-Z]", nombre);
        }
    }

    // STANDARD §8 bis: la confirmación dice qué documento, de quién y la consecuencia, sin «¿Está seguro?».
    [Fact]
    public void AvisoAlVerificar_NombraElDocumento_YQueCuentaParaElCredito()
    {
        var documento = new DocumentoClienteViewModel { TipoDocumento = TipoDocumentoCliente.DNI, ClienteNombre = "Prueba, Ana" };

        Assert.Equal(
            "Queda aprobado el documento «DNI» de Prueba, Ana y cuenta para la documentación del crédito. Si después hace falta, se puede rechazar.",
            documento.AvisoAlVerificar);
    }

    [Theory]
    [InlineData(EstadoDocumento.Pendiente, false)]
    [InlineData(EstadoDocumento.Rechazado, false)]
    [InlineData(EstadoDocumento.Vencido, false)]
    [InlineData(EstadoDocumento.Verificado, true)]
    public void AvisoAlEliminar_DiceQueNoSeDeshace_YSoloUnoVerificadoDejaDeContar(EstadoDocumento estado, bool dejaDeContar)
    {
        var documento = new DocumentoClienteViewModel
        {
            TipoDocumento = TipoDocumentoCliente.Servicio, ClienteNombre = "Prueba, Ana", Estado = estado
        };

        Assert.StartsWith("Se borra el documento «Servicio» de Prueba, Ana, con su archivo.", documento.AvisoAlEliminar);
        Assert.EndsWith("No se puede deshacer: para recuperarlo hay que volver a subirlo.", documento.AvisoAlEliminar);
        Assert.Equal(dejaDeContar, documento.AvisoAlEliminar.Contains("Deja de contar para la documentación del crédito."));
        Assert.DoesNotContain("¿", documento.AvisoAlEliminar);
    }

    [Fact]
    public void Avisos_SinNombreDelCliente_NoDejanElHueco()
    {
        var documento = new DocumentoClienteViewModel { TipoDocumento = TipoDocumentoCliente.DNI };

        Assert.Contains("«DNI» de este cliente", documento.AvisoAlVerificar);
        Assert.Contains("«DNI» de este cliente", documento.AvisoAlEliminar);
    }
}
