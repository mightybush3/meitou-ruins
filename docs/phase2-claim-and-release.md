# Phase 2 and 3: claim ruins, release them, repair them (design only)

**Requires the Meitou client. This is not a vanilla Kenshi mod.**

Nothing here is built. It comes from reading the decompiled Meitou 0.50.0 assemblies and the installed mods' files (read only).
Statements marked *(to verify)* have not been run.

## Decisions

Recorded from the user.

### Claiming

1. **Who can be claimed.** A settlement whose "wiped out" flag is set can be claimed. Claiming halts its decay.
2. **Claim condition.** The town is wiped out **and** no hostiles are within a short radius, measured from the settlement's
   buildings, not from the town's whole area. A hostile is alive, conscious and hostile to the player (or aggressive).
   **Animals count**: ruins overrun with creatures have to be cleared. Passive animals do not block. The radius is a config value.
3. **Claiming is free.** The reward is earned by clearing hostiles and repairing.
4. **Claiming does not touch the player's characters.** No squad reassignment and no "base" squad.
5. **Phase 1 stays strict.** When the game later brings a town back under another owner, the player can clear it again and
   claim it.
6. **One building at a time**, with a "Claim all" shortcut.

### Building in a ruin

7. **The game's "another town" block stays.** A ruined town or outpost must be claimed before the player can build in it.
8. **One claimed building unlocks the whole old town area**, not just the ground near the claimed buildings.
9. **New construction founds no outpost** in a claimed ruin until the counted total reaches 4, although this affects
   player-built structures. It is a second small patch.

### Small and large claims

10. **The threshold is 4 buildings in one place** (one settlement or ruin cluster).
    - **Small claim, 1 to 3:** no raids and no official outpost.
    - **Large claim, 4 or more:** an official player outpost. It draws raids and is subject to everything a player-made outpost
      can undergo, including being turned into a town.
11. **What counts** (approved, with the split under "Counting"): a building with an interior that is not a wall, gate, turret or
    furniture, whether claimed or built by the player inside the claim's area. Claim 3, build a 4th, and the claim is promoted.
    Demolishing it demotes the claim.
12. **What never counts.** Walls, gates, turrets and other defences.
13. **Held buildings always count.** A claimed or player-built building never turns into a ruin while the claim is held, and
    phase 1 decay never touches a claimed building. It can decay only after release, when the place is unowned and wiped out.
14. **Demotion.** A large claim that falls to 3 or fewer (release, partial release, demolition) stops being an official
    outpost and stops drawing raids.
15. **Except a Fiefdom town.** If it was made into a town, the demotion is refused. "Abandon" is refused too until town status
    is removed. A clear warning says that a Fiefdom town with 3 or fewer buildings **still draws raids**, because Fiefdom made
    it a town: the one exception to the small-claim raid block.

### Raids

16. **Ruins never changes raid strength or frequency.** It only makes a large claim a real outpost, so raids can start.
17. **Installed raid mods take priority.** A mod that scales by outpost size, building count or wealth applies to a promoted
    claim exactly as its author intended. Nothing defaults to stock behaviour unless no mod covers it.
18. **A small claim never draws raids**, even if a mod would target it, for example by counting player-owned buildings. This
    covers **only buildings taken over through a Ruins claim**. Player-built bases, outposts and structures are left alone:
    stock raids and other mods treat them as they always have. The exclusion lifts at 4 or more.
19. **A raid still marching after demotion, with no other player outpost, is ended by the mod**, once a test shows that is safe.

### Release, indicator, repair

20. **Abandoning.** A faction-menu button releases a place after a clear warning. The place goes back to unowned and wiped
    out, so it can be claimed again.
21. **Player-built structures are left standing, unowned**, not demolished.
22. **Contents stay inside the buildings**, claimed and player-built alike. This replaces the original rule that items drop on
    the floor. The warning says the player loses ownership of the buildings and everything inside.
23. **Abandoning and characters.** Characters keep their squads. They lose only their ties to the base (beds, workstation jobs,
    job lists, stay-here orders), wherever they are.
24. **Indicator.** Clicking a building already shows its owner. Preferred: "Wiped-out" next to the town name in that panel.
    Fallback: a mark such as "*" on the settlement's map icon to show it can be claimed.
25. **Phase 3.** Repair ruined houses, using the engine's own construction-site path.

