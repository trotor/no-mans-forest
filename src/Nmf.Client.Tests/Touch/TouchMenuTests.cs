using Nmf.Client.Touch;
using Nmf.Sim.Combat;
using Nmf.Sim.Core;
using Nmf.Sim.Scenarios;
using Nmf.Sim.Tactics;
using Nmf.Sim.Units;
using Nmf.Sim.Vision;
using Nmf.Sim.World;

namespace Nmf.Client.Tests.Touch;

/// <summary>Spec 2026-12-25-touch-ui-tips-design §6: the order buttons, row by row, and that they are the menu's own orders.</summary>
public class TouchMenuTests
{
    private const int Reach = GameSession.ClickRadiusCm;
    private static readonly Vec2 Ground = new(10_050, 15_050);
    private static readonly TacticDef FireAndMovement = new("fire_and_movement", "Fire and movement", "Tuli ja liike", 3_500, 10_000,
        new TacticManeuver(60, 2_500, 4_500), new TacticAssault(250, 400, 1_200), 30, 200);
    private static readonly TacticDef LongFire = new("long_fire", "Long fire", "Pitkä tuli", 5_000, 15_000, null, null, 30, 200);

    private static (GameSession Session, Unit Red) Field(ContactLevel level = ContactLevel.Visible)
    {
        var points = Enumerable.Range(0, 6).Select(i => new MapPoint($"b{i}", "blue", new Vec2(9050 + i * 300, 18_050)))
            .Append(new MapPoint("r1", "red", new Vec2(10_050, 6_050))).ToList();
        var session = new GameSession(SkirmishScenario.Create(new GridMap(200, 200, ["none"], new MapFeatures([], points, [])), 1))
        {
            Tactics = [FireAndMovement, LongFire], PreviewAttacks = true,
        };
        var red = session.Sim.Units.Single(u => u.Side == Side.Red);
        var contact = session.Sim.Knowledge(Side.Blue).GetOrAdd(red.Id);
        contact.Level = level;
        contact.Position = red.Position;
        return (session, red);
    }

    private static List<string> Texts(IEnumerable<TouchButton> buttons) => buttons.Select(b => b.Text).ToList();

    [Theory]
    [InlineData("fi", "Etene,Hiivi,Juokse,Tulta", "Ryömi,Hyökkää eteenpäin,Ota asema")]
    [InlineData("en", "Move,Sneak,Run,Fire", "Crawl,Attack forward,Take position")]
    public void Ground_in_both_languages(string language, string buttons, string more)
    {
        var menu = TouchMenu.For(Field().Session, Ground, Reach, queue: false, language)!;
        Assert.Equal(buttons.Split(','), Texts(menu.Buttons));
        Assert.Equal(more.Split(','), Texts(menu.More));
        Assert.Equal((ClickTargetKind.Ground, Ground), (menu.Kind, menu.At));
    }

    [Fact]
    public void On_the_ground_the_way_last_used_comes_first()
    {
        var menu = TouchMenu.For(Field().Session, Ground, Reach, queue: false, "fi", MenuSlot.Run)!;
        Assert.Equal(["Juokse", "Etene", "Hiivi", "Tulta"], Texts(menu.Buttons));
    }

    [Fact]
    public void Enemy_buttons()
    {
        var (s, red) = Field();
        var menu = TouchMenu.For(s, red.Position + new Vec2(60, 0), Reach, queue: false, "fi")!;
        Assert.Equal(["Ammu", "Hyökkää", "Aluetuli", "Rynnäkkö"], Texts(menu.Buttons));
        Assert.Equal(["Hyökkää heti (paras tapa)", "Tuli ja liike", "Pitkä tuli"], Texts(menu.More));
        Assert.Equal(MenuAction.PlanAttack, menu.Buttons[1].Item.Action);
        Assert.Equal(red.Position, menu.At); // the mark is on him, not beside him
    }

    [Fact]
    public void With_the_plan_turned_off_attack_attacks_at_once()
    {
        var (s, red) = Field();
        s.PreviewAttacks = false;
        var menu = TouchMenu.For(s, red.Position, Reach, queue: false, "fi")!;
        Assert.Equal(["Ammu", "Hyökkää", "Aluetuli", "Rynnäkkö"], Texts(menu.Buttons));
        Assert.Equal(MenuSlot.AttackBest, menu.Buttons[1].Item.Slot);
        Assert.Equal(["Suunnittele hyökkäys", "Tuli ja liike", "Pitkä tuli"], Texts(menu.More));
    }

    [Fact]
    public void A_mark_is_fired_at_or_attacked()
    {
        var (s, red) = Field(ContactLevel.Suspected);
        var menu = TouchMenu.For(s, red.Position, Reach, queue: false, "fi")!;
        Assert.Equal(ClickTargetKind.Mark, menu.Kind);
        Assert.Equal(["Aluetuli", "Hyökkää"], Texts(menu.Buttons));
    }

    [Fact]
    public void A_man_down_is_carried_a_dead_one_searched()
    {
        var (s, _) = Field();
        var down = s.OwnUnits.First();
        down.Wound = WoundLevel.Incapacitated;
        var menu = TouchMenu.For(s, down.Position, Reach, queue: false, "fi")!;
        Assert.Equal(ClickTargetKind.Wounded, menu.Kind);
        Assert.Equal(["Kanna", "Etene"], Texts(menu.Buttons));
        Assert.Contains("Hiivi", Texts(menu.More));
        down.Wound = WoundLevel.Dead;
        menu = TouchMenu.For(s, down.Position, Reach, queue: false, "fi")!;
        Assert.Equal(["Tutki", "Etene", "Hiivi", "Juokse"], Texts(menu.Buttons));
        Assert.Contains("Tulta", Texts(menu.More));
    }

