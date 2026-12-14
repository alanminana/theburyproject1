namespace TheBuryProject.ViewModels
{
    /// <summary>Relación entre la plantilla de contrato en uso y lo que se imprime al generar un contrato.</summary>
    public enum ImpresoPlantillaContrato
    {
        /// <summary>El contrato nuevo se imprime con el texto y los datos de empresa de la plantilla en uso.</summary>
        Coincide = 0,

        /// <summary>El motor documental tiene otro texto u otros datos de empresa: hace falta aplicarla.</summary>
        Difiere = 1,

        /// <summary>La emisión usa plantillas propias de Documentos: editar la plantilla de contrato no cambia el texto impreso.</summary>
        OtraPlantilla = 2
    }

    public class PlantillaContratoListadoViewModel
    {
        public IReadOnlyList<PlantillaContratoCreditoViewModel> Plantillas { get; init; } = [];

        /// <summary>La que usa el contrato que se genere hoy; <c>null</c> si no hay ninguna activa y vigente.</summary>
        public int? EnUsoId { get; init; }

        public ImpresoPlantillaContrato Impreso { get; init; }
    }
}
