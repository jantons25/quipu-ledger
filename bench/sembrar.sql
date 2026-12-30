-- Un millón de movimientos repartidos en doce meses, sobre una base recién migrada con --migrar.
-- 2 000 cuentas; la primera es un comercio que recibe uno de cada diez pagos.
SET NOCOUNT ON; SET XACT_ABORT ON;
IF EXISTS (SELECT 1 FROM Asientos) THROW 50000, 'La base ya tiene asientos: usa una recién creada', 1;

DECLARE @ana bigint = (SELECT Id FROM Usuarios WHERE Alias = 'ana');
DECLARE @luis bigint = (SELECT Id FROM Usuarios WHERE Alias = 'luis');
DECLARE @caja bigint = (SELECT Id FROM Cuentas WHERE EsDeSistema = 1 AND Moneda = 'PEN');
DECLARE @inicio datetimeoffset(3) = '2025-12-01T00:00:00-05:00';
DECLARE @cuentas int = 2000, @pagos int = 498000;

INSERT Cuentas (UsuarioId, Titular, Moneda, Naturaleza, EsDeSistema, Saldo, AbiertaEl)
SELECT IIF(value = 1, @luis, @ana), CONCAT('Cuenta de carga ', value), 'PEN', 2, 0, 0, @inicio
FROM GENERATE_SERIES(1, @cuentas) ORDER BY value;

DECLARE @primera bigint = (SELECT MIN(Id) FROM Cuentas WHERE EsDeSistema = 0);

-- Primero un depósito de un millón por cuenta; después, los pagos.
CREATE TABLE #pasos (N int PRIMARY KEY, Origen bigint, Destino bigint, Monto decimal(19,2), Fecha datetimeoffset(3));
INSERT #pasos SELECT value, @caja, @primera + value - 1, 1000000, @inicio FROM GENERATE_SERIES(1, @cuentas);
INSERT #pasos
SELECT @cuentas + n, @primera + o, @primera + IIF(d = o, (d + 1) % @cuentas, d), 1 + m / 100.0,
       DATEADD(SECOND, CAST(n AS bigint) * 31536000 / @pagos, @inicio)
FROM (SELECT value AS n,
             ABS(CHECKSUM(HASHBYTES('MD5', CONCAT('o', value)))) % @cuentas AS o,
             IIF(value % 10 = 0, 0, ABS(CHECKSUM(HASHBYTES('MD5', CONCAT('d', value)))) % @cuentas) AS d,
             ABS(CHECKSUM(HASHBYTES('MD5', CONCAT('m', value)))) % 50000 AS m
      FROM GENERATE_SERIES(1, @pagos)) x;

BEGIN TRAN;
SET IDENTITY_INSERT Asientos ON;
INSERT Asientos (Id, Tipo, Descripcion, RegistradoEl)
SELECT N, IIF(N <= @cuentas, 1, 2), IIF(N <= @cuentas, N'Depósito inicial', CONCAT(N'Pago ', N)), Fecha FROM #pasos;
SET IDENTITY_INSERT Asientos OFF;

INSERT Movimientos (AsientoId, CuentaId, Debito, Credito, SaldoPosterior, RegistradoEl)
SELECT N, Cuenta, Debito, Credito,
       SUM(IIF(Cuenta = @caja, Debito - Credito, Credito - Debito))
           OVER (PARTITION BY Cuenta ORDER BY N ROWS UNBOUNDED PRECEDING), Fecha
FROM (SELECT N, Origen AS Cuenta, Monto AS Debito, 0 AS Credito, Fecha FROM #pasos
      UNION ALL SELECT N, Destino, 0, Monto, Fecha FROM #pasos) x;

UPDATE c SET Saldo = u.Saldo
FROM Cuentas c
JOIN (SELECT CuentaId, SUM(Debito - Credito) * IIF(CuentaId = @caja, 1, -1) AS Saldo
      FROM Movimientos GROUP BY CuentaId) u ON u.CuentaId = c.Id;
COMMIT;
UPDATE STATISTICS Movimientos; UPDATE STATISTICS Asientos;
SELECT COUNT(*) AS movimientos, MIN(RegistradoEl) AS desde, MAX(RegistradoEl) AS hasta FROM Movimientos;
