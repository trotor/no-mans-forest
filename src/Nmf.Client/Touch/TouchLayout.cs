namespace Nmf.Client.Touch;

/// <summary>A place on the screen, in points.</summary>
public readonly record struct UiRect(float X, float Y, float W, float H)
{
    public float Right => X + W;
    public float Bottom => Y + H;

    public bool Meets(UiRect other) => X < other.Right && other.X < Right && Y < other.Bottom && other.Y < Bottom;

    public UiRect Grow(float by) => new(X - by, Y - by, W + 2 * by, H + 2 * by);

    public UiRect Moved(float dx, float dy) => this with { X = X + dx, Y = Y + dy };
}

/// <summary>The screen in points, and how much of each edge the notch and the home indicator take.</summary>
public sealed record TouchScreen(float W, float H, float Left, float Top, float Right, float Bottom)
{
    public bool IsPad => Math.Min(W, H) >= 700;

    /// <summary>The height of a button.</summary>
    public float ButtonH => IsPad ? 56 : 48;

    /// <summary>What may be used: inside the safe area, with a margin.</summary>
    public UiRect Safe
    {
        get
        {
            const float margin = 8;
            return new UiRect(Left + margin, Top + margin, W - Left - Right - 2 * margin, H - Top - Bottom - 2 * margin);
        }
    }
}

/// <param name="Modes">What a tap on the map means, one over the other at the right edge: under the right thumb.</param>
/// <param name="All">The "everybody" card; null with a single squad, which is everybody.</param>
public sealed record BattleRects(UiRect Pause, UiRect Speed, UiRect Objective, UiRect Map, UiRect Menu, IReadOnlyList<UiRect> Squads, UiRect? All, UiRect Stop, UiRect Fire, IReadOnlyList<UiRect> Modes)
{
    public IEnumerable<UiRect> Buttons => [Pause, Speed, Map, Menu, .. Squads, .. All is { } all ? new[] { all } : [], Stop, Fire, .. Modes];
}

/// <summary>Where the touch battle view puts everything (spec 2026-12-25-touch-ui-tips-design §4, §6), in points.</summary>
public static class TouchLayout
{
    public const float Gap = 8;
    private const float MarkR = 14, OrderW = 98, MoreW = 68, AllW = 74, OrderExtraH = 6, ModeW = 84;

    public static BattleRects Battle(TouchScreen screen, int squads)
    {
        var safe = screen.Safe;
        float h = screen.ButtonH, square = h + 4;
        var pause = new UiRect(safe.X, safe.Y, square, h);
        var speed = pause.Moved(square + Gap, 0);
        var menu = new UiRect(safe.Right - square, safe.Y, square, h);
        var map = new UiRect(menu.X - Gap - 100, safe.Y, 100, h);
        // The objective in the middle of the screen, as wide as the buttons on both sides leave it.
        float half = Math.Min(screen.W / 2 - speed.Right, map.X - screen.W / 2) - Gap;
        var objective = new UiRect(screen.W / 2 - Math.Min(half, 240), safe.Y, 2 * Math.Min(half, 240), h);

        float low = h + 18, y = safe.Bottom - low;
        int modes = TouchModes.All.Count;
        float modeH = Math.Min(low, (safe.Bottom - menu.Bottom - modes * Gap) / modes);
        var column = Enumerable.Range(0, modes).Select(i => new UiRect(safe.Right - ModeW, safe.Bottom - (modes - i) * modeH - (modes - 1 - i) * Gap, ModeW, modeH)).ToList();
        float right = safe.Right - ModeW - Gap;
        var fire = new UiRect(right - 92, y, 92, low);
        var stop = new UiRect(fire.X - Gap - 60, y, 60, low);
        bool all = squads > 1;
        float allW = all ? AllW + Gap : 0;
        float room = stop.X - Gap - safe.X - allW - (squads - 1) * Gap;
        float card = Math.Min(screen.IsPad ? 200 : squads == 1 ? 220 : 156, room / squads);
        var cards = Enumerable.Range(0, squads).Select(i => new UiRect(safe.X + i * (card + Gap), y, card, low)).ToList();
        return new BattleRects(pause, speed, objective, map, menu, cards, all ? new UiRect(cards[^1].Right + Gap, y, AllW, low) : null, stop, fire, column);
    }

