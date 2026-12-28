using TheBuryProject.Models.Entities;
using TheBuryProject.Models.Enums;
using TheBuryProject.ViewModels;

namespace TheBuryProject.Services.Interfaces
{
    public interface IClienteService
    {
        Task<IEnumerable<Cliente>> GetAllAsync();
        Task<Cliente?> GetByIdAsync(int id);
        Task<Cliente> CreateAsync(Cliente cliente);
        /// <summary>Actualiza los datos del cliente. NO toca la configuración personalizada de crédito.</summary>
        Task<Cliente> UpdateAsync(Cliente cliente);

        /// <summary>
        /// Guarda solo la localidad y la provincia (corrección automática con la lista oficial), con control de versión. A
        /// diferencia de <see cref="UpdateAsync(Cliente)"/>, no cuenta como revisión de los datos: conserva
        /// <c>FechaUltimaActualizacionDatos</c> y el aviso periódico sigue igual.
        /// </summary>
        Task CorregirUbicacionAsync(Cliente cliente);

        /// <summary>
        /// Igual que <see cref="UpdateAsync(Cliente)"/> y, solo si <paramref name="actualizarConfiguracionCredito"/>, también
        /// guarda la configuración personalizada de crédito (perfil, tasa, gastos, cuotas máximas, montos). El llamador lo
        /// pide únicamente para usuarios con clientes.configurecredit: sin él, esas columnas ni siquiera entran en el UPDATE,
        /// así que no pueden revertir un cambio autorizado concurrente. La implementación por defecto delega en el
        /// método sin configuración (los dobles de prueba que no la necesitan no cambian).
        /// </summary>
        Task<Cliente> UpdateAsync(Cliente cliente, bool actualizarConfiguracionCredito) => UpdateAsync(cliente);
        Task<bool> DeleteAsync(int id);

        /// <summary>H-24: motivo por el que no se puede dar de baja al cliente (créditos vigentes / cuotas impagas); null si se puede.</summary>
        Task<string?> ObtenerMotivoBloqueoBajaAsync(int id);

        /// <summary>
        /// Activa o desactiva de una vez a los clientes indicados (los marcados del listado). Los dados de baja, los que no existen y los
        /// que ya estaban así no cuentan. Devuelve cuántos cambiaron. Desactivar no tiene otra regla que la del formulario de edición.
        /// </summary>
        Task<int> CambiarActividadAsync(IReadOnlyCollection<int> ids, bool activo) => throw new NotSupportedException();

        /// <summary>
        /// Condición frente al IVA con la que se preselecciona el alta: la condición por defecto de la empresa, si se puede
        /// traducir (DEC-12). Null si no hay o no coincide con ninguna: el usuario la elige.
        /// </summary>
        Task<CondicionIvaCliente?> ObtenerCondicionIvaPorDefectoAsync() => Task.FromResult<CondicionIvaCliente?>(null);
        Task<IEnumerable<Cliente>> SearchAsync(
            string? searchTerm = null,
            string? tipoDocumento = null,
            bool? soloActivos = null,
            bool? conCreditosActivos = null,
            decimal? puntajeMinimo = null,
            string? orderBy = null,
            string? orderDirection = null,
            string? nivelRiesgo = null);

        /// <summary>
        /// Igual que <see cref="SearchAsync"/> pero pagina a nivel de base de datos
        /// (Skip/Take + Count reales, no en memoria) — pensado para listados con
        /// potencialmente miles de clientes (Cliente/Index). Clampea automáticamente
        /// una página fuera de rango al último valor válido y devuelve la página
        /// efectivamente usada.
        /// </summary>
        Task<(List<Cliente> Items, int Total, int PageNumber)> SearchPagedAsync(
            string? searchTerm = null,
            string? tipoDocumento = null,
            bool? soloActivos = null,
            bool? conCreditosActivos = null,
            decimal? puntajeMinimo = null,
            string? nivelRiesgo = null,
            string? orderBy = null,
            string? orderDirection = null,
            int page = 1,
            int pageSize = 25);
        Task<bool> ExisteDocumentoAsync(string tipoDocumento, string numeroDocumento, int? excludeId = null);

        /// <summary>
        /// Posibles duplicados de cada cliente pedido (mismo número de persona sin el CUIL correcto en los dos). Solo marca: no
        /// bloquea. Las claves son los clientes que tienen alguno.
        /// </summary>
        Task<IReadOnlyDictionary<int, IReadOnlyList<Cliente>>> BuscarPosiblesDuplicadosAsync(IReadOnlyCollection<int> clienteIds);
        Task<Cliente?> GetByDocumentoAsync(string tipoDocumento, string numeroDocumento);
        Task ActualizarPuntajeRiesgoAsync(int clienteId, decimal nuevoPuntaje, string motivo);
        Task<bool> AsignarNivelCreditoManualAsync(
            int clienteId,
            int nivel,
            string motivo,
            string usuario);
        Task<bool> LimpiarNivelCreditoManualAsync(int clienteId, string motivo, string usuario);
        Task<List<ClientePuntajeHistorialItemViewModel>> GetHistorialPuntajeAsync(int clienteId, int top = 5);
    }
}
