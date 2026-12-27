# The client

For now, one program: a reader that watches DARK SOULS: REMASTERED while it is played and says what happens: deaths, maps, fights against
bosses and how they end. It opens the game with the right to read and no other, so it cannot change the game. Play offline: it pauses
while the game looks online.

The game's EULA forbids modifying and reverse engineering it. Reading its memory may count, so use this at your own risk.

Opened with a double click, it asks for a challenge code, reads there how many deaths and attempts the challenge allows, and gives a link
where anyone can watch the run on the public site. It watches only those limits: the other rules are the player's to keep.

```sh
dotnet test client/Client.slnx
dotnet run --project client/Reader                                             # watches the game
dotnet run --project client/Reader -- --record session.jsonl                   # and records what it sees
dotnet run --project client/Reader -- --replay session.jsonl --attempts taurus-demon=5
dotnet run --project client/Reader -- --simulate 1 --code <code> --server ws://localhost:8080
```

- **A recording** holds everything the reader saw, so a session in the game becomes a test without it. It has no names in it.
- **The limits** say when a run has failed. They come from the challenge when there is a `--server`; `--deaths` and `--attempts` go before. Nothing is done to the game or to a save.
- **A run** (`--code`) is kept on disk event by event, and sent when there is a server ([the contract](../contract/run/README.md)).
  `--resume` goes on with one. What happens while the reader is closed is not seen.
- **`--simulate`** plays a made-up game through all of this. Such a run says it is simulated.

`SaveVault` puts the player's save away during a run and gives it back. It is only tested on made-up files, and no option uses it yet.

To make the program as one file that needs nothing installed:

```sh
dotnet publish client/Reader -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -o client/dist
```

Requires Windows and the .NET 10 SDK. Where the game keeps things was learned from [DSAP](https://github.com/tathxo/DSAP) (MIT,
Copyright (c) 2024 ArsonAssassin; notice in [`data/licenses/DSAP-MIT.txt`](../data/licenses/DSAP-MIT.txt)). Which flags mark a fight
(`Reader/fights.json`) comes from the game's own event scripts, and is confirmed in play for Asylum
Demon and Taurus Demon only: `Reader.Tests/sessions` holds those two sessions.
