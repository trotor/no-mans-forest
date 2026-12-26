using Nmf.Content.Missions;
using Nmf.Content.Tiled;
using Nmf.Content.Weapons;
using Nmf.Sim.Core;
using Nmf.Sim.Mission;
using Nmf.Sim.World;

namespace Nmf.Content.Tests;

/// <summary>Spec 2026-12-26-surprises-design on the shipped missions: every game is one that can be played.</summary>
public class SurprisesTests
{
    private static readonly string Content = Path.Combine(CoreContentTests.RepoRoot(), "content", "core");

    [Theory]
    [InlineData("iskuosasto")]
    [InlineData("vastaisku")]
    [InlineData("latu")]
    [InlineData("hylky")]
    public void Something_else_is_met_on_the_way_each_time(string id)
    {
        var written = MissionLoader.Load(Path.Combine(Content, "missions", id));
        var map = TmxMapLoader.Load(Path.Combine(Content, "maps", written.Map + ".tmx"));
        var weapons = WeaponLoader.LoadDirectory(Path.Combine(Content, "weapons"));
        var grenades = GrenadeLoader.LoadDirectory(Path.Combine(Content, "grenades"));
        var reach = Pathfinder.ReachableFrom(map, new CellCoord(written.Player[0].At!.Value.X, written.Player[0].At!.Value.Y).CenterCm);
        var rolls = Enumerable.Range(1, 40).Select(s => MissionVariation.Roll(written, map, (ulong)s)).ToList();
        string Of(MissionSpec s) => string.Join(";", s.Caches.Select(c => (c.Id, c.At))) + string.Join(";", s.Props) + s.Fog;
        Assert.Equal(Of(rolls[6]), Of(MissionVariation.Roll(written, map, 7)));
        Assert.Equal(40, rolls.Select(Of).Distinct().Count());
        foreach (var one in written.Variation!.Surprises!.Of.Where(o => o.Cache is not null))
        {
            var found = rolls.SelectMany(r => r.Caches).Where(c => c.Id == one.Id).ToList();
            Assert.InRange(found.Count, 5, 39); // now and then, not always
            Assert.True(found.Select(c => c.At).Distinct().Count() >= Math.Min(3, one.Spots.Count));
            Assert.All(found, c => Assert.True(reach(c.At)));
            Assert.All(found, c => Assert.Equal(one.Known, c.Area is not null));
            Assert.All(found.Where(c => c.Area is not null), c =>
                Assert.True(c.At.X > c.Area!.Min.X && c.At.X < c.Area.Max.X && c.At.Y > c.Area.Min.Y && c.At.Y < c.Area.Max.Y));
        }
        Assert.InRange(rolls.Count(r => r.Fog), 1, 20);
        int road = map.TerrainNames.ToList().IndexOf("road");
        foreach (var roll in rolls)
        {
            Assert.InRange(roll.Props.Count(p => p.Kind is "windfall" or "boulders" or "crater"), 10, 60);
            Assert.All(roll.Props.Where(p => p.Kind is "windfall" or "boulders" or "crater"), p => Assert.NotEqual(road, map.CellAt(p.At).TerrainId));
            var told = roll.Events.Where(e => e.Id.StartsWith("surprise_", StringComparison.Ordinal)).Select(e => e.When.AfterTicks!.Value).ToList();
            Assert.All(told.Zip(told.Skip(1)), two => Assert.True(two.Second - two.First >= 8 * 20, "one message would hide the other"));
            Assert.Equal(roll.Enemy.Count, roll.Enemy.Select(e => e.Name).Distinct().Count());
        }
        foreach (var roll in rolls.Take(8))
            Assert.Equal(roll.Caches.Count, MissionScenario.Create(map, roll, weapons, grenades, 1).Sim.Caches.Count);
    }

    [Fact]
    public void The_guided_battle_is_always_the_same() =>
        Assert.Null(MissionLoader.Load(Path.Combine(Content, "missions", "ensitaistelu")).Variation);
}