    /// <summary>
    /// The order buttons round the target: two above and two below it, "Lisää" to the right. Where that would run over the
    /// edge or the bars the whole block goes to the nearest place that is free and leaves the target in sight.
    /// </summary>
    public static IReadOnlyList<UiRect> Around(TouchScreen screen, BattleRects bars, float x, float y, int buttons, bool more, UiRect? note = null)
    {
        float h = screen.ButtonH + OrderExtraH, near = MarkR + 6;
        var block = new List<UiRect>();
        int above = Math.Min(buttons, 2), below = buttons - above;
        for (int i = 0; i < above; i++)
            block.Add(new UiRect(-(above * OrderW + (above - 1) * Gap) / 2 + i * (OrderW + Gap), -near - h, OrderW, h));
        for (int i = 0; i < below; i++)
            block.Add(new UiRect(-(above * OrderW + (above - 1) * Gap) / 2 + i * (OrderW + Gap), near, OrderW, h));
        if (more)
            block.Add(new UiRect(block.Max(r => r.Right) + Gap, below > 0 ? -h / 2 : -near - h, MoreW, h));

        var safe = screen.Safe;
        var taken = bars.Buttons.Append(bars.Objective).Select(r => r.Grow(Gap)).Append(new UiRect(x - MarkR, y - MarkR, 2 * MarkR, 2 * MarkR)).ToList();
        if (note is { } tip)
            taken.Add(tip);
        // The whole block against the edges first: that rules out most places at once.
        float left = block.Min(r => r.X), top = block.Min(r => r.Y), right = block.Max(r => r.Right), bottom = block.Max(r => r.Bottom);
        bool Free(float dx, float dy)
        {
            if (left + dx < safe.X || top + dy < safe.Y || right + dx > safe.Right || bottom + dy > safe.Bottom)
                return false;
            foreach (var r in block)
                foreach (var t in taken)
                    if (t.Meets(r.Moved(dx, dy)))
                        return false;
            return true;
        }
        if (Free(x, y))
            return block.Select(r => r.Moved(x, y)).ToList();

        // The free places worth trying: a step of 8 points over the whole screen, the nearest first.
        const float step = 8;
        (float D, float X, float Y)? best = null;
        for (float px = 0; px <= screen.W; px += step)
            for (float py = 0; py <= screen.H; py += step)
            {
                float d = (px - x) * (px - x) + (py - y) * (py - y);
                if ((best is not { } b || d < b.D) && Free(px, py))
                    best = (d, px, py);
            }
        return best is { } to ? block.Select(r => r.Moved(to.X, to.Y)).ToList() : InRow(screen, bars, buttons, more);
    }

    /// <summary>A screen too small for the block anywhere: one row between the bars.</summary>
    private static List<UiRect> InRow(TouchScreen screen, BattleRects bars, int buttons, bool more)
    {
        var safe = screen.Safe;
        int count = buttons + (more ? 1 : 0);
        float w = Math.Min(OrderW, (safe.W - (count - 1) * Gap) / count), y = bars.Stop.Y - Gap - screen.ButtonH;
        return Enumerable.Range(0, count).Select(i => new UiRect(safe.X + i * (w + Gap), y, w, screen.ButtonH)).ToList();
    }

    /// <summary>The list of the rest of the orders, over everything else; it scrolls when the rows do not fit.</summary>
    public static UiRect List(TouchScreen screen, float x, float y, int rows)
    {
        var safe = screen.Safe;
        float w = Math.Min(280, safe.W), h = Math.Min(rows * (screen.ButtonH + Gap) + Gap, safe.H);
        return new UiRect(Math.Clamp(x + MarkR + Gap, safe.X, safe.Right - w), Math.Clamp(y - h / 2, safe.Y, safe.Bottom - h), w, h);
    }
}
