using Nmf.Client.Touch;
using Nmf.Sim.Core;
using Nmf.Sim.Scenarios;
using Nmf.Sim.World;

namespace Nmf.Client.Tests.Touch;

/// <summary>Spec 2026-12-26-look-design §5: a double tap gives the order at once, and the ground's order is the last one used.</summary>
public class DoubleTapTests
{
    [Fact]
    public void Two_taps_close_together_are_a_pair_and_one_alone_says_so_once()
    {
        var pair = new TapPair();
        Assert.False(pair.Tap(100, 100));
        Assert.False(pair.Tick(0.1));
        Assert.True(pair.Tap(120, 110));
        Assert.False(pair.Tick(1)); // used up
        Assert.False(pair.Tap(100, 100));
        Assert.True(pair.Tick(TapPair.Seconds + 0.01));
        Assert.False(pair.Tick(1));
    }

    [Fact]
    public void A_tap_elsewhere_or_too_late_starts_anew()
    {
        var pair = new TapPair();
        pair.Tap(100, 100);
        Assert.False(pair.Tap(300, 100));
        Assert.True(pair.Tap(300, 100));
        pair.Tap(100, 100);
        pair.Tick(1);
        Assert.False(pair.Tap(100, 100));
        pair.Forget();
        Assert.False(pair.Waiting);
    }

    [Fact]
    public void The_way_to_move_is_the_last_one_used_but_no_run_once_an_enemy_is_known()
    {
        var quiet = Session(seen: false);
        var way = new WayToMove();
        Assert.Equal(MenuSlot.Go, way.For(quiet));
        way.Learn(MenuSlot.Sneak);
        way.Learn(MenuSlot.AreaFire); // no way of moving
        Assert.Equal(MenuSlot.Sneak, way.For(quiet));
        way.Learn(MenuSlot.Run);
        Assert.Equal(MenuSlot.Run, way.For(quiet));
        Assert.Equal(MenuSlot.Go, way.For(Session(seen: true)));
    }

    /// <summary>A man of ours and an enemy 40 m off in the open; known to us once the battle has gone on a moment.</summary>
    private static GameSession Session(bool seen)
    {
        var points = new List<MapPoint> { new("b0", "blue", new Vec2(5050, 9050)), new("r0", "red", new Vec2(5050, 5050)) };
        var session = new GameSession(SkirmishScenario.Create(new GridMap(100, 100, ["none"], new MapFeatures([], points, [])), 1));
        for (int i = 0; seen && i < 40; i++)
            session.StepOnce();
        return session;
    }
}
