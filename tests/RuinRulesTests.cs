using Meitou.Data.Gameplay;
using Xunit;

namespace MeitouRuins.Tests;

public class RuinRulesTests
{
    // Named, not typed: xunit reads the attributes before the engine's assemblies can be resolved.
    private static TownType Type(string name) => Enum.Parse<TownType>(name);

    [Theory]
    [InlineData("Town")]
    [InlineData("Village")]
    [InlineData("Outpost")]
    [InlineData("Military")]
    [InlineData("SlaveCamp")]
    [InlineData("Prison")]
    [InlineData("Ruins")]
    public void Settlements_are_in_scope(string type) => Assert.True(RuinRules.InScope(Type(type)));

    [Theory]
    [InlineData("Nest")]
    [InlineData("NestMarker")]
    [InlineData("PointOfInterest")]
    [InlineData("Null")]
    public void Nests_and_markers_are_not(string type) => Assert.False(RuinRules.InScope(Type(type)));

    [Theory]
    [InlineData("Town", true, false, false, true)]
    [InlineData("Town", false, false, false, false)] // alive, or come back to life
    [InlineData("Town", true, true, false, false)]   // switched to another version
    [InlineData("Town", true, false, true, false)]   // the player's
    [InlineData("Nest", true, false, false, false)]
    public void Only_a_wiped_NPC_settlement_is_tracked(string type, bool wiped, bool switched, bool player, bool tracked) =>
        Assert.Equal(tracked, RuinRules.ShouldTrack(Type(type), wiped, switched, player));

    [Fact]
    public void A_town_is_ripe_after_fourteen_days_and_not_before()
    {
        const double dead = 100;
        double ripe = dead + 14 * 24;

        Assert.Equal(14, RuinRules.DefaultGraceDays);
        Assert.False(RuinRules.IsRipe(dead, ripe - 0.01, RuinRules.DefaultGraceDays));
        Assert.True(RuinRules.IsRipe(dead, ripe, RuinRules.DefaultGraceDays));
    }

    [Fact]
    public void The_order_depends_on_the_seed_and_not_on_the_order_given()
    {
        string[] keys = [.. Enumerable.Range(0, 30).Select(i => $"building-{i}")];

        string[] first = [.. RuinRules.Order(1, keys)];

        Assert.Equal(first, RuinRules.Order(1, keys.Reverse()));
        Assert.NotEqual(first, RuinRules.Order(2, keys));
        Assert.Equal(keys.Order(), first.Order());
    }

    [Fact]
    public void Settings_start_at_the_named_defaults()
    {
        var settings = new RuinSettings();

        Assert.Equal(RuinRules.DefaultGraceDays, settings.GraceDays);
        Assert.Equal(RuinRules.DefaultBuildingsPerStep, settings.BuildingsPerStep);
        Assert.Equal(RuinRules.DefaultHoursBetweenSteps, settings.HoursBetweenSteps);
    }
}
