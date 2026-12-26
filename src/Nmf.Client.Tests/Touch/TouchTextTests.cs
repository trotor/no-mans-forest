using Nmf.Client.Touch;
using Nmf.Sim.Combat;
using Nmf.Sim.Core;
using Nmf.Sim.Scenarios;
using Nmf.Sim.Units;
using Nmf.Sim.World;

namespace Nmf.Client.Tests.Touch;

public class TouchTextTests
{
    private static GameSession Field() => new(SkirmishScenario.Create(new GridMap(100, 100, ["none"],
        new MapFeatures([], [new("b", "blue", new Vec2(4050, 9050)), new("r", "red", new Vec2(9550, 550))], [])), 1));

    [Theory]
    [InlineData(1, 2)]
    [InlineData(2, 4)]
    [InlineData(4, 1)]
    [InlineData(8, 1)] // chosen with an iPad's keyboard
    [InlineData(0.5, 1)]
    public void The_speed_goes_round(double now, double next) => Assert.Equal(next, TouchText.NextSpeed(now));

    [Fact]
    public void The_fire_button_says_what_the_key_would_change()
    {
        var s = Field();
        foreach (var expected in new[] { "Tuli: vapaa", "Tuli: vastaa", "Tuli: kielto", "Tuli: vapaa" })
        {
            Assert.Equal(expected, TouchText.Fire(s, "fi"));
            s.CycleFirePolicy();
            s.StepOnce();
        }
    }

    /// <summary>The game is often stopped by touch: the button must answer at once, not when time goes on.</summary>
    [Fact]
    public void The_fire_button_goes_round_while_the_game_is_stopped()
    {
        var s = Field();
        s.CycleFirePolicy();
        Assert.Equal("Tuli: vastaa", TouchText.Fire(s, "fi"));
        s.CycleFirePolicy();
        Assert.Equal("Tuli: kielto", TouchText.Fire(s, "fi"));
        s.StepOnce();
        Assert.Equal("Tuli: kielto", TouchText.Fire(s, "fi"));
        Assert.Equal(FirePolicy.HoldFire, s.OwnUnits.Single().FirePolicy);
    }

    [Fact]
    public void A_mans_bar_shows_how_he_is()
    {
        var man = Field().OwnUnits.Single();
        Assert.Equal(ManBar.Fit, TouchText.Bar(man));
        man.Wound = WoundLevel.Serious;
        Assert.Equal(ManBar.Wounded, TouchText.Bar(man));
        man.Wound = WoundLevel.Incapacitated;
        Assert.Equal(ManBar.Out, TouchText.Bar(man));
    }

    [Fact]
    public void The_menu_counts_what_the_view_does_not_show() => Assert.Equal("0:00 · Miehiä 1/1", TouchText.Counters(Field(), "fi"));
}
