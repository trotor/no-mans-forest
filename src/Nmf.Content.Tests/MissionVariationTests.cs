using Nmf.Content.Missions;
using Nmf.Content.Tiled;
using Nmf.Sim.Core;
using Nmf.Sim.Mission;
using Nmf.Sim.World;

namespace Nmf.Content.Tests;

/// <summary>Spec 2026-12-24-variation-design: every game of a mission is a little different, the same seed the same.</summary>
public class MissionVariationTests
{
    private static readonly string Content = Path.Combine(CoreContentTests.RepoRoot(), "content", "core");
    private static readonly (MissionSpec Spec, GridMap Map) Iskuosasto = Load("iskuosasto"), Hylky = Load("hylky");

    private static (MissionSpec, GridMap) Load(string id)
    {
        var spec = MissionLoader.Load(Path.Combine(Content, "missions", id));
        return (spec, TmxMapLoader.Load(Path.Combine(Content, "maps", spec.Map + ".tmx")));
    }

    private static List<MissionSpec> Rolls((MissionSpec Spec, GridMap Map) m, int count = 40) =>
        Enumerable.Range(1, count).Select(s => MissionVariation.Roll(m.Spec, m.Map, (ulong)s)).ToList();

    private static string Setup(MissionSpec s) => string.Join(";", s.Enemy.Select(e => $"{e.Name}@{e.At} {e.Nerve}/{e.Marksmanship}/{e.Experience}/{e.Morale}"))
        + string.Join(";", s.Places) + string.Join(";", s.Events.Select(e => e.When.AfterTicks));

    [Fact]
    public void TheSameSeed_IsTheSameMission_OtherSeedsOthers()
    {
        foreach (var m in new[] { Iskuosasto, Hylky })
        {
            Assert.Equal(Setup(MissionVariation.Roll(m.Spec, m.Map, 7)), Setup(MissionVariation.Roll(m.Spec, m.Map, 7)));
            Assert.True(Rolls(m).Select(Setup).Distinct().Count() >= 39);
        }
    }

    [Fact]
    public void ThePlayersMen_AreLeftAlone()
    {
        foreach (var roll in Rolls(Iskuosasto))
            Assert.Equal(Iskuosasto.Spec.Player, roll.Player);
    }

    [Fact]
    public void AMissionWithoutVariation_IsUnchanged()
    {
        var plain = Iskuosasto.Spec with { Variation = null };
        Assert.Same(plain, MissionVariation.Roll(plain, Iskuosasto.Map, 3));
    }

    [Fact]
    public void ThePost_SitsInItsFoxholes_DifferentlyEachTime()
    {
        var holes = Iskuosasto.Map.Features.Points.Where(p => p.Type == "foxhole").Select(p => p.Position.ToCell()).ToHashSet();
        var rolls = Rolls(Iskuosasto);
        foreach (var roll in rolls)
            Assert.All(roll.Enemy.Where(e => e.Squad == "post"), e => Assert.Contains(new CellCoord(e.At!.Value.X, e.At.Value.Y), holes));
        Assert.True(rolls.Select(r => r.Enemy.First(e => e.Leader).At).Distinct().Count() >= 5, "the leader always sits in the same few holes");
    }

    [Fact]
    public void Strength_Varies_ButLeadersAndTheOrdersAreAlwaysThere()
    {
        var rolls = Rolls(Iskuosasto);
        var reserve = rolls.Select(r => r.Enemy.Count(e => e.Squad == "reserve")).Distinct().ToList();
        Assert.True(reserve.Count > 1);
        foreach (var roll in rolls.Concat(Rolls(Hylky)))
        {
            Assert.Equal(roll.Squads!.Keys.Count(k => roll.Enemy.Any(e => e.Squad == k)), roll.Enemy.Count(e => e.Leader));
            Assert.Equal(roll.Id == "iskuosasto" ? 1 : 0, roll.Enemy.Count(e => e.Items!.Contains("soviet_orders")));
        }
    }

    [Fact]
    public void Everyone_StandsOnHisOwnPassableCell_WithAWayToTheOthers()
    {
        foreach (var m in new[] { Iskuosasto, Hylky })
        {
            var reach = Pathfinder.ReachableFrom(m.Map, new CellCoord(m.Spec == Hylky.Spec ? 470 : 252, m.Spec == Hylky.Spec ? 935 : 821).CenterCm);
            foreach (var roll in Rolls(m))
            {
                var cells = roll.Enemy.Select(e => new CellCoord(e.At!.Value.X, e.At.Value.Y)).ToList();
                Assert.Equal(cells.Count, cells.Distinct().Count());
                Assert.All(cells, c => Assert.True(m.Map.InBounds(c) && m.Map[c].IsPassable));
                Assert.All(cells, c => Assert.True(reach(c.CenterCm), $"{c} cannot be reached from the start"));
            }
        }
    }

