using System.Text;

namespace TheBuryProject.Helpers;

/// <summary>
/// Textos de la pestaña «Auditoría» de Seguridad. Los eventos guardan códigos de distintas épocas («LoginFallido», «correct»,
/// «calidaddatos», «fijar-precio»…); acá se traducen a lo que dice el menú del ERP, sin tocar lo guardado (los filtros siguen
/// buscando por el código). También da los nombres del registro automático de acciones (<see cref="Filters.RegistroAccionesFilter"/>).
/// </summary>
public static class RotulosAuditoria
{
    /// <summary>Nombre que guarda el evento cuando no hay una persona con sesión (proceso automático o intento de entrada).</summary>
    public const string UsuarioSistema = "Sistema";

    public const string TextoAutomatico = "Automático";
    public const string TextoSinSesion = "Sin sesión";

    // ── Módulos ────────────────────────────────────────────────────────────────────────────────────────────────────────

    private static readonly Dictionary<string, string> Modulos = new(StringComparer.OrdinalIgnoreCase)
    {
        ["seguridad"] = "Seguridad",
        ["clientes"] = "Clientes",
        ["calidaddatos"] = "Calidad de datos",
        ["precios"] = "Precios",
        ["documentos"] = "Documentos",
        ["caja"] = "Cajas",
        ["configuracion"] = "Configuración",
        ["ventas"] = "Ventas",
        ["mora"] = "Cobranza y mora",
        ["devoluciones"] = "Devoluciones",
        ["cuentasporpagar"] = "Cuentas por pagar",
        ["notascredito"] = "Notas de crédito",
        ["notificaciones"] = "Notificaciones",
        ["compras"] = "Órdenes de compra",
        ["ordenescompra"] = "Órdenes de compra",
        ["tesoreria"] = "Tesorería",
        ["moneda"] = "Dólar",
        ["creditos"] = "Créditos",
        ["mercadolibre"] = "Mercado Libre",
        ["movimientos"] = "Inventario",
        ["productos"] = "Inventario",
        ["proveedores"] = "Proveedores",
        ["categorias"] = "Inventario",
        ["marcas"] = "Inventario",
        ["cotizaciones"] = "Cotizaciones",
        ["tickets"] = "Tickets",
        ["reportes"] = "Reportes",
    };

    /// <summary>Módulo de cada controlador, con el nombre del menú (lo guarda el registro automático).</summary>
    private static readonly Dictionary<string, string> ModuloPorControlador = new(StringComparer.OrdinalIgnoreCase)
    {
        ["AlertaStock"] = "Inventario",
        ["Caja"] = "Cajas",
        ["CajaDolares"] = "Cajas",
        ["CalidadDatos"] = "Calidad de datos",
        ["CambiosPrecios"] = "Precios",
        ["Catalogo"] = "Inventario",
        ["Categoria"] = "Inventario",
        ["Cliente"] = "Clientes",
        ["ClienteDatosContractuales"] = "Clientes",
        ["ClienteReferencia"] = "Clientes",
        ["ConfiguracionCliente"] = "Configuración",
        ["ConfiguracionContratoCredito"] = "Configuración",
        ["ConfiguracionMoneda"] = "Dólar",
        ["ConfiguracionPago"] = "Configuración",
        ["ConfiguracionRentabilidad"] = "Configuración",
        ["ContratoVentaCredito"] = "Créditos",
        ["ConversionMoneda"] = "Dólar",
        ["Cotizacion"] = "Cotizaciones",
        ["CotizacionApi"] = "Cotizaciones",
        ["Credito"] = "Créditos",
        ["CuentaPorPagar"] = "Cuentas por pagar",
        ["Devolucion"] = "Devoluciones",
        ["Diagnostico"] = "Diagnóstico",
        ["DiferenciasCambio"] = "Dólar",
        ["Documento"] = "Documentos",
        ["DocumentoCliente"] = "Clientes",
        ["DocumentosConfig"] = "Documentos",
        ["ListaPrecio"] = "Precios",
        ["Mantenimiento"] = "Configuración",
        ["Marca"] = "Inventario",
        ["MercadoLibre"] = "Mercado Libre",
        ["Mora"] = "Cobranza y mora",
        ["MovimientoStock"] = "Inventario",
        ["Notificacion"] = "Notificaciones",
        ["OrdenCompra"] = "Órdenes de compra",
        ["Planillas"] = "Planillas",
        ["PlantillaContratoCredito"] = "Créditos",
        ["PreciosDolares"] = "Dólar",
        ["PrefijosNumeracion"] = "Configuración",
        ["Producto"] = "Inventario",
        ["Proveedor"] = "Proveedores",
        ["Reporte"] = "Reportes",
        ["Seguridad"] = "Seguridad",
        ["ServiciosVenta"] = "Configuración",
        ["Tesoreria"] = "Tesorería",
        ["Ticket"] = "Tickets",
        ["TicketApi"] = "Tickets",
        ["Usuarios"] = "Seguridad",
        ["VencimientoCreditos"] = "Configuración", // pantalla de Configuración (permiso configuracion); su evento propio va en ese módulo
        ["Venta"] = "Ventas",
        ["VentaApi"] = "Ventas",
        ["VentaCostoServicios"] = "Ventas",
    };

