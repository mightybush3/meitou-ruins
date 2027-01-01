# [Meitou-Client] Ruins

**Requires the Meitou client. This is not a vanilla Kenshi mod.**

Wiped-out NPC towns, faction bases and outposts slowly fall into ruin, and their loot is left on the ground. For
[Meitou](https://github.com/VlcekM/MeitouClient) 0.53.0 or later, the open-source reimplementation of the Kenshi engine by VlcekM.

Checked by automated tests without the game window, on a test save, with Meitou 0.53.0, 0.57.0 and 0.60.0.
**Not yet tried in game.**

## About this project: AI made

All of the code in this repository was written by AI, and it's heavily vibe coded. Most of the ideas, design and
balancing are mine.

It's 100% open source. Anyone, human or otherwise, is free to use it, change it and build on it under the terms in
[LICENSE](LICENSE).

Two favors I'd ask, though they aren't conditions:

- **Credit me** with a link to this repository if you use my ideas.
- **Show me what you make.** Open an issue here with a link, so I can follow your progress.

If you can do what the AI and I are doing, but 10x better, please do. I'd love to see it.

## Install

**Before you begin:** you need Kenshi and [Meitou](https://github.com/VlcekM/MeitouClient) 0.53.0 or later. Make a copy of your
save: buildings that fell into ruin stay ruins, also without the mod.

1. Close the game and the Meitou launcher.
2. Open the [Releases page](../../releases) of this repository and download the newest `Meitou-Client-Ruins-<version>.zip`. It is
   under **Assets**. Do not take "Source code" from that list: it is not the finished mod.
3. Open the ZIP and drag the folder `MeitouRuins` into the `mods` folder of Kenshi. To find that folder, right-click Kenshi
   in Steam and choose **Manage > Browse local files**.
4. Check that you now have the file `mods\MeitouRuins\MeitouRuins.mod`. If there is one more folder in between,
   move the inner folder up.
5. Start the Meitou launcher, open **Mods** and make sure that **MeitouRuins** is ticked.
6. Press **Main menu**, or **Play** if there is no such button. Then load your save in the game. Do not press **Continue** this
   first time: an older launcher then starts the game without the new mod.

The mod runs if its settings are in the game under **Settings > Mods**.

On a server, the server and every player need this same download.

### Update

1. Close the game and the Meitou launcher.
2. Delete the folder `MeitouRuins` in the `mods` folder.
3. Put the new folder in its place. The mod stays ticked and keeps its settings.

[CHANGELOG.md](CHANGELOG.md) lists what changed in each version.

### Remove

Close the game and the launcher, then delete the folder `MeitouRuins` from the `mods` folder. This is safe for saves: ruins already
made are ordinary ruined buildings in the save and stay, and so does the loot on the ground. The mod's own data in the save is
ignored without it.

### Build it from source

You can also build the mod yourself: see [Build and check](#build-and-check). That makes the folder `out/MeitouRuins`. Use it in
step 3 instead of the folder from the ZIP.

## What it does

- A settlement that the game has marked as **wiped out** for **30 game days** starts to decay: **2 buildings every 2 game
  hours**, in an order fixed by the world seed.
- Before a building falls, the items in its containers and on its display slots are put on the ground.
- Decay only happens while the town is loaded (near you). It does not catch up for time spent away.
- Towns already wiped out when the mod is installed get their 30 days from the first time the mod sees them.
- If the town comes back to life, the decay stops. A later wipe starts a new 30 days.

Updating from 0.1.0: a town whose wait is already running now waits until its 30th day, also one that has started to fall.
If you changed the number of days, your number stays. The exception is 14, the old default: the game does not store a
default, so set 14 again if you want it.

## What happens to the contents

- What was in the containers and on the displays of a fallen building lies on the ground where it stood, or just beside its
  old place. It **stays there** when you walk away and through saving and loading, also with the mod removed. (Things you
  drop yourself are destroyed by the game once you are about 1 km away. In 0.1.0 that happened to this loot too; what 0.1.0 already left out is not rescued.)
- It lies on the lowest floor of the house. Where no floor is found, or the ruin has lost that floor, a thing can hang in the
  air or lie under a floor: hold Alt to see the names and pick it up. In a house dug into a hill, it can lie on the hillside.
- Most of it is **nobody's**: picking it up is no theft, also where taking it out of the dead town's containers would have been.
- **Known faults in 0.1.1.** The next version fixes both.
  - Goods from a shop can still belong to the shop when they lie on the ground. Taking them can then count as theft.
  - What was in the town's own workbenches and machines is not put on the ground.
- Otherwise it is like anything lying around. Characters and animals can pick it up or eat it, and an admin's command that
  clears dropped items removes it. A thing you pick up and drop again stays too, unless it joined a stack you already
  carried; then the game treats it like anything else you drop.
- When a town in the same map area changes hands, the game clears everything lying loose there, this loot and your own.
- Apart from that the game never removes this loot, so the mod limits it: a building waits, with everything still in it, while its
  contents would bring the loot lying in the whole world above the game's "Dropped items kept" setting (1024 stacks unless you
  change it, at most 4096). Pick some up, or raise the setting, and it falls.
- On a server, the 24 real hours after which dropped items go (one hour for severed limbs, item function 17) do not apply to
  this loot. An admin clearing corpses still removes severed limbs, these included.

## What it leaves alone

- **Camps and nests.** They are rebuilt as areas load.
- **Anything a player owns** (bought, taken over or leased buildings), and whole towns that belong to a player.
- **Towns that a world state can bring back**: any town with a world-state override version, or already switched to one. This is
  deliberately strict: with the game's own data it excludes 222 of 336 settlements, including 35 of the 46 towns (The Hub,
  Squin, Blister Hill and most other large ones).
- **Towns with a unique resident**, on servers that respawn unique characters.
- Buildings the game has no ruined model for. They stay standing, with what is in them.

## Settings

On the Settings screen's Mods page:

| Setting | Default |
|---|---|
| Days a town stays wiped out before it falls into ruin (1 to 365) | 30 |
| Buildings ruined at a time | 2 |
| Game hours between those | 2 |

## Build and check

Copy `Local.props.example` to `Local.props` and set the Meitou version folder (only tests and checks need it).

```sh
dotnet build MeitouRuins.csproj -c Release          # out/MeitouRuins/
dotnet test tests/MeitouRuins.Tests.csproj -c Release
MEITOU_GAME_DIR=<version folder> tools/fixture/run.sh <empty work folder> <save folder>...
meitou-tools fcs data/MeitouRuins.mod
```

`run.sh` uses `MEITOU_GAME_DIR` for everything, whatever `Local.props` says. The unit tests use `MeitouGameDir` (in
`Local.props`, or in the environment without that file); for another version add `-p:MeitouGameDir=<version folder>`.
`run.sh` copies each save and runs `meitou-tools mod-check` with the mod alone and with a scripted fixture that flags a town
wiped out, fast-forwards the clock and checks what falls. `tools/runner` saves a world after ruins and loads it again without
the mod, and counts what a town held after walking away, saving and loading.

## Layout

| Path | What |
|---|---|
| `src/` | The mod |
| `data/MeitouRuins.mod` | Header only, so the game lists the mod and shows its description |
| `tests/` | Unit tests for the detection rules, the schedule and the saved state |
| `tools/fixture/`, `tools/runner/` | Headless checks |

## Licence and credits

Copyright (C) 2026-2027 mightybush3

GPL-3.0-or-later (`LICENSE`), the same as the [Meitou client](https://github.com/VlcekM/MeitouClient) by VlcekM. Kenshi is by Lo-Fi Games; this project is
not affiliated with them and ships none of their assets.
