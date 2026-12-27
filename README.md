# Meitou Ruins

**Requires the Meitou client. This is not a vanilla Kenshi mod.**

Wiped-out NPC towns, faction bases and outposts slowly fall into ruin, and what was inside is left on the ground. For
[Meitou](https://github.com/VlcekM/MeitouClient) 0.53.0 or later, the open-source reimplementation of the Kenshi engine by VlcekM.

Checked headlessly against a test save. **Not yet tried in game.**

## About this project: AI made

All of the code in this repository was written by AI, and it's heavily vibe coded. Most of the ideas, design and
balancing are mine.

It's 100% open source. Anyone, human or otherwise, is free to use it, change it and build on it under the terms in
[LICENSE](LICENSE).

Two favors I'd ask, though they aren't conditions:

- **Credit me** with a link to this repository if you use my ideas.
- **Show me what you make.** Open an issue here with a link, so I can follow your progress.

If you can do what the AI and I are doing, but 10x better, please do. I'd love to see it.

## What it does

- A settlement that the game has marked as **wiped out** for **14 game days** starts to decay: **2 buildings every 2 game
  hours**, in an order fixed by the world seed.
- Before a building falls, the items in its containers and on its display slots are put on the ground.
- Decay only happens while the town is loaded (near you). It does not catch up for time spent away.
- Towns already wiped out when the mod is installed get their 14 days from the first time the mod sees them.
- If the town comes back to life, the decay stops. A later wipe starts a new 14 days.

On a server, the game itself removes some dropped items (those with item function 17) after one real hour, and that applies to
loot this mod drops too.

## What it leaves alone

- **Camps and nests.** They are rebuilt as areas load.
- **Anything a player owns** (bought, taken over or leased buildings), and whole towns that belong to a player.
- **Towns that a world state can bring back**: any town with a world-state override version, or already switched to one. This is
  deliberately strict: with the game's own data it excludes 222 of 336 settlements, including 35 of the 46 towns (The Hub,
  Squin, Blister Hill and most other large ones).
- **Towns with a unique resident**, on servers that respawn unique characters.
- Buildings the game has no ruined model for. They stay standing and empty.
- If the ground holds too many dropped items to take a building's contents, that building waits, so nothing is deleted.

## Settings

On the Settings screen's Mods page:

| Setting | Default |
|---|---|
| Days a town stays wiped out before it falls into ruin | 14 |
| Buildings ruined at a time | 2 |
| Game hours between those | 2 |

## Install

1. Close Meitou.
2. Copy `out/MeitouRuins` to your Kenshi `mods` folder.
3. Enable **MeitouRuins** in the Meitou launcher.

**Removing it** is safe for saves: ruins already made are ordinary ruined buildings in the save and stay. The mod's own data in
the save is ignored without it. Back up saves before trying any mod: ruins are not undone.

## Build and check

Copy `Local.props.example` to `Local.props` and set the Meitou version folder (only tests and checks need it).

```sh
dotnet build MeitouRuins.csproj -c Release          # out/MeitouRuins/
dotnet test tests/MeitouRuins.Tests.csproj -c Release
MEITOU_GAME_DIR=<version folder> tools/fixture/run.sh <empty work folder> <save folder>...
meitou-tools fcs data/MeitouRuins.mod
```

`run.sh` copies each save and runs `meitou-tools mod-check` with the mod alone and with a scripted fixture that flags a town
wiped out, fast-forwards the clock and checks what falls. `tools/runner` saves a world after ruins and loads it again without
the mod.

## Layout

| Path | What |
|---|---|
| `src/` | The mod |
| `data/MeitouRuins.mod` | Header only, so the game lists the mod and shows its description |
| `tests/` | Unit tests for the detection rules, the schedule and the saved state |
| `tools/fixture/`, `tools/runner/` | Headless checks |
| `docs/phase2-claim-and-release.md` | Design only: claiming, releasing and repairing ruins |

## Licence and credits

GPL-3.0 (`LICENSE`), the same as the [Meitou client](https://github.com/VlcekM/MeitouClient) by VlcekM. Kenshi is by Lo-Fi Games; this project is not
affiliated with them and ships none of their assets.
