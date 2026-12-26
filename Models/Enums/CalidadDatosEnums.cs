namespace TheBuryProject.Models.Enums;

/// <summary>
/// Maestros que cubren la importación y Calidad de datos. Se guarda como entero: no cambiar los valores.
/// </summary>
public enum EntidadMaestra
{
    Categoria = 1,
    Marca = 2,
    Proveedor = 3,
    Producto = 4,
    Cliente = 5
}

/// <summary>Gravedad de una regla de calidad.</summary>
public enum GravedadInconsistencia
{
    /// <summary>Impide operaciones concretas (las que la regla declara) hasta corregirla.</summary>
    Bloqueante = 1,
    Advertencia = 2,
    /// <summary>Dato faltante o provisional que hay que completar.</summary>
    PendienteCompletar = 3,
    Informativa = 4
}

public enum EstadoInconsistencia
{
    Abierta = 1,
    /// <summary>La revalidación dejó de encontrarla. No hay resolución manual.</summary>
    Resuelta = 2
}

/// <summary>Cómo se detectó la inconsistencia por primera vez.</summary>
public enum OrigenInconsistencia
{
    Importacion = 1,
    Edicion = 2,
    RevisionIntegral = 3
}

public enum TipoImportacionLote
{
    /// <summary>Importación inicial de maestros desde un paquete (crea registros).</summary>
    MaestrosInicial = 1,
    /// <summary>Corrección por CSV desde Calidad de datos (solo modifica registros existentes).</summary>
    Correccion = 2,
    /// <summary>Planilla «Cambiar datos» de un maestro (solo modifica registros existentes).</summary>
    Modificacion = 3,
    /// <summary>Planilla de costos y precios de venta de productos (PLA-001): se aplica con un evento de precios y se puede deshacer.</summary>
    Precios = 4,
    /// <summary>Planilla de los precios de una lista (PLA-002): arma un lote de precios que sigue su circuito de aprobación.</summary>
    PreciosLista = 5,
    /// <summary>Planilla de altas de un maestro (PLA-003): crea registros nuevos, todo junto o nada, y se puede deshacer (Q-14).</summary>
    Alta = 6,
    /// <summary>
    /// Planilla de stock contado de productos (stock inicial): cada fila con diferencia es un ajuste de stock; se deshace solo en los
    /// productos que no tuvieron movimientos después.
    /// </summary>
    StockInicial = 7,
    /// <summary>
    /// «Subir planilla» de un maestro (la planilla única): cada fila modifica un registro existente (por su Id firmado o por su clave
    /// natural) o crea uno nuevo; todo junto o nada, y se puede deshacer. Un valor nuevo del enum, sin migración (se guarda como int).
    /// </summary>
    Planilla = 8
}

public enum EstadoImportacionLote
{
    EnCurso = 1,
    /// <summary>Vista previa lista para confirmar (corrección) o simulación terminada.</summary>
    Simulado = 2,
    Aplicado = 3,
    Fallido = 4,
    Descartado = 5,
    /// <summary>
    /// Planilla aplicada y después deshecha (PLA-004): «Cambiar datos» volvió los valores de antes y una de altas dio de baja lo que
    /// creó. Solo la usan las planillas de Planillas; las de precios se deshacen con su evento de precios.
    /// </summary>
    Deshecho = 6
}

/// <summary>Resultado de una fila del lote.</summary>
public enum AccionImportacionItem
{
    Crear = 1,
    SinCambios = 2,
    /// <summary>El origen cambió desde la importación anterior: se informa y no se pisa lo que hay en el ERP.</summary>
    OrigenModificado = 3,
    /// <summary>Choca con un registro existente sin vínculo de origen (código o CUIT real ya usados).</summary>
    Conflicto = 4,
    Error = 5,
    Modificar = 6,
    NoEncontrado = 7,
    /// <summary>La versión del registro cambió desde la exportación.</summary>
    ConflictoVersion = 8
}
