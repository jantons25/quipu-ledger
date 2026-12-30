# Quipu Ledger

A double-entry ledger and transfers API in .NET 10 and SQL Server 2025. It is built around the three things that go wrong with money: paying twice, spending what isn't there, and rewriting history.

A *quipu* is the knotted cord the Incas used to keep accounts.

## What it guarantees, and how it is proven

| Guarantee | Mechanism | Test |
|---|---|---|
| Debits always equal credits | Every entry is checked before it is written | `AsientoPruebas`, and the audit re-adds the whole ledger |
| A retry never pays twice | Unique index on (user, `Idempotency-Key`), inserted before any balance moves | 100 identical requests at once → 1 transfer, 100 identical responses |
| No overdraft | Row locks in a fixed order, plus a `CHECK` constraint | 100 requests of 3.00 against 100.00 → exactly 33 succeed |
| History cannot be edited | SQL Server append-only ledger tables | `UPDATE` and `DELETE` as `sa` are rejected by the engine |
| Every payment is announced | Transactional outbox, at-least-once delivery | Failure and crash-in-the-middle tests |

Tests run against a real SQL Server, not an in-memory substitute.

## Performance

Measured on a laptop (i7-13620H, 16 GB shared with other work) with 1,000,000 movements over 2,000 accounts. SQL Server limited to 1.4 GB. Warm cache, average of 10 runs after discarding the slowest.

**One month of account statement, before and after the covering index:**

| Account | Rows | Before | After | Logical reads |
|---|---:|---:|---:|---:|
| Ordinary | 38 | 5.68 ms | **0.31 ms** | 3,187 → 130 |
| Busy merchant | 4,127 | 130.67 ms | **55.13 ms** | 29,084 → 5,635 |

Before, the plan did an index seek for *every* movement of the account, one lookup each into the table, and a sort. After, it is a single ordered range seek; the opening balance is one row.

**Load:** 20 concurrent users for 20 s, 80 % statements and 20 % transfers, everything in one Docker network. One run per row:

| | Requests/s | Statement p95 | Transfer p95 | Time readers spent blocked |
|---|---:|---:|---:|---:|
| Locking reads | 570 | 37 ms | 190 ms | 18.8 s |
| Row versioning (RCSI) | 632 | 34 ms | 165 ms | **0** |

No failed requests, and the ledger still balanced afterwards. [ADR 003](docs/adr/003-indice-y-lectura-por-versiones.md) tells how the first measurement pointed at the wrong culprit.

## Run it

You need the .NET 10 SDK and Docker.

```bash
docker compose up -d --wait
dotnet run --project src/Quipu.Api -- --migrar   # creates the database and the demo users
dotnet run --project src/Quipu.Api               # http://127.0.0.1:8020
```

Demo users: `ana` and `luis` (customers), `olga` (teller), `adela` (auditor). The local password is in `appsettings.Development.json`.

```bash
dotnet test        # starts its own SQL Server with Testcontainers
```

To reproduce the measurements, load `bench/sembrar.sql` into a freshly migrated database, then run `bench/estado.sql` with `sqlcmd` and `bench/carga.js` with k6.

## Design

One deployable with a folder per module: `Libro` (ledger), `Transferencias`, `Eventos` (outbox), `Seguridad`. Transfers never touch a balance directly; they ask the ledger, which is the only writer.

- [ADR 001: append-only ledger tables](docs/adr/001-libro-inmutable.md)
- [ADR 002: idempotency and outbox](docs/adr/002-idempotencia-y-eventos.md)
- [ADR 003: covering index and row versioning](docs/adr/003-indice-y-lectura-por-versiones.md)

## Known limits

- All deposits lock the same cash account, so they are serialised.
- Outbox delivery is at least once; receivers must recognise repeats.
- One currency per transfer. There is no exchange.
- This is a portfolio project with invented data. It has not been reviewed for real money.
