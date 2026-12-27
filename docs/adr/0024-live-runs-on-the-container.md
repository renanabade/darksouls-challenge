# 24. Live runs on the hosted site, in the container

- Status: accepted
- Date: 2026-12-27

## Context

Live runs ([ADR 0022](0022-live-runs.md)) did not work on the hosted site. The Worker rebuilt every answer, which breaks a WebSocket, and
two servers may answer ([ADR 0020](0020-always-on-origin.md)), while who watches is known only in the memory of one.

## Decision

- **Everything under `/api/live/` goes to the container,** never to the home server, and its answer is passed on untouched. There is one
  container, so a player and those who watch always meet.
- **The server tells a watching page every 30 seconds how far the run is,** so that no proxy on the way takes the connection for dead. It is
  a message of the contract and not a ping, because a ping is answered by the first proxy and goes no further.
- **After 30 minutes with nothing happening the server lets go.** The page offers to keep watching, and the client connects again by itself
  when it has something to send.

| Considered                              | Why not                                                                                       |
| --------------------------------------- | --------------------------------------------------------------------------------------------- |
| The home server first, as for the rest  | When it fails halfway, half of the people move to the container and no longer see each other   |
| A Durable Object that passes events on  | A second place that knows about runs, in another language                                      |
| A broker between the two servers        | Right with more servers. Today there is one that matters                                       |

## Consequences

- An open connection keeps the container awake, at about 0.027 USD an hour once the hours the plan includes are spent.
- The first connection after a sleep waits for the container to start. The client and the page try again until it answers.
- A deploy restarts the container and cuts the connections. Nothing is lost: both sides connect again, and the events are stored.
