using Nmf.Client.Touch;
using Nmf.Sim.Combat;
using Nmf.Sim.Core;
using Nmf.Sim.Scenarios;
using Nmf.Sim.Units;
using Nmf.Sim.World;

namespace Nmf.Client.Tests.Touch;

/// <summary>Spec 2026-12-25-touch-ui-tips-design §5: which squad card is lit, and what a fallen squad leaves selected.</summary>
public class TouchSquadsTests
{
    private static GameSession Field(params int[] squads)
    {
        var points = squads.Select((_, i) => new MapPoint($"b{i}", "blue", new Vec2(4050 + i * 300, 9050))).Append(new MapPoint("r", "red", new Vec2(9550, 550))).ToList();
        var session = new GameSession(SkirmishScenario.Create(new GridMap(100, 100, ["none"], new MapFeatures([], points, [])), 1));
        foreach (var (man, squad) in session.OwnUnits.Zip(squads))
            man.Squad = squad;
        return session;
    }

    private static void Fell(GameSession s, int squad)
    {
        foreach (var man in s.OwnUnits.Where(u => u.Squad == squad))
            man.Wound = WoundLevel.Dead;
    }

    /// <summary>Going on with a save: the men commanded when it was made stay in command.</summary>
    [Fact]
    public void Going_on_keeps_who_was_selected()
    {
        var s = Field(0, 0, 1, 1);
        s.SelectSquad(1);
        TouchSquads.Start(s, resumed: true);
        Assert.Equal(1, s.SelectedSquad);
        s.Selection.Clear();
        TouchSquads.Start(s, resumed: true);
        Assert.True(TouchSquads.EverybodyLit(s));
    }

    [Fact]
    public void The_first_squad_is_selected_at_the_start()
    {
        var s = Field(0, 0, 1, 1);
        TouchSquads.Start(s);
        Assert.Equal(0, s.SelectedSquad);
        Assert.Equal([0, 1], TouchSquads.Shown(s));
        Assert.False(TouchSquads.EverybodyLit(s));
        s.Selection.Clear();
        Assert.True(TouchSquads.EverybodyLit(s));
    }

    [Fact]
    public void A_single_squad_is_everybody_and_its_card_is_lit()
    {
        var s = Field(0, 0);
        TouchSquads.Start(s);
        Assert.Equal([0], TouchSquads.Shown(s));
        Assert.True(TouchSquads.Lit(s, 0));
    }

    [Fact]
    public void A_fallen_squad_leaves_everybody_selected_and_says_so_once()
    {
        var s = Field(0, 0, 1, 1, 2, 2);
        TouchSquads.Start(s);
        Assert.Null(TouchSquads.Update(s, "fi"));
        Fell(s, 0);
        Assert.Equal("Ryhmä 1 on poissa pelistä. Käskyt menevät nyt kaikille.", TouchSquads.Update(s, "fi"));
        Assert.Equal(0, s.Selection.Count);
        Assert.Null(TouchSquads.Update(s, "fi"));
        Assert.Equal([1, 2], TouchSquads.Shown(s));
    }

    /// <summary>An order meant for one man must not start sending the whole platoon when he falls.</summary>
    [Fact]
    public void A_fallen_man_leaves_his_squad_selected()
    {
        var s = Field(0, 0, 1, 1);
        var man = s.OwnUnits.First(u => u.Squad == 1);
        s.Selection.Add(man.Id);
        Assert.False(TouchSquads.Lit(s, 1) || TouchSquads.EverybodyLit(s) && s.Selection.Count == 0);
        man.Wound = WoundLevel.Dead;
        Assert.Equal("The man you picked is out of action. Orders go to Squad 2.", TouchSquads.Update(s, "en"));
        Assert.Equal(1, s.SelectedSquad);
    }

    [Fact]
    public void With_everybody_down_the_cards_stay()
    {
        var s = Field(0, 0, 1);
        TouchSquads.Start(s);
        Fell(s, 0);
        Fell(s, 1);
        TouchSquads.Update(s, "fi");
        Assert.Equal([0, 1], TouchSquads.Shown(s));
    }
}
