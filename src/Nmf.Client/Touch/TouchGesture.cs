namespace Nmf.Client.Touch;

public enum TouchKind { None, Tap, LongPress, Pan, Pinch }

/// <summary>How the map moves with the fingers: by this much, then larger by <see cref="Zoom"/> about the point X, Y.</summary>
public readonly record struct TouchMove(float Dx, float Dy, float Zoom, float X, float Y)
{
    public static readonly TouchMove Nothing = new(0, 0, 1, 0, 0);
}

/// <summary>
/// What the fingers on the battlefield mean (spec 2026-12-25-touch-ui-tips-design §5), the touch counterpart of
/// <see cref="LeftDrag"/>. In interface units; <paramref name="unitsPerPoint"/> of them make an iOS point.
/// </summary>
public sealed class TouchGesture(float unitsPerPoint)
{
    public const float SlackPoints = 10;
    public const double LongPressSeconds = 0.5;

    private readonly Dictionary<int, (float X, float Y)> _fingers = [];
    private float _startX, _startY;
    private double _held;

    /// <summary>What the fingers do now; None with none down.</summary>
    public TouchKind Kind { get; private set; }

    /// <summary>Where the finger came down: what a tap or a long press is about.</summary>
    public (float X, float Y) Start => (_startX, _startY);

    public void Down(int finger, float x, float y)
    {
        if (_fingers.Count == 2)
            return;
        _fingers[finger] = (x, y);
        if (_fingers.Count == 2)
        {
            Kind = TouchKind.Pinch;
            return;
        }
        (_startX, _startY, _held) = (x, y, 0);
        Kind = TouchKind.Tap;
    }

    public TouchMove Move(int finger, float x, float y)
    {
        if (!_fingers.TryGetValue(finger, out var before))
            return TouchMove.Nothing;
        if (_fingers.Count == 2)
        {
            var other = _fingers.First(f => f.Key != finger).Value;
            _fingers[finger] = (x, y);
            float was = Distance(before, other), now = Distance((x, y), other);
            return new TouchMove((x - before.X) / 2, (y - before.Y) / 2, was > 1 && now > 1 ? now / was : 1, (x + other.X) / 2, (y + other.Y) / 2);
        }
        if (Kind == TouchKind.LongPress)
            return TouchMove.Nothing;
        if (Kind == TouchKind.Tap)
        {
            if (Distance((x, y), (_startX, _startY)) < SlackPoints * unitsPerPoint)
                return TouchMove.Nothing; // kept at the start, so the pan that may follow loses nothing
            Kind = TouchKind.Pan;
        }
        _fingers[finger] = (x, y);
        return new TouchMove(x - before.X, y - before.Y, 1, x, y);
    }

    /// <summary>The finger lifts: what it did. After two fingers the one left only moves the map.</summary>
    public TouchKind Up(int finger, float x, float y)
    {
        if (!_fingers.ContainsKey(finger))
            return TouchKind.None;
        Move(finger, x, y);
        _fingers.Remove(finger);
        var did = Kind;
        Kind = _fingers.Count > 0 ? TouchKind.Pan : TouchKind.None;
        return did;
    }

    /// <summary>Time goes on; true once, when the finger has been held long enough.</summary>
    public bool Tick(double seconds)
    {
        if (Kind != TouchKind.Tap || (_held += seconds) < LongPressSeconds)
            return false;
        Kind = TouchKind.LongPress;
        return true;
    }

    public void Cancel()
    {
        _fingers.Clear();
        Kind = TouchKind.None;
    }

    private static float Distance((float X, float Y) a, (float X, float Y) b) => MathF.Sqrt(MathF.Pow(a.X - b.X, 2) + MathF.Pow(a.Y - b.Y, 2));
}
