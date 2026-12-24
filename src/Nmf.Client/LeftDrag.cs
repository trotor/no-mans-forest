namespace Nmf.Client;

public enum LeftDragKind { None, Click, Pan, Box }

/// <summary>
/// What the held left button does on the battlefield: taken hold of bare ground, the map moves with the mouse; from a man
/// or a mark, or with Shift, a box is drawn. Hardly moved, it is a click. In screen pixels, so the zoom does not matter.
/// </summary>
public sealed class LeftDrag
{
    /// <summary>A hand shakes this much in a click.</summary>
    public const float ClickSlackPx = 6;

    private float _startX, _startY, _lastX, _lastY;
    private bool _pans;

    /// <summary>What the button would do if let go now; None when it is not held.</summary>
    public LeftDragKind Kind { get; private set; }

    public void Press(float x, float y, ClickTargetKind target, bool shift)
    {
        (_startX, _startY, _lastX, _lastY) = (x, y, x, y);
        _pans = !shift && target is ClickTargetKind.Ground or ClickTargetKind.None;
        Kind = LeftDragKind.Click;
    }

    /// <summary>The mouse is now here: how far the map moves with it, in screen pixels.</summary>
    public (float X, float Y) Move(float x, float y)
    {
        if (Kind == LeftDragKind.None)
            return (0, 0);
        bool near = MathF.Pow(x - _startX, 2) + MathF.Pow(y - _startY, 2) < ClickSlackPx * ClickSlackPx;
        if (Kind != LeftDragKind.Pan) // a map once moved is no longer a click, wherever the button is let go
            Kind = near ? LeftDragKind.Click : _pans ? LeftDragKind.Pan : LeftDragKind.Box;
        if (Kind != LeftDragKind.Pan)
            return (0, 0);
        var moved = (x - _lastX, y - _lastY);
        (_lastX, _lastY) = (x, y);
        return moved;
    }

    public LeftDragKind Release(float x, float y)
    {
        Move(x, y);
        var kind = Kind;
        Kind = LeftDragKind.None;
        return kind;
    }

    public void Cancel() => Kind = LeftDragKind.None;
}
