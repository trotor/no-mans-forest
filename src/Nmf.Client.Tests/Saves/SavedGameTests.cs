using System.Text.Json;
using Nmf.Client.Saves;
using Nmf.Content.Missions;
using Nmf.Content.Tactics;
using Nmf.Content.Tiled;
using Nmf.Content.Weapons;
using Nmf.Sim.Combat;
using Nmf.Sim.Core;
using Nmf.Sim.Mission;
using Nmf.Sim.Orders;
using Nmf.Sim.Tactics;
using Nmf.Sim.Units;
using Nmf.Sim.World;

namespace Nmf.Client.Tests.Saves;

/// <summary>Spec 2026-12-24-save-design: a mission left half-way goes on exactly where it was.</summary>
public class SavedGameTests
{
    private static readonly string Content = FindContent();
    private static readonly Dictionary<string, GridMap> Maps = [];

    private static string FindContent()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (Directory.Exists(Path.Combine(dir.FullName, "content", "core")))
                return Path.Combine(dir.FullName, "content", "core");
        throw new DirectoryNotFoundException("content/core");
    }

    private static GameSession Session(string id = "hylky", ulong seed = 5)
    {
        var written = MissionLoader.Load(Path.Combine(Content, "missions", id));
        GridMap map;
        lock (Maps)
            if (!Maps.TryGetValue(written.Map, out map!))
                Maps[written.Map] = map = TmxMapLoader.Load(Path.Combine(Content, "maps", written.Map + ".tmx"));
        var spec = MissionVariation.Roll(written, map, seed);
        var tactics = TacticLoader.LoadDirectory(Path.Combine(Content, "tactics"));
        var scenario = MissionScenario.Create(map, spec, WeaponLoader.LoadDirectory(Path.Combine(Content, "weapons")),
            GrenadeLoader.LoadDirectory(Path.Combine(Content, "grenades")), seed, tactics);
        return new GameSession(scenario, spec, "fi") { Tactics = tactics };
    }

    private static void Run(GameSession s, int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            s.StepOnce();
            s.Queue.Update(s, s.TakeEvents());
        }
    }

    private static SavedGame RoundTrip(GameSession s) => SavedGame.FromJson(SavedGame.Of(s, new DateTime(2026, 12, 24)).ToJson())!;

    [Fact]
    public void EveryKindOfOrder_SurvivesTheFile()
    {
        var man = new UnitId(3);
        var at = new Vec2(1250, 3350);
        var plan = new TacticPlan("fire_and_movement", new UnitId(9), at, [new UnitId(9)], [new FirePosition(man, at)], [new UnitId(4)],
            [new FirePosition(new UnitId(4), at)], [at, new Vec2(1, 2)], true, 42, new PlanReason(70, -1, true), [at], [true, false],
            new PlanTeams([man], true));
        var tactic = new TacticDef("fire_and_movement", "Fire", "Tuli", 3_500, 10_000, new TacticManeuver(60, 2_500, 4_500), new TacticAssault(250, 400, 1_200), 30, 200);
        Order[] orders =
        [
            new MoveOrder(man, at, MoveMode.Sneak, new UnitId(4)), new StopOrder(man), new SetStanceOrder(man, Stance.Prone), new FireAtOrder(man, new UnitId(9)),
            new AreaFireOrder(man, at), new SetFirePolicyOrder(man, FirePolicy.HoldFire), new AssaultOrder(man, new UnitId(9)), new LootOrder(man, new UnitId(9)),
            new CarryOrder(man, new UnitId(4)), new FireMissionOrder(man, at, 3), new AlertOrder(man, Alertness.Alerted), new CutLineOrder(man, "hq", at),
            new FirstAidOrder(man, new UnitId(4)), new DropOrder(man), new PlannedAttackOrder(man, plan, tactic, true),
        ];
        // A kind of order added later must be added here too: a save must be able to hold it.
        Assert.Equal(typeof(Order).Assembly.GetTypes().Where(t => t.IsSubclassOf(typeof(Order))).Select(t => t.Name).Order(), orders.Select(o => o.GetType().Name).Order());
        foreach (var order in orders)
        {
            string json = JsonSerializer.Serialize(new LoggedOrder(12, Side.Blue, order), SavedGame.Json);
            var back = JsonSerializer.Deserialize<LoggedOrder>(json, SavedGame.Json)!;
            Assert.Equal(order.GetType(), back.Order.GetType());
            Assert.Equal(json, JsonSerializer.Serialize(back, SavedGame.Json));
        }
        var attack = (PlannedAttackOrder)JsonSerializer.Deserialize<LoggedOrder>(JsonSerializer.Serialize(new LoggedOrder(1, Side.Blue, orders[^1]), SavedGame.Json), SavedGame.Json)!.Order;
        Assert.Equal(at, attack.Plan.Route[0]);
        Assert.Equal(-1, attack.Plan.Reason.Side);
        Assert.Equal(60, attack.Tactic.Maneuver!.FlankDeg);
    }

    [Theory]
    [InlineData("hylky", 5, 8_000)]
    [InlineData("hylky", 6, 8_000)]
    [InlineData("iskuosasto", 8, 3_000)]
    [InlineData("vastaisku", 2, 5_000)]
    [InlineData("latu", 1, 7_000)]
    [InlineData("iskuosasto", 6, 3_000)]
    [InlineData("iskuosasto", 7, 3_000)]
    public void AMissionGoesOn_AsIfItHadNeverStopped(string id, ulong seed, int ticks)
    {
        var played = Session(id, seed);
        var wreck = id switch { "hylky" => new Vec2(89_050, 60_050), "latu" => new Vec2(53_650, 49_050), _ => new Vec2(46_550, 54_950) };
        played.OrderMove(wreck, MoveMode.Run);
        Run(played, 2_000);
        played.OrderMove(wreck + new Vec2(500, 300), MoveMode.Auto);
        Run(played, ticks - 2_000);
        Assert.True(SavedGame.CanSave(played), $"the mission ended ({played.Tracker!.Result}) before the save: nothing tested");
        Assert.Contains(played.Sim.Units, u => u.Wound > WoundLevel.None && !u.Stranded || id == "hylky"); // the fight is on

        var resumed = Session(id, seed);
        Assert.True(RoundTrip(played).Resume(resumed));
        Assert.Equal(StateHash.Compute(played.Sim), StateHash.Compute(resumed.Sim));
        Assert.Equal(played.Sim.OrderLog.Count, resumed.Sim.OrderLog.Count); // the enemy's own orders not doubled
        Assert.Equal(played.Fog.Visible, resumed.Fog.Visible);
        Assert.Equal(played.Messages.Count, resumed.Messages.Count);
        Assert.Equal(played.Tracker!.DoneCount, resumed.Tracker!.DoneCount);
        Assert.Empty(resumed.TakeEvents()); // nothing of the past is told or heard again
        Assert.True(resumed.Clock.Paused);

        foreach (var s in new[] { played, resumed })
        {
            s.OrderMove(s.OwnUnits.First().Position + new Vec2(3_000, 0), MoveMode.Walk);
            Run(s, 600);
        }
        Assert.Equal(StateHash.Compute(played.Sim), StateHash.Compute(resumed.Sim));
    }

    [Fact]
    public void SavedTwice_ItStillGoesOnTheSame()
    {
        var played = Session();
        played.OrderMove(new Vec2(60_050, 80_050), MoveMode.Walk);
        Run(played, 400);
        var once = Session();
        Assert.True(RoundTrip(played).Resume(once));
        foreach (var s in new[] { played, once })
        {
            s.OrderStance(Stance.Crouching);
            Run(s, 200);
        }
        var twice = Session();
        Assert.True(RoundTrip(once).Resume(twice));
        Assert.Equal(StateHash.Compute(played.Sim), StateHash.Compute(twice.Sim));
    }

    [Fact]
    public void AnOrderJustGiven_IsNotLost()
    {
        var played = Session();
        Run(played, 50);
        played.OrderMove(new Vec2(60_050, 80_050), MoveMode.Walk); // paused: not carried out yet
        var resumed = Session();
        Assert.True(RoundTrip(played).Resume(resumed));
        Assert.Equal(played.Sim.PendingOrders, resumed.Sim.PendingOrders);
        Run(played, 100);
        Run(resumed, 100);
        Assert.Equal(StateHash.Compute(played.Sim), StateHash.Compute(resumed.Sim));
    }

    [Fact]
    public void TheQueueTheSelectionAndTheSpeed_AreKept()
    {
        var played = Session();
        var two = played.CardUnits.Take(2).Select(u => u.Id).ToList();
        foreach (var id in two)
            played.Selection.Add(id);
        var here = played.CardUnits.First().Position;
        played.Queue.Add(played, two, new QueuedOrder(QueuedKind.Move, here + new Vec2(1_500, 0), Mode: MoveMode.Walk));
        played.Queue.Add(played, two, new QueuedOrder(QueuedKind.Move, here + new Vec2(1_500, -2_500), Mode: MoveMode.Walk));
        played.SetSpeed(4);
        Run(played, 40);

        var resumed = Session();
        Assert.True(RoundTrip(played).Resume(resumed));
        Assert.Equal(two, resumed.Selection.Ids);
        Assert.Equal(4, resumed.Clock.TimeScale);
        var group = Assert.Single(resumed.Queue.Groups);
        Assert.Equal(two, group.Men);
        Assert.Equal(2, group.Items.Count);
        Run(played, 1_500);
        Run(resumed, 1_500);
        Assert.Empty(resumed.Queue.Groups); // both legs done
        Assert.Equal(StateHash.Compute(played.Sim), StateHash.Compute(resumed.Sim));
    }

    [Fact]
    public void AChangedGame_IsNotResumedWrong()
    {
        var played = Session();
        Run(played, 200);
        Assert.False(RoundTrip(played).Resume(Session(seed: 6)));
        Assert.False((RoundTrip(played) with { Hash = "0" }).Resume(Session()));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("{}")]
    [InlineData("{\"Format\":99,\"Mission\":\"hylky\",\"Hash\":\"1\",\"Orders\":[]}")]
    [InlineData("null")]
    public void ABrokenOrForeignFile_IsNoSave(string json) => Assert.Null(SavedGame.FromJson(json));

    [Fact]
    public void GoingOn_TellsHowFarItIs_AndKeepsTheSpeed()
    {
        var played = Session();
        played.SetSpeed(4);
        played.Clock.Paused = true; // saved with a paper open
        Run(played, 60);
        var told = new List<long>();
        var fresh = Session();
        Assert.True(RoundTrip(played).Resume(fresh, told.Add));
        Assert.Equal(Enumerable.Range(1, 60).Select(i => (long)i), told);
        Assert.Equal(4, fresh.Clock.TimeScale);
        Assert.True(fresh.Clock.Paused); // the player lets it go on
    }

    [Fact]
    public void ACampaignSave_NeedsTheSamePlatoon()
    {
        var played = Session();
        Run(played, 20);
        var save = SavedGame.Of(played, DateTime.Now) with { Campaign = "jatkosota", CampaignState = "{\"Chapter\":1}" };
        Assert.True(save.FitsCampaign("{\"Chapter\":1}"));
        Assert.False(save.FitsCampaign("{\"Chapter\":2}"));
        Assert.True((save with { Campaign = null, CampaignState = null }).FitsCampaign(null));
    }

    [Fact]
    public void AMissionThatIsOver_CannotBeSaved()
    {
        var s = Session();
        Assert.True(SavedGame.CanSave(s));
        s.Tracker!.End(false, s.Sim.Tick);
        Run(s, 1);
        Assert.False(SavedGame.CanSave(s));
    }

    [Fact]
    public void TheMenuButton_SaysWhichMissionAndHowFar()
    {
        var s = Session();
        Run(s, 20 * 65);
        var save = SavedGame.Of(s, new DateTime(2026, 12, 24, 18, 5, 0));
        Assert.Equal("Jatka tallennettua: Hylky\nTilanne 1:05 · tallennettu 24.12. klo 18.05", save.MenuText(s.Mission!.Title, "fi"));
        Assert.Equal("Resume the saved game: The Wreck\nAt 1:05 · saved 24 Dec 18:05", save.MenuText(s.Mission!.Title, "en"));
    }
}
