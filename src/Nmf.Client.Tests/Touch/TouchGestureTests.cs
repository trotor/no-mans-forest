using Nmf.Client.Touch;

namespace Nmf.Client.Tests.Touch;

/// <summary>Spec 2026-12-25-touch-ui-tips-design §5: what the fingers mean, in interface units of half a point here.</summary>
public class TouchGestureTests
{
    private const float U = 2; // units to a point

    [Theory]
    [InlineData(0, TouchKind.Tap)]
    [InlineData(9, TouchKind.Tap)]
    [InlineData(11, TouchKind.Pan)]
    public void A_finger_that_hardly_moves_taps(float points, TouchKind kind)
    {
        var g = new TouchGesture(U);
        g.Down(0, 100, 100);
        g.Move(0, 100 + points * U, 100);
        Assert.Equal(kind, g.Kind);
        Assert.Equal(kind, g.Up(0, 100 + points * U, 100));
        Assert.Equal(TouchKind.None, g.Kind);
    }

    [Fact]
    public void A_pan_moves_with_the_finger_and_loses_nothing()
    {
        var g = new TouchGesture(U);
        g.Down(0, 100, 100);
        var first = g.Move(0, 105, 100);
        Assert.Equal((0f, 0f), (first.Dx, first.Dy));
        var second = g.Move(0, 140, 90);
        var third = g.Move(0, 130, 95);
        Assert.Equal((40f, -10f), (second.Dx, second.Dy));
        Assert.Equal((-10f, 5f), (third.Dx, third.Dy));
        Assert.Equal(1f, third.Zoom);
    }

    [Fact]
    public void A_pan_that_comes_back_is_still_no_tap()
    {
        var g = new TouchGesture(U);
        g.Down(0, 100, 100);
        g.Move(0, 160, 100);
        g.Move(0, 100, 100);
        Assert.Equal(TouchKind.Pan, g.Up(0, 100, 100));
    }

    [Fact]
    public void Held_half_a_second_it_is_a_long_press_once()
    {
        var g = new TouchGesture(U);
        g.Down(0, 100, 100);
        Assert.False(g.Tick(0.4));
        Assert.True(g.Tick(0.11));
        Assert.Equal(TouchKind.LongPress, g.Kind);
        Assert.False(g.Tick(1));
        Assert.Equal(TouchKind.LongPress, g.Up(0, 100, 100));
    }

    [Fact]
    public void A_moving_or_absent_finger_never_presses_long()
    {
        var g = new TouchGesture(U);
        Assert.False(g.Tick(5));
        g.Down(0, 100, 100);
        g.Move(0, 160, 100);
        Assert.False(g.Tick(5));
    }

    [Fact]
    public void Two_fingers_zoom_by_their_distance_about_their_middle_and_move_with_it()
    {
        var g = new TouchGesture(U);
        g.Down(0, 100, 100);
        g.Down(1, 200, 100);
        Assert.Equal(TouchKind.Pinch, g.Kind);
        var move = g.Move(1, 300, 100);
        Assert.Equal(2f, move.Zoom, 3);
        Assert.Equal((200f, 100f), (move.X, move.Y));
        Assert.Equal((50f, 0f), (move.Dx, move.Dy));
        g.Move(0, 110, 120);
        var together = g.Move(1, 310, 120);
        Assert.Equal(1f, together.Zoom, 1);
    }

    /// <summary>A second finger landing while the first is held must never give an order.</summary>
    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    public void After_two_fingers_no_lift_is_a_tap(int first, int second)
    {
        var g = new TouchGesture(U);
        g.Down(0, 100, 100);
        g.Down(1, 200, 100);
        Assert.Equal(TouchKind.Pinch, g.Up(first, 100, 100));
        Assert.Equal(TouchKind.Pan, g.Kind); // the finger left moves the map on
        Assert.False(g.Tick(1));
        Assert.Equal(TouchKind.Pan, g.Up(second, 100, 100));
        Assert.Equal(TouchKind.None, g.Kind);
    }

    [Fact]
    public void The_finger_left_does_not_make_the_map_jump()
    {
        var g = new TouchGesture(U);
        g.Down(0, 100, 100);
        g.Down(1, 200, 100);
        g.Up(0, 100, 100);
        var move = g.Move(1, 203, 100);
        Assert.Equal((3f, 0f, 1f), (move.Dx, move.Dy, move.Zoom));
    }

    [Fact]
    public void A_third_finger_and_an_unknown_one_change_nothing()
    {
        var g = new TouchGesture(U);
        g.Down(0, 100, 100);
        g.Down(1, 200, 100);
        g.Down(2, 900, 900);
        Assert.Equal(1f, g.Move(2, 950, 950).Zoom);
        g.Up(2, 950, 950);
        Assert.Equal(TouchKind.Pinch, g.Kind);
        Assert.Equal(TouchKind.None, new TouchGesture(U).Up(7, 0, 0));
    }

    [Fact]
    public void Cancelled_it_forgets_every_finger()
    {
        var g = new TouchGesture(U);
        g.Down(0, 100, 100);
        g.Cancel();
        Assert.Equal(TouchKind.None, g.Kind);
        Assert.Equal(TouchKind.None, g.Up(0, 100, 100));
        g.Down(0, 50, 50);
        Assert.Equal(TouchKind.Tap, g.Up(0, 50, 50));
    }
}