## What the engine gives us

| Subject | Finding | Public? |
|---|---|---|
| Take a building | `FixtureRegistry.TakeOverBuilding(world, key)` gives it to the player, keeps its interior and saves it as taken over. It refuses wall gates and linked walls, and refuses a ruin unless the building is already a property (houses are). | yes |
| Intact claimed house | It becomes an owned **property only**. No `BuildSite` is made (`RegisterTownConstruction` returns early for a complete, undamaged building). A ruined or unfinished one does get a `BuildSite`, with `Town = 0`. | n/a |
| Raid targets | A faction's `TownSite`s, plus player outposts (`PlayerTown` in `world.Buildings.Towns`, not a "twin"). Campaigns have no field that counts buildings. | n/a |
| Create an outpost | `BuildingRegistry.AddTown(position, owner, name)`. | yes |
| Attach a building to it | `BuildSite.Town`, `ForeignTown` and `InNoTown` have public setters. | yes |
| Remove an outpost | `RemoveTown` is internal, but `ConstructionSystem.ReassessTown(world, town)` removes an outpost that has no member buildings. | yes |
| Player construction on open ground | It has no parent, so it joins a nearby outpost or **founds one** (if its record says it creates a player town). Only construction attached to a level building stays outpost-free. | n/a |
| "Another town" block | `PlacementRules.TownBlock`, keyed on a list of town circles. See "Building in a claimed ruin". | yes (static) |
| Damage to buildings | Raiders bash non-gate **walls**, which can be destroyed. No engine path lets a raid damage a house. | n/a |
| Founding an outpost nearby | It absorbs the player's buildings within 8,000 units that are in no outpost, **including claimed ones with a `BuildSite`**, unless `ForeignTown` is set and `InNoTown` is false. | n/a |
| Ownership and decay | Phase 1 skips any building in `PopulationData.PlayerOwnedIn` (the headless fixture checks this). | yes |
| Release a house | `ReturnHouseCommand` is server only and pays money. `PropertyTransfers.Give`, `GiveFixtures` and `RemoveBuilding` are internal. | no |
| Upkeep | Outpost upkeep and raid scaling are server settings. Server house upkeep also charges for owned properties in NPC towns, small claims included. | n/a |

## Claim

**Check, in order.** The site is in scope, `SitePools.Ded` is true, its town is loaded, and no hostile is near. Phase 1's strict
override test is not used here: it would refuse 222 of the 336 settlements.

**Hostile near.** For every living, conscious, non-player character: is it within `R` of any building of the settlement, and is
it hostile?

- `R` defaults to 300 game units (about 30 m), config `claimClearRadius`. Measuring from each building follows the settlement's
  shape. A multiple of the cluster radius would let a squad far out in open ground block the claim.
- Hostile means `AggroSystem.IsEnemy(relations, playerFaction, theirFaction)`, or attacking a player character.
- Animals: many are aggressive without their faction being an enemy, so the check also needs "would attack a person on sight"
  *(to verify: what `IsEnemy` reports for wildlife)*.
- A refusal names what is in the way.

**Unit of claiming.** The threshold only means something if the player can claim some buildings and not others, so claim
**one building at a time** (`AddBuildingActions`, "Claim building"), with "Claim all" as a shortcut. Each is a mod `SimCommand`.
The first claim in a settlement halts decay for the whole settlement, because walls and non-house ruins cannot be taken over.

**Ledger.** Per settlement: claimed building keys, and whether it is promoted. Characters and jobs are not touched.

## Counting

