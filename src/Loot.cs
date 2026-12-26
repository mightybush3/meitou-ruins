using System.Numerics;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Items;
using Meitou.Simulation.Locks;

namespace MeitouRuins;

/// <summary>
/// Ruining a building deletes what is in its containers and on its display slots, so both are put on the ground first.
/// </summary>
internal static class Loot
{
    /// <summary>
    /// Moves the building's container and display items to the ground below where they were. Returns false, having moved
    /// nothing, when the ground cannot take them: the game keeps only so many dropped items and removes the oldest beyond
    /// that, so the building has to wait.
    /// </summary>
    public static bool TryLeave(World world, TownBuilding building)
    {
        var slots = building.ItemSlots.Select(s => s.Id).ToHashSet(StringComparer.Ordinal);
        GroundItem[] shown = [.. world.GroundItems.All.Where(g => g.Slot is not null && slots.Contains(g.Slot))];
        Fixture[] boxes = [.. world.Fixtures.OfBuilding(building.Key).Where(f => f.Contents is { Items.Count: > 0 })];

        // Items that came from a save, lie on a slot or belong to a camp are never removed to make room.
        int arriving = shown.Count(g => g.Item.Saved is null) + boxes.Sum(f => f.Contents!.Items.Count(i => i.Saved is null));
        if (arriving > 0)
        {
            int lying = world.GroundItems.All.Count(g => g.Item.Saved is null && g.Slot is null && g.Camp is null);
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

    private static void Drop(World world, TownBuilding building, ItemInstance item, Vector3 from)
    {
        float ground = world.Walkability.GroundHeight(from.X, from.Z, building.Position.Y);
        world.GroundItems.Drop(item, new Vector3(from.X, ground, from.Z), building.Yaw);
    }
}
