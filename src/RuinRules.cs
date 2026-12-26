using Meitou.Data.Gameplay;
using Meitou.Simulation;

namespace MeitouRuins;

/// <summary>The rules that need no world: which settlements count, when they are ripe, and in what order buildings fall.</summary>
internal static class RuinRules
{
    public const int DefaultGraceDays = 14;
    public const int DefaultBuildingsPerStep = 2;
    public const int DefaultHoursBetweenSteps = 2;
    public const double HoursPerDay = 24;

    /// <summary>
    /// Settlements that stand for good: towns, villages, outposts, faction bases (military, slave camp, prison) and ruins.
    /// Never nests, which are rebuilt as areas load, nor map markers. (Bandit camps are not town sites at all.)
    /// </summary>
    public static bool InScope(TownType type) =>
        type is TownType.Town or TownType.Village or TownType.Outpost or TownType.Military or TownType.SlaveCamp
            or TownType.Prison or TownType.Ruins;

    /// <summary>Whether a settlement's death is worth remembering.</summary>
    /// <param name="wiped">The engine's wiped-out flag.</param>
    /// <param name="switched">Another version of the town has taken over (a world-state override).</param>
    public static bool ShouldTrack(TownType type, bool wiped, bool switched, bool playerTown) =>
        wiped && !switched && !playerTown && InScope(type);

    public static bool IsRipe(double deadSinceHour, double nowHour, int graceDays) =>
        nowHour - deadSinceHour >= graceDays * HoursPerDay;

    /// <summary>The order a town's buildings fall in: shuffled by the world seed, the same on every run.</summary>
    public static IEnumerable<string> Order(ulong seed, IEnumerable<string> buildings) =>
        buildings.OrderBy(key => Rng.Hash(seed, Rng.StableHash(key), RngPurpose.Build))
            .ThenBy(key => key, StringComparer.Ordinal);
}
