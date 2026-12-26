using Nmf.Client.Touch;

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
    public void The_way_to_move_is_the_last_one_used()
    {
        var way = new WayToMove();
        Assert.Equal(MenuSlot.Run, way.Slot);
        way.Learn(MenuSlot.Sneak);
        way.Learn(MenuSlot.AreaFire); // no way of moving
        Assert.Equal(MenuSlot.Sneak, way.Slot);
    }
}
