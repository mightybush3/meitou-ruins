using Meitou.Simulation;

namespace MeitouRuins;

/// <summary>What is remembered about one wiped-out town.</summary>
internal sealed class TownEntry
{
    /// <summary>The whole game hour at which the mod first saw the town wiped out.</summary>
    public required double DeadSinceHour { get; init; }

    /// <summary>
    /// The engine's <c>DiedAt</c> for that wipe, kept only to tell one wipe from the next. It is <em>not</em> game time: the
    /// engine stamps it from the world's tick count, which restarts at 0 on every load.
    /// </summary>
    public required float DiedAt { get; init; }
    public double NextStepHour { get; set; }
    public bool Started { get; set; }
    public bool Finished { get; set; }
}

/// <summary>
/// The saved state: the wiped-out towns, when each was first seen dead, and how far its decay has got. Which buildings are
/// already ruined is not kept here: the engine saves that itself.
/// </summary>
internal sealed class RuinLedger
{
    private const int Version = 2;
    private const int HashMarker = 0x5255494E; // "RUIN"

    private readonly SortedDictionary<string, TownEntry> _towns = new(StringComparer.Ordinal);

    public int Count => _towns.Count;

    public TownEntry? Find(string town) => _towns.GetValueOrDefault(town);

    public void Forget(string town) => _towns.Remove(town);

    /// <summary>
    /// The entry for a town that is wiped out now, made if there is none. <paramref name="diedAt"/> is the engine's stamp of
    /// the wipe; a different one from the one remembered means the town came back and died again between two looks, which
    /// starts over.
    /// </summary>
    public TownEntry Observe(string town, float diedAt, double hour)
    {
        if (_towns.TryGetValue(town, out TownEntry? entry) && entry.DiedAt == diedAt)
            return entry;

        entry = new TownEntry { DeadSinceHour = hour, DiedAt = diedAt };
        _towns[town] = entry;
        return entry;
    }

    /// <summary>
    /// The towns, and the settings that decide what happens to them. Adds nothing when there is nothing to remember, so the
    /// world hash is the game's own.
    /// </summary>
    public void Hash(ref StateHasher h, RuinSettings settings)
    {
        if (_towns.Count == 0) return;

        h.Add(HashMarker);
        h.Add(settings.GraceDays);
        h.Add(settings.BuildingsPerStep);
        h.Add(settings.HoursBetweenSteps);
        h.Add(_towns.Count);
        foreach ((string town, TownEntry e) in _towns)
        {
            h.Add(Rng.StableHash(town));
            h.Add(e.DeadSinceHour);
            h.Add(e.DiedAt);
            h.Add(e.NextStepHour);
            h.Add(e.Started);
            h.Add(e.Finished);
        }
    }

    public void Write(Stream stream)
    {
        using var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        writer.Write(Version);
        writer.Write(_towns.Count);
        foreach ((string town, TownEntry e) in _towns)
        {
            writer.Write(town);
            writer.Write(e.DeadSinceHour);
            writer.Write(e.DiedAt);
            writer.Write(e.NextStepHour);
            writer.Write(e.Started);
            writer.Write(e.Finished);
        }
    }

    /// <summary>Replaces the contents. Throws on data it cannot read, and is then empty.</summary>
    public void Read(Stream stream)
    {
        _towns.Clear();
        using var reader = new BinaryReader(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        int version = reader.ReadInt32();
        if (version != Version) throw new InvalidDataException($"unknown save data version {version}");

        var read = new List<(string, TownEntry)>();
        for (int i = reader.ReadInt32(); i > 0; i--)
        {
            string town = reader.ReadString();
            read.Add((town, new TownEntry
            {
                DeadSinceHour = reader.ReadDouble(),
                DiedAt = reader.ReadSingle(),
                NextStepHour = reader.ReadDouble(),
                Started = reader.ReadBoolean(),
                Finished = reader.ReadBoolean(),
            }));
        }

        foreach ((string town, TownEntry entry) in read) _towns[town] = entry;
    }
}
