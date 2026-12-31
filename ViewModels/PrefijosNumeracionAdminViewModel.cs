using TheBuryProject.Models.Enums;

namespace TheBuryProject.ViewModels
{
    public class PrefijosNumeracionAdminViewModel
    {
        public List<PrefijoNumeracionItemViewModel> Items { get; set; } = new();
    }

    public class PrefijoNumeracionItemViewModel
    {
        public TipoPrefijoNumeracion Tipo { get; set; }

        public string Nombre { get; set; } = string.Empty;

        public string Prefijo { get; set; } = string.Empty;

        public string PrefijoPorDefecto { get; set; } = string.Empty;

        public string Ejemplo { get; set; } = string.Empty;

        /// <summary>Lo que sigue al prefijo en el ejemplo: con eso la pantalla lo rearma mientras se escribe.</summary>
        public string SufijoEjemplo { get; set; } = string.Empty;

        public int LongitudMaxima { get; set; }

        /// <summary>
        /// El número de este documento lo da su tipo de documento (Documentos → Tipos), no este prefijo: la pantalla lo muestra
        /// solo para leer, con el nombre del tipo.
        /// </summary>
        public string? LoDefineElTipo { get; set; }
    }
}
