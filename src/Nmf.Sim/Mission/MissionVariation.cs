using Nmf.Sim.Core;
using Nmf.Sim.World;

namespace Nmf.Sim.Mission;

/// <summary>How one enemy squad varies: where it is, how far each man strays from his spot, how many of them there are.</summary>
/// <param name="Spots">Where the squad's first man may be (metres), the others round him as the mission has them; empty: as given.</param>
/// <param name="MinMen">At least, and at most <paramref name="MaxMen"/>, of its men; null: all of them.</param>
public sealed record SquadVariation(IReadOnlyList<(int X, int Y)> Spots, int ScatterM = 0, int? MinMen = null, int? MaxMen = null);

/// <summary>What a mission leaves to chance (spec 2026-12-24-variation-design §3).</summary>
public sealed record VariationSpec(
    int Skills,
    string? FoxholeSquad,
    IReadOnlyDictionary<string, SquadVariation> Squads,
    IReadOnlyDictionary<string, IReadOnlyList<Vec2>> Places,
    IReadOnlyDictionary<string, (int MinS, int MaxS)> Delays,
    SurprisesSpec? Surprises = null,
    GroundVariation? Ground = null,
    int FogPct = 0);

/// <summary>Things that may be met on the way (spec 2026-12-26-surprises-design §1): so many of them in one game.</summary>
public sealed record SurprisesSpec(int Min, int Max, IReadOnlyList<SurpriseSpec> Of);

/// <summary>One of them, laid out as at the first of its spots.</summary>
/// <param name="Known">The rough place of the cache is on the map.</param>
/// <param name="Message">Told at the start of the mission.</param>
public sealed record SurpriseSpec(string Id, IReadOnlyList<Vec2> Spots, IReadOnlyList<SoldierSpec> Men, IReadOnlyList<PropSpec> Props,
    CacheSpec? Cache = null, bool Known = true, Localized? Message = null);

/// <summary>Fallen trees, boulders and craters strewn over a part of the map (spec 2026-12-26-surprises-design §2): kind and how many.</summary>
public sealed record GroundVariation(Vec2 Min, Vec2 Max, IReadOnlyDictionary<string, int> Kinds);

/// <summary>Rolls a mission's variation before it starts: an ordinary <see cref="MissionSpec"/>, always the same for the same seed.</summary>
public static class MissionVariation
{
    /// <summary>A stream of its own, so the setup does not use up the fight's random numbers.</summary>
    private const ulong Stream = 1939;
    private const int NearestCellSearchM = 25;

    public static MissionSpec Roll(MissionSpec spec, GridMap map, ulong seed)
    {
        if (spec.Variation is not { } vary)
            return spec;
        var rng = new Rng(seed, Stream);
        var taken = new HashSet<CellCoord>();
        // Ground the player's first man can walk to: the regions are looked up once, not for every cell tried.
        var start = spec.Player.FirstOrDefault(p => p.At is not null && !p.Stranded)?.At is { } at ? new CellCoord(at.X, at.Y).CenterCm
            : map.Features.Points.FirstOrDefault(p => p.Type == Scenarios.SkirmishScenario.BluePointType)?.Position ?? Vec2.Zero;
        var reach = Pathfinder.ReachableFrom(map, start);
        spec = MovePlaces(spec, vary, map, rng, taken, reach);
        spec = spec with
        {
            Enemy = Enemies(spec, vary, map, rng, taken, reach),
            EventList = spec.Events.Select(e => vary.Delays.TryGetValue(e.Id, out var d) && e.When.AfterTicks is not null
                ? e with { When = e.When with { AfterTicks = rng.NextInt(d.MinS, d.MaxS + 1) * (long)SimConstants.TicksPerSecond } }
                : e).ToList(),
        };
        // Last, so that what a seed gave before these were thought of is still what it gives.
        if (vary.Surprises is { } surprises)
            spec = Surprise(spec, surprises, vary.Skills, map, rng, taken, reach);
        if (vary.Ground is { } ground)
            spec = Strew(spec, ground, map, rng);
        if (vary.FogPct > 0 && rng.NextInt(100) < vary.FogPct)
            spec = Told(spec with { Fog = true }, "fog", new Localized("Fog has come down: men are harder to make out, yours and theirs.", "Sumu on laskeutunut: miehiä on vaikeampi huomata, sekä omia että vihollisia."));
        return spec;
    }

    private const int CacheAreaCm = 3_000, CacheOffCm = 1_800;

