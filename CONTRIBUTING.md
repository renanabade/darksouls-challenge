# Contributing

Thanks for your interest. This is a young project with one maintainer; issues and pull requests are welcome, and small, focused
changes are the easiest to review.

## Before you start

- **Bugs and wrong game facts:** open an issue with the template. For a game fact, say where it comes from (the game, a script, a test
  in play); facts are never taken from memory.
- **New orders or bigger changes:** open an issue first, so we can agree on the design before you write code.
- Everything in the repository is in English: code, docs, commit messages, issues.

## Development

Requires JDK 21 and Node 24. The README says how to build and test each part.

The domain core (`core/`) knows no framework and no database, and reads the data set only through `RawDataSet`.

## The data set

`data/ds1/` must not be edited by hand. Its contract is `data/ds1/SCHEMA.md`. If a fact in it is wrong, open an issue with the evidence.

## How work is split

The project follows [GitHub Flow](https://docs.github.com/en/get-started/using-github/github-flow): `main` always works, and everything
reaches it through a short-lived branch and a pull request.

| Level        | What it is                                             | Example                                  |
| ------------ | ------------------------------------------------------ | ---------------------------------------- |
| Milestone    | Something a player or a reader can notice, when done   | Live runs                                |
| Issue        | One problem or one step, with what "done" means        | Store a run's events once                |
| Pull request | One issue, or a part of it that works by itself        | `feat/server-run-events`                 |
| Commit       | One change that builds and passes the tests            | `feat(server): store a run's events once` |

- Split by behaviour, not by layer: a thin piece that works from end to end before a whole layer that nothing uses yet.
- A pull request that needs "and" in its title is probably two. Above some 400 changed lines, generated files and test data aside, look
  for a place to cut.
- A fix found on the way gets its own branch, unless the work cannot go on without it.

**Done** means: tests cover it, CI is green, and the docs and ADRs say what is now true. A bug's test fails without the fix.

## Branches

`<type>/<what>`, from an up-to-date `main`, in lower case with hyphens: `fix/generation-queue`, `feat/run-contract`. The type is that of
the commits. Nobody pushes to `main`. A branch goes away once merged.

## Commits

[Conventional Commits 1.0](https://www.conventionalcommits.org/en/v1.0.0/):

```
feat(core): validate closed merchants

Optional body explaining why, with lines of at most 100 characters.

Closes #12
```

The subject is in the imperative, with no full stop, and aims at 72 characters. `!` after the scope marks a breaking change, and the body
says what breaks.

| Type       | For                                             |
| ---------- | ----------------------------------------------- |
| `feat`     | Something new for whoever uses it               |
| `fix`      | Something that was wrong                        |
| `perf`     | The same, faster or with less                   |
| `refactor` | The same behaviour, written better              |
| `test`     | Tests only                                      |
| `docs`     | Documentation and ADRs only                     |
| `build`    | Dependencies, Maven, npm, the image             |
| `ci`       | GitHub Actions                                  |
| `chore`    | Upkeep that fits nowhere above                  |
| `revert`   | Undoes a commit, and names it                   |

| Scope      | Part                                                      |
| ---------- | --------------------------------------------------------- |
| `core`     | The domain: graph, validator, generator, run contract     |
| `cli`      | The command line                                          |
| `server`   | The API                                                   |
| `web`      | The site                                                  |
| `client`   | The desktop client, in C#                                 |
| `contract` | The format in `contract/`, when it changes                |
| `data`     | The data set                                              |
| `deploy`   | The Worker and the hosting                                |
| `deps`     | Dependency updates (`deps-dev` for development only)      |

Leave the scope out when a change belongs to no single part. A new part of the repository adds its scope here and in
`.github/check-commits.sh`, which CI runs on every pull request. To run it yourself:

```sh
bash .github/check-commits.sh origin/main..HEAD
```

## Pull requests

1. The title follows the same format as a commit. Fill in the template: what changed, why, and how it was tested.
2. CI must be green.
3. Pull requests are merged by rebase, so every commit lands on `main` as written: tidy them up before asking for a review.

Everything here is public from the moment it is pushed, on any branch. No secrets, private addresses or personal data, and no game files.

A change to what the generator draws bumps its version in the same pull request, and replaces the reference files in
`core/src/test/resources/references/`: they are what makes "same code, same challenge" a tested promise.

## Decisions

Architecture decisions are recorded in [`docs/adr/`](docs/adr). If your change makes one, add an ADR to the pull request, with the next
number: status, date, context, decision, what else was considered, and consequences. An accepted ADR is not rewritten; a new one
supersedes it, and the old one's status says which.

## Versions

Releases follow [Semantic Versioning](https://semver.org/) and are tagged `vX.Y.Z` on `main`, with notes on GitHub Releases. Three other
versions move on their own: the generator's and the data set's, which a challenge code carries, and the run contract's.

## Licenses

By contributing you agree that code is licensed under [MIT](LICENSE) and data under [CC BY-SA 4.0](data/LICENSE). Do not add game
files, game text (descriptions, dialogue) or code copied from other projects.
