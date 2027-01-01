using System.Numerics;
using Meitou.Data.Fcs;
using Meitou.Data.Save;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Items;
using Meitou.Simulation.Locks;
using Meitou.Simulation.Population;

namespace MeitouRuins;

/// <summary>
/// Ruining a building deletes what is in its containers and on its display slots, so both are put on the ground first.
/// </summary>
internal static class Loot
{
    /// <summary>A key of ours in an item's saved record, to count what is lying of what the mod laid out.</summary>
    private const string Mark = "meitou ruins";

    private const float FloorReach = 12;

    /// <summary>
    /// Moves the building's container and display items to the ground below where they were. Returns false, having moved
    /// nothing, when that would leave more of them lying than the game keeps dropped items: these are never removed, so the
    /// building has to wait until some have been picked up.
    /// </summary>
    public static bool TryLeave(World world, TownBuilding building)
    {
        var slots = building.ItemSlots.Select(s => s.Id).ToHashSet(StringComparer.Ordinal);
        GroundItem[] shown = [.. world.GroundItems.All.Where(g => g.Slot is not null && slots.Contains(g.Slot))];
        Fixture[] boxes = [.. world.Fixtures.OfBuilding(building.Key).Where(f => f.Contents is { Items.Count: > 0 })];

        int arriving = shown.Length + boxes.Sum(f => f.Contents!.Items.Count);
        if (arriving > 0)
        {
            int lying = world.GroundItems.All.Count(g => g.Slot is null && g.Item.Saved?.Bools.ContainsKey(Mark) == true);
            if (lying + arriving > world.GroundItems.Limit) return false;
        }

        foreach (GroundItem item in shown)
        {
            if (world.GroundItems.Take(item.Id) is { } taken) Drop(world, building, taken.Item, taken.Position);
        }

        foreach (Fixture box in boxes)
        {
            foreach (ItemInstance item in box.Contents!.Items.ToArray())
            {
                box.Contents.Remove(item);
                Drop(world, building, item, box.Position);
            }
        }

        return true;
    }

    /// <summary>
    /// Not <see cref="GroundItems.Drop"/>: the game destroys what was dropped in play once its zone unloads, about 1 km away.
    /// It keeps an item whose saved record says so, over saves too.
    /// </summary>
    private static void Drop(World world, TownBuilding building, ItemInstance item, Vector3 from)
    {
        bool fresh = item.Saved is null;
        // Never saved (what a container holds, mostly): a record to say it in; the next save fills in the rest.
        FcsRecord saved = item.Saved ??= SaveGroundItems.GroundRecord(new SaveItem { BaseId = item.Record });
        saved.Bools["persistant"] = true; // the game's spelling
        saved.Bools[Mark] = true;
        // A few records are kept only inside a building (rugs, wedding rings), which a ruin is not, or only inside a town's
        // circle (shovels), which some buildings stand beyond, whatever the flag says. The game keeps anything that names an
        // owning place, so those name one that does not exist.
        if (KeptOnlyInPlace(world, item)) new Hand((int)FcsRecordType.Town, 0, 0, 0, 0).Write(saved, "persist");
        // A load would give a shop's goods back to an owner its record names, and taking them would be theft.
        Hand.Null.Write(saved, "ownedby");

        // Off its old display slot: at a load the game deletes a saved item lying within 0.1 of one.
        from.X += 0.25f;
        // The lowest floor in reach, from the building's foot up to the old place. Furniture cuts holes in a floor, so the floor just
        // beside counts too. The bare ground under a raised floor is part of the house's mesh: taken only when there is no floor.
        // With neither (a deck, a foundation) the foot: the terrain there can be the sea bed.
        float ground = building.Position.Y;
        bool found = false;
        for (float y = ground; y <= MathF.Max(building.Position.Y, from.Y); y += FloorReach)
        {
            if (world.Walkability.FloorNear(from.X, from.Z, y, FloorReach) is not { } floor) continue;
            bool bare = MathF.Abs(floor.Y - world.Walkability.TerrainHeight(floor.X, floor.Z)) <= 2;
            if (!found || !bare) ground = floor.Y;
            found = true;
            if (!bare) break;
        }

        // Not above where it was, but never under the terrain: a ruin no longer cuts a hill away as the house did.
        ground = MathF.Max(MathF.Min(ground, from.Y), world.Walkability.TerrainHeight(from.X, from.Z));
        int id = world.GroundItems.Place(item, new Vector3(from.X, ground, from.Z), building.Yaw, slot: null, item.Mark.Faction);
        // A building falls only once, so no two records get the same id.
        if (fresh) saved.StringId = $"meitou-ruins-{building.Key}-{id}";
    }

    private static bool KeptOnlyInPlace(World world, ItemInstance item) =>
        world.SystemOf<PopulationSystem>()?.Data.Db.Find(item.Record)?.Ints.GetValueOrDefault("persistent") is 1 or 2;
}
