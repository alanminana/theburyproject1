-- SOLO LECTURA: entrada de scripts/documentos/verificar-archivos-documentos-cliente.sh (Id|TamanoBytes|RutaArchivo).
-- Procedimiento: docs/documentos-cliente-diagnostico.md
SET NOCOUNT ON;
SELECT CONCAT(Id, '|', TamanoBytes, '|', RutaArchivo)
FROM dbo.DocumentosCliente
WHERE IsDeleted = 0
ORDER BY Id;
