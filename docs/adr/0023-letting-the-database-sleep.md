# 23. Letting the database sleep

- Status: accepted
- Date: 2026-12-27

## Context

Neon bills the database while it is awake, and puts it to sleep after five minutes without a query. Its free plan gives 100 CU-hours a
month, which is about 400 hours at the smallest size, and a month has about 730. Since the always-on origin (ADR 0020) a server runs all
day, and it looked at the job table every 5 seconds, so the database never slept: about 90 CU-hours went in the first 15 days with almost
nobody playing. The connection pool alone would have kept it awake too, by touching its idle connections every two minutes.

## Decision

- **The worker looks at the table when told to, and once an hour.** A request that queues a job already signals the worker of its process.
  Asking about a job that is still queued signals it too, so a job left by a process that died runs as soon as its player's page asks
  again. The hourly look is for jobs nobody waits for.
- **The pool keeps no idle connection.** Each closes after about a minute without use.

This replaces the 5-second poll ADR 0020 mentions. The queue itself is as ADR 0014 describes.

| Considered                      | Why not                                                                                            |
| ------------------------------- | -------------------------------------------------------------------------------------------------- |
| Cloudflare D1 (SQLite)          | Reached over HTTP or from a Worker, not JDBC: the data access, the queue and the tests are rewritten |
| PostgreSQL on the home server   | The spare container would lose the database exactly when it is needed                              |
| A paid plan                     | Pays for a database that is awake for nobody                                                       |
| `LISTEN`/`NOTIFY`               | Needs a connection held open, which is what is being avoided                                       |

## Consequences

- With nobody playing, the hourly look keeps the database awake some 2 hours a day: about 15 CU-hours a month at the smallest size.
- The first query after a sleep waits for the database to wake, and for a new connection.
- Whatever calls `/api/health` on a timer wakes the database each time, because it runs a query. A monitor should ask rarely.
