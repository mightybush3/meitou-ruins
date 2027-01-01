using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using Meitou.Content;
using Meitou.Data;
using Meitou.Data.Gameplay;
using Meitou.Data.Save;
using Meitou.Data.World;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Population;
using Meitou.Simulation.Saving;

// SaveCheck <save folder> <output folder> <mod folder>
//
// Flags a town near the player wiped out long ago, lets the mod ruin part of it, saves the world to the output folder, then
// loads that save with the mod and without it. Then checks what becomes of the contents (LootCheck). Reads the game folders
// only; the save given should be a copy.
internal static class Program
{
    private static readonly string GameDir = typeof(Program).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
        .First(a => a.Key == "MeitouGameDir").Value!;

    private static int Main(string[] args)
    {
        if (args.Length != 3)
        {
            Console.Error.WriteLine("usage: SaveCheck <save folder> <output folder> <mod folder>");
            return 2;
        }

        Console.WriteLine($"game      {GameDir}");
        AssemblyLoadContext.Default.Resolving += (context, name) =>
            Path.Combine(GameDir, name.Name + ".dll") is var path && File.Exists(path) ? context.LoadFromAssemblyPath(path) : null;
        int code = Check.Run(GameDir, Path.GetFullPath(args[0]), Path.GetFullPath(args[1]), Path.GetFullPath(args[2]));
        // A thread of the game's or a mod's can outlive the run: nothing of it is wanted now.
        Environment.Exit(code);
        return code;
    }
}

// Apart from Program, so the game's types are bound only once the resolver is in place.
internal static partial class Check
{
    private static int s_failures;
    private static World? s_current;

    // A save without the level data writes no zone files for the places visited, so nothing of a ruin would be in it.
    private static WorldLevelData s_levels = null!;

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static int Run(string gameDir, string save, string output, string mod)
    {
        // mod-check's own loading of the game data, by reflection: an engine update may break it.
        Type check = Assembly.LoadFrom(Path.Combine(gameDir, "meitou-tools.dll")).GetTypes().Single(t => t.Name == "ModCheck");
        GameInstall install = GameInstall.Locate() ?? throw new InvalidOperationException("no Kenshi install found");
        object setup = check.GetMethod("LoadSetup", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, [install])!;
        T Part<T>(string name) => (T)setup.GetType().GetProperty(name)!.GetValue(setup)!;
        GameDatabase db = Part<GameDatabase>("Db");
        PopulationData data = Part<PopulationData>("Data");
        IWalkability walk = Part<IWalkability>("Walk");
        s_levels = WorldLevelData.Load(install, includeInteriors: true);
        // As the game sets it up: without the layouts its clean-up of items left on old display slots never runs.
        data.Layouts = new BuildingLayouts(db, s_levels.Interiors);

        var info = new ModInfo(Path.GetFileName(mod), Path.Combine(mod, Path.GetFileName(mod) + ".mod"), ModSource.Local);
        ModHost host = ModHost.Load(new ModHostOptions([info], db, data, () => s_current));
        foreach (string notice in host.Notices) Console.Error.WriteLine("mods " + notice);

        string[] ruined;
        ulong systems;
        TownSite town;
        using (World world = Open(save, data, walk, host, out LoadedSave loaded))
        {
            PopulationSystem population = world.SystemOf<PopulationSystem>()!;
            town = Pick(world, data);
            world.Commands.Enqueue(new FocusCommand(town.Position) { Tick = world.Tick });
            for (int i = 0; i < 900 && !Ready(world, population, town); i++) world.RunTick();
            Expect("the town loads", Ready(world, population, town));

            SitePools pools = population.PoolsOf(town.Index)!;
            pools.Ded = true;
            // As the engine stamps it: ticks since this world was made, not the game clock.
            pools.DiedAt = (float)(world.Tick * 0.0003055555571336299);
            // The mod looks once a game hour: let it see the wipe before the days are counted.
            world.GameHours += 1;
            world.RunTick();
            world.GameHours += 31 * 24;
            for (int i = 0; i < 20; i++) world.RunTick();
            // Stop part way, so that there is progress to carry over.
            world.GameHours += 3;
            for (int i = 0; i < 20; i++) world.RunTick();

            ruined = Ruined(world, town);
            systems = ModHash(world);
            Expect($"{town.Town.Name}: part of the town has fallen ({ruined.Length})", ruined.Length > 0);

            SaveGame written = Save(world, data, host, loaded, output);
            Expect("the save holds the mod's data", written.ModData.ContainsKey("meitou-ruins"));
        }

        foreach (ModHost? with in new[] { host, null })
        {
            string how = with is null ? "without the mod" : "with the mod";
            using World world = Open(output, data, walk, with, out _);
            PopulationSystem population = world.SystemOf<PopulationSystem>()!;
            if (with is not null) Expect($"{how}: the saved state reads back", ModHash(world) == systems);
            world.Commands.Enqueue(new FocusCommand(town.Position) { Tick = world.Tick });
            for (int i = 0; i < 900 && !Ready(world, population, town); i++) world.RunTick();
            Expect($"{how}: the save loads and the town with it", Ready(world, population, town));
            string[] now = Ruined(world, town);
            Expect($"{how}: the ruins are still ruins ({ruined.Count(now.Contains)} of {ruined.Length})", ruined.All(now.Contains));
        }

        Loot(data, walk, host, save, output + "-loot");
        BeyondTheTown(data, walk, host, save);
        KeptSetting(info, db, data);

        Console.WriteLine(s_failures == 0 ? "PASS      save and reload" : $"FAIL      {s_failures} save checks");
        return s_failures == 0 ? 0 : 1;
    }

