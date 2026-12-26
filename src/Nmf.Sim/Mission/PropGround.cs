using Nmf.Sim.Core;
using Nmf.Sim.World;

namespace Nmf.Sim.Mission;

/// <summary>What a thing set on the map does to the ground it stands on (spec 2026-12-26-look-design §4).</summary>
/// <param name="LengthCm">Along its heading; <paramref name="WidthCm"/> across it.</param>
/// <param name="ClearCm">How far round it the forest has been cleared.</param>
/// <param name="HeightCm">What it hides and stops, up to this height.</param>
/// <param name="Cover">How well it stops bullets, 0..255.</param>
/// <param name="ConcealmentPerM">How much it hides per metre, 0..255.</param>
/// <param name="ExtraMoveCost">How much slower it is to get over or through, percent.</param>
/// <param name="Known">On the map from the start (a cabin, a fence), not only once seen.</param>
public sealed record PropKind(int LengthCm, int WidthCm, int ClearCm, short HeightCm, byte Cover, byte ConcealmentPerM, byte ExtraMoveCost, bool Known = false);

/// <summary>The things a mission sets on its map, and the ground as they leave it.</summary>
public static class PropGround
{
    /// <summary>Nothing here is impassable: a man can always climb over, and nobody is shut in by a tent put in the wrong place.</summary>
    public static readonly IReadOnlyDictionary<string, PropKind> Kinds = new Dictionary<string, PropKind>
    {
        ["plane_wreck"] = new(0, 0, 0, 0, 0, 0, 0),
        ["cabin"] = new(640, 520, 350, 300, 235, 255, 250, Known: true),
        ["tent"] = new(340, 260, 200, 150, 10, 200, 200),
        ["dugout"] = new(400, 400, 250, 110, 240, 220, 120),
        ["crates"] = new(200, 160, 150, 80, 170, 120, 120),
        ["sandbags"] = new(120, 360, 150, 90, 240, 200, 100),
        ["wire"] = new(100, 600, 150, 0, 0, 0, 250),
        ["campfire"] = new(100, 100, 250, 0, 0, 0, 60),
        ["cart"] = new(260, 160, 150, 110, 90, 120, 150),
        ["truck"] = new(520, 200, 200, 180, 190, 200, 220),
        ["haystack"] = new(230, 230, 200, 180, 60, 255, 150, Known: true),
        ["fence"] = new(60, 600, 150, 100, 40, 20, 100, Known: true),
        ["barrels"] = new(180, 180, 150, 90, 90, 120, 120),
        ["cache"] = new(160, 160, 100, 60, 120, 120, 80),
        // The ground itself (spec 2026-12-26-surprises-design §2): on the map from the start.
        ["windfall"] = new(700, 420, 150, 110, 150, 150, 200, Known: true),
        ["boulders"] = new(420, 360, 60, 120, 245, 220, 200, Known: true),
        ["crater"] = new(400, 400, 120, 70, 220, 120, 80, Known: true),
    };

    /// <summary>The map with the mission's things on it; the map itself is left alone, as it may serve another mission.</summary>
    public static GridMap Lay(GridMap map, IReadOnlyList<PropSpec> props)
    {
        if (props.All(p => Kinds[p.Kind].LengthCm == 0))
            return map;
        var laid = map.Copy();
        int grass = map.TerrainNames.ToList().IndexOf("grass"), forest = map.TerrainNames.ToList().IndexOf("forest");
        // The clearings first, all of them: one thing's clearing must not take away its neighbour.
        foreach (var prop in props)
            Each(laid, prop, Kinds[prop.Kind].ClearCm, cell =>
            {
                ref var c = ref laid[cell];
                if (c.TerrainId == forest && grass >= 0 && c.IsPassable)
                    c = new CellData(c.GroundHeightCm, 0, 0, 0, (ushort)grass);
            });
        foreach (var prop in props)
        {
            var kind = Kinds[prop.Kind];
            Each(laid, prop, 0, cell =>
            {
                ref var c = ref laid[cell];
                if (!c.IsPassable)
                    return;
                c = c with
                {
                    ObstacleHeightCm = 0, ConcealmentPerM = 0, Cover = 0, ExtraMoveCost = Math.Max(c.ExtraMoveCost, kind.ExtraMoveCost),
                    LowCover = Math.Max(c.LowCover, kind.Cover), LowCoverHeightCm = Math.Max(c.LowCoverHeightCm, kind.HeightCm),
                    LowConcealmentPerM = Math.Max(c.LowConcealmentPerM, kind.ConcealmentPerM),
                };
            });
        }
        return laid;
    }

    /// <summary>The ground a thing stands on and the clearing round it.</summary>
    public static IReadOnlyList<CellCoord> Ground(GridMap map, PropSpec prop)
    {
        var cells = new List<CellCoord>();
        Each(map, prop, Kinds[prop.Kind].ClearCm, cells.Add);
        return cells;
    }

    /// <summary>Every cell whose middle is within the thing's rectangle, or <paramref name="round"/> cm of it.</summary>
    private static void Each(GridMap map, PropSpec prop, int round, Action<CellCoord> act)
    {
        var kind = Kinds[prop.Kind];
        if (kind.LengthCm == 0)
            return;
        int along = kind.LengthCm / 2 + round, across = kind.WidthCm / 2 + round;
        // Its heading in eighths of a circle, in thousandths: whole numbers only, the same on every machine.
        var (fx, fy) = Eighths[prop.HeadingDeg / 45 % 8];
        int reach = (along + across) / SimConstants.CentimetersPerCell + 1;
        var middle = prop.At.ToCell();
        for (int y = middle.Y - reach; y <= middle.Y + reach; y++)
            for (int x = middle.X - reach; x <= middle.X + reach; x++)
            {
                var cell = new CellCoord(x, y);
                if (!map.InBounds(cell))
                    continue;
                var d = cell.CenterCm - prop.At;
                if (Math.Abs(d.X * fx + d.Y * fy) <= along * 1000 && Math.Abs(d.X * fy - d.Y * fx) <= across * 1000)
                    act(cell);
            }
    }

    /// <summary>North, north-east and so on: x to the right, y down.</summary>
    private static readonly (int X, int Y)[] Eighths = [(0, -1000), (707, -707), (1000, 0), (707, 707), (0, 1000), (-707, 707), (-1000, 0), (-707, -707)];
}
