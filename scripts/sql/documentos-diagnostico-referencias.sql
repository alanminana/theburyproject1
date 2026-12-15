/*
  Diagnostico de referencias de documentos (B4 / OP-06). SOLO LECTURA: no escribe en ninguna tabla de la base
  (solo en las variables de tabla @c y @d de este script). No repara nada.

  Complementa docs/documentos-cliente-diagnostico.md:
    - documentos de cliente (archivos subidos): rutas compartidas (scripts/sql/documentos-cliente-rutas-compartidas.sql) y
      archivos faltantes o alterados en disco, con cruce opcional contra un respaldo
      (scripts/documentos/verificar-archivos-documentos-cliente.sh);
    - este script: referencias inconsistentes en la base, para documentos de cliente y documentos emitidos
      (contratos, pagares, recibos, presupuestos). Los emitidos guardan su contenido en la base (no en disco).

  Uso (sobre una copia o, de forma segura, sobre la base real: solo lee):
    sqlcmd -S <servidor> -d <base> -E -C -I -W -s "|" -i scripts/sql/documentos-diagnostico-referencias.sql
  Resultado 1: una fila por control. Hallazgos = 0 es lo esperado. Tipo INCONSISTENCIA o REVISAR (puede ser legitimo).
  Resultado 2: detalle (hasta 500 filas) con el documento y la referencia que lo marca.
  El detalle identifica clientes y documentos: guardar la salida fuera del repositorio y borrarla al terminar.

  Enums (Models/Enums):
    EstadoDocumento (cliente):          Pendiente=1 Verificado=2 Rechazado=3 Vencido=4
    EstadoDocumentoGenerado (emitidos): Generado=1 PendienteFirma=2 Firmado=3 Cancelado=4 Reemplazado=5
*/
SET NOCOUNT ON;

DECLARE @c TABLE (Orden int, Control nvarchar(10), Tipo nvarchar(20), Descripcion nvarchar(300));
DECLARE @d TABLE (Control nvarchar(10), DocumentoId int NULL, Referencia nvarchar(200) NULL, Detalle nvarchar(300) NULL);

INSERT @c VALUES
 (1,  N'DOC-C1', N'INCONSISTENCIA', N'Documento de cliente activo de un cliente dado de baja o inexistente'),
 (2,  N'DOC-C2', N'INCONSISTENCIA', N'Documento de cliente activo sin ruta de archivo o con tamano cero'),
 (3,  N'DOC-C3', N'INCONSISTENCIA', N'Archivo fisico compartido por dos o mas documentos de cliente con alguno activo (detalle: documentos-cliente-rutas-compartidas.sql)'),
 (4,  N'DOC-C4', N'REVISAR',        N'Documento de cliente Verificado sin fecha o sin usuario de verificacion'),
 (5,  N'DOC-C5', N'REVISAR',        N'Documento de cliente Rechazado sin motivo'),
 (6,  N'DOC-E1', N'INCONSISTENCIA', N'Documento emitido Reemplazado sin reemplazo o con un reemplazo inexistente'),
 (7,  N'DOC-E2', N'INCONSISTENCIA', N'Documento emitido vigente que figura reemplazado por otro'),
 (8,  N'DOC-E3', N'INCONSISTENCIA', N'Reemplazo no reciproco: el nuevo no apunta al que reemplaza'),
 (9,  N'DOC-E4', N'INCONSISTENCIA', N'Documento emitido Cancelado sin motivo o sin fecha de cancelacion'),
 (10, N'DOC-E5', N'INCONSISTENCIA', N'Documento emitido Firmado sin firmas registradas'),
 (11, N'DOC-E6', N'INCONSISTENCIA', N'Documento emitido vigente sin contenido o sin huella del contenido'),
 (12, N'DOC-E7', N'REVISAR',        N'Documento emitido vigente ligado a una venta, credito o cliente dado de baja');

