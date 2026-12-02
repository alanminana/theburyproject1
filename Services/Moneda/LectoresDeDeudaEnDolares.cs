namespace TheBuryProject.Services.Moneda
{
    public enum EstadoLectorDeuda
    {
        /// <summary>Lee deuda y todavía NO sabe manejar créditos en dólares: hoy no los ve (filtro SoloPesosFijos). Bloquea la compuerta.</summary>
        PendienteUsd = 1,

        /// <summary>Maneja créditos en dólares de forma explícita (opt-in con <c>ConCreditosEnDolares</c> o <c>DeudaCreditoCalculador</c>).</summary>
        Adaptado = 2,

        /// <summary>Seguirá sin ver créditos en dólares a propósito (p. ej. el backfill histórico solo existe para créditos en pesos).</summary>
        SoloPesosPorDiseno = 3,

        /// <summary>El archivo coincide con la búsqueda por texto pero no lee deuda de créditos (cuotas de tarjeta, cuentas por pagar, mapeos).</summary>
        NoAplica = 4
    }

    public sealed record LectorDeDeuda(string Archivo, EstadoLectorDeuda Estado, string Etapa, string Nota);

    /// <summary>
    /// Inventario ejecutable de todo código que lee cuotas, cobros o saldos de crédito (fase 4, ver docs/dolarizacion/fase-4-consumidores.md).
    /// Una prueba de arquitectura exige que coincida con los archivos reales, y la compuerta de créditos en dólares permanece CERRADA
    /// mientras quede algún lector en <see cref="EstadoLectorDeuda.PendienteUsd"/>: no se puede otorgar ni cobrar un crédito en dólares
    /// que algún lector de deuda no sepa leer.
    /// </summary>
    public static class LectoresDeDeudaEnDolares
    {
        public static readonly IReadOnlyList<LectorDeDeuda> Todos =
        [
            // Cobros y operaciones (4.3)
            Pend("Services/CreditoService.cs", "4.3", "cobro, adelanto, saldo del crédito; hoy rechaza créditos en dólares explícitamente"),
            Pend("Controllers/CajaController.cs", "4.3", "cuotas cobradas/por cobrar en caja"),
            Pend("Controllers/CreditoController.cs", "4.3", "pantallas de cobro y detalle"),
            Pend("Controllers/VentaController.cs", "4.2", "crédito de la venta"),
            Pend("Services/VentaService.cs", "4.2", "otorgamiento al confirmar la venta, anulación, devoluciones"),
            Pend("Services/CreditoSimulacionVentaService.cs", "4.2", "simulación del plan"),
            Pend("Services/PlanCuotasProyector.cs", "4.2", "proyección del plan de cuotas"),
            Pend("Helpers/AutoMapperProfile.cs", "4.2", "mapeo de entidades a ViewModels"),
            Pend("Helpers/VentaViewBagBuilder.cs", "4.2", "datos de crédito del formulario de venta"),

            // Mora, punitorios, cupo, reportes (4.4)
            Pend("Services/MoraService.cs", "4.4", "mora, alertas, acuerdos (C-08, C-09)"),
            Pend("Services/PunitorioService.cs", "4.4", "punitorios en USD (C-07; tasa sin definir)"),
            Pend("Services/CreditoDisponibleService.cs", "4.4", "cupo (C-10)"),
            Pend("Services/ValidacionVentaService.cs", "4.4", "cupo en la venta (C-10)"),
            Pend("Services/ClienteAptitudService.cs", "4.4", "aptitud crediticia"),
            Pend("Services/ClienteScoringService.cs", "4.4", "scoring por mora"),
            Pend("Services/ClienteScoringCalculator.cs", "4.4", "scoring por mora"),
            Pend("Services/ClienteService.cs", "4.4", "cuotas impagas del cliente"),
            Pend("Services/DashboardService.cs", "4.4", "deuda vencida y por vencer (C-14)"),
            Pend("Services/ReporteService.cs", "4.4", "reportes de cuotas (C-14)"),
            Pend("Services/CreditoUiQueryService.cs", "4.4", "consultas de las pantallas de crédito"),

            // Documentos (4.5)
            Pend("Services/ContratoVentaCreditoService.cs", "4.5", "contrato (C-12, textos del asesor legal)"),
            Pend("Services/Documentos/DocumentoContextoBuilder.cs", "4.5", "contexto de contratos, pagarés y recibos (C-12)"),
            Pend("Services/Documentos/DocumentoService.cs", "4.5", "recibos"),
            Pend("Services/Documentos/DocumentoConfiguracionService.cs", "4.5", "configuración documental"),

            new("Services/PagoCuotaBackfillService.cs", EstadoLectorDeuda.SoloPesosPorDiseno, "-", "reconstruye el ledger histórico: solo existe para créditos en pesos"),

            // Coinciden con la búsqueda por texto pero no leen deuda de créditos
            Na("Data/AppDbContext.cs", "mapeo y barreras del modelo"),
            Na("Data/CreditosDolaresSaveGuard.cs", "barrera de guardado: consulta la moneda del crédito padre para validar, no lee deuda"),
            Na("Services/Documentos/DocumentoConfiguracionCredito.cs", "cuenta contratos emitidos (numeración), no lee deuda"),
            Na("Services/Documentos/DocumentoSeeder.cs", "cuenta contratos emitidos (numeración), no lee deuda"),
            Na("Controllers/ConfiguracionPagoController.cs", "cuotas de tarjeta y recargos"),
            Na("Controllers/ProductoController.cs", "configuración de crédito personal por producto"),
            Na("Controllers/CuentaPorPagarController.cs", "cuentas por pagar a proveedores"),
            Na("Services/CuentaPorPagarService.cs", "cuentas por pagar a proveedores"),
            Na("Services/ProveedorService.cs", "saldo de proveedores"),
            Na("Services/ProductoCreditoPersonalConfigService.cs", "configuración, no deuda"),
            Na("Services/Interfaces/IFinancialCalculationService.cs", "contrato de cálculo puro"),
        ];

        public static int Pendientes => Todos.Count(l => l.Estado == EstadoLectorDeuda.PendienteUsd);

        private static LectorDeDeuda Pend(string archivo, string etapa, string nota) =>
            new(archivo, EstadoLectorDeuda.PendienteUsd, etapa, nota);

        private static LectorDeDeuda Na(string archivo, string nota) =>
            new(archivo, EstadoLectorDeuda.NoAplica, "-", nota);
    }
}
