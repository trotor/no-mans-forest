using Nmf.Client;

namespace Nmf.Client.Tests;

public class LeftDragTests
{
    [Theory]
    [InlineData(ClickTargetKind.Ground, false, LeftDragKind.Pan)]
    [InlineData(ClickTargetKind.None, false, LeftDragKind.Pan)]
    [InlineData(ClickTargetKind.Ground, true, LeftDragKind.Box)]
    [InlineData(ClickTargetKind.Own, false, LeftDragKind.Box)]
    [InlineData(ClickTargetKind.Enemy, false, LeftDragKind.Box)]
    [InlineData(ClickTargetKind.Mark, false, LeftDragKind.Box)]
    [InlineData(ClickTargetKind.Body, false, LeftDragKind.Box)]
    [InlineData(ClickTargetKind.Wounded, false, LeftDragKind.Box)]
    public void What_was_taken_hold_of_decides_what_the_drag_does(ClickTargetKind target, bool shift, LeftDragKind kind)
    {
        var drag = new LeftDrag();
        drag.Press(100, 100, target, shift);
        drag.Move(140, 100);
        Assert.Equal(kind, drag.Kind);
        Assert.Equal(kind, drag.Release(140, 100));
        Assert.Equal(LeftDragKind.None, drag.Kind);
    }

    [Fact]
    public void A_press_that_hardly_moves_is_a_click()
    {
        var drag = new LeftDrag();
        drag.Press(100, 100, ClickTargetKind.Ground, false);
        Assert.Equal((0f, 0f), drag.Move(103, 102));
        Assert.Equal(LeftDragKind.Click, drag.Kind);
        Assert.Equal(LeftDragKind.Click, drag.Release(103, 102));
    }

    [Fact]
    public void The_map_moves_exactly_as_far_as_the_mouse()
    {
        var drag = new LeftDrag();
        drag.Press(100, 100, ClickTargetKind.Ground, false);
        float x = 0, y = 0;
        foreach (var (mx, my) in new[] { (103f, 100f), (112f, 104f), (150f, 90f), (150f, 90f) })
        {
            var (dx, dy) = drag.Move(mx, my);
            (x, y) = (x + dx, y + dy);
        }
        Assert.Equal((50f, -10f), (x, y));
    }

    [Fact]
    public void A_map_dragged_back_to_where_it_was_gives_no_order()
    {
        var drag = new LeftDrag();
        drag.Press(100, 100, ClickTargetKind.Ground, false);
        drag.Move(160, 100);
        drag.Move(100, 100);
        Assert.Equal(LeftDragKind.Pan, drag.Release(100, 100));
    }

    [Fact]
    public void A_box_moves_nothing_and_closed_to_a_point_is_a_click()
    {
        var drag = new LeftDrag();
        drag.Press(100, 100, ClickTargetKind.Own, false);
        Assert.Equal((0f, 0f), drag.Move(160, 100));
        Assert.Equal(LeftDragKind.Click, drag.Release(101, 100));
    }

    [Fact]
    public void A_fast_drag_whose_moves_were_never_seen_is_still_a_drag()
    {
        var drag = new LeftDrag();
        drag.Press(100, 100, ClickTargetKind.Ground, false);
        Assert.Equal(LeftDragKind.Pan, drag.Release(200, 100));
    }

    [Fact]
    public void Without_a_press_nothing_happens()
    {
        var drag = new LeftDrag();
        Assert.Equal((0f, 0f), drag.Move(50, 50));
        Assert.Equal(LeftDragKind.None, drag.Release(50, 50));
        drag.Press(1, 1, ClickTargetKind.Ground, false);
        drag.Cancel();
        Assert.Equal(LeftDragKind.None, drag.Release(90, 90));
    }
}
