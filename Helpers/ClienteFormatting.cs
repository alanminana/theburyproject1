using TheBuryProject.Models.Entities;

namespace TheBuryProject.Helpers
{
    public static class ClienteFormatting
    {
        public static string ToDisplayName(this Cliente cliente)
        {
            return $"{cliente.Apellido}, {cliente.Nombre}{SufijoDocumento(cliente.TipoDocumento, cliente.NumeroDocumento)}";
        }

        /// <summary>
        /// El nombre del cliente para mostrar cuando la pantalla muestra el documento aparte: el nombre completo
        /// guardado o, si está vacío (la columna casi nunca se completa), «Apellido, Nombre». Sin el sufijo del
        /// documento que agrega <see cref="ToDisplayName(Cliente)"/>.
        /// </summary>
        public static string NombreParaMostrar(this Cliente cliente) =>
            !string.IsNullOrWhiteSpace(cliente.NombreCompleto)
                ? cliente.NombreCompleto
                : ApellidoNombre(cliente.Apellido, cliente.Nombre);

        /// <summary>«Apellido, Nombre»; si falta uno de los dos, el otro solo, sin la coma.</summary>
        public static string ApellidoNombre(string? apellido, string? nombre) =>
            $"{apellido?.Trim()}, {nombre?.Trim()}".Trim(' ', ',');

        public static string ToDisplayName(this Garante garante)
        {
            // Si el garante está vinculado a un cliente en el sistema, preferir los datos del cliente asociado.
            if (garante.GaranteCliente != null)
            {
                var c = garante.GaranteCliente;
                return $"{c.Apellido}, {c.Nombre}{SufijoDocumento(c.TipoDocumento, c.NumeroDocumento)}";
            }

            return $"{garante.Apellido}, {garante.Nombre}{SufijoDocumento(garante.TipoDocumento, garante.NumeroDocumento)}";
        }

        /// <summary>
        /// « - DNI: 30123456», « - Pasaporte: AAA123456»: el documento que ToDisplayName agrega al nombre para
        /// desambiguar en listas sin columna de documento. Un tipo vacío se muestra como DNI.
        /// </summary>
        public static string SufijoDocumento(string? tipoDocumento, string? numeroDocumento) =>
            $" - {TiposDocumentoIdentidad.Abreviatura(tipoDocumento)}: {numeroDocumento}";

        /// <summary>
        /// Quita el sufijo « - {tipo}: {número}» que agrega ToDisplayName cuando la pantalla ya muestra el documento
        /// aparte (Mora: alertas, clientes en mora y ficha), sea cual sea el tipo de documento.
        /// </summary>
        public static string QuitarSufijoDocumento(string? nombre, string? numeroDocumento)
        {
            if (string.IsNullOrEmpty(nombre) || string.IsNullOrWhiteSpace(numeroDocumento))
                return nombre ?? string.Empty;

            var cola = ": " + numeroDocumento;
            if (!nombre.EndsWith(cola, StringComparison.Ordinal))
                return nombre;

            var inicioSufijo = nombre.LastIndexOf(" - ", nombre.Length - cola.Length, StringComparison.Ordinal);
            if (inicioSufijo < 0)
                return nombre;

            // Entre « - » y «: número» solo puede ir la abreviatura del tipo (sin otro separador).
            var tipo = nombre.Substring(inicioSufijo + 3, nombre.Length - cola.Length - inicioSufijo - 3);
            return tipo.Length is > 0 and <= 20 && !tipo.Contains(':') && !tipo.Contains(" - ", StringComparison.Ordinal)
                ? nombre[..inicioSufijo]
                : nombre;
        }
    }
}
