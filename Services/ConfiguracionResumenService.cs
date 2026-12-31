using TheBuryProject.Models.Enums;
using TheBuryProject.Services.CalidadDatos;
using TheBuryProject.Services.Documentos;
using TheBuryProject.Services.Interfaces;

namespace TheBuryProject.Services
{
    /// <summary>
    /// Resumen de la página de inicio de Configuración. Solo lectura: cada dato sale del mismo chequeo que usa la venta o la pantalla
    /// de su sección (recargo general, plantilla del contrato, recargo por atraso del contrato, estado del dólar, precios de envíos
    /// y pendientes de Calidad de datos). Lo que no se pide no se consulta.
    /// </summary>
    public sealed class ConfiguracionResumenService : IConfiguracionResumenService
    {
        private readonly IConfiguracionPagoService _pagos;
        private readonly IContratoVentaCreditoService _contratos;
        private readonly IConfiguracionPunitorioService _atraso;
        private readonly IRelojComercial _reloj;
        private readonly IDolarCotizacionService _dolar;
        private readonly IServicioVentaPrecioService _servicios;
        private readonly CalidadDatosService _calidad;

        public ConfiguracionResumenService(
            IConfiguracionPagoService pagos,
            IContratoVentaCreditoService contratos,
            IConfiguracionPunitorioService atraso,
            IRelojComercial reloj,
            IDolarCotizacionService dolar,
            IServicioVentaPrecioService servicios,
            CalidadDatosService calidad)
        {
            _pagos = pagos;
            _contratos = contratos;
            _atraso = atraso;
            _reloj = reloj;
            _dolar = dolar;
            _servicios = servicios;
            _calidad = calidad;
        }

        public async Task<ResumenConfiguracion> ResumirAsync(ResumenConfiguracionPedido pedido, CancellationToken cancellationToken = default)
        {
            bool? faltaRecargo = null, faltaPlantilla = null, faltaAtraso = null;
            if (pedido.CreditoPersonal)
            {
                faltaRecargo = await _pagos.ObtenerTasaInteresMensualCreditoPersonalAsync() is null;
                faltaPlantilla = !await _contratos.ExistePlantillaActivaAsync();
                // La misma condición con la que el contrato rechaza la generación (InteresMoraContractual.ErrorNoDisponible).
                faltaAtraso = !InteresMoraContractual.Desde(await _atraso.ObtenerVigenteAsync(_reloj.HoyComercial, cancellationToken)).Disponible;
            }

            var dolar = pedido.Dolar ? await _dolar.ObtenerEstadoAsync(cancellationToken) : null;

            int? sinPrecio = null;
            if (pedido.Servicios)
                sinPrecio = (await _servicios.ListarAsync()).Count(s => s.Activo && s.Precio == 0m);

            int? pendientes = null;
            if (pedido.CalidadDatos)
            {
                pendientes = 0;
                foreach (var entidad in Enum.GetValues<EntidadMaestra>())
                    pendientes += await _calidad.ContarAbiertosAsync(entidad, cancellationToken);
            }

            return new ResumenConfiguracion(faltaRecargo, faltaPlantilla, faltaAtraso, dolar, sinPrecio, pendientes);
        }
    }
}
