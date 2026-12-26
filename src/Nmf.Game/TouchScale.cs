using System;
using System.Globalization;
using System.Linq;
using Godot;
using Nmf.Client;
using Nmf.Client.Touch;

namespace Nmf.Game;

/// <summary>
/// The touch view and its measure (spec 2026-12-25-touch-ui-tips-design §4): on a phone and a tablet always, on a computer
/// with <c>--touch</c>, where the mouse is the finger. One unit of the interface is then one point of the screen.
/// <c>--touch-points=844x390 --safe=47,0,47,21</c> stands for the screen of a device (left, top, right, bottom).
/// </summary>
internal static class TouchScale
{
    public static readonly bool On = OS.HasFeature("mobile") || OS.GetCmdlineUserArgs().Any(a => a == "--touch" || a.StartsWith("--touch-points=", StringComparison.Ordinal));

    /// <summary>The screen asked for on the command line, in points.</summary>
    public static readonly Vector2? Points = Numbers("--touch-points=", 'x') is [var w, var h] && w > 0 && h > 0 ? new Vector2(w, h) : null;

    private static readonly float[]? SafeArg = Numbers("--safe=", ',') is { Length: 4 } safe ? safe : null;

    /// <summary>
    /// How many units of the mouse's view make one of ours: the zoom limits were chosen for its screen, where the same
    /// zoom shows a man this much larger or smaller. 1 with the mouse.
    /// </summary>
    public static float WorldFactor { get; private set; } = 1;

    /// <summary>The window's scale for one unit to be one point.</summary>
    public static float FactorFor(Window root)
    {
        var size = root.Size;
        float pixels = Points is { } points ? size.Y / points.Y : DisplayServer.ScreenGetScale(DisplayServer.WindowGetCurrentScreen());
        return WorldFactor = ViewScale.FactorForPoints(size.X, size.Y, Mathf.Max(pixels, 1), root.ContentScaleSize.X, root.ContentScaleSize.Y);
    }

    /// <summary>The window for the screen asked for, as sharp as the display shows it, but no larger than fits.</summary>
    public static Vector2I WindowFor(Vector2 points, Vector2 usable, float displayScale)
    {
        float k = Mathf.Min(displayScale, Mathf.Min(usable.X / points.X, usable.Y / points.Y));
        return new Vector2I(Mathf.RoundToInt(points.X * k), Mathf.RoundToInt(points.Y * k));
    }

    /// <summary>The screen and what the notch and the home indicator take of it.</summary>
    public static TouchScreen Screen(Viewport viewport)
    {
        var view = viewport.GetVisibleRect().Size;
        if (SafeArg is [var left, var top, var right, var bottom])
            return new TouchScreen(view.X, view.Y, left, top, right, bottom);
        if (!OS.HasFeature("mobile"))
            return new TouchScreen(view.X, view.Y, 0, 0, 0, 0);
        var window = (Vector2)DisplayServer.WindowGetSize();
        var safe = DisplayServer.GetDisplaySafeArea();
        float unit = view.Y / window.Y;
        return new TouchScreen(view.X, view.Y, Mathf.Max(0, safe.Position.X * unit), Mathf.Max(0, safe.Position.Y * unit),
            Mathf.Max(0, (window.X - safe.End.X) * unit), Mathf.Max(0, (window.Y - safe.End.Y) * unit));
    }

    /// <summary>How much of the screen the keyboard has, from below; 0 when it is not open.</summary>
    public static float Keyboard(Viewport viewport) => !OS.HasFeature("mobile") ? KeyboardArg
        : DisplayServer.VirtualKeyboardGetHeight() * viewport.GetVisibleRect().Size.Y / Mathf.Max(1, DisplayServer.WindowGetSize().Y);

    /// <summary><c>--keyboard=209</c>: as if a keyboard this high were open, for pictures.</summary>
    private static readonly float KeyboardArg = Numbers("--keyboard=", ',') is [var high] ? high : 0;

    private static float[] Numbers(string option, char separator)
    {
        var parts = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith(option, StringComparison.Ordinal))?[option.Length..].Split(separator) ?? [];
        var numbers = parts.Select(p => float.TryParse(p, NumberStyles.Float, CultureInfo.InvariantCulture, out float n) ? n : -1).ToArray();
        return numbers.All(n => n >= 0) ? numbers : [];
    }
}
