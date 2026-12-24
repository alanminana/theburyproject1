using Microsoft.EntityFrameworkCore;
using TheBuryProject.Data;
using TheBuryProject.Helpers;
using TheBuryProject.Models.Enums;

namespace TheBuryProject.Services.CalidadDatos
{
    /// <summary>
    /// Controles de servidor de las decisiones del 2026-12-23: un dato provisional no sirve para la operación que exige el
    /// dato real (DEC-07, DEC-10 y DEC-12) y un cliente o producto inactivo no inicia operaciones nuevas (DEC-04 y DEC-13).
    /// El 2026-12-24 el propietario lo extendió a los proveedores: un inactivo no recibe órdenes de compra ni reclamos nuevos.
    /// Evalúan el registro, no la tabla de inconsistencias: valen aunque la revalidación no haya corrido.
    /// </summary>
    public static class RestriccionesOperativas
    {
        /// <summary>Venta, cotización o crédito nuevos: rechaza un cliente inactivo. Cobros y consultas no pasan por acá.</summary>
        public static async Task ExigirClienteActivoAsync(
            AppDbContext db, int? clienteId, string operacion, CancellationToken ct = default)
        {
            if (clienteId is not int id)
                return;
            var activo = await db.Clientes.AsNoTracking()
                .Where(c => c.Id == id && !c.IsDeleted)
                .Select(c => (bool?)c.Activo)
                .FirstOrDefaultAsync(ct);
            if (activo == false)
                throw new InvalidOperationException(
                    $"El cliente está inactivo: no se puede {operacion}. Si corresponde, reactivalo desde su ficha.");
        }

        /// <summary>
        /// Orden de compra o reclamo nuevos (o una orden que pasa a este proveedor): rechaza un proveedor inactivo.
        /// Comprobantes, pagos y la edición de una orden que ya era suya no pasan por acá: lo pendiente se sigue registrando.
        /// </summary>
        public static async Task ExigirProveedorActivoAsync(
            AppDbContext db, int proveedorId, string operacion, CancellationToken ct = default)
        {
            var activo = await db.Proveedores.AsNoTracking()
                .Where(p => p.Id == proveedorId && !p.IsDeleted)
                .Select(p => (bool?)p.Activo)
                .FirstOrDefaultAsync(ct);
            if (activo == false)
                throw new InvalidOperationException(
                    $"El proveedor está inactivo: no se puede {operacion}. Si corresponde, reactivalo desde su ficha.");
        }

        /// <summary>Venta o cotización nuevas: rechaza productos inactivos.</summary>
        public static async Task ExigirProductosActivosAsync(
            AppDbContext db, IEnumerable<int> productoIds, string operacion, CancellationToken ct = default)
        {
            var ids = productoIds.Distinct().ToList();
            if (ids.Count == 0)
                return;
            var inactivos = await db.Productos.AsNoTracking()
                .Where(p => ids.Contains(p.Id) && !p.IsDeleted && !p.Activo)
                .OrderBy(p => p.Codigo)
                .Select(p => p.Codigo)
                .ToListAsync(ct);
            if (inactivos.Count > 0)
                throw new InvalidOperationException(
                    $"No se puede {operacion} con productos inactivos: {string.Join(", ", inactivos.Take(5))}" +
                    (inactivos.Count > 5 ? $" y {inactivos.Count - 5} más." : "."));
        }

        /// <summary>
        /// Facturación: la condición del cliente frente al IVA tiene que estar determinada (DEC-12) y el domicilio no puede ser el
        /// provisional (decisión del propietario del 2026-12-24: sin domicilio real no se factura). El mensaje dice qué completar.
        /// </summary>
        public static async Task ExigirDatosParaFacturarAsync(AppDbContext db, int? clienteId, CancellationToken ct = default)
        {
            if (clienteId is not int id)
                return;
            var cliente = await db.Clientes.AsNoTracking()
                .Where(c => c.Id == id)
                .Select(c => new { c.CondicionIva, c.Domicilio })
                .FirstOrDefaultAsync(ct);
            if (cliente == null)
                return;

            var faltan = new List<string>();
            if (!CondicionesIva.EsDeterminada(cliente.CondicionIva))
                faltan.Add("la condición frente al IVA (está pendiente de determinar)");
            if (ValoresProvisionales.EsDomicilioProvisional(cliente.Domicilio))
                faltan.Add($"el domicilio real (está «{ValoresProvisionales.DomicilioCliente}»)");
            if (faltan.Count > 0)
                throw new InvalidOperationException(
                    $"No se puede facturar: falta {string.Join(" y ", faltan)}. Completalo en la ficha del cliente.");
        }

        /// <summary>Contrato, pagaré o envío: el domicilio provisional no es un domicilio real.</summary>
        public static string? MotivoDomicilioProvisional(string? domicilio, string uso) =>
            ValoresProvisionales.EsDomicilioProvisional(domicilio)
                ? $"El domicilio es provisional («{ValoresProvisionales.DomicilioCliente}»): cargá el domicilio real para {uso}."
                : null;
    }
}
