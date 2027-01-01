using System.Numerics;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.Save;
using Meitou.Data.World;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Crime;
using Meitou.Simulation.Items;
using Meitou.Simulation.Locks;
using Meitou.Simulation.Population;
using Meitou.Simulation.Production;
using Meitou.Simulation.Saving;

// What a town leaves must still be there after the player has been away, and after saving and loading: the game destroys items
// dropped in play when their zone unloads. Counted by record, quality and marks, against what the buildings held.
internal static partial class Check
{
    /// <summary>Far beyond the distance at which a town unloads (about 1 km).</summary>
    private const float Away = 70000;

    private static void Loot(PopulationData data, IWalkability walk, ModHost host, string folder, string output)
    {
        // What the buildings held, each thing by record, level, quality and marks.
        var expected = new SortedDictionary<string, int>(StringComparer.Ordinal);
        var shown = new HashSet<string>(StringComparer.Ordinal);
        TownSite town = LootTown(data);
        // Floors, roofs and ledges under the displays, which mod-check's bare terrain has none of.
        var floors = new Floors(walk, town);
        walk = floors;
        string[] ruins;

        // Visited and saved first, so that what the town holds has come from a save, as in a town the player has been to.
        using (World world = Open(folder, data, walk, host, out LoadedSave loaded))
        {
            Expect($"loot: {town.Town.Name} loads", Visit(world, town));
            Save(world, data, host, loaded, output);
        }

        using (World world = Open(output, data, walk, host, out LoadedSave loaded))
        {
            Expect($"loot: {town.Town.Name} loads from a save", Visit(world, town));
            AddNewThings(world, data, town, output);
            Expect($"loot: {town.Town.Name} is wiped out", WipeOut(world, town));
            Add(expected, Loose(world, town).Select(g => g.Item));
            var ruinedBefore = Ruined(world, town).ToHashSet();

            // Two buildings fall every two hours; what each held is noted just before.
            var fallen = new HashSet<string>(ruinedBefore);
            int boxed = 0;
            for (int quiet = 0, step = 0; quiet < 60 && step < 2000; step++, quiet++)
            {
                var held = town.Buildings.Where(b => !fallen.Contains(b.Key))
                    .ToDictionary(b => b.Key, b => (Boxed: Boxed(world, b).ToArray(), Shown: Shown(world, b).ToArray()));
                world.GameHours += fallen.Count == ruinedBefore.Count ? 24 : 2;
                for (int i = 0; i < 3; i++) world.RunTick();
                foreach (string key in Ruined(world, town).Where(fallen.Add))
                {
                    boxed += held[key].Boxed.Length;
                    Add(expected, held[key].Boxed.Concat(held[key].Shown));
                    foreach (ItemInstance item in held[key].Shown) shown.Add(Key(item));
                    quiet = 0;
                }
            }

            Expect($"loot: {fallen.Count - ruinedBefore.Count} buildings fell, holding {boxed} stacks in containers and {shown.Count} kinds on display",
                boxed > 0 && shown.Count > 0);
            Same("right after the fall", world, town, expected);
            Expect($"loot: displays stood over floors, roofs, ledges, decks, hillsides, holes and raised floors ({string.Join(", ", floors.Count(Loose(world, town)))} things there)",
                floors.Count(Loose(world, town)).All(n => n > 0));
            LeaveAndReturn(world, town);
            Same("after walking away and back", world, town, expected);
            ruins = Ruined(world, town);
            Ids("the fall", Save(world, data, host, loaded, output));
        }

        foreach (int load in new[] { 1, 2 })
        {
            // The second time without the mod: what keeps the things is the game's own.
            using World world = Open(output, data, walk, load == 1 ? host : null, out LoadedSave loaded);
            Expect($"loot, load {load}: the town loads", Visit(world, town));
            string[] now = Ruined(world, town);
            Expect($"loot, load {load}: the ruins are still ruins ({ruins.Count(now.Contains)} of {ruins.Length})", ruins.All(now.Contains));
            Same($"load {load}", world, town, expected);
            LeaveAndReturn(world, town);
            Same($"load {load}, after walking away and back", world, town, expected);
            if (load == 1) Ids("load 1", Save(world, data, host, loaded, output));
            else PickUp(world, town, shown);
        }

        Bound(data, walk, host, folder, output + "-bound");
    }

