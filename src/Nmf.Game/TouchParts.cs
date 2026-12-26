using System;
using System.Linq;
using Godot;
using Nmf.Client;
using Nmf.Client.Touch;

namespace Nmf.Game;

/// <summary>A button with a sign and no words.</summary>
public partial class IconButton : Button
{
    private Glyph _shown;

    public IconButton(Glyph glyph)
    {
        _shown = glyph;
        Icon = Glyphs.Of(glyph);
        IconAlignment = HorizontalAlignment.Center;
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        AddThemeConstantOverride("icon_max_width", 26);
    }

    public IconButton() : this(Glyph.Close)
    {
    }

    public void Show(Glyph glyph, bool lit)
    {
        if (_shown == glyph && ToggleMode == lit)
            return;
        _shown = glyph;
        Icon = Glyphs.Of(glyph);
        // Lit: the war stands still, and that should not go unnoticed.
        ToggleMode = lit;
        SetPressedNoSignal(lit);
    }
}

/// <summary>A squad's card: its name and each man's face, a strip under it green, yellow when he is wounded, the face gone dark when he is out of it.</summary>
public partial class SquadCard : Button
{
    public GameSession Session { get; set; } = null!;
    public ArtLibrary Art { get; set; } = null!;
    public int Squad { get; set; }
    /// <summary>Held down: the squad's panel.</summary>
    public Action? Held { get; set; }

    /// <summary>A tip asks for this card: its edge glows.</summary>
    public bool Wanted
    {
        get => _wanted;
        set
        {
            if (_wanted != value)
                QueueRedraw();
            _wanted = value;
        }
    }

    private bool _wanted;
    private (int Face, ManBar Bar)[] _bars = [];
    private double _down = -1;

    public override void _Ready()
    {
        ToggleMode = true;
        ButtonDown += () => _down = 0;
        ButtonUp += () => _down = -1;
    }

    public override void _Process(double delta)
    {
        if (_wanted)
            QueueRedraw();
        if (_down < 0 || (_down += delta) < TouchGesture.LongPressSeconds)
            return;
        _down = -1;
        // Let go of the finger, so lifting it is not a tap as well.
        Disabled = true;
        Callable.From(() => Disabled = false).CallDeferred();
        Held?.Invoke();
    }

    public void Refresh()
    {
        SetPressedNoSignal(TouchSquads.Lit(Session, Squad));
        var own = Session.OwnUnits.ToList();
        var bars = Session.CardUnits.Where(u => u.Squad == Squad).Select(u => (UnitNames.Face(u, Math.Max(0, own.IndexOf(u))), TouchText.Bar(u))).ToArray();
        if (bars.SequenceEqual(_bars))
            return;
        _bars = bars;
        QueueRedraw();
    }

    public override void _Draw()
    {
        var font = GetThemeFont("font");
        string name = Session.SquadName(Squad, Session.Language);
        int size = 15;
        while (size > 12 && font.GetStringSize(name, HorizontalAlignment.Left, -1, size).X > Size.X - 16)
            size--;
        DrawString(font, new Vector2(9, 17), name, HorizontalAlignment.Left, Size.X - 16, size, ButtonPressed ? Look.BrassEdge : Look.Chalk);
        if (_wanted)
        {
            float glow = 0.55f + 0.45f * Mathf.Sin((float)Time.GetTicksMsec() / 260f);
            DrawRect(new Rect2(Vector2.Zero, Size).Grow(3), new Color(Look.BrassEdge, 0.35f * glow), filled: false, width: 8);
            DrawRect(new Rect2(Vector2.Zero, Size).Grow(1), new Color(Look.BrassEdge, 0.5f + 0.5f * glow), filled: false, width: 3);
        }
        if (_bars.Length == 0)
            return;
        const float gap = 4, strip = 4;
        float side = Mathf.Min(Size.Y - 23 - strip - 7, (Size.X - 16 - gap * (_bars.Length - 1)) / _bars.Length), y = 22;
        var faces = Art.Portraits(Session.PlayerSide);
        for (int i = 0; i < _bars.Length; i++)
        {
            var (face, bar) = _bars[i];
            var at = new Rect2(9 + i * (side + gap), y, side, side);
            const float cell = ArtLibrary.PortraitSize;
            DrawRect(at.Grow(1), Look.SteelLip);
            DrawTextureRectRegion(faces, at, new Rect2(face * cell, 0, cell, cell), bar == ManBar.Out ? new Color(0.32f, 0.34f, 0.36f) : Colors.White);
            if (bar == ManBar.Out)
            {
                DrawLine(at.Position + new Vector2(3, 3), at.End - new Vector2(3, 3), Look.Alarm, 2, antialiased: true);
                DrawLine(at.Position + new Vector2(side - 3, 3), at.Position + new Vector2(3, side - 3), Look.Alarm, 2, antialiased: true);
                continue;
            }
            DrawRect(new Rect2(at.Position.X - 1, at.End.Y + 1, side + 2, strip), bar == ManBar.Fit ? Look.Fit : Look.Hurt);
        }
    }
}

