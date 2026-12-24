using System.ComponentModel.DataAnnotations;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.Services.Documentos;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Tests.Unit;

/// <summary>
/// Condición del cliente frente al IVA (DEC-12): equivalencias del texto libre, impresión en documentos (la pendiente no
/// se imprime ni se presenta como consumidor final) y obligatoriedad en el formulario.
/// </summary>
public class CondicionesIvaTests
{
    [Theory]
    [InlineData("Consumidor Final", CondicionIvaCliente.ConsumidorFinal)]
    [InlineData("  consumidor   final ", CondicionIvaCliente.ConsumidorFinal)]
    [InlineData("CF", CondicionIvaCliente.ConsumidorFinal)]
    [InlineData("Responsable Inscripto", CondicionIvaCliente.ResponsableInscripto)]
    [InlineData("RI", CondicionIvaCliente.ResponsableInscripto)]
    [InlineData("Monotributista", CondicionIvaCliente.Monotributista)]
    [InlineData("Responsable Monotributo", CondicionIvaCliente.Monotributista)]
    [InlineData("IVA Exento", CondicionIvaCliente.Exento)]
    [InlineData("Exénto", CondicionIvaCliente.Exento)]
    public void DesdeTexto_Equivalencias(string texto, CondicionIvaCliente esperada) =>
        Assert.Equal(esperada, CondicionesIva.DesdeTexto(texto));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("01")]
    [InlineData("Final")]
    [InlineData("Responsable no inscripto")]
    public void DesdeTexto_SinEquivalencia_DevuelveNull(string? texto) =>
        Assert.Null(CondicionesIva.DesdeTexto(texto));

    [Fact]
    public void Pendiente_NoSeImprime_NiSeOfreceEnElAlta()
    {
        Assert.Null(CondicionesIva.TextoParaDocumento(CondicionIvaCliente.PendienteDeterminar));
        Assert.False(CondicionesIva.EsDeterminada(CondicionIvaCliente.PendienteDeterminar));
        Assert.False(CondicionesIva.EsDeterminada((CondicionIvaCliente)0));
        Assert.DoesNotContain(CondicionIvaCliente.PendienteDeterminar, CondicionesIva.Elegibles);
        Assert.Equal("Responsable Inscripto", CondicionesIva.TextoParaDocumento(CondicionIvaCliente.ResponsableInscripto));
    }

    private static object? CondicionImpresa(Cliente? cliente)
    {
        var ctx = new DocumentoContexto();
        DocumentoContextoBuilder.AplicarEmpresa(ctx,
            new EmpresaConfiguracion { Nombre = "Empresa", CondicionFiscalClientePorDefecto = "Consumidor Final" }, null);
        DocumentoContextoBuilder.AplicarCliente(ctx, cliente);
        return ctx.Valores["cliente.condicionFiscal"];
    }

    [Fact]
    public void Documento_ImprimeLaCondicionDelCliente_NoLaDeLaEmpresa()
    {
        var cliente = new Cliente { Apellido = "Perez", Nombre = "Ana", CondicionIva = CondicionIvaCliente.ResponsableInscripto };
        Assert.Equal("Responsable Inscripto", CondicionImpresa(cliente));
    }

    [Fact]
    public void Documento_ConCondicionPendiente_NoImprimeConsumidorFinal()
    {
        var cliente = new Cliente { Apellido = "Perez", Nombre = "Ana", CondicionIva = CondicionIvaCliente.PendienteDeterminar };
        Assert.Null(CondicionImpresa(cliente));
    }

    [Fact]
    public void Documento_SinCliente_ConservaLaCondicionDeLaEmpresa() =>
        Assert.Equal("Consumidor Final", CondicionImpresa(null));

    [Fact]
    public void ViewModel_SinCondicion_NoValida()
    {
        var vm = new ClienteViewModel
        {
            TipoDocumento = "DNI", NumeroDocumento = "30123456", Apellido = "Perez", Nombre = "Ana", Domicilio = "Calle 1",
            CondicionIva = null
        };
        var errores = new List<ValidationResult>();
        Validator.TryValidateObject(vm, new ValidationContext(vm), errores, validateAllProperties: true);
        Assert.Contains(errores, e => e.MemberNames.Contains(nameof(ClienteViewModel.CondicionIva)));

        vm.CondicionIva = (CondicionIvaCliente)7;
        errores.Clear();
        Validator.TryValidateObject(vm, new ValidationContext(vm), errores, validateAllProperties: true);
        Assert.Contains(errores, e => e.MemberNames.Contains(nameof(ClienteViewModel.CondicionIva)));
    }
}