    [Fact]
    public void TheWreck_ThePlaneAndThePilot_MoveTogether_InsideTheSearchArea()
    {
        var rolls = Rolls(Hylky);
        var area = Hylky.Spec.MissionZones.Single(z => z.Name == "wreck_area");
        var offset = At(Hylky.Spec) - Hylky.Spec.Places["wreck"];
        foreach (var roll in rolls)
        {
            var wreck = roll.Places["wreck"];
            Assert.InRange(wreck.X, area.Min.X, area.Max.X);
            Assert.InRange(wreck.Y, area.Min.Y, area.Max.Y);
            Assert.Equal(wreck, roll.Props.Single(p => p.Kind == "plane_wreck").At);
            Assert.True((At(roll) - wreck - offset).Length <= 300, "the pilot is not by his plane");
        }
        Assert.True(rolls.Select(r => r.Places["wreck"]).Distinct().Count() >= 4);

        static Vec2 At(MissionSpec s) => s.Player.Where(p => p.Stranded).Select(p => new CellCoord(p.At!.Value.X, p.At.Value.Y).CenterCm).Single();
    }

    [Fact]
    public void TheSearchParty_SetsOutAtDifferentTimes()
    {
        var times = Rolls(Hylky).Select(r => r.Events.Single(e => e.Id == "hunt").When.AfterTicks!.Value / 20).ToList();
        Assert.True(times.Distinct().Count() > 10);
        Assert.All(times, t => Assert.InRange(t, 30, 110));
    }

    [Fact]
    public void Skills_StayInRange()
    {
        foreach (var e in Rolls(Iskuosasto).Concat(Rolls(Hylky)).SelectMany(r => r.Enemy))
        {
            Assert.InRange(e.Nerve, 0, 100);
            Assert.InRange(e.Marksmanship, 0, 100);
            Assert.InRange(e.Experience, 0, 100);
            Assert.InRange(e.Morale!.Value, 0, 1000);
        }
    }

    [Theory]
    [InlineData("variation: { squads: { nobody: { scatter_m: 3 } } }", "nobody")]
    [InlineData("variation: { foxholes: nobody }", "nobody")]
    [InlineData("variation: { places: { nowhere: [[1, 1]] } }", "nowhere")]
    [InlineData("variation: { delays: { never: [1, 2] } }", "never")]
    [InlineData("variation: { skills: 90 }", "skills")]
    [InlineData("variation: { fog: 101 }", "fog")]
    [InlineData("variation: { ground: { min: [0, 0], max: [50, 50], kinds: { volcano: 3 } } }", "volcano")]
    [InlineData("variation: { surprises: { pick: [1, 2], of: [{ id: a, spots: [[5, 5]], cache: { magazines: 1 } }] } }", "pick")]
    [InlineData("variation: { surprises: { pick: [0, 1], of: [{ id: a, spots: [[5, 5]] }] } }", "men, props or a cache")]
    [InlineData("variation: { surprises: { pick: [0, 1], of: [{ id: a, spots: [[5, 5]], cache: { marks: nobody } }] } }", "nobody")]
    [InlineData("variation: { squads: { post: { men: [4, 2] } } }", "men")]
    public void AMistake_IsNamed(string yaml, string expected)
    {
        string dir = Directory.CreateTempSubdirectory("nmf-variation").FullName;
        try
        {
            string source = Path.Combine(Content, "missions", "iskuosasto");
            foreach (var file in Directory.GetFiles(source))
                File.Copy(file, Path.Combine(dir, Path.GetFileName(file)));
            var lines = File.ReadAllLines(Path.Combine(source, "mission.yaml")).ToList();
            int at = lines.FindIndex(l => l.StartsWith("variation:", StringComparison.Ordinal));
            if (at >= 0)
                lines.RemoveRange(at, lines.Skip(at + 1).TakeWhile(l => l.StartsWith(' ')).Count() + 1);
            lines.Add(yaml);
            File.WriteAllLines(Path.Combine(dir, "mission.yaml"), lines);
            Assert.Contains(expected, Assert.Throws<ContentLoadException>(() => MissionLoader.Load(dir)).Message);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }
}