    /// <summary>Qué se tocó, en singular, para la columna «Entidad» del registro automático.</summary>
    private static readonly Dictionary<string, string> EntidadPorControlador = new(StringComparer.OrdinalIgnoreCase)
    {
        ["AlertaStock"] = "Alerta de stock",
        ["Caja"] = "Caja",
        ["CajaDolares"] = "Caja en dólares",
        ["CalidadDatos"] = "Calidad de datos",
        ["CambiosPrecios"] = "Cambio de precios",
        ["Catalogo"] = "Producto",
        ["Categoria"] = "Categoría",
        ["Cliente"] = "Cliente",
        ["ClienteDatosContractuales"] = "Cliente",
        ["ClienteReferencia"] = "Referencia del cliente",
        ["ConfiguracionCliente"] = "Configuración de clientes",
        ["ConfiguracionContratoCredito"] = "Configuración del contrato",
        ["ConfiguracionMoneda"] = "Configuración del dólar",
        ["ConfiguracionPago"] = "Configuración de pagos",
        ["ConfiguracionRentabilidad"] = "Configuración de rentabilidad",
        ["ContratoVentaCredito"] = "Contrato del crédito",
        ["ConversionMoneda"] = "Conversión al dólar",
        ["Cotizacion"] = "Cotización",
        ["CotizacionApi"] = "Cotización",
        ["Credito"] = "Crédito",
        ["CuentaPorPagar"] = "Cuenta por pagar",
        ["Devolucion"] = "Devolución",
        ["Diagnostico"] = "Diagnóstico",
        ["DiferenciasCambio"] = "Diferencia de cambio",
        ["Documento"] = "Documento",
        ["DocumentoCliente"] = "Documento del cliente",
        ["DocumentosConfig"] = "Configuración de documentos",
        ["ListaPrecio"] = "Lista de precios",
        ["Mantenimiento"] = "Mantenimiento",
        ["Marca"] = "Marca",
        ["MercadoLibre"] = "Mercado Libre",
        ["Mora"] = "Cobranza",
        ["MovimientoStock"] = "Movimiento de stock",
        ["Notificacion"] = "Notificación",
        ["OrdenCompra"] = "Orden de compra",
        ["Planillas"] = "Planilla",
        ["PlantillaContratoCredito"] = "Plantilla de contrato",
        ["PreciosDolares"] = "Precio en dólares",
        ["PrefijosNumeracion"] = "Numeración",
        ["Producto"] = "Producto",
        ["Proveedor"] = "Proveedor",
        ["Reporte"] = "Reporte",
        ["Seguridad"] = "Rol",
        ["ServiciosVenta"] = "Servicios de venta",
        ["Tesoreria"] = "Origen de fondos",
        ["Ticket"] = "Ticket",
        ["TicketApi"] = "Ticket",
        ["Usuarios"] = "Usuario",
        ["VencimientoCreditos"] = "Vencimiento de créditos",
        ["Venta"] = "Venta",
        ["VentaApi"] = "Venta",
        ["VentaCostoServicios"] = "Costo de servicios",
    };

    public static string Modulo(string? codigo)
    {
        if (string.IsNullOrWhiteSpace(codigo))
            return string.Empty;
        return Modulos.TryGetValue(codigo.Trim(), out var texto) ? texto : Humanizar(codigo);
    }

    public static string ModuloDeControlador(string controlador)
        => ModuloPorControlador.TryGetValue(controlador, out var texto) ? texto : Humanizar(controlador);

    /// <summary>
    /// Acciones que guardan la configuración de otro módulo desde su propia pantalla: el servicio deja el evento (con el valor de
    /// antes y el de después) en el módulo de esa configuración, y el registro automático no tiene que sumar uno propio.
    /// </summary>
    private static readonly Dictionary<string, string> ModuloDelEventoPropio = new(StringComparer.OrdinalIgnoreCase)
    {
        // Los límites por puntaje son de Configuración › Crédito personal; Clientes también los guarda (B-6).
        ["Cliente.LimitesPorPuntajeGuardar"] = "Configuración",
    };

    /// <summary>El otro módulo en el que esa acción deja su evento propio, o null si lo deja en el de su controlador.</summary>
    public static string? ModuloDelEventoPropioDe(string controlador, string accion)
        => ModuloDelEventoPropio.TryGetValue($"{controlador}.{accion}", out var modulo) ? modulo : null;

