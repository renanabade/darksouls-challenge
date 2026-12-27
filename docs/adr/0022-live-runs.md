# 22. Live runs over WebSocket, from the server's own database

- Status: accepted
- Date: 2026-12-24

## Context

A client sends a run's events while it is played ([ADR 0021](0021-run-contract.md)), and anyone with the link should see them at once. The
server is one process beside a PostgreSQL. Few people will watch at a time.

## Decision

- **Two WebSockets:** one where the client writes, one where pages only listen. Both speak the run contract.
- **An event is stored before it is acknowledged or shown.** The rows are the truth: `(run, number)` is the primary key, and a lock on the
  run makes two connections of the same run take turns.
- **Whoever watches reads from the database what it lacks.** A new event only wakes the watchers. So a page that arrives late, or comes
  back, needs no special case, and the order holds.
- **No account.** The run's key writes, its link watches. Only its SHA-256 is stored: the key is random, so a slow hash adds nothing.
- **Live runs stay out of the ranking,** in tables of their own, and say whether a simulator made them.
- **The simulator is the client itself with a made-up game,** so all but the reading of memory is the same code as in play.

| Considered                      | Why not                                                                                          |
| ------------------------------- | ------------------------------------------------------------------------------------------------ |
| Server-sent events for pages    | Would do, as pages only listen; but a second protocol beside the one the client needs           |
| STOMP, with Spring's broker     | Topics and subscriptions for what is one list per run, and the C# client would need a library    |
| A message broker now            | Nothing to tell yet beyond this process. It comes with what must happen after a run              |
| Sending the event itself        | Saves a query per watcher, and needs its own answer to every gap                                 |

## Consequences

- One query per watcher and event. With at most 200 watchers a run, and an event every few seconds, that is little.
- Who watches is known only in memory: a second server would not wake the watchers of the first.
- **It does not work on the hosted site yet.** The Worker ([ADR 0020](0020-always-on-origin.md)) rebuilds every answer and gives up after 20
  seconds, which breaks a WebSocket, and nothing sends pings to keep a quiet one open through a proxy.
- Anyone can store a run, within the limits per address and per run. Nothing deletes old ones yet.
