namespace TheBuryProject.ViewModels
{
    /// <summary>Un prerrequisito (P, bloquea) o una advertencia (A, se marca leída) del paso a modo real, con su estado en texto.</summary>
    public sealed record CondicionModoReal(string Codigo, string Titulo, bool Cumplida, string Detalle);

    /// <summary>Un cambio de modo registrado en la auditoría (D8: historial sin estructuras nuevas).</summary>
    public sealed record MercadoLibreModoEventoViewModel(DateTime FechaUtc, string Usuario, string Accion, string? Detalle)
    {
        public bool EsActivacion => Accion == Services.MercadoLibreModoService.AccionActivar;
    }

    /// <summary>Tarjeta «Modo de operación» de Configuración: estado, último cambio, historial y qué puede hacer el usuario.</summary>
    public sealed class MercadoLibreModoEstadoViewModel
    {
        public bool ModoSimulacion { get; init; } = true;
        public DateTime? UltimoCambioUtc { get; init; }
        public string? UltimoCambioPor { get; init; }
        public string? CuentaNickname { get; init; }
        public long? CuentaMeliUserId { get; init; }

        /// <summary>Lotes de precio aplicados en real en las últimas 24 h: revertirlos exige modo real (§8 del diseño).</summary>
        public int LotesRealesUltimas24h { get; init; }

        /// <summary>
        /// Solo en modo real: órdenes operativas simuladas con venta y sin liquidar (el conteo de P6). En real no se liquidan ni se ignoran; se
        /// resuelven volviendo a simulación.
        /// </summary>
        public int OrdenesSimuladasSinResolver { get; init; }

        public bool PuedeActivar { get; init; }
        public bool PuedeVolverASimulacion { get; init; }
        public IReadOnlyList<MercadoLibreModoEventoViewModel> Historial { get; init; } = Array.Empty<MercadoLibreModoEventoViewModel>();
    }

    /// <summary>Lo que envía el formulario de activación. La contraseña nunca se devuelve a la vista ni se registra.</summary>
    public sealed class ActivarModoRealViewModel
    {
        public string? Motivo { get; set; }
        public string? Confirmacion { get; set; }
        public string? Contrasena { get; set; }

        /// <summary>O1: copia de seguridad hecha.</summary>
        public bool DeclaraRespaldo { get; set; }

        /// <summary>O2: el propietario autorizó operar en real con esta cuenta (la declaración muestra nickname y user_id).</summary>
        public bool DeclaraAutorizacion { get; set; }

        /// <summary>O3: leyó los §5, §6 y §8 del runbook y la limitación de los packs.</summary>
        public bool DeclaraLectura { get; set; }

        /// <summary>O4: webhook configurado en Mercado Libre Developers con la dirección productiva.</summary>
        public bool DeclaraWebhook { get; set; }

        /// <summary>Códigos de las advertencias vigentes que el operador marcó como leídas.</summary>
        public List<string> AdvertenciasLeidas { get; set; } = new();

        /// <summary><c>RowVersion</c> de la configuración en base64, tal como estaba en la vista previa.</summary>
        public string? RowVersion { get; set; }
    }

    /// <summary>Vista previa del paso a modo real (GET /MercadoLibre/ModoReal).</summary>
    public sealed class MercadoLibreModoRealViewModel
    {
        public bool ModoSimulacion { get; init; } = true;
        public int? CuentaId { get; init; }
        public string? CuentaNickname { get; init; }
        public long? CuentaMeliUserId { get; init; }
        public string? CuentaSiteId { get; init; }

        public IReadOnlyList<CondicionModoReal> Prerrequisitos { get; init; } = Array.Empty<CondicionModoReal>();

        /// <summary>Solo las advertencias vigentes: cada una se marca como leída para poder activar.</summary>
        public IReadOnlyList<CondicionModoReal> Advertencias { get; init; } = Array.Empty<CondicionModoReal>();

        public bool HayBloqueos => Prerrequisitos.Any(p => !p.Cumplida);

        // Resumen de lo que cambia (informativo).
        public bool SyncAutomaticaStock { get; init; }
        public bool SyncAutomaticaPrecio { get; init; }
        public bool PermitirPublicacionDesdeErp { get; init; }
        public bool ImportacionAutomaticaOrdenes { get; init; }
        public bool CrearVentaAutomatica { get; init; }
        public bool WebhookHabilitado { get; init; }
        public int NotificacionesAReencolar { get; init; }
        public int LotesSimulados { get; init; }
        public int OrdenesOperativasSinLiquidar { get; init; }
        public int OrdenesOperativasSinVenta { get; init; }

        /// <summary>Lotes de precio aplicados en real en las últimas 24 h (aviso al volver a simulación).</summary>
        public int LotesRealesUltimas24h { get; init; }

        public string RowVersion { get; init; } = string.Empty;
        public ActivarModoRealViewModel Formulario { get; init; } = new();

        /// <summary>Motivo del último rechazo, para mostrarlo arriba del formulario.</summary>
        public string? Error { get; set; }

        /// <summary>Texto del diálogo de confirmación: repite la cuenta y el efecto.</summary>
        public string TextoConfirmacion =>
            $"Vas a pasar Mercado Libre a modo REAL con la cuenta {CuentaNickname ?? "—"} (user_id {CuentaMeliUserId?.ToString() ?? "—"}). " +
            "Desde ese momento las sincronizaciones, respuestas y mensajes confirmados impactan Mercado Libre. " +
            "Las notificaciones retenidas en simulación vuelven a la cola y se verifican contra Mercado Libre. Activar no envía nada por sí mismo.";
    }

    /// <summary>Resultado de activar o volver a simulación: mensaje para mostrar y si hubo cambio.</summary>
    public sealed record ResultadoCambioModo(bool Exitoso, bool Cambio, string Mensaje)
    {
        public static ResultadoCambioModo Falla(string mensaje) => new(false, false, mensaje);
        public static ResultadoCambioModo SinCambio(string mensaje) => new(true, false, mensaje);
        public static ResultadoCambioModo Aplicado(string mensaje) => new(true, true, mensaje);
    }
}
