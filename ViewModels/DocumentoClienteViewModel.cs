using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.ViewModels
{
    public class DocumentoClienteViewModel
    {
        public int Id { get; set; }

        public ClienteResumenViewModel Cliente { get; set; } = new();

        [Display(Name = "Cliente")]
        [Required(ErrorMessage = "Debe seleccionar un cliente")]
        public int ClienteId
        {
            get => Cliente.Id;
            set => Cliente.Id = value;
        }
        public string? ClienteNombre
        {
            get => Cliente.NombreCompleto;
            set => Cliente.NombreCompleto = value ?? string.Empty;
        }

        [Display(Name = "Tipo de documento")]
        [Required(ErrorMessage = "Debe seleccionar el tipo de documento")]
        public TipoDocumentoCliente TipoDocumento { get; set; }

        public string TipoDocumentoNombre => TipoDocumento switch
        {
            TipoDocumentoCliente.DNI => "DNI",
            TipoDocumentoCliente.ReciboSueldo => "Recibo de Sueldo",
            TipoDocumentoCliente.Servicio => "Servicio",
            TipoDocumentoCliente.ConstanciaCUIL => "Constancia CUIL",
            TipoDocumentoCliente.Veraz => "Veraz",
            TipoDocumentoCliente.Otro => "Otro",
            _ => "Desconocido"
        };

        [Display(Name = "Archivo")]
        public IFormFile? Archivo { get; set; }

        public string? NombreArchivo { get; set; }
        public string? RutaArchivo { get; set; }
        public string? TipoMIME { get; set; }
        public long TamanoBytes { get; set; }
        public string TamanoFormateado => TamanoBytes > 1024 * 1024
            ? $"{TamanoBytes / (1024.0 * 1024.0):N2} MB"
            : $"{TamanoBytes / 1024.0:N2} KB";

        /// <summary>
        /// Formato del archivo en palabras («Imagen JPG», «PDF»). Sale de la extensión del archivo guardado, que el servidor
        /// validó al subirlo; el tipo MIME, que lo declara el navegador, solo cuando la extensión no dice nada. Si tampoco se
        /// reconoce el tipo, se muestra tal cual.
        /// </summary>
        public string? FormatoNombre
        {
            get
            {
                var archivo = !string.IsNullOrWhiteSpace(RutaArchivo) ? RutaArchivo : NombreArchivo ?? string.Empty;
                var porExtension = Path.GetExtension(archivo).ToLowerInvariant() switch
                {
                    ".pdf" => "PDF",
                    ".jpg" or ".jpeg" => "Imagen JPG",
                    ".png" => "Imagen PNG",
                    ".doc" or ".docx" => "Documento de Word",
                    _ => null
                };
                if (porExtension != null || string.IsNullOrWhiteSpace(TipoMIME))
                    return porExtension;

                return TipoMIME.Split(';')[0].Trim().ToLowerInvariant() switch
                {
                    "application/pdf" => "PDF",
                    "image/jpeg" => "Imagen JPG",
                    "image/png" => "Imagen PNG",
                    "application/msword" or "application/vnd.openxmlformats-officedocument.wordprocessingml.document" => "Documento de Word",
                    _ => TipoMIME.Trim()
                };
            }
        }

        [Display(Name = "Estado")]
        public EstadoDocumento Estado { get; set; }

        public string EstadoNombre => Estado switch
        {
            EstadoDocumento.Pendiente => "Pendiente",
            EstadoDocumento.Verificado => "Verificado",
            EstadoDocumento.Rechazado => "Rechazado",
            EstadoDocumento.Vencido => "Vencido",
            _ => "Desconocido"
        };

        public string EstadoColor => Estado switch
        {
            EstadoDocumento.Pendiente => "warning",
            EstadoDocumento.Verificado => "success",
            EstadoDocumento.Rechazado => "danger",
            EstadoDocumento.Vencido => "secondary",
            _ => "secondary"
        };

        public string EstadoIcono => Estado switch
        {
            EstadoDocumento.Pendiente => "bi-clock",
            EstadoDocumento.Verificado => "bi-check-circle-fill",
            EstadoDocumento.Rechazado => "bi-x-circle-fill",
            EstadoDocumento.Vencido => "bi-exclamation-triangle",
            _ => "bi-question-circle"
        };

        [Display(Name = "Fecha de subida")]
        public DateTime FechaSubida { get; set; }

        [Display(Name = "Fecha de vencimiento")]
        [DataType(DataType.Date)]
        public DateTime? FechaVencimiento { get; set; }

        [Display(Name = "Fecha de verificación")]
        public DateTime? FechaVerificacion { get; set; }

        [Display(Name = "Verificado por")]
        public string? VerificadoPor { get; set; }

        [Display(Name = "Observaciones")]
        [DataType(DataType.MultilineText)]
        public string? Observaciones { get; set; }

        [Display(Name = "Motivo del rechazo")]
        [DataType(DataType.MultilineText)]
        public string? MotivoRechazo { get; set; }

        // Texto de las confirmaciones de la fila y del detalle (STANDARD §8 bis): qué documento, de quién y qué cambia.
        private string DocumentoDelCliente =>
            $"el documento «{TipoDocumentoNombre}» de {(string.IsNullOrWhiteSpace(ClienteNombre) ? "este cliente" : ClienteNombre)}";

        /// <summary>Consecuencia de verificar: queda aprobado y cuenta para el crédito; se puede volver atrás rechazándolo.</summary>
        public string AvisoAlVerificar =>
            $"Queda aprobado {DocumentoDelCliente} y cuenta para la documentación del crédito. Si después hace falta, se puede rechazar.";

        /// <summary>
        /// Consecuencia de eliminar: se da de baja con su archivo y no hay forma de recuperarlo desde el sistema. Uno verificado
        /// además deja de contar para la documentación del crédito.
        /// </summary>
        public string AvisoAlEliminar =>
            $"Se borra {DocumentoDelCliente}, con su archivo."
            + (Estado == EstadoDocumento.Verificado ? " Deja de contar para la documentación del crédito." : "")
            + " No se puede deshacer: para recuperarlo hay que volver a subirlo.";

        // Para filtros
        public bool? SoloPendientes { get; set; }
        public bool? SoloVencidos { get; set; }

        // Flujo de retorno a venta con crédito
        public int? ReturnToVentaId { get; set; }

        // Gestión avanzada
        public int? DocumentoAReemplazarId { get; set; }
        public bool ReemplazarExistente { get; set; }
        public string? DocumentoAReemplazarNombre { get; set; }
    }


}