    /// <summary>A marked thing never saved yet in every container, beside what came from the save.</summary>
    private static void AddNewThings(World world, PopulationData data, TownSite town, string folder)
    {
        ItemFactory items = world.SystemOf<ProductionSystem>()!.Items;
        string record = data.Db.OfType(FcsRecordType.Item).Select(r => r.StringId).Order(StringComparer.Ordinal).First();
        Fixture[] boxes = [.. town.Buildings.SelectMany(b => world.Fixtures.OfBuilding(b.Key)).Where(f => f.Contents is not null)];
        // Container contents have no saved record even after a load; what lies on a display does.
        int saved = town.Buildings.Sum(b => Shown(world, b).Count(i => i.Saved is not null)), added = 0;
        foreach (Fixture box in boxes)
        {
            ItemInstance item = items.Create(record)!;
            item.SetTag("ruins-check", "new");
            if (box.Contents!.Add(item)) added++;
        }

        Expect($"loot: displays hold things from a save ({saved}), containers new ones too ({added} added)", saved > 0 && added > 0);

        // As a shop's goods are saved: naming their owner, who must be forgotten, or taking them would be theft after a load.
        Hand owner = SaveGame.Load(SaveFolder.Open(folder)).Platoons
            .Where(p => p.FactionId == data.FactionRecord(data.PlayerFaction).Id).SelectMany(p => p.Characters)
            .First(c => !c.Handle.IsNull).Handle;
        foreach (ItemInstance item in town.Buildings.SelectMany(b => Shown(world, b))) owner.Write(item.Saved!, "ownedby");

        // A rug is one of the few things the game keeps only inside a building, whatever its saved record says.
        string rug = data.Db.OfType(FcsRecordType.Item).Where(r => r.Ints.GetValueOrDefault("persistent") == 1)
            .OrderByDescending(r => r.Name == "Simple Rug").ThenBy(r => r.StringId, StringComparer.Ordinal).First().StringId;
        Expect("loot: and a thing the game keeps only indoors", boxes.Any(box => box.Contents!.Add(items.Create(rug)!)));
    }

    /// <summary>
    /// A shovel is one of the things the game keeps only inside its town's circle, and Raft has buildings beyond its own.
    /// </summary>
    private static void BeyondTheTown(PopulationData data, IWalkability walk, ModHost host, string folder)
    {
        TownSite town = data.Sites.First(s => s.Town.Name == "Raft");
        string shovel = data.Db.OfType(FcsRecordType.Item).First(r => r.Ints.GetValueOrDefault("persistent") == 2).StringId;
        using World world = Open(folder, data, walk, host, out _);
        Expect($"beyond: {town.Town.Name} loads", Visit(world, town));
        ItemFactory items = world.SystemOf<ProductionSystem>()!.Items;
        foreach (Fixture box in town.Buildings.SelectMany(b => world.Fixtures.OfBuilding(b.Key)).ToArray())
            box.Contents?.Add(items.Create(shovel)!);
        Expect($"beyond: {town.Town.Name} is wiped out", WipeOut(world, town));
        Days(world, 45);

        GroundItem[] Shovels() => [.. world.GroundItems.All.Where(g => g.Slot is null && g.Item.Record == shovel)];
        int laid = Shovels().Length;
        int outside = Shovels().Count(g => Vector2.Distance(new(g.Position.X, g.Position.Z), new(town.Position.X, town.Position.Z)) > town.Town.Radius);
        LeaveAndReturn(world, town);
        Expect($"beyond: {Shovels().Length} of {laid} shovels stay, {outside} of them outside the town", outside > 0 && Shovels().Length == laid);
    }

    /// <summary>No thing laid out is saved without an id of its own.</summary>
    private static void Ids(string when, SaveGame save)
    {
        int none = save.Zones.Values.SelectMany(SaveGroundItems.Read)
            .Count(g => g.Record.Bools.ContainsKey("meitou ruins") && g.Record.StringId.Length == 0);
        Expect($"loot, saved after {when}: every thing has an id ({none} have none)", none == 0);
    }

