namespace Nmf.Client.Touch;

/// <summary>
/// One tap or two (spec 2026-12-26-look-design §5): the order buttons wait a moment after a tap, and a second tap in that time
/// gives the order at once, so nothing opens that is not wanted.
/// </summary>
public sealed class TapPair
{
    public const double Seconds = 0.28;
    /// <summary>How far apart two taps may be, in points: a finger is not a mouse.</summary>
    public const float Reach = 34;

    private double _left;
    private float _x, _y;

    public bool Waiting => _left > 0;

    /// <summary>A tap; whether it is the second of two.</summary>
    public bool Tap(float x, float y)
    {
        bool second = Waiting && MathF.Sqrt((x - _x) * (x - _x) + (y - _y) * (y - _y)) <= Reach;
        (_x, _y, _left) = (x, y, second ? 0 : Seconds);
        return second;
    }

    /// <summary>Time goes on; true once, when no second tap came.</summary>
    public bool Tick(double delta) => Waiting && (_left -= delta) <= 0;

    public void Forget() => _left = 0;
}