/// <summary>The mark on what was tapped, and over it the order a second tap gives or the one just given.</summary>
public partial class TouchTarget : Control
{
    private bool _fires;
    private string _words = "";
    private Glyph _glyph;

    /// <summary>A target to fire at, not a place to go to.</summary>
    public bool Fires
    {
        set
        {
            _fires = value;
            QueueRedraw();
        }
    }

    /// <summary>What stands over the mark: the order given there.</summary>
    public void Say(string words, Glyph glyph)
    {
        (_words, _glyph) = (words, glyph);
        QueueRedraw();
    }

    public override void _Draw()
    {
        var colour = _fires ? new Color("ff6a4a") : Look.BrassEdge;
        DrawArc(Vector2.Zero, 12, 0, Mathf.Tau, 32, new Color(0, 0, 0, 0.55f), 5, antialiased: true);
        DrawArc(Vector2.Zero, 12, 0, Mathf.Tau, 32, colour, 2.5f, antialiased: true);
        for (int i = 0; i < 4; i++)
        {
            var way = Vector2.FromAngle(i * Mathf.Pi / 2);
            DrawLine(way * 9, way * 17, colour, 2.5f, antialiased: true);
        }
        DrawCircle(Vector2.Zero, 2.5f, colour);
        if (_words.Length == 0)
            return;
        const int size = 15;
        var font = Look.Bold;
        float words = font.GetStringSize(_words, HorizontalAlignment.Left, -1, size).X, wide = words + 38;
        var plate = new Rect2(-wide / 2, -54, wide, 30);
        Look.BrassPlate().Draw(GetCanvasItem(), plate);
        var ink = Look.Ink;
        DrawTextureRect(Glyphs.Of(_glyph), new Rect2(plate.Position + new Vector2(8, 5), new Vector2(18, 18)), false, ink);
        DrawString(font, plate.Position + new Vector2(30, 19), _words, HorizontalAlignment.Left, -1, size, ink);
    }
}

/// <summary>
/// One of the modes at the right edge: a sign over a word. It draws the sign itself, as a button's own icon would make it too high
/// for five of them on a phone. The one in force is brass, to be seen from the corner of the eye.
/// </summary>
public partial class ModeButton : Button
{
    private const float Sign = 20;
    private readonly Glyph _glyph;

    public ModeButton(Glyph glyph)
    {
        _glyph = glyph;
        ToggleMode = true;
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        AddThemeFontSizeOverride("font_size", 13);
        foreach (var (state, style) in new[] { ("normal", Look.Plate(4, 3)), ("hover", Look.Plate(4, 3)), ("pressed", Look.BrassPlate(false, 4, 3)), ("hover_pressed", Look.BrassPlate(false, 4, 3)) })
        {
            style.ContentMarginTop = Sign + 5; // the word stands under the sign
            AddThemeStyleboxOverride(state, style);
        }
        foreach (var state in new[] { "font_pressed_color", "font_hover_pressed_color" })
            AddThemeColorOverride(state, Look.Ink);
    }

    public override void _Draw() =>
        DrawTextureRect(Glyphs.Of(_glyph), new Rect2((Size.X - Sign) / 2, (Size.Y - Sign - 20) / 2, Sign, Sign), false, ButtonPressed ? Look.Ink : Look.Chalk);
}