    /// <summary>
    /// With the game set to keep few dropped items, a stocked building waits with everything in it, over a save too. What has
    /// been laid out counts against the next town as well.
    /// </summary>
    private static void Bound(PopulationData data, IWalkability walk, ModHost host, string folder, string output)
    {
        TownSite town = LootTown(data);
        int held;
        using (World world = Open(folder, data, walk, host, out LoadedSave loaded))
        {
            Visit(world, town);
            WipeOut(world, town);
            held = town.Buildings.Sum(b => Boxed(world, b).Count());
            world.GroundItems.Limit = held / 2;
            Days(world, 45);
            Expect($"bound: at {held / 2} dropped items the {held} stacks stay in their containers",
                town.Buildings.Sum(b => Boxed(world, b).Count()) == held);
            Save(world, data, host, loaded, output);
        }

        using (World world = Open(output, data, walk, host, out LoadedSave loaded))
        {
            Visit(world, town);
            held = town.Buildings.Sum(b => Boxed(world, b).Count());
            world.GroundItems.Limit = held / 2;
            Days(world, 10);
            Expect($"bound, after a load: still waiting ({held} stacks)", held > 0 && town.Buildings.Sum(b => Boxed(world, b).Count()) == held);
            world.GroundItems.Limit = GroundItems.DefaultLimit;
            Days(world, 20);
            Expect("bound, raised: the containers are emptied", town.Buildings.Sum(b => Boxed(world, b).Count()) < held);
            Save(world, data, host, loaded, output);
        }

        using (World world = Open(output, data, walk, host, out _))
        {
            (TownSite next, int stacks) = StockedTown(world, data, town);
            int lying = world.GroundItems.All.Count(g => g.Slot is null && g.Item.Saved?.Bools.ContainsKey("meitou ruins") == true);
            world.GroundItems.Limit = lying;
            WipeOut(world, next);
            Days(world, 45);
            Expect($"bound: with {lying} lying at {town.Town.Name}, {next.Town.Name} keeps its {stacks} stacks in their containers",
                lying > 0 && Ruinable(world, next) == stacks);
            world.GroundItems.Limit = GroundItems.MaxLimit;
            Days(world, 30);
            Expect($"bound, raised: {next.Town.Name} gives them up", Ruinable(world, next) < stacks);
        }
    }

    /// <summary>Another town no world state can change, with things in containers that would fall.</summary>
    private static (TownSite Town, int Stacks) StockedTown(World world, PopulationData data, TownSite not)
    {
        foreach (TownSite town in Lasting(data).Where(s => s != not))
        {
            if (!Visit(world, town)) continue;
            int stacks = Ruinable(world, town);
            if (stacks > 0) return (town, stacks);
        }

        throw new InvalidOperationException("no second town with anything in its containers");
    }

    /// <summary>The stacks in containers of the buildings that can still fall.</summary>
    private static int Ruinable(World world, TownSite town) => town.Buildings
        .Where(b => world.Fixtures.CanRuin(world, b.Key) && !world.Fixtures.IsDestroyed(b))
        .Sum(b => Boxed(world, b).Count());

    private static void Days(World world, int days)
    {
        for (int i = 0; i < days * 12; i++)
        {
            world.GameHours += 2;
            world.RunTick();
        }
    }

    /// <summary>Shirokyo, or without it the largest town that no world state can change.</summary>
    private static TownSite LootTown(PopulationData data) =>
        Lasting(data).OrderByDescending(s => s.Town.Name == "Shirokyo").First();

    /// <summary>Towns no world state can change, the largest first.</summary>
    private static IEnumerable<TownSite> Lasting(PopulationData data) => data.Sites
        .Where(s => s.Town.Type == TownType.Town && s.Replacement is null && s.Record.OverrideTown.Count == 0 && s.Town.OverrideTown.Count == 0)
        .OrderByDescending(s => s.Buildings.Count);

    private static bool Visit(World world, TownSite town)
    {
        PopulationSystem population = world.SystemOf<PopulationSystem>()!;
        world.Commands.Enqueue(new FocusCommand(town.Position) { Tick = world.Tick });
        for (int i = 0; i < 900 && !Ready(world, population, town); i++) world.RunTick();
        Ticks(world, 40);
        return Ready(world, population, town);
    }

    private static void LeaveAndReturn(World world, TownSite town)
    {
        PopulationSystem population = world.SystemOf<PopulationSystem>()!;
        Vector3 away = town.Position + new Vector3(town.Position.X > 0 ? -Away : Away, 0, 0);
        world.Commands.Enqueue(new DebugTeleport(Everyone(world, c => c.IsPlayer), away) { Tick = world.Tick });
        world.Commands.Enqueue(new FocusCommand(away) { Tick = world.Tick });
        for (int i = 0; i < 2400 && population.StatusOf(town.Index) == SiteStatus.Loaded; i++) world.RunTick();
        Ticks(world, 200);
        Expect("loot: far away the town unloads", population.StatusOf(town.Index) != SiteStatus.Loaded);
        Expect("loot: and it loads again", Visit(world, town));
    }

    private static bool WipeOut(World world, TownSite town)
    {
        PopulationSystem population = world.SystemOf<PopulationSystem>()!;
        for (int round = 0; round < 6 && population.PoolsOf(town.Index) is { Ded: false }; round++)
        {
            world.Commands.Enqueue(new DebugKill(Everyone(world, c => !c.IsPlayer)) { Tick = world.Tick });
            Ticks(world, 300);
        }

        return population.PoolsOf(town.Index) is { Ded: true };
    }

