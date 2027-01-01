using System.Numerics;
using Meitou.Data.World;
using Meitou.Simulation;
using Meitou.Simulation.Population;

/// <summary>
/// The bare terrain with, under each of a town's display places, one of seven things the game has there: a floor at the display's
/// height; nothing but a roof far above, which is out of reach; a ledge a little above; no floor and the terrain far below, as under
/// a deck; no floor and the terrain above the display, as in a house dug into a hill; a hole that furniture cut in the floor; the
/// bare ground at the building's foot with the floor 20 above it, as in a house on stilts.
/// </summary>
internal sealed class Floors(IWalkability terrain, TownSite town) : IWalkability
{
    private enum Kind { Floor, Roof, Ledge, Deck, Buried, Hole, Raised }

    /// <summary>A display place, and the height of its building's foot.</summary>
    private readonly (Vector3 At, float Foot, Kind Kind)[] _places =
        [.. town.Buildings.SelectMany(b => b.ItemSlots.Select(s => (Slot: s, Foot: b.Position.Y)))
            .OrderBy(p => p.Slot.Id, StringComparer.Ordinal).Select((p, i) => (p.Slot.Position, p.Foot, (Kind)(i % 7)))];

    private IEnumerable<(Vector3 At, float Foot, Kind Kind)> Under(float x, float z) =>
        _places.Where(p => Vector2.DistanceSquared(new(p.At.X, p.At.Z), new(x, z)) < 0.25f);

    public float GroundHeight(float x, float z) => terrain.GroundHeight(x, z);
    public float TerrainHeight(float x, float z)
    {
        foreach (var (at, foot, kind) in Under(x, z).Take(1))
        {
            if (kind == Kind.Deck) return MathF.Min(foot, at.Y) - 100;
            if (kind == Kind.Buried) return at.Y + 40;
            if (kind == Kind.Raised) return foot;
        }

        return terrain.TerrainHeight(x, z);
    }
    public bool IsWalkable(float x, float z) => terrain.IsWalkable(x, z);
    public PathResult FindPath(Vector3 from, Vector3 to) => terrain.FindPath(from, to);

    public float GroundHeight(float x, float z, float nearY)
    {
        TryStand(x, z, nearY, out float y);
        return y;
    }

    public bool TryStand(float x, float z, float nearY, out float y)
    {
        var under = Under(x, z).ToArray();
        if (under.Length == 0) return terrain.TryStand(x, z, nearY, out y);
        y = under[0].Kind switch
        {
            Kind.Floor => under.Min(p => p.At.Y),
            Kind.Ledge => under.Max(p => p.At.Y) + 5,
            _ => TerrainHeight(x, z) + 80,
        };
        return under[0].Kind is Kind.Floor or Kind.Ledge;
    }

    // A hole furniture cut in a floor 8 above the foot: nothing under the place itself, the floor just beside it.
    public Vector3? FloorNear(float x, float z, float y, float slack)
    {
        var under = Under(x, z).ToArray();
        if (under.Length == 0) return IWalkability.ScanFloor(this, x, z, y, slack);
        float floor = under[0].Foot + 8;
        if (under[0].Kind == Kind.Hole) return MathF.Abs(floor - y) <= slack ? new Vector3(x + 4, floor, z) : null;
        if (under[0].Kind == Kind.Raised)
        {
            foreach (float at in (float[])[under[0].Foot + 20, under[0].Foot])
                if (MathF.Abs(at - y) <= slack) return new Vector3(x, at, z);
            return null;
        }

        return TryStand(x, z, y, out float stand) && MathF.Abs(stand - y) <= slack ? new Vector3(x, stand, z) : null;
    }

    /// <summary>
    /// Whether a thing at <paramref name="at"/> lies where it should: on what is under it, else at its building's foot; never above
    /// where it was, and never under the terrain.
    /// </summary>
    public bool Rests(Vector3 at)
    {
        var under = Under(at.X, at.Z).ToArray();
        float ground = TerrainHeight(at.X, at.Z);
        bool On(float y) => MathF.Abs(at.Y - y) <= 1;
        if (under.Length == 0) return On(terrain.GroundHeight(at.X, at.Z, at.Y)) || On(ground) || town.Buildings.Any(b => Vector3.Distance(b.Position, at) < 400 && On(b.Position.Y));
        return under[0].Kind switch
        {
            Kind.Floor => On(MathF.Max(under.Min(p => p.At.Y), ground)),
            Kind.Ledge => under.Any(p => On(MathF.Max(p.At.Y, ground)) || On(MathF.Max(MathF.Min(p.Foot, p.At.Y), ground))) || On(ground),
            Kind.Raised => under.Any(p => On(MathF.Max(MathF.Min(p.At.Y >= p.Foot + 12 ? p.Foot + 20 : p.Foot, p.At.Y), ground))),
            Kind.Hole => under.Any(p => On(MathF.Max(MathF.Min(p.Foot + 8, p.At.Y), ground))),
            _ => under.Any(p => On(MathF.Max(MathF.Min(p.Foot, p.At.Y), ground))),
        };
    }

    /// <summary>How many of the things lie at a place of each kind.</summary>
    public int[] Count(IEnumerable<Meitou.Simulation.Items.GroundItem> things)
    {
        var count = new int[7];
        foreach (var thing in things)
        {
            foreach (var place in Under(thing.Position.X, thing.Position.Z).Take(1)) count[(int)place.Kind]++;
        }

        return count;
    }
}
