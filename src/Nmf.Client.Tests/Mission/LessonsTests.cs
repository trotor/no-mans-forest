using Nmf.Client.Mission;
using Nmf.Client.Saves;
using Nmf.Content.Tiled;
using Nmf.Content.Missions;
using Nmf.Content.Tactics;
using Nmf.Content.Weapons;
using Nmf.Sim.Core;
using Nmf.Sim.Mission;
using Nmf.Sim.Orders;
using Nmf.Sim.Units;
using Nmf.Sim.Vision;
using Nmf.Sim.World;

namespace Nmf.Client.Tests.Mission;

/// <summary>The guided first battle (spec 2026-12-26-first-battle-design), played with the shipped mission.</summary>
public class LessonsTests
{
    private static readonly string Content = Root();
    private static readonly MissionSpec Spec = MissionLoader.Load(Path.Combine(Content, "missions", "ensitaistelu"));
    private static readonly GridMap Map = TmxMapLoader.Load(Path.Combine(Content, "maps", Spec.Map + ".tmx"));

    private static string Root()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (Directory.Exists(Path.Combine(dir.FullName, "content", "core")))
                return Path.Combine(dir.FullName, "content", "core");
        throw new DirectoryNotFoundException("content/core");
    }

    private static GameSession Start(ulong seed)
    {
        var tactics = TacticLoader.LoadDirectory(Path.Combine(Content, "tactics"));
        var spec = MissionVariation.Roll(Spec, Map, seed);
        var scenario = MissionScenario.Create(Map, spec, WeaponLoader.LoadDirectory(Path.Combine(Content, "weapons")),
            GrenadeLoader.LoadDirectory(Path.Combine(Content, "grenades")), seed, tactics);
        return new GameSession(scenario, spec, "fi") { Tactics = tactics };
    }

    private static int Lesson(GameSession s) => Lessons.Current(s) is { } now ? Spec.Lessons.ToList().IndexOf(now) : -1;

    /// <summary>Plays on until it is so; the seconds it took.</summary>
    private static int Until(GameSession s, Func<bool> so, int seconds, string what)
    {
        for (int i = 0; i < seconds * 20; i++)
        {
            if (i % 10 == 0 && so())
                return i / 20;
            s.StepOnce();
            s.Queue.Update(s, s.TakeEvents());
        }
        Assert.Fail($"seed {s.Sim.Seed}: {what} did not come about in {seconds} s (tip {Lesson(s)}, out {Out(s)}, enemy out {s.Sim.Units.Count(u => u.Side == Side.Red && u.IsOutOfAction)})");
        return 0;
    }

    private static int Out(GameSession s) => s.OwnUnits.Count(u => u.IsOutOfAction);

    private static Unit? Seen(GameSession s) => s.Sim.Units.Where(u => u.Side == Side.Red && !u.IsOutOfAction && s.Knowledge.LevelOf(u.Id) == ContactLevel.Visible)
        .OrderBy(u => u.Id.Value).FirstOrDefault();

    /// <summary>What a player does who follows the tips and nothing else; the seconds it takes to win.</summary>
    private static int PlayAsTaught(GameSession s)
    {
        Assert.Equal(0, Lesson(s));
        s.SelectSquad(0);
        Assert.Equal(0, Lesson(s));
        s.SelectSquad(1);
        Assert.Equal(1, Lesson(s));
        Assert.Equal(Spec.Places["fire_base"], ObjectiveGuide.Next(s, Lessons.Current(s))!.Value.At);
        s.OrderMove(Spec.Lessons[1].At!.Value, MoveMode.Auto);
        Assert.Equal(2, Lesson(s));
        Until(s, () => Seen(s) is not null, 90, "seeing the enemy from the edge of the forest");
        Assert.Equal(3, Lesson(s));
        Assert.Contains(s.Sim.Units, u => u.Side == Side.Red && s.Knowledge.Get(u.Id)?.Position == Lessons.Place(s, Lessons.Current(s)));
        s.OrderFireAt(Seen(s)!.Id);
        Assert.Equal(4, Lesson(s));
        s.SelectSquad(0);
        Assert.Equal(5, Lesson(s));
        s.OrderMove(Spec.Lessons[5].At!.Value, MoveMode.Sneak);
        Until(s, () => Lesson(s) == 7 || s.Tracker!.Result is not null, 240, "getting to the flank");
        if (s.Sim.Units.FirstOrDefault(u => u.Side == Side.Red && !u.IsOutOfAction && s.Knowledge.LevelOf(u.Id) >= ContactLevel.LastKnown) is { } target)
        {
            s.OrderAttack(target.Id);
            Assert.True(Lesson(s) == 8 || s.LastPlanFailed, $"seed {s.Sim.Seed}: the attack was ordered, the tip is still {Lesson(s)}");
        }
        var leader = s.Sim.Units.First(u => u.Items.Any(i => i.Id == "soviet_orders"));
        for (int round = 0; round < 6 && !leader.IsOutOfAction; round++)
        {
            for (int i = 0; i < 60 * 20 && !leader.IsOutOfAction; i++)
                s.StepOnce();
            if (!leader.IsOutOfAction && s.Knowledge.LevelOf(leader.Id) >= ContactLevel.LastKnown)
                s.OrderAttack(leader.Id);
        }
        Assert.True(leader.IsOutOfAction, $"seed {s.Sim.Seed}: the leader still stands");
        for (int round = 0; round < 4 && s.Tracker!.Result is null; round++) // the man sent may be hit on the way: then another
        {
            Assert.True(s.OrderLoot(leader));
            for (int i = 0; i < 60 * 20 && s.Tracker!.Result is null; i++)
                s.StepOnce();
        }
        Assert.NotNull(s.Tracker!.Result);
        Assert.Null(Lessons.Current(s));
        return (int)s.GameTime.TotalSeconds;
    }

    [Fact]
    public void Doing_as_told_wins_in_some_minutes_with_few_losses()
    {
        var lines = new List<string>();
        int most = 0, longest = 0;
        for (ulong seed = 1; seed <= 6; seed++)
        {
            var s = Start(seed);
            int seconds = PlayAsTaught(s);
            Assert.True(s.Tracker!.Result, $"seed {seed} was lost");
            lines.Add($"seed {seed}: {seconds} s, out {Out(s)}/7");
            (most, longest) = (Math.Max(most, Out(s)), Math.Max(longest, seconds));
        }
        Assert.True(most <= 2 && longest <= 480, string.Join("\n", lines));
    }

    [Theory]
    [InlineData(MoveMode.Auto)]
    [InlineData(MoveMode.Run)]
    public void Going_straight_at_them_does_not_lose_the_platoon(MoveMode mode)
    {
        var lines = new List<string>();
        for (ulong seed = 1; seed <= 6; seed++)
        {
            var s = Start(seed);
            s.OrderMove(Spec.Places["cabin"], mode);
            for (int i = 0; i < 180 * 20 && s.Tracker!.Result is null; i++)
                s.StepOnce();
            lines.Add($"seed {seed}: out {Out(s)}/7");
        }
        Assert.True(lines.All(l => int.Parse(l.Split("out ")[1][..1]) <= 3), string.Join("\n", lines));
    }

    [Fact]
    public void It_is_the_same_battle_every_time()
    {
        var one = Start(1);
        var other = Start(2);
        Assert.Equal(one.Sim.Units.Select(u => (u.Name, u.Position, u.Nerve)), other.Sim.Units.Select(u => (u.Name, u.Position, u.Nerve)));
    }

    [Fact]
    public void Going_ones_own_way_passes_the_tips_by()
    {
        var s = Start(1);
        s.SelectSquad(0);
        s.OrderMove(Spec.Places["flank"], MoveMode.Sneak); // the strike squad first: the support squad's tips are behind
        Assert.Equal(6, Lesson(s));
    }

    [Fact]
    public void An_attack_by_everybody_counts_for_the_strike_squad()
    {
        var s = Start(1);
        s.SelectSquad(1);
        s.OrderMove(Spec.Places["fire_base"], MoveMode.Auto);
        Until(s, () => Seen(s) is not null, 90, "seeing the enemy");
        s.OrderAttack(Seen(s)!.Id);
        Assert.Equal(4, Lesson(s)); // the support squad's own attack is fire enough, but not the strike squad's attack
        s.Selection.Clear(); // nobody picked: everybody
        s.OrderAttack(Seen(s)!.Id); // goes in the name of the fire team's first man
        Assert.False(s.LastPlanFailed);
        Assert.Equal(8, Lesson(s));
    }

    [Fact]
    public void With_the_enemy_seen_to_fall_no_tip_asks_to_fire_or_attack()
    {
        var s = Start(1);
        s.SelectSquad(1);
        s.OrderMove(Spec.Places["fire_base"], MoveMode.Auto);
        Until(s, () => s.Sim.Units.Count(u => u.Side == Side.Red && s.Knowledge.LevelOf(u.Id) >= ContactLevel.LastKnown) == 2, 200, "seeing both");
        Assert.Equal(3, Lesson(s));
        foreach (var red in s.Sim.Units.Where(u => u.Side == Side.Red).OrderBy(u => u.IsLeader))
        {
            red.Wound = Nmf.Sim.Combat.WoundLevel.Dead;
            Assert.Equal(red.IsLeader ? 8 : 3, Lesson(s)); // the leader as well: search him
        }
    }

    [Fact]
    public void Only_the_first_battle_gives_tips_and_a_save_comes_back_to_the_same_one()
    {
        Assert.Empty(MissionLoader.Load(Path.Combine(Content, "missions", "iskuosasto")).Lessons);
        var s = Start(1);
        s.SelectSquad(1);
        s.OrderMove(Spec.Lessons[1].At!.Value, MoveMode.Auto);
        for (int i = 0; i < 100; i++)
            s.StepOnce();
        var again = Start(1);
        Assert.True(SavedGame.FromJson(SavedGame.Of(s, new DateTime(2026, 12, 26)).ToJson())!.Resume(again));
        Assert.Equal(2, Lesson(s));
        Assert.Equal(Lesson(s), Lesson(again));
    }

    [Fact]
    public void Every_tip_is_short_and_in_both_languages()
    {
        foreach (var lesson in Spec.Lessons)
            foreach (var text in new[] { lesson.Touch, lesson.Mouse })
            {
                Assert.False(string.IsNullOrWhiteSpace(text.Fi));
                Assert.InRange(text.En.Length, 10, 90);
                Assert.InRange(text.Fi!.Length, 10, 90);
            }
    }
}
