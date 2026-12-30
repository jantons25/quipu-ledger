-- Compara el estado de cuenta de un mes con y sin el índice cubriente. Deja la base como estaba.
SET NOCOUNT ON;
DECLARE @comercio bigint = (SELECT MIN(Id) FROM Cuentas WHERE EsDeSistema = 0);
CREATE TABLE #medidas (indice varchar(3), cuenta varchar(10), lineas int, ms decimal(9,2), lecturas bigint);
DECLARE @ronda int = 0;
WHILE @ronda < 2
BEGIN
    IF @ronda = 0
        DROP INDEX IX_Movimientos_CuentaId_RegistradoEl_AsientoId ON Movimientos;
    ELSE
        CREATE INDEX IX_Movimientos_CuentaId_RegistradoEl_AsientoId
            ON Movimientos (CuentaId, RegistradoEl, AsientoId) INCLUDE (Debito, Credito, SaldoPosterior);

    DECLARE @caso int = 0;
    WHILE @caso < 2
    BEGIN
        DECLARE @cuenta bigint = @comercio + @caso * 1000, @i int = 0;
        EXEC sp_recompile 'dbo.EstadoDeCuenta';
        WHILE @i < 11 -- La primera calienta la memoria y no cuenta.
        BEGIN
            EXEC dbo.EstadoDeCuenta @cuenta, '2026-06-01T00:00:00-05:00', '2026-07-01T00:00:00-05:00';
            SET @i += 1;
        END;
        INSERT #medidas
        SELECT IIF(@ronda = 0, 'no', 'si'), IIF(@caso = 0, 'comercio', 'normal'),
               (SELECT COUNT(*) FROM Movimientos WHERE CuentaId = @cuenta
                AND RegistradoEl >= '2026-06-01T00:00:00-05:00' AND RegistradoEl < '2026-07-01T00:00:00-05:00'),
               SUM(s.total_elapsed_time - s.max_elapsed_time) / (MAX(s.execution_count) - 1) / 1000.0,
               SUM(s.total_logical_reads) / MAX(s.execution_count)
        FROM sys.dm_exec_query_stats s CROSS APPLY sys.dm_exec_sql_text(s.sql_handle) t
        WHERE t.objectid = OBJECT_ID('dbo.EstadoDeCuenta') AND t.dbid = DB_ID();
        SET @caso += 1;
    END;
    SET @ronda += 1;
END;
PRINT '=== RESUMEN';
SELECT indice, cuenta, lineas, ms, lecturas FROM #medidas ORDER BY cuenta, indice;
SELECT i.name, SUM(p.used_page_count) * 8 / 1024 AS MB FROM sys.dm_db_partition_stats p
JOIN sys.indexes i ON i.object_id = p.object_id AND i.index_id = p.index_id
WHERE p.object_id = OBJECT_ID('Movimientos') GROUP BY i.name;
