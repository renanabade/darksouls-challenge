# The run contract, version 1

What a client that watches the game and the server say to each other while a run is played. The Java side is
`core/src/main/java/com/renanabade/darksouls/core/run`. [`examples.json`](examples.json) holds messages to accept, messages to refuse, and
which events count as new: every implementation is tested against that one file, so they cannot drift apart unnoticed.

Every message is one JSON object with a `type`. An unknown `type` is refused; an unknown field is ignored.

## Messages

| `type`     | From   | Fields                   | Meaning                                                                                      |
| ---------- | ------ | ------------------------ | -------------------------------------------------------------------------------------------- |
| `hello`    | client | `contract`, `run`, `key` | First on every connection: the contract's version, the run's id (a UUID) and its key         |
| `events`   | both   | `events`                 | From 1 to 100 events of that run, in a row by number. The server sends them to who watches   |
| `received` | server | `through`                | Answers both: every event up to this number is stored; 0 is none. Who watches gets it too, now and then, only to keep the connection open |
| `refused`  | server | `reason`                 | The server will not take this, sending it again would not help, and it closes the connection |

## Events

Every event has a `type`, a `number` and `at`, the client's clock in UTC (ISO 8601). `at` is to show, never to order by.

| `type`          | Fields                   | Meaning                                                                                            |
| --------------- | ------------------------ | -------------------------------------------------------------------------------------------------- |
| `started`       | `code`, `mode`, `source` | Always event 1. `mode`: `enforce` or `observe`. `source`: `game` or `simulator`                    |
| `death`         | `deaths`                 | The run's total so far, this death included                                                        |
| `map-entered`   | `map`                    | A map as the game's files name it, `m10_01`. It may hold more than one area                        |
| `fight-started` | `boss`                   | An attempt against a boss, an id of `data/ds1/bosses.json`, unless `fight-escaped` ends it          |
| `fight-lost`    | `boss`                   | The fight is over and the boss lives: the player died, went away or left the game                  |
| `fight-escaped` | `boss`                   | The player fled alive where the game means them to (Asylum Demon, first met): not an attempt        |
| `boss-defeated` | `boss`                   | An id of `data/ds1/bosses.json`                                                                    |
| `rule-broken`   | `rule`                   | The rule's number in the manual                                                                    |
| `ended`         | `outcome`                | Always the last event. `finished`, `failed` (a rule ended the run) or `abandoned` (the player did) |

A death that `data/ds1/scripted-deaths.json` marks `countsAsDeath: false` is not sent.

## Numbers, and sending again

- The client numbers the events of a run from 1, without gaps, and writes each to disk **before** sending it. After a restart it goes on
  from there, never from 1.
- The server stores each number of a run once. A number it already holds is ignored: the first one stays.
- When a message begins after a gap, the server stores nothing from it.
- Either way it answers `received` with the last number it holds, and the client goes on from the next one.

So after a lost connection the client sends `hello`, reads `received`, and sends what is missing. It needs no memory of what arrived.

## Versions

A new event, or a changed meaning, makes a new version. A new field that can be ignored does not. The server refuses a `hello` with a
version it does not speak.

## Where

| WebSocket               | For                                                                                            |
| ----------------------- | ---------------------------------------------------------------------------------------------- |
| `/api/live/play`        | The client. It says `hello` and sends `events`                                                 |
| `/api/live/watch/{run}` | Anyone with the run's id. It says nothing, and gets `events`: all there are, then each new one |

The key is 32 to 128 characters that the client draws at random and keeps with the run's events. The first events of a run set its key,
and from then on nobody writes to it without that key. The id is no secret: it is in the link to watch. A run nobody has sent yet can
already be watched, and is silent until it begins.