    /// <summary>The game keeps only a setting that differs from the default, so an untouched one follows the mod's.</summary>
    private static void KeptSetting(ModInfo info, GameDatabase db, PopulationData data)
    {
        foreach ((string? kept, string now) in new[] { ((string?)null, "30"), ("14", "14"), ("60", "60") })
        {
            ModHost host = ModHost.Load(new ModHostOptions([info], db, data, () => null,
                _ => kept is null ? null : new Dictionary<string, string> { ["GraceDays"] = kept }));
            string got = host.Settings.SelectMany(g => g.Settings).First(s => s.Key == "GraceDays").Text;
            Expect($"setting: {(kept is null ? "never touched" : $"set to {kept}")}, the days are {got}", got == now);
        }
    }

    private static void Expect(string what, bool ok)
    {
        Console.WriteLine($"{(ok ? "PASS" : "FAIL")} {what}");
        if (!ok) s_failures++;
    }

    private static World Open(string folder, PopulationData data, IWalkability walk, ModHost? mods, out LoadedSave loaded)
    {
        SaveGame save = SaveGame.Load(SaveFolder.Open(folder));
        // A load leaves alone what the save does not name: as in a fresh process.
        data.Relations.Reset();
        var systems = StandardSystems.Build(data, walk, new StandardSystemOptions
        {
            SynchronousPaths = true,
            Extensions = mods?.Simulation,
            Population = new PopulationSettings { Background = false },
        }).Systems;
        World world = s_current = new World(new WorldSettings { Seed = 1, Threads = 1, PublishSnapshots = false }, walk, systems);
        loaded = SaveLoader.Load(world, save, data, new SaveLoadOptions { Appearances = data.Appearances, Levels = s_levels });
        mods?.RestoreSaveData(world, save.ModData);
        return world;
    }

    private static TownSite Pick(World world, PopulationData data)
    {
        var leader = world.Squads.Find(world.Player.Squad)!.Leader;
        Vector3 from = world.Characters.Previous[leader.Slot].Position;
        return data.Sites
            .Where(s => s.Town.Type == TownType.Town && s.Replacement is null && s.Record.OverrideTown.Count == 0
                && data.FactionOfSite(s.Index) is var f && f >= 0 && !data.IsPlayerFaction(world, f)
                && s.Buildings.Count(b => b.HasInterior && data.Db.Find(b.BuildingId) is { } r && ResidentRuins.CanBeDestroyed(data.Db, r)) >= 8)
            .OrderBy(s => Vector3.DistanceSquared(s.Position, from))
            .First();
    }

    private static bool Ready(World world, PopulationSystem population, TownSite town) =>
        population.StatusOf(town.Index) == SiteStatus.Loaded && world.Fixtures.IsRegistered(town.Index)
        && population.PoolsOf(town.Index) is { Started: true };

    private static string[] Ruined(World world, TownSite town) =>
        [.. town.Buildings.Where(world.Fixtures.IsDestroyed).Select(b => b.Key)];

    /// <summary>The mod's systems' own hash: its saved state and nothing else.</summary>
    private static ulong ModHash(World world)
    {
        var hasher = new StateHasher();
        foreach (IStateHashed system in world.Systems.OfType<IStateHashed>().Where(s => s.GetType().Assembly.GetName().Name == "MeitouRuins"))
            system.Hash(ref hasher);
        return hasher.Value;
    }
}