    [Fact]
    public void Far_out_the_finger_still_finds_the_fallen()
    {
        var (s, _) = Field();
        var down = s.OwnUnits.First();
        down.Wound = WoundLevel.Dead;
        var beside = down.Position + new Vec2(-500, 0);
        Assert.Equal("Etene", TouchMenu.For(s, beside, Reach, queue: false, "fi")!.Buttons[0].Text);
        Assert.Equal("Tutki", TouchMenu.For(s, beside, 700, queue: false, "fi")!.Buttons[0].Text);
    }

    [Fact]
    public void An_own_man_is_his_squad_unless_something_can_be_done_to_him()
    {
        var (s, _) = Field();
        var man = s.OwnUnits.First();
        Assert.Null(TouchMenu.For(s, man.Position, Reach, queue: false, "fi"));
        Assert.Equal(man.Squad, TouchMenu.SquadTap(s, man.Position, Reach));
        Assert.Null(TouchMenu.SquadTap(s, Ground, Reach));

        s.Sim.SetSpecialty(s.OwnUnits.Last(), Specialty.Medic);
        man.Wound = WoundLevel.Serious;
        var menu = TouchMenu.For(s, man.Position, Reach, queue: false, "fi")!;
        Assert.Equal(["Valitse ryhmä", "Sido haava"], Texts(menu.Buttons));
        Assert.Empty(menu.More);
    }

    /// <summary>A tap right on a man nobody has seen looks like any other tap on the ground.</summary>
    [Fact]
    public void An_unseen_enemy_is_not_given_away()
    {
        var (s, red) = Field(ContactLevel.Unknown);
        var menu = TouchMenu.For(s, red.Position, Reach, queue: false, "fi")!;
        Assert.Equal(ClickTargetKind.Ground, menu.Kind);
        Assert.Equal(["Etene", "Hiivi", "Juokse", "Tulta"], Texts(menu.Buttons));
    }

    [Fact]
    public void Off_the_map_there_is_nothing() =>
        Assert.Null(TouchMenu.For(Field().Session, new Vec2(-500, 100), Reach, queue: false, "fi"));

    /// <summary>No new rules: whatever is pressed, it is the menu's own row; and no order of the menu is left out.</summary>
    [Theory]
    [InlineData(ContactLevel.Visible)]
    [InlineData(ContactLevel.Suspected)]
    public void Every_button_is_a_row_of_the_menu_and_every_order_has_a_button(ContactLevel level)
    {
        var (s, red) = Field(level);
        var men = s.OwnUnits.ToList();
        s.Sim.SetSpecialty(men[5], Specialty.Medic);
        men[0].Wound = WoundLevel.Incapacitated;
        men[1].Wound = WoundLevel.Dead;
        men[2].Wound = WoundLevel.Serious; // can be bound: an own man with something to do
        foreach (var at in new[] { Ground, red.Position, men[0].Position, men[1].Position, men[2].Position })
            foreach (bool queue in new[] { false, true })
            {
                var rows = ContextMenu.Items(s, at, Reach, "fi", Reach).Where(i => i.Queue == queue && i.Slot is not (MenuSlot.ClearSelection or MenuSlot.Select)).ToList();
                if (TouchMenu.For(s, at, Reach, queue, "fi") is not { } menu)
                {
                    Assert.True(queue && at == men[2].Position); // nothing to be done to an own man can wait in a queue
                    continue;
                }
                Assert.Equal(rows.OrderBy(r => r.Slot).ThenBy(r => r.Order?.Tactic), menu.Buttons.Concat(menu.More).Select(b => b.Item).OrderBy(i => i.Slot).ThenBy(i => i.Order?.Tactic));
            }
    }

    [Fact]
    public void In_the_queue_attack_is_the_best_way_and_carrying_is_not_offered()
    {
        var (s, red) = Field();
        var menu = TouchMenu.For(s, red.Position, Reach, queue: true, "fi")!;
        Assert.Equal(["Ammu", "Hyökkää", "Aluetuli", "Rynnäkkö"], Texts(menu.Buttons));
        Assert.Equal(MenuSlot.AttackBest, menu.Buttons[1].Item.Slot);
        Assert.All(menu.Buttons.Concat(menu.More), b => Assert.True(b.Item.Queue));
        var down = s.OwnUnits.First();
        down.Wound = WoundLevel.Incapacitated;
        Assert.DoesNotContain("Kanna", Texts(TouchMenu.For(s, down.Position, Reach, queue: true, "fi")!.Buttons));
    }

    /// <summary>The selected men fall while their buttons are open: the order must not go to all the others.</summary>
    [Fact]
    public void The_buttons_hold_only_while_someone_they_were_opened_for_is_left()
    {
        var (s, _) = Field();
        var men = s.OwnUnits.ToList();
        s.Selection.Add(men[0].Id);
        s.Selection.Add(men[1].Id);
        var menu = TouchMenu.For(s, Ground, Reach, queue: false, "fi")!;
        Assert.True(menu.StillHolds(s));
        men[0].Wound = WoundLevel.Dead;
        Assert.True(menu.StillHolds(s));
        men[1].Wound = WoundLevel.Dead;
        Assert.False(menu.StillHolds(s)); // now everybody would be commanded
    }
}
