-- Diagnóstico de SOLO LECTURA: documentos de cliente que comparten un archivo físico.
-- No modifica datos. Procedimiento: docs/documentos-cliente-diagnostico.md
SET NOCOUNT ON;

-- Una fila por archivo compartido. Activos >= 2: hoy dos documentos muestran el mismo contenido (uno pudo haberse sobrescrito).
-- Activos = 1 y Eliminados >= 1: el archivo del activo pudo haberse borrado al eliminar el otro.
WITH Rutas AS (
    SELECT Id, ClienteId, IsDeleted, RutaArchivo AS RutaOriginal,
           LOWER(REPLACE(REPLACE(RutaArchivo, '\', '/'), '/./', '/')) AS Ruta
    FROM dbo.DocumentosCliente
)
SELECT MIN(RutaOriginal) AS Ruta,
       SUM(CASE WHEN IsDeleted = 0 THEN 1 ELSE 0 END) AS Activos,
       SUM(CASE WHEN IsDeleted = 1 THEN 1 ELSE 0 END) AS Eliminados,
       STRING_AGG(CONCAT(Id, CASE WHEN IsDeleted = 1 THEN ' (eliminado)' ELSE '' END), ', ')
           WITHIN GROUP (ORDER BY Id) AS DocumentoIds,
       MIN(ClienteId) AS ClienteIdMin,
       MAX(ClienteId) AS ClienteIdMax
FROM Rutas
GROUP BY Ruta
HAVING COUNT(*) > 1 AND SUM(CASE WHEN IsDeleted = 0 THEN 1 ELSE 0 END) > 0
ORDER BY Activos DESC, Ruta;
