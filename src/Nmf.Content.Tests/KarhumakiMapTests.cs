using Nmf.Content.Tiled;
using Nmf.Content.Weapons;
using Nmf.Sim.Core;
using Nmf.Sim.Events;
using Nmf.Sim.Orders;
using Nmf.Sim.Scenarios;
using Nmf.Sim.Units;
using Nmf.Sim.World;

namespace Nmf.Content.Tests;

/// <summary>The 1 km real-terrain map (tools/mapgen, Karhumäki on the Lake Onega shore).</summary>
[Collection(Nmf.Content.Tests.TimingCollection.Name)]
public class KarhumakiMapTests
{
    private static readonly Lazy<GridMap> Map = new(() =>
        TmxMapLoader.Load(Path.Combine(CoreContentTests.RepoRoot(), "content", "core", "maps", "karhumaki.tmx")));

    [Fact]
    public void Loads_1000x1000_WithSpawns()
    {
        var map = Map.Value;
        Assert.Equal(1000, map.Width);
        Assert.Equal(1000, map.Height);
        Assert.Contains("water", map.TerrainNames);
        Assert.Equal(7, map.Features.Points.Count(p => p.Type == SkirmishScenario.BluePointType)); // strike and support squads
        Assert.Equal(9, map.Features.Points.Count(p => p.Type == SkirmishScenario.RedPointType));  // the post and the reserve
        Assert.Single(map.Features.Paths, p => p.Type == SkirmishScenario.PatrolPathType);
    }

    [Fact]
    public void FallenTrees_AreLowCoverYouCanClimbOver()
    {
        var map = Map.Value;
        var logs = map.Features.Paths.Where(p => p.Type == "log").ToList();
        Assert.True(logs.Count > 100, $"only {logs.Count} fallen trees");
        foreach (var log in logs.Take(20))
        {
            var cell = map.CellAt(log.Points[0]);
            Assert.Equal(50, cell.LowCoverHeightCm); // low among the trees: cover only up to 50 cm
            Assert.True(cell.IsPassable);
            Assert.True(cell.LowCover > 150, $"cover {cell.LowCover}");
        }
    }

    [Fact]
    public void Water_IsImpassableAndSeeThrough_AndTheHillsAreReal()
    {
        var map = Map.Value;
        var water = map.TerrainNames.ToList().IndexOf("water");
        int waterCells = 0, maxHeight = 0;
        for (int y = 0; y < map.Height; y++)
            for (int x = 0; x < map.Width; x++)
            {
                var cell = map[new CellCoord(x, y)];
                maxHeight = Math.Max(maxHeight, cell.GroundHeightCm);
                if (cell.TerrainId != water) continue;
                waterCells++;
                Assert.False(cell.IsPassable);
                Assert.Equal(0, cell.ObstacleHeightCm);
            }
        Assert.True(waterCells > 1000, $"only {waterCells} lake cells");
        Assert.True(maxHeight > 5000, $"relief only {maxHeight} cm");
    }

    [Fact]
    public void SpawnsPassable_AndFinnsCanReachTheSoviets()
    {
        var map = Map.Value;
        var points = map.Features.Points;
        foreach (var p in points)
            Assert.True(map.CellAt(p.Position).IsPassable, $"{p.Name} stands in an impassable cell");
        var blue = points.First(p => p.Type == SkirmishScenario.BluePointType).Position;
        foreach (var red in points.Where(p => p.Type == SkirmishScenario.RedPointType))
            Assert.NotNull(Pathfinder.FindPath(map, blue, red.Position));
        foreach (var node in map.Features.Paths.Single(p => p.Type == SkirmishScenario.PatrolPathType).Points)
            Assert.True(map.CellAt(node).IsPassable);
    }

    [Fact]
    [Trait("Category", "Timing")]
    public void TwoMinuteAdvance_IsDeterministic_AndFast()
    {
        var root = CoreContentTests.RepoRoot();
        var weapons = WeaponLoader.LoadDirectory(Path.Combine(root, "content", "core", "weapons"));
        var grenades = GrenadeLoader.LoadDirectory(Path.Combine(root, "content", "core", "grenades"));
        var clock = System.Diagnostics.Stopwatch.StartNew();

        (ulong Hash, int Moved) Run()
        {
            var scenario = SkirmishScenario.Create(Map.Value, 1942, weapons, grenades);
            var sim = scenario.Sim;
            int moved = 0;
            var red = sim.Units.First(u => u.Side == Side.Red).Position;
            foreach (var unit in sim.Units.Where(u => u.Side == Side.Blue))
                sim.Submit(Side.Blue, new MoveOrder(unit.Id, red, MoveMode.Auto));
            for (int i = 0; i < 2400; i++)
            {
                scenario.Tick();
                moved += sim.Step().Count(e => e is UnitMoved);
            }
            return (StateHash.Compute(sim), moved);
        }

        var a = Run();
        Assert.Equal(a, Run());
        Assert.True(a.Moved > 0);
        clock.Stop();
        Assert.True(clock.ElapsedMilliseconds < Nmf.Content.Tests.TimingCollection.Budget(20_000), $"two 2-minute runs took {clock.ElapsedMilliseconds} ms");
    }

    [Fact]
    public void MapProperties_CarryTheAttribution()
    {
        var props = Map.Value.Features.Properties;
        Assert.Contains("OpenStreetMap", props["source"]);
        Assert.Contains("ODbL", props["source"]);
        Assert.Equal("62.880000", props["origin_lat"]);
    }

    [Fact]
    [Trait("Category", "Timing")]
    public void LongestOrders_AcrossTheMap_AreQuick()
    {
        var map = Map.Value;
        (Vec2 From, Vec2 To)[] trips =
        [
            (new(5_050, 50_050), new(94_050, 50_050)), (new(2_050, 98_050), new(90_050, 8_050)),
            (new(2_050, 2_050), new(97_050, 97_050)), (new(98_050, 60_050), new(3_050, 30_050)),
        ];
        trips = trips.Select(t => (Passable(map, t.From), Passable(map, t.To))).ToArray(); // a boulder may lie on the spot
        Pathfinder.FindPath(map, trips[0].From, trips[0].To); // warm up
        var clock = System.Diagnostics.Stopwatch.StartNew();
        foreach (var (from, to) in trips)
            Assert.NotNull(Pathfinder.FindPath(map, from, to));
        Assert.True(clock.ElapsedMilliseconds < Nmf.Content.Tests.TimingCollection.Budget(450), $"four cross-map orders took {clock.ElapsedMilliseconds} ms");
    }

    private static Vec2 Passable(GridMap map, Vec2 spot)
    {
        for (int r = 0; r < 10; r++)
            for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                {
                    var cell = new CellCoord(spot.ToCell().X + dx, spot.ToCell().Y + dy);
                    if (map.InBounds(cell) && map[cell].IsPassable)
                        return cell.CenterCm;
                }
        return spot;
    }

    [Fact]
    public void HasStartAndOutpostZones()
    {
        var zones = Map.Value.Features.Zones.ToDictionary(z => z.Name);
        var start = zones["start_zone"];
        foreach (var blue in Map.Value.Features.Points.Where(p => p.Type == SkirmishScenario.BluePointType))
            Assert.True(blue.Position.X >= start.Min.X && blue.Position.X < start.Max.X && blue.Position.Y >= start.Min.Y && blue.Position.Y < start.Max.Y);
        Assert.Equal(7000, zones["outpost"].Max.X - zones["outpost"].Min.X);
    }
}
