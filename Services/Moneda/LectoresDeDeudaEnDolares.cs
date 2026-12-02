namespace TheBuryProject.Services.Moneda
{
    public enum EstadoLectorDeuda
    {
        /// <summary>Lee deuda y todavía NO sabe manejar créditos en dólares: hoy no los ve (filtro SoloPesosFijos). Bloquea la compuerta.</summary>
        PendienteUsd = 1,

        /// <summary>Maneja créditos en dólares de forma explícita (opt-in con <c>ConCreditosEnDolares</c> o <c>DeudaCreditoCalculador</c>).</summary>
        Adaptado = 2,

        /// <summary>Rechaza expresamente operar sobre créditos en dólares (con mensaje claro) hasta que haya criterio aprobado; tiene la barrera y su prueba.</summary>
        RechazaExpresamente = 5,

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
            Pend("Services/CreditoService.cs", "4.3", "cobro individual (total y parcial), adelanto, estado, saldo, cancelación, detalle, cuotas vencidas y job de estado: adaptados y probados; el listado Index/Panel por cliente (GetAllAsync, GetByClienteIdAsync) sigue solo en pesos y el pago múltiple rechaza dólares"),
            Ado("Services/CreditoService.Dolares.cs", "4.3", "circuito de cobranza en dólares (cotización, redondeo acumulativo, ledger, caja en pesos, saldo y estado del crédito); probado en OtorgamientoDolaresTests y CreditosDolaresSqlServerTests"),
            Ado("Controllers/CajaController.cs", "4.3", "el vínculo cobro-crédito-cliente de la conciliación ve los cobros de créditos en dólares (la caja sigue en pesos); probado"),
            Pend("Controllers/CreditoController.cs", "4.3", "cobro, adelanto, detalle, cuotas vencidas y comprobante en dólares adaptados y probados; el Index y el panel por cliente siguen solo con créditos en pesos"),
            Pend("Controllers/VentaController.cs", "4.2", "ve el crédito en dólares de la venta (confirmar, banner, borrador); EditAjax rechaza antes de guardar si la compuerta está cerrada (probado); faltan pruebas del resto del controlador para marcarlo adaptado"),
            Ado("Services/VentaService.cs", "4.2", "otorgamiento (compuerta, cotización aceptada, cuotas en USD, anticipo en pesos), consultas de la venta, cupo propio y cancelación antes de otorgar; cancelar un crédito otorgado se rechaza (C-11); probado en OtorgamientoDolaresTests"),
            Ado("Services/CreditoSimulacionVentaService.cs", "4.2", "simulación en USD tras la compuerta, una conversión, sin gastos (C-02); probada"),
            Ado("Services/PlanCuotasProyector.cs", "4.2", "plan persistido y proyectado en USD con Moneda explícita; probado"),
            Ado("Helpers/AutoMapperProfile.cs", "4.2", "ViewModels con modalidad y dólares; el formulario nunca los escribe; probado"),
            new("Helpers/VentaViewBagBuilder.cs", EstadoLectorDeuda.SoloPesosPorDiseno, "4.2", "lista los créditos de pesos del cliente que se pueden aplicar a una venta; un crédito en dólares nace de la venta en el asistente de crédito, nunca se elige acá"),

            // Mora, punitorios, cupo, reportes (4.4)
            Pend("Services/MoraService.cs", "4.4", "acuerdos rechazados para dólares (C-09, probado); faltan el proceso de mora, alertas y bloqueos con equivalente (C-08)"),
            Rec("Services/PunitorioService.cs", "4.4", "calcular, detallar, aplicar y anular rechazan créditos en dólares (C-07, probado); las consultas de punitorio pendiente devuelven 0 porque no existen punitorios en dólares"),
            Ado("Services/CreditoDisponibleService.cs", "4.4", "cupo: saldo en dólares a la cotización del día (C-10); pruebas en CreditosDolaresLectoresTests"),
            Ado("Services/ValidacionVentaService.cs", "4.4", "saldo propio y cupo contra un crédito específico en pesos equivalentes (C-10); probado"),
            Pend("Services/ClienteAptitudService.cs", "4.4", "aptitud crediticia"),
            Pend("Services/ClienteScoringService.cs", "4.4", "scoring por mora"),
            Pend("Services/ClienteScoringCalculator.cs", "4.4", "scoring por mora"),
            Pend("Services/ClienteService.cs", "4.4", "baja del cliente protegida con créditos y cuotas en dólares (probado); faltan el listado y MontoAdeudado"),
            Pend("Services/DashboardService.cs", "4.4", "KPIs de deuda y listas adaptados y probados; faltan efectividad de cobranza, cobranza por mes y créditos por estado en dólares (C-14)"),
            Ado("Services/ReporteService.cs", "4.4", "morosidad: deuda en dólares con su equivalente y aparte (C-14); probado"),
            Ado("Services/CreditoUiQueryService.cs", "4.3", "agrupación por cliente: saldo y mora en dólares aparte de los pesos (C-14); probado"),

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

        private static LectorDeDeuda Ado(string archivo, string etapa, string nota) =>
            new(archivo, EstadoLectorDeuda.Adaptado, etapa, nota);

        private static LectorDeDeuda Rec(string archivo, string etapa, string nota) =>
            new(archivo, EstadoLectorDeuda.RechazaExpresamente, etapa, nota);

        private static LectorDeDeuda Pend(string archivo, string etapa, string nota) =>
            new(archivo, EstadoLectorDeuda.PendienteUsd, etapa, nota);

        private static LectorDeDeuda Na(string archivo, string nota) =>
            new(archivo, EstadoLectorDeuda.NoAplica, "-", nota);
    }
}
