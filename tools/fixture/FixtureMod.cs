using Meitou.Modding;
using Meitou.Simulation;

namespace RuinsFixture;

public sealed class FixtureMod : IMod
{
    // mod-check builds several worlds: each gets a script of its own, at the end of the systems, after the mod's.
    public void Initialize(ModContext context) =>
        context.AddSystem("ruins-fixture", _ => new Script(context.Log, context.LogError), SystemAnchor.End);
}
