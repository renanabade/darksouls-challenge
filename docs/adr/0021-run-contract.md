# 21. A run is a numbered list of events

- Status: accepted
- Date: 2026-12-24

## Context

A client that reads the game will report a run while it is played: deaths, maps, fights, the end. The connection will drop, and the client
or the server may restart halfway, but no death may count twice or go missing. The client is in C#, the server in Java and the site in
TypeScript, so the format needs one definition that none of them owns.

## Decision

- **A run is its events, numbered from 1 without gaps.** The server stores each number once and answers with the last one it holds. Sending
  again is therefore always safe, and resuming is asking for that number.
- **The client makes the run's id and keeps its events on disk.** A run can start and go on with no connection at all.
- **A death carries the total,** not "one more", so the count is right even when the client missed one.
- **The client also makes a secret key,** which the run's first events set. Playing needs no account, and the id alone, which the link to watch
  shows, does not let anyone write.
- **An attempt is an event of its own,** because the manual counts fights begun, not deaths. Fleeing from Asylum Demon when
  first met is the way the game goes on, so another event says that fight was none. A place is a map, all the game tells.
- **A run says whether it comes from the game or from the simulator,** so a simulated one can be kept off the ranking.
- **The contract is a page and a file of examples** in [`contract/run/`](../../contract/run/README.md). Each language writes its own types by
  hand and is tested against the same examples.

| Considered                      | Why not                                                                                             |
| ------------------------------- | --------------------------------------------------------------------------------------------------- |
| An id per event instead         | Removes duplicates, but does not show a gap, nor where to go on from                                |
| Sending the whole state         | Simple to resume, but loses when things happened, which the live page and the history need          |
| JSON Schema with generated code | A generator for each of three languages, for a dozen small types; and it cannot say what counts as new  |
| Protobuf                        | Smaller messages, which a run does not need, and unreadable in the browser's tools                  |

## Consequences

- The manual does not say yet that fleeing from Asylum Demon is no attempt: its text is locked with the generator's version, so that waits
  for the next one.
- An event stored wrong stays wrong: there is no correction, only a new run.
- A client that loses its file cannot go on with that run, and starts another.
- These runs are apart from the ranking's, which are still the player's own word (ADR 0015).
- The events are the client's word too. The contract keeps honest players' runs whole; it does not stop a forged client.