**Place (the claim's area).** One settlement (`TownSite`): the circle of its town radius around its position, the same area
the build permission covers. Wilderness ruins are their own settlement entries. A player-built structure counts only while
there is at least one claim there, and only if it is not part of a separate player-built base.

**Counted set.** A building counts when all of these hold:

- it has an interior (the engine's own "house" test in `TownLevels`);
- it is not a wall gate, not a linking wall piece, and has no gun turret;
- its function is not turret (12), wall (20) or gate (21), and its category is not WALLS or DEFENCE;
- it is not interior or exterior furniture, and not a node;
- it is claimed, or player-built **and complete**.

**Borderline cases** (approved; from the base game data):

| Kind | Examples | Under this rule |
|---|---|---|
| Wall towers | Defensive Wall III to V Tower (have interiors, link with walls) | not counted |
| Gate houses | Defensive Gate II to V (have interiors, flagged as wall gates) | not counted |
| Free-standing towers | moor05 tower (has an interior) | counted |
| Lookout and water towers | Swamp Lookout Tower, Water Tower (no interior) | not counted |
| Guard posts | the "guardpost" record is an invisible node | not counted |
| Sheds and shacks | Small Shack, Old Small Shack | counted |
| Storage | chests, barrels, storage boxes (furniture) | not counted |
| Farms, wells, generators | Cotton Farm, Well, Wind Generator (no interior) | not counted |
| Citadel | Outpost CITADEL lists no interior on its record *(to verify)* | not counted |

Modded buildings follow the same fields.

**When the count changes.** Only on events: claim, release, construction **finished**, building demolished or removed. A
half-built site does not count; a building being dismantled counts until it is gone. Without Harmony, the mod's system notices
by watching the building registry's revision and recounting only when it changes.

**No flip-flopping.** One count, one threshold (4), both directions, evaluated once per tick after the events. Counted
buildings cannot be wrecked while held (next section), so a raid cannot move the count.

## Can raids ruin buildings?

Checked by reading the engine, not by running a raid.

- **Houses and workshops: no.** The raid code targets gate doors and walls only (`AssaultGoals`, `LockSystem.NearestWall`,
  which takes linking pieces that are not gates).
- **Walls: yes, they can be destroyed.** Raiders attacking a player outpost bash a wall when no gate will do, and
  `CombatSystem.StrikeWall` takes its progress to zero and marks it destroyed. Raid Commander's breach teams call the same
  method. This differs from "only gates and doors get hit, and they aren't destroyed". Walls never count, so the threshold is
  unaffected.
- `FixtureRegistry.DamageBuilding` and `SetRuined` are public, so a mod could ruin a building. The engine itself never calls
  `DamageBuilding` in a raid, and no installed mod was found calling either.
- Phase 1 already skips every player-owned building. Phase 2 adds: a claimed settlement does not decay at all.

## Promotion (3 to 4)

1. Stop excluding this place's claimed buildings.
2. `AddTown(settlement position, player faction, settlement name)`. Do **not** set `SaveTemplate` or `SaveInstance`: that makes
   a "twin", which raids skip while the site still belongs to an NPC faction.
3. Give every counted building a `BuildSite` in that outpost (`Town = number`), along with the player's other structures there.
4. Tell the player: "*name* is now an outpost and can be raided."

This is the engine's ordinary outpost list, so stock raids and raid mods see it exactly as a player-built outpost, with no
tuning by Ruins.

**Main technical risk.** Intact claimed houses have no `BuildSite` (table above). An outpost with no member buildings is deleted
the next time the engine refits outposts, and its level is 0. Spike this first, in a headless fixture:

1. **Create the `BuildSite` with `BuildingRegistry.Add`** (public), copying what `RegisterTownConstruction` sets.
2. **Call `RegisterTownConstruction` by reflection** and mark it `meitou town construction`, so it survives a reload.

Also *(to verify)*: outpost membership of a level building survives save and load.

**A player-built base already covers the place.** This should be rare, since the game blocks outpost-making construction near a
town. Recommended: create nothing and join nothing, and keep the claimed buildings excluded.

**A claim made into a Fiefdom town.** At 3 or fewer it is not demoted. The mod reads the outpost's `ModTags["fiefdom"]`
*(to verify: the value for a real outpost made into a town)* and keeps the outpost. Demolition is the engine's action and cannot
be refused; only the demotion is. "Abandon" is refused until town status is removed in Fiefdom.

The warning appears in two places:

- **When the demotion is refused**, as a message: "WARNING: *name* is a Fiefdom town with 3 or fewer buildings. Raids will
  continue, because Fiefdom made it a town. Remove its town status in Fiefdom to stop them."
- **On the claim panel** of every building there, as a row (`AddBuildingRows`) for as long as this is true: "WARNING: Fiefdom
  town, still raided".

Pressing "Abandon" shows: "*name* is a Fiefdom town. Remove its town status in Fiefdom before abandoning it."

## Building in a claimed ruin

**What blocks it today.** The placement preview and the simulation both call `PlacementRules.TownBlock(building, point, towns,
playerFaction, ...)`. The list holds every level town (position, static `TownData.Radius`, static faction) and every player
outpost. Ownership of buildings, the live faction and the "wiped out" flag play no part.

- Inside another town's radius, every building is refused (furniture inside an owned building is allowed).
- Beyond it, out to the larger of 2,000 units and 2.5 radii (1 radius for ruins), only outpost-making buildings are refused.

**Can a small claim unlock building without promotion?** Not in the stock game, and **promotion would not unlock it either**: a
foreign level town that contains the point still blocks, even with a player outpost on the same spot (within 0.9 of its
radius). The minimum is one Harmony patch, and with it no outpost is needed.

**The patch.** A postfix on the public static `PlacementRules.TownBlock`. If the answer is "too close to another town" and the
point is inside a claimed settlement's circle, ask again with that one town removed from the list. Every other town, the road
block and "can't place in a building you don't own" still apply. The preview and the simulation share the method, so one patch
covers both. The mod's system publishes the claimed circles as an immutable list. If the patch cannot be applied, building
stays blocked and the log says why.

**Footprint.** The circle of the town's radius. This is exactly where the engine refuses every building, and is a circle, not
the buildings' outline. The outer ring, where only outpost-making buildings are refused, stays as it is.

**Lifetime.** Permission exists while at least one building there is claimed. After the last claim is abandoned or released,
new placement is refused again. Structures already standing stay, because the check runs only at placement. Claiming again
restores permission.

**The catch: building founds an outpost.** A building on open ground has no parent, so the engine gives it an outpost at once
(`TownFor`; linking walls go through `TownForWalls`). In a small claim that makes a raid target, against decision 10.

| Rank | Option | Effect |
|---|---|---|
| 1 | **Harmony prefix on `TownFor` and `TownForWalls`** (chosen): in a claimed place under 4, new construction joins no outpost | keeps the tiers as decided; the 4th counted building promotes |
| 2 | Let the engine found it, then detach and `ReassessTown` | no extra patch, but an outpost exists for a moment and is announced or saved if interrupted |
| 3 | Leave stock | any outdoor building makes the claim raidable; the small tier only holds while nothing is built outside |

Option 1 is approved (decision 9). Without an outpost, features that depend on one (town building menu, outpost name, some job reach) may not
work there *(to verify)*.


## Keeping a small claim raid-free

Claiming alone needs no extra work: it makes no `PlayerTown` and leaves the site with its NPC faction, so no campaign can
target it. There are two leaks. New construction founds an outpost (see "Building in a claimed ruin"), and an outpost founded
nearby absorbs claimed buildings. For the second, the smallest fix is exclusion, not cancelling raids:

- For every claimed `BuildSite` (ruined houses) and furniture attached to it, set `ForeignTown = Hand.NoTown` and
  `InNoTown = false`. Public, saved by the engine, no Harmony *(to verify: no other effect on repair or transfer)*.
- Intact claimed houses have no `BuildSite` and cannot be absorbed.
- Player-built structures are never flagged.
- At 4 or more, clear the flag and promote.

One limit: campaigns marked "target characters" go after the player's people wherever they are, including inside a small claim.
That is about the characters, not the claim.

## Demotion (4 to 3)

1. Set `Town = 0` on every member that came from the claim or was built in its scope, and restore the exclusion on claimed ones.
2. Call `ReassessTown(world, outpost)`. With no members left, the engine removes the outpost. If the player's own buildings are
   still in it (a merged base), it stays as their base, which is correct.

**A raid already on its way.** When its target outpost disappears, the engine redirects the raid to another player town after
about 0.2 game hours. Raid Commander already handles a lost target. With no other player town, the mod ends it (decision 19) by
calling the private static `PopulationSystem.EndRaid` with "retreated", for campaigns targeting the removed outpost.

**Test before shipping**, headless: start a raid on a promoted claim, demote it, and check that the raid ends, its squads walk
home, nothing is logged as an error, save and reload work, and the thread-count determinism check passes. If any fails, leave
the raid to the engine and report it.

## Raid and outpost mods in the current load order

From `continue-mods.cfg` and the workshop folders, read only. This is a static check: none of these were run with a claim.

| Mod | What it touches | Scales by | Promoted claim | Small claim |
|---|---|---|---|---|
| Raid Commander 1.1.3 | How raids fight and end; adds no raids | nothing (its README: who, how many and how often are unchanged) | same as any outpost | no raid exists to command |
| No raids for small bases | 35 campaigns require outpost level 1 | outpost level | applies; 2 or more houses give level 1 | not a target |
| Campaign mods (40 in total, including UWE, Kaizo, Living World, Dialogue Expanded, Unofficial Patches) | add or change raid campaigns | outpost level (`target tech level`) and number of living player characters (`target population min`) | applies unchanged | not a target |
| Fiefdom 1.0.3 | "Make a town" on an outpost; "Make city property" on owned town buildings | n/a | "Make a town" is offered like for any outpost | city property is a private list inside Fiefdom, not an engine outpost, so raids do not see it |
| Rent & Ruin 0.2.7 | debt collectors for rented houses | rent owed | not triggered (nothing is rented) | not triggered |
| Less Early Raids | 6 new and 3 changed building and research records; no campaigns | research | unaffected by Ruins | unaffected |
| shoddy outpost removal | level data only, no records | n/a | unaffected | unaffected |

- **The outpost-to-town mod is Fiefdom.**
- **No installed mod was found that targets small claims.** The campaign data cannot count buildings. Among code mods, a search
  of the DLLs found no other use of the engine's raid target list or outpost count. A mod that reads owned properties and spawns
  its own attackers would not be stopped by exclusion; none was found.
- Server raid scaling by outposts counts a promoted claim like any outpost.

## Hover and click indicator

In the selected-building panel, the title row is the building's name with the owner faction (`BuildingSelection.HeaderLine`), and
the town name is a separate "Town:" row added by the client. Meitou has no building hover tooltip.

| Rank | Option | For | Against |
|---|---|---|---|
| 1 | **Harmony postfix that appends "(Wiped-out)" to the "Town:" row** (your preferred place) | exactly where you asked | client internal; can break on updates, so it must fail soft to option 2 |
| 2 | **A "Wiped-out · Claimable" row** with `AddBuildingRows`, beside the claim button | public API, exact building | a separate row, not on the town line |
| 3 | **Map mark** with `AddMapMarkers`: a `UiMapMarker` labelled "*" at the settlement | public API, visible without clicking | drawn over the icon; the icon itself cannot be changed |
| 4 | `AddScreenOverrides` to re-caption the row | public API | the panel rows do not appear to be named layout widgets *(to verify)* |

Recommended: 1 with 2 as its fallback, plus 3, which is cheap. The wiped-out and claimable facts must reach the UI through a
small published list owned by the mod's system.

## Release

**Where the button goes.** The faction tab of the `overview` screen:
`AddScreenControls("overview", "FactionInfoPanel", ...)`. It lists claimed places, each with "Abandon". A single claimed
building can also be released from its panel.

**Warning.** `PlayerInterface.Confirm` is internal, so use the mod's own window (`AddWindow`): "Abandon *name*?
You will lose ownership of these buildings and everything inside. The buildings stay standing." Nothing happens until
confirmed.

**Order of work on the tick**

1. Refuse if the place is a Fiefdom town.
2. Cut every character tie (next table).
3. Let out bed and cage occupants; release prisoners (`Fixtures.Release`).
4. Demote if promoted.
5. Remove ownership from claimed buildings.
6. Make player-built structures unowned: `Owner = -1`, `Town = 0`, `ForeignTown = Hand.NoTown` (all public setters).
7. Clear the claim, which ends the build permission. `Ded` was never cleared, so the place is wiped out again; restart its
   decay clock.

**Unowned player construction** is the part to prove: the engine handles `Owner < 0` in places, but whether such a building
keeps its furniture and survives save and load is *(to verify)*. Half-built sites are left unowned too. Phase 1 decays only the
town's own buildings, so player-built structures stay standing for good. They can be claimed again.

**Contents stay inside** (decision 22). Nothing is moved on release, so nothing can be lost in a move. If phase 1 later ruins
a released town building, it puts that building's items on the ground as it does today.

**Dangling references to check** *(all to verify in a headless fixture)*

| State | Where | How to clear |
|---|---|---|
| Permanent jobs at a released station | `CharacterCold.Jobs`, `StuckJobs` | `RemoveJob` command |
| Current orders and fetch targets | `OrderEntry.Site`, `FetchSite` | `StopCommand` |
| Stay-here (`CharacterOrders.Hold`) | character orders | `OrdersCommand(..., Hold, false)` for those holding in the place |
| Squad home and work building | `Squad.HomeBuilding`, AI blackboard, `StoredSquad` | `SetSquadHome(id, null)`, `SetSquadWork(id, null)` |
| Bed use and ownership | fixture occupants, `world.Furniture` | release before removing fixtures |
| `AiSystem.Evict` | for a player squad it **moves the home to another house for sale** | clear the squad home first |
| Machines, shop orders, haul reach | keyed by site or fixture id | drop with the building; check no job still names them |
| Open inventory windows, leases, listings, custom names, Fiefdom city property | per building | close, end or unlist before release |

**Giving the buildings back, ranked**

1. **Reflection into the engine's transfer code** (recommended): `PropertyTransfers.Give` or `FixtureRegistry.GiveHouse` back to
   the town faction. Needs `AccessTools`; if a member is missing, disable the button and keep the claim.
2. **`ReturnHouseCommand`.** Public, but server only, houses only, and it pays the player.
3. **Level reset** through `ApplyTownRuins` or `TownReplaced`. These skip human-owned buildings, so ownership has to go first.

## Repair (phase 3)

**The engine can un-ruin a town building.** When a builder works on a destroyed player-owned town house,
`ConstructionSystem.Touch` turns it into a construction site that needs materials (starting at 40%) and calls
`FixtureRegistry.RestoreTownShell`, which restores its sight blocker and doors. *(Read in the code, not run.)*

The repaired house is an empty shell, and only buildings the engine treats as properties take this path.

1. **Native construction for houses** (recommended). Claim the ruined house, then order builders as for any damaged building.
2. **Mod-run repair for walls, gates and other non-properties**: take materials from storage and call the public
   `Fixtures.SetRuined(world, key, false)` while the building is still unowned.
3. **Harmony so any town ruin becomes a construction site.** Uniform, but the highest upkeep across versions.

## Risks

- **A claimed town can be taken back.** A world-state override or a server boss respawn can clear `Ded` or switch the town.
  Claimed buildings are left alone by the engine's relay, but walls, residents and faction change around them *(to verify)*.
  Keep the claim and warn the player.
- **Phase 1's strict rule** never decays a town with a world-state override: 222 of 336 settlements, including 35 of 46 towns.
- **Multiplayer.** Mod commands and UI state would need replication. Design for single-player first.
- **Harmony is now required** for building permission; earlier drafts needed none for claiming.
- **Reflection and Harmony** break silently when the engine changes: check members at load and disable the feature.
- **Removing the mod.** A promoted outpost stays as an ordinary outpost.

## Build order: spikes

Each spike is a throwaway headless fixture, run on a copy of a save, before any of its feature is built. Size is relative:
S is under 100 lines, M about 100 to 300, L more than that.

| # | Spike | What it proves | If it fails | Size |
|---|---|---|---|---|
| 1 | **Promotion with intact claimed houses** | A claim of intact houses can be given `BuildSite`s in a new outpost (public `Add` first, reflection second); the outpost survives an engine refit, has level 1 or more, is a raid target and survives save, reload and demotion | The tier design needs rework, so nothing else starts until this passes | L |
| 2 | **`TownBlock` build unlock** | The patch allows placement anywhere in the claimed town's circle, in preview and simulation; neighbouring towns, roads and unowned interiors stay blocked | Building in ruins needs another route | S |
| 3 | **No outpost before 4** | Prefixes on `TownFor` and `TownForWalls` stop houses, outdoor machines and walls founding an outpost; the 4th counted building promotes; construction, jobs and storage still work without an outpost | Fall back to detach and `ReassessTown` | M |
| 4 | **Contents in unowned structures** | Claimed and player-built buildings set unowned keep their furniture and items through save, reload and removal of the mod, and can be claimed again | Keep player-built structures owned, or move items out: back to you for a decision | M |
| 5 | **Safely ending a raid** | Calling `EndRaid` on a raid whose outpost was removed ends it, squads walk home, no errors, save and reload work, thread counts agree; also with Raid Commander enabled | Leave the raid to the engine and report it | M |

Spike 5 needs the outpost from spike 1. Spike 3 needs the unlock from spike 2.
