using Meitou.Data;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay;
using Meitou.Data.World;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Population;

namespace MeitouRuins;

/// <summary>
/// Once a game hour, looks for settlements whose residents were wiped out and, after the grace time, ruins a few buildings of
/// each loaded one. It runs on game time on the serial inputs phase, so it is the same on every run and thread count.
/// </summary>
internal sealed class RuinSystem(RuinSettings settings, Action<string> log, Action<string> error)
    : ITickSystem, ITownSwitchObserver, IModSaveData, IStateHashed
{
    private readonly RuinLedger _ledger = new();
    private readonly HashSet<string> _reported = new(StringComparer.Ordinal);
    private double _lastHour = double.NaN;

    public void Inputs(World world, IReadOnlyList<SimCommand> commands)
    {
        try
        {
            // Everything is timed in whole hours, so that the first look after a load sees what the last one before the save saw.
            double hour = Math.Floor(world.GameHours);
            if (hour == _lastHour) return;
            _lastHour = hour;

            if (world.SystemOf<PopulationSystem>() is not { } population) return;
            foreach (TownSite site in population.Data.Sites)
            {
                Look(world, population, site, hour);
            }
        }
        catch (Exception e)
        {
            Report("scan", e);
        }
    }

    public void TownSwitched(World world, in TownSwitch change)
    {
        try
        {
            if (world.SystemOf<PopulationSystem>() is { } population)
                _ledger.Forget(KeyOf(population.Data.Sites[change.Site]));
        }
        catch (Exception e)
        {
            Report("town switch", e);
        }
    }

    public void Hash(ref StateHasher hasher) => _ledger.Hash(ref hasher, settings);

    public void Write(Stream stream) => _ledger.Write(stream);

    public void Read(Stream stream)
    {
        try
        {
            _ledger.Read(stream);
        }
        catch (Exception e)
        {
            // The towns are found again from the engine's own flags; only their progress is lost.
            Report("save data", e);
        }
    }

    private static string KeyOf(TownSite site) => site.InstanceId.Length > 0 ? site.InstanceId : site.Record.Id;

    private void Look(World world, PopulationSystem population, TownSite site, double hour)
    {
        // No pools: the town's residents were never made, or the pools are not read yet. Nothing is known either way.
        if (population.PoolsOf(site.Index) is not { } pools) return;

        PopulationData data = population.Data;
        string key = KeyOf(site);
        int faction = data.FactionOfSite(site.Index);
        bool switched = site.Replacement is not null || site.UnknownReplacement is not null;
        bool playerTown = faction >= 0 && data.IsPlayerFaction(world, faction);
        if (!RuinRules.ShouldTrack(site.Town.Type, pools.Ded, switched, playerTown))
        {
            _ledger.Forget(key);
            return;
        }

        TownEntry entry = _ledger.Observe(key, pools.DiedAt, hour);
        if (entry.Finished || hour < entry.NextStepHour || !RuinRules.IsRipe(entry.DeadSinceHour, hour, settings.GraceDays)) return;

        // Unloaded towns have no interiors, and so no loot to move out of them: they wait until someone is near.
        if (population.StatusOf(site.Index) != SiteStatus.Loaded || !world.Fixtures.IsRegistered(site.Index)
            || population.OverridePending(site.Index))
            return;
        if (CanComeBack(world, data, site) || HasReturningUnique(world, data, site)) return;

        Step(world, data, site, entry, hour);
    }

    private void Step(World world, PopulationData data, TownSite site, TownEntry entry, double hour)
    {
        HashSet<string> owned = data.PlayerOwnedIn(world, site.Index);
        Dictionary<string, TownBuilding> standing = site.Buildings
            .Where(b => !world.Fixtures.IsDestroyed(b) && world.Fixtures.CanRuin(world, b.Key) && !PlayerHeld(world, data, b, owned))
            .ToDictionary(b => b.Key, StringComparer.Ordinal);

        int ruined = 0;
        foreach (string key in RuinRules.Order(world.Seed, standing.Keys))
        {
            if (ruined >= Math.Max(1, settings.BuildingsPerStep)) break;
            if (!Loot.TryLeave(world, standing[key])) continue;
            // The loot is out already, so SetRuined must not refuse now. It cannot: it refuses only in the parallel phase (this
            // is the serial inputs phase), for a building that is not Ruinable (CanRuin, above) or one that is a ruin already
            // (IsDestroyed, above), and nothing in between changes those.
            if (world.Fixtures.SetRuined(world, key, destroyed: true)) ruined++;
        }

        entry.NextStepHour = hour + Math.Max(1, settings.HoursBetweenSteps);
        if (ruined > 0 && !entry.Started)
        {
            entry.Started = true;
            log($"{site.Town.Name}: wiped out long ago, starting to fall into ruin ({standing.Count} buildings)");
        }

        // With nothing left to choose from the town is not marked done: a building the player holds now may be free later.
        if (standing.Count > 0 && ruined == standing.Count)
        {
            entry.Finished = true;
            if (entry.Started) log($"{site.Town.Name}: lies in ruins");
        }
    }

    private static bool PlayerHeld(World world, PopulationData data, TownBuilding building, HashSet<string> owned) =>
        owned.Contains(building.Key)
        || world.Players.Locked(building.Key)
        || world.Fixtures.OfBuilding(building.Key).Any(f => f.Owner >= 0 && data.IsPlayerFaction(world, f.Owner));

    /// <summary>
    /// Whether some world state could still hand the town to another version of itself, which would settle it again. Kept
    /// wide on purpose: any version that waits on a world state counts, whatever that state says now.
    /// </summary>
    private static bool CanComeBack(World world, PopulationData data, TownSite site) =>
        !world.NoTakeovers
        && site.Record.OverrideTown.Concat(site.Town.OverrideTown)
            .Any(link => data.Db.Find(link.Id) is { Type: FcsRecordType.Town } town && town.GetReferences("world state") is { Count: > 0 });

    /// <summary>
    /// Whether a named character who can respawn belongs to the town's squads. Only servers respawn them; without that
    /// option a dead unique stays dead.
    /// </summary>
    private static bool HasReturningUnique(World world, PopulationData data, TownSite site)
    {
        if (world.BossRespawnHours <= 0f && !(world.Settings.Server?.PoliceRespawnHours > 0f)) return false;

        int faction = data.FactionOfSite(site.Index);
        IEnumerable<string> listed = site.Town.Residents.Concat(site.Town.BarSquads).Concat(site.Town.RoamingSquads).Select(l => l.Id)
            .Concat(site.Buildings.Select(world.Fixtures.ResidentsTemplate));
        IEnumerable<SquadTemplate> assigned = ResidentRuins.HomeTemplates(
            data.Db, site.Town, faction >= 0 ? data.FactionRecord(faction) : null, site.Buildings, null).Values;

        return listed
            .Where(id => !string.IsNullOrEmpty(id))
            .Select(id => data.Db.Find(id))
            .Where(r => r is not null && r.Type == FcsRecordType.SquadTemplate)
            .Select(r => SquadTemplate.From(r!))
            .Concat(assigned)
            .SelectMany(Members)
            .Any(id => UniqueCharacters.IsUnique(data.Db.Find(id)));
    }

    private static IEnumerable<string> Members(SquadTemplate squad)
    {
        if (squad.Leader is { } leader) yield return leader.Id;
        foreach (var link in squad.ChooseFrom.Concat(squad.Squad).Concat(squad.Squad2).Concat(squad.Animals).Concat(squad.Animals2))
            yield return link.Id;
    }

    /// <summary>Logs each kind of failure once, so a broken hook never floods the log or reaches the game.</summary>
    private void Report(string where, Exception e)
    {
        if (_reported.Add($"{where}:{e.GetType().Name}")) error($"{where} failed: {e}");
    }
}
