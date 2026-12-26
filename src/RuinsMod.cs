using Meitou.Modding;
using Meitou.Simulation;

namespace MeitouRuins;

/// <summary>
/// Entry point. Meitou Ruins lets wiped-out NPC towns, faction bases and outposts fall into ruin a few buildings at a time
/// (<see cref="RuinSystem"/>). Public API only; no Harmony.
/// </summary>
public sealed class RuinsMod : IMod
{
    public void Initialize(ModContext context)
    {
        var settings = new RuinSettings();
        try
        {
            context.AddSettings(settings);
        }
        catch (Exception e)
        {
            context.LogError($"settings page not added, using defaults ({e.GetType().Name}: {e.Message})");
        }

        context.AddSystem("ruins", _ => new RuinSystem(settings, context.Log, context.LogError), SystemAnchor.End);
    }
}
