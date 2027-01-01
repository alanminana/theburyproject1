using TheBuryProject.Services.Documentos;
using TheBuryProject.Models.Entities;

namespace TheBuryProject.Services.Models
{
    public class ContratoVentaCreditoValidacionResult
    {
        public bool EsValido => !Errores.Any();
        public List<string> Errores { get; set; } = new();

        /// <summary>
        /// B-9: de los <see cref="Errores"/>, los que se arreglan en Configuración (plantilla, recargo por atraso, datos de la empresa), sin
        /// repetir, en el orden en que aparecieron. La pantalla ofrece «Configurar…» a quien puede hacerlo; los textos no cambian.
        /// </summary>
        public List<TheBuryProject.Models.Enums.FaltaConfiguracion> Faltas { get; } = new();

        /// <summary>Agrega el error y anota lo que falta configurar para resolverlo.</summary>
        public void AgregarFalta(string error, TheBuryProject.Models.Enums.FaltaConfiguracion falta)
        {
            Errores.Add(error);
            if (!Faltas.Contains(falta))
                Faltas.Add(falta);
        }

        /// <summary>
        /// Cliente de la venta validada (cuando la venta existe), para que el caller pueda
        /// ofrecer "Completar datos del cliente" sin una segunda consulta.
        /// </summary>
        public int? ClienteId { get; set; }

        /// <summary>
        /// Fase 4.6 (C-12): id del crédito cuando la venta tiene un crédito en dólares. Su contrato y pagaré no se pueden generar; quien llama lo usa para
        /// ofrecer, solo en el laboratorio, la vista previa de prueba en lugar del contrato.
        /// </summary>
        public int? CreditoEnDolaresId { get; set; }
    }

    public class ContratoVentaCreditoPdfArchivo
    {
        public string NombreArchivo { get; init; } = string.Empty;
        public string TipoContenido { get; init; } = "application/pdf";
        public byte[] Contenido { get; init; } = Array.Empty<byte>();
    }

    internal sealed class ContratoVentaCreditoSnapshot
    {
        public required VendedorSnapshot Vendedor { get; init; }
        public required CompradorSnapshot Comprador { get; init; }
        public GaranteSnapshot? Garante { get; init; }
        public required VentaSnapshot Venta { get; init; }
        public required CreditoSnapshot Credito { get; init; }
        public required ContratoSnapshot Contrato { get; init; }
        public string UsuarioGeneracion { get; init; } = string.Empty;
        public string? Sucursal { get; init; }
        public string? Caja { get; init; }
    }

    internal sealed class VendedorSnapshot
    {
        public string Nombre { get; init; } = string.Empty;
        public string Domicilio { get; init; } = string.Empty;
        public string? DNI { get; init; }
        /// <summary>Tipo del documento de <see cref="DNI"/> (TiposDocumentoIdentidad). Nulo en contratos anteriores = DNI.</summary>
        public string? TipoDocumento { get; init; }
        public string? CUIT { get; init; }
        public string CiudadFirma { get; init; } = string.Empty;
        public string Jurisdiccion { get; init; } = string.Empty;
        /// <summary>
        /// Histórico: interés diario de las plantillas anteriores. Desde MORA-CONTRACTUAL vale 0 cuando el punitorio vigente es 0 %
        /// y, con una tasa positiva, solo es el equivalente diario aproximado (informativo; la cláusula impresa es
        /// <see cref="InteresMoraTexto"/>). No es la fuente de ningún cálculo.
        /// </summary>
        public decimal InteresMoraDiarioPorcentaje { get; init; }
        /// <summary>Cláusula de mora impresa, tomada de los punitorios vigentes al emitir. Nula en contratos anteriores.</summary>
        public string? InteresMoraTexto { get; init; }
        public decimal? PunitorioPorcentaje { get; init; }
        public int? PunitorioPeriodoDias { get; init; }
        public int? PunitorioDiasGracia { get; init; }
    }

    internal sealed class CompradorSnapshot
    {
        public string NombreCompleto { get; init; } = string.Empty;
        public string DNI { get; init; } = string.Empty;
        /// <summary>Tipo del documento de <see cref="DNI"/> (TiposDocumentoIdentidad). Nulo en contratos anteriores = DNI.</summary>
        public string? TipoDocumento { get; init; }
        public string? CUITCUIL { get; init; }
        public string Domicilio { get; init; } = string.Empty;
        public string Localidad { get; init; } = string.Empty;
        public string Telefono { get; init; } = string.Empty;
    }

    internal sealed class GaranteSnapshot
    {
        public string NombreCompleto { get; init; } = string.Empty;
        public string DNI { get; init; } = string.Empty;
        /// <summary>Tipo del documento de <see cref="DNI"/> (TiposDocumentoIdentidad). Nulo en contratos anteriores = DNI.</summary>
        public string? TipoDocumento { get; init; }
        public string Domicilio { get; init; } = string.Empty;
        public string? Relacion { get; init; }
    }

    internal sealed class VentaSnapshot
    {
        public string Numero { get; init; } = string.Empty;
        public DateTime Fecha { get; init; }
        public decimal Total { get; init; }
        /// <summary>Clasificación completa al emitir (descuento general, de línea o su prorrateo): el contrato emitido es inmutable.</summary>
        public bool ConDescuentos { get; init; }
        public List<ProductoVentaSnapshot> Productos { get; init; } = new();
    }

    internal sealed class ProductoVentaSnapshot
    {
        public string Codigo { get; init; } = string.Empty;
        public string Nombre { get; init; } = string.Empty;
        public int Cantidad { get; init; }
        public decimal PrecioUnitario { get; init; }
        public decimal Descuento { get; init; }
        public decimal Subtotal { get; init; }
    }

    internal sealed class CreditoSnapshot
    {
        public string Numero { get; init; } = string.Empty;
        /// <summary>Etapa 2 (C-12): importes del plan en dólares estadounidenses.</summary>
        public bool EnDolares { get; init; }
        public int CantidadCuotas { get; init; }
        public decimal MontoCuota { get; init; }
        public decimal TotalAPagar { get; init; }
        public DateTime FechaPrimeraCuota { get; init; }
        public List<CuotaContratoSnapshot> PlanCuotas { get; init; } = new();
    }

    internal sealed class CuotaContratoSnapshot
    {
        public int NumeroCuota { get; init; }
        public decimal MontoCapital { get; init; }
        public decimal MontoInteres { get; init; }
        /// <summary>Gastos financiados de la cuota (créditos en dólares); <see cref="MontoTotal"/> los incluye.</summary>
        public decimal MontoGastos { get; init; }
        public decimal MontoTotal { get; init; }
        public DateTime FechaVencimiento { get; init; }
    }

    internal sealed class ContratoSnapshot
    {
        public string Numero { get; init; } = string.Empty;
        public string NumeroPagare { get; init; } = string.Empty;
        public DateTime FechaEmision { get; init; }
    }

    internal sealed class DatosContratoContexto
    {
        public required Venta Venta { get; init; }
        public required Credito Credito { get; init; }
        public required Cliente Cliente { get; init; }
        public required PlantillaContratoCredito Plantilla { get; init; }
        public required InteresMoraContractual InteresMora { get; init; }
        public required List<CuotaContratoSnapshot> PlanCuotas { get; init; }
    }
}
