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
    IReadOnlyDictionary<string, (int MinS, int MaxS)> Delays);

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
        return spec with
        {
            Enemy = Enemies(spec, vary, map, rng, taken, reach),
            EventList = spec.Events.Select(e => vary.Delays.TryGetValue(e.Id, out var d) && e.When.AfterTicks is not null
                ? e with { When = e.When with { AfterTicks = rng.NextInt(d.MinS, d.MaxS + 1) * (long)SimConstants.TicksPerSecond } }
                : e).ToList(),
        };
    }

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
            result.Add(man with
            {
                At = (cell.X, cell.Y),
                Nerve = Vary(man.Nerve, vary.Skills, 100, rng),
                Marksmanship = Vary(man.Marksmanship, vary.Skills, 100, rng),
                Experience = Vary(man.Experience, vary.Skills, 100, rng),
                Morale = man.Morale is { } morale ? Vary(morale, vary.Skills * 5, 1000, rng) : null,
            });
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
