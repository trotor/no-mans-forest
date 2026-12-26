using Nmf.Client.Touch;
using Nmf.Sim.Combat;
using Nmf.Sim.Core;
using Nmf.Sim.Scenarios;
using Nmf.Sim.Tactics;
using Nmf.Sim.Units;
using Nmf.Sim.Vision;
using Nmf.Sim.World;

namespace Nmf.Client.Tests.Touch;

/// <summary>Spec 2026-12-26-touch-modes-design: a mode is chosen once, and then one tap is one order.</summary>
public class TouchModeTests
{
    private const int Reach = GameSession.ClickRadiusCm;
    private static readonly Vec2 Ground = new(10_050, 15_050);

    private static (GameSession Session, Unit Red) Field(ContactLevel level = ContactLevel.Visible, bool preview = true)
    {
        var points = Enumerable.Range(0, 6).Select(i => new MapPoint($"b{i}", "blue", new Vec2(9050 + i * 300, 18_050)))
            .Append(new MapPoint("r1", "red", new Vec2(10_050, 6_050))).ToList();
        var session = new GameSession(SkirmishScenario.Create(new GridMap(200, 200, ["none"], new MapFeatures([], points, [])), 1))
        {
            Tactics = [new TacticDef("fire_and_movement", "Fire and movement", "Tuli ja liike", 3_500, 10_000, new TacticManeuver(60, 2_500, 4_500), new TacticAssault(250, 400, 1_200), 30, 200)],
            PreviewAttacks = preview,
        };
        var red = session.Sim.Units.Single(u => u.Side == Side.Red);
        var contact = session.Sim.Knowledge(Side.Blue).GetOrAdd(red.Id);
        contact.Level = level;
        contact.Position = red.Position;
        return (session, red);
    }

    private static MenuSlot? Tap(GameSession session, Vec2 at, TouchMode mode, bool queue = false) =>
        TouchMenu.For(session, at, Reach, queue) is { } menu ? TouchModes.Order(menu, mode)?.Item.Slot : null;

    [Theory]
    [InlineData(TouchMode.Go, MenuSlot.Go)]
    [InlineData(TouchMode.Sneak, MenuSlot.Sneak)]
    [InlineData(TouchMode.Run, MenuSlot.Run)]
    [InlineData(TouchMode.Fire, MenuSlot.AreaFire)]
    [InlineData(TouchMode.Attack, MenuSlot.AttackForward)]
    public void On_the_ground_a_tap_does_what_the_mode_says_now_and_to_the_queue(TouchMode mode, MenuSlot order)
    {
        var (s, _) = Field();
        Assert.Equal(order, Tap(s, Ground, mode));
        Assert.Equal(order, Tap(s, Ground, mode, queue: true));
    }

    [Fact]
    public void An_enemy_is_shot_at_or_attacked_and_never_walked_up_to()
    {
        var (s, red) = Field();
        foreach (var mode in new[] { TouchMode.Go, TouchMode.Sneak, TouchMode.Run, TouchMode.Fire })
            Assert.Equal(MenuSlot.Fire, Tap(s, red.Position, mode));
        Assert.Equal(MenuSlot.PlanAttack, Tap(s, red.Position, TouchMode.Attack));
        Assert.Equal(MenuSlot.AttackBest, Tap(s, red.Position, TouchMode.Attack, queue: true)); // a plan cannot wait in a queue
    }

    [Fact]
    public void With_the_plan_turned_off_the_attack_starts_at_once()
    {
        var (s, red) = Field(preview: false);
        Assert.Equal(MenuSlot.AttackBest, Tap(s, red.Position, TouchMode.Attack));
    }

    [Fact]
    public void A_place_where_one_was_last_seen_gets_area_fire()
    {
        var (s, red) = Field(ContactLevel.LastKnown);
        Assert.Equal(MenuSlot.AreaFire, Tap(s, red.Position, TouchMode.Go));
        Assert.Equal(MenuSlot.PlanAttack, Tap(s, red.Position, TouchMode.Attack));
    }

    [Fact]
    public void The_fallen_are_searched_whatever_the_mode()
    {
        var (s, red) = Field();
        red.Wound = WoundLevel.Dead;
        foreach (var mode in TouchModes.All)
            Assert.Equal(MenuSlot.Search, Tap(s, red.Position, mode));
    }

    [Fact]
    public void One_of_ours_gets_no_order_by_a_tap()
    {
        var (s, _) = Field();
        var man = s.OwnUnits.First();
        foreach (var mode in TouchModes.All)
            Assert.Null(Tap(s, man.Position, mode));
        Assert.Equal(man.Squad, TouchMenu.SquadTap(s, man.Position, Reach));
    }

    [Fact]
    public void Each_has_a_name_of_its_own_in_both_languages()
    {
        foreach (string language in new[] { "en", "fi" })
            Assert.Equal(TouchModes.All.Count, TouchModes.All.Select(m => TouchModes.Name(m, language)).Distinct().Count());
    }
}
