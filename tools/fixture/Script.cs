using System.Numerics;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Items;
using Meitou.Simulation.Population;
using Meitou.Simulation.Production;

namespace RuinsFixture;

/// <summary>
/// The scripted scenario, on the serial inputs phase: flag a loaded town wiped out, fast-forward the game clock, and check
/// what falls. A building the player holds and a wiped bandit camp must stay as they are, and every item must still exist.
/// </summary>
internal sealed class Script(Action<string> info, Action<string> error) : ITickSystem
{
    private const double Day = 24;

    private readonly List<(string Building, ItemInstance Item)> _loot = [];
    private readonly List<(string Building, ItemInstance Item)> _ownedLoot = [];
    private readonly Dictionary<int, string> _camps = [];
    private readonly List<string> _fallen = [];
    private IEnumerator<int>? _steps;
    private int _wait;
    private bool _failed;

    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        if (_failed || _wait-- > 0) return;
        try
        {
            _steps ??= Run(world).GetEnumerator();
            _wait = _steps.MoveNext() ? _steps.Current : int.MaxValue;
        }
        catch (Exception e)
        {
            _failed = true;
            error($"FAIL script stopped: {e}");
        }
    }

    private void Check(string what, bool ok)
    {
        if (ok) info($"PASS {what}");
        else error($"FAIL {what}");
    }

    /// <summary>The scenario; each value is the number of ticks to let pass.</summary>
    private IEnumerable<int> Run(World world)
    {
        PopulationSystem population = world.SystemOf<PopulationSystem>()!;
        PopulationData data = population.Data;

        // Some towns have next to nothing in containers: try the next one until one has enough to test the loot with.
        TownSite? found = null;
        foreach (TownSite candidate in Candidates(world, data).Take(6))
        {
            world.Commands.Enqueue(new FocusCommand(candidate.Position) { Tick = world.Tick });
            for (int i = 0; i < 180 && !Ready(world, population, candidate); i++) yield return 5;
            int boxed = candidate.Buildings.Count(b => Ruinable(world, b) && Boxes(world, b).Any());
            info($"candidate {candidate.Town.Name}: {boxed} buildings with containers");
            if (!Ready(world, population, candidate) || boxed < 4) continue;
            found = candidate;
            break;
        }

        TownSite town = found ?? throw new InvalidOperationException("no town with enough containers loaded");
        info($"target {town.Town.Name} ({town.Town.Type}), {town.Buildings.Count} buildings");
        yield return 20;

        TownBuilding[] ruinable = [.. town.Buildings.Where(b => Ruinable(world, b)).OrderBy(b => b.Key, StringComparer.Ordinal)];
        info($"{ruinable.Length} standing buildings can be ruined, {ruinable.Count(b => Boxes(world, b).Any())} of them hold containers");

        TownBuilding owned = ruinable.First(b => Boxes(world, b).Any() && world.Fixtures.TakeOverBuilding(world, b.Key));
        Check("a building is the player's", data.PlayerOwnedIn(world, town.Index).Contains(owned.Key));
        TownBuilding[] doomed = [.. ruinable.Where(b => b.Key != owned.Key)];

        // A marker item in every container, so that there is loot whatever the shops have stocked.
        string record = data.Db.OfType(FcsRecordType.Item).Select(r => r.StringId).Order(StringComparer.Ordinal).First();
        ItemFactory items = world.SystemOf<ProductionSystem>()!.Items;
        foreach (TownBuilding b in ruinable)
        {
            foreach (var box in Boxes(world, b)) box.Contents!.Add(items.Create(record)!);
        }

        foreach (TownBuilding b in doomed) _loot.AddRange(Held(world, b).Select(i => (b.Key, i)));
        _ownedLoot.AddRange(Boxes(world, owned).SelectMany(f => f.Contents!.Items).Select(i => (owned.Key, i)));
        info($"loot: {_loot.Count} items in the buildings that may fall, {_ownedLoot.Count} in the player's");

        foreach (WildSite wild in population.WildSites)
        {
            if (population.WildStatusOf(wild.Index) != SiteStatus.Loaded) continue;
            var pieces = world.NestBuildings.Of(wild.Index);
            if (pieces.Count == 0 || population.NestPoolsOf(wild.Index) is not { } nest) continue;
            nest.Ded = true;
            nest.DiedAt = (float)world.GameHours;
            _camps[wild.Index] = string.Join(',', pieces.Select(p => p.Id));
        }

        info($"{_camps.Count} loaded camps flagged wiped out");

        SitePools pools = population.PoolsOf(town.Index)!;
        Wipe(world, pools);
        world.GameHours += 1;
        yield return 10;
        Check("nothing falls on the day of the wipe", Count(world, doomed) == 0);

        world.GameHours += 13 * Day;
        yield return 10;
        Check("nothing falls after 13 days", Count(world, doomed) == 0);

        world.GameHours += Day + 1;
        yield return 3;
        int first = Count(world, doomed);
        Check($"after 14 days a few buildings fall ({first})", first is > 0 and <= 2 && first < doomed.Length);
        Note(world, doomed);

        pools.Ded = false;
        world.GameHours += 10;
        yield return 10;
        Check("a town that comes back stops decaying", Count(world, doomed) == first);

        Wipe(world, pools);
        world.GameHours += 1;
        yield return 10;
        world.GameHours += 13 * Day;
        yield return 10;
        Check("a new wipe starts a new clock", Count(world, doomed) == first);

        world.GameHours += 2 * Day;
        for (int i = 0; i < 300 && Count(world, doomed) < doomed.Length; i++)
        {
            yield return 2;
            Note(world, doomed);
            world.GameHours += 2;
        }

        yield return 10;
        Note(world, doomed);
        Check($"every unowned building with a ruin fell ({Count(world, doomed)} of {doomed.Length})", Count(world, doomed) == doomed.Length);
        Check("the player's building stands", !world.Fixtures.IsDestroyed(Current(town, owned)));
        Check("the player's containers kept their items",
            _ownedLoot.Count > 0 && _ownedLoot.All(l => Boxes(world, owned).Any(f => f.Contents!.Items.Contains(l.Item))));

        var lying = world.GroundItems.All.Select(g => g.Item).ToHashSet(ReferenceEqualityComparer.Instance);
        int onGround = _loot.Count(l => lying.Contains(l.Item));
        Check($"every item from a fallen building lies on the ground ({onGround} of {_loot.Count})", _loot.Count > 0 && onGround == _loot.Count);
        Check("the player's items were not put on the ground", !_ownedLoot.Any(l => lying.Contains(l.Item)));

        Check($"wiped camps are untouched ({_camps.Count})",
            _camps.All(c => string.Join(',', world.NestBuildings.Of(c.Key).Select(p => p.Id)) == c.Value));
        info($"digest {Rng.StableHash(string.Join('|', _fallen)):x16} over {_fallen.Count} buildings, first {_fallen.FirstOrDefault()}");
        info("done");
    }

    private static void Wipe(World world, SitePools pools)
    {
        pools.Ded = true;
        // As the engine stamps it (PopulationSystem.Hours: ticks since this world was made), not the game clock.
        pools.DiedAt = (float)(world.Tick * 0.0003055555571336299);
    }

    /// <summary>Large settlements that no world state can change, nearest the player first.</summary>
    private static IEnumerable<TownSite> Candidates(World world, PopulationData data)
    {
        var leader = world.Squads.Find(world.Player.Squad)!.Leader;
        Vector3 from = world.Characters.Previous[leader.Slot].Position;
        return data.Sites
            .Where(s => s.Town.Type == TownType.Town
                && s.Replacement is null && s.Record.OverrideTown.Count == 0
                && data.FactionOfSite(s.Index) is var f && f >= 0 && !data.IsPlayerFaction(world, f)
                && s.Buildings.Count(b => b.HasInterior && data.Db.Find(b.BuildingId) is { } r && ResidentRuins.CanBeDestroyed(data.Db, r)) >= 8)
            .OrderBy(s => Vector3.DistanceSquared(s.Position, from));
    }

    private static bool Ready(World world, PopulationSystem population, TownSite town) =>
        population.StatusOf(town.Index) == SiteStatus.Loaded && world.Fixtures.IsRegistered(town.Index)
        && population.PoolsOf(town.Index) is { Started: true };

    private static TownBuilding Current(TownSite town, TownBuilding b) => town.Buildings.First(x => x.Key == b.Key);

    private static bool Ruinable(World world, TownBuilding b) => !world.Fixtures.IsDestroyed(b) && world.Fixtures.CanRuin(world, b.Key);

    private static IEnumerable<Meitou.Simulation.Locks.Fixture> Boxes(World world, TownBuilding b) =>
        world.Fixtures.OfBuilding(b.Key).Where(f => f.Contents is not null);

    private static IEnumerable<ItemInstance> Held(World world, TownBuilding b)
    {
        var slots = b.ItemSlots.Select(s => s.Id).ToHashSet(StringComparer.Ordinal);
        return Boxes(world, b).SelectMany(f => f.Contents!.Items)
            .Concat(world.GroundItems.All.Where(g => g.Slot is not null && slots.Contains(g.Slot)).Select(g => g.Item))
            .ToArray();
    }

    private static int Count(World world, TownBuilding[] buildings) => buildings.Count(world.Fixtures.IsDestroyed);

    private void Note(World world, TownBuilding[] buildings)
    {
        _fallen.AddRange(buildings.Where(b => world.Fixtures.IsDestroyed(b) && !_fallen.Contains(b.Key)).Select(b => b.Key));
    }
}
