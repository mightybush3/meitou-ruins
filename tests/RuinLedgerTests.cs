using Meitou.Simulation;
using Xunit;

namespace MeitouRuins.Tests;

public class RuinLedgerTests
{
    // The engine's DiedAt (PopulationSystem.Hours): hours of ticks since this world was loaded, not the game clock.
    private static float Stamp(long tick) => (float)(tick * 0.0003055555571336299);

    [Fact]
    public void A_wipe_is_dated_from_when_the_mod_first_sees_it()
    {
        var ledger = new RuinLedger();

        // A wipe long before the game hour, going by the stamp: the grace time still runs from now.
        TownEntry entry = ledger.Observe("town", Stamp(500), hour: 4000);

        Assert.Equal(4000, entry.DeadSinceHour);
        Assert.False(RuinRules.IsRipe(entry.DeadSinceHour, 4001, RuinRules.DefaultGraceDays));
        Assert.Equal(4000, ledger.Observe("town", Stamp(500), hour: 4100).DeadSinceHour);
    }

    [Theory]
    [InlineData(900_000)] // a later wipe
    [InlineData(10)]      // a later wipe after a load, when the tick count has started again
    public void A_different_stamp_is_a_new_wipe(long tick)
    {
        var ledger = new RuinLedger();
        ledger.Observe("town", Stamp(500_000), 4000).Started = true;

        Assert.True(ledger.Observe("town", Stamp(500_000), 4010).Started);
        TownEntry again = ledger.Observe("town", Stamp(tick), 4020);

        Assert.False(again.Started);
        Assert.Equal(4020, again.DeadSinceHour);
    }

    [Fact]
    public void A_forgotten_town_is_gone()
    {
        var ledger = new RuinLedger();
        ledger.Observe("town", 50, 80);

        ledger.Forget("town");

        Assert.Null(ledger.Find("town"));
        Assert.Equal(0, ledger.Count);
    }

    [Fact]
    public void An_empty_ledger_adds_nothing_to_the_hash()
    {
        var ledger = new RuinLedger();
        ledger.Observe("town", 50, 80);
        ledger.Forget("town");

        Assert.Equal(new StateHasher().Value, HashOf(ledger));
        Assert.Equal(new StateHasher().Value, HashOf(ledger, new RuinSettings { GraceDays = 3 }));
    }

    [Fact]
    public void The_hash_follows_the_contents_and_not_the_order_of_arrival()
    {
        var one = new RuinLedger();
        one.Observe("a", 1, 10);
        one.Observe("b", 2, 10);
        var two = new RuinLedger();
        two.Observe("b", 2, 10);
        two.Observe("a", 1, 10);

        Assert.Equal(HashOf(one), HashOf(two));
        two.Find("a")!.NextStepHour = 12;
        Assert.NotEqual(HashOf(one), HashOf(two));
    }

    [Fact]
    public void Saved_state_reads_back_the_same()
    {
        var saved = new RuinLedger();
        TownEntry entry = saved.Observe("town", 50, 400);
        entry.NextStepHour = 402;
        entry.Started = true;
        saved.Observe("other", 60, 400).Finished = true;

        var loaded = new RuinLedger();
        loaded.Read(new MemoryStream(Bytes(saved)));

        Assert.Equal(2, loaded.Count);
        Assert.Equal(HashOf(saved), HashOf(loaded));
    }

    [Fact]
    public void Unreadable_save_data_leaves_the_ledger_empty()
    {
        var saved = new RuinLedger();
        saved.Observe("town", 50, 400);
        var loaded = new RuinLedger();
        loaded.Observe("stale", 1, 2);
        byte[] cut = Bytes(saved)[..^3];

        Assert.ThrowsAny<IOException>(() => loaded.Read(new MemoryStream(cut)));

        Assert.Equal(0, loaded.Count);
    }

    [Theory]
    [InlineData(1, 0, 0)]
    [InlineData(0, 1, 0)]
    [InlineData(0, 0, 1)]
    public void Every_setting_is_hashed_once_there_is_a_town(int days, int buildings, int hours)
    {
        var ledger = new RuinLedger();
        ledger.Observe("town", Stamp(500), 4000);
        var settings = new RuinSettings();
        settings.GraceDays += days;
        settings.BuildingsPerStep += buildings;
        settings.HoursBetweenSteps += hours;

        Assert.NotEqual(HashOf(ledger), HashOf(ledger, settings));
    }

    [Fact]
    public void Version_1_save_data_is_refused()
    {
        var ledger = new RuinLedger();

        Assert.Throws<InvalidDataException>(() => ledger.Read(new MemoryStream(BitConverter.GetBytes(1))));
    }

    private static byte[] Bytes(RuinLedger ledger)
    {
        var stream = new MemoryStream();
        ledger.Write(stream);
        return stream.ToArray();
    }

    private static ulong HashOf(RuinLedger ledger, RuinSettings? settings = null)
    {
        var hasher = new StateHasher();
        ledger.Hash(ref hasher, settings ?? new RuinSettings());
        return hasher.Value;
    }
}