    /// <summary>A player's own order on a thing from a display and one from a container.</summary>
    private static void PickUp(World world, TownSite town, HashSet<string> shown)
    {
        CharacterId taker = Everyone(world, c => c.IsPlayer && c.Inventory is not null).First();
        foreach ((string from, bool display) in new[] { ("a display", true), ("a container", false) })
        {
            bool got = false, clean = false;
            // Not everything fits a character's grid: try until one does.
            foreach (GroundItem lying in Loose(world, town).Where(g => shown.Contains(Key(g.Item)) == display).Take(20).ToArray())
            {
                world.Commands.Enqueue(new DebugTeleport([taker], lying.Position) { Tick = world.Tick });
                Ticks(world, 5);
                ItemInstance item = lying.Item;
                world.Commands.Enqueue(new PickUpItemOrder([taker], lying.Id) { Tick = world.Tick, Alt = false });
                for (int i = 0; i < 300 && world.GroundItems.Find(lying.Id) is not null; i++) world.RunTick();
                if (world.GroundItems.Find(lying.Id) is not null) continue;

                var cold = world.Characters.Cold(taker.Slot)!;
                got = cold.Inventory!.All().Any(i => i.Record == item.Record);
                clean = cold.Pending is null && item.Mark.Faction < 0;
                break;
            }

            Expect($"loot: a thing from {from} is picked up into the inventory", got);
            Expect($"loot: and that is no theft or crime", clean);
        }
    }

    /// <summary>Loose on the ground in and round the town, not on a display slot.</summary>
    private static IEnumerable<GroundItem> Loose(World world, TownSite town) => world.GroundItems.All.Where(g => g.Slot is null
        && Vector2.Distance(new(g.Position.X, g.Position.Z), new(town.Position.X, town.Position.Z)) <= town.Town.Radius + 1500);

    private static IEnumerable<ItemInstance> Boxed(World world, TownBuilding building) =>
        world.Fixtures.OfBuilding(building.Key).SelectMany(f => f.Contents?.Items ?? []);

    private static IEnumerable<ItemInstance> Shown(World world, TownBuilding building)
    {
        var slots = building.ItemSlots.Select(s => s.Id).ToHashSet(StringComparer.Ordinal);
        return world.GroundItems.All.Where(g => g.Slot is not null && slots.Contains(g.Slot)).Select(g => g.Item);
    }

    private static string Key(ItemInstance item) =>
        $"{item.Record}|{item.Level}|{item.Quality:0.###}|{item.MaterialId}|{item.CompanyId}|{item.Tags}";

    private static void Add(SortedDictionary<string, int> census, IEnumerable<ItemInstance> items)
    {
        foreach (ItemInstance item in items) census[Key(item)] = census.GetValueOrDefault(Key(item)) + item.Quantity;
    }

    /// <summary>Everything is loose on the ground, on it and not above it, and nobody's.</summary>
    private static void Same(string when, World world, TownSite town, SortedDictionary<string, int> expected)
    {
        GroundItem[] loose = [.. Loose(world, town)];
        var now = new SortedDictionary<string, int>(StringComparer.Ordinal);
        Add(now, loose.Select(g => g.Item));
        int missing = expected.Sum(e => Math.Max(0, e.Value - now.GetValueOrDefault(e.Key)));
        int extra = now.Sum(n => Math.Max(0, n.Value - expected.GetValueOrDefault(n.Key)));
        Expect($"loot, {when}: {now.Values.Sum()} of {expected.Values.Sum()} things on the ground ({missing} missing, {extra} extra)",
            missing == 0 && extra == 0);
        int owned = loose.Count(g => g.OwnedBy >= 0);
        Expect($"loot, {when}: none of them is anyone's ({owned} are)", owned == 0);
        int off = loose.Count(g => !((Floors)world.Walkability).Rests(g.Position));
        Expect($"loot, {when}: they lie on the ground ({off} do not)", off == 0);
    }

    private static SaveGame Save(World world, PopulationData data, ModHost host, LoadedSave loaded, string output)
    {
        double hours = world.GameHours;
        var clock = new SaveClock((int)(hours / 24), (int)(hours % 24), (int)(hours * 60 % 60));
        SaveGame written = SaveCapture.Capture(world, data, clock, loaded, new SaveCaptureOptions { Levels = s_levels });
        host.CaptureSaveData(world, written.ModData);
        written.Write(output);
        return written;
    }

    private static CharacterId[] Everyone(World world, Func<CharacterCold, bool> which) =>
        [.. Enumerable.Range(0, world.Characters.HighWater)
            .Where(s => world.Characters.Previous[s].Alive && world.Characters.Cold(s) is { DiedTick: < 0 } cold && which(cold))
            .Select(world.Characters.IdOf)];

    private static void Ticks(World world, int count)
    {
        for (int i = 0; i < count; i++) world.RunTick();
    }
}
