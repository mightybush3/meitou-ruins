# Changelog: [Meitou-Client] Ruins

**Requires the Meitou client. This is not a vanilla Kenshi mod.**

What changes for players, newest first. The form follows [Keep a Changelog 1.1.0](https://keepachangelog.com/en/1.1.0/).

## [Unreleased]

## [0.1.1] - 2026-12-31

Needs Meitou 0.53.0 or later.

### Changed

- A town waits 30 game days before it falls into ruin, not 14. A wait that is already running goes on until day 30.
- If you changed the number of days, your number stays. If you want the old 14, set it again.
- Loot from a fallen building is put on the lowest floor of the house.
- A building waits, with everything still in it, while the loot this mod has laid out in the whole world would come to more than
  the game's "Dropped items kept" setting. Only this loot counts, not your own things. Pick some of it up, or raise the setting,
  and the building falls.

### Fixed

- Loot from fallen buildings stays when you walk away, and through saving and loading. In 0.1.0 the game destroyed it once you
  were about 1 km away. What is already gone does not come back.

## [0.1.0] - 2026-12-26

Needs Meitou 0.53.0 or later. The very first build was for 0.50.0.

### Added

- Wiped-out towns, faction bases and outposts fall into ruin after 14 game days: 2 buildings every 2 game hours, while you are
  near.
- Before a building falls, what is in its containers and on its displays is put on the ground.
- If a town comes back to life, the decay stops.
- Camps, nests and everything a player owns are left alone. So are towns that a later state of the world can bring back, which
  is most of the large ones.
- Settings for the days of waiting, the buildings that fall at a time, and the game hours in between.