-- DOC-C1
INSERT @d
SELECT N'DOC-C1', dc.Id, CONCAT(N'cliente ', dc.ClienteId),
       CASE WHEN c.Id IS NULL THEN N'el cliente no existe' ELSE N'el cliente esta dado de baja' END
FROM DocumentosCliente dc
LEFT JOIN Clientes c ON c.Id = dc.ClienteId
WHERE dc.IsDeleted = 0 AND (c.Id IS NULL OR c.IsDeleted = 1);

-- DOC-C2
INSERT @d
SELECT N'DOC-C2', dc.Id, CONCAT(N'cliente ', dc.ClienteId),
       CASE WHEN LTRIM(RTRIM(ISNULL(dc.RutaArchivo, N''))) = N'' THEN N'sin ruta' ELSE N'tamano cero' END
FROM DocumentosCliente dc
WHERE dc.IsDeleted = 0 AND (LTRIM(RTRIM(ISNULL(dc.RutaArchivo, N''))) = N'' OR dc.TamanoBytes = 0);

-- DOC-C3: misma normalizacion que documentos-cliente-rutas-compartidas.sql (una fila por documento involucrado).
WITH Rutas AS (
    SELECT Id, ClienteId, IsDeleted, LOWER(REPLACE(REPLACE(RutaArchivo, '\', '/'), '/./', '/')) AS Ruta
    FROM DocumentosCliente
    WHERE LTRIM(RTRIM(ISNULL(RutaArchivo, N''))) <> N''
), Compartidas AS (
    SELECT Ruta FROM Rutas GROUP BY Ruta
    HAVING COUNT(*) > 1 AND SUM(CASE WHEN IsDeleted = 0 THEN 1 ELSE 0 END) > 0
)
INSERT @d
SELECT N'DOC-C3', r.Id, CONCAT(N'cliente ', r.ClienteId),
       CASE WHEN r.IsDeleted = 1 THEN N'eliminado; comparte archivo con un activo' ELSE N'activo; comparte archivo' END
FROM Rutas r JOIN Compartidas x ON x.Ruta = r.Ruta;

-- DOC-C4
INSERT @d
SELECT N'DOC-C4', dc.Id, CONCAT(N'cliente ', dc.ClienteId), N'verificado sin fecha o sin usuario'
FROM DocumentosCliente dc
WHERE dc.IsDeleted = 0 AND dc.Estado = 2
  AND (dc.FechaVerificacion IS NULL OR LTRIM(RTRIM(ISNULL(dc.VerificadoPor, N''))) = N'');

-- DOC-C5
INSERT @d
SELECT N'DOC-C5', dc.Id, CONCAT(N'cliente ', dc.ClienteId), N'rechazado sin motivo'
FROM DocumentosCliente dc
WHERE dc.IsDeleted = 0 AND dc.Estado = 3 AND LTRIM(RTRIM(ISNULL(dc.MotivoRechazo, N''))) = N'';

-- DOC-E1
INSERT @d
SELECT N'DOC-E1', g.Id, g.Numero,
       CASE WHEN g.ReemplazadoPorDocumentoId IS NULL THEN N'sin reemplazo'
            ELSE CONCAT(N'el reemplazo ', g.ReemplazadoPorDocumentoId, N' no existe') END
FROM DocumentosGenerados g
WHERE g.IsDeleted = 0 AND g.Estado = 5
  AND (g.ReemplazadoPorDocumentoId IS NULL
       OR NOT EXISTS (SELECT 1 FROM DocumentosGenerados n WHERE n.Id = g.ReemplazadoPorDocumentoId AND n.IsDeleted = 0));

-- DOC-E2
INSERT @d
SELECT N'DOC-E2', g.Id, g.Numero, CONCAT(N'estado ', g.Estado, N', reemplazado por ', g.ReemplazadoPorDocumentoId)
FROM DocumentosGenerados g
WHERE g.IsDeleted = 0 AND g.Estado IN (1, 2, 3) AND g.ReemplazadoPorDocumentoId IS NOT NULL;

-- DOC-E3
INSERT @d
SELECT N'DOC-E3', g.Id, g.Numero,
       CONCAT(N'reemplazado por ', n.Id, N', que apunta a ', ISNULL(CONVERT(nvarchar(20), n.ReemplazaADocumentoId), N'ninguno'))
FROM DocumentosGenerados g
JOIN DocumentosGenerados n ON n.Id = g.ReemplazadoPorDocumentoId
WHERE g.IsDeleted = 0 AND n.IsDeleted = 0 AND (n.ReemplazaADocumentoId IS NULL OR n.ReemplazaADocumentoId <> g.Id);

-- DOC-E4
INSERT @d
SELECT N'DOC-E4', g.Id, g.Numero, N'cancelado sin motivo o sin fecha'
FROM DocumentosGenerados g
WHERE g.IsDeleted = 0 AND g.Estado = 4
  AND (LTRIM(RTRIM(ISNULL(g.MotivoCancelacion, N''))) = N'' OR g.FechaCancelacionUtc IS NULL);

-- DOC-E5
INSERT @d
SELECT N'DOC-E5', g.Id, g.Numero, N'firmado sin firmas'
FROM DocumentosGenerados g
WHERE g.IsDeleted = 0 AND g.Estado = 3 AND LTRIM(RTRIM(ISNULL(g.FirmasJson, N''))) IN (N'', N'[]', N'{}', N'null');

-- DOC-E6
INSERT @d
SELECT N'DOC-E6', g.Id, g.Numero,
       CASE WHEN LEN(ISNULL(g.ContenidoRenderizado, N'')) = 0 THEN N'sin contenido' ELSE N'sin huella del contenido' END
FROM DocumentosGenerados g
WHERE g.IsDeleted = 0 AND g.Estado IN (1, 2, 3)
  AND (LEN(ISNULL(g.ContenidoRenderizado, N'')) = 0 OR LTRIM(RTRIM(ISNULL(g.ContentHash, N''))) = N'');

-- DOC-E7
INSERT @d
SELECT N'DOC-E7', g.Id, g.Numero,
       CONCAT_WS(N', ',
                 CASE WHEN v.IsDeleted = 1 THEN CONCAT(N'venta ', v.Id, N' dada de baja') END,
                 CASE WHEN cr.IsDeleted = 1 THEN CONCAT(N'credito ', cr.Id, N' dado de baja') END,
                 CASE WHEN cl.IsDeleted = 1 THEN CONCAT(N'cliente ', cl.Id, N' dado de baja') END)
FROM DocumentosGenerados g
LEFT JOIN Ventas v ON v.Id = g.VentaId
LEFT JOIN Creditos cr ON cr.Id = g.CreditoId
LEFT JOIN Clientes cl ON cl.Id = g.ClienteId
WHERE g.IsDeleted = 0 AND g.Estado IN (1, 2, 3)
  AND (v.IsDeleted = 1 OR cr.IsDeleted = 1 OR cl.IsDeleted = 1);

-- Resultado 1: resumen.
SELECT c.Control, c.Tipo, c.Descripcion,
       (SELECT COUNT(*) FROM @d d WHERE d.Control = c.Control) AS Hallazgos
FROM @c c
ORDER BY c.Orden;

-- Resultado 2: detalle acotado.
SELECT TOP (500) d.Control, d.DocumentoId, d.Referencia, d.Detalle
FROM @d d
ORDER BY d.Control, d.DocumentoId DESC;

DECLARE @inconsistencias int =
    (SELECT COUNT(*) FROM @d d JOIN @c c ON c.Control = d.Control WHERE c.Tipo = N'INCONSISTENCIA');
IF @inconsistencias = 0
    PRINT N'RESULTADO: sin inconsistencias.';
ELSE
    PRINT CONCAT(N'RESULTADO: ', @inconsistencias, N' hallazgo(s) de tipo INCONSISTENCIA. Revisar el detalle; no reparar sin autorizacion.');
