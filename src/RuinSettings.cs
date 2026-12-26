using Meitou.Modding;

namespace MeitouRuins;

/// <summary>The settings on the Settings screen's Mods page. Read at the time of use, so an edit applies at once.</summary>
public sealed class RuinSettings
{
    [Setting("Days a town stays wiped out before it falls into ruin", Min = 1, Max = 365, Step = 1)]
    public int GraceDays { get; set; } = RuinRules.DefaultGraceDays;

    [Setting("Buildings ruined at a time", Min = 1, Max = 20, Step = 1)]
    public int BuildingsPerStep { get; set; } = RuinRules.DefaultBuildingsPerStep;

    [Setting("Game hours between those", Min = 1, Max = 240, Step = 1)]
    public int HoursBetweenSteps { get; set; } = RuinRules.DefaultHoursBetweenSteps;
}