    public static string EntidadDeControlador(string controlador)
        => EntidadPorControlador.TryGetValue(controlador, out var texto) ? texto : Humanizar(controlador);

    /// <summary>Si el controlador tiene módulo y entidad propios (un controlador nuevo tiene que sumarse a las dos listas).</summary>
    internal static bool TieneNombres(string controlador)
        => ModuloPorControlador.ContainsKey(controlador) && EntidadPorControlador.ContainsKey(controlador);

    // ── Acciones ───────────────────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>Acciones de entrada al sistema: las registra la pantalla de ingreso, antes de que haya una sesión.</summary>
    private static readonly HashSet<string> AccionesDeIngreso = new(StringComparer.OrdinalIgnoreCase)
    {
        "LoginFallido", "Bloqueo", "IngresoConBloqueoAdministrativo", "Login2FANoDisponible",
    };

    /// <summary>Códigos guardados por los eventos explícitos de los módulos (de cualquier época).</summary>
    private static readonly Dictionary<string, string> Acciones = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Login"] = "Entrar al sistema",
        ["Logout"] = "Salir del sistema",
        ["AceptarTerminos"] = "Aceptar los términos",
        ["DesafiarTerminos"] = "Entrar sin aceptar los términos",
        ["EditarPerfil"] = "Modificar su perfil",
        ["LoginFallido"] = "Contraseña incorrecta",
        ["Bloqueo"] = "Cuenta bloqueada por intentos",
        ["IngresoConBloqueoAdministrativo"] = "Intento de entrar bloqueado",
        ["Login2FANoDisponible"] = "Entrada rechazada (2FA)",
        ["Denegado"] = "Acción denegada",
        ["Revertido"] = "Acción masiva revertida",
        ["Reset Password"] = "Cambiar contraseña",
        ["Permisos"] = "Cambiar permisos",
        ["correct"] = "Corregir datos",
        ["importar"] = "Importar planilla",
        ["export"] = "Exportar",
        ["delete"] = "Dar de baja",
        ["crear-lista"] = "Crear lista",
        ["editar-lista"] = "Modificar lista",
        ["baja-lista"] = "Dar de baja la lista",
        ["fijar-precio"] = "Fijar precio",
        ["linkfiscal"] = "Vincular comprobante fiscal",
        ["vincular_nc_fiscal_externa_rechazado"] = "Vínculo fiscal rechazado",
        ["VistaPreviaConDatosReales"] = "Vista previa con datos reales",
        ["VistaPreviaPdfConDatosReales"] = "Vista previa en PDF con datos reales",
        ["PlanPagoGlobal"] = "Plan de pago",
        ["MedioPagoGlobal"] = "Medio de pago",
        ["otorgardolarizado"] = "Crédito en dólares",
        ["ActivarModoReal"] = "Pasar a modo real",
        ["ActivarModoRealRechazado"] = "Paso a modo real rechazado",
        ["VolverASimulacion"] = "Volver a simulación",
        ["VencimientoSinActividad"] = "Vencimiento sin actividad",
        ["VencimientoSinActividadCorrida"] = "Revisión de vencimientos",
        ["PlazoVencimientoCreditoSinConfirmar"] = "Plazo de créditos sin confirmar",
        ["ReferenciasMinimasCredito"] = "Referencias mínimas para crédito",
        ["DescarteCobroDolares"] = "Descartar cobro en dólares",
        ["TrasladoDolaresEnvio"] = "Enviar dólares",
        ["TrasladoDolaresRecepcion"] = "Recibir dólares",
        ["TrasladoDolaresAnulacion"] = "Anular traslado de dólares",
        ["ComprobanteDiferenciaCambio"] = "Vincular diferencia de cambio",
        ["ComprobanteDiferenciaCambioQuitado"] = "Quitar diferencia de cambio",
        ["HabilitacionCreditosDolares"] = "Créditos en dólares",
        ["HabilitacionPlanDolares"] = "Plan en dólares",
        ["CondicionesPlanDolares"] = "Condiciones del plan en dólares",
        ["VueltoMaximoDolares"] = "Vuelto máximo en dólares",
        ["CargaManualDolar"] = "Cargar el dólar a mano",
        ["QuitarCargaManualDolar"] = "Quitar el dólar cargado a mano",
        ["ConfirmarVariacionDolar"] = "Confirmar variación del dólar",
        ["ConfigurarCotizaciones"] = "Configurar cotizaciones",
        ["PrecioServicioUsd"] = "Precio de servicio en dólares",
        ["ModoRevaluacion"] = "Modo de revaluación",
        ["RecuperacionConversion"] = "Recuperar conversión",
        ["CancelarPorInvalidacionContrato"] = "Cancelar por contrato inválido",
        // B-6 (R10): cambios de configuración con el valor de antes y el de después.
        ["TarjetaPagoGlobal"] = "Tarjeta",
        ["RecargoGeneralCreditoPersonal"] = "Recargo general y gastos",
        ["PerfilCreditoPersonal"] = "Perfil de crédito personal",
        ["PlanCreditoPersonal"] = "Plan de crédito personal",
        ["CuotasSinRecargoCreditoPersonal"] = "Cuotas sin recargo",
        ["MontosPorPuntajeCredito"] = "Montos por puntaje",
        ["LimitesPorPuntajeCredito"] = "Límites de crédito por puntaje",
        ["SemaforoFinanciero"] = "Colores de la cuota al simular",
        ["UmbralesPuntajeCredito"] = "Umbrales de puntaje",
        ["PreciosServiciosVenta"] = "Precios de servicios",
        ["MargenesRentabilidad"] = "Márgenes de rentabilidad",
        ["PrefijosNumeracion"] = "Prefijos de numeración",
        ["AvisoDatosCliente"] = "Aviso de datos desactualizados",
        ["ConfiguracionMora"] = "Configuración de mora",
    };

    /// <summary>Verbos de los nombres de acción en inglés (rutas viejas) y abreviaturas, en el registro automático.</summary>
    private static readonly Dictionary<string, string> AccionesDeEndpoint = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Create"] = "Crear",
        ["CreateAjax"] = "Crear",
        ["QuickCreate"] = "Crear",
        ["Edit"] = "Modificar",
        ["EditAjax"] = "Modificar",
        ["Editar"] = "Modificar",
        ["Actualizar"] = "Modificar",
        ["Delete"] = "Eliminar",
        ["Upload"] = "Subir",
        ["Index"] = "Guardar la configuración",
        ["Guardar"] = "Guardar",
        ["BulkAction"] = "Acción masiva",
        ["ToggleDestacado"] = "Marcar o quitar destacado",
        ["ToggleRolActivo"] = "Activar o desactivar el rol",
        ["ToggleActiva"] = "Activar o desactivar",
        ["CopyPermisosRol"] = "Copiar permisos del rol",
        ["CreateRol"] = "Crear rol",
        ["EditRol"] = "Modificar rol",
        ["DeleteRol"] = "Eliminar rol",
        ["DuplicateRol"] = "Duplicar rol",
        ["SavePermisosRol"] = "Guardar permisos del rol",
        ["EditUsuario"] = "Modificar usuario",
        ["AplicarConfirmed"] = "Aplicar",
        ["RevertirConfirmed"] = "Revertir",
        ["RevertirPost"] = "Revertir",
        ["RevertirApi"] = "Revertir",
        ["RevertirCambioPrecioApi"] = "Revertir cambio de precio",
        ["CrearRMA"] = "Crear RMA",
        ["CambiarActividadMarcados"] = "Activar o desactivar los marcados",
        ["LimitesPorPuntajeGuardar"] = "Guardar límites por puntaje",
        ["ActualizarBcra"] = "Actualizar BCRA",
        ["ForcePasswordReset"] = "Forzar cambio de contraseña",
        ["ResetPassword"] = "Cambiar contraseña",
        ["RefreshPermisos"] = "Actualizar permisos",
        ["CrearUsuarioPrueba"] = "Crear usuario de prueba",
        ["RecalcularScoringGlobal"] = "Recalcular puntajes",
        ["EliminarNotificacion"] = "Eliminar",
        ["ConfirmarEmail"] = "Confirmar email",
        ["GuardarConfiguracionExpandida"] = "Guardar la configuración",
        ["EjecutarJob"] = "Ejecutar proceso",
        ["MarcarLeida"] = "Marcar como leída",
    };

    /// <summary>Acentos de las palabras que aparecen en los nombres de acción, para que el texto armado se lea bien.</summary>
    private static readonly Dictionary<string, string> Acentos = new(StringComparer.OrdinalIgnoreCase)
    {
        ["accion"] = "acción", ["anulacion"] = "anulación", ["aplicacion"] = "aplicación", ["categoria"] = "categoría",
        ["catalogo"] = "catálogo", ["comision"] = "comisión", ["configuracion"] = "configuración", ["conversion"] = "conversión",
        ["cotizacion"] = "cotización", ["credito"] = "crédito", ["creditos"] = "créditos", ["descripcion"] = "descripción",
        ["devolucion"] = "devolución", ["dolar"] = "dólar", ["dolares"] = "dólares", ["envio"] = "envío",
        ["imputacion"] = "imputación", ["limite"] = "límite", ["limites"] = "límites", ["liquidacion"] = "liquidación",
        ["minimas"] = "mínimas", ["numeracion"] = "numeración", ["operacion"] = "operación", ["promocion"] = "promoción",
        ["publicacion"] = "publicación", ["recepcion"] = "recepción", ["reparacion"] = "reparación", ["resolucion"] = "resolución",
        ["revaluacion"] = "revaluación", ["simulacion"] = "simulación", ["trazabilidad"] = "trazabilidad", ["unica"] = "única",
        ["variacion"] = "variación", ["rapido"] = "rápido", ["multiple"] = "múltiple", ["conexion"] = "conexión",
        ["confirmacion"] = "confirmación", ["ordenes"] = "órdenes", ["leida"] = "leída", ["leidas"] = "leídas", ["garantia"] = "garantía", ["version"] = "versión", ["vinculo"] = "vínculo", ["imagenes"] = "imágenes",
        ["categorias"] = "categorías", ["fisicas"] = "físicas", ["masivas"] = "masivas", ["electronica"] = "electrónica",
    };

    public static string Accion(string? codigo)
    {
        if (string.IsNullOrWhiteSpace(codigo))
            return string.Empty;
        var limpio = codigo.Trim();
        return Acciones.TryGetValue(limpio, out var texto) ? texto : Humanizar(limpio);
    }

    /// <summary>Acciones cuyo nombre armado se leería al revés («BorradorCrear») o con palabras sueltas: «Controlador.Acción».</summary>
    private static readonly Dictionary<string, string> AccionesPropias = new(StringComparer.OrdinalIgnoreCase)
    {
        // Las que suelen solo mostrar o calcular: si alguna vez escriben, quedan con su nombre.
        ["CotizacionApi.ConversionPreview"] = "Calcular conversión",
        ["Credito.PreviewPagoMultiple"] = "Calcular pago de varias cuotas",
        ["Diagnostico.TestLogin"] = "Probar la entrada",
        ["DocumentosConfig.PlantillaPreview"] = "Ver plantilla de muestra",
        ["DocumentosConfig.PlantillaPreviewPdf"] = "Ver plantilla de muestra en PDF",
        ["MercadoLibre.OrdenSimularClaim"] = "Simular reclamo de la orden",
        ["MercadoLibre.SyncPreview"] = "Ver qué se sincronizaría",
        ["CambiosPrecios.AplicarRapido"] = "Aplicar cambio rápido",
        ["Catalogo.AplicarCambioPrecioDirecto"] = "Aplicar cambio de precio",
        ["Catalogo.AplicarCambioPrecios"] = "Aplicar cambio de precios",
        ["Catalogo.RevertirCambioPrecio"] = "Revertir cambio de precio",
        ["Cliente.AsignarLimiteCredito"] = "Asignar límite de crédito",
        ["Cliente.AsignarNivelCreditoManual"] = "Asignar nivel de crédito a mano",
        ["Cliente.LimpiarNivelCreditoManual"] = "Quitar nivel de crédito a mano",
        ["Cliente.RemoverGarante"] = "Quitar garante",
        ["ClienteReferencia.Baja"] = "Dar de baja",
        ["ListaPrecio.Baja"] = "Dar de baja",
        ["ConfiguracionMoneda.CargarManual"] = "Cargar el dólar a mano",
        ["ConfiguracionMoneda.FinalizarManual"] = "Terminar la carga a mano",
        ["ConfiguracionMoneda.ConfirmarRechazada"] = "Confirmar cotización rechazada",
        ["ConfiguracionMoneda.GuardarVueltoDolares"] = "Guardar vuelto en dólares",
        ["ConfiguracionPago.CambiarEstadoPlanGlobal"] = "Activar o desactivar plan de pago",
        ["ConfiguracionPago.CambiarEstadoTarjetaGlobal"] = "Activar o desactivar tarjeta",
        ["ConfiguracionPago.CrearMedioPagoGlobal"] = "Crear medio de pago",
        ["ConfiguracionPago.CrearPlanGlobal"] = "Crear plan de pago",
        ["ConfiguracionPago.CrearTarjetaGlobal"] = "Crear tarjeta",
        ["ConfiguracionPago.CrearVersionPunitorio"] = "Crear versión del punitorio",
        ["ConfiguracionPago.AgregarPerfilCreditoPersonal"] = "Agregar perfil de crédito personal",
        ["ConfiguracionPago.AgregarPlanCreditoPersonal"] = "Agregar plan de crédito personal",
        ["ConfiguracionPago.CreditoPersonal"] = "Guardar crédito personal",
        ["ConfiguracionPago.CreditosDolaresCondiciones"] = "Condiciones de créditos en dólares",
        ["ConfiguracionPago.CreditosDolaresGlobal"] = "Créditos en dólares",
        ["ConfiguracionPago.CreditosDolaresPlan"] = "Plan de créditos en dólares",
        ["ConfiguracionPago.EditarCuotasTarjeta"] = "Cambiar las cuotas de una tarjeta",
        ["ConfiguracionPago.EditarMedioPagoGlobal"] = "Modificar medio de pago",
        ["ConfiguracionPago.EditarPlanGlobal"] = "Modificar plan de pago",
        ["ConfiguracionPago.EditarTarjetaGlobal"] = "Modificar tarjeta",
        ["ConfiguracionPago.EliminarMedioPagoGlobal"] = "Eliminar medio de pago",
        ["CotizacionApi.Convertir"] = "Convertir en venta",
        ["CotizacionApi.VencerExpiradas"] = "Vencer cotizaciones expiradas",
        ["Credito.AnularPunitorioCuota"] = "Anular punitorio de cuota",
        ["Credito.AplicarPunitorioCuota"] = "Aplicar punitorio a cuota",
        ["Credito.RegistrarPagoMultiple"] = "Pagar varias cuotas",
        ["CuentaPorPagar.AnularAplicacionAnticipo"] = "Anular aplicación de anticipo",
        ["CuentaPorPagar.AnularImputacionNotaCredito"] = "Anular imputación de nota de crédito",
        ["CuentaPorPagar.ImputarNotaCredito"] = "Imputar nota de crédito",
        ["Devolucion.VincularNcFiscal"] = "Vincular nota de crédito fiscal",
        ["DocumentoCliente.RechazarBatch"] = "Rechazar varios",
        ["DocumentoCliente.VerificarBatch"] = "Verificar varios",
        ["DocumentosConfig.Empresa"] = "Guardar datos de la empresa",
        ["DocumentosConfig.PaqueteEdit"] = "Modificar paquete",
        ["DocumentosConfig.PlantillaActivar"] = "Activar o desactivar plantilla",
        ["DocumentosConfig.PlantillaEdit"] = "Modificar plantilla",
        ["DocumentosConfig.PlantillaRestaurar"] = "Restaurar plantilla",
        ["DocumentosConfig.ReglaActivar"] = "Activar o desactivar regla",
        ["DocumentosConfig.ReglaEdit"] = "Modificar regla",
        ["DocumentosConfig.ReglaEliminar"] = "Eliminar regla",
        ["DocumentosConfig.TipoEdit"] = "Modificar tipo de documento",
        ["MercadoLibre.AumentoAplicar"] = "Aplicar aumento",
        ["MercadoLibre.AumentoCancelar"] = "Cancelar aumento",
        ["MercadoLibre.AumentoRevertir"] = "Revertir aumento",
        ["MercadoLibre.BorradorActualizar"] = "Modificar borrador",
        ["MercadoLibre.BorradorCrear"] = "Crear borrador",
        ["MercadoLibre.BorradorDescartar"] = "Descartar borrador",
        ["MercadoLibre.BorradorPublicar"] = "Publicar borrador",
        ["MercadoLibre.BorradorSubirImagen"] = "Subir imagen al borrador",
        ["MercadoLibre.Configuracion"] = "Guardar la configuración",
        ["MercadoLibre.ImportarListings"] = "Importar publicaciones",
        ["MercadoLibre.ListingCambiarEstado"] = "Cambiar estado de la publicación",
        ["MercadoLibre.ListingCrearProducto"] = "Crear producto desde la publicación",
        ["MercadoLibre.ListingEditar"] = "Modificar publicación",
        ["MercadoLibre.ListingEditarCategoria"] = "Cambiar categoría de la publicación",
        ["MercadoLibre.ListingEditarDescripcion"] = "Cambiar descripción de la publicación",
        ["MercadoLibre.ListingEditarImagenes"] = "Cambiar imágenes de la publicación",
        ["MercadoLibre.ListingOrigenStock"] = "Cambiar origen del stock",
        ["MercadoLibre.ListingSubirImagen"] = "Subir imagen a la publicación",
        ["MercadoLibre.ListingVariacionVinculo"] = "Vincular variación",
        ["MercadoLibre.MensajeResponder"] = "Responder mensaje",
        ["MercadoLibre.OrdenActualizarEnvio"] = "Actualizar envío de la orden",
        ["MercadoLibre.OrdenAsignarUnidades"] = "Asignar unidades a la orden",
        ["MercadoLibre.OrdenCrearVenta"] = "Crear venta desde la orden",
        ["MercadoLibre.OrdenDevolucion"] = "Decidir devolución",
        ["MercadoLibre.OrdenesImportarRecientes"] = "Importar órdenes recientes",
        ["MercadoLibre.OrdenGenerarOperativaSimulada"] = "Generar orden simulada",
        ["MercadoLibre.OrdenGenerarSimulada"] = "Generar orden simulada",
        ["MercadoLibre.OrdenIgnorar"] = "Ignorar orden",
        ["MercadoLibre.OrdenLiquidar"] = "Registrar liquidación",
        ["MercadoLibre.OrdenResolverClaim"] = "Resolver reclamo",
        ["MercadoLibre.PreguntaResponder"] = "Responder pregunta",
        ["MercadoLibre.SyncAplicar"] = "Aplicar sincronización",
        ["Mora.CambiarEstadoAcuerdo"] = "Cambiar estado del acuerdo",
        ["Mora.RegistrarPagoAcuerdo"] = "Registrar pago del acuerdo",
        ["Planillas.Subir"] = "Subir planilla",
        ["Planillas.SubirLista"] = "Subir planilla de lista",
        ["Planillas.SubirPrecios"] = "Subir planilla de precios",
        ["Planillas.SubirStock"] = "Subir planilla de stock",
        ["PreciosDolares.GuardarPrecioLista"] = "Guardar precio de lista",
        ["PreciosDolares.GuardarProducto"] = "Guardar precio del producto",
        ["PreciosDolares.GuardarServicio"] = "Guardar precio del servicio",
        ["Producto.ActualizarComisionVendedor"] = "Cambiar comisión del vendedor",
        ["Producto.AgregarUnidadesFisicasInline"] = "Agregar unidades físicas",
        ["Producto.AjustarStockAgregadoAUnidadesFisicas"] = "Pasar stock a unidades físicas",
        ["Producto.AjustarStockAgregadoHaciaAbajo"] = "Bajar stock",
        ["Producto.ConciliarStockUnidades"] = "Conciliar stock con unidades",
        ["Producto.CrearUnidadesMasivas"] = "Crear varias unidades",
        ["Producto.DarUnidadBaja"] = "Dar de baja una unidad",
        ["Producto.FinalizarReparacionUnidad"] = "Terminar reparación de unidad",
        ["TicketApi.AgregarChecklistItem"] = "Agregar tarea",
        ["TicketApi.EliminarChecklistItem"] = "Eliminar tarea",
        ["TicketApi.MarcarChecklistItem"] = "Marcar tarea",
        ["Usuarios.CambiarPassword"] = "Cambiar contraseña",
        ["Venta.CambiarEstadoEnvio"] = "Cambiar estado del envío",
        ["Venta.Confirmacion"] = "Confirmar",
    };

    /// <summary>Nombre de la acción de un endpoint (registro automático): «Marca.CreateAjax» → «Crear», «Cliente.AsignarGarante» → «Asignar garante».</summary>
    public static string AccionDeEndpoint(string controlador, string accion)
    {
        if (AccionesPropias.TryGetValue($"{controlador}.{accion}", out var propia))
            return propia;
        return AccionesDeEndpoint.TryGetValue(accion, out var texto) ? texto : Humanizar(accion);
    }

    public static bool EsAccionDeIngreso(string? accion) => accion != null && AccionesDeIngreso.Contains(accion.Trim());

    /// <summary>
    /// Quién lo hizo. «Sistema» es lo que queda cuando no hay sesión: en la entrada al sistema es alguien que todavía no entró
    /// («Sin sesión»); en el resto, un proceso que corre solo («Automático»).
    /// </summary>
    public static string Usuario(string? nombre, string? accion)
    {
        if (!string.IsNullOrWhiteSpace(nombre) && !string.Equals(nombre, UsuarioSistema, StringComparison.OrdinalIgnoreCase))
            return nombre;
        return EsAccionDeIngreso(accion) ? TextoSinSesion : TextoAutomatico;
    }

    /// <summary>Texto de «Sistema» en el filtro «Usuario»: abarca los procesos automáticos y los intentos de entrada.</summary>
    public static string UsuarioFiltro(string? nombre)
        => string.Equals(nombre, UsuarioSistema, StringComparison.OrdinalIgnoreCase) ? "Automático o sin sesión" : nombre ?? string.Empty;

    // ── Entidad ────────────────────────────────────────────────────────────────────────────────────────────────────────

    private const string PrefijoUsuario = "Usuario:";

    /// <summary>Nombres de las entidades que los módulos guardan como código («DocumentoGenerado», «MovimientoCaja:12»).</summary>
    private static readonly Dictionary<string, string> Entidades = new(StringComparer.OrdinalIgnoreCase)
    {
        ["AcuerdoPago"] = "Acuerdo de pago",
        ["AlertaCobranza"] = "Alerta de cobranza",
        ["AperturaCaja"] = "Turno de caja",
        ["CobroDolaresPendiente"] = "Cobro en dólares",
        ["ComprobanteDiferenciaCambio"] = "Diferencia de cambio",
        ["ConfiguracionCredito"] = "Configuración de crédito",
        ["ConfiguracionActualizacionDatosCliente"] = "Configuración de clientes",
        ["ConfiguracionCreditoPersonalCuota"] = "Plan de crédito personal",
        ["ConfiguracionMoneda"] = "Configuración del dólar",
        ["ConfiguracionMora"] = "Configuración de mora",
        ["ConfiguracionPago"] = "Medio de pago",
        ["ConfiguracionPagoPlan"] = "Plan de pago",
        ["ConfiguracionRentabilidad"] = "Configuración de rentabilidad",
        ["ConfiguracionTarjeta"] = "Tarjeta",
        ["Credito"] = "Crédito",
        ["Devolucion"] = "Devolución",
        ["DocumentoCliente"] = "Documento del cliente",
        ["DocumentoGenerado"] = "Documento",
        ["EmpresaConfiguracion"] = "Datos de la empresa",
        ["ListaPrecio"] = "Lista de precios",
        ["MercadoLibreConfiguracion"] = "Configuración de Mercado Libre",
        ["MovimientoCaja"] = "Movimiento de caja",
        ["NotaCredito"] = "Nota de crédito",
        ["Notificacion"] = "Notificación",
        ["OrdenCompra"] = "Orden de compra",
        ["OrigenFondos"] = "Origen de fondos",
        ["PerfilCredito"] = "Perfil de crédito",
        ["PlantillaDocumento"] = "Plantilla de documento",
        ["ProductoPrecioLista"] = "Precio de lista",
        ["ReglaDocumento"] = "Regla de documentos",
        ["TipoDocumento"] = "Tipo de documento",
        ["TrasladoDolares"] = "Traslado de dólares",
        ["VencimientoCreditos"] = "Vencimiento de créditos",
    };

    /// <summary>El id interno de «Usuario:&lt;id&gt;» (entrada y salida del sistema), o null si la entidad es otra cosa.</summary>
    public static string? IdUsuarioDeEntidad(string? entidad)
    {
        if (entidad == null || !entidad.StartsWith(PrefijoUsuario, StringComparison.Ordinal))
            return null;
        var id = entidad[PrefijoUsuario.Length..].Trim();
        return id.Length == 0 || id == "desconocido" ? null : id;
    }

    /// <summary>
    /// «Usuario:&lt;id&gt;» → «Usuario «nombre»»; «MovimientoCaja:12» → «Movimiento de caja 12»; «DocumentoGenerado» → «Documento».
    /// Lo que ya es un texto («Usuario "ana"», «Precios y costos») queda igual.
    /// </summary>
    public static string Entidad(string? entidad, IReadOnlyDictionary<string, string> nombresDeUsuario)
    {
        if (string.IsNullOrWhiteSpace(entidad))
            return string.Empty;
        var texto = entidad.Trim();

        if (texto.StartsWith(PrefijoUsuario, StringComparison.Ordinal))
        {
            var id = texto[PrefijoUsuario.Length..].Trim();
            if (id == "desconocido")
                return "Usuario que no existe";
            return nombresDeUsuario.TryGetValue(id, out var nombre) ? $"Usuario «{nombre}»" : "Usuario borrado";
        }

        // Solo los códigos: una palabra en PascalCase, con «:id» opcional. Un texto con espacios o comillas ya se lee bien.
        var dosPuntos = texto.IndexOf(':');
        var codigo = dosPuntos < 0 ? texto : texto[..dosPuntos];
        if (codigo.Length == 0 || !codigo.All(char.IsLetter) || !char.IsUpper(codigo[0]))
            return texto;
        var nombreEntidad = Entidades.TryGetValue(codigo, out var conocido) ? conocido : Humanizar(codigo);
        return dosPuntos < 0 ? nombreEntidad : $"{nombreEntidad} {texto[(dosPuntos + 1)..].Trim()}";
    }

    /// <summary>«LoginFallido» → «Login fallido»; «fijar-precio» → «Fijar precio»; «AsignarLimiteCredito» → «Asignar límite crédito».</summary>
    public static string Humanizar(string codigo)
    {
        if (string.IsNullOrWhiteSpace(codigo))
            return string.Empty;

        var palabras = new List<string>();
        var actual = new StringBuilder();
        var texto = codigo.Trim();
        for (var i = 0; i < texto.Length; i++)
        {
            var c = texto[i];
            if (c is '-' or '_' or ' ' or '.' or ':')
            {
                Cortar();
                continue;
            }
            // Corte en cada mayúscula que empieza palabra («AsignarGarante»), sin partir siglas («CrearRMA», «ActualizarBcra»).
            if (char.IsUpper(c) && actual.Length > 0
                && (!char.IsUpper(texto[i - 1]) || (i + 1 < texto.Length && char.IsLower(texto[i + 1]))))
                Cortar();
            actual.Append(c);
        }
        Cortar();

        if (palabras.Count == 0)
            return string.Empty;

        for (var i = 0; i < palabras.Count; i++)
        {
            var p = palabras[i];
            var esSigla = p.Length > 1 && p.All(char.IsUpper);
            p = esSigla ? p : p.ToLowerInvariant();
            if (!esSigla && Acentos.TryGetValue(p, out var conAcento))
                p = conAcento;
            palabras[i] = p;
        }
        palabras[0] = char.ToUpperInvariant(palabras[0][0]) + palabras[0][1..];
        return string.Join(' ', palabras);

        void Cortar()
        {
            if (actual.Length > 0)
                palabras.Add(actual.ToString());
            actual.Clear();
        }
    }
}