    private static MissionSpec Surprise(MissionSpec spec, SurprisesSpec surprises, int skills, GridMap map, Rng rng, HashSet<CellCoord> taken, Func<Vec2, bool> reach)
    {
        var left = surprises.Of.ToList();
        for (int n = rng.NextInt(surprises.Min, surprises.Max + 1); n > 0 && left.Count > 0; n--)
        {
            int pick = rng.NextInt(left.Count);
            var one = left[pick];
            left.RemoveAt(pick);
            var shift = one.Spots[rng.NextInt(one.Spots.Count)] - one.Spots[0];
            Vec2 Moved(Vec2 at) => Free(map, (at + shift).ToCell(), taken, reach).CenterCm;
            var props = one.Props.Select(p => p with { At = p.At + shift }).ToList();
            var men = one.Men.Select(m =>
            {
                var cell = Moved(new CellCoord(m.At!.Value.X, m.At.Value.Y).CenterCm).ToCell();
                return Varied(m, skills, rng) with { At = (cell.X, cell.Y) };
            }).ToList();
            var caches = spec.Caches.ToList();
            if (one.Cache is { } cache)
            {
                var at = Moved(cache.At);
                // Told of, but not to the metre: somewhere in a square that is not centred on it.
                var middle = at + new Vec2(rng.NextInt(-CacheOffCm, CacheOffCm + 1), rng.NextInt(-CacheOffCm, CacheOffCm + 1));
                var reachCm = new Vec2(CacheAreaCm, CacheAreaCm);
                caches.Add(cache with { At = at, Area = one.Known ? new MapZone("cache", "mission", middle - reachCm, middle + reachCm) : null });
                props.Add(new PropSpec("cache", at, 45 * rng.NextInt(8)));
            }
            spec = spec with { Enemy = [.. spec.Enemy, .. men], PropList = [.. spec.Props, .. props], CacheList = caches };
            if (one.Message is { } message)
                spec = Told(spec, one.Id, message);
        }
        return spec;
    }

    /// <summary>The first message comes a few seconds into the mission, each further one once the one before has been read.</summary>
    private const int FirstToldS = 4, NextToldS = 9;

    private static MissionSpec Told(MissionSpec spec, string id, Localized text) => spec with
    {
        EventList = [.. spec.Events, new EventSpec("surprise_" + id, new EventCondition(AfterTicks: (FirstToldS + NextToldS * spec.Events.Count(e => e.Id.StartsWith("surprise_", StringComparison.Ordinal))) * SimConstants.TicksPerSecond), [new EventAction(EventActionKind.Message, Text: text)])],
    };

    /// <summary>Clear of the men's places, the things set by the mission and the foxholes.</summary>
    private const int StrewnApartCm = 1_200, StrewTries = 30;

    private static MissionSpec Strew(MissionSpec spec, GroundVariation ground, GridMap map, Rng rng)
    {
        var names = map.TerrainNames.ToList();
        int[] bare = [names.IndexOf("road"), names.IndexOf("water")];
        var keep = spec.Player.Concat(spec.Enemy).Where(m => m.At is not null).Select(m => new CellCoord(m.At!.Value.X, m.At.Value.Y).CenterCm)
            .Concat(spec.Props.Select(p => p.At)).Concat(spec.Places.Values).Concat(map.Features.Points.Select(p => p.Position)).ToList();
        var strewn = new List<PropSpec>();
        foreach (var kind in ground.Kinds.Keys.OrderBy(k => k, StringComparer.Ordinal))
            for (int n = ground.Kinds[kind]; n > 0; n--)
                for (int attempt = 0; attempt < StrewTries; attempt++)
                {
                    var at = new Vec2(rng.NextInt(ground.Min.X, ground.Max.X), rng.NextInt(ground.Min.Y, ground.Max.Y)).ToCell().CenterCm;
                    if (!map.InBounds(at.ToCell()) || keep.Any(k => (k - at).LengthSquared < (long)StrewnApartCm * StrewnApartCm) || !Natural(map, at.ToCell(), bare))
                        continue;
                    strewn.Add(new PropSpec(kind, at, 45 * rng.NextInt(8)));
                    keep.Add(at);
                    break;
                }
        return spec with { PropList = [.. spec.Props, .. strewn] };
    }

    /// <summary>Neither a road nor water within four metres.</summary>
    private static bool Natural(GridMap map, CellCoord middle, int[] bare)
    {
        for (int y = middle.Y - 4; y <= middle.Y + 4; y++)
            for (int x = middle.X - 4; x <= middle.X + 4; x++)
                if (new CellCoord(x, y) is var cell && (!map.InBounds(cell) || bare.Contains(map[cell].TerrainId)))
                    return false;
        return true;
    }

    private static SoldierSpec Varied(SoldierSpec man, int skills, Rng rng) => man with
    {
        Nerve = Vary(man.Nerve, skills, 100, rng),
        Marksmanship = Vary(man.Marksmanship, skills, 100, rng),
        Experience = Vary(man.Experience, skills, 100, rng),
        Morale = man.Morale is { } morale ? Vary(morale, skills * 5, 1000, rng) : null,
    };

    /// <summary>Each varied place at one of its points; the things set there and the stranded men by them go along.</summary>
    private static MissionSpec MovePlaces(MissionSpec spec, VariationSpec vary, GridMap map, Rng rng, HashSet<CellCoord> taken, Func<Vec2, bool> reach)
    {
        const long besideSq = 1_500L * 1_500;
        foreach (var name in vary.Places.Keys.OrderBy(k => k, StringComparer.Ordinal))
        {
            var from = spec.Places[name];
            var to = vary.Places[name][rng.NextInt(vary.Places[name].Count)];
            var shift = to - from;
            var player = spec.Player.Select(p =>
            {
                if (!p.Stranded || p.At is not { } at || (new CellCoord(at.X, at.Y).CenterCm - from).LengthSquared > besideSq)
                    return p;
                var cell = Free(map, (new CellCoord(at.X, at.Y).CenterCm + shift).ToCell(), taken, reach);
                return p with { At = (cell.X, cell.Y) };
            }).ToList();
            spec = spec with
            {
                Player = player,
                PlaceList = spec.Places.ToDictionary(kv => kv.Key, kv => kv.Key == name ? to : kv.Value),
                PropList = spec.Props.Select(p => p.At == from ? p with { At = to } : p).ToList(),
            };
        }
        return spec;
    }

    private static List<SoldierSpec> Enemies(MissionSpec spec, VariationSpec vary, GridMap map, Rng rng, HashSet<CellCoord> taken, Func<Vec2, bool> reach)
    {
        // Everyone's spot as the mission has it: his own, or the map's next red point.
        var points = map.Features.Points.Where(p => p.Type == Scenarios.SkirmishScenario.RedPointType).Select(p => p.Position.ToCell()).ToList();
        int point = 0;
        var men = spec.Enemy.Select(m => (Man: m, Cell: m.At is { } at ? new CellCoord(at.X, at.Y)
            : point < points.Count ? points[point++] : throw new ArgumentException($"mission '{spec.Id}': the map has too few 'red' points"))).ToList();
        string SquadOf(SoldierSpec m) => m.Squad ?? spec.SquadNames.Keys.FirstOrDefault() ?? "";

        var gone = new HashSet<int>();
        var shift = new Dictionary<string, Vec2>();
        foreach (var squad in vary.Squads.Keys.OrderBy(k => k, StringComparer.Ordinal))
        {
            var v = vary.Squads[squad];
            var members = Enumerable.Range(0, men.Count).Where(i => SquadOf(men[i].Man) == squad).ToList();
            if (members.Count == 0)
                continue;
            if (v.Spots.Count > 0)
            {
                var (x, y) = v.Spots[rng.NextInt(v.Spots.Count)];
                shift[squad] = new CellCoord(x, y).CenterCm - men[members[0]].Cell.CenterCm;
            }
            if (v.MinMen is { } min && v.MaxMen is { } max)
            {
                int strength = Math.Min(members.Count, rng.NextInt(min, max + 1));
                // The leader and whoever carries something the mission is about are always there.
                var spare = members.Where(i => !men[i].Man.Leader && men[i].Man.Items is not { Count: > 0 }).ToList();
                for (int left = members.Count - strength; left > 0 && spare.Count > 0; left--)
                {
                    int pick = rng.NextInt(spare.Count);
                    gone.Add(spare[pick]);
                    spare.RemoveAt(pick);
                }
            }
        }

        var holes = map.Features.Points.Where(p => p.Type == "foxhole").Select(p => p.Position.ToCell()).ToList();
        var result = new List<SoldierSpec>();
        for (int i = 0; i < men.Count; i++)
        {
            if (gone.Contains(i))
                continue;
            var (man, cell) = men[i];
            string squad = SquadOf(man);
            if (squad == vary.FoxholeSquad && holes.Count > 0)
            {
                int h = rng.NextInt(holes.Count);
                cell = holes[h];
                holes.RemoveAt(h);
            }
            else
            {
                if (shift.TryGetValue(squad, out var by))
                    cell = (cell.CenterCm + by).ToCell();
                if (vary.Squads.TryGetValue(squad, out var v) && v.ScatterM > 0)
                    cell = new CellCoord(cell.X + rng.NextInt(-v.ScatterM, v.ScatterM + 1), cell.Y + rng.NextInt(-v.ScatterM, v.ScatterM + 1));
            }
            cell = Free(map, cell, taken, reach);
            result.Add(Varied(man, vary.Skills, rng) with { At = (cell.X, cell.Y) });
        }
        return result;
    }

    private static int Vary(int value, int by, int max, Rng rng) => by == 0 ? value : Math.Clamp(value + rng.NextInt(-by, by + 1), 0, max);

    /// <summary>The nearest cell to <paramref name="wanted"/> nobody has taken, passable and with a way to the rest of the map.</summary>
    private static CellCoord Free(GridMap map, CellCoord wanted, HashSet<CellCoord> taken, Func<Vec2, bool> reach)
    {
        for (int r = 0; r <= NearestCellSearchM; r++)
            for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r)
                        continue;
                    var cell = new CellCoord(wanted.X + dx, wanted.Y + dy);
                    if (map.InBounds(cell) && map[cell].IsPassable && !taken.Contains(cell) && reach(cell.CenterCm))
                    {
                        taken.Add(cell);
                        return cell;
                    }
                }
        throw new ArgumentException($"no free ground within {NearestCellSearchM} m of ({wanted.X}, {wanted.Y})");
    }
}